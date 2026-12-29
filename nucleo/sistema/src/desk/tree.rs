//! UI Automation, the interface that Windows offers to screen readers. It is COM, and what is used of it is declared here: the
//! numbers of the functions, the forms and the names are the ones of UIAutomationClient.h.
use super::{Focus, Place, Thing, Way};
use std::ffi::c_void;
use std::mem::{transmute_copy, zeroed};
use std::ptr::{null_mut, NonNull};
use windows_sys::core::{BSTR, GUID};
use windows_sys::Win32::Foundation::{SysAllocStringLen, SysFreeString, SysStringLen, HWND, POINT, RECT};
use windows_sys::Win32::System::Com::{CoCreateInstance, CLSCTX_INPROC_SERVER};

/// One reference to an object of COM.
struct Com(NonNull<c_void>);

// SAFETY: these objects are only the ones of the client of UI Automation. Windows makes them for any thread (they carry the free
// threaded marshaler), and `Desk` keeps the apartment of all the threads open from before the first one until the end.
unsafe impl Send for Com {}
// SAFETY: as above; they take calls of several threads at once.
unsafe impl Sync for Com {}

impl Com {
    /// The function in this place of the table.
    ///
    /// # Safety
    /// `F` has to be the form of that function in the interface of this object.
    unsafe fn at<F: Copy>(&self, slot: usize) -> F {
        // SAFETY: an object of COM begins with the address of its table, and the caller promises that it has this place.
        unsafe {
            let table = *self.0.as_ptr().cast::<*const *const c_void>();
            transmute_copy(&*table.add(slot))
        }
    }

    /// What came out of a function that gives an object, and gives with it one reference.
    fn new(p: *mut c_void) -> Option<Com> {
        NonNull::new(p).map(Com)
    }
}

impl Drop for Com {
    fn drop(&mut self) {
        // SAFETY: `Release` is the third function of every object, and this is the one reference that is ours.
        unsafe { self.at::<unsafe extern "system" fn(*mut c_void) -> u32>(2)(self.0.as_ptr()) };
    }
}

impl Clone for Com {
    fn clone(&self) -> Com {
        // SAFETY: `AddRef` is the second function of every object. The new reference is let go by the new `Com`.
        unsafe { self.at::<unsafe extern "system" fn(*mut c_void) -> u32>(1)(self.0.as_ptr()) };
        Com(self.0)
    }
}

/// An interface: each function with its place in the table, what it takes and what it gives. None when it did not go well.
macro_rules! interface {
    ($name:ident { $($f:ident = $slot:literal ($($a:ident: $t:ty),*) -> $out:ty;)* }) => {
        #[derive(Clone)]
        struct $name(Com);
        #[allow(dead_code)]
        impl $name {
            $(fn $f(&self $(, $a: $t)*) -> Option<$out> {
                // SAFETY: UIAutomationClient.h gives this place and this form to the function. All zeros is a valid beginning for
                // every kind that comes out, it is ours and lives through the call, and who calls gives pointers that do too.
                unsafe {
                    let mut out: $out = zeroed();
                    let f = self.0.at::<unsafe extern "system" fn(*mut c_void $(, $t)*, *mut $out) -> i32>($slot);
                    (f(self.0.0.as_ptr() $(, $a)*, &mut out) >= 0).then_some(out)
                }
            })*
        }
    };
}

/// The functions that give nothing, only whether it went well.
macro_rules! orders {
    ($name:ident { $($f:ident = $slot:literal ($($a:ident: $t:ty),*);)* }) => {
        impl $name {
            $(fn $f(&self $(, $a: $t)*) -> bool {
                // SAFETY: UIAutomationClient.h gives this place and this form to the function, and who calls gives pointers that
                // live through the call.
                unsafe {
                    let f = self.0.at::<unsafe extern "system" fn(*mut c_void $(, $t)*) -> i32>($slot);
                    f(self.0.0.as_ptr() $(, $a)*) >= 0
                }
            })*
        }
    };
}

/// VARIANT, only with a whole number or a yes or no inside.
#[repr(C)]
#[derive(Clone, Copy)]
struct Variant {
    kind: u16,
    none: [u16; 3],
    value: [usize; 2],
}

type Object = *mut c_void;

interface!(Ui {
    by_handle = 6 (window: HWND) -> Object;
    focused = 8 () -> Object;
    control_view = 18 () -> Object;
    new_ask = 20 () -> Object;
    property = 23 (which: i32, is: Variant) -> Object;
    both = 25 (a: Object, b: Object) -> Object;
    any = 30 (all: *const Object, many: i32) -> Object;
});
interface!(Element {
    find_all = 6 (scope: i32, which: Object) -> Object;
    find_all_with = 8 (scope: i32, which: Object, ask: Object) -> Object;
    way_now = 14 (which: i32, form: *const GUID) -> Object;
    way = 15 (which: i32, form: *const GUID) -> Object;
    kind_now = 21 () -> i32;
    name_now = 23 () -> BSTR;
    focus_now = 26 () -> i32;
    enabled_now = 28 () -> i32;
    secret_now = 35 () -> i32;
    place_now = 43 () -> RECT;
    kind = 53 () -> i32;
    name = 55 () -> BSTR;
    focus = 58 () -> i32;
    enabled = 60 () -> i32;
    help = 63 () -> BSTR;
    secret = 67 () -> i32;
    away = 70 () -> i32;
    place = 75 () -> RECT;
});
orders!(Element {
    take_focus = 3 ();
    point = 84 (at: *mut POINT, has: *mut i32);
});
interface!(List {
    many = 3 () -> i32;
    get = 4 (i: i32) -> Object;
});
interface!(Ask {});
orders!(Ask {
    property = 3 (which: i32);
    pattern = 4 (which: i32);
});
interface!(Condition {});

/// A way of using a thing: its number and the name of its interface.
trait Pattern: Sized {
    const WHICH: i32;
    const FORM: u128;
    fn of(c: Com) -> Self;
}

macro_rules! pattern {
    ($name:ident = $which:literal, $form:literal) => {
        impl Pattern for $name {
            const WHICH: i32 = $which;
            const FORM: u128 = $form;
            fn of(c: Com) -> Self {
                $name(c)
            }
        }
    };
}

interface!(Press {});
orders!(Press { press = 3 (); });
pattern!(Press = 10000, 0xfb377fbe_8ea6_46d5_9c73_6499642d3059);
interface!(Value {
    now = 4 () -> BSTR;
    value = 6 () -> BSTR;
    fixed = 7 () -> i32;
});
orders!(Value { set = 3 (text: BSTR); });
pattern!(Value = 10002, 0xa94cd8b1_0844_4cd6_9d2d_640537ab39e9);
interface!(Slide {
    percent = 6 () -> f64;
    slides = 10 () -> i32;
});
orders!(Slide { scroll = 3 (across: i32, down: i32); });
pattern!(Slide = 10004, 0x88f4d42a_e881_459d_a77c_73bbbb7e02dc);
interface!(Fold { state = 6 () -> i32; });
orders!(Fold { unfold = 3 (); fold = 4 (); });
pattern!(Fold = 10005, 0x619be086_1f4e_4ee4_bafa_210128738730);
interface!(Choice { chosen = 8 () -> i32; });
orders!(Choice { choose = 3 (); });
pattern!(Choice = 10010, 0xa8efa66a_0fda_421a_9194_38021f3578ea);
interface!(Turn { state = 5 () -> i32; });
orders!(Turn { turn = 3 (); });
pattern!(Turn = 10015, 0x94cf8058_9b8d_4ab9_8bfd_4cd0a33c8c70);
interface!(Show {});
orders!(Show { show = 3 (); });
pattern!(Show = 10017, 0xb488300f_d015_4f19_9c29_bb595e3645ef);

/// The text that came, and lets go of it.
fn text(b: BSTR) -> String {
    if b.is_null() {
        return String::new();
    }
    // SAFETY: it is a text that a function of the system gave to us: it has this size, and it is let go once, after it is copied.
    unsafe {
        let all = String::from_utf16_lossy(std::slice::from_raw_parts(b, SysStringLen(b) as usize));
        SysFreeString(b);
        all
    }
}

fn placed(r: RECT) -> Place {
    Place { x: r.left, y: r.top, w: r.right.saturating_sub(r.left), h: r.bottom.saturating_sub(r.top) }
}

const TEXT: i32 = 50020;
/// What is read: the kinds of `Hands.kinds` in src/Hands.cs, without the empty areas.
const KINDS: [i32; 15] = [50000, 50031, 50004, 50030, 50005, 50002, 50013, 50003, 50007, 50029, 50024, 50011, 50019, 50015, TEXT];
/// What is asked about each one, all at once.
const PROPERTIES: [i32; 13] = [30005, 30003, 30001, 30019, 30010, 30022, 30013, 30008, 30045, 30046, 30086, 30079, 30070];
const PATTERNS: [i32; 6] = [Press::WHICH, Value::WHICH, Fold::WHICH, Choice::WHICH, Turn::WHICH, Show::WHICH];
const SCROLLS: i32 = 30034;
const INSIDE: i32 = 4;
const WITH_ITSELF: i32 = 7;

impl Element {
    /// A way that was brought with it.
    fn by<P: Pattern>(&self) -> Option<P> {
        Com::new(self.way(P::WHICH, &GUID::from_u128(P::FORM))?).map(P::of)
    }

    fn by_now<P: Pattern>(&self) -> Option<P> {
        Com::new(self.way_now(P::WHICH, &GUID::from_u128(P::FORM))?).map(P::of)
    }

    /// `Read` of src/Hands.cs, before what is said about it is chosen.
    fn read(&self) -> Option<Thing> {
        let kind = self.kind()?;
        let yes = |v: Option<i32>| v.is_some_and(|v| v != 0);
        let mut t = Thing { kind, name: text(self.name()?), secret: yes(self.secret()), off: self.enabled() == Some(0), away: yes(self.away()), ..Thing::default() };
        if t.name.is_empty() {
            t.help = self.help().map(text).unwrap_or_default();
        }
        t.place = placed(self.place()?);
        if kind == TEXT {
            return Some(t);
        }
        t.focus = yes(self.focus());
        t.press = self.by::<Press>().is_some();
        t.on = self.by::<Turn>().and_then(|p| p.state()).map(|s| s == 1);
        t.chosen = self.by::<Choice>().and_then(|p| p.chosen()).map(|s| s != 0);
        t.unfolded = self.by::<Fold>().and_then(|p| p.state()).filter(|s| *s != 3).map(|s| s == 1);
        if let Some(v) = self.by::<Value>().filter(|_| !t.secret) {
            t.fixed = v.fixed() != Some(0);
            t.value = v.value().map(text);
        }
        Some(t)
    }
}

/// What is needed for asking, made once.
#[derive(Clone)]
pub(super) struct Tree {
    ui: Ui,
    wanted: Condition,
    slides: Condition,
    ask: Ask,
}

/// A thing that was read, and what it was then.
#[derive(Clone)]
pub(super) struct Known {
    element: Element,
    kind: i32,
    name: String,
}

impl Tree {
    pub(super) fn new() -> Option<Tree> {
        const CLASS: GUID = GUID::from_u128(0xff48dba4_60ef_4201_aa87_54103eef594e);
        const FORM: GUID = GUID::from_u128(0x30cbe57d_d9d0_452a_ab13_7ac5ac4825ee);
        let mut p = null_mut();
        // SAFETY: the two names live through the call, and `p` is ours. What comes is an object of the interface that was asked.
        let good = unsafe { CoCreateInstance(&CLASS, null_mut(), CLSCTX_INPROC_SERVER, &FORM, &mut p) } >= 0;
        let ui = Ui(Com::new(p).filter(|_| good)?);
        let condition = |c: Option<Object>| c.and_then(Com::new).map(Condition);
        let is = |which: i32, kind: u16, value: usize| condition(ui.property(which, Variant { kind, none: [0; 3], value: [value, 0] }));
        // 3: a whole number; 11: yes or no, where yes is -1.
        let kinds: Vec<Condition> = KINDS.iter().map(|k| is(30003, 3, *k as usize)).collect::<Option<_>>()?;
        let list: Vec<Object> = kinds.iter().map(|c| c.0.0.as_ptr()).collect();
        let any = condition(ui.any(list.as_ptr(), list.len() as i32))?;
        let view = condition(ui.control_view())?;
        let wanted = condition(ui.both(view.0.0.as_ptr(), any.0.0.as_ptr()))?;
        let slides = is(SCROLLS, 11, 0xFFFF)?;
        let ask = Ask(Com::new(ui.new_ask()?)?);
        let all = PROPERTIES.iter().all(|p| ask.property(*p)) && PATTERNS.iter().all(|p| ask.pattern(*p));
        all.then_some(Tree { ui, wanted, slides, ask })
    }

    fn window(&self, id: u64) -> Option<Element> {
        Com::new(self.ui.by_handle(id as HWND)?).map(Element)
    }

    fn each(list: Option<Object>, most: usize) -> Vec<Element> {
        let Some(list) = list.and_then(Com::new).map(List) else { return Vec::new() };
        let many = list.many().unwrap_or(0).min(most as i32);
        (0..many).filter_map(|i| Com::new(list.get(i)?).map(Element)).collect()
    }

    /// Everything of these windows. One that does not answer is left out.
    pub(super) fn read(&self, windows: &[u64], most: usize) -> Vec<(Known, Thing)> {
        let mut l = Vec::new();
        for id in windows {
            let Some(w) = self.window(*id) else { continue };
            for element in Tree::each(w.find_all_with(INSIDE, self.wanted.0.0.as_ptr(), self.ask.0.0.as_ptr()), most) {
                if let Some(t) = element.read() {
                    l.push((Known { element, kind: t.kind, name: t.name.clone() }, t));
                }
            }
        }
        l
    }

    pub(super) fn focus(&self) -> Option<Focus> {
        let e = Element(Com::new(self.ui.focused()?)?);
        // Not knowing is taken as a password.
        let secret = e.secret_now() != Some(0);
        let value = if secret { None } else { e.by_now::<Value>().and_then(|v| v.now()).map(text) };
        Some(Focus { secret, value })
    }

    /// Scrolls the largest part of the window that scrolls. Whether it moved. `Slide` of src/Hands.cs.
    pub(super) fn slide(&self, window: u64, down: bool, times: u32) -> bool {
        let Some(w) = self.window(window) else { return false };
        let (mut best, mut most) = (None, 0);
        for e in Tree::each(w.find_all(WITH_ITSELF, self.slides.0.0.as_ptr()), 60) {
            let area = e.place_now().map(placed).map_or(0, |p| i64::from(p.w) * i64::from(p.h));
            if area <= most {
                continue;
            }
            if let Some(p) = e.by_now::<Slide>().filter(|p| p.slides().is_some_and(|s| s != 0)) {
                (best, most) = (Some(p), area);
            }
        }
        let Some((p, was)) = best.and_then(|p| p.percent().map(|was| (p, was))) else { return false };
        // A page at a time: 0 is a page up and 3 a page down; 2 is not moving.
        for _ in 0..times.div_ceil(3).max(1) {
            p.scroll(2, if down { 3 } else { 0 });
            super::windows::rest(60);
        }
        (0..8).any(|_| {
            let moved = p.percent().is_some_and(|now| (now - was).abs() > 0.01);
            if !moved {
                super::windows::rest(50);
            }
            moved
        })
    }
}

impl Known {
    /// It is still what was read, and can be used.
    pub(super) fn same(&self) -> bool {
        let e = &self.element;
        e.kind_now() == Some(self.kind) && e.enabled_now() != Some(0) && e.name_now().map(text).is_some_and(|n| n == self.name)
    }

    pub(super) fn act(&self, way: Way) -> bool {
        let e = &self.element;
        match way {
            Way::Press => e.by::<Press>().is_some_and(|p| p.press()),
            Way::Turn => e.by::<Turn>().is_some_and(|p| p.turn()),
            Way::Choose => e.by::<Choice>().is_some_and(|p| p.choose()),
            Way::Unfold => e.by::<Fold>().is_some_and(|p| p.unfold()),
            Way::Fold => e.by::<Fold>().is_some_and(|p| p.fold()),
        }
    }

    /// Brings it to what shows, and says where a click gets to it.
    pub(super) fn point(&self) -> Option<(i32, i32)> {
        let e = &self.element;
        if let Some(p) = e.by::<Show>() {
            p.show();
        }
        let (mut at, mut has) = (POINT { x: 0, y: 0 }, 0);
        if e.point(&mut at, &mut has) && has != 0 {
            return Some((at.x, at.y));
        }
        let p = placed(e.place_now()?);
        (p.w > 0 && p.h > 0).then_some((p.x + p.w / 2, p.y + p.h / 2))
    }

    pub(super) fn focus(&self) -> bool {
        self.element.take_focus() && self.element.focus_now().is_some_and(|f| f != 0)
    }

    /// Changes the value, and says what it has after that.
    pub(super) fn put(&self, what: &str) -> Option<String> {
        let v = self.element.by::<Value>().filter(|v| v.fixed() == Some(0))?;
        let wide: Vec<u16> = what.encode_utf16().collect();
        // SAFETY: it copies these, that are as many as is said.
        let b = unsafe { SysAllocStringLen(wide.as_ptr(), wide.len() as u32) };
        if b.is_null() {
            return None;
        }
        let good = v.set(b);
        // SAFETY: it is ours, and the call that used it is over.
        unsafe { SysFreeString(b) };
        if good { v.now().map(text) } else { None }
    }
}
