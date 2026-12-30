//! The child of the tests of `process`. The first argument says what it does.
use std::fs::OpenOptions;
use std::io::{self, Read, Write};
use std::process::{Command, Stdio};
use std::sync::atomic::AtomicBool;
use std::thread::sleep;
use std::time::Duration;

const LONG: Duration = Duration::from_secs(60);

/// Writes one more letter every now and then: while the file grows, somebody is alive.
fn beat(file: &str) {
    for _ in 0..3000 {
        if let Ok(mut f) = OpenOptions::new().create(true).append(true).open(file) {
            let _ = f.write_all(b"x");
        }
        sleep(Duration::from_millis(20));
    }
}

fn beating(file: &str) {
    while std::fs::metadata(file).map_or(0, |m| m.len()) == 0 {
        sleep(Duration::from_millis(5));
    }
}

// The grandchild is left on purpose.
#[allow(clippy::zombie_processes)]
fn main() {
    let args: Vec<String> = std::env::args().collect();
    let arg = |i: usize| args.get(i).map_or("", String::as_str);
    match arg(1) {
        "eco" => {
            let mut all = Vec::new();
            let _ = io::stdin().read_to_end(&mut all);
            let _ = io::stdout().write_all(&all);
            eprint!("recebi {}", all.len());
            std::process::exit(7);
        }
        "ambiente" => std::env::vars_os().for_each(|(name, _)| println!("{}", name.to_string_lossy())),
        "grita" => while io::stdout().write_all(&[b'a'; 4096]).is_ok() {},
        "escreve" => {
            let _ = io::stdout().write_all(&vec![b'a'; arg(2).parse().unwrap_or(0)]);
        }
        // Answers line by line, and complains of each one.
        "repete" => {
            for l in io::stdin().lines().map_while(Result::ok) {
                eprintln!("ouvi {l}");
                if l == "longa" {
                    println!("{}", "z".repeat(5000));
                }
                println!("eco {l}");
                let _ = io::stdout().flush();
                if l == "chega" {
                    break;
                }
            }
        }
        "dorme" => {
            print!("antes");
            let _ = io::stdout().flush();
            sleep(LONG);
        }
        "bate" => beat(arg(2)),
        // Has a child of its own, sees that it is alive, and then stays ("fica") or goes ("sai").
        "neto" => {
            let me = std::env::current_exe().expect("my own path");
            let grandchild = Command::new(me).args(["bate", arg(2)]).stdin(Stdio::null()).spawn();
            drop(grandchild.expect("a grandchild"));
            beating(arg(2));
            if arg(3) == "fica" {
                sleep(LONG);
            }
        }
        // Holds a child the way Box Box does, and is killed from outside.
        "dono" => {
            let me = std::env::current_exe().expect("my own path");
            let order = boxbox_sistema::process::Order::new(me).arg("bate").arg(arg(2));
            let _ = boxbox_sistema::process::run(&order, &AtomicBool::new(false));
        }
        other => panic!("nobody does {other}"),
    }
}
