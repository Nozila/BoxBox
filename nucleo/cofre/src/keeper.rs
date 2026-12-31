//! Who answers. Everything that is asked passes here, and here is the only place where a value is opened. Who asks is one of three: the
//! person, an AI, or a program with a name. The AI has no way of asking for a value: there is nothing here that would give it one,
//! whatever a page tells it to say.
use crate::chest::{Account, Chest, Part, Slot};
use crate::consent::{Act, Judge, Known, Question, Said};
use crate::cover::{self, Area};
use crate::fault::{Fault, Result};
use crate::fields::Secret;
use crate::fill::{self, Field, Hands, What};
use crate::locks::{Cost, Way};
use crate::log::{Line, Log};
use crate::place::{Address, App, Place, Site};
use crate::send::{self, Ask, Ready};
use crate::totp::Totp;
use std::collections::HashMap;
use std::path::Path;

/// For how long one yes keeps the code of an account in sight, in seconds.
pub const SIGHT: u64 = 300;

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Who {
    Person,
    Ai,
    /// Box Box itself is "boxbox"; an extension is "mcp:" and its name.
    Program(String),
}

impl Who {
    fn word(&self) -> String {
        match self {
            Who::Person => "pessoa".to_owned(),
            Who::Ai => "ia".to_owned(),
            Who::Program(p) => p.clone(),
        }
    }
}

/// What anybody but the person sees of an account.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct View {
    pub alias: String,
    pub name: String,
    pub places: Vec<String>,
    pub has: Vec<&'static str>,
}

/// Where what is copied goes. It has to stay out of the history, and go away by itself.
pub trait Board {
    fn put(&mut self, value: &Secret) -> Result<()>;
}

/// What the person says when making an account or changing it. None: it stays as it is.
#[derive(Clone, Debug, Default)]
pub struct Paper {
    pub name: Option<String>,
    pub user: Option<String>,
    pub sites: Option<Vec<Site>>,
    pub apps: Option<Vec<App>>,
    pub slot: Option<Slot>,
    pub password: Option<Secret>,
    pub code: Option<Totp>,
    pub notes: Option<Secret>,
    pub key: Option<Secret>,
}

/// How the person proves who they are without Windows Hello. How a password is tried depends on which ways the chest has.
pub type Opens = Box<dyn Fn(&Chest, &str) -> bool + Send>;

pub struct Keeper {
    chest: Chest,
    judge: Judge,
    log: Log,
    opens: Opens,
    /// The fields that have something of an account in them, on the screen.
    covered: Vec<(String, Area)>,
    /// The codes that the person is looking at: since when, and until when.
    sight: HashMap<String, (u64, u64)>,
}

/// A code that is in sight.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Seen {
    pub code: Secret,
    /// For how many seconds this one is still good.
    pub good: u64,
    /// In how many seconds it goes away, and another yes is needed.
    pub left: u64,
}

impl Keeper {
    pub fn new(chest: Chest, uses: &Path, opens: Opens) -> Result<Keeper> {
        let log = Log::open(uses, chest.beside("uso")?);
        Ok(Keeper { chest, judge: Judge::default(), log, opens, covered: Vec::new(), sight: HashMap::new() })
    }
    /// The words are the master password with this computer, a password alone, or the code on paper.
    pub fn words(device: Option<Box<dyn crate::locks::Device + Send>>) -> Opens {
        Box::new(move |c, said| {
            let kinds = c.kinds();
            kinds.contains(&3) && c.opens(&Way::Password(said)) || kinds.contains(&4) && c.opens(&Way::Recovery(said)) || kinds.contains(&2) && device.as_ref().is_some_and(|d| c.opens(&Way::Both(&**d, said)))
        })
    }
    /// It is written that it was done before anybody has the value: what cannot be written is not done.
    fn note(&mut self, who: &Who, act: &str, alias: &str, place: &str, how: Result<()>, now: u64) -> Result<()> {
        let how_ = how.map_or_else(|f| f.word().to_owned(), |()| "ok".to_owned());
        // An alias that does not exist is what somebody said, and it could be anything.
        let alias = if alias.is_empty() || self.chest.get(alias).is_ok() { alias } else { "?" };
        let kept = self.log.add(&Line { when: now, alias: alias.to_owned(), act: act.to_owned(), place: place.to_owned(), who: who.word(), how: how_ });
        how.and(kept)
    }
    pub fn kinds(&self) -> Vec<u8> {
        self.chest.kinds()
    }
    fn person(who: &Who) -> Result<()> {
        if *who == Who::Person { Ok(()) } else { Err(Fault::OnlyPerson) }
    }

    // ---- what is seen
    pub fn views(&self, who: &Who) -> Vec<View> {
        let mine = |a: &&Account| match who {
            Who::Person | Who::Ai => true,
            Who::Program(p) => a.granted.contains(p),
        };
        let view = |a: &Account| {
            let mut has: Vec<&'static str> = Part::ALL.into_iter().filter(|p| a.has(*p)).map(Part::word).collect();
            if !a.user.is_empty() {
                has.push("usuario");
            }
            let apps = a.apps.iter().map(|x| x.file.rsplit(['\\', '/']).next().unwrap_or("").to_owned());
            View { alias: a.alias.clone(), name: a.name.clone(), places: a.sites.iter().map(Site::who).chain(apps).collect(), has }
        };
        self.chest.all.iter().filter(mine).map(view).collect()
    }
    /// With the user. Only for the screen of the person.
    pub fn account(&self, who: &Who, alias: &str) -> Result<&Account> {
        Keeper::person(who)?;
        self.chest.get(alias)
    }
    pub fn uses(&mut self, who: &Who) -> Result<Vec<Line>> {
        Keeper::person(who)?;
        self.log.all()
    }

    // ---- the yes
    /// The first key of the person. After it, only who already says yes changes it.
    pub fn enroll(&mut self, who: &Who, known: Known, said: Option<Said>, now: u64) -> Result<()> {
        Keeper::person(who)?;
        let first = self.chest.known.is_empty();
        let r = match said {
            // With another way of proving who it is, the first one is not free either: whoever makes the chest has the code on paper in hand.
            None if first && self.chest.kinds().iter().all(|k| *k == 1) => Ok(()),
            None => Err(Fault::Unconfirmed),
            Some(said) => self.confirmed(Act::Enroll, "", "", said, now),
        };
        self.note(who, "trocar-confirmacao", "", "", r, now)?;
        self.sight.clear();
        self.chest.change(|c| {
            c.known = vec![known];
            Ok(())
        })
    }
    pub fn ask(&mut self, who: &Who, act: Act, alias: &str, about: &str, now: u64) -> Result<Question> {
        Keeper::person(who)?;
        if !alias.is_empty() {
            self.chest.get(alias)?;
        }
        self.judge.ask(act, alias, about, now)
    }
    fn confirmed(&mut self, act: Act, alias: &str, about: &str, said: Said, now: u64) -> Result<()> {
        let (chest, opens) = (&self.chest, &self.opens);
        self.judge.yes(said, (act, alias, about), &chest.known, |words| opens(chest, words), now)
    }

    // ---- only the person
    /// A new account. Nothing that existed is shown or changed, so there is nothing to confirm.
    pub fn add(&mut self, who: &Who, paper: Paper, now: u64) -> Result<String> {
        Keeper::person(who)?;
        let mut a = Account::new(paper.name.as_deref().unwrap_or(""), now)?;
        // Box Box itself uses the keys that the person gives it to use.
        if paper.key.is_some() {
            a.granted.push("boxbox".to_owned());
        }
        let alias = a.alias.clone();
        self.chest.change(|c| {
            c.all.push(a);
            Keeper::write(c, &alias, paper, now)
        })?;
        self.note(who, "criar", &alias, "", Ok(()), now)?;
        Ok(alias)
    }
    fn write(c: &mut Chest, alias: &str, p: Paper, now: u64) -> Result<()> {
        if p.key.as_ref().is_some_and(|k| !k.is_empty() && k.bytes().len() < send::KEY_LEAST) || p.slot.as_ref().is_some_and(|s| !s.fine()) {
            return Err(Fault::BadRequest);
        }
        let a = c.get_mut(alias)?;
        a.name = p.name.unwrap_or(std::mem::take(&mut a.name));
        a.user = p.user.unwrap_or(std::mem::take(&mut a.user));
        a.sites = p.sites.unwrap_or(std::mem::take(&mut a.sites));
        a.apps = p.apps.unwrap_or(std::mem::take(&mut a.apps));
        a.slot = p.slot.unwrap_or(a.slot.clone());
        a.changed = now;
        for (part, value) in [(Part::Password, p.password), (Part::Code, p.code.map(|t| t.pack())), (Part::Notes, p.notes), (Part::Key, p.key)] {
            if let Some(v) = value {
                c.put(alias, part, &v)?;
            }
        }
        Ok(())
    }
    /// Also when only the place changes: a password with another place is a password given to somebody else.
    pub fn change(&mut self, who: &Who, alias: &str, paper: Paper, said: Said, now: u64) -> Result<()> {
        let r = Keeper::person(who).and_then(|()| self.confirmed(Act::Change, alias, "", said, now));
        self.note(who, "mudar", alias, "", r, now)?;
        self.sight.remove(alias);
        self.chest.change(|c| Keeper::write(c, alias, paper, now))
    }
    pub fn remove(&mut self, who: &Who, alias: &str, said: Said, now: u64) -> Result<()> {
        let r = Keeper::person(who).and_then(|()| self.confirmed(Act::Remove, alias, "", said, now));
        self.note(who, "apagar", alias, "", r, now)?;
        self.sight.remove(alias);
        self.chest.change(|c| {
            c.all.retain(|a| a.alias != alias);
            Ok(())
        })
    }
    /// One more place where it is used. about of the question: the place, as the person read it.
    pub fn bind(&mut self, who: &Who, alias: &str, site: Site, said: Said, now: u64) -> Result<()> {
        let place = site.who();
        let r = Keeper::person(who).and_then(|()| self.confirmed(Act::Bind, alias, &place, said, now));
        self.note(who, "lugar-novo", alias, &place, r, now)?;
        self.chest.change(|c| {
            let a = c.get_mut(alias)?;
            if !a.sites.contains(&site) {
                a.sites.push(site);
            }
            Ok(())
        })
    }
    /// A program may use it from now on, without seeing it. about of the question: its name.
    pub fn grant(&mut self, who: &Who, alias: &str, program: &str, said: Said, now: u64) -> Result<()> {
        let r = Keeper::person(who).and_then(|()| self.confirmed(Act::Grant, alias, program, said, now));
        self.note(who, "permitir", alias, program, r, now)?;
        self.chest.change(|c| {
            let a = c.get_mut(alias)?;
            if !a.granted.iter().any(|g| g == program) {
                a.granted.push(program.to_owned());
            }
            Ok(())
        })
    }
    /// Taking a yes back never asks for anything.
    pub fn ungrant(&mut self, who: &Who, alias: &str, program: &str, now: u64) -> Result<()> {
        let r = Keeper::person(who);
        self.note(who, "tirar-permissao", alias, program, r, now)?;
        self.chest.change(|c| {
            c.get_mut(alias)?.granted.retain(|g| g != program);
            Ok(())
        })
    }
    fn value(&self, alias: &str, part: Part, now: u64) -> Result<Secret> {
        let v = self.chest.take(alias, part)?;
        // What makes the codes is never shown, not even to the person: with it anybody would make them for ever.
        if part == Part::Code { Ok(Totp::read(v.bytes())?.at(now).0) } else { Ok(v) }
    }
    pub fn show(&mut self, who: &Who, alias: &str, part: Part, said: Said, now: u64) -> Result<Secret> {
        let r = Keeper::person(who).and_then(|()| self.confirmed(Act::Show, alias, part.word(), said, now));
        self.note(who, "mostrar", alias, "", r, now)?;
        let v = self.value(alias, part, now)?;
        // A code is gone before it is typed, so the yes is for the ones of the next minutes too. A password is asked for each time.
        if part == Part::Code {
            self.sight.insert(alias.to_owned(), (now, now.saturating_add(SIGHT)));
        }
        Ok(v)
    }
    /// The code of now, while the yes of the person lasts. Looking does not make it last longer, and a clock that went back ends it.
    pub fn code(&mut self, who: &Who, alias: &str, now: u64) -> Result<Seen> {
        Keeper::person(who)?;
        let until = self.sight.get(alias).filter(|(from, until)| (*from..*until).contains(&now)).map(|(_, until)| *until);
        let Some(until) = until else {
            self.sight.remove(alias);
            return Err(Fault::Unconfirmed);
        };
        let (code, good) = Totp::read(self.chest.take(alias, Part::Code)?.bytes())?.at(now);
        Ok(Seen { code, good, left: until - now })
    }
    /// The person does not want to see it any more.
    pub fn hide(&mut self, who: &Who, alias: &str) -> Result<()> {
        Keeper::person(who)?;
        self.sight.remove(alias);
        Ok(())
    }
    pub fn copy(&mut self, who: &Who, alias: &str, part: Part, said: Said, board: &mut dyn Board, now: u64) -> Result<()> {
        let r = Keeper::person(who).and_then(|()| self.confirmed(Act::Copy, alias, part.word(), said, now));
        self.note(who, "copiar", alias, "", r, now)?;
        board.put(&self.value(alias, part, now)?)
    }
    pub fn export(&mut self, who: &Who, pass: &str, cost: Cost, said: Said, now: u64) -> Result<Vec<u8>> {
        let r = Keeper::person(who).and_then(|()| self.confirmed(Act::Export, "", "", said, now));
        self.note(who, "exportar", "", "", r, now)?;
        self.chest.export(pass, cost)
    }

    // ---- use, without seeing
    fn may(&self, who: &Who, alias: &str) -> Result<()> {
        let a = self.chest.get(alias)?;
        match who {
            Who::Program(p) if !a.granted.contains(p) => Err(Fault::NotGranted),
            _ => Ok(()),
        }
    }
    /// Types it in the field where the keyboard is. The answer says that it was done, and nothing else.
    pub fn fill(&mut self, who: &Who, alias: &str, what: What, hands: &mut dyn Hands, now: u64) -> Result<()> {
        let place = hands.place().map_or_else(|| "?".to_owned(), |p| p.who());
        let looked = self.may(who, alias).and_then(|()| self.chest.get(alias)).and_then(|a| fill::ready(a, what, hands));
        let r = looked.and_then(|(at, field)| {
            let value = match what {
                What::User => Some(Secret::from(self.chest.get(alias)?.user.as_str())).filter(|u| !u.is_empty()).ok_or(Fault::NotThere)?,
                What::Password => self.value(alias, Part::Password, now)?,
                What::Code => self.value(alias, Part::Code, now)?,
            };
            // Before the first letter: a picture may be taken in the middle.
            self.covered.retain(|(id, _)| *id != field.id);
            self.covered.push((field.id.clone(), field.area));
            fill::type_(&value, &at, &field, hands)
        });
        self.note(who, what.word(), alias, &place, r, now)
    }
    /// A request with the key of the account in its place. Who takes it is `Road`, outside of here, so that a slow server stops nobody.
    pub fn send(&mut self, who: &Who, alias: &str, ask: Ask, now: u64) -> Result<Ready> {
        let place = Address::read(&ask.url).map_or_else(|| "?".to_owned(), |a| a.who());
        let r = self.may(who, alias).and_then(|()| send::ready(self.chest.get(alias)?, self.chest.take(alias, Part::Key)?, ask));
        self.note(who, "enviar", alias, &place, r.as_ref().map(|_| ()).map_err(|f| *f), now)?;
        r
    }
    /// Where a program that only says the rest of the way is sent to.
    pub(crate) fn home(&self, alias: &str, rest: &str) -> Result<String> {
        self.chest.get(alias)?.sites.first().map(|s| s.at(rest)).ok_or(Fault::NewPlace)
    }
    pub(crate) fn slot(&self, alias: &str) -> Result<Slot> {
        Ok(self.chest.get(alias)?.slot.clone())
    }

    // ---- what the AI sees of the screen
    /// Covers the fields that this side filled. False: the picture cannot be used.
    #[must_use]
    pub fn photo(&self, pixels: &mut [u8], from: Area, scale: f32) -> bool {
        cover::paint(pixels, from, scale, &self.covered.iter().map(|(_, a)| *a).collect::<Vec<_>>())
    }
    /// A field walks when the page rolls: where it is now. None: it is not on the screen any more.
    pub fn moved(&mut self, field: &str, area: Option<Area>) {
        match area {
            Some(a) => self.covered.iter_mut().filter(|(id, _)| id == field).for_each(|(_, was)| *was = a),
            None => self.covered.retain(|(id, _)| id != field),
        }
    }
    pub fn covered(&self) -> &[(String, Area)] {
        &self.covered
    }
    /// The question before filling: is this account of this page, of every piece of page around the field, and is the field one for this?
    /// It gives nothing back: where the field is was told by who asks, and that is not enough for giving a value.
    pub fn fits(&self, who: &Who, alias: &str, what: What, places: &[Place], field: &Field) -> Result<()> {
        self.may(who, alias)?;
        if places.is_empty() {
            return Err(Fault::NoPlace);
        }
        places.iter().try_for_each(|p| self.belongs(alias, p))?;
        fill::takes(what, field)
    }
    /// For who knows of a place what the account knows, before asking the person.
    pub fn belongs(&self, alias: &str, place: &Place) -> Result<()> {
        fill::belongs(self.chest.get(alias)?, place)
    }
}
