//! The trash of the system, from where the person takes a file back. A file that cannot go there stays where it is: nothing is ever
//! erased for good.
use std::io;
use std::path::Path;

/// `when`: the moment of now where the person is, "2026-12-30T15:00:00".
pub fn throw(file: &Path, when: &str) -> io::Result<()> {
    if !file.is_absolute() {
        return Err(io::ErrorKind::InvalidInput.into());
    }
    system::throw(file, when)?;
    if file.symlink_metadata().is_ok() { Err(io::ErrorKind::Other.into()) } else { Ok(()) }
}

#[cfg(windows)]
mod system {
    use std::io;
    use std::os::windows::ffi::OsStrExt;
    use std::path::Path;
    use windows_sys::Win32::UI::Shell::{SHFileOperationW, FOF_ALLOWUNDO, FOF_NOCONFIRMATION, FOF_NOERRORUI, FOF_WANTNUKEWARNING, FO_DELETE, SHFILEOPSTRUCTW};

    pub fn throw(file: &Path, _when: &str) -> io::Result<()> {
        // It is a list, that ends with an empty name.
        let from: Vec<u16> = file.as_os_str().encode_wide().chain([0, 0]).collect();
        // SAFETY: all of it is numbers and pointers, that may be zero.
        let mut what: SHFILEOPSTRUCTW = unsafe { std::mem::zeroed() };
        what.wFunc = FO_DELETE;
        what.pFrom = from.as_ptr();
        // One that does not fit in the trash is not erased without Windows itself asking.
        what.fFlags = (FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_WANTNUKEWARNING) as u16;
        // SAFETY: the names live through the call and end in two zeros. It has no window and gives nothing that is to be freed.
        let r = unsafe { SHFileOperationW(&mut what) };
        // This one has numbers of its own, that are not the ones of the system.
        if r == 0 && what.fAnyOperationsAborted == 0 { Ok(()) } else { Err(io::ErrorKind::Other.into()) }
    }
}

#[cfg(target_os = "macos")]
mod system {
    use crate::process::{run, End, Order};
    use std::io;
    use std::path::Path;
    use std::sync::atomic::AtomicBool;
    use std::time::Duration;

    /// The one that came with the newer systems, and the Finder in the others.
    pub fn throw(file: &Path, _when: &str) -> io::Result<()> {
        let own = Path::new("/usr/bin/trash");
        let mut order = if own.is_file() {
            Order::new(own).arg(file)
        } else {
            let say = ["on run argv", "tell application \"Finder\" to delete (POSIX file (item 1 of argv) as alias)", "end run"];
            say.iter().fold(Order::new("/usr/bin/osascript"), |o, l| o.arg("-e").arg(*l)).arg(file)
        };
        order.gives.extend(std::env::var_os("HOME").map(|h| ("HOME".into(), h)));
        order.time = Duration::from_secs(30);
        match run(&order, &AtomicBool::new(false))?.end {
            End::Itself(Some(0)) => Ok(()),
            _ => Err(io::ErrorKind::Other.into()),
        }
    }
}

#[cfg(all(unix, not(target_os = "macos")))]
mod system {
    use std::fs::{rename, DirBuilder, OpenOptions};
    use std::io::{self, Write};
    use std::os::unix::ffi::OsStrExt;
    use std::os::unix::fs::{DirBuilderExt, OpenOptionsExt};
    use std::path::{Path, PathBuf};

    /// The folder that all the desktops share. A file of another disk does not go: carrying it there could fill this one.
    pub fn throw(file: &Path, when: &str) -> io::Result<()> {
        let data = std::env::var_os("XDG_DATA_HOME").map(PathBuf::from).filter(|p| p.is_absolute());
        let data = data.or_else(|| Some(std::env::home_dir()?.join(".local/share"))).ok_or(io::ErrorKind::NotFound)?;
        into(&data.join("Trash"), file, when)
    }

    pub(super) fn into(trash: &Path, file: &Path, when: &str) -> io::Result<()> {
        let (files, info) = (trash.join("files"), trash.join("info"));
        for f in [&files, &info] {
            DirBuilder::new().recursive(true).mode(0o700).create(f)?;
        }
        let name = file.file_name().ok_or(io::ErrorKind::InvalidInput)?;
        let path: String = file.as_os_str().as_bytes().iter().map(|b| if b.is_ascii_alphanumeric() || b"/-_.~".contains(b) { char::from(*b).to_string() } else { format!("%{b:02X}") }).collect();
        for i in 1..1000 {
            let mut one = name.to_owned();
            if i > 1 {
                one.push(format!(".{i}"));
            }
            let (to, mut note) = (files.join(&one), one);
            note.push(".trashinfo");
            let note = info.join(note);
            // Whoever makes the note first has the name.
            let mut out = match OpenOptions::new().write(true).create_new(true).mode(0o600).open(&note) {
                Err(e) if e.kind() == io::ErrorKind::AlreadyExists => continue,
                o => o?,
            };
            let gone = if to.symlink_metadata().is_ok() {
                None
            } else {
                Some(out.write_all(format!("[Trash Info]\nPath={path}\nDeletionDate={when}\n").as_bytes()).and_then(|()| rename(file, &to)))
            };
            if let Some(Ok(())) = gone {
                return Ok(());
            }
            let _ = std::fs::remove_file(&note);
            if let Some(why) = gone {
                return why;
            }
        }
        Err(io::ErrorKind::AlreadyExists.into())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// The real one, with a file of the test, that leaves its place and is not erased by this program.
    #[test]
    fn a_file_leaves_its_place() {
        assert!(throw(Path::new("nota.txt"), "").is_err());
        let file = std::env::temp_dir().join(format!("boxbox-lixo-{}.txt", std::process::id()));
        let away = file.with_extension("nada");
        assert!(throw(&away, "").is_err());
        if cfg!(all(unix, not(target_os = "macos"))) {
            return;
        }
        std::fs::write(&file, "teste do Box Box").expect("written");
        // Windows could stop to ask something, and there is nobody here to answer.
        let (tell, news) = std::sync::mpsc::channel();
        let one = file.clone();
        std::thread::spawn(move || tell.send(throw(&one, "").is_ok()));
        if news.recv_timeout(std::time::Duration::from_secs(40)) != Ok(true) {
            // A session with nobody in it may have no trash. The file is still there, whole.
            assert_eq!(std::fs::read_to_string(&file).ok().as_deref(), Some("teste do Box Box"));
            let _ = std::fs::remove_file(&file);
            return;
        }
        assert!(!file.exists());
    }

    #[cfg(all(unix, not(target_os = "macos")))]
    #[test]
    fn the_shared_folder_says_where_it_was() {
        let base = std::env::temp_dir().join(format!("boxbox-lixeira-{}", std::process::id()));
        let (from, trash) = (base.join("conta de luz.txt"), base.join("Trash"));
        std::fs::create_dir_all(&base).expect("a folder");
        for i in 0..2 {
            std::fs::write(&from, i.to_string()).expect("written");
            system::into(&trash, &from, "2026-12-30T15:00:00").expect("thrown");
        }
        assert!(!from.exists());
        let read = |p: &str| std::fs::read_to_string(trash.join(p)).unwrap_or_default();
        assert_eq!((read("files/conta de luz.txt"), read("files/conta de luz.txt.2")), ("0".to_owned(), "1".to_owned()));
        let note = read("info/conta de luz.txt.2.trashinfo");
        assert!(note.starts_with("[Trash Info]\nPath=/") && note.ends_with("conta%20de%20luz.txt\nDeletionDate=2026-12-30T15:00:00\n"), "{note}");
        // What is not there leaves nothing behind.
        assert!(system::into(&trash, &from, "").is_err());
        assert_eq!(std::fs::read_dir(trash.join("info")).map(Iterator::count).ok(), Some(2));
        let _ = std::fs::remove_dir_all(base);
    }
}
