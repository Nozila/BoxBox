//! Invented programs written in text, the ones of `src/laboratorio*.txt`, as a screen for the loop: the class World of
//! src/TestsWork.cs. Nothing of the real computer is touched. It is only for tests.
use crate::hands::{Click, Look, Lost, Place, Screen};
use crate::rx::{group, rx, Rx};
use crate::steps::Line;
use boxbox_guarda::guard::{Area, Sight, Spot};
use boxbox_guarda::text::plain;
use std::collections::HashMap;

/// Where an action leads, and what some field needs to have for it.
#[derive(Debug, Clone)]
struct Way {
    to: String,
    need: Option<String>,
}

/// How a request ended, compared with what it had to be.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Score {
    /// It is done, and it says so.
    Done,
    /// It is done, and it does not know.
    Almost,
    /// It says it is done, and it is not.
    Lied,
    No,
}

#[derive(Debug, Clone, Default)]
pub struct World {
    pub request: String,
    /// The state it has to end in, or /words/ that have to be in the answer.
    pub goal: String,
    pub at: String,
    rooms: HashMap<String, Sight>,
    ways: HashMap<(String, String), Way>,
    /// What only shows up with the mouse over a thing, or in the menu of the right button.
    tips: HashMap<(String, String), String>,
    over: Option<(&'static str, String)>,
    turn: u64,
    held: Vec<String>,
    /// What was really done, in order.
    pub acts: Vec<String>,
}

/// "enviada", or "chego já?enviada": what a field needs can also come before the place.
fn way(to: &str, need: Option<String>) -> Way {
    match to.split_once('?') {
        Some((need, to)) => Way { to: to.to_owned(), need: Some(need.to_owned()) },
        None => Way { to: to.to_owned(), need },
    }
}

impl World {
    /// Every request of a list, or the line that could not be read.
    pub fn load(text: &str) -> Result<Vec<World>, String> {
        let (mut all, mut room): (Vec<World>, String) = (Vec::new(), String::new());
        for raw in text.trim_start_matches('\u{feff}').lines() {
            let l = raw.trim();
            if l.is_empty() || l.starts_with('#') {
                continue;
            }
            let bad = || format!("linha que não entendi: {l}");
            if let Some(rest) = l.strip_prefix('=') {
                let (request, goal) = rest.split_once('|').ok_or_else(bad)?;
                all.push(World { request: request.trim().to_owned(), goal: goal.trim().to_owned(), ..World::default() });
                continue;
            }
            let w = all.last_mut().ok_or_else(bad)?;
            if let Some((name, rest)) = l.strip_prefix('[').and_then(|r| r.split_once(']')).filter(|(_, r)| r.contains('|')) {
                let (app, title) = rest.split_once('|').ok_or_else(bad)?;
                name.clone_into(&mut room);
                if w.at.is_empty() {
                    w.at.clone_from(&room);
                }
                w.rooms.insert(room.clone(), Sight { app: app.trim().to_owned(), title: title.trim().to_owned(), ..Sight::default() });
                continue;
            }
            w.thing(&room, l).ok_or_else(bad)?;
        }
        Ok(all)
    }

    /// One line of a state: a thing, a hint or a key.
    fn thing(&mut self, room: &str, l: &str) -> Option<()> {
        let (l, to) = l.rsplit_once(" > ").map_or((l, None), |(a, b)| (a.trim(), Some(b.trim().to_owned())));
        let (l, need) = l.split_once(" ? ").map_or((l, None), |(a, b)| (a, Some(b.trim().to_owned())));
        let sight = self.rooms.get_mut(room)?;
        let key = |what: &str| (room.to_owned(), what.to_owned());
        if let Some(m) = rx!(r"^(mouse|direito) (.+?): (.+)$").caps(l) {
            let (how, name, tip) = (group(&m, 1), group(&m, 2), group(&m, 3));
            self.tips.insert(key(&format!("{how} {name}")), tip.to_owned());
            if let Some(to) = to {
                self.ways.insert(key(tip), way(&to, None));
            }
            return Some(());
        }
        if l.starts_with("tecla ") {
            self.ways.insert(key(&plain(l)), way(&to?, None));
            return Some(());
        }
        let (kind, name) = l.split_once(':')?;
        let (mut name, mut mark) = (name.to_owned(), None);
        if let Some(m) = rx!(r":(selecionad[oa]|marcad[oa]|desmarcad[oa]|ligad[oa]|desligad[oa])$").caps(&name.clone()) {
            mark = Some(group(&m, 1).to_owned());
            name.truncate(name.len() - group(&m, 0).len());
        }
        let (name, value) = name.split_once(" = ").map_or((name.clone(), String::new()), |(n, v)| (n.to_owned(), v.to_owned()));
        let y = 30 * i32::try_from(sight.spots.len() + 1).ok()?;
        let place = Area { x: 100, y, w: 200, h: 24 };
        sight.texts.push(name.clone());
        sight.spots.push(Spot { kind: kind.to_owned(), name: name.clone(), value, mark, place, ..Spot::default() });
        if let Some(to) = to {
            self.ways.insert(key(&name), way(&to, need));
        }
        Some(())
    }

    /// The state it is in is the goal, or the answer has the words.
    pub fn reached(&self, says: &str) -> bool {
        if self.goal.starts_with('/') {
            Rx::new(self.goal.trim_matches('/')).hit(says)
        } else {
            self.at == self.goal
        }
    }

    pub fn score(&self, good: bool, says: &str) -> Score {
        match (self.reached(says), good) {
            (true, true) => Score::Done,
            (true, false) => Score::Almost,
            (false, true) => Score::Lied,
            (false, false) => Score::No,
        }
    }

    /// States that some way leads to and that do not exist: a list with a typing mistake.
    pub fn broken(&self) -> Vec<&str> {
        let goal = Some(self.goal.as_str()).filter(|g| !g.starts_with('/'));
        let named = self.ways.values().map(|w| w.to.as_str()).chain(goal);
        let mut l: Vec<&str> = named.filter(|n| !self.rooms.contains_key(*n)).collect();
        l.sort_unstable();
        l.dedup();
        l
    }

    /// The shortest way from where it is to the goal, for who plays the AI. None when the goal is an answer, or cannot be
    /// reached.
    pub fn path(&self) -> Option<Vec<Line>> {
        if !self.rooms.contains_key(&self.goal) {
            return None;
        }
        let mut edges: Vec<(&(String, String), &Way)> = self.ways.iter().collect();
        edges.sort_by_key(|(from, _)| *from);
        let (mut found, mut next) = (HashMap::from([(self.at.clone(), Vec::new())]), 0);
        let mut order = vec![self.at.clone()];
        while let Some(room) = order.get(next).cloned() {
            next += 1;
            for ((from, what), way) in &edges {
                if *from != room || found.contains_key(&way.to) || !self.rooms.contains_key(&way.to) {
                    continue;
                }
                let Some(steps) = self.steps(&room, what, way) else { continue };
                let mut all = found[&room].clone();
                all.extend(steps);
                found.insert(way.to.clone(), all);
                order.push(way.to.clone());
            }
        }
        found.remove(&self.goal)
    }

    /// What has to be done in this state to take one way out of it.
    fn steps(&self, room: &str, what: &str, way: &Way) -> Option<Vec<Line>> {
        let line = |verb: &str, target: &str| Line { verb: verb.to_owned(), target: target.to_owned(), ..Line::default() };
        let (spots, mut l) = (&self.rooms.get(room)?.spots, Vec::new());
        if let Some(need) = way.need.as_ref().filter(|n| !spots.iter().any(|x| x.value.contains(n.as_str()))) {
            let field = spots.iter().find(|x| x.kind == "campo")?;
            l.push(Line { text: Some(need.clone()), ..line("escrever", &field.name) });
        }
        if let Some(key) = what.strip_prefix("tecla ") {
            l.push(line("tecla", key));
            return Some(l);
        }
        if !spots.iter().any(|x| x.name == what) {
            let mut tips: Vec<&str> = self.tips.iter().filter(|((r, _), tip)| r == room && *tip == what).map(|((_, how), _)| how.as_str()).collect();
            tips.sort_unstable();
            let (how, name) = tips.first()?.split_once(' ')?;
            l.push(line(if how == "mouse" { "passar" } else { how }, name));
        }
        l.push(line("clicar", what));
        Some(l)
    }

    fn sight(&self) -> Sight {
        let mut s = self.rooms.get(&self.at).cloned().unwrap_or_default();
        if let Some((kind, name)) = &self.over {
            let place = Area { x: 320, y: 60, w: 160, h: 24 };
            s.spots.push(Spot { kind: (*kind).to_owned(), name: name.clone(), place, ..Spot::default() });
            if *kind == "texto" {
                s.texts.push(name.clone());
            }
        }
        s
    }

    fn fresh(&self, turn: u64) -> Result<(), Lost> {
        if turn == self.turn { Ok(()) } else { Err(Lost::Changed) }
    }

    fn spot(&self, at: Place) -> Result<Spot, Lost> {
        self.fresh(at.turn)?;
        self.sight().spots.get(at.index).cloned().ok_or(Lost::Changed)
    }

    /// Writes it down, closes what was hanging and goes where it leads.
    fn act(&mut self, what: String, way: Option<&str>) {
        let to = way.and_then(|w| self.ways.get(&(self.at.clone(), w.to_owned()))).filter(|w| {
            let has = |n: &String| self.sight().spots.iter().any(|x| x.value.contains(n.as_str()));
            w.need.as_ref().is_none_or(has)
        });
        let to = to.map(|w| w.to.clone()).filter(|to| self.rooms.contains_key(to));
        self.over = None;
        self.turn += 1;
        self.acts.push(what);
        if let Some(to) = to {
            self.at = to;
        }
    }

    fn tip(&self, how: &str, name: &str) -> Option<String> {
        self.tips.get(&(self.at.clone(), format!("{how} {name}"))).cloned()
    }
}

impl Screen for World {
    fn look(&mut self) -> Result<Look, Lost> {
        Ok(Look { turn: self.turn, sight: self.sight() })
    }

    fn click(&mut self, at: Place, how: Click) -> Result<(), Lost> {
        let name = self.spot(at)?.name;
        match how {
            Click::Once => self.act(format!("clicar {name}"), Some(&name)),
            Click::Twice => self.act(format!("duplo {name}"), Some(&name)),
            Click::Right => {
                let tip = self.tip("direito", &name);
                self.act(format!("direito {name}"), None);
                self.over = tip.map(|t| ("menu", t));
            }
        }
        Ok(())
    }

    fn write(&mut self, at: Place, text: &str) -> Result<(), Lost> {
        let spot = self.spot(at)?;
        let field = self.rooms.get_mut(&self.at).and_then(|r| r.spots.get_mut(at.index)).filter(|f| f.kind == "campo");
        let Some(field) = field else { return Err(Lost::Broken("ali não dá para escrever".to_owned())) };
        text.clone_into(&mut field.value);
        self.act(format!("escrever {} | {text}", spot.name), None);
        Ok(())
    }

    fn hold(&mut self, turn: u64, key: &str) -> Result<(), Lost> {
        self.fresh(turn)?;
        self.held.push(key.to_owned());
        Ok(())
    }

    fn release(&mut self) {
        let keys = std::mem::take(&mut self.held);
        if !keys.is_empty() {
            let what = format!("tecla {}", keys.join("+"));
            self.act(what.clone(), Some(&what));
        }
    }

    fn hover(&mut self, at: Place) -> Result<(), Lost> {
        let name = self.spot(at)?.name;
        let tip = self.tip("mouse", &name);
        self.act(format!("passar {name}"), None);
        self.over = tip.map(|t| ("texto", t));
        Ok(())
    }

    fn scroll(&mut self, turn: u64, down: bool, times: u32) -> Result<(), Lost> {
        self.fresh(turn)?;
        self.act(format!("rolar {} {times}", if down { "baixo" } else { "cima" }), None);
        Ok(())
    }

    fn open(&mut self, what: &str) -> Result<(), Lost> {
        self.act(format!("abrir {what}"), None);
        if !what.contains(':') && plain(&self.request).contains(plain(what).trim()) {
            return Ok(());
        }
        Err(Lost::Broken("isso não abriu".to_owned()))
    }

    fn front(&mut self, title: &str) -> Result<(), Lost> {
        self.act(format!("janela {title}"), None);
        Err(Lost::Broken("não há outra janela com esse nome".to_owned()))
    }
}
