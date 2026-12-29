//! On Windows the child is born stopped, goes into a job, and only then runs, so nothing it starts is ever outside. The job
//! ends everyone in it when its last handle closes, which Windows does also when Box Box itself is killed.
use std::io;
use std::mem::size_of;
use std::os::windows::io::{AsRawHandle, FromRawHandle, OwnedHandle};
use std::os::windows::process::CommandExt;
use std::process::{Child, Command};
use std::ptr::null;
use windows_sys::Win32::Foundation::INVALID_HANDLE_VALUE;
use windows_sys::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Thread32First, Thread32Next, TH32CS_SNAPTHREAD, THREADENTRY32,
};
use windows_sys::Win32::System::JobObjects::{
    AssignProcessToJobObject, CreateJobObjectW, JobObjectExtendedLimitInformation, SetInformationJobObject, TerminateJobObject,
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION, JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION, JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE,
};
use windows_sys::Win32::System::Threading::{OpenThread, ResumeThread, CREATE_NO_WINDOW, CREATE_SUSPENDED, DETACHED_PROCESS, THREAD_SUSPEND_RESUME};

pub(super) struct Tree(OwnedHandle);

pub(super) fn prepare(command: &mut Command) {
    command.creation_flags(CREATE_SUSPENDED | CREATE_NO_WINDOW);
}

/// Goes on without our console.
pub(super) fn apart(command: &mut Command) {
    command.creation_flags(DETACHED_PROCESS);
}

impl Tree {
    /// If this fails the child never ran, and whoever called ends it.
    pub(super) fn hold(child: &Child) -> io::Result<Tree> {
        let job = Tree::new()?;
        // SAFETY: both handles are open, one held by `job` and the other by `child`.
        if unsafe { AssignProcessToJobObject(job.0.as_raw_handle(), child.as_raw_handle()) } == 0 {
            return Err(io::Error::last_os_error());
        }
        wake(child.id())?;
        Ok(job)
    }

    fn new() -> io::Result<Tree> {
        // SAFETY: no attributes and no name are allowed. Without attributes no child inherits the handle.
        let raw = unsafe { CreateJobObjectW(null(), null()) };
        if raw.is_null() {
            return Err(io::Error::last_os_error());
        }
        // SAFETY: it was just opened, and nobody else closes it.
        let job = Tree(unsafe { OwnedHandle::from_raw_handle(raw) });
        let mut limits = JOBOBJECT_EXTENDED_LIMIT_INFORMATION::default();
        limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE | JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION;
        let size = size_of::<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>() as u32;
        // SAFETY: the pointer and the size are of `limits`, which is what this kind of information asks for.
        let set = unsafe { SetInformationJobObject(raw, JobObjectExtendedLimitInformation, (&raw const limits).cast(), size) };
        if set == 0 {
            return Err(io::Error::last_os_error());
        }
        Ok(job)
    }

    pub(super) fn over(&self, child: &mut Child) -> io::Result<bool> {
        Ok(child.try_wait()?.is_some())
    }

    pub(super) fn end(&self) {
        // SAFETY: the job is open. If this fails, closing it ends them just the same.
        unsafe { TerminateJobObject(self.0.as_raw_handle(), 1) };
    }
}

/// Lets the child run. Rust keeps the handle of its thread to itself, so the thread is found by the number of the process,
/// which is still its own because `child` is open.
fn wake(process: u32) -> io::Result<()> {
    // SAFETY: it only takes values.
    let raw = unsafe { CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0) };
    if raw == INVALID_HANDLE_VALUE {
        return Err(io::Error::last_os_error());
    }
    // SAFETY: it was just opened, and nobody else closes it.
    let all = unsafe { OwnedHandle::from_raw_handle(raw) };
    let mut one = THREADENTRY32 { dwSize: size_of::<THREADENTRY32>() as u32, ..Default::default() };
    // SAFETY: the list is open and `one` says its own size, as they ask.
    let mut more = unsafe { Thread32First(all.as_raw_handle(), &mut one) };
    let mut woke = false;
    while more != 0 {
        if one.th32OwnerProcessID == process {
            resume(one.th32ThreadID)?;
            woke = true;
        }
        // SAFETY: the same list and the same `one`.
        more = unsafe { Thread32Next(all.as_raw_handle(), &mut one) };
    }
    if woke {
        Ok(())
    } else {
        Err(io::Error::other("the child has no thread to start"))
    }
}

fn resume(thread: u32) -> io::Result<()> {
    // SAFETY: it only takes values.
    let raw = unsafe { OpenThread(THREAD_SUSPEND_RESUME, 0, thread) };
    if raw.is_null() {
        return Err(io::Error::last_os_error());
    }
    // SAFETY: it was just opened, and nobody else closes it.
    let thread = unsafe { OwnedHandle::from_raw_handle(raw) };
    // SAFETY: it is open, with the right to be resumed.
    if unsafe { ResumeThread(thread.as_raw_handle()) } == u32::MAX {
        return Err(io::Error::last_os_error());
    }
    Ok(())
}
