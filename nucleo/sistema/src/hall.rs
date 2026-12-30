//! A named pipe where who keeps the accounts answers, who comes in, and the folder that only Windows itself reads.
use std::fs::File;
use std::io;
use std::os::windows::fs::OpenOptionsExt;
use std::os::windows::io::{AsRawHandle, FromRawHandle, OwnedHandle};
use std::path::Path;
use std::ptr::null_mut;
use windows_sys::Win32::Foundation::{CloseHandle, LocalFree, ERROR_ALREADY_EXISTS, ERROR_PIPE_BUSY, ERROR_PIPE_CONNECTED, HANDLE, INVALID_HANDLE_VALUE};
use windows_sys::Win32::Security::Authorization::{
    ConvertSecurityDescriptorToStringSecurityDescriptorW, ConvertSidToStringSidW, ConvertStringSecurityDescriptorToSecurityDescriptorW, GetNamedSecurityInfoW, GetSecurityInfo, SDDL_REVISION_1, SE_FILE_OBJECT,
    SE_KERNEL_OBJECT,
};
use windows_sys::Win32::Security::{GetTokenInformation, TokenSessionId, TokenUser, DACL_SECURITY_INFORMATION, OWNER_SECURITY_INFORMATION, PSECURITY_DESCRIPTOR, PSID, SECURITY_ATTRIBUTES, TOKEN_QUERY, TOKEN_USER};
use windows_sys::Win32::Storage::FileSystem::{CreateDirectoryW, GetFileAttributesW, FILE_ATTRIBUTE_REPARSE_POINT, FILE_FLAG_FIRST_PIPE_INSTANCE, INVALID_FILE_ATTRIBUTES, PIPE_ACCESS_DUPLEX};
use windows_sys::Win32::System::Pipes::{ConnectNamedPipe, CreateNamedPipeW, GetNamedPipeClientProcessId, PIPE_READMODE_BYTE, PIPE_REJECT_REMOTE_CLIENTS, PIPE_TYPE_BYTE, PIPE_UNLIMITED_INSTANCES, PIPE_WAIT};
use windows_sys::Win32::System::Threading::{GetCurrentProcess, OpenProcess, OpenProcessToken, QueryFullProcessImageNameW, PROCESS_QUERY_LIMITED_INFORMATION};

/// Windows itself.
pub const SYSTEM: &str = "S-1-5-18";
/// Reading and writing what is said, and not making another pipe with the same name.
const TALK: u32 = 0x0012_019b;
/// Only Windows makes it; who is in front of the computer talks; nobody from the network does either.
pub const RULES: &str = "O:SYD:P(D;;GA;;;NU)(A;;GA;;;SY)(A;;0x12019b;;;IU)";
const ROOM: &str = "D:P(A;OICI;FA;;;SY)";

fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}

/// Words that Windows gave, and that have to be given back.
///
/// # Safety
/// p is null, or ends in zero and is of LocalFree.
unsafe fn taken(p: *mut u16) -> String {
    if p.is_null() {
        return String::new();
    }
    // SAFETY: who calls says that it ends in zero, so nothing after the end is read, and it is given back once.
    unsafe {
        let n = (0..).take_while(|i| *p.add(*i) != 0).count();
        let s = String::from_utf16_lossy(std::slice::from_raw_parts(p, n));
        LocalFree(p.cast());
        s
    }
}

/// Who may do what, written in the way of Windows.
struct Rules(PSECURITY_DESCRIPTOR);
impl Rules {
    fn new(said: &str) -> io::Result<Rules> {
        let mut p: PSECURITY_DESCRIPTOR = null_mut();
        // SAFETY: the words end in zero and live through the call; what comes back is let go of by `Drop`.
        if unsafe { ConvertStringSecurityDescriptorToSecurityDescriptorW(wide(said).as_ptr(), SDDL_REVISION_1, &mut p, null_mut()) } == 0 {
            return Err(io::Error::last_os_error());
        }
        Ok(Rules(p))
    }
    fn with<T>(&self, f: impl FnOnce(*const SECURITY_ATTRIBUTES) -> T) -> T {
        let a = SECURITY_ATTRIBUTES { nLength: std::mem::size_of::<SECURITY_ATTRIBUTES>() as u32, lpSecurityDescriptor: self.0, bInheritHandle: 0 };
        f(&raw const a)
    }
}
impl Drop for Rules {
    fn drop(&mut self) {
        // SAFETY: it came from Windows and is given back once.
        unsafe { LocalFree(self.0.cast()) };
    }
}

/// Who came in, as Windows says it: nothing of this is told by the one who came.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Caller {
    /// Where its program is.
    pub file: String,
    pub user: String,
    pub session: u32,
}

pub struct Hall {
    name: String,
    rules: Rules,
    next: OwnedHandle,
}

impl Hall {
    /// Fails when somebody already made one with this name: another program could be waiting to be taken for this one.
    pub fn open(name: &str, rules: &str) -> io::Result<Hall> {
        let rules = Rules::new(rules)?;
        let next = Hall::one(name, &rules, FILE_FLAG_FIRST_PIPE_INSTANCE)?;
        Ok(Hall { name: name.to_owned(), rules, next })
    }
    fn one(name: &str, rules: &Rules, more: u32) -> io::Result<OwnedHandle> {
        let name = wide(&format!(r"\\.\pipe\{name}"));
        // SAFETY: the name and the rules live through the call, and what comes back is ours alone.
        unsafe {
            let h = rules.with(|r| CreateNamedPipeW(name.as_ptr(), PIPE_ACCESS_DUPLEX | more, PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS, PIPE_UNLIMITED_INSTANCES, 65_536, 65_536, 0, r));
            if h == INVALID_HANDLE_VALUE { Err(io::Error::last_os_error()) } else { Ok(OwnedHandle::from_raw_handle(h)) }
        }
    }
    /// Waits for the next one. There is always one door made before this one is given away, so the name is never free.
    pub fn wait(&mut self) -> io::Result<(File, Caller)> {
        let h = self.next.as_raw_handle();
        // SAFETY: the door is ours and open.
        if unsafe { ConnectNamedPipe(h, null_mut()) } == 0 {
            let e = io::Error::last_os_error();
            if e.raw_os_error() != Some(ERROR_PIPE_CONNECTED as i32) {
                self.next = Hall::one(&self.name, &self.rules, 0)?;
                return Err(e);
            }
        }
        let next = Hall::one(&self.name, &self.rules, 0)?;
        let came = File::from(std::mem::replace(&mut self.next, next));
        let who = caller(&came)?;
        Ok((came, who))
    }
}

struct Handle(HANDLE);
impl Drop for Handle {
    fn drop(&mut self) {
        // SAFETY: it is ours and closed once.
        unsafe { CloseHandle(self.0) };
    }
}

fn of(process: HANDLE) -> io::Result<(String, u32)> {
    let mut t: HANDLE = null_mut();
    // SAFETY: the process is open. `room` is aligned and as large as is said, and the SID inside of it is read while it lives.
    unsafe {
        if OpenProcessToken(process, TOKEN_QUERY, &mut t) == 0 {
            return Err(io::Error::last_os_error());
        }
        let t = Handle(t);
        let (mut room, mut n, mut session) = ([0u64; 64], 0, 0u32);
        if GetTokenInformation(t.0, TokenUser, room.as_mut_ptr().cast(), 512, &mut n) == 0 || GetTokenInformation(t.0, TokenSessionId, (&raw mut session).cast(), 4, &mut n) == 0 {
            return Err(io::Error::last_os_error());
        }
        Ok((sid((*room.as_ptr().cast::<TOKEN_USER>()).User.Sid)?, session))
    }
}

/// # Safety
/// s is a SID that lives through the call.
unsafe fn sid(s: PSID) -> io::Result<String> {
    let mut words = null_mut();
    // SAFETY: who calls says that the SID lives; the words that come are of LocalFree.
    unsafe { if ConvertSidToStringSidW(s, &mut words) == 0 { Err(io::Error::last_os_error()) } else { Ok(taken(words)) } }
}

/// The account of Windows that this program runs in.
pub fn me() -> io::Result<String> {
    // SAFETY: this one is always open, and does not have to be closed.
    of(unsafe { GetCurrentProcess() }).map(|(user, _)| user)
}

fn caller(pipe: &File) -> io::Result<Caller> {
    let (mut id, mut room, mut n) = (0, [0u16; 1024], 1024);
    // SAFETY: the pipe is open, and what is written has the size that is said.
    unsafe {
        if GetNamedPipeClientProcessId(pipe.as_raw_handle(), &mut id) == 0 {
            return Err(io::Error::last_os_error());
        }
        let p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, id);
        if p.is_null() {
            return Err(io::Error::last_os_error());
        }
        let p = Handle(p);
        if QueryFullProcessImageNameW(p.0, 0, room.as_mut_ptr(), &mut n) == 0 {
            return Err(io::Error::last_os_error());
        }
        let (user, session) = of(p.0)?;
        Ok(Caller { file: String::from_utf16_lossy(&room[..n as usize]), user, session })
    }
}

/// Goes in, and only stays when the one inside is who it should be: the owner of the pipe is written by Windows.
pub fn enter(name: &str, owner: &str) -> io::Result<File> {
    let name = format!(r"\\.\pipe\{name}");
    let mut tries = 0;
    let pipe = loop {
        // Identification only: who answers cannot act as who asks.
        match std::fs::OpenOptions::new().access_mode(TALK).security_qos_flags(0x0001_0000).open(&name) {
            Ok(f) => break f,
            Err(e) if e.raw_os_error() == Some(ERROR_PIPE_BUSY as i32) && tries < 50 => {
                tries += 1;
                std::thread::sleep(std::time::Duration::from_millis(40));
            }
            Err(e) => return Err(e),
        }
    };
    let (mut who, mut all): (PSID, PSECURITY_DESCRIPTOR) = (null_mut(), null_mut());
    // SAFETY: the pipe is open; the SID is inside of `all`, that is given back after it was read.
    let said = unsafe {
        let code = GetSecurityInfo(pipe.as_raw_handle(), SE_KERNEL_OBJECT, OWNER_SECURITY_INFORMATION, &mut who, null_mut(), null_mut(), null_mut(), &mut all);
        if code != 0 {
            return Err(io::Error::from_raw_os_error(code as i32));
        }
        let said = sid(who);
        LocalFree(all.cast());
        said?
    };
    if said == owner { Ok(pipe) } else { Err(io::Error::new(io::ErrorKind::PermissionDenied, "another program is answering in the place of this one")) }
}

/// A folder that only Windows itself reads. One that was already there is only used when it is exactly so: any program can make a folder in
/// ProgramData before us, and would be its owner.
pub fn room(at: &Path) -> io::Result<()> {
    let name: Vec<u16> = std::os::windows::ffi::OsStrExt::encode_wide(at.as_os_str()).chain([0]).collect();
    let rules = Rules::new(&format!("O:SY{ROOM}"))?;
    // SAFETY: the name and the rules live through the calls; what comes back is given back.
    unsafe {
        if rules.with(|r| CreateDirectoryW(name.as_ptr(), r)) != 0 {
            return Ok(());
        }
        let e = io::Error::last_os_error();
        if e.raw_os_error() != Some(ERROR_ALREADY_EXISTS as i32) {
            return Err(e);
        }
        let kind = GetFileAttributesW(name.as_ptr());
        let (mut all, mut words): (PSECURITY_DESCRIPTOR, *mut u16) = (null_mut(), null_mut());
        let what = OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION;
        let code = GetNamedSecurityInfoW(name.as_ptr(), SE_FILE_OBJECT, what, null_mut(), null_mut(), null_mut(), null_mut(), &mut all);
        if code != 0 {
            return Err(io::Error::from_raw_os_error(code as i32));
        }
        let good = ConvertSecurityDescriptorToStringSecurityDescriptorW(all, SDDL_REVISION_1, what, &mut words, null_mut()) != 0;
        LocalFree(all.cast());
        let said = taken(words);
        let same = said.strip_prefix("O:SY").is_some_and(|d| d.replace("D:PAI", "D:P") == ROOM);
        if good && same && kind != INVALID_FILE_ATTRIBUTES && kind & FILE_ATTRIBUTE_REPARSE_POINT == 0 {
            Ok(())
        } else {
            Err(io::Error::new(io::ErrorKind::PermissionDenied, format!("this folder is not only of Windows: {said}")))
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::{Read, Write};

    #[test]
    fn who_comes_in_is_known_and_who_answers_too() {
        let (name, me) = (format!("boxbox-teste-{}", std::process::id()), me().expect("an account"));
        let rules = format!("O:{me}D:P(A;;GA;;;{me})");
        let mut hall = Hall::open(&name, &rules).expect("a hall");
        assert!(Hall::open(&name, &rules).is_err(), "somebody already has this name");
        let there = std::thread::spawn({
            let (name, me) = (name.clone(), me.clone());
            move || {
                assert!(enter(&name, SYSTEM).is_err(), "it is not Windows who answers");
                let mut f = enter(&name, &me).expect("it goes in");
                f.write_all(b"oi").expect("it says");
                let mut b = [0; 2];
                f.read_exact(&mut b).expect("it hears");
                b
            }
        });
        drop(hall.wait());
        let (mut f, who) = hall.wait().expect("somebody came");
        let mut b = [0; 2];
        f.read_exact(&mut b).expect("it hears");
        f.write_all(b"ei").expect("it says");
        assert_eq!((&there.join().expect("nobody fell"), &b), (b"ei", b"oi"));
        let mine = std::env::current_exe().expect("a file");
        assert_eq!((who.user, Path::new(&who.file).file_name()), (me, mine.file_name()));
    }

    #[test]
    fn a_folder_of_somebody_else_is_not_used() {
        let at = std::env::temp_dir().join(format!("boxbox-sala-{}", std::process::id()));
        std::fs::create_dir_all(&at).expect("a folder");
        assert!(room(&at).is_err());
        std::fs::remove_dir(&at).expect("it goes away");
    }
}
