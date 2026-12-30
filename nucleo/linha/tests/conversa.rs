//! The conversation as the person uses it: the program itself, in a folder of its own, and a reminder that rings at the real time.
use std::io::{BufRead, BufReader, Read, Write};
use std::path::{Path, PathBuf};
use std::process::{Child, Command, Stdio};
use std::sync::mpsc::{channel, Receiver};
use std::time::{Duration, Instant};

fn folder(name: &str) -> PathBuf {
    let f = std::env::temp_dir().join(format!("boxbox-de-verdade-{name}-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&f);
    // The language of the system is not the same in every machine.
    std::fs::create_dir_all(&f).and_then(|()| std::fs::write(f.join("idioma.txt"), "pt")).expect("a folder");
    f
}

fn program(folder: &Path, args: &[&str]) -> Command {
    let mut c = Command::new(env!("CARGO_BIN_EXE_boxbox-linha"));
    c.args(args).env("BOXBOX_PASTA", folder).env_remove("BOXBOX_MOTOR_PORTA").stdin(Stdio::null());
    c
}

fn says(folder: &Path, what: &str) -> String {
    let out = program(folder, &["conversa", what]).output().expect("it runs");
    assert!(out.status.success(), "{}", String::from_utf8_lossy(&out.stderr));
    String::from_utf8(out.stdout).expect("text").trim_end().to_owned()
}

/// Ends with the test, whatever happens.
struct Open(Child);

impl Drop for Open {
    fn drop(&mut self) {
        let _ = self.0.kill();
        let _ = self.0.wait();
    }
}

fn watch(folder: &Path) -> (Open, Receiver<(Instant, String)>) {
    let mut child = program(folder, &["avisa"]).stdout(Stdio::piped()).spawn().expect("it runs");
    let (send, lines) = channel();
    let out = child.stdout.take().expect("its words");
    std::thread::spawn(move || BufReader::new(out).lines().map_while(Result::ok).for_each(|l| drop(send.send((Instant::now(), l)))));
    (Open(child), lines)
}

fn until(lines: &Receiver<(Instant, String)>, what: &str) -> Instant {
    loop {
        let (at, line) = lines.recv_timeout(Duration::from_secs(60)).unwrap_or_else(|_| panic!("“{what}” was not said"));
        println!("{line}");
        if line.contains(what) {
            return at;
        }
    }
}

#[test]
fn each_time_it_remembers() {
    let folder = folder("memoria");
    assert_eq!(says(&folder, "põe café e pão na lista"), "Coloquei café e pão na lista.");
    assert_eq!(says(&folder, "tira o café da lista"), "Risquei café. Falta 1 item.");
    assert_eq!(says(&folder, "gastei 12,50 na padaria"), "Anotei R$ 12,50, Padaria. No mês: R$ 12,50.");
    assert_eq!(says(&folder, "repete"), "Anotei R$ 12,50, Padaria. No mês: R$ 12,50.");
    // Many at once, without a keyboard.
    let mut child = program(&folder, &["conversa"]).stdin(Stdio::piped()).stdout(Stdio::piped()).spawn().expect("it runs");
    child.stdin.take().expect("its keyboard").write_all("anota regar o tomate\n\nminhas notas\nquanto é 15% de 340\n".as_bytes()).expect("written");
    let mut out = String::new();
    child.stdout.take().expect("its words").read_to_string(&mut out).expect("text");
    assert!(child.wait().expect("it ends").success());
    assert_eq!(out.replace('\r', ""), "Anotado: regar o tomate.\nSuas notas:\n• Regar o tomate\n15% de 340 = 51\n");
    let _ = std::fs::remove_dir_all(folder);
}

#[test]
fn a_reminder_rings_at_its_time() {
    let folder = folder("aviso");
    let (_watch, lines) = watch(&folder);
    until(&lines, "Nada marcado por enquanto");
    let other = program(&folder, &["avisa"]).output().expect("it runs");
    assert!(!other.status.success() && String::from_utf8_lossy(&other.stderr).contains("já estão ligados"));
    // Marked by another one while this one is already waiting.
    let before = Instant::now();
    assert!(says(&folder, "timer do arroz de 6 segundos").starts_with("Timer de 6 segundos (arroz)"));
    let after = Instant::now();
    until(&lines, "O próximo é hoje");
    let at = until(&lines, "Acabou o tempo: Arroz.");
    // The hour is kept in whole seconds, and in Windows the program with the window goes first.
    let grace = if cfg!(windows) { 3 } else { 0 };
    assert!(at - before >= Duration::from_secs(5 + grace), "{:?}", at - before);
    assert!(at.saturating_duration_since(after) <= Duration::from_secs(8 + grace), "{:?}", at.saturating_duration_since(after));
    assert_eq!(says(&folder, "meus lembretes"), "Nada marcado.");
    assert_eq!(says(&folder, "soneca de 1 hora"), "Adiei para daqui a 1 hora.");
    let _ = std::fs::remove_dir_all(folder);
}

/// What opens by itself ends when the person took it off: the file is gone, and nothing is left working in the background.
#[cfg(unix)]
#[test]
fn what_opens_by_itself_lives_while_its_file_does() {
    let folder = folder("sozinho");
    let file = folder.join(if cfg!(target_os = "macos") { "Library/LaunchAgents/com.boxbox.avisa.plist" } else { ".config/autostart/boxbox-avisa.desktop" });
    std::fs::create_dir_all(file.parent().expect("a folder")).and_then(|()| std::fs::write(&file, "Box Box, avisos")).expect("written");
    let mut child = Command::new(env!("CARGO_BIN_EXE_boxbox-linha"));
    child.args(["avisa", "--sozinho"]).arg(&folder).env("HOME", &folder).env_remove("XDG_CONFIG_HOME").stdin(Stdio::null()).stdout(Stdio::piped());
    let mut child = Open(child.spawn().expect("it runs"));
    std::thread::sleep(Duration::from_secs(4));
    assert!(child.0.try_wait().expect("it is there").is_none(), "it goes on while the file is there");
    std::fs::remove_file(&file).expect("it is gone");
    let until = Instant::now() + Duration::from_secs(20);
    while child.0.try_wait().expect("it is there").is_none() {
        assert!(Instant::now() < until, "it did not end");
        std::thread::sleep(Duration::from_millis(100));
    }
    let mut said = String::new();
    child.0.stdout.take().expect("its words").read_to_string(&mut said).expect("text");
    assert_eq!(said, "");
    let _ = std::fs::remove_dir_all(folder);
}

/// Somebody that reads English goes through the commands, also the wrong way, and never meets a sentence in Portuguese.
#[test]
fn in_english_nothing_comes_out_in_portuguese() {
    let folder = folder("ingles");
    std::fs::write(folder.join("idioma.txt"), "en").expect("written");
    let note = folder.join("note.txt");
    std::fs::write(&note, "two eggs").expect("written");
    let note = note.to_string_lossy().into_owned();
    let mut wrong = Vec::new();
    for args in [
        &["--help"][..], &["help"], &["ai"], &["ai", "help"], &["ai", "line"], &["ai", "line", "nobody/x"], &["ai", "key"], &["ai", "key", "nobody"], &["ai", "key", "groq", "remove"], &["ai", "picture", "groq/x", "yes"], &["ai", "ceiling", "groq/x", "many"], &["ai", "ceiling", "groq/x", "1000"], &["ai", "back", "groq"], &["ai", "drawing", "same"], &["ai", "address", "http://1.2.3.4/v1"], &["ai", "what"],
        &["language"], &["language", "klingon"], &["computer"], &["read"], &["read", &note], &["read", "nothing-here.txt"], &["draw"], &["draw", "paint the house blue"], &["draw", "a cat"], &["do"], &["do", "--plan-only"], &["do", "--plan-only", "open the calculator"], &["plan", "open the terminal"], &["plan", "find a nice gift for my aunt"],
        &["chat", "help"], &["chat", "add coffee to the list"], &["chat", "remind me to stretch in 10 minutes"], &["chat", "my recipes"], &["chat", "why is the sky blue?"], &["chat", "every day at 8 remind me to stretch"], &["notify", "maybe"], &["panel", "not an address"], &["dance"],
    ] {
        let out = program(&folder, args).env_remove("BOXBOX_RESERVA_PORTA").output().expect("it runs");
        let said = format!("{}{}", String::from_utf8_lossy(&out.stdout), String::from_utf8_lossy(&out.stderr));
        println!("== {}\n{}", args.join(" "), said.trim_end());
        // The names of the variables are the same in the two languages.
        let bad = |w: &str| w.contains(['ã', 'õ', 'ç', 'á', 'é', 'í', 'ó', 'ú', 'â', 'ê', 'ô']) || matches!(w.to_lowercase().as_str(), "nao" | "uma" | "para" | "com" | "este" | "esse" | "isso" | "pelo" | "diga" | "peça" | "nenhuma" | "nenhum" | "arquivo" | "desta" | "sem" | "ou" | "seu" | "sua");
        let common = |w: &&str| w.is_empty() || w.chars().any(char::is_lowercase);
        if said.trim().is_empty() || said.split(|c: char| !c.is_alphanumeric()).filter(common).any(bad) {
            wrong.push(format!("{}: {}", args.join(" "), said.trim()));
        }
    }
    assert!(wrong.is_empty(), "{}", wrong.join("\n\n"));
    let out = program(&folder, &["plan", "open the calculator"]).output().expect("it runs");
    // The machine of the tests on Linux has no calculator.
    assert!(cfg!(target_os = "linux") || String::from_utf8_lossy(&out.stdout).contains("ask: “open the calculator”"));
    // A recipe, with the words that the answers tell to say.
    std::fs::write(folder.join("conversa.json"), r#"{"Recipes":[{"Title":"Carrot cake","Needs":["3 carrots","A pinch of salt"],"Steps":["Mix it all.","Bake for 1 hour and 20 minutes."]}]}"#).expect("written");
    for (said, back) in [("cook carrot cake", "Step 1 of 2. Mix it all."), ("ingredients", "3 carrots"), ("how much salt", "A pinch of salt."), ("next", "Say \"start the timer\""), ("start the timer", "Timer for 1 hour and 20 minutes"), ("step one", "Step 1 of 2"), ("I finished the recipe", "Recipe finished"), ("my reminders", "carrot cake")] {
        let got = says(&folder, said);
        assert!(got.contains(back), "{said}: {got}");
    }
    let _ = std::fs::remove_dir_all(folder);
}
