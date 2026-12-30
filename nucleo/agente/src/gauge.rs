//! What a screen says when two of its lines are put side by side: how long until the hour, how much is saved, the hour with the name of what
//! was asked. The third part of `Landed` of the C#. Each rule answers only when the screen leaves one reading.
use crate::checks::asks;
use crate::keen::twin;
use crate::landed::{only, rows, small};
use crate::rather::{taps, Past};
use crate::rx::{group, rx, Rx};
use crate::talk::written;
use boxbox_guarda::guard::Sight;
use boxbox_guarda::text::{plain, words};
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
