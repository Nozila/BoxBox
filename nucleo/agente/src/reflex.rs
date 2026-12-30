//! Requests so common that no AI is needed: `Reflex.Plan` of src/Agent.cs. What it opens inside Steam, the account that is
//! chosen there and the picture of the screen stay in the C#; here those requests go to the AI.
use crate::apps::{find, folder, named, panel, site};
use crate::direct::{self, Shops};
use crate::rx::{group, rx, Rx};
use crate::steps::Line;
use crate::strokes;
use crate::talk::{join, read};
use boxbox_guarda::text::{plain, units, words};
use std::sync::LazyLock;

/// What is known of this computer.
#[derive(Debug, Clone, Default)]
pub struct Home {
    /// The names of the installed programs.
    pub apps: Vec<String>,
    /// The one that opens links.
    pub browser: Option<String>,
    /// There is an AI for what is not clear.
    pub mind: bool,
    /// The settings are the ones of Windows.
    pub windows: bool,
    /// The calculator writes 2.5, and not 2,5.
    pub point: bool,
    /// How the sites that were already used look for something: [`crate::direct`].
    pub shops: Shops,
}

impl Home {
    /// The address of a search in this site.
    fn search(&self, name: &str, q: &str) -> Option<String> {
        site(name, Some(q)).or_else(|| direct::site(&self.shops, name, Some(q)))
    }

    fn has(&self, name: &str) -> Option<&str> {
        find(name, &self.apps, self.browser.as_deref()).map(|i| self.apps[i].as_str())
    }
}

pub(crate) const VERBS: &str = "abr(?:e|a|ir)|inici(?:a|e|ar)|pesquis(?:a|e|ar)|procur(?:a|e|ar)|busc(?:a|ar)|busque|clic(?:a|ar)|clique|escrev(?:e|a|er)|digit(?:a|e|ar)|apert(?:a|e|ar)|pression(?:a|e|ar)|fech(?:a|e|ar)|minimiz(?:a|e|ar)|maximiz(?:a|e|ar)|rol(?:a|e|ar)|vai|va|ir|entr(?:a|e|ar)|acess(?:a|e|ar)|volt(?:a|e|ar)|avanc(?:a|e|ar)|atualiz(?:a|e|ar)|recarreg(?:a|ue|ar)|copi(?:a|e|ar)|col(?:a|e|ar)|seleciona|mostr(?:a|e|ar)|tir(?:a|e|ar)|toc(?:a|ar)|v[eê]|veja|ver|olh(?:a|e|ar)|log(?:a|ue|ar)|us(?:a|e|ar)";
pub(crate) const MORE: &str = "preench(?:e|a|er)|cri(?:a|e|ar)|manda|mande|mandar|envi(?:a|e|ar)|respond(?:e|a|er)|baix(?:a|e|ar)|organiz(?:a|e|ar)|renomei(?:a|e)|renomear|mov(?:e|a|er)|troc(?:a|ar)|troque|mud(?:a|e|ar)|edit(?:a|e|ar)|segu(?:e|ir)|assist(?:e|ir)|adicion(?:a|e|ar)|marc(?:a|ar)|marque|desmarc(?:a|ar)|exclu(?:i|a|ir)|instal(?:a|e|ar)|compar(?:a|e|ar)|encontr(?:a|e|ar)|ach(?:a|e|ar)|lig(?:a|ue|ar)|deslig(?:a|ue|ar)|us(?:a|e|ar)|faz|faca|fazer|resolv(?:e|a|er)|joga|coloc(?:a|ar)|coloque|poe|comec(?:a|e|ar)";
/// What comes after opening something, and is not a step by itself.
const THEN: &str = "calcul(?:a|e|ar)|diz|diga|dizer|fal(?:a|e|ar)|cont(?:a|e|ar)|inform(?:a|e|ar)|descobr(?:e|a|ir)|confer(?:e|ir)|confira|verifi(?:ca|car)|verifique|l(?:e|ê|er)|leia";

/// Where one step ends and the next one begins: with every step known, or only the first ones.
static PARTS: LazyLock<[Rx; 2]> = LazyLock::new(|| {
    [String::new(), format!("|{VERBS}|{MORE}")].map(|more| {
        Rx::new(&format!(
            r"(?i)(?:\s*[,;]\s*|\s+)(?:e\s+(?:depois\s+|então\s+)?|depois\s+|então\s+|aí\s+)(?=(?:me\s+)?(?:{VERBS}|{THEN}{more})\b)|\s*[,;]\s*(?=(?:{VERBS})\b)"
        ))
    })
});

/// The whole sentence, in its plain words, and the step that it is.
static FIXED: LazyLock<Vec<(Rx, &str, &str)>> = LazyLock::new(|| {
    let all = [
        ("fech(?:a|e|ar) (?:a |essa |esta )?aba", "tecla", "ctrl+w"),
        ("fech(?:a|e|ar) (?:a |essa |esta )?janela|fech(?:a|e|ar) (?:isso|esse programa|o programa)", "tecla", "alt+f4"),
        ("(?:reabr(?:e|a|ir)|volta) (?:a )?(?:ultima )?aba(?: fechada)?", "tecla", "ctrl+shift+t"),
        ("minimiz(?:a|e|ar) tudo|mostr(?:a|e|ar) (?:a )?area de trabalho", "tecla", "win+d"),
        ("minimiz(?:a|e|ar)(?: a| essa| esta| isso)?(?: janela)?", "tecla", "win+down"),
        ("maximiz(?:a|e|ar)(?: a| essa| esta| isso)?(?: janela)?", "tecla", "win+up"),
        ("volt(?:a|e|ar)(?: a pagina| uma pagina| pagina)?", "tecla", "alt+left"),
        ("avanc(?:a|e|ar)(?: a pagina| uma pagina)?", "tecla", "alt+right"),
        ("(?:atualiz(?:a|e|ar)|recarreg(?:a|ue|ar))(?: a| essa)?(?: pagina)?", "tecla", "f5"),
        ("copi(?:a|e|ar)(?: isso)?", "tecla", "ctrl+c"),
        ("col(?:a|e|ar)(?: isso| aqui)?", "tecla", "ctrl+v"),
        ("seleciona(?:r)? tudo", "tecla", "ctrl+a"),
        ("copi(?:a|e|ar) tudo", "tecla", "ctrl+a ctrl+c"),
        ("(?:vai |ir )?(?:para |pra )?(?:a )?tela cheia", "tecla", "f11"),
        ("troc(?:a|ar) de janela", "tecla", "alt+tab"),
        ("proxima aba", "tecla", "ctrl+tab"),
        ("rol(?:a|e|ar)(?: a tela| a pagina)?(?: mais)?(?: (?:para|pra|pro) baixo)?|desc(?:e|er)(?: a pagina| a tela)?", "rolar", "baixo 5"),
        ("rol(?:a|e|ar)(?: a tela| a pagina)?(?: mais)? (?:para|pra|pro) cima|sob(?:e|ir)(?: a pagina| a tela)?", "rolar", "cima 5"),
        ("(?:vai |ir )(?:para |pro |ao )(?:o )?(?:fim|final)(?: da pagina)?", "tecla", "ctrl+end"),
        ("(?:vai |ir |volta )(?:para |pro |ao )(?:o )?(?:topo|inicio|comeco)(?: da pagina)?", "tecla", "ctrl+home"),
    ];
    all.into_iter().map(|(p, verb, target)| (Rx::new(&format!("^(?:{p})$")), verb, target)).collect()
});

fn one(verb: &str, target: impl Into<String>) -> Line {
    Line { verb: verb.to_owned(), target: target.into(), ..Line::default() }
}

fn writes(target: &str, text: &str) -> Line {
    Line { text: Some(text.to_owned()), ..one("escrever", target) }
}

/// What is said after these words, as it was written, or None when it does not begin with them: `Brain.After`.
fn after(text: &str, begins: &Rx) -> Option<String> {
    let t = read(text);
    let (mut all, mut ends) = (String::new(), Vec::new());
    for w in &t {
        all.push_str(&w.n);
        all.push(' ');
        ends.push(all.len());
    }
    let size = begins.caps(&all)?.get(0)?.end();
    let skip = ends.iter().position(|e| *e >= size)? + 1;
    Some(join(&t, skip, t.len()).trim_matches([' ', ',', '?']).to_owned())
}

/// The same, and something was said.
fn rest(text: &str, begins: &Rx) -> Option<String> {
    after(text, begins).filter(|s| !s.is_empty())
}

/// What to look for is a name. "meu amigo tal para ver o nível dele" is a task, and typing it all in a search box only looks
/// like doing it.
pub fn purpose(q: &str) -> bool {
    rx!(r"\b(?:para|pra|e) (?:eu )?(?:ver|verificar|saber|achar|descobrir|conferir|comparar|abrir|olhar|dizer|mostrar|checar|me \w+)\b|\b(?:me|meus?|minhas?|dele|dela|deles|delas|seu nivel|amig[oa]s?|perfil)\b|\b(?:to (?:see|check|find|know|compare)|my|his|her|their|friends?)\b").hit(&plain(q))
}

/// "7 vezes 8" as the keys of a calculator, or None when it is more than that.
pub fn sum(s: &str) -> Option<String> {
    let s = format!(" {} ", s.to_lowercase());
    let s = rx!(r"(?<=[\d\s)])(?:vezes|multiplicado por|x|times)(?=[\d\s(])").swap(&s, "*");
    let s = rx!(r"(?<=[\d\s)])(?:mais|plus)(?=[\d\s(])").swap(&s, "+");
    let s = rx!(r"(?<=[\d\s)])(?:menos|minus)(?=[\d\s(])").swap(&s, "-");
    let s = rx!(r"(?<=[\d\s)])(?:dividido por|divided by|÷)(?=[\d\s(])").swap(&s, "/");
    let s = rx!(r"\s+").swap(&s, "");
    rx!(r"^\(*\d+(?:[.,]\d+)?\)*(?:[-+*/]\(*\d+(?:[.,]\d+)?\)*)+$").hit(&s).then_some(s)
}

/// The steps of a request, or None when it takes thinking. `some`: only the beginning, up to where it does.
pub fn plan(text: &str, home: &Home, some: bool) -> Option<Vec<Line>> {
    let text = rx!(r"(?i)^(?:(?:por favor|pode|você pode|voce pode|agora|box,? ?box)[ ,]+)+").swap(text.trim().trim_end_matches(['.', '!']), "");
    if text.is_empty() || units(&text) > 240 || text.contains('\n') {
        return None;
    }
    let (mut all, mut place, mut app): (Vec<Line>, Option<String>, Option<String>) = (Vec::new(), None, None);
    for part in PARTS[usize::from(some)].split(&text) {
        let part = part.trim();
        let calculates = !all.is_empty() && matches!(app.as_deref(), Some("calculadora" | "calculator"));
        let keys = if calculates { counted(part, home) } else { None };
        let Some((step, instead)) = keys.map(|k| (k, false)).or_else(|| step(part, &mut place, home)) else {
            if !some {
                return None;
            }
            // The rest is for the AI, that begins with the program already open.
            if let Some(only) = opens(part, home).filter(|_| all.is_empty()) {
                all.push(one("abrir", only));
            }
            break;
        };
        if step.verb == "abrir" {
            if let Some(found) = Some(&step.target).filter(|t| !t.contains(':')).and_then(|t| home.has(t)) {
                app = Some(plain(found));
            }
            if instead && all.last().is_some_and(|l| l.verb == "abrir") {
                all.pop();
            }
        }
        all.push(step);
    }
    // The address already opens it.
    for i in (1..all.len()).rev() {
        let browser = rx!("^(?:o |meu )?(?:navegador|browser)$").hit(plain(&all[i - 1].target).trim());
        if all[i - 1].verb == "abrir" && all[i].verb == "abrir" && browser && all[i].target.starts_with("http") {
            all.remove(i - 1);
        }
    }
    (1..=8).contains(&all.len()).then_some(all)
}

/// "calcula 7 vezes 8", with the calculator open.
fn counted(part: &str, home: &Home) -> Option<Line> {
    let what = rest(part, rx!("^(?:(?:me )?(?:calcul(?:a|e|ar)|diz|fala|mostra)(?: ai| aqui)?(?: quanto (?:e|da))?) "))?;
    let comma = if home.point { "." } else { "," };
    sum(&what).map(|s| writes("", &format!("{}=", s.replace(',', comma))))
}

/// The only program that a part speaks of, when it asks to open it and something else.
fn opens(part: &str, home: &Home) -> Option<String> {
    let p = plain(part);
    let open = rx!("^(?:abr(?:e|a|ir)|entr(?:a|e|ar)|v(?:ai|a|e)|mostr(?:a|e|ar)) ").hit(p.trim());
    let other = rx!(r"\b(?:sites?|paginas?|navegador|arquivos?|pastas?)\b").hit(&p);
    let l = if open && !other { named(part, &home.apps) } else { Vec::new() };
    <[String; 1]>::try_from(l).ok().map(|[only]| only)
}

type Found = Option<(Line, bool)>;

/// One part as a step, and whether it takes the place of what was opened just before. `place` is the site that is open.
fn step(t: &str, place: &mut Option<String>, home: &Home) -> Found {
    let all = words(t).join(" ");
    if let Some((_, verb, target)) = FIXED.iter().find(|f| f.0.hit(&all)) {
        return Some((one(verb, *target), false));
    }
    let web = rx!(r"(?i)^(?:abr(?:e|a|ir)|v(?:ai|á|a) (?:para|pra|no|em)(?: o)?|ir para|entr(?:a|e|ar) (?:em|no)|acess(?:a|e|ar))(?: o site| o)?\s+((?:https?://)?[\w-]+(?:\.[\w-]+)+(?:[/?]\S*)?)$");
    if let Some(m) = web.caps(t) {
        let s = group(&m, 1);
        *place = None;
        let file = rx!(r"(?i)\.(?:exe|msi|bat|cmd|ps1|txt|pdf|docx?|xlsx?|png|jpe?g|zip|mp[34])$").hit(s);
        return (!file).then(|| (one("abrir", address(s)), false));
    }
    if let Some(s) = rest(t, rx!("^(?:(?:pesquis(?:a|e|ar)|procur(?:a|e|ar)|busc(?:a|ar)|busque)(?: por| pelo| pela| sobre)?) ")) {
        return search(&s, place.as_deref(), home);
    }
    let open = rx!("^(?:(?:abr(?:e|a|ir)|inici(?:a|e|ar)|vai (?:para|pra|pro|no|na|em)|va (?:para|pra|pro|no|na)|ir para|entr(?:a|e|ar) (?:em|no|na)|acess(?:a|e|ar)|mostr(?:a|e|ar))(?: o site(?: do| da| de)?| o programa| o aplicativo| o app| a pasta(?: de| do| da)?| a janela(?: do| da| de)?| o| a| os| as| um| uma)?) ");
    if let Some(s) = rest(t, open) {
        return go(s.trim_matches(['"', ' ']), all.starts_with("mostr"), place, home).map(|l| (l, false));
    }
    let click = rx!("^(?:(?:clic(?:a|ar)|clique)(?: em cima)?(?: do| da| no| na| em)?(?: botao| link| item| aba| menu)?(?: do| da| de)?) ");
    if let Some(s) = rest(t, click) {
        return (words(&s).len() <= 7).then(|| (one("clicar", s.trim_matches('"')), false));
    }
    if let Some(s) = rest(t, rx!("^(?:(?:escrev(?:e|a|er)|digit(?:a|e|ar))(?: ai| aqui| isso)?) ")) {
        return text(t, &s, home).map(|l| (l, false));
    }
    press(t).map(|l| (l, false))
}

fn address(s: &str) -> String {
    if s.to_ascii_lowercase().starts_with("http") { s.to_owned() } else { format!("https://{s}") }
}

/// Something to open: a folder, a screen of the settings, a program or a site, in this order.
fn go(s: &str, shows: bool, place: &mut Option<String>, home: &Home) -> Option<Line> {
    let n = plain(s);
    if rx!("^(?:nova aba|aba nova)$").hit(&n) {
        return Some(one("tecla", "ctrl+t"));
    }
    if n == "nova janela" {
        return Some(one("tecla", "ctrl+n"));
    }
    if rx!(r"^(?:https?://)?[\w-]+(?:\.[\w-]+)+(?:/\S*)?$").hit(s) {
        return Some(one("abrir", address(s)));
    }
    if folder(&n).is_some() {
        return Some(one("abrir", n));
    }
    if let Some(p) = panel(s).filter(|_| home.windows) {
        return Some(one("abrir", p));
    }
    if shows {
        return None;
    }
    *place = site(&n, None).map(|_| n.clone());
    if home.has(&n).is_some() {
        return Some(one("abrir", s));
    }
    site(&n, None).map(|x| one("abrir", x))
}

fn search(s: &str, place: Option<&str>, home: &Home) -> Found {
    // A program that is installed is not traded for its site: the AI does it on the screen.
    let inside = |name: &str, q: &str| -> Option<Line> {
        if purpose(q) || home.has(name).is_some() {
            return None;
        }
        home.search(name, q).map(|x| one("abrir", x))
    };
    let known = |name: &str| home.search(name, "a").is_some();
    if let Some(m) = rx!(r"(?i)^(.+?)\s+(?:no|na|em)\s+([\p{L} ]+)$").caps(s).filter(|m| known(group(m, 2))) {
        return inside(group(&m, 2), group(&m, 1).trim_matches('"')).map(|l| (l, false));
    }
    if let Some(m) = rx!(r"(?i)^(?:no|na|em)\s+(\p{L}+)\s+(?:por\s+)?(.+)$").caps(s).filter(|m| known(group(m, 1))) {
        return inside(group(&m, 1), group(&m, 2)).map(|l| (l, false));
    }
    let s = rx!(r"(?i)^(?:(?:na|pela) (?:internet|web)|no google|online)\s+(?:por\s+|sobre\s+)?").swap(s, "");
    let q = s.trim_matches('"');
    if let Some(at) = place.filter(|p| known(p)) {
        return inside(at, q).map(|l| (l, true));
    }
    let here = rx!(r"\b(?:arquivo|pasta|aqui|nessa|nesta|e-?mail|mensagem)\b").hit(&plain(q));
    if here || home.mind && purpose(q) {
        return None;
    }
    site("google", Some(q)).map(|x| (one("abrir", x), false))
}

/// What to write, when that is what was said, and not where or about what.
fn text(t: &str, s: &str, home: &Home) -> Option<Line> {
    let (p, quoted) = (plain(s), t.contains(['"', '“']));
    let place = !quoted && rx!(r"^(?:no|na|nos|nas|em|num|numa|in|on|at)\s+\w").hit(&p);
    let kind = rx!(r"^(?:um|uma|o|a)\s+(?:texto|e-?mail|mensagem|resumo|resposta|carta|post|poema|codigo)\b").hit(&p);
    let made = || rx!(r"\bcom (?:\d+|dois|duas|tres|quatro|cinco|seis|sete|oito|nove|dez) \w+$|^(?:lista|roteiro|receita|convite|historia|piada|legenda|curriculo|discurso) (?:de|do|da|para|pra|sobre|com) .+ (?:com|sobre|para|pra) ").hit(&p);
    if place || kind || !quoted && home.mind && made() {
        return None;
    }
    let bare = |s: &str| s.trim_matches(['"', ':', ' ']).to_owned();
    if let Some(m) = rx!(r"(?i)^(.+?)\s+(?:no|na)\s+campo\s+(?:de\s+|do\s+|da\s+)?(.+)$").caps(s) {
        return Some(writes(group(&m, 2), &bare(group(&m, 1))));
    }
    Some(writes("", &bare(s)))
}

/// "aperta ctrl e s", "segura a tecla w por 4 segundos".
fn press(t: &str) -> Option<Line> {
    let p = plain(t);
    let hold = rx!(r"^(?:segur(?:a|e|ar)|mant(?:em|er|enha)|hold)(?: down)?(?: a tecla| o| a| the)? (\S+)(?: apertad[ao]| pressionad[ao])? (?:por|durante|for) (\d{1,2}) ?(?:s|seg|segundos?|seconds?)[.!]?$");
    if let Some(m) = hold.caps(p.trim()).filter(|m| strokes::parse(group(m, 1)).is_some()) {
        return Some(one("tecla", format!("{} {}s", group(&m, 1), group(&m, 2))));
    }
    rest(t, rx!("^(?:(?:apert(?:a|e|ar)|pression(?:a|e|ar))(?: a tecla| as teclas| o| a)?) "))?;
    let k = rx!(r"^\S+\s+(?:a tecla |as teclas |o |a )?").swap(&p.replace("control", "ctrl"), "");
    let k = rx!(r"\s*(?:\+|\bmais\b|\be\b|\s)\s*").swap(&k, "+");
    strokes::parse(&k).map(|_| one("tecla", k))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_form_is_built() {
        assert!(FIXED.iter().all(|f| !f.0.hit("")) && PARTS.iter().all(|p| p.split("abre").len() == 1));
    }

    #[test]
    fn the_settings_of_windows_only_there() {
        let ask = "abre as configurações de som";
        assert!(plan(ask, &Home { windows: true, ..Home::default() }, false).is_some());
        assert_eq!(plan(ask, &Home::default(), false), None);
    }
}
