//! A presentation out of plain text: "# " a cover or a new part, "## " a slide, "- " an item, "- name: text" a line of two columns,
//! "> 42% | text" a big number, lines with "|" a table, "barra: name; value" a chart, "nota: " what is said aloud. Deck of src/Deck.cs.
//! Everything has its place on a sheet of 1920 by 1080, and what does not fit in a size that can be read goes to another slide.
use crate::prints::width;
use crate::rx::{group, rx};
use crate::talk::upper;
use boxbox_guarda::text::plain;
use std::fmt::Write;

#[derive(Debug, Clone, PartialEq)]
pub enum What {
    Box,
    Round,
    /// Lines, how thick they are and where they go: 0 to the left and 2 to the right.
    Text { text: String, strong: bool, align: u8 },
    /// The items, and the room between them.
    List(Vec<String>, f64),
    /// The first line is of names, or the first column is.
    Grid { rows: Vec<Vec<String>>, head: bool, wide: Vec<f64>, high: Vec<f64> },
    /// What each bar is called and how long it is, and in which unit.
    Bars(Vec<(String, f64)>, String),
}

#[derive(Debug, Clone, PartialEq)]
pub struct Item {
    pub what: What,
    pub role: &'static str,
    pub x: f64,
    pub y: f64,
    pub w: f64,
    pub h: f64,
    pub size: f64,
    pub ink: String,
    pub fill: String,
}

#[derive(Debug, Clone, Default)]
pub struct Slide {
    pub title: String,
    pub note: String,
    pub cover: bool,
    pub part: bool,
    pub drawn: Vec<Item>,
    lines: Vec<String>,
    items: Vec<String>,
    table: Vec<Vec<String>>,
    numbers: Vec<(String, String)>,
    bars: Vec<(String, f64)>,
    unit: String,
    pub back: String,
}

impl Slide {
    fn called(title: &str) -> Slide {
        Slide { title: title.to_owned(), ..Slide::default() }
    }
}

pub struct Deck {
    pub slides: Vec<Slide>,
    pub name: String,
    accent: String,
    back: &'static str,
    ink: &'static str,
    soft: &'static str,
    rule: &'static str,
    panel: &'static str,
    deep: String,
    loud: String,
}

const MOST: usize = 40;
const COLORS: [&str; 6] = ["0F766E", "B45309", "1D4ED8", "9D174D", "3F6212", "334155"];
const HIGH: f64 = 1080.0;
const LEADING: f64 = 1.24;
const LEFT: f64 = 120.0;
const RIGHT: f64 = 1800.0;
const TOP: f64 = 96.0;

fn clean(s: &str) -> String {
    rx!(r"\*\*|__|`").swap(s, "").trim().to_owned()
}

/// "1.234,5" or "2.5".
fn number(s: &str) -> Option<f64> {
    let s = if rx!(r"^-?\d+\.\d{1,2}$").hit(s) { s.to_owned() } else { s.replace('.', "").replace(',', ".") };
    s.parse::<f64>().ok().filter(|v| v.is_finite())
}

// ---- colors: whatever color was asked for, what is written on it can be read

fn parts(hex: &str) -> [f64; 3] {
    [0, 2, 4].map(|i| f64::from(u8::from_str_radix(hex.get(i..i + 2).unwrap_or("00"), 16).unwrap_or(0)))
}

fn light(hex: &str) -> f64 {
    let v = parts(hex).map(|c| if c / 255.0 <= 0.03928 { c / 255.0 / 12.92 } else { ((c / 255.0 + 0.055) / 1.055).powf(2.4) });
    0.2126 * v[0] + 0.7152 * v[1] + 0.0722 * v[2]
}

pub fn contrast(a: &str, b: &str) -> f64 {
    let (x, y) = (light(a), light(b));
    (x.max(y) + 0.05) / (x.min(y) + 0.05)
}

fn mix(a: &str, b: &str, much: f64) -> String {
    parts(a).iter().zip(parts(b)).map(|(a, b)| format!("{:02X}", (a * (1.0 - much) + b * much).round_ties_even() as u8)).collect()
}

/// This color, darker or lighter until it can be read on the other.
fn until(color: &str, on: &str, least: f64) -> String {
    let (mut c, to) = (color.to_owned(), if light(on) > 0.3 { "000000" } else { "FFFFFF" });
    for _ in 0..30 {
        if contrast(&c, on) >= least {
            break;
        }
        c = mix(&c, to, 0.08);
    }
    c
}

// ---- measuring. Whoever opens the file wraps the lines by itself, so a little room is left over

fn wrap(text: &str, size: f64, strong: bool, room: f64) -> usize {
    let (room, mut n) = (room * 0.975, 0);
    for p in text.split('\n') {
        let (mut now, space) = (0.0, width(" ", size, strong));
        for word in p.split(' ') {
            let long = width(word, size, strong);
            if now == 0.0 || now + space + long <= room {
                now += if now == 0.0 { long } else { space + long };
            } else {
                n += 1;
                now = long;
            }
            while now > room && word.chars().count() > 1 {
                n += 1;
                now -= room;
            }
        }
        n += 1;
    }
    n
}

fn tall(text: &str, size: f64, strong: bool, room: f64) -> f64 {
    wrap(text, size, strong, room) as f64 * size * LEADING
}

/// The biggest size that fits, between two.
fn fit(text: &str, (most, least): (f64, f64), strong: bool, w: f64, h: f64) -> f64 {
    let mut s = most;
    while s > least && tall(text, s, strong, w) > h {
        s -= 2.0;
    }
    s
}

impl Deck {
    pub fn read(text: &str) -> Deck {
        let (mut slides, mut noting) = (Vec::<Slide>::new(), false);
        let (mut accent, mut dark) = (None, false);
        for l in text.replace("\r\n", "\n").replace('\r', "\n").split('\n').map(str::trim) {
            if l.is_empty() || rx!("^-{3,}$").hit(l) {
                noting = false;
                continue;
            }
            if slides.last().is_none_or(|s| s.cover) {
                if let Some(m) = rx!(r"(?i)^(?:cor|color)\s*:\s*#?([0-9a-f]{6})$").caps(l) {
                    accent = Some(group(&m, 1).to_ascii_uppercase());
                    continue;
                }
                if let Some(m) = rx!(r"(?i)^(?:tema|theme)\s*:\s*(\w+)$").caps(l) {
                    dark = plain(group(&m, 1)).starts_with("esc") || group(&m, 1).eq_ignore_ascii_case("dark");
                    continue;
                }
            }
            if let Some(title) = l.strip_prefix("# ") {
                slides.push(Slide { cover: slides.is_empty(), part: !slides.is_empty(), ..Slide::called(&clean(title)) });
                noting = false;
                continue;
            }
            if let Some(m) = rx!(r"^#{2,4}\s+(.+)$").caps(l) {
                slides.push(Slide::called(&clean(group(&m, 1))));
                noting = false;
                continue;
            }
            let Some(s) = slides.last_mut() else {
                slides.push(Slide { cover: true, ..Slide::called(&clean(l)) });
                continue;
            };
            if let Some(m) = rx!(r"(?i)^(?:notas?|notes?|fala|narra[cç][aã]o)\s*:\s*(.*)$").caps(l) {
                s.note = format!("{} {}", s.note, clean(group(&m, 1))).trim().to_owned();
                noting = true;
                continue;
            }
            let bar = rx!(r"(?i)^(?:barra|bar)\s*:\s*(.+?)\s*[;|]\s*(?:R\$\s*)?(-?[\d.,]+)\s*(\S*)$").caps(l);
            if let Some((m, v)) = bar.as_ref().and_then(|m| Some((m, number(group(m, 2))?))) {
                s.bars.push((clean(group(m, 1)), v));
                s.unit = if l.contains("R$") { "R$".to_owned() } else { group(m, 3).to_owned() };
                noting = false;
                continue;
            }
            if let Some(m) = rx!(r"^>\s*(.+?)\s*\|\s*(.+)$").caps(l).filter(|m| group(m, 1).chars().count() <= 14) {
                s.numbers.push((clean(group(&m, 1)), clean(group(&m, 2))));
                noting = false;
                continue;
            }
            if l.starts_with('|') || l.contains('|') && !l.starts_with("- ") {
                if !rx!(r"^[|\s:-]+$").hit(l) {
                    s.table.push(l.trim_matches('|').split('|').map(clean).collect());
                }
                noting = false;
                continue;
            }
            if let Some(m) = rx!(r"^(?:[-*•]|\d+[.)])\s+(.+)$").caps(l) {
                s.items.push(clean(group(&m, 1)));
                noting = false;
            } else if noting {
                s.note = format!("{} {}", s.note, clean(l)).trim().to_owned();
            } else {
                s.lines.push(clean(l));
            }
        }
        slides.truncate(MOST);
        let name = slides.first().map(|s| s.title.clone()).unwrap_or_default();
        // The same name has always the same color.
        let accent = accent.unwrap_or_else(|| COLORS[plain(&name).bytes().fold(7_usize, |n, b| (n * 31 + usize::from(b)) % 9973) % COLORS.len()].to_owned());
        let of = |light: &'static str, night: &'static str| if dark { night } else { light };
        let back = of("FFFFFF", "14161B");
        let mut deep = accent.clone();
        while light(&deep) > 0.05 {
            deep = mix(&deep, "000000", 0.1);
        }
        let mut d = Deck { slides: Vec::new(), name, loud: until(&accent, back, 4.5), accent, back, ink: of("15171C", "F4F5F7"), soft: of("5B606B", "A7ACB8"), rule: of("D9DCE2", "343842"), panel: of("F1F3F6", "1E2129"), deep };
        for s in slides {
            let mut next = Some(s);
            for _ in 0..MOST {
                let Some(mut s) = next.take() else { break };
                next = d.arrange(&mut s);
                d.slides.push(s);
            }
        }
        d.slides.truncate(MOST);
        let soft = d.soft;
        for (i, s) in d.slides.iter_mut().enumerate().filter(|(_, s)| !s.cover && !s.part) {
            s.drawn.push(Item { what: What::Text { text: (i + 1).to_string(), strong: false, align: 2 }, role: "number", x: RIGHT - 160.0, y: 996.0, w: 160.0, h: 40.0, size: 24.0, ink: soft.to_owned(), fill: String::new() });
        }
        d
    }

    fn words(&self, text: &str, (x, y): (f64, f64), (w, h): (f64, f64), size: f64, strong: bool) -> Item {
        Item { what: What::Text { text: text.to_owned(), strong, align: 0 }, role: "", x, y, w, h, size, ink: self.ink.to_owned(), fill: String::new() }
    }

    /// Puts everything in its place. What does not fit comes back as another slide.
    fn arrange(&self, s: &mut Slide) -> Option<Slide> {
        s.back = self.back.to_owned();
        if s.cover || s.part {
            self.open(s);
            return None;
        }
        let (wide, body) = (RIGHT - LEFT, s.lines.join("\n"));
        let said = s.items.is_empty() && s.table.is_empty() && s.numbers.is_empty() && s.bars.is_empty();
        // One idea, said big.
        if said && !body.is_empty() && body.chars().count() < 190 {
            s.drawn.push(Item { role: "title", ink: self.loud.clone(), ..self.words(&s.title, (LEFT, TOP), (wide, 56.0), 36.0, true) });
            let z = fit(&body, (84.0, 48.0), true, 1560.0, 680.0);
            let h = tall(&body, z, true, 1560.0);
            s.drawn.push(self.words(&body, (LEFT, ((HIGH - h) / 2.0).max(200.0)), (1560.0, h), z, true));
            return None;
        }
        let size = fit(&s.title, (62.0, 42.0), true, wide, 170.0);
        let h = tall(&s.title, size, true, wide);
        s.drawn.push(Item { role: "title", ..self.words(&s.title, (LEFT, TOP), (wide, h), size, true) });
        let mut y = TOP + h + 28.0;
        if !said && !body.is_empty() {
            let z = fit(&body, (34.0, 26.0), false, wide, 170.0);
            let h = tall(&body, z, false, wide);
            s.drawn.push(Item { ink: self.soft.to_owned(), ..self.words(&body, (LEFT, y), (wide, h), z, false) });
            y += h + 20.0;
        }
        y = (y + 16.0).max(250.0);
        let room = 960.0 - y;
        if said {
            if !body.is_empty() {
                let z = fit(&body, (40.0, 28.0), false, wide, room);
                s.drawn.push(self.words(&body, (LEFT, y), (wide, room.min(tall(&body, z, false, wide))), z, false));
            }
            return None;
        }
        if !s.numbers.is_empty() {
            self.big(s, y, room, wide);
            return rest(s, 4, 0);
        }
        if !s.bars.is_empty() {
            let bars = s.bars[..s.bars.len().min(10)].to_vec();
            let (h, size) = (room.min(bars.len() as f64 * 170.0), if bars.len() < 6 { 38.0 } else { 32.0 });
            s.drawn.push(Item { what: What::Bars(bars, s.unit.clone()), fill: self.loud.clone(), ..self.words("", (LEFT, y), (wide, h), size, false) });
            return rest(s, 0, 10);
        }
        if !s.table.is_empty() {
            let rows = std::mem::take(&mut s.table);
            return self.grid(s, rows, true, y, room, wide);
        }
        let pair = |i: &String| rx!(r"^([^:]{2,34}):\s+(\S.*)$").caps(i).map(|m| vec![group(&m, 1).trim().to_owned(), upper(group(&m, 2).trim())]);
        if let Some(rows) = s.items.iter().map(pair).collect::<Option<Vec<_>>>().filter(|r| r.len() > 1) {
            return self.grid(s, rows, false, y, room, wide);
        }
        self.list(s, y, room, wide)
    }

    fn open(&self, s: &mut Slide) {
        s.back.clone_from(&self.deep);
        let bright = until(&mix(&self.accent, "FFFFFF", if light(&self.accent) < 0.06 { 0.25 } else { 0.0 }), "FFFFFF", 3.0);
        let paint = |what: What, x: f64, y: f64, w: f64, h: f64| Item { what, role: "", x, y, w, h, size: 0.0, ink: String::new(), fill: bright.clone() };
        s.drawn.push(if s.cover { paint(What::Round, 1270.0, -330.0, 1080.0, 1080.0) } else { paint(What::Box, 0.0, 0.0, 28.0, HIGH) });
        let (sub, wide) = (s.lines.join("\n"), if s.cover { 1240.0 } else { 1500.0 });
        let small = fit(&sub, (42.0, 28.0), false, 1300.0, 170.0);
        let below = if sub.is_empty() { 0.0 } else { tall(&sub, small, false, 1300.0) + 34.0 };
        let size = fit(&s.title, (if s.cover { 116.0 } else { 96.0 }, 56.0), true, wide, 560.0);
        let high = tall(&s.title, size, true, wide);
        let y = if s.cover { 950.0 - below - high } else { (HIGH - high - below) / 2.0 };
        s.drawn.push(Item { role: "title", ink: "FFFFFF".to_owned(), ..self.words(&s.title, (LEFT, y), (wide, high), size, true) });
        if !sub.is_empty() {
            s.drawn.push(Item { ink: mix("FFFFFF", &self.deep, 0.2), ..self.words(&sub, (LEFT, y + high + 34.0), (1300.0, below - 34.0), small, false) });
        }
    }

    fn big(&self, s: &mut Slide, y: f64, room: f64, wide: f64) {
        let l = &s.numbers[..s.numbers.len().min(4)];
        let each = (wide - (l.len() - 1) as f64 * 56.0) / l.len() as f64;
        let z = l.iter().map(|n| fit(&n.0, (150.0, 54.0), true, each, 190.0)).fold(150.0, f64::min);
        let top = y + ((room - 420.0) / 2.2).max(0.0);
        for (i, (n, what)) in l.iter().enumerate() {
            let (x, c) = (LEFT + i as f64 * (each + 56.0), fit(what, (36.0, 26.0), false, each, 230.0));
            s.drawn.push(Item { what: What::Box, ink: String::new(), fill: self.rule.to_owned(), ..self.words("", (x, top), (each, 4.0), 0.0, false) });
            s.drawn.push(Item { ink: self.loud.clone(), ..self.words(n, (x, top + 34.0), (each, z * LEADING), z, true) });
            s.drawn.push(self.words(what, (x, top + 34.0 + z * LEADING + 12.0), (each, tall(what, c, false, each)), c, false));
        }
    }

    fn list(&self, s: &mut Slide, y: f64, room: f64, wide: f64) -> Option<Slide> {
        let (mut z, mut n) = (54.0, s.items.len());
        let h = loop {
            let h: f64 = s.items[..n].iter().map(|i| tall(i, z, false, wide - 52.0) + z * 0.62).sum();
            if h <= room || z <= 32.0 && n < 2 {
                break h;
            }
            if z > 32.0 {
                z -= 2.0;
            } else {
                n -= 1;
                z = 34.0;
            }
        };
        let air = z * 0.62 + (z * 0.9).min((room * 0.9 - h).max(0.0) / n.max(1) as f64);
        let h = h + (air - z * 0.62) * n as f64;
        s.drawn.push(Item { what: What::List(s.items[..n].to_vec(), air), role: "body", fill: self.loud.clone(), ..self.words("", (LEFT, y), (wide, room.min(h)), z, false) });
        (n < s.items.len()).then(|| Slide { items: s.items[n..].to_vec(), ..Slide::called(&s.title) })
    }

    fn grid(&self, s: &mut Slide, rows: Vec<Vec<String>>, head: bool, y: f64, room: f64, wide: f64) -> Option<Slide> {
        let cols = rows.iter().map(|r| r.len().min(8)).max().unwrap_or(1);
        let all: Vec<Vec<String>> = rows.into_iter().map(|mut r| { r.resize(cols, String::new()); r }).collect();
        let strong = |y: usize, x: usize| head && y == 0 || !head && x == 0;
        let mut z = if head { 40.0 } else { 46.0 };
        let (w, mut h, fits) = loop {
            let need: Vec<f64> = (0..cols).map(|x| all.iter().enumerate().map(|(y, r)| (width(&r[x], z, strong(y, x)) * 1.03 + 44.0).min(wide * 0.62)).fold(0.0, f64::max)).collect();
            let sum: f64 = need.iter().sum();
            let first = need[0].min(wide * 0.34);
            let w: Vec<f64> = if head { need.iter().map(|n| n * wide / sum).collect() } else { vec![first, wide - first] };
            let h: Vec<f64> = all.iter().enumerate().map(|(y, r)| r.iter().enumerate().map(|(x, c)| tall(c, z, strong(y, x), w[x] - 36.0)).fold(0.0, f64::max) + z * 0.8).collect();
            let mut total = 0.0;
            let fits = h.iter().take_while(|h| { total += **h; total <= room }).count();
            if fits == all.len() || z <= 26.0 {
                break (w, h, fits);
            }
            z -= 2.0;
        };
        let fits = fits.max(if head { 2 } else { 1 }).min(all.len());
        h.truncate(fits);
        let used: f64 = h.iter().sum();
        if fits == all.len() && used < room * 0.92 {
            let more = (z * 1.7).min((room * 0.92 - used) / fits as f64);
            h.iter_mut().for_each(|h| *h += more);
        }
        let used = h.iter().sum();
        let left = all[fits..].to_vec();
        let mut more = Slide { items: if head { s.items.clone() } else { left.iter().map(|r| format!("{}: {}", r[0], r[1])).collect() }, ..Slide::called(&s.title) };
        if head && !left.is_empty() {
            more.table = [vec![all[0].clone()], left].concat();
        }
        s.drawn.push(Item { what: What::Grid { rows: all[..fits].to_vec(), head, wide: w, high: h }, role: if head { "head" } else { "pairs" }, fill: self.rule.to_owned(), ..self.words("", (LEFT, y), (wide, used), z, false) });
        (!more.items.is_empty() || !more.table.is_empty()).then_some(more)
    }
}

/// A slide that mixes kinds is told in more than one.
fn rest(s: &Slide, numbers: usize, bars: usize) -> Option<Slide> {
    let r = Slide { numbers: s.numbers.get(numbers..).unwrap_or_default().to_vec(), bars: s.bars.get(bars..).unwrap_or_default().to_vec(), unit: s.unit.clone(), table: s.table.clone(), items: s.items.clone(), ..Slide::called(&s.title) };
    (!r.numbers.is_empty() || !r.bars.is_empty() || !r.table.is_empty() || !r.items.is_empty()).then_some(r)
}

// ---- the file

const NS: &str = " xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\" xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\"";
const KIND: &str = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
const TREE: &str = "<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>";
/// The letters have a line of 1.15 of their size, and here each one has 1.24.
const SPACING: &str = "<a:lnSpc><a:spcPct val=\"108000\"/></a:lnSpc><a:spcBef><a:spcPts val=\"0\"/></a:spcBef>";
const BODY: &str = "<a:bodyPr wrap=\"square\" lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\" anchor=\"t\"><a:noAutofit/></a:bodyPr><a:lstStyle/>";
const MAP: &str = "<p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\" accent1=\"accent1\" accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\" accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/>";
const OVER: &str = "<p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>";
/// Every system has it, or one with the very same widths.
const FACE: &str = "Arial";

/// The measure of the file, from the one of the sheet.
fn e(px: f64) -> i64 {
    (px * 6350.0).round_ties_even() as i64
}

/// The size of the letters, in hundredths of a point.
fn points(size: f64) -> i64 {
    (size * 50.0).round_ties_even() as i64
}

fn safe(s: &str) -> String {
    let s: String = s.chars().filter(|c| *c >= ' ' && !matches!(c, '\u{fffe}' | '\u{ffff}')).collect();
    s.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;").replace('"', "&quot;")
}

fn solid(hex: &str) -> String {
    format!("<a:solidFill><a:srgbClr val=\"{hex}\"/></a:solidFill>")
}

fn run(s: &str, size: f64, strong: bool, ink: &str) -> String {
    if s.is_empty() {
        return format!("<a:endParaRPr lang=\"pt-BR\" sz=\"{}\"/>", points(size));
    }
    format!("<a:r><a:rPr lang=\"pt-BR\" sz=\"{}\"{} dirty=\"0\">{}<a:latin typeface=\"{}\"/></a:rPr><a:t>{}</a:t></a:r>", points(size), if strong { " b=\"1\"" } else { "" }, solid(ink), if strong { "+mj-lt" } else { "+mn-lt" }, safe(s))
}

fn place(x: f64, y: f64, w: f64, h: f64) -> String {
    format!("<a:off x=\"{}\" y=\"{}\"/><a:ext cx=\"{}\" cy=\"{}\"/>", e(x), e(y), e(w), e(h))
}

fn at(i: &Item) -> String {
    place(i.x, i.y, i.w, i.h)
}

fn form(id: usize, name: &str, holds: &str, i: &Item, shape: &str, text: Option<&str>) -> String {
    let fill = if i.fill.is_empty() || text.is_some() { "<a:noFill/>".to_owned() } else { solid(&i.fill) };
    let own = if holds.is_empty() && text.is_some() { " txBox=\"1\"" } else { "" };
    let text = text.unwrap_or("<a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"pt-BR\"/></a:p>");
    format!("<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name} {id}\"/><p:cNvSpPr{own}/><p:nvPr>{holds}</p:nvPr></p:nvSpPr><p:spPr><a:xfrm>{}</a:xfrm><a:prstGeom prst=\"{shape}\"><a:avLst/></a:prstGeom>{fill}<a:ln><a:noFill/></a:ln></p:spPr><p:txBody>{text}</p:txBody></p:sp>", at(i))
}

/// A number as it is said: "R$ 1.234", "12,5%", "30 km".
fn said(v: f64, unit: &str) -> String {
    let n = crate::tools::written(if v.abs() >= 1000.0 || v == v.round() { v.round() } else { (v * 100.0).round() / 100.0 });
    match unit {
        "R$" => format!("R$ {n}"),
        "%" => format!("{n}%"),
        "" => n,
        unit => format!("{n} {unit}"),
    }
}

fn table(id: usize, i: &Item, (rows, head, wide, high): (&[Vec<String>], bool, &[f64], &[f64]), loud: &str) -> String {
    let mut t = format!("<p:graphicFrame><p:nvGraphicFramePr><p:cNvPr id=\"{id}\" name=\"Tabela {id}\"/><p:cNvGraphicFramePr><a:graphicFrameLocks noGrp=\"1\"/></p:cNvGraphicFramePr><p:nvPr/></p:nvGraphicFramePr><p:xfrm>{}</p:xfrm><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/table\"><a:tbl><a:tblPr {}=\"1\"/><a:tblGrid>", at(i), if head { "firstRow" } else { "firstCol" });
    t.extend(wide.iter().map(|w| format!("<a:gridCol w=\"{}\"/>", e(*w))));
    t += "</a:tblGrid>";
    for (y, r) in rows.iter().enumerate() {
        let _ = write!(t, "<a:tr h=\"{}\">", e(high[y]));
        for (x, c) in r.iter().enumerate() {
            let (top, strong) = (head && y == 0, head && y == 0 || !head && x == 0);
            let none: String = ["L", "R", "T"].iter().map(|s| format!("<a:ln{s} w=\"0\"><a:noFill/></a:ln{s}>")).collect();
            let line = format!("<a:lnB w=\"{}\">{}</a:lnB>", if top { 19_050 } else { 9525 }, solid(if top { loud } else { &i.fill }));
            let _ = write!(t, "<a:tc><a:txBody><a:bodyPr/><a:lstStyle/><a:p><a:pPr>{SPACING}</a:pPr>{}</a:p></a:txBody><a:tcPr marL=\"0\" marR=\"{}\" marT=\"0\" marB=\"0\" anchor=\"ctr\">{none}{line}<a:noFill/></a:tcPr></a:tc>", run(c, i.size, strong, if strong { loud } else { &i.ink }), e(36.0));
        }
        t += "</a:tr>";
    }
    t + "</a:tbl></a:graphicData></a:graphic></p:graphicFrame>"
}

fn chart(i: &Item, bars: &[(String, f64)], unit: &str) -> String {
    let n = bars.len();
    let form = match unit {
        "R$" => "\"R$\" #,##0".to_owned(),
        "%" => "0.##\"%\"".to_owned(),
        "" => "#,##0.##".to_owned(),
        unit => format!("#,##0.## \"{}\"", unit.replace('"', "")),
    };
    let words = format!("<c:txPr><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz=\"{}\">{}</a:defRPr></a:pPr><a:endParaRPr lang=\"pt-BR\"/></a:p></c:txPr>", points(i.size), solid(&i.ink));
    let point = |k: usize, v: &str| format!("<c:pt idx=\"{k}\"><c:v>{v}</c:v></c:pt>");
    let names: String = bars.iter().enumerate().map(|(k, b)| point(k, &safe(&b.0))).collect();
    let sizes: String = bars.iter().enumerate().map(|(k, b)| point(k, &b.1.to_string())).collect();
    let least = if bars.iter().all(|b| b.1 >= 0.0) { "<c:min val=\"0\"/>" } else { "" };
    let quiet = "<c:majorTickMark val=\"none\"/><c:minorTickMark val=\"none\"/>";
    format!(
        "<c:chartSpace xmlns:c=\"http://schemas.openxmlformats.org/drawingml/2006/chart\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><c:roundedCorners val=\"0\"/><c:chart><c:autoTitleDeleted val=\"1\"/><c:plotArea><c:layout/><c:barChart><c:barDir val=\"bar\"/><c:grouping val=\"clustered\"/><c:varyColors val=\"0\"/><c:ser><c:idx val=\"0\"/><c:order val=\"0\"/><c:tx><c:strRef><c:f>Planilha!$B$1</c:f><c:strCache><c:ptCount val=\"1\"/><c:pt idx=\"0\"><c:v>Valor</c:v></c:pt></c:strCache></c:strRef></c:tx><c:spPr>{}</c:spPr><c:invertIfNegative val=\"0\"/><c:dLbls><c:numFmt formatCode=\"{}\" sourceLinked=\"0\"/><c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>{words}<c:dLblPos val=\"outEnd\"/><c:showLegendKey val=\"0\"/><c:showVal val=\"1\"/><c:showCatName val=\"0\"/><c:showSerName val=\"0\"/><c:showPercent val=\"0\"/><c:showBubbleSize val=\"0\"/></c:dLbls><c:cat><c:strRef><c:f>Planilha!$A$2:$A${2}</c:f><c:strCache><c:ptCount val=\"{n}\"/>{names}</c:strCache></c:strRef></c:cat><c:val><c:numRef><c:f>Planilha!$B$2:$B${2}</c:f><c:numCache><c:formatCode>General</c:formatCode><c:ptCount val=\"{n}\"/>{sizes}</c:numCache></c:numRef></c:val></c:ser><c:gapWidth val=\"66\"/><c:axId val=\"111\"/><c:axId val=\"222\"/></c:barChart><c:catAx><c:axId val=\"111\"/><c:scaling><c:orientation val=\"maxMin\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"l\"/><c:numFmt formatCode=\"General\" sourceLinked=\"0\"/>{quiet}<c:tickLblPos val=\"low\"/><c:spPr><a:ln><a:noFill/></a:ln></c:spPr>{words}<c:crossAx val=\"222\"/><c:crosses val=\"autoZero\"/></c:catAx><c:valAx><c:axId val=\"222\"/><c:scaling><c:orientation val=\"minMax\"/>{least}</c:scaling><c:delete val=\"1\"/><c:axPos val=\"t\"/><c:numFmt formatCode=\"General\" sourceLinked=\"0\"/>{quiet}<c:tickLblPos val=\"nextTo\"/><c:crossAx val=\"111\"/><c:crosses val=\"autoZero\"/></c:valAx></c:plotArea><c:plotVisOnly val=\"1\"/></c:chart><c:externalData r:id=\"rId1\"><c:autoUpdate val=\"0\"/></c:externalData></c:chartSpace>",
        solid(&i.fill),
        safe(&form),
        n + 1
    )
}

/// A piece of the file: its name, and what is in it.
pub type Piece = (String, Vec<u8>);

struct Pieces {
    all: Vec<Piece>,
    types: String,
}

const DECK: &str = "application/vnd.openxmlformats-officedocument.presentationml.";

impl Pieces {
    /// `kind`: what it is, for the list of what is in the file. Empty when nobody has to be told.
    fn put(&mut self, name: &str, kind: &str, text: &str) {
        if !kind.is_empty() {
            let _ = write!(self.types, "<Override PartName=\"/{name}\" ContentType=\"{kind}+xml\"/>");
        }
        self.all.push((name.to_owned(), format!("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>{text}").into_bytes()));
    }

    fn links(&mut self, of: &str, l: &[(usize, &str, String)]) {
        let (folder, name) = of.rsplit_once('/').map_or((String::new(), of), |(f, n)| (format!("{f}/"), n));
        let l: String = l.iter().map(|(n, kind, to)| format!("<Relationship Id=\"rId{n}\" Type=\"{}\" Target=\"{to}\"/>", if kind.contains("//") { (*kind).to_owned() } else { format!("{KIND}{kind}") })).collect();
        self.put(&format!("{folder}_rels/{name}.rels"), "", &format!("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">{l}</Relationships>"));
    }
}

/// The square of the slide, on the page of the notes.
fn square(place: &str) -> String {
    format!("<p:sp><p:nvSpPr><p:cNvPr id=\"2\" name=\"Slide\"/><p:cNvSpPr><a:spLocks noGrp=\"1\" noRot=\"1\" noChangeAspect=\"1\"/></p:cNvSpPr><p:nvPr><p:ph type=\"sldImg\"/></p:nvPr></p:nvSpPr>{place}</p:sp>")
}

fn notes(place: &str, text: &str) -> String {
    format!("<p:sp><p:nvSpPr><p:cNvPr id=\"3\" name=\"Notas\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph type=\"body\" idx=\"1\"/></p:nvPr></p:nvSpPr>{place}<p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:r><a:rPr lang=\"pt-BR\"/><a:t>{}</a:t></a:r></a:p></p:txBody></p:sp>", safe(text))
}

impl Deck {
    /// The pieces of the .pptx. `sheet` makes a spreadsheet out of text: the numbers of a chart are kept in one.
    pub fn pieces(&self, sheet: &dyn Fn(&str) -> Vec<u8>) -> Vec<Piece> {
        let mut p = Pieces { all: Vec::new(), types: "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"xlsx\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet\"/>".to_owned() };
        let speaks = self.slides.iter().any(|s| !s.note.is_empty());
        let (mut list, mut links, mut charts) = (String::new(), vec![(1, "slideMaster", "slideMasters/slideMaster1.xml".to_owned())], 0);
        if speaks {
            links.push((2, "notesMaster", "notesMasters/notesMaster1.xml".to_owned()));
        }
        for (n, s) in self.slides.iter().enumerate().map(|(n, s)| (n + 1, s)) {
            let mut b = format!("<p:sld{NS}><p:cSld><p:bg><p:bgPr>{}<a:effectLst/></p:bgPr></p:bg><p:spTree>{TREE}", solid(&s.back));
            let mut own = vec![(1, "slideLayout", "../slideLayouts/slideLayout1.xml".to_owned())];
            for (id, i) in s.drawn.iter().enumerate().map(|(k, i)| (k + 2, i)) {
                b += &match &i.what {
                    What::Box => form(id, "Forma", "", i, "rect", None),
                    What::Round => form(id, "Forma", "", i, "ellipse", None),
                    What::Text { text, strong, align } => {
                        let side = if *align == 2 { " algn=\"r\"" } else { "" };
                        let line = |l: &str| if i.role == "number" { format!("<a:fld id=\"{{B6F15528-21DE-4FAA-801E-634DDDAF4B2B}}\" type=\"slidenum\"><a:rPr lang=\"pt-BR\" sz=\"{}\">{}</a:rPr><a:t>{l}</a:t></a:fld>", points(i.size), solid(&i.ink)) } else { run(l, i.size, *strong, &i.ink) };
                        let all: String = text.split('\n').map(|l| format!("<a:p><a:pPr{side}>{SPACING}</a:pPr>{}</a:p>", line(l))).collect();
                        let title = i.role == "title";
                        form(id, if title { "Título" } else { "Texto" }, if title { "<p:ph type=\"title\"/>" } else { "" }, i, "rect", Some(&format!("{BODY}{all}")))
                    }
                    What::List(l, air) => {
                        let one = |l: &String| format!("<a:p><a:pPr marL=\"{0}\" indent=\"-{0}\">{SPACING}<a:spcAft><a:spcPts val=\"{1}\"/></a:spcAft><a:buClr><a:srgbClr val=\"{2}\"/></a:buClr><a:buFont typeface=\"Arial\"/><a:buChar char=\"&#8226;\"/></a:pPr>{3}</a:p>", e(52.0), points(*air), i.fill, run(l, i.size, false, &i.ink));
                        form(id, "Lista", "<p:ph type=\"body\" idx=\"1\"/>", i, "rect", Some(&format!("{BODY}{}", l.iter().map(one).collect::<String>())))
                    }
                    What::Grid { rows, head, wide, high } => table(id, i, (rows, *head, wide, high), &self.loud),
                    What::Bars(bars, unit) => {
                        charts += 1;
                        let name = format!("ppt/charts/chart{charts}.xml");
                        p.put(&name, "application/vnd.openxmlformats-officedocument.drawingml.chart", &chart(i, bars, unit));
                        p.links(&name, &[(1, "package", format!("../embeddings/dados{charts}.xlsx"))]);
                        let data: String = bars.iter().map(|(n, v)| format!("\n{};{}", n.replace([';', '"'], ","), v.to_string().replace('.', ","))).collect();
                        p.all.push((format!("ppt/embeddings/dados{charts}.xlsx"), sheet(&format!("Item;Valor{data}"))));
                        let rel = own.len() + 1;
                        own.push((rel, "chart", format!("../charts/chart{charts}.xml")));
                        let told: Vec<String> = bars.iter().map(|(n, v)| format!("{n} {}", said(*v, unit))).collect();
                        format!("<p:graphicFrame><p:nvGraphicFramePr><p:cNvPr id=\"{id}\" name=\"Gráfico {id}\" descr=\"{}\"/><p:cNvGraphicFramePr/><p:nvPr/></p:nvGraphicFramePr><p:xfrm>{}</p:xfrm><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/chart\"><c:chart xmlns:c=\"http://schemas.openxmlformats.org/drawingml/2006/chart\" r:id=\"rId{rel}\"/></a:graphicData></a:graphic></p:graphicFrame>", safe(&told.join(", ")), at(i))
                    }
                };
            }
            b += &format!("</p:spTree></p:cSld>{OVER}<p:transition spd=\"med\"><p:fade/></p:transition></p:sld>");
            let name = format!("ppt/slides/slide{n}.xml");
            p.put(&name, &format!("{DECK}slide"), &b);
            if !s.note.is_empty() {
                let page = format!("ppt/notesSlides/notesSlide{n}.xml");
                own.push((own.len() + 1, "notesSlide", format!("../notesSlides/notesSlide{n}.xml")));
                p.put(&page, &format!("{DECK}notesSlide"), &format!("<p:notes{NS}><p:cSld><p:spTree>{TREE}{}{}</p:spTree></p:cSld>{OVER}</p:notes>", square("<p:spPr/>"), notes("<p:spPr/>", &s.note)));
                p.links(&page, &[(1, "notesMaster", "../notesMasters/notesMaster1.xml".to_owned()), (2, "slide", format!("../slides/slide{n}.xml"))]);
            }
            p.links(&name, &own);
            links.push((n + 9, "slide", format!("slides/slide{n}.xml")));
            let _ = write!(list, "<p:sldId id=\"{}\" r:id=\"rId{}\"/>", 255 + n, n + 9);
        }
        self.masters(&mut p, speaks);
        let voice = if speaks { "<p:notesMasterIdLst><p:notesMasterId r:id=\"rId2\"/></p:notesMasterIdLst>" } else { "" };
        p.put("ppt/presentation.xml", &format!("{DECK}presentation.main"), &format!("<p:presentation{NS}><p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst>{voice}<p:sldIdLst>{list}</p:sldIdLst><p:sldSz cx=\"12192000\" cy=\"6858000\"/><p:notesSz cx=\"6858000\" cy=\"9144000\"/></p:presentation>"));
        p.links("ppt/presentation.xml", &links);
        p.put("docProps/core.xml", "application/vnd.openxmlformats-package.core-properties", &format!("<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:title>{}</dc:title></cp:coreProperties>", safe(&self.name)));
        p.links("", &[(1, "officeDocument", "ppt/presentation.xml".to_owned()), (2, "http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties", "docProps/core.xml".to_owned())]);
        let types = std::mem::take(&mut p.types) + "</Types>";
        p.put("[Content_Types].xml", "", &types);
        // Whoever opens it looks for this one first.
        p.all.rotate_right(1);
        p.all
    }

    fn masters(&self, p: &mut Pieces, speaks: bool) {
        let hold = |id: u8, kind: &str, name: &str, y: f64, h: f64| format!("<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph type={kind}/></p:nvPr></p:nvSpPr><p:spPr><a:xfrm>{}</a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr><p:txBody><a:bodyPr lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\"/><a:lstStyle/><a:p><a:r><a:rPr lang=\"pt-BR\"/><a:t>{name}</a:t></a:r></a:p></p:txBody></p:sp>", place(LEFT, y, 1680.0, h));
        let holders = hold(2, "\"title\"", "Título", TOP, 120.0) + &hold(3, "\"body\" idx=\"1\"", "Texto", 260.0, 700.0);
        let level = |more: &str, size: u32, face: &str| format!("<a:lvl1pPr{more} algn=\"l\"><a:lnSpc><a:spcPct val=\"108000\"/></a:lnSpc><a:buNone/><a:defRPr sz=\"{size}\"><a:solidFill><a:schemeClr val=\"tx1\"/></a:solidFill><a:latin typeface=\"{face}\"/></a:defRPr></a:lvl1pPr>");
        let styles = format!("<p:txStyles><p:titleStyle>{}</p:titleStyle><p:bodyStyle>{}</p:bodyStyle><p:otherStyle><a:lvl1pPr><a:defRPr sz=\"1800\"/></a:lvl1pPr></p:otherStyle></p:txStyles>", level("", 3100, "+mj-lt"), level(" marL=\"0\" indent=\"0\"", 2000, "+mn-lt"));
        let ground = |hex: &str| format!("<p:bg><p:bgPr>{}<a:effectLst/></p:bgPr></p:bg>", solid(hex));
        let (master, layout, voice) = ("ppt/slideMasters/slideMaster1.xml", "ppt/slideLayouts/slideLayout1.xml", "ppt/notesMasters/notesMaster1.xml");
        p.put(master, &format!("{DECK}slideMaster"), &format!("<p:sldMaster{NS}><p:cSld>{}<p:spTree>{TREE}{holders}</p:spTree></p:cSld>{MAP}<p:sldLayoutIdLst><p:sldLayoutId id=\"2147483649\" r:id=\"rId1\"/></p:sldLayoutIdLst>{styles}</p:sldMaster>", ground(self.back)));
        p.links(master, &[(1, "slideLayout", "../slideLayouts/slideLayout1.xml".to_owned()), (2, "theme", "../theme/theme1.xml".to_owned())]);
        p.put(layout, &format!("{DECK}slideLayout"), &format!("<p:sldLayout{NS} type=\"obj\" preserve=\"1\"><p:cSld name=\"Título e texto\"><p:spTree>{TREE}{holders}</p:spTree></p:cSld>{OVER}</p:sldLayout>"));
        p.links(layout, &[(1, "slideMaster", "../slideMasters/slideMaster1.xml".to_owned())]);
        const THEME: &str = "application/vnd.openxmlformats-officedocument.theme";
        p.put("ppt/theme/theme1.xml", THEME, &self.theme());
        if speaks {
            p.put("ppt/theme/theme2.xml", THEME, &self.theme());
            let put = |place: &str| format!("<p:spPr><a:xfrm>{place}</a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr>");
            let (square, notes) = (square(&put("<a:off x=\"685800\" y=\"1143000\"/><a:ext cx=\"5486400\" cy=\"3086100\"/>")), notes(&put("<a:off x=\"685800\" y=\"4400550\"/><a:ext cx=\"5486400\" cy=\"3600450\"/>"), "Notas"));
            p.put(voice, &format!("{DECK}notesMaster"), &format!("<p:notesMaster{NS}><p:cSld>{}<p:spTree>{TREE}{square}{notes}</p:spTree></p:cSld>{MAP}</p:notesMaster>", ground("FFFFFF")));
            p.links(voice, &[(1, "theme", "../theme/theme2.xml".to_owned())]);
        }
    }

    fn theme(&self) -> String {
        let color = |n: &str, hex: &str| format!("<a:{n}><a:srgbClr val=\"{hex}\"/></a:{n}>");
        let mut l = [("dk1", self.ink), ("lt1", self.back), ("dk2", self.soft), ("lt2", self.panel), ("accent1", self.loud.as_str())].map(|(n, h)| color(n, h)).concat();
        for (i, c) in COLORS[..5].iter().enumerate() {
            l += &color(&format!("accent{}", i + 2), &until(c, self.back, 3.0));
        }
        l += &(color("hlink", &self.loud) + &color("folHlink", self.soft));
        let (fill, none) = ("<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>", "<a:effectStyle><a:effectLst/></a:effectStyle>".repeat(3));
        let (fills, lines) = (fill.repeat(3), format!("<a:ln w=\"9525\">{fill}</a:ln>").repeat(3));
        let face = format!("<a:latin typeface=\"{FACE}\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/>");
        format!("<a:theme xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" name=\"Box Box\"><a:themeElements><a:clrScheme name=\"Box Box\">{l}</a:clrScheme><a:fontScheme name=\"Box Box\"><a:majorFont>{face}</a:majorFont><a:minorFont>{face}</a:minorFont></a:fontScheme><a:fmtScheme name=\"Box Box\"><a:fillStyleLst>{fills}</a:fillStyleLst><a:lnStyleLst>{lines}</a:lnStyleLst><a:effectStyleLst>{none}</a:effectStyleLst><a:bgFillStyleLst>{fills}</a:bgFillStyleLst></a:fmtScheme></a:themeElements></a:theme>")
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    const ALL: &str = "cor: #1D4ED8\ntema: escuro\n# Horta da vila\nO que plantar em cada mês\nnota: Boa tarde.\nVamos começar.\n## Quanto custa\n> 42% | menos água\n> R$ 80 | por mês\n- Sobra\n## Quem faz\n- Ana: rega de manhã\n- Leo: colhe aos sábados\n## Colheita\nbarra: Tomate; 12 kg\nbarra: Alface; 7,5 kg\n## Preços\n| O quê | Quanto |\n|---|---|\n| Adubo | R$ 30 |\n# Depois\n## Uma ideia\nPlantar é cuidar todo dia.\n## Lista\n- um item\n- outro item";

    #[test]
    fn each_line_is_what_it_says() {
        let d = Deck::read(ALL);
        let kinds: Vec<String> = d.slides.iter().map(|s| format!("{}: {}", s.title, s.drawn.iter().map(|i| match &i.what {
            What::Box => "caixa",
            What::Round => "bola",
            What::Text { .. } => "texto",
            What::List(..) => "lista",
            What::Grid { .. } => "tabela",
            What::Bars(..) => "barras",
        }).collect::<Vec<_>>().join(" "))).collect();
        assert_eq!(kinds, ["Horta da vila: bola texto texto", "Quanto custa: texto caixa texto texto caixa texto texto texto", "Quanto custa: texto lista texto", "Quem faz: texto tabela texto", "Colheita: texto barras texto", "Preços: texto tabela texto", "Depois: caixa texto", "Uma ideia: texto texto texto", "Lista: texto lista texto"]);
        assert_eq!((d.slides[0].note.as_str(), d.name.as_str(), d.back), ("Boa tarde. Vamos começar.", "Horta da vila", "14161B"));
        assert_eq!((number("1.234,5"), number("2.5"), number("1.234"), number("x")), (Some(1234.5), Some(2.5), Some(1234.0), None));
    }

    /// Nothing leaves the sheet nor goes over what is below, whatever the size of the text is, and no word is lost.
    #[test]
    fn everything_fits_and_can_be_read() {
        let many: String = (1..=60).map(|i| format!("- item {i} com bastante coisa escrita para ocupar mais de uma linha do slide, como sempre acontece\n")).collect();
        let rows: String = (1..=50).map(|i| format!("| linha {i} | {} |\n", "texto comprido ".repeat(i % 9))).collect();
        let long = format!("cor: FFFF00\n# {}\n## Lista\n{many}## Tabela\n| a | b |\n{rows}## Pares\n{}", "Título enorme ".repeat(12), (1..=40).map(|i| format!("- Nome {i}: explicação {i}\n")).collect::<String>());
        for text in [ALL, &long, "", "só uma linha", "## a\n- b", "# \n## \n|\n>|\nbarra: ; x", &format!("## x\n{}", "palavra".repeat(900))] {
            let d = Deck::read(text);
            assert!(d.slides.len() <= MOST);
            for s in &d.slides {
                for i in &s.drawn {
                    let ink = if i.ink.is_empty() { 9.0 } else { contrast(&i.ink, &s.back) };
                    assert!(matches!(i.what, What::Box | What::Round) || i.x >= 0.0 && i.x + i.w <= 1920.0 && i.y >= 0.0 && ink >= 3.0, "{}: {i:?}", s.title);
                    assert!(matches!(i.what, What::Round | What::Text { .. }) || i.y + i.h <= HIGH, "{}: {i:?}", s.title);
                }
            }
        }
        let d = Deck::read(&long);
        let said = format!("{:?}", d.slides);
        assert!((1..=60).all(|i| said.contains(&format!("item {i} com"))) && (1..=50).all(|i| said.contains(&format!("\"linha {i}\""))) && (1..=30).all(|i| said.contains(&format!("\"Nome {i}\""))));
    }

    #[test]
    fn the_file_is_whole() {
        let d = Deck::read(&ALL.replace("Horta", "Horta & <cia>"));
        let l = d.pieces(&|s| s.as_bytes().to_vec());
        let text = |n: &str| l.iter().find(|p| p.0 == n).map(|p| String::from_utf8_lossy(&p.1).into_owned()).unwrap_or_default();
        assert!(l[0].0 == "[Content_Types].xml" && text("ppt/embeddings/dados1.xlsx") == "Item;Valor\nTomate;12\nAlface;7,5");
        assert!(text("ppt/slides/slide1.xml").contains("Horta &amp; &lt;cia&gt; da vila") && text("ppt/slides/slide5.xml").contains("Tomate 12 kg, Alface 7,5 kg"));
        // Every piece that is spoken of is there, each one is told once, and the marks close.
        for (name, body) in l.iter().filter(|p| !p.0.ends_with(".xlsx")) {
            let body = String::from_utf8_lossy(body);
            let mut open = Vec::new();
            for tag in body.split('<').skip(2).filter_map(|t| t.split_once('>')).map(|t| t.0) {
                if let Some(n) = tag.strip_prefix('/') {
                    assert_eq!(open.pop(), Some(n), "{name}");
                } else if !tag.ends_with('/') {
                    open.push(tag.split(' ').next().unwrap_or(tag));
                }
            }
            assert!(open.is_empty(), "{name}: {open:?}");
            if let Some((folder, _)) = name.split_once("_rels/") {
                for to in body.split("Target=\"").skip(1).filter_map(|t| t.split('"').next()) {
                    let whole = to.strip_prefix("../").map_or_else(|| format!("{folder}{to}"), |t| format!("ppt/{t}"));
                    assert!(l.iter().any(|p| p.0 == whole), "{name}: {whole}");
                }
            }
        }
        for part in text("[Content_Types].xml").split("PartName=\"/").skip(1).filter_map(|t| t.split('"').next()) {
            assert_eq!(l.iter().filter(|p| p.0 == part).count(), 1, "{part}");
        }
        let ids: Vec<String> = text("ppt/presentation.xml").split("<p:sldId id=\"").skip(1).map(|t| t[..3].to_owned()).collect();
        assert_eq!((ids.len(), ids.first().map(String::as_str)), (9, Some("256")));
    }
}
