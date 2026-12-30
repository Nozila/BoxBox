//! Runs a command that the person read whole and said yes to: src/Term.cs. As the account of the person and never above it, for two
//! minutes at most, and what it starts ends with it. What ran is written in a file beside the conversation, for the person to look at.
use crate::store;
use boxbox_agente::clock::Moment;
use boxbox_agente::lang::t;
use boxbox_agente::term::{self, End};
use boxbox_agente::tr;
use boxbox_sistema::process::{self, run, Order};
use std::path::{Path, PathBuf};
use std::sync::atomic::AtomicBool;
use std::time::Duration;

/// What ran, and how it ended.
const LOG: &str = "comandos.txt";
/// How big that file may grow before the older half goes.
const MOST: usize = 512 << 10;

/// Where a command runs: the folder that was said, when it is there, or the one of the person. None when this computer does not say it.
pub fn folder(said: &str) -> Option<PathBuf> {
    let home = std::env::home_dir().filter(|h| h.is_absolute() && h.is_dir());
    let said = said.trim().trim_matches('"');
    let said = said.strip_prefix('~').map_or_else(|| PathBuf::from(said), |rest| home.clone().unwrap_or_default().join(rest.trim_start_matches(['/', '\\'])));
    // A folder of another computer would send the name of the person there.
    let far = said.to_string_lossy().starts_with("\\\\") || said.to_string_lossy().starts_with("//");
    Some(said).filter(|f| !far && f.is_absolute() && f.is_dir()).or(home)
}

fn order(command: &str, folder: &Path) -> Order {
    let mut o = if cfg!(windows) {
        let root = std::env::var_os("SystemRoot").map_or_else(|| PathBuf::from(r"C:\Windows"), PathBuf::from);
        let said = format!("[Console]::OutputEncoding=[Text.Encoding]::UTF8\n{command}");
        ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", &said].iter().fold(Order::new(root.join(r"System32\WindowsPowerShell\v1.0\powershell.exe")), |o, a| o.arg(*a))
    } else {
        let shell = ["/bin/bash", "/usr/bin/bash", "/run/current-system/sw/bin/bash"].into_iter().find(|s| Path::new(s).is_file()).unwrap_or("/bin/sh");
        Order::new(shell).arg("-c").arg(command)
    };
    o.folder = Some(folder.to_owned());
    (o.time, o.most) = (Duration::from_secs(term::LIMIT), 200_000);
    // What a program needs to talk to the session of the person. No key goes with them.
    let gives = ["DISPLAY", "WAYLAND_DISPLAY", "XDG_RUNTIME_DIR", "XDG_SESSION_TYPE", "DBUS_SESSION_BUS_ADDRESS"];
    o.gives = gives.iter().filter_map(|n| Some(((*n).into(), std::env::var_os(n)?))).collect();
    o
}

/// Runs it, and says how it ended with what it wrote. `log`: the folder of the conversation.
pub fn go(command: &str, folder: &Path, log: &Path, now: Moment, stop: &AtomicBool) -> String {
    let told = match run(&order(command, folder), stop) {
        Ok(told) => told,
        Err(why) => return tr!("O sistema não conseguiu abrir o terminal: {}", why),
    };
    let end = match told.end {
        process::End::Itself(code) => End::Code(code),
        process::End::Late => End::Late,
        process::End::Loud => End::Loud,
        process::End::Stopped => End::Stopped,
    };
    let both = [told.out, told.err].map(|b| String::from_utf8_lossy(&b).trim_end().to_owned());
    let got = both.iter().filter(|s| !s.is_empty()).map(String::as_str).collect::<Vec<_>>().join("\n");
    let says = term::result(end, &rest(&got));
    let kept = keep(&log.join(LOG), command, folder, now, &says);
    if kept.is_err() { says + &t("\nIsto não ficou anotado na lista de comandos: o disco não deixou.") } else { says }
}

/// Without the signs that only paint a terminal.
fn rest(s: &str) -> String {
    let (mut out, mut l) = (String::new(), s.chars().peekable());
    while let Some(c) = l.next() {
        match c {
            '\u{1b}' if l.peek() == Some(&'[') => {
                l.next();
                for c in l.by_ref() {
                    if ('@'..='~').contains(&c) {
                        break;
                    }
                }
            }
            c if c.is_control() && c != '\n' && c != '\t' => {}
            c => out.push(c),
        }
    }
    out
}

fn keep(file: &Path, command: &str, folder: &Path, now: Moment, says: &str) -> std::io::Result<()> {
    let old = store::load(file)?.unwrap_or_default();
    let mut from = old.len().saturating_sub(MOST);
    if from > 0 {
        from += old[from..].windows(2).position(|w| w == b"\n\n").map_or(0, |i| i + 2);
    }
    let one = format!("{} {}\n{}\n{}\n\n", now.stamp(), folder.display(), command.trim(), says.lines().next().unwrap_or(""));
    store::put(file, &[&old[from..], one.as_bytes()].concat(), false)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_command_runs_where_it_was_said() {
        let at = std::env::temp_dir().join(format!("boxbox-terminal ção {}", std::process::id()));
        let _ = std::fs::remove_dir_all(&at);
        std::fs::create_dir_all(&at).expect("a folder");
        std::fs::write(at.join("nota.txt"), "x").expect("written");
        assert_eq!(folder(&at.to_string_lossy()), Some(at.clone()));
        assert!(folder("nada/disso") == folder("") && folder(r"\\outro\pasta") == folder(""));
        let (now, stop) = (Moment::new(2026, 12, 30, 9, 0).expect("a day"), AtomicBool::new(false));
        let (list, fails) = if cfg!(windows) { ("Get-ChildItem -Name; 'ação'", "exit 3") } else { ("ls; echo ação", "exit 3") };
        let got = go(list, &at, &at, now, &stop);
        assert!(got.starts_with("Pronto.\n\n") && got.contains("nota.txt") && got.contains("ação"), "{got}");
        assert_eq!(go(fails, &at, &at, now, &stop), "Terminou com erro (3). O comando não escreveu nada.");
        let log = std::fs::read_to_string(at.join(LOG)).expect("the list");
        assert!(log.contains("exit 3\nTerminou com erro (3).") && log.contains(list), "{log}");
        stop.store(true, std::sync::atomic::Ordering::Relaxed);
        assert!(go(list, &at, &at, now, &stop).starts_with("Parei."));
        assert_eq!(rest("\u{1b}[31mvermelho\u{1b}[0m\u{7}\n"), "vermelho\n");
        let _ = std::fs::remove_dir_all(at);
    }
}
