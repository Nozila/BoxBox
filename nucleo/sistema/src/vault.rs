//! What is kept on the disk only for this person. On Windows it is closed with DPAPI, as src/Vault.cs does: only the same account
//! of the same computer opens it. On the others whoever writes the file gives it to its owner alone, and here nothing changes.
pub use system::{close, open};

#[cfg(unix)]
mod system {
    use std::io;

    pub fn close(open: &[u8]) -> io::Result<Vec<u8>> {
        Ok(open.to_vec())
    }

    pub fn open(closed: &[u8]) -> io::Result<Vec<u8>> {
        Ok(closed.to_vec())
    }
}

#[cfg(windows)]
mod system {
    use std::io;
    use std::ptr::{null, null_mut};
    use windows_sys::Win32::Foundation::LocalFree;
    use windows_sys::Win32::Security::Cryptography::{CryptProtectData, CryptUnprotectData, CRYPTPROTECT_UI_FORBIDDEN, CRYPT_INTEGER_BLOB};

    fn turned(from: &[u8], close: bool) -> io::Result<Vec<u8>> {
        let size = u32::try_from(from.len()).map_err(|_| io::ErrorKind::InvalidInput)?;
        let given = CRYPT_INTEGER_BLOB { cbData: size, pbData: from.as_ptr().cast_mut() };
        let mut got = CRYPT_INTEGER_BLOB { cbData: 0, pbData: null_mut() };
        // SAFETY: `given` says where `from` is and how large, and it is only read; `got` is ours. Both live through the call, and
        // what is null is not wanted.
        let good = unsafe {
            if close {
                CryptProtectData(&given, null(), null(), null(), null(), CRYPTPROTECT_UI_FORBIDDEN, &mut got)
            } else {
                CryptUnprotectData(&given, null_mut(), null(), null(), null(), CRYPTPROTECT_UI_FORBIDDEN, &mut got)
            }
        };
        if good == 0 {
            return Err(io::Error::last_os_error());
        }
        if got.pbData.is_null() {
            return Ok(Vec::new());
        }
        // SAFETY: it went well, so these bytes are there; they are copied, and then given back once.
        unsafe {
            let all = std::slice::from_raw_parts(got.pbData, got.cbData as usize).to_vec();
            LocalFree(got.pbData.cast());
            Ok(all)
        }
    }

    pub fn close(open: &[u8]) -> io::Result<Vec<u8>> {
        turned(open, true)
    }

    pub fn open(closed: &[u8]) -> io::Result<Vec<u8>> {
        turned(closed, false)
    }
}

#[cfg(test)]
mod tests {
    use super::{close, open};

    #[test]
    fn what_is_closed_opens_again() {
        let closed = close("Lua Torta, é".as_bytes()).expect("it closes");
        assert_eq!(open(&closed).expect("it opens"), "Lua Torta, é".as_bytes());
        if cfg!(windows) {
            assert!(!closed.windows(9).any(|w| w == b"Lua Torta") && open(b"outra coisa").is_err());
        }
    }
}
