//! What was used, when, where and by whom. Never a value, never the rest of an address, never what was asked. Closed like the accounts,
//! because where somebody has an account is also of that person. Each line holds the one before: a line changed or taken from the middle
//! is noticed.
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use crate::seal::{self, Suite};
use std::fs::{self, OpenOptions};
use std::io::Write;
use std::path::{Path, PathBuf};

/// More than this and only the newest half stays.
const MOST: usize = 4000;

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Line {
    pub when: u64,
    pub alias: String,
    pub act: String,
    pub place: String,
    pub who: String,
    pub how: String,
}

pub struct Log {
    file: PathBuf,
    key: Secret,
    last: [u8; 32],
    count: usize,
}

fn sum(b: &[u8]) -> [u8; 32] {
    aws_lc_rs::digest::digest(&aws_lc_rs::digest::SHA256, b).as_ref().try_into().unwrap_or_default()
}

impl Log {
    /// One that was changed is put aside, and is never taken for a good one.
    pub fn open(file: &Path, key: Secret) -> Log {
        let mut l = Log { file: file.to_owned(), key, last: [0; 32], count: 0 };
        if l.walk().is_err() {
            let _ = fs::rename(file, file.with_extension("mexido"));
            (l.last, l.count) = ([0; 32], 0);
        }
        l
    }
    fn walk(&mut self) -> Result<Vec<Line>> {
        let b = match fs::read(&self.file) {
            Ok(b) => b,
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => Vec::new(),
            Err(_) => return Err(Fault::Disk),
        };
        let (mut rest, mut last, mut all) = (&b[..], [0; 32], Vec::new());
        while !rest.is_empty() {
            let (size, after) = rest.split_at_checked(4).ok_or(Fault::Broken)?;
            let (one, after) = after.split_at_checked(u32::from_le_bytes([size[0], size[1], size[2], size[3]]) as usize).ok_or(Fault::Broken)?;
            let (suite, body) = one.split_first().ok_or(Fault::Broken)?;
            let f = seal::open(Suite::of(*suite)?, self.key.bytes(), "uso", &last, body)?;
            let f = Fields::read(f.bytes()).ok_or(Fault::Broken)?;
            all.push(Line { when: f.number(1).ok_or(Fault::Broken)?, alias: f.text(2), act: f.text(3), place: f.text(4), who: f.text(5), how: f.text(6) });
            (last, rest) = (sum(one), after);
        }
        (self.last, self.count) = (last, all.len());
        Ok(all)
    }
    pub fn all(&mut self) -> Result<Vec<Line>> {
        self.walk()
    }
    fn one(&mut self, l: &Line) -> Result<Vec<u8>> {
        let f = Fields::new().with(1, l.when.to_le_bytes()).with(2, &l.alias).with(3, &l.act).with(4, &l.place).with(5, &l.who).with(6, &l.how);
        let one = [&[Suite::NOW as u8][..], &seal::seal(Suite::NOW, self.key.bytes(), "uso", &self.last, f.pack().bytes())?].concat();
        self.last = sum(&one);
        self.count += 1;
        Ok([&u32::try_from(one.len()).unwrap_or(u32::MAX).to_le_bytes()[..], &one].concat())
    }
    pub fn add(&mut self, l: &Line) -> Result<()> {
        if self.count >= MOST {
            let all = self.walk()?;
            (self.last, self.count) = ([0; 32], 0);
            let b = all[all.len() / 2..].iter().map(|l| self.one(l)).collect::<Result<Vec<_>>>()?.concat();
            let next = self.file.with_extension("novo-uso");
            fs::write(&next, b)?;
            fs::rename(&next, &self.file)?;
        }
        let b = self.one(l)?;
        Ok(OpenOptions::new().create(true).append(true).open(&self.file)?.write_all(&b)?)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_line_taken_or_changed_is_noticed() {
        let at = std::env::temp_dir().join(format!("boxbox-cofre-uso-{}", std::process::id()));
        fs::create_dir_all(&at).expect("a folder");
        let file = at.join("uso.cofre");
        let line = |n: u64| Line { when: n, alias: format!("conta-{n}"), act: "preencher".into(), place: "example.com".into(), who: "ia".into(), how: "ok".into() };
        let key = || Secret::from("uma chave de teste");
        let mut l = Log::open(&file, key());
        let mut ends = vec![0];
        for n in 0..3 {
            l.add(&line(n)).expect("it is kept");
            ends.push(fs::read(&file).expect("it is there").len());
        }
        assert_eq!(Log::open(&file, key()).all(), Ok(vec![line(0), line(1), line(2)]));
        let good = fs::read(&file).expect("it is there");
        assert!(!good.windows(7).any(|w| w == b"example"));
        fs::write(&file, [&good[..ends[1]], &good[ends[2]..]].concat()).expect("it is written");
        assert_eq!(l.all(), Err(Fault::Broken));
        assert_eq!(Log::open(&file, key()).all(), Ok(Vec::new()));
        assert!(at.join("uso.mexido").exists());
        let mut l = Log::open(&file, key());
        l.count = MOST;
        for n in 0..4 {
            l.count = if n == 3 { MOST } else { l.count.min(9) };
            l.add(&line(n)).expect("it is kept");
        }
        assert_eq!(l.all().map(|a| a.len()), Ok(3), "the newest half and the new one");
        let _ = fs::remove_dir_all(&at);
    }
}
