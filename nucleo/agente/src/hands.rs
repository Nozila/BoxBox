//! What the agent needs from a screen, and one step carried out on it. Each system has its own screen behind [`Screen`], and
//! the tests have the one of [`crate::fake`]. The same tests are for all of them.
use crate::carry::even;
use crate::direct;
use crate::runner::alike;
use crate::rx::{group, rx};
use crate::sight::{self, get, number, numbered, windows};
use crate::steps::Line;
use crate::strokes;
use boxbox_guarda::guard::{self, judge, Answer, Area, Question, Sight, Spot, Step, Verdict};
use boxbox_guarda::text::plain;
use std::time::Duration;

/// One look at the window in front. `turn` changes when anything on the screen does.
#[derive(Debug, Clone, Default)]
pub struct Look {
    pub turn: u64,
    pub sight: Sight,
}

/// One thing of one look: its place in the list the AI reads, from 0. After the main window come the ones in `sight.sides`.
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
    /// This screen does not know how to do that. Nothing was done.
    Unable,
}

/// The picture of a window as PNG, and the piece of the screen that it covers, in the same measure as the places of the things.
/// None when the system does not tell the two apart well enough to click by it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Shot {
    pub png: Vec<u8>,
    pub area: Option<Area>,
}

/// Enlarged pieces of one picture of the window, in the order they were asked for, and what the whole picture covers. None for a
/// piece that is too small to show anything.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Pieces {
    pub pngs: Vec<Option<Vec<u8>>>,
    pub area: Option<Area>,
}

/// See, read, click, write and let go. A look brings what is read: the names, the values, what is off, what has the focus and
/// the windows beside. What a system still does not know how to do is left out, and answers [`Lost::Unable`].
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
    /// A whole shortcut at once, for the systems that only know that. false when it has to be held and let go.
    fn tap(&mut self, _turn: u64, _keys: &[&str]) -> Result<bool, Lost> {
        Ok(false)
    }
    /// How many times the clipboard changed. None when this system does not tell.
    fn clips(&mut self) -> Option<u64> {
        None
    }
    /// The text in the clipboard. Only asked for after a step that copied: what the person had there is theirs.
    fn clip(&mut self) -> Option<String> {
        None
    }
    /// Takes one thing to another with the button of the mouse down. Both are places of the same look.
    fn drag(&mut self, _from: Place, _to: Place) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
    /// The picture of the window of this look. Whoever implements it lets the rules decide before there is a picture.
    fn shot(&mut self, _turn: u64) -> Result<Shot, Lost> {
        Err(Lost::Unable)
    }
    /// The same picture from near: only these pieces of it, in thousandths, with all the detail that the screen has.
    fn close(&mut self, _turn: u64, _tiles: &[Area]) -> Result<Pieces, Lost> {
        Err(Lost::Unable)
    }
    /// Holds the button of the mouse at the first point, goes through all of them and lets go at the last one. Whoever implements it
    /// makes sure that both ends still belong to the window of this look.
    fn stroke(&mut self, _turn: u64, _line: &[(i32, i32)]) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
    /// Clicks on a point of the screen inside the window of this look, for what only shows in the picture. Whoever implements it
    /// makes sure that the point still belongs to that window.
    fn point(&mut self, _turn: u64, _at: (i32, i32), _how: Click) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
    /// The person is using the mouse or the keyboard now.
    fn busy(&mut self) -> bool {
        false
    }
    /// Where the mouse of the person is and which buttons are down, to learn from what they do. None: this system does not tell.
    fn pointer(&mut self) -> Option<crate::lesson::Press> {
        None
    }
    /// Only the mouse over it, to read hints.
    fn hover(&mut self, _at: Place) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
    fn scroll(&mut self, _turn: u64, _down: bool, _times: u32) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
    /// A program, a folder or an address.
    fn open(&mut self, _what: &str) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
    /// Brings another window to the front, by a part of its title.
    fn front(&mut self, _title: &str) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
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

/// What the person said that a rule may depend on.
#[derive(Debug, Clone, Copy)]
pub struct Rules<'a> {
    /// The request, and what the person answered along the way.
    pub request: &'a str,
    /// The same with the questions too. Only for knowing that a code was given: the words of a question are of the AI, and
    /// give no permission.
    pub heard: &'a str,
    /// The last thing that was clicked or written in.
    pub last: &'a str,
    /// The steps that were done, for knowing where a key left the cursor.
    pub done: &'a [Line],
    /// What the person said never to touch.
    pub never: &'a [String],
}

impl Rules<'_> {
    pub fn of(request: &str) -> Rules<'_> {
        Rules { request, heard: request, last: "", done: &[], never: &[] }
    }
}

/// The thing a step is about: its place in the list the AI reads, that goes on from the main window to the ones beside it. The
/// number counts when it has no name with it, or when the name is of that same thing; if not, the name is looked for.
pub fn aim(sight: &Sight, line: &Line) -> Option<usize> {
    if let Some(id) = line.id {
        let id = usize::try_from(id).ok()?;
        let same = get(sight, id).is_some_and(|s| line.target.is_empty() || alike(&s.name, &line.target));
        if same || line.target.is_empty() {
            return same.then(|| id - 1);
        }
    }
    // What did not fit in the list has no number, and nobody saw it: it cannot be used.
    sight::find(sight, &line.target, &line.verb).and_then(|s| number(sight, s)).map(|id| id - 1)
}

fn framed(sight: &Sight) -> Option<Area> {
    sight.frame.filter(|f| f.w > 0 && f.h > 0)
}

/// From thousandths of the picture to the screen, never past its last point.
fn on_screen(n: i64, from: i32, size: i32) -> Option<i32> {
    i32::try_from(i64::from(from) + (n * i64::from(size) / 1000).min(i64::from(size) - 1)).ok()
}

/// Where a stroke of the picture goes on the screen, in points that are near each other. None when it is not known what the picture
/// covers.
pub(crate) fn drawn(sight: &Sight, line: &Line) -> Option<Vec<(i32, i32)>> {
    let f = framed(sight).filter(|_| line.verb == "tracar")?;
    let n: Vec<i64> = line.target.split(' ').map(|n| n.parse().ok()).collect::<Option<_>>()?;
    let point = |p: &[i64; 2]| Some((on_screen(p[0].min(1000), f.x, f.w)?, on_screen(p[1].min(1000), f.y, f.h)?));
    let all: Vec<(i32, i32)> = n.as_chunks::<2>().0.iter().map(point).collect::<Option<_>>()?;
    (all.len() > 1).then(|| even(&all, 9))
}

/// What is under a point of the picture, or under the two ends of a stroke. Nothing for any other step.
pub(crate) fn touched<'a>(sight: &'a Sight, line: &Line) -> Vec<Option<&'a Spot>> {
    if let Some((point, _)) = spotted(sight, line) {
        return vec![there(sight, point)];
    }
    let way = drawn(sight, line).unwrap_or_default();
    [way.first(), way.last()].into_iter().flatten().map(|p| there(sight, *p)).collect()
}

/// Something of the window that can be pressed did not say where it is, so it may be anywhere.
fn astray(sight: &Sight) -> bool {
    let lost = |s: &Spot| s.place.w <= 0 && !s.off && !matches!(s.kind.as_str(), "texto" | "escrito" | "campo" | "imagem");
    sight.spots.iter().chain(&sight.rest).any(lost)
}

/// Where a point of the picture, "duplo 800 900" in thousandths of it, is on the screen, and which click it is. None when it is not
/// known what the picture covers.
pub(crate) fn spotted(sight: &Sight, line: &Line) -> Option<((i32, i32), Click)> {
    let m = rx!(r"^(?:(duplo|direito) +)?(\d{1,4})[ ,]+(\d{1,4})$").caps(&line.target).filter(|_| line.verb == "ponto")?;
    let f = framed(sight)?;
    let at = |i: usize, from: i32, size: i32| on_screen(group(&m, i).parse().ok().filter(|n| *n <= 1000)?, from, size);
    let how = match group(&m, 1) {
        "duplo" => Click::Twice,
        "direito" => Click::Right,
        _ => Click::Once,
    };
    Some(((at(2, f.x, f.w)?, at(3, f.y, f.h)?), how))
}

/// What is at a point of the window: the smallest thing around it. The text written over a button is not what gets the click, so it
/// only counts when there is nothing else, and what did not fit in the list counts too.
pub(crate) fn there(sight: &Sight, (x, y): (i32, i32)) -> Option<&Spot> {
    let holds = |s: &&Spot| {
        let (p, near) = (s.place, if s.kind == "escrito" { 14 } else { 0 });
        p.w > 0 && x >= p.x - near && y >= p.y - near && x <= p.x + p.w + near && y <= p.y + p.h + near
    };
    let size = |s: &&Spot| (s.kind == "texto", i64::from(s.place.w) * i64::from(s.place.h));
    sight.spots.iter().chain(&sight.rest).filter(holds).min_by_key(size)
}

/// What the rules say about a click on a point: about what is there, and about what the AI says that is there.
fn weigh_point(seen: &Look, line: &Line, rules: &Rules) -> Result<Weighed, Did> {
    let point = spotted(&seen.sight, line).ok_or(Did::Unknown)?;
    let at = there(&seen.sight, point.0);
    let ask = |text: Option<String>| {
        let step = Step { verb: line.verb.clone(), target: line.target.clone(), text, ..Step::default() };
        judge(&Question { step: &step, at, window: Some(&seen.sight), request: rules.request, last_box: rules.last, never: rules.never, buys: false })
    };
    let mut answer = ask(line.text.clone());
    // It may be here: only the person knows.
    if answer.verdict == Verdict::Go && at.is_none() && astray(&seen.sight) {
        answer = ask(None);
    }
    Ok(Weighed { index: None, to: None, point: Some(point), stroke: Vec::new(), answer, code: false })
}

/// The same for a stroke, that answers for what is under both ends of it.
fn weigh_stroke(seen: &Look, line: &Line, rules: &Rules) -> Result<Weighed, Did> {
    let stroke = drawn(&seen.sight, line).ok_or(Did::Unknown)?;
    let step = Step { verb: line.verb.clone(), target: line.target.clone(), text: line.text.clone(), ..Step::default() };
    let mut answer = judge(&Question { step: &step, at: None, window: Some(&seen.sight), request: rules.request, last_box: rules.last, never: rules.never, buys: false });
    if answer.verdict == Verdict::Go && astray(&seen.sight) && touched(&seen.sight, line).iter().any(Option::is_none) {
        let why = "Não sei o que há nas pontas desse traço. Seguro e arrasto?";
        answer = Answer { verdict: Verdict::Ask, why: Some(why.to_owned()) };
    }
    Ok(Weighed { index: None, to: None, point: None, stroke, answer, code: false })
}

/// The window that has this thing.
pub fn window_of(sight: &Sight, index: usize) -> &Sight {
    let mut first = 0;
    let holds = |w: &&Sight| {
        first += w.spots.len();
        index < first
    };
    windows(sight).find(holds).unwrap_or(sight)
}

/// A step that can be carried out, and what the rules say about it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Weighed {
    /// What it is done on. None for a key, an address or a window.
    pub index: Option<usize>,
    /// Where it is dropped.
    pub to: Option<usize>,
    /// The point of the screen where it is done, when it is not on a thing.
    pub point: Option<((i32, i32), Click)>,
    /// Where the mouse goes with the button down. Empty for any other step.
    pub stroke: Vec<(i32, i32)>,
    pub answer: Answer,
    /// It writes a code that the person gave. It is never kept.
    pub code: bool,
}

/// Looks for the thing and asks the rules. `Err` when there is nothing to carry out.
pub fn weigh(seen: &Look, line: &Line, rules: &Rules) -> Result<Weighed, Did> {
    weigh_at(seen, line, None, None, rules)
}

/// Where something is dropped, as the AI wrote it after the "|".
pub(crate) fn goal(line: &Line) -> Option<Line> {
    Line::parse(&format!("clicar {}", line.text.as_deref().filter(|_| line.verb == "arrastar")?))
}

/// The same when it is already known which thing it is.
pub(crate) fn weigh_at(seen: &Look, line: &Line, index: Option<usize>, to: Option<usize>, rules: &Rules) -> Result<Weighed, Did> {
    let verb = line.verb.as_str();
    if verb == "ponto" {
        return weigh_point(seen, line, rules);
    }
    if verb == "tracar" {
        return weigh_stroke(seen, line, rules);
    }
    let bar = if index.is_none() { direct::aimed(line, &seen.sight, rules.done) } else { None };
    if let Some((None, x)) = &bar {
        // The window does not show the bar. It is judged as what it would be there, and only goes on when the system says that the
        // cursor is in some other field.
        let step = Step { verb: line.verb.clone(), text: line.text.clone(), ..Step::default() };
        let answer = judge(&Question { step: &step, at: Some(x), window: Some(&seen.sight), request: rules.request, last_box: rules.last, never: rules.never, buys: false });
        return match focused(&seen.sight) {
            _ if answer.verdict == Verdict::No => Ok(Weighed { index: None, to: None, point: None, stroke: Vec::new(), answer, code: false }),
            Some(i) => weigh_at(seen, line, Some(i), None, rules),
            None => Err(Did::Missing),
        };
    }
    let index = match verb {
        "escrever" if bar.is_some() => bar.as_ref().and_then(|(i, _)| *i),
        "tecla" | "rolar" | "abrir" | "janela" => None,
        "clicar" | "duplo" | "direito" | "passar" | "escrever" | "arrastar" if index.is_some() => index,
        "escrever" if line.id.is_none() && line.target.is_empty() => Some(cursor(&seen.sight, rules.last).ok_or(Did::Missing)?),
        "clicar" | "duplo" | "direito" | "passar" | "escrever" | "arrastar" => Some(aim(&seen.sight, line).ok_or(Did::Missing)?),
        _ => return Err(Did::Unknown),
    };
    let to = match goal(line) {
        Some(goal) => Some(to.or_else(|| aim(&seen.sight, &goal)).ok_or(Did::Missing)?),
        None if verb == "arrastar" => return Err(Did::Missing),
        None => None,
    };
    let at = index.and_then(|i| get(&seen.sight, i + 1));
    let there = to.and_then(|i| get(&seen.sight, i + 1)).cloned();
    let writes = verb == "escrever" && at.is_some_and(|s| s.kind != "campo");
    if at.is_some_and(|s| s.off) || writes || to.is_some() && (to == index || there.as_ref().is_none_or(|s| s.off)) {
        return Err(Did::Missing);
    }
    let window = index.map_or(&seen.sight, |i| window_of(&seen.sight, i));
    let text = line.text.as_deref().unwrap_or("");
    let code = verb == "escrever" && guard::code(text, rules.heard, Some(window));
    let step = Step { verb: line.verb.clone(), target: line.target.clone(), text: line.text.clone(), code, to: there, ..Step::default() };
    // Enter in the box of a message sends it: the one that has the focus, or the last one that was used.
    let focus = seen.sight.focus.as_ref().filter(|s| s.kind == "campo").map_or("", |s| s.name.as_str());
    let last_box = format!("{focus} {}", rules.last);
    let question = Question { step: &step, at, window: Some(window), request: rules.request, last_box: last_box.trim(), never: rules.never, buys: false };
    Ok(Weighed { index, to, point: None, stroke: Vec::new(), answer: judge(&question), code })
}

/// The field that has the focus, when the system says it.
fn focused(sight: &Sight) -> Option<usize> {
    let same = |a: &Spot| sight.focus.as_ref().is_some_and(|f| f.kind == a.kind && f.name == a.name && f.place == a.place);
    numbered(sight).find(|(_, s)| s.kind == "campo" && !s.off && same(s)).map(|(id, _)| id - 1)
}

/// Where the text goes when the AI did not say: the field with the focus, the last one that was used, or the only one there is.
fn cursor(sight: &Sight, last: &str) -> Option<usize> {
    let fields = || numbered(sight).filter(|(_, s)| s.kind == "campo" && !s.off);
    let used = || fields().find(|(_, s)| !last.is_empty() && s.name == last);
    let only = || fields().next().filter(|_| fields().count() == 1);
    focused(sight).or_else(|| used().or_else(only).map(|(id, _)| id - 1))
}

/// Carries out one step on what was seen, if the rules let it. `yes` is the answer of the person to the question of this very
/// step on this very look.
pub fn act(screen: &mut dyn Screen, seen: &Look, line: &Line, rules: &Rules, yes: bool) -> Result<Did, Lost> {
    let w = match weigh(seen, line, rules) {
        Ok(w) => w,
        Err(did) => return Ok(did),
    };
    match w.answer.verdict {
        Verdict::No => Ok(Did::No(w.answer.why.unwrap_or_default())),
        Verdict::Ask if !yes => Ok(Did::Ask(w.answer.why.unwrap_or_default())),
        _ => perform(screen, seen.turn, line, &w, &mut |ms| {
            std::thread::sleep(Duration::from_millis(ms));
            true
        }),
    }
}

/// Lets so many milliseconds pass. false when the person pressed stop.
pub(crate) type Wait<'a> = &'a mut dyn FnMut(u64) -> bool;

/// The step itself. Only for what the rules already let go.
pub(crate) fn perform(screen: &mut dyn Screen, turn: u64, line: &Line, w: &Weighed, wait: Wait) -> Result<Did, Lost> {
    let (index, to) = (w.index, w.to);
    if let Some((at, how)) = w.point {
        return screen.point(turn, at, how).map(|()| Did::Done);
    }
    if !w.stroke.is_empty() {
        return screen.stroke(turn, &w.stroke).map(|()| Did::Done);
    }
    if let Some(index) = index {
        let place = Place { turn, index };
        match line.verb.as_str() {
            "clicar" => screen.click(place, Click::Once)?,
            "duplo" => screen.click(place, Click::Twice)?,
            "direito" => screen.click(place, Click::Right)?,
            "passar" => screen.hover(place)?,
            "arrastar" => match to {
                Some(to) => screen.drag(place, Place { turn, index: to })?,
                None => return Ok(Did::Missing),
            },
            "escrever" => screen.write(place, line.text.as_deref().unwrap_or(""))?,
            _ => return Ok(Did::Unknown),
        }
        return Ok(Did::Done);
    }
    match line.verb.as_str() {
        "tecla" => return keys(screen, turn, &line.target, wait),
        "rolar" => {
            let (down, times) = way(&line.target);
            screen.scroll(turn, down, times)?;
        }
        "abrir" => screen.open(&line.target)?,
        "janela" => screen.front(&line.target)?,
        _ => return Ok(Did::Unknown),
    }
    Ok(Did::Done)
}

/// "baixo 5", "cima": down or up, and how much.
fn way(said: &str) -> (bool, u32) {
    let t = plain(said);
    let digits: String = t.chars().filter(char::is_ascii_digit).take(3).collect();
    (!t.contains("cima"), digits.parse().unwrap_or(3).clamp(1, 10))
}

/// "ctrl+s", "ctrl+a ctrl+c", or one that stays down for some time, like "w 3s".
fn keys(screen: &mut dyn Screen, turn: u64, all: &str, wait: Wait) -> Result<Did, Lost> {
    let all = rx!(r"\s+\+\s*|\s*\+\s+").swap(plain(all).trim(), "+");
    let seconds = strokes::held(&all);
    let Some(presses) = strokes::parse(&strokes::bare(&all)) else {
        return Err(Lost::Broken(format!("Não conheço a tecla {all}.")));
    };
    if seconds > 0 && presses.len() > 1 {
        return Err(Lost::Broken("Só seguro uma tecla ou um atalho por vez.".to_owned()));
    }
    for (i, press) in presses.iter().enumerate() {
        if i > 0 && !wait(30) {
            break;
        }
        let names: Vec<&str> = press.iter().map(|k| k.name.as_str()).collect();
        match one(screen, turn, &names, seconds, wait) {
            // Part of it was already done, so it cannot be done again from the beginning.
            Err(Lost::Changed) if i > 0 => return Err(Lost::Broken("a tela mudou no meio dos atalhos, então parei neles".to_owned())),
            other => other?,
        }
    }
    Ok(Did::Done)
}

fn one(screen: &mut dyn Screen, turn: u64, keys: &[&str], seconds: u32, wait: Wait) -> Result<(), Lost> {
    if seconds == 0 && screen.tap(turn, keys)? {
        return Ok(());
    }
    let grip = Grip(screen);
    for key in keys {
        grip.0.hold(turn, key)?;
    }
    // In small pieces: stop lets go of the key at once.
    for _ in 0..seconds * 20 {
        if !wait(50) {
            break;
        }
    }
    Ok(())
}
