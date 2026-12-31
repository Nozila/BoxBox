//! How loud the computer is: the usual way out of the sound, in the mixer of Windows. `Switches` of src/Switches.cs.
use super::com::{Com, Object};
use std::ffi::c_void;
use std::ptr::{null, null_mut};
use windows_sys::core::GUID;
use windows_sys::Win32::System::Com::{CoCreateInstance, CoInitializeEx, CoUninitialize, CLSCTX_ALL, COINIT_MULTITHREADED};

const FINDER: GUID = GUID::from_u128(0xbcde0395_e52f_467c_8e3d_c4579291692e);
const FINDS: GUID = GUID::from_u128(0xa95664d2_9614_4f35_a746_de8db63617e6);
const LEVEL: GUID = GUID::from_u128(0x5cdf2c82_841e_4546_9722_0cf74078229a);

/// What is asked of it.
#[derive(Debug, Clone, Copy, PartialEq)]
pub enum Sound {
    Now,
    /// From 0 to 1.
    At(f32),
    Mute(bool),
}

/// COM of this thread, open while it lives.
struct Apartment(bool);

impl Drop for Apartment {
    fn drop(&mut self) {
        if self.0 {
            // SAFETY: it closes the one that was opened with it, once.
            unsafe { CoUninitialize() };
        }
    }
}

/// How loud it is after what was asked, from 0 to 1; 0 when it is mute. None when there is no way out of the sound, or it did not obey.
pub fn loud(what: Sound) -> Option<f32> {
    // SAFETY: it takes nothing of ours. A thread that already is in another kind of apartment stays in it, and that one serves too.
    let _open = Apartment(unsafe { CoInitializeEx(null(), COINIT_MULTITHREADED as u32) } >= 0);
    let mut p: Object = null_mut();
    // SAFETY: the two names live through the call, and `p` is ours. What comes is an object of the form that was asked.
    let good = unsafe { CoCreateInstance(&FINDER, null_mut(), CLSCTX_ALL, &FINDS, &mut p) } >= 0;
    let finder = Com::new(p).filter(|_| good)?;
    p = null_mut();
    // SAFETY: mmdeviceapi.h: `GetDefaultAudioEndpoint` is the fourth of IMMDeviceEnumerator, for what plays (0), music and films (1).
    let good = unsafe { finder.at::<unsafe extern "system" fn(*mut c_void, i32, i32, *mut Object) -> i32>(4)(finder.0.as_ptr(), 0, 1, &mut p) } >= 0;
    let device = Com::new(p).filter(|_| good)?;
    p = null_mut();
    // SAFETY: mmdeviceapi.h: `Activate` is the third of IMMDevice. The name lives through the call, and there is nothing to go with it.
    let good = unsafe { device.at::<unsafe extern "system" fn(*mut c_void, *const GUID, u32, *const c_void, *mut Object) -> i32>(3)(device.0.as_ptr(), &LEVEL, CLSCTX_ALL, null(), &mut p) } >= 0;
    let level = Com::new(p).filter(|_| good)?;
    let me = level.0.as_ptr();
    // SAFETY: endpointvolume.h: 7 is `SetMasterVolumeLevelScalar`, 9 `GetMasterVolumeLevelScalar`, 14 `SetMute` and 15 `GetMute` of
    // IAudioEndpointVolume. Nobody has to be told who changed it, and what is written is ours and lives through the calls.
    unsafe {
        let done = match what {
            Sound::Now => 0,
            Sound::At(v) => level.at::<unsafe extern "system" fn(*mut c_void, f32, *const GUID) -> i32>(7)(me, v.clamp(0.0, 1.0), null()),
            Sound::Mute(b) => level.at::<unsafe extern "system" fn(*mut c_void, i32, *const GUID) -> i32>(14)(me, i32::from(b), null()),
        };
        let (mut v, mut mute) = (0f32, 0i32);
        let read = level.at::<unsafe extern "system" fn(*mut c_void, *mut f32) -> i32>(9)(me, &mut v);
        let hush = level.at::<unsafe extern "system" fn(*mut c_void, *mut i32) -> i32>(15)(me, &mut mute);
        (done >= 0 && read >= 0).then_some(if hush >= 0 && mute != 0 { 0.0 } else { v })
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Only asked. The computers of the tests have no sound at all.
    #[test]
    fn it_answers_with_or_without_sound() {
        assert!(loud(Sound::Now).is_none_or(|v| (0.0..=1.0).contains(&v)));
    }
}
