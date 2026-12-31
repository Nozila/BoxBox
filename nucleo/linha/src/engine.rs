//! The AI that runs in this computer, asked the way every engine understands: `/v1/chat/completions` on 127.0.0.1. The address
//! is fixed on purpose: nothing of the screen can leave the computer through here.
use crate::picture::base64;
use crate::playing::Games;
use boxbox_agente::agent::Stop;
use boxbox_agente::json::{quoted, Json};
use boxbox_agente::makers;
use boxbox_agente::mind::{schema, Fault, Mind, Query};
use boxbox_agente::native::{self, Message, TRAINED};
use boxbox_agente::quota::{judge, Fail, Now};
use boxbox_agente::relief::{Ask, Got};
use std::io::{ErrorKind, Read, Write};
use std::net::{Ipv4Addr, SocketAddr, TcpStream};
use std::time::{Duration, Instant};

/// How long one answer may take, and how big it may be.
const LONGEST: Duration = Duration::from_secs(240);
const BIGGEST: usize = 4 << 20;

/// How long between one look and another at whether it was asked to stop.
const BEAT: Duration = Duration::from_millis(200);

const AWAY: &str = "A IA deste computador não respondeu. Veja se ela está aberta.";
/// The same words as `AiError.Say`, without where to change it: here it is a variable.
const PLAYING: &str = "A IA deste computador espera o jogo fechar, para não tirar desempenho dele.";
const ODD: &str = "A IA deste computador respondeu de um jeito que eu não entendi.";

pub struct Engine {
    port: u16,
    key: String,
    model: String,
    /// The person said that this model understands pictures.
    sees: bool,
    stop: Stop,
    /// It leaves the graphics chip to a game that is open.
    games: Option<Games>,
}

fn fault(why: &str) -> Fault {
    Fault(why.to_owned())
}

impl Engine {
    /// None when the key could break the question in two.
    pub fn new(port: u16, key: &str, model: &str) -> Option<Engine> {
        let good = port != 0 && key.bytes().all(|b| b.is_ascii_graphic());
        good.then(|| Engine { port, key: key.to_owned(), model: model.to_owned(), sees: false, stop: Stop::default(), games: None })
    }

    pub fn model(&self) -> &str {
        &self.model
    }

    pub fn stop(&self) -> Stop {
        self.stop.clone()
    }

    /// Does not go on waiting for an answer after this is pressed.
    pub fn until(self, stop: &Stop) -> Engine {
        Engine { stop: stop.clone(), ..self }
    }

    /// Does not work while one of these is open, and what was being asked is cut when one opens.
    pub fn leaving(self, games: Games) -> Engine {
        Engine { games: Some(games), ..self }
    }

    fn waits(&self) -> bool {
        self.games.as_ref().is_some_and(Games::open)
    }

    /// The model understands pictures, or not. Without this it is never sent any.
    pub fn seeing(self, sees: bool) -> Engine {
        Engine { sees, ..self }
    }

    fn ask(&self, system: &str, user: (&str, Option<&[u8]>), shape: Option<&str>, most: usize) -> Result<String, Fault> {
        let shape = shape.map(schema);
        let form = shape.as_ref().map(|s| format!(",\"response_format\":{{\"type\":\"json_schema\",\"json_schema\":{{\"name\":\"resposta\",\"schema\":{s}}}}}"));
        let (code, got) = self.post(&self.body(system, user, form.as_deref().unwrap_or(""), most))?;
        // Not all of them know how to follow a form: then it is told in words.
        let (code, got) = match shape {
            Some(s) if matches!(code, 400 | 422) => {
                let system = format!("{system}\nResponda só com um objeto JSON que siga este esquema, sem mais nada: {s}");
                self.post(&self.body(&system, user, "", most))?
            }
            _ => (code, got),
        };
        taken(code)?;
        let said = Json::read(&got).ok_or_else(|| fault(ODD))?;
        let first = said.get("choices").and_then(|c| c.list().first());
        let text = first.and_then(|c| c.get("message")).and_then(|m| m.get("content")).and_then(Json::str);
        let text = text.map(|t| t.rsplit("</think>").next().unwrap_or(t).trim()).filter(|t| !t.is_empty());
        text.map(str::to_owned).ok_or_else(|| fault(ODD))
    }

    /// With a picture, what the person says is made of two parts.
    fn body(&self, system: &str, (user, picture): (&str, Option<&[u8]>), form: &str, most: usize) -> String {
        let user = match picture.filter(|_| self.sees) {
            Some(p) => format!("[{{\"type\":\"text\",\"text\":{}}},{{\"type\":\"image_url\",\"image_url\":{{\"url\":\"data:image/png;base64,{}\"}}}}]", quoted(user), base64(p)),
            None => quoted(user),
        };
        format!(
            "{{\"model\":{},\"messages\":[{{\"role\":\"system\",\"content\":{}}},{{\"role\":\"user\",\"content\":{}}}],\"temperature\":0.2,\"max_tokens\":{most}{form}}}",
            quoted(&self.model),
            quoted(system),
            user
        )
    }

    /// The number of the answer and what came with it.
    fn post(&self, body: &str) -> Result<(u16, String), Fault> {
        self.told(body, LONGEST).map_err(|e| fault(match e.code {
            -7 => PLAYING,
            -2 => ODD,
            _ => AWAY,
        }))
    }

    /// The same, with why there is none.
    fn told(&self, body: &str, time: Duration) -> Result<(u16, String), Fail> {
        if self.waits() {
            return Err(Fail::new(-7));
        }
        let why = |e: std::io::Error| match e.kind() {
            _ if self.stop.pressed() => -9,
            _ if self.waits() => -7,
            ErrorKind::TimedOut => -3,
            _ => 0,
        };
        let raw = self.send(body, time).map_err(|e| Fail::new(why(e)))?;
        answer(&raw).ok_or(Fail::new(-2))
    }

    /// One question, as one of the line of AIs.
    pub fn once(&self, q: &Ask, time: Duration, now: Now) -> Result<Got, Fail> {
        let (start, own) = (Instant::now(), makers::get(makers::OWN).ok_or(Fail::new(-5))?);
        let shape = q.shape.map(schema);
        let form = shape.as_ref().map(|s| format!(",\"response_format\":{{\"type\":\"json_schema\",\"json_schema\":{{\"name\":\"resposta\",\"schema\":{s}}}}}"));
        let (mut code, mut got) = self.told(&self.body(q.system, (q.user, q.picture), form.as_deref().unwrap_or(""), q.most), time)?;
        // Not all of them know how to follow a form: then it is told in words.
        if let (Some(s), 400 | 422) = (&shape, code) {
            let system = format!("{}\nResponda só com um objeto JSON que siga este esquema, sem mais nada: {s}", q.system);
            (code, got) = self.told(&self.body(&system, (q.user, q.picture), "", q.most), time.saturating_sub(start.elapsed()))?;
        }
        if code != 200 {
            return Err(judge(own.id, i32::from(code), &got, &[], now));
        }
        let (text, usage) = makers::answer(own, &got, now)?;
        Ok(Got { text, usage, model: Some(self.model.clone()).filter(|m| !m.is_empty()), ms: u64::try_from(start.elapsed().as_millis()).unwrap_or(0), ..Got::default() })
    }

    fn send(&self, body: &str, time: Duration) -> std::io::Result<Vec<u8>> {
        let until = Instant::now() + time;
        let mut line = TcpStream::connect_timeout(&SocketAddr::from((Ipv4Addr::LOCALHOST, self.port)), Duration::from_secs(5))?;
        line.set_write_timeout(Some(Duration::from_secs(20)))?;
        let key = if self.key.is_empty() { String::new() } else { format!("Authorization: Bearer {}\r\n", self.key) };
        let head = format!(
            "POST /v1/chat/completions HTTP/1.1\r\nHost: 127.0.0.1:{}\r\n{key}Content-Type: application/json\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
            self.port,
            body.len()
        );
        line.write_all(head.as_bytes())?;
        line.write_all(body.as_bytes())?;
        let (mut got, mut piece) = (Vec::new(), [0; 16 * 1024]);
        loop {
            let left = until.saturating_duration_since(Instant::now());
            if left.is_zero() {
                return Err(ErrorKind::TimedOut.into());
            }
            if self.stop.pressed() || self.waits() {
                return Err(ErrorKind::ConnectionAborted.into());
            }
            line.set_read_timeout(Some(left.min(BEAT)))?;
            match line.read(&mut piece) {
                Ok(0) => return Ok(got),
                Ok(n) => got.extend_from_slice(&piece[..n]),
                // Only the piece of time is over.
                Err(e) if matches!(e.kind(), ErrorKind::Interrupted | ErrorKind::WouldBlock | ErrorKind::TimedOut) => {}
                Err(e) => return Err(e),
            }
            if got.len() > BIGGEST {
                return Err(ErrorKind::InvalidData.into());
            }
            // Some keep the line open after the end.
            if whole(&got) {
                return Ok(got);
            }
        }
    }
}

/// The number of the answer says that there is one.
fn taken(code: u16) -> Result<(), Fault> {
    match code {
        200 => Ok(()),
        401 | 403 => Err(fault("A IA deste computador recusou a chave.")),
        _ => Err(Fault(format!("A IA deste computador respondeu com o erro {code}."))),
    }
}

fn split(raw: &[u8]) -> Option<(String, &[u8])> {
    let end = raw.windows(4).position(|w| w == b"\r\n\r\n")?;
    Some((String::from_utf8_lossy(&raw[..end]).to_ascii_lowercase(), &raw[end + 4..]))
}

/// What the head says of a name, like "content-length".
fn told<'h>(head: &'h str, name: &str) -> Option<&'h str> {
    head.lines().skip(1).filter_map(|l| l.split_once(':')).find(|(n, _)| n.trim() == name).map(|(_, v)| v.trim())
}

fn whole(raw: &[u8]) -> bool {
    let Some((head, body)) = split(raw) else { return false };
    match told(&head, "content-length").and_then(|n| n.parse::<usize>().ok()) {
        Some(n) => body.len() >= n,
        None => told(&head, "transfer-encoding") == Some("chunked") && body.ends_with(b"0\r\n\r\n") && joined(body).is_some(),
    }
}

/// The pieces of an answer that came in pieces. None when one is missing.
fn joined(mut body: &[u8]) -> Option<Vec<u8>> {
    let mut all = Vec::new();
    loop {
        let end = body.windows(2).position(|w| w == b"\r\n")?;
        let size = std::str::from_utf8(&body[..end]).ok()?;
        let size = usize::from_str_radix(size.split(';').next()?.trim(), 16).ok()?;
        body = &body[end + 2..];
        if size == 0 {
            return Some(all);
        }
        all.extend_from_slice(body.get(..size)?);
        body = body.get(size..)?.strip_prefix(b"\r\n")?;
    }
}

fn answer(raw: &[u8]) -> Option<(u16, String)> {
    let (head, body) = split(raw)?;
    let code = head.strip_prefix("http/1.")?.split(' ').nth(1)?.parse().ok()?;
    let body = if told(&head, "transfer-encoding") == Some("chunked") { joined(body)? } else { body.to_vec() };
    Some((code, String::from_utf8(body).ok()?))
}

impl Mind for Engine {
    /// What fits in a computer at home.
    fn small(&self) -> bool {
        true
    }

    fn fill(&self, q: &Query) -> Result<String, Fault> {
        self.ask(q.system, (q.user, None), Some(q.shape), q.most)
    }

    fn sees(&self) -> bool {
        self.sees
    }

    fn yields(&self) -> Option<String> {
        self.waits().then(|| PLAYING.to_owned())
    }

    fn native(&self) -> bool {
        TRAINED.contains(&self.model.trim())
    }

    fn talk(&self, said: &[Message]) -> Result<String, Fault> {
        let (code, got) = self.post(&native::body(&self.model, said, &|p| format!("data:image/png;base64,{}", base64(p))))?;
        taken(code)?;
        native::answer(&got).ok_or_else(|| fault(ODD))
    }

    fn fill_seeing(&self, q: &Query, picture: &[u8]) -> Result<String, Fault> {
        self.ask(q.system, (q.user, Some(picture)), Some(q.shape), q.most)
    }

    fn write(&self, system: &str, user: &str) -> Result<Vec<String>, Fault> {
        Ok(self.ask(system, (user, None), None, 600)?.lines().map(str::to_owned).collect())
    }

    fn tell(&self, system: &str, user: &str, picture: Option<&[u8]>, most: usize) -> Result<String, Fault> {
        self.ask(system, (user, picture), None, most)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::net::TcpListener;
    use std::thread::{spawn, JoinHandle};

    /// An engine that gives these answers, in order, and tells what it was asked.
    fn engine(answers: Vec<String>) -> (u16, JoinHandle<Vec<String>>) {
        let door = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).expect("a door");
        let port = door.local_addr().expect("an address").port();
        let work = spawn(move || {
            let mut asked = Vec::new();
            for a in answers {
                let (mut line, _) = door.accept().expect("a question");
                let (mut got, mut piece) = (Vec::new(), [0; 4096]);
                while !whole(&got) {
                    let n = line.read(&mut piece).expect("the question");
                    assert!(n > 0, "half a question");
                    got.extend_from_slice(&piece[..n]);
                }
                line.write_all(a.as_bytes()).expect("the answer");
                asked.push(String::from_utf8(got).expect("text"));
            }
            asked
        });
        (port, work)
    }

    fn says(text: &str) -> String {
        let body = format!("{{\"choices\":[{{\"message\":{{\"content\":{}}}}}]}}", quoted(text));
        format!("HTTP/1.1 200 OK\r\nContent-Length: {}\r\n\r\n{body}", body.len())
    }

    #[test]
    fn asks_and_reads_the_answer() {
        let (port, work) = engine(vec![says("<think>hm</think>\n1. Abrir a agenda\n2. Olhar o dia")]);
        let e = Engine::new(port, "segredo", "modelo").expect("an engine");
        assert_eq!(e.write("sistema", "o que \"você\" faria?"), Ok(vec!["1. Abrir a agenda".to_owned(), "2. Olhar o dia".to_owned()]));
        let asked = work.join().expect("the engine");
        assert!(asked[0].contains("Authorization: Bearer segredo\r\n"));
        let body = Json::read(asked[0].split_once("\r\n\r\n").expect("a body").1).expect("JSON");
        let user = body.get("messages").and_then(|m| m.list().last()).map(|m| m.text("content"));
        assert_eq!(user.as_deref(), Some("o que \"você\" faria?"));
    }

    /// One that does not know the form is told about it in words.
    #[test]
    fn a_form_that_is_refused_is_asked_in_words() {
        let no = "HTTP/1.1 400 Bad Request\r\nContent-Length: 2\r\n\r\n{}".to_owned();
        let (port, work) = engine(vec![no, says("{\"numero\":2}")]);
        let e = Engine::new(port, "", "").expect("an engine");
        let q = Query { system: "sistema", user: "tela", shape: "numero:integer", deep: false, most: 50 };
        assert_eq!(e.fill(&q), Ok("{\"numero\":2}".to_owned()));
        let asked = work.join().expect("the engine");
        assert!(asked[0].contains("response_format") && !asked[1].contains("response_format"));
        assert!(asked[1].contains("siga este esquema") && !asked[1].contains("Authorization"));
    }

    /// The picture goes beside the text, and only to a model that sees.
    #[test]
    fn a_picture_only_goes_to_a_model_that_sees() {
        let q = Query { system: "sistema", user: "a \"tela\"", shape: "numero:integer", deep: false, most: 50 };
        for sees in [true, false] {
            let (port, work) = engine(vec![says("{\"numero\":2}")]);
            let e = Engine::new(port, "", "").expect("an engine").seeing(sees);
            assert_eq!((e.sees(), e.fill_seeing(&q, b"foo")), (sees, Ok("{\"numero\":2}".to_owned())));
            let asked = work.join().expect("the engine");
            let body = Json::read(asked[0].split_once("\r\n\r\n").expect("a body").1).expect("JSON");
            let user = body.get("messages").and_then(|m| m.list().last()).and_then(|m| m.get("content")).cloned().expect("a message");
            if sees {
                let parts = user.list();
                assert_eq!((parts[0].text("text").as_str(), parts[1].text("type").as_str()), ("a \"tela\"", "image_url"));
                assert_eq!(parts[1].get("image_url").map(|u| u.text("url")).as_deref(), Some("data:image/png;base64,Zm9v"));
            } else {
                assert!(user.str() == Some("a \"tela\"") && !asked[0].contains("base64"));
            }
        }
    }

    /// One that was trained to look gets the conversation of its training, and what it thought comes back in front.
    #[test]
    fn one_that_works_by_looking_is_spoken_to_its_way() {
        let new = |port, model| Engine::new(port, "", model).expect("an engine");
        assert!(new(1, " mage-4b").native() && !new(1, "outro").native() && !new(1, "").native());
        let got = r#"{"choices":[{"message":{"content":"Action: Look.","reasoning_content":"hm"}}]}"#;
        let no = "HTTP/1.1 500 Oops\r\nContent-Length: 2\r\n\r\n{}".to_owned();
        let (port, work) = engine(vec![format!("HTTP/1.1 200 OK\r\nContent-Length: {}\r\n\r\n{got}", got.len()), no]);
        let said = [Message { role: "user", parts: vec![native::Part::Picture(b"foo"), native::Part::Text("oi".to_owned())] }];
        let e = new(port, "mage-4b");
        assert_eq!(e.talk(&said), Ok("<think>hm</think>\nAction: Look.".to_owned()));
        assert_eq!(e.talk(&said), Err(fault("A IA deste computador respondeu com o erro 500.")));
        let asked = work.join().expect("the engine");
        let body = Json::read(asked[0].split_once("\r\n\r\n").expect("a body").1).expect("JSON");
        let user = body.get("messages").and_then(|m| m.list().last()).and_then(|m| m.get("content")).cloned().expect("a message");
        assert_eq!(user.list()[0].get("image_url").map(|u| u.text("url")).as_deref(), Some("data:image/png;base64,Zm9v"));
    }

    #[test]
    fn answers_in_pieces_are_joined() {
        let raw = b"HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n4\r\nabcd\r\n2;x=1\r\nef\r\n0\r\n\r\n";
        assert_eq!(answer(raw), Some((200, "abcdef".to_owned())));
        assert!(whole(raw) && !whole(&raw[..raw.len() - 8]));
        for bad in [&b""[..], b"oi", b"HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\nzz\r\nabc", b"HTTP/1.1 x\r\n\r\n"] {
            assert_eq!(answer(bad), None);
        }
    }

    /// A game that is open is not disturbed, and one that opens cuts what was being asked.
    #[test]
    fn a_game_comes_first() {
        let e = Engine::new(1, "", "").expect("an engine").leaving(Games::new(|| Some(String::new())));
        assert_eq!((e.write("a", "b"), e.yields().as_deref()), (Err(fault(PLAYING)), Some(PLAYING)));
        let door = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).expect("a door");
        let (from, mut looks) = (Instant::now(), 0);
        let opens = Games::new(move || {
            looks += 1;
            (looks > 1).then(String::new)
        });
        let e = Engine::new(door.local_addr().expect("an address").port(), "", "").expect("an engine").leaving(opens);
        assert_eq!(e.yields(), None);
        assert_eq!(e.write("a", "b"), Err(fault(PLAYING)));
        assert!(from.elapsed() < Duration::from_secs(20) && e.yields().is_some());
    }

    #[test]
    fn an_engine_that_is_not_there_is_said() {
        let door = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).expect("a door");
        let port = door.local_addr().expect("an address").port();
        drop(door);
        let e = Engine::new(port, "", "").expect("an engine");
        assert_eq!(e.write("a", "b"), Err(fault(AWAY)));
        // Nobody waits for the answer after asking to stop.
        let door = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).expect("a door");
        let (stop, from) = (Stop::default(), Instant::now());
        stop.press();
        let e = Engine::new(door.local_addr().expect("an address").port(), "", "").expect("an engine").until(&stop);
        assert!(e.write("a", "b").is_err() && from.elapsed() < Duration::from_secs(5));
        assert!(Engine::new(1, "a\r\nX: b", "").is_none() && Engine::new(0, "", "").is_none());
    }
}
