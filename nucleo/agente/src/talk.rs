//! Everyday Portuguese as words, numbers and amounts of money, without any model: `Talk` of src/Talk.cs. The English of the
//! program turns the sentence into Portuguese before it gets here, in english.rs.
use crate::lang::{en, t};
use crate::rx::{group, rx};
use boxbox_guarda::text::{composed, plain};
use rust_decimal::{Decimal, RoundingStrategy};
use std::collections::HashMap;
use std::sync::LazyLock;

/// One word of what was said: as it was written, without accents or capitals, and what was written between it and the last.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Word {
    pub raw: String,
    pub n: String,
    pub before: String,
}

impl Word {
    pub fn digit(&self) -> bool {
        self.raw.starts_with(|c: char| c.is_ascii_digit())
    }
}

/// The word at a place, "" after the end.
pub(crate) fn at(t: &[Word], i: usize) -> &str {
    t.get(i).map_or("", |w| w.n.as_str())
}

/// The word at a place is one of these. False after the end.
pub(crate) fn one_of(t: &[Word], i: usize, set: &str) -> bool {
    i < t.len() && is_in(at(t, i), set)
}

/// Whether the word is one of the words of the set.
pub fn is_in(w: &str, set: &str) -> bool {
    format!(" {set} ").contains(&format!(" {w} "))
}

/// The first `n` letters.
pub(crate) fn prefix(s: &str, n: usize) -> &str {
    s.char_indices().nth(n).map_or(s, |(i, _)| &s[..i])
}

pub fn read(text: &str) -> Vec<Word> {
    let s = composed(text);
    let (mut l, mut end) = (Vec::new(), 0);
    for m in rx!(r"[rR]\$|\d+(?:[.,]\d+)*|\p{L}+(?:-\p{L}+)*|[+\-*/×÷^()%=,?]").all(&s) {
        let Some(m) = m.get(0) else { continue };
        let before = rx!(r"\s+").swap(&s[end..m.start()], " ");
        l.push(Word { raw: m.as_str().to_owned(), n: plain(m.as_str()), before });
        end = m.end();
    }
    l
}

/// The words of a stretch as they were written.
pub fn join(t: &[Word], from: usize, to: usize) -> String {
    let mut b = String::new();
    for w in t.iter().take(to).skip(from) {
        if !b.is_empty() {
            b.push_str(&w.before);
        }
        b.push_str(&w.raw);
    }
    b
}

fn one_letter(c: char, l: &mut dyn Iterator<Item = char>) -> char {
    match (l.next(), l.next()) {
        (Some(one), None) => one,
        _ => c,
    }
}

pub fn upper(s: &str) -> String {
    let mut c = s.chars();
    c.next().map_or_else(String::new, |f| one_letter(f, &mut f.to_uppercase()).to_string() + c.as_str())
}

/// The first letter small, unless the second one says that it is a name in capitals.
pub fn lower(s: &str) -> String {
    if s.chars().nth(1).is_some_and(char::is_uppercase) {
        return s.to_owned();
    }
    let mut c = s.chars();
    c.next().map_or_else(String::new, |f| one_letter(f, &mut f.to_lowercase()).to_string() + c.as_str())
}

/// "café, leite e pão".
pub fn list(l: &[String]) -> String {
    list_with(l, &t(" e "))
}

pub(crate) fn list_with(l: &[String], and: &str) -> String {
    match l {
        [] => String::new(),
        [one] => one.clone(),
        [all @ .., last] => format!("{}{and}{last}", all.join(", ")),
    }
}

/// How many letters have to change for one word to become the other.
pub fn distance(a: &str, b: &str) -> usize {
    let b: Vec<char> = b.chars().collect();
    let mut p: Vec<usize> = (0..=b.len()).collect();
    for (i, x) in a.chars().enumerate() {
        let mut c = vec![i + 1];
        for (j, y) in b.iter().enumerate() {
            c.push((p[j + 1].min(c[j]) + 1).min(p[j] + usize::from(x != *y)));
        }
        p = c;
    }
    p[b.len()]
}

// ---- numbers

/// The size of a number said in one word: a smaller one can follow a bigger one.
#[derive(Clone, Copy, PartialEq, PartialOrd)]
enum Size {
    Unit = 1,
    Ten = 2,
    Hundred = 3,
}

struct Name {
    value: i64,
    size: Size,
    /// Nothing goes after "dez" or "quinze".
    teen: bool,
}

static NAMES: LazyLock<HashMap<&str, Name>> = LazyLock::new(|| {
    let mut d = HashMap::new();
    let mut add = |all: &'static str, first: i64, step: i64, size: Size, teen: bool| {
        for (i, w) in (0..).zip(all.split(' ')) {
            for one in w.split('/') {
                d.insert(one, Name { value: first + step * i, size, teen });
            }
        }
    };
    add("zero um/uma dois/duas tres quatro cinco seis sete oito nove", 0, 1, Size::Unit, false);
    add("dez onze doze treze catorze/quatorze quinze dezesseis/dezeseis dezessete dezoito dezenove", 10, 1, Size::Ten, true);
    add("vinte trinta quarenta cinquenta sessenta setenta oitenta noventa", 20, 10, Size::Ten, false);
    add("cem/cento duzentos/duzentas trezentos/trezentas quatrocentos/quatrocentas quinhentos/quinhentas seiscentos/seiscentas setecentos/setecentas oitocentos/oitocentas novecentos/novecentas", 100, 100, Size::Hundred, false);
    d
});

/// "1.500" is fifteen hundred, "2.5" and "1,5" are fractions, "2.500,50" has both.
pub fn literal(s: &str) -> Option<Decimal> {
    let s = if en() && rx!(r"^\d{1,3}(?:,\d{3})+(?:\.\d+)?$|^\d+\.\d{3}$").hit(s) {
        s.replace(',', "")
    } else if s.contains(',') {
        s.replace('.', "").replace(',', ".")
    } else if rx!(r"^\d{1,3}(\.\d{3})+$").hit(s) {
        s.replace('.', "")
    } else {
        s.to_owned()
    };
    s.parse().ok()
}

const THOUSAND: i64 = 1000;
const MILLION: i64 = 1_000_000;

fn times(v: Decimal, n: i64) -> Option<Decimal> {
    v.checked_mul(Decimal::from(n))
}

/// Reads a number, in digits or in words, that starts at `i`: what it is worth and where it ends.
pub fn number(t: &[Word], i: usize) -> Option<(Decimal, usize)> {
    let first = t.get(i)?;
    if first.n == "meia" && at(t, i + 1) == "duzia" {
        return Some((Decimal::from(6), i + 2));
    }
    let (mut v, mut next) = if first.digit() { digits(t, i)? } else { spoken(t, i)? };
    let and = t.get(next).is_some_and(|w| w.raw == "e");
    if and && one_of(t, next + 1, "meia meio") && v == v.floor() {
        v = v.checked_add(Decimal::new(5, 1))?;
        next += 2;
    } else if at(t, next) == "virgula" && next + 1 < t.len() {
        if let Some((part, after)) = fraction(t, next + 1) {
            v = v.checked_add(part)?;
            next = after;
        }
    }
    if one_of(t, next, "duzia duzias") {
        v = times(v, 12)?;
        next += 1;
    }
    Some((v, next))
}

fn digits(t: &[Word], i: usize) -> Option<(Decimal, usize)> {
    let v = literal(&t[i].raw)?;
    if at(t, i + 1) == "mil" {
        Some((times(v, THOUSAND)?, i + 2))
    } else if one_of(t, i + 1, "milhao milhoes") {
        Some((times(v, MILLION)?, i + 2))
    } else {
        Some((v, i + 1))
    }
}

fn spoken(t: &[Word], i: usize) -> Option<(Decimal, usize)> {
    let (mut total, mut group, mut room) = (0i64, 0i64, 4);
    let (mut any, mut thousand, mut j) = (false, false, i);
    while j < t.len() {
        let k = if any && t[j].raw == "e" { j + 1 } else { j };
        let Some(w) = t.get(k) else { break };
        if let Some(n) = NAMES.get(w.n.as_str()) {
            if n.size as i32 >= room || any && n.value == 0 {
                break;
            }
            group += n.value;
            room = if n.teen { 1 } else { n.size as i32 };
        } else if w.n == "mil" && !thousand && k == j {
            let of = if any && group > 0 { group } else { 1 };
            total += of * THOUSAND;
            (group, room, thousand) = (0, 4, true);
        } else if is_in(&w.n, "milhao milhoes") && any && group > 0 && k == j {
            total += group * MILLION;
            (group, room) = (0, 4);
        } else {
            break;
        }
        any = true;
        j = k + 1;
    }
    any.then(|| (Decimal::from(total + group), j))
}

/// What comes after "vírgula": "zero cinco" is five hundredths.
fn fraction(t: &[Word], from: usize) -> Option<(Decimal, usize)> {
    let mut k = from;
    while at(t, k) == "zero" {
        k += 1;
    }
    let mut text = "0".repeat(k - from);
    let mut after = k;
    if t.get(k).is_some_and(Word::digit) {
        text.push_str(&t[k].raw);
        after = k + 1;
    } else if let Some((f, end)) = number(t, k) {
        text.push_str(&f.round_dp_with_strategy(0, RoundingStrategy::MidpointAwayFromZero).normalize().to_string());
        after = end;
    }
    let good = !text.is_empty() && text.bytes().all(|b| b.is_ascii_digit());
    let part = format!("0.{text}").parse().ok().filter(|_| good)?;
    Some((part, after))
}

/// Two places, like money: half goes up.
pub(crate) fn cents(v: Decimal) -> Decimal {
    v.round_dp_with_strategy(2, RoundingStrategy::MidpointAwayFromZero)
}

/// What goes between the thousands and before the cents.
pub(crate) fn marks() -> (char, char) {
    if en() { (',', '.') } else { ('.', ',') }
}

/// "1.234,5": the whole part in groups of three and from `least` to `most` places after the comma.
pub(crate) fn written(v: Decimal, least: usize, most: u32) -> String {
    let v = v.round_dp_with_strategy(most, RoundingStrategy::MidpointAwayFromZero);
    let all = v.abs().normalize().to_string();
    let (whole, part) = all.split_once('.').unwrap_or((&all, ""));
    let mut out = if v.is_sign_negative() && !v.is_zero() { "-".to_owned() } else { String::new() };
    for (i, c) in whole.chars().enumerate() {
        if i > 0 && (whole.len() - i) % 3 == 0 {
            out.push(marks().0);
        }
        out.push(c);
    }
    let part = format!("{part:0<least$}");
    if !part.is_empty() {
        out.push(marks().1);
        out.push_str(&part);
    }
    out
}

pub fn say(v: Decimal) -> String {
    written(v, 0, 2)
}

pub fn money(v: Decimal) -> String {
    let sign = if v.is_sign_negative() && !v.is_zero() { "-" } else { "" };
    format!("{sign}{}{}", crate::lang::sign(), written(v.abs(), 2, 2))
}

/// "R$ 35,90", "40 reais", "35 reais e 90 centavos", "2 mil": how much, and the stretch it took.
pub fn cash(t: &[Word]) -> Option<(Decimal, usize, usize)> {
    for i in 0..t.len() {
        if one_of(t, i, "um uma") && !one_of(t, i + 1, "real reais mil") {
            continue;
        }
        let Some((mut v, mut to)) = number(t, i) else { continue };
        if one_of(t, to, "real reais conto contos pila pilas") {
            to += 1;
            let and = t.get(to).is_some_and(|w| w.raw == "e");
            if let Some((c, n)) = number(t, to + 1).filter(|(c, _)| and && *c < Decimal::from(100)) {
                v += c / Decimal::from(100);
                to = n + usize::from(one_of(t, n, "centavo centavos"));
            }
        }
        let from = if i > 0 && t[i - 1].n == "r$" { i - 1 } else { i };
        return Some((v, from, to));
    }
    None
}

/// What is left of a sentence after its beginning, or None when it does not begin that way: `Brain.After`. The expression
/// goes over the words without accents, one space after each.
pub(crate) fn after(text: &str, begins: &crate::rx::Rx) -> Option<String> {
    let t = read(text);
    let (mut all, mut ends) = (String::new(), Vec::new());
    for w in &t {
        all.push_str(&w.n);
        all.push(' ');
        ends.push(all.len());
    }
    let size = begins.caps(&all).map(|m| group(&m, 0).len())?;
    let skip = ends.iter().position(|e| *e >= size)? + 1;
    Some(join(&t, skip, t.len()).trim_matches([' ', ',', '?']).to_owned())
}
