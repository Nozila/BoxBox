//! What Windows says of where the person is. The others say it by their own tools.
#[cfg(windows)]
use std::mem::zeroed;

/// How far the clock of here is from the one of the world now, in seconds: -10800 for three hours behind.
#[cfg(windows)]
pub fn offset() -> Option<i64> {
    use windows_sys::Win32::System::Time::{GetTimeZoneInformation, TIME_ZONE_INFORMATION};
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut t: TIME_ZONE_INFORMATION = unsafe { zeroed() };
    // SAFETY: `t` is ours and lives through the call.
    let season = match unsafe { GetTimeZoneInformation(&mut t) } {
        0 => 0,
        1 => t.StandardBias,
        2 => t.DaylightBias,
        _ => return None,
    };
    Some(-60 * i64::from(t.Bias + season))
}

/// "pt-BR".
#[cfg(windows)]
pub fn language() -> Option<String> {
    use windows_sys::Win32::Globalization::GetUserDefaultLocaleName;
    let mut b = [0u16; 85];
    // SAFETY: it writes at most the size that is said, in what is ours.
    let n = unsafe { GetUserDefaultLocaleName(b.as_mut_ptr(), b.len() as i32) };
    (n > 1).then(|| String::from_utf16_lossy(&b[..n as usize - 1]))
}

#[cfg(not(windows))]
pub fn offset() -> Option<i64> {
    None
}

#[cfg(not(windows))]
pub fn language() -> Option<String> {
    None
}

#[cfg(test)]
mod tests {
    #[test]
    fn windows_says_where_it_is() {
        assert_eq!((super::offset().is_some(), super::language().is_some()), (cfg!(windows), cfg!(windows)));
        assert!(super::offset().is_none_or(|s| s.abs() <= 14 * 3600));
    }
}
