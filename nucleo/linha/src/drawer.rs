//! The files of the person: finds them, puts a folder in order, moves, copies, renames and sends to the trash, and brings back what was
//! moved. `Drawer` and `Shift` of the C#. It only works in the six folders of the person, writes over nothing and erases nothing, and the
//! list of where everything was goes to the disk before the first file does.
use boxbox_agente::sum::sha256;
use crate::picture::base64;
use crate::{home, made, papers, store};
use boxbox_agente::cells;
use boxbox_agente::clock::{whole_date, Moment};
use boxbox_agente::json::Json;
use boxbox_agente::lang::t;
use boxbox_agente::shelf::{self, action, clean, has, kind, label, many, question, secret, size, sought, Files, FOLDERS};
use boxbox_agente::talk::is_in;
use boxbox_agente::tr;
use boxbox_sistema::{trash, turn};
use std::collections::{HashSet, VecDeque};
use std::fs::{self, File, Metadata, OpenOptions};
use std::io::{ErrorKind, Result as Io};
use std::path::{Component, Path, PathBuf};
use std::time::{Duration, Instant, SystemTime, UNIX_EPOCH};

pub const FILE: &str = "arquivos.json";
const MOST: usize = 200;
/// How big a spreadsheet may be to be written in, and where the ones of before are kept.
const SHEET: u64 = 30 << 20;
const FILES_BEFORE: &str = "planilhas-de-antes";
/// How many moves can be undone.
const KEPT: usize = 20;
const ONLY: &str = "Só mexo em arquivos de Downloads, Área de trabalho, Documentos, Imagens, Vídeos e Músicas.";
const BUSY: &str = "Outra parte do Box Box está mexendo em arquivos agora. Não mexi em nada; tente de novo quando ela terminar.";

const STUCK: [&str; 2] = if cfg!(windows) {
    [" está em uso ou o Windows não deixou mexer. Feche e diga de novo “desfaz os arquivos”.", " estão em uso ou o Windows não deixou mexer. Feche e diga de novo “desfaz os arquivos”."]
} else {
    [" está em uso ou o sistema não deixou mexer. Feche e diga de novo “desfaz os arquivos”.", " estão em uso ou o sistema não deixou mexer. Feche e diga de novo “desfaz os arquivos”."]
};
const NONE: &str = if cfg!(windows) { "Não mexi em nenhum: estão em uso, mudaram de lugar ou o Windows não deixou." } else { "Não mexi em nenhum: estão em uso, mudaram de lugar ou o sistema não deixou." };

/// Something that sends a file to the trash, and says whether it went.
type Bin = fn(&Path, Moment) -> bool;

pub struct Drawer {
    /// Where each of [`FOLDERS`] is.
    places: Vec<(&'static str, PathBuf)>,
    person: PathBuf,
    /// The list of what can be undone.
    list: PathBuf,
    bin: Bin,
}

struct Found {
    path: PathBuf,
    size: u64,
    at: SystemTime,
}

/// The attributes of Windows: hidden, of the system, and what leads somewhere else.
fn apart(path: &Path, m: &Metadata) -> bool {
    #[cfg(windows)]
    let set = std::os::windows::fs::MetadataExt::file_attributes(m) & (0x2 | 0x4 | 0x400) != 0;
    #[cfg(not(windows))]
    let set = false;
    set || m.is_symlink() || !cfg!(windows) && path.file_name().is_some_and(|n| n.to_string_lossy().starts_with('.'))
}

fn name(p: &Path) -> String {
    p.file_name().unwrap_or_default().to_string_lossy().into_owned()
}

fn end(p: &Path) -> String {
    p.extension().unwrap_or_default().to_string_lossy().to_lowercase()
}

fn there(p: &Path) -> bool {
    p.symlink_metadata().is_ok()
}

/// "nota (2).txt".
fn numbered(p: &Path, n: usize) -> PathBuf {
    let stem = p.file_stem().unwrap_or_default().to_string_lossy();
    let end = p.extension().map_or(String::new(), |e| format!(".{}", e.to_string_lossy()));
    p.with_file_name(format!("{stem} ({n}){end}"))
}

/// The same place, for a system where big and small letters are the same.
fn folded(p: &Path) -> String {
    let s = p.to_string_lossy();
    if cfg!(any(windows, target_os = "macos")) { s.to_lowercase() } else { s.into_owned() }
}

/// Its name is taken before anything is moved: a file that appears there in the meantime is never written over.
fn into(from: &Path, to: &Path, copy: bool) -> Io<()> {
    let was = fs::metadata(from)?;
    fs::create_dir_all(to.parent().ok_or(ErrorKind::InvalidInput)?)?;
    drop(OpenOptions::new().write(true).create_new(true).open(to)?);
    let carried = || {
        fs::copy(from, to)?;
        let f = OpenOptions::new().write(true).open(to)?;
        let _ = was.modified().and_then(|t| f.set_modified(t));
        f.sync_all()?;
        if f.metadata()?.len() == fs::metadata(from)?.len() { Ok(()) } else { Err(ErrorKind::UnexpectedEof.into()) }
    };
    let done = if copy {
        carried()
    } else {
        // To another disk it is a copy, and the first one only goes when the second is whole.
        fs::rename(from, to).or_else(|e| if e.kind() == ErrorKind::CrossesDevices { carried().and_then(|()| fs::remove_file(from)) } else { Err(e) })
    };
    if done.is_err() && there(from) {
        let _ = fs::remove_file(to);
    }
    done
}

#[derive(Debug, Clone)]
struct Moved {
    /// As it is in the file, for what this does not know.
    all: Json,
    what: String,
    files: Vec<(PathBuf, PathBuf)>,
    made: Vec<PathBuf>,
    undone: bool,
}

impl Moved {
    fn new(what: &str, folder: &Path, files: Vec<(PathBuf, PathBuf)>, now: Moment) -> Moved {
        let text = |s: String| Json::Text(s);
        let all = vec![("Time".to_owned(), text(now.stamp())), ("What".to_owned(), text(what.to_owned())), ("Folder".to_owned(), text(folder.to_string_lossy().into_owned()))];
        Moved { all: Json::Map(all), what: what.to_owned(), files, made: Vec::new(), undone: false }
    }

    fn read(all: &Json) -> Option<Moved> {
        let path = |j: &Json| j.str().map(PathBuf::from);
        let pair = |j: &Json| Some((path(j.list().first()?)?, path(j.list().get(1)?)?));
        let files = all.get("Files").filter(|f| matches!(f, Json::List(_)))?.list().iter().filter_map(pair).collect();
        Some(Moved { all: all.clone(), what: all.text("What"), files, made: all.get("Made").map_or(&[][..], Json::list).iter().filter_map(path).collect(), undone: all.flag("Undone") == Some(true) })
    }

    fn write(&self) -> Json {
        let text = |p: &PathBuf| Json::Text(p.to_string_lossy().into_owned());
        let mut all = self.all.clone();
        all.put("Files", Json::List(self.files.iter().map(|(a, b)| Json::List(vec![text(a), text(b)])).collect()));
        all.put("Made", Json::List(self.made.iter().map(text).collect()));
        all.put("Undone", Json::Bool(self.undone));
        all
    }
}

/// Where the desktops of Linux say that each folder is: its name is in the language of the person.
fn told(list: &str, key: &str, person: &Path) -> Option<PathBuf> {
    let line = list.lines().find_map(|l| l.trim().strip_prefix(key)?.strip_prefix('='))?;
    let at = line.trim().trim_matches('"').replace("\\\"", "\"");
    let at = at.strip_prefix("$HOME").map_or_else(|| PathBuf::from(&at), |r| person.join(r.trim_start_matches('/')));
    // One that was turned off is the whole folder of the person, and that is not one of the six.
    (at.is_absolute() && at != person).then_some(at)
}

impl Drawer {
    /// `beside`: where the list of what can be undone is kept.
    pub fn here(beside: &Path) -> Option<Drawer> {
        let person = std::env::home_dir().filter(|p| p.is_absolute())?;
        let own = |id: &str| match id {
            "downloads" => "Downloads",
            "desktop" => "Desktop",
            "documents" => "Documents",
            "pictures" => "Pictures",
            "videos" if cfg!(target_os = "macos") => "Movies",
            "videos" => "Videos",
            _ => "Music",
        };
        let list = if cfg!(target_os = "linux") {
            let config = std::env::var_os("XDG_CONFIG_HOME").map(PathBuf::from).filter(|p| p.is_absolute()).unwrap_or_else(|| person.join(".config"));
            fs::read_to_string(config.join("user-dirs.dirs")).unwrap_or_default()
        } else {
            String::new()
        };
        let listed = |id: &str| {
            use boxbox_sistema::registry::{text, Hive};
            let (windows, linux) = match id {
                "downloads" => ("{374DE290-123F-4565-9164-39C4925E467B}", "XDG_DOWNLOAD_DIR"),
                "desktop" => ("Desktop", "XDG_DESKTOP_DIR"),
                "documents" => ("Personal", "XDG_DOCUMENTS_DIR"),
                "pictures" => ("My Pictures", "XDG_PICTURES_DIR"),
                "videos" => ("My Video", "XDG_VIDEOS_DIR"),
                _ => ("My Music", "XDG_MUSIC_DIR"),
            };
            let known = text(Hive::Person, r"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", windows).map(PathBuf::from).filter(|p| p.is_absolute());
            known.or_else(|| told(&list, linux, &person))
        };
        let places = FOLDERS.iter().map(|f| (f.0, listed(f.0).unwrap_or_else(|| person.join(own(f.0))))).collect();
        Some(Drawer { places, list: beside.to_owned(), bin: |f, now| trash::throw(f, &now.stamp()).is_ok(), person })
    }

    /// All of them inside this folder, with the names that they have in English. For the tests.
    pub fn at(person: &Path, list: &Path, bin: Bin) -> Drawer {
        let places = [("downloads", "Downloads"), ("desktop", "Desktop"), ("documents", "Documents"), ("pictures", "Pictures"), ("videos", "Videos"), ("music", "Music")];
        Drawer { places: places.iter().map(|(id, n)| (*id, person.join(n))).collect(), person: person.to_owned(), list: list.to_owned(), bin }
    }

    /// Where each of the six is.
    pub fn places(&self) -> &[(&'static str, PathBuf)] {
        &self.places
    }

    fn folder(&self, id: &str) -> &Path {
        self.places.iter().find(|p| p.0 == id).map_or(&self.person, |p| &p.1)
    }

    /// Whether it is inside one of the folders, with nothing on the way that leads somewhere else.
    fn inside(&self, path: &Path) -> bool {
        if !path.is_absolute() || path.components().any(|c| matches!(c, Component::ParentDir | Component::CurDir)) {
            return false;
        }
        let whole = PathBuf::from(folded(path));
        self.places.iter().any(|(_, root)| {
            whole.starts_with(folded(root)) && path.ancestors().take_while(|p| folded(p) != folded(root)).all(|p| p.symlink_metadata().map_or(true, |m| !m.is_symlink() && !leads(&m)))
        })
    }

    /// "Downloads", "Documentos/Notas", or a whole path.
    fn place(&self, to: &str) -> Option<PathBuf> {
        let to = to.trim().trim_matches('"');
        if to.is_empty() {
            return None;
        }
        let whole = to.strip_prefix("~/").map_or_else(|| PathBuf::from(to), |r| self.person.join(r));
        let at = if whole.is_absolute() {
            whole
        } else {
            let (id, rest) = shelf::place(to)?;
            if rest.split('/').any(|p| matches!(p, ".." | ".")) {
                return None;
            }
            rest.split('/').filter(|p| !p.is_empty()).fold(self.folder(id).to_owned(), |f, p| f.join(p))
        };
        self.inside(&at).then_some(at)
    }

    /// Why this one is not touched. None when it may be.
    fn bad(&self, file: &Path) -> Option<String> {
        if !self.inside(file) {
            return Some(t(ONLY));
        }
        match file.symlink_metadata() {
            Ok(m) if m.is_file() => apart(file, &m).then(|| if cfg!(windows) { t("Esse arquivo é do Windows ou está escondido. Eu não mexo.") } else { t("Esse arquivo está escondido. Eu não mexo.") }),
            _ => Some(tr!("Não achei o arquivo {}.", name(file))),
        }
    }

    /// Files whose names have the words, the newest first, and whether everything was looked at. It gives up after a while instead of
    /// making anybody wait.
    fn find(&self, words: &str, most: Duration) -> (Vec<Found>, bool) {
        let (sought, mut l) = (sought(words), Vec::new());
        if sought.is_empty() {
            return (l, true);
        }
        let until = Instant::now() + most;
        let mut seen = HashSet::new();
        let mut go: VecDeque<PathBuf> = self.places.iter().map(|p| p.1.clone()).filter(|p| p.is_dir() && seen.insert(folded(p))).collect();
        while let Some(d) = go.pop_front() {
            for f in fs::read_dir(&d).into_iter().flatten().flatten() {
                if Instant::now() > until {
                    l.sort_by_key(|f: &Found| std::cmp::Reverse(f.at));
                    return (l, false);
                }
                let path = f.path();
                let Ok(m) = f.metadata() else { continue };
                if apart(&path, &m) {
                    continue;
                }
                if m.is_dir() {
                    if name(&path) != "node_modules" && seen.insert(folded(&path)) {
                        go.push_back(path);
                    }
                } else if has(&name(&path), &sought) {
                    l.push(Found { size: m.len(), at: m.modified().unwrap_or(UNIX_EPOCH), path });
                }
            }
        }
        l.sort_by_key(|f| std::cmp::Reverse(f.at));
        (l, true)
    }

    fn short(&self, p: &Path) -> String {
        p.strip_prefix(&self.person).unwrap_or(p).display().to_string()
    }

    fn found(&self, words: &str) -> String {
        let (l, whole) = self.find(words, Duration::from_secs(6));
        if l.is_empty() {
            return tr!("Não achei nenhum arquivo com “{}” no nome nas suas pastas{}", words, t(if whole { "." } else { ", mas são muitas e parei no meio. Diga mais uma palavra do nome." }));
        }
        let zone = home::zone();
        let line = |f: &Found| {
            format!("\n• {}, {}, {}", self.short(&f.path), size(f.size), whole_date(local(f.at, zone)))
        };
        let head = if l.len() == 1 { t("Achei:") } else { tr!("Achei {}, os mais novos primeiro:", l.len()) };
        l.iter().take(5).fold(head, |s, f| s + &line(f))
    }

    fn heavy(&self, id: &str) -> String {
        let at = self.folder(id);
        let Ok(all) = fs::read_dir(at) else { return tr!("Não achei a pasta {}.", label(id)) };
        let (until, mut whole) = (Instant::now() + Duration::from_secs(8), true);
        let mut l: Vec<(String, u64)> = Vec::new();
        for f in all.flatten() {
            let Some(m) = f.metadata().ok().filter(|m| !m.is_symlink() && !leads(m)) else { continue };
            l.push((name(&f.path()), if m.is_dir() { weigh(f.path(), until, &mut whole) } else { m.len() }));
        }
        if l.is_empty() {
            return tr!("{} está vazia.", label(id));
        }
        l.sort_by_key(|f| std::cmp::Reverse(f.1));
        let head = tr!("{} ocupa {}{}. O que mais pesa:", label(id), if whole { String::new() } else { t("mais de ") }, size(l.iter().map(|f| f.1).sum()));
        l.iter().take(5).fold(head, |s, (n, b)| format!("{s}\n• {n}, {}", size(*b)))
    }

    /// Where each loose file would go. A folder that somebody made stays as it is, and so does what is still arriving.
    fn plan(&self, id: &str, month: bool, now: Moment) -> Vec<(PathBuf, PathBuf)> {
        let (folder, zone, mut taken) = (self.folder(id), home::zone(), HashSet::new());
        let mut l: Vec<(PathBuf, Metadata)> = fs::read_dir(folder).into_iter().flatten().flatten().filter_map(|f| Some((f.path(), f.metadata().ok()?))).collect();
        l.sort_by(|a, b| a.0.cmp(&b.0));
        let stays = |p: &Path, m: &Metadata, at: Moment| !m.is_file() || apart(p, m) || is_in(&end(p), "lnk url desktop webloc ini crdownload part partial tmp download opdownload") || (now.seconds() - at.seconds()).abs() < 120;
        let mut all = Vec::new();
        for (p, m) in l {
            let at = local(m.modified().unwrap_or(UNIX_EPOCH), zone);
            if stays(&p, &m, at) {
                continue;
            }
            let (y, mo, _) = at.date();
            let first = folder.join(if month { format!("{y:04}-{mo:02}") } else { t(kind(&end(&p))) }).join(p.file_name().unwrap_or_default());
            let mut to = first.clone();
            for n in 2.. {
                if !there(&to) && taken.insert(folded(&to)) {
                    break;
                }
                to = numbered(&first, n);
            }
            all.push((p, to));
        }
        all
    }

    fn load(&self) -> Vec<Moved> {
        let text = store::load(&self.list).ok().flatten().unwrap_or_default();
        Json::read(String::from_utf8_lossy(&text).trim_start_matches('\u{feff}')).map_or(Vec::new(), |j| j.list().iter().filter_map(Moved::read).collect())
    }

    fn save(&self, l: &[Moved]) -> bool {
        let l = &l[l.len().saturating_sub(KEPT)..];
        store::put(&self.list, Json::List(l.iter().map(Moved::write).collect()).write().as_bytes(), true).is_ok()
    }

    /// One move at a time in the whole computer, from the first look at the list to the last writing of it.
    fn alone(&self, what: impl FnOnce() -> String) -> String {
        if let Some(f) = self.list.parent() {
            let _ = fs::create_dir_all(f);
        }
        match turn::take("BoxBox.Arquivos", &store::beside(&self.list, ".mexe"), Duration::from_secs(60)) {
            Ok(_turn) => what(),
            Err(_) => t(BUSY),
        }
    }

    fn arrange(&self, id: &str, month: bool, now: Moment) -> String {
        let plan = self.plan(id, month, now);
        if plan.is_empty() {
            return tr!("Não há nada solto para organizar em {}.", label(id));
        }
        let mut m = Moved::new(&format!("{id}|{}", if month { "mes" } else { "tipo" }), self.folder(id), plan.clone(), now);
        for d in plan.iter().filter_map(|f| f.1.parent()) {
            if !d.is_dir() && !m.made.iter().any(|x| x == d) {
                m.made.push(d.to_owned());
            }
        }
        let mut all = self.load();
        all.push(m);
        if !self.save(&all) {
            return t("Não consegui gravar a lista do desfazer, então não movi nada.");
        }
        let went: Vec<(PathBuf, PathBuf)> = plan.iter().filter(|(a, b)| into(a, b, false).is_ok()).cloned().collect();
        let (done, stayed) = (went.len(), plan.len() - went.len());
        let says = sum(&went);
        if let Some(m) = all.last_mut() {
            m.files = went;
        }
        self.save(&all);
        let left = match stayed {
            0 => String::new(),
            1 => format!(" {}", t("1 ficou onde estava, porque está em uso.")),
            n => tr!(" {} ficaram onde estavam, porque estão em uso.", n),
        };
        tr!("Organizei {} em {}: {}.{} Para voltar, diga “desfaz os arquivos”.", many(done), label(id), says, left)
    }

    /// Puts back what is still where it was left. A file that changed of place since then, or whose old place is taken, is not touched.
    fn undo(&self, now: Moment) -> String {
        let mut all = self.load();
        let Some(m) = all.iter_mut().rfind(|m| !m.undone) else { return t("Não há nada para desfazer.") };
        let copy = m.what == "copiar";
        if !copy && !matches!(m.what.as_str(), "mover" | "renomear") && !m.what.contains('|') {
            if m.what != cells::OP {
                return t("A última mudança foi feita por outra versão do Box Box, e é ela que desfaz.");
            }
            let (done, says) = Drawer::unwrite(m);
            if done {
                m.undone = true;
                self.save(&all);
            }
            return says;
        }
        let (mut back, mut busy) = (0, Vec::new());
        for (from, to) in m.files.iter().rev() {
            if copy {
                if twin(from, to) {
                    if (self.bin)(to, now) { back += 1 } else { busy.insert(0, (from.clone(), to.clone())) }
                }
                continue;
            }
            // In a system where they are the same, changing "nota" to "Nota" leaves the old name there.
            if !there(to) || there(from) && folded(from) != folded(to) {
                continue;
            }
            if into_back(to, from).is_ok() { back += 1 } else { busy.insert(0, (from.clone(), to.clone())) }
        }
        for d in &m.made {
            // Only when it is empty. The antivirus or the search of the system may still be looking at it.
            for _ in 0..6 {
                match fs::remove_dir(d) {
                    Err(e) if e.kind() != ErrorKind::NotFound && e.kind() != ErrorKind::DirectoryNotEmpty => std::thread::sleep(Duration::from_millis(50)),
                    _ => break,
                }
            }
        }
        let not = m.files.len() - back;
        m.undone = busy.is_empty();
        let left = busy.len();
        if !m.undone {
            m.files = busy;
        }
        if !self.save(&all) && back > 0 {
            return t("Voltei os arquivos, mas não consegui gravar isso no disco.");
        }
        let went = if back == 1 { t("Voltei 1 arquivo") } else { tr!("Voltei {} arquivos", back) };
        if left > 0 {
            let head = if back > 0 { format!("{went}. ") } else { String::new() };
            return head + &many(left) + &t(STUCK[usize::from(left != 1)]);
        }
        if copy {
            let head = match back {
                0 => t("Não tirei nenhuma cópia"),
                1 => t("Mandei 1 cópia") + &t(" para a Lixeira"),
                n => tr!("Mandei {} cópias", n) + &t(" para a Lixeira"),
            };
            return head + &t(if not > 0 { ". Deixei as que já mudaram ou ficaram sem o original." } else { "." });
        }
        let tail = match not {
            0 => String::new(),
            1 => format!(" {}", t("1 ficou, porque já tinha mudado ou o lugar antigo está ocupado.")),
            n => tr!(" {} ficaram, porque já tinham mudado ou o lugar antigo está ocupado.", n),
        };
        tr!("{} para onde estavam.{}", went, tail)
    }

    /// The one file that is meant, by its name or its path.
    fn one(&self, said: &str) -> Result<PathBuf, String> {
        let n = said.trim().trim_matches('"');
        if n.is_empty() {
            return Err("Falta dizer o arquivo.".to_owned());
        }
        if n.contains(['/', '\\']) {
            let whole = n.strip_prefix("~/").map_or_else(|| PathBuf::from(n), |r| self.person.join(r));
            let listed = || self.person.join(n);
            let f = if whole.is_absolute() {
                Some(whole)
            } else {
                // As it is told when files are looked for, or by what people call the folder.
                Some(listed()).filter(|p| self.inside(p) && there(p)).or_else(|| {
                    let (folder, file) = n.rsplit_once(['/', '\\'])?;
                    Some(self.place(folder)?.join(file))
                })
            };
            let f = f.ok_or_else(|| t(ONLY))?;
            return self.bad(&f).map_or(Ok(f), Err);
        }
        let (mut l, _) = self.find(n, Duration::from_secs(5));
        if l.iter().any(|f| name(&f.path).to_lowercase() == n.to_lowercase()) {
            l.retain(|f| name(&f.path).to_lowercase() == n.to_lowercase());
        }
        match l.as_slice() {
            [] => Err(tr!("Não achei o arquivo {}.", n)),
            [f] => self.bad(&f.path).map_or_else(|| Ok(f.path.clone()), Err),
            many => Err(format!("Há {} arquivos com esse nome. Pergunte à pessoa qual deles, ou mande o caminho inteiro: {}", many.len(), many.iter().take(6).map(|f| f.path.display().to_string()).collect::<Vec<_>>().join(" | "))),
        }
    }

    /// Reads the request of the AI: what is to be done, and the question that shows it. Or only the reason why not.
    pub fn order(&self, what: &str, names: &str, to: &str) -> Result<(&'static str, Json, String), String> {
        let op = action(what).ok_or("Use mover, copiar, renomear ou lixeira.")?;
        let mut files: Vec<PathBuf> = Vec::new();
        for n in names.split(['|', '\n']).filter(|n| !n.trim().trim_matches('"').is_empty()) {
            let f = self.one(n)?;
            if !files.contains(&f) {
                files.push(f);
            }
        }
        if files.is_empty() {
            return Err("Falta dizer quais arquivos.".to_owned());
        }
        if files.len() > MOST {
            return Err(format!("São arquivos demais de uma vez. Até {MOST}."));
        }
        let mut goal = String::new();
        if op == "renomear" {
            goal = to.trim().trim_matches('"').to_owned();
            if files.len() > 1 {
                return Err("Renomeie um de cada vez.".to_owned());
            }
            let wrong = |c: char| c < ' ' || matches!(c, '<' | '>' | ':' | '"' | '/' | '\\' | '|' | '?' | '*');
            if goal.is_empty() || goal.contains(wrong) || goal.ends_with('.') || goal.starts_with('.') {
                return Err(t("Esse nome não serve para um arquivo."));
            }
            // The kind of the file stays the same.
            let end = files[0].extension().map_or(String::new(), |e| format!(".{}", e.to_string_lossy()));
            if !goal.to_lowercase().ends_with(&end.to_lowercase()) {
                goal += &end;
            }
            let at = files[0].with_file_name(&goal);
            if there(&at) && folded(&at) != folded(&files[0]) || at == files[0] {
                return Err(t("Já existe um arquivo com esse nome."));
            }
        } else if op != "lixeira" {
            let at = self.place(to).ok_or("Falta o destino: Downloads, Área de trabalho, Documentos, Imagens, Vídeos ou Músicas, com subpasta se quiser.")?;
            goal = at.display().to_string();
        }
        let l: Vec<String> = files.iter().map(|f| f.display().to_string()).collect();
        let ask = question(op, &l, &goal);
        Ok((op, Json::Map(vec![("arquivos".to_owned(), Json::List(l.into_iter().map(Json::Text).collect())), ("destino".to_owned(), Json::Text(goal))]), ask))
    }

    /// Does it. Everything is checked again, since minutes may have gone by.
    pub fn shift(&self, op: &str, files: &[String], goal: &str, now: Moment) -> String {
        self.alone(|| self.shifted(op, files, goal, now))
    }

    fn shifted(&self, op: &str, files: &[String], goal: &str, now: Moment) -> String {
        if files.is_empty() || !matches!(op, "mover" | "copiar" | "renomear" | "lixeira") {
            return t("Não deu certo.");
        }
        let (trash, folder) = (op == "lixeira", PathBuf::from(goal));
        if matches!(op, "mover" | "copiar") && !self.inside(&folder) {
            return t(ONLY);
        }
        let (mut plan, mut taken): (Vec<(PathBuf, PathBuf)>, HashSet<String>) = (Vec::new(), HashSet::new());
        for f in files.iter().map(PathBuf::from).filter(|f| self.bad(f).is_none()) {
            let first = match op {
                "lixeira" => PathBuf::new(),
                "renomear" => f.with_file_name(goal),
                _ => folder.join(f.file_name().unwrap_or_default()),
            };
            if op == "mover" && folded(&first) == folded(&f) || op == "renomear" && !self.inside(&first) {
                continue;
            }
            let mut to = first.clone();
            if matches!(op, "mover" | "copiar") {
                for n in 2.. {
                    if !there(&to) && taken.insert(folded(&to)) {
                        break;
                    }
                    to = numbered(&first, n);
                }
            }
            plan.push((f, to));
        }
        let mut all = self.load();
        if !trash && !plan.is_empty() {
            let mut m = Moved::new(op, Path::new(""), plan.clone(), now);
            if op != "renomear" && !folder.is_dir() {
                m.made.push(folder.clone());
            }
            all.push(m);
            if !self.save(&all) {
                return t("Não consegui gravar a lista do desfazer, então não mexi em nada.");
            }
        }
        let does = |(a, b): &&(PathBuf, PathBuf)| match op {
            "lixeira" => (self.bin)(a, now),
            "copiar" => into(a, b, true).is_ok(),
            "renomear" => into_back(a, b).is_ok(),
            _ => into(a, b, false).is_ok(),
        };
        let went: Vec<(PathBuf, PathBuf)> = plan.iter().filter(does).cloned().collect();
        let not = files.len() - went.len();
        if !trash && !plan.is_empty() {
            if went.is_empty() {
                all.pop();
            } else if let Some(m) = all.last_mut() {
                m.files.clone_from(&went);
            }
            self.save(&all);
        }
        if went.is_empty() {
            return t(NONE);
        }
        let n = many(went.len());
        let head = match op {
            "mover" => tr!("Movi {} para {}", n, goal),
            "copiar" => tr!("Copiei {} para {}", n, goal),
            "renomear" => tr!("O arquivo agora se chama {}", name(&went[0].1)),
            _ => tr!("Mandei {} para a Lixeira", n),
        };
        let left = if not > 0 { tr!(" {} ficaram de fora: em uso ou já não estavam lá.", many(not)) } else { String::new() };
        format!("{head}.{left}{}", t(if trash { " Dá para restaurar por lá." } else { " Para voltar, diga “desfaz os arquivos”." }))
    }

    /// What would be written in a spreadsheet, already tried on a copy in memory: what it says is what fits. Or only the reason why not.
    pub fn sheet(&self, said: &str, tab: &str, what: &str, text: &str) -> Result<(Json, String), String> {
        let op = cells::action(what).ok_or("Use acrescentar ou trocar.")?;
        if text.trim().is_empty() {
            return Err("Falta dizer o que escrever.".to_owned());
        }
        let f = self.one(said)?;
        if !matches!(end(&f).as_str(), "xlsx" | "csv") {
            return Err(t("Só escrevo em planilhas .xlsx e .csv."));
        }
        let (_, _, told) = written(&f, tab, op, text)?;
        let data = [("arquivo", f.display().to_string()), ("aba", tab.to_owned()), ("acao", op.to_owned()), ("texto", text.to_owned())];
        Ok((Json::Map(data.map(|(n, v)| (n.to_owned(), Json::Text(v))).to_vec()), told.asks(&name(&f))))
    }

    /// Writes it. The whole file of before is kept, so it goes back with one sentence.
    pub fn write(&self, data: &Json, now: Moment) -> String {
        self.alone(|| self.wrote(data, now).unwrap_or_else(|why| why))
    }

    fn wrote(&self, data: &Json, now: Moment) -> Result<String, String> {
        let unlisted = || t("Não consegui gravar a lista do desfazer, então não mexi em nada.");
        let (f, op) = (self.one(&data.text("arquivo"))?, data.text("acao"));
        let (was, next, told) = written(&f, &data.text("aba"), &op, &data.text("texto"))?;
        let home = self.list.with_file_name(FILES_BEFORE);
        let back = home.join(format!("{}-{}.{}", now.seconds(), &print(&was).replace(['/', '+', '='], "")[..12], end(&f)));
        store::put(&back, &was, false).map_err(|_| unlisted())?;
        let mut all = self.load();
        all.push(Moved::new(cells::OP, Path::new(&print(&next)), vec![(f.clone(), back.clone())], now));
        if !self.save(&all) {
            let _ = fs::remove_file(back);
            return Err(unlisted());
        }
        if let Err(e) = replace(&f, &next) {
            all.pop();
            self.save(&all);
            let _ = fs::remove_file(back);
            return Err(stuck(&e));
        }
        // The ones that no undo needs any more.
        let kept: Vec<PathBuf> = self.load().iter().filter(|m| m.what == cells::OP).flat_map(|m| m.files.iter().map(|f| f.1.clone())).collect();
        for x in fs::read_dir(home).into_iter().flatten().flatten().filter(|x| !kept.iter().any(|k| folded(k) == folded(&x.path()))) {
            let _ = fs::remove_file(x.path());
        }
        Ok(told.did(&op, &name(&f)))
    }

    /// Puts the spreadsheet of before back, only if nobody wrote in it since. `true`: it does not have to be tried again.
    fn unwrite(m: &Moved) -> (bool, String) {
        let Some((f, back)) = m.files.first() else { return (true, t("Não há nada para desfazer.")) };
        let (Ok(old), true) = (fs::read(back), there(f)) else { return (true, t("Não achei mais a planilha para voltar.")) };
        match fs::read(f) {
            Ok(b) if print(&b) != m.all.text("Folder") => (true, tr!("{} já mudou depois disso, então não voltei nada, para não perder o que é novo.", name(f))),
            Ok(_) => replace(f, &old).map_or_else(|e| (false, stuck(&e)), |()| (true, tr!("Voltei a planilha como estava: {}.", name(f)))),
            Err(e) => (false, stuck(&e)),
        }
    }

    /// Does what was asked in words.
    pub fn files(&self, what: &Files, now: Moment) -> String {
        match what {
            Files::Undo => self.alone(|| self.undo(now)),
            Files::Arrange(id, month) => self.alone(|| self.arrange(id, *month, now)),
            Files::Looks(id, month) => {
                let plan = self.plan(id, *month, now);
                if plan.is_empty() {
                    return tr!("Não há nada solto para organizar em {}.", label(id));
                }
                tr!("Em {} há {}{}. Eu separaria assim: {}. Nada é apagado e dá para voltar atrás. Para fazer, diga “pode organizar”.", label(id), many(plan.len()), t(if plan.len() == 1 { " solto" } else { " soltos" }), sum(&plan))
            }
            Files::Heavy(id) => self.heavy(id),
            Files::Find(name) => self.found(name),
            Files::Says(says) => says.clone(),
        }
    }

    /// What is written in a file of the person, and never in one that looks like it keeps passwords.
    pub fn read(&self, said: &str) -> String {
        let f = if said.contains(['/', '\\']) {
            match self.one(said) {
                Ok(f) => f,
                Err(why) => return why,
            }
        } else {
            let l = self.find(said, Duration::from_secs(5)).0;
            let Some(f) = l.into_iter().find(|f| papers::reads(&f.path)) else { return t("Não achei um documento de texto com esse nome.") };
            f.path
        };
        if secret(&name(&f)) {
            return t("Esse arquivo parece guardar senhas ou chaves, então não leio.");
        }
        papers::read(&f).map_or_else(|why| why, |text| format!("{}\n{text}", name(&f)))
    }

    /// A new file in the documents, in a folder of its own. One that is there is never changed.
    pub fn make(&self, kind: &str, called: &str, text: &str) -> Result<String, String> {
        let Some(kind) = made::kind(kind) else { return Err("Esse tipo eu não crio aqui. Use docx, xlsx, pptx, pdf, csv ou txt.".to_owned()) };
        let made = made::bytes(kind, text)?;
        let folder = self.folder("documents").join("Box Box");
        let cannot = |e: std::io::Error| match e.kind() {
            ErrorKind::PermissionDenied => t(if cfg!(windows) { "O Windows não deixou gravar em Documentos." } else { "O sistema não deixou gravar em Documentos." }),
            _ => t("Não consegui gravar o arquivo. O disco pode estar cheio."),
        };
        fs::create_dir_all(&folder).map_err(cannot)?;
        let first = folder.join(format!("{}.{kind}", clean(called)));
        let mut at = first.clone();
        for n in 2..1000 {
            match OpenOptions::new().write(true).create_new(true).open(&at) {
                Err(e) if e.kind() == ErrorKind::AlreadyExists => at = numbered(&first, n),
                Err(e) => return Err(cannot(e)),
                Ok(mut f) => {
                    let wrote = std::io::Write::write_all(&mut f, &made).and_then(|()| File::sync_all(&f));
                    if let Err(e) = wrote {
                        drop(f);
                        let _ = fs::remove_file(&at);
                        return Err(cannot(e));
                    }
                    return Ok(tr!("Criei {} em Documentos, pasta Box Box.", name(&at)));
                }
            }
        }
        Err(t("Já há arquivos demais com esse nome. Escolha outro."))
    }
}

/// The print of a file, as the program with the window writes it.
fn print(b: &[u8]) -> String {
    base64(&sha256(b))
}

/// The file as it is, as it would be, and what was done.
fn written(f: &Path, tab: &str, op: &str, text: &str) -> Result<(Vec<u8>, Vec<u8>, cells::Told), String> {
    if fs::metadata(f).is_ok_and(|m| m.len() > SHEET) {
        return Err(t("Essa planilha é grande demais para eu escrever nela."));
    }
    let was = fs::read(f).map_err(|e| stuck(&e))?;
    let (next, told) = if end(f) == "csv" {
        cells::csv(&was, op, text)?
    } else {
        let (new, told) = papers::pieces(&was, |p| cells::xlsx(p, tab, op, text))?;
        (papers::changed(&was, &new).ok_or_else(|| t("Não entendi o formato dessa planilha, então não mexi nela."))?, told)
    };
    Ok((was, next, told))
}

/// Written beside and changed at once, with who may read it as it was: the old one is never lost by half.
fn replace(f: &Path, b: &[u8]) -> Io<()> {
    let new = f.with_file_name(format!("~{}.boxbox.tmp", std::process::id()));
    let done = (|| {
        let mut out = OpenOptions::new().write(true).create_new(true).open(&new)?;
        std::io::Write::write_all(&mut out, b)?;
        out.sync_all()?;
        #[cfg(unix)]
        fs::set_permissions(&new, fs::metadata(f)?.permissions())?;
        drop(out);
        fs::rename(&new, f)
    })();
    if done.is_err() {
        let _ = fs::remove_file(&new);
    }
    done
}

fn stuck(e: &std::io::Error) -> String {
    if e.kind() == ErrorKind::StorageFull { t("Não consegui gravar o arquivo. O disco pode estar cheio.") } else { t(if cfg!(windows) { "A planilha está aberta em outro programa. Feche e peça de novo." } else { "O sistema não deixou mexer nessa planilha." }) }
}

/// Another name in the same folder. When only the size of the letters changes, it is the same file.
fn into_back(from: &Path, to: &Path) -> Io<()> {
    if folded(from) == folded(to) && from != to { fs::rename(from, to) } else { into(from, to, false) }
}

/// The same file, not touched since it was copied. While the first one is there, the copy may go.
fn twin(one: &Path, copy: &Path) -> bool {
    let (Ok(a), Ok(b)) = (fs::metadata(one), fs::metadata(copy)) else { return false };
    let apart = |a: SystemTime, b: SystemTime| a.duration_since(b).unwrap_or_else(|e| e.duration());
    a.len() == b.len() && a.modified().ok().zip(b.modified().ok()).is_some_and(|(a, b)| apart(a, b) < Duration::from_secs(3))
}

/// A folder that is another one, somewhere else.
#[cfg_attr(not(windows), allow(unused_variables))]
fn leads(m: &Metadata) -> bool {
    #[cfg(windows)]
    return std::os::windows::fs::MetadataExt::file_attributes(m) & 0x400 != 0;
    #[cfg(not(windows))]
    false
}

fn weigh(at: PathBuf, until: Instant, whole: &mut bool) -> u64 {
    let (mut n, mut go) = (0, vec![at]);
    while let Some(d) = go.pop() {
        if Instant::now() > until {
            *whole = false;
            break;
        }
        for f in fs::read_dir(d).into_iter().flatten().flatten() {
            match f.metadata() {
                Ok(m) if m.is_symlink() || leads(&m) => {}
                Ok(m) if m.is_dir() => go.push(f.path()),
                Ok(m) => n += m.len(),
                Err(_) => {}
            }
        }
    }
    n
}

/// "Imagens 3, Documentos 1": the folders with more files first.
fn sum(l: &[(PathBuf, PathBuf)]) -> String {
    let mut n: Vec<(String, usize)> = Vec::new();
    for g in l.iter().filter_map(|f| f.1.parent()).map(name) {
        match n.iter_mut().find(|x| x.0 == g) {
            Some(x) => x.1 += 1,
            None => n.push((g, 1)),
        }
    }
    n.sort_by_key(|x| std::cmp::Reverse(x.1));
    let said: Vec<String> = n.iter().take(6).map(|(g, c)| format!("{g} {c}")).collect();
    said.join(", ") + &if n.len() > 6 { tr!(" e mais {} pastas", n.len() - 6) } else { String::new() }
}

fn local(t: SystemTime, zone: i64) -> Moment {
    Moment::since(t.duration_since(UNIX_EPOCH).map_or(0, |d| i64::try_from(d.as_secs()).unwrap_or(0)) + zone)
}
