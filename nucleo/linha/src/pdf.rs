//! What is written in a PDF: `Papers.Pdf` of src/Papers.cs, with the same limits. There Windows draws each page and reads the letters
//! of the picture; here the letters are taken from the file itself, which is exact and works in any system, but a page that is only a
//! picture has none, and that is said. A file comes from anybody: nothing in it is run, and its size, its depth and its work are limited.
use crate::picture::loose;
use crate::web::western;
use std::collections::{HashMap, HashSet};
use std::rc::Rc;

/// How big a file may be, and how many pages are read.
pub const BIGGEST: u64 = 40 << 20;
pub const PAGES: usize = 30;
/// How much one piece may have when it is opened, how much all of them, and how many things are done in all the pages.
const PIECE: usize = 16 << 20;
const WHOLE: usize = 96 << 20;
const WORK: usize = 4_000_000;
const DEEP: usize = 40;

const ODD: &str = "Não consegui entender este PDF.";
const LOCKED: &str = "Este PDF está protegido, e eu ainda não leio um assim. Abra ele e salve uma cópia sem proteção.";
const DRAWN: &str = "Este PDF não tem texto escrito: as páginas são imagens, e ler as letras de uma imagem eu ainda não sei por aqui.";
const PICTURE: &str = "(esta página é uma imagem, e eu não li)";

#[derive(Debug, Clone, PartialEq)]
enum Thing {
    Null,
    Number(f64),
    Name(String),
    Text(Vec<u8>),
    List(Vec<Thing>),
    Map(HashMap<String, Thing>),
    /// Another thing of the file, by its number.
    At(u32),
    /// What to do, inside a page. Outside of one, a word that is of the file itself.
    Order(String),
}

impl Thing {
    fn number(&self) -> Option<f64> {
        if let Thing::Number(n) = self { Some(*n) } else { None }
    }

    fn name(&self) -> &str {
        if let Thing::Name(n) = self { n } else { "" }
    }

    fn list(&self) -> &[Thing] {
        if let Thing::List(l) = self { l } else { &[] }
    }

    fn get(&self, name: &str) -> &Thing {
        const NONE: &Thing = &Thing::Null;
        if let Thing::Map(m) = self { m.get(name).unwrap_or(NONE) } else { NONE }
    }
}

fn blank(b: u8) -> bool {
    matches!(b, 0 | 9 | 10 | 12 | 13 | 32)
}

fn mark(b: u8) -> bool {
    b"()<>[]{}/%".contains(&b)
}

struct Reader<'a> {
    b: &'a [u8],
    at: usize,
    /// "3 0 R" is another thing only in the file, and never in a page.
    points: bool,
}

impl Reader<'_> {
    fn skip(&mut self) {
        while let Some(b) = self.b.get(self.at) {
            if *b == b'%' {
                while self.b.get(self.at).is_some_and(|b| !matches!(b, 10 | 13)) {
                    self.at += 1;
                }
            } else if blank(*b) {
                self.at += 1;
            } else {
                break;
            }
        }
    }

    fn word(&mut self) -> &[u8] {
        let from = self.at;
        while self.b.get(self.at).is_some_and(|b| !blank(*b) && !mark(*b)) {
            self.at += 1;
        }
        &self.b[from..self.at]
    }

    fn next(&mut self, deep: usize) -> Option<Thing> {
        self.skip();
        let first = *self.b.get(self.at)?;
        if deep > DEEP {
            return None;
        }
        match first {
            b'/' => {
                self.at += 1;
                Some(Thing::Name(named(self.word())))
            }
            b'(' => Some(Thing::Text(self.text())),
            b'<' if self.b.get(self.at + 1) == Some(&b'<') => {
                self.at += 2;
                let mut m = HashMap::new();
                loop {
                    self.skip();
                    if self.b.get(self.at..)?.starts_with(b">>") {
                        self.at += 2;
                        return Some(Thing::Map(m));
                    }
                    match self.next(deep + 1)? {
                        Thing::Name(name) => {
                            let v = self.next(deep + 1)?;
                            m.insert(name, v);
                        }
                        // Broken here: what came before is still worth something.
                        _ => return Some(Thing::Map(m)),
                    }
                }
            }
            b'<' => {
                let end = self.b[self.at..].iter().position(|b| *b == b'>')?;
                let hex = unhex(&self.b[self.at + 1..self.at + end]);
                self.at += end + 1;
                Some(Thing::Text(hex))
            }
            b'[' => {
                self.at += 1;
                let mut l = Vec::new();
                loop {
                    self.skip();
                    if *self.b.get(self.at)? == b']' {
                        self.at += 1;
                        return Some(Thing::List(l));
                    }
                    l.push(self.next(deep + 1)?);
                }
            }
            b if mark(b) => {
                self.at += 1;
                Some(Thing::Order(char::from(b).to_string()))
            }
            _ => {
                let word = String::from_utf8_lossy(self.word()).into_owned();
                let Some(n) = number(&word) else {
                    return Some(if word == "null" { Thing::Null } else { Thing::Order(word) });
                };
                Some(self.reference(&word).map_or(Thing::Number(n), Thing::At))
            }
        }
    }

    /// The number was read already: is " 0 R" after it?
    fn reference(&mut self, word: &str) -> Option<u32> {
        let id = word.parse().ok().filter(|_| self.points)?;
        let from = self.at;
        self.skip();
        let age = self.word().iter().all(u8::is_ascii_digit) && self.at > from;
        self.skip();
        if age && self.word() == b"R" {
            return Some(id);
        }
        self.at = from;
        None
    }

    /// Between parentheses, that may have others inside.
    fn text(&mut self) -> Vec<u8> {
        let (mut out, mut deep) = (Vec::new(), 0);
        while let Some(b) = self.b.get(self.at).copied() {
            self.at += 1;
            match b {
                b'(' => {
                    deep += 1;
                    if deep == 1 {
                        continue;
                    }
                }
                b')' => {
                    deep -= 1;
                    if deep == 0 {
                        break;
                    }
                }
                b'\\' => {
                    let Some(c) = self.b.get(self.at).copied() else { break };
                    self.at += 1;
                    match c {
                        b'n' => out.push(b'\n'),
                        b'r' => out.push(b'\r'),
                        b't' => out.push(b'\t'),
                        b'b' | b'f' => out.push(b' '),
                        b'0'..=b'7' => {
                            let mut n = u32::from(c - b'0');
                            for _ in 0..2 {
                                let Some(d) = self.b.get(self.at).filter(|d| (b'0'..=b'7').contains(d)) else { break };
                                n = n * 8 + u32::from(d - b'0');
                                self.at += 1;
                            }
                            out.push((n & 0xFF) as u8);
                        }
                        // The line goes on in the next one.
                        b'\r' => self.at += usize::from(self.b.get(self.at) == Some(&b'\n')),
                        b'\n' => {}
                        c => out.push(c),
                    }
                    continue;
                }
                _ => {}
            }
            out.push(b);
        }
        out
    }
}

fn number(word: &str) -> Option<f64> {
    let good = word.bytes().any(|b| b.is_ascii_digit()) && word.bytes().all(|b| b.is_ascii_digit() || b"+-.".contains(&b));
    word.parse().ok().filter(|_| good)
}

/// "A#20B" is "A B".
fn named(b: &[u8]) -> String {
    let (mut out, mut i) = (Vec::new(), 0);
    while i < b.len() {
        let code = b.get(i + 1..i + 3).filter(|_| b[i] == b'#').and_then(|h| std::str::from_utf8(h).ok()).and_then(|h| u8::from_str_radix(h, 16).ok());
        out.push(code.unwrap_or(b[i]));
        i += if code.is_some() { 3 } else { 1 };
    }
    String::from_utf8_lossy(&out).into_owned()
}

fn unhex(b: &[u8]) -> Vec<u8> {
    let digits: Vec<u8> = b.iter().filter_map(|b| char::from(*b).to_digit(16)).map(|d| d as u8).collect();
    digits.chunks(2).map(|p| p[0] << 4 | p.get(1).unwrap_or(&0)).collect()
}

fn find(b: &[u8], what: &[u8], from: usize) -> Option<usize> {
    b.get(from..)?.windows(what.len()).position(|w| w == what).map(|i| i + from)
}

struct Held {
    what: Thing,
    /// Where its bytes are in the file.
    bytes: Option<(usize, usize)>,
}

struct File<'a> {
    b: &'a [u8],
    all: HashMap<u32, Held>,
    root: Option<u32>,
    locked: bool,
    /// How much more can still be opened.
    left: usize,
}

impl<'a> File<'a> {
    /// Everything is looked for by what it is and not by the table of the file, which is often wrong. The last one of each number is
    /// the one that is worth.
    fn open(b: &'a [u8]) -> File<'a> {
        let mut f = File { b, all: HashMap::new(), root: None, locked: false, left: WHOLE };
        let (mut at, mut waste) = (0, 0);
        while let Some(i) = b[at..].iter().position(|x| matches!(x, b'o' | b't')).map(|i| i + at) {
            at = i + 1;
            if b[i..].starts_with(b"trailer") {
                let mut r = Reader { b, at: i + 7, points: true };
                if let Some(t) = r.next(0) {
                    f.ends(&t);
                }
                continue;
            }
            let Some(id) = Some(i).filter(|i| b[*i..].starts_with(b"obj")).and_then(|i| before(&b[..i])) else { continue };
            let mut r = Reader { b, at: i + 3, points: true };
            let Some(what) = r.next(0) else {
                // Going back over the same bytes again and again would never end.
                waste += r.at - i;
                if waste > 8 * b.len() {
                    break;
                }
                continue;
            };
            at = r.at.max(at);
            r.skip();
            let mut bytes = None;
            if b[r.at..].starts_with(b"stream") {
                let from = r.at + 6;
                let from = from + if b[from..].starts_with(b"\r\n") { 2 } else { usize::from(from < b.len()) };
                let told = what.get("Length").number().map(|n| from.saturating_add(n as usize)).filter(|end| *end < b.len());
                let told = told.filter(|end| find(&b[..b.len().min(end + 12)], b"endstream", *end).is_some());
                let Some(end) = told.or_else(|| find(b, b"endstream", from)) else { break };
                bytes = Some((from, end));
                at = end + 9;
            }
            let kind = what.get("Type").name().to_owned();
            if kind == "XRef" {
                f.ends(&what);
            }
            let held = Held { what, bytes };
            if kind == "ObjStm" && !f.locked {
                f.packed(&held);
            }
            f.all.insert(id, held);
        }
        f
    }

    fn ends(&mut self, t: &Thing) {
        self.locked |= *t.get("Encrypt") != Thing::Null;
        if let Thing::At(id) = t.get("Root") {
            self.root = Some(*id);
        }
    }

    /// Many things packed together.
    fn packed(&mut self, held: &Held) {
        let whole = |n: &str| held.what.get(n).number().filter(|n| *n >= 0.0).map_or(0, |n| n as usize);
        let (many, first) = (whole("N"), whole("First"));
        let Some(b) = self.bytes(held) else { return };
        let mut head = Reader { b: &b, at: 0, points: false };
        for _ in 0..many {
            let mut one = || head.next(0).and_then(|t| t.number());
            let (Some(id), Some(at)) = (one(), one()) else { break };
            let mut r = Reader { b: &b, at: first.saturating_add(at as usize), points: true };
            if let Some(what) = r.next(0) {
                self.all.insert(id as u32, Held { what, bytes: None });
            }
        }
    }

    /// What it really is, when it is only where to find it.
    fn real<'t>(&'t self, t: &'t Thing) -> &'t Thing {
        let mut t = t;
        for _ in 0..8 {
            let Thing::At(id) = t else { return t };
            t = self.all.get(id).map_or(&Thing::Null, |h| &h.what);
        }
        &Thing::Null
    }

    fn of<'t>(&'t self, t: &'t Thing, name: &str) -> &'t Thing {
        self.real(self.real(t).get(name))
    }

    /// The bytes of a thing, open. None when they are packed in a way that is not known here.
    fn bytes(&mut self, held: &Held) -> Option<Vec<u8>> {
        let (from, to) = held.bytes?;
        let mut b = self.b.get(from..to)?.to_vec();
        let one = |t: &Thing| match self.real(t) {
            Thing::List(l) => l.iter().map(|x| self.real(x).clone()).collect(),
            Thing::Null => Vec::new(),
            x => vec![x.clone()],
        };
        let (ways, how) = (one(held.what.get("Filter")), one(held.what.get("DecodeParms")));
        for (i, way) in ways.iter().enumerate() {
            b = match way.name() {
                "FlateDecode" | "Fl" => unlined(loose(&b, PIECE.min(self.left)), how.get(i).unwrap_or(&Thing::Null))?,
                "ASCIIHexDecode" | "AHx" => unhex(b.split(|b| *b == b'>').next()?),
                "ASCII85Decode" | "A85" => un85(&b),
                _ => return None,
            };
        }
        self.left = self.left.checked_sub(b.len())?;
        Some(b)
    }

    fn bytes_at(&mut self, t: &Thing) -> Option<Vec<u8>> {
        let Thing::At(id) = t else { return None };
        // Taken out while it is read, because reading looks at the others.
        let held = self.all.remove(id)?;
        let b = self.bytes(&held);
        self.all.insert(*id, held);
        b
    }

    /// The pages in their order, each with what it uses.
    fn pages(&self) -> Vec<(Thing, Thing)> {
        let catalog = |t: &Thing| t.get("Type").name() == "Catalog";
        let root = self.root.and_then(|id| self.all.get(&id)).or_else(|| self.all.values().find(|h| catalog(&h.what)));
        let (mut l, mut had) = (Vec::new(), HashSet::new());
        if let Some(root) = root {
            self.leaves(root.what.get("Pages"), &Thing::Null, 0, &mut had, &mut l);
        }
        if l.is_empty() {
            let mut ids: Vec<&u32> = self.all.iter().filter(|(_, h)| h.what.get("Type").name() == "Page").map(|(id, _)| id).collect();
            ids.sort_unstable();
            l = ids.iter().map(|id| &self.all[*id].what).map(|p| (p.clone(), self.of(p, "Resources").clone())).collect();
        }
        l
    }

    fn leaves(&self, at: &Thing, uses: &Thing, deep: usize, had: &mut HashSet<u32>, l: &mut Vec<(Thing, Thing)>) {
        let Thing::At(id) = at else { return };
        if deep > DEEP || !had.insert(*id) {
            return;
        }
        let page = self.real(at);
        let uses = Some(self.of(page, "Resources")).filter(|r| **r != Thing::Null).unwrap_or(uses);
        match self.of(page, "Kids") {
            Thing::List(kids) => kids.iter().for_each(|k| self.leaves(k, uses, deep + 1, had, l)),
            _ if *page != Thing::Null => l.push((page.clone(), uses.clone())),
            _ => {}
        }
    }
}

/// The number of "12 0 " before "obj".
fn before(b: &[u8]) -> Option<u32> {
    let tail = &b[b.len().saturating_sub(24)..];
    let mut words = tail.rsplit(|b| blank(*b)).filter(|w| !w.is_empty());
    let age = words.next()?;
    let id = words.next()?;
    let from = id.iter().rposition(|b| !b.is_ascii_digit()).map_or(0, |i| i + 1);
    (tail.last().is_some_and(|b| blank(*b)) && age.iter().all(u8::is_ascii_digit)).then_some(())?;
    std::str::from_utf8(&id[from..]).ok()?.parse().ok()
}

fn un85(b: &[u8]) -> Vec<u8> {
    let (mut out, mut held) = (Vec::new(), Vec::new());
    let mut give = |held: &mut Vec<u8>| {
        let many = held.len();
        if many > 1 {
            held.resize(5, 84);
            let n = held.iter().fold(0u32, |n, d| n.wrapping_mul(85).wrapping_add(u32::from(*d)));
            out.extend_from_slice(&n.to_be_bytes()[..many - 1]);
        }
        held.clear();
    };
    for b in b {
        match b {
            b'~' => break,
            b'z' if held.is_empty() => give(&mut vec![0; 5]),
            b'!'..=b'u' => {
                held.push(b - b'!');
                if held.len() == 5 {
                    give(&mut held);
                }
            }
            _ => {}
        }
    }
    give(&mut held);
    out
}

/// Each line was written as what it changes from the one before, as in a PNG.
fn unlined(b: Vec<u8>, how: &Thing) -> Option<Vec<u8>> {
    let of = |n: &str, or: usize| how.get(n).number().map_or(or, |n| n as usize);
    if of("Predictor", 1) < 10 {
        return (of("Predictor", 1) == 1).then_some(b);
    }
    let (step, line) = ((of("Colors", 1) * of("BitsPerComponent", 8)).div_ceil(8), (of("Colors", 1) * of("BitsPerComponent", 8)).checked_mul(of("Columns", 1))?.div_ceil(8));
    if line == 0 || step == 0 {
        return None;
    }
    let (mut out, mut was) = (Vec::with_capacity(b.len()), vec![0u8; line]);
    for raw in b.chunks_exact(line.checked_add(1)?) {
        let mut now = raw[1..].to_vec();
        for i in 0..line {
            let left = if i < step { 0 } else { now[i - step] };
            let (up, corner) = (was[i], if i < step { 0 } else { was[i - step] });
            let add = match raw[0] {
                1 => left,
                2 => up,
                3 => ((u16::from(left) + u16::from(up)) / 2) as u8,
                4 => {
                    let p = i32::from(left) + i32::from(up) - i32::from(corner);
                    let far = |x: u8| (p - i32::from(x)).abs();
                    if far(left) <= far(up) && far(left) <= far(corner) { left } else if far(up) <= far(corner) { up } else { corner }
                }
                _ => 0,
            };
            now[i] = now[i].wrapping_add(add);
        }
        out.extend_from_slice(&now);
        was = now;
    }
    Some(out)
}

/// The names of the letters in a file that do not say it by themselves.
const LETTERS: &str = "space= |exclam=!|quotedbl=\"|numbersign=#|dollar=$|percent=%|ampersand=&|quotesingle='|parenleft=(|parenright=)|asterisk=*|plus=+|comma=,|hyphen=-|period=.|slash=/|zero=0|one=1|two=2|three=3|four=4|five=5|six=6|seven=7|eight=8|nine=9|colon=:|semicolon=;|less=<|equal==|greater=>|question=?|at=@|bracketleft=[|backslash=\\|bracketright=]|underscore=_|braceleft={|braceright=}|asciitilde=~|quoteleft=‘|quoteright=’|quotedblleft=“|quotedblright=”|quotesinglbase=‚|quotedblbase=„|endash=–|emdash=—|bullet=•|ellipsis=…|fi=fi|fl=fl|ff=ff|ffi=ffi|ffl=ffl|Euro=€|degree=°|ordfeminine=ª|ordmasculine=º|section=§|paragraph=¶|copyright=©|registered=®|trademark=™|guillemotleft=«|guillemotright=»|periodcentered=·|minus=−|multiply=×|onehalf=½|onequarter=¼|germandbls=ß|dotlessi=ı";
/// "aacute" is an "a" with this mark over it.
const MARKS: [(&str, char); 8] = [("acute", '\u{301}'), ("grave", '\u{300}'), ("circumflex", '\u{302}'), ("tilde", '\u{303}'), ("dieresis", '\u{308}'), ("cedilla", '\u{327}'), ("ring", '\u{30A}'), ("caron", '\u{30C}')];
/// What an old Mac writes from 128 on.
const MAC: &str = "ÄÅÇÉÑÖÜáàâäãåçéèêëíìîïñóòôöõúùûü†°¢£§•¶ß®©™´¨≠ÆØ∞±≤≥¥µ∂∑∏π∫ªºΩæø¿¡¬√ƒ≈∆«»…\u{A0}ÀÃÕŒœ–—“”‘’÷◊ÿŸ⁄€‹›ﬁﬂ‡·‚„‰ÂÊÁËÈÍÎÏÌÓÔ\u{F8FF}ÒÚÛÙıˆ˜¯˘˙˚¸˝˛ˇ";

fn glyph(name: &str) -> Option<String> {
    let name = name.split('.').next().unwrap_or(name);
    if name.chars().count() == 1 {
        return Some(name.to_owned());
    }
    if let Some((_, c)) = LETTERS.split('|').filter_map(|p| p.split_once('=')).find(|(n, _)| *n == name) {
        return Some(c.to_owned());
    }
    let hex = name.strip_prefix("uni").or_else(|| name.strip_prefix('u')).filter(|h| h.len() >= 4);
    if let Some(c) = hex.and_then(|h| u32::from_str_radix(h.get(..h.len().min(6))?, 16).ok()).and_then(char::from_u32) {
        return Some(c.to_string());
    }
    let mut parts = name.chars();
    let letter = parts.next()?;
    let mark = MARKS.iter().find(|m| m.0 == parts.as_str())?.1;
    Some(boxbox_guarda::text::composed(&format!("{letter}{mark}")))
}

/// The number of a letter.
fn short(n: f64) -> u32 {
    n.clamp(0.0, 65535.0) as u32
}

/// How what is written with one font is read.
#[derive(Default)]
struct Font {
    /// Two bytes for each letter.
    wide: bool,
    letters: HashMap<u32, String>,
    /// How wide each letter is, in thousandths of the size.
    sizes: HashMap<u32, f64>,
    usual: f64,
    /// What to do with a letter that is not above: the old way of the west or of a Mac.
    mac: bool,
}

impl Font {
    fn read(f: &mut File, t: &Thing) -> Font {
        let own = f.real(t).clone();
        let wide = own.get("Subtype").name() == "Type0";
        let mut font = Font { wide, usual: if wide { 1000.0 } else { 500.0 }, ..Font::default() };
        let how = f.of(&own, "Encoding").clone();
        font.mac = [how.name(), f.of(&how, "BaseEncoding").name()].contains(&"MacRomanEncoding");
        let mut code = 0;
        for x in f.of(&how, "Differences").list() {
            match x {
                Thing::Number(n) => code = short(*n),
                Thing::Name(n) => {
                    font.letters.extend(glyph(n).map(|c| (code, c)));
                    code += 1;
                }
                _ => {}
            }
        }
        if wide {
            let inner = f.of(&own, "DescendantFonts").list().first().map(|d| f.real(d).clone()).unwrap_or(Thing::Null);
            font.usual = f.of(&inner, "DW").number().unwrap_or(1000.0);
            let l = f.of(&inner, "W").list();
            let (mut i, at) = (0, |i: usize| l.get(i).map(|x| f.real(x)));
            while let (Some(Thing::Number(a)), Some(b)) = (at(i), at(i + 1)) {
                match (b, at(i + 2).and_then(Thing::number)) {
                    (Thing::List(each), _) => {
                        font.sizes.extend(each.iter().zip(short(*a)..).filter_map(|(w, c)| Some((c, w.number()?))));
                        i += 2;
                    }
                    (Thing::Number(b), Some(w)) => {
                        font.sizes.extend((short(*a)..=short(*b)).map(|c| (c, w)));
                        i += 3;
                    }
                    _ => break,
                }
            }
        } else {
            let first = f.of(&own, "FirstChar").number().map_or(0, short);
            let sizes = f.of(&own, "Widths").list();
            font.sizes = sizes.iter().zip(first..).filter_map(|(w, c)| Some((c, f.real(w).number()?))).collect();
        }
        if let Some(b) = f.bytes_at(own.get("ToUnicode")) {
            font.told(&b);
        }
        font
    }

    /// What each letter is, as the file itself tells.
    fn told(&mut self, b: &[u8]) {
        let mut r = Reader { b, at: 0, points: false };
        let (mut held, mut left): (Vec<Thing>, u32) = (Vec::new(), 400_000);
        while let Some(t) = r.next(0) {
            let Thing::Order(o) = t else {
                held.push(t);
                continue;
            };
            let code = |t: &Thing| if let Thing::Text(b) = t { Some(b.iter().take(4).fold(0, |n, b| n << 8 | u32::from(*b))) } else { None };
            match o.as_str() {
                "endcodespacerange" => {
                    if let Some(Thing::Text(b)) = held.first() {
                        self.wide = b.len() > 1;
                    }
                }
                "endbfchar" => {
                    for p in held.as_chunks::<2>().0 {
                        if let (Some(c), Thing::Text(to)) = (code(&p[0]), &p[1]) {
                            self.letters.insert(c, wide(to));
                        }
                    }
                }
                "endbfrange" => {
                    for p in held.as_chunks::<3>().0 {
                        let (Some(a), Some(b)) = (code(&p[0]), code(&p[1])) else { continue };
                        let b = b.min(a.saturating_add(0xFFFF));
                        let Some(rest) = left.checked_sub(b.saturating_sub(a)) else { break };
                        left = rest;
                        match &p[2] {
                            Thing::Text(to) => {
                                for c in a..=b {
                                    let mut to = to.clone();
                                    if let [.., high, low] = to.as_mut_slice() {
                                        let n = (u32::from(*high) << 8 | u32::from(*low)).wrapping_add(c - a);
                                        (*high, *low) = ((n >> 8) as u8, n as u8);
                                    }
                                    self.letters.insert(c, wide(&to));
                                }
                            }
                            Thing::List(l) => {
                                for (c, to) in (a..=b).zip(l) {
                                    if let Thing::Text(to) = to {
                                        self.letters.insert(c, wide(to));
                                    }
                                }
                            }
                            _ => {}
                        }
                    }
                }
                _ => {}
            }
            held.clear();
        }
    }

    /// Each letter of a text with how wide it is, and whether it is the space of one byte.
    fn say(&self, b: &[u8]) -> Vec<(String, f64, bool)> {
        let one = |c: u32| {
            let size = self.sizes.get(&c).copied().unwrap_or(self.usual);
            let old = |c: u32| match u8::try_from(c).ok()? {
                b if b < 32 => None,
                b if b > 127 && self.mac => MAC.chars().nth(usize::from(b - 128)),
                b => Some(western(b)),
            };
            let letter = self.letters.get(&c).cloned().or_else(|| old(c).filter(|_| !self.wide).map(String::from));
            (letter.unwrap_or_default(), size, !self.wide && c == 32)
        };
        if self.wide {
            b.as_chunks::<2>().0.iter().map(|p| one(u32::from(p[0]) << 8 | u32::from(p[1]))).collect()
        } else {
            b.iter().map(|b| one(u32::from(*b))).collect()
        }
    }
}

/// Two bytes for each letter, as the file writes what it means.
fn wide(b: &[u8]) -> String {
    let l: Vec<u16> = b.as_chunks::<2>().0.iter().map(|p| u16::from_be_bytes(*p)).collect();
    String::from_utf16_lossy(&l).replace('\0', "")
}

type Turn = [f64; 6];
const STRAIGHT: Turn = [1.0, 0.0, 0.0, 1.0, 0.0, 0.0];

/// First this one and then the other.
fn both(a: Turn, b: Turn) -> Turn {
    [
        a[0] * b[0] + a[1] * b[2], a[0] * b[1] + a[1] * b[3], a[2] * b[0] + a[3] * b[2], a[2] * b[1] + a[3] * b[3],
        a[4] * b[0] + a[5] * b[2] + b[4], a[4] * b[1] + a[5] * b[3] + b[5],
    ]
}

/// What was written up to here in a page, and where the last letter ended.
#[derive(Default)]
struct Written {
    text: String,
    end: Option<(f64, f64)>,
}

impl Written {
    /// A letter in its place: far below or above is another line, and far to the side another word.
    fn add(&mut self, letter: &str, (x, y): (f64, f64), size: f64) {
        if let Some((a, b)) = self.end {
            let ends = |c: char| self.text.ends_with(c);
            if (y - b).abs() > size * 0.4 || x < a - size * 2.0 {
                if !ends('\n') {
                    self.text.push('\n');
                }
            } else if x - a > size * 0.17 && !ends(' ') && !ends('\n') && !letter.starts_with(' ') {
                self.text.push(' ');
            }
        }
        self.text.push_str(letter);
    }
}

/// What is used while a page is read.
struct Page<'f, 'a> {
    file: &'f mut File<'a>,
    fonts: HashMap<u32, Rc<Font>>,
    out: Written,
    work: usize,
}

/// How things are written now. A part of the page can change it and leave it as it was.
#[derive(Clone)]
struct Now {
    turn: Turn,
    font: Rc<Font>,
    size: f64,
    letter: f64,
    word: f64,
    stretch: f64,
    line: f64,
    rise: f64,
}

impl Page<'_, '_> {
    fn read(&mut self, b: &[u8], uses: &Thing, now: Now, deep: usize) {
        let mut r = Reader { b, at: 0, points: false };
        let (mut held, mut now, mut kept): (Vec<Thing>, Now, Vec<Now>) = (Vec::new(), now, Vec::new());
        let (mut line, mut at) = (STRAIGHT, STRAIGHT);
        while let Some(t) = r.next(0) {
            let Thing::Order(o) = t else {
                if held.len() < 64 {
                    held.push(t);
                }
                continue;
            };
            if self.work == 0 {
                return;
            }
            self.work -= 1;
            let n = |i: usize| held.get(i).and_then(Thing::number).unwrap_or(0.0);
            let six = || [n(0), n(1), n(2), n(3), n(4), n(5)];
            let below = |line: Turn, x: f64, y: f64| both([1.0, 0.0, 0.0, 1.0, x, y], line);
            match o.as_str() {
                "q" if kept.len() < 64 => kept.push(now.clone()),
                "Q" => now = kept.pop().unwrap_or(now),
                "cm" => now.turn = both(six(), now.turn),
                "BT" => (line, at) = (STRAIGHT, STRAIGHT),
                "Tf" => {
                    now.size = n(1);
                    let name = held.first().map_or("", Thing::name);
                    let font = self.file.of(uses, "Font").get(name).clone();
                    now.font = self.font(&font);
                }
                "Tc" => now.letter = n(0),
                "Tw" => now.word = n(0),
                "Tz" => now.stretch = n(0) / 100.0,
                "TL" => now.line = n(0),
                "Ts" => now.rise = n(0),
                "Tm" => (line, at) = (six(), six()),
                "Td" | "TD" => {
                    if o == "TD" {
                        now.line = -n(1);
                    }
                    line = below(line, n(0), n(1));
                    at = line;
                }
                "T*" => {
                    line = below(line, 0.0, -now.line);
                    at = line;
                }
                "Tj" | "TJ" | "'" | "\"" => {
                    if o == "\"" {
                        (now.word, now.letter) = (n(0), n(1));
                    }
                    if o == "'" || o == "\"" {
                        line = below(line, 0.0, -now.line);
                        at = line;
                    }
                    match held.last() {
                        Some(Thing::List(l)) => {
                            for x in l {
                                match x {
                                    Thing::Text(b) => self.say(b, &now, &mut at),
                                    Thing::Number(back) => at = below(at, -back / 1000.0 * now.size * now.stretch, 0.0),
                                    _ => {}
                                }
                            }
                        }
                        Some(Thing::Text(b)) => self.say(b, &now, &mut at),
                        _ => {}
                    }
                }
                "Do" if deep < 8 => {
                    let what = self.file.of(uses, "XObject").get(held.first().map_or("", Thing::name)).clone();
                    let form = self.file.real(&what).clone();
                    if form.get("Subtype").name() == "Form" {
                        let own = Some(self.file.of(&form, "Resources").clone()).filter(|r| *r != Thing::Null).unwrap_or_else(|| uses.clone());
                        let turn = self.file.of(&form, "Matrix").list().iter().filter_map(Thing::number).collect::<Vec<_>>();
                        let turn = Turn::try_from(turn).unwrap_or(STRAIGHT);
                        if let Some(b) = self.file.bytes_at(&what) {
                            self.read(&b, &own, Now { turn: both(turn, now.turn), ..now.clone() }, deep + 1);
                        }
                    }
                }
                // A picture in the middle of the page: its bytes are not words.
                "ID" => {
                    let mut from = r.at;
                    while let Some(i) = find(b, b"EI", from) {
                        from = i + 2;
                        if blank(b[i - 1]) && b.get(from).is_none_or(|b| blank(*b)) {
                            break;
                        }
                    }
                    r.at = if from > r.at { from } else { b.len() };
                }
                _ => {}
            }
            held.clear();
        }
    }

    fn font(&mut self, t: &Thing) -> Rc<Font> {
        let Thing::At(id) = t else { return Rc::new(Font::read(self.file, t)) };
        if let Some(f) = self.fonts.get(id) {
            return Rc::clone(f);
        }
        let f = Rc::new(Font::read(self.file, t));
        self.fonts.insert(*id, Rc::clone(&f));
        f
    }

    fn say(&mut self, b: &[u8], now: &Now, at: &mut Turn) {
        for (letter, wide, space) in now.font.say(b) {
            let step = (wide / 1000.0 * now.size + now.letter + if space { now.word } else { 0.0 }) * now.stretch;
            let from = both(both([1.0, 0.0, 0.0, 1.0, 0.0, now.rise], *at), now.turn);
            *at = both([1.0, 0.0, 0.0, 1.0, step, 0.0], *at);
            let to = both(both([1.0, 0.0, 0.0, 1.0, 0.0, now.rise], *at), now.turn);
            let size = (now.size * from[2].hypot(from[3])).abs();
            if !letter.is_empty() {
                // In a page that lies on its side the lines go up: what is measured is along the line and across it.
                let long = from[0].hypot(from[1]).max(1e-9);
                let (c, s) = (from[0] / long, from[1] / long);
                let turned = |m: Turn| (m[4] * c + m[5] * s, m[5] * c - m[4] * s);
                self.out.add(&letter, turned(from), size);
                self.out.end = Some(turned(to));
            }
        }
    }
}

/// What each page says, up to [`PAGES`] of them, and how many there are. A page without a letter is "".
fn pages(b: &[u8]) -> Result<(Vec<String>, usize), &'static str> {
    if find(&b[..b.len().min(1024)], b"%PDF-", 0).is_none() {
        return Err(ODD);
    }
    let mut file = File::open(b);
    if file.locked {
        return Err(LOCKED);
    }
    let all = file.pages();
    if all.is_empty() {
        return Err(ODD);
    }
    let (many, mut said) = (all.len(), Vec::new());
    let mut p = Page { file: &mut file, fonts: HashMap::new(), out: Written::default(), work: WORK };
    for (page, uses) in all.into_iter().take(PAGES) {
        let parts = match page.get("Contents") {
            Thing::At(id) => match p.file.real(&Thing::At(*id)) {
                Thing::List(l) => l.clone(),
                _ => vec![Thing::At(*id)],
            },
            Thing::List(l) => l.clone(),
            _ => Vec::new(),
        };
        let mut b = Vec::new();
        for part in &parts {
            b.extend(p.file.bytes_at(part).unwrap_or_default());
            b.push(b'\n');
        }
        let now = Now { turn: STRAIGHT, font: Rc::default(), size: 0.0, letter: 0.0, word: 0.0, stretch: 1.0, line: 0.0, rise: 0.0 };
        p.read(&b, &uses, now, 0);
        let text = std::mem::take(&mut p.out).text;
        let lines: Vec<String> = text.lines().map(|l| l.split_whitespace().collect::<Vec<_>>().join(" ")).filter(|l| !l.is_empty()).collect();
        said.push(lines.join("\n"));
    }
    Ok((said, many))
}

/// The text of a PDF, page by page, or why there is none.
pub fn read(b: &[u8]) -> Result<String, String> {
    let (said, many) = pages(b)?;
    if said.iter().all(String::is_empty) {
        return Err(DRAWN.to_owned());
    }
    let mut o = String::new();
    for (i, text) in said.iter().enumerate() {
        if many > 1 {
            o.push_str(&format!("{}Página {}\n", if i == 0 { "" } else { "\n" }, i + 1));
        }
        o.push_str(if text.is_empty() { PICTURE } else { text });
    }
    if many > said.len() {
        o.push_str(&format!("\n(li {} das {many} páginas)", said.len()));
    }
    Ok(o)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::picture::packed;

    /// A file with these things in it, each one with its bytes.
    fn file(things: &[(&str, &[u8])]) -> Vec<u8> {
        let mut b = b"%PDF-1.4\n%\xE2\xE3\n".to_vec();
        for (i, (what, bytes)) in things.iter().enumerate() {
            b.extend(format!("{} 0 obj\n{what}\n", i + 1).bytes());
            if !bytes.is_empty() {
                b.extend([b"stream\n", *bytes, b"\nendstream\n"].concat());
            }
            b.extend(b"endobj\n");
        }
        b.extend(b"trailer\n<< /Root 1 0 R >>\n%%EOF");
        b
    }

    const ROOT: (&str, &[u8]) = ("<< /Type /Catalog /Pages 2 0 R >>", b"");
    const TREE: (&str, &[u8]) = ("<< /Type /Pages /Kids [3 0 R] /Count 1 /Resources << /Font << /F1 4 0 R >> >> >>", b"");
    const LEAF: (&str, &[u8]) = ("<< /Type /Page /Parent 2 0 R /Contents 5 0 R >>", b"");
    const PLAIN: (&str, &[u8]) = ("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>", b"");

    fn page(says: &[u8]) -> Result<String, String> {
        read(&file(&[ROOT, TREE, LEAF, PLAIN, ("<< /Length 9999 >>", says)]))
    }

    #[test]
    fn lines_and_words_are_where_they_are() {
        let says = b"BT /F1 12 Tf 56 780 Td (Ol\xE1, \\(Ana\\) \\151) Tj 0 -16 Td [(P\xE3o) -900 (de) -20 (z) 900 ( leite)] TJ T* ET q 1 0 0 1 0 400 cm BT /F1 12 Tf (Fim) Tj ET Q";
        assert_eq!(page(says).as_deref(), Ok("Olá, (Ana) i\nPão dez leite\nFim"));
    }

    #[test]
    fn packed_things_and_fonts_that_say_their_letters_are_read() {
        let map = b"1 begincodespacerange <0000> <FFFF> endcodespacerange 1 beginbfchar <0001> <0041006E0061> endbfchar 2 beginbfrange <0002> <0004> <0061> <0010> <0011> [<00E7> <00E3>] endbfrange";
        let inside = "3 0 4 48 << /Type /Page /Parent 2 0 R /Contents 5 0 R >>  << /Type /Font /Subtype /Type0 /ToUnicode 6 0 R >>";
        let first = inside.find("<<").expect("the first");
        let inside = inside.replace("4 48", &format!("4 {}", inside.rfind("<<").expect("the last") - first));
        let many = format!("<< /Type /ObjStm /N 2 /First {first} /Filter /FlateDecode >>");
        let zip = "<< /Filter /FlateDecode >>";
        let b = file(&[ROOT, TREE, ("null", b""), ("null", b""), (zip, &packed(b"BT /F1 10 Tf <0001000200030004> Tj 0 -20 Td <00100011> Tj ET")), (zip, &packed(map)), (&many, &packed(inside.as_bytes()))]);
        assert_eq!(read(&b).as_deref(), Ok("Anaabc\nçã"));
    }

    #[test]
    fn what_cannot_be_read_is_said() {
        assert_eq!(page(b"q 100 0 0 100 0 0 cm /Im1 Do Q"), Err(DRAWN.to_owned()));
        assert_eq!(read(b"nada disso"), Err(ODD.to_owned()));
        assert_eq!(read(b"%PDF-1.4 1 0 obj << /Type /Catalog >> endobj"), Err(ODD.to_owned()));
        let mut b = file(&[ROOT, TREE, LEAF, PLAIN, ("<< >>", b"BT /F1 9 Tf (x) Tj ET")]);
        b.extend(b"\ntrailer << /Root 1 0 R /Encrypt 9 0 R >>");
        assert_eq!(read(&b), Err(LOCKED.to_owned()));
    }

    #[test]
    fn many_pages_are_counted_and_only_the_first_ones_read() {
        let kids = "3 0 R ".to_owned() + &(6..46).map(|i| format!("{i} 0 R ")).collect::<String>();
        let tree = format!("<< /Type /Pages /Kids [{kids}] /Resources << /Font << /F1 4 0 R >> >> >>");
        let mut l = vec![ROOT, (tree.as_str(), &b""[..]), LEAF, PLAIN, ("<< >>", &b"BT /F1 9 Tf (Oi) Tj ET"[..])];
        l.extend([("<< /Type /Page >>", &b""[..]); 40]);
        let said = read(&file(&l)).expect("a text");
        assert!(said.starts_with(&format!("Página 1\nOi\nPágina 2\n{PICTURE}\n")) && said.ends_with("\n(li 30 das 41 páginas)"), "{said}");
    }

    /// Each of these was made to keep the reader busy or to break it.
    #[test]
    fn a_broken_file_is_only_not_understood() {
        let whole = file(&[ROOT, TREE, LEAF, PLAIN, ("<< >>", b"BT /F1 12 Tf (Oi) Tj ET")]);
        for end in 0..whole.len() {
            let _ = read(&whole[..end]);
            let mut b = whole.clone();
            b[end] = b[end].wrapping_add(7);
            let _ = read(&b);
        }
        let ring = file(&[ROOT, ("<< /Type /Pages /Kids [2 0 R 2 0 R] >>", b"")]);
        let own = file(&[ROOT, ("<< /Kids [3 0 R] /Resources << /XObject << /A 4 0 R >> >> >>", b""), ("<< /Contents 5 0 R >>", b""), ("<< /Subtype /Form >>", b"/A Do /A Do"), ("<< >>", b"/A Do")]);
        let deep = [b"%PDF-1 1 0 obj ", "[".repeat(100_000).as_bytes()].concat();
        for b in [ring, own, deep] {
            assert!(read(&b).is_err());
        }
    }
}
