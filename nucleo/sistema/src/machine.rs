//! How busy the processor is, and how much memory and disk there is, as the system itself counts them. Nothing here goes on
//! running: each reading is one question, and who wants a number over time asks twice.
use std::io;
use std::path::Path;

#[cfg(target_os = "linux")]
#[path = "machine/linux.rs"]
mod system;
#[cfg(target_os = "macos")]
#[path = "machine/mac.rs"]
mod system;
#[cfg(windows)]
#[path = "machine/windows.rs"]
mod system;

#[cfg(any(target_os = "linux", test))]
#[path = "machine/folders.rs"]
mod folders;
#[cfg(any(target_os = "linux", windows, test))]
#[path = "machine/nvml.rs"]
mod nvml;
#[cfg(any(target_os = "macos", test))]
#[path = "machine/words.rs"]
mod words;

/// Bytes.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Room {
    pub total: u64,
    pub free: u64,
}

/// The time of all the processors together since the computer started, in a unit that is only of each system.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Ticks {
    pub idle: u64,
    pub all: u64,
}

impl Ticks {
    pub fn now() -> io::Result<Ticks> {
        system::ticks()
    }

    /// How busy it was from `before` until this, from 0 to 1. None when no time went by, or the count of the system started
    /// again. `Sensors.ReadCpu`.
    pub fn since(self, before: Ticks) -> Option<f64> {
        let all = self.all.checked_sub(before.all).filter(|n| *n > 0)?;
        let idle = self.idle.checked_sub(before.idle)?;
        Some((1.0 - idle as f64 / all as f64).clamp(0.0, 1.0))
    }
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Fan {
    pub name: String,
    pub rpm: u32,
}

/// A graphics chip. None is what nobody told, and is never the same as zero.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Card {
    pub name: String,
    /// From 0 to 1.
    pub busy: Option<f64>,
    pub celsius: Option<f64>,
    /// Only the memory that is its own.
    pub memory: Option<Room>,
    pub watts: Option<f64>,
    pub mhz: Option<f64>,
    pub rpm: Option<u32>,
    /// How much of what the fans can do, in percent.
    pub fan: Option<u32>,
    /// The system turned it off to save energy, and it was left like that.
    pub asleep: bool,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum State {
    Draining,
    Charging,
    /// In the plug and not charging, full or not.
    Plugged,
    Unknown,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Battery {
    /// The system does not say if there is one.
    Unknown,
    Absent,
    Here { percent: Option<u8>, state: State },
}

/// The computer now.
#[derive(Debug, Clone, PartialEq)]
pub struct Reading {
    /// The processor, from 0 to 1, since the reading before.
    pub busy: Option<f64>,
    /// The clock of its fastest core now.
    pub mhz: Option<f64>,
    pub celsius: Option<f64>,
    /// Empty when nobody tells.
    pub fans: Vec<Fan>,
    pub cards: Vec<Card>,
    pub battery: Battery,
}

#[cfg(windows)]
pub use system::Drawing;

/// Several numbers are the difference between two moments, so there is something open between one reading and the next. Nothing runs
/// in between, and whoever stops looking lets go of it.
pub struct Meter(system::Meter);

impl Meter {
    /// The first moment.
    pub fn open() -> Meter {
        Meter(system::Meter::open())
    }

    pub fn read(&mut self) -> Reading {
        self.0.read()
    }
}

/// What the library of NVIDIA tells goes to the cards of NVIDIA that Windows knows, by the name and then in order.
#[cfg(any(windows, test))]
fn joined(cards: &mut [Card], mut more: Vec<Card>) {
    for c in cards.iter_mut().filter(|c| c.name.contains("NVIDIA")) {
        let at = more.iter().position(|m| m.name == c.name || m.name == c.name.trim_start_matches("NVIDIA ")).unwrap_or(0);
        if at >= more.len() {
            return;
        }
        let m = more.remove(at);
        let name = std::mem::take(&mut c.name);
        *c = Card { name, busy: m.busy.or(c.busy), celsius: m.celsius.or(c.celsius), memory: m.memory.or(c.memory), rpm: c.rpm, ..m };
    }
}

/// The three numbers of SYSTEM_POWER_STATUS: the plug, the marks of the battery and how full it is. 255 is not knowing.
#[cfg(any(windows, test))]
fn powered(plug: u8, marks: u8, percent: u8) -> Battery {
    if marks == 255 {
        return Battery::Unknown;
    }
    if marks & 128 != 0 {
        return Battery::Absent;
    }
    let state = match plug {
        _ if marks & 8 != 0 => State::Charging,
        0 => State::Draining,
        1 => State::Plugged,
        _ => State::Unknown,
    };
    Battery::Here { percent: Some(percent).filter(|p| *p <= 100), state }
}

/// Only the battery, for who looks at it all the time.
pub fn battery() -> Battery {
    system::battery()
}

/// How many seconds ago this computer was turned on, with the ones that it slept.
pub fn up() -> Option<u64> {
    #[cfg(windows)]
    {
        // SAFETY: it takes nothing.
        Some(unsafe { windows_sys::Win32::System::SystemInformation::GetTickCount64() } / 1000)
    }
    #[cfg(unix)]
    {
        #[cfg(target_os = "linux")]
        let clock = libc::CLOCK_BOOTTIME;
        #[cfg(not(target_os = "linux"))]
        let clock = libc::CLOCK_MONOTONIC;
        let mut t = libc::timespec { tv_sec: 0, tv_nsec: 0 };
        // SAFETY: `t` is ours and lives through the call.
        let good = unsafe { libc::clock_gettime(clock, &mut t) } == 0;
        u64::try_from(t.tv_sec).ok().filter(|_| good)
    }
}

/// The memory of the computer. Free is what a program can still have, also when it holds copies of files now.
pub fn memory() -> io::Result<Room> {
    system::memory()
}

/// The disk where this folder is. Free is what this person can use.
pub fn disk(folder: &Path) -> io::Result<Room> {
    room(folder)
}

#[cfg(windows)]
use system::disk as room;

#[cfg(unix)]
fn room(folder: &Path) -> io::Result<Room> {
    use std::os::unix::ffi::OsStrExt;
    let path = std::ffi::CString::new(folder.as_os_str().as_bytes())?;
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut s: libc::statvfs = unsafe { std::mem::zeroed() };
    // SAFETY: `path` ends in zero, and both are ours and live through the call.
    if unsafe { libc::statvfs(path.as_ptr(), &mut s) } != 0 {
        return Err(io::Error::last_os_error());
    }
    // These numbers have another size in each system.
    #[allow(clippy::unnecessary_cast)]
    let (piece, total, free) = (s.f_frsize as u64, s.f_blocks as u64, s.f_bavail as u64);
    Ok(Room { total: total.saturating_mul(piece), free: free.saturating_mul(piece) })
}

/// The first line of `/proc/stat`: user, nice, system, idle, iowait, irq, softirq and steal. The two after them are already in
/// the first ones. proc_stat(5).
#[cfg(any(target_os = "linux", test))]
fn stat(text: &str) -> Option<Ticks> {
    let n: Vec<u64> = text.lines().next()?.strip_prefix("cpu ")?.split_whitespace().take(8).map_while(|n| n.parse().ok()).collect();
    // Waiting for the disk is not being busy.
    let idle = *n.get(3)? + n.get(4).unwrap_or(&0);
    Some(Ticks { idle, all: n.iter().sum() })
}

/// `/proc/meminfo`. proc_meminfo(5).
#[cfg(any(target_os = "linux", test))]
fn meminfo(text: &str) -> Option<Room> {
    let of = |name: &str| -> Option<u64> {
        let line = text.lines().find_map(|l| l.strip_prefix(name)?.strip_prefix(':'))?;
        line.split_whitespace().next()?.parse::<u64>().ok()?.checked_mul(1024)
    };
    Some(Room { total: of("MemTotal")?, free: of("MemAvailable")? })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn this_computer_is_on_and_says_its_battery() {
        assert!(up().is_some_and(|s| s > 0 && s < 20 * 365 * 86_400));
        assert!(!matches!(battery(), Battery::Here { percent: Some(101..), .. }));
    }

    #[test]
    fn how_busy_it_was() {
        let t = |idle, all| Ticks { idle, all };
        assert_eq!((t(150, 400).since(t(100, 200)), t(100, 300).since(t(100, 200)), t(300, 400).since(t(200, 300))), (Some(0.75), Some(1.0), Some(0.0)));
        assert_eq!((t(100, 200).since(t(100, 200)), t(5, 10).since(t(100, 200)), t(50, 300).since(t(100, 200))), (None, None, None));
        // The two numbers are not counted at the same instant.
        assert_eq!(t(111, 210).since(t(100, 200)), Some(0.0));
    }

    #[test]
    fn the_battery_of_windows() {
        let here = |percent, state| Battery::Here { percent, state };
        assert_eq!((powered(1, 128, 255), powered(255, 255, 255)), (Battery::Absent, Battery::Unknown));
        assert_eq!((powered(0, 1, 90), powered(1, 9, 90)), (here(Some(90), State::Draining), here(Some(90), State::Charging)));
        assert_eq!((powered(1, 0, 255), powered(255, 0, 5)), (here(None, State::Plugged), here(Some(5), State::Unknown)));
    }

    #[test]
    fn the_library_of_nvidia_completes_its_own_cards() {
        let card = |name: &str| Card { name: name.to_owned(), ..Card::default() };
        let mut all = vec![Card { busy: Some(0.5), ..card("Intel(R) UHD") }, Card { rpm: Some(900), celsius: Some(40.0), ..card("NVIDIA Placa B") }, card("NVIDIA Placa A")];
        joined(&mut all, vec![Card { watts: Some(9.0), ..card("NVIDIA Placa A") }, Card { watts: Some(30.0), ..card("Placa B") }]);
        assert_eq!(all[0], Card { busy: Some(0.5), ..card("Intel(R) UHD") });
        assert_eq!(all[1], Card { rpm: Some(900), celsius: Some(40.0), watts: Some(30.0), ..card("NVIDIA Placa B") });
        assert_eq!(all[2], Card { watts: Some(9.0), ..card("NVIDIA Placa A") });
        joined(&mut all, Vec::new());
        assert_eq!(all[2].watts, Some(9.0));
    }

    #[test]
    fn what_linux_writes() {
        let text = "cpu  10 1 5 100 20 2 3 4 7 1\ncpu0 9 9 9 9 9 9 9 9 9 9\n";
        assert_eq!(stat(text), Some(Ticks { idle: 120, all: 145 }));
        assert_eq!((stat(""), stat("cpu  1 2 3"), stat("cpu0 1 2 3 4 5")), (None, None, None));
        let text = "MemTotal:       16303428 kB\nMemFree:          512000 kB\nMemAvailable:    8151714 kB\n";
        assert_eq!(meminfo(text), Some(Room { total: 16_303_428 * 1024, free: 8_151_714 * 1024 }));
        assert_eq!((meminfo("MemTotal: 5 kB"), meminfo("MemTotal: x kB\nMemAvailable: 1 kB")), (None, None));
    }
}
