//! The screen of Windows: what each program tells to screen readers, and the rules of src/Hands.cs about using it. A thing is used
//! by what it offers. Only when it offers nothing are the mouse and the keyboard borrowed: after the person lets go of them, and
//! the mouse goes back to where it was. What talks to Windows is [`boxbox_sistema::desk`], behind [`Desk`], so that the rules are
//! tested on every system.
use crate::picture::{Picture, SIDE};
use crate::screen::{barred, cannot, private, stuck, secret, Hands, HIDDEN, SECRET};
use boxbox_agente::agent::Stop;
use boxbox_agente::carry::{along, go, may, on, route, End, Mouse, Point};
use boxbox_agente::hands::{Click, Lost, Pieces, Shot};
use boxbox_agente::lesson::Press;
use boxbox_agente::strokes;
use boxbox_guarda::guard::{browser, names, Area, Sight, Spot};
use boxbox_guarda::text::{plain, short, words};
use boxbox_sistema::desk::{Focus, Place, Shortcut, Thing, Way, Window};
use boxbox_sistema::registry::{self, Hive};
use programs::Goal;
use std::cell::RefCell;
use std::collections::{HashMap, HashSet};
use std::thread::sleep;
use std::time::{Duration, Instant};

mod game;
mod programs;

const LOCKED: &str = "A tela está bloqueada, e assim eu não vejo nem mexo em nada. Desbloqueie o computador e me peça de novo.";
const GAME: &str = "Tem um jogo na frente. Em jogo eu só repito o que você me ensinar nele.";
const HIGH: &str = "Essa janela foi aberta como administrador, e o Windows não deixa o Box Box mexer nela. Não cliquei nem escrevi nada ali. Abra o programa do jeito comum, ou faça essa parte você.";
const REFUSED: &str = "O Windows não deixou usar o mouse nem o teclado nessa janela.";
const BEHIND: &str = "Não consegui trazer a janela para a frente.";
const COVERED: &str = "Tem outra janela na frente desse ponto.";
const BUSY: &str = "Você está usando o mouse ou o teclado, então eu não mexi. Peça de novo quando soltar.";
const LATE: &str = "Essa janela demorou demais para dizer o que tem nela.";
const MIXED: &str = "Outra janela entrou na frente enquanto eu escrevia.";
const PENDING: &str = "A janela do que eu abri ainda não apareceu, então não mexi em outra no lugar dela.";
const YOURS: &str = "Isso eu não abro. Terminal, senhas, banco e segurança ficam só com você.";
/// Drawing this much, in percent, for this long, on the whole screen, is what a game does.
const HARD: f64 = 30.0;
const HALF: Duration = Duration::from_secs(30);
/// How many windows are read beside the one that is worked in, how much of one has to show, and how many things of it are read and
/// listed.
const BESIDE: usize = 4;
const SHOWS: f64 = 0.12;
const READ: usize = 900;
const TOLD: usize = 160;
/// How many things of a window are listed, and how many more are only kept for the rules.
const LISTED: usize = 1200;
const KEPT: usize = 1500;
/// For how long, in milliseconds, what was read of a window beside is still good: of the same program, where what is done in one often
/// changes the other, and of another one.
const KIN: u64 = 400;
const APART: u64 = 4000;
/// How long the person is waited for, in pieces of 50 ms.
const PATIENCE: u32 = 400;

const CTRL: u8 = 17;
const SHIFT: u8 = 16;
const ENTER: u8 = 13;
const BACK: u8 = 8;
const ESC: u8 = 27;

/// What is asked of the system. What each one does is written in [`boxbox_sistema::desk`].
pub trait Desk {
    fn locked(&self) -> bool;
    fn game(&self) -> bool;
    fn windows(&self) -> Vec<Window>;
    fn loose(&self, process: u32, main: u64) -> Vec<u64>;
    fn front(&self) -> u64;
    fn popup(&self, id: u64) -> u64;
    fn bring(&mut self, id: u64) -> bool;
    fn above(&self, id: u64) -> bool;
    fn owner(&self, at: (i32, i32)) -> u32;
    fn read(&mut self, windows: &[u64]) -> Option<Vec<Thing>>;
    fn same(&self, at: usize) -> bool;
    fn act(&self, at: usize, way: Way) -> bool;
    fn point(&self, at: usize) -> Option<(i32, i32)>;
    fn focus(&self, at: usize) -> bool;
    fn put(&self, at: usize, text: &str) -> Option<String>;
    fn focused(&mut self) -> Option<Focus>;
    fn slide(&mut self, window: u64, down: bool, times: u32) -> bool;
    fn insert(&self, window: u64, text: &str) -> bool;
    fn calm(&self) -> bool;
    /// The first button of the mouse, and the second.
    fn buttons(&self) -> (bool, bool);
    fn click(&mut self, at: (i32, i32), times: u32, right: bool) -> bool;
    fn wheel(&mut self, at: (i32, i32), down: bool, times: u32) -> bool;
    fn press(&mut self, keys: &[u8]) -> bool;
    fn letters(&mut self, text: &str) -> bool;
    fn hold(&mut self, key: u8) -> bool;
    fn release(&mut self);
    fn path(&self, process: u32) -> Option<String>;
    fn whole(&self, id: u64) -> bool;
    fn screens(&self) -> Place;
    fn walls(&self) -> Vec<Place>;
    fn picture(&self, id: u64) -> Option<(usize, usize, Vec<u8>)>;
    fn clips(&self) -> u64;
    fn clip(&self) -> Option<String>;
    fn programs(&self) -> Vec<Shortcut>;
    fn start(&self, what: &str, with: &str) -> bool;
    fn mouse(&self) -> Option<(i32, i32)>;
    fn draws(&mut self, process: u32) -> f64;
    fn beside(&mut self, windows: &[(u64, u64)], most: usize) -> Vec<Vec<Thing>>;
    fn forget(&mut self, id: u64);
    fn set_mouse(&mut self, at: (i32, i32));
    fn walk(&mut self, at: (i32, i32)) -> bool;
    fn land(&mut self, at: (i32, i32)) -> bool;
    fn button(&mut self, down: bool) -> bool;
    /// What Windows and the programs wrote about themselves.
    fn note(&self, hive: Hive, key: &str, name: &str) -> Option<String> {
        registry::text(hive, key, name)
    }
    fn notes(&self, hive: Hive, key: &str) -> Vec<String> {
        registry::keys(hive, key)
    }
    fn rest(&mut self, ms: u64) {
        sleep(Duration::from_millis(ms));
    }
}

/// Each one is the one of the same name.
#[cfg(windows)]
macro_rules! same {
    ($(fn $f:ident(&self $(, $a:ident: $t:ty)*) $(-> $r:ty)?;)* | $(mut fn $g:ident(&mut self $(, $b:ident: $u:ty)*) $(-> $s:ty)?;)*) => {
        impl Desk for boxbox_sistema::desk::Desk {
            $(fn $f(&self $(, $a: $t)*) $(-> $r)? { boxbox_sistema::desk::Desk::$f(self $(, $a)*) })*
            $(fn $g(&mut self $(, $b: $u)*) $(-> $s)? { boxbox_sistema::desk::Desk::$g(self $(, $b)*) })*
        }
    };
}

#[cfg(windows)]
same! {
    fn locked(&self) -> bool;
    fn game(&self) -> bool;
    fn windows(&self) -> Vec<Window>;
    fn loose(&self, process: u32, main: u64) -> Vec<u64>;
    fn front(&self) -> u64;
    fn popup(&self, id: u64) -> u64;
    fn above(&self, id: u64) -> bool;
    fn owner(&self, at: (i32, i32)) -> u32;
    fn same(&self, at: usize) -> bool;
    fn act(&self, at: usize, way: Way) -> bool;
    fn point(&self, at: usize) -> Option<(i32, i32)>;
    fn focus(&self, at: usize) -> bool;
    fn put(&self, at: usize, text: &str) -> Option<String>;
    fn insert(&self, window: u64, text: &str) -> bool;
    fn calm(&self) -> bool;
    fn buttons(&self) -> (bool, bool);
    fn path(&self, process: u32) -> Option<String>;
    fn whole(&self, id: u64) -> bool;
    fn screens(&self) -> Place;
    fn walls(&self) -> Vec<Place>;
    fn picture(&self, id: u64) -> Option<(usize, usize, Vec<u8>)>;
    fn clips(&self) -> u64;
    fn clip(&self) -> Option<String>;
    fn programs(&self) -> Vec<Shortcut>;
    fn start(&self, what: &str, with: &str) -> bool;
    fn mouse(&self) -> Option<(i32, i32)>;
    |
    mut fn bring(&mut self, id: u64) -> bool;
    mut fn read(&mut self, windows: &[u64]) -> Option<Vec<Thing>>;
    mut fn focused(&mut self) -> Option<Focus>;
    mut fn slide(&mut self, window: u64, down: bool, times: u32) -> bool;
    mut fn click(&mut self, at: (i32, i32), times: u32, right: bool) -> bool;
    mut fn wheel(&mut self, at: (i32, i32), down: bool, times: u32) -> bool;
    mut fn press(&mut self, keys: &[u8]) -> bool;
    mut fn letters(&mut self, text: &str) -> bool;
    mut fn hold(&mut self, key: u8) -> bool;
    mut fn release(&mut self);
    mut fn draws(&mut self, process: u32) -> f64;
    mut fn beside(&mut self, windows: &[(u64, u64)], most: usize) -> Vec<Vec<Thing>>;
    mut fn forget(&mut self, id: u64);
    mut fn set_mouse(&mut self, at: (i32, i32));
    mut fn walk(&mut self, at: (i32, i32)) -> bool;
    mut fn land(&mut self, at: (i32, i32)) -> bool;
    mut fn button(&mut self, down: bool) -> bool;
}

fn area(p: Place) -> Area {
    Area { x: p.x, y: p.y, w: p.w, h: p.h }
}

fn frame(app: &str) -> bool {
    app == "ApplicationFrameHost"
}

/// Two windows of the same program, also when each one has its own file: "studio" and "studio64". `Hands.Kin`.
fn kin(a: &str, b: &str) -> bool {
    if frame(a) || frame(b) {
        return false;
    }
    let (a, b) = (plain(a), plain(b));
    !a.is_empty() && !b.is_empty() && (a == b || a.len().min(b.len()) >= 4 && (a.starts_with(&b) || b.starts_with(&a)))
}

/// How much of a window is not under these ones, from 0 to 1. `Hands.Clear`.
fn clear(p: Place, over: &[Place]) -> f64 {
    let free = (0..64).filter(|i| {
        let (x, y) = (p.x + p.w * (2 * (i % 8) + 1) / 16, p.y + p.h * (2 * (i / 8) + 1) / 16);
        !over.iter().any(|o| x >= o.x && x < o.x + o.w && y >= o.y && y < o.y + o.h)
    });
    free.count() as f64 / 64.0
}

/// `Hands.kinds`.
fn kind(t: &Thing) -> Option<&'static str> {
    Some(match t.kind {
        50000 | 50031 => "botão",
        50004 => "campo",
        // A document that takes text. One that is only to read is what is written in it.
        50030 if t.value.is_some() && !t.fixed => "campo",
        50005 => "link",
        50002 => "caixa",
        50013 => "opção",
        50003 => "lista",
        50007 | 50029 | 50024 => "item",
        50011 => "menu",
        50019 => "aba",
        50015 => "controle",
        50020 => "texto",
        _ => return None,
    })
}

/// What is said about it. `Hands.Read`.
fn spot(t: &Thing) -> Option<Spot> {
    let kind = kind(t)?;
    let name = if t.name.is_empty() { &t.help } else { &t.name };
    if kind == "texto" && name.trim().is_empty() {
        return None;
    }
    let secret = t.secret && kind != "texto";
    let value = t.value.clone().filter(|_| !secret && matches!(kind, "campo" | "lista" | "controle")).unwrap_or_default();
    let mark = match (t.on.filter(|_| matches!(kind, "caixa" | "botão")), t.chosen, t.unfolded) {
        (Some(true), ..) => Some("marcada"),
        (Some(false), ..) => Some("desmarcada"),
        (_, Some(true), _) => Some("selecionado"),
        (.., Some(true)) => Some("aberto"),
        _ => None,
    };
    let url = t.value.clone().filter(|v| kind == "link" && v.starts_with("http")).unwrap_or_default();
    Some(Spot { kind: kind.to_owned(), name: name.clone(), value, secret, off: t.off, mark: mark.map(str::to_owned), url, place: area(t.place) })
}

/// The field where a browser has the address of the page.
fn address(s: &Spot) -> bool {
    s.kind == "campo" && !s.value.is_empty() && words(&s.name).iter().any(|w| w.starts_with("enderec") || matches!(w.as_str(), "address" | "url" | "location"))
}

/// Some programs mix the letters up when they come too fast: the right amount of them arrives, but not the right ones.
/// `Hands.Garbled`.
fn garbled(was: &str, now: &str, text: &str) -> bool {
    let flat = |s: &str| s.replace("\r\n", "\n").replace('\r', "\n");
    let (was, now, text) = (flat(was), flat(now), flat(text));
    let of = |s: &str| s.chars().collect::<Vec<char>>();
    let (w, n, t) = (of(&was), of(&now), of(&text));
    if t.len() < 4 || n.len() != w.len() + t.len() || now.contains(&text) {
        return false;
    }
    let at = w.iter().zip(&n).take_while(|(a, b)| a == b).count();
    let low = |c: &char| c.to_lowercase().next();
    let bad = t.iter().zip(&n[at..]).filter(|(a, b)| low(a) != low(b)).count();
    bad * 5 > t.len()
}

/// In pieces of about this many units of the keyboard, that never cut a letter in two.
fn pieces(text: &str, many: usize) -> Vec<String> {
    let (mut l, mut size) = (vec![String::new()], 0);
    for c in text.chars() {
        if size > 0 && size + c.len_utf16() > many {
            l.push(String::new());
            size = 0;
        }
        size += c.len_utf16();
        if let Some(last) = l.last_mut() {
            last.push(c);
        }
    }
    l.retain(|p| !p.is_empty());
    l
}

/// Which window comes after something is opened.
#[derive(Debug, Clone, PartialEq, Eq)]
enum Wait {
    /// A page or a folder: any that comes to the front.
    Any,
    Settings,
    /// Of the program with this name, in small letters.
    Named(String),
}

/// The window of what was opened did not come yet.
struct Pending {
    was: HashSet<u64>,
    wait: Wait,
    waited: bool,
}

fn of_settings(w: &Window) -> bool {
    matches!(plain(&w.title).as_str(), "settings" | "configuracoes")
}

/// The mouse with the button down, from one program to the same one or to another.
struct Hand<'a, D: Desk> {
    desk: &'a mut D,
    stop: Stop,
    process: u32,
    into: u32,
    /// Both ends are on the same monitor, and there Windows does not miss.
    near: bool,
    from: Point,
    to: Point,
}

impl<D: Desk> Mouse for Hand<'_, D> {
    fn walk(&mut self, to: Point) -> bool {
        self.desk.walk(to)
    }
    fn halted(&mut self) -> bool {
        self.stop.pressed()
    }
    fn clear(&mut self) -> bool {
        self.desk.owner(self.to) == self.into
    }
    fn landed(&mut self) -> bool {
        self.near || self.desk.land(self.to)
    }
    fn home(&mut self) -> bool {
        self.desk.owner(self.from) == self.process
    }
    fn rest(&mut self, ms: u64) {
        self.desk.rest(ms);
    }
    fn cancel(&mut self) {
        self.desk.press(&[ESC]);
    }
    fn drop(&mut self) {
        self.desk.button(false);
    }
}

pub struct Windows<D: Desk> {
    desk: D,
    stop: Stop,
    /// The window that is worked in.
    at: Option<Window>,
    /// Every window that was already open in some look: a new one of the same program is where the work goes on.
    met: HashSet<u64>,
    /// The ones that were open before the request, other than the one in front: they are of the person.
    old: Option<HashSet<u64>>,
    /// What the last look read, and which of it each thing of the list is, with its window.
    things: Vec<Thing>,
    list: Vec<(usize, u64)>,
    /// The windows of the last look, from the deepest one to the one in front.
    stage: Vec<Window>,
    /// Windows where the text is all ours.
    papers: HashSet<u64>,
    /// What can be opened. It takes a moment to list, so it is only done when it is needed.
    apps: RefCell<Option<Vec<Shortcut>>>,
    pending: Option<Pending>,
    /// The browser that was just opened by its name: the address that comes next goes to it.
    surf: Option<(String, Instant)>,
    /// Where the mouse of the person was before it was put over something, and where it was left.
    hover: Option<(Point, Point)>,
    /// What each program is, by its number and its file.
    kinds: HashMap<(u32, String), game::Kind>,
    /// The program that draws hard on the whole screen, and since when.
    heavy: Option<(u32, Instant)>,
    /// The longest side of the pictures.
    most: usize,
}

#[cfg(windows)]
impl Windows<boxbox_sistema::desk::Desk> {
    pub fn new(stop: &Stop) -> Self {
        Windows::over(boxbox_sistema::desk::Desk::new(), stop)
    }
}

impl<D: Desk> Windows<D> {
    pub fn over(desk: D, stop: &Stop) -> Windows<D> {
        Windows {
            desk,
            stop: stop.clone(),
            at: None,
            met: HashSet::new(),
            old: None,
            things: Vec::new(),
            list: Vec::new(),
            stage: Vec::new(),
            papers: HashSet::new(),
            apps: RefCell::default(),
            pending: None,
            surf: None,
            hover: None,
            kinds: HashMap::new(),
            heavy: None,
            most: SIDE,
        }
    }

    /// What the program of a window is. A game in a window without a border is a window like any other.
    fn kind_of(&mut self, w: &Window) -> game::Kind {
        let Some(path) = self.desk.path(w.process) else { return game::Kind::Other };
        let key = (w.process, path);
        if let Some(kind) = self.kinds.get(&key) {
            return *kind;
        }
        let desk = &self.desk;
        let notes = game::Notes { text: &|h, k, n| desk.note(h, k, n), keys: &|h, k| desk.notes(h, k), epic: game::Notes::homes() };
        let kind = game::kind(&key.1, &notes);
        self.kinds.insert(key, kind);
        kind
    }

    /// The window is of a game. One that nobody knows is measured when it takes the whole screen: src/Monitor.cs waits for half a minute of
    /// hard drawing to say that it is one. Here it is already left alone meanwhile.
    fn gaming(&mut self, w: &Window) -> bool {
        match self.kind_of(w) {
            game::Kind::Game => return true,
            game::Kind::Other => return false,
            game::Kind::Suspect => {}
        }
        let whole = !w.small && self.desk.front() == w.id && self.desk.whole(w.id);
        if !whole || self.desk.draws(w.process) < HARD {
            self.heavy = self.heavy.filter(|h| h.0 != w.process);
            return false;
        }
        let since = self.heavy.filter(|h| h.0 == w.process).map_or_else(Instant::now, |h| h.1);
        self.heavy = Some((w.process, since));
        if since.elapsed() >= HALF {
            if let Some(path) = self.desk.path(w.process) {
                self.kinds.insert((w.process, path), game::Kind::Game);
            }
        }
        true
    }

    /// A game is open, in front or not. One that nobody knows is only told when it is in front, by [`Windows::gaming`].
    /// The name is the one of its window, "" when it has none.
    pub fn playing(&mut self) -> Option<String> {
        let all = self.desk.windows();
        if let Some(w) = all.iter().find(|w| self.kind_of(w) == game::Kind::Game) {
            return Some(w.title.trim().to_owned());
        }
        // The whole screen is of one, and Windows says only that: it is the window in front.
        let front = self.desk.front();
        self.desk.game().then(|| all.iter().find(|w| w.id == front).map_or_else(String::new, |w| w.title.trim().to_owned()))
    }

    /// The other windows that can be seen, read together. One that was open before is only read when the request talks about it.
    /// `Hands.Around`.
    fn around(&mut self, s: &mut Sight, w: &Window, all: &[Window], request: &str) {
        let (mut over, mut beside): (Vec<Place>, Vec<(Window, Sight)>) = (Vec::new(), Vec::new());
        for (deep, x) in all.iter().filter(|x| !x.small).enumerate() {
            let free = clear(x.place, &over);
            over.push(x.place);
            if x.id == w.id {
                s.deep = deep;
                continue;
            }
            let kin = kin(&x.app, &w.app);
            let theirs = self.old.as_ref().is_some_and(|o| o.contains(&x.id)) && (!kin || browser(&x.app)) && !names(&x.app, &x.title, request);
            if theirs || free < SHOWS || beside.len() >= BESIDE || private(&x.app, &x.title, "", request).is_some() || self.kind_of(x) == game::Kind::Game {
                continue;
            }
            let side = Sight { app: x.app.clone(), title: x.title.clone(), window: x.id, place: area(x.place), deep, kin, ..Sight::default() };
            beside.push((x.clone(), side));
        }
        self.stage = vec![w.clone()];
        if beside.is_empty() {
            return;
        }
        let ids: Vec<(u64, u64)> = beside.iter().map(|(x, side)| (x.id, if side.kin { KIN } else { APART })).collect();
        let found = self.desk.beside(&ids, READ);
        let mut stage = vec![(s.deep, w.clone())];
        for ((x, mut side), things) in beside.into_iter().zip(found) {
            let (from, read) = (self.things.len(), !things.is_empty());
            let spots: Vec<(usize, Spot)> = things.iter().enumerate().filter_map(|(i, t)| Some((from + i, spot(t).filter(|_| !t.away)?))).collect();
            if browser(&x.app) {
                side.address = things.iter().filter_map(spot).find(address).map(|a| a.value).unwrap_or_default();
            }
            self.things.extend(things);
            if private(&x.app, &x.title, &side.address, request).is_some() {
                continue;
            }
            for (i, one) in spots.into_iter().filter(|(_, p)| p.place.w > 1 && p.place.h > 1).take(TOLD) {
                self.list.push((i, x.id));
                side.spots.push(one);
            }
            // The one that did not answer may have a password: it is not in the picture.
            if read {
                stage.push((side.deep, x));
            }
            s.others.retain(|o| *o != short(&side.title, 60));
            s.sides.push(side);
        }
        stage.sort_by_key(|(deep, _)| std::cmp::Reverse(*deep));
        self.stage = stage.into_iter().map(|(_, w)| w).collect();
    }

    /// The windows of the last look as they are on the screen. Each one is drawn on its own, so what is private never gets in.
    /// `Hands.Whole`.
    fn portrait(&mut self) -> Result<(Picture, Option<Area>), Lost> {
        if self.things.iter().any(|t| t.secret) {
            return Err(cannot(HIDDEN));
        }
        let t = self.at.clone().filter(|t| self.stage.iter().any(|w| w.id == t.id)).ok_or(Lost::Changed)?;
        if let Some(scene) = self.scene(&t) {
            return Ok(scene);
        }
        let (wide, high, rgb) = self.desk.picture(t.id).ok_or_else(|| cannot("Essa janela não mostra a imagem dela."))?;
        // When it changed of size, nothing is clicked by the picture.
        let same = (wide, high) == (t.place.w as usize, t.place.h as usize);
        Ok((Picture { wide, high, rgb }, same.then(|| area(t.place))))
    }

    fn scene(&self, main: &Window) -> Option<(Picture, Option<Area>)> {
        if self.stage.len() < 2 {
            return None;
        }
        let ends = |p: Place| (p.x, p.y, p.x + p.w, p.y + p.h);
        let all = self.stage.iter().map(|w| ends(w.place)).reduce(|a, b| (a.0.min(b.0), a.1.min(b.1), a.2.max(b.2), a.3.max(b.3)))?;
        let screens = ends(self.desk.screens());
        let (left, top, right, low) = (all.0.max(screens.0), all.1.max(screens.1), all.2.min(screens.2), all.3.min(screens.3));
        if right - left < 60 || low - top < 60 {
            return None;
        }
        let (wide, high) = ((right - left) as usize, (low - top) as usize);
        let (mut rgb, mut drew) = (vec![0u8; wide * high * 3], false);
        for w in &self.stage {
            let one = self.desk.picture(w.id).filter(|p| (p.0, p.1) == (w.place.w as usize, w.place.h as usize));
            drew |= w.id == main.id && one.is_some();
            // Only the part of it that is inside.
            let (from, to) = (w.place.x.max(left), (w.place.x + w.place.w).min(right));
            if from >= to {
                continue;
            }
            for y in w.place.y.max(top)..(w.place.y + w.place.h).min(low) {
                let at = ((y - top) as usize * wide + (from - left) as usize) * 3;
                let line = &mut rgb[at..at + (to - from) as usize * 3];
                match &one {
                    Some((across, _, dots)) => {
                        let at = ((y - w.place.y) as usize * across + (from - w.place.x) as usize) * 3;
                        line.copy_from_slice(&dots[at..at + line.len()]);
                    }
                    None => line.fill(0),
                }
            }
        }
        drew.then(|| (Picture { wide, high, rgb }, Some(Area { x: left, y: top, w: right - left, h: low - top })))
    }

    /// Opens something and stays until its window is in front: a new one, or one that changed its title. `Hands.Wait`.
    fn start(&mut self, what: &str, with: &str, wait: Wait, mut again: bool) -> Result<(), Lost> {
        let was: HashMap<u64, String> = self.desk.windows().into_iter().map(|w| (w.id, w.title)).collect();
        let front = self.desk.front();
        if !self.desk.start(what, with) {
            return Err(cannot("O Windows não conseguiu abrir."));
        }
        self.at = None;
        let most = if wait == Wait::Any { 3000 } else { 8000 };
        let mut spent = 0;
        while spent < most && !self.stop.pressed() {
            self.desk.rest(40);
            spent += 40;
            if again && spent > 4000 {
                again = false;
                self.desk.start(what, with);
            }
            let (all, f) = (self.desk.windows(), self.desk.front());
            if let Wait::Named(name) = wait.clone() {
                // Nothing new came because it was already open, in a window with another name: at its sign in, for instance.
                let mut here = all.iter().filter(|w| spent > 2500 && was.contains_key(&w.id) && programs::runs(&w.app, &name));
                let here = here.clone().find(|w| w.id == f).or_else(|| here.next());
                if let Some(w) = here.filter(|w| self.desk.bring(w.id)) {
                    self.at = Some(w.clone());
                    return Ok(());
                }
            }
            let came = |w: &&Window| {
                let (old, ahead) = (was.get(&w.id), w.id == f);
                let still = old.is_some_and(|t| *t == w.title) && (!ahead || f == front);
                match &wait {
                    Wait::Settings => of_settings(w),
                    // A window that was already there and only changed its title is not what was opened.
                    Wait::Any if old.is_none() => true,
                    Wait::Any => !still && (browser(&w.app) || ahead && (w.id != front || plain(&w.app).contains("steam"))),
                    Wait::Named(n) if old.is_none() => ahead || programs::named(w, n),
                    Wait::Named(n) if old.is_some_and(|t| *t == w.title) && programs::other(programs::named(w, n) || programs::runs(&w.app, n), spent) => false,
                    Wait::Named(n) => !still && (w.id != front || programs::named(w, n)),
                }
            };
            if let Some(w) = all.iter().find(came) {
                self.desk.bring(w.id);
                self.at = Some(w.clone());
                return Ok(());
            }
            if wait == Wait::Any && f != front && f != 0 {
                self.at = all.into_iter().find(|w| w.id == f);
                return Ok(());
            }
        }
        if wait != Wait::Any {
            self.pending = Some(Pending { was: was.into_keys().collect(), wait, waited: false });
        }
        Ok(())
    }

    /// The window of what was opened may take longer to come. It is waited for once. `Hands.Arrive`.
    fn arrive(&mut self) {
        let Some(mut p) = self.pending.take() else { return };
        let mut spent = 0;
        while !self.stop.pressed() {
            let (all, front) = (self.desk.windows(), self.desk.front());
            let came = |w: &&Window| match &p.wait {
                Wait::Settings => of_settings(w),
                Wait::Named(n) => !p.was.contains(&w.id) && (w.id == front || programs::named(w, n)),
                Wait::Any => true,
            };
            if let Some(w) = all.iter().find(came) {
                self.desk.bring(w.id);
                self.at = Some(w.clone());
                return;
            }
            if p.waited || spent >= 12_000 {
                break;
            }
            self.desk.rest(120);
            spent += 120;
        }
        p.waited = true;
        self.pending = Some(p);
    }

    /// Nothing is done in another window while the one of what was opened does not come.
    fn arrived(&self) -> Result<(), Lost> {
        if self.pending.is_some() { Err(cannot(PENDING)) } else { Ok(()) }
    }

    /// The button goes down at the first point, `how` takes it to the end, that may be in another window, and the mouse goes back to
    /// where the person had it.
    fn carry(&mut self, t: &Window, into: &Window, (from, to): (Point, Point), how: &mut dyn FnMut(&mut Hand<D>) -> End) -> Result<(), Lost> {
        self.ready(t)?;
        if self.desk.owner(from) != t.process || self.desk.owner(to) != into.process {
            return Err(cannot("Tem outra janela na frente."));
        }
        let walls: Vec<Area> = self.desk.walls().into_iter().map(area).collect();
        let near = on(&walls, from) == on(&walls, to);
        let was = self.desk.mouse();
        if !self.desk.land(from) {
            if let Some(was) = was {
                self.desk.set_mouse(was);
            }
            return Err(cannot("O mouse não chegou ao lugar certo, então não arrastei nada."));
        }
        self.desk.rest(30);
        let end = if self.desk.button(true) {
            how(&mut Hand { desk: &mut self.desk, stop: self.stop.clone(), process: t.process, into: into.process, near, from, to })
        } else {
            End::Broken
        };
        self.desk.rest(60);
        if let Some(was) = was {
            self.desk.set_mouse(was);
        }
        self.desk.forget(into.id);
        match end {
            // Who asked to stop is told so by the loop.
            End::Dropped | End::Halted => Ok(()),
            End::Covered => Err(cannot("Outra janela entrou no caminho, então devolvi ao lugar o que eu estava arrastando.")),
            End::Missed => Err(cannot("O mouse não chegou ao lugar certo no outro monitor, então devolvi o que eu estava arrastando.")),
            End::Broken => Err(cannot(REFUSED)),
        }
    }

    /// Which window is looked at: the one that is worked in, what it opened, or the one in front when there is none yet.
    fn choose(&mut self, all: &[Window]) -> Option<Window> {
        let by = |id: u64| all.iter().find(|w| w.id == id);
        let born = self.at.as_ref().filter(|_| !self.met.is_empty()).and_then(|t| {
            all.iter().find(|w| !self.met.contains(&w.id) && w.id != t.id && !w.small && kin(&w.app, &t.app))
        });
        let target = born.map(|w| w.id).or_else(|| self.at.as_ref().map(|t| t.id));
        self.met.extend(all.iter().map(|w| w.id));
        let (front, now) = (by(self.desk.front()), target.and_then(by));
        let chosen = match (front, now) {
            (Some(f), Some(t)) if f.id == t.id || f.process == t.process && !frame(&f.app) => Some(f),
            (_, Some(t)) if !frame(&t.app) => by(self.desk.popup(t.id)).or(Some(t)),
            (_, Some(t)) => Some(t),
            (f, None) => f.or_else(|| all.iter().find(|w| !w.small)),
        };
        chosen.cloned()
    }

    /// One step on the window that was looked at. When the person is working in another one, it comes back to the front after.
    fn work(&mut self, act: impl FnOnce(&mut Self, &Window) -> Result<(), Lost>) -> Result<(), Lost> {
        let t = self.at.clone().ok_or(Lost::Changed)?;
        if self.desk.above(t.id) {
            return Err(cannot(HIGH));
        }
        let front = self.desk.front();
        let theirs = front != t.id && self.desk.windows().iter().any(|w| w.id == front && w.process != t.process);
        let done = act(self, &t);
        self.desk.forget(t.id);
        if theirs && self.desk.front() == t.id {
            self.desk.rest(60);
            self.desk.bring(front);
        }
        done
    }

    /// Waits for the person to let go, and brings the window to the front.
    fn ready(&mut self, t: &Window) -> Result<(), Lost> {
        let mut waited = 0;
        while !self.desk.calm() {
            waited += 1;
            if waited > PATIENCE || self.stop.pressed() {
                return Err(cannot(BUSY));
            }
            self.desk.rest(50);
        }
        if self.desk.bring(t.id) { Ok(()) } else { Err(cannot(BEHIND)) }
    }

    /// The mouse, at a point of this window and of no other.
    fn mouse(&mut self, t: &Window, at: (i32, i32), times: u32, right: bool) -> Result<(), Lost> {
        self.ready(t)?;
        if self.desk.owner(at) != t.process {
            return Err(cannot(COVERED));
        }
        if self.desk.click(at, times, right) { Ok(()) } else { Err(cannot(REFUSED)) }
    }

    /// Uses the thing through what it offers; the mouse only when it offers nothing.
    fn on(&mut self, t: &Window, i: usize, how: Click) -> Result<(), Lost> {
        let x = &self.things[i];
        let way = match (how, x.unfolded) {
            (Click::Twice | Click::Right, _) => None,
            _ if x.press => Some(Way::Press),
            _ if x.on.is_some() => Some(Way::Turn),
            _ if x.chosen.is_some() && kind(x) != Some("item") => Some(Way::Choose),
            (_, Some(open)) => Some(if open { Way::Fold } else { Way::Unfold }),
            _ => None,
        };
        // What opens a box would only answer when it closes, and until then nothing of that program can be read. The mouse does not
        // wait for anything. When it cannot be borrowed, it is asked for as the others are.
        let slow = x.old && way == Some(Way::Press);
        if let Some(at) = slow.then(|| self.desk.point(i)).flatten() {
            if self.mouse(t, at, 1, false).is_ok() {
                return Ok(());
            }
        }
        if way.is_some_and(|w| self.desk.act(i, w)) {
            return Ok(());
        }
        let at = self.desk.point(i).ok_or(Lost::Changed)?;
        self.mouse(t, at, if how == Click::Twice { 2 } else { 1 }, how == Click::Right)
    }

    /// The thing of the list that has this number, if it is still what it was. The work goes on in its window.
    fn thing(&mut self, at: usize) -> Result<usize, Lost> {
        self.arrived()?;
        let (i, window) = self.list.get(at).copied().filter(|(i, _)| self.desk.same(*i)).ok_or(Lost::Changed)?;
        if self.at.as_ref().is_none_or(|t| t.id != window) {
            self.at = Some(self.stage.iter().find(|w| w.id == window).cloned().ok_or(Lost::Changed)?);
        }
        Ok(i)
    }

    fn fill(&mut self, t: &Window, i: usize, text: &str) -> Result<(), Lost> {
        let (x, web) = (self.things[i].clone(), browser(&t.app));
        let paper = x.kind == 50030 || x.kind == 50004 && plain(&t.app) == "notepad";
        let theirs = paper && !web && !self.papers.contains(&t.id) && x.value.as_ref().is_some_and(|v| !v.trim().is_empty());
        if theirs {
            // What the person wrote stays: ours goes after it.
            self.ready(t)?;
            self.desk.focus(i);
            self.unseen()?;
            self.keys(&[CTRL, 35])?;
            self.desk.rest(20);
            return self.write_here(t, &format!("\n{text}"));
        }
        self.papers.insert(t.id);
        if !web && !text.contains('\n') && x.value.is_some() && !x.fixed && self.desk.put(i, text).is_some_and(|now| now == text) {
            self.desk.focus(i);
            return Ok(());
        }
        self.ready(t)?;
        if !self.desk.focus(i) {
            self.on(t, i, Click::Once)?;
            self.desk.rest(40);
        }
        self.unseen()?;
        self.keys(&[CTRL, b'A'])?;
        self.desk.rest(60);
        if text.is_empty() {
            return self.keys(&[46]);
        }
        self.write_here(t, text)
    }

    /// The keyboard is not in a password. When that cannot be known, it is taken as one.
    fn unseen(&mut self) -> Result<(), Lost> {
        if self.desk.focused().is_none_or(|f| f.secret) { Err(cannot(SECRET)) } else { Ok(()) }
    }

    fn keys(&mut self, keys: &[u8]) -> Result<(), Lost> {
        if self.desk.press(keys) { Ok(()) } else { Err(cannot(REFUSED)) }
    }

    /// Where the cursor is. `Hands.Type`.
    fn write_here(&mut self, t: &Window, text: &str) -> Result<(), Lost> {
        self.ready(t)?;
        if self.desk.insert(t.id, text) {
            return Ok(());
        }
        let was = self.desk.focused().and_then(|f| f.value);
        self.type_out(t, text, 8, 12)?;
        let Some(was) = was else { return Ok(()) };
        self.desk.rest(60);
        let bad = |me: &mut Self| me.desk.focused().and_then(|f| f.value).is_some_and(|now| garbled(&was, &now, text));
        if !bad(self) {
            return Ok(());
        }
        for i in 1..=text.chars().filter(|c| *c != '\r').count() {
            self.keys(&[BACK])?;
            if i % 20 == 0 {
                self.desk.rest(20);
            }
        }
        self.desk.rest(150);
        if self.desk.focused().and_then(|f| f.value).as_ref() == Some(&was) {
            self.type_out(t, text, 1, 25)?;
            self.desk.rest(150);
            if !bad(self) {
                return Ok(());
            }
        }
        Err(cannot("O programa embaralhou as letras do que eu escrevi. Confira esse texto."))
    }

    /// In pieces: when the person starts typing or another window comes, it waits instead of mixing the two. A new line is
    /// Shift+Enter, which does not send a message.
    fn type_out(&mut self, t: &Window, text: &str, many: usize, rest: u64) -> Result<(), Lost> {
        for (i, line) in text.replace('\r', "").split('\n').enumerate() {
            if i > 0 {
                self.ready(t)?;
                self.keys(&[SHIFT, ENTER])?;
            }
            for p in pieces(line, many) {
                if self.stop.pressed() {
                    return Err(cannot("Parei no meio do texto."));
                }
                self.ready(t)?;
                if !self.desk.letters(&p) {
                    return Err(cannot(if self.desk.front() == t.id { REFUSED } else { MIXED }));
                }
                self.desk.rest(rest);
            }
        }
        Ok(())
    }

    /// Before a key goes down: what goes in a password is only of the person. To leave it is fine.
    fn typing(&mut self, t: &Window, codes: &[u8]) -> Result<(), Lost> {
        self.ready(t)?;
        let leaves = codes.iter().all(|k| matches!(k, 9 | 16 | 27));
        if !leaves && self.desk.focused().is_some_and(|f| f.secret) { Err(cannot(SECRET)) } else { Ok(()) }
    }
}

impl<D: Desk> Windows<D> {
    fn apps(&self) -> Vec<Shortcut> {
        self.apps.borrow_mut().get_or_insert_with(|| self.desk.programs()).clone()
    }

    fn goal(&self, what: &str) -> Goal {
        programs::goal(what, &self.apps(), programs::usual(&|h, k, n| self.desk.note(h, k, n)).as_deref())
    }
}

fn code(name: &str) -> Result<u8, Lost> {
    strokes::code(name).ok_or_else(|| cannot(format!("Não conheço a tecla {}.", short(name, 20))))
}

impl<D: Desk> Hands for Windows<D> {
    fn busy(&mut self) -> bool {
        !self.desk.calm()
    }

    fn pointer(&mut self) -> Option<Press> {
        let (left, right) = self.desk.buttons();
        Some(Press { at: self.desk.mouse()?, left, right })
    }

    fn look(&mut self, request: &str) -> Result<Sight, String> {
        self.things.clear();
        self.list.clear();
        self.stage.clear();
        self.arrive();
        if self.desk.locked() {
            return Ok(stuck(LOCKED));
        }
        if self.desk.game() {
            return Ok(stuck(GAME));
        }
        if let Some((was, left)) = self.hover.take() {
            // When the person moved it meanwhile, it is where they want it.
            if self.desk.mouse() == Some(left) {
                self.desk.set_mouse(was);
            }
        }
        let all = self.desk.windows();
        self.at = self.choose(&all);
        let Some(w) = self.at.clone() else {
            return Ok(Sight { app: "Windows".to_owned(), title: "Área de trabalho".to_owned(), ..Sight::default() });
        };
        self.old.get_or_insert_with(|| all.iter().map(|x| x.id).filter(|id| *id != w.id).collect());
        if self.gaming(&w) {
            return Ok(stuck(GAME));
        }
        let mut s = Sight { app: w.app.clone(), title: w.title.clone(), window: w.id, place: area(w.place), ..Sight::default() };
        for x in all.iter().filter(|x| x.id != w.id) {
            if s.others.len() < 8 && private(&x.app, &x.title, "", request).is_none() && self.kind_of(x) != game::Kind::Game {
                s.others.push(short(&x.title, 60));
            }
        }
        if let Some(why) = private(&w.app, &w.title, "", request) {
            return Ok(Sight { others: s.others, ..barred(why, (&w.app, &w.title, ""), request) });
        }
        // What is open over it comes first.
        let mut roots = self.desk.loose(w.process, w.id);
        roots.push(w.id);
        self.things = self.desk.read(&roots).ok_or(LATE)?;
        let mut last = None;
        for (i, t) in self.things.iter().enumerate() {
            let Some(x) = spot(t) else { continue };
            let text = x.kind == "texto";
            if text && s.texts.len() < KEPT {
                s.texts.push(x.name.replace('\n', " "));
            }
            if text && last.as_ref() == Some(&x.name) {
                continue;
            }
            last = Some(x.name.clone());
            if s.address.is_empty() && address(&x) && browser(&w.app) {
                s.address.clone_from(&x.value);
            }
            if t.focus && s.focus.is_none() {
                s.focus = Some(x.clone());
            }
            if !t.away && x.place.w > 1 && x.place.h > 1 && s.spots.len() < LISTED {
                self.list.push((i, w.id));
                s.spots.push(x);
            } else if s.rest.len() < KEPT && !text {
                s.rest.push(x);
            }
        }
        if let Some(why) = private(&w.app, &w.title, &s.address, request) {
            self.things.clear();
            self.list.clear();
            return Ok(Sight { others: s.others, ..barred(why, (&w.app, &w.title, &s.address), request) });
        }
        self.around(&mut s, &w, &all, request);
        Ok(s)
    }

    fn click(&mut self, at: usize, how: Click) -> Result<(), Lost> {
        let i = self.thing(at)?;
        self.work(|me, t| me.on(t, i, how))
    }

    fn write(&mut self, at: usize, text: &str) -> Result<(), Lost> {
        let i = self.thing(at)?;
        self.work(|me, t| {
            let x = &me.things[i];
            if x.secret || secret(if x.name.is_empty() { &x.help } else { &x.name }) {
                return Err(cannot(SECRET));
            }
            if kind(x) != Some("campo") {
                return Err(cannot("isso não é um campo de texto"));
            }
            me.fill(t, i, text)
        })
    }

    fn drag(&mut self, from: usize, to: usize) -> Result<(), Lost> {
        let (i, first) = (self.thing(from)?, self.at.clone().ok_or(Lost::Changed)?);
        let (j, into) = (self.thing(to)?, self.at.clone().ok_or(Lost::Changed)?);
        self.at = Some(first.clone());
        // The programs of the Store all live in one process.
        let same = first.id == into.id || first.process == into.process && !frame(&first.app);
        if !may(&first.app, same) {
            return Err(cannot("De um programa para outro, eu só arrasto o que sai de uma pasta."));
        }
        if first.id != into.id && self.desk.above(into.id) {
            return Err(cannot(HIGH));
        }
        if [i, j].iter().any(|k| self.things[*k].secret) {
            return Err(cannot(SECRET));
        }
        self.work(|me, t| {
            let (from, to) = me.desk.point(i).zip(me.desk.point(j)).ok_or(Lost::Changed)?;
            let walls: Vec<Area> = me.desk.walls().into_iter().map(area).collect();
            let way = route(&walls, from, to).ok_or_else(|| cannot("Esse lugar está fora dos monitores."))?;
            me.carry(t, &into, (from, to), &mut |hand| go(hand, from, &way))
        })
    }

    fn stroke(&mut self, line: &[(i32, i32)]) -> Result<(), Lost> {
        self.arrived()?;
        let (from, to) = line.first().copied().zip(line.last().copied()).ok_or(Lost::Changed)?;
        self.work(|me, t| me.carry(t, t, (from, to), &mut |hand| along(hand, line)))
    }

    fn hover(&mut self, at: usize) -> Result<(), Lost> {
        let i = self.thing(at)?;
        self.work(|me, t| {
            let (x, y) = me.desk.point(i).ok_or(Lost::Changed)?;
            me.ready(t)?;
            if me.desk.owner((x, y)) != t.process {
                return Err(cannot(COVERED));
            }
            let was = me.hover.map(|h| h.0).or_else(|| me.desk.mouse());
            if !me.desk.walk((x - 1, y)) || !me.desk.walk((x, y)) {
                return Err(cannot(REFUSED));
            }
            me.hover = was.zip(me.desk.mouse());
            me.desk.rest(900);
            Ok(())
        })
    }

    fn shot(&mut self, _: &str) -> Result<Shot, Lost> {
        let (picture, area) = self.portrait()?;
        Ok(Shot { png: picture.fit(self.most).png(), area })
    }

    fn close(&mut self, _: &str, tiles: &[Area]) -> Result<Pieces, Lost> {
        let (picture, area) = self.portrait()?;
        Ok(Pieces { pngs: tiles.iter().map(|t| picture.closer(*t).map(|p| p.png())).collect(), area })
    }

    fn wide(&mut self, most: usize) {
        self.most = most;
    }

    fn clips(&mut self) -> Option<u64> {
        Some(self.desk.clips())
    }

    fn clip(&mut self) -> Option<String> {
        self.desk.clip()
    }

    fn point(&mut self, at: (i32, i32), how: Click) -> Result<(), Lost> {
        self.arrived()?;
        self.work(|me, t| me.mouse(t, at, if how == Click::Twice { 2 } else { 1 }, how == Click::Right))
    }

    fn tap(&mut self, keys: &[&str]) -> Result<(), Lost> {
        let codes = keys.iter().map(|k| code(k)).collect::<Result<Vec<u8>, Lost>>()?;
        self.arrived()?;
        self.work(|me, t| {
            me.typing(t, &codes)?;
            me.keys(&codes)?;
            me.desk.rest(30);
            Ok(())
        })
    }

    fn hold(&mut self, key: &str) -> Result<(), Lost> {
        let k = code(key)?;
        self.arrived()?;
        // The window stays in front while the key is down.
        let t = self.at.clone().ok_or(Lost::Changed)?;
        if self.desk.above(t.id) {
            return Err(cannot(HIGH));
        }
        self.typing(&t, &[k])?;
        if self.desk.hold(k) { Ok(()) } else { Err(cannot(REFUSED)) }
    }

    fn release(&mut self) {
        self.desk.release();
    }

    fn scroll(&mut self, down: bool, times: u32) -> Result<(), Lost> {
        let times = times.clamp(1, 10);
        self.work(|me, t| {
            if me.desk.front() != t.id && me.desk.slide(t.id, down, times) {
                return Ok(());
            }
            me.ready(t)?;
            let at = (t.place.x + t.place.w / 2, t.place.y + t.place.h / 2);
            if me.desk.owner(at) != t.process {
                return Err(cannot("A janela está coberta por outra."));
            }
            if me.desk.wheel(at, down, times) { Ok(()) } else { Err(cannot(REFUSED)) }
        })
    }

    fn open(&mut self, what: &str) -> Result<(), Lost> {
        self.pending = None;
        let known = self.apps.borrow().is_some();
        let mut goal = self.goal(what);
        if goal == Goal::Nothing && known {
            // It may have been installed after they were listed.
            self.apps.replace(None);
            goal = self.goal(what);
        }
        let failed = |name: &str| cannot(format!("O Windows não conseguiu abrir {}.", short(name, 60)));
        match goal {
            Goal::Yours => Err(cannot(YOURS)),
            Goal::Nothing => Err(cannot(format!("Não achei “{}” instalado.", short(what, 60)))),
            Goal::Settings(a) => self.start(&a, "", Wait::Settings, false).map_err(|_| failed(what)),
            Goal::Folder(f) => self.start(programs::EXPLORER, f, Wait::Any, false).map_err(|_| failed(what)),
            Goal::Address(a) => {
                let by = self.surf.take().filter(|s| s.1.elapsed() < Duration::from_secs(90) && a.to_lowercase().starts_with("http"));
                let done = match &by {
                    Some((browser, _)) => self.start(browser, &format!("\"{a}\""), Wait::Any, false),
                    None => self.start(&a, "", Wait::Any, false),
                };
                self.surf = by.map(|b| (b.0, Instant::now()));
                done.map_err(|_| failed(what))
            }
            Goal::Program(s) => {
                let name = plain(&s.name).trim().to_owned();
                self.surf = programs::located(&name, &|h, k, n| self.desk.note(h, k, n)).map(|p| (p, Instant::now()));
                let all = self.desk.windows();
                if let Some(w) = programs::open_already(&all, &name).filter(|w| self.desk.bring(w.id)) {
                    self.at = Some(w.clone());
                    return Ok(());
                }
                self.start(programs::EXPLORER, &programs::door(&s), Wait::Named(name), programs::store(&s)).map_err(|_| failed(&s.name))?;
                if programs::store(&s) && self.pending.take().is_some() {
                    return Err(failed(&s.name));
                }
                Ok(())
            }
        }
    }

    fn front(&mut self, title: &str) -> Result<(), Lost> {
        let want = plain(title).trim().to_owned();
        let mut all = self.desk.windows();
        all.retain(|w| private(&w.app, &w.title, "", "").is_none());
        let by = |is: &dyn Fn(&Window) -> bool| all.iter().find(|w| !want.is_empty() && is(w));
        let found = by(&|w| plain(&w.title).trim() == want).or_else(|| by(&|w| plain(&w.title).contains(&want))).or_else(|| by(&|w| plain(&w.app) == want));
        let Some(w) = found.cloned() else {
            let names: Vec<String> = all.iter().take(8).map(|w| short(&w.title, 60)).collect();
            return Err(cannot(format!("não achei uma janela com “{}”. Abertas: {}", short(title, 60), names.join("; "))));
        };
        self.pending = None;
        self.ready(&w)?;
        self.met.extend(all.iter().map(|w| w.id));
        self.at = Some(w);
        Ok(())
    }

    fn installed(&self) -> (Vec<String>, Option<String>) {
        let names = self.apps().iter().filter(|s| !programs::yours(s)).map(|s| s.name.clone()).collect();
        (names, programs::usual(&|h, k, n| self.desk.note(h, k, n)))
    }
}

#[cfg(test)]
#[path = "windows/tests.rs"]
mod tests;
