//! What a surface is made of, a color that turns into another, and words. All of it in flat colors, because it is a brush that will do it,
//! and always the same for the same shape: a drawing that is made again to change one piece cannot come out with other bricks.
//! src/Grain.cs, with its numbers.
use crate::canvas::{bezier, curve, Canvas};
use crate::easel::{apart, SHARP, SIDE};
use crate::flair::gray;
use crate::letters::{outlines, Faces};
use crate::rx::{group, rx, Rx};
use crate::shapes::{mix, Frame, Ink, Point, Shape, COLD, WHITE};
use boxbox_guarda::text::plain;

/// The name of a surface, with the words people and AIs use for it.
pub fn kind(said: &str) -> Option<&'static str> {
    const KINDS: [&str; 17] = ["tijolo", "madeira", "tabuas", "grama", "pelo", "escama", "pontos", "listras", "xadrez", "pedra", "agua", "folhas", "ladrilho", "estrelas", "neve", "chuva", "areia"];
    let words: [(&str, &Rx); 17] = [
        ("tijolo", rx!("^(?:brick)")),
        ("madeira", rx!("^(?:wood)")),
        ("tabuas", rx!("^(?:tabua|assoalho|plank)")),
        ("grama", rx!("^(?:grass|capim|mato|relva)")),
        ("pelo", rx!("^(?:fur|pelagem|cabelo|hair|palha)")),
        ("escama", rx!("^(?:scale|telha)")),
        ("pontos", rx!("^(?:bolinha|dot)")),
        ("areia", rx!("^(?:sand|terra|poeira)")),
        ("listras", rx!("^(?:listra|stripe|tecido)")),
        ("xadrez", rx!("^(?:check|quadricula)")),
        ("pedra", rx!("^(?:stone|rocha|rock)")),
        ("agua", rx!("^(?:onda|wave|water|mar)")),
        ("folhas", rx!("^(?:folha|leaf|leaves|folhagem)")),
        ("ladrilho", rx!("^(?:piso|azulejo|tile)")),
        ("estrelas", rx!("^(?:estrela|star)")),
        ("neve", rx!("^(?:snow)")),
        ("chuva", rx!("^(?:rain)")),
    ];
    let s = plain(said).trim().to_owned();
    KINDS.into_iter().find(|k| s.starts_with(k)).or_else(|| words.iter().find(|w| w.1.hit(&s)).map(|w| w.0))
}

/// A number between 0 and 1 that belongs to a place: the same place always has the same one.
fn luck(a: i32, b: i32, c: i32) -> f32 {
    let h = a.wrapping_mul(374_761_393).wrapping_add(b.wrapping_mul(668_265_263)).wrapping_add(c.wrapping_mul(1_274_126_177)) as u32;
    let h = (h ^ h >> 13).wrapping_mul(1_274_126_177);
    ((h ^ h >> 16) & 0xFF_FFFF) as f32 / 16_777_216.0
}

fn tone(s: &Shape, c: Ink, k: f32) -> Ink {
    let o = if k < 0.0 { mix(c, COLD, -k) } else { mix(c, 0xFF_FAE2, k) };
    if s.way.as_deref() == Some("lapis") { gray(o) } else { o }
}

/// As many colors as the eye needs not to see where each one ends, and no more than a hand has the patience to mix.
fn steps(a: Ink, b: Ink) -> usize {
    ((apart(a, b).sqrt() / 0.04).round_ties_even() as usize).clamp(4, 13)
}

/// A color that turns into another from the top to the bottom.
pub(crate) fn turns(c: &mut Canvas, s: &Shape, fill: Ink) {
    let (b, Some(blend)) = (s.frame(), s.blend) else { return };
    if b.w < 4.0 || b.h < 4.0 {
        return;
    }
    let n = steps(fill, blend);
    let each = b.h / n as f32;
    let straight = matches!(s.way.as_deref(), Some("chapado" | "pixel"));
    let wave = if b.w > b.h * 1.2 && !straight { (each * 0.34).min(b.w * 0.012) } else { 0.0 };
    for i in 0..n {
        let (ink, y) = (mix(fill, blend, i as f32 / (n as f32 - 1.0)), b.y + each * i as f32);
        if i == 0 || wave < 1.5 {
            c.block(b.x - 1.0, y, b.w + 2.0, b.bottom() - y + 1.5, ink);
            continue;
        }
        // A sky is laid in long strokes, and where one color ends and the next begins there is no ruler.
        let mut p = vec![(b.right() + 2.0, b.bottom() + 2.0), (b.x - 2.0, b.bottom() + 2.0)];
        let turn = i as f64;
        p.extend((0..=48).map(|j| {
            let t = j as f32 / 48.0;
            let far = f64::from(t);
            let up = (far * (5.2 + (i % 3) as f64) + turn * 2.1).sin() * 0.7 + (far * (11.5 + (i % 2 * 2) as f64) + turn * 1.3).sin() * 0.3;
            (b.x - 2.0 + (b.w + 4.0) * t, y + wave * up as f32)
        }));
        c.area(&[p], ink);
    }
}

/// From here to there, one step at a time.
fn along(from: f32, to: f32, step: f32) -> impl Iterator<Item = f32> {
    std::iter::successors(Some(from), move |v| Some(v + step)).take_while(move |v| *v < to && step > 0.0)
}

fn line(c: &mut Canvas, ink: Ink, width: f32, p: &[Point]) {
    c.line(&curve(p), false, width, ink);
}

/// The bricks, the grass, the waves.
pub(crate) fn marks(c: &mut Canvas, s: &Shape, fill: Ink) {
    let (b, Some(grain)) = (s.frame(), s.grain) else { return };
    if b.w < 4.0 || b.h < 4.0 {
        return;
    }
    let u = (b.w.min(b.h) / 7.0).clamp(12.0, 44.0);
    let (dark, light) = (tone(s, fill, -0.2), tone(s, fill, 0.3));
    if let [q] = &s.lines[..] {
        if q.len() == 4 && s.id.as_ref().is_some_and(|i| i.ends_with(" lado")) {
            if grain == "tijolo" || grain == "tabuas" {
                aside(c, grain == "tijolo", q, u, if grain == "tijolo" { light } else { dark });
            }
            return;
        }
    }
    // The color under a mark: where the surface turns from one color into another, the mark turns with it.
    let under = |y: f32| s.blend.map_or(fill, |to| mix(fill, to, (f64::from(((y - b.y) / b.h).clamp(0.0, 1.0) * 3.0).round_ties_even() as f32) / 3.0));
    let (right, bottom) = (b.right(), b.bottom());
    match grain {
        "tijolo" => {
            let h = u * 0.95;
            let w = h * 2.1;
            for (row, y) in (0..).zip(along(b.y, bottom, h)) {
                for i in (-1..).take_while(|i| b.x + *i as f32 * w < right) {
                    let x = b.x + i as f32 * w + (row % 2) as f32 * w / 2.0;
                    if luck(i, row, 3) > 0.8 {
                        c.block(x, y, w, h, dark);
                    }
                    line(c, light, 4.0, &[(x, y), (x, y + h)]);
                }
                line(c, light, 4.0, &[(b.x, y), (right, y)]);
            }
        }
        "madeira" => {
            let up = b.h > b.w * 1.2;
            let (wide, long) = if up { (b.w, b.h) } else { (b.h, b.w) };
            let (mut a, mut n) = (u * 0.5, 0);
            while a < wide {
                let from = long * 0.5 * luck(n, 2, 5) * (n % 2) as f32;
                let to = long * (1.0 - 0.4 * luck(n, 3, 5) * ((n + 1) % 2) as f32);
                let mut p = Vec::new();
                let mut t = from;
                while t <= to + 1.0 {
                    let q = a + f64::from(t / long * 7.0 + n as f32 * 1.7).sin() as f32 * u * 0.16;
                    p.push(if up { (b.x + q, b.y + t) } else { (b.x + t, b.y + q) });
                    t += (long / 9.0).max(8.0);
                }
                if p.len() > 1 {
                    line(c, if n % 3 == 2 { light } else { dark }, 4.0, &p);
                }
                a += u * (0.8 + 0.7 * luck(n, 1, 5));
                n += 1;
            }
            if wide > 60.0 {
                let (x, y) = if up { (b.x + b.w * 0.3, b.y + b.h * 0.8) } else { (b.x + b.w * 0.86, b.y + b.h * 0.74) };
                c.oval(x - u * 0.34, y - u * 0.5, u * 0.68, u, dark);
                c.oval(x - u * 0.16, y - u * 0.28, u * 0.32, u * 0.56, fill);
            }
        }
        "tabuas" => {
            let each = u * 1.5;
            if b.h > b.w * 1.6 {
                for x in along(b.x + each, right, each) {
                    line(c, dark, 5.0, &[(x, b.y), (x, bottom)]);
                }
            } else {
                for (n, y) in (0..).zip(along(b.y, bottom, each)) {
                    line(c, dark, 5.0, &[(b.x, y), (right, y)]);
                    for x in along(b.x + each * 4.0 * luck(n, 1, 9), right, each * 5.0) {
                        line(c, dark, 5.0, &[(x, y), (x, y + each)]);
                    }
                }
            }
        }
        "ladrilho" => {
            let to = if s.vanish == (0.0, 0.0) { (b.x + b.w / 2.0, b.y - b.h * 0.3) } else { (s.vanish.0.min(right).max(b.x), s.vanish.1.min(b.y - 4.0)) };
            for i in -14..=14 {
                line(c, dark, 4.0, &[to, (b.x + b.w / 2.0 + i as f32 * b.w / 7.0, bottom)]);
            }
            let (deep, mut last) = (bottom - to.1, f32::MAX);
            for i in 1..12 {
                let y = to.1 + deep / (1.0 + i as f32 * 0.22);
                if y > b.y + 6.0 && last - y > 13.0 {
                    line(c, dark, 4.0, &[(b.x, y), (right, y)]);
                    last = y;
                }
            }
        }
        "areia" => {
            for i in 0..(b.w * b.h / 1500.0).min(170.0) as i32 {
                let (x, y, r) = (b.x + b.w * luck(i, 1, 51), b.y + b.h * luck(i, 2, 51), 2.4 + 2.6 * luck(i, 3, 51));
                let ink = if i % 3 == 0 { light } else { tone(s, under(y), -0.15) };
                c.oval(x - r * 1.3, y - r, r * 2.6, r * 2.0, ink);
            }
        }
        "grama" | "pelo" => {
            let (fur, ground) = (grain == "pelo", b.w > b.h * 1.6);
            let (mut y, mut row) = (b.y + u * 0.5, 0);
            while y < bottom + u {
                let k = if ground && !fur { 0.55 + 0.9 * (y - b.y) / b.h } else { 1.0 };
                let size = u * k;
                for i in (0..).take_while(|i| b.x + *i as f32 * size * 1.7 < right + size) {
                    let l = luck(i, row, 7);
                    if l < if fur { 0.3 } else { 0.4 } {
                        continue;
                    }
                    let x = b.x + (i as f32 + 0.8 * luck(i, row, 8) + (row % 2) as f32 * 0.5) * size * 1.7;
                    let (w, ink) = ((5.0 * k).max(4.0), tone(s, under(y), if l > 0.8 { 0.26 } else { -0.2 }));
                    if fur {
                        line(c, ink, w, &[(x, y), (x + size * 0.22, y + size * 0.62)]);
                    } else {
                        let (d, z) = (y + size * 0.8 * (luck(i, row, 9) - 0.5), size * (0.6 + 0.35 * l));
                        line(c, ink, w, &[(x, d), (x - z * 0.42, d - z * 0.5)]);
                        line(c, ink, w, &[(x + z * 0.04, d), (x + z * 0.02, d - z * 0.85)]);
                        line(c, ink, w, &[(x + z * 0.08, d), (x + z * 0.5, d - z * 0.58)]);
                    }
                }
                y += size * if fur { 1.05 } else { 1.5 };
                row += 1;
            }
        }
        "escama" => {
            let r = u * 0.75;
            for (row, y) in (0..).zip(along(b.y, bottom + r, r * 1.05)) {
                for i in (-1..).take_while(|i| b.x + *i as f32 * r * 2.0 < right + r) {
                    let x = b.x + i as f32 * r * 2.0 + (row % 2) as f32 * r;
                    let p: Vec<Point> = (0..=12)
                        .map(|j| {
                            let t = (10.0 + 160.0 * f64::from(j) / 12.0).to_radians();
                            (x + r + r * t.cos() as f32, y + r * t.sin() as f32)
                        })
                        .collect();
                    c.line(&p, false, 4.0, dark);
                }
            }
        }
        "pontos" => {
            let r = (u * 0.3).max(4.0);
            for (row, y) in (0..).zip(along(b.y + u * 0.6, bottom, u * 1.25)) {
                for i in (0..).take_while(|i| b.x + *i as f32 * u * 1.6 < right + u) {
                    let x = b.x + (i as f32 + (row % 2) as f32 * 0.5 + 0.2) * u * 1.6;
                    c.oval(x - r, y - r, 2.0 * r, 2.0 * r, if row % 3 == 1 { light } else { dark });
                }
            }
        }
        "listras" => {
            for y in along(b.y + u, bottom, u * 2.0) {
                c.block(b.x - 1.0, y, b.w + 2.0, u, light);
            }
        }
        "xadrez" => {
            let each = u * 1.3;
            for j in (0..).take_while(|j| b.y + *j as f32 * u * 1.3 < bottom) {
                for i in (j % 2..).step_by(2).take_while(|i| b.x + *i as f32 * u * 1.3 < right) {
                    c.block(b.x + i as f32 * u * 1.3, b.y + j as f32 * u * 1.3, each, each, dark);
                }
            }
        }
        "pedra" => {
            let h = u * 1.5;
            for (row, y) in (0..).zip(along(b.y, bottom, h)) {
                let (mut x, mut i) = (b.x - h * luck(row, 1, 4), 0);
                while x < right {
                    let (w, l) = (h * (1.1 + 0.9 * luck(i, row, 5)), luck(i, row, 6));
                    let q = soft(Frame { x: x + 2.5, y: y + 2.5, w: w - 5.0, h: h - 5.0 }, h * 0.32);
                    c.line(&q, true, 5.0, dark);
                    c.area(&[q], if l > 0.72 { tone(s, fill, 0.16) } else if l < 0.3 { tone(s, fill, -0.1) } else { fill });
                    x += w;
                    i += 1;
                }
            }
        }
        "agua" => {
            let (mut y, mut row) = (b.y + u * 0.7, 0);
            while y < bottom {
                let k = 0.6 + 0.9 * (y - b.y) / b.h;
                for i in (0..).take_while(|i| b.x + *i as f32 * u * 4.0 * k < right) {
                    let l = luck(i, row, 11);
                    if l < 0.42 {
                        continue;
                    }
                    let x = b.x + (i as f32 + 0.7 * luck(i, row, 12)) * u * 4.0 * k;
                    let (w, up) = (u * k * (1.2 + 1.2 * l), u * k * 0.16);
                    let ink = tone(s, under(y), if l > 0.7 { 0.42 } else { -0.14 });
                    line(c, ink, (5.0 * k).max(4.0), &[(x, y), (x + w / 4.0, y - up), (x + w / 2.0, y), (x + w * 0.75, y - up), (x + w, y)]);
                }
                y += u * 1.5 * k;
                row += 1;
            }
        }
        "folhas" => {
            for (row, y) in (0..).zip(along(b.y + u * 0.4, bottom + u, u * 0.95)) {
                for i in (0..).take_while(|i| b.x + *i as f32 * u * 1.35 < right + u) {
                    let l = luck(i, row, 21);
                    if l < 0.38 {
                        continue;
                    }
                    let x = b.x + (i as f32 + 0.6 * luck(i, row, 22) + (row % 2) as f32 * 0.5) * u * 1.35;
                    let lit = (x - b.x - b.w / 2.0) * s.light.0 + (y - b.y - b.h / 2.0) * s.light.1 > 0.0;
                    c.area(&[leaf(x, y, u * (0.34 + 0.2 * l), l * 360.0)], if l > 0.74 || lit && l > 0.6 { tone(s, fill, 0.24) } else { dark });
                }
            }
        }
        "estrelas" | "neve" => {
            let snow = grain == "neve";
            let (most, each, least, ink) = if snow { (130.0, 5200.0, 4.0, WHITE) } else { (70.0, 9000.0, 2.6, 0xFF_F4CE) };
            for i in 0..(b.w * b.h / each).min(most) as i32 {
                let (x, y) = (b.x + b.w * luck(i, 1, 31), b.y + b.h * luck(i, 2, 31));
                let r = least + 3.4 * luck(i, 3, 31) * luck(i, 4, 31);
                c.oval(x - r, y - r, 2.0 * r, 2.0 * r, ink);
            }
        }
        _ => {
            for i in 0..(b.w * b.h / 6000.0).min(110.0) as i32 {
                let (x, y, h) = (b.x + b.w * luck(i, 1, 41), b.y + b.h * luck(i, 2, 41), 22.0 + 20.0 * luck(i, 3, 41));
                line(c, tone(s, under(y), 0.4), 4.0, &[(x, y), (x - h * 0.3, y + h)]);
            }
        }
    }
}

/// The face of a box that goes away: the rows close in on each other toward the back, the way the edges do.
fn aside(c: &mut Canvas, brick: bool, q: &[Point], u: f32, ink: Ink) {
    let (a, b, e, d) = (q[0], q[1], q[2], q[3]);
    let (near, far) = ((d.1 - a.1).abs(), (e.1 - b.1).abs());
    let rows = f64::from(near / (u * if brick { 0.95 } else { 1.5 })).round_ties_even().max(2.0) as i32;
    let cols = f64::from((b.0 - a.0).abs() / u * 0.7).round_ties_even().max(2.0) as i32;
    let at = |t: f32, v: f32| {
        let k = t * near / (t * near + (1.0 - t) * far.max(1.0));
        let (top, low) = (a.1 + (b.1 - a.1) * k, d.1 + (e.1 - d.1) * k);
        (a.0 + (b.0 - a.0) * k, top + (low - top) * v)
    };
    let row = |r: i32| r as f32 / rows as f32;
    for r in 0..=rows {
        c.line(&[at(0.0, row(r)), at(1.0, row(r))], false, 4.0, ink);
        if r < rows && brick {
            for i in 0..cols {
                let t = (i as f32 + if r % 2 == 0 { 0.5 } else { 1.0 }) / cols as f32;
                if t < 0.99 {
                    c.line(&[at(t, row(r)), at(t, row(r + 1))], false, 4.0, ink);
                }
            }
        }
    }
}

/// A rectangle with round corners.
fn soft(b: Frame, c: f32) -> Vec<Point> {
    let c = c.min(b.w.min(b.h) / 2.0).max(1.0);
    let corners = [(b.x + c, b.y + c, 180.0), (b.right() - c, b.y + c, 270.0), (b.right() - c, b.bottom() - c, 0.0), (b.x + c, b.bottom() - c, 90.0)];
    let corner = |(x, y, from): (f32, f32, f64)| {
        (0..=6).map(move |i| {
            let t = (from + 15.0 * f64::from(i)).to_radians();
            (x + c * t.cos() as f32, y + c * t.sin() as f32)
        })
    };
    corners.into_iter().flat_map(corner).collect()
}

fn leaf(x: f32, y: f32, r: f32, turn: f32) -> Vec<Point> {
    let (sin, cos) = f64::from(turn).to_radians().sin_cos();
    let at = |a: f64, b: f64| {
        let r = f64::from(r);
        ((f64::from(x) + a * r * cos - b * r * sin) as f32, (f64::from(y) + a * r * sin + b * r * cos) as f32)
    };
    bezier(at(-1.0, 0.0), at(-0.4, -0.8), at(0.5, -0.7), at(1.1, 0.0), 8).chain(bezier(at(1.1, 0.0), at(0.5, 0.7), at(-0.4, 0.8), at(-1.0, 0.0), 8)).collect()
}

// ---- words

/// What is asked of the letters: where they begin, how large they are, and "middle" or "end".
pub(crate) struct Place<'a> {
    pub at: Point,
    pub size: f32,
    pub anchor: Option<&'a str>,
    pub face: Option<&'a str>,
}

/// The outline of each letter, as a shape like any other: it can be painted, moved and changed of color. The letters are the ones of the
/// font, never drawn by an AI, that writes them wrong.
pub(crate) fn write(p: &mut Shape, text: &str, place: &Place, faces: Faces) {
    let text = rx!(r"[ \t]+").swap(&rx!(r"\s*(?:\\n|\|)\s*").swap(text, "\n"), " ");
    let text: String = text.trim().chars().take(60).collect();
    if text.is_empty() {
        return;
    }
    let size = place.size.clamp(32.0, 400.0);
    let wanted = place.face.map(|f| plain(f).trim().to_owned()).filter(|f| ["grossa", "redonda", "serifa", "mao", "normal"].contains(&f.as_str()));
    let lines = faces(wanted.as_deref().unwrap_or("")).map(|f| outlines(&f, &text, size)).unwrap_or_default();
    let mut s = Shape { lines, ..Shape::default() };
    let b = s.frame();
    let left = match place.anchor {
        Some("middle") => place.at.0 - b.w / 2.0,
        Some("end") => place.at.0 - b.w,
        _ => place.at.0,
    };
    let top = place.at.1 - size * 0.74 * if text.contains('\n') { 0.5 } else { 1.0 };
    p.text = Some(text);
    s.bend(|q| (q.0 + left - b.x, q.1 + top - b.y));
    for w in s.lines {
        p.add(w, true);
    }
}

/// On a sign, the words stay inside of the sign and in the middle of it, as large as they fit. `alone`: it is the only line of the sign.
pub(crate) fn seat(s: &mut Shape, on: Option<&Shape>, sheet: Point, alone: bool) {
    let b = s.frame();
    let h = on.map_or(Frame { x: sheet.0 * 0.02, y: sheet.1 * 0.02, w: sheet.0 * 0.96, h: sheet.1 * 0.96 }, Shape::frame);
    if b.w < 1.0 || b.h < 1.0 {
        return;
    }
    let (room, high) = if on.is_some() { (0.84, 0.66) } else { (1.0, 1.0) };
    let fits = (h.w * room / b.w).min(h.h * high / b.h);
    let mut k = if on.is_some() && b.h < h.h * 0.35 && b.w < h.w * 0.75 { fits.min(1.8) } else { fits.min(1.0) };
    let (cx, cy) = b.middle();
    let within = |v: f32, half: f32, from: f32, to: f32| (to - half).min(v).max(from + half);
    let (tx, ty) = if let Some(on) = on.filter(|_| alone) {
        let m = on.middle();
        (m.0, if (cy - m.1).abs() < h.h * 0.28 && b.h * k < h.h * 0.4 { cy } else { m.1 })
    } else if on.is_some() {
        // A sign with many lines: each one stays in its place.
        k = (h.w * 0.9 / b.w).min(h.h * 0.9 / b.h).min(1.0);
        (within(cx, b.w * k / 2.0, h.x + h.w * 0.05, h.right() - h.w * 0.05), within(cy, b.h * k / 2.0, h.y + h.h * 0.05, h.bottom() - h.h * 0.05))
    } else {
        (within(cx, b.w * k / 2.0, h.x, h.right()), within(cy, b.h * k / 2.0, h.y, h.bottom()))
    };
    s.bend(|p| (tx + (p.0 - cx) * k, ty + (p.1 - cy) * k));
}

/// The words the person wants to see written, exactly as they were given.
pub fn wanted(what: &str) -> Vec<String> {
    let quoted = rx!(r#"["“”«]([^"“”»]{1,60})["“”»]|(?<=\s)'([^']{2,60})'"#);
    let mut o: Vec<String> = quoted.all(what).iter().map(|m| if m.get(1).is_some() { group(m, 1) } else { group(m, 2) }.trim().to_owned()).collect();
    if o.is_empty() {
        let said = rx!(r"(?i)\b(?:escrit[oa]s?|escrevendo|dizendo|(?:com|e) (?:o texto|a palavra|as palavras|a frase|os dizeres)|que (?:diz|diga)|written|saying|that says)\s*:?\s+(?!n[oa]s?\b|em\b|on\b|in\b)(.{1,60}?)(?=\s+(?:n[oa]s? |em |com |embaixo|on |in )|[,.;!]|$)");
        o.extend(said.caps(what).map(|m| group(&m, 1).trim().to_owned()));
    }
    o.retain(|s| !s.is_empty());
    o
}

/// Letters too small for the thick brush: the drawing is planned with more dots.
pub fn side(l: &[Shape], sheet: Point) -> usize {
    let small = |s: &Shape| s.text.as_ref().is_some_and(|t| s.frame().h / (t.split('\n').count() as f32) < sheet.0 * 0.075);
    if l.iter().any(small) { SHARP } else { SIDE }
}

/// An AI changes a letter without noticing: what was asked for is written the way it was asked for, and what it forgot is put at the foot
/// of the drawing.
pub fn exact(svg: &str, what: &str) -> String {
    let mut svg = svg.to_owned();
    let bare = |s: &str| plain(s).replace(' ', "");
    for w in wanted(what) {
        if svg.is_empty() {
            break;
        }
        let near = |now: &str| crate::talk::distance(&bare(now), &bare(&w)) <= (w.chars().count() / 4).max(1);
        let said = rx!(r#"(?i)(<texto\b[^>]*?\sdiz=")([^"]*)(")"#).all(&svg).into_iter().filter_map(|m| m.get(2)).find(|m| near(m.as_str())).map(|m| (m.start()..m.end(), m.as_str().to_owned()));
        if let Some((at, now)) = said {
            let loud = now == now.to_uppercase() && now.contains(|c: char| c.is_ascii_uppercase());
            svg.replace_range(at, &safe(&if loud { w.to_uppercase() } else { w }));
            continue;
        }
        let Some(end) = svg.to_ascii_lowercase().rfind("</svg>") else { continue };
        let sign = rx!(r#"(?i)\sid="([^"]*\b(?:placa|cartaz|faixa|letreiro|quadro|painel|balao de fala|bandeira|sign|banner)\b[^"]*)""#).caps(&svg).map(|m| format!(" em=\"{}\"", group(&m, 1)));
        let new = format!("<texto id=\"texto\" diz=\"{}\" x=\"500\" y=\"770\" font-size=\"72\" text-anchor=\"middle\" fill=\"#1F2433\"{}/>", safe(&w), sign.unwrap_or_default());
        svg.insert_str(end, &new);
    }
    svg
}

pub(crate) fn safe(s: &str) -> String {
    s.replace('&', "&amp;").replace('"', "&quot;").replace('<', "&lt;").replace('>', "&gt;").replace('\n', "|")
}

pub(crate) fn bare_text(s: &str) -> String {
    s.replace("&lt;", "<").replace("&gt;", ">").replace("&quot;", "\"").replace("&#39;", "'").replace("&apos;", "'").replace("&amp;", "&")
}

/// The letters of the web, `<text>like this</text>`, become a piece of one tag, that can be numbered and changed like the others.
pub(crate) fn one_tag(said: &str) -> String {
    let (mut out, mut at) = (String::with_capacity(said.len()), 0);
    for m in rx!(r"(?i)<text\b([^<>]*)>((?:[^<]|<(?!/text>))*)</text>").all(said) {
        let Some(all) = m.get(0) else { continue };
        out.push_str(&said[at..all.start()]);
        let words = rx!("<[^>]*>").swap(group(&m, 2), " ");
        out.push_str(&format!("<texto{} diz=\"{}\"/>", group(&m, 1).trim_end_matches('/'), safe(&bare_text(words.trim()))));
        at = all.end();
    }
    out + &said[at..]
}
