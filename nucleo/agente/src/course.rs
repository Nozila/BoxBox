//! A request that was given up in the same breath: the part of `Course.Settle` of src/Course.cs that answers with nothing.
//! What was only corrected in the middle, "abre o Word, não, o Excel", stays in the C# for now.
use crate::rx::{rx, Captures};
use boxbox_guarda::text::plain;

fn named<'t>(m: &Captures<'t>, name: &str) -> Option<&'t str> {
    m.name(name).map(|g| g.as_str())
}

/// Requests that carry the words of somebody: "não, aliás" may be part of the message, so nothing in them is touched.
fn quotes(t: &str) -> bool {
    rx!(r"\b(?:mand\w*|envi\w*|escrev\w*|dig[ai]\w*|diz\w*|fal[ae]\w*|respond\w*|anot\w*|avis\w*|pergunt\w*|cont[ae]|dit[ae]\w*|public\w*|post[ae]\w*|traduz\w*|send|write|say|tell|type|reply|text|note)\b").hit(&plain(t))
}

/// "abre o Word, esquece": the person does not want it any more. `plans` tells whether the program knows how to do that
/// request without any AI, which is `Reflex.Plan`.
pub fn dropped(text: &str, plans: &dyn Fn(&str) -> bool) -> bool {
    let s = text.trim();
    let t = s.trim_end_matches(['.', '!', ' ']);
    if t.is_empty() || s.ends_with('?') {
        return s.is_empty();
    }
    let off = rx!(r"(?i)^(?<head>.*?)(?:(?<hard>\s*[,.;…]+\s*)|\s+)(?:ah,? |n[aã]o,? |mas )*(?:(?<any>esquece(?: isso| tudo)?|deixa (?:pra|para) l[aá]|never ?mind|forget (?:it|that))|cancela(?: isso| tudo)?|deixa quieto|n[aã]o precisa(?: mais)?|n[aã]o)$");
    if let Some(m) = off.caps(t).filter(|m| named(m, "head").is_some_and(|h| !h.trim().is_empty())) {
        if named(&m, "hard").is_some() || named(&m, "any").is_some() && !quotes(t) {
            return true;
        }
    }
    bare(t, plans)
}

/// "abre o Word não": said without the pause, it only counts for what is simple to open or change, and not when the "não" is
/// part of what was asked.
fn bare(t: &str, plans: &dyn Fn(&str) -> bool) -> bool {
    let whole = rx!(r"(?i)^(?<head>(?:abr[ae]|abrir|open|fech[ae]|fechar|desligu?[ae]|aument[ae]|abaix[ae]|paus[ae])\s.+?)\s+n[aã]o$");
    let Some(m) = whole.caps(t) else { return false };
    let head = named(&m, "head").unwrap_or("");
    let hung = rx!(r"(?i)(?:^|\s)(?:ou|e|que|se|mas|or|do|da|de|o|a|sim)$").hit(head);
    // One plain thing, also when this computer does not have it.
    !quotes(t) && !hung && (rx!(r"^\S+ (?:[oa]s? |the )?\S+$").hit(&plain(head)) || plans(head))
}

#[cfg(test)]
mod tests {
    use super::*;

    /// The other cases are in `nucleo/casos/pedidos.txt`; these depend on what the program knows how to do.
    #[test]
    fn a_longer_request_only_when_it_is_known() {
        let ask = "aumenta o volume do jogo não";
        assert!(dropped(ask, &|head| head == "aumenta o volume do jogo"));
        assert!(!dropped(ask, &|_| false));
        assert!(!dropped("manda pra Ana que não", &|_| true) && !dropped("abre o Word ou não", &|_| true));
    }
}
