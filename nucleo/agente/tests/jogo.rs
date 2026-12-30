//! A game opens in the middle of a task: the AI that shares the graphics chip with it stops, and the next one of the line goes on
//! from where the task was, without doing again what was already done.
use boxbox_agente::agent::{Agent, End, Pace, Person};
use boxbox_agente::clock::Moment;
use boxbox_agente::fake::Fake;
use boxbox_agente::mind::{Fault, Mind, Query};
use boxbox_guarda::guard::{Sight, Spot};
use std::cell::{Cell, RefCell};

const GAME: &str = "Espera o jogo fechar.";

fn window(title: &str, spots: &[(&str, &str)]) -> Sight {
    let spots = spots.iter().map(|(kind, name)| Spot { kind: (*kind).to_owned(), name: (*name).to_owned(), ..Spot::default() });
    Sight { app: "app.exe".to_owned(), title: title.to_owned(), spots: spots.collect(), ..Sight::default() }
}

/// Writes one answer at a time, and has to stop after so many of them.
struct Writer {
    says: Vec<&'static str>,
    until: usize,
    asked: RefCell<Vec<String>>,
    /// A question that it was asked after it had to stop is cut, like one that was on its way.
    away: Cell<bool>,
}

impl Writer {
    fn new(says: &[&'static str], until: usize) -> Writer {
        Writer { says: says.to_vec(), until, asked: RefCell::default(), away: Cell::new(until == 0) }
    }
}

impl Mind for Writer {
    fn small(&self) -> bool {
        false
    }
    fn fill(&self, _: &Query) -> Result<String, Fault> {
        Err(Fault(GAME.to_owned()))
    }
    fn write(&self, _: &str, user: &str) -> Result<Vec<String>, Fault> {
        let n = self.asked.borrow().len();
        if n >= self.until {
            self.away.set(true);
            return Err(Fault(GAME.to_owned()));
        }
        self.asked.borrow_mut().push(user.to_owned());
        Ok(self.says[n.min(self.says.len() - 1)].lines().map(str::to_owned).collect())
    }
    fn yields(&self) -> Option<String> {
        self.away.get().then(|| GAME.to_owned())
    }
}

#[derive(Default)]
struct Someone(Vec<String>);

impl Person for Someone {
    fn because(&mut self, why: &str) {
        self.0.push(why.to_owned());
    }
    fn allows(&mut self, question: &str) -> bool {
        panic!("nobody has to be asked: {question}");
    }
    fn answers(&mut self, question: &str) -> Option<String> {
        panic!("nobody has to be asked: {question}");
    }
}

#[derive(Default)]
struct Still(u64);

impl Pace for Still {
    fn now(&mut self) -> u64 {
        self.0
    }
    fn rest(&mut self, ms: u64) {
        self.0 += ms;
    }
}

fn garden() -> Fake {
    let windows = vec![
        window("Casa", &[("item", "Quarto"), ("item", "Quintal"), ("item", "Sala")]),
        window("Quintal", &[("botão", "Regar as plantas"), ("texto", "Terra seca")]),
        window("Quintal", &[("texto", "Plantas regadas")]),
    ];
    Fake::new(windows).on(0, "clicar Quintal", 1).on(1, "clicar Regar as plantas", 2)
}

fn run(screen: &mut Fake, first: &Writer, next: &[&Writer], person: &mut Someone) -> End {
    let (day, mut pace) = (Moment::new(2026, 12, 29, 9, 30).expect("a day"), Still::default());
    let mut agent = Agent::new("rega as plantas do quintal", day, screen, Some(first), person, &mut pace);
    agent.reserve = next.iter().map(|w| *w as &dyn Mind).collect();
    agent.run()
}

#[test]
fn the_next_one_goes_on_from_there() {
    let (mut screen, mut person) = (garden(), Someone::default());
    let first = Writer::new(&["clicar 2 \"Quintal\""], 1);
    let next = Writer::new(&["clicar 1 \"Regar as plantas\"", "pronto Plantas regadas."], 9);
    let end = run(&mut screen, &first, &[&next], &mut person);
    assert_eq!(screen.done, ["clicar Quintal", "clicar Regar as plantas"], "{end:?}");
    assert!(end.good, "{end:?}");
    let asked = next.asked.borrow();
    assert!(asked[0].contains("clicar \"Quintal\"") && asked[0].contains("Regar as plantas"), "{}", asked[0]);
    // Having been cut is not being stuck.
    assert!(!asked[0].contains("Atenção:"), "{}", asked[0]);
    assert!(person.0.iter().any(|w| w.starts_with(GAME) && w.contains("continua")), "{:?}", person.0);
}

#[test]
fn one_that_also_has_to_wait_is_passed_over() {
    let (mut screen, mut person) = (garden(), Someone::default());
    let (first, second) = (Writer::new(&["ler"], 0), Writer::new(&["ler"], 0));
    let third = Writer::new(&["clicar 2 \"Quintal\"", "clicar 1 \"Regar as plantas\"", "pronto Plantas regadas."], 9);
    assert!(run(&mut screen, &first, &[&second, &third], &mut person).good);
    assert!(first.asked.borrow().is_empty() && second.asked.borrow().is_empty());
}

#[test]
fn with_nobody_next_it_stops_and_says_why() {
    let (mut screen, mut person) = (garden(), Someone::default());
    let end = run(&mut screen, &Writer::new(&["clicar 2 \"Quintal\""], 1), &[], &mut person);
    assert!(!end.good && end.says.starts_with(GAME) && end.says.contains("1 passo"), "{end:?}");
    assert_eq!(screen.done, ["clicar Quintal"]);
}

/// It says yes to whatever is not doing something once more.
#[derive(Default)]
struct Once(Vec<String>);

impl Person for Once {
    fn shows(&mut self, _: &str) {}
    fn allows(&mut self, question: &str) -> bool {
        self.0.push(question.to_owned());
        !question.starts_with("Eu já")
    }
    fn answers(&mut self, _: &str) -> Option<String> {
        None
    }
}

#[test]
fn an_ai_that_insists_does_not_publish_twice() {
    let wall = |more: &[(&str, &str)]| window("Mural", &[&[("botão", "Publicar")], more, &[("texto", "a"), ("texto", "b"), ("texto", "c")]].concat());
    let screen = || Fake::new(vec![wall(&[]), wall(&[("texto", "Seu recado está no mural")])]).on(0, "clicar Publicar", 1);
    let (day, first) = (Moment::new(2026, 12, 29, 9, 30).expect("a day"), Writer::new(&["clicar 1 \"Publicar\""], 9));
    let (mut wall, mut person, mut pace) = (screen(), Once::default(), Still::default());
    let mut agent = Agent::new("resolve o recado do mural pra mim", day, &mut wall, Some(&first), &mut person, &mut pace);
    let end = agent.run();
    let trail = agent.left();
    assert_eq!(wall.done.iter().filter(|d| *d == "clicar Publicar").count(), 1, "{end:?} {:?}", wall.done);
    // The next time the same is asked, it already knows, and asks before the first one.
    let (mut wall, mut person, mut pace) = (screen(), Once::default(), Still::default());
    let mut agent = Agent::new("resolve o recado do mural pra mim", day, &mut wall, Some(&first), &mut person, &mut pace);
    agent.tried = trail;
    agent.run();
    assert!(wall.done.is_empty() && person.0.iter().any(|q| q.contains("na tentativa anterior deste pedido")), "{:?} {:?}", wall.done, person.0);
}
