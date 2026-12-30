//! What one window draws. It is asked of the window itself, so what is over it or beside it never gets in. `Shot` of src/Hands.cs.
use std::ffi::c_void;
use std::mem::{size_of, zeroed};
use std::ptr::null_mut;
use windows_sys::Win32::Foundation::HWND;
use windows_sys::Win32::Graphics::Gdi::{CreateCompatibleDC, CreateDIBSection, DeleteDC, DeleteObject, GdiFlush, SelectObject, BITMAPINFO, BITMAPINFOHEADER, DIB_RGB_COLORS, HBITMAP, HDC};
use windows_sys::Win32::Storage::Xps::PrintWindow;

/// Also what is drawn by the graphics chip, like the page of a browser. PW_RENDERFULLCONTENT.
const FULL: u32 = 2;
/// The largest side.
const MOST: i32 = 16_384;

/// Something to draw on, that goes away whatever happens.
struct Paper {
    dc: HDC,
    map: HBITMAP,
    dots: *mut c_void,
}

impl Paper {
    fn new(wide: i32, high: i32) -> Option<Paper> {
        // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
        let mut form: BITMAPINFO = unsafe { zeroed() };
        // From top to bottom, with four bytes for each point.
        form.bmiHeader = BITMAPINFOHEADER { biSize: size_of::<BITMAPINFOHEADER>() as u32, biWidth: wide, biHeight: -high, biPlanes: 1, biBitCount: 32, ..form.bmiHeader };
        let mut p = Paper { dc: null_mut(), map: null_mut(), dots: null_mut() };
        // SAFETY: `form` and `p` are ours and live through the calls. What they make is let go of by `Drop`, also by half.
        unsafe {
            p.dc = CreateCompatibleDC(null_mut());
            p.map = CreateDIBSection(p.dc, &form, DIB_RGB_COLORS, &mut p.dots, null_mut(), 0);
            (!p.dc.is_null() && !p.map.is_null() && !p.dots.is_null()).then_some(p)
        }
    }
}

impl Drop for Paper {
    fn drop(&mut self) {
        // SAFETY: they are ours, and Windows takes one that was not made for nothing to do. The one that draws goes first, because what
        // it still holds is not deleted.
        unsafe {
            DeleteDC(self.dc);
            DeleteObject(self.map);
        }
    }
}

/// Three bytes for each point, or None when the window does not draw.
pub(super) fn of(h: HWND, wide: i32, high: i32) -> Option<Vec<u8>> {
    if h.is_null() || !(50..=MOST).contains(&wide) || !(50..=MOST).contains(&high) {
        return None;
    }
    let p = Paper::new(wide, high)?;
    // SAFETY: both are open, and Windows checks the window. What was there before is put back.
    let drew = unsafe {
        let was = SelectObject(p.dc, p.map);
        let drew = PrintWindow(h, p.dc, FULL) != 0;
        GdiFlush();
        SelectObject(p.dc, was);
        drew
    };
    if !drew {
        return None;
    }
    // SAFETY: the paper has this many points of four bytes, nobody draws on it any more, and it lives until the end of this function.
    let all = unsafe { std::slice::from_raw_parts(p.dots.cast::<[u8; 4]>(), wide as usize * high as usize) };
    Some(all.iter().flat_map(|[b, g, r, _]| [*r, *g, *b]).collect())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_paper_is_clean_and_what_is_no_window_does_not_draw() {
        let p = Paper::new(60, 50).expect("a paper");
        // SAFETY: it has this many points, and lives until the end of the test.
        let all = unsafe { std::slice::from_raw_parts(p.dots.cast::<[u8; 4]>(), 3000) };
        assert!(all.iter().all(|d| *d == [0; 4]));
        assert!(of(null_mut(), 60, 50).is_none() && of(1 as HWND, 10, 50).is_none() && of(1 as HWND, 60, 50).is_none());
    }
}
