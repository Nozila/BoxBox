//! The panel of the phone, served by the core. It is the same page of the C# (src/painel) and the same invitation, on 127.0.0.1 only:
//! what takes it to the phone is Tailscale, that the person sets up. For now it only shows: whatever would change something in the
//! computer is refused, and what this program does not have yet is said as not had, and never as empty.
pub mod door;
pub mod http;

use crate::picture::base64;
use boxbox_agente::json::{quoted, Json};
use boxbox_agente::sum::sha256;
use boxbox_sistema::machine::{memory, Card, Meter, Reading, Room};
use door::{Door, Refused};
use http::{Ask, Reply};
use std::io;
use std::net::{Ipv4Addr, SocketAddr, TcpListener, TcpStream};
use std::sync::atomic::{AtomicBool, AtomicUsize, Ordering};
use std::sync::{Arc, Condvar, Mutex, MutexGuard, PoisonError};
use std::thread;
use std::time::{Duration, Instant};

pub const PORT: u16 = 8747;
/// How many connections at once, and how long each one may stay silent.
const MOST: usize = 24;
const SILENCE: Duration = Duration::from_secs(10);
/// How long the computer is still read after nobody looks, and how often.
const LOOKED: Duration = Duration::from_secs(12);
const EVERY: Duration = Duration::from_millis(1500);

const NOT_YET: &str = "Esta versão do Box Box ainda não guarda isto.";

/// The parts of the page, as they are in the C#.
const PARTS: [(&str, &str, &str); 7] = [
    ("/app.js", "text/javascript; charset=utf-8", include_str!("../../../src/painel/app.js")),
    ("/rede.js", "text/javascript; charset=utf-8", include_str!("../../../src/painel/rede.js")),
    ("/idioma.js", "text/javascript; charset=utf-8", include_str!("../../../src/painel/idioma.js")),
    ("/fala.js", "text/javascript; charset=utf-8", include_str!("../../../src/painel/fala.js")),
    ("/sessoes.js", "text/javascript; charset=utf-8", include_str!("../../../src/painel/sessoes.js")),
    ("/tela.js", "text/javascript; charset=utf-8", include_str!("../../../src/painel/tela.js")),
    ("/app.css", "text/css; charset=utf-8", include_str!("../../../src/painel/app.css")),
];
const INDEX: &str = include_str!("../../../src/painel/index.html");
const WORKER: &str = include_str!("../../../src/painel/sw.js");
const MANIFEST: &str = include_str!("../../../carteiro/pagina/app.webmanifest");
const ICONS: [(&str, &[u8]); 4] = [
    ("/icon-96.png", include_bytes!("../../../carteiro/pagina/icon-96.png")),
    ("/icon-180.png", include_bytes!("../../../carteiro/pagina/icon-180.png")),
    ("/icon-192.png", include_bytes!("../../../carteiro/pagina/icon-192.png")),
    ("/icon-512.png", include_bytes!("../../../carteiro/pagina/icon-512.png")),
];

fn held<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(PoisonError::into_inner)
}

/// What was last read of the computer. The one who reads only exists while somebody looks.
struct Watch {
    last: Option<(Reading, Option<Room>)>,
    looked: Instant,
    going: bool,
}

struct Inner {
    port: u16,
    /// The address that Tailscale gave, in small letters, when there is one.
    name: Option<String>,
    door: Mutex<Door>,
    watch: Mutex<Watch>,
    fresh: Condvar,
    open: AtomicUsize,
    over: AtomicBool,
}

/// Open while this lives.
pub struct Board {
    inner: Arc<Inner>,
}

/// "meu-pc.rede.ts.net" or the same with ":8443", in small letters. None when it is not an address.
pub fn address(s: &str) -> Option<String> {
    let s = s.trim().trim_start_matches("https://").trim_end_matches('/').to_ascii_lowercase();
    let (host, port) = s.split_once(':').unwrap_or((&s, "443"));
    let good = host.contains('.') && !host.starts_with('.') && host.bytes().all(|b| b.is_ascii_alphanumeric() || matches!(b, b'.' | b'-'));
    (good && port.parse::<u16>().is_ok_and(|p| p > 0)).then_some(s)
}

impl Board {
    /// In this port or in one of the 11 after it.
    pub fn open(port: u16, name: Option<String>, door: Door) -> io::Result<Board> {
        let mut ear = Err(io::ErrorKind::AddrInUse.into());
        for p in port..=port.saturating_add(11) {
            ear = TcpListener::bind((Ipv4Addr::LOCALHOST, p));
            if ear.is_ok() {
                break;
            }
        }
        let ear = ear?;
        let inner = Arc::new(Inner {
            port: ear.local_addr()?.port(),
            name,
            door: Mutex::new(door),
            watch: Mutex::new(Watch { last: None, looked: Instant::now(), going: false }),
            fresh: Condvar::new(),
            open: AtomicUsize::new(0),
            over: AtomicBool::new(false),
        });
        let mine = inner.clone();
        thread::Builder::new().spawn(move || mine.wait(&ear))?;
        Ok(Board { inner })
    }

    pub fn port(&self) -> u16 {
        self.inner.port
    }

    /// A new invitation: the code as it is shown, and the address that already has it.
    pub fn invite(&self) -> io::Result<(String, String)> {
        let code = held(&self.inner.door).invite(Instant::now())?;
        let at = self.inner.name.as_ref().map_or(format!("http://127.0.0.1:{}", self.port()), |n| format!("https://{n}"));
        Ok((format!("{}-{}", &code[..4], &code[4..]), format!("{at}/#c={code}")))
    }

    pub fn remembers(&self) -> bool {
        held(&self.inner.door).remembers()
    }

    /// Disconnects every device.
    pub fn forget(&self) -> io::Result<usize> {
        held(&self.inner.door).forget()
    }
}

impl Drop for Board {
    fn drop(&mut self) {
        self.inner.over.store(true, Ordering::SeqCst);
        // It is waiting for somebody, so somebody comes.
        let _ = TcpStream::connect_timeout(&SocketAddr::from((Ipv4Addr::LOCALHOST, self.inner.port)), Duration::from_secs(1));
    }
}

/// One of the connections that are open.
struct Seat(Arc<Inner>);

impl Drop for Seat {
    fn drop(&mut self) {
        self.0.open.fetch_sub(1, Ordering::SeqCst);
    }
}

impl Inner {
    fn wait(self: Arc<Self>, ear: &TcpListener) {
        for line in ear.incoming() {
            if self.over.load(Ordering::SeqCst) {
                return;
            }
            let Ok(line) = line else {
                // Too many files open, for example: it goes on, without spending the processor.
                thread::sleep(Duration::from_millis(100));
                continue;
            };
            let before = self.open.fetch_add(1, Ordering::SeqCst);
            let seat = Seat(self.clone());
            if before < MOST {
                // Without a thread for it the connection just closes.
                let _ = thread::Builder::new().spawn(move || seat.0.serve(line));
            }
        }
    }

    fn serve(self: &Arc<Self>, mut line: TcpStream) {
        if line.set_read_timeout(Some(SILENCE)).and_then(|()| line.set_write_timeout(Some(SILENCE))).is_err() {
            return;
        }
        let reply = Ask::hear(&mut line).map_or_else(|| Reply::blank(400), |a| self.answer(&a));
        // Whoever left does not need the answer.
        let _ = reply.tell(&mut line);
    }

    fn answer(self: &Arc<Self>, a: &Ask) -> Reply {
        let host = a.head("host").unwrap_or("").to_ascii_lowercase();
        // A page on the internet that points its own name here gets nothing.
        if host != format!("127.0.0.1:{}", self.port) && host != format!("localhost:{}", self.port) && self.name.as_ref() != Some(&host) {
            return Reply::blank(421);
        }
        let post = a.method == "POST";
        if a.method != "GET" && !post {
            return Reply::blank(400);
        }
        if !a.path.starts_with("/api/") {
            return page(&a.path);
        }
        // What the page itself sends, and no other one can.
        let from = a.head("origin").map(str::to_ascii_lowercase);
        if post && (a.head("x-box") != Some("1") || from.is_some_and(|f| !f.ends_with(&format!("://{host}")))) {
            return Reply::json(403, "{}");
        }
        if a.path == "/api/pair" {
            return self.pair(a, post);
        }
        if !held(&self.door).knows(a.head("cookie").unwrap_or("")) {
            return Reply::json(401, "{}");
        }
        match (a.path.as_str(), post) {
            ("/api/state", false) => {
                let (r, memory) = self.look();
                Reply::json(200, state(&r, memory, a.query == "t=0"))
            }
            ("/api/more", false) => Reply::json(200, more()),
            ("/api/sessions", false) => Reply::json(200, "{\"on\":false}"),
            ("/api/cams" | "/api/cam" | "/api/screen" | "/api/walls", false) => Reply::json(403, "{}"),
            // Nothing was ever done by order of a phone, so there is nothing to say about any order.
            ("/api/sure", true) | (_, false) => Reply::json(404, "{}"),
            (_, true) => Reply::json(403, "{}"),
        }
    }

    fn pair(&self, a: &Ask, post: bool) -> Reply {
        let body = Json::read(&a.body).filter(|_| post).unwrap_or(Json::Null);
        let got = held(&self.door).pair(&body.text("code"), &body.text("who"), Instant::now());
        match got {
            Ok(key) => {
                let safe = if a.head("x-forwarded-proto") == Some("https") { "; Secure" } else { "" };
                Reply::json(200, "{}").with(&format!("Set-Cookie: box={key}; Path=/; HttpOnly; SameSite=Strict; Max-Age=34560000{safe}"))
            }
            Err(Refused::Calm) => Reply::json(429, "{}"),
            Err(Refused::Broken) => Reply::json(500, "{}"),
            Err(Refused::Wrong { old }) => {
                thread::sleep(Duration::from_millis(400));
                Reply::json(403, format!("{{\"old\":{old}}}"))
            }
        }
    }

    /// The computer now. The first time it waits for the first reading.
    fn look(self: &Arc<Self>) -> (Option<Reading>, Option<Room>) {
        let mut w = held(&self.watch);
        w.looked = Instant::now();
        if !w.going {
            w.last = None;
            let mine = self.clone();
            w.going = thread::Builder::new().spawn(move || mine.read()).is_ok();
        }
        let (w, _) = self.fresh.wait_timeout_while(w, Duration::from_secs(4), |w| w.going && w.last.is_none()).unwrap_or_else(PoisonError::into_inner);
        w.last.clone().map_or((None, None), |(r, m)| (Some(r), m))
    }

    fn read(&self) {
        let mut meter = Meter::open();
        let mut rest = Duration::from_millis(500);
        loop {
            thread::sleep(rest);
            rest = EVERY;
            let now = (meter.read(), memory().ok());
            let mut w = held(&self.watch);
            w.last = Some(now);
            self.fresh.notify_all();
            if w.looked.elapsed() > LOOKED || self.over.load(Ordering::SeqCst) {
                w.going = false;
                return;
            }
        }
    }
}

fn page(path: &str) -> Reply {
    if let Some((_, kind, text)) = PARTS.iter().find(|(p, ..)| *p == path) {
        return Reply::file(kind, *text);
    }
    if let Some((_, icon)) = ICONS.iter().find(|(p, _)| *p == path) {
        return Reply::file("image/png", *icon);
    }
    match path {
        // By the network of the person, and not by the relay.
        "/" => Reply::file("text/html; charset=utf-8", INDEX.replace("content=\"rede\"", "content=\"direto\"")),
        "/sw.js" => Reply::file("text/javascript; charset=utf-8", WORKER.replace("{V}", &version())),
        "/app.webmanifest" => Reply::file("application/manifest+json; charset=utf-8", MANIFEST),
        _ => Reply::blank(404),
    }
}

/// Another one when any part of the page changes, so that the phone does not stay with the old.
fn version() -> String {
    let all: String = PARTS.iter().map(|(_, _, text)| *text).chain([INDEX]).collect();
    base64(&sha256(all.as_bytes()))[..8].replace('+', "a").replace('/', "b")
}

/// The card that games use: the one with the most memory of its own.
fn main_card(cards: &[Card]) -> Option<&Card> {
    cards.iter().max_by_key(|c| (c.memory.map_or(0, |m| m.total), !c.asleep))
}

/// What the page asks all the time. Below zero is what the page shows as "Sem leitura". `same`: it already has the conversation.
fn state(r: &Option<Reading>, memory: Option<Room>, same: bool) -> String {
    let n = |v: Option<f64>| v.map_or("-1".to_owned(), |v| format!("{v:.1}"));
    let gb = |b: u64| format!("{:.1}", b as f64 / f64::from(1 << 30));
    // Without the total the page does not show the bar.
    let room = |m: Option<Room>| m.map_or(("0".to_owned(), "0".to_owned()), |m| (gb(m.total.saturating_sub(m.free)), gb(m.total)));
    let card = r.as_ref().and_then(|r| main_card(&r.cards));
    let hundred = |v: Option<f64>| n(v.map(|v| v * 100.0));
    let ((ram, ram_all), (video, video_all)) = (room(memory), room(card.and_then(|c| c.memory)));
    let pc = format!(
        "\"game\":null,\"part\":\"\",\"fps\":0,\"low\":0,\"headline\":\"\",\"idle\":\"Tudo calmo por aqui.\",\"played\":null,\"cpuUse\":{},\"cpuTemp\":{},\"cpuWatts\":-1,\"cpuHot\":false,\"gpuUse\":{},\"gpuTemp\":{},\"gpuWatts\":{},\"gpuHot\":false,\"ram\":{ram},\"ramAll\":{ram_all},\"video\":{video},\"videoAll\":{video_all},\"warns\":[],\"tiles\":[],\"pages\":{{}}",
        hundred(r.as_ref().and_then(|r| r.busy)),
        n(r.as_ref().and_then(|r| r.celsius)),
        hundred(card.and_then(|c| c.busy)),
        n(card.and_then(|c| c.celsius)),
        n(card.and_then(|c| c.watts)),
    );
    let talk = if same { "" } else { "\"talk\":[]," };
    let day = format!("{{\"title\":\"\",\"marks\":[],\"events\":[],\"shop\":[],\"todo\":[],\"jobs\":[],\"lost\":{}}}", quoted(NOT_YET));
    let can = "{\"act\":false,\"see\":false,\"live\":false,\"cams\":false,\"files\":false,\"sound\":false}";
    format!("{{\"pc\":{{{pc}}},\"mark\":\"0\",{talk}\"think\":false,\"notes\":[],\"day\":{day},\"can\":{can},\"bell\":false,\"lang\":\"pt\",\"straight\":false}}")
}

/// What is behind the first look. None of it is here yet, and the page says so in each part.
fn more() -> String {
    let lists = ["topics", "known", "goals", "chores", "games", "falls", "says", "notes", "mind"].map(|n| format!("\"{n}\":[]")).join(",");
    let lost = ["diary", "known", "games", "falls"].map(|n| format!("\"{n}\":{}", quoted(NOT_YET))).join(",");
    let days = ["\"\""; 30].join(",");
    let money = "{\"spent\":\"\",\"budget\":null,\"left\":null,\"over\":false,\"part\":0,\"groups\":[],\"last\":[]}";
    format!("{{{lists},\"kinds\":[0,0,0,0],\"days\":[{days}],\"money\":{money},\"lost\":{{{lost}}},\"version\":{}}}", quoted(env!("CARGO_PKG_VERSION")))
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_sistema::machine::Battery;

    #[test]
    fn what_was_not_read_is_never_a_zero() {
        let pc = |r: &Option<Reading>, m| Json::read(&state(r, m, false)).expect("it is JSON").get("pc").expect("the computer").clone();
        let get = |j: &Json, n: &str| j.get(n).and_then(Json::number);
        let none = pc(&None, None);
        assert!(["cpuUse", "cpuTemp", "cpuWatts", "gpuUse", "gpuTemp", "gpuWatts"].iter().all(|n| get(&none, n) == Some(-1.0)));
        let small = Card { name: "Uma".to_owned(), busy: Some(0.9), ..Card::default() };
        let big = Card { name: "Outra".to_owned(), busy: Some(0.0), celsius: Some(51.0), memory: Some(Room { total: 8 << 30, free: 6 << 30 }), ..Card::default() };
        let r = Reading { busy: Some(0.253), mhz: None, celsius: None, fans: Vec::new(), cards: vec![small, big], battery: Battery::Unknown };
        let all = pc(&Some(r), Some(Room { total: 16 << 30, free: 4 << 30 }));
        let want = [("cpuUse", 25.3), ("cpuTemp", -1.0), ("gpuUse", 0.0), ("gpuTemp", 51.0), ("ram", 12.0), ("ramAll", 16.0), ("video", 2.0), ("videoAll", 8.0)];
        for (n, v) in want {
            assert_eq!(get(&all, n), Some(v), "{n}");
        }
    }

    #[test]
    fn what_is_not_here_yet_is_said() {
        let more = Json::read(&more()).expect("it is JSON");
        assert!(more.get("lost").expect("it is there").text("diary") == NOT_YET && more.get("days").expect("it is there").list().len() == 30);
        let first = Json::read(&state(&None, None, false)).expect("it is JSON");
        assert!(first.get("talk").is_some() && first.get("day").expect("it is there").text("lost") == NOT_YET);
        assert!(Json::read(&state(&None, None, true)).expect("it is JSON").get("talk").is_none());
    }

    #[test]
    fn the_page_is_the_one_of_the_phone() {
        assert!(INDEX.contains("content=\"rede\"") && WORKER.contains("{V}") && version().len() == 8);
        assert_eq!(address("https://Meu-PC.lua-torta.ts.net:8443/").as_deref(), Some("meu-pc.lua-torta.ts.net:8443"));
        for odd in ["", "localhost", ".ts.net", "a.b c", "a.b:0", "a.b:x", "a.b/c", "a.b\r\nx"] {
            assert_eq!(address(odd), None, "{odd}");
        }
    }
}
