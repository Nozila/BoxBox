//! What was seen on the way and what was changed in a window: the parts of src/Wits.cs that compare two looks, or remember the
//! screens before this one. A place is the kind and the name of something that was seen there.
use crate::checks::{meant, whole};
use crate::rx::rx;
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::{plain, units, words};

/// "menu" and "Exibir".
pub type Place = (String, String);

fn button<'a>(seen: &'a Sight, name: &str) -> Option<&'a Spot> {
    seen.spots.iter().find(|s| s.kind == "botão" && !s.off && whole(&s.name) == name)
}

/// An option was chosen and the button that keeps it is still there: that button. None when the person asked not to, or when it
/// was already pressed.
pub fn unsaved(request: &str, last: &str, seen: &Sight, past: &dyn Fn(&str) -> bool) -> Option<String> {
    let refuses = rx!(r"\b(?:nao|sem|without|don't) (?:\w+ )?(?:salv|grav|aplic|confirm|sav|apply)");
    let chosen = |s: &Spot| s.kind == "opção" && s.name == last && s.mark.as_ref().is_some_and(|m| !m.starts_with("des"));
    if last.is_empty() || refuses.hit(&plain(request)) || !seen.spots.iter().any(chosen) {
        return None;
    }
    let all = ["salvar", "save", "aplicar", "apply", "concluir", "done", "ok", "ativar", "activate", "confirmar", "confirm", "definir", "atualizar", "update"];
    all.iter().filter_map(|n| button(seen, n)).find(|b| !past(&b.name)).map(|b| b.name.clone()).or_else(|| {
        let own = rx!(r"^(?:usar|aplicar|definir|confirmar|escolher|ativar|trocar para|mudar para|use|apply|set|choose|confirm) (?:est[ea]s?|ess[ea]s?|this|these)(?: [\p{L}]+){0,2}$");
        let one = seen.spots.iter().find(|s| s.kind == "botão" && !s.off && own.hit(&whole(&s.name)))?;
        (!past(&one.name)).then(|| one.name.clone())
    })
}

/// Something was changed in a window that keeps nothing until it is told to: with a way out ("Cancelar") and a way to keep it.
/// That second button, or None.
pub fn unkept<'a>(before: Option<&Sight>, seen: Option<&'a Sight>) -> Option<&'a Spot> {
    let (before, seen) = (before?, seen?);
    if before.app != seen.app || before.title != seen.title {
        return None;
    }
    let one = |all: &[&str]| all.iter().find_map(|n| button(seen, n));
    one(&["cancelar", "cancel"])?;
    one(&["ok", "salvar", "save", "aplicar", "apply", "concluir", "done"])
}

/// Something in the window has another value, or is on instead of off. Going from one tab or one line to another is not a
/// change.
pub fn altered(first: &Sight, now: &Sight) -> bool {
    let mark = |s: &Spot| s.mark.clone().unwrap_or_default();
    let other = |x: &Spot, y: &Spot| y.kind == x.kind && y.name == x.name && (y.value != x.value || mark(y) != mark(x));
    let own = |x: &&Spot| !matches!(x.kind.as_str(), "aba" | "item" | "texto");
    now.spots.iter().filter(own).any(|x| first.spots.iter().any(|y| other(x, y)))
}

/// A copy of what matters to compare later.
pub fn kept(s: &Sight) -> Sight {
    let spot = |x: &Spot| Spot {
        kind: x.kind.clone(),
        name: x.name.clone(),
        value: x.value.clone(),
        mark: x.mark.clone(),
        secret: x.secret,
        ..Spot::default()
    };
    Sight { app: s.app.clone(), title: s.title.clone(), spots: s.spots.iter().map(spot).collect(), ..Sight::default() }
}

/// What was seen in this program on the way here and was never opened: the map that a small AI does not keep in its head.
pub fn elsewhere(places: &[Place], seen: &Sight, past: &dyn Fn(&str) -> bool) -> String {
    let left = places.iter().filter(|p| !past(&p.1) && !seen.spots.iter().any(|s| s.name == p.1));
    let l: Vec<String> = left.take(16).map(|p| format!("{} {}", p.0, p.1)).collect();
    if l.is_empty() {
        return String::new();
    }
    format!("\n\nOutros caminhos deste programa que ficaram na tela de trás. Eles não sumiram e não é para trazer de volta; só se o pedido depender de um deles, clicar com o nome em alvo e numero 0, que eu volto sozinho: {}.", l.join(", "))
}

/// It is getting nowhere, and a button that says a word of the request was seen and never clicked: that one, before thinking
/// any longer. None when there is none, or more than one as good.
pub fn untried(places: &[Place], seen: &Sight, request: &str, past: &dyn Fn(&str) -> bool) -> Option<String> {
    let of = words(&format!("{} {}", seen.app, seen.title));
    let mut ask = words(request);
    ask.retain(|w| units(w) > 3 && !of.iter().any(|x| x.starts_with(w.as_str())));
    let left = ask.join(" ");
    let mut good = places.iter().filter(|p| meant(&p.1, &left) && !past(&p.1));
    let one = good.next()?;
    good.next().is_none().then(|| one.1.clone())
}
