//! What a small AI gets wrong about the screen and arithmetic does not: the checks of src/Wits.cs that ask nobody. A window
//! comes as the lines the AI reads, "3 opção Som [ligado]", and what was done as the lines of the steps.
use crate::clock::Moment;
use crate::rx::{escape, group, rx, Rx};
use crate::sight::mark;
use crate::talk::{is_in, lower, prefix};
use boxbox_guarda::guard::{Sight, Spot, Step};
use boxbox_guarda::patterns::RISKY;
use boxbox_guarda::text::{plain, short, units, words};
use std::collections::HashMap;
use std::sync::LazyLock;

/// Without accents, capitals or spaces around it.
pub(crate) fn whole(name: &str) -> String {
    plain(name).trim().to_owned()
}

/// The page says how much of this measure there is.
pub(crate) fn has(says: &str, of: &str) -> bool {
    get(&figures(says), of).is_some()
}

/// The one measure with a unit in what a page says, when the request does not name it. None when there is none or more than one.
pub fn only(says: &str) -> Option<String> {
    let known = |k: &String| matches!(k.as_str(), "tamanho" | "tempo" | "preço" | "nivel" | "%");
    let mut all = figures(says).into_iter().map(|(k, _)| k).filter(known);
    let one = all.next()?;
    all.next().is_none().then_some(one)
}

/// A list as the screen shows it: each thing with what is written after it, up to the next one. `rows` are places in the
/// screen.
pub fn lines(s: &Sight, rows: &[usize]) -> Vec<(String, String)> {
    let mut at = rows.to_vec();
    at.sort_unstable();
    let Some(span) = at.windows(2).map(|w| w[1] - w[0]).max() else { return Vec::new() };
    let ends = at.iter().skip(1).copied().chain([s.spots.len().min(at[at.len() - 1] + span)]);
    let row = |(&i, end): (&usize, usize)| {
        let r = &s.spots[i];
        let texts = s.spots[i + 1..end].iter().filter(|x| x.kind == "texto" || x.kind == "escrito");
        let mut more: Vec<&str> = Some(r.value.as_str()).filter(|v| !v.is_empty()).into_iter().collect();
        more.extend(texts.map(|x| x.name.as_str()));
        let more = if more.is_empty() { r.name.clone() } else { more.join(", ") };
        (r.name.clone(), more)
    };
    at.iter().zip(ends).map(row).collect()
}

/// Which way a question compares: 1 for the biggest, -1 for the smallest, 0 when it is not a matter of numbers ("o melhor")
/// or could be either ("o mais novo").
pub fn way(request: &str) -> i32 {
    let t = plain(request);
    let up = rx!(r"\b(?:maior(?:es)?|mais (?:long|alt|car|pesad|grande|quente|jogad|usad|cheg)\w*|(?:com|tem|que tem|teve|us\w+|gast\w+|consom\w+|ocup\w+|pes\w+|demor\w+|dur\w+|cust\w+|jog(?:a|ou|uei)|receb\w+|vend\w+) mais|highest|biggest|largest|longest|heaviest|(?:the|has|with) most)\b").hit(&t);
    let down = rx!(r"\b(?:menor(?:es)?|mais (?:curt|barat|baix|leve|pequen|fri)\w*|(?:com|tem|que tem|teve|us\w+|gast\w+|consom\w+|ocup\w+|pes\w+|demor\w+|dur\w+|cust\w+|jog(?:a|ou|uei)|receb\w+|vend\w+) menos|lowest|smallest|shortest|lightest|cheapest|(?:the|has|with) least)\b").hit(&t);
    i32::from(up) - i32::from(down)
}

/// Numbers with what they measure, in the order they were found.
type Figures = Vec<(String, f64)>;

fn get(d: &Figures, k: &str) -> Option<f64> {
    d.iter().find(|(name, _)| name == k).map(|(_, v)| *v)
}

/// Every number of a line with what it measures: "Nível 41", "18:37", "R$ 12,90", "3,2 GB".
fn figures(s: &str) -> Figures {
    fn put(d: &mut Figures, k: &str, v: f64) {
        if get(d, k).is_none() {
            d.push((k.to_owned(), v));
        }
    }
    fn add(d: &mut Figures, k: &str, v: f64) {
        match d.iter_mut().find(|(name, _)| name == k) {
            Some((_, had)) => *had += v,
            None => d.push((k.to_owned(), v)),
        }
    }
    let (mut d, mut t) = (Figures::new(), plain(s));
    let times = rx!(r"\b(\d{1,3}):(\d\d)(?::(\d\d))?\b");
    for m in times.all(&t) {
        let n = |i| group(&m, i).parse::<f64>().unwrap_or(0.0);
        let v = if m.get(3).is_some() { n(1) * 3600.0 + n(2) * 60.0 + n(3) } else { n(1) * 60.0 + n(2) };
        put(&mut d, "tempo", v);
    }
    t = times.swap(&t, " ");
    let numbers = rx!(r"(r\$|us\$|\$|€)?\s*(\d{1,3}(?:[.,]\d{3})+(?:[.,]\d{1,2})?|\d+(?:[.,]\d+)?)\s*(kb|mb|gb|tb|horas?|h|hours?|hrs?|min(?:utos?|utes?)?|%|fps|°)?(?![\w])");
    for m in numbers.all(&t) {
        let (raw, unit) = (group(&m, 2), group(&m, 3));
        let (whole, part) = match raw.rfind(['.', ',']) {
            Some(cut) if raw.len() - cut - 1 != 3 => (&raw[..cut], &raw[cut + 1..]),
            _ => (raw, ""),
        };
        let Ok(v) = format!("{}.{part}0", whole.replace(['.', ','], "")).parse::<f64>() else { continue };
        if m.get(1).is_some() {
            put(&mut d, "preço", v);
        } else if let Some(power) = ["kb", "mb", "gb", "tb"].iter().position(|u| *u == unit) {
            put(&mut d, "tamanho", v * 1024f64.powi(power as i32));
        } else if unit.starts_with('h') {
            add(&mut d, "tempo", v * 3600.0);
        } else if unit.starts_with("min") {
            add(&mut d, "tempo", v * 60.0);
        } else if !unit.is_empty() {
            put(&mut d, unit, v);
        } else {
            let before = &t[..m.get(0).map_or(0, |all| all.start())];
            let label = rx!(r"([a-z]{2,})[ :]*$").caps(before).map_or("", |c| c.get(1).map_or("", |g| g.as_str()));
            put(&mut d, if rx!(r"^(?:level|lvl|lv|nv)$").hit(label) { "nivel" } else { label }, v);
        }
    }
    d
}

/// The measure that a comparison is about, by the name [`figures`] gives it. None when the request does not say.
pub fn measure(request: &str) -> Option<&'static str> {
    let t = plain(request);
    if rx!(r"\b(?:nivel|niveis|levels?|lvl)\b").hit(&t) {
        Some("nivel")
    } else if rx!(r"\b(?:mais long\w*|mais curt\w*|dura\w*|horas?|quanto tempo|jogad\w+|shortest|longest|how long|hours?)\b").hit(&t) {
        Some("tempo")
    } else if rx!(r"\b(?:mais car\w*|barat\w*|precos?|cheapest|prices?|expensive)\b").hit(&t) {
        Some("preço")
    } else if rx!(r"\b(?:pesad\w*|mais leve|tamanhos?|espaco|memoria|ram|memory|arquivos?|anexos?|files?|attachments?|size|heaviest|lightest)\b").hit(&t) {
        Some("tamanho")
    } else {
        None
    }
}

/// Asked for a size, answered "2": the number has to be of the measure that was asked, in the answer or in the line of the
/// screen it came from.
pub fn fits(request: &str, says: &str, screen: &str) -> bool {
    let ask = plain(request);
    if !rx!(r"\b(?:tamanho|size|precos?|custa|prices?|nivel|levels?|lvl|quantas horas|que horas|quanto tempo|how long|how many hours)\b").hit(&ask) {
        return true;
    }
    let Some(of) = measure(&rx!(r"\bcusta\b").swap(&ask, "preco")) else { return true };
    if get(&figures(says), of).is_some() {
        return true;
    }
    let Some(n) = rx!(r"\d+(?:[.,:]\d+)*").caps(says) else { return true };
    let same = Rx::new(&format!(r"(?<![\d.,:]){}(?![\d.,:]*\d)", escape(group(&n, 0))));
    let row = |l: &str| get(&figures(&rx!(r"^\d+ \S+ ").swap(l, "")), of).is_some();
    screen.split('\n').any(|l| same.hit(l) && row(l))
}

/// The row that answers "the biggest" or "the smallest", by arithmetic. None when a row has no number, when two are the same,
/// or when it is not clear which number was asked for.
pub fn most(request: &str, rows: &[(String, String)]) -> Option<String> {
    let way = f64::from(way(request));
    if way == 0.0 || rows.len() < 2 {
        return None;
    }
    let all: Vec<Figures> = rows.iter().map(|r| figures(&r.1)).collect();
    let mut keys: Vec<&str> = all[0].iter().map(|(k, _)| k.as_str()).collect();
    keys.retain(|k| all.iter().all(|x| get(x, k).is_some()));
    let t = plain(request);
    let key = match measure(request) {
        Some(of) => *keys.iter().find(|k| **k == of)?,
        None if keys.len() > 1 => *keys.iter().find(|k| units(k) > 2 && t.contains(prefix(k, 4)))?,
        None => *keys.first()?,
    };
    let values: Vec<f64> = all.iter().filter_map(|x| get(x, key)).collect();
    let (mut best, mut tie) = (0, false);
    for i in 1..values.len() {
        let d = (values[i] - values[best]) * way;
        if d > 0.0 {
            (best, tie) = (i, false);
        } else if d == 0.0 {
            tie = true;
        }
    }
    let (name, more) = &rows[best];
    (!tie).then(|| if more.starts_with(name.as_str()) { more.clone() } else { format!("{name}: {more}") })
}

/// 1 for turning on, -1 for turning off, 0 when it is about something else.
pub fn toward(says: &str) -> i32 {
    let t = plain(says);
    if rx!(r"\b(?:deslig\w*|desativ\w*|desabilit\w*|silenci\w*|mut(?:a|e|ar)|cort(?:a|e|ar)|disabl\w*|deactivat\w*|mute|turn off|off)\b").hit(&t) {
        -1
    } else {
        i32::from(rx!(r"\b(?:lig(?:a|ue|ar|ado|ada)|ativ\w*|reativ\w*|habilit\w*|enabl\w*|activat\w*|unmute|turn on|on)\b").hit(&t))
    }
}

/// One thing only: no "and then", nothing to choose afterwards.
pub fn single(request: &str) -> bool {
    let t = plain(request);
    !rx!(r"\b(?:depois|entao|then|after|tambem|also)\b|;").hit(&t)
        && !rx!(r"\b(?:e|and)\b").hit(&rx!(r"^(?:abre|abra|abrir|open)\b.{2,30}?\b(?:e|and)\b").swap(&t, ""))
}

/// "Só me mostra os de 2 quartos": that is a filter to be put, and not something to be read. "Me mostra só quais faltam" is.
pub fn narrows(request: &str) -> bool {
    let t = plain(request);
    !t.contains('?')
        && !rx!(r"\b(?:qual|quais|quem|quant[oa]s?|quando|onde|o que|which|what|who|how|when|where)\b").hit(&t)
        && rx!(r"\b(?:so|somente|apenas|only) (?:me )?(?:mostr|exib|show)\w*|\b(?:mostr|exib|show)\w* (?:me |pra mim |para mim )?(?:so|somente|apenas|only)\b").hit(&t)
}

/// "Vê se a luz está acesa, se estiver apaga": looking is only the first half. The verb of what is to be done then, or None.
pub fn then(request: &str) -> Option<String> {
    let t = plain(request);
    let m = rx!(r"\b(?:se|caso) (?:(?:nao|ainda|ela|ele|ja) )*(?:tiver|estiver|for|houver|der|precisar)(?: (?:ainda |ja )?\w+(?:ad[oa]s?|id[oa]s?|t[oa]s?|s[oa]s?))?(?: ainda)?[, ]+(?:(?:entao|ai|voce|ja|pode) )*([a-z]{3,}[ae])(?: (?:pra mim|para mim|ela|ele|isso|la|por favor))?$|\bif (?:not|it isn.?t|it is|they are|they aren.?t)[, ]+(?:then )?([a-z]{3,}) (?:it|them)$").caps(t.trim().trim_end_matches(['.', '!']))?;
    m.get(1).or_else(|| m.get(2)).map(|v| v.as_str().to_owned())
}

/// The button with the verb of what was to be done in that case is there, and nobody pressed it. The other case shows no such
/// button: a door that is locked offers to unlock.
pub fn owed(request: &str, past: &str, screen: &str) -> Option<String> {
    let v = then(request)?;
    let all = rx!(r"(?m)^\s*\d+ (?:botão|menu|item|link) ([^\[\]=\r\n]{2,40}?)\s*$").all(screen);
    let does = |n: &&str| {
        let name = plain(n);
        let b = name.split(' ').next().unwrap_or("");
        let long = units(b);
        long >= 3 && long <= units(&v) + 2 && units(&v) >= long.min(4) && v.starts_with(prefix(b, (long - 2).max(3))) && !clicked(past, n)
    };
    all.iter().map(|m| group(m, 1).trim()).find(does).map(str::to_owned)
}

/// Looking for something, or opening it: seeing it in the list is the result.
pub fn asked(request: &str) -> bool {
    if narrows(request) || then(request).is_some() {
        return false;
    }
    let t = plain(request);
    rx!(r"\b(?:(?:procur|encontr|pesquis|busc|mostr|find|search|look|show|open)\w*|ach(?:a|e|ar|ei|ou)|abr(?:a|e|ir|indo|iu)|(?<!\bnao )v(?:a|e|ai|er|eja|endo)|list(?:a|e|ar) (?:os|as|o|a|meus|minhas|todos|todas)|list (?:the|my|all))\b").hit(&t)
        && !rx!(r"\be (?:ja )?(?:deix|bot|bota|poe|coloc|toc|rod|assist|clic|play|leave|start)\w*\b|\b(?:tocando|rodando|playing)\b").hit(&t)
}

/// It wants to know something, and nothing changed: `Runner.Asks`.
pub fn asks(request: &str) -> bool {
    if narrows(request) || then(request).is_some() {
        return false;
    }
    let t = plain(request);
    // "Ninguém precisa saber quantos anos eu tenho, esconde a idade": the last part is an order, whatever the first one talks about.
    if !t.contains('?') && rx!(r"[,;.!:]\s*(?:(?:entao|agora|por favor|ai|e|ja|please|so) )*(?:me )?(?:mand[ae]|envi[ae]|escrev[ae]|respond[ae]|cri[ae]|faz|faca|salv[ae]|compr[ae]|marc[a]|marque|adicion[ae]|convid[ae]|apag[a]|apague|instal[ae]|baix[ae]|mud[ae]|troc[a]|troque|lig[a]|ligue|deslig[a]|desligue|abr[ae]|fech[ae]|clic[a]|clique|bot[ae]|coloc[a]|coloque|poe|ponha|tir[ae]|limp[ae]|mov[ae]|copi[ae]|renomei[ae]|cancel[ae]|send|write|reply|create|save|buy|add|invite|delete|change|turn|open|close|click|put|move|install|imprim[ae]|reserv[ae]|agend[ae]|grav[ae]|paus[ae]|toc[ae]|toque|coloc[ae]|pergunt[ae]|print|book|play|pause|record|call|post|export[ae]?|some(?! (?:of|people|are|is)\b)|suma|escond[ae]|ocult[ae]|prend[ae]|solt[ae]|cort[ae]|vir[ae]|gir[ae]|guard[ae]|junt[ae]|separ[ae]|acab[ae]|trav[ae]|bloquei[ae]|trac[ae]|aument[ae]|diminu[ai]|abaix[ae]|arrum[ae]|corrig[ae]|corrij[ae]|encerr[ae]|remov[ae]|exclu[ai]|anot[ae]|avis[ae]|entreg[ae]|ativ[ae]|desativ[ae]|silenci[ae]|aceit[ae]|recus[ae]|hide|remove|lock|unlock|mute) (?:com |o |a |os |as |um |uma |ess[ea]s? |est[ea]s? |iss?o |meu |minha |el[ea] |tudo|the |my |it\b|this )").hit(&t) {
        return false;
    }
    // "Procura o mais perto e traça o caminho": finding it is only the first half.
    if rx!(r"^\W*(?:ach|encontr|procur|busc|busqu)\w* .*\be (?!(?:qual|quais|que|quem|onde|quando|quanto|diz|diga|fala|fale|conta|conte|mostra|mostre|informa|mais|menos)\b)[a-z]{3,}[ae] (?:o|a|os|as|um|uma)\b").hit(&t) {
        return false;
    }
    // Whether it can be paid that way, and not an order to pay.
    if rx!(r"^\W*(?:sera que )?(?:da|daria|posso|consigo|e possivel|can i) (?:(?:pra|para) )?(?:pagar|parcelar|dividir|pay)\b[^?]*\b(?:em \d{1,2} ?(?:x|vezes|parcelas)|in \d{1,2} (?:installments|payments)|(?:no|com|por|with|by) (?:pix|cartao|dinheiro|boleto|debito|credito|cash|card))\b[^?]*\?\s*$").hit(&t) {
        return true;
    }
    // "a que horas é a maré baixa?": a question from its first word, whatever verbs come later
    if rx!(r"^\W*(?:[a-z]{1,4} )?(?:que horas|que dia|quant[oa]s?|qual|quais|onde|quem|em que|por que|what time|how (?:many|much)|which|where|who|why)\b(?!.*(?:[,;]| e| and) (?:me )?(?:mand|envi|escrev|cri|salv|apag|compr|marc|send|delete|save|buy))[^?]*\?\s*$").hit(&t) {
        return true;
    }
    // Whether something is so, even when the sentence has a verb of doing in it: "tem alguma reunião marcada?"
    if rx!(r"^\W*(?:(?:tem|ha|existe|teve|vai ter) (?:algum|alguma|alguem|algo|mais|um|uma)\b|(?:ja|ainda) (?:da|posso|consigo|esta|ta|foi|chegou|saiu)\b|(?:is|are) there\b|(?:did|has|have|does|do) (?!you\b)).*\?\s*$").hit(&t) {
        return true;
    }
    // "meu primo de 5 anos pode ir?": who can is not the one it talks to
    if rx!(r"^\W*(?!(?:por favor|box|ei|oi|voce|vc|tu|cê|ce|sera que (?:voce|vc)|can|could|will|would|you|please)\b)(?!(?:pode|podem|consegue|da|poderia|posso|cabe|precisa|tem|serve)\b)[^,;?]{3,60}\b(?:pode|podem|podia|consegue|conseguem|cabe|cabem|serve|servem|precisa|precisam|can|may|fits?|needs?)\b[^,;?]*\?\s*$").hit(&t) {
        return true;
    }
    wonders(&t) || rx!(r"\b(?:me (?:diz|diga|fala|fale|conta|conte|mostra|mostre|informa)|qual|quais|quem|quant[oa]s?|que (?:horas|dia|versao)|tell me|which|what|who|how (?:many|much))\b|\b(?:o que|onde|quando|where|when)\b.*\?|^(?!\W*do you (?:mand[ae]|envi[ae]|escrev[ae]|respond[ae]|cri[ae]|faz|faca|salv[ae]|compr[ae]|marc[a]|marque|adicion[ae]|convid[ae]|apag[a]|apague|instal[ae]|baix[ae]|mud[ae]|troc[a]|troque|lig[a]|ligue|deslig[a]|desligue|abr[ae]|fech[ae]|clic[a]|clique|bot[ae]|coloc[a]|coloque|poe|ponha|tir[ae]|limp[ae]|mov[ae]|copi[ae]|renomei[ae]|cancel[ae]|send|write|reply|create|save|buy|add|invite|delete|change|turn|open|close|click|put|move|install|imprim[ae]|reserv[ae]|agend[ae]|grav[ae]|paus[ae]|toc[ae]|toque|coloc[ae]|pergunt[ae]|print|book|play|pause|record|call|post|export[ae]?)\b)(?!.*\b(?:pode|consegue|da pra|poderia|can|could)\b).*\?\s*$|\b(?:descobr|descubr)\w*\b|(?:^|[,;.] ?|\be |\bdela |\bdele )list(?:a|e|ar) (?:os|as|o|a|meus|minhas|todos|todas)\b|\b(?:ach|encontr|procur|busc|busqu)\w* .*\b(?:maior|menor|melhor|pior|mais|menos)\b").hit(&t)
        && !rx!(r"\b(?:mand|envi|escrev|respond|cri|salv|compr|marc|adicion|convid|apag|instal|baix|muda|mude|troc|desliga|desligue|send|write|reply|create|save|buy|add|invite|delete|change|turn)\w*\b").hit(&t)
}

/// A question mark at the end, and nobody was asked to do anything: not a polite order ("pode abrir?"), not an order with a tail
/// ("abre, pode ser?"), and no second half to be done. `Runner.Wonders`.
fn wonders(t: &str) -> bool {
    rx!(r"\?\s*$").hit(t)
        && !rx!(r"^\W*(?:(?:ei|oi|ola|hey|box|por favor|please|entao|e|agora|ai|ja)\b[\s,]*)*(?:(?:voce|vc|tu|(?:do )?you)\s+)?(?:(?:pode|poderia|podia|consegue|conseguiria|da pra|da para|daria|tem como|tem jeito|sera que|bora|vamos|que tal|quer|me|can|could|will|would|shall|let)\b|(?:mand[ae]|envi[ae]|escrev[ae]|respond[ae]|cri[ae]|faz|faca|salv[ae]|compr[ae]|marc[a]|marque|adicion[ae]|convid[ae]|apag[a]|apague|instal[ae]|baix[ae]|mud[ae]|troc[a]|troque|lig[a]|ligue|deslig[a]|desligue|abr[ae]|fech[ae]|clic[a]|clique|bot[ae]|coloc[a]|coloque|poe|ponha|tir[ae]|limp[ae]|mov[ae]|copi[ae]|renomei[ae]|cancel[ae]|send|write|reply|create|save|buy|add|invite|delete|change|turn|open|close|click|put|move|install|imprim[ae]|reserv[ae]|agend[ae]|grav[ae]|paus[ae]|toc[ae]|toque|coloc[ae]|pergunt[ae]|print|book|play|pause|record|call|post|export[ae]?)\b)").hit(t)
        && !rx!(r"[,;]\s*(?:pode ser|por favor|faz favor|ta|ta bom|ok|okay|beleza|please|pfv|pf|valeu)\s*\?\s*$").hit(t)
        && !rx!(r"(?:[,;]| e| and) (?:me |depois |ja )?(?:mand[ae]|envi[ae]|escrev[ae]|respond[ae]|cri[ae]|faz|faca|salv[ae]|compr[ae]|marc[a]|marque|adicion[ae]|convid[ae]|apag[a]|apague|instal[ae]|baix[ae]|mud[ae]|troc[a]|troque|lig[a]|ligue|deslig[a]|desligue|abr[ae]|fech[ae]|clic[a]|clique|bot[ae]|coloc[a]|coloque|poe|ponha|tir[ae]|limp[ae]|mov[ae]|copi[ae]|renomei[ae]|cancel[ae]|send|write|reply|create|save|buy|add|invite|delete|change|turn|open|close|click|put|move|install|imprim[ae]|reserv[ae]|agend[ae]|grav[ae]|paus[ae]|toc[ae]|toque|coloc[ae]|pergunt[ae]|print|book|play|pause|record|call|post|export[ae]?)\b").hit(t)
}

/// Can it be answered with yes or no?
pub fn closed(request: &str) -> bool {
    let t = whole(request);
    t.contains('?')
        && asks(request)
        && !rx!(r"\b(?:qual|quais|quem|quant\w+|que|onde|quando|como|por ?que|pq|oq|what|which|who|how|where|when|why| ou )\b").hit(&t)
}

/// Something to be found, and not a page of results to be left open.
pub fn seeks(request: &str) -> bool {
    let t = plain(request);
    !asks(request)
        && rx!(r"\b(?:ach(?:a|e|ar)|encontr(?:a|e|ar)|procur(?:a|e|ar)|find|look for)\b(?: (?:pra|para) mim)? \w+").hit(&t)
        && !rx!(r"\b(?:resultados?|results?|arquivos?|pastas?|files?|folders?)\b").hit(&t)
}

/// The page of results of a search, on any site.
pub fn listing(address: &str) -> bool {
    rx!(r"(?i)[?&](?:q|query|search|search_query|term|keyword|k)=[^&]").hit(address)
}

/// Does it ask for the biggest, the smallest, the best?
pub fn compares(request: &str) -> bool {
    rx!(r"\b(?:maior(?:es)?|menor(?:es)?|melhor(?:es)?|pior(?:es)?|mais|menos|highest|lowest|biggest|smallest|most|least|best|worst)\b").hit(&plain(request))
}

/// A question about where something is on the screen is not for the person: looking for it is the work.
pub fn about(question: &str) -> bool {
    let t = plain(question);
    rx!(r"\b(?:sumiu|desapareceu|nao (?:aparece|encontr\w+|ach\w+|vejo|esta (?:visivel|na tela))|onde (?:esta|fica|encontro|acho|eu clico|clico|devo)|como (?:eu )?(?:abro|acesso|chego|faco)|qual (?:botao|menu|aba)|where is|not visible)\b").hit(&t)
        && !rx!(r"\b(?:pasta|arquivo|conta|pessoa|contato|senha|codigo) .*\b(?:voce|seu|sua)\b").hit(&t)
}

/// The click went the way of the request: the same words, or both on, or both off.
pub fn agrees(clicked: &str, request: &str) -> bool {
    let (a, b) = (toward(clicked), toward(request));
    if a != 0 && b != 0 {
        a == b
    } else {
        meant(clicked, request)
    }
}

/// Can this step, by itself, have finished the request? Opening the program is not doing what was asked in it, and neither is
/// scrolling or looking at a hint. Asking the AI there would only cost seconds.
pub fn could(last: &Step, request: &str) -> bool {
    let t = plain(request);
    match last.verb.as_str() {
        "rolar" | "passar" => rx!(r"\b(?:rol\w+|desc\w+|sob[ei]\w*|scroll|passa\w*|hover)\b").hit(&t),
        "abrir" => !rx!(r"\b(?:abr\w+|entr\w+|vai|va|open|go)\b.*\b(?:e|and|depois|then|pra|para|to)\b|\b(?:clic\w+|escrev\w+|digit\w+|desenh\w+|pesquis\w+|procur\w+|lig[au]\w*|deslig\w+|ativ\w+|desativ\w+|mud\w+|troc\w+|cri[ae]\w*|salv\w+|coloc\w+|poe|adicion\w+|apag\w+|marc\w+|aument\w+|diminu\w+|toc\w+|search|type|write|draw|turn|change|create|save|add|play)\b").hit(&t),
        _ => true,
    }
}

/// Has a word of the request, whatever its ending: "gira" and "Girar", "congela" and "Congelar".
pub fn meant(name: &str, request: &str) -> bool {
    let request = words(request);
    let same = |w: &str, a: &str| {
        w == a && (units(w) > 3 || rx!(r"^\d+$").hit(w)) || units(w) > 4 && units(a) > 4 && prefix(w, 4) == prefix(a, 4)
    };
    words(name).iter().any(|w| request.iter().any(|a| same(w, a)))
}

/// The measures that a sentence speaks of.
fn measured(s: &str) -> Vec<&'static str> {
    let all: [(&str, &Rx); 8] = [
        ("nível", rx!(r"\b(?:nivel|niveis|levels?|lvl|lv)\b")),
        ("tempo em horas", rx!(r"\b(?:horas?|hours?|hrs?|minutos?|minutes?|min|quanto tempo|demora\w*|how long)\b|\d\s?h\b")),
        ("horário", rx!(r"\b(?:que horas|what time|horario)\b|\b(?:as|at) \d{1,2}[:h]\d\d")),
        ("preço", rx!(r"\b(?:precos?|custa\w*|prices?|reais|dolares|dollars?)\b|r\$|\$\s?\d|€")),
        ("tamanho", rx!(r"\b(?:tamanho|size|kb|mb|gb|tb)\b|\d(?:kb|mb|gb|tb)\b")),
        ("avaliação", rx!(r"\b(?:avaliac\w+|ratings?|estrelas|stars)\b")),
        ("FPS", rx!(r"\b(?:fps|quadros por segundo)\b")),
        ("temperatura", rx!(r"\b(?:temperatura|temperature|graus|degrees)\b|°")),
    ];
    all.iter().filter(|(_, r)| r.hit(s)).map(|(name, _)| *name).collect()
}

/// Asked for one measure, answered with another: 58 hours is not a level. None when nothing is wrong, or when the measure was
/// not said.
pub fn swapped(request: &str, says: &str) -> Option<String> {
    let ask = rx!(r"\([^)]*\)").swap(&plain(request), " ");
    let ask = rx!(r"\b(?:nao|not|em vez de|instead of)\s+(?:(?:e|em|o|a|os|as|the|quantas|quantos)\s+)*\w+").swap(&ask, " ");
    let (want, got) = (measured(&ask), measured(&plain(says)));
    if want.is_empty() || got.is_empty() || got.iter().any(|g| want.contains(g)) {
        return None;
    }
    Some(format!("isso é {}, e o pedido é {}", got.join(" e "), want.join(" e ")))
}

/// The number of the answer is written beside another thing, and the thing that was asked about is there without it: 35% is of
/// the mouse, and the question is about the headphones. What to do, or None.
pub fn borrowed(request: &str, says: &str, screen: &str) -> Option<String> {
    let found = rx!(r"\d+(?:[.,:]\d+)*\s?%?").all(says);
    let all: Vec<&str> = found.iter().map(|m| group(m, 0).trim()).collect();
    if all.is_empty() {
        return None;
    }
    let beside: Vec<Rx> = all.iter().map(|m| Rx::new(&format!(r"(?<![\d.,:]){}(?![\d])", escape(m)))).collect();
    let about = rx!(r"\b(?:qual|quem|quant[oa]s?|tem|esta|meu|minha)\b").swap(&plain(request), " ");
    let (mut other, mut mine) = (None, None);
    for l in screen.split('\n').map(str::trim) {
        let Some(m) = rx!(r"^\d+ (?:item|link|opção) (.+?)(?:\s*\[[^\]]*\])*$").caps(l) else {
            if rx!(r"^\d+ (?:texto|campo|escrito) ").hit(l) && all.iter().any(|m| l.contains(m)) {
                return None;
            }
            continue;
        };
        let n = group(&m, 1).to_owned();
        let name = n.split(',').next().unwrap_or("").to_owned();
        let has = beside.iter().any(|m| m.hit(&n));
        if meant(&name, &about) {
            if has {
                return None;
            }
            mine.get_or_insert(name);
        } else if has {
            other = Some(name);
        }
    }
    let (other, mine) = (other?, mine?);
    Some(format!("esse número é de “{other}”, e o pedido é sobre “{mine}”: abra “{mine}” para ver"))
}

/// The first word of the request, after the courtesies.
fn verb_of(ask: &str) -> Option<String> {
    let m = rx!(r"^(?:(?:por favor|pode|agora|ai|me)[ ,]+)*([a-z]+)").caps(ask.trim())?;
    Some(group(&m, 1).to_owned())
}

/// The one of the families of words that this verb is in.
fn family<'a>(all: &[&'a str], verb: &str) -> Option<Vec<&'a str>> {
    let of = |f: &&&str| f.split('|').any(|s| begins(verb, s));
    all.iter().find(of).map(|f| f.split('|').collect())
}

/// `^stem[a-z]*$`. A stem that ends in "$" is the whole word: "para" is to stop, and "parabéns" is not.
fn begins(word: &str, stem: &str) -> bool {
    if let Some(all) = stem.strip_suffix('$') {
        return word == all;
    }
    word.strip_prefix(stem).is_some_and(|r| r.bytes().all(|b| b.is_ascii_lowercase()))
}

fn first_letters(s: &str) -> &str {
    &s[..s.bytes().take_while(u8::is_ascii_lowercase).count()]
}

/// Something that is pressed, and not only read or written in.
fn pressable(s: &Spot) -> bool {
    matches!(s.kind.as_str(), "botão" | "item" | "menu" | "opção")
}

/// "congelar" and "descongelar", "mute" and "unmute".
fn undoes(a: &str, b: &str) -> bool {
    let of = |long: &str, short: &str| units(short) > 3 && ["des", "un", "dis"].iter().any(|p| long.strip_prefix(p) == Some(short));
    of(b, a) || of(a, b)
}

/// The button that was clicked turned into its opposite, "Silenciar" into "Reativar": the program itself says that it is done.
/// The new name, or None. The `Turned` of the C# that compares two looks; the other one is [`crate::proofs::turned`].
pub fn flipped(before: Option<&Sight>, now: Option<&Sight>, clicked: &str) -> Option<String> {
    let (before, now) = (before?, now?);
    let had = words(clicked);
    let first = had.first()?;
    let left = before.spots.iter().any(|s| s.name == clicked && pressable(s)) && !now.spots.iter().any(|s| s.name == clicked);
    if before.app != now.app || before.title != now.title || !left {
        return None;
    }
    let new = |s: &&Spot| pressable(s) && !before.spots.iter().any(|b| b.name == s.name);
    let came: Vec<&Spot> = now.spots.iter().filter(new).collect();
    if let Some(s) = came.iter().find(|s| words(&s.name).first().is_some_and(|w| undoes(first, w))) {
        return Some(s.name.clone());
    }
    let [one] = came.as_slice() else { return None };
    let has = words(&one.name);
    (had.len() > 1 && has.len() > 1 && has[0] != had[0] && has.last() == had.last()).then(|| one.name.clone())
}

/// The name of a switch without how it is, and how it is: 1 on, -1 off, 0 when it does not say.
fn switch(s: &Spot) -> (String, i32) {
    let tail = rx!(r":\s*(\w+)$").caps(&s.name).map_or("", |m| m.get(1).map_or("", |g| g.as_str()));
    let says = plain(&format!("{} {} {tail}", s.mark.as_deref().unwrap_or(""), s.value));
    let state = rx!(r"\b(?:(ligad[oa]|ativad[oa]|marcad[oa]|on|checked)|(desligad[oa]|desativad[oa]|desmarcad[oa]|off|unchecked))\b").caps(&says);
    let state = state.map_or(0, |m| if m.get(1).is_some() { 1 } else { -1 });
    (whole(&rx!(r":\s*\w+$").swap(&s.name, "")), state)
}

/// "Desconecta o fone bluetooth" is about the headset: turning Bluetooth off reaches it too, and everything else with it. Is
/// there, among the names, one that has the thing the request speaks of first, while the one that was changed does not?
pub fn wider(changed: &str, request: &str, names: &[&str]) -> Option<String> {
    let ask = words(request);
    let off = rx!(r"^(?:deslig|desconect|desativ|desabilit|silenci|paus|desmarc|remov|tir[ae]|solt|disconnect|disabl|turn|mute)");
    let loose = rx!(r"^(?:meu|minha|meus|minhas|esse|essa|este|esta|dos|das|som|the|off|this|that|aviso|avisos|notificac\w*)$");
    let at = ask.iter().position(|w| off.hit(w))?;
    // A word that was already said before the verb is not the thing.
    let thing = ask.iter().find(|w| ask.iter().position(|x| x == *w) > Some(at) && units(w) > 2 && !loose.hit(w))?;
    let has = |n: &str| words(n).contains(thing);
    if has(changed) {
        return None;
    }
    names.iter().find(|n| **n != changed && has(n)).map(|n| (*n).to_owned())
}

/// Asked for less, clicked on "Diminuir letra", and "Letra: 18" became "Letra: 16": the screen itself shows that it went the
/// right way. The line as it is now, or None. When the request says how much, only that much counts.
pub fn stepped(before: Option<&Sight>, now: Option<&Sight>, request: &str, clicked: &str) -> Option<String> {
    let (before, now) = (before?, now?);
    if clicked.is_empty() || before.app != now.app || before.title != now.title {
        return None;
    }
    let less = rx!(r"\b(?:diminu|abaix|baix(?:a|ar|e)\b|reduz|encurt|decreas|lower|reduce)\w*");
    let more = rx!(r"\b(?:aument|sub(?:a|ir)\b|sobe|elev|increas|raise)\w*");
    let (ask, did) = (plain(request), plain(clicked));
    let down = less.hit(&ask);
    let far = rx!(r"\b(?:minimo|maximo|bem|muito|metade|dobro|tudo|min|max|half|double)\b").hit(&ask);
    if down == more.hit(&ask) || !(if down { less } else { more }).hit(&did) || far {
        return None;
    }
    // The whole line, the name, how much and of what.
    type Row = (String, String, f64, String);
    let read = |s: &Sight| -> Vec<Row> {
        let all = s.texts.iter().chain(s.spots.iter().map(|x| &x.name));
        let row = |t: &String| {
            let m = rx!(r"^(\p{L}[\p{L} ]*?)\s*[: ]\s*(\d+(?:[.,]\d+)?)\s?(\p{L}{1,3}|%)?$").caps(t.trim())?;
            let much = group(&m, 2).replace(',', ".").parse().ok()?;
            Some((group(&m, 0).to_owned(), whole(group(&m, 1)), much, group(&m, 3).to_owned()))
        };
        // A text of the window is also a thing in it: written twice, it is still one line.
        let mut l: Vec<Row> = Vec::new();
        for r in all.filter_map(row) {
            if !l.contains(&r) {
                l.push(r);
            }
        }
        l
    };
    let (old, mut found) = (read(before), None);
    let asked = rx!(r"\d+(?:[.,]\d+)?").caps(&ask).and_then(|m| group(&m, 0).replace(',', ".").parse::<f64>().ok());
    for (line, name, b, unit) in read(now) {
        let mut was = old.iter().filter(|o| o.1 == name && o.3 == unit);
        let (Some((_, _, a, _)), None) = (was.next(), was.next()) else { continue };
        if *a == b || !words(&name).iter().any(|w| units(w) > 2 && (did.contains(w.as_str()) || ask.contains(w.as_str()))) {
            continue;
        }
        let back = if down { b > *a } else { b < *a };
        if back || asked.is_some_and(|much| much != b) || found.is_some() {
            return None;
        }
        found = Some(line);
    }
    found
}

/// Asked to renew, clicked on "Renovar por 14 dias", the button is gone and "Devolver até 03/01" became "Devolver até 17/01":
/// the date that moved ahead is the proof. That line, or None.
pub fn later(before: Option<&Sight>, now: Option<&Sight>, request: &str, clicked: &str) -> Option<String> {
    let (before, now) = (before?, now?);
    if clicked.is_empty() || before.app != now.app || before.title != now.title || now.spots.iter().any(|x| x.name == clicked) {
        return None;
    }
    let ahead = rx!(r"\b(renov|prorrog|estend|prolong|adi(?=[aoe]r?\b)|renew|exten|postpon|snooz)\w*");
    let (ask, did) = (plain(request), plain(clicked));
    if group(&ahead.caps(&ask)?, 1) != group(&ahead.caps(&did)?, 1) {
        return None;
    }
    let says: Vec<String> = rx!(r"\d+").all(&did).iter().map(|m| group(m, 0).to_owned()).collect();
    if rx!(r"\d+").all(&ask).iter().any(|m| !says.iter().any(|n| n == group(m, 0))) {
        return None;
    }
    // The line without the date, and the day of the year, near enough to know which one comes first.
    let day = rx!(r"\b(\d{1,2})/(\d{1,2})(?:/\d{2,4})?\b");
    let read = |t: &str| {
        let m = day.all(t);
        let at = |i| group(&m[0], i).parse::<i32>().ok();
        (m.len() == 1).then(|| Some((day.swap(t, "#"), at(1)? + 31 * at(2)?))).flatten()
    };
    let (old, all) = (written(before), written(now));
    all.iter().find_map(|t| {
        let (rest, to) = read(t)?;
        let mut was = old.iter().filter(|x| *x != t).filter_map(|x| read(x).filter(|r| r.0 == rest).map(|r| (x, r.1)));
        let (Some((x, from)), None) = (was.next(), was.next()) else { return None };
        (!all.contains(x) && (1..186).contains(&(to - from + 372).rem_euclid(372))).then(|| t.clone())
    })
}

/// What is written in a window. A real screen gives each text in both places, and it is still one line.
fn written(s: &Sight) -> Vec<String> {
    let mut l: Vec<String> = s.spots.iter().map(|x| x.name.trim().to_owned()).collect();
    for t in &s.texts {
        if !l.iter().any(|x| x == t.trim()) {
            l.push(t.trim().to_owned());
        }
    }
    l
}

/// "Cancelar inscrição" was pressed and a page called "Cancelar inscrição" opened with that same button in it: it is asking
/// to confirm, and nothing was done yet. The name of the button, or None. Pressed a second time, it is not waiting any more.
pub fn again(past: &str, screen: &str) -> Option<String> {
    let all = rx!(r#"(?m)^\s*(?:clicar|duplo)(?: \d+)? "([^"]+)""#).all(past);
    let x = group(all.last()?, 1);
    if all.iter().filter(|m| group(m, 1) == x).count() > 1 || words(x).len() < 2 {
        return None;
    }
    let name = screen.split('\n').next().unwrap_or("");
    let there = || Rx::new(&format!(r"(?m)^\s*\d+ botão {}\s*$", escape(x))).hit(screen);
    (name.starts_with("Janela: ") && plain(name).contains(plain(x).as_str()) && there()).then(|| x.to_owned())
}

/// "Confirmar pedido" came up along the way and nobody pressed it: what the page tells is what will happen, and not what
/// happened. The name of the button, or None.
pub fn sure(request: &str, past: &str, start: Option<&str>, screen: &str) -> Option<String> {
    if asked(request) || pressed(past).is_empty() || rx!(r"\b(?:nao|sem|not|without|don't) (?:\w+ )?confirm").hit(&plain(request)) {
        return None;
    }
    let all = rx!(r"(?m)^\s*\d+ botão ((?:Confirmar|Confirm)\b[^\[\]\r\n]{0,40}?)\s*$").all(screen);
    let first = |n: &str| Rx::new(&format!(r"(?m)^\s*\d+ botão {}\s*$", escape(n))).hit(start.unwrap_or(""));
    all.iter().map(|m| group(m, 1).trim()).find(|n| !clicked(past, n) && !first(n)).map(str::to_owned)
}

/// The button that keeps what is out of sight, when nothing in the window shares a word with the request. None when something
/// does.
pub fn more<'a>(seen: &'a Sight, request: &str) -> Option<&'a Spot> {
    let long = |l: Vec<String>| l.into_iter().filter(|w| units(w) > 4).map(|w| w.chars().take(5).collect::<String>()).collect::<Vec<_>>();
    let (ask, mut one) = (long(words(request)), None);
    for x in seen.spots.iter().filter(|x| !x.off && !x.name.is_empty() && matches!(x.kind.as_str(), "botão" | "menu" | "link")) {
        let p = plain(&x.name);
        let p = p.trim_matches([' ', '.', '…']);
        if rx!(r"^(?:(?:mais|outras|ver mais)(?: opcoes| acoes| ferramentas)?|menu|opcoes|ferramentas|(?:more|other)(?: options| actions| tools)?|options|tools)$").hit(p) {
            one = one.or(Some(x));
        } else if long(words(p)).iter().any(|w| ask.contains(w)) {
            return None;
        }
    }
    one
}

/// "Quantos alunos faltaram?", with "Matriculados: 28" and "Presentes hoje: 25" on the screen: who is missing is the
/// difference, and a small AI takes the number of another line. The answer, or None when the screen says it by itself or
/// there is more than one way to count.
pub fn absent(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let missing = rx!(r"\b(?:quant[oa]s?|how many)\b.*\b(?:falt(?:ou|aram|am|a)|nao (?:veio|vieram|foi|foram|apareceu|apareceram)|ausentes?|absent|missing|did(?:n't| not) (?:come|show up))\b");
    if !missing.hit(&t) || rx!(r"\b(?:dias?|horas?|minutos?|semanas?|meses|para|pra|days?|hours?|minutes?)\b").hit(&t) {
        return None;
    }
    let (mut all, mut came) = (None, None);
    for m in rx!(r"(?m)^\s*(?:\d+ )?(?:texto|item) (\p{L}[\p{L} ]*?): (\d{1,6})\s*$").all(screen) {
        let (n, v) = (plain(group(&m, 1)), group(&m, 2).parse::<u32>().ok()?);
        let side = if rx!(r"\b(?:falt|ausen|absen|missing)").hit(&n) {
            return None;
        } else if rx!(r"\b(?:matriculad|inscrit|convidad|esperad|total|enrolled|registered|invited|expected)").hit(&n) {
            &mut all
        } else if rx!(r"\b(?:present|compareceram|vieram|chegaram|attended|came)").hit(&n) {
            &mut came
        } else {
            continue;
        };
        if side.replace((group(&m, 1).to_owned(), v)).is_some() {
            return None;
        }
    }
    let ((all, a), (came, c)) = (all?, came?);
    (c <= a).then(|| format!("{}: {} {a}, {} {c}", a - c, lower(&all), lower(&came)))
}

/// "Vegetariano" was chosen, and "Comida: Sem restrição" is now "Comida: Vegetariano". When it judged the request done and
/// quoted a line that is not there, this is the line it should have quoted. None when no field took what was chosen.
pub fn took(past: &str, start: Option<&str>, screen: &str) -> Option<String> {
    const FIELD: &str = r"(?m)^\s*\d+ (?:botão|texto|campo|lista|item) ";
    let (start, last) = (start.filter(|s| !s.is_empty())?, past.trim().split('\n').next_back()?);
    let act = rx!(r#"^\s*clicar(?: \d+)? "([^"]+)"(?!.* -> (?:falhou|não fiz|não repeti))"#).caps(last)?;
    let (chose, safe) = (group(&act, 1).trim(), escape(group(&act, 1).trim()));
    Rx::new(&format!(r"{FIELD}(\p{{L}}[\p{{L}} ]*): {safe}\s*$")).all(screen).iter().find_map(|m| {
        let (name, own) = (group(m, 1), escape(group(m, 1)));
        let had = Rx::new(&format!("{FIELD}{own}: ")).hit(start) && !Rx::new(&format!(r"(?m){own}: {safe}\s*$")).hit(start);
        had.then(|| format!("{name}: {chose}"))
    })
}

/// A switch that the request names is now the way it was asked to be, and the click is what did it. Its name, or None.
pub fn switched(before: Option<&Sight>, now: Option<&Sight>, request: &str) -> Option<String> {
    let (before, now, want) = (before?, now?, toward(request));
    if want == 0 || before.app != now.app {
        return None;
    }
    let names: Vec<&str> = before.spots.iter().map(|b| b.name.as_str()).collect();
    let turned = |s: &&Spot| {
        let (name, state) = switch(s);
        let was = |b: &Spot| b.kind == s.kind && switch(b) == (name.clone(), -want);
        let named = units(&name) > 2 && meant(&name, request);
        state == want && named && wider(&s.name, request, &names).is_none() && before.spots.iter().any(was)
    };
    now.spots.iter().find(turned).map(|s| rx!(r":\s*\w+$").swap(&s.name, "").trim().to_owned())
}

/// To undo leaves nothing to show for it: what was done is just gone. The command by that name went through and the same window
/// changed.
pub fn undone(request: &str, last: Option<&Step>, before: Option<&Sight>, now: Option<&Sight>) -> bool {
    let (Some(last), Some(before), Some(now)) = (last, before, now) else { return false };
    let asked = rx!(r"^(?:por favor |pode )?(?:desfaz|desfaca|desfazer|undo)\b(?!.*\b(?:tudo|todas|todos|tres|duas|dois|\d+|all)\b)");
    if before.app != now.app || before.title != now.title || !asked.hit(&whole(request)) {
        return false;
    }
    let did = whole(&last.target);
    let command = match last.verb.as_str() {
        "clicar" => rx!(r"^(?:desfazer|undo)\b").hit(&did),
        "tecla" => did.replace(' ', "") == "ctrl+z",
        _ => false,
    };
    command && mark(before) != mark(now)
}

/// The window that asked "are you sure?" was answered with the very button of the request, and it is gone along with its
/// question. Nothing else is left to prove: what was removed or left does not show.
pub fn confirmed(request: &str, last: Option<&Step>, before: Option<&Sight>, now: Option<&Sight>) -> bool {
    const FINALS: [&str; 9] = [
        "sai|sair|saia|leave|exit|quit",
        "tir|remov|apag|exclu|delet|remove|delete|erase",
        "bloque|block",
        "cancel",
        "encerr|termin|end|finish",
        "desconect|disconnect",
        "desinstal|uninstall",
        "esvazi|empty",
        "restaur|restore",
    ];
    let (Some(last), Some(before), Some(now)) = (last, before, now) else { return false };
    if last.verb != "clicar" || now.shut.is_some() || now.spots.is_empty() || !single(request) || asked(request) {
        return false;
    }
    let did = whole(&last.target);
    let Some(of) = verb_of(&plain(request)).and_then(|v| family(&FINALS, &v)) else { return false };
    if did.is_empty() || !of.iter().any(|s| begins(first_letters(&did), s)) {
        return false;
    }
    let refuses = |s: &Spot| {
        let n = whole(&s.name);
        s.kind == "botão" && rx!(r"^(?:cancelar|cancel|nao|no|manter|keep)\b").hit(&n) && !n.starts_with(&did)
    };
    let doubts = |w: &Sight| w.spots.iter().any(refuses);
    doubts(before) && before.spots.len() <= 8 && !doubts(now) && !now.spots.iter().any(|s| whole(&s.name) == did)
}

/// What can still be opened on this screen without leaving it, closing it or destroying anything.
pub fn doors(seen: &Sight, past: &dyn Fn(&str) -> bool) -> Vec<String> {
    static ASKED: LazyLock<Rx> = LazyLock::new(|| Rx::new(RISKY));
    let mut l: Vec<String> = Vec::new();
    for x in &seen.spots {
        let (n, p) = (x.name.trim(), plain(x.name.trim()));
        let opens = matches!(x.kind.as_str(), "menu" | "botão" | "item" | "aba" | "link");
        if x.off || !(2..=60).contains(&units(n)) || !opens || past(n) || l.iter().any(|had| had == n) {
            continue;
        }
        if rx!(r"^(?:sair|fechar|cancelar|voltar|minimizar|maximizar|restaurar|encerrar|desfazer|exit|close|cancel|back|quit|leave|minimize|maximize|restore|undo)\b").hit(&p) || ASKED.hit(&p) {
            continue;
        }
        l.push(n.to_owned());
        if l.len() == 30 {
            break;
        }
    }
    l
}

/// A line like "Idioma, Português" is a setting with its value: it opens where the value is changed. Is there one here that
/// nobody opened?
pub fn settings(seen: &Sight, past: &dyn Fn(&str) -> bool) -> bool {
    doors(seen, past).iter().any(|n| rx!(r"^[^,:]{2,34}[,:] [^,]{1,24}$").hit(n))
}

/// This very name was clicked, and the click went through. "Girar" is not "Girar 90° para a direita".
pub(crate) fn clicked(past: &str, name: &str) -> bool {
    let name = escape(name.trim());
    Rx::new(&format!(r#"(?m)^(?i:(?:clicar|duplo)(?: \d+)? "{name}"(?! -> (?:falhou|não fiz|não repeti)))"#)).hit(past)
}

/// The lines of the screen that a proof talks about: small models join two or three with ";" or a new line. None when one of
/// them is not a line of the screen.
fn cited(proof: &str, screen: &str) -> Option<Vec<String>> {
    let body = |l: &str| whole(&rx!(r"^\d+ (?:item|texto|menu|botão|aba|link|opção|caixa|campo|lista|imagem|escrito)\s+").swap(l.trim(), ""));
    let bare = |l: &str| rx!(r"(?:\s*\[[^\]]*\])+$").swap(l, "").trim().to_owned();
    let rows: Vec<(&str, String)> = screen.split('\n').map(|r| (r, body(r))).collect();
    let mut l = Vec::new();
    for p in rx!(r"\s*[;\n]\s*").split(proof).into_iter().map(body).filter(|p| !p.is_empty()) {
        let row = rows.iter().find(|r| r.1 == p);
        let row = row.or_else(|| rows.iter().find(|r| !r.1.is_empty() && bare(&r.1) == bare(&p)))?;
        l.push(row.0.trim().to_owned());
    }
    (!l.is_empty()).then_some(l)
}

/// Everything it shows as proof can still be clicked, or was already like that before anything was done. What is missing, or
/// None.
pub fn unmoved(request: &str, past: &str, proof: &str, screen: &str, start: Option<&str>) -> Option<String> {
    if asked(request) || asks(request) {
        return None;
    }
    let cited = cited(proof, screen)?;
    let tail = |l: &str| rx!(r"^\d+ \S+ ").swap(l, "");
    let still = |l: &String| match rx!(r"^\d+ (?:menu|botão|opção|link) ([^=\[\]]+)$").caps(l) {
        Some(m) => !clicked(past, group(&m, 1)),
        None => false,
    };
    if cited.iter().all(still) {
        return Some(format!("“{}” ainda dá para clicar, e não é o resultado", tail(&cited[0])));
    }
    let bare = |l: &str| whole(&rx!(r"^\d+\s+").swap(l.trim(), ""));
    let was: Vec<String> = start?.split('\n').filter(|l| !l.trim().is_empty()).map(bare).collect();
    for l in &cited {
        if !was.contains(&bare(l)) {
            return None;
        }
        // It may have been the way the person wants from the start.
        let set = rx!(r"\[(?:lig|ativ|marc|selec|deslig|desativ|desmarc)\w*\]\s*$").hit(l);
        if set && meant(&rx!(r"^\d+ \S+ |\s*\[[^\]]*\]").swap(l, ""), request) {
            return None;
        }
    }
    Some(format!("“{}” já estava na tela antes de começar: falta fazer o pedido", tail(&cited[0])))
}

/// What is given as proof is an option that is chosen, but nobody chose it here and the request does not speak of it: that is
/// only how things were before.
pub fn untaken(request: &str, past: &str, proof: &str, screen: &str) -> Option<String> {
    if asked(request) {
        return None;
    }
    let m = rx!(r"^(?:\d+ )?(?:opção |caixa )?([^\[\];]+?) \[(?:selecionad|marcad)[ao]\]\.?$").caps(proof.trim())?;
    let n = group(&m, 1).trim();
    let there = Rx::new(&format!(r"(?m)^\s*\d+ (?:opção|caixa) {} \[", escape(n)));
    if !there.hit(screen) || clicked(past, n) || rx!(r"\b(?:tecla|ponto|arrastar) ").hit(past) || meant(n, request) {
        return None;
    }
    let ask = words(request);
    if words(n).iter().any(|w| ask.contains(w) && (units(w) > 2 || rx!(r"\d").hit(w))) {
        return None;
    }
    Some(format!("“{}” já estava assim, e ninguém escolheu nada ainda", short(n, 50)))
}

/// How long ago, in minutes, when a line says it: "hoje 11:20", "ontem", "há 3 h", "12 min ago". None when it says nothing.
pub fn ago(text: &str, now: Moment) -> Option<f64> {
    let t = plain(text);
    let today = now.seconds_of_day() as f64 / 60.0;
    let clock = match rx!(r"(?<!\d)([01]?\d|2[0-3])(?::|h)([0-5]\d)(?!\d)").caps(&t) {
        Some(c) => today - group(&c, 1).parse::<f64>().ok()? * 60.0 - group(&c, 2).parse::<f64>().ok()?,
        None => today - 720.0,
    };
    if rx!(r"\b(?:agora|just now)\b").hit(&t) {
        return Some(0.0);
    }
    if let Some(m) = rx!(r"\b(?:ha )?(\d+|um|uma) ?(s|seg\w*|min\w*|h|horas?|hours?|dias?|days?|semanas?|weeks?|mes|meses|months?|anos?|years?)\b(?: atras| ago)?").caps(&t) {
        if rx!(r"\bha \d|\bha uma?\b|\batras\b|\bago\b").hit(&t) {
            let n = group(&m, 1).parse::<i32>().map_or(1.0, f64::from);
            let u = group(&m, 2);
            let is = |s: &str| u.starts_with(s);
            return Some(match () {
                () if is("sem") || is("w") => n * 10080.0,
                () if is("s") => n / 60.0,
                () if is("min") => n,
                () if is("h") => n * 60.0,
                () if is("d") => n * 1440.0,
                () if is("me") || is("mo") => n * 43200.0,
                () => n * 525_600.0,
            });
        }
    }
    if rx!(r"\b(?:hoje|today)\b").hit(&t) {
        Some(clock)
    } else if rx!(r"\b(?:anteontem)\b").hit(&t) {
        Some(clock + 2880.0)
    } else if rx!(r"\b(?:ontem|yesterday)\b").hit(&t) {
        Some(clock + 1440.0)
    } else {
        None
    }
}

/// The newest line of a list that tells the time of each one in the way people say it. Every line has to tell it, and the
/// answer has to be about one of them.
pub fn freshest(says: &str, screen: &str, now: Moment) -> Option<String> {
    let say = plain(says);
    let (mut one, mut best) = (None, f64::MAX);
    let (mut named, mut tie, mut n) = (false, false, 0);
    for m in rx!(r"(?m)^\s*(?:\d+ )?(?:item|texto) (.+?)\s*(?:\[[^\]]*\])?\s*$").all(screen) {
        let l = group(&m, 1);
        let Some(a) = ago(l, now) else {
            if group(&m, 0).contains("item ") {
                return None;
            }
            continue;
        };
        n += 1;
        let who = whole(l.split(',').next().unwrap_or(""));
        named |= units(&who) > 1 && Rx::new(&format!(r"\b{}\b", escape(&who))).hit(&say);
        if a == best {
            tie = true;
        } else if a < best {
            (best, one, tie) = (a, Some(l.to_owned()), false);
        }
    }
    one.filter(|_| n >= 2 && named && !tie)
}

/// Asked to open one of the things of a list, and the proof is the line of the list itself, that nobody clicked. Its name, or
/// None.
pub fn shut(request: &str, past: &str, proof: &str, screen: &str) -> Option<String> {
    let opens = rx!(r"^\s*(?:(?:por favor|pode|agora|me)[ ,]+)*(?:abr\w*|entr\w*|toc(?:a|ar|que)|open|play)\b").hit(&plain(request));
    if !opens || rx!(r"(?m)^(?:tecla|ponto|abrir) ").hit(past) {
        return None;
    }
    let m = rx!(r"^(?:\d+ )?(?:item|link|menu) ([^=\[\]]+)$").caps(proof.trim())?;
    let n = group(&m, 1).trim();
    let there = Rx::new(&format!(r"(?m)^\s*\d+ (?:item|link|menu) {}\s*$", escape(n)));
    (there.hit(screen) && !clicked(past, n)).then(|| n.to_owned())
}

/// Asked to remove, to block, to send: while the button that does it is there and nobody pressed it, nothing was done,
/// whatever is said about the screen. A key may have done it, so then this does not know. The name of the button, or None.
pub fn waiting(request: &str, past: &str, screen: &str) -> Option<String> {
    const ACTS: [&str; 11] = [
        "tir|remov|apag|exclu|delet|remove|delete|erase",
        "bloque|block",
        "silenc|mut",
        "arquiv|archiv",
        "imprim|print",
        "public|post",
        "envi|mand|send",
        "para$|pare$|parar$|parer$|stop",
        "adicion|acrescent|inclu|coloc|bota$|botar$|poe$|ponha$|por$|add$|put$",
        "aceit|accept",
        "recus|declin|reject",
    ];
    let t = whole(request);
    if asked(request) || rx!(r"(?m)^(?:tecla|ponto|arrastar) ").hit(past) || rx!(r"\b(?:foto|print|captura|screenshot|selfie)\b").hit(&t) {
        return None;
    }
    let of = family(&ACTS, &verb_of(&t)?)?;
    let asked_of = words(&t);
    let mut one = None;
    let all = format!("{screen}\n{past}");
    for m in rx!(r#"(?m)^\s*(?:\d+ (?:menu|botão|link) (.+?)\s*$|(?:clicar|duplo)(?: \d+)? "([^"]+)")"#).all(&all) {
        let was = m.get(2).is_some();
        let n = group(&m, if was { 2 } else { 1 }).trim();
        if n.contains('[') || !of.iter().any(|s| begins(first_letters(&plain(n)), s)) {
            continue;
        }
        if was {
            return None;
        }
        // To put something somewhere ends only in the button that puts it there, and not in any other that adds.
        let first = plain(n);
        let place = || words(n).iter().any(|w| units(w) > 3 && w != first_letters(&first) && asked_of.contains(w));
        if of[0] != "adicion" || place() {
            one.get_or_insert_with(|| n.to_owned());
        }
    }
    one
}

/// Asked to turn something off, and the switch that speaks of it is still on, or the other way round. A name that already says
/// no, like "Silenciar", works backwards. None when nothing on the screen says so.
pub fn contrary(request: &str, screen: &str) -> Option<String> {
    let (way, one) = side(request, screen, "opção");
    (way < 0).then(|| format!("“{}” ainda está do lado contrário ao pedido", short(&one, 50)))
}

/// The one switch that speaks of what was asked, and its name: 1 when it is as the person wants, -1 when it is the other way, 0 when
/// there is none, or more than one. `kinds` is what counts as a switch. `Wits.Side_`.
pub(crate) fn side(request: &str, screen: &str, kinds: &str) -> (i32, String) {
    let none = (0, String::new());
    if !single(request) {
        return none;
    }
    let t = plain(request);
    let mut want = toward(request);
    if want == 0 && rx!(r"\b(?:tir(?:a|e|ar)|remov\w*|par(?:a|e|ar) (?:de|com)|nao quero|remove|stop|ocult\w*|escond\w*|hide)\b").hit(&t) {
        want = -1;
    }
    let shows = rx!(r"^(?:(?:por favor|pode|agora)[ ,]+)*(?:mostr(?:a|e|ar)|exib(?:e|a|ir)|show)\b(?! (?:me|qual|quais|quanto|onde)\b)");
    if want == 0 && shows.hit(t.trim()) {
        want = 1;
    }
    if want == 0 {
        return none;
    }
    let ask = words(&t);
    let (mut one, mut on, mut tie) = (None, false, false);
    let (mut best, mut first) = (0, usize::MAX);
    for m in Rx::new(&format!(r"(?m)^\s*\d+ {kinds} (.+?) \[(ligado|marcada|desligado|desmarcada)\]")).all(screen) {
        let (mut same, mut at) = (0, usize::MAX);
        for w in words(group(&m, 1)) {
            if units(&w) < 3 || is_in(&w, "da das do dos para com que na nas no nos ativar desativar ligar the and for turn") {
                continue;
            }
            let alike = |x: &String| *x == w || units(x) > 4 && units(&w) > 4 && prefix(x, 5) == prefix(&w, 5);
            if let Some(i) = ask.iter().position(alike) {
                same += 1;
                at = at.min(i);
            }
        }
        if same == 0 {
            continue;
        }
        tie |= same == best && at == first;
        if same < best || same == best && at >= first {
            continue;
        }
        (best, first, tie) = (same, at, false);
        one = Some(group(&m, 1).to_owned());
        on = !group(&m, 2).starts_with("des");
    }
    let Some(one) = one.filter(|_| !tie) else { return none };
    if toward(&one) < 0 || rx!(r"^(?:sem|nao|no|without|hide|ocultar|bloquear)\b").hit(&plain(&one)) {
        on = !on;
    }
    (if on == (want > 0) { 1 } else { -1 }, one)
}

/// The request names a value, "14h" or "20%", and the button with exactly that name is on the screen, not pressed yet. Its
/// name, or None.
pub fn value(request: &str, past: &str, screen: &str) -> Option<String> {
    if asked(request) || asks(request) {
        return None;
    }
    let ask = format!(" {} ", rx!(r"\s+").swap(&plain(request), " "));
    let rows = rx!(r"(?m)^\s*\d+ (?:botão|opção|item|link) ([^\[\]\r\n]{2,20}?)\s*$").all(screen);
    let mut names = rows.iter().map(|m| group(m, 1).trim());
    let said = |n: &str| {
        let p = plain(n);
        let mixed = rx!(r"\d").hit(&p) && rx!(r"[^\d\s]").hit(&p);
        mixed && Rx::new(&format!(r"(?<![\w,.]){}(?![\w,.])", escape(&p))).hit(&ask)
    };
    names.find(|&n| said(n) && !clicked(past, n)).map(str::to_owned)
}

/// "The second song of this list": 2. 0 is when the request does not count.
pub fn nth(request: &str) -> usize {
    let t = plain(request);
    if !rx!(r"\b(?:list\w*|fila|resultados?|dess[ae]s?|dest[ae]s?|aqui|da pagina|results?|here|these|this)\b").hit(&t) {
        return 0;
    }
    if rx!(r"\bsegunda (?:feira|as|de manha|a tarde)\b|\bquarta (?:feira|as)\b").hit(&t) {
        return 0;
    }
    let order = [
        rx!(r"^(?:\S+ ){1,4}?(?:[oa]|the) (?:primeir[oa]|first) [a-z]{3,}"),
        rx!(r"^(?:\S+ ){1,4}?(?:[oa]|the) (?:segund[oa]|second) [a-z]{3,}"),
        rx!(r"^(?:\S+ ){1,4}?(?:[oa]|the) (?:terceir[oa]|third) [a-z]{3,}"),
        rx!(r"^(?:\S+ ){1,4}?(?:[oa]|the) (?:quart[oa]|fourth) [a-z]{3,}"),
        rx!(r"^(?:\S+ ){1,4}?(?:[oa]|the) (?:quint[oa]|fifth) [a-z]{3,}"),
    ];
    order.iter().position(|r| r.hit(&t)).map_or(0, |i| i + 1)
}

/// The one the request counts to was opened from the list, and the window now carries its name.
pub fn reached(request: &str, last: Option<&Step>, before: Option<&Sight>, now: Option<&Sight>) -> bool {
    let (Some(last), Some(before), Some(now)) = (last, before, now) else { return false };
    let n = nth(request);
    if n == 0 || !matches!(last.verb.as_str(), "clicar" | "duplo") || now.shut.is_some() || !single(request) || asks(request) {
        return false;
    }
    let opens = rx!(r"^(?:(?:por favor|pode|agora|me)[ ,]+)*(?:toc|abr|ouv|assist|entr|play|open|watch)[a-z]*\b");
    let items: Vec<&Spot> = before.spots.iter().filter(|s| s.kind == "item").collect();
    if !opens.hit(&whole(request)) || items.len() < n.max(2) {
        return false;
    }
    let name = items[n - 1].name.trim();
    let head = whole(name.split(',').next().unwrap_or(""));
    units(&head) > 1
        && whole(&last.target) == plain(name)
        && plain(&now.title).contains(&head)
        && !plain(&before.title).contains(&head)
}

/// The last click only opened a list to choose from: every choice is new on the screen, and seeing the wanted one there is not
/// having chosen it. What to say, or None.
pub fn choosing(request: &str, last: Option<&Step>, before: Option<&Sight>, now: Option<&Sight>) -> Option<String> {
    let (last, before, now) = (last?, before?, now?);
    if last.verb != "clicar" || now.shut.is_some() || asked(request) || asks(request) {
        return None;
    }
    let did = last.target.trim();
    let ends = rx!(r"^(?:salvar|aplicar|ok|enviar|conclu|confirm|pronto|fechar|voltar|cancelar|save|apply|send|done|close|back|cancel)");
    if did.is_empty() || ends.hit(&plain(did)) {
        return None;
    }
    let was = before.spots.iter().any(|s| s.name == did && matches!(s.kind.as_str(), "item" | "botão" | "menu"));
    if !was || now.spots.iter().any(|s| s.name == did && s.kind != "texto") {
        return None;
    }
    let value = did.rfind(", ").map(|comma| whole(&did[comma + 2..]));
    let (mut picks, mut rows, mut old) = (0, 0, false);
    for s in &now.spots {
        if s.name.is_empty() || before.spots.iter().any(|b| b.name == s.name) {
            continue;
        }
        match s.kind.as_str() {
            "opção" => picks += 1,
            "item" | "botão" | "link" | "menu" => {
                rows += 1;
                old |= value.as_ref().is_some_and(|v| whole(&s.name) == *v);
            }
            _ => {}
        }
    }
    let opened = picks > 1 || rows > 1 && old;
    opened.then(|| format!("isso só abriu as opções de “{}”: falta escolher a que foi pedida", short(did, 50)))
}

/// The request is to take something away, or not to do it.
pub(crate) fn against(request: &str) -> bool {
    rx!(r"\b(?:nao|sem|tir\w*|remov\w*|deslig\w*|desativ\w*|desmarc\w*|par(?:a|e|ar) de|ocult\w*|escond\w*|cancel\w*|without|don't|not|remove|disable|uncheck|hide|turn off|stop)\b").hit(&plain(request))
}

/// Every word of the name that says something is in the request. How many there were.
pub fn matched(name: &str, request: &str) -> usize {
    let (ask, mut n) = (words(request), 0);
    for w in words(name) {
        if rx!(r"^(?:[ao]s?|n?[ao]s?|d[aeo]s?|em|com|e|the|of|in|to)$").hit(&w) {
            continue;
        }
        if !ask.iter().any(|x| *x == w || units(x) > 4 && units(&w) > 4 && prefix(x, 5) == prefix(&w, 5)) {
            return 0;
        }
        n += 1;
    }
    n
}

/// A verb without its ending, enough to tell "regar", "rega" and "regando" as the same, "apague" and "apagar", and
/// "exclui" and "excluir".
pub(crate) fn root(verb: &str) -> String {
    let r = rx!(r"(?:ando|endo|indo|ar|er|ir|ou|a|e|o)$").swap(verb, "");
    let r = rx!(r"qu$").swap(&rx!(r"gu$").swap(&r, "g"), "c");
    rx!(r"ui$").swap(&r, "u")
}

/// Verbs without their endings, each row for one thing to do.
const DEEDS: [&[&str]; 7] = [
    &["apag", "exclu", "delet", "remov", "elimin", "descart", "eras"],
    &["envi", "mand", "send"],
    &["compr", "pag", "assin", "buy", "pay", "purchas"],
    &["deslig", "desativ", "disabl"],
    &["fech", "encerr", "clos"],
    &["public", "post", "publish"],
    &["lig", "ativ", "enabl"],
];

/// Two verbs for the same thing to do: what is asked not to be erased is not to be excluded either.
fn same_deed(a: &str, b: &str) -> bool {
    a == b || DEEDS.iter().any(|l| l.contains(&a) && l.contains(&b))
}

/// "Se não salvar, aperta": the negation is a condition, and forbids nothing. "Se puder não apaga" does.
fn condition(before: &str, verb: &str, after: &str) -> bool {
    verb.ends_with('r') && rx!(r"\bse(?: (?!(?:e|mas|pra|para|de|entao|and|but) )\w+){0,2} $").hit(before)
        || rx!(r"^[^,.;]*,\s*\w").hit(after) && rx!(r"\bcaso(?: (?!(?:e|mas|pra|para|de|entao|and|but) )\w+){0,2} $").hit(before)
        || rx!(r"\bif (?:(?:you|it|he|she|they|that|this) )?$").hit(before)
}

/// "Não precisa regar hoje", with "Desligar a rega de todos os dias" and "Pular só a rega de hoje" side by side: the one that is
/// for everything is not what was asked, as long as there is one for that alone. Why, or None.
pub fn widens<S: AsRef<str>>(request: &str, target: &str, others: &[S]) -> Option<String> {
    let wide = rx!(r"\b(?:tod[oa]s?|tudo|sempre|all|every(?:thing|one)?|always|entire)\b");
    let (q, t) = (plain(request), plain(target));
    if !wide.hit(&t) || wide.hit(&q) {
        return None;
    }
    let near = rx!(r"\b(hoje|amanha|agora|dessa vez|desta vez|so (?:uma|um|a|o|essa|esse|esta|este)|apenas|somente|today|tomorrow|tonight|this time|just|only)\b").caps(&q)?;
    let when = group(&near, 1);
    let only = rx!(r"^(?:so |apenas|somente|just|only|dessa|desta|this)").hit(when);
    let same = Rx::new(&format!(r"\b{}\b", escape(when)));
    let narrow = others.iter().map(AsRef::as_ref).find(|o| {
        let n = plain(o).trim().to_owned();
        let other = !n.is_empty() && n != t.trim() && !wide.hit(&n);
        other && (same.hit(&n) || only && rx!(r"\b(?:so|apenas|somente|only|just|this)\b").hit(&n))
    })?;
    Some(format!("“{}” vale para mais do que foi pedido. Nesta tela, “{}” vale só para isso", short(target, 60), short(narrow, 60)))
}

/// "A Ana não pode domingo, põe o Rafa": a day is not something to be done, so nothing was forbidden. `Wits.Reason_`.
fn reason(no: &str) -> bool {
    rx!(r"\b(?:domingo|segunda|terca|quarta|quinta|sexta|sabado|hoje|amanha|semana|manha|tarde|noite|feriado|janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro|sunday|monday|tuesday|wednesday|thursday|friday|saturday|today|tomorrow|tonight)$").hit(no)
}

/// "Não precisa regar hoje" and a button "Regar agora"; "salva meu jogo" and "Sair sem salvar": the button does the opposite of
/// what was asked. Why, or None.
pub fn opposes(request: &str, label: &str) -> Option<String> {
    let (t, b) = (plain(request), whole(label));
    let ask = words(&t);
    let first = rx!(r"^[a-z]{4,}").caps(&b).map_or("", |m| group(&m, 0));
    let mine = root(first);
    let times = ask.iter().filter(|w| root(w) == mine).count();
    let order = rx!(r"(?:ar|er|ir)$").hit(first) || rx!(r"^(?:delete|erase|remove|send|buy|pay|purchase|disable|close|publish|post|enable)$").hit(first);
    for m in rx!(r"\b(?:nao|nunca|jamais|sem|nem|without|don'?t|do not) (?:(?:e|pra|para|precisa(?:va)?|quero|queria|que|voce|ele|ela|me|te|se|lhe|mais|deve|devia|pode|deixa|deixe|va|vai|pense|em|need|want|to|you|even) )*([a-z]{4,})\b").all(&t) {
        let (verb, v) = (group(&m, 1), root(group(&m, 1)));
        if reason(group(&m, 0)) || units(&v) < 3 || first.is_empty() || !same_deed(&mine, &v) || !order && first != verb {
            continue;
        }
        let (from, to) = m.get(0).map_or((0, 0), |all| (all.start(), all.end()));
        // "Se não salvar, salva de novo" and "não apaga, só exclui" also ask for it.
        let asked_too = if mine == v { times > 1 } else { times > 0 };
        // "Só a do Leo": the same thing is asked for another one, and the question before the click decides.
        let other = rx!(r"\b(?:so|apenas|somente|only) (?:o|a|os|as|do|da|dos|das|para|pra|pro|the|to)\b(?! \w+ (?:que|e) )").hit(&t[to..]);
        if !asked_too && !other && !condition(&t[..from], verb, &t[to..]) {
            return Some(format!("o pedido diz para não fazer isso, e “{}” faz: procure o que evita ou pula", label.trim()));
        }
    }
    let without = rx!(r"\b(?:sem|without|nao|don'?t) ([a-z]{4,})\b").caps(&b)?;
    if rx!(r"\b(?:sem|nao|nunca|without|don'?t|not)\b").hit(&t) {
        return None;
    }
    let what = group(&without, 1);
    // "Tira a cebola" is "Sem cebola"; "tira o fundo e salva" is not "Sair sem salvar".
    let takes = format!(r"\b(?:tir|remov|retir|exclu|apag|delet|desativ|deslig|cancel)\w* (?:(?:o|a|os|as|the|meu|minha|ess[ae]|est[ae]|tod[ao]|this|that) ){{0,2}}{}\b", escape(what));
    if Rx::new(&takes).hit(&t) {
        return None;
    }
    let v = root(what);
    let wanted = units(&v) > 2 && ask.iter().any(|w| units(w) > 3 && root(w) == v);
    wanted.then(|| format!("“{}” deixa de fazer o que foi pedido", label.trim()))
}

/// The button destroys something, and nothing in the request speaks of taking away: "põe o Leo no lugar dela" and "Apagar escala". Said
/// once for each button, because there are programs where that is the way. Why, or None.
pub fn ruins(request: &str, label: &str) -> Option<String> {
    let takes = rx!(r"^(?:apagar|excluir|remover|deletar|descartar|eliminar|zerar|desinstalar|redefinir|resetar|delete|erase|remove|discard|reset|wipe|uninstall)\b");
    let asked = rx!(r"\b(?:(?:apag|exclu|remov|delet|descart|elimin|zer[ae]|desinstal|redefin|reset|tir[aeo]|retir|limp|sum|livr|cancel|desist|recomec|acab|esvazi|liber|eras|discard|wip|uninstall|clear|clean|cancel)\w*|sem|nao|joga\w* fora|do zero|get rid|start over|without|not|don't)\b");
    if !takes.hit(plain(label).trim()) || asked.hit(&plain(request)) {
        return None;
    }
    Some(format!("“{}” apaga, e o pedido não fala em apagar nada: procure o que muda ou troca", label.trim()))
}

/// "Escolher contato" was pressed and the list came: until one of them is pressed nothing was chosen. The one that the request
/// names, or None when it was already clicked.
pub fn unpicked(request: &str, past: &str, screen: &str) -> Option<String> {
    if against(request) {
        return None;
    }
    let last = pressed(past.trim_end().rsplit('\n').next()?).first().copied()?;
    if !rx!(r"^(?:escolh|selecion|troc|mud|alter|adicion|defin|choose|select|pick|change|add|set)\w*\b").hit(&whole(last)) {
        return None;
    }
    let (mut best, mut most, mut tie) = (None, 0, false);
    for m in rx!(r"(?m)^\s*\d+ (?:item|opção) ([^\[\]=\r\n]{2,60}?)\s*(\[[^\]]*\])?\s*$").all(screen) {
        let (name, mark) = (group(&m, 1).trim(), group(&m, 2));
        let n = matched(name, request);
        if n == 0 || n < most {
            continue;
        }
        if mark.starts_with("[selecionad") || mark.starts_with("[marcad") {
            return None;
        }
        (tie, most, best) = (n == most, n, Some(name));
    }
    best.filter(|b| !tie && !clicked(past, b)).map(str::to_owned)
}

/// The names of everything that was clicked and went through, in order.
pub(crate) fn pressed(past: &str) -> Vec<&str> {
    let all = rx!(r#"(?m)^.*?\b(?:clicar|duplo)(?: \d+)? "([^"]+)"(?! -> (?:falhou|não fiz|não repeti))"#).all(past);
    all.iter().map(|m| group(m, 1).trim()).collect()
}

/// The last click marked an option, or changed something in a form, that forgets it when nobody saves; and the button that makes
/// it count is still there: it was not pressed yet. Its name, or None. This is the `Pending` that reads the whole screen; the one
/// of `Wits.Idle` is [`crate::proofs::held`].
pub fn pending(request: &str, past: &str, screen: &str) -> Option<String> {
    if rx!(r"\b(?:nao|sem|without|don't) (?:\w+ )?(?:salv|grav|aplic|confirm|sav|apply)").hit(&plain(request)) {
        return None;
    }
    let last = pressed(past).pop()?;
    let title = rx!(r"^Janela: \S+ - ([^\r\n]*)").caps(screen).map_or("", |m| m.get(1).map_or("", |g| g.as_str()));
    let form = rx!(r"^(?:editar|edicao|edit|novo|nova|new)\b").hit(&plain(title))
        && !rx!(r"^(?:abr|open|mostr|show)").hit(&whole(request));
    let marked = Rx::new(&format!(r"(?m)^\s*\d+ (?:opção|caixa) {} \[(?:marcad|selecionad|ligad)[ao]\]", escape(last)));
    if !form && !marked.hit(screen) {
        return None;
    }
    let keeps = rx!(r"^(?:ok|salvar|save|aplicar(?: filtros?)?|apply(?: filters?)?|conclui(?:r|do)|done|(?:ver|mostrar|exibir|show|see)(?: \d+)? (?:resultados?|results?|produtos?|items?|itens)|(?:usar|aplicar|definir|confirmar|escolher|ativar|trocar para|mudar para|use|apply|set|choose|confirm) (?:est[ea]s?|ess[ea]s?|this|these)(?: [\p{L}]+){0,2}|iniciar|comecar|start)$");
    let buttons = rx!(r"(?m)^\s*\d+ botão ([^\[\]\r\n]{2,30}?)\s*$").all(screen);
    buttons.iter().map(|m| group(m, 1).trim()).find(|b| keeps.hit(&whole(b)) && b.to_lowercase() != last.to_lowercase()).map(str::to_owned)
}

/// The option that has the very words of the request is there, and it is not marked. Its name, or None.
pub fn unmarked(request: &str, screen: &str) -> Option<String> {
    if against(request) {
        return None;
    }
    let off = rx!(r"(?m)^\s*\d+ (?:opção|caixa) ([^\[\]\r\n]+?) \[desmarcada\]").all(screen);
    off.iter().map(|m| group(m, 1)).find(|n| matched(n, request) > 1).map(|n| n.trim().to_owned())
}

/// The line that told how things were tells it another way now, with the words of the request: "Entrega, em casa" became
/// "Entrega, na loja". That line, or None.
pub fn settled(request: &str, start: &str, screen: &str) -> Option<String> {
    if start.is_empty() || !single(request) || against(request) {
        return None;
    }
    let row = rx!(r"(?m)^\s*\d+ (?:item|botão|menu|lista|link|texto) ([^,:=\[\]\r\n]{2,40})(?:, |: | = )([^\[\]\r\n]{2,60}?)\s*$");
    // Of two lines with the same name, the last one is what counts.
    let was: HashMap<String, String> = row.all(start).iter().map(|m| (whole(group(m, 1)), whole(group(m, 2)))).collect();
    row.all(screen).iter().find_map(|m| {
        let (name, now) = (group(m, 1), group(m, 2).trim());
        let old = was.get(&whole(name))?;
        let fits = *old != whole(now) && matched(now, request) > 0 && matched(old, request) == 0;
        fits.then(|| format!("{}, {now}", name.trim()))
    })
}
