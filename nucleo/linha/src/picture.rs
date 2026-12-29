//! A picture of a window for an AI that sees: made smaller, written as PNG and as text for the question. Nothing of it goes to
//! the disk.
mod png;

/// The longest side of what is sent. The models make it smaller than this anyway.
pub const SIDE: usize = 1280;

/// How every PNG begins.
pub const SIGN: [u8; 8] = [0x89, b'P', b'N', b'G', b'\r', b'\n', 0x1A, b'\n'];

/// Red, green and blue of each point, line by line.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Picture {
    pub wide: usize,
    pub high: usize,
    pub rgb: Vec<u8>,
}

impl Picture {
    /// The same with no side longer than `most`: each point is the mean of the ones it stands for.
    pub fn shrunk(self, most: usize) -> Picture {
        let long = self.wide.max(self.high);
        if long <= most || most == 0 {
            return self;
        }
        let (wide, high) = ((self.wide * most / long).max(1), (self.high * most / long).max(1));
        // The first and the one after the last of the points that this one stands for.
        let part = |i: usize, was: usize, is: usize| (i * was / is, (i + 1) * was / is);
        let mut rgb = Vec::with_capacity(wide * high * 3);
        for y in 0..high {
            let (top, low) = part(y, self.high, high);
            for x in 0..wide {
                let (left, right) = part(x, self.wide, wide);
                let mut sum = [0usize; 3];
                for row in top..low {
                    let at = row * self.wide * 3;
                    for point in self.rgb[at + left * 3..at + right * 3].as_chunks::<3>().0 {
                        for (s, c) in sum.iter_mut().zip(point) {
                            *s += usize::from(*c);
                        }
                    }
                }
                let many = (low - top) * (right - left);
                rgb.extend(sum.map(|s| (s / many) as u8));
            }
        }
        Picture { wide, high, rgb }
    }

    /// As large as it is wanted. For more than [`SIDE`], a small one is made larger too, two and a half times at most: whoever
    /// was trained with wide pictures points at the wrong place in the others.
    pub fn fit(self, most: usize) -> Picture {
        let p = self.shrunk(most);
        let long = p.wide.max(p.high);
        if most <= SIDE || long >= most || p.wide.min(p.high) == 0 {
            return p;
        }
        let size = |was: usize| (was * most / long).min(was * 5 / 2).max(was);
        let (wide, high) = (size(p.wide), size(p.high));
        // The two points around this one, and how far it is from the first, in 256 parts.
        let part = |i: usize, was: usize, is: usize| {
            let at = ((2 * i + 1) * was * 128 / is).saturating_sub(128).min((was - 1) * 256);
            (at / 256, (at / 256 + 1).min(was - 1), at % 256)
        };
        let across: Vec<(usize, usize, usize)> = (0..wide).map(|x| part(x, p.wide, wide)).collect();
        let mut rgb = Vec::with_capacity(wide * high * 3);
        for y in 0..high {
            let (top, low, down) = part(y, p.high, high);
            for &(left, right, along) in &across {
                for c in 0..3 {
                    let of = |x: usize, y: usize| usize::from(p.rgb[(y * p.wide + x) * 3 + c]);
                    let row = |y: usize| of(left, y) * (256 - along) + of(right, y) * along;
                    rgb.push(((row(top) * (256 - down) + row(low) * down) >> 16) as u8);
                }
            }
        }
        Picture { wide, high, rgb }
    }

    /// PNG, without packing it: it only goes to a program of this same computer.
    pub fn png(&self) -> Vec<u8> {
        let mut raw = Vec::with_capacity((self.wide * 3 + 1) * self.high);
        for line in self.rgb.chunks_exact((self.wide * 3).max(1)) {
            raw.push(0);
            raw.extend_from_slice(line);
        }
        let mut packed = vec![0x78, 0x01];
        let mut left = raw.chunks(0xFFFF).peekable();
        while let Some(piece) = left.next() {
            let size = piece.len() as u16;
            packed.push(u8::from(left.peek().is_none()));
            packed.extend(size.to_le_bytes());
            packed.extend((!size).to_le_bytes());
            packed.extend_from_slice(piece);
        }
        packed.extend(adler(&raw).to_be_bytes());
        let mut head = Vec::new();
        head.extend((self.wide as u32).to_be_bytes());
        head.extend((self.high as u32).to_be_bytes());
        head.extend([8, 2, 0, 0, 0]);
        let mut all = SIGN.to_vec();
        for (name, data) in [(b"IHDR", head), (b"IDAT", packed), (b"IEND", Vec::new())] {
            all.extend((data.len() as u32).to_be_bytes());
            let from = all.len();
            all.extend_from_slice(name);
            all.extend(data);
            let sum = crc(&all[from..]);
            all.extend(sum.to_be_bytes());
        }
        all
    }
}

fn crc(data: &[u8]) -> u32 {
    let table: [u32; 256] = std::array::from_fn(|n| (0..8).fold(n as u32, |c, _| if c & 1 == 1 { 0xEDB8_8320 ^ (c >> 1) } else { c >> 1 }));
    !data.iter().fold(!0, |c, b| table[((c ^ u32::from(*b)) & 0xFF) as usize] ^ (c >> 8))
}

fn adler(data: &[u8]) -> u32 {
    let (mut a, mut b) = (1u32, 0u32);
    // So many can be added before the numbers do not fit any more.
    for piece in data.chunks(5552) {
        for x in piece {
            a += u32::from(*x);
            b += a;
        }
        (a, b) = (a % 65521, b % 65521);
    }
    b << 16 | a
}

/// Base64, for the address "data:image/png;base64,...".
pub fn base64(data: &[u8]) -> String {
    const LETTERS: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let mut s = String::with_capacity(data.len().div_ceil(3) * 4);
    for three in data.chunks(3) {
        let n = three.iter().enumerate().fold(0u32, |n, (i, b)| n | u32::from(*b) << (16 - 8 * i));
        for i in 0..4 {
            s.push(if i <= three.len() { char::from(LETTERS[(n >> (18 - 6 * i) & 63) as usize]) } else { '=' });
        }
    }
    s
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_sums_of_the_standards() {
        assert_eq!((crc(b"123456789"), adler(b"Wikipedia")), (0xCBF4_3926, 0x11E6_0398));
        assert_eq!([&b""[..], b"f", b"fo", b"foo", b"foob"].map(base64), ["", "Zg==", "Zm8=", "Zm9v", "Zm9vYg=="]);
    }

    #[test]
    fn a_png_has_its_parts() {
        let png = Picture { wide: 200, high: 150, rgb: vec![7; 200 * 150 * 3] }.png();
        assert!(png.starts_with(&SIGN) && png[12..16] == *b"IHDR" && png[16..24] == [0, 0, 0, 200, 0, 0, 0, 150]);
        // Two pieces: 90150 bytes do not fit in one.
        assert_eq!((png[41], png[43], png[43 + 5 + 0xFFFF]), (0x78, 0, 1));
        assert!(png.ends_with(&[0xAE, 0x42, 0x60, 0x82]));
        assert_eq!(png.len(), 8 + 25 + 12 + 12 + 2 + 90150 + 10 + 4);
    }

    #[test]
    fn a_large_one_is_made_smaller() {
        let rgb = [[0, 0, 0], [100, 50, 0], [9, 9, 9], [9, 9, 9]].concat().repeat(2);
        let p = Picture { wide: 4, high: 2, rgb };
        assert_eq!(p.clone().shrunk(4), p);
        assert_eq!(p.shrunk(2), Picture { wide: 2, high: 1, rgb: vec![50, 25, 0, 9, 9, 9] });
        let thin = Picture { wide: 3, high: 5000, rgb: vec![1; 45_000] }.shrunk(1000);
        assert_eq!((thin.wide, thin.high, thin.rgb.len()), (1, 1000, 3000));
    }

    #[test]
    fn a_small_one_is_made_larger_only_when_a_wide_one_is_wanted() {
        let p = |wide: usize, high: usize| Picture { wide, high, rgb: vec![7; wide * high * 3] };
        let size = |p: Picture| (p.wide, p.high, p.rgb.iter().all(|c| *c == 7) && p.rgb.len() == p.wide * p.high * 3);
        assert_eq!(size(p(600, 440).fit(SIDE)), (600, 440, true));
        assert_eq!(size(p(600, 440).fit(1920)), (1500, 1100, true));
        assert_eq!(size(p(1200, 600).fit(1920)), (1920, 960, true));
        assert_eq!(size(p(3840, 20).fit(1920)), (1920, 10, true));
        assert_eq!(size(p(0, 0).fit(1920)), (0, 0, true));
        // Between a black point and a white one, it goes up little by little.
        let two = Picture { wide: 2, high: 1, rgb: vec![0, 0, 0, 255, 255, 255] }.fit(1920);
        let line: Vec<u8> = two.rgb.iter().step_by(3).take(two.wide).copied().collect();
        assert!((two.wide, two.high) == (5, 2) && line.is_sorted() && line[0] == 0 && line[4] == 255 && line[2] > 90 && line[2] < 160, "{line:?}");
    }
}
