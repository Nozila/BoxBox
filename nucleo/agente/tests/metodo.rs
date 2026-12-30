//! What the program settles by itself between one answer of the AI and the next: the same stories as src/TestsMethod.cs, with an AI
//! that only says what it was told to say.
use boxbox_agente::agent::{Agent, Pace, Person};
use boxbox_agente::clock::Moment;
use boxbox_agente::detour::{hint, Detour};
use boxbox_agente::fake::Fake;
use boxbox_agente::mind::{Fault, Mind, Query};
use boxbox_agente::steps::Line;
use boxbox_guarda::guard::{Sight, Spot};
use std::cell::RefCell;

/// "botão:Fechar", "campo:Nome", with what is marked or written after it: "caixa:Aviso [desmarcada]".
fn window(app: &str, title: &str, spots: &[&str]) -> Sight {
    let one = |s: &&str| {
        let (kind, name) = s.split_once(':').expect("a kind");
        let (name, mark) = name.strip_suffix(']').and_then(|n| n.split_once(" [")).map_or((name, None), |(n, m)| (n, Some(m.to_owned())));
        Spot { kind: kind.to_owned(), name: name.to_owned(), mark, ..Spot::default() }
    };
    Sight { app: app.to_owned(), title: title.to_owned(), spots: spots.iter().map(one).collect(), ..Sight::default() }
}

struct Writer {
    says: Vec<&'static str>,
    asked: RefCell<Vec<String>>,
}

impl Mind for Writer {
    fn small(&self) -> bool {
        false
    }
    fn fill(&self, _: &Query) -> Result<String, Fault> {
        Err(Fault("só escreve".to_owned()))
    }
    fn write(&self, _: &str, user: &str) -> Result<Vec<String>, Fault> {
        let n = self.asked.borrow().len();
        self.asked.borrow_mut().push(user.to_owned());
        Ok(self.says[n.min(self.says.len() - 1)].lines().map(str::to_owned).collect())
    }
}

/// One of the internet that understands pictures, or that says so and refuses them.
struct Far {
    refuses: bool,
    asked: RefCell<Vec<bool>>,
}

impl Mind for Far {
    fn small(&self) -> bool {
        false
    }
    fn fill(&self, _: &Query) -> Result<String, Fault> {
        Err(Fault("só escreve".to_owned()))
    }
    fn write(&self, _: &str, _: &str) -> Result<Vec<String>, Fault> {
        self.asked.borrow_mut().push(false);
        let says = if self.asked.borrow().len() < 4 { "ver" } else { "desisto Parei." };
        Ok(vec![says.to_owned()])
    }
    fn sees(&self) -> bool {
        true
    }
    fn away(&self) -> bool {
        true
    }
    fn write_seeing(&self, system: &str, user: &str, _: &[u8]) -> Result<Vec<String>, Fault> {
        if self.refuses {
            self.asked.borrow_mut().push(true);
            return Err(Fault("não aceita imagem".to_owned()));
        }
        let says = self.write(system, user);
        *self.asked.borrow_mut().last_mut().expect("it was asked") = true;
        says
    }
}

/// Always gives the same answer, and counts the questions.
struct Says(bool, Vec<String>);

impl Person for Says {
    fn allows(&mut self, question: &str) -> bool {
        self.1.push(question.to_owned());
        self.0
    }
    fn answers(&mut self, _: &str) -> Option<String> {
        None
    }
}

#[test]
fn a_picture_leaves_only_with_a_yes_and_who_refuses_it_goes_on_without() {
    let run = |yes: bool, refuses: bool| {
        let mut screen = Fake::new(vec![window("app.exe", "Horta", &["botão:Regar", "texto:a", "texto:b"])]);
        screen.picture = Some(vec![1]);
        let (mind, mut person, mut pace) = (Far { refuses, asked: RefCell::default() }, Says(yes, Vec::new()), Still::default());
        let day = Moment::new(2026, 12, 29, 9, 30).expect("a day");
        Agent::new("arruma a horta", day, &mut screen, Some(&mind), &mut person, &mut pace).run();
        (mind.asked.into_inner(), person.1.iter().filter(|q| q.contains("mandar uma imagem")).count())
    };
    let (seen, asked) = run(true, false);
    assert!(seen.iter().filter(|s| **s).count() > 1 && asked == 1, "{seen:?} {asked}");
    let (seen, asked) = run(false, false);
    assert!(!seen.contains(&true) && seen.len() > 2 && asked == 1, "{seen:?} {asked}");
    let (seen, _) = run(true, true);
    assert!(seen.iter().filter(|s| **s).count() == 1 && seen.len() > 2, "{seen:?}");
}

struct Nobody;

impl Person for Nobody {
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

/// What was really done, and what the AI received at each turn. The last answer is always giving up.
fn turns(mut screen: Fake, request: &str, says: &[&'static str]) -> (Vec<String>, Vec<String>) {
    let mind = Writer { says: says.iter().copied().chain(["desisto Parei."]).collect(), asked: RefCell::default() };
    let (day, mut person, mut pace) = (Moment::new(2026, 12, 29, 9, 30).expect("a day"), Nobody, Still::default());
    Agent::new(request, day, &mut screen, Some(&mind), &mut person, &mut pace).run();
    (screen.done, mind.asked.into_inner())
}

#[test]
fn an_enter_does_not_answer_what_nobody_read() {
    let was = window("app.exe", "Notas", &["botão:Fechar", "texto:a", "texto:b", "texto:c"]);
    let asks = window("app.exe", "Notas", &["botão:Fechar", "texto:Apagar tudo?", "botão:Sim", "botão:Não"]);
    let (done, heard) = turns(Fake::new(vec![was, asks]).on(0, "clicar Fechar", 1), "arruma essas notas pra mim", &["clicar 1 \"Fechar\"\ntecla enter"]);
    assert_eq!(done, ["clicar Fechar"]);
    assert!(heard[1].contains("leia antes de responder"), "{}", heard[1]);
}

#[test]
fn what_was_hoped_for_did_not_come() {
    let was = window("app.exe", "Cozinha", &["botão:Abrir", "texto:a", "texto:b", "texto:c"]);
    let cold = window("app.exe", "Cozinha", &["botão:Abrir", "botão:Assar", "texto:Forno frio", "texto:b", "texto:c"]);
    let says = "espero Receita de torta\nclicar 1 \"Abrir\"\nespero Pronto em 40 minutos\nclicar \"Assar\"";
    let (done, _) = turns(Fake::new(vec![was, cold]).on(0, "clicar Abrir", 1), "resolve o jantar nessa cozinha", &[says]);
    assert_eq!(done, ["clicar Abrir"]);
}

#[test]
fn a_search_is_confirmed_once_and_a_form_is_not() {
    let text = "escrever 1 \"Pesquisar na vitrine\" | meia azul";
    let find = |spots: &[&str], says: &'static str| turns(Fake::new(vec![window("chrome.exe", "Meias", spots)]), "resolve a meia azul nessa vitrine", &[says]).0;
    let page = ["campo:Pesquisar na vitrine", "texto:a", "texto:b", "texto:c"];
    let both = ["escrever Pesquisar na vitrine", "tecla enter"];
    assert_eq!(find(&page, text), both);
    assert_eq!(find(&page, "escrever 1 \"Pesquisar na vitrine\" | meia azul\ntecla enter"), both);
    // One field of many, to be filled and sent.
    let form = ["campo:Pesquisa de satisfação", "campo:Nome", "botão:Enviar", "texto:a"];
    assert_eq!(find(&form, "escrever 1 \"Pesquisa de satisfação\" | meia azul"), ["escrever Pesquisa de satisfação"]);
    // The only field, but it is an answer that is sent and not a search.
    let one = ["campo:Pesquisa de satisfação", "botão:Enviar", "texto:a", "texto:b"];
    assert_eq!(find(&one, "escrever 1 \"Pesquisa de satisfação\" | meia azul"), ["escrever Pesquisa de satisfação"]);
    // A program that already looks for it while one types.
    let list = window("app.exe", "Meias", &["campo:Pesquisar na vitrine", "item:Meia azul", "texto:b", "texto:c"]);
    let screen = Fake::new(vec![window("app.exe", "Meias", &page), list]).on(0, "escrever Pesquisar na vitrine", 1);
    let done = turns(screen, "resolve a meia azul nessa vitrine", &[text]).0;
    // Before giving up it looks at what the item offers; what must not come is the enter.
    assert!(done[0] == both[0] && !done.contains(&both[1].to_owned()), "{done:?}");
}

#[test]
fn a_click_that_came_to_nothing_is_told() {
    let of = |clock: &str| window("app.exe", "Ajustes", &["caixa:Aviso sonoro [desmarcada]", "campo:Apelido", clock]);
    let screen = Fake::new(vec![of("texto:10:01"), of("texto:10:02")]).on(0, "clicar Aviso sonoro", 1);
    let (_, heard) = turns(screen, "cuida dos avisos nesses ajustes", &["clicar 1 \"Aviso sonoro\""]);
    assert!(heard[1].contains("o clique não valeu"), "{}", heard[1]);
}

#[test]
fn the_part_that_nobody_touched_is_told() {
    let screen = Fake::new(vec![window("app.exe", "Editor", &["campo:Título", "botão:Fechar", "texto:a", "texto:b"])]);
    let (_, heard) = turns(screen, "coloca Horta no título e apaga o rascunho", &["escrever 1 \"Título\" | Horta", "pronto Feito."]);
    assert!(heard[2].contains("apaga o rascunho”"), "{}", heard[2]);
}

#[test]
fn what_falls_in_the_bar_is_judged_as_an_address() {
    let both = ["campo:Barra de endereço e de pesquisa", "campo:Recado", "texto:b", "texto:c"];
    let did = |spots: &[&str], says: &'static str| {
        let (done, _) = turns(Fake::new(vec![window("chrome.exe", "Horta", spots)]), "usa a barra de endereço para resolver isso", &[says]);
        done.join(";")
    };
    assert_eq!(did(&both, "tecla ctrl+l\nescrever - | nubank.com.br\ntecla enter"), "tecla ctrl+l");
    // The last field that was used is not where it goes, and without a bar on the screen nothing is written.
    let used = did(&both, "escrever 2 \"Recado\" | oi\ntecla ctrl+l\nescrever - | bolo de milho");
    assert!(used.contains("tecla ctrl+l;escrever Barra de endereço e de pesquisa"), "{used}");
    let hidden = did(&both[1..], "escrever 1 \"Recado\" | oi\ntecla ctrl+l\nescrever - | nubank.com.br");
    assert_eq!(hidden, "escrever Recado;tecla ctrl+l");
}

#[test]
fn a_part_that_was_already_so_is_not_pushed() {
    let screen = Fake::new(vec![window("app.exe", "Editor", &["campo:Título", "botão:Fechar", "texto:a", "texto:b"])]);
    let says = ["escrever 1 \"Título\" | Horta", "pronto Mudei o título, e o modo noturno já estava ligado."];
    let (_, heard) = turns(screen, "coloca Horta no título e liga o modo noturno", &says);
    assert!(!heard.iter().any(|h| h.contains("fala desta parte do pedido")), "{heard:?}");
}

#[test]
fn it_waits_for_the_page_and_not_for_ever() {
    // This one never finishes coming: it is thought about as it is, after a while.
    let screen = Fake::new(vec![window("app.exe", "Horta", &["texto:Carregando", "texto:a", "texto:b", "texto:c"])]);
    assert!(!turns(screen, "resolve isso na horta pra mim", &[]).1.is_empty());
}

#[test]
fn after_two_tries_the_way_is_another_one() {
    let step = |s: &str| Line::parse(s).expect("a step");
    let past = |_: &str| false;
    let w = window("app.exe", "Editor", &["botão:Cor", "campo:Pesquisar", "botão:Mais", "menu:Exibir"]);
    let mut d = Detour::default();
    let block = |d: &Detour, s: &str, w: &Sight| d.block(&step(s), w, "muda a grade", &past);
    d.saw(&step("ponto 500 500 | engrenagem"), &w, true);
    assert_eq!(block(&d, "ponto 505 498 | engrenagem", &w), None);
    d.saw(&step("ponto 512 505 | roda"), &w, true);
    let two = block(&d, "ponto 505 498 | catraca", &w).expect("another way");
    assert!(["Pesquisar", "Mais", "Exibir"].iter().all(|x| two.contains(x)), "{two}");
    assert_eq!((block(&d, "ponto 900 100 | catraca", &w), block(&d, "clicar \"Exibir\"", &w)), (None, None));
    d.saw(&step("rolar baixo 3"), &w, false);
    assert_eq!(block(&d, "ponto 505 498 | catraca", &w), None);
    d.saw(&step("clicar 1 \"Cor\""), &w, true);
    d.saw(&step("duplo \"Cor\""), &w, true);
    assert!(block(&d, "clicar 1", &w).is_some() && block(&d, "direito \"Cor\"", &w).is_none());
    assert_eq!(block(&d, "clicar 1", &window("app.exe", "Outra", &["botão:Cor"])), None);
    let says = |n: usize, w: &Sight| hint(n, w, "muda a grade", &past);
    assert!(says(2, &w).is_some_and(|h| h.contains("Exibir")) && says(1, &w).is_none() && says(2, &window("app.exe", "Vazio", &[])).is_none());
}

fn barred(meant: u8, stuck: bool) -> Sight {
    Sight { shut: Some("Protegida: só com você.".to_owned()), meant, stuck, others: vec!["Lista da feira".to_owned()], ..Sight::default() }
}

/// How it ended, what was done and what the AI received. Paint, Discord and Krita are installed.
fn fenced(mut screen: Fake, request: &str, says: &[&'static str]) -> (boxbox_agente::agent::End, Vec<String>, Vec<String>) {
    let mind = Writer { says: says.to_vec(), asked: RefCell::default() };
    let (day, mut person, mut pace) = (Moment::new(2026, 12, 29, 9, 30).expect("a day"), Nobody, Still::default());
    let mut agent = Agent::new(request, day, &mut screen, Some(&mind), &mut person, &mut pace);
    agent.apps = ["Paint", "Discord", "Krita"].map(str::to_owned).to_vec();
    let end = agent.run();
    (end, screen.done, mind.asked.into_inner())
}

/// `Fenced_` of src/TestsAim.cs.
#[test]
fn what_is_in_front_and_not_to_be_touched_does_not_end_the_task() {
    let paint = || window("mspaint.exe", "Sem título - Paint", &["botão:Pincel", "botão:Cores", "texto:a", "texto:b"]);
    let to = |front: Sight| Fake::new(vec![front, paint()]).on(0, "abrir paint", 1).on(0, "abrir Paint", 1);
    let (end, done, heard) = fenced(to(barred(0, false)), "Deixa pronto o programa de pintura do Windows, que eu vou rabiscar uma ideia", &["pronto O Paint está aberto."]);
    assert!(end.good && end.says == "Aberto." && done.len() == 1 && heard.is_empty(), "{end:?} {done:?} {heard:?}");
    // About the very window, or about what it shows and no other place: nothing is touched and nobody is asked.
    for (request, meant) in [("escreve bom dia no chatgpt", 2), ("qual é o saldo?", 1)] {
        let (end, done, heard) = fenced(to(barred(meant, false)), request, &["abrir paint"]);
        assert!(!end.good && end.says == "Protegida: só com você." && done.is_empty() && heard.is_empty(), "{request}: {end:?} {done:?}");
    }
    let (end, done, _) = fenced(to(barred(0, true)), "prepara o aplicativo de desenho pra mim", &["ler"]);
    assert!(!end.good && done.is_empty(), "{end:?} {done:?}");
}

#[test]
fn the_ai_knows_that_the_window_is_not_touched_and_no_key_goes_to_it() {
    let cake = window("chrome.exe", "Receita de bolo", &["texto:Farinha", "texto:Ovos", "link:Voltar", "link:Mais"]);
    let screen = Fake::new(vec![barred(0, false), cake]).on(0, "abrir https://exemplo.com/bolo", 1);
    let (_, done, heard) = fenced(screen, "acha pra mim uma receita daquele bolo de fubá e deixa na tela", &["tecla enter", "abrir https://exemplo.com/bolo", "desisto Parei."]);
    assert_eq!(done.first().map(String::as_str), Some("abrir https://exemplo.com/bolo"), "{done:?}");
    assert!(heard[0].contains("Janela protegida na frente") && heard[0].contains("Lista da feira") && heard[1].contains("nela nada é clicado nem digitado"), "{heard:?}");
}

#[test]
fn when_one_shows_up_in_the_middle_it_goes_back_to_the_window_of_the_task() {
    let list = window("tarefas.exe", "Tarefas da casa", &["botão:Nova tarefa", "botão:Filtro", "texto:a", "texto:b"]);
    let added = window("tarefas.exe", "Tarefas da casa", &["botão:Nova tarefa", "texto:Regar a horta", "texto:a", "texto:b"]);
    let says = ["clicar \"Nova tarefa\"", "desisto Parei."];
    let screen = || Fake::new(vec![list.clone(), barred(0, false), added.clone()]).on(0, "clicar Nova tarefa", 1);
    let (_, done, _) = fenced(screen().on(1, "janela Tarefas da casa", 2), "põe regar a horta nas tarefas da casa", &says);
    assert_eq!(done[..2], ["clicar Nova tarefa", "janela Tarefas da casa"]);
    let (end, done, _) = fenced(screen(), "põe regar a horta nas tarefas da casa", &says);
    assert!(!end.good && done == ["clicar Nova tarefa"], "{end:?} {done:?}");
}
