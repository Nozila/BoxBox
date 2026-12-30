//! The pieces of a drawing, and what is measured of them: where one is, what it covers, what is on it. The measuring half of
//! src/Anatomy.cs, and the two questions of src/Vista.cs about a piece. It knows nothing about cats or cars, only about shapes.
use crate::rx::rx;
use boxbox_guarda::text::plain;

pub type Point = (f32, f32);

/// Red, green, blue, and how much it covers.
pub type Ink = [u8; 4];

#[derive(Debug, Clone, Default, PartialEq)]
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
    /// Whose shadow it is.
    pub of: Option<String>,
    /// The name it was given, that its copies share.
    pub nick: Option<String>,
    /// A light or a shade over another piece.
    pub tone: bool,
    /// It is made of letters.
    pub text: bool,
    /// Whoever drew it said that it stays where it is.
    pub free: bool,
    /// It stands on the floor.
    pub casts: bool,
    /// Its number in the list an AI sees, 0 when the program made it.
    pub tag: u32,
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

    pub fn meets(&self, o: &Frame) -> bool {
        o.x < self.right() && self.x < o.right() && o.y < self.bottom() && self.y < o.bottom()
    }

    pub fn with(&self, o: &Frame) -> Frame {
        let (x, y) = (self.x.min(o.x), self.y.min(o.y));
        Frame { x, y, w: self.right().max(o.right()) - x, h: self.bottom().max(o.bottom()) - y }
    }
}

fn far(a: Point, b: Point) -> f64 {
    let (x, y) = (f64::from(a.0 - b.0), f64::from(a.1 - b.1));
    (x * x + y * y).sqrt()
}

impl Shape {
    pub fn frame(&self) -> Frame {
        let start = (f32::MAX, f32::MAX, f32::MIN, f32::MIN);
        let (l, t, r, b) = self.lines.iter().flatten().fold(start, |(l, t, r, b), p| (l.min(p.0), t.min(p.1), r.max(p.0), b.max(p.1)));
        if r < l { Frame::default() } else { Frame { x: l, y: t, w: r - l, h: b - t } }
    }

    /// What it covers of the sheet; a line covers its length by its width.
    pub fn area(&self) -> f64 {
        let turned = |w: &Vec<Point>| {
            let next = w.iter().cycle().skip(1);
            w.iter().zip(next).map(|(p, q)| f64::from(p.0) * f64::from(q.1) - f64::from(q.0) * f64::from(p.1)).sum::<f64>() / 2.0
        };
        let a = if self.fill.is_some() { self.lines.iter().map(turned).sum::<f64>().abs() } else { 0.0 };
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
