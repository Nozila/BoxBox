//! What the person erased from the memory, or put right in it: `Refusal` of the C#. It does not come back by itself, only when they
//! ask for it to be kept. The words are not written down, only a number for each one: enough to recognize the same thing, and
//! nobody reads there what was erased.
use crate::json::Json;
use crate::recall::stem;
use crate::rx::{group, rx};
use crate::talk::prefix;
use boxbox_guarda::text::{plain, units};

/// It denies, whatever it is about.
pub(crate) const NO: &str = "-";
const MOST: usize = 200;

fn add(l: &mut Vec<String>, w: String) {
    if !l.contains(&w) {
        l.push(w);
    }
}

/// The words that say what it is about, without their endings and without the names of the person, and [`NO`] when it denies.
pub(crate) fn meant(text: &str, names: &[String]) -> Vec<String> {
    let (mut some, mut all, mut no) = (Vec::new(), Vec::new(), false);
    let p = plain(text);
    for c in rx!(r"\d+|\p{L}+").all(&p) {
        let w = group(&c, 0);
        if rx!(r"^(?:nao|nunca|jamais|sem|odei\w*|detest\w*|never|not|hate\w*)$").hit(w) {
            no = true;
        } else if w.starts_with(char::is_numeric) {
            let bare = w.trim_start_matches('0');
            add(&mut some, if bare.is_empty() { "0" } else { bare }.to_owned());
        } else {
            let s = prefix(stem(w), 5).to_owned();
            add(&mut all, s.clone());
            let loose = rx!(r"^(?:que|com|uma|para|pra|por|dos|das|nos|nas|meu|minha|meus|minhas|seu|sua|ele|ela|mais|tem|ter|sou|ser|sao|foi|esta|estou|the|and|has|is|are|am|gost\w*|pref\w*|ador\w*|cost\w*|usuari\w*|pesso\w*|like\w*|love\w*|user)$");
            if units(w) > 2 && !loose.hit(w) && !names.iter().any(|n| plain(n) == w) {
                add(&mut some, s);
            }
        }
    }
    let mut out = if some.is_empty() { all } else { some };
    if no {
        out.push(NO.to_owned());
    }
    out
}

fn mark(w: &str) -> String {
    if w == NO {
        return w.to_owned();
    }
    let h = w.encode_utf16().fold(2_166_136_261_u32, |h, c| (h ^ u32::from(c)).wrapping_mul(16_777_619));
    format!("{h:08x}")
}

fn marks(text: &str, names: &[String]) -> Vec<String> {
    let mut l = Vec::new();
    for w in meant(text, names) {
        add(&mut l, mark(&w));
    }
    l
}

/// Six words in ten are of both, and both deny it or none does.
fn same<T: AsRef<str>>(a: &[T], b: &[String]) -> bool {
    let has = |l: &[String], w: &str| l.iter().any(|x| x == w);
    let denies = a.iter().any(|w| w.as_ref() == NO);
    if denies != has(b, NO) {
        return false;
    }
    let both = a.iter().map(AsRef::as_ref).filter(|w| *w != NO && has(b, w)).count();
    let all = a.len() + b.len() - if denies { 2 } else { 0 } - both;
    all > 0 && both * 10 >= all * 6
}

/// The same thing, whatever the numbers in it and whether it is denied.
pub(crate) fn alike(a: &str, b: &str, names: &[String]) -> bool {
    let bare = |s: &str| meant(s, names).into_iter().filter(|w| w != NO && !w.starts_with(char::is_numeric)).collect::<Vec<_>>();
    let a = bare(a);
    !a.is_empty() && same(&a, &bare(b))
}

fn find(refused: &[Json], s: &[String]) -> Option<usize> {
    refused.iter().position(|r| same(&r.str().unwrap_or("").split(' ').collect::<Vec<_>>(), s))
}

/// The person already erased this, or put it right.
pub(crate) fn has(refused: &[Json], text: &str, names: &[String]) -> bool {
    let s = marks(text, names);
    !s.is_empty() && find(refused, &s).is_some()
}

/// Whether anything changed.
pub(crate) fn note(refused: &mut Vec<Json>, text: &str, names: &[String]) -> bool {
    let s = marks(text, names);
    if s.is_empty() || find(refused, &s).is_some() {
        return false;
    }
    refused.push(Json::Text(s.join(" ")));
    if refused.len() > MOST {
        refused.remove(0);
    }
    true
}

/// The person wants it after all.
pub(crate) fn lift(refused: &mut Vec<Json>, text: &str, names: &[String]) -> bool {
    let (s, had) = (marks(text, names), refused.len());
    while let Some(i) = find(refused, &s) {
        refused.remove(i);
    }
    refused.len() < had
}
