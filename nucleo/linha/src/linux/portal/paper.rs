//! A portal that is not one, at the other end of a real socket: it says yes, says no, falls in the middle or never answers, and
//! writes down everything that it was told. There is no bus either: it speaks for it.
use super::super::dbus::{open, read, size, write, Place, CALL, ERROR, REPLY, SIGNAL};
use super::*;
use boxbox_sistema::line::Line;
use std::io::{ErrorKind, Read, Write};
use std::os::unix::net::UnixListener;
use std::os::unix::net::UnixStream;
use std::sync::atomic::{AtomicU32, Ordering};
use std::sync::{Arc, Mutex, MutexGuard};

const OWN: &str = ":1.9";

/// What the person does with the window of the system, or what happens to it.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub(crate) enum Says {
    Yes,
    No,
    Ends,
    /// After some time.
    Late(u64),
    Never,
    /// The session is over before there is an answer.
    Closes,
    /// The line itself is over.
    Falls,
    /// Another program says yes in its name, and then the person says no.
    Lied,
}

pub(crate) struct Paper {
    pub says: Says,
    pub did: Vec<String>,
    /// The portals that this desktop does not have.
    pub lacks: Vec<&'static str>,
    pub targets: u64,
    /// The kind and the size of what is shared.
    pub shares: (u64, i64, i64),
    /// The clipboard was not allowed, although the rest was.
    pub no_clip: bool,
    /// The session is over after so many keys and moves.
    pub closes_in: Option<usize>,
    /// The picture that is taken, and where it is written.
    pub picture: (PathBuf, Vec<u8>),
    /// What is copied and not told yet: its forms, and whether it was Box Box itself.
    pub news: Vec<(Vec<&'static str>, bool)>,
    pub text: Vec<u8>,
    pub session: String,
}

impl Default for Paper {
    fn default() -> Paper {
        Paper {
            says: Says::Yes, did: Vec::new(), lacks: Vec::new(), targets: 15, shares: (WINDOW, 600, 440), no_clip: false, closes_in: None,
            picture: (PathBuf::new(), Vec::new()), news: Vec::new(), text: Vec::new(), session: String::new(),
        }
    }
}

pub(crate) type Held = Arc<Mutex<Paper>>;

pub(crate) fn see(paper: &Held) -> MutexGuard<'_, Paper> {
    paper.lock().expect("the portal")
}

fn value(v: &V) -> String {
    match v {
        V::Int(n) => n.to_string(),
        V::Word(n) => n.to_string(),
        V::Real(n) => n.to_string(),
        V::Flag(b) => b.to_string(),
        V::Text(s) => s.clone(),
        other => format!("{other:?}"),
    }
}

/// "NotifyKeyboardKeycode 29 1", "SelectDevices types=1": without the names of the sessions and of the requests.
fn line_of(n: &Note) -> String {
    let mut s = n.member.clone();
    for v in &n.body {
        match v {
            V::Text(t) if t.is_empty() || t.starts_with('/') => {}
            V::List(l) => {
                for option in l {
                    let [V::Text(name), V::Any(_, v)] = option.list() else { panic!("an option: {option:?}") };
                    if !matches!(name.as_str(), "handle_token" | "session_handle_token") {
                        s += &format!(" {name}={}", value(v));
                    }
                }
            }
            v => s += &format!(" {}", value(v)),
        }
    }
    s
}

struct Server {
    line: Line,
    had: Vec<u8>,
    serial: u32,
    paper: Held,
}

impl Server {
    /// false when nobody is on the other side any more.
    fn more(&mut self) -> bool {
        let mut piece = [0; 500];
        loop {
            match self.line.read(&mut piece) {
                Ok(0) => return false,
                Ok(n) => {
                    self.had.extend_from_slice(&piece[..n]);
                    return true;
                }
                Err(e) if matches!(e.kind(), ErrorKind::WouldBlock | ErrorKind::TimedOut | ErrorKind::Interrupted) => {}
                Err(_) => return false,
            }
        }
    }

    fn hello(&mut self) -> bool {
        let mut answers = 0;
        loop {
            while let Some(end) = self.had.windows(2).position(|w| w == b"\r\n") {
                let line: Vec<u8> = self.had.drain(..end + 2).collect();
                if line.starts_with(b"BEGIN") {
                    return answers == 2;
                }
                let says: &[u8] = if line.starts_with(b"\0AUTH EXTERNAL ") { b"OK 0123456789abcdef\r\n" } else { b"AGREE_UNIX_FD\r\n" };
                self.line.write_all(says).expect("the other side");
                answers += 1;
            }
            if !self.more() {
                return false;
            }
        }
    }

    fn say(&mut self, kind: u8, from: &str, mut head: Vec<(u8, V)>, sig: &str, body: &[V]) {
        self.serial += 1;
        head.push((7, V::text(from)));
        let b = write(kind, self.serial, head, sig, body).expect("a message");
        // In two pieces, as a real one may come.
        let (one, two) = b.split_at(b.len() / 2);
        let _ = self.line.write_all(one).and_then(|()| self.line.write_all(two));
    }

    fn signal(&mut self, from: &str, path: &str, interface: &str, member: &str, sig: &str, body: &[V]) {
        self.say(SIGNAL, from, vec![(1, V::text(path)), (2, V::text(interface)), (3, V::text(member))], sig, body);
    }

    fn respond(&mut self, from: &str, path: &str, code: u64, results: Vec<V>) {
        self.signal(from, path, REQUEST, "Response", "ua{sv}", &[V::Word(code), V::List(results)]);
    }

    fn closed(&mut self) {
        let path = see(&self.paper).session.clone();
        self.signal(OWN, &path, SESSION, "Closed", "", &[]);
    }

    fn run(mut self) {
        if !self.hello() {
            return;
        }
        loop {
            while self.had.len() < 16 || self.had.len() < size(&self.had).expect("a message") {
                if !self.more() {
                    return;
                }
            }
            let b: Vec<u8> = self.had.drain(..size(&self.had).expect("a size")).collect();
            let (n, _) = read(&b).expect("a message");
            assert_eq!(n.kind, CALL);
            if !self.answer(&n) {
                return;
            }
        }
    }

    fn answer(&mut self, n: &Note) -> bool {
        let to = |n: &Note| vec![(5, V::Word(n.serial.into()))];
        let text = |i: usize| n.body.get(i).and_then(V::str).unwrap_or_default();
        match n.member.as_str() {
            "Hello" => self.say(REPLY, BUS[0], to(n), "s", &[V::text(":1.42")]),
            "AddMatch" => self.say(REPLY, BUS[0], to(n), "", &[]),
            "Ping" => {
                let news = std::mem::take(&mut see(&self.paper).news);
                let session = see(&self.paper).session.clone();
                for (forms, own) in news {
                    let forms = V::List(forms.into_iter().map(V::text).collect());
                    let more = V::List(vec![V::option("mime_types", "as", forms), V::option("session_is_owner", "b", V::Flag(own))]);
                    self.signal(OWN, PATH, CLIPBOARD, "SelectionOwnerChanged", "oa{sv}", &[V::Text(session.clone()), more]);
                }
                self.say(REPLY, OWN, to(n), "", &[]);
            }
            "Get" => {
                let lacks = see(&self.paper).lacks.contains(&text(0));
                let targets = see(&self.paper).targets;
                if lacks {
                    let head = [to(n), vec![(4, V::text("org.freedesktop.DBus.Error.InvalidArgs"))]].concat();
                    self.say(ERROR, OWN, head, "s", &[V::text("No such interface")]);
                } else {
                    let v = match text(1) { "AvailableTargets" => targets, "version" => 1, _ => 3 };
                    self.say(REPLY, OWN, to(n), "v", &[V::Any("u".to_owned(), Box::new(V::Word(v)))]);
                }
            }
            "Close" => {
                let what = if n.interface == SESSION { "sessão" } else { "pedido" };
                see(&self.paper).did.push(format!("Close {what}"));
                self.say(REPLY, OWN, to(n), "", &[]);
            }
            "SelectionRead" => {
                see(&self.paper).did.push(line_of(n));
                let (out, mut into) = std::io::pipe().expect("a pipe");
                self.serial += 1;
                let head = [to(n), vec![(7, V::text(OWN)), (9, V::Word(1))]].concat();
                let b = write(REPLY, self.serial, head, "h", &[V::Word(0)]).expect("a message");
                assert_eq!(self.line.give(&b, &out).expect("given"), b.len());
                let all = see(&self.paper).text.clone();
                // More than a pipe holds at once: somebody has to be reading.
                std::thread::spawn(move || into.write_all(&all));
            }
            "CreateSession" | "SelectDevices" | "SelectSources" | "Start" | "Screenshot" => return self.asked(n, to(n)),
            _ => {
                see(&self.paper).did.push(line_of(n));
                self.say(REPLY, OWN, to(n), "", &[]);
                let over = see(&self.paper).closes_in.as_mut().is_some_and(|left| {
                    *left = left.saturating_sub(1);
                    *left == 0
                });
                if over && n.member.starts_with("Notify") {
                    self.closed();
                }
            }
        }
        true
    }

    /// What has a `Request` of its own. Only the last ones have a question to the person.
    fn asked(&mut self, n: &Note, to: Vec<(u8, V)>) -> bool {
        see(&self.paper).did.push(line_of(n));
        let options = n.body.last().expect("options");
        let token = |name: &str| options.get(name).and_then(V::str).expect("a name").to_owned();
        let path = format!("{PATH}/request/1_42/{}", token("handle_token"));
        self.say(REPLY, OWN, to, "o", &[V::Text(path.clone())]);
        if n.member == "CreateSession" {
            let session = format!("{PATH}/session/1_42/{}", token("session_handle_token"));
            see(&self.paper).session.clone_from(&session);
            self.respond(OWN, &path, 0, vec![V::option("session_handle", "s", V::Text(session))]);
            return true;
        }
        if n.member.starts_with("Select") {
            self.respond(OWN, &path, 0, vec![]);
            return true;
        }
        let results = self.gives(n.member == "Screenshot");
        let says = see(&self.paper).says;
        match says {
            Says::Yes => self.respond(OWN, &path, 0, results),
            Says::No => self.respond(OWN, &path, 1, vec![]),
            Says::Ends => self.respond(OWN, &path, 2, vec![]),
            Says::Late(ms) => {
                std::thread::sleep(Duration::from_millis(ms));
                self.respond(OWN, &path, 0, results);
            }
            Says::Never => {}
            Says::Closes => self.closed(),
            Says::Falls => return false,
            Says::Lied => {
                self.respond(":1.66", &path, 0, results);
                self.respond(OWN, &path, 1, vec![]);
            }
        }
        true
    }

    fn gives(&self, picture: bool) -> Vec<V> {
        let paper = see(&self.paper);
        if picture {
            if !matches!(paper.says, Says::Yes | Says::Late(_)) {
                return Vec::new();
            }
            std::fs::write(&paper.picture.0, &paper.picture.1).expect("the picture");
            return vec![V::option("uri", "s", V::Text(format!("file://{}", paper.picture.0.display())))];
        }
        let last = |name: &str| paper.did.iter().rfind(|d| d.starts_with(name)).cloned().unwrap_or_default();
        let device = if last("SelectDevices").ends_with("=1") { KEYBOARD } else { POINTER };
        let (kind, w, h) = paper.shares;
        let more = vec![V::option("source_type", "u", V::Word(kind)), V::option("size", "(ii)", V::Group(vec![V::Int(w), V::Int(h)]))];
        let streams = if device == POINTER { vec![V::Group(vec![V::Word(58), V::List(more)])] } else { vec![] };
        vec![
            V::option("devices", "u", V::Word(device)),
            V::option("clipboard_enabled", "b", V::Flag(!paper.no_clip && paper.did.iter().any(|d| d == "RequestClipboard"))),
            V::option("streams", "a(ua{sv})", V::List(streams)),
        ]
    }
}

/// A name that nobody else has, in the folder that every system has and whose path is short: a socket takes about 100 letters.
pub(crate) fn place(kind: &str) -> PathBuf {
    static NEXT: AtomicU32 = AtomicU32::new(0);
    format!("/tmp/boxbox-{kind}-{}-{}", std::process::id(), NEXT.fetch_add(1, Ordering::Relaxed)).into()
}

/// The line to a portal like this one.
pub(crate) fn portal(paper: Paper, stop: &Stop) -> (Portal, Held) {
    let (at, paper) = (place("portal"), Arc::new(Mutex::new(paper)));
    let door = UnixListener::bind(&at).expect("a door");
    let own = Arc::clone(&paper);
    std::thread::spawn(move || {
        let line: UnixStream = door.accept().expect("somebody").0;
        Server { line: Line::new(line).expect("a line"), had: Vec::new(), serial: 0, paper: own }.run();
    });
    let bus = Bus::begin(open(&Place::File(at.clone())).expect("the door opens")).expect("a bus");
    let _ = std::fs::remove_file(&at);
    let mut portal = Portal::begin(bus, stop).expect("a portal");
    portal.patience = Duration::from_millis(1500);
    (portal, paper)
}

fn with(says: Says) -> (Portal, Held) {
    portal(Paper { says, ..Paper::default() }, &Stop::default())
}

#[test]
fn what_was_allowed_lasts_and_is_asked_only_once() {
    let (mut p, paper) = with(Says::Late(300));
    assert_eq!((p.keys(), p.keys()), (Ok(true), Ok(false)));
    assert_eq!((p.place(29, true), p.symbol(0x73, true), p.symbol(0x73, false), p.place(29, false)), (Ok(()), Ok(()), Ok(()), Ok(())));
    // Only the keyboard, and nothing that would make the permission go on after us.
    assert_eq!(see(&paper).did, [
        "CreateSession", "SelectDevices types=1", "RequestClipboard", "Start",
        "NotifyKeyboardKeycode 29 1", "NotifyKeyboardKeysym 115 1", "NotifyKeyboardKeysym 115 0", "NotifyKeyboardKeycode 29 0",
    ]);
    see(&paper).did.clear();
    // The mouse is another permission, over one window.
    assert_eq!((p.walk((1, 2)).is_err(), p.mouse("a", "Lista"), p.mouse("a", "Lista"), p.room()), (true, Ok(true), Ok(false), Some((600, 440))));
    assert_eq!((p.walk((10, 20)), p.button(true), p.button(false)), (Ok(()), Ok(()), Ok(())));
    assert_eq!(see(&paper).did, [
        "CreateSession", "SelectDevices types=2", "SelectSources types=2 multiple=false", "Start",
        "NotifyPointerMotionAbsolute 58 10 20", "NotifyPointerButton 272 1", "NotifyPointerButton 272 0",
    ]);
    see(&paper).did.clear();
    // Another window is asked for again, and the first one is given back.
    assert_eq!((p.mouse("b", "Aviso"), see(&paper).did.first().cloned().as_deref()), (Ok(true), Some("Close sessão")));
}

#[test]
fn what_was_refused_is_not_asked_again() {
    for (says, word) in [(Says::No, "recusada"), (Says::Ends, "encerrou"), (Says::Closes, "encerrou"), (Says::Lied, "recusada"), (Says::Never, "ninguém")] {
        let (mut p, paper) = with(says);
        for _ in 0..2 {
            assert!(matches!(p.keys(), Err(why) if why.contains(word)), "{says:?}");
        }
        assert!(p.place(29, true).is_err() && p.clips().is_none() && p.clip().is_none());
        let did = see(&paper).did.clone();
        assert_eq!(did.iter().filter(|d| *d == "Start").count(), 1, "{did:?}");
        assert!(did.iter().any(|d| d == "Close sessão") && !did.iter().any(|d| d.starts_with("Notify")), "{did:?}");
        // The question does not stay on the screen when nobody waits for it any more.
        assert_eq!(did.iter().any(|d| d == "Close pedido"), says == Says::Never);
    }
}

#[test]
fn who_asks_to_stop_does_not_wait_for_the_question() {
    let stop = Stop::default();
    let (mut p, paper) = portal(Paper { says: Says::Never, ..Paper::default() }, &stop);
    p.patience = Duration::from_secs(60);
    let (from, button) = (Instant::now(), stop.clone());
    let hand = std::thread::spawn(move || {
        std::thread::sleep(Duration::from_millis(300));
        button.press();
    });
    assert!(matches!(p.keys(), Err(why) if why.contains("parei")) && from.elapsed() < Duration::from_secs(20));
    hand.join().expect("the button");
    assert_eq!(see(&paper).did[4..], ["Close pedido", "Close sessão"]);
}

#[test]
fn what_falls_in_the_middle_is_said() {
    let (mut p, _paper) = with(Says::Falls);
    assert!(p.keys().is_err() && p.keys().is_err() && p.mouse("a", "").is_err() && p.shot("a").is_err());
    // The person ends it while a key is down: nothing else is pressed, and it is not asked again.
    let (mut p, paper) = portal(Paper { closes_in: Some(2), ..Paper::default() }, &Stop::default());
    // The clipboard is the first of the two.
    assert_eq!(p.keys(), Ok(true));
    let first = p.place(29, true);
    let second = p.place(42, true);
    assert!(first.is_err() || second.is_err());
    assert!(matches!(p.place(29, false), Err(why) if why.contains("acabou")) && matches!(p.keys(), Err(why) if why.contains("acabou")));
    assert_eq!(see(&paper).did.iter().filter(|d| *d == "Start").count(), 1);
}

#[test]
fn what_this_desktop_lacks_is_not_asked_for() {
    let go = |paper: Paper| portal(paper, &Stop::default());
    let (mut p, paper) = go(Paper { lacks: vec![REMOTE, SHOT], ..Paper::default() });
    assert!(matches!(p.keys(), Err(why) if why.contains("RemoteDesktop")) && matches!(p.shot("a"), Err(why) if why.contains("não tem o portal de imagens")));
    assert!(p.mouse("a", "").is_err() && see(&paper).did.is_empty());
    let (mut p, paper) = go(Paper { lacks: vec![CAST, CLIPBOARD], targets: 7, ..Paper::default() });
    assert!(matches!(p.mouse("a", ""), Err(why) if why.contains("ScreenCast")) && see(&paper).did.is_empty());
    assert_eq!((p.keys(), p.clips()), (Ok(true), None));
    assert!(!see(&paper).did.iter().any(|d| d == "RequestClipboard"));
    // The whole screen instead of a window is given back at once.
    let (mut p, paper) = go(Paper { shares: (1, 1920, 1080), ..Paper::default() });
    assert!(matches!(p.mouse("a", ""), Err(why) if why.contains("tela inteira")) && p.walk((1, 1)).is_err());
    assert_eq!(see(&paper).did.last().map(String::as_str), Some("Close sessão"));
}

#[test]
fn reads_what_was_copied_and_not_what_was_there() {
    let text = "pão de queijo\n".repeat(30_000);
    let (mut p, paper) = portal(Paper { text: text.clone().into_bytes(), ..Paper::default() }, &Stop::default());
    assert_eq!((p.clips(), p.keys(), p.clips(), p.clip()), (None, Ok(true), Some(0), None));
    let copy = |forms: &[&'static str], own| see(&paper).news.push((forms.to_vec(), own));
    copy(&["text/html", "text/plain", "text/plain;charset=utf-8"], false);
    assert_eq!(p.clips(), Some(1));
    assert!(p.clip().as_deref() == Some(&text));
    assert_eq!(see(&paper).did.last().map(String::as_str), Some("SelectionRead text/plain;charset=utf-8"));
    let read = see(&paper).did.len();
    copy(&["image/png"], false);
    assert_eq!((p.clips(), p.clip()), (Some(2), None));
    copy(&["text/plain", "x-kde-passwordManagerHint"], false);
    assert_eq!((p.clips(), p.clip()), (Some(3), None));
    copy(&["text/plain"], true);
    assert_eq!((p.clips(), see(&paper).did.len()), (Some(3), read));
    // The person let the keys and not the clipboard.
    let (mut p, _paper) = portal(Paper { no_clip: true, ..Paper::default() }, &Stop::default());
    assert_eq!((p.keys(), p.clips(), p.clip()), (Ok(true), None, None));
}
