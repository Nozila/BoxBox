//! What is kept about the person has to have been said by the person, of themselves: `Proof` of src/Ai.cs. An AI that thinks that it
//! learned something does not make it true, and neither does a text that was pasted.
use crate::diary::{is, said, Diary};
use crate::reflex::{self, Home};
use crate::refusal::{meant, NO};
use crate::rx::{group, rx};
use crate::talk::is_in;
use crate::voice::acts;
use boxbox_guarda::text::{plain, units, words};
use rust_decimal::Decimal;
use std::collections::HashSet;

/// How many sentences of the person, from the last one back, still count.
const BACK: usize = 6;

/// The part of a message that is the person speaking. What they pasted, quoted or handed over to be translated, answered or
/// corrected was said by somebody else.
pub fn voice(line: &str) -> String {
    let s = rx!(r"(?s)```.*?(?:```|$)").swap(line, " ");
    let s = rx!(r"(?m)^\s*>.*$").swap(&s, " ");
    let mut own = String::new();
    let mut at = 0;
    for m in rx!(r#"“[^”]*”|«[^»]*»|"[^"\n]*""#).all(&s).iter().filter_map(|c| c.get(0)) {
        own.push_str(&s[at..m.start()]);
        // A name between quotes is still theirs.
        let inside = m.as_str().trim_matches(['"', '“', '”', '«', '»']).trim();
        own.push_str(if inside.split(' ').count() > 2 { " " } else { m.as_str() });
        at = m.end();
    }
    own.push_str(&s[at..]);
    let s = own.trim();
    let cut = rx!(r"\n|:(?=\s|$)").caps(s).and_then(|c| c.get(0)).map(|m| m.start());
    let head = &s[..cut.unwrap_or(s.len())];
    let p = plain(head);
    let p = p.trim();
    let given = rx!(r"^(?:(?:oi|ei|box box|por favor|pfv?|please|pode|poderia|consegue|can you|voce|me|agora|entao)[ ,]+)*(?:tradu[zc]|corri[gj]|reescrev|revis|resum|respond|escrev|transcrev|parafras|translat|summar|rewrit|proofread|reply|write)").hit(p);
    let told = cut.is_some()
        && (rx!(r"^(?:(?:oi|ei|box box|por favor|pfv?|please|pode|poderia|consegue|can you|voce|me|agora|entao)[ ,]+)*(?:explic|le\b|leia|analis|melhor|olh|vej|ve\b|compar|explain|read|look|check)").hit(p)
            || rx!(r"\b(?:mandou|mandaram|recebi|chegou|disse|falou|escreveu|postou|e-?mail|mensagem|texto|bio|perfil d\w+|anuncio|curriculo|legenda|comentario|said|sent|wrote|message|text|bio)\b").hit(p));
    if !given && !told {
        let pasted = cut.is_some_and(|c| s[c..].starts_with('\n')) && units(s) > 400 && !self::told(head);
        return if pasted { String::new() } else { s.to_owned() };
    }
    rx!(r"(?si)\b(?:e|and)\s+((?:lembr|guard|memoriz|anot|remember)\w*\s.*)$").caps(head).map_or(String::new(), |m| group(&m, 1).to_owned())
}

/// Speaks of oneself, and is not a request nor a question.
pub fn own(line: &str) -> bool {
    let p = plain(line);
    let p = p.trim();
    if p.is_empty() || p.ends_with('?') && !rx!(r"^eu\b").hit(p) {
        return false;
    }
    if rx!(r"\b(?:lembr[ae]|guard[ae]|memoriz[ae]|anot[ae]|nao esquec[ae]|remember)\b").hit(p) {
        return true;
    }
    if rx!(r"\b(?:(?:eu )?(?:gosto|prefiro|adoro|amo|odeio|detesto|curto|moro|trabalho|estudo|nasci|torco|namoro|costumo|jogo|toco|pratico|coleciono)\b|(?:eu )?nao (?:gosto|como|bebo|uso|suporto)\b|(?:me chamo|meu nome|sou|tenho|faco) |alergi|vegan|vegetarian|i (?:like|love|hate|prefer|live|work|study|play|am|have)\b|i.m |my name)").hit(p) {
        return true;
    }
    let home = Home { windows: cfg!(windows), ..Home::default() };
    rx!(r"\b(?:meu|minha|meus|minhas|my)\b").hit(p) && !acts(line, &home) && reflex::plan(line, &home, false).is_none()
}

/// The person said to keep it, with these words.
pub fn told(request: &str) -> bool {
    rx!(r"\b(?:lembr[ae]|guard[ae]|memoriz[ae]|anot[ae]|nao esquec[ae]|remember|keep in mind)\b").hit(&plain(request))
}

/// The person wants something out of the memory, or says that it is wrong.
pub fn drops(request: &str) -> bool {
    let p = plain(request);
    !rx!(r"\bnao (?:esquec|apag)").hit(&p)
        && rx!(r"\b(?:esquec\w*|apag\w*|remov\w*|delet\w*|tir[ae]|exclu\w*|forget|delete|remove)\b|\bnao\b.*\bmais\b|\bno longer\b|\b(?:ta|esta) errad[oa]\b|^(?:isso )?nao (?:e|sou|tenho|moro|gosto|trabalho)\b").hit(&p)
}

/// The beginnings of the words that say something. Tea, a pug and a town of three letters count too.
fn stems(s: &str) -> HashSet<String> {
    let loose = rx!("^(?:gost|pref|ador|odei|dete|cost|usua|pess|nome|cham|para|como|sobr|quan|muit|semp|toda|todo|esta|like|love|user)|^(?:que|por|com|sem|dos|das|nos|nas|aos|uma|uns|num|ele|ela|seu|sua|meu|teu|tua|mas|sim|nao|tem|ter|vai|vou|foi|ser|sao|era|the|and|for|not|his|her|she|him|you|are|was|has|had|its|who|out|can|one|all|any)$");
    let mut o = HashSet::new();
    for w in words(s) {
        if units(&w) > 2 && !loose.hit(&w) {
            o.insert(crate::talk::prefix(&w, 5).to_owned());
        } else if rx!(r"^\d+$").hit(&w) {
            o.insert(w);
        }
    }
    o
}

pub fn fits(fact: &str, line: &str) -> bool {
    !stems(fact).is_disjoint(&stems(line))
}

const MONTHS: &str = "janeiro fevereiro marco abril maio junho julho agosto setembro outubro novembro dezembro";

/// Most of the fact is in what was said, and every number of it is. One true word does not carry an invented one along.
pub fn covers(fact: &str, said: &str) -> bool {
    let (mut has, mut want) = (meant(said, &[]), meant(fact, &[]));
    let denies = |l: &[String]| l.iter().any(|w| w == NO);
    if denies(&want) && !denies(&has) {
        return false;
    }
    want.retain(|w| w != NO);
    let l = words(said);
    has.extend(MONTHS.split(' ').enumerate().filter(|(_, m)| l.iter().any(|w| w == m)).map(|(i, _)| (i + 1).to_string()));
    let number = |w: &str| w.starts_with(char::is_numeric);
    let digits = has.iter().any(|w| number(w));
    // It usually begins with the name of the person.
    if let Some(m) = rx!(r"^\p{L}+").caps(plain(fact).trim()) {
        let first = meant(group(&m, 0), &[]);
        want.retain(|w| has.contains(w) || !first.contains(w));
    }
    if digits && want.iter().any(|w| number(w) && !has.contains(w)) {
        return false;
    }
    want.iter().filter(|w| has.contains(w)).count() * 2 > want.len()
}

/// The last sentences of the person, the newest first.
fn mine(d: &Diary) -> impl Iterator<Item = &str> {
    d.list("Talk").iter().rev().filter(|l| is(l, "Mine")).take(BACK).map(|l| said(l, "Text"))
}

/// The person said this of themselves, now or a little before.
pub fn of(fact: &str, request: &str, d: &Diary) -> bool {
    let request = voice(request);
    let mut all = if own(&request) && fits(fact, &request) { request } else { String::new() };
    if !all.is_empty() && covers(fact, &all) {
        return true;
    }
    for l in mine(d).map(voice).filter(|l| own(l) && fits(fact, l)) {
        all = all + "\n" + &l;
    }
    !all.is_empty() && covers(fact, &all)
}

/// A value of the profile, as a name or a city, that the person gave as theirs.
pub fn gave(value: &str, request: &str, d: &Diary) -> bool {
    let want = words(value);
    let said = |s: &str| {
        let mine = voice(s);
        let p = plain(&mine);
        if !own(&mine) && !rx!(r"\b(?:me (?:cham|trat)\w*|mudei|apelido|orcamento|call me|budget|nickname)\b").hit(&p) {
            return false;
        }
        let has = words(&p);
        want.iter().all(|w| has.contains(w))
    };
    !want.is_empty() && std::iter::once(request).chain(mine(d)).any(said)
}

/// The same for an amount of money.
pub fn gave_money(value: Decimal, request: &str, d: &Diary) -> bool {
    let said = |s: &str| {
        let p = plain(&voice(s));
        let read = |n: &str, thousand: bool| {
            let n = rx!(r"[.,](?=\d{3}(?:\D|$))").swap(n, "").replace(',', ".");
            n.parse::<Decimal>().is_ok_and(|v| if thousand { v * Decimal::from(1000) == value } else { v == value })
        };
        rx!(r"\b(?:orcamento|budget|gastar|limite|spend)\b").hit(&p) && rx!(r"(\d(?:[\d.,]*\d)?)[.,]*(\s*mil\b)?").all(&p).iter().any(|m| read(group(m, 1), !group(m, 2).is_empty()))
    };
    std::iter::once(request).chain(mine(d)).any(said)
}

/// What was kept in the diary, from a sentence that is of nobody: the same as in the conversation, and nothing else.
pub fn tells(sentence: &str) -> bool {
    let p = plain(sentence);
    rx!(r"^\W*(?:pode )?(?:lembre-se|lembra|guarda|guarde|memoriza|memorize|aprende|aprenda) (?:de )?que\b|^\W*(?:eu )?moro em\b").hit(&p) || is_in(p.trim(), "sim pode")
}
