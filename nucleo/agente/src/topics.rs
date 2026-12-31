//! Which conversation a sentence belongs to: `Topic` of src/Topics.cs, without what is chosen by hand in the window. The clock does not
//! decide: the same thing a day later is still the same conversation. What the words do not settle stays marked as unsure, and the
//! program with the window asks the AI about it.
use crate::clock::Moment;
use crate::diary::{is, map, said, text, time, Diary};
use crate::json::Json;
use crate::recall::{alone, stands, stems, subject};
use crate::rx::{group, rx, Rx};
use boxbox_guarda::text::{plain, units, words};
use std::collections::HashSet;
use std::sync::LazyLock;

/// The small things of the day.
pub(crate) const DAY: &str = "dia";
const MOST: usize = 200;
/// How many words say what a conversation is about.
const WORDS: usize = 60;
/// Hours in which a conversation still goes on by itself.
const LONG: f64 = 48.0;

/// Words that every request has: sharing "abre" does not make two things the same subject.
static COMMON: LazyLock<HashSet<String>> = LazyLock::new(|| {
    stems("abre abra abrir faz faça fazer pedi quero quer clica clique mostra vê acha procura pesquisa manda cria escreve digita fecha tela janela programa aqui pronto achei consegui parei cheguei cliquei último problema passar nome dizer diz fala conta quanto tempo troca custa ficou fica dia hora semana mês vez coisa jeito melhor bom funciona").into_iter().collect()
});

/// The conversation of a line.
pub(crate) fn of(line: &Json) -> &str {
    line.get("Topic").and_then(Json::str).unwrap_or(DAY)
}

/// Where the last thing the person said is.
pub(crate) fn now(d: &Diary) -> String {
    d.list("Talk").iter().rev().find(|l| is(l, "Mine")).map_or(DAY, of).to_owned()
}

/// The conversations with a work on the screen: the number, the name and the work.
pub(crate) fn deeds(d: &Diary) -> impl Iterator<Item = (&str, &str, &Json)> {
    d.list("Topics").iter().filter_map(|t| Some((said(t, "Id"), said(t, "Name"), t.get("Deed").filter(|j| **j != Json::Null)?)))
}

pub(crate) fn exists(d: &Diary, id: &str) -> bool {
    id == DAY || get(d, id).is_some()
}

fn get<'a>(d: &'a Diary, id: &str) -> Option<&'a Json> {
    d.list("Topics").iter().find(|t| said(t, "Id") == id)
}

fn get_mut<'a>(d: &'a mut Diary, id: &str) -> Option<&'a mut Json> {
    d.list_mut("Topics").iter_mut().find(|t| said(t, "Id") == id)
}

/// The last work on the screen that began in this conversation.
pub(crate) fn deed<'a>(d: &'a Diary, id: &str) -> Option<&'a Json> {
    get(d, id)?.get("Deed")
}

pub(crate) fn done(d: &mut Diary, id: &str, deed: Json) {
    if let Some(t) = get_mut(d, id) {
        t.put("Deed", deed);
        d.dirty = true;
    }
}

/// The last thing that was answered in the conversation that is open.
pub(crate) fn answer(d: &Diary) -> Option<&str> {
    let id = now(d);
    d.list("Talk").iter().rev().find(|l| !is(l, "Mine") && of(l) == id).map(|l| said(l, "Text"))
}

fn minutes(from: Option<Moment>, now: Moment) -> f64 {
    from.map_or(f64::MAX, |t| (now.seconds() - t.seconds()) as f64 / 60.0)
}

fn common(says: &[String], topic: &Json) -> usize {
    let about: Vec<String> = topic.get("About").map_or(&[][..], Json::list).iter().filter_map(Json::str).map(str::to_owned).collect();
    shared(says, &about)
}

fn shared(says: &[String], about: &[String]) -> usize {
    let about: HashSet<&str> = about.iter().map(String::as_str).collect();
    says.iter().collect::<HashSet<_>>().into_iter().filter(|w| about.contains(w.as_str()) && !COMMON.contains(*w)).count()
}

/// Enough words in common to be sure without asking anybody.
fn strong(c: usize, says: &[String]) -> bool {
    c > 0 && c * 2 >= says.len() && (c > 1 || says.len() < 2)
}

/// The conversation that has the most of these words, the latest among equals, and enough of them to be the same thing.
fn best(d: &Diary, says: &[String], now: Moment, not: Option<&str>) -> Option<(String, usize)> {
    let mates: HashSet<&str> = d.setup("Mates").map_or(&[][..], Json::list).iter().map(|m| said(m, "Topic")).filter(|t| !t.is_empty()).collect();
    let mut best: Option<(&Json, usize)> = None;
    for t in d.list("Topics").iter().filter(|t| Some(said(t, "Id")) != not && !mates.contains(said(t, "Id"))) {
        let (c, days) = (common(says, t), minutes(time(t, "Time"), now) / 1440.0);
        let least = if days < 1.0 { says.len().min(2) } else { 2 };
        if c == 0 || c < least || c * 3 < says.len() || days > 60.0 {
            continue;
        }
        if best.is_none_or(|(b, top)| c > top || c == top && said(t, "Time") > said(b, "Time")) {
            best = Some((t, c));
        }
    }
    best.map(|(t, c)| (said(t, "Id").to_owned(), c))
}

/// The one that was touched last, among those of the last minutes.
fn latest(d: &Diary, now: Moment, within: f64) -> Option<String> {
    let l = d.list("Topics").iter().filter(|t| minutes(time(t, "Time"), now) < within);
    l.reduce(|a, b| if said(b, "Time") > said(a, "Time") { b } else { a }).map(|t| said(t, "Id").to_owned())
}

/// Eight letters that no other conversation has.
fn id(d: &Diary, what: &str, now: Moment) -> String {
    let mut h = what.bytes().fold(14_695_981_039_346_656_037_u64 ^ now.seconds().unsigned_abs(), |h, b| (h ^ u64::from(b)).wrapping_mul(1_099_511_628_211));
    loop {
        let id = format!("{:08x}", (h >> 32) as u32);
        if get(d, &id).is_none() {
            return id;
        }
        h = h.wrapping_mul(1_099_511_628_211).wrapping_add(1);
    }
}

fn make(d: &mut Diary, what: &str, now: Moment) -> String {
    let id = id(d, what, now);
    let l = d.list_mut("Topics");
    // One question asked weeks ago and never touched again does not take a place in the list.
    l.retain(|t| t.count("Count") > 2 || minutes(time(t, "Time"), now) <= 30.0 * 1440.0);
    l.push(map([("Id", text(&id)), ("Name", Json::Text(subject(what))), ("Time", Json::Text(now.stamp())), ("Count", Json::Number(0.0)), ("Named", Json::Bool(false)), ("About", Json::List(Vec::new()))]));
    if l.len() > MOST {
        l.sort_by(|a, b| said(a, "Time").cmp(said(b, "Time")));
        l.drain(..l.len() - MOST);
    }
    d.dirty = true;
    id
}

/// A line was said in it.
pub(crate) fn said_in(d: &mut Diary, id: &str, what: &str, now: Moment, mine: bool) {
    let Some(t) = get_mut(d, id) else { return };
    t.put("Count", Json::Number(t.count("Count") as f64 + 1.0));
    t.put("Time", Json::Text(now.stamp()));
    let about = t.list_mut("About");
    // A long answer would push out what the person said, which is how they come back to it.
    let mut left = if mine { WORDS } else { 8 };
    for s in stems(what) {
        if left > 0 && units(&s) > 2 && !rx!(r"^\d+$").hit(&s) && !about.iter().any(|a| a.str() == Some(&s)) {
            about.push(Json::Text(s));
            left -= 1;
        }
    }
    // The first words say what it is about, and the last ones where it went.
    if about.len() > WORDS {
        let over = about.len() - WORDS;
        about.drain(WORDS / 2..WORDS / 2 + over);
    }
}

/// What began in the talk of the day and goes on becomes a conversation of its own, with its beginning.
fn raise(d: &mut Diary, first: usize, now: Moment) -> String {
    let what = said(&d.list("Talk")[first], "Text").to_owned();
    let id = make(d, &what, now);
    for i in first..d.list("Talk").len() {
        let line = &d.list("Talk")[i];
        if of(line) != DAY {
            continue;
        }
        let (what, mine) = (said(line, "Text").to_owned(), is(line, "Mine"));
        d.list_mut("Talk")[i].put("Topic", text(&id));
        said_in(d, &id, &what, now, mine);
    }
    id
}

/// The conversation a new sentence belongs to. Joining by mistake bothers less than breaking one in two, so it only starts another
/// when the sentence is clearly a fresh request about something else.
/// `settles`: nobody is going to read the conversations and decide what the words left in doubt.
pub(crate) fn place(d: &mut Diary, what: &str, now: Moment, quick: bool, settles: bool, acts: &dyn Fn(&str) -> bool) -> String {
    let (mut at, mut unsure) = placed(d, what, now, quick, acts);
    if unsure && settles && !quick && at != DAY {
        (at, unsure) = (apart(d, what, now, &at, acts), false);
    }
    if unsure || d.field("Unsure") == Some(&Json::Bool(true)) {
        d.put("Unsure", Json::Bool(unsure));
    }
    at
}

/// It leans on what was said before.
fn joins(p: &str) -> bool {
    rx!(r"^(?:e|mas|ai|entao|agora|tambem|tb|isso|esse|essa|este|esta|desse|dessa|nesse|nessa|ele|ela|eles|elas|dele|dela|sim|nao|ok|certo|beleza|entendi|legal|perfeito|otimo|obrigad[oa]|valeu|ah|hum|got it|thanks|pode|pode ser|faz|faca|continua|continue|segue|de novo|outra vez|outro|outra|mais|menos|melhor|troca|muda|tira|poe|coloca|and|but|so|then|also|it|that|this|he|she|they|yes|no|again)\b").hit(p)
}

/// It begins like something new.
fn starts(p: &str) -> bool {
    rx!(r"^(?:(?:oi|ei|opa|por favor|box box|entao|agora)[, ]+)*(?:qual|quais|quem|quando|quanto|quantos|quantas|onde|como|por ?que|o que|oq|me (?:ajuda|explica|diz|fala|conta|mostra)|preciso|quero|queria|escreve|escreva|cria|crie|faz um|faz uma|faca um|faca uma|monta|pesquisa|pesquise|procura|resume|traduz|planeja|what|who|when|where|how|why|which|help me|i need|i want|write|make|create|search)\b").hit(p)
}

fn placed(d: &mut Diary, what: &str, now: Moment, quick: bool, acts: &dyn Fn(&str) -> bool) -> (String, bool) {
    let p = plain(what).trim().to_owned();
    let says = stems(what);
    let continues = rx!(r"^(?:(?:pode|entao|agora) )*(?:continua|continue|continuar|segue|prossiga|go on|keep going|termina|termine)\b");
    let hello = rx!(r"^(?:oi+|ola|opa|eai|e ai|fala|salve|bom dia|boa tarde|boa noite|hi|hello|hey|good (?:morning|evening))(?: (?:box|box box|mano|cara|tudo bem|tudo bom|beleza))*[ ?!.,]*$");
    let (goes, act) = (joins(&p) || says.is_empty(), acts(what));
    let own = !goes && alone(what);
    let talk = d.list("Talk");
    let mine = talk.iter().rposition(|l| is(l, "Mine"));
    let last = mine.map_or(DAY, |i| of(&talk[i])).to_owned();
    let first = mine.map(|i| said(&talk[i], "Text").to_owned());
    let gap = if mine.is_some() { talk.last().map_or(1e6, |l| minutes(time(l, "Time"), now).max(0.0)) } else { 1e6 };
    let asked = talk.last().is_some_and(|l| !is(l, "Mine") && said(l, "Text").trim_end().ends_with('?'));
    let day = || DAY.to_owned();
    if quick {
        return (if gap < 3.0 { last } else { day() }, false);
    }
    if gap >= 15.0 && hello.hit(&p) {
        return (day(), false);
    }
    // "E o hotel de Gramado?": it goes on, but with the one that has those words, and not with the last one.
    if goes && says.len() > 1 {
        if let Some((old, far)) = best(d, &says, now, Some(&last)) {
            if far > 1 && strong(far, &says) && get(d, &last).is_none_or(|t| common(&says, t) == 0) {
                return (old, far < says.len());
            }
        }
    }
    if last == DAY {
        if let (Some(i), Some(first)) = (mine.filter(|_| gap < 15.0 && goes), &first) {
            // The hour was asked in the middle of a talk that is still warm, and the talk goes on.
            if !acts(first) && (says.len() > 1 || continues.hit(&p)) {
                if let Some(live) = latest(d, now, 15.0) {
                    return (live, true);
                }
            }
            return (if acts(first) || stems(first).len() > 3 { raise(d, i, now) } else { day() }, false);
        }
        // The hour or a reminder in between does not end the subject.
        if let Some(late) = latest(d, now, LONG * 60.0).filter(|_| goes) {
            return (late, true);
        }
    }
    let on = get(d, &last).is_some() && gap < LONG * 60.0;
    let (fresh, near) = (starts(&p) || act, get(d, &last).map_or(0, |t| common(&says, t)));
    let unsure = gap >= 15.0 || !goes && !strong(near, &says);
    if on && (goes || !own && !act && asked || strong(near, &says)) {
        return (last, unsure);
    }
    if let Some((best, top)) = best(d, &says, now, None) {
        return (best, !strong(top, &says));
    }
    // "Quanto tempo de forno?", right after the answer: too short to be about anything else.
    if on && (near > 0 || !fresh && !own || !act && !own && gap < 15.0 && p.ends_with('?') && words(&p).len() < 5) {
        return (last, unsure);
    }
    if says.is_empty() || says.len() < 2 && !fresh {
        return (day(), unsure);
    }
    let made = make(d, what, now);
    if on {
        if let Some(t) = get_mut(d, &made) {
            t.put("Doubt", text(&last));
        }
    }
    (made, d.list("Topics").len() > 1)
}

fn points() -> &'static Rx {
    rx!(r"\b(?:isso|isto|esse|essa|esses|essas|ele|ela|eles|elas|dele|dela|deles|delas|disso|desse|dessa|nisso|nesse|nessa|ali|la|assim|aquele|aquela|it|that|this|them|there)\b")
}

/// "Qual é a capital da Austrália e quantas pessoas moram lá?": what "lá" points at is in the sentence itself, so it needs nothing from
/// before.
fn settled(p: &str) -> String {
    match rx!(r"^(.+) (?:e|and) (.+)$").caps(p).map(|m| (group(&m, 1).to_owned(), group(&m, 2).to_owned())) {
        Some((a, b)) if stems(&a).len() > 1 && !points().hit(&a) => format!("{a} e {}", points().swap(&b, "").trim()),
        _ => p.to_owned(),
    }
}

/// With no AI to read the conversations, the doubt is settled here: by the words in common, by how long it has been quiet, and by whether
/// the sentence stands by itself. What has nothing to do with the conversation of another day does not enter it. `Topic.Apart`.
fn apart(d: &mut Diary, what: &str, now: Moment, at: &str, acts: &dyn Fn(&str) -> bool) -> String {
    let stay = at.to_owned();
    let mate = d.setup("Mates").map_or(&[][..], Json::list).iter().any(|m| said(m, "Topic") == at);
    let Some(t) = get_mut(d, at) else { return stay };
    let doubt = t.get("Doubt").and_then(Json::str).map(str::to_owned);
    t.put("Doubt", Json::Null);
    let (count, name, when) = (t.count("Count"), said(t, "Name").to_owned(), time(t, "Time"));
    // It was going to begin another one, but "quanto tempo ele demora?" points at something of the one before.
    if let Some(back) = doubt.filter(|_| count == 0) {
        let p = plain(what).trim().to_owned();
        if points().hit(&p) && settled(&p) == p && get(d, &back).is_some() {
            d.list_mut("Topics").retain(|t| said(t, "Id") != at);
            return back;
        }
    }
    let Some(t) = get(d, at) else { return stay };
    let about: Vec<String> = t.get("About").map_or(&[][..], Json::list).iter().filter_map(Json::str).map(str::to_owned).collect();
    let (p, says) = (plain(what).trim().to_owned(), stems(what));
    if count == 0 || mate || says.len() < 2 || joins(&p) {
        return stay;
    }
    let (mut hers, mut all, mut none) = (stems(&name), about.clone(), true);
    for l in d.list("Talk").iter().rev().filter(|l| of(l) == at).take(30) {
        none = false;
        let s = stems(said(l, "Text"));
        if is(l, "Mine") {
            hers.extend(s.iter().cloned());
        }
        all.extend(s);
    }
    if none {
        hers.extend(about);
    }
    // One word that only the answer had, as "água", ties nothing.
    if shared(&says, &hers) > 0 || shared(&says, &all) > 1 {
        return stay;
    }
    let quiet = minutes(when, now) / 60.0;
    let bare = settled(&p);
    let old = quiet >= 12.0 || quiet >= 3.0 && when.is_none_or(|t| t.midnight() != now.midnight());
    let whole = stands(&bare, says.len());
    if !whole && !acts(what) && !(old && bare == p && !points().hit(&p) && (starts(&p) || words(&p).len() >= 5)) {
        return stay;
    }
    match best(d, &says, now, Some(at)) {
        Some((back, top)) if top > 1 => back,
        _ => make(d, what, now),
    }
}

/// The name of the conversation that is open.
pub fn open(d: &Diary) -> String {
    get(d, &now(d)).map_or("Perguntas rápidas", |t| said(t, "Name")).to_owned()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::diary::How;

    /// The same tables of src/TestsFluent.cs: with nobody to read the conversations, what is in doubt is settled by the words.
    #[test]
    fn a_doubt_is_settled_without_an_ai() {
        const HEAT: &str = "por que o asfalto fica tão quente no verão?";
        const CAPITAL: &str = "Qual é a capital da Austrália e quantas pessoas moram lá?";
        const EGG: &str = "Quanto tempo leva para cozinhar um ovo de codorna em água fervendo?";
        let acts = |s: &str| crate::voice::acts(s, &crate::reflex::Home::default());
        let start = Moment::new(2026, 12, 29, 16, 0).expect("a day");
        let how = || How { acts: Some(&acts), settles: true, ..How::default() };
        let begun = || {
            let mut d = Diary::default();
            d.heard(true, HEAT, start, &how());
            d.heard(false, "O asfalto é escuro e guarda o calor do sol. A água de chuva evapora na hora, e ele passa de 60 graus.", start, &how());
            d
        };
        let mut wrong = Vec::new();
        for (then, minutes, stays) in [
            (EGG, 17 * 60, false), (CAPITAL, 17 * 60, false), ("me explica como funciona um motor a diesel", 17 * 60, false), ("e no inverno?", 17 * 60, true), ("isso estraga o pneu do carro?", 17 * 60, true), ("o asfalto claro esquenta menos?", 17 * 60, true), ("quanto tempo ele demora para esfriar?", 17 * 60, true),
            (CAPITAL, 3, false), ("e no inverno?", 3, true), ("tem foto?", 3, true), ("qual é a temperatura do asfalto ao meio-dia?", 3, true), ("mostra um exemplo simples disso", 3, true),
        ] {
            let mut d = begun();
            let was = now(&d);
            d.heard(true, then, start.plus(minutes * 60), &how());
            if (now(&d) == was) != stays {
                wrong.push(format!("{then} ({minutes})"));
            }
        }
        assert!(wrong.is_empty(), "{wrong:?}");
        let mut d = begun();
        let (was, later) = (now(&d), start.plus(17 * 3600));
        d.heard(true, EGG, later, &how());
        let egg = now(&d);
        d.heard(false, "Uns 4 minutos.", later, &how());
        d.heard(true, CAPITAL, later.plus(120), &how());
        let land = now(&d);
        d.heard(false, "A capital é Canberra, com uns 470 mil moradores.", later.plus(120), &how());
        d.heard(true, "e qual é a maior cidade de lá?", later.plus(180), &how());
        assert!(egg != was && land != egg && land != was && now(&d) == land && egg != DAY && land != DAY, "{was} {egg} {land} {}", now(&d));
    }
}
