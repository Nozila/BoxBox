//! What is kept in the folder of the person, and what their system says of itself.
use crate::store;
use boxbox_agente::agent::Stop;
use boxbox_agente::clock::Moment;
use boxbox_agente::direct::{self, Shops};
use boxbox_agente::json::Json;
use boxbox_agente::routine::{self, Routine};
use boxbox_agente::twice::covered;
use boxbox_guarda::text::plain;
use boxbox_sistema::{place, vault};
use std::fs::{read, read_to_string, remove_file};
use std::io::ErrorKind;
use std::path::{Path, PathBuf};
use std::time::{SystemTime, UNIX_EPOCH};

/// The file of the ways that worked.
pub fn file() -> Option<PathBuf> {
    let from = |name: &str| std::env::var_os(name).map(PathBuf::from).filter(|p| p.is_absolute());
    let folder = if cfg!(windows) {
        from("APPDATA")?.join("Box Box")
    } else if cfg!(target_os = "macos") {
        from("HOME")?.join("Library/Application Support/Box Box")
    } else {
        from("XDG_DATA_HOME").or_else(|| Some(from("HOME")?.join(".local/share")))?.join("boxbox")
    };
    Some(folder.join("rotinas.json"))
}

/// The ways that are there. None when the file is there and could not be read: then it stays as it is.
pub fn ways(file: &Path) -> Option<Vec<Routine>> {
    match read_to_string(file) {
        Ok(text) => routine::load(&text),
        Err(e) if e.kind() == ErrorKind::NotFound => Some(Vec::new()),
        Err(_) => None,
    }
}

/// How the sites that were used look for something. None when the file is there and could not be read.
pub fn shops(ways: &Path) -> Option<Shops> {
    match read_to_string(ways.with_file_name(direct::FILE)) {
        Ok(text) => direct::load(&text),
        Err(e) if e.kind() == ErrorKind::NotFound => Some(Shops::new()),
        Err(_) => None,
    }
}

pub fn keep_shops(ways: &Path, shops: &[(String, String)]) -> std::io::Result<()> {
    write(&ways.with_file_name(direct::FILE), direct::save(shops).as_bytes())
}

/// The last request that did not get to its end. For a quarter of an hour, asking it again goes on from there.
const TRIED: &str = "pedido-no-meio.dat";
const SOON: i64 = 15 * 60;

/// What the try before this one did, when it was at this same request. "" when there was none.
pub fn tried(ways: &Path, request: &str, now: Moment) -> String {
    let was = unseal(&ways.with_file_name(TRIED)).ok().and_then(|t| Json::read(&t));
    let same = was.filter(|j| plain(&j.text("Request")) == plain(&covered(request)));
    let at = same.as_ref().and_then(|j| j.get("Time")).and_then(Json::number);
    let soon = at.is_some_and(|at| (-60..SOON).contains(&(now.seconds() - at as i64)));
    same.filter(|_| soon).map_or_else(String::new, |j| j.text("Trail"))
}

/// Kept as the keys are, because it has what was on the screen. None: it ended well, and nothing is left to go on from.
pub fn try_later(ways: &Path, request: &str, now: Moment, trail: Option<&str>) -> std::io::Result<()> {
    let file = ways.with_file_name(TRIED);
    let Some(trail) = trail else {
        return remove_file(file).or_else(|e| if e.kind() == ErrorKind::NotFound { Ok(()) } else { Err(e) });
    };
    let all = [("Request", Json::Text(covered(request))), ("Time", Json::Number(now.seconds() as f64)), ("Trail", Json::Text(trail.to_owned()))];
    seal(&file, &Json::Map(all.map(|(n, v)| (n.to_owned(), v)).to_vec()).write())
}

pub fn keep(file: &Path, ways: &[Routine]) -> std::io::Result<()> {
    write(file, routine::save(ways).as_bytes())
}

/// What [`seal`] wrote.
pub fn unseal(file: &Path) -> std::io::Result<String> {
    String::from_utf8(vault::open(&read(file)?)?).map_err(|_| ErrorKind::InvalidData.into())
}

/// Writes what no other account of this computer may read.
pub fn seal(file: &Path, text: &str) -> std::io::Result<()> {
    write(file, &vault::close(text.as_bytes())?)
}

/// Without a copy of the one of before: see [`store::put`].
pub(crate) fn write(file: &Path, what: &[u8]) -> std::io::Result<()> {
    store::put(file, what, false)
}

/// "-0300", in seconds.
fn offset(s: &str) -> Option<i64> {
    let (sign, n) = (if s.starts_with('-') { -1 } else { 1 }, s.trim().trim_start_matches(['+', '-']));
    let (h, m) = (n.get(..2)?.parse::<i64>().ok()?, n.get(2..4)?.parse::<i64>().ok()?);
    (n.len() == 4 && h < 15 && m < 60).then_some(sign * (h * 3600 + m * 60))
}

/// The moment of now where the person is: "amanhã" is not the same day everywhere. By the clock of the world if the system does
/// not say where that is.
pub fn now() -> Moment {
    let s = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| d.as_secs());
    let asked = || offset(&crate::screen::tool("/bin/date", &["+%z"], &["TZ"], 5, Stop::default().flag()).ok()?);
    let zone = if cfg!(windows) { place::offset() } else { asked() };
    Moment::since(i64::try_from(s).unwrap_or(0) + zone.unwrap_or(0))
}

/// How far the clock of the person is from the one of the world, in seconds.
pub fn zone() -> i64 {
    let world = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| i64::try_from(d.as_secs()).unwrap_or(0));
    ((now().seconds() - Moment::since(world).seconds()) as f64 / 60.0).round() as i64 * 60
}

/// The language that rules this part of the system, like "pt_BR.UTF-8".
fn locale(part: &str) -> String {
    if let Some(name) = place::language() {
        return name.replace('-', "_");
    }
    let all = ["LC_ALL", part, "LANG"].into_iter().filter_map(|n| std::env::var(n).ok());
    all.into_iter().find(|v| !v.is_empty()).unwrap_or_default()
}

/// This computer writes 12/29, with the month first.
pub fn month_first() -> bool {
    locale("LC_TIME").starts_with("en_US")
}

/// The language that the person chose here, "pt" or "en", in the folder of the conversation.
pub const TONGUE: &str = "idioma.txt";

/// The conversation is in English: what was chosen here, then what the program with the window has, if it is in this folder, and then the
/// language of the system. One that does not say its language is taken as Portuguese, that is the one of the rest of this program.
pub fn english(folder: &Path) -> bool {
    tongue(folder).unwrap_or_else(|| {
        let l = locale("LC_MESSAGES");
        !l.is_empty() && !["pt", "C", "POSIX"].iter().any(|p| l.split(['_', '.', '@']).next() == Some(p))
    })
}

pub fn keep_tongue(folder: &Path, to: &str) -> std::io::Result<()> {
    write(&folder.join(TONGUE), to.as_bytes())
}

fn tongue(folder: &Path) -> Option<bool> {
    let own = read_to_string(folder.join(TONGUE)).ok();
    if let Some(l @ ("pt" | "en")) = own.as_deref().map(str::trim) {
        return Some(l == "en");
    }
    let theirs = Json::read(read_to_string(folder.join("boxbox.json")).ok()?.trim_start_matches('\u{feff}'))?;
    match theirs.text("Language").as_str() {
        "auto" => None,
        l => Some(l == "en"),
    }
}

/// How the money of the place is written, by the part of the locale that says where: "en_GB.UTF-8" is £.
pub fn money() -> &'static str {
    sign(&locale("LC_MONETARY"))
}

/// "br": the country of the person, for the prices of the stores.
pub fn land() -> String {
    let l = locale("LC_MONETARY");
    let place = l.split(['.', '@']).next().and_then(|l| l.split_once('_')).map_or("", |l| l.1).to_ascii_lowercase();
    if place.len() == 2 && place.bytes().all(|b| b.is_ascii_lowercase()) { place } else { "us".to_owned() }
}

fn sign(l: &str) -> &'static str {
    match l.split(['.', '@']).next().and_then(|l| l.split_once('_')).map_or("", |l| l.1) {
        "BR" => "R$",
        "GB" => "£",
        "IE" | "DE" | "FR" | "ES" | "IT" | "PT" | "NL" | "BE" | "AT" | "FI" | "GR" => "€",
        "IN" => "₹",
        "JP" | "CN" => "¥",
        "KR" => "₩",
        "ZA" => "R",
        "CH" => "CHF",
        "PL" => "zł",
        "SE" | "NO" | "DK" => "kr",
        _ => "$",
    }
}

/// It writes 2.5, and not 2,5.
pub fn point() -> bool {
    let l = locale("LC_NUMERIC");
    l.is_empty() || ["en", "C", "POSIX", "es_MX", "ja", "zh", "ko"].iter().any(|p| l.starts_with(p))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_hour_of_each_place() {
        assert_eq!((offset("-0300\n"), offset("+0530"), offset("+0000")), (Some(-10_800), Some(19_800), Some(0)));
        assert_eq!((offset(""), offset("UTC"), offset("+9900"), offset("-030")), (None, None, None, None));
    }

    #[test]
    fn the_language_that_was_chosen() {
        let folder = std::env::temp_dir().join(format!("boxbox-idioma-{}", std::process::id()));
        std::fs::create_dir_all(&folder).expect("a folder");
        assert_eq!(tongue(&folder), None);
        for (theirs, is) in [("{\"Overlay\":2}", Some(false)), ("\u{feff}{\"Language\":\"en\"}", Some(true)), ("{\"Language\":\"auto\"}", None), ("{quebrado", None)] {
            std::fs::write(folder.join("boxbox.json"), theirs).expect("written");
            assert_eq!(tongue(&folder), is, "{theirs}");
        }
        keep_tongue(&folder, "en").expect("written");
        assert!(english(&folder));
        std::fs::write(folder.join(TONGUE), "pt").expect("written");
        assert!(!english(&folder));
        assert_eq!(["en_GB.UTF-8", "en_US", "C", "pt_BR.UTF-8", "de_DE@euro"].map(sign), ["£", "$", "$", "R$", "€"]);
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn a_request_that_was_cut_goes_on_for_a_while() {
        let ways = std::env::temp_dir().join(format!("boxbox-meio-{}", std::process::id())).join("rotinas.json");
        let at = Moment::new(2026, 12, 29, 15, 0).expect("a moment");
        assert_eq!(tried(&ways, "manda oi pra Ana", at), "");
        try_later(&ways, "Manda oi pra Ana", at, Some("clicar \"Enviar\" => deu certo")).expect("it is kept");
        assert_eq!(tried(&ways, "manda oi pra ana", at.plus(600)), "clicar \"Enviar\" => deu certo");
        assert_eq!((tried(&ways, "manda oi pro Leo", at), tried(&ways, "manda oi pra Ana", at.plus(901))), (String::new(), String::new()));
        try_later(&ways, "manda oi pra Ana", at, None).and_then(|()| try_later(&ways, "manda oi pra Ana", at, None)).expect("it is gone");
        assert_eq!(tried(&ways, "manda oi pra Ana", at), "");
        let _ = std::fs::remove_dir_all(ways.parent().expect("a folder"));
    }

    #[test]
    fn a_file_that_is_not_understood_stays() {
        let file = std::env::temp_dir().join(format!("boxbox-rotinas-{}", std::process::id())).join("rotinas.json");
        assert_eq!(ways(&file).map(|w| w.len()), Some(0));
        keep(&file, &[]).expect("it is written");
        assert_eq!(ways(&file).map(|w| w.len()), Some(0));
        std::fs::write(&file, "{{ meio arquivo").expect("it is written");
        assert!(ways(&file).is_none());
        let _ = std::fs::remove_dir_all(file.parent().expect("a folder"));
    }
}
