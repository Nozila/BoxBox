//! What the tools of the AI need of this computer: the diary, the files of the person, a page, the weather and what money is worth.
use crate::book::Book;
use crate::console::aside;
use crate::drawer::{self, Drawer};
use crate::home;
use crate::knobs::Real;
use crate::playing::Games;
use crate::shops::{self, Shops};
use crate::terminal;
use crate::web::Web;
use boxbox_agente::agent::Stop;
use boxbox_agente::cells;
use boxbox_agente::clock::Moment;
use boxbox_agente::diary::Diary;
use boxbox_agente::facts::{days, days_at, place, place_at, rate, rate_at, weather, Decimal, Sought, NO_RATE, NO_SKY};
use boxbox_agente::json::Json;
use boxbox_agente::gifts;
use boxbox_agente::kit::{Found, House};
use boxbox_agente::lang::t;
use boxbox_agente::mcp::{self, Links};
use boxbox_agente::own::Own;
use boxbox_agente::page;
use boxbox_agente::porter;
use boxbox_agente::post::{self, Post};
use boxbox_agente::shelf::{data, linked, order, Files};
use boxbox_agente::term;
use boxbox_agente::tr;
use boxbox_agente::yard::{self, Yard};
use boxbox_agente::{counsel, knobs, played};
use boxbox_sistema::machine::{self, Battery};
use std::path::{Path, PathBuf};

/// How much of a page is given at once.
const PAGE: usize = 3500;

pub struct Errands<'a> {
    pub book: &'a Book,
    pub stop: &'a Stop,
    pub now: Moment,
    /// How the computer is now, in words.
    pub computer: &'a dyn Fn() -> String,
    /// Where the texts of the internet come from.
    pub get: &'a dyn Fn(&str) -> Result<String, String>,
    /// Who searches the internet.
    pub search: &'a dyn Fn(&str) -> Found,
    /// What this computer and its games have an answer for.
    pub own: &'a dyn Fn(&Own) -> Option<String>,
    /// None when this computer does not say where the person's folders are.
    pub drawer: Option<&'a Drawer>,
    pub mail: &'a dyn Post,
    pub yard: &'a dyn Yard,
    pub links: &'a dyn Links,
}

/// An address of the internet, by the curl of the system.
pub fn get(url: &str, stop: &Stop) -> Result<String, String> {
    Web::here().ok_or("Este sistema não tem o curl, e é ele que busca páginas.")?.page(url, stop.flag())
}

pub fn drawer(book: &Book) -> Option<Drawer> {
    Drawer::here(&book.beside(drawer::FILE))
}

/// Where the six folders of the person are.
pub fn folders() -> Option<Vec<(&'static str, PathBuf)>> {
    Drawer::here(Path::new("")).map(|d| d.places().to_vec())
}

/// The knobs, the music, the stores, the hours of play and the advice about the parts, of this computer.
pub fn own(book: &Book, stop: &Stop, what: &Own) -> Option<String> {
    let panel = Real { stop: stop.flag() };
    match what {
        Own::Knob(said) => knobs::turn(said, &panel, cfg!(windows)),
        Own::Song(song) => Some(knobs::play(song, &panel)),
        Own::Shops(ask) => Shops::here().answer(ask),
        Own::Steam(ask) => shops::steam(&Shops::here(), book.folder(), ask, &|url| get(url, stop).ok()),
        Own::Played(said) => {
            let (l, open) = (shops::played(book.folder(), &Shops::here()), Games::here().name().filter(|n| !n.is_empty()));
            Some(if l.is_empty() && open.is_none() { shops::uncounted() } else { played::answer(said, &l, open.as_deref()) })
        }
        Own::Counsel(brief) => {
            let now = home::now();
            let l = crate::eyes::kept(book.folder()).map_or_else(Vec::new, |j| played::matches(&j));
            let started = machine::up().and_then(|s| i64::try_from(s).ok()).map(|s| now.plus(-s));
            Some(counsel::tell(&crate::eyes::rig(stop), &l, now, started, *brief))
        }
    }
}

const NOWHERE: &str = "Não achei as suas pastas neste computador.";

impl Errands<'_> {
    fn with(&self, what: impl FnOnce(&Drawer) -> String) -> String {
        self.drawer.map_or_else(|| t(NOWHERE), what)
    }

    /// The weather or a coin, as a person reads it. The error is of the internet, and may pass.
    pub fn seeks(&self, what: &Sought) -> Result<String, String> {
        match what {
            Sought::Money(coin, amount, back) => rate(&(self.get)(&rate_at(coin))?, coin, *amount, *back).ok_or_else(|| t(NO_RATE)),
            Sought::Sky(city, tomorrow) => {
                let Some(at) = place(&(self.get)(&place_at(city))?).ok_or_else(|| t(NO_SKY))? else { return Ok(tr!("Não achei a cidade {}.", city)) };
                weather(&(self.get)(&days_at(&at.1, 3))?, &at.0, *tomorrow).ok_or_else(|| t(NO_SKY))
            }
        }
    }

    /// What was shown, run once. It is looked at again: between the question and the yes the person may have turned this off.
    fn command(&self, what: &Json) -> String {
        let (command, folder) = term::order(what);
        if !self.book.read().is_ok_and(|d| term::on(&d)) {
            return t(term::OFF);
        }
        if let Some(why) = term::refuse(&command, cfg!(windows)) {
            return why;
        }
        let at = PathBuf::from(&folder);
        // Never in another place than the one that was shown.
        if !at.is_absolute() || !at.is_dir() {
            return tr!("A pasta {} não está mais aí, então não rodei.", folder);
        }
        aside(&t("Rodando… Ctrl+C para."));
        terminal::go(&command, &at, self.book.folder(), self.now, self.stop.flag())
    }

    /// What waited for a yes, and got it.
    pub fn goes(&self, wish: &Json) -> String {
        let (tool, files, goal) = order(wish);
        if let Some((id, always)) = linked(wish) {
            aside(&t("Procurando nas suas conexões…"));
            return mcp::sure(self.links, &id, &tool, &data(wish), always).map_or_else(|why| why, |(name, got)| format!("{name}: {got}"));
        }
        if wish.text("Plug") == porter::PLUG {
            return self.book.edit(|d| porter::go(&data(wish), d, self.now)).unwrap_or_else(|why| why);
        }
        if tool == term::TOOL {
            return self.command(&data(wish));
        }
        if tool == post::TOOL {
            aside(&t("Mandando o e-mail…"));
            return self.mail.send(&data(wish));
        }
        if yard::TOOLS.contains(&tool.as_str()) {
            aside(&t("Falando com a casa…"));
            return yard::sure(&tool, &data(wish), self.yard);
        }
        if tool == cells::OP {
            return self.shift(&tool, &data(wish));
        }
        self.with(|d| d.shift(&tool, &files, &goal, self.now))
    }
}

impl House for Errands<'_> {
    fn diary(&self) -> Diary {
        self.book.read().unwrap_or_default()
    }

    fn edit(&self, change: &mut dyn FnMut(&mut Diary) -> String) -> Result<String, String> {
        self.book.edit(change)
    }

    fn old(&self) -> Vec<Json> {
        self.book.old()
    }

    fn step(&self, what: &str) {
        aside(what);
    }

    fn stopped(&self) -> bool {
        self.stop.pressed()
    }

    fn page(&self, url: &str) -> String {
        match (self.get)(url) {
            Ok(html) => format!("{}\n{}", page::title(&html), page::read(&html, PAGE)),
            Err(why) => why,
        }
    }

    fn source(&self, url: &str) -> Result<String, String> {
        (self.get)(url)
    }

    fn search(&self, question: &str) -> Found {
        (self.search)(question)
    }

    fn gifts(&self) -> String {
        let got = gifts::SHOPS.map(|(_, at)| (self.get)(at).ok());
        let [epic, steam, others] = got.each_ref().map(Option::as_deref);
        gifts::says([epic.and_then(|j| gifts::epic(j, self.now, home::zone())), steam.and_then(gifts::steam), others.and_then(|j| gifts::others(j, self.now))], self.now)
    }

    fn rate(&self, coin: &str, amount: Decimal, from_reais: bool) -> String {
        (self.get)(&rate_at(coin)).map_or_else(|why| why, |json| rate(&json, coin, amount, from_reais).unwrap_or_else(|| NO_RATE.to_owned()))
    }

    fn weather(&self, city: &str, most: i64) -> String {
        let ask = || {
            let Some(at) = place(&(self.get)(&place_at(city))?).ok_or(NO_SKY)? else { return Ok(tr!("Não achei a cidade {}.", city)) };
            Ok(days(&(self.get)(&days_at(&at.1, most))?, &at.0).unwrap_or_else(|| NO_SKY.to_owned()))
        };
        ask().unwrap_or_else(|why: String| why)
    }

    fn computer(&self) -> String {
        (self.computer)()
    }

    fn battery(&self) -> bool {
        machine::battery() != Battery::Absent
    }

    fn mail(&self) -> Option<&dyn Post> {
        Some(self.mail)
    }

    fn yard(&self) -> Option<&dyn Yard> {
        Some(self.yard)
    }

    fn links(&self) -> Option<&dyn Links> {
        Some(self.links)
    }

    fn own(&self, what: &Own) -> Option<String> {
        (self.own)(what)
    }

    fn folder(&self, said: &str) -> String {
        terminal::folder(said).map_or_else(String::new, |f| f.to_string_lossy().into_owned())
    }

    fn files(&self, what: &Files) -> String {
        self.with(|d| d.files(what, self.now))
    }

    fn read(&self, name: &str) -> String {
        self.with(|d| d.read(name))
    }

    fn make(&self, kind: &str, name: &str, text: &str) -> Result<String, String> {
        self.drawer.ok_or_else(|| t(NOWHERE))?.make(kind, name, text)
    }

    fn order(&self, what: &str, names: &str, to: &str) -> Result<(&'static str, Json, String), String> {
        self.drawer.ok_or_else(|| t(NOWHERE))?.order(what, names, to)
    }

    fn sheet(&self, name: &str, tab: &str, what: &str, text: &str) -> Result<(Json, String), String> {
        self.drawer.ok_or_else(|| t(NOWHERE))?.sheet(name, tab, what, text)
    }

    fn shift(&self, tool: &str, data: &Json) -> String {
        if tool == cells::OP {
            return self.with(|d| d.write(data, self.now));
        }
        let files: Vec<String> = data.get("arquivos").map_or(&[][..], Json::list).iter().filter_map(Json::str).map(str::to_owned).collect();
        self.with(|d| d.shift(tool, &files, &data.text("destino"), self.now))
    }
}
