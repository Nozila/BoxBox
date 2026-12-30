//! What can be opened in this Windows: the programs of the Start menu and of the desktop, the folders that everybody has, some
//! screens of the settings, and addresses. `Apps` of src/Agent.cs and `Hands.Open` of src/Hands.cs. Here it is only decided.
use crate::screen::private;
use boxbox_agente::apps;
use boxbox_guarda::guard::{browser, own, settings};
use boxbox_guarda::text::plain;
use boxbox_sistema::desk::{Shortcut, Window};
use boxbox_sistema::registry::Hive;
use std::path::Path;

/// Reads a text of the registry.
pub type Note<'a> = &'a dyn Fn(Hive, &str, &str) -> Option<String>;

/// The one that opens folders and shortcuts, as if the person had clicked twice.
pub const EXPLORER: &str = "explorer.exe";

/// What "abrir" means.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Goal {
    /// A page, or a place inside a program that Windows opens by itself.
    Address(String),
    /// A screen of the settings.
    Settings(String),
    Folder(&'static str),
    Program(Shortcut),
    /// It stays only with the person.
    Yours,
    Nothing,
}

pub fn goal(what: &str, all: &[Shortcut], browser: Option<&str>) -> Goal {
    let what = what.trim();
    let small = what.to_lowercase();
    let web = small.starts_with("http://") || small.starts_with("https://");
    if web && !what.contains(['"', '\\']) && !what.contains(char::is_whitespace) || own(what) {
        return Goal::Address(what.to_owned());
    }
    if small.starts_with("ms-settings:") {
        return if settings(what) { Goal::Settings(what.to_owned()) } else { Goal::Yours };
    }
    let names: Vec<&str> = all.iter().map(|s| s.name.as_str()).collect();
    let found = apps::find(what, &names, browser);
    if site(what) && found.is_none() {
        return Goal::Address(format!("https://{what}"));
    }
    if let Some(folder) = apps::folder(what) {
        return Goal::Folder(shell(folder));
    }
    if let Some(panel) = apps::panel(what) {
        return Goal::Settings(panel);
    }
    match found.map(|i| &all[i]) {
        Some(s) if yours(s) => Goal::Yours,
        Some(s) => Goal::Program(s.clone()),
        None => apps::site(what, None).map_or(Goal::Nothing, Goal::Address),
    }
}

/// "exemplo.com/pagina": an address without its beginning.
fn site(what: &str) -> bool {
    let (host, rest) = what.split_once('/').unwrap_or((what, ""));
    let part = |p: &str| !p.is_empty() && p.chars().all(|c| c.is_alphanumeric() || c == '_' || c == '-');
    host.contains('.') && host.split('.').all(part) && !rest.contains(['"', '\\']) && !rest.contains(char::is_whitespace)
}

/// How Windows calls the folders of [`apps::folder`].
fn shell(folder: &str) -> &'static str {
    match folder {
        "downloads" => "shell:Downloads",
        "documentos" => "shell:Personal",
        "area de trabalho" => "shell:Desktop",
        "imagens" => "shell:My Pictures",
        "videos" => "shell:My Video",
        "musicas" => "shell:My Music",
        "lixeira" => "shell:RecycleBinFolder",
        _ => "shell:MyComputerFolder",
    }
}

/// Terminal, passwords, bank and security are only opened by the person, and so is a file of commands with a nice name. It is asked
/// by the name that shows and by the file behind it.
pub fn yours(s: &Shortcut) -> bool {
    const COMMANDS: [&str; 12] = [".bat", ".cmd", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".hta", ".reg", ".msc", ".scr"];
    let leads = s.leads.as_deref().unwrap_or(&s.id).to_lowercase();
    let file = leads.rsplit(['\\', '/']).next().unwrap_or("");
    let stem = file.strip_suffix(".exe").unwrap_or(file);
    // The name of a program of the Store has who made it before: only what is after it tells.
    let stem = stem.split('!').next().unwrap_or("").split('_').next().unwrap_or("");
    let stem = stem.rsplit('.').next().unwrap_or("");
    COMMANDS.iter().any(|c| file.ends_with(c)) || private(stem, &s.name, "", &s.name).is_some() || private(&s.name, "", "", &s.name).is_some()
}

/// The words that open it.
pub fn door(s: &Shortcut) -> String {
    if s.leads.is_some() { format!("\"{}\"", s.id) } else { format!(r"shell:AppsFolder\{}", s.id) }
}

/// It came from the Store: Windows sometimes refuses it the first time, and asking twice does not open two.
pub fn store(s: &Shortcut) -> bool {
    s.leads.is_none() && s.id.contains('!')
}

/// The browser that Windows opens links in, by its name: `Apps.Browser`.
pub fn usual(note: Note) -> Option<String> {
    let id = note(Hive::Person, r"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice", "ProgId").filter(|id| !id.is_empty())?;
    let name = note(Hive::Kinds, &format!(r"{id}\Application"), "ApplicationName").filter(|n| !n.is_empty() && !n.starts_with('@'));
    let known = [("MSEdge", "Microsoft Edge"), ("Chrome", "Google Chrome"), ("Firefox", "Firefox")];
    name.or_else(|| known.iter().find(|k| id.starts_with(k.0)).map(|k| k.1.to_owned()))
}

/// Where the browser with this name is installed: `Apps.BrowserPath`.
pub fn located(name: &str, note: Note) -> Option<String> {
    let n = plain(name).trim().to_owned();
    let n = ["google ", "microsoft ", "mozilla "].iter().find_map(|m| n.strip_prefix(m)).unwrap_or(&n);
    let n = [" gx browser", " browser", " gx"].iter().find_map(|m| n.strip_suffix(m)).unwrap_or(n);
    let file = match n {
        "edge" => "msedge.exe".to_owned(),
        "chrome" | "firefox" | "brave" | "opera" | "vivaldi" => format!("{n}.exe"),
        _ => return None,
    };
    let key = format!(r"Software\Microsoft\Windows\CurrentVersion\App Paths\{file}");
    let paths = [Hive::Person, Hive::Computer].into_iter().filter_map(|h| note(h, &key, "")).map(|p| p.trim_matches('"').to_owned());
    paths.into_iter().find(|p| p.to_lowercase().ends_with(&file) && Path::new(p).is_file())
}

/// By the program and never by the title: a page about Steam in the browser is not Steam. `Hands.Program_`.
pub fn runs(app: &str, name: &str) -> bool {
    let first = name.split(' ').next().unwrap_or("");
    first.chars().count() > 2 && plain(app).starts_with(first) && !browser(app)
}

/// Its title or its program has the first word of the name.
pub fn named(w: &Window, name: &str) -> bool {
    plain(&format!("{} {}", w.title, w.app)).contains(name.split(' ').next().unwrap_or(""))
}

/// A window that was open before, came to the front after "abrir" and has not the name of what was opened. After four seconds it is
/// taken: a few programs show in it another name. `Hands.Other_`.
pub fn other(named: bool, spent: u64) -> bool {
    !named && spent < 4000
}

/// A window of it that is already open.
pub fn open_already<'a>(all: &'a [Window], name: &str) -> Option<&'a Window> {
    let ends = [format!(" - {name}"), format!(" – {name}")];
    all.iter().find(|w| {
        let t = plain(&w.title);
        t == name || ends.iter().any(|e| t.ends_with(e)) || plain(&w.app) == name.replace(' ', "")
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn menu(name: &str, id: &str) -> Shortcut {
        Shortcut { name: name.to_owned(), id: id.to_owned(), leads: None }
    }

    fn loose(name: &str, leads: &str) -> Shortcut {
        Shortcut { name: name.to_owned(), id: format!(r"C:\Mesa\{name}.lnk"), leads: Some(leads.to_owned()) }
    }

    fn all() -> Vec<Shortcut> {
        vec![
            menu("Google Chrome", "Chrome"),
            menu("Bloco de Notas", r"{F38BF404}\notepad.exe"),
            menu("Steam", r"C:\Steam\steam.exe"),
            menu("Discord", "com.discord"),
            menu("Desinstalar Discord", "x"),
            menu("Calculadora", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
            menu("Terminal", "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App"),
            menu("Prompt de Comando", r"{1AC14E77}\cmd.exe"),
            menu("Bitwarden", "com.bitwarden.desktop"),
            menu("Segurança do Windows", "Microsoft.SecHealthUI_8wekyb3d8bbwe!SecHealthUI"),
            menu("Nubank", "com.nubank"),
            loose("Lua Torta", r"D:\Lua\lua.exe"),
            loose("Fotos da Bia", r"D:\Bia\fotos.bat"),
            loose("Atalho", r"C:\Windows\System32\cmd.exe"),
        ]
    }

    fn goes(what: &str) -> String {
        match goal(what, &all(), Some("Google Chrome")) {
            Goal::Address(a) => a,
            Goal::Settings(a) => a,
            Goal::Folder(f) => f.to_owned(),
            Goal::Program(s) => s.name,
            other => format!("{other:?}"),
        }
    }

    #[test]
    fn finds_what_is_installed_by_how_people_call_it() {
        for (what, name) in [
            ("steam", "Steam"), ("minha steam software", "Steam"), ("estim", "Steam"), ("meu discord entao", "Discord"),
            ("o aplicativo do Discord no meu computador", "Discord"), ("discord que eu já tenho instalado", "Discord"),
            ("navegador", "Google Chrome"), ("lua torta", "Lua Torta"), ("lua tortaa", "Lua Torta"), ("calculadora", "Calculadora"),
        ] {
            assert_eq!(goes(what), name, "{what}");
        }
        assert_eq!((goes("programa que não existe"), goes("x")), ("Nothing".to_owned(), "https://x.com/".to_owned()));
    }

    #[test]
    fn what_is_only_of_the_person_is_never_opened() {
        for what in ["terminal", "Prompt de Comando", "bitwarden", "segurança do windows", "Nubank", "Fotos da Bia", "Atalho", "ms-settings:privacy-webcam"] {
            assert_eq!(goes(what), "Yours", "{what}");
        }
        let names: Vec<String> = all().into_iter().filter(|s| !yours(s)).map(|s| s.name).collect();
        assert_eq!(names, ["Google Chrome", "Bloco de Notas", "Steam", "Discord", "Desinstalar Discord", "Calculadora", "Lua Torta"]);
    }

    #[test]
    fn addresses_folders_and_settings() {
        assert_eq!((goes("https://exemplo.com/a?b=c"), goes("exemplo.com/a"), goes("www.exemplo.com")), ("https://exemplo.com/a?b=c".into(), "https://exemplo.com/a".into(), "https://www.exemplo.com".into()));
        assert_eq!((goes("a pasta de imagens"), goes("lixeira"), goes("este computador")), ("shell:My Pictures".into(), "shell:RecycleBinFolder".into(), "shell:MyComputerFolder".into()));
        assert_eq!((goes("configurações de som"), goes("ms-settings:sound")), ("ms-settings:sound".into(), "ms-settings:sound".into()));
        assert_eq!(goes("youtube"), "https://www.youtube.com/");
        // Neither a file, nor another kind of address, nor words for the program that opens it.
        for what in [r"C:\x\a.exe", r"\\ana\x", "file:///c:/x", "https://exemplo.com\" --x", "https://exemplo.com --x", "javascript:x", "..", "a..b"] {
            assert_eq!(goes(what), "Nothing", "{what}");
        }
    }

    #[test]
    fn the_words_that_open_it() {
        let l = all();
        assert_eq!((door(&l[1]), door(&l[11])), (r"shell:AppsFolder\{F38BF404}\notepad.exe".into(), r#""C:\Mesa\Lua Torta.lnk""#.into()));
        assert!(store(&l[5]) && !store(&l[1]) && !store(&l[11]));
    }

    #[test]
    fn the_browser_of_this_computer() {
        let with = |id: &'static str, name: Option<&'static str>| {
            usual(&move |h, _, n| match (h, n) {
                (Hive::Person, "ProgId") => Some(id.to_owned()),
                (Hive::Kinds, "ApplicationName") => name.map(str::to_owned),
                _ => None,
            })
        };
        assert_eq!((with("Lua.1", Some("Navegador da Lua")), with("MSEdgeHTM", Some("@{x}"))), (Some("Navegador da Lua".to_owned()), Some("Microsoft Edge".to_owned())));
        assert_eq!((with("ChromeHTML", None).as_deref(), with("x", None), with("", None)), (Some("Google Chrome"), None, None));
        let here = std::env::current_exe().expect("this program").to_string_lossy().into_owned();
        assert_eq!(located("Google Chrome", &|_, _, _| Some(here.clone())), None);
        assert_eq!((located("Steam", &|_, _, _| Some(here.clone())), located("edge", &|_, _, _| None)), (None, None));
    }

    #[test]
    fn a_window_that_only_came_to_the_front_is_not_it() {
        assert!(other(false, 800) && !other(true, 800) && !other(false, 4500));
    }

    /// "programa que já estava aberto, com outro título", in src/TestsAgent.cs.
    #[test]
    fn a_program_that_was_already_open() {
        for (app, name, is) in [
            ("steamwebhelper", "steam", true), ("steam", "steam", true), ("chrome", "steam", false), ("explorer", "steam", false),
            ("Discord", "discord", true), ("notepad", "bloco de notas", false),
        ] {
            assert_eq!(runs(app, name), is, "{app} {name}");
        }
    }
}
