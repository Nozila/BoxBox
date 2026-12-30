//! What the accessibility of Linux does not give and the X server does: the mouse for dragging, the picture of a window and what
//! was copied. Spoken straight over its socket, so no other program or library is needed. The numbers are the ones of the X11
//! protocol and of its extensions XTEST, XFIXES and RANDR (xorgproto: Xproto.h, xtestproto.h, xfixesproto.h, randrproto.h).
use super::wire::{four, open, two, Pipe, Wire};
use crate::picture::Picture;
use boxbox_guarda::guard::Area;
use std::collections::{HashMap, VecDeque};
use std::path::{Path, PathBuf};
use std::thread::sleep;
use std::time::{Duration, Instant};

/// How long one answer may take, and how big it may be.
const LATE: Duration = Duration::from_secs(8);
const BIGGEST: usize = 128 << 20;
/// The largest text that is read from the clipboard.
const LONGEST: usize = 4 << 20;

const PRESS: u8 = 4;
const RELEASE: u8 = 5;
const MOVE: u8 = 6;
/// The buttons of the mouse in the state that the server tells.
const BUTTONS: u16 = 0x1F00;

type Said<T> = Result<T, String>;

pub(crate) struct X {
    pipe: Pipe,
    serial: u16,
    root: u32,
    screen: usize,
    /// The size of the whole screen.
    room: (i32, i32),
    /// The first number that is ours to give to a window.
    base: u32,
    /// The first byte of a point is the largest one.
    big: bool,
    /// How many bits a point takes, by its depth.
    formats: Vec<(u8, u8)>,
    /// Where red, green and blue are, by the kind of screen.
    masks: Vec<(u32, [u32; 3])>,
    atoms: HashMap<String, u32>,
    /// The number of XTEST.
    test: Option<u8>,
    /// Our own window, that never shows. It exists since the clipboard is watched, and this is the number of its news.
    watch: Option<u8>,
    clips: u64,
    news: VecDeque<Vec<u8>>,
    /// Something that has no answer was refused.
    bad: bool,
}

/// "whatever:1.0", without a computer before it: the number of the screen that is here.
fn number(display: &str) -> Option<(u32, usize)> {
    let (host, rest) = display.rsplit_once(':')?;
    let (n, screen) = rest.split_once('.').unwrap_or((rest, "0"));
    matches!(host, "" | "unix" | "unix/").then(|| Some((n.parse().ok()?, screen.parse().ok()?)))?
}

/// The keys of the file .Xauthority for this screen, the ones of this computer first.
fn cookies(file: &[u8], display: u32, name: &str) -> Vec<Vec<u8>> {
    let (mut l, mut at) = (Vec::new(), 0);
    let big = |at: usize| file.get(at..at + 2).map(|b| usize::from(u16::from_be_bytes([b[0], b[1]])));
    while let Some(family) = big(at) {
        at += 2;
        let mut parts: [&[u8]; 4] = [&[]; 4];
        for part in &mut parts {
            let Some(b) = big(at).and_then(|n| file.get(at + 2..at + 2 + n)) else { return sorted(l) };
            *part = b;
            at += 2 + b.len();
        }
        let [host, number, kind, data] = parts;
        if kind == b"MIT-MAGIC-COOKIE-1" && (number.is_empty() || number == display.to_string().as_bytes()) {
            let own = family == 0xFFFF || family == 256 && host == name.as_bytes();
            l.push((!own, data.to_vec()));
        }
    }
    sorted(l)
}

fn sorted(mut l: Vec<(bool, Vec<u8>)>) -> Vec<Vec<u8>> {
    l.sort_by_key(|x| x.0);
    l.into_iter().map(|x| x.1).collect()
}

fn words(all: &[u32]) -> Vec<u8> {
    all.iter().flat_map(|n| n.to_le_bytes()).collect()
}

fn sign(b: &[u8], at: usize) -> i32 {
    i32::from(two(b, at) as i16)
}

fn short(n: i32) -> [u8; 2] {
    (n.clamp(i32::from(i16::MIN), i32::from(i16::MAX)) as i16).to_le_bytes()
}

fn padded(n: usize) -> usize {
    n.div_ceil(4) * 4
}

/// How much of each color a point has, from 0 to 255.
fn color(point: u32, mask: u32) -> u8 {
    let low = mask.trailing_zeros().min(31);
    let much = u64::from((point & mask) >> low) * 255;
    much.checked_div(u64::from(mask >> low)).unwrap_or(0) as u8
}

impl X {
    /// The screen of the person.
    pub(crate) fn connect() -> Said<X> {
        let says = |name: &str| std::env::var_os(name).filter(|v| !v.is_empty());
        let display = says("DISPLAY").unwrap_or_default().to_string_lossy().into_owned();
        let (n, screen) = number(&display).ok_or("a tela não é deste computador")?;
        let home = || Some(PathBuf::from(says("HOME")?).join(".Xauthority"));
        let file = says("XAUTHORITY").map(PathBuf::from).or_else(home).and_then(|f| std::fs::read(f).ok()).unwrap_or_default();
        let name = std::fs::read_to_string("/proc/sys/kernel/hostname").unwrap_or_default();
        let mut keys = cookies(&file, n, name.trim());
        // A screen that asks for no key.
        keys.push(Vec::new());
        let mut last = String::new();
        for key in keys {
            let line = open(Path::new(&format!("/tmp/.X11-unix/X{n}"))).map_err(|e| format!("a tela não atendeu: {e}"))?;
            match X::begin(line, &key, screen) {
                Ok(x) => return Ok(x),
                Err(why) => last = why,
            }
        }
        Err(last)
    }

    pub(crate) fn begin(line: Box<dyn Wire>, key: &[u8], screen: usize) -> Said<X> {
        let (mut pipe, until) = (Pipe::new(line), Instant::now() + LATE);
        let kind: &[u8] = if key.is_empty() { b"" } else { b"MIT-MAGIC-COOKIE-1" };
        let mut hello = vec![b'l', 0, 11, 0, 0, 0];
        hello.extend((kind.len() as u16).to_le_bytes());
        hello.extend((key.len() as u16).to_le_bytes());
        hello.extend([0, 0]);
        for part in [kind, key] {
            hello.extend_from_slice(part);
            hello.resize(padded(hello.len()), 0);
        }
        pipe.send(&hello)?;
        let late = || "a tela não respondeu".to_owned();
        if !pipe.wait(8, until)? {
            return Err(late());
        }
        let size = 8 + 4 * usize::from(two(pipe.had(), 6));
        if !pipe.wait(size, until)? {
            return Err(late());
        }
        let b = pipe.take(size);
        if b[0] != 1 {
            return Err("a tela recusou a ligação".to_owned());
        }
        X::read(pipe, &b, screen).ok_or_else(|| "a tela respondeu de um jeito que eu não entendi".to_owned())
    }

    /// What the server says of itself: the formats of the pictures, then each screen with its depths and kinds.
    fn read(pipe: Pipe, b: &[u8], screen: usize) -> Option<X> {
        let (roots, many) = (usize::from(*b.get(28)?), usize::from(*b.get(29)?));
        let mut at = 40 + padded(usize::from(two(b, 24)));
        let formats = (0..many).filter_map(|i| Some((*b.get(at + 8 * i)?, *b.get(at + 8 * i + 1)?))).collect();
        at += 8 * many;
        let (mut masks, mut own) = (Vec::new(), None);
        for i in 0..roots {
            let depths = *b.get(at + 39)?;
            if i == screen {
                own = Some((four(b, at), (i32::from(two(b, at + 20)), i32::from(two(b, at + 22)))));
            }
            at += 40;
            for _ in 0..depths {
                let kinds = usize::from(two(b, at + 2));
                at += 8;
                for _ in 0..kinds {
                    b.get(at..at + 24)?;
                    masks.push((four(b, at), [four(b, at + 8), four(b, at + 12), four(b, at + 16)]));
                    at += 24;
                }
            }
        }
        let (root, room) = own?;
        let (base, big) = (four(b, 12), b[30] == 1);
        let (atoms, news) = (HashMap::new(), VecDeque::new());
        Some(X { pipe, serial: 0, root, screen, room, base, big, formats, masks, atoms, test: None, watch: None, clips: 0, news, bad: false })
    }

    // ---- questions and answers

    fn tell(&mut self, what: u8, data: u8, body: &[u8]) -> Said<()> {
        let size = (body.len() + 4).div_ceil(4);
        let mut b = vec![what, data];
        b.extend(u16::try_from(size).map_err(|_| "pedido grande demais")?.to_le_bytes());
        b.extend_from_slice(body);
        b.resize(size * 4, 0);
        self.serial = self.serial.wrapping_add(1);
        self.pipe.send(&b)
    }

    fn ask(&mut self, what: u8, data: u8, body: &[u8]) -> Said<Vec<u8>> {
        self.tell(what, data, body)?;
        let until = Instant::now() + LATE;
        loop {
            let b = self.next(until)?;
            let own = two(&b, 2) == self.serial;
            match b[0] {
                0 if own => return Err(format!("a tela recusou um pedido ({})", b[1])),
                0 => self.bad = true,
                1 if own => return Ok(b),
                1 => {}
                n if Some(n & 0x7F) == self.watch => self.clips += 1,
                _ => self.news.push_back(b),
            }
        }
    }

    /// One whole answer, error or piece of news.
    fn next(&mut self, until: Instant) -> Said<Vec<u8>> {
        let late = || Err("a tela demorou demais para responder".to_owned());
        if !self.pipe.wait(32, until)? {
            return late();
        }
        let had = self.pipe.had();
        // Only an answer, and the news of the newer extensions, go on after the first 32 bytes.
        let more = if had[0] == 1 || had[0] & 0x7F == 35 { four(had, 4) as usize * 4 } else { 0 };
        if more > BIGGEST {
            return Err("a resposta da tela é grande demais".to_owned());
        }
        if self.pipe.wait(32 + more, until)? { Ok(self.pipe.take(32 + more)) } else { late() }
    }

    /// Everything that was told before has been done, or this says that something was refused.
    fn sync(&mut self) -> Said<()> {
        self.ask(43, 0, &[])?;
        if std::mem::take(&mut self.bad) { Err("a tela recusou um pedido".to_owned()) } else { Ok(()) }
    }

    fn named(name: &str) -> Vec<u8> {
        [&(name.len() as u16).to_le_bytes()[..], &[0, 0], name.as_bytes()].concat()
    }

    fn atom(&mut self, name: &str) -> Said<u32> {
        if let Some(n) = self.atoms.get(name) {
            return Ok(*n);
        }
        let n = four(&self.ask(16, 0, &X::named(name))?, 8);
        self.atoms.insert(name.to_owned(), n);
        Ok(n)
    }

    /// The number of an extension and the one of its first news, None when the server does not have it.
    fn extension(&mut self, name: &str) -> Said<Option<(u8, u8)>> {
        let r = self.ask(98, 0, &X::named(name))?;
        Ok((r[8] != 0).then_some((r[9], r[10])))
    }

    /// The kind of a property and what is in it, empty when it is not there.
    fn property(&mut self, window: u32, name: u32, erase: bool) -> Said<(u32, Vec<u8>)> {
        let r = self.ask(20, u8::from(erase), &words(&[window, name, 0, 0, (LONGEST / 4) as u32]))?;
        let size = four(&r, 16) as usize * usize::from(r[1] / 8);
        Ok((four(&r, 8), r.get(32..32 + size).unwrap_or_default().to_vec()))
    }

    // ---- the windows

    /// The window in front, as the desktop says it.
    pub(crate) fn active(&mut self) -> Said<u32> {
        let name = self.atom("_NET_ACTIVE_WINDOW")?;
        let window = four(&self.property(self.root, name, false)?.1, 0);
        if window == 0 { Err("este ambiente gráfico não diz qual é a janela da frente".to_owned()) } else { Ok(window) }
    }

    pub(crate) fn title(&mut self, window: u32) -> Said<String> {
        for name in ["_NET_WM_NAME", "WM_NAME"] {
            let atom = self.atom(name)?;
            let text = self.property(window, atom, false)?.1;
            if !text.is_empty() {
                return Ok(String::from_utf8_lossy(&text).trim().to_owned());
            }
        }
        Ok(String::new())
    }

    /// The names of its program, as the desktop knows it.
    pub(crate) fn class(&mut self, window: u32) -> Said<Vec<String>> {
        let name = self.atom("WM_CLASS")?;
        let all = self.property(window, name, false)?.1;
        Ok(all.split(|b| *b == 0).filter(|n| !n.is_empty()).map(|n| String::from_utf8_lossy(n).into_owned()).collect())
    }

    /// The windows of the programs, as the desktop lists them.
    pub(crate) fn windows(&mut self) -> Said<Vec<u32>> {
        let name = self.atom("_NET_CLIENT_LIST")?;
        let all = self.property(self.root, name, false)?.1;
        Ok((0..all.len() / 4).map(|i| four(&all, 4 * i)).collect())
    }

    /// Is this where the window is, as its own program says? Some count the frame and the shadow around it, and some do not.
    pub(crate) fn fits(&mut self, window: u32, said: Area) -> Said<bool> {
        let (own, top) = (self.area(window)?, self.top(window)?);
        let frame = self.area(top)?;
        let shadow = self.atom("_GTK_FRAME_EXTENTS")?;
        let shadow = self.property(window, shadow, false)?.1;
        let side = |i: usize| i32::try_from(four(&shadow, 4 * i)).unwrap_or(0).min(200) + 8;
        let within = |low: i32, n: i32, high: i32| low <= n && n <= high;
        let (right, bottom) = (said.x + said.w, said.y + said.h);
        Ok(within(own.x.min(frame.x) - 8, said.x, own.x + side(0))
            && within(own.x + own.w - side(1), right, (own.x + own.w).max(frame.x + frame.w) + 8)
            && within(own.y.min(frame.y) - 8, said.y, own.y + side(2))
            && within(own.y + own.h - side(3), bottom, (own.y + own.h).max(frame.y + frame.h) + 8))
    }

    /// Who holds this window, and what it holds, the one at the bottom first.
    fn tree(&mut self, window: u32) -> Said<(u32, Vec<u32>)> {
        let r = self.ask(15, 0, &words(&[window]))?;
        let many = usize::from(two(&r, 16));
        Ok((four(&r, 12), (0..many).map(|i| four(&r, 32 + 4 * i)).collect()))
    }

    /// The frame that the desktop put around a window, or the window itself.
    pub(crate) fn top(&mut self, mut window: u32) -> Said<u32> {
        for _ in 0..32 {
            let parent = self.tree(window)?.0;
            if parent == self.root || parent == 0 {
                return Ok(window);
            }
            window = parent;
        }
        Err("não entendi as janelas desta tela".to_owned())
    }

    /// Where a window is on the screen.
    pub(crate) fn area(&mut self, window: u32) -> Said<Area> {
        let size = self.ask(14, 0, &words(&[window]))?;
        let at = self.ask(40, 0, &words(&[window, self.root, 0]))?;
        Ok(Area { x: sign(&at, 12), y: sign(&at, 14), w: i32::from(two(&size, 16)), h: i32::from(two(&size, 18)) })
    }

    /// It shows, and it is not one of those that only take clicks.
    fn shows(&mut self, window: u32) -> Said<bool> {
        let r = self.ask(3, 0, &words(&[window]))?;
        Ok(r[26] == 2 && two(&r, 12) != 2)
    }

    /// The icon that some programs draw under the mouse while something is dragged.
    fn carried(&mut self, window: u32) -> Said<bool> {
        let (kind, drag) = (self.atom("_NET_WM_WINDOW_TYPE")?, self.atom("_NET_WM_WINDOW_TYPE_DND")?);
        let all = self.property(window, kind, false)?.1;
        Ok((0..all.len() / 4).any(|i| four(&all, 4 * i) == drag))
    }

    /// At this point of the screen, this is the window that gets the click, or the thing that is dragged there.
    pub(crate) fn on_top(&mut self, top: u32, (x, y): (i32, i32)) -> Said<bool> {
        let point = [words(&[self.root, self.root]), short(x).to_vec(), short(y).to_vec()].concat();
        let hit = four(&self.ask(40, 0, &point)?, 8);
        if hit == top || hit == 0 || !self.carried(hit)? {
            return Ok(hit == top);
        }
        let all = self.tree(self.root)?.1;
        for window in all.into_iter().rev().skip_while(|w| *w != hit).skip(1) {
            let a = self.area(window)?;
            let inside = x >= a.x && y >= a.y && x < a.x + a.w && y < a.y + a.h;
            if inside && self.shows(window)? && !self.carried(window)? {
                return Ok(window == top);
            }
        }
        Ok(false)
    }

    /// Something else is drawn over it. With a compositor each window is kept whole, and this does not matter.
    fn covered(&mut self, window: u32) -> Said<bool> {
        let name = self.atom(&format!("_NET_WM_CM_S{}", self.screen))?;
        if four(&self.ask(23, 0, &words(&[name]))?, 8) != 0 {
            return Ok(false);
        }
        let (top, own) = (self.top(window)?, self.area(window)?);
        let all = self.tree(self.root)?.1;
        for other in all.into_iter().rev().take_while(|w| *w != top) {
            let a = self.area(other)?;
            let meets = a.x < own.x + own.w && own.x < a.x + a.w && a.y < own.y + own.h && own.y < a.y + a.h;
            if meets && self.shows(other)? {
                return Ok(true);
            }
        }
        Ok(false)
    }

    /// The part of a window that is inside the screen: what a picture of it shows.
    pub(crate) fn part(&mut self, window: u32) -> Said<Area> {
        let a = self.area(window)?;
        let (x, y) = (a.x.max(0), a.y.max(0));
        let (w, h) = ((a.x + a.w).min(self.room.0) - x, (a.y + a.h).min(self.room.1) - y);
        if w < 8 || h < 8 { Err("a janela está fora da tela".to_owned()) } else { Ok(Area { x, y, w, h }) }
    }

    /// Only this window, and only when nothing of another one would come with it.
    pub(crate) fn shot(&mut self, window: u32) -> Said<Picture> {
        if self.covered(window)? {
            return Err("há outra janela por cima, e ela sairia na imagem".to_owned());
        }
        let a = self.area(window)?;
        let Area { x: left, y: top, w, h } = self.part(window)?;
        let body = [words(&[window]), short(left - a.x).to_vec(), short(top - a.y).to_vec(), short(w).to_vec(), short(h).to_vec(), words(&[!0])];
        let r = self.ask(73, 2, &body.concat())?;
        let bits = self.formats.iter().find(|f| f.0 == r[1]).map(|f| f.1);
        let masks = self.masks.iter().find(|m| m.0 == four(&r, 8)).map(|m| m.1);
        let (Some(32), Some(masks)) = (bits, masks) else { return Err("não conheço as cores desta tela".to_owned()) };
        let (wide, high) = (w as usize, h as usize);
        let points = r.get(32..32 + wide * high * 4).ok_or("a imagem veio pela metade")?;
        let mut rgb = Vec::with_capacity(wide * high * 3);
        for p in points.as_chunks::<4>().0 {
            let p = if self.big { u32::from_be_bytes(*p) } else { u32::from_le_bytes(*p) };
            rgb.extend(masks.map(|m| color(p, m)));
        }
        Ok(Picture { wide, high, rgb })
    }

    // ---- the monitors and the mouse

    /// Where each monitor is. Empty when the server does not tell: then it is all one screen. GetMonitors of randrproto.h, that
    /// began in the version 1.5.
    pub(crate) fn walls(&mut self) -> Said<Vec<Area>> {
        let Some((randr, _)) = self.extension("RANDR")? else { return Ok(Vec::new()) };
        let v = self.ask(randr, 0, &words(&[1, 5]))?;
        if (four(&v, 8), four(&v, 12)) < (1, 5) {
            return Ok(Vec::new());
        }
        let r = self.ask(randr, 42, &[words(&[self.root]), vec![1, 0, 0, 0]].concat())?;
        let (mut l, mut at) = (Vec::new(), 32);
        for _ in 0..four(&r, 12).min(64) {
            if r.len() < at + 24 {
                break;
            }
            let (w, h) = (i32::from(two(&r, at + 12)), i32::from(two(&r, at + 14)));
            if w > 0 && h > 0 {
                l.push(Area { x: sign(&r, at + 8), y: sign(&r, at + 10), w, h });
            }
            // After each one come the outputs that it has.
            at += 24 + 4 * usize::from(two(&r, at + 6));
        }
        Ok(l)
    }

    /// Where the mouse of the person is, with the first and the last of its three buttons.
    pub(crate) fn pressed(&mut self) -> Said<((i32, i32), bool, bool)> {
        let r = self.ask(38, 0, &words(&[self.root]))?;
        let down = |mask: u16| two(&r, 24) & mask != 0;
        Ok(((sign(&r, 16), sign(&r, 18)), down(0x100), down(0x400)))
    }

    /// Where the mouse is, and whether one of its buttons is down.
    pub(crate) fn mouse(&mut self) -> Said<((i32, i32), bool)> {
        let r = self.ask(38, 0, &words(&[self.root]))?;
        Ok(((sign(&r, 16), sign(&r, 18)), two(&r, 24) & BUTTONS != 0))
    }

    fn fake(&mut self, kind: u8, detail: u8, (x, y): (i32, i32)) -> Said<()> {
        let test = match self.test {
            Some(n) => n,
            None => self.extension("XTEST")?.ok_or("esta tela não deixa um programa mover o mouse (falta a extensão XTEST)")?.0,
        };
        self.test = Some(test);
        let body = [vec![kind, detail, 0, 0], words(&[0, self.root, 0, 0]), short(x).to_vec(), short(y).to_vec(), vec![0; 8]];
        self.tell(test, 2, &body.concat())?;
        self.sync()
    }

    pub(crate) fn walk(&mut self, to: (i32, i32)) -> Said<()> {
        self.fake(MOVE, 0, to)
    }

    /// The button that chooses goes down or up: the first one, or another when the person changed them.
    pub(crate) fn button(&mut self, down: bool) -> Said<()> {
        self.press(1, down)
    }

    /// The same with the button that opens the menu.
    pub(crate) fn menu(&mut self, down: bool) -> Said<()> {
        self.press(3, down)
    }

    fn press(&mut self, what: u8, down: bool) -> Said<()> {
        let r = self.ask(117, 0, &[])?;
        let map = r.get(32..32 + usize::from(r[1])).unwrap_or_default();
        let which = map.iter().position(|b| *b == what).map_or(what, |i| i as u8 + 1);
        self.fake(if down { PRESS } else { RELEASE }, which, (0, 0))
    }

    /// Esc, by its place in the keyboard.
    pub(crate) fn escape(&mut self) -> Said<()> {
        self.fake(2, 9, (0, 0))?;
        self.fake(3, 9, (0, 0))
    }

    // ---- the clipboard

    /// How many times something was copied since the first time this was asked.
    pub(crate) fn clips(&mut self) -> Said<u64> {
        if self.watch.is_none() {
            let (fixes, first) = self.extension("XFIXES")?.ok_or("esta tela não avisa quando algo é copiado")?;
            self.ask(fixes, 0, &words(&[2, 0]))?;
            // 1 by 1, that takes no drawing, and tells when its properties change.
            let body = [words(&[self.base | 1, self.root]), vec![0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 2, 0], words(&[0, 0x800, 0x40_0000])];
            self.tell(1, 0, &body.concat())?;
            let name = self.atom("CLIPBOARD")?;
            self.tell(fixes, 2, &words(&[self.base | 1, name, 1]))?;
            self.sync()?;
            self.watch = Some(first);
        }
        self.sync()?;
        Ok(self.clips)
    }

    /// Waits for one piece of news, and forgets the ones that came before it.
    fn heard(&mut self, good: &dyn Fn(&[u8]) -> bool, until: Instant) -> Said<Option<Vec<u8>>> {
        loop {
            while let Some(b) = self.news.pop_front() {
                if good(&b) {
                    return Ok(Some(b));
                }
            }
            if Instant::now() > until {
                return Ok(None);
            }
            sleep(Duration::from_millis(10));
            self.sync()?;
        }
    }

    /// What was copied, in one of the forms that whoever has it offers. None when it does not offer this one.
    fn copied(&mut self, form: &str) -> Said<Option<Vec<u8>>> {
        let (own, until) = (self.base | 1, Instant::now() + Duration::from_secs(2));
        let (clipboard, form, place) = (self.atom("CLIPBOARD")?, self.atom(form)?, self.atom("BOXBOX")?);
        self.news.clear();
        self.tell(24, 0, &words(&[own, clipboard, form, place, 0]))?;
        let ready = |b: &[u8]| b[0] & 0x7F == 31 && four(b, 8) == own && four(b, 16) == form;
        let Some(b) = self.heard(&ready, until)? else { return Ok(None) };
        if four(&b, 20) == 0 {
            return Ok(None);
        }
        let (kind, first) = self.property(own, place, true)?;
        if kind != self.atom("INCR")? {
            return Ok(Some(first));
        }
        // A long one comes in pieces, and an empty one is the end.
        let mut all = Vec::new();
        let new = |b: &[u8]| b[0] & 0x7F == 28 && four(b, 8) == place && b[16] == 0;
        while self.heard(&new, until)?.is_some() {
            let piece = self.property(own, place, true)?.1;
            if piece.is_empty() {
                return Ok(Some(all));
            }
            all.extend(piece);
            if all.len() > LONGEST {
                break;
            }
        }
        Ok(None)
    }

    /// The text that was copied. None when it is not text, or when a safe of passwords says that it is one.
    pub(crate) fn clip(&mut self) -> Said<Option<String>> {
        self.clips()?;
        let (secret, forms) = (self.atom("x-kde-passwordManagerHint")?, self.copied("TARGETS")?.unwrap_or_default());
        if (0..forms.len() / 4).any(|i| four(&forms, 4 * i) == secret) {
            return Ok(None);
        }
        if let Some(text) = self.copied("UTF8_STRING")? {
            return Ok(String::from_utf8(text).ok());
        }
        // The old form, where each byte is one letter.
        Ok(self.copied("STRING")?.map(|t| t.into_iter().map(char::from).collect()))
    }
}

#[cfg(test)]
pub(crate) mod tests {
    use super::super::wire::tests::paper;
    use super::*;
    use std::sync::{Arc, Mutex, MutexGuard};

    pub(crate) const ROOT: u32 = 100;

    #[derive(Debug, Clone, Default)]
    pub(crate) struct Pane {
        pub id: u32,
        pub parent: u32,
        pub place: Area,
        pub title: String,
        pub class: String,
        pub hidden: bool,
        /// It is what is being dragged.
        pub drag: bool,
    }

    /// A server that is not one: what is on its screen, and what was done with its mouse.
    #[derive(Default)]
    pub(crate) struct Paint {
        /// The one at the bottom first.
        pub panes: Vec<Pane>,
        pub active: u32,
        pub mouse: (i32, i32),
        pub down: bool,
        pub did: Vec<String>,
        /// After so many moves another window covers everything.
        pub covers_in: Option<usize>,
        pub compositor: bool,
        /// The monitors, when it tells about them.
        pub walls: Vec<Area>,
        pub atoms: Vec<String>,
        /// What is copied, by form, and how it is given: whole or in pieces.
        pub copied: Vec<(&'static str, Vec<u8>)>,
        pub pieces: bool,
        pub left: Vec<Vec<u8>>,
        pub property: Vec<u8>,
        pub kind: String,
        pub serial: u16,
        /// News that wait for the next question.
        pub news: Vec<u8>,
    }

    impl Paint {
        fn atom(&mut self, name: &str) -> u32 {
            let at = self.atoms.iter().position(|a| a == name).unwrap_or_else(|| {
                self.atoms.push(name.to_owned());
                self.atoms.len() - 1
            });
            at as u32 + 300
        }

        fn pane(&self, id: u32) -> Pane {
            let root = Pane { id: ROOT, place: Area { x: 0, y: 0, w: 640, h: 480 }, ..Pane::default() };
            self.panes.iter().find(|p| p.id == id).cloned().unwrap_or(root)
        }

        /// An answer with these bytes from the 8th on, and what goes after the first 32.
        fn reply(&self, one: u8, head: &[u8], more: &[u8]) -> Vec<u8> {
            let mut b = vec![1, one];
            b.extend(self.serial.to_le_bytes());
            b.extend((more.len().div_ceil(4) as u32).to_le_bytes());
            b.extend_from_slice(head);
            b.resize(32, 0);
            b.extend_from_slice(more);
            b.resize(32 + padded(more.len()), 0);
            b
        }

        fn event(&mut self, kind: u8, rest: &[u32]) {
            let mut b = vec![kind, 0, 0, 0];
            b.extend(words(rest));
            b.resize(32, 0);
            self.news.extend(b);
        }

        /// The person, or a program, copies something.
        pub fn copy(&mut self, forms: &[(&'static str, &[u8])]) {
            self.copied = forms.iter().map(|(n, b)| (*n, b.to_vec())).collect();
            self.event(87, &[]);
        }

        fn answer(&mut self, b: &[u8]) -> Vec<u8> {
            if self.serial == 0 && b[0] == b'l' && b[2] == 11 {
                return hello();
            }
            self.serial += 1;
            let mut all = std::mem::take(&mut self.news);
            assert_eq!(usize::from(two(b, 2)) * 4, b.len(), "the size of {b:?}");
            let one = four(b, 4);
            let said = match b[0] {
                1 => Vec::new(),
                3 => {
                    let mut r = vec![0; 24];
                    (r[4], r[18]) = (1, if self.pane(one).hidden { 0 } else { 2 });
                    self.reply(0, &r, &[])
                }
                14 => {
                    let p = self.pane(one).place;
                    self.reply(24, &[words(&[ROOT]), vec![0; 4], short(p.w).to_vec(), short(p.h).to_vec()].concat(), &[])
                }
                15 => {
                    let kids: Vec<u32> = self.panes.iter().filter(|p| p.parent == one).map(|p| p.id).collect();
                    let many = (kids.len() as u16).to_le_bytes();
                    self.reply(0, &[&words(&[ROOT, self.pane(one).parent])[..], &many].concat(), &words(&kids))
                }
                16 => {
                    let name = String::from_utf8(b[8..8 + usize::from(two(b, 4))].to_vec()).expect("a name");
                    let n = self.atom(&name);
                    self.reply(0, &words(&[n]), &[])
                }
                20 => self.value(one, four(b, 8), b[1] == 1),
                23 => self.reply(0, &words(&[u32::from(self.compositor)]), &[]),
                24 => {
                    self.convert(four(b, 12), four(b, 16));
                    Vec::new()
                }
                38 => {
                    let state = if self.down { 0x100u16 } else { 0 };
                    let at = [short(self.mouse.0), short(self.mouse.1)].concat();
                    self.reply(1, &[&words(&[ROOT, 0])[..], &at, &[0; 4], &state.to_le_bytes()].concat(), &[])
                }
                40 => {
                    let (from, x, y) = (self.pane(one).place, sign(b, 12), sign(b, 14));
                    let (x, y) = (from.x + x, from.y + y);
                    let inside = |p: &&Pane| !p.hidden && p.parent == ROOT && x >= p.place.x && y >= p.place.y && x < p.place.x + p.place.w && y < p.place.y + p.place.h;
                    let hit = self.panes.iter().rev().find(inside).map_or(0, |p| p.id);
                    self.reply(1, &[words(&[hit]), short(x).to_vec(), short(y).to_vec()].concat(), &[])
                }
                43 => self.reply(0, &[], &[]),
                73 => {
                    let many = usize::from(two(b, 12)) * usize::from(two(b, 14));
                    self.reply(24, &words(&[33]), &[0x30, 0x20, 0x10, 0].repeat(many))
                }
                98 => {
                    let of = |name: &[u8]| b[8..].starts_with(name);
                    let n = if of(b"XTEST") { 132 } else if of(b"RANDR") { 140 } else { 138 };
                    self.reply(0, &[u8::from(n != 140 || !self.walls.is_empty()), n, 87, 0], &[])
                }
                117 => self.reply(3, &[], &[3, 2, 1]),
                132 => {
                    self.press(b[4], b[5], (sign(b, 24), sign(b, 26)));
                    Vec::new()
                }
                138 if b[1] == 0 => self.reply(0, &words(&[5, 0]), &[]),
                138 => Vec::new(),
                140 if b[1] == 0 => self.reply(0, &words(&[1, 6]), &[]),
                140 => {
                    assert_eq!((b[1], b[8]), (42, 1));
                    // The first one has two outputs, and the others none.
                    let one = |(i, p): (usize, &Area)| {
                        let many = if i == 0 { 2 } else { 0 };
                        [words(&[9]), vec![u8::from(i == 0), 0, many, 0], short(p.x).to_vec(), short(p.y).to_vec(), short(p.w).to_vec(), short(p.h).to_vec(), words(&[300, 200]), vec![7; usize::from(many) * 4]].concat()
                    };
                    let all: Vec<u8> = self.walls.iter().enumerate().flat_map(one).collect();
                    self.reply(0, &words(&[1, self.walls.len() as u32, 2]), &all)
                }
                n => panic!("nobody asks {n}"),
            };
            all.extend(said);
            // What was caused by this comes after its answer.
            all.extend(std::mem::take(&mut self.news));
            all
        }

        fn press(&mut self, kind: u8, detail: u8, at: (i32, i32)) {
            match kind {
                2 | 3 => self.did.push(format!("tecla {detail} {}", if kind == 2 { "desce" } else { "sobe" })),
                MOVE => {
                    self.mouse = at;
                    if let Some(n) = &mut self.covers_in {
                        *n = n.saturating_sub(1);
                        if *n == 0 {
                            self.covers_in = None;
                            self.panes.push(Pane { id: 9999, parent: ROOT, place: Area { x: 0, y: 0, w: 640, h: 480 }, ..Pane::default() });
                        }
                    }
                }
                _ => {
                    self.down = kind == PRESS;
                    self.did.push(format!("botão {detail} {} em {},{}", if self.down { "desce" } else { "sobe" }, self.mouse.0, self.mouse.1));
                }
            }
        }

        fn value(&mut self, window: u32, name: u32, erase: bool) -> Vec<u8> {
            let name = self.atoms[name as usize - 300].clone();
            let (bits, kind, data) = match name.as_str() {
                "_NET_ACTIVE_WINDOW" => (32, 33, words(&[self.active])),
                "_NET_CLIENT_LIST" => {
                    let all: Vec<u32> = self.panes.iter().filter(|p| !p.title.is_empty()).map(|p| p.id).collect();
                    (32, 33, words(&all))
                }
                "WM_CLASS" => (8, 31, self.pane(window).class.into_bytes()),
                "_NET_WM_NAME" => (8, 1, self.pane(window).title.into_bytes()),
                "_NET_WM_WINDOW_TYPE" if self.pane(window).drag => {
                    let drag = self.atom("_NET_WM_WINDOW_TYPE_DND");
                    (32, 4, words(&[drag]))
                }
                "BOXBOX" => {
                    let kind = self.kind.clone();
                    let (kind, data) = (self.atom(&kind), std::mem::take(&mut self.property));
                    if erase && self.pieces {
                        self.kind = "UTF8_STRING".to_owned();
                        if !self.left.is_empty() {
                            self.property = self.left.remove(0);
                            let place = self.atom("BOXBOX");
                            self.event(28, &[1, place, 0, 0]);
                        }
                    }
                    (8, kind, data)
                }
                _ => (0, 0, Vec::new()),
            };
            let many = if bits == 0 { 0 } else { data.len() as u32 / (bits / 8) };
            self.reply(bits as u8, &words(&[kind, 0, many]), &data)
        }

        fn convert(&mut self, form: u32, place: u32) {
            let name = self.atoms[form as usize - 300].clone();
            let own = 0x20_0001;
            let clipboard = self.atom("CLIPBOARD");
            let data = if name == "TARGETS" {
                let names: Vec<&str> = self.copied.iter().map(|c| c.0).collect();
                Some(names.into_iter().flat_map(|n| self.atom(n).to_le_bytes()).collect())
            } else {
                self.copied.iter().find(|c| c.0 == name).map(|c| c.1.clone())
            };
            let there = data.is_some();
            let data = data.unwrap_or_default();
            self.pieces &= name != "TARGETS";
            if self.pieces {
                self.left = data.chunks(3).map(<[u8]>::to_vec).chain([Vec::new()]).collect();
                (self.kind, self.property) = ("INCR".to_owned(), vec![9, 0, 0, 0]);
            } else {
                (self.kind, self.property) = (name, data);
            }
            self.event(28, &[own, place, 0, 0]);
            self.event(31, &[0, own, clipboard, form, if there { place } else { 0 }]);
        }
    }

    /// What a server says first: one format, one screen, one kind of color.
    fn hello() -> Vec<u8> {
        let mut b = [words(&[0, 0x20_0000, 0x1F_FFFF, 0]), vec![3, 0, 0xFF, 0xFF, 1, 1, 0, 0, 32, 32, 8, 255, 0, 0, 0, 0]].concat();
        b.extend(b"abc\0");
        b.extend([24, 32, 32, 0, 0, 0, 0, 0]);
        b.extend(words(&[ROOT, 1, 0, 0, 0]));
        b.extend([short(640), short(480), [0; 2], [0; 2], [1, 0], [1, 0]].concat());
        b.extend(words(&[33]));
        b.extend([0, 0, 24, 1]);
        b.extend([24, 0, 1, 0, 0, 0, 0, 0]);
        b.extend(words(&[33, 0, 0xFF_0000, 0xFF00, 0xFF, 0]));
        let mut all = vec![1, 0, 11, 0, 0, 0];
        all.extend((b.len() as u16 / 4).to_le_bytes());
        all.extend(b);
        all
    }

    /// The server and somebody connected to it.
    pub(crate) fn screen(paint: Paint) -> (X, Arc<Mutex<Paint>>) {
        let paint = Arc::new(Mutex::new(paint));
        let own = Arc::clone(&paint);
        let line = paper(Box::new(move |b| own.lock().expect("the server").answer(b)));
        (X::begin(line, b"0123456789abcdef", 0).expect("a screen"), paint)
    }

    pub(crate) fn see(paint: &Arc<Mutex<Paint>>) -> MutexGuard<'_, Paint> {
        paint.lock().expect("the server")
    }

    fn pane(id: u32, parent: u32, (x, y, w, h): (i32, i32, i32, i32)) -> Pane {
        Pane { id, parent, place: Area { x, y, w, h }, ..Pane::default() }
    }

    /// A window of 200 by 100 inside its frame, over another one.
    fn desk() -> Paint {
        let own = Pane { title: " Lista ".to_owned(), ..pane(12, 11, (20, 30, 200, 100)) };
        Paint { panes: vec![pane(10, ROOT, (0, 0, 640, 480)), pane(11, ROOT, (15, 10, 210, 125)), own], active: 12, ..Paint::default() }
    }

    #[test]
    fn the_window_in_front_and_what_is_over_it() {
        let (mut x, paint) = screen(desk());
        assert_eq!((x.root, x.room, x.base, x.formats.clone(), x.masks.len()), (ROOT, (640, 480), 0x20_0000, vec![(24, 32)], 1));
        assert_eq!((x.active(), x.title(12), x.top(12)), (Ok(12), Ok("Lista".to_owned()), Ok(11)));
        assert_eq!(x.area(12), Ok(Area { x: 20, y: 30, w: 200, h: 100 }));
        assert_eq!((x.on_top(11, (30, 40)), x.on_top(11, (400, 400))), (Ok(true), Ok(false)));
        // What is dragged is under the mouse, and does not cover anything. Another window does.
        see(&paint).panes.push(Pane { drag: true, ..pane(20, ROOT, (25, 35, 20, 20)) });
        assert_eq!((x.on_top(11, (30, 40)), x.on_top(10, (30, 40))), (Ok(true), Ok(false)));
        see(&paint).panes.push(pane(21, ROOT, (25, 35, 20, 20)));
        assert_eq!(x.on_top(11, (30, 40)), Ok(false));
        let at = |x, y, w, h| Area { x, y, w, h };
        for (said, good) in [(at(20, 30, 200, 100), true), (at(15, 10, 210, 125), true), (at(10, 15, 100, 50), false), (at(40, 60, 400, 200), false)] {
            assert_eq!(x.fits(12, said), Ok(good), "{said:?}");
        }
        see(&paint).panes[2].class = "lista\0Lista\0".to_owned();
        assert_eq!((x.windows(), x.class(12)), (Ok(vec![12]), Ok(vec!["lista".to_owned(), "Lista".to_owned()])));
        see(&paint).active = 0;
        assert!(x.active().is_err());
    }

    #[test]
    fn a_picture_has_only_this_window() {
        let (mut x, paint) = screen(desk());
        let p = x.shot(12).expect("a picture");
        assert_eq!((p.wide, p.high, &p.rgb[..6], p.rgb.len()), (200, 100, &[0x10, 0x20, 0x30, 0x10, 0x20, 0x30][..], 60_000));
        see(&paint).panes.push(Pane { hidden: true, ..pane(21, ROOT, (25, 35, 20, 20)) });
        assert!(x.shot(12).is_ok());
        see(&paint).panes.push(pane(22, ROOT, (25, 35, 20, 20)));
        assert!(x.shot(12).is_err_and(|e| e.contains("por cima")));
        see(&paint).compositor = true;
        assert!(x.shot(12).is_ok());
        // Half of it is outside of the screen.
        see(&paint).panes[2].place.x = -150;
        assert_eq!(x.shot(12).map(|p| p.wide), Ok(50));
        assert_eq!((color(0x3FF << 20, 0x3FF << 20), color(0xF800, 0xF800), color(1, 0)), (255, 255, 0));
    }

    #[test]
    fn the_mouse_goes_and_the_button_that_chooses_is_the_one_of_the_person() {
        let (mut x, paint) = screen(desk());
        see(&paint).mouse = (7, 8);
        assert_eq!(x.mouse(), Ok(((7, 8), false)));
        assert_eq!((x.walk((50, 60)), x.button(true), x.mouse()), (Ok(()), Ok(()), Ok(((50, 60), true))));
        assert_eq!((x.button(false), x.escape()), (Ok(()), Ok(())));
        assert_eq!((x.menu(true), x.menu(false), see(&paint).did.split_off(4)), (Ok(()), Ok(()), vec!["botão 1 desce em 50,60".to_owned(), "botão 1 sobe em 50,60".to_owned()]));
        assert_eq!(see(&paint).did, ["botão 3 desce em 50,60", "botão 3 sobe em 50,60", "tecla 9 desce", "tecla 9 sobe"]);
    }

    #[test]
    fn where_each_monitor_is() {
        let walls = vec![Area { x: 0, y: 0, w: 1920, h: 1080 }, Area { x: -1080, y: -420, w: 1080, h: 1920 }];
        assert_eq!(screen(Paint { walls: walls.clone(), ..desk() }).0.walls(), Ok(walls));
        assert_eq!(screen(desk()).0.walls(), Ok(Vec::new()));
    }

    /// In rust.yml the virtual screen is cut in two monitors, side by side.
    #[test]
    #[ignore = "needs a virtual display with two monitors"]
    fn the_monitors_of_the_real_screen() {
        let all = X::connect().expect("the screen").walls().expect("the monitors");
        println!("monitores: {all:?}");
        assert_eq!(all.len(), 2);
        assert!(all.iter().all(|p| (p.w, p.h, p.y) == (640, 800, 0)) && all[0].x + all[1].x == 640);
    }

    #[test]
    fn what_was_copied_is_read_and_passwords_are_not() {
        let (mut x, paint) = screen(desk());
        assert_eq!(x.clips(), Ok(0));
        see(&paint).copy(&[("UTF8_STRING", "pão da Ana".as_bytes())]);
        assert_eq!((x.clips(), x.clip()), (Ok(1), Ok(Some("pão da Ana".to_owned()))));
        see(&paint).copy(&[("STRING", &[b'p', 0xE3, b'o'])]);
        assert_eq!((x.clips(), x.clip()), (Ok(2), Ok(Some("pão".to_owned()))));
        see(&paint).copy(&[("image/png", b"x")]);
        assert_eq!(x.clip(), Ok(None));
        see(&paint).copy(&[("UTF8_STRING", b"segredo"), ("x-kde-passwordManagerHint", b"secret")]);
        assert_eq!((x.clip(), x.clips()), (Ok(None), Ok(4)));
    }

    #[test]
    fn a_long_text_comes_in_pieces() {
        let (mut x, paint) = screen(desk());
        see(&paint).copy(&[("UTF8_STRING", b"um texto comprido")]);
        x.clips().expect("a clipboard");
        see(&paint).pieces = true;
        assert_eq!(x.copied("UTF8_STRING"), Ok(Some(b"um texto comprido".to_vec())));
    }

    #[test]
    fn which_screen_and_which_key() {
        assert_eq!((number(":0"), number(":10.1"), number("unix/:3")), (Some((0, 0)), Some((10, 1)), Some((3, 0))));
        assert_eq!((number("casa:0"), number(""), number(":x")), (None, None, None));
        let part = |s: &[u8]| [&(s.len() as u16).to_be_bytes()[..], s].concat();
        let one = |family: u16, host: &str, n: &str, key: &[u8]| {
            [family.to_be_bytes().to_vec(), part(host.as_bytes()), part(n.as_bytes()), part(b"MIT-MAGIC-COOKIE-1"), part(key)].concat()
        };
        let file = [one(256, "outro", "5", b"a"), one(256, "casa", "4", b"b"), one(256, "casa", "5", b"c"), one(0xFFFF, "", "", b"d")].concat();
        assert_eq!(cookies(&file, 5, "casa"), [b"c", b"d", b"a"]);
        assert_eq!(cookies(&file[..file.len() - 1], 5, "casa"), [b"c", b"a"]);
        assert!(cookies(&[1], 0, "").is_empty());
    }
}
