//! Is a game open? The AI of this computer uses the same graphics chip, so while one is open it does not work: `Motor.Playing` of
//! src/Local.cs. In front or not: who left the game for a moment goes back to it.
use std::cell::RefCell;
use std::time::{Duration, Instant};

/// How long one answer is worth. Looking at everything that is open is not free.
const FRESH: Duration = Duration::from_secs(2);

type Look = Box<dyn FnMut() -> Option<String>>;

pub struct Games {
    look: RefCell<Look>,
    last: RefCell<Option<(Instant, Option<String>)>>,
}

impl Games {
    /// `look`: the name of the one that is open, "" when it does not say.
    pub fn new(look: impl FnMut() -> Option<String> + 'static) -> Games {
        Games { look: RefCell::new(Box::new(look)), last: RefCell::new(None) }
    }

    /// The ones of this computer.
    pub fn here() -> Games {
        #[cfg(windows)]
        {
            let mut all = crate::windows::Windows::new(&boxbox_agente::agent::Stop::default());
            Games::new(move || all.playing())
        }
        #[cfg(not(windows))]
        {
            // What the store calls it is asked once for each one.
            let mut known = std::collections::HashMap::new();
            Games::new(move || {
                let folder = running().iter().find_map(|line| plays(line))?;
                Some(known.entry(folder).or_insert_with_key(|f| titled(f)).clone())
            })
        }
    }

    /// The one that is open. "" when nobody knows how it is called.
    pub fn name(&self) -> Option<String> {
        if let Some((_, is)) = self.last.borrow().as_ref().filter(|l| l.0.elapsed() < FRESH) {
            return is.clone();
        }
        let is = (self.look.borrow_mut())();
        *self.last.borrow_mut() = Some((Instant::now(), is.clone()));
        is
    }

    pub fn open(&self) -> bool {
        self.name().is_some()
    }
}

/// The name that the store gives to what it put in this folder, or the one of the folder.
#[cfg(not(windows))]
fn titled(folder: &str) -> String {
    let all = crate::shops::Shops::here().games(false, false);
    let is = |g: &boxbox_agente::stores::Game| std::path::Path::new(&g.folder).file_name().is_some_and(|n| n.to_string_lossy().eq_ignore_ascii_case(folder));
    all.into_iter().find(is).map_or_else(|| folder.to_owned(), |g| g.name)
}

/// The command of everything that is running.
#[cfg(target_os = "linux")]
fn running() -> Vec<String> {
    let all = std::fs::read_dir("/proc").into_iter().flatten().flatten();
    let own = all.filter(|f| f.file_name().to_string_lossy().bytes().all(|b| b.is_ascii_digit()));
    own.filter_map(|f| std::fs::read(f.path().join("cmdline")).ok()).map(|b| String::from_utf8_lossy(&b).replace('\0', " ")).collect()
}

#[cfg(all(not(windows), not(target_os = "linux")))]
fn running() -> Vec<String> {
    let stop = boxbox_agente::agent::Stop::default();
    crate::screen::tool("/bin/ps", &["-axww", "-o", "args="], &[], 5, stop.flag()).unwrap_or_default().lines().map(str::to_owned).collect()
}

/// A program that runs from where the stores keep games. Outside Windows no system keeps a list of what is a game, so one that was
/// installed anywhere else is not known. What Steam installs beside the games to run them is not one.
#[cfg_attr(windows, allow(dead_code))]
fn plays(command: &str) -> Option<String> {
    const TOOLS: [&str; 6] = ["proton", "steamlinuxruntime", "steamworks", "steamvr", "wallpaper_engine", "steam linux runtime"];
    let line = command.replace('\\', "/");
    // Only the letters of the places are changed, and each one stays where it was.
    let low = line.to_ascii_lowercase();
    let name = |from: usize| line[from..].split('/').next().filter(|n| !n.trim().is_empty() && line[from + n.len()..].starts_with('/')).map(|n| n.trim().to_owned());
    for (at, place) in low.match_indices("/steamapps/common/") {
        let from = at + place.len();
        if let Some(n) = name(from).filter(|_| !TOOLS.iter().any(|t| low[from..].starts_with(t))) {
            return Some(n);
        }
    }
    low.find("/games/heroic/").and_then(|at| name(at + "/games/heroic/".len()))
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::Cell;
    use std::rc::Rc;

    #[test]
    fn a_game_is_what_the_stores_installed() {
        for (game, name) in [
            ("/home/ana/.local/share/Steam/steamapps/common/Lua Torta/lua.x86_64 -full", "Lua Torta"),
            (r"Z:\home\ana\.steam\steamapps\common\Lua Torta\lua.exe", "Lua Torta"),
            ("/x/steamapps/common/SteamLinuxRuntime_sniper/run -- /x/steamapps/common/Proton 9.0/proton run /x/steamapps/common/Lua Torta/lua.exe", "Lua Torta"),
            ("/home/ana/Games/Heroic/Lua/lua.exe", "Lua"),
        ] {
            assert_eq!(plays(game).as_deref(), Some(name), "{game}");
        }
        for other in ["/usr/bin/nautilus /home/ana/Games", "/x/steamapps/common/Proton 9.0/files/bin/wineserver", "/home/ana/.local/share/Steam/ubuntu12_32/steam", ""] {
            assert_eq!(plays(other), None, "{other}");
        }
    }

    #[test]
    fn it_does_not_look_all_the_time() {
        let times = Rc::new(Cell::new(0));
        let own = times.clone();
        let games = Games::new(move || {
            own.set(own.get() + 1);
            Some(String::new())
        });
        assert!(games.open() && games.open() && times.get() == 1);
        // It is asked for real too, and only has to answer.
        Games::here().open();
    }
}
