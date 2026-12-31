//! The conversation as the person uses it: the program itself, in a folder of its own, and a reminder that rings at the real time.
use std::io::{BufRead, BufReader, Read, Write};
use std::path::{Path, PathBuf};
use std::process::{Child, Command, Stdio};
use std::sync::mpsc::{channel, Receiver};
use std::time::{Duration, Instant};

/// The key of what is closed on the disk: invented, so that no test asks the keyring of this computer for one.
const KEY: &str = "AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0eHyA=";

fn folder(name: &str) -> PathBuf {
    let f = std::env::temp_dir().join(format!("boxbox-de-verdade-{name}-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&f);
    // The language of the system is not the same in every machine.
    std::fs::create_dir_all(&f).and_then(|()| std::fs::write(f.join("idioma.txt"), "pt")).expect("a folder");
    f
}

fn program(folder: &Path, args: &[&str]) -> Command {
    let mut c = Command::new(env!("CARGO_BIN_EXE_boxbox-linha"));
    c.args(args).env("BOXBOX_PASTA", folder).env("BOXBOX_CHAVE_COFRE", KEY).env_remove("BOXBOX_MOTOR_PORTA").stdin(Stdio::null());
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
    child.args(["avisa", "--sozinho"]).arg(&folder).env("HOME", &folder).env("BOXBOX_CHAVE_COFRE", KEY).env_remove("XDG_CONFIG_HOME").stdin(Stdio::null()).stdout(Stdio::piped());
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

/// An engine that answers each question with what `says` gives for it. It ends with the test.
fn engine(says: impl Fn(&str) -> &'static str + Send + 'static) -> (u16, std::sync::Arc<std::sync::atomic::AtomicUsize>) {
    let ear = std::net::TcpListener::bind("127.0.0.1:0").expect("a port");
    let (port, asked) = (ear.local_addr().expect("its address").port(), std::sync::Arc::new(std::sync::atomic::AtomicUsize::new(0)));
    let count = asked.clone();
    std::thread::spawn(move || {
        for mut s in ear.incoming().map_while(Result::ok) {
            let (mut all, mut part) = (Vec::new(), [0; 8192]);
            let whole = |all: &[u8]| {
                let at = all.windows(4).position(|w| w == b"\r\n\r\n")?;
                let head = String::from_utf8_lossy(&all[..at]).to_lowercase();
                let size: usize = head.lines().find_map(|l| l.strip_prefix("content-length:"))?.trim().parse().ok()?;
                (all.len() >= at + 4 + size).then(|| String::from_utf8_lossy(&all[at + 4..]).into_owned())
            };
            let body = loop {
                match s.read(&mut part) {
                    Ok(n @ 1..) => all.extend_from_slice(&part[..n]),
                    _ => break None,
                }
                if let Some(b) = whole(&all) {
                    break Some(b);
                }
            };
            let Some(body) = body else { continue };
            count.fetch_add(1, std::sync::atomic::Ordering::SeqCst);
            let said = format!("{{\"choices\":[{{\"message\":{{\"content\":\"{}\"}}}}],\"usage\":{{\"prompt_tokens\":9,\"completion_tokens\":9}}}}", says(&body));
            let _ = s.write_all(format!("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{said}", said.len()).as_bytes());
        }
    });
    (port, asked)
}

/// The first of the line was made to use the screen, and writes nonsense when it talks. The next one takes the conversation, and why is told.
#[test]
fn who_talks_badly_gives_its_place() {
    let folder = folder("fala");
    let (screen, asked) = engine(|_| "assim, em geral,, em geral, em geral, a luz, em geral, travel, citation needed, em geral, em5");
    let (talks, _) = engine(|b| if b.contains("Austrália") { "A capital é Canberra, e o Brasil tem 26 estados." } else if b.contains("Nino") { "O gato se chama Nino." } else if b.contains("depois de quinta-feira") { "Sexta-feira." } else { "A luz do sol se espalha no ar, e a parte azul se espalha mais por 10 minutos." });
    let own = folder.join("dados");
    let data = if cfg!(windows) { own.join("Box Box") } else if cfg!(target_os = "macos") { own.join("Library/Application Support/Box Box") } else { own.join("boxbox") };
    std::fs::create_dir_all(&data).expect("a folder");
    std::fs::write(data.join("ia.json"), format!("{{\"Use\":\"own\",\"Next\":[{{\"Maker\":\"other\",\"Model\":\"fala:4b\"}}],\"Address\":\"http://127.0.0.1:{talks}/v1\"}}")).expect("written");
    let run = |args: &[&str]| {
        let mut c = program(&folder, args);
        c.env("BOXBOX_MOTOR_PORTA", screen.to_string()).env("BOXBOX_MOTOR_MODELO", "tela:4b").env("BOXBOX_MOTOR_COM_JOGO", "sim").env("APPDATA", &own).env("HOME", &own).env("XDG_DATA_HOME", &own);
        let out = c.output().expect("it runs");
        (String::from_utf8_lossy(&out.stdout).trim_end().replace('\r', ""), String::from_utf8_lossy(&out.stderr).into_owned())
    };
    let calls = || asked.load(std::sync::atomic::Ordering::SeqCst);
    let (says, beside) = run(&["conversa", "por que o céu é azul?"]);
    assert!(says.starts_with("A luz do sol") && beside.contains("a resposta dela não fazia sentido") && calls() == 1, "{says}\n{beside}");
    let (says, beside) = run(&["ia", "medir"]);
    assert!(says.starts_with("tela:4b: acertou 0 de 6 perguntas.") || says.contains("acertou 0 de 6 perguntas."), "{says}\n{beside}");
    assert!(says.contains("fala:4b: acertou ") && calls() == 7, "{says} {}", calls());
    let (says, beside) = run(&["conversa", "por que o mar é salgado?"]);
    assert!(!says.contains("em geral") && beside.contains("conversa mal, acertou 0 de 6 perguntas") && calls() == 7, "{says}\n{beside}");
    assert!(run(&["ia"]).0.contains("Na conversa, acertou 0 de 6 perguntas do teste."));
    let _ = std::fs::remove_dir_all(folder);
}

/// A program that only opens commands: one message per line, with the key it was given, for as long as Box Box is there.
#[test]
fn another_program_comes_in_by_a_command() {
    let folder = folder("comando");
    let out = program(&folder, &["visita", "ligar"]).output().expect("it runs");
    let shown = String::from_utf8_lossy(&out.stdout).into_owned();
    let key = shown.split_once("\"BOXBOX_CHAVE\": \"").and_then(|s| s.1.split_once('"')).map(|s| s.0.to_owned()).unwrap_or_else(|| panic!("{shown}"));
    let ask = |key: &str| {
        let mut child = Open(program(&folder, &["visita", "stdio"]).env("BOXBOX_CHAVE", key).stdin(Stdio::piped()).stdout(Stdio::piped()).stderr(Stdio::null()).spawn().expect("it runs"));
        let mut to = child.0.stdin.take().expect("its keyboard");
        to.write_all(b"{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}\n{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/list\"}\n").expect("written");
        let mut line = String::new();
        let mut lines = BufReader::new(child.0.stdout.take().expect("its words"));
        lines.read_line(&mut line).expect("text");
        (child, to, line)
    };
    // Box Box is not there yet.
    assert!(ask(&key).2.contains("não respondeu"));
    let door = Open(program(&folder, &["visita", "abrir"]).stdout(Stdio::null()).spawn().expect("it runs"));
    let from = Instant::now();
    let (mut child, _to) = loop {
        let (child, to, line) = ask(&key);
        if line.trim_end() == "{\"jsonrpc\":\"2.0\",\"id\":5,\"result\":{\"tools\":[]}}" {
            break (child, to);
        }
        assert!(from.elapsed() < Duration::from_secs(60), "{line}");
        std::thread::sleep(Duration::from_millis(300));
    };
    let refused = ask("outra").2;
    assert!(refused.contains("\"id\":5") && refused.contains("-32000") && refused.contains("não serve") && !refused.contains(&key), "{refused}");
    drop(door);
    let from = Instant::now();
    while child.0.try_wait().expect("it is there").is_none() {
        assert!(from.elapsed() < Duration::from_secs(30), "it did not end");
        std::thread::sleep(Duration::from_millis(100));
    }
    let _ = std::fs::remove_dir_all(folder);
}
