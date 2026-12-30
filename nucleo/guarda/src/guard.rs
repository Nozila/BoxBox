//! The rules. They look at the real thing on the screen, not at what the AI said about it, so a page that tries to give
//! orders does not get past them.
use crate::address::{host, site, Address};
use crate::patterns as p;
use crate::text::{has_word, net, plain, seen, short, units, visible, words};
use regex::Regex;
use std::sync::LazyLock;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Verdict {
    Go,
    Ask,
    No,
}

/// What to do and, when it is not simply going on, what to tell the person.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Answer {
    pub verdict: Verdict,
    pub why: Option<String>,
}

/// One thing the agent wants to do. `target` and `text` are what the AI wrote.
#[derive(Debug, Clone, Default)]
pub struct Step {
    pub verb: String,
    pub target: String,
    pub text: Option<String>,
    /// It writes a code that the person gave in the request, already checked with [`code`].
    pub code: bool,
    /// Where something is dropped.
    pub to: Option<Spot>,
    /// The part of the screen that a painting takes.
    pub room: Area,
}

/// A rectangle of the screen, in its own points.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
pub struct Area {
    pub x: i32,
    pub y: i32,
    pub w: i32,
    pub h: i32,
}

impl Area {
    /// The point in the middle, where it is held and where something is dropped on it. None when nobody said where it is.
    pub fn middle(&self) -> Option<(i32, i32)> {
        let (right, bottom) = self.ends();
        let half = |a: i32, b: i64| i32::try_from((i64::from(a) + b) / 2).ok();
        (self.w > 1 && self.h > 1).then(|| Some((half(self.x, right)?, half(self.y, bottom)?)))?
    }

    /// The right side and the bottom.
    fn ends(&self) -> (i64, i64) {
        (i64::from(self.x) + i64::from(self.w), i64::from(self.y) + i64::from(self.h))
    }

    /// The point is inside, or at most `near` away.
    fn holds(&self, x: i64, y: i64, near: i64) -> bool {
        let (right, bottom) = self.ends();
        x >= i64::from(self.x) - near && y >= i64::from(self.y) - near && x <= right + near && y <= bottom + near
    }

    fn meets(&self, other: &Area) -> bool {
        let ((right, bottom), (far, low)) = (self.ends(), other.ends());
        i64::from(other.x) < right && i64::from(self.x) < far && i64::from(other.y) < bottom && i64::from(self.y) < low
    }
}

/// One thing on the screen, with the kinds of the C#: "botão", "campo", "texto", "aba", "imagem", "escrito".
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Spot {
    pub kind: String,
    pub name: String,
    pub value: String,
    /// It is a password.
    pub secret: bool,
    /// It is there and cannot be used now.
    pub off: bool,
    /// "ligado", "marcada", "selecionado". None when it is nothing that can be on or off.
    pub mark: Option<String>,
    /// Where a link goes, when the program tells. "" for anything else.
    pub url: String,
    pub place: Area,
}

/// One look at the window in front.
#[derive(Debug, Clone, Default)]
pub struct Sight {
    pub app: String,
    pub title: String,
    pub address: String,
    /// Why it is not looked at, from [`shut`].
    pub shut: Option<String>,
    /// There is nowhere else to go from here: the screen is locked, or a game is in front.
    pub stuck: bool,
    /// Of a window that is not looked at, how much the request is about it: nothing, 1 for a word of it, 2 for its very name.
    pub meant: u8,
    /// The window describes nothing, and its letters were read from the picture.
    pub read: bool,
    pub spots: Vec<Spot>,
    /// What did not fit in the list.
    pub rest: Vec<Spot>,
    pub place: Area,
    /// What the picture covers, when it is not the window. The points of a stroke are counted in it.
    pub frame: Option<Area>,
    /// What has the focus: Enter and Space press it.
    pub focus: Option<Spot>,
    /// Every text of the window in order, also what is out of view.
    pub texts: Vec<String>,
    /// The other windows that can be seen at the same time. They have no sides of their own.
    pub sides: Vec<Sight>,
    /// It is beside another one and of the same program.
    pub kin: bool,
    /// How many windows are in front of it.
    pub deep: usize,
    /// Which window it is, as the system tells them apart.
    pub window: u64,
    /// The titles of the open windows that cannot be seen.
    pub others: Vec<String>,
}

/// Everything a decision depends on.
#[derive(Debug, Clone, Copy)]
pub struct Question<'a> {
    pub step: &'a Step,
    pub at: Option<&'a Spot>,
    pub window: Option<&'a Sight>,
    /// What the person asked.
    pub request: &'a str,
    /// Where the last text went.
    pub last_box: &'a str,
    /// What the person said never to touch.
    pub never: &'a [String],
    /// Set by the person. Even then every purchase is asked, one by one.
    pub buys: bool,
}

const PAYS: &str = "O último passo de uma compra ou pagamento é seu.";

macro_rules! rules {
    ($($name:ident = $make:expr;)*) => { $(static $name: LazyLock<Regex> = LazyLock::new(|| $make);)* };
}
rules! {
    PEEKS = net(p::PEEKS);
    MONEY = net(p::MONEY);
    CASH = net(p::CASH);
    GOODS = net(p::GOODS);
    ENDING = net(p::ENDING);
    RISKY = net(p::RISKY);
    VAULT = net(p::VAULT);
    BANK = net(p::BANK);
    BANK_TITLE = net(p::BANK_TITLE);
    TALKS = net(p::TALKS);
    TALK_BOX = net(p::TALK_BOX);
    SCRIPT = net(&format!("(?i){}", p::SCRIPT));
    SMALL_SCRIPT = net(p::SCRIPT);
    PRIVATE = net(p::PRIVATE);
    CLOSED = net(r"^(?:cmd|powershell|pwsh|windowsterminal|openconsole|conhost|regedit|mmc|taskmgr|consent|avpui|avp|securityhealthhost|securityhealthsystray|keepass|keepassxc|bitwarden|1password|credwiz|wscript|mshta)$");
    BROWSER = net(r"^(?:chrome|msedge|firefox|brave|opera|opera_gx|vivaldi|chromium|arc|zen|librewolf)(?:\.exe)?$");
    // The same ones as Linux and Mac call them.
    ELSEWHERE = net(r"^(?:(?:org\.)?(?:google[ -]chrome|microsoft[ -]edge|(?:mozilla )?firefox(?:[ -]esr| developer edition| nightly)?|brave[ -]browser|chromium(?:[ -]browser)?|opera(?: gx)?|vivaldi(?:-stable)?|safari|epiphany|gnome[ .](?:web|epiphany)|falkon|konqueror))$");
    FILES = net(r"^(?:explorer|(?:org\.gnome\.)?nautilus|(?:org\.kde\.)?dolphin|nemo|thunar|caja|pcmanfm|finder|files|arquivos$)");
    BIN = net(r"\b(?:lixeira|recycle bin|trash|lixo)\b");
    SECRETS = net(r"\b(?:senha|password|cvv|cvc|numero do cartao|card number)\b");
    CARD = net(r"(?:\d[ .-]?){13,19}");
    HOTKEY = net(r"^win\+(?:.*\+)?[rxl](?:\+|$)|ctrl\+alt\+del|^ctrl\+shift\+esc$");
    HELD = net(r"\s+\d{1,2}\s?s$");
    DELETE = net(r"(?:^|\+)(?:delete|del)$");
    PUSH = net(r"(?:^|\+)(?:enter|return|space|espaco)$");
    BARE_SITE = net(r"^[\w-]+(?:\.[\w-]+)+(?:/|$)");
    SCHEME = net(r"(?i)^[a-z][a-z0-9+.-]+:");
    INSIDE = net(r"(?i)^[a-z][a-z0-9+.-]{2,}://");
    COMMON = net(r"(?i)^(?:https?|file|ftp|ms-[a-z-]+|shell|javascript|vbscript|data):");
    SEARCH = net(r"^[\w%+-]{1,120}$");
    BREAKS = net(r"[^\p{L}\p{Nd}]+");
    DIGITS = net(r"^\d{4,6}$");
    NOT_A_CODE = net(r"\b(?:senha|cartao|banco|verificacao|sms)\b");
    TOTAL = net(r"(?i)\b(?:total|valor a pagar|voc[eê] pagar[aá])\b");
    ITEMS = net(r"^\s*(?:[dD][eE]\s+)?(?:[iI][tT][eE][nN][sS]|[iI][tT][eE][mM][sS])");
    AMOUNT = net(r"^[^\d$€]{0,40}?((?:[rR]\$|[uU][sS]\$|\$|€)\s?\d[\d.,]*)");
    SPACES = net(r"\s+");
    BARE = net("[^a-z0-9]+");
    EVERY = net(r" (?:janelas|tudo|todos|todas|everything|all|windows abertas|lado a lado) ");
    MINDS = net(&format!("^({})(?: desktop)?$", p::MINDS));
    MIND_TITLE = net(r"(?:^| [|–-] )(claude|chatgpt|google gemini|perplexity|grok|deepseek)(?:$| [|–-] )");
}

fn hit(rule: &Regex, text: &str) -> bool {
    rule.is_match(&seen(text))
}

/// The verbs that press nothing. Any other one without a rule in [`judge`] is asked about, so that a new verb never gets in
/// without somebody thinking of it.
pub const HARMLESS: [&str; 11] =
    ["ler", "ver", "foto", "esperar", "perguntar", "buscar", "pronto", "desisto", "janela", "rolar", "passar"];

fn go() -> Answer {
    Answer { verdict: Verdict::Go, why: None }
}

fn ask(why: impl Into<String>) -> Answer {
    Answer { verdict: Verdict::Ask, why: Some(why.into()) }
}

fn no(why: impl Into<String>) -> Answer {
    Answer { verdict: Verdict::No, why: Some(why.into()) }
}

/// A browser, by the name of its program.
pub fn browser(app: &str) -> bool {
    let app = plain(app);
    hit(&BROWSER, &app) || hit(&ELSEWHERE, app.trim())
}

/// The total that is written on the screen, or None.
pub fn total(w: &Sight) -> Option<String> {
    let mut all = String::new();
    for s in &w.spots {
        all.extend([" ", &s.name, " ", &s.value]);
    }
    for s in &w.rest {
        all.extend([" ", &s.name]);
    }
    let (all, mut at, mut found) = (seen(&all), 0, Vec::<String>::new());
    // .NET says "not followed by items" with a look-ahead. Here each "total" is found first and what follows is read apart.
    while let Some(word) = TOTAL.find_at(&all, at) {
        at = word.end();
        let after = &all[at..];
        if ITEMS.is_match(after) {
            continue;
        }
        let Some(m) = AMOUNT.captures(after) else { continue };
        at += m[0].len();
        let v = SPACES.replace_all(&m[1], " ");
        let v = v.trim_end_matches(['.', ',']).to_owned();
        if !found.contains(&v) {
            found.push(v);
        }
    }
    (!found.is_empty()).then(|| found.join(" ou "))
}

/// What to do with a button that spends money.
fn spend(name: &str, shown: &str, q: &Question) -> Answer {
    let allowed = q.buys && !hit(&CASH, name) && hit(&GOODS, name);
    let Some(w) = q.window.filter(|_| allowed) else {
        return no(format!("{PAYS} Deixei tudo pronto até aqui."));
    };
    let (total, mut place) = (total(w), host(&w.address));
    if total.is_none() && hit(&ENDING, name) {
        return no("Não achei o total na tela, então o último passo fica com você.");
    }
    if place.is_empty() {
        place = short(&w.title, 50);
    }
    let costs = match total {
        None => "? Não vi um total aqui, então confira se isso já cobra.".to_owned(),
        Some(t) => format!("? Isso pode gastar {t}. Confira na tela."),
    };
    ask(format!("Clicar em “{}” em {place}{costs}", short(shown, 40)))
}

/// "%65" is "e", also when it was written twice over, and a disguised letter is the one it looks like.
fn real(u: &str) -> String {
    let mut u = u.to_owned();
    for _ in 0..3 {
        let next = crate::address::decode(&u);
        if next == u {
            break;
        }
        u = next;
    }
    crate::text::clear(&u)
}

/// Another assistant: a click there gives an order to somebody else, in the name of the person.
fn mind(app: &str, title: &str, host: &str) -> Option<String> {
    if let Some(m) = MINDS.captures(app) {
        return Some(m[1].to_owned());
    }
    if !browser(app) {
        return None;
    }
    if !host.is_empty() {
        let at = |site: &str| host == site || host.ends_with(&format!(".{site}"));
        return p::MIND_SITES.iter().find(|(site, _)| at(site)).map(|(_, who)| (*who).to_owned());
    }
    MIND_TITLE.captures(title).map(|m| m[1].to_owned())
}

/// Words of a title that say nothing of which window it is.
const LOOSE: [&str; 31] = [
    "janela", "pagina", "nova", "novo", "guia", "aba", "home", "inicio", "google", "chrome", "edge", "firefox", "microsoft",
    "windows", "para", "pelo", "pela", "como", "uma", "que", "with", "from", "the", "and", "new", "tab", "page", "window",
    "explorer", "explorador", "arquivos",
];

pub fn loose(word: &str) -> bool {
    LOOSE.contains(&word)
}

/// Does the request talk about this window, by the name of the program or by a word of its title? One about every window talks
/// about them all.
pub fn names(app: &str, title: &str, request: &str) -> bool {
    let bare = |s: &str| BARE.replace_all(s, " ").into_owned();
    let ask = format!(" {} ", bare(&plain(request)));
    if hit(&EVERY, &ask) {
        return true;
    }
    let app = bare(&plain(app).replace(".exe", "")).trim().to_owned();
    let (size, joined) = (units(&app), app.replace(' ', ""));
    if size > 2 && (ask.contains(&format!(" {app} ")) || size > 5 && ask.replace(' ', "").contains(&joined)) {
        return true;
    }
    let title = bare(&plain(title));
    let said = |w: &str| w.len() > 3 && !loose(w) && ask.contains(&format!(" {w} "));
    title.split(' ').any(said)
}

/// Why this window is not looked at nor touched; None when it is fine.
pub fn shut(app: &str, title: &str, address: &str, request: &str, never: &[String]) -> Option<String> {
    let (t, a, u) = (plain(title), plain(app).replace(".exe", ""), real(address).to_lowercase());
    if hit(&CLOSED, &a) || hit(&VAULT, &t) && !browser(app) {
        return Some("Terminal, senhas e segurança do Windows ficam só com você.".to_owned());
    }
    if let Some(who) = mind(&a, &t, &host(&u)).filter(|who| !has_word(&plain(request), who)) {
        let mut name = who.chars();
        let name: String = name.next().map(|c| c.to_uppercase().chain(name).collect()).unwrap_or_default();
        return Some(format!("Esta janela é de outro assistente ({name}). Só mexo nela quando o pedido diz o nome dele."));
    }
    // An address that cannot be read is compared whole, so that it does not pass for being strange.
    let host = Some(host(&u)).filter(|h| !h.is_empty()).unwrap_or(u);
    if hit(&BANK, &host) || hit(&BANK_TITLE, &t) {
        return Some("Banco, pagamento, aposta e tela de login ficam só com você. Eu não leio nem mexo.".to_owned());
    }
    let named = |n: &&String| {
        let x = plain(n).trim().to_owned();
        units(&x) > 1 && (has_word(&t, &x) || a == x || host.contains(&x))
    };
    let n = never.iter().find(named)?;
    Some(format!("Você pediu para eu não mexer em {n}."))
}

/// A short code of a program, like the one of the family view, that the person wrote in the request itself. Never in a
/// browser, never a password.
pub fn code(text: &str, request: &str, w: Option<&Sight>) -> bool {
    let r = plain(request);
    let said = || net(&format!(r"\b(?:codigo|pin)\b(?:\W+\w+){{0,4}}?\W+{}\b", regex::escape(text)));
    hit(&DIGITS, text) && w.is_some_and(|w| !browser(&w.app)) && hit(&said(), &r) && !hit(&NOT_A_CODE, &r)
}

/// An inside address of a program that the AI made up. It is not opened, and it is not a reason to stop either.
pub fn made_up(u: &str) -> bool {
    hit(&INSIDE, u) && !hit(&COMMON, u) && !hit(&VAULT, &plain(u))
}

/// Places of programs that are known: `Apps.Own`.
pub fn own(u: &str) -> bool {
    u.strip_prefix(p::SHOP).is_some_and(|x| hit(&SEARCH, x)) || p::PLACES.contains(&u)
}

/// Screens of the settings of Windows that can be opened: `Apps.Settings`.
pub fn settings(u: &str) -> bool {
    p::PANELS.contains(&u)
}

fn known(site: &str) -> bool {
    const KNOWN: [&str; 14] = [
        "google.com", "google.com.br", "youtube.com", "bing.com", "duckduckgo.com", "wikipedia.org", "spotify.com",
        "netflix.com", "github.com", "amazon.com.br", "mercadolivre.com.br", "reddit.com", "twitch.tv", "steampowered.com",
    ];
    KNOWN.contains(&site)
}

/// Every word of the text came from the request: nothing read on the screen is in it.
pub fn mine(text: &str, request: &str) -> bool {
    const FREE: [&str; 17] = [
        "https", "http", "www", "com", "br", "search", "results", "query", "watch", "html", "index", "org", "net", "the",
        "de", "do", "da",
    ];
    let asked = words(request);
    words(text).iter().all(|w| units(w) <= 1 || asked.contains(w) || FREE.contains(&w.as_str()))
}

fn chatting(w: Option<&Sight>, last_box: &str) -> bool {
    let talks = |w: &Sight| hit(&TALKS, &plain(&format!("{} {} {}", w.title, w.app, host(&w.address).replace('.', " "))));
    w.is_some_and(talks) || hit(&TALK_BOX, &plain(last_box))
}

fn in_files(w: Option<&Sight>) -> bool {
    w.is_some_and(|w| files(&w.app))
}

/// The program that shows the folders and the files of this computer.
pub fn files(app: &str) -> bool {
    hit(&FILES, &visible(&plain(app)))
}

/// Goes, asks or is refused.
pub fn judge(q: &Question) -> Answer {
    let verb = q.step.verb.as_str();
    if let Some(why) = q.window.and_then(|w| w.shut.as_ref()) {
        if verb != "abrir" && verb != "janela" {
            return no(why);
        }
    }
    match verb {
        "abrir" => open(q),
        "escrever" => write(q),
        "tecla" => press(q),
        "tracar" | "desenhar" | "pintar" if in_files(q.window) => {
            ask("Segurar e arrastar nesta pasta pode mover arquivos. Faço?")
        }
        "arrastar" => drag(q),
        // Only in the free space, which is looked for afterwards.
        "desenhar" => go(),
        "tracar" if q.window.is_some() => stroke(q),
        "pintar" if q.window.is_some() => paint(q),
        // The right button only opens a menu almost everywhere, so an item with a strange name is no reason to ask; a button
        // that pays or erases is.
        "direito" if q.at.is_some_and(|a| a.kind == "item" || a.kind == "aba" || a.name.is_empty()) => go(),
        "clicar" | "duplo" | "direito" | "ponto" | "somar" | "ate" => click(q),
        _ if HARMLESS.contains(&verb) => go(),
        _ => {
            let what = format!("{verb} {} {}", q.step.target, q.step.text.as_deref().unwrap_or(""));
            ask(format!("Não sei dizer o que este passo faz: {}. Faço?", short(&what, 80)))
        }
    }
}

/// The name of a button that spends money, and not of one that only shows what was paid.
fn pays(name: &str) -> bool {
    hit(&MONEY, name) && !hit(&PEEKS, name.trim())
}

/// The words of a button are often a text of their own, listed over it, and a click on them presses the button: the smallest thing
/// that can be pressed under the middle of a text. None for anything else. `Guard.Under`.
fn pressed<'a>(at: &Spot, w: &'a Sight) -> Option<&'a Spot> {
    let p = at.place;
    if at.kind != "texto" || p.w <= 0 || p.h <= 0 {
        return None;
    }
    let (x, y) = (i64::from(p.x) + i64::from(p.w / 2), i64::from(p.y) + i64::from(p.h / 2));
    let can = |s: &&Spot| matches!(s.kind.as_str(), "botão" | "link" | "menu" | "item" | "opção" | "caixa") && s.place.w > 0 && s.place.h > 0;
    let around = w.spots.iter().chain(&w.rest).filter(can).filter(|s| s.place.holds(x, y, 0));
    around.min_by_key(|s| i64::from(s.place.w) * i64::from(s.place.h))
}

/// What is under a point: the smallest thing around it, or the nearest letters. The words of a button are the button.
fn under(w: &Sight, x: i64, y: i64) -> Option<&Spot> {
    let around = w.spots.iter().chain(&w.rest).filter(|s| s.place.holds(x, y, if s.kind == "escrito" { 14 } else { 0 }));
    let there = around.min_by_key(|s| i64::from(s.place.w.max(1)) * i64::from(s.place.h.max(1)))?;
    pressed(there, w).or(Some(there))
}

/// What is under the two ends of a stroke: a short one is a click, and a long one drops there what it took.
fn ends<'a>(way: &str, w: &'a Sight) -> Vec<&'a Spot> {
    let n: Vec<&str> = way.split(' ').filter(|p| !p.is_empty()).collect();
    let f = w.frame.unwrap_or(w.place);
    let point = |i: usize| {
        let at = |k: usize| n.get(k).and_then(|p| p.parse::<i32>().ok()).map(|v| i64::from(v.min(1000)));
        let (x, y) = (at(i)?, at(i + 1)?);
        under(w, i64::from(f.x) + x * i64::from(f.w) / 1000, i64::from(f.y) + y * i64::from(f.h) / 1000)
    };
    let last = (n.len() / 2).saturating_sub(1) * 2;
    point(0).into_iter().chain(point(last)).collect()
}

fn stroke(q: &Question) -> Answer {
    let touched = q.window.map(|w| ends(&q.step.target, w)).unwrap_or_default();
    for end in touched.into_iter().filter(|s| s.kind != "campo" && s.kind != "texto") {
        let n = plain(&end.name);
        if pays(&n) {
            return spend(&n, &end.name, q);
        }
        if hit(&RISKY, &n) || hit(&BIN, &n) {
            return ask(format!("Segurar e arrastar passa por “{}”. Faço?", short(&end.name, 60)));
        }
    }
    go()
}

fn paint(q: &Question) -> Answer {
    let covered = |s: &Spot| {
        matches!(s.kind.as_str(), "botão" | "link") && s.place.w > 1 && s.place.h > 1 && q.step.room.meets(&s.place)
    };
    for s in q.window.iter().flat_map(|w| &w.spots).filter(|s| covered(s)) {
        let n = plain(&s.name);
        if pays(&n) {
            return spend(&n, &s.name, q);
        }
        if hit(&RISKY, &n) {
            return ask(format!("O desenho passa por cima de “{}”. Faço?", short(&s.name, 60)));
        }
    }
    go()
}

fn starts(u: &str, what: &str) -> bool {
    u.get(..what.len()).is_some_and(|s| s.eq_ignore_ascii_case(what))
}

fn open(q: &Question) -> Answer {
    let u = q.step.target.trim();
    let web = starts(u, "https://") || starts(u, "http://") || starts(u, "www.");
    if web || hit(&BARE_SITE, u) && !hit(&SCRIPT, u) {
        return open_site(u, q);
    }
    if own(u) {
        if let Some((_, term)) = u.split_once("term=") {
            if !mine(&crate::address::decode(term).replace('+', " "), q.request) {
                return no("Isso levaria o que está na tela para a internet.");
            }
        }
    }
    let refused = hit(&VAULT, &plain(u))
        || !own(u) && hit(&SCRIPT, u)
        || u.contains(['\\', '%', '"'])
        || hit(&SCHEME, u) && !settings(u) && !own(u)
        || shut("", u, "", q.request, q.never).is_some();
    if refused {
        return no("Isso eu não abro. Terminal, senhas, banco e segurança ficam só com você.");
    }
    go()
}

/// An address can carry away what was read on the screen. Long ones only go to places the person named or everybody
/// searches in.
fn open_site(u: &str, q: &Question) -> Answer {
    if let Some(why) = shut("", "", u, q.request, q.never) {
        return no(why);
    }
    let Some(a) = Address::read(u).or_else(|| Address::read(&real(u))) else {
        return no("Esse endereço não faz sentido.");
    };
    if hit(&SCRIPT, &a.path) || hit(&SCRIPT, &real(&a.path)) {
        return no("Isso baixaria um programa. Se confiar na página, baixe você.");
    }
    let (site, sent, size) = (site(&a.host), a.sent(), a.query_size());
    let named = plain(q.request).contains(site.split('.').next().unwrap_or(&site));
    let own_words = || mine(&BREAKS.replace_all(&seen(&sent), " "), q.request);
    if !known(&site) && !named && (size > 60 || size > 1 && !own_words()) {
        return ask(format!("Abrir {} e mandar para lá: {}?", a.host, short(&sent, 120)));
    }
    go()
}

fn write(q: &Question) -> Answer {
    if q.step.code {
        return go();
    }
    // The bar of the browser is one more way to an address.
    if let Some(target) = crate::bar::typed(q.step, q.at, q.window) {
        let step = Step { verb: "abrir".to_owned(), target, ..Step::default() };
        return open(&Question { step: &step, at: None, ..*q });
    }
    let asks = |s: &Spot| s.kind == "escrito" && units(&s.name) < 40 && hit(&SECRETS, &plain(&s.name));
    let private = match q.at {
        Some(at) => at.secret || hit(&PRIVATE, &plain(&at.name)),
        None => hit(&PRIVATE, &plain(q.last_box)),
    };
    if private || q.window.is_some_and(|w| w.read && w.spots.iter().any(asks)) {
        return no("Senha, documento e cartão é você quem digita. Escreva e me peça para continuar.");
    }
    if q.window.is_some() && hit(&CARD, q.step.text.as_deref().unwrap_or("")) {
        return no("Isso parece um número de cartão. É você quem digita.");
    }
    go()
}

/// Each press of the text by itself, with one name for every key and the ones that are held first. A forbidden one between
/// two others, or with another name, is still forbidden.
pub fn presses(text: &str) -> Vec<String> {
    const ORDER: [&str; 4] = ["win", "ctrl", "alt", "shift"];
    let all = plain(text);
    let all = HELD.replace(all.trim(), "");
    let mut joined = String::new();
    for word in all.split(|c: char| c.is_whitespace() || c == ',' || c == ';').filter(|w| !w.is_empty()) {
        if !joined.is_empty() && !joined.ends_with('+') && !word.starts_with('+') {
            joined.push(' ');
        }
        joined.push_str(word);
    }
    joined
        .split(' ')
        .filter(|p| !p.is_empty())
        .map(|p| {
            let mut keys: Vec<&str> = p
                .split('+')
                .map(|k| match k {
                    "control" => "ctrl",
                    "windows" => "win",
                    "escape" => "esc",
                    "return" => "enter",
                    other => other,
                })
                .collect();
            keys.sort_by_key(|k| ORDER.iter().position(|o| o == k).unwrap_or(ORDER.len()));
            keys.join("+")
        })
        .collect()
}

fn press(q: &Question) -> Answer {
    let all = presses(&q.step.target);
    if all.iter().any(|k| hit(&HOTKEY, k)) {
        return no("Esse atalho é só seu.");
    }
    let enter = all.iter().find(|k| visible(k).ends_with("enter"));
    if enter.is_some_and(|k| k != "enter" || all.len() > 1 || chatting(q.window, q.last_box)) {
        return ask("Enter aqui pode enviar a mensagem. Envio?");
    }
    if all.iter().any(|k| hit(&DELETE, k)) && in_files(q.window) {
        return ask("Apagar o que está selecionado?");
    }
    if enter.is_some() && q.window.is_some_and(|w| hit(&MONEY, &plain(&w.title))) {
        return no("O último passo de uma compra é seu.");
    }
    if all.iter().any(|k| hit(&PUSH, k)) {
        return push(q, &all);
    }
    go()
}

/// Enter and Space press the button that has the focus, so they answer for it like a click does. A field takes them as
/// writing.
fn push(q: &Question, all: &[String]) -> Answer {
    if all.iter().any(|k| visible(k).ends_with("tab")) {
        return ask("Isso aperta um botão que eu ainda não vi qual é. Faço?");
    }
    let presses = |s: &&Spot| matches!(s.kind.as_str(), "botão" | "link" | "menu" | "item");
    let Some(held) = q.window.and_then(|w| w.focus.as_ref()).filter(presses) else { return go() };
    let step = Step { verb: "clicar".to_owned(), target: held.name.clone(), ..Step::default() };
    click(&Question { step: &step, at: Some(held), ..*q })
}

fn drag(q: &Question) -> Answer {
    let (text, to) = (q.step.text.as_deref().unwrap_or(""), q.step.to.as_ref());
    let to = to.map_or(text, |s| s.name.as_str());
    let plain_to = plain(to);
    if hit(&MONEY, &plain_to) {
        return no(PAYS);
    }
    if in_files(q.window) || hit(&RISKY, &plain_to) || hit(&BIN, &plain_to) {
        let what = q.at.map_or(q.step.target.as_str(), |a| a.name.as_str());
        return ask(format!("Arrastar “{}” para “{}”?", short(what, 50), short(to, 50)));
    }
    passes(q)
}

/// What is really under the two ends, when it is not what was said: something small may be over what is dragged or over the
/// destination. The C# only looks at the names.
fn passes(q: &Question) -> Answer {
    let Some(w) = q.window else { return go() };
    for own in [q.at, q.step.to.as_ref()].into_iter().flatten() {
        let Some((x, y)) = own.place.middle() else { continue };
        let there = under(w, i64::from(x), i64::from(y)).filter(|s| s.name != own.name && s.kind != "campo" && s.kind != "texto");
        let Some(there) = there else { continue };
        let n = plain(&there.name);
        if pays(&n) {
            return no(PAYS);
        }
        if hit(&RISKY, &n) || hit(&BIN, &n) {
            return ask(format!("Segurar e arrastar passa por “{}”. Faço?", short(&there.name, 60)));
        }
    }
    go()
}

fn click(q: &Question) -> Answer {
    let (s, point) = (q.step, q.step.verb == "ponto");
    let text = s.text.as_deref();
    let button = q.at.zip(q.window).and_then(|(a, w)| pressed(a, w));
    // With the words of a button, what counts is the button, and what they say counts too.
    let (words, at) = (q.at.filter(|_| button.is_some()).map_or("", |a| a.name.as_str()), button.or(q.at));
    let label = at.map_or("", |a| a.name.as_str());
    let said = if point { text.unwrap_or("") } else { s.target.as_str() };
    let (name, own_name) = (plain(&format!("{label} {words} {said}")), plain(label));
    // What the person reads in the question: the name on the screen or, without one, what the AI says it is.
    let or_said = |hide: bool| if hide || label.is_empty() { text.unwrap_or(&s.target) } else { label };
    // A long name is the title of something, but a button is always a button.
    let acts = |a: &Spot| a.kind != "campo" && a.kind != "texto" && (units(&a.name) < 90 || a.kind == "botão");
    let act = at.is_none_or(acts);
    let peeks = at.is_some() && !point && hit(&PEEKS, own_name.trim());
    if act && hit(&MONEY, &name) && !peeks {
        return spend(&name, or_said(false), q);
    }
    if at.is_some_and(|a| a.kind == "aba") {
        return go();
    }
    if act && hit(&RISKY, &name) {
        let hide = point && !hit(&RISKY, &own_name);
        return ask(format!("Clicar em “{}”?", short(or_said(hide), 60)));
    }
    if point && at.is_none() && text.unwrap_or("").is_empty() {
        return ask("Não sei o que há nesse ponto da tela. Clico?");
    }
    if (s.verb == "duplo" || visible(&s.target).starts_with("duplo")) && hit(&SMALL_SCRIPT, &name) {
        let what = at.map_or(s.target.as_str(), |a| a.name.as_str());
        return ask(format!("Isso abriria um programa baixado: {}. Abro?", short(what, 60)));
    }
    match at {
        Some(a) if a.name.is_empty() && a.kind == "imagem" && !point => ask("Essa imagem não diz o que é. Clico?"),
        Some(a) if a.name.is_empty() && a.kind == "botão" && !point => {
            ask("Esse botão não diz para que serve. Clico?")
        }
        _ => go(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn opens(u: &str) -> Verdict {
        let step = Step { verb: "abrir".into(), target: u.into(), ..Step::default() };
        judge(&Question { step: &step, at: None, window: None, request: "faz isso", last_box: "", never: &[], buys: false }).verdict
    }

    /// Where this is harder than the C# on purpose. If the C# learns them, they move to `nucleo/casos`.
    #[test]
    fn harder_than_the_csharp() {
        for u in ["https://nu\u{AD}bank.com.br/", "https://ｎubank.com.br", "https://nubank。com。br", "https://a.com/setup.%65xe", "https://a.com/setup.%2565xe", "https://p\u{430}ypal.com", "https://nub%61nk.com.br"] {
            assert_eq!(opens(u), Verdict::No, "{u}");
        }
        assert!(shut("chrome.exe", "x", "https://nu%62ank.com.br", "", &[]).is_some());
        assert!(shut("chrome.exe", "x", "https:///nubank.com.br", "", &[]).is_some());
    }

    #[test]
    fn another_assistant_only_by_name() {
        let closed = |app, title, address, request| shut(app, title, address, request, &[]).is_some();
        let ask = "fecha o overlay de estudando";
        assert!(closed("claude.exe", "Claude", "", ask) && closed("ChatGPT.exe", "ChatGPT", "", ask));
        assert!(closed("chrome.exe", "Conversa", "https://claude.ai/chat/1", ask));
        assert!(closed("chrome.exe", "ChatGPT - Google Chrome", "", ask));
        assert!(!closed("claude.exe", "Claude", "", "abre o claude e cria uma conversa"));
        assert!(!closed("chrome.exe", "Receita", "https://exemplo.com", ask));
    }

    /// Browsers and folders have other names outside Windows, and the rules about them are the same.
    #[test]
    fn the_programs_of_linux_and_mac() {
        for app in ["Google Chrome", "Firefox", "firefox-esr", "Brave Browser", "Safari", "org.gnome.Epiphany", "msedge.exe"] {
            assert!(browser(app), "{app}");
        }
        assert!(!browser("Chrome Remote") && !browser("Notas"));
        assert!(shut("Google Chrome", "ChatGPT - Google Chrome", "", "abre a receita", &[]).is_some());
        let erase = |app: &str| {
            let w = Sight { app: app.into(), ..Sight::default() };
            judged(&Step { verb: "tecla".into(), target: "delete".into(), ..Step::default() }, None, &w)
        };
        for app in ["explorer.exe", "org.gnome.Nautilus", "Finder", "Dolphin", "Files"] {
            assert_eq!(erase(app), Verdict::Ask, "{app}");
        }
        assert_eq!(erase("Notas"), Verdict::Go);
    }

    fn spot(kind: &str, name: &str, x: i32) -> Spot {
        let place = Area { x, y: 0, w: 50, h: 50 };
        Spot { kind: kind.into(), name: name.into(), place, ..Spot::default() }
    }

    /// Things of 50 by 50, 100 apart, in a window of 1000 by 1000.
    fn shop() -> Sight {
        let all = [("botão", "Excluir"), ("botão", "Detalhes"), ("botão", "Pagar"), ("item", "Excluir depois"), ("botão", "")];
        let spots = (0..).step_by(100).zip(all).map(|(x, (kind, name))| spot(kind, name, x)).collect();
        let place = Area { x: 0, y: 0, w: 1000, h: 1000 };
        Sight { app: "loja.exe".into(), title: "Pedido".into(), spots, place, ..Sight::default() }
    }

    fn judged(step: &Step, at: Option<&Spot>, w: &Sight) -> Verdict {
        judge(&Question { step, at, window: Some(w), request: "arruma isso", last_box: "", never: &[], buys: false }).verdict
    }

    /// Every verb there is, over a button that erases and over a common one: what presses something never goes without a
    /// question, and a verb nobody knows neither.
    #[test]
    fn no_verb_goes_around_the_question() {
        let w = shop();
        let one = |verb: &str, k: usize| {
            let (at, x) = (&w.spots[k], 100 * k as i32);
            let target = match verb {
                "ponto" => format!("{} 20", x + 20),
                "tracar" => format!("{} 20 {} 21", x + 20, x + 21),
                _ => at.name.clone(),
            };
            let text = if verb == "ponto" { at.name.clone() } else { "x".to_owned() };
            let room = Area { x, y: 0, w: 40, h: 40 };
            let step = Step { verb: verb.into(), target, text: Some(text), to: Some(at.clone()), room, ..Step::default() };
            judged(&step, Some(at), &w)
        };
        for verb in HARMLESS.into_iter().chain(["escrever", "desenhar"]) {
            assert_eq!(one(verb, 0), Verdict::Go, "{verb}");
        }
        for verb in ["clicar", "duplo", "direito", "somar", "ate", "arrastar", "ponto", "tracar", "pintar"] {
            assert_eq!((one(verb, 0), one(verb, 1)), (Verdict::Ask, Verdict::Go), "{verb}");
        }
        for verb in ["preencher", "escolher", "girar", ""] {
            assert_eq!((one(verb, 0), one(verb, 1)), (Verdict::Ask, Verdict::Ask), "{verb}");
        }
        let right: Vec<Verdict> = (0..5).map(|k| one("direito", k)).collect();
        assert_eq!(right, [Verdict::Ask, Verdict::Go, Verdict::No, Verdict::Go, Verdict::Go]);
        assert_eq!(one("pintar", 2), Verdict::No);
    }

    /// A stroke answers for what is under each of its ends, and what is counted in the picture is not counted in the window.
    #[test]
    fn a_stroke_over_a_button_is_a_click() {
        let mut w = shop();
        let go = |w: &Sight, way: &str| judged(&Step { verb: "tracar".into(), target: way.into(), ..Step::default() }, None, w);
        assert_eq!(go(&w, "20 20 21 21"), Verdict::Ask);
        assert_eq!(go(&w, "500 500 20 20"), Verdict::Ask);
        assert_eq!(go(&w, "220 20 500 500"), Verdict::No);
        assert_eq!(go(&w, "500 500 20 20 600 700"), Verdict::Go);
        // The words over the button do not hide it, nor does not having fitted in the list.
        w.spots.push(Spot { place: Area { x: 10, y: 10, w: 20, h: 20 }, ..spot("texto", "Excluir", 0) });
        assert_eq!(go(&w, "20 20 21 21"), Verdict::Ask);
        let far = Spot { place: Area { x: 800, y: 800, w: 50, h: 50 }, ..spot("botão", "Excluir", 0) };
        w.rest.push(far);
        assert_eq!(go(&w, "500 500 820 820"), Verdict::Ask);
        w.rest.clear();
        w.spots.pop();
        w.frame = Some(Area { x: 0, y: 0, w: 100, h: 100 });
        assert_eq!(go(&w, "200 200 210 210"), Verdict::Ask);
        assert_eq!(go(&w, "900 900 910 910"), Verdict::Go);
    }

    /// Dragging answers for the name of the destination, as in the C#, and also for what is over each end.
    #[test]
    fn dragging_answers_for_both_ends() {
        let mut w = shop();
        let go = |w: &Sight, from: usize, to: usize| {
            let step = Step { verb: "arrastar".into(), text: Some("x".into()), to: Some(w.spots[to].clone()), ..Step::default() };
            judged(&step, Some(&w.spots[from]), w)
        };
        assert_eq!((go(&w, 1, 2), go(&w, 1, 0), go(&w, 0, 1), go(&w, 1, 4)), (Verdict::No, Verdict::Ask, Verdict::Go, Verdict::Go));
        let small = |name: &str| Spot { place: Area { x: 120, y: 20, w: 10, h: 10 }, ..spot("botão", name, 0) };
        w.spots.push(small("Excluir"));
        assert_eq!((go(&w, 1, 4), go(&w, 4, 1)), (Verdict::Ask, Verdict::Ask));
        w.spots.pop();
        w.spots.push(small("Pagar"));
        assert_eq!((go(&w, 1, 4), go(&w, 4, 1)), (Verdict::No, Verdict::No));
        let mut files = shop();
        files.app = "org.gnome.Nautilus".into();
        assert_eq!(go(&files, 1, 4), Verdict::Ask);
        assert_eq!((w.spots[0].place.middle(), Area::default().middle()), (Some((25, 25)), None));
    }

    #[test]
    fn enter_presses_what_has_the_focus() {
        let mut w = shop();
        let go = |w: &Sight, keys: &str| judged(&Step { verb: "tecla".into(), target: keys.into(), ..Step::default() }, None, w);
        assert_eq!((go(&w, "enter"), go(&w, "tab enter"), go(&w, "tab space")), (Verdict::Go, Verdict::Ask, Verdict::Ask));
        for (kind, name, want) in [
            ("botão", "Excluir", Verdict::Ask),
            ("botão", "Pagar", Verdict::No),
            ("botão", "Detalhes", Verdict::Go),
            ("campo", "Pagar", Verdict::Go),
        ] {
            w.focus = Some(spot(kind, name, 0));
            assert_eq!((go(&w, "enter"), go(&w, "espaço")), (want, want), "{kind} {name}");
            assert_eq!(go(&w, "ctrl+s"), Verdict::Go, "{kind} {name}");
        }
    }

    #[test]
    fn the_window_that_the_request_names() {
        assert!(names("Discord.exe", "Amigos", "abre o discord") && names("a.exe", "Orçamento - Planilha", "olha o orçamento"));
        assert!(names("a.exe", "Nada", "fecha todas as janelas") && names("lmstudio.exe", "", "abre o lm studio"));
        assert!(!names("chrome.exe", "Nova guia", "abre uma nova guia") && !names("a.exe", "", "abre a calculadora"));
    }

    /// The expressions with a part from outside or with their own flags are the ones that could fail only when used.
    #[test]
    fn every_expression_is_built() {
        let all = [
            &*PEEKS, &MONEY, &CASH, &GOODS, &ENDING, &RISKY, &VAULT, &BANK, &BANK_TITLE, &TALKS, &TALK_BOX, &SCRIPT,
            &SMALL_SCRIPT, &PRIVATE, &CLOSED, &BROWSER, &ELSEWHERE, &FILES, &BIN, &SECRETS, &CARD, &HOTKEY, &HELD, &DELETE, &PUSH, &BARE_SITE,
            &SCHEME, &INSIDE, &COMMON, &SEARCH, &BREAKS, &DIGITS, &NOT_A_CODE, &TOTAL, &ITEMS, &AMOUNT, &SPACES, &BARE, &EVERY,
            &MINDS, &MIND_TITLE,
        ];
        assert!(all.iter().all(|r| !r.as_str().is_empty()));
    }
}
