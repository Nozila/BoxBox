//! One at a time over a file that more than one program changes: a mutex with a name on Windows, the same that the C# uses, and a
//! lock on a file beside it on the others.
use std::io;
use std::path::Path;
use std::time::Duration;

/// Held until it goes away. It stays in the thread that took it.
pub struct Turn {
    _own: system::Own,
}

/// Waits its turn, `most` at the longest. `beside` is the file that is going to be changed.
pub fn take(name: &str, beside: &Path, most: Duration) -> io::Result<Turn> {
    Ok(Turn { _own: system::take(name, beside, most)? })
}

/// Each name beside has a lock of its own: "conversa.json" and "conversa.json.guarda" are not the same turn.
#[cfg(unix)]
fn lock(beside: &Path) -> std::path::PathBuf {
    let mut name = beside.as_os_str().to_owned();
    name.push(".vez");
    name.into()
}

#[cfg(unix)]
mod system {
    use std::fs::{File, OpenOptions};
    use std::io;
    use std::os::fd::AsRawFd;
    use std::path::Path;
    use std::time::{Duration, Instant};

    /// The lock ends when the file is closed.
    pub struct Own {
        _file: File,
    }

    pub fn take(_name: &str, beside: &Path, most: Duration) -> io::Result<Own> {
        let file = OpenOptions::new().write(true).create(true).truncate(false).open(super::lock(beside))?;
        let until = Instant::now() + most;
        loop {
            // SAFETY: the number is of a file that is open here and lives through the call.
            if unsafe { libc::flock(file.as_raw_fd(), libc::LOCK_EX | libc::LOCK_NB) } == 0 {
                return Ok(Own { _file: file });
            }
            let why = io::Error::last_os_error();
            if why.kind() != io::ErrorKind::WouldBlock || Instant::now() >= until {
                return Err(why);
            }
            std::thread::sleep(Duration::from_millis(20));
        }
    }
}

#[cfg(windows)]
mod system {
    use std::io;
    use std::path::Path;
    use std::time::Duration;
    use windows_sys::Win32::Foundation::{CloseHandle, HANDLE, WAIT_ABANDONED, WAIT_FAILED, WAIT_OBJECT_0};
    use windows_sys::Win32::System::Threading::{CreateMutexW, ReleaseMutex, WaitForSingleObject};

    /// The handle is a pointer, so this does not go to another thread: only the one that took a mutex can give it back.
    pub struct Own(HANDLE);

    pub fn take(name: &str, _beside: &Path, most: Duration) -> io::Result<Own> {
        let name: Vec<u16> = name.encode_utf16().chain([0]).collect();
        // SAFETY: the name ends with a zero and lives through the call; the rest is the usual.
        let mutex = unsafe { CreateMutexW(std::ptr::null(), 0, name.as_ptr()) };
        if mutex.is_null() {
            return Err(io::Error::last_os_error());
        }
        // SAFETY: the handle was just given to us and is open.
        let got = unsafe { WaitForSingleObject(mutex, u32::try_from(most.as_millis()).unwrap_or(u32::MAX - 1)) };
        // Whoever had it ended without giving it back: it is ours all the same.
        if got == WAIT_OBJECT_0 || got == WAIT_ABANDONED {
            return Ok(Own(mutex));
        }
        let why = if got == WAIT_FAILED { io::Error::last_os_error() } else { io::ErrorKind::WouldBlock.into() };
        // SAFETY: it is ours, and nobody uses it after this.
        unsafe { CloseHandle(mutex) };
        Err(why)
    }

    impl Drop for Own {
        fn drop(&mut self) {
            // SAFETY: this thread took it, and it is closed only here.
            unsafe {
                ReleaseMutex(self.0);
                CloseHandle(self.0);
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_one_at_a_time() {
        let name = format!("BoxBox.Teste.{}", std::process::id());
        let file = std::env::temp_dir().join(format!("boxbox-vez-{}.json", std::process::id()));
        let first = take(&name, &file, Duration::from_secs(2)).expect("nobody has it");
        let other = || {
            let (name, file) = (name.clone(), file.clone());
            std::thread::spawn(move || take(&name, &file, Duration::from_millis(100)).is_ok()).join().expect("a thread")
        };
        assert!(!other());
        drop(first);
        assert!(other());
        // Another turn over the same file is not held by this one.
        #[cfg(unix)]
        {
            let more = file.with_extension("json.guarda");
            let _first = take(&name, &file, Duration::ZERO).expect("nobody has it");
            assert!(take(&name, &more, Duration::ZERO).is_ok() && take(&name, &file, Duration::ZERO).is_err());
            let _ = (std::fs::remove_file(lock(&file)), std::fs::remove_file(lock(&more)));
        }
    }
}
