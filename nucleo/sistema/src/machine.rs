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
    fn how_busy_it_was() {
        let t = |idle, all| Ticks { idle, all };
        assert_eq!((t(150, 400).since(t(100, 200)), t(100, 300).since(t(100, 200)), t(300, 400).since(t(200, 300))), (Some(0.75), Some(1.0), Some(0.0)));
        assert_eq!((t(100, 200).since(t(100, 200)), t(5, 10).since(t(100, 200)), t(50, 300).since(t(100, 200))), (None, None, None));
        // The two numbers are not counted at the same instant.
        assert_eq!(t(111, 210).since(t(100, 200)), Some(0.0));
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
