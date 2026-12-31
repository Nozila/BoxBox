//! The counters of the kernel of a Mac, the same ones the Activity Monitor uses.
use super::{words, Reading, Room, Ticks};
use crate::process::{run, End, Order};
use std::io;
use std::mem::{size_of, zeroed};
use std::sync::atomic::AtomicBool;
use std::sync::OnceLock;
use std::time::Duration;

/// The number to ask things of this computer. Each question for it makes one more, so it is asked once.
fn host() -> libc::mach_port_t {
    static HOST: OnceLock<libc::mach_port_t> = OnceLock::new();
    // It is only deprecated in favor of another library.
    #[allow(deprecated)]
    // SAFETY: it takes nothing and gives a number.
    *HOST.get_or_init(|| unsafe { libc::mach_host_self() })
}

fn well(code: libc::kern_return_t, what: &str) -> io::Result<()> {
    if code == 0 { Ok(()) } else { Err(io::Error::other(format!("{what}: {code}"))) }
}

pub(super) fn ticks() -> io::Result<Ticks> {
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut load: libc::host_cpu_load_info = unsafe { zeroed() };
    let mut many = libc::HOST_CPU_LOAD_INFO_COUNT;
    // SAFETY: `load` and `many` are ours and live through the call, and `many` says how much fits in `load`.
    let code = unsafe { libc::host_statistics(host(), libc::HOST_CPU_LOAD_INFO, (&raw mut load).cast(), &mut many) };
    well(code, "host_statistics")?;
    Ok(Ticks { idle: u64::from(load.cpu_ticks[libc::CPU_STATE_IDLE as usize]), all: load.cpu_ticks.iter().map(|n| u64::from(*n)).sum() })
}

pub(super) fn memory() -> io::Result<Room> {
    let (mut total, mut size) = (0u64, size_of::<u64>());
    // SAFETY: the name ends in zero, `total` has the size that `size` says, and nothing is changed in the system.
    if unsafe { libc::sysctlbyname(c"hw.memsize".as_ptr(), (&raw mut total).cast(), &mut size, std::ptr::null_mut(), 0) } != 0 {
        return Err(io::Error::last_os_error());
    }
    // SAFETY: it only takes a value.
    let page = u64::try_from(unsafe { libc::sysconf(libc::_SC_PAGESIZE) }).map_err(io::Error::other)?;
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut s: libc::vm_statistics64 = unsafe { zeroed() };
    let mut many = libc::HOST_VM_INFO64_COUNT;
    // SAFETY: `s` and `many` are ours and live through the call, and `many` says how much fits in `s`.
    let code = unsafe { libc::host_statistics64(host(), libc::HOST_VM_INFO64, (&raw mut s).cast(), &mut many) };
    well(code, "host_statistics64")?;
    // What the programs have, what cannot leave the memory and what is packed. The rest is free or copies of files.
    let programs = u64::from(s.internal_page_count).saturating_sub(u64::from(s.purgeable_count));
    let used = (programs + u64::from(s.wire_count) + u64::from(s.compressor_page_count)).saturating_mul(page);
    Ok(Room { total, free: total.saturating_sub(used) })
}

/// What a tool of the system wrote, or nothing.
fn said(program: &str, args: &[&str]) -> String {
    let mut order = args.iter().fold(Order::new(program), |o, a| o.arg(*a));
    order.time = Duration::from_secs(8);
    let told = run(&order, &AtomicBool::new(false)).ok().filter(|t| t.end == End::Itself(Some(0)));
    told.map(|t| String::from_utf8_lossy(&t.out).into_owned()).unwrap_or_default()
}

/// Only a Mac of Intel tells it. In the others the name does not exist.
fn clock() -> Option<f64> {
    let (mut hertz, mut size) = (0u64, size_of::<u64>());
    // SAFETY: the name ends in zero, `hertz` has the size that `size` says, and nothing is changed in the system.
    let code = unsafe { libc::sysctlbyname(c"hw.cpufrequency".as_ptr(), (&raw mut hertz).cast(), &mut size, std::ptr::null_mut(), 0) };
    (code == 0 && hertz > 0).then_some(hertz as f64 / 1e6)
}

pub(super) fn battery() -> super::Battery {
    words::battery(&said("/usr/bin/pmset", &["-g", "batt"]))
}

pub(super) struct Meter {
    before: Option<Ticks>,
    /// The last one that was known.
    busy: Option<f64>,
}

impl Meter {
    pub(super) fn open() -> Meter {
        Meter { before: ticks().ok(), busy: None }
    }

    pub(super) fn read(&mut self) -> Reading {
        let mut now = ticks().ok();
        // Who reads only once has nothing from before to say, and waits for the count to move.
        for _ in 0..25 {
            if self.busy.is_some() || now.is_none() || now.map(|n| n.all) != self.before.map(|b| b.all) {
                break;
            }
            std::thread::sleep(std::time::Duration::from_millis(100));
            now = ticks().ok();
        }
        // The system does not count all the time: with nothing new, what was known goes on being the last there is.
        if now.is_none() || now.map(|n| n.all) != self.before.map(|b| b.all) {
            self.busy = now.zip(std::mem::replace(&mut self.before, now)).and_then(|(now, before)| now.since(before));
        }
        let cards = words::cards(&said("/usr/sbin/ioreg", &["-r", "-d", "1", "-w", "0", "-c", "IOAccelerator"]));
        Reading { busy: self.busy, mhz: clock(), celsius: None, fans: Vec::new(), cards, battery: battery() }
    }
}
