//! The files that more than one program of the house writes: `Store` of src/Library.cs. Each one waits for its turn, the new one is
//! made beside and takes the place of the old one in one step, and who loses the race tries again a little later each time.
use crate::chest;
use boxbox_sistema::turn::{self, Turn};
use std::ffi::OsString;
use std::fs::{copy, create_dir_all, hard_link, metadata, read, remove_file, rename, OpenOptions};
use std::io::{Error, ErrorKind, Result, Write};
use std::path::{absolute, Path, PathBuf};
use std::thread::sleep;
use std::time::Duration;

/// The version before the last one, for what cannot be made again.
pub const COPY: &str = ".copia";
/// One that opened and was not whole.
pub const BROKEN: &str = ".invalido";
/// The new one, before it has its name.
const NEW: &str = ".novo";
/// Each try waits a little more than the one before, so that two that collide do not go on colliding.
const TRIES: u64 = 11;
const TURN: Duration = Duration::from_secs(5);

/// The same name with this at the end.
pub fn beside(file: &Path, end: &str) -> PathBuf {
    let mut name = OsString::from(file);
    name.push(end);
    PathBuf::from(name)
}

/// The name of the turn of a file, that is the same in the C#.
fn name(file: &Path) -> String {
    let whole = absolute(file).unwrap_or_else(|_| file.to_owned());
    let mut h: u64 = 14_695_981_039_346_656_037;
    for c in whole.to_string_lossy().chars() {
        let mut up = c.to_uppercase();
        let c = up.next().filter(|_| up.next().is_none()).unwrap_or(c);
        for unit in c.encode_utf16(&mut [0; 2]) {
            h = (h ^ u64::from(*unit)).wrapping_mul(1_099_511_628_211);
        }
    }
    format!("BoxBox.Guarda.{h:016x}")
}

/// Whoever does not get it in time goes without: a program that hangs does not stop the others from saving. Only for what is of
/// the program: outside of Windows the turn is a file, and none is left beside a drawing in the folder of the person.
pub(crate) fn held(file: &Path) -> Option<Turn> {
    file.extension().filter(|e| ["json", "txt", "dat"].iter().any(|x| e.eq_ignore_ascii_case(x)))?;
    turn::take(&name(file), &beside(file, ".guarda"), TURN).ok()
}

/// It begins and ends as JSON does. After a fall a file can come back with the right size and nothing inside.
pub fn whole(text: &[u8]) -> bool {
    let blank = |b: &&u8| !matches!(b, b' ' | b'\t' | b'\n' | b'\r' | 0xEF | 0xBB | 0xBF);
    let ends = (text.iter().find(blank), text.iter().rfind(blank));
    text.len() > 1 && matches!(ends, (Some(b'{'), Some(b'}')) | (Some(b'['), Some(b']')))
}

/// It opened, and what is inside is not whole. In use by another program at that instant is something else: a history that was fine
/// was announced as damaged because of it.
pub fn spoilt(file: &Path) -> bool {
    match bare(file) {
        Ok(b) => !whole(&b),
        Err(e) => chest::foreign(&e),
    }
}

/// What is inside of a file, closed or not, without waiting for anybody.
fn bare(file: &Path) -> Result<Vec<u8>> {
    read(file).and_then(|b| if chest::covers(file) { chest::open(b) } else { Ok(b) })
}

/// What is there and does not open is kept beside, closed when it has something of the person: the first one of them, and one of another
/// account also when there is a first.
pub fn aside(file: &Path) -> bool {
    let (Ok(b), mut to) = (read(file), beside(file, BROKEN)) else { return false };
    let far = chest::is(&b);
    if to.exists() && far && read(&to).is_ok_and(|had| had != b) {
        to = beside(file, ".invalido-antes");
    }
    let b = if far || !chest::covers(file) { Ok(b) } else { chest::best(&b) };
    let mut how = OpenOptions::new();
    how.write(true).create(true).truncate(true);
    #[cfg(unix)]
    std::os::unix::fs::OpenOptionsExt::mode(&mut how, 0o600);
    b.and_then(|b| how.open(&to)?.write_all(&b)).is_ok()
}

/// What was broken may still be worth something: the first one of them is kept before the good one takes its place.
fn rescue(file: &Path) {
    let json = file.extension().is_some_and(|e| e.eq_ignore_ascii_case("json"));
    if json && metadata(file).is_ok_and(|m| m.len() > 0) && spoilt(file) && (chest::closed(file) || !beside(file, BROKEN).exists()) {
        aside(file);
    }
}

/// Somebody has it open at this very moment. Windows says it in more than one way.
fn busy(e: &Error) -> bool {
    cfg!(windows) && (e.kind() == ErrorKind::PermissionDenied || matches!(e.raw_os_error(), Some(32 | 33 | 1175..=1177)))
}

/// Tries again while it is only somebody else having it open.
pub(crate) fn patient<T>(times: u32, wait: u64, mut what: impl FnMut() -> Result<T>) -> Result<T> {
    let mut i = 0;
    loop {
        match what() {
            Err(e) if busy(&e) && i < times => {
                i += 1;
                sleep(Duration::from_millis(wait));
            }
            r => return r,
        }
    }
}

/// What the file has. None when there is none. In the middle of a swap by another program it is not there for an instant, and
/// when the computer fell in that instant, what was ready beside it takes the place. An error when it is closed and does not open here.
pub fn load(file: &Path) -> Result<Option<Vec<u8>>> {
    let got = kept(file)?;
    if chest::covers(file) { got.map(chest::open).transpose() } else { Ok(got) }
}

/// The words of a file. An error of the kind NotFound when there is none.
pub fn text(file: &Path) -> Result<String> {
    String::from_utf8(load(file)?.ok_or(ErrorKind::NotFound)?).map_err(|_| ErrorKind::InvalidData.into())
}

fn kept(file: &Path) -> Result<Option<Vec<u8>>> {
    let old = beside(file, chest::OLD);
    for i in 0..25 {
        match patient(20, 50, || read(file)) {
            Err(e) if e.kind() == ErrorKind::NotFound => {}
            r => return r.map(Some),
        }
        if !beside(file, NEW).exists() && !beside(file, COPY).exists() && !old.exists() {
            return Ok(None);
        }
        if i < 24 {
            sleep(Duration::from_millis(10));
        }
    }
    let _turn = held(file);
    let new = beside(file, NEW);
    // It fell while the words of before were being closed.
    if !file.exists() && old.exists() {
        rename(&old, file)?;
    }
    if !file.exists() && bare(&new).is_ok_and(|b| whole(&b)) {
        rename(&new, file)?;
    }
    match patient(20, 50, || read(file)) {
        Err(e) if e.kind() == ErrorKind::NotFound => Ok(None),
        r => r.map(Some),
    }
}

/// Writes beside and changes at once, so that the old one is never lost by half. `keep`: the one of before stays as the copy.
pub fn put(file: &Path, what: &[u8], keep: bool) -> Result<()> {
    if let Some(folder) = file.parent() {
        create_dir_all(folder)?;
    }
    let _turn = held(file);
    placed(file, what, keep)
}

/// The same, for who already has the turn of the file.
pub(crate) fn placed(file: &Path, what: &[u8], keep: bool) -> Result<()> {
    let covers = chest::covers(file);
    if covers {
        // What goes to the copy is closed too. One that is closed and does not open now is not written over.
        chest::settle(file);
        if let Err(e) = bare(file) {
            if chest::closed(file) && !chest::foreign(&e) {
                return Err(e);
            }
        }
    }
    rescue(file);
    let body = if covers { chest::best(what)? } else { what.to_vec() };
    let mut i = 0;
    while !once(file, &body, keep, i == TRIES)? {
        sleep(Duration::from_millis(2 + 3 * i));
        i += 1;
    }
    Ok(())
}

/// False when somebody without a turn took the one that was ready: it has to be written again, unless what is there is already
/// this.
fn once(file: &Path, what: &[u8], keep: bool, last: bool) -> Result<bool> {
    let new = beside(file, NEW);
    let mut how = OpenOptions::new();
    how.write(true).create(true).truncate(true);
    // What the person asked for is only theirs.
    #[cfg(unix)]
    std::os::unix::fs::OpenOptionsExt::mode(&mut how, 0o600);
    let mut out = patient(100, 15, || how.open(&new))?;
    let wrote = out.write_all(what).and_then(|()| out.sync_all());
    drop(out);
    if let Err(e) = wrote {
        // Half a file does not stay taking room.
        let _ = remove_file(&new);
        return Err(e);
    }
    if keep && bare(file).is_ok_and(|b| whole(&b)) {
        // The old one gets a second name, and there is never a moment without the first.
        let old = beside(file, COPY);
        let _ = remove_file(&old);
        if hard_link(file, &old).is_err() {
            let _ = copy(file, &old);
        }
    }
    match patient(20, 15, || rename(&new, file)) {
        Ok(()) => Ok(true),
        Err(_) if !new.exists() && read(file).is_ok_and(|b| b == what) => Ok(true),
        Err(_) if !new.exists() && !last => Ok(false),
        Err(e) => {
            let _ = remove_file(&new);
            Err(e)
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn folder(name: &str) -> PathBuf {
        let f = std::env::temp_dir().join(format!("boxbox-guarda-{name}-{}", std::process::id()));
        create_dir_all(&f).expect("a folder");
        f
    }

    /// What the C# makes of this path.
    #[test]
    fn the_turn_has_the_name_of_the_csharp() {
        if cfg!(windows) {
            assert_eq!(name(Path::new(r"C:\Lua Torta\conversa.json")), name(Path::new(r"c:\lua torta\CONVERSA.json")));
        }
        assert!(name(Path::new("a")).len() == 30 && name(Path::new("a")) != name(Path::new("b")));
    }

    #[test]
    fn many_at_once_and_no_half_of_a_file() {
        let folder = folder("disputa");
        let file = folder.join("a.json");
        let write = |who: usize| {
            let file = file.clone();
            std::thread::spawn(move || (0..15).all(|i| put(&file, format!("{{\"{who}\":\"{}\"}}", "x".repeat(i * 900)).as_bytes(), i % 2 == 0).is_ok()))
        };
        let hands: Vec<_> = (0..4).map(write).collect();
        while hands.iter().any(|h| !h.is_finished()) {
            assert!(load(&file).expect("it opens").is_none_or(|b| whole(&b)));
        }
        assert!(hands.into_iter().all(|h| h.join().expect("a hand")));
        assert!(!beside(&file, NEW).exists() && read(beside(&file, COPY)).is_ok_and(|b| whole(&b)));
        let _ = std::fs::remove_dir_all(folder);
    }

    /// One that does not wait for its turn takes the new one away some times, and it is still written.
    #[test]
    fn who_loses_the_race_insists() {
        let folder = folder("insiste");
        let file = folder.join("a.json");
        for i in 0..6 {
            let new = beside(&file, NEW);
            let thief = std::thread::spawn(move || {
                let (mut taken, until) = (0, std::time::Instant::now() + Duration::from_millis(150));
                while taken < 4 && std::time::Instant::now() < until {
                    taken += usize::from(remove_file(&new).is_ok());
                    std::thread::yield_now();
                }
            });
            let what = format!("{{\"a\":{i}}}");
            put(&file, what.as_bytes(), false).expect("it is written");
            assert_eq!(read(&file).expect("it is there"), what.as_bytes());
            thief.join().expect("a thief");
        }
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn what_is_in_use_is_not_broken() {
        let folder = folder("danificado");
        let (file, broken) = (folder.join("a.json"), folder.join("a.json.invalido"));
        assert!(!spoilt(&file));
        std::fs::write(&file, "[1,2]").expect("whole");
        assert!(!spoilt(&file));
        #[cfg(windows)]
        {
            let mut how = OpenOptions::new();
            std::os::windows::fs::OpenOptionsExt::share_mode(&mut how, 0);
            let _open = how.read(true).open(&file).expect("only for this one");
            assert!(read(&file).is_err() && !spoilt(&file));
        }
        put(&file, b"[3]", false).expect("it is written");
        assert!(!broken.exists());
        // The first broken one is the one that is worth something.
        for half in ["[1,", "[2,"] {
            std::fs::write(&file, half).expect("half");
            assert!(spoilt(&file));
            put(&file, b"[3]", false).expect("it is written");
            assert_eq!(read(&broken).expect("kept"), b"[1,");
        }
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn what_a_fall_left_ready_takes_the_place() {
        let folder = folder("queda");
        let file = folder.join("a.json");
        assert_eq!(load(&file).expect("it is not there"), None);
        std::fs::write(beside(&file, NEW), "{\"a\":").expect("half");
        assert_eq!(load(&file).expect("it is not there"), None);
        std::fs::write(beside(&file, NEW), "{\"a\":1}").expect("whole");
        assert_eq!(load(&file).expect("it opens").as_deref(), Some(&b"{\"a\":1}"[..]));
        assert!(file.exists() && !beside(&file, NEW).exists());
        put(&folder.join("casa.png"), b"png", false).expect("it is written");
        assert!(!folder.join("casa.png.guarda.vez").exists());
        put(&file, b"{\"a\":2}", true).expect("it is written");
        assert_eq!(read(beside(&file, COPY)).expect("the one of before"), b"{\"a\":1}");
        let _ = std::fs::remove_dir_all(folder);
    }
}
