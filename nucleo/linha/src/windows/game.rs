//! Is this program a game? By where it was installed and by what Windows and the stores already know about it: `Library.Identify`,
//! `Library.Suspect` and `Arbiter` of src/. A game without a border is a window like any other, so the screen alone does not tell.
//! Only files are read here, and only what the stores wrote about the program that is in front.
use boxbox_agente::json::Json;
use boxbox_sistema::registry::Hive;
use std::fs::File;
use std::io::{Read, Seek, SeekFrom};
use std::path::{Path, PathBuf};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Kind {
    Game,
    /// Nobody knows it. It is one when it takes the whole screen and draws hard.
    Suspect,
    Other,
}

/// What Windows and the stores wrote.
pub struct Notes<'a> {
    pub text: &'a dyn Fn(Hive, &str, &str) -> Option<String>,
    pub keys: &'a dyn Fn(Hive, &str) -> Vec<String>,
    /// Where the two launchers of Epic keep what they installed.
    pub epic: [Option<PathBuf>; 2],
}

impl Notes<'_> {
    /// The two folders of Epic in this computer.
    pub fn homes() -> [Option<PathBuf>; 2] {
        let at = |name: &str, more: &str| std::env::var_os(name).map(PathBuf::from).filter(|p| p.is_absolute()).map(|p| p.join(more));
        [at("ProgramData", r"Epic\EpicGamesLauncher\Data"), at("LOCALAPPDATA", "com.epicgames.eglv2")]
    }
}

/// Runs through a program with another name, from any folder of any disk.
const KNOWN: [&str; 1] = ["vodka.exe"];
const HELPERS: [&str; 19] = [
    "launcher", "helper", "overlay", "crash", "anticheat", "easyanticheat", "beservice", "setup", "install", "riotclient", "wallpaper",
    "eadesktop", "webhelper", "vc_redist", "clientux", "clientservices", "leagueclient", "dxwebsetup", "benchmarktool",
];
const FOLDERS: [&str; 11] = [
    r"\xboxgames\", r"\epic games\", r"\riot games\", r"\ea games\", r"\origin games\", r"\gog games\", r"\gog galaxy\games\",
    r"\ubisoft game launcher\games\", r"\battle.net\games\", r"\games\", r"\jogos\",
];
const STEAM: &str = r"\steamapps\common\";
/// Things that Steam installs beside games.
const TOOLS: [&str; 4] = [r"\common\wallpaper_engine\", r"\common\steamworks shared\", r"\common\steamvr\", r"\common\proton"];
/// The whole screen and a busy graphics chip, and still not games.
const NEVER: [&str; 77] = [
    "explorer", "chrome", "msedge", "firefox", "brave", "opera", "vlc", "mpc-hc64", "mpv", "obs64", "discord", "blender", "photoshop",
    "afterfx", "adobe premiere pro", "resolve", "davinci resolve", "powerpnt", "code", "devenv", "unity", "unrealeditor", "steam",
    "steamwebhelper", "applicationframehost", "netflix", "spotify", "lockapp", "shellexperiencehost", "searchhost", "taskmgr", "boxbox",
    "throttlestop", "msiafterburner", "teams", "ms-teams", "zoom", "whatsapp", "mstsc", "vmconnect", "docker desktop", "figma",
    "wallpaper32", "wallpaper64", "photos", "microsoft.media.player", "video.ui", "nvidia app", "geforcenow", "lghub", "snippingtool",
    "screenclippinghost", "screensketch", "screenrec", "sharex", "lightshot", "greenshot", "mspaint", "notepad", "winword", "excel",
    "outlook", "acrobat", "acrord32", "soffice.bin", "claude", "chatgpt", "cursor", "windowsterminal", "moonlight", "parsecd", "anydesk",
    "teamviewer", "llama-server", "sd-server", "boxbox-linha", "boxbox-janela",
];

/// `path`: the whole path of the program, as Windows gives it.
pub fn kind(path: &str, notes: &Notes) -> Kind {
    // Windows does not tell large letters from small ones in a path.
    let p = path.to_lowercase();
    let exe = p.rsplit('\\').next().unwrap_or("");
    if exe.is_empty() {
        return Kind::Other;
    }
    if KNOWN.contains(&exe) {
        return Kind::Game;
    }
    let steam = p.find(STEAM);
    let never = NEVER.contains(&exe.strip_suffix(".exe").unwrap_or(exe));
    if HELPERS.iter().any(|h| exe.contains(h)) || TOOLS.iter().any(|t| p.contains(t)) || never && steam.is_none() {
        return Kind::Other;
    }
    if let Some(at) = steam {
        let folder = p[at + STEAM.len()..].split_once('\\').map(|(folder, _)| folder);
        return match folder {
            Some(folder) if steam_says_other(&p[..at], folder, notes) => Kind::Other,
            _ => Kind::Game,
        };
    }
    let (epic, sheet) = (epic(&p, &notes.epic), gog(&p));
    let inside = |folder: &str| p.contains(&format!(r"\epic games\{folder}\"));
    let engine = p.split_once(r"\epic games\ue_").is_some_and(|(_, v)| v.trim_start_matches(|c: char| c.is_ascii_digit() || c == '.').starts_with('\\'));
    match epic {
        Some(v) if v < 0 => return Kind::Other,
        None if engine || inside("launcher") || inside("directxredist") || sheet < 0 => return Kind::Other,
        Some(_) => return Kind::Game,
        None => {}
    }
    let windows = p.contains(r"\windows\");
    if place(&p, notes) || played(&p, notes) || !windows && sheet > 0 {
        Kind::Game
    } else if windows {
        Kind::Other
    } else {
        Kind::Suspect
    }
}

/// `Library.FromFolder`: the folders where games are installed.
fn place(p: &str, notes: &Notes) -> bool {
    let Some((at, f)) = FOLDERS.iter().find_map(|f| p.find(f).map(|at| (at, *f))) else { return false };
    let from = at + f.len();
    match f {
        // Anybody makes a folder with this name, and puts anything there.
        r"\games\" | r"\jogos\" => plays(p, p[from..].find('\\').map(|end| &p[..from + end]), notes),
        r"\xboxgames\" => {
            let whole = p[at..].find(r"\content\").map(|end| &p[..at + end]).filter(|w| Path::new(w).is_dir());
            whole.is_none_or(|w| Path::new(&format!(r"{w}\Content\MicrosoftGame.config")).is_file())
        }
        _ => true,
    }
}

/// The list Windows keeps for its own game mode. The letter of the disk is left out: an external one may come back with another.
fn played(p: &str, notes: &Notes) -> bool {
    const LIST: &str = r"System\GameConfigStore\Children";
    let tail = |p: &str| p.char_indices().nth(2).map(|(i, _)| p[i..].to_owned());
    let own = tail(p);
    let of = |key: String| (notes.text)(Hive::Person, &format!(r"{LIST}\{key}"), "MatchedExeFullPath");
    (notes.keys)(Hive::Person, LIST).into_iter().filter_map(of).any(|w| w.len() > 3 && tail(&w.to_lowercase()) == own)
}

// ---- Steam

/// A field of a file of Steam: `"name"   "value"`.
fn field(text: &str, name: &str) -> Option<String> {
    text.lines().find_map(|l| {
        let mut parts = l.split('"').skip(1).step_by(2);
        parts.next().filter(|k| k.eq_ignore_ascii_case(name)).and_then(|_| parts.next()).map(str::to_owned)
    })
}

/// Steam sells programs too, like one that sets up a controller. `apps`: the folder before "steamapps".
fn steam_says_other(apps: &str, folder: &str, notes: &Notes) -> bool {
    const OTHER: [&str; 10] = ["tool", "application", "config", "video", "music", "driver", "hardware", "series", "episode", "guide"];
    let find = || {
        let files = std::fs::read_dir(format!(r"{apps}\steamapps")).ok()?;
        let sheets = files.flatten().map(|f| f.path()).filter(|f| {
            let n = f.file_name().map(|n| n.to_string_lossy().to_lowercase()).unwrap_or_default();
            n.starts_with("appmanifest_") && n.ends_with(".acf")
        });
        let app = sheets.filter_map(|f| short_text(&f)).find(|t| field(t, "installdir").is_some_and(|d| d.to_lowercase() == folder)).and_then(|t| field(&t, "appid"))?;
        let steam = (notes.text)(Hive::Person, r"Software\Valve\Steam", "SteamPath")?.replace('/', r"\");
        sort(Path::new(&steam), app.trim().parse().ok()?)
    };
    find().is_some_and(|k| OTHER.contains(&k.as_str()))
}

/// What Steam calls it: "game", "demo", "tool". Its files are large, so only the sheet of this one is read.
fn sort(steam: &Path, app: u32) -> Option<String> {
    let files = std::fs::read_dir(steam.join("appcache").join("appinfo")).ok()?;
    let named = |f: &PathBuf| f.file_name().is_some_and(|n| n.to_string_lossy().starts_with("appinfo_")) && f.extension().is_some_and(|e| e == "vdf");
    files.flatten().map(|f| f.path()).filter(named).find_map(|f| sort_in(&mut File::open(f).ok()?, app))
}

fn number(b: &[u8], at: usize) -> Option<u32> {
    Some(u32::from_le_bytes(b.get(at..at.checked_add(4)?)?.try_into().ok()?))
}

/// This many bytes from there, or None when the file ends before.
fn piece(f: &mut (impl Read + Seek), at: u64, many: usize) -> Option<Vec<u8>> {
    let whole = f.seek(SeekFrom::End(0)).ok()?;
    if at.checked_add(many as u64)? > whole {
        return None;
    }
    f.seek(SeekFrom::Start(at)).ok()?;
    let mut b = vec![0; many];
    f.read_exact(&mut b).ok()?;
    Some(b)
}

fn sort_in(f: &mut (impl Read + Seek), app: u32) -> Option<String> {
    let top = piece(f, 0, 44)?;
    let (many, side, names) = (number(&top, 16)? as usize, number(&top, 20)? as usize, number(&top, 28)? as usize);
    if number(&top, 0)? != 0x0756_442A || many > 100_000 || side != many * 80 || names > 64 << 20 {
        return None;
    }
    let list = piece(f, 44, side)?;
    let one = (0..many).map(|i| i * 80).find(|i| number(&list, *i) == Some(app))?;
    let (start, from, size) = (44 + side as u64, number(&list, one + 4)?, number(&list, one + 8)? as usize);
    if !(24..64 << 20).contains(&size) {
        return None;
    }
    let sheet = piece(f, start + names as u64 + u64::from(from), size)?;
    let table = piece(f, start, names)?;
    let table: Vec<&[u8]> = table.split(|b| *b == 0).collect();
    typed(sheet.get(20..)?, &table)
}

/// Walks the pairs of a sheet until the "type" of its "common" part. `Owned.Every`.
fn typed(b: &[u8], table: &[&[u8]]) -> Option<String> {
    let (mut path, mut at): (Vec<&[u8]>, usize) = (Vec::new(), 0);
    while let Some(kind) = b.get(at) {
        at += 1;
        if matches!(kind, 8 | 11) {
            path.pop()?;
            continue;
        }
        let name = *table.get(number(b, at)? as usize)?;
        at += 4;
        match kind {
            0 if path.len() < 60 => path.push(name),
            1 => {
                let end = at + b.get(at..)?.iter().position(|c| *c == 0)?;
                if name == b"type" && path.last() == Some(&b"common".as_slice()) {
                    return Some(String::from_utf8_lossy(&b[at..end]).to_lowercase());
                }
                at = end + 1;
            }
            7 | 10 => at += 8,
            2 | 3 | 4 | 6 => at += 4,
            _ => return None,
        }
    }
    None
}

// ---- Epic

/// The categories: 1 a game, -1 a program, an engine or an extra, 0 it does not say.
fn sold<'a>(paths: impl Iterator<Item = &'a str>) -> i32 {
    const OTHER: [&str; 8] = ["applications", "software", "engines", "addons", "digitalextras", "plugins", "assets", "projects"];
    let mut other = 0;
    for p in paths {
        let p = p.trim().to_lowercase();
        let top = p.split('/').next().unwrap_or("");
        if top == "games" {
            return 1;
        }
        if OTHER.contains(&top) {
            other = -1;
        }
    }
    other
}

/// What Epic installed there: its folder, and what it is.
type Sold = (String, i32);

fn way(s: &str) -> String {
    s.replace('/', r"\").trim_end_matches('\\').to_lowercase()
}

fn categories(list: Option<&Json>) -> i32 {
    sold(list.map(Json::list).unwrap_or_default().iter().filter_map(|c| c.str().or_else(|| c.get("path")?.str())))
}

/// One note of the launcher of always. An extra of another game says nothing.
fn old(text: &str) -> Option<Sold> {
    let j = Json::read(text)?;
    let (folder, main) = (way(&j.text("InstallLocation")), j.text("MainGameAppName"));
    let extra = !main.is_empty() && main != j.text("AppName");
    (!extra && !folder.is_empty() && !j.text("DisplayName").is_empty()).then(|| (folder, categories(j.get("AppCategories"))))
}

/// The diary of the new one: the last line of each installation is how it is now.
fn new(diary: &str, catalog: Option<&Json>) -> Vec<Sold> {
    let mut last: Vec<(String, Option<Sold>)> = Vec::new();
    for j in diary.lines().filter_map(Json::read) {
        let (id, folder) = (j.text("installationId"), way(&j.text("dir")));
        if id.is_empty() {
            continue;
        }
        let gone = j.flag("deleted") == Some(true) || folder.is_empty() || !j.text("parentInstallationId").is_empty();
        let about = catalog.and_then(|c| c.get("items")?.get(&j.text("itemId"))?.get("item")?.get("categories"));
        let one = (!gone).then(|| (folder, categories(about)));
        match last.iter_mut().find(|l| l.0 == id) {
            Some(was) => was.1 = one,
            None => last.push((id, one)),
        }
    }
    last.into_iter().filter_map(|l| l.1).collect()
}

/// What Epic says of this program. None when it is not hers.
fn epic(p: &str, homes: &[Option<PathBuf>; 2]) -> Option<i32> {
    let mut all: Vec<Sold> = Vec::new();
    if let Some(notes) = homes[0].as_ref().and_then(|h| std::fs::read_dir(h.join("Manifests")).ok()) {
        let sheets = notes.flatten().map(|f| f.path()).filter(|f| f.extension().is_some_and(|e| e == "item"));
        all.extend(sheets.filter_map(|f| old(&short_text(&f)?)));
    }
    if let Some(home) = &homes[1] {
        let catalog = || Json::read(&short_text(&home.join("cache").join("prod").join("catalog-cache.json"))?);
        if let Some(diary) = short_text(&home.join("installations.jsonl")) {
            all.extend(new(&diary, catalog().as_ref()));
        }
    }
    let own = |f: &str| f.len() > 3 && p.strip_prefix(f).is_some_and(|rest| rest.starts_with('\\'));
    // The deepest folder; when two notes have the same one, the first.
    all.iter().rev().filter(|s| own(&s.0)).max_by_key(|s| s.0.len()).map(|s| s.1)
}

fn short_text(f: &Path) -> Option<String> {
    let small = std::fs::metadata(f).is_ok_and(|m| m.is_file() && m.len() <= 64 << 20);
    let b = small.then(|| std::fs::read(f).ok())??;
    Some(String::from_utf8_lossy(&b).trim_start_matches('\u{feff}').to_owned())
}

// ---- GOG

/// The sheet GOG leaves beside each game. `inside`: the program, from the folder of the sheet. 1 it plays, -1 it is there for
/// something else, like settings or a manual, 0 it is not in the sheet. An extra of a game says nothing.
fn sheet(text: &str, inside: &str) -> (i32, bool) {
    let Some(j) = Json::read(text) else { return (0, false) };
    let root = j.text("rootGameId");
    if !root.is_empty() && root != j.text("gameId") {
        return (0, false);
    }
    let (named, mut say) = (!j.text("name").is_empty(), 0);
    for t in j.get("playTasks").map(Json::list).unwrap_or_default() {
        let (kind, at) = (t.text("category"), t.text("path").replace('/', r"\").trim_start_matches('\\').to_lowercase());
        if kind.is_empty() || at != inside {
            continue;
        }
        if kind == "game" || kind == "launcher" {
            return (1, named);
        }
        say = -1;
    }
    (say, named)
}

/// The same, going up from the program until a sheet is found. A game without a name is not told apart from what is loose there.
fn gog(p: &str) -> i32 {
    let mut folder = p;
    for _ in 0..6 {
        let Some(at) = folder.rfind('\\') else { return 0 };
        folder = &folder[..at];
        if folder.len() <= 3 {
            return 0;
        }
        let Ok(files) = std::fs::read_dir(folder) else { continue };
        let named = |f: &PathBuf| {
            let n = f.file_name().map(|n| n.to_string_lossy().to_lowercase()).unwrap_or_default();
            n.starts_with("goggame-") && n.ends_with(".info")
        };
        let sheets: Vec<PathBuf> = files.flatten().map(|f| f.path()).filter(named).collect();
        if sheets.is_empty() {
            continue;
        }
        let inside = p[folder.len()..].trim_start_matches('\\');
        let (mut say, mut known) = (0, false);
        for (one, named) in sheets.iter().filter_map(|f| short_text(f)).map(|t| sheet(&t, inside)) {
            known |= named;
            if one != 0 {
                say = one;
            }
        }
        return if say > 0 && !known { 0 } else { say };
    }
    0
}

// ---- a folder called Games, or Jogos

/// `root`: the folder of this one inside Games, None when it is loose there. A disk that is away cannot be looked at, and what
/// was known about it stays. `Arbiter.Plays`.
fn plays(p: &str, root: Option<&str>, notes: &Notes) -> bool {
    let there = root.map_or_else(|| Path::new(p).is_file(), |r| Path::new(r).is_dir());
    !there || root.is_some_and(|r| signs(Path::new(r))) || ubisoft(p, notes) || File::open(p).is_ok_and(|mut f| draws(&needs(&mut f)))
}

fn ubisoft(p: &str, notes: &Notes) -> bool {
    const LIST: &str = r"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs";
    let of = |key: String| (notes.text)(Hive::Computer, &format!(r"{LIST}\{key}"), "InstallDir");
    (notes.keys)(Hive::Computer, LIST).into_iter().filter_map(of).map(|d| way(&d)).any(|d| d.len() > 3 && p.starts_with(&format!(r"{d}\")))
}

/// What only an engine of games, or a protection against cheats, leaves in a folder. Not deep: what matters is near the top.
fn signs(root: &Path) -> bool {
    let (mut wait, mut seen) = (std::collections::VecDeque::from([(root.to_owned(), 0)]), 0);
    while let Some((folder, deep)) = wait.pop_front() {
        seen += 1;
        if seen > 300 {
            return false;
        }
        let Ok(files) = std::fs::read_dir(folder) else { continue };
        for f in files.flatten() {
            let (name, is) = (f.file_name().to_string_lossy().to_lowercase(), f.file_type().is_ok_and(|t| t.is_dir()));
            let guard = deep < 3 && matches!(name.as_str(), "easyanticheat" | "battleye" | "monobleedingedge" | "paks");
            if is && guard || !is && engine(&name) {
                return true;
            }
            if is && deep < 3 {
                wait.push_back((f.path(), deep + 1));
            }
        }
    }
    false
}

/// A file that only an engine of games has. The name in small letters.
fn engine(name: &str) -> bool {
    const FILES: [&str; 20] = [
        "unityplayer.dll", "gameassembly.dll", "globalgamemanagers", "maindata", "binkw32.dll", "binkw64.dll", "bink2w32.dll", "bink2w64.dll",
        "data.win", "nvngx_dlss.dll", "nvngx_dlssg.dll", "sl.interposer.dll", "libxess.dll", "monogame.framework.dll", "fna.dll",
        "microsoft.xna.framework.dll", "microsoft.xna.framework.game.dll", "love.dll", "microsoftgame.config", "fmod64.dll",
    ];
    const ENDS: [&str; 13] = [
        "-win64-shipping.exe", "-win32-shipping.exe", "-wingdk-shipping.exe", ".rgss3a", ".rgss2a", ".rgssad", ".pck", ".rpa", ".bsa", ".ba2",
        ".vpk", ".wad", ".forge",
    ];
    let between = |a: &str, b: &str| name.strip_prefix(a).and_then(|n| n.strip_suffix(b));
    let digits = |s: Option<&str>| s.is_some_and(|s| !s.is_empty() && s.bytes().all(|b| b.is_ascii_digit()));
    let sound = between("fmod", ".dll").map(|s| s.strip_suffix("64").unwrap_or(s)).map(|s| s.strip_suffix('l').unwrap_or(s));
    FILES.contains(&name)
        || ENDS.iter().any(|e| name.len() > e.len() && name.ends_with(e))
        || matches!(sound, Some("" | "ex" | "studio"))
        || digits(between("oo2core_", "_win64.dll"))
        || digits(between("goggame-", ".info"))
        || between("physx", ".dll").is_some_and(|s| s.chars().all(|c| c.is_alphanumeric() || c == '_'))
}

/// The libraries a program asks Windows for when it opens, by the table at its start. Empty when it is not a program of Windows.
fn needs(f: &mut (impl Read + Seek)) -> Vec<String> {
    let mut l = Vec::new();
    let _ = table(f, &mut l);
    l
}

fn table(f: &mut (impl Read + Seek), l: &mut Vec<String>) -> Option<()> {
    let half = |b: &[u8], at: usize| Some(usize::from(u16::from_le_bytes(b.get(at..at + 2)?.try_into().ok()?)));
    let top = piece(f, 0, 64)?;
    let pe = u64::from(number(&top, 0x3C)?);
    let head = piece(f, pe, 256)?;
    let (parts, size) = (half(&head, 6)?, half(&head, 20)?);
    if !top.starts_with(b"MZ") || !head.starts_with(b"PE\0\0") || parts > 96 {
        return None;
    }
    let first = number(&head, 24 + if half(&head, 24)? == 0x20B { 120 } else { 104 })?;
    let rows = piece(f, pe + 24 + size as u64, parts * 40)?;
    let place = |v: u32| {
        rows.as_chunks::<40>().0.iter().find_map(|r| {
            let (wide, from, raw, at) = (number(r, 8)?, number(r, 12)?, number(r, 16)?, number(r, 20)?);
            (v >= from && v - from < wide.max(raw)).then(|| u64::from(at) + u64::from(v - from))
        })
    };
    let from = place(first).filter(|_| first != 0)?;
    for i in 0..400 {
        let name = place(number(&piece(f, from + i * 20 + 12, 4)?, 0).filter(|n| *n != 0)?)?;
        f.seek(SeekFrom::Start(name)).ok()?;
        let mut b = Vec::new();
        f.by_ref().take(80).read_to_end(&mut b).ok()?;
        l.push(String::from_utf8_lossy(b.split(|c| *c == 0).next()?).to_lowercase());
    }
    None
}

/// It draws in three dimensions and listens to a controller: a player of videos does the first, a tool for controllers the second.
fn draws(needs: &[String]) -> bool {
    let is = |n: &str, of: &dyn Fn(&str) -> bool| n.strip_suffix(".dll").is_some_and(of);
    let picture = |n: &str| matches!(n, "dxgi" | "ddraw" | "opengl32" | "vulkan-1") || n.strip_prefix("d3d").is_some_and(|v| !v.is_empty() && v.bytes().all(|b| b.is_ascii_digit()));
    let hands = |n: &str| n.starts_with("xinput") || matches!(n, "dinput" | "dinput8" | "gameinput");
    needs.iter().any(|n| is(n, &picture)) && needs.iter().any(|n| is(n, &hands))
}

#[cfg(test)]
#[path = "game_tests.rs"]
mod tests;
