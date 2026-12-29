//! Numbers that nobody guesses, from the system itself.
use std::io;

#[cfg(unix)]
pub fn fill(to: &mut [u8]) -> io::Result<()> {
    io::Read::read_exact(&mut std::fs::File::open("/dev/urandom")?, to)
}

#[cfg(windows)]
pub fn fill(to: &mut [u8]) -> io::Result<()> {
    use windows_sys::Win32::Security::Cryptography::{BCryptGenRandom, BCRYPT_USE_SYSTEM_PREFERRED_RNG};
    let size = u32::try_from(to.len()).map_err(|_| io::ErrorKind::InvalidInput)?;
    // SAFETY: `to` has `size` bytes, that are ours and live through the call. With this mark no algorithm is given.
    let code = unsafe { BCryptGenRandom(std::ptr::null_mut(), to.as_mut_ptr(), size, BCRYPT_USE_SYSTEM_PREFERRED_RNG) };
    if code == 0 { Ok(()) } else { Err(io::Error::other(format!("BCryptGenRandom: {code:#x}"))) }
}

#[cfg(test)]
mod tests {
    #[test]
    fn it_is_never_the_same() {
        let (mut a, mut b) = ([0u8; 32], [0u8; 32]);
        super::fill(&mut a).expect("it gives them");
        super::fill(&mut b).expect("it gives them");
        assert!(a != b && a != [0; 32] && b != [0; 32]);
        super::fill(&mut []).expect("none is also fine");
    }
}
