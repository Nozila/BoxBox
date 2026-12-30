//! A desktop that does not exist, that answers like AT-SPI does.
use crate::screen::HIDDEN;
use super::x11::tests::{screen, see, Paint, Pane, ROOT as ROOT_WINDOW};
use super::*;
use boxbox_agente::hands::Click;
use std::collections::BTreeMap;

const ON: [u32; 3] = [ENABLED, SENSITIVE, SHOWING];

#[derive(Debug, Clone, Default)]
struct Thing {
    parent: &'static str,
    role: u32,
    name: String,
    states: Vec<u32>,
    actions: &'static [&'static str],
    text: String,
    /// The value of a bar, from 0 to 1000.
    value: f64,
    /// Larger than the others.
    size: Option<(i32, i32)>,
    /// Somewhere else.
    at: Option<(i32, i32)>,
    /// It does not come to the front when it is asked to.
    stays: bool,
}

/// One program, the terminal and whatever was asked of them.
struct Desk {
    things: Mutex<BTreeMap<u32, (String, Thing)>>,
    asked: Mutex<Vec<String>>,
    /// It keeps the list of its things ready.
    cache: bool,
}

fn number(path: &str) -> u32 {
    path.rsplit('/').next().and_then(|n| n.parse().ok()).unwrap_or(0)
}

fn path(n: u32) -> String {
    if n == 0 { ROOT.to_owned() } else { format!("/org/a11y/atspi/accessible/{n}") }
}

fn said(data: &str) -> Result<Json, Trouble> {
    Json::read(&format!("{{\"type\":\"x\",\"data\":{data}}}")).ok_or_else(|| Trouble::Said(format!("not JSON: {data}")))
}

fn words_of(states: &[u32]) -> String {
    let all = states.iter().fold(0u64, |a, s| a | 1 << s);
    format!("[{},{}]", all & 0xFFFF_FFFF, all >> 32)
}

impl Desk {
    fn new(title: &str, cache: bool) -> Arc<Desk> {
        let with = |more: &[u32]| [&ON[..], more].concat();
        let t = |parent: &'static str, role, name: &str, states: Vec<u32>, actions| Thing { parent, role, name: name.to_owned(), states, actions, ..Thing::default() };
        let all: Vec<(u32, Thing)> = vec![
            (1, t("0", 23, title, with(&[ACTIVE]), &[])),
            (2, t("1", 39, "", ON.to_vec(), &[])),
            (3, t("2", 43, "Salvar", ON.to_vec(), &["click"])),
            (4, Thing { text: "Compras".to_owned(), ..t("2", 79, "Título", with(&[FOCUSED, EDITABLE]), &["activate"]) }),
            (5, t("2", PASSWORD, "Chave", ON.to_vec(), &["activate"])),
            (6, t("2", 7, "Fixar", with(&[CHECKED]), &["click"])),
            (7, t("2", 43, "Escondido", vec![ENABLED], &["click"])),
            (8, t("2", 43, "Desfazer", vec![SHOWING], &["click"])),
            (11, t("2", 32, "Bia", ON.to_vec(), &[])),
            (12, t("2", 29, "Oi", ON.to_vec(), &[])),
            (13, t("2", SCROLL_BAR, "", with(&[VERTICAL]), &[])),
            (9, t("0", 16, "Aviso", ON.to_vec(), &[])),
            (10, t("9", 43, "Agora não", ON.to_vec(), &["click"])),
        ];
        let things = all.into_iter().map(|(n, t)| (n, (path(n), t))).collect();
        Arc::new(Desk { things: Mutex::new(things), asked: Mutex::default(), cache })
    }

    fn change(&self, n: u32, how: impl FnOnce(&mut Thing)) {
        how(&mut self.things.lock().expect("things").get_mut(&n).expect("a thing").1);
    }

    fn get(&self, n: u32) -> Thing {
        self.things.lock().expect("things")[&n].1.clone()
    }

    fn asked(&self) -> Vec<String> {
        self.asked.lock().expect("asked").clone()
    }

    /// What was done, and not only asked.
    fn did(&self) -> Vec<String> {
        let does = ["DoAction", "SetTextContents", "SelectChild", "GrabFocus", "set-property", "GenerateKeyboardEvent"];
        self.asked().into_iter().filter(|a| does.iter().any(|d| a.contains(d))).collect()
    }

    fn answer(&self, words: &[&str]) -> Result<Json, Trouble> {
        self.asked.lock().expect("asked").push(words.join(" "));
        // From 100 on they are of a folder that is open beside.
        let own = |n: u32| format!("[\":1.{}\",\"{}\"]", if n < 100 { 5 } else { 6 }, path(n));
        let mut all = self.things.lock().expect("things");
        let no = || Err(Trouble::Said("Unknown method".to_owned()));
        match words {
            [_, "org.a11y.atspi.Registry", _, _, "GetChildren"] => {
                let more = if all.contains_key(&100) { format!(",[\":1.6\",\"{ROOT}\"]") } else { String::new() };
                return said(&format!("[[[\":1.4\",\"{ROOT}\"],[\":1.5\",\"{ROOT}\"]{more}]]"));
            }
            [_, "org.a11y.atspi.Registry", ..] => return Ok(Json::Null),
            ["get-property", ":1.4", ..] => return said("\"gnome-terminal-server\""),
            [_, ":1.6", _, _, "GetItems"] => return no(),
            [_, _, _, _, "GetItems"] if !self.cache => return no(),
            [_, _, _, _, "GetItems"] => {
                let item = |(n, (_, t)): (&u32, &(String, Thing))| {
                    let kids = all.values().filter(|x| number(x.1.parent) == *n).count();
                    format!("[{},{},{},0,{kids},[\"x\"],\"{}\",{},\"\",{}]", own(*n), own(0), own(number(t.parent)), t.name, t.role, words_of(&t.states))
                };
                let root = format!("[{},{},{},0,2,[\"x\"],\"Notas\",{PROGRAM},\"\",[0,0]]", own(0), own(0), own(99));
                let items: Vec<String> = std::iter::once(root).chain(all.iter().filter(|(n, _)| **n < 100).map(item)).collect();
                return said(&format!("[[{}]]", items.join(",")));
            }
            _ => {}
        }
        let n = number(words[2]);
        let (what, rest) = (words[4], &words[5..]);
        if n == 0 && words[1] == ":1.6" {
            return match what {
                "Name" => said("\"org.gnome.Nautilus\""),
                "GetChildren" => said(&format!("[[{}]]", own(100))),
                _ => no(),
            };
        }
        if n == 0 {
            return match what {
                "Name" => said("\"Notas\""),
                "GetChildren" => said(&format!("[[{},{}]]", own(1), own(9))),
                _ => no(),
            };
        }
        let kids: Vec<u32> = all.iter().filter(|(_, x)| number(x.1.parent) == n).map(|(k, _)| *k).collect();
        let Some((_, t)) = all.get_mut(&n) else { return no() };
        match (what, rest) {
            ("Name", _) => said(&format!("\"{}\"", t.name)),
            ("GetRole", _) => said(&format!("[{}]", t.role)),
            ("GetState", _) => said(&format!("[{}]", words_of(&t.states))),
            ("GetChildren", _) => said(&format!("[[{}]]", kids.into_iter().map(own).collect::<Vec<_>>().join(","))),
            ("GetIndexInParent", _) => said("[6]"),
            ("GetText", _) => said(&format!("[\"{}\"]", t.text.replace('"', "\\\""))),
            ("GetExtents", ["u", _]) if n == 1 => said("[[0,0,600,440]]"),
            ("GetExtents", ["u", _]) => {
                let (w, h) = t.size.unwrap_or((80, 20));
                let (x, y) = t.at.unwrap_or((10, n as i32 * 30));
                said(&format!("[[{x},{y},{w},{h}]]"))
            }
            ("NActions", _) => said(&t.actions.len().to_string()),
            ("GetName", ["i", i]) => said(&format!("[\"{}\"]", t.actions[i.parse::<usize>().expect("a number")])),
            ("DoAction", _) => said("[true]"),
            ("GrabFocus", _) => {
                if !t.stays {
                    t.states.push(ACTIVE);
                }
                said("[true]")
            }
            ("SetTextContents", ["s", text]) => {
                (*text).clone_into(&mut t.text);
                said("[true]")
            }
            ("SelectChild", _) => said("[true]"),
            ("MinimumValue", _) => said("0"),
            ("MaximumValue", _) => said("1000"),
            ("CurrentValue", ["d", v]) => {
                t.value = v.parse().expect("a number");
                Ok(Json::Null)
            }
            ("CurrentValue", _) => said(&t.value.to_string()),
            _ => no(),
        }
    }
}

fn hands(desk: &Arc<Desk>) -> Linux {
    let desk = Arc::clone(desk);
    let bus: Arc<Ask<'static>> = Arc::new(move |words: &[&str]| desk.answer(words));
    Linux { bus: Some(bus), keys: true, portal: Some(Err("não há portal".to_owned())), ..Linux::new(&Stop::default()) }
}

/// The place of a thing in the list the AI reads.
fn at(s: &Sight, name: &str) -> usize {
    let all = s.spots.iter().chain(s.sides.iter().flat_map(|w| &w.spots));
    all.enumerate().find(|(_, x)| x.name == name).map(|(i, _)| i).expect("a thing")
}

#[test]
fn reads_the_front_window_and_the_one_beside() {
    for cache in [true, false] {
        let desk = Desk::new("Lista da Marina", cache);
        let s = hands(&desk).look("").expect("a window");
        let names: Vec<&str> = s.spots.iter().map(|x| x.name.as_str()).collect();
        assert_eq!((s.app.as_str(), s.title.as_str()), ("Notas", "Lista da Marina"));
        assert_eq!(names, ["Salvar", "Título", "Chave", "Fixar", "Desfazer", "Bia", "Oi"], "{cache}");
        assert_eq!((s.spots[1].value.as_str(), s.spots[3].mark.as_deref()), ("Compras", Some("marcada")));
        assert!(s.spots[2].secret && s.spots[2].value.is_empty() && s.spots[4].off && !s.spots[0].off);
        assert_eq!(s.spots[0].place, Area { x: 10, y: 90, w: 80, h: 20 });
        assert_eq!(s.focus.as_ref(), Some(&s.spots[1]));
        assert_eq!((s.sides[0].title.as_str(), s.sides[0].spots[0].name.as_str(), s.sides[0].kin), ("Aviso", "Agora não", true));
        // The terminal was asked for its name and nothing else, and nobody asked for the password.
        let asked = desk.asked();
        assert_eq!(asked.iter().filter(|a| a.contains(":1.4")).count(), 1);
        assert!(!asked.iter().any(|a| a.contains("accessible/5 ") && a.contains("GetText")));
        assert!(desk.did().is_empty());
    }
}

#[test]
fn a_private_window_says_only_why() {
    let desk = Desk::new("Nubank", true);
    let s = hands(&desk).look("").expect("a window");
    assert!(s.shut.is_some() && s.title.is_empty() && s.spots.is_empty() && s.sides.is_empty());
    // A terminal inside a program closes all of it.
    let desk = Desk::new("Projeto", true);
    desk.change(12, |t| t.role = TERMINAL);
    assert_eq!(hands(&desk).look("").expect("a window").shut.as_deref(), Some(YOURS));
    let bus: Arc<Ask<'static>> = Arc::new(|_: &[&str]| Err(Trouble::Late));
    assert_eq!(Linux { bus: Some(bus), ..Linux::new(&Stop::default()) }.look("").expect("nothing").shut.as_deref(), Some(SILENT));
}

/// Older versions list the children instead of counting them.
#[test]
fn the_old_form_is_also_read() {
    let old = r#"[[":1.5","/a/3"],[":1.5","/a/root"],[":1.5","/a/1"],[[":1.5","/a/4"]],["x"],"Salvar",43,"",[33554688,0]]"#;
    let n = node(&Json::read(old).expect("JSON")).expect("a thing");
    assert_eq!((n.name.as_str(), n.role, n.parent.path.as_str(), n.leaf), ("Salvar", 43, "/a/1", false));
    assert!(n.is(SHOWING) && n.is(ENABLED) && !n.is(FOCUSED));
    assert!(node(&Json::Null).is_none());
}

#[test]
fn clicks_and_writes_without_the_mouse() {
    let desk = Desk::new("Lista", true);
    let mut h = hands(&desk);
    let s = h.look("").expect("a window");
    assert_eq!(h.click(at(&s, "Salvar"), Click::Once), Ok(()));
    assert_eq!(h.click(at(&s, "Bia"), Click::Once), Ok(()));
    assert_eq!(h.click(at(&s, "Agora não"), Click::Once), Ok(()));
    // Nothing of it goes through a shell, and nothing is an option.
    let text = "-h; $(ls) \"pão\"";
    assert_eq!(h.write(at(&s, "Título"), text), Ok(()));
    assert_eq!(desk.get(4).text, text);
    let did = desk.did();
    assert!(did[0].contains("accessible/3 ") && did[0].ends_with("DoAction i 0") && did[1].contains("accessible/2 ") && did[1].ends_with("SelectChild i 6"));
    assert!(did[2].contains("accessible/10 ") && did.len() == 4, "{did:?}");
}

#[test]
fn what_cannot_be_done_is_said_and_not_done() {
    let desk = Desk::new("Lista", true);
    let mut h = hands(&desk);
    let s = h.look("").expect("a window");
    for (name, how) in [("Oi", Click::Once), ("Salvar", Click::Right), ("Salvar", Click::Twice)] {
        assert!(matches!(h.click(at(&s, name), how), Err(Lost::Broken(why)) if why.contains(name) && why.contains("Não fiz nada")));
    }
    assert_eq!(h.write(at(&s, "Chave"), "x"), Err(Lost::Broken(crate::screen::SECRET.to_owned())));
    assert!(h.write(at(&s, "Salvar"), "x").is_err() && h.click(99, Click::Once) == Err(Lost::Changed));
    assert!(desk.did().is_empty(), "{:?}", desk.did());
}

/// The same desktop with the screen of the X server under it.
fn painted(desk: &Arc<Desk>, paint: Paint) -> (Linux, Arc<Mutex<Paint>>) {
    let (x, paint) = screen(paint);
    (Linux { x: Some(Ok(x)), ..hands(desk) }, paint)
}

/// What was done and where the mouse stayed. The screen is held once: asking for it twice in one line waits for itself forever.
fn left(paint: &Arc<Mutex<Paint>>) -> (Vec<String>, (i32, i32)) {
    let now = see(paint);
    (now.did.clone(), now.mouse)
}

fn pane(title: &str, class: &str) -> Pane {
    Pane { id: 12, parent: ROOT_WINDOW, place: Area { x: 0, y: 0, w: 600, h: 440 }, title: title.to_owned(), class: class.to_owned(), ..Pane::default() }
}

#[test]
fn drags_with_the_mouse_and_puts_it_back() {
    let desk = Desk::new("Lista", true);
    let paint = || Paint { panes: vec![pane("Lista", "lista\0")], active: 12, mouse: (500, 400), ..Paint::default() };
    let (mut h, seen) = painted(&desk, paint());
    let s = h.look("").expect("a window");
    let (bia, save) = (at(&s, "Bia"), at(&s, "Salvar"));
    assert_eq!(h.drag(bia, save), Ok(()));
    assert_eq!(see(&seen).did, ["botão 3 desce em 50,340", "botão 3 sobe em 50,100"]);
    assert_eq!(see(&seen).mouse, (500, 400));

    // Something came over it on the way: what was taken goes back, and the button goes up there.
    let (mut h, seen) = painted(&desk, Paint { covers_in: Some(6), ..paint() });
    h.look("").expect("a window");
    assert!(matches!(h.drag(bia, save), Err(Lost::Broken(why)) if why.contains("devolvi")));
    assert_eq!(see(&seen).did.last().map(String::as_str), Some("botão 3 sobe em 50,340"));

    let refused = |paint: Paint, from: usize, to: usize, word: &str| {
        let (mut h, seen) = painted(&desk, paint);
        h.look("").expect("a window");
        let r = h.drag(from, to);
        assert!(matches!(&r, Err(Lost::Broken(why)) if why.contains(word)), "{word}: {r:?}");
        assert!(see(&seen).did.is_empty(), "{word}");
    };
    refused(paint(), bia, at(&s, "Chave"), "Senha");
    // The other window of the same program is not on this screen.
    refused(paint(), bia, at(&s, "Agora não"), "confirmar");
    // The end is on no monitor.
    refused(Paint { walls: vec![Area { x: 0, y: 200, w: 640, h: 280 }], ..paint() }, bia, save, "fora dos monitores");
    refused(Paint { down: true, ..paint() }, bia, save, "apertado");
    refused(Paint { panes: vec![pane("Outra", "")], ..paint() }, bia, save, "confirmar");
    refused(Paint { panes: vec![pane("Lista", "gnome-terminal-server\0")], ..paint() }, bia, save, "Terminal");
    let small = Pane { place: Area { x: 0, y: 0, w: 300, h: 220 }, ..pane("Lista", "") };
    refused(Paint { panes: vec![small], ..paint() }, bia, save, "ampliada");
    let over = Pane { id: 20, ..pane("Aviso", "") };
    refused(Paint { panes: vec![pane("Lista", ""), over], ..paint() }, bia, save, "outra janela na frente");

    // The person asked to stop: nothing is dropped anywhere else.
    let (mut h, seen) = painted(&desk, paint());
    h.look("").expect("a window");
    h.stop.press();
    assert_eq!(h.drag(bia, save), Ok(()));
    assert_eq!(see(&seen).did, ["botão 3 desce em 50,340", "botão 3 sobe em 50,340"]);
    // What moved since it was looked at is not the place that the rules saw.
    let (mut h, _seen) = painted(&desk, paint());
    h.look("").expect("a window");
    h.seen[bia].place.y += 5;
    assert_eq!(h.drag(bia, save), Err(Lost::Changed));
    let mut h = Linux { keys: false, ..hands(&desk) };
    h.look("").expect("a window");
    assert!(matches!(h.drag(bia, save), Err(Lost::Broken(why)) if why.contains("Wayland")));
    assert_eq!((h.clips(), h.clip()), (None, None));
}

/// To another window of the same program, and out of a folder that the request talks about.
#[test]
fn drags_from_one_window_to_another() {
    let desk = Desk::new("Lista", true);
    desk.change(9, |t| (t.at, t.size) = (Some((400, 260)), Some((200, 160))));
    desk.change(10, |t| t.at = Some((420, 300)));
    let thing = |parent: &'static str, role, name: &str, at, size| Thing { parent, role, name: name.to_owned(), states: ON.to_vec(), at: Some(at), size: Some(size), ..Thing::default() };
    desk.things.lock().expect("things").extend([
        (100, (path(100), thing("0", 23, "Imagens da Ana", (200, 0), (300, 100)))),
        (101, (path(101), thing("100", 43, "Praia.jpg", (210, 40), (80, 20)))),
    ]);
    let other = |id, title: &str, place| Pane { id, place, ..pane(title, "") };
    let paint = || Paint {
        panes: vec![pane("Lista", ""), other(20, "Aviso", Area { x: 400, y: 260, w: 200, h: 160 }), other(30, "Imagens da Ana", Area { x: 200, y: 0, w: 300, h: 100 })],
        active: 12,
        mouse: (500, 400),
        walls: vec![Area { x: 0, y: 0, w: 320, h: 480 }, Area { x: 320, y: 0, w: 320, h: 480 }],
        ..Paint::default()
    };
    let go = |request: &str, from: &str, to: &str| {
        let (mut h, seen) = painted(&desk, paint());
        let s = h.look(request).expect("a window");
        assert_eq!(s.sides.iter().map(|w| (w.title.as_str(), w.kin)).collect::<Vec<_>>(), [("Aviso", true), ("Imagens da Ana", false)]);
        assert!(s.others.is_empty());
        let r = h.drag(at(&s, from), at(&s, to));
        (r, left(&seen))
    };
    let request = "leva a praia da pasta imagens para a Bia";
    assert_eq!(go(request, "Bia", "Agora não"), (Ok(()), (vec!["botão 3 desce em 50,340".to_owned(), "botão 3 sobe em 460,310".to_owned()], (500, 400))));
    let (r, (did, _)) = go(request, "Bia", "Praia.jpg");
    assert!(matches!(r, Err(Lost::Broken(why)) if why.contains("sai de uma pasta")) && did.is_empty());
    // The desktop of paper does not change which window is active, and the folder has to be that one.
    desk.change(100, |t| t.states.push(ACTIVE));
    desk.change(1, |t| t.states.retain(|s| *s != ACTIVE));
    let (mut h, seen) = painted(&desk, Paint { active: 30, ..paint() });
    let s = h.look("leva a praia para a lista").expect("a window");
    assert_eq!((s.title.as_str(), s.sides[0].title.as_str()), ("Imagens da Ana", "Lista"));
    assert_eq!(h.drag(at(&s, "Praia.jpg"), at(&s, "Bia")), Ok(()));
    assert_eq!(left(&seen), (vec!["botão 3 desce em 250,50".to_owned(), "botão 3 sobe em 50,340".to_owned()], (500, 400)));
    // Nobody talked about the other one: it is only named.
    let s = hands(&desk).look("").expect("a window");
    assert_eq!((s.sides.len(), s.others), (0, vec!["Lista".to_owned(), "Aviso".to_owned()]));
}

#[test]
fn the_mouse_stays_over_it_until_the_next_look() {
    let desk = Desk::new("Lista", true);
    let (mut h, seen) = painted(&desk, Paint { panes: vec![pane("Lista", "")], active: 12, mouse: (500, 400), ..Paint::default() });
    let s = h.look("").expect("a window");
    assert_eq!((h.hover(at(&s, "Salvar")), see(&seen).mouse), (Ok(()), (50, 100)));
    h.look("").expect("a window");
    assert_eq!(left(&seen), (vec![], (500, 400)));
    // The person moved it meanwhile: it is theirs.
    assert_eq!(h.hover(at(&s, "Salvar")), Ok(()));
    see(&seen).mouse = (9, 9);
    h.look("").expect("a window");
    assert_eq!(see(&seen).mouse, (9, 9));
}

#[test]
fn pictures_only_the_window_that_was_seen() {
    let desk = Desk::new("Lista", true);
    let paint = |title: &str, class: &str| Paint { panes: vec![pane(title, class)], active: 12, ..Paint::default() };
    let go = |paint: Paint| {
        let (mut h, _seen) = painted(&desk, paint);
        h.look("").expect("a window");
        h.shot("")
    };
    // It has a password: no picture, whoever asks.
    assert_eq!(go(paint("Lista", "")), Err(Lost::Broken(HIDDEN.to_owned())));
    desk.change(5, |t| t.role = 43);
    let Shot { png, area } = go(paint("Lista", "")).expect("a picture");
    assert_eq!(area, Some(Area { x: 0, y: 0, w: 600, h: 440 }));
    assert!(png.starts_with(&crate::picture::SIGN) && png[16..24] == [0, 0, 2, 88, 0, 0, 1, 184]);
    let (mut h, _seen) = painted(&desk, paint("Lista", ""));
    h.wide(1920);
    h.look("").expect("a window");
    assert!(h.shot("").is_ok_and(|s| s.png[16..24] == [0, 0, 5, 220, 0, 0, 4, 76]));
    // From near, a piece is twice as large as on the screen, whatever the size of the others.
    let near = h.close("", &boxbox_agente::near::TILES).expect("the pieces");
    assert!(near.area == area && near.pngs.len() == 4 && near.pngs.iter().flatten().all(|p| p[16..24] == [0, 0, 2, 160, 0, 0, 1, 238]));
    assert!(go(paint("Outra", "")).is_err() && go(paint("Lista", "keepassxc\0")).is_err());
    let over = Pane { id: 20, ..pane("Aviso", "") };
    assert!(matches!(go(Paint { panes: vec![pane("Lista", ""), over], ..paint("", "") }), Err(Lost::Broken(why)) if why.contains("por cima")));
}

/// What has no name is clicked where the picture shows it, and the mouse goes back to where it was.
#[test]
fn clicks_on_a_point_of_the_window_and_of_no_other() {
    let desk = Desk::new("Lista", true);
    let paint = || Paint { panes: vec![pane("Lista", "")], active: 12, mouse: (500, 400), ..Paint::default() };
    for (how, did) in [
        (Click::Once, vec!["botão 3 desce em 300,20", "botão 3 sobe em 300,20"]),
        (Click::Twice, ["botão 3 desce em 300,20", "botão 3 sobe em 300,20"].repeat(2)),
        (Click::Right, vec!["botão 1 desce em 300,20", "botão 1 sobe em 300,20"]),
    ] {
        let (mut h, seen) = painted(&desk, paint());
        h.look("").expect("a window");
        assert_eq!(h.point((300, 20), how), Ok(()));
        assert_eq!(left(&seen), (did.into_iter().map(str::to_owned).collect::<Vec<_>>(), (500, 400)));
    }
    let refused = |paint: Paint, at: (i32, i32), word: &str| {
        let (mut h, seen) = painted(&desk, paint);
        h.look("").expect("a window");
        let r = h.point(at, Click::Once);
        assert!(matches!(&r, Err(Lost::Broken(why)) if why.contains(word)), "{word}: {r:?}");
        assert!(see(&seen).did.is_empty(), "{word}");
    };
    refused(Paint { down: true, ..paint() }, (300, 20), "apertado");
    let over = Pane { id: 20, ..pane("Aviso", "") };
    refused(Paint { panes: vec![pane("Lista", ""), over], ..paint() }, (300, 20), "outra janela na frente");
    let small = Pane { place: Area { x: 0, y: 0, w: 300, h: 220 }, ..pane("Lista", "") };
    refused(Paint { panes: vec![small], ..paint() }, (100, 20), "ampliada");
    refused(paint(), (20, 155), "Senha");
    // Outside the window, after what was there moved, and after the window did.
    let (mut h, seen) = painted(&desk, paint());
    let s = h.look("").expect("a window");
    assert_eq!(h.point((620, 20), Click::Once), Err(Lost::Changed));
    h.seen[at(&s, "Bia")].place.x += 5;
    let bia = s.spots[at(&s, "Bia")].place;
    assert_eq!(h.point((bia.x + 20, bia.y + 5), Click::Once), Err(Lost::Changed));
    h.whole.1.x += 1;
    assert_eq!(h.point((300, 20), Click::Once), Err(Lost::Changed));
    assert!(see(&seen).did.is_empty());
}

/// A line of the picture: the button goes down at the beginning and up at the end, and both have to be of the window.
#[test]
fn holds_the_button_along_a_line() {
    let desk = Desk::new("Lista", true);
    let paint = || Paint { panes: vec![pane("Lista", "")], active: 12, mouse: (500, 400), ..Paint::default() };
    let line: Vec<(i32, i32)> = (0..30).map(|i| (300 + 5 * i, 20)).collect();
    let (mut h, seen) = painted(&desk, paint());
    h.look("").expect("a window");
    assert_eq!(h.stroke(&line), Ok(()));
    assert_eq!(left(&seen), (vec!["botão 3 desce em 300,20".to_owned(), "botão 3 sobe em 445,20".to_owned()], (500, 400)));

    // Another window came over it: what was taken goes back.
    let (mut h, seen) = painted(&desk, Paint { covers_in: Some(6), ..paint() });
    h.look("").expect("a window");
    assert!(matches!(h.stroke(&line), Err(Lost::Broken(why)) if why.contains("devolvi")));
    assert_eq!(see(&seen).did.last().map(String::as_str), Some("botão 3 sobe em 300,20"));

    let refused = |paint: Paint, line: &[(i32, i32)]| {
        let (mut h, seen) = painted(&desk, paint);
        h.look("").expect("a window");
        let r = h.stroke(line);
        assert!(r.is_err() && see(&seen).did.is_empty(), "{r:?}");
        format!("{r:?}")
    };
    assert!(refused(Paint { down: true, ..paint() }, &line).contains("apertado"));
    let over = Pane { id: 20, ..pane("Aviso", "") };
    assert!(refused(Paint { panes: vec![pane("Lista", ""), over], ..paint() }, &line).contains("outra janela na frente"));
    assert!(refused(paint(), &[(300, 20), (20, 155)]).contains("Senha"));
    assert!(refused(paint(), &[(300, 20), (620, 20)]).contains("Changed") && refused(paint(), &[]).contains("Changed"));
}

/// Between the look and the hand the program changed: what is there now is not what the yes was for.
#[test]
fn what_changed_is_not_touched() {
    let changes: [fn(&Desk); 5] = [
        |d| d.change(3, |t| t.name = "Excluir".to_owned()),
        |d| d.change(3, |t| t.states = vec![ENABLED]),
        |d| d.change(3, |t| t.states = vec![SHOWING]),
        |d| d.change(3, |t| t.role = PASSWORD),
        |d| d.change(1, |t| t.name = "Outra".to_owned()),
    ];
    for change in changes {
        let desk = Desk::new("Lista", true);
        let mut h = hands(&desk);
        let s = h.look("").expect("a window");
        change(&desk);
        assert_eq!(h.click(at(&s, "Salvar"), Click::Once), Err(Lost::Changed));
        assert!(desk.did().is_empty());
    }
}

#[test]
fn keys_go_down_and_up_and_only_to_the_window_that_was_seen() {
    let desk = Desk::new("Lista", true);
    let mut h = hands(&desk);
    h.look("").expect("a window");
    assert_eq!(h.tap(&["ctrl", "shift", "s"]), Ok(()));
    let keys: Vec<String> = desk.did().iter().map(|a| a.split("isu ").nth(1).expect("a key").to_owned()).collect();
    assert_eq!(keys, ["37  0", "50  0", "115  3", "50  1", "37  1"]);
    assert!(h.tap(&["ctrl"]).is_err() && h.hold("w").is_err() && h.held.is_empty());
    assert_eq!(h.hold("right"), Ok(()));
    h.release();
    assert_eq!(desk.did().len(), 7);

    // It is not in front any more: it is asked to come, and only then the key goes.
    desk.change(1, |t| t.states = ON.to_vec());
    assert_eq!(h.tap(&["enter"]), Ok(()));
    assert!(desk.did()[7].ends_with("GrabFocus") && desk.did().len() == 9);

    // The password has the keyboard.
    desk.change(4, |t| t.states = ON.to_vec());
    desk.change(5, |t| t.states.push(FOCUSED));
    h.look("").expect("a window");
    assert!(h.tap(&["a"]).is_err() && h.tap(&["enter"]).is_err() && desk.did().len() == 9);

    // Where no key can be pressed, Enter is still the action of what has the focus.
    let desk = Desk::new("Lista", true);
    let mut h = Linux { keys: false, ..hands(&desk) };
    h.look("").expect("a window");
    assert_eq!((h.tap(&["enter"]), h.tap(&["ctrl", "s"]).is_err()), (Ok(()), true));
    assert!(desk.did().len() == 1 && desk.did()[0].contains("accessible/4 "));
}

#[test]
fn the_window_moves_and_changes() {
    let desk = Desk::new("Lista", true);
    let mut h = hands(&desk);
    h.look("").expect("a window");
    assert_eq!((h.scroll(true, 3), desk.get(13).value), (Ok(()), 180.0));
    assert_eq!((h.scroll(false, 10), desk.get(13).value), (Ok(()), 0.0));

    assert!(matches!(h.front("agenda"), Err(Lost::Broken(why)) if why.contains("Lista; Aviso")));
    assert_eq!(h.front("aviso"), Ok(()));
    assert_eq!(h.look("").expect("a window").title, "Aviso");
}

/// The person went to the terminal to answer: the work goes on in the window it was in.
#[test]
fn an_answer_in_the_terminal_does_not_change_the_window() {
    let desk = Desk::new("Lista", true);
    desk.change(1, |t| t.states = ON.to_vec());
    let mut h = hands(&desk);
    assert!(h.look("").expect("nothing in front").shut.is_some());
    desk.change(1, |t| t.states.push(ACTIVE));
    let s = h.look("").expect("a window");
    desk.change(1, |t| t.states = ON.to_vec());
    assert_eq!(h.look("").expect("the same window").title, "Lista");
    assert_eq!(h.click(at(&s, "Salvar"), Click::Once), Ok(()));
}

/// The same desktop on Wayland, with a portal that is not one at the other end of a real socket.
#[cfg(unix)]
mod wayland {
    use super::super::portal::paper::{place, portal, see, Held, Paper, Says};
    use super::*;
    use crate::picture::Picture;

    fn there(desk: &Arc<Desk>, paper: Paper) -> (Linux, Held) {
        let base = hands(desk);
        let (p, paper) = portal(paper, &base.stop);
        (Linux { keys: false, portal: Some(Ok(p)), ..base }, paper)
    }

    fn did(paper: &Held) -> Vec<String> {
        see(paper).did.clone()
    }

    fn broken<T: std::fmt::Debug>(r: Result<T, Lost>, word: &str) {
        assert!(matches!(&r, Err(Lost::Broken(why)) if why.contains(word)), "{word}: {r:?}");
    }

    #[test]
    fn keys_wait_for_the_system_and_then_for_another_look() {
        let desk = Desk::new("Lista", true);
        let (mut h, paper) = there(&desk, Paper::default());
        h.look("").expect("a window");
        // It was asked now, so what was seen before does not count any more, for the clicks either.
        assert_eq!((h.tap(&["ctrl", "s"]), h.tap(&["ctrl", "s"]), h.click(0, Click::Once)), (Err(Lost::Changed), Err(Lost::Changed), Err(Lost::Changed)));
        see(&paper).did.clear();
        h.look("").expect("a window");
        assert_eq!((h.tap(&["ctrl", "s"]), h.hold("right")), (Ok(()), Ok(())));
        h.release();
        let keys: Vec<String> = did(&paper).iter().filter_map(|d| d.strip_prefix("NotifyKeyboardKey")).map(str::to_owned).collect();
        assert_eq!(keys, ["code 29 1", "sym 115 1", "sym 115 0", "code 29 0", "code 106 1", "code 106 0"]);
        // Nothing went by the accessibility, that cannot press keys here.
        assert!(!desk.did().iter().any(|d| d.contains("GenerateKeyboardEvent")));
        // The window went behind and does not come back by itself: the key would go to whoever is in front.
        see(&paper).did.clear();
        desk.change(1, |t| (t.states, t.stays) = (ON.to_vec(), true));
        broken(h.tap(&["f5"]), "Clique nela");
        assert!(did(&paper).is_empty());
    }

    #[test]
    fn a_password_and_a_no_press_nothing() {
        let desk = Desk::new("Lista", true);
        desk.change(4, |t| t.states = ON.to_vec());
        desk.change(5, |t| t.states.push(FOCUSED));
        let (mut h, paper) = there(&desk, Paper::default());
        h.look("").expect("a window");
        broken(h.tap(&["a"]), "Senha");
        assert!(did(&paper).is_empty(), "the system was not even asked");

        let desk = Desk::new("Lista", true);
        let (mut h, paper) = there(&desk, Paper { says: Says::No, ..Paper::default() });
        h.look("").expect("a window");
        for _ in 0..2 {
            broken(h.tap(&["f5"]), "recusada");
        }
        assert_eq!(did(&paper).iter().filter(|d| *d == "Start").count(), 1);
        // What does not need it still works.
        assert_eq!((h.click(0, Click::Once), h.tap(&["enter"])), (Ok(()), Ok(())));
    }

    #[test]
    fn drags_inside_the_window_that_was_chosen() {
        let desk = Desk::new("Lista", true);
        let (mut h, paper) = there(&desk, Paper::default());
        let s = h.look("").expect("a window");
        let (bia, save) = (at(&s, "Bia"), at(&s, "Salvar"));
        broken(h.drag(bia, at(&s, "Chave")), "Senha");
        broken(h.drag(bia, at(&s, "Agora não")), "mesma janela");
        assert!(did(&paper).is_empty());
        assert_eq!(h.drag(bia, save), Err(Lost::Changed));
        see(&paper).did.clear();
        h.look("").expect("a window");
        assert_eq!(h.drag(bia, save), Ok(()));
        let all = did(&paper);
        assert_eq!(all[..2], ["NotifyPointerMotionAbsolute 58 50 340", "NotifyPointerButton 272 1"]);
        assert_eq!(all[all.len() - 2..], ["NotifyPointerMotionAbsolute 58 50 100", "NotifyPointerButton 272 0"]);
        assert_eq!(all.iter().filter(|d| d.contains("Button")).count(), 2);

        // Another one was chosen, by its size.
        let (mut h, paper) = there(&desk, Paper { shares: (2, 500, 440), ..Paper::default() });
        h.look("").expect("a window");
        broken(h.drag(bia, save), "tamanho");
        assert!(did(&paper).last().is_some_and(|d| d == "Close sessão") && !did(&paper).iter().any(|d| d.starts_with("Notify")));

        // The permission ends on the way.
        let (mut h, paper) = there(&desk, Paper { closes_in: Some(6), ..Paper::default() });
        h.look("").expect("a window");
        assert_eq!(h.drag(bia, save), Err(Lost::Changed));
        h.look("").expect("a window");
        broken(h.drag(bia, save), "parou de obedecer");
        broken(h.drag(bia, save), "acabou");
        assert_eq!(did(&paper).iter().filter(|d| *d == "Start").count(), 1);

        // Two of the same size cannot be told one from the other.
        desk.change(9, |t| t.size = Some((600, 440)));
        let (mut h, paper) = there(&desk, Paper::default());
        h.look("").expect("a window");
        broken(h.drag(bia, save), "mesmo tamanho");
        assert!(did(&paper).is_empty());
    }

    #[test]
    fn clicks_on_a_point_of_the_window_that_was_chosen() {
        let desk = Desk::new("Lista", true);
        let (mut h, paper) = there(&desk, Paper::default());
        h.look("").expect("a window");
        // The system asked now: the rules look at the screen again before anything is touched.
        assert_eq!(h.point((300, 20), Click::Right), Err(Lost::Changed));
        see(&paper).did.clear();
        h.look("").expect("a window");
        assert_eq!(h.point((300, 20), Click::Right), Ok(()));
        assert_eq!(did(&paper), ["NotifyPointerMotionAbsolute 58 300 20", "NotifyPointerButton 273 1", "NotifyPointerButton 273 0"]);
        // With the mouse lent it can also only stay over a thing. Nobody is asked for it just to look.
        see(&paper).did.clear();
        let save = at(&h.look("").expect("a window"), "Salvar");
        assert_eq!(h.hover(save), Ok(()));
        assert_eq!(did(&paper), ["NotifyPointerMotionAbsolute 58 49 100", "NotifyPointerMotionAbsolute 58 50 100"]);
        let (mut h, paper) = there(&desk, Paper::default());
        h.look("").expect("a window");
        broken(h.hover(save), "só para olhar");
        assert!(did(&paper).is_empty());
        // Another one was chosen, by its size.
        let (mut h, paper) = there(&desk, Paper { shares: (2, 500, 440), ..Paper::default() });
        h.look("").expect("a window");
        broken(h.point((300, 20), Click::Once), "tamanho");
        assert!(!did(&paper).iter().any(|d| d.starts_with("Notify")));
        // Two of the same size cannot be told one from the other.
        desk.change(9, |t| t.size = Some((600, 440)));
        let (mut h, paper) = there(&desk, Paper::default());
        h.look("").expect("a window");
        broken(h.point((300, 20), Click::Once), "mesmo tamanho");
        assert!(did(&paper).is_empty());
    }

    #[test]
    fn holds_the_button_along_a_line_of_the_window_that_was_chosen() {
        let desk = Desk::new("Lista", true);
        let (mut h, paper) = there(&desk, Paper::default());
        let line = [(300, 20), (309, 20), (318, 20)];
        h.look("").expect("a window");
        assert_eq!(h.stroke(&line), Err(Lost::Changed));
        see(&paper).did.clear();
        h.look("").expect("a window");
        assert_eq!(h.stroke(&line), Ok(()));
        let all = did(&paper);
        assert_eq!(all[..2], ["NotifyPointerMotionAbsolute 58 300 20", "NotifyPointerButton 272 1"]);
        assert_eq!(all[all.len() - 2..], ["NotifyPointerMotionAbsolute 58 318 20", "NotifyPointerButton 272 0"]);
        assert_eq!(all.iter().filter(|d| d.contains("Button")).count(), 2);
        // Another one was chosen, by its size.
        let (mut h, paper) = there(&desk, Paper { shares: (2, 500, 440), ..Paper::default() });
        h.look("").expect("a window");
        broken(h.stroke(&line), "tamanho");
        assert!(!did(&paper).iter().any(|d| d.starts_with("Notify")));
    }

    fn photo(wide: usize, high: usize) -> (std::path::PathBuf, Vec<u8>) {
        (place("foto"), Picture { wide, high, rgb: vec![9; wide * high * 3] }.png())
    }

    #[test]
    fn pictures_only_the_window_in_front_and_leaves_no_file() {
        let desk = Desk::new("Lista", true);
        let go = |paper: Paper| {
            let file = paper.picture.0.clone();
            let (mut h, paper) = there(&desk, paper);
            h.look("").expect("a window");
            let r = h.shot("");
            assert!(!file.exists());
            (r, did(&paper))
        };
        // There is a password in it: the portal is not even asked.
        assert_eq!(go(Paper { picture: photo(600, 440), ..Paper::default() }), (Err(Lost::Broken(HIDDEN.to_owned())), vec![]));
        desk.change(5, |t| t.role = 43);
        let picture = photo(600, 440);
        let (r, asked) = go(Paper { picture: picture.clone(), ..Paper::default() });
        assert!(r.is_ok_and(|s| s == Shot { png: picture.1.clone(), area: Some(Area { x: 0, y: 0, w: 600, h: 440 }) }));
        assert_eq!(asked, ["Screenshot target=8 interactive=false"]);
        // Four pieces from near are one picture, that is asked for once.
        let (mut h, paper) = there(&desk, Paper { picture: photo(600, 440), ..Paper::default() });
        h.look("").expect("a window");
        assert!(h.close("", &boxbox_agente::near::TILES).is_ok_and(|p| p.pngs.iter().flatten().count() == 4 && p.area.is_some()));
        assert_eq!(did(&paper), ["Screenshot target=8 interactive=false"]);
        // The whole screen came instead, or the portal only knows how to take that.
        broken(go(Paper { picture: photo(1920, 1080), ..Paper::default() }).0, "joguei fora");
        // The portal does not know how to take only that window: the person does, and only the size of it is believed.
        let by_hand = |picture| go(Paper { targets: 7, picture, ..Paper::default() });
        let (r, asked) = by_hand(photo(600, 440));
        assert!(r.is_ok_and(|s| s.area.is_some()));
        assert_eq!(asked, ["Screenshot interactive=true"]);
        for other in [photo(1920, 1080), photo(560, 410)] {
            broken(by_hand(other).0, "joguei fora");
        }
        let (mut h, paper) = there(&desk, Paper { targets: 7, picture: photo(600, 440), ..Paper::default() });
        h.look("").expect("a window");
        assert!((0..3).all(|_| h.shot("").is_ok()));
        broken(h.shot(""), "pela sua mão");
        assert_eq!(did(&paper).len(), 3);
        desk.change(9, |t| t.size = Some((600, 440)));
        broken(by_hand(photo(600, 440)).0, "joguei fora");
        desk.change(9, |t| t.size = None);
        broken(go(Paper { says: Says::No, picture: photo(600, 440), ..Paper::default() }).0, "recusada");

        // Another window came to the front while the system was asking.
        let picture = photo(600, 440);
        let file = picture.0.clone();
        let (mut h, _paper) = there(&desk, Paper { says: Says::Late(900), picture, ..Paper::default() });
        h.look("").expect("a window");
        let other = Arc::clone(&desk);
        let hand = std::thread::spawn(move || {
            std::thread::sleep(Duration::from_millis(400));
            other.change(1, |t| t.states = ON.to_vec());
        });
        broken(h.shot(""), "joguei fora");
        hand.join().expect("the other window");
        assert!(!file.exists());

        // A bank is refused by its name, whoever asks.
        let bank = Desk::new("Nubank", true);
        let (mut h, paper) = there(&bank, Paper { picture: photo(600, 440), ..Paper::default() });
        assert!(h.look("").expect("a window").shut.is_some() && h.shot("").is_err() && h.tap(&["f5"]).is_err());
        assert!(did(&paper).is_empty() && h.clips().is_none());
    }

    #[test]
    fn what_was_copied_is_read_only_after_it_was_allowed() {
        let desk = Desk::new("Lista", true);
        let (mut h, paper) = there(&desk, Paper { text: "bolo da Bia".into(), ..Paper::default() });
        // Nothing was seen yet, so nobody is asked.
        assert_eq!((h.clips(), did(&paper).len()), (None, 0));
        h.look("").expect("a window");
        assert_eq!((h.clips(), h.click(0, Click::Once)), (Some(0), Err(Lost::Changed)));
        h.look("").expect("a window");
        assert_eq!((h.clips(), h.click(0, Click::Once)), (Some(0), Ok(())));
        see(&paper).news.push((vec!["text/plain"], false));
        assert_eq!((h.clips(), h.clip().as_deref()), (Some(1), Some("bolo da Bia")));
        let (mut h, _paper) = there(&desk, Paper { says: Says::No, ..Paper::default() });
        h.look("").expect("a window");
        assert_eq!((h.clips(), h.clip()), (None, None));
    }
}
