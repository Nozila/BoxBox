//! The pieces of a drawing, and what is measured of them: where one is, what it covers, what is on it. The measuring half of
//! src/Anatomy.cs, and the two questions of src/Vista.cs about a piece. It knows nothing about cats or cars, only about shapes.
use crate::rx::rx;
use boxbox_guarda::text::plain;

pub type Point = (f32, f32);

/// Red, green and blue: 0xRRGGBB.
pub type Ink = u32;

pub const WHITE: Ink = 0xFF_FFFF;
/// What a color goes to in the shade, and in the light.
pub const COLD: Ink = 0x18_163C;
pub const WARM: Ink = 0xFF_F6D6;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Tone {
    Shade,
    Shine,
}

#[derive(Debug, Clone, PartialEq)]
pub struct Shape {
    pub lines: Vec<Vec<Point>>,
    pub closed: Vec<bool>,
    pub fill: Option<Ink>,
    pub ink: Option<Ink>,
    pub width: f32,
    pub id: Option<String>,
    /// The piece it is on, and the one it is behind.
    pub on: Option<String>,
    pub back: Option<String>,
    /// There is another one like it, on the other side of this piece.
    pub twin: Option<String>,
    /// Whose shadow it is.
    pub of: Option<String>,
    /// The name it was given, that its copies share.
    pub nick: Option<String>,
    /// A light or a shade over another piece.
    pub tone: Option<Tone>,
    /// The words that it shows, when it is made of letters.
    pub text: Option<String>,
    /// What its surface is made of, and the color it turns into from the top to the bottom.
    pub grain: Option<&'static str>,
    pub blend: Option<Ink>,
    /// The manner of the whole drawing.
    pub way: Option<String>,
    /// Whoever drew it said that it stays where it is.
    pub free: bool,
    /// It stands on the floor.
    pub casts: bool,
    /// Its volume: 1 soft, 2 round, 3 shiny.
    pub round: u8,
    /// How far away it is: 1 in the middle, 2 far.
    pub far: u8,
    /// How deep a box is, and where its lines meet.
    pub deep: f32,
    pub vanish: Point,
    /// How many times it is there, how far each one is from the last one, and how much smaller.
    pub again: Option<[f32; 4]>,
    pub light: Point,
    /// Its number in the list an AI sees, 0 when the program made it.
    pub tag: usize,
}

impl Default for Shape {
    fn default() -> Shape {
        Shape {
            lines: Vec::new(),
            closed: Vec::new(),
            fill: None,
            ink: None,
            width: 0.0,
            id: None,
            on: None,
            back: None,
            twin: None,
            of: None,
            nick: None,
            tone: None,
            text: None,
            grain: None,
            blend: None,
            way: None,
            free: false,
            casts: false,
            round: 0,
            far: 0,
            deep: 0.0,
            vanish: (0.0, 0.0),
            again: None,
            light: (-0.6, -0.8),
            tag: 0,
        }
    }
}

#[derive(Debug, Clone, Copy, Default, PartialEq)]
pub struct Frame {
    pub x: f32,
    pub y: f32,
    pub w: f32,
    pub h: f32,
}

impl Frame {
    pub fn right(&self) -> f32 {
        self.x + self.w
    }

    pub fn bottom(&self) -> f32 {
        self.y + self.h
    }

    pub fn holds(&self, o: &Frame) -> bool {
        self.x <= o.x && o.right() <= self.right() && self.y <= o.y && o.bottom() <= self.bottom()
    }

    pub fn has(&self, p: Point) -> bool {
        self.x <= p.0 && p.0 < self.right() && self.y <= p.1 && p.1 < self.bottom()
    }

    /// With this much more on each side.
    pub fn wider(&self, x: f32, y: f32) -> Frame {
        Frame { x: self.x - x, y: self.y - y, w: self.w + 2.0 * x, h: self.h + 2.0 * y }
    }

    /// The part that both have; nothing when they do not touch.
    pub fn cut(&self, o: &Frame) -> Frame {
        let (x, y) = (self.x.max(o.x), self.y.max(o.y));
        let (r, b) = (self.right().min(o.right()), self.bottom().min(o.bottom()));
        if r >= x && b >= y { Frame { x, y, w: r - x, h: b - y } } else { Frame::default() }
    }

    pub fn empty(&self) -> bool {
        self.w <= 0.0 || self.h <= 0.0
    }

    pub fn middle(&self) -> Point {
        (self.x + self.w / 2.0, self.y + self.h / 2.0)
    }

    pub fn meets(&self, o: &Frame) -> bool {
        o.x < self.right() && self.x < o.right() && o.y < self.bottom() && self.y < o.bottom()
    }

    pub fn with(&self, o: &Frame) -> Frame {
        let (x, y) = (self.x.min(o.x), self.y.min(o.y));
        Frame { x, y, w: self.right().max(o.right()) - x, h: self.bottom().max(o.bottom()) - y }
    }
}

pub(crate) fn part(c: Ink, shift: u32) -> i32 {
    (c >> shift & 255) as i32
}

/// Between two colors: 0 is the first one.
pub fn mix(a: Ink, b: Ink, k: f32) -> Ink {
    [16, 8, 0].iter().fold(0, |c, s| {
        let (x, y) = (part(a, *s) as f32, part(b, *s) as f32);
        c << 8 | f64::from(x + (y - x) * k).round_ties_even().clamp(0.0, 255.0) as u32
    })
}

/// How far two colors are in the numbers of the screen; nothing is black.
pub(crate) fn off(a: Option<Ink>, b: Option<Ink>) -> i32 {
    let (a, b) = (a.unwrap_or(0), b.unwrap_or(0));
    [16, 8, 0].iter().map(|s| (part(a, *s) - part(b, *s)).abs()).sum()
}

pub(crate) fn alike(a: Option<Ink>, b: Option<Ink>, most: i32) -> bool {
    a.is_some() == b.is_some() && off(a, b) <= most
}

/// From black, 0, to white, 1.
pub(crate) fn brightness(c: Ink) -> f32 {
    let v = [16, 8, 0].map(|s| part(c, s));
    (v[0].max(v[1]).max(v[2]) + v[0].min(v[1]).min(v[2])) as f32 / 510.0
}

pub(crate) fn far(a: Point, b: Point) -> f64 {
    let (x, y) = (f64::from(a.0 - b.0), f64::from(a.1 - b.1));
    (x * x + y * y).sqrt()
}

/// The area inside of a line that closes, with a sign that says which way it goes around.
pub(crate) fn turned(w: &[Point]) -> f64 {
    let next = w.iter().cycle().skip(1);
    w.iter().zip(next).map(|(p, q)| f64::from(p.0) * f64::from(q.1) - f64::from(q.0) * f64::from(p.1)).sum::<f64>() / 2.0
}

impl Shape {
    /// Another one like it, without its lines, its name and its number.
    pub fn like(&self) -> Shape {
        Shape { lines: Vec::new(), closed: Vec::new(), id: None, twin: None, again: None, tag: 0, ..self.clone() }
    }

    /// The same one in another place, without its name.
    pub fn copy(&self, to: impl Fn(Point) -> Point) -> Shape {
        let mut s = Shape { lines: self.lines.clone(), closed: self.closed.clone(), ..self.like() };
        s.bend(to);
        s
    }

    pub fn add(&mut self, line: Vec<Point>, closed: bool) {
        self.lines.push(line);
        self.closed.push(closed);
    }

    /// Is this its name?
    pub fn is(&self, name: &str) -> bool {
        self.id.as_deref() == Some(name)
    }

    pub fn middle(&self) -> Point {
        let (mut a, mut x, mut y) = (0.0, 0.0, 0.0);
        if self.fill.is_some() {
            for w in &self.lines {
                for (p, q) in w.iter().zip(w.iter().cycle().skip(1)) {
                    let c = f64::from(p.0) * f64::from(q.1) - f64::from(q.0) * f64::from(p.1);
                    (a, x, y) = (a + c, x + f64::from(p.0 + q.0) * c, y + f64::from(p.1 + q.1) * c);
                }
            }
        }
        let b = self.frame();
        if a.abs() > 2.0 {
            let m = ((x / 3.0 / a) as f32, (y / 3.0 / a) as f32);
            if b.has(m) {
                return m;
            }
        }
        let mut all = 0.0;
        (x, y) = (0.0, 0.0);
        for p in self.lines.iter().flat_map(|w| w.windows(2)) {
            let d = far(p[0], p[1]);
            (all, x, y) = (all + d, x + f64::from((p[0].0 + p[1].0) / 2.0) * d, y + f64::from((p[0].1 + p[1].1) / 2.0) * d);
        }
        if all < 0.01 { b.middle() } else { ((x / all) as f32, (y / all) as f32) }
    }

    /// How far it is from the other one, and which way to go to touch it. 0 when they already do.
    pub fn gap(&self, o: &Shape) -> (f64, Point) {
        let (p, q) = (self.rim(160), o.rim(160));
        let (mut best, mut way) = (f64::MAX, (0.0, 0.0));
        for x in &p {
            if o.inside(*x) {
                return (0.0, way);
            }
            for y in &q {
                let d = far(*x, *y);
                if d < best {
                    (best, way) = (d, (y.0 - x.0, y.1 - x.1));
                }
            }
        }
        if q.iter().any(|y| self.inside(*y)) {
            return (0.0, way);
        }
        let line = |s: &Shape| if s.ink.is_some() { s.width } else { 0.0 };
        ((best - f64::from((line(self) + line(o)) / 2.0)).max(0.0), way)
    }

    pub fn frame(&self) -> Frame {
        let start = (f32::MAX, f32::MAX, f32::MIN, f32::MIN);
        let (l, t, r, b) = self.lines.iter().flatten().fold(start, |(l, t, r, b), p| (l.min(p.0), t.min(p.1), r.max(p.0), b.max(p.1)));
        if r < l { Frame::default() } else { Frame { x: l, y: t, w: r - l, h: b - t } }
    }

    /// What it covers of the sheet; a line covers its length by its width.
    pub fn area(&self) -> f64 {
        let a = if self.fill.is_some() { self.lines.iter().map(|w| turned(w)).sum::<f64>().abs() } else { 0.0 };
        if a >= 1.0 {
            return a;
        }
        self.lines.iter().flat_map(|w| w.windows(2)).fold(a, |a, p| a + far(p[0], p[1]) * f64::from(self.width.max(1.0)))
    }

    /// Points along the outline, all at the same distance.
    pub fn rim(&self, most: usize) -> Vec<Point> {
        let round = |k: usize| self.fill.is_some() || self.closed.get(k).copied().unwrap_or(false);
        let mut all = 0.0;
        for (k, w) in self.lines.iter().enumerate().filter(|(_, w)| !w.is_empty()) {
            all += w.windows(2).map(|p| far(p[0], p[1])).sum::<f64>();
            if round(k) {
                all += far(w[w.len() - 1], w[0]);
            }
        }
        let (step, mut left, mut o) = ((all / most as f64).max(0.01), 0.0, Vec::new());
        for (k, w) in self.lines.iter().enumerate().filter(|(_, w)| !w.is_empty()) {
            for i in 0..if round(k) { w.len() } else { w.len() - 1 } {
                let (p, q) = (w[i], w[(i + 1) % w.len()]);
                let d = far(p, q);
                while left < d && o.len() < 2 * most {
                    let t = (left / d) as f32;
                    o.push((p.0 + (q.0 - p.0) * t, p.1 + (q.1 - p.1) * t));
                    left += step;
                }
                if o.len() >= 2 * most {
                    break;
                }
                left -= d;
            }
        }
        if o.is_empty() {
            o.extend(self.lines.iter().flatten().next());
        }
        o
    }

    pub fn inside(&self, p: Point) -> bool {
        if self.fill.is_none() {
            return false;
        }
        let mut turns = 0;
        for w in &self.lines {
            for (a, b) in w.iter().zip(w.iter().cycle().skip(1)) {
                if (a.1 <= p.1) == (b.1 <= p.1) {
                    continue;
                }
                let side = (f64::from(b.0) - f64::from(a.0)) * f64::from(p.1 - a.1) - (f64::from(p.0) - f64::from(a.0)) * f64::from(b.1 - a.1);
                if a.1 <= p.1 && side > 0.0 {
                    turns += 1;
                } else if a.1 > p.1 && side < 0.0 {
                    turns -= 1;
                }
            }
        }
        turns != 0
    }

    /// How much of its outline is inside of the other one.
    pub fn within(&self, big: &Shape) -> f64 {
        let r = self.rim(60);
        r.iter().filter(|p| big.inside(**p)).count() as f64 / r.len() as f64
    }

    pub fn bend(&mut self, to: impl Fn(Point) -> Point) {
        for p in self.lines.iter_mut().flatten() {
            *p = to(*p);
        }
    }

    /// The sky, the floor: as wide as the sheet, and at the top or at the bottom of it.
    pub fn scene(&self, sheet: (f32, f32)) -> bool {
        let b = self.frame();
        self.fill.is_some() && b.w >= sheet.0 * 0.9 && b.x <= sheet.0 * 0.05 && (b.y <= sheet.1 * 0.05 || b.bottom() >= sheet.1 * 0.95)
    }
}

/// A thing that is in the air, by its name.
pub fn floats(name: &str) -> bool {
    let s = plain(name);
    rx!(r"\b(?:sol|lua|nuvem|nuvens|estrelas?|planetas?|cometa|passaros?|passarinhos?|gaivotas?|aviao|avioes|balao|baloes|pipa|borboletas?|abelhas?|vagalumes?|bolhas?|flocos?|gotas?|arco iris|raio|raios|fumaca|nota musical|coracao|coracoes|sun|moon|clouds?|stars?|birds?|plane|balloons?|kite|butterfl(?:y|ies)|bubbles?|snowflakes?)\b").hit(&s) && !rx!(r"\b(?:brinco|colar|estampa|desenho d|olhos?|camisa)\b").hit(&s)
}

/// The piece and everything that is on it: what says so, or what comes later, is smaller and is inside of it. `order` is the order they
/// are painted in.
pub fn kin(l: &[Shape], order: &[usize], s: usize) -> Vec<usize> {
    let (mut o, mut i) = (vec![s], 0);
    while i < o.len() {
        let p = &l[o[i]];
        let (at, big) = (order.iter().position(|x| *x == o[i]), p.area());
        for (j, &k) in order.iter().enumerate() {
            let x = &l[k];
            let on = match &x.on {
                Some(on) => p.id.as_ref() == Some(on),
                None => at.is_none_or(|at| j > at) && p.fill.is_some() && x.area() < big && x.within(p) > 0.9,
            };
            if on && !o.contains(&k) {
                o.push(k);
            }
        }
        i += 1;
    }
    o
}

/// A drawing while it is changed: a piece keeps its place in `all`, and `order` is who is painted after whom.
#[derive(Debug, Clone, Default)]
pub struct Sheet {
    pub all: Vec<Shape>,
    pub order: Vec<usize>,
}

impl From<Vec<Shape>> for Sheet {
    fn from(all: Vec<Shape>) -> Sheet {
        Sheet { order: (0..all.len()).collect(), all }
    }
}

impl std::ops::Index<usize> for Sheet {
    type Output = Shape;
    fn index(&self, s: usize) -> &Shape {
        &self.all[s]
    }
}

impl std::ops::IndexMut<usize> for Sheet {
    fn index_mut(&mut self, s: usize) -> &mut Shape {
        &mut self.all[s]
    }
}

impl Sheet {
    /// Only the pieces that are still in it, in their order.
    pub fn list(mut self) -> Vec<Shape> {
        self.order.iter().map(|s| std::mem::take(&mut self.all[*s])).collect()
    }

    pub fn at(&self, s: usize) -> Option<usize> {
        self.order.iter().position(|x| *x == s)
    }

    /// The first one that is like this.
    pub fn first(&self, is: impl Fn(&Shape) -> bool) -> Option<usize> {
        self.order.iter().copied().find(|s| is(&self.all[*s]))
    }

    pub fn which(&self, is: impl Fn(&Shape) -> bool) -> Vec<usize> {
        self.order.iter().copied().filter(|s| is(&self.all[*s])).collect()
    }

    pub fn find(&self, id: Option<&str>) -> Option<usize> {
        let id = id.filter(|i| !i.is_empty())?;
        self.first(|s| s.is(id))
    }

    /// A new one, that is not in the order yet.
    pub fn new_one(&mut self, s: Shape) -> usize {
        self.all.push(s);
        self.all.len() - 1
    }

    pub fn insert(&mut self, at: usize, s: Shape) -> usize {
        let new = self.new_one(s);
        self.order.insert(at, new);
        new
    }

    pub fn remove(&mut self, is: impl Fn(&Shape) -> bool) {
        let all = &self.all;
        self.order.retain(|s| !is(&all[*s]));
    }

    pub fn drop_one(&mut self, s: usize) {
        self.order.retain(|x| *x != s);
    }

    pub fn kin(&self, s: usize) -> Vec<usize> {
        kin(&self.all, &self.order, s)
    }

    pub fn shift(&mut self, s: usize, x: f32, y: f32) {
        for k in self.kin(s) {
            self.all[k].bend(|p| (p.0 + x, p.1 + y));
        }
    }

    /// All of these together.
    pub fn around(&self, l: &[usize]) -> Frame {
        l.iter().map(|s| self.all[*s].frame()).reduce(|a, b| a.with(&b)).unwrap_or_default()
    }
}
