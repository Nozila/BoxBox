//! What a service of AI says of its limits and why it refused, each in its own way: Quota of src/Relief.cs. What it did not say
//! stays not said, and nothing of what it wrote is shown to the person: a refusal can repeat the key in it.
use crate::clock::Moment;
use crate::json::Json;
use crate::rx::{group, rx};

const DAY: i64 = 86_400;

/// A limit exactly as the service told it. The numbers are -1 when it did not say.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Limit {
    /// "requests" or "tokens".
    pub kind: String,
    /// "minute" or "day", when it says which.
    pub per: Option<String>,
    pub most: i64,
    pub left: i64,
    /// On the clock of the person, in seconds.
    pub until: Option<i64>,
    pub at: i64,
}

/// Now, on the clock of the person and on the one of the world, in seconds since 1970.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Now {
    pub here: i64,
    pub utc: i64,
}

/// Why there is no answer. Above zero it is the number of the service; 0 is no connection, -1 no key, -2 an answer that makes no
/// sense, -3 too slow, -4 a wrong address, -5 no model, -6 the limit of the person for the day, -7 a game that is open, -9 stopped,
/// -10 too long for it, -11 the ceiling of the person, -12 nobody may get the picture, -13 a model that the account may not use, -14
/// a request that the rules of the service refuse.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Fail {
    pub code: i32,
    /// Seconds until it takes requests again, 0 when it did not say.
    pub pause: i64,
    /// The limit is of the day, or of the credit.
    pub daily: bool,
    pub told: Vec<Limit>,
    /// Which model it was, when the service chose it, and of whom.
    pub which: Option<String>,
    pub who: Option<String>,
}

impl Fail {
    pub fn new(code: i32) -> Fail {
        Fail { code, ..Fail::default() }
    }

    pub fn why(&self) -> &'static str {
        match self.code {
            -7 => "game",
            -6 | -11 => "cap",
            -3 => "slow",
            -10 => "full",
            402 => "day",
            429 if self.daily => "day",
            429 => "minute",
            401 | 403 => "key",
            404 => "gone",
            -13 => "plan",
            -14 => "rules",
            _ => "down",
        }
    }
}

/// The reason in the words of the person.
pub fn word(why: &str) -> &'static str {
    match why {
        "minute" => "limite por minuto",
        "day" => "limite do dia ou do crédito",
        "slow" => "demorou demais",
        "cap" => "chegou ao teto que você pôs",
        "game" => "espera o jogo fechar",
        "full" => "a conversa não cabe nela",
        "eyes" => "não tem permissão para receber imagens",
        "sight" => "não entende imagens",
        "key" => "a chave foi recusada",
        "gone" => "o modelo saiu do serviço",
        "plan" => "a sua conta não tem acesso a este modelo",
        "rules" => "o serviço não aceitou este pedido",
        _ => "não respondeu direito",
    }
}

/// How long a model that did not answer rests, in minutes: less and less asked, up to every six hours.
pub fn rest(times: u32) -> i64 {
    (10i64 << times.saturating_sub(1).min(6)).min(360)
}

fn back(now: i64, code: i32, times: u32) -> i64 {
    if code >= 500 && times < 2 { now + 20 } else { now + rest(times) * 60 }
}

/// The last moment there is: it only comes back when the person says so.
pub const NEVER: i64 = 253_370_764_800;

/// Until when it rests. What only has to do with this request, like a conversation that is too long, is no reason to rest. `choice`
/// is when the person wants it back: 0 as soon as it can, 1 after an hour, 2 the next day, 3 only when told.
pub fn until(e: &Fail, times: u32, choice: u8, now: i64) -> Option<i64> {
    let why = e.why();
    if matches!(why, "game" | "full" | "cap" | "rules") || e.code == -2 {
        return None;
    }
    let or = |other: i64| now + if e.pause > 0 { e.pause } else { other };
    let t = match why {
        "minute" => or(60),
        "day" => or(3600),
        _ if e.code == 0 => now + 20,
        // Time does not fix it.
        "key" | "gone" | "plan" => now + 3600,
        _ if e.pause > 0 => now + e.pause,
        _ => back(now, e.code, times),
    };
    let least = match choice {
        1 => now + 3600,
        2 => now - now.rem_euclid(DAY) + DAY,
        3 => NEVER,
        _ => now,
    };
    Some(t.max(least))
}

/// Is it worth waiting for the first of them to come back? Not by the hour, nor past the time there is.
pub fn worth(back: i64, left: i64) -> bool {
    (1..=65).contains(&back) && back < left
}

// ---- how each one says when

fn float(s: &str) -> Option<f64> {
    let s = s.trim();
    let plain = s.bytes().all(|b| b.is_ascii_digit() || b"+-.eE".contains(&b));
    s.parse::<f64>().ok().filter(|n| plain && n.is_finite())
}

fn whole(s: Option<&str>) -> i64 {
    s.and_then(float).filter(|n| (0.0..1e15).contains(n)).map_or(-1, |n| n as i64)
}

/// "Wed, 21 Oct 2026 07:28:00 GMT" or "2026-10-21T07:28:00Z", on the clock of the world.
fn date(s: &str) -> Option<i64> {
    let n = |s: &str| s.parse::<i64>().unwrap_or(0);
    let of = |y: i64, m: i64, d: i64, h: i64, min: i64, sec: i64| {
        Some(Moment::new(y, m, d, h, min).filter(|_| sec < 61)?.seconds() + sec)
    };
    if let Some(m) = rx!(r"^\w{3}, (\d{1,2}) (\w{3}) (\d{4}) (\d{2}):(\d{2}):(\d{2}) GMT$").caps(s) {
        let month = "janfebmaraprmayjunjulaugsepoctnovdec".find(&group(&m, 2).to_lowercase()).filter(|i| i % 3 == 0)?;
        return of(n(group(&m, 3)), month as i64 / 3 + 1, n(group(&m, 1)), n(group(&m, 4)), n(group(&m, 5)), n(group(&m, 6)));
    }
    let m = rx!(r"^(\d{4})-(\d{2})-(\d{2})[T ](\d{2}):(\d{2}):(\d{2})(?:\.\d+)?(?:Z|([+-])(\d{2}):(\d{2}))?$").caps(s)?;
    let at = of(n(group(&m, 1)), n(group(&m, 2)), n(group(&m, 3)), n(group(&m, 4)), n(group(&m, 5)), n(group(&m, 6)))?;
    let away = n(group(&m, 8)) * 3600 + n(group(&m, 9)) * 60;
    Some(if group(&m, 7) == "-" { at + away } else { at - away })
}

/// "1m26.4s", "120ms", "37", a date or the seconds since 1970: how many seconds from now. -1 when it is none of them.
pub fn span(s: &str, utc: i64) -> f64 {
    let s = s.trim();
    if let Some(d) = float(s) {
        return match d {
            _ if !(0.0..=1e14).contains(&d) => -1.0,
            _ if d > 1e11 => (d / 1000.0 - utc as f64).max(0.0),
            _ if d > 1e9 => (d - utc as f64).max(0.0),
            _ => d,
        };
    }
    if rx!(r"^(?:\d+(?:\.\d+)?(?:ms|d|h|m|s))+$").hit(s) {
        let one = |n: &str, unit: &str| {
            float(n).unwrap_or(0.0)
                * match unit {
                    "ms" => 0.001,
                    "s" => 1.0,
                    "m" => 60.0,
                    "h" => 3600.0,
                    _ => 86_400.0,
                }
        };
        return rx!(r"(\d+(?:\.\d+)?)(ms|d|h|m|s)").all(s).iter().map(|m| one(group(m, 1), group(m, 2))).sum();
    }
    date(s).map_or(-1.0, |t| (t - utc).max(0) as f64)
}

fn one(kind: &str, per: Option<&str>, most: Option<&str>, left: Option<&str>, reset: Option<&str>, now: Now) -> Option<Limit> {
    let (most, left) = (whole(most), whole(left));
    let s = span(reset.unwrap_or(""), now.utc);
    let until = (0.0..86_400.0 * 62.0).contains(&s).then(|| now.here + s.ceil() as i64);
    (most >= 0 || left >= 0).then(|| Limit { kind: kind.to_owned(), per: per.map(str::to_owned), most, left, until, at: now.here })
}

fn header<'h>(all: &'h [(String, String)], name: &str) -> Option<&'h str> {
    all.iter().find(|(n, _)| n.eq_ignore_ascii_case(name)).map(|(_, v)| v.as_str())
}

/// From what comes before any answer, good or bad.
pub fn read(maker: &str, head: &[(String, String)], now: Now) -> Vec<Limit> {
    let mut l = Vec::new();
    for k in ["requests", "tokens"] {
        // Groq writes in its manual which is which; the others are not guessed.
        let per = (maker == "groq").then_some(if k == "requests" { "day" } else { "minute" });
        let of = |what: &str| header(head, &format!("x-ratelimit-{what}-{k}"));
        l.extend(one(k, per, of("limit"), of("remaining"), of("reset"), now));
    }
    if l.is_empty() {
        let of = |what: &str| header(head, &format!("x-ratelimit-{what}"));
        l.extend(one("requests", None, of("limit"), of("remaining"), of("reset"), now));
    }
    l
}

/// How long until midnight in the Pacific, where the limits of the day of Google start again.
pub fn midnight(utc: i64) -> i64 {
    // The year here is close enough: the hour only changes in March and in November.
    let year = Moment::since(utc).date().0;
    let sunday = |month: i64, nth: i64| {
        let first = Moment::new(year, month, 1, 0, 0).map_or(0, Moment::seconds) / DAY;
        (first + (3 - first).rem_euclid(7) + 7 * (nth - 1)) * DAY
    };
    // From the second Sunday of March to the first one of November, at two in the morning over there.
    let summer = (sunday(3, 2) + 10 * 3600..sunday(11, 1) + 9 * 3600).contains(&utc);
    let there = utc - if summer { 7 } else { 8 } * 3600;
    DAY - there.rem_euclid(DAY)
}

fn root(body: &str) -> Option<Json> {
    let all = Json::read(body)?;
    all.list().first().cloned().or(Some(all))
}

fn digits(v: Option<&Json>) -> String {
    match v {
        Some(Json::Number(n)) => n.to_string(),
        Some(Json::Text(s)) => s.clone(),
        _ => String::new(),
    }
}

/// The refusal of a service, understood: which limit it was, for how long, or that the conversation does not fit in the model.
pub fn judge(maker: &str, code: i32, body: &str, head: &[(String, String)], now: Now) -> Fail {
    let mut told = read(maker, head, now);
    let full = rx!(r#"(?i)exceed_context_size|context_length_exceeded|maximum context length|context (?:window|size|length)[^"]{0,80}(?:exceed|full|too long)|exceed(?:s|ed)? [^"]{0,30}context (?:window|size|length)|token count[^"]{0,80}exceeds|prompt is too long"#);
    // Too large to be taken, whatever the words.
    if code == 413 || code >= 400 && code != 429 && full.hit(body) {
        return Fail { told, ..Fail::new(-10) };
    }
    let gone = rx!(r#"(?i)model_not_found|model_decommissioned|decommissioned|not a valid model|no endpoints found for|model [^"]{0,120}(?:does not exist|not found|no longer (?:available|supported))|models/\S+ is not found"#);
    let plan = rx!(r"(?i)subscription required|data policy|guardrail restriction|terms acceptance|model_terms_required|location is not supported|unsupported_country|not have access to (?:the )?model");
    let all = root(body);
    let error = all.as_ref().and_then(|r| r.get("error"));
    let code = match code {
        400 if body.contains("API_KEY_INVALID") => 401,
        404 if rx!(r"(?i)no endpoints found that support").hit(body) => 400,
        400 | 403 | 404 if plan.hit(body) => -13,
        400 if gone.hit(body) => 404,
        403 => {
            let more = error.and_then(|e| e.get("metadata"));
            let of = |name: &str| more.and_then(|m| m.get(name));
            match (of("limit_source"), of("reasons")) {
                // The ceiling put on this key, in the site of the service.
                (Some(v), _) if *v != Json::Null => 402,
                (_, Some(l)) if !l.list().is_empty() => -14,
                _ => 403,
            }
        }
        n => n,
    };
    if code != 429 && code != 402 {
        return Fail { told, ..Fail::new(code) };
    }
    if told.is_empty() {
        let own = rx!(r#"(?i)"X-RateLimit-Limit"\s*:\s*"?(\d+)[^{}]*?"X-RateLimit-Reset"\s*:\s*"?(\d+)"#).caps(body);
        told.extend(own.and_then(|m| one("requests", None, Some(group(&m, 1)), Some("0"), Some(group(&m, 2)), now)));
    }
    for v in error.and_then(|e| e.get("details")).map(Json::list).unwrap_or_default().iter().flat_map(|d| d.get("violations").map(Json::list).unwrap_or_default()) {
        let (id, metric) = (v.text("quotaId"), v.text("quotaMetric"));
        let kind = if format!("{metric}{id}").to_ascii_lowercase().contains("token") { "tokens" } else { "requests" };
        let per = if id.contains("PerDay") { Some("day") } else { id.contains("PerMinute").then_some("minute") };
        told.extend(one(kind, per, Some(&digits(v.get("quotaValue"))), Some("0"), None, now));
    }
    let mut daily = code == 402 || rx!(r"(?i)per[-_ ]?day|daily|\b[RT]PD\b|insufficient_quota|insufficient credits").hit(body);
    let mut wait = header(head, "retry-after").map_or(-1.0, |s| span(s, now.utc));
    if wait < 0.0 {
        wait = rx!(r#""retryDelay"\s*:\s*"([\d.]+)"#).caps(body).map_or(wait, |m| span(group(&m, 1), now.utc));
    }
    if wait < 0.0 || daily {
        wait = told.iter().filter(|q| q.left == 0).filter_map(|q| q.until).fold(wait, |w, t| w.max((t - now.here) as f64));
    }
    if daily && maker == "gemini" {
        wait = midnight(now.utc) as f64;
    }
    daily |= wait > 3600.0;
    let pause = if wait < 0.0 { 0 } else { (wait.ceil() as i64 + 1).min(DAY * 31) };
    for q in told.iter_mut().filter(|q| q.left == 0 && q.until.is_none() && pause > 0) {
        q.until = Some(now.here + pause);
    }
    Fail { pause, daily, told, ..Fail::new(code) }
}

/// Some answer that all went well and put the refusal in the words. None when there is none.
pub fn inside(maker: &str, all: &Json, now: Now) -> Option<Fail> {
    let there = |j: &Json| j.get("error").filter(|e| **e != Json::Null).cloned();
    let e = there(all).or_else(|| all.get("choices").and_then(|c| c.list().first()).and_then(there))?;
    let code = digits(e.get("code")).parse().ok().filter(|n| (400..600).contains(n)).unwrap_or(500);
    Some(judge(maker, code, &Json::Map(vec![("error".to_owned(), e)]).write(), &[], now))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn when_is_said_in_many_ways() {
        // 2026-12-29 15:00 of the world.
        let utc = 1_798_556_400;
        let left = |s: &str| span(s, utc).floor() as i64;
        assert_eq!((left("Tue, 29 Dec 2026 15:01:00 GMT"), left("2026-12-29T15:01:30Z"), left("2026-12-29T12:01:30-03:00")), (60, 90, 90));
        assert_eq!((left("Tue, 29 Xyz 2026 15:01:00 GMT"), left("inf"), left("-3"), left("2020-01-01T00:00:00Z")), (-1, -1, -1, 0));
        assert_eq!((midnight(1_798_527_600), midnight(1_782_889_200)), (3600, 3600 * 24));
    }
}
