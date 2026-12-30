//! The rules, on a computer that is invented: windows of Ana and Leo, and a desk that writes down everything that is done.
use super::*;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::rc::Rc;

const NOTES: u64 = 10;
const PAGE: u64 = 20;

#[derive(Default)]
struct Pretend {
    windows: Vec<Window>,
    things: Vec<Thing>,
    front: u64,
    locked: bool,
    game: bool,
    above: bool,
    /// How many times it is asked before the person lets go. 1000 is never.
    busy: u32,
    /// Ways and points that are not offered.
    stubborn: bool,
    covered: bool,
    changed: bool,
    slides: bool,
    /// The field with the keyboard: its text, and whether it is a password.
    field: Option<(String, bool)>,
    /// Letters get mixed when more than one comes at a time.
    mixes: bool,
    /// What a click opens.
    opens: Option<Window>,
    did: Vec<String>,
    /// The windows that have to be read again.
    forgot: Vec<u64>,
    /// What was read, with the windows beside.
    known: Vec<Thing>,
    /// The things of the windows beside, by their numbers.
    sides: HashMap<u64, Vec<Thing>>,
    /// The files of the programs.
    paths: HashMap<u32, String>,
    whole: bool,
    draws: f64,
    mouse: (i32, i32),
    /// The color of the picture of each window, that has its size.
    colors: HashMap<u64, u8>,
    programs: Vec<Shortcut>,
    /// What opens when something is started, and after how many times that the windows are asked about.
    starts: VecDeque<(u32, Window)>,
    refused: bool,
    /// Each point is of the window that is there, and not always of the one in front.
    placed: bool,
    /// One monitor of the size of the screen when there is none here.
    walls: Vec<Place>,
    /// How many times the mouse does not get where it should.
    misses: u32,
    /// Another window comes in the way after this many steps of the mouse.
    comes: Option<u32>,
}

#[derive(Clone, Default)]
struct Fake(Rc<RefCell<Pretend>>);

impl Fake {
    fn does(&self, what: String) {
        self.0.borrow_mut().did.push(what);
    }
}

impl Desk for Fake {
    fn locked(&self) -> bool {
        self.0.borrow().locked
    }
    fn game(&self) -> bool {
        self.0.borrow().game
    }
    fn windows(&self) -> Vec<Window> {
        let mut me = self.0.borrow_mut();
        let ready = me.starts.front_mut().is_some_and(|s| {
            s.0 = s.0.saturating_sub(1);
            s.0 == 0
        });
        if ready && me.did.iter().any(|d| d.starts_with("abre")) {
            if let Some((_, w)) = me.starts.pop_front() {
                me.windows.insert(0, w);
            }
        }
        me.windows.clone()
    }
    fn path(&self, process: u32) -> Option<String> {
        self.0.borrow().paths.get(&process).cloned()
    }
    fn whole(&self, _: u64) -> bool {
        self.0.borrow().whole
    }
    fn screens(&self) -> Place {
        Place { x: 0, y: 0, w: 1000, h: 700 }
    }
    fn walls(&self) -> Vec<Place> {
        let walls = self.0.borrow().walls.clone();
        if walls.is_empty() { vec![self.screens()] } else { walls }
    }
    fn picture(&self, id: u64) -> Option<(usize, usize, Vec<u8>)> {
        let me = self.0.borrow();
        let (color, p) = (me.colors.get(&id)?, me.windows.iter().find(|w| w.id == id)?.place);
        Some((p.w as usize, p.h as usize, vec![*color; (p.w * p.h * 3) as usize]))
    }
    fn clips(&self) -> u64 {
        7
    }
    fn clip(&self) -> Option<String> {
        Some("Oi, Bia".to_owned())
    }
    fn programs(&self) -> Vec<Shortcut> {
        self.0.borrow().programs.clone()
    }
    fn start(&self, what: &str, with: &str) -> bool {
        self.does(format!("abre {what} {with}").trim().to_owned());
        !self.0.borrow().refused
    }
    fn mouse(&self) -> Option<(i32, i32)> {
        Some(self.0.borrow().mouse)
    }
    fn draws(&mut self, _: u32) -> f64 {
        self.0.borrow().draws
    }
    fn beside(&mut self, windows: &[(u64, u64)], _: usize) -> Vec<Vec<Thing>> {
        self.does(format!("ao lado {windows:?}"));
        let mut me = self.0.borrow_mut();
        let all: Vec<Vec<Thing>> = windows.iter().map(|(id, _)| me.sides.get(id).cloned().unwrap_or_default()).collect();
        me.known.extend(all.concat());
        all
    }
    fn forget(&mut self, id: u64) {
        self.0.borrow_mut().forgot.push(id);
    }
    fn set_mouse(&mut self, at: (i32, i32)) {
        self.does(format!("devolve {at:?}"));
        self.0.borrow_mut().mouse = at;
    }
    fn walk(&mut self, at: (i32, i32)) -> bool {
        let mut me = self.0.borrow_mut();
        me.mouse = at;
        if let Some(n) = me.comes.as_mut() {
            *n = n.saturating_sub(1);
            me.covered = me.comes == Some(0);
        }
        true
    }
    fn land(&mut self, at: (i32, i32)) -> bool {
        self.walk(at);
        let mut me = self.0.borrow_mut();
        me.misses = me.misses.saturating_sub(1);
        me.misses == 0
    }
    fn button(&mut self, down: bool) -> bool {
        let at = self.0.borrow().mouse;
        self.does(format!("{} {at:?}", if down { "aperta" } else { "solta" }));
        true
    }
    fn note(&self, _: Hive, _: &str, _: &str) -> Option<String> {
        None
    }
    fn notes(&self, _: Hive, _: &str) -> Vec<String> {
        Vec::new()
    }
    fn loose(&self, _: u32, _: u64) -> Vec<u64> {
        Vec::new()
    }
    fn front(&self) -> u64 {
        self.0.borrow().front
    }
    fn popup(&self, id: u64) -> u64 {
        id
    }
    fn bring(&mut self, id: u64) -> bool {
        if self.front() != id {
            self.does(format!("frente {id}"));
            self.0.borrow_mut().front = id;
        }
        true
    }
    fn above(&self, _: u64) -> bool {
        self.0.borrow().above
    }
    fn owner(&self, (x, y): (i32, i32)) -> u32 {
        let me = self.0.borrow();
        let has = |w: &&Window| !me.placed || x >= w.place.x && y >= w.place.y && x < w.place.x + w.place.w && y < w.place.y + w.place.h;
        let front = me.windows.iter().filter(|w| w.id == me.front);
        let all = front.chain(me.windows.iter().filter(|w| me.placed && w.id != me.front));
        if me.covered { 999 } else { all.into_iter().find(has).map_or(0, |w| w.process) }
    }
    fn read(&mut self, windows: &[u64]) -> Option<Vec<Thing>> {
        self.does(format!("ler {windows:?}"));
        let mut me = self.0.borrow_mut();
        me.known = me.things.clone();
        Some(me.known.clone())
    }
    fn same(&self, _: usize) -> bool {
        !self.0.borrow().changed
    }
    fn act(&self, at: usize, way: Way) -> bool {
        self.does(format!("{way:?} {at}"));
        let mut me = self.0.borrow_mut();
        if let Some(w) = me.opens.take() {
            me.front = w.id;
            me.windows.insert(0, w);
        }
        !me.stubborn
    }
    fn point(&self, at: usize) -> Option<(i32, i32)> {
        let p = self.0.borrow().known[at].place;
        Some((p.x + p.w / 2, p.y + p.h / 2))
    }
    fn focus(&self, at: usize) -> bool {
        self.does(format!("foco {at}"));
        !self.0.borrow().stubborn
    }
    fn put(&self, at: usize, text: &str) -> Option<String> {
        self.does(format!("valor {at} {text}"));
        (!self.0.borrow().stubborn).then(|| text.to_owned())
    }
    fn focused(&mut self) -> Option<Focus> {
        self.0.borrow().field.clone().map(|(text, secret)| Focus { secret, value: (!secret).then_some(text) })
    }
    fn slide(&mut self, _: u64, _: bool, times: u32) -> bool {
        self.does(format!("desliza {times}"));
        self.0.borrow().slides
    }
    fn insert(&self, _: u64, _: &str) -> bool {
        false
    }
    fn buttons(&self) -> (bool, bool) {
        (false, false)
    }
    fn calm(&self) -> bool {
        let mut me = self.0.borrow_mut();
        if me.busy > 0 && me.busy < 1000 {
            me.busy -= 1;
        }
        me.busy == 0
    }
    fn click(&mut self, at: (i32, i32), times: u32, right: bool) -> bool {
        self.does(format!("mouse {at:?} {times}{}", if right { " direito" } else { "" }));
        true
    }
    fn wheel(&mut self, at: (i32, i32), down: bool, times: u32) -> bool {
        self.does(format!("roda {at:?} {down} {times}"));
        true
    }
    fn press(&mut self, keys: &[u8]) -> bool {
        self.does(format!("teclas {keys:?}"));
        let mut me = self.0.borrow_mut();
        if let Some((text, _)) = me.field.as_mut() {
            match keys {
                [CTRL, b'A'] => text.clear(),
                [BACK] => {
                    text.pop();
                }
                [SHIFT, ENTER] => text.push('\n'),
                _ => {}
            }
        }
        true
    }
    fn letters(&mut self, text: &str) -> bool {
        self.does(format!("letras {text}"));
        let mut me = self.0.borrow_mut();
        let mixes = me.mixes && text.chars().count() > 1;
        if let Some((field, _)) = me.field.as_mut() {
            field.extend(text.chars().map(|c| if mixes { 'x' } else { c }));
        }
        true
    }
    fn hold(&mut self, key: u8) -> bool {
        self.does(format!("segura {key}"));
        true
    }
    fn release(&mut self) {
        self.does("solta".to_owned());
    }
    fn rest(&mut self, _: u64) {}
}

fn window(id: u64, app: &str, title: &str) -> Window {
    let place = Place { x: 0, y: 0, w: 800, h: 600 };
    Window { id, title: title.to_owned(), app: app.to_owned(), process: id as u32, small: false, place }
}

fn thing(kind: i32, name: &str) -> Thing {
    Thing { kind, name: name.to_owned(), place: Place { x: 100, y: 50, w: 40, h: 20 }, ..Thing::default() }
}

fn field(name: &str, value: &str) -> Thing {
    Thing { value: Some(value.to_owned()), ..thing(50004, name) }
}

/// The window of Ana in front, with these things, and one of Leo behind it.
fn desk(things: Vec<Thing>) -> (Fake, Windows<Fake>) {
    let windows = vec![window(NOTES, "caderno", "Caderno da Ana"), window(PAGE, "revista", "Revista do Leo")];
    let fake = Fake(Rc::new(RefCell::new(Pretend { windows, things, front: NOTES, field: Some((String::new(), false)), ..Pretend::default() })));
    (fake.clone(), Windows::over(fake, &Stop::default()))
}

fn did(f: &Fake) -> String {
    std::mem::take(&mut f.0.borrow_mut().did).join("; ")
}

fn said(r: Result<(), Lost>) -> String {
    match r {
        Err(Lost::Broken(why)) => why,
        other => format!("{other:?}"),
    }
}

#[test]
fn reads_what_each_thing_is() {
    let key = Thing { secret: true, value: Some("segredo".to_owned()), ..thing(50004, "Chave") };
    let (_, mut w) = desk(vec![
        thing(50020, "Nome"),
        thing(50020, "Nome"),
        thing(50020, " "),
        Thing { focus: true, ..field("Nome", "Ana") },
        key,
        Thing { on: Some(false), ..thing(50002, "Fixar") },
        Thing { chosen: Some(true), ..thing(50019, "Geral") },
        Thing { unfolded: Some(true), ..thing(50011, "Exibir") },
        Thing { press: true, off: true, help: "Salvar".to_owned(), ..thing(50000, "") },
        Thing { away: true, ..thing(50000, "Longe") },
        Thing { fixed: true, value: Some("só para ler".to_owned()), ..thing(50030, "Texto") },
        thing(50033, "Painel"),
    ]);
    let s = w.look("").expect("a look");
    let all: Vec<String> = s.spots.iter().map(|x| format!("{}:{}={}{}", x.kind, x.name, x.value, x.mark.as_deref().map_or(String::new(), |m| format!(" [{m}]")))).collect();
    assert_eq!(all.join("; "), "texto:Nome=; campo:Nome=Ana; campo:Chave=; caixa:Fixar= [desmarcada]; aba:Geral= [selecionado]; menu:Exibir= [aberto]; botão:Salvar=");
    assert!(s.spots[2].secret && s.spots[6].off && !format!("{s:?}").contains("segredo"));
    assert_eq!((s.rest.len(), s.rest[0].name.as_str(), s.focus.map(|f| f.name)), (1, "Longe", Some("Nome".to_owned())));
    assert_eq!((s.window, s.others.as_slice()), (NOTES, ["Revista do Leo".to_owned()].as_slice()));
}

#[test]
fn what_is_only_of_the_person_is_not_read() {
    let shut = |change: &dyn Fn(&mut Pretend)| {
        let (f, mut w) = desk(vec![thing(50000, "Abrir")]);
        change(&mut f.0.borrow_mut());
        let s = w.look("").expect("a look");
        assert!(s.spots.is_empty() && s.title.is_empty());
        assert_eq!(w.click(0, Click::Once), Err(Lost::Changed));
        (s.shut.unwrap_or_default(), did(&f))
    };
    assert_eq!(shut(&|p| p.locked = true), (LOCKED.to_owned(), String::new()));
    assert_eq!(shut(&|p| p.game = true), (GAME.to_owned(), String::new()));
    assert_eq!(shut(&|p| p.windows[0].app = "powershell".to_owned()).1, "");
    // The bank is only known by the address, and the page is forgotten.
    let (why, asked) = shut(&|p| {
        p.windows[0].app = "firefox".to_owned();
        p.things.push(field("Pesquisar ou digitar endereço", "https://nubank.com.br/conta"));
    });
    assert!(why.contains("Banco") && asked.starts_with("ler"), "{why} {asked}");
}

#[test]
fn a_thing_is_used_by_what_it_offers() {
    let (f, mut w) = desk(vec![
        Thing { press: true, ..thing(50000, "Somar") },
        Thing { on: Some(true), ..thing(50002, "Fixar") },
        Thing { chosen: Some(false), ..thing(50019, "Geral") },
        Thing { chosen: Some(false), ..thing(50007, "Foto") },
        Thing { unfolded: Some(false), ..thing(50011, "Exibir") },
        thing(50000, "Mudo"),
    ]);
    w.look("").expect("a look");
    did(&f);
    let mut go = |at, how| {
        assert_eq!(w.click(at, how), Ok(()));
        did(&f)
    };
    assert_eq!((go(0, Click::Once), go(1, Click::Once), go(2, Click::Once)), ("Press 0".into(), "Turn 1".into(), "Choose 2".into()));
    // An item of a list is clicked: choosing it is not opening it.
    assert_eq!((go(3, Click::Once), go(4, Click::Once), go(5, Click::Once)), ("mouse (120, 60) 1".into(), "Unfold 4".into(), "mouse (120, 60) 1".into()));
    assert_eq!((go(0, Click::Twice), go(0, Click::Right)), ("mouse (120, 60) 2".into(), "mouse (120, 60) 1 direito".into()));
    f.0.borrow_mut().stubborn = true;
    assert_eq!(go(0, Click::Once), "Press 0; mouse (120, 60) 1");
}

#[test]
fn nothing_is_done_when_it_is_not_sure() {
    let (f, mut w) = desk(vec![thing(50000, "Mudo")]);
    w.look("").expect("a look");
    did(&f);
    let mut with = |change: &dyn Fn(&mut Pretend)| {
        change(&mut f.0.borrow_mut());
        let r = said(w.click(0, Click::Once));
        assert_eq!(did(&f), "");
        let mut p = f.0.borrow_mut();
        (p.changed, p.above, p.covered, p.busy) = (false, false, false, 0);
        r
    };
    assert_eq!(with(&|p| p.changed = true), "Err(Changed)");
    assert_eq!(with(&|p| p.above = true), HIGH);
    assert_eq!(with(&|p| p.covered = true), COVERED);
    assert_eq!(with(&|p| p.busy = 1000), BUSY);
    // It waits for the person to let go.
    f.0.borrow_mut().busy = 5;
    assert_eq!((w.click(0, Click::Once), did(&f)), (Ok(()), "mouse (120, 60) 1".to_owned()));
}

/// The person went to another window: theirs comes back to the front after the click.
#[test]
fn the_window_of_the_person_comes_back() {
    let (f, mut w) = desk(vec![Thing { press: true, ..thing(50000, "Somar") }, thing(50000, "Mudo")]);
    w.look("").expect("a look");
    f.0.borrow_mut().front = PAGE;
    did(&f);
    assert_eq!((w.click(0, Click::Once), did(&f)), (Ok(()), "Press 0".to_owned()));
    assert_eq!((w.click(1, Click::Once), did(&f)), (Ok(()), "frente 10; mouse (120, 60) 1; frente 20".to_owned()));
    // And the work goes on in the same one.
    assert_eq!(w.look("").expect("a look").window, NOTES);
}

#[test]
fn a_new_window_of_the_same_program_is_where_it_goes_on() {
    let (f, mut w) = desk(vec![Thing { press: true, ..thing(50000, "Abrir") }]);
    w.look("").expect("a look");
    f.0.borrow_mut().opens = Some(Window { process: NOTES as u32, ..window(30, "caderno", "Escolher") });
    assert_eq!(w.click(0, Click::Once), Ok(()));
    assert_eq!(w.look("").expect("a look").title, "Escolher");
    // When it closes, the one in front is looked at.
    f.0.borrow_mut().windows.remove(0);
    assert_eq!(w.look("").expect("a look").title, "Caderno da Ana");
}

#[test]
fn writes_and_checks() {
    let (f, mut w) = desk(vec![field("Nome", "Leo"), field("Sua senha", ""), thing(50000, "Somar")]);
    w.look("").expect("a look");
    did(&f);
    assert_eq!((w.write(0, "Ana"), did(&f)), (Ok(()), "valor 0 Ana; foco 0".to_owned()));
    assert_eq!((said(w.write(1, "x")), said(w.write(2, "x")).contains("não é um campo"), did(&f)), (SECRET.to_owned(), true, String::new()));
    // Two lines are typed, and a new line does not send anything.
    assert_eq!(w.write(0, "Oi, Ana 👋\r\ntchau"), Ok(()));
    assert_eq!(did(&f), "foco 0; teclas [17, 65]; letras Oi, Ana ; letras 👋; teclas [16, 13]; letras tchau");
    assert_eq!((w.write(0, ""), did(&f)), (Ok(()), "valor 0 ; foco 0".to_owned()));
    // The keyboard went to a password, or nobody knows where it is.
    for field in [Some((String::new(), true)), None] {
        f.0.borrow_mut().field = field;
        assert_eq!((said(w.write(0, "a\nb")), did(&f)), (SECRET.to_owned(), "foco 0".to_owned()));
    }
}

#[test]
fn letters_that_got_mixed_are_typed_again() {
    let (f, mut w) = desk(vec![field("Nome", "")]);
    w.look("").expect("a look");
    f.0.borrow_mut().mixes = true;
    assert_eq!(w.write(0, "bom dia\nLeo"), Ok(()));
    assert_eq!(f.0.borrow().field.as_ref().map(|x| x.0.as_str()), Some("bom dia\nLeo"));
    assert!(garbled("", "xxxxx", "abcde") && !garbled("", "abcde", "abcde") && !garbled("a", "abc", "bcdef") && !garbled("", "Abcde", "abcde"));
    assert_eq!(pieces("ab👋c", 2), ["ab", "👋", "c"]);
}

/// A document of the person is never written over: what is asked goes after it.
#[test]
fn what_the_person_wrote_stays() {
    let (f, mut w) = desk(vec![Thing { kind: 50030, ..field("Texto", "minhas ideias") }]);
    w.look("").expect("a look");
    did(&f);
    assert_eq!((w.write(0, "fim"), did(&f)), (Ok(()), "foco 0; teclas [17, 35]; teclas [16, 13]; letras fim".to_owned()));
    f.0.borrow_mut().things[0].value = Some(" ".to_owned());
    w.look("").expect("a look");
    did(&f);
    assert_eq!((w.write(0, "fim"), did(&f)), (Ok(()), "valor 0 fim; foco 0".to_owned()));
}

#[test]
fn keys_and_wheel() {
    let (f, mut w) = desk(Vec::new());
    assert_eq!(w.tap(&["enter"]), Err(Lost::Changed));
    w.look("").expect("a look");
    did(&f);
    assert_eq!((w.tap(&["ctrl", "shift", "left"]), did(&f)), (Ok(()), "teclas [17, 16, 37]".to_owned()));
    assert!(said(w.tap(&["xyz"])).contains("Não conheço"));
    assert_eq!((w.hold("w"), did(&f)), (Ok(()), "segura 87".to_owned()));
    w.release();
    assert_eq!((w.scroll(true, 30), did(&f)), (Ok(()), "solta; roda (400, 300) true 10".to_owned()));
    f.0.borrow_mut().field = Some((String::new(), true));
    assert_eq!((said(w.tap(&["a"])), said(w.hold("a")), w.tap(&["tab"])), (SECRET.to_owned(), SECRET.to_owned(), Ok(())));
    did(&f);
    // Behind another window it scrolls by itself, and the mouse is only borrowed when it does not.
    f.0.borrow_mut().front = PAGE;
    f.0.borrow_mut().slides = true;
    assert_eq!((w.scroll(false, 3), did(&f)), (Ok(()), "desliza 3".to_owned()));
    f.0.borrow_mut().slides = false;
    assert_eq!((w.scroll(false, 3), did(&f)), (Ok(()), "desliza 3; frente 10; roda (400, 300) false 3; frente 20".to_owned()));
}

#[test]
fn changes_to_another_window_by_its_title() {
    let (f, mut w) = desk(Vec::new());
    f.0.borrow_mut().windows.push(window(30, "bitwarden", "Cofre do Leo"));
    w.look("").expect("a look");
    did(&f);
    assert_eq!((w.front("revista"), did(&f)), (Ok(()), "frente 20".to_owned()));
    assert_eq!(w.look("").expect("a look").title, "Revista do Leo");
    let why = said(w.front("cofre"));
    assert!(why.contains("Caderno da Ana; Revista do Leo") && !why.contains("Leo;"), "{why}");
    assert!(said(w.front("")).contains("não achei") && said(w.open("Lua Torta")).contains("Lua Torta"));
}

/// A page of Leo beside the window of Ana, and one of Bia under both.
fn three() -> (Fake, Windows<Fake>) {
    let (f, w) = desk(vec![Thing { press: true, ..thing(50000, "Somar") }, thing(50000, "Mudo")]);
    {
        let mut p = f.0.borrow_mut();
        p.windows[0].place = Place { x: 0, y: 0, w: 400, h: 300 };
        p.windows[1].place = Place { x: 300, y: 100, w: 400, h: 300 };
        p.windows.push(Window { place: Place { x: 600, y: 300, w: 800, h: 600 }, ..window(30, "album", "Fotos da Bia") });
        p.sides.insert(PAGE, vec![thing(50000, "Virar"), thing(50020, "Capa"), Thing { away: true, ..thing(50000, "Longe") }]);
        p.sides.insert(30, vec![thing(50000, "Abrir foto")]);
        p.colors = HashMap::from([(NOTES, 10), (PAGE, 20), (30, 30)]);
    }
    (f, w)
}

#[test]
fn reads_the_windows_beside_that_the_request_talks_about() {
    let (f, mut w) = three();
    // They were open before and nobody talked about them.
    let s = w.look("some no caderno").expect("a look");
    assert_eq!((s.sides.len(), s.others.as_slice()), (0, ["Revista do Leo".to_owned(), "Fotos da Bia".to_owned()].as_slice()));
    let s = w.look("vire a página da revista e veja o álbum").expect("a look");
    let told: Vec<(&str, usize, bool, usize)> = s.sides.iter().map(|x| (x.title.as_str(), x.deep, x.kin, x.spots.len())).collect();
    assert_eq!(told, [("Revista do Leo", 1, false, 2), ("Fotos da Bia", 2, false, 1)]);
    assert!(s.others.is_empty() && s.deep == 0);
    did(&f);
    // The numbers go on from one window to the next, and the work goes on where the thing is.
    assert_eq!((w.click(2, Click::Once), did(&f)), (Ok(()), "frente 20; mouse (120, 60) 1; frente 10".to_owned()));
    assert_eq!(w.look("vire a página da revista e veja o álbum").expect("a look").title, "Revista do Leo");
    assert_eq!(w.click(9, Click::Once), Err(Lost::Changed));
    // A private one is not even named.
    f.0.borrow_mut().windows[2].app = "bitwarden".to_owned();
    let s = w.look("veja o álbum e a revista").expect("a look");
    assert!(s.title == "Revista do Leo" && !format!("{s:?}").contains("Bia"));
}

#[test]
fn how_much_of_a_window_shows() {
    let p = |x, y, w, h| Place { x, y, w, h };
    assert!((clear(p(0, 0, 800, 800), &[]) - 1.0).abs() < 1e-9 && clear(p(0, 0, 800, 800), &[p(-5, -5, 900, 900)]) < 1e-9);
    assert!((clear(p(0, 0, 800, 800), &[p(0, 0, 400, 800)]) - 0.5).abs() < 1e-9);
}

#[test]
fn the_picture_has_only_what_was_read() {
    let (f, mut w) = three();
    assert_eq!(w.shot(""), Err(Lost::Changed));
    w.look("").expect("a look");
    let (one, whole) = w.portrait().expect("a picture");
    assert_eq!((one.wide, one.high, one.rgb[0], whole), (400, 300, 10, Some(Area { x: 0, y: 0, w: 400, h: 300 })));
    // Three together, cut by the screen: the one in front over the others, and black where there is none.
    w.look("caderno, revista, album").expect("a look");
    let (all, whole) = w.portrait().expect("a picture");
    let at = |x: usize, y: usize| all.rgb[(y * all.wide + x) * 3];
    assert_eq!((all.wide, all.high, whole), (1000, 700, Some(Area { x: 0, y: 0, w: 1000, h: 700 })));
    assert_eq!((at(350, 200), at(450, 200), at(650, 350), at(900, 600), at(100, 500), at(999, 0)), (10, 20, 20, 30, 0, 0));
    assert!(w.shot("").is_ok_and(|s| s.png.len() > 60) && w.close("", &[Area { x: 0, y: 0, w: 560, h: 560 }]).is_ok_and(|p| p.pngs[0].is_some()));
    // One that did not answer may have a password: it is left out.
    f.0.borrow_mut().sides.remove(&30);
    w.look("caderno, revista, album").expect("a look");
    assert_eq!(w.portrait().expect("a picture").1, Some(Area { x: 0, y: 0, w: 700, h: 400 }));
    f.0.borrow_mut().things.push(Thing { secret: true, ..field("Chave", "") });
    w.look("").expect("a look");
    assert_eq!(w.shot(""), Err(Lost::Broken(HIDDEN.to_owned())));
    assert_eq!((w.clips(), w.clip().as_deref()), (Some(7), Some("Oi, Bia")));
}

#[test]
fn drags_and_gives_the_mouse_back() {
    let far = Thing { place: Place { x: 500, y: 400, w: 40, h: 20 }, ..thing(50007, "Lixo") };
    let (f, mut w) = desk(vec![thing(50007, "Foto"), far, Thing { secret: true, ..field("Chave", "") }]);
    w.look("").expect("a look");
    did(&f);
    f.0.borrow_mut().mouse = (3, 4);
    assert_eq!((w.drag(0, 1), did(&f)), (Ok(()), "aperta (120, 60); solta (520, 410); devolve (3, 4)".to_owned()));
    assert_eq!((w.stroke(&[(10, 10), (90, 20), (90, 80)]), did(&f)), (Ok(()), "aperta (10, 10); solta (90, 80); devolve (3, 4)".to_owned()));
    assert_eq!((said(w.drag(0, 2)), w.stroke(&[]), did(&f)), (SECRET.to_owned(), Err(Lost::Changed), String::new()));
    // Another window comes in the way: it goes back to where it was.
    f.0.borrow_mut().comes = Some(6);
    let why = said(w.drag(0, 1));
    assert!(why.contains("devolvi ao lugar"), "{why}");
    let all = did(&f);
    assert!(all.starts_with("aperta (120, 60)") && all.contains("solta (120, 60)") && all.ends_with("devolve (3, 4)"), "{all}");
    f.0.borrow_mut().comes = None;
    f.0.borrow_mut().covered = true;
    assert_eq!((said(w.drag(0, 1)), did(&f)), ("Tem outra janela na frente.".to_owned(), String::new()));
}

/// A folder of Ana, the album of Bia at its right, on another monitor, and a page of Leo that is behind the folder.
fn folder() -> (Fake, Windows<Fake>, &'static str) {
    let (f, w) = desk(vec![thing(50007, "Praia.jpg")]);
    {
        let mut p = f.0.borrow_mut();
        p.windows = vec![
            Window { place: Place { x: 0, y: 0, w: 400, h: 300 }, ..window(NOTES, "explorer", "Imagens da Ana") },
            Window { place: Place { x: 1000, y: -200, w: 400, h: 300 }, ..window(30, "album", "Fotos da Bia") },
            Window { place: Place { x: 500, y: 0, w: 300, h: 300 }, ..window(PAGE, "revista", "Revista do Leo") },
        ];
        p.sides.insert(30, vec![Thing { place: Place { x: 1200, y: -100, w: 40, h: 20 }, ..thing(50007, "Verão") }]);
        p.sides.insert(PAGE, vec![Thing { place: Place { x: 600, y: 100, w: 40, h: 20 }, ..thing(50007, "Capa") }]);
        p.walls = vec![Place { x: 0, y: 0, w: 1000, h: 700 }, Place { x: 1000, y: -300, w: 800, h: 600 }];
        (p.placed, p.mouse) = (true, (3, 4));
    }
    (f, w, "leva a praia da pasta imagens para as fotos da Bia e para a revista")
}

#[test]
fn drags_out_of_a_folder_into_another_program_and_another_monitor() {
    let (f, mut w, request) = folder();
    let s = w.look(request).expect("a look");
    assert_eq!(s.sides.iter().map(|x| x.title.as_str()).collect::<Vec<_>>(), ["Fotos da Bia", "Revista do Leo"]);
    did(&f);
    assert_eq!((w.drag(0, 1), did(&f)), (Ok(()), "aperta (120, 60); solta (1220, -90); devolve (3, 4)".to_owned()));
    // Both windows have to be read again, and the work goes on in the folder.
    assert_eq!(std::mem::take(&mut f.0.borrow_mut().forgot), [30, NOTES]);
    assert_eq!(w.at.as_ref().map(|t| t.id), Some(NOTES));
    assert_eq!((w.drag(0, 2), did(&f)), (Ok(()), "aperta (120, 60); solta (620, 110); devolve (3, 4)".to_owned()));
    // From any other program it would not have been asked before.
    let why = said(w.drag(1, 0));
    assert!(why.contains("só arrasto o que sai de uma pasta"), "{why}");
    assert_eq!((said(w.drag(1, 2)), did(&f)), (why, String::new()));
}

#[test]
fn what_does_not_get_to_the_other_monitor_comes_back() {
    let try_ = |change: &dyn Fn(&mut Pretend), to: usize| {
        let (f, mut w, request) = folder();
        w.look(request).expect("a look");
        did(&f);
        change(&mut f.0.borrow_mut());
        (said(w.drag(0, to)), did(&f))
    };
    // It is not even at the thing: nothing goes down.
    assert_eq!(try_(&|p| p.misses = 9, 1), ("O mouse não chegou ao lugar certo, então não arrastei nada.".to_owned(), "devolve (3, 4)".to_owned()));
    let covered = try_(&|p| p.windows[0].place = Place { x: 0, y: -300, w: 1300, h: 700 }, 1);
    assert_eq!(covered, ("Tem outra janela na frente.".to_owned(), String::new()));
    // The place where it would be dropped is on no monitor.
    assert_eq!(try_(&|p| p.walls.truncate(1), 1), ("Esse lugar está fora dos monitores.".to_owned(), String::new()));
    let (why, all) = try_(&|p| p.comes = Some(6), 1);
    assert!(why.contains("devolvi ao lugar") && all.contains("solta (120, 60)"), "{why} {all}");
}

/// Two windows of the same program are one program, except for the ones of the Store, that all live in the same one.
#[test]
fn drags_between_two_windows_of_the_same_program() {
    for (app, good) in [("album", true), ("ApplicationFrameHost", false)] {
        let (f, mut w, request) = folder();
        for one in &mut f.0.borrow_mut().windows[..2] {
            (one.app, one.process) = (app.to_owned(), 7);
        }
        let s = w.look(request).expect("a look");
        assert_eq!((s.sides[0].title.as_str(), s.sides[0].kin), ("Fotos da Bia", good));
        assert_eq!(w.drag(0, 1).is_ok(), good, "{app}");
        did(&f);
    }
}

/// What is beside is good for some seconds, and only for a moment when it is of the same program. What was used is read again.
#[test]
fn the_windows_beside_are_kept_for_a_while() {
    let (f, mut w) = three();
    f.0.borrow_mut().windows[2].app = "caderno2".to_owned();
    w.look("a revista").expect("a look");
    assert_eq!(did(&f), "ler [10]; ao lado [(20, 4000), (30, 400)]");
    assert_eq!((w.click(2, Click::Once), std::mem::take(&mut f.0.borrow_mut().forgot)), (Ok(()), vec![PAGE]));
}

/// A command of an old menu holds who presses it until its box closes: it is clicked instead.
#[test]
fn an_old_menu_is_clicked_with_the_mouse() {
    let (f, mut w) = desk(vec![Thing { press: true, old: true, ..thing(50011, "Girar") }, Thing { unfolded: Some(false), old: true, ..thing(50011, "Mais") }]);
    w.look("").expect("a look");
    did(&f);
    assert_eq!((w.click(0, Click::Once), did(&f)), (Ok(()), "mouse (120, 60) 1".to_owned()));
    assert_eq!((w.click(1, Click::Once), did(&f)), (Ok(()), "Unfold 1".to_owned()));
    f.0.borrow_mut().covered = true;
    assert_eq!((w.click(0, Click::Once), did(&f)), (Ok(()), "Press 0".to_owned()));
}

#[test]
fn the_mouse_stays_over_it_until_the_next_look() {
    let (f, mut w) = desk(vec![thing(50000, "Dica")]);
    w.look("").expect("a look");
    did(&f);
    f.0.borrow_mut().mouse = (3, 4);
    assert_eq!((w.hover(0), f.0.borrow().mouse), (Ok(()), (120, 60)));
    assert_eq!(w.hover(0), Ok(()));
    w.look("").expect("a look");
    assert_eq!((did(&f), f.0.borrow().mouse), ("devolve (3, 4); ler [10]".to_owned(), (3, 4)));
    // The person moved it meanwhile: it is theirs.
    assert_eq!(w.hover(0), Ok(()));
    f.0.borrow_mut().mouse = (50, 50);
    w.look("").expect("a look");
    assert_eq!((did(&f), f.0.borrow().mouse), ("ler [10]".to_owned(), (50, 50)));
}

#[test]
fn a_game_without_a_border_is_a_game() {
    let (f, mut w) = desk(vec![thing(50000, "Somar")]);
    let path = |p: &str| {
        f.0.borrow_mut().paths.insert(NOTES as u32, p.to_owned());
    };
    let shut = |w: &mut Windows<Fake>| w.look("").expect("a look").shut;
    assert_eq!(w.playing(), None);
    path(r"Q:\SteamLibrary\steamapps\common\Lua Torta\caderno.exe");
    assert_eq!(shut(&mut w).as_deref(), Some(GAME));
    // Also with another window in front of it.
    f.0.borrow_mut().front = PAGE;
    assert!(w.playing().is_some());
    f.0.borrow_mut().front = NOTES;
    // Nobody knows this one: only the whole screen and hard drawing together say so.
    path(r"Q:\Lua\caderno.exe");
    f.0.borrow_mut().draws = 80.0;
    assert_eq!(shut(&mut w), None);
    f.0.borrow_mut().whole = true;
    assert_eq!(shut(&mut w).as_deref(), Some(GAME));
    f.0.borrow_mut().draws = 5.0;
    assert_eq!((shut(&mut w), w.heavy), (None, None));
    // After half a minute it is one, also when it rests.
    f.0.borrow_mut().draws = 80.0;
    shut(&mut w);
    w.heavy = Instant::now().checked_sub(HALF).map(|t| (NOTES as u32, t));
    if w.heavy.is_some() {
        shut(&mut w);
        f.0.borrow_mut().draws = 0.0;
        assert_eq!(shut(&mut w).as_deref(), Some(GAME));
    }
    // A player of videos on the whole screen is not.
    path(r"Q:\x\vlc.exe");
    f.0.borrow_mut().draws = 80.0;
    assert_eq!(shut(&mut w), None);
    // The game of the person is behind: it is not read nor named.
    f.0.borrow_mut().paths.insert(PAGE as u32, r"Q:\Epic Games\Lua\revista.exe".to_owned());
    let s = w.look("a revista").expect("a look");
    assert!(s.sides.is_empty() && s.others.is_empty());
}

fn installed(f: &Fake) {
    let one = |name: &str, id: &str, leads: Option<&str>| Shortcut { name: name.to_owned(), id: id.to_owned(), leads: leads.map(str::to_owned) };
    f.0.borrow_mut().programs = vec![
        one("Lua Torta", r"{X}\lua.exe", None),
        one("Mar de Vidro", "vidro!App", None),
        one("Fotos", r"C:\Mesa\Fotos.lnk", Some(r"D:\fotos.exe")),
        one("Terminal", r"C:\x\wt.exe", None),
    ];
}

#[test]
fn opens_by_the_name_and_goes_on_in_its_window() {
    let (f, mut w) = desk(Vec::new());
    installed(&f);
    assert_eq!(w.installed(), (vec!["Lua Torta".to_owned(), "Mar de Vidro".to_owned(), "Fotos".to_owned()], None));
    w.look("").expect("a look");
    did(&f);
    f.0.borrow_mut().starts.push_back((5, window(40, "lua", "Lua Torta 2")));
    assert_eq!((w.open("minha lua torta"), did(&f)), (Ok(()), r"abre explorer.exe shell:AppsFolder\{X}\lua.exe; frente 40".to_owned()));
    assert_eq!(w.look("").expect("a look").title, "Lua Torta 2");
    did(&f);
    // It is open now, with another title: nothing new comes, and it is the one.
    assert_eq!((w.open("lua torta"), did(&f)), (Ok(()), r"abre explorer.exe shell:AppsFolder\{X}\lua.exe".to_owned()));
    f.0.borrow_mut().windows[0].title = "Fase 1 - Lua Torta".to_owned();
    f.0.borrow_mut().front = NOTES;
    assert_eq!((w.open("lua torta"), did(&f)), (Ok(()), "frente 40".to_owned()));
    f.0.borrow_mut().starts.push_back((2, window(41, "fotos", "Fotos")));
    assert_eq!((w.open("fotos"), did(&f)), (Ok(()), "abre explorer.exe \"C:\\Mesa\\Fotos.lnk\"; frente 41".to_owned()));
}

#[test]
fn what_does_not_open_is_said() {
    let (f, mut w) = desk(vec![thing(50000, "Mudo")]);
    installed(&f);
    w.look("").expect("a look");
    did(&f);
    assert_eq!((said(w.open("terminal")), said(w.open("nada disso")), did(&f)), (YOURS.to_owned(), "Não achei “nada disso” instalado.".to_owned(), String::new()));
    // One of the Store is asked for twice, and then it is said.
    let why = said(w.open("mar de vidro"));
    assert_eq!((why.as_str(), did(&f).matches("abre").count()), ("O Windows não conseguiu abrir Mar de Vidro.", 2));
    // Any other may still come, and until then nothing is done in another window.
    assert_eq!(w.open("lua torta"), Ok(()));
    w.look("").expect("a look");
    did(&f);
    assert_eq!((said(w.click(0, Click::Once)), said(w.tap(&["enter"])), said(w.point((1, 1), Click::Once)), did(&f)), (PENDING.to_owned(), PENDING.to_owned(), PENDING.to_owned(), String::new()));
    f.0.borrow_mut().windows.push(window(40, "lua", "Lua Torta"));
    assert_eq!((w.look("").expect("a look").title.as_str(), w.click(0, Click::Once)), ("Lua Torta", Ok(())));
    f.0.borrow_mut().refused = true;
    did(&f);
    assert_eq!((said(w.open("fotos")), said(w.open("exemplo.com"))), ("O Windows não conseguiu abrir Fotos.".to_owned(), "O Windows não conseguiu abrir exemplo.com.".to_owned()));
}

#[test]
fn addresses_folders_and_settings_open() {
    let (f, mut w) = desk(Vec::new());
    w.look("").expect("a look");
    did(&f);
    let mut go = |what: &str, id: u64, app: &str, title: &str| {
        f.0.borrow_mut().starts.push_back((2, window(id, app, title)));
        assert_eq!(w.open(what), Ok(()));
        did(&f)
    };
    assert_eq!(go("exemplo.com", 40, "firefox", "Exemplo"), "abre https://exemplo.com; frente 40");
    assert_eq!(go("a pasta de imagens", 41, "explorer", "Imagens"), "abre explorer.exe shell:My Pictures; frente 41");
    assert_eq!(go("configurações de som", 42, "ApplicationFrameHost", "Configurações"), "abre ms-settings:sound; frente 42");
}
