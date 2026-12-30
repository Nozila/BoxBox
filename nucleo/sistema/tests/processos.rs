//! With real programs, on each of the systems.
use boxbox_sistema::process::{open, run, End, Kept, Line, Order, Told};
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, Ordering};
use std::thread::sleep;
use std::time::{Duration, Instant};

fn child(what: &str) -> Order {
    Order::new(env!("CARGO_BIN_EXE_filho-de-teste")).arg(what)
}

fn told(order: &Order) -> Told {
    run(order, &AtomicBool::new(false)).expect("it runs")
}

/// A file that does not exist yet.
fn fresh(name: &str) -> PathBuf {
    let file = PathBuf::from(env!("CARGO_TARGET_TMPDIR")).join(format!("{name}-{}", std::process::id()));
    let _ = std::fs::remove_file(&file);
    file
}

fn size(file: &Path) -> u64 {
    std::fs::metadata(file).map_or(0, |m| m.len())
}

/// It was alive, and it is not any more. The first wait is for the system to finish ending it.
fn silent(file: &Path) {
    sleep(Duration::from_millis(300));
    let was = size(file);
    assert!(was > 0, "it never ran");
    sleep(Duration::from_millis(500));
    assert_eq!(size(file), was, "it is still running");
}

#[test]
fn reads_writes_and_ends_with_its_code() {
    let t = told(&Order { input: b"ol\xC3\xA1\n".to_vec(), ..child("eco") });
    assert_eq!(t, Told { end: End::Itself(Some(7)), out: b"ol\xC3\xA1\n".to_vec(), err: b"recebi 5".to_vec() });
}

/// More than fits in a pipe, both ways: whoever writes first and reads later would stop here for ever.
#[test]
fn a_big_input_does_not_hold_it() {
    let t = told(&Order { input: vec![b'z'; 900_000], ..child("eco") });
    assert_eq!((t.end, t.out.len()), (End::Itself(Some(7)), 900_000));
}

#[test]
fn sees_only_the_environment_it_was_given() {
    let t = told(&Order { gives: vec![("BOXBOX_DADO".into(), "1".into())], ..child("ambiente") });
    let names = String::from_utf8(t.out).expect("names");
    let has = |name: &str| names.lines().any(|l| l.eq_ignore_ascii_case(name));
    // Cargo puts this one here, as anybody could put a key.
    assert!(std::env::var_os("CARGO_MANIFEST_DIR").is_some() && !has("CARGO_MANIFEST_DIR"), "{names}");
    assert!(has("BOXBOX_DADO") && has("PATH"), "{names}");
}

#[test]
fn too_much_output_ends_it() {
    let t = told(&Order { most: 10_000, ..child("grita") });
    assert_eq!((t.end, t.out.len()), (End::Loud, 10_000));
}

/// The limit itself is allowed, and one more is not, also when the child ends before it is read.
#[test]
fn the_limit_is_exact() {
    let write = |n: &str| told(&Order { most: 5_000, ..child("escreve").arg(n) });
    let (fits, over) = (write("5000"), write("5001"));
    assert_eq!((fits.end, fits.out.len()), (End::Itself(Some(0)), 5_000));
    assert_eq!((over.end, over.out.len()), (End::Loud, 5_000));
}

#[test]
fn too_long_ends_it_and_keeps_what_it_said() {
    let start = Instant::now();
    let t = told(&Order { time: Duration::from_secs(2), ..child("dorme") });
    assert_eq!((t.end, t.out.as_slice()), (End::Late, b"antes".as_slice()));
    assert!(start.elapsed() < Duration::from_secs(20));
}

#[test]
fn the_stop_button_ends_it() {
    let stop = AtomicBool::new(false);
    let start = Instant::now();
    let t = std::thread::scope(|s| {
        s.spawn(|| {
            sleep(Duration::from_millis(300));
            stop.store(true, Ordering::Relaxed);
        });
        run(&child("dorme"), &stop).expect("it runs")
    });
    assert_eq!(t.end, End::Stopped);
    assert!(start.elapsed() < Duration::from_secs(20));
}

#[test]
fn the_grandchild_goes_with_the_child_that_was_ended() {
    let file = fresh("fica");
    let stop = AtomicBool::new(false);
    let t = std::thread::scope(|s| {
        s.spawn(|| {
            let start = Instant::now();
            while size(&file) == 0 && start.elapsed() < Duration::from_secs(20) {
                sleep(Duration::from_millis(10));
            }
            stop.store(true, Ordering::Relaxed);
        });
        run(&child("neto").arg(&file).arg("fica"), &stop).expect("it runs")
    });
    assert_eq!(t.end, End::Stopped);
    silent(&file);
}

/// It leaves somebody behind with its outputs open, which would also keep us waiting.
#[test]
fn the_grandchild_goes_with_the_child_that_left() {
    let file = fresh("sai");
    let start = Instant::now();
    let t = told(&child("neto").arg(&file).arg("sai"));
    assert_eq!(t.end, End::Itself(Some(0)));
    assert!(start.elapsed() < Duration::from_secs(20));
    silent(&file);
}

/// Only Windows does this by itself. See the start of `process`.
#[cfg(windows)]
#[test]
fn nobody_is_left_when_the_owner_is_killed() {
    let file = fresh("dono");
    let mut owner = std::process::Command::new(env!("CARGO_BIN_EXE_filho-de-teste")).arg("dono").arg(&file).spawn().expect("an owner");
    let start = Instant::now();
    while size(&file) == 0 && start.elapsed() < Duration::from_secs(20) {
        sleep(Duration::from_millis(10));
    }
    owner.kill().expect("it was running");
    owner.wait().expect("it ended");
    silent(&file);
}

#[test]
fn only_a_whole_path_is_run() {
    let e = run(&Order::new("filho-de-teste"), &AtomicBool::new(false)).expect_err("a name is not enough");
    assert_eq!(e.kind(), std::io::ErrorKind::InvalidInput);
    let missing = run(&Order::new(fresh("ninguem")), &AtomicBool::new(false)).expect_err("nothing is there");
    assert_eq!(missing.kind(), std::io::ErrorKind::NotFound);
}

/// What was opened for the person goes on, and what could not begin is known.
#[test]
fn what_is_opened_goes_on() {
    let (program, file) = (Path::new(env!("CARGO_BIN_EXE_filho-de-teste")), fresh("aberto"));
    let over = open(program, &["eco".into()], "BOXBOX_", Duration::from_secs(20)).expect("it opens");
    assert_eq!(over.and_then(|o| o.code()), Some(7));
    let going = open(program, &["bate".into(), file.clone().into()], "BOXBOX_", Duration::from_millis(400)).expect("it opens");
    assert!(going.is_none());
    let was = size(&file);
    sleep(Duration::from_millis(500));
    assert!(was > 0 && size(&file) > was);
    assert!(open(Path::new("filho-de-teste"), &[], "", Duration::ZERO).is_err());
}

/// It answers more than once, a line that is too long is not kept, and it ends when what it reads is closed.
#[test]
fn one_that_stays_is_spoken_to_line_by_line() {
    let kept = Kept::start(&Order { most: 1000, ..child("repete") }).expect("it starts");
    let hear = || kept.hear(Duration::from_secs(20));
    for word in ["um", "ação"] {
        assert!(kept.say(word.as_bytes()));
        assert_eq!(hear(), Line::Said(format!("eco {word}").into_bytes()));
    }
    assert_eq!(kept.hear(Duration::from_millis(50)), Line::Quiet);
    assert!(kept.say(b"longa"));
    assert_eq!(hear(), Line::Said(b"eco longa".to_vec()));
    assert!(kept.say(b"chega"));
    assert_eq!((hear(), hear()), (Line::Said(b"eco chega".to_vec()), Line::Over));
    let until = Instant::now() + Duration::from_secs(5);
    while kept.last().as_deref() != Some("ouvi chega") && Instant::now() < until {
        sleep(Duration::from_millis(10));
    }
    assert_eq!(kept.last().as_deref(), Some("ouvi chega"));
    kept.close(Duration::from_secs(5));
}

#[test]
fn one_that_stays_ends_with_who_holds_it() {
    let file = fresh("fica");
    let kept = Kept::start(&child("neto").arg(file.as_os_str()).arg("fica")).expect("it starts");
    let until = Instant::now() + Duration::from_secs(20);
    while size(&file) == 0 && Instant::now() < until {
        sleep(Duration::from_millis(10));
    }
    drop(kept);
    silent(&file);
}
