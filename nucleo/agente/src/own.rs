//! What is asked about this computer and its games, and has an answer of its own without any AI and without the screen: the knobs, the
//! music that is playing, the stores, how long was played and what is worth changing in the parts.
use crate::knobs::{self, Song};
use crate::rx::rx;
use crate::{counsel, played, prices, stores};
use boxbox_guarda::text::words;

fn flat(s: &str) -> String {
    format!(" {} ", words(s).join(" "))
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Own {
    Knob(String),
    Song(Song),
    Shops(stores::Ask),
    /// Prices, wishes and achievements.
    Steam(prices::Ask),
    Played(String),
    /// Only the first ones, for the person: an AI gets it all.
    Counsel(bool),
}

/// The ones that go before what is written down and marked.
pub fn first(what: &str) -> Option<Own> {
    // The player has no volume of its own that every system lets be changed: it is the one of the computer.
    let less = rx!(r"^ (?:pode )?(?:abaixa|abaixe|baixa|baixe|diminui|diminua) (?:um pouco )?(?:a |o som da |o volume da )musica(?: um pouco)? $").hit(&flat(what));
    let more = rx!(r"^ (?:pode )?(?:aumenta|aumente|sobe|suba) (?:um pouco )?(?:a |o som da |o volume da )musica(?: um pouco)? $").hit(&flat(what));
    if less || more {
        return Some(Own::Knob(if less { "abaixa o volume" } else { "aumenta o volume" }.to_owned()));
    }
    stores::asked(what).map(Own::Shops).or_else(|| prices::asked(what).map(Own::Steam)).or_else(|| knobs::asks(what).then(|| Own::Knob(what.to_owned())))
}

/// The ones whose words belong to other things too: a note, a recipe.
pub fn then(what: &str) -> Option<Own> {
    knobs::song(what).map(Own::Song).or_else(|| counsel::asked(what).then_some(Own::Counsel(true))).or_else(|| played::asked(what).then(|| Own::Played(what.to_owned())))
}

pub fn any(what: &str) -> Option<Own> {
    first(what).or_else(|| then(what))
}

/// What is said while it is done.
pub fn label(own: &Own) -> &'static str {
    match own {
        Own::Shops(_) | Own::Steam(prices::Ask::Won(_)) => "Olhando as lojas…",
        Own::Steam(_) => "Perguntando à Steam…",
        Own::Counsel(_) | Own::Played(_) => "Olhando o computador…",
        Own::Knob(_) | Own::Song(_) => "Um instante…",
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn each_sentence_goes_to_who_answers_it() {
        assert!(matches!(any("abaixa o volume"), Some(Own::Knob(_))) && any("abaixa a música um pouco") == Some(Own::Knob("abaixa o volume".to_owned())) && matches!(any("pausa a música"), Some(Own::Song(_))));
        assert!(matches!(any("o que está baixando"), Some(Own::Shops(_))) && matches!(any("quanto joguei Lua Torta"), Some(Own::Played(_))));
        assert_eq!(any("vale a pena fazer undervolt"), Some(Own::Counsel(true)));
        for other in ["põe café na lista", "abre o YouTube", "todo dia às 22h abaixa o volume", "como está o tempo", ""] {
            assert_eq!(any(other), None, "{other}");
        }
    }
}
