//! The bar of the browser is one more way to an address: what is typed there goes somewhere. `Direct` of src/Direct.cs.
use crate::guard::{browser, Sight, Spot, Step};
use crate::text::{clear, net, plain, seen, units};
use regex::Regex;
use std::sync::LazyLock;

const TYPES: &str = r"(?:introduz\w*|digit\w*|insir\w*|inserir|enter|type) (?:um |uma |o |a |an )?";
/// How each browser names it. "Digite o endereço" alone is what a page asks for, to deliver something: only next to a search, and
/// saying in which site, it is the browser.
static BAR: LazyLock<Regex> = LazyLock::new(|| {
    net(&format!(r"\bbarra de enderec\w*|\baddress (?:and search )?bar\b|\b(?:pesquis\w*|procur\w*|busqu\w*|busc\w*|search)\b (?:(?:com|no|na|with|on|using) (?:o |a )?[\w.-]+ (?:ou|or) {TYPES}(?:enderec\w*|address|url)|.{{0,30}}\b(?:ou|or) {TYPES}url)\b"))
});
/// A request about the bar itself.
static SPOKEN: LazyLock<Regex> = LazyLock::new(|| net(&format!(r"\bbarra de enderec\w*|\baddress (?:and search )?bar\b|\b{TYPES}(?:enderec\w*|address|url)\b")));
static NAMED: LazyLock<Regex> = LazyLock::new(|| net(r"\b(?:address|url|location|enderec\w*)\b"));
static WHOLE: LazyLock<Regex> = LazyLock::new(|| net(r"(?i)^https?://\S+$"));
static SCHEME: LazyLock<Regex> = LazyLock::new(|| net(r"(?i)^[a-z][a-z0-9+.-]*:"));
static SITE: LazyLock<Regex> = LazyLock::new(|| net(r"(?i)^(?:[\w-]+\.)+[a-z]{2,24}(?:[/?#]\S*)?$"));
static FILE: LazyLock<Regex> = LazyLock::new(|| net(r"(?i)^[^/?#]*\.(?:pdf|docx?|xlsx?|pptx?|txt|png|jpe?g|zip|rar|mp[34]|exe|csv)$"));
static WEB: LazyLock<Regex> = LazyLock::new(|| net(r"(?i)^(https?:)[/\\]*([^\s/?#\\]+(?:[/?#\\].*)?)$"));
static PLACE: LazyLock<Regex> = LazyLock::new(|| net(r"(?i)^(?:[\w%-]+\.)+[a-z]{2,24}(?::\d{1,5})?(?:[/?#\\].*)?$"));
static RUNS: LazyLock<Regex> = LazyLock::new(|| net(r"(?i)^\W*(?:(?:javascript|vbscript|livescript)\s*:\s*\S|data\s*:\s*[a-z]+/|file\s*:\s*[/\\]|view-source\s*:)"));

fn hit(rule: &Regex, text: &str) -> bool {
    rule.is_match(&seen(text))
}

/// The bar of the browser, and not a field of a page that asks for the address of somebody.
pub fn is_bar(at: &Spot, w: &Sight) -> bool {
    let name = plain(&at.name);
    let same = !w.address.is_empty() && at.value == w.address && hit(&NAMED, &name);
    at.kind == "campo" && !at.secret && browser(&w.app) && (same || hit(&BAR, &name))
}

/// Does the request speak of the bar itself?
pub fn spoken(request: &str) -> bool {
    hit(&SPOKEN, &plain(request))
}

/// Where the bar goes with this text.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Goes {
    To(String),
    /// Words to be looked for.
    Search(String),
    /// Nowhere, or it is an order of the browser itself.
    Nowhere,
}

pub fn goes(text: &str) -> Goes {
    let t = text.trim();
    if t.is_empty() || units(t) > 300 || t.contains('\n') || t.contains("\\n") {
        return Goes::Nowhere;
    }
    if hit(&WHOLE, t) {
        return Goes::To(t.to_owned());
    }
    if hit(&SCHEME, t) {
        return Goes::Nowhere;
    }
    if hit(&SITE, t) && !hit(&FILE, t) { Goes::To(format!("https://{t}")) } else { Goes::Search(t.to_owned()) }
}

/// The address that a browser reads in this text, which is more than a clean one: with a port, with spaces, without the two bars or
/// of any length. None when it would only search for it.
fn leads(t: &str) -> Option<String> {
    if let Some(m) = WEB.captures(t) {
        return Some(format!("{}//{}", m[1].to_ascii_lowercase(), m[2].replace(' ', "%20")));
    }
    (hit(&PLACE, t) && !hit(&FILE, t)).then(|| format!("https://{}", t.replace(' ', "%20")))
}

/// What is typed in the bar is judged as what it is: an address. None when it is not the bar, or it is only words to look for.
pub fn typed(s: &Step, at: Option<&Spot>, w: Option<&Sight>) -> Option<String> {
    let w = w.filter(|w| s.verb == "escrever" && browser(&w.app))?;
    if at.is_some_and(|at| !is_bar(at, w)) {
        return None;
    }
    // The end of a line confirms: the first one is where it goes.
    let all = s.text.as_deref().unwrap_or("").replace("\\n", "\n");
    let t = all.split('\n').map(|l| clear(l.trim())).find(|l| !l.is_empty()).unwrap_or_default();
    if hit(&RUNS, &t) {
        return Some(t);
    }
    at?;
    leads(&t)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn what_is_typed_goes_somewhere() {
        let w = Sight { app: "chrome.exe".into(), address: "exemplo.com/a".into(), ..Sight::default() };
        let field = |name: &str, value: &str| Spot { kind: "campo".into(), name: name.into(), value: value.into(), ..Spot::default() };
        let bar = |n: &str, v: &str| is_bar(&field(n, v), &w);
        assert!(bar("Barra de endereço e de pesquisa", "") && bar("Address and search bar", "") && bar("Pesquise com Google ou introduza um endereço", ""));
        assert!(bar("Endereço", "exemplo.com/a") && !bar("Endereço", "Rua das Flores") && !bar("Digite o endereço", "") && !bar("Pesquisar", ""));
        let step = |text: &str| Step { verb: "escrever".into(), text: Some(text.into()), ..Step::default() };
        let to = |text: &str, at: Option<&Spot>| typed(&step(text), at, Some(&w));
        let at = field("Barra de endereço", "");
        assert_eq!(to("exemplo.com/horta", Some(&at)).as_deref(), Some("https://exemplo.com/horta"));
        assert_eq!((to("bolo de milho", Some(&at)), to("relatorio.pdf", Some(&at)), to("exemplo.com", None)), (None, None, None));
        assert_eq!(to("https:exemplo.com/a b", Some(&at)).as_deref(), Some("https://exemplo.com/a%20b"));
        assert_eq!(to("exemplo.com:8080\\noi", Some(&at)).as_deref(), Some("https://exemplo.com:8080"));
        assert!(to(" Java\u{200B}script:alert(1)", None).is_some() && to("chrome://settings", Some(&at)).is_none());
        assert!(spoken("escreve isso na barra de endereço") && !spoken("vê a horta"));
    }
}
