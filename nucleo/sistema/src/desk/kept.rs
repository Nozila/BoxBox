//! What was read of the windows beside, kept for some seconds: reading four of them at every look takes longer than the rest of the
//! look, and they almost never change. `Memo` of src/Hands.cs.
use std::collections::HashMap;
use std::time::{Duration, Instant};

pub(super) struct Kept<T>(HashMap<u64, One<T>>);

struct One<T> {
    /// The title and the place that the window had. Empty when what was known of it does not count any more.
    key: String,
    /// When the reading began.
    at: Instant,
    all: Vec<T>,
}

impl<T> Default for Kept<T> {
    fn default() -> Self {
        Kept(HashMap::new())
    }
}

impl<T: Clone> Kept<T> {
    /// What this window has, when it still is what it was and was read not longer than this ago.
    pub(super) fn of(&self, id: u64, key: &str, most: Duration, now: Instant) -> Option<Vec<T>> {
        let one = self.0.get(&id).filter(|o| !o.key.is_empty() && o.key == key)?;
        (now.saturating_duration_since(one.at) < most).then(|| one.all.clone())
    }

    /// A reading that is over, also when nobody was waiting for it any more. One that began before the window was used, or before
    /// another one, is not news. Gives back what is not needed.
    pub(super) fn put(&mut self, id: u64, key: &str, began: Instant, all: Vec<T>) -> Vec<T> {
        if self.0.get(&id).is_some_and(|o| o.at > began) {
            return all;
        }
        self.0.insert(id, One { key: key.to_owned(), at: began, all }).map_or_else(Vec::new, |o| o.all)
    }

    /// Something was done in it: what is known of it is of before.
    pub(super) fn forget(&mut self, id: u64, now: Instant) -> Vec<T> {
        self.0.insert(id, One { key: String::new(), at: now, all: Vec::new() }).map_or_else(Vec::new, |o| o.all)
    }

    /// Only these are still beside.
    pub(super) fn only(&mut self, ids: &[u64]) -> Vec<T> {
        let gone: Vec<u64> = self.0.iter().filter(|(id, o)| !ids.contains(id) && !o.key.is_empty()).map(|(id, _)| *id).collect();
        gone.into_iter().filter_map(|id| self.0.remove(&id)).flat_map(|o| o.all).collect()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn it_is_kept_for_some_seconds_and_only_while_it_is_the_same() {
        let (start, long) = (Instant::now(), Duration::from_secs(4));
        let at = |ms| start + Duration::from_millis(ms);
        let mut k = Kept::default();
        assert_eq!(k.of(7, "Mapa 0:0", long, start), None);
        assert_eq!(k.put(7, "Mapa 0:0", at(0), vec!["a"]), Vec::<&str>::new());
        assert_eq!((k.of(7, "Mapa 0:0", long, at(3999)), k.of(7, "Mapa 0:0", long, at(4000))), (Some(vec!["a"]), None));
        // Of the same program it is read again much sooner.
        assert_eq!(k.of(7, "Mapa 0:0", Duration::from_millis(400), at(500)), None);
        // It moved, or it has another title.
        assert_eq!((k.of(7, "Mapa 9:0", long, at(1)), k.of(8, "Mapa 0:0", long, at(1))), (None, None));
        // It was used: what is known does not count, not even a reading that began before and ends now.
        assert_eq!(k.forget(7, at(100)), ["a"]);
        assert_eq!((k.of(7, "Mapa 0:0", long, at(101)), k.of(7, "", long, at(101))), (None, None));
        assert_eq!((k.put(7, "Mapa 0:0", at(90), vec!["b"]), k.of(7, "Mapa 0:0", long, at(120))), (vec!["b"], None));
        k.put(7, "Mapa 0:0", at(110), vec!["c"]);
        assert_eq!(k.of(7, "Mapa 0:0", long, at(120)), Some(vec!["c"]));
        assert_eq!((k.only(&[7]), k.only(&[8]), k.of(7, "Mapa 0:0", long, at(120))), (vec![], vec!["c"], None));
    }
}
