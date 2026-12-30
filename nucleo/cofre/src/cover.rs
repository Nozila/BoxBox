//! What the AI sees of the screen. The field where something was put is covered in the picture before it goes, whatever the page does with
//! it: a code of six digits is in plain sight, and some pages have a button that shows the password.

/// In points of the whole screen.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Area {
    pub left: i32,
    pub top: i32,
    pub wide: i32,
    pub high: i32,
}

/// The letters may pass a little over the edge that the program says.
const EDGE: i32 = 6;
const GRAY: u8 = 96;

/// pixels: four bytes for each point (the last one is how solid it is). from: where the picture is on the screen, and its size.
/// False when the picture is not what it says, and then it must not go anywhere.
#[must_use]
pub fn paint(pixels: &mut [u8], from: Area, scale: f32, areas: &[Area]) -> bool {
    let (Ok(wide), Ok(high)) = (usize::try_from(from.wide), usize::try_from(from.high)) else { return false };
    if wide == 0 || pixels.len() != wide * high * 4 || !scale.is_finite() || scale <= 0.0 {
        return false;
    }
    let inside = |v: f32, most: usize| (v.max(0.0) as usize).min(most);
    for a in areas {
        let edge = |at: i32, start: i32, more: i32| (at.saturating_sub(start).saturating_add(more)) as f32 * scale;
        let (left, right) = (inside(edge(a.left, from.left, -EDGE).floor(), wide), inside(edge(a.left.saturating_add(a.wide), from.left, EDGE).ceil(), wide));
        let (top, bottom) = (inside(edge(a.top, from.top, -EDGE).floor(), high), inside(edge(a.top.saturating_add(a.high), from.top, EDGE).ceil(), high));
        for y in top..bottom {
            for dot in pixels[(y * wide + left.min(right)) * 4..(y * wide + right) * 4].as_chunks_mut::<4>().0 {
                *dot = [GRAY, GRAY, GRAY, 255];
            }
        }
    }
    true
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_field_is_covered_and_the_rest_stays() {
        let from = Area { left: -100, top: 50, wide: 80, high: 40 };
        for scale in [1.0f32, 0.5] {
            let mut p = vec![7u8; 80 * 40 * 4];
            assert!(paint(&mut p, from, scale, &[Area { left: -80, top: 60, wide: 30, high: 10 }, Area { left: 900, top: 900, wide: 9, high: 9 }, Area { left: i32::MAX, top: i32::MIN, wide: i32::MAX, high: 5 }]));
            for y in 0..40 {
                for x in 0..80 {
                    let at = |v: f32| v * scale;
                    let (x_, y_) = (x as f32, y as f32);
                    let must = x_ >= at(20.0) && x_ < at(50.0) && y_ >= at(10.0) && y_ < at(20.0);
                    let may = x_ >= at(14.0) - 1.0 && x_ < at(56.0) + 1.0 && y_ >= at(4.0) - 1.0 && y_ < at(26.0) + 1.0;
                    let is = p[(y * 80 + x) * 4] == GRAY;
                    assert!((!must || is) && (may || !is), "{x} {y} {scale}");
                }
            }
        }
        assert!(!paint(&mut [0; 10], from, 1.0, &[]) && !paint(&mut [0; 80 * 40 * 4], from, f32::NAN, &[]));
    }
}
