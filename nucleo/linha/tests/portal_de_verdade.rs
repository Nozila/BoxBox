//! The real xdg-desktop-portal and the real bus, with `portal.py` in the place of GNOME or KDE, that needs nobody to click in
//! the question. It proves how we speak with the portal, and not that a desktop presses the key. The window is a real one, read
//! by the accessibility in a virtual display. As in rust.yml:
//! `cargo test -p boxbox-linha --test portal_de_verdade -- --ignored --test-threads=1`.
#![cfg(target_os = "linux")]
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Look, Lost, Place, Screen};
use boxbox_linha::screen::Reader;
use std::fs::{read_to_string, remove_file, write};
use std::path::PathBuf;
use std::process::{Child, Command};
use std::thread::sleep;
use std::time::{Duration, Instant};

const PYTHON: &str = "/usr/bin/python3";
const PROGRAM: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/caderno.py");

struct Window(Child, PathBuf);

impl Drop for Window {
    fn drop(&mut self) {
        let _ = self.0.kill();
        let _ = self.0.wait();
        let _ = remove_file(&self.1);
    }
}

fn open(title: &str) -> Window {
    let log = std::env::temp_dir().join(format!("boxbox-portal-{}-{}", title.replace(' ', "-"), std::process::id()));
    Window(Command::new(PYTHON).args([PROGRAM, title]).arg(&log).arg("aberto").spawn().expect("the window opens"), log)
}

fn place(name: &str) -> PathBuf {
    PathBuf::from(std::env::var_os("BOXBOX_PORTAL").expect("the folder of portal.py")).join(name)
}

/// What the desktop was told since the last time.
fn told() -> Vec<String> {
    let all = read_to_string(place("diz")).unwrap_or_default();
    write(place("diz"), "").expect("the file");
    println!("{all}");
    all.lines().map(str::to_owned).collect()
}

fn look(screen: &mut Reader, title: &str) -> Look {
    let (from, mut last) = (Instant::now(), String::new());
    while from.elapsed() < Duration::from_secs(25) {
        match screen.look() {
            Ok(look) if look.sight.title == title && look.sight.spots.len() > 3 => return look,
            other => last = format!("{other:?}"),
        }
        sleep(Duration::from_millis(300));
    }
    panic!("the window “{title}” was not read. The last look: {last}");
}

fn at(look: &Look, name: &str) -> Place {
    Place { turn: look.turn, index: look.sight.spots.iter().position(|s| s.name == name).unwrap_or_else(|| panic!("“{name}”: {look:?}")) }
}

fn reader() -> Reader {
    Reader::new("", &Stop::default()).acting()
}

#[test]
#[ignore = "needs a virtual display and xdg-desktop-portal"]
fn presses_keys_and_reads_what_was_copied() {
    let _window = open("Mesa da Ana");
    let mut screen = reader();
    look(&mut screen, "Mesa da Ana");
    told();
    assert_eq!(screen.clips(), Some(0));
    let seen = look(&mut screen, "Mesa da Ana");
    assert_eq!(screen.tap(seen.turn, &["ctrl", "c"]), Ok(true));
    let from = Instant::now();
    while screen.clips() == Some(0) {
        assert!(from.elapsed() < Duration::from_secs(5), "nothing was copied");
        sleep(Duration::from_millis(50));
    }
    assert_eq!(screen.clips(), Some(1));
    assert!(screen.clip().is_some_and(|c| c == "bolo da Ana, pão do Leo\n".repeat(10_000)));
    assert_eq!(told(), [
        "CreateSession", "SelectDevices 1 []", "RequestClipboard", "Start", "NotifyKeyboardKeycode 29 1", "NotifyKeyboardKeysym 99 1",
        "NotifyKeyboardKeysym 99 0", "NotifyKeyboardKeycode 29 0", "SelectionRead text/plain;charset=utf-8",
    ]);
    // The permission ends with the program that got it.
    drop(screen);
    sleep(Duration::from_secs(1));
    assert_eq!(told(), ["Close"]);
}

#[test]
#[ignore = "needs a virtual display and xdg-desktop-portal"]
fn a_no_is_a_no_and_the_wrong_window_is_not_dragged_in() {
    let _window = open("Mesa do Leo");
    let mut screen = reader();
    let seen = look(&mut screen, "Mesa do Leo");
    told();
    // The window that was chosen has another size.
    let r = screen.drag(at(&seen, "Bilhete"), at(&seen, "Caixa"));
    assert!(matches!(&r, Err(Lost::Broken(why)) if why.contains("tamanho")), "{r:?}");
    sleep(Duration::from_millis(500));
    assert_eq!(told(), ["CreateSession", "SelectDevices 2 []", "SelectSources 2 []", "Start", "Close"]);

    write(place("nega"), "").expect("the file");
    let seen = look(&mut screen, "Mesa do Leo");
    for _ in 0..2 {
        let r = screen.tap(seen.turn, &["f5"]);
        assert!(matches!(&r, Err(Lost::Broken(why)) if why.contains("recusada")), "{r:?}");
    }
    remove_file(place("nega")).expect("the file");
    let all = told();
    assert!(all.iter().filter(|l| *l == "Start").count() == 1 && !all.iter().any(|l| l.starts_with("Notify")), "{all:?}");
}
