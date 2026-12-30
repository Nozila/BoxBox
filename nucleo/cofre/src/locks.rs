//! The ways of opening the chest. The main key is made once, by chance; each way keeps it closed on its own, so a password can change,
//! a chip can be lost or a new way can come without touching what is inside.
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use crate::seal::{self, derive, random, Suite, KEY};
use argon2::{Algorithm, Argon2, Params, Version};
use zeroize::Zeroizing;

/// What only this computer can open: the chip and the Windows account of who keeps the chest.
pub trait Device {
    /// Which one it was, to know later whether it is still the same.
    fn id(&self) -> u8;
    fn wrap(&self, open: &[u8]) -> Result<Vec<u8>>;
    fn unwrap(&self, closed: &[u8]) -> Result<Secret>;
}

/// How the person or the computer opens it.
pub enum Way<'a> {
    Device(&'a dyn Device),
    /// The two are needed: neither the computer alone nor the password alone opens it.
    Both(&'a dyn Device, &'a str),
    /// For the copy that goes to another computer.
    Password(&'a str),
    /// The code written on paper on the first day.
    Recovery(&'a str),
}

impl Way<'_> {
    fn kind(&self) -> u8 {
        match self {
            Way::Device(_) => 1,
            Way::Both(..) => 2,
            Way::Password(_) => 3,
            Way::Recovery(_) => 4,
        }
    }
}

/// How slow it is to try one password: memory in KiB, turns and lanes.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Cost(pub u32, pub u32, pub u32);
/// The second choice of RFC 9106, for who does not have 2 GiB to give: 64 MiB, 3 turns, 4 lanes.
pub const COST: Cost = Cost(65_536, 3, 4);
/// A file from outside does not ask for all the memory of the computer.
const MOST: Cost = Cost(1 << 20, 16, 16);
pub const SHORTEST: usize = 10;

const KIND: u8 = 1;
const SALT: u8 = 2;
const COSTS: u8 = 3;
const DEVICE: u8 = 4;
const HALF: u8 = 5;
const BODY: u8 = 6;

fn slow(pass: &str, salt: &[u8], cost: Cost) -> Result<Zeroizing<[u8; KEY]>> {
    if cost.0 > MOST.0 || cost.1 > MOST.1 || cost.2 > MOST.2 {
        return Err(Fault::TooBig);
    }
    let how = Params::new(cost.0, cost.1, cost.2, Some(KEY)).map_err(|_| Fault::Broken)?;
    let mut out = Zeroizing::new([0; KEY]);
    Argon2::new(Algorithm::Argon2id, Version::V0x13, how).hash_password_into(pass.as_bytes(), salt, &mut out[..]).map_err(|_| Fault::Broken)?;
    Ok(out)
}

/// One closed way to the main key.
pub fn close(way: &Way, main: &[u8], cost: Cost) -> Result<Fields> {
    let salt = random::<KEY>()?;
    let mut slot = Fields::new().with(KIND, [way.kind()]).with(SALT, salt);
    let mut parts = Zeroizing::new(Vec::with_capacity(KEY * 2));
    if let Way::Device(d) | Way::Both(d, _) = way {
        let half = Zeroizing::new(random::<KEY>()?);
        slot.put(DEVICE, [d.id()]);
        slot.put(HALF, d.wrap(&half[..])?);
        parts.extend_from_slice(&half[..]);
    }
    if let Way::Both(_, pass) | Way::Password(pass) = way {
        if pass.chars().count() < SHORTEST {
            return Err(Fault::Weak);
        }
        let bytes: Vec<u8> = [cost.0, cost.1, cost.2].iter().flat_map(|n| n.to_le_bytes()).collect();
        slot.put(COSTS, bytes);
        parts.extend_from_slice(&slow(pass, &salt, cost)?[..]);
    }
    if let Way::Recovery(code) = way {
        parts.extend_from_slice(read_code(code)?.bytes());
    }
    let key = derive::<KEY>(&parts, &salt, &[b"chave de quem abre\0", &[way.kind()]])?;
    let body = seal::seal(Suite::NOW, &key[..], "chave", slot.pack().bytes(), main)?;
    slot.put(BODY, [&[Suite::NOW as u8][..], &body].concat());
    Ok(slot)
}

pub fn open(way: &Way, slot: &Fields) -> Result<Secret> {
    if slot.get(KIND) != Some(&[way.kind()][..]) {
        return Err(Fault::NotThere);
    }
    let salt = slot.get(SALT).ok_or(Fault::Broken)?;
    let mut aside = Fields::new().with(KIND, [way.kind()]).with(SALT, salt);
    let mut parts = Zeroizing::new(Vec::with_capacity(KEY * 2));
    if let Way::Device(d) | Way::Both(d, _) = way {
        let (id, half) = (slot.get(DEVICE).ok_or(Fault::Broken)?, slot.get(HALF).ok_or(Fault::Broken)?);
        aside.put(DEVICE, id);
        aside.put(HALF, half);
        parts.extend_from_slice(d.unwrap(half)?.bytes());
    }
    if let Way::Both(_, pass) | Way::Password(pass) = way {
        let costs = slot.get(COSTS).filter(|b| b.len() == 12).ok_or(Fault::Broken)?;
        aside.put(COSTS, costs);
        let n = |i: usize| u32::from_le_bytes([costs[i], costs[i + 1], costs[i + 2], costs[i + 3]]);
        parts.extend_from_slice(&slow(pass, salt, Cost(n(0), n(4), n(8)))?[..]);
    }
    if let Way::Recovery(code) = way {
        parts.extend_from_slice(read_code(code)?.bytes());
    }
    let key = derive::<KEY>(&parts, salt, &[b"chave de quem abre\0", &[way.kind()]])?;
    let (suite, body) = slot.get(BODY).and_then(<[u8]>::split_first).ok_or(Fault::Broken)?;
    seal::open(Suite::of(*suite)?, &key[..], "chave", aside.pack().bytes(), body)
}

pub fn is(slot: &Fields, way: &Way) -> bool {
    slot.get(KIND) == Some(&[way.kind()][..])
}
/// 1 and 2 are of this computer, 3 and 4 open anywhere.
pub fn kind(slot: &Fields) -> u8 {
    slot.get(KIND).and_then(|b| b.first()).copied().unwrap_or(0)
}

// ---- the code on paper: 160 bits by chance, too many for anybody to try, and four letters that tell a mistake of who types it
const LETTERS: &[u8; 32] = b"0123456789ABCDEFGHJKMNPQRSTVWXYZ";
const CODE: usize = 20;

fn check(code: &[u8]) -> [u8; 4] {
    let sum = aws_lc_rs::digest::digest(&aws_lc_rs::digest::SHA256, &[b"codigo de recuperacao\0", code].concat());
    std::array::from_fn(|i| LETTERS[usize::from(sum.as_ref()[i] & 31)])
}

pub fn new_code() -> Result<Secret> {
    let code = Zeroizing::new(random::<CODE>()?);
    let mut out = Zeroizing::new(Vec::with_capacity(45));
    for (i, five) in code.chunks(5).enumerate() {
        let n = five.iter().fold(0u64, |n, b| n << 8 | u64::from(*b));
        for k in 0..8 {
            if (i > 0 || k > 0) && k % 4 == 0 {
                out.push(b'-');
            }
            out.push(LETTERS[(n >> (35 - 5 * k)) as usize & 31]);
        }
    }
    out.push(b'-');
    out.extend_from_slice(&check(&code[..]));
    Ok(Secret::from(&out[..]))
}

/// Small letters, spaces, and the letters that look like numbers are all fine. Weak: it was typed wrong.
fn read_code(said: &str) -> Result<Secret> {
    let mut all = Zeroizing::new(Vec::with_capacity(40));
    for c in said.bytes().filter(|c| !matches!(c, b'-' | b' ')) {
        let c = match c.to_ascii_uppercase() {
            b'O' => b'0',
            b'I' | b'L' => b'1',
            c => c,
        };
        all.push(LETTERS.iter().position(|l| *l == c).ok_or(Fault::Weak)? as u8);
    }
    if all.len() != 36 {
        return Err(Fault::Weak);
    }
    let mut code = Zeroizing::new(Vec::with_capacity(CODE));
    for eight in all[..32].chunks(8) {
        let n = eight.iter().fold(0u64, |n, v| n << 5 | u64::from(*v));
        code.extend_from_slice(&n.to_be_bytes()[3..]);
    }
    let same = check(&code).iter().zip(&all[32..]).all(|(c, v)| *c == LETTERS[usize::from(*v)]);
    if same { Ok(Secret::from(&code[..])) } else { Err(Fault::Weak) }
}

/// A computer of the tests: what it closes only opens with the same number.
#[cfg(test)]
pub(crate) struct Pretend(pub u8);
#[cfg(test)]
impl Device for Pretend {
    fn id(&self) -> u8 {
        9
    }
    fn wrap(&self, open: &[u8]) -> Result<Vec<u8>> {
        seal::seal(Suite::Aes, &[self.0; KEY], "chip", &[], open)
    }
    fn unwrap(&self, closed: &[u8]) -> Result<Secret> {
        seal::open(Suite::Aes, &[self.0; KEY], "chip", &[], closed)
    }
}
#[cfg(test)]
pub(crate) const QUICK: Cost = Cost(64, 1, 1);

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn each_way_opens_only_with_what_is_its_own() {
        let main = [5; KEY];
        let (mine, other) = (Pretend(1), Pretend(2));
        let code = new_code().expect("a code");
        let code = code.text().expect("letters");
        let ways = [Way::Device(&mine), Way::Both(&mine, "lua torta na horta"), Way::Password("lua torta na horta"), Way::Recovery(code)];
        for (i, way) in ways.iter().enumerate() {
            let slot = close(way, &main, QUICK).expect("it closes");
            let slot = Fields::read(slot.pack().bytes()).expect("it is whole");
            for (k, with) in ways.iter().enumerate() {
                assert_eq!(open(with, &slot).map(|s| s.bytes().to_vec()), if i == k { Ok(main.to_vec()) } else { Err(Fault::NotThere) });
            }
        }
        let both = close(&ways[1], &main, QUICK).expect("it closes");
        assert_eq!(open(&Way::Both(&other, "lua torta na horta"), &both), Err(Fault::Broken));
        assert_eq!(open(&Way::Both(&mine, "lua torta na hortA"), &both), Err(Fault::Broken));
        assert!(matches!(close(&Way::Password("curta"), &main, QUICK), Err(Fault::Weak)));
    }

    #[test]
    fn the_code_on_paper_is_kind_with_who_types_it() {
        let code = new_code().expect("a code");
        let code = code.text().expect("letters");
        assert_eq!((code.len(), code.split('-').count()), (44, 9));
        let good = read_code(code).expect("it is right");
        let easy = code.to_lowercase().replace('-', " ").replace('0', "o").replace('1', "l");
        assert_eq!(read_code(&easy), Ok(good));
        for i in (0..code.len()).filter(|i| code.as_bytes()[*i] != b'-').take(32) {
            let mut odd = code.as_bytes().to_vec();
            odd[i] = if odd[i] == b'7' { b'8' } else { b'7' };
            // Four letters of proof: one in a million mistakes would go by, and then it is only a wrong key.
            assert_eq!(read_code(std::str::from_utf8(&odd).expect("letters")), Err(Fault::Weak));
        }
        assert_eq!(read_code("ABCD"), Err(Fault::Weak));
        assert_ne!(new_code(), new_code());
    }

    /// RFC 9106, 5.3, without the secret and the extra words that this library takes in another way: the numbers of the reference program
    /// of Argon2 (test.c, version 0x13, id) for "password" and "somesalt".
    #[test]
    fn argon2_answers_as_the_reference() {
        let mut out = [0; 32];
        let how = Params::new(65_536, 2, 1, Some(32)).expect("they are fine");
        Argon2::new(Algorithm::Argon2id, Version::V0x13, how).hash_password_into(b"password", b"somesalt", &mut out).expect("it is fine");
        let hex: String = out.iter().map(|b| format!("{b:02x}")).collect();
        assert_eq!(hex, "09316115d5cf24ed5a15a31a3ba326e5cf32edc24702987c02b6566f61913cf7");
    }

    #[test]
    fn a_file_cannot_ask_for_all_the_memory() {
        assert!(matches!(slow("x", &[0; 32], Cost(u32::MAX, 1, 1)), Err(Fault::TooBig)));
        assert!(matches!(slow("x", &[0; 32], Cost(64, u32::MAX, 1)), Err(Fault::TooBig)));
    }
}
