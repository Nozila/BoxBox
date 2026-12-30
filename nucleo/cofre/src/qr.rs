//! The QR that a site shows when the code of six digits is turned on, inside a picture that the person gives.
use crate::fault::{Fault, Result};
use crate::totp::{self, Found};
use zeroize::Zeroizing;

/// Nobody needs a larger picture for this.
const MOST: usize = 64 << 20;

/// gray: one byte for each point, line after line.
pub fn read(gray: &[u8], wide: usize) -> Result<Found> {
    if wide == 0 || gray.len() < wide || !gray.len().is_multiple_of(wide) {
        return Err(Fault::BadRequest);
    }
    if gray.len() > MOST {
        return Err(Fault::TooBig);
    }
    let mut picture = rqrr::PreparedImage::prepare_from_greyscale(wide, gray.len() / wide, |x, y| gray[y * wide + x]);
    let mut found = None;
    for grid in picture.detect_grids() {
        let Ok((_, text)) = grid.decode() else { continue };
        let text = Zeroizing::new(text);
        // Two different ones in the same picture: nobody can tell which one the person means.
        match (totp::read(&text), &found) {
            (Ok(f), None) => found = Some(f),
            (Ok(f), Some(was)) if f != *was => return Err(Fault::BadRequest),
            _ => {}
        }
    }
    found.ok_or(Fault::NotThere)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn drawn(text: &str) -> (Vec<u8>, usize) {
        let code = qrcode::QrCode::new(text).expect("it fits");
        let (n, dots) = (code.width(), code.to_colors());
        let wide = (n + 8) * 4;
        let dark = |x: usize, y: usize| (4..n + 4).contains(&x) && (4..n + 4).contains(&y) && dots[(y - 4) * n + x - 4] == qrcode::Color::Dark;
        ((0..wide * wide).map(|i| if dark(i % wide / 4, i / wide / 4) { 20 } else { 235 }).collect(), wide)
    }

    #[test]
    fn the_code_comes_from_a_picture() {
        let (p, wide) = drawn("otpauth://totp/Horta:ana?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ&issuer=Horta");
        let f = read(&p, wide).expect("it is there");
        assert_eq!((f.from.as_str(), f.user.as_str(), f.totp.at(59).0.text()), ("Horta", "ana", Some("287082")));
        let (p, wide) = drawn("https://example.com/");
        assert_eq!(read(&p, wide), Err(Fault::NotThere));
        assert_eq!(read(&[255; 90_000], 300), Err(Fault::NotThere));
        assert_eq!(read(&[255; 10], 3), Err(Fault::BadRequest));
        assert_eq!(read(&[], 0), Err(Fault::BadRequest));
    }
}
