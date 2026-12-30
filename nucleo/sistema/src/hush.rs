//! What is typed in the terminal stops showing while this exists: for a key, that nobody beside the person should read.
pub use system::Hush;

#[cfg(unix)]
mod system {
    pub struct Hush(libc::termios);

    impl Hush {
        /// None when there is no terminal, or it did not obey.
        pub fn new() -> Option<Hush> {
            // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
            let mut was: libc::termios = unsafe { std::mem::zeroed() };
            // SAFETY: `was` is ours and lives through the call.
            if unsafe { libc::tcgetattr(libc::STDIN_FILENO, &mut was) } != 0 {
                return None;
            }
            let mut now = was;
            now.c_lflag &= !libc::ECHO;
            // SAFETY: the same, and it is only read.
            (unsafe { libc::tcsetattr(libc::STDIN_FILENO, libc::TCSAFLUSH, &now) } == 0).then_some(Hush(was))
        }
    }

    impl Drop for Hush {
        fn drop(&mut self) {
            // SAFETY: what is given back is what was there.
            unsafe { libc::tcsetattr(libc::STDIN_FILENO, libc::TCSANOW, &self.0) };
        }
    }
}

#[cfg(windows)]
mod system {
    use windows_sys::Win32::System::Console::{GetConsoleMode, GetStdHandle, SetConsoleMode, ENABLE_ECHO_INPUT, STD_INPUT_HANDLE};

    pub struct Hush(u32);

    impl Hush {
        /// None when there is no terminal, or it did not obey.
        pub fn new() -> Option<Hush> {
            let mut was = 0;
            // SAFETY: the handle is of this program and is not closed here; `was` is ours and lives through the call.
            let good = unsafe {
                let door = GetStdHandle(STD_INPUT_HANDLE);
                GetConsoleMode(door, &mut was) != 0 && SetConsoleMode(door, was & !ENABLE_ECHO_INPUT) != 0
            };
            good.then_some(Hush(was))
        }
    }

    impl Drop for Hush {
        fn drop(&mut self) {
            // SAFETY: the same handle, and what is given back is what was there.
            unsafe { SetConsoleMode(GetStdHandle(STD_INPUT_HANDLE), self.0) };
        }
    }
}
