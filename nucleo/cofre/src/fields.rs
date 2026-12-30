//! Bytes that are erased when nobody needs them, and the simple way they are written: a tag, a size, the bytes. There is no JSON here,
//! because its readers leave copies of what they read behind.
use std::fmt;
use zeroize::Zeroizing;

/// It is erased when it goes away, and it never writes itself in a message.
#[derive(Clone, Default, PartialEq, Eq)]
pub struct Secret(Zeroizing<Vec<u8>>);

impl Secret {
    pub fn new(from: Vec<u8>) -> Secret {
        Secret(Zeroizing::new(from))
    }
    pub fn bytes(&self) -> &[u8] {
        &self.0
    }
    pub fn text(&self) -> Option<&str> {
        std::str::from_utf8(&self.0).ok()
    }
    pub fn is_empty(&self) -> bool {
        self.0.is_empty()
    }
}

impl From<&str> for Secret {
    fn from(s: &str) -> Secret {
        Secret::new(s.as_bytes().to_vec())
    }
}

impl From<&[u8]> for Secret {
    fn from(b: &[u8]) -> Secret {
        Secret::new(b.to_vec())
    }
}

impl fmt::Debug for Secret {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        f.write_str("••••")
    }
}

#[derive(Clone, Default, Debug)]
pub struct Fields(Vec<(u8, Secret)>);

impl Fields {
    pub fn new() -> Fields {
        Fields::default()
    }
    #[must_use]
    pub fn with(mut self, tag: u8, value: impl AsRef<[u8]>) -> Fields {
        self.put(tag, value);
        self
    }
    /// What is in the other comes after.
    #[must_use]
    pub fn and(mut self, other: Fields) -> Fields {
        self.0.extend(other.0);
        self
    }
    pub fn put(&mut self, tag: u8, value: impl AsRef<[u8]>) {
        self.0.push((tag, Secret::from(value.as_ref())));
    }
    pub fn get(&self, tag: u8) -> Option<&[u8]> {
        self.0.iter().find(|(t, _)| *t == tag).map(|(_, v)| v.bytes())
    }
    pub fn all(&self, tag: u8) -> impl Iterator<Item = &[u8]> {
        self.0.iter().filter(move |(t, _)| *t == tag).map(|(_, v)| v.bytes())
    }
    /// Empty when it is not there or is not text.
    pub fn text(&self, tag: u8) -> String {
        self.get(tag).and_then(|b| std::str::from_utf8(b).ok()).unwrap_or_default().to_owned()
    }
    pub fn number(&self, tag: u8) -> Option<u64> {
        self.get(tag)?.try_into().ok().map(u64::from_le_bytes)
    }
    /// The size is known before, so that growing does not leave pieces behind.
    pub fn pack(&self) -> Secret {
        let mut out = Vec::with_capacity(self.0.iter().map(|(_, v)| v.bytes().len() + 5).sum());
        for (tag, value) in &self.0 {
            out.push(*tag);
            out.extend_from_slice(&u32::try_from(value.bytes().len()).unwrap_or(u32::MAX).to_le_bytes());
            out.extend_from_slice(value.bytes());
        }
        Secret::new(out)
    }
    /// None when a size does not fit in what there is.
    pub fn read(mut from: &[u8]) -> Option<Fields> {
        let mut all = Fields::new();
        while !from.is_empty() {
            let (head, rest) = from.split_at_checked(5)?;
            let size = u32::from_le_bytes(head[1..].try_into().ok()?) as usize;
            let (value, rest) = rest.split_at_checked(size)?;
            all.put(head[0], value);
            from = rest;
        }
        Some(all)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn it_comes_back_and_never_says_what_it_is() {
        let f = Fields::new().with(1, "Lua Torta").with(2, 7u64.to_le_bytes()).with(1, "é").with(3, "");
        let back = Fields::read(f.pack().bytes()).expect("it is whole");
        assert_eq!((back.text(1).as_str(), back.number(2), back.all(1).count(), back.get(3), back.get(4)), ("Lua Torta", Some(7), 2, Some(&b""[..]), None));
        assert!(!format!("{f:?}{:?}", Secret::from("Lua Torta")).contains("Lua"));
        let whole = f.pack();
        for cut in 1..whole.bytes().len() {
            if let Some(part) = Fields::read(&whole.bytes()[..cut]) {
                assert!(part.0.len() < 4);
            }
        }
        assert!(Fields::read(&[1, 255, 255, 255, 255, 0]).is_none());
    }
}
