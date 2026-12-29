//! The real screen of Linux: a small GTK window inside a virtual display. It runs only where that display was made for it, as
//! in rust.yml: `cargo test -p boxbox-linha --test tela_de_verdade -- --ignored --test-threads=1`.
#![cfg(target_os = "linux")]
use boxbox_agente::agent::{Agent, Clock, Person, Stop};
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen, Shot};
use boxbox_agente::json::{quoted, Json};
use boxbox_agente::sight::list;
use boxbox_linha::engine::Engine;
use boxbox_linha::home;
use boxbox_linha::picture::Picture;
use boxbox_linha::screen::{Reader, HIDDEN, SECRET};
use std::fs::{create_dir_all, read_to_string, remove_file, write};
use std::io::{Read, Write};
use std::net::{Ipv4Addr, TcpListener};
use std::path::PathBuf;
use std::process::{Child, Command};
use std::sync::{Arc, Mutex};
use std::thread::sleep;
use std::time::{Duration, Instant};

const PYTHON: &str = "/usr/bin/python3";
const PROGRAM: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/caderno.py");

struct Window {
    child: Option<Child>,
    log: PathBuf,
}

impl Drop for Window {
    fn drop(&mut self) {
        if let Some(child) = &mut self.child {
            let _ = child.kill();
            let _ = child.wait();
        }
    }
}

impl Window {
    fn log(name: &str) -> PathBuf {
        let log = std::env::temp_dir().join(format!("boxbox-caderno-{name}-{}", std::process::id()));
        let _ = remove_file(&log);
        log
    }

    fn open(title: &str) -> Window {
        Window::like(title, "")
    }

    /// One of the other windows of `caderno.py`.
    fn like(title: &str, kind: &str) -> Window {
        let log = Window::log(&title.replace(' ', "-"));
        let child = Command::new(PYTHON).args([PROGRAM, title]).arg(&log).arg(kind).spawn().expect("the window opens");
        Window { child: Some(child), log }
    }

    /// Waits for the program itself to say that this happened.
    fn says(&self, what: &str) {
        let from = Instant::now();
        while from.elapsed() < Duration::from_secs(5) {
            if read_to_string(&self.log).unwrap_or_default().lines().any(|l| l.starts_with(what)) {
                println!("o programa confirmou: {what}");
                return;
            }
            sleep(Duration::from_millis(100));
        }
        panic!("“{what}” did not happen. It says: {:?}", read_to_string(&self.log));
    }
}

/// Looks until the window with this title is the one that is read.
fn look(screen: &mut Reader, title: &str) -> Look {
    let (from, mut last) = (Instant::now(), String::new());
    while from.elapsed() < Duration::from_secs(25) {
        match screen.look() {
            Ok(look) if look.sight.title == title && look.sight.spots.len() > 5 => return look,
            other => last = format!("{other:?}"),
        }
        sleep(Duration::from_millis(300));
    }
    panic!("the window “{title}” was not read. The last look: {last}");
}

fn at(look: &Look, name: &str) -> Place {
    let index = look.sight.spots.iter().position(|s| s.name == name);
    Place { turn: look.turn, index: index.unwrap_or_else(|| panic!("“{name}” is not in {}", list(&look.sight, 4000))) }
}

fn reader() -> Reader {
    Reader::new("", &Stop::default()).acting()
}

#[test]
#[ignore = "needs a virtual display"]
fn reads_writes_and_clicks() {
    let window = Window::open("Caderno da Ana");
    let mut screen = reader();
    let seen = look(&mut screen, "Caderno da Ana");
    println!("{}", list(&seen.sight, 4000));
    let spot = |name: &str| &seen.sight.spots[at(&seen, name).index];
    assert_eq!((spot("Nome").kind.as_str(), spot("Salvar").kind.as_str(), spot("Fixar").mark.as_deref()), ("campo", "botão", Some("desmarcada")));
    assert!(spot("Apagado").off && !spot("Salvar").off);
    assert!(spot("Salvar").place.w > 0 && spot("Salvar").place.y > spot("Nome").place.y, "{:?}", spot("Salvar").place);
    // The password is there, and what is in it is nowhere.
    assert!(spot("Chave").secret && !format!("{seen:?}").contains("segredo-do-leo"));

    let text = "Lua Torta; $(ls) \"pão\" -h";
    assert_eq!(screen.write(at(&seen, "Nome"), text), Ok(()));
    assert_eq!(screen.click(at(&seen, "Fixar"), Click::Once), Ok(()));
    assert_eq!(screen.click(at(&seen, "Salvar"), Click::Once), Ok(()));
    window.says(&format!("salvou {text}"));
    window.says("fixar True");
    assert_eq!(screen.write(at(&seen, "Chave"), "outra"), Err(Lost::Broken(SECRET.to_owned())));
    assert!(screen.click(at(&seen, "Apagado"), Click::Once).is_err());
    assert!(matches!(screen.click(at(&seen, "Salvar"), Click::Right), Err(Lost::Broken(_))));

    let now = look(&mut screen, "Caderno da Ana");
    assert_eq!(now.sight.spots[at(&now, "Nome").index].value, text);
    assert_eq!(now.sight.spots[at(&now, "Fixar").index].mark.as_deref(), Some("marcada"));
    at(&now, &format!("Salvo: {text}"));
    // What was seen before does not count any more.
    assert_eq!(screen.click(at(&seen, "Salvar"), Click::Once), Err(Lost::Changed));
    assert!(!read_to_string(&window.log).unwrap_or_default().contains("chave mudou"));
}

#[test]
#[ignore = "needs a virtual display"]
fn scrolls_and_presses_keys() {
    let window = Window::open("Caderno da Bia");
    let mut screen = reader();
    let seen = look(&mut screen, "Caderno da Bia");
    assert_eq!(screen.scroll(seen.turn, true, 3), Ok(()));
    window.says("rolou 1");
    assert_eq!(screen.tap(seen.turn, &["f5"]), Ok(true));
    window.says("tecla F5");
    assert_eq!(screen.tap(seen.turn, &["ctrl", "s"]), Ok(true));
    window.says("tecla ctrl+s");
    // Nothing stayed down.
    assert_eq!(screen.tap(seen.turn, &["f6"]), Ok(true));
    window.says("tecla F6");
}

#[test]
#[ignore = "needs a virtual display"]
fn changes_of_window() {
    let _one = Window::open("Caderno do Caio");
    let mut screen = reader();
    look(&mut screen, "Caderno do Caio");
    let two = Window::open("Receitas da Helena");
    look(&mut reader(), "Receitas da Helena");
    assert_eq!(screen.front("caio"), Ok(()));
    look(&mut screen, "Caderno do Caio");
    assert_eq!(screen.front("receitas"), Ok(()));
    let seen = look(&mut screen, "Receitas da Helena");
    assert_eq!(screen.click(at(&seen, "Fixar"), Click::Once), Ok(()));
    two.says("fixar True");
    assert!(matches!(screen.front("planilha"), Err(Lost::Broken(why)) if why.contains("Caio")));
}

/// From the menu of the system, and from the first word of the command line to the window.
#[test]
#[ignore = "needs a virtual display"]
fn opens_a_program_of_the_menu() {
    let data = PathBuf::from(std::env::var_os("XDG_DATA_HOME").expect("a folder only for this test"));
    let log = Window::log("menu");
    create_dir_all(data.join("applications")).expect("the menu");
    let entry = format!("[Desktop Entry]\nType=Application\nName=Caderno Torto\nExec={PYTHON} \"{PROGRAM}\" \"Caderno Torto\" \"{}\" %U\n", log.display());
    write(data.join("applications/caderno-torto.desktop"), entry).expect("the entry");
    let window = Window { child: None, log };
    let mut line = Command::new(env!("CARGO_BIN_EXE_boxbox-linha"));
    let said = line.args(["faz", "abre", "o", "caderno", "torto"]).output().expect("the command line");
    println!("{}{}", String::from_utf8_lossy(&said.stdout), String::from_utf8_lossy(&said.stderr));
    assert!(said.status.success());
    let mut screen = reader();
    let seen = look(&mut screen, "Caderno Torto");
    assert_eq!(screen.click(at(&seen, "Salvar"), Click::Once), Ok(()));
    window.says("salvou");
    let _ = Command::new("/usr/bin/pkill").args(["-f", PROGRAM]).status();
}

/// A point of the screen, with nothing of the accessibility to press it.
#[test]
#[ignore = "needs a virtual display"]
fn clicks_on_a_point_of_the_window() {
    let window = Window::like("Mesa da Bia", "aberto");
    let mut screen = reader();
    let seen = look(&mut screen, "Mesa da Bia");
    let p = seen.sight.spots.iter().find(|s| s.name == "Copiar").expect("the button").place;
    let was = screen.clips();
    let _ = screen.point(seen.turn, (p.x + p.w / 2, p.y + p.h / 2), Click::Once).map_err(|e| panic!("{e:?}"));
    let from = Instant::now();
    while screen.clip().as_deref() != Some("bolo da Helena") {
        assert!(from.elapsed() < Duration::from_secs(5), "{was:?} {:?}", read_to_string(&window.log));
        sleep(Duration::from_millis(100));
    }
}

/// The program itself says that it received what was dropped, and that the drag is over.
#[test]
#[ignore = "needs a virtual display"]
fn drags_from_one_place_to_another() {
    let window = Window::like("Mesa do Leo", "aberto");
    let mut screen = reader();
    let seen = look(&mut screen, "Mesa do Leo");
    assert_eq!(screen.drag(at(&seen, "Bilhete"), at(&seen, "Caixa")), Ok(()));
    window.says("bilhete saiu");
    window.says("caixa recebeu bilhete");
    window.says("arrasto acabou");
    // The button went up: a click by the accessibility still works, and nothing else is dragged.
    let now = look(&mut screen, "Mesa do Leo");
    assert_eq!(screen.click(at(&now, "Copiar"), Click::Once), Ok(()));
    let drags = read_to_string(&window.log).unwrap_or_default().lines().filter(|l| *l == "bilhete saiu").count();
    assert_eq!(drags, 1);
}

/// The same, only by the points of the picture.
#[test]
#[ignore = "needs a virtual display"]
fn holds_the_button_from_one_point_to_another() {
    let window = Window::like("Mesa do Leo", "aberto");
    let mut screen = reader();
    let seen = look(&mut screen, "Mesa do Leo");
    let middle = |name: &str| seen.sight.spots.iter().find(|s| s.name == name).and_then(|s| s.place.middle()).expect("its place");
    let line = boxbox_agente::carry::even(&[middle("Bilhete"), middle("Caixa")], 9);
    assert_eq!(screen.stroke(seen.turn, &line), Ok(()));
    window.says("bilhete saiu");
    window.says("caixa recebeu bilhete");
    window.says("arrasto acabou");
}

/// The colors of one of our own pictures.
fn points(png: &[u8]) -> (usize, usize, Vec<[u8; 3]>) {
    let p = Picture::read(png).expect("a picture");
    (p.wide, p.high, p.rgb.as_chunks::<3>().0.to_vec())
}

#[test]
#[ignore = "needs a virtual display"]
fn pictures_the_window_and_nothing_private() {
    let _window = Window::like("Mesa da Bia", "aberto");
    let mut screen = reader();
    let seen = look(&mut screen, "Mesa da Bia");
    let Shot { png, area } = screen.shot(seen.turn).expect("a picture");
    let area = area.expect("what it covers");
    let whole = seen.sight.place;
    assert!((area.w - whole.w).abs() <= 60 && (area.h - whole.h).abs() <= 60, "{area:?} {whole:?}");
    let (wide, high, all) = points(&png);
    println!("a imagem tem {wide} por {high}");
    let red = all.iter().filter(|p| **p == [255, 0, 0]).count();
    assert!(wide >= 200 && high >= 200 && red >= 200 * 50 && red < all.len(), "{wide} {high} {red}");
    let near = screen.close(seen.turn, &boxbox_agente::near::TILES).expect("the pieces");
    let larger = near.pngs.iter().flatten().map(|p| points(p).0).max();
    assert!(near.area == Some(area) && near.pngs.len() == 4 && larger.is_some_and(|w| w > wide / 2), "{larger:?}");
    // The turn is still the same one: nothing changed.
    assert_eq!(screen.click(at(&seen, "Copiar"), Click::Once), Ok(()));

    // One with a password has no picture.
    let _secret = Window::open("Caderno do Rui");
    let mut screen = reader();
    let seen = look(&mut screen, "Caderno do Rui");
    assert_eq!(screen.shot(seen.turn), Err(Lost::Broken(HIDDEN.to_owned())));
}

/// Alone on the screen, a terminal is not read, and has no picture.
#[test]
#[ignore = "needs a virtual display"]
fn a_terminal_is_never_pictured() {
    let window = Window::like("Comandos do Caio", "terminal");
    window.says("apareceu");
    sleep(Duration::from_secs(2));
    let mut screen = reader();
    let seen = screen.look().expect("a look");
    assert!(seen.sight.shut.is_some() && !format!("{seen:?}").contains("Comandos do Caio"), "{seen:?}");
    assert!(matches!(screen.shot(seen.turn), Err(Lost::Broken(_))));
}

#[test]
#[ignore = "needs a virtual display"]
fn reads_what_was_copied() {
    let _window = Window::like("Mesa da Helena", "aberto");
    let mut screen = reader();
    let seen = look(&mut screen, "Mesa da Helena");
    let much = "pão de queijo\n".repeat(30_000);
    for (name, text) in [("Copiar", "bolo da Helena"), ("Copiar tudo", much.as_str())] {
        let was = screen.clips().expect("this screen tells when something is copied");
        assert_eq!(screen.click(at(&seen, name), Click::Once), Ok(()));
        let from = Instant::now();
        while screen.clips() == Some(was) {
            assert!(from.elapsed() < Duration::from_secs(5), "“{name}” copied nothing");
            sleep(Duration::from_millis(50));
        }
        let clip = screen.clip().expect("a text");
        assert!(clip == text, "“{name}”: {} bytes instead of {}", clip.len(), text.len());
    }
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

/// An AI that was invented, behind a real door of this computer. It looks at the picture, writes, sends and says that it is
/// done, going by what it is told that was already done. Gives back the pictures that it got.
fn invented() -> (u16, Arc<Mutex<Vec<String>>>) {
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
                next(&user, none)
            } else if has("cumprido") {
                let line = user.lines().map(str::trim).find(|l| l.ends_with("texto Enviada agora"));
                let (proof, state) = line.map_or(("nenhuma", "ainda falta"), |l| (l, "mensagem enviada para a Ana"));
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

fn next(user: &str, blind: bool) -> String {
    let (verb, target, text) = if blind {
        ("ver", "", "")
    } else if !user.contains("escrever \"Mensagem\"") {
        ("escrever", "Mensagem", "chego já")
    } else if !user.contains("clicar \"Enviar\"") {
        ("clicar", "Enviar", "")
    } else {
        ("pronto", "", "Mensagem enviada para a Ana")
    };
    format!("{{\"tela\":\"\",\"agora\":\"\",\"falta\":\"\",\"ideia\":\"\",\"acao\":{},\"alvo\":{},\"numero\":0,\"espera\":\"\",\"texto\":{}}}", quoted(verb), quoted(target), quoted(text))
}

/// From what the person asked to the proof on the screen: the real window, the real line to the AI of this computer, the
/// picture that it asked for, and the question before something is sent.
#[test]
#[ignore = "needs a virtual display"]
fn a_whole_request_with_an_ai_of_this_computer() {
    let window = Window::like("Conversa com a Ana", "conversa");
    look(&mut reader(), "Conversa com a Ana");
    let (port, pictures) = invented();
    let (request, stop) = ("manda \"chego já\" para a Ana", Stop::default());
    let engine = Engine::new(port, "", "").expect("an engine").seeing(true).until(&stop);
    let mut screen = Reader::new(request, &stop).acting();
    let (mut person, mut clock) = (Agrees::default(), Clock::default());
    let mut agent = Agent::new(request, home::now(), &mut screen, Some(&engine), &mut person, &mut clock);
    agent.stop = stop;
    let end = agent.run();
    let trail = agent.trail().join("\n");
    println!("{trail}\n{}", end.says);
    window.says("enviou chego já");
    assert!(end.good && end.says.to_lowercase().contains("enviada"), "{end:?}\n{trail}");
    assert!(person.0.len() == 1 && person.0[0].contains("Enviar"), "{:?}", person.0);
    let pictures = pictures.lock().expect("the pictures");
    assert!(pictures.len() == 1 && pictures[0].starts_with("data:image/png;base64,iVBORw0KGgo"), "{}", pictures.len());
}
