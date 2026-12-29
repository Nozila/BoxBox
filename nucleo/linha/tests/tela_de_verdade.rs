//! The real screen of Linux: a small GTK window inside a virtual display. It runs only where that display was made for it, as
//! in rust.yml: `cargo test -p boxbox-linha --test tela_de_verdade -- --ignored --test-threads=1`.
#![cfg(target_os = "linux")]
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_agente::sight::list;
use boxbox_linha::screen::{Reader, SECRET};
use std::fs::{create_dir_all, read_to_string, remove_file, write};
use std::path::PathBuf;
use std::process::{Child, Command};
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
        let log = Window::log(&title.replace(' ', "-"));
        let child = Command::new(PYTHON).args([PROGRAM, title]).arg(&log).spawn().expect("the window opens");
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
