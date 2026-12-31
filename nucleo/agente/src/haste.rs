//! How long somebody waits for an answer in the conversation. Every question made for it, in this thread, takes its time from here: first
//! the whole way, with the tools, and what is left is for a short question that even a slow computer answers. `Haste` of src/Dross.cs.
use crate::rx::rx;
use boxbox_guarda::text::{plain, words};
use std::cell::RefCell;
use std::time::Instant;

/// Milliseconds: the whole way, and all of it.
const FULL: u64 = 40_000;
const ALL: u64 = 60_000;
/// What it may think before it writes.
const THINKS: usize = 2500;
/// With less than this nobody is asked.
const LEAST: u64 = 400;

#[derive(Clone)]
struct Clock {
    began: Instant,
    slow: u64,
    full: u64,
    all: u64,
    light: bool,
    /// How many tokens a model of this computer may write; 0: as many as it was told.
    room: usize,
    /// Why the last question brought nothing.
    fell: Option<Fell>,
    /// Who has just lost the thread in this very answer: the second chance goes to somebody else, when there is somebody.
    avoid: Option<String>,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Fell {
    Late,
    Empty,
}

thread_local!(static NOW: RefCell<Option<Clock>> = const { RefCell::new(None) });

/// While this lives, whoever asks an AI in this thread is in a hurry.
pub struct Haste(Option<Clock>);

impl Drop for Haste {
    fn drop(&mut self) {
        NOW.set(self.0.take());
    }
}

fn with<T>(f: impl FnOnce(&mut Clock) -> T) -> Option<T> {
    NOW.with_borrow_mut(|n| n.as_mut().map(f))
}

fn hold(slow: u64, full: u64, all: u64, room: usize) -> Haste {
    Haste(NOW.replace(Some(Clock { began: Instant::now(), slow, full, all, light: false, room, fell: None, avoid: None })))
}

/// `long`: the work is long by nature.
pub fn begin(long: bool) -> Haste {
    let (full, all) = if long { (120_000, 150_000) } else { (FULL, ALL) };
    hold(1, full, all, if long { 0 } else { 1200 })
}

/// This computer was measured writing slowly, and gets twice the time: there the short way would be the only one.
pub fn slower() {
    with(|c| {
        if c.slow == 1 {
            (c.slow, c.full, c.all) = (2, c.full * 2, c.all * 2);
        }
    });
}

/// For one question that is not worth more than this.
pub fn brief(ms: u64) -> Haste {
    hold(1, ms, ms, 0)
}

/// Work that is long by nature: a file, the last work done again, a long message.
pub fn long(request: &str, again: bool) -> bool {
    again || crate::chat::paper(request) || words(request).len() > 40 || rx!(r"\b(?:pdf|documentos?|planilhas?|slides?|apresentac\w+|word|excel|csv|arquivos?|relatorios?|contratos?|curriculos?|videos?)\b").hit(&plain(request))
}

/// Milliseconds that are left. None when nobody is waiting; an error when there is no time for one more question.
pub fn left() -> Result<Option<u64>, Fell> {
    let left = with(|c| (if c.light { c.all } else { c.full }).saturating_sub(u64::try_from(c.began.elapsed().as_millis()).unwrap_or(u64::MAX)));
    match left {
        Some(l) if l < LEAST => Err(Fell::Late),
        left => Ok(left),
    }
}

/// How many tokens a model of this computer may write, with what it thinks before.
pub fn room(most: usize) -> usize {
    with(|c| c.room).filter(|r| *r > 0).map_or(most, |r| (r + THINKS).min(most))
}

/// A real work, that is done and then looked at.
pub fn widen() {
    with(|c| {
        c.full = c.full.max(120_000 * c.slow);
        c.all = c.all.max(150_000 * c.slow);
        c.room = if c.room == 0 { 0 } else { c.room.max(1500) };
    });
}

/// From here on, only the short question. It always has its part, and only once.
pub fn lighten(room: usize) {
    with(|c| {
        if !c.light {
            let used = u64::try_from(c.began.elapsed().as_millis()).unwrap_or(u64::MAX);
            c.light = true;
            c.all = c.all.max(used.saturating_add((ALL - FULL) * c.slow));
            c.room = room;
        }
    });
}

/// Whoever asks says why nothing came, and who answers takes it once.
pub fn falls(why: Fell) {
    with(|c| c.fell = Some(why));
}

pub fn fell() -> Option<Fell> {
    with(|c| c.fell.take()).flatten()
}

pub fn avoid(key: &str) {
    with(|c| c.avoid = Some(key.to_owned()));
}

pub fn avoided() -> Option<String> {
    with(|c| c.avoid.clone()).flatten()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_short_question_always_has_its_part() {
        assert_eq!((left(), room(3000), fell(), avoided()), (Ok(None), 3000, None, None));
        {
            let _whole = begin(false);
            assert!(left().is_ok_and(|l| l.is_some_and(|l| (39_000..=40_000).contains(&l))) && room(9000) == 3700);
            falls(Fell::Empty);
            avoid("own/a");
            assert_eq!((fell(), fell(), avoided().as_deref()), (Some(Fell::Empty), None, Some("own/a")));
            {
                let _brief = brief(100);
                assert_eq!((left(), avoided()), (Err(Fell::Late), None));
                // The whole way is over, and this is what it was kept for.
                lighten(250);
                assert!(left().is_ok_and(|l| l.is_some_and(|l| l > 19_000)) && room(9000) == 2750);
            }
            widen();
            assert!(left().is_ok_and(|l| l.is_some_and(|l| l > 119_000)) && room(9000) == 4000);
            assert!(std::thread::spawn(|| left() == Ok(None)).join().expect("another one"));
        }
        assert_eq!((left(), avoided()), (Ok(None), None));
        let _slow = begin(true);
        slower();
        slower();
        assert!(left().is_ok_and(|l| l.is_some_and(|l| l > 239_000)) && room(3000) == 3000);
    }
}
