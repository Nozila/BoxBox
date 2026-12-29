use super::{meminfo, stat, Room, Ticks};
use std::fs::read_to_string;
use std::io;

fn odd(file: &str) -> io::Error {
    io::Error::new(io::ErrorKind::InvalidData, format!("{file} is not as expected"))
}

pub(super) fn ticks() -> io::Result<Ticks> {
    stat(&read_to_string("/proc/stat")?).ok_or_else(|| odd("/proc/stat"))
}

pub(super) fn memory() -> io::Result<Room> {
    meminfo(&read_to_string("/proc/meminfo")?).ok_or_else(|| odd("/proc/meminfo"))
}
