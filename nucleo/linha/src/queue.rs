//! The line of AIs of ia.json as one [`Mind`]: the one of this computer, the ones that other programs run here and the services of the
//! internet, each asked in its own way. Who takes each question is decided by [`Relief`].
use crate::engine::Engine;
use crate::home;
use crate::keys::Keys;
use crate::service::{Post, To};
use boxbox_agente::agent::Stop;
use boxbox_agente::haste::{self, Fell};
use boxbox_agente::kit::Found;
use boxbox_agente::makers::{self, GEMINI, OWN, QUICK, SMART};
use boxbox_agente::mind::{Fault, Mind, Query};
use boxbox_agente::quota::{word, Fail, Now};
use boxbox_agente::relief::{says, Ask, Choice, Got, Ledger, Place, Relief, Said, Wire};
use boxbox_agente::talk::prefix;
use std::cell::{Cell, RefCell};
use std::time::{Duration, SystemTime, UNIX_EPOCH};

pub const FILE: &str = "ia.json";
const FORM: Duration = Duration::from_secs(25);
const LINES: Duration = Duration::from_secs(60);
/// It reads some pages before it answers.
const SEEK: Duration = Duration::from_secs(30);
/// For an answer longer than a page, like a drawing.
const LONG: Duration = Duration::from_secs(200);

pub struct Queue<'a> {
    choice: Choice,
    engine: Option<&'a Engine>,
    post: Option<Post>,
    keys: &'a dyn Keys,
    tab: &'a dyn Ledger,
    stop: Stop,
    /// Where every service answers, only in the tests.
    home: Option<String>,
    /// Who gave the last answer, when it is something to be told, and what was already told.
    news: RefCell<Option<String>>,
    last: RefCell<Option<Said>>,
    told: RefCell<Option<String>>,
    /// How far the clock of the person is from the one of the world.
    zone: Cell<i64>,
}

fn utc() -> i64 {
    SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| i64::try_from(d.as_secs()).unwrap_or(0))
}

impl<'a> Queue<'a> {
    pub fn new(choice: Choice, engine: Option<&'a Engine>, keys: &'a dyn Keys, tab: &'a dyn Ledger, stop: &Stop) -> Queue<'a> {
        let zone = home::zone();
        Queue { choice, engine, post: Post::here(), keys, tab, stop: stop.clone(), home: None, news: RefCell::default(), told: RefCell::default(), last: RefCell::default(), zone: Cell::new(zone) }
    }

    fn relief(&self) -> Relief<'_> {
        Relief { choice: &self.choice, wire: self, ledger: self.tab }
    }

    /// Who may be used now, for whoever still has to choose.
    pub fn works(&self, place: &Place) -> bool {
        self.able(place)
    }

    /// The first is the one of Box Box in this computer.
    pub fn at_home(&self) -> bool {
        self.choice.seats[0].maker == OWN
    }

    /// Another one goes on when a game opens.
    pub fn takes_over(&self) -> bool {
        self.choice.rules.on("game") && self.choice.seats[1..].iter().any(|p| self.able(p))
    }

    /// Is there anybody that can be asked at all?
    pub fn ready(&self) -> bool {
        self.choice.seats.iter().any(|p| self.able(p))
    }

    /// Who gave the last answer.
    pub fn last(&self) -> Option<Said> {
        self.last.borrow().clone()
    }

    fn go(&self, q: &Ask) -> Result<String, Fault> {
        match self.relief().go(q) {
            Ok((got, said)) => {
                *self.news.borrow_mut() = said.why.as_ref().map(|why| format!("{why}. Quem respondeu: {}.", said.who));
                self.last.replace(Some(said));
                Ok(got.text)
            }
            Err(e) => {
                match e.code {
                    -3 => haste::falls(Fell::Late),
                    -2 => haste::falls(Fell::Empty),
                    _ => {}
                }
                Err(Fault(says(&e, &self.choice.seats[0])))
            }
        }
    }

    fn form<'q>(q: &Query<'q>, picture: Option<&'q [u8]>) -> Ask<'q> {
        Ask { system: q.system, user: q.user, shape: Some(q.shape), picture, most: q.most, web: false }
    }

    fn lines(&self, system: &str, user: &str, picture: Option<&[u8]>) -> Result<Vec<String>, Fault> {
        Ok(self.go(&Ask { system, user, shape: None, picture, most: 1500, web: false })?.lines().map(str::to_owned).collect())
    }

    /// Searches the internet with the key of Google that is already here, by the place that Gemini has in the line, and within what the
    /// person lets it take. An error is why not, and with nothing when it is this key, or the lack of it, that does not let.
    pub fn search(&self, system: &str, question: &str) -> Found {
        let place = self.choice.seats.iter().find(|p| p.maker == GEMINI && self.able(p)).ok_or(None)?;
        let only = self.choice.clone().only(place.clone());
        let q = Ask { system, user: prefix(question, 500), shape: None, picture: None, most: 1500, web: true };
        match (Relief { choice: &only, wire: self, ledger: self.tab }).go(&q) {
            Ok((got, _)) => Ok((got.text, got.pages)),
            Err(e) => Err((!matches!(e.code, -1 | 400 | 401 | 403 | 404)).then(|| says(&e, place))),
        }
    }

    /// The order of Gemini when none of its models was chosen: whoever is busy or gone gives its place to the next.
    fn gemini(&self, to: &To, q: &Ask) -> Result<Got, Fail> {
        let (post, order) = (self.post.as_ref().ok_or(Fail::new(0))?, if q.shape.is_some() || q.web { SMART } else { QUICK });
        let (mut last, mut slip) = (Fail::new(-2), None);
        for (i, model) in order.into_iter().enumerate() {
            match post.ask(&To { model, ..*to }, q, Wire::now(self), self.stop.flag()) {
                Ok(got) => return Ok(Got { model: Some(model.to_owned()), slip, ..got }),
                Err(e) => {
                    slip.get_or_insert_with(|| format!("No lugar de {}: {}", order[0], word(e.why())));
                    let next = matches!(e.code, -2 | -3 | 400 | 404 | 429) || e.code >= 500;
                    last = Fail { which: Some(model.to_owned()), ..e };
                    if !next || self.stop.pressed() {
                        break;
                    }
                    if i + 1 < order.len() {
                        let now = Wire::now(self).here;
                        self.tab.edit(&mut |b| b.fail(GEMINI, Some(model), last.code, &last.told, now));
                    }
                }
            }
        }
        Err(last)
    }
}

impl Wire for Queue<'_> {
    fn ask(&self, place: &Place, q: &Ask, wait: u64) -> Result<Got, Fail> {
        let time = if q.shape.is_some() { FORM } else if q.web { SEEK } else if q.most > 1500 { LONG } else { LINES } * if self.choice.here(&place.maker) { 4 } else { 1 };
        let time = if wait > 0 { time.min(Duration::from_millis(wait)) } else { time };
        // Somebody waits in the conversation: it is their time, and not the one of the service.
        let time = haste::left().map_err(|_| Fail::new(-3))?.map_or(time, |left| time.min(Duration::from_millis(left)));
        let q = &Ask { most: if self.choice.here(&place.maker) { haste::room(q.most) } else { q.most }, ..*q };
        if place.maker == OWN {
            return self.engine.ok_or(Fail::new(0))?.once(q, time, Wire::now(self));
        }
        let maker = makers::get(&place.maker).ok_or(Fail::new(-5))?;
        let home = self.home.clone().or_else(|| self.choice.home(&place.maker)).ok_or(Fail::new(-4))?;
        let key = self.keys.get(maker.id);
        if key.is_none() && !maker.local && maker.id != "other" {
            return Err(Fail::new(-1));
        }
        let to = To { maker, home: &home, key: key.as_ref(), model: place.model.as_deref().unwrap_or(""), time };
        match &place.model {
            Some(_) => self.post.as_ref().ok_or(Fail::new(0))?.ask(&to, q, Wire::now(self), self.stop.flag()),
            None if maker.id == GEMINI => self.gemini(&to, q),
            None => Err(Fail::new(-5)),
        }
    }

    fn able(&self, place: &Place) -> bool {
        let post = self.post.is_some();
        match makers::get(&place.maker) {
            None => false,
            Some(m) if m.id == OWN => self.engine.is_some(),
            Some(m) if m.id == GEMINI => post && self.keys.get(GEMINI).is_some(),
            Some(m) if m.id == "other" => post && place.model.is_some() && self.choice.home("other").is_some(),
            Some(m) => post && place.model.is_some() && (m.local || self.keys.get(m.id).is_some()),
        }
    }

    /// Only of the one of this computer it is known for sure whether it sees.
    fn sees(&self, place: &Place) -> bool {
        if place.maker == OWN { self.engine.is_some_and(Mind::sees) } else { self.post.as_ref().is_some_and(Post::carries) }
    }

    fn playing(&self) -> bool {
        self.engine.is_some_and(|e| e.yields().is_some())
    }

    fn stopped(&self) -> bool {
        self.stop.pressed()
    }

    fn now(&self) -> Now {
        let utc = utc();
        Now { here: utc + self.zone.get(), utc }
    }

    fn rest(&self, ms: u64) {
        std::thread::sleep(Duration::from_millis(ms));
    }
}

impl Mind for Queue<'_> {
    /// By the first of the person, for the whole task: every one of the line knows how to fill a form and how to write.
    fn small(&self) -> bool {
        self.choice.here(&self.choice.seats[0].maker)
    }

    fn fill(&self, q: &Query) -> Result<String, Fault> {
        self.go(&Self::form(q, None))
    }

    fn write(&self, system: &str, user: &str) -> Result<Vec<String>, Fault> {
        self.lines(system, user, None)
    }

    fn sees(&self) -> bool {
        self.relief().sight()
    }

    fn away(&self) -> bool {
        self.relief().away()
    }

    fn fill_seeing(&self, q: &Query, picture: &[u8]) -> Result<String, Fault> {
        self.go(&Self::form(q, Some(picture)))
    }

    fn write_seeing(&self, system: &str, user: &str, picture: &[u8]) -> Result<Vec<String>, Fault> {
        self.lines(system, user, Some(picture))
    }

    fn tell(&self, system: &str, user: &str, picture: Option<&[u8]>, most: usize) -> Result<String, Fault> {
        self.go(&Ask { system, user, shape: None, picture, most, web: false })
    }

    /// Only when a game stops the first one and nobody may go on in its place.
    fn yields(&self) -> Option<String> {
        (self.at_home() && !self.choice.in_game && !self.takes_over()).then(|| self.engine.and_then(Mind::yields)).flatten()
    }

    fn note(&self) -> Option<String> {
        let news = self.news.take();
        if news.is_none() || news == *self.told.borrow() {
            return None;
        }
        self.told.borrow_mut().clone_from(&news);
        news
    }
}

/// Against a server of this computer that was made up, with keys that were made up, and through the real curl.
#[cfg(test)]
mod tests {
    use super::*;
    use crate::keys::Key;
    use boxbox_agente::bill::Bill;
    use std::io::{Read, Write};
    use std::net::{Ipv4Addr, TcpListener};
    use std::sync::{Arc, Mutex};

    const SECRET: &str = "gsk_inventada-77";

    struct Made(Vec<&'static str>);

    impl Keys for Made {
        fn get(&self, maker: &str) -> Option<Key> {
            self.0.contains(&maker).then(|| Key::new(SECRET)).flatten()
        }
        fn put(&self, _: &str, _: Option<&Key>) -> Result<(), String> {
            Ok(())
        }
    }

    #[derive(Default)]
    struct Paper(RefCell<Bill>);

    impl Ledger for Paper {
        fn now(&self) -> Bill {
            self.0.borrow().clone()
        }
        fn edit(&self, change: &mut dyn FnMut(&mut Bill)) {
            change(&mut self.0.borrow_mut());
        }
    }

    type Heard = Arc<Mutex<Vec<String>>>;
    type Says = fn(&str) -> (u16, String);

    /// Answers each question by what is in it, for as long as the test runs.
    fn server(says: Says) -> (String, Heard) {
        let door = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).expect("a door");
        let (port, heard) = (door.local_addr().expect("an address").port(), Heard::default());
        let keep = Arc::clone(&heard);
        std::thread::spawn(move || {
            for mut line in door.incoming().map_while(Result::ok) {
                let (mut got, mut piece) = (Vec::new(), [0; 65536]);
                let all = loop {
                    let n = line.read(&mut piece).unwrap_or(0);
                    got.extend_from_slice(&piece[..n]);
                    let text = String::from_utf8_lossy(&got).into_owned();
                    let size = text.to_ascii_lowercase().split_once("content-length: ").and_then(|(_, r)| r.split("\r\n").next()?.parse::<usize>().ok());
                    let body = got.windows(4).position(|w| w == b"\r\n\r\n").map(|at| got.len() - at - 4);
                    if n == 0 || size.zip(body).is_some_and(|(s, b)| b >= s) {
                        break text;
                    }
                };
                let (code, body) = says(&all);
                keep.lock().expect("the list").push(all);
                let _ = write!(line, "HTTP/1.1 {code} x\r\nContent-Type: application/json\r\nContent-Length: {}\r\nx-ratelimit-limit-requests: 50\r\nConnection: close\r\n\r\n{body}", body.len());
            }
        });
        (format!("http://127.0.0.1:{port}/v1/"), heard)
    }

    fn said(text: &str) -> (u16, String) {
        (200, format!("{{\"choices\":[{{\"message\":{{\"content\":\"{text}\"}}}}],\"usage\":{{\"prompt_tokens\":70,\"completion_tokens\":5}}}}"))
    }

    fn queue<'a>(file: &str, home: &str, keys: &'a Made, tab: &'a Paper) -> Queue<'a> {
        let q = Queue::new(Choice::read(file).expect("a choice"), None, keys, tab, &Stop::default());
        Queue { home: Some(home.to_owned()), ..q }
    }

    const TWO: &str = r#"{"Use":"groq","Models":{"groq":"a"},"Next":[{"Maker":"openrouter","Model":"b"}]}"#;

    /// The real line of the system, and this machine has to have it.
    #[test]
    fn a_limit_passes_to_the_next_and_the_key_is_nowhere() {
        let (home, heard) = server(|all| if all.contains("\"model\":\"a\"") { (429, format!("{{\"error\":{{\"message\":\"{SECRET} passou do limite\"}}}}")) } else { said("clicar 1\\nclicar 2") });
        let (keys, tab) = (Made(vec!["groq", "openrouter"]), Paper::default());
        let q = queue(TWO, &home, &keys, &tab);
        assert!(!q.small() && q.ready() && q.away() && q.yields().is_none());
        assert_eq!(q.write("regras", "ana@exemplo.com"), Ok(vec!["clicar 1".to_owned(), "clicar 2".to_owned()]));
        assert_eq!(q.note().as_deref(), Some("No lugar de a: limite por minuto. Quem respondeu: b, OpenRouter."));
        let all = heard.lock().expect("the list").clone();
        assert!(all.len() == 2 && all[0].starts_with("POST /v1/chat/completions HTTP/1.1") && all[0].contains(&format!("Authorization: Bearer {SECRET}")), "{all:?}");
        assert!(all[1].contains("ana\\u0040exemplo.com") && !all[1].to_ascii_lowercase().contains("expect:"), "{}", all[1]);
        let bill = tab.0.borrow().save();
        assert!(bill.contains("\"In\":70") && bill.contains("\"Most\":50") && bill.contains("\"Left\":-1") && !bill.contains(SECRET), "{bill}");
        // While the first rests nobody knocks on it, and the same news is not told again and again.
        assert!(q.write("regras", "oi").is_ok() && heard.lock().expect("the list").len() == 3);
        assert!(q.note().is_some_and(|n| n.contains("descansa até")) && q.write("regras", "oi").is_ok() && q.note().is_none());
    }

    #[test]
    fn a_refusal_is_told_without_the_words_of_the_service() {
        let (home, _) = server(|_| (401, format!("{{\"error\":{{\"message\":\"chave {SECRET} recusada\"}}}}")));
        let (keys, tab) = (Made(vec!["groq"]), Paper::default());
        let q = queue(r#"{"Use":"groq","Models":{"groq":"a"}}"#, &home, &keys, &tab);
        assert_eq!(q.write("s", "u"), Err(Fault("O serviço Groq não atendeu: a chave foi recusada.".to_owned())));
        let none = Made(Vec::new());
        let q = queue(r#"{"Use":"groq","Models":{"groq":"a"}}"#, &home, &none, &tab);
        assert!(!q.ready() && q.write("s", "u").is_err_and(|e| e.0.contains("Falta a chave de Groq")));
    }

    #[test]
    fn a_form_that_is_not_known_is_told_in_words_and_a_picture_goes_whole() {
        let (home, heard) = server(|all| if all.contains("response_format") { (400, "{}".to_owned()) } else { said("{\\\"numero\\\":1}") });
        let (keys, tab) = (Made(vec!["groq"]), Paper::default());
        let q = queue(r#"{"Use":"groq","Models":{"groq":"a"}}"#, &home, &keys, &tab);
        let picture = vec![7u8; 300_000];
        let query = Query { system: "s", user: "u", shape: "numero:integer", deep: false, most: 50 };
        if Mind::sees(&q) {
            assert_eq!(q.fill_seeing(&query, &picture), Ok("{\"numero\":1}".to_owned()));
            assert!(heard.lock().expect("the list").iter().all(|a| a.contains(&crate::picture::base64(&picture))));
        } else {
            println!("o curl deste sistema não leva imagem");
            assert_eq!(q.fill(&query), Ok("{\"numero\":1}".to_owned()));
        }
        assert_eq!(heard.lock().expect("the list").len(), 2);
    }

    #[test]
    fn gemini_goes_down_its_own_order_and_says_so() {
        let (home, heard) = server(|all| {
            let busy = all.contains("\"model\":\"gemini-3.5-flash-lite\"");
            let good = r#"{"steps":[{"type":"model_output","content":[{"type":"text","text":"Oi."}]}],"usage":{"total_input_tokens":10,"total_output_tokens":2,"total_thought_tokens":3}}"#;
            if busy { (503, "{}".to_owned()) } else { (200, good.to_owned()) }
        });
        let (keys, tab) = (Made(vec!["gemini"]), Paper::default());
        let q = queue("{}", &home, &keys, &tab);
        assert_eq!(q.write("s", "u"), Ok(vec!["Oi.".to_owned()]));
        assert_eq!(q.note().as_deref(), Some("No lugar de gemini-3.5-flash-lite: não respondeu direito. Quem respondeu: gemini-helium, Google Gemini."));
        let all = heard.lock().expect("the list").clone();
        assert!(all[1].starts_with("POST /v1/interactions ") && all[1].contains(&format!("x-goog-api-key: {SECRET}")) && !all[1].contains("Bearer"), "{}", all[1]);
        let bill = tab.0.borrow().clone();
        let now = Wire::now(&q).here;
        assert_eq!((bill.day("gemini", None, now).wrote, bill.day("gemini", Some("gemini-3.5-flash-lite"), now).fails), (5, 1));
    }

    /// With the key that is already here, only by Gemini, and only when it is in the line of the person.
    #[test]
    fn a_search_is_of_gemini_and_tells_its_pages() {
        let (home, heard) = server(|all| {
            let good = r#"{"steps":[{"type":"model_output","content":[{"type":"text","text":"Lua Torta 2 a 1.","annotations":[{"type":"url_citation","url":"https://exemplo.com/a","title":"exemplo.com"}]}]}],"usage":{"total_input_tokens":10,"total_output_tokens":2}}"#;
            if all.contains("proibido") { (403, "{}".to_owned()) } else if all.contains("cheio") { (429, "{}".to_owned()) } else { (200, good.to_owned()) }
        });
        let (keys, tab) = (Made(vec!["groq", "gemini"]), Paper::default());
        let q = queue(r#"{"Use":"groq","Models":{"groq":"a"},"Next":[{"Maker":"gemini"}]}"#, &home, &keys, &tab);
        assert_eq!(q.search("regras", &"placar ".repeat(100)), Ok(("Lua Torta 2 a 1.".to_owned(), vec![("exemplo.com".to_owned(), "https://exemplo.com/a".to_owned())])));
        let all = heard.lock().expect("the list").clone();
        assert!(all.len() == 1 && all[0].contains("\"google_search\"") && all[0].contains("\"model\":\"gemini-helium\"") && all[0].matches("placar").count() < 73, "{all:?}");
        assert_eq!(tab.0.borrow().day("gemini", None, Wire::now(&q).here).read, 10);
        assert_eq!(q.search("s", "proibido"), Err(None));
        assert!(q.search("s", "cheio").is_err_and(|e| e.is_some_and(|e| e.contains("Google Gemini"))));
        let without = Made(vec!["groq"]);
        assert_eq!(queue(r#"{"Use":"gemini"}"#, &home, &without, &tab).search("s", "oi"), Err(None));
        assert_eq!(queue(r#"{"Use":"groq","Models":{"groq":"a"}}"#, &home, &keys, &tab).search("s", "oi"), Err(None));
        // What the person lets it take in a day is also of the search.
        tab.0.borrow_mut().most = 1;
        assert!(q.search("s", "oi").is_err_and(|e| e.is_some_and(|e| e.contains("limite"))));
    }

    #[test]
    fn who_is_slow_or_is_not_there_gives_its_place() {
        let (home, _) = server(|all| {
            if all.contains("\"model\":\"a\"") {
                std::thread::sleep(Duration::from_secs(3));
            }
            said("oi")
        });
        let (keys, tab) = (Made(vec!["groq"]), Paper::default());
        let file = r#"{"Use":"groq","Models":{"groq":"a"},"Next":[{"Maker":"groq","Model":"b"}],"Rules":{"Wait":1}}"#;
        let q = queue(file, &home, &keys, &tab);
        assert!(q.write("s", "u").is_ok() && q.note().is_some_and(|n| n.contains("demorou demais")));
        let q = queue(r#"{"Use":"groq","Models":{"groq":"a"}}"#, "http://127.0.0.1:1/", &keys, &tab);
        assert_eq!(q.write("s", "u"), Err(Fault("Não consegui acessar a internet agora.".to_owned())));
    }
}
