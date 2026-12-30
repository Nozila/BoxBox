//! Looking around without changing anything: the menu of the right button, the hints that show up with the mouse over a thing,
//! each row of a list opened to be compared, and a long page read to its end. Everything here goes through the rules, and what
//! they would ask about is simply not done: nobody is interrupted because of a look.
use crate::agent::{step, way_back, Agent, Halt};
use crate::checks::{compares, has, measure, more, most, only};
use crate::hands::{perform, weigh_at, Did, Lost, Rules};
use crate::landed::inside;
use crate::mind::{told, Mind};
use crate::news::{all, came, page};
use crate::runner::{fact, rows, same, tame};
use crate::sight::{mark, number};
use crate::steps::Line;
use boxbox_guarda::guard::{Sight, Spot, Verdict};
use boxbox_guarda::text::{short, units, words};
use std::collections::HashSet;

fn verb(verb: &str, target: &str) -> Line {
    Line { verb: verb.to_owned(), target: target.to_owned(), ..Line::default() }
}

fn usable(s: &Sight) -> bool {
    s.shut.is_none() && !s.spots.is_empty()
}

/// The thing on the screen that the request calls by its whole name: "o que o Caio está jogando" and the item "Caio".
fn cited<'s>(request: &str, s: &'s Sight) -> Option<&'s Spot> {
    let all = format!(" {} ", words(request).join(" "));
    let mut best: Option<&Spot> = None;
    for x in &s.spots {
        let long = units(&x.name);
        if x.off || !matches!(x.kind.as_str(), "item" | "link" | "escrito") || !(3..=60).contains(&long) {
            continue;
        }
        let name = words(&x.name).join(" ");
        if units(&name) > 2 && all.contains(&format!(" {name} ")) && best.is_none_or(|b| long > units(&b.name)) {
            best = Some(x);
        }
    }
    best
}

impl Agent<'_> {
    pub(crate) fn cited(&self) -> Option<Spot> {
        cited(&self.request, &self.look.sight).cloned()
    }

    /// One step that only looks, on this thing as it is now. false when it was not done.
    fn quiet(&mut self, line: &Line, at: Option<&Spot>) -> Result<bool, Halt> {
        self.check()?;
        self.glance()?;
        let index = match at {
            Some(at) => match same(at, None, &self.look.sight).and_then(|x| number(&self.look.sight, x)) {
                Some(id) => Some(id - 1),
                None => return Ok(false),
            },
            None => None,
        };
        let rules = Rules { never: &self.never, ..Rules::of(&self.request) };
        let free = weigh_at(&self.look, line, index, None, &rules).ok().filter(|w| w.answer.verdict == Verdict::Go);
        let Some(free) = free.filter(|_| self.look.sight.shut.is_none()) else { return Ok(false) };
        match perform(self.screen, self.look.turn, line, &free, &mut |ms| {
            self.pace.rest(ms);
            !self.stop.pressed()
        }) {
            Ok(Did::Done) => Ok(true),
            Ok(_) | Err(Lost::Unable | Lost::Changed) => Ok(false),
            Err(Lost::Broken(_)) => Ok(false),
        }
    }

    fn pause(&mut self, ms: u64) -> Result<(), Halt> {
        self.pace.rest(ms);
        self.check()
    }

    /// What showed up after a look, "" when nothing did or when it is another program now.
    fn shown(&mut self, before: &Sight) -> Result<String, Halt> {
        self.glance()?;
        let now = &self.look.sight;
        Ok(if now.shut.is_some() || now.app != before.app { String::new() } else { came(before, now) })
    }

    /// Opens the menu of the right button over the thing that the request names, and leaves it open: it is where a program
    /// keeps what can be done with that thing. Once for each screen.
    pub(crate) fn unfold(&mut self) -> Result<bool, Halt> {
        let Some(p) = self.cited() else { return Ok(false) };
        let seen = self.look.sight.clone();
        if !self.peeked.insert(format!("menu {}{}", p.name, mark(&seen))) {
            return Ok(false);
        }
        self.person.shows(&format!("Vendo as opções de {}", short(&p.name, 40)));
        if !self.quiet(&verb("direito", &p.name), Some(&p))? {
            return Ok(false);
        }
        self.pause(250)?;
        let has = self.shown(&seen)?;
        let what = if has.is_empty() { "nada apareceu".to_owned() } else { format!("abriu o menu com: {}", short(&has, 300)) };
        self.told.push(format!("direito \"{}\" => {what}", p.name.replace('"', "")));
        Ok(!has.is_empty())
    }

    /// Opens the one thing of the list that the question is about, when the answer is not in the list. Only what may be clicked
    /// without asking, and once for each screen.
    pub(crate) fn enter(&mut self) -> Result<bool, Halt> {
        let seen = self.look.sight.clone();
        let past = |name: &str| self.done.iter().any(|s| s.verb == "clicar" && s.target == name);
        let Some(p) = inside(&self.request, &seen, &past).filter(|_| usable(&seen)) else { return Ok(false) };
        if !self.peeked.insert(format!("dentro {}", mark(&seen))) {
            return Ok(false);
        }
        let line = verb("clicar", &p.name);
        if !self.quiet(&line, Some(p))? {
            return Ok(false);
        }
        self.told.push(format!("clicar \"{}\" -> feito: a resposta não estava na lista", p.name));
        self.done.push(line);
        self.pause(250)?;
        Ok(true)
    }

    /// "Traduz esse site", and the page only has "Atualizar página" and "Mais": when nothing in sight speaks of what was asked,
    /// what is kept behind "Mais" is looked at before anything is guessed. It is left open. Once for each screen.
    pub(crate) fn more(&mut self) -> Result<bool, Halt> {
        let seen = self.look.sight.clone();
        let Some(p) = more(&seen, &self.request) else { return Ok(false) };
        if !self.peeked.insert(format!("mais {}{}", p.name, mark(&seen))) {
            return Ok(false);
        }
        self.person.shows(&format!("Vendo as opções de {}", short(&p.name, 40)));
        if !self.quiet(&verb("clicar", &p.name), Some(p))? {
            return Ok(false);
        }
        self.pause(250)?;
        let has = self.shown(&seen)?;
        let what = if has.is_empty() { "nada apareceu".to_owned() } else { format!("abriu: {}", short(&has, 300)) };
        let id = number(&seen, p).unwrap_or(0);
        self.told.push(format!("clicar {id} \"{}\" => {what}", p.name.replace('"', "")));
        Ok(!has.is_empty())
    }

    /// The one that was named, by itself: first with the mouse over it, then its menu, which is closed again.
    fn about_one(&mut self, mind: &dyn Mind, seen: &Sight, p: &Spot) -> Result<Option<String>, Halt> {
        self.person.shows(&format!("Vendo o que aparece em {}", short(&p.name, 40)));
        for (how, says) in [("passar", "com o mouse em cima de"), ("direito", "com o botão direito em")] {
            if !self.quiet(&verb(how, &p.name), Some(p))? {
                return Ok(None);
            }
            self.pause(if how == "direito" { 250 } else { 0 })?;
            let more = self.shown(seen)?;
            if more.is_empty() {
                continue;
            }
            if how == "direito" {
                self.quiet(&verb("tecla", "esc"), None)?;
            }
            self.told.push(format!("{says} “{}” apareceu: {}", short(&p.name, 40), short(&more, 300)));
            let screen = format!("Janela: {}\n{}: {more}", seen.title, p.name);
            if let Some(there) = told(mind, &self.request, &screen, self.day, self.month_first) {
                return Ok(Some(there));
            }
        }
        Ok(None)
    }

    /// Much of what a program knows only shows up with the mouse over a thing, or with the right button on it. Goes over the
    /// list and reads, without choosing anything. The answer, when it is there; what was seen stays in the memory of the task.
    pub(crate) fn peek(&mut self, mind: &dyn Mind) -> Result<Option<String>, Halt> {
        let seen = self.look.sight.clone();
        if !compares(&self.request) {
            let one = self.cited().filter(|one| self.peeked.insert(format!("sobre {}{}", one.name, mark(&seen))));
            if let Some(one) = one {
                let there = self.about_one(mind, &seen, &one)?;
                if there.is_some() {
                    return Ok(there);
                }
            }
        }
        if self.peeks >= 4 || !self.peeked.insert(mark(&seen)) {
            return Ok(None);
        }
        let places = rows(&seen);
        if places.len() < 3 {
            return Ok(None);
        }
        self.peeks += 1;
        self.person.shows("Vendo o que aparece com o mouse em cima");
        let mut read: Vec<(String, String)> = Vec::new();
        for (n, &i) in places.iter().enumerate() {
            if n >= 14 || n >= 3 && read.is_empty() {
                break;
            }
            let p = &seen.spots[i];
            if !self.quiet(&verb("passar", ""), Some(p))? {
                break;
            }
            let more = self.shown(&seen)?;
            if !more.is_empty() {
                let name = if p.name.is_empty() { format!("a imagem {}", i + 1) } else { short(&p.name, 60) };
                read.push((name, short(&more, 240)));
            }
        }
        let first = &seen.spots[places[0]];
        if read.is_empty() {
            if self.quiet(&verb("direito", &first.name), Some(first))? {
                self.pause(250)?;
                let has = self.shown(&seen)?;
                self.quiet(&verb("tecla", "esc"), None)?;
                if !has.is_empty() {
                    self.told.push(format!("com o botão direito em “{}” aparece: {}. Fechei sem escolher nada", short(&first.name, 40), short(&has, 300)));
                }
            }
            return Ok(None);
        }
        let got: Vec<String> = read.iter().map(|(name, more)| format!("{name}: {more}")).collect();
        self.told.push(format!("com o mouse em cima de cada um apareceu:{}", short(&format!(";{}", got.join(";")), 900)));
        // Which number is the biggest is arithmetic, not opinion.
        if let Some(sum) = Some(()).filter(|()| read.len() == places.len()).and_then(|()| most(&self.request, &read)) {
            return Ok(Some(sum));
        }
        let screen = format!("Janela: {}\nCom o mouse em cima de cada item da lista apareceu:\n{}", seen.title, got.join("\n"));
        Ok(told(mind, &self.request, &screen, self.day, self.month_first))
    }

    /// One thing of a list was opened to be compared with the others. Opens the rest too, one by one, reads the same measure in
    /// each and goes back. The answer, and whether the screen is not the same any more.
    pub(crate) fn compare(&mut self, list: Option<&Sight>) -> Result<(Option<String>, bool), Halt> {
        let (here, stays) = (self.look.sight.clone(), Ok((None, false)));
        let Some(list) = list.filter(|l| usable(l) && mark(l) != mark(&here) && l.app == here.app) else { return stays };
        let Some(first) = self.done.last().filter(|s| s.verb == "clicar").map(|s| s.target.clone()) else { return stays };
        let says = page(&here);
        let Some(of) = measure(&self.request).map(str::to_owned).or_else(|| only(&says)) else { return stays };
        let all: Vec<Spot> = rows(list).into_iter().map(|i| list.spots[i].clone()).collect();
        let good = (2..=30).contains(&all.len()) && tame(&all) && all.iter().any(|x| x.name == first);
        if !good || !has(&says, &of) || !self.peeked.insert(format!("todos {}", mark(list))) {
            return stays;
        }
        let gone = Ok((None, true));
        let mut read = vec![(first.clone(), line_of(&says, &of))];
        for r in all.iter().filter(|r| r.name != first) {
            self.person.shows(&format!("Comparando: {}", short(&r.name, 40)));
            if !self.back_to(list)? {
                return gone;
            }
            let at = mark(&self.look.sight);
            if !self.quiet(&verb("clicar", &r.name), Some(r))? {
                return gone;
            }
            for _ in 0..7 {
                self.pause(250)?;
                self.glance()?;
                if self.look.sight.shut.is_some() || mark(&self.look.sight) != at {
                    break;
                }
            }
            if self.look.sight.shut.is_some() {
                return gone;
            }
            let says = page(&self.look.sight);
            if !has(&says, &of) {
                self.told.push(format!("em “{}” não achei essa medida", short(&r.name, 40)));
                return gone;
            }
            read.push((r.name.clone(), line_of(&says, &of)));
        }
        let sums: Vec<String> = read.iter().map(|(name, says)| format!("{name} = {says}")).collect();
        self.told.push(format!("comparei {}: {}", read.len(), short(&sums.join("; "), 600)));
        Ok((most(&self.request, &read), true))
    }

    /// To the screen where the list was: the button of the program for it, or the key.
    fn back_to(&mut self, list: &Sight) -> Result<bool, Halt> {
        for i in 0..3 {
            self.glance()?;
            let now = &self.look.sight;
            if now.shut.is_some() {
                return Ok(false);
            }
            let listed = |x: &Spot| x.kind != "botão" && list.spots.iter().any(|y| y.name == x.name && y.kind == x.kind);
            if mark(now) == mark(list) || now.title == list.title && rows(now).iter().any(|r| listed(&now.spots[*r])) {
                return Ok(true);
            }
            let back = way_back(now, false).cloned();
            let line = match &back {
                Some(b) => verb("clicar", &b.name),
                None => verb("tecla", if i == 0 { "alt+left" } else { "esc" }),
            };
            if !self.quiet(&line, back.as_ref())? {
                return Ok(false);
            }
            self.pause(300)?;
        }
        Ok(false)
    }

    /// What the page about the computer says. It may be further down, so the page is read to its end. None when the question is
    /// about something else, "" when it was not there.
    pub(crate) fn fact(&mut self, known: &mut HashSet<String>) -> Result<Option<String>, Halt> {
        let mut says = fact(&self.request, &all(&self.look.sight));
        for i in 0..7 {
            // The page may have been left at its end.
            if says.as_deref() != Some("") || !self.quiet(&verb("rolar", if i == 0 { "cima 10" } else { "baixo 3" }), None)? {
                break;
            }
            self.pause(300)?;
            self.glance()?;
            known.insert(mark(&self.look.sight));
            says = fact(&self.request, &all(&self.look.sight));
        }
        Ok(says)
    }

    /// The names of the steps so far, for who only wants to know what was done.
    pub fn steps(&self) -> Vec<String> {
        self.done.iter().map(step).map(|s| format!("{} {}", s.verb, s.target).trim().to_owned()).collect()
    }
}

/// The line of the page where the measure is.
fn line_of(says: &str, of: &str) -> String {
    says.split('\n').find(|l| has(l, of)).map_or_else(String::new, |l| short(l, 80))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_longest_name_in_the_request_is_the_one() {
        let item = |n: &str| Spot { kind: "item".to_owned(), name: n.to_owned(), ..Spot::default() };
        let s = Sight { spots: vec![item("Lua"), item("Lua Torta"), item("Bia")], ..Sight::default() };
        assert_eq!(cited("toca a Lua Torta", &s).map(|x| x.name.as_str()), Some("Lua Torta"));
        assert_eq!(cited("toca outra coisa", &s), None);
    }
}
