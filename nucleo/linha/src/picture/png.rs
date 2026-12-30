//! Reading a PNG: the portals of Linux give the picture of the window as one. Only what they write is read, that is 8 bits by
//! color, or the 16 of some screens of a Mac, and lines from top to bottom. It comes from outside, so nothing in it is believed: no size, length or distance is used
//! before it was measured. PNG (RFC 2083), zlib (RFC 1950) and deflate (RFC 1951).
use super::{adler, Picture, SIGN};

/// The longest side and the most points of a picture that is opened: more than two screens of 8K.
const LONGEST: usize = 16_384;
const MOST: usize = 1 << 26;

impl Picture {
    /// None when it is not a PNG, is broken, or is of a kind that no portal writes. What is transparent is over white.
    pub fn read(b: &[u8]) -> Option<Picture> {
        let mut at = b.starts_with(&SIGN).then_some(SIGN.len())?;
        let (mut head, mut packed) = (None, Vec::new());
        loop {
            let size = big(b, at)?;
            let (name, data) = (b.get(at + 4..at + 8)?, b.get(at + 8..(at + 8).checked_add(size)?)?);
            match name {
                b"IHDR" if head.is_none() && size == 13 => head = Some(data),
                b"IDAT" => packed.extend_from_slice(data),
                b"IEND" => break,
                _ => {}
            }
            at += 12 + size;
        }
        let head = head?;
        let (wide, high) = (big(head, 0)?, big(head, 4)?);
        // How many bytes a point has, and each color of it. Of two, the first is the one that counts.
        let (deep, each) = match head[8..13] {
            [8, 2, 0, 0, 0] => (3, 1),
            [8, 6, 0, 0, 0] => (4, 1),
            [16, 2, 0, 0, 0] => (6, 2),
            [16, 6, 0, 0, 0] => (8, 2),
            _ => return None,
        };
        if wide == 0 || high == 0 || wide > LONGEST || high > LONGEST || wide * high > MOST {
            return None;
        }
        let line = wide * deep;
        let mut raw = unzip(&packed, (line + 1) * high)?;
        let mut rgb = Vec::with_capacity(wide * high * 3);
        let mut above = vec![0; line];
        for row in raw.chunks_exact_mut(line + 1) {
            let (filter, row) = row.split_first_mut()?;
            plain(*filter, row, &above, deep)?;
            for point in row.chunks_exact(deep) {
                let much = point.get(3 * each).map_or(255, |a| u32::from(*a));
                rgb.extend(point[..3 * each].iter().step_by(each).map(|c| ((u32::from(*c) * much + 255 * (255 - much)) / 255) as u8));
            }
            above.copy_from_slice(row);
        }
        Some(Picture { wide, high, rgb })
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
