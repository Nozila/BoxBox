//! What is done together with the person: choosing the account, showing where to click, watching the screen, learning by seeing, and
//! what is left when something is cut in the middle.
use boxbox_agente::agent::{Agent, Mark, Pace, Person, Stop};
use boxbox_agente::clock::Moment;
use boxbox_agente::fake::Fake;
use boxbox_agente::lesson::{knows, Class, Press};
use boxbox_agente::mind::{Fault, Mind, Query};
use boxbox_agente::steps::Line;
use boxbox_agente::{guide, vigil};
use boxbox_guarda::guard::{Area, Sight, Spot};
use std::cell::RefCell;

fn spot(kind: &str, name: &str, (x, y, w, h): (i32, i32, i32, i32)) -> Spot {
    Spot { kind: kind.to_owned(), name: name.to_owned(), place: Area { x, y, w, h }, ..Spot::default() }
}

fn window(app: &str, title: &str, spots: Vec<Spot>) -> Sight {
    Sight { app: app.to_owned(), title: title.to_owned(), spots, place: Area { x: 0, y: 0, w: 900, h: 600 }, ..Sight::default() }
}

/// Says one of these at a time, and then always the last.
struct Writer(Vec<&'static str>, RefCell<Vec<String>>);

impl Mind for Writer {
    fn small(&self) -> bool {
        false
    }
    fn fill(&self, _: &Query) -> Result<String, Fault> {
        Err(Fault("só escreve".to_owned()))
    }
    fn write(&self, _: &str, user: &str) -> Result<Vec<String>, Fault> {
        let n = self.1.borrow().len();
        self.1.borrow_mut().push(user.to_owned());
        Ok(self.0[n.min(self.0.len() - 1)].lines().map(str::to_owned).collect())
    }
}

/// What the person answers, what they write by themselves after so many looks at the keyboard, and what they were shown.
#[derive(Default)]
struct Beside {
    answers: Vec<&'static str>,
    types: Vec<(usize, &'static str)>,
    asked: Vec<String>,
    shown: Vec<String>,
}

impl Person for Beside {
    fn shows(&mut self, what: &str) {
        self.shown.push(what.to_owned());
    }
    fn allows(&mut self, question: &str) -> bool {
        self.asked.push(question.to_owned());
        false
    }
    fn typed(&mut self) -> Option<String> {
        let (left, _) = self.types.first_mut()?;
        if *left > 0 {
            *left -= 1;
            return None;
        }
        Some(self.types.remove(0).1.to_owned())
    }
    fn answers(&mut self, question: &str) -> Option<String> {
        self.asked.push(question.to_owned());
        if self.answers.is_empty() { None } else { Some(self.answers.remove(0).to_owned()) }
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

fn day() -> Moment {
    Moment::new(2026, 12, 30, 9, 30).expect("a day")
}

fn accounts() -> Fake {
    let one = |name: &str, x: i32| spot("item", name, (x, 100, 96, 96));
    let ask = window("lua.exe", "Escolha uma conta", vec![spot("texto", "Quem está jogando?", (200, 40, 200, 20)), one("rafa", 200), one("marina", 400), spot("botão", "Fechar", (860, 0, 30, 30))]);
    let shop = window("lua.exe", "Lua Torta", vec![spot("botão", "Loja", (10, 10, 80, 30)), spot("botão", "Biblioteca", (100, 10, 80, 30)), spot("texto", "Novidades da semana", (10, 80, 300, 30))]);
    Fake::new(vec![ask, shop]).on(0, "clicar rafa", 1).on(0, "clicar marina", 1)
}

#[test]
fn the_account_is_the_one_that_was_said() {
    for (request, given, answers, clicked, asked) in [
        ("entra na loja com a segunda conta", None, vec![], "clicar marina", 0),
        ("entra na loja", None, vec!["a primeira"], "clicar rafa", 1),
        ("entra na loja", None, vec!["a da Bia", "a última"], "clicar marina", 2),
        ("entra na loja", Some("marina"), vec![], "clicar marina", 0),
    ] {
        let (mut screen, mind, mut person, mut pace) = (accounts(), Writer(vec!["desisto Parei."], RefCell::default()), Beside { answers, ..Beside::default() }, Still::default());
        let mut agent = Agent::new(request, day(), &mut screen, Some(&mind), &mut person, &mut pace);
        agent.given = given.map(str::to_owned);
        agent.run();
        assert_eq!((screen.done.first().map(String::as_str), person.asked.iter().filter(|q| q.contains("conta")).count()), (Some(clicked), asked), "{request} {given:?} {:?}", person.asked);
    }
    // With nobody to say it, nothing is clicked, and the question stays.
    let (mut screen, mind, mut person, mut pace) = (accounts(), Writer(vec!["desisto Parei."], RefCell::default()), Beside::default(), Still::default());
    let end = Agent::new("entra na loja", day(), &mut screen, Some(&mind), &mut person, &mut pace).run();
    assert!(!end.good && screen.done.is_empty() && end.open.as_deref().is_some_and(|q| q.starts_with("Qual conta eu uso?")), "{end:?}");
}

#[test]
fn a_password_is_never_of_the_program() {
    let secret = Spot { secret: true, ..spot("campo", "Senha", (10, 10, 200, 30)) };
    let ask = accounts().look_at(0);
    let mut screen = Fake::new(vec![ask, window("lua.exe", "Lua Torta", vec![secret])]).on(0, "clicar rafa", 1);
    let (mind, mut person, mut pace) = (Writer(vec!["desisto Parei."], RefCell::default()), Beside { answers: vec!["a primeira"], ..Beside::default() }, Still::default());
    let end = Agent::new("entra na loja", day(), &mut screen, Some(&mind), &mut person, &mut pace).run();
    assert!(end.says.starts_with("Essa conta pediu a senha.") && screen.done == ["clicar rafa"], "{end:?} {:?}", screen.done);
}

/// Before each step it is written what is about to be done, and after it, that nothing is open.
#[test]
fn each_step_is_written_down_before_and_after() {
    let (mut screen, mind, mut person, mut pace) = (accounts(), Writer(vec!["desisto Parei."], RefCell::default()), Beside::default(), Still::default());
    screen.busy = 40;
    let marks = RefCell::new(Vec::new());
    let write = |m: &Mark| marks.borrow_mut().push((m.open.map(str::to_owned), m.did.to_vec()));
    let mut agent = Agent::new("entra na loja com a segunda conta", day(), &mut screen, Some(&mind), &mut person, &mut pace);
    agent.journal = Some(&write);
    let end = agent.run();
    let marks = marks.into_inner();
    assert_eq!((marks[0].0.as_deref(), marks[1].0.as_deref(), marks[1].1.concat()), (Some("Clicando em marina"), None, "cliquei em marina".to_owned()));
    assert!(end.did == ["cliquei em marina"] && end.trail.starts_with("clicar"), "{end:?}");
    // The person had the mouse in their hand, and it waited.
    assert!(person.shown.iter().any(|s| s.starts_with("Você está usando o computador.")) && pace.0 >= 3900, "{:?}", person.shown);
}

#[test]
fn shows_where_without_clicking() {
    let screen = || Fake::new(vec![window("notas.exe", "Notas", vec![spot("menu", "Arquivo", (10, 5, 60, 20)), spot("botão", "Salvar", (800, 550, 60, 30))])]);
    let (mut here, mut person, mut pace) = (screen(), Beside::default(), Still::default());
    let end = guide::run("onde fica o botão salvar na tela", &mut here, None, &mut person, &mut pace, &Stop::default());
    assert!(end.good && end.says == "Aqui: botão “Salvar”, embaixo, à direita.", "{end:?}");
    let end = guide::run("me guia para exportar", &mut here, None, &mut person, &mut pace, &Stop::default());
    assert!(!end.good && end.says.contains("inteligência artificial"), "{end:?}");
    let mind = Writer(vec!["clicar 1\nmostrar 1 \"Arquivo\" | Abra este menu.", "pronto | Agora é só escolher PDF."], RefCell::default());
    person.types = vec![(2, "feito")];
    let end = guide::run("me guia para exportar", &mut here, Some(&mind), &mut person, &mut pace, &Stop::default());
    assert!(end.good && end.says == "Agora é só escolher PDF." && here.done.is_empty(), "{end:?} {:?}", here.done);
    assert!(person.shown.contains(&"Abra este menu (menu “Arquivo”, no alto, à esquerda)".to_owned()) && mind.1.borrow()[1].contains("mostrei: Abra este menu"), "{:?}", person.shown);
}

#[test]
fn tells_when_it_happens() {
    let on = |text: &str| window("lua.exe", "Transferências", vec![spot("texto", text, (10, 10, 200, 20))]);
    let run = |later: Option<(usize, usize)>, what: &str, mind: Option<&dyn Mind>| {
        let mut screen = Fake::new(vec![on("Baixando o mapa, 40%"), on("Download concluído")]);
        screen.later = later;
        let (mut person, mut pace) = (Beside::default(), Still::default());
        let end = vigil::run(what, &mut screen, mind, &mut person, &mut pace, &Stop::default());
        (end.good, end.says, pace.0)
    };
    let (good, says, took) = run(Some((4, 1)), "o download terminar", None);
    assert!(good && says == "Aconteceu: o download terminar." && took < 60_000, "{says} {took}");
    let (good, _, took) = run(None, "o download terminar", None);
    assert!(!good && took > 6 * 3_600_000, "{took}");
    let (good, says, _) = run(Some((2, 1)), "aparecer “concluído”", None);
    assert!(good, "{says}");
    let (good, says, _) = run(Some((2, 1)), "a tela mudar de cor", None);
    assert!(!good && says.contains("entre aspas"), "{says}");
}

#[test]
fn learns_by_seeing() {
    let (field, button) = (spot("campo", "Valor", (10, 10, 100, 20)), spot("botão", "Fechar caixa", (10, 50, 100, 20)));
    let on = |value: Option<&str>| {
        let f = Spot { value: value.unwrap_or("").to_owned(), ..field.clone() };
        Sight { focus: value.map(|_| f.clone()), ..window("luatorta.exe", "Caixa do dia", vec![f, button.clone()]) }
    };
    let shell = Sight { shut: Some("Terminal é particular.".to_owned()), ..window("terminal.exe", "Terminal", vec![]) };
    let mut screen = Fake::new(vec![shell, on(None), on(Some("")), on(Some("250"))]);
    let at = |x: i32, y: i32, left: bool| Press { at: (x, y), left, right: false };
    screen.mouse = vec![
        (60, at(0, 0, false), None),
        (60, at(0, 0, false), Some(1)),
        (3, at(20, 20, true), None),
        (60, at(20, 20, false), Some(2)),
        (60, at(20, 20, false), Some(3)),
        (3, at(20, 60, true), None),
        (60, at(20, 60, false), None),
        (1, at(20, 60, false), Some(0)),
    ];
    let (mut person, mut pace, mut ways) = (Beside { types: vec![(420, "terminei")], ..Beside::default() }, Still::default(), Vec::new());
    let apps = ["Lua Torta".to_owned()];
    let end = Class { screen: &mut screen, person: &mut person, pace: &mut pace, stop: &Stop::default(), apps: &apps, time: String::new() }.learn("fechar o caixa", &mut ways);
    assert!(end.good && end.says.starts_with("Aprendi em 3 passos."), "{end:?}");
    let steps = ways[0].steps.join("\n");
    assert!(steps.starts_with("abrir Lua Torta\nescrever") && steps.contains("250") && steps.ends_with("clicar \"Fechar caixa\""), "{steps}");
    assert!(ways[0].taught && knows(&ways, "fechar o caixa") && !knows(&ways, "abrir a loja") && screen.done.is_empty());
}

#[test]
fn an_hour_of_another_place_is_told_in_the_one_of_here() {
    use boxbox_agente::clock::{human, zone};
    zone(-3 * 3600);
    assert_eq!(human("Começa em 2026-12-31T19:00Z.", "", day()), "Começa em 31/12 às 16:00.");
    assert_eq!(human("Começa em 2026-12-31T01:00+02:00.", "", day()), "Começa em 30/12 às 20:00.");
}

/// What was opened asks who is using it, and there is no AI at all: the person says it, and the place is opened again.
#[test]
fn the_account_is_chosen_without_an_ai() {
    let one = |name: &str, x: i32| spot("item", name, (x, 100, 96, 96));
    let desk = window("explorer.exe", "Área de trabalho", vec![spot("item", "Lixeira", (10, 10, 60, 60))]);
    let ask = window("lua.exe", "Escolha uma conta", vec![spot("texto", "Quem está jogando?", (200, 40, 200, 20)), one("rafa", 200), one("marina", 400), spot("botão", "Fechar", (860, 0, 30, 30))]);
    let shop = window("lua.exe", "Lua Torta", vec![spot("botão", "Loja", (10, 10, 80, 30)), spot("botão", "Biblioteca", (100, 10, 80, 30)), spot("texto", "Novidades da semana", (10, 80, 300, 30))]);
    for (address, answers, good, did, asked) in [
        ("lua", vec!["a segunda"], true, vec!["abrir lua", "clicar marina"], 1),
        ("https://lua.example/loja", vec!["rafa"], true, vec!["abrir https://lua.example/loja", "clicar rafa", "abrir https://lua.example/loja"], 1),
        // With nobody to say it, nothing is chosen.
        ("lua", vec![], false, vec!["abrir lua"], 1),
    ] {
        let open = format!("abrir {address}");
        let mut screen = Fake::new(vec![desk.clone(), ask.clone(), shop.clone()]).on(0, &open, 1).on(1, "clicar rafa", 2).on(1, "clicar marina", 2).on(2, &open, 2);
        let (mut person, mut pace) = (Beside { answers, ..Beside::default() }, Still::default());
        let plan = |_: &str, _: bool| Line::parse(&open).map(|l| vec![l]);
        let mut agent = Agent::new("abre a loja da lua", day(), &mut screen, None, &mut person, &mut pace);
        agent.plans = Some(&plan);
        let end = agent.run();
        assert_eq!((end.good, screen.done.iter().map(String::as_str).collect::<Vec<_>>(), person.asked.iter().filter(|q| q.contains("conta")).count()), (good, did, asked), "{address}: {end:?}");
    }
}
