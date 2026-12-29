//! What the agent needs from a screen, and one step carried out on it. Each system has its own screen behind [`Screen`], and
//! the tests have the one of [`crate::fake`]. The same tests are for all of them.
use crate::steps::Line;
use boxbox_guarda::guard::{judge, Question, Sight, Spot, Step, Verdict};
use boxbox_guarda::text::plain;

/// One look at the window in front. `turn` changes when anything on the screen does.
#[derive(Debug, Clone, Default)]
pub struct Look {
    pub turn: u64,
    pub sight: Sight,
}

/// One thing of one look: its place in `sight.spots`.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Place {
    pub turn: u64,
    pub index: usize,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Click {
    Once,
    Twice,
    Right,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Lost {
    /// The screen is not the one that was looked at any more. Nothing was done.
    Changed,
    /// The system refused or the window is gone, with what it said.
    Broken(String),
}

/// See, read, click, write and let go. A look brings what is read: the names, the values and what is off.
pub trait Screen {
    fn look(&mut self) -> Result<Look, Lost>;
    /// Whoever implements it refuses a place of an old look with [`Lost::Changed`]: a yes is for the screen it was said about.
    fn click(&mut self, at: Place, how: Click) -> Result<(), Lost>;
    /// Changes what the field has.
    fn write(&mut self, at: Place, text: &str) -> Result<(), Lost>;
    /// One key goes down, and stays there until [`Screen::release`].
    fn hold(&mut self, turn: u64, key: &str) -> Result<(), Lost>;
    /// Lets go of everything that is held. There is nobody to tell if it fails, so it does what it can.
    fn release(&mut self);
}

/// Whatever happens in the middle, a panic included, no key stays down.
struct Grip<'a>(&'a mut dyn Screen);

impl Drop for Grip<'_> {
    fn drop(&mut self) {
        self.0.release();
    }
}

/// What came of one step.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Did {
    Done,
    /// Nothing was done: the person has to say yes first, and this is the question.
    Ask(String),
    /// Nothing was done, and no yes changes that.
    No(String),
    /// There is no such thing on the screen, or it is off.
    Missing,
    /// This does not know how to do it yet.
    Unknown,
}

/// The number is the one of the list the AI read, from 1. With a name too, both have to be of the same thing: a number alone
/// can be of another screen.
fn find(sight: &Sight, line: &Line) -> Option<usize> {
    let name = plain(&line.target).trim().to_owned();
    let same = |s: &Spot| plain(&s.name).trim() == name;
    if let Some(id) = line.id {
        let index = usize::try_from(id).ok()?.checked_sub(1)?;
        let s = sight.spots.get(index)?;
        return (name.is_empty() || same(s)).then_some(index);
    }
    let writes = line.verb == "escrever";
    let fits = |s: &Spot| !name.is_empty() && same(s) && (s.kind == "campo") == writes;
    // The text beside a button often has the same name.
    let real = sight.spots.iter().position(|s| fits(s) && s.kind != "texto");
    real.or_else(|| sight.spots.iter().position(fits))
}

/// Carries out one step on what was seen, if the rules let it. `yes` is the answer of the person to the question of this very
/// step on this very look.
pub fn act(screen: &mut dyn Screen, seen: &Look, line: &Line, request: &str, yes: bool) -> Result<Did, Lost> {
    let verb = line.verb.as_str();
    let how = match verb {
        "clicar" => Some(Click::Once),
        "duplo" => Some(Click::Twice),
        "direito" => Some(Click::Right),
        "escrever" | "tecla" => None,
        _ => return Ok(Did::Unknown),
    };
    let index = if verb == "tecla" { None } else { find(&seen.sight, line) };
    let at = index.map(|i| &seen.sight.spots[i]);
    if verb != "tecla" && at.is_none_or(|s| s.off) {
        return Ok(Did::Missing);
    }
    let step = Step { verb: line.verb.clone(), target: line.target.clone(), text: line.text.clone(), ..Step::default() };
    let window = Some(&seen.sight);
    // Enter in the box of a message sends it.
    let focus = seen.sight.focus.as_ref().filter(|s| s.kind == "campo");
    let last_box = focus.map_or("", |s| s.name.as_str());
    let answer = judge(&Question { step: &step, at, window, request, last_box, never: &[], buys: false });
    match answer.verdict {
        Verdict::No => return Ok(Did::No(answer.why.unwrap_or_default())),
        Verdict::Ask if !yes => return Ok(Did::Ask(answer.why.unwrap_or_default())),
        _ => {}
    }
    let Some(index) = index else { return keys(screen, seen.turn, &line.target) };
    let place = Place { turn: seen.turn, index };
    match how {
        Some(how) => screen.click(place, how)?,
        None => screen.write(place, line.text.as_deref().unwrap_or(""))?,
    }
    Ok(Did::Done)
}

/// One shortcut, like "ctrl+s". Several in a row, or one that is held for some time, still belong to the C#.
fn keys(screen: &mut dyn Screen, turn: u64, all: &str) -> Result<Did, Lost> {
    let all = plain(all);
    let keys: Vec<&str> = all.trim().split('+').map(str::trim).collect();
    if keys.iter().any(|k| k.is_empty() || k.contains(char::is_whitespace)) {
        return Ok(Did::Unknown);
    }
    let grip = Grip(screen);
    for key in keys {
        grip.0.hold(turn, key)?;
    }
    Ok(Did::Done)
}
