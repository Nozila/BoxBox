//! "Which one arrives earliest", "the cheapest", "the heaviest": comparing the lines of a list is arithmetic, not reading.
//! `Wits.Ranked` of src/Wits.cs.
use crate::rx::{escape, group, rx, Captures, Rx};
use crate::talk::{lower, prefix};
use boxbox_guarda::text::{plain, units, words};

/// One value of a line, with the word before it, that says what it is: "chega 10:25".
struct Value {
    label: String,
    size: f64,
    unit: String,
}

/// 1 when the question wants the highest, -1 for the lowest. None when it is neither, or both.
fn side(ask: &str) -> Option<f64> {
    let low = rx!(r"\bmais (?:em conta|cedo|barat[oa]s?|leves?|curt[oa]s?|perto|baix[oa]s?|vazi[oa]s?|ras[oa]s?|estreit[oa]s?|fri[oa]s?|pequen[oa]s?)\b|\bmenor(?:es)?\b|\b(?:earliest|cheapest|lightest|shortest|closest|smallest|lowest)\b").hit(ask);
    let high = rx!(r"\bmais (?:tarde|car[oa]s?|pesad[oa]s?|long[oea]s?|distantes?|alt[oa]s?|chei[oa]s?|fund[oa]s?|larg[oa]s?|quentes?|grandes?)\b|\bmaior(?:es)?\b|\b(?:latest|heaviest|longest|farthest|biggest|largest|highest)\b|\bmost expensive\b").hit(ask);
    if low == high {
        // "Ocupa mais", "pesa menos", "custa mais": the measure is in the verb.
        let verb = takes(ask).filter(|_| !low)?;
        return Some(if verb.1 { 1.0 } else { -1.0 });
    }
    Some(if high { 1.0 } else { -1.0 })
}

/// The verb of "ocupa mais", and whether it wants the most.
fn takes(ask: &str) -> Option<(String, bool)> {
    let m = rx!(r"\b(ocup(?:a|am|ando)|pes(?:a|am)|cust(?:a|am)|takes?(?: up)?|weighs?|costs?) (?:o |a |the )?(mais|menos|most|least)\b").caps(ask)?;
    Some((group(&m, 1).to_owned(), matches!(group(&m, 2), "mais" | "most")))
}

fn value(m: &Captures, clock: bool) -> Option<Value> {
    let number = |i: usize| group(m, i).parse::<f64>().unwrap_or(0.0);
    let (colon, h) = (m.get(3).is_some(), m.get(5).is_some());
    if (colon || h) != clock {
        return None;
    }
    let label = plain(group(m, 1));
    if clock {
        let size = if colon { number(3) * 60.0 + number(4) } else { number(5) * 60.0 + number(6) };
        return Some(Value { label, size, unit: String::new() });
    }
    let size = group(m, 7).replace('.', "").replace(',', ".").parse::<f64>().ok()?;
    let unit = if m.get(2).is_some() { "$".to_owned() } else { group(m, 8).to_lowercase() };
    let (size, unit) = match unit.as_str() {
        "g" => (size / 1000.0, "kg".to_owned()),
        "mb" => (size / 1024.0, "gb".to_owned()),
        "m" => (size / 1000.0, "km".to_owned()),
        _ => (size, unit),
    };
    Some(Value { label, size, unit })
}

/// The word that every value counted by has before it, when the lines have more than one: the question says which. None when
/// it does not, or says two.
fn counted(ask: &str, row: &[Value]) -> Option<String> {
    let asks = words(ask);
    let same = |label: &str, w: &str| {
        w == label && units(w) > 2 || units(label) > 3 && units(w) > 3 && prefix(w, 4) == prefix(label, 4)
    };
    let mut said = row.iter().map(|v| &v.label).filter(|l| units(l) > 2 && asks.iter().any(|w| same(l, w)));
    let by = said.next()?;
    said.all(|l| l == by).then(|| by.clone())
}

/// Metres do not tell which one is hotter. A unit that is not known is left alone.
fn suits(ask: &str, unit: &str) -> bool {
    let kind = match unit {
        "km" | "cm" | "mm" => "size",
        "kg" => "weight",
        "$" => "money",
        "gb" => "data",
        "%" => "share",
        "c" => "heat",
        _ => return true,
    };
    if let Some((verb, _)) = takes(ask) {
        return match &verb[..4] {
            "ocup" | "take" => matches!(kind, "data" | "share"),
            "cust" | "cost" => kind == "money",
            _ => matches!(kind, "weight" | "data"),
        };
    }
    let of = if rx!(r"\b(?:quentes?|fri[oa]s?|hot|cold)\b").hit(ask) {
        "heat"
    } else if rx!(r"\b(?:pesad[oa]s?|leves?|heaviest|lightest)\b").hit(ask) {
        "weight"
    } else if rx!(r"\b(?:barat[oa]s?|em conta|car[oa]s?|cheapest|expensive)\b").hit(ask) {
        "money"
    } else if matches!(kind, "weight" | "heat") && rx!(r"\b(?:curt[oa]s?|perto|ras[oa]s?|estreit[oa]s?|long[oea]s?|distantes?|fund[oa]s?|larg[oa]s?|alt[oa]s?|shortest|longest|closest|farthest)\b").hit(ask) {
        "size"
    } else {
        kind
    };
    of == kind
}

/// Each line has its values, and the word before each one says what it is ("sai 09:10, chega 10:25"); the question says which
/// of them counts. Gives back the winning line, or None when there is any doubt.
pub fn ranked(request: &str, says: &str, screen: &str) -> Option<String> {
    let (ask, say) = (plain(request), plain(says));
    if !rx!(r"\b(?:qual|quais|que|quem|which|what|who)\b").hit(&ask) || rx!(r"\b(?:nao|not|segund[oa]|second)\b").hit(&ask) {
        return None;
    }
    let side = side(&ask)?;
    let clock = rx!(r"\bmais (?:cedo|tarde)\b|\b(?:earliest|latest)\b").hit(&ask);
    let numbers = rx!(r"(?:(\p{L}{3,})\s+(?:(?:às|a|as|de|at)\s+)?)?(R\$ ?|\$ ?)?(?<![\d.,:/])(?:(\d{1,2}):(\d{2})|(\d{1,2})h(\d{2})?|(\d+(?:\.\d{3})*(?:,\d+)?))(?![\d/:])\s?(%|[a-zA-Z]{1,3}\b)?");
    let (mut lines, mut rows, mut named) = (Vec::new(), Vec::<Vec<Value>>::new(), false);
    for m in rx!(r"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen) {
        let line = group(&m, 1);
        let cut = line.find(", ").filter(|c| *c > 0)?;
        let who = plain(&line[..cut]).trim().to_owned();
        named |= units(&who) > 1 && Rx::new(&format!(r"(?<![\p{{L}}\d]){}(?![\p{{L}}\d])", escape(&who))).hit(&say);
        // "River das Pedras" is still the Rio das Pedras.
        let own: Vec<String> = words(&who).into_iter().filter(|w| units(w) > 4).collect();
        named |= !own.is_empty() && own.iter().all(|w| words(&say).contains(w));
        let row: Vec<Value> = numbers.all(&line[cut..]).iter().filter_map(|m| value(m, clock)).collect();
        if row.is_empty() {
            return None;
        }
        lines.push(line);
        rows.push(row);
    }
    if rows.len() < 2 || !named {
        return None;
    }
    if rx!(r"\b(?:barat|em conta\b|car[oa]s?\b|cheap|expensive)").hit(&ask) {
        for row in rows.iter_mut().filter(|r| r.iter().any(|v| v.unit == "$")) {
            row.retain(|v| v.unit == "$");
        }
    }
    let by = if rows.iter().any(|r| r.len() > 1) { Some(counted(&ask, &rows[0])?) } else { None };
    let mut fits = Vec::new();
    for row in &rows {
        let mut fit = row.iter().filter(|v| by.as_ref().is_none_or(|b| v.label == *b));
        match (fit.next(), fit.next()) {
            (Some(one), None) => fits.push(one),
            _ => return None,
        }
    }
    if !suits(&ask, &fits[0].unit) {
        return None;
    }
    let (mut best, mut tie) = (0, false);
    for (i, v) in fits.iter().enumerate().skip(1) {
        if v.unit != fits[0].unit {
            return None;
        }
        let ahead = (v.size - fits[best].size) * side;
        if ahead > 0.0 {
            (best, tie) = (i, false);
        } else if ahead == 0.0 {
            tie = true;
        }
    }
    (!tie).then(|| lines[best].to_owned())
}

/// "Quantos dias de férias eu ainda tenho?", with "Direito: 30 dias" and "Já tirados: 12 dias" on the screen: what is left is the
/// difference, and a small AI says the whole. None when the screen says it by itself or there is more than one way to count.
pub fn left(request: &str, screen: &str) -> Option<String> {
    let asks = rx!(r"\b(?:quant[oa]s?|how (?:many|much))\b.*\b(?:ainda|rest(?:a|am|ou|aram)|sobr(?:a|am|ou|aram)|still|left|remain(?:s|ing)?)\b");
    if !asks.hit(&plain(request)) {
        return None;
    }
    let (mut all, mut gone, mut unit) = (None::<(String, u32)>, None::<(String, u32)>, None::<String>);
    for m in rx!(r"(?m)^\s*(?:\d+ )?(?:texto|item) (\p{L}[\p{L} ]*?): ([0-9]{1,6})(?: (\p{L}{1,12}))?\s*$").all(screen) {
        let (name, own) = (group(&m, 1), plain(m.get(3).map_or("", |g| g.as_str())));
        let n = plain(name);
        if rx!(r"\b(?:rest|sobr|saldo|dispon|falta|left|remain|available|balance)").hit(&n) {
            return None;
        }
        let side = if rx!(r"\b(?:direito|total|franquia|limite|pacote|contratad|entitle|allowance|limit)").hit(&n) {
            &mut all
        } else if rx!(r"\b(?:tirad|usad|gast|utilizad|consumid|used|taken|spent)").hit(&n) {
            &mut gone
        } else {
            continue;
        };
        if side.replace((lower(name), group(&m, 2).parse().ok()?)).is_some() || unit.as_ref().is_some_and(|u| *u != own) {
            return None;
        }
        unit = Some(own);
    }
    let ((all, total), (gone, used)) = (all?, gone?);
    let rest = total.checked_sub(used)?;
    let unit = unit.filter(|u| !u.is_empty()).map_or_else(String::new, |u| format!(" {u}"));
    Some(format!("{rest}{unit}: {all} {total}, {gone} {used}"))
}
