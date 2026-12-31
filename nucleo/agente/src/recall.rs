//! Finding things by what they are about, tolerating plurals, conjugations and one wrong letter, with no model: `Recall` of
//! src/Diary.cs, and what a conversation needs of it from src/Topics.cs.
use crate::rx::{group, rx};
use crate::talk::{distance, is_in, prefix, upper};
use boxbox_guarda::text::{plain, units, words};
use std::collections::HashSet;

const EMPTY: &str = "que com uma para pra por dos das nos nas aos pelo pela pelos pelas meu minha meus minhas seu sua seus suas ele ela eles elas isso isto aquilo esse essa este esta como mais mas foi sao era tem ter estao ser vai vou vem muito sobre qual quais quem onde quando porque nao sim pro num numa dele dela deles delas voce voces tudo nada algo algum alguma outro outra mesmo mesma tambem ainda depois antes agora hoje quantos quantas";
const ENDS: &str = "amentos imentos amento imento acoes icoes acao icao mente ando endo indo aram eram iram ava iam ador edor idor ista ismo inha inho zinh oes aes ais eis ois is ns";

pub fn stem(w: &str) -> &str {
    if units(w) < 4 {
        return w;
    }
    let cut = |e: &str| w.strip_suffix(e).filter(|left| units(left) >= 3);
    if let Some(left) = ENDS.split(' ').find_map(cut) {
        return left;
    }
    let w = w.strip_suffix('s').unwrap_or(w);
    w.strip_suffix(['a', 'o', 'e']).filter(|_| units(w) >= 4).unwrap_or(w)
}

pub fn stems(text: &str) -> Vec<String> {
    let l = words(text);
    l.iter().filter(|w| units(w) > 2 && !is_in(w, EMPTY)).map(|w| stem(w).to_owned()).collect()
}

fn same(a: &str, b: &str) -> bool {
    a == b || units(a) >= 5 && units(b) >= 5 && distance(a, b) <= 1
}

/// 0 to 1: how much two sentences share.
pub fn alike(a: &str, b: &str) -> f64 {
    let (x, y): (HashSet<String>, HashSet<String>) = (stems(a).into_iter().collect(), stems(b).into_iter().collect());
    if x.is_empty() || y.is_empty() {
        return 0.0;
    }
    x.intersection(&y).count() as f64 / x.union(&y).count() as f64
}

/// Positions of the texts that have to do with the question, the best first: BM25, the classic measure of search engines.
pub fn find(question: &str, texts: &[&str]) -> Vec<usize> {
    let mut asked: Vec<String> = Vec::new();
    for w in stems(question) {
        if !asked.contains(&w) {
            asked.push(w);
        }
    }
    let docs: Vec<Vec<String>> = texts.iter().map(|t| stems(t)).collect();
    let n = docs.len() as f64;
    let mean = (docs.iter().map(Vec::len).sum::<usize>() as f64 / n.max(1.0)).max(1.0);
    let mut score = vec![0.0; docs.len()];
    for w in &asked {
        let times: Vec<f64> = docs.iter().map(|d| d.iter().filter(|x| same(x, w)).count() as f64).collect();
        let with = times.iter().filter(|t| **t > 0.0).count() as f64;
        let rare = (1.0 + (n - with + 0.5) / (with + 0.5)).ln();
        for (i, t) in times.iter().enumerate().filter(|(_, t)| **t > 0.0) {
            score[i] += rare * t * 2.5 / (t + 1.5 * (0.25 + 0.75 * docs[i].len() as f64 / mean));
        }
    }
    let mut hits: Vec<usize> = (0..docs.len()).filter(|i| score[*i] > 0.0).collect();
    hits.sort_by(|a, b| score[*b].total_cmp(&score[*a]).then(a.cmp(b)));
    hits
}

/// A question that stands by itself: it needs nothing of what was said before to be understood. `Topic.Alone`.
pub fn alone(text: &str) -> bool {
    stands(&plain(text), stems(text).len())
}

/// The same, of a sentence without accents and with how many words of it say something.
pub(crate) fn stands(p: &str, says: usize) -> bool {
    let points = rx!(r"\b(?:isso|isto|esse|essa|esses|essas|ele|ela|eles|elas|dele|dela|deles|delas|disso|desse|dessa|nisso|nesse|nessa|ali|la|assim|aquele|aquela|it|that|this|them|there)\b").hit(p);
    let asks = || rx!(r"^(?:(?:oi|ei|opa|por favor|box box|cara|mano)[, ]+)*(?:tem|existe|existem|ha|sera que|qual|quais|quem|quando|quant[oa]s?|onde|por ?que|o que|oq|is there|are there|what|who|when|where|why|which|how)\b").hit(p);
    says >= 2 && words(p).len() >= 5 && !points && (p.ends_with('?') || asks())
}

/// The subject of a question in a few words, taken from the question itself: without the words that only ask, and without a mark at the
/// end. `Topic.Title`.
pub fn subject(text: &str) -> String {
    let mut s = rx!(r"\s+").swap(text, " ").trim().to_owned();
    let mut p = plain(&s);
    if units(&p) == units(&s) {
        let asks = rx!(r"^(?:(?:oi|ola|box|por favor|entao)[ ,]+)*(?:quanto tempo (?:leva|demora|dura)(?: (?:para|pra))?|(?:qual|quais)(?: (?:e|eh|sao|era|foi))?(?: (?:o|a|os|as))?|o que (?:e|eh|sao|significa)(?: (?:um|uma|o|a|os|as))?|me (?:da|de|diz|diga|passa|passe|mostra|conta|explica)(?: (?:o|a|os|as|um|uma))?|what(?: is|'s| are)?(?: the)?|how long does it take to|how do i)\s+");
        if let Some(n) = asks.caps(&p).map(|m| group(&m, 0).chars().count()).filter(|n| p.chars().count() - n > 3) {
            s = s[prefix(&s, n).len()..].to_owned();
            p = p[prefix(&p, n).len()..].to_owned();
        }
        let next = rx!(r"(?<=.{8})\s+(?:e|and)\s+(?=(?:quant[oa]s?|qual|quais|quem|onde|quando|como|what|who|how|where|when)\b)");
        if let Some(at) = next.caps(&p).and_then(|m| m.get(0).map(|w| p[..w.start()].chars().count())) {
            s = prefix(&s, at).to_owned();
        }
    }
    let full = title(&s);
    let mut got = full.clone();
    if units(&got) > 48 {
        let mut k = String::new();
        for w in got.trim_end_matches('…').split(' ') {
            if units(&k) + 1 + units(w) > 48 {
                break;
            }
            k = format!("{k} {w}").trim().to_owned();
        }
        if !k.is_empty() {
            got = title(&k);
        }
    }
    let got = rx!(r"[\s.,;:!?…(\[{\-–—/]+$").swap(&got, "");
    if units(&got) > 1 { got } else { full }
}

/// The same, cut from the first sentence and with the words that ask: `Topic.Cut`.
pub fn title(text: &str) -> String {
    let whole = rx!(r"\s+").swap(text, " ").trim().to_owned();
    let p = plain(&whole);
    let mut s = rx!(r"(?<=.{12})[.!?,;:\n]").split(&whole)[0];
    // The words that only ask are taken out by their length, which is the same with and without accents.
    let fill = rx!(r"^(?:(?:oi|ei|opa|por favor|pfv|box|cara|mano|entao|agora|e|ai|voce|vc|eu|me|pode|poderia|consegue|preciso|quero|queria|gostaria|ajuda|ajude|ajudar|a|o|as|os|de|do|da|que|um|uma|pra|para|mim|no|na|abre|abra|abrir|pesquisa|pesquise|pesquisar|procura|procure|busca|busque|faz|faca|fazer|cria|crie|criar|escreve|escreva|monta|monte|explica|explique|diz|diga|fala|fale|mostra|mostre|acessa|acesse|entra|entre|please|can|you|the|open|search|for|help|to|i|want|need|make|create|write|tell|show)\s+)+");
    if let Some(m) = fill.caps(&p).filter(|_| units(&p) == units(&whole)) {
        let n = group(&m, 0).chars().count();
        if n + 3 < s.chars().count() {
            s = &s[prefix(s, n).len()..];
        }
    }
    let mut got = String::new();
    for x in s.split(' ') {
        if units(&got) + 1 + units(x) > 60 {
            break;
        }
        got = format!("{got} {x}").trim().to_owned();
    }
    // A sentence that was cut says so.
    let part = !got.is_empty() && units(&got) < units(s.trim());
    if got.is_empty() {
        got = if units(s) > 60 { format!("{}…", prefix(s, 59)) } else { s.to_owned() };
    }
    let got = rx!(r"(?i)(?:\s+(?:e|de|do|da|dos|das|a|o|as|os|que|para|pra|com|em|no|na|um|uma|the|of|to|and|for|in|with))+$").swap(&got, "");
    let got = got.trim_matches([' ', ',', '.', '?', '!', ':']);
    if got.is_empty() {
        "Conversa".to_owned()
    } else {
        upper(got) + if part { "…" } else { "" }
    }
}
