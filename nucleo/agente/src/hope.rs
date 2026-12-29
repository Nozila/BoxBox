//! What the AI said it would see after a step, compared with what the screen shows, and what it says is still missing,
//! compared with what was done: src/Hope.cs. The comparison is made here, by the words, and never by the AI itself.
use crate::checks::{asks, could, single};
use crate::rx::{group, rx};
use crate::sight::{alias, windows};
use crate::talk::prefix;
use boxbox_guarda::guard::{Sight, Step};
use boxbox_guarda::text::{plain, short, units, words};
use std::collections::HashSet;

const NOTE: &str = "(esperava ver “";

/// "espero Salvar como" is not a step: it is what should show up because of the steps. None when the line is something else.
pub fn line(raw: &str) -> Option<String> {
    let m = rx!(r"(?i)^[-*•`\s]*espero\b\s*(?:ver\b)?\s*:?\s*(\S.*)$").caps(raw.trim())?;
    form(group(&m, 1))
}

/// The same, from "espera" of the form that a small AI fills. None when it left it out.
pub fn form(said: &str) -> Option<String> {
    let s = short(&rx!(r#"["“”`|]"#).swap(said, " "), 60);
    let s = s.trim_end_matches(['.', '…', ' ']);
    (!s.is_empty()).then(|| s.to_owned())
}

/// The words that say something about what is on the screen.
fn said(s: &str) -> Vec<String> {
    let filler = rx!(r"^(?:janela|tela|menu|botao|campo|aba|lista|pagina|caixa|opcao|opcoes|item|texto|mensagem|aviso|dialogo|programa|aplicativo|abrir|abre|aberto|aberta|abrindo|aparecer|aparece|mostrar|mostra|ver|com|que|uma|uns|dos|das|seu|sua|para|por|nos|nas|pelo|pela|the|and|with|window|screen|page|button|field|tab|list|dialog|open|opened|shows?|nova|novo|new|algum|alguma|resultado|nada|vazio|nenhum\w*)$");
    let mut l = words(s);
    l.retain(|w| (units(w) > 2 || rx!(r"\d").hit(w)) && !filler.hit(w));
    l
}

fn like(a: &str, b: &str) -> bool {
    a == b || units(a) > 4 && units(b) > 4 && prefix(a, 5) == prefix(b, 5)
}

fn any_like(all: &[String], w: &str) -> bool {
    all.iter().any(|x| like(x, w))
}

/// Every word that shows, in the window and in the ones beside it.
fn shown(s: &Sight) -> HashSet<String> {
    let mut h = HashSet::new();
    for w in windows(s) {
        h.extend(words(&format!("{} {}", w.title, w.address)));
        h.extend(w.texts.iter().flat_map(|t| words(t)));
        for x in &w.spots {
            let value = if x.secret { "" } else { x.value.as_str() };
            h.extend(words(&format!("{} {value} {}", x.name, x.mark.as_deref().unwrap_or(""))));
        }
    }
    h
}

/// true: it showed up, and was not there before. false: nothing of it is on the screen. None: nobody can tell, like when it was
/// already there or only a part of it came.
pub fn met(hoped: &str, before: Option<&Sight>, now: Option<&Sight>) -> Option<bool> {
    let (before, now) = (before?, now?);
    if hoped.is_empty() || before.shut.is_some() || now.shut.is_some() || now.spots.is_empty() {
        return None;
    }
    let bare = plain(hoped);
    let off = rx!(r"^(?:sumir|sair|que suma|fechar)\b\s*(.*)$").caps(&bare);
    let hoped = off.as_ref().map_or(hoped, |m| m.get(1).map_or("", |g| g.as_str()));
    let want = said(hoped);
    if want.is_empty() {
        return None;
    }
    let (was, has) = (shown(before), shown(now));
    let count = |h: &HashSet<String>, l: &[String]| l.iter().filter(|w| h.iter().any(|x| like(x, w))).count();
    let (old, there) = (count(&was, &want), count(&has, &want));
    if off.is_some() {
        return match there {
            n if n == want.len() => Some(false),
            0 if old > 0 => Some(true),
            _ => None,
        };
    }
    if there == want.len() {
        return (old < want.len()).then_some(true);
    }
    // Letters read from a picture may have come out wrong.
    if there > 0 || now.read {
        return None;
    }
    // The program may speak another language.
    let other = |name: &str| {
        let l = said(name);
        !l.is_empty() && count(&has, &l) == l.len()
    };
    (!alias(hoped).into_iter().any(other)).then_some(false)
}

/// Goes beside the step, in what was done.
pub fn missed(hoped: &str) -> String {
    format!(" {NOTE}{hoped}”, e não aconteceu)")
}

/// What was only hoped for is not on the screen, and cannot be quoted as if it were.
pub fn bare(past: &str) -> String {
    rx!(r" \(esperava ver “[^”]*”, e não aconteceu\)").swap(past, "")
}

/// The line of the last step: what it wanted to do and was not let is not a step.
pub fn last<S: AsRef<str>>(told: &[S]) -> Option<usize> {
    told.iter().rposition(|x| !x.as_ref().starts_with("quis "))
}

/// The screen itself says that the last step came to nothing.
pub fn idle(past: &str) -> bool {
    let l: Vec<&str> = past.trim().split('\n').collect();
    last(&l).is_some_and(|i| l[i..].iter().any(|x| x.contains(NOTE) || x.contains("=> nada mudou")))
}

/// Did the last step work, and is the whole request done? `worked`, `missing` and `proof` are what the AI answered, and only
/// count together with what the program saw by itself: a step that the screen shows that came to nothing, or a part that is in
/// the request and in no step. What is missing, or None.
pub fn open(request: &str, past: &str, worked: Option<bool>, missing: &str, proof: &str) -> Option<String> {
    if worked == Some(false) && idle(past) {
        return Some("o último passo não deu o resultado esperado".to_owned());
    }
    if asks(request) || single(request) {
        return None;
    }
    let left = missing.trim_matches([' ', '.', '"']);
    let bare_left = plain(left).trim().to_owned();
    let nothing = rx!(r"^(?:nada|nenhum\w*|nao falta\w*|nao ha|sem|vazio|none|nothing|no|tudo|n/?a|ja|concluid\w+|complet\w+|feito|pronto)\b");
    if units(&bare_left) < 3 || nothing.hit(&bare_left) {
        return None;
    }
    let part = said(&rx!(r"^falta(?:m|ndo)?\b").swap(&bare_left, ""));
    let ask = said(request);
    let all = bare(past);
    let failed = rx!(r" -> (?:falhou|não fiz|não repeti)");
    let steps = all.split('\n').filter(|l| !l.starts_with("quis ") && !failed.hit(l));
    let mut did: Vec<String> = steps.flat_map(said).collect();
    did.extend(said(proof));
    if !part.iter().any(|w| any_like(&ask, w)) || part.iter().all(|w| any_like(&did, w)) {
        return None;
    }
    Some(format!("falta {}", rx!(r"(?i)^falta(?:m|ndo)?\s+").swap(left, "")))
}

/// It only opened things, and the request asks for more than opening: that it is open proves nothing.
pub fn only_opened(done: &[Step], request: &str) -> bool {
    let opens = |s: &Step| matches!(s.verb.as_str(), "abrir" | "janela");
    let open = Step { verb: "abrir".to_owned(), ..Step::default() };
    !done.is_empty() && !asks(request) && done.iter().all(opens) && !could(&open, request)
}
