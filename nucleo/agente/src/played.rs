//! How long each game was played: `Brain.Played` of src/Brain.cs, over what the program with the window counted, what the stores say and
//! what was counted here.
use crate::diary::{map, said, text, time};
use crate::clock::Moment;
use crate::json::Json;
use crate::lang::t;
use crate::rx::rx;
use crate::talk::{is_in, marks};
use crate::tr;
use boxbox_guarda::text::words;

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Played {
    pub name: String,
    pub minutes: u64,
    /// "Steam", "Você" when the person said how much it was, or "".
    pub from: String,
}

/// The sentence asks how long something was played.
pub fn asked(what: &str) -> bool {
    let all = format!(" {} ", words(what).join(" "));
    let asks = rx!(" (?:quanto|quanta|quantas|quantos|tempo|horas|mais) ").hit(&all);
    asks && rx!(" (?:joguei|jogado|jogados|jogou|jogadas|tempo de jogo) | quantas horas (?:eu )?tenho (?:de |n[oa] |em )").hit(&all) && !rx!(" (?:vou|quero|lembra|lembre|anota|anote|avisa|avise|quando) ").hit(&all)
}

/// The thousands with a point.
fn grouped(n: u64) -> String {
    let (s, dot) = (n.to_string(), marks().0);
    let mut out = String::new();
    for (i, c) in s.chars().enumerate() {
        if i > 0 && (s.len() - i).is_multiple_of(3) {
            out.push(dot);
        }
        out.push(c);
    }
    out
}

pub fn hours(minutes: u64) -> String {
    match minutes {
        0..60 => format!("{minutes} min"),
        60..6000 if !minutes.is_multiple_of(60) => format!("{} h {} min", minutes / 60, minutes % 60),
        _ => format!("{} h", grouped(minutes / 60)),
    }
}

/// `open`: the name of the game that is open now.
pub fn answer(what: &str, l: &[Played], open: Option<&str>) -> String {
    let all = format!(" {} ", words(what).join(" "));
    let has = |w: &str| all.contains(&format!(" {w} "));
    let (mut best, mut most) = (None, 0);
    for g in l {
        let name = words(&g.name);
        let mut hit: usize = name.iter().filter(|w| has(w) && !is_in(w, "de o a the of do da")).map(|w| w.chars().count()).sum();
        if hit == 0 {
            let brief: String = name.iter().filter_map(|w| w.chars().next()).collect();
            hit = if brief.chars().count() > 1 && has(&brief) { 3 } else { 0 };
        }
        if hit > most {
            (best, most) = (Some(g), hit);
        }
    }
    if best.is_none() && !["total", "todos", "mais", "ao todo"].iter().any(|w| has(w)) {
        best = open.and_then(|o| l.iter().find(|g| g.name == o));
    }
    if let Some(g) = best {
        if g.minutes < 1 {
            return tr!("Ainda não tenho tempo de jogo de {}.", g.name);
        }
        let from = match g.from.as_str() {
            "Você" => t(", contando o que você corrigiu."),
            "Steam" => t(", segundo a Steam."),
            _ => ".".to_owned(),
        };
        return format!("{}: {}{from}", g.name, hours(g.minutes));
    }
    let mut l: Vec<&Played> = l.iter().filter(|g| g.minutes > 0).collect();
    if l.is_empty() {
        return t("Ainda não contei nenhuma partida.");
    }
    l.sort_by_key(|g| std::cmp::Reverse(g.minutes));
    t("Os que você mais jogou:") + &l.iter().take(4).map(|g| format!("\n• {}, {}", g.name, hours(g.minutes))).collect::<String>()
}

/// What the program with the window counted: jogos.json, by the address of each game.
pub fn theirs(text: &str) -> Vec<Played> {
    let Some(Json::Map(all)) = Json::read(text.trim_start_matches('\u{feff}')) else { return Vec::new() };
    let n = |j: &Json, k: &str| j.get(k).and_then(Json::number).filter(|v| v.abs() < 1e9).map_or(0, |v| v as i64);
    let one = |j: &Json| {
        let (before, here, from) = (n(j, "Before"), n(j, "Seconds") / 60, said(j, "BeforeFrom"));
        let minutes = if from == "Steam" { before.max(here) } else { before + here };
        (!said(j, "Name").is_empty()).then(|| Played { name: said(j, "Name").to_owned(), minutes: u64::try_from(minutes).unwrap_or(0), from: from.to_owned() })
    };
    all.iter().filter_map(|(_, j)| one(j)).collect()
}

/// The same game told by two places is one, with the bigger of the two.
pub fn joined(all: impl IntoIterator<Item = Played>) -> Vec<Played> {
    let mut l: Vec<Played> = Vec::new();
    for g in all {
        let name = words(&g.name);
        match l.iter_mut().find(|x| words(&x.name) == name) {
            Some(x) if g.minutes > x.minutes && x.from != "Você" => (x.minutes, x.from) = (g.minutes, g.from),
            Some(_) => {}
            None => l.push(g),
        }
    }
    l
}

// ---- what is counted here, where there is no program with the window

pub const FILE: &str = "partidas-linha.json";
/// How many matches are kept; the total of each game stays.
const KEPT: usize = 300;

/// One look at the computer while a game is open. None is what it does not tell.
#[derive(Debug, Clone, Default)]
pub struct Beat {
    /// The processor and the graphics card, from 0 to 1.
    pub busy: Option<f64>,
    pub card: Option<f64>,
    pub cpu: Option<f64>,
    pub gpu: Option<f64>,
    pub watts: Option<f64>,
    /// Bytes that a program can still have.
    pub free: Option<u64>,
}

/// The part of a match in which something was so: how many looks told it, and in how many it was.
#[derive(Debug, Clone, Copy, Default, PartialEq)]
struct Part {
    sum: f64,
    of: f64,
}

impl Part {
    fn add(&mut self, v: Option<f64>) {
        if let Some(v) = v {
            self.sum += v;
            self.of += 1.0;
        }
    }

    fn mean(self) -> Option<f64> {
        (self.of > 0.0).then_some(self.sum / self.of)
    }
}

/// A match that is going on.
#[derive(Debug, Clone)]
pub struct Match {
    pub game: String,
    from: Moment,
    last: Moment,
    /// Only what was seen going: a computer that slept in the middle did not play.
    seconds: i64,
    /// What was already added to the total of the game.
    told: i64,
    parts: [Part; 6],
}

/// Two looks that are farther apart than this had something between them.
const GAP: i64 = 90;

impl Match {
    pub fn new(game: &str, now: Moment) -> Match {
        Match { game: game.to_owned(), from: now, last: now, seconds: 0, told: 0, parts: [Part::default(); 6] }
    }

    pub fn beat(&mut self, b: &Beat, now: Moment) {
        let step = now.seconds() - self.last.seconds();
        self.seconds += if (0..=GAP).contains(&step) { step } else { 0 };
        self.last = now;
        let held = |v: Option<f64>, from: f64| v.map(|v| f64::from(u8::from(v >= from)));
        let heat = |v: Option<f64>| v.filter(|v| (1.0..130.0).contains(v));
        for (part, v) in self.parts.iter_mut().zip([held(b.card, 0.95), held(b.busy, 0.85), b.free.map(|f| f64::from(u8::from(f < 1_610_612_736))), heat(b.cpu), heat(b.gpu), b.watts.filter(|w| *w > 0.0)]) {
            part.add(v);
        }
    }

    /// Puts it in the file. `over`: it ended, and was not cut in the middle.
    pub fn keep(&mut self, file: &mut Json, over: bool) {
        if !matches!(file, Json::Map(_)) {
            *file = Json::Map(Vec::new());
        }
        let more = self.seconds - self.told;
        self.told = self.seconds;
        let games = file.list_mut("Games");
        let n = |j: &Json| j.get("Seconds").and_then(Json::number).unwrap_or(0.0);
        match games.iter_mut().find(|g| said(g, "Name") == self.game) {
            Some(g) => {
                let all = n(g) + more as f64;
                g.put("Seconds", Json::Number(all));
            }
            None => games.push(map([("Name", text(&self.game)), ("Seconds", Json::Number(more as f64))])),
        }
        let stamp = |m: Moment| Json::Text(m.stamp());
        let mut one = map([("Game", text(&self.game)), ("When", stamp(self.from)), ("Last", stamp(self.last)), ("Seconds", Json::Number(self.seconds as f64)), ("Open", Json::Bool(!over))]);
        for (k, p) in PARTS.iter().zip(self.parts) {
            if let Some(v) = p.mean() {
                one.put(k, Json::Number((v * 1000.0).round() / 1000.0));
            }
        }
        let l = file.list_mut("Plays");
        l.retain(|x| said(x, "Game") != self.game || time(x, "When") != Some(self.from));
        l.push(one);
        let gone = l.len().saturating_sub(KEPT);
        l.drain(..gone);
    }
}

const PARTS: [&str; 6] = ["Gpu", "Cpu", "Short", "CpuTemp", "GpuTemp", "GpuWatts"];

/// How long each game was played, of the ones counted here.
pub fn own(file: &Json) -> Vec<Played> {
    let l = file.get("Games").map_or(&[][..], Json::list);
    l.iter().map(|g| Played { name: said(g, "Name").to_owned(), minutes: g.get("Seconds").and_then(Json::number).map_or(0, |s| (s / 60.0) as u64), from: String::new() }).collect()
}

/// A match that ended, or that was cut.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Ended {
    pub when: Option<Moment>,
    pub last: Option<Moment>,
    pub seconds: f64,
    /// It was never closed: the computer, or this program, ended in the middle.
    pub cut: bool,
    pub parts: [Option<f64>; 6],
}

pub fn matches(file: &Json) -> Vec<Ended> {
    let l = file.get("Plays").map_or(&[][..], Json::list);
    let n = |j: &Json, k: &str| j.get(k).and_then(Json::number);
    l.iter().map(|x| Ended { when: time(x, "When"), last: time(x, "Last"), seconds: n(x, "Seconds").unwrap_or(0.0), cut: x.get("Open") == Some(&Json::Bool(true)), parts: PARTS.map(|k| n(x, k)) }).collect()
}

#[cfg(test)]
mod tests {
    use super::*;

    fn at(h: i64, m: i64) -> Moment {
        Moment::new(2026, 12, 30, h, m).expect("a moment")
    }

    #[test]
    fn only_a_question_about_playing() {
        for yes in ["quanto joguei Lua Torta?", "quantas horas eu tenho de Lua Torta", "quais os que mais joguei", "qual meu tempo de jogo"] {
            assert!(asked(yes), "{yes}");
        }
        for no in ["já joguei esse", "anota que joguei 3 horas hoje", "quantas horas de sono preciso?", "quantas horas tenho até o trabalho?", "vou ver quanto joguei"] {
            assert!(!asked(no), "{no}");
        }
    }

    #[test]
    fn a_match_is_counted_and_what_slept_is_not() {
        let mut file = Json::Null;
        let mut m = Match::new("Lua Torta", at(10, 0));
        let b = Beat { card: Some(0.99), busy: Some(0.4), gpu: Some(80.0), free: Some(1 << 33), ..Beat::default() };
        for i in 1..=60 {
            m.beat(&b, at(10, i % 60).plus(if i == 60 { 3600 } else { 0 }));
        }
        m.keep(&mut file, false);
        assert!(matches(&file)[0].cut);
        // Six hours with the lid closed.
        m.beat(&b, at(17, 0));
        m.beat(&b, at(17, 1));
        m.keep(&mut file, true);
        let l = matches(&file);
        assert!(l.len() == 1 && !l[0].cut && (l[0].seconds - 3660.0).abs() < 1.0, "{l:?}");
        assert_eq!((l[0].parts[0], l[0].parts[1], l[0].parts[3], l[0].parts[4]), (Some(1.0), Some(0.0), None, Some(80.0)));
        assert_eq!(own(&file), [Played { name: "Lua Torta".to_owned(), minutes: 61, from: String::new() }]);
        let mut other = Match::new("Lua Torta", at(18, 0));
        other.beat(&b, at(18, 1));
        other.keep(&mut file, true);
        assert_eq!((own(&file)[0].minutes, matches(&file).len()), (62, 2));
        assert_eq!(Json::read(&file.write()).map(|j| own(&j)), Some(own(&file)));
    }

    #[test]
    fn two_places_that_know_the_same_game() {
        let g = |name: &str, minutes: u64, from: &str| Played { name: name.to_owned(), minutes, from: from.to_owned() };
        let l = joined([g("Lua Torta", 50, ""), g("LUA TORTA", 90, "Steam"), g("Maré", 5, "Você"), g("maré", 80, "Steam")]);
        assert_eq!(l, [g("Lua Torta", 90, "Steam"), g("Maré", 5, "Você")]);
        assert_eq!(theirs(r#"{"c:\\x.exe":{"Name":"Lua Torta","Before":100,"BeforeFrom":"Steam","Seconds":600},"y":{"Name":"Maré","Before":10,"Seconds":600}}"#), [g("Lua Torta", 100, "Steam"), g("Maré", 20, "")]);
        assert_eq!(answer("quanto joguei?", &l, Some("Maré")), "Maré: 5 min, contando o que você corrigiu.");
    }
}
