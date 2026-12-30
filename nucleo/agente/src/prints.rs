//! A plain A4 document in PDF, with the letters that every reader of PDF already has, and how wide each of those letters is. Papers.PdfOut
//! of src/Papers.cs, with the bold words, the title and the numbers of the pages.
use crate::cells::latin;
use crate::lang::t;
use std::fmt::Write;

/// How wide the letters of Helvetica are, in thousandths of the size, from the space on, in the order of the letters of Windows. Arial
/// and Liberation Sans have the same widths.
const THIN: [u16; 224] = [
    278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
    556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
    1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
    667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
    333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
    556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584, 350,
    556, 350, 222, 556, 333, 1000, 556, 556, 333, 1000, 667, 333, 1000, 350, 611, 350,
    350, 222, 222, 333, 333, 350, 556, 1000, 333, 1000, 500, 333, 944, 350, 500, 667,
    278, 333, 556, 556, 556, 556, 260, 556, 333, 737, 370, 556, 584, 333, 737, 333,
    400, 584, 333, 333, 333, 556, 537, 278, 333, 333, 365, 556, 834, 834, 834, 611,
    667, 667, 667, 667, 667, 667, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
    722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
    556, 556, 556, 556, 556, 556, 889, 500, 556, 556, 556, 556, 278, 278, 278, 278,
    556, 556, 556, 556, 556, 556, 556, 584, 611, 556, 556, 556, 556, 500, 556, 500,
];
const FAT: [u16; 224] = [
    278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
    556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
    975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
    667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
    333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
    611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584, 350,
    556, 350, 278, 556, 500, 1000, 556, 556, 333, 1000, 667, 333, 1000, 350, 611, 350,
    350, 278, 278, 500, 500, 350, 556, 1000, 333, 1000, 556, 333, 944, 350, 500, 667,
    278, 333, 556, 556, 556, 556, 280, 556, 333, 737, 370, 556, 584, 333, 737, 333,
    400, 584, 333, 333, 333, 611, 556, 278, 333, 333, 365, 556, 834, 834, 834, 611,
    722, 722, 722, 722, 722, 722, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
    722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
    556, 556, 556, 556, 556, 556, 889, 556, 556, 556, 556, 556, 278, 278, 278, 278,
    611, 611, 611, 611, 611, 611, 611, 584, 611, 611, 611, 611, 611, 556, 611, 556,
];

/// How wide a text is with letters of this size.
pub fn width(s: &str, size: f64, bold: bool) -> f64 {
    let one = |c: char| match latin(c) {
        Some(b @ 32..) => f64::from((if bold { FAT } else { THIN })[usize::from(b) - 32]),
        // Of another alphabet: those of the far East are as wide as they are tall.
        _ if u32::from(c) >= 0x2E80 => 1000.0,
        _ => 600.0,
    };
    s.chars().map(one).sum::<f64>() * size / 1000.0
}

/// What a line is, and what is left of it: 1 and 2 are titles, 3 an item and 0 the rest.
pub fn shape(line: &str) -> (u8, &str) {
    let l = line.trim_end();
    let marks = l.len() - l.trim_start_matches('#').len();
    if let Some(l) = l.strip_prefix("# ") {
        return (1, l);
    }
    if (2..5).contains(&marks) && l[marks..].starts_with(' ') {
        return (2, l[marks..].trim());
    }
    match ["- ", "* ", "• "].iter().find_map(|m| l.trim_start().strip_prefix(m)) {
        Some(l) => (3, l.trim()),
        None => (0, l),
    }
}

/// A sign that these letters do not have, in the ones that they do.
fn known(s: &str) -> String {
    s.chars().filter(|c| !matches!(u32::from(*c), 0xFE00..=0xFE0F | 0x200B..=0x200F | 0x2060 | 0xFEFF)).map(|c| match c {
        '→' | '⇒' | '➜' => "->".to_owned(),
        '←' => "<-".to_owned(),
        '≤' => "<=".to_owned(),
        '≥' => ">=".to_owned(),
        '≠' => "!=".to_owned(),
        '≈' => "~".to_owned(),
        '−' | '‐' | '‑' | '‒' | '―' => "-".to_owned(),
        '✓' | '✔' | '✅' => "[x]".to_owned(),
        '☐' | '□' => "[ ]".to_owned(),
        '●' | '▪' | '◦' | '‣' => "•".to_owned(),
        '\u{2009}' | '\u{202f}' | '\u{2002}' | '\u{2003}' => " ".to_owned(),
        c if !c.is_alphabetic() && latin(c).is_none() => String::new(),
        c => c.to_string(),
    }).collect()
}

const HIGH: f64 = 842.0;
const EDGE: f64 = 71.0;
const LEFT: f64 = 71.0;
const RIGHT: f64 = 524.0;

/// A stretch of a line, all of it with the same letters.
type Run = (String, bool);

fn long(l: &[Run], size: f64) -> f64 {
    l.iter().map(|(s, b)| width(s, size, *b)).sum()
}

/// The lines that fit in this room. A word that does not fit by itself is cut.
fn lines(text: &[Run], size: f64, room: f64) -> Vec<Vec<Run>> {
    let (mut all, mut now): (Vec<Vec<Run>>, Vec<Run>) = (Vec::new(), Vec::new());
    let push = |l: &mut Vec<Run>, s: &str, bold: bool| match l.last_mut() {
        Some(r) if r.1 == bold => r.0 += s,
        _ => l.push((s.to_owned(), bold)),
    };
    // Each word goes with the spaces before it, and what is glued to it in bold is of the same word.
    let mut words: Vec<Vec<Run>> = vec![Vec::new()];
    for (s, bold) in text {
        for piece in s.split_inclusive(' ') {
            if let Some(w) = words.last_mut() {
                push(w, piece, *bold);
            }
            if piece.ends_with(' ') {
                words.push(Vec::new());
            }
        }
    }
    let bare = |w: &[Run]| {
        let mut w = w.to_vec();
        if let Some(r) = w.last_mut() {
            r.0.truncate(r.0.trim_end().len());
        }
        w
    };
    for word in words.into_iter().filter(|w| !w.is_empty()) {
        let had = long(&now, size);
        if had > 0.0 && had + long(&bare(&word), size) > room {
            all.push(bare(&now));
            now.clear();
        }
        for (s, bold) in word {
            for c in s.chars() {
                if c != ' ' && !now.is_empty() && long(&now, size) + width(&c.to_string(), size, bold) > room {
                    all.push(bare(&now));
                    now.clear();
                }
                push(&mut now, c.encode_utf8(&mut [0; 4]), bold);
            }
        }
    }
    all.push(bare(&now));
    all
}

fn runs(l: &str, all: bool) -> Vec<Run> {
    let p: Vec<&str> = l.split("**").collect();
    p.iter().enumerate().filter(|(_, s)| !s.is_empty()).map(|(i, s)| ((*s).to_owned(), all || i % 2 == 1 && i + 1 < p.len())).collect()
}

/// The words as the file has them, between its marks.
fn quoted(s: &str) -> Vec<u8> {
    let mut o = vec![b'('];
    for b in s.chars().map(|c| latin(c).filter(|b| *b >= 32).unwrap_or(b'?')) {
        if b"\\()".contains(&b) {
            o.push(b'\\');
        }
        o.push(b);
    }
    o.push(b')');
    o
}

fn put(page: &mut Vec<u8>, l: &[Run], size: f64, x: f64, y: f64) {
    let mut s = format!("BT {x:.2} {y:.2} Td").into_bytes();
    for (words, bold) in l.iter().filter(|r| !r.0.is_empty()) {
        s.extend(format!(" /F{} {size} Tf ", if *bold { 2 } else { 1 }).bytes());
        s.extend(quoted(words));
        s.extend(b" Tj");
    }
    s.extend(b" ET\n");
    page.extend(s);
}

/// The file. An error when the text is of an alphabet that these letters do not write.
pub fn pdf(text: &str) -> Result<Vec<u8>, String> {
    let text = known(&text.replace('\t', "    "));
    if text.chars().filter(|c| c.is_alphabetic() && latin(*c).is_none()).count() > 0 {
        return Err(t("Em PDF eu ainda não escrevo as letras desse alfabeto. Em Word (docx) eu escrevo."));
    }
    let (mut pages, mut y) = (Vec::<Vec<u8>>::new(), 0.0);
    let mut title = None::<String>;
    let rows: Vec<&str> = text.split('\n').collect();
    for (i, raw) in rows.iter().enumerate() {
        let (kind, l) = shape(raw);
        let bold = matches!(kind, 1 | 2);
        let size = match kind {
            1 => 20.0,
            2 => 14.0,
            _ => 11.0,
        };
        if bold {
            title.get_or_insert_with(|| l.replace("**", ""));
        }
        let (high, left) = (size * 1.42, if kind == 3 { LEFT + 15.0 } else { LEFT });
        if bold && !pages.is_empty() {
            y -= size * 0.5;
        }
        let all = lines(&runs(l, bold), size, RIGHT - left);
        // A title does not stay alone at the end of a page.
        let need = if bold && i + 1 < rows.len() { high * all.len() as f64 + 32.0 } else { high };
        for (n, line) in all.iter().enumerate() {
            if pages.is_empty() || y - (if n == 0 { need } else { high }) < EDGE {
                pages.push(Vec::new());
                y = HIGH - EDGE;
            }
            y -= high;
            let Some(page) = pages.last_mut() else { continue };
            if kind == 3 && n == 0 {
                put(page, &[("•".to_owned(), false)], size, LEFT + 3.0, y);
            }
            if !line.is_empty() {
                put(page, line, size, left, y);
            }
        }
        y -= if kind == 3 { 2.0 } else { 5.0 };
    }
    let many = pages.len();
    if many > 1 {
        for (i, page) in pages.iter_mut().enumerate() {
            let n = format!("{}/{many}", i + 1);
            let x = (595.0 - width(&n, 9.0, false)) / 2.0;
            put(page, &[(n, false)], 9.0, x, 36.0);
        }
    }
    Ok(file(&pages, title.as_deref().unwrap_or("")))
}

fn file(pages: &[Vec<u8>], title: &str) -> Vec<u8> {
    let (mut o, mut at) = (b"%PDF-1.4\n%\xE2\xE3\xCF\xD3\n".to_vec(), Vec::new());
    let mut thing = |s: &[u8]| {
        at.push(o.len());
        o.extend(format!("{} 0 obj\n", at.len()).bytes());
        o.extend(s);
        o.extend(b"\nendobj\n");
    };
    thing(b"<< /Type /Catalog /Pages 2 0 R >>");
    let kids: Vec<String> = (0..pages.len()).map(|i| format!("{} 0 R", 6 + i * 2)).collect();
    thing(format!("<< /Type /Pages /Kids [ {} ] /Count {} >>", kids.join(" "), pages.len()).as_bytes());
    for font in ["Helvetica", "Helvetica-Bold"] {
        thing(format!("<< /Type /Font /Subtype /Type1 /BaseFont /{font} /Encoding /WinAnsiEncoding >>").as_bytes());
    }
    thing(&[b"<< /Producer (Box Box) /Title ", &quoted(title)[..], b" >>"].concat());
    for (i, page) in pages.iter().enumerate() {
        thing(format!("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {} 0 R >>", 7 + i * 2).as_bytes());
        thing(&[format!("<< /Length {} >>\nstream\n", page.len()).as_bytes(), page, b"\nendstream"].concat());
    }
    let start = o.len();
    let mut end = format!("xref\n0 {}\n0000000000 65535 f \n", at.len() + 1);
    for n in &at {
        let _ = writeln!(end, "{n:010} 00000 n ");
    }
    let _ = write!(end, "trailer\n<< /Size {} /Root 1 0 R /Info 5 0 R >>\nstartxref\n{start}\n%%EOF\n", at.len() + 1);
    o.extend(end.bytes());
    o
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_words_fit_and_nothing_is_lost() {
        assert!((width("Ana", 1000.0, false) - 1779.0).abs() < 0.1 && width("Ana", 10.0, true) > width("Ana", 10.0, false) && width("江", 10.0, false) > 9.9);
        let text = [("um texto **forte, e que continua** até o fim ".repeat(9), 60.0), ("palavraenormesemespaco".repeat(12), 40.0), ("curto".to_owned(), 300.0)];
        for (s, room) in text {
            let all = lines(&runs(&s, false), 11.0, room);
            assert!(all.iter().all(|l| long(l, 11.0) <= room + 0.01), "{all:?}");
            let flat = |s: &str| s.replace([' ', '*'], "");
            assert_eq!(flat(&all.iter().flatten().map(|r| r.0.clone()).collect::<String>()), flat(&s));
        }
        assert_eq!(lines(&runs("a **b**", false), 11.0, 100.0), [[("a ".to_owned(), false), ("b".to_owned(), true)]]);
    }

    #[test]
    fn a_file_whose_places_are_right() {
        let text = format!("# Relatório (final) \\\n\n## Contas\n- Luz → R$ 120,50\n- **Água**: 80 €\n{}", "Uma linha comum do texto, que fala de coisas.\n".repeat(90));
        let b = pdf(&text).expect("a file");
        let s: String = b.iter().map(|b| char::from(*b)).collect();
        assert!(s.starts_with("%PDF-1.4\n") && s.contains("/Title (Relat\u{f3}rio \\(final\\) \\\\)") && s.contains("(Luz -> R$ 120,50)") && s.contains("(1/3)"), "{}", &s[..900]);
        let from: usize = s.rsplit("startxref\n").next().and_then(|s| s.lines().next()).and_then(|n| n.parse().ok()).expect("where the list is");
        assert!(s[..from].is_ascii() || b[from..].starts_with(b"xref"));
        let list = std::str::from_utf8(&b[from..]).expect("plain letters");
        for (i, l) in list.lines().skip(3).take_while(|l| l.ends_with(" n ")).enumerate() {
            let at: usize = l[..10].parse().expect("a place");
            assert!(b[at..].starts_with(format!("{} 0 obj", i + 1).as_bytes()), "{l}");
        }
        assert!(pdf("").is_ok_and(|b| b.ends_with(b"%%EOF\n")) && pdf("Привет").is_err() && pdf("ok 👍").is_ok());
        assert_eq!((shape("### x "), shape("  * y"), shape("#x"), shape("##### z")), ((2, "x"), (3, "y"), (0, "#x"), (0, "##### z")));
    }
}
