//! What stays looking at the computer while the notices are on: what the tasks wait for, that a file arrived, a program opened or the
//! battery went down, and how long each game is played and what holds it. `Watchman` of the C#. Only one does it at a time, and in a
//! computer with the program with the window open it is that one.
use crate::book::Book;
use crate::home;
use crate::playing::Games;
use crate::store;
use boxbox_agente::agent::Stop;
use boxbox_agente::counsel::{Rig, System};
use boxbox_agente::json::Json;
use boxbox_agente::moments::{counts, folder, named, Guard, Now};
use boxbox_agente::played::{Beat, Match, FILE};
use boxbox_agente::tasks::{self, Chore};
use boxbox_sistema::machine::{self, memory, Battery, Meter, State};
use boxbox_sistema::registry::{self, Hive};
use boxbox_sistema::turn::{self, Turn};
use std::fs::read_dir;
use std::path::{Path, PathBuf};
use std::sync::mpsc::Sender;
use std::thread;
use std::time::{Duration, Instant, SystemTime, UNIX_EPOCH};

const LOOKING: &str = "BoxBox.Olho";
/// How often it looks, and how often with nothing to wait for. A game is left with all the computer.
const EVERY: Duration = Duration::from_secs(6);
const SELDOM: Duration = Duration::from_secs(15);
const GENTLY: Duration = Duration::from_secs(20);
/// How often a match that goes on is written.
const WRITES: Duration = Duration::from_secs(60);

/// The programs that are running, by the name of their file.
pub fn programs() -> Vec<String> {
    #[cfg(windows)]
    {
        boxbox_sistema::desk::running()
    }
    #[cfg(not(windows))]
    {
        let end = |s: &str| s.rsplit(['/', '\\']).next().unwrap_or(s).trim_end_matches(".exe").to_owned();
        if cfg!(target_os = "linux") {
            let all = read_dir("/proc").into_iter().flatten().flatten().filter(|f| f.file_name().to_string_lossy().bytes().all(|b| b.is_ascii_digit()));
            // The name that the system keeps is cut in fifteen letters: the whole one is in the command.
            return all.filter_map(|f| std::fs::read(f.path().join("cmdline")).ok()).filter_map(|b| Some(end(&String::from_utf8_lossy(b.split(|c| *c == 0).next()?)))).filter(|s| !s.is_empty()).collect();
        }
        let stop = Stop::default();
        crate::screen::tool("/bin/ps", &["-axww", "-o", "comm="], &[], 5, stop.flag()).unwrap_or_default().lines().map(|l| end(l.trim())).collect()
    }
}

/// The parts of this computer, for who gives advice about them.
pub fn rig(stop: &Stop) -> Rig {
    let cpu = if cfg!(windows) {
        registry::text(Hive::Computer, r"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString")
    } else if cfg!(target_os = "macos") {
        crate::screen::tool("/usr/sbin/sysctl", &["-n", "machdep.cpu.brand_string"], &[], 5, stop.flag()).ok()
    } else {
        std::fs::read_to_string("/proc/cpuinfo").ok().and_then(|s| Some(s.lines().find(|l| l.starts_with("model name"))?.split_once(':')?.1.to_owned()))
    };
    let r = Meter::open().read();
    // The one with the most memory of its own is the one that games use.
    let gpu = r.cards.into_iter().max_by_key(|c| c.memory.map_or(0, |m| m.total)).map(|c| c.name);
    let system = if cfg!(windows) { System::Windows } else if cfg!(target_os = "macos") { System::Mac } else { System::Linux };
    Rig { system, cpu: cpu.unwrap_or_default().trim().to_owned(), gpu: gpu.unwrap_or_default(), laptop: matches!(r.battery, Battery::Here { .. }), memory: memory().map_or(0, |m| m.total) }
}

/// How full the battery is, and whether it is on the cable. None without one.
pub fn power() -> Option<(i64, bool)> {
    match machine::battery() {
        Battery::Here { percent: Some(p), state } => Some((i64::from(p), !matches!(state, State::Draining))),
        _ => None,
    }
}

/// The files that arrived whole since a moment, in the milliseconds of the clock of the world.
fn arrived(folder: &Path, kinds: &str, since: i64) -> Vec<String> {
    let ms = |t: std::io::Result<SystemTime>| t.ok().and_then(|t| t.duration_since(UNIX_EPOCH).ok()).map_or(0, |d| i64::try_from(d.as_millis()).unwrap_or(0));
    let one = |e: std::fs::DirEntry| {
        let (m, name) = (e.metadata().ok().filter(std::fs::Metadata::is_file)?, e.file_name().to_string_lossy().into_owned());
        // One that is being written changes until it is over, and then it is told.
        (ms(m.created()).max(ms(m.modified())) > since && counts(&name, m.len(), kinds) && std::fs::File::open(e.path()).is_ok()).then_some(name)
    };
    read_dir(folder).into_iter().flatten().flatten().filter_map(one).collect()
}

fn world() -> i64 {
    SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| i64::try_from(d.as_millis()).unwrap_or(0))
}

/// The matches that were counted here.
pub fn kept(folder: &Path) -> Option<Json> {
    Json::read(std::str::from_utf8(&store::load(&folder.join(FILE)).ok()??).ok()?)
}

/// The match that goes on, written from time to time.
struct Count {
    file: PathBuf,
    now: Option<Match>,
    wrote: Instant,
    meter: Option<Meter>,
}

impl Count {
    fn write(&mut self, over: bool) {
        let Some(m) = self.now.as_mut() else { return };
        // A file that is there and does not open stays as it is.
        let old = match store::load(&self.file) {
            Ok(None) => Some(Json::Null),
            Ok(Some(b)) => std::str::from_utf8(&b).ok().and_then(Json::read),
            Err(_) => None,
        };
        if let Some(mut file) = old {
            m.keep(&mut file, over);
            let _ = store::put(&self.file, file.write().as_bytes(), true);
        }
        self.wrote = Instant::now();
    }

    fn look(&mut self, game: Option<String>) {
        if self.now.as_ref().is_some_and(|m| Some(&m.game) != game.as_ref()) {
            self.write(true);
            (self.now, self.meter) = (None, None);
        }
        let Some(game) = game else { return };
        let at = home::now();
        let r = self.meter.get_or_insert_with(Meter::open).read();
        let m = self.now.get_or_insert_with(|| Match::new(&game, at));
        // The one that works is the one of the game.
        let card = r.cards.iter().filter(|c| !c.asleep).max_by(|a, b| a.busy.unwrap_or(-1.0).total_cmp(&b.busy.unwrap_or(-1.0)));
        m.beat(&Beat { busy: r.busy, card: card.and_then(|c| c.busy), cpu: r.celsius, gpu: card.and_then(|c| c.celsius), watts: card.and_then(|c| c.watts), free: memory().ok().map(|m| m.free) }, at);
        if self.wrote.elapsed() >= WRITES {
            self.write(false);
        }
    }
}

/// The folder of the person where a task waits for files.
fn place(name: &str) -> Option<PathBuf> {
    crate::errands::folders()?.into_iter().find(|f| f.0 == folder(name)).map(|f| f.1)
}

/// Looks until it is told to stop. What happens goes to who does the tasks.
pub fn watch(book: &Book, stop: &Stop, to: &Sender<Chore>) {
    let (mut mine, mut guard, mut waits, mut seen): (Option<Turn>, _, Vec<Chore>, _) = (None, Guard::default(), Vec::new(), None);
    let games = Games::here();
    let mut count = Count { file: book.beside(FILE), now: None, wrote: Instant::now(), meter: None };
    let mut next = Instant::now() + Duration::from_secs(2);
    while !stop.pressed() {
        thread::sleep(Duration::from_millis(200));
        if Instant::now() < next {
            continue;
        }
        let game = games.name();
        next = Instant::now() + if game.is_some() { GENTLY } else if waits.is_empty() { SELDOM } else { EVERY };
        mine = mine.or_else(|| turn::take(LOOKING, &book.beside("olho"), Duration::ZERO).ok());
        if mine.is_none() || cfg!(windows) && programs().iter().any(|p| p == "BoxBox") {
            // The program with the window counts and looks by itself.
            count.write(true);
            (count.now, guard) = (None, Guard::default());
            continue;
        }
        count.look(game.clone().filter(|g| !g.is_empty()));
        if seen != Some(book.mark()) {
            seen = Some(book.mark());
            waits = book.read().map_or_else(|_| Vec::new(), |d| tasks::watched(&d));
            guard.keep(&waits);
        }
        if !waits.is_empty() {
            turn_of(book, &mut guard, &mut waits, game.is_some(), to);
        }
    }
    count.write(true);
}

/// One look at everything that is waited for.
fn turn_of(book: &Book, guard: &mut Guard, waits: &mut [Chore], game: bool, to: &Sender<Chore>) {
    let others = if waits.iter().any(|c| c.eye.starts_with("task|")) { book.read().map_or_else(|_| Vec::new(), |d| tasks::all(&d)) } else { Vec::new() };
    let list = if waits.iter().any(|c| c.eye.starts_with("app|")) { programs() } else { Vec::new() };
    let now = Now {
        game: &|| game,
        running: &|wanted| list.iter().any(|p| named(p, wanted)),
        power: &power,
        files: &|at, kinds, since| place(at).map_or_else(Vec::new, |f| arrived(&f, kinds, since)),
        others: &others,
        world: world(),
    };
    for c in waits {
        let had = c.seen.clone();
        let news = guard.look(c, &now);
        if let Some(news) = news {
            if let Ok(Some(mine)) = book.edit(|d| tasks::happened(d, c, &news, home::now())) {
                let _ = to.send(mine);
            }
        } else if c.seen != had {
            let _ = book.edit(|d| tasks::remember(d, c));
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::tasks::{Able, Reply};
    use std::sync::mpsc::channel;

    #[test]
    fn a_new_file_starts_the_task_once() {
        let root = std::env::temp_dir().join(format!("boxbox-olho-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&root);
        std::fs::create_dir_all(&root).expect("a folder");
        assert!(arrived(&root, "", 0).is_empty());
        std::fs::write(root.join("nota.pdf"), "x").and_then(|()| std::fs::write(root.join("filme.mp4.crdownload"), "x")).expect("written");
        assert_eq!((arrived(&root, "pdf", 0), arrived(&root, "zip", 0), arrived(&root, "", world() + 60_000)), (vec!["nota.pdf".to_owned()], vec![], vec![]));
        let (book, (to, from)) = (Book::at(&root), channel());
        let able = Able { acts: &|_| false, lacks: &|_, _| None, battery: &|| true, mail: &|| true };
        let says = book.edit(|d| tasks::answer("quando o jogo abrir, me lembra de beber água", d, home::now(), &able)).expect("written");
        assert!(matches!(says, Some(Reply::Says(s)) if s.starts_with("Combinado. Quando um jogo abrir")));
        let mut waits = tasks::watched(&book.read().expect("read"));
        let mut guard = Guard::default();
        for (game, sent) in [(false, 0), (true, 1), (true, 0), (false, 0)] {
            turn_of(&book, &mut guard, &mut waits, game, &to);
            assert_eq!(from.try_iter().count(), sent, "{game}");
        }
        let _ = std::fs::remove_dir_all(root);
    }

    #[test]
    fn a_match_is_written_and_read_again() {
        let root = std::env::temp_dir().join(format!("boxbox-partida-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&root);
        std::fs::create_dir_all(&root).expect("a folder");
        let mut c = Count { file: root.join(FILE), now: None, wrote: Instant::now(), meter: None };
        c.look(Some("Lua Torta".to_owned()));
        c.look(None);
        let file = kept(&root).expect("written");
        assert!(boxbox_agente::played::own(&file).iter().any(|g| g.name == "Lua Torta") && c.now.is_none());
        std::fs::write(root.join(FILE), "{quebrado").expect("written");
        c.look(Some("Maré".to_owned()));
        c.look(None);
        assert_eq!(std::fs::read_to_string(root.join(FILE)).ok().as_deref(), Some("{quebrado"));
        assert!(!programs().is_empty() && power().is_none_or(|p| (0..=100).contains(&p.0)));
        let _ = std::fs::remove_dir_all(root);
    }
}
