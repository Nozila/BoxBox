//! Taking the white background out of a drawing. Cutout of src/Artist.cs, with its numbers.
use crate::artist::asked;
use crate::easel::Dots;
use crate::rx::rx;
use boxbox_guarda::text::{plain, words};

/// Below this part of the sheet there was no background to take out.
pub const LEAST: f64 = 0.04;

/// Is it "tira o fundo", of the drawing that was made? Not of a photo or of a video, that are other work.
pub fn wanted(text: &str) -> bool {
    let p = plain(text);
    asked(text).is_none()
        && words(&p).len() <= 16
        && rx!(r"\b(?:fundo (?:transparente|invisivel)|sem (?:o )?fundo|(?:tir|remov|apag|recort)\w* (?:o |esse |todo o )?fundo|transparent background|(?:without|remove) (?:the )?background)\b").hit(&p)
        && !rx!(r"\b(?:foto|video|print|musica|som|logo|site|como|photo|how)\b").hit(&p)
}

/// A picture where each dot also says how much it covers, in its highest byte.
#[derive(Debug, Clone, PartialEq)]
pub struct Cut {
    pub wide: usize,
    pub high: usize,
    pub argb: Vec<u32>,
    /// How much of the sheet was background, from 0 to 1.
    pub gone: f64,
}

/// Takes out the white that touches the edge, with a little room around what stays. White inside the drawing, like the shine of a drop,
/// stays. None when nothing is left.
pub fn clear(d: &Dots) -> Option<Cut> {
    let (w, h, n) = (d.wide, d.high, d.rgb.len());
    if w < 8 || h < 8 || n != w * h {
        return None;
    }
    let low = |v: u32| (v >> 16 & 255).min(v >> 8 & 255).min(v & 255);
    let near = |i: usize| [(!i.is_multiple_of(w)).then(|| i - 1), (i % w < w - 1).then_some(i + 1), i.checked_sub(w), Some(i + w).filter(|u| *u < n)].into_iter().flatten();
    let (mut off, mut next) = (vec![false; n], Vec::new());
    let mut see = |i: usize, next: &mut Vec<usize>| {
        if !off[i] && low(d.rgb[i]) >= 246 {
            off[i] = true;
            next.push(i);
        }
    };
    (0..w).flat_map(|x| [x, n - 1 - x]).chain((0..h).flat_map(|y| [y * w, y * w + w - 1])).for_each(|i| see(i, &mut next));
    let mut many = 0;
    while let Some(i) = next.pop() {
        many += 1;
        near(i).for_each(|u| see(u, &mut next));
    }
    let (mut x0, mut y0, mut x1, mut y1) = (w, h, 0, 0);
    let mut all = vec![0; n];
    for i in (0..n).filter(|i| !off[*i]) {
        let (x, y, v) = (i % w, i / w, d.rgb[i]);
        (x0, y0, x1, y1) = (x0.min(x), y0.min(y), x1.max(x + 1), y1.max(y + 1));
        // The soft edge is the color of the drawing with some of the white: the white goes, and what is left covers less.
        let a = if near(i).any(|u| off[u]) { (255 - low(v)).max(1) } else { 255 };
        let one = |s: u32| ((((v >> s & 255) as i32 - (255 - a as i32)) * 255 / a as i32).clamp(0, 255) as u32) << s;
        all[i] = a << 24 | if a == 255 { v & 0xFF_FFFF } else { one(16) | one(8) | one(0) };
    }
    if x1 == 0 {
        return None;
    }
    let (x0, y0, x1, y1) = (x0.saturating_sub(8), y0.saturating_sub(8), (x1 + 8).min(w), (y1 + 8).min(h));
    let argb = (y0..y1).flat_map(|y| &all[y * w + x0..y * w + x1]).copied().collect();
    Some(Cut { wide: x1 - x0, high: y1 - y0, argb, gone: many as f64 / n as f64 })
}
