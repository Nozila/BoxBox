//! What was copied, only to read it.
use windows_sys::Win32::System::DataExchange::{CloseClipboard, GetClipboardData, GetClipboardSequenceNumber, IsClipboardFormatAvailable, OpenClipboard, RegisterClipboardFormatW};
use windows_sys::Win32::System::Memory::{GlobalLock, GlobalSize, GlobalUnlock};

const TEXT: u32 = 13;
/// How the programs that keep passwords mark what they copy.
const PRIVATE: [&str; 3] = ["ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore", "CanIncludeInClipboardHistory"];
/// Nobody copies this much to be read here.
const MOST: usize = 4 << 20;

pub(super) fn count() -> u64 {
    // SAFETY: it takes nothing.
    u64::from(unsafe { GetClipboardSequenceNumber() })
}

/// Closes what was opened, whatever happens in between.
struct Open;

impl Drop for Open {
    fn drop(&mut self) {
        // SAFETY: it only exists after it was opened by this thread.
        unsafe { CloseClipboard() };
    }
}

fn has(format: u32) -> bool {
    // SAFETY: it only takes a number.
    unsafe { IsClipboardFormatAvailable(format) != 0 }
}

pub(super) fn text() -> Option<String> {
    let marked = PRIVATE.iter().any(|name| {
        let name: Vec<u16> = name.encode_utf16().chain([0]).collect();
        // SAFETY: the name ends in zero and lives through the call.
        has(unsafe { RegisterClipboardFormatW(name.as_ptr()) })
    });
    if marked || !has(TEXT) {
        return None;
    }
    // Another program may be using it at this moment.
    let _open = (0..4).find_map(|i| {
        if i > 0 {
            super::windows::rest(40);
        }
        // SAFETY: with no window it is only opened for this thread, and `Open` closes it.
        (unsafe { OpenClipboard(std::ptr::null_mut()) } != 0).then_some(Open)
    })?;
    // SAFETY: it is open. What comes is of the clipboard and lives until it is closed, and is let go of before that. No more than its
    // own size is read.
    unsafe {
        let all = GetClipboardData(TEXT);
        let at = if all.is_null() { return None } else { GlobalLock(all).cast::<u16>() };
        if at.is_null() {
            return None;
        }
        let words = std::slice::from_raw_parts(at, (GlobalSize(all) / 2).min(MOST));
        let text = String::from_utf16_lossy(words.split(|c| *c == 0).next().unwrap_or(&[]));
        GlobalUnlock(all);
        Some(text)
    }
}
