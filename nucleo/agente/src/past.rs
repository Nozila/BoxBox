//! Finding something in what was said before, also in the conversations that no longer fit in the diary: `Past` of the C#. It needs
//! no AI: it is the same search used on the notes.
use crate::clock::{when, Moment};
use crate::diary::{is, said, time};
use crate::json::Json;
use crate::lang::t;
use crate::tr;
use crate::recall::find;
use crate::rx::{rx, Rx};
use crate::talk::{after, prefix, upper};
use boxbox_guarda::text::{plain, units, words};

/// A question and what was answered, which is what somebody remembers of a conversation.
#[derive(Debug, Clone, Default)]
struct Exchange {
    at: Option<Moment>,
    mine: String,
    reply: String,
}

fn asks() -> &'static Rx {
    rx!(r"^(?:(?:box box )?(?:o que (?:a gente|nos|eu e voce|eu)?(?: ja)? ?(?:conversou|conversamos|falou|falamos|falei|disse|perguntei|pedi)(?: com voce| pra voce)? (?:sobre|de|do|da)|quando (?:foi que )?(?:eu|a gente)? ?(?:falei|falou|perguntei|pedi|falamos)(?: sobre| de| do| da)?|(?:eu )?ja (?:falei|perguntei|pedi)(?: sobre| de| do| da)?|(?:procura|procure|busca|busque|acha|ache)(?: nas| na| em)? (?:nossas |nossa |minhas )?(?:conversas?|historico)(?: antigas?)?(?: por| sobre| de| do| da)?)(?: o| a| os| as)?) ")
}

/// What was asked about, when the sentence is a question about old conversations.
pub(crate) fn about(text: &str) -> Option<String> {
    after(text, asks()).filter(|s| !s.is_empty())
}

fn pair(lines: &[Json]) -> Vec<Exchange> {
    let mut l: Vec<Exchange> = Vec::new();
    for x in lines {
        let (at, mine) = (time(x, "Time"), is(x, "Mine"));
        let far = |e: &Exchange| at.map_or(0, Moment::seconds) - e.at.map_or(0, Moment::seconds) > 600;
        if mine || l.last().is_none_or(far) {
            l.push(Exchange { at, ..Exchange::default() });
        }
        let Some(now) = l.last_mut() else { continue };
        if mine {
            said(x, "Text").clone_into(&mut now.mine);
        } else {
            now.reply = format!("{} {}", now.reply, said(x, "Text")).trim_start().to_owned();
        }
    }
    l
}

pub(crate) fn cut(s: &str, n: usize) -> String {
    let s = rx!(r"\s+").swap(s, " ").trim().to_owned();
    if units(&s) <= n { s } else { format!("{}…", prefix(&s, n).trim_end()) }
}

/// The exchanges that have to do with it, the best first; the same thing asked many times comes once, the last.
pub(crate) fn tell(about: &str, lines: &[Json], now: Moment) -> String {
    let all = pair(lines);
    let got = found(about, &all, 4);
    let mut s = match got.len() {
        0 => return t("Não achei nada sobre isso nas nossas conversas."),
        1 => t("Achei uma conversa:"),
        n => tr!("Achei {} conversas:", n),
    };
    for e in got {
        s += "\n• ";
        if let Some(at) = e.at {
            let year = if at.date().0 == now.date().0 { String::new() } else { tr!(" de {}", at.date().0) };
            s += &format!("{}{year}: ", upper(&when(at, now)));
        }
        if !e.mine.is_empty() {
            s += &format!("“{}” ", cut(&e.mine, 90));
        }
        s += &cut(&e.reply, 160);
    }
    s
}

/// The same for the AI to read, from the last `days`.
pub(crate) fn listed(about: &str, lines: &[Json], days: i64, now: Moment) -> String {
    let mut all = pair(lines);
    all.retain(|e| e.at.is_some_and(|t| now.seconds() - t.seconds() <= days * 86_400));
    let line = |e: &Exchange| {
        let (y, m, d) = e.at.map_or((0, 0, 0), Moment::date);
        format!("conversa de {d:02}/{m:02}/{y}: usuário: {} / Box Box: {}\n", cut(&e.mine, 160), cut(&e.reply, 240))
    };
    found(about, &all, 4).into_iter().map(line).collect()
}

fn found<'a>(about: &str, all: &'a [Exchange], most: usize) -> Vec<&'a Exchange> {
    let texts: Vec<String> = all.iter().map(|e| format!("{} {}", e.mine, e.reply)).collect();
    let mut got: Vec<&Exchange> = Vec::new();
    for i in find(about, &texts.iter().map(String::as_str).collect::<Vec<_>>()) {
        let e = &all[i];
        if asks().hit(&format!("{} ", words(&e.mine).join(" "))) {
            continue;
        }
        if let Some(same) = got.iter_mut().find(|x| !x.mine.is_empty() && plain(&x.mine) == plain(&e.mine)) {
            if e.at > same.at {
                *same = e;
            }
            continue;
        }
        got.push(e);
        if got.len() == most {
            break;
        }
    }
    got
}
