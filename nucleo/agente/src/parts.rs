//! The parts of a request, each with what shows that somebody dealt with it. Whether it came out right is for who judges; this only
//! says that nobody touched it. Shares_ of src/Whole.cs.
use crate::checks::{asks, then};
use crate::method::{about, same, DOES, VERBS};
use crate::news::all;
use crate::rx::{escape, group, rx, Rx};
use crate::sight::alias;
use crate::steps::Line;
use boxbox_guarda::guard::{presses, Sight};
use boxbox_guarda::text::{plain, units, words};
use std::sync::LazyLock;

static CUT: LazyLock<Rx> = LazyLock::new(|| {
    let after = format!(r"(?:(?:depois|entao|then|tambem|also|ai)\s+)?(?:me\s+|ja\s+)?(?=(?:{})\b)", *VERBS);
    Rx::new(&format!(r"\s*(?:[,;]|\.\s)\s*(?:(?:e|and)\s+)?{after}|\s+(?:e|and|depois|then)\s+{after}"))
});

pub fn split(request: &str) -> Vec<String> {
    let t = plain(request);
    CUT.split(t.trim().trim_end_matches(['.', '!'])).into_iter().map(str::trim).filter(|p| !p.is_empty()).map(str::to_owned).collect()
}

/// A key that does by itself what a verb says.
const KEYS: [(&str, &[&str]); 7] = [
    ("salv|grav|save", &["ctrl+s"]),
    ("copi", &["ctrl+c"]),
    ("col", &["ctrl+v"]),
    ("imprim|print", &["ctrl+p"]),
    ("pesquis|procur|busc|busqu|envi|mand|send|confirm", &["enter"]),
    ("fech|close", &["alt+f4", "ctrl+w"]),
    ("apag|exclu|remov|delete|remove", &["delete", "del"]),
];

fn touched(part: &str, evidence: &str, done: &[&Line]) -> bool {
    let (has, flat) = (words(evidence), plain(evidence));
    if about(part).iter().any(|w| same(w, &has) || alias(w).iter().any(|o| flat.contains(o))) {
        return true;
    }
    let Some(verb) = words(part).into_iter().find(|w| DOES.hit(w)) else { return true };
    let root = rx!("^([a-z]{3,}?)(?:ar|er|ir|ue|a|e|i)$").caps(&verb).map_or(verb.clone(), |m| group(&m, 1).to_owned());
    if units(&root) < 3 || has.iter().any(|x| x.starts_with(&root)) {
        return true;
    }
    let twin = |o: &&str| Rx::new(&format!(r"\b{}\b", escape(o))).hit(&flat);
    if ["ar", "er", "ir"].iter().any(|end| alias(&format!("{root}{end}")).iter().any(&twin)) {
        return true;
    }
    let pressed = |key: &str| done.iter().any(|s| s.verb == "tecla" && presses(&s.target).iter().any(|k| k == key));
    KEYS.iter().any(|(roots, keys)| Rx::new(&format!("^(?:{roots})")).hit(&root) && keys.iter().any(|k| pressed(k)))
}

/// "O modo noturno já estava ligado": nothing was done about it because there was nothing to do. It counts when it says this of the
/// part that is left, or of nothing that belongs to another part. Whether it is true is seen by who judges the end, on the screen.
pub fn was(request: &str, left: &str, said: &str) -> bool {
    let already = rx!(r"\bja (?:esta|estao|estava|estavam|ta|tava|era|eram|tinha|tinham|havia|existia|existe|foi|vem|vinha)\b|\bnao (?:ha|havia|tinha|existe|existia)\b|\b(?:already|there (?:was|is) no)\b");
    let (mine, said) = (about(left), plain(said));
    rx!(r"[.;,:]|\b(?:e|mas|and|but)\b").split(&said).into_iter().filter(|c| already.hit(c)).any(|clause| {
        let has = words(clause);
        let speaks = |l: &[String]| l.iter().any(|w| same(w, &has));
        speaks(&mine) || !split(request).iter().any(|p| p != left && speaks(&about(p)))
    })
}

/// The part that nothing speaks of: no step, nothing they caused, nothing on the screen, when
/// every step that was done belongs to another part. None when there is none, or when it cannot be told.
pub fn left(request: &str, done: &[Line], told: &[String], now: &Sight) -> Option<String> {
    let turns = rx!(r"\b(?:nao|sem|not|don.?t|without|se|if|ou|or)\b");
    if now.shut.is_some() || done.is_empty() || asks(request) || then(request).is_some() || turns.hit(&plain(request)) {
        return None;
    }
    let parts = split(request);
    if parts.len() < 2 {
        return None;
    }
    let mut seen = all(now);
    for x in &now.spots {
        seen.extend(["\n", &x.name, " ", if x.secret { "" } else { &x.value }]);
    }
    for s in &now.sides {
        seen.extend(["\n", &s.title]);
    }
    for t in told.iter().filter(|t| !t.starts_with("quis ") && !rx!(" -> (?:falhou|não fiz|não repeti)").hit(t)) {
        seen.extend(["\n", t]);
    }
    let every: Vec<&Line> = done.iter().collect();
    let mut open = parts.iter().filter(|p| !touched(p, &seen, &every));
    let part = open.next()?;
    if open.next().is_some() {
        return None;
    }
    let acts = |s: &&Line| matches!(s.verb.as_str(), "clicar" | "duplo" | "direito" | "ponto" | "tecla" | "arrastar" | "escrever" | "somar" | "ate" | "desenhar" | "tracar");
    let others = |s: &Line| {
        let own = format!("{} {}", s.target, s.text.as_deref().unwrap_or(""));
        parts.iter().any(|p| p != part && touched(p, &own, &[s]))
    };
    // One that belongs to none of them may be how it was done.
    done.iter().filter(acts).all(others).then(|| part.clone())
}
