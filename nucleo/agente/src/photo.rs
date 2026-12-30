//! Reading a JPEG, the way every camera and phone writes a photo: the lines in order (baseline) or the whole picture getting sharper
//! (progressive), in gray, in color or in the inks of a printer, and turned the way it was held (EXIF). Written from the public
//! descriptions (ITU T.81, T.871 and EXIF 2.3), with the sums of the usual decoder so that the colors are the same. The file comes from
//! outside, so nothing in it is believed: no size, place or name is used before it was measured, and one that ends in the middle is not a
//! photo.
use crate::easel::Dots;

/// The longest side and the most dots of one that is opened, the same as of the other pictures.
const LONGEST: usize = 16_384;
const MOST: usize = 1 << 26;
/// A progressive one has about ten. Each goes through the whole picture again, so a file made of thousands is not a photo.
const SCANS: usize = 120;

/// The order the numbers of a block are written in: the soft ones first.
const ZIG: [u8; 64] = [
    0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28, 35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31,
    39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
];

fn two(b: &[u8], at: usize) -> Option<usize> {
    Some(usize::from(u16::from_be_bytes(b.get(at..at + 2)?.try_into().ok()?)))
}

/// The names of the numbers, the shortest first.
#[derive(Clone)]
struct Names {
    /// For each length: the first code, where its symbols begin, and how many there are.
    from: [(u32, usize, u32); 17],
    symbols: Vec<u8>,
    /// What the next eight bits already tell: the symbol and its length. 0 when it is longer.
    quick: Box<[(u8, u8); 256]>,
}

impl Names {
    fn new(many: &[u8], symbols: &[u8]) -> Option<Names> {
        let mut n = Names { from: [(0, 0, 0); 17], symbols: symbols.to_vec(), quick: Box::new([(0, 0); 256]) };
        let (mut code, mut at) = (0u32, 0);
        for (i, m) in many.iter().enumerate() {
            let (long, m) = (i + 1, u32::from(*m));
            // More names than there is room for: the same bits would be two things.
            if code + m > 1 << long {
                return None;
            }
            n.from[long] = (code, at, m);
            if long <= 8 {
                for j in 0..m {
                    let first = ((code + j) << (8 - long)) as usize;
                    n.quick[first..first + (1 << (8 - long))].fill((symbols[at + j as usize], long as u8));
                }
            }
            (code, at) = ((code + m) << 1, at + m as usize);
        }
        Some(n)
    }
}

/// The bits of one scan, the highest of each byte first. They end at the next mark; from there on there are only zeros, and they are
/// counted.
struct Bits<'a> {
    b: &'a [u8],
    at: usize,
    had: u64,
    many: u32,
    dry: u32,
}

impl Bits<'_> {
    fn fill(&mut self) {
        while self.many <= 48 {
            let v = match (self.b.get(self.at), self.b.get(self.at + 1)) {
                (Some(0xFF), Some(0)) => {
                    self.at += 2;
                    0xFF
                }
                (Some(0xFF), Some(0xFF)) => {
                    self.at += 1;
                    continue;
                }
                (Some(0xFF), _) | (None, _) => {
                    self.dry += 8;
                    0
                }
                (Some(v), _) => {
                    self.at += 1;
                    *v
                }
            };
            (self.had, self.many) = (self.had << 8 | u64::from(v), self.many + 8);
        }
    }

    fn see(&mut self, many: u32) -> u32 {
        if self.many < many {
            self.fill();
        }
        (self.had >> (self.many - many)) as u32 & ((1 << many) - 1)
    }

    /// At most 16 at once.
    fn take(&mut self, many: u32) -> i32 {
        let v = self.see(many);
        self.many -= many;
        v as i32
    }

    fn name(&mut self, n: &Names) -> Option<u8> {
        let (symbol, long) = n.quick[self.see(8) as usize];
        if long > 0 {
            self.many -= u32::from(long);
            return Some(symbol);
        }
        let all = self.see(16);
        for long in 9..17 {
            let (code, at, many) = n.from[long as usize];
            let own = (all >> (16 - long)).wrapping_sub(code);
            if own < many {
                self.many -= long;
                return n.symbols.get(at + own as usize).copied();
            }
        }
        None
    }

    /// A number of so many bits: the lower half of them are the negative ones.
    fn number(&mut self, many: u8) -> i32 {
        if many == 0 {
            return 0;
        }
        let v = self.take(u32::from(many));
        if v < 1 << (many - 1) { v - (1 << many) + 1 } else { v }
    }

    /// Were more bits used than there are?
    fn over(&self) -> bool {
        self.dry > self.many
    }

    /// Goes past the mark that is at each stretch of blocks, for what comes after it not to depend on what was before.
    fn mark(&mut self) -> Option<()> {
        if self.over() {
            return None;
        }
        (self.had, self.many, self.dry) = (0, 0, 0);
        while self.b.get(self.at..self.at + 2)? == [0xFF, 0xFF] {
            self.at += 1;
        }
        let known = self.b[self.at] == 0xFF && (0xD0..=0xD7).contains(&self.b[self.at + 1]);
        self.at += 2;
        known.then_some(())
    }
}

/// One of the colors, with its own size.
struct Part {
    id: u8,
    /// How many blocks of it are in one step, across and down.
    h: usize,
    v: usize,
    /// Which table says how rough it is, and that table from when it was first used.
    rough: usize,
    table: Option<[u16; 64]>,
    /// The size in dots, and how many blocks a line of them has, with the ones that are only there to fill the last step.
    wide: usize,
    high: usize,
    across: usize,
    dots: Vec<u8>,
    /// The numbers of each block, while the picture gets sharper.
    all: Vec<i16>,
    before: i32,
}

struct Frame {
    wide: usize,
    high: usize,
    sharper: bool,
    parts: Vec<Part>,
    /// How many steps there are.
    across: usize,
    down: usize,
}

fn frame(b: &[u8], sharper: bool) -> Option<Frame> {
    let (high, wide, many) = (two(b, 1)?, two(b, 3)?, usize::from(*b.get(5)?));
    if b[0] != 8 || wide == 0 || high == 0 || wide > LONGEST || high > LONGEST || wide * high > MOST || !matches!(many, 1 | 3 | 4) || b.len() < 6 + 3 * many {
        return None;
    }
    let mut l: Vec<(u8, usize, usize, usize)> = b[6..6 + 3 * many].as_chunks::<3>().0.iter().map(|p| (p[0], usize::from(p[1] >> 4), usize::from(p[1] & 15), usize::from(p[2]))).collect();
    if l.iter().any(|(_, h, v, q)| !(1..=4).contains(h) || !(1..=4).contains(v) || *q > 3) || (1..many).any(|i| l[..i].iter().any(|p| p.0 == l[i].0)) {
        return None;
    }
    if many == 1 {
        (l[0].1, l[0].2) = (1, 1);
    }
    let (mh, mv) = (l.iter().map(|p| p.1).max()?, l.iter().map(|p| p.2).max()?);
    let (across, down) = (wide.div_ceil(8 * mh), high.div_ceil(8 * mv));
    let part = |(id, h, v, rough): (u8, usize, usize, usize)| {
        let blocks = across * h * down * v * 64;
        let (dots, all) = (vec![0; blocks], vec![0; if sharper { blocks } else { 0 }]);
        Part { id, h, v, rough, table: None, wide: (wide * h).div_ceil(mh), high: (high * v).div_ceil(mv), across: across * h, dots, all, before: 0 }
    };
    Some(Frame { wide, high, sharper, parts: l.into_iter().map(part).collect(), across, down })
}

/// The tables that were told so far.
#[derive(Default)]
struct Told {
    rough: [Option<[u16; 64]>; 4],
    first: [Option<Names>; 4],
    rest: [Option<Names>; 4],
    /// After how many steps there is a mark. 0: none.
    stretch: usize,
}

impl Told {
    fn roughness(&mut self, mut b: &[u8]) -> Option<()> {
        while let Some((what, rest)) = b.split_first() {
            let (deep, id) = (usize::from(what >> 4), usize::from(what & 15));
            if deep > 1 || id > 3 || rest.len() < 64 * (deep + 1) {
                return None;
            }
            let mut t = [0; 64];
            for (i, z) in ZIG.iter().enumerate() {
                t[usize::from(*z)] = if deep == 0 { u16::from(rest[i]) } else { two(rest, 2 * i)? as u16 };
            }
            self.rough[id] = Some(t);
            b = &rest[64 * (deep + 1)..];
        }
        Some(())
    }

    fn names(&mut self, mut b: &[u8]) -> Option<()> {
        while !b.is_empty() {
            let (what, many) = (b[0], b.get(1..17)?);
            let all: usize = many.iter().map(|m| usize::from(*m)).sum();
            let (kind, id) = (what >> 4, usize::from(what & 15));
            if kind > 1 || id > 3 || all > 256 {
                return None;
            }
            let n = Names::new(many, b.get(17..17 + all)?)?;
            if kind == 0 { self.first[id] = Some(n) } else { self.rest[id] = Some(n) }
            b = &b[17 + all..];
        }
        Some(())
    }
}

/// What a scan brings: which numbers of each block, and which bit of them.
#[derive(Clone, Copy)]
struct Band {
    from: usize,
    to: usize,
    /// 0 when it is the first time.
    had: u32,
    low: u32,
}

/// One block of a picture whose blocks are written whole. How many of the numbers there are, for the flat ones to be quick.
fn whole(bits: &mut Bits, first: &Names, rest: &Names, before: &mut i32, o: &mut [i16; 64]) -> Option<bool> {
    let many = bits.name(first)?;
    if many > 15 {
        return None;
    }
    *before = before.wrapping_add(bits.number(many));
    o[0] = *before as i16;
    let (mut k, mut flat) = (1, true);
    while k < 64 {
        let n = bits.name(rest)?;
        let (skip, many) = (usize::from(n >> 4), n & 15);
        if many == 0 {
            if skip < 15 {
                break;
            }
            k += 16;
            continue;
        }
        k += skip;
        *o.get_mut(usize::from(*ZIG.get(k)?))? = bits.number(many) as i16;
        flat = false;
        k += 1;
    }
    Some(flat)
}

fn more(bits: &mut Bits, c: &mut i16, bit: i16) {
    if bits.take(1) == 1 && *c & bit == 0 {
        *c = if *c >= 0 { c.saturating_add(bit) } else { c.saturating_sub(bit) };
    }
}

/// One more pass over the numbers of a block that gets sharper. `none`: how many blocks from here on have nothing new.
fn pass(bits: &mut Bits, n: &Names, band: Band, none: &mut u32, o: &mut [i16]) -> Option<()> {
    let (mut k, bit) = (band.from, 1i16 << band.low);
    if band.had == 0 {
        if *none > 0 {
            *none -= 1;
            return Some(());
        }
        while k <= band.to {
            let v = bits.name(n)?;
            let (skip, many) = (u32::from(v >> 4), v & 15);
            if many > 0 {
                k += skip as usize;
                *o.get_mut(usize::from(*ZIG.get(k)?))? = (bits.number(many) << band.low) as i16;
                k += 1;
            } else if skip == 15 {
                k += 16;
            } else {
                *none = (1 << skip) - 1 + if skip > 0 { bits.take(skip) as u32 } else { 0 };
                break;
            }
        }
        return Some(());
    }
    // The ones that are there get one more bit, and between them new ones begin.
    if *none == 0 {
        while k <= band.to {
            let v = bits.name(n)?;
            let (mut skip, many) = (u32::from(v >> 4), v & 15);
            let new = match many {
                0 if skip < 15 => {
                    *none = (1 << skip) + if skip > 0 { bits.take(skip) as u32 } else { 0 };
                    break;
                }
                0 => 0,
                1 => if bits.take(1) == 1 { bit } else { -bit },
                _ => return None,
            };
            while k <= band.to {
                let c = &mut o[usize::from(ZIG[k])];
                if *c != 0 {
                    more(bits, c, bit);
                } else if skip == 0 {
                    *c = new;
                    k += 1;
                    break;
                } else {
                    skip -= 1;
                }
                k += 1;
            }
        }
    }
    if *none > 0 {
        for z in &ZIG[k.min(band.to + 1)..=band.to] {
            let c = &mut o[usize::from(*z)];
            if *c != 0 {
                more(bits, c, bit);
            }
        }
        *none -= 1;
    }
    Some(())
}

/// One line of eight, from how much of each wave there is to how light each dot is.
fn waves(v: [i64; 8]) -> [i64; 8] {
    let z = (v[2] + v[6]) * 4433;
    let (low, high) = (z - v[6] * 15_137, z + v[2] * 6270);
    let (a, b) = ((v[0] + v[4]) << 13, (v[0] - v[4]) << 13);
    let even = [a + high, b + low, b - low, a - high];
    let z = [v[7] + v[1], v[5] + v[3], v[7] + v[3], v[5] + v[1]];
    let all = (z[2] + z[3]) * 9633;
    let (p, q, r, s) = (z[0] * -7373, z[1] * -20_995, z[2] * -16_069 + all, z[3] * -3196 + all);
    let odd = [v[1] * 12_299 + p + s, v[3] * 25_172 + q + r, v[5] * 16_819 + q + s, v[7] * 2446 + p + r];
    std::array::from_fn(|i| if i < 4 { even[i] + odd[i] } else { even[7 - i] - odd[7 - i] })
}

/// Puts a block in its place. `flat`: it is all of one tone.
fn lit(numbers: &[i16; 64], table: &[u16; 64], flat: bool, to: &mut [u8], line: usize) {
    let shade = |v: i64| (v + 128).clamp(0, 255) as u8;
    if flat {
        let v = shade((i64::from(numbers[0]) * i64::from(table[0]) + 4) >> 3);
        to.chunks_mut(line).take(8).for_each(|r| r[..8].fill(v));
        return;
    }
    let mut mid = [[0; 8]; 8];
    for x in 0..8 {
        let v = waves(std::array::from_fn(|y| i64::from(numbers[y * 8 + x]) * i64::from(table[y * 8 + x])));
        for (row, v) in mid.iter_mut().zip(v) {
            row[x] = (v + (1 << 10)) >> 11;
        }
    }
    for (row, to) in mid.into_iter().zip(to.chunks_mut(line)) {
        for (o, v) in to.iter_mut().zip(waves(row)) {
            *o = shade((v + (1 << 17)) >> 18);
        }
    }
}

impl Frame {
    /// Reads one scan, and says where it ended.
    fn scan(&mut self, head: &[u8], b: &[u8], at: usize, told: &Told) -> Option<usize> {
        let many = usize::from(*head.first()?);
        if !(1..=4).contains(&many) || head.len() < 4 + 2 * many {
            return None;
        }
        let mut l: Vec<(usize, usize, usize)> = Vec::new();
        for p in head[1..=2 * many].as_chunks::<2>().0 {
            let i = self.parts.iter().position(|x| x.id == p[0]).filter(|i| !l.iter().any(|(j, ..)| j == i))?;
            l.push((i, usize::from(p[1] >> 4), usize::from(p[1] & 15)));
        }
        let tail = &head[1 + 2 * many..];
        let band = Band { from: usize::from(tail[0]), to: usize::from(tail[1]), had: u32::from(tail[2] >> 4), low: u32::from(tail[2] & 15) };
        let good = if self.sharper {
            let first = band.from == 0 && band.to == 0;
            (first || band.from > 0 && band.from <= band.to && band.to < 64 && many == 1) && band.low < 14 && (band.had == 0 || band.had == band.low + 1)
        } else {
            many == 1 || l.iter().map(|(i, ..)| self.parts[*i].h * self.parts[*i].v).sum::<usize>() <= 10
        };
        if !good {
            return None;
        }
        for (i, ..) in &l {
            let p = &mut self.parts[*i];
            if p.table.is_none() {
                p.table = Some(told.rough[p.rough]?);
            }
            p.before = 0;
        }
        let mut bits = Bits { b, at, had: 0, many: 0, dry: 0 };
        // Alone, a color has only its own blocks; together, each step has some of each.
        let (across, down) = if many == 1 { (self.parts[l[0].0].wide.div_ceil(8), self.parts[l[0].0].high.div_ceil(8)) } else { (self.across, self.down) };
        let mut none = 0;
        for step in 0..across * down {
            if told.stretch > 0 && step > 0 && step % told.stretch == 0 {
                bits.mark()?;
                none = 0;
                l.iter().for_each(|(i, ..)| self.parts[*i].before = 0);
            }
            let (x, y) = (step % across, step / across);
            for (i, first, rest) in &l {
                let p = &mut self.parts[*i];
                let (h, v) = if many == 1 { (1, 1) } else { (p.h, p.v) };
                for (dx, dy) in (0..v).flat_map(|dy| (0..h).map(move |dx| (dx, dy))) {
                    let (bx, by) = (x * h + dx, y * v + dy);
                    if !self.sharper {
                        let mut o = [0; 64];
                        let flat = whole(&mut bits, told.first.get(*first)?.as_ref()?, told.rest.get(*rest)?.as_ref()?, &mut p.before, &mut o)?;
                        let line = p.across * 8;
                        lit(&o, p.table.as_ref()?, flat, &mut p.dots[by * 8 * line + bx * 8..], line);
                        continue;
                    }
                    let from = (by * p.across + bx) * 64;
                    let o = &mut p.all[from..from + 64];
                    if band.from > 0 {
                        pass(&mut bits, told.rest.get(*rest)?.as_ref()?, band, &mut none, o)?;
                    } else if band.had > 0 {
                        o[0] |= (bits.take(1) << band.low) as i16;
                    } else {
                        let many = bits.name(told.first.get(*first)?.as_ref()?)?;
                        if many > 15 {
                            return None;
                        }
                        p.before = p.before.wrapping_add(bits.number(many));
                        o[0] = (p.before << band.low) as i16;
                    }
                }
            }
            if bits.over() {
                return None;
            }
        }
        Some(bits.at)
    }

    /// The dots of each color, when all the passes were read.
    fn light(&mut self) -> Option<()> {
        for p in &mut self.parts {
            // A color that no scan brought.
            let table = p.table?;
            let line = p.across * 8;
            for (i, o) in p.all.as_chunks::<64>().0.iter().enumerate() {
                let (x, y) = (i % p.across, i / p.across);
                lit(o, &table, o[1..].iter().all(|v| *v == 0), &mut p.dots[y * 8 * line + x * 8..], line);
            }
        }
        Some(())
    }

    /// All the colors as one picture.
    fn dots(&self, inks: Option<u8>, plain: bool) -> Dots {
        let (mh, mv) = self.parts.iter().fold((1, 1), |m, p| (m.0.max(p.h), m.1.max(p.v)));
        let mut rows = vec![vec![0u8; self.wide + 8]; self.parts.len()];
        let mut rgb = Vec::with_capacity(self.wide * self.high);
        let red_green_blue = inks == Some(0) || inks.is_none() && !plain && self.parts.iter().map(|p| p.id).eq(*b"RGB");
        for y in 0..self.high {
            for (p, row) in self.parts.iter().zip(&mut rows) {
                p.row(y, mh / p.h * usize::from(mh % p.h == 0), mv / p.v * usize::from(mv % p.v == 0), (mh, mv), row);
            }
            let dot = |x: usize| {
                let v = |i: usize| i32::from(rows[i][x]);
                let join = |c: [i32; 3]| c.iter().fold(0, |o, v| o << 8 | (*v).clamp(0, 255) as u32);
                let color = || {
                    let (l, b, r) = (v(0), v(1) - 128, v(2) - 128);
                    [l + ((91_881 * r + 32_768) >> 16), l + ((-22_554 * b - 46_802 * r + 32_768) >> 16), l + ((116_130 * b + 32_768) >> 16)]
                };
                match rows.len() {
                    1 => join([v(0); 3]),
                    3 => join(if red_green_blue { [v(0), v(1), v(2)] } else { color() }),
                    // The inks of a printer, that everybody writes inside out: here Windows has the exact ones, from a table of its own.
                    _ => {
                        let c = if inks == Some(2) { color().map(|v| 255 - v.clamp(0, 255)) } else { [v(0), v(1), v(2)] };
                        join(c.map(|c| (c * v(3) + 127) / 255))
                    }
                }
            };
            rgb.extend((0..self.wide).map(dot));
        }
        Dots { wide: self.wide, high: self.high, rgb }
    }
}

impl Part {
    fn line(&self, y: usize) -> &[u8] {
        let from = y.min(self.high - 1) * self.across * 8;
        &self.dots[from..from + self.wide]
    }

    /// Of the ones with half of the lines, the nearest one and the next.
    fn two(&self, y: usize) -> (&[u8], &[u8]) {
        (self.line(y / 2), self.line(if y.is_multiple_of(2) { (y / 2).saturating_sub(1) } else { y / 2 + 1 }))
    }

    /// One line of the picture from a color that may have fewer dots than it: `k` and `m`, how many times fewer, across and down. Between
    /// two of them the color changes slowly.
    fn row(&self, y: usize, k: usize, m: usize, most: (usize, usize), o: &mut [u8]) {
        let soft = self.wide > 2;
        match (k, m) {
            (1, 1) => o[..self.wide].copy_from_slice(self.line(y)),
            (2, 1) if soft => {
                let l = self.line(y);
                let v = |i: usize| u32::from(l[i]);
                for i in 0..self.wide {
                    o[2 * i] = if i == 0 { l[0] } else { ((3 * v(i) + v(i - 1) + 1) >> 2) as u8 };
                    o[2 * i + 1] = if i + 1 == self.wide { l[i] } else { ((3 * v(i) + v(i + 1) + 2) >> 2) as u8 };
                }
            }
            (1, 2) => {
                let (near, far) = self.two(y);
                let half = if y.is_multiple_of(2) { 1 } else { 2 };
                for ((o, a), b) in o.iter_mut().zip(near).zip(far) {
                    *o = ((3 * u32::from(*a) + u32::from(*b) + half) >> 2) as u8;
                }
            }
            (2, 2) if soft => {
                let (near, far) = self.two(y);
                let v = |i: usize| 3 * u32::from(near[i]) + u32::from(far[i]);
                for i in 0..self.wide {
                    o[2 * i] = ((3 * v(i) + v(i.saturating_sub(1)) + 8) >> 4) as u8;
                    o[2 * i + 1] = ((3 * v(i) + v((i + 1).min(self.wide - 1)) + 7) >> 4) as u8;
                }
            }
            _ => {
                let l = self.line(y * self.v / most.1);
                let wide = o.len() - 8;
                for (x, o) in o[..wide].iter_mut().enumerate() {
                    *o = l[(x * self.h / most.0).min(self.wide - 1)];
                }
            }
        }
    }
}

/// How the camera was held, from 1 to 8. Only a number between them is one.
fn held(b: &[u8]) -> Option<u8> {
    let t = b.strip_prefix(b"Exif\0\0")?;
    let small = match t.get(..4)? {
        [b'I', b'I', 42, 0] => true,
        [b'M', b'M', 0, 42] => false,
        _ => return None,
    };
    let short = |at: usize| two(t, at).map(|v| if small { (v & 255) << 8 | v >> 8 } else { v });
    let long = |at: usize| Some(if small { short(at)? | short(at + 2)? << 16 } else { short(at)? << 16 | short(at + 2)? });
    let from = long(4)?;
    let one = (0..short(from)?).map(|i| from + 2 + 12 * i).find(|at| short(*at) == Some(0x112))?;
    (short(one + 2)? == 3).then(|| short(one + 8)).flatten().filter(|v| (1..=8).contains(v)).map(|v| v as u8)
}

/// The picture as it was seen.
fn upright(d: Dots, held: u8) -> Dots {
    let (w, h) = (d.wide, d.high);
    if held < 2 {
        return d;
    }
    let (wide, high) = if held > 4 { (h, w) } else { (w, h) };
    let from = |i: usize| {
        let (x, y) = (i % wide, i / wide);
        let (x, y) = match held {
            2 => (w - 1 - x, y),
            3 => (w - 1 - x, h - 1 - y),
            4 => (x, h - 1 - y),
            5 => (y, x),
            6 => (y, h - 1 - x),
            7 => (w - 1 - y, h - 1 - x),
            _ => (w - 1 - y, x),
        };
        d.rgb[y * w + x]
    };
    Dots { wide, high, rgb: (0..w * h).map(from).collect() }
}

/// Does it begin as one?
pub fn is(b: &[u8]) -> bool {
    b.starts_with(&[0xFF, 0xD8, 0xFF])
}

/// None when it is not a JPEG, is broken or cut, or is of a kind that no camera writes.
pub fn read(b: &[u8]) -> Option<Dots> {
    let (mut at, mut told, mut frame_, mut way, mut inks, mut plain, mut scans) = (is(b).then_some(2)?, Told::default(), None::<Frame>, None, None, false, 0);
    loop {
        // What is between the parts is not of any of them.
        while *b.get(at)? != 0xFF {
            at += 1;
        }
        while *b.get(at)? == 0xFF {
            at += 1;
        }
        let mark = b[at];
        at += 1;
        if matches!(mark, 0 | 1 | 0xD0..=0xD8) {
            continue;
        }
        if mark == 0xD9 {
            break;
        }
        let size = two(b, at)?;
        let part = b.get(at + 2..at + size.max(2))?;
        at += size.max(2);
        match mark {
            0xC0..=0xC2 if frame_.is_none() => frame_ = Some(frame(part, mark == 0xC2)?),
            0xC4 => told.names(part)?,
            // The other ways of writing one: without loss, in layers, or with sums that nobody uses. And how high it is, told at the end.
            0xC0..=0xCF | 0xDC => return None,
            0xDB => told.roughness(part)?,
            0xDD => told.stretch = two(part, 0)?,
            0xE0 if part.starts_with(b"JFIF\0") => plain = true,
            0xE1 if way.is_none() => way = held(part),
            0xEE if part.starts_with(b"Adobe") => inks = part.get(11).copied(),
            0xDA => {
                scans += 1;
                let f = frame_.as_mut().filter(|_| scans <= SCANS)?;
                at = f.scan(part, b, at, &told)?;
                // Some cameras forget to say that it ended. In one that gets sharper, what comes next may be missing.
                if at >= b.len() && !f.sharper {
                    break;
                }
            }
            _ => {}
        }
    }
    let mut f = frame_?;
    if f.sharper {
        f.light()?;
    } else if f.parts.iter().any(|p| p.table.is_none()) {
        return None;
    }
    // The note of the common ones says that the color is apart from the light, whatever another one says.
    let inks = if plain && f.parts.len() == 3 { None } else { inks };
    Some(upright(f.dots(inks, plain), way.unwrap_or(1)))
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::album::unbase64;

    /// The ones of the common cases, with their names.
    fn all() -> Vec<(&'static str, Vec<u8>)> {
        let rows = include_str!("../../casos/comuns.txt").lines().map(|l| l.split('\t').collect::<Vec<_>>()).filter(|f| f.get(1) == Some(&"foto"));
        rows.map(|f| (f[3], unbase64(f[2]).expect("base64"))).collect()
    }

    #[test]
    fn the_same_photo_whole_and_in_passes() {
        let all = all();
        let of = |name: &str| read(&all.iter().find(|(n, _)| *n == name).expect("a photo").1).expect("it is read");
        assert_eq!(of("inteira 420"), of("aos poucos 420"));
        assert_eq!(of("cinza"), of("cinza aos poucos"));
    }

    #[test]
    fn turned_the_way_it_was_held() {
        let d = Dots { wide: 3, high: 2, rgb: vec![1, 2, 3, 4, 5, 6] };
        let rows = |held: u8| {
            let o = upright(d.clone(), held);
            o.rgb.chunks(o.wide).map(<[u32]>::to_vec).collect::<Vec<_>>()
        };
        assert_eq!(rows(1), [[1, 2, 3], [4, 5, 6]]);
        assert_eq!(rows(2), [[3, 2, 1], [6, 5, 4]]);
        assert_eq!(rows(3), [[6, 5, 4], [3, 2, 1]]);
        assert_eq!(rows(4), [[4, 5, 6], [1, 2, 3]]);
        assert_eq!(rows(5), [[1, 4], [2, 5], [3, 6]]);
        assert_eq!(rows(6), [[4, 1], [5, 2], [6, 3]]);
        assert_eq!(rows(7), [[6, 3], [5, 2], [4, 1]]);
        assert_eq!(rows(8), [[3, 6], [2, 5], [1, 4]]);
    }

    /// The note with it, in both orders of bytes, put in a photo that had none.
    #[test]
    fn finds_how_it_was_held() {
        let (_, photo) = all().swap_remove(0);
        let was = read(&photo).expect("it is read");
        for small in [true, false] {
            let two = |v: u16| if small { v.to_le_bytes() } else { v.to_be_bytes() };
            let four = |v: u32| if small { v.to_le_bytes() } else { v.to_be_bytes() };
            let note = |held: u16| {
                let mut n = if small { b"Exif\0\0II*\0".to_vec() } else { b"Exif\0\0MM\0*".to_vec() };
                n.extend(four(8));
                n.extend(two(2));
                for (tag, v) in [(0x100, 40), (0x112, held)] {
                    n.extend([two(tag), two(3)].concat());
                    n.extend(four(1));
                    n.extend([two(v), [0; 2]].concat());
                }
                n
            };
            for (n, wide) in [(6, was.high), (3, was.wide), (0, was.wide), (9, was.wide)] {
                let n = note(n);
                let with = [&[0xFF, 0xD8, 0xFF, 0xE1][..], &((n.len() + 2) as u16).to_be_bytes(), &n, &photo[2..]].concat();
                assert_eq!(read(&with).expect("it is read").wide, wide);
            }
            // One that says that there is more of it than there is.
            assert_eq!((held(&note(6)[..30]), held(&note(6)[..16]), held(b"Exif\0\0")), (None, None, None));
        }
    }

    #[test]
    fn what_is_broken_is_refused_and_never_breaks_us() {
        for (name, good) in all() {
            for cut in 0..good.len() - 2 {
                assert_eq!(read(&good[..cut]), None, "{name} {cut}");
            }
            // Each byte changed in some ways: it may still be a photo, but never one of another size than it says.
            for at in 0..good.len() {
                for with in [0x00, 0xFF, good[at] ^ 1, good[at] ^ 0x80] {
                    let mut bad = good.clone();
                    bad[at] = with;
                    if let Some(d) = read(&bad).filter(|d| d.wide * d.high < 1 << 22) {
                        assert_eq!(d.rgb.len(), d.wide * d.high, "{name} {at}");
                    }
                }
            }
        }
        assert_eq!((read(b""), read(b"\xff\xd8\xff"), read(b"\xff\xd8\xff\xd9"), read(b"\x89PNG")), (None, None, None, None));
    }
}
