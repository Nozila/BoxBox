//! Puts something in the clipboard that should not stay: out of the history (Win+V) and of the cloud, and taken away later if it is still
//! there. While it is there any program of the person can read it, and there is no way around that.
use std::io;
use std::ptr::null_mut;
use windows_sys::Win32::Foundation::{GlobalFree, HGLOBAL};
use windows_sys::Win32::System::DataExchange::{CloseClipboard, EmptyClipboard, GetClipboardSequenceNumber, OpenClipboard, RegisterClipboardFormatW, SetClipboardData};
use windows_sys::Win32::System::Memory::{GlobalAlloc, GlobalLock, GlobalUnlock, GMEM_MOVEABLE};

const TEXT: u32 = 13;
/// https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats: with zero in the last two, neither history nor cloud.
const MARKS: [&str; 3] = ["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"];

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
pub fn put(text: &str) -> io::Result<u32> {
    let _open = Open::new()?;
    // SAFETY: it is open.
    if unsafe { EmptyClipboard() } == 0 {
        return Err(io::Error::last_os_error());
    }
    for mark in MARKS {
        let name: Vec<u16> = mark.encode_utf16().chain([0]).collect();
        // SAFETY: the name ends in zero and lives through the call.
        let format = unsafe { RegisterClipboardFormatW(name.as_ptr()) };
        if format == 0 {
            return Err(io::Error::last_os_error());
        }
        give(format, &0u32.to_le_bytes())?;
    }
    let mut words: Vec<u8> = Vec::with_capacity(text.len() * 2 + 2);
    text.encode_utf16().chain([0]).for_each(|c| words.extend_from_slice(&c.to_le_bytes()));
    let r = give(TEXT, &words);
    words.iter_mut().for_each(|b| *b = 0);
    std::hint::black_box(&words);
    r?;
    // SAFETY: it takes nothing.
    Ok(unsafe { GetClipboardSequenceNumber() })
}

/// Empties it, only when nobody copied another thing after. True when it is not there any more.
pub fn forget(count: u32) -> bool {
    let Ok(_open) = Open::new() else { return false };
    // SAFETY: it is open, so nobody changes it between the question and the answer.
    unsafe { GetClipboardSequenceNumber() != count || EmptyClipboard() != 0 }
}

#[cfg(test)]
mod tests {
    use super::*;
    use windows_sys::Win32::System::DataExchange::{GetClipboardData, IsClipboardFormatAvailable};

    fn there(format: u32) -> bool {
        // SAFETY: it only takes a number.
        unsafe { IsClipboardFormatAvailable(format) != 0 }
    }

    /// It changes what is copied, so it only runs where nobody is.
    #[test]
    #[ignore = "it uses the clipboard of the computer"]
    fn the_real_clipboard_keeps_it_apart_and_lets_it_go() {
        let count = put("Lua Torta, é").expect("it goes in");
        assert!(there(TEXT));
        for mark in MARKS {
            let name: Vec<u16> = mark.encode_utf16().chain([0]).collect();
            let _open = Open::new().expect("it opens");
            // SAFETY: the name ends in zero; the clipboard is open, and the four bytes are read before it closes.
            let said = unsafe {
                let data = GetClipboardData(RegisterClipboardFormatW(name.as_ptr()));
                assert!(!data.is_null(), "{mark}");
                let n = *GlobalLock(data).cast::<u32>();
                GlobalUnlock(data);
                n
            };
            assert_eq!(said, 0, "{mark}");
        }
        let other = put("outra coisa").expect("it goes in");
        assert!(forget(count) && there(TEXT), "what was copied after stays");
        assert!(forget(other) && !there(TEXT));
    }
}
