//! The real screen of Linux: a small GTK window inside a virtual display. It runs only where that display was made for it, as
//! in rust.yml: `cargo test -p boxbox-linha --test tela_de_verdade -- --ignored --test-threads=1`.
#![cfg(target_os = "linux")]
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen, Shot};
use boxbox_agente::sight::list;
use boxbox_linha::picture::Picture;
use boxbox_linha::screen::{Reader, HIDDEN, SECRET};
use std::fs::{create_dir_all, read_to_string, remove_file, write};
use std::path::PathBuf;
use std::process::{Child, Command};
use std::thread::sleep;
use std::time::{Duration, Instant};

mod comum;
use comum::{whole, Script};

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
        Window::at(title, kind, "")
    }

    /// The same, this far from the left of the screen.
    fn at(title: &str, kind: &str, left: &str) -> Window {
        let log = Window::log(&title.replace(' ', "-"));
        let child = Command::new(PYTHON).args([PROGRAM, title]).arg(&log).args([kind, left]).spawn().expect("the window opens");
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

/// Two programs, side by side and each one on its own monitor: a folder in front, and what the request also talks about.
fn folder_and_box() -> (Window, Window) {
    let into = Window::at("Gaveta do Leo", "gaveta", "660");
    into.says("apareceu");
    let folder = Window::at("Pasta da Ana", "pasta", "20");
    look(&mut reader(), "Pasta da Ana");
    (folder, into)
}

#[test]
#[ignore = "needs a virtual display"]
fn drags_out_of_a_folder_into_another_program() {
    let (folder, into) = folder_and_box();
    let mut screen = Reader::new("leva o bilhete da pasta para a gaveta do Leo", &Stop::default()).acting();
    let seen = look(&mut screen, "Pasta da Ana");
    let told = list(&seen.sight, 6000);
    let side = seen.sight.sides.iter().find(|s| s.title == "Gaveta do Leo").unwrap_or_else(|| panic!("{told}"));
    let to = side.spots.iter().position(|s| s.name == "Caixa").unwrap_or_else(|| panic!("{told}"));
    let to = Place { turn: seen.turn, index: seen.sight.spots.len() + to };
    assert_eq!(screen.drag(at(&seen, "Bilhete"), to), Ok(()), "{told}");
    folder.says("bilhete saiu");
    into.says("caixa recebeu bilhete");
    folder.says("arrasto acabou");
    // From a program that is not a folder it does not go.
    let _ = screen.front("Gaveta do Leo");
    let mut screen = Reader::new("leva a caixa da gaveta para a pasta da Ana", &Stop::default()).acting();
    let seen = look(&mut screen, "Gaveta do Leo");
    let to = Place { turn: seen.turn, index: seen.sight.spots.len() };
    assert!(matches!(screen.drag(at(&seen, "Caixa"), to), Err(Lost::Broken(why)) if why.contains("sai de uma pasta")));
}

/// From what the person asked to the proof on the screen: the real window, the real line to the AI of this computer, the
/// picture that it asked for, and the question before something is sent.
#[test]
#[ignore = "needs a virtual display"]
fn a_whole_request_with_an_ai_of_this_computer() {
    let window = Window::like("Conversa com a Ana", "conversa");
    look(&mut reader(), "Conversa com a Ana");
    let script = Script { steps: &[("escrever", "Mensagem", "chego já"), ("clicar", "Enviar", "")], says: "Mensagem enviada para a Ana", proof: "texto Enviada agora" };
    let done = whole("manda \"chego já\" para a Ana", script);
    window.says("enviou chego já");
    assert!(done.end.good && done.end.says.to_lowercase().contains("enviada"), "{:?}\n{}", done.end, done.trail);
    assert!(done.asked.len() == 1 && done.asked[0].contains("Enviar"), "{:?}", done.asked);
}

/// The same between two programs: it is asked before, because it comes out of a folder.
#[test]
#[ignore = "needs a virtual display"]
fn a_whole_request_from_a_folder_to_another_program() {
    let (_folder, into) = folder_and_box();
    let script = Script { steps: &[("arrastar", "Bilhete", "Caixa")], says: "Bilhete levado para a gaveta", proof: "texto Bilhete levado" };
    let done = whole("leva o bilhete da pasta para a caixa da gaveta do Leo", script);
    into.says("caixa recebeu bilhete");
    assert!(done.end.good, "{:?}\n{}", done.end, done.trail);
    assert!(done.asked.len() == 1 && done.asked[0].contains("Arrastar “Bilhete” para “Caixa”"), "{:?}", done.asked);
}
