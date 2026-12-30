//! The right thing was on the same screen as the one that was chosen, or is already done and only has to be kept. The parts of
//! `Landed` and of `Wits` of the C# that weigh a click against the words of the request. In any doubt they say nothing.
use crate::checks::{asked, asks, root, single, then};
use crate::counted::items;
use crate::keen::twin;
use crate::landed::{asked_for, only, small, wanted};
use crate::places::unsaved;
use crate::rx::{escape, group, rx, Rx};
use crate::talk::upper;
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::{plain, units, words};
use std::collections::BTreeMap;

pub(crate) type Past<'a> = &'a dyn Fn(&str) -> bool;

fn any(ask: &[String], w: &str) -> bool {
    ask.iter().any(|a| twin(a, w))
}

fn long(text: &str) -> Vec<String> {
    words(&plain(text)).into_iter().filter(|w| units(w) > 3).collect()
}

/// It is chosen, checked or on.
pub(crate) fn marked(x: &Spot) -> bool {
    x.mark.as_ref().is_some_and(|m| !m.starts_with("des"))
}

/// "Topa a troca com o Caio, a da Ana eu não quero", with "Ana quer a 45" and "Caio quer a 45": the only item that has what is
/// wanted, and that the title does not have already. None when none or more than one does.
pub fn alone(request: &str, seen: &Sight, past: Past) -> Option<String> {
    if seen.shut.is_some() || asks(request) {
        return None;
    }
    let (ask, head) = (asked_for(request), words(&plain(&seen.title)));
    let one = only(seen.spots.iter().filter(|x| !x.off && x.kind == "item" && long(&x.name).iter().any(|w| !any(&head, w) && any(&ask, w))))?;
    (!past(&one.name)).then(|| one.name.clone())
}

/// "Manda servir meu café no quarto", and it went to "Sem café da manhã" with "Servir no quarto" beside it: the option that has two
/// things of the request, when the one it chose has none. What the title already says tells one from the other in nothing.
pub fn choice(request: &str, label: &str, seen: &Sight) -> Option<String> {
    let option = |x: &&Spot| x.kind == "opção";
    if seen.shut.is_some() || asks(request) {
        return None;
    }
    let other = apart(request, label, seen);
    if other.is_some() || !seen.spots.iter().filter(option).any(|x| x.name == label) {
        return other;
    }
    let ask: Vec<String> = long(&wanted(request)).into_iter().filter(|w| !small(w)).collect();
    let head = words(&plain(&seen.title));
    let same = |n: &str| long(n).iter().filter(|w| !any(&head, w) && any(&ask, w)).count();
    if same(label) > 0 {
        return None;
    }
    only(seen.spots.iter().filter(option).filter(|x| !x.off && x.name != label && same(&x.name) > 1)).map(|x| x.name.clone())
}

fn taken(name: &str) -> bool {
    rx!(r"\b(?:ocupad|esgotad|indisponive|reservad|lotad|vendid|taken|sold|unavailable|full)").hit(&plain(name))
}

/// "Prende a primeira linha", and it chose "Congelar a primeira coluna" with "Congelar a primeira linha" beside it: two of the same
/// kind, that differ in one thing, and the request says which. What is taken already is no choice. None in any doubt.
pub fn apart(request: &str, label: &str, seen: &Sight) -> Option<String> {
    let (at, mine) = seen.spots.iter().enumerate().find(|(_, x)| x.name == label && matches!(x.kind.as_str(), "opção" | "item"))?;
    if rx!(r"\b(?:nao|sem|menos|exceto|not|without|except)\b").hit(&plain(request)) {
        return None;
    }
    let ask: Vec<String> = long(&wanted(request)).into_iter().filter(|w| !small(w)).collect();
    let has = words(&plain(label));
    let open = !ask.iter().any(|w| taken(w));
    let said = |w: &String| units(w) > 3 && any(&ask, w);
    let other = |(i, x): &(usize, &Spot)| {
        if *i == at || x.kind != mine.kind || x.off || x.name.is_empty() || open && taken(&x.name) {
            return false;
        }
        let its = words(&plain(&x.name));
        its.iter().any(|w| units(w) > 3 && has.contains(w)) && its.iter().any(|w| !has.contains(w) && said(w)) && !has.iter().any(|w| !its.contains(w) && said(w))
    };
    only(seen.spots.iter().enumerate().filter(other)).map(|(_, x)| x.name.clone())
}

/// "Joga na lixeira a foto que saiu tremida", inside the photo that says so: the one button that throws it away. The lock still asks
/// the person. Only when the page has a word of the request that is not the name of the program.
pub fn bins(request: &str, seen: &Sight, past: Past) -> Option<String> {
    let t = plain(request);
    let throws = rx!(r"\b(?:jog\w+ (?:fora|n[oa] (?:lixeira|lixo))|(?:bot|coloc|mand|poe|ponh)\w* (?:\w+ ){0,3}(?:n[oa]|pr[oa]) (?:lixeira|lixo)|apag\w+|exclu\w+|delet\w+|throw away|erase)\b");
    if seen.shut.is_some() || asks(request) || !single(request) || !throws.hit(&t) || rx!(r"\b(?:nao|nunca|sem|exceto|menos|not|never|without|except)\b").hit(&t) {
        return None;
    }
    let app = words(&plain(&seen.title[seen.title.rfind(" - ").unwrap_or(0)..]));
    let order = rx!("^(?:jog|lixei|apag|exclu|delet|coloc|aquel|erase|throw)");
    let ask: Vec<String> = words(&t).into_iter().filter(|w| units(w) > 4 && !small(w) && !order.hit(w) && !any(&app, w)).collect();
    if !page_words(seen).iter().any(|w| any(&ask, w)) {
        return None;
    }
    let away = rx!("^(?:excluir|apagar|deletar|mover para a lixeira|jogar fora|delete|erase|move to trash)$");
    only(taps(seen).filter(|x| x.kind == "botão" && away.hit(plain(&x.name).trim()))).filter(|x| !past(&x.name)).map(|x| x.name.clone())
}

/// The words of the page itself: its title without the name of the program, and its texts.
pub(crate) fn page_words(w: &Sight) -> Vec<String> {
    let mut page = w.title.rfind(" - ").map_or(String::new(), |cut| w.title[..cut].to_owned());
    for x in w.spots.iter().filter(|x| x.kind == "texto") {
        page.push(' ');
        page.push_str(&x.name);
    }
    words(&plain(&page))
}

/// It chose "Consulta médica" and pressed "Voltar" with "Enviar aviso" still there: leaving would lose the choice. The button that
/// sends it or keeps it, or None.
pub fn leaving(request: &str, label: &str, last: &str, seen: &Sight, past: Past) -> Option<String> {
    if seen.shut.is_some() || asks(request) || last.is_empty() || !rx!("^(?:voltar|inicio|back|home)$").hit(plain(label).trim()) {
        return None;
    }
    if let Some(keep) = unsaved(request, last, seen, past) {
        return Some(keep);
    }
    let refuses = rx!(r"\b(?:nao|sem|not|without|don't) (?:\w+ )?(?:mand|envi|send|confirm)").hit(&plain(request));
    if refuses || !seen.spots.iter().any(|x| x.kind == "opção" && marked(x) && x.name == last) {
        return None;
    }
    let sends = rx!("^(?:enviar|mandar|agendar|reservar|solicitar|send|submit|book)(?: [a-z]+){0,2}$");
    only(taps(seen).filter(|x| x.kind == "botão" && sends.hit(plain(&x.name).trim()))).filter(|x| !past(&x.name)).map(|x| x.name.clone())
}

/// The same thing done, said in other ways: the beginnings of the verbs.
const KIN: [&str; 12] = [
    "fech|cort|encerr|tranc|clos|shut|cut",
    "prend|fix|trav|congel|pin|freez|lock|freeze",
    "solt|liber|desbloque|destrav|unlock|releas",
    "troc|mud|alter|substitu|chang|switch|replac",
    "marc|agend|reserv|book|schedul",
    "mand|envi|send",
    "guard|salv|grav|sav",
    "procur|busc|pesquis|search|find",
    "junt|mescl|combin|merg|join",
    "divid|separ|split",
    "copi|duplic|copy|duplicat",
    "avis|notific|notify",
];

/// "Corta o gás lá", with "Medir consumo" and "Fechar registro": the only door that starts with the verb of the request said in
/// another way. None when none or more than one does.
pub fn kindred(request: &str, doors: &[String]) -> Option<String> {
    if asks(request) {
        return None;
    }
    let t = plain(request);
    let leads = rx!(r"(?:^\W*|[,.;:!?]\s*|\b(?:e|me|quero|queria|pode|podia|poderia|vai|preciso|favor|and|please|to) )\z");
    let mut kin: Vec<&str> = Vec::new();
    for m in rx!("[a-z]{3,}").all(&t) {
        let Some(verb) = m.get(0).filter(|v| leads.hit(&t[..v.start()])) else { continue };
        let r = root(verb.as_str());
        kin.extend(KIN.iter().filter(|f| f.split('|').any(|x| x == r)).flat_map(|f| f.split('|')));
    }
    let does = |d: &&String| rx!("^[a-z]{3,}").caps(&plain(d)).is_some_and(|v| kin.contains(&root(group(&v, 0)).as_str()));
    if kin.is_empty() { None } else { only(doors.iter().filter(does)).cloned() }
}

/// "Some com a idade do meu perfil": the box "Mostrar idade" was cleared, and "Salvar perfil" is still there. The button that keeps
/// it, when the box is the one of the request and is now as it was asked for. None when it is not, or when it was already pressed.
pub fn ticked(request: &str, last: &str, seen: &Sight, past: Past) -> Option<String> {
    let t = plain(request);
    let refuses = rx!(r"\b(?:nao|sem|without|don't) (?:\w+ )?(?:salv|grav|aplic|sav|apply)");
    if last.is_empty() || seen.shut.is_some() || asks(request) || !single(request) || refuses.hit(&t) {
        return None;
    }
    let boxes: Vec<&Spot> = seen.spots.iter().filter(|x| x.kind == "caixa" && x.mark.is_some()).collect();
    let at = boxes.iter().position(|x| x.name == last)?;
    let ask = long(&t);
    let same = |n: &str| long(n).iter().filter(|w| any(&ask, w)).count();
    let most = same(last);
    if most == 0 || boxes.iter().enumerate().any(|(i, x)| i != at && same(&x.name) >= most) {
        return None;
    }
    let away = rx!(r"\b(?:some|suma|sumir|escond\w+|tir[ae]|tirar|ocult\w+|deslig\w+|desativ\w+|desmar\w+|hide|remove|disable)\b").hit(&t);
    let come = rx!(r"\b(?:mostr\w+|exib\w+|lig[aou]\w*|ativ\w+|marc\w+|show|enable)\b").hit(&t);
    let hides = rx!(r"^(?:ocultar|esconder|nao|hide)\b").hit(&plain(last));
    if away == come || (come != hides) != marked(boxes[at]) {
        return None;
    }
    let keeps = rx!(r"^(?:salvar|gravar|aplicar|save|apply)(?: [a-z]+){0,2}$");
    let keep = only(seen.spots.iter().filter(|x| x.kind == "botão" && !x.off && keeps.hit(plain(&x.name).trim())))?;
    (!past(&keep.name)).then(|| keep.name.clone())
}

/// The option that was asked for was just chosen and "Salvar" waits: that button. None when another option speaks as much of the
/// request, or when something was to be taken away. `Wits.Keeps`.
pub fn keeps(request: &str, last: &str, seen: &Sight, past: Past) -> Option<String> {
    let against = rx!(r"\b(?:nao|sem|tir\w*|remov\w*|deslig\w*|desativ\w*|desmarc\w*|par(?:a|e|ar) de|ocult\w*|escond\w*|cancel\w*|without|don't|not|remove|disable|uncheck|hide|turn off|stop)\b");
    if asks(request) || asked(request) || !single(request) || against.hit(&plain(request)) {
        return None;
    }
    let button = unsaved(request, last, seen, past)?;
    let ask = words(&plain(request));
    let same = |n: &str| words(&plain(n)).iter().filter(|w| (units(w) > 3 || rx!(r"^\d+$").hit(w)) && any(&ask, w)).count();
    let most = same(last);
    (most > 0 && !seen.spots.iter().any(|x| x.kind == "opção" && x.name != last && same(&x.name) >= most)).then_some(button)
}

/// A better button for what was asked than the one it chose, on the same screen: the option that the request describes, the yes to
/// the very question that was asked for, the hour and not the day, the right and not the left. None when the one it chose will do.
pub fn rather(request: &str, label: &str, seen: &Sight) -> Option<String> {
    if seen.shut.is_some() || asks(request) || label.is_empty() {
        return None;
    }
    choice(request, label, seen).or_else(|| firm(request, label, seen)).or_else(|| slot(request, label, seen)).or_else(|| mirror(request, label, seen))
}

pub(crate) fn taps(seen: &Sight) -> impl Iterator<Item = &Spot> {
    seen.spots.iter().filter(|x| !x.off && !x.name.is_empty() && matches!(x.kind.as_str(), "botão" | "menu" | "opção" | "item"))
}

/// "Trava as compras pela internet" opened "Desligar compras pela internet?", and it pressed "Agora não": the person had already
/// said yes to that. Only when the question has the verb of the request or two things of it, and there is one other button.
fn firm(request: &str, label: &str, seen: &Sight) -> Option<String> {
    let away = |n: &str| rx!("^(?:agora nao|ainda nao|nao|depois|mais tarde|cancelar|not now|not yet|no|later|cancel)$").hit(plain(n).trim());
    let head = rx!(r"^[^?]{4,80}\?").caps(&seen.title)?;
    if !away(label) || rx!(r"\b(?:nao|nunca|sem|cancel\w*|desist\w*|not|don't)\b").hit(&plain(request)) {
        return None;
    }
    let ask: Vec<String> = long(request).into_iter().filter(|w| !small(w)).collect();
    let q = long(group(&head, 0));
    let verb = rx!("(?:ar|er|ir)$").hit(q.first()?) && ask.iter().any(|a| units(a) > 4 && twin(a, &q[0]));
    if q.iter().filter(|w| any(&ask, w)).count() < 2 && !verb {
        return None;
    }
    let other = rx!("^(?:voltar|fechar|ajuda|saiba mais|back|close|help)");
    only(taps(seen).filter(|x| x.kind == "botão" && !away(&x.name) && !other.hit(plain(&x.name).trim()))).map(|x| x.name.clone())
}

/// "De manhã", and it chose "Terça, 15:30" with "Quarta, 09:30" beside it: the only free time in the part of the day that was asked for.
fn shift(request: &str, label: &str, seen: &Sight) -> Option<String> {
    let t = plain(request);
    let part = rx!(r"\b(?:de|pela|a|na|da|in the) (manha|tarde|noite|morning|afternoon|evening)\b").caps(&t)?;
    if rx!(r"\b(?:nao|sem|not)\b|\b(?:manha|tarde|noite) (?:ou|or) ").hit(&t) {
        return None;
    }
    let part = match group(&part, 1) {
        "manha" | "morning" => 5..12,
        "tarde" | "afternoon" => 12..18,
        _ => 18..24,
    };
    let hour = |s: &str| {
        let l = rx!(r"\b(\d{1,2}):\d{2}\b").all(s);
        if l.len() == 1 { group(&l[0], 1).parse::<i32>().ok() } else { None }
    };
    if part.contains(&hour(label)?) {
        return None;
    }
    only(taps(seen).filter(|x| hour(&x.name).is_some_and(|h| part.contains(&h)) && !taken(&x.name))).map(|x| x.name.clone())
}

/// "Das 10 pras 11": the hour changes, and not the day.
fn slot(request: &str, label: &str, seen: &Sight) -> Option<String> {
    if let Some(free) = shift(request, label, seen) {
        return Some(free);
    }
    let hours = rx!(r"\b(?:das?|de) \d{1,2}(?:h|:\d{2})? (?:pras?|para as?|to) \d{1,2}(?:h|:\d{2})?\b").hit(&plain(request));
    if !hours || !rx!(r"^(?:mudar|trocar|alterar|change) (?:de |o |the )?(?:dia|data|day|date)\b").hit(&plain(label)) {
        return None;
    }
    let hour = rx!(r"^(?:mudar|trocar|alterar|change) (?:de |o |a |the )?(?:horario|hora|time|hour)\b");
    only(taps(seen).filter(|x| hour.hit(&plain(&x.name)))).map(|x| x.name.clone())
}

/// 1 when it goes from the least to the most, -1 the other way, 0 when it does not say.
fn rise(s: &str) -> i32 {
    const FEW: &str = "(?:menor|menos|mais barat[oa]|mais leve|mais baix[oa]|mais antig[oa]|smallest|lowest|cheapest|oldest)";
    const LOT: &str = "(?:maior|mais car[oa]|mais pesad[oa]|mais alt[oa]|mais nov[oa]|mais recente|largest|biggest|highest|newest|most expensive)";
    let t = plain(s);
    let goes = |a: &str, b: &str| Rx::new(&format!(r"\b{a}\b.{{1,12}}\b{b}\b")).hit(&t);
    if goes(FEW, LOT) { 1 } else { -i32::from(goes(LOT, FEW)) }
}

/// "Vira pra direita", and it chose "Girar para a esquerda" with "Girar para a direita" beside it; or "do mais barato pro mais caro"
/// and "Do maior para o menor". The same button on the other side.
fn mirror(request: &str, label: &str, seen: &Sight) -> Option<String> {
    let (t, p) = (plain(request), plain(label));
    if rx!(r"\b(?:nao|sem|not|without)\b").hit(&t) {
        return None;
    }
    let (ask, name) = (words(&t), words(&p));
    let has = |l: &[String], w: &str| l.iter().any(|x| x == w);
    for (a, b) in [("esquerda", "direita"), ("cima", "baixo"), ("left", "right"), ("up", "down")] {
        for (mine, other) in [(a, b), (b, a)] {
            if !has(&ask, other) || has(&ask, mine) || !has(&name, mine) {
                continue;
            }
            let want = Rx::new(&format!(r"\b{mine}\b")).swap(p.trim(), other).to_string();
            if let Some(x) = taps(seen).find(|s| plain(&s.name).trim() == want) {
                return Some(x.name.clone());
            }
        }
    }
    let way = rise(request);
    if way == 0 || rise(label) != -way {
        return None;
    }
    only(taps(seen).filter(|s| rise(&s.name) == way)).map(|x| x.name.clone())
}

/// "Anota aí: pagar o pedreiro", and it was about to write "pay the mason": what comes after the colon is what the person dictated.
/// Only when what it wrote has no word of it at all.
pub fn dictated(request: &str, text: &str) -> String {
    let said = rx!(r"(?i)^[^:]*\b(?:anot\p{L}*|bilhete\p{L}*|escrev\p{L}*|lembrete|recado|mensagem|nota|note|write)\b[^:]*\p{L}:\s+([^:\r\n]{2,300}?)\s*$").caps(request);
    let Some(said) = said.filter(|_| !text.is_empty()) else { return text.to_owned() };
    let want: Vec<String> = words(&plain(group(&said, 1))).into_iter().filter(|w| units(w) > 3 || rx!(r"^\d+$").hit(w)).collect();
    let kept = want.is_empty() || words(&plain(text)).iter().any(|w| any(&want, w));
    if kept { text.to_owned() } else { group(&said, 1).to_owned() }
}

/// The counters of a screen: "Nosso time 1". None when two have the same name.
fn counts(screen: &str) -> Option<BTreeMap<String, u32>> {
    let mut d = BTreeMap::new();
    for line in screen.split('\n') {
        let row = rx!(r"^(?:Janela: (?:\S+\.exe - )?|\d+ texto )").swap(line.trim(), "").to_string();
        if row == line.trim() {
            continue;
        }
        for m in rx!(r"([a-z][a-z ]*[a-z]):? (\d{1,5})\b(?![:/.]\d)").all(&plain(&row)) {
            if d.insert(group(&m, 1).to_owned(), group(&m, 2).parse().ok()?).is_some() {
                return None;
            }
        }
    }
    Some(d)
}

/// "Soma um gol nosso no placar": "Gol nosso" was pressed and "Nosso time 1" is now "Nosso time 2". One count went up by one, it is
/// the one that the button and the request speak of, and nothing else changed: it is done, and pressing anything else would spoil it.
pub fn scored(request: &str, pressed: &str, start: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let adds = rx!(r"\b(?:som[ae]|somar|mais um|mais uma|marca|conta|adiciona|acrescenta|aumenta|add|count)\b").hit(&t);
    if start.is_empty() || asks(request) || then(request).is_some() || !adds || rx!(r"\d|\b(?:dois|duas|tres|quatro|cinco|two|three)\b").hit(&t) {
        return None;
    }
    let (was, now) = (counts(start)?, counts(screen)?);
    if was.is_empty() || !was.keys().eq(now.keys()) {
        return None;
    }
    let (up, n) = only(now.iter().filter(|(k, n)| was[*k] != **n))?;
    let (ask, name) = (words(&t), words(&plain(pressed)));
    (*n == was[up] + 1 && words(up).iter().any(|w| units(w) > 3 && ask.contains(w) && name.contains(w))).then(|| format!("{}: {n}", upper(up)))
}

/// "Troca pra M", and "Camiseta, tamanho P" is now "Camiseta, tamanho M": one line of the list changed in one word, and the new word
/// is what was asked for. That line, or None.
pub fn shifted(request: &str, start: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if start.is_empty() || asks(request) || then(request).is_some() || rx!(r"\b(?:nao|sem|depois|tambem|not|then|also)\b|\be (?:o|a|os|as)\b").hit(&t) {
        return None;
    }
    let trimmed = |s: &str| items(s).into_iter().map(|l| l.trim().to_owned()).collect::<Vec<_>>();
    let head = |s: &str| s.split('\n').next().unwrap_or("").trim().to_owned();
    let (was, now) = (trimmed(start), trimmed(screen));
    if was.len() != now.len() || head(start) != head(screen) {
        return None;
    }
    let (old, new) = only(was.iter().zip(&now).filter(|(a, b)| a != b))?;
    let (a, b): (Vec<&str>, Vec<&str>) = (old.split(' ').collect(), new.split(' ').collect());
    let (k, one) = only(a.iter().zip(&b).enumerate().filter(|(_, (x, y))| x != y).map(|(k, (_, y))| (k, plain(y))))?;
    let one = one.trim_matches([' ', ',', '.']);
    if a.len() != b.len() || k == 0 || one.is_empty() {
        return None;
    }
    let asked_it = Rx::new(&format!(r"\b(?:pra|para|pro|por|to|for) (?:o |a |the )?(?:tamanho |size )?{}\b", escape(one)));
    asked_it.hit(&t).then(|| new.clone())
}
