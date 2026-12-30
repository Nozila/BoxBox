//! The text of a web page without menus, scripts and decoration: the class Page of src/Cook.cs. Read in one pass, because a page
//! comes from anybody and may be written to keep an expression busy.
use crate::rx::rx;
use boxbox_guarda::text::units;

/// The names of the letters from 160 to 255, in order.
const LATIN: &str = "nbsp iexcl cent pound curren yen brvbar sect uml copy ordf laquo not shy reg macr deg plusmn sup2 sup3 acute micro para middot cedil sup1 ordm raquo frac14 frac12 frac34 iquest Agrave Aacute Acirc Atilde Auml Aring AElig Ccedil Egrave Eacute Ecirc Euml Igrave Iacute Icirc Iuml ETH Ntilde Ograve Oacute Ocirc Otilde Ouml times Oslash Ugrave Uacute Ucirc Uuml Yacute THORN szlig agrave aacute acirc atilde auml aring aelig ccedil egrave eacute ecirc euml igrave iacute icirc iuml eth ntilde ograve oacute ocirc otilde ouml divide oslash ugrave uacute ucirc uuml yacute thorn yuml";
const OTHERS: [(&str, char); 30] = [
    ("amp", '&'), ("lt", '<'), ("gt", '>'), ("quot", '"'), ("apos", '\''), ("ndash", '–'), ("mdash", '—'), ("lsquo", '‘'),
    ("rsquo", '’'), ("sbquo", '‚'), ("ldquo", '“'), ("rdquo", '”'), ("bdquo", '„'), ("bull", '•'), ("hellip", '…'), ("euro", '€'),
    ("trade", '™'), ("minus", '−'), ("ensp", '\u{2002}'), ("emsp", '\u{2003}'), ("thinsp", '\u{2009}'), ("zwnj", '\u{200C}'),
    ("zwj", '\u{200D}'), ("larr", '←'), ("uarr", '↑'), ("rarr", '→'), ("darr", '↓'), ("le", '≤'), ("ge", '≥'), ("asymp", '≈'),
];

fn letter(name: &str) -> Option<char> {
    if let Some(n) = name.strip_prefix('#') {
        let code = match n.strip_prefix(['x', 'X']) {
            Some(hex) => u32::from_str_radix(hex, 16).ok()?,
            None => n.parse().ok()?,
        };
        return char::from_u32(code).filter(|c| *c != '\0');
    }
    let latin = || LATIN.split(' ').position(|n| n == name).and_then(|i| char::from_u32(160 + i as u32));
    OTHERS.iter().find(|(n, _)| *n == name).map(|(_, c)| *c).or_else(latin)
}

pub(crate) fn once(s: &str) -> String {
    let (mut out, mut left) = (String::with_capacity(s.len()), s);
    while let Some(at) = left.find('&') {
        out.push_str(&left[..at]);
        left = &left[at..];
        // The longest name has eight letters, and a number as many.
        let end = left.bytes().take(12).position(|b| b == b';');
        match end.and_then(|end| Some((end, letter(&left[1..end])?))) {
            Some((end, c)) => {
                out.push(c);
                left = &left[end + 1..];
            }
            None => {
                out.push('&');
                left = &left[1..];
            }
        }
    }
    out + left
}

/// Twice, because some sites encode twice: "&amp;eacute;".
fn decode(s: &str) -> String {
    once(&once(s))
}

fn spaced(s: &str) -> String {
    s.split_whitespace().collect::<Vec<_>>().join(" ")
}

/// The name of the tag that begins here, in small letters: "/p" when it ends one. `low` is the page in small letters.
fn tag(low: &str) -> &str {
    let from = usize::from(low.starts_with("</")) + 1;
    let long = low[from.min(low.len())..].bytes().take_while(u8::is_ascii_alphanumeric).count();
    &low[1.min(low.len())..(from + long).min(low.len())]
}

/// Without these things and what is in them, up to the first end of each.
fn without(html: &str, names: &[&str]) -> String {
    let low = html.to_ascii_lowercase();
    let (mut out, mut from, mut at) = (String::with_capacity(html.len()), 0, 0);
    // One that never ends stays, and is not looked for again.
    let mut open: Vec<&str> = Vec::new();
    while let Some(i) = low[at..].find('<').map(|i| i + at) {
        at = i + 1;
        let name = tag(&low[i..]);
        if !names.contains(&name) || open.contains(&name) {
            continue;
        }
        match low[i..].find(&format!("</{name}>")) {
            Some(end) => {
                out.push_str(&html[from..i]);
                out.push(' ');
                at = i + end + name.len() + 3;
                from = at;
            }
            None => open.push(names.iter().find(|n| **n == name).copied().unwrap_or("")),
        }
    }
    out + &html[from..]
}

fn uncommented(html: &str) -> String {
    let (mut out, mut left) = (String::with_capacity(html.len()), html);
    while let Some((a, b)) = left.split_once("<!--") {
        let Some((_, after)) = b.split_once("-->") else { break };
        out.push_str(a);
        out.push(' ');
        left = after;
    }
    out + left
}

/// The page with each tag changed into a space, or into the end of a line where `ends` says so for its place and its name.
fn stripped(html: &str, low: &str, ends: &mut dyn FnMut(usize, &str) -> bool) -> String {
    let (mut text, mut at) = (String::with_capacity(html.len() / 2), 0);
    let flat = |s: &str| s.replace(['\n', '\r'], " ");
    let last = low.rfind('>').unwrap_or(0);
    while let Some(i) = low[at..].find('<').map(|i| i + at).filter(|i| *i < last) {
        text.push_str(&flat(&html[at..i]));
        let Some(end) = low[i..].find('>').filter(|e| *e > 1) else {
            text.push('<');
            at = i + 1;
            continue;
        };
        text.push(if ends(i, tag(&low[i..])) { '\n' } else { ' ' });
        at = i + end + 1;
    }
    text + &flat(&html[at..])
}

/// The words between the tags, one line for each block, up to `most` letters.
fn prose(html: &str, most: usize) -> String {
    let low = html.to_ascii_lowercase();
    let (last_row, mut row) = (low.rfind("</tr>").unwrap_or(0), false);
    let text = stripped(html, &low, &mut |i, name| {
        match name {
            // A line of a table stays in one line.
            "tr" => row = i < last_row,
            "/tr" => row = false,
            _ => {}
        }
        let block = matches!(name, "br" | "/p" | "/div" | "/li" | "/h1" | "/h2" | "/h3" | "/h4" | "/h5" | "/h6");
        block && !row || matches!(name, "/tr" | "/blockquote" | "/section" | "/article")
    });
    let (mut out, mut size, mut last) = (String::new(), 0, String::new());
    for raw in decode(&text).split('\n') {
        let line = spaced(raw);
        if units(&line) < 3 || line == last {
            continue;
        }
        if !out.is_empty() {
            out.push('\n');
            size += 1;
        }
        out.push_str(&line);
        size += units(&line);
        last = line;
        if size > most {
            return format!("{}…", cut(&out, most).trim_end());
        }
    }
    out
}

/// The first letters of a text, as .NET counts them.
pub(crate) fn cut(s: &str, most: usize) -> &str {
    let mut size = 0;
    let end = s.char_indices().find(|(_, c)| {
        size += c.len_utf16();
        size > most
    });
    end.map_or(s, |(i, _)| &s[..i])
}

/// A piece of text of a page without its tags, on one line.
pub(crate) fn clean(s: &str) -> String {
    spaced(&decode(&rx!("<[^>]+>").swap(s, " ")))
}

/// A piece of text of a page, with its letters in place of their names.
pub fn plain_text(s: &str) -> String {
    spaced(&once(s))
}

pub fn title(html: &str) -> String {
    let low = html.to_ascii_lowercase();
    let mut at = 0;
    while let Some(i) = low[at..].find("<title").map(|i| i + at) {
        at = i + 6;
        if tag(&low[i..]) != "title" {
            continue;
        }
        let Some(from) = low[i..].find('>').map(|e| i + e + 1) else { break };
        let Some(to) = low[from..].find("</title>").map(|e| from + e) else { break };
        return spaced(&decode(&stripped(&html[from..to], &low[from..to], &mut |_, _| false)));
    }
    String::new()
}

/// What the page says: its article when it has one, or everything that is not a menu.
pub fn read(html: &str, most: usize) -> String {
    let s = uncommented(&without(html, &["script", "style", "noscript", "svg", "iframe", "canvas", "template", "head"]));
    let low = s.to_ascii_lowercase();
    for name in ["article", "main"] {
        let begins = low.match_indices(&format!("<{name}")).map(|(i, _)| i).find(|i| tag(&low[*i..]) == name);
        let ends = low.rfind(&format!("</{name}>"));
        if let (Some(a), Some(b)) = (begins, ends.filter(|b| begins.is_some_and(|a| a < *b))) {
            let t = prose(&s[a..b], most);
            if units(&t) >= 350 {
                return t;
            }
        }
    }
    prose(&without(&s, &["nav", "footer", "header", "aside", "form", "menu", "dialog"]), most)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn menus_and_scripts_are_not_what_a_page_says() {
        let html = "<html><head><title>Horta &amp;amp; Cia</title></head><body><nav>Início<p>Vagas</p></nav><script>if (a < b) x('</p>')</script><!-- <p>oculto</p> --><h1>Feira</h1><table><tr><td><p>Alface</p></td><td>R$ 4</td></tr><tr><td>Couve</td></tr></table><p>A&ccedil;&#227;o&nbsp;boa</p><p>Ação boa</p></body></html>";
        assert_eq!(title(html), "Horta & Cia");
        assert_eq!(read(html, 900), "Feira\nAlface R$ 4\nCouve\nAção boa");
    }

    #[test]
    fn a_page_that_is_cut_or_never_ends_is_still_read() {
        assert_eq!(read("<p>Primeira linha</p><script>nunca acaba <p>dentro</p>", 900), "Primeira linha\nnunca acaba dentro");
        assert_eq!(read("a < b e <", 900), "a < b e <");
        assert_eq!(read("<p>Primeira linha</p><p>Segunda linha</p>", 16), "Primeira linha\nS…");
        for many in ["<script><tr><nav", "<<", "<!--<title>&"] {
            let many = many.repeat(60_000);
            assert!(units(&read(&many, 900)) < 1000 && title(&many).is_empty());
        }
        assert_eq!((title("sem nada"), title("<title>aberto"), read("&amp;lt;b&amp;gt; &naoexiste; &#x1F331;", 90)), (String::new(), String::new(), "<b> &naoexiste; 🌱".to_owned()));
    }
}
