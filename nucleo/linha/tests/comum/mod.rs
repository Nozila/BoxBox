//! What the tests of the real screens share: a whole request, from the words of the person to the proof on the screen, with an AI
//! that was invented behind a real door of this computer.
use boxbox_agente::agent::{Agent, Clock, End, Person, Stop};
use boxbox_agente::hands::Screen;
use boxbox_agente::json::{quoted, Json};
use boxbox_linha::engine::Engine;
use boxbox_linha::home;
use boxbox_linha::screen::Reader;
use std::io::{Read, Write};
use std::net::{Ipv4Addr, TcpListener};
use std::sync::{Arc, Mutex};

/// What the AI does: the verb, the target and the text of each step. The picture comes before them, and at the end it says `says`,
/// pointing at the line of the screen that ends with `proof`.
#[derive(Clone, Copy)]
pub struct Script {
    pub steps: &'static [(&'static str, &'static str, &'static str)],
    pub says: &'static str,
    pub proof: &'static str,
}

/// How it ended, the lines of what was done, and what the person was asked.
pub struct Whole {
    pub end: End,
    pub trail: String,
    pub asked: Vec<String>,
}

/// Says yes to everything, and keeps what it was asked.
#[derive(Default)]
struct Agrees(Vec<String>);

impl Person for Agrees {
    fn shows(&mut self, what: &str) {
        println!("{what}...");
    }
    fn allows(&mut self, question: &str) -> bool {
        println!("{question} Sim.");
        self.0.push(question.to_owned());
        true
    }
    fn answers(&mut self, _: &str) -> Option<String> {
        None
    }
}

/// The real window, the real line to the AI of this computer, and the picture that it asked for, that has to be one. With a title, that
/// window is brought to the front first.
pub fn whole(title: Option<&str>, request: &str, script: Script) -> Whole {
    let (port, pictures) = invented(script);
    let stop = Stop::default();
    let engine = Engine::new(port, "", "").expect("an engine").seeing(true).until(&stop);
    let mut screen = Reader::new(request, &stop).acting();
    if let Some(title) = title {
        println!("em frente antes: {:?}", screen.look().map(|l| (l.sight.app, l.sight.title, l.sight.place)));
        assert_eq!(screen.front(title), Ok(()));
        println!("em frente depois: {:?}", screen.look().map(|l| (l.sight.app, l.sight.title, l.sight.place)));
    }
    let (mut person, mut clock) = (Agrees::default(), Clock::default());
    let mut agent = Agent::new(request, home::now(), &mut screen, Some(&engine), &mut person, &mut clock);
    agent.stop = stop;
    let end = agent.run();
    let trail = agent.trail().join("\n");
    println!("{trail}\n{}", end.says);
    let pictures = pictures.lock().expect("the pictures");
    assert!(pictures.len() == 1 && pictures[0].starts_with("data:image/png;base64,iVBORw0KGgo"), "{} pictures\n{trail}\n{}", pictures.len(), end.says);
    Whole { end, trail, asked: person.0 }
}

/// Goes by what it is told that was already done. Gives back the pictures that it got.
fn invented(script: Script) -> (u16, Arc<Mutex<Vec<String>>>) {
    let door = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).expect("a door");
    let (port, got) = (door.local_addr().expect("an address").port(), Arc::new(Mutex::new(Vec::new())));
    let pictures = Arc::clone(&got);
    std::thread::spawn(move || {
        for line in door.incoming() {
            let mut line = line.expect("a question");
            let (mut raw, mut piece) = (Vec::new(), [0; 64 * 1024]);
            let body = loop {
                let n = line.read(&mut piece).expect("the question");
                assert!(n > 0, "half a question");
                raw.extend_from_slice(&piece[..n]);
                let Some(end) = raw.windows(4).position(|w| w == b"\r\n\r\n") else { continue };
                let head = String::from_utf8_lossy(&raw[..end]).to_lowercase();
                let size: usize = head.lines().find_map(|l| l.strip_prefix("content-length: ")).and_then(|n| n.parse().ok()).expect("a size");
                if raw.len() >= end + 4 + size {
                    break String::from_utf8(raw[end + 4..].to_vec()).expect("text");
                }
            };
            let body = Json::read(&body).expect("JSON");
            let says = body.get("messages").and_then(|m| m.list().last()).and_then(|m| m.get("content")).cloned().expect("a message");
            let user = says.str().map_or_else(|| says.list().first().map(|p| p.text("text")).unwrap_or_default(), str::to_owned);
            if let Some(url) = says.list().get(1).and_then(|p| p.get("image_url")).map(|u| u.text("url")) {
                pictures.lock().expect("the pictures").push(url);
            }
            let fields = body.get("response_format").and_then(|f| f.get("json_schema")).and_then(|s| s.get("schema")).and_then(|s| s.get("properties"));
            let has = |name: &str| fields.is_some_and(|f| f.get(name).is_some());
            let answer = if has("acao") {
                let none = pictures.lock().expect("the pictures").is_empty();
                next(&user, none, script)
            } else if has("cumprido") {
                let line = user.lines().map(str::trim).find(|l| l.ends_with(script.proof));
                let (proof, state) = line.map_or(("nenhuma", "ainda falta"), |l| (l, script.says));
                format!("{{\"prova\":{},\"pediu\":\"\",\"mostra\":\"\",\"estado\":{},\"passo\":true,\"falta\":\"\",\"cumprido\":{}}}", quoted(proof), quoted(state), line.is_some())
            } else {
                "{\"numero\":0,\"achou\":false,\"resposta\":\"\",\"texto\":\"\"}".to_owned()
            };
            println!("a IA inventada respondeu: {answer}");
            let body = format!("{{\"choices\":[{{\"message\":{{\"content\":{}}}}}]}}", quoted(&answer));
            let _ = write!(line, "HTTP/1.1 200 OK\r\nContent-Length: {}\r\n\r\n{body}", body.len());
        }
    });
    (port, got)
}

fn next(user: &str, blind: bool, script: Script) -> String {
    let left = script.steps.iter().find(|(verb, target, _)| !user.contains(&format!("{verb} \"{target}\"")));
    let (verb, target, text) = if blind { ("ver", "", "") } else { left.copied().unwrap_or(("pronto", "", script.says)) };
    format!("{{\"tela\":\"\",\"agora\":\"\",\"falta\":\"\",\"ideia\":\"\",\"acao\":{},\"alvo\":{},\"numero\":0,\"espera\":\"\",\"texto\":{}}}", quoted(verb), quoted(target), quoted(text))
}
