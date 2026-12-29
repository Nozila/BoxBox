//! The mouse and the keyboard, borrowed. What goes down is written down first, and goes up no matter what: `Fingers` of
//! src/Fingers.cs.
use std::mem::{size_of, zeroed};
use windows_sys::Win32::Foundation::POINT;
use windows_sys::Win32::System::SystemInformation::GetTickCount;
use windows_sys::Win32::UI::Input::KeyboardAndMouse::{
    GetLastInputInfo, SendInput, INPUT, INPUT_KEYBOARD, INPUT_MOUSE, KEYEVENTF_EXTENDEDKEY, KEYEVENTF_KEYUP, KEYEVENTF_UNICODE, LASTINPUTINFO,
    MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP, MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP, MOUSEEVENTF_WHEEL,
};
use windows_sys::Win32::UI::WindowsAndMessaging::{GetCursorPos, GetSystemMetrics, SetCursorPos, SM_SWAPBUTTON};

/// How the other parts of Box Box know that it was not the person. The same of src/Reach.cs.
const MARK: usize = 0x0B_0B05;
/// How long without the person touching anything is having let go.
const CALM: u32 = 700;

#[derive(Debug, Clone, Copy)]
enum Event {
    Key(u8, bool),
    /// A letter by itself, whatever the keyboard is. It holds no key.
    Letter(u16, bool),
    Button(bool, bool),
    Wheel(i32),
    /// Nothing: Windows only lets the last program that did something bring a window to the front.
    Nothing,
}

/// The keys that a keyboard has twice, and this is the one that is not of the numbers.
fn far(k: u8) -> bool {
    matches!(k, 33..=46 | 91 | 173..=179)
}

fn made(e: Event) -> INPUT {
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut i: INPUT = unsafe { zeroed() };
    i.r#type = INPUT_MOUSE;
    let up = |up: bool| if up { KEYEVENTF_KEYUP } else { 0 };
    match e {
        Event::Key(k, lifts) => {
            i.r#type = INPUT_KEYBOARD;
            i.Anonymous.ki.wVk = u16::from(k);
            i.Anonymous.ki.dwFlags = up(lifts) | if far(k) { KEYEVENTF_EXTENDEDKEY } else { 0 };
            i.Anonymous.ki.dwExtraInfo = MARK;
        }
        Event::Letter(c, lifts) => {
            i.r#type = INPUT_KEYBOARD;
            i.Anonymous.ki.wScan = c;
            i.Anonymous.ki.dwFlags = up(lifts) | KEYEVENTF_UNICODE;
            i.Anonymous.ki.dwExtraInfo = MARK;
        }
        Event::Button(right, lifts) => {
            i.Anonymous.mi.dwFlags = match (right, lifts) {
                (false, false) => MOUSEEVENTF_LEFTDOWN,
                (false, true) => MOUSEEVENTF_LEFTUP,
                (true, false) => MOUSEEVENTF_RIGHTDOWN,
                (true, true) => MOUSEEVENTF_RIGHTUP,
            };
            i.Anonymous.mi.dwExtraInfo = MARK;
        }
        Event::Wheel(n) => {
            i.Anonymous.mi.dwFlags = MOUSEEVENTF_WHEEL;
            i.Anonymous.mi.mouseData = n as _;
            i.Anonymous.mi.dwExtraInfo = MARK;
        }
        Event::Nothing => i.Anonymous.mi.dwExtraInfo = MARK,
    }
    i
}

/// How many of them Windows took.
fn post(l: &[Event]) -> usize {
    let all: Vec<INPUT> = l.iter().map(|e| made(*e)).collect();
    // SAFETY: there are this many, each one of this size, and they live through the call.
    unsafe { SendInput(all.len() as u32, all.as_ptr(), size_of::<INPUT>() as i32) as usize }
}

#[derive(Default)]
pub(super) struct Hand {
    /// The keys that are down, in the order they went.
    held: Vec<u8>,
    /// When it last did something, by the clock of Windows.
    last: u32,
}

impl Hand {
    /// All of it or nothing: what only half of it left down goes up now.
    fn send(&mut self, l: &[Event]) -> bool {
        let n = post(l);
        if n < l.len() {
            for e in l[..n].iter().rev() {
                let (down, up) = match *e {
                    Event::Key(k, false) => (true, Event::Key(k, true)),
                    Event::Button(r, false) => (true, Event::Button(r, true)),
                    _ => (false, Event::Nothing),
                };
                let went = l[..n].iter().any(|x| matches!((x, up), (Event::Key(a, true), Event::Key(b, _)) if *a == b) || matches!((x, up), (Event::Button(a, true), Event::Button(b, _)) if *a == b));
                if down && !went {
                    post(&[up]);
                }
            }
        }
        // SAFETY: it takes nothing.
        self.last = unsafe { GetTickCount() };
        n == l.len()
    }

    pub(super) fn nudge(&mut self) {
        self.send(&[Event::Nothing]);
    }

    /// The keys together, down in this order and up in the other.
    pub(super) fn press(&mut self, keys: &[u8]) -> bool {
        let down = keys.iter().map(|k| Event::Key(*k, false));
        self.send(&down.chain(keys.iter().rev().map(|k| Event::Key(*k, true))).collect::<Vec<_>>())
    }

    pub(super) fn letters(&mut self, text: &str) -> bool {
        self.send(&text.encode_utf16().flat_map(|c| [Event::Letter(c, false), Event::Letter(c, true)]).collect::<Vec<_>>())
    }

    pub(super) fn hold(&mut self, key: u8) -> bool {
        let good = self.send(&[Event::Key(key, false)]);
        if good && !self.held.contains(&key) {
            self.held.push(key);
        }
        good
    }

    /// What Windows refuses the first time is tried again.
    pub(super) fn release(&mut self) {
        for i in 0..4 {
            if i > 0 && !self.held.is_empty() {
                super::windows::rest(20);
            }
            let held = std::mem::take(&mut self.held);
            self.held = held.into_iter().rev().filter(|k| !self.send(&[Event::Key(*k, true)])).collect();
            self.held.reverse();
        }
    }

    /// Clicks there, and the mouse goes back to where the person had it.
    pub(super) fn click(&mut self, (x, y): (i32, i32), times: u32, right: bool) -> bool {
        // SAFETY: it only asks for a number. With the buttons swapped, for the left hand, the main one is the right one.
        let right = right != (unsafe { GetSystemMetrics(SM_SWAPBUTTON) } != 0);
        let l: Vec<Event> = (0..times).flat_map(|_| [Event::Button(right, false), Event::Button(right, true)]).collect();
        self.away((x, y), |hand| {
            super::windows::rest(12);
            let good = hand.send(&l);
            super::windows::rest(if right { 120 } else { 25 });
            good
        })
    }

    pub(super) fn wheel(&mut self, at: (i32, i32), down: bool, times: u32) -> bool {
        let n = times as i32 * if down { -120 } else { 120 };
        self.away(at, |hand| {
            let good = hand.send(&[Event::Wheel(n)]);
            super::windows::rest(20);
            good
        })
    }

    fn away(&mut self, (x, y): (i32, i32), act: impl FnOnce(&mut Hand) -> bool) -> bool {
        let mut was = POINT { x: 0, y: 0 };
        // SAFETY: `was` is ours and lives through the call; the other only takes numbers.
        let known = unsafe { GetCursorPos(&mut was) != 0 && SetCursorPos(x, y) != 0 };
        let good = known && act(self);
        if known {
            // SAFETY: it only takes numbers.
            unsafe { SetCursorPos(was.x, was.y) };
        }
        good
    }

    /// The person is not using the mouse nor the keyboard. What was done here does not count.
    pub(super) fn calm(&self) -> bool {
        let mut l = LASTINPUTINFO { cbSize: size_of::<LASTINPUTINFO>() as u32, dwTime: 0 };
        // SAFETY: `l` is ours, says its own size and lives through the call; the other takes nothing.
        let (good, now) = unsafe { (GetLastInputInfo(&mut l) != 0, GetTickCount()) };
        let ours = self.last != 0 && self.last.wrapping_sub(l.dwTime) < u32::MAX / 2 || self.last != 0 && l.dwTime.wrapping_sub(self.last) < 50;
        !good || ours || now.wrapping_sub(l.dwTime) > CALM
    }
}

impl Drop for Hand {
    fn drop(&mut self) {
        self.release();
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Nothing is sent: only what would be.
    #[test]
    fn each_event_is_what_windows_expects() {
        let key = made(Event::Key(46, true));
        // SAFETY: it was made as a key, and both are plain numbers.
        let k = unsafe { key.Anonymous.ki };
        assert_eq!((key.r#type, k.wVk, k.dwFlags, k.dwExtraInfo), (INPUT_KEYBOARD, 46, KEYEVENTF_KEYUP | KEYEVENTF_EXTENDEDKEY, MARK));
        // SAFETY: as above.
        let k = unsafe { made(Event::Letter(0xE9, false)).Anonymous.ki };
        assert_eq!((k.wVk, k.wScan, k.dwFlags), (0, 0xE9, KEYEVENTF_UNICODE));
        // SAFETY: it was made as something of the mouse.
        let m = unsafe { made(Event::Wheel(-240)).Anonymous.mi };
        assert_eq!((m.mouseData as i32, m.dwFlags), (-240, MOUSEEVENTF_WHEEL));
        assert!(!far(b'A') && far(37) && far(91) && !far(16));
    }
}
