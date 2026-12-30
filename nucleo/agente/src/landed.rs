//! What the program sees by itself at the end of a task: that a line came to say what was asked, that it is being done again, and
//! which line of a list came last or won. `Landed` of the C#. Each rule answers only when the screen leaves one reading. In any
//! doubt it says nothing, and the AI goes on deciding.
use crate::checks::{asked, asks, then};
use crate::keen::{twin, LIGHT};
use crate::rx::{escape, group, rx, Rx};
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::{plain, units, words};
use std::collections::HashSet;
use std::sync::LazyLock;

static ORDERS: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!(r"\b(?:{LIGHT}|anot(?:a|e|ar)|escrev(?:e|a|er)|avis(?:a|e|ar)|abr(?:e|a|ir)|fech(?:a|e|ar)|apag(?:a|ue|ar)|cri(?:a|e|ar)|compr(?:a|e|ar)|imprim(?:e|a|ir)|envi(?:a|e|ar)|traz|traga|trazer|tir(?:a|e|ar)|set|put|change|make|open|close|add|write|send)\b")));
const UNITS: [&str; 11] = ["zero", "um", "dois", "tres", "quatro", "cinco", "seis", "sete", "oito", "nove", "dez"];

/// A word that says nothing by itself.
fn small(w: &str) -> bool {
    rx!(r"^(?:de|da|do|das|dos|em|na|no|nas|nos|a|o|as|os|e|com|para|pra|por|ao|hoje|agora|the|of|in|at|to|and|is|now|today)$").hit(w)
}

/// The lines of a screen that tell something. Kept from every screen it went through, to know which one is new.
pub fn rows(screen: &str) -> Vec<String> {
    let texts = rx!(r"(?m)^\s*(?:\d+ )?texto (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen);
    let tabs = rx!(r"(?m)^\s*(?:\d+ )?aba (.+?) \[selecionad[ao]\]\s*$").all(screen);
    texts.iter().chain(&tabs).map(|m| group(m, 1).trim().to_owned()).collect()
}

fn number(w: String) -> String {
    let i = match w.as_str() {
        "uma" => Some(1),
        "duas" => Some(2),
        _ => UNITS.iter().position(|u| *u == w),
    };
    i.map_or(w, |i| i.to_string())
}

fn digits(w: &str) -> bool {
    rx!(r"^\d+$").hit(w)
}

/// The words, with "dois" as "2".
fn told(text: &str) -> Vec<String> {
    words(&plain(text)).into_iter().map(number).collect()
}

/// What is wanted, without what is refused ("inteira não"), without how it was ("tá em polegada", "de terça pra quinta") and
/// without what goes away ("troca a Ana por Bia").
pub fn wanted(request: &str) -> String {
    let t = plain(request);
    let t = rx!(r"(?:^|(?<=[,.;:!]))[^,.;:!]*\bnao\b\s*(?=[,.;:!]|$)").swap(&t, " ");
    let t = rx!(r"\b(?:nao|sem|nunca|em vez d[eoa]|no lugar d[eoa]|menos|exceto|not|without|instead of|except)\b[^,.;:!]*").swap(&t, " ");
    let t = rx!(r"\b(?:ta|esta|estao|tava|estava|era|is|was) (?:(?:em|no|na|com|in|on|at) )?[\p{L}\d]+").swap(&t, " ");
    // "De terça pra quinta", and not "um de meia pra mim".
    let t = rx!(r"\b(?:de|do|da|from) [\p{L}\d]+ (?=(?:pra|para|pro|to)\b(?! (?:mim|eu|elas?|eles?|a gente|nos|me|us|him|her)\b))").swap(&t, " ");
    let gone = rx!(r"\b(troc\w*|troqu\w*|substitu\w*|replace) (?:(?:o|a|os|as|the) )?[\p{L}\d]+ (?=(?:por|pelo|pela|with|by)\b)");
    let (mut out, mut at) = (String::new(), 0);
    for m in gone.all(&t) {
        let Some(whole) = m.get(0) else { continue };
        out.extend([&t[at..whole.start()], group(&m, 1), " "]);
        at = whole.end();
    }
    out + &t[at..]
}

/// "Bota em centímetro": "Régua em polegadas" became "Régua em centímetros". The new line, or None. Every word that changed has
/// to be of the request, and every number of the request has to be there.
pub fn turned(request: &str, was: &HashSet<String>, screen: &str) -> Option<String> {
    if was.is_empty() || asks(request) || asked(request) || then(request).is_some() {
        return None;
    }
    let t = wanted(request);
    if rx!(r"\b(?:depois|tambem|cada|todos|todas|then|also|each|all|every)\b|\be (?:o|a|os|as|um|uma|pro|pra|no|na)\b").hit(&t) || ORDERS.all(&t).len() > 1 {
        return None;
    }
    // Somebody was named, and is not here.
    let here = plain(screen);
    if rx!(r"(?<=[\p{Ll},] )\p{Lu}\p{Ll}{2,}").all(request.trim()).iter().any(|m| !here.contains(&plain(group(m, 0)))) {
        return None;
    }
    let ask = told(&t);
    let of = |w: &String| ask.iter().any(|x| if digits(w) || units(w) < 4 { x == w } else { twin(x, w) });
    let before: Vec<Vec<String>> = was.iter().map(|b| told(b)).collect();
    rows(screen).into_iter().filter(|line| !was.contains(line)).find(|line| {
        let now = told(line);
        if ask.iter().any(|w| digits(w) && w != "1" && !now.contains(w)) {
            return false;
        }
        before.iter().any(|then| {
            if !now.iter().any(|w| units(w) > 3 && !digits(w) && then.contains(w)) || then.iter().all(|w| now.contains(w)) {
                return false;
            }
            let fresh: Vec<&String> = now.iter().filter(|w| !then.contains(w) && !small(w)).collect();
            fresh.iter().any(|w| units(w) > 3 || digits(w)) && fresh.into_iter().all(of)
        })
    })
}

/// The first four letters.
fn head(w: &str) -> String {
    w.chars().take(4).collect()
}

/// "Fechei uma aba sem querer": "Reabrir aba fechada" was pressed, and there is a line that was not there, saying "reaberta". What
/// was pressed has to be about what was asked, by two words.
pub fn redid(request: &str, pressed: &str, was: &HashSet<String>, screen: &str) -> Option<String> {
    if asks(request) || asked(request) {
        return None;
    }
    let (name, ask) = (words(&plain(pressed)), words(&plain(request)));
    let first = name.first().filter(|w| name.len() > 1 && rx!(r"^[a-z]{4,}[aei]r$").hit(w))?;
    let near = |w: &str| ask.iter().any(|x| x == w || units(x) > 4 && units(w) > 4 && head(x) == head(w));
    if name.iter().filter(|w| *w != first && units(w) > 2 && !small(w) && near(w)).count() < 2 {
        return None;
    }
    let did = Rx::new(&format!("^{}[a-z]*(?:[aiu]d|rt|st|it)[oa]s?$", head(first)));
    rows(screen).into_iter().find(|line| !was.contains(line) && words(&plain(line)).iter().any(|w| did.hit(w)))
}

/// "A máquina já lavou tudo, agora é só secar", and the screen says "Lavando": it is doing again what was already done. What it
/// says, or None.
pub fn again(request: &str, screen: &str) -> Option<String> {
    let p = plain(request);
    let m = rx!(r"\bja (?:foi |foram )?([a-z]{3,}?)(?:ou|eu|iu|aram|eram|iram|ei|ad[oa]s?|id[oa]s?)\b").caps(&p)?;
    let now = Rx::new(&format!(r"(?m)^(?:janela: |\s*(?:\d+ )?texto )[^\r\n]*?\b({}(?:ando|endo|indo))\b", escape(group(&m, 1))));
    let s = plain(screen);
    let on = now.caps(&s)?;
    Some(format!("a tela diz “{}”, e isso a pessoa disse que já foi feito: pare e faça o que falta", group(&on, 1)))
}

/// "Vai ter intérprete na palestra de abertura?", and the list has "Palestra de abertura, 09:00": the answer is inside. The only
/// one that says two words of the question, and that was not opened yet.
pub fn inside<'s>(request: &str, seen: &'s Sight, past: &dyn Fn(&str) -> bool) -> Option<&'s Spot> {
    if seen.shut.is_some() || !asks(request) {
        return None;
    }
    let ask: Vec<String> = words(&plain(request)).into_iter().filter(|w| units(w) > 3).collect();
    let (mut best, mut most, mut tie) = (None, 1, false);
    for x in &seen.spots {
        if x.off || x.name.is_empty() || !matches!(x.kind.as_str(), "item" | "link" | "aba") || past(&x.name) {
            continue;
        }
        let same: HashSet<String> = words(&plain(&x.name)).into_iter().filter(|w| units(w) > 3 && ask.iter().any(|a| twin(a, w))).collect();
        if same.len() < 2 || same.len() < most {
            continue;
        }
        tie = same.len() == most && best.is_some();
        (most, best) = (same.len(), Some(x));
    }
    best.filter(|_| !tie)
}

/// What puts the rows in order.
#[derive(Clone, Copy, PartialEq, Eq)]
enum By {
    Date,
    Number,
}

/// "Qual nasceu por último", "quem ganhou a votação": the row, by its dates or its numbers. Every row has to have one, and only one.
pub fn first(request: &str, says: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if !rx!(r"\b(?:qual|quais|que|quem|which|what|who)\b").hit(&t) || rx!(r"\b(?:nao|penultim\w*|segund[oa]|terceir[oa]|proxim[oa]s?|da (?:lista|fila)|not|second|third|next)\b").hit(&t) {
        return None;
    }
    let ways = [
        (By::Date, true, rx!(r"\bpor ultimo\b|\bultim[oa]\b|\bmais recente\b|\b(?:last|latest|newest)\b").hit(&t)),
        (By::Date, false, rx!(r"\bprimeir[oa]\b|\bmais antig[oa]\b|\b(?:first|oldest|earliest)\b").hit(&t)),
        (By::Number, true, rx!(r"\b(?:ganhou|venceu|vencedor\w*|mais votad[oa]s?|won|winner)\b").hit(&t)),
        (By::Number, false, rx!(r"\b(?:perdeu|menos votad[oa]s?|lost)\b").hit(&t)),
    ];
    let mut one = ways.into_iter().filter(|w| w.2);
    let (Some((by, up, _)), None) = (one.next(), one.next()) else { return None };
    let say = plain(says);
    let (mut best, mut tie, mut named, mut count) = (None::<(f64, String)>, false, false, 0);
    let (mut unit, mut years, mut bare, mut winter, mut turn) = (None::<String>, false, false, false, false);
    for m in rx!(r"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen) {
        let l = group(&m, 1);
        let who = plain(l.split([',', ':']).next().unwrap_or(""));
        let who = who.trim();
        named |= units(who) > 1 && Rx::new(&format!(r"(?<![\p{{L}}\d]){}(?![\p{{L}}\d])", escape(who))).hit(&say);
        let v = match by {
            By::Date => {
                let d = rx!(r"(?<![\d/])(\d{1,2})/(\d{1,2})(?:/(\d{4}))?(?![\d/])").all(l);
                let [d] = d.as_slice() else { return None };
                let part = |i: usize| group(d, i).parse::<u32>().ok();
                let (day, month, year) = (part(1)?, part(2)?, part(3));
                if !(1..=12).contains(&month) || !(1..=31).contains(&day) {
                    return None;
                }
                (years, bare) = (years || year.is_some(), bare || year.is_none());
                (winter, turn) = (winter || month > 10, turn || month < 3);
                f64::from(year.unwrap_or(0) * 400 + month * 32 + day)
            }
            By::Number => {
                let d = rx!(r"(?<![\d.,:/])(\d+(?:\.\d{3})*(?:,\d+)?)(?![\d/:])\s?(%|\p{L}+)?").all(l);
                let [d] = d.as_slice() else { return None };
                let own = plain(group(d, 2)).trim_end_matches('s').to_owned();
                if unit.get_or_insert_with(|| own.clone()) != &own {
                    return None;
                }
                group(d, 1).replace('.', "").replace(',', ".").parse().ok()?
            }
        };
        count += 1;
        let had = best.as_ref().map(|b| b.0);
        if had.is_none_or(|b| if up { v > b } else { v < b }) {
            (best, tie) = (Some((v, l.to_owned())), false);
        } else if had == Some(v) {
            tie = true;
        }
    }
    // Without the year, December may be before January or after it.
    if count < 2 || tie || !named || years && bare || bare && winter && turn {
        return None;
    }
    // Who won by time is who took less.
    if by == By::Number && !rx!(r"^(?:voto|ponto|%|vote|point|pt)$").hit(unit.as_deref().unwrap_or("")) {
        return None;
    }
    best.map(|b| b.1)
}
