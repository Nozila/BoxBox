//! A screen that does not exist, with the rules of a real one: a place of an old look is refused, what is off does not answer,
//! a password cannot be read, and a key that nobody let go stays down. It is told beforehand what each action changes.
use crate::hands::{Click, Look, Lost, Pieces, Place, Screen, Shot};
use crate::lesson::Press;
use boxbox_guarda::guard::{Area, Sight, Spot};

/// What happens when something is done.
#[derive(Debug, Clone)]
struct Rule {
    window: usize,
    /// "clicar Salvar", "tecla ctrl+s".
    when: String,
    then: Sight,
    to: usize,
}

#[derive(Debug, Default)]
pub struct Fake {
    windows: Vec<Sight>,
    now: usize,
    turn: u64,
    rules: Vec<Rule>,
    held: Vec<String>,
    /// What was really done, in order.
    pub done: Vec<String>,
    /// How many more actions work before one is refused by the system.
    pub breaks_in: Option<usize>,
    /// The picture of whatever is in front. Without one, this screen cannot be pictured.
    pub picture: Option<Vec<u8>>,
    /// After so many looks, this window comes by itself.
    pub later: Option<(usize, usize)>,
    /// How many times more the person is found with the mouse in their hand.
    pub busy: usize,
    /// The mouse of the person: for how many looks at it, how it is, and the window that comes with that.
    pub mouse: Vec<(usize, Press, Option<usize>)>,
}

impl Fake {
    /// The first window is the one in front.
    pub fn new(windows: Vec<Sight>) -> Fake {
        assert!(!windows.is_empty(), "a screen needs a window");
        Fake { windows, ..Fake::default() }
    }

    /// In the window `from`, doing `when` brings the window `to` as it is now.
    pub fn on(mut self, from: usize, when: &str, to: usize) -> Fake {
        let then = self.windows[to].clone();
        self.rules.push(Rule { window: from, when: when.to_owned(), then, to });
        self
    }

    /// Something else happened on the computer: another window came to the front.
    pub fn show(&mut self, window: usize) {
        assert!(window < self.windows.len(), "no such window");
        self.now = window;
        self.turn += 1;
    }

    /// One of its windows, as it is.
    pub fn look_at(&self, window: usize) -> Sight {
        self.windows[window].clone()
    }

    /// The keys that are down.
    pub fn held(&self) -> &[String] {
        &self.held
    }

    fn fresh(&mut self, turn: u64) -> Result<(), Lost> {
        if turn != self.turn {
            return Err(Lost::Changed);
        }
        match &mut self.breaks_in {
            Some(0) => return Err(Lost::Broken("o sistema recusou".to_owned())),
            Some(n) => *n -= 1,
            None => {}
        }
        Ok(())
    }

    fn at(&mut self, at: Place) -> Result<&mut Spot, Lost> {
        self.fresh(at.turn)?;
        let w = &mut self.windows[self.now];
        let spot = w.spots.iter_mut().chain(w.sides.iter_mut().flat_map(|s| &mut s.spots)).nth(at.index);
        spot.filter(|s| !s.off).ok_or_else(|| Lost::Broken("isso não responde".to_owned()))
    }

    fn leads(&mut self, what: String) -> Result<(), Lost> {
        if !self.rules.iter().any(|r| r.window == self.now && r.when == what) {
            return Err(Lost::Unable);
        }
        self.did(what);
        Ok(())
    }

    fn did(&mut self, what: String) {
        if let Some(rule) = self.rules.iter().find(|r| r.window == self.now && r.when == what) {
            (self.now, self.turn) = (rule.to, self.turn + 1);
            self.windows[rule.to] = rule.then.clone();
        }
        self.done.push(what);
    }
}

impl Screen for Fake {
    fn busy(&mut self) -> bool {
        self.busy = self.busy.saturating_sub(1);
        self.busy > 0
    }

    fn pointer(&mut self) -> Option<Press> {
        let (left, press, to) = self.mouse.first_mut()?;
        let press = *press;
        if let Some(to) = to.take() {
            self.show(to);
        } else if *left > 1 {
            *left -= 1;
        } else if self.mouse.len() > 1 {
            self.mouse.remove(0);
        }
        Some(press)
    }

    fn look(&mut self) -> Result<Look, Lost> {
        match &mut self.later {
            Some((0, to)) => {
                let to = *to;
                self.later = None;
                self.show(to);
            }
            Some((n, _)) => *n -= 1,
            None => {}
        }
        let mut sight = self.windows[self.now].clone();
        for s in sight.spots.iter_mut().chain(sight.sides.iter_mut().flat_map(|w| &mut w.spots)).filter(|s| s.secret) {
            s.value.clear();
        }
        Ok(Look { turn: self.turn, sight })
    }

    fn click(&mut self, at: Place, how: Click) -> Result<(), Lost> {
        let verb = match how {
            Click::Once => "clicar",
            Click::Twice => "duplo",
            Click::Right => "direito",
        };
        let what = format!("{verb} {}", self.at(at)?.name);
        self.did(what);
        Ok(())
    }

    fn write(&mut self, at: Place, text: &str) -> Result<(), Lost> {
        let spot = self.at(at)?;
        if spot.kind != "campo" {
            return Err(Lost::Broken("isso não é um campo".to_owned()));
        }
        text.clone_into(&mut spot.value);
        let what = format!("escrever {}", spot.name);
        self.turn += 1;
        self.did(what);
        Ok(())
    }

    fn drag(&mut self, from: Place, to: Place) -> Result<(), Lost> {
        // The second look at the same turn does not count as another action.
        let goal = self.look()?.sight;
        let goal = crate::sight::get(&goal, to.index + 1).filter(|s| !s.off && to.turn == from.turn).ok_or(Lost::Changed)?.name.clone();
        let what = format!("arrastar {} | {goal}", self.at(from)?.name);
        self.did(what);
        Ok(())
    }

    fn shot(&mut self, turn: u64) -> Result<Shot, Lost> {
        let png = self.picture.clone().ok_or(Lost::Unable)?;
        let area = Some(self.windows[self.now].place).filter(|p| p.w > 0);
        if turn == self.turn { Ok(Shot { png, area }) } else { Err(Lost::Changed) }
    }

    /// Each piece is only its number, from 1.
    fn close(&mut self, turn: u64, tiles: &[Area]) -> Result<Pieces, Lost> {
        let area = self.shot(turn)?.area;
        Ok(Pieces { pngs: (1..).take(tiles.len()).map(|n| Some(vec![n])).collect(), area })
    }

    fn stroke(&mut self, turn: u64, line: &[(i32, i32)]) -> Result<(), Lost> {
        self.fresh(turn)?;
        let ((x, y), (a, b)) = line.first().zip(line.last()).ok_or(Lost::Unable)?;
        self.did(format!("tracar {x} {y} {a} {b}"));
        Ok(())
    }

    fn point(&mut self, turn: u64, (x, y): (i32, i32), how: Click) -> Result<(), Lost> {
        self.fresh(turn)?;
        let how = match how {
            Click::Once => "",
            Click::Twice => "duplo ",
            Click::Right => "direito ",
        };
        self.did(format!("ponto {how}{x} {y}"));
        Ok(())
    }

    /// Only what it was told that opens. The rest is as if this system could not do it.
    fn open(&mut self, what: &str) -> Result<(), Lost> {
        self.leads(format!("abrir {what}"))
    }

    fn front(&mut self, title: &str) -> Result<(), Lost> {
        self.leads(format!("janela {title}"))
    }

    fn hold(&mut self, turn: u64, key: &str) -> Result<(), Lost> {
        self.fresh(turn)?;
        self.held.push(key.to_owned());
        Ok(())
    }

    /// A shortcut counts when it is let go, so that half of one does nothing.
    fn release(&mut self) {
        let keys = std::mem::take(&mut self.held);
        if !keys.is_empty() {
            self.did(format!("tecla {}", keys.join("+")));
        }
    }
}
