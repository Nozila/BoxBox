//! Opens a file that the person named and gives what is written in it. Documents of Word, spreadsheets and presentations are small
//! packages: the pieces are taken out here, each with a limit, and nothing is written on the disk. What each one says is of
//! [`boxbox_agente::papers`]. A file comes from anybody, so every size that it tells is checked.
use crate::pdf;
use crate::picture::{crc, packed, raw};
use boxbox_agente::papers::{read as written, tidy, BIGGEST, PIECE};
use std::collections::BTreeMap;
use std::fmt::Write;
use std::path::Path;

/// How many letters are given at once.
const MOST: usize = 100_000;
const TEXTS: [&str; 6] = ["txt", "md", "csv", "srt", "log", "json"];
pub const KINDS: &str = "Leio texto, Word (.docx), Excel (.xlsx), PowerPoint (.pptx) e PDF.";
const BROKEN: &str = "O arquivo está danificado, ou não é do tipo que o nome diz.";

fn two(b: &[u8], at: usize) -> Option<usize> {
    Some(usize::from(u16::from_le_bytes(b.get(at..at + 2)?.try_into().ok()?)))
}

fn four(b: &[u8], at: usize) -> Option<usize> {
    usize::try_from(u32::from_le_bytes(b.get(at..at + 4)?.try_into().ok()?)).ok()
}

/// Where a package ends: that is 22 bytes, and a note may come after it.
fn tail(b: &[u8]) -> Option<usize> {
    let from = b.len().checked_sub(22)?;
    (from.saturating_sub(0xFFFF)..=from).rev().find(|i| b[*i..].starts_with(b"PK\x05\x06"))
}

/// A package, by the list at its end.
struct Pack<'b> {
    b: &'b [u8],
    list: Vec<(String, Piece)>,
}

#[derive(Clone, Copy)]
struct Piece {
    how: usize,
    small: usize,
    big: usize,
    at: usize,
}

impl<'b> Pack<'b> {
    fn open(b: &'b [u8]) -> Option<Pack<'b>> {
        let end = tail(b)?;
        let (many, mut at) = (two(b, end + 10)?, four(b, end + 16)?);
        let mut list = Vec::new();
        for _ in 0..many {
            if !b.get(at..)?.starts_with(b"PK\x01\x02") {
                return None;
            }
            let (name, more, note) = (two(b, at + 28)?, two(b, at + 30)?, two(b, at + 32)?);
            let locked = two(b, at + 8)? & 1 == 1;
            let piece = Piece { how: if locked { 99 } else { two(b, at + 10)? }, small: four(b, at + 20)?, big: four(b, at + 24)?, at: four(b, at + 42)? };
            list.push((String::from_utf8_lossy(b.get(at + 46..at + 46 + name)?).into_owned(), piece));
            at += 46 + name + more + note;
        }
        Some(Pack { b, list })
    }

    /// None when it is not there; an empty error when it cannot be opened.
    fn get(&self, name: &str) -> Option<Result<String, ()>> {
        let piece = self.list.iter().find(|(n, _)| n == name)?.1;
        Some(self.take(piece).map(|b| String::from_utf8_lossy(b.strip_prefix(b"\xEF\xBB\xBF").unwrap_or(&b)).into_owned()).ok_or(()))
    }

    fn take(&self, p: Piece) -> Option<Vec<u8>> {
        let head = self.b.get(p.at..).filter(|h| h.starts_with(b"PK\x03\x04"))?;
        let from = 30 + two(head, 26)? + two(head, 28)?;
        let data = head.get(from..from.checked_add(p.small)?)?;
        match p.how {
            0 => Some(data[..data.len().min(PIECE)].to_vec()),
            8 => raw(data, PIECE),
            _ => None,
        }
    }
}

/// The pieces of a package, to be changed: none of them may come by half. The second answer is why it cannot be done.
pub fn pieces<T>(b: &[u8], what: impl FnOnce(&dyn Fn(&str) -> Option<String>) -> Result<T, String>) -> Result<T, String> {
    let pack = Pack::open(b).ok_or(BROKEN)?;
    let bad = std::cell::Cell::new(false);
    let piece = |name: &str| {
        let p = pack.list.iter().find(|(n, _)| n == name)?.1;
        let all = pack.take(p).filter(|b| b.len() == p.big && b.len() < PIECE).and_then(|b| String::from_utf8(b).ok());
        bad.set(bad.get() || all.is_none());
        all.map(|s| s.strip_prefix('\u{feff}').map_or_else(|| s.clone(), str::to_owned))
    };
    let done = what(&piece);
    if bad.get() { Err(BROKEN.to_owned()) } else { done }
}

/// The same package with these pieces changed. The others go as they are, without being opened. None when it is not one.
pub fn changed(b: &[u8], new: &BTreeMap<String, String>) -> Option<Vec<u8>> {
    let end = tail(b)?;
    let (many, mut at) = (two(b, end + 10)?, four(b, end + 16)?);
    let (mut all, mut list) = (Vec::with_capacity(b.len()), Vec::new());
    for _ in 0..many {
        let one = b.get(at..).filter(|h| h.starts_with(b"PK\x01\x02"))?;
        let (name, more, note) = (two(one, 28)?, two(one, 30)?, two(one, 32)?);
        let called = one.get(46..46 + name)?;
        let (mut head, small, from) = (one.get(6..28)?.to_vec(), four(one, 20)?, four(one, 42)?);
        // One of those that are too big for this kind of list.
        if [small, four(one, 24)?, from].contains(&0xFFFF_FFFF) {
            return None;
        }
        let squeezed;
        let data = if let Some(text) = std::str::from_utf8(called).ok().and_then(|n| new.get(n)) {
            // Without what goes around it in a picture.
            let whole = packed(text.as_bytes());
            squeezed = whole.get(2..whole.len().checked_sub(4)?)?.to_vec();
            head[4..6].copy_from_slice(&8u16.to_le_bytes());
            head[10..14].copy_from_slice(&crc(text.as_bytes()).to_le_bytes());
            head[14..18].copy_from_slice(&u32::try_from(squeezed.len()).ok()?.to_le_bytes());
            head[18..22].copy_from_slice(&u32::try_from(text.len()).ok()?.to_le_bytes());
            &squeezed[..]
        } else {
            let old = b.get(from..).filter(|h| h.starts_with(b"PK\x03\x04"))?;
            let start = 30 + two(old, 26)? + two(old, 28)?;
            old.get(start..start.checked_add(small)?)?
        };
        // The sizes are in front of it now, and not after.
        head[2] &= !8;
        let place = u32::try_from(all.len()).ok()?.to_le_bytes();
        let sizes = [&u16::try_from(name).ok()?.to_le_bytes()[..], &[0, 0]].concat();
        all.extend([&b"PK\x03\x04"[..], &head, &sizes, called, data].concat());
        list.extend([&one[..6], &head, &sizes, &[0, 0], one.get(34..42)?, &place, called].concat());
        at += 46 + name + more + note;
    }
    let (place, many) = (u32::try_from(all.len()).ok()?.to_le_bytes(), u16::try_from(many).ok()?.to_le_bytes());
    let end = [&b"PK\x05\x06\0\0\0\0"[..], &many, &many, &u32::try_from(list.len()).ok()?.to_le_bytes(), &place, &[0, 0]].concat();
    all.extend(list);
    all.extend(end);
    Some(all)
}

fn package(kind: &str, b: &[u8], most: usize) -> Result<String, String> {
    let pack = Pack::open(b).ok_or(BROKEN)?;
    let bad = std::cell::Cell::new(false);
    let pieces = |name: &str| pack.get(name)?.map_err(|()| bad.set(true)).ok();
    let said = written(kind, &pieces, most).ok_or(KINDS)?.map_err(|_| BROKEN)?;
    if bad.get() { Err(BROKEN.to_owned()) } else { Ok(said) }
}

/// As it says in its first bytes, or as almost all of them are.
fn plain(b: &[u8]) -> String {
    let wide = |b: &[u8], of: fn([u8; 2]) -> u16| String::from_utf16_lossy(&b.as_chunks::<2>().0.iter().map(|c| of(*c)).collect::<Vec<_>>());
    match b {
        [0xFF, 0xFE, rest @ ..] => wide(rest, u16::from_le_bytes),
        [0xFE, 0xFF, rest @ ..] => wide(rest, u16::from_be_bytes),
        _ => String::from_utf8_lossy(b.strip_prefix(b"\xEF\xBB\xBF").unwrap_or(b)).into_owned(),
    }
}

/// Its name says that it is of a kind that is read here.
pub fn reads(file: &Path) -> bool {
    let kind = file.extension().unwrap_or_default().to_string_lossy().to_lowercase();
    TEXTS.contains(&kind.as_str()) || ["docx", "xlsx", "pptx", "pdf"].contains(&kind.as_str())
}

/// What is written in it, or why that is not known.
pub fn read(file: &Path) -> Result<String, String> {
    let kind = file.extension().unwrap_or_default().to_string_lossy().to_lowercase();
    if !reads(file) {
        let mut why = "Ainda não leio esse tipo de arquivo".to_owned();
        if !kind.is_empty() {
            let _ = write!(why, " (.{kind})");
        }
        return Err(format!("{why}. {KINDS}"));
    }
    let size = match std::fs::metadata(file) {
        Ok(m) if m.is_file() => m.len(),
        Ok(_) => return Err("Isso não é um arquivo.".to_owned()),
        Err(e) => return Err(format!("Não consegui abrir esse arquivo: {e}")),
    };
    if size > BIGGEST {
        return Err("O arquivo é grande demais: passa de 40 MB.".to_owned());
    }
    let b = std::fs::read(file).map_err(|e| format!("Não consegui ler esse arquivo: {e}"))?;
    let said = match kind.as_str() {
        "pdf" => return pdf::read(&b),
        k if TEXTS.contains(&k) => tidy(&plain(&b), MOST),
        k => package(k, &b, MOST)?,
    };
    Ok(if said.is_empty() { "(sem texto)".to_owned() } else { said })
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A package with these pieces, each one squeezed or not.
    fn pack(pieces: &[(&str, &str, bool)]) -> Vec<u8> {
        let (mut b, mut list) = (Vec::new(), Vec::new());
        for (name, text, squeezed) in pieces {
            let all = packed(text.as_bytes());
            // Without what goes around it in a picture.
            let data = if *squeezed { &all[2..all.len() - 4] } else { text.as_bytes() };
            let mut head = vec![20u8, 0, 0, 0, if *squeezed { 8 } else { 0 }, 0, 0, 0, 0, 0, 0, 0, 0, 0];
            head.extend((data.len() as u32).to_le_bytes());
            head.extend((text.len() as u32).to_le_bytes());
            head.extend((name.len() as u16).to_le_bytes());
            head.extend([0, 0]);
            list.extend([b"PK\x01\x02\x14\x00".as_slice(), &head, &[0; 10], &(b.len() as u32).to_le_bytes(), name.as_bytes()].concat());
            b.extend([b"PK\x03\x04".as_slice(), &head, name.as_bytes(), data].concat());
        }
        let at = b.len() as u32;
        let many = (pieces.len() as u16).to_le_bytes();
        b.extend(&list);
        b.extend([b"PK\x05\x06\0\0\0\0".as_slice(), &many, &many, &(list.len() as u32).to_le_bytes(), &at.to_le_bytes(), &[0, 0]].concat());
        b
    }

    #[test]
    fn a_document_and_a_spreadsheet_are_read() {
        let doc = "<w:document><w:body><w:p><w:r><w:t>Orçamento &lt;da&gt; viagem</w:t></w:r></w:p><w:tbl><w:tr><w:tc><w:p><w:t>Hotel</w:t></w:p></w:tc><w:tc><w:p><w:t>três noites</w:t></w:p></w:tc></w:tr></w:tbl></w:body></w:document>";
        for squeezed in [true, false] {
            let b = pack(&[("[Content_Types].xml", "<x/>", squeezed), ("word/document.xml", doc, squeezed)]);
            assert_eq!(package("docx", &b, 900).as_deref(), Ok("Orçamento <da> viagem\nHotel | três noites |"));
        }
        let sheet = r#"<worksheet><sheetData><row r="1"><c r="A1" t="s"><v>0</v></c><c r="B1" t="b"><v>1</v></c></row><row r="2"><c r="A2" s="1"><v>46359</v></c><c r="C2"><f>1+1</f><v>1234.5</v></c></row></sheetData></worksheet>"#;
        let b = pack(&[
            ("xl/sharedStrings.xml", "<sst><si><t>Dia &amp; item</t><rPh><t>x</t></rPh></si></sst>", true),
            ("xl/workbook.xml", r#"<workbook><sheets><sheet name="Gastos" sheetId="1"/></sheets></workbook>"#, true),
            ("xl/styles.xml", r#"<styleSheet><cellXfs count="2"><xf numFmtId="0"/><xf numFmtId="14"/></cellXfs></styleSheet>"#, true),
            ("xl/worksheets/sheet1.xml", sheet, true),
        ]);
        assert_eq!(package("xlsx", &b, 900).as_deref(), Ok("Planilha Gastos\nDia & item | sim\n03/12/2026 | | 1234,5"));
        let b = pack(&[("ppt/slides/slide1.xml", "<p><a:p><a:t>Aula de </a:t><a:t>hoje</a:t></a:p></p>", true)]);
        assert_eq!(package("pptx", &b, 900).as_deref(), Ok("Slide 1\nAula de hoje"));
    }

    #[test]
    fn only_the_piece_that_changed_is_another() {
        let b = pack(&[("a.xml", "<a/>", true), ("word/document.xml", "<w:t>horta</w:t></w:p>", true), ("c.bin", "x", false)]);
        let new = BTreeMap::from([("word/document.xml".to_owned(), "<w:t>pomar</w:t></w:p>".to_owned())]);
        let now = changed(&b, &new).expect("a package");
        let get = |b: &[u8], n: &str| pieces(b, |p| p(n).ok_or_else(String::new));
        assert_eq!((get(&now, "a.xml").as_deref(), get(&now, "c.bin").as_deref(), get(&now, "word/document.xml").as_deref()), (Ok("<a/>"), Ok("x"), Ok("<w:t>pomar</w:t></w:p>")));
        assert_eq!(package("docx", &now, 900).as_deref(), Ok("pomar"));
        assert_eq!(changed(&now, &BTreeMap::new()).as_deref(), Some(&now[..]));
        for cut in 0..b.len() {
            let mut b = b.clone();
            b[cut] ^= 0xFF;
            let _ = (changed(&b, &new), changed(&b[..cut], &new), get(&b, "a.xml"));
        }
    }

    #[test]
    fn a_package_that_lies_ends_in_an_error() {
        let good = pack(&[("word/document.xml", &"<w:t>horta</w:t></w:p>".repeat(400), true)]);
        assert!(package("docx", &good, 90_000).is_ok());
        for cut in (0..good.len()).step_by(3) {
            let _ = package("docx", &good[..cut], 900);
            let mut b = good.clone();
            b[cut] ^= 0xFF;
            let _ = package("docx", &b, 900);
        }
        assert_eq!(package("docx", b"isto nao e o que o nome diz", 900), Err(BROKEN.to_owned()));
        // The method of a piece that is closed with a password.
        let mut b = good.clone();
        let at = b.windows(4).position(|w| w == b"PK\x01\x02").expect("the list");
        b[at + 8] = 1;
        assert_eq!(package("docx", &b, 900), Err(BROKEN.to_owned()));
        assert_eq!((plain(b"\xFF\xFEa\0\xE3\0"), plain(b"\xEF\xBB\xBFoi")), ("aã".to_owned(), "oi".to_owned()));
        assert!(read(Path::new("lua.exe")).is_err_and(|e| e.contains("(.exe)")) && read(Path::new("nao-existe.docx")).is_err());
    }
}
