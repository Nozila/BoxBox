//! What can be waited for besides an hour: a file that arrives, a program or a game that opens or closes, the power and the battery, and
//! another task: `Happens` of src/Letters.cs and `Moments` of src/Moments.cs. Once, unless the person says always.
use crate::clock::Moment;
use crate::lang::t;
use crate::rx::{group, rx, Captures, Rx};
use crate::talk::{is_in, upper};
use crate::tasks::Chore;
use crate::tr;
use boxbox_guarda::text::{plain, units};
use std::collections::HashMap;
use std::sync::LazyLock;

const WHEN: &str = "(?:quando|sempre que|toda vez que|assim que|logo que|na hora que|se)";
static ANY: LazyLock<String> = LazyLock::new(|| {
    let pc = "(?:pc|computador|note|notebook)";
    let arrive = "(?:eu )?(?:chegar|voltar|estiver|tiver)(?: de volta)? (?:em|no|na|pra|para|para o|para a|pro|ao|a) (?:minha |meu )?(?<place>casa|trabalho|escritorio|empresa|firma|loja|faculdade|escola|curso|oficina|consultorio)";
    let back = format!("(?:eu )?(?:(?:voltar|sentar|retornar|mexer)(?: (?:aqui|(?:pro|para o|ao|no|do) {pc}))?|ligar (?:o |meu |esse |este )?{pc})");
    let closed = "(?:(?:eu )?(?:fechar|sair d|parar d|terminar d|acabar d|terminar|acabar)(?:o |e |esse |este |essa )?(?: ?(?:o |esse |este |a |essa )?(?:jogo|partida|jogar))|(?:o jogo|a partida) (?:fechar|acabar|terminar))";
    let opened = "(?:(?:eu )?(?:abrir (?:um |o )?jogo|comecar a jogar|for jogar)|(?:o|um) jogo abrir)";
    let low = r"(?:a )?bateria (?:chegar|cair|baixar|descer|estiver|ficar|bater)(?: (?:a|em|para|pra|com|abaixo de|menor que|nos))* (?<n>\d{1,2})(?: ?%| por cento)?";
    let full = format!("(?:(?:a )?bateria (?:encher|carregar|estiver cheia|terminar de carregar|acabar de carregar)|(?:o )?{pc} (?:terminar|acabar) de carregar)");
    let out = format!("(?:(?:eu )?tirar (?:o {pc} )?da tomada|(?:faltar|acabar|cair) (?:a )?(?:luz|energia))");
    let into = format!("(?:(?:eu )?(?:ligar|colocar|por|botar) (?:o {pc} )?na tomada|(?:a )?(?:luz|energia) voltar|voltar a (?:luz|energia))");
    format!("(?:(?<at>{arrive})|(?<out>{out})|(?<in>{into})|(?<shut>{closed})|(?<open>{opened})|(?<low>{low})|(?<full>{full})|(?<back>{back}))")
});
static FIRST: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!(r"^{WHEN} {}(?:\s*,\s*|\s+)(?:e |entao )?(?<then>.{{4,}})$", *ANY)));
static LAST: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!(r"^(?<then>.{{4,}}?)\s*,?\s+{WHEN} {}$", *ANY)));

pub fn always(what: &str) -> bool {
    rx!(r"\b(?:sempre que|toda vez que)\b").hit(&plain(what))
}

/// The same letters without accents, when each one is still in its place: then a piece of one is the same piece of the other.
fn beside(what: &str) -> (String, String) {
    let s = rx!(r"\s+").swap(what, " ").trim().trim_end_matches(['.', '!']).to_owned();
    let p = plain(&s);
    (s, p)
}

/// The piece of the sentence where a group of its plain form is.
fn piece(s: &str, p: &str, m: &Captures, name: &str) -> String {
    let Some(g) = m.name(name) else { return String::new() };
    let from = p[..g.start()].chars().count();
    s.chars().skip(from).take(g.as_str().chars().count()).collect()
}

/// What it waits for, and what to do then, "" to only tell. None when it is about something else.
pub fn eye(what: &str) -> Option<(String, String)> {
    moment(what).or_else(|| happens(what))
}

fn moment(what: &str) -> Option<(String, String)> {
    let (s, p) = beside(what);
    if s.ends_with('?') || units(&s) > 300 || s.chars().count() != p.chars().count() {
        return None;
    }
    let m = FIRST.caps(&p).or_else(|| LAST.caps(&p))?;
    let then = piece(&s, &p, &m, "then");
    let then = rx!(r"^(?:[eE]|[eE]nt[aã]o) ").swap(then.trim_matches([' ', ',']), "").to_string();
    // "Quando eu voltar do mercado": it was only the beginning of another thing.
    if rx!(r"^(?:d[aeo]s?|n[ao]s?|pr[ao]|para|com|em|ate|pelo|pela)\b").hit(&plain(&then)) {
        return None;
    }
    let then = if rx!("^(?:e )?(?:me )?(?:avisa|avise|fala|fale|diz|diga|chama|chame)(?: me)?$|^(?:let me know|notify me|alert me|tell me|warn me)$").hit(&plain(&then)) { String::new() } else { then };
    let has = |name: &str| m.name(name).is_some();
    let eye = if has("at") {
        format!("place|{}", m.name("place")?.as_str())
    } else if has("out") {
        "power|off".to_owned()
    } else if has("in") {
        "power|on".to_owned()
    } else if has("shut") {
        "game|close".to_owned()
    } else if has("open") {
        "game|open".to_owned()
    } else if has("full") {
        "power|full".to_owned()
    } else if has("low") {
        let n: u32 = m.name("n")?.as_str().parse().ok().filter(|n| *n > 0)?;
        format!("power|{n}")
    } else {
        "back|".to_owned()
    };
    Some((eye, then))
}

/// The folders, as the program with the window calls them in the file, and the ones of here.
const PLACES: [(&str, &str, &str); 5] = [("downloads", "downloads?|baixados", "downloads"), ("documentos", "documentos", "documents"), ("imagens", "imagens|fotos", "pictures"), ("videos", "videos", "videos"), ("desktop", "desktop|area de trabalho", "desktop")];
const KINDS: [(&str, &str); 7] = [("pdf", "pdf"), ("jpg jpeg png webp heic gif", "imagem|foto|print"), ("mp4 mkv mov avi webm", "video"), ("xlsx xls csv ods", "planilha"), ("doc docx odt txt pdf", "documento"), ("zip rar 7z", "zip|compactado"), ("", "arquivos?|download|coisa")];

/// The name of here for a folder of the file.
pub fn folder(place: &str) -> &str {
    PLACES.iter().find(|p| p.0 == place).map_or(place, |p| p.2)
}

fn happens(what: &str) -> Option<(String, String)> {
    let (s, p) = beside(what);
    if s.chars().count() != p.chars().count() {
        return None;
    }
    let m = rx!(r"^(?:quando|sempre que|toda vez que|assim que|me avisa quando|me avise quando|avisa quando|me avisa sempre que|me avisa se)\s+(?<what>.+)$").caps(&p)?;
    let (mut said, own) = (m.name("what")?.as_str(), piece(&s, &p, &m, "what"));
    let mut then = String::new();
    if let Some((one, _)) = said.split_once(", ") {
        then = own.chars().skip(one.chars().count() + 2).collect::<String>().trim().to_owned();
        said = one;
    } else if !p.contains("avis") {
        return None;
    }
    if rx!("^(?:me )?(?:avisa|avise|fala|diz)(?: me)?$").hit(&plain(&then)) {
        then.clear();
    }
    let hit = |e: &str| Rx::new(e).hit(said);
    if let Some(e) = rx!(r"^(?:eu )?(?:chegar|receber|vier)(?: um| algum| uma)?(?: novo)? e-?mail(?: novo)?(?: (?:d[aeo]s?|sobre|com) (?:o |a )?(.{2,60}))?$").caps(said) {
        return Some((format!("mail|{}|", group(&e, 1).replace('|', " ").trim()), then));
    }
    if let Some(e) = rx!(r"^(?:eu )?(?:abrir|entrar n[ao]|fechar|sair d[ao])(?: o| a)? (.{2,40})$").caps(said).filter(|e| !rx!(r"\b(?:pagina|site|porta|loja|mercado|banco|aba|computador|pc)\b").hit(group(e, 1))) {
        let name = rx!("^(?:o|a) ").swap(group(&e, 1), "").replace('|', " ");
        return Some((format!("app|{name}|{}", if hit("^(?:eu )?(?:fechar|sair)") { "close" } else { "open" }), then));
    }
    if !rx!(r"\b(?:chegar|cair|aparecer|baixar|entrar|salvar|tiver|surgir)\b").hit(said) {
        return None;
    }
    let kind = KINDS.iter().find(|k| hit(&format!(r"\b(?:{})\b", k.1)))?.0;
    let named = PLACES.iter().rfind(|x| hit(&format!(r"\b(?:em|na|no|nas|nos|pasta)(?: pasta)?(?: de| dos| das| meus| minhas)* (?:{})\b", x.1)));
    if named.is_none() && !rx!(r"\b(?:baixar|arquivo|pdf|download)\b").hit(said) {
        return None;
    }
    Some((format!("file|{}|{kind}", named.map_or("downloads", |x| x.0)), then))
}

/// "Quando a tarefa do tempo terminar, me lembra de levar o guarda-chuva": the name of the task, and what to do then.
pub fn next(what: &str) -> Option<(String, String)> {
    let (s, p) = beside(what);
    if s.ends_with('?') || units(&s) > 300 || s.chars().count() != p.chars().count() {
        return None;
    }
    let m = rx!(r"^(?:quando|sempre que|toda vez que|assim que|logo que|depois que) (?:a |minha |a minha )?(?:tarefa|rotina) (?:d[aeo]s? |que |de que )?(?<name>.+?) (?:terminar|acabar|rodar|for feita|ficar pronta|estiver pronta)(?:\s*,\s*|\s+)(?:e |entao )?(?<then>.{4,})$").caps(&p)?;
    Some((piece(&s, &p, &m, "name"), piece(&s, &p, &m, "then").trim_matches([' ', ',']).to_owned()))
}

/// It is one of these, and not an hour nor something of the internet.
pub fn is(eye: &str) -> bool {
    rx!(r"^(?:file|app|place|back|game|power|task)\|").hit(eye)
}

/// The ones that are seen from here. Where the person is, and when they come back, only the program with the window knows.
pub fn here(eye: &str) -> bool {
    rx!(r"^(?:file\|[a-z]+\||app\|[^|]+\||game\||power\||task\|[^|]+\|)").hit(eye)
}

/// As the person reads it.
pub fn say(eye: &str) -> String {
    let p: Vec<&str> = eye.split('|').collect();
    match p[..] {
        ["file", ..] => t("quando chega um arquivo"),
        ["app", .., "close"] => t("quando fecha"),
        ["app", ..] => t("quando abre"),
        ["back", ..] => t("quando você voltar ao computador"),
        ["task", _, ref name @ ..] => tr!("quando terminar a tarefa “{}”", name.join(" ")),
        ["game", "open"] => t("quando um jogo abrir"),
        ["game", ..] => t("quando o jogo fechar"),
        ["power", "off"] => t("quando sair da tomada"),
        ["power", "on"] => t("quando voltar para a tomada"),
        ["power", "full"] => t("quando a bateria encher"),
        ["power", n] => tr!("quando a bateria chegar a {}%", n),
        ["place", ..] => t("quando você chegar"),
        _ => t("quando acontecer"),
    }
}

/// Whether a program that is running is the one that was named. `Happens.Named`.
pub fn named(process: &str, wanted: &str) -> bool {
    let bare = |s: &str| plain(s).chars().filter(char::is_ascii_alphanumeric).collect::<String>();
    let (w, p) = (bare(wanted), bare(process));
    w.len() > 1 && (p == w || w.len() > 3 && p.starts_with(&w))
}

/// Whether a file that is new counts: a download in progress has another ending.
pub fn counts(name: &str, size: u64, kinds: &str) -> bool {
    let end = name.rsplit_once('.').map_or(String::new(), |x| x.1.to_lowercase());
    size > 0 && !name.starts_with("~$") && !name.starts_with('.') && !is_in(&end, "tmp crdownload part partial opdownload download ini") && (kinds.is_empty() || is_in(&end, kinds))
}

/// How the computer is now.
pub struct Now<'a> {
    pub game: &'a dyn Fn() -> bool,
    pub running: &'a dyn Fn(&str) -> bool,
    /// How full the battery is, and whether it is on the cable. None without one.
    pub power: &'a dyn Fn() -> Option<(i64, bool)>,
    /// The files that arrived in a folder since a moment, in milliseconds of the clock of the world.
    pub files: &'a dyn Fn(&str, &str, i64) -> Vec<String>,
    /// The other tasks.
    pub others: &'a [Chore],
    /// The clock of the world, in milliseconds.
    pub world: i64,
}

/// Remembers how things were, so that only what is new counts. `Watchman`.
#[derive(Debug, Default)]
pub struct Guard {
    was: HashMap<String, String>,
}

impl Guard {
    /// Forgets the ones that are no longer waiting: turned on again days later, one of them must not believe that something has just changed.
    pub fn keep(&mut self, l: &[Chore]) {
        self.was.retain(|k, _| l.iter().any(|c| *k == format!("{}{}", c.id, c.eye)));
    }

    /// What just happened for this task, or None. What it has to remember through a restart goes in `seen`; while the program is open,
    /// what is remembered here is what counts, because the diary may be a step behind.
    pub fn look(&mut self, c: &mut Chore, now: &Now) -> Option<String> {
        let p: Vec<&str> = c.eye.split('|').collect();
        let key = format!("{}{}", c.id, c.eye);
        let old = self.was.get(&key).cloned();
        let yes = |b: bool| (if b { "yes" } else { "no" }).to_owned();
        // It changed, and to the side that was asked for.
        let mut turned = |on: bool, want: bool| {
            self.was.insert(key.clone(), yes(on));
            old.as_ref().is_some_and(|o| *o != yes(on)) && on == want
        };
        match p[..] {
            ["app", name, side] => {
                let on = (now.running)(name);
                turned(on, side == "open").then(|| upper(name) + &t(if on { " abriu" } else { " fechou" }))
            }
            ["game", side] => {
                let on = (now.game)();
                turned(on, side == "open").then(|| t(if on { "O jogo abriu" } else { "O jogo fechou" }))
            }
            ["power", side @ ("on" | "off")] => {
                let on = (now.power)()?.1;
                turned(on, side == "on").then(|| t(if on { "O computador voltou para a tomada" } else { "O computador saiu da tomada" }))
            }
            ["power", what] => {
                let (left, cable) = (now.power)()?;
                let full = what == "full";
                let on = if full { cable && left >= 100 } else { !cable && what.parse().is_ok_and(|n: i64| left <= n) };
                let then = old.map_or_else(|| c.seen.as_deref() == Some("yes") || full && c.seen.is_none(), |o| o == "yes");
                self.was.insert(key, yes(on));
                let news = (on && !then).then(|| if full { t("A bateria encheu") } else { tr!("Bateria em {}%", left) });
                c.seen = Some(yes(on));
                news
            }
            ["file", place, kinds] => {
                let since = old.and_then(|o| o.parse::<i64>().ok());
                let l = since.map_or_else(Vec::new, |since| (now.files)(place, kinds, since));
                if since.is_none() || !l.is_empty() {
                    self.was.insert(key, now.world.to_string());
                }
                let what = match &l[..] {
                    [] => return None,
                    [one] => one.clone(),
                    l => tr!("{} arquivos", l.len()),
                };
                Some(tr!("Chegou {} em {}", what, place))
            }
            ["task", id, ..] => {
                let x = now.others.iter().find(|x| x.id == id)?;
                let last = x.last.map_or_else(String::new, Moment::stamp);
                let before = old.or_else(|| c.seen.clone()).unwrap_or_else(|| last.clone());
                let ended = x.began.is_none() && last != before;
                let is = if ended { last } else { before };
                self.was.insert(key, is.clone());
                c.seen = Some(is);
                (ended && x.well()).then(|| tr!("Terminou a tarefa “{}”", x.text))
            }
            _ => None,
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::Cell;

    fn chore(eye: &str) -> Chore {
        Chore { id: "a".to_owned(), text: "Me avisa".to_owned(), eye: eye.to_owned(), ..Chore::default() }
    }

    #[test]
    fn what_changes_is_told_once() {
        let (on, left, cable) = (Cell::new(false), Cell::new(60), Cell::new(false));
        let look = |g: &mut Guard, c: &mut Chore| g.look(c, &Now { game: &|| on.get(), running: &|n| n == "discord" && on.get(), power: &|| Some((left.get(), cable.get())), files: &|_, _, _| Vec::new(), others: &[], world: 0 });
        let mut g = Guard::default();
        for (eye, says) in [("game|open", "O jogo abriu"), ("app|discord|open", "Discord abriu")] {
            let mut c = chore(eye);
            on.set(false);
            assert_eq!(look(&mut g, &mut c), None);
            on.set(true);
            assert_eq!((look(&mut g, &mut c).as_deref(), look(&mut g, &mut c)), (Some(says), None));
            on.set(false);
            assert_eq!(look(&mut g, &mut c), None);
        }
        // One that was already open when it was asked is not news.
        on.set(true);
        assert_eq!(look(&mut Guard::default(), &mut chore("game|open")), None);
        let mut low = chore("power|20");
        assert_eq!(look(&mut g, &mut low), None);
        left.set(19);
        assert_eq!((look(&mut g, &mut low).as_deref(), look(&mut g, &mut low)), (Some("Bateria em 19%"), None));
        // Opened again: it was already told.
        assert_eq!((look(&mut Guard::default(), &mut low), low.seen.as_deref()), (None, Some("yes")));
        let mut plug = chore("power|on");
        look(&mut g, &mut plug);
        cable.set(true);
        assert_eq!(look(&mut g, &mut plug).as_deref(), Some("O computador voltou para a tomada"));
        g.keep(&[]);
        assert!(g.was.is_empty());
    }

    #[test]
    fn a_file_and_another_task() {
        let there = Cell::new(false);
        let files = |place: &str, kinds: &str, since: i64| if there.get() && since < 50 { vec![format!("nota.{kinds} {place}")] } else { Vec::new() };
        let at = Moment::new(2026, 12, 30, 9, 0).expect("a moment");
        let mut other = Chore { id: "b".to_owned(), text: "Me diz o tempo".to_owned(), last: Some(at), ..Chore::default() };
        let mut g = Guard::default();
        let mut look = |c: &mut Chore, other: &Chore, world: i64| g.look(c, &Now { game: &|| false, running: &|_| false, power: &|| None, files: &files, others: std::slice::from_ref(other), world });
        let (mut c, mut after) = (chore("file|downloads|pdf"), chore("task|b|Me diz o tempo"));
        assert_eq!((look(&mut c, &other, 10), look(&mut after, &other, 10)), (None, None));
        there.set(true);
        other.last = Some(at.plus(60));
        assert_eq!(look(&mut c, &other, 60).as_deref(), Some("Chegou nota.pdf downloads em downloads"));
        assert_eq!((look(&mut c, &other, 70), look(&mut after, &other, 70).as_deref()), (None, Some("Terminou a tarefa “Me diz o tempo”")));
        assert_eq!((look(&mut after, &other, 80), look(&mut chore("power|20"), &other, 80)), (None, None));
        assert!(counts("nota.PDF", 1, "pdf") && !counts("nota.pdf", 0, "") && !counts("filme.mp4.crdownload", 9, "") && !counts("~$nota.docx", 9, "") && !counts("a.txt", 9, "pdf"));
        assert!(named("Discord", "discord") && named("PhotoshopCC", "photoshop") && !named("explorer", "ex") && !named("notepad", "discord"));
    }
}
