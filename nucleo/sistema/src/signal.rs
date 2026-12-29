//! Ctrl+C as a request to stop, and not as the end in the middle of something: a key that is down has to be let go. The second
//! one ends the program at once, as always.
use std::sync::atomic::{AtomicBool, Ordering};

static ASKED: AtomicBool = AtomicBool::new(false);

/// Somebody pressed Ctrl+C since [`listen`].
pub fn asked() -> bool {
    ASKED.load(Ordering::Relaxed)
}

/// From here on the first Ctrl+C only writes down that it came. false when it goes on ending the program.
#[cfg(unix)]
pub fn listen() -> bool {
    extern "C" fn pressed(_: libc::c_int) {
        ASKED.store(true, Ordering::Relaxed);
    }
    // SAFETY: it is a plain structure of numbers and an empty option, and all zeros is a valid one.
    let mut what: libc::sigaction = unsafe { std::mem::zeroed() };
    what.sa_sigaction = pressed as *const () as libc::sighandler_t;
    what.sa_flags = libc::SA_RESETHAND | libc::SA_RESTART;
    // SAFETY: `what` is ours and lives through both calls, and what it runs only stores one atomic, which a signal may do.
    unsafe { libc::sigemptyset(&mut what.sa_mask) == 0 && libc::sigaction(libc::SIGINT, &what, std::ptr::null_mut()) == 0 }
}

#[cfg(not(unix))]
pub fn listen() -> bool {
    false
}
