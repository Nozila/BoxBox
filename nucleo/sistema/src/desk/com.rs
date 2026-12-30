//! COM, by hand: one reference, and how a function of the table of an object is called. Whoever uses it says the place and the form
//! of each function, as the headers of Windows give them.
use std::ffi::c_void;
use std::mem::transmute_copy;
use std::ptr::NonNull;

/// One reference to an object of COM.
pub(super) struct Com(pub(super) NonNull<c_void>);

// SAFETY: the only objects that go to another thread are the ones of the client of UI Automation. Windows makes them for any thread
// (they carry the free threaded marshaler), and `Desk` keeps the apartment of all the threads open from before the first one until
// the end. The ones of the shell stay in the thread that made them.
unsafe impl Send for Com {}
// SAFETY: as above; they take calls of several threads at once.
unsafe impl Sync for Com {}

impl Com {
    /// The function in this place of the table.
    ///
    /// # Safety
    /// `F` has to be the form of that function in the interface of this object.
    pub(super) unsafe fn at<F: Copy>(&self, slot: usize) -> F {
        // SAFETY: an object of COM begins with the address of its table, and the caller promises that it has this place.
        unsafe {
            let table = *self.0.as_ptr().cast::<*const *const c_void>();
            transmute_copy(&*table.add(slot))
        }
    }

    /// What came out of a function that gives an object, and gives with it one reference.
    pub(super) fn new(p: *mut c_void) -> Option<Com> {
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

pub(super) type Object = *mut c_void;
