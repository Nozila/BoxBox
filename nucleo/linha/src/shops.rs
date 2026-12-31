//! The games that the stores installed in this computer, as each one wrote it on the disk: Steam, Epic, Heroic and Lutris. Nothing is
//! asked to the internet nor to the stores, and nothing of theirs is changed.
use boxbox_agente::lang::t;
use boxbox_agente::played::{self, Played};
use boxbox_agente::prices::{self, Gets, Wishes};
use boxbox_agente::stores::{self, Ask, Game};
use boxbox_sistema::registry::{self, Hive};
use std::fs::{metadata, read, read_dir, read_to_string, File};
use std::io::{Read, Seek, SeekFrom};
use std::path::{Path, PathBuf};
use std::time::{Duration, Instant};

/// Where each store may keep its things. There can be more than one of each: the ordinary one and the one of Flatpak.
#[derive(Debug, Clone, Default)]
pub struct Shops {
    pub steam: Vec<PathBuf>,
    pub epic: Vec<PathBuf>,
    pub heroic: Vec<PathBuf>,
    pub lutris: Vec<PathBuf>,
}

/// How long the files of the games that do not say their size are counted.
const COUNTS: Duration = Duration::from_secs(12);
/// More than any of these files has.
const BIG: u64 = 64 << 20;
const WISHES: &str = "desejos.json";

fn text(file: &Path) -> Option<String> {
    metadata(file).ok().filter(|m| m.is_file() && m.len() <= BIG)?;
    Some(String::from_utf8_lossy(&read(file).ok()?).into_owned())
}

/// The last bytes of a file that others are writing.
fn tail(file: &Path, most: u64) -> Option<String> {
    let mut f = File::open(file).ok()?;
    let len = f.metadata().ok()?.len();
    f.seek(SeekFrom::Start(len.saturating_sub(most))).ok()?;
    let mut b = Vec::new();
    f.take(most).read_to_end(&mut b).ok()?;
    Some(String::from_utf8_lossy(&b).into_owned())
}

/// How much is in a folder. None when the time ended before it was all counted. What only leads somewhere else is not followed.
fn weight(folder: &Path, until: Instant) -> Option<u64> {
    let (mut all, mut next) = (0, vec![folder.to_owned()]);
    while let Some(f) = next.pop() {
        for e in read_dir(&f).ok()?.flatten() {
            if Instant::now() > until {
                return None;
            }
            let Ok(kind) = e.file_type() else { continue };
            if kind.is_dir() {
                next.push(e.path());
            } else if kind.is_file() {
                all += e.metadata().map_or(0, |m| m.len());
            }
        }
    }
    Some(all)
}

impl Shops {
    /// The usual places of this system.
    pub fn here() -> Shops {
        let var = |n: &str| std::env::var_os(n).map(PathBuf::from).filter(|p| p.is_absolute());
        let home = std::env::home_dir().filter(|h| h.is_absolute()).unwrap_or_default();
        if home.as_os_str().is_empty() {
            return Shops::default();
        }
        let mut s = if cfg!(windows) {
            let given = registry::text(Hive::Person, r"Software\Valve\Steam", "SteamPath").map(PathBuf::from);
            Shops {
                steam: given.into_iter().collect(),
                epic: var("ProgramData").map(|p| p.join(r"Epic\EpicGamesLauncher\Data\Manifests")).into_iter().collect(),
                heroic: var("APPDATA").map(|p| p.join("heroic")).into_iter().collect(),
                lutris: Vec::new(),
            }
        } else if cfg!(target_os = "macos") {
            let own = home.join("Library/Application Support");
            Shops { steam: vec![own.join("Steam")], epic: vec![own.join("Epic/EpicGamesLauncher/Data/Manifests")], heroic: vec![own.join("heroic")], lutris: Vec::new() }
        } else {
            let data = var("XDG_DATA_HOME").unwrap_or_else(|| home.join(".local/share"));
            let config = var("XDG_CONFIG_HOME").unwrap_or_else(|| home.join(".config"));
            let boxed = |app: &str| home.join(".var/app").join(app);
            Shops {
                steam: vec![data.join("Steam"), home.join(".steam/steam"), boxed("com.valvesoftware.Steam").join(".local/share/Steam"), home.join("snap/steam/common/.local/share/Steam")],
                epic: Vec::new(),
                heroic: vec![config.join("heroic"), boxed("com.heroicgameslauncher.hgl").join("config/heroic")],
                lutris: vec![data.join("lutris/pga.db"), boxed("net.lutris.Lutris").join("data/lutris/pga.db")],
            }
        };
        // ".steam/steam" leads to the first one: the same place is not read twice.
        for l in [&mut s.steam, &mut s.epic, &mut s.heroic, &mut s.lutris] {
            let mut seen = Vec::new();
            l.retain(|p| p.canonicalize().is_ok_and(|p| !seen.contains(&p) && {
                seen.push(p);
                true
            }));
        }
        s
    }

    fn steam(&self, l: &mut Vec<Game>, open: bool) {
        for root in &self.steam {
            let mut places = vec![root.clone()];
            let listed = text(&root.join("steamapps/libraryfolders.vdf")).or_else(|| text(&root.join("config/libraryfolders.vdf")));
            for p in stores::libraries(&listed.unwrap_or_default()).into_iter().map(PathBuf::from) {
                if !places.iter().any(|x| *x == p || x.canonicalize().ok().is_some_and(|x| p.canonicalize().is_ok_and(|p| p == x))) {
                    places.push(p);
                }
            }
            let mut own = Vec::new();
            for apps in places.iter().map(|p| p.join("steamapps")) {
                for f in read_dir(&apps).into_iter().flatten().flatten() {
                    let name = f.file_name().to_string_lossy().into_owned();
                    let card = (name.starts_with("appmanifest_") && name.ends_with(".acf")).then(|| text(&f.path())).flatten().and_then(|t| stores::card(&t));
                    let Some(mut g) = card.filter(|g| !l.iter().chain(&own).any(|x| x.source == "Steam" && x.app == g.app)) else { continue };
                    g.folder = apps.join("common").join(&g.folder).to_string_lossy().into_owned();
                    own.push(g);
                }
            }
            stores::merge(&mut own, &tail(&root.join("logs/content_log.txt"), 256 << 10).unwrap_or_default(), open);
            for user in read_dir(root.join("userdata")).into_iter().flatten().flatten() {
                for (app, minutes) in stores::minutes(&text(&user.path().join("config/localconfig.vdf")).unwrap_or_default()) {
                    for g in own.iter_mut().filter(|g| g.app == app) {
                        g.minutes = Some(g.minutes.unwrap_or(0) + minutes);
                    }
                }
            }
            l.append(&mut own);
        }
    }

    fn heroic(&self, l: &mut Vec<Game>) {
        const LISTS: [(&str, &[&str], &[&str]); 4] = [
            ("Epic", &["legendaryConfig/legendary/installed.json"], &["store_cache/legendary_library.json"]),
            ("GOG", &["gog_store/installed.json"], &["store_cache/gog_library.json", "gog_store/library.json"]),
            ("Amazon", &["nile_config/nile/installed.json"], &["store_cache/nile_library.json", "nile_config/nile/library.json"]),
            ("Heroic", &["sideload_apps/library.json"], &[]),
        ];
        for root in &self.heroic {
            let first = |of: &[&str]| of.iter().find_map(|f| text(&root.join(f))).unwrap_or_default();
            let times = stores::heroic_minutes(&first(&["store/timestamp.json"]));
            for (store, installed, titles) in LISTS {
                for mut g in stores::heroic(store, &first(installed), &first(titles)) {
                    g.minutes = times.iter().find(|t| t.0 == g.app).map(|t| t.1);
                    l.push(g);
                }
            }
        }
    }

    /// Every game that is here or arriving. `steam`: the store is open. `weigh`: the files of the ones that do not say their size are
    /// counted.
    pub fn games(&self, steam: bool, weigh: bool) -> Vec<Game> {
        let mut l = Vec::new();
        self.steam(&mut l, steam);
        for f in self.epic.iter().filter_map(|p| read_dir(p).ok()).flatten().flatten().map(|e| e.path()) {
            l.extend(Some(f).filter(|f| f.extension().is_some_and(|x| x == "item")).and_then(|f| text(&f)).and_then(|t| stores::epic(&t)));
        }
        self.heroic(&mut l);
        for db in &self.lutris {
            if metadata(db).is_ok_and(|m| m.len() <= BIG) {
                l.extend(stores::lutris(&read(db).unwrap_or_default()));
            }
        }
        // One that two of them tell about is one.
        let mut seen = Vec::new();
        l.retain(|g: &Game| {
            let new = g.folder.is_empty() || !seen.contains(&g.folder);
            seen.push(g.folder.clone());
            new
        });
        if weigh {
            let until = Instant::now() + COUNTS;
            for g in l.iter_mut().filter(|g| g.size == 0 && !g.folder.is_empty() && Path::new(&g.folder).is_absolute()) {
                g.size = weight(Path::new(&g.folder), until).unwrap_or(0);
            }
        }
        l
    }

    /// The answer. None when it is about a game that is not here.
    pub fn answer(&self, ask: &Ask) -> Option<String> {
        stores::says(ask, &self.games(steam_open(), matches!(ask, Ask::Room | Ask::Size(_))))
    }

    /// How long each one was played, as the stores count.
    pub fn played(&self) -> Vec<Played> {
        self.games(false, false).into_iter().filter_map(|g| Some(Played { minutes: g.minutes?, from: if g.source == "Steam" { "Steam".to_owned() } else { String::new() }, name: g.name })).collect()
    }
}

/// What the person asked of the prices, of the wish list or of the achievements. The number of the account is only told to Steam here.
pub fn steam(shops: &Shops, folder: &Path, ask: &prices::Ask, get: Gets) -> Option<String> {
    let people = || -> Vec<(String, String)> { shops.steam.iter().find_map(|r| text(&r.join("config/loginusers.vdf"))).map_or_else(Vec::new, |t| prices::accounts(&t)) };
    let (now, zone, land) = (crate::home::now(), crate::home::zone(), crate::home::land());
    Some(match ask {
        prices::Ask::Price(name) => prices::cost(name, &land, now, zone, get),
        prices::Ask::Won(name) => {
            let people = people();
            let kept = |app: &str| {
                let users = shops.steam.iter().flat_map(|r| read_dir(r.join("userdata")).into_iter().flatten().flatten());
                users.filter_map(|u| prices::feats(&text(&u.path().join("config/librarycache").join(format!("{app}.json")))?).map(|(got, of)| (prices::who(&u.file_name().to_string_lossy(), &people), got, of))).collect()
            };
            return prices::won(name, &shops.games(false, false), &kept);
        }
        prices::Ask::Wishes(of) => {
            let file = folder.join(WISHES);
            let was = Wishes::read(&crate::store::text(&file).unwrap_or_default());
            let account = match prices::whose(of.as_deref(), &was.account, &people()) {
                Ok(id) => id,
                Err(why) => return Some(why),
            };
            if was.account == account && !was.old(now) {
                return Some(was.says(now, false));
            }
            match Wishes::fresh(&account, &land, now, zone, get) {
                Ok(new) => {
                    // Not kept, it is only asked again the next time.
                    let _ = crate::home::write(&file, new.write().as_bytes());
                    new.says(now, false)
                }
                Err(_) if was.account == account && !was.list.is_empty() => was.says(now, true),
                Err(why) => why,
            }
        }
    })
}

/// Is Steam open? With it closed nothing is coming.
fn steam_open() -> bool {
    crate::eyes::programs().iter().any(|p| matches!(p.to_lowercase().as_str(), "steam" | "steam_osx" | "steam.exe"))
}

/// What was counted by the program with the window, by the stores and by this one, in the folder of the conversation.
pub fn played(folder: &Path, shops: &Shops) -> Vec<Played> {
    let theirs = read_to_string(folder.join("jogos.json")).map_or_else(|_| Vec::new(), |t| played::theirs(&t));
    let own = crate::eyes::kept(folder).map_or_else(Vec::new, |j| played::own(&j));
    played::joined(theirs.into_iter().chain(shops.played()).chain(own))
}

/// Said when there is nothing counted, so that the person knows how it begins.
pub fn uncounted() -> String {
    t("Ainda não contei nenhuma partida. Eu conto quando os avisos estão ligados: boxbox-linha avisa.")
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::fs::{create_dir_all, write};

    #[test]
    fn the_wishes_and_the_achievements_of_an_account() {
        let root = std::env::temp_dir().join(format!("boxbox-desejos-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&root);
        let put = |f: &str, s: &str| {
            let f = root.join(f);
            create_dir_all(f.parent().expect("a folder")).and_then(|()| write(f, s)).expect("written");
        };
        put("steam/config/loginusers.vdf", "\"users\" { \"76561197960265735\" { \"AccountName\" \"lia\" \"PersonaName\" \"Lia\" } }");
        put("steam/steamapps/appmanifest_10.acf", "\"AppState\" { \"appid\" \"10\" \"name\" \"Lua Torta\" \"StateFlags\" \"4\" \"installdir\" \"Lua\" }");
        put("steam/userdata/7/config/librarycache/10.json", r#"[["achievements",{"data":{"nAchieved":12,"nTotal":40}}]]"#);
        let s = Shops { steam: vec![root.join("steam")], ..Shops::default() };
        assert_eq!(steam(&s, &root, &prices::Ask::Won("lua torta".to_owned()), &|_| None).as_deref(), Some("Lua Torta: 12 de 40."));
        let asked = std::cell::RefCell::new(Vec::new());
        let get = |url: &str| {
            asked.borrow_mut().push(url.to_owned());
            Some(if url.contains("GetWishlist") { r#"{"response":{"items":[{"appid":10}]}}"# } else { r#"{"response":{"store_items":[{"appid":10,"name":"Lua Torta","best_purchase_option":{"formatted_final_price":"R$ 5,00"}}]}}"# }.to_owned())
        };
        let ask = prices::Ask::Wishes(None);
        let says = Some("Nenhum dos 1 jogos da sua lista está com desconto.");
        assert_eq!(steam(&s, &root, &ask, &get).as_deref(), says);
        assert!(asked.borrow()[0].ends_with("steamid=76561197960265735"));
        // What was asked less than an hour ago is not asked again, and what is kept is told when nobody answers.
        assert_eq!((steam(&s, &root, &ask, &get).as_deref(), asked.borrow().len()), (says, 2));
        let old = Wishes { time: None, ..Wishes::read(&crate::store::text(&root.join(WISHES)).expect("kept")) };
        put(WISHES, &old.write());
        assert!(steam(&s, &root, &ask, &|_| None).is_some_and(|s| s.ends_with("Isto é da última vez.")));
        let _ = std::fs::remove_dir_all(root);
    }

    #[test]
    fn the_games_of_every_store() {
        let root = std::env::temp_dir().join(format!("boxbox-lojas-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&root);
        let put = |f: &str, s: &str| {
            let f = root.join(f);
            create_dir_all(f.parent().expect("a folder")).and_then(|()| write(f, s)).expect("written");
        };
        let other = root.join("outro disco");
        let acf = |app: u32, name: &str, flags: u32| format!("\"AppState\"\n{{\n\"appid\" \"{app}\"\n\"name\" \"{name}\"\n\"StateFlags\" \"{flags}\"\n\"installdir\" \"{name}\"\n\"SizeOnDisk\" \"2147483648\"\n\"BytesToDownload\" \"200\"\n\"BytesDownloaded\" \"50\"\n}}");
        put("steam/steamapps/libraryfolders.vdf", &format!("\"libraryfolders\"\n{{\n\"0\" {{ \"path\" \"{}\" }}\n}}", other.to_string_lossy().replace('\\', "\\\\")));
        put("steam/steamapps/appmanifest_10.acf", &acf(10, "Lua Torta", 4));
        put("outro disco/steamapps/appmanifest_20.acf", &acf(20, "Maré Alta", 1026));
        put("steam/logs/content_log.txt", "[2026-05-20 12:00:10] AppID 20 App update changed : Running Update,Downloading,Staging,\r\n");
        put("steam/userdata/7/config/localconfig.vdf", "\"apps\" { \"10\" { \"Playtime\" \"90\" } \"99\" { \"Playtime\" \"5\" } }");
        put("steam/userdata/8/config/localconfig.vdf", "\"apps\" { \"10\" { \"Playtime\" \"30\" } }");
        put("epic/a.item", &format!(r#"{{"DisplayName":"Ilha","InstallLocation":"{}","AppName":"i"}}"#, root.join("jogo da ilha").to_string_lossy().replace('\\', "\\\\")));
        put("epic/b.txt", "lixo");
        put("jogo da ilha/dados/a.bin", &"x".repeat(3000));
        put("heroic/legendaryConfig/legendary/installed.json", r#"{"s":{"app_name":"s","title":"Sol Frio","install_path":"/nada/sol","install_size":4096}}"#);
        put("heroic/store/timestamp.json", r#"{"s":{"totalPlayed":45}}"#);
        std::fs::write(root.join("pga.db"), include_bytes!("../../casos/lutris.db")).expect("written");
        let s = Shops { steam: vec![root.join("steam")], epic: vec![root.join("epic")], heroic: vec![root.join("heroic")], lutris: vec![root.join("pga.db")] };
        let l = s.games(true, true);
        let one = |name: &str| l.iter().find(|g| g.name == name).unwrap_or_else(|| panic!("{name}: {l:?}"));
        assert_eq!((one("Lua Torta").minutes, one("Lua Torta").source.as_str()), (Some(120), "Steam"));
        assert_eq!((one("Maré Alta").state, one("Ilha").size, one("Sol Frio").minutes), ("down", 3000, Some(45)));
        assert!(Path::new(&one("Maré Alta").folder).starts_with(&other));
        assert_eq!(stores::says(&Ask::Coming, &l[..2]).as_deref(), Some("Maré Alta está baixando, em 25%."));
        // What the person corrected in the program with the window is worth more than what the store says.
        put("jogos.json", r#"{"x":{"Name":"Sol Frio","Before":600,"BeforeFrom":"Você","Seconds":60},"y":{"Name":"Vento","Seconds":7200}}"#);
        let p = played(&root, &s);
        let of = |name: &str| p.iter().find(|g| g.name == name).map(|g| g.minutes);
        assert_eq!((of("Sol Frio"), of("Vento"), of("Lua Torta"), of("Maré Alta")), (Some(601), Some(120), Some(750), None));
        let _ = std::fs::remove_dir_all(root);
    }

    /// The real places are only looked at, and have to give an answer, whatever is there.
    #[test]
    fn this_computer_is_read_without_trouble() {
        let l = Shops::here().games(false, false);
        assert!(l.iter().all(|g| !g.name.is_empty()));
    }
}
