//! What is to be done at certain hours, or kept an eye on: `Chore` of src/Tasks.cs, in the same place of the same conversa.json. Here
//! is when each one is, what was missed and what came of doing it. Who does it, and with what, is of who calls.
use crate::album::base64;
use crate::clock::{self, days_in, take, when, Moment, WEEK_EN};
use crate::diary::{is, said, text as written, time, Diary, How};
use crate::facts::{asked, Sought};
use crate::json::Json;
use crate::lang::{en, t};
use crate::recall::find;
use crate::rx::{group, rx, Rx};
use crate::sum::sha256;
use crate::talk::{after, is_in, join, list, lower, money, prefix, read, upper, Word};
use crate::tr;
use crate::english;
use crate::moments;
use boxbox_guarda::text::{plain, units, words};
use rust_decimal::Decimal;
use std::sync::LazyLock;

pub const MOST: usize = 40;
const LEAST: i64 = 5;
/// This many failures in a row and it stops.
const TRUST: i64 = 3;
/// A turn that was put off comes back after so many minutes, so many times.
const LATER: i64 = 10;
const PATIENCE: i64 = 18;
const DAY: i64 = 1440;
/// Of who began it, so that the program with the window is not taken for one that was cut.
const MINE: &str = "linha";
/// The tool of the wish that waits for the yes of the person.
pub const TOOL: &str = "agendar";

/// Something to be done at certain hours, or something to keep an eye on. What this does not know of it goes back to the file as it came.
#[derive(Debug, Clone)]
pub struct Chore {
    pub(crate) raw: Json,
    pub id: String,
    pub text: String,
    pub next: Option<Moment>,
    pub last: Option<Moment>,
    pub result: String,
    pub on: bool,
    /// One bit for each day of the week.
    pub(crate) days: i64,
    /// Day of the month.
    pub(crate) of: i64,
    /// Minutes after midnight.
    pub(crate) at: i64,
    /// Minutes between one and the next.
    pub(crate) every: i64,
    /// What to do when it happens, "" to only tell.
    pub(crate) then: String,
    pub(crate) one: bool,
    /// What is watched: "rate|USD|over|6", "page|address|" (any change) or "page|address|words".
    pub eye: String,
    /// How it was the last time.
    pub seen: Option<String>,
    pub(crate) fails: i64,
    pub(crate) wait: i64,
    /// The one time that it is for.
    pub(crate) once: Option<Moment>,
    /// What already happened and still has to be answered.
    pub(crate) pending: Option<String>,
    /// The turn that comes after the one that was put off.
    pub(crate) after: Option<Moment>,
    pub began: Option<Moment>,
    pub missed: Option<Moment>,
    pub(crate) redone: bool,
    /// The hour that it was marked for, when it was taken to be done.
    pub(crate) took: Option<Moment>,
}

impl Default for Chore {
    fn default() -> Chore {
        Chore {
            raw: Json::Map(Vec::new()),
            id: String::new(),
            text: String::new(),
            next: None,
            last: None,
            result: String::new(),
            on: true,
            days: 0,
            of: 0,
            at: 0,
            every: 0,
            then: String::new(),
            one: false,
            eye: String::new(),
            seen: None,
            fails: 0,
            wait: 0,
            once: None,
            pending: None,
            after: None,
            began: None,
            missed: None,
            redone: false,
            took: None,
        }
    }
}

/// How a task ended.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Did {
    Says(String),
    /// It was work on the screen, and this is how it ended.
    Acted(String),
    /// Not now: the internet, or the AI, did not answer.
    Later(String),
    Broke(String),
}

/// What a task needs of the world.
pub struct World<'a> {
    /// What a coin is worth in reais.
    pub bid: &'a dyn Fn(&str) -> Result<Decimal, String>,
    /// The text of a page.
    pub page: &'a dyn Fn(&str) -> Result<String, String>,
    /// What came in the e-mail from somebody, after the last one that was seen.
    pub mail: crate::post::Newer<'a>,
    /// Whether a sentence is work on the screen.
    pub acts: &'a dyn Fn(&str) -> bool,
    pub does: &'a dyn Fn(&str) -> Did,
}

const DAYNAME: &str = "(?:domingo|segunda|terca|quarta|quinta|sexta|sabado)(?:-feira| feira)?s?";
static WHEN: LazyLock<Rx> = LazyLock::new(|| {
    Rx::new(&format!(r"(?:^|(?<= ))(?:tod[oa]s? (?:os |as )?(?:dias? (?:uteis|util|de semana)|dias? \d{{1,2}}(?: do mes)?|dias?(?: (?:de|a|pela) (?:manha|tarde|noite))?|manhas?|tardes?|noites?|horas?|{DAYNAME}(?:(?: ,)? (?:e |e toda |e todo )?{DAYNAME})*)|diariamente|de segunda a (?:sexta|sabado)|(?:nos |aos |todos os |todo )(?:dias uteis|dias de semana|fins de semana|fim de semana)|de hora em hora|a cada (?:\d+ |uma? |duas |dois |tres |quatro |cinco |seis |dez |quinze |vinte |trinta |meia )?(?:minutos?|horas?|hora|dias?)) "))
});
const WEEK: [&str; 7] = ["domingo", "segunda", "terca", "quarta", "quinta", "sexta", "sabado"];
const POLITE: &str = r"(?i)^(?:eu quero que (?:voc[eê] )?|quero que (?:voc[eê] )?|preciso que (?:voc[eê] )?|voc[eê] |por favor,? )";

fn number(w: &str) -> i64 {
    let named = [("uma", 1), ("um", 1), ("duas", 2), ("dois", 2), ("tres", 3), ("quatro", 4), ("cinco", 5), ("seis", 6), ("dez", 10), ("quinze", 15), ("vinte", 20), ("trinta", 30)];
    w.parse().ok().or_else(|| named.iter().find(|n| n.0 == w).map(|n| n.1)).unwrap_or(1)
}

/// Takes the "when" out of a sentence, and gives what is left to do. None when it does not say to repeat.
pub fn schedule(text: &str, now: Moment) -> Option<(Chore, String)> {
    let mut l = read(text);
    let (mut all, mut starts) = (String::new(), Vec::new());
    for w in &l {
        starts.push(all.len());
        all += &w.n;
        all.push(' ');
    }
    let found = WHEN.caps(&all)?;
    let found = found.get(0)?;
    let s = found.as_str().trim();
    let a = starts.iter().position(|i| *i == found.start())?;
    let b = starts.iter().position(|i| *i >= found.end()).unwrap_or(l.len());
    let (mut c, mut hour) = (Chore::default(), 9 * 60);
    if s == "de hora em hora" || rx!("^tod[oa]s? (?:as )?horas?$").hit(s) {
        c.every = 60;
    } else if let Some(n) = rx!(r"^a cada (?:(\S+) )?(minuto|hora|dia)s?$").caps(s) {
        let v = match group(&n, 1) {
            "" => 1,
            "meia" => 0,
            how => number(how),
        };
        match group(&n, 2) {
            "dia" if v == 1 => c.days = 127,
            "dia" => c.every = v.min(10_000) * DAY,
            _ if v == 0 => c.every = 30,
            unit => c.every = v.min(10_000_000) * if unit == "hora" { 60 } else { 1 },
        }
    } else if let Some(n) = rx!(r"dias? (\d{1,2})").caps(s) {
        c.of = group(&n, 1).parse().ok().filter(|d| (1..=31).contains(d))?;
    } else if rx!("uteis|util|de semana$").hit(s) && !s.contains("fi") {
        c.days = 62;
    } else if rx!("fi(?:m|ns) de semana").hit(s) {
        c.days = 65;
    } else if s == "de segunda a sexta" {
        c.days = 62;
    } else if s == "de segunda a sabado" {
        c.days = 126;
    } else {
        for d in Rx::new(DAYNAME).all(s) {
            c.days |= WEEK.iter().position(|w| group(&d, 0).starts_with(w)).map_or(0, |i| 1 << i);
        }
        if c.days == 0 {
            c.days = 127;
        }
        hour = if s.contains("manha") { 8 * 60 } else if s.contains("tarde") { 14 * 60 } else if s.contains("noite") { 20 * 60 } else { hour };
    }
    l.drain(a..b);
    if c.every == 0 || c.every >= DAY {
        if let Some(h) = clock::time(&l) {
            hour = h.hour * 60 + h.minute;
            l.drain(h.from..h.to);
        }
        c.at = hour;
    } else {
        c.every = c.every.clamp(LEAST, DAY - 1);
    }
    let skip = l.iter().take_while(|w| is_in(&w.n, "e as de que") || w.n == ",").count();
    let rest = join(&l, skip, l.len()).trim_matches([' ', ',', '.']).to_owned();
    c.plan(now);
    Some((c, rest))
}

fn hour(m: i64) -> String {
    format!("{}:{:02}", m / 60, m % 60)
}

fn nth(n: i64) -> String {
    let end = match (n % 10, n % 100) {
        (_, 11..=13) => "th",
        (1, _) => "st",
        (2, _) => "nd",
        (3, _) => "rd",
        _ => "th",
    };
    format!("{n}{end}")
}

fn short(s: &str) -> String {
    let s = rx!(r"\s+").swap(s, " ").trim().to_owned();
    if units(&s) > 160 { format!("{}…", prefix(&s, 160).trim_end()) } else { s }
}

/// "Anota X", said where the text of a task goes. The text of a reminder that repeats, said as it is. None when it is something to do.
pub fn reminder(text: &str) -> Option<String> {
    let turned = if en() { english::turn(text) } else { None };
    let s = after(turned.as_deref().unwrap_or(text), rx!(r"^(?:(?:me )?(?:lembra|lembre|lembrar|avisa|avise)(?: me)?(?: de que| de| pra| para| que| do| da)?) "))?;
    (!s.is_empty()).then(|| upper(&s) + ".")
}

impl Chore {
    fn read(j: &Json) -> Option<Chore> {
        let n = |k: &str| j.get(k).and_then(Json::number).filter(|v| v.abs() < 1e9).map_or(0, |v| v as i64);
        let own = |k: &str| j.get(k).and_then(Json::str).map(str::to_owned);
        let c = Chore {
            raw: j.clone(),
            id: said(j, "Id").to_owned(),
            text: said(j, "Text").to_owned(),
            next: time(j, "Next"),
            last: time(j, "Last"),
            result: said(j, "Result").to_owned(),
            on: is(j, "On"),
            days: n("Days"),
            of: n("Of"),
            at: n("At"),
            every: n("Every"),
            then: said(j, "Then").to_owned(),
            one: is(j, "One"),
            eye: said(j, "Eye").to_owned(),
            seen: own("Seen"),
            fails: n("Fails"),
            wait: n("Wait"),
            once: time(j, "Once"),
            pending: own("Pending"),
            after: time(j, "After"),
            began: time(j, "Began"),
            missed: time(j, "Missed"),
            redone: is(j, "Redone"),
            took: None,
        };
        (!c.id.is_empty() && !c.text.is_empty()).then_some(c)
    }

    pub fn write(&self) -> Json {
        let mut j = self.raw.clone();
        let opt = |s: &str| if s.is_empty() { Json::Null } else { written(s) };
        let at = |m: Option<Moment>| m.map_or(Json::Null, |m| Json::Text(m.stamp()));
        let own = |s: &Option<String>| s.as_deref().map_or(Json::Null, written);
        // "" and nothing are two things in the file.
        let then = if self.then.is_empty() { self.raw.get("Then").cloned().unwrap_or(Json::Null) } else { written(&self.then) };
        for (k, v) in [("Id", written(&self.id)), ("Text", written(&self.text)), ("Next", at(self.next)), ("Last", at(self.last)), ("Result", opt(&self.result)), ("On", Json::Bool(self.on))] {
            j.put(k, v);
        }
        for (k, v) in [("Days", self.days), ("Of", self.of), ("At", self.at), ("Every", self.every), ("Fails", self.fails), ("Wait", self.wait)] {
            j.put(k, Json::Number(v as f64));
        }
        for (k, v) in [("Then", then), ("One", Json::Bool(self.one)), ("Eye", opt(&self.eye)), ("Seen", own(&self.seen)), ("Once", at(self.once)), ("Pending", own(&self.pending)), ("After", at(self.after)), ("Began", at(self.began)), ("Missed", at(self.missed)), ("Redone", Json::Bool(self.redone))] {
            j.put(k, v);
        }
        j
    }

    /// It waits for something that happens in the computer, and has no hour.
    pub fn waits(&self) -> bool {
        moments::is(&self.eye)
    }

    /// What it watches is only of the program with the window: where the person is.
    pub fn beyond(&self) -> bool {
        !self.eye.is_empty() && !moments::here(&self.eye) && !rx!(r"^(?:rate\|[A-Z]{3}\|(?:over|under)\|[\d.]+|page\|[^|]+\|[^|]*|mail\|[^|]*\|)$").hit(&self.eye)
    }

    /// The last turn ended, and well.
    pub fn well(&self) -> bool {
        self.began.is_none() && self.missed.is_none() && self.fails == 0 && self.wait == 0
    }

    /// What is done when its turn comes. "" when it only tells.
    fn todo(&self) -> &str {
        if self.eye.is_empty() { &self.text } else { &self.then }
    }

    fn often(&self) -> bool {
        self.every > 0 && self.every < DAY
    }

    /// Marks the next time, always in the future.
    pub fn plan(&mut self, now: Moment) {
        let minutes = |d: Moment| d.plus(self.at * 60);
        let next = if self.waits() {
            None
        } else if self.once.is_some() {
            self.next = self.once;
            return;
        } else if self.often() {
            Some(now.plus(self.every * 60))
        } else if self.every > 0 {
            // Counted from the turn before, and not from today: done after midnight, it would come a day early.
            let step = (self.every / DAY).max(1) * DAY * 60;
            let from = minutes(self.after.or(self.next).unwrap_or(now).midnight());
            let behind = (now.seconds() - from.seconds()).div_euclid(step) + 1;
            Some(from.plus(behind.max(0) * step))
        } else if self.of > 0 {
            let (mut year, mut month, _) = now.date();
            let mut next = None;
            while next.is_none_or(|d| d <= now) {
                next = Moment::new(year, month, self.of.min(days_in(year, month)), 0, 0).map(minutes);
                (year, month) = if month == 12 { (year + 1, 1) } else { (year, month + 1) };
                if year > 9999 {
                    break;
                }
            }
            next
        } else {
            let bits = if self.days & 127 == 0 { 127 } else { self.days };
            (0..=7).map(|i| minutes(now.midnight().plus(i * DAY * 60))).find(|d| *d > now && bits >> d.weekday() & 1 == 1)
        };
        (self.next, self.after) = (next, None);
    }

    /// Right now, asked by the person. The turn that was marked stays marked.
    fn soon(&mut self, now: Moment) {
        if self.after.is_none() && self.every >= DAY {
            self.after = self.next;
        }
        if let Some(once) = self.once {
            self.once = Some(once.max(now));
            self.on = true;
        }
        (self.fails, self.wait, self.missed, self.next) = (0, 0, None, Some(now));
    }

    /// Marked for later than it could ever be: the clock of the computer was wrong when it was marked, and was put right since.
    fn far(&self, at: Moment, now: Moment) -> bool {
        if self.once.is_some() || self.waits() {
            return false;
        }
        if self.often() {
            return at > now.plus((LATER.max(2 * self.every) + 5) * 60);
        }
        if self.every > 0 {
            return at > now.plus((self.every / DAY + 1) * DAY * 60);
        }
        let mut c = Chore { days: self.days, of: self.of, at: self.at, ..Chore::default() };
        c.plan(now);
        let first = c.next.unwrap_or(now);
        c.plan(first);
        c.next.is_some_and(|last| at > last)
    }

    /// "Todo dia às 8:00".
    pub fn when(&self, now: Moment) -> String {
        if self.waits() {
            return moments::say(&self.eye);
        }
        if let Some(once) = self.once {
            return tr!("uma vez, {}", when(once, now));
        }
        if self.often() {
            return match self.every {
                60 => t("de hora em hora"),
                n if n % 60 == 0 => tr!("a cada {} horas", n / 60),
                n => tr!("a cada {} minutos", n),
            };
        }
        let at = tr!(" às {}", hour(self.at));
        if self.every > 0 {
            return tr!("a cada {} dias{}", self.every / DAY, at);
        }
        if self.of > 0 {
            return if en() { format!("on the {} of every month{at}", nth(self.of)) } else { format!("todo dia {}{at}", self.of) };
        }
        let days = match self.days {
            127 => t("todo dia"),
            62 => t("de segunda a sexta"),
            65 => t("nos fins de semana"),
            bits => {
                const NAMES: [&str; 7] = ["domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado"];
                let l: Vec<String> = (1..=7).map(|i| i % 7).filter(|i| bits >> i & 1 == 1).map(|i| (if en() { WEEK_EN } else { NAMES })[i].to_owned()).collect();
                (if bits == 64 || bits == 1 { t("todo ") } else { t("toda ") }) + &list(&l)
            }
        };
        days + &at
    }

    /// How it is, in one line: when the next turn is, or what became of it when there is no next one.
    pub fn state(&self, now: Moment) -> String {
        if self.on {
            return if self.waits() { self.when(now) } else { when(self.next.unwrap_or(now), now) };
        }
        if self.began.is_some() {
            return t("Fazendo agora");
        }
        if self.once.is_none() && !self.one {
            return t("Parada");
        }
        if self.missed.is_some() {
            return t("Não fiz");
        }
        if self.fails > 0 {
            return t("Falhou");
        }
        self.last.map_or_else(|| t("Parada"), |last| format!("{}, {}", t("Feita"), when(last, now)))
    }

    fn turn(&mut self, on: bool, now: Moment) {
        (self.on, self.fails, self.wait, self.pending, self.missed) = (on, 0, 0, None, None);
        if !on {
            return;
        }
        // The hour has passed: the next one like it.
        if let Some(once) = self.once.filter(|o| *o <= now) {
            let of_day = once.seconds_of_day();
            self.once = Some(clock::next(of_day / 3600, of_day % 3600 / 60, false, now));
        }
        if self.waits() {
            self.next = None;
            if !rx!(r"^(?:file|app)\|").hit(&self.eye) {
                self.seen = None;
            }
        } else if self.eye.is_empty() {
            self.plan(now);
        } else {
            self.next = Some(now.plus(2));
        }
    }

    // ---- what is watched

    /// Looks once. What there is to say, and whether it has found what it was looking for and is done.
    pub fn peek(&mut self, world: &World) -> Result<(Option<String>, bool), String> {
        let eye = self.eye.clone();
        let p: Vec<&str> = eye.split('|').collect();
        if let ["rate", coin, side, to] = p[..] {
            let (v, to) = ((world.bid)(coin)?, to.parse::<Decimal>().map_err(|_| t("Não sei vigiar isso."))?);
            self.seen = Some(v.to_string());
            self.result = tr!("{} a {}", upper(&coin_name(coin)), money(v));
            if if side == "over" { v < to } else { v > to } {
                return Ok((None, false));
            }
            let says = if side == "over" { tr!("O {} chegou a {}. Você pediu para avisar em {}.", coin_name(coin), money(v), money(to)) } else { tr!("O {} caiu para {}. Você pediu para avisar em {}.", coin_name(coin), money(v), money(to)) };
            return Ok((Some(says), true));
        }
        if let ["mail", who, _] = p[..] {
            let (last, says) = (world.mail)(who, self.seen.as_ref().and_then(|s| s.parse().ok()))?;
            self.seen = Some(last.to_string());
            self.result = t(if says.is_some() { "Chegou" } else { "Nada novo" });
            return Ok((says, false));
        }
        let ["page", address, sought] = p[..] else { return Err(t("Não sei vigiar isso.")) };
        let text = rx!(r"\s+").swap(&(world.page)(address)?, " ").trim().to_owned();
        let site = rx!(r"^https?://(?:www\.)?").swap(address, "").to_string();
        let site = site.split('/').next().unwrap_or("");
        if units(&text) < 20 {
            return Err(t("A página veio vazia."));
        }
        if !sought.is_empty() {
            let there = plain(&text).contains(&plain(sought));
            self.result = t(if there { "Apareceu" } else { "Ainda não apareceu" });
            return Ok((there.then(|| tr!("“{}” apareceu em {}.", sought, site)), there));
        }
        let was = self.seen.replace(sign(&text));
        let same = was == self.seen;
        self.result = t(if was.is_none() { "Guardei como a página está agora" } else if same { "Sem mudança" } else { "Mudou" });
        Ok(((was.is_some() && !same).then(|| tr!("A página {} mudou desde a última vez que olhei.", site)), false))
    }

    // ---- doing

    /// Does it, and gives what there is to say. `busy`: a game is open, and whatever needs the screen waits for it to close.
    pub fn run(&mut self, now: Moment, busy: bool, world: &World) -> Option<String> {
        self.last = Some(now);
        let first = self.wait == 0;
        if self.once.is_some() {
            self.on = true;
        }
        let (mut todo, mut ends) = (self.text.clone(), false);
        if !self.eye.is_empty() {
            let got = if let Some(had) = self.pending.clone() {
                ends = self.eye.starts_with("rate|") || self.eye.starts_with("page|") && !self.eye.ends_with('|');
                Some(had)
            } else {
                match self.peek(world) {
                    Ok((got, over)) => {
                        (ends, self.fails, self.wait) = (over, 0, 0);
                        got
                    }
                    Err(why) => return self.hold(now, &why),
                }
            };
            if self.then.is_empty() || got.is_none() {
                self.pending = None;
                if ends || self.one && got.is_some() {
                    self.on = false;
                }
                return got;
            }
            // It happened: from here on it is not looked for again until it is answered.
            self.pending = got;
            todo.clone_from(&self.then);
        }
        let says = if let Some(mut says) = reminder(&todo) {
            if let Some(at) = self.took.filter(|at| self.eye.is_empty() && first && !self.often() && now.seconds() - at.seconds() >= 120) {
                says += &tr!(" Era {}.", when(at, now));
            }
            says
        } else {
            if busy && (world.acts)(&todo) {
                let told = self.hold(now, &t("Esperando o jogo fechar"));
                return if self.wait == 1 { Some(tr!("Está na hora de “{}”. Faço quando o jogo fechar.", lower(&todo))) } else { told };
            }
            match (world.does)(&todo) {
                Did::Says(says) => says,
                Did::Acted(says) => {
                    self.finish(ends);
                    self.result = short(&says);
                    return Some(tr!("Fiz “{}”: {}", lower(&todo), says));
                }
                Did::Later(why) => return self.hold(now, &why),
                Did::Broke(why) => return self.broke(&why),
            }
        };
        self.finish(ends);
        let same = self.eye.is_empty() && self.often() && self.seen.as_ref() == Some(&says);
        // For what is watched, how it was stays: writing over it would make the same thing happen again and again.
        if self.eye.is_empty() {
            self.seen = Some(says.clone());
        }
        self.result = short(&says);
        // What says the same every time is said once. A reminder is meant to be heard again.
        (!same || reminder(&todo).is_some()).then_some(says)
    }

    fn finish(&mut self, ends: bool) {
        (self.fails, self.wait, self.pending) = (0, 0, None);
        if ends || self.once.is_some() || self.one {
            self.on = false;
        }
    }

    /// Put off for a while. After three hours of that it gives up on this turn, and says so when somebody was counting on it.
    fn hold(&mut self, now: Moment, why: &str) -> Option<String> {
        why.clone_into(&mut self.result);
        if self.after.is_none() && self.every >= DAY {
            self.after = self.next;
        }
        self.wait += 1;
        if self.wait <= PATIENCE {
            self.next = Some(now.plus(LATER * 60));
            return None;
        }
        let what = if self.pending.is_none() { &self.text } else { &self.then };
        let counted = self.pending.is_some() || self.eye.is_empty() && !self.often();
        let says = counted.then(|| tr!("Desisti de “{}” desta vez: {}.", lower(what), lower(why.trim_end_matches('.'))));
        self.result = tr!("{}. Fica para a próxima", why.trim_end_matches('.'));
        (self.wait, self.pending) = (0, None);
        self.plan(now);
        if self.once.is_some() || self.one {
            self.on = false;
            why.clone_into(&mut self.result);
        }
        says
    }

    fn broke(&mut self, why: &str) -> Option<String> {
        self.fails += 1;
        self.result = short(why);
        // It happened, and it was tried: the next time is when it happens again.
        if self.waits() {
            self.pending = None;
        }
        if self.once.is_some() || self.one {
            self.on = false;
            return Some(tr!("Não consegui “{}”: {}", lower(&self.text), why));
        }
        if self.fails < TRUST {
            return None;
        }
        (self.on, self.pending) = (false, None);
        Some(tr!("Pausei a tarefa “{}” depois de {} tentativas: {}", lower(&self.text), TRUST, why))
    }

    /// Puts what happened back in the diary. The person may have changed or erased the task meanwhile.
    pub fn settle(&self, d: &mut Diary) {
        change(d, &self.id, |c| {
            (c.last, c.result, c.seen) = (self.last, self.result.clone(), self.seen.clone());
            (c.fails, c.wait, c.pending) = (self.fails, self.wait, self.pending.clone());
            (c.began, c.missed, c.redone) = (None, None, false);
            c.raw.put("By", Json::Null);
            if self.once.is_some() {
                // Another hour was given to it while it was being done.
                if c.once != self.once {
                    return;
                }
                c.on = self.on && self.wait > 0;
                c.next = if c.on { self.next } else { c.once };
            } else if !self.on {
                c.on = false;
            } else if self.wait > 0 && c.on {
                (c.next, c.after) = (self.next, self.after);
            } else if c.waits() {
                c.next = None;
            }
        });
    }
}

/// Numbers that move by themselves, like clocks and counters, would make every page look new.
fn sign(text: &str) -> String {
    let s = rx!(r"\b\d{1,2}[:h]\d{2}(?::\d{2})?\b|\b(?:ha|a) \d+ (?:segundos?|minutos?|horas?)\b|\b\d+ (?:online|visualizacoes|views|curtidas)\b").swap(&plain(text), "").to_string();
    base64(&sha256(s.as_bytes())[..12])
}

const COINS: [(&str, &str); 4] = [("USD", "dolar"), ("EUR", "euro"), ("GBP", "libra"), ("BTC", "bitcoin")];

fn coin_name(id: &str) -> String {
    match id {
        "USD" => t("dólar"),
        "EUR" => "euro".to_owned(),
        "GBP" => t("libra"),
        _ => "bitcoin".to_owned(),
    }
}

/// "6,50", "1.234,5" and "6.5".
fn price(s: &str) -> Option<Decimal> {
    let s = s.trim_end_matches('.');
    let s = if rx!(r"^\d+\.\d{1,2}$").hit(s) { s.to_owned() } else { s.replace('.', "").replace(',', ".") };
    s.parse().ok().filter(|v| *v > Decimal::ZERO)
}

/// "Me avisa quando o dólar passar de 6", "me avisa quando a página x mudar". None when it is not one of the things that are watched here.
pub fn watch(text: &str, now: Moment) -> Option<Chore> {
    let all = format!(" {} ", words(text).join(" "));
    if !rx!("^ (?:me )?(?:avisa|avise|alerta|alerte|fica de olho|fique de olho|vigia|vigie|monitora|monitore)(?: me)? ").hit(&all) {
        return None;
    }
    let chore = |eye: String, every: i64| Chore { text: upper(text.trim().trim_end_matches('.')), eye, every, next: Some(now.plus(2)), ..Chore::default() };
    if let Some((id, _)) = COINS.iter().find(|k| all.contains(&format!(" {} ", k.1))) {
        let p = plain(text);
        let m = rx!(r"(passar|passe|subir|suba|acima|maior|chegar|chegue|atingir|bater|cair|caia|baixar|baixe|abaixo|menor|menos)[^\d]*?([\d.]+(?:,\d+)?)( mil)?").caps(&p)?;
        let v = price(group(&m, 2))? * if m.get(3).is_some() { Decimal::from(1000) } else { Decimal::ONE };
        let side = if rx!("cair|caia|baix|menor|menos").hit(group(&m, 1)) { "under" } else { "over" };
        return Some(chore(format!("rate|{id}|{side}|{v}"), 15));
    }
    let u = rx!(r"(?i)(?:https?://)?[\w-]+(?:\.[\w-]+)+(?:/[^\s,]*)?").caps(text)?;
    let u = u.get(0)?;
    let site = u.as_str().trim_end_matches('.');
    let rest = format!("{}{}", &text[..u.start()], &text[u.end()..]);
    let quoted = rx!(r#"["“]([^"”]{2,80})["”]"#).caps(text).map(|m| group(&m, 1).to_owned());
    let shown = || rx!(r"(?i)(?:aparecer|tiver|aparecerem|disser|mostrar)\s+(?:a palavra |o texto |escrito )?(.{2,60}?)(?:\s+(?:em|no|na|nesse|nessa|n[oa] p[aá]gina|n[oa] site)\s*)?$").caps(&rest).map(|m| group(&m, 1).trim().to_owned());
    let sought = quoted.or_else(shown);
    if sought.is_none() && !rx!(" (?:mudar|mude|mudanca|mudancas|atualizar|alterar|novidade|novidades|olho|vigia|vigie|monitora|monitore) ").hit(&all) {
        return None;
    }
    let sought = sought.map_or(String::new(), |s| rx!(r"(?i)\s+(?:em|no|na)(?:\s+(?:p[aá]gina|site))?$").swap(&s, "").replace('|', " "));
    Some(chore(format!("page|{site}|{sought}"), 30))
}

/// "Amanhã às 8h abre o YouTube", "desliga a luz às 23h": one time and no more, and what is to be done. None when the hour is not when to
/// do something.
pub fn single(text: &str, now: Moment) -> Option<(Chore, String)> {
    let p = plain(text).trim().to_owned();
    let others = rx!(r"\b(?:alarmes?|lembretes?|timers?|temporizador|despertador\w*|cronometro|compromissos?|reuni(?:ao|oes)|agenda|eventos?|consultas?|tarefas?|metas?)\b");
    if p.ends_with('?') || units(&p) > 300 || others.hit(&p) || rx!(r"\bde \S+ em \S+ (?:minutos?|horas?|dias?)\b").hit(&p) || schedule(text, now).is_some() {
        return None;
    }
    let was = read(text);
    let mut l = was.clone();
    let (at, timed) = take(&mut l, now);
    let at = at.filter(|_| timed)?;
    let bare = |l: &[Word]| l.iter().filter(|w| w.n != ",").cloned().collect::<Vec<_>>();
    let (left, had) = (bare(&l), bare(&was));
    let gone = had.len().checked_sub(left.len()).filter(|n| *n > 0 && !left.is_empty())?;
    let same = |from: usize| left.iter().zip(&had[from..]).all(|(a, b)| a.raw == b.raw);
    let (front, back) = (same(gone), same(0));
    // At the end the hour may belong to what is asked for.
    let of_it = || is_in(&had[left.len()].n, "das da do dos de") || is_in(&left[left.len() - 1].n, "das da do dos de para pra");
    if !front && (!back || of_it()) {
        return None;
    }
    let skip = l.iter().take_while(|w| w.n == "," || w.n == "e").count();
    let rest = join(&l, skip, l.len());
    let rest = Rx::new(POLITE).swap(rest.trim_matches([' ', ',', '.']), "").to_string();
    // With the hour in front, there is no doubt that it says when to do it.
    let first = rx!(r"^(?:me (?:diz|diga|fala|fale|conta|conte|mostra|mostre|manda|mande|traz|traga)|abr[ae]|toca|toque|lig(?:a|ue)|deslig(?:a|ue)|apag(?:a|ue)|acend[ae]|fech[ae]|paus[ae]|grav[ae]|resum[ae]|verifi(?:ca|que)|confer[ei]|confira|organiz[ae]|limp[ae]|aument[ae]|diminu[ai]|abaix[ae]|mud[ae]|tro(?:ca|que)|ativ[ae]|desativ[ae]|reinici[ae]|bloquei[ae]|suspend[ae]|baix[ae]|atualiz[ae]|pesquis[ae]|bus(?:ca|que)|procur[ae]|colo(?:ca|que)|poe|bota|faz|faca|roda|rode)\b(?! (?:para|pra|pro) )");
    let end = rx!(r"^(?:abr[ae]|toca|toque|lig(?:a|ue)|deslig(?:a|ue)|apag(?:a|ue) (?:a |as |o |os )?(?:luz|luzes|tecla\w*|leds?|tela|musica|som|abajur|lampada\w*)|acend[ae]|fech[ae]|paus[ae]|aument[ae]|diminu[ai]|abaix[ae]|ativ[ae]|desativ[ae]|reinici[ae]|bloquei[ae]|suspend[ae]|baix[ae]|atualiz[ae])\b(?! (?:para|pra|pro) )(?!.*\b(?:pesquis|procur|busc|passage|compr|reserv|marc|agend)\w*)");
    let turned = if en() { english::turn(&rest) } else { None };
    let pt = plain(turned.as_deref().unwrap_or(&rest));
    let asked = (if front { first } else { end }).hit(&pt) || en() && front && english::acts(&rest);
    if units(&rest) < 5 || reminder(&rest).is_some() || !asked {
        return None;
    }
    Some((Chore { at: at.seconds_of_day() / 60, once: Some(at), next: Some(at), text: upper(&rest), ..Chore::default() }, rest))
}

/// "Quando o jogo fechar, abre o YouTube", "me avisa quando a bateria chegar a 20%". None when it is about something else, or only tells
/// something, like "quando o jogo fechar eu vou dormir".
fn waited(text: &str, d: &Diary, now: Moment, able: &Able) -> Option<Result<Chore, String>> {
    let (eye, then) = if let Some(e) = moments::eye(text) {
        e
    } else {
        let (name, then) = moments::next(text)?;
        let c = match same(d, &name) {
            Ok(c) if !c.eye.is_empty() && !c.waits() => return Some(Err(t("Essa tarefa só fica de olho em algo, e não termina. Escolha outra."))),
            Ok(c) => c,
            Err(why) => return Some(Err(why)),
        };
        (format!("task|{}|{}", c.id, c.text.replace('|', " ")), then)
    };
    // The person wrote what to do in English, and only the beginning was turned.
    let then = if en() { english::turn(&then).unwrap_or(then) } else { then };
    if !then.is_empty() && !asks(&then, &then, able) {
        return None;
    }
    let chore = || Chore { text: upper(text.trim().trim_end_matches('.')), then: then.clone(), one: !eye.starts_with("file|") && !eye.starts_with("app|") && !moments::always(text), eye: eye.clone(), ..Chore::default() };
    if eye.starts_with("mail|") {
        if !(able.mail)() {
            return Some(Err(t(crate::post::OFF)));
        }
        let why = if then.is_empty() { None } else { stops(&then, d, able) };
        return Some(why.map_or_else(|| Ok(Chore { every: 5, next: Some(now.plus(2)), one: false, ..chore() }), Err));
    }
    if !moments::here(&eye) {
        return Some(Err(t(crate::chat::WATCHES)));
    }
    if !then.is_empty() {
        if let Some(why) = stops(&then, d, able) {
            return Some(Err(why));
        }
    }
    if eye.starts_with("power|") && !(able.battery)() {
        return Some(Err(t("Este computador não tem bateria, então isso nunca aconteceria.")));
    }
    Some(Ok(chore()))
}

// ---- in the diary

pub fn all(d: &Diary) -> Vec<Chore> {
    d.list("Chores").iter().filter_map(Chore::read).collect()
}

fn change(d: &mut Diary, id: &str, how: impl FnOnce(&mut Chore)) {
    let Some(j) = d.list_mut("Chores").iter_mut().find(|j| said(j, "Id") == id) else { return };
    let Some(mut c) = Chore::read(j) else { return };
    how(&mut c);
    *j = c.write();
    d.dirty = true;
}

/// How many are to be done some day.
pub fn waiting(d: &Diary) -> usize {
    all(d).iter().filter(|c| c.on && !c.beyond()).count()
}

/// Keeps one more. The id tells it from the others, also after the text is changed.
pub fn add(d: &mut Diary, mut c: Chore, now: Moment) -> Result<(), String> {
    let had = all(d);
    if d.list("Chores").len() >= MOST {
        return Err(tr!("Você já tem {} tarefas. Apague alguma: diga apaga a tarefa e o nome dela.", MOST));
    }
    let id = |n: usize| sha256(format!("{} {} {n}", now.stamp(), c.text).as_bytes())[..4].iter().map(|b| format!("{b:02x}")).collect::<String>();
    c.id = (0..=MOST).map(id).find(|id| had.iter().all(|h| h.id != *id)).unwrap_or_default();
    d.list_mut("Chores").push(c.write());
    d.dirty = true;
    Ok(())
}

/// What there is to answer to a sentence about tasks.
#[derive(Debug, Clone)]
pub enum Reply {
    Says(String),
    /// It is done alone, on the screen: only after the yes of the person to this question.
    Asks(Json, String),
}

/// What can be done here. `lacks`: why this cannot be done alone. None: it can.
pub struct Able<'a> {
    pub acts: &'a dyn Fn(&str) -> bool,
    pub lacks: &'a dyn Fn(&str, &Diary) -> Option<String>,
    /// This computer has a battery.
    pub battery: &'a dyn Fn() -> bool,
    /// The e-mail of the person can be read from here.
    pub mail: &'a dyn Fn() -> bool,
}

fn same(d: &Diary, about: &str) -> Result<Chore, String> {
    let mut l = all(d);
    let texts: Vec<&str> = l.iter().map(|c| c.text.as_str()).collect();
    let i = find(about, &texts).first().copied().ok_or_else(|| t("Não tenho essa tarefa."))?;
    Ok(l.swap_remove(i))
}

/// "Todo dia eu corro" tells something, it does not ask for it.
fn asks(rest: &str, all: &str, able: &Able) -> bool {
    if en() && english::acts(rest) {
        return true;
    }
    let turned = if en() { english::turn(rest) } else { None };
    let rest = turned.as_deref().unwrap_or(rest);
    let l = words(rest);
    let told = l.first().is_some_and(|f| is_in(f, "eu ele ela a o os as eles elas nos tem fico vou estou tenho acordo trabalho jogo corro gasto e foi era"));
    !told
        && (reminder(rest).is_some() || !all.trim_end().ends_with('?'))
        && (reminder(rest).is_some() || (able.acts)(rest) || rx!("^(?:me |abr|toc|lig|deslig|apag|grav|resum|verific|confer|ve |veja|olh|busc|pesquis|procur|mostr|diz|diga|fal|cont|traz|traga|faz|faca|organiz|limp|como|quanto|quantos|qual|quais|o que|previsao|clima|tempo|cotacao|modo|ventoinha|noticias|envi|mand|coloc|poe|bot)").hit(&plain(rest)))
}

/// It tells something of the person, or is to be written down now: the "todo dia" in it is not when to do it.
fn tells(p: &str) -> bool {
    rx!(r"^\W*(?:(?:pode|por favor) )*(?:(?:lembre-se|lembra|lembre|guarda|guarde|memoriza|memorize|aprende|aprenda) (?:de )?que|anota|anote|anotar|gastei|paguei|recebi)\b").hit(p)
}

/// Why it cannot be done alone, or None.
fn stops(rest: &str, d: &Diary, able: &Able) -> Option<String> {
    let turned = if en() { english::turn(rest) } else { None };
    let pt = turned.as_deref().unwrap_or(rest);
    if reminder(pt).is_some() || (able.acts)(pt) || en() && english::acts(rest) {
        return None;
    }
    let sought = asked(pt, d.city());
    if sought.is_some_and(|s| matches!(s, Sought::Sky(city, _) if city.is_empty())) {
        return Some(t("De qual cidade? Diga “moro em Campinas” e peça de novo, ou escreva a cidade: todo dia às 8h me diz o tempo em Campinas."));
    }
    (able.lacks)(rest, d)
}

/// Keeps it, or asks first when it works on the screen with nobody looking.
fn kept(d: &mut Diary, c: Chore, now: Moment, able: &Able) -> Reply {
    let todo = c.todo().to_owned();
    let turned = if en() { english::turn(&todo) } else { None };
    let screen = !todo.is_empty() && reminder(&todo).is_none() && ((able.acts)(turned.as_deref().unwrap_or(&todo)) || en() && english::acts(&todo));
    if d.list("Chores").len() < MOST && (c.eye.is_empty() || c.waits()) && screen {
        let ask = tr!("Posso fazer isto sozinho, sem perguntar na hora?\n• {}\nVou usar a tela deste computador. O que for enviar, apagar ou pagar, eu não faço sozinho. Se você estiver jogando, espero o jogo fechar.\nPara fazer, diga “pode fazer”.", if c.waits() { c.text.clone() } else { format!("{}, {}", upper(&todo), c.when(now)) });
        return Reply::Asks(c.write(), ask);
    }
    Reply::Says(told(d, c, now))
}

/// Keeps it and says so.
fn told(d: &mut Diary, c: Chore, now: Moment) -> String {
    if let Err(why) = add(d, c.clone(), now) {
        return why;
    }
    let next = when(c.next.unwrap_or(now), now);
    if c.eye.starts_with("file|") || c.eye.starts_with("app|") || c.eye.starts_with("mail|") {
        let what = if c.then.is_empty() { t("Aviso assim que acontecer.") } else { t("Assim que acontecer, eu faço: ") + &lower(&c.then) + "." };
        t("Combinado. ") + &what + &t(" Para parar, diga: apaga a tarefa e o nome dela.")
    } else if c.waits() {
        let what = match reminder(&c.then) {
            _ if c.then.is_empty() => t("aviso você"),
            Some(says) => tr!("lembro você: {}", lower(says.trim_end_matches('.'))),
            None => tr!("eu faço: {}", lower(&c.then)),
        };
        tr!("Combinado. {}, {}.", upper(&c.when(now)), what) + &if c.one { t(" Uma vez só.") } else { String::new() }
    } else if !c.eye.is_empty() {
        tr!("Fico de olho {} e aviso aqui. Para parar, diga: apaga a tarefa e o nome dela.", c.when(now))
    } else if c.once.is_some() {
        tr!("Combinado, uma vez só: {}. Para mudar a hora, diga: muda a tarefa, o nome dela e a hora nova.", next)
    } else {
        tr!("Combinado: §task{}. A próxima é {}.", c.when(now), next)
    }
}

/// The person said yes to a task that works on the screen.
pub fn agreed(d: &mut Diary, data: &Json, now: Moment) -> String {
    let mut data = data.clone();
    data.put("Id", written("novo"));
    let Some(mut c) = Chore::read(&data) else { return t("Não tenho essa tarefa.") };
    if c.once.is_some_and(|o| o <= now) {
        return t("Esse horário já passou. Diga outro, e eu faço nele.");
    }
    if c.once.is_none() {
        c.plan(now);
    }
    told(d, c, now)
}

/// "Quais minhas tarefas?"
pub fn listed(d: &Diary, now: Moment) -> String {
    let l = all(d);
    if l.is_empty() {
        return t("Nenhuma tarefa agendada. Diga, por exemplo: todo dia às 8h me diz o tempo.");
    }
    let line = |c: &Chore| {
        let missed = c.missed.filter(|_| c.on).map_or(String::new(), |m| tr!(". Não fiz {}", when(m, now)));
        format!("\n• {}, {}{missed}", c.text, if c.on { c.when(now) } else { lower(&c.state(now)) })
    };
    t("Suas tarefas:") + &l.iter().map(line).collect::<String>()
}

/// The same, for the AI: with the next time and what came of the last one.
pub fn told_to_ai(d: &Diary, now: Moment) -> String {
    let line = |c: &Chore| {
        let how = if c.on { tr!("{}, próxima {}", c.when(now), c.state(now)) } else { lower(&c.state(now)) };
        format!("{}: {how}{}\n", c.text, if c.result.is_empty() { String::new() } else { tr!(". Último resultado: {}", c.result) })
    };
    let l: String = all(d).iter().map(line).collect();
    if l.is_empty() { t("Nenhuma tarefa agendada.") } else { l }
}

/// Where the new hour begins to be said: after the last "para".
fn name_end(about: &str) -> usize {
    rx!(r"(?i)\b(?:para|pra|pras|pro)\b").all(about).last().and_then(|m| m.get(0)).map_or(0, |m| m.start())
}

/// The new hour of one that is there: "para as 9h", "para toda segunda às 10h", "para amanhã às 8h".
fn moved(d: &mut Diary, about: &str, now: Moment) -> String {
    let blank = |l: &[Word]| l.iter().rposition(|w| !is_in(&w.n, "para pra pro as a o de do da no na")).map_or(0, |i| i + 1);
    let mut dated = false;
    let (mut to, name) = if let Some((c, rest)) = schedule(about, now) {
        let l = read(&rest);
        (Some(c), join(&l, 0, blank(&l)))
    } else {
        let mut l = read(about);
        let (at, timed) = take(&mut l, now);
        // "As 7" for something of every day is that hour, and not the next seven that comes.
        let said = clock::time(&read(about)).map_or(0, |h| h.hour * 60 + h.minute);
        let to = at.filter(|_| timed).map(|at| Chore { once: Some(at), at: said, ..Chore::default() });
        dated = rx!(r"\b(?:hoje|amanha|depois|dia|em|daqui|domingo|segunda|terca|quarta|quinta|sexta|sabado)\b").hit(&plain(&about[name_end(about)..]));
        (to, join(&l, 0, blank(&l)))
    };
    let mut c = match same(d, &name) {
        Ok(c) => c,
        Err(why) => return why,
    };
    let Some(to) = to.take() else { return t("Para quando? Diga, por exemplo: muda a tarefa e o nome dela para as 9h.") };
    if !c.eye.is_empty() {
        return t("Essa tarefa não tem hora: ela fica de olho e avisa. Para mudar, apague e peça de novo.");
    }
    match (to.once, c.once) {
        // Only the hour was given, and the days stay as they were.
        (Some(_), None) if !c.often() => c.at = to.at,
        (Some(_), None) => return t("Essa tarefa se repete no mesmo dia. Diga de quanto em quanto tempo, por exemplo: a cada 2 horas."),
        // Only the hour: the day stays as it was.
        (Some(_), Some(had)) if !dated && had.midnight().plus(to.at * 60) > now => (c.at, c.once) = (to.at, Some(had.midnight().plus(to.at * 60))),
        (Some(at), Some(_)) if at <= now => return t("Esse horário já passou. Diga outro, e eu faço nele."),
        _ => (c.once, c.days, c.of, c.at, c.every) = (to.once, to.days, to.of, to.at, to.every),
    }
    (c.next, c.after) = (None, None);
    c.turn(true, now);
    let says = tr!("Mudei: {}, {}. A próxima é {}.", lower(&c.text), c.when(now), when(c.next.unwrap_or(now), now));
    change(d, &c.id.clone(), |x| *x = c);
    says
}

/// What was asked about the tasks. None when it is about something else.
pub fn answer(text: &str, d: &mut Diary, now: Moment, able: &Able) -> Option<Reply> {
    let all_ = format!(" {} ", words(text).join(" "));
    let p = plain(text);
    let says = |s: String| Some(Reply::Says(s));
    if rx!("^ (?:(?:quais (?:sao )?|mostra |ver )?(?:as )?(?:minhas |suas )?(?:tarefas|automacoes|rotinas)(?: agendadas| marcadas)?|o que (?:voce )?(?:ta|esta) (?:vigiando|agendado)) $").hit(&all_) {
        return says(listed(d, now));
    }
    if let Some(which) = after(text, rx!("^(?:(?:apaga|apague|cancela|cancele|remove|remova|exclui|exclua)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?) ")).filter(|s| !s.is_empty()) {
        return says(same(d, &which).map_or_else(|why| why, |c| {
            d.list_mut("Chores").retain(|j| said(j, "Id") != c.id);
            d.dirty = true;
            tr!("Apaguei a tarefa: {}.", lower(&c.text))
        }));
    }
    let stop = after(text, rx!("^(?:(?:pausa|pause|para|pare|desliga|desligue)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?) ")).filter(|s| !s.is_empty());
    let on = stop.is_none();
    let which = stop.or_else(|| after(text, rx!("^(?:(?:liga|ligue|continua|continue|volta|retoma)(?: a| minha)? (?:tarefa|automacao|vigia)(?: de| do| da)?) ")).filter(|s| !s.is_empty()));
    if let Some(which) = which {
        return says(same(d, &which).map_or_else(|why| why, |mut c| {
            c.turn(on, now);
            let says = if on { tr!("Voltou a valer, {}.", c.when(now)) } else { tr!("Pausei: {}.", lower(&c.text)) };
            change(d, &c.id.clone(), |x| *x = c);
            says
        }));
    }
    if let Some(which) = after(text, rx!("^(?:(?:muda|mude|mudar|troca|troque|altera|altere|passa|passe|remarca|remarque)(?: a| minha)? (?:tarefa|automacao)(?: de| do| da)?) ")).filter(|s| !s.is_empty()) {
        return says(moved(d, &which, now));
    }
    if let Some(which) = after(text, rx!("^(?:(?:faz|faca|fazer|roda|rode|executa|execute) (?:agora )?(?:a |minha )?(?:tarefa|automacao)(?: de| do| da)?) ")).filter(|s| !s.is_empty()) {
        return says(same(d, rx!(r"(?i)[ ,]+agora[.!]?$").swap(&which, "").as_ref()).map_or_else(|why| why, |c| {
            if c.beyond() {
                return t("Essa tarefa é do programa com janela, e só ele faz.");
            }
            if c.waits() {
                return tr!("Essa tarefa só acontece {}.", c.when(now));
            }
            if !c.on && c.once.is_none() {
                return tr!("Essa tarefa está parada. Para voltar, diga: continua a tarefa {}.", lower(&c.text));
            }
            change(d, &c.id, |c| c.soon(now));
            tr!("Já vou fazer: {}.", lower(&c.text))
        }));
    }
    if tells(&p) {
        return None;
    }
    if let Some(c) = waited(text, d, now, able) {
        return Some(c.map_or_else(Reply::Says, |c| kept(d, c, now, able)));
    }
    if let Some((c, rest)) = single(text, now) {
        if c.once.is_some_and(|o| o <= now) {
            return says(t("Esse horário já passou. Diga outro, e eu faço nele."));
        }
        return Some(stops(&rest, d, able).map_or_else(|| kept(d, c, now, able), Reply::Says));
    }
    if let Some(c) = watch(text, now) {
        return Some(kept(d, c, now, able));
    }
    let (mut c, rest) = schedule(text, now)?;
    let rest = Rx::new(POLITE).swap(&rest, "").to_string();
    if units(&rest) < 3 {
        return says(tr!("Fazer o quê, {}? Escreva tudo junto: todo dia às 8h me diz o tempo.", c.when(now)));
    }
    if !asks(&rest, text, able) {
        return None;
    }
    c.text = upper(&rest);
    Some(stops(&rest, d, able).map_or_else(|| kept(d, c, now, able), Reply::Says))
}

// ---- when the time comes

/// The turn of one that passed with nobody here, told to the person.
fn lost(c: &Chore, at: Moment, now: Moment) -> String {
    let next = if c.on { tr!(" A próxima é {}.", when(c.next.unwrap_or(now), now)) } else { String::new() };
    tr!("Não fiz “{}” {}: o computador ou os avisos estavam desligados.{} Para fazer agora, diga: faz a tarefa {}.", lower(&c.text), when(at, now), next, lower(&c.text))
}

/// Takes the ones whose time has come and marks the next time of each. One that was missed by hours, with the computer off or asleep, is
/// not done late by itself: it is written down as missed and told. A reminder is still said, once, with the hour that it was for. What is
/// late by less than `grace` seconds is left for the program with the window.
pub fn due(d: &mut Diary, now: Moment, grace: i64) -> (Vec<Chore>, Vec<String>) {
    // Done, and seen.
    let old = |c: &Chore| (c.once.is_some() || c.one && c.last.is_some()) && !c.on && c.began.is_none() && c.last.or(c.once).is_some_and(|t| now.seconds() - t.seconds() > 3 * DAY * 60);
    let gone: Vec<String> = all(d).into_iter().filter(old).map(|c| c.id).collect();
    if !gone.is_empty() {
        d.list_mut("Chores").retain(|j| !gone.iter().any(|g| said(j, "Id") == g));
        d.dirty = true;
    }
    let (mut l, mut told) = (Vec::new(), Vec::new());
    for mut c in all(d) {
        // What waits for something has no hour, unless it was put off.
        if !c.on || c.beyond() || c.waits() && c.next.is_none() {
            continue;
        }
        let at = c.next.unwrap_or(now);
        if at.plus(grace) > now {
            if c.far(at, now) {
                (c.next, c.after) = (None, None);
                c.plan(now);
                change(d, &c.id.clone(), |x| *x = c);
            }
            continue;
        }
        let late = c.eye.is_empty() && !c.often() && now.seconds() - at.seconds() > 6 * 3600;
        c.took = c.next;
        c.plan(now);
        if c.once.is_some() {
            c.on = false;
        }
        if late && reminder(&c.text).is_none() {
            c.result = t("Perdida: o Box Box não estava rodando nessa hora");
            (c.missed, c.wait, c.fails) = (Some(at), 0, 0);
            told.push(lost(&c, at, now));
        } else {
            (c.missed, c.began) = (None, Some(now));
            c.raw.put("By", written(MINE));
            l.push(c.clone());
        }
        change(d, &c.id.clone(), |x| *x = c);
        if l.len() > 3 {
            break;
        }
    }
    for says in &told {
        d.heard(false, says, now, &How { apart: true, ..How::default() });
    }
    (l, told)
}

/// The ones that wait for something to happen in this computer.
pub fn watched(d: &Diary) -> Vec<Chore> {
    all(d).into_iter().filter(|c| c.on && c.began.is_none() && c.waits() && !c.beyond()).collect()
}

/// It just happened: the task is taken, to be done now. None when the person stopped it, or somebody else took it, in the meantime.
pub fn happened(d: &mut Diary, c: &Chore, news: &str, now: Moment) -> Option<Chore> {
    let mut mine = None;
    change(d, &c.id, |x| {
        if !x.on || x.began.is_some() || x.eye != c.eye {
            return;
        }
        (x.seen, x.pending, x.began, x.next, x.missed) = (c.seen.clone(), Some(news.to_owned()), Some(now), None, None);
        x.raw.put("By", written(MINE));
        mine = Some(x.clone());
    });
    mine
}

/// Keeps how it was, for what has to be remembered through a restart.
pub fn remember(d: &mut Diary, c: &Chore) {
    change(d, &c.id, |x| x.seen.clone_from(&c.seen));
}

/// Seconds until the next one. None when nothing is marked.
pub fn left(d: &Diary, now: Moment) -> Option<i64> {
    all(d).iter().filter(|c| c.on && !c.beyond() && (c.next.is_some() || !c.waits())).map(|c| c.next.map_or(0, |at| (at.seconds() - now.seconds()).max(0))).min()
}

/// Called once, when the one that does them opens: what was being done when it closed. Nobody knows how far that went, so it is not done
/// again by itself, and is told for the person to decide. Looking again, telling something again or saying a reminder again harms nobody.
/// `alone`: nobody else does tasks in this computer. Only when nobody is doing one now: the caller knows.
pub fn wake(d: &mut Diary, now: Moment, alone: bool) -> Vec<String> {
    let mut told = Vec::new();
    for mut c in all(d) {
        let Some(at) = c.began.filter(|_| orphan(&c, now, alone)) else { continue };
        c.began = None;
        c.raw.put("By", Json::Null);
        if !c.eye.is_empty() && c.pending.is_none() {
            c.next = Some(now);
        } else if (c.eye.is_empty() || c.waits()) && (c.todo().is_empty() || reminder(c.todo()).is_some() || !c.redone && harmless(c.todo())) {
            (c.redone, c.on, c.next) = (true, true, Some(now));
        } else {
            (c.redone, c.pending, c.missed) = (false, None, Some(at));
            c.result = t("Parou no meio: o programa fechou");
            told.push(tr!("Parei no meio de “{}” {}, porque o programa fechou. Veja como ficou. Para fazer de novo, diga: faz a tarefa {}.", lower(&c.text), when(at, now), lower(&c.text)));
        }
        change(d, &c.id.clone(), |x| *x = c);
    }
    for says in &told {
        d.heard(false, says, now, &How { apart: true, ..How::default() });
    }
    told
}

/// It was begun a while ago, by one like this.
fn orphan(c: &Chore, now: Moment, alone: bool) -> bool {
    !c.beyond() && (alone || said(&c.raw, "By") == MINE) && c.began.is_some_and(|at| (now.seconds() - at.seconds()).abs() >= 60)
}

/// Whether there is anything for [`wake`].
pub fn cut(d: &Diary, now: Moment, alone: bool) -> bool {
    all(d).iter().any(|c| orphan(c, now, alone))
}

/// Doing it twice changes nothing: it only looks and tells. `Midst.Harmless`.
fn harmless(text: &str) -> bool {
    let turned = if en() { english::turn(text) } else { None };
    let p = plain(turned.as_deref().unwrap_or(text)).trim().to_owned();
    rx!(r"^(?:me (?:diz|diga|fala|fale|conta|conte|mostra|mostre|traz|traga|resum\w+)|resum[aei]\w*|pesquis\w+|busc\w+|busque|procur\w+|verifi\w+|confer\w+|ve|veja|olh[ae]|qual|quais|quanto|quantos|quantas|como|previsao|clima|tempo|cotacao|noticias)\b").hit(&p)
        && !HARMS.hit(&p)
}

static HARMS: LazyLock<Rx> = LazyLock::new(|| Rx::new(r"\b(?:envi\w*|mand\w*|apag\w*|exclu\w*|remov\w*|delet\w*|compr\w*|pag(?:a|ar|ue|o)|assin\w*|salv\w*|cri(?:a|ar|e)|escrev\w*|anot\w*|marc\w*|agend\w*|reserv\w*|mov(?:e|er|a)|organiz\w*|lig(?:a|ar|ue)|deslig\w*|abr\w+|fech\w*|toc(?:a|ar)|toque|post\w*|public\w*|respond\w*|preench\w*|coloc\w*|bot(?:a|e)|poe|baix\w*|atualiz\w*|instal\w*|roda|rode|execut\w*|encaminh\w*|repass\w*|reinici\w*|desinstal\w*|renome\w*|cancel\w*|compartilh\w*|limp(?:a|e|ar)|imprim\w*|(?:des)?ativ(?:a|e|ar)|(?:des)?conect\w*|copi(?:a|e|ar)|col(?:a|e|ar)|troc\w*|mud(?:a|e|ar)|alter(?:a|e|ar)|aplic(?:a|ar)|aplique|confirm\w*|aceit(?:a|e|ar)|recus\w*|cli(?:ca|car|que)|apert(?:a|e|ar)|inscrev\w*|cadastr\w*|transf\w*|convert\w*|grav(?:a|e|ar)|edit(?:a|e|ar)|corrig\w*|corrij\w*|inici(?:a|e|ar)|aument\w*|diminu\w*|vend(?:a|e|er)|doa|doe|doar|jog(?:a|ar|ue)|pint(?:a|e|ar)|desenh\w*)\b"));

#[cfg(test)]
mod tests {
    use super::*;
    use crate::lang::within;

    fn day(h: i64, m: i64) -> Moment {
        Moment::new(2026, 12, 30, h, m).expect("a day")
    }

    fn acts(s: &str) -> bool {
        plain(s).starts_with("abre ")
    }

    fn says(d: &mut Diary, what: &str, now: Moment) -> String {
        let able = Able { acts: &acts, lacks: &|_, _| None, battery: &|| true, mail: &|| true };
        match answer(what, d, now, &able) {
            Some(Reply::Says(says)) => says,
            Some(Reply::Asks(data, ask)) => format!("? {ask}\n{}", agreed(d, &data, now)),
            None => "nada".to_owned(),
        }
    }

    fn world(does: &dyn Fn(&str) -> Did, run: impl FnOnce(&World)) {
        run(&World { bid: &|_| Ok(Decimal::new(612, 2)), page: &|_| Ok("Fone de ouvido Lua Torta, de volta ao estoque às 10:20".to_owned()), mail: &|_, _| Err(String::new()), acts: &acts, does });
    }

    /// What works on the screen alone is only kept after the yes, and says what it will not do.
    #[test]
    fn the_screen_waits_for_a_yes() {
        let mut d = Diary::default();
        let got = says(&mut d, "amanhã às 8h abre o YouTube", day(10, 0));
        assert!(got.starts_with("? Posso fazer isto sozinho") && got.contains("• Abre o YouTube, uma vez, amanhã às 8:00") && got.contains("eu não faço sozinho") && got.contains("Combinado, uma vez só: amanhã às 8:00"), "{got}");
        assert_eq!(waiting(&d), 1);
        // The yes came after the hour.
        let able = Able { acts: &acts, lacks: &|_, _| None, battery: &|| true, mail: &|| true };
        let Some(Reply::Asks(data, _)) = answer("às 11h abre o Spotify", &mut d, day(10, 0), &able) else { panic!("no question") };
        assert!(agreed(&mut d, &data, day(11, 1)).starts_with("Esse horário já passou") && waiting(&d) == 1);
        // A reminder touches nothing, and is kept at once.
        assert_eq!(says(&mut d, "todo dia às 8h me lembra de alongar", day(10, 0)), "Combinado: todo dia às 8:00. A próxima é amanhã às 8:00.");
        assert_eq!(answer("todo dia às 8h resume as notícias", &mut d, day(10, 0), &Able { acts: &acts, lacks: &|s, _| Some(format!("falta {s}")), battery: &|| true, mail: &|| true }).map(|r| matches!(r, Reply::Says(s) if s == "falta resume as notícias")), Some(true));
        assert!(says(&mut d, "todo dia às 8h me diz o tempo", day(10, 0)).starts_with("De qual cidade?"));
    }

    #[test]
    fn one_is_changed_and_done_now() {
        let mut d = Diary::default();
        let now = day(10, 0);
        says(&mut d, "toda segunda às 9h me lembra de pagar o aluguel", now);
        assert_eq!(says(&mut d, "muda a tarefa aluguel para as 14h30", now), "Mudei: me lembra de pagar o aluguel, toda segunda às 14:30. A próxima é segunda às 14:30.");
        assert!(says(&mut d, "muda a tarefa aluguel para as 7h30", now).contains("toda segunda às 7:30"));
        says(&mut d, "amanhã às 8h abre o YouTube", now);
        assert!(says(&mut d, "muda a tarefa youtube para as 9h", now).contains("uma vez, amanhã às 9:00"));
        assert!(says(&mut d, "muda a tarefa youtube para sexta às 10h", now).contains("uma vez, sexta às 10:00"));
        assert!(says(&mut d, "apaga a tarefa youtube", now).starts_with("Apaguei"));
        assert!(schedule("pesquisa hotéis para o fim de semana", now).is_none() && schedule("responde em 3 dias úteis", now).is_none());
        assert!(says(&mut d, "muda a tarefa do aluguel para todo dia 5 às 10h", now).contains("todo dia 5 às 10:00"));
        assert!(says(&mut d, "muda a tarefa aluguel", now).starts_with("Para quando?"));
        assert_eq!(says(&mut d, "muda a tarefa zebra para as 9h", now), "Não tenho essa tarefa.");
        says(&mut d, "a cada 2 horas me lembra de levantar", now);
        assert!(says(&mut d, "muda a tarefa levantar para as 9h", now).starts_with("Essa tarefa se repete no mesmo dia"));
        assert!(says(&mut d, "muda a tarefa levantar para a cada 3 horas", now).contains("a cada 3 horas"));
        assert_eq!(says(&mut d, "faz a tarefa aluguel agora", now), "Já vou fazer: me lembra de pagar o aluguel.");
        let (l, _) = due(&mut d, now, 0);
        assert_eq!(l.iter().map(|c| c.text.as_str()).collect::<Vec<_>>(), ["Me lembra de pagar o aluguel"]);
        assert!(listed(&d, now).contains("todo dia 5 às 10:00"));
        says(&mut d, "pausa a tarefa aluguel", now);
        assert!(says(&mut d, "faz a tarefa aluguel", now).starts_with("Essa tarefa está parada"));
        assert!(says(&mut d, "a cada 5 anos eu viajo", now) == "nada");
    }

    /// The computer was off: the reminder is said with its hour, and what would act is told and not done.
    #[test]
    fn what_was_missed_is_told_and_not_done_late() {
        let (mut d, now) = (Diary::default(), day(10, 0));
        says(&mut d, "todo dia às 11h me lembra de alongar", now);
        says(&mut d, "todo dia às 11h abre o YouTube", now);
        let late = day(20, 0);
        let (l, told) = due(&mut d, late, 0);
        assert_eq!(told, ["Não fiz “abre o YouTube” hoje às 11:00: o computador ou os avisos estavam desligados. A próxima é amanhã às 11:00. Para fazer agora, diga: faz a tarefa abre o YouTube."]);
        assert!(listed(&d, late).contains("Abre o YouTube, todo dia às 11:00. Não fiz hoje às 11:00"), "{}", listed(&d, late));
        world(&|_| panic!("a reminder does nothing"), |w| {
            let mut c = l[0].clone();
            assert_eq!(c.run(late, false, w).as_deref(), Some("Alongar. Era hoje às 11:00."));
            c.settle(&mut d);
        });
        assert!(due(&mut d, late, 0).0.is_empty() && left(&d, late) == Some(15 * 3600));
        assert_eq!(says(&mut d, "faz a tarefa abre o YouTube", late), "Já vou fazer: abre o YouTube.");
        assert_eq!(due(&mut d, late, 0).0.len(), 1);
    }

    /// A little late it is still done; a game, or the internet, puts it off.
    #[test]
    fn it_waits_and_it_gives_up() {
        let (mut d, now) = (Diary::default(), day(10, 0));
        says(&mut d, "todo dia às 11h abre o YouTube", now);
        let mut at = day(11, 30);
        world(&|_| Did::Acted("O YouTube abriu.".to_owned()), |w| {
            for turn in 0..3 {
                let mut c = due(&mut d, at, 0).0.pop().expect("its time");
                let told = c.run(at, turn < 2, w);
                c.settle(&mut d);
                match turn {
                    0 => assert_eq!(told.as_deref(), Some("Está na hora de “abre o YouTube”. Faço quando o jogo fechar.")),
                    1 => assert!(told.is_none() && left(&d, at) == Some(600)),
                    _ => assert_eq!(told.as_deref(), Some("Fiz “abre o YouTube”: O YouTube abriu.")),
                }
                at = at.plus(600);
            }
        });
        assert_eq!(all(&d)[0].next, Some(day(11, 0).plus(86_400)));
        // Three failures in a row, and it stops.
        world(&|_| Did::Broke("não achei".to_owned()), |w| {
            let mut told = None;
            for days in 1..=3 {
                let at = day(11, 0).plus(days * 86_400);
                let mut c = due(&mut d, at, 0).0.pop().expect("its time");
                told = c.run(at, false, w);
                c.settle(&mut d);
            }
            assert_eq!(told.as_deref(), Some("Pausei a tarefa “abre o YouTube” depois de 3 tentativas: não achei"));
        });
        assert_eq!((waiting(&d), all(&d)[0].state(now)), (0, "Parada".to_owned()));
        // The internet never came back: after three hours it says so, and the next day is kept.
        let mut d = Diary::default();
        says(&mut d, "todo dia às 11h me diz o tempo em Recife", now);
        world(&|_| Did::Later("Sem internet.".to_owned()), |w| {
            let (mut at, mut told) = (day(11, 0), Vec::new());
            while told.is_empty() {
                let mut c = due(&mut d, at, 0).0.pop().expect("its time");
                told.extend(c.run(at, false, w));
                c.settle(&mut d);
                at = at.plus(600);
            }
            assert_eq!((told, at), (vec!["Desisti de “me diz o tempo em Recife” desta vez: sem internet.".to_owned()], day(14, 10)));
        });
        assert_eq!(left(&d, day(14, 10)), Some(20 * 3600 + 50 * 60));
    }

    /// What was in the middle when it closed is told; what only looks is done again, once.
    #[test]
    fn what_was_cut_is_told() {
        let (mut d, now) = (Diary::default(), day(10, 0));
        for what in ["todo dia às 11h abre o YouTube", "todo dia às 11h me diz o tempo em Recife", "todo dia às 11h me lembra de alongar"] {
            says(&mut d, what, now);
        }
        assert_eq!(due(&mut d, day(11, 0), 0).0.len(), 3);
        assert!(!cut(&d, day(11, 0), false) && cut(&d, day(11, 2), false));
        let told = wake(&mut d, day(11, 2), false);
        assert_eq!(told.len(), 1);
        assert!(told[0].starts_with("Parei no meio de “abre o YouTube” hoje às 11:00"), "{told:?}");
        assert_eq!(due(&mut d, day(11, 2), 0).0.len(), 2);
        // Of another program, and only that one knows.
        let mut other = Diary::read(r#"{"Chores":[{"Id":"0a","Text":"Abre o YouTube","On":true,"Days":127,"Began":"2026-12-30 08:00:00","Next":"2026-12-31 08:00:00","Extra":7}]}"#).expect("a diary");
        assert!(!cut(&other, now, false) && cut(&other, now, true));
        // What this does not know is kept as it came.
        says(&mut other, "pausa a tarefa youtube", now);
        assert!(other.write().contains("\"Extra\":7") && other.write().contains("\"On\":false"));
    }

    #[test]
    fn a_coin_and_a_page_are_watched() {
        let (mut d, now) = (Diary::default(), day(10, 0));
        assert!(says(&mut d, "me avisa quando o dólar passar de 6", now).starts_with("Fico de olho a cada 15 minutos"));
        assert!(says(&mut d, "me avisa quando a página loja.exemplo.com mudar", now).starts_with("Fico de olho a cada 30 minutos"));
        world(&|_| Did::Broke(String::new()), |w| {
            let mut told = Vec::new();
            for mut c in due(&mut d, now.plus(5), 0).0 {
                told.extend(c.run(now.plus(5), false, w));
                c.settle(&mut d);
            }
            assert_eq!(told, ["O dólar chegou a R$ 6,12. Você pediu para avisar em R$ 6,00."]);
        });
        // Found, and done; the page goes on, and only the hour in it changed.
        assert_eq!(waiting(&d), 1);
        let later = now.plus(1805);
        let mut c = due(&mut d, later, 0).0.pop().expect("the page");
        let page = |text: &'static str| World { bid: &|_| Err(String::new()), page: Box::leak(Box::new(move |_: &str| Ok(text.to_owned()))), mail: &|_, _| Err(String::new()), acts: &acts, does: &|_| Did::Broke(String::new()) };
        assert_eq!(c.run(later, false, &page("Fone de ouvido Lua Torta, de volta ao estoque às 10:50")), None);
        assert_eq!(c.run(later, false, &page("Fone de ouvido Lua Torta, esgotado")).as_deref(), Some("A página loja.exemplo.com mudou desde a última vez que olhei."));
        // The eyes of the program with the window are not taken here.
        let mut other = Diary::read(r#"{"Chores":[{"Id":"0b","Text":"Quando eu chegar em casa me lembra do lixo","On":true,"Eye":"place|casa"}]}"#).expect("a diary");
        assert!(due(&mut other, now, 0).0.is_empty() && left(&other, now).is_none() && waiting(&other) == 0);
    }

    /// It is taken when it happens, done once, and a game in the way puts it off without forgetting it.
    #[test]
    fn what_waits_for_something_is_done_when_it_happens() {
        let (mut d, now) = (Diary::default(), day(10, 0));
        assert_eq!(says(&mut d, "quando o jogo fechar me lembra de comer", now), "Combinado. Quando o jogo fechar, lembro você: comer. Uma vez só.");
        assert_eq!(says(&mut d, "me avisa sempre que a bateria chegar a 20%", now), "Combinado. Quando a bateria chegar a 20%, aviso você.");
        let got = says(&mut d, "quando eu abrir o Discord, abre o YouTube", now);
        assert!(got.starts_with("? Posso fazer isto sozinho") && got.contains("• Quando eu abrir o Discord, abre o YouTube\n") && got.contains("Combinado. Assim que acontecer, eu faço: abre o YouTube. Para parar, diga"), "{got}");
        assert_eq!(says(&mut d, "quando o jogo fechar eu vou dormir", now), "nada");
        assert!(says(&mut d, "quando eu chegar em casa me lembra do lixo", now).starts_with("Ficar de olho nisso eu ainda não faço"));
        assert_eq!((watched(&d).len(), waiting(&d), left(&d, now)), (3, 3, None));
        assert!(due(&mut d, now.plus(9 * 86_400), 0).0.is_empty() && says(&mut d, "faz a tarefa comer", now).starts_with("Essa tarefa só acontece quando o jogo fechar"));
        let find = |d: &Diary, what: &str| all(d).into_iter().find(|c| c.eye.starts_with(what)).expect("the task");
        world(&|_| Did::Acted("Abriu.".to_owned()), |w| {
            let it = find(&d, "game");
            let mut c = happened(&mut d, &it, "O jogo fechou", now).expect("taken");
            assert!(happened(&mut d, &c, "O jogo fechou", now).is_none());
            assert_eq!(c.run(now, false, w).as_deref(), Some("Comer."));
            c.settle(&mut d);
            assert!(!find(&d, "game").on);
            let it = find(&d, "power");
            let mut c = happened(&mut d, &it, "Bateria em 20%", now).expect("taken");
            assert_eq!(c.run(now, false, w).as_deref(), Some("Bateria em 20%"));
            c.settle(&mut d);
            assert!(find(&d, "power").on && find(&d, "power").pending.is_none());
            let it = find(&d, "app");
            let mut c = happened(&mut d, &it, "Discord abriu", now).expect("taken");
            assert!(c.run(now, true, w).is_some_and(|s| s.starts_with("Está na hora de “abre o YouTube”")));
            c.settle(&mut d);
            assert!(watched(&d).iter().all(|c| c.next.is_none() || c.eye.starts_with("app")) && left(&d, now) == Some(600));
            let later = now.plus(600);
            let mut c = due(&mut d, later, 0).0.pop().expect("put off");
            assert_eq!(c.run(later, false, w).as_deref(), Some("Fiz “abre o YouTube”: Abriu."));
            c.settle(&mut d);
            assert_eq!((left(&d, later), watched(&d).len()), (None, 2));
        });
        // Without a battery it would never happen.
        let none = Able { acts: &acts, lacks: &|_, _| None, battery: &|| false, mail: &|| false };
        assert!(matches!(answer("me avisa quando a bateria encher", &mut d, now, &none), Some(Reply::Says(s)) if s.starts_with("Este computador não tem bateria")));
        // One after another.
        says(&mut d, "todo dia às 11h me lembra de alongar", now);
        assert_eq!(says(&mut d, "quando a tarefa de alongar terminar, me lembra da água", now), "Combinado. Quando terminar a tarefa “Me lembra de alongar”, lembro você: água. Uma vez só.");
    }

    #[test]
    fn in_english() {
        within(true, || {
            let (mut d, now) = (Diary::default(), day(10, 0));
            let mut ask = |what: &str| says(&mut d, english::turn(what).as_deref().unwrap_or(what), now);
            assert!(ask("every day at 8 am remind me to stretch").starts_with("All set: every day at 8:00"));
            assert!(ask("every monday at 9 am remind me to pay the rent").contains("every Monday at 9:00"));
            for what in ["tomorrow at 8 am open YouTube", "open YouTube tomorrow at 8 am"] {
                let got = ask(what);
                assert!(got.starts_with("? Can I do this by myself") && got.contains("once, tomorrow at 8:00") && got.contains("open YouTube") | got.contains("Open YouTube"), "{what}: {got}");
            }
            assert!(ask("my tasks").starts_with("Your tasks:"));
            assert!(ask("change the task stretch to 7 am").contains("7:00"));
            assert!(ask("do the task stretch now").contains("stretch"));
            assert!(ask("pause the task stretch").contains("stretch"));
            assert!(ask("delete the task rent").contains("rent"));
        });
    }
}
