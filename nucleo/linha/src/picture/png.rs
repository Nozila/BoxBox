//! Reading a PNG, of every kind there is: the portals of Linux give the picture of the window as one, and the person may bring one from
//! anywhere. It comes from outside, so nothing in it is believed: no size, length or distance is used before it was measured. PNG
//! (RFC 2083), zlib (RFC 1950) and deflate (RFC 1951).
use super::{adler, Picture, SIGN};

/// The longest side and the most points of a picture that is opened: more than two screens of 8K.
const LONGEST: usize = 16_384;
const MOST: usize = 1 << 26;

impl Picture {
    /// None when it is not a PNG or is broken. What is transparent is over white.
    pub fn read(b: &[u8]) -> Option<Picture> {
        Picture::seen(b).map(|(p, _)| p)
    }

    /// The same, and whether something in it was transparent.
    pub fn seen(b: &[u8]) -> Option<(Picture, bool)> {
        let mut at = b.starts_with(&SIGN).then_some(SIGN.len())?;
        let (mut head, mut packed, mut colors, mut clear) = (None, Vec::new(), None, &[][..]);
        loop {
            let size = big(b, at)?;
            let (name, data) = (b.get(at + 4..at + 8)?, b.get(at + 8..(at + 8).checked_add(size)?)?);
            match name {
                b"IHDR" if head.is_none() && size == 13 => head = Some(data),
                b"IDAT" => packed.extend_from_slice(data),
                b"PLTE" => colors = Some(data),
                b"tRNS" => clear = data,
                b"IEND" => break,
                _ => {}
            }
            at += 12 + size;
        }
        let head = head?;
        let (wide, high) = (big(head, 0)?, big(head, 4)?);
        let form = Form::new(head[8..13].try_into().ok()?, colors, clear)?;
        if wide == 0 || high == 0 || wide > LONGEST || high > LONGEST || wide * high > MOST {
            return None;
        }
        // Whole, or in seven pieces that fill the picture little by little: where each begins, and how far its points are.
        const WHOLE: [[usize; 4]; 1] = [[0, 0, 1, 1]];
        const PIECES: [[usize; 4]; 7] = [[0, 0, 8, 8], [4, 0, 8, 8], [0, 4, 4, 8], [2, 0, 4, 4], [0, 2, 2, 4], [1, 0, 2, 2], [0, 1, 1, 2]];
        let sizes = |[x, y, right, down]: [usize; 4]| (wide.saturating_sub(x).div_ceil(right), high.saturating_sub(y).div_ceil(down));
        let pieces = || if head[12] == 1 { PIECES.iter() } else { WHOLE.iter() }.filter(|p| sizes(**p).0 > 0 && sizes(**p).1 > 0);
        let line = |across: usize| (across * form.bits).div_ceil(8);
        let mut raw = unzip(&packed, pieces().map(|p| sizes(*p)).map(|(across, down)| (line(across) + 1) * down).sum())?;
        let (mut rgb, mut rest, mut through) = (vec![0; wide * high * 3], &mut raw[..], false);
        for p in pieces() {
            let ([x, y, right, down], (across, _)) = (*p, sizes(*p));
            let mut above = vec![0; line(across)];
            for v in (y..high).step_by(down) {
                let (row, next) = rest.split_at_mut(line(across) + 1);
                rest = next;
                let (filter, row) = row.split_first_mut()?;
                plain(*filter, row, &above, form.bits.div_ceil(8))?;
                for (i, u) in (x..wide).step_by(right).enumerate() {
                    let at = (v * wide + u) * 3;
                    let (color, much) = form.point(row, i)?;
                    through |= much < 255;
                    // What is transparent is over white.
                    let over = color.map(|c| ((u32::from(c) * much + 255 * (255 - much)) / 255) as u8);
                    rgb[at..at + 3].copy_from_slice(&over);
                }
                above.copy_from_slice(row);
            }
        }
        Some((Picture { wide, high, rgb }, through))
    }
}

/// How the points are written.
struct Form<'a> {
    /// Of each color, and of the whole point.
    deep: usize,
    bits: usize,
    gray: bool,
    alpha: bool,
    /// The colors that have a number, and how much each one covers.
    colors: Option<&'a [u8]>,
    clear: &'a [u8],
}

impl Form<'_> {
    fn new<'a>(head: [u8; 5], colors: Option<&'a [u8]>, clear: &'a [u8]) -> Option<Form<'a>> {
        let deep = usize::from(head[0]);
        let good = match head[1] {
            0 => matches!(deep, 1 | 2 | 4 | 8 | 16),
            3 => matches!(deep, 1 | 2 | 4 | 8) && colors.is_some_and(|c| !c.is_empty() && c.len().is_multiple_of(3)),
            2 | 4 | 6 => matches!(deep, 8 | 16),
            _ => false,
        };
        if !good || head[2] != 0 || head[3] != 0 || head[4] > 1 {
            return None;
        }
        let (gray, alpha) = (matches!(head[1], 0 | 4), matches!(head[1], 4 | 6));
        let many = if head[1] == 3 { 1 } else { usize::from(alpha) + if gray { 1 } else { 3 } };
        Some(Form { deep, bits: deep * many, gray, alpha, colors: colors.filter(|_| head[1] == 3), clear })
    }

    /// One of the numbers of a line, as it is written.
    fn number(&self, row: &[u8], i: usize) -> Option<u16> {
        Some(match self.deep {
            16 => u16::from_be_bytes([*row.get(2 * i)?, *row.get(2 * i + 1)?]),
            8 => u16::from(*row.get(i)?),
            d => u16::from(row.get(i * d / 8)? >> (8 - d - i * d % 8)) & ((1 << d) - 1),
        })
    }

    /// The color of a point, and how much it covers, up to 255.
    fn point(&self, row: &[u8], i: usize) -> Option<([u8; 3], u32)> {
        if let Some(l) = self.colors {
            let n = usize::from(self.number(row, i)?);
            let c = l.get(3 * n..3 * n + 3)?;
            return Some(([c[0], c[1], c[2]], self.clear.get(n).map_or(255, |a| u32::from(*a))));
        }
        let (many, each) = (self.bits / self.deep, if self.gray { 1 } else { 3 });
        let mut n = [0; 4];
        for (k, n) in n.iter_mut().enumerate().take(many) {
            *n = self.number(row, i * many + k)?;
        }
        let byte = |v: u16| if self.deep == 16 { (v >> 8) as u8 } else { (u32::from(v) * 255 / ((1 << self.deep) - 1)) as u8 };
        // One color of them all may stand for nothing.
        let none = !self.alpha && self.clear.len() >= 2 * each && (0..each).all(|k| u16::from_be_bytes([self.clear[2 * k], self.clear[2 * k + 1]]) == n[k]);
        let much = if self.alpha { u32::from(byte(n[each])) } else if none { 0 } else { 255 };
        Some((if self.gray { [byte(n[0]); 3] } else { [byte(n[0]), byte(n[1]), byte(n[2])] }, much))
    }
}

/// What a byte is guessed to be from the one at its left, the one above and the one at the corner, in each of the five ways.
pub(super) fn guess(filter: u8, left: u8, up: u8, corner: u8) -> Option<u8> {
    Some(match filter {
        0 => 0,
        1 => left,
        2 => up,
        3 => ((u16::from(left) + u16::from(up)) / 2) as u8,
        4 => {
            let (a, b, c) = (i32::from(left), i32::from(up), i32::from(corner));
            let (to_a, to_b, to_c) = ((b - c).abs(), (a - c).abs(), (a + b - 2 * c).abs());
            if to_a <= to_b && to_a <= to_c { left } else if to_b <= to_c { up } else { corner }
        }
        _ => return None,
    })
}

/// How long a repetition is and how far back it begins: the first of each symbol. Some bits more tell the rest.
pub(super) const LONG: [u16; 29] = [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258];
pub(super) const FAR: [u16; 30] = [
    1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577,
];

/// How many bits more. The last length is only itself.
pub(super) fn more_long(i: usize) -> u32 {
    if i < 8 || i == 28 { 0 } else { (i as u32 - 4) / 4 }
}

pub(super) fn more_far(i: usize) -> u32 {
    if i < 4 { 0 } else { (i as u32 - 2) / 2 }
}

fn big(b: &[u8], at: usize) -> Option<usize> {
    let b = b.get(at..at.checked_add(4)?)?;
    Some(u32::from_be_bytes([b[0], b[1], b[2], b[3]]) as usize)
}

/// Undoes what was done to one line so that it packs better: each byte was written as the difference to its neighbours.
fn plain(filter: u8, row: &mut [u8], above: &[u8], deep: usize) -> Option<()> {
    for i in 0..row.len() {
        let (left, corner) = if i >= deep { (row[i - deep], above[i - deep]) } else { (0, 0) };
        row[i] = row[i].wrapping_add(guess(filter, left, above[i], corner)?);
    }
    Some(())
}

/// The bits of what is packed, the lowest of each byte first.
struct Bits<'a> {
    b: &'a [u8],
    at: usize,
    had: u32,
    many: u32,
}

impl Bits<'_> {
    /// At most 16 at once.
    fn take(&mut self, many: u32) -> Option<usize> {
        while self.many < many {
            self.had |= u32::from(*self.b.get(self.at)?) << self.many;
            (self.at, self.many) = (self.at + 1, self.many + 8);
        }
        let n = self.had & ((1 << many) - 1);
        (self.had, self.many) = (self.had >> many, self.many - many);
        Some(n as usize)
    }
}

/// The names of the symbols, the shortest first: how many there are of each length, and which.
struct Names {
    many: [u16; 16],
    symbols: Vec<u16>,
}

impl Names {
    fn new(lengths: &[u8]) -> Option<Names> {
        let mut many = [0u16; 16];
        for l in lengths {
            many[usize::from(*l)] += 1;
        }
        many[0] = 0;
        // More names than there is room for: the same bits would be two things.
        let mut left = 1i32;
        for n in &many[1..] {
            left = left * 2 - i32::from(*n);
            if left < 0 {
                return None;
            }
        }
        let of = |long: u8| lengths.iter().enumerate().filter(move |(_, l)| **l == long).map(|(i, _)| i as u16);
        Some(Names { many, symbols: (1..16).flat_map(of).collect() })
    }

    fn next(&self, bits: &mut Bits) -> Option<usize> {
        let (mut code, mut first, mut at) = (0usize, 0usize, 0usize);
        for many in &self.many[1..] {
            code |= bits.take(1)?;
            let many = usize::from(*many);
            if code < first + many {
                return self.symbols.get(at + code - first).map(|s| usize::from(*s));
            }
            (at, first) = (at + many, (first + many) * 2);
            code *= 2;
        }
        None
    }
}

/// Opens what was packed. It has to give exactly so many bytes: a small file that would fill the memory is not opened.
pub(super) fn unzip(b: &[u8], size: usize) -> Option<Vec<u8>> {
    let head = u16::from_be_bytes([*b.first()?, *b.get(1)?]);
    if head >> 8 & 15 != 8 || head % 31 != 0 || head & 0x20 != 0 {
        return None;
    }
    // One bit cannot stand for more than so much.
    if size / 1032 > b.len() {
        return None;
    }
    let mut bits = Bits { b, at: 2, had: 0, many: 0 };
    let mut out = Vec::with_capacity(size);
    unpack(&mut bits, &mut out, size)?;
    let sum = big(b, bits.at)?;
    (out.len() == size && adler(&out) as usize == sum).then_some(out)
}

/// The same when nobody told how many bytes there are: up to `most` of them, and what came before the place where it is broken.
pub(crate) fn loose(b: &[u8], most: usize) -> Vec<u8> {
    let mut out = Vec::new();
    let _ = unpack(&mut Bits { b, at: 2, had: 0, many: 0 }, &mut out, most);
    out
}

/// Without the two bytes before it, as in a package. None when it is broken, and cut at `most` when it is longer.
pub(crate) fn raw(b: &[u8], most: usize) -> Option<Vec<u8>> {
    let mut out = Vec::new();
    let whole = unpack(&mut Bits { b, at: 0, had: 0, many: 0 }, &mut out, most).is_some();
    // No piece adds more than this at once, except one that was not squeezed.
    (whole || out.len() + 0xFFFF >= most).then_some(out)
}

fn unpack(bits: &mut Bits, out: &mut Vec<u8>, size: usize) -> Option<()> {
    let b = bits.b;
    loop {
        let last = bits.take(1)? == 1;
        match bits.take(2)? {
            0 => {
                // It begins in the next whole byte. Never more than 7 bits are waiting here, so none of them is of it.
                (bits.had, bits.many) = (0, 0);
                let (long, not) = (bits.take(16)?, bits.take(16)?);
                let piece = b.get(bits.at..bits.at + long)?;
                if long ^ not != 0xFFFF || out.len() + long > size {
                    return None;
                }
                out.extend_from_slice(piece);
                bits.at += long;
            }
            1 => {
                let long = |i: u16| match i { 0..=143 => 8, 144..=255 => 9, 256..=279 => 7, _ => 8 };
                let all: Vec<u8> = (0..288).map(long).collect();
                block(bits, out, size, &Names::new(&all)?, &Names::new(&[5; 30])?)?;
            }
            2 => {
                let (letters, places) = names(bits)?;
                block(bits, out, size, &letters, &places)?;
            }
            _ => return None,
        }
        if last {
            return Some(());
        }
    }
}

/// The names that a block brings with it, that are themselves written with other names.
fn names(bits: &mut Bits) -> Option<(Names, Names)> {
    const ORDER: [usize; 19] = [16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15];
    let (letters, places, many) = (bits.take(5)? + 257, bits.take(5)? + 1, bits.take(4)? + 4);
    if letters > 286 || places > 30 {
        return None;
    }
    let mut lengths = [0; 19];
    for place in &ORDER[..many] {
        lengths[*place] = bits.take(3)? as u8;
    }
    let small = Names::new(&lengths)?;
    let mut all: Vec<u8> = Vec::with_capacity(letters + places);
    while all.len() < letters + places {
        let (what, times) = match small.next(bits)? {
            16 => (*all.last()?, 3 + bits.take(2)?),
            17 => (0, 3 + bits.take(3)?),
            18 => (0, 11 + bits.take(7)?),
            n => (n as u8, 1),
        };
        all.resize(all.len() + times, what);
    }
    // The last ones went beyond the end, or the block has no end.
    if all.len() > letters + places || all[256] == 0 {
        return None;
    }
    Some((Names::new(&all[..letters])?, Names::new(&all[letters..])?))
}

fn block(bits: &mut Bits, out: &mut Vec<u8>, size: usize, letters: &Names, places: &Names) -> Option<()> {
    loop {
        match letters.next(bits)? {
            256 => return Some(()),
            letter @ 0..=255 if out.len() < size => out.push(letter as u8),
            n if n > 256 => {
                let i = n - 257;
                let long = usize::from(*LONG.get(i)?) + bits.take(more_long(i))?;
                let i = places.next(bits)?;
                let far = usize::from(*FAR.get(i)?) + bits.take(more_far(i))?;
                let from = out.len().checked_sub(far)?;
                if out.len() + long > size {
                    return None;
                }
                // It may repeat what it is writing now.
                for k in from..from + long {
                    out.push(out[k]);
                }
            }
            _ => return None,
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    // Written by zlib. The first has colors that change at every point, its own names and two pieces; the second repeats
    // itself and uses the names that everybody knows. Both use the five filters, one line each.
    const ALPHA: &str = concat!(
        "89504e470d0a1a0a0000000d494844520000000c0000000a0806000000802cbffa000000017445587478119823e9000000284944415478",
        "da85d0a14ec44010c6f1995baea1694bc3a60d5d1a9ad461cea0cfa0cf603068cc49dc99494061fd006445000000df494441543098d398",
        "7b030c6f80e10d303cc9f02f41426e93c9fccc64e65b115e23e2e7d4125fd16fa90d7ea2bf50aff89dfe49a926f146024341a9bd9e3120",
        "9a0283996bca71896b1c718b3bdce3018f1e6617f250549917d5a11455ae4555e0121fe11a1fe3881bdccac17492b24e2553951c97982d",
        "52fe69999b78b25a1636f8a52dfcda96b2b6959bddf8b3ad65671b7fb347ffb0ad7cd9ce35db4ebf140915a7aefb3cfb39297152e2a4c4",
        "4989d5a9c611b7b8c33d1ef0a8617e27f7ff052caa13dce153dce3339f42132a102a2354fe1bb0c611b7b8c33d668b8cf20d4ecb525544",
        "a32ee50000000049454e44ae426082",
    );
    const PLAIN: &str = concat!(
        "89504e470d0a1a0a0000000d4948445200000040000000280802000000c1ac6bbe000000017445587478119823e9000000c44944415478",
        "01636060672009319288984844cc24224690b348018c0c834b3d13c31007cc0c2c433b065818863c18cdc4a39998d24ccc08f636b18891",
        "6170a91f0e99989124c44822622211319388c0ce1acdc4039e89476be2d14c4c4926661acdc4a399788467622692102389888944c44c22",
        "1acdc4a39998f24ccc38d433313349889144c4442262261131829c359a89073613330df54ccc309a894733316599987148a3d14c3c0832",
        "310b49889144c4442262261131829c355a138fd6c42338130300479415f2cf42afbd0000000049454e44ae426082",
    );

    fn bytes(hex: &str) -> Vec<u8> {
        (0..hex.len() / 2).map(|i| u8::from_str_radix(&hex[2 * i..2 * i + 2], 16).expect("hex")).collect()
    }

    #[test]
    fn reads_what_others_wrote() {
        let p = Picture::read(&bytes(ALPHA)).expect("a picture");
        assert_eq!((p.wide, p.high), (12, 10));
        for (i, point) in p.rgb.chunks(3).enumerate() {
            let (x, y) = (i % 12, i / 12);
            let whole = [x * 20 + y, y * 25, x * y * 3].map(|n| (n & 255) as u8);
            assert_eq!(point, if (x + y) % 3 == 0 { [255; 3] } else { whole }, "{x} {y}");
        }
        let p = Picture::read(&bytes(PLAIN)).expect("a picture");
        assert_eq!((p.wide, p.high), (64, 40));
        assert!(p.rgb.chunks(3).enumerate().all(|(i, point)| *point == [(i % 64 / 16) as u8, 7, (i / 64 / 8) as u8]));
        // And what we write ourselves.
        let own = Picture { wide: 200, high: 150, rgb: (0..200 * 150 * 3).map(|n| (n % 251) as u8).collect() };
        assert_eq!(Picture::read(&own.png()), Some(own));
    }

    #[test]
    fn reads_colors_of_two_bytes() {
        // Two lines of two points, the second one as the difference from the point at its left.
        let raw = [[0, 200, 1, 100, 2, 50, 3, 255, 255, 10, 4, 20, 5, 30, 6, 0, 0], [1, 1, 0, 2, 0, 3, 0, 255, 255, 1, 9, 1, 9, 1, 9, 0, 0]].concat();
        let p = Picture::read(&super::super::file(2, 2, [16, 6], super::super::pack::zip(&raw)));
        assert_eq!(p, Some(Picture { wide: 2, high: 2, rgb: vec![200, 100, 50, 255, 255, 255, 1, 2, 3, 2, 3, 4] }));
        let p = Picture::read(&super::super::file(1, 1, [16, 2], super::super::pack::zip(&[0, 7, 1, 8, 2, 9, 3])));
        assert_eq!(p, Some(Picture { wide: 1, high: 1, rgb: vec![7, 8, 9] }));
    }

    /// The way each kind is written: its bits, and in how many pieces.
    fn written(wide: usize, high: usize, form: [u8; 5], more: &[(&[u8; 4], &[u8])], bits: usize, dot: impl Fn(usize, usize) -> usize) -> Vec<u8> {
        let pieces: &[[usize; 4]] = if form[4] == 1 { &[[0, 0, 8, 8], [4, 0, 8, 8], [0, 4, 4, 8], [2, 0, 4, 4], [0, 2, 2, 4], [1, 0, 2, 2], [0, 1, 1, 2]] } else { &[[0, 0, 1, 1]] };
        let mut raw = Vec::new();
        for [x, y, right, down] in pieces {
            for v in (*y..high).step_by(*down).filter(|_| *x < wide) {
                let (mut had, mut many) = (0u64, 0);
                raw.push(0);
                for u in (*x..wide).step_by(*right) {
                    (had, many) = (had << bits | dot(u, v) as u64, many + bits);
                    while many >= 8 {
                        many -= 8;
                        raw.push((had >> many) as u8);
                    }
                }
                if many > 0 {
                    raw.push((had << (8 - many)) as u8);
                }
            }
        }
        let mut b = SIGN.to_vec();
        let head = [&(wide as u32).to_be_bytes()[..], &(high as u32).to_be_bytes(), &form].concat();
        let packed = super::super::pack::zip(&raw);
        for (name, data) in [(b"IHDR", &head[..])].into_iter().chain(more.iter().copied()).chain([(b"IDAT", &packed[..]), (b"IEND", &[])]) {
            b.extend((data.len() as u32).to_be_bytes());
            b.extend(name);
            b.extend(data);
            b.extend([0; 4]);
        }
        b
    }

    #[test]
    fn reads_every_kind_there_is() {
        let dot = |x: usize, y: usize| (x * 5 + y * 3) % 4;
        for (wide, high) in [(1, 1), (3, 2), (13, 11)] {
            let all = |c: &dyn Fn(usize) -> [u8; 3]| Some(Picture { wide, high, rgb: (0..wide * high).flat_map(|i| c(dot(i % wide, i / wide))).collect() });
            for pieces in [0, 1] {
                // Few colors with a number each, the second one half there.
                let colors: [(&[u8; 4], &[u8]); 2] = [(b"PLTE", &[200, 0, 0, 0, 100, 0, 0, 0, 50, 9, 9, 9]), (b"tRNS", &[255, 51])];
                let four = [[200, 0, 0], [204, 224, 204], [0, 0, 50], [9, 9, 9]];
                for bits in [2, 4, 8] {
                    assert_eq!(Picture::read(&written(wide, high, [bits, 3, 0, 0, pieces], &colors, usize::from(bits), dot)), all(&|n| four[n]), "{wide} {pieces} {bits}");
                }
                // Grays, one of them standing for nothing.
                let clear: [(&[u8; 4], &[u8]); 1] = [(b"tRNS", &[0, 2])];
                assert_eq!(Picture::read(&written(wide, high, [2, 0, 0, 0, pieces], &clear, 2, dot)), all(&|n| [[0; 3], [85; 3], [255; 3], [255; 3]][n]));
                assert_eq!(Picture::read(&written(wide, high, [1, 0, 0, 0, pieces], &[], 1, |x, y| dot(x, y) % 2)), all(&|n| [(n % 2 * 255) as u8; 3]));
                assert_eq!(Picture::read(&written(wide, high, [8, 4, 0, 0, pieces], &[], 16, |x, y| dot(x, y) << 8 | 255)), all(&|n| [n as u8; 3]));
                assert_eq!(Picture::read(&written(wide, high, [16, 0, 0, 0, pieces], &[], 16, |x, y| dot(x, y) << 8 | 9)), all(&|n| [n as u8; 3]));
            }
        }
        // A color without a number, and kinds that do not exist.
        assert_eq!(Picture::read(&written(1, 1, [8, 3, 0, 0, 0], &[(b"PLTE", &[1, 2, 3])], 8, |_, _| 1)), None);
        for form in [[8, 3, 0, 0, 0], [4, 2, 0, 0, 0], [8, 5, 0, 0, 0], [8, 2, 1, 0, 0], [8, 2, 0, 0, 2]] {
            assert_eq!(Picture::read(&written(1, 1, form, &[], 24, |_, _| 0)), None, "{form:?}");
        }
    }

    #[test]
    fn what_is_broken_is_refused_and_never_breaks_us() {
        for good in [bytes(ALPHA), bytes(PLAIN)] {
            for cut in 0..good.len() - 12 {
                assert_eq!(Picture::read(&good[..cut]), None, "{cut}");
            }
            // Each byte changed in some ways: it may still be a picture, but never one of another size than it says.
            for at in 0..good.len() {
                for with in [0x00, 0xFF, good[at] ^ 1, good[at] ^ 0x80] {
                    let mut bad = good.clone();
                    bad[at] = with;
                    if let Some(p) = Picture::read(&bad) {
                        assert_eq!(p.rgb.len(), p.wide * p.high * 3);
                    }
                }
            }
        }
        // It says that it is enormous.
        let mut huge = bytes(PLAIN);
        huge[16..24].copy_from_slice(&[0x7F, 0xFF, 0xFF, 0xFF, 0x7F, 0xFF, 0xFF, 0xFF]);
        assert_eq!(Picture::read(&huge), None);
        assert_eq!((Picture::read(b""), Picture::read(b"GIF89a")), (None, None));
    }

    #[test]
    fn names_that_are_two_things_are_refused() {
        assert!(Names::new(&[1, 1, 1]).is_none() && Names::new(&[1, 2, 2]).is_some());
        // Nothing before the beginning can be repeated: a block with the known names whose first symbol is a repetition.
        assert_eq!(unzip(&[0x78, 0x01, 0x03, 0x02, 0, 0, 0, 0], 10), None);
    }
}
