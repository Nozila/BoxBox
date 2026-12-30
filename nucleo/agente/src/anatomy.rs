//! What an AI does worst in a drawing is numbers: it writes the second eye without measuring the first. Here the program measures: what is
//! a pair becomes one, what belongs together touches, what was hidden by its own order comes forward. The deciding half of
//! src/Anatomy.cs, with its numbers; the measuring half is in shapes.rs.
use crate::canvas::Canvas;
use crate::easel::Dots;
use crate::flair;
use crate::grain;
use crate::rx::{group, rx};
use crate::shapes::{alike, brightness, far, floats, mix, off, part, turned, Frame, Ink, Point, Shape, Sheet, Tone, WHITE};
use crate::veil;
use crate::vista::{self, pair, whole};
use boxbox_guarda::text::plain;
use std::collections::HashMap;
use std::f64::consts::PI;

/// The line that divides something into two sides, and the size of what it divides.
#[derive(Clone, Copy)]
struct Axis {
    at: Point,
    along: Point,
    across: Point,
    wide: f32,
    high: f32,
}

impl Axis {
    fn new(at: Point, turn: f64) -> Axis {
        let (sin, cos) = (turn * PI / 180.0).sin_cos();
        Axis { at, along: (-sin as f32, cos as f32), across: (cos as f32, sin as f32), wide: 0.0, high: 0.0 }
    }

    fn side(&self, p: Point) -> f32 {
        (p.0 - self.at.0) * self.across.0 + (p.1 - self.at.1) * self.across.1
    }

    fn level(&self, p: Point) -> f32 {
        (p.0 - self.at.0) * self.along.0 + (p.1 - self.at.1) * self.along.1
    }

    fn flip(&self, p: Point) -> Point {
        let d = 2.0 * self.side(p);
        (p.0 - d * self.across.0, p.1 - d * self.across.1)
    }

    fn go(&self, p: Point, across: f32, along: f32) -> Point {
        (p.0 + across * self.across.0 + along * self.along.0, p.1 + across * self.across.1 + along * self.along.1)
    }

    /// How different an outline is from its own reflection: 0 is the same.
    fn uneven(&self, rim: &[Point], size: f64) -> f64 {
        let off = |p: &Point| {
            let q = self.flip(*p);
            let near = |r: &Point| f64::from(q.0 - r.0).powi(2) + f64::from(q.1 - r.1).powi(2);
            rim.iter().map(near).fold(f64::MAX, f64::min).sqrt()
        };
        rim.iter().map(off).sum::<f64>() / rim.len() as f64 / size
    }

    /// The line that divides a shape into two equal sides, also when the head is tilted, and how far from equal they are.
    fn of(s: &Shape) -> (Axis, f64) {
        let (at, rim, b) = (s.middle(), s.rim(90), s.frame());
        let size = f64::from(b.w).hypot(f64::from(b.h)).max(1.0);
        let mut a = Axis::new(at, 0.0);
        let mut odd = a.uneven(&rim, size);
        if odd > 0.012 {
            for t in (-40..=40).step_by(2) {
                let x = Axis::new(at, f64::from(t));
                let u = x.uneven(&rim, size);
                if u < odd * 0.7 {
                    (odd, a) = (u, x);
                }
            }
        }
        let reach = |f: &dyn Fn(Point) -> f32| {
            let (low, top) = rim.iter().fold((0.0_f32, 0.0_f32), |(l, t), p| (l.min(f(*p)), t.max(f(*p))));
            (top - low).max(1.0)
        };
        (a.wide, a.high) = (reach(&|p| a.side(p)), reach(&|p| a.level(p)));
        (a, odd)
    }
}

/// The same shape seen in a mirror? Its place and its size do not count.
fn mirrored(a: &Shape, b: &Shape, x: &Axis) -> bool {
    if !alike(a.fill, b.fill, 42) || !alike(a.ink, b.ink, 42) || a.lines.len() != b.lines.len() || a.closed.first() != b.closed.first() {
        return false;
    }
    let (p, q) = (a.area(), b.area());
    if p < 1.0 || q < 1.0 || !(0.5..=2.0).contains(&(p / q)) {
        return false;
    }
    let f = b.copy(|v| x.flip(v));
    let (m, n) = (a.frame(), f.frame());
    let size = |m: &Frame| (m.w.max(m.h * 0.12), m.h.max(m.w * 0.12));
    let ((w1, h1), (w2, h2)) = (size(&m), size(&n));
    if w1 <= 0.0 || w2 <= 0.0 || !(0.55..=1.8).contains(&(w1 / w2)) || !(0.55..=1.8).contains(&(h1 / h2)) {
        return false;
    }
    let (r, s) = (a.rim(48), f.rim(48));
    let off = |u: &Point| {
        let near = |v: &Point| {
            let dx = f64::from((u.0 - m.x - m.w / 2.0) / w1 - (v.0 - n.x - n.w / 2.0) / w2);
            let dy = f64::from((u.1 - m.y - m.h / 2.0) / h1 - (v.1 - n.y - n.h / 2.0) / h2);
            dx * dx + dy * dy
        };
        s.iter().map(near).fold(f64::MAX, f64::min).sqrt()
    };
    r.iter().map(off).sum::<f64>() / (r.len() as f64) < 0.11
}

/// "Um olho maior que o outro", "piscando": the two are different because it was asked, and nobody makes them equal.
pub fn uneven(what: &str) -> bool {
    rx!(r"\b(?:maior|menor|diferente|mais \w+) (?:do )?que [oa] outr[oa]\b|\bum[a]? (?:\w+ ){1,4}e [oa] outr[oa]\b|\b(?:diferentes|assimetric\w*|tort[oa]s?|desigua\w*|pisca(?:ndo|da|dela)?|vesg[oa]s?)\b|\bthan the other\b|\bone (?:\w+ ){1,5}and the other\b|\b(?:asymmetric\w*|uneven|crooked|lopsided|mismatched|winking|cross-eyed)\b").hit(&plain(what))
}

/// Where the light comes from: words or a place on the sheet. From above, to the left, when nothing is said.
pub(crate) fn light(said: &str, sheet: Point) -> Point {
    let s = plain(said);
    let (mut x, mut y) = (0.0, 0.0);
    if let Some(p) = pair(&s) {
        (x, y) = (p.0 - sheet.0 / 2.0, p.1 - sheet.1 / 2.0);
    } else {
        if s.contains("esquerda") || s.contains("left") {
            x = -1.0;
        }
        if s.contains("direita") || s.contains("right") {
            x = 1.0;
        }
        if rx!(r"\b(?:cima|alto|topo|top|above)\b").hit(&s) {
            y = -1.0;
        }
        if rx!(r"\b(?:baixo|bottom|below)\b").hit(&s) {
            y = 1.0;
        }
        if x != 0.0 && y == 0.0 {
            y = -0.6;
        }
    }
    let n = f64::from(x * x + y * y).sqrt();
    if n < 0.01 { (-0.6, -0.8) } else { ((f64::from(x) / n) as f32, (f64::from(y) / n) as f32) }
}

/// Who is the second one of whom: found from the first one, and known as a second one.
#[derive(Default)]
struct Mates {
    second: HashMap<usize, usize>,
    by: HashMap<usize, Axis>,
}

impl Mates {
    fn has(&self, s: usize) -> bool {
        self.second.contains_key(&s) || self.second.values().any(|t| *t == s)
    }
}

/// Puts the drawing right and says, in notes, what it could not decide by itself. The numbers in the notes are the ones of the list that
/// the AI sees. `asked`: what the person wants, that may be exactly what looks like a mistake.
pub fn set(from: Vec<Shape>, sheet: Point, asked: &str, notes: &mut Vec<String>) -> Vec<Shape> {
    let mut l = Sheet::from(from);
    vista::furnish(&mut l);
    vista::roofs(&mut l);
    vista::repeat(&mut l, crate::svg::MOST);
    if let Some(sun) = vista::sun(&l, sheet) {
        for s in l.order.clone() {
            l[s].light = sun;
        }
    }
    vista::air(&mut l, sheet);
    if l.order.is_empty() {
        return Vec::new();
    }
    let level: HashMap<usize, usize> = l.order.iter().map(|s| (*s, depth(&l, *s))).collect();
    let was: HashMap<usize, usize> = l.order.iter().enumerate().map(|(i, s)| (*s, i)).collect();
    let mut deep = l.order.clone();
    deep.sort_by_key(|s| level[s]);
    let full = sheet.0.max(sheet.1);
    for &s in &deep {
        // What was said to be on something touches it, and is not under it.
        let Some(p) = l.find(l[s].on.as_deref()).filter(|p| *p != s) else { continue };
        if level[&s] > 11 || l[s].text.is_some() || l[s].free {
            continue;
        }
        let (gap, way) = l[s].gap(&l[p]);
        if gap > 0.0 {
            let (b, d) = (l[s].frame(), far(way, (0.0, 0.0)).max(0.01));
            let k = 1.0 + f64::from((0.06 * b.w.max(b.h)).min(0.02 * full)) / d;
            l.shift(s, (f64::from(way.0) * k) as f32, (f64::from(way.1) * k) as f32);
        }
        if l[s].back.is_none() && l.at(s) < l.at(p) && l[s].within(&l[p]) > 0.6 {
            l.drop_one(s);
            let mut after = l.at(p).map_or(0, |i| i + 1);
            while l.order.get(after).is_some_and(|x| was[x] < was[&s]) {
                after += 1;
            }
            l.order.insert(after, s);
        }
    }
    for &s in &deep {
        let Some(f) = l.find(l[s].back.as_deref()).filter(|f| *f != s) else { continue };
        if l.at(s) > l.at(f) {
            l.drop_one(s);
            let to = l.at(f).unwrap_or(0);
            l.order.insert(to, s);
        }
    }
    for &s in deep.iter().filter(|s| l.all[**s].text.is_some()).collect::<Vec<_>>() {
        let sign = l.find(l[s].on.as_deref()).map(|p| l[p].clone());
        let alone = sign.as_ref().is_none_or(|sign| !deep.iter().any(|x| *x != s && l[*x].text.is_some() && (l[*x].on == l[s].on || sign.inside(l[*x].middle()))));
        grain::seat(&mut l[s], sign.as_ref(), sheet, alone);
    }
    for &s in &deep {
        lit(&mut l, s);
    }
    let (mut mates, crooked) = (Mates::default(), uneven(asked));
    twins(&mut l, &deep, &mut mates);
    if !crooked {
        pairs(&mut l, &mates, notes, sheet);
        if l[l.order[0]].way.is_none() {
            flair::face(&mut l);
        }
    }
    loose(&mut l, &mates, sheet, notes);
    let mut done = l.list();
    notes.extend(veil::lift(&mut done, sheet, Frame { x: 0.0, y: 0.0, w: sheet.0, h: sheet.1 }, None, asked));
    let mut l = Sheet::from(done);
    hidden(&mut l, sheet, notes);
    fit(&mut l, sheet);
    cast(&mut l, sheet, None);
    let mut done = l.list();
    flair::dress(&mut done, sheet);
    done
}

/// How many pieces are under this one.
fn depth(l: &Sheet, s: usize) -> usize {
    let (mut n, mut p) = (0, l.find(l[s].on.as_deref()));
    while let Some(x) = p.filter(|x| *x != s && n < 12) {
        n += 1;
        p = l.find(l[x].on.as_deref());
    }
    n
}

/// One light for the whole drawing: a shade on the side of the light goes to the other side of what it is on.
fn lit(l: &mut Sheet, s: usize) {
    if l[s].tone.is_none() {
        return;
    }
    let p = l.find(l[s].on.as_deref()).or_else(|| {
        let (own, m, mut small, mut p) = (l[s].area(), l[s].middle(), f64::MAX, None);
        for &x in l.order.iter().take_while(|x| **x != s) {
            let a = l[x].area();
            if l[x].fill.is_some() && a > own * 1.2 && a < small && l[x].inside(m) {
                (small, p) = (a, Some(x));
            }
        }
        p
    });
    let Some(p) = p.filter(|p| *p != s).map(|p| l[p].clone()) else { return };
    turn(&p, &mut l[s]);
    let c = p.middle();
    // A shine that leaks out of the pupil bites it.
    for _ in 0..9 {
        if l[s].within(&p) >= 0.97 || l[s].area() >= p.area() * 0.5 {
            break;
        }
        let m = l[s].middle();
        let (gx, gy) = ((c.0 - m.0) * 0.14, (c.1 - m.1) * 0.14);
        l[s].bend(|q| (m.0 + (q.0 - m.0) * 0.97 + gx, m.1 + (q.1 - m.1) * 0.97 + gy));
    }
}

fn turn(p: &Shape, s: &mut Shape) {
    let (c, m, u) = (p.middle(), s.middle(), s.light);
    let r = (p.area() / PI).sqrt().max(1.0);
    let side = f64::from((m.0 - c.0) * u.0 + (m.1 - c.1) * u.1) / r;
    let shade = s.tone == Some(Tone::Shade);
    if if shade { side < 0.1 } else { side > -0.1 } {
        return;
    }
    // Across the top and in the middle: it is what is above that throws it, like the chin on the neck.
    if shade && m.1 < c.1 && f64::from((m.0 - c.0).abs()) < 0.18 * r {
        return;
    }
    let more = |u: f32| (0.3 * side * r * f64::from(u)) as f32 * 0.5;
    let to = |q: Point| {
        let d = 2.0 * ((q.0 - c.0) * u.0 + (q.1 - c.1) * u.1);
        (c.0 + (m.0 - c.0) * -0.15 + q.0 - c.0 - d * u.0 + more(u.0), c.1 + (m.1 - c.1) * -0.15 + q.1 - c.1 - d * u.1 + more(u.1))
    };
    if s.copy(to).within(p) >= s.within(p) - 0.3 {
        s.bend(to);
    }
}

/// "par": it wrote one eye, and the other one is its reflection. What is on it is repeated too, and a shine stays on the side of the light.
fn twins(l: &mut Sheet, deep: &[usize], mates: &mut Mates) {
    for &s in deep {
        if l.at(s).is_none() {
            continue;
        }
        let on = l.find(l[s].on.as_deref());
        let other = on.and_then(|on| Some((on, *mates.second.get(&on)?)));
        if l[s].twin.is_none() && other.is_none() {
            continue;
        }
        let a = if let Some((on, _)) = other {
            mates.by[&on]
        } else {
            let host = l.find(l[s].twin.as_deref()).filter(|h| *h != s);
            let line = l[s].twin.as_ref().filter(|_| host.is_none()).and_then(|t| t.trim().parse::<f32>().ok()).filter(|x| x.is_finite());
            if let Some(x) = line {
                Axis { wide: x, high: x, ..Axis::new((x, 0.0), 0.0) }
            } else {
                let Some(host) = host.or(on) else { continue };
                let (mut a, odd) = Axis::of(&l[host]);
                if odd > 0.06 {
                    let b = l[host].frame();
                    a = Axis { wide: b.w.max(1.0), high: b.h.max(1.0), ..Axis::new((b.x + b.w / 2.0, l[host].middle().1), 0.0) };
                }
                a
            }
        };
        let mut t = if let Some((on, other)) = other.filter(|_| l[s].tone.is_some()) {
            let (p, q) = (l[on].middle(), l[other].middle());
            l[s].copy(|v| (v.0 + q.0 - p.0, v.1 + q.1 - p.1))
        } else {
            let off = a.side(l[s].middle());
            if other.is_none() && off.abs() < 0.04 * a.wide {
                // It is in the middle: it has no other.
                l.shift(s, -off * a.across.0, -off * a.across.1);
                continue;
            }
            l[s].copy(|v| a.flip(v))
        };
        let (m, z, own, here) = (t.middle(), t.frame(), t.area(), l[s].middle());
        let near = f64::from(z.w.max(z.h)) * 0.6;
        // It wrote both, and said it was one.
        let same = l.order.iter().copied().find(|e| {
            let x = &l[*e];
            let (size, to) = (x.area(), far(x.middle(), m));
            *e != s && !mates.has(*e) && alike(x.fill, t.fill, 60) && alike(x.ink, t.ink, 60) && size > own * 0.4 && size < own * 2.5 && to < near && to < far(x.middle(), here)
        });
        if let Some(e) = same {
            t.id = l[e].id.clone();
            l.drop_one(e);
        }
        if t.id.is_none() {
            t.id = l[s].id.as_ref().map(|id| format!("{id} 2"));
        }
        // What is on the second eye belongs to the second eye.
        if let Some(id) = other.and_then(|(_, o)| l[o].id.clone()) {
            t.on = Some(id);
        }
        let at = l.at(s).map_or(0, |i| i + 1);
        let new = l.insert(at, t);
        mates.second.insert(s, new);
        mates.by.insert(s, a);
    }
}

/// Two alike, one on each side of something.
#[derive(Clone, Copy)]
struct Two {
    a: usize,
    b: usize,
    by: Axis,
    was_a: Point,
    was_b: Point,
}

/// Nobody said it, but there are exactly two of them, alike, one on each side: a crooked eye is a mistake of numbers, and not an idea.
fn pairs(l: &mut Sheet, mates: &Mates, notes: &mut Vec<String>, sheet: Point) {
    // Two clouds are in the same sky, and that does not make them a pair: only something with a left and a right does.
    let free: Vec<usize> = l
        .order
        .iter()
        .copied()
        .filter(|i| {
            let s = &l[*i];
            !mates.has(*i) && !s.lines.is_empty() && s.text.is_none() && s.again.is_none() && !s.free && !floats(s.id.as_deref().unwrap_or(""))
        })
        .collect();
    if free.len() > 160 {
        return;
    }
    let size: HashMap<usize, f64> = l.order.iter().map(|s| (*s, l[*s].area())).collect();
    let mid: HashMap<usize, Point> = l.order.iter().map(|s| (*s, l[*s].middle())).collect();
    let mut hosts = l.which(|s| s.fill.is_some() && !s.scene(sheet));
    hosts.sort_by(|a, b| size[a].total_cmp(&size[b]));
    let mut axes: HashMap<usize, (Axis, f64)> = HashMap::new();
    let mut all: Vec<Two> = Vec::new();
    for (i, &a) in free.iter().enumerate() {
        for &b in &free[i + 1..] {
            if !alike(l[a].fill, l[b].fill, 42) || !alike(l[a].ink, l[b].ink, 42) || size[&a] > 2.0 * size[&b] || size[&b] > 2.0 * size[&a] {
                continue;
            }
            let large = |h: &&usize| **h != a && **h != b && size[*h] >= 3.0 * size[&a].max(size[&b]);
            let within = |h: &&usize| l[**h].inside(mid[&a]) && l[**h].inside(mid[&b]);
            let around = |h: &&usize| {
                let b_ = l[**h].frame();
                let b_ = b_.wider(b_.w * 0.12, b_.h * 0.12);
                b_.has(mid[&a]) && b_.has(mid[&b])
            };
            let Some(&host) = hosts.iter().filter(large).find(within).or_else(|| hosts.iter().filter(large).find(around)) else { continue };
            let (x, odd) = *axes.entry(host).or_insert_with(|| Axis::of(&l[host]));
            let (p, q) = (x.side(mid[&a]), x.side(mid[&b]));
            if odd > 0.05 || p * q >= 0.0 || p.abs().min(q.abs()) < 0.015 * x.wide || !mirrored(&l[a], &l[b], &x) {
                continue;
            }
            all.push(Two { a, b, by: x, was_a: mid[&a], was_b: mid[&b] });
        }
    }
    // Three or more alike are spots or teeth.
    let many = |s: usize| all.iter().filter(|t| t.a == s || t.b == s).count();
    let mut only: Vec<Two> = all.iter().filter(|t| many(t.a) == 1 && many(t.b) == 1).copied().collect();
    only.sort_by(|a, b| size[&b.a].total_cmp(&size[&a.a]));
    let mut done: Vec<Two> = Vec::new();
    for t in only {
        if even(l, &t, &size, &done, notes) {
            done.push(t);
        }
    }
}

/// Makes these two equal and puts each one in its place. False when they are better as they are.
fn even(l: &mut Sheet, t: &Two, size: &HashMap<usize, f64>, done: &[Two], notes: &mut Vec<String>) -> bool {
    let (x, ca, cb) = (t.by, t.was_a, t.was_b);
    let near = |e: usize, was: Point, p: Point| {
        let b = l[e].frame();
        (p.0 - was.0).abs() < b.w * 0.55 && (p.1 - was.1).abs() < b.h * 0.55
    };
    let eye = done.iter().find(|e| size[&e.a] > size[&t.a] && (near(e.a, e.was_a, ca) && near(e.b, e.was_b, cb) || near(e.a, e.was_a, cb) && near(e.b, e.was_b, ca)));
    let (ta, tb) = if let Some(e) = eye {
        // Inside of a pair, like where the eyes look: the same place in each one, and a white shine is never mirrored.
        let cross = far(e.was_a, ca) > far(e.was_b, ca);
        let ((ea, ia), (eb, ib)) = if cross { ((e.was_b, e.b), (e.was_a, e.a)) } else { ((e.was_a, e.a), (e.was_b, e.b)) };
        let b = l[e.a].frame();
        let wide = b.w + b.h;
        let from = |at: Point| Axis { at, ..x };
        let (ax, ay, bx, by) = (from(ea).side(ca), from(ea).level(ca), from(eb).side(cb), from(eb).level(cb));
        if (ay - by).abs() > 0.3 * wide || (ax - bx).abs() > 0.4 * wide {
            return false;
        }
        let mirror = brightness(l[t.a].fill.unwrap_or(0)) < 0.9 && ax * bx < 0.0 && ax.abs().min(bx.abs()) > 0.06 * wide;
        let (mx, my) = (if mirror { (ax - bx) / 2.0 } else { (ax + bx) / 2.0 }, (ay + by) / 2.0);
        (x.go(l[ia].middle(), mx, my), x.go(l[ib].middle(), if mirror { -mx } else { mx }, my))
    } else {
        let (pa, pb, la, lb) = (x.side(ca), x.side(cb), x.level(ca), x.level(cb));
        let (off, high, step) = ((pa + pb) / 2.0, (la + lb) / 2.0, (la - lb).abs());
        if step > 0.12 * x.high {
            if l[t.a].tag > 0 && l[t.b].tag > 0 {
                notes.push(format!("as formas {} e {} parecem um par, mas uma está {} mais alta que a outra", l[t.a].tag, l[t.b].tag, whole(step)));
            }
            return false;
        }
        if off.abs() > 0.05 * x.wide {
            // Turned to one side: only the height is a matter of being right.
            if step > 0.06 * x.high {
                return false;
            }
            for (s, c, level) in [(t.a, ca, la), (t.b, cb, lb)] {
                let (to, from) = (x.go(c, 0.0, high - level), l[s].middle());
                l[s].bend(|p| (p.0 + to.0 - from.0, p.1 + to.1 - from.1));
            }
            return true;
        }
        let half = (pa.abs() + pb.abs()) / 2.0 * if pa < 0.0 { -1.0 } else { 1.0 };
        (x.go(x.at, half, high), x.go(x.at, -half, high))
    };
    let (za, zb) = (l[t.a].frame(), l[t.b].frame());
    let scale = |a: f32, b: f32| if a < 0.5 || b < 0.5 { 1.0 } else { f64::from(b / a).sqrt() as f32 };
    let (kx, ky) = (scale(za.w, zb.w), scale(za.h, zb.h));
    l[t.a].bend(|v| (ta.0 + (v.0 - ca.0) * kx, ta.1 + (v.1 - ca.1) * ky));
    let here = Axis { at: ta, ..x };
    let n = l[t.a].copy(|v| {
        let w = here.flip(v);
        (w.0 + tb.0 - ta.0, w.1 + tb.1 - ta.1)
    });
    (l[t.b].lines, l[t.b].closed) = (n.lines, n.closed);
    true
}

/// A round thing, yellow or white, high in a sky: nobody gave it a name, and it is where it should be.
fn glows(l: &Sheet, s: usize, sheet: Point) -> bool {
    let (b, fill) = (l[s].frame(), l[s].fill.unwrap_or(0));
    let round = b.w >= 1.0 && b.h >= 1.0 && (0.75..=1.35).contains(&(b.w / b.h)) && b.y + b.h / 2.0 <= sheet.1 * 0.5 && l[s].area() >= f64::from(b.w * b.h * 0.7);
    round && part(fill, 16) > 215 && part(fill, 8) > 170 && {
        let m = l[s].middle();
        l.order.iter().any(|x| *x != s && l[*x].scene(sheet) && l[*x].inside(m))
    }
}

/// A tail that almost touches the body was meant to touch it.
fn loose(l: &mut Sheet, mates: &Mates, sheet: Point, notes: &mut Vec<String>) {
    let (page, full) = (f64::from(sheet.0) * f64::from(sheet.1), f64::from(sheet.0.max(sheet.1)));
    for s in l.order.clone() {
        let (x, own) = (&l[s], l[s].area());
        let kept = x.fill.is_none() || x.on.is_some() || x.tone.is_some() || x.free || x.text.is_some() || floats(x.id.as_deref().unwrap_or("")) || x.id.is_none() && glows(l, s, sheet);
        if kept || own > page * 0.2 || own < page * 0.0005 || mates.has(s) {
            continue;
        }
        let like = |y: &Shape| alike(y.fill, x.fill, 42) && y.area() > own * 0.5 && y.area() < own * 2.0;
        if l.which(like).len() > 2 {
            continue;
        }
        let (mut best, mut go, mut held, mut who) = (f64::MAX, (0.0, 0.0), false, 0);
        for &y in l.order.iter().filter(|y| **y != s) {
            let big = l[y].area();
            if l[y].fill.is_none() || big < own * 0.35 || alike(l[y].fill, Some(WHITE), 20) && big > page * 0.8 {
                continue;
            }
            let (gap, way) = x.gap(&l[y]);
            if gap <= 0.0 {
                if big < page * 0.5 && l[y].frame().h > sheet.1 * 0.1 {
                    held = true;
                    break;
                }
            } else if big > own * 1.2 && gap < best {
                (best, go, who) = (gap, way, l[y].tag);
            }
        }
        if held || best > full * 0.06 {
            continue;
        }
        if best > full * 0.018 {
            if x.tag > 0 && who > 0 {
                notes.push(format!("a forma {} está solta, a {} da forma {who}", x.tag, whole(best as f32)));
            }
            continue;
        }
        let k = 1.0 + full * 0.006 / far(go, (0.0, 0.0)).max(0.01);
        l.shift(s, (f64::from(go.0) * k) as f32, (f64::from(go.1) * k) as f32);
    }
}

/// A small detail that was drawn before what it is on. What is big and hidden may be so on purpose, and is only told.
fn hidden(l: &mut Sheet, sheet: Point, notes: &mut Vec<String>) {
    let k = 260.0 / sheet.0.max(sheet.1);
    let (w, h) = (((sheet.0 * k) as usize).max(4), ((sheet.1 * k) as usize).max(4));
    let (was, mut top) = (l.order.clone(), vec![0; w * h]);
    let mut on: Vec<Vec<usize>> = vec![Vec::new()];
    for (i, s) in was.iter().enumerate() {
        let s = &l[*s];
        let f = Shape { fill: s.fill.map(|_| WHITE), ink: s.ink.map(|_| WHITE), round: 0, ..s.clone() };
        let mut c = Canvas::new(w, h, 0, (k, k), (0.5, 0.5));
        c.draw([&f]);
        let mine: Vec<usize> = (0..w * h).filter(|j| c.dots.rgb[*j] & 255 > 127).collect();
        for j in &mine {
            top[*j] = i + 1;
        }
        on.push(mine);
    }
    let mut seen = vec![0_usize; was.len() + 1];
    for t in &top {
        seen[*t] += 1;
    }
    for i in (0..was.len()).rev() {
        let mine = &on[i + 1];
        if mine.len() < 6 || seen[i + 1] as f64 > mine.len() as f64 * 0.04 {
            continue;
        }
        // Who is over most of it.
        let (mut by, mut most) = (HashMap::<usize, usize>::new(), 0);
        for j in mine {
            let n = by.entry(top[*j]).or_default();
            *n += 1;
            let n = *n;
            if most == 0 || n > by[&most] {
                most = top[*j];
            }
        }
        if most <= i + 1 {
            continue;
        }
        let s = was[i];
        let covers: Vec<usize> = (i + 1..was.len()).filter(|j| on[j + 1].len() as f64 > mine.len() as f64 * 2.5 && l[s].within(&l[was[*j]]) > 0.97).collect();
        let cover = covers.last().filter(|_| covers.len() <= 3).map(|j| was[*j]);
        if let Some(c) = cover.filter(|c| l[s].back.is_none() && !alike(l[s].fill, l[*c].fill, 60)) {
            l.drop_one(s);
            let at = l.at(c).map_or(0, |i| i + 1);
            l.order.insert(at, s);
        } else if l[s].tag > 0 && l[was[most - 1]].tag > 0 {
            notes.push(format!("a forma {} não aparece: está toda atrás da forma {}", l[s].tag, l[was[most - 1]].tag));
        }
    }
}

/// Everything on the sheet. A drawing without a background that went past the side is made smaller, whole.
fn fit(l: &mut Sheet, sheet: Point) {
    let mut all = Frame::default();
    for s in &l.order {
        let b = l[*s].frame();
        if b.w > sheet.0 * 0.9 && b.h > sheet.1 * 0.3 {
            return;
        }
        // A slip of one digit, far from the sheet: making room for it would shrink all the rest.
        if b.right() < -sheet.0 * 0.25 || b.bottom() < -sheet.1 * 0.25 || b.x > sheet.0 * 1.25 || b.y > sheet.1 * 1.25 {
            continue;
        }
        let r = if l[*s].ink.is_some() { l[*s].width / 2.0 } else { 0.0 } + 0.1;
        let b = b.wider(r, r);
        all = if all.empty() { b } else { all.with(&b) };
    }
    let slack = sheet.0.max(sheet.1) * 0.01;
    if all.empty() || all.x > -slack && all.y > -slack && all.right() < sheet.0 + slack && all.bottom() < sheet.1 + slack {
        return;
    }
    let k = (sheet.0 * 0.96 / all.w).min(sheet.1 * 0.96 / all.h).min(1.0);
    let place = |v: f32, size: f32, full: f32| (full * 0.98 - size * k).min(v).max(full * 0.02);
    let (x, y) = (place(all.x, all.w, sheet.0), place(all.y, all.h, sheet.1));
    for s in l.order.clone() {
        l[s].bend(|p| (x + (p.0 - all.x) * k, y + (p.1 - all.y) * k));
        l[s].width *= k;
    }
}

/// Half of the width of what is on the floor, a little above it.
fn foot(l: &Sheet, tall: &[usize], ground: f32, high: f32) -> f32 {
    let low = tall.iter().flat_map(|s| l[*s].rim(160)).filter(|p| p.1 > ground - high * 0.06);
    let (a, b) = low.fold((f32::MAX, f32::MIN), |(a, b), p| (a.min(p.0), b.max(p.0)));
    if b < a { 0.0 } else { (b - a) / 2.0 * 1.05 }
}

/// The shadow on the floor, on the side away from the light, in a darker tone of what is there. `only`: the ones that moved, or none for
/// all.
pub(crate) fn cast(l: &mut Sheet, sheet: Point, only: Option<&[usize]>) {
    for s in l.order.clone() {
        if !l[s].casts || only.is_some_and(|o| !o.contains(&s)) {
            continue;
        }
        let kin = l.kin(s);
        let (b, light) = (l.around(&kin), l[s].light);
        let mut rx = b.w * 0.52;
        let (ry, cx) = ((rx * 0.16).min(sheet.1 * 0.05).max(4.0), b.x + b.w / 2.0 - light.0 * b.w * 0.16);
        let ground = b.bottom().min(sheet.1 - ry - 1.0);
        rx = rx.min(cx.min(sheet.0 - cx) - 1.0).max(4.0);
        let at = kin.iter().filter_map(|k| l.at(*k)).min().unwrap_or(0);
        let under = l.order[..at].iter().rfind(|x| l[**x].inside((cx, ground))).and_then(|x| l[*x].fill).unwrap_or(WHITE);
        let fill: Option<Ink> = Some(mix(under, 0x1C_1E3A, 0.24));
        let id = l[s].id.clone();
        let mut o = Shape { fill, light, way: l[s].way.clone(), of: id.clone(), id: id.map(|i| format!("sombra de {i}")), ..Shape::default() };
        let tall: Vec<usize> = kin.iter().copied().filter(|k| l[*k].of.is_none()).collect();
        let paper = [16, 8, 0].iter().all(|c| part(under, *c) > 236);
        let circle = |x: f32, y: f32, rx: f32, ry: f32, n: u32| -> Vec<Point> { (0..n).map(|i| 2.0 * PI * f64::from(i) / f64::from(n)).map(|t| (x + rx * t.cos() as f32, y + ry * t.sin() as f32)).collect() };
        // On a floor it lies down with its own shape; on white paper a soft patch is enough.
        let lying = if paper || light.0.abs() < 0.25 { None } else { vista::lying(l, &tall, b.bottom(), light, sheet) };
        if let Some(lying) = lying {
            (o.lines, o.closed) = (lying.lines, lying.closed);
            // Where a ball touches the floor it is dark.
            let half = foot(l, &tall, b.bottom(), b.h).max(5.0);
            let mut f = circle(b.x + b.w / 2.0, b.bottom() - 1.0, half, (half * 0.2).min(9.0), 24);
            if turned(&f) < 0.0 {
                f.reverse();
            }
            if half < b.w * 0.4 {
                o.add(f, true);
            }
        } else {
            o.add(circle(cx, ground, rx, ry, 48), true);
        }
        l.insert(at, o);
    }
}

// ---- over a drawing that is there

/// The dots of the sheet that are not paper, seen from far, and its size then.
fn inked(under: &Dots) -> (Vec<bool>, usize, usize) {
    let k = (240.0 / under.wide.max(under.high) as f64).min(1.0);
    let (w, h) = (((under.wide as f64 * k) as usize).max(4), ((under.high as f64 * k) as usize).max(4));
    let small = under.soft(w, h);
    let (mut many, mut paper, mut top) = (HashMap::<Ink, usize>::new(), 0, 0);
    for (i, c) in small.rgb.iter().enumerate() {
        let (x, y) = (i % w, i / w);
        if x > 2 && y > 2 && x + 3 < w && y + 3 < h {
            continue;
        }
        let n = many.entry(c & 0xF8_F8F8).or_default();
        *n += 1;
        if *n > top {
            (top, paper) = (*n, *c);
        }
    }
    (small.rgb.iter().map(|c| off(Some(*c), Some(paper)) > 48).collect(), w, h)
}

/// "Um chapéu no gato" touches the cat. "Um sol", "uma nuvem no céu", "uma flor do lado da casa" do not, however near they are: by the
/// words, and never by the distance alone.
pub fn touching(what: &str) -> bool {
    let s = plain(what);
    if floats(&rx!(r"\b(?:n[oa]s?|em|d[oa]s?|on|of)\s.*$").swap(&s, "")) || rx!(r"\b(?:do lado|ao lado|perto|longe|atras|em volta|ao redor|acima|voando|flutuando|solt[oa]|next to|beside|near|behind|around|flying|floating)\b").hit(&s) {
        return false;
    }
    let on = rx!(r"\b(?:n[oa]s?|nel[ea]s?|em cima d\w+|sobre|on|onto)\b\s*(?:the\s+)?(\w+)?").caps(&s);
    on.is_none_or(|m| !rx!("^(?:ceu|fundo|cantos?|folha|alto|topo|lado|ar|meio|centro|horizonte|chao|direita|esquerda|desenho|paisagem|sky|corner|background|air|ground|left|right)$").hit(group(&m, 1)))
}

/// What enters and stops just short of the drawing that is there is taken to it, all together: a hat does not float.
pub(crate) fn lean(mut l: Vec<Shape>, under: &Dots, sheet: Point, touching: bool) -> Vec<Shape> {
    // It told that it rests on what is there.
    let said = l.iter().any(|s| s.on.as_deref() == Some("folha"));
    if l.is_empty() || l.iter().any(|s| s.free) || !said && (!touching || l.iter().any(|s| floats(s.id.as_deref().unwrap_or("")))) {
        return l;
    }
    let (on, w, h) = inked(under);
    let (kx, ky, full) = (sheet.0 / w as f32, sheet.1 / h as f32, f64::from(sheet.0.max(sheet.1)));
    let dots: Vec<Point> = (0..on.len()).filter(|i| on[*i]).map(|i| (((i % w) as f32 + 0.5) * kx, ((i / w) as f32 + 0.5) * ky)).collect();
    let (mut best, mut go) = (f64::MAX, (0.0, 0.0));
    for s in &l {
        if dots.iter().any(|d| s.inside(*d)) {
            return l;
        }
        for r in s.rim(60) {
            for d in &dots {
                let f = far(*d, r);
                if f < best {
                    (best, go) = (f, (d.0 - r.0, d.1 - r.1));
                }
            }
        }
    }
    if best < 1.5 * f64::from(kx) || best > full * if said { 0.25 } else { 0.05 } {
        return l;
    }
    let k = 1.0 + (full * if said { 0.03 } else { 0.012 } / best) as f32;
    l.iter_mut().for_each(|s| s.bend(|p| (p.0 + go.0 * k, p.1 + go.1 * k)));
    l
}

/// How much of the drawing that was there is under the new shapes, from 0 to 1.
pub(crate) fn covered(l: &[Shape], under: &Dots, sheet: Point) -> f64 {
    let (on, w, h) = inked(under);
    let place = |i: usize| (((i % w) as f32 + 0.5) * sheet.0 / w as f32, ((i / w) as f32 + 0.5) * sheet.1 / h as f32);
    let all: Vec<Point> = (0..on.len()).filter(|i| on[*i]).map(place).collect();
    let hid = all.iter().filter(|p| l.iter().any(|s| s.inside(**p))).count();
    if all.is_empty() { 0.0 } else { hid as f64 / all.len() as f64 }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::svg::ellipse;

    #[test]
    fn a_circle_has_two_equal_sides_and_a_drop_does_not_turn() {
        let ball = Shape { lines: vec![ellipse(100.0, 100.0, 40.0, 40.0)], closed: vec![true], fill: Some(1), ..Shape::default() };
        let (a, odd) = Axis::of(&ball);
        assert!(odd < 0.01 && (a.wide - 80.0).abs() < 1.0 && a.across == (1.0, 0.0), "{odd}");
    }

    #[test]
    fn a_tail_that_almost_touches_is_taken_to_the_body() {
        let of = |x: f32, r: f32| Shape { lines: vec![ellipse(x, 400.0, r, r)], closed: vec![true], fill: Some(0x80_6040), ..Shape::default() };
        let mut notes = Vec::new();
        let l = set(vec![of(400.0, 150.0), of(612.0, 50.0)], (1000.0, 800.0), "", &mut notes);
        assert!(l[1].gap(&l[0]).0 == 0.0 && notes.is_empty(), "{notes:?}");
    }
}
