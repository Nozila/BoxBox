//! The shortest way to a place: an address that is already the result, a screen of Windows that opens by its name, and how each site
//! looks for something, learned from the address it went to. Direct of src/Direct.cs.
use crate::apps;
use crate::json::{quoted, Json};
use crate::rx::{escape, group, rx, Rx};
use crate::steps::Line;
use crate::strokes;
use boxbox_guarda::address::{decode, host, site as whole_site, Address};
use boxbox_guarda::bar::{self, is_bar};
use boxbox_guarda::guard::{browser, shut, Sight, Spot};
use boxbox_guarda::text::{plain, short, units, words};

/// Where the bar of the browser would go with this text.
pub fn goes(text: &str) -> Option<String> {
    match bar::goes(text) {
        bar::Goes::To(to) => Some(to),
        bar::Goes::Search(q) => apps::site("google", Some(&q)),
        bar::Goes::Nowhere => None,
    }
}

/// Writing in the bar of the browser would take the page of the person away: the same place opens in a tab of its own, in one step
/// and by the rules that every address goes through. None when it is not that.
pub fn tab(s: &Line, at: Option<&Spot>, w: &Sight, last: Option<&Line>, request: &str) -> Option<String> {
    if s.verb != "escrever" || w.shut.is_some() || !browser(&w.app) || bar::spoken(request) {
        return None;
    }
    let called = |l: &Line| l.verb == "tecla" && rx!(r"(?i)^(?:ctrl\+l|alt\+d|f6)$").hit(&l.target);
    let blind = at.is_none() && s.target.is_empty() && last.is_some_and(called);
    if !blind && !at.is_some_and(|at| is_bar(at, w)) {
        return None;
    }
    goes(s.text.as_deref().unwrap_or(""))
}

/// The bar, when what is going to be written with no field named falls in it: a key put the cursor there, or a click did. The number
/// is its place in the list; without one the window does not show it, and what is written is judged as an address all the same. None
/// when it goes somewhere else. `Direct.Aimed`.
pub fn aimed(s: &Line, w: &Sight, done: &[Line]) -> Option<(Option<usize>, Spot)> {
    if s.verb != "escrever" || !s.target.is_empty() || s.id.is_some() || !browser(&w.app) {
        return None;
    }
    // These leave the cursor where it was.
    let stays = |l: &&Line| match l.verb.as_str() {
        "escrever" => l.target.is_empty() && l.id.is_none(),
        "tecla" => rx!(r"^(?:(?:ctrl\+a|backspace|delete|del|home|end|shift\+home|shift\+end)(?:\s+|$))+$").hit(plain(&l.target).trim()),
        _ => false,
    };
    let last = done.iter().rev().find(|l| !stays(l))?;
    let bar = w.spots.iter().position(|x| is_bar(x, w)).map(|i| (Some(i), w.spots[i].clone()));
    match last.verb.as_str() {
        "tecla" => {
            let presses = strokes::parse(&rx!(r"\s*\+\s*").swap(&strokes::bare(&last.target), "+"))?;
            let mut names: Vec<&str> = presses.last()?.iter().map(|k| k.name.as_str()).collect();
            names.sort_by_key(|n| ["ctrl", "win", "alt", "shift"].iter().position(|h| h == n).unwrap_or(4));
            // The key of the Mac is the one with the name of Windows.
            let there = rx!(r"^(?:(?:ctrl|win)\+(?:shift\+)?[lektn]|alt\+d|f6)$").hit(&names.join("+"));
            there.then(|| bar.unwrap_or_else(|| (None, Spot { kind: "campo".to_owned(), name: "Barra de endereço".to_owned(), ..Spot::default() })))
        }
        "clicar" | "duplo" => bar.filter(|(_, x)| short(&x.name, 120).trim_end_matches('…') == last.target),
        _ => None,
    }
}

/// Things that have a screen of their own in Windows and a name that means nothing else.
const OWN: [&str; 16] = [
    "bluetooth", "wifi", "wi-fi", "wi fi", "papel de parede", "luz noturna", "night light", "nao perturbe", "nao incomodar", "modo aviao",
    "barra de tarefas", "tela de bloqueio", "windows update", "area de transferencia", "aplicativos padrao", "programas padrao",
];
const TURNS: &str = "(?:lig|deslig|ativ|desativ|configur|ajust)(?:a|e|ue|ar)|turn|set";

/// Is it the setting that is to be changed, and here? The order comes first and the name is what it is about: "responde que o wifi
/// está desligado", "muda o papel de parede da conversa" and "coloca o link na área de transferência" only have the words.
fn its(t: &str, name: &str) -> bool {
    let more = "|(?:mud|troc|troqu|coloc|coloqu|conect|desconect|escond|mostr)(?:a|e|ue|ar)|bot[ae]|botar|poe|por|ponha|tir[ae]|tirar|deix[ae]|deixar|change";
    let verbs = if name == "area de transferencia" { TURNS.to_owned() } else { format!("{TURNS}{more}") };
    let ask = Rx::new(&format!(r"(?:^\W*|\b(?:e|favor|pode|poderia|consegue|voce|quero|queria|preciso|agora|box|please|you),? )(?:me )?(?:{verbs}) (?:(?:o|os|a|as|um|uma|outro|outra|meu|minha|esse|essa|este|esta|no|na|em|modo|cor|cores|de|do|da|on|off|the|my|pra|para|mim) ){{0,5}}{}\b(.*)$", escape(name)));
    let Some(m) = ask.caps(t) else { return false };
    !rx!(r"^ (?:d[aeo]s?|dess[ea]|dest[ea]|n[ao]s?|ness[ea]|nest[ea]|of|in) (?!(?:(?:meu|minha|the|my) )?(?:windows|pc|computador|notebook|note|laptop|maquina|sistema|computer|area de trabalho|desktop|fones?|headset|caixa|caixinha|mouse|teclado|controle)\b)").hit(group(&m, 1))
}

/// "liga a luz noturna": the screen of Windows that has it, before looking for it in whatever is open. None when what is in front
/// already speaks of it, when the request names a program or another device, or when it is about finding something.
pub fn panel<S: AsRef<str>>(request: &str, now: Option<&Sight>, installed: &[S]) -> Option<String> {
    let t = plain(request);
    if rx!(r"\b(?:procur\w*|pesquis\w*|busc\w*|busque|ach[ae]|baix\w*|download|sites?|google|internet|celular|telefone|tv|televisao|carro|iphone|android|tablet|roteador|jogo|video)\b|https?:").hit(&t) {
        return None;
    }
    let mut found: Option<(String, &str)> = None;
    for p in OWN.into_iter().filter(|p| Rx::new(&format!(r"\b{}\b", escape(p))).hit(&t)) {
        let Some(to) = apps::panel(&format!("configuracoes de {p}")) else { continue };
        if found.as_ref().is_some_and(|f| f.0 != to) {
            return None;
        }
        found = Some((to, p));
    }
    let (to, name) = found?;
    if !apps::named(request, installed).is_empty() || !its(&t, name) {
        return None;
    }
    let name = words(name);
    let says = |x: &str| {
        let has = words(x);
        name.iter().all(|w| w == "de" || has.contains(w))
    };
    let here = now.is_some_and(|s| s.shut.is_none() && (says(&s.title) || s.spots.iter().any(|x| says(&x.name))));
    (!here).then_some(to)
}

// ---- how each site looks for something

/// The first part of the name of each site, and the address of its search with "{0}" where the words go.
pub type Shops = Vec<(String, String)>;
/// The file of them, beside the one of the ways that worked. The same one as the C#.
pub const FILE: &str = "buscas.json";

pub fn load(text: &str) -> Option<Shops> {
    let Json::Map(l) = Json::read(text.trim_start_matches('\u{feff}'))? else { return None };
    Some(l.into_iter().filter_map(|(n, v)| Some((n, v.str()?.to_owned()))).filter(|(_, v)| v.starts_with("https://")).collect())
}

pub fn save(all: &[(String, String)]) -> String {
    format!("{{{}}}", all.iter().map(|(n, v)| format!("{}:{}", quoted(n), quoted(v))).collect::<Vec<_>>().join(","))
}

/// The address with a place for the words, when the text that was typed is one of its values. Nothing else of the address stays: it
/// may be of the person. None when the text is not there.
pub fn shape(address: &str, text: &str) -> Option<String> {
    let want = plain(text).trim().to_owned();
    if !(2..=60).contains(&units(&want)) || address.is_empty() {
        return None;
    }
    let bare = rx!("(?i)^https?://").swap(address, "");
    let a = Address::read(address)?;
    let who = bare.split(['/', '?', '#']).next().unwrap_or("");
    let path = if a.path.is_empty() { "/" } else { a.path.as_str() };
    // Only names that every site uses for a search. Any other piece of a path may be the name of the person, and is not kept.
    let common = rx!(r"(?i)^/?(?:(?:[a-z]{1,2}|[a-z]{2}-[a-z]{2}|search\w*|catalogsearch|busca\w*|pesquisa\w*|procura\w*|results?|resultados?|list|lista|find|index|catalog\w*|products?|produtos?|shop|loja|store|items?|itens|sch|web|all|todos)(?:\.(?:html?|php|aspx?|jsp))?(?:/|$))*$");
    if !a.host.contains('.') || who.contains(['@', ':']) || bare.contains("://") || units(path) > 60 || !common.hit(path) {
        return None;
    }
    for (name, value) in a.query.trim_start_matches('?').split('&').filter_map(|p| p.split_once('=')) {
        if rx!(r"^[A-Za-z_-]{1,24}$").hit(name) && plain(&decode(&value.replace('+', " "))).trim() == want {
            let asks = rx!(r"(?i)^(?:q|qs|k|s|w|st|kw|_nkw|ntt|term|text|texto|palavras?|field-keywords)$|quer|search|busc|pesq|keyw").hit(name);
            return asks.then(|| format!("https://{}{path}?{name}={{0}}", a.host));
        }
    }
    None
}

/// A window that the person opened so that nothing of it is kept.
fn hidden(s: &Sight) -> bool {
    let says = |x: &str| rx!(r"\b(?:inprivate|incognito|anonim[ao]|navegacao priva(?:da|tiva)|private (?:browsing|window)|janela priva(?:da|tiva)|privativ[ao])\b|\(private\)").hit(&plain(x));
    says(&s.title) || s.spots.iter().any(|x| !matches!(x.kind.as_str(), "texto" | "link" | "item") && units(&x.name) < 40 && says(&x.name))
}

/// After something was typed in a page and the page went somewhere else in the same site. Whether there is something new to keep.
pub fn learn(all: &mut Shops, before: &Sight, now: &Sight, typed: &str) -> bool {
    let place = |s: &Sight| whole_site(&host(&s.address));
    let open = before.shut.is_none() && now.shut.is_none() && browser(&now.app) && before.address != now.address;
    if !open || host(&before.address).is_empty() || place(before) != place(now) || hidden(before) || hidden(now) {
        return false;
    }
    let Some(s) = shape(&now.address, typed) else { return false };
    let name = whole_site(&host(&s)).split('.').next().unwrap_or("").to_owned();
    if units(&name) < 4 || shut("chrome", "", &s, "", &[]).is_some() || all.iter().any(|(n, v)| *n == name && *v == s) {
        return false;
    }
    if all.len() >= 60 {
        all.clear();
    }
    all.retain(|(n, _)| *n != name);
    all.push((name, s));
    true
}

/// "loja tal": the address of its search, when it was seen before.
pub fn site(all: &[(String, String)], name: &str, query: Option<&str>) -> Option<String> {
    let query = query.filter(|q| !q.is_empty())?;
    let whole = plain(name);
    let whole = rx!("^(?:o |a )").swap(whole.trim(), "");
    let short = rx!("^(?:site|pagina|loja) (?:d[aeo] )?").swap(&whole, "");
    // "na casa" is a place in the house, "no site da casa" is a site.
    let first = Some(whole.as_str()).filter(|w| w.contains(' '));
    first.into_iter().chain(Some(short.as_str()).filter(|s| *s != whole)).find_map(|n| {
        let k = n.replace([' ', '-'], "");
        let (_, to) = all.iter().find(|(x, _)| units(&k) > 3 && x.replace('-', "") == k)?;
        Some(to.replace("{0}", &apps::escaped(query)))
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_search_is_learned_without_what_is_of_the_person() {
        let page = |title: &str, address: &str| Sight { app: "chrome.exe".into(), title: title.into(), address: address.into(), ..Sight::default() };
        let (a, b) = (page("Loja Lua", "lojalua.com.br"), page("bota", "lojalua.com.br/busca?q=bota&sid=99"));
        let mut l = Shops::new();
        assert!(!learn(&mut l, &page("Outra", "outraloja.com.br"), &b, "bota") && !learn(&mut l, &a, &page("bota - InPrivate", &b.address), "bota"));
        assert!(learn(&mut l, &a, &b, "bota") && !learn(&mut l, &a, &b, "bota"));
        assert_eq!(l, [("lojalua".to_owned(), "https://lojalua.com.br/busca?q={0}".to_owned())]);
        assert_eq!(load(&save(&l)), Some(l.clone()));
        let to = |name: &str, q| site(&l, name, q);
        assert_eq!(to("loja lua", Some("meia fina")).as_deref(), Some("https://lojalua.com.br/busca?q=meia%20fina"));
        assert_eq!((to("site da lojalua", Some("meia")).is_some(), to("lojalua", Some("meia")), to("loja lua", None)), (true, None, None));
        assert_eq!(load("[1]"), None);
    }
}
