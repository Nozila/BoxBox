//! The front window of Linux, as the programs describe it to screen readers (AT-SPI). It is read through `busctl`, that comes
//! with systemd, so no library is needed. Numbers of roles and states: at-spi2-core, atspi/atspi-constants.h.
use crate::screen::{add, closed, private, tool, MOST};
use boxbox_agente::json::Json;
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::short;
use std::collections::{HashMap, HashSet};

const ROOT: &str = "/org/a11y/atspi/accessible/root";
const TOOL: &str = "/usr/bin/busctl";
const SAFE: [&str; 2] = ["DBUS_SESSION_BUS_ADDRESS", "XDG_RUNTIME_DIR"];
const NOBODY: &str = "Não encontrei a janela da frente. Ela pode ser particular, como um terminal, ou não se descrever para o sistema.";

const ACTIVE: u32 = 1;
const CHECKED: u32 = 4;
const EDITABLE: u32 = 7;
const ENABLED: u32 = 8;
const FOCUSED: u32 = 12;
const PRESSED: u32 = 20;
const SELECTED: u32 = 23;
const SENSITIVE: u32 = 24;
const SHOWING: u32 = 25;

/// One question to the bus: the words after `busctl --json=short`. None when there was no answer.
type Bus<'a> = &'a dyn Fn(&[&str]) -> Option<Json>;

pub fn front(request: &str) -> Result<Sight, String> {
    let ask = |bus: &str, words: &[&str]| -> Result<Json, String> {
        let all: Vec<&str> = [bus, "--json=short"].iter().chain(words).copied().collect();
        Json::read(tool(TOOL, &all, &SAFE, 8)?.trim()).ok_or_else(|| "o busctl respondeu de um jeito que eu não entendi".to_owned())
    };
    let r = ask("--user", &["call", "org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus", "GetAddress"]);
    let r = r.map_err(|e| format!("Não consegui falar com a acessibilidade deste Linux: {e}"))?;
    let address = first(&r).and_then(Json::str).unwrap_or("").to_owned();
    if address.is_empty() {
        return Err("A acessibilidade deste Linux está desligada. Ligue nos ajustes do sistema e tente de novo.".to_owned());
    }
    let bus = format!("--address={address}");
    read(&|words| ask(&bus, words).ok(), request)
}

/// The first thing that a call gave back.
fn first(r: &Json) -> Option<&Json> {
    r.get("data")?.list().first()
}

struct Node {
    path: String,
    parent: String,
    role: u32,
    name: String,
    states: u64,
}

impl Node {
    fn is(&self, state: u32) -> bool {
        self.states >> state & 1 == 1
    }

    /// A frame, a dialog, an alert, a window to choose files.
    fn window(&self) -> bool {
        matches!(self.role, 2 | 9 | 16 | 19 | 22 | 23 | 69)
    }
}

/// One line of `org.a11y.atspi.Cache.GetItems`: the new form counts the children, the old one lists them.
fn node(x: &Json) -> Option<Node> {
    let l = x.list();
    let path = |i: usize| l.get(i).and_then(|r| r.list().get(1)).and_then(Json::str).map(str::to_owned);
    let at = if l.get(3)?.number().is_some() { 6 } else { 5 };
    let whole = |j: &Json| j.number().filter(|n| *n >= 0.0).map(|n| n as u32);
    let bits = l.get(at + 3)?.list().iter().take(2).enumerate();
    let states = bits.fold(0, |all, (i, b)| all | u64::from(whole(b).unwrap_or(0)) << (32 * i));
    Some(Node { path: path(0)?, parent: path(2)?, role: whole(l.get(at + 1)?)?, name: l.get(at)?.str()?.trim().to_owned(), states })
}

fn kind(n: &Node) -> Option<&'static str> {
    Some(match n.role {
        43 | 62 => "botão",
        7 | 8 => "caixa",
        44 | 45 => "opção",
        33 | 35 => "menu",
        11 => "lista",
        40 | 52 | 76 | 77 | 79 => "campo",
        61 if n.is(EDITABLE) => "campo",
        13 | 26 | 32 | 56 => "item",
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

/// The front window, the others of the same program that show, and the titles of the rest.
pub fn read(bus: Bus, request: &str) -> Result<Sight, String> {
    let r = bus(&["call", "org.a11y.atspi.Registry", ROOT, "org.a11y.atspi.Accessible", "GetChildren"]);
    let programs = r.as_ref().and_then(first).map(Json::list).unwrap_or_default();
    let mut names: Vec<&str> = programs.iter().filter_map(|p| p.list().first()?.str()).collect();
    names.dedup();
    let (mut front, mut others): (Option<Sight>, Vec<String>) = (None, Vec::new());
    for own in names.into_iter().take(60) {
        let said = bus(&["get-property", own, ROOT, "org.a11y.atspi.Accessible", "Name"]);
        let app = said.as_ref().and_then(|r| r.get("data")).and_then(Json::str).unwrap_or("").to_owned();
        // What is private is not even read.
        if private(&app, "", request).is_some() {
            continue;
        }
        let Some(r) = bus(&["call", own, "/org/a11y/atspi/cache", "org.a11y.atspi.Cache", "GetItems"]) else { continue };
        let nodes: Vec<Node> = first(&r).map(Json::list).unwrap_or_default().iter().filter_map(node).collect();
        let at: HashMap<&str, usize> = nodes.iter().enumerate().map(|(i, n)| (n.path.as_str(), i)).collect();
        let top = |n: &&Node| n.window() && n.is(SHOWING) && at.get(n.parent.as_str()).is_none_or(|p| nodes[*p].role == 75);
        let windows: Vec<&Node> = nodes.iter().filter(top).collect();
        let Some(one) = windows.iter().find(|w| w.is(ACTIVE)).filter(|_| front.is_none()) else {
            let shown = windows.iter().filter(|w| !w.name.is_empty() && private(&app, &w.name, request).is_none());
            others.extend(shown.map(|w| short(&w.name, 60)));
            continue;
        };
        if let Some(why) = private(&app, &one.name, request) {
            front = Some(closed(why));
            continue;
        }
        let window = |w: &Node| contents(bus, own, &app, w, &nodes);
        let mut s = window(one);
        let beside = windows.iter().filter(|w| w.path != one.path && private(&app, &w.name, request).is_none());
        s.sides = beside.take(4).map(|w| Sight { kin: true, deep: 1, ..window(w) }).collect();
        front = Some(s);
    }
    let mut s = front.ok_or_else(|| NOBODY.to_owned())?;
    if s.shut.is_none() {
        others.truncate(8);
        s.others = others;
    }
    Ok(s)
}

/// Everything that shows in one window, in the order of the program.
fn contents(bus: Bus, own: &str, app: &str, window: &Node, nodes: &[Node]) -> Sight {
    let mut under: HashMap<&str, Vec<usize>> = HashMap::new();
    for (i, n) in nodes.iter().enumerate() {
        under.entry(&n.parent).or_default().push(i);
    }
    let mut s = Sight { app: app.to_owned(), title: window.name.clone(), ..Sight::default() };
    let number = window.path.rsplit('/').next().and_then(|n| n.parse().ok());
    s.window = number.unwrap_or(1);
    let (mut left, mut seen, mut asked) = (vec![window.path.as_str()], HashSet::new(), 0);
    while let Some(path) = left.pop() {
        if !seen.insert(path) || s.spots.len() >= MOST {
            continue;
        }
        for i in under.get(path).into_iter().flatten().rev().filter(|i| nodes[**i].is(SHOWING)) {
            left.push(&nodes[*i].path);
        }
        let Some(n) = nodes.iter().find(|n| n.path == path && path != window.path) else { continue };
        let Some(kind) = kind(n) else { continue };
        let secret = n.role == 40;
        let mut value = String::new();
        if kind == "campo" && !secret && asked < 20 {
            asked += 1;
            let r = bus(&["call", own, path, "org.a11y.atspi.Text", "GetText", "ii", "0", "200"]);
            value = r.as_ref().and_then(first).and_then(Json::str).unwrap_or("").to_owned();
        }
        let off = !n.is(ENABLED) && !n.is(SENSITIVE);
        let spot = Spot { kind: kind.to_owned(), name: n.name.clone(), value, secret, off, mark: mark(n, kind), ..Spot::default() };
        add(&mut s, spot, n.is(FOCUSED));
    }
    s
}

#[cfg(test)]
mod tests {
    use super::*;

    fn bits(states: &[u32]) -> String {
        let all = states.iter().fold(0u64, |a, s| a | 1 << s);
        format!("[{},{}]", all & 0xFFFF_FFFF, all >> 32)
    }

    fn item(id: &str, parent: &str, role: u32, name: &str, states: &[u32]) -> String {
        let r = |p: &str| format!("[\":1.5\",\"/org/a11y/atspi/accessible/{p}\"]");
        format!("[{},{},{},0,0,[\"org.a11y.atspi.Accessible\"],\"{name}\",{role},\"\",{}]", r(id), r("root"), r(parent), bits(states))
    }

    const ON: [u32; 3] = [ENABLED, SENSITIVE, SHOWING];

    fn program(title: &str) -> String {
        let with = |more: &[u32]| [&ON[..], more].concat();
        let items = [
            item("root", "null", 75, "Notas", &[]),
            item("1", "root", 23, title, &with(&[ACTIVE])),
            item("2", "1", 39, "", &ON),
            item("3", "2", 43, "Salvar", &ON),
            item("4", "2", 79, "Título", &with(&[FOCUSED, EDITABLE])),
            item("5", "2", 40, "Chave", &ON),
            item("6", "2", 7, "Fixar", &with(&[CHECKED])),
            item("7", "2", 43, "Escondido", &[ENABLED]),
            item("8", "2", 43, "Desfazer", &[SHOWING]),
            item("9", "root", 16, "Aviso", &ON),
            item("10", "9", 43, "Agora não", &ON),
        ];
        format!("{{\"type\":\"a((so)(so)(so)iiassusau)\",\"data\":[[{}]]}}", items.join(","))
    }

    fn look(title: &'static str) -> (Result<Sight, String>, Vec<String>) {
        let asked = std::cell::RefCell::new(Vec::new());
        let bus = |words: &[&str]| {
            asked.borrow_mut().push(words.join(" "));
            let says = match words {
                [.., "GetChildren"] => format!("{{\"type\":\"a(so)\",\"data\":[[[\":1.4\",\"{ROOT}\"],[\":1.5\",\"{ROOT}\"]]]}}"),
                ["get-property", ":1.4", ..] => r#"{"type":"s","data":"gnome-terminal-server"}"#.to_owned(),
                ["get-property", ..] => r#"{"type":"s","data":"Notas"}"#.to_owned(),
                [.., "GetItems"] => program(title),
                [.., "GetText", "ii", "0", "200"] => r#"{"type":"s","data":["Compras"]}"#.to_owned(),
                _ => return None,
            };
            Json::read(&says)
        };
        let s = read(&bus, "");
        (s, asked.into_inner())
    }

    #[test]
    fn reads_the_front_window_and_the_one_beside() {
        let (s, asked) = look("Lista da Marina");
        let s = s.expect("a window");
        let names: Vec<&str> = s.spots.iter().map(|x| x.name.as_str()).collect();
        assert_eq!((s.app.as_str(), s.title.as_str()), ("Notas", "Lista da Marina"));
        assert_eq!(names, ["Salvar", "Título", "Chave", "Fixar", "Desfazer"]);
        assert_eq!((s.spots[1].value.as_str(), s.spots[3].mark.as_deref()), ("Compras", Some("marcada")));
        assert!(s.spots[2].secret && s.spots[2].value.is_empty() && s.spots[4].off && !s.spots[0].off);
        assert_eq!(s.focus.as_ref().map(|f| f.name.as_str()), Some("Título"));
        assert_eq!((s.sides[0].title.as_str(), s.sides[0].spots[0].name.as_str(), s.sides[0].kin), ("Aviso", "Agora não", true));
        // The terminal was asked for its name and nothing else, and nobody asked for the password.
        assert_eq!(asked.iter().filter(|a| a.contains(":1.4")).count(), 1);
        assert!(!asked.iter().any(|a| a.contains("accessible/5 ")));
    }

    #[test]
    fn a_private_window_says_only_why() {
        let s = look("Nubank").0.expect("a window");
        assert!(s.shut.is_some() && s.title.is_empty() && s.spots.is_empty() && s.sides.is_empty());
        assert_eq!(read(&|_| None, "").err().as_deref(), Some(NOBODY));
    }

    /// Older versions list the children instead of counting them.
    #[test]
    fn the_old_form_is_also_read() {
        let old = r#"[[":1.5","/a/3"],[":1.5","/a/root"],[":1.5","/a/1"],[[":1.5","/a/4"]],["x"],"Salvar",43,"",[33554688,0]]"#;
        let n = node(&Json::read(old).expect("JSON")).expect("a thing");
        assert_eq!((n.name.as_str(), n.role, n.parent.as_str()), ("Salvar", 43, "/a/1"));
        assert!(n.is(SHOWING) && n.is(ENABLED) && !n.is(FOCUSED));
        assert!(node(&Json::Null).is_none());
    }
}
