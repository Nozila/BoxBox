//! What cannot be done twice by mistake: sending, publishing, buying, deleting. The AI reads what it did and sometimes does it once more,
//! because the screen took long to show the result; here it is told that it was already done, and only the person can want it twice.
//! The class Twice of src/Twice.cs.
use crate::rx::rx;
use crate::steps::Line;
use boxbox_guarda::guard::Spot;
use boxbox_guarda::text::{plain, short, words};
use std::collections::HashSet;

/// The words that the person put after a request to put it right.
const WRONG: &str = ". Correção da pessoa: ";
const DONE: &str = "não fiz de novo: isso já foi feito neste pedido e teve efeito. Veja na tela o resultado; se o pedido está cumprido, termine com pronto, e se não está, faça só o que falta";

/// The person asked for several, or for it to be done again: then the same button twice is what they want.
pub fn many(request: &str) -> bool {
    rx!(r"\b(?:tod[oa]s|cada|varios|varias|dois|duas|tres|quatro|cinco|\d+ ?(?:x|vez|vezes|times|copias|copies|mensagens|messages|itens|items|unidades)|de novo|outra vez|novamente|repet\w+|again|repeat|twice|each|every|all|both|two|three|several)\b").hit(&plain(request))
}

/// A button with an effect outside the screen, that comes true each time it is pressed. Alone or with what it acts on; "Pedidos enviados"
/// is a place, not an act.
pub fn lasting(name: &str) -> bool {
    words(name).len() <= 6
        && rx!(r"^(?:enviar|envie|mandar|publicar|postar|comentar|responder|encaminhar|compartilhar|comprar|pagar|doar|transferir|finalizar|concluir (?:compra|pedido)|fazer pedido|confirmar|inscrever|cadastrar|criar|agendar|reservar|assinar|excluir|apagar|deletar|remover|adicionar ao carrinho|send|post|publish|tweet|comment|reply|forward|share|buy|pay|donate|transfer|check ?out|place (?:your )?order|confirm|submit|sign up|register|create|schedule|book|subscribe|delete|remove|add to (?:cart|basket))\b")
            .hit(plain(name).trim())
}

fn wrote(done: &[Line]) -> Option<String> {
    done.iter().rfind(|x| x.verb == "escrever").map(|x| x.text.as_deref().unwrap_or("").trim().to_owned())
}

/// What the step would make come true, or None when doing it twice harms nobody. An enter only counts right after something was written,
/// and never in a box of search or of address.
fn act(s: &Line, at: Option<&Spot>, done: &[Line], field: &str) -> Option<String> {
    if let (true, Some(at)) = (matches!(s.verb.as_str(), "clicar" | "duplo"), at) {
        return (at.kind != "campo" && at.kind != "aba" && lasting(&at.name)).then(|| at.name.clone());
    }
    let sends = s.verb == "tecla"
        && rx!(r"(?i)^(?:ctrl ?\+ ?)?(?:enter|return)$").hit(&s.target)
        && done.last().is_some_and(|x| x.verb == "escrever")
        && rx!(r"\p{L}{2}").hit(&wrote(done)?)
        && !rx!(r"\b(?:busc\w*|pesquis\w*|procur\w*|search|find|endereco|address|url|filtr\w*|filter)\b").hit(&plain(field));
    sends.then(|| "enter".to_owned())
}

/// From that time until now, did it go to something it had not used before? Another person, another page, another thing chosen: then the
/// same button is another act.
fn moved(done: &[Line], from: usize) -> bool {
    let mut was = HashSet::new();
    done.iter().enumerate().any(|(i, x)| {
        let key = match x.verb.as_str() {
            "abrir" | "janela" | "clicar" | "duplo" | "direito" | "somar" | "ponto" | "arrastar" => ('v', plain(&x.target), x.id),
            "escrever" => ('t', x.text.as_deref().unwrap_or("").trim().to_owned(), None),
            _ => return false,
        };
        if i < from {
            was.insert(key);
            return false;
        }
        i > from && !was.contains(&key)
    })
}

/// What the step led to, in the words kept beside it. Nothing written means nobody saw: for something like this, that counts as done.
fn took(told: &str) -> bool {
    told.find(" => ").is_none_or(|i| !rx!("nada mudou|não teve efeito|nada apareceu|falhou|não adiantou").hit(&told[i..]))
}

/// Did the try before this one, or the one that was cut, already do it?
fn earlier(trail: &str, name: &str) -> bool {
    let name = plain(name).trim().to_owned();
    trail.lines().any(|l| {
        let (caused, ended) = (l.find(" => "), l.find(" -> "));
        let at = caused.into_iter().chain(ended).min();
        let (did, end) = at.map_or((l, ""), |i| (&l[..i], &l[i + 4..]));
        let did_ = plain(did);
        // The name is the last thing said there, and whole.
        let last = did_.rfind(&name).is_some_and(|i| {
            let word = |c: char| c.is_alphanumeric() || c == '_';
            !did_[i + name.len()..].chars().any(word) && !did_[..i].chars().next_back().is_some_and(word)
        });
        last && rx!(r"(?i)^\s*(?:clicar|duplo|Cliquei em|Dei dois cliques em|I clicked|Clicked)\b").hit(did)
            && (rx!("^(?:deu certo|o programa fechou aqui)").hit(end) || caused.is_some() && at == caused && took(l))
    })
}

/// The number of a code or of a password, that stays with the person.
pub fn covered(text: &str) -> String {
    let (mut all, mut from) = (String::new(), 0);
    for m in rx!(r"(?i)((?:c[oó]digo (?:d[aeo] )?(?:fam[ií]lia|steam|acesso)|\b(?:family|steam|access) code\b|\bpin\b|\bsenha\b|\bpass(?:word|code)\b)[^\d\n]{0,12})\d{4,8}\b").all(text) {
        if let (Some(says), Some(whole)) = (m.get(1), m.get(0)) {
            all.push_str(&text[from..says.end()]);
            all.push_str("••••");
            from = whole.end();
        }
    }
    all + &text[from..]
}

#[derive(Debug, PartialEq, Eq)]
pub enum Stop {
    /// For the AI, the first time.
    Told(String),
    /// Only the person can want it twice.
    Ask(String),
}

struct Mark {
    name: String,
    text: Option<String>,
    at: (i32, i32),
    /// Where it is among the steps, and among what is told of them.
    done: usize,
    told: usize,
    warned: bool,
}

pub struct Twice {
    marks: Vec<Mark>,
    agreed: HashSet<String>,
    many: bool,
}

impl Twice {
    pub fn new(request: &str) -> Twice {
        Twice { marks: Vec::new(), agreed: HashSet::new(), many: many(request.split(WRONG).next().unwrap_or(request)) }
    }

    /// None: go on. `before`: what the last try at this same request did, "" when this is the first.
    pub fn stops(&mut self, s: &Line, at: Option<&Spot>, (done, told): (&[Line], &[String]), field: &str, before: &str) -> Option<Stop> {
        let name = act(s, at, done, field).filter(|_| !self.many)?;
        let (key, text) = (plain(&name), wrote(done));
        if self.agreed.contains(&key) {
            return None;
        }
        let what = if name == "enter" { "Eu já enviei este texto".to_owned() } else { format!("Eu já cliquei em “{}”", short(&name, 50)) };
        let near = |m: &Mark| at.is_none_or(|a| (m.at.0 - a.place.x).abs() < 9 && (m.at.1 - a.place.y).abs() < 9);
        let same = |m: &&mut Mark| m.name == key && m.text == text && near(m) && !moved(done, m.done) && told.get(m.told).is_none_or(|t| took(t));
        if let Some(m) = self.marks.iter_mut().rfind(same) {
            if !std::mem::replace(&mut m.warned, true) {
                return Some(Stop::Told(DONE.to_owned()));
            }
            return Some(Stop::Ask(format!("{what} neste pedido, e funcionou. Faço de novo?")));
        }
        if name == "enter" || self.marks.iter().any(|m| m.name == key) || !earlier(before, &name) {
            return None;
        }
        self.agreed.insert(key);
        Some(Stop::Ask(format!("{what} na tentativa anterior deste pedido. Faço de novo?")))
    }

    /// The step was carried out and is the last of both lists.
    pub fn did(&mut self, s: &Line, at: Option<&Spot>, (done, told): (&[Line], &[String]), field: &str) {
        let old = &done[..done.len().saturating_sub(1)];
        if let Some(name) = act(s, at, old, field) {
            let at = at.map_or((0, 0), |a| (a.place.x, a.place.y));
            self.marks.push(Mark { name: plain(&name), text: wrote(old), at, done: old.len(), told: told.len().saturating_sub(1), warned: false });
        }
    }
}
