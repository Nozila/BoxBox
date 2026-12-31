//! What is closed on the disk, against what is not of this program: the files of the C#, the keyring of the system, and the program
//! itself in a folder of its own.
use boxbox_linha::book::Book;
use boxbox_linha::chest;
#[cfg(unix)]
use boxbox_linha::keys::{Keys, Ring, CHEST};
use boxbox_linha::store;
use std::path::{Path, PathBuf};
use std::process::{Command, Output, Stdio};

fn folder(name: &str) -> PathBuf {
    let f = std::env::temp_dir().join(format!("boxbox-cofre-de-verdade-{name}-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&f);
    std::fs::create_dir_all(&f).and_then(|()| std::fs::write(f.join("idioma.txt"), "pt")).expect("a folder");
    f
}

fn says(folder: &Path, what: &str, key: Option<&str>) -> Output {
    let mut c = Command::new(env!("CARGO_BIN_EXE_boxbox-linha"));
    c.args(["conversa", what]).env("BOXBOX_PASTA", folder).env_remove("BOXBOX_MOTOR_PORTA").env_remove("BOXBOX_CHAVE_COFRE").stdin(Stdio::null());
    if let Some(k) = key {
        c.env("BOXBOX_CHAVE_COFRE", k);
    }
    c.output().expect("it runs")
}

fn text(b: &[u8]) -> String {
    String::from_utf8_lossy(b).trim_end().to_owned()
}

fn open_words(file: &Path) -> bool {
    std::fs::read(file).expect("it is there").windows(5).any(|w| w == b"horta")
}

/// An invented key, given by who opens the program.
#[test]
fn the_conversation_is_closed_and_the_next_one_opens_it() {
    let folder = folder("chave");
    let (key, other) = (Some("AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0eHyA="), Some("ICEiIyQlJicoKSorLC0uLzAxMjM0NTY3ODk6Ozw9Pj8="));
    let file = folder.join("conversa.json");
    // One from before, in plain words.
    std::fs::write(&file, r#"{"Notes":[{"Text":"Regar a horta","Time":"2026-01-01 08:00:00"}]}"#).expect("written");
    assert_eq!(text(&says(&folder, "anota podar a horta", key).stdout), "Anotado: podar a horta.");
    assert!(chest::closed(&file) && !open_words(&file));
    let out = says(&folder, "minhas notas", key);
    assert!(text(&out.stdout).contains("Regar a horta") && text(&out.stdout).contains("Podar a horta") && !text(&out.stderr).contains("texto comum"));
    // With another key nothing is written over it. On Windows it is Windows that has the key.
    if cfg!(unix) {
        let was = std::fs::read(&file).expect("there");
        assert!(!text(&says(&folder, "anota outra", other).stdout).starts_with("Anotado"));
        assert_eq!(std::fs::read(&file).expect("there"), was);
    }
    let _ = std::fs::remove_dir_all(folder);
}

/// Closed, or said. There is no third.
#[test]
#[cfg(target_os = "linux")]
fn plain_words_are_never_kept_in_silence() {
    let folder = folder("texto");
    let mut c = Command::new(env!("CARGO_BIN_EXE_boxbox-linha"));
    // A home of its own and no bus: whoever has a keyring does not get a key made by a test.
    c.args(["conversa", "anota regar a horta"]).env("BOXBOX_PASTA", &folder).env("HOME", &folder).env("XDG_DATA_HOME", &folder).env("DBUS_SESSION_BUS_ADDRESS", "unix:path=/nada").env_remove("XDG_RUNTIME_DIR").env_remove("BOXBOX_CHAVE_COFRE").stdin(Stdio::null());
    let out = c.output().expect("it runs");
    assert_eq!(text(&out.stdout), "Anotado: regar a horta.");
    assert!(open_words(&folder.join("conversa.json")) && text(&out.stderr).contains("fica em texto comum"), "{}", text(&out.stderr));
    let _ = std::fs::remove_dir_all(folder);
}

/// The Secret Service of Linux and the Keychain of the Mac, the real ones, with a key that is made and taken away here.
#[test]
#[cfg(unix)]
#[ignore = "it writes in the keyring of this computer"]
fn the_system_keeps_the_key() {
    let ring = Ring::here();
    assert!(ring.get(CHEST).is_none(), "there is one already, and it is not of this test");
    // Whether it is kept at all, before the program asks for it.
    let try_ = boxbox_linha::keys::Key::new("inventada-1234==");
    println!("guardar: {:?}, ler igual: {}", ring.put(CHEST, try_.as_ref()), ring.get(CHEST) == try_);
    let _ = ring.put(CHEST, None);
    let folder = folder("sistema");
    let first = says(&folder, "anota regar a horta", None);
    let (file, made) = (folder.join("conversa.json"), ring.get(CHEST).is_some());
    let next = says(&folder, "minhas notas", None);
    let _ = ring.put(CHEST, None);
    let mark = boxbox_linha::home::file().expect("a home").with_file_name("cofre-linha.txt");
    let marked = mark.exists();
    // Without the key: it is not written over, and no other one is made.
    let was = std::fs::read(&file).expect("there");
    let lost = says(&folder, "anota outra coisa", None);
    let same = std::fs::read(&file).expect("there") == was && ring.get(CHEST).is_none();
    let _ = std::fs::remove_file(mark);
    println!("{}\n{}\n{}", text(&first.stderr), text(&next.stdout), text(&lost.stdout) + &text(&lost.stderr));
    assert!(made && marked && chest::is(&was) && text(&next.stdout).contains("Regar a horta") && same);
    assert!(!text(&lost.stdout).starts_with("Anotado"));
    let _ = std::fs::remove_dir_all(folder);
}

/// rust.yml: the C# closed what is in this folder, and opens what is left here.
#[test]
#[ignore = "it needs the files that the C# wrote"]
fn what_the_csharp_closed_opens_here_and_back() {
    let folder = PathBuf::from(std::env::var_os("BOXBOX_PROVA_COFRE").expect("the folder"));
    let (book, home) = (Book::at(&folder), folder.join("casa.json"));
    for f in ["conversa.json", "conversa.json.copia", "casa.json"] {
        assert!(chest::closed(&folder.join(f)), "{f}");
    }
    assert_eq!(store::text(&home).expect("it opens"), r#"{"Address":"http://127.0.0.1:1","Nome":"Horta da Ana, às 7h"}"#);
    let old: Vec<String> = book.old().iter().map(|l| l.text("Text")).collect();
    assert_eq!(old, ["antiga 1, às 7h", "antiga 2", "de uma versão antiga", "antiga 3"]);
    let now = boxbox_linha::home::now();
    let said = book.edit(|d| boxbox_agente::chat::rules("anota podar a couve", d, now, &Vec::new)).expect("it is written");
    assert_eq!(said.as_deref(), Some("Anotado: podar a couve."));
    // Enough talk for the first lines to go to the other file.
    let how = || boxbox_agente::diary::How { quick: true, ..Default::default() };
    for i in 0..50 {
        book.edit(|d| (d.heard(true, &format!("pergunta {i}"), now.plus(i * 60), &how()), d.heard(false, &format!("resposta {i}"), now.plus(i * 60), &how()))).expect("it is written");
    }
    assert!(book.old().len() > 10);
    // What the C# wrote does not go twice when it comes again from here.
    let mut d = boxbox_agente::diary::Diary::default();
    d.fallen = book.old();
    let many = d.fallen.len();
    book.edit(|now| now.fallen = d.fallen).expect("it is written");
    assert_eq!(book.old().len(), many);
    store::put(&home, r#"{"Address":"http://127.0.0.1:2","Nome":"Feito aqui, às 8h"}"#.as_bytes(), true).expect("it is written");
}
