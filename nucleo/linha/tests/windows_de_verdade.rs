//! The real screen of Windows: a small window that the test compiles and opens. It takes the front, the mouse and the keyboard for
//! some seconds, so it runs only in rust.yml: `cargo test -p boxbox-linha --test windows_de_verdade -- --ignored --test-threads=1`.
#![cfg(windows)]
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_agente::sight::list;
use boxbox_guarda::guard::Spot;
use boxbox_linha::screen::{Reader, SECRET};
use std::path::{Path, PathBuf};
use std::process::{Child, Command};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use std::thread::sleep;
use std::time::{Duration, Instant};

mod comum;
use comum::{whole, Script};

/// The program and its folder, that go away with it.
struct Window(Child, PathBuf, Arc<AtomicBool>);

impl Drop for Window {
    fn drop(&mut self) {
        self.2.store(true, Ordering::Relaxed);
        let _ = self.0.kill();
        let _ = self.0.wait();
        let _ = std::fs::remove_dir_all(&self.1);
    }
}

/// Compiles it under this name, opens it, brings it to the front by its title and looks.
fn open(name: &str, title: &str) -> (Window, Reader, Look) {
    open_at(name, title, &["60"])
}

/// The compiler that comes with Windows makes the program, in this folder.
fn build(folder: &Path, name: &str) -> PathBuf {
    let program = folder.join(format!("{name}.exe"));
    let windows = PathBuf::from(std::env::var_os("WINDIR").expect("the folder of Windows"));
    let mut compiler = Command::new(windows.join(r"Microsoft.NET\Framework64\v4.0.30319\csc.exe"));
    let mut out = std::ffi::OsString::from("/out:");
    out.push(&program);
    // Only with the bars of Windows: what comes after another one is an option for this compiler.
    let source = Path::new(env!("CARGO_MANIFEST_DIR")).join("tests").join("caderno.cs");
    let made = compiler.args(["/nologo", "/target:winexe", "/codepage:65001"]).arg(out).arg(source).output().expect("the compiler");
    assert!(made.status.success(), "{}", String::from_utf8_lossy(&made.stdout));
    program
}

/// The same, this far from the left of the screen, and with no password when there is one more word.
fn open_at(name: &str, title: &str, more: &[&str]) -> (Window, Reader, Look) {
    open_with(name, title, more, "Fixar")
}

fn open_with(name: &str, title: &str, more: &[&str], has: &str) -> (Window, Reader, Look) {
    let folder = std::env::temp_dir().join(format!("boxbox-{name}-{}", std::process::id()));
    std::fs::create_dir_all(&folder).expect("a folder");
    let program = build(&folder, name);
    // A test that stops for ever says where, by the last line it wrote, and lets the others run.
    let child = Command::new(&program).arg(title).args(more).spawn().expect("the window opens");
    let number = child.id().to_string();
    let over = Arc::new(AtomicBool::new(false));
    let known = Arc::clone(&over);
    std::thread::spawn(move || {
        sleep(Duration::from_secs(100));
        if known.load(Ordering::Relaxed) {
            return;
        }
        println!("\nparou: passou de 100 segundos");
        let _ = Command::new("taskkill.exe").args(["/f", "/pid", &number]).output();
        std::process::exit(9);
    });
    let window = Window(child, folder, over);
    let mut screen = Reader::new("", &Stop::default()).acting();
    let (from, mut last) = (Instant::now(), String::new());
    while from.elapsed() < Duration::from_secs(60) {
        last = match screen.front(title) {
            Ok(()) => match screen.look() {
                Ok(look) if look.sight.title == title && look.sight.spots.iter().any(|s| s.name == has) => return (window, screen, look),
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
    println!("espera por “{text}”");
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
    println!("o clique voltou em {:?}", from.elapsed());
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

#[test]
#[ignore = "opens a window and uses it"]
fn drags_hovers_and_copies() {
    let (_window, mut screen, seen) = open("caderno", "Caderno da Ana");
    assert_eq!(screen.drag(at(&seen, "texto", "Peça"), at(&seen, "texto", "Caixa")), Ok(()));
    let now = until(&mut screen, "Guardou");

    // The window has a password, so there is neither a picture of it nor a point in it.
    assert!(matches!(screen.stroke(now.turn, &[(90, 90), (99, 90)]), Err(Lost::Broken(_))) && matches!(screen.shot(now.turn), Err(Lost::Broken(_))));

    let now = screen.look().expect("a look");
    assert_eq!(screen.hover(at(&now, "botão", "Dica")), Ok(()));
    let now = until(&mut screen, "Passou");

    let before = screen.clips();
    assert_eq!(screen.click(at(&now, "campo", "Nome"), Click::Once), Ok(()));
    let now = screen.look().expect("a look");
    assert_eq!((screen.tap(now.turn, &["ctrl", "a"]), screen.tap(now.turn, &["ctrl", "c"])), (Ok(true), Ok(true)));
    sleep(Duration::from_millis(300));
    assert_eq!(screen.clip().as_deref(), Some("Leo"));
    assert!(before.is_some() && screen.clips() != before);
}

#[test]
#[ignore = "opens a window and uses it"]
fn the_picture_is_of_the_window_and_is_drawn_on() {
    let (_window, mut screen, now) = open_at("caderno", "Caderno da Ana", &["60", "aberto"]);
    let shot = screen.shot(now.turn).expect("a picture");
    assert_eq!((shot.area, now.sight.sides.len()), (Some(now.sight.place), 0));
    let size = |at: usize| i32::from_be_bytes(shot.png[at..at + 4].try_into().expect("a number"));
    assert_eq!((size(16), size(20)), (now.sight.place.w, now.sight.place.h));
    // More than one color: the window drew itself.
    assert!(shot.png.len() > 2000, "{}", shot.png.len());

    // Between the last button and the edge there is only the window itself.
    let button = find(&now, "botão", "Perguntar").1.place;
    let line: Vec<(i32, i32)> = (0..20).map(|i| (button.x + button.w + 20 + i * 5, button.y + button.h / 2)).collect();
    assert_eq!(screen.stroke(now.turn, &line), Ok(()));
    until(&mut screen, "Traçou");
}

#[test]
#[ignore = "opens windows and uses them"]
fn works_in_the_window_beside() {
    let (_page, _, _) = open_at("revista", "Revista do Leo", &["560"]);
    let (_window, screen, _) = open_at("caderno", "Caderno da Ana", &["20"]);
    let mut screen = screen.about("some na revista e no caderno");
    let now = screen.look().expect("a look");
    let told = list(&now.sight, 6000);
    let side = now.sight.sides.iter().position(|s| s.title == "Revista do Leo").unwrap_or_else(|| panic!("{told}"));
    let before = now.sight.spots.len() + now.sight.sides[..side].iter().map(|s| s.spots.len()).sum::<usize>();
    let sum = now.sight.sides[side].spots.iter().position(|s| s.name == "Somar").unwrap_or_else(|| panic!("{told}"));
    assert_eq!(screen.click(Place { turn: now.turn, index: before + sum }, Click::Once), Ok(()));
    assert_eq!(until(&mut screen, "Somas: 1").sight.title, "Revista do Leo");
}

/// A shortcut on the desktop, that is what a program that was only unpacked has.
#[test]
#[ignore = "opens a window and uses it"]
fn opens_by_the_name() {
    let folder = std::env::temp_dir().join(format!("boxbox-atalho-{}", std::process::id()));
    std::fs::create_dir_all(&folder).expect("a folder");
    let program = build(&folder, "luatorta");
    let make = "$at = [Environment]::GetFolderPath('Desktop') + '\\Lua Torta.lnk'; $s = (New-Object -ComObject WScript.Shell).CreateShortcut($at); $s.TargetPath = $env:TESTE; $s.Save(); [Console]::Out.Write($at)";
    let made = Command::new("powershell.exe").args(["-NoProfile", "-NonInteractive", "-Command", make]).env("TESTE", &program).output().expect("PowerShell");
    assert!(made.status.success(), "{}", String::from_utf8_lossy(&made.stderr));
    let shortcut = PathBuf::from(String::from_utf8_lossy(&made.stdout).trim());
    let mut screen = Reader::new("", &Stop::default()).acting();
    let (names, browser) = screen.installed();
    println!("programas: {}, navegador: {browser:?}", names.len());
    let opened = screen.open("minha lua torta");
    let look = screen.look();
    let _ = std::fs::remove_file(shortcut);
    let _ = Command::new("taskkill.exe").args(["/f", "/im", "luatorta.exe"]).output();
    let _ = std::fs::remove_dir_all(folder);
    assert!(names.iter().any(|n| n == "Lua Torta"));
    assert_eq!((opened, look.expect("a look").sight.title.as_str()), (Ok(()), "Lua Torta"));
    assert!(matches!(screen.open("prompt de comando"), Err(Lost::Broken(_))) && matches!(screen.open("ms-settings:privacy"), Err(Lost::Broken(_))));
}

/// One of the menus that Windows itself draws, whose command opens a box: it is not waited for, and the work goes on in the box.
#[test]
#[ignore = "opens a window and uses it"]
fn an_old_menu_that_opens_a_box_does_not_hold_anybody() {
    let (_window, mut screen, seen) = open_at("caderno", "Caderno da Ana", &["60", "menu"]);
    println!("{}", list(&seen.sight, 6000));
    let named = |look: &Look, name: &str| {
        let index = look.sight.spots.iter().position(|s| s.name == name && s.kind == "menu").unwrap_or_else(|| panic!("“{name}” is not in {}", list(&look.sight, 6000)));
        Place { turn: look.turn, index }
    };
    assert_eq!(screen.click(named(&seen, "Opções"), Click::Once), Ok(()));
    let now = until(&mut screen, "Girar");
    let from = Instant::now();
    assert_eq!(screen.click(named(&now, "Girar"), Click::Once), Ok(()));
    println!("o clique voltou em {:?}", from.elapsed());
    let now = until(&mut screen, "Girar mesmo?");
    println!("a caixa foi lida em {:?}", from.elapsed());
    assert!(from.elapsed() < Duration::from_secs(5), "{:?}", from.elapsed());
    assert_eq!(screen.click(at(&now, "botão", "Gira"), Click::Once), Ok(()));
    until(&mut screen, "Girou");
}

/// Out of a folder and into another program, by the way that Windows itself has for it.
#[test]
#[ignore = "opens windows and uses them"]
fn drags_out_of_a_folder_into_another_program() {
    let (_into, _, _) = open_at("gaveta", "Gaveta do Leo", &["520", "gaveta"]);
    let (_folder, screen, _) = open_at("explorer", "Pasta da Ana", &["10", "pasta"]);
    let mut screen = screen.about("leva a peça da pasta para a gaveta do Leo");
    let now = screen.look().expect("a look");
    let told = list(&now.sight, 6000);
    let side = now.sight.sides.iter().position(|s| s.title == "Gaveta do Leo").unwrap_or_else(|| panic!("{told}"));
    let before = now.sight.spots.len() + now.sight.sides[..side].iter().map(|s| s.spots.len()).sum::<usize>();
    let case = now.sight.sides[side].spots.iter().position(|s| s.name == "Caixa").unwrap_or_else(|| panic!("{told}"));
    assert_eq!(screen.drag(at(&now, "texto", "Peça"), Place { turn: now.turn, index: before + case }), Ok(()), "{told}");
    until(&mut screen, "Peça levada");
    // What was read of the window beside is good for some seconds, and the program may take a moment to say what it got.
    let from = Instant::now();
    while !screen.look().expect("a look").sight.sides.iter().any(|s| s.spots.iter().any(|x| x.name == "Recebeu bilhete")) {
        assert!(from.elapsed() < Duration::from_secs(10), "{:?}", screen.look().map(|l| l.sight.sides));
        sleep(Duration::from_millis(200));
    }
}

/// From what the person asked to the proof on the screen, with the question before something is sent.
#[test]
#[ignore = "opens a window and uses it"]
fn a_whole_request_with_an_ai_of_this_computer() {
    let (_window, mut screen, _) = open_with("conversa", "Conversa com a Ana", &["60", "conversa"], "Enviar");
    let script = Script { steps: &[("escrever", "Mensagem", "chego já"), ("clicar", "Enviar", "")], says: "Mensagem enviada para a Ana", proof: "texto Enviada agora" };
    let done = whole(None, "manda \"chego já\" para a Ana", script);
    assert!(done.end.good && done.end.says.to_lowercase().contains("enviada"), "{:?}\n{}", done.end, done.trail);
    assert!(done.asked.len() == 1 && done.asked[0].contains("Enviar"), "{:?}", done.asked);
    until(&mut screen, "chego já");
}
