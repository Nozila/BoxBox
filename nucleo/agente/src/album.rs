//! The drawings it made, piece by piece. A picture on a sheet is only dots; with the pieces kept, "o chapéu" is a thing with a place, a
//! size and a color, and one of them can be changed with the certainty that the others stay as they were. src/Album.cs, with the same
//! files. Here it is only what goes in them: who opens and writes files is outside.
use crate::canvas::Canvas;
use crate::easel::Dots;
use crate::flair::squares;
use crate::json::Json;
use crate::shapes::{Frame, Ink, Point, Shape};
use crate::svg;

/// The drawings, and the sheets of before each change.
pub const FILE: &str = "desenhos.json";
pub const BEFORE: &str = "desenho-antes.json";
/// How many of each are kept.
const MOST: usize = 8;
const DEEP: usize = 5;

/// One drawing.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Leaf {
    pub what: String,
    pub shapes: Vec<Shape>,
    pub sheet: Point,
    /// The part of its sheet that was painted.
    pub area: Frame,
    /// Where that part is in the room of the program, from 0 to 1.
    pub part: Frame,
}

/// What is in the file: the pieces as the drawing every AI writes, and how the sheet was left.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Page {
    pub name: String,
    pub drawing: String,
    place: String,
    pub when: String,
    face: Vec<u8>,
}

/// A sheet as it was before a change: the picture itself, so that what the person drew there comes back too.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Was {
    pub file: String,
    /// How it was left, so that "desfaz" is only for this sheet. None when the change was stopped in the middle.
    pub after: Option<Vec<u8>>,
}

const LETTERS: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

pub fn base64(data: &[u8]) -> String {
    let mut o = String::with_capacity(data.len().div_ceil(3) * 4);
    for c in data.chunks(3) {
        let n = c.iter().fold(0, |n, b| n << 8 | u32::from(*b)) << (8 * (3 - c.len()));
        for i in 0..4 {
            o.push(if i <= c.len() { char::from(LETTERS[(n >> (18 - 6 * i) & 63) as usize]) } else { '=' });
        }
    }
    o
}

pub fn unbase64(text: &str) -> Option<Vec<u8>> {
    let b = text.trim().trim_end_matches('=').as_bytes();
    let mut o = Vec::with_capacity(b.len() / 4 * 3 + 2);
    for c in b.chunks(4) {
        let n = c.iter().try_fold(0, |n, l| Some(n << 6 | LETTERS.iter().position(|x| x == l)? as u32))? << (6 * (4 - c.len()));
        o.extend_from_slice(n.to_be_bytes().get(1..c.len())?);
    }
    Some(o)
}

fn whole(n: f32, places: i32) -> String {
    let k = 10f64.powi(places);
    let s = format!("{:.*}", places as usize, (f64::from(n) * k).round_ties_even() / k);
    s.trim_end_matches('0').trim_end_matches('.').to_owned()
}

/// The sheet from very far, for one to be told from another.
pub fn look(sheet: &Dots) -> Vec<u8> {
    let small = sheet.soft(64, 44);
    small.rgb.iter().flat_map(|c| [(c >> 16) as u8, (c >> 8) as u8, *c as u8]).collect()
}

/// How many places of the sheet are of another color, from 0 to 1.
pub fn apart(a: &[u8], b: &[u8]) -> f64 {
    if a.len() != b.len() || a.len() < 3 {
        return 1.0;
    }
    let off = |(p, q): &(&[u8; 3], &[u8; 3])| p.iter().zip(*q).map(|(x, y)| i32::from(x.abs_diff(*y))).sum::<i32>() > 60;
    a.as_chunks::<3>().0.iter().zip(b.as_chunks::<3>().0).filter(off).count() as f64 / (a.len() / 3) as f64
}

/// The ones of the file. One that is not understood is left out.
pub fn load(text: &str) -> Vec<Page> {
    let page = |p: &Json| {
        let field = |k: &str| p.get(k).and_then(Json::str);
        let text = |k: &str| field(k).unwrap_or("").to_owned();
        Some(Page { name: text("Nome"), drawing: field("Desenho")?.to_owned(), place: text("Lugar"), when: text("Quando"), face: unbase64(field("Cara")?)? })
    };
    Json::read(text).map_or(Vec::new(), |l| l.list().iter().filter_map(page).collect())
}

pub fn save(l: &[Page]) -> String {
    let page = |p: &Page| {
        let all = [("Nome", p.name.clone()), ("Desenho", p.drawing.clone()), ("Lugar", p.place.clone()), ("Quando", p.when.clone()), ("Cara", base64(&p.face))];
        Json::Map(all.into_iter().map(|(k, v)| (k.to_owned(), Json::Text(v))).collect())
    };
    Json::List(l.iter().map(page).collect()).write()
}

/// Keeps what was painted, with the sheet as it was left. The one it was before stays too: whoever undoes the change goes back to it.
pub fn keep(l: &mut Vec<Page>, leaf: &Leaf, sheet: &Dots, when: &str) {
    let (a, p) = (leaf.area, leaf.part);
    let near = [a.x, a.y, a.w, a.h].map(|v| whole(v, 2)).join(" ");
    let far = [p.x, p.y, p.w, p.h].map(|v| whole(v, 6)).join(" ");
    l.push(Page { name: leaf.what.clone(), drawing: svg::write(&leaf.shapes, leaf.sheet), place: format!("{near} {far} {} {}", sheet.wide, sheet.high), when: when.to_owned(), face: look(sheet) });
    l.drain(..l.len().saturating_sub(MOST));
}

/// The drawing that is on the sheet now, when it is one of these. None: somebody else made it, or it was changed too much.
pub fn find(l: &[Page], sheet: &Dots) -> Option<Leaf> {
    let (now, mut least, mut best) = (look(sheet), 0.035, None);
    for p in l {
        let v: Vec<f32> = p.place.split(' ').map(|n| n.parse().ok().filter(|v: &f32| v.is_finite()).unwrap_or(-1.0)).collect();
        let [x, y, w, h, px, py, pw, ph, wide, high] = v[..] else { continue };
        if wide < 1.0 || high < 1.0 || w < 1.0 || h < 1.0 || pw <= 0.0 || ph <= 0.0 || (wide / high - sheet.wide as f32 / sheet.high as f32).abs() > 0.02 {
            continue;
        }
        let d = apart(&p.face, &now);
        if d <= least {
            (least, best) = (d, Some((p, Frame { x, y, w, h }, Frame { x: px, y: py, w: pw, h: ph })));
        }
    }
    let (p, area, part) = best?;
    let (shapes, sheet) = svg::kept(&p.drawing);
    (!shapes.is_empty()).then(|| Leaf { what: p.name.clone(), shapes, sheet, area, part })
}

// ---- before each change

/// The sheets of before. A name that leaves the folder is not one of them.
pub fn stack(text: &str) -> Vec<Was> {
    let was = |w: &Json| {
        let file = w.get("Arquivo").and_then(Json::str).filter(|f| !f.is_empty() && !f.contains(['/', '\\', ':']) && !f.starts_with('.'))?;
        Some(Was { file: file.to_owned(), after: w.get("Depois").and_then(Json::str).and_then(unbase64) })
    };
    Json::read(text).map_or(Vec::new(), |l| l.list().iter().filter_map(was).collect())
}

pub fn unstack(l: &[Was]) -> String {
    let was = |w: &Was| {
        let after = w.after.as_ref().map_or(Json::Null, |a| Json::Text(base64(a)));
        Json::Map(vec![("Arquivo".to_owned(), Json::Text(w.file.clone())), ("Depois".to_owned(), after)])
    };
    Json::List(l.iter().map(was).collect()).write()
}

/// One more, and the files that are not needed any more.
pub fn push(l: &mut Vec<Was>, w: Was) -> Vec<String> {
    l.push(w);
    l.drain(..l.len().saturating_sub(DEEP)).map(|w| w.file).collect()
}

/// Is this the sheet that the last change left?
pub fn left(w: &Was, sheet: &Dots) -> bool {
    w.after.as_ref().is_none_or(|a| apart(a, &look(sheet)) <= 0.06)
}

/// The sheet of before has the shape of the one of now?
pub fn shaped(was: &Dots, now: &Dots) -> bool {
    (was.wide as f64 / was.high as f64 - now.wide as f64 / now.high as f64).abs() <= 0.03
}

// ---- on the sheet

impl Leaf {
    /// It covers the whole picture that was made of it.
    pub fn new(what: &str, shapes: Vec<Shape>, sheet: Point, area: Frame) -> Leaf {
        Leaf { what: what.to_owned(), shapes, sheet, area, part: Frame { x: 0.0, y: 0.0, w: 1.0, h: 1.0 } }
    }

    pub(crate) fn scene(&self, l: &[Shape]) -> bool {
        l.iter().any(|s| s.scene(self.sheet))
    }

    /// How many dots one measure of the drawing takes, and where its corner is.
    fn scale(&self, to: (f32, f32)) -> (Point, Point) {
        let k = (self.part.w * to.0 / self.area.w, self.part.h * to.1 / self.area.h);
        (k, (self.part.x * to.0 - self.area.x * k.0, self.part.y * to.1 - self.area.y * k.1))
    }

    /// All the room there is, told in the measures of the drawing: a hat may go higher than where the drawing began.
    pub fn field(&self, wide: usize, high: usize) -> Frame {
        if self.scene(&self.shapes) {
            return self.area;
        }
        let (w, h) = (wide as f32, high as f32);
        let (k, o) = self.scale((w, h));
        Frame { x: -o.0 / k.0, y: -o.1 / k.1, w: w / k.0, h: h / k.1 }
    }

    /// These pieces on the sheet, dot by dot, over the color of the paper.
    pub fn draw(&self, l: &[Shape], wide: usize, high: usize, paper: Ink) -> Dots {
        let (w, h) = (wide as f32, high as f32);
        let (k, o) = self.scale((w, h));
        let part = Frame { x: self.part.x * w, y: self.part.y * h, w: self.part.w * w, h: self.part.h * h };
        let mut c = Canvas::new(wide, high, paper, k, o);
        if self.scene(l) {
            // A scene ends where its sheet does.
            c.only(part.x - 0.5, part.y - 0.5, part.w + 1.0, part.h + 1.0);
        }
        c.draw(l);
        if l.first().is_none_or(|s| s.way.as_deref() != Some("pixel")) {
            return c.dots;
        }
        let at = |v: f32, most: usize| (f64::from(v).round_ties_even().max(0.0) as usize).min(most);
        let (x0, y0, x1, y1) = (at(part.x, wide), at(part.y, high), at(part.right(), wide), at(part.bottom(), high));
        let mut inside = c.dots.piece(x0, y0, x1.saturating_sub(x0), y1.saturating_sub(y0));
        squares(&mut inside, self.sheet.0 * k.0);
        let mut o = Dots { wide, high, rgb: vec![paper; wide * high] };
        o.put(&inside, x0, y0);
        o
    }

    /// The same with soft edges, for a picture that nobody paints with a brush.
    pub fn show(&self, wide: usize, high: usize, paper: Ink) -> Dots {
        const MORE: usize = 3;
        if self.shapes.first().is_some_and(|s| s.way.as_deref() == Some("pixel")) {
            return self.draw(&self.shapes, wide, high, paper);
        }
        self.draw(&self.shapes, wide * MORE, high * MORE, paper).less(MORE)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn letters_and_bytes() {
        for (b, t) in [(&b""[..], ""), (b"L", "TA=="), (b"Lu", "THU="), (b"Lua", "THVh"), (&[255, 254, 0, 1], "//4AAQ==")] {
            assert_eq!((base64(b).as_str(), unbase64(t).as_deref()), (t, Some(b)));
        }
        assert_eq!((unbase64("a?=="), unbase64("a")), (None, Some(vec![])));
    }

    #[test]
    fn a_name_outside_of_the_folder_is_not_opened() {
        let l = stack(r#"[{"Arquivo":"../segredo.png"},{"Arquivo":"C:\\x.png"},{"Arquivo":"desenho-antes-1.png","Depois":null}]"#);
        assert_eq!(l, [Was { file: "desenho-antes-1.png".to_owned(), after: None }]);
        assert_eq!(stack(&unstack(&l)), l);
        assert!(load("{{").is_empty() && stack("7").is_empty());
    }

    #[test]
    fn a_drawing_is_found_again_and_a_changed_one_is_not() {
        let (l, sheet) = svg::kept(r##"<svg viewBox="0 0 1000 800"><path id="sol" fill="#F6CB2E" d="M300 200L700 200L700 600L300 600Z"/></svg>"##);
        let leaf = Leaf::new("um sol", l, sheet, Frame { x: 280.0, y: 180.0, w: 440.0, h: 440.0 });
        let now = leaf.show(300, 300, 0xFF_FFFF);
        let mut pages = Vec::new();
        keep(&mut pages, &leaf, &now, "2027-01-02 10:00:00");
        assert_eq!(load(&save(&pages)), pages);
        assert_eq!(find(&pages, &now), Some(leaf));
        let mut other = now.clone();
        other.rgb[..30_000].fill(0);
        assert_eq!(find(&pages, &other), None);
    }
}
