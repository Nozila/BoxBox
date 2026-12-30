//! A research from the request to the answer, with an invented browser, invented pages and an invented AI.
use boxbox_agente::agent::{Agent, End, Pace, Person};
use boxbox_agente::clock::Moment;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_agente::inquiry::Net;
use boxbox_agente::mind::{Fault, Mind, Query};
use boxbox_guarda::guard::{Sight, Spot};
use std::cell::RefCell;
use std::sync::atomic::AtomicBool;

/// Every search shows the same three sites.
#[derive(Default)]
struct Browser {
    turn: u64,
    open: Vec<String>,
}

impl Screen for Browser {
    fn look(&mut self) -> Result<Look, Lost> {
        let link = |name: &str, url: &str| Spot { kind: "link".to_owned(), name: name.to_owned(), url: url.to_owned(), ..Spot::default() };
        let spots = if self.open.is_empty() {
            Vec::new()
        } else {
            vec![link("Horta da Ana", "https://horta.exemplo.com/"), link("Feira do Leo", "https://feira.exemplo.net/a"), link("Sementes Lua", "https://lua.exemplo.org/b")]
        };
        let sight = Sight { app: "chrome.exe".to_owned(), title: "Notícias".to_owned(), spots, ..Sight::default() };
        Ok(Look { turn: self.turn, sight })
    }
    fn click(&mut self, _: Place, _: Click) -> Result<(), Lost> {
        panic!("nothing is clicked")
    }
    fn write(&mut self, _: Place, _: &str) -> Result<(), Lost> {
        panic!("nothing is written")
    }
    fn hold(&mut self, _: u64, _: &str) -> Result<(), Lost> {
        panic!("no key is pressed")
    }
    fn release(&mut self) {}
    fn open(&mut self, what: &str) -> Result<(), Lost> {
        self.turn += 1;
        self.open.push(what.to_owned());
        Ok(())
    }
}

/// The first site cannot be read.
struct Pages;

impl Net for Pages {
    fn pages(&self, urls: &[String], _: &AtomicBool) -> Vec<Option<String>> {
        let page = |url: &String| {
            let says = match url.as_str() {
                "https://feira.exemplo.net/a" => "A alface cresce em 45 dias depois de plantada.",
                "https://lua.exemplo.org/b" => "Temos sementes de alface e de couve para retirar.",
                _ => return None,
            };
            Some(format!("<title>{url}</title><p>{says}</p><p>{}</p>", "Uma frase que não ajuda ninguém. ".repeat(9)))
        };
        urls.iter().map(page).collect()
    }
}

struct Reader {
    says: Vec<&'static str>,
    asked: RefCell<Vec<String>>,
}

impl Mind for Reader {
    fn small(&self) -> bool {
        true
    }
    fn fill(&self, q: &Query) -> Result<String, Fault> {
        let n = self.asked.borrow().len();
        self.asked.borrow_mut().push(q.user.to_owned());
        Ok(self.says[n.min(self.says.len() - 1)].to_owned())
    }
    fn write(&self, _: &str, _: &str) -> Result<Vec<String>, Fault> {
        panic!("a research only fills forms")
    }
}

struct Someone;

impl Person for Someone {
    fn allows(&mut self, question: &str) -> bool {
        panic!("nobody has to be asked: {question}");
    }
    fn answers(&mut self, _: &str) -> Option<String> {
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

fn run(request: &str, says: &[&'static str]) -> (End, Vec<String>, Vec<String>) {
    let (mut screen, mut person, mut pace) = (Browser::default(), Someone, Still::default());
    let mind = Reader { says: says.to_vec(), asked: RefCell::default() };
    let mut agent = Agent::new(request, Moment::new(2026, 12, 29, 9, 30).expect("a day"), &mut screen, Some(&mind), &mut person, &mut pace);
    agent.net = Some(&Pages);
    let end = agent.run();
    (end, screen.open, mind.asked.into_inner())
}

const DAYS: &str = "em quantos dias cresce a alface? vê na internet";

#[test]
fn a_question_has_one_answer_and_where_it_came_from() {
    let (end, open, asked) = run(DAYS, &[r#"{"buscas":["tempo para colher alface"]}"#, r#"{"achou":true,"resposta":"Em 45 dias, segundo a página 2.","fontes":["1"]}"#]);
    assert!(end.good, "{end:?}");
    assert!(open.len() == 2 && open.iter().all(|u| u.starts_with("https://www.google.com/search?q=")), "{open:?}");
    // The page of the number, and not the one that the AI said.
    assert_eq!(end.says, "Em 45 dias, segundo a feira.exemplo.net.\n\nDe onde saiu:\n• feira.exemplo.net\n  https://feira.exemplo.net/a", "{}", asked[1]);
    assert!(asked[1].contains("29/12/2026") && !asked[1].contains("horta.exemplo.com:"), "{}", asked[1]);
}

#[test]
fn a_number_that_is_in_no_page_is_not_an_answer() {
    let (end, _, asked) = run(DAYS, &[r#"{"buscas":[]}"#, r#"{"achou":true,"resposta":"Em 90 dias.","fontes":["1"]}"#]);
    assert!(!end.good && end.says.contains("nenhum responde") && !end.says.contains("90"), "{end:?}");
    assert_eq!(asked.len(), 4);
}

#[test]
fn a_list_has_only_who_serves() {
    let form = r#"{"serve":true,"nome":"Sementes Lua","grupo":"sementes","resumo":"Dá sementes. Veja https://outra.exemplo/","cuidado":"nenhum"}"#;
    let (end, open, _) = run("procura na internet empresas que dão sementes e me manda uma lista", &[r#"{"buscas":["sementes de graça"]}"#, r#"{"serve":false}"#, form]);
    assert!(end.good && open.len() == 1, "{end:?}");
    assert!(end.says.starts_with("Li 2 sites. Um serve para o que você pediu:\n\nSementes\n• Sementes Lua: Dá sementes.\n  https://lua.exemplo.org/b\n\n"), "{}", end.says);
}

#[test]
fn one_thing_is_read_from_the_first_page_that_has_it() {
    let (end, _, asked) = run("procura na internet uma alface e me diz quantos dias ela leva", &[r#"{"serve":true,"nome":"Alface","resposta":"45 dias"}"#]);
    assert_eq!((end.good, asked.len()), (true, 1), "{end:?}");
    assert_eq!(end.says, "Alface\n45 dias\n\nfeira.exemplo.net\nhttps://feira.exemplo.net/a");
}
