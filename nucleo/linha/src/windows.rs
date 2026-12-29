//! The screen of Windows: what each program tells to screen readers, and the rules of src/Hands.cs about using it. A thing is used
//! by what it offers. Only when it offers nothing are the mouse and the keyboard borrowed: after the person lets go of them, and
//! the mouse goes back to where it was. What talks to Windows is [`boxbox_sistema::desk`], behind [`Desk`], so that the rules are
//! tested on every system.
use crate::screen::{cannot, closed, private, secret, Hands, SECRET};
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Lost};
use boxbox_agente::strokes;
use boxbox_guarda::guard::{browser, Area, Sight, Spot};
use boxbox_guarda::text::{plain, short, words};
use boxbox_sistema::desk::{Focus, Place, Thing, Way, Window};
use std::collections::HashSet;
use std::thread::sleep;
use std::time::Duration;

const LOCKED: &str = "A tela está bloqueada, e assim eu não vejo nem mexo em nada. Desbloqueie o computador e me peça de novo.";
const GAME: &str = "Tem um jogo na frente. Em jogo eu só repito o que você me ensinar nele.";
const HIGH: &str = "Essa janela foi aberta como administrador, e o Windows não deixa o Box Box mexer nela. Não cliquei nem escrevi nada ali. Abra o programa do jeito comum, ou faça essa parte você.";
const REFUSED: &str = "O Windows não deixou usar o mouse nem o teclado nessa janela.";
const BEHIND: &str = "Não consegui trazer a janela para a frente.";
const COVERED: &str = "Tem outra janela na frente desse ponto.";
const BUSY: &str = "Você está usando o mouse ou o teclado, então eu não mexi. Peça de novo quando soltar.";
const LATE: &str = "Essa janela demorou demais para dizer o que tem nela.";
const MIXED: &str = "Outra janela entrou na frente enquanto eu escrevia.";
/// How many things of a window are listed, and how many more are only kept for the rules.
const LISTED: usize = 1200;
const KEPT: usize = 1500;
/// How long the person is waited for, in pieces of 50 ms.
const PATIENCE: u32 = 400;

const CTRL: u8 = 17;
const SHIFT: u8 = 16;
const ENTER: u8 = 13;
const BACK: u8 = 8;

/// What is asked of the system. What each one does is written in [`boxbox_sistema::desk`].
pub trait Desk {
    fn locked(&self) -> bool;
    fn game(&self) -> bool;
    fn windows(&self) -> Vec<Window>;
    fn loose(&self, process: u32, main: u64) -> Vec<u64>;
    fn front(&self) -> u64;
    fn popup(&self, id: u64) -> u64;
    fn bring(&mut self, id: u64) -> bool;
    fn above(&self, id: u64) -> bool;
    fn owner(&self, at: (i32, i32)) -> u32;
    fn read(&mut self, windows: &[u64]) -> Option<Vec<Thing>>;
    fn same(&self, at: usize) -> bool;
    fn act(&self, at: usize, way: Way) -> bool;
    fn point(&self, at: usize) -> Option<(i32, i32)>;
    fn focus(&self, at: usize) -> bool;
    fn put(&self, at: usize, text: &str) -> Option<String>;
    fn focused(&mut self) -> Option<Focus>;
    fn slide(&mut self, window: u64, down: bool, times: u32) -> bool;
    fn insert(&self, window: u64, text: &str) -> bool;
    fn calm(&self) -> bool;
    fn click(&mut self, at: (i32, i32), times: u32, right: bool) -> bool;
    fn wheel(&mut self, at: (i32, i32), down: bool, times: u32) -> bool;
    fn press(&mut self, keys: &[u8]) -> bool;
    fn letters(&mut self, text: &str) -> bool;
    fn hold(&mut self, key: u8) -> bool;
    fn release(&mut self);
    fn rest(&mut self, ms: u64) {
        sleep(Duration::from_millis(ms));
    }
}

/// Each one is the one of the same name.
#[cfg(windows)]
macro_rules! same {
    ($(fn $f:ident(&self $(, $a:ident: $t:ty)*) $(-> $r:ty)?;)* | $(mut fn $g:ident(&mut self $(, $b:ident: $u:ty)*) $(-> $s:ty)?;)*) => {
        impl Desk for boxbox_sistema::desk::Desk {
            $(fn $f(&self $(, $a: $t)*) $(-> $r)? { boxbox_sistema::desk::Desk::$f(self $(, $a)*) })*
            $(fn $g(&mut self $(, $b: $u)*) $(-> $s)? { boxbox_sistema::desk::Desk::$g(self $(, $b)*) })*
        }
    };
}

#[cfg(windows)]
same! {
    fn locked(&self) -> bool;
    fn game(&self) -> bool;
    fn windows(&self) -> Vec<Window>;
    fn loose(&self, process: u32, main: u64) -> Vec<u64>;
    fn front(&self) -> u64;
    fn popup(&self, id: u64) -> u64;
    fn above(&self, id: u64) -> bool;
    fn owner(&self, at: (i32, i32)) -> u32;
    fn same(&self, at: usize) -> bool;
    fn act(&self, at: usize, way: Way) -> bool;
    fn point(&self, at: usize) -> Option<(i32, i32)>;
    fn focus(&self, at: usize) -> bool;
    fn put(&self, at: usize, text: &str) -> Option<String>;
    fn insert(&self, window: u64, text: &str) -> bool;
    fn calm(&self) -> bool;
    |
    mut fn bring(&mut self, id: u64) -> bool;
    mut fn read(&mut self, windows: &[u64]) -> Option<Vec<Thing>>;
    mut fn focused(&mut self) -> Option<Focus>;
    mut fn slide(&mut self, window: u64, down: bool, times: u32) -> bool;
    mut fn click(&mut self, at: (i32, i32), times: u32, right: bool) -> bool;
    mut fn wheel(&mut self, at: (i32, i32), down: bool, times: u32) -> bool;
    mut fn press(&mut self, keys: &[u8]) -> bool;
    mut fn letters(&mut self, text: &str) -> bool;
    mut fn hold(&mut self, key: u8) -> bool;
    mut fn release(&mut self);
}

fn area(p: Place) -> Area {
    Area { x: p.x, y: p.y, w: p.w, h: p.h }
}

fn frame(app: &str) -> bool {
    app == "ApplicationFrameHost"
}

/// Two windows of the same program, also when each one has its own file: "studio" and "studio64". `Hands.Kin`.
fn kin(a: &str, b: &str) -> bool {
    if frame(a) || frame(b) {
        return false;
    }
    let (a, b) = (plain(a), plain(b));
    !a.is_empty() && !b.is_empty() && (a == b || a.len().min(b.len()) >= 4 && (a.starts_with(&b) || b.starts_with(&a)))
}

/// `Hands.kinds`.
fn kind(t: &Thing) -> Option<&'static str> {
    Some(match t.kind {
        50000 | 50031 => "botão",
        50004 => "campo",
        // A document that takes text. One that is only to read is what is written in it.
        50030 if t.value.is_some() && !t.fixed => "campo",
        50005 => "link",
        50002 => "caixa",
        50013 => "opção",
        50003 => "lista",
        50007 | 50029 | 50024 => "item",
        50011 => "menu",
        50019 => "aba",
        50015 => "controle",
        50020 => "texto",
        _ => return None,
    })
}

/// What is said about it. `Hands.Read`.
fn spot(t: &Thing) -> Option<Spot> {
    let kind = kind(t)?;
    let name = if t.name.is_empty() { &t.help } else { &t.name };
    if kind == "texto" && name.trim().is_empty() {
        return None;
    }
    let secret = t.secret && kind != "texto";
    let value = t.value.clone().filter(|_| !secret && matches!(kind, "campo" | "lista" | "controle")).unwrap_or_default();
    let mark = match (t.on.filter(|_| matches!(kind, "caixa" | "botão")), t.chosen, t.unfolded) {
        (Some(true), ..) => Some("marcada"),
        (Some(false), ..) => Some("desmarcada"),
        (_, Some(true), _) => Some("selecionado"),
        (.., Some(true)) => Some("aberto"),
        _ => None,
    };
    Some(Spot { kind: kind.to_owned(), name: name.clone(), value, secret, off: t.off, mark: mark.map(str::to_owned), place: area(t.place) })
}

/// The field where a browser has the address of the page.
fn address(s: &Spot) -> bool {
    s.kind == "campo" && !s.value.is_empty() && words(&s.name).iter().any(|w| w.starts_with("enderec") || matches!(w.as_str(), "address" | "url" | "location"))
}

/// Some programs mix the letters up when they come too fast: the right amount of them arrives, but not the right ones.
/// `Hands.Garbled`.
fn garbled(was: &str, now: &str, text: &str) -> bool {
    let flat = |s: &str| s.replace("\r\n", "\n").replace('\r', "\n");
    let (was, now, text) = (flat(was), flat(now), flat(text));
    let of = |s: &str| s.chars().collect::<Vec<char>>();
    let (w, n, t) = (of(&was), of(&now), of(&text));
    if t.len() < 4 || n.len() != w.len() + t.len() || now.contains(&text) {
        return false;
    }
    let at = w.iter().zip(&n).take_while(|(a, b)| a == b).count();
    let low = |c: &char| c.to_lowercase().next();
    let bad = t.iter().zip(&n[at..]).filter(|(a, b)| low(a) != low(b)).count();
    bad * 5 > t.len()
}

/// In pieces of about this many units of the keyboard, that never cut a letter in two.
fn pieces(text: &str, many: usize) -> Vec<String> {
    let (mut l, mut size) = (vec![String::new()], 0);
    for c in text.chars() {
        if size > 0 && size + c.len_utf16() > many {
            l.push(String::new());
            size = 0;
        }
        size += c.len_utf16();
        if let Some(last) = l.last_mut() {
            last.push(c);
        }
    }
    l.retain(|p| !p.is_empty());
    l
}

pub struct Windows<D: Desk> {
    desk: D,
    stop: Stop,
    /// The window that is worked in.
    at: Option<Window>,
    /// Every window that was already open in some look: a new one of the same program is where the work goes on.
    met: HashSet<u64>,
    /// What the last look read, and which of it each thing of the list is.
    things: Vec<Thing>,
    list: Vec<usize>,
    /// Windows where the text is all ours.
    papers: HashSet<u64>,
}

#[cfg(windows)]
impl Windows<boxbox_sistema::desk::Desk> {
    pub fn new(stop: &Stop) -> Self {
        Windows::over(boxbox_sistema::desk::Desk::new(), stop)
    }
}

impl<D: Desk> Windows<D> {
    pub fn over(desk: D, stop: &Stop) -> Windows<D> {
        Windows { desk, stop: stop.clone(), at: None, met: HashSet::new(), things: Vec::new(), list: Vec::new(), papers: HashSet::new() }
    }

    /// Which window is looked at: the one that is worked in, what it opened, or the one in front when there is none yet.
    fn choose(&mut self, all: &[Window]) -> Option<Window> {
        let by = |id: u64| all.iter().find(|w| w.id == id);
        let born = self.at.as_ref().filter(|_| !self.met.is_empty()).and_then(|t| {
            all.iter().find(|w| !self.met.contains(&w.id) && w.id != t.id && !w.small && kin(&w.app, &t.app))
        });
        let target = born.map(|w| w.id).or_else(|| self.at.as_ref().map(|t| t.id));
        self.met.extend(all.iter().map(|w| w.id));
        let (front, now) = (by(self.desk.front()), target.and_then(by));
        let chosen = match (front, now) {
            (Some(f), Some(t)) if f.id == t.id || f.process == t.process && !frame(&f.app) => Some(f),
            (_, Some(t)) if !frame(&t.app) => by(self.desk.popup(t.id)).or(Some(t)),
            (_, Some(t)) => Some(t),
            (f, None) => f.or_else(|| all.iter().find(|w| !w.small)),
        };
        chosen.cloned()
    }

    /// One step on the window that was looked at. When the person is working in another one, it comes back to the front after.
    fn work(&mut self, act: impl FnOnce(&mut Self, &Window) -> Result<(), Lost>) -> Result<(), Lost> {
        let t = self.at.clone().ok_or(Lost::Changed)?;
        if self.desk.above(t.id) {
            return Err(cannot(HIGH));
        }
        let front = self.desk.front();
        let theirs = front != t.id && self.desk.windows().iter().any(|w| w.id == front && w.process != t.process);
        let done = act(self, &t);
        if theirs && self.desk.front() == t.id {
            self.desk.rest(60);
            self.desk.bring(front);
        }
        done
    }

    /// Waits for the person to let go, and brings the window to the front.
    fn ready(&mut self, t: &Window) -> Result<(), Lost> {
        let mut waited = 0;
        while !self.desk.calm() {
            waited += 1;
            if waited > PATIENCE || self.stop.pressed() {
                return Err(cannot(BUSY));
            }
            self.desk.rest(50);
        }
        if self.desk.bring(t.id) { Ok(()) } else { Err(cannot(BEHIND)) }
    }

    /// The mouse, at a point of this window and of no other.
    fn mouse(&mut self, t: &Window, at: (i32, i32), times: u32, right: bool) -> Result<(), Lost> {
        self.ready(t)?;
        if self.desk.owner(at) != t.process {
            return Err(cannot(COVERED));
        }
        if self.desk.click(at, times, right) { Ok(()) } else { Err(cannot(REFUSED)) }
    }

    /// Uses the thing through what it offers; the mouse only when it offers nothing.
    fn on(&mut self, t: &Window, i: usize, how: Click) -> Result<(), Lost> {
        let x = &self.things[i];
        let way = match (how, x.unfolded) {
            (Click::Twice | Click::Right, _) => None,
            _ if x.press => Some(Way::Press),
            _ if x.on.is_some() => Some(Way::Turn),
            _ if x.chosen.is_some() && kind(x) != Some("item") => Some(Way::Choose),
            (_, Some(open)) => Some(if open { Way::Fold } else { Way::Unfold }),
            _ => None,
        };
        if way.is_some_and(|w| self.desk.act(i, w)) {
            return Ok(());
        }
        let at = self.desk.point(i).ok_or(Lost::Changed)?;
        self.mouse(t, at, if how == Click::Twice { 2 } else { 1 }, how == Click::Right)
    }

    /// The thing of the list that has this number, if it is still what it was.
    fn thing(&self, at: usize) -> Result<usize, Lost> {
        self.list.get(at).copied().filter(|i| self.desk.same(*i)).ok_or(Lost::Changed)
    }

    fn fill(&mut self, t: &Window, i: usize, text: &str) -> Result<(), Lost> {
        let (x, web) = (self.things[i].clone(), browser(&t.app));
        let paper = x.kind == 50030 || x.kind == 50004 && plain(&t.app) == "notepad";
        let theirs = paper && !web && !self.papers.contains(&t.id) && x.value.as_ref().is_some_and(|v| !v.trim().is_empty());
        if theirs {
            // What the person wrote stays: ours goes after it.
            self.ready(t)?;
            self.desk.focus(i);
            self.unseen()?;
            self.keys(&[CTRL, 35])?;
            self.desk.rest(20);
            return self.write_here(t, &format!("\n{text}"));
        }
        self.papers.insert(t.id);
        if !web && !text.contains('\n') && x.value.is_some() && !x.fixed && self.desk.put(i, text).is_some_and(|now| now == text) {
            self.desk.focus(i);
            return Ok(());
        }
        self.ready(t)?;
        if !self.desk.focus(i) {
            self.on(t, i, Click::Once)?;
            self.desk.rest(40);
        }
        self.unseen()?;
        self.keys(&[CTRL, b'A'])?;
        self.desk.rest(60);
        if text.is_empty() {
            return self.keys(&[46]);
        }
        self.write_here(t, text)
    }

    /// The keyboard is not in a password. When that cannot be known, it is taken as one.
    fn unseen(&mut self) -> Result<(), Lost> {
        if self.desk.focused().is_none_or(|f| f.secret) { Err(cannot(SECRET)) } else { Ok(()) }
    }

    fn keys(&mut self, keys: &[u8]) -> Result<(), Lost> {
        if self.desk.press(keys) { Ok(()) } else { Err(cannot(REFUSED)) }
    }

    /// Where the cursor is. `Hands.Type`.
    fn write_here(&mut self, t: &Window, text: &str) -> Result<(), Lost> {
        self.ready(t)?;
        if self.desk.insert(t.id, text) {
            return Ok(());
        }
        let was = self.desk.focused().and_then(|f| f.value);
        self.type_out(t, text, 8, 12)?;
        let Some(was) = was else { return Ok(()) };
        self.desk.rest(60);
        let bad = |me: &mut Self| me.desk.focused().and_then(|f| f.value).is_some_and(|now| garbled(&was, &now, text));
        if !bad(self) {
            return Ok(());
        }
        for i in 1..=text.chars().filter(|c| *c != '\r').count() {
            self.keys(&[BACK])?;
            if i % 20 == 0 {
                self.desk.rest(20);
            }
        }
        self.desk.rest(150);
        if self.desk.focused().and_then(|f| f.value).as_ref() == Some(&was) {
            self.type_out(t, text, 1, 25)?;
            self.desk.rest(150);
            if !bad(self) {
                return Ok(());
            }
        }
        Err(cannot("O programa embaralhou as letras do que eu escrevi. Confira esse texto."))
    }

    /// In pieces: when the person starts typing or another window comes, it waits instead of mixing the two. A new line is
    /// Shift+Enter, which does not send a message.
    fn type_out(&mut self, t: &Window, text: &str, many: usize, rest: u64) -> Result<(), Lost> {
        for (i, line) in text.replace('\r', "").split('\n').enumerate() {
            if i > 0 {
                self.ready(t)?;
                self.keys(&[SHIFT, ENTER])?;
            }
            for p in pieces(line, many) {
                if self.stop.pressed() {
                    return Err(cannot("Parei no meio do texto."));
                }
                self.ready(t)?;
                if !self.desk.letters(&p) {
                    return Err(cannot(if self.desk.front() == t.id { REFUSED } else { MIXED }));
                }
                self.desk.rest(rest);
            }
        }
        Ok(())
    }

    /// Before a key goes down: what goes in a password is only of the person. To leave it is fine.
    fn typing(&mut self, t: &Window, codes: &[u8]) -> Result<(), Lost> {
        self.ready(t)?;
        let leaves = codes.iter().all(|k| matches!(k, 9 | 16 | 27));
        if !leaves && self.desk.focused().is_some_and(|f| f.secret) { Err(cannot(SECRET)) } else { Ok(()) }
    }
}

fn code(name: &str) -> Result<u8, Lost> {
    strokes::code(name).ok_or_else(|| cannot(format!("Não conheço a tecla {}.", short(name, 20))))
}

impl<D: Desk> Hands for Windows<D> {
    fn look(&mut self, request: &str) -> Result<Sight, String> {
        self.things.clear();
        self.list.clear();
        if self.desk.locked() {
            return Ok(closed(LOCKED.to_owned()));
        }
        if self.desk.game() {
            return Ok(closed(GAME.to_owned()));
        }
        let all = self.desk.windows();
        self.at = self.choose(&all);
        let Some(w) = self.at.clone() else {
            return Ok(Sight { app: "Windows".to_owned(), title: "Área de trabalho".to_owned(), ..Sight::default() });
        };
        if let Some(why) = private(&w.app, &w.title, "", request) {
            return Ok(closed(why));
        }
        let mut s = Sight { app: w.app.clone(), title: w.title.clone(), window: w.id, place: area(w.place), ..Sight::default() };
        let beside = all.iter().filter(|x| x.id != w.id && private(&x.app, &x.title, "", request).is_none());
        s.others = beside.take(8).map(|x| short(&x.title, 60)).collect();
        // What is open over it comes first.
        let mut roots = self.desk.loose(w.process, w.id);
        roots.push(w.id);
        self.things = self.desk.read(&roots).ok_or(LATE)?;
        let mut last = None;
        for (i, t) in self.things.iter().enumerate() {
            let Some(x) = spot(t) else { continue };
            let text = x.kind == "texto";
            if text && s.texts.len() < KEPT {
                s.texts.push(x.name.replace('\n', " "));
            }
            if text && last.as_ref() == Some(&x.name) {
                continue;
            }
            last = Some(x.name.clone());
            if s.address.is_empty() && address(&x) && browser(&w.app) {
                s.address.clone_from(&x.value);
            }
            if t.focus && s.focus.is_none() {
                s.focus = Some(x.clone());
            }
            if !t.away && x.place.w > 1 && x.place.h > 1 && s.spots.len() < LISTED {
                self.list.push(i);
                s.spots.push(x);
            } else if s.rest.len() < KEPT && !text {
                s.rest.push(x);
            }
        }
        if let Some(why) = private(&w.app, &w.title, &s.address, request) {
            self.things.clear();
            self.list.clear();
            return Ok(closed(why));
        }
        Ok(s)
    }

    fn click(&mut self, at: usize, how: Click) -> Result<(), Lost> {
        self.work(|me, t| {
            let i = me.thing(at)?;
            me.on(t, i, how)
        })
    }

    fn write(&mut self, at: usize, text: &str) -> Result<(), Lost> {
        self.work(|me, t| {
            let i = me.thing(at)?;
            let x = &me.things[i];
            if x.secret || secret(if x.name.is_empty() { &x.help } else { &x.name }) {
                return Err(cannot(SECRET));
            }
            if kind(x) != Some("campo") {
                return Err(cannot("isso não é um campo de texto"));
            }
            me.fill(t, i, text)
        })
    }

    fn point(&mut self, at: (i32, i32), how: Click) -> Result<(), Lost> {
        self.work(|me, t| me.mouse(t, at, if how == Click::Twice { 2 } else { 1 }, how == Click::Right))
    }

    fn tap(&mut self, keys: &[&str]) -> Result<(), Lost> {
        let codes = keys.iter().map(|k| code(k)).collect::<Result<Vec<u8>, Lost>>()?;
        self.work(|me, t| {
            me.typing(t, &codes)?;
            me.keys(&codes)?;
            me.desk.rest(30);
            Ok(())
        })
    }

    fn hold(&mut self, key: &str) -> Result<(), Lost> {
        let k = code(key)?;
        // The window stays in front while the key is down.
        let t = self.at.clone().ok_or(Lost::Changed)?;
        if self.desk.above(t.id) {
            return Err(cannot(HIGH));
        }
        self.typing(&t, &[k])?;
        if self.desk.hold(k) { Ok(()) } else { Err(cannot(REFUSED)) }
    }

    fn release(&mut self) {
        self.desk.release();
    }

    fn scroll(&mut self, down: bool, times: u32) -> Result<(), Lost> {
        let times = times.clamp(1, 10);
        self.work(|me, t| {
            if me.desk.front() != t.id && me.desk.slide(t.id, down, times) {
                return Ok(());
            }
            me.ready(t)?;
            let at = (t.place.x + t.place.w / 2, t.place.y + t.place.h / 2);
            if me.desk.owner(at) != t.process {
                return Err(cannot("A janela está coberta por outra."));
            }
            if me.desk.wheel(at, down, times) { Ok(()) } else { Err(cannot(REFUSED)) }
        })
    }

    fn open(&mut self, what: &str) -> Result<(), Lost> {
        Err(cannot(format!("abrir {} eu ainda não sei por aqui no Windows. Se já estiver aberto, use: janela <parte do título>", short(what, 60))))
    }

    fn front(&mut self, title: &str) -> Result<(), Lost> {
        let want = plain(title).trim().to_owned();
        let mut all = self.desk.windows();
        all.retain(|w| private(&w.app, &w.title, "", "").is_none());
        let by = |is: &dyn Fn(&Window) -> bool| all.iter().find(|w| !want.is_empty() && is(w));
        let found = by(&|w| plain(&w.title).trim() == want).or_else(|| by(&|w| plain(&w.title).contains(&want))).or_else(|| by(&|w| plain(&w.app) == want));
        let Some(w) = found.cloned() else {
            let names: Vec<String> = all.iter().take(8).map(|w| short(&w.title, 60)).collect();
            return Err(cannot(format!("não achei uma janela com “{}”. Abertas: {}", short(title, 60), names.join("; "))));
        };
        self.ready(&w)?;
        self.met.extend(all.iter().map(|w| w.id));
        self.at = Some(w);
        Ok(())
    }

    fn installed(&self) -> (Vec<String>, Option<String>) {
        (Vec::new(), None)
    }
}

#[cfg(test)]
#[path = "windows/tests.rs"]
mod tests;
