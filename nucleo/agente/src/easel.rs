//! Turns a picture into what a hand does with a brush: few colors, the large areas first and with the thick brush, then around the edge
//! of each one in a single movement, and at last the thin lines. What comes later may cover what came before. Easel of src/Easel.cs,
//! with the same numbers, so that both draw the same lines. Nothing here touches a program: it is only the plan and its proof.

/// A picture, each dot as 0xRRGGBB, line by line.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Dots {
    pub wide: usize,
    pub high: usize,
    pub rgb: Vec<u32>,
}

/// One touch of the bucket, and every place it may reach. What is outside of it must never change.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Pour {
    pub x: usize,
    pub y: usize,
    pub reach: Vec<bool>,
}

/// One color with one width of brush, and every line that goes with it, each one a single touch of the brush: x, y, x, y and so on, in
/// the dots of the plan.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Coat {
    pub width: i32,
    pub ink: u32,
    pub lines: Vec<Vec<i32>>,
    /// Where the bucket is poured. Empty when it is all done with the brush.
    pub pours: Vec<Pour>,
    /// The same as the bucket with the brush, for the program that has none or when the place is not closed on the screen.
    pub instead: Vec<Coat>,
}

/// The longest side of a plan, and of the one of a drawing with small letters: a picture of that size keeps it.
pub const SIDE: usize = 640;
pub const SHARP: usize = 960;
/// How many lines a person has the patience to watch.
pub const MOST: usize = 2600;
const BROAD: i32 = 32;
const WHITE: u32 = 0xFF_FFFF;
const DX: [i32; 8] = [1, 1, 0, -1, -1, -1, 0, 1];
const DY: [i32; 8] = [0, 1, 1, 1, 0, -1, -1, -1];

type Point = (i32, i32);
/// What it took, the coats, and what is made after them.
type Way = (usize, Vec<Coat>, Vec<i32>, Vec<i32>);

pub struct Easel {
    pub wide: usize,
    pub high: usize,
    pub coats: Vec<Coat>,
    label: Vec<u8>,
    ink: Vec<u32>,
    made: Vec<i32>,
    /// The same as made, but only where the color is certain, in the middle of each line: the edge of a brush is soft, and a bucket goes
    /// through what is soft.
    core: Vec<i32>,
    pours: bool,
    blind: i32,
    /// The colors from here on are the thin parts of another one, `of`, with this thickness.
    bases: usize,
    thick: Vec<i32>,
    of: Vec<usize>,
}

fn part(c: u32, shift: u32) -> i32 {
    (c >> shift & 255) as i32
}

fn even(v: f64) -> i32 {
    v.round_ties_even() as i32
}

/// A color the way the eye tells it from another (OKLab), with the tint weighing more than the light.
fn eye(c: u32) -> [f64; 3] {
    let line = |v: i32| {
        let x = f64::from(v) / 255.0;
        if x > 0.04045 { ((x + 0.055) / 1.055).powf(2.4) } else { x / 12.92 }
    };
    let (x, y, z) = (line(part(c, 16)), line(part(c, 8)), line(part(c, 0)));
    let root = |v: f64| v.powf(1.0 / 3.0);
    let (l, m, s) = (root(0.4122 * x + 0.5363 * y + 0.0515 * z), root(0.2119 * x + 0.6807 * y + 0.1074 * z), root(0.0883 * x + 0.2817 * y + 0.6300 * z));
    [0.2105 * l + 0.7936 * m - 0.0041 * s, 1.6 * (1.9780 * l - 2.4286 * m + 0.4506 * s), 1.6 * (0.0259 * l + 0.7828 * m - 0.8087 * s)]
}

fn far(a: &[f64; 3], b: &[f64; 3]) -> f64 {
    let (x, y, z) = (a[0] - b[0], a[1] - b[1], a[2] - b[2]);
    x * x + y * y + z * z
}

/// How far one color is from another, for the eye.
pub fn apart(a: u32, b: u32) -> f64 {
    far(&eye(a), &eye(b))
}

/// How far they are in the numbers of the screen.
pub(crate) fn off(a: u32, b: u32) -> i32 {
    [16, 8, 0].iter().map(|s| (part(a, *s) - part(b, *s)).abs()).sum()
}

fn left(m: &[bool]) -> usize {
    m.iter().filter(|b| **b).count()
}

/// The size of the plan of a picture. With a key it is only a piece of a sheet, and is never made larger.
pub fn size(wide: usize, high: usize, key: bool) -> (usize, usize) {
    let long = wide.max(high).max(1);
    let side = if key { SIDE.min(long) } else if long == SHARP { SHARP } else { SIDE };
    let k = side as f64 / long as f64;
    let of = |v: usize| (even(v as f64 * k).max(16)) as usize;
    (of(wide), of(high))
}

/// The curves, added up from the middle to this distance.
fn cubic(t: f64) -> f64 {
    let a = t.abs().min(2.0);
    let v = if a <= 1.0 { a * (1.0 + a * a * (a / 4.0 - 2.0 / 3.0)) } else { 7.0 / 12.0 - (a * (a * (a * (a / 4.0 - 5.0 / 3.0) + 4.0) - 4.0) + 17.0 / 12.0) };
    v.copysign(t)
}

fn tent(t: f64) -> f64 {
    let a = t.abs().min(1.0);
    (a - a * a / 2.0).copysign(t)
}

/// For each dot of the new size, the first one of the old that counts, and how much it and the next ones do.
fn shares(from: usize, to: usize, curve: fn(f64) -> f64, middle: bool) -> Vec<(usize, Vec<f64>)> {
    let k = from as f64 / to as f64;
    let wide = k.max(1.0);
    let one = |i: usize| {
        let at = if middle { (i as f64 + 0.5) * k } else { i as f64 * k + 0.5 };
        let first = (at - 2.0 * wide - 1.0).max(0.0) as usize;
        let end = ((at + 2.0 * wide + 1.0) as usize + 1).min(from);
        (first, (first..end).map(|j| curve((j as f64 + 1.0 - at) / wide) - curve((j as f64 - at) / wide)).collect())
    };
    (0..to).map(one).collect()
}

impl Dots {
    /// The same in another size, over white, as the main program does it: each dot is what a cubic curve gathers around its middle. What
    /// is flat keeps its color. The curves and their places were measured in what Windows answers.
    pub fn sized(&self, wide: usize, high: usize) -> Dots {
        self.gathered(wide, high, cubic, true, true)
    }

    /// The same in another size with soft edges, to be looked at from far.
    pub fn soft(&self, wide: usize, high: usize) -> Dots {
        self.gathered(wide, high, tent, false, false)
    }

    /// The same, with each dot in the middle of what it stands for.
    pub(crate) fn centered(&self, wide: usize, high: usize) -> Dots {
        self.gathered(wide, high, tent, true, false)
    }

    /// `curve`: how much of it there is from the middle to here. What is outside of the picture is `white`, or does not count.
    fn gathered(&self, wide: usize, high: usize, curve: fn(f64) -> f64, middle: bool, white: bool) -> Dots {
        if (wide, high) == (self.wide, self.high) {
            return self.clone();
        }
        let (across, down) = (shares(self.wide, wide, curve, middle), shares(self.high, high, curve, middle));
        let mut rows = vec![[0.0; 3]; wide * self.high];
        for (y, row) in self.rgb.chunks(self.wide).enumerate() {
            for ((from, l), o) in across.iter().zip(&mut rows[y * wide..]) {
                for (c, k) in row[*from..].iter().zip(l) {
                    for (v, shift) in o.iter_mut().zip([16, 8, 0]) {
                        *v += f64::from(c >> shift & 255) * k;
                    }
                }
            }
        }
        let mut rgb = Vec::with_capacity(wide * high);
        for (top, l) in &down {
            let tall: f64 = l.iter().sum();
            for (x, (_, a)) in across.iter().enumerate() {
                let all = (tall * a.iter().sum::<f64>()).clamp(0.0, 1.0);
                let mut sum = [0.0; 3];
                for (row, k) in rows[top * wide..].chunks(wide).zip(l) {
                    for (s, v) in sum.iter_mut().zip(row[x]) {
                        *s += v * k;
                    }
                }
                let one = |s: f64| {
                    let s = s.clamp(0.0, 255.0 * all);
                    (if white { s + (1.0 - all) * 255.0 } else { s / all.max(1e-6) }).round() as u32
                };
                rgb.push(sum.iter().fold(0, |c, s| (c << 8) | one(*s).min(255)));
            }
        }
        Dots { wide, high, rgb }
    }

    /// Each n by n dots become one, the mean of them.
    pub(crate) fn less(&self, n: usize) -> Dots {
        let (wide, high, all) = (self.wide / n, self.high / n, (n * n) as u32);
        let dot = |i: usize| {
            let from = i / wide * n * self.wide + i % wide * n;
            let mut sum = [0; 3];
            for y in 0..n {
                for c in &self.rgb[from + y * self.wide..from + y * self.wide + n] {
                    sum = [sum[0] + (c >> 16 & 255), sum[1] + (c >> 8 & 255), sum[2] + (c & 255)];
                }
            }
            sum.iter().fold(0, |c, s| (c << 8) | ((s + all / 2) / all))
        };
        Dots { wide, high, rgb: (0..wide * high).map(dot).collect() }
    }

    /// A part of it. What is outside is left out.
    pub fn piece(&self, x: usize, y: usize, wide: usize, high: usize) -> Dots {
        let (wide, high) = (wide.min(self.wide - x.min(self.wide)), high.min(self.high - y.min(self.high)));
        Dots { wide, high, rgb: (y..y + high).flat_map(|v| &self.rgb[v * self.wide + x..v * self.wide + x + wide]).copied().collect() }
    }

    /// Another one over it, from this corner on.
    pub fn put(&mut self, o: &Dots, x: usize, y: usize) {
        let wide = o.wide.min(self.wide.saturating_sub(x));
        for v in 0..o.high.min(self.high.saturating_sub(y)) {
            let to = (y + v) * self.wide + x;
            self.rgb[to..to + wide].copy_from_slice(&o.rgb[v * o.wide..v * o.wide + wide]);
        }
    }

    fn at(&self, x: usize, y: usize) -> u32 {
        self.rgb[y.min(self.high - 1) * self.wide + x.min(self.wide - 1)]
    }
}

/// The plan with as much detail as fits in the number of lines a person has the patience to watch. `key` is the color that stands for
/// what must not be touched; `covered`: the sheet is not white, so white has to be painted too. None for a picture with nothing in it.
pub fn plan(picture: &Dots, key: Option<u32>, covered: bool) -> Option<Easel> {
    if picture.wide == 0 || picture.high == 0 || picture.rgb.len() != picture.wide * picture.high {
        return None;
    }
    let (wide, high) = size(picture.wide, picture.high, key.is_some());
    let dots = picture.sized(wide, high);
    let mut last = None;
    for (colors, thin) in [(38, 8), (18, 14), (12, 24), (8, 0)] {
        let e = Easel::make(&dots, colors, thin, key, covered);
        let good = e.count() <= MOST && e.full() <= MOST * 3 / 2;
        last = Some(e);
        if good {
            break;
        }
    }
    last
}

impl Easel {
    pub fn count(&self) -> usize {
        self.coats.iter().map(|c| c.lines.len() + c.pours.len()).sum()
    }

    /// The most it takes, when the bucket cannot be used.
    pub fn full(&self) -> usize {
        self.plain().iter().map(|c| c.lines.len()).sum()
    }

    /// The same plan with only the brush.
    pub fn plain(&self) -> Vec<&Coat> {
        self.coats.iter().flat_map(|c| if c.pours.is_empty() { std::slice::from_ref(c) } else { &c.instead }).collect()
    }

    fn make(dots: &Dots, colors: usize, thin: usize, key: Option<u32>, covered: bool) -> Easel {
        let (wide, high) = (dots.wide, dots.high);
        let mut e = Easel { wide, high, coats: Vec::new(), label: Vec::new(), ink: Vec::new(), made: Vec::new(), core: Vec::new(), pours: false, blind: -2, bases: 0, thick: Vec::new(), of: Vec::new() };
        let mut tones = std::collections::HashSet::new();
        // What I drew has no noise to take away, and calming it would erase the shine of one eye and not of the other.
        let flat = !dots.rgb.iter().any(|v| tones.insert(*v) && tones.len() > 90);
        let raw = &dots.rgb;
        if flat { e.colors(raw, colors, true) } else { e.colors(&e.calm(raw), colors, false) }
        // What stands for "do not touch" has no thin parts to paint.
        let nearest = |ink: &[u32], key: u32| {
            let no = eye(key);
            (1..ink.len()).fold(0, |b, i| if far(&eye(ink[i]), &no) < far(&eye(ink[b]), &no) { i } else { b })
        };
        let none = key.map(|k| nearest(&e.ink, k));
        e.split(none);
        let (n, all) = (e.ink.len(), e.label.len());
        let (mut area, mut edge) = (vec![0usize; n], vec![0usize; n]);
        for (i, l) in e.label.iter().enumerate() {
            let (x, y) = (i % wide, i / wide);
            area[usize::from(*l)] += 1;
            if x == 0 || y == 0 || x == wide - 1 || y == high - 1 {
                edge[usize::from(*l)] += 1;
            }
        }
        let back = key.map_or_else(|| (1..n).fold(0, |b, i| if edge[i] > edge[b] { i } else { b }), |k| nearest(&e.ink, k));
        // White is already on the paper.
        let paper = key.is_some() || !covered && [16, 8, 0].iter().all(|s| part(e.ink[back], *s) > 225);
        let mut order: Vec<usize> = (0..n).filter(|i| area[*i] > 0 && *i != back).collect();
        // What is thin goes over what is thick, whatever the size.
        order.sort_by_key(|i| (*i >= e.bases, std::cmp::Reverse(area[*i])));
        if !paper {
            order.insert(0, back);
        }
        e.made = vec![if paper { back as i32 } else { -1 }; all];
        e.core = e.made.clone();
        e.pours = key.is_none() && !covered;
        // What is under a drawing that was there is not one color.
        e.blind = if key.is_some() { back as i32 } else if covered { -1 } else { -2 };
        // A color may go over the ones that come later, that will cover it, and never over the ones already done: so each one is finished
        // at once, and is chosen only once in the program.
        let turn: Vec<i32> = (0..n).map(|i| order.iter().position(|o| *o == i).map_or(-1, |p| p as i32)).collect();
        for (o, &c) in order.iter().enumerate() {
            // A large change, or a drawing over another one, begins with one color under all of it: over it the bucket works again.
            if o == 0 && if key.is_none() { covered } else { all - area[back] > 24_000 } {
                let mut whole: Vec<bool> = e.label.iter().map(|l| key.is_none() || usize::from(*l) != back).collect();
                // Away from what must not be touched: nothing would clean it there.
                if key.is_some() {
                    whole = e.shrink(&whole, 2);
                }
                let l = e.around(&whole, &whole, 1);
                e.lay(3, c, l);
                let l = e.rows(&whole, &whole, BROAD);
                e.lay(BROAD, c, l);
                let want: Vec<bool> = whole.iter().zip(&e.made).map(|(a, m)| *a && *m != c as i32).collect();
                let l = e.rows(&want, &whole, 12);
                e.lay(12, c, l);
                e.pours = true;
            }
            if c >= e.bases {
                e.thin(c, &turn, o);
                continue;
            }
            let mut want = e.missing(c);
            let mut may: Vec<bool> = e.label.iter().map(|l| turn[usize::from(*l)] >= o as i32).collect();
            // From here on all that is there is mine.
            if covered && key.is_none() && o == 1 {
                e.pours = true;
            }
            if e.pours {
                may = e.zone(&want, &may);
            }
            let much = left(&want);
            if much >= 150 && !(e.pours && e.bucket(c, &may)) {
                if much > 9000 {
                    let l = e.rows(&want, &may, BROAD);
                    e.lay(BROAD, c, l);
                }
                want = e.missing(c);
                if left(&want) >= 150 {
                    let l = e.rows(&want, &may, 12);
                    e.lay(12, c, l);
                }
            }
            want = e.missing(c);
            if left(&want) < 12 {
                // Few are left, and they may be seen.
                if thin > 0 {
                    e.last(c);
                }
                continue;
            }
            let l = e.edges(&e.shrink(&may, 1)).iter().filter(|w| w.len() >= 6).flat_map(|w| e.needed(w, &want)).map(|(w, round)| fewer(&smooth(&w, round))).collect();
            e.lay(3, c, l);
            want = e.missing(c);
            if left(&want) > 40 {
                let l = e.rows(&want, &may, 5);
                e.lay(5, c, l);
            }
            if thin == 0 {
                continue;
            }
            want = e.rest(c);
            let l = e.follow(&e.bone(&want), 4).iter().map(|w| fewer(&smooth(w, false))).collect();
            e.lay(2, c, l);
            e.last(c);
        }
        if thin > 0 {
            e.fine(raw, if flat { thin.max(14) } else { thin }, if key.is_none() { None } else { Some(back) }, flat);
        }
        e
    }

    /// Where a color should be and is not.
    fn missing(&self, c: usize) -> Vec<bool> {
        self.label.iter().zip(&self.made).map(|(l, m)| usize::from(*l) == c && *m != c as i32).collect()
    }

    /// The joints between the bricks and the wall in the shade have the same color, and are not the same thing: the thin part of a color
    /// is painted after everything that is thick, as lines over a surface that is already done, and not as a hundred pieces around them.
    fn split(&mut self, none: Option<usize>) {
        let all = self.label.len();
        self.bases = self.ink.len();
        let mut lines = vec![false; all];
        for c in 0..self.bases {
            let m: Vec<bool> = self.label.iter().map(|l| usize::from(*l) == c).collect();
            let body = self.swell(&self.shrink(&m, 2), 2);
            for i in 0..all {
                lines[i] |= m[i] && !body[i];
            }
        }
        // Bricks with a line between them are one wall.
        for c in 0..self.bases {
            if self.ink.len() >= 250 {
                break;
            }
            let m: Vec<bool> = self.label.iter().map(|l| usize::from(*l) == c).collect();
            if left(&m) < 60 || Some(c) == none {
                continue;
            }
            let with: Vec<bool> = m.iter().zip(&lines).map(|(a, b)| *a || *b).collect();
            let mut fat = self.swell(&self.shrink(&with, 3), 4);
            self.knots(&m, &mut fat);
            let (mut slim, mut been, mut many) = (vec![false; all], vec![false; all], 0);
            for s in 0..all {
                if !m[s] || fat[s] || been[s] {
                    continue;
                }
                let piece = self.piece(s, &mut been, |i| m[i] && !fat[i]);
                let (l, r, t, b) = self.around_all(&piece);
                if piece.len() < 14 || (r - l).max(b - t) < 7 {
                    continue;
                }
                many += piece.len();
                for i in piece {
                    slim[i] = true;
                }
            }
            if many < 60 {
                continue;
            }
            let bone = left(&self.bone(&slim)).max(1);
            let next = self.ink.len() as u8;
            self.ink.push(self.ink[c]);
            self.of.push(c);
            self.thick.push(even(many as f64 / bone as f64 + 0.3).clamp(2, 6));
            for i in (0..all).filter(|i| slim[*i]) {
                self.label[i] = next;
            }
        }
    }

    /// Everything that is joined to this dot, also by the corners.
    fn piece(&self, from: usize, been: &mut [bool], is: impl Fn(usize) -> bool) -> Vec<usize> {
        let mut all = vec![from];
        been[from] = true;
        let mut j = 0;
        while j < all.len() {
            for u in self.near(all[j]) {
                if !been[u] && is(u) {
                    been[u] = true;
                    all.push(u);
                }
            }
            j += 1;
        }
        all
    }

    /// The eight around it, without the ones out of the picture.
    fn near(&self, i: usize) -> impl Iterator<Item = usize> + '_ {
        let (x, y) = ((i % self.wide) as i32, (i / self.wide) as i32);
        (0..8).filter_map(move |k| self.index(x + DX[k], y + DY[k]))
    }

    fn index(&self, x: i32, y: i32) -> Option<usize> {
        (x >= 0 && y >= 0 && x < self.wide as i32 && y < self.high as i32).then(|| y as usize * self.wide + x as usize)
    }

    fn has(&self, m: &[bool], x: i32, y: i32) -> bool {
        self.index(x, y).is_some_and(|i| m[i])
    }

    /// The left, the right, the top and the bottom of these.
    fn around_all(&self, l: &[usize]) -> (i32, i32, i32, i32) {
        l.iter().fold((self.wide as i32, 0, self.high as i32, 0), |(l, r, t, b), i| {
            let (x, y) = ((i % self.wide) as i32, (i / self.wide) as i32);
            (l.min(x), r.max(x), t.min(y), b.max(y))
        })
    }

    /// Where two lines cross, or one gets a little thicker, it is still a line: a lump with no real body, that touches what is thin, goes
    /// with it, and nobody draws a way around each one.
    fn knots(&self, m: &[bool], fat: &mut [bool]) {
        let (body, mut been) = (self.shrink(m, 4), vec![false; m.len()]);
        for s in 0..m.len() {
            if !m[s] || !fat[s] || been[s] {
                continue;
            }
            let all = self.piece(s, &mut been, |i| m[i] && fat[i]);
            let solid = all.iter().any(|i| body[*i]);
            let thin = all.iter().any(|i| self.near(*i).any(|u| m[u] && !fat[u]));
            if !solid && thin && all.len() < 200 {
                for i in all {
                    fat[i] = false;
                }
            }
        }
    }

    /// Places at this distance or nearer, in a square.
    fn swell(&self, m: &[bool], r: i32) -> Vec<bool> {
        let out: Vec<bool> = m.iter().map(|b| !b).collect();
        self.shrink(&out, r).into_iter().map(|b| !b).collect()
    }

    /// Only the places where the whole brush fits.
    fn shrink(&self, m: &[bool], r: i32) -> Vec<bool> {
        if r == 0 {
            return m.to_vec();
        }
        let (r, w, h) = (r as usize, self.wide, self.high);
        let (mut a, mut b) = (vec![false; m.len()], vec![false; m.len()]);
        for y in 0..h {
            let mut run = 0;
            for x in 0..w + r {
                run = if x >= w || m[y * w + x] { run + 1 } else { 0 };
                if x >= r {
                    a[y * w + x - r] = run > (2 * r).min(x);
                }
            }
        }
        for x in 0..w {
            let mut run = 0;
            for y in 0..h + r {
                run = if y >= h || a[y * w + x] { run + 1 } else { 0 };
                if y >= r {
                    b[(y - r) * w + x] = run > (2 * r).min(y);
                }
            }
        }
        b
    }

    /// What is thin is done in two ways, along its middle and along its borders, and the one with fewer lines stays: the joints of a wall
    /// ask for the first, a drawing to color and a tuft of grass for the second.
    fn thin(&mut self, c: usize, turn: &[i32], o: usize) {
        let own: Vec<bool> = self.label.iter().map(|l| usize::from(*l) == c).collect();
        let (was, sure, from) = (self.made.clone(), self.core.clone(), self.coats.len());
        let mut best: Option<Way> = None;
        for way in 0..2 {
            (self.made, self.core) = (was.clone(), sure.clone());
            let want = self.missing(c);
            if way == 0 {
                self.along(c, &want, self.thick[c - self.bases], turn, o);
            } else {
                let l = self.around(&own, &want, 1);
                self.lay(3, c, l);
            }
            let l = self.follow(&self.bone(&self.rest(c)), 5).iter().map(|w| fewer(&smooth(w, false))).collect();
            self.lay(2, c, l);
            self.last(c);
            let new = self.coats.split_off(from);
            let n = new.iter().map(|c| c.lines.len()).sum();
            if best.as_ref().is_none_or(|b| n < b.0) {
                best = Some((n, new, std::mem::take(&mut self.made), std::mem::take(&mut self.core)));
            }
        }
        if let Some((_, new, made, core)) = best {
            (self.made, self.core) = (made, core);
            self.coats.extend(new);
        }
    }

    /// Along the middle of what is thin, one line for each.
    fn along(&mut self, c: usize, want: &[bool], most: i32, turn: &[i32], o: usize) {
        let mut by: Vec<Vec<Vec<i32>>> = vec![Vec::new(); 8];
        let (mut mark, mut n) = (vec![0; self.label.len()], 0);
        for way in self.follow(&self.bone(want), 3) {
            let l = fewer(&smooth(&way, false));
            let (x0, x1, y0, y1) = self.reach(&l, 5);
            let mut w = (most + 1).min(6);
            // The thickest that stays on the line: the hole of a letter is not filled.
            while w > 2 {
                n += 1;
                self.stamp(&mut mark, &l, w, n);
                let (mut all, mut bad) = (0, 0);
                for y in y0..=y1 {
                    for i in y * self.wide + x0..=y * self.wide + x1 {
                        if mark[i] == n {
                            all += 1;
                            bad += i32::from(turn[usize::from(self.label[i])] < o as i32);
                        }
                    }
                }
                if f64::from(bad) <= f64::from(all) * 0.19 {
                    break;
                }
                w -= 1;
            }
            by[w as usize].push(l);
        }
        for w in (2..8).rev() {
            let l = std::mem::take(&mut by[w]);
            self.lay(w as i32, c, l);
        }
    }

    /// The box of a line with this much around it, inside the picture.
    fn reach(&self, l: &[i32], more: i32) -> (usize, usize, usize, usize) {
        let (w, h) = (self.wide as i32, self.high as i32);
        let (mut x0, mut x1, mut y0, mut y1) = (w, 0, h, 0);
        for p in l.as_chunks::<2>().0 {
            (x0, x1, y0, y1) = (x0.min(p[0]), x1.max(p[0]), y0.min(p[1]), y1.max(p[1]));
        }
        ((x0 - more).max(0) as usize, (x1 + more).min(w - 1) as usize, (y0 - more).max(0) as usize, (y1 + more).min(h - 1) as usize)
    }

    /// Where a color is laid when there is a bucket: its own place, the thin lines that go over it, and two dots into the neighbors that
    /// come later and cover them. Nobody paints the middle of another one, so that it is still one single color when its turn comes.
    fn zone(&self, want: &[bool], may: &[bool]) -> Vec<bool> {
        let (near, far) = (self.swell(want, 2), self.swell(want, 4));
        (0..want.len()).map(|i| may[i] && (near[i] || far[i] && usize::from(self.label[i]) >= self.bases)).collect()
    }

    /// What is there is bare paper, or a color that none of the areas near it has.
    fn strange(&self, i: usize) -> bool {
        let (x, y, own) = ((i % self.wide) as i32, (i / self.wide) as i32, self.made[i]);
        own < 0 || !(-2..3).any(|dy| (-2..3).any(|dx| self.index(x + dx, y + dy).is_some_and(|u| i32::from(self.label[u]) == own)))
    }

    /// What is still missing of a color, without the single row of dots beside what already has it: nobody sees that one, and it would
    /// take a hundred lines. Only what has the color of the neighbor passes for its border: bare paper, or what was laid under
    /// everything, is seen.
    fn rest(&self, c: usize) -> Vec<bool> {
        let (w, own) = (self.wide, c as i32);
        let is = |i: usize| self.made[i] == own;
        let beside = |i: usize| !i.is_multiple_of(w) && is(i - 1) || i % w < w - 1 && is(i + 1) || i >= w && is(i - w) || i + w < self.made.len() && is(i + w);
        (0..self.label.len()).map(|i| usize::from(self.label[i]) == c && !is(i) && (!beside(i) || self.strange(i))).collect()
    }

    /// The small leftovers, and again what one touch did not reach of them, while it is something that is seen.
    fn last(&mut self, c: usize) {
        for turn in 0..3 {
            let mut want = self.rest(c);
            if turn > 0 {
                (0..want.len()).for_each(|i| want[i] = want[i] && self.strange(i));
            }
            let l = self.dabs(&want);
            if l.is_empty() {
                return;
            }
            self.lay(2, c, l);
        }
    }

    /// The middle of a nostril, that the brush went around and did not reach: one touch.
    fn dabs(&self, want: &[bool]) -> Vec<Vec<i32>> {
        // Over another drawing even one dot of the old color is seen.
        let seen = |i: &usize| self.made[*i] < 0 || self.blind != -2 && self.strange(*i);
        let (mut been, mut o) = (vec![false; want.len()], Vec::new());
        for i in 0..want.len() {
            if !want[i] || been[i] {
                continue;
            }
            let all = self.piece(i, &mut been, |u| want[u]);
            let few = all.len() < 6 && !all.iter().any(seen);
            if few && all.len() < 4 {
                continue;
            }
            let (l, r, t, b) = self.around_all(&all);
            if (r - l).min(b - t) < 1 && few || r - l > 8 || b - t > 8 {
                continue;
            }
            let (cx, cy) = ((l + r + 1) / 2, (t + b + 1) / 2);
            o.push(if r - l > 4 { vec![l + 1, cy, r, cy] } else if b - t > 4 { vec![cx, t + 1, cx, b] } else { vec![cx, cy, cx, cy] });
        }
        o
    }

    /// Of the way around an area, only what is next to where this color is missing. true: all of it, back to where it began.
    fn needed(&self, way: &[Point], want: &[bool]) -> Vec<(Vec<Point>, bool)> {
        let n = way.len();
        let mut on = vec![false; n];
        for (i, p) in way.iter().enumerate() {
            if (-2..3).any(|dy| (-2..3).any(|dx| self.has(want, p.0 + dx, p.1 + dy))) {
                for j in 0..7 {
                    // Three before it and three after it, around the way.
                    on[(i + j + 4 * n - 3) % n] = true;
                }
            }
        }
        let Some(first) = on.iter().position(|o| !o) else { return vec![(way.to_vec(), true)] };
        let (mut o, mut run) = (Vec::new(), Vec::new());
        for k in 0..=n {
            let i = (first + k) % n;
            if on[i] && k < n {
                run.push(way[i]);
            } else if !run.is_empty() {
                o.push((std::mem::take(&mut run), false));
            }
        }
        o
    }

    fn lay(&mut self, w: i32, c: usize, lines: Vec<Vec<i32>>) {
        if lines.is_empty() {
            return;
        }
        let (mut made, mut core) = (std::mem::take(&mut self.made), std::mem::take(&mut self.core));
        for l in &lines {
            self.stamp(&mut made, l, w, c as i32);
            self.stamp(&mut core, l, (w - 1).max(2), c as i32);
        }
        (self.made, self.core) = (made, core);
        self.coats.push(Coat { width: w, ink: self.ink[c], lines, ..Coat::default() });
    }

    fn around(&self, may: &[bool], want: &[bool], deep: i32) -> Vec<Vec<i32>> {
        let ways = self.edges(&self.shrink(may, deep));
        let mut l: Vec<Vec<i32>> = ways.iter().filter(|w| w.len() >= 6).flat_map(|w| self.needed(w, want)).map(|(w, round)| fewer(&smooth(&w, round))).collect();
        for p in l.iter_mut().flat_map(|l| l.as_chunks_mut::<2>().0) {
            p[0] = p[0].min(self.wide as i32 - 1 - deep).max(deep);
            p[1] = p[1].min(self.high as i32 - 1 - deep).max(deep);
        }
        l
    }

    /// The line around, the bucket in the middle, and one more line on the inner side, where the soft edge of the first one met the old
    /// color. The bucket is only for a place that is proved to be closed: everything it could reach, with every line at its thinnest, is
    /// a place where this color may be. false: with so little to fill, or nothing closed, the brush is better.
    fn bucket(&mut self, c: usize, may: &[bool]) -> bool {
        let (was, sure, from, all, w) = (self.made.clone(), self.core.clone(), self.coats.len(), self.label.len(), self.wide);
        // All the way around, and not only where this color is missing: a line with a gap closes nothing.
        let l = self.around(may, may, 1);
        self.lay(3, c, l);
        let left_ = self.missing(c);
        let (mut seen, mut soft, mut mine, mut pours) = (vec![false; all], vec![false; all], vec![false; all], Vec::new());
        for s in 0..all {
            if !left_[s] || seen[s] || self.core[s] == self.blind {
                continue;
            }
            let v = self.core[s];
            let (mut todo, mut need, mut shut, mut j) = (vec![s], 0, true, 0);
            seen[s] = true;
            while j < todo.len() {
                let i = todo[j];
                let (x, y) = (i % w, i / w);
                shut &= may[i] && x > 0 && y > 0 && x < w - 1 && y < self.high - 1;
                need += usize::from(left_[i]);
                for u in [(x > 0).then(|| i - 1), (x < w - 1).then(|| i + 1), (y > 0).then(|| i.wrapping_sub(w)), (y < self.high - 1).then(|| i + w)].into_iter().flatten() {
                    if !seen[u] && self.core[u] == v {
                        seen[u] = true;
                        todo.push(u);
                    }
                }
                j += 1;
            }
            if !shut || need < 90 {
                continue;
            }
            let mut at = vec![false; all];
            for i in &todo {
                at[*i] = self.made[*i] == v;
            }
            let Some(spot) = [14, 7, 4, 2].into_iter().find_map(|r| self.middle(&self.shrink(&at, r))) else { continue };
            let mut reach = vec![false; all];
            for i in todo {
                reach[i] = true;
                if self.made[i] == v { mine[i] = true } else { soft[i] = true }
            }
            pours.push(Pour { x: spot % w, y: spot / w, reach });
        }
        if !pours.is_empty() {
            let (now, nows, before) = (self.made.clone(), self.core.clone(), self.coats.len());
            let mut left_: Vec<bool> = (0..all).map(|i| left_[i] && mine[i]).collect();
            for (width, least) in [(BROAD, 9001), (12, 150), (5, 41)] {
                if width != BROAD {
                    for (l, m) in left_.iter_mut().zip(&self.made) {
                        *l &= *m != c as i32;
                    }
                }
                if left(&left_) >= least {
                    let l = self.rows(&left_, may, width);
                    self.lay(width, c, l);
                }
            }
            let brush = self.coats.split_off(before);
            let lines: usize = brush.iter().map(|b| b.lines.len()).sum();
            (self.made, self.core) = (now, nows);
            let ring = self.around(may, &soft, 3);
            if lines >= pours.len() + ring.len() + 8 {
                for i in (0..all).filter(|i| mine[*i]) {
                    self.made[i] = c as i32;
                    self.core[i] = c as i32;
                }
                self.coats.push(Coat { width: 5, ink: self.ink[c], pours, instead: brush, ..Coat::default() });
                self.lay(5, c, ring);
                return true;
            }
        }
        (self.made, self.core) = (was, sure);
        self.coats.truncate(from);
        false
    }

    /// The dot of these that is nearest to the middle of all of them.
    fn middle(&self, m: &[bool]) -> Option<usize> {
        let (mut mx, mut my, mut many) = (0.0, 0.0, 0.0);
        let at = |i: usize| ((i % self.wide) as f64, (i / self.wide) as f64);
        for i in (0..m.len()).filter(|i| m[*i]) {
            let (x, y) = at(i);
            (mx, my, many) = (mx + x, my + y, many + 1.0);
        }
        let mut best = None;
        for i in (0..m.len()).filter(|i| m[*i]) {
            let (x, y) = at(i);
            let (dx, dy) = (x - mx / many, y - my / many);
            let d = dx * dx + dy * dy;
            if best.is_none_or(|(b, _)| d < b) {
                best = Some((d, i));
            }
        }
        best.map(|(_, i)| i)
    }

    /// The string of a balloon, the spokes of a wheel: calming the picture erased them, so it is looked at once more, against what is
    /// painted. Each line has one color from end to end.
    fn fine(&mut self, raw: &[u32], least: usize, never: Option<usize>, flat: bool) {
        let (eyes, white): (Vec<[f64; 3]>, _) = (self.ink.iter().map(|c| eye(*c)).collect(), eye(WHITE));
        let mut miss: Vec<bool> = raw.iter().zip(&self.made).map(|(r, m)| far(&eye(*r), usize::try_from(*m).map_or(&white, |m| &eyes[m])) > 0.006).collect();
        let thick: Vec<bool> = self.shrink(&miss, 2).iter().map(|b| !b).collect();
        for (m, f) in miss.iter_mut().zip(self.shrink(&thick, 3)) {
            *m &= f;
        }
        let mut by: Vec<Vec<Vec<i32>>> = vec![Vec::new(); self.ink.len()];
        for way in self.follow(&self.bone(&miss), least) {
            let at = |p: &Point| p.1 as usize * self.wide + p.0 as usize;
            let middle = |shift: u32| {
                let sharp = |p: &Point| {
                    let own = part(raw[at(p)], shift);
                    let near: Vec<i32> = (-1..2).flat_map(|dy| (-1..2).map(move |dx| (dx, dy))).filter_map(|(dx, dy)| self.index(p.0 + dx, p.1 + dy)).map(|i| part(raw[i], shift)).collect();
                    let mean = f64::from(near.iter().sum::<i32>()) / near.len() as f64;
                    ((f64::from(own) + 0.6 * (f64::from(own) - mean)) as i32).clamp(0, 255)
                };
                let mut v: Vec<i32> = way.iter().map(sharp).collect();
                v.sort_unstable();
                v[v.len() / 2] as u32
            };
            let is = eye(middle(16) << 16 | middle(8) << 8 | middle(0));
            let mut c = (1..eyes.len()).fold(0, |b, j| if far(&eyes[j], &is) < far(&eyes[b], &is) { j } else { b });
            let base = |i: usize| if i < self.bases { i } else { self.of[i - self.bases] };
            // Flat colors are known, there is nothing to guess.
            if flat {
                let mut n = vec![0usize; eyes.len()];
                for p in &way {
                    n[base(usize::from(self.label[at(p)]))] += 1;
                }
                c = (0..n.len()).fold(c, |b, j| if n[j] > n[b] { j } else { b });
                if n[c] * 2 < way.len() {
                    continue;
                }
            }
            let has = way.iter().filter_map(|p| usize::try_from(self.made[at(p)]).ok()).filter(|on| *on == c || *on >= self.bases && self.of[*on - self.bases] == c).count();
            if Some(c) != never && has as f64 <= way.len() as f64 * 0.6 {
                by[c].push(fewer(&smooth(&way, false)));
            }
        }
        for (c, l) in by.into_iter().enumerate() {
            self.lay(2, c, l);
        }
    }

    /// Walks around every area, and around the holes in it too, until it is back where it began.
    fn edges(&self, m: &[bool]) -> Vec<Vec<Point>> {
        let (mut been, mut o) = (vec![false; m.len()], Vec::new());
        for start in 0..m.len() {
            let (x, y) = ((start % self.wide) as i32, (start / self.wide) as i32);
            if !m[start] || been[start] || self.has(m, x - 1, y) {
                continue;
            }
            been[start] = true;
            let (mut way, mut px, mut py, mut d, mut first) = (vec![(x, y)], x, y, 4, None);
            for _ in 0..20_000 {
                let Some(e) = (1..9).map(|k| (d + k) % 8).find(|e| self.has(m, px + DX[*e], py + DY[*e])) else { break };
                if (px, py) == (x, y) && Some(e) == first {
                    break;
                }
                first.get_or_insert(e);
                (px, py, d) = (px + DX[e], py + DY[e], (e + 4) % 8);
                way.push((px, py));
                if !self.has(m, px - 1, py) {
                    been[py as usize * self.wide + px as usize] = true;
                }
            }
            o.push(way);
        }
        o
    }

    /// Peels the shape from both sides until only the middle of it is left (Zhang and Suen).
    fn bone(&self, m: &[bool]) -> Vec<bool> {
        const NEAR: [Point; 8] = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];
        let mut o = m.to_vec();
        let mut on: Vec<usize> = (0..m.len()).filter(|i| m[*i]).collect();
        let mut more = true;
        while more {
            more = false;
            for turn in 0..2 {
                let gone: Vec<usize> = on
                    .iter()
                    .copied()
                    .filter(|i| {
                        let (x, y) = ((i % self.wide) as i32, (i / self.wide) as i32);
                        let q = NEAR.map(|(u, v)| self.has(&o, x + u, y + v));
                        let n = left(&q);
                        let steps = (0..8).filter(|k| !q[*k] && q[(k + 1) % 8]).count();
                        let keeps = if turn == 0 { q[0] && q[2] && q[4] || q[2] && q[4] && q[6] } else { q[0] && q[2] && q[6] || q[0] && q[4] && q[6] };
                        (2..=6).contains(&n) && steps == 1 && !keeps
                    })
                    .collect();
                more |= !gone.is_empty();
                for i in gone {
                    o[i] = false;
                }
                on.retain(|i| o[*i]);
            }
        }
        o
    }

    /// The lines of the bones, from end to end. Where they cross, it goes on as straight as it can.
    fn follow(&self, m: &[bool], least: usize) -> Vec<Vec<Point>> {
        let mut left = m.to_vec();
        let (ends, rest): (Vec<usize>, Vec<usize>) = (0..m.len()).filter(|i| m[*i]).partition(|i| self.near(*i).filter(|u| m[*u]).count() == 1);
        let mut o = Vec::new();
        for start in ends.into_iter().chain(rest) {
            if !std::mem::replace(&mut left[start], false) {
                continue;
            }
            let mut way = vec![((start % self.wide) as i32, (start / self.wide) as i32)];
            loop {
                let (p, was) = (way[way.len() - 1], way[way.len().saturating_sub(6)]);
                let (mut best, mut many) = (None::<(usize, f64)>, 0);
                for k in (0..8).filter(|k| self.has(&left, p.0 + DX[*k], p.1 + DY[*k])) {
                    many += 1;
                    let ahead = f64::from((p.0 - was.0) * DX[k] + (p.1 - was.1) * DY[k]) / f64::from(DX[k] * DX[k] + DY[k] * DY[k]).sqrt();
                    if best.is_none_or(|(_, top)| ahead > top) {
                        best = Some((k, ahead));
                    }
                }
                let Some((k, _)) = best else { break };
                if many == 2 {
                    for k in [(k + 1) % 8, (k + 7) % 8] {
                        if let Some(i) = self.index(p.0 + DX[k], p.1 + DY[k]) {
                            left[i] = false;
                        }
                    }
                }
                let to = (p.0 + DX[k], p.1 + DY[k]);
                way.push(to);
                left[to.1 as usize * self.wide + to.0 as usize] = false;
            }
            if way.len() >= least {
                o.push(way);
            }
        }
        o
    }

    /// Each dot becomes the middle one of its neighbors: noise goes away and the edges stay.
    fn calm(&self, p: &[u32]) -> Vec<u32> {
        let (w, h) = (self.wide as i32, self.high as i32);
        let one = |i: usize| {
            let (x, y) = ((i % self.wide) as i32, (i / self.wide) as i32);
            let near: [u32; 25] = std::array::from_fn(|n| p[((y + n as i32 / 5 - 2).clamp(0, h - 1) * w + (x + n as i32 % 5 - 2).clamp(0, w - 1)) as usize]);
            [16, 8, 0].iter().fold(0, |all, shift| {
                let mut v = near.map(|c| c >> shift & 255);
                v.sort_unstable();
                all | v[12] << shift
            })
        };
        (0..p.len()).map(one).collect()
    }

    /// The colors of something drawn here are known, and each one stays exactly what it is: a post is not painted with the color of a roof
    /// because the two are alike, and does not change when the roof does. Only when there are more than fit does one that has little of
    /// it go with the nearest.
    fn own(&mut self, p: &[u32], most: usize) {
        let mut many = std::collections::HashMap::<u32, usize>::new();
        p.iter().for_each(|c| *many.entry(*c).or_default() += 1);
        let mut all: Vec<(u32, usize)> = many.into_iter().collect();
        all.sort_by(|a, b| b.1.cmp(&a.1).then(a.0.cmp(&b.0)));
        let q: Vec<[f64; 3]> = all.iter().map(|c| eye(c.0)).collect();
        let few = p.len() as f64 * 0.0002;
        let mut mid = vec![0];
        let mut gap: Vec<f64> = q.iter().map(|c| far(c, &q[0])).collect();
        while mid.len() < most {
            let (mut at, mut best) = (None, 0.0);
            for (i, (_, n)) in all.iter().enumerate().take_while(|(_, c)| c.1 as f64 > few) {
                let s = gap[i] * (*n as f64).sqrt();
                if gap[i] > 0.0007 && s > best {
                    (best, at) = (s, Some(i));
                }
            }
            let Some(at) = at else { break };
            mid.push(at);
            for (g, c) in gap.iter_mut().zip(&q) {
                *g = g.min(far(c, &q[at]));
            }
        }
        let nearest = |c: &[f64; 3]| (1..mid.len()).fold(0, |b, j| if far(c, &q[mid[j]]) < far(c, &q[mid[b]]) { j } else { b }) as u8;
        let to: std::collections::HashMap<u32, u8> = all.iter().zip(&q).map(|(c, e)| (c.0, nearest(e))).collect();
        self.ink = mid.iter().map(|i| all[*i].0).collect();
        self.label = p.iter().map(|c| to[c]).collect();
    }

    /// The colors most different from each other that take up some room, and not the most common ones: a thin branch stays brown.
    fn colors(&mut self, p: &[u32], most: usize, flat: bool) {
        // Few colors, and in areas of one color: grain is not a drawing.
        if flat && p.windows(2).filter(|w| w[0] == w[1]).count() as f64 > p.len() as f64 * 0.8 {
            self.own(p, most);
            return;
        }
        let bin = |c: u32| ((c >> 19 & 31) << 10 | (c >> 11 & 31) << 5 | c >> 3 & 31) as usize;
        let mut many = vec![0usize; 32_768];
        for c in p {
            many[bin(*c)] += 1;
        }
        let bins: Vec<usize> = (0..many.len()).filter(|i| many[*i] > 0).collect();
        let q: Vec<[f64; 3]> = bins.iter().map(|b| (*b as u32, 4)).map(|(b, h)| eye(((b >> 10) * 8 + h) << 16 | ((b >> 5 & 31) * 8 + h) << 8 | ((b & 31) * 8 + h))).collect();
        let top = (0..q.len()).fold(0, |t, i| if many[bins[i]] > many[bins[t]] { i } else { t });
        let mut mid = vec![q[top]];
        let mut gap: Vec<f64> = q.iter().map(|c| far(c, &mid[0])).collect();
        let few = p.len() as f64 * 0.0002;
        while mid.len() < most {
            let (mut at, mut best) = (None, 0.0);
            for i in 0..q.len() {
                let n = many[bins[i]] as f64;
                let s = gap[i] * n.sqrt();
                if n > few && s > best {
                    (best, at) = (s, Some(i));
                }
            }
            let Some(at) = at.filter(|at| gap[*at] >= 0.0012) else { break };
            mid.push(q[at]);
            for i in 0..q.len() {
                gap[i] = gap[i].min(far(&q[i], &q[at]));
            }
        }
        let mut to = vec![0; q.len()];
        for round in 0..13 {
            let mut sum = vec![[0.0; 4]; mid.len()];
            for (i, c) in q.iter().enumerate() {
                let (mut near, mut d) = (0, f64::MAX);
                for (j, m) in mid.iter().enumerate() {
                    let f = far(c, m);
                    if f < d {
                        (d, near) = (f, j);
                    }
                }
                to[i] = near;
                let n = many[bins[i]] as f64;
                for t in 0..3 {
                    sum[near][t] += c[t] * n;
                }
                sum[near][3] += n;
            }
            if round < 12 {
                for (m, s) in mid.iter_mut().zip(&sum).filter(|(_, s)| s[3] > 0.0) {
                    *m = [s[0] / s[3], s[1] / s[3], s[2] / s[3]];
                }
            }
        }
        let mut names = vec![0u8; 32_768];
        for (b, t) in bins.iter().zip(&to) {
            names[*b] = *t as u8;
        }
        let raw: Vec<u8> = p.iter().map(|c| names[bin(*c)]).collect();
        let mut tone = vec![[0u64; 4]; mid.len()];
        for (c, l) in p.iter().zip(&raw) {
            let t = &mut tone[usize::from(*l)];
            for (v, shift) in t.iter_mut().zip([16, 8, 0]) {
                *v += u64::from(c >> shift & 255);
            }
            t[3] += 1;
        }
        self.ink = tone.iter().map(|t| t[..3].iter().fold(0, |c, v| c << 8 | ((v + t[3].max(1) / 2) / t[3].max(1)) as u32)).collect();
        // The one that most of the neighbors have.
        self.label = (0..p.len())
            .map(|i| {
                let (x, y, mut vote) = ((i % self.wide) as i32, (i / self.wide) as i32, vec![0; self.ink.len()]);
                for u in (-2..3).flat_map(|j| (-2..3).map(move |i| (i, j))).filter_map(|(u, v)| self.index(x + u, y + v)) {
                    vote[usize::from(raw[u])] += 1;
                }
                (0..vote.len()).fold(usize::from(raw[i]), |win, j| if vote[j] > vote[win] { j } else { win }) as u8
            })
            .collect();
    }

    /// Lines side by side, there and back like a hand does. They begin and end where the color is missing, and only go through where it
    /// may be.
    fn rows(&self, want: &[bool], may: &[bool], w: i32) -> Vec<Vec<i32>> {
        let (wide, high) = (self.wide as i32, self.high as i32);
        let (r, step) = (w / 2, if w < 5 { (w - 1).max(1) } else { w - 2 });
        let (ok, mut o) = (self.shrink(may, r), Vec::new());
        let row = |y: i32| (y * wide) as usize;
        for (n, y) in (r..high - r).step_by(step as usize).enumerate() {
            let mut x = 0;
            while x < wide {
                if !ok[row(y) + x as usize] {
                    x += 1;
                    continue;
                }
                let a = x;
                while x < wide && ok[row(y) + x as usize] {
                    x += 1;
                }
                let b = x - 1;
                let miss = |u: &i32| ((y - step / 2).max(0)..=(y + step / 2).min(high - 1)).any(|v| want[row(v) + *u as usize]);
                let there: Vec<i32> = ((a - r).max(0)..=(b + r).min(wide - 1)).filter(miss).collect();
                if (there.len() as i32) < (w / 3).max(2) {
                    continue;
                }
                let mut from = there[0].max(a).min(b);
                let mut to = there[there.len() - 1].min(b).max(from);
                // The round tip of the brush stays inside: past the side of the picture it leaves waves.
                if wide > 4 * r {
                    from = from.min(wide - r).max(r - 1);
                    to = to.min(wide - r).max(from);
                }
                o.push(if n % 2 == 0 { vec![from, y, to, y] } else { vec![to, y, from, y] });
            }
        }
        o
    }

    fn stamp<T: Copy>(&self, on: &mut [T], l: &[i32], w: i32, c: T) {
        let r = f64::from(w) / 2.0;
        let (deep, top) = (r as i32, if w == 2 { 0 } else { r as i32 });
        for at in (0..l.len().saturating_sub(3)).step_by(2) {
            let (from, to) = ((l[at], l[at + 1]), (l[at + 2], l[at + 3]));
            let n = (to.0 - from.0).abs().max((to.1 - from.1).abs());
            let go = |a: i32, b: i32, i: i32| if n == 0 { a } else { even(f64::from(a) + f64::from(b - a) * f64::from(i) / f64::from(n)) };
            for i in 0..=n {
                let (cx, cy) = (go(from.0, to.0, i), go(from.1, to.1, i));
                for dy in -deep..=top {
                    let y = cy + dy;
                    if y < 0 || y >= self.high as i32 {
                        continue;
                    }
                    let half = if w == 2 { 1 } else { (r * r - f64::from(dy * dy)).max(0.0).sqrt() as i32 };
                    let (a, b) = ((cx - half).max(0), (cx + if w == 2 { 0 } else { half }).min(self.wide as i32 - 1));
                    if a <= b {
                        let row = y as usize * self.wide;
                        on[row + a as usize..=row + b as usize].fill(c);
                    }
                }
            }
        }
    }

    // ---- what it should look like, and what came out of it

    /// How it should look when the last line is done, over a paper of this color.
    fn on(&self, paper: u32) -> Vec<u32> {
        let mut on = vec![paper; self.wide * self.high];
        for c in &self.coats {
            for l in &c.lines {
                self.stamp(&mut on, l, c.width, c.ink);
            }
            for p in &c.pours {
                let v = on[p.y * self.wide + p.x];
                for (o, _) in on.iter_mut().zip(&p.reach).filter(|(o, r)| **r && **o == v) {
                    *o = c.ink;
                }
            }
        }
        on
    }

    pub fn show(&self, paper: u32) -> Dots {
        Dots { wide: self.wide, high: self.high, rgb: self.on(paper) }
    }

    /// A pour goes this far, with the two dots that a soft edge takes.
    fn by(&self, p: &Pour, x: i32, y: i32) -> bool {
        (-2..3).any(|j| (-2..3).any(|i| self.has(&p.reach, x + i, y + j)))
    }

    /// Is this place really closed on the screen? The bucket is poured first in a photo of it, the way the program would do it and also as
    /// if it went through colors that are almost the same; if it gets anywhere it should not, it is not poured. `shot` is the screen,
    /// `at` where the plan begins in it, and `k` how many dots of the screen one of the plan takes.
    pub fn closed(&self, p: &Pour, shot: &Dots, k: f64, at: Point) -> bool {
        let (w, h) = (shot.wide as i32, shot.high as i32);
        let (sx, sy) = (at.0 + (p.x as f64 * k) as i32, at.1 + (p.y as f64 * k) as i32);
        if sx < 0 || sy < 0 || sx >= w || sy >= h {
            return false;
        }
        let start = (sy * w + sx) as usize;
        let own = shot.rgb[start];
        [0, 36].into_iter().all(|most| {
            let (mut been, mut todo, mut j) = (vec![false; shot.rgb.len()], vec![start], 0);
            been[start] = true;
            while j < todo.len() {
                let (x, y) = (todo[j] as i32 % w, todo[j] as i32 / w);
                let there = |v: i32, from: i32| (f64::from(v - from) / k).floor() as i32;
                if x == 0 || y == 0 || x == w - 1 || y == h - 1 || !self.by(p, there(x, at.0), there(y, at.1)) {
                    return false;
                }
                for u in [todo[j] - 1, todo[j] + 1, todo[j] - shot.wide, todo[j] + shot.wide] {
                    if !been[u] && off(shot.rgb[u], own) <= most {
                        been[u] = true;
                        todo.push(u);
                    }
                }
                j += 1;
            }
            todo.len() >= 24
        })
    }

    /// What the bucket did, from two photos of the same place.
    pub fn poured(&self, c: &Coat, was: &Dots, now: &Dots, k: f64, at: Point) -> Poured {
        let (mut all, mut yes, mut bad) = (0, 0, 0);
        for (i, (a, b)) in was.rgb.iter().zip(&now.rgb).enumerate() {
            let there = |v: usize, from: i32| (f64::from(v as i32 - from) / k).floor() as i32;
            let (x, y) = (there(i % was.wide, at.0), there(i / was.wide, at.1));
            if c.pours.iter().any(|p| self.has(&p.reach, x, y)) {
                all += 1;
                yes += i32::from(off(*b, c.ink) < 40);
            } else if off(*a, *b) > 40 && !c.pours.iter().any(|p| self.by(p, x, y)) {
                bad += 1;
            }
        }
        match (bad, yes) {
            (41.., _) => Poured::Out,
            (_, y) if f64::from(y) < f64::from(all) * 0.9 => Poured::Not,
            _ => Poured::Well,
        }
    }

    /// The part of the picture that ended up with its own color on the screen, from 0 to 1. The white of the paper does not count, or an
    /// almost empty sheet would look right. `shot` is the place where it was painted.
    pub fn alike(&self, shot: &Dots) -> f64 {
        let (on, mut yes, mut all) = (self.on(WHITE), 0, 0);
        for y in (4..self.high).step_by(9) {
            for x in (4..self.wide).step_by(9) {
                let p = on[y * self.wide + x];
                if part(p, 16) + part(p, 8) + part(p, 0) > 735 {
                    continue;
                }
                all += 1;
                yes += i32::from(off(p, shot.at(x * shot.wide / self.wide, y * shot.high / self.high)) < 48);
            }
        }
        if all == 0 { 0.0 } else { f64::from(yes) / f64::from(all) }
    }

    /// What came out wrong on the screen, seen from near: only the lines that pass there, and the ones that were over them, in the same
    /// order. Empty when it is right, None when so much is wrong that another coat is not the answer. The edges are not looked at: there
    /// the program mixes the colors by itself.
    pub fn again(&self, shot: &Dots) -> Option<Vec<Coat>> {
        const CELL: usize = 6;
        let (w, h, on) = (self.wide / CELL, self.high / CELL, self.on(WHITE));
        let (mut wrong, mut bad, mut all) = (vec![false; w * h], 0, 0);
        for (i, wrong) in wrong.iter_mut().enumerate() {
            let (px, py) = (i % w * CELL + 3, i / w * CELL + 3);
            let own = on[py * self.wide + px];
            if own == WHITE {
                continue;
            }
            let plain = (0..7).all(|dy| (0..7).all(|dx| px + dx - 3 < self.wide && py + dy - 3 < self.high && on[(py + dy - 3) * self.wide + px + dx - 3] == own));
            if plain {
                all += 1;
                *wrong = off(own, shot.at(px * shot.wide / self.wide, py * shot.high / self.high)) > 48;
                bad += usize::from(*wrong);
            }
        }
        if all == 0 || bad == 0 {
            return Some(Vec::new());
        }
        if bad as f64 > all as f64 * 0.5 {
            return None;
        }
        let (mut dirty, mut real) = (vec![false; self.wide * self.high], 0);
        for i in (0..w * h).filter(|i| wrong[*i]) {
            let (x, y) = (i % w, i / w);
            // One alone is an edge that was seen as a surface.
            if x > 0 && wrong[i - 1] || x < w - 1 && wrong[i + 1] || y > 0 && wrong[i - w] || y < h - 1 && wrong[i + w] {
                real += 1;
                for row in y * CELL..(y + 1) * CELL {
                    dirty[row * self.wide + x * CELL..row * self.wide + (x + 1) * CELL].fill(true);
                }
            }
        }
        if real == 0 {
            return Some(Vec::new());
        }
        let (mut mine, mut turn, mut many, mut o) = (vec![0; self.wide * self.high], 0, 0, Vec::new());
        for c in self.plain() {
            let mut new = Coat { width: c.width, ink: c.ink, ..Coat::default() };
            for l in &c.lines {
                turn += 1;
                self.stamp(&mut mine, l, c.width, turn);
                let (x0, x1, y0, y1) = self.reach(l, c.width);
                let under: Vec<usize> = (y0..=y1).flat_map(|y| y * self.wide + x0..=y * self.wide + x1).filter(|i| mine[*i] == turn).collect();
                if under.iter().any(|i| dirty[*i]) {
                    for i in under {
                        dirty[i] = true;
                    }
                    new.lines.push(l.clone());
                    many += 1;
                }
            }
            if !new.lines.is_empty() {
                o.push(new);
            }
        }
        (many as f64 <= self.full() as f64 * 0.7).then_some(o)
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Poured {
    /// It filled what it should and nothing else.
    Well,
    /// It did not fill.
    Not,
    /// It went out of its place.
    Out,
}

/// The staircase of the dots becomes the curve it stands for. `round`: the end meets the beginning.
fn smooth(way: &[Point], round: bool) -> Vec<(f32, f32)> {
    let n = way.len();
    let one = |i: usize| {
        if n < 7 || !round && (i < 2 || i > n - 3) {
            return (way[i].0 as f32, way[i].1 as f32);
        }
        let (mut x, mut y) = (0.0, 0.0);
        for (j, k) in [1, 2, 3, 2, 1].into_iter().enumerate() {
            let p = way[(i + j + n - 2) % n];
            (x, y) = (x + f64::from(p.0 * k), y + f64::from(p.1 * k));
        }
        ((x / 9.0) as f32, (y / 9.0) as f32)
    };
    let mut o: Vec<(f32, f32)> = (0..n).map(one).collect();
    if round && n > 6 {
        o.push(o[0]);
    }
    o
}

/// Only the points that bend the line.
fn fewer(p: &[(f32, f32)]) -> Vec<i32> {
    let mut keep = vec![false; p.len()];
    (keep[0], keep[p.len() - 1]) = (true, true);
    let mut todo = vec![(0, p.len() - 1)];
    while let Some((from, to)) = todo.pop() {
        let (a, b) = (p[from], p[to]);
        let (vx, vy) = (f64::from(b.0 - a.0), f64::from(b.1 - a.1));
        let (n, mut most, mut at) = ((vx * vx + vy * vy).sqrt(), 0.6, None);
        for (i, q) in p.iter().enumerate().take(to).skip(from + 1) {
            let (x, y) = (f64::from(q.0 - a.0), f64::from(q.1 - a.1));
            let d = if n > 1e-6 { (vx * y - vy * x).abs() / n } else { (x * x + y * y).sqrt() };
            if d > most {
                (most, at) = (d, Some(i));
            }
        }
        if let Some(at) = at {
            keep[at] = true;
            todo.extend([(from, at), (at, to)]);
        }
    }
    let mut o: Vec<i32> = p.iter().zip(&keep).filter(|(_, k)| **k).flat_map(|(q, _)| [even(f64::from(q.0)), even(f64::from(q.1))]).collect();
    if o.len() == 2 {
        o.extend_from_within(..);
    }
    o
}
