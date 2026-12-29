//! The readings of the computer where the tests run, whatever it is.
use boxbox_sistema::machine::{disk, memory, Ticks};
use std::hint::black_box;
use std::path::Path;
use std::thread;
use std::time::{Duration, Instant};

#[test]
fn memory_and_disk_make_sense() {
    let m = memory().expect("the memory");
    assert!(m.total > 1 << 29 && m.free > 0 && m.free < m.total, "{m:?}");
    let d = disk(&std::env::temp_dir()).expect("the disk");
    assert!(d.total > 1 << 30 && d.free > 0 && d.free <= d.total, "{d:?}");
    assert!(disk(Path::new("isto-nao-existe-aqui")).is_err());
    println!("memória: {m:?}\ndisco: {d:?}");
}

/// With every processor at work the number has to be high, whatever else runs here.
#[test]
fn a_busy_processor_is_seen() {
    let before = Ticks::now().expect("the count");
    let until = Instant::now() + Duration::from_millis(1500);
    let many = thread::available_parallelism().map_or(1, usize::from);
    thread::scope(|s| {
        for _ in 0..many {
            s.spawn(|| {
                let mut n = 1u64;
                while Instant::now() < until {
                    n = black_box(n.wrapping_mul(31).wrapping_add(7));
                }
            });
        }
    });
    let busy = Ticks::now().expect("the count").since(before);
    println!("ocupado: {busy:?}");
    assert!(busy.is_some_and(|b| b > 0.5), "{busy:?}");
}
