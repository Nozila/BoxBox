//! Takes a value out of what comes back. Some services answer with what they received, and some errors say the key that was wrong: who
//! asked for the request would read it there.
use crate::fields::Secret;

const B64: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

/// The letters that this value always gives in base64, wherever it begins inside of something longer.
fn base64(value: &[u8], skip: usize) -> Secret {
    let bits = |i: usize| -> Option<u8> { if i < skip { None } else { value.get(i - skip).copied() } };
    let mut out = Vec::with_capacity(value.len() * 2);
    for letter in 0..((skip + value.len()) * 8).div_ceil(6) {
        let first = letter * 6;
        let (a, b) = (first / 8, (first + 5) / 8);
        let (Some(x), Some(y)) = (bits(a), bits(b)) else { continue };
        let two = u16::from(x) << 8 | if a == b { 0 } else { u16::from(y) };
        out.push(B64[usize::from(two >> (10 - first % 8)) & 63]);
    }
    Secret::new(out)
}

/// The ways one value may be written by who answers.
pub fn shapes(value: &[u8]) -> Vec<Secret> {
    let mut all = vec![Secret::from(value)];
    let hex = |upper: bool| -> Vec<u8> { value.iter().flat_map(|b| if upper { format!("{b:02X}") } else { format!("{b:02x}") }.into_bytes()).collect() };
    let percent = |upper: bool| -> Vec<u8> {
        let one = |b: &u8| {
            if b.is_ascii_alphanumeric() || b"-_.~".contains(b) {
                vec![*b]
            } else if upper {
                format!("%{b:02X}").into_bytes()
            } else {
                format!("%{b:02x}").into_bytes()
            }
        };
        value.iter().flat_map(one).collect()
    };
    let escaped = |also: &[u8]| -> Vec<u8> { value.iter().flat_map(|b| if b"\"\\".contains(b) || also.contains(b) { vec![b'\\', *b] } else { vec![*b] }).collect() };
    let unicode: Vec<u8> = value.iter().flat_map(|b| if b"\"\\<>&'+".contains(b) { format!("\\u{:04x}", b).into_bytes() } else { vec![*b] }).collect();
    let html: Vec<u8> = value
        .iter()
        .flat_map(|b| match b {
            b'&' => b"&amp;".to_vec(),
            b'<' => b"&lt;".to_vec(),
            b'>' => b"&gt;".to_vec(),
            b'"' => b"&quot;".to_vec(),
            b'\'' => b"&#39;".to_vec(),
            b => vec![*b],
        })
        .collect();
    let back: Vec<u8> = value.iter().rev().copied().collect();
    all.extend([hex(false), hex(true), percent(false), percent(true), escaped(b""), escaped(b"/"), unicode, html, back].map(Secret::new));
    for skip in 0..3 {
        let b = base64(value, skip);
        if b.bytes().len() >= 8 {
            all.push(Secret::new(b.bytes().iter().map(|c| if *c == b'+' { b'-' } else if *c == b'/' { b'_' } else { *c }).collect()));
            all.push(b);
        }
    }
    let mut once: Vec<Secret> = Vec::new();
    all.into_iter().filter(|s| !s.is_empty()).for_each(|s| if !once.contains(&s) { once.push(s) });
    // The longest first: what is inside of another does not leave the ends of it behind.
    once.sort_by_key(|s| std::cmp::Reverse(s.bytes().len()));
    once
}

/// Works on pieces as they come, also when the value is cut between two of them.
pub struct Scrub {
    never: Vec<Secret>,
    put: Vec<u8>,
    held: Vec<u8>,
}

impl Scrub {
    pub fn new(value: &Secret, put: &str) -> Scrub {
        Scrub { never: if value.is_empty() { Vec::new() } else { shapes(value.bytes()) }, put: put.as_bytes().to_vec(), held: Vec::new() }
    }
    fn pass(&mut self, last: bool) -> Vec<u8> {
        let longest = self.never.first().map_or(0, |s| s.bytes().len());
        let (mut out, mut i) = (Vec::with_capacity(self.held.len()), 0);
        while i < self.held.len() && (last || self.held.len() - i >= longest) {
            match self.never.iter().find(|s| self.held[i..].starts_with(s.bytes())) {
                Some(s) => {
                    out.extend_from_slice(&self.put);
                    i += s.bytes().len();
                }
                None => {
                    out.push(self.held[i]);
                    i += 1;
                }
            }
        }
        zeroize::Zeroize::zeroize(&mut self.held[..i]);
        self.held.drain(..i);
        out
    }
    pub fn push(&mut self, b: &[u8]) -> Vec<u8> {
        self.held.extend_from_slice(b);
        self.pass(false)
    }
    pub fn end(&mut self) -> Vec<u8> {
        self.pass(true)
    }
    pub fn all(value: &Secret, put: &str, b: &[u8]) -> Vec<u8> {
        let mut s = Scrub::new(value, put);
        let mut out = s.push(b);
        out.extend(s.end());
        out
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn base64_is_found_wherever_it_begins() {
        assert_eq!(base64(b"Man", 0).text(), Some("TWFu"));
        assert_eq!(base64(b"foobar", 0).text(), Some("Zm9vYmFy"));
        // "ana:" + value, as in Basic.
        let whole = "YW5hOnNlbmhhLXBsYW50YWRhLTc="; // ana:senha-plantada-7
        assert!((0..3).any(|s| whole.contains(base64(b"senha-plantada-7", s).text().expect("letters"))));
    }

    #[test]
    fn it_goes_away_in_every_shape_and_in_every_cut() {
        let v = Secret::from("ch/ave+PLANT\"ada&7");
        for shape in shapes(v.bytes()) {
            let text = [b"antes ", shape.bytes(), b" depois ", shape.bytes()].concat();
            let want = b"antes [conta-a] depois [conta-a]".to_vec();
            assert_eq!(Scrub::all(&v, "[conta-a]", &text), want, "{:?}", shape.text());
            for cut in 0..text.len() {
                let mut s = Scrub::new(&v, "[conta-a]");
                let mut out = s.push(&text[..cut]);
                out.extend(s.push(&text[cut..]));
                out.extend(s.end());
                assert_eq!(out, want);
            }
        }
        assert_eq!(Scrub::all(&v, "x", b"nada aqui"), b"nada aqui");
        assert_eq!(Scrub::all(&Secret::default(), "x", b"nada aqui"), b"nada aqui");
    }
}
