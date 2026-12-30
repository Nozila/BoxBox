//! What the stores of games wrote on the disk about what they installed and what they are bringing: `Loads` of src/Loads.cs and the
//! questions of src/Orders.cs. Steam, Epic, Heroic and Lutris. Only read: installing, updating and removing are of the store.
use crate::json::Json;
use crate::lang::t;
use crate::lite;
use crate::rx::{group, rx, Rx};
use crate::shelf::size;
use crate::talk::list;
use crate::tr;
use boxbox_guarda::text::{units, words};

/// "down" coming now, "build" being put in place, "check" being checked, "pause" stopped, "wait" in line, "part" not finished, "old" out
/// of date, "broken" with files missing, "leave" being removed, "" ready.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Game {
    pub name: String,
    pub source: String,
    /// The number, or the name, that the store gives it.
    pub app: String,
    pub state: &'static str,
    pub folder: String,
    pub got: u64,
    pub total: u64,
    pub size: u64,
    /// Minutes that the store counted. None when it does not count.
    pub minutes: Option<u64>,
}

/// What games share, and the runtimes of Linux: nobody plays them.
const TOOLS: [&str; 5] = ["228980", "250820", "1070560", "1391110", "1628350"];

pub(crate) fn clean(name: &str) -> String {
    rx!(r"\s+").swap(&name.replace(['™', '®', '©'], ""), " ").trim().trim_end_matches('.').to_owned()
}

/// What Steam wrote about a game, out of the number of its marks.
pub fn state(flags: u64, got: u64, total: u64) -> &'static str {
    let is = |bit: u64| flags & bit != 0;
    match () {
        () if is(2048) => "leave",
        () if is(131_072) => "check",
        () if is(4_194_304) => "build",
        () if is(1_048_576) => "down",
        () if is(2_097_152) => "build",
        () if is(512) => "pause",
        () if is(32 | 128) => "broken",
        () if is(256) => if total > got { "down" } else { "build" },
        () if is(1024) => "wait",
        () if is(2) => if is(4) || got == 0 { "old" } else { "wait" },
        () => "",
    }
}

fn field<'t>(text: &'t str, name: &str) -> Option<&'t str> {
    Rx::new(&format!("(?i)\"{name}\"\\s+\"([^\"]*)\"")).caps(text).and_then(|m| m.get(1)).map(|m| m.as_str())
}

/// The file that Steam keeps for each game. None when it is not about one.
pub fn card(text: &str) -> Option<Game> {
    let n = |k: &str| field(text, k).and_then(|v| v.parse::<i64>().ok()).and_then(|v| u64::try_from(v).ok()).unwrap_or(0);
    let app = field(text, "appid").filter(|id| rx!(r"^\d{1,10}$").hit(id) && !TOOLS.contains(id))?;
    let name = clean(field(text, "name").unwrap_or(app));
    if rx!(r"(?i)^(?:proton (?:\d|experimental|hotfix|next|easyanticheat|battleye)|steam linux runtime|steamworks)").hit(&name) {
        return None;
    }
    let mut g = Game { name, source: "Steam".to_owned(), app: app.to_owned(), folder: field(text, "installdir").unwrap_or("").to_owned(), got: n("BytesDownloaded"), total: n("BytesToDownload"), size: n("SizeOnDisk"), ..Game::default() };
    g.state = state(n("StateFlags"), g.got, g.total);
    if g.state == "build" && n("BytesToStage") > 0 {
        (g.got, g.total) = (n("BytesStaged"), n("BytesToStage"));
    }
    Some(g)
}

/// The folders where Steam keeps games, as libraryfolders.vdf says.
pub fn libraries(text: &str) -> Vec<String> {
    rx!(r#""path"\s+"([^"]+)""#).all(text).iter().map(|m| group(m, 1).replace("\\\\", "\\")).collect()
}

/// How long each game was played, in minutes, by its number: localconfig.vdf.
pub fn minutes(text: &str) -> Vec<(String, u64)> {
    let (mut open, mut last, mut before): (Vec<String>, String, bool) = (Vec::new(), String::new(), false);
    let mut l: Vec<(String, u64)> = Vec::new();
    for m in rx!(r#""((?:[^"\\]|\\.)*)"|[{}]"#).all(text) {
        match group(&m, 0) {
            "{" => {
                open.push(std::mem::take(&mut last));
                before = false;
            }
            "}" => {
                open.pop();
                last.clear();
                before = false;
            }
            _ => {
                let v = group(&m, 1);
                let app = open.last().filter(|a| !a.is_empty() && a.bytes().all(|b| b.is_ascii_digit()));
                if let (true, Some(app), Ok(n)) = (before, app, v.parse::<u64>()) {
                    match l.iter_mut().find(|x| x.0 == *app) {
                        Some(x) => x.1 += n,
                        None => l.push((app.clone(), n)),
                    }
                }
                before = !before && v == "Playtime";
                v.clone_into(&mut last);
            }
        }
    }
    l
}

/// With the store closed nothing is coming, and its diary says what it was doing last.
pub fn merge(l: &mut [Game], log: &str, open: bool) {
    let said = rx!(r"AppID (\d+) App update changed : ([^\r\n]*)").all(log);
    for g in l.iter_mut().filter(|g| g.source == "Steam") {
        let busy = matches!(g.state, "down" | "build" | "check");
        if !open {
            if busy {
                g.state = "pause";
            }
            continue;
        }
        let Some(last) = said.iter().rfind(|m| group(m, 1) == g.app).map(|m| group(m, 2)) else { continue };
        let has = |w: &str| last.contains(w);
        g.state = match () {
            () if has("Validating") || has("Verifying") => "check",
            () if has("Committing") => "build",
            () if has("Downloading") => "down",
            () if has("Staging") => "build",
            () if last.starts_with("None") && busy => if g.total > g.got { "pause" } else { "" },
            () => g.state,
        };
    }
}

fn whole(j: &Json, k: &str) -> u64 {
    j.get(k).and_then(|v| v.number().or_else(|| v.str()?.trim().parse().ok())).filter(|v| (0.0..1e15).contains(v)).map_or(0, |v| v as u64)
}

fn yes(j: &Json, k: &str) -> bool {
    j.get(k) == Some(&Json::Bool(true)) || j.text(k).eq_ignore_ascii_case("true")
}

/// One file of the folder of Epic. None for an extra and for a program: they are not games.
pub fn epic(text: &str) -> Option<Game> {
    let j = Json::read(text.trim_start_matches('\u{feff}'))?;
    let (name, folder, app, main) = (j.text("DisplayName"), j.text("InstallLocation"), j.text("AppName"), j.text("MainGameAppName"));
    let kinds = j.get("AppCategories").map_or(&[][..], Json::list);
    let game = kinds.is_empty() || kinds.iter().filter_map(Json::str).any(|k| k == "games");
    if name.is_empty() || folder.is_empty() || !game || !main.is_empty() && main != app {
        return None;
    }
    let state = if yes(&j, "bIsIncompleteInstall") { "wait" } else if yes(&j, "bNeedsValidation") { "broken" } else { "" };
    Some(Game { name: clean(&name), source: "Epic".to_owned(), app, state, folder, size: whole(&j, "InstallSize"), ..Game::default() })
}

fn last_part(path: &str) -> String {
    path.trim_end_matches(['/', '\\']).rsplit(['/', '\\']).next().unwrap_or("").to_owned()
}

/// What Heroic installed. `titles`: the file with the names, for the stores whose list does not have them.
pub fn heroic(store: &str, installed: &str, titles: &str) -> Vec<Game> {
    let read = |s: &str| Json::read(s.trim_start_matches('\u{feff}')).unwrap_or(Json::Null);
    let (all, names) = (read(installed), read(titles));
    let id = |j: &Json| ["app_name", "appName", "id"].into_iter().map(|k| j.text(k)).find(|s| !s.is_empty()).unwrap_or_default();
    // {"app": {…}}, {"installed": [{…}]} or [{…}]: each store has its own.
    let each: Vec<Json> = match &all {
        Json::Map(m) if all.get("installed").is_none() && all.get("games").is_none() => m.iter().filter(|x| matches!(x.1, Json::Map(_))).map(|x| x.1.clone()).collect(),
        Json::Map(_) => all.get("installed").or_else(|| all.get("games")).map_or(&[][..], Json::list).to_vec(),
        list => list.list().to_vec(),
    };
    let known = names.get("games").or_else(|| names.get("library")).unwrap_or(&names).list();
    let called = |app: &str| known.iter().find(|k| id(k) == app).map(|k| [k.text("title"), k.get("product").map_or_else(String::new, |p| p.text("title"))]).and_then(|l| l.into_iter().find(|s| !s.is_empty()));
    let one = |j: &Json| {
        let app = id(j);
        let inside = j.get("install").unwrap_or(&Json::Null);
        let folder = [j.text("install_path"), j.text("path"), inside.text("install_path"), j.text("folder_name")].into_iter().find(|s| !s.is_empty()).unwrap_or_default();
        let name = Some(j.text("title")).filter(|s| !s.is_empty()).or_else(|| called(&app)).unwrap_or_else(|| last_part(&folder));
        let extra = yes(j, "is_dlc") || j.get("is_installed") == Some(&Json::Bool(false));
        (!app.is_empty() && !name.is_empty() && !extra).then(|| Game { name: clean(&name), source: store.to_owned(), app, folder, size: whole(j, "install_size"), state: if yes(j, "needs_verification") { "broken" } else { "" }, ..Game::default() })
    };
    each.iter().filter_map(one).collect()
}

/// Minutes that Heroic counted, by the name of the game in the store: timestamp.json.
pub fn heroic_minutes(text: &str) -> Vec<(String, u64)> {
    match Json::read(text) {
        Some(Json::Map(m)) => m.iter().map(|(app, j)| (app.clone(), whole(j, "totalPlayed"))).filter(|x| x.1 > 0).collect(),
        _ => Vec::new(),
    }
}

/// What Lutris installed: pga.db. It counts in hours. What it brings from Steam is told by Steam.
pub fn lutris(file: &[u8]) -> Vec<Game> {
    let Some(t) = lite::table(file, "games") else { return Vec::new() };
    let one = |r: &Vec<lite::Cell>| {
        let name = clean(t.at(r, "name").text());
        let here = t.at(r, "installed").number() == Some(1.0) && !t.at(r, "runner").text().eq_ignore_ascii_case("steam");
        let hours = t.at(r, "playtime").number().filter(|h| (0.0..1e6).contains(h));
        (here && !name.is_empty()).then(|| Game { name, source: "Lutris".to_owned(), app: t.at(r, "slug").text().to_owned(), folder: t.at(r, "directory").text().to_owned(), minutes: hours.map(|h| (h * 60.0).round() as u64), ..Game::default() })
    };
    t.rows.iter().filter_map(one).collect()
}

// ---- what is asked

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Ask {
    /// What is coming, and what is out of date.
    Coming,
    /// How much all of them take, or this one.
    Room,
    Size(String),
    /// Which ones there are.
    List,
}

/// A sentence about the stores. None when it is about something else.
pub fn asked(what: &str) -> Option<Ask> {
    let all = format!(" {} ", words(what).join(" "));
    let updates = rx!("^ (?:quais|que|tem) (?:jogos? )?(?:(?:pedem|precisam de|tem|com) )?atualizac(?:ao|oes)(?: (?:de|nos|dos|para os) (?:meus )?jogos)? $").hit(&all) && all.contains(" jogo");
    if updates || rx!("^ (?:o que|oq|que jogos?|quais jogos|qual jogo|tem (?:algo|alguma coisa|algum jogo|jogo)) (?:que )?(?:(?:ta|esta|estao|tao) )?(?:baixando|atualizando)(?: agora| na steam| ai)* $").hit(&all) || rx!(" (?:como (?:ta|esta|vai)|quanto falta (?:pro|para o|do|no)|andamento do) (?:o |meu )?downloads?(?: (?:do|da) .+)? $").hit(&all) {
        return Some(Ask::Coming);
    }
    if rx!("^ (?:quanto (?:espaco )?(?:os )?(?:meus )?jogos (?:ocupam|estao ocupando|tao ocupando)|quanto (?:espaco )?ocupam (?:os )?meus jogos|(?:qual|que|quais) (?:e o )?jogos? (?:que )?(?:mais )?(?:ocupa|ocupam|pesa|pesam)(?: mais)?(?: espaco)?(?: no (?:disco|ssd|hd|pc))?) $").hit(&all) {
        return Some(Ask::Room);
    }
    if rx!("^ (?:quais|que) (?:sao )?(?:os )?(?:meus )?jogos (?:(?:que )?(?:eu )?(?:tenho|estao|tao) )?(?:instalados?|nesse pc|neste computador|no (?:pc|computador|notebook)|aqui)(?: (?:no|nesse|neste) (?:pc|computador|notebook))? $|^ (?:lista|mostra) (?:os )?(?:meus )?jogos(?: instalados)? $").hit(&all) {
        return Some(Ask::List);
    }
    let m = rx!("^ (?:quanto (?:de )?(?:espaco )?(?:(?:que )?o |a )?(?:jogo )?(.+?) (?:ocupa|pesa|ta ocupando|esta ocupando)(?: de espaco)?|quanto (?:de espaco )?(?:ocupa|pesa) (?:o |a )?(?:jogo )?(.+?)|qual (?:e )?o tamanho (?:do|da) (?:jogo )?(.+?))(?: no (?:disco|pc|ssd|hd))? $").caps(&all)?;
    Some(Ask::Size([1, 2, 3].map(|i| group(&m, i)).concat()))
}

fn flat(s: &str) -> String {
    words(s).join(" ")
}

/// The games that the words may be about, the best ones only. Two names with the same strength come together, so that it can be asked.
pub fn which<'g>(said: &str, all: &'g [Game]) -> Vec<&'g Game> {
    let want = rx!("^(?:(?:o|a|os|as|do|da|meu|minha|jogo|game) )+").swap(&flat(said), "").to_string();
    let (mut best, mut most) = (Vec::new(), 0);
    if units(&want) < 2 {
        return best;
    }
    for g in all {
        let n = flat(&g.name);
        let brief: String = n.split(' ').filter(|w| !w.is_empty()).map(|w| if w.starts_with(|c: char| c.is_ascii_digit()) { w.to_owned() } else { w.chars().take(1).collect() }).collect();
        let every = want.split(' ').all(|w| format!(" {n} ").contains(&format!(" {w} ")));
        let s = if n == want {
            5
        } else if n.starts_with(&format!("{want} ")) {
            4
        } else if every && units(&want) >= 3 {
            3
        } else if units(&brief) > 1 && brief == want.replace(' ', "") {
            2
        } else {
            0
        };
        if s == 0 || s < most {
            continue;
        }
        if s > most {
            best.clear();
            most = s;
        }
        best.push(g);
    }
    best
}

fn many(l: &[&Game], most: usize) -> String {
    let names: Vec<String> = l.iter().take(most).map(|g| g.name.clone()).collect();
    list(&names) + &if l.len() > most { tr!(" e mais {}", l.len() - most) } else { String::new() }
}

fn progress(g: &Game) -> String {
    let how = match g.state {
        "pause" => " está parado",
        "part" => " não terminou de baixar",
        "wait" => " espera a vez",
        "check" => " está sendo conferido",
        "build" => " está sendo montado",
        "leave" => " está saindo",
        _ => " está baixando",
    };
    let part = if g.total > 0 && g.state != "leave" { tr!(", em §at{}%", g.got.min(g.total) * 100 / g.total) } else { String::new() };
    g.name.clone() + &t(how) + &part
}

pub fn coming(l: &[Game]) -> String {
    let late = |g: &&Game| matches!(g.state, "old" | "broken");
    let (now, old): (Vec<&Game>, Vec<&Game>) = (l.iter().filter(|g| !g.state.is_empty() && !late(g)).collect(), l.iter().filter(late).collect());
    let s = if now.is_empty() { t("Nada baixando agora.") } else { now.iter().map(|g| progress(g)).collect::<Vec<_>>().join(". ") + "." };
    match old.len() {
        0 => s,
        n => s + " " + &t(if n == 1 { "Pede atualização: " } else { "Pedem atualização: " }) + &many(&old, 5) + ".",
    }
}

pub fn room(l: &[Game]) -> String {
    let mut big: Vec<&Game> = l.iter().filter(|g| g.size > 0).collect();
    if big.is_empty() {
        return t("Não achei jogos instalados com o tamanho anotado.");
    }
    big.sort_by_key(|g| std::cmp::Reverse(g.size));
    let all = big.iter().map(|g| g.size).sum();
    let first: Vec<String> = big.iter().take(4).map(|g| format!("{}, {}", g.name, size(g.size))).collect();
    tr!("{} {} {}. Os maiores: {}.", big.len(), t(if big.len() == 1 { "jogo ocupa" } else { "jogos ocupam" }), size(all), first.join("; "))
}

/// What there is to say. `blind`: no store was found in this computer.
pub fn says(ask: &Ask, l: &[Game]) -> Option<String> {
    let none = || t("Não achei nenhum jogo instalado pela Steam, Epic, Heroic ou Lutris neste computador.");
    Some(match ask {
        _ if l.is_empty() && !matches!(ask, Ask::Size(_)) => none(),
        Ask::Coming => coming(l),
        Ask::Room => room(l),
        Ask::List => {
            let mut names: Vec<String> = l.iter().map(|g| format!("{} ({})", g.name, g.source)).collect();
            names.sort_by_key(|n| n.to_lowercase());
            let rest = names.len().saturating_sub(40);
            let head = if names.len() == 1 { t("1 jogo instalado:") } else { tr!("{} jogos instalados:", names.len()) };
            names.truncate(40);
            head + &names.iter().map(|n| format!("\n• {n}")).collect::<String>() + &if rest > 0 { tr!("\n… e mais {}", rest) } else { String::new() }
        }
        Ask::Size(name) => match which(name, l)[..] {
            [] => return None,
            [g] if g.size > 0 => tr!("{} ocupa {}.", g.name, size(g.size)),
            [g] => tr!("{}: a loja não anotou o tamanho.", g.name),
            ref l => tr!("Qual deles? {}.", many(l, 5)),
        },
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn acf(flags: &str, got: u64, total: u64) -> String {
        format!("\"AppState\"\n{{\n\t\"appid\"\t\t\"9999991\"\n\t\"name\"\t\t\"Lua Torta™\"\n\t\"StateFlags\"\t\t\"{flags}\"\n\t\"installdir\"\t\t\"Lua Torta\"\n\t\"SizeOnDisk\"\t\t\"5000\"\n\t\"BytesToDownload\"\t\t\"{total}\"\n\t\"BytesDownloaded\"\t\t\"{got}\"\n\t\"BytesToStage\"\t\t\"800\"\n\t\"BytesStaged\"\t\t\"200\"\n}}\n")
    }

    #[test]
    fn what_steam_wrote() {
        let g = card(&acf("1026", 10, 100)).expect("a game");
        assert_eq!((g.name.as_str(), g.state, g.size, g.folder.as_str()), ("Lua Torta", "wait", 5000, "Lua Torta"));
        let g = card(&acf("6291456", 100, 100)).expect("a game");
        assert_eq!((g.state, g.got, g.total), ("build", 200, 800));
        assert!(card("\"appid\"\t\"228980\"\n\"name\"\t\"Steamworks Common Redistributables\"").is_none() && card("lixo").is_none() && card("\"appid\" \"2805730\"\n\"name\" \"Proton 9.0\"").is_none());
        assert_eq!(libraries("\"0\"\n{\n\"path\"\t\"C:\\\\Steam\"\n}\n\"1\" { \"path\" \"/mnt/jogos\" }"), ["C:\\Steam", "/mnt/jogos"]);
        let l = minutes("\"apps\"\n{\n\"730\"\n{\n\"LastPlayed\" \"1\"\n\"Playtime\" \"123\"\n\"cloud\" { \"x\" \"9\" }\n\"Playtime2wks\" \"7\"\n}\n\"10\" { \"Playtime\" \"5\" }\n}");
        assert_eq!(l, [("730".to_owned(), 123), ("10".to_owned(), 5)]);
        let log = "[2026-05-20 12:00:10] AppID 9999991 App update changed : Running Update,Downloading,Staging,\r\n";
        let after = |log: &str, flags: &str, got: u64, open: bool| {
            let mut l = vec![card(&acf(flags, got, 100)).expect("a game")];
            merge(&mut l, log, open);
            l[0].state
        };
        assert_eq!((after(log, "1026", 10, true), after(log, "1049858", 25, false)), ("down", "pause"));
        assert_eq!(after(&format!("{log}[2026-05-20 12:00:50] AppID 9999991 App update changed : None\r\n"), "1049858", 100, true), "");
    }

    #[test]
    fn the_other_stores() {
        let e = epic(r#"{"DisplayName":"Lua Torta","InstallLocation":"C:\\Jogos\\Lua","AppName":"abc","MainGameAppName":"abc","InstallSize":2147483648,"AppCategories":["public","games"],"bIsIncompleteInstall":false}"#).expect("a game");
        assert_eq!((e.name.as_str(), e.size, e.state), ("Lua Torta", 2_147_483_648, ""));
        assert!(epic(r#"{"DisplayName":"Mapa","InstallLocation":"C:\\x","AppName":"b","MainGameAppName":"abc"}"#).is_none() && epic(r#"{"DisplayName":"Motor","InstallLocation":"C:\\x","AppName":"b","AppCategories":["engines"]}"#).is_none());
        let l = heroic("Epic", r#"{"abc":{"app_name":"abc","title":"Lua Torta","install_path":"/home/ana/Games/Heroic/Lua","install_size":1000,"is_dlc":false},"d":{"app_name":"d","title":"Extra","is_dlc":true}}"#, "");
        assert_eq!(l.iter().map(|g| (g.name.as_str(), g.size, g.source.as_str())).collect::<Vec<_>>(), [("Lua Torta", 1000, "Epic")]);
        let l = heroic("GOG", r#"{"installed":[{"appName":"12","install_path":"/g/Mare Alta","install_size":"1.2 GiB"},{"appName":"13","install_path":"/g/Ilha"}]}"#, r#"{"games":[{"app_name":"12","title":"Maré Alta"}]}"#);
        assert_eq!(l.iter().map(|g| (g.name.as_str(), g.size)).collect::<Vec<_>>(), [("Maré Alta", 0), ("Ilha", 0)]);
        assert_eq!(heroic("Amazon", r#"[{"id":"z","path":"/a/Sol"}]"#, r#"[{"id":"z","product":{"title":"Sol Frio"}}]"#)[0].name, "Sol Frio");
        assert!(heroic("GOG", "lixo", "").is_empty() && heroic_minutes("lixo").is_empty());
        assert_eq!(heroic_minutes(r#"{"abc":{"firstPlayed":"x","totalPlayed":90},"d":{}}"#), [("abc".to_owned(), 90)]);
        let l = lutris(include_bytes!("../../casos/lutris.db"));
        assert!(l.len() == 60 && l.iter().any(|g| g.name == "Lua Torta" && g.minutes == Some(750)));
    }

    #[test]
    fn what_is_asked_and_said() {
        let g = |name: &str, size: u64, state: &'static str| Game { name: name.to_owned(), source: "Steam".to_owned(), size, state, ..Game::default() };
        let l = [g("Lua Torta", 3 << 30, ""), g("Lua Cheia", 1 << 30, "old")];
        let says = |what: &str| asked(what).and_then(|a| says(&a, &l)).unwrap_or_else(|| "nada".to_owned());
        assert_eq!(says("quais jogos tenho instalados?"), "2 jogos instalados:\n• Lua Cheia (Steam)\n• Lua Torta (Steam)");
        assert_eq!((says("quanto ocupa lua?"), says("quanto ocupa a mala?")), ("Qual deles? Lua Torta e Lua Cheia.".to_owned(), "nada".to_owned()));
        assert_eq!(super::says(&Ask::Coming, &[]), Some("Não achei nenhum jogo instalado pela Steam, Epic, Heroic ou Lutris neste computador.".to_owned()));
    }
}
