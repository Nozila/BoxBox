//! The rules, on a computer that is invented: windows of Ana and Leo, and a desk that writes down everything that is done.
use super::*;
use std::cell::RefCell;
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
        self.0.borrow().windows.clone()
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
    fn owner(&self, _: (i32, i32)) -> u32 {
        let me = self.0.borrow();
        let front = me.windows.iter().find(|w| w.id == me.front).map_or(0, |w| w.process);
        if me.covered { 999 } else { front }
    }
    fn read(&mut self, windows: &[u64]) -> Option<Vec<Thing>> {
        self.does(format!("ler {windows:?}"));
        Some(self.0.borrow().things.clone())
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
        let p = self.0.borrow().things[at].place;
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
