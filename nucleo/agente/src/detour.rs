//! Two tries at the same thing that came to nothing, however different they were (by its number, by a point beside it, with two
//! clicks), say that the way is another one, and not that the aim was bad. Detour of src/Detour.cs.
use crate::checks::{doors, more};
use crate::method::{about, searches, shares};
use crate::rx::{group, rx};
use crate::sight::get;
use crate::steps::Line;
use boxbox_guarda::bar::is_bar;
use boxbox_guarda::guard::Sight;
use boxbox_guarda::text::{plain, short, units};

struct Try {
    name: String,
    place: (String, String),
    at: Option<(i32, i32)>,
}

impl Try {
    fn of(s: &Line, w: &Sight) -> Try {
        let place = (w.app.clone(), w.title.clone());
        if s.verb == "ponto" {
            let m = rx!(r"(\d+)[ ,]+(\d+)$").caps(&s.target);
            let at = m.and_then(|m| Some((group(&m, 1).parse().ok()?, group(&m, 2).parse().ok()?)));
            let name = plain(s.text.as_deref().unwrap_or("")).trim_matches([' ', '?', '.']).to_owned();
            return Try { name, place, at };
        }
        let named = || s.id.and_then(|id| usize::try_from(id).ok()).and_then(|id| get(w, id)).map_or(String::new(), |x| x.name.clone());
        let name = if s.target.is_empty() { named() } else { s.target.clone() };
        Try { name: plain(&name).trim().to_owned(), place, at: None }
    }

    fn same(&self, other: &Try) -> bool {
        let beside = self.at.zip(other.at).is_some_and(|(a, b)| a.0.abs_diff(b.0) <= 30 && a.1.abs_diff(b.1) <= 30);
        self.place == other.place && (units(&self.name) > 1 && self.name == other.name || beside)
    }
}

/// The right button on the same thing is another way.
fn aims(s: &Line) -> bool {
    matches!(s.verb.as_str(), "clicar" | "duplo" | "ponto")
}

#[derive(Default)]
pub struct Detour(Vec<Try>);

impl Detour {
    /// What the last step caused. Something that worked changes the screen, and what did not work before may work now.
    pub fn saw(&mut self, s: &Line, w: &Sight, nothing: bool) {
        if w.shut.is_some() {
            return;
        }
        if !nothing {
            self.0.clear();
        } else if aims(s) {
            self.0.push(Try::of(s, w));
        }
    }

    /// Why this step is not worth doing again, with what else there is on this very screen. None: it may go.
    pub fn block(&self, s: &Line, w: &Sight, request: &str, past: &dyn Fn(&str) -> bool) -> Option<String> {
        if !aims(s) || w.shut.is_some() {
            return None;
        }
        let t = Try::of(s, w);
        if self.0.iter().filter(|x| x.same(&t)).count() < 2 {
            return None;
        }
        let other = others(w, request, past, &t.name);
        let other = if other.is_empty() { other } else { format!(". Nesta tela há: {other}") };
        Some(format!("duas tentativas aí já não deram em nada, então o caminho é outro, e não outro ponto{other}"))
    }
}

/// The ways that this screen really has: the search of the program, what keeps the rest of the options, and what was not opened yet.
pub fn others(w: &Sight, request: &str, past: &dyn Fn(&str) -> bool, not: &str) -> String {
    let is = |n: &str| plain(n).trim() == not;
    let find = w.spots.iter().find(|x| x.kind == "campo" && !x.off && !is_bar(x, w) && searches(&x.name));
    let rest = more(w, request);
    let mut l: Vec<String> = find.map(|x| format!("a busca “{}”", short(&x.name, 40))).into_iter().collect();
    l.extend(rest.filter(|x| !past(&x.name) && !is(&x.name)).map(|x| format!("“{}”", short(&x.name, 40))));
    let ask = about(request);
    let mut doors = doors(w, past);
    doors.retain(|n| !is(n) && rest.is_none_or(|r| r.name != *n));
    doors.sort_by_key(|n| std::cmp::Reverse(shares(n, &ask)));
    let left = 5usize.saturating_sub(l.len());
    l.extend(doors.iter().take(left).map(|d| format!("“{}”", short(d, 40))));
    l.join(", ")
}

/// Said when it is not getting anywhere for the second time: the names of what is here, instead of advice that fits any screen.
/// None: the advice.
pub fn hint(stuck: usize, w: &Sight, request: &str, past: &dyn Fn(&str) -> bool) -> Option<String> {
    if stuck != 2 || w.shut.is_some() {
        return None;
    }
    let l = others(w, request, past, "");
    (!l.is_empty()).then(|| format!("Continua parado. Ainda não aberto nesta tela: {l}. Também valem o botão direito, a dica do mouse e rolar."))
}
