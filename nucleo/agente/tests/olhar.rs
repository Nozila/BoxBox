//! An AI that works by looking, in the same loop as the others: the picture at every step, what the program tells it about the
//! last one, and the rules, the questions and the checks of the end that are the same for all of them.
use boxbox_agente::agent::{Agent, End, Pace, Person};
use boxbox_agente::clock::Moment;
use boxbox_agente::fake::Fake;
use boxbox_agente::mind::{Fault, Mind, Query};
use boxbox_agente::native::{Message, Part};
use boxbox_guarda::guard::{Area, Sight, Spot};
use std::cell::{Cell, RefCell};

fn window(title: &str, spots: &[(&str, &str)]) -> Sight {
    let place = |i: usize| Area { x: 100, y: 100 * (i as i32 + 1), w: 200, h: 40 };
    let spot = |(i, (kind, name)): (usize, &(&str, &str))| Spot { kind: (*kind).to_owned(), name: (*name).to_owned(), place: place(i), ..Spot::default() };
    let place = Area { x: 0, y: 0, w: 1000, h: 1000 };
    Sight { app: "app.exe".to_owned(), title: title.to_owned(), place, spots: spots.iter().enumerate().map(spot).collect(), ..Sight::default() }
}

fn does(act: &str, call: &str) -> String {
    format!("<think>x</think>\nAction: {act}\n<tool_call>\n{{\"name\": \"computer_use\", \"arguments\": {{{call}}}}}\n</tool_call>")
}

fn click(name: &str) -> String {
    does(&format!("Click \"{name}\"."), r#""action": "click", "coordinate": [500, 990]"#)
}

fn ends(status: &str, says: &str) -> String {
    does("Finish.", &format!(r#""action": "terminate", "status": "{status}", "msg_to_user": "{says}""#))
}

/// Says what was written for it, in order, and at the end repeats the last one.
struct Eyes {
    sees: bool,
    /// It answers with an error whenever there is a picture.
    refuses: bool,
    says: Vec<String>,
    at: Cell<usize>,
    /// The last message of each time it was asked, and whether that one had a picture.
    heard: RefCell<Vec<(String, bool)>>,
}

impl Eyes {
    fn new(says: Vec<String>) -> Eyes {
        Eyes { sees: true, refuses: false, says, at: Cell::new(0), heard: RefCell::default() }
    }
}

impl Mind for Eyes {
    fn small(&self) -> bool {
        true
    }
    fn fill(&self, q: &Query) -> Result<String, Fault> {
        assert!(["verb:", "quer:", "linha:", "item:"].iter().any(|s| q.shape.starts_with(s)), "it was not trained to fill this form: {}", q.shape);
        match q.user {
            "rega as plantas" => Ok(r#"{"verb":"regar","english":"water the plants"}"#.to_owned()),
            _ => Err(Fault("não sei".to_owned())),
        }
    }
    fn write(&self, _system: &str, _user: &str) -> Result<Vec<String>, Fault> {
        panic!("it was not asked to write");
    }
    fn sees(&self) -> bool {
        self.sees
    }
    fn native(&self) -> bool {
        true
    }
    fn talk(&self, said: &[Message]) -> Result<String, Fault> {
        let last = said.last().expect("a message");
        let text = |p: &Part| if let Part::Text(t) = p { t.clone() } else { String::new() };
        let seen = last.parts.contains(&Part::Picture(&[1, 2, 3]));
        self.heard.borrow_mut().push((last.parts.iter().map(text).collect(), seen));
        if self.refuses && seen {
            return Err(Fault("a imagem não coube".to_owned()));
        }
        let i = self.at.replace(self.at.get() + 1);
        Ok(self.says[i.min(self.says.len() - 1)].clone())
    }
}

#[derive(Default)]
struct Someone {
    yes: bool,
    questions: Vec<String>,
    told: Vec<String>,
}

impl Person for Someone {
    fn because(&mut self, why: &str) {
        self.told.push(why.to_owned());
    }
    fn allows(&mut self, question: &str) -> bool {
        self.questions.push(question.to_owned());
        self.yes
    }
    fn answers(&mut self, question: &str) -> Option<String> {
        self.questions.push(question.to_owned());
        None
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

fn run(request: &str, screen: &mut Fake, mind: &Eyes, person: &mut Someone) -> End {
    let day = Moment::new(2026, 12, 29, 9, 30).expect("a day");
    Agent::new(request, day, screen, Some(mind), person, &mut Still::default()).run()
}

/// Two screens to the button, and then it says in English that it is done.
fn garden(picture: bool) -> (Fake, Eyes) {
    let windows = vec![
        window("Casa", &[("item", "Quarto"), ("item", "Quintal")]),
        window("Quintal", &[("botão", "Regar as plantas"), ("texto", "Terra seca")]),
        window("Quintal", &[("texto", "Plantas regadas")]),
    ];
    let mut screen = Fake::new(windows).on(0, "clicar Quintal", 1).on(1, "clicar Regar as plantas", 2);
    screen.picture = picture.then(|| vec![1, 2, 3]);
    (screen, Eyes::new(vec![click("Quintal"), click("Regar as plantas"), ends("success", "I watered the plants.")]))
}

#[test]
fn it_gets_a_picture_at_every_step() {
    let ((mut screen, mind), mut person) = (garden(true), Someone::default());
    let end = run("rega as plantas", &mut screen, &mind, &mut person);
    assert_eq!(screen.done, ["clicar Quintal", "clicar Regar as plantas"]);
    // The screen says it in the verb of the request: that ends it, and nothing in English reaches the person.
    assert!(end.good && end.says == "Plantas regadas.", "{}", end.says);
    let heard = mind.heard.into_inner();
    assert!(heard.len() > 1 && heard.iter().all(|h| h.1), "{heard:?}");
    assert!(heard[0].0.contains("Instruction: rega as plantas\n(Roughly, in English: water the plants. The words") && heard[0].0.contains("- item \"Quintal\" at (200,220)"));
    assert!(!heard[0].0.contains("Note from the program") && heard[1].0.contains("- button \"Regar as plantas\""));
    assert!(!person.told.iter().any(|t| t.contains("sem a imagem")), "{:?}", person.told);
}

/// Without a picture it goes by the names, and the person is told why, once.
#[test]
fn without_a_picture_it_uses_the_names_and_says_so() {
    let go = |picture: bool, sees: bool, refuses: bool| {
        let ((mut screen, mind), mut person) = (garden(picture), Someone::default());
        let mind = Eyes { sees, refuses, ..mind };
        let end = run("rega as plantas", &mut screen, &mind, &mut person);
        assert_eq!(screen.done, ["clicar Quintal", "clicar Regar as plantas"], "{}", end.says);
        assert!(end.good, "{}", end.says);
        let why: Vec<String> = person.told.into_iter().filter(|t| t.contains("sem a imagem")).collect();
        assert_eq!(why.len(), 1, "{why:?}");
        (why.concat(), mind.heard.into_inner())
    };
    for (picture, sees, reason) in [(false, true, "ainda não sei fazer neste sistema"), (true, false, "não recebe imagens")] {
        let (why, heard) = go(picture, sees, false);
        assert!(why.contains(reason), "{why}");
        assert!(heard.iter().all(|h| !h.1 && h.0.contains("There is no picture of this screen")), "{heard:?}");
    }
    let (why, heard) = go(true, true, true);
    assert!(why.contains("não aceitou a imagem"), "{why}");
    assert_eq!(heard.iter().filter(|h| h.1).count(), 1);
}

#[test]
fn the_rules_and_the_person_decide_the_same() {
    let go = |name: &str, yes: bool| {
        let windows = vec![window("Conversa", &[("botão", name)]), window("Conversas", &[("item", "Ana")])];
        let mut screen = Fake::new(windows).on(0, &format!("clicar {name}"), 1);
        screen.picture = Some(vec![1, 2, 3]);
        let (mind, mut person) = (Eyes::new(vec![click(name), ends("success", "Done.")]), Someone { yes, ..Someone::default() });
        let end = run("faz isso", &mut screen, &mind, &mut person);
        (screen.done, person.questions.len(), end.good)
    };
    assert_eq!(go("Excluir conversa", false), (vec![], 1, false));
    let (done, asked, _) = go("Excluir conversa", true);
    assert_eq!((done, asked), (vec!["clicar Excluir conversa".to_owned()], 1));
    // Money never goes, whatever the person would say.
    assert_eq!(go("Finalizar compra", true), (vec![], 0, false));
}

/// It says that it is done, and the screen says the opposite: it is told so, and goes on.
#[test]
fn what_can_be_read_is_checked_before_the_end() {
    let sound = |mark: &str| {
        let mut w = window("Avisos", &[("opção", "Som de mensagem"), ("botão", "Fechar")]);
        w.spots[0].mark = Some(mark.to_owned());
        w
    };
    let mut screen = Fake::new(vec![sound("desligado"), sound("ligado")]).on(0, "clicar Som de mensagem", 1);
    screen.picture = Some(vec![1, 2, 3]);
    let done = || ends("success", "The sound is on.");
    let (mind, mut person) = (Eyes::new(vec![done(), click("Som de mensagem"), done()]), Someone::default());
    let end = run("liga o som das mensagens", &mut screen, &mind, &mut person);
    assert_eq!(screen.done, ["clicar Som de mensagem"], "{}", end.says);
    assert!(end.good && !end.says.contains("sound"), "{}", end.says);
    let heard = mind.heard.into_inner();
    assert!(heard[1].0.contains("Note from the program: quis terminar -> ainda não está pronto"), "{}", heard[1].0);
}

/// The switch is as it was asked, and a "Salvar" is waiting: it is told what changed, and only then it ends.
#[test]
fn a_switch_waits_for_the_button_that_saves() {
    let sound = |mark: &str, more: (&str, &str)| {
        let mut w = window("Avisos", &[("opção", "Som de mensagem"), more]);
        w.spots[0].mark = Some(mark.to_owned());
        w
    };
    let save = ("botão", "Salvar");
    let windows = vec![sound("desligado", save), sound("ligado", save), sound("ligado", ("texto", "Tudo certo"))];
    let mut screen = Fake::new(windows).on(0, "clicar Som de mensagem", 1).on(1, "clicar Salvar", 2);
    screen.picture = Some(vec![1, 2, 3]);
    let says = vec![click("Som de mensagem"), click("Salvar"), ends("success", "The sound is on.")];
    let (mind, mut person) = (Eyes::new(says), Someone::default());
    let end = run("liga o som das mensagens", &mut screen, &mind, &mut person);
    assert_eq!(screen.done, ["clicar Som de mensagem", "clicar Salvar"], "{}", end.says);
    let heard = mind.heard.into_inner();
    assert!(heard.len() > 1 && heard[1].0.contains("Your last action worked: \"Som de mensagem\" is now on."), "{heard:?}");
}

/// A question ends with its answer, and that one does reach the person.
#[test]
fn a_question_ends_with_the_answer() {
    let mut screen = Fake::new(vec![window("Contas", &[("texto", "A conta de luz vence dia 18/03")])]);
    screen.picture = Some(vec![1, 2, 3]);
    let (mind, mut person) = (Eyes::new(vec![ends("success", "A conta de luz vence dia 18/03.")]), Someone::default());
    let end = run("que dia vence a conta de luz?", &mut screen, &mind, &mut person);
    assert!(end.good && end.says.contains("18/03"), "{}", end.says);
}

/// It says that it is done and touched nothing: it hears that once, and then the person is told that it could not be checked.
#[test]
fn done_without_doing_anything_is_not_done() {
    let mut screen = Fake::new(vec![window("Loja", &[("botão", "Outro"), ("texto", "Resumo")])]);
    screen.picture = Some(vec![1, 2, 3]);
    let (mind, mut person) = (Eyes::new(vec![ends("success", "")]), Someone::default());
    let end = run("resolve isso na página pra mim", &mut screen, &mind, &mut person);
    let heard = mind.heard.into_inner();
    assert!(!end.good && end.says.starts_with("Não consegui confirmar na tela que ficou pronto: ") && screen.done.is_empty(), "{}", end.says);
    assert!(heard.len() == 2 && heard[1].0.contains("você ainda não fez nada"), "{heard:?}");
}

/// What has no name is clicked where the picture shows it, with the same question before what matters.
#[test]
fn what_only_the_picture_shows_is_clicked_by_its_point() {
    let go = |act: &str, at: &str, yes: bool| {
        let windows = vec![window("Desenho", &[("botão", "Novo")]), window("Desenho", &[("texto", "Árvore escolhida")])];
        let mut screen = Fake::new(windows).on(0, "ponto 800 900", 1);
        screen.picture = Some(vec![1, 2, 3]);
        let point = does(act, &format!(r#""action": "click", "coordinate": {at}"#));
        let (mind, mut person) = (Eyes::new(vec![point, ends("failure", "Não deu.")]), Someone { yes, ..Someone::default() });
        run("clica na árvore do desenho", &mut screen, &mind, &mut person);
        (screen.done.concat(), person.questions.len())
    };
    assert_eq!(go("Click the tree.", "[800, 900]", false), ("ponto 800 900".to_owned(), 0));
    assert_eq!(go("Click the button to delete everything.", "[800, 900]", false), (String::new(), 1));
    assert_eq!(go("Click the button to delete everything.", "[800, 900]", true), ("ponto 800 900".to_owned(), 1));
    // At that point there is something with a name: it is that thing that is clicked.
    assert_eq!(go("Click the tree.", "[150, 110]", false), ("clicar Novo".to_owned(), 0));
}

/// An AI that writes steps in lines, and that answers for each enlarged piece what was written for it.
struct Writer {
    says: Vec<&'static str>,
    near: [&'static str; 4],
    at: Cell<usize>,
    /// The pieces it was shown, and what it was asked about them.
    shown: RefCell<Vec<(u8, String)>>,
    heard: RefCell<Vec<String>>,
}

impl Writer {
    fn new(says: &[&'static str], near: [&'static str; 4]) -> Writer {
        Writer { says: says.to_vec(), near, at: Cell::new(0), shown: RefCell::default(), heard: RefCell::default() }
    }
}

impl Mind for Writer {
    fn small(&self) -> bool {
        false
    }
    fn fill(&self, _q: &Query) -> Result<String, Fault> {
        Err(Fault("não preencho".to_owned()))
    }
    fn write(&self, _system: &str, user: &str) -> Result<Vec<String>, Fault> {
        self.heard.borrow_mut().push(user.to_owned());
        let i = self.at.replace(self.at.get() + 1);
        Ok(self.says[i.min(self.says.len() - 1)].split('/').map(str::to_owned).collect())
    }
    fn sees(&self) -> bool {
        true
    }
    fn write_seeing(&self, system: &str, user: &str, picture: &[u8]) -> Result<Vec<String>, Fault> {
        let [piece] = picture else { return self.write(system, user) };
        self.shown.borrow_mut().push((*piece, user.to_owned()));
        Ok(vec![String::new(), self.near[usize::from(*piece) - 1].to_owned()])
    }
}

fn draws(mind: &Writer, yes: bool) -> (Vec<String>, String, Someone) {
    let buttons = [("botão", "Novo"), ("botão", "Excluir")];
    let mut screen = Fake::new(vec![window("Desenho", &buttons), window("Desenho novo", &buttons)]).on(0, "clicar Novo", 1);
    screen.picture = Some(vec![1, 2, 3]);
    let (day, mut person, mut pace) = (Moment::new(2026, 12, 29, 9, 30).expect("a day"), Someone { yes, ..Someone::default() }, Still::default());
    let mut agent = Agent::new("arruma o desenho", day, &mut screen, Some(mind), &mut person, &mut pace);
    let _ = agent.run();
    let trail = agent.trail().join("\n");
    (screen.done, trail, person)
}

/// It is not in the whole picture: it is looked for from near, piece by piece, and only what is found is clicked.
#[test]
fn what_is_too_small_is_looked_for_from_near() {
    let mind = Writer::new(&["ver", "ponto nao | a engrenagem/clicar \"Novo\"", "desisto cansei"], ["não", "Ela está em 500 500", "não", "não"]);
    let (done, trail, person) = draws(&mind, false);
    // The middle of the second piece, that begins at 440 and is 560 wide. What was written after it was thought before it.
    assert_eq!(done, ["ponto 720 280"], "{trail}");
    assert_eq!(mind.shown.into_inner(), [(1, "Procure: a engrenagem".to_owned()), (2, "Procure: a engrenagem".to_owned())]);
    assert!(person.questions.is_empty() && mind.heard.borrow()[1].contains("e eu olho de perto"));

    let mind = Writer::new(&["ver", "ponto direito nao | a engrenagem", "desisto cansei"], ["500 500", "não", "não", "não"]);
    assert_eq!(draws(&mind, false).0, ["ponto direito 280 280"]);

    // What is there is what the rules look at: the button, at 200 220, whatever it was looked for as.
    let mind = || Writer::new(&["ver", "ponto nao | a engrenagem", "desisto cansei"], ["357 393", "não", "não", "não"]);
    let (done, _, person) = draws(&mind(), false);
    assert_eq!((done.len(), person.questions), (0, vec!["Clicar em “Excluir”?".to_owned()]));
    assert_eq!(draws(&mind(), true).0.len(), 1);
}

/// In none of the pieces: nothing is clicked, and it is told where else to look. The third time it is not even shown them.
#[test]
fn what_is_nowhere_is_not_clicked() {
    let mind = Writer::new(&["ver", "ponto nao | a engrenagem", "ver", "ponto nao | o pincel", "clicar \"Novo\"", "ver", "ponto nao | a régua", "desisto cansei"], ["não"; 4]);
    let (done, trail, _) = draws(&mind, true);
    assert!(done == ["clicar Novo"] && trail.contains("procurei “a engrenagem” na imagem, também de perto -> não achei"), "{trail}");
    assert!(trail.contains("procurei “a régua” na imagem -> não achei"), "{trail}");
    assert_eq!(mind.shown.into_inner().len(), 8);
}

/// The picture of the same screen has nothing new the third time.
#[test]
fn the_same_picture_is_not_asked_for_without_end() {
    let mind = Writer::new(&["ver", "ver", "ver", "desisto cansei"], ["não"; 4]);
    let (done, trail, _) = draws(&mind, true);
    assert!(done.is_empty() && trail.matches("quis ver a imagem de novo -> a tela é a mesma e você já viu a imagem dela: decida").count() == 1, "{trail}");
    // What it already saw counts also when this round has no picture.
    let mind = Writer::new(&["ver", "ler", "ver", "ler", "ver", "desisto cansei"], ["não"; 4]);
    let (_, trail, _) = draws(&mind, true);
    assert!(trail.contains("você já viu a imagem dela") && !trail.contains("não há imagem dela"), "{trail}");
    // On another screen it counts from the beginning.
    let mind = Writer::new(&["ver", "ver", "clicar \"Novo\"", "ver", "ver", "desisto cansei"], ["não"; 4]);
    let (done, trail, _) = draws(&mind, true);
    assert!(done == ["clicar Novo"] && !trail.contains("quis ver a imagem de novo"), "{trail}");
}

/// A stroke is held along the picture, with the same question over what matters.
#[test]
fn a_stroke_goes_where_the_picture_shows_it() {
    let go = |line: &'static str, yes: bool| {
        let mind = Writer::new(&["ver", line, "desisto cansei"], ["não"; 4]);
        let (done, trail, person) = draws(&mind, yes);
        (done, person.questions.len(), trail)
    };
    let (done, asked, trail) = go("tracar 500 500 900 900 | a área", false);
    assert_eq!((done, asked), (vec!["tracar 500 500 900 900".to_owned()], 0), "{trail}");
    assert_eq!((go("tracar 150 210 900 900", false).0.len(), go("tracar 150 210 900 900", false).1), (0, 1));
    assert_eq!(go("tracar 150 210 900 900", true).0, ["tracar 150 210 900 900"]);
    // Without a picture there is nothing to go by.
    let mind = Writer::new(&["tracar 500 500 900 900", "desisto cansei"], ["não"; 4]);
    let (done, trail, _) = draws(&mind, true);
    assert!(done.is_empty() && trail.contains("tracar só vale quando você recebe a imagem. Use ver"), "{trail}");
}

/// Where it is not known what the picture covers, or there is none, no point is clicked, and it is told so.
#[test]
fn a_point_of_nowhere_is_not_clicked() {
    for (picture, why) in [(Some(vec![1, 2, 3]), "não clico por um ponto da imagem"), (None, "ponto só vale quando você recebe a imagem. Use o número")] {
        let mut w = window("Desenho", &[("botão", "Novo")]);
        (w.place, w.spots[0].place) = (Area::default(), Area::default());
        let mut screen = Fake::new(vec![w]);
        screen.picture = picture;
        let point = does("Click the tree.", r#""action": "click", "coordinate": [800, 900]"#);
        let (mind, mut person) = (Eyes::new(vec![point, ends("failure", "Não deu.")]), Someone::default());
        let end = run("clica na árvore do desenho", &mut screen, &mind, &mut person);
        assert!(!end.good && screen.done.is_empty(), "{} {:?}", end.says, screen.done);
        let heard = mind.heard.into_inner();
        assert!(heard[1].0.contains(why) && heard[1].0.contains("NOT carried out"), "{}", heard[1].0);
    }
}
