//! "só o plano: organiza os meus downloads", "o que você faria para...": the person wants to know the steps, and nothing is to
//! be done. The part of src/Preview.cs that needs neither an AI nor the list of what the program knows by itself.
use crate::rx::{rx, Rx};
use crate::steps::{opened, Line};
use boxbox_guarda::text::{plain, short, units, words};
use std::sync::LazyLock;

static FORMS: LazyLock<[Rx; 6]> = LazyLock::new(|| {
    let ask = "(?:(?:me|pra mim|para mim|show|tell|give) )*(?:(?:da|de|diz|diga|mostra|mostre|fala|fale|conta|conte|explica|explique|faz|faca|monta|monte|passa|lista|liste|quero|quero ver|quero saber) )?(?:(?:me|pra mim|para mim) )?";
    let just = "(?:so|somente|apenas|just|only)";
    let steps = "(?:(?:o |um )?plano(?! de fundo)|(?:os |quais )?passos|(?:o )?passo a passo|(?:o que|oq) (?:voce|vc|tu) (?:faria|vai fazer|iria fazer)|the (?:plan|steps)|what you would do)";
    let to = "(?: (?:de como|para|pra|de|do|for|to|of))?";
    [
        format!("(?s)^{ask}{just} {ask}{steps}{to}[ :,-]+(?<do>.+)$"),
        format!("(?s)^{ask}(?:o que|oq|como|quais passos|que passos) (?:e que )?(?:voce|vc|tu) (?:faria|seguiria|daria|iria fazer) (?:para|pra)[ :,]+(?<do>.+)$"),
        "(?s)^(?:tell me )?(?:what would you do to|how would you)[ :]+(?<do>.+)$".to_owned(),
        format!(r"(?s)^(?<do>.+?)[ ,.;:(]+(?:mas |but )?{ask}{just} {ask}{steps}\)?$"),
        format!("(?s)^{ask}(?:planeja|planeje|{steps}){to}[ :,-]+(?<do>.+?)[ ,.;]+(?:mas )?sem (?:fazer|executar)(?: nada)?$"),
        r"(?s)^(?!(?:escrev|digit|anot|mand|envi|respond|write|type|send)\w* )(?<do>.+?)(?:(?:[ ,.;]+(?:mas|but)|[,.;]) ?(?:nao (?:faz|faca|fazer|executa|execute) nada|don.?t do anything)|[ ,.;]+without doing anything)(?: ainda| agora| por enquanto| yet| now)?$".to_owned(),
    ]
    .map(|p| Rx::new(&p))
});

/// The stretch of the text that begins after `skip` UTF-16 units and has `size` of them.
fn stretch(s: &str, skip: usize, size: usize) -> String {
    let mut at = 0;
    let mut inside = |c: &char| {
        let here = at;
        at += c.len_utf16();
        here >= skip && here < skip + size
    };
    s.chars().filter(|c| inside(c)).collect()
}

/// Does the sentence ask only for the plan? What the plan is for, as it was written, or None.
pub fn only(text: &str) -> Option<String> {
    let t = text.trim().trim_end_matches(['.', '!', '?', ' ']);
    let t = rx!(r"(?i)^(?:(?:oi|ei|ok|por favor|please|box,? ?box|agora|então|entao|pode)[ ,:]+)+").swap(t, "");
    let p = plain(&t);
    for f in FORMS.iter() {
        let Some(g) = f.caps(&p).and_then(|m| m.name("do")) else { continue };
        let what = if units(&p) == units(&t) {
            stretch(&t, units(&p[..g.start()]), units(g.as_str()))
        } else {
            g.as_str().to_owned()
        };
        let what = what.trim_matches([' ', ',', '.', ':', ';', '(', '"', '“', '”']);
        if words(what).is_empty() {
            continue;
        }
        // "abre o site e mostra só os passos": the steps are what is written there.
        let rest = &p[g.end()..];
        let told = rx!(r"^ (?:mas|but) |(?:faria|fazer|would do|anything|nada)[^a-z]*(?:ainda|agora|yet|now)?$").hit(rest);
        if rest.starts_with(' ') && !told && rx!(r"\b(?:e|and)(?: \w+)?$").hit(&plain(what)) {
            continue;
        }
        return Some(rx!(r"(?i)[ ,]+(?:e|and)$").swap(what, ""));
    }
    None
}

/// One line of the answer without its number or mark. None for an empty one.
pub fn clean(raw: &str) -> Option<String> {
    let s = rx!(r"^(?:[-*•]\s*|\d{1,2}\s*[.):-]\s*|#+\s*)+|\*\*|`").swap(raw.trim(), "");
    rx!(r"\p{L}").hit(&s).then(|| short(&s, 160))
}

/// The most steps that a plan has.
pub const MOST: usize = 8;

/// A step that is already known, in words of something still to be done: `Preview.Say`.
pub fn say(s: &Line) -> String {
    let (at, text) = (short(&s.target, 60), short(s.text.as_deref().unwrap_or(""), 60));
    match s.verb.as_str() {
        "abrir" => format!("Abrir {}", opened(&s.target)),
        "janela" => format!("Ir para a janela {at}"),
        "clicar" => format!("Clicar em {at}"),
        "duplo" => format!("Dar dois cliques em {at}"),
        "direito" => format!("Clicar com o botão direito em {at}"),
        "escrever" if at.is_empty() => format!("Escrever “{text}”"),
        "escrever" => format!("Escrever “{text}” em {at}"),
        "tecla" => format!("Apertar {at}"),
        "arrastar" => format!("Arrastar {at} para {}", crate::hands::goal(s).map_or(text, |g| short(&g.target, 60))),
        "rolar" => "Rolar a tela".to_owned(),
        "esperar" => format!("Esperar aparecer {at}"),
        "foto" => "Tirar um print".to_owned(),
        "desenhar" => format!("Desenhar {text}"),
        _ => s.doing(""),
    }
}

/// One step whole, for the person to say yes or no to it: nothing of it is cut. `name` is the one on the screen.
pub fn exact(s: &Line, name: &str) -> String {
    let at = if name.is_empty() { s.target.as_str() } else { name };
    let at = if at.is_empty() { "algo sem nome".to_owned() } else { format!("“{at}”") };
    let text = s.text.as_deref().unwrap_or("");
    match s.verb.as_str() {
        "abrir" => format!("Abrir {}", s.target),
        "janela" => format!("Ir para a janela {at}"),
        "clicar" => format!("Clicar em {at}"),
        "duplo" => format!("Dar dois cliques em {at}"),
        "direito" => format!("Clicar com o botão direito em {at}"),
        "escrever" => format!("Escrever “{text}” em {at}"),
        "tecla" => format!("Apertar {}", s.target),
        "tracar" if text.is_empty() => "Segurar o clique e arrastar".to_owned(),
        "tracar" => format!("Segurar o clique e arrastar: {text}"),
        _ => s.to_string(),
    }
}

/// The whole answer: the steps, and that nothing was done.
pub fn tell(steps: &[String], task: &str) -> String {
    let (mut s, mut n) = ("O que eu faria:".to_owned(), 0);
    for x in steps {
        s.push('\n');
        if !rx!(r"^(?:preciso saber|i need to know)\b").hit(&plain(x)) {
            n += 1;
            s.push_str(&format!("{n}. "));
        }
        s.push_str(x);
    }
    format!("{s}\nNão fiz nada disso. Para eu fazer, peça: “{}”.", short(task, 200))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_form_is_built() {
        assert_eq!(FORMS.iter().filter(|f| !f.hit("")).count(), 6);
    }
}
