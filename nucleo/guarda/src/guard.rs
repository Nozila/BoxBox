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
}

/// One look at the window in front.
#[derive(Debug, Clone, Default)]
pub struct Sight {
    pub app: String,
    pub title: String,
    pub address: String,
    /// Why it is not looked at, from [`shut`].
    pub shut: Option<String>,
    /// The window describes nothing, and its letters were read from the picture.
    pub read: bool,
    pub spots: Vec<Spot>,
    /// What did not fit in the list.
    pub rest: Vec<Spot>,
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
    BIN = net(r"\b(?:lixeira|recycle bin|trash|lixo)\b");
    SECRETS = net(r"\b(?:senha|password|cvv|cvc|numero do cartao|card number)\b");
    CARD = net(r"(?:\d[ .-]?){13,19}");
    HOTKEY = net(r"^win\+(?:.*\+)?[rxl](?:\+|$)|ctrl\+alt\+del|^ctrl\+shift\+esc$");
    HELD = net(r"\s+\d{1,2}\s?s$");
    DELETE = net(r"(?:^|\+)(?:delete|del)$");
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
    MINDS = net(&format!("^({})(?: desktop)?$", p::MINDS));
    MIND_TITLE = net(r"(?:^| [|–-] )(claude|chatgpt|google gemini|perplexity|grok|deepseek)(?:$| [|–-] )");
}

fn hit(rule: &Regex, text: &str) -> bool {
    rule.is_match(&seen(text))
}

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
    hit(&BROWSER, &plain(app))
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

/// Why this window is not looked at nor touched; None when it is fine.
pub fn shut(app: &str, title: &str, address: &str, request: &str, never: &[String]) -> Option<String> {
    let (t, a, u) = (plain(title), plain(app).replace(".exe", ""), real(address).to_lowercase());
    if hit(&CLOSED, &a) || hit(&VAULT, &t) && !browser(app) {
        return Some("Terminal, senhas e segurança do Windows ficam só com você.".to_owned());
    }
    if let Some(who) = mind(&a, &t, &host(&u)).filter(|who| !has_word(&plain(request), who)) {
        return Some(format!("Esta janela é de outro assistente ({who}). Só mexo nela quando o pedido diz o nome dele."));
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
    w.is_some_and(|w| visible(&plain(&w.app)).starts_with("explorer"))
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
        "tracar" | "desenhar" if in_files(q.window) => {
            ask("Segurar e arrastar nesta pasta pode mover arquivos. Faço?")
        }
        "arrastar" => drag(q),
        "clicar" | "duplo" | "ponto" | "somar" | "ate" => click(q),
        _ => go(),
    }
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
fn presses(text: &str) -> Vec<String> {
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
    go()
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
    go()
}

fn click(q: &Question) -> Answer {
    let (s, point) = (q.step, q.step.verb == "ponto");
    let text = s.text.as_deref();
    let label = q.at.map_or("", |a| a.name.as_str());
    let said = if point { text.unwrap_or("") } else { s.target.as_str() };
    let (name, own_name) = (plain(&format!("{label} {said}")), plain(label));
    // What the person reads in the question: the name on the screen or, without one, what the AI says it is.
    let or_said = |hide: bool| if hide || label.is_empty() { text.unwrap_or(&s.target) } else { label };
    // A long name is the title of something, but a button is always a button.
    let acts = |a: &Spot| a.kind != "campo" && a.kind != "texto" && (units(&a.name) < 90 || a.kind == "botão");
    let act = q.at.is_none_or(acts);
    let peeks = q.at.is_some() && !point && hit(&PEEKS, own_name.trim());
    if act && hit(&MONEY, &name) && !peeks {
        return spend(&name, or_said(false), q);
    }
    if q.at.is_some_and(|a| a.kind == "aba") {
        return go();
    }
    if act && hit(&RISKY, &name) {
        let hide = point && !hit(&RISKY, &own_name);
        return ask(format!("Clicar em “{}”?", short(or_said(hide), 60)));
    }
    if point && q.at.is_none() && text.unwrap_or("").is_empty() {
        return ask("Não sei o que há nesse ponto da tela. Clico?");
    }
    if (s.verb == "duplo" || visible(&s.target).starts_with("duplo")) && hit(&SMALL_SCRIPT, &name) {
        let what = q.at.map_or(s.target.as_str(), |a| a.name.as_str());
        return ask(format!("Isso abriria um programa baixado: {}. Abro?", short(what, 60)));
    }
    match q.at {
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

    /// The expressions with a part from outside or with their own flags are the ones that could fail only when used.
    #[test]
    fn every_expression_is_built() {
        let all = [
            &*PEEKS, &MONEY, &CASH, &GOODS, &ENDING, &RISKY, &VAULT, &BANK, &BANK_TITLE, &TALKS, &TALK_BOX, &SCRIPT,
            &SMALL_SCRIPT, &PRIVATE, &CLOSED, &BROWSER, &BIN, &SECRETS, &CARD, &HOTKEY, &HELD, &DELETE, &BARE_SITE, &SCHEME,
            &INSIDE, &COMMON, &SEARCH, &BREAKS, &DIGITS, &NOT_A_CODE, &TOTAL, &ITEMS, &AMOUNT, &SPACES, &MINDS, &MIND_TITLE,
        ];
        assert!(all.iter().all(|r| !r.as_str().is_empty()));
    }
}
