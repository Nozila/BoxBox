//! The outlines of the letters of a font of the system, from its file: only what a drawing needs of the TrueType format, written from
//! its public description. A font that is broken gives no letters, and never stops the program.
use crate::shapes::Point;

/// Who brings the file of a font: "grossa", "redonda", "serifa", "mao", "normal", or "" for the usual one. Outside of here, because this
/// crate opens no file.
pub type Faces<'a> = &'a dyn Fn(&str) -> Option<Vec<u8>>;

/// Without letters.
pub fn no_faces(_: &str) -> Option<Vec<u8>> {
    None
}

struct Font<'a> {
    file: &'a [u8],
    glyf: usize,
    loca: usize,
    hmtx: usize,
    cmap: usize,
    wide: bool,
    each: f32,
    metrics: usize,
    line: f32,
}

fn u16_at(f: &[u8], at: usize) -> Option<usize> {
    Some(usize::from(u16::from_be_bytes(f.get(at..at + 2)?.try_into().ok()?)))
}

fn i16_at(f: &[u8], at: usize) -> Option<i32> {
    Some(i32::from(i16::from_be_bytes(f.get(at..at + 2)?.try_into().ok()?)))
}

fn u32_at(f: &[u8], at: usize) -> Option<usize> {
    usize::try_from(u32::from_be_bytes(f.get(at..at + 4)?.try_into().ok()?)).ok()
}

impl<'a> Font<'a> {
    fn read(file: &'a [u8]) -> Option<Font<'a>> {
        // A file with many fonts begins by saying where each one is.
        let zero = if file.starts_with(b"ttcf") { u32_at(file, 12)? } else { 0 };
        let many = u16_at(file, zero + 4)?;
        let table = |name: &[u8]| (0..many).map(|i| zero + 12 + 16 * i).find(|at| file.get(*at..at + 4) == Some(name)).and_then(|at| u32_at(file, at + 8));
        let (head, hhea) = (table(b"head")?, table(b"hhea")?);
        let each = u16_at(file, head + 18)?.max(16) as f32;
        let line = (i16_at(file, hhea + 4)? - i16_at(file, hhea + 6)? + i16_at(file, hhea + 8)?) as f32 / each;
        let tables = table(b"cmap")?;
        let cmap = (0..u16_at(file, tables + 2)?).filter_map(|i| u32_at(file, tables + 8 + 8 * i)).map(|at| tables + at).find(|at| u16_at(file, *at) == Some(4))?;
        Some(Font { file, glyf: table(b"glyf")?, loca: table(b"loca")?, hmtx: table(b"hmtx")?, cmap, wide: i16_at(file, head + 50)? != 0, each, metrics: u16_at(file, hhea + 34)?.max(1), line })
    }

    fn glyph(&self, c: char) -> Option<usize> {
        let (f, at, c) = (self.file, self.cmap, u32::from(c) as usize);
        let double = u16_at(f, at + 6)?;
        let (end, start, delta, offset) = (at + 14, at + 16 + double, at + 16 + 2 * double, at + 16 + 3 * double);
        let i = (0..double / 2).find(|i| u16_at(f, end + 2 * i).is_some_and(|e| e >= c))?;
        let from = u16_at(f, start + 2 * i)?;
        if from > c {
            return Some(0);
        }
        let (more, by) = (u16_at(f, offset + 2 * i)?, u16_at(f, delta + 2 * i)?);
        let g = if more == 0 { c } else { u16_at(f, offset + 2 * i + more + 2 * (c - from))? };
        Some(if more != 0 && g == 0 { 0 } else { (g + by) % 65_536 })
    }

    fn advance(&self, g: usize) -> f32 {
        u16_at(self.file, self.hmtx + 4 * g.min(self.metrics - 1)).unwrap_or(0) as f32
    }

    /// The closed lines of one letter, in the measures of the font, with y going up. An accent is another letter put over this one.
    fn outline(&self, g: usize, deep: u32) -> Option<Vec<Vec<Point>>> {
        let f = self.file;
        let place = |g: usize| if self.wide { u32_at(f, self.loca + 4 * g) } else { u16_at(f, self.loca + 2 * g).map(|v| 2 * v) };
        let (from, to) = (place(g)?, place(g + 1)?);
        if to <= from || deep > 4 {
            return Some(Vec::new());
        }
        let at = self.glyf + from;
        let many = i16_at(f, at)?;
        if many < 0 {
            return self.built(at + 10, deep);
        }
        let many = many as usize;
        let ends: Vec<usize> = (0..many).map(|i| u16_at(f, at + 10 + 2 * i)).collect::<Option<_>>()?;
        let count = ends.last().map_or(0, |e| e + 1);
        let mut now = at + 12 + 2 * many + u16_at(f, at + 10 + 2 * many)?;
        let mut flags = Vec::with_capacity(count);
        while flags.len() < count {
            let flag = *f.get(now)?;
            now += 1;
            let mut times = 1;
            if flag & 8 != 0 {
                times += usize::from(*f.get(now)?);
                now += 1;
            }
            flags.extend(std::iter::repeat_n(flag, times));
        }
        flags.truncate(count);
        let mut axis = |short: u8, same: u8| -> Option<Vec<f32>> {
            let mut v = 0;
            flags
                .iter()
                .map(|flag| {
                    if flag & short != 0 {
                        let by = i32::from(*f.get(now)?);
                        now += 1;
                        v += if flag & same != 0 { by } else { -by };
                    } else if flag & same == 0 {
                        v += i16_at(f, now)?;
                        now += 2;
                    }
                    Some(v as f32)
                })
                .collect()
        };
        let (x, y) = (axis(2, 16)?, axis(4, 32)?);
        let mut o = Vec::new();
        let mut from = 0;
        for end in ends {
            let points: Vec<(Point, bool)> = (from..=end).filter(|i| *i < count).map(|i| ((x[i], y[i]), flags[i] & 1 != 0)).collect();
            from = end + 1;
            if points.len() > 2 {
                o.push(around(&points));
            }
        }
        Some(o)
    }

    fn built(&self, mut at: usize, deep: u32) -> Option<Vec<Vec<Point>>> {
        let (f, mut o) = (self.file, Vec::new());
        loop {
            let (flags, g) = (u16_at(f, at)?, u16_at(f, at + 2)?);
            at += 4;
            let small = |at: usize| f.get(at).map(|b| i32::from(*b as i8));
            let (x, y) = if flags & 1 != 0 { (i16_at(f, at)?, i16_at(f, at + 2)?) } else { (small(at)?, small(at + 1)?) };
            at += if flags & 1 != 0 { 4 } else { 2 };
            let part = |at: usize| i16_at(f, at).map(|v| v as f32 / 16_384.0);
            let m = if flags & 8 != 0 {
                at += 2;
                let k = part(at - 2)?;
                [k, 0.0, 0.0, k]
            } else if flags & 0x40 != 0 {
                at += 4;
                [part(at - 4)?, 0.0, 0.0, part(at - 2)?]
            } else if flags & 0x80 != 0 {
                at += 8;
                [part(at - 8)?, part(at - 6)?, part(at - 4)?, part(at - 2)?]
            } else {
                [1.0, 0.0, 0.0, 1.0]
            };
            let (x, y) = if flags & 2 != 0 { (x as f32, y as f32) } else { (0.0, 0.0) };
            let piece = self.outline(g, deep + 1)?;
            o.extend(piece.into_iter().map(|w| w.into_iter().map(|p| (m[0] * p.0 + m[2] * p.1 + x, m[1] * p.0 + m[3] * p.1 + y)).collect()));
            if flags & 0x20 == 0 || o.len() > 200 {
                return Some(o);
            }
        }
    }
}

/// The curves as short straight lines. Between two places that are off the line there is one that is on it, in the middle.
fn around(p: &[(Point, bool)]) -> Vec<Point> {
    let half = |a: Point, b: Point| ((a.0 + b.0) / 2.0, (a.1 + b.1) / 2.0);
    let n = p.len();
    let first = p.iter().position(|q| q.1);
    let (start, zero) = first.map_or_else(|| (half(p[n - 1].0, p[0].0), 0), |i| (p[i].0, i + 1));
    let (mut o, mut at, mut bend) = (vec![start], start, None::<Point>);
    let mut curve = |at: &mut Point, by: Option<Point>, to: Point| {
        match by {
            None => o.push(to),
            Some(b) => o.extend((1..=6).map(|j| {
                let t = j as f32 / 6.0;
                let u = 1.0 - t;
                (u * u * at.0 + 2.0 * u * t * b.0 + t * t * to.0, u * u * at.1 + 2.0 * u * t * b.1 + t * t * to.1)
            })),
        }
        *at = to;
    };
    for i in 0..n - usize::from(first.is_some()) {
        let (q, on) = p[(zero + i) % n];
        if on {
            curve(&mut at, bend.take(), q);
        } else {
            if let Some(b) = bend {
                curve(&mut at, bend, half(b, q));
            }
            bend = Some(q);
        }
    }
    curve(&mut at, bend, start);
    o.pop();
    o
}

/// The words as closed lines, with letters of this size, each line of text in the middle of the others. Empty when the font cannot say.
pub fn outlines(font: &[u8], text: &str, size: f32) -> Vec<Vec<Point>> {
    let Some(f) = Font::read(font) else { return Vec::new() };
    let k = size / f.each;
    let mut o = Vec::new();
    for (row, line) in text.split('\n').enumerate() {
        let glyphs: Vec<usize> = line.chars().filter_map(|c| f.glyph(c)).collect();
        let wide: f32 = glyphs.iter().map(|g| f.advance(*g)).sum();
        let (mut x, y) = (-wide / 2.0, row as f32 * f.line * size);
        for g in glyphs {
            for w in f.outline(g, 0).unwrap_or_default() {
                o.push(w.into_iter().map(|p| ((x + p.0) * k, y - p.1 * k)).collect());
            }
            x += f.advance(g);
        }
    }
    o
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_broken_font_gives_no_letters() {
        for bad in [&b""[..], b"ttcf", b"\0\x01\0\0\0\x09\0\0\0\0\0\0head", &[0xFF; 300]] {
            assert!(outlines(bad, "Lua", 50.0).is_empty());
        }
    }

    #[test]
    fn a_curve_passes_between_two_places_off_the_line() {
        let w = around(&[((0.0, 0.0), true), ((10.0, 0.0), false), ((10.0, 10.0), false), ((0.0, 10.0), true)]);
        assert!(w.contains(&(10.0, 5.0)) && w.contains(&(0.0, 10.0)) && w.len() == 13, "{w:?}");
        assert!(around(&[((0.0, 0.0), false), ((10.0, 0.0), false), ((5.0, 10.0), false)]).len() > 12);
    }
}
