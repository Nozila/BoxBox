//! What can be opened in this Linux: the programs of the menu, the folders that everybody has, and addresses. The program is
//! started from its own entry of the menu, word by word and never through a shell.
use crate::screen::{cannot, private, YOURS};
use boxbox_agente::apps;
use boxbox_agente::hands::Lost;
use boxbox_guarda::text::short;
use boxbox_sistema::process::open as launch;
use std::collections::HashSet;
use std::ffi::OsString;
use std::path::{Path, PathBuf};
use std::time::Duration;

const OPENER: &str = "/usr/bin/xdg-open";
/// The biggest entry of a menu that is read.
const BIGGEST: u64 = 1 << 20;

/// One program of the menu.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Entry {
    /// The name of its file, that is how the system calls it.
    pub id: String,
    /// Its name in Portuguese when it has one, and the one it was made with.
    pub names: Vec<String>,
    /// The program and what it receives.
    pub words: Vec<String>,
    /// It is one of those that stay only with the person.
    pub yours: bool,
}

/// Reads one `.desktop`. None when it is not a program of the menu.
pub fn entry(id: &str, text: &str) -> Option<Entry> {
    let main = text.lines().map(str::trim).skip_while(|l| *l != "[Desktop Entry]").skip(1).take_while(|l| !l.starts_with('['));
    let pairs: Vec<(&str, &str)> = main.filter_map(|l| l.split_once('=')).map(|(k, v)| (k.trim(), v.trim())).collect();
    let get = |key: &str| pairs.iter().find(|(k, _)| *k == key).map_or("", |(_, v)| *v);
    let is = |key: &str| get(key).eq_ignore_ascii_case("true");
    if get("Type") != "Application" || is("NoDisplay") || is("Hidden") {
        return None;
    }
    let mut names: Vec<String> = Vec::new();
    for name in ["Name[pt_BR]", "Name[pt]", "Name"].map(get) {
        if !name.is_empty() && !names.iter().any(|n| n == name) {
            names.push(name.to_owned());
        }
    }
    let words = words(get("Exec"))?;
    let program = words.iter().find(|w| *w != "env" && !w.contains('='))?.rsplit('/').next().unwrap_or("").to_owned();
    let commands = get("Categories").split(';').any(|c| c == "TerminalEmulator") || is("Terminal");
    let shell = matches!(program.as_str(), "sh" | "bash" | "dash" | "zsh" | "fish" | "pkexec" | "sudo" | "su");
    let safe = names.iter().map(String::as_str).chain([program.as_str(), id]).any(|n| private(n, "", "", n).is_some());
    (!names.is_empty()).then_some(Entry { id: id.to_owned(), names, words, yours: commands || shell || safe })
}

/// The words of "Exec", as the rules of the menu say: quotes, what is written after a bar, and without the places where a file
/// would go. None when it is broken.
fn words(exec: &str) -> Option<Vec<String>> {
    let (mut all, mut word, mut quoted, mut chars) = (Vec::new(), None::<String>, false, exec.chars());
    while let Some(c) = chars.next() {
        match c {
            '"' => {
                quoted = !quoted;
                word.get_or_insert_with(String::new);
            }
            '\\' => word.get_or_insert_with(String::new).push(chars.next()?),
            ' ' | '\t' if !quoted => all.extend(word.take()),
            '%' => {
                if chars.next()? == '%' {
                    word.get_or_insert_with(String::new).push('%');
                }
            }
            c => word.get_or_insert_with(String::new).push(c),
        }
    }
    all.extend(word);
    (!quoted && all.first().is_some_and(|p: &String| !p.is_empty())).then_some(all)
}

fn home() -> Option<PathBuf> {
    std::env::var_os("HOME").map(PathBuf::from).filter(|h| h.is_absolute())
}

/// Where the menu is, the one of the person first.
fn menus() -> Vec<PathBuf> {
    let says = |name: &str| std::env::var(name).ok().filter(|v| !v.is_empty());
    let own = says("XDG_DATA_HOME").map(PathBuf::from).or_else(|| home().map(|h| h.join(".local/share")));
    let shared = says("XDG_DATA_DIRS").unwrap_or_else(|| "/usr/local/share:/usr/share".to_owned());
    let mut l: Vec<PathBuf> = own.clone().into_iter().chain(shared.split(':').map(PathBuf::from)).collect();
    l.extend(own.map(|o| o.join("flatpak/exports/share")));
    l.extend(["/var/lib/flatpak/exports/share", "/var/lib/snapd/desktop"].map(PathBuf::from));
    l.into_iter().filter(|p| p.is_absolute()).map(|p| p.join("applications")).collect()
}

/// Every program of the menu. The first one with the same file name wins, as in the menu itself.
pub fn installed() -> Vec<Entry> {
    let (mut l, mut had) = (Vec::new(), HashSet::new());
    for menu in menus() {
        let Ok(files) = std::fs::read_dir(menu) else { continue };
        for file in files.flatten().map(|f| f.path()).filter(|f| f.extension().is_some_and(|e| e == "desktop")) {
            let id = file.file_stem().map(|s| s.to_string_lossy().into_owned()).unwrap_or_default();
            let small = std::fs::metadata(&file).is_ok_and(|m| m.len() < BIGGEST);
            if !small || !had.insert(id.clone()) || l.len() > 3000 {
                continue;
            }
            l.extend(std::fs::read(&file).ok().and_then(|b| entry(&id, &String::from_utf8_lossy(&b))));
        }
    }
    l
}

/// The names of what can be opened, and the browser that opens links.
pub fn known() -> (Vec<String>, Option<String>) {
    let all = installed();
    let names = all.iter().filter(|e| !e.yours).map(|e| e.names[0].clone()).collect();
    let config = std::env::var_os("XDG_CONFIG_HOME").map(PathBuf::from).or_else(|| home().map(|h| h.join(".config")));
    let kinds = config.and_then(|c| std::fs::read_to_string(c.join("mimeapps.list")).ok()).unwrap_or_default();
    let own = kinds.lines().find_map(|l| l.trim().strip_prefix("x-scheme-handler/https="));
    let own = own.and_then(|v| v.split(';').next()?.trim().strip_suffix(".desktop"));
    let browser = own.and_then(|id| all.iter().find(|e| e.id == id)).map(|e| e.names[0].clone());
    (names, browser)
}

/// The program of the menu with this name.
fn find<'a>(all: &'a [Entry], name: &str) -> Option<&'a Entry> {
    let names: Vec<(&str, &Entry)> = all.iter().flat_map(|e| e.names.iter().map(move |n| (n.as_str(), e))).collect();
    let only: Vec<&str> = names.iter().map(|n| n.0).collect();
    apps::find(name, &only, None).map(|i| names[i].1)
}

/// Where a program is, by the folders of the person.
fn located(program: &str) -> Option<PathBuf> {
    let path = Path::new(program);
    if path.is_absolute() {
        return path.is_file().then(|| path.to_owned());
    }
    if program.contains('/') {
        return None;
    }
    let all = std::env::var_os("PATH")?;
    let mut there = std::env::split_paths(&all).filter(|p| p.is_absolute()).map(|p| p.join(program));
    there.find(|p| p.is_file())
}

/// The folder that everybody has, where this person has it: `user-dirs.dirs` says, and if not the name it has in English.
pub(crate) fn folder(name: &str, dirs: &str, home: &Path) -> Option<String> {
    let (key, common) = match apps::folder(name)? {
        "downloads" => ("DOWNLOAD", "Downloads"),
        "documentos" => ("DOCUMENTS", "Documents"),
        "area de trabalho" => ("DESKTOP", "Desktop"),
        "imagens" => ("PICTURES", "Pictures"),
        "videos" => ("VIDEOS", "Videos"),
        "musicas" => ("MUSIC", "Music"),
        "lixeira" => return Some("trash:///".to_owned()),
        _ => return Some(home.to_string_lossy().into_owned()),
    };
    let said = dirs.lines().find_map(|l| l.trim().strip_prefix(&format!("XDG_{key}_DIR=")));
    let said = said.map(|v| v.trim_matches('"').replace("$HOME", &home.to_string_lossy())).filter(|v| v.starts_with('/'));
    Some(said.unwrap_or_else(|| home.join(common).to_string_lossy().into_owned()))
}

/// Opens it, and says the name of the program, or "" for what the desktop itself chooses how to open.
pub(super) fn open(what: &str) -> Result<String, Lost> {
    let what = what.trim();
    let web = what.starts_with("https://") || what.starts_with("http://");
    if web {
        return address(what);
    }
    if what.contains("://") {
        return Err(cannot("esse tipo de endereço eu não abro neste sistema"));
    }
    if let Some(home) = home() {
        let config = std::env::var_os("XDG_CONFIG_HOME").map_or_else(|| home.join(".config"), PathBuf::from);
        let dirs = std::fs::read_to_string(config.join("user-dirs.dirs")).unwrap_or_default();
        if let Some(folder) = folder(what, &dirs, &home) {
            if !folder.contains("://") && !Path::new(&folder).is_dir() {
                return Err(cannot(format!("a pasta {folder} não existe")));
            }
            run(Path::new(OPENER), &[folder.into()], what)?;
            return Ok("Files".to_owned());
        }
    }
    if let Some(why) = private(what, "", "", what) {
        return Err(cannot(why));
    }
    let all = installed();
    if let Some(e) = find(&all, what) {
        if e.yours {
            return Err(cannot(YOURS));
        }
        let program = located(&e.words[0]).ok_or_else(|| cannot(format!("o programa de {} não está mais neste computador", e.names[0])))?;
        let args: Vec<OsString> = e.words[1..].iter().map(OsString::from).collect();
        run(&program, &args, &e.names[0])?;
        return Ok(e.names[0].clone());
    }
    let bare = !what.contains(char::is_whitespace) && what.contains('.') && !what.contains('/');
    let site = apps::site(&apps::bare(what), None).or_else(|| bare.then(|| format!("https://{what}")));
    match site {
        Some(site) => address(&site),
        None => Err(cannot(format!("não achei “{}” instalado", short(what, 60)))),
    }
}

fn address(url: &str) -> Result<String, Lost> {
    run(Path::new(OPENER), &[url.into()], url).map(|()| String::new())
}

fn run(program: &Path, args: &[OsString], what: &str) -> Result<(), Lost> {
    match launch(program, args, "BOXBOX_", Duration::from_millis(700)) {
        Ok(Some(over)) if !over.success() => Err(cannot(format!("{} não abriu: terminou com erro", short(what, 60)))),
        Ok(_) => Ok(()),
        Err(_) if program == Path::new(OPENER) && !program.exists() => {
            Err(cannot(format!("{} não abriu: falta o programa que abre endereços e pastas. Instale o pacote xdg-utils", short(what, 60))))
        }
        Err(e) => Err(cannot(format!("{} não abriu: {e}", short(what, 60)))),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    const NOTES: &str = "[Desktop Entry]\nType=Application\nName=Notes\nName[pt_BR]=Notas\nExec=env LANG=x \"/opt/minhas notas/notas\" --new %U\nCategories=Office;\n[Desktop Action new]\nName=Outra\nExec=xterm\n";

    #[test]
    fn an_entry_of_the_menu() {
        let e = entry("notes", NOTES).expect("a program");
        assert_eq!((e.names.join("|").as_str(), e.yours), ("Notas|Notes", false));
        assert_eq!(e.words, ["env", "LANG=x", "/opt/minhas notas/notas", "--new"]);
        assert_eq!(entry("x", &NOTES.replace("Type=Application", "Type=Link")), None);
        assert_eq!(entry("x", &NOTES.replace("Categories", "NoDisplay=true\nCategories")), None);
        assert_eq!((words("a \"b"), words(""), words("a 100%% \"b\\\"c\" \"\"")), (None, None, Some(["a", "100%", "b\"c", ""].map(str::to_owned).to_vec())));
        let all = [e];
        assert!(find(&all, "o aplicativo de notas").is_some() && find(&all, "notes").is_some() && find(&all, "agenda").is_none());
    }

    #[test]
    fn terminals_and_safes_are_known_by_what_they_run() {
        let with = |a: &str, b: &str| entry("x", &NOTES.replace(a, b)).expect("a program").yours;
        assert!(with("Office;", "System;TerminalEmulator;") && with("Categories", "Terminal=true\nCategories"));
        assert!(with("\"/opt/minhas notas/notas\"", "/usr/bin/xterm") && with("\"/opt/minhas notas/notas\"", "bash"));
        assert!(with("Name=Notes", "Name=KeePassXC"));
    }

    #[test]
    fn folders_are_where_the_person_has_them() {
        let (home, dirs) = (Path::new("/home/ana"), "# x\nXDG_DOWNLOAD_DIR=\"$HOME/Transferências\"\n");
        assert_eq!(folder("os downloads", dirs, home).as_deref(), Some("/home/ana/Transferências"));
        let pictures = folder("minhas imagens", dirs, home).map(|f| f.replace('\\', "/"));
        assert_eq!((pictures.as_deref(), folder("receitas", dirs, home)), (Some("/home/ana/Pictures"), None));
    }
}
