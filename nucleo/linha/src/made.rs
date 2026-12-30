//! New documents out of plain text: `Papers.Make` of the C#. Word and Excel files are small packages of texts, written here without
//! packing them, and what is left is text as it is.
use crate::picture::crc;
use boxbox_agente::clock::Moment;
use std::fmt::Write;

/// The kinds that are made here, by what they are called.
pub fn kind(said: &str) -> Option<&'static str> {
    Some(match said.trim().trim_start_matches('.').to_lowercase().as_str() {
        "docx" | "doc" | "word" => "docx",
        "xlsx" | "xls" | "excel" | "planilha" => "xlsx",
        "csv" => "csv",
        "txt" | "texto" | "" => "txt",
        "md" => "md",
        _ => return None,
    })
}

pub fn bytes(kind: &str, text: &str) -> Vec<u8> {
    let text = text.replace("\r\n", "\n").replace('\r', "\n");
    let text = text.trim_matches('\n');
    let end = if cfg!(windows) { "\r\n" } else { "\n" };
    match kind {
        "docx" => docx(text),
        "xlsx" => xlsx(text),
        // Excel only knows that the letters are these when it begins like this.
        "csv" => format!("\u{feff}{}{end}", text.replace('\n', end)).into_bytes(),
        _ => format!("{}{end}", text.replace('\n', end)).into_bytes(),
    }
}

/// A package with the pieces as they are.
fn pack(pieces: &[(&str, String)]) -> Vec<u8> {
    let (mut all, mut list) = (Vec::new(), Vec::new());
    for (name, text) in pieces {
        let text = format!("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>{text}");
        let (at, size) = ((all.len() as u32).to_le_bytes(), (text.len() as u32).to_le_bytes());
        // The names have letters of any language, it is not packed, and it is of the first day that this can write.
        let head = [&[20, 0, 0, 8, 0, 0, 0, 0, 0x21, 0][..], &crc(text.as_bytes()).to_le_bytes(), &size, &size, &(name.len() as u16).to_le_bytes(), &[0, 0]].concat();
        list.extend([&b"PK\x01\x02\x14\x00"[..], &head, &[0; 10], &at, name.as_bytes()].concat());
        all.extend([&b"PK\x03\x04"[..], &head, name.as_bytes(), text.as_bytes()].concat());
    }
    let (at, many) = ((all.len() as u32).to_le_bytes(), (pieces.len() as u16).to_le_bytes());
    let end = [&b"PK\x05\x06\0\0\0\0"[..], &many, &many, &(list.len() as u32).to_le_bytes(), &at, &[0, 0]].concat();
    all.extend(list);
    all.extend(end);
    all
}

/// Safe inside of the marks.
fn safe(s: &str) -> String {
    let s: String = s.chars().filter(|c| *c >= ' ' && !matches!(c, '\u{fffe}' | '\u{ffff}') || *c == '\t').collect();
    s.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;").replace('"', "&quot;")
}

const TYPES: &str = "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>";
const KIND: &str = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

fn types(l: &[(&str, &str)]) -> String {
    let l: String = l.iter().map(|(name, kind)| format!("<Override PartName=\"/{name}\" ContentType=\"application/vnd.openxmlformats-officedocument.{kind}+xml\"/>")).collect();
    format!("{TYPES}{l}</Types>")
}

fn links(l: &[(&str, &str)]) -> String {
    let l: String = l.iter().enumerate().map(|(i, (kind, to))| format!("<Relationship Id=\"r{}\" Type=\"{KIND}{kind}\" Target=\"{to}\"/>", i + 1)).collect();
    format!("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">{l}</Relationships>")
}

/// What a line is, and what is left of it: a title, a smaller one, an item or the rest.
fn shape(line: &str) -> (&'static str, &str) {
    let l = line.trim_end();
    let marks = l.len() - l.trim_start_matches('#').len();
    if let Some(l) = l.strip_prefix("# ") {
        return ("<w:pStyle w:val=\"Heading1\"/>", l);
    }
    if (2..5).contains(&marks) && l[marks..].starts_with(' ') {
        return ("<w:pStyle w:val=\"Heading2\"/>", l[marks..].trim());
    }
    match ["- ", "* ", "• "].iter().find_map(|m| l.trim_start().strip_prefix(m)) {
        Some(l) => ("<w:pStyle w:val=\"ListBullet\"/><w:numPr><w:ilvl w:val=\"0\"/><w:numId w:val=\"1\"/></w:numPr>", l.trim()),
        None => ("", l),
    }
}

fn runs(line: &str) -> String {
    let p: Vec<&str> = line.split("**").collect();
    let run = |(i, s): (usize, &&str)| format!("<w:r>{}<w:t xml:space=\"preserve\">{}</w:t></w:r>", if i % 2 == 1 && i + 1 < p.len() { "<w:rPr><w:b/></w:rPr>" } else { "" }, safe(s));
    p.iter().enumerate().filter(|(_, s)| !s.is_empty()).map(run).collect()
}

const WORD: &str = " xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";

fn docx(text: &str) -> Vec<u8> {
    let mut b = format!("<w:document{WORD}><w:body>");
    for line in text.split('\n') {
        let (how, line) = shape(line);
        let _ = write!(b, "<w:p><w:pPr>{how}</w:pPr>{}</w:p>", runs(line));
    }
    b += "<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1417\" w:right=\"1417\" w:bottom=\"1417\" w:left=\"1417\" w:header=\"708\" w:footer=\"708\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>";
    let title = |id: &str, name: &str, before: u32, after: u32, level: u32, size: u32| format!("<w:style w:type=\"paragraph\" w:styleId=\"{id}\"><w:name w:val=\"{name}\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:pPr><w:keepNext/><w:spacing w:before=\"{before}\" w:after=\"{after}\"/><w:outlineLvl w:val=\"{level}\"/></w:pPr><w:rPr><w:b/><w:sz w:val=\"{size}\"/></w:rPr></w:style>");
    let styles = format!("<w:styles{WORD}><w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\" w:cs=\"Calibri\"/><w:sz w:val=\"22\"/><w:lang w:val=\"pt-BR\"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after=\"120\" w:line=\"276\" w:lineRule=\"auto\"/></w:pPr></w:pPrDefault></w:docDefaults><w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/></w:style>{}{}<w:style w:type=\"paragraph\" w:styleId=\"ListBullet\"><w:name w:val=\"List Bullet\"/><w:basedOn w:val=\"Normal\"/><w:pPr><w:spacing w:after=\"40\"/></w:pPr></w:style></w:styles>", title("Heading1", "heading 1", 240, 120, 0, 36), title("Heading2", "heading 2", 200, 80, 1, 27));
    pack(&[
        ("[Content_Types].xml", types(&[("word/document.xml", "wordprocessingml.document.main"), ("word/styles.xml", "wordprocessingml.styles"), ("word/numbering.xml", "wordprocessingml.numbering")])),
        ("_rels/.rels", links(&[("officeDocument", "word/document.xml")])),
        ("word/_rels/document.xml.rels", links(&[("styles", "styles.xml"), ("numbering", "numbering.xml")])),
        ("word/document.xml", b),
        ("word/numbering.xml", format!("<w:numbering{WORD}><w:abstractNum w:abstractNumId=\"0\"><w:lvl w:ilvl=\"0\"><w:start w:val=\"1\"/><w:numFmt w:val=\"bullet\"/><w:lvlText w:val=\"•\"/><w:lvlJc w:val=\"left\"/><w:pPr><w:ind w:left=\"567\" w:hanging=\"283\"/></w:pPr></w:lvl></w:abstractNum><w:num w:numId=\"1\"><w:abstractNumId w:val=\"0\"/></w:num></w:numbering>")),
        ("word/styles.xml", styles),
    ])
}

/// The cells of each line. Between quotes, a separator is a letter like any other.
fn rows(text: &str) -> Vec<Vec<String>> {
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
fn cell(mut x: usize, y: usize) -> String {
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
fn number(v: &str) -> Option<(f64, u8)> {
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
fn day(v: &str) -> Option<i64> {
    let p: Vec<&str> = v.split('/').collect();
    let [d, m, y] = p[..] else { return None };
    if (d.len(), m.len(), y.len()) != (2, 2, 4) {
        return None;
    }
    let n = |s: &str| s.bytes().all(|b| b.is_ascii_digit()).then(|| s.parse::<i64>().ok()).flatten();
    let at = Moment::new(n(y).filter(|y| *y > 1900)?, n(m)?, n(d)?, 0, 0)?;
    Some((at.seconds() - Moment::new(1899, 12, 30, 0, 0)?.seconds()) / 86_400)
}

fn xlsx(text: &str) -> Vec<u8> {
    const MAIN: &str = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    let rows = rows(text);
    let across = rows.iter().map(Vec::len).max().unwrap_or(1);
    let wide = |x: usize| rows.iter().filter_map(|r| r.get(x)).map(|c| c.chars().count() + 3).max().unwrap_or(10).clamp(8, 60);
    let mut b = format!("<worksheet xmlns=\"{MAIN}\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
    for x in 0..across {
        let _ = write!(b, "<col min=\"{0}\" max=\"{0}\" width=\"{1}\" customWidth=\"1\"/>", x + 1, wide(x));
    }
    b += "</cols><sheetData>";
    for (y, row) in rows.iter().enumerate() {
        let _ = write!(b, "<row r=\"{}\">", y + 1);
        for (x, v) in row.iter().enumerate().filter(|(_, v)| !v.is_empty()) {
            let at = cell(x, y + 1);
            let _ = match (number(v).filter(|_| y > 0), day(v).filter(|_| y > 0)) {
                (Some((n, how)), _) => write!(b, "<c r=\"{at}\" s=\"{how}\"><v>{n}</v></c>"),
                (_, Some(d)) => write!(b, "<c r=\"{at}\" s=\"4\"><v>{d}</v></c>"),
                _ => write!(b, "<c r=\"{at}\" t=\"inlineStr\" s=\"{}\"><is><t xml:space=\"preserve\">{}</t></is></c>", u8::from(y == 0), safe(v)),
            };
        }
        b += "</row>";
    }
    b += "</sheetData>";
    if rows.len() > 1 {
        let _ = write!(b, "<autoFilter ref=\"A1:{}\"/>", cell(across - 1, rows.len()));
    }
    b += "</worksheet>";
    let form = |n: u32, bold: u32, how: &str| format!("<xf numFmtId=\"{n}\" fontId=\"{bold}\" fillId=\"0\" borderId=\"0\" xfId=\"0\"{how}/>");
    let shown = " applyNumberFormat=\"1\"";
    let forms = [form(0, 0, ""), form(0, 1, " applyFont=\"1\""), form(164, 0, shown), form(10, 0, shown), form(14, 0, shown)].concat();
    pack(&[
        ("[Content_Types].xml", types(&[("xl/workbook.xml", "spreadsheetml.sheet.main"), ("xl/worksheets/sheet1.xml", "spreadsheetml.worksheet"), ("xl/styles.xml", "spreadsheetml.styles")])),
        ("_rels/.rels", links(&[("officeDocument", "xl/workbook.xml")])),
        ("xl/_rels/workbook.xml.rels", links(&[("worksheet", "worksheets/sheet1.xml"), ("styles", "styles.xml")])),
        ("xl/workbook.xml", format!("<workbook xmlns=\"{MAIN}\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Planilha\" sheetId=\"1\" r:id=\"r1\"/></sheets></workbook>")),
        ("xl/styles.xml", format!("<styleSheet xmlns=\"{MAIN}\"><numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"&quot;R$&quot;\\ #,##0.00\"/></numFmts><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"5\">{forms}</cellXfs></styleSheet>")),
        ("xl/worksheets/sheet1.xml", b),
    ])
}

#[cfg(test)]
mod tests {
    use super::*;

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
