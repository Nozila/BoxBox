//! The yes of the person. This side writes a question that never comes again, with what will be done, in which account and where. Windows
//! Hello signs it with a key that stays in the chip after the finger, the face or the PIN, and here the signature is checked. A program
//! that only says "the person said yes" gets nothing.
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use crate::seal::random;
use aws_lc_rs::signature::{UnparsedPublicKey, ECDSA_P256_SHA256_ASN1, RSA_PKCS1_2048_8192_SHA256};

/// How long a question waits.
pub const WAITS: u64 = 90;
/// So many without an answer, and the oldest one goes away.
const MOST: usize = 16;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Act {
    Show = 1,
    Copy = 2,
    Export = 3,
    /// Use it in one more place.
    Bind = 4,
    /// Lets a program use it, without seeing it.
    Grant = 5,
    Change = 6,
    Remove = 7,
    /// Another key for the next yes.
    Enroll = 8,
}

impl Act {
    pub fn of(n: u8) -> Option<Act> {
        [Act::Show, Act::Copy, Act::Export, Act::Bind, Act::Grant, Act::Change, Act::Remove, Act::Enroll].into_iter().find(|a| *a as u8 == n)
    }
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Question {
    pub act: Act,
    pub alias: String,
    /// Where, which part, or for whom.
    pub about: String,
    until: u64,
    once: [u8; 32],
}

impl Question {
    /// What is signed.
    pub fn bytes(&self) -> Vec<u8> {
        let all = Fields::new().with(1, "boxbox-cofre-confirmar-1").with(2, [self.act as u8]).with(3, &self.alias).with(4, &self.about).with(5, self.until.to_le_bytes()).with(6, self.once);
        all.pack().bytes().to_vec()
    }
}

/// The half that everybody may see of the key of the person.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Known {
    /// Windows Hello: RSA of 2048 bits, as the PKCS#1 that Windows gives.
    Rsa(Vec<u8>),
    /// A passkey, or a chip that prefers these.
    P256(Vec<u8>),
}

impl Known {
    fn signed(&self, what: &[u8], by: &[u8]) -> bool {
        match self {
            Known::Rsa(key) => UnparsedPublicKey::new(&RSA_PKCS1_2048_8192_SHA256, key).verify(what, by).is_ok(),
            Known::P256(key) => UnparsedPublicKey::new(&ECDSA_P256_SHA256_ASN1, key).verify(what, by).is_ok(),
        }
    }
    pub(crate) fn pack(&self) -> Fields {
        match self {
            Known::Rsa(k) => Fields::new().with(1, k),
            Known::P256(k) => Fields::new().with(2, k),
        }
    }
    pub(crate) fn read(f: &Fields) -> Option<Known> {
        f.get(1).map(|k| Known::Rsa(k.to_vec())).or_else(|| f.get(2).map(|k| Known::P256(k.to_vec())))
    }
}

/// How the person answers.
pub enum Yes {
    Signed(Vec<u8>),
    /// The master password, or the code on paper, for who has no Windows Hello.
    Said(Secret),
}

/// What was asked and the answer of the person: `Question::bytes`, and the signature or the words.
pub type Said<'a> = (&'a [u8], &'a Yes);

#[derive(Default)]
pub struct Judge {
    waiting: Vec<Question>,
    wrong: u32,
    again: u64,
}

impl Judge {
    pub fn ask(&mut self, act: Act, alias: &str, about: &str, now: u64) -> Result<Question> {
        self.waiting.retain(|q| q.until > now);
        if self.waiting.len() >= MOST {
            self.waiting.remove(0);
        }
        let q = Question { act, alias: alias.to_owned(), about: about.to_owned(), until: now + WAITS, once: random()? };
        self.waiting.push(q.clone());
        Ok(q)
    }
    /// The question has to be one that was made here, for this same thing, and each one is good for one answer, right or wrong.
    /// said: whether these words open the chest. Each mistake makes the next try wait longer.
    pub fn yes(&mut self, (asked, yes): Said, (act, alias, about): (Act, &str, &str), known: &[Known], said: impl FnOnce(&str) -> bool, now: u64) -> Result<()> {
        // Only words can be tried one after the other: a signature is never guessed, and the finger does not wait for who is guessing.
        if matches!(yes, Yes::Said(_)) && now < self.again {
            return Err(Fault::TooSoon);
        }
        let at = self.waiting.iter().position(|q| q.bytes() == asked).ok_or(Fault::Unconfirmed)?;
        let q = self.waiting.remove(at);
        if q.until <= now || q.act != act || q.alias != alias || q.about != about {
            return Err(Fault::Unconfirmed);
        }
        let good = match yes {
            Yes::Signed(by) => known.iter().any(|k| k.signed(asked, by)),
            Yes::Said(words) => words.text().is_some_and(said),
        };
        if matches!(yes, Yes::Said(_)) {
            self.wrong = if good { 0 } else { self.wrong + 1 };
            self.again = if self.wrong < 3 { 0 } else { now + (5u64 << (self.wrong - 3).min(8)) };
        }
        if good { Ok(()) } else { Err(Fault::Unconfirmed) }
    }
}

/// The finger of the tests.
#[cfg(test)]
pub(crate) struct Finger(aws_lc_rs::signature::EcdsaKeyPair);
#[cfg(test)]
impl Finger {
    pub(crate) fn new() -> Finger {
        use aws_lc_rs::signature::{EcdsaKeyPair, ECDSA_P256_SHA256_ASN1_SIGNING as WAY};
        let r = aws_lc_rs::rand::SystemRandom::new();
        let made = EcdsaKeyPair::generate_pkcs8(&WAY, &r).expect("a key");
        Finger(EcdsaKeyPair::from_pkcs8(&WAY, made.as_ref()).expect("a key"))
    }
    pub(crate) fn known(&self) -> Known {
        Known::P256(aws_lc_rs::signature::KeyPair::public_key(&self.0).as_ref().to_vec())
    }
    pub(crate) fn sign(&self, q: &Question) -> Yes {
        Yes::Signed(self.0.sign(&aws_lc_rs::rand::SystemRandom::new(), &q.bytes()).expect("it signs").as_ref().to_vec())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_yes_is_for_one_thing_and_one_time() {
        let (mine, other) = (Finger::new(), Finger::new());
        let known = [mine.known()];
        let mut j = Judge::default();
        let no = |_: &str| false;
        let q = j.ask(Act::Show, "conta-a", "senha", 100).expect("a question");
        let yes = mine.sign(&q);
        assert_eq!(j.yes((&q.bytes(), &yes), (Act::Show, "conta-a", "senha"), &known, no, 101), Ok(()));
        assert_eq!(j.yes((&q.bytes(), &yes), (Act::Show, "conta-a", "senha"), &known, no, 101), Err(Fault::Unconfirmed), "twice");
        for (act, alias, about) in [(Act::Copy, "conta-a", "senha"), (Act::Show, "conta-b", "senha"), (Act::Show, "conta-a", "notas")] {
            let q = j.ask(Act::Show, "conta-a", "senha", 100).expect("a question");
            assert_eq!(j.yes((&q.bytes(), &mine.sign(&q)), (act, alias, about), &known, no, 101), Err(Fault::Unconfirmed));
        }
        let q = j.ask(Act::Show, "conta-a", "senha", 100).expect("a question");
        assert_eq!(j.yes((&q.bytes(), &mine.sign(&q)), (Act::Show, "conta-a", "senha"), &known, no, 100 + WAITS), Err(Fault::Unconfirmed), "late");
        let q = j.ask(Act::Show, "conta-a", "senha", 100).expect("a question");
        assert_eq!(j.yes((&q.bytes(), &other.sign(&q)), (Act::Show, "conta-a", "senha"), &known, no, 101), Err(Fault::Unconfirmed), "another finger");
        let made_up = Question { act: Act::Show, alias: "conta-a".into(), about: "senha".into(), until: 500, once: [0; 32] };
        assert_eq!(j.yes((&made_up.bytes(), &mine.sign(&made_up)), (Act::Show, "conta-a", "senha"), &known, no, 101), Err(Fault::Unconfirmed), "a question from outside");
    }

    #[test]
    fn who_tries_passwords_waits_more_each_time() {
        let mut j = Judge::default();
        let mut now = 100;
        let try_ = |j: &mut Judge, now: u64, words: &str| {
            let q = j.ask(Act::Show, "a", "", now).expect("a question");
            j.yes((&q.bytes(), &Yes::Said(Secret::from(words))), (Act::Show, "a", ""), &[], |s| s == "certa", now)
        };
        for _ in 0..3 {
            assert_eq!(try_(&mut j, now, "errada"), Err(Fault::Unconfirmed));
        }
        assert_eq!(try_(&mut j, now, "certa"), Err(Fault::TooSoon));
        now += 5;
        assert_eq!(try_(&mut j, now, "errada"), Err(Fault::Unconfirmed));
        assert_eq!(try_(&mut j, now + 9, "certa"), Err(Fault::TooSoon));
        assert_eq!(try_(&mut j, now + 10, "certa"), Ok(()));
        assert_eq!(try_(&mut j, now + 10, "certa"), Ok(()));
    }

    /// What Windows Hello gives is RSA with PKCS#1, and openssl makes the same.
    #[test]
    fn a_signature_like_the_one_of_windows_hello() {
        use std::process::Command;
        let at = std::env::temp_dir().join(format!("boxbox-cofre-rsa-{}", std::process::id()));
        std::fs::create_dir_all(&at).expect("a folder");
        let run = |args: &[&str]| assert!(Command::new("openssl").current_dir(&at).args(args).output().expect("openssl").status.success(), "{args:?}");
        let q = Judge::default().ask(Act::Copy, "conta-a", "senha", 1).expect("a question");
        std::fs::write(at.join("q"), q.bytes()).expect("it is written");
        run(&["genrsa", "-out", "k.pem", "2048"]);
        run(&["rsa", "-in", "k.pem", "-RSAPublicKey_out", "-outform", "DER", "-out", "p.der"]);
        run(&["dgst", "-sha256", "-sign", "k.pem", "-out", "s", "q"]);
        let (key, by) = (Known::Rsa(std::fs::read(at.join("p.der")).expect("a key")), std::fs::read(at.join("s")).expect("a signature"));
        std::fs::remove_dir_all(&at).expect("it goes away");
        assert!(key.signed(&q.bytes(), &by));
        let mut odd = q.bytes();
        odd[40] ^= 1;
        assert!(!key.signed(&odd, &by) && !key.signed(&q.bytes(), &[0; 256]));
        assert_eq!(Known::read(&key.pack()), Some(key));
    }
}
