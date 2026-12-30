//! The file with the accounts. Outside it says only what it is, which version and which ways open it; everything else is closed. Inside,
//! each value is closed once more on its own, so that opening the list does not put a single password in memory.
use crate::consent::Known;
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use crate::locks::{self, Cost, Way};
use crate::place::{App, Site};
use crate::seal::{self, random, Suite, KEY};
use std::fs::{self, File};
use std::io::Write;
use std::path::{Path, PathBuf};

const MARK: &[u8] = b"BOXBOX-CONTAS\n";
/// How it is written. What closes it has a number of its own, in the byte after.
const VERSION: u8 = 1;
const MOST: u64 = 32 << 20;

/// What an account may keep closed.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Part {
    Password = 1,
    /// What makes the codes of six digits.
    Code = 2,
    Notes = 3,
    /// A key of a service, that goes in a request and is never typed.
    Key = 4,
}

impl Part {
    pub const ALL: [Part; 4] = [Part::Password, Part::Code, Part::Notes, Part::Key];
    pub fn of(n: u8) -> Option<Part> {
        Part::ALL.into_iter().find(|p| *p as u8 == n)
    }
    pub fn word(self) -> &'static str {
        match self {
            Part::Password => "senha",
            Part::Code => "codigo",
            Part::Notes => "notas",
            Part::Key => "chave",
        }
    }
}

/// Where the key goes in a request. The person says it when the key is kept: who asks for a request does not choose, or it would ask for
/// the key in a message that somebody can read.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Slot {
    pub header: String,
    pub before: String,
}

impl Slot {
    pub fn bearer() -> Slot {
        Slot { header: "authorization".to_owned(), before: "Bearer ".to_owned() }
    }
    pub(crate) fn fine(&self) -> bool {
        let never = ["host", "content-length", "transfer-encoding", "connection", "location", "referer", "origin", "content-type", "user-agent"];
        !self.header.is_empty() && self.header.bytes().all(|c| c.is_ascii_lowercase() || c.is_ascii_digit() || c == b'-') && !never.contains(&self.header.as_str()) && self.before.bytes().all(|c| (0x20..0x7f).contains(&c))
    }
}

#[derive(Clone, Debug)]
pub struct Account {
    /// The nickname that everybody uses. It says nothing about what is inside.
    pub alias: String,
    pub name: String,
    pub sites: Vec<Site>,
    pub apps: Vec<App>,
    pub user: String,
    /// The programs that got a yes for using it.
    pub granted: Vec<String>,
    pub slot: Slot,
    pub changed: u64,
    closed: Vec<(Part, Vec<u8>)>,
}

impl Account {
    pub fn new(name: &str, now: u64) -> Result<Account> {
        const LETTERS: &[u8; 32] = b"abcdefghijkmnpqrstuvwxyz23456789";
        let alias = random::<10>()?.iter().map(|b| char::from(LETTERS[usize::from(b & 31)])).collect::<String>();
        Ok(Account { alias: format!("conta-{alias}"), name: name.to_owned(), sites: Vec::new(), apps: Vec::new(), user: String::new(), granted: Vec::new(), slot: Slot::bearer(), changed: now, closed: Vec::new() })
    }
    pub fn has(&self, part: Part) -> bool {
        self.closed.iter().any(|(p, _)| *p == part)
    }
    fn pack(&self) -> Fields {
        let mut f = Fields::new().with(1, &self.alias).with(2, &self.name).with(3, &self.user).with(4, self.changed.to_le_bytes()).with(5, &self.slot.header).with(6, &self.slot.before);
        self.sites.iter().for_each(|s| f.put(7, s.pack().pack().bytes()));
        self.apps.iter().for_each(|a| f.put(8, Fields::new().with(1, &a.file).with(2, &a.signer).pack().bytes()));
        self.granted.iter().for_each(|g| f.put(9, g));
        self.closed.iter().for_each(|(p, b)| f.put(10, [&[*p as u8][..], b].concat()));
        f
    }
    fn read(b: &[u8]) -> Option<Account> {
        let f = Fields::read(b)?;
        let closed = f.all(10).map(|b| b.split_first().and_then(|(p, rest)| Some((Part::of(*p)?, rest.to_vec())))).collect::<Option<_>>()?;
        let apps = f.all(8).map(|b| Fields::read(b).map(|a| App { file: a.text(1), signer: a.text(2) })).collect::<Option<_>>()?;
        let sites = f.all(7).map(|b| Fields::read(b).and_then(|s| Site::read(&s))).collect::<Option<_>>()?;
        let granted = f.all(9).map(|b| String::from_utf8_lossy(b).into_owned()).collect();
        Some(Account { alias: f.text(1), name: f.text(2), user: f.text(3), changed: f.number(4)?, slot: Slot { header: f.text(5), before: f.text(6) }, sites, apps, granted, closed })
    }
}

pub struct Chest {
    file: PathBuf,
    main: Secret,
    suite: Suite,
    ways: Vec<Fields>,
    pub all: Vec<Account>,
    /// Who can say yes.
    pub known: Vec<Known>,
}

/// The first line, the version, what closes it, and the ways, that anybody may read and nobody may change.
fn head(suite: Suite, ways: &[Fields]) -> Vec<u8> {
    let mut slots = Fields::new();
    ways.iter().for_each(|w| slots.put(1, w.pack().bytes()));
    let slots = slots.pack();
    let size = u32::try_from(slots.bytes().len()).unwrap_or(u32::MAX).to_le_bytes();
    [MARK, &[VERSION, suite as u8], &size, slots.bytes()].concat()
}

struct Outside {
    suite: Suite,
    ways: Vec<Fields>,
    head: usize,
}

fn outside(b: &[u8]) -> Result<Outside> {
    let rest = b.strip_prefix(MARK).ok_or(Fault::Broken)?;
    let (first, rest) = rest.split_at_checked(6).ok_or(Fault::Broken)?;
    if first[0] != VERSION {
        return Err(Fault::Newer);
    }
    let size = u32::from_le_bytes([first[2], first[3], first[4], first[5]]) as usize;
    let slots = Fields::read(rest.get(..size).ok_or(Fault::Broken)?).ok_or(Fault::Broken)?;
    let ways = slots.all(1).map(Fields::read).collect::<Option<_>>().ok_or(Fault::Broken)?;
    Ok(Outside { suite: Suite::of(first[1])?, ways, head: MARK.len() + 6 + size })
}

impl Chest {
    /// A new one, with at least one way in. Nothing is written over what is there.
    pub fn create(file: &Path, ways: &[Way], cost: Cost) -> Result<Chest> {
        if file.exists() {
            return Err(Fault::Already);
        }
        let main = Secret::from(&random::<KEY>()?[..]);
        let ways = ways.iter().map(|w| locks::close(w, main.bytes(), cost)).collect::<Result<Vec<_>>>()?;
        if ways.is_empty() {
            return Err(Fault::BadRequest);
        }
        let c = Chest { file: file.to_owned(), main, suite: Suite::NOW, ways, all: Vec::new(), known: Vec::new() };
        c.save()?;
        Ok(c)
    }
    pub fn open(file: &Path, way: &Way) -> Result<Chest> {
        if fs::metadata(file).map_err(|e| if e.kind() == std::io::ErrorKind::NotFound { Fault::NotThere } else { Fault::Disk })?.len() > MOST {
            return Err(Fault::TooBig);
        }
        let mut c = Chest::from(&fs::read(file)?, way)?;
        c.file = file.to_owned();
        Ok(c)
    }
    fn from(b: &[u8], way: &Way) -> Result<Chest> {
        let out = outside(b)?;
        let mut why = Fault::NotThere;
        let main = out.ways.iter().filter(|w| locks::is(w, way)).find_map(|w| locks::open(way, w).map_err(|e| why = e).ok()).ok_or(why)?;
        let body = seal::open(out.suite, main.bytes(), "contas", &b[..out.head], &b[out.head..])?;
        let f = Fields::read(body.bytes()).ok_or(Fault::Broken)?;
        let all = f.all(1).map(Account::read).collect::<Option<_>>().ok_or(Fault::Broken)?;
        let known = f.all(2).map(|b| Fields::read(b).and_then(|k| Known::read(&k))).collect::<Option<_>>().ok_or(Fault::Broken)?;
        Ok(Chest { file: PathBuf::new(), main, suite: out.suite, ways: out.ways, all, known })
    }
    fn bytes(&self) -> Result<Vec<u8>> {
        let mut f = Fields::new();
        self.all.iter().for_each(|a| f.put(1, a.pack().pack().bytes()));
        self.known.iter().for_each(|k| f.put(2, k.pack().pack().bytes()));
        let head = head(self.suite, &self.ways);
        let body = seal::seal(self.suite, self.main.bytes(), "contas", &head, f.pack().bytes())?;
        Ok([head, body].concat())
    }
    /// Made beside, read back, and only then in the place of the one of before, in one step.
    pub fn save(&self) -> Result<()> {
        let (b, next) = (self.bytes()?, self.file.with_extension("novo"));
        let mut f = File::create(&next)?;
        f.write_all(&b)?;
        f.sync_all()?;
        drop(f);
        let back = fs::read(&next)?;
        let out = outside(&back)?;
        if back != b || seal::open(out.suite, self.main.bytes(), "contas", &back[..out.head], &back[out.head..]).is_err() {
            let _ = fs::remove_file(&next);
            return Err(Fault::Disk);
        }
        Ok(fs::rename(&next, &self.file)?)
    }
    /// Does it, and keeps it. What could not be kept is not done.
    pub fn change<T>(&mut self, what: impl FnOnce(&mut Chest) -> Result<T>) -> Result<T> {
        let (all, known, ways, suite) = (self.all.clone(), self.known.clone(), self.ways.clone(), self.suite);
        let done = what(self).and_then(|t| self.save().map(|()| t));
        if done.is_err() {
            (self.all, self.known, self.ways, self.suite) = (all, known, ways, suite);
        }
        done
    }

    // ---- accounts
    pub fn get(&self, alias: &str) -> Result<&Account> {
        self.all.iter().find(|a| a.alias == alias).ok_or(Fault::NotThere)
    }
    pub fn get_mut(&mut self, alias: &str) -> Result<&mut Account> {
        self.all.iter_mut().find(|a| a.alias == alias).ok_or(Fault::NotThere)
    }
    fn label(alias: &str, part: Part) -> Vec<u8> {
        Fields::new().with(1, alias).with(2, [part as u8]).pack().bytes().to_vec()
    }
    /// An empty value takes it away.
    pub fn put(&mut self, alias: &str, part: Part, value: &Secret) -> Result<()> {
        let shut = seal::seal(self.suite, self.main.bytes(), "valor", &Chest::label(alias, part), value.bytes())?;
        let suite = self.suite as u8;
        let a = self.get_mut(alias)?;
        a.closed.retain(|(p, _)| *p != part);
        if !value.is_empty() {
            a.closed.push((part, [&[suite][..], &shut].concat()));
        }
        Ok(())
    }
    /// The value itself, for the shortest time. Only this box asks for it.
    pub(crate) fn take(&self, alias: &str, part: Part) -> Result<Secret> {
        let (_, b) = self.get(alias)?.closed.iter().find(|(p, _)| *p == part).ok_or(Fault::NotThere)?;
        let (suite, body) = b.split_first().ok_or(Fault::Broken)?;
        seal::open(Suite::of(*suite)?, self.main.bytes(), "valor", &Chest::label(alias, part), body)
    }

    // ---- ways and versions
    /// Which kinds there are: 1 this computer, 2 this computer and a password, 3 a password, 4 the code on paper.
    pub fn kinds(&self) -> Vec<u8> {
        self.ways.iter().map(locks::kind).collect()
    }
    /// In the place of the one of the same kind.
    pub fn set_way(&mut self, way: &Way, cost: Cost) -> Result<()> {
        let slot = locks::close(way, self.main.bytes(), cost)?;
        self.ways.retain(|w| !locks::is(w, way));
        self.ways.push(slot);
        Ok(())
    }
    /// Never the last one.
    pub fn drop_way(&mut self, kind: u8) -> Result<()> {
        if self.ways.iter().all(|w| locks::kind(w) == kind) {
            return Err(Fault::BadRequest);
        }
        self.ways.retain(|w| locks::kind(w) != kind);
        Ok(())
    }
    /// Whether these words open it.
    pub fn opens(&self, way: &Way) -> bool {
        self.ways.iter().any(|w| locks::open(way, w).is_ok_and(|m| m == self.main))
    }
    /// Closes everything again: with another main key, and in the way asked. It is what is done when an algorithm gets old, or when
    /// somebody may have seen the key. ways: all that will open it from now on.
    pub fn renew(&mut self, suite: Suite, ways: &[Way], cost: Cost) -> Result<()> {
        let mut next = self.copy(suite, ways, cost)?;
        next.file.clone_from(&self.file);
        next.save()?;
        *self = next;
        Ok(())
    }
    fn copy(&self, suite: Suite, ways: &[Way], cost: Cost) -> Result<Chest> {
        let main = Secret::from(&random::<KEY>()?[..]);
        let ways = ways.iter().map(|w| locks::close(w, main.bytes(), cost)).collect::<Result<Vec<_>>>()?;
        if ways.is_empty() {
            return Err(Fault::BadRequest);
        }
        let mut next = Chest { file: PathBuf::new(), main, suite, ways, all: self.all.clone(), known: self.known.clone() };
        for a in &self.all {
            for part in Part::ALL.into_iter().filter(|p| a.has(*p)) {
                next.put(&a.alias, part, &self.take(&a.alias, part)?)?;
            }
        }
        Ok(next)
    }
    /// A file that opens in another computer with this password, with a key of its own. Who may say yes there is not who may say it here.
    pub fn export(&self, pass: &str, cost: Cost) -> Result<Vec<u8>> {
        let mut next = self.copy(Suite::NOW, &[Way::Password(pass)], cost)?;
        next.known.clear();
        next.all.iter_mut().for_each(|a| a.granted.clear());
        next.bytes()
    }
    /// What is in a copy and is not here comes in. The ones that are here stay as they are. How many came.
    pub fn import(&mut self, b: &[u8], pass: &str) -> Result<usize> {
        let from = Chest::from(b, &Way::Password(pass))?;
        let mut came = 0;
        for a in &from.all {
            if self.get(&a.alias).is_ok() {
                continue;
            }
            let mut one = a.clone();
            one.closed.clear();
            one.granted.clear();
            self.all.push(one);
            for part in Part::ALL.into_iter().filter(|p| a.has(*p)) {
                self.put(&a.alias, part, &from.take(&a.alias, part)?)?;
            }
            came += 1;
        }
        Ok(came)
    }
    /// The key of something else that is kept beside, like the list of uses.
    pub(crate) fn beside(&self, what: &str) -> Result<Secret> {
        Ok(Secret::from(&seal::derive::<KEY>(self.main.bytes(), b"ao lado", &[what.as_bytes()])?[..]))
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::locks::{new_code, Pretend, QUICK};

    pub struct Room(pub PathBuf);
    impl Room {
        fn new(name: &str) -> Room {
            let at = std::env::temp_dir().join(format!("boxbox-cofre-{name}-{}", std::process::id()));
            let _ = fs::remove_dir_all(&at);
            fs::create_dir_all(&at).expect("a folder");
            Room(at)
        }
        fn file(&self) -> PathBuf {
            self.0.join("contas.cofre")
        }
    }
    impl Drop for Room {
        fn drop(&mut self) {
            let _ = fs::remove_dir_all(&self.0);
        }
    }

    fn filled(room: &Room, ways: &[Way]) -> (Chest, String) {
        let mut c = Chest::create(&room.file(), ways, QUICK).expect("a chest");
        let alias = c
            .change(|c| {
                let mut a = Account::new("Horta da Ana", 7)?;
                a.user = "ana@example.com".to_owned();
                a.sites.extend(Site::new("example.com", false));
                a.apps.push(App { file: "C:\\x\\horta.exe".to_owned(), signer: "Horta".to_owned() });
                a.granted.push("mcp:horta".to_owned());
                let alias = a.alias.clone();
                c.all.push(a);
                c.put(&alias, Part::Password, &Secret::from("SENHA-plantada-7"))?;
                c.put(&alias, Part::Notes, &Secret::from("NOTA-plantada-7"))?;
                Ok(alias)
            })
            .expect("it is kept");
        (c, alias)
    }

    #[test]
    fn it_opens_as_it_was_and_the_file_says_nothing() {
        let (room, chip) = (Room::new("guarda"), Pretend(1));
        let (c, alias) = filled(&room, &[Way::Device(&chip)]);
        assert!(matches!(Chest::create(&room.file(), &[Way::Device(&chip)], QUICK), Err(Fault::Already)));
        drop(c);
        let c = Chest::open(&room.file(), &Way::Device(&chip)).expect("it opens");
        let a = c.get(&alias).expect("it is there");
        assert_eq!((a.name.as_str(), a.user.as_str(), a.sites.len(), a.apps.len(), a.granted.len(), a.changed), ("Horta da Ana", "ana@example.com", 1, 1, 1, 7));
        assert_eq!(c.take(&alias, Part::Password).expect("it is there").text(), Some("SENHA-plantada-7"));
        let file = fs::read(room.file()).expect("it is there");
        for word in ["SENHA", "NOTA", "Horta", "ana@", "example", alias.as_str()] {
            assert!(!file.windows(word.len()).any(|w| w == word.as_bytes()), "{word}");
        }
        // Not even with the list open is a password in it.
        let list = c.all.iter().map(|a| a.pack().pack()).collect::<Vec<_>>();
        assert!(!list.iter().any(|b| b.bytes().windows(5).any(|w| w == b"SENHA")));
        assert!(!format!("{:?}", c.all).contains("SENHA"));
        assert!(matches!(Chest::open(&room.file(), &Way::Device(&Pretend(2))), Err(Fault::Broken)), "another computer");
    }

    #[test]
    fn a_changed_or_cut_file_never_opens_and_never_stops_the_program() {
        let (room, chip) = (Room::new("mexido"), Pretend(1));
        drop(filled(&room, &[Way::Device(&chip)]));
        let good = fs::read(room.file()).expect("it is there");
        for i in (0..good.len()).step_by(3) {
            let mut odd = good.clone();
            odd[i] ^= 0x10;
            assert!(Chest::from(&odd, &Way::Device(&chip)).is_err(), "byte {i}");
            assert!(Chest::from(&good[..i], &Way::Device(&chip)).is_err(), "cut {i}");
        }
        let mut newer = good;
        newer[MARK.len()] = 2;
        assert!(matches!(Chest::from(&newer, &Way::Device(&chip)), Err(Fault::Newer)));
    }

    /// The chip was cleared, or the computer is another: the paper opens it, and the new computer takes its place.
    #[test]
    fn the_paper_brings_everything_back() {
        let room = Room::new("papel");
        let (old, new, code) = (Pretend(1), Pretend(2), new_code().expect("a code"));
        let code = code.text().expect("letters");
        let (c, alias) = filled(&room, &[Way::Device(&old), Way::Recovery(code)]);
        assert_eq!(c.kinds(), [1, 4]);
        drop(c);
        let mut c = Chest::open(&room.file(), &Way::Recovery(code)).expect("the paper opens it");
        c.change(|c| c.set_way(&Way::Device(&new), QUICK)).expect("it is kept");
        drop(c);
        assert!(Chest::open(&room.file(), &Way::Device(&old)).is_err());
        let mut c = Chest::open(&room.file(), &Way::Device(&new)).expect("the new one opens it");
        assert_eq!(c.take(&alias, Part::Notes).expect("it is there").text(), Some("NOTA-plantada-7"));
        assert_eq!(c.drop_way(4), Ok(()));
        assert_eq!(c.drop_way(1), Err(Fault::BadRequest), "never the last one");
    }

    #[test]
    fn another_algorithm_takes_its_place_with_nothing_lost() {
        let (room, chip) = (Room::new("troca"), Pretend(1));
        let (mut c, alias) = filled(&room, &[Way::Device(&chip), Way::Password("lua torta na horta")]);
        let was = c.main.clone();
        c.renew(Suite::ChaCha, &[Way::Device(&chip)], QUICK).expect("it changes");
        assert!(c.main != was && fs::read(room.file()).expect("it is there")[MARK.len() + 1] == Suite::ChaCha as u8);
        assert!(matches!(Chest::open(&room.file(), &Way::Password("lua torta na horta")), Err(Fault::NotThere)), "a way that was not asked for is gone");
        let c = Chest::open(&room.file(), &Way::Device(&chip)).expect("it opens");
        assert_eq!(c.take(&alias, Part::Password).expect("it is there").text(), Some("SENHA-plantada-7"));
    }

    #[test]
    fn a_copy_goes_to_another_computer_with_a_password() {
        let (here, there, a, b) = (Room::new("daqui"), Room::new("dali"), Pretend(1), Pretend(2));
        let (c, alias) = filled(&here, &[Way::Device(&a)]);
        assert!(matches!(c.export("curta", QUICK), Err(Fault::Weak)));
        let copy = c.export("lua torta na horta", QUICK).expect("a copy");
        assert!(!copy.windows(5).any(|w| w == b"SENHA" || w == b"Horta"));
        let mut d = Chest::create(&there.file(), &[Way::Device(&b)], QUICK).expect("a chest");
        assert_eq!(d.import(&copy, "outra senha qualquer"), Err(Fault::Broken));
        assert_eq!((d.change(|d| d.import(&copy, "lua torta na horta")), d.import(&copy, "lua torta na horta")), (Ok(1), Ok(0)));
        assert_eq!(d.take(&alias, Part::Password).expect("it is there").text(), Some("SENHA-plantada-7"));
        assert!(d.get(&alias).expect("it is there").granted.is_empty(), "a yes of one computer is not a yes of the other");
    }

    #[test]
    fn what_could_not_be_kept_is_not_done() {
        let (room, chip) = (Room::new("cheio"), Pretend(1));
        let (mut c, alias) = filled(&room, &[Way::Device(&chip)]);
        fs::create_dir(room.0.join("contas.novo")).expect("something in the way");
        assert_eq!(c.change(|c| c.put(&alias, Part::Password, &Secret::from("outra"))), Err(Fault::Disk));
        assert_eq!(c.take(&alias, Part::Password).expect("it is there").text(), Some("SENHA-plantada-7"));
        assert!(Chest::open(&room.file(), &Way::Device(&chip)).is_ok());
    }

    /// The value of one account put in the place of another, by who can write in the file but does not have the key, or by a mistake.
    #[test]
    fn a_value_only_opens_where_it_was_put() {
        let (room, chip) = (Room::new("lugar"), Pretend(1));
        let (mut c, alias) = filled(&room, &[Way::Device(&chip)]);
        let mut other = Account::new("Outra", 1).expect("an account");
        other.closed.clone_from(&c.get(&alias).expect("it is there").closed);
        let second = other.alias.clone();
        c.all.push(other);
        assert_eq!(c.take(&second, Part::Password), Err(Fault::Broken));
    }
}
