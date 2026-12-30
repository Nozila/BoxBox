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
