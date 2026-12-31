//! Puts something in the clipboard that should not stay: out of the history (Win+V) and of the cloud, and taken away later if it is still
//! there. While it is there any program of the person can read it, and there is no way around that.
use std::io;
use std::ptr::null_mut;
use windows_sys::Win32::Foundation::{GlobalFree, HGLOBAL};
use windows_sys::Win32::System::DataExchange::{CloseClipboard, EmptyClipboard, GetClipboardData, OpenClipboard, RegisterClipboardFormatW, SetClipboardData};
use windows_sys::Win32::System::Memory::{GlobalAlloc, GlobalLock, GlobalSize, GlobalUnlock, GMEM_MOVEABLE};

const TEXT: u32 = 13;
/// https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats: with zero in the last two, neither history nor cloud.
const MARKS: [&str; 3] = ["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"];
/// Says that what is there is ours, and which one. The number that Windows counts does not serve: it still moves when the clipboard
/// closes, and nothing would ever be taken away.
const OURS: &str = "BoxBox.Cofre.Copia";
pub type Token = [u8; 16];

fn named(name: &str) -> io::Result<u32> {
    let name: Vec<u16> = name.encode_utf16().chain([0]).collect();
    // SAFETY: the name ends in zero and lives through the call.
    match unsafe { RegisterClipboardFormatW(name.as_ptr()) } {
        0 => Err(io::Error::last_os_error()),
        n => Ok(n),
    }
}

struct Open;
impl Open {
    fn new() -> io::Result<Open> {
        for i in 0..10 {
            if i > 0 {
                std::thread::sleep(std::time::Duration::from_millis(30));
            }
            // SAFETY: with no window it is only opened for this thread, and `Drop` closes it.
            if unsafe { OpenClipboard(null_mut()) } != 0 {
                return Ok(Open);
            }
        }
        Err(io::Error::last_os_error())
    }
}
impl Drop for Open {
    fn drop(&mut self) {
        // SAFETY: it only exists after it was opened by this thread.
        unsafe { CloseClipboard() };
    }
}

fn give(format: u32, bytes: &[u8]) -> io::Result<()> {
    // SAFETY: the piece has the size of what is copied to it. When Windows takes it, it is of Windows; when not, it is let go here.
    unsafe {
        let piece: HGLOBAL = GlobalAlloc(GMEM_MOVEABLE, bytes.len());
        if piece.is_null() {
            return Err(io::Error::last_os_error());
        }
        let at = GlobalLock(piece).cast::<u8>();
        if at.is_null() {
            let e = io::Error::last_os_error();
            GlobalFree(piece);
            return Err(e);
        }
        std::ptr::copy_nonoverlapping(bytes.as_ptr(), at, bytes.len());
        GlobalUnlock(piece);
        if SetClipboardData(format, piece).is_null() {
            let e = io::Error::last_os_error();
            GlobalFree(piece);
            return Err(e);
        }
    }
    Ok(())
}

/// What comes back is for `forget`. The marks go first: nobody sees the words without them.
pub fn put(text: &str) -> io::Result<Token> {
    let mut token = Token::default();
    crate::random::fill(&mut token)?;
    let _open = Open::new()?;
    // SAFETY: it is open.
    if unsafe { EmptyClipboard() } == 0 {
        return Err(io::Error::last_os_error());
    }
    for mark in MARKS {
        give(named(mark)?, &0u32.to_le_bytes())?;
    }
    give(named(OURS)?, &token)?;
    let mut words: Vec<u8> = Vec::with_capacity(text.len() * 2 + 2);
    text.encode_utf16().chain([0]).for_each(|c| words.extend_from_slice(&c.to_le_bytes()));
    let r = give(TEXT, &words);
    words.iter_mut().for_each(|b| *b = 0);
    std::hint::black_box(&words);
    r.map(|()| token)
}

/// The first bytes of what is there with this name. The clipboard has to be open.
fn first<const N: usize>(_: &Open, format: u32) -> Option<[u8; N]> {
    // SAFETY: it is open, so what comes lives until it is closed; no more is read than its own size.
    unsafe {
        let data = GetClipboardData(format);
        if data.is_null() || GlobalSize(data) < N {
            return None;
        }
        let at = GlobalLock(data).cast::<[u8; N]>();
        if at.is_null() {
            return None;
        }
        let b = at.read_unaligned();
        GlobalUnlock(data);
        Some(b)
    }
}

/// Empties it, only when it still has what was put with this token. True when that is not there any more.
pub fn forget(token: &Token) -> bool {
    let (Ok(open), Ok(ours)) = (Open::new(), named(OURS)) else { return false };
    // SAFETY: it is open, so nobody changes it between the question and the answer.
    first::<16>(&open, ours).as_ref() != Some(token) || unsafe { EmptyClipboard() } != 0
}

#[cfg(test)]
mod tests {
    use super::*;
    use windows_sys::Win32::System::DataExchange::IsClipboardFormatAvailable;

    fn there(format: u32) -> bool {
        // SAFETY: it only takes a number.
        unsafe { IsClipboardFormatAvailable(format) != 0 }
    }

    /// It changes what is copied, so it only runs where nobody is.
    #[test]
    #[ignore = "it uses the clipboard of the computer"]
    fn the_real_clipboard_keeps_it_apart_and_lets_it_go() {
        let one = put("Lua Torta, é").expect("it goes in");
        assert!(there(TEXT));
        for mark in MARKS {
            let open = Open::new().expect("it opens");
            assert_eq!(first::<4>(&open, named(mark).expect("a name")), Some([0; 4]), "{mark}");
        }
        let two = put("outra coisa").expect("it goes in");
        assert!(forget(&one) && there(TEXT), "what was copied after stays");
        assert!(forget(&two) && !there(TEXT), "and this one goes away");
    }
}
