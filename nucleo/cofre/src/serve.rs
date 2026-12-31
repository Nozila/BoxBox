//! What is said between Box Box and who keeps the chest, when they are two programs: the size of a message in four bytes, and its fields.
//! Who keeps it runs as Windows itself, so an ordinary program of the person reads neither the file nor the memory of it.
use crate::chest::{Chest, Part, Slot};
use crate::consent::{Act, Known, Yes};
use crate::door::Door;
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use crate::cover::Area;
use crate::fill::{Field, What};
use crate::keeper::{Keeper, Opens, Paper, Who};
use crate::locks::{self, Cost, Device, Way};
use crate::place::{App, Place, Site};
use crate::send::Ask;
use crate::totp::{self, Totp};
use crate::wire::{Piece, Road};
use std::io::{Read, Write};
use std::path::{Path, PathBuf};
use std::sync::{Arc, Mutex, MutexGuard, PoisonError};

/// The name of the pipe.
pub const PIPE: &str = "BoxBox.Cofre";
const MOST: usize = 40 << 20;
const ANSWER: usize = 32 << 20;
/// How many wrong openings before who tries has to wait.
const FREE: u32 = 3;

/// What each number means in a message. 1 is what is asked, or how it went.
pub mod tag {
    pub const WORD: u8 = 1;
    pub const WHO: u8 = 2;
    pub const ALIAS: u8 = 3;
    pub const NAME: u8 = 4;
    pub const USER: u8 = 5;
    pub const SITE: u8 = 6;
    pub const PASSWORD: u8 = 7;
    pub const OTP: u8 = 8;
    pub const NOTES: u8 = 9;
    pub const KEY: u8 = 10;
    pub const PART: u8 = 11;
    pub const ACT: u8 = 12;
    pub const ABOUT: u8 = 13;
    pub const QUESTION: u8 = 14;
    pub const SIGNED: u8 = 15;
    pub const SAID: u8 = 16;
    pub const KNOWN: u8 = 17;
    pub const VALUE: u8 = 18;
    pub const URL: u8 = 19;
    pub const METHOD: u8 = 20;
    pub const LINE: u8 = 21;
    pub const BODY: u8 = 22;
    pub const CODE: u8 = 23;
    pub const VIEW: u8 = 24;
    pub const KINDS: u8 = 25;
    pub const MASTER: u8 = 26;
    pub const PAPER: u8 = 27;
    pub const HEADER: u8 = 28;
    pub const BEFORE: u8 = 29;
    /// For how many seconds a code is still good, and in how many it goes out of sight.
    pub const GOOD: u8 = 30;
    pub const LEFT: u8 = 31;
    /// The program where the field is, and who signed it.
    pub const FILE: u8 = 32;
    pub const SIGNER: u8 = 33;
    /// The page, and each piece of page between it and the field.
    pub const TOP: u8 = 34;
    pub const FRAME: u8 = 35;
    pub const FIELD: u8 = 36;
    pub const HIDDEN: u8 = 37;
    pub const WHAT: u8 = 38;
    /// Left, top, wide and high, four bytes each.
    pub const AREA: u8 = 39;
}
use tag::*;

pub fn write(to: &mut impl Write, f: &Fields) -> Result<()> {
    let b = f.pack();
    let size = u32::try_from(b.bytes().len()).map_err(|_| Fault::TooBig)?;
    to.write_all(&size.to_le_bytes()).and_then(|()| to.write_all(b.bytes())).and_then(|()| to.flush()).map_err(|_| Fault::Net)
}

/// None: the other side has nothing more to say.
pub fn read(from: &mut impl Read) -> Result<Option<Fields>> {
    let mut size = [0; 4];
    match from.read(&mut size[..1]) {
        Ok(1) => from.read_exact(&mut size[1..]).map_err(|_| Fault::Net)?,
        _ => return Ok(None),
    }
    let size = u32::from_le_bytes(size) as usize;
    if size > MOST {
        return Err(Fault::TooBig);
    }
    let mut b = zeroize::Zeroizing::new(vec![0; size]);
    from.read_exact(&mut b).map_err(|_| Fault::Net)?;
    Fields::read(&b).map(Some).ok_or(Fault::BadRequest)
}

/// How this computer is found, each time that it is needed.
pub type Find = fn() -> Result<Box<dyn Device + Send>>;

/// One for each person of this Windows.
pub struct Service {
    folder: PathBuf,
    device: Option<Find>,
    cost: Cost,
    road: Arc<dyn Road>,
    open: Mutex<State>,
}

#[derive(Default)]
struct State {
    keeper: Option<Arc<Mutex<Keeper>>>,
    door: Option<Door>,
    wrong: u32,
    again: u64,
}

type Kept = Arc<Mutex<Keeper>>;

fn held<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(PoisonError::into_inner)
}

impl Service {
    pub fn new(folder: &Path, device: Option<Find>, road: Arc<dyn Road>) -> Service {
        Service { folder: folder.to_owned(), device, cost: locks::COST, road, open: Mutex::default() }
    }
    fn file(&self) -> PathBuf {
        self.folder.join("contas.cofre")
    }
    fn device(&self) -> Result<Box<dyn Device + Send>> {
        self.device.ok_or(Fault::NotThere)?()
    }
    fn keep(&self, chest: Chest) -> Result<()> {
        let opens: Opens = Keeper::words(self.device().ok());
        let keeper = Arc::new(Mutex::new(Keeper::new(chest, &self.folder.join("uso.cofre"), opens)?));
        let door = Door::open(keeper.clone(), self.road.clone())?;
        let mut s = held(&self.open);
        (s.keeper, s.door, s.wrong, s.again) = (Some(keeper), Some(door), 0, 0);
        Ok(())
    }
    /// The first time. With no password it opens with this computer alone. The code on paper is always made, and only said here.
    fn create(&self, ask: &Fields) -> Result<Fields> {
        let (code, master, device) = (locks::new_code()?, ask.text(MASTER), self.device().ok());
        let first = match (&device, master.as_str()) {
            (Some(d), "") => Way::Device(&**d),
            (Some(d), m) => Way::Both(&**d, m),
            (None, "") => return Err(Fault::Weak),
            (None, m) => Way::Password(m),
        };
        let chest = Chest::create(&self.file(), &[first, Way::Recovery(code.text().ok_or(Fault::Broken)?)], self.cost)?;
        self.keep(chest)?;
        Ok(Fields::new().with(PAPER, code.bytes()))
    }
    fn unlock(&self, ask: &Fields, now: u64) -> Result<Fields> {
        if held(&self.open).keeper.is_some() {
            return Ok(Fields::new());
        }
        if now < held(&self.open).again {
            return Err(Fault::TooSoon);
        }
        let (device, master, paper) = (self.device().ok(), ask.text(MASTER), ask.text(PAPER));
        let file = self.file();
        let open = |w: &Way| Chest::open(&file, w);
        let r = match (&device, master.as_str(), paper.as_str()) {
            (_, "", "") => open(&Way::Device(&**device.as_ref().ok_or(Fault::NotThere)?)),
            (_, "", p) => open(&Way::Recovery(p)),
            (Some(d), m, _) => open(&Way::Both(&**d, m)).or_else(|f| if f == Fault::NotThere { open(&Way::Password(m)) } else { Err(f) }),
            (None, m, _) => open(&Way::Password(m)),
        };
        match r {
            Ok(c) => self.keep(c).map(|()| Fields::new()),
            Err(f) => {
                if f == Fault::Broken && !(master.is_empty() && paper.is_empty()) {
                    let mut s = held(&self.open);
                    s.wrong += 1;
                    s.again = if s.wrong < FREE { 0 } else { now + (5u64 << (s.wrong - FREE).min(8)) };
                }
                Err(f)
            }
        }
    }
    fn keeper(&self) -> Result<Kept> {
        held(&self.open).keeper.clone().ok_or(Fault::Locked)
    }

    /// What goes back never says more than the word of what went wrong.
    pub fn answer(&self, ask: &Fields, now: u64) -> Fields {
        let mut back = match self.act(ask, now) {
            Ok(f) => Fields::new().with(WORD, "ok").and(f),
            Err(f) => Fields::new().with(WORD, f.word()),
        };
        if back.pack().bytes().len() > MOST {
            back = Fields::new().with(WORD, Fault::TooBig.word());
        }
        back
    }

    fn act(&self, ask: &Fields, now: u64) -> Result<Fields> {
        let (word, alias) = (ask.text(WORD), ask.text(ALIAS));
        let who = match ask.text(WHO).as_str() {
            "pessoa" => Who::Person,
            "ia" => Who::Ai,
            p if p.starts_with("mcp:") || p == "boxbox" => Who::Program(p.to_owned()),
            _ => return Err(Fault::BadRequest),
        };
        let part = || ask.get(PART).and_then(|b| b.first()).and_then(|p| Part::of(*p)).ok_or(Fault::BadRequest);
        let question = ask.get(QUESTION).unwrap_or_default();
        let yes = ask.get(SIGNED).map(|s| Yes::Signed(s.to_vec())).or_else(|| ask.get(SAID).map(|s| Yes::Said(Secret::from(s))));
        // Only the person answers a question, so nobody else is told that one is missing.
        let said = || if who == Who::Person { yes.as_ref().map(|y| (question, y)).ok_or(Fault::Unconfirmed) } else { Err(Fault::OnlyPerson) };
        match word.as_str() {
            "estado" => {
                let s = held(&self.open);
                let kinds = s.keeper.as_ref().map(|k| held(k).kinds()).unwrap_or_default();
                return Ok(Fields::new().with(CODE, [u8::from(self.file().exists()), u8::from(s.keeper.is_some())]).with(KINDS, kinds));
            }
            "criar" | "abrir" | "trancar" if who != Who::Person => return Err(Fault::OnlyPerson),
            "criar" => return self.create(ask),
            "abrir" => return self.unlock(ask, now),
            "trancar" => {
                let mut s = held(&self.open);
                (s.keeper, s.door) = (None, None);
                return Ok(Fields::new());
            }
            _ => {}
        }
        let kept = self.keeper()?;
        let mut k = held(&kept);
        match word.as_str() {
            "listar" => {
                let mut back = Fields::new();
                for v in k.views(&who) {
                    let mut f = Fields::new().with(ALIAS, &v.alias).with(NAME, &v.name);
                    v.places.iter().for_each(|p| f.put(SITE, p));
                    v.has.iter().for_each(|h| f.put(PART, h));
                    back.put(VIEW, f.pack().bytes());
                }
                Ok(back)
            }
            "usuario" => Ok(Fields::new().with(USER, &k.account(&who, &alias)?.user)),
            "juntar" => Ok(Fields::new().with(ALIAS, k.add(&who, paper(ask)?, now)?)),
            "mudar" => k.change(&who, &alias, paper(ask)?, said()?, now).map(|()| Fields::new()),
            "apagar" => k.remove(&who, &alias, said()?, now).map(|()| Fields::new()),
            "perguntar" => {
                let act = ask.get(ACT).and_then(|b| b.first()).and_then(|a| Act::of(*a)).ok_or(Fault::BadRequest)?;
                Ok(Fields::new().with(QUESTION, k.ask(&who, act, &alias, &ask.text(ABOUT), now)?.bytes()))
            }
            "confirmar-com" => {
                let known = Fields::read(ask.get(KNOWN).unwrap_or_default()).and_then(|f| Known::read(&f)).ok_or(Fault::BadRequest)?;
                k.enroll(&who, known, yes.as_ref().map(|y| (question, y)), now).map(|()| Fields::new())
            }
            "mostrar" => Ok(Fields::new().with(VALUE, k.show(&who, &alias, part()?, said()?, now)?.bytes())),
            "codigo" => {
                let s = k.code(&who, &alias, now)?;
                Ok(Fields::new().with(VALUE, s.code.bytes()).with(GOOD, s.good.to_le_bytes()).with(LEFT, s.left.to_le_bytes()))
            }
            "esconder" => k.hide(&who, &alias).map(|()| Fields::new()),
            "conferir" => {
                let what = What::of(&ask.text(WHAT)).ok_or(Fault::BadRequest)?;
                k.fits(&who, &alias, what, &places(ask), &field(ask)?).map(|()| Fields::new())
            }
            "lugar-novo" => k.bind(&who, &alias, Site::new(&ask.text(SITE), false).ok_or(Fault::BadAddress)?, said()?, now).map(|()| Fields::new()),
            "permitir" => k.grant(&who, &alias, &ask.text(ABOUT), said()?, now).map(|()| Fields::new()),
            "tirar-permissao" => k.ungrant(&who, &alias, &ask.text(ABOUT), now).map(|()| Fields::new()),
            "exportar" => {
                let b = k.export(&who, &ask.text(MASTER), self.cost, said()?, now)?;
                Ok(Fields::new().with(BODY, b))
            }
            "usos" => {
                let mut back = Fields::new();
                k.uses(&who)?.iter().for_each(|l| back.put(VIEW, Fields::new().with(1, l.when.to_le_bytes()).with(2, &l.alias).with(3, &l.act).with(4, &l.place).with(5, &l.who).with(6, &l.how).pack().bytes()));
                Ok(back)
            }
            "emprestar" => {
                let Who::Program(name) = &who else { return Err(Fault::BadRequest) };
                if !k.views(&who).iter().any(|v| v.alias == alias) {
                    return Err(Fault::NotGranted);
                }
                drop(k);
                let l = held(&self.open).door.as_ref().ok_or(Fault::Locked)?.lend(&alias, name)?;
                Ok(Fields::new().with(KEY, l.key.bytes()).with(URL, l.address))
            }
            "devolver" => {
                let Who::Program(name) = &who else { return Err(Fault::BadRequest) };
                drop(k);
                held(&self.open).door.as_ref().ok_or(Fault::Locked)?.end(name);
                Ok(Fields::new())
            }
            "enviar" => {
                let head = ask.all(LINE).map(|l| std::str::from_utf8(l).ok().and_then(|l| l.split_once(": ")).map(|(n, v)| (n.to_owned(), v.to_owned()))).collect::<Option<_>>().ok_or(Fault::BadRequest)?;
                let ready = k.send(&who, &alias, Ask { method: ask.text(METHOD), url: ask.text(URL), head, body: ask.get(BODY).unwrap_or_default().to_vec() }, now)?;
                drop(k);
                let (mut back, mut all, mut big) = (Fields::new(), Vec::new(), false);
                self.road.go(&ready, &mut |p| {
                    match p {
                        Piece::Head(code, head) => {
                            back.put(CODE, code.to_le_bytes());
                            head.iter().for_each(|(n, v)| back.put(LINE, format!("{n}: {v}")));
                        }
                        Piece::Body(b) => {
                            big |= all.len() + b.len() > ANSWER;
                            if !big {
                                all.extend_from_slice(b);
                            }
                        }
                    }
                    !big
                })?;
                if big { Err(Fault::TooBig) } else { Ok(back.with(BODY, all)) }
            }
            _ => Err(Fault::BadRequest),
        }
    }
}

/// One for each piece of page: all of them have to be of the account.
fn places(ask: &Fields) -> Vec<Place> {
    let app = App { file: ask.text(FILE), signer: ask.text(SIGNER) };
    if ask.get(TOP).is_none() {
        return vec![Place::App(app)];
    }
    // What is not text becomes nothing, and nothing is not an address.
    let text = |b: &[u8]| std::str::from_utf8(b).unwrap_or_default().to_owned();
    ask.all(FRAME).map(|f| Place::Page { browser: app.clone(), top: ask.text(TOP), frame: text(f) }).collect()
}

fn field(ask: &Fields) -> Result<Field> {
    let b: &[u8; 16] = ask.get(AREA).and_then(|b| b.try_into().ok()).ok_or(Fault::BadRequest)?;
    let [left, top, wide, high] = [0, 4, 8, 12].map(|i| i32::from_le_bytes([b[i], b[i + 1], b[i + 2], b[i + 3]]));
    // Without being told, it is taken for one that shows its letters.
    Ok(Field { id: ask.text(FIELD), hidden: ask.get(HIDDEN) == Some(&[1][..]), area: Area { left, top, wide, high } })
}

fn paper(ask: &Fields) -> Result<Paper> {
    let words = |t: u8| ask.get(t).map(|_| ask.text(t));
    let secret = |t: u8| ask.get(t).map(Secret::from);
    let code = ask.get(OTP).map(|b| {
        let s = std::str::from_utf8(b).map_err(|_| Fault::BadRequest)?;
        if s.trim_start().get(..8).is_some_and(|h| h.eq_ignore_ascii_case("otpauth:")) { totp::read(s).map(|f| f.totp) } else { Totp::typed(s) }
    });
    let sites = ask.all(SITE).map(|s| std::str::from_utf8(s).ok().and_then(|s| Site::new(s, s.trim_end_matches('/').matches('/').count() > 2))).collect::<Option<Vec<_>>>().ok_or(Fault::BadAddress)?;
    let slot = words(HEADER).map(|h| Slot { header: h.to_ascii_lowercase(), before: ask.text(BEFORE) });
    Ok(Paper { name: words(NAME), user: words(USER), sites: Some(sites).filter(|s| !s.is_empty()), apps: None, slot, password: secret(PASSWORD), code: code.transpose()?, notes: secret(NOTES), key: secret(KEY) })
}

/// Who may talk with this side: a program of the folder that only an administrator changes, where this one also is.
pub fn neighbour(mine: &Path, theirs: &Path) -> bool {
    let low = |p: &Path| p.parent().map(|p| p.to_string_lossy().to_lowercase()).filter(|p| !p.is_empty());
    low(mine).is_some() && low(mine) == low(theirs)
}

#[cfg(test)]
impl Service {
    pub(crate) fn quick(mut self) -> Service {
        self.cost = locks::QUICK;
        self
    }
}
