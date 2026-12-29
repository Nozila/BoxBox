//! Text the way the rules compare it, and the places where the regular expressions of Rust and of .NET do not agree.
//!
//! 1. `\w` and `\b`: .NET counts letters, non-spacing marks, decimal digits and connectors, one UTF-16 unit at a time. Rust
//!    also counts circled letters, Roman numerals, spacing marks and everything above U+FFFF. "𝐱pagar" has a word border for
//!    .NET and none for Rust, so [`seen`] turns those characters into one that is a letter for neither.
//! 2. `$`: .NET also accepts it before a last line break, Rust does not. [`net`] writes what .NET means.
//! 3. Look-ahead does not exist in Rust. The only one, in the total of a purchase, became two steps in `guard::total`.
//! 4. Ignoring capitals: Rust takes "ſ" for "s", .NET does not. What refuses uses the wider one, what allows only ASCII.
use regex::Regex;
use std::borrow::Cow;
use std::sync::LazyLock;
use unicode_normalization::UnicodeNormalization;

/// What .NET calls a letter of a word.
const WORD: &str = r"\p{L}\p{Mn}\p{Nd}\p{Pc}";
static MARKS: LazyLock<Regex> = LazyLock::new(|| fixed(r"[\p{Mn}&&[\x{0}-\x{FFFF}]]+"));
static ODD: LazyLock<Regex> = LazyLock::new(|| {
    fixed(&format!(
        r"[\x{{10000}}-\x{{10FFFF}}]|[\w&&[^{WORD}\x{{200C}}\x{{200D}}]]"
    ))
});
static JOINS: LazyLock<Regex> = LazyLock::new(|| {
    fixed(&format!(
        r"^[[{WORD}\x{{200C}}\x{{200D}}]&&[\x{{0}}-\x{{FFFF}}]]$"
    ))
});
static HIDDEN: LazyLock<Regex> = LazyLock::new(|| fixed(r"[\p{Cf}\p{Cc}]+"));
static WORDS: LazyLock<Regex> = LazyLock::new(|| fixed(r"[\p{L}\p{Nd}]+"));
static SPACES: LazyLock<Regex> = LazyLock::new(|| fixed(r"\s+"));

/// Only for expressions written in this crate, and all of them are built by the tests: nothing from outside gets here.
fn fixed(pattern: &str) -> Regex {
    Regex::new(pattern).expect("expression of this crate")
}

/// An expression written for .NET, with the same meaning here. Its text has to go through [`seen`].
pub(crate) fn net(pattern: &str) -> Regex {
    let (mut out, mut class) = (String::with_capacity(pattern.len() + 32), false);
    let mut chars = pattern.chars();
    while let Some(c) = chars.next() {
        match c {
            '\\' => match chars.next() {
                Some('w') if class => out.push_str(WORD),
                Some('w') => out.push_str(&format!("[{WORD}]")),
                Some('W') if !class => out.push_str(&format!("[^{WORD}]")),
                Some(other) => out.extend(['\\', other]),
                None => out.push('\\'),
            },
            '$' if !class => out.push_str(r"\n?\z"),
            _ => {
                class = c == '[' || class && c != ']';
                out.push(c);
            }
        }
    }
    fixed(&out)
}

/// The text with every character that only Rust takes for a letter of a word changed into U+FFFD, one for each UTF-16 unit.
pub(crate) fn seen(s: &str) -> Cow<'_, str> {
    ODD.replace_all(s, |m: &regex::Captures| "\u{FFFD}".repeat(units(&m[0])))
}

/// How long .NET says it is.
pub(crate) fn units(s: &str) -> usize {
    s.encode_utf16().count()
}

/// Without accents or capitals: `Talk.Plain`.
pub fn plain(s: &str) -> String {
    let split: String = whole(s).nfd().collect();
    let bare = MARKS.replace_all(&split, "");
    bare.chars().map(lower).nfc().collect()
}

/// A character that does not exist makes Windows refuse the whole text. The C# then takes out everything that could be the
/// reason, and so does this.
fn whole(s: &str) -> Cow<'_, str> {
    let missing = |c: char| matches!(c, '\u{FDD0}'..='\u{FDEF}') || c as u32 & 0xFFFE == 0xFFFE;
    if !s.contains(missing) {
        return Cow::Borrowed(s);
    }
    let keep = |c: &char| (*c as u32) < 0xFFF0 && !missing(*c);
    Cow::Owned(s.chars().filter(keep).collect())
}

/// One character for one character, like `char.ToLowerInvariant`.
fn lower(c: char) -> char {
    let mut l = c.to_lowercase();
    match (l.next(), l.next()) {
        (Some(one), None) if (c as u32) < 0x10000 => one,
        _ => c,
    }
}

/// The words, without accents or capitals: `Talk.Words`.
pub fn words(s: &str) -> Vec<String> {
    let p = plain(s);
    let found = WORDS.find_iter(&seen(&p)).map(|m| m.as_str().to_owned());
    found.collect()
}

/// In one line and at most `most` units long: `Spot.Short`.
pub(crate) fn short(s: &str, most: usize) -> String {
    let line = SPACES.replace_all(s, " ").trim().to_owned();
    if units(&line) <= most {
        return line;
    }
    let (mut out, mut size) = (String::new(), 0);
    for c in line.chars() {
        size += c.len_utf16();
        if size >= most {
            break;
        }
        out.push(c);
    }
    out + "…"
}

/// Without the characters that cannot be seen. `StartsWith` and `EndsWith` of .NET skip several of them.
pub(crate) fn visible(s: &str) -> Cow<'_, str> {
    HIDDEN.replace_all(s, "")
}

/// Whether `what` is in the text as whole words, like `\b` on both sides in .NET.
pub(crate) fn has_word(text: &str, what: &str) -> bool {
    let joins = |c: Option<char>| c.is_some_and(|c| JOINS.is_match(c.encode_utf8(&mut [0; 4])));
    let edge = |i: usize| {
        let (a, b) = text.split_at(i);
        joins(a.chars().next_back()) != joins(b.chars().next())
    };
    let starts = text.char_indices().map(|(i, _)| i);
    !what.is_empty()
        && starts
            .filter(|&i| text[i..].starts_with(what))
            .any(|i| edge(i) && edge(i + what.len()))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn hit(p: &str, s: &str) -> bool {
        net(p).is_match(&seen(s))
    }

    /// Each answer was read from .NET Framework 4.
    #[test]
    fn borders_are_the_ones_of_dotnet() {
        for before in ["\u{1D431}", "\u{24D0}", "\u{2167}", "\u{903}", " ", "\u{AD}"] {
            assert!(hit(r"\bpagar\b", &format!("{before}pagar")), "{before:?}");
        }
        for before in ["\u{200D}", "\u{200C}", "ç", "9", "_"] {
            assert!(!hit(r"\bpagar\b", &format!("{before}pagar")), "{before:?}");
        }
    }

    #[test]
    fn end_accepts_a_last_line_break() {
        assert!(hit("^cmd$", "cmd\n") && !hit("^cmd$", "cmd\n\n") && !hit("^cmd$", "cmd x"));
        assert!(hit(r"[^\d$€]\$", "a$"), "a $ inside brackets is a $");
    }

    #[test]
    fn never_list_uses_the_same_borders() {
        assert!(has_word("o banco azul", "banco") && has_word("banco", "banco"));
        assert!(!has_word("bancos", "banco") && has_word("bancos banco", "banco"));
        assert!(!has_word("ação", "a") && !has_word("x", ""));
        assert!(has_word("a.b (x)", "a.b"), "nothing in it is an expression");
    }

    #[test]
    fn short_never_cuts_a_character_in_half() {
        assert_eq!(short("  a \n b  ", 10), "a b");
        assert_eq!(short("abcdef", 4), "abc…");
        assert_eq!(short("ab😀cd", 4), "ab…");
    }
}
