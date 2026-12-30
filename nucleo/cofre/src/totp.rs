//! The code of six digits (RFC 6238), and the address that brings it: `otpauth://totp/...`, typed by the person or inside a QR.
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use aws_lc_rs::hmac;
use zeroize::Zeroizing;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Hash {
    Sha1 = 1,
    Sha256 = 2,
    Sha512 = 3,
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Totp {
    secret: Secret,
    pub hash: Hash,
    pub digits: u8,
    pub period: u64,
}

/// What an address says: from whom it is, whose, and what makes the codes.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Found {
    pub from: String,
    pub user: String,
    pub totp: Totp,
}

impl Totp {
    pub fn new(secret: Secret, hash: Hash, digits: u8, period: u64) -> Result<Totp> {
        let fine = (6..=8).contains(&digits) && (10..=300).contains(&period) && (5..=256).contains(&secret.bytes().len());
        if fine { Ok(Totp { secret, hash, digits, period }) } else { Err(Fault::BadRequest) }
    }
    /// The letters that the sites show when there is no QR.
    pub fn typed(letters: &str) -> Result<Totp> {
        Totp::new(base32(letters)?, Hash::Sha1, 6, 30)
    }
    /// The code at this second, and for how many seconds it is still good.
    pub fn at(&self, now: u64) -> (Secret, u64) {
        let kind = match self.hash {
            Hash::Sha1 => hmac::HMAC_SHA1_FOR_LEGACY_USE_ONLY,
            Hash::Sha256 => hmac::HMAC_SHA256,
            Hash::Sha512 => hmac::HMAC_SHA512,
        };
        let sum = hmac::sign(&hmac::Key::new(kind, self.secret.bytes()), &(now / self.period).to_be_bytes());
        let sum = sum.as_ref();
        let i = usize::from(sum[sum.len() - 1] & 15);
        let n = u32::from_be_bytes([sum[i] & 0x7f, sum[i + 1], sum[i + 2], sum[i + 3]]) % 10u32.pow(u32::from(self.digits));
        (Secret::new(format!("{n:0w$}", w = usize::from(self.digits)).into_bytes()), self.period - now % self.period)
    }
    pub fn pack(&self) -> Secret {
        Fields::new().with(1, self.secret.bytes()).with(2, [self.hash as u8, self.digits]).with(3, self.period.to_le_bytes()).pack()
    }
    pub fn read(b: &[u8]) -> Result<Totp> {
        let f = Fields::read(b).ok_or(Fault::Broken)?;
        let (Some(secret), Some([hash, digits]), Some(period)) = (f.get(1), f.get(2), f.number(3)) else { return Err(Fault::Broken) };
        let hash = match hash {
            1 => Hash::Sha1,
            2 => Hash::Sha256,
            3 => Hash::Sha512,
            _ => return Err(Fault::Newer),
        };
        Totp::new(Secret::from(secret), hash, *digits, period)
    }
}

/// RFC 4648, with the spaces and the small letters of who types.
fn base32(s: &str) -> Result<Secret> {
    let mut out = Zeroizing::new(Vec::with_capacity(s.len()));
    let (mut held, mut bits) = (0u32, 0);
    for c in s.bytes().filter(|c| !matches!(c, b' ' | b'-' | b'=')) {
        let v = match c.to_ascii_uppercase() {
            c @ b'A'..=b'Z' => c - b'A',
            c @ b'2'..=b'7' => c - b'2' + 26,
            _ => return Err(Fault::BadRequest),
        };
        held = (held << 5 | u32::from(v)) & 0xfff;
        bits += 5;
        if bits >= 8 {
            bits -= 8;
            out.push((held >> bits) as u8);
        }
    }
    Ok(Secret::from(&out[..]))
}

fn plain(s: &str) -> Result<String> {
    let (b, mut out, mut i) = (s.as_bytes(), Vec::with_capacity(s.len()), 0);
    while i < b.len() {
        if b[i] == b'%' {
            let two = b.get(i + 1..i + 3).and_then(|h| std::str::from_utf8(h).ok()).filter(|h| h.bytes().all(|c| c.is_ascii_hexdigit()));
            out.push(two.and_then(|h| u8::from_str_radix(h, 16).ok()).ok_or(Fault::BadRequest)?);
            i += 3;
        } else {
            out.push(b[i]);
            i += 1;
        }
    }
    String::from_utf8(out).map_err(|_| Fault::BadRequest)
}

/// Only codes by time: the ones that count how many times they were asked would get lost between two devices.
pub fn read(address: &str) -> Result<Found> {
    let rest = address.trim();
    let rest = rest.get(..15).filter(|h| h.eq_ignore_ascii_case("otpauth://totp/")).map(|_| &rest[15..]).ok_or(Fault::BadRequest)?;
    let (label, query) = rest.split_once('?').ok_or(Fault::BadRequest)?;
    let label = plain(label)?;
    let (mut from, user) = label.split_once(':').map_or((String::new(), label.trim()), |(a, b)| (a.trim().to_owned(), b.trim()));
    let (mut secret, mut hash, mut digits, mut period) = (None, Hash::Sha1, 6, 30);
    for (name, value) in query.split('&').filter_map(|p| p.split_once('=')) {
        match name.to_ascii_lowercase().as_str() {
            "secret" if secret.is_some() => return Err(Fault::BadRequest),
            "secret" => secret = Some(base32(&plain(value)?)?),
            "issuer" => from = plain(&value.replace('+', " "))?,
            "algorithm" => {
                hash = match value.to_ascii_uppercase().as_str() {
                    "SHA1" => Hash::Sha1,
                    "SHA256" => Hash::Sha256,
                    "SHA512" => Hash::Sha512,
                    _ => return Err(Fault::BadRequest),
                }
            }
            "digits" => digits = value.parse().map_err(|_| Fault::BadRequest)?,
            "period" => period = value.parse().map_err(|_| Fault::BadRequest)?,
            _ => {}
        }
    }
    Ok(Found { from, user: user.to_owned(), totp: Totp::new(secret.ok_or(Fault::BadRequest)?, hash, digits, period)? })
}

#[cfg(test)]
mod tests {
    use super::*;

    /// RFC 6238, appendix B, all of it.
    #[test]
    fn the_codes_of_the_rfc() {
        let long = |n: usize| Secret::new(b"1234567890".iter().copied().cycle().take(n).collect());
        let all = [
            (59, "94287082", "46119246", "90693936"),
            (1_111_111_109, "07081804", "68084774", "25091201"),
            (1_111_111_111, "14050471", "67062674", "99943326"),
            (1_234_567_890, "89005924", "91819424", "93441116"),
            (2_000_000_000, "69279037", "90698825", "38618901"),
            (20_000_000_000, "65353130", "77737706", "47863826"),
        ];
        for (when, one, two, five) in all {
            for (hash, size, want) in [(Hash::Sha1, 20, one), (Hash::Sha256, 32, two), (Hash::Sha512, 64, five)] {
                let t = Totp::new(long(size), hash, 8, 30).expect("it is fine");
                assert_eq!(t.at(when).0.text(), Some(want), "{hash:?} {when}");
                assert_eq!(Totp::read(t.pack().bytes()), Ok(t));
            }
        }
        assert_eq!((Totp::typed("GEZD GNBV GY3T QOJQ gezd gnbv gy3t qojq").expect("letters").at(59)), (Secret::from("287082"), 1));
    }

    #[test]
    fn an_address_is_understood_or_refused() {
        let f = read("otpauth://totp/Horta%20da%20Ana:ana@example.com?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ&issuer=Horta+da+Ana&algorithm=SHA256&digits=8&period=60").expect("it is fine");
        assert_eq!((f.from.as_str(), f.user.as_str(), f.totp.hash, f.totp.digits, f.totp.period), ("Horta da Ana", "ana@example.com", Hash::Sha256, 8, 60));
        assert!(!format!("{f:?}").contains("12345"));
        for odd in [
            "",
            "https://example.com/?secret=GEZDGNBVGY3TQOJQ",
            "otpauth://hotp/a?secret=GEZDGNBVGY3TQOJQ&counter=1",
            "otpauth://totp/a",
            "otpauth://totp/a?issuer=b",
            "otpauth://totp/a?secret=GEZDGNBV0189",
            "otpauth://totp/a?secret=GEZDGNBVGY3TQOJQ&secret=AAAAAAAAAAAAAAAA",
            "otpauth://totp/a?secret=GEZDGNBVGY3TQOJQ&digits=40",
            "otpauth://totp/a?secret=GEZDGNBVGY3TQOJQ&period=0",
            "otpauth://totp/a?secret=GEZDGNBVGY3TQOJQ&algorithm=MD5",
            "otpauth://totp/%zz?secret=GEZDGNBVGY3TQOJQ",
            "otpauth://totp/a?secret=GE",
            "otpauth://totpé/a",
        ] {
            assert_eq!(read(odd), Err(Fault::BadRequest), "{odd}");
        }
    }
}
