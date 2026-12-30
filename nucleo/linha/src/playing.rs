//! Is a game open? The AI of this computer uses the same graphics chip, so while one is open it does not work: `Motor.Playing` of
//! src/Local.cs. In front or not: who left the game for a moment goes back to it.
use std::cell::{Cell, RefCell};
use std::time::{Duration, Instant};

/// How long one answer is worth. Looking at everything that is open is not free.
const FRESH: Duration = Duration::from_secs(2);

pub struct Games {
    look: RefCell<Box<dyn FnMut() -> bool>>,
    last: Cell<Option<(Instant, bool)>>,
}

impl Games {
    pub fn new(look: impl FnMut() -> bool + 'static) -> Games {
        Games { look: RefCell::new(Box::new(look)), last: Cell::new(None) }
    }

    /// The ones of this computer.
    pub fn here() -> Games {
        #[cfg(windows)]
        {
            let mut all = crate::windows::Windows::new(&boxbox_agente::agent::Stop::default());
            Games::new(move || all.playing())
        }
        #[cfg(not(windows))]
        Games::new(|| running().iter().any(|line| plays(line)))
    }

    pub fn open(&self) -> bool {
        if let Some((_, is)) = self.last.get().filter(|l| l.0.elapsed() < FRESH) {
            return is;
        }
        let is = (self.look.borrow_mut())();
        self.last.set(Some((Instant::now(), is)));
        is
    }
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
fn plays(command: &str) -> bool {
    const TOOLS: [&str; 6] = ["proton", "steamlinuxruntime", "steamworks", "steamvr", "wallpaper_engine", "steam linux runtime"];
    let line = command.to_lowercase().replace('\\', "/");
    let mut rest = line.as_str();
    while let Some((_, after)) = rest.split_once("/steamapps/common/") {
        if !after.is_empty() && !TOOLS.iter().any(|t| after.starts_with(t)) {
            return true;
        }
        rest = after;
    }
    line.contains("/games/heroic/")
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::rc::Rc;

    #[test]
    fn a_game_is_what_the_stores_installed() {
        for game in [
            "/home/ana/.local/share/Steam/steamapps/common/Lua Torta/lua.x86_64 -full",
            r"Z:\home\ana\.steam\steamapps\common\Lua Torta\lua.exe",
            "/x/steamapps/common/SteamLinuxRuntime_sniper/run -- /x/steamapps/common/Proton 9.0/proton run /x/steamapps/common/Lua Torta/lua.exe",
            "/home/ana/Games/Heroic/Lua/lua.exe",
        ] {
            assert!(plays(game), "{game}");
        }
        for other in ["/usr/bin/nautilus /home/ana/Games", "/x/steamapps/common/Proton 9.0/files/bin/wineserver", "/home/ana/.local/share/Steam/ubuntu12_32/steam", ""] {
            assert!(!plays(other), "{other}");
        }
    }

    #[test]
    fn it_does_not_look_all_the_time() {
        let times = Rc::new(Cell::new(0));
        let own = times.clone();
        let games = Games::new(move || {
            own.set(own.get() + 1);
            true
        });
        assert!(games.open() && games.open() && times.get() == 1);
        // It is asked for real too, and only has to answer.
        Games::here().open();
    }
}
