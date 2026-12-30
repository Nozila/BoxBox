//! The line of AIs: who answers, when the next one takes over, and what is counted. The same stories as src/TestsRelief.cs, with
//! services that only say what they were told to say.
use boxbox_agente::bill::{Bill, Usage};
use boxbox_agente::quota::{Fail, Now};
use boxbox_agente::relief::{allow, allowed, line_up, says, Ask, Choice, Got, Ledger, Place, Relief, Said, Wire};
use std::cell::{Cell, RefCell};

/// 2026-12-29 15:00.
const START: i64 = 1_798_556_400;

#[derive(Default)]
struct World {
    /// The model and what it says; "!429" is a refusal.
    says: RefCell<Vec<(&'static str, &'static str)>>,
    asked: RefCell<Vec<String>>,
    clock: Cell<i64>,
    playing: Cell<bool>,
    blind: Vec<&'static str>,
    pause: Cell<i64>,
    bill: RefCell<Bill>,
}

impl World {
    fn of(says: &[(&'static str, &'static str)]) -> World {
        World { says: RefCell::new(says.to_vec()), clock: Cell::new(START), ..World::default() }
    }
    fn set(&self, model: &'static str, what: &'static str) {
        self.says.borrow_mut().retain(|(m, _)| *m != model);
        self.says.borrow_mut().push((model, what));
    }
    fn who(&self) -> String {
        self.asked.take().join(",")
    }
    fn pass(&self, minutes: i64) {
        self.clock.set(self.clock.get() + minutes * 60);
    }
}

impl Wire for World {
    fn ask(&self, place: &Place, q: &Ask, wait: u64) -> Result<Got, Fail> {
        let model = place.model.clone().unwrap_or_default();
        self.asked.borrow_mut().push(format!("{model}{}", if q.picture.is_some() { "+" } else { "" }));
        let said = self.says.borrow().iter().find(|(m, _)| *m == model).map_or("!404", |(_, s)| s);
        match said.strip_prefix('!') {
            Some("lento") if wait == 0 => Ok(Got { text: "tarde".to_owned(), ..Got::default() }),
            Some("lento") => Err(Fail::new(-3)),
            Some(code) => Err(Fail { pause: self.pause.get(), ..Fail::new(code.parse().expect("a code")) }),
            None => Ok(Got { text: said.to_owned(), usage: Usage { read: Some(1000), wrote: Some(50), cost: None }, ..Got::default() }),
        }
    }
    fn able(&self, place: &Place) -> bool {
        place.model.is_some()
    }
    fn sees(&self, place: &Place) -> bool {
        !self.blind.contains(&place.model.as_deref().unwrap_or(""))
    }
    fn playing(&self) -> bool {
        self.playing.get()
    }
    fn stopped(&self) -> bool {
        false
    }
    fn now(&self) -> Now {
        Now { here: self.clock.get(), utc: self.clock.get() }
    }
    fn rest(&self, ms: u64) {
        self.clock.set(self.clock.get() + i64::from(ms > 0));
    }
}

impl Ledger for World {
    fn now(&self) -> Bill {
        self.bill.borrow().clone()
    }
    fn edit(&self, change: &mut dyn FnMut(&mut Bill)) {
        change(&mut self.bill.borrow_mut());
    }
}

/// "groq/a groq/b", and what else is in the file.
fn line(keys: &str, more: &str) -> Choice {
    let seats: Vec<Place> = keys.split(' ').filter_map(|k| k.split_once('/')).map(|(maker, model)| Place::new(maker, Some(model))).collect();
    let file = line_up(&format!("{{{more}}}"), &seats).expect("a file");
    Choice::read(&file).expect("a choice")
}

fn go(w: &World, c: &Choice, picture: Option<&[u8]>) -> Result<(Got, Said), Fail> {
    Relief { choice: c, wire: w, ledger: w }.go(&Ask { system: "s", user: "oi", shape: None, picture, most: 100, web: false })
}

fn asks(w: &World, c: &Choice) -> Result<(String, String), i32> {
    go(w, c, None).map(|(got, said)| (got.text, said.why.unwrap_or_default())).map_err(|e| e.code)
}

#[test]
fn the_file_of_the_csharp_is_read_and_nothing_of_it_is_lost() {
    let old = r#"{"Use":"groq","Spare":"ollama","Models":{"groq":"m1","ollama":"qwen3:8b"},"Shelf":null,"InGame":true}"#;
    let c = Choice::read(old).expect("a choice");
    let keys = |c: &Choice| c.seats.iter().map(Place::key).collect::<Vec<_>>().join(" ");
    assert_eq!((keys(&c).as_str(), c.in_game, c.rules.on("minute"), c.rules.back), ("groq/m1 ollama/qwen3:8b", true, true, 0));
    let many = [Place::new("gemini", None), Place::new("groq", Some("m1")), Place::new("groq", Some("m2")), Place::new("groq", Some("m2")), Place::new("nada", Some("z"))];
    let new = line_up(old, &many).expect("a file");
    assert_eq!(keys(&Choice::read(&new).expect("a choice")), "gemini/ groq/m1 groq/m2");
    assert!(new.contains("\"Shelf\":null") && new.contains("\"InGame\":true") && new.contains("qwen3:8b"));
    let eyes = allow(&new, "groq/m1", &|b| b.eyes = true).and_then(|f| allow(&f, "groq/m1", &|b| b.tokens = 7)).expect("a file");
    let b = Choice::read(&eyes).expect("a choice").bound("groq/m1");
    assert_eq!((b.eyes, b.tokens), (true, 7));
    assert!(Choice::read("{quebrado").is_none() && line_up("{quebrado", &many).is_none());
    assert_eq!(keys(&Choice::read("{}").expect("a choice")), "gemini/");
}

#[test]
fn a_key_only_travels_in_the_open_inside_the_house() {
    for ok in ["https://lua.example/v1", "http://127.0.0.1:8080/v1", "http://localhost:1234", "http://[::1]:80/", "http://192.168.0.7:8080/v1", "http://10.1.2.3"] {
        assert!(allowed(ok), "{ok}");
    }
    let bad = ["http://lua.example/v1", "http://8.8.8.8", "ftp://127.0.0.1", "https://a@b.example", "https://lua.example/\nx", "https://lua.example/v1?x=1", "http://localhost.example", "http://127.0.0.1.example", "https:lua.example", ""];
    for no in bad {
        assert!(!allowed(no), "{no}");
    }
}

#[test]
fn the_next_one_takes_over_and_the_first_comes_back() {
    let (w, c) = (World::of(&[("a", "!429"), ("b", "sou o b"), ("c", "sou o c")]), line("groq/a groq/b ollama/c", ""));
    let (got, said) = go(&w, &c, None).expect("an answer");
    assert_eq!((got.text.as_str(), w.who().as_str(), said.who.as_str(), said.stood), ("sou o b", "a,b", "b, Groq", true));
    assert_eq!(said.why.as_deref(), Some("No lugar de a: limite por minuto"));
    let (text, why) = asks(&w, &c).expect("an answer");
    assert!(text == "sou o b" && w.who() == "b" && why.ends_with("descansa até 15:01"), "{why}");
    w.set("a", "voltei");
    w.pass(2);
    assert_eq!((asks(&w, &c), w.who().as_str()), (Ok(("voltei".to_owned(), String::new())), "a"));
    assert!(w.bill.borrow().rests.is_empty());
}

#[test]
fn a_situation_that_is_off_stops_and_says_why() {
    let (w, c) = (World::of(&[("a", "!429"), ("b", "sou o b")]), line("groq/a groq/b", r#""Rules":{"Minute":false}"#));
    assert_eq!((asks(&w, &c), w.who().as_str()), (Err(429), "a"));
    w.set("a", "!503");
    assert_eq!((asks(&w, &c).map(|a| a.0), w.who().as_str()), (Ok("sou o b".to_owned()), "a,b"));
    // Alone, nobody works in hiding, and it is tried even while it rests.
    let (w, c) = (World::of(&[("a", "!500")]), line("groq/a", ""));
    assert_eq!((asks(&w, &c), asks(&w, &c), w.who().as_str()), (Err(500), Err(500), "a,a"));
}

#[test]
fn a_short_limit_is_waited_for_only_once() {
    let (w, c) = (World::of(&[("a", "!429")]), line("groq/a", ""));
    w.pause.set(3);
    assert_eq!((asks(&w, &c), w.who().as_str()), (Err(429), "a,a"));
    w.pause.set(600);
    assert_eq!((asks(&w, &c), w.who().as_str()), (Err(429), "a"));
}

#[test]
fn the_patience_and_the_ceiling_of_the_person_count() {
    let (w, c) = (World::of(&[("a", "!lento"), ("b", "sou o b")]), line("groq/a groq/b", r#""Rules":{"Wait":1}"#));
    assert!(asks(&w, &c).expect("an answer").1.contains("demorou"));
    let (w, c) = (World::of(&[("a", "sou o a"), ("b", "sou o b")]), line("groq/a groq/b", r#""Bounds":{"groq/a":{"Tokens":2000}}"#));
    let all: Vec<_> = (0..3).map(|_| asks(&w, &c).expect("an answer")).collect();
    assert!(w.who() == "a,a,b" && all[2].1.contains("teto"), "{all:?}");
    w.pass(24 * 60);
    assert_eq!(asks(&w, &c).map(|a| a.0), Ok("sou o a".to_owned()));
    let (w, c) = (World::of(&[("a", "sou o a")]), line("groq/a", r#""Bounds":{"groq/a":{"Tokens":1}}"#));
    assert!(asks(&w, &c).is_ok() && asks(&w, &c) == Err(-11));
    // The limit of the day is of the internet, and not of the one of this computer.
    let (w, c) = (World::of(&[("a", "sou o a"), ("c", "sou o c")]), line("groq/a ollama/c", ""));
    w.bill.borrow_mut().most = 1;
    assert_eq!((asks(&w, &c).map(|a| a.0), asks(&w, &c).map(|a| a.0)), (Ok("sou o a".to_owned()), Ok("sou o c".to_owned())));
}

#[test]
fn each_kind_goes_first_to_the_one_that_was_chosen() {
    let (w, c) = (World::of(&[("a", "sou o a"), ("b", "sou o b")]), line("groq/a groq/b", r#""Rules":{"Agent":"groq/b"}"#));
    let (got, said) = go(&w, &c, None).expect("an answer");
    assert!(got.text == "sou o b" && !said.stood && said.why.is_some_and(|y| y.contains("tipo de pedido")));
}

#[test]
fn a_game_that_is_open_keeps_the_one_of_here_quiet() {
    let w = World::of(&[("c", "sou o c"), ("b", "sou o b")]);
    w.playing.set(true);
    let c = line("own/c groq/b", "");
    assert!(asks(&w, &c).is_ok_and(|a| a.0 == "sou o b" && a.1.contains("jogo")) && w.who() == "b");
    let c = line("own/c groq/b", r#""Rules":{"Game":false}"#);
    assert_eq!((asks(&w, &c), w.who().as_str()), (Err(-7), ""));
    assert!(says(&Fail::new(-7), &c.seats[0]).contains("espera o jogo fechar"));
}

#[test]
fn a_picture_only_leaves_with_permission() {
    let of = |w: &World, c: &Choice| (go(w, c, Some(b"x")).map(|g| g.0.text).map_err(|e| e.code), w.who());
    let w = World::of(&[("a", "sou o a"), ("b", "sou o b"), ("c", "!500")]);
    let c = line("ollama/c groq/b", "");
    assert_eq!(of(&w, &c), (Ok("sou o b".to_owned()), "c+,b".to_owned()));
    let r = Relief { choice: &c, wire: &w, ledger: &w };
    assert!(!r.away() && r.sight());
    let c = line("ollama/c groq/b", r#""Bounds":{"groq/b":{"Eyes":true}}"#);
    w.pass(60);
    assert_eq!(of(&w, &c), (Ok("sou o b".to_owned()), "c+,b+".to_owned()));
    assert!(Relief { choice: &c, wire: &w, ledger: &w }.away());
    // Who does not understand pictures gives its place to who does.
    let w = World { blind: vec!["a"], ..World::of(&[("a", "sou o a"), ("b", "sou o b")]) };
    let c = line("groq/a groq/b", "");
    assert_eq!(of(&w, &c), (Ok("sou o b".to_owned()), "b+".to_owned()));
    assert!(Relief { choice: &c, wire: &w, ledger: &w }.sight());
    let c = line("groq/a groq/b", r#""Rules":{"Kind":false}"#);
    assert!(!Relief { choice: &c, wire: &w, ledger: &w }.sight());
}

#[test]
fn what_is_told_to_the_person_is_never_what_the_service_wrote() {
    let p = Place::new("groq", Some("a"));
    for code in [-14, -13, -12, -11, -10, -9, -7, -6, -5, -4, -3, -2, -1, 0, 401, 402, 404, 429, 500] {
        let s = says(&Fail::new(code), &p);
        assert!(s.len() > 5 && s.starts_with(char::is_uppercase), "{code}: {s}");
    }
}
