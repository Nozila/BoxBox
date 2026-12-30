//! What a screen says when two of its lines are put side by side, and a number that goes one by one: how long until the hour, how much
//! is saved, the hour with the name of what was asked, "Mais frio" until the 21 that was asked for. The third part of `Landed` of the
//! C#. Each rule answers only when the screen leaves one reading.
use crate::checks::{asks, then};
use crate::keen::twin;
use crate::landed::{asked_for, only, rows, small, wanted};
use crate::rather::{marked, taps, Past};
use crate::rx::{escape, group, rx, Rx};
use crate::talk::written;
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::{plain, units, words};
use rust_decimal::Decimal;

/// Every text and item of a screen, without the number that this program writes before it.
fn lines(screen: &str) -> Vec<String> {
    rx!(r"(?m)^\s*(?:\d+ )?(?:texto|item) (.+?)\s*$").all(screen).iter().map(|m| group(m, 1).to_owned()).collect()
}

/// "Que horas eu tenho que estar no embarque?", with "Embarque: 18:25" and "Chegada: 20:15": the time that has the very name of what
/// was asked. Only one can have it.
pub fn at(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if !rx!(r"^\W*(?:(?:e|a|ate|as) )?(?:que horas?|quando|what time|when)\b").hit(&t) || rx!(r"\b(?:nao|not|mais|menos|depois|antes|apos|falta\w*|before|after|until)\b").hit(&t) {
        return None;
    }
    let ask = words(&t);
    let all = rx!(r"(?m)^\s*(?:\d+ )?(?:texto|item) (\p{L}[\p{L} ]{2,30}): (\d{1,2}:\d{2})\s*$").all(screen);
    let one = only(all.iter().filter(|m| {
        let name = words(&plain(group(m, 1)));
        let mut name = name.iter().filter(|w| !small(w)).peekable();
        name.peek().is_some() && name.all(|w| ask.contains(w))
    }))?;
    (all.len() > 1).then(|| format!("{}: {}", group(one, 1), group(one, 2)))
}

/// "Faltam quantos minutos pro intervalo?", with "Agora: 09:38" and "Intervalo: 09:50": what is between the two.
pub fn until(request: &str, screen: &str) -> Option<String> {
    let p = plain(request);
    let q = rx!(r"\b(?:falta\w*|how (?:long|many minutes)|quanto tempo)\b.*\b(?:pra|para|pro|ate|until|till|to) (.+)$").caps(&p)?;
    if rx!(r"\b(?:nao|not)\b").hit(&p) {
        return None;
    }
    let ask = words(group(&q, 1));
    let (mut now, mut end) = (None, None);
    for row in rows(screen) {
        let row = plain(&row);
        let Some(m) = rx!(r"^([a-z][a-z \-]{1,30}): (\d{1,2}):(\d{2})$").caps(&row) else { continue };
        let at = group(&m, 2).parse::<u32>().ok()? * 60 + group(&m, 3).parse::<u32>().ok()?;
        if rx!("^(?:agora|hora atual|now|current time)$").hit(group(&m, 1)) {
            if now.replace(at).is_some() {
                return None;
            }
            continue;
        }
        let name: Vec<String> = words(group(&m, 1)).into_iter().filter(|w| !small(w)).collect();
        if !name.is_empty() && name.iter().all(|w| ask.iter().any(|a| twin(a, w))) && end.replace(at).is_some() {
            return None;
        }
    }
    let left = end?.checked_sub(now?).filter(|n| *n > 0)?;
    if left < 60 || rx!(r"\b(?:minutos|minutes)\b").hit(&p) {
        return Some(format!("{left} minuto{}.", if left == 1 { "" } else { "s" }));
    }
    Some(format!("{} h{}.", left / 60, if left % 60 == 0 { String::new() } else { format!(" {} min", left % 60) }))
}

/// "Quanto eu economizo se pagar à vista?", with "À vista: R$ 540,00" and "Em 6 parcelas: R$ 600,00 no total": what one costs less
/// than the other. Each instalment is not a total, and three prices are for somebody else to judge.
pub fn saves(request: &str, screen: &str) -> Option<String> {
    let p = plain(request);
    let q = rx!(r"\b(?:economiz\w+|poup\w+|desconto|save)\b.*\b(a vista|pix|dinheiro|boleto|anual|cash|yearly)\b").caps(&p)?;
    if rx!(r"%|\bpor ?cento\b|\bnao\b").hit(&p) {
        return None;
    }
    let way = Rx::new(&format!(r"\b{}\b", group(&q, 1)));
    let (mut small, mut big, mut coin, mut all) = (None, None, None::<String>, 0);
    for line in lines(screen) {
        let c = rx!(r"(R\$|US\$|€|\$) ?(\d+(?:\.\d{3})*)(?:,(\d{2}))?(?![\d.,]*\d)").all(&line);
        let Some(m) = c.first() else { continue };
        all += 1;
        if all > 2 || c.len() != 1 || coin.as_ref().is_some_and(|had| had != group(m, 1)) {
            return None;
        }
        coin = Some(group(m, 1).to_owned());
        let cents = m.get(3).map_or("0", |g| g.as_str());
        let v = format!("{}.{cents}", group(m, 2).replace('.', "")).parse::<Decimal>().ok()?;
        let l = plain(&line);
        if way.hit(&l) {
            small = Some(v);
        } else if rx!(r"\b(?:parcel\w*|vezes|\d+ ?x|installments?)\b").hit(&l) && !rx!(r"\btotal\b").hit(&l) || rx!(r"\b(?:cada|por mes|mensal|each|monthly)\b").hit(&l) {
            return None;
        } else {
            big = Some(v);
        }
    }
    let less = (big? - small?, coin?);
    (all == 2 && less.0 > Decimal::ZERO).then(|| format!("{} {}.", less.1, written(less.0, 2, 2)))
}

/// "Quantas pessoas vão contando comigo?", with "Confirmados além de você: 7": one more.
pub fn heads(request: &str, screen: &str) -> Option<String> {
    if !rx!(r"\b(?:quant[oa]s|how many)\b.*\b(?:contando comigo|comigo junto|incluindo eu|me incluindo|including me|counting me)\b").hit(&plain(request)) {
        return None;
    }
    let others = lines(screen).into_iter().filter_map(|l| {
        let l = plain(&l);
        let m = rx!(r"^(?:confirmad\w+|vao|pessoas|convidad\w+ confirmad\w+|confirmed|going)[a-z ]*\b(?:alem de|sem contar(?: com)?|fora|sem|besides|without) (?:voce|you): (\d{1,4})$").caps(&l)?;
        group(&m, 1).parse::<u32>().ok()
    });
    only(others).map(|n| format!("{} ({n} + você).", n + 1))
}

/// "Quanto custa o ingresso?", on a page with no price and nothing to press: it is not there, and looking for it would take a minute.
pub fn unpriced(request: &str, screen: &str) -> Option<String> {
    let asks = rx!(r"^\W*(?:quanto (?:custa|ta|esta|e|sai|fica)|qual (?:e )?o (?:preco|valor)|how much (?:is|does|are))\b").hit(&plain(request));
    let cash = rx!(r"(?:R\$|US\$|\$|€)\s?\d[\d.,]*").hit(screen);
    let more = rx!(r"\b(?:reais|gratis|gratuit\w+|gratuidade|free|preco|valor|custa)\b|(?m)^\s*\d+ (?!texto |item )\S").hit(&plain(screen));
    if !asks || cash || more || rx!(r"(?m)^\s*\d+ (?:texto|item) ").all(screen).len() < 2 {
        return None;
    }
    Some("Não achei: esta tela não mostra o preço.".to_owned())
}

/// "Trava só as compras pela internet": the box "Compras pela internet" was pressed, the question was answered, and it is unchecked now.
/// It is done, and pressing it again would undo it. That line, or None: when it is not as it was asked for, when there is still something
/// to save, or when another box could be the one.
pub fn boxed(request: &str, pressed: &[String], seen: &Sight, past: Past) -> Option<String> {
    let t = plain(request);
    if seen.shut.is_some() || asks(request) || then(request).is_some() || rx!(r"\b(?:nao|exceto|menos|not|except)\b").hit(&t) {
        return None;
    }
    let long = |t: &str| words(t).into_iter().filter(|w| units(w) > 3 && !small(w)).collect::<Vec<_>>();
    let ask = long(&t);
    let same = |x: &Spot| long(&x.name).iter().filter(|w| ask.iter().any(|a| twin(a, w))).count();
    let (mut one, mut most) = (None, 0);
    for x in seen.spots.iter().filter(|x| x.kind == "caixa" && x.mark.is_some() && !x.name.is_empty()) {
        let k = same(x);
        if k > most {
            (one, most) = (Some(x), k);
        } else if k == most && k > 0 {
            one = None;
        }
    }
    let one = one.filter(|x| pressed.contains(&x.name))?;
    let verb = rx!(r"^\W*(?:(?:por favor|pode|quero|please) )*([a-z]{3,})").caps(&t).map_or(String::new(), |m| group(&m, 1).to_owned());
    let off = rx!("^(?:trav|bloque|deslig|desativ|desmar|cort|proib|impe|tir|escond|ocult|disable|block|hide|uncheck)").hit(&verb);
    let on = rx!("^(?:lig|ativ|marc|liber|permit|mostr|exib|enable|allow|show|check)").hit(&verb);
    if off == on || rx!("^(?:bloque|desativ|deslig|ocult|escond|nao|block|disable|hide)").hit(&plain(&one.name)) || marked(one) != on {
        return None;
    }
    let keeps = rx!(r"^(?:salvar|gravar|aplicar|confirmar|atualizar|save|apply|confirm|update)\b");
    let waits = seen.spots.iter().any(|x| x.kind == "botão" && !x.off && keeps.hit(plain(&x.name).trim()) && !past(&x.name));
    (!waits).then(|| format!("{}: {}", one.name, one.mark.as_deref().unwrap_or("")))
}

/// "Empurra o dentista das 10 pras 11", and it says that it is done with 10:00 still on the page: the button that changes the hour, which
/// was not pressed yet. None when the new hour is there.
pub fn unmoved(request: &str, seen: &Sight, past: Past) -> Option<String> {
    let t = plain(request);
    let q = rx!(r"\b(?:das?|de) (\d{1,2})(?:h|:(\d{2}))? (?:pras?|para as?|to) (\d{1,2})(?:h|:(\d{2}))?(?!\d|:)").caps(&t)?;
    if seen.shut.is_some() || asks(request) {
        return None;
    }
    let hour = |h: usize, m: usize| Rx::new(&format!(r"(?<![\d:])0?{}:{}(?!\d)", group(&q, h).trim_start_matches('0'), q.get(m).map_or("00", |g| g.as_str())));
    let (was, now) = (hour(1, 2), hour(3, 4));
    if seen.spots.iter().any(|x| now.hit(&x.name)) || !seen.spots.iter().any(|x| was.hit(&x.name)) {
        return None;
    }
    let change = rx!("^(?:mudar|trocar|alterar|remarcar|editar|change|edit) ?(?:de |o |a |the )?(?:horario|hora|time|hour)?$");
    only(taps(seen).filter(|x| change.hit(&plain(&x.name)))).filter(|x| !past(&x.name)).map(|x| x.name.clone())
}

/// "Baixa o ar pra 21 graus", with "Ligado, 23 graus", "Mais frio" and "Mais quente".
struct Gauge {
    want: u32,
    now: u32,
    line: String,
    more: String,
    less: String,
}

/// The number that was asked for, the one that is there, and the two buttons. None when any of them could be another.
fn gauge(request: &str, seen: &Sight) -> Option<Gauge> {
    let t = wanted(request);
    if seen.shut.is_some() || asks(request) || then(request).is_some() || rx!(r"\bnao\b|\bnot\b|\bdon't\b").hit(&plain(request)) {
        return None;
    }
    let q = only(rx!(r"\b(?:pra|para|pros?|em|no|na|ate|to|at) (\d{1,4})(?![\d.,:/h]) ?(%|°c?|[a-z]{3,})?").all(&t).into_iter())?;
    if rx!(r"\d+").all(&t).len() != 1 {
        return None;
    }
    let want = group(&q, 1).parse().ok()?;
    let up = rx!(r"^(?:\+|(?:mais|more|up|higher|louder|warmer)(?: (?:quente|alto|claro|forte|rapido))?|(?:aumentar|subir|increase|raise)(?: .{2,30})?)$");
    let down = rx!(r"^(?:-|−|–|menos|less|down|lower|quieter|cooler|mais (?:frio|baixo|escuro|fraco|lento|devagar)|(?:diminuir|abaixar|reduzir|decrease|reduce)(?: .{2,30})?|baixar (?:o |a )?(?:volume|temperatura|brilho|velocidade))$");
    let (mut more, mut less) = (None, None);
    for x in taps(seen).filter(|x| x.kind == "botão") {
        let n = plain(&x.name).trim().to_owned();
        let side = if down.hit(&n) {
            &mut less
        } else if up.hit(&n) {
            &mut more
        } else {
            continue;
        };
        if side.replace(x.name.clone()).is_some() {
            return None;
        }
    }
    let (more, less) = (more?, less?);
    let unit = q.get(2).map_or("", |g| g.as_str());
    let unit = if rx!("^(?:°|graus?$|degrees?$)").hit(unit) { "graus" } else { unit };
    let ends = unit.chars().next().filter(|c| c.is_alphabetic()).map_or("", |_| r"\b");
    let (of, ask) = (Rx::new(&format!("^ ?{}{ends}", escape(unit))), asked_for(request));
    let lines = seen.spots.iter().filter(|x| x.kind == "texto" && !x.name.is_empty()).filter_map(|x| {
        let p = rx!(r"(?<=\d) ?(?:°c?|º|degrees?\b)").swap(&plain(&x.name), " graus").to_string();
        let n = only(rx!(r"(?<![\d.,:/])\d{1,4}(?![\d:/]|[.,]\d)").all(&p).into_iter())?.get(0).map(|n| n.start()..n.end())?;
        if rx!(r"\d+").all(&p).len() != 1 {
            return None;
        }
        let named = || words(&p).iter().any(|w| units(w) > 3 && ask.iter().any(|a| twin(a, w)));
        (!unit.is_empty() && of.hit(&p[n.end..]) || named()).then(|| (x.name.clone(), p[n].parse::<u32>().unwrap_or(0)))
    });
    let (line, now) = only(lines)?;
    Some(Gauge { want, now, line, more, less })
}

/// The one of the two buttons that goes towards the number that was asked for, or None when it is there already.
pub fn notch(request: &str, seen: &Sight) -> Option<String> {
    let g = gauge(request, seen)?;
    match g.now.cmp(&g.want) {
        std::cmp::Ordering::Equal => None,
        std::cmp::Ordering::Less => Some(g.more),
        std::cmp::Ordering::Greater => Some(g.less),
    }
}

/// The line that has the number that was asked for, between the two buttons that change it. None while it is another.
pub fn level(request: &str, seen: &Sight) -> Option<String> {
    gauge(request, seen).filter(|g| g.now == g.want).map(|g| g.line)
}
