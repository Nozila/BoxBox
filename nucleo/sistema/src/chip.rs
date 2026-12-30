//! A key that lives in the security chip (TPM) and never leaves it: here only what it closes and opens. `Soft` does the same with a key
//! kept by Windows, without the chip, and exists for the tests, because not every computer has one.
use std::io;
use std::ptr::null_mut;
use windows_sys::Win32::Security::Cryptography::{
    NCryptCreatePersistedKey, NCryptDecrypt, NCryptDeleteKey, NCryptEncrypt, NCryptFinalizeKey, NCryptFreeObject, NCryptOpenKey, NCryptOpenStorageProvider, NCryptSetProperty, BCRYPT_OAEP_PADDING_INFO,
    NCRYPT_MACHINE_KEY_FLAG, NCRYPT_PAD_OAEP_FLAG, NCRYPT_SILENT_FLAG,
};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Keep {
    Chip,
    Soft,
}

pub struct Chip {
    key: usize,
}

struct Object(usize);
impl Drop for Object {
    fn drop(&mut self) {
        // SAFETY: it was given by NCrypt and is let go of only once.
        unsafe { NCryptFreeObject(self.0) };
    }
}

fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}

fn told(what: &str, code: i32) -> io::Result<()> {
    if code == 0 { Ok(()) } else { Err(io::Error::other(format!("{what}: {code:#x}"))) }
}

impl Chip {
    /// The key with this name; made now when there is none. machine: of the computer, that only who has permission uses.
    pub fn open(keep: Keep, name: &str, machine: bool) -> io::Result<Chip> {
        let (mut by, mut key) = (0usize, 0usize);
        let who = wide(match keep {
            Keep::Chip => "Microsoft Platform Crypto Provider",
            Keep::Soft => "Microsoft Software Key Storage Provider",
        });
        let (name, flags) = (wide(name), if machine { NCRYPT_MACHINE_KEY_FLAG } else { 0 });
        // SAFETY: the names end in zero and live through the calls; what comes back is ours, and `Object` lets it go.
        unsafe {
            told("NCryptOpenStorageProvider", NCryptOpenStorageProvider(&mut by, who.as_ptr(), 0))?;
            let by = Object(by);
            if NCryptOpenKey(by.0, &mut key, name.as_ptr(), 0, flags | NCRYPT_SILENT_FLAG) == 0 {
                return Ok(Chip { key });
            }
            told("NCryptCreatePersistedKey", NCryptCreatePersistedKey(by.0, &mut key, wide("RSA").as_ptr(), name.as_ptr(), 0, flags))?;
            let new = Object(key);
            let size = 2048u32.to_le_bytes();
            told("NCryptSetProperty", NCryptSetProperty(new.0, wide("Length").as_ptr(), size.as_ptr(), 4, 0))?;
            // Never out of there, in any form.
            told("NCryptSetProperty", NCryptSetProperty(new.0, wide("Export Policy").as_ptr(), 0u32.to_le_bytes().as_ptr(), 4, 0))?;
            told("NCryptFinalizeKey", NCryptFinalizeKey(new.0, NCRYPT_SILENT_FLAG))?;
            std::mem::forget(new);
        }
        Ok(Chip { key })
    }

    fn turn(&self, from: &[u8], close: bool) -> io::Result<Vec<u8>> {
        let hash = wide("SHA256");
        let how = BCRYPT_OAEP_PADDING_INFO { pszAlgId: hash.as_ptr(), pbLabel: null_mut(), cbLabel: 0 };
        let size = u32::try_from(from.len()).map_err(|_| io::ErrorKind::InvalidInput)?;
        let (mut out, mut n) = (vec![0u8; 512], 0u32);
        // SAFETY: `from`, `how` and `out` have the sizes that are said and live through the call.
        let code = unsafe {
            let f = if close { NCryptEncrypt } else { NCryptDecrypt };
            f(self.key, from.as_ptr(), size, (&raw const how).cast(), out.as_mut_ptr(), 512, &mut n, NCRYPT_PAD_OAEP_FLAG | NCRYPT_SILENT_FLAG)
        };
        told(if close { "NCryptEncrypt" } else { "NCryptDecrypt" }, code)?;
        out[n as usize..].fill(0);
        out.truncate(n as usize);
        Ok(out)
    }
    /// At most 190 bytes: it is for a key, and not for what the key closes.
    pub fn close(&self, open: &[u8]) -> io::Result<Vec<u8>> {
        self.turn(open, true)
    }
    pub fn open_(&self, closed: &[u8]) -> io::Result<Vec<u8>> {
        self.turn(closed, false)
    }
    /// What it closed never opens again.
    pub fn delete(self) -> io::Result<()> {
        let key = self.key;
        std::mem::forget(self);
        // SAFETY: it is ours; when it goes well it is also let go of, and when not it is lost with the program.
        told("NCryptDeleteKey", unsafe { NCryptDeleteKey(key, NCRYPT_SILENT_FLAG) })
    }
}

impl Drop for Chip {
    fn drop(&mut self) {
        // SAFETY: it was given by NCrypt and is let go of only once.
        unsafe { NCryptFreeObject(self.key) };
    }
}



#[cfg(test)]
mod tests {
    use super::*;

    /// The same path as with the chip, with a key kept by Windows.
    #[test]
    fn what_it_closes_only_this_key_opens() {
        let name = format!("boxbox-teste-{}", std::process::id());
        let a = Chip::open(Keep::Soft, &name, false).expect("a key");
        let b = Chip::open(Keep::Soft, &format!("{name}-b"), false).expect("another key");
        let shut = a.close(b"Lua Torta").expect("it closes");
        assert_eq!(Chip::open(Keep::Soft, &name, false).expect("the same").open_(&shut).expect("it opens"), b"Lua Torta");
        assert!(b.open_(&shut).is_err());
        a.delete().expect("it goes away");
        let again = Chip::open(Keep::Soft, &name, false).expect("a new one with the same name");
        assert!(again.open_(&shut).is_err(), "a cleared chip does not open what it closed before");
        again.delete().and(b.delete()).expect("they go away");
    }
}
