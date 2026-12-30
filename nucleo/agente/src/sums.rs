//! Arithmetic as people say it, "15% de 340", "mil menos dez por cento", "3 mil em 12 vezes", "raiz de 144", and units:
//! `Sums` of src/Talk.cs.
use crate::lang::t;
use crate::tr;
use crate::talk::{at, cents, is_in, money, number, one_of, read, say, Word};
use rust_decimal::prelude::ToPrimitive;
use rust_decimal::Decimal;

/// A sentence turned into arithmetic. `Fraction` is times the next one over a number, `Break` is anything else.
#[derive(Debug, Clone, Copy, PartialEq)]
enum Part {
    Number(Decimal),
    Plus,
    Minus,
    Times,
    Over,
    Power,
    PercentOf,
    Discount,
    Increase,
    Fraction(i64),
    Root,
    Square,
    Cube,
    Open,
    Close,
    Equals,
    Break,
    /// A minus with nothing before it.
    Negative,
}
use Part::*;

const MORE: &str = "acrescimo aumento juros imposto taxa gorjeta";
const LESS: &str = "desconto descontos";

fn adjust(t: &[Word], i: usize) -> Option<Part> {
    if one_of(t, i, LESS) {
        Some(Discount)
    } else {
        one_of(t, i, MORE).then_some(Increase)
    }
}

/// Where it goes on after a "%" or "por cento".
fn percent(t: &[Word], i: usize) -> Option<usize> {
    if at(t, i) == "%" {
        Some(i + 1)
    } else {
        (at(t, i) == "por" && at(t, i + 1) == "cento").then_some(i + 2)
    }
}

fn share(w: &str) -> Option<i64> {
    let all = [("terco tercos", 3), ("quarto quartos", 4), ("quinto quintos", 5), ("sexto", 6), ("oitavo", 8), ("decimo decimos", 10)];
    all.iter().find(|(set, _)| !w.is_empty() && is_in(w, set)).map(|(_, n)| *n)
}

struct Lowered {
    parts: Vec<Part>,
    money: bool,
    /// "em 10 vezes": the answer is one of the payments.
    split: bool,
}

fn lowered(t: &[Word]) -> Lowered {
    let (mut o, mut money, mut split, mut i) = (Vec::new(), false, false, 0);
    while i < t.len() {
        let w = t[i].n.as_str();
        if w == "r$" || is_in(w, "real reais") {
            money = true;
            i += 1;
            continue;
        }
        if is_in(w, "dobro triplo quadruplo metade") {
            let (n, over) = match w {
                "dobro" => (2, 1),
                "triplo" => (3, 1),
                "quadruplo" => (4, 1),
                _ => (1, 2),
            };
            o.extend([Number(Decimal::from(n)), Fraction(over)]);
            i += 1 + usize::from(one_of(t, i + 1, "de do da"));
            continue;
        }
        if let Some((a, n)) = number(t, i) {
            i = said_number(t, a, n, &mut o, &mut money);
            continue;
        }
        let sign = match w {
            "+" | "mais" => Some(Plus),
            "-" | "menos" => Some(Minus),
            "*" | "×" | "x" | "vezes" => Some(Times),
            "/" | "÷" => Some(Over),
            "^" => Some(Power),
            "(" => Some(Open),
            ")" => Some(Close),
            _ => None,
        };
        if let Some(s) = sign {
            o.push(s);
            i += 1;
            continue;
        }
        if is_in(w, "dividido dividida") && one_of(t, i + 1, "por entre") {
            o.push(Over);
            i += 2;
            continue;
        }
        if w == "ao" && one_of(t, i + 1, "quadrado cubo") {
            o.push(if at(t, i + 1) == "cubo" { Cube } else { Square });
            i += 2;
            continue;
        }
        if w == "raiz" {
            o.push(Root);
            i += 1;
            i += usize::from(at(t, i) == "quadrada");
            i += usize::from(at(t, i) == "de");
            continue;
        }
        if w == "em" {
            if let Some((a, n)) = number(t, i + 1).filter(|(_, n)| one_of(t, *n, "vezes x parcelas")) {
                o.extend([Over, Number(a)]);
                split = true;
                i = n + 1;
                continue;
            }
        }
        if w == "com" && matches!(o.last(), Some(Number(_))) {
            if let Some((change, a, end)) = with(t, i + 1) {
                o.extend([change, Number(a)]);
                i = end;
                continue;
            }
        }
        if w == "=" || is_in(&t[i].raw.to_lowercase(), "é são dá") || w == "igual" {
            o.push(Equals);
            i += 1 + usize::from(w == "igual" && at(t, i + 1) == "a");
            continue;
        }
        o.push(Break);
        i += 1;
    }
    Lowered { parts: o, money, split }
}

/// A number and what it is of: "um terço de", "10% de desconto em 2.500", "15% de", "mais dez por cento". Returns where the
/// sentence goes on.
fn said_number(t: &[Word], a: Decimal, n: usize, o: &mut Vec<Part>, money: &mut bool) -> usize {
    if let Some(of) = share(at(t, n)).filter(|_| at(t, n + 1) == "de") {
        o.extend([Number(a), Fraction(of)]);
        return n + 2;
    }
    let Some(m) = percent(t, n) else {
        o.push(Number(a));
        return n;
    };
    if let Some(change) = adjust(t, m + 1).filter(|_| at(t, m) == "de") {
        let mut k = m + 2;
        k += usize::from(one_of(t, k, "em no na sobre de do da para"));
        if at(t, k) == "r$" {
            *money = true;
            k += 1;
        }
        if let Some((b, k)) = number(t, k) {
            o.extend([Number(b), change, Number(a)]);
            return k;
        }
    }
    if one_of(t, m, "de do da") {
        o.extend([Number(a), PercentOf]);
        return m + 1;
    }
    if let [.., Number(_), sign @ (Plus | Minus)] = o.as_mut_slice() {
        *sign = if *sign == Plus { Increase } else { Discount };
        o.push(Number(a));
        return m;
    }
    o.push(Number(a / Decimal::from(100)));
    m
}

/// "com dez por cento de desconto", "com desconto de 10%".
fn with(t: &[Word], i: usize) -> Option<(Part, Decimal, usize)> {
    if let Some((a, m)) = number(t, i).and_then(|(a, n)| Some((a, percent(t, n)?))) {
        let m = m + usize::from(at(t, m) == "de");
        if let Some(d) = adjust(t, m) {
            return Some((d, a, m + 1));
        }
    }
    let d = adjust(t, i).filter(|_| at(t, i + 1) == "de")?;
    let (a, n) = number(t, i + 2)?;
    Some((d, a, percent(t, n)?))
}

fn rank(p: Part) -> i32 {
    match p {
        Plus | Minus => 1,
        PercentOf => 3,
        Power => 5,
        Negative | Root => 4,
        Open => 0,
        _ => 2,
    }
}

/// Like the conversion of .NET, that keeps fifteen digits.
fn from_f64(x: f64) -> Option<Decimal> {
    Decimal::from_scientific(&format!("{x:.14e}")).ok()
}

fn root(x: Decimal) -> Option<Decimal> {
    if x.is_zero() {
        return Some(x);
    }
    let mut g = from_f64(x.to_f64()?.sqrt())?;
    for _ in 0..4 {
        g = g.checked_add(x.checked_div(g)?)? / Decimal::TWO;
    }
    Some(g)
}

fn reduce(v: &mut Vec<Decimal>, ops: &mut Vec<Part>) -> Option<()> {
    let (o, b) = (ops.pop()?, v.pop()?);
    let hundred = Decimal::ONE_HUNDRED;
    let r = match o {
        Negative => Some(-b),
        Root if b.is_sign_negative() && !b.is_zero() => None,
        Root => root(b),
        _ => {
            let a = v.pop()?;
            match o {
                Plus => a.checked_add(b),
                Minus => a.checked_sub(b),
                Times => a.checked_mul(b),
                Over => a.checked_div(b),
                PercentOf => a.checked_mul(b)?.checked_div(hundred),
                Fraction(n) => a.checked_mul(b)?.checked_div(Decimal::from(n)),
                Discount => a.checked_mul(hundred.checked_sub(b)?)?.checked_div(hundred),
                Increase => a.checked_mul(hundred.checked_add(b)?)?.checked_div(hundred),
                Power => Some(a.to_f64()?.powf(b.to_f64()?)).filter(|p| p.abs() <= 1e24).and_then(from_f64),
                _ => None,
            }
        }
    }?;
    v.push(r);
    Some(())
}

fn work(l: &[Part]) -> Option<Decimal> {
    let (mut v, mut ops, mut want) = (Vec::new(), Vec::new(), true);
    for &x in l {
        match x {
            Number(n) if want => {
                v.push(n);
                want = false;
            }
            Root | Open if want => ops.push(x),
            Minus if want => ops.push(Negative),
            Plus if want => {}
            _ if want => return None,
            Number(_) | Root | Open => return None,
            Close => {
                while *ops.last()? != Open {
                    reduce(&mut v, &mut ops)?;
                }
                ops.pop();
            }
            Square | Cube => {
                let b = v.pop()?;
                let two = b.checked_mul(b)?;
                v.push(if x == Square { two } else { two.checked_mul(b)? });
            }
            _ => {
                while ops.last().is_some_and(|o| rank(*o) > rank(x) || rank(*o) == rank(x) && x != Power) {
                    reduce(&mut v, &mut ops)?;
                }
                ops.push(x);
                want = true;
            }
        }
    }
    while !want && !ops.is_empty() {
        reduce(&mut v, &mut ops)?;
    }
    v.pop().filter(|_| !want && v.is_empty())
}

/// There is something to work out in it.
fn is_sum(l: &[Part]) -> bool {
    let n = l.iter().filter(|p| matches!(p, Number(_))).count();
    let one = l.iter().any(|p| matches!(p, Root | Square | Cube));
    let two = l.iter().any(|p| !matches!(p, Number(_) | Root | Square | Cube | Open | Close));
    n >= 2 && two || n >= 1 && one
}

fn write(l: &[Part]) -> String {
    let (mut b, mut i) = (String::new(), 0);
    while i < l.len() {
        let (p, was) = (l[i], l[i.saturating_sub(1)]);
        let s = match (p, l.get(i + 1)) {
            (Discount, Some(Number(n))) => format!("− {}%", say(*n)),
            (Increase, Some(Number(n))) => format!("+ {}%", say(*n)),
            (Number(n), _) => say(n),
            (Fraction(1), _) => "×".to_owned(),
            (Fraction(n), _) => format!("× 1/{n} ×"),
            (PercentOf, _) => t("% de"),
            _ => sign(p).to_owned(),
        };
        let close = matches!(p, Square | Cube | Close | PercentOf) || matches!(was, Open | Root);
        if !b.is_empty() && !close {
            b.push(' ');
        }
        b.push_str(&s);
        i += 1 + usize::from(matches!(p, Discount | Increase));
    }
    b
}

fn sign(p: Part) -> &'static str {
    match p {
        Plus => "+",
        Minus => "−",
        Times => "×",
        Over => "÷",
        Power => "^",
        PercentOf => "% de",
        Root => "√",
        Square => "²",
        Cube => "³",
        Open => "(",
        Close => ")",
        _ => "",
    }
}

#[derive(Debug, Clone, PartialEq)]
pub struct Answer {
    pub value: Decimal,
    /// "R$ 2.250,00", "120 por parcela".
    pub shown: String,
    /// "15% de 340 = 51".
    pub line: String,
    /// The person said an answer: whether it was the right one.
    pub right: Option<bool>,
}

/// None when there is no complete sum in the text.
pub fn solve(text: &str) -> Option<Answer> {
    let Lowered { mut parts, money: cash, split } = lowered(&read(text));
    parts.push(Break);
    let (mut best, mut claim) = (Vec::new(), None);
    let (mut now, mut follows) = (Vec::new(), false);
    for p in parts {
        if p != Break && p != Equals {
            now.push(p);
            continue;
        }
        let taken = is_sum(&now) && now.len() >= best.len();
        if let ([Number(n)], true, false) = (now.as_slice(), follows, taken) {
            claim = Some(*n);
        }
        if taken {
            best = std::mem::take(&mut now);
            claim = None;
        }
        // What comes after "=" is a claim only right after the best one.
        follows = p == Equals && taken;
        now.clear();
    }
    let value = cents(work(&best)?);
    let amount = if cash { money(value) } else { say(value) };
    let shown = amount + &if split { t(" por parcela") } else { String::new() };
    let line = format!("{} = {shown}", write(&best));
    Some(Answer { value, shown, line, right: claim.map(|c: Decimal| c.round_dp(2) == value) })
}

// ---- units

struct Unit {
    kind: char,
    factor: f64,
    label: &'static str,
}

fn unit(w: &str) -> Option<Unit> {
    static ALL: [(&str, char, f64, &str); 27] = [
        ("mg miligrama miligramas", 'g', 0.001, "mg"),
        ("g grama gramas", 'g', 1.0, "g"),
        ("kg quilo quilos quilograma quilogramas", 'g', 1000.0, "kg"),
        ("tonelada toneladas", 'g', 1e6, "t"),
        ("lb lbs libra libras", 'g', 453.59237, "lb"),
        ("oz onca oncas", 'g', 28.349523, "oz"),
        ("mm milimetro milimetros", 'm', 0.001, "mm"),
        ("cm centimetro centimetros", 'm', 0.01, "cm"),
        ("m metro metros", 'm', 1.0, "m"),
        ("km quilometro quilometros", 'm', 1000.0, "km"),
        ("polegada polegadas pol", 'm', 0.0254, "pol"),
        ("pe pes ft", 'm', 0.3048, "pés"),
        ("jarda jardas", 'm', 0.9144, "jardas"),
        ("milha milhas mi", 'm', 1609.344, "milhas"),
        ("ml mililitro mililitros", 'l', 0.001, "ml"),
        ("l litro litros", 'l', 1.0, "L"),
        ("xicara xicaras", 'l', 0.24, "xícaras"),
        ("galao galoes", 'l', 3.78541, "galões"),
        ("kmh", 'v', 1.0 / 3.6, "km/h"),
        ("mph", 'v', 0.44704, "mph"),
        ("kb", 'b', 1024.0, "KB"),
        ("mb mega megas", 'b', 1_048_576.0, "MB"),
        ("gb giga gigas", 'b', 1_073_741_824.0, "GB"),
        ("tb tera teras", 'b', 1_099_511_627_776.0, "TB"),
        ("celsius c", 't', 0.0, "°C"),
        ("fahrenheit f", 't', 1.0, "°F"),
        ("kelvin k", 't', 2.0, "K"),
    ];
    let of = ALL.iter().find(|u| !w.is_empty() && is_in(w, u.0))?;
    Some(Unit { kind: of.1, factor: of.2, label: of.3 })
}

/// "10 km em milhas", "quantos gramas tem 2 libras". None when it is not about units.
pub fn convert(text: &str) -> Option<String> {
    let t = read(&text.replace("km/h", "kmh").replace('°', " "));
    let grade = |i: usize| i + usize::from(one_of(&t, i, "grau graus"));
    let (v, from, after) = (0..t.len()).find_map(|i| {
        let (v, n) = number(&t, i)?;
        let n = grade(n);
        Some((v, unit(at(&t, n))?, n + 1))
    })?;
    let to = if one_of(&t, after, "em para pra") && after + 1 < t.len() {
        unit(at(&t, grade(after + 1)))
    } else {
        (0..t.len()).filter(|i| one_of(&t, *i, "quantos quantas")).find_map(|i| unit(at(&t, i + 1)))
    };
    let to = to.filter(|to| to.kind == from.kind)?;
    let x = v.to_f64()?;
    let r = if from.kind == 't' {
        let c = match from.label {
            "°F" => (x - 32.0) * 5.0 / 9.0,
            "K" => x - 273.15,
            _ => x,
        };
        match to.label {
            "°F" => c * 9.0 / 5.0 + 32.0,
            "K" => c + 273.15,
            _ => c,
        }
    } else {
        x * from.factor / to.factor
    };
    let r = from_f64(r)?;
    let small = r.abs() < Decimal::new(1, 2) && !r.is_zero();
    let shown = if small { crate::talk::written(r, 0, 6) } else { say(r) };
    Some(format!("{} {} = {shown} {}", say(v), from.label, to.label))
}

/// A sum or a change of units, as the answer of the conversation.
pub fn answer(text: &str) -> Option<String> {
    convert(text).or_else(|| {
        let a = solve(text)?;
        Some(match a.right {
            Some(true) => tr!("Isso mesmo: {}", a.line),
            Some(false) => tr!("Na verdade, {}", a.line),
            None => a.line,
        })
    })
}
