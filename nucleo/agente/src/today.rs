//! What the page of the day shows, taken from what is written down: `Road_`, `Week_`, `Shop_` and `Money_` of src/DayPage.cs and
//! src/TalkPage.cs. Only the words and in what order they go. Whoever has a window draws them.
use crate::chat::{events, keeps, long};
use crate::clock::{day, month_day, when, Moment};
use crate::diary::{amount, is, said, text, time, Diary};
use crate::json::Json;
use crate::lang::{en, t};
use crate::money::Period;
use crate::talk::{lower, money as cash, prefix, upper};
use crate::tr;
use boxbox_guarda::text::plain;
use rust_decimal::prelude::ToPrimitive;
use rust_decimal::Decimal;

const DAY: i64 = 86_400;
const MONTHS: [&str; 12] = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];

/// Which list of the diary it came from, and with that what can be done about it.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum From {
    Event,
    Alarm,
    Pact,
    /// What he does by himself. It is only seen here.
    Chore,
}

/// One thing with a time.
#[derive(Debug, Clone, PartialEq)]
pub struct Post {
    pub from: From,
    /// The field that finds it again in the diary, beside its title: "At" of what rings, "Time" of what was promised.
    mark: String,
    raw: String,
    at: Option<Moment>,
    whole: bool,
    late: bool,
    timer: bool,
    minutes: i64,
    /// The name of its day, "Hoje" or "Segunda", only in the first of each day.
    pub group: String,
    /// "28 dez", under the name of a day of this week.
    pub date: String,
    pub hour: String,
    pub title: String,
    pub note: String,
}

impl Post {
    pub fn late(&self) -> bool {
        self.late
    }

    /// It has a day and no hour.
    pub fn whole(&self) -> bool {
        self.whole
    }
}

/// The next thing, that is as big as the page lets.
#[derive(Debug, Clone, PartialEq)]
pub struct Next {
    pub big: String,
    pub left: String,
    pub post: Post,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Tile {
    pub word: String,
    pub number: String,
    /// None: nothing on that day.
    pub first: Option<String>,
    pub more: usize,
}

#[derive(Debug, Clone, Default, PartialEq)]
pub struct Spent {
    pub total: String,
    /// How much of what was set for the month, from 0. None when nothing was set.
    pub part: Option<f64>,
    pub says: String,
    /// The name, how much and how it stands beside the greatest, from 0 to 1.
    pub groups: Vec<(String, String, f64)>,
}

#[derive(Debug, Clone, PartialEq)]
pub struct Today {
    pub title: String,
    pub next: Option<Next>,
    pub posts: Vec<Post>,
    pub week: Vec<Tile>,
    /// What is missing.
    pub shopping: Vec<String>,
    pub bought: usize,
    pub spent: Option<Spent>,
    pub notes: Vec<String>,
}

impl Today {
    /// Nothing was ever kept: the page invites.
    pub fn blank(&self) -> bool {
        self.next.is_none() && self.posts.is_empty() && self.shopping.is_empty() && self.bought == 0 && self.spent.is_none() && self.notes.is_empty()
    }
}

fn also(note: &mut String, more: &str) {
    if note.is_empty() {
        more.clone_into(note);
    } else if !more.is_empty() {
        *note = format!("{note}, {}", lower(more));
    }
}

/// "28 dez", "Dec 28".
fn short(d: Moment) -> String {
    let (_, month, on) = d.date();
    if en() { month_day(d) } else { format!("{on} {}", prefix(MONTHS[month as usize - 1], 3)) }
}

/// Everything in order and nothing twice: the reminder of an appointment or of a promise is a note on it, and not another line.
fn road(d: &Diary, now: Moment) -> Vec<Post> {
    let post = |from, j: &Json, mark: &str, title: &str| Post {
        from,
        mark: said(j, mark).to_owned(),
        raw: title.to_owned(),
        at: None,
        whole: false,
        late: false,
        timer: false,
        minutes: 0,
        group: String::new(),
        date: String::new(),
        hour: String::new(),
        title: upper(title),
        note: String::new(),
    };
    let till = now.midnight().plus(7 * DAY);
    let mut l = Vec::new();
    for e in events(d, now, till).into_iter().filter(|e| !said(e, "Title").is_empty()) {
        let minutes = e.count("Minutes") as i64;
        l.push(Post { at: time(e, "At"), minutes, whole: minutes >= 1440, note: said(e, "Place").to_owned(), ..post(From::Event, e, "At", said(e, "Title")) });
    }
    for p in d.list("Pacts").iter().filter(|p| !is(p, "Done") && !is(p, "Unsure") && !said(p, "What").is_empty()) {
        let at = time(p, "Due");
        let whole = at.is_some_and(|x| x.seconds_of_day() == 0);
        let late = at.is_some_and(|x| if whole { x < now.midnight() } else { x < now });
        let mine = is(p, "Mine");
        l.push(Post { at, whole, late, note: t(if mine { "Você prometeu" } else { "Prometeram a você" }), ..post(From::Pact, p, "Time", said(p, "What")) });
    }
    for a in d.marks() {
        let (Some(at), what) = (time(a, "At"), said(a, "Text")) else { continue };
        let words = plain(what);
        let same = l.iter_mut().find(|p: &&mut Post| {
            p.from != From::Alarm && !what.is_empty() && (p.from == From::Pact || p.at.is_some_and(|x| x.midnight() == at.midnight())) && words.contains(&plain(&p.title))
        });
        if let Some(p) = same {
            also(&mut p.note, &tr!("Lembro {}", when(at, now)));
            continue;
        }
        let timer = said(a, "Kind") == "timer";
        let mut p = Post { at: Some(at), timer, ..post(From::Alarm, a, "At", what) };
        if what.is_empty() {
            p.title = if timer { "Timer".to_owned() } else { t("Alarme") };
        }
        l.push(p);
    }
    for c in d.list("Chores").iter().filter(|c| is(c, "On") && !is(c, "Waits") && !said(c, "Text").is_empty()) {
        let often = (1..60).contains(&c.count("Every"));
        if let Some(at) = time(c, "Next").filter(|x| *x > now && *x < till && !often && c.get("Eye").is_none_or(|e| *e == Json::Null)) {
            l.push(Post { at: Some(at), note: t("Eu faço sozinho"), ..post(From::Chore, c, "Next", said(c, "Text")) });
        }
    }
    l.sort_by_key(|p| (!p.late, p.at.map_or((1, 0), |x| (0, x.midnight().seconds())), p.whole, p.at.map_or(0, Moment::seconds)));
    l
}

/// How long until it: `Left_`.
fn left(p: &Post, now: Moment) -> String {
    let Some(at) = p.at else { return String::new() };
    let s = at.seconds() - now.seconds();
    if p.whole {
        return t("O dia todo");
    }
    if s <= 0 {
        return if p.minutes > 0 { tr!("Vai até {}", at.plus(p.minutes * 60).hour()) } else { t("Agora") };
    }
    if p.timer {
        let (h, m, s) = (s / 3600, s / 60 % 60, s % 60);
        return t("Faltam ") + &if h > 0 { format!("{h}:{m:02}:{s:02}") } else { format!("{m}:{s:02}") };
    }
    let m = (s + 59) / 60;
    match (m < 60, at.midnight() == now.midnight(), m % 60) {
        (true, ..) => t("Faltam ") + &format!("{m} min"),
        (_, false, _) => String::new(),
        (_, _, 0) => t("Faltam ") + &format!("{} h", m / 60),
        (_, _, rest) => t("Faltam ") + &format!("{} h {rest} min", m / 60),
    }
}

fn next_up(p: Post, now: Moment) -> Next {
    let at = p.at.unwrap_or(now);
    let on = !p.whole && at <= now;
    let big = if on {
        t("Agora")
    } else if p.whole {
        at.date().2.to_string()
    } else {
        at.hour()
    };
    let far = left(&p, now);
    let left = if at.midnight() == now.midnight() {
        far
    } else {
        let mut s = upper(&day(at, now));
        also(&mut s, &far);
        s
    };
    Next { big, left, post: p }
}

fn spent(d: &Diary, now: Moment) -> Option<Spent> {
    let total = d.spent(Period::Month, None, now);
    let budget = amount(d.field("Budget"));
    if total <= Decimal::ZERO && budget <= Decimal::ZERO {
        return None;
    }
    let mut l: Vec<(String, Decimal)> = Vec::new();
    for s in d.spends(Period::Month, now) {
        let (name, v) = (said(s, "Group"), amount(s.get("Value")));
        match l.iter_mut().find(|x| x.0 == name) {
            Some(x) => x.1 += v,
            None => l.push((name.to_owned(), v)),
        }
    }
    l.sort_by_key(|x| std::cmp::Reverse(x.1));
    let most = l.first().map_or(Decimal::ONE, |x| x.1).max(Decimal::ONE);
    let part = |v: Decimal, of: Decimal| (v / of).to_f64().unwrap_or(0.0);
    let set = budget > Decimal::ZERO;
    let says = if !set {
        String::new()
    } else if total >= budget {
        tr!("Passou {} do orçamento de {}", cash(total - budget), cash(budget))
    } else {
        tr!("Restam {} de {}", cash(budget - total), cash(budget))
    };
    let groups = l.into_iter().map(|(n, v)| (upper(&t(if n.is_empty() { "Outros" } else { &n })), cash(v), part(v, most).clamp(0.0, 1.0))).collect();
    Some(Spent { total: cash(total), part: set.then(|| part(total, budget)), says, groups })
}

pub fn today(d: &Diary, now: Moment) -> Today {
    let mut posts = road(d, now);
    let week = (0..7).map(|i| {
        let on = now.midnight().plus(i * DAY);
        let mut of = posts.iter().filter(|p| !p.late && p.at.is_some_and(|x| x.midnight() == on));
        let first = of.next().map(|p| p.title.clone());
        Tile { word: upper(&day(on, now)), number: on.date().2.to_string(), first, more: of.count() }
    });
    let week = week.collect();
    let timed = |p: &Post| !p.late && p.at.is_some();
    let own = posts.iter().position(|p| timed(p) && p.from != From::Chore).or_else(|| posts.iter().position(timed));
    let next = own.map(|i| next_up(posts.remove(i), now));
    let mut group = String::new();
    for p in &mut posts {
        let name = match p.at {
            _ if p.late => t("Atrasado"),
            None => t("Sem data"),
            Some(x) => upper(&day(x, now)),
        };
        if name != group {
            let far = p.at.map_or(0, |x| (x.midnight().seconds() - now.midnight().seconds()) / DAY);
            if !p.late && (1..7).contains(&far) {
                p.date = p.at.map(short).unwrap_or_default();
            }
            p.group.clone_from(&name);
            group = name;
        }
        match p.at {
            Some(x) if p.late => {
                let mut s = tr!("Venceu {}", day(x, now));
                also(&mut s, &p.note);
                p.note = s;
            }
            Some(x) if !p.whole => p.hour = x.hour(),
            Some(_) => p.hour = t(if p.from == From::Pact { "No dia" } else { "Dia todo" }),
            None => {}
        }
        if p.timer {
            p.note = left(p, now);
        }
    }
    let things = d.list("Shopping").iter().filter(|i| !said(i, "Name").is_empty());
    let (bought, shopping): (Vec<&Json>, Vec<&Json>) = things.partition(|i| is(i, "Done"));
    Today {
        title: upper(&long(now, false)),
        next,
        posts,
        week,
        shopping: shopping.into_iter().map(|i| upper(said(i, "Name"))).collect(),
        bought: bought.len(),
        spent: spent(d, now),
        notes: d.list("Notes").iter().rev().map(|n| upper(said(n, "Text"))).filter(|n| !n.is_empty()).collect(),
    }
}

/// What the button of one of them does: what rings is called off, what was promised is done, and an appointment goes away. False when it
/// is no longer there.
pub fn act(d: &mut Diary, p: &Post) -> bool {
    let (list, name) = match p.from {
        From::Event => ("Events", "Title"),
        From::Alarm => ("Alarms", "Text"),
        From::Pact => ("Pacts", "What"),
        From::Chore => return false,
    };
    let mark = if p.from == From::Pact { "Time" } else { "At" };
    let Some(i) = d.list(list).iter().position(|j| said(j, mark) == p.mark && said(j, name) == p.raw && !is(j, "Done")) else { return false };
    if p.from == From::Pact {
        d.list_mut(list)[i].put("Done", Json::Bool(true));
        keeps(d, &p.raw);
    } else {
        d.list_mut(list).remove(i);
    }
    d.dirty = true;
    true
}

/// One thing of the list that is in the basket.
pub fn buy(d: &mut Diary, name: &str) -> bool {
    let found = d.list_mut("Shopping").iter_mut().find(|i| !is(i, "Done") && upper(said(i, "Name")) == name);
    let had = found.map(|i| i.put("Done", Json::Bool(true))).is_some();
    d.dirty |= had;
    had
}

/// The note goes away. It was asked for with its own button.
pub fn unnote(d: &mut Diary, note: &str) -> bool {
    let i = d.list("Notes").iter().rposition(|n| upper(said(n, "Text")) == note);
    if let Some(i) = i {
        d.list_mut("Notes").remove(i);
        d.dirty = true;
    }
    i.is_some()
}

/// For the pictures and the tests: a day with invented names. `few` leaves one thing of each.
pub fn example(few: bool, now: Moment) -> Diary {
    let mut d = Diary::default();
    let at = |days: i64, hour: i64| now.midnight().plus(days * DAY + hour * 60);
    let item = |name: &str| Json::Map(vec![("Name".to_owned(), text(name)), ("Done".to_owned(), Json::Bool(false))]);
    d.ring("timer", "arroz", now.plus(120), Some(now));
    d.put("Shopping", Json::List(["Café", "Pão", "Terra para vaso"].iter().take(if few { 1 } else { 3 }).map(|n| item(n)).collect()));
    crate::chat::rules("anota trocar a pasta térmica", &mut d, now, &Vec::new);
    if !few {
        d.ring("reminder", "pausar", now.plus(1920), Some(now));
        d.ring("reminder", "regar a horta", at(1, 8 * 60), Some(now));
        let map = |l: &[(&str, Json)]| Json::Map(l.iter().map(|(n, v)| ((*n).to_owned(), v.clone())).collect());
        let event = map(&[("Title", text("Dentista")), ("At", text(&at(4, 15 * 60).stamp())), ("Minutes", Json::Number(60.0)), ("Place", text("Centro"))]);
        d.put("Events", Json::List(vec![event]));
        let pact = map(&[("What", text("Mandar o contrato para o Leo")), ("Mine", Json::Bool(true)), ("Due", text(&at(3, 0).stamp())), ("Done", Json::Bool(false)), ("Time", text(&now.stamp()))]);
        d.put("Pacts", Json::List(vec![pact]));
        let spend = |v: f64, group: &str| map(&[("Value", Json::Number(v)), ("Title", text(group)), ("Group", text(group)), ("Time", text(&now.stamp())), ("Earned", Json::Bool(false))]);
        d.put("Money", Json::List(vec![spend(320.0, "Mercado"), spend(249.9, "Jogos"), spend(86.0, "Alimentação"), spend(40.0, "Transporte")]));
        d.put("Budget", Json::Number(1500.0));
        crate::chat::rules("anota o vaso grande é o da varanda", &mut d, now, &Vec::new);
    }
    d
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::lang::within;

    fn day_of() -> Moment {
        Moment::new(2026, 12, 30, 18, 0).expect("a day")
    }

    fn line(p: &Post) -> String {
        [&p.group, &p.date, &p.hour, &p.title, &p.note].map(String::as_str).join("|")
    }

    #[test]
    fn the_day_in_order_and_nothing_twice() {
        let d = example(false, day_of());
        let y = today(&d, day_of());
        let n = y.next.clone().expect("one");
        assert_eq!((y.title.as_str(), n.big.as_str(), n.left.as_str(), n.post.title.as_str()), ("Quarta-feira, 30 de dezembro", "18:02", "Faltam 2:00", "Arroz"));
        let l: Vec<String> = y.posts.iter().map(line).collect();
        assert_eq!(l, ["Hoje||18:32|Pausar|", "Amanhã|31 dez|8:00|Regar a horta|", "Sábado|2 jan|No dia|Mandar o contrato para o Leo|Você prometeu", "Domingo|3 jan|15:00|Dentista|Centro"]);
        let w: Vec<String> = y.week.iter().map(|x| format!("{} {} {:?} {}", x.word, x.number, x.first, x.more)).collect();
        assert_eq!((w[0].as_str(), w[2].as_str(), w.len()), ("Hoje 30 Some(\"Arroz\") 1", "Sexta 1 None 0", 7));
        let s = y.spent.clone().expect("spent");
        assert_eq!((s.total.as_str(), s.says.as_str(), s.groups.len()), ("R$ 695,90", "Restam R$ 804,10 de R$ 1.500,00", 4));
        assert!(s.part.is_some_and(|p| (p - 0.4639).abs() < 0.001) && s.groups[0].2 == 1.0);
        assert_eq!((y.shopping.len(), y.bought, y.notes.len(), y.blank()), (3, 0, 2, false));
        assert!(today(&Diary::default(), day_of()).blank());
        within(true, || {
            let y = today(&d, day_of());
            assert_eq!((y.title.as_str(), y.posts[0].group.as_str(), y.posts[2].note.as_str()), ("Wednesday, December 30", "Today", "You promised"));
        });
    }

    #[test]
    fn what_was_promised_takes_its_reminder_as_a_note_and_leaves_with_it() {
        let (now, mut d) = (day_of(), Diary::default());
        for s in ["fiquei de mandar o orçamento para o Leo sexta", "põe café na lista", "anota regar"] {
            crate::chat::rules(s, &mut d, now, &Vec::new);
        }
        let y = today(&d, now);
        let p = y.next.clone().expect("it has a day").post;
        assert_eq!((p.title.as_str(), p.note.as_str()), ("Mandar o orçamento para o Leo", "Você prometeu, lembro sexta às 9:00"));
        assert!(act(&mut d, &p) && !act(&mut d, &p) && buy(&mut d, "Café") && !buy(&mut d, "Café") && unnote(&mut d, "Regar") && !unnote(&mut d, "Regar"));
        let y = today(&d, now);
        assert!(y.next.is_none() && y.posts.is_empty() && y.notes.is_empty() && (y.shopping.len(), y.bought) == (0, 1) && d.marks().is_empty());
    }

    #[test]
    fn what_is_late_comes_first_and_what_has_no_day_comes_last() {
        let text = r#"{"Pacts":[{"What":"Sem dia","Mine":false,"Time":"a"},{"What":"Devolver o livro","Mine":true,"Due":"2026-12-28 00:00:00","Time":"b"}],"Alarms":[{"Kind":"alarm","Text":"","At":"2027-01-09 07:00:00"}],"Chores":[{"Text":"abre o rádio","On":true,"Next":"2026-12-30 19:30:00"},{"Text":"olha","On":true,"Every":5,"Next":"2026-12-30 19:30:00"}]}"#;
        let mut d = Diary::read(text).expect("a diary");
        let y = today(&d, day_of());
        assert_eq!(y.next.as_ref().map(|n| (n.big.as_str(), n.post.title.as_str())), Some(("7:00", "Alarme")));
        let l: Vec<String> = y.posts.iter().map(line).collect();
        assert_eq!(l, ["Atrasado|||Devolver o livro|Venceu 28/12, você prometeu", "Hoje||19:30|Abre o rádio|Eu faço sozinho", "Sem data|||Sem dia|Prometeram a você"]);
        assert!(!act(&mut d, &y.posts[1]) && !d.dirty);
    }

    #[test]
    fn how_long_until_it() {
        let now = day_of();
        let p = |s: i64, timer, minutes| Post { at: Some(now.plus(s)), timer, minutes, ..road(&example(true, now), now).remove(0) };
        let l = [p(3725, true, 0), p(90, false, 0), p(7200, false, 0), p(8100, false, 0), p(90_000, false, 0), p(-60, false, 30), p(-60, false, 0)];
        assert_eq!(l.map(|p| left(&p, now)), ["Faltam 1:02:05", "Faltam 2 min", "Faltam 2 h", "Faltam 2 h 15 min", "", "Vai até 18:29", "Agora"]);
    }
}
