//! Closes and opens bytes. Each time has a key of its own, taken from the main one with a long number that never comes again, so there is
//! no counter to keep and no nonce to repeat. What closes them has a number, so another way can take its place with nothing lost.
use crate::fault::{Fault, Result};
use crate::fields::Secret;
use aws_lc_rs::aead::{Aad, LessSafeKey, Nonce, UnboundKey, AES_256_GCM, CHACHA20_POLY1305};
use aws_lc_rs::hkdf::{KeyType, Salt, HKDF_SHA256};
use aws_lc_rs::rand::{SecureRandom, SystemRandom};
use zeroize::Zeroizing;

pub const KEY: usize = 32;
const SALT: usize = 32;
const TAG: usize = 16;

/// All of them have keys of 256 bits and tell when one bit was changed.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Suite {
    /// AES-256-GCM, with keys from HKDF-SHA-256.
    Aes = 1,
    /// ChaCha20-Poly1305, with keys from HKDF-SHA-256.
    ChaCha = 2,
}

impl Suite {
    pub const NOW: Suite = Suite::Aes;
    pub fn of(n: u8) -> Result<Suite> {
        match n {
            1 => Ok(Suite::Aes),
            2 => Ok(Suite::ChaCha),
            _ => Err(Fault::Newer),
        }
    }
}

struct Size(usize);
impl KeyType for Size {
    fn len(&self) -> usize {
        self.0
    }
}

pub fn random<const N: usize>() -> Result<[u8; N]> {
    let mut b = [0; N];
    SystemRandom::new().fill(&mut b).map_err(|_| Fault::System(0))?;
    Ok(b)
}

/// HKDF-SHA-256 (RFC 5869).
pub fn derive<const N: usize>(from: &[u8], salt: &[u8], what: &[&[u8]]) -> Result<Zeroizing<[u8; N]>> {
    let mut out = Zeroizing::new([0; N]);
    Salt::new(HKDF_SHA256, salt).extract(from).expand(what, Size(N)).and_then(|k| k.fill(&mut out[..])).map_err(|_| Fault::Broken)?;
    Ok(out)
}

/// The key of this one time, its nonce, and the proof that this is the right key.
fn once(suite: Suite, key: &[u8], salt: &[u8], what: &str) -> Result<(LessSafeKey, Nonce, [u8; KEY])> {
    let all = derive::<76>(key, salt, &[b"boxbox-cofre-1\0", &[suite as u8], what.as_bytes()])?;
    let kind = match suite {
        Suite::Aes => &AES_256_GCM,
        Suite::ChaCha => &CHACHA20_POLY1305,
    };
    let made = UnboundKey::new(kind, &all[..KEY]).map_err(|_| Fault::Broken)?;
    let nonce = Nonce::try_assume_unique_for_key(&all[KEY..44]).map_err(|_| Fault::Broken)?;
    Ok((LessSafeKey::new(made), nonce, all[44..].try_into().map_err(|_| Fault::Broken)?))
}

/// what: for what it is used, so that a piece put in the place of another does not open. aside: goes in plain words and cannot be changed.
pub fn seal(suite: Suite, key: &[u8], what: &str, aside: &[u8], plain: &[u8]) -> Result<Vec<u8>> {
    let salt = random::<SALT>()?;
    let (k, nonce, proof) = once(suite, key, &salt, what)?;
    let mut body = Zeroizing::new(Vec::with_capacity(plain.len() + TAG));
    body.extend_from_slice(plain);
    let tag = k.seal_in_place_separate_tag(nonce, Aad::from(aside), &mut body).map_err(|_| Fault::TooBig)?;
    let mut out = Vec::with_capacity(SALT + KEY + body.len() + TAG);
    out.extend_from_slice(&salt);
    out.extend_from_slice(&proof);
    out.extend_from_slice(&body);
    out.extend_from_slice(tag.as_ref());
    Ok(out)
}

pub fn open(suite: Suite, key: &[u8], what: &str, aside: &[u8], closed: &[u8]) -> Result<Secret> {
    let (salt, rest) = closed.split_at_checked(SALT).ok_or(Fault::Broken)?;
    let (said, body) = rest.split_at_checked(KEY).ok_or(Fault::Broken)?;
    let (k, nonce, proof) = once(suite, key, salt, what)?;
    // Neither of the two is a secret: both are in the file, or come from what is.
    if said != proof {
        return Err(Fault::Broken);
    }
    let mut body = Zeroizing::new(body.to_vec());
    let size = k.open_in_place(nonce, Aad::from(aside), &mut body).map_err(|_| Fault::Broken)?.len();
    Ok(Secret::from(&body[..size]))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn one_changed_bit_does_not_open() {
        for suite in [Suite::Aes, Suite::ChaCha] {
            let key = random::<KEY>().expect("numbers");
            let shut = seal(suite, &key, "a", b"lado", b"Lua Torta").expect("it closes");
            assert_eq!(open(suite, &key, "a", b"lado", &shut).expect("it opens").bytes(), b"Lua Torta");
            assert!(!shut.windows(9).any(|w| w == b"Lua Torta"));
            assert_ne!(shut, seal(suite, &key, "a", b"lado", b"Lua Torta").expect("it closes"));
            for i in 0..shut.len() {
                let mut odd = shut.clone();
                odd[i] ^= 1;
                assert_eq!(open(suite, &key, "a", b"lado", &odd), Err(Fault::Broken), "byte {i}");
            }
            for cut in 0..shut.len() {
                assert_eq!(open(suite, &key, "a", b"lado", &shut[..cut]), Err(Fault::Broken));
            }
            assert_eq!(open(suite, &key, "b", b"lado", &shut), Err(Fault::Broken));
            assert_eq!(open(suite, &key, "a", b"outro", &shut), Err(Fault::Broken));
            assert_eq!(open(suite, &random::<KEY>().expect("numbers"), "a", b"lado", &shut), Err(Fault::Broken));
        }
    }

    /// RFC 5869, the first test: the keys are the ones that everybody else would take.
    #[test]
    fn the_keys_come_out_as_in_the_rfc() {
        let salt: Vec<u8> = (0..=0x0c).collect();
        let info: Vec<u8> = (0xf0..=0xf9).collect();
        let out = derive::<42>(&[0x0b; 22], &salt, &[&info]).expect("it is fine");
        let hex: String = out.iter().map(|b| format!("{b:02x}")).collect();
        assert_eq!(hex, "3cb25f25faacd57a90434f64d0362f2a2d2d0a90cf1a5a4c5db02d56ecc4c5bf34007208d5b887185865");
    }
}
