//! Ways that worked, kept to be repeated without the AI: the class Routine of src/Agent.cs, with the same file. Reading and
//! writing the file is of whoever calls.
use crate::apps::escaped;
use crate::clock::Moment;
use crate::json::{quoted, Json};
use crate::rx::rx;
use crate::steps::Line;
use crate::talk::is_in;
use boxbox_guarda::address::decode;
use boxbox_guarda::guard::mine;
use boxbox_guarda::text::{short, units, words};

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Routine {
    pub request: String,
    /// As they are written: "clicar "Salvar"".
    pub steps: Vec<String>,
    /// "2026-12-29 12:00:00", when it was learned or used.
    pub time: String,
    pub used: usize,
    pub fails: usize,
    /// Shown by the person, not found by the AI.
    pub taught: bool,
}

/// The most that are kept.
const MOST: usize = 80;

/// Every drawing is thought of again: repeating the clicks of the last one would repeat its mistakes.
pub fn drawn(step: &str) -> bool {
    rx!(r"^(?:desenhar|tracar|pintar)\b").hit(step)
}

/// The file. None when it is not one: then it is not to be written over.
pub fn load(text: &str) -> Option<Vec<Routine>> {
    let Json::List(all) = Json::read(text.trim_start_matches('\u{feff}'))? else { return None };
    let one = |r: &Json| Routine {
        request: r.text("Request"),
        steps: r.get("Steps").map(Json::list).unwrap_or_default().iter().filter_map(|s| s.str().map(str::to_owned)).collect(),
        time: r.text("Time"),
        used: r.count("Used"),
        fails: r.count("Fails"),
        taught: r.flag("Taught") == Some(true),
    };
    let good = |r: &Routine| !r.request.is_empty() && !r.steps.is_empty() && (r.taught || !r.steps.iter().any(|s| drawn(s)));
    Some(all.iter().map(one).filter(good).collect())
}

pub fn save(all: &[Routine]) -> String {
    let one = |r: &Routine| {
        let steps: Vec<String> = r.steps.iter().map(|s| quoted(s)).collect();
        format!(
            "{{\"Request\":{},\"Steps\":[{}],\"Time\":{},\"Used\":{},\"Fails\":{},\"Taught\":{}}}",
            quoted(&r.request),
            steps.join(","),
            quoted(&r.time),
            r.used,
            r.fails,
            r.taught
        )
    };
    format!("[{}]", all.iter().map(one).collect::<Vec<_>>().join(","))
}

/// The request without the words that change nothing in it.
pub fn key(request: &str) -> String {
    let mut w = words(request);
    w.retain(|x| !is_in(x, "por favor pode o a os as um uma pra para mim ai agora box boxbox"));
    w.join(" ")
}

pub fn find(all: &[Routine], request: &str) -> Option<usize> {
    let k = key(request);
    all.iter().position(|r| !k.is_empty() && key(&r.request) == k)
}

/// The same request with something else in the middle: whoever learned "pesquisa tênis na loja X e ordena por preço" also knows
/// how to do it for "bota". What changes has to be exactly what was typed or put in an address; if any other word is
/// different, it is another request. The place of the way in the list, and its steps for this request.
pub fn fit(all: &[Routine], request: &str) -> Option<(usize, Vec<String>)> {
    let now = words(request);
    all.iter().enumerate().find_map(|(i, r)| {
        let was = words(&r.request);
        let head = was.iter().zip(&now).take_while(|(a, b)| a == b).count();
        let tail = was[head..].iter().rev().zip(now[head..].iter().rev()).take_while(|(a, b)| a == b).count();
        let (old, fresh) = (was.len() - head - tail, now.len() - head - tail);
        if !(1..=8).contains(&old) || !(1..=12).contains(&fresh) || head < 1 || head + tail < 2 {
            return None;
        }
        let (gone, put) = (was[head..head + old].join(" "), said(request, head, fresh)?);
        Some((i, changed(&r.steps, &gone, &put)?))
    })
}

/// The steps with one thing in the place of another. None when it was not typed anywhere, or when it was clicked on: with
/// another name nobody knows what there is.
fn changed(steps: &[String], gone: &str, put: &str) -> Option<Vec<String>> {
    let (mut out, mut used) = (Vec::new(), false);
    for s in steps {
        let mut x = Line::parse(s)?;
        let text = x.text.clone().unwrap_or_default();
        if x.verb == "escrever" && has(&text, gone) {
            x.text = Some(swap(&text, gone, put)?);
            used = true;
        } else if let Some((page, sent)) = x.target.clone().split_once('?').filter(|_| x.verb == "abrir") {
            if has(&open(sent), gone) {
                x.target = format!("{page}?{}", asked(sent, gone, put)?);
                used = true;
            }
        } else if has(&x.target, gone) {
            return None;
        }
        out.push(x.to_string());
    }
    used.then_some(out)
}

fn open(sent: &str) -> String {
    decode(&sent.replace('+', " "))
}

/// What an address asks for, with the change. None when no part of it has the thing whole.
fn asked(sent: &str, gone: &str, put: &str) -> Option<String> {
    let mut one = false;
    let parts: Vec<String> = sent
        .split('&')
        .map(|p| {
            let new = p.split_once('=').and_then(|(name, v)| {
                let v = Some(open(v)).filter(|v| has(v, gone))?;
                Some(format!("{name}={}", escaped(&swap(&v, gone, put)?)))
            });
            one |= new.is_some();
            new.unwrap_or_else(|| p.to_owned())
        })
        .collect();
    one.then(|| parts.join("&"))
}

fn has(text: &str, what: &str) -> bool {
    format!(" {} ", words(text).join(" ")).contains(&format!(" {what} "))
}

/// Where each piece between spaces begins and ends.
fn pieces(s: &str) -> Vec<(usize, usize)> {
    rx!(r"\S+").all(s).iter().filter_map(|m| m.get(0)).map(|m| (m.start(), m.end())).collect()
}

/// The words of the request as they were written, with their accents and capitals.
fn said(request: &str, from: usize, count: usize) -> Option<String> {
    let mut l = Vec::new();
    for (a, b) in pieces(request) {
        match words(&request[a..b]).len() {
            0 => {}
            1 => l.push((a, b)),
            _ => return None,
        }
    }
    let all = l.get(from..from + count)?;
    let text = &request[all.first()?.0..all.last()?.1];
    Some(text.trim_matches([' ', ',', '.', '"', '!']).to_owned())
}

fn swap(text: &str, gone: &str, put: &str) -> Option<String> {
    let (all, gone) = (pieces(text), gone.split(' ').collect::<Vec<_>>());
    let same = |w: &&[(usize, usize)]| w.iter().zip(&gone).all(|((a, b), g)| words(&text[*a..*b]).join(" ") == *g);
    let at = all.windows(gone.len()).find(same)?;
    Some(format!("{}{put}{}", &text[..at[0].0], &text[at[at.len() - 1].1..]))
}

/// Ways that already worked in the same programs, for other requests: where things are does not change from one to the next.
pub fn near(all: &[Routine], request: &str, apps: &[String]) -> String {
    let own = key(request);
    let of = |r: &&Routine| {
        let (asked, first) = (words(&r.request), words(r.steps.first().map_or("", String::as_str)));
        let named = |a: &String| words(a).first().is_some_and(|p| units(p) > 2 && (asked.contains(p) || first.contains(p)));
        r.fails == 0 && key(&r.request) != own && r.steps.len() > 1 && apps.iter().any(named)
    };
    let tell = |r: &Routine| format!("“{}”: {}", short(&r.request, 80), short(&r.steps.join(" > "), 260));
    all.iter().rev().filter(of).take(3).map(tell).collect::<Vec<_>>().join("\n")
}

/// Drops what stopped being useful: what failed twice in a row, and what was learned long ago and never asked for again. How
/// many went away.
pub fn prune(all: &mut Vec<Routine>, now: Moment) -> usize {
    let had = all.len();
    all.retain(|r| {
        let most = if r.used == 0 { 60 } else { 180 };
        let old = r.time.get(..16).and_then(Moment::parse).is_some_and(|t| t.plus(most * 86_400) < now);
        r.taught || r.fails < 2 && !old
    });
    had - all.len()
}

/// Only what depends on the request alone is kept: a text written from what was on the screen would be wrong the next time.
pub fn worth(done: &[Line], request: &str) -> bool {
    let own = |s: &Line| {
        let sent = s.target.split_once('?').map(|(_, q)| rx!(r"[^\p{L}\p{Nd}]+").swap(&decode(q), " "));
        match s.verb.as_str() {
            "ponto" | "perguntar" => false,
            _ if s.id.is_some() && s.target.is_empty() => false,
            "escrever" => mine(s.text.as_deref().unwrap_or(""), request),
            "abrir" => sent.is_none_or(|q| mine(&q, &format!("{request} q k term query search"))),
            _ => true,
        }
    };
    (2..=25).contains(&done.len()) && done.iter().all(own)
}

/// The steps the AI chose as the needed ones, only if each was really done, in the same order.
pub fn straight(done: &[Line], chosen: &[String]) -> Option<Vec<Line>> {
    let (all, mut at, mut way) = (done.iter().map(Line::to_string).collect::<Vec<_>>(), 0, Vec::new());
    for k in chosen.iter().map(|k| k.trim()).filter(|k| !k.is_empty()) {
        let i = at + all[at..].iter().position(|s| s == k)?;
        way.push(done[i].clone());
        at = i + 1;
    }
    (!way.is_empty()).then_some(way)
}

/// Keeps the way of a request in the place of the one there was, unless it was taught by the person.
pub fn learn(all: &mut Vec<Routine>, request: &str, way: &[Line], now: Moment) -> bool {
    let steps: Vec<String> = way.iter().map(Line::to_string).collect();
    let k = key(request);
    let taught = all.iter().any(|r| r.taught && key(&r.request) == k);
    if taught || !worth(way, request) || steps.iter().any(|s| drawn(s)) {
        return false;
    }
    all.retain(|r| key(&r.request) != k);
    all.push(Routine { request: request.to_owned(), steps, time: stamp(now), ..Routine::default() });
    if all.len() > MOST {
        if let Some(i) = all.iter().position(|r| !r.taught) {
            all.remove(i);
        }
    }
    true
}

/// "2026-12-29 12:00:00".
pub fn stamp(m: Moment) -> String {
    let ((y, mo, d), s) = (m.date(), m.seconds_of_day());
    format!("{y:04}-{mo:02}-{d:02} {:02}:{:02}:{:02}", s / 3600, s % 3600 / 60, s % 60)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn way(steps: &[&str]) -> Vec<Line> {
        steps.iter().map(|s| Line::parse(s).expect("a step")).collect()
    }

    #[test]
    fn the_file_comes_back_the_same() {
        let r = Routine { request: "abre \"tudo\"".into(), steps: vec!["abrir notas".into(), "escrever - | a\\nb".into()], time: "2026-12-29 12:00:00".into(), used: 3, fails: 1, taught: true };
        assert_eq!(load(&save(std::slice::from_ref(&r))), Some(vec![r]));
        assert_eq!((load("[]"), load("{}"), load("oi")), (Some(Vec::new()), None, None));
        let lost = r#"[{"Request":"x y","Steps":["desenhar | um gato"]},{"Request":"","Steps":["ler"]},null]"#;
        assert_eq!(load(lost), Some(Vec::new()));
    }

    #[test]
    fn what_stopped_being_useful_goes_away() {
        let now = Moment::new(2026, 12, 25, 0, 0).expect("a day");
        let r = |time: &str, used, fails, taught| Routine { time: time.into(), used, fails, taught, ..Routine::default() };
        let mut all = vec![r("2026-09-01 10:00:00", 0, 0, false), r("2026-09-01 10:00:00", 4, 0, false), r("", 0, 2, false), r("2020-01-01 10:00:00", 0, 5, true)];
        assert_eq!((prune(&mut all, now), all.len(), all[0].used, all[1].taught), (2, 2, 4, true));
    }

    #[test]
    fn learns_only_what_the_request_says() {
        let (mut all, now) = (Vec::new(), Moment::new(2026, 12, 29, 9, 30).expect("a day"));
        let ask = "anota comprar pão nas notas";
        assert!(!learn(&mut all, ask, &way(&["abrir notas", "escrever \"Nota\" | saldo 1234"]), now));
        assert!(learn(&mut all, ask, &way(&["abrir notas", "escrever \"Nota\" | comprar pão"]), now));
        assert!(learn(&mut all, ask, &way(&["abrir notas", "clicar \"Nova\"", "escrever \"Nota\" | comprar pão"]), now));
        assert_eq!((all.len(), all[0].steps.len(), all[0].time.as_str()), (1, 3, "2026-12-29 09:30:00"));
        all[0].taught = true;
        assert!(!learn(&mut all, ask, &way(&["abrir notas", "escrever \"Nota\" | comprar pão"]), now));
    }

    #[test]
    fn only_steps_that_were_done_and_in_order() {
        let done = way(&["clicar \"A\"", "clicar \"B\"", "clicar \"C\""]);
        let chosen = |l: &[&str]| straight(&done, &l.iter().map(|s| (*s).to_owned()).collect::<Vec<_>>()).map(|w| w.len());
        assert_eq!(chosen(&["clicar \"A\"", " clicar \"C\" "]), Some(2));
        assert_eq!((chosen(&["clicar \"C\"", "clicar \"A\""]), chosen(&["clicar \"D\""]), chosen(&[""])), (None, None, None));
    }
}
