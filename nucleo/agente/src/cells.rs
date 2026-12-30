//! Writes in a spreadsheet that already exists: new lines at the end, or one cell for another. Everything else in the file stays as it
//! was, the colours, the sums and the other tables: Cells of src/Cells.cs. It never writes over a sum, never writes a formula, and
//! refuses what it does not understand. Whoever opens the file gives its pieces and puts back the ones that changed.
use crate::clock::Moment;
use crate::lang::t;
use crate::page::once as decode;
use crate::rx::{group, rx};
use crate::shelf::moves;
use crate::tr;
use boxbox_guarda::text::plain;
use std::collections::BTreeMap;

/// What an order of this is called, for the yes and for the list of what can be undone.
pub const OP: &str = "planilha";
const LINES: usize = 500;
const ODD: &str = "Não entendi o formato dessa planilha, então não mexi nela.";

/// The person asked for something to be written.
pub fn meant(said: &str) -> bool {
    moves(said) || rx!(r"\b(?:acrescent\w*|adicion\w*|inclu\w*|anot\w*|lanc(?:a|e|ar)|atualiz\w*|corrig\w*|preench\w*|escrev\w*|registr\w*|edit\w*|alter\w*|add|append|change|update|fill|write|fix)\b").hit(&plain(said))
}

/// "acrescentar" or "trocar".
pub fn action(said: &str) -> Option<&'static str> {
    let p = plain(said);
    let has = |l: &[&str]| l.iter().any(|w| p.trim().starts_with(w));
    if has(&["acr", "adi", "inc"]) {
        Some("acrescentar")
    } else {
        has(&["tro", "mud", "alt", "cor"]).then_some("trocar")
    }
}

/// What was done, for the person, and in which tab.
#[derive(Debug, Default, PartialEq, Eq)]
pub struct Told {
    pub lines: Vec<String>,
    pub tab: String,
}

impl Told {
    /// Before it is done, with a question; and after.
    pub fn asks(&self, file: &str) -> String {
        let mut s = tr!("Posso escrever na planilha {}{}?", file, self.at());
        for l in self.lines.iter().take(12) {
            s += &format!("\n• {l}");
        }
        if self.lines.len() > 12 {
            s += &tr!("\n… e mais {}", self.lines.len() - 12);
        }
        s + &t("\nPara fazer, diga “pode fazer”.")
    }

    pub fn did(&self, op: &str, file: &str) -> String {
        let n = self.lines.len();
        let head = match (op == "trocar", n) {
            (true, 1) => t("Troquei 1 célula em "),
            (true, n) => tr!("Troquei {} células em ", n),
            (false, 1) => t("Acrescentei 1 linha em "),
            (false, n) => tr!("Acrescentei {} linhas em ", n),
        };
        format!("{head}{file}{}{}", self.at(), t(". Para voltar, diga “desfaz os arquivos”."))
    }

    fn at(&self) -> String {
        if self.tab.is_empty() { String::new() } else { tr!(", aba {}", self.tab) }
    }
}

/// The lines of what is to be written: the cells of each new one, or "B3" and the new value.
fn asked(op: &str, text: &str) -> Result<Vec<Vec<String>>, String> {
    let l = if op == "trocar" {
        let one = |s: &str| {
            let m = rx!(r"^\$?([A-Za-z]{1,3})\$?([1-9]\d{0,6})\s*[;:=|\t]\s*(.*)$").caps(s).ok_or("Escreva cada troca assim: B3; valor novo.")?;
            Ok(vec![group(&m, 1).to_ascii_uppercase() + group(&m, 2), group(&m, 3).trim().to_owned()])
        };
        text.split('\n').map(str::trim).filter(|s| !s.is_empty()).map(one).collect::<Result<_, String>>()?
    } else {
        rows(text)
    };
    match l.len() {
        0 => Err("Falta dizer o que escrever.".to_owned()),
        n if n > LINES => Err(format!("São linhas demais de uma vez. Até {LINES}.")),
        _ => Ok(l),
    }
}

fn outside(at: &str) -> String {
    tr!("{} fica fora da tabela.", at)
}

fn swap(at: &str, old: &str, now: &str) -> String {
    let short = |s: &str| {
        let s = s.split_whitespace().collect::<Vec<_>>().join(" ");
        match s.chars().count() {
            0 => t("vazia"),
            n if n > 60 => s.chars().take(59).collect::<String>() + "…",
            _ => s,
        }
    };
    format!("{at}: {} → {}", short(old), short(now))
}

/// "AB12" is column 28 and line 12.
fn spot(at: &str) -> (usize, usize) {
    let letters = at.bytes().take_while(u8::is_ascii_uppercase).count();
    (at.bytes().take(letters).fold(0, |n, c| n * 26 + usize::from(c - b'A') + 1), at[letters..].parse().unwrap_or(0))
}

fn column(x: usize) -> String {
    let s = cell(x.saturating_sub(1), 1);
    s.trim_end_matches('1').to_owned()
}

// ---- the file of plain text

/// What the last hundred and twenty eight letters of Windows are, where they are not the ones of everybody.
const WINDOWS: [char; 32] = ['€', '\u{81}', '‚', 'ƒ', '„', '…', '†', '‡', 'ˆ', '‰', 'Š', '‹', 'Œ', '\u{8d}', 'Ž', '\u{8f}', '\u{90}', '‘', '’', '“', '”', '•', '–', '—', '˜', '™', 'š', '›', 'œ', '\u{9d}', 'ž', 'Ÿ'];

/// The letter as the old files of Windows, and the ones of PDF, have it.
pub(crate) fn latin(c: char) -> Option<u8> {
    let n = u32::from(c);
    if n < 0x80 || (0xA0..0x100).contains(&n) { u8::try_from(n).ok() } else { WINDOWS.iter().position(|w| *w == c).and_then(|i| u8::try_from(i + 0x80).ok()) }
}

/// And the letter that such a byte is.
pub(crate) fn unlatin(b: u8) -> char {
    if (0x80..0xA0).contains(&b) { WINDOWS[usize::from(b - 0x80)] } else { char::from(b) }
}

/// Excel runs what begins with these signs, so there it stays as text.
fn quote(v: &str, by: char) -> String {
    let runs = rx!(r"^(?:[=@\t]|[+\-][^\d\s(])").hit(v) && number(v).is_none();
    let v = if runs { format!("'{v}") } else { v.to_owned() };
    if v.contains(by) || v.contains('"') { format!("\"{}\"", v.replace('"', "\"\"")) } else { v }
}

/// The new file, with the letters, the separator and the ends of line that it had.
pub fn csv(was: &[u8], op: &str, text: &str) -> Result<(Vec<u8>, Told), String> {
    let (asked, mut told) = (asked(op, text)?, Told::default());
    let (mark, body) = was.strip_prefix(b"\xEF\xBB\xBF").map_or((&b""[..], was), |b| (&b"\xEF\xBB\xBF"[..], b));
    if body.starts_with(&[0xFF, 0xFE]) || body.starts_with(&[0xFE, 0xFF]) {
        return Err(t(ODD));
    }
    let (s, old) = std::str::from_utf8(body).map_or_else(|_| (body.iter().map(|b| if (0x80..0xA0).contains(b) { WINDOWS[usize::from(*b) - 0x80] } else { char::from(*b) }).collect(), true), |s| (s.to_owned(), false));
    let (nl, mut closed) = (if s.contains("\r\n") { "\r\n" } else { "\n" }, s.is_empty() || s.ends_with('\n'));
    let s = s.replace("\r\n", "\n");
    let mut lines: Vec<String> = s.split('\n').map(str::to_owned).collect();
    if closed {
        lines.pop();
    }
    let head = lines.first().map_or_else(|| ";".to_owned(), |l| rx!(r#""[^"]*""#).swap(l, ""));
    let (mut by, mut most) = (';', 0);
    for c in [';', ',', '\t', '|'] {
        let n = head.split(c).count();
        if n > most {
            (by, most) = (c, n);
        }
    }
    if op == "trocar" {
        // A text with more than one line: the lines of the file are not the lines of the table.
        if lines.iter().any(|l| l.matches('"').count() % 2 == 1) {
            return Err(t(ODD));
        }
        for r in &asked {
            let (x, y) = spot(&r[0]);
            let line = lines.get_mut(y - 1).ok_or_else(|| outside(&r[0]))?;
            let (mut cells, mut quoted) = (vec![String::new()], false);
            for c in line.chars() {
                quoted ^= c == '"';
                if c == by && !quoted { cells.push(String::new()) } else if let Some(l) = cells.last_mut() { l.push(c) }
            }
            if x > cells.len().max(most) {
                return Err(outside(&r[0]));
            }
            cells.resize(cells.len().max(x), String::new());
            told.lines.push(swap(&r[0], &cells[x - 1].trim_matches('"').replace("\"\"", "\""), &r[1]));
            cells[x - 1] = quote(&r[1], by);
            *line = cells.join(&by.to_string());
        }
    } else {
        for r in &asked {
            if !lines.is_empty() && r.len() > most {
                return Err(format!("A tabela tem {most} colunas, e a linha nova tem {}.", r.len()));
            }
            lines.push(r.iter().map(|v| quote(v, by)).collect::<Vec<_>>().join(&by.to_string()));
            told.lines.push(r.join(" | "));
        }
        closed = true;
    }
    let all = lines.join(nl) + if closed { nl } else { "" };
    let body = if old { all.chars().map(latin).collect::<Option<Vec<u8>>>().ok_or_else(|| t("Esse texto tem letras que o arquivo não aceita."))? } else { all.into_bytes() };
    Ok(([mark, &body].concat(), told))
}

// ---- the parts of an .xlsx

/// A mark, with what is written in it just as it came.
#[derive(Debug, Clone, Default)]
struct Tag {
    name: String,
    has: Vec<(String, String)>,
    kids: Vec<Node>,
}

#[derive(Debug, Clone)]
enum Node {
    Tag(Tag),
    /// Text, a note or anything else that is not touched.
    Raw(String),
}

fn escaped(s: &str) -> String {
    s.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;").replace('"', "&quot;")
}

fn local(name: &str) -> &str {
    name.rsplit(':').next().unwrap_or(name)
}

impl Tag {
    /// One of the same family as this one.
    fn kin(&self, name: &str) -> Tag {
        let family = self.name.rsplit_once(':').map_or(String::new(), |(f, _)| format!("{f}:"));
        Tag { name: family + name, ..Tag::default() }
    }

    fn get(&self, name: &str) -> String {
        self.has.iter().find(|(n, _)| n == name).map(|(_, v)| decode(v)).unwrap_or_default()
    }

    fn set(&mut self, name: &str, v: &str) {
        let v = escaped(v);
        match self.has.iter_mut().find(|(n, _)| n == name) {
            Some(x) => x.1 = v,
            None => self.has.push((name.to_owned(), v)),
        }
    }

    fn drop(&mut self, name: &str) {
        self.has.retain(|(n, _)| n != name);
    }

    fn is(&self, name: &str) -> bool {
        local(&self.name) == name
    }

    fn of<'t>(&'t self, name: &'t str) -> impl DoubleEndedIterator<Item = &'t Tag> {
        self.kids.iter().filter_map(move |k| match k {
            Node::Tag(k) if k.is(name) => Some(k),
            _ => None,
        })
    }

    fn at(&self, name: &str) -> Option<usize> {
        self.kids.iter().position(|k| matches!(k, Node::Tag(k) if k.is(name)))
    }

    fn first(&self, name: &str) -> Option<&Tag> {
        self.kids.iter().find_map(|k| match k {
            Node::Tag(k) if k.is(name) => Some(k),
            _ => None,
        })
    }

    fn first_mut(&mut self, name: &str) -> Option<&mut Tag> {
        self.kids.iter_mut().find_map(|k| match k {
            Node::Tag(k) if k.is(name) => Some(k),
            _ => None,
        })
    }

    /// All that is written inside.
    fn inner(&self) -> String {
        self.kids.iter().map(|k| match k {
            Node::Tag(k) => k.inner(),
            Node::Raw(s) if s.starts_with("<![CDATA[") => s[9..s.len() - 3].to_owned(),
            Node::Raw(s) if s.starts_with('<') => String::new(),
            Node::Raw(s) => decode(s),
        }).collect()
    }

    fn write(&self, to: &mut String) {
        to.push('<');
        to.push_str(&self.name);
        for (n, v) in &self.has {
            for s in [" ", n, "=\"", v, "\""] {
                to.push_str(s);
            }
        }
        if self.kids.is_empty() {
            to.push_str("/>");
            return;
        }
        to.push('>');
        for k in &self.kids {
            match k {
                Node::Tag(k) => k.write(to),
                Node::Raw(s) => to.push_str(s),
            }
        }
        for s in ["</", &self.name, ">"] {
            to.push_str(s);
        }
    }
}

/// A piece that was read whole: what comes before its first mark, and it.
struct Piece {
    before: String,
    root: Tag,
}

/// How many marks may be one inside another.
const DEEP: usize = 64;

impl Piece {
    /// None where it is broken, and for one that brings its own rules: they can make a small file grow without end.
    fn read(s: &str) -> Option<Piece> {
        let (mut before, mut open, mut at) = (String::new(), Vec::<Tag>::new(), 0);
        while let Some(i) = s[at..].find('<').map(|i| i + at) {
            let mut raw = |text: &str, open: &mut Vec<Tag>| match open.last_mut() {
                Some(t) => t.kids.push(Node::Raw(text.to_owned())),
                None => before.push_str(text),
            };
            if i > at {
                raw(&s[at..i], &mut open);
            }
            let from = &s[i..];
            if let Some((_, end)) = [("<!--", "-->"), ("<?", "?>"), ("<![CDATA[", "]]>")].iter().find(|(b, _)| from.starts_with(b)) {
                at = i + from.find(end)? + end.len();
                raw(&s[i..at], &mut open);
                continue;
            }
            if from.starts_with("<!") {
                return None;
            }
            let mut quoted = None;
            let end = from.char_indices().find(|(_, c)| match (quoted, c) {
                (None, '>') => true,
                (None, '"' | '\'') => {
                    quoted = Some(*c);
                    false
                }
                (Some(q), c) if q == *c => {
                    quoted = None;
                    false
                }
                _ => false,
            })?.0;
            at = i + end + 1;
            let inside = &from[1..end];
            if let Some(name) = inside.strip_prefix('/') {
                let done = open.pop().filter(|t| t.name == name.trim_end())?;
                match open.last_mut() {
                    Some(t) => t.kids.push(Node::Tag(done)),
                    // What comes after it is only space.
                    None => return s[at..].trim().is_empty().then_some(Piece { before, root: done }),
                }
                continue;
            }
            let (inside, empty) = inside.strip_suffix('/').map_or((inside, false), |i| (i, true));
            let (name, mut rest) = inside.split_once(char::is_whitespace).unwrap_or((inside, ""));
            let mut tag = Tag { name: name.to_owned(), ..Tag::default() };
            while !rest.trim().is_empty() {
                let (n, after) = rest.split_once('=')?;
                let after = after.trim_start();
                let q = after.chars().next().filter(|c| matches!(c, '"' | '\''))?;
                let (v, more) = after[1..].split_once(q)?;
                tag.has.push((n.trim().to_owned(), if q == '\'' { v.replace('"', "&quot;") } else { v.to_owned() }));
                rest = more;
            }
            let deep = open.len();
            match open.last_mut() {
                Some(t) if empty => t.kids.push(Node::Tag(tag)),
                None if empty => return Some(Piece { before, root: tag }),
                _ if deep >= DEEP => return None,
                _ => open.push(tag),
            }
        }
        None
    }

    fn write(&self) -> String {
        let mut s = self.before.clone();
        self.root.write(&mut s);
        s
    }
}

/// The pieces that changed, by their names. The others are the ones of the file.
pub type Changed = BTreeMap<String, String>;

struct Book<'p> {
    pieces: &'p dyn Fn(&str) -> Option<String>,
    changed: Changed,
}

impl Book<'_> {
    fn load(&self, name: &str) -> Result<Option<Piece>, String> {
        (self.pieces)(name).map(|s| Piece::read(&s).ok_or_else(|| t(ODD))).transpose()
    }

    /// Where a part is, from the one that speaks of it: the one with this id, or all of this kind.
    fn parts(&self, from: &str, id: Option<&str>, kind: &str) -> Result<Vec<String>, String> {
        let (dir, name) = from.rsplit_once('/').unwrap_or(("", from));
        let Some(all) = self.load(&format!("{dir}/_rels/{name}.rels"))? else { return Ok(Vec::new()) };
        let is = |e: &&Tag| id.map_or_else(|| e.get("Type").ends_with(&format!("/{kind}")), |id| e.get("Id") == id);
        let place = |e: &Tag| {
            let to = e.get("Target");
            if let Some(whole) = to.strip_prefix('/') {
                return whole.to_owned();
            }
            let mut p: Vec<&str> = dir.split('/').collect();
            for s in to.split('/') {
                match s {
                    ".." => drop(p.pop()),
                    "." => {}
                    s => p.push(s),
                }
            }
            p.join("/")
        };
        Ok(all.root.of("Relationship").filter(is).map(place).collect())
    }
}

/// The words that are kept apart from the cells, read only when one is needed.
struct Words<'b> {
    book: &'b Book<'b>,
    all: Option<Vec<String>>,
}

impl Words<'_> {
    fn read(&mut self, c: Option<&Tag>) -> Result<String, String> {
        let Some(c) = c else { return Ok(String::new()) };
        if c.get("t") == "inlineStr" {
            return Ok(c.first("is").map(Tag::inner).unwrap_or_default());
        }
        let Some(v) = c.first("v").map(Tag::inner) else { return Ok(String::new()) };
        if c.get("t") != "s" {
            return Ok(v);
        }
        if self.all.is_none() {
            let at = self.book.parts("xl/workbook.xml", None, "sharedStrings")?;
            let all = at.first().map_or(Ok(None), |at| self.book.load(at))?;
            self.all = Some(all.map(|p| p.root.of("si").map(Tag::inner).collect()).unwrap_or_default());
        }
        Ok(v.trim().parse::<usize>().ok().and_then(|i| self.all.as_ref()?.get(i).cloned()).unwrap_or_default())
    }
}

fn row_of(r: &Tag) -> usize {
    r.get("r").parse().unwrap_or(0)
}

/// The one at this place, made there when it is not: Excel wants the lines and the cells in order.
fn placed<'t>(l: &'t mut Tag, name: &str, at: usize, id: &str, place: fn(&Tag) -> usize) -> Option<&'t mut Tag> {
    let (mut to, mut there) = (0, None);
    for (i, k) in l.kids.iter().enumerate() {
        let Node::Tag(k) = k else { continue };
        if !k.is(name) {
            continue;
        }
        match place(k) {
            n if n == at => {
                there = Some(i);
                break;
            }
            n if n < at => to = i + 1,
            _ => {}
        }
    }
    let i = there.unwrap_or_else(|| {
        let mut one = l.kin(name);
        one.set("r", id);
        l.drop("spans");
        l.kids.insert(to, Node::Tag(one));
        to
    });
    match l.kids.get_mut(i) {
        Some(Node::Tag(k)) => Some(k),
        _ => None,
    }
}

fn line(data: &mut Tag, y: usize) -> Result<&mut Tag, String> {
    placed(data, "row", y, &y.to_string(), row_of).ok_or_else(|| t(ODD))
}

fn cell_at<'t>(line: &'t mut Tag, at: &str) -> Result<&'t mut Tag, String> {
    placed(line, "c", spot(at).0, at, |c| spot(&c.get("r")).0).ok_or_else(|| t(ODD))
}

fn fill(c: &mut Tag, v: &str) {
    c.kids.retain(|k| !matches!(k, Node::Tag(k) if k.is("v") || k.is("is") || k.is("f")));
    c.drop("t");
    if v.is_empty() {
        return;
    }
    let n = day(v).map(|d| d as f64).or_else(|| number(v).map(|n| n.0));
    if let Some(n) = n {
        let mut e = c.kin("v");
        e.kids.push(Node::Raw(n.to_string()));
        c.kids.push(Node::Tag(e));
        return;
    }
    let safe: String = v.chars().filter(|k| (*k >= ' ' || *k == '\t') && !matches!(k, '\u{fffe}' | '\u{ffff}')).collect();
    c.set("t", "inlineStr");
    let (mut s, mut words) = (c.kin("is"), c.kin("t"));
    words.set("xml:space", "preserve");
    words.kids.push(Node::Raw(escaped(&safe)));
    s.kids.push(Node::Tag(words));
    c.kids.push(Node::Tag(s));
}

/// A table that ended in the last line now ends in the new one.
fn stretch(e: Option<&mut Tag>, end: usize, to: usize) -> bool {
    let Some(e) = e else { return false };
    let was = e.get("ref");
    let Some(m) = rx!(r"^([A-Z]+\d+:[A-Z]+)(\d+)$").caps(&was).filter(|m| group(m, 2) == end.to_string()) else { return false };
    e.set("ref", &format!("{}{to}", group(&m, 1)));
    true
}

/// What changes in the pieces of a spreadsheet. `sheet`: the name of the tab, empty for the first.
pub fn xlsx(pieces: &dyn Fn(&str) -> Option<String>, sheet: &str, op: &str, text: &str) -> Result<(Changed, Told), String> {
    const BOOK: &str = "xl/workbook.xml";
    let odd = || t(ODD);
    let (asked, mut told) = (asked(op, text)?, Told::default());
    let mut book = Book { pieces, changed: Changed::new() };
    let mut whole = book.load(BOOK)?.ok_or_else(odd)?;
    let tabs: Vec<&Tag> = whole.root.first("sheets").map(|s| s.of("sheet").filter(|s| s.get("state").is_empty()).collect()).unwrap_or_default();
    let want = plain(sheet).trim().to_owned();
    let one = if want.is_empty() { tabs.first() } else { tabs.iter().find(|s| plain(&s.get("name")).trim() == want) };
    let one = one.ok_or_else(|| format!("Não há essa aba. As que existem: {}.", tabs.iter().map(|s| s.get("name")).collect::<Vec<_>>().join(", ")))?;
    told.tab = one.get("name") + &if want.is_empty() && tabs.len() > 1 { t(" (a primeira)") } else { String::new() };
    let id = one.has.iter().find(|(n, _)| n.contains(':') && local(n) == "id").map(|x| decode(&x.1)).unwrap_or_default();
    let at = book.parts(BOOK, Some(&id), "")?.into_iter().next().ok_or_else(odd)?;
    let mut page = book.load(&at)?.ok_or_else(odd)?;
    let root = &mut page.root;
    if root.first("sheetProtection").is_some() {
        return Err(t("Essa aba está protegida, então não escrevo nela."));
    }
    let place = root.at("sheetData").ok_or_else(odd)?;
    let Node::Tag(mut data) = std::mem::replace(&mut root.kids[place], Node::Raw(String::new())) else { return Err(odd()) };
    named(&mut data);
    let mut words = Words { book: &book, all: None };
    let mut grown = None;
    if op == "trocar" {
        for r in &asked {
            let (x, y) = spot(&r[0]);
            if y > 1_048_576 || x > 16_384 {
                return Err(outside(&r[0]));
            }
            let c = cell_at(line(&mut data, y)?, &r[0])?;
            if c.first("f").is_some() {
                return Err(tr!("{} é uma conta da planilha. Não escrevo por cima de contas.", r[0]));
            }
            told.lines.push(swap(&r[0], &words.read(Some(c))?, &r[1]));
            fill(c, &r[1]);
        }
    } else {
        let mut full = Vec::new();
        for r in data.of("row").rev() {
            for c in r.of("c") {
                if c.first("f").is_some() || !words.read(Some(c))?.is_empty() {
                    full.push(r);
                    break;
                }
            }
            if full.len() == 2 {
                break;
            }
        }
        let (last, above) = (full.first(), full.get(1));
        let end = last.map_or(0, |r| row_of(r));
        let sums = |r: &Tag| r.of("c").filter(|c| c.first("f").is_some()).map(|c| spot(&c.get("r")).0).collect::<Vec<_>>();
        let over = above.map(|r| sums(r)).unwrap_or_default();
        if last.is_some_and(|r| sums(r).iter().any(|x| !over.contains(x))) {
            return Err(t("A última linha tem uma conta, que parece ser o total. Não escrevo embaixo dela: diga em que célula colocar."));
        }
        if end + asked.len() > 1_048_576 {
            return Err(t("Não cabe mais nada nessa aba."));
        }
        // The new ones look like the last one, when that is not the title.
        let like: Vec<(usize, String)> = last.filter(|_| above.is_some()).map(|r| r.of("c").map(|c| (spot(&c.get("r")).0, c.get("s"))).filter(|(_, s)| !s.is_empty()).collect()).unwrap_or_default();
        for (i, r) in asked.iter().enumerate() {
            let y = end + i + 1;
            let line = line(&mut data, y)?;
            for (x, v) in r.iter().enumerate().filter(|(_, v)| !v.is_empty()) {
                let c = cell_at(line, &format!("{}{y}", column(x + 1)))?;
                if let Some((_, s)) = like.iter().find(|(at, _)| *at == x + 1) {
                    c.set("s", s);
                }
                fill(c, v);
            }
            told.lines.push(r.join(" | "));
        }
        grown = (end > 0).then_some((end, end + asked.len()));
    }
    root.kids[place] = Node::Tag(data);
    if let Some((end, to)) = grown {
        // The table of Excel and the arrows of the filter go down with the new lines.
        stretch(root.first_mut("autoFilter"), end, to);
        for name in book.parts(&at, None, "table")? {
            let Some(mut k) = book.load(&name)? else { continue };
            if matches!(k.root.get("totalsRowCount").as_str(), "" | "0") && stretch(Some(&mut k.root), end, to) {
                stretch(k.root.first_mut("autoFilter"), end, to);
                book.changed.insert(name, k.write());
            }
        }
    }
    if let Some(i) = root.at("dimension") {
        root.kids.remove(i);
    }
    // The sums are worked out again when it opens.
    let whole_ = &mut whole.root;
    if whole_.at("calcPr").is_none() {
        let after = ["sheets", "functionGroups", "externalReferences", "definedNames"].iter().filter_map(|n| whole_.at(n)).max().map_or(0, |i| i + 1);
        let calc = whole_.kin("calcPr");
        whole_.kids.insert(after, Node::Tag(calc));
    }
    if let Some(calc) = whole_.first_mut("calcPr") {
        calc.set("fullCalcOnLoad", "1");
    }
    book.changed.insert(at, page.write());
    book.changed.insert(BOOK.to_owned(), whole.write());
    Ok((book.changed, told))
}

/// Some programs leave the names of the lines and of the cells out.
fn named(data: &mut Tag) {
    let mut y = 0;
    for k in &mut data.kids {
        let Node::Tag(r) = k else { continue };
        if !r.is("row") {
            continue;
        }
        y = r.get("r").parse().unwrap_or(y + 1);
        r.set("r", &y.to_string());
        let mut x = 0;
        for c in &mut r.kids {
            let Node::Tag(c) = c else { continue };
            if !c.is("c") {
                continue;
            }
            let at = c.get("r");
            x = if at.is_empty() { x + 1 } else { spot(&at).0 };
            if at.is_empty() {
                c.set("r", &format!("{}{y}", column(x)));
            }
        }
    }
}

// ---- what is written in a cell

/// The cells of each line. Between quotes, a separator is a letter like any other.
pub fn rows(text: &str) -> Vec<Vec<String>> {
    // A line of only marks is the ruler of a table.
    let ruler = |l: &str| l.chars().all(|c| c.is_whitespace() || matches!(c, '|' | ':' | '-'));
    let by = ['\t', ';', '|'].into_iter().find(|c| text.contains(*c));
    let l: Vec<&str> = text.split('\n').map(|l| if by == Some('|') { l.trim().trim_matches('|') } else { l.trim() }).filter(|l| !ruler(l)).collect();
    let by = by.unwrap_or(if l.iter().all(|l| l.contains(',')) { ',' } else { ';' });
    let cells = |l: &&str| {
        let (mut o, mut now, mut inside, mut c) = (Vec::new(), String::new(), false, l.chars().peekable());
        while let Some(x) = c.next() {
            match x {
                '"' if inside && c.peek() == Some(&'"') => {
                    c.next();
                    now.push('"');
                }
                '"' if inside || now.trim().is_empty() => inside = !inside,
                x if x == by && !inside => o.push(std::mem::take(&mut now).trim().to_owned()),
                x => now.push(x),
            }
        }
        o.push(now.trim().to_owned());
        o
    };
    l.iter().map(cells).collect()
}

/// "A1", "AB3".
pub fn cell(mut x: usize, y: usize) -> String {
    let mut s = String::new();
    loop {
        s.insert(0, char::from(b'A' + (x % 26) as u8));
        if x < 26 {
            return format!("{s}{y}");
        }
        x = x / 26 - 1;
    }
}

/// The number that a cell is, as it is written in the file, and how it is shown: 2 is money and 3 is a percentage. A code that begins
/// with zero, or a long one, is a text.
pub fn number(v: &str) -> Option<(f64, u8)> {
    let (v, money) = v.strip_prefix("R$").map_or((v, false), |r| (r.strip_prefix(' ').unwrap_or(r), true));
    let (v, share) = v.strip_suffix('%').map_or((v, false), |r| (r.strip_suffix(' ').unwrap_or(r), true));
    let bare = v.strip_prefix('-').unwrap_or(v);
    let digits = |s: &str| !s.is_empty() && s.bytes().all(|b| b.is_ascii_digit());
    if v.len() > 15 || bare.len() > 1 && bare.starts_with('0') && bare.as_bytes()[1].is_ascii_digit() {
        return None;
    }
    let (whole, after) = bare.split_once(',').map_or((bare, None), |(w, a)| (w, Some(a)));
    let l: Vec<&str> = whole.split('.').collect();
    let thousands = l.len() > 1 && l[0].len() < 4 && l[1..].iter().all(|p| p.len() == 3);
    let n = if after.is_none_or(digits) && l.iter().all(|p| digits(p)) && (l.len() == 1 || thousands) {
        format!("{}.{}", l.concat(), after.unwrap_or("0"))
    } else if after.is_none() && l.len() == 2 && l.iter().all(|p| digits(p)) {
        whole.to_owned()
    } else {
        return None;
    };
    let n: f64 = n.parse().ok()?;
    let n = if v.starts_with('-') { -n } else { n };
    Some(if share { (n / 100.0, 3) } else { (n, if money { 2 } else { 0 }) })
}

/// "30/12/2026", as the days that a sheet counts.
pub fn day(v: &str) -> Option<i64> {
    let p: Vec<&str> = v.split('/').collect();
    let [d, m, y] = p[..] else { return None };
    if (d.len(), m.len(), y.len()) != (2, 2, 4) {
        return None;
    }
    let n = |s: &str| s.bytes().all(|b| b.is_ascii_digit()).then(|| s.parse::<i64>().ok()).flatten();
    let at = Moment::new(n(y).filter(|y| *y > 1900)?, n(m)?, n(d)?, 0, 0)?;
    Some((at.seconds() - Moment::new(1899, 12, 30, 0, 0)?.seconds()) / 86_400)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_file_of_text_keeps_its_ways() {
        let was = "nome,cidade\r\nAna,S\u{e3}o Paulo\r\n\"Leo, o mais novo\",Santos";
        let old: Vec<u8> = was.chars().map(|c| u8::try_from(u32::from(c)).expect("a letter of Windows")).collect();
        let (now, told) = csv(&old, "acrescentar", "Lua Torta;Campinas, SP\n+55 11 0000;=x").expect("written");
        let read = |b: &[u8]| b.iter().map(|b| char::from(*b)).collect::<String>();
        assert_eq!(read(&now), format!("{was}\r\nLua Torta,\"Campinas, SP\"\r\n+55 11 0000,'=x\r\n"));
        assert_eq!(told.did("acrescentar", "lista.csv"), "Acrescentei 2 linhas em lista.csv. Para voltar, diga “desfaz os arquivos”.");
        let (now, told) = csv(&old, "trocar", "B3; Itu\nc2: 5").expect_err("there is no third column").split_once(' ').map(|x| (x.0.to_owned(), x.1.to_owned())).expect("words");
        assert_eq!((now.as_str(), told.as_str()), ("C2", "fica fora da tabela."));
        let (now, told) = csv(&old, "trocar", "$B$3 = Itu").expect("written");
        assert!(read(&now).ends_with("\"Leo, o mais novo\",Itu") && told.asks("lista.csv").contains("\n• B3: Santos → Itu\n"));
        assert!(csv(&old, "acrescentar", "a;b;c").is_err_and(|e| e.contains("2 colunas")) && csv(&old, "acrescentar", "江;b").is_err_and(|e| e.contains("letras")));
        assert_eq!(csv("\u{feff}a;b\n".as_bytes(), "acrescentar", "ã;€").map(|x| x.0), Ok("\u{feff}a;b\nã;€\n".as_bytes().to_vec()));
        assert!(csv(b"\xFF\xFEa", "acrescentar", "a").is_err() && csv(b"a;\"b\nc\"", "trocar", "A1; x").is_err() && csv(b"", "trocar", "A1; x").is_err());
        assert_eq!(csv(b"", "acrescentar", "a;b").map(|x| x.0), Ok(b"a;b\n".to_vec()));
    }

    #[test]
    fn a_piece_goes_out_as_it_came() {
        for s in ["<a/>", "<?xml version=\"1.0\"?>\n<x:a b=\"1 &gt; 0\" x:c=\"&#10;\"><!-- > --><b> oi &amp; </b><![CDATA[<z>]]><c/></x:a>"] {
            assert_eq!(Piece::read(s).map(|p| p.write()).as_deref(), Some(s));
        }
        assert_eq!(Piece::read("<a b='x\"y>'><c></c></a>\n").map(|p| p.write()).as_deref(), Some("<a b=\"x&quot;y>\"><c/></a>"));
        for s in ["", "oi", "<a>", "<a></b>", "<!DOCTYPE a><a/>", "<a b/>", "<a b=\"1/>", "<a/", "<a></a><b/>", &"<a>".repeat(100_000)] {
            assert!(Piece::read(s).is_none(), "{}", &s[..s.len().min(40)]);
        }
        assert_eq!((spot("AB12"), column(28), column(26), column(1)), ((28, 12), "AB".to_owned(), "Z".to_owned(), "A".to_owned()));
        assert_eq!((action("Adicionar"), action("corrigir"), action("apagar")), (Some("acrescentar"), Some("trocar"), None));
        assert!(meant("acrescenta a Bia na lista") && meant("troca o valor da luz") && !meant("como está a lista?"));
    }

    #[test]
    fn a_cell_is_a_number_a_day_or_a_text() {
        assert_eq!((number("R$ 1.234,50"), number("12%"), number("-3"), number("2.5")), (Some((1234.5, 2)), Some((0.12, 3)), Some((-3.0, 0)), Some((2.5, 0))));
        assert_eq!((number("0123"), number("1.23.4"), number("Ana"), number(""), number("1234567890123456"), number("0,5")), (None, None, None, None, None, Some((0.5, 0))));
        assert_eq!((day("30/12/2026"), day("31/02/2026"), day("1/2/2026"), day("aa/bb/cccc")), (Some(46_386), None, None, None));
        assert_eq!((cell(0, 1), cell(25, 2), cell(26, 3), cell(701, 4), cell(702, 5)), ("A1".into(), "Z2".into(), "AA3".into(), "ZZ4".into(), "AAA5".into()));
        assert_eq!(rows("nome;nota\n\"Ana; Lia\";\"diz \"\"oi\"\"\"\n\n"), [["nome", "nota"], ["Ana; Lia", "diz \"oi\""]]);
        assert_eq!(rows("a,b\n1,2"), [["a", "b"], ["1", "2"]]);
        assert_eq!(rows("| a | b |\n|---|:-:|\n| 1 | 2,5 |"), [["a", "b"], ["1", "2,5"]]);
    }
}
