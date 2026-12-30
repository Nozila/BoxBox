//! A sheet of dots where the pieces of a drawing are laid, one flat color at a time: a dot is painted when its middle is inside. It is what
//! `Artist.Fill`, `Anatomy.Shade` and the marks of src/Grain.cs ask of Windows, written here so that it is the same in every system.
use crate::easel::Dots;
use crate::flair::{gray, squares};
use crate::grain;
use crate::shapes::{mix, part, Frame, Ink, Point, Shape, COLD, WARM, WHITE};
use std::f64::consts::PI;

/// Lines of dots: the row, the first one and the one after the last.
type Runs = Vec<(usize, usize, usize)>;

pub struct Canvas {
    pub dots: Dots,
    /// How many dots one measure of the drawing takes, and where its corner is.
    k: Point,
    zero: Point,
    /// Outside of it nothing is painted.
    clip: Option<Vec<bool>>,
}

/// The dots whose middle is inside of these, all together: one inside of another that goes the other way around is a hole.
fn inside(ways: &[Vec<Point>], wide: usize, high: usize) -> Runs {
    let mut rows: Vec<Vec<(f64, i32)>> = vec![Vec::new(); high];
    // Windows keeps a place in sixteenths of a dot.
    let fixed = |v: f32| (f64::from(v) * 16.0).round() / 16.0;
    for w in ways {
        for (p, q) in w.iter().zip(w.iter().cycle().skip(1)) {
            let (mut a, mut b, mut way) = ((fixed(p.0), fixed(p.1)), (fixed(q.0), fixed(q.1)), 1);
            if a.1 > b.1 {
                (a, b, way) = (b, a, -1);
            }
            let first = (a.1 - 0.5).ceil().max(0.0) as usize;
            let last = (b.1 - 0.5).ceil().clamp(0.0, high as f64) as usize;
            for (y, row) in rows.iter_mut().enumerate().take(last).skip(first) {
                row.push((a.0 + (b.0 - a.0) * (y as f64 + 0.5 - a.1) / (b.1 - a.1), way));
            }
        }
    }
    let mut o = Vec::new();
    for (y, row) in rows.iter_mut().enumerate() {
        row.sort_by(|a, b| a.0.total_cmp(&b.0));
        let (mut turns, mut from) = (0, 0.0);
        for (x, way) in row {
            if turns == 0 {
                from = *x;
            }
            turns += *way;
            let at = |v: f64| (v - 0.5).ceil().clamp(0.0, wide as f64) as usize;
            if turns == 0 && at(from) < at(*x) {
                o.push((y, at(from), at(*x)));
            }
        }
    }
    o
}

/// The dots inside of these lines, on a sheet of this size.
pub(crate) fn mask(ways: &[Vec<Point>], wide: usize, high: usize) -> Vec<bool> {
    let mut m = vec![false; wide * high];
    for (y, a, b) in inside(ways, wide, high) {
        m[y * wide + a..y * wide + b].fill(true);
    }
    m
}

fn round(at: Point, x: f32, y: f32, sides: u32) -> Vec<Point> {
    let turn = |i: u32| 2.0 * PI * f64::from(i) / f64::from(sides);
    (0..sides).map(|i| (at.0 + x * turn(i).cos() as f32, at.1 + y * turn(i).sin() as f32)).collect()
}

/// A line with a thickness, as pieces that all go around the same way: one for each stretch and a round one at each corner.
pub(crate) fn thick(w: &[Point], closed: bool, width: f32, sides: u32) -> Vec<Vec<Point>> {
    let r = width / 2.0;
    let mut o: Vec<Vec<Point>> = w.iter().map(|p| round(*p, r, r, sides)).collect();
    let ends = w.last().copied().into_iter().zip(w.first().copied()).filter(|_| closed);
    for (p, q) in w.windows(2).map(|p| (p[0], p[1])).chain(ends) {
        let (x, y) = (q.0 - p.0, q.1 - p.1);
        let n = x.hypot(y);
        if n > 1e-4 {
            let (u, v) = (-y / n * r, x / n * r);
            o.push(vec![(p.0 - u, p.1 - v), (q.0 - u, q.1 - v), (q.0 + u, q.1 + v), (p.0 + u, p.1 + v)]);
        }
    }
    o
}

/// A curve through all of these places.
pub(crate) fn curve(p: &[Point]) -> Vec<Point> {
    if p.len() < 3 {
        return p.to_vec();
    }
    let k = 0.5 / 3.0;
    let slope = |i: usize| {
        let (a, b) = (p[i.saturating_sub(1)], p[(i + 1).min(p.len() - 1)]);
        ((b.0 - a.0) * k, (b.1 - a.1) * k)
    };
    let mut o = vec![p[0]];
    for i in 0..p.len() - 1 {
        let (a, b, s, e) = (p[i], p[i + 1], slope(i), slope(i + 1));
        o.extend(bezier(a, (a.0 + s.0, a.1 + s.1), (b.0 - e.0, b.1 - e.1), b, 8));
    }
    o
}

/// The places along a curve, without the first one.
pub(crate) fn bezier(a: Point, b: Point, c: Point, d: Point, many: u32) -> impl Iterator<Item = Point> {
    (1..=many).map(move |j| {
        let t = j as f32 / many as f32;
        let u = 1.0 - t;
        let of = |a: f32, b: f32, c: f32, d: f32| u * u * u * a + 3.0 * u * u * t * b + 3.0 * u * t * t * c + t * t * t * d;
        (of(a.0, b.0, c.0, d.0), of(a.1, b.1, c.1, d.1))
    })
}

impl Canvas {
    /// k: how many dots one measure takes, in each direction; zero: where the corner of the drawing is.
    pub fn new(wide: usize, high: usize, paper: Ink, k: Point, zero: Point) -> Canvas {
        Canvas { dots: Dots { wide, high, rgb: vec![paper; wide * high] }, k, zero, clip: None }
    }

    /// Goes on over a sheet that has something.
    pub fn over(dots: Dots, k: Point) -> Canvas {
        Canvas { dots, k, zero: (0.0, 0.0), clip: None }
    }

    fn seen(&self, p: Point) -> Point {
        (p.0 * self.k.0 + self.zero.0, p.1 * self.k.1 + self.zero.1)
    }

    /// Only inside of this part of the sheet, in dots.
    pub fn only(&mut self, x: f32, y: f32, w: f32, h: f32) {
        self.clip = Some(mask(&[vec![(x, y), (x + w, y), (x + w, y + h), (x, y + h)]], self.dots.wide, self.dots.high));
    }

    pub(crate) fn area(&mut self, ways: &[Vec<Point>], ink: Ink) {
        let ways: Vec<Vec<Point>> = ways.iter().map(|w| w.iter().map(|p| self.seen(*p)).collect()).collect();
        for (y, a, b) in inside(&ways, self.dots.wide, self.dots.high) {
            for i in y * self.dots.wide + a..y * self.dots.wide + b {
                if self.clip.as_ref().is_none_or(|c| c[i]) {
                    self.dots.rgb[i] = ink;
                }
            }
        }
    }

    pub(crate) fn line(&mut self, w: &[Point], closed: bool, width: f32, ink: Ink) {
        // No line is thinner than a dot.
        let k = self.k.0.min(self.k.1).max(1e-6);
        let width = width.max(1.0 / k);
        let sides = if width * k < 16.0 { 16 } else if width * k < 60.0 { 32 } else { 64 };
        self.area(&thick(w, closed, width, sides), ink);
    }

    pub(crate) fn block(&mut self, x: f32, y: f32, w: f32, h: f32, ink: Ink) {
        self.area(&[vec![(x, y), (x + w, y), (x + w, y + h), (x, y + h)]], ink);
    }

    pub(crate) fn oval(&mut self, x: f32, y: f32, w: f32, h: f32, ink: Ink) {
        self.area(&[round((x + w / 2.0, y + h / 2.0), w / 2.0, h / 2.0, 48)], ink);
    }

    /// The pieces, one over the other.
    pub fn draw<'s>(&mut self, l: impl IntoIterator<Item = &'s Shape>) {
        for s in l {
            if let Some(fill) = s.fill {
                self.area(&s.lines, fill);
                let marks = s.blend.is_some() || s.grain.is_some();
                let all = marks.then(|| self.clip.clone());
                let mut within = || {
                    let ways: Vec<Vec<Point>> = s.lines.iter().map(|w| w.iter().map(|p| self.seen(*p)).collect()).collect();
                    let mut m = mask(&ways, self.dots.wide, self.dots.high);
                    if let Some(c) = &self.clip {
                        m.iter_mut().zip(c).for_each(|(m, c)| *m &= *c);
                    }
                    m
                };
                let own = marks.then(&mut within);
                if s.blend.is_some() {
                    self.clip.clone_from(&own);
                    grain::turns(self, s, fill);
                    self.clip = all.clone().flatten();
                }
                if s.round > 0 {
                    self.shade(s, fill);
                }
                if s.grain.is_some() {
                    self.clip = own;
                    grain::marks(self, s, fill);
                    self.clip = all.flatten();
                }
            }
            if let Some(ink) = s.ink {
                for (w, closed) in s.lines.iter().zip(&s.closed) {
                    self.line(w, *closed, s.width, ink);
                }
            }
        }
    }

    /// Flat bands of tone inside of a shape, so that a brush of one color at a time paints what looks like a gradient.
    fn shade(&mut self, s: &Shape, fill: Ink) {
        let seen = Shape { lines: s.lines.iter().map(|w| w.iter().map(|p| self.seen(*p)).collect()).collect(), ..Shape::default() };
        let b = seen.frame().cut(&Frame { x: -3000.0, y: -3000.0, w: 9000.0, h: 9000.0 });
        let (x0, y0) = (b.x.floor() as i32 - 2, b.y.floor() as i32 - 2);
        let (w, h) = (b.w.ceil() as usize + 5, b.h.ceil() as usize + 5);
        if b.w < 14.0 || b.h < 14.0 || w > 2400 || h > 2400 {
            return;
        }
        let k = (110.0 / w.max(h) as f64).min(1.0);
        let less = |v: usize| ((v as f64 * k).ceil() as usize).max(8) + 2;
        let (sw, sh) = (less(w), less(h));
        let put = |k: f32, more: f32| -> Vec<Vec<Point>> { seen.lines.iter().map(|w| w.iter().map(|p| ((p.0 - x0 as f32) * k + more, (p.1 - y0 as f32) * k + more)).collect()).collect() };
        let (full, small) = (mask(&put(1.0, 0.0), w, h), mask(&put(k as f32, 1.0), sw, sh));
        let mut lit = swell(&small, sw, sh, s.light, if s.round == 1 { 0.55 } else { 1.0 });
        grow(&mut lit, &small, sw, sh);
        let mut tones = tones(fill, s.round);
        if s.way.as_deref() == Some("lapis") {
            tones = tones.map(gray);
        }
        let big = w.min(h) >= 34;
        for (i, _) in full.iter().enumerate().filter(|(_, m)| **m) {
            let (x, y) = (i % w, i / w);
            let fx = (x as f64 * k + 1.0).clamp(0.0, sw as f64 - 1.001);
            let fy = (y as f64 * k + 1.0).clamp(0.0, sh as f64 - 1.001);
            let (ix, iy) = (fx as usize, fy as usize);
            let (ax, ay) = (fx - ix as f64, fy - iy as f64);
            let at = |x: usize, y: usize| f64::from(lit[y * sw + x]);
            let v = (at(ix, iy) * (1.0 - ax) + at(ix + 1, iy) * ax) * (1.0 - ay) + (at(ix, iy + 1) * (1.0 - ax) + at(ix + 1, iy + 1) * ax) * ay;
            let mut t = [0.975_f32, 0.87, 0.52, 0.3, 0.08].iter().take_while(|s| v < f64::from(**s)).count();
            if !big {
                t = match t {
                    0 if s.round == 3 => 0,
                    0 | 1 => 1,
                    2 | 3 => 2,
                    _ => 4,
                };
            }
            if t == 0 && s.round == 1 {
                t = 1;
            }
            let (x, y) = (x as i32 + x0, y as i32 + y0);
            if t != 2 && x >= 0 && y >= 0 && (x as usize) < self.dots.wide && (y as usize) < self.dots.high {
                let i = y as usize * self.dots.wide + x as usize;
                if self.clip.as_ref().is_none_or(|c| c[i]) {
                    self.dots.rgb[i] = tones[t];
                }
            }
        }
    }
}

/// Where a shape is, with its line.
pub(crate) fn bounds(s: &Shape) -> Frame {
    let r = if s.ink.is_some() { s.width / 2.0 } else { 0.0 };
    let b = s.frame();
    if s.lines.is_empty() { b } else { Frame { x: b.x - r, y: b.y - r, w: b.w + 2.0 * r + 0.1, h: b.h + 2.0 * r + 0.1 } }
}

fn pixels(l: &[Shape]) -> bool {
    l.first().is_some_and(|s| s.way.as_deref() == Some("pixel"))
}

/// The drawing ready to become strokes: only its own flat colors, because a soft edge is a color nobody asked for and turns into dirt
/// around the shape, and without the empty margins, so that it fills the sheet. A drawing with a background keeps the whole sheet.
/// key: what is behind the shapes. The frame is the part of the sheet that the picture covers.
pub fn clean(l: &[Shape], sheet: Point, key: Ink, side: f32) -> (Dots, Frame) {
    let (white, all) = (key == WHITE, Frame { x: 0.0, y: 0.0, w: sheet.0, h: sheet.1 });
    // White on white is not seen.
    let seen = |s: &&Shape| !white || s.ink.is_some() || [16, 8, 0].iter().any(|c| part(s.fill.unwrap_or(0), *c) < 246);
    let around = l.iter().filter(seen).map(bounds).filter(|b| !b.empty()).reduce(|a, b| a.with(&b)).unwrap_or_default();
    let mut b = all.cut(&around.wider(sheet.0 * 0.02, sheet.0 * 0.02));
    if white && (b.w < sheet.0 / 20.0 || b.h < sheet.1 / 20.0) || b.w < 1.0 || b.h < 1.0 {
        b = all;
    }
    let k = side / b.w.max(b.h);
    let many = |v: f32| (f64::from(v * k).round_ties_even() as usize).max(16);
    let mut c = Canvas::new(many(b.w), many(b.h), key, (k, k), (-b.x * k, -b.y * k));
    c.draw(l);
    if pixels(l) {
        squares(&mut c.dots, sheet.0 * k);
    }
    (c.dots, b)
}

/// The shapes on a white sheet, one over the other, with soft edges, for somebody to look at.
pub fn show(l: &[Shape], sheet: Point, to: (usize, usize)) -> Dots {
    let k = (to.0 as f32 / sheet.0).min(to.1 as f32 / sheet.1);
    let many = |v: f32| ((v * k) as usize).max(8);
    let mut o = seen(l, many(sheet.0), many(sheet.1), k, (0.0, 0.0));
    if pixels(l) {
        let wide = o.wide as f32;
        squares(&mut o, wide);
    }
    o
}

/// A part of the sheet that begins in this corner, k dots for each measure, painted three times larger and made smaller.
pub(crate) fn seen(l: &[Shape], wide: usize, high: usize, k: f32, zero: Point) -> Dots {
    const MORE: usize = 3;
    let big = k * MORE as f32;
    let mut c = Canvas::new(wide * MORE, high * MORE, WHITE, (big, big), (-zero.0 * big, -zero.1 * big));
    c.draw(l);
    let dot = |i: usize| {
        let (x, y) = (i % wide * MORE, i / wide * MORE);
        let mut sum = [0; 3];
        for d in 0..MORE * MORE {
            let c = c.dots.rgb[(y + d / MORE) * wide * MORE + x + d % MORE];
            sum = [sum[0] + (c >> 16 & 255), sum[1] + (c >> 8 & 255), sum[2] + (c & 255)];
        }
        sum.iter().fold(0, |c, s| (c << 8) | ((s + 4) / 9))
    };
    Dots { wide, high, rgb: (0..wide * high).map(dot).collect() }
}

/// From the lightest to the darkest, with the color itself in the middle. A shade is colder and not only darker; what is already almost
/// white gets no light.
fn tones(c: Ink, round: u8) -> [Ink; 6] {
    let light = (0.3 * f64::from(part(c, 16)) + 0.59 * f64::from(part(c, 8)) + 0.11 * f64::from(part(c, 0))) / 255.0;
    let (up, down) = (if light > 0.93 { 0.0 } else { 1.0 }, if light < 0.12 { 0.5 } else { 1.0 });
    let shine = if round == 3 { mix(c, WHITE, 0.82 * up) } else { mix(c, WARM, 0.42 * up) };
    [shine, mix(c, WARM, 0.2 * up), c, mix(c, COLD, 0.1 * down), mix(c, COLD, 0.19 * down), mix(c, COLD, 0.29 * down)]
}

/// Swells the shape like a balloon, as far as its outline lets it, and says how much light each place of it gets. On a circle it is a
/// perfect ball. (The surface is the root of what solves "bends the same everywhere, zero at the edge".)
fn swell(m: &[bool], w: usize, h: usize, light: Point, flat: f32) -> Vec<f32> {
    let (mut u, long) = (vec![0.0_f32; m.len()], w.max(h));
    let fast = 2.0 / (1.0 + PI / long as f64);
    for _ in 0..3 * long {
        for odd in 0..2 {
            for y in 1..h - 1 {
                for x in (1 + ((y + odd) & 1)..w - 1).step_by(2) {
                    let i = y * w + x;
                    if m[i] {
                        u[i] += (fast * f64::from((u[i - 1] + u[i + 1] + u[i - w] + u[i + w] + 1.0) / 4.0 - u[i])) as f32;
                    }
                }
            }
        }
    }
    let (lx, ly, lz) = (f64::from(light.0) * 0.6, f64::from(light.1) * 0.6, 0.8);
    let mut o = vec![0.0; m.len()];
    for y in 1..h - 1 {
        for i in (y * w + 1..y * w + w - 1).filter(|i| m[*i]) {
            let high = 2.0 * f64::from(u[i]).max(0.05).sqrt();
            let slope = |a: f32, b: f32| f64::from((a - b) * 2.0) / high * f64::from(flat);
            let (dx, dy) = (slope(u[i + 1], u[i - 1]), slope(u[i + w], u[i - w]));
            o[i] = ((-dx * lx - dy * ly + lz) / (dx * dx + dy * dy + 1.0).sqrt()) as f32;
        }
    }
    o
}

/// The edge takes the light of its neighbor, so that the round border has no dirt.
fn grow(v: &mut [f32], m: &[bool], w: usize, h: usize) {
    let mut has = m.to_vec();
    for _ in 0..3 {
        let mut now = has.clone();
        for y in 1..h - 1 {
            for i in y * w + 1..y * w + w - 1 {
                let near: Vec<f32> = [i - 1, i + 1, i - w, i + w].into_iter().filter(|j| has[*j]).map(|j| v[j]).collect();
                if !has[i] && !near.is_empty() {
                    v[i] = near.iter().sum::<f32>() / near.len() as f32;
                    now[i] = true;
                }
            }
        }
        has = now;
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn square(x: f32, y: f32, s: f32) -> Vec<Point> {
        vec![(x, y), (x + s, y), (x + s, y + s), (x, y + s)]
    }

    #[test]
    fn a_dot_is_painted_by_its_middle_and_a_hole_stays_open() {
        let mut c = Canvas::new(10, 10, WHITE, (1.0, 1.0), (0.0, 0.0));
        let mut hole = square(3.0, 3.0, 2.0);
        hole.reverse();
        c.area(&[square(1.0, 1.0, 6.0), hole], 0xFF);
        assert_eq!(c.dots.rgb.iter().filter(|d| **d == 0xFF).count(), 32);
        assert!(c.dots.rgb[11] == 0xFF && c.dots.rgb[33] == WHITE && c.dots.rgb[77] == WHITE);
    }

    #[test]
    fn a_ball_is_lit_on_the_side_of_the_light() {
        let ball = Shape { lines: vec![round((50.0, 50.0), 40.0, 40.0, 48)], closed: vec![true], fill: Some(0x80_4020), round: 2, ..Shape::default() };
        let mut c = Canvas::new(100, 100, WHITE, (1.0, 1.0), (0.0, 0.0));
        c.draw([&ball]);
        let light = |x: usize, y: usize| part(c.dots.rgb[y * 100 + x], 16);
        assert!(light(34, 28) > light(50, 60) && light(50, 60) > light(74, 80), "{} {} {}", light(34, 28), light(50, 60), light(74, 80));
    }
}
