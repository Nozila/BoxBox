//! The readings of the computer where the tests run, whatever it is.
use boxbox_sistema::machine::{disk, memory, Battery, Meter, Ticks};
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

/// Machines of GitHub have almost nothing of this. What matters is that nothing breaks, that what is not known is said as not known,
/// and that every number is one that a computer can have.
#[test]
fn the_parts_are_read_or_said_to_be_unknown() {
    let (mut meter, mut busy) = (Meter::open(), None);
    // A Mac may take more than a moment to count again.
    for pause in [300, 1500] {
        thread::sleep(Duration::from_millis(pause));
        let from = Instant::now();
        let r = meter.read();
        println!("{:?}: {r:?}", from.elapsed());
        assert!(r.busy.is_none_or(|b| (0.0..=1.0).contains(&b)));
        busy = r.busy;
        assert!(r.mhz.is_none_or(|m| m > 100.0 && m < 10_000.0) && r.celsius.is_none_or(|t| t > 0.0 && t < 151.0));
        for c in &r.cards {
            assert!(!c.name.is_empty() && c.busy.is_none_or(|b| (0.0..=1.0).contains(&b)) && c.memory.is_none_or(|m| m.total > 0 && m.free <= m.total));
            assert!([c.celsius, c.watts, c.mhz].iter().flatten().all(|n| *n > 0.0));
        }
        if let Battery::Here { percent, .. } = r.battery {
            assert!(percent.is_none_or(|p| p <= 100));
        }
    }
    assert!(busy.is_some());
}
