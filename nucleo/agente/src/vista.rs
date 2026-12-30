//! The place where the drawing happens: how far each thing is, where the lines meet, where the sun is and where each shadow falls. An AI
//! says "it is far" or "this box is deep"; the numbers of the perspective are for the program to work out. src/Vista.cs.
use crate::canvas::thick;
use crate::rx::{group, rx};
use crate::shapes::{floats, mix, turned, Ink, Point, Shape, Sheet, COLD, WARM, WHITE};

/// "500 300", where the lines that go away meet. In the middle, a little above the center, when nothing is said.
pub(crate) fn vanish(said: &str, sheet: Point) -> Point {
    pair(said).unwrap_or((sheet.0 / 2.0, sheet.1 * 0.42))
}

pub(crate) fn pair(said: &str) -> Option<Point> {
    let m = rx!(r"^\s*(-?\d+(?:\.\d+)?)[\s,]+(-?\d+(?:\.\d+)?)\s*$").caps(said)?;
    Some((group(&m, 1).parse().ok()?, group(&m, 2).parse().ok()?))
}

/// A number without what comes after the comma, half of one going up.
pub(crate) fn whole(v: f32) -> String {
    let n = f64::from(v).round();
    if n == 0.0 { "0".to_owned() } else { format!("{n}") }
}

/// A box: it is given by its front (where it is, how wide and how high), and the faces that go away from who looks are found here. The
/// front comes last, that is what is nearest.
pub(crate) fn solid(mut front: Shape, at: (f32, f32, f32, f32), deep: f32, to: Point) -> Vec<Shape> {
    let ((x, y, w, h), deep) = (at, deep.clamp(4.0, 85.0) / 100.0);
    (front.deep, front.vanish) = (deep, to);
    let id = front.id.get_or_insert_with(|| format!("caixa {} {}", whole(x), whole(y))).clone();
    let (a, b, c, d) = ((x, y), (x + w, y), (x + w, y + h), (x, y + h));
    let far = |p: Point| (p.0 + (to.0 - p.0) * deep, p.1 + (to.1 - p.1) * deep);
    let mut o = Vec::new();
    let mut face = |name: &str, k: f32, q: [Point; 4]| {
        let mut s = front.like();
        s.id = Some(format!("{id} {name}"));
        (s.on, s.back) = (Some(id.clone()), Some(id.clone()));
        (s.round, s.casts, s.deep) = (0, false, 0.0);
        s.fill = front.fill.map(|f| if k > 0.0 { mix(f, WARM, k) } else { mix(f, COLD, -k) });
        if name == "lado" && s.grain == Some("tabuas") {
            s.grain = None;
        }
        s.add(q.to_vec(), true);
        o.push(s);
    };
    let left = front.light.0 < 0.0;
    if to.0 > x + w + 1.0 {
        face("lado", if left { -0.3 } else { 0.16 }, [b, far(b), far(c), c]);
    } else if to.0 < x - 1.0 {
        face("lado", if left { 0.16 } else { -0.3 }, [a, far(a), far(d), d]);
    }
    if to.1 < y - 1.0 {
        face("tampa", 0.26, [a, b, far(b), far(a)]);
    } else if to.1 > y + h + 1.0 {
        face("fundo", -0.38, [d, c, far(c), far(d)]);
    }
    front.add(vec![a, b, c, d], true);
    o.push(front);
    o
}

// ---- furniture

/// The parts of a piece of furniture while it is made.
struct Maker {
    /// The box it was.
    like: Shape,
    id: String,
    to: Point,
    /// How thick a seam is.
    line: f32,
    parts: Vec<Shape>,
    /// The ones that go before all or after all.
    after: Vec<Shape>,
    /// How many of the parts come before the box itself.
    front: usize,
}

impl Maker {
    /// A place that is this far to the back: 0 is the front, 1 the end of the box.
    fn at(&self, x: f32, y: f32, t: f32) -> Point {
        let d = self.like.deep;
        (x + (self.to.0 - x) * d * t, y + (self.to.1 - y) * d * t)
    }

    fn flat(&self, name: &str, fill: Option<Ink>, q: Vec<Point>) -> Shape {
        let mut s = Shape { nick: None, on: Some(self.id.clone()), back: None, deep: 0.0, casts: false, round: 0, grain: None, fill, free: true, ..self.like.like() };
        s.id = Some(format!("{} {name}", self.id));
        s.add(q, true);
        s
    }

    fn put(&mut self, name: &str, fill: Ink, q: Vec<Point>) {
        let s = self.flat(name, Some(fill), q);
        self.parts.push(s);
    }

    fn seam(&mut self, name: &str, ink: Ink, q: Vec<Point>) {
        let mut s = self.flat(name, None, q);
        s.closed[0] = false;
        (s.ink, s.width) = (Some(ink), self.line);
        self.parts.push(s);
    }

    fn block(&mut self, name: &str, (x, y, w, h): (f32, f32, f32, f32), (t0, t1): (f32, f32)) {
        let (p, q, d) = (self.at(x, y, t0), self.at(x + w, y + h, t0), self.like.deep);
        let mut f = Shape { nick: None, on: Some(self.id.clone()), back: None, casts: false, round: 0, free: true, ..self.like.like() };
        f.id = Some(format!("{} {name}", self.id));
        let rest = (t1 - t0) * d / (1.0 - t0 * d).max(0.05);
        for mut s in solid(f, (p.0, p.1, q.0 - p.0, q.1 - p.1), rest * 100.0, self.to) {
            (s.deep, s.on, s.back, s.free) = (0.0, Some(self.id.clone()), None, true);
            self.parts.push(s);
        }
    }

    fn rect(&mut self, name: &str, (x, y, w, h): (f32, f32, f32, f32), fill: Ink) {
        self.put(name, fill, vec![(x, y), (x + w, y), (x + w, y + h), (x, y + h)]);
    }
}

fn face_of(id: &str) -> bool {
    rx!(" (?:lado|tampa|fundo)$").hit(id)
}

/// A sofa is not a block: who draws gives one box with that name, and here it gets its back, its arms, its cushions and its feet, each
/// one in the same perspective. The same for a bed, a wardrobe, a chest of drawers and a bookcase. One that came with its parts drawn is
/// left as it is.
pub(crate) fn furnish(l: &mut Sheet) {
    for boxed in l.which(|s| s.deep > 0.0 && s.id.is_some() && s.fill.is_some()) {
        let (Some(id), Some(c)) = (l[boxed].id.clone(), l[boxed].fill) else { continue };
        let kinds = rx!(r"^(?:(sofa|couch|poltrona|armchair)|(cama|bed)|(armario|guarda.?roupa|roupeiro|wardrobe|geladeira|fridge)|(comoda|gaveteiro|criado.?mudo|dresser)|(estante|prateleira|bookcase|bookshelf|livreiro))(?: \w+)?$");
        let Some(kind) = kinds.caps(&id).and_then(|m| (1..6).find(|i| m.get(*i).is_some())) else { continue };
        let named = rx!(r"\b(?:encosto|assento|bracos?|cabeceira|colchao|portas?|gavetas?|livros?|prateleiras?|puxador\w*)\b");
        let made = |s: &usize| {
            let Some(i) = l[*s].id.as_ref().filter(|_| *s != boxed) else { return false };
            i.starts_with(&format!("{id} ")) && !face_of(i) || named.hit(i) && l[*s].on.as_ref() == Some(&id)
        };
        let b = l[boxed].frame();
        if l.order.iter().any(made) || b.w < 40.0 || b.h < 30.0 {
            continue;
        }
        let (x, y, w, h) = (b.x, b.y, b.w, b.h);
        let mut m = Maker { like: Shape { lines: Vec::new(), closed: Vec::new(), ..l[boxed].clone() }, id: id.clone(), to: l[boxed].vanish, line: (w.min(h) * 0.022).max(4.0), parts: Vec::new(), after: Vec::new(), front: 0 };
        let (seat, bed) = (kind == 1, kind == 2);
        if seat {
            sofa(l, boxed, &mut m, c);
        } else if bed {
            couch(l, boxed, &mut m, c);
        } else {
            // One that has something on its front was drawn by who made it.
            if l.which(|s| s.on.as_ref() == Some(&id) && !face_of(s.id.as_deref().unwrap_or("")) && s.within(&l[boxed]) > 0.7).is_empty() {
                closet(&mut m, kind, (x, y, w, h), c);
            } else {
                continue;
            }
        }
        // What comes before the front is behind it, and stays there.
        for s in &mut m.parts[..m.front] {
            s.back = Some(id.clone());
        }
        let mut spot = l.at(boxed).unwrap_or(0);
        if seat || bed {
            let faces = [format!("{id} lado"), format!("{id} tampa"), format!("{id} fundo")];
            for s in l.which(|s| faces.iter().any(|f| s.is(f))) {
                spot = spot.min(l.at(s).unwrap_or(spot));
                l.drop_one(s);
            }
            spot = spot.min(l.at(boxed).unwrap_or(spot));
            l[boxed].deep = 0.0;
        }
        l.drop_one(boxed);
        let front = m.front;
        let mut o: Vec<usize> = m.parts.into_iter().map(|s| l.new_one(s)).collect();
        o.insert(front, boxed);
        let after: Vec<usize> = m.after.into_iter().map(|s| l.new_one(s)).collect();
        let start = if seat { 0 } else { o.len() };
        o.splice(start..start, after);
        l.order.splice(spot..spot, o);
    }
}

fn sofa(l: &mut Sheet, boxed: usize, m: &mut Maker, c: Ink) {
    let b = l[boxed].frame();
    let (x, y, w, h, to) = (b.x, b.y, b.w, b.h, m.to);
    let (dark, lit, soft) = (mix(c, COLD, 0.34), mix(c, WARM, 0.26), mix(c, WARM, 0.1));
    let (foot, arm) = (h * 0.08, (w * 0.09).max(h * 0.26).min(w * 0.2));
    let (low, floor, in0, in1) = (y + h * 0.5, y + h - foot, x + arm * 0.8, x + w - arm * 0.8);
    let n = if rx!("^(?:poltrona|armchair)").hit(&m.id) || w < h * 1.5 { 1 } else if w > h * 2.7 { 3 } else { 2 };
    for fx in [x + arm * 0.3, x + w - arm * 0.3 - foot] {
        let q = vec![m.at(fx, floor - 2.0, 0.0), m.at(fx + foot, floor - 2.0, 0.0), m.at(fx + foot * 0.8, y + h, 0.0), m.at(fx + foot * 0.2, y + h, 0.0)];
        let s = m.flat("pe", Some(0x4A_3022), q);
        m.after.push(s);
    }
    m.block("encosto", (in0 - arm * 0.3, y, in1 - in0 + arm * 0.6, h * 0.8), (0.62, 1.0));
    let split = |i: i32| in0 + (in1 - in0) * i as f32 / n as f32;
    for i in 1..n {
        m.seam("costura", dark, vec![m.at(split(i), y + h * 0.06, 0.62), m.at(split(i), low, 0.62)]);
    }
    m.put("almofadas", lit, vec![m.at(in0, low, 0.0), m.at(in1, low, 0.0), m.at(in1, low, 0.62), m.at(in0, low, 0.62)]);
    m.seam("dobra", dark, vec![m.at(in0, low, 0.62), m.at(in1, low, 0.62)]);
    l[boxed].lines = vec![vec![(in0, low), (in1, low), (in1, floor), (in0, floor)]];
    m.front = m.parts.len();
    let cushion = low + (floor - low) * 0.46;
    m.put("frente das almofadas", soft, vec![(in0, low), (in1, low), (in1, cushion), (in0, cushion)]);
    for i in 1..n {
        m.seam("costura", dark, vec![m.at(split(i), low, 0.6), m.at(split(i), low, 0.0), (split(i), cushion)]);
    }
    m.seam("costura", dark, vec![(in0, cushion), (in1, cushion)]);
    let right = to.0 < x + w / 2.0;
    for r in [right, !right] {
        m.block(if r { "braco direito" } else { "braco esquerdo" }, (if r { x + w - arm } else { x }, y + h * 0.24, arm, floor - y - h * 0.24), (0.0, 0.95));
    }
    // What is on a sofa is on the seat, and not stuck to the front.
    let rest = m.at(0.0, low, 0.34);
    let faces = [format!("{} lado", m.id), format!("{} tampa", m.id), format!("{} fundo", m.id)];
    for s in l.order.clone() {
        let r = l[s].frame();
        if s == boxed || l[s].on.as_ref() != Some(&m.id) || l[s].fill.is_none() || faces.iter().any(|f| l[s].is(f)) || r.w > w * 0.6 || r.bottom() < y || r.y > y + h {
            continue;
        }
        l.shift(s, (in1 - 4.0 - r.right()).min(0.0).max(in0 + 4.0 - r.x), rest.1 - r.bottom());
        l[s].free = true;
    }
}

fn couch(l: &mut Sheet, boxed: usize, m: &mut Maker, c: Ink) {
    let b = l[boxed].frame();
    let (x, y, w, h, to) = (b.x, b.y, b.w, b.h, m.to);
    let (dark, lit, sheet, wood) = (mix(c, COLD, 0.34), mix(c, WARM, 0.26), 0xF6_F2E8, 0x7A_4E2E);
    let (top, foot) = (y + h * 0.22, h * 0.16);
    m.put("cabeceira", wood, vec![m.at(x - w * 0.02, y - h * 0.55, 1.0), m.at(x + w * 1.02, y - h * 0.55, 1.0), m.at(x + w * 1.02, y + h, 1.0), m.at(x - w * 0.02, y + h, 1.0)]);
    m.block("base", (x, y + h * 0.5, w, h * 0.5 - foot), (0.0, 1.0));
    if let Some(s) = m.parts.last_mut() {
        s.fill = Some(wood);
    }
    let from = m.parts.len();
    m.block("colchao", (x, top, w, h * 0.32), (0.0, 1.0));
    for s in &mut m.parts[from..] {
        s.fill = Some(if s.id.as_ref().is_some_and(|i| i.ends_with(" lado")) { mix(sheet, 0x3C_3C6E, 0.2) } else { sheet });
    }
    for i in 0..2 {
        let (px, pw) = (x + w * (0.08 + 0.45 * i as f32), w * 0.39);
        let q = vec![m.at(px, top - h * 0.03, 0.72), m.at(px + pw, top - h * 0.03, 0.72), m.at(px + pw, top - h * 0.22, 0.93), m.at(px, top - h * 0.22, 0.93)];
        let s = Shape { ink: Some(0xC4_C4D6), width: m.line, ..m.flat("travesseiro", Some(WHITE), q) };
        m.after.push(s);
    }
    l[boxed].lines = vec![vec![m.at(x, top, 0.62), m.at(x + w, top, 0.62), m.at(x + w, top, 0.0), (x + w, y + h * 0.66), (x, y + h * 0.66), m.at(x, top, 0.0)]];
    m.front = m.parts.len();
    m.put("dobra", lit, vec![m.at(x, top, 0.62), m.at(x + w, top, 0.62), m.at(x + w, top, 0.5), m.at(x, top, 0.5)]);
    m.seam("costura", dark, vec![(x, top), (x + w, top)]);
    if to.0 > x + w + 1.0 || to.0 < x - 1.0 {
        let s = if to.0 > x + w { x + w } else { x };
        m.put("lateral", dark, vec![m.at(s, top, 0.0), m.at(s, top, 0.62), m.at(s, y + h * 0.66, 0.62), m.at(s, y + h * 0.66, 0.0)]);
    }
    for fx in [x, x + w - foot] {
        let s = m.flat("pe", Some(wood), vec![(fx, y + h - foot - 1.0), (fx + foot, y + h - foot - 1.0), (fx + foot, y + h), (fx, y + h)]);
        m.after.push(s);
    }
}

fn closet(m: &mut Maker, kind: usize, (x, y, w, h): (f32, f32, f32, f32), c: Ink) {
    let (dark, soft, metal, g) = (mix(c, COLD, 0.34), mix(c, WARM, 0.1), 0xE8_D6A8, w.min(h) * 0.05);
    let row = |n: i32, i: i32| {
        let each = (h - g * (n as f32 + 1.0)) / n as f32;
        (y + g + i as f32 * (each + g), each)
    };
    if kind == 3 && rx!("geladeira|fridge").hit(&m.id) {
        m.seam("vao", dark, vec![(x, y + h * 0.32), (x + w, y + h * 0.32)]);
        m.rect("puxador", (x + w * 0.12, y + h * 0.12, g, h * 0.14), dark);
        m.rect("puxador", (x + w * 0.12, y + h * 0.38, g, h * 0.22), dark);
    } else if kind == 3 {
        let n = if w > h * 0.8 { 3 } else { 2 };
        for i in 0..n {
            let wide = (w - g * (n as f32 + 1.0)) / n as f32;
            let dx = x + g + i as f32 * (wide + g);
            m.rect("porta", (dx, y + g, wide, h - 2.4 * g), soft);
            let hand = if i < n / 2 || n == 3 && i == 1 { dx + wide - g * 1.4 } else { dx + g * 0.6 };
            m.rect("puxador", (hand, y + h * 0.46, g * 0.8, h * 0.09), metal);
        }
    } else if kind == 4 {
        let n = if h > w * 1.1 { 4 } else if h > w * 0.5 { 3 } else { 2 };
        for i in 0..n {
            let (dy, each) = row(n, i);
            m.rect("gaveta", (x + g, dy, w - 2.0 * g, each), soft);
            m.rect("puxador", (x + w / 2.0 - w * 0.07, dy + each * 0.42, w * 0.14, (each * 0.14).max(5.0)), metal);
        }
    } else {
        let n = (f64::from(h / (w * 0.34).max(60.0)).round_ties_even() as i32).clamp(2, 5);
        for i in 0..n {
            let (dy, each) = row(n, i);
            m.rect("vao", (x + g, dy, w - 2.0 * g, each), dark);
            let (mut px, mut j) = (x + g * 1.6, 0);
            while px < x + w - g * 2.0 {
                let luck = (i * 7 + j * 5 + i * j) % 11;
                let wide = (w * (0.05 + 0.012 * (luck % 4) as f32)).max(9.0);
                j += 1;
                if luck == 3 || luck == 9 {
                    px += wide * 1.7;
                    continue;
                }
                if px + wide > x + w - g * 1.4 {
                    break;
                }
                let high = each * (0.62 + 0.06 * (luck % 5) as f32);
                m.rect("livro", (px, dy + each - high, wide - 2.0, high), [0xC0_4A3A, 0x3A_6E8C, 0xE2_B24A, 0x52_865C, 0x78_548C][((i * 2 + j - 1) % 5) as usize]);
                px += wide;
            }
        }
    }
}

/// A roof on a box goes back as far as the box does, and hides its lid.
pub(crate) fn roofs(l: &mut Sheet) {
    for boxed in l.which(|s| s.deep > 0.0 && s.id.is_some()) {
        let (b, id, k, to) = (l[boxed].frame(), l[boxed].id.clone().unwrap_or_default(), l[boxed].deep, l[boxed].vanish);
        let lid = format!("{id} tampa");
        let over = |s: &Shape| {
            let r = s.frame();
            s.on.as_ref() == Some(&id) && s.fill.is_some() && !s.is(&lid) && r.w >= b.w * 0.92 && r.y < b.y - b.h * 0.1 && (r.bottom() - b.y).abs() < b.h * 0.2
        };
        let Some(roof) = l.first(over) else { continue };
        l.remove(|s| s.is(&lid));
        let name = l[roof].id.get_or_insert_with(|| format!("telhado de {id}")).clone();
        let mine = format!("{name} ");
        // It drew the other side by itself.
        if l[roof].lines.len() != 1 || l.order.iter().any(|s| *s != roof && l[*s].id.as_ref().is_some_and(|i| i.starts_with(&mine))) {
            continue;
        }
        let mut all = l[roof].lines[0].clone();
        all.extend_from_within(..);
        let half = all.len() / 2;
        for p in &mut all[half..] {
            *p = (p.0 + (to.0 - p.0) * k, p.1 + (to.1 - p.1) * k);
        }
        let mut side = Shape { on: Some(name.clone()), back: Some(name.clone()), round: 0, grain: None, casts: false, ..l[roof].like() };
        side.id = Some(format!("{name} lado"));
        side.fill = side.fill.map(|f| mix(f, COLD, 0.28));
        side.add(hull(all), true);
        let at = l.at(roof).unwrap_or(0);
        l.insert(at, side);
    }
}

/// The string around all the nails.
fn hull(mut p: Vec<Point>) -> Vec<Point> {
    p.sort_by(|a, b| a.0.total_cmp(&b.0).then(a.1.total_cmp(&b.1)));
    let mut o: Vec<Point> = Vec::new();
    for _ in 0..2 {
        let from = o.len();
        for q in &p {
            while o.len() >= from + 2 {
                let (a, b) = (o[o.len() - 2], o[o.len() - 1]);
                let side = (f64::from(b.0) - f64::from(a.0)) * f64::from(q.1 - a.1) - (f64::from(b.1) - f64::from(a.1)) * f64::from(q.0 - a.0);
                if side > 0.0 {
                    break;
                }
                o.pop();
            }
            o.push(*q);
        }
        o.pop();
        p.reverse();
    }
    o
}

/// "5 -90 -30 0.8": the same thing again and again, each time that far from the last one and that much smaller. A row of trees or of
/// windows is asked for once, and what is on it goes along.
pub(crate) fn repeat(l: &mut Sheet, most: usize) {
    for s in l.order.clone() {
        let Some(v) = l[s].again.take() else { continue };
        let (n, k) = ((v[0] as i32).clamp(1, 12), v[3].clamp(0.4, 1.6));
        let mut all = l.kin(s);
        all.sort_by_key(|s| l.at(*s));
        let b = l.around(&all);
        let foot = (b.x + b.w / 2.0, b.bottom());
        let (back, mut front) = (l.at(all[0]).unwrap_or(0), l.at(all[all.len() - 1]).map_or(0, |i| i + 1));
        let ours = |l: &Sheet, id: &Option<String>| id.is_some() && all.iter().any(|s| l[*s].id == *id);
        let (mut dx, mut dy, mut size) = (0.0, 0.0, 1.0);
        for i in 2..=n {
            if l.order.len() + all.len() > most {
                break;
            }
            (dx, dy) = (dx + v[1] * size, dy + v[2] * size);
            size *= k;
            let mut copy = Vec::new();
            for &x in &all {
                let from = &l[x];
                let mut c = from.copy(|p| (foot.0 + dx + (p.0 - foot.0) * size, foot.1 + dy + (p.1 - foot.1) * size));
                let next = |id: &Option<String>| if ours(l, id) { id.as_ref().map(|i_| format!("{i_} {i}")) } else { id.clone() };
                c.id = from.id.as_ref().map(|id| format!("{id} {i}"));
                c.width = if from.ink.is_some() { (from.width * size).max(3.0) } else { from.width };
                (c.on, c.back) = (next(&from.on), next(&from.back));
                c.nick = from.nick.clone().or_else(|| from.id.clone());
                copy.push(c);
            }
            let copy: Vec<usize> = copy.into_iter().map(|c| l.new_one(c)).collect();
            let at = if k < 0.999 { back } else { front };
            front += copy.len();
            l.order.splice(at..at, copy);
        }
    }
}

/// The sun that is in the drawing is the light of the drawing.
pub(crate) fn sun(l: &Sheet, sheet: Point) -> Option<Point> {
    let shines = |s: &Shape| {
        s.on.is_none() && s.id.as_ref().is_some_and(|i| rx!(r"^(?:(?:o|a) )?(?:sol|lua|sun|moon)\b").hit(i) && !rx!(r"\b(?:reflexo|raios?|brilho)\b").hit(i)) && s.middle().1 < sheet.1 * 0.6
    };
    let sun = l.first(shines)?;
    let (mut x, mut y, mut all) = (0.0, 0.0, 0.0);
    for s in &l.order {
        let s_ = &l[*s];
        if *s == sun || s_.scene(sheet) || s_.on == l[sun].id || floats(s_.id.as_deref().unwrap_or("")) {
            continue;
        }
        let (a, m) = (s_.area(), s_.middle());
        (x, y, all) = (x + f64::from(m.0) * a, y + f64::from(m.1) * a, all + a);
    }
    if all < 1.0 {
        return None;
    }
    let at = l[sun].middle();
    let (dx, dy) = (f64::from(at.0) - x / all, (f64::from(at.1) - y / all).min(f64::from(-sheet.1) * 0.12));
    let n = (dx * dx + dy * dy).sqrt();
    Some(((dx / n) as f32, (dy / n) as f32))
}

/// What is far takes the color of the air: "longe" and "meio".
pub(crate) fn air(l: &mut Sheet, sheet: Point) {
    let Some((sky, fill)) = l.first(|s| s.scene(sheet) && s.frame().y <= sheet.1 * 0.05).and_then(|s| Some((s, l[s].fill?))) else { return };
    let air = l[sky].blend.map_or(fill, |b| mix(fill, b, 0.7));
    for s in l.order.clone() {
        let s = &mut l[s];
        let k = [0.0, 0.24, 0.46][usize::from(s.far.min(2))];
        if k != 0.0 {
            s.far = 0;
            for c in [&mut s.fill, &mut s.blend, &mut s.ink] {
                *c = c.map(|c| mix(c, air, k));
            }
        }
    }
}

/// The shadow of what stands, with its own shape, lying on the floor on the side away from the light. None when there is no room for it
/// to lie down.
pub(crate) fn lying(l: &Sheet, kin: &[usize], ground: f32, light: Point, sheet: Point) -> Option<Shape> {
    let high = ground - kin.iter().map(|s| l[*s].frame().y).fold(ground, f32::min);
    let lean = (-light.0 / light.1.abs().max(0.35) * 0.75).clamp(-1.05, 1.05);
    let flat = ((sheet.1 - ground - 3.0) * 0.92 / high.max(1.0)).min(0.26);
    if high < 20.0 || flat < 0.07 {
        return None;
    }
    let mut o = Shape::default();
    for s in kin.iter().map(|s| &l[*s]).filter(|s| s.tone.is_none() && s.text.is_none()) {
        let rims = if s.fill.is_some() {
            s.lines.clone()
        } else if s.width >= 5.0 {
            s.lines.iter().flat_map(|w| thick(w, false, s.width, 12)).collect()
        } else {
            Vec::new()
        };
        for mut q in rims {
            for p in &mut q {
                let up = ground - p.1;
                *p = (p.0 + up * lean, ground + up * flat);
            }
            // All the same way around, or two that cross would leave a hole.
            if turned(&q) < 0.0 {
                q.reverse();
            }
            o.add(q, true);
        }
    }
    (!o.lines.is_empty()).then_some(o)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::shapes::Tone;

    #[test]
    fn a_shade_is_not_a_part_of_the_shadow() {
        let mut s = Shape { fill: Some(1), tone: Some(Tone::Shade), ..Shape::default() };
        s.add(vec![(0.0, 0.0), (50.0, 0.0), (50.0, 100.0)], true);
        let l = Sheet::from(vec![s]);
        assert!(lying(&l, &[0], 100.0, (-0.6, -0.8), (1000.0, 800.0)).is_none());
    }
}
