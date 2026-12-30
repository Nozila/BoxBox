//! Times as people say them, "10 minutos", "amanhã às 7 e meia", "sexta às 15h": `Clock` of src/Talk.cs, and the reminders.
use crate::lang::{en, t};
use crate::rx::{group, rx};
use crate::talk::{after, at, is_in, join, list, lower, number, one_of, prefix, read, upper, Word};
use crate::tr;
use boxbox_guarda::text::plain;
use rust_decimal::prelude::ToPrimitive;
use rust_decimal::Decimal;
use std::sync::atomic::{AtomicI64, Ordering};

const DAY: i64 = 86_400;

/// A day and an hour on the clock of the person, with no time zone: seconds since the first of January of 1970.
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord)]
pub struct Moment(i64);

pub(crate) fn days_in(year: i64, month: i64) -> i64 {
    match month {
        2 if year % 4 == 0 && (year % 100 != 0 || year % 400 == 0) => 29,
        2 => 28,
        4 | 6 | 9 | 11 => 30,
        _ => 31,
    }
}

impl Moment {
    /// None for a day or an hour that does not exist.
    pub fn new(year: i64, month: i64, day: i64, hour: i64, minute: i64) -> Option<Moment> {
        let good = (1..=9999).contains(&year)
            && (1..=12).contains(&month)
            && (1..=days_in(year, month)).contains(&day)
            && (0..24).contains(&hour)
            && (0..60).contains(&minute);
        good.then(|| Moment(Self::days(year, month, day) * DAY + hour * 3600 + minute * 60))
    }

    /// Days since 1970, counting the years from March so that the leap day is the last one.
    fn days(year: i64, month: i64, day: i64) -> i64 {
        let y = if month <= 2 { year - 1 } else { year };
        let era = y.div_euclid(400);
        let of_era = y - era * 400;
        let of_year = (153 * ((month + 9) % 12) + 2) / 5 + day - 1;
        era * 146_097 + of_era * 365 + of_era / 4 - of_era / 100 + of_year - 719_468
    }

    /// "2026-12-29 12:00".
    pub fn parse(s: &str) -> Option<Moment> {
        let mut n = s.split(['-', ' ', ':']).map(|p| p.parse::<i64>().ok());
        let mut next = || n.next().flatten();
        Moment::new(next()?, next()?, next()?, next()?, next()?)
    }

    /// "2026-12-29 12:00:05", as every hour is in the files.
    pub fn stamp(self) -> String {
        let ((y, m, d), s) = (self.date(), self.seconds_of_day());
        format!("{y:04}-{m:02}-{d:02} {:02}:{:02}:{:02}", s / 3600, s % 3600 / 60, s % 60)
    }

    /// What [`Moment::stamp`] wrote, and nothing else.
    pub fn stamped(s: &str) -> Option<Moment> {
        let (minute, second) = s.rsplit_once(':')?;
        let t = Moment::parse(minute)?.plus(second.parse().ok().filter(|n| (0..60).contains(n))?);
        (t.stamp() == s).then_some(t)
    }

    /// Year, month and day.
    pub fn date(self) -> (i64, i64, i64) {
        let z = self.0.div_euclid(DAY) + 719_468;
        let era = z.div_euclid(146_097);
        let doe = z - era * 146_097;
        let yoe = (doe - doe / 1460 + doe / 36_524 - doe / 146_096) / 365;
        let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        let mp = (5 * doy + 2) / 153;
        let month = if mp < 10 { mp + 3 } else { mp - 9 };
        (yoe + era * 400 + i64::from(month <= 2), month, doy - (153 * mp + 2) / 5 + 1)
    }

    /// So many seconds after the first day of 1970.
    pub fn since(seconds: i64) -> Moment {
        Moment(seconds)
    }

    pub fn seconds(self) -> i64 {
        self.0
    }

    pub fn seconds_of_day(self) -> i64 {
        self.0.rem_euclid(DAY)
    }

    /// 0 is Sunday.
    pub fn weekday(self) -> i64 {
        (self.0.div_euclid(DAY) + 4).rem_euclid(7)
    }

    pub fn midnight(self) -> Moment {
        Moment(self.0 - self.seconds_of_day())
    }

    pub fn plus(self, seconds: i64) -> Moment {
        Moment(self.0 + seconds)
    }

    fn plus_days(self, days: i64) -> Moment {
        self.plus(days * DAY)
    }

    /// "9:05", and "9:05 AM" for someone that reads English.
    pub fn hour(self) -> String {
        let s = self.seconds_of_day();
        if en() {
            let h = s / 3600;
            return format!("{}:{:02} {}", if h % 12 == 0 { 12 } else { h % 12 }, s % 3600 / 60, if h < 12 { "AM" } else { "PM" });
        }
        format!("{}:{:02}", s / 3600, s % 3600 / 60)
    }
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Order {
    Timer { seconds: i64, label: Option<String> },
    Alarm { hour: i64, minute: i64, tomorrow: bool, label: Option<String> },
    CancelTimer,
    CancelAlarm,
    Status,
}

const TIMERS: &str = "timer timers temporizador cronometro taimer contagem";
const ALARMS: &str = "alarme alarmes despertador desperta despertar acorda acordar";
const STOPS: &str = "cancela cancelar cancele desliga desligar desligue apaga apague apagar tira tirar para pare parar";
const MARKS: &str = "marca marque marcar conta contar conte coloca coloque colocar poe bota bote botar ativa ative ativar cria crie criar inicia inicie iniciar comeca comecar";
const WEEK: [&str; 7] = ["domingo", "segunda", "terca", "quarta", "quinta", "sexta", "sabado"];

fn any(t: &[Word], set: &str) -> bool {
    t.iter().any(|w| is_in(&w.n, set))
}

fn unit(w: &str) -> Option<i64> {
    let all = [
        ("hora horas h", 3600),
        ("minuto minutos min minutinho minutinhos", 60),
        ("segundo segundos seg s", 1),
        ("dia dias", DAY),
    ];
    all.iter().find(|(set, _)| is_in(w, set)).map(|(_, n)| *n)
}

/// Adds up number and unit pairs: how many seconds, and the stretch they took. None when there is none.
pub fn span(t: &[Word]) -> Option<(i64, usize, usize)> {
    let (mut total, mut from, mut to, mut i) = (0, None, 0, 0);
    while i < t.len() {
        if t[i].n == "meia" && at(t, i + 1) == "hora" {
            total += 1800;
            from = from.or(Some(i));
            i += 2;
            to = i;
            continue;
        }
        let read = number(t, i).filter(|(v, _)| *v <= Decimal::from(100_000));
        let Some((v, n, u)) = read.and_then(|(v, n)| Some((v, n, unit(at(t, n))?))) else {
            i += 1;
            continue;
        };
        from = from.or(Some(i));
        total += (v * Decimal::from(u)).trunc().to_i64().unwrap_or(0);
        i = n + 1;
        if at(t, i) == "e" && one_of(t, i + 1, "meia meio") {
            total += u / 2;
            i += 2;
        }
        to = i;
    }
    from.map(|f| (total, f, to))
}

/// How long "pm", "p.m.", "am" or "a.m." is at this place, 0 when it is not there.
fn half(t: &[Word], n: usize) -> usize {
    if one_of(t, n, "am pm") {
        1
    } else if one_of(t, n, "a p") && at(t, n + 1) == "m" {
        2
    } else {
        0
    }
}

pub struct Time {
    pub hour: i64,
    pub minute: i64,
    pub from: usize,
    pub to: usize,
    /// The sentence leaves no doubt between morning and evening.
    pub exact: bool,
}

/// "às 7", "7h30", "seis e meia", "8 da noite", "meio-dia".
pub fn time(t: &[Word]) -> Option<Time> {
    let mut start = None;
    for i in 0..t.len() {
        if t[i].n == "meio-dia" || t[i].n == "meia-noite" {
            let from = if i > 0 && one_of(t, i - 1, "as ao a pro pra") { i - 1 } else { i };
            return Some(Time { hour: if t[i].n == "meio-dia" { 12 } else { 0 }, minute: 0, from, to: i + 1, exact: true });
        }
        if start.is_none() && is_in(&t[i].n, "as pras pra para pelas") && number(t, i + 1).is_some() {
            start = Some(i);
        }
    }
    let mut i = start.map_or(0, |s| s + 1);
    while i < t.len() {
        let Some((v, mut n)) = number(t, i) else {
            i += 1;
            continue;
        };
        let mut sure = start.is_some();
        let mut hour = v.trunc().to_i64().unwrap_or(i64::MAX);
        let mut minute = if v.fract() == Decimal::new(5, 1) { 30 } else { 0 };
        if one_of(t, n, "h hora horas") {
            sure = true;
            n += 1;
        }
        sure |= t.get(n).is_some_and(Word::digit) || half(t, n) > 0;
        if !sure || hour > 23 {
            i = n;
            continue;
        }
        if minute == 0 {
            let sixty = |from: usize| number(t, from).filter(|(m, _)| *m < Decimal::from(60));
            let and = at(t, n) == "e";
            let said = if and { sixty(n + 1) } else { t.get(n).filter(|w| w.digit()).and_then(|_| sixty(n)) };
            if and && one_of(t, n + 1, "meia meio") {
                minute = 30;
                n += 2;
            } else if let Some((m, k)) = said {
                minute = m.trunc().to_i64().unwrap_or(0);
                n = k;
            }
        }
        if one_of(t, n, "min minuto minutos") {
            n += 1;
        }
        let mut exact = true;
        let mut turn = |late: bool| match (late, hour) {
            (true, h) if h < 12 => hour += 12,
            (false, 12) => hour = 0,
            _ => {}
        };
        if one_of(t, n, "da de") && one_of(t, n + 1, "tarde noite madrugada manha") {
            turn(one_of(t, n + 1, "tarde noite"));
            n += 2;
        } else if half(t, n) > 0 {
            turn(at(t, n).starts_with('p'));
            n += half(t, n);
        } else {
            exact = !(1..=11).contains(&hour);
        }
        return Some(Time { hour, minute, from: start.unwrap_or(i), to: n, exact });
    }
    None
}

/// What a timer or an alarm is for: "timer do arroz".
fn label(t: &[Word], keys: &str) -> Option<String> {
    let mut i = t.iter().position(|w| is_in(&w.n, keys)).unwrap_or(t.len()) + 1;
    while i < t.len() && (!one_of(t, i, "do da pro pra para pelo pela") || one_of(t, i + 1, "tarde noite madrugada manha")) {
        i += 1;
    }
    i += 1;
    if one_of(t, i, "o a os as") {
        i += 1;
    }
    let from = i;
    while i < t.len() && !one_of(t, i, "de em as por daqui e amanha hoje meia") && number(t, i).is_none() {
        i += 1;
    }
    (i > from && i - from <= 4).then(|| upper(&join(t, from, i)))
}

/// None when it is not about timers or alarms.
pub fn parse(text: &str) -> Option<Order> {
    let t = read(text);
    if t.is_empty() {
        return None;
    }
    let (timer, alarm) = (any(&t, TIMERS), any(&t, ALARMS));
    if one_of(&t, 0, STOPS) || t[0].n == "pode" && one_of(&t, 1, STOPS) {
        return if timer {
            Some(Order::CancelTimer)
        } else {
            alarm.then_some(Order::CancelAlarm)
        };
    }
    if any(&t, "falta faltam") && (timer || any(&t, "tempo") && t.len() <= 5) {
        return Some(Order::Status);
    }
    if alarm {
        let h = time(&t)?;
        return Some(Order::Alarm { hour: h.hour, minute: h.minute, tomorrow: any(&t, "amanha"), label: label(&t, ALARMS) });
    }
    let all = format!(" {} ", plain(text));
    let start = one_of(&t, 0, MARKS) || one_of(&t, 1, MARKS);
    let warn = all.contains(" me avisa em ") || all.contains(" me avise em ");
    if !timer && !start && !warn {
        return None;
    }
    let (seconds, _, to) = span(&t).filter(|(s, _, _)| (1..=DAY).contains(s))?;
    if !timer && !warn && to < t.len() {
        return None;
    }
    Some(Order::Timer { seconds, label: label(&t, TIMERS) })
}

/// "1 hora e 30 minutos".
pub fn say(seconds: i64) -> String {
    let parts = [
        (seconds / DAY, t("1 dia"), t(" dias")),
        (seconds % DAY / 3600, t("1 hora"), t(" horas")),
        (seconds % 3600 / 60, t("1 minuto"), t(" minutos")),
        (seconds % 60, t("1 segundo"), t(" segundos")),
    ];
    let said = |(n, one, many): &(i64, String, String)| if *n == 1 { one.clone() } else { format!("{n}{many}") };
    let l: Vec<String> = parts.iter().filter(|(n, _, _)| *n > 0).map(said).collect();
    if l.is_empty() {
        t("0 segundos")
    } else {
        list(&l)
    }
}

/// The next time the clock shows this hour, or the one of tomorrow.
pub fn next(hour: i64, minute: i64, tomorrow: bool, now: Moment) -> Moment {
    let d = now.midnight().plus(hour * 3600 + minute * 60);
    if tomorrow || d <= now.plus(30) {
        d.plus_days(1)
    } else {
        d
    }
}

/// "dia 5", "30/12": the day, and how many words it took. The next one that did not pass.
fn day_said(t: &[Word], i: usize, now: Moment) -> Option<(Moment, usize)> {
    let slash = |k: usize| at(t, k + 1) == "/" && t.get(k + 2).is_some_and(Word::digit);
    let named = t[i].n == "dia" && t.get(i + 1).is_some_and(Word::digit);
    if !named && !(t[i].digit() && slash(i)) {
        return None;
    }
    let k = if t[i].n == "dia" { i + 1 } else { i };
    let whole = |k: usize| t.get(k).and_then(|w| w.raw.parse::<i64>().ok());
    let d = whole(k).filter(|d| (1..=31).contains(d))?;
    let (mut year, mut month, _) = now.date();
    let (mut n, mut fixed) = (k + 1 - i, false);
    if let Some(m) = whole(k + 2).filter(|_| at(t, k + 1) == "/") {
        (month, n, fixed) = (m, k + 3 - i, true);
    }
    for _ in 0..13 {
        if let Some(on) = Moment::new(year, month, d, 0, 0).filter(|on| *on >= now.midnight()) {
            return Some((on, n));
        }
        if fixed || month == 12 {
            year += 1;
        }
        if !fixed {
            month = month % 12 + 1;
        }
    }
    None
}

/// Finds when something is and takes those words out of the sentence. The second one tells whether an hour was given. None
/// when there is no date.
pub fn take(t: &mut Vec<Word>, now: Moment) -> (Option<Moment>, bool) {
    const IN: &str = "em daqui a";
    if let Some((s, mut a, b)) = span(t).filter(|(s, a, _)| *s > 0 && *a > 0 && is_in(&t[*a - 1].n, IN)) {
        while a > 0 && is_in(&t[a - 1].n, IN) {
            a -= 1;
        }
        t.drain(a..b);
        let d = now.plus(s);
        let timed = s % DAY != 0;
        return (Some(if timed { d } else { d.midnight() }), timed);
    }
    let mut day = None;
    for mut i in 0..t.len() {
        let mut n = 1;
        let w = t[i].n.replace("-feira", "");
        let every = i > 0 && one_of(t, i - 1, "toda todo");
        if w == "hoje" {
            day = Some(now.midnight());
        } else if w == "amanha" {
            let two = i >= 2 && t[i - 1].n == "de" && t[i - 2].n == "depois";
            day = Some(now.midnight().plus_days(if two { 2 } else { 1 }));
            if two {
                (i, n) = (i - 2, 3);
            }
        } else if let Some(of) = (0..).zip(WEEK).find(|(_, d)| *d == w && !every).map(|(k, _)| k) {
            let ahead = (of - now.weekday() + 7) % 7;
            day = Some(now.midnight().plus_days(if ahead == 0 { 7 } else { ahead }));
        } else if let Some((on, size)) = day_said(t, i, now) {
            (day, n) = (Some(on), size);
        }
        if day.is_some() {
            if i > 0 && one_of(t, i - 1, "na no em ate pra para") {
                (i, n) = (i - 1, n + 1);
            }
            t.drain(i..i + n);
            break;
        }
    }
    let Some(h) = time(t) else { return (day, false) };
    t.drain(h.from..h.to);
    let on = day.unwrap_or(now.midnight()).plus(h.hour * 3600 + h.minute * 60);
    // Seven has passed this morning, so it is the one of tonight.
    let tonight = on.plus(12 * 3600);
    if !h.exact && on.midnight() == now.midnight() && on <= now && tonight > now {
        return (Some(tonight), true);
    }
    (Some(if day.is_some() { on } else { next(h.hour, h.minute, false, now) }), true)
}

pub(crate) const WEEK_EN: [&str; 7] = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
pub(crate) const MONTHS_EN: [&str; 12] = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

/// "30/12", or "Dec 30".
pub fn month_day(d: Moment) -> String {
    let (_, month, day) = d.date();
    if en() { format!("{} {day}", prefix(MONTHS_EN[month as usize - 1], 3)) } else { format!("{day:02}/{month:02}") }
}

/// "30/12/2026", or "Dec 30, 2026".
pub fn whole_date(d: Moment) -> String {
    let y = d.date().0;
    if en() { format!("{}, {y}", month_day(d)) } else { format!("{}/{y}", month_day(d)) }
}

/// Only the day, for what has no hour.
pub fn day(d: Moment, now: Moment) -> String {
    const DAYS: [&str; 7] = ["domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado"];
    match (d.midnight().0 - now.midnight().0) / DAY {
        0 => t("hoje"),
        1 => t("amanhã"),
        -1 => t("ontem"),
        2..=6 => (if en() { WEEK_EN } else { DAYS })[d.weekday() as usize].to_owned(),
        _ => month_day(d),
    }
}

/// "hoje às 15:00", "amanhã às 9:00", "30/12 às 9:00".
pub fn when(d: Moment, now: Moment) -> String {
    tr!("{} às {}", day(d, now), d.hour())
}

static ZONE: AtomicI64 = AtomicI64::new(0);

/// How far the clock of the person is from the one of the world, in seconds.
pub fn zone(seconds: i64) {
    ZONE.store(seconds, Ordering::Relaxed);
}

/// The dates that an AI copies as the computer writes them ("2026-12-31T19:00") become the ones people write ("31/12 às 19:00"). What is
/// inside code, a link or the name of a file stays, and so does everything when the person was the one who wrote a date like that or asked
/// for the format.
pub fn human(text: &str, asked: &str, now: Moment) -> String {
    let machine = rx!(r#"(?<![\w/\\.:="'-])(\d{4}-\d\d-\d\d)(?:[T ](\d\d:\d\d)(?::\d\d(?:\.\d+)?)?(Z|[+-]\d\d:?\d\d)?)?(?![\w/\\:"'-]|\.\w)"#);
    if !machine.hit(text) || rx!(r"(?i)\d{4}-\d\d-\d\d|\biso\b|\bformat").hit(asked) {
        return text.to_owned();
    }
    let one = |m: &crate::rx::Captures| {
        let n = |s: &str| s.parse::<i64>().unwrap_or(-1);
        let (day, hour, away) = (group(m, 1), group(m, 2), group(m, 3));
        let (h, min) = hour.split_once(':').map_or((0, 0), |(h, m)| (n(h), n(m)));
        let Some(mut d) = Moment::new(n(&day[..4]), n(&day[5..7]), n(&day[8..]), h, min) else { return group(m, 0).to_owned() };
        if !away.is_empty() {
            let k = if away == "Z" { 0 } else { n(&away[1..3]) * 60 + n(&away[away.len() - 2..]) };
            if k > 840 {
                return group(m, 0).to_owned();
            }
            d = d.plus(if away.starts_with('-') { k } else { -k } * 60 + ZONE.load(Ordering::Relaxed));
        }
        let (y, month, day) = d.date();
        let near = (d.0 - now.0).abs() < 180 * DAY;
        let on = if en() { format!("{month:02}/{day:02}") } else { format!("{day:02}/{month:02}") };
        format!("{on}{}{}", if near { String::new() } else { format!("/{y}") }, if hour.is_empty() { String::new() } else { t(" às ") + &d.hour() })
    };
    let (mut out, mut from) = (String::new(), 0);
    for m in rx!(r"(?s)```.*?(?:```|$)|`[^`\n]*`").all(text).iter().filter_map(|c| c.get(0)) {
        out += &machine.change(&text[from..m.start()], one);
        out += m.as_str();
        from = m.end();
    }
    out + &machine.change(&text[from..], one)
}

/// When to remind of something that was agreed. With an hour, one hour before, or fifteen minutes when it is close. Only a
/// day: nine in the morning. Nothing: tomorrow at nine.
pub fn reminder(due: Option<Moment>, timed: bool, now: Moment) -> Moment {
    let floor = now.plus(15 * 60);
    let t = match due {
        None => now.midnight().plus_days(1).plus(9 * 3600),
        Some(due) if !timed => due.midnight().plus(9 * 3600),
        Some(due) if due.plus(-3600) < floor => due.plus(-15 * 60),
        Some(due) => due.plus(-3600),
    };
    t.max(floor)
}

/// "me lembra de ligar para a Ana amanhã às 9".
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Remind {
    /// What, when, and whether the hour was chosen because nobody said one.
    Ring(String, Moment, bool),
    /// It does not say what.
    Blank,
    /// That time is over.
    Late,
}

/// None when it is not a reminder.
pub fn remind(text: &str, now: Moment) -> Option<Remind> {
    let of = after(text, rx!(r"^(?:(?:pode )?(?:me )?(?:lembra|lembre|lembrar|avisa|avise)(?: me)?(?: de| pra| para| sobre| do| da)) "));
    let of = of.filter(|s| !s.is_empty()).or_else(|| {
        let s = after(text, rx!(r"^(?:(?:me )(?:lembra|lembre|avisa|avise)) "))?;
        (!s.is_empty() && parse(text).is_none()).then_some(s)
    })?;
    let mut t = read(&of);
    let (due, timed) = take(&mut t, now);
    let skip = t.iter().take_while(|w| is_in(&w.n, "de pra para que")).count();
    let what = upper(join(&t, skip, t.len()).trim_matches([' ', ',']));
    if what.is_empty() {
        return Some(Remind::Blank);
    }
    let at = match due {
        None => now.midnight().plus_days(1).plus(9 * 3600),
        Some(due) if timed => due,
        Some(due) if due.midnight() == now.midnight() => now.plus(3600),
        Some(due) => due.plus(9 * 3600),
    };
    Some(if at <= now { Remind::Late } else { Remind::Ring(what, at, due.is_none()) })
}

/// The answer to a reminder.
pub fn remind_says(r: &Remind, now: Moment) -> String {
    match r {
        Remind::Blank => t("Lembrar de quê? Escreva tudo junto: me lembra de pausar em 40 minutos."),
        Remind::Late => t("Esse horário já passou. Diga outro."),
        Remind::Ring(what, at, chosen) => {
            let more = if *chosen { t(" Você não disse quando, então escolhi amanhã cedo.") } else { String::new() };
            tr!("Lembro você {}: {}.{}", when(*at, now), lower(what), more)
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_calendar_goes_and_comes_back() {
        let mut d = Moment::new(1899, 12, 31, 0, 0).expect("a day");
        assert_eq!(d.weekday(), 0);
        let (mut y, mut m, mut day) = d.date();
        for _ in 0..150_000 {
            d = d.plus_days(1);
            (y, m, day) = match (y, m, day + 1) {
                (y, 12, 32) => (y + 1, 1, 1),
                (y, m, n) if n > days_in(y, m) => (y, m + 1, 1),
                same => same,
            };
            assert_eq!(d.date(), (y, m, day));
            assert_eq!(Moment::new(y, m, day, 0, 0), Some(d));
        }
        assert_eq!(Moment::new(2026, 2, 29, 0, 0), None);
    }
}
