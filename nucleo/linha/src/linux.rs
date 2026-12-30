//! The windows of Linux, as the programs describe them to screen readers (AT-SPI). They are read through `busctl`, that comes
//! with systemd, so no library is needed. Numbers of roles and states: at-spi2-core, atspi/atspi-constants.h.
use crate::screen::{add, barred, closed, private, secret, tool, Hands, Trouble, MOST, YOURS};
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Lost, Pieces, Shot};
use boxbox_agente::lesson::Press;
use boxbox_agente::json::Json;
use boxbox_guarda::guard::{names, Area, Sight, Spot};
use boxbox_guarda::text::short;
use std::collections::{HashMap, HashSet};
use std::sync::atomic::{AtomicUsize, Ordering};
use std::sync::{Arc, Mutex, PoisonError};
use std::time::{Duration, Instant};

mod act;
mod dbus;
mod mouse;
mod portal;
pub mod programs;
mod wayland;
mod wire;
mod x11;

const ROOT: &str = "/org/a11y/atspi/accessible/root";
const TOOL: &str = "/usr/bin/busctl";
const SAFE: [&str; 2] = ["DBUS_SESSION_BUS_ADDRESS", "XDG_RUNTIME_DIR"];
const NOBODY: &str = "Não encontrei a janela da frente. Ela pode ser particular, como um terminal, ou não se descrever para o sistema.";
const SILENT: &str = "Nenhum programa aberto se descreve para o sistema. Veja se a acessibilidade está ligada nos ajustes.";

const ACTIVE: u32 = 1;
const CHECKED: u32 = 4;
const EDITABLE: u32 = 7;
const ENABLED: u32 = 8;
const FOCUSED: u32 = 12;
const PRESSED: u32 = 20;
const SELECTED: u32 = 23;
const SENSITIVE: u32 = 24;
const SHOWING: u32 = 25;
const VERTICAL: u32 = 29;

const PASSWORD: u32 = 40;
const SCROLL_BAR: u32 = 48;
const TERMINAL: u32 = 60;
const PROGRAM: u32 = 75;
const PAGE: u32 = 95;

/// Of a program that keeps no list of what it has: how many things are asked for, one by one, and for how long.
const WALK: (usize, Duration) = (250, Duration::from_secs(4));
/// For how long the places of the things are asked for.
const PLACES: Duration = Duration::from_millis(1200);

/// One question to the bus: the words after `busctl --json=short --`. What gives nothing back is Null.
pub(crate) type Ask<'a> = dyn Fn(&[&str]) -> Result<Json, Trouble> + Send + Sync + 'a;

/// The bus where the programs describe themselves.
fn connect(stop: &Stop) -> Result<Arc<Ask<'static>>, String> {
    let stop = stop.clone();
    let ask = move |bus: &str, words: &[&str]| -> Result<Json, Trouble> {
        // After the "--" nothing is an option, whatever it begins with.
        let all: Vec<&str> = [bus, "--json=short", "--"].iter().chain(words).copied().collect();
        let said = tool(TOOL, &all, &SAFE, 8, stop.flag())?;
        if said.trim().is_empty() {
            return Ok(Json::Null);
        }
        Json::read(said.trim()).ok_or_else(|| Trouble::Said("o busctl respondeu de um jeito que eu não entendi".to_owned()))
    };
    let r = ask("--user", &["call", "org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus", "GetAddress"]);
    let r = r.map_err(|e| format!("Não consegui falar com a acessibilidade deste Linux: {}. Se ela não estiver instalada, o pacote se chama at-spi2-core.", e.says()))?;
    let address = first(&r).and_then(Json::str).unwrap_or("").to_owned();
    if address.is_empty() {
        return Err("A acessibilidade deste Linux está desligada. Ligue nos ajustes do sistema e tente de novo.".to_owned());
    }
    let bus = format!("--address={address}");
    Ok(Arc::new(move |words: &[&str]| ask(&bus, words)))
}

/// The first thing that a call gave back.
fn first(r: &Json) -> Option<&Json> {
    r.get("data")?.list().first()
}

/// One thing of one program, where it answers.
#[derive(Debug, Clone, PartialEq, Eq, Hash)]
pub(crate) struct Id {
    own: String,
    path: String,
}

impl Id {
    /// ("own", "path"), as the programs speak of each other.
    fn read(r: &Json) -> Option<Id> {
        let (own, path) = (r.list().first()?.str()?, r.list().get(1)?.str()?);
        path.starts_with('/').then(|| Id { own: own.to_owned(), path: path.to_owned() })
    }

    /// Calls "Interface.Method" of it.
    fn call(&self, bus: &Ask, what: &str, args: &[&str]) -> Result<Json, Trouble> {
        let (interface, method) = what.split_once('.').unwrap_or((what, ""));
        let interface = format!("org.a11y.atspi.{interface}");
        let words: Vec<&str> = ["call", &self.own, &self.path, &interface, method].iter().chain(args).copied().collect();
        bus(&words)
    }

    /// The value of "Interface.Property".
    fn property(&self, bus: &Ask, what: &str) -> Option<Json> {
        let (interface, name) = what.split_once('.')?;
        let r = bus(&["get-property", &self.own, &self.path, &format!("org.a11y.atspi.{interface}"), name]).ok()?;
        r.get("data").cloned()
    }

    fn name(&self, bus: &Ask) -> Option<String> {
        Some(self.property(bus, "Accessible.Name")?.str()?.trim().to_owned())
    }

    fn role(&self, bus: &Ask) -> Option<u32> {
        first(&self.call(bus, "Accessible.GetRole", &[]).ok()?).and_then(whole)
    }

    fn states(&self, bus: &Ask) -> Option<u64> {
        first(&self.call(bus, "Accessible.GetState", &[]).ok()?).map(bits)
    }

    fn children(&self, bus: &Ask) -> Vec<Id> {
        let r = self.call(bus, "Accessible.GetChildren", &[]).ok();
        r.as_ref().and_then(first).map(Json::list).unwrap_or_default().iter().filter_map(Id::read).collect()
    }
}

fn whole(j: &Json) -> Option<u32> {
    j.number().filter(|n| *n >= 0.0).map(|n| n as u32)
}

fn bits(l: &Json) -> u64 {
    l.list().iter().take(2).enumerate().fold(0, |all, (i, b)| all | u64::from(whole(b).unwrap_or(0)) << (32 * i))
}

fn on(states: u64, one: u32) -> bool {
    states >> one & 1 == 1
}

#[derive(Debug, Clone)]
struct Node {
    id: Id,
    parent: Id,
    role: u32,
    name: String,
    states: u64,
    /// It said that there is nothing inside of it.
    leaf: bool,
}

impl Node {
    fn is(&self, state: u32) -> bool {
        on(self.states, state)
    }

    /// A frame, a dialog, an alert, a window to choose files.
    fn window(&self) -> bool {
        matches!(self.role, 2 | 9 | 16 | 19 | 22 | 23 | 69)
    }

    /// Asked one question at a time. None when it does not show or does not answer.
    fn ask(bus: &Ask, id: Id, parent: &Id) -> Option<Node> {
        let states = id.states(bus).filter(|s| on(*s, SHOWING))?;
        let (role, name) = (id.role(bus)?, id.name(bus).unwrap_or_default());
        Some(Node { id, parent: parent.clone(), role, name, states, leaf: false })
    }
}

/// One line of `org.a11y.atspi.Cache.GetItems`: the new form counts the children, the old one lists them.
fn node(x: &Json) -> Option<Node> {
    let l = x.list();
    let counts = l.get(3)?.number().is_some();
    let at = if counts { 6 } else { 5 };
    let leaf = if counts { l.get(4)?.number() == Some(0.0) } else { l[3].list().is_empty() };
    Some(Node {
        id: Id::read(l.first()?)?,
        parent: Id::read(l.get(2)?)?,
        role: whole(l.get(at + 1)?)?,
        name: l.get(at)?.str()?.trim().to_owned(),
        states: bits(l.get(at + 3)?),
        leaf,
    })
}

fn kind(n: &Node) -> Option<&'static str> {
    Some(match n.role {
        43 | 62 => "botão",
        7 | 8 => "caixa",
        44 | 45 => "opção",
        33 | 35 => "menu",
        11 => "lista",
        PASSWORD | 52 | 76 | 77 | 79 => "campo",
        61 if n.is(EDITABLE) => "campo",
        13 | 26 | 32 | 56 | 91 => "item",
        37 => "aba",
        88 => "link",
        27 => "imagem",
        29 | 61 | 73 | 81 | 83 | 54 => "texto",
        _ => return None,
    })
}

fn mark(n: &Node, kind: &str) -> Option<String> {
    let says = match kind {
        "caixa" | "opção" => if n.is(CHECKED) { "marcada" } else { "desmarcada" },
        "botão" if n.role == 62 => if n.is(PRESSED) || n.is(CHECKED) { "ligado" } else { "desligado" },
        "aba" | "item" if n.is(SELECTED) => "selecionado",
        _ => return None,
    };
    Some(says.to_owned())
}

/// A program that is not private, with its windows.
struct Program {
    app: String,
    nodes: Vec<Node>,
    /// The places of its windows in `nodes`.
    windows: Vec<usize>,
}

/// Every program that says it is here. What is private is asked for its name and nothing else.
fn programs(bus: &Ask, request: &str) -> Vec<Program> {
    let root = Id { own: "org.a11y.atspi.Registry".to_owned(), path: ROOT.to_owned() };
    let mut roots = root.children(bus);
    roots.dedup();
    let one = |root: Id| {
        let root = Id { path: ROOT.to_owned(), ..root };
        let app = root.property(bus, "Accessible.Name").and_then(|n| n.str().map(str::to_owned)).unwrap_or_default();
        if private(&app, "", "", request).is_some() {
            return None;
        }
        let r = bus(&["call", &root.own, "/org/a11y/atspi/cache", "org.a11y.atspi.Cache", "GetItems"]).ok();
        let mut nodes: Vec<Node> = r.as_ref().and_then(first).map(Json::list).unwrap_or_default().iter().filter_map(node).collect();
        let mut windows = tops(&nodes);
        if windows.is_empty() {
            nodes.extend(root.children(bus).into_iter().take(12).filter_map(|id| Node::ask(bus, id, &root)));
            windows = tops(&nodes);
        }
        Some(Program { app, nodes, windows })
    };
    roots.into_iter().take(60).filter_map(one).collect()
}

fn tops(nodes: &[Node]) -> Vec<usize> {
    let roles: HashMap<&Id, u32> = nodes.iter().map(|n| (&n.id, n.role)).collect();
    let top = |n: &Node| n.window() && n.is(SHOWING) && roles.get(&n.parent).is_none_or(|r| *r == PROGRAM);
    (0..nodes.len()).filter(|i| top(&nodes[*i])).collect()
}

/// What is needed to touch a thing that was seen: where it is, and what it has to be still.
#[derive(Debug, Clone)]
pub(crate) struct Seen {
    id: Id,
    parent: Id,
    role: u32,
    /// As the AI knows it.
    kind: String,
    name: String,
    /// Its window, and the title it had.
    window: Id,
    title: String,
    /// Where it was when it was seen.
    place: Area,
}

/// One window as it was read, with what is needed to touch each of its things.
#[derive(Default)]
struct Read {
    sight: Sight,
    seen: Vec<Seen>,
    focus: Option<usize>,
    bars: Vec<Seen>,
}

/// Asks the things that are missing in what a program keeps ready, as a person would look for them: from the window inwards.
struct Walk<'a> {
    bus: &'a Ask<'a>,
    left: usize,
    until: Instant,
}

impl Walk<'_> {
    fn inside(&mut self, of: &Id) -> Vec<Node> {
        let mut l = Vec::new();
        if self.left == 0 || Instant::now() > self.until {
            return l;
        }
        for id in of.children(self.bus).into_iter().take(100) {
            if self.left == 0 || Instant::now() > self.until {
                break;
            }
            self.left -= 1;
            l.extend(Node::ask(self.bus, id, of));
        }
        l
    }
}

/// Everything that shows in one window, in the order of the program.
fn contents(walk: &mut Walk, app: &str, window: &Node, nodes: &[Node], request: &str) -> Read {
    let mut under: HashMap<&Id, Vec<&Node>> = HashMap::new();
    for n in nodes {
        under.entry(&n.parent).or_default().push(n);
    }
    let bus = walk.bus;
    let mut r = Read { sight: Sight { app: app.to_owned(), title: window.name.clone(), ..Sight::default() }, ..Read::default() };
    let number = window.id.path.rsplit('/').next().and_then(|n| n.parse().ok());
    r.sight.window = number.unwrap_or(1);
    let (mut left, mut had, mut asked, mut links) = (vec![window.clone()], HashSet::new(), 0, 0);
    while let Some(n) = left.pop() {
        if !had.insert(n.id.clone()) || r.sight.spots.len() >= MOST {
            continue;
        }
        if n.role == TERMINAL {
            return Read { sight: barred(YOURS.to_owned(), (app, &window.name, "terminal"), request), ..Read::default() };
        }
        if n.role == PAGE && r.sight.address.is_empty() {
            r.sight.address = address(bus, &n.id);
            if let Some(why) = private(app, &window.name, &r.sight.address, request) {
                return Read { sight: barred(why, (app, &window.name, &r.sight.address), request), ..Read::default() };
            }
        }
        match under.get(&n.id) {
            Some(l) => left.extend(l.iter().rev().filter(|n| n.is(SHOWING)).map(|n| (*n).clone())),
            None if n.leaf => {}
            None => left.extend(walk.inside(&n.id).into_iter().rev()),
        }
        let seen = |kind: &str| Seen {
            id: n.id.clone(),
            parent: n.parent.clone(),
            role: n.role,
            kind: kind.to_owned(),
            name: n.name.clone(),
            window: window.id.clone(),
            title: window.name.clone(),
            place: Area::default(),
        };
        if n.role == SCROLL_BAR && n.is(VERTICAL) {
            r.bars.push(seen(""));
        }
        let Some(kind) = kind(&n).filter(|_| n.id != window.id) else { continue };
        let secret = n.role == PASSWORD || kind == "campo" && secret(&n.name);
        let mut value = String::new();
        if kind == "campo" && !secret && asked < 20 {
            asked += 1;
            let said = n.id.call(bus, "Text.GetText", &["ii", "0", "200"]).ok();
            value = said.as_ref().and_then(first).and_then(Json::str).unwrap_or("").to_owned();
        }
        // Where a link of a page goes. Each one takes a question of its own.
        let mut url = String::new();
        if kind == "link" && !r.sight.address.is_empty() && !n.name.is_empty() && links < 80 {
            links += 1;
            let said = n.id.call(bus, "Hyperlink.GetURI", &["i", "0"]).ok();
            url = said.as_ref().and_then(first).and_then(Json::str).unwrap_or("").to_owned();
        }
        let off = !n.is(ENABLED) && !n.is(SENSITIVE);
        let spot = Spot { kind: kind.to_owned(), name: n.name.clone(), value, secret, off, mark: mark(&n, kind), url, ..Spot::default() };
        if add(&mut r.sight, spot) {
            if n.is(FOCUSED) {
                r.focus = Some(r.seen.len());
            }
            r.seen.push(seen(kind));
        }
    }
    let places = places(bus, &r.seen);
    for ((spot, seen), place) in r.sight.spots.iter_mut().zip(&mut r.seen).zip(places) {
        (spot.place, seen.place) = (place, place);
    }
    r.sight.place = place(bus, &window.id).unwrap_or_default();
    r.sight.focus = r.focus.map(|i| r.sight.spots[i].clone());
    r
}

/// The address of a page, that says more about what it is than its title.
fn address(bus: &Ask, page: &Id) -> String {
    let ask = |name: &str| {
        let r = page.call(bus, "Document.GetAttributeValue", &["s", name]).ok()?;
        first(&r)?.str().filter(|s| !s.is_empty()).map(str::to_owned)
    };
    ask("DocURL").or_else(|| ask("URI")).unwrap_or_default()
}

/// Where each thing is on the screen. Each one is a question, so several are asked at once, and what does not come in time
/// stays without a place.
fn places(bus: &Ask, seen: &[Seen]) -> Vec<Area> {
    let (next, all, until) = (AtomicUsize::new(0), Mutex::new(vec![Area::default(); seen.len()]), Instant::now() + PLACES);
    let work = || {
        while let Some((i, s)) = Some(next.fetch_add(1, Ordering::Relaxed)).and_then(|i| Some((i, seen.get(i)?))) {
            if Instant::now() > until {
                break;
            }
            if let Some(place) = place(bus, &s.id) {
                all.lock().unwrap_or_else(PoisonError::into_inner)[i] = place;
            }
        }
    };
    std::thread::scope(|s| {
        for _ in 0..seen.len().min(8) {
            s.spawn(work);
        }
    });
    all.into_inner().unwrap_or_else(PoisonError::into_inner)
}

fn place(bus: &Ask, id: &Id) -> Option<Area> {
    place_by(bus, id, "0")
}

/// The same, counted from the corner of the screen ("0") or of the window ("1"): `AtspiCoordType`.
fn place_by(bus: &Ask, id: &Id, from: &str) -> Option<Area> {
    let r = id.call(bus, "Component.GetExtents", &["u", from]).ok()?;
    let n: Vec<i32> = first(&r)?.list().iter().filter_map(Json::number).map(|n| n as i32).collect();
    // What is not drawn says that it has no size, or a place that does not exist.
    let &[x, y, w, h] = n.as_slice() else { return None };
    (w > 0 && h > 0 && x > i32::MIN / 2 && y > i32::MIN / 2).then_some(Area { x, y, w, h })
}

/// The screen of Linux.
pub struct Linux {
    bus: Option<Arc<Ask<'static>>>,
    stop: Stop,
    /// The things of the last look, the main window first.
    seen: Vec<Seen>,
    focus: Option<usize>,
    bars: Vec<Seen>,
    /// The window it works in. It goes on being the same one while the person answers in the terminal.
    target: Option<Id>,
    /// It was asked for by its name, so it counts also when another one is in front.
    pinned: bool,
    /// The keys that are down.
    held: Vec<u32>,
    /// This desktop lets one program press keys in another by itself. Without it, the portals ask the person.
    keys: bool,
    /// The line to the X server, or why there is none. It is opened the first time it is needed.
    x: Option<Result<x11::X, String>>,
    /// The line to the portals, the same way.
    portal: Option<Result<portal::Portal, String>>,
    /// The system asked the person something since the last look, so the screen may be another one.
    asked: bool,
    /// The longest side of the pictures.
    most: usize,
    /// The title of the window of the last look, and where it was.
    whole: (String, Area),
    /// Where the mouse of the person was before it was put over something, and where it was left.
    hover: Option<((i32, i32), (i32, i32))>,
}

impl Linux {
    pub fn new(stop: &Stop) -> Linux {
        let says = |name: &str| std::env::var(name).unwrap_or_default();
        let keys = !says("DISPLAY").is_empty() && says("WAYLAND_DISPLAY").is_empty() && says("XDG_SESSION_TYPE") != "wayland";
        Linux { bus: None, stop: stop.clone(), seen: Vec::new(), focus: None, bars: Vec::new(), target: None, pinned: false, held: Vec::new(), keys, x: None, portal: None, asked: false, most: crate::picture::SIDE, whole: Default::default(), hover: None }
    }

    fn bus(&mut self) -> Result<Arc<Ask<'static>>, String> {
        if let Some(bus) = &self.bus {
            return Ok(Arc::clone(bus));
        }
        let bus = connect(&self.stop)?;
        self.bus = Some(Arc::clone(&bus));
        Ok(bus)
    }

    /// Which window is worked in: the one in front, unless another was asked for by name or the front is the terminal where
    /// the person answers. The place of its program, and of the window in it.
    fn choose(&self, all: &[Program]) -> Option<(usize, usize)> {
        let find = |good: &dyn Fn(&Node) -> bool| {
            all.iter().enumerate().find_map(|(i, p)| p.windows.iter().find(|w| good(&p.nodes[**w])).map(|w| (i, *w)))
        };
        let target = find(&|n| self.target.as_ref() == Some(&n.id));
        let front = find(&|n| n.is(ACTIVE));
        if self.pinned { target.or(front) } else { front.or(target) }
    }
}

impl Hands for Linux {
    fn look(&mut self, request: &str) -> Result<Sight, String> {
        (self.seen, self.focus, self.bars, self.asked) = (Vec::new(), None, Vec::new(), false);
        self.unhover();
        let bus = self.bus()?;
        let bus = &*bus;
        let all = programs(bus, request);
        if all.is_empty() {
            return Ok(closed(SILENT.to_owned()));
        }
        let chosen = self.choose(&all);
        let mut others = Vec::new();
        for (i, p) in all.iter().enumerate() {
            // The ones of the program in front are read beside it.
            let far = p.windows.iter().filter(|_| chosen.is_none_or(|(c, _)| c != i)).map(|w| &p.nodes[*w]);
            let shown = far.filter(|w| !w.name.is_empty() && private(&p.app, &w.name, "", request).is_none());
            others.extend(shown.map(|w| short(&w.name, 60)));
        }
        others.truncate(8);
        let Some((i, w)) = chosen else {
            let open = if others.is_empty() { String::new() } else { format!(" Abertas: {}.", others.join("; ")) };
            return Ok(Sight { others, ..closed(format!("{NOBODY}{open}")) });
        };
        let (p, one) = (&all[i], &all[i].nodes[w]);
        self.target = Some(one.id.clone());
        if let Some(why) = private(&p.app, &one.name, "", request) {
            return Ok(Sight { others, ..barred(why, (&p.app, &one.name, ""), request) });
        }
        let mut walk = Walk { bus, left: WALK.0, until: Instant::now() + WALK.1 };
        let mut main = contents(&mut walk, &p.app, one, &p.nodes, request);
        if main.sight.shut.is_some() {
            return Ok(Sight { others, ..main.sight });
        }
        let beside = p.windows.iter().filter(|x| **x != w).map(|x| &p.nodes[*x]);
        for side in beside.filter(|w| private(&p.app, &w.name, "", request).is_none()).take(4) {
            let r = contents(&mut walk, &p.app, side, &p.nodes, request);
            if r.sight.shut.is_none() {
                main.sight.sides.push(Sight { kin: true, deep: 1, ..r.sight });
                main.seen.extend(r.seen);
            }
        }
        // Of the other programs, only the windows that the request talks about: something may be read there, or taken there.
        let far = all.iter().enumerate().filter(|(k, _)| *k != i).flat_map(|(_, p)| p.windows.iter().map(move |x| (p, &p.nodes[*x])));
        for (p, side) in far.filter(|(p, w)| !w.name.is_empty() && private(&p.app, &w.name, "", request).is_none() && names(&p.app, &w.name, request)) {
            if main.sight.sides.len() >= 4 {
                break;
            }
            let r = contents(&mut walk, &p.app, side, &p.nodes, request);
            if r.sight.shut.is_none() {
                others.retain(|o| *o != short(&side.name, 60));
                main.sight.sides.push(Sight { deep: 2, ..r.sight });
                main.seen.extend(r.seen);
            }
        }
        main.sight.others = others;
        self.whole = (one.name.clone(), main.sight.place);
        (self.seen, self.focus, self.bars) = (main.seen, main.focus, main.bars);
        Ok(main.sight)
    }

    fn click(&mut self, at: usize, how: Click) -> Result<(), Lost> {
        self.press(at, how)
    }

    fn write(&mut self, at: usize, text: &str) -> Result<(), Lost> {
        self.fill(at, text)
    }

    fn drag(&mut self, from: usize, to: usize) -> Result<(), Lost> {
        self.carry(from, to)
    }

    fn hover(&mut self, at: usize) -> Result<(), Lost> {
        self.over(at)
    }

    fn busy(&mut self) -> bool {
        // On Wayland nobody says where the mouse is.
        if !self.keys {
            return false;
        }
        let Ok(x) = self.x() else { return false };
        let Ok((was, down)) = x.mouse() else { return false };
        std::thread::sleep(Duration::from_millis(60));
        down || x.mouse().is_ok_and(|(now, down)| down || now != was)
    }

    fn pointer(&mut self) -> Option<Press> {
        let (at, left, right) = self.x().ok().filter(|_| std::env::var_os("WAYLAND_DISPLAY").is_none())?.pressed().ok()?;
        Some(Press { at, left, right })
    }

    fn point(&mut self, at: (i32, i32), how: Click) -> Result<(), Lost> {
        self.touch(at, how)
    }

    fn stroke(&mut self, line: &[(i32, i32)]) -> Result<(), Lost> {
        self.trace(line)
    }

    fn shot(&mut self, request: &str) -> Result<Shot, Lost> {
        let (picture, area) = self.portrait(request)?;
        Ok(Shot { png: picture.fit(self.most).png(), area })
    }

    /// All of them come from one picture: on some desktops each one is asked of the person.
    fn close(&mut self, request: &str, tiles: &[Area]) -> Result<Pieces, Lost> {
        let (picture, area) = self.portrait(request)?;
        Ok(Pieces { pngs: tiles.iter().map(|t| picture.closer(*t).map(|p| p.png())).collect(), area })
    }

    fn wide(&mut self, most: usize) {
        self.most = most;
    }

    fn clips(&mut self) -> Option<u64> {
        if self.keys { self.x().ok()?.clips().ok() } else { self.clips_there() }
    }

    fn clip(&mut self) -> Option<String> {
        if self.keys { self.x().ok()?.clip().ok()? } else { self.portal().ok()?.clip() }
    }

    fn tap(&mut self, keys: &[&str]) -> Result<(), Lost> {
        self.shortcut(keys)
    }

    fn hold(&mut self, key: &str) -> Result<(), Lost> {
        self.down(key)
    }

    fn release(&mut self) {
        self.up();
    }

    fn scroll(&mut self, down: bool, times: u32) -> Result<(), Lost> {
        self.roll(down, times)
    }

    fn open(&mut self, what: &str) -> Result<(), Lost> {
        self.start(what)
    }

    fn front(&mut self, title: &str) -> Result<(), Lost> {
        self.bring(title)
    }

    fn installed(&self) -> (Vec<String>, Option<String>) {
        programs::known()
    }
}


#[cfg(test)]
mod tests;
