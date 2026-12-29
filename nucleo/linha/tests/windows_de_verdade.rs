//! The real screen of Windows: a small window that the test compiles and opens. It takes the front, the mouse and the keyboard for
//! some seconds, so it runs only in rust.yml: `cargo test -p boxbox-linha --test windows_de_verdade -- --ignored --test-threads=1`.
#![cfg(windows)]
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_agente::sight::list;
use boxbox_guarda::guard::Spot;
use boxbox_linha::screen::{Reader, SECRET};
use std::path::PathBuf;
use std::process::{Child, Command};
use std::thread::sleep;
use std::time::{Duration, Instant};

const SOURCE: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/caderno.cs");

/// The program and its folder, that go away with it.
struct Window(Child, PathBuf);

impl Drop for Window {
    fn drop(&mut self) {
        let _ = self.0.kill();
        let _ = self.0.wait();
        let _ = std::fs::remove_dir_all(&self.1);
    }
}

/// Compiles it under this name, opens it, brings it to the front by its title and looks.
fn open(name: &str, title: &str) -> (Window, Reader, Look) {
    let folder = std::env::temp_dir().join(format!("boxbox-{name}-{}", std::process::id()));
    std::fs::create_dir_all(&folder).expect("a folder");
    let program = folder.join(format!("{name}.exe"));
    let windows = PathBuf::from(std::env::var_os("WINDIR").expect("the folder of Windows"));
    let mut compiler = Command::new(windows.join(r"Microsoft.NET\Framework64\v4.0.30319\csc.exe"));
    let mut out = std::ffi::OsString::from("/out:");
    out.push(&program);
    let made = compiler.args(["/nologo", "/target:winexe"]).arg(out).arg(PathBuf::from(SOURCE)).output().expect("the compiler");
    assert!(made.status.success(), "{}", String::from_utf8_lossy(&made.stdout));
    let window = Window(Command::new(&program).arg(title).spawn().expect("the window opens"), folder);
    let mut screen = Reader::new("", &Stop::default()).acting();
    let (from, mut last) = (Instant::now(), String::new());
    while from.elapsed() < Duration::from_secs(60) {
        last = match screen.front(title) {
            Ok(()) => match screen.look() {
                Ok(look) if look.sight.title == title && look.sight.spots.iter().any(|s| s.name == "Fixar") => return (window, screen, look),
                other => format!("{other:?}"),
            },
            Err(e) => format!("{e:?}"),
        };
        sleep(Duration::from_millis(500));
    }
    panic!("the window “{title}” was not read. The last answer: {last}");
}

fn find<'l>(look: &'l Look, kind: &str, name: &str) -> (Place, &'l Spot) {
    let index = look.sight.spots.iter().position(|s| s.name == name && s.kind == kind);
    let index = index.unwrap_or_else(|| panic!("{kind} “{name}” is not in {}\n{:?}", list(&look.sight, 6000), look.sight.shut));
    (Place { turn: look.turn, index }, &look.sight.spots[index])
}

fn at(look: &Look, kind: &str, name: &str) -> Place {
    find(look, kind, name).0
}

fn value(look: &Look, name: &str) -> String {
    find(look, "campo", name).1.value.replace("\r\n", "\n")
}

/// Looks until this text shows.
fn until(screen: &mut Reader, text: &str) -> Look {
    let from = Instant::now();
    loop {
        let look = screen.look().expect("a look");
        if look.sight.title == text || look.sight.spots.iter().any(|s| s.name == text) {
            return look;
        }
        assert!(from.elapsed() < Duration::from_secs(10), "“{text}” did not show in {}", list(&look.sight, 6000));
        sleep(Duration::from_millis(100));
    }
}

#[test]
#[ignore = "opens a window and uses it"]
fn reads_writes_and_clicks() {
    let (_window, mut screen, seen) = open("caderno", "Caderno da Ana");
    println!("{}\n{:?}", list(&seen.sight, 6000), seen.sight.place);
    assert!(seen.sight.place.w >= 480 && seen.sight.place.h > 420, "{:?}", seen.sight.place);
    assert_eq!((seen.sight.app.as_str(), value(&seen, "Nome").as_str()), ("caderno", "Leo"));

    // The password is there, and what is in it is not.
    let (key, spot) = find(&seen, "campo", "Chave");
    assert!(spot.secret && !format!("{seen:?}").contains("segredo-da-ana"));
    assert_eq!(screen.write(key, "outra"), Err(Lost::Broken(SECRET.to_owned())));

    assert_eq!(screen.write(at(&seen, "campo", "Nome"), "Lua Torta; $(ls)"), Ok(()));
    assert_eq!(find(&seen, "caixa", "Fixar").1.mark.as_deref(), Some("desmarcada"));
    assert_eq!(screen.click(at(&seen, "caixa", "Fixar"), Click::Once), Ok(()));
    let now = screen.look().expect("a look");
    assert_eq!((value(&now, "Nome").as_str(), find(&now, "caixa", "Fixar").1.mark.as_deref()), ("Lua Torta; $(ls)", Some("marcada")));
    // A place of a look that is over.
    assert_eq!(screen.click(at(&seen, "caixa", "Fixar"), Click::Once), Err(Lost::Changed));

    // Two lines go in at once in a field that takes them. In the one that does not, they are typed.
    assert_eq!(screen.write(at(&now, "campo", "Recado"), "Oi, Ana 👋\nchego já"), Ok(()));
    assert_eq!(screen.write(at(&now, "campo", "Nome"), "maçã 👋\nLeo"), Ok(()));
    let now = screen.look().expect("a look");
    assert_eq!((value(&now, "Recado").as_str(), value(&now, "Nome").as_str()), ("Oi, Ana 👋\nchego já", "maçã 👋Leo"));

    // The keyboard is in "Nome".
    assert_eq!((screen.tap(now.turn, &["ctrl", "a"]), screen.tap(now.turn, &["delete"]), screen.tap(now.turn, &["b"])), (Ok(true), Ok(true), Ok(true)));
    sleep(Duration::from_millis(200));
    let now = screen.look().expect("a look");
    assert_eq!(value(&now, "Nome"), "b");

    assert_eq!(screen.click(at(&now, "botão", "Somar"), Click::Once), Ok(()));
    let now = until(&mut screen, "Somas: 1");
    // The same with the mouse, twice.
    assert_eq!(screen.click(at(&now, "botão", "Somar"), Click::Twice), Ok(()));
    until(&mut screen, "Somas: 3");
}

#[test]
#[ignore = "opens a window and uses it"]
fn goes_on_in_what_the_window_opens() {
    let (_window, mut screen, seen) = open("caderno", "Caderno do Leo");
    // The button only answers when the box closes, and it is not waited for.
    let from = Instant::now();
    assert_eq!(screen.click(at(&seen, "botão", "Perguntar"), Click::Once), Ok(()));
    assert!(from.elapsed() < Duration::from_secs(5), "{:?}", from.elapsed());
    let now = until(&mut screen, "Quer mesmo?");
    assert_eq!(screen.click(at(&now, "botão", "Quero"), Click::Once), Ok(()));
    let now = until(&mut screen, "Ana quis");
    assert_eq!(now.sight.title, "Caderno do Leo");

    // The menu of the right button is another window, without a title.
    assert_eq!(screen.click(at(&now, "item", "Linha 2"), Click::Right), Ok(()));
    let now = until(&mut screen, "Renomear");
    let menu = now.sight.spots.iter().position(|s| s.name == "Renomear").expect("the menu");
    assert_eq!(screen.click(Place { turn: now.turn, index: menu }, Click::Once), Ok(()));
    until(&mut screen, "Renomeou");
}

#[test]
#[ignore = "opens windows and uses them"]
fn scrolls_in_front_and_behind() {
    let has = |look: &Look, name: &str| look.sight.spots.iter().any(|s| s.name == name);
    let (_window, mut screen, seen) = open("caderno", "Caderno da Ana");
    assert!(has(&seen, "Linha 1") && !has(&seen, "Linha 40"));
    // The wheel goes to what has the keyboard or to what is under the mouse, as the person chose: here it is the same.
    assert_eq!(screen.click(at(&seen, "item", "Linha 2"), Click::Once), Ok(()));
    let now = screen.look().expect("a look");
    assert_eq!(screen.scroll(now.turn, true, 4), Ok(()));
    sleep(Duration::from_millis(300));
    let now = screen.look().expect("a look");
    assert!(!has(&now, "Linha 1"), "{}", list(&now.sight, 6000));

    // Another program in front: the first one goes back up and the front stays as it was.
    let (_other, mut reader, _) = open("revista", "Revista do Leo");
    for _ in 0..4 {
        assert_eq!(screen.scroll(now.turn, false, 10), Ok(()));
    }
    assert_eq!(Reader::new("", &Stop::default()).look().expect("a look").sight.title, "Revista do Leo");
    assert_eq!(reader.look().expect("a look").sight.title, "Revista do Leo");
    let now = screen.look().expect("a look");
    assert_eq!(now.sight.title, "Caderno da Ana");
    assert!(has(&now, "Linha 1"), "{}", list(&now.sight, 6000));
}
