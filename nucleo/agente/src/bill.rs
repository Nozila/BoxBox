//! How much was asked of each AI, how much they said it took, and who is resting: Bill of src/Bill.cs, in the same file. What was
//! asked is never kept here, only how much; and what a service did not say is counted as not said, never as zero.
use crate::crossed::spoken;
use crate::json::Json;
use crate::quota::Limit;

const DAY: i64 = 86_400;
/// How many days are kept.
const KEEP: i64 = 90;

/// What one answer took, as the service wrote it.
#[derive(Debug, Clone, Copy, Default, PartialEq)]
pub struct Usage {
    pub read: Option<u64>,
    pub wrote: Option<u64>,
    /// In dollars, when the service says it.
    pub cost: Option<f64>,
}

impl Usage {
    /// In the form of Google or in the one of OpenAI.
    pub fn read(maker: &str, said: Option<&Json>) -> Usage {
        let of = |names: &[&str]| {
            let l: Vec<u64> = names.iter().filter_map(|n| said?.get(n)?.number()).filter(|n| (0.0..1e15).contains(n)).map(|n| n as u64).collect();
            (!l.is_empty()).then(|| l.iter().sum())
        };
        let cost = said.and_then(|u| u.get("cost")).and_then(Json::number).filter(|c| maker == "openrouter" && *c >= 0.0);
        Usage {
            read: of(&["total_input_tokens", "total_tool_use_tokens", "prompt_tokens"]),
            wrote: of(&["total_output_tokens", "total_thought_tokens", "completion_tokens"]),
            cost,
        }
    }

    fn all(&self) -> u64 {
        self.read.unwrap_or(0) + self.wrote.unwrap_or(0)
    }
}

/// What one model did in one day.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Used {
    pub day: String,
    pub maker: String,
    pub model: Option<String>,
    pub calls: u64,
    pub fails: u64,
    /// The code of the last refusal.
    pub last: i32,
    pub read: u64,
    /// Of those, the ones it had read before and did not read again.
    pub kept: u64,
    pub wrote: u64,
    pub ms: u64,
    pub cost: f64,
    /// Answers of who did not say how many tokens.
    pub blind: u64,
    /// The most tokens in one minute.
    pub peak: u64,
}

/// Who is resting, until when and why.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Rest {
    pub key: String,
    pub until: i64,
    pub why: String,
    pub times: u32,
}

#[derive(Debug, Clone, PartialEq, Eq)]
struct Tick {
    at: i64,
    maker: String,
    model: Option<String>,
    tokens: u64,
}

#[derive(Debug, Clone, Default, PartialEq)]
pub struct Bill {
    pub list: Vec<Used>,
    pub rests: Vec<Rest>,
    ticks: Vec<Tick>,
    /// The limits that each model told, with who told them.
    pub told: Vec<(String, Option<String>, Limit)>,
    /// Requests a day to services of the internet, 0 for no limit.
    pub most: u64,
}

/// "2026-12-29 15:00:00".
pub fn stamp(t: i64) -> String {
    let ((y, m, d), s) = (crate::clock::Moment::since(t).date(), t.rem_euclid(DAY));
    format!("{y:04}-{m:02}-{d:02} {:02}:{:02}:{:02}", s / 3600, s % 3600 / 60, s % 60)
}

pub fn time(s: &str) -> Option<i64> {
    let good = s.len() == 19 && s.is_ascii();
    let of = |from: usize, to: usize| s.get(from..to)?.parse::<i64>().ok();
    let day = if good { crate::clock::Moment::new(of(0, 4)?, of(5, 7)?, of(8, 10)?, of(11, 13)?, of(14, 16)?)? } else { return None };
    Some(day.seconds() + of(17, 19)?)
}

fn text(j: &Json, name: &str) -> Option<String> {
    Some(j.text(name)).filter(|s| !s.is_empty())
}

fn number(j: &Json, name: &str) -> f64 {
    j.get(name).and_then(Json::number).unwrap_or(0.0)
}

fn many(j: &Json, name: &str) -> u64 {
    number(j, name).max(0.0) as u64
}

fn of(s: Option<&str>) -> Json {
    s.map_or(Json::Null, |s| Json::Text(s.to_owned()))
}

fn map(l: Vec<(&str, Json)>) -> Json {
    Json::Map(l.into_iter().map(|(n, v)| (n.to_owned(), v)).collect())
}

fn n(v: u64) -> Json {
    Json::Number(v as f64)
}

/// The automatic order of Gemini is all of its models that think.
fn fits(maker: &str, model: Option<&str>, a: &str, b: Option<&str>) -> bool {
    a == maker && (model == b || model.is_none() && !b.is_some_and(|b| b.contains("-tts") || b.contains("-image") || b.contains("banana")))
}

impl Bill {
    /// None when it is not one, and then the file is left as it is.
    pub fn load(text_: &str) -> Option<Bill> {
        let all = Json::read(text_.trim_start_matches('\u{feff}'))?;
        let list = |name: &str| all.get(name).map(Json::list).unwrap_or_default().iter();
        let used = |j: &Json| {
            Some(Used {
                day: text(j, "Day")?,
                maker: text(j, "Maker")?,
                model: text(j, "Model"),
                calls: many(j, "Calls"),
                fails: many(j, "Fails"),
                last: number(j, "Last") as i32,
                read: many(j, "In"),
                kept: many(j, "Kept"),
                wrote: many(j, "Out"),
                ms: many(j, "Ms"),
                cost: number(j, "Cost").max(0.0),
                blind: many(j, "Blind"),
                peak: many(j, "Peak"),
            })
        };
        let rest = |j: &Json| Some(Rest { key: text(j, "Key")?, until: time(&j.text("Until"))?, why: j.text("Why"), times: number(j, "Times").max(0.0) as u32 });
        let tick = |j: &Json| Some(Tick { at: time(&j.text("At"))?, maker: text(j, "Maker")?, model: text(j, "Model"), tokens: many(j, "Tokens") });
        let told = |j: &Json| {
            let whole = |name: &str| j.get(name).and_then(Json::number).map_or(-1, |v| v as i64);
            let limit = Limit { kind: text(j, "Kind")?, per: text(j, "Per"), most: whole("Most"), left: whole("Left"), until: time(&j.text("Until")), at: time(&j.text("At"))? };
            Some((text(j, "Maker")?, text(j, "Model"), limit))
        };
        matches!(all, Json::Map(_)).then(|| Bill {
            list: list("List").filter_map(used).collect(),
            rests: list("Rests").filter_map(rest).collect(),
            ticks: list("Ticks").filter_map(tick).collect(),
            told: list("Told").filter_map(told).collect(),
            most: many(&all, "Most"),
        })
    }

    pub fn save(&self) -> String {
        let when = |t: Option<i64>| of(t.map(stamp).as_deref());
        let whole = |v: i64| Json::Number(v as f64);
        let used = |u: &Used| {
            map(vec![
                ("Day", of(Some(&u.day))),
                ("Maker", of(Some(&u.maker))),
                ("Model", of(u.model.as_deref())),
                ("Calls", n(u.calls)),
                ("Fails", n(u.fails)),
                ("Last", whole(i64::from(u.last))),
                ("In", n(u.read)),
                ("Kept", n(u.kept)),
                ("Out", n(u.wrote)),
                ("Ms", n(u.ms)),
                ("Cost", Json::Number(u.cost)),
                ("Blind", n(u.blind)),
                ("Peak", n(u.peak)),
            ])
        };
        let rest = |r: &Rest| map(vec![("Key", of(Some(&r.key))), ("Until", when(Some(r.until))), ("Why", of(Some(&r.why))), ("Times", n(u64::from(r.times)))]);
        let tick = |t: &Tick| map(vec![("At", when(Some(t.at))), ("Maker", of(Some(&t.maker))), ("Model", of(t.model.as_deref())), ("Tokens", n(t.tokens))]);
        let told = |(maker, model, q): &(String, Option<String>, Limit)| {
            map(vec![
                ("Maker", of(Some(maker))),
                ("Model", of(model.as_deref())),
                ("Kind", of(Some(&q.kind))),
                ("Per", of(q.per.as_deref())),
                ("Most", whole(q.most)),
                ("Left", whole(q.left)),
                ("Until", when(q.until)),
                ("At", when(Some(q.at))),
            ])
        };
        map(vec![
            ("List", Json::List(self.list.iter().map(used).collect())),
            ("Rests", Json::List(self.rests.iter().map(rest).collect())),
            ("Ticks", Json::List(self.ticks.iter().map(tick).collect())),
            ("Told", Json::List(self.told.iter().map(told).collect())),
            ("Most", n(self.most)),
        ])
        .write()
    }

    /// What is too old to be worth anything goes away.
    pub fn sweep(&mut self, now: i64) {
        let old = stamp(now - KEEP * DAY);
        self.list.retain(|u| u.day.as_str() >= &old[..10]);
        self.ticks.retain(|t| (now - t.at).abs() < 60);
        self.rests.retain(|r| now - r.until <= DAY);
        self.told.retain(|(_, _, q)| now - q.at <= 2 * DAY);
    }

    fn entry(&mut self, maker: &str, model: Option<&str>, told: &[Limit], now: i64) -> &mut Used {
        for q in told {
            self.told.retain(|(a, b, x)| !(a == maker && b.as_deref() == model && x.kind == q.kind && x.per == q.per));
            self.told.push((maker.to_owned(), model.map(str::to_owned), q.clone()));
        }
        let day = stamp(now)[..10].to_owned();
        let at = self.list.iter().position(|u| u.day == day && u.maker == maker && u.model.as_deref() == model).unwrap_or_else(|| {
            self.list.push(Used { day, maker: maker.to_owned(), model: model.map(str::to_owned), ..Used::default() });
            self.list.len() - 1
        });
        &mut self.list[at]
    }

    pub fn add(&mut self, maker: &str, model: Option<&str>, usage: &Usage, ms: u64, told: &[Limit], now: i64) {
        let all = usage.all();
        if all > 0 {
            self.ticks.push(Tick { at: now, maker: maker.to_owned(), model: model.map(str::to_owned), tokens: all });
        }
        let minute = self.minute(maker, model, now);
        let u = self.entry(maker, model, told, now);
        u.calls += 1;
        u.read += usage.read.unwrap_or(0);
        u.wrote += usage.wrote.unwrap_or(0);
        u.ms += ms;
        u.cost += usage.cost.unwrap_or(0.0);
        u.blind += u64::from(all == 0);
        u.peak = u.peak.max(minute);
    }

    pub fn fail(&mut self, maker: &str, model: Option<&str>, code: i32, told: &[Limit], now: i64) {
        let u = self.entry(maker, model, told, now);
        u.fails += 1;
        u.last = code;
    }

    /// Tokens in the last sixty seconds.
    pub fn minute(&self, maker: &str, model: Option<&str>, now: i64) -> u64 {
        self.ticks.iter().filter(|t| fits(maker, model, &t.maker, t.model.as_deref()) && (now - t.at).abs() < 60).map(|t| t.tokens).sum()
    }

    fn sum<'a>(l: impl Iterator<Item = &'a Used>) -> Used {
        l.fold(Used::default(), |mut s, u| {
            s.calls += u.calls;
            s.fails += u.fails;
            s.read += u.read;
            s.kept += u.kept;
            s.wrote += u.wrote;
            s.ms += u.ms;
            s.cost += u.cost;
            s.blind += u.blind;
            s.peak = s.peak.max(u.peak);
            s
        })
    }

    pub fn day(&self, maker: &str, model: Option<&str>, now: i64) -> Used {
        let day = &stamp(now)[..10];
        Bill::sum(self.list.iter().filter(|u| u.day == day && fits(maker, model, &u.maker, u.model.as_deref())))
    }

    /// Everything that was asked today of services of the internet.
    pub fn out(&self, local: impl Fn(&str) -> bool, now: i64) -> u64 {
        let day = &stamp(now)[..10];
        self.list.iter().filter(|u| u.day == day && u.maker != "regras" && !local(&u.maker)).map(|u| u.calls).sum()
    }

    /// What the service said of its limits that is still worth something.
    pub fn limits(&self, maker: &str, model: Option<&str>, now: i64) -> Vec<&Limit> {
        let fresh = |q: &Limit| q.until.map_or(now - q.at < 3600, |t| t > now);
        self.told.iter().filter(|(a, b, q)| fits(maker, model, a, b.as_deref()) && fresh(q)).map(|(_, _, q)| q).collect()
    }

    /// Resting right now.
    pub fn resting(&self, key: &str, now: i64) -> Option<&Rest> {
        self.rests.iter().find(|r| r.key == key && r.until > now)
    }
}

/// "12 consultas, 8400 tokens". What nobody reported is said, and never shown as zero.
pub fn tell(u: &Used) -> String {
    if u.calls + u.fails == 0 {
        return "nenhuma consulta".to_owned();
    }
    let one = |n: u64, one: &str, more: &str| format!("{n} {}", if n == 1 { one } else { more });
    let mut l = vec![one(u.calls, "consulta", "consultas")];
    let all = u.read + u.wrote;
    l.push(match (all, u.blind) {
        (0, _) => "tokens não informados".to_owned(),
        (n, 0) => format!("{n} tokens"),
        (n, b) => format!("{n} tokens, e {} sem informar", one(b, "resposta", "respostas")),
    });
    l.push(if u.cost > 0.0 { format!("US$ {:.4}", u.cost).replace('.', if spoken() { "." } else { "," }) } else { "custo não informado".to_owned() });
    if u.fails > 0 {
        l.push(one(u.fails, "falha", "falhas"));
    }
    l.join(", ")
}

#[cfg(test)]
mod tests {
    use super::*;

    const NOW: i64 = 1_798_556_400;

    #[test]
    fn it_goes_to_the_file_and_comes_back() {
        assert_eq!((stamp(NOW).as_str(), time(&stamp(NOW + 7)), time("ontem"), time("")), ("2026-12-29 15:00:00", Some(NOW + 7), None, None));
        let mut b = Bill { most: 7, ..Bill::default() };
        let limit = Limit { kind: "tokens".into(), per: None, most: 6000, left: -1, until: Some(NOW + 9), at: NOW };
        b.add("groq", Some("a"), &Usage { read: Some(1000), wrote: Some(50), cost: None }, 300, &[limit], NOW);
        b.fail("gemini", None, -13, &[], NOW);
        b.rests.push(Rest { key: "groq/a".into(), until: NOW + 60, why: "minute".into(), times: 2 });
        assert_eq!(Bill::load(&b.save()), Some(b.clone()));
        assert_eq!((Bill::load("{quebrado"), Bill::load("[]"), Bill::load("{}")), (None, None, Some(Bill::default())));
        // Three days later only the count is left.
        b.sweep(NOW + 3 * DAY);
        assert!(b.rests.is_empty() && b.told.is_empty() && b.ticks.is_empty() && b.list.len() == 2);
    }

    #[test]
    fn what_was_not_said_is_not_a_zero() {
        let mut b = Bill::default();
        let said = Json::read(r#"{"prompt_tokens":1000,"completion_tokens":50,"cost":0.5}"#);
        assert_eq!(Usage::read("openai", said.as_ref()), Usage { read: Some(1000), wrote: Some(50), cost: None });
        assert_eq!((Usage::read("openrouter", said.as_ref()).cost, Usage::read("x", None)), (Some(0.5), Usage::default()));
        for _ in 0..2 {
            b.add("groq", Some("a"), &Usage::read("groq", said.as_ref()), 10, &[], NOW);
        }
        let u = b.day("groq", Some("a"), NOW);
        assert_eq!((u.read, u.wrote, u.peak, b.minute("groq", Some("a"), NOW), b.minute("groq", Some("a"), NOW + 61)), (2000, 100, 2100, 2100, 0));
        assert_eq!((b.day("groq", Some("a"), NOW + DAY).calls, b.out(|m| m == "groq", NOW), b.out(|_| false, NOW)), (0, 0, 2));
        b.add("other", Some("b"), &Usage::default(), 10, &[], NOW);
        assert_eq!(tell(&b.day("other", Some("b"), NOW)), "1 consulta, tokens não informados, custo não informado");
        assert!(tell(&u).starts_with("2 consultas, 2100 tokens, custo não informado"));
    }
}
