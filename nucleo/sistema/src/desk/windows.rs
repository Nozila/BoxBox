//! `Hands` of src/Hands.cs, only the part that talks to Windows.
use super::hand::Hand;
use super::kept::Kept;
use super::tree::{Known, Tree};
use super::{clip, picture, shell, Focus, Place, Shortcut, Thing, Way, Window};
use std::collections::HashMap;
use std::ffi::c_void;
use std::mem::{size_of, zeroed};
use std::ptr::null_mut;
use crate::machine::Drawing;
use std::sync::mpsc::{channel, RecvTimeoutError};
use std::sync::{Arc, Mutex, MutexGuard, OnceLock, PoisonError};
use std::thread;
use std::time::{Duration, Instant};
use windows_sys::Win32::Foundation::{CloseHandle, HANDLE, HWND, INVALID_HANDLE_VALUE, LPARAM, POINT, RECT};
use windows_sys::Win32::Graphics::Dwm::{DwmGetWindowAttribute, DWMWA_CLOAKED};
use windows_sys::Win32::Graphics::Gdi::{EnumDisplayMonitors, HDC, HMONITOR};
use windows_sys::Win32::Security::{GetSidSubAuthority, GetSidSubAuthorityCount, GetTokenInformation, TokenIntegrityLevel, TOKEN_MANDATORY_LABEL, TOKEN_QUERY};
use windows_sys::Win32::System::Com::CoIncrementMTAUsage;
use windows_sys::Win32::System::Diagnostics::ToolHelp::{CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W, TH32CS_SNAPPROCESS};
use windows_sys::Win32::System::StationsAndDesktops::{CloseDesktop, OpenInputDesktop};
use windows_sys::Win32::System::Threading::{GetCurrentProcess, GetCurrentProcessId, OpenProcess, OpenProcessToken, QueryFullProcessImageNameW, PROCESS_QUERY_LIMITED_INFORMATION};
use windows_sys::Win32::UI::HiDpi::{SetThreadDpiAwarenessContext, DPI_AWARENESS_CONTEXT, DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2};
use windows_sys::Win32::UI::Shell::{SHQueryUserNotificationState, QUNS_RUNNING_D3D_FULL_SCREEN};
use windows_sys::Win32::UI::WindowsAndMessaging::{
    EnumWindows, GetAncestor, GetClassNameW, GetForegroundWindow, GetGUIThreadInfo, GetLastActivePopup, GetSystemMetrics, GetWindowLongW,
    GetWindowRect, GetWindowTextW, GetWindowThreadProcessId, IsIconic, IsWindowVisible, PostMessageW, SendMessageTimeoutW, SetForegroundWindow, ShowWindow,
    WindowFromPoint, BM_CLICK, GA_ROOT, GUITHREADINFO, GWL_EXSTYLE, GWL_STYLE, SMTO_ABORTIFHUNG, SM_CXSCREEN, SM_CXVIRTUALSCREEN, SM_CYSCREEN,
    SM_CYVIRTUALSCREEN, SM_XVIRTUALSCREEN, SM_YVIRTUALSCREEN, SW_RESTORE,
};

pub(super) fn rest(ms: u64) {
    thread::sleep(Duration::from_millis(ms));
}

/// While it lives, this thread sees real points, also with a different scale on each screen. `Pixels` of src/Pixels.cs.
struct Real(DPI_AWARENESS_CONTEXT);

impl Real {
    fn points() -> Real {
        // SAFETY: it only changes how this thread counts, and `Drop` puts it back on the same thread, because it cannot be sent.
        Real(unsafe { SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2) })
    }
}

impl Drop for Real {
    fn drop(&mut self) {
        if !self.0.is_null() {
            // SAFETY: it is what the system said that this thread had before.
            unsafe { SetThreadDpiAwarenessContext(self.0) };
        }
    }
}

enum Answer<T> {
    Got(T),
    No,
    Late,
}

impl<T> Answer<T> {
    fn got(self) -> Option<T> {
        match self {
            Answer::Got(v) => Some(v),
            _ => None,
        }
    }
}

/// Away from this thread, because another program can take forever to answer.
fn within<T: Send + 'static>(ms: u64, f: impl FnOnce() -> Option<T> + Send + 'static) -> Answer<T> {
    let (send, wait) = channel();
    let went = thread::Builder::new().spawn(move || {
        let _real = Real::points();
        // Nobody waits any more when it is late.
        let _ = send.send(f());
    });
    match went.map(|_| wait.recv_timeout(Duration::from_millis(ms))) {
        Ok(Ok(Some(v))) => Answer::Got(v),
        Ok(Err(RecvTimeoutError::Timeout)) => Answer::Late,
        _ => Answer::No,
    }
}

/// Lets go of what is of another program, away from this thread: while that program is busy, with a box open by the last click for
/// instance, even letting go may wait for it, and nothing says until when.
fn let_go<T: Send + 'static>(what: T) {
    // When there is no thread for it, it is dropped here by the closure that was not run.
    let _ = thread::Builder::new().spawn(move || drop(what));
}

/// The apartment of COM where every thread is, from now until the end of the program.
fn apartment() -> bool {
    static OPEN: OnceLock<bool> = OnceLock::new();
    *OPEN.get_or_init(|| {
        let mut cookie = null_mut();
        // SAFETY: `cookie` is ours and lives through the call. It is never given back, so the objects never lose their place.
        unsafe { CoIncrementMTAUsage(&mut cookie) >= 0 }
    })
}

fn root(h: HWND) -> HWND {
    // SAFETY: Windows checks the window, and gives nothing for one that is gone.
    let r = unsafe { GetAncestor(h, GA_ROOT) };
    if r.is_null() { h } else { r }
}

fn process(h: HWND) -> (u32, u32) {
    let mut id = 0;
    // SAFETY: `id` is ours and lives through the call; Windows checks the window.
    let thread = unsafe { GetWindowThreadProcessId(h, &mut id) };
    (thread, id)
}

fn title(h: HWND) -> String {
    let mut b = [0u16; 300];
    // SAFETY: it writes at most the size that is said, in what is ours.
    let n = unsafe { GetWindowTextW(h, b.as_mut_ptr(), b.len() as i32) };
    String::from_utf16_lossy(&b[..(n.max(0) as usize).min(b.len())])
}

/// The kind of a window, in small letters: "button", "edit". The ones of .NET are called by the name of what they are made of.
fn class(h: HWND) -> String {
    let mut b = [0u16; 120];
    // SAFETY: it writes at most the size that is said, in what is ours; Windows checks the window.
    let n = unsafe { GetClassNameW(h, b.as_mut_ptr(), b.len() as i32) };
    let all = String::from_utf16_lossy(&b[..(n.max(0) as usize).min(b.len())]).to_lowercase();
    all.strip_prefix("windowsforms10.").unwrap_or(&all).to_owned()
}

/// Presses one of the old buttons of Windows without waiting for what it does. None when it is not one of them.
pub(super) fn knock(h: HWND) -> Option<bool> {
    // SAFETY: Windows checks the window, and the message has nothing inside.
    (!h.is_null() && class(h).starts_with("button")).then(|| unsafe { PostMessageW(h, BM_CLICK, 0, 0) != 0 })
}

/// One of the old menus of Windows, open.
pub(super) fn menu(h: HWND) -> bool {
    class(h) == "#32768"
}

fn place(h: HWND) -> Option<Place> {
    let mut r = RECT { left: 0, top: 0, right: 0, bottom: 0 };
    // SAFETY: `r` is ours and lives through the call; Windows checks the window.
    (unsafe { GetWindowRect(h, &mut r) } != 0).then_some(Place { x: r.left, y: r.top, w: r.right - r.left, h: r.bottom - r.top })
}

fn small(h: HWND) -> bool {
    // SAFETY: Windows checks the window.
    unsafe { IsIconic(h) != 0 }
}

fn visible(h: HWND) -> bool {
    // SAFETY: Windows checks the window.
    unsafe { IsWindowVisible(h) != 0 }
}

/// One that a person sees as a window.
fn real(h: HWND) -> bool {
    // SAFETY: Windows checks the window.
    if !visible(h) || unsafe { GetWindowLongW(h, GWL_EXSTYLE) } & 0x80 != 0 {
        return false;
    }
    let mut hidden = 0u32;
    // SAFETY: `hidden` is ours, has the size that is said and lives through the call.
    let told = unsafe { DwmGetWindowAttribute(h, DWMWA_CLOAKED as u32, (&raw mut hidden).cast(), size_of::<u32>() as u32) };
    (told != 0 || hidden == 0) && (small(h) || place(h).is_some_and(|p| p.w > 60 && p.h > 40))
}

/// Every window of the screen, from front to back.
fn all() -> Vec<HWND> {
    unsafe extern "system" fn each(h: HWND, l: LPARAM) -> i32 {
        // SAFETY: it is the list given below, that nobody else touches while the windows are gone through.
        unsafe { (*(l as *mut Vec<HWND>)).push(h) };
        1
    }
    let mut l: Vec<HWND> = Vec::new();
    // SAFETY: `each` has the form that is asked for, and `l` lives through the call, that only ends after the last window.
    unsafe { EnumWindows(Some(each), &raw mut l as LPARAM) };
    l
}

/// Where each monitor is, in real points.
fn walls() -> Vec<Place> {
    unsafe extern "system" fn each(_: HMONITOR, _: HDC, r: *mut RECT, l: LPARAM) -> i32 {
        // SAFETY: Windows gives a place that lives through this call, and the list is the one below, that nobody else touches meanwhile.
        unsafe { (*(l as *mut Vec<Place>)).push(Place { x: (*r).left, y: (*r).top, w: (*r).right - (*r).left, h: (*r).bottom - (*r).top }) };
        1
    }
    let mut l: Vec<Place> = Vec::new();
    // SAFETY: `each` has the form that is asked for, and `l` lives through the call, that only ends after the last monitor.
    unsafe { EnumDisplayMonitors(null_mut(), std::ptr::null(), Some(each), &raw mut l as LPARAM) };
    l
}

/// The name of the program of each process, without ".exe".
fn programs() -> HashMap<u32, String> {
    let mut l = HashMap::new();
    // SAFETY: it only takes numbers, and what comes is closed below.
    let list = unsafe { CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0) };
    if list == INVALID_HANDLE_VALUE {
        return l;
    }
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut e: PROCESSENTRY32W = unsafe { zeroed() };
    e.dwSize = size_of::<PROCESSENTRY32W>() as u32;
    // SAFETY: `list` is open, and `e` is ours, says its own size and lives through the call.
    let mut more = unsafe { Process32FirstW(list, &mut e) } != 0;
    while more {
        let name = String::from_utf16_lossy(e.szExeFile.split(|c| *c == 0).next().unwrap_or(&[]));
        let short = name.len().checked_sub(4).filter(|n| name.is_char_boundary(*n) && name[*n..].eq_ignore_ascii_case(".exe"));
        l.insert(e.th32ProcessID, short.map_or(name.clone(), |n| name[..n].to_owned()));
        // SAFETY: as above.
        more = unsafe { Process32NextW(list, &mut e) } != 0;
    }
    // SAFETY: it is what was opened above, and it is closed once.
    unsafe { CloseHandle(list) };
    l
}

/// The programs that are running, each one once for each process, without ".exe".
pub fn running() -> Vec<String> {
    programs().into_values().collect()
}

/// How high a process is: 0x2000 for the ordinary ones, 0x3000 for administrator. `Level` of src/Fingers.cs.
fn level(process: HANDLE) -> Option<u32> {
    let mut token = null_mut();
    // SAFETY: `token` is ours and lives through the call; Windows checks the process.
    if unsafe { OpenProcessToken(process, TOKEN_QUERY, &mut token) } == 0 {
        return None;
    }
    // In eights, so that the addresses inside are where they have to be. A label is some tens of bytes.
    let (mut room, mut need) = ([0u64; 32], 0);
    // SAFETY: it writes at most the size that is said, in what is ours. The token is open, and is closed once.
    let good = unsafe {
        let good = GetTokenInformation(token, TokenIntegrityLevel, room.as_mut_ptr().cast(), size_of_val(&room) as u32, &mut need);
        CloseHandle(token);
        good
    };
    if good == 0 {
        return None;
    }
    // SAFETY: it went well, so `room` begins with this structure, whose address points inside of `room`, that is still here. The
    // last part of the label is asked only when it has parts.
    unsafe {
        let sid = (*room.as_ptr().cast::<TOKEN_MANDATORY_LABEL>()).Label.Sid;
        let parts = *GetSidSubAuthorityCount(sid);
        (parts > 0).then(|| *GetSidSubAuthority(sid, u32::from(parts) - 1))
    }
}

type Beside = Kept<(Known, Thing)>;

/// For how long an old reading of a window that takes long is still worth something.
const STALE: Duration = Duration::from_secs(10);

fn held(kept: &Mutex<Beside>) -> MutexGuard<'_, Beside> {
    kept.lock().unwrap_or_else(PoisonError::into_inner)
}

/// What is open of the windows of now.
#[derive(Default)]
pub struct Desk {
    hand: Hand,
    tree: Option<Tree>,
    /// What was last read, in order.
    known: Vec<Known>,
    /// What was read of the windows beside.
    kept: Arc<Mutex<Beside>>,
    /// The program whose drawing is being followed.
    drawing: Option<(u32, Drawing, Instant, f64)>,
}

impl Drop for Desk {
    fn drop(&mut self) {
        let_go((std::mem::take(&mut self.known), std::mem::take(&mut *held(&self.kept)), self.tree.take()));
    }
}

impl Desk {
    pub fn new() -> Desk {
        Desk::default()
    }

    fn tree(&mut self) -> Option<Tree> {
        if self.tree.is_none() && apartment() {
            self.tree = within(5000, Tree::new).got();
        }
        self.tree.clone()
    }

    /// Nobody but the person opens it, and what is behind is not seen.
    pub fn locked(&self) -> bool {
        // SAFETY: it only takes numbers, and what comes is closed once.
        unsafe {
            let h = OpenInputDesktop(0, 0, 1);
            if h.is_null() {
                return true;
            }
            CloseDesktop(h);
        }
        false
    }

    /// Something uses the whole screen, the way games do.
    pub fn game(&self) -> bool {
        let mut s = 0;
        // SAFETY: `s` is ours and lives through the call.
        unsafe { SHQueryUserNotificationState(&mut s) >= 0 && s == QUNS_RUNNING_D3D_FULL_SCREEN }
    }

    /// The open windows from front to back, without the ones of this program nor the desktop.
    pub fn windows(&self) -> Vec<Window> {
        let _real = Real::points();
        let (names, mut l) = (programs(), Vec::new());
        // SAFETY: it takes nothing.
        let mine = unsafe { GetCurrentProcessId() };
        for h in all().into_iter().filter(|h| real(*h)) {
            let (title, (_, process)) = (title(h), process(h));
            let app = names.get(&process).cloned().unwrap_or_default();
            if title.is_empty() || process == mine || matches!(app.as_str(), "BoxBox" | "TextInputHost") || app == "explorer" && title == "Program Manager" {
                continue;
            }
            l.push(Window { id: h as u64, title, app, process, small: small(h), place: place(h).unwrap_or_default() });
        }
        l
    }

    /// Menus and lists that are open: windows of the same program that have no title.
    pub fn loose(&self, process_: u32, main: u64) -> Vec<u64> {
        let _real = Real::points();
        let is = |h: &HWND| *h as u64 != main && visible(*h) && process(*h).1 == process_ && place(*h).is_some_and(|p| p.w > 30 && p.h > 20) && title(*h).is_empty();
        all().into_iter().filter(is).take(3).map(|h| h as u64).collect()
    }

    pub fn front(&self) -> u64 {
        // SAFETY: it takes nothing.
        root(unsafe { GetForegroundWindow() }) as u64
    }

    /// The box that this window has open, or itself.
    pub fn popup(&self, id: u64) -> u64 {
        // SAFETY: Windows checks the window.
        unsafe { GetLastActivePopup(id as HWND) as u64 }
    }

    /// Whether it is in front in the end.
    pub fn bring(&mut self, id: u64) -> bool {
        let h = root(id as HWND);
        if h.is_null() {
            return false;
        }
        if self.front() == h as u64 {
            return true;
        }
        if small(h) {
            // SAFETY: Windows checks the window.
            unsafe { ShowWindow(h, SW_RESTORE) };
        }
        self.hand.nudge();
        // SAFETY: Windows checks the window.
        unsafe { SetForegroundWindow(h) };
        (0..25).any(|_| {
            let there = self.front() == h as u64;
            if !there {
                rest(20);
            }
            there
        })
    }

    /// It was opened as administrator, and Windows takes nothing for it from an ordinary program. Not knowing is not a reason to stop.
    pub fn above(&self, id: u64) -> bool {
        // SAFETY: the first gives a number for this same process, and is not closed. The second takes numbers, and is closed once.
        let (mine, theirs) = unsafe {
            let p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, process(id as HWND).1);
            let theirs = if p.is_null() { None } else { level(p) };
            if !p.is_null() {
                CloseHandle(p);
            }
            (level(GetCurrentProcess()), theirs)
        };
        mine.zip(theirs).is_some_and(|(mine, theirs)| theirs > mine)
    }

    /// The process of the window that shows at this point.
    pub fn owner(&self, (x, y): (i32, i32)) -> u32 {
        let _real = Real::points();
        // SAFETY: it only takes numbers.
        process(root(unsafe { WindowFromPoint(POINT { x, y }) })).1
    }

    /// The file of a program that is running.
    pub fn path(&self, process: u32) -> Option<String> {
        let (mut b, mut n) = ([0u16; 1024], 1024u32);
        // SAFETY: the first takes numbers, and what comes is closed once. The other writes at most the size that is said, in what is
        // ours, and says how much it was.
        let good = unsafe {
            let p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, process);
            if p.is_null() {
                return None;
            }
            let good = QueryFullProcessImageNameW(p, 0, b.as_mut_ptr(), &mut n);
            CloseHandle(p);
            good
        };
        (good != 0).then(|| String::from_utf16_lossy(&b[..(n as usize).min(b.len())]))
    }

    /// The window takes the whole main screen, with border or without. `Front.Program` of src/Monitor.cs.
    pub fn whole(&self, id: u64) -> bool {
        let _real = Real::points();
        // SAFETY: they only ask for numbers.
        let (wide, high) = unsafe { (GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN)) };
        place(id as HWND).is_some_and(|p| p.x <= 0 && p.y <= 0 && p.x + p.w >= wide && p.y + p.h >= high)
    }

    /// All the screens together.
    pub fn screens(&self) -> Place {
        let _real = Real::points();
        // SAFETY: they only ask for numbers.
        unsafe {
            Place { x: GetSystemMetrics(SM_XVIRTUALSCREEN), y: GetSystemMetrics(SM_YVIRTUALSCREEN), w: GetSystemMetrics(SM_CXVIRTUALSCREEN), h: GetSystemMetrics(SM_CYVIRTUALSCREEN) }
        }
    }

    /// Each screen.
    pub fn walls(&self) -> Vec<Place> {
        let _real = Real::points();
        walls()
    }

    /// What the window draws, also when another one is over it: its size, and three bytes for each point.
    pub fn picture(&self, id: u64) -> Option<(usize, usize, Vec<u8>)> {
        // A program that does not answer would hold it.
        within(4000, move || {
            let p = place(id as HWND)?;
            picture::of(id as HWND, p.w, p.h).map(|rgb| (p.w as usize, p.h as usize, rgb))
        })
        .got()
    }

    /// How many times what is copied changed.
    pub fn clips(&self) -> u64 {
        clip::count()
    }

    /// The text that was copied. None when there is none, or when the program that copied it asked for nobody to keep it.
    pub fn clip(&self) -> Option<String> {
        clip::text()
    }

    /// Every program of the Start menu, and the shortcuts of the desktop.
    pub fn programs(&self) -> Vec<Shortcut> {
        shell::programs()
    }

    /// Opens a program with these words after it, or an address with what the person chose for it.
    pub fn start(&self, what: &str, with: &str) -> bool {
        shell::start(what, with)
    }

    /// How much this program drew in three dimensions since the last time it was asked about, in percent. The first time takes a second.
    pub fn draws(&mut self, process: u32) -> f64 {
        if self.drawing.as_ref().is_none_or(|d| d.0 != process) {
            self.drawing = Some((process, Drawing::of(process), Instant::now(), 0.0));
            rest(1000);
        }
        let Some((_, all, at, last)) = &mut self.drawing else { return 0.0 };
        // Two questions in a row are the same moment, and the counter needs some time between them.
        if at.elapsed() >= Duration::from_millis(500) {
            (*at, *last) = (Instant::now(), all.now());
        }
        *last
    }

    /// Everything in these windows, in order. None when they took too long. The numbers below are places in this list.
    pub fn read(&mut self, windows: &[u64]) -> Option<Vec<Thing>> {
        let_go(std::mem::take(&mut self.known));
        let (tree, windows) = (self.tree()?, windows.to_vec());
        let (known, things) = within(5000, move || Some(tree.read(&windows, 4000))).got()?.into_iter().unzip();
        self.known = known;
        Some(things)
    }

    /// The windows beside, all at once: each one, and for how long, in milliseconds, what was read of it before is still good. What
    /// they have goes after what was read before, and each one says how many things it has. One that takes long has what it had a
    /// moment ago, or nothing: it is left for the next look.
    pub fn beside(&mut self, windows: &[(u64, u64)], most: usize) -> Vec<Vec<Thing>> {
        let Some(tree) = self.tree() else { return vec![Vec::new(); windows.len()] };
        let ids: Vec<u64> = windows.iter().map(|w| w.0).collect();
        let_go(held(&self.kept).only(&ids));
        let key = |id: u64| format!("{} {:?}", title(id as HWND), place(id as HWND));
        let keys: Vec<String> = {
            let _real = Real::points();
            ids.iter().map(|id| key(*id)).collect()
        };
        let (send, wait) = channel();
        for ((id, good), key) in windows.iter().copied().zip(&keys) {
            let began = Instant::now();
            if held(&self.kept).of(id, key, Duration::from_millis(good), began).is_some() {
                continue;
            }
            let (send, tree, kept, key) = (send.clone(), tree.clone(), Arc::clone(&self.kept), key.clone());
            let _ = thread::Builder::new().spawn(move || {
                let _real = Real::points();
                let all = tree.read(&[id], most);
                let old = held(&kept).put(id, &key, began, all);
                // Nobody waits any more when it is late.
                let _ = send.send(());
                // Letting go may wait for that program.
                drop(old);
            });
        }
        drop(send);
        let late = Instant::now() + Duration::from_millis(700);
        while wait.recv_timeout(late.saturating_duration_since(Instant::now())).is_ok() {}
        let of = |(id, key): (&u64, &String)| held(&self.kept).of(*id, key, STALE, Instant::now()).unwrap_or_default();
        let all: Vec<Vec<(Known, Thing)>> = ids.iter().zip(&keys).map(of).collect();
        let keep = |known: &mut Vec<Known>, l: Vec<(Known, Thing)>| {
            let (k, t): (Vec<Known>, Vec<Thing>) = l.into_iter().unzip();
            known.extend(k);
            t
        };
        all.into_iter().map(|l| keep(&mut self.known, l)).collect()
    }

    /// Something was done in this window: when it is beside, it is read again.
    pub fn forget(&mut self, id: u64) {
        let old = held(&self.kept).forget(id, Instant::now());
        let_go(old);
    }

    fn with<T: Send + 'static>(&self, at: usize, ms: u64, f: impl FnOnce(&Known) -> Option<T> + Send + 'static) -> Answer<T> {
        let Some(k) = self.known.get(at).cloned() else { return Answer::No };
        within(ms, move || f(&k))
    }

    /// It is still there, it is the same and it is not off.
    pub fn same(&self, at: usize) -> bool {
        self.with(at, 1500, |k| Some(k.same())).got() == Some(true)
    }

    /// A button that opens a box only comes back when the box closes, so being late is having gone well.
    pub fn act(&self, at: usize, way: Way) -> bool {
        !matches!(self.with(at, 900, move |k| k.act(way).then_some(())), Answer::No)
    }

    pub fn point(&self, at: usize) -> Option<(i32, i32)> {
        self.with(at, 1500, Known::point).got()
    }

    pub fn focus(&self, at: usize) -> bool {
        self.with(at, 900, |k| Some(k.focus())).got() == Some(true)
    }

    /// Changes the value at once. What it has after that; None when it does not take it.
    pub fn put(&self, at: usize, text: &str) -> Option<String> {
        let text = text.to_owned();
        self.with(at, 1500, move |k| k.put(&text)).got()
    }

    pub fn focused(&mut self) -> Option<Focus> {
        let tree = self.tree()?;
        within(1200, move || tree.focus()).got()
    }

    /// Scrolls without the mouse and without bringing it to the front. Whether it moved.
    pub fn slide(&mut self, window: u64, down: bool, times: u32) -> bool {
        let Some(tree) = self.tree() else { return false };
        within(3000, move || Some(tree.slide(window, down, times))).got() == Some(true)
    }

    /// Puts the text where the cursor is, when that is one of the old fields of Windows: they take all of it at once. `Classic` and
    /// `Insert` of src/Hands.cs.
    pub fn insert(&self, window: u64, text: &str) -> bool {
        // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
        let mut t: GUITHREADINFO = unsafe { zeroed() };
        t.cbSize = size_of::<GUITHREADINFO>() as u32;
        let (thread, _) = process(window as HWND);
        // SAFETY: `t` is ours, says its own size and lives through the call.
        if thread == 0 || unsafe { GetGUIThreadInfo(thread, &mut t) } == 0 || t.hwndFocus.is_null() || root(t.hwndFocus) != root(window as HWND) {
            return false;
        }
        let (field, class) = (t.hwndFocus, class(t.hwndFocus));
        // SAFETY: Windows checks the window.
        let style = unsafe { GetWindowLongW(field, GWL_STYLE) };
        // Only to read, a password, or of one line only.
        if !(class.starts_with("edit") || class.starts_with("richedit")) || style & 0x820 != 0 || text.contains('\n') && style & 4 == 0 {
            return false;
        }
        let tell = |what: u32, w: usize, l: *const c_void, ms: u32| {
            let mut back = 0;
            // SAFETY: `back` is ours. The one text that goes ends in zero and lives through the call, and Windows takes it to the
            // other program.
            (unsafe { SendMessageTimeoutW(field, what, w, l as LPARAM, SMTO_ABORTIFHUNG, ms, &mut back) } != 0).then_some(back)
        };
        let wide: Vec<u16> = text.replace("\r\n", "\n").replace('\n', "\r\n").encode_utf16().chain([0]).collect();
        // The size, in place of what is chosen, and the size again.
        let Some(was) = tell(0xE, 0, null_mut(), 1500) else { return false };
        tell(0xC2, 1, wide.as_ptr().cast(), 3000).is_some() && tell(0xE, 0, null_mut(), 1500).is_some_and(|now| now != was)
    }

    pub fn buttons(&self) -> (bool, bool) {
        self.hand.buttons()
    }

    pub fn calm(&self) -> bool {
        self.hand.calm()
    }

    pub fn click(&mut self, at: (i32, i32), times: u32, right: bool) -> bool {
        let _real = Real::points();
        self.hand.click(at, times, right)
    }

    pub fn wheel(&mut self, at: (i32, i32), down: bool, times: u32) -> bool {
        let _real = Real::points();
        self.hand.wheel(at, down, times)
    }

    pub fn mouse(&self) -> Option<(i32, i32)> {
        let _real = Real::points();
        self.hand.mouse()
    }

    /// Puts the mouse there at once: only to give it back.
    pub fn set_mouse(&mut self, at: (i32, i32)) {
        let _real = Real::points();
        self.hand.set(at);
    }

    /// The mouse goes there, and the programs see it go.
    pub fn walk(&mut self, at: (i32, i32)) -> bool {
        let _real = Real::points();
        self.hand.walk(at)
    }

    /// The same, and it says whether the mouse is really there.
    pub fn land(&mut self, at: (i32, i32)) -> bool {
        let _real = Real::points();
        self.hand.land(at)
    }

    /// The main button of the mouse, where it is. What stays down goes up with [`Desk::release`] or when this ends.
    pub fn button(&mut self, down: bool) -> bool {
        self.hand.button(down)
    }

    pub fn press(&mut self, keys: &[u8]) -> bool {
        self.hand.press(keys)
    }

    pub fn letters(&mut self, text: &str) -> bool {
        self.hand.letters(text)
    }

    pub fn hold(&mut self, key: u8) -> bool {
        self.hand.hold(key)
    }

    pub fn release(&mut self) {
        self.hand.release();
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Only asks. A machine of GitHub may have no window at all.
    #[test]
    fn asks_windows_and_touches_nothing() {
        let mut d = Desk::new();
        println!("trancada: {}, jogo: {}, na frente: {}", d.locked(), d.game(), d.front());
        for w in d.windows() {
            println!("{} {:?} {}", w.app, w.place, w.small);
            assert!(!w.title.is_empty() && w.process != 0);
        }
        assert!(programs().values().any(|n| n == "explorer" || n == "svchost"));
        assert!(!d.same(0) && !d.act(0, Way::Press) && d.point(0).is_none());
        assert_eq!((d.read(&[]), d.beside(&[(0, 400)], 9)), (Some(Vec::new()), vec![Vec::new()]));
        d.forget(0);
        // Every monitor is inside of all of them together.
        let (all, each) = (d.screens(), d.walls());
        assert!(!each.is_empty() && each.iter().all(|p| p.w > 0 && p.x >= all.x && p.y >= all.y && p.x + p.w <= all.x + all.w && p.y + p.h <= all.y + all.h), "{each:?} {all:?}");
        assert!(d.screens().w > 0 && !d.whole(0) && d.picture(0).is_none() && d.mouse().is_none_or(|p| p.0 >= d.screens().x));
        // SAFETY: it takes nothing.
        let me = d.path(unsafe { GetCurrentProcessId() }).expect("the file of this program");
        assert!(me.to_lowercase().ends_with(".exe") && d.path(0).is_none());
        // SAFETY: it gives a number for this same process.
        assert!(level(unsafe { GetCurrentProcess() }).is_some_and(|l| l >= 0x1000));
    }

    #[test]
    fn who_does_not_answer_is_not_waited_for() {
        assert!(matches!(within(20, || { rest(400); Some(1) }), Answer::Late));
        assert!(matches!(within(2000, || None::<u8>), Answer::No));
        assert_eq!(within(2000, || Some(7)).got(), Some(7));
    }
}
