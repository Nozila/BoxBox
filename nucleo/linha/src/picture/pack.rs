//! Packing what goes in a PNG: each line as the difference to its neighbours, and deflate (RFC 1951) with the names that everybody
//! knows. A window is made of flat colors and lines that repeat, and becomes many times smaller. [`super::png`] opens it again.
use super::adler;
use super::png::{guess, more_far, more_long, FAR, LONG};

/// How far back a repetition may begin, and how long it may be.
const FARTHEST: usize = 1 << 15;
const LONGEST: usize = 258;
/// How many places are tried for each repetition, and how long one has to be to stop looking.
const TRIES: usize = 12;
const ENOUGH: usize = 64;
const NOWHERE: u32 = u32::MAX;

/// Each line of so many bytes, `deep` of them for each point, with the way of writing it that leaves the smallest numbers in front of it.
pub(super) fn lines(rgb: &[u8], line: usize, deep: usize) -> Vec<u8> {
    let line = line.max(1);
    let mut all = Vec::with_capacity(rgb.len() + rgb.len() / line);
    let first = vec![0; line];
    let mut above = &first[..];
    for row in rgb.chunks_exact(line) {
        let less = |filter: u8| {
            (0..line).map(move |i| {
                let (left, corner) = if i >= deep { (row[i - deep], above[i - deep]) } else { (0, 0) };
                row[i].wrapping_sub(guess(filter, left, above[i], corner).unwrap_or(0))
            })
        };
        let weight = |filter: &u8| less(*filter).map(|b| u64::from(b.min(b.wrapping_neg()))).sum::<u64>();
        // The same line again is the most common one.
        let filter = if row == above { 2 } else { [1, 2, 4, 0].into_iter().min_by_key(weight).unwrap_or(0) };
        all.push(filter);
        all.extend(less(filter));
        above = row;
    }
    all
}

/// The bits, the lowest of each byte first.
struct Bits {
    b: Vec<u8>,
    had: u64,
    many: u32,
}

impl Bits {
    fn put(&mut self, bits: usize, many: u32) {
        self.had |= (bits as u64) << self.many;
        self.many += many;
        while self.many >= 8 {
            self.b.push(self.had as u8);
            (self.had, self.many) = (self.had >> 8, self.many - 8);
        }
    }

    /// Names are written from their highest bit.
    fn name(&mut self, name: usize, many: u32) {
        self.put(((name as u32).reverse_bits() >> (32 - many)) as usize, many);
    }

    fn letter(&mut self, n: usize) {
        match n {
            0..=143 => self.name(0x30 + n, 8),
            144..=255 => self.name(0x190 + n - 144, 9),
            256..=279 => self.name(n - 256, 7),
            _ => self.name(0xC0 + n - 280, 8),
        }
    }

    /// So many of the bytes that were written so far back.
    fn again(&mut self, long: usize, far: usize) {
        let which = |all: &[u16], n: usize| all.partition_point(|x| usize::from(*x) <= n) - 1;
        let i = which(&LONG, long);
        self.letter(257 + i);
        self.put(long - usize::from(LONG[i]), more_long(i));
        let i = which(&FAR, far);
        self.name(i, 5);
        self.put(far - usize::from(FAR[i]), more_far(i));
    }
}

/// Packed as zlib does. What does not become smaller, like noise, goes as it is.
pub(crate) fn zip(raw: &[u8]) -> Vec<u8> {
    let mut out = Bits { b: vec![0x78, 0x01], had: 0, many: 0 };
    // One block, the last one, with the known names.
    out.put(0b011, 3);
    let place = |i: usize| (u32::from_le_bytes([raw[i], raw[i + 1], raw[i + 2], raw[i + 3]]).wrapping_mul(0x9E37_79B1) >> 17) as usize;
    // Where each four bytes were last seen, and where they were before that.
    let (mut last, mut before) = (vec![NOWHERE; 1 << 15], vec![NOWHERE; FARTHEST]);
    let mut i = 0;
    while i < raw.len() {
        let (mut long, mut far) = (0, 0);
        if i + 4 <= raw.len() {
            let most = (raw.len() - i).min(LONGEST);
            let mut at = last[place(i)];
            for _ in 0..TRIES {
                let from = at as usize;
                if at == NOWHERE || i - from > FARTHEST {
                    break;
                }
                let same = (0..most).take_while(|k| raw[from + k] == raw[i + k]).count();
                if same > long {
                    (long, far) = (same, i - from);
                }
                if long >= ENOUGH.min(most) {
                    break;
                }
                at = before[from % FARTHEST];
            }
        }
        if long < 4 {
            long = 1;
            out.letter(usize::from(raw[i]));
        } else {
            out.again(long, far);
        }
        for k in i..(i + long).min(raw.len().saturating_sub(3)) {
            let p = place(k);
            before[k % FARTHEST] = last[p];
            last[p] = k as u32;
        }
        i += long;
    }
    out.letter(256);
    // What is left of the last byte.
    out.put(0, 7);
    let mut all = out.b;
    if all.len() > raw.len() + raw.len() / 0xFFFF * 5 + 7 {
        all = plain(raw);
    }
    all.extend(adler(raw).to_be_bytes());
    all
}

/// Not packed, in pieces.
fn plain(raw: &[u8]) -> Vec<u8> {
    let mut all = vec![0x78, 0x01];
    let mut left = raw.chunks(0xFFFF).peekable();
    while let Some(piece) = left.next() {
        let size = piece.len() as u16;
        all.push(u8::from(left.peek().is_none()));
        all.extend(size.to_le_bytes());
        all.extend((!size).to_le_bytes());
        all.extend_from_slice(piece);
    }
    all
}

#[cfg(test)]
mod tests {
    use super::super::{png::unzip, Picture};
    use super::*;

    /// Numbers that repeat nothing, always the same ones.
    fn noise(many: usize) -> Vec<u8> {
        let mut n = 0x2545_F491u32;
        let mut next = || {
            n ^= n << 13;
            n ^= n >> 17;
            n ^= n << 5;
            (n >> 11) as u8
        };
        (0..many).map(|_| next()).collect()
    }

    #[test]
    fn what_is_packed_opens_again() {
        let far = [noise(300), vec![7; FARTHEST - 300], noise(300), vec![7; 40], noise(300)].concat();
        let steps: Vec<u8> = (0..70_000usize).map(|n| (n * n / 977) as u8).collect();
        let short = (0..12).map(|n| noise(400)[..n].to_vec());
        let all = short.chain([vec![0; 257], vec![0; 258], vec![0; 259], vec![255; 100_000], b"abcabcabcabcabcabd".repeat(9), noise(70_000), far, steps]);
        for raw in all {
            let packed = zip(&raw);
            assert_eq!(unzip(&packed, raw.len()).as_ref(), Some(&raw), "{}", raw.len());
            assert!(packed.len() <= raw.len() + raw.len() / 0xFFFF * 5 + 11, "{} in {}", raw.len(), packed.len());
        }
        assert!(zip(&vec![255; 100_000]).len() < 1000);
    }

    /// Every length and every distance has its own symbol, and the bits after it.
    #[test]
    fn every_length_and_distance_can_be_written() {
        let raw = [noise(FARTHEST), noise(FARTHEST)].concat();
        for (long, far) in (3..=LONGEST).map(|l| (l, l * 97)).chain((0..15).flat_map(|b| [(3, 1 << b), (258, (1 << b) + 1)])).chain([(4, FARTHEST), (5, FARTHEST - 1), (6, 24_576)]) {
            let start = FARTHEST;
            let mut out = Bits { b: vec![0x78, 0x01], had: 0, many: 0 };
            out.put(0b011, 3);
            raw[..start].iter().for_each(|b| out.letter(usize::from(*b)));
            out.again(long, far);
            out.letter(256);
            out.put(0, 7);
            let mut want = raw[..start].to_vec();
            (0..long).for_each(|_| want.push(want[want.len() - far]));
            out.b.extend(adler(&want).to_be_bytes());
            assert!(unzip(&out.b, want.len()) == Some(want), "{long} from {far}");
        }
    }

    /// A window with a title, a list, letters and a soft shadow.
    #[test]
    fn a_window_becomes_much_smaller() {
        let (wide, high) = (960, 540);
        let dots = noise(64);
        let point = |x: usize, y: usize| match (x, y) {
            (_, 0..=30) => [32, 34, 40],
            (0..=199, _) => [240 - (x / 25) as u8, 240, 245],
            _ if y % 24 < 12 && x < 700 && dots[(x / 8 * 7 + y / 24 * 3) % 60] >> (x % 8) & 1 == 1 => [20, 20, 20],
            _ => [255; 3],
        };
        let rgb = (0..high).flat_map(|y| (0..wide).flat_map(move |x| [x, y])).collect::<Vec<_>>().chunks(2).flat_map(|p| point(p[0], p[1])).collect();
        let p = Picture { wide, high, rgb };
        let png = p.png();
        assert!(png.len() < p.rgb.len() / 12, "{} of {}", png.len(), p.rgb.len());
        assert_eq!(Picture::read(&png), Some(p));
        // Noise is not made larger, and a picture with nothing in it is still one.
        let p = Picture { wide: 100, high: 90, rgb: noise(27_000) };
        assert!(p.png().len() < 27_300);
        assert_eq!(Picture::read(&p.png()), Some(p));
        assert!(!Picture { wide: 0, high: 0, rgb: Vec::new() }.png().is_empty());
    }
}
