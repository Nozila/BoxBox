use super::nvml::{Library, Nvml};
use super::{folders, meminfo, stat, Reading, Room, Ticks};
use std::ffi::{c_void, CStr};
use std::fs::read_to_string;
use std::io;
use std::path::Path;

fn odd(file: &str) -> io::Error {
    io::Error::new(io::ErrorKind::InvalidData, format!("{file} is not as expected"))
}

pub(super) fn ticks() -> io::Result<Ticks> {
    stat(&read_to_string("/proc/stat")?).ok_or_else(|| odd("/proc/stat"))
}

pub(super) fn memory() -> io::Result<Room> {
    meminfo(&read_to_string("/proc/meminfo")?).ok_or_else(|| odd("/proc/meminfo"))
}

pub(super) fn battery() -> super::Battery {
    folders::battery(Path::new("/"))
}

/// `dlopen`, closed when it goes away.
struct Open(*mut c_void);

impl Library for Open {
    fn find(&self, name: &CStr) -> Option<*const c_void> {
        // SAFETY: the library is open while this lives, and the name ends in zero.
        let f = unsafe { libc::dlsym(self.0, name.as_ptr()) };
        (!f.is_null()).then_some(f.cast_const())
    }
}

impl Drop for Open {
    fn drop(&mut self) {
        // SAFETY: it is what `dlopen` gave, and it is closed only here.
        unsafe { libc::dlclose(self.0) };
    }
}

/// The library of the driver, only when it is there and there is a card awake for it to tell about.
fn nvidia() -> Option<Nvml<Open>> {
    if !folders::green(Path::new("/")) {
        return None;
    }
    // SAFETY: the name ends in zero, and it is the one that the driver of NVIDIA installs.
    let lib = unsafe { libc::dlopen(c"libnvidia-ml.so.1".as_ptr(), libc::RTLD_NOW) };
    if lib.is_null() { None } else { Nvml::open(Open(lib)) }
}

pub(super) struct Meter {
    before: Option<Ticks>,
}

impl Meter {
    pub(super) fn open() -> Meter {
        Meter { before: ticks().ok() }
    }

    pub(super) fn read(&mut self) -> Reading {
        let root = Path::new("/");
        let now = ticks().ok();
        let busy = now.zip(std::mem::replace(&mut self.before, now)).and_then(|(now, before)| now.since(before));
        Reading {
            busy,
            mhz: folders::clock(root),
            celsius: folders::heat(root),
            fans: folders::fans(root),
            cards: folders::cards(root, nvidia().map(|n| n.cards()).unwrap_or_default()),
            battery: folders::battery(root),
        }
    }
}
