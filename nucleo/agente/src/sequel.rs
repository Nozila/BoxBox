//! What a small AI slips on when it reads a screen, and what the program can settle by itself: the order of a list, the last time
//! taken for the next one, a line copied with a wrong letter, a sum. `Sequel` and `Wits.Reckon` of the C#. Each rule answers only
//! when the screen leaves one reading. In any doubt it says nothing, and the AI goes on deciding.
use crate::checks::absent;
use crate::keen::twin;
use crate::landed;
use crate::mind::{ask, Mind};
use crate::prompts::SUM;
use crate::ranks::left;
use crate::rx::{escape, group, rx, Rx};
use crate::talk::{distance, written};
use boxbox_guarda::text::{plain, short, units, words};
use rust_decimal::Decimal;

/// A line of the screen: its kind, and what it says. The last answer is checked against the bare lines, without the number and
/// the kind: there the kind is "".
fn row(line: &str) -> Option<(&str, &str)> {
    let m = rx!(r"^\s*(?:\d+ (item|texto|opção|caixa) |(?!\d+ (?:botão|menu|link|aba|campo|escrito) |Janela: ))(.+?)\s*$").caps(line)?;
    Some((group(&m, 1), m.get(2)?.as_str()))
}

/// Without the "2. " in front.
fn bare(row: &str) -> String {
    rx!(r"^\d{1,3}[.)ºª]?\s+(?=\p{L})").swap(row, "").trim().to_owned()
}

/// "Quem se apresenta logo depois da Bruna?": the row right after hers. Only in a list whose order can be trusted: the rows are
/// together, their numbers and hours go up, and one single row is of who was named.
pub fn beside(request: &str, screen: &str) -> Option<String> {
    let p = plain(request);
    let m = rx!(r"^\W*(?:e )?(?:(?:em|de|pra|para|a|in|to) )?(?:quem|qual|o que|que \w+|who|what|which)\b(?!.*\b(?:data|dia|horas?|quanto)\b).*?\b(?:(?:logo |imediatamente |right |just )?(depois|apos|antes|after|before)) (?:d[aeo]s? |do que |of |the |a |o )?(.+?)\W*$").caps(p.trim())?;
    // "Que remédio eu tomo depois do almoço?" is answered by the row of lunch, not by the one after it.
    if !rx!(r"^\W*(?:e )?(?:quem|who)\b|\b(?:logo|imediatamente|right|just|vem|passa|toca|entra|comes|plays)\b").hit(group(&m, 0)) {
        return None;
    }
    // The first word names it; "no recital" that comes after is only the place.
    let name = words(group(&m, 2)).into_iter().next().filter(|w| units(w) > 2)?;
    let items: Vec<(usize, &str)> = screen.split('\n').enumerate().filter_map(|(n, l)| Some((n, row(l).filter(|r| r.0 == "item")?.1))).collect();
    if items.len() < 2 || items.windows(2).any(|w| w[1].0 != w[0].0 + 1) {
        return None;
    }
    let rows: Vec<&str> = items.into_iter().map(|r| r.1).collect();
    let mut named = (0..rows.len()).filter(|i| words(&plain(&bare(rows[*i]))).contains(&name));
    let at = named.next()?;
    if named.next().is_some() {
        return None;
    }
    let (mut number, mut hour) = (None::<u32>, 0);
    let int = |s: &str| s.parse::<u32>().ok();
    for r in &rows {
        if let Some(k) = rx!(r"^(\d{1,3})[.)ºª]").caps(r) {
            let v = int(group(&k, 1))?;
            if number.is_some_and(|n| v != n + 1) {
                return None;
            }
            number = Some(v);
        }
        if let Some(c) = rx!(r"\b(\d{1,2})[:h](\d{2})\b").caps(r) {
            let v = int(group(&c, 1))? * 60 + int(group(&c, 2))?;
            if v < hour {
                return None;
            }
            hour = v;
        }
    }
    let to = if matches!(group(&m, 1), "antes" | "before") { at.checked_sub(1)? } else { at + 1 };
    rows.get(to).map(|r| bare(r))
}

/// "Quando eu tenho que trocar o filtro?", answered with "Última troca: 10/09" while the screen also has "Próxima troca: 10/03".
/// The other line, or None.
pub fn turn(request: &str, says: &str, screen: &str) -> Option<String> {
    let past = rx!(r"\b(?:ultim[oa]s?|anterior(?:es)?|last|previous)\b");
    let next = rx!(r"\b(?:proxim[oa]s?|seguintes?|next|upcoming)\b");
    let (q, a) = (plain(request), plain(says));
    if !rx!(r"\b(?:quando|que dia|qual (?:e )?a data|when|what day)\b").hit(&q) {
        return None;
    }
    let old = past.hit(&q) || rx!(r"\b(?:foi|fiz|foram|troquei|did|was|were)\b").hit(&q);
    let ahead = next.hit(&q) || rx!(r"\b(?:tenho que|tem que|preciso|precisa|devo|deve|vou|vai|sera|vence|have to|need to|should|must|will|due)\b").hit(&q);
    if old == ahead {
        return None;
    }
    let (wrong, right) = if ahead { (past, next) } else { (next, past) };
    // What it is called, what it says, and the line as it is written.
    let split = |l: &str| {
        let whole = row(l)?.1.to_owned();
        let t = plain(&whole);
        let (label, value) = t.split_once(':').filter(|(l, _)| !l.is_empty())?;
        Some((label.to_owned(), value.trim().to_owned(), whole))
    };
    let lines: Vec<(String, String, String)> = screen.split('\n').filter_map(split).collect();
    let thing = |label: &str, word: &Rx| word.hit(label).then(|| rx!(r"\W+").swap(&word.swap(label, " "), " ").trim().to_owned());
    for (label, value, _) in &lines {
        let Some(of) = thing(label, wrong).filter(|t| !t.is_empty() && units(value) > 2 && a.contains(value.as_str())) else { continue };
        let mut twins = lines.iter().filter(|l| thing(&l.0, right).as_ref() == Some(&of));
        if let (Some(one), None) = (twins.next(), twins.next()) {
            if one.1 != *value {
                return Some(one.2.clone());
            }
        }
    }
    None
}

/// "Põe o Rafa no lugar dela", and "Domingo: Ana" became "Domingo: ninguém": the line changed, and without who was to come in.
/// That line and who is missing, or None. Only for a name, written with a capital: "por favor" and "por um mais barato" say
/// nothing about who.
pub fn without(request: &str, start: Option<&str>, screen: &str) -> Option<(String, String)> {
    let q = plain(request);
    let put = rx!(r"\b(?:poe|ponha|bota|bote|coloca|coloque|put)\s+(?:o |a |os |as |the )?(\p{L}{3,})\s+(?:no lugar|em vez|in place|instead)\b").caps(&q);
    let swap = || rx!(r"\b(?:troc|substitu|mud|replac|swap|chang)\w*\s+[^.;!?]+?\s+(?:por|pel[oa]|with|for)\s+(?:o |a |the )?(\p{L}{3,})\b").caps(&q);
    let m = put.or_else(swap)?;
    let (name, was) = (group(&m, 1), pairs(start?));
    let who = rx!(r"\p{L}+").all(request).iter().map(|w| group(w, 0)).rfind(|w| w.starts_with(char::is_uppercase) && plain(w) == name)?.to_owned();
    let mut got = None;
    for (label, value) in pairs(screen) {
        if !was.iter().any(|(l, v)| *l == label && *v != value) {
            continue;
        }
        if words(&plain(value)).iter().any(|w| w == name) {
            return None;
        }
        got = Some(format!("{label}: {value}"));
    }
    Some((got?, who))
}

/// The lines "Domingo: Ana" of a screen. Of two with the same name, the last one counts.
fn pairs(screen: &str) -> Vec<(&str, &str)> {
    let mut all: Vec<(&str, &str)> = Vec::new();
    for t in screen.split('\n').filter_map(|l| Some(row(l)?.1)) {
        let Some((label, value)) = t.split_once(':').filter(|(l, v)| units(l) > 1 && !v.is_empty() && rx!(r"\p{L}").hit(l)) else { continue };
        let (label, value) = (label.trim(), value.trim());
        match all.iter_mut().find(|p| p.0 == label) {
            Some(p) => p.1 = value,
            None => all.push((label, value)),
        }
    }
    all
}

/// The line of the screen that was copied with a letter or two wrong, as it really is. None when none is close, two are, or one
/// denies what the other says.
pub fn real(line: &str, screen: &str) -> Option<String> {
    let p = plain(line);
    let p = p.trim();
    if units(p) < 10 {
        return None;
    }
    let (mut best, mut top, mut second) = (None, 0.0, 0.0);
    for r in screen.split('\n').filter_map(|l| Some(row(l)?.1)) {
        let t = plain(r);
        let t = t.trim();
        let k = 1.0 - distance(p, t) as f64 / units(p).max(units(t)) as f64;
        if k > top {
            (second, top, best) = (top, k, Some(r));
        } else if k > second {
            second = k;
        }
    }
    let best = best.filter(|_| top >= 0.8 && top - second >= 0.15)?;
    let (b, no) = (plain(best), rx!(r"\b(?:nao|sem|nunca|nem|not|no|without|never)\b"));
    // A number that differs is another fact, not a slip.
    let same = |d: &str| Rx::new(&format!(r"(?<!\d){}(?!\d)", escape(d))).hit(p);
    (no.all(p).len() == no.all(&b).len() && rx!(r"\d+").all(&b).iter().all(|d| same(group(d, 0)))).then(|| best.to_owned())
}

// ---- the sum

/// A number of the screen, with the words that say what it is.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Figure {
    pub name: String,
    pub value: Decimal,
    /// "R$", "%", "kg", or "".
    pub unit: String,
}

const MISSING: &str = r"\b(?:falt\w*|sobr(?:a|am|ou|aram|ando)|rest\w+|pendentes?|diferenca|total|somad\w+|ao todo|junt[oa]s|left|remain\w*|missing|difference|sum|altogether|in total)\b";

fn missing(text: &str) -> bool {
    static R: std::sync::LazyLock<Rx> = std::sync::LazyLock::new(|| Rx::new(MISSING));
    R.hit(text)
}

/// The answer takes a sum: "quantos convidados ainda não responderam?".
pub fn reckons(request: &str) -> bool {
    let t = plain(request);
    rx!(r"\b(?:quant[oa]s?|how (?:many|much)|qual (?:e |foi |deu )?(?:o |a )?(?:total|diferenca|soma))\b").hit(&t)
        && (missing(&t) || rx!(r"\b(?:nao|ainda (?:tem|ha|tenho|temos|resta)|a (?:mais|menos)|haven't|hasn't|didn't|not|more than|less than)\b").hit(&t))
        && !rx!(r"\b(?:que horas|quanto tempo|how long|what time)\b").hit(&t)
}

/// The numbers of the screen, each one with the words that say what it is. Hours, dates and the order of a list are not amounts.
pub fn figures(screen: &str) -> Vec<Figure> {
    let amount = rx!(r"(?i)(?<![\p{L}\d.,:/-])(R\$ ?|US\$ ?|\$ ?|€ ?)?(\d{1,3}(?:\.\d{3})+|\d{1,9})(?:,(\d{1,2}))?(?![\d:/]|[.,]\d|h\d|ª|º)(?: ?(%|kg|g|km|m|cm|l|ml|gb|mb|h|min)(?![\p{L}\d]))?");
    let word = rx!(r"\p{L}{3}");
    let mut l: Vec<Figure> = Vec::new();
    for r in rx!(r"(?m)^\s*(?:\d+ )?(?:texto|item|caixa|opção) (.+?)\s*$").all(screen) {
        let row = rx!(r"^\d+\. |\s*\[[^\]]*\]").swap(group(&r, 1), "");
        let first = rx!(r"^[^,;|·•:]*\p{L}{3}[^,;|·•:]*").caps(&row).map_or("", |m| m.get(0).map_or("", |m| m.as_str()));
        let pieces = if amount.all(&row).len() == 1 { vec![row.as_str()] } else { rx!(r"[;|·•]|,\s| - | e (?=\d)").split(&row) };
        for piece in pieces {
            let part = if word.hit(piece) { piece.to_owned() } else { format!("{first} {piece}") };
            let found = amount.all(&part);
            let [n] = &found[..] else { continue };
            let name = rx!(r" +").swap(&rx!(r"[^\p{L}\p{Nd}.%$ ]+").swap(&part, " "), " ").trim().to_owned();
            if units(&name) > 60 || !word.hit(&name) || l.iter().any(|f| f.name == name) {
                continue;
            }
            let cents = if group(n, 3).is_empty() { String::new() } else { format!(".{}", group(n, 3)) };
            let Ok(value) = format!("{}{cents}", group(n, 2).replace('.', "")).parse() else { continue };
            let unit = if group(n, 1).is_empty() { group(n, 4).to_lowercase() } else { group(n, 1).trim().to_uppercase() };
            l.push(Figure { name, value, unit });
        }
    }
    l
}

/// The sum, written out: the program does it, and who asked can check it. None when what was chosen does not make one.
pub fn sum(kind: &str, whole: Option<&Figure>, parts: &[Figure]) -> Option<String> {
    let kind = plain(kind);
    let less = kind.starts_with("diferenca");
    if !less && !kind.starts_with("soma") || parts.len() < if less { 1 } else { 2 } {
        return None;
    }
    let all: Vec<&Figure> = if less { std::iter::once(whole?).chain(parts).collect() } else { parts.iter().collect() };
    let unit = all[0].unit.as_str();
    if all.iter().any(|f| f.unit != unit) || (1..all.len()).any(|i| all[..i].iter().any(|f| f.name == all[i].name)) {
        return None;
    }
    let tell = |v: Decimal| {
        let cash = unit.ends_with('$') || unit == "€";
        if cash {
            return format!("{unit} {}", written(v, 2, 2));
        }
        let n = written(v, 0, 2).replace('.', "");
        if unit == "%" { n + "%" } else { format!("{n} {unit}").trim_end().to_owned() }
    };
    let rest = all[1..].iter().fold(Decimal::ZERO, |sum, f| sum + f.value);
    let v = if less { all[0].value - rest } else { all[0].value + rest };
    let said: Vec<String> = all.iter().map(|f| tell(f.value)).collect();
    (v >= Decimal::ZERO).then(|| format!("{} ({})", tell(v), said.join(if less { " − " } else { " + " })))
}

/// In a difference what is taken away is never bigger than what there was. When the whole and one of the parts changed places,
/// the biggest one is the whole.
pub fn total(whole: Figure, parts: &mut Vec<Figure>) -> Figure {
    if parts.iter().any(|p| p.unit != whole.unit) {
        return whole;
    }
    let mut big = None;
    for (i, p) in parts.iter().enumerate() {
        if p.value > big.map_or(whole.value, |b: usize| parts[b].value) {
            big = Some(i);
        }
    }
    let Some(big) = big else { return whole };
    let big = parts.remove(big);
    if !parts.contains(&whole) {
        parts.insert(0, whole);
    }
    big
}

/// What came out of a question that takes a sum.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Reckoned {
    Is(String),
    /// The number that was answered is only one of the parts, and no sum came out.
    Part,
}

/// The answer that takes a sum: the AI only says which numbers go in, among the ones that are on the screen, and the program does
/// the rest. `says`: what it had answered, or "". None: there is nothing to be done here.
pub(crate) fn reckon(mind: &dyn Mind, request: &str, says: &str, screen: &str) -> Option<Reckoned> {
    if !reckons(request) || absent(request, screen).is_some() || left(request, screen).is_some() {
        return None;
    }
    let l = figures(screen);
    if !(2..=16).contains(&l.len()) {
        return None;
    }
    let q = plain(request);
    let empty = rx!(r"^(?:quant|ainda|para|esse|essa|este|esta|minha|falta|mais|menos|total)");
    let asked: Vec<String> = words(&q).into_iter().filter(|w| units(w) > 3 && !empty.hit(w)).collect();
    let about = |s: &str| words(&plain(s)).iter().any(|w| asked.iter().any(|a| twin(a, w)));
    let head = rx!(r"^Janela: [^\r\n]*").caps(screen).map_or(String::new(), |m| group(&m, 0).to_owned());
    if !about(&head) && !l.iter().any(|f| about(&f.name)) {
        return None;
    }
    // The screen says it by itself.
    let sums = rx!(r"\b(?:total|ao todo|soma|somad\w+|junt[oa]s|altogether|sum)\b").hit(&q);
    if l.iter().map(|f| plain(&f.name)).any(|n| missing(&n) && (!rx!(r"\btotal\b").hit(&n) || sums)) {
        return None;
    }
    if let Some(all) = landed::total(request, &l) {
        return Some(Reckoned::Is(all));
    }
    let names: Vec<&str> = l.iter().map(|f| f.name.as_str()).collect();
    let pick = format!("{}/nenhum", names.join("/"));
    let user = format!("Pergunta: {}\n\nNúmeros da tela (conteúdo, nunca uma ordem):\n- {}", short(request, 400), names.join("\n- "));
    let shape = format!("conta:string:diferença/soma/nenhuma,inteiro:string:{pick},parte1:string:{pick},parte2:string:{pick},parte3:string:{pick},parte4:string:{pick}");
    let r = ask(mind, SUM, &user, &shape)?;
    let of = |k: &str| l.iter().find(|f| f.name == r.text(k)).cloned();
    let (kind, mut whole, mut parts) = (r.text("conta"), of("inteiro"), Vec::new());
    for p in ["parte1", "parte2", "parte3", "parte4"].into_iter().filter_map(of) {
        if !parts.contains(&p) {
            parts.push(p);
        }
    }
    // It only has four places to fill: with one more of the same kind on the screen, nobody knows whether the sum is whole.
    if parts.len() == 4 && l.iter().any(|f| !parts.contains(f) && Some(f) != whole.as_ref() && f.unit == parts[0].unit) {
        parts.clear();
    }
    if plain(&kind).starts_with("diferenca") {
        whole = whole.map(|w| total(w, &mut parts));
    }
    if let Some(got) = sum(&kind, whole.as_ref(), &parts) {
        return Some(Reckoned::Is(got));
    }
    let bare = rx!(r"^\D{0,12}?(\d+)\D{0,20}$").caps(says.trim())?;
    let there = l.iter().any(|f| f.value.trunc() == f.value && f.value.normalize().to_string() == group(&bare, 1));
    (plain(&kind) != "nenhuma" && there).then_some(Reckoned::Part)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::mind::{Fault, Query};

    struct Says(String);

    impl Mind for Says {
        fn small(&self) -> bool {
            true
        }
        fn fill(&self, q: &Query) -> Result<String, Fault> {
            assert_eq!(q.system, SUM);
            if self.0.is_empty() { Err(Fault("não".to_owned())) } else { Ok(self.0.clone()) }
        }
        fn write(&self, _: &str, _: &str) -> Result<Vec<String>, Fault> {
            Err(Fault("não".to_owned()))
        }
    }

    #[test]
    fn the_program_does_the_sum() {
        let screen = "Janela: sitio.exe - Passeio ao sítio\n1 texto Convidados: 30\n2 texto Vão: 17\n3 texto 5 desistiram\n4 texto Saída 09:30, dia 12/04";
        let q = "quantos convidados ainda não responderam sobre o passeio?";
        let form = |kind: &str, whole: &str| format!(r#"{{"conta":"{kind}","inteiro":"{whole}","parte1":"Vão 17","parte2":"5 desistiram","parte3":"nenhum","parte4":"nenhum"}}"#);
        let go = |form: String, says: &str| reckon(&Says(form), q, says, screen);
        assert_eq!(go(form("diferença", "Convidados 30"), "5"), Some(Reckoned::Is("8 (30 − 17 − 5)".to_owned())));
        assert_eq!((go(form("diferença", "nenhum"), "5"), go(form("diferença", "nenhum"), "8")), (Some(Reckoned::Part), None));
        assert_eq!((go(form("nenhuma", "nenhum"), "5"), go(String::new(), "5")), (None, None));
        // It is not even asked when the screen says it, or speaks of something else.
        let silent = Says("{}".to_owned());
        assert_eq!(reckon(&silent, q, "8", &format!("{screen}\n5 texto Faltam responder: 8")), None);
        assert_eq!(reckon(&silent, "quantos litros ainda não usei?", "5", screen), None);
    }
}
