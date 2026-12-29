//! On Linux and Mac the child is born as the head of a new group, and what it starts is born in the same group. The signal goes
//! to all of them at once.
use std::io;
use std::mem::zeroed;
use std::os::unix::process::CommandExt;
use std::process::{Child, Command};

pub(super) struct Tree(libc::pid_t);

pub(super) fn prepare(command: &mut Command) {
    command.process_group(0);
}

/// Leaves our terminal and our group: closing the terminal, or Ctrl+C in it, does not reach the program.
pub(super) fn apart(command: &mut Command) {
    // SAFETY: it runs between the fork and the exec, and only calls `setsid` and reads `errno`, which may be done there.
    unsafe {
        command.pre_exec(|| if libc::setsid() == -1 { Err(io::Error::last_os_error()) } else { Ok(()) });
    }
}

impl Tree {
    pub(super) fn hold(child: &Child) -> io::Result<Tree> {
        // The group has the number of its head. 0 and 1 would be ourselves and everybody.
        let group = libc::pid_t::try_from(child.id()).ok().filter(|g| *g > 1);
        group.map(Tree).ok_or_else(|| io::Error::other("the child has no group"))
    }

    /// Looks without giving the number of the child back to the system: until `wait` nobody else can have it, and the signal of
    /// [`Tree::end`] cannot reach a stranger.
    pub(super) fn over(&self, _: &mut Child) -> io::Result<bool> {
        // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
        let mut news: libc::siginfo_t = unsafe { zeroed() };
        let how = libc::WEXITED | libc::WNOWAIT | libc::WNOHANG;
        // SAFETY: `news` is ours and lives through the call.
        if unsafe { libc::waitid(libc::P_PID, self.0 as libc::id_t, &mut news, how) } == 0 {
            // It stays zero while the child runs.
            return Ok(news.si_signo == libc::SIGCHLD);
        }
        let e = io::Error::last_os_error();
        if e.kind() == io::ErrorKind::Interrupted {
            return Ok(false);
        }
        Err(e)
    }

    pub(super) fn end(&self) {
        // SAFETY: it only takes values, and the number is of our own group while the child was not waited for.
        unsafe { libc::kill(-self.0, libc::SIGKILL) };
    }
}
