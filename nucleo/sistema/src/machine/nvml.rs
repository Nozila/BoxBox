//! The library that comes with the driver of NVIDIA. It is used only when it is already in the computer, only to read, and it is
//! let go as soon as the reading ends. The names and the forms are the ones of nvml.h.
use super::{Card, Room};
use std::ffi::{c_char, c_int, c_uint, c_void, CStr};

/// Where a library that is already open keeps a function.
pub(super) trait Library {
    fn find(&self, name: &CStr) -> Option<*const c_void>;
}

type Device = *mut c_void;

#[repr(C)]
#[derive(Default)]
struct Memory {
    total: u64,
    free: u64,
    used: u64,
}

#[repr(C)]
#[derive(Default)]
struct Use {
    chip: c_uint,
    memory: c_uint,
}

/// A function of the library with this form, or None when this driver does not have it.
macro_rules! take {
    ($lib:expr, $name:literal, ($($arg:ty),*)) => {
        $lib.find($name).map(|f| {
            // SAFETY: nvml.h gives this form to the function with this name, and the library stays open while `Nvml` lives.
            unsafe { std::mem::transmute::<*const c_void, unsafe extern "C" fn($($arg),*) -> c_int>(f) }
        })
    };
}

/// A question about one card whose answer is one number.
type Number = unsafe extern "C" fn(Device, *mut c_uint) -> c_int;
type Which = unsafe extern "C" fn(Device, c_int, *mut c_uint) -> c_int;

pub(super) struct Nvml<L: Library> {
    lib: L,
}

impl<L: Library> Nvml<L> {
    pub(super) fn open(lib: L) -> Option<Nvml<L>> {
        let begin = take!(lib, c"nvmlInit_v2", ())?;
        // SAFETY: it takes nothing. Each one that goes well is paired with the `nvmlShutdown` of `Drop`.
        (unsafe { begin() } == 0).then_some(Nvml { lib })
    }

    pub(super) fn cards(&self) -> Vec<Card> {
        let Some((count, handle)) = take!(self.lib, c"nvmlDeviceGetCount_v2", (*mut c_uint)).zip(take!(self.lib, c"nvmlDeviceGetHandleByIndex_v2", (c_uint, *mut Device))) else {
            return Vec::new();
        };
        let mut many = 0;
        // SAFETY: `many` is ours and lives through the call.
        if unsafe { count(&mut many) } != 0 {
            return Vec::new();
        }
        let mut l = Vec::new();
        for i in 0..many.min(16) {
            let mut device: Device = std::ptr::null_mut();
            // SAFETY: `device` is ours and lives through the call.
            if unsafe { handle(i, &mut device) } == 0 && !device.is_null() {
                l.push(self.card(device));
            }
        }
        l
    }

    fn number(&self, name: &CStr, device: Device) -> Option<f64> {
        // SAFETY: every name given here is of a function of nvml.h with this form.
        let ask: Number = unsafe { std::mem::transmute::<*const c_void, Number>(self.lib.find(name)?) };
        let mut n = 0;
        // SAFETY: the device came from the library, and `n` is ours and lives through the call.
        (unsafe { ask(device, &mut n) } == 0).then(|| f64::from(n))
    }

    /// The same, about the one of this kind.
    fn which(&self, name: &CStr, device: Device, kind: c_int) -> Option<f64> {
        // SAFETY: every name given here is of a function of nvml.h with this form.
        let ask: Which = unsafe { std::mem::transmute::<*const c_void, Which>(self.lib.find(name)?) };
        let mut n = 0;
        // SAFETY: the device came from the library, and `n` is ours and lives through the call.
        (unsafe { ask(device, kind, &mut n) } == 0).then(|| f64::from(n))
    }

    fn card(&self, device: Device) -> Card {
        let mut name = [0u8; 96];
        let named = take!(self.lib, c"nvmlDeviceGetName", (Device, *mut c_char, c_uint)).is_some_and(|ask| {
            // SAFETY: the device came from the library, and it writes at most the size that is said, in what is ours.
            unsafe { ask(device, name.as_mut_ptr().cast(), name.len() as c_uint) == 0 }
        });
        let name = CStr::from_bytes_until_nul(&name).ok().filter(|_| named).map_or("NVIDIA".to_owned(), |n| n.to_string_lossy().into_owned());
        let (mut memory, mut busy) = (Memory::default(), Use::default());
        let has_memory = take!(self.lib, c"nvmlDeviceGetMemoryInfo", (Device, *mut Memory)).is_some_and(|ask| {
            // SAFETY: the device came from the library, and `memory` is ours, with the form of nvml.h.
            unsafe { ask(device, &mut memory) == 0 }
        });
        let has_use = take!(self.lib, c"nvmlDeviceGetUtilizationRates", (Device, *mut Use)).is_some_and(|ask| {
            // SAFETY: the device came from the library, and `busy` is ours, with the form of nvml.h.
            unsafe { ask(device, &mut busy) == 0 }
        });
        Card {
            name,
            busy: has_use.then(|| f64::from(busy.chip.min(100)) / 100.0),
            // 0: the sensor of the chip; and the clock of the graphics part.
            celsius: self.which(c"nvmlDeviceGetTemperature", device, 0).filter(|t| (1.0..=150.0).contains(t)),
            memory: (has_memory && memory.total > 0).then_some(Room { total: memory.total, free: memory.free }),
            watts: self.number(c"nvmlDeviceGetPowerUsage", device).filter(|w| *w > 0.0).map(|w| w / 1000.0),
            mhz: self.which(c"nvmlDeviceGetClockInfo", device, 0).filter(|m| *m > 0.0),
            fan: self.number(c"nvmlDeviceGetFanSpeed", device).filter(|f| *f <= 150.0).map(|f| f as u32),
            ..Card::default()
        }
    }
}

impl<L: Library> Drop for Nvml<L> {
    fn drop(&mut self) {
        if let Some(end) = take!(self.lib, c"nvmlShutdown", ()) {
            // SAFETY: it takes nothing, and pairs with the `nvmlInit_v2` that went well.
            unsafe { end() };
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::sync::atomic::{AtomicI32, Ordering};

    static OPEN: AtomicI32 = AtomicI32::new(0);

    extern "C" fn begin() -> c_int {
        OPEN.fetch_add(1, Ordering::SeqCst);
        0
    }
    extern "C" fn end() -> c_int {
        OPEN.fetch_sub(1, Ordering::SeqCst);
        0
    }
    unsafe extern "C" fn count(n: *mut c_uint) -> c_int {
        // SAFETY: the caller gives a place of its own.
        unsafe { *n = 1 };
        0
    }
    unsafe extern "C" fn handle(_: c_uint, d: *mut Device) -> c_int {
        // SAFETY: the caller gives a place of its own.
        unsafe { *d = std::ptr::without_provenance_mut(8) };
        0
    }
    unsafe extern "C" fn heat(_: Device, _: c_int, n: *mut c_uint) -> c_int {
        // SAFETY: the caller gives a place of its own.
        unsafe { *n = 61 };
        0
    }
    /// "Not supported": what comes with it is not a number of anything.
    unsafe extern "C" fn cannot(_: Device, _: *mut c_uint) -> c_int {
        3
    }
    unsafe extern "C" fn power(_: Device, n: *mut c_uint) -> c_int {
        // SAFETY: the caller gives a place of its own.
        unsafe { *n = 45_500 };
        0
    }

    /// A driver that does not have everything.
    struct Old;

    impl Library for Old {
        fn find(&self, name: &CStr) -> Option<*const c_void> {
            Some(match name.to_bytes() {
                b"nvmlInit_v2" => begin as *const c_void,
                b"nvmlShutdown" => end as *const c_void,
                b"nvmlDeviceGetCount_v2" => count as *const c_void,
                b"nvmlDeviceGetHandleByIndex_v2" => handle as *const c_void,
                b"nvmlDeviceGetTemperature" => heat as *const c_void,
                b"nvmlDeviceGetFanSpeed" => cannot as *const c_void,
                b"nvmlDeviceGetPowerUsage" => power as *const c_void,
                _ => return None,
            })
        }
    }

    #[test]
    fn what_the_driver_does_not_have_is_not_told() {
        let n = Nvml::open(Old).expect("it opens");
        assert_eq!(n.cards(), [Card { name: "NVIDIA".to_owned(), celsius: Some(61.0), watts: Some(45.5), ..Card::default() }]);
        assert_eq!(OPEN.load(Ordering::SeqCst), 1);
        drop(n);
        assert_eq!(OPEN.load(Ordering::SeqCst), 0);
    }
}
