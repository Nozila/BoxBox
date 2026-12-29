//! What is different between two looks, in words: `Gaze.News` of src/Gaze.cs, and what came with the mouse over a thing.
use crate::checks::whole;
use boxbox_guarda::guard::Sight;
use boxbox_guarda::text::{short, units};
use std::collections::HashSet;

pub const NOTHING: &str = "nada mudou na tela";

const SIDES: [(&str, &str); 21] = [
    ("ativar", "desativar"),
    ("ligar", "desligar"),
    ("habilitar", "desabilitar"),
    ("fixar", "desafixar"),
    ("bloquear", "desbloquear"),
    ("mostrar", "ocultar"),
    ("exibir", "ocultar"),
    ("reproduzir", "pausar"),
    ("tocar", "pausar"),
    ("curtir", "descurtir"),
    ("seguir", "deixar de seguir"),
    ("silenciar", "reativar"),
    ("enable", "disable"),
    ("turn on", "turn off"),
    ("mute", "unmute"),
    ("show", "hide"),
    ("play", "pause"),
    ("pin", "unpin"),
    ("lock", "unlock"),
    ("follow", "unfollow"),
    ("like", "unlike"),
];

/// A button that changed into its own opposite did what it said: "Turn on shuffle" became "Turn off shuffle".
pub fn flipped(was: &str, now: &str) -> bool {
    let (a, b) = (whole(was), whole(now));
    let rest = |s: &str, verb: &str| s.strip_prefix(verb).filter(|r| r.is_empty() || r.starts_with(' ')).map(|r| r.trim().to_owned());
    let turned = |x: &str, y: &str| rest(&a, x).is_some_and(|r| rest(&b, y) == Some(r));
    SIDES.iter().any(|(x, y)| turned(x, y) || turned(y, x))
}

/// Everything with a name, and what each field has. Passwords are left out.
fn named(s: &Sight) -> Vec<String> {
    let (mut l, mut had) = (Vec::new(), HashSet::new());
    for p in &s.spots {
        let value = if p.secret || p.value.is_empty() || p.value == p.name { String::new() } else { format!(" = {}", p.value) };
        let n = format!("{}{value}", p.name).trim().to_owned();
        if units(&n) > 1 && had.insert(n.clone()) {
            l.push(n);
        }
    }
    l
}

fn some(l: &[&String]) -> String {
    let all: Vec<String> = l.iter().take(8).map(|t| short(t, 40)).collect();
    let more = if l.len() > 8 { format!(" e mais {}", l.len() - 8) } else { String::new() };
    format!("“{}”{more}", all.join("”, “"))
}

/// What appeared, what went away and which window is in front now. "" when one of them cannot be looked at.
pub fn news(before: Option<&Sight>, now: &Sight) -> String {
    let Some(a) = before.filter(|a| a.shut.is_none() && now.shut.is_none()) else { return String::new() };
    let mut l = Vec::new();
    if a.title != now.title {
        l.push(format!("a janela da frente era “{}” e agora é “{}”", short(&a.title, 60), short(&now.title, 60)));
    }
    let (x, y) = (named(a), named(now));
    let came: Vec<&String> = y.iter().filter(|n| !x.contains(n)).collect();
    let gone: Vec<&String> = x.iter().filter(|n| !y.contains(n)).collect();
    for g in &gone {
        for c in came.iter().filter(|c| flipped(g, c)) {
            l.insert(0, format!("“{}” foi feito: agora o botão oferece o contrário, “{}”", short(g, 40), short(c, 40)));
        }
    }
    if !came.is_empty() {
        l.push(format!("apareceu: {}", some(&came)));
    }
    if !gone.is_empty() && a.title == now.title {
        l.push(if a.window == now.window {
            format!("sumiu: {}", some(&gone))
        } else {
            "outra janela ficou na frente, e a de antes está atrás dela".to_owned()
        });
    }
    if l.is_empty() {
        NOTHING.to_owned()
    } else {
        l.join("; ")
    }
}

/// What is written now and was not before, at most twelve things. "" when there is none.
pub fn came(was: &Sight, now: &Sight) -> String {
    let mut had: HashSet<&str> = was.texts.iter().map(String::as_str).chain(was.spots.iter().map(|x| x.name.as_str())).collect();
    let mut l = Vec::new();
    for x in &now.spots {
        if !x.name.is_empty() && had.insert(&x.name) {
            let value = if x.value.is_empty() || x.secret { String::new() } else { format!(" = {}", short(&x.value, 40)) };
            l.push(format!("{}{value}", short(&x.name, 60)));
        }
    }
    l.extend(now.texts.iter().filter(|t| had.insert(t)).map(|t| short(t, 60)));
    l.truncate(12);
    l.join(", ")
}

/// What a page says, in lines.
pub fn page(s: &Sight) -> String {
    let texts = s.spots.iter().filter(|x| x.kind == "texto" || x.kind == "escrito");
    let texts = texts.map(|x| if x.value.is_empty() { x.name.clone() } else { format!("{} {}", x.name, x.value) });
    s.texts.iter().cloned().chain(texts).collect::<Vec<_>>().join("\n")
}

/// The title and every text of the window, also what does not fit in the list.
pub fn all(s: &Sight) -> String {
    format!("Janela: {} - {}\n{}", s.app, s.title, s.texts.join("\n"))
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_guarda::guard::Spot;

    fn window(title: &str, names: &[&str]) -> Sight {
        let spots = names.iter().map(|n| Spot { kind: "botão".to_owned(), name: (*n).to_owned(), ..Spot::default() });
        Sight { title: title.to_owned(), spots: spots.collect(), ..Sight::default() }
    }

    #[test]
    fn says_what_changed() {
        let a = window("Som", &["Silenciar Bia", "Sair"]);
        assert_eq!(news(None, &a), "");
        assert_eq!(news(Some(&a), &a), NOTHING);
        let b = window("Som", &["Reativar Bia", "Sair"]);
        let says = "“Silenciar Bia” foi feito: agora o botão oferece o contrário, “Reativar Bia”; apareceu: “Reativar Bia”; sumiu: “Silenciar Bia”";
        assert_eq!(news(Some(&a), &b), says);
        assert!(news(Some(&a), &window("Fim", &[])).starts_with("a janela da frente era “Som” e agora é “Fim”"));
        let shut = Sight { shut: Some("banco".to_owned()), ..b.clone() };
        assert_eq!(news(Some(&a), &shut), "");
        assert_eq!(came(&a, &b), "Reativar Bia");
    }
}
