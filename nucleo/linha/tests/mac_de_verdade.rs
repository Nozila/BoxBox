//! The real screen of a Mac: a small Cocoa window. It opens windows and uses them, so it runs only in rust.yml:
//! `cargo test -p boxbox-linha --test mac_de_verdade -- --ignored --test-threads=1`.
#![cfg(target_os = "macos")]
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen, Shot};
use boxbox_agente::sight::list;
use boxbox_linha::picture::Picture;
use boxbox_linha::screen::{Reader, HIDDEN, SECRET};
use std::process::{Child, Command};
use std::thread::sleep;
use std::time::{Duration, Instant};

const PROGRAM: &str = concat!(env!("CARGO_MANIFEST_DIR"), "/tests/caderno.js");

struct Window(Child);

impl Drop for Window {
    fn drop(&mut self) {
        let _ = self.0.kill();
        let _ = self.0.wait();
    }
}

/// Opens it, brings it to the front by its title and looks.
fn open(title: &str, kind: &str) -> (Window, Reader, Look) {
    let window = Window(Command::new("/usr/bin/osascript").args(["-l", "JavaScript", PROGRAM, title, kind]).spawn().expect("the window opens"));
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

fn at(look: &Look, name: &str) -> Place {
    let index = look.sight.spots.iter().position(|s| s.name == name);
    Place { turn: look.turn, index: index.unwrap_or_else(|| panic!("“{name}” is not in {}", list(&look.sight, 4000))) }
}

fn fixed(look: &Look) -> Option<&str> {
    look.sight.spots[at(look, "Fixar").index].mark.as_deref()
}

#[test]
#[ignore = "opens a window and uses it"]
fn reads_writes_clicks_and_pictures() {
    let (_window, mut screen, seen) = open("Caderno da Ana", "");
    println!("{}\n{:?}", list(&seen.sight, 4000), seen.sight.place);
    assert!(seen.sight.place.w >= 480 && seen.sight.place.h > 320, "{:?}", seen.sight.place);
    assert_eq!(screen.write(at(&seen, "Nome"), "Lua Torta; $(ls)"), Ok(()));
    assert_eq!((fixed(&seen), screen.click(at(&seen, "Fixar"), Click::Once)), (Some("desmarcada"), Ok(())));
    let now = screen.look().expect("a look");
    assert_eq!((now.sight.spots[at(&now, "Nome").index].value.as_str(), fixed(&now)), ("Lua Torta; $(ls)", Some("marcada")));

    // The same box, by where it is in the picture.
    let p = now.sight.spots[at(&now, "Fixar").index].place;
    assert_eq!(screen.point(now.turn, (p.x + 12, p.y + p.h / 2), Click::Once), Ok(()));
    let now = screen.look().expect("a look");
    assert_eq!(fixed(&now), Some("desmarcada"));

    let from = Instant::now();
    let Shot { png, area } = screen.shot(now.turn).expect("a picture");
    println!("foto: {} bytes em {:?}, {area:?}", png.len(), from.elapsed());
    assert_eq!(area, Some(now.sight.place));
    let picture = Picture::read(&png).expect("a picture");
    let red = picture.rgb.chunks(3).filter(|c| c[0] > 180 && c[1] < 90 && c[2] < 90).count();
    let whole = picture.wide * picture.high;
    // The red square is 440 by 160 of a window that is a little more than 480 by 320.
    assert!(red * 100 > whole * 30 && red * 100 < whole * 55, "{red} of {whole}");
    let near = screen.close(now.turn, &boxbox_agente::near::TILES).expect("the pieces");
    assert!(near.area == area && near.pngs.iter().flatten().count() == 4);
    // Nothing of it stays on the disk.
    let left = std::fs::read_dir(std::env::temp_dir()).expect("the folder").flatten().any(|f| f.file_name().to_string_lossy().starts_with("boxbox-janela-"));
    assert!(!left);
}

#[test]
#[ignore = "opens a window and uses it"]
fn a_window_with_a_password_has_no_picture() {
    let (_window, mut screen, seen) = open("Caderno do Leo", "senha");
    let key = at(&seen, "Chave");
    assert!(seen.sight.spots[key.index].secret && !format!("{seen:?}").contains("segredo-do-leo"));
    assert_eq!(screen.shot(seen.turn), Err(Lost::Broken(HIDDEN.to_owned())));
    assert_eq!(screen.write(key, "outra"), Err(Lost::Broken(SECRET.to_owned())));
    let p = seen.sight.spots[key.index].place;
    assert!(matches!(screen.point(seen.turn, (p.x + 5, p.y + 5), Click::Once), Err(Lost::Broken(_))));
}
