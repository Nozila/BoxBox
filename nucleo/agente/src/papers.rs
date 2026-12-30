//! What is written in a document of Word, a spreadsheet and a presentation: Papers of src/Papers.cs, with its limits. Whoever opens
//! the file gives the pieces of it by their names; here they are only text, and nothing in them is run or fetched.
use crate::clock::Moment;
use crate::page::once as decode;
use crate::rx::{group, rx};
use boxbox_guarda::text::units;

/// How big a file may be and how much of one piece of it is read.
pub const BIGGEST: u64 = 40 << 20;
pub const PIECE: usize = 16 << 20;

/// A piece by its name, like "word/document.xml". None when there is none.
pub type Pieces<'a> = &'a dyn Fn(&str) -> Option<String>;

/// The text of a file of this kind, up to so many letters. An error when it is broken.
pub fn read(kind: &str, pieces: Pieces, most: usize) -> Option<Result<String, Broken>> {
    let all = match kind {
        "docx" => Ok(word(pieces)),
        "xlsx" => sheets(pieces, most * 2),
        "pptx" => Ok(slides(pieces)),
        _ => return None,
    };
    Some(all.map(|s| tidy(&s, most)))
}

/// The file is not what its name says.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Broken;

/// Without what is only space, and cut where it is too long.
pub fn tidy(s: &str, most: usize) -> String {
    let s = rx!(r"[ \t]+").swap(s, " ");
    let s = rx!(r"\n\s*\n\s*\n+").swap(&s, "\n\n");
    let s = s.trim();
    if units(s) <= most {
        return s.to_owned();
    }
    let mut n = 0;
    let end = s.char_indices().find(|(_, c)| {
        n += c.len_utf16();
        n > most
    });
    format!("{}\n(continua: o arquivo é maior do que eu leio de uma vez)", &s[..end.map_or(s.len(), |(i, _)| i)])
}

fn bare(xml: &str) -> String {
    decode(&rx!("<[^>]+>").swap(xml, ""))
}

fn word(pieces: Pieces) -> String {
    let s = pieces("word/document.xml").unwrap_or_default();
    bare(&rx!("</w:p>|<w:br/>").swap(&s, "\n").replace("<w:tab/>", "\t").replace("</w:tc>", " | ").replace("\n | ", " | "))
}

fn slides(pieces: Pieces) -> String {
    let all = (1..=200).map_while(|i| Some((i, pieces(&format!("ppt/slides/slide{i}.xml"))?)));
    all.map(|(i, s)| format!("Slide {i}\n{}\n", bare(&s.replace("</a:p>", "\n")))).collect()
}

/// What comes in a tag: the name without its prefix, what is written in it, and whether it opens, ends or both.
struct Tag<'x> {
    name: &'x str,
    has: &'x str,
    ends: bool,
    empty: bool,
}

impl Tag<'_> {
    fn get(&self, name: &str) -> Option<String> {
        let mut rest = self.has;
        while let Some((n, after)) = rest.split_once('=') {
            let after = after.trim_start();
            let quote = after.chars().next().filter(|c| matches!(c, '"' | '\''))?;
            let (value, more) = after[1..].split_once(quote)?;
            if n.trim() == name {
                return Some(decode(value));
            }
            rest = more;
        }
        None
    }
}

/// The tags of a piece, each with the text that comes right after it. An error where it is broken, and for a file that brings its own
/// rules: they can make a small one grow without end.
struct Reader<'x>(&'x str);

impl<'x> Iterator for Reader<'x> {
    type Item = Result<(Tag<'x>, String), Broken>;

    fn next(&mut self) -> Option<Self::Item> {
        loop {
            let at = self.0.find('<')?;
            let from = &self.0[at..];
            let skip = |mark: &str| from.find(mark).map(|i| i + mark.len());
            if from.starts_with("<!--") || from.starts_with("<?") {
                let Some(end) = skip(if from.starts_with("<?") { "?>" } else { "-->" }) else { return self.over() };
                self.0 = &from[end..];
                continue;
            }
            if from.starts_with("<!") {
                return self.over();
            }
            let Some(end) = skip(">") else { return self.over() };
            let inside = &from[1..end - 1];
            let (inside, ends) = inside.strip_prefix('/').map_or((inside, false), |i| (i, true));
            let (inside, empty) = inside.strip_suffix('/').map_or((inside, false), |i| (i, true));
            let (name, has) = inside.split_once(|c: char| c.is_whitespace()).unwrap_or((inside, ""));
            self.0 = &from[end..];
            let text = &self.0[..self.0.find('<').unwrap_or(self.0.len())];
            return Some(Ok((Tag { name: name.rsplit(':').next().unwrap_or(name), has, ends, empty }, decode(text))));
        }
    }
}

impl Reader<'_> {
    fn over<T>(&mut self) -> Option<Result<T, Broken>> {
        self.0 = "";
        Some(Err(Broken))
    }
}

fn number(s: &str) -> Option<f64> {
    let s = s.trim();
    s.parse::<f64>().ok().filter(|n| n.is_finite() && s.bytes().all(|b| b.is_ascii_digit() || b"+-.eE".contains(&b)))
}

/// "1234,5", with up to ten places and no more digits than a number of the computer really has.
fn plain(o: f64) -> String {
    let o: f64 = format!("{o:.14e}").parse().unwrap_or(o);
    let whole = if o.abs() < 1.0 { 1 } else { o.abs().log10().floor() as usize + 1 };
    let s = format!("{o:.*}", 10.min(15usize.saturating_sub(whole)));
    let s = if s.contains('.') { s.trim_end_matches('0').trim_end_matches('.') } else { &s };
    if s == "-0" { "0".to_owned() } else { s.replace('.', ",") }
}

/// The days since the last but one of 1899, as spreadsheets count them.
fn date(o: f64) -> String {
    let ms = (o * 86_400_000.0 + 0.5) as i64;
    let t = Moment::since((ms - 25_569 * 86_400_000).div_euclid(1000));
    let (y, m, d) = t.date();
    let day = format!("{d:02}/{m:02}/{y:04}");
    match t.seconds_of_day() {
        _ if o < 1.0 => t.hour(),
        s if s < 1 => day,
        _ => format!("{day} {}", t.hour()),
    }
}

/// Which of the styles are of a date.
fn dates(styles: &str) -> Vec<bool> {
    let own: Vec<(String, bool)> = rx!(r"<numFmt\b[^>]*>")
        .all(styles)
        .iter()
        .filter_map(|m| {
            let (id, code) = (rx!(r#"numFmtId="(\d+)""#).caps(group(m, 0))?, rx!(r#"formatCode="([^"]*)""#).caps(group(m, 0))?);
            let code = rx!(r#"\[[^\]]*\]|"[^"]*""#).swap(&decode(group(&code, 1)), "");
            Some((group(&id, 1).to_owned(), rx!("(?i)[dy]|h:|mm").hit(&code)))
        })
        .collect();
    let all = rx!(r"(?s)<cellXfs\b.*?</cellXfs>").caps(styles);
    let all = all.as_ref().map_or("", |m| group(m, 0));
    let is = |id: &str| {
        let n: u32 = id.parse().unwrap_or(0);
        (14..=22).contains(&n) || (45..=47).contains(&n) || own.iter().rev().find(|(i, _)| i == id).is_some_and(|(_, d)| *d)
    };
    rx!(r#"<xf\b[^>]*numFmtId="(\d+)""#).all(all).iter().map(|m| is(group(m, 1))).collect()
}

/// "C7" is in the third column. 0 when it does not say.
fn column(at: &str) -> usize {
    at.bytes().take_while(u8::is_ascii_uppercase).take(6).fold(0, |n, c| n * 26 + usize::from(c - b'A') + 1)
}

/// The cells, a line for each row, with dates written as dates.
fn sheets(pieces: Pieces, most: usize) -> Result<String, Broken> {
    let of = |name: &str| pieces(name).unwrap_or_default();
    let words: Vec<String> = rx!(r"(?s)<si\b[^>]*>(.*?)</si>|<si/>").all(&of("xl/sharedStrings.xml")).iter().map(|m| bare(&rx!(r"(?s)<rPh\b.*?</rPh>").swap(group(m, 1), ""))).collect();
    let names: Vec<String> = rx!(r#"<sheet\b[^>]*\bname="([^"]*)""#).all(&of("xl/workbook.xml")).iter().map(|m| decode(group(m, 1))).collect();
    let dates = dates(&of("xl/styles.xml"));
    let (mut b, mut left) = (String::new(), most);
    for n in 1..=60 {
        let Some(s) = pieces(&format!("xl/worksheets/sheet{n}.xml")).filter(|_| left > 0) else { break };
        let head = format!("{}Planilha {}\n", if n > 1 { "\n" } else { "" }, names.get(n - 1).cloned().unwrap_or_else(|| n.to_string()));
        left = left.saturating_sub(units(&head));
        b.push_str(&head);
        let (mut col, mut style, mut kind, mut first) = (0, 0, None::<String>, true);
        for tag in Reader(&s) {
            let (tag, text) = tag?;
            let was = b.len();
            let bar = |first: &mut bool| if std::mem::replace(first, false) { "" } else { " | " };
            match (tag.name, tag.ends) {
                ("row", ends) if ends || tag.empty => {
                    // An empty row is only one tag, and says nothing.
                    if ends {
                        b.push('\n');
                        (col, first) = (0, true);
                    }
                }
                ("c", false) => {
                    kind = tag.get("t");
                    style = tag.get("s").and_then(|s| s.parse().ok()).unwrap_or(0);
                    let at = Some(column(&tag.get("r").unwrap_or_default())).filter(|n| *n > 0).unwrap_or(col + 1);
                    while col + 1 < at && col < 200 {
                        b.push_str(bar(&mut first));
                        col += 1;
                    }
                    col = at;
                    if tag.empty {
                        b.push_str(bar(&mut first));
                    }
                }
                ("v" | "t", false) => {
                    let text = match kind.as_deref() {
                        Some("s") => text.trim().parse::<usize>().ok().and_then(|i| words.get(i).cloned()).unwrap_or(text),
                        Some("b") => if text == "1" { "sim" } else { "não" }.to_owned(),
                        None => match number(&text) {
                            Some(o) if dates.get(style) == Some(&true) && (0.0..2_958_465.0).contains(&o) => date(o),
                            Some(o) => plain(o),
                            None => text,
                        },
                        _ => text,
                    };
                    b.push_str(bar(&mut first));
                    b.push_str(&text.replace('\n', " "));
                }
                _ => {}
            }
            left = left.saturating_sub(units(&b[was..]));
            if left == 0 {
                break;
            }
        }
    }
    Ok(b)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_number_is_written_as_a_person_does() {
        let all: Vec<String> = [1234.5, 0.12, -8.5, 0.1 + 0.2, 1e20, -0.0, 1_234_567.123_456_789_1, 7.0, 1e-12].into_iter().map(plain).collect();
        assert_eq!(all, ["1234,5", "0,12", "-8,5", "0,3", "100000000000000000000", "0", "1234567,12345679", "7", "0"]);
        assert_eq!((date(46_359.0), date(46_359.75), date(0.5)), ("03/12/2026".to_owned(), "03/12/2026 18:00".to_owned(), "12:00".to_owned()));
        assert_eq!((column("C7"), column("AA1"), column("7"), column("")), (3, 27, 0, 0));
    }

    #[test]
    fn what_is_broken_or_brings_its_own_rules_is_not_read() {
        let of = |s: &'static str| read("xlsx", &move |n| (n == "xl/worksheets/sheet1.xml").then(|| s.to_owned()), 900).expect("a kind");
        assert_eq!(of("<!DOCTYPE x [<!ENTITY a \"aaaa\">]><row><c><v>&a;</v></c></row>"), Err(Broken));
        assert_eq!(of("<row><c><v>1</v></c></row><c"), Err(Broken));
        assert_eq!(of("<row><c r=\"C1\"><v>1</v></c></row>").as_deref(), Ok("Planilha 1\n | | 1"));
        assert!(read("exe", &|_| None, 9).is_none());
        assert_eq!(tidy("a  b\t c\n\n\n \nd", 90), "a b c\n\nd");
        assert!(tidy("ãããã", 2).starts_with("ãã\n(continua"));
    }
}
