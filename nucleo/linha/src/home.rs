//! What is kept in the folder of the person, and what their system says of itself.
use boxbox_agente::agent::Stop;
use boxbox_agente::clock::Moment;
use boxbox_agente::direct::{self, Shops};
use boxbox_agente::routine::{self, Routine};
use boxbox_sistema::{place, vault};
use std::fs::{create_dir_all, read, read_to_string, rename, OpenOptions};
use std::io::{ErrorKind, Write};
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

/// Writes beside and changes at once, so that the old one is never lost by half.
pub(crate) fn write(file: &Path, what: &[u8]) -> std::io::Result<()> {
    if let Some(folder) = file.parent() {
        create_dir_all(folder)?;
    }
    let new = file.with_extension("novo");
    let mut how = OpenOptions::new();
    how.write(true).create(true).truncate(true);
    // What the person asked for is only theirs.
    #[cfg(unix)]
    std::os::unix::fs::OpenOptionsExt::mode(&mut how, 0o600);
    let mut out = how.open(&new)?;
    out.write_all(what)?;
    out.sync_all()?;
    drop(out);
    rename(&new, file)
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
