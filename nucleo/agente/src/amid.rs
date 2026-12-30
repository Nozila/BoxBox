//! What is said while something is being done: whether it belongs to that work, changes it, stops it or has to wait for its turn. `Amid`
//! of src/Amid.cs, and what `Reach` understands as an end.
use crate::deed::{amends, corrects, first, itself, mend, WRONG};
use crate::reflex::Home;
use crate::rx::rx;
use boxbox_guarda::text::plain;

/// What the agent is at.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum State {
    None,
    Works,
    /// Waiting for words.
    Asks,
    /// Waiting for a yes or a no.
    Sure,
}

fn enough(p: &str) -> bool {
    rx!("^(?:(?:box,? ?box)[ ,]+)?(?:para|pare|parar|chega|cancela|cancele|stop|para (?:tudo|ai|com isso)|pode parar|cancela (?:tudo|isso))$").hit(p.trim().trim_end_matches(['.', '!']))
}

/// "para de desenhar", "cancela o pedido", "fecha o overlay de estudando": it is about the work of the program itself, never about what is
/// on the screen.
pub fn ends(what: &str) -> bool {
    let p = plain(what);
    let p = rx!("^(?:(?:box,? ?box|mano|cara|por favor|nao|ei|agora)[ ,]+)+").swap(p.trim().trim_end_matches(['.', '!', ' ']), "");
    if enough(&p) {
        return true;
    }
    let p = rx!(r"(?:[ ,]+(?:agora|ja|logo|ai|por favor|mano|cara|porra|imediatamente))+$").swap(&p, "");
    enough(&p)
        || rx!(r"^(?:para|pare|parar|chega|stop|cancela|cancele|cancelar|interrompe|interrompa|encerra|encerre|aborta|desiste|esquece)(?: (?:de|com|d?[oae]s?|ess[ea]|est[ea]|isso|seu|sua|meu|minha))* ?(?:(?:desenh|estud|pens|pesquis|mex|trabalh|clic|faz|escrev|digit|procur|olh|execut)(?:ar|er|ir)(?: (?:isso|tudo|nisso|na tela|ai|nada))?|desenho|estudo|pesquisa|busca|tarefa|pedido|agente|trabalho|execucao|drawing|working|thinking|task|request)$").hit(&p)
        || rx!(r"^(?:fecha|feche|fechar|tira|tire|esconde|esconda|some com|encerra|para|cancela|close|hide) (?:o |a |ess[ea] |est[ea] |seu |sua |the )?(?:overlay|barra|barrinha|janelinha|balao|aviso)(?: (?:d[oae]|de|que|com|escrito|dizendo|ta|esta|the|of) ?(?:.*\b)?(?:agente|box ?box|agent|\w+[aei]ndo)\b.*)?$").hit(p.trim())
}

/// Said about the work that is going on, and so kept in its conversation, whichever one is open.
pub fn holds(what: &str, state: State, home: &Home) -> bool {
    state != State::None
        && (state == State::Asks
            || ends(what)
            || corrects(what)
            || amends(what, home)
            || itself(what)
            || state == State::Sure && rx!(r"^(?:sim|pode|pode sim|sim pode|faz|faca|pode fazer|ok|isso|nao|nao pode|nao faz|nao faca|cancela|yes|no|go ahead)[.! ]*$").hit(plain(what).trim()))
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Said {
    Stop,
    Mend,
    Next,
}

/// Written while it works: it gives that up, changes it or is another thing, that waits.
pub fn read(what: &str, home: &Home) -> Said {
    if ends(what) {
        Said::Stop
    } else if corrects(what) || amends(what, home) {
        Said::Mend
    } else {
        Said::Next
    }
}

/// Puts what was said in the line of what comes next. True when what is being done has to stop because of it. A change goes over the ones
/// that were already made, and what was waiting its turn goes on waiting.
pub fn take(doing: &str, said: &str, line: &mut Vec<String>, home: &Home) -> bool {
    let key = |s: &str| plain(s).trim().to_owned();
    let whole = said.contains(WRONG);
    if !whole && !corrects(said) && !amends(said, home) {
        line.retain(|x| key(x) != key(said));
        line.push(said.to_owned());
        return false;
    }
    let of = key(first(if whole { said } else { doing }));
    let at = line.iter().position(|x| key(first(x)) == of);
    let new = if whole { said.to_owned() } else { mend(at.map_or(doing, |i| &line[i]), "", said) };
    if let Some(i) = at {
        line.remove(i);
    }
    line.insert(0, new);
    true
}
