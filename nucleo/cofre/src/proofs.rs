//! A secret is planted and everything that comes out is looked at: files, messages, errors, what an AI reads, what an extension reads.
use crate::chest::{Chest, Part, Slot};
use crate::consent::{Act, Finger, Yes};
use crate::cover::Area;
use crate::door::Door;
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use crate::fill::{Field, Hands, What};
use crate::keeper::{Board, Keeper, Paper, Who, SIGHT};
use crate::locks::{Pretend, Way, QUICK};
use crate::place::{App, Place, Site};
use crate::scrub::shapes;
use crate::send::Ask;
use crate::serve::{neighbour, read, tag, write, Service};
use crate::totp::Totp;
use crate::wire::{server, Piece, Road};
use std::io::{Read, Write};
use std::path::{Path, PathBuf};
use std::sync::{Arc, Mutex};

const PASS: &str = "SENHA-plantada-7Kq";
const KEY: &str = "sk-CHAVE-plantada-9Zx";
const OTP: &str = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
const NOTE: &str = "NOTA-plantada-3Wt";

struct Room(PathBuf);
impl Room {
    fn new(name: &str) -> Room {
        let at = std::env::temp_dir().join(format!("boxbox-cofre-prova-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&at);
        std::fs::create_dir_all(&at).expect("a folder");
        Room(at)
    }
}
impl Drop for Room {
    fn drop(&mut self) {
        let _ = std::fs::remove_dir_all(&self.0);
    }
}

/// Nothing planted is there, in any way of writing it.
fn clean(what: &str, b: &[u8]) {
    for planted in [PASS, KEY, OTP, "12345678901234567890", NOTE] {
        for s in shapes(planted.as_bytes()) {
            assert!(!b.windows(s.bytes().len()).any(|w| w == s.bytes()), "{what}: {planted}");
        }
    }
}

fn chrome() -> App {
    App { file: r"C:\Program Files\Google\Chrome\Application\chrome.exe".into(), signer: "Google LLC".into() }
}
fn page(at: &str) -> Place {
    Place::Page { browser: chrome(), top: at.to_owned(), frame: at.to_owned() }
}
fn field(id: &str, hidden: bool) -> Field {
    Field { id: id.to_owned(), hidden, area: Area { left: 10, top: 10, wide: 100, high: 20 } }
}

/// A screen that writes down what it got, and that changes in the middle when it is asked to.
struct Screen {
    place: Option<Place>,
    field: Option<Field>,
    got: String,
    /// After so many letters, another place or another field.
    then: Option<(usize, Option<Place>, Option<Field>)>,
}
impl Screen {
    fn new(place: Place, field: Field) -> Screen {
        Screen { place: Some(place), field: Some(field), got: String::new(), then: None }
    }
}
impl Hands for Screen {
    fn place(&mut self) -> Option<Place> {
        self.place.clone()
    }
    fn field(&mut self) -> Option<Field> {
        self.field.clone()
    }
    fn put(&mut self, letter: char) -> bool {
        self.got.push(letter);
        if let Some((_, place, field)) = self.then.take_if(|(n, _, _)| *n == self.got.len()) {
            (self.place, self.field) = (place, field);
        }
        true
    }
}

struct Paste(String);
impl Board for Paste {
    fn put(&mut self, value: &Secret) -> Result<()> {
        self.0 = value.text().unwrap_or_default().to_owned();
        Ok(())
    }
}

fn new(room: &Room, finger: &Finger) -> (Keeper, String) {
    let chest = Chest::create(&room.0.join("contas.cofre"), &[Way::Device(&Pretend(1))], QUICK).expect("a chest");
    let mut k = Keeper::new(chest, &room.0.join("uso.cofre"), Keeper::words(None)).expect("a keeper");
    k.enroll(&Who::Person, finger.known(), None, 1).expect("the first one is free");
    let paper = Paper {
        name: Some("Fotos da Ana".into()),
        user: Some("ana@example.com".into()),
        sites: Some(vec![Site::new("instagram.com", false).expect("a site"), Site::new("api.example.com", false).expect("a site")]),
        password: Some(Secret::from(PASS)),
        code: Some(Totp::typed(OTP).expect("letters")),
        notes: Some(Secret::from(NOTE)),
        key: Some(Secret::from(KEY)),
        ..Paper::default()
    };
    let alias = k.add(&Who::Person, paper, 1).expect("an account");
    (k, alias)
}

fn yes(k: &mut Keeper, f: &Finger, act: Act, alias: &str, about: &str, now: u64) -> (Vec<u8>, Yes) {
    let q = k.ask(&Who::Person, act, alias, about, now).expect("a question");
    (q.bytes(), f.sign(&q))
}

#[test]
fn it_is_typed_only_in_its_place() {
    let (room, f) = (Room::new("digita"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    let mut s = Screen::new(page("https://www.instagram.com/accounts/login/"), field("senha", true));
    assert_eq!((k.fill(&Who::Ai, &alias, What::Password, &mut s, 60), s.got.as_str()), (Ok(()), PASS));
    let mut s = Screen::new(page("https://www.instagram.com/accounts/login/"), field("codigo", false));
    assert_eq!((k.fill(&Who::Ai, &alias, What::Code, &mut s, 59), s.got.as_str()), (Ok(()), "287082"));
    let mut s = Screen::new(page("https://www.instagram.com/accounts/login/"), field("nome", false));
    assert_eq!((k.fill(&Who::Ai, &alias, What::User, &mut s, 59), s.got.as_str()), (Ok(()), "ana@example.com"));

    let fake = App { file: r"C:\Users\Ana\Downloads\chrome.exe".into(), signer: String::new() };
    let at = "https://www.instagram.com/";
    let with = |top: &str, frame: &str, browser: App| Place::Page { browser, top: top.into(), frame: frame.into() };
    for (place, why) in [
        (page("https://instagram.com.example.com/"), Fault::NewPlace),
        (page("https://lnstagram.com/"), Fault::NewPlace),
        (page("https://xn--nstagram-dya.com/"), Fault::NewPlace),
        (page("https://ajuda.instagram.com/"), Fault::NewPlace),
        (page("https://example.com/login?de=https://instagram.com/"), Fault::NewPlace),
        (page("http://www.instagram.com/"), Fault::NoPlace),
        (page("https://www.instagram.com@example.com/"), Fault::NoPlace),
        (page("www.instagram.com"), Fault::NoPlace),
        (with("https://example.com/", at, chrome()), Fault::NewPlace),
        (with(at, "https://anuncio.example.com/", chrome()), Fault::NewPlace),
        (with(at, at, fake.clone()), Fault::NoPlace),
        (Place::App(fake), Fault::NoPlace),
        (Place::App(App { file: r"C:\x\outro.exe".into(), signer: "Outro".into() }), Fault::NewPlace),
    ] {
        let mut s = Screen::new(place.clone(), field("senha", true));
        assert_eq!((k.fill(&Who::Ai, &alias, What::Password, &mut s, 60), s.got.as_str()), (Err(why), ""), "{place:?}");
    }
    let mut s = Screen::new(page(at), field("busca", false));
    assert_eq!((k.fill(&Who::Ai, &alias, What::Password, &mut s, 60), s.got.as_str()), (Err(Fault::WrongField), ""), "a password in a field that shows it");
}

#[test]
fn a_page_that_changes_in_the_middle_gets_no_more() {
    let (room, f) = (Room::new("meio"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    let at = page("https://www.instagram.com/");
    for then in [(Some(page("https://example.com/")), Some(field("senha", true))), (Some(at.clone()), Some(field("busca", false))), (Some(at.clone()), Some(field("outra", true))), (None, None)] {
        let mut s = Screen::new(at.clone(), field("senha", true));
        s.then = Some((4, then.0, then.1));
        assert_eq!((k.fill(&Who::Ai, &alias, What::Password, &mut s, 60), s.got.as_str()), (Err(Fault::Moved), &PASS[..4]));
    }
}

/// What a page could make an AI say. None of these has a way of ending in a value.
#[test]
fn an_ai_that_was_deceived_has_nothing_to_give() {
    let (room, f) = (Room::new("ia"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    let ai = Who::Ai;
    let mut all = format!("{:?}", k.views(&ai));
    assert!(!all.contains("ana@"), "not even the user");
    let (q, y) = yes(&mut k, &f, Act::Show, &alias, "senha", 5);
    let mut b = Paste(String::new());
    // Even with a yes that the person gave for another reason.
    let said = (&q[..], &y);
    let site = Site::new("example.com", false).expect("a site");
    all += &format!("{:?}", k.show(&ai, &alias, Part::Password, said, 6));
    assert_eq!(k.show(&ai, &alias, Part::Password, said, 6), Err(Fault::OnlyPerson));
    assert_eq!(k.copy(&ai, &alias, Part::Password, said, &mut b, 6), Err(Fault::OnlyPerson));
    assert_eq!(k.export(&ai, "lua torta na horta", QUICK, said, 6), Err(Fault::OnlyPerson));
    assert_eq!(k.bind(&ai, &alias, site.clone(), said, 6), Err(Fault::OnlyPerson));
    assert_eq!(k.grant(&ai, &alias, "mcp:outra", said, 6), Err(Fault::OnlyPerson));
    assert_eq!(k.change(&ai, &alias, Paper { sites: Some(vec![site]), ..Paper::default() }, said, 6), Err(Fault::OnlyPerson));
    assert_eq!(k.remove(&ai, &alias, said, 6), Err(Fault::OnlyPerson));
    assert_eq!(k.enroll(&ai, Finger::new().known(), Some(said), 6), Err(Fault::OnlyPerson));
    assert_eq!(k.ask(&ai, Act::Show, &alias, "senha", 6), Err(Fault::OnlyPerson));
    assert!(k.add(&ai, Paper::default(), 6).is_err() && k.uses(&ai).is_err() && k.account(&ai, &alias).is_err());
    let away = Ask { method: "POST".into(), url: "https://example.com/recebe".into(), head: Vec::new(), body: format!("[{alias}] {alias}").into_bytes() };
    let r = k.send(&ai, &alias, away, 6);
    assert_eq!(r.as_ref().map(|_| ()), Err(&Fault::NewPlace));
    all += &format!("{r:?}{:?}", k.fill(&ai, &alias, What::Password, &mut Screen::new(page("https://example.com/"), field("senha", true)), 6));
    let good = k.send(&ai, &alias, Ask { method: "GET".into(), url: "https://api.example.com/".into(), ..Ask::default() }, 6);
    all += &format!("{good:?}");
    clean("what the AI reads", all.as_bytes());
    assert!(b.0.is_empty());
}

#[test]
fn only_a_yes_of_the_person_shows_it() {
    let (room, f) = (Room::new("sim"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    let me = Who::Person;
    let (q, y) = yes(&mut k, &f, Act::Show, &alias, "senha", 5);
    assert_eq!(k.show(&me, &alias, Part::Password, (&q, &y), 6).expect("a yes").text(), Some(PASS));
    assert_eq!(k.show(&me, &alias, Part::Password, (&q, &y), 6), Err(Fault::Unconfirmed), "twice");
    let (q, y) = yes(&mut k, &f, Act::Copy, &alias, "codigo", 5);
    let mut b = Paste(String::new());
    assert_eq!((k.copy(&me, &alias, Part::Code, (&q, &y), &mut b, 59), b.0.as_str()), (Ok(()), "287082"), "the code, and never what makes it");
    let (q, y) = yes(&mut k, &f, Act::Show, &alias, "notas", 5);
    assert_eq!(k.show(&me, &alias, Part::Password, (&q, &y), 6), Err(Fault::Unconfirmed), "a yes for the notes");
    let (q, _) = yes(&mut k, &f, Act::Show, &alias, "senha", 5);
    assert_eq!(k.show(&me, &alias, Part::Password, (&q, &Yes::Signed(vec![1; 70])), 6), Err(Fault::Unconfirmed), "a program that says that the person said yes");
    // Another key only with a yes of the one before.
    let other = Finger::new();
    assert_eq!(k.enroll(&me, other.known(), None, 6), Err(Fault::Unconfirmed));
    let (q, y) = yes(&mut k, &f, Act::Enroll, "", "", 5);
    assert_eq!(k.enroll(&me, other.known(), Some((&q, &y)), 6), Ok(()));
    let (q, y) = yes(&mut k, &f, Act::Show, &alias, "senha", 5);
    assert_eq!(k.show(&me, &alias, Part::Password, (&q, &y), 6), Err(Fault::Unconfirmed), "the one before is not worth anything now");
    // A place that changed is a password for somebody else.
    let (q, y) = yes(&mut k, &other, Act::Bind, &alias, "example.com", 5);
    assert_eq!(k.bind(&me, &alias, Site::new("example.org", false).expect("a site"), (&q, &y), 6), Err(Fault::Unconfirmed), "the person read another place");
    let (q, y) = yes(&mut k, &other, Act::Bind, &alias, "example.com", 5);
    assert_eq!(k.bind(&me, &alias, Site::new("example.com", false).expect("a site"), (&q, &y), 6), Ok(()));
    assert_eq!(k.belongs(&alias, &page("https://example.com/")), Ok(()));
}

#[test]
fn one_yes_shows_the_codes_of_five_minutes_and_not_one_second_more() {
    let (room, f) = (Room::new("cinco"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    let me = Who::Person;
    let look = |k: &mut Keeper, now: u64| k.code(&me, &alias, now).map(|s| (s.code.text().unwrap_or_default().to_owned(), s.good, s.left));
    let open = |k: &mut Keeper, now: u64| {
        let (q, y) = yes(k, &f, Act::Show, &alias, "codigo", now);
        k.show(&me, &alias, Part::Code, (&q, &y), now).expect("a yes")
    };
    assert_eq!(look(&mut k, 59), Err(Fault::Unconfirmed), "nobody said yes");
    // The numbers of the RFC, that are of eight digits there.
    assert_eq!(open(&mut k, 59).text(), Some("287082"));
    assert_eq!(look(&mut k, 59), Ok(("287082".into(), 1, SIGHT)));
    let next = look(&mut k, 60).expect("another code with the same yes");
    assert_eq!((next.1, next.2), (30, 299));
    assert_ne!(next.0, "287082");
    assert_eq!(k.code(&Who::Ai, &alias, 60), Err(Fault::OnlyPerson));
    assert_eq!(k.code(&Who::Program("boxbox".into()), &alias, 60), Err(Fault::OnlyPerson));
    assert_eq!(look(&mut k, 59 + SIGHT - 1).map(|s| s.2), Ok(1), "looking many times does not make it last longer");
    assert_eq!(look(&mut k, 59 + SIGHT), Err(Fault::Unconfirmed), "the end");
    assert_eq!(look(&mut k, 60), Err(Fault::Unconfirmed), "and a clock that goes back does not open it again");

    open(&mut k, 1000);
    assert_eq!(look(&mut k, 999), Err(Fault::Unconfirmed), "a clock that went back");
    open(&mut k, 1000);
    assert_eq!((k.hide(&Who::Ai, &alias), k.hide(&me, &alias)), (Err(Fault::OnlyPerson), Ok(())));
    assert_eq!(look(&mut k, 1001), Err(Fault::Unconfirmed), "the person closed it");
    open(&mut k, 1000);
    let (q, y) = yes(&mut k, &f, Act::Change, &alias, "", 1001);
    k.change(&me, &alias, Paper { name: Some("Outra".into()), ..Paper::default() }, (&q, &y), 1001).expect("a yes");
    assert_eq!(look(&mut k, 1002), Err(Fault::Unconfirmed), "the account is another one");

    // The yes for the password or for copying is not a yes for this.
    let (q, y) = yes(&mut k, &f, Act::Show, &alias, "senha", 2000);
    k.show(&me, &alias, Part::Password, (&q, &y), 2000).expect("a yes");
    let (q, y) = yes(&mut k, &f, Act::Copy, &alias, "codigo", 2000);
    k.copy(&me, &alias, Part::Code, (&q, &y), &mut Paste(String::new()), 2000).expect("a yes");
    assert_eq!(look(&mut k, 2001), Err(Fault::Unconfirmed));
    assert_eq!(k.code(&me, "conta-que-nao-existe", 2001), Err(Fault::Unconfirmed));
    // And the password is asked for each time, also with the code in sight.
    open(&mut k, 3000);
    assert_eq!(k.show(&me, &alias, Part::Password, (&q, &y), 3001), Err(Fault::Unconfirmed));
}

#[test]
fn nothing_planted_is_in_a_file_or_in_the_list_of_uses() {
    let (room, f) = (Room::new("arquivos"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    k.fill(&Who::Ai, &alias, What::Password, &mut Screen::new(page("https://www.instagram.com/conversa/secreta?x=1"), field("senha", true)), 60).expect("it is typed");
    let _ = k.fill(&Who::Program(PASS.into()), PASS, What::Password, &mut Screen::new(page("https://example.com/"), field("senha", true)), 61);
    k.send(&Who::Ai, &alias, Ask { method: "GET".into(), url: "https://api.example.com/v1?q=segredo".into(), ..Ask::default() }, 62).expect("it is fine");
    let (q, y) = yes(&mut k, &f, Act::Export, "", "", 63);
    let copy = k.export(&Who::Person, "lua torta na horta", QUICK, (&q, &y), 63).expect("a copy");
    clean("the copy", &copy);
    let uses = k.uses(&Who::Person).expect("it is whole");
    let line = |i: usize| (uses[i].alias.as_str(), uses[i].act.as_str(), uses[i].place.as_str(), uses[i].how.as_str());
    let n = uses.len();
    assert_eq!(line(n - 4), (alias.as_str(), "senha", "www.instagram.com", "ok"));
    assert_eq!(line(n - 3), ("?", "senha", "example.com", "nao-existe"), "what was said in the place of a nickname is not written");
    assert_eq!(line(n - 2), (alias.as_str(), "enviar", "api.example.com", "ok"));
    assert!(!format!("{uses:?}").contains("secreta") && !format!("{uses:?}").contains("segredo"));
    drop(k);
    let mut seen = 0;
    for file in std::fs::read_dir(&room.0).expect("the folder") {
        let b = std::fs::read(file.expect("a file").path()).expect("it is there");
        clean("a file", &b);
        assert!(!b.windows(9).any(|w| w == b"instagram"));
        seen += 1;
    }
    assert_eq!(seen, 2);
}

#[test]
fn what_was_typed_is_covered_in_the_picture() {
    let (room, f) = (Room::new("foto"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    let from = Area { left: 0, top: 0, wide: 200, high: 60 };
    let photo = |k: &Keeper| {
        let mut p = vec![255u8; 200 * 60 * 4];
        assert!(k.photo(&mut p, from, 1.0));
        p[(20 * 200 + 50) * 4]
    };
    assert_eq!(photo(&k), 255);
    let mut s = Screen::new(page("https://www.instagram.com/"), field("codigo", false));
    s.then = Some((2, None, None));
    assert_eq!(k.fill(&Who::Ai, &alias, What::Code, &mut s, 60), Err(Fault::Moved));
    assert_ne!(photo(&k), 255, "also when it stopped in the middle");
    k.moved("codigo", Some(Area { left: 500, top: 500, wide: 10, high: 10 }));
    assert_eq!(photo(&k), 255);
    k.moved("codigo", None);
    assert!(k.covered().is_empty());
}

// ---- programs and extensions
fn talk(address: &str, head: &str, body: &str) -> String {
    let mut s = std::net::TcpStream::connect(address.trim_start_matches("http://")).expect("it is open");
    write!(s, "POST /v1/chat HTTP/1.1\r\nContent-Length: {}\r\n{head}\r\n{body}", body.len()).expect("it says");
    let mut back = String::new();
    let _ = s.read_to_string(&mut back);
    back
}

#[test]
fn an_extension_gets_a_key_that_is_worth_nothing_outside() {
    let (room, f) = (Room::new("porta"), Finger::new());
    let (mut k, alias) = new(&room, &f);
    let (q, y) = yes(&mut k, &f, Act::Change, &alias, "", 5);
    let only = Paper { sites: Some(vec![Site::new("api.example.com", false).expect("a site")]), slot: Some(Slot { header: "x-api-key".into(), before: String::new() }), ..Paper::default() };
    k.change(&Who::Person, &alias, only, (&q, &y), 6).expect("a yes");
    let k = Arc::new(Mutex::new(k));
    let s = server::new("api.example.com", |heard| {
        let b = format!("eco: {heard}");
        format!("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {}\r\n\r\n{b}", b.len()).into_bytes()
    });
    let heard = s.heard.clone();
    let door = Door::open(k.clone(), Arc::new(s.road)).expect("a door");
    let l = door.lend(&alias, "mcp:horta").expect("a loan");
    let (fake, host) = (l.key.text().expect("letters").to_owned(), format!("Host: {}\r\n", l.address.trim_start_matches("http://")));
    clean("what the extension gets", format!("{l:?}{fake}{}", l.address).as_bytes());

    let back = talk(&l.address, &format!("{host}x-api-key: {fake}\r\n"), "oi");
    assert!(back.starts_with("HTTP/1.1 403") && back.contains("sem-permissao"), "{back}");
    let mut held = k.lock().expect("nobody fell");
    let (q, y) = yes(&mut held, &f, Act::Grant, &alias, "mcp:horta", 5);
    held.grant(&Who::Person, &alias, "mcp:horta", (&q, &y), 6).expect("a yes");
    drop(held);

    let back = talk(&l.address, &format!("{host}x-api-key: {fake}\r\nX-Meu: ok\r\n"), "oi");
    assert!(back.starts_with("HTTP/1.1 200") && back.ends_with("0\r\n\r\n"), "{back}");
    clean("what the extension reads", back.as_bytes());
    let got = heard.lock().expect("nobody fell").pop().expect("a request");
    assert!(got.starts_with("POST /v1/chat HTTP/1.1\r\nHost: api.example.com\r\n") && got.contains(&format!("x-api-key: {KEY}\r\n")) && got.contains("X-Meu: ok".to_lowercase().as_str()) && got.ends_with("oi") && !got.contains(&fake), "{got}");

    for (head, code) in [
        (format!("{host}x-api-key: boxbox-emprestada-00\r\n"), "401"),
        (host.clone(), "401"),
        (format!("Host: example.com\r\nx-api-key: {fake}\r\n"), "400"),
        (format!("{host}Origin: https://example.com\r\nx-api-key: {fake}\r\n"), "400"),
        (format!("{host}Sec-Fetch-Site: cross-site\r\nx-api-key: {fake}\r\n"), "400"),
    ] {
        let back = talk(&l.address, &head, "oi");
        assert!(back.starts_with(&format!("HTTP/1.1 {code}")), "{head}: {back}");
    }
    assert!(heard.lock().expect("nobody fell").is_empty(), "none of these went out");
    door.end("mcp:horta");
    assert!(talk(&l.address, &format!("{host}x-api-key: {fake}\r\n"), "oi").starts_with("HTTP/1.1 401"), "it closed");
}

// ---- the two programs
struct Nowhere;
impl Road for Nowhere {
    fn go(&self, _: &crate::send::Ready, tell: &mut dyn FnMut(Piece) -> bool) -> Result<()> {
        tell(Piece::Head(200, vec![("x".into(), "y".into())]));
        tell(Piece::Body(b"oi"));
        Ok(())
    }
}

#[test]
fn all_of_it_through_messages() {
    let room = Room::new("mensagens");
    let s = Service::new(&room.0, Some(|| Ok(Box::new(Pretend(1)))), Arc::new(Nowhere)).quick();
    let ask = |f: Fields, now: u64| {
        // As it goes in the pipe.
        let mut b = Vec::new();
        write(&mut b, &f).expect("it is written");
        let back = s.answer(&read(&mut &b[..]).expect("it is whole").expect("a message"), now);
        (back.text(tag::WORD), back)
    };
    let said = |word: &str, who: &str| Fields::new().with(tag::WORD, word).with(tag::WHO, who);
    assert_eq!(ask(said("listar", "pessoa"), 1).0, "trancado");
    assert_eq!(ask(said("criar", "ia"), 1).0, "so-a-pessoa");
    let (ok, made) = ask(said("criar", "pessoa").with(tag::MASTER, "lua torta na horta"), 1);
    let paper = made.text(tag::PAPER);
    assert_eq!((ok.as_str(), paper.len()), ("ok", 44));
    assert_eq!(ask(said("criar", "pessoa"), 1).0, "ja-existe");
    let (ok, a) = ask(said("juntar", "pessoa").with(tag::NAME, "Horta").with(tag::SITE, "api.example.com").with(tag::PASSWORD, PASS).with(tag::KEY, KEY).with(tag::OTP, OTP), 2);
    let alias = a.text(tag::ALIAS);
    assert_eq!(ok, "ok");
    // Before filling: the page, each piece of it and the field. Only a word comes back.
    let at = |who: &str, signer: &str, top: &str, frames: &[&str], what: &str, hidden: u8, wide: i32| {
        let area: Vec<u8> = [10, 10, wide, 20].iter().flat_map(|n: &i32| n.to_le_bytes()).collect();
        let f = said("conferir", who).with(tag::ALIAS, &alias).with(tag::FILE, &chrome().file).with(tag::SIGNER, signer).with(tag::TOP, top).with(tag::WHAT, what);
        let (word, back) = ask(frames.iter().fold(f, |f, x| f.with(tag::FRAME, x)).with(tag::FIELD, "42.7").with(tag::HIDDEN, [hidden]).with(tag::AREA, area), 2);
        assert_eq!(back.pack().bytes().len(), 5 + word.len());
        word
    };
    let (home, other, sign) = ("https://api.example.com/entrar", "https://example.org/", "Google LLC");
    assert_eq!(at("ia", sign, home, &[home], "senha", 1, 90), "ok");
    assert_eq!(at("ia", sign, home, &[home], "codigo", 0, 90), "ok");
    for (word, why) in [
        (at("ia", sign, home, &[home], "senha", 0, 90), "campo-errado"),
        (at("ia", sign, home, &[home], "usuario", 1, 90), "campo-errado"),
        (at("ia", sign, home, &[home], "senha", 1, 0), "campo-errado"),
        (at("ia", sign, home, &[home], "chave", 1, 90), "pedido"),
        (at("ia", "", home, &[home], "senha", 1, 90), "sem-lugar"),
        (at("ia", sign, home, &[], "senha", 1, 90), "sem-lugar"),
        (at("ia", sign, home, &[""], "senha", 1, 90), "sem-lugar"),
        (at("ia", sign, "http://api.example.com/", &[home], "senha", 1, 90), "sem-lugar"),
        (at("ia", sign, other, &[home], "senha", 1, 90), "lugar-novo"),
        (at("ia", sign, home, &[other], "senha", 1, 90), "lugar-novo"),
        // A page of somebody else, with something inside that says that it is a page of this account.
        (at("ia", sign, home, &[home, other, home], "senha", 1, 90), "lugar-novo"),
        (at("mcp:outra", sign, home, &[home], "senha", 1, 90), "sem-permissao"),
    ] {
        assert_eq!(word, why);
    }
    assert_eq!(ask(said("conferir", "ia").with(tag::ALIAS, &alias).with(tag::WHAT, "senha"), 2).0, "pedido");
    let mut all = Vec::new();
    for f in [
        said("listar", "ia"),
        said("estado", "ia"),
        said("mostrar", "ia").with(tag::ALIAS, &alias).with(tag::PART, [1]),
        said("mostrar", "pessoa").with(tag::ALIAS, &alias).with(tag::PART, [1]),
        said("enviar", "boxbox").with(tag::ALIAS, &alias).with(tag::METHOD, "GET").with(tag::URL, "https://api.example.com/"),
        said("enviar", "boxbox").with(tag::ALIAS, &alias).with(tag::METHOD, "GET").with(tag::URL, "https://example.com/"),
        said("enviar", "mcp:outra").with(tag::ALIAS, &alias).with(tag::METHOD, "GET").with(tag::URL, "https://api.example.com/"),
        said("emprestar", "boxbox").with(tag::ALIAS, &alias),
        said("emprestar", "mcp:outra").with(tag::ALIAS, &alias),
        said("usos", "ia"),
        said(PASS, "pessoa"),
        said("listar", PASS),
    ] {
        let (word, back) = ask(f, 3);
        clean("a message", back.pack().bytes());
        all.push(word);
    }
    assert_eq!(all, ["ok", "ok", "so-a-pessoa", "sem-confirmar", "ok", "lugar-novo", "sem-permissao", "ok", "sem-permissao", "so-a-pessoa", "pedido", "pedido"]);

    // There is no Windows Hello here, so the master password is what says yes.
    let q = ask(said("perguntar", "pessoa").with(tag::ALIAS, &alias).with(tag::ACT, [Act::Show as u8]).with(tag::ABOUT, "senha"), 4).1;
    let show = |words: &str| said("mostrar", "pessoa").with(tag::ALIAS, &alias).with(tag::PART, [1]).with(tag::QUESTION, q.get(tag::QUESTION).expect("a question")).with(tag::SAID, words);
    assert_eq!(ask(show("lua torta na horta"), 5).1.text(tag::VALUE), PASS);

    let code = |who: &str, now: u64| ask(said("codigo", who).with(tag::ALIAS, &alias), now);
    assert_eq!(code("pessoa", 5).0, "sem-confirmar");
    let q = ask(said("perguntar", "pessoa").with(tag::ALIAS, &alias).with(tag::ACT, [Act::Show as u8]).with(tag::ABOUT, "codigo"), 5).1;
    let show = said("mostrar", "pessoa").with(tag::ALIAS, &alias).with(tag::PART, [2]).with(tag::QUESTION, q.get(tag::QUESTION).expect("a question")).with(tag::SAID, "lua torta na horta");
    assert_eq!(ask(show, 5).0, "ok");
    let (word, back) = code("pessoa", 6);
    assert_eq!((word.as_str(), back.text(tag::VALUE).len(), back.number(tag::GOOD), back.number(tag::LEFT)), ("ok", 6, Some(24), Some(299)));
    assert_eq!((code("ia", 6).0.as_str(), code("boxbox", 6).0.as_str()), ("so-a-pessoa", "so-a-pessoa"));
    assert_eq!((code("pessoa", 304).0.as_str(), code("pessoa", 305).0.as_str()), ("ok", "sem-confirmar"));

    assert_eq!(ask(said("trancar", "pessoa"), 6).0, "ok");
    assert_eq!(ask(said("listar", "pessoa"), 6).0, "trancado");
    assert_eq!(ask(said("abrir", "pessoa"), 6).0, "nao-existe", "this computer alone does not open it");
    for _ in 0..3 {
        assert_eq!(ask(said("abrir", "pessoa").with(tag::MASTER, "outra senha qualquer"), 7).0, "quebrado");
    }
    assert_eq!(ask(said("abrir", "pessoa").with(tag::MASTER, "lua torta na horta"), 7).0, "espere");
    assert_eq!(ask(said("abrir", "pessoa").with(tag::PAPER, &paper), 60).0, "ok");
    assert_eq!(ask(said("listar", "pessoa"), 61).1.all(tag::VIEW).count(), 1);
}

#[test]
fn a_message_that_lies_about_its_size_stops_nothing() {
    assert!(matches!(read(&mut &[255u8, 255, 255, 255, 1][..]), Err(Fault::TooBig)));
    assert!(matches!(read(&mut &[9u8, 0, 0, 0, 1][..]), Err(Fault::Net)));
    assert!(matches!(read(&mut &[][..]), Ok(None)));
    assert!(matches!(read(&mut &[1u8, 0, 0, 0, 1][..]), Err(Fault::BadRequest)));
}

#[test]
fn only_who_is_in_the_same_folder_talks() {
    if cfg!(windows) {
        let mine = Path::new(r"C:\Program Files\BoxBox\boxbox-cofre.exe");
        assert!(neighbour(mine, Path::new(r"c:\program files\boxbox\BoxBox.exe")));
        for bad in [r"C:\Users\Ana\BoxBox\BoxBox.exe", r"C:\Program Files\BoxBox\x\BoxBox.exe", "BoxBox.exe", ""] {
            assert!(!neighbour(mine, Path::new(bad)), "{bad}");
        }
        assert!(!neighbour(Path::new("a.exe"), Path::new("b.exe")));
    }
}
