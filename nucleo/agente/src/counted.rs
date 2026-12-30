//! What a list or two lines of a screen say when they are counted: how many are so, who is ahead, what ran out, how much it went up,
//! what is still missing. The second half of `Landed` of the C#. A model that reads well still counts badly, and each rule here
//! answers only when the lines leave one reading.
use crate::keen::twin;
use crate::landed::{asked_for, only, rows, yes};
use crate::rx::{group, rx, Rx};
use crate::talk::written;
use boxbox_guarda::text::{plain, units, words};
use rust_decimal::Decimal;

/// What each item of the list says.
pub(crate) fn items(screen: &str) -> Vec<String> {
    rx!(r"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen).iter().map(|m| group(m, 1).to_owned()).collect()
}

/// "A lava-louça já acabou?", with "Situação: terminou às 14:10": yes, and the line that says it. None when another line says that
/// something is still going.
pub fn ended(request: &str, screen: &str) -> Option<String> {
    let asks = rx!(r"^(?:[oa]s? )?[a-z][a-z \-]{2,30} ja (?:acab|termin|ficou pront|ficaram pront|conclu)\w*\s*\?$|^(?:is|has|have) .{3,40} (?:done|finished|ended)(?: yet)?\s*\?$");
    if !asks.hit(plain(request).trim()) {
        return None;
    }
    let goes = rx!(r"\b(?:falta\w*|resta\w*|andamento|ainda|nao|lavando|secando|rodando|pausad\w+|left|remaining|running|not|still)\b|\d ?%");
    let over = rx!(r"\b(?:terminou|acabou|concluid[oa]|finalizad[oa]|pront[oa]|finished|done|completed)\b");
    let mut one = None;
    for m in rx!(r"(?m)^\s*\d+ texto (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen) {
        let line = group(&m, 1);
        let p = plain(line);
        if goes.hit(&p) || over.hit(&p) && one.replace(line.to_owned()).is_some() {
            return None;
        }
    }
    one.map(|line| yes(true, &line))
}

/// Every rule of here, in the order of the C#.
pub fn counted(request: &str, screen: &str) -> Option<String> {
    let all: [fn(&str, &str) -> Option<String>; 10] = [tally, lead, ended, out, rose, stocked, lacks, ahead, period, pays];
    all.iter().find_map(|f| f(request, screen))
}

/// "Quantas colmeias estão vazias?", with "Colmeia A, cheia" and "Colmeia B, vazia". Only when every item of the list is one of
/// them and says how it is.
pub fn tally(request: &str, screen: &str) -> Option<String> {
    let q = rx!(r"^\W*(?:quant[oa]s|how many) ([\p{L}]{3,}) (?:ja |ainda |still )?(?:estao|tao|sao|ficaram|continuam|are) (?:de |do |da )?([\p{L}]{4,})\W*$").caps(&plain(request)).map(|m| (group(&m, 1).to_owned(), group(&m, 2).to_owned()))?;
    let all = items(screen);
    let mut n = 0;
    for l in &all {
        let c = l.rfind(", ").filter(|c| *c > 0)?;
        if !words(&plain(&l[..c])).iter().any(|w| twin(w, &q.0)) {
            return None;
        }
        let how = words(&plain(&l[c + 2..]));
        let so = how.iter().any(|w| twin(w, &q.1));
        // "Quase vazia" is for somebody else to judge.
        if how.is_empty() || so && how.len() > 1 {
            return None;
        }
        n += usize::from(so);
    }
    let name = rx!(r"\p{L}+\s+(\p{L}+)").caps(request).map(|m| group(&m, 1).to_owned())?;
    (all.len() > 1 && n > 0).then(|| format!("{n} {name}."))
}

/// "Quem tá na frente?", "qual tá curando há mais tempo?", with "Marina, 47 pontos" in every line: the most or the least of the one
/// thing that all of them count. None in a tie, or when the lines do not count the same thing.
pub fn lead(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if !rx!(r"\b(?:qual|que|quem|which|who)\b").hit(&t) || rx!(r"\b(?:nao|not|segund[oa]|second|quant[oa]s?)\b").hit(&t) {
        return None;
    }
    let low = rx!(r"\b(?:menos|em ultimo|na lanterna|least|fewest)\b").hit(&t);
    let first = rx!(r"\b(?:na frente|na lideranca|liderando|lidera|ganhando|em primeiro|em ultimo|na lanterna|leading|winning)\b").hit(&t);
    let (mut unit, mut l) = (None::<String>, Vec::new());
    for line in items(screen) {
        let p = plain(&line);
        let c = rx!(r", (?:ha )?(\d{1,6}(?:,\d+)?) ([a-z]{3,})\W*$").caps(&p)?;
        let tail = line.rfind(", ").map_or("", |i| &line[i + 2..]);
        if rx!(r"\d+(?:,\d+)?").all(tail).len() != 1 || unit.as_ref().is_some_and(|u| !twin(u, group(&c, 2))) {
            return None;
        }
        unit.get_or_insert_with(|| group(&c, 2).to_owned());
        l.push((group(&c, 1).replace(',', ".").parse::<Decimal>().ok()?, line));
    }
    let unit = unit.filter(|_| l.len() > 1)?;
    let top = if low { l.iter().map(|x| x.0).min() } else { l.iter().map(|x| x.0).max() }?;
    let (_, best) = only(l.into_iter().filter(|x| x.0 == top))?;
    let ok = if first {
        rx!(r"^(?:pontos?|pts|vitorias?|gols?|points?|wins?|goals?)$").hit(&unit)
    } else {
        let time = rx!(r"^(?:min(?:uto)?s?|horas?|dias?|semanas?|mes|meses|anos?|days?|hours?|weeks?|months?|years?)$").hit(&unit);
        rx!(r"\b(?:mais|menos|most|more|least|fewest) ([a-z]{3,})\b").caps(&t).is_some_and(|of| {
            let of = group(&of, 1);
            time && matches!(of, "tempo" | "time") || twin(of, &unit)
        })
    };
    ok.then_some(best)
}

/// "Que cor acabou?", with "Azul, 120" and "Verde, 0": the one that has none left, when it is only one.
pub fn out(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let ran = rx!(r"\b(?:qual|que|which|what)\b.*\b(?:acabou|acabaram|zerou|zeraram|esgotou|esgotaram|em falta|ran out)\b").hit(&t);
    if !ran || rx!(r"\b(?:nao|not|quase|que (?:horas?|dia))\b").hit(&t) {
        return None;
    }
    let all = items(screen).iter().map(|l| {
        let m = rx!(r"^(\D+), (\d{1,6})(?: \p{L}+)?$").caps(l)?;
        Some((group(&m, 1).trim().to_owned(), group(&m, 2).parse::<u32>().ok()?))
    }).collect::<Option<Vec<_>>>()?;
    let many = all.len();
    let (one, _) = only(all.into_iter().filter(|x| x.1 == 0))?;
    (many > 1).then(|| format!("{one}."))
}

const MONTHS: [&str; 12] = ["janeiro", "fevereiro", "marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];

/// "Quanto a conta subiu desse mês pro anterior?", with one line for each month: this one less the one before it. The month before
/// is found by its name, and not by its place in the list.
pub fn rose(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let q = rx!(r"\bquanto\b.*\b(subiu|aumentou|encareceu|baixou|caiu|diminuiu)\b").caps(&t)?;
    let months = rx!(r"\b(?:d?est[ea]|d?ess[ea]) mes\b.*\b(?:anterior|passado)\b|\bmes (?:passado|anterior)\b").hit(&t);
    if !months || rx!(r"%|\bpor ?cento\b|\bporcentagem\b").hit(&t) {
        return None;
    }
    let less = rx!("^(?:baix|cai|dimin)").hit(group(&q, 1));
    let (mut cost, mut now, mut coin) = ([const { Vec::<Decimal>::new() }; 12], None, None::<String>);
    for line in items(screen) {
        let p = plain(&line);
        let at = MONTHS.iter().position(|m| p.strip_prefix(m).is_some_and(|r| !r.starts_with(|c: char| c.is_alphanumeric() || c == '_')))?;
        let c = only(rx!(r"(R\$|US\$|€) ?(\d+(?:\.\d{3})*),(\d{2})\b").all(&line).into_iter())?;
        if coin.as_ref().is_some_and(|had| had != group(&c, 1)) {
            return None;
        }
        coin = Some(group(&c, 1).to_owned());
        cost[at].push(format!("{}.{}", group(&c, 2).replace('.', ""), group(&c, 3)).parse().ok()?);
        if rx!(r"\b(?:este|esse) mes\b|\bmes atual\b").hit(&p) && now.replace(at).is_some() {
            return None;
        }
    }
    let now = now?;
    let ([here], [was]) = (cost[now].as_slice(), cost[(now + 11) % 12].as_slice()) else { return None };
    let d = if less { *was - *here } else { *here - *was };
    (d > Decimal::ZERO).then(|| format!("{} {}.", coin.unwrap_or_default(), written(d, 2, 2)))
}

/// "Tem tomada pra carregar o notebook?", with "Tomadas: 8, nas mesas": yes, and the line that says it. What it is for may follow
/// the name of the thing; which kind of it may not, because the line does not tell.
pub fn stocked(request: &str, screen: &str) -> Option<String> {
    let p = plain(request);
    let q = rx!(r"\btem ([a-z]{4,})(?: (?:pra|para) [a-z]+[aei]r\b[^?\d]*)?\s*\?$").caps(p.trim())?;
    let what = group(&q, 1);
    let lines = rx!(r"(?m)^\s*\d+ (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen);
    let lines = lines.iter().map(|m| rx!(r"^\S+ ").swap(group(m, 1), "").to_string());
    let one = only(lines.filter(|l| words(&plain(l)).iter().any(|w| twin(w, what))))?;
    let l = plain(&one);
    let c = rx!(r"^([a-z]+): (\d{1,5})\b(?![.,:/]\d)").caps(&l)?;
    if !twin(group(&c, 1), what) || rx!(r"\b(?:nao|sem|quebrad\w+|desligad\w+|ocupad\w+|not|broken)\b").hit(&l) {
        return None;
    }
    Some(yes(group(&c, 2).parse::<u32>().ok()? > 0, &one))
}

/// "Quantos pontos ainda faltam pra caneca?", with "Você tem 270 pontos" and "Caneca, 400 pontos": what it costs less what the
/// person has.
pub fn lacks(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let q = rx!(r"\bquant[oa]s? ([a-z]{3,}) (?:eu )?(?:ainda )?(?:faltam?|precis\w+|tenho que|need)\b.*\b(?:pra|para|pro|to)\b(.+)$").caps(&t)?;
    if !rx!(r"\b(?:ainda|falta\w*|juntar)\b").hit(&t) {
        return None;
    }
    let (unit, ask) = (group(&q, 1), words(group(&q, 2)).into_iter().filter(|w| units(w) > 3).collect::<Vec<_>>());
    let (mut have, mut cost) = (Vec::new(), Vec::new());
    for r in rx!(r"(?m)^\s*\d+ (texto|item) (.+?)\s*$").all(screen) {
        let l = plain(group(&r, 2));
        let all = rx!(r"(?<![\d.,])(\d{1,8}) ([a-z]{3,})\b").all(&l);
        let [n] = all.as_slice() else { continue };
        if !twin(group(n, 2), unit) {
            continue;
        }
        let v = group(n, 1).parse::<u32>().ok()?;
        if rx!(r"\b(?:voce tem|seu saldo|saldo|seus|you have|your balance)\b").hit(&l) {
            have.push(v);
        } else if words(&l[..n.get(0)?.start()]).iter().any(|w| ask.iter().any(|a| twin(a, w))) {
            cost.push(v);
        }
    }
    let (have, cost) = (only(have.into_iter())?, only(cost.into_iter())?);
    (cost > have).then(|| format!("{} {unit} ({cost} − {have}).", cost - have))
}

/// "Quem tá logo na minha frente?": the line before the one that says "Você", in a numbered list.
pub fn ahead(request: &str, screen: &str) -> Option<String> {
    let p = plain(request);
    let q = rx!(r"\bquem\b.*\b(?:(na minha frente|antes de mim|acima de mim)|(atras de mim|depois de mim|abaixo de mim))\b").caps(&p)?;
    let l = items(screen);
    let (mut last, mut me) = (None, None);
    for (i, line) in l.iter().enumerate() {
        let m = rx!(r"^(\d{1,4})(?:\.|º|ª|\))\s+(.+)$").caps(line)?;
        let n = group(&m, 1).parse::<u32>().ok()?;
        if last.is_some_and(|had| n != had + 1) {
            return None;
        }
        last = Some(n);
        if rx!(r"^(?:voce|eu|you|me)\b").hit(&plain(group(&m, 2))) && me.replace(i).is_some() {
            return None;
        }
    }
    let me = me?;
    let at = if q.get(1).is_some() { me.checked_sub(1)? } else { me + 1 };
    l.get(at).cloned()
}

/// "Pode fazer obra no sábado de tarde?", with "Obras no sábado: 09:00 às 12:00": no, and the line. The part of the day has to be
/// wholly inside the hours or wholly outside them.
pub fn period(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let q = rx!(r"\b(domingo|segunda|terca|quarta|quinta|sexta|sabado)(?:-feira)? (?:de|a|da|pela) (manha|tarde|noite)\b[^?]*\?").caps(&t)?;
    if !rx!(r"\b(?:pode|posso|da pra|da para|abre|funciona|esta aberto|ta aberto)\b").hit(&t) || rx!(r"\bnao\b").hit(&t) {
        return None;
    }
    let from = match group(&q, 2) {
        "manha" => 6 * 60,
        "tarde" => 12 * 60,
        _ => 18 * 60,
    };
    let (to, ask) = (from + 6 * 60, asked_for(request));
    let day = Rx::new(&format!(r"\b{}\b", group(&q, 1)));
    let mut one = None;
    for line in rows(screen) {
        let l = plain(&line);
        if !day.hit(&l) || rx!(r"\b(?:nao|exceto|menos|proibid\w+)\b").hit(&l) {
            continue;
        }
        let h = only(rx!(r"\b(\d{1,2}):(\d{2}) (?:as|a|ate) (\d{1,2}):(\d{2})\b").all(&l).into_iter())?;
        let about = |w: &String| units(w) > 3 && !rx!("^(?:domingo|segunda|terca|quarta|quinta|sexta|sabado)$").hit(w) && ask.iter().any(|x| twin(x, w));
        if one.is_some() || !words(&l).iter().any(about) {
            return None;
        }
        let at = |i: usize| group(&h, i).parse::<u32>().unwrap_or(0) * 60 + group(&h, i + 1).parse::<u32>().unwrap_or(0);
        one = Some((line.clone(), at(1), at(3)));
    }
    let (line, a, b) = one.filter(|x| x.2 > x.1)?;
    if b <= from || a >= to {
        return Some(yes(false, &line));
    }
    (a <= from.max(8 * 60) && b >= to.min(22 * 60)).then(|| yes(true, &line))
}

/// "Dá pra pagar com cartão?", with "Barracas aceitam dinheiro e cartão", or "Só aceitamos dinheiro".
pub fn pays(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let q = rx!(r"\b(?:pag(?:ar|o|a)|aceit\w+) (?:com |no |em |via )?(cartao|pix|dinheiro|debito|credito|boleto|vale)\b[^?]*\?").caps(&t)?;
    if rx!(r"\bnao\b|\b\d+ ?x\b|\bvezes\b").hit(&t) {
        return None;
    }
    let lines = rx!(r"(?m)^\s*\d+ (?:texto|item) (.+?)\s*$").all(screen);
    let one = only(lines.iter().map(|m| group(m, 1)).filter(|l| rx!(r"\b(?:aceit\w+|pagamento\w*|pag(?:ue|a|ar))\b").hit(&plain(l))))?;
    let l = plain(one);
    if rx!(r"\b(?:nao|sem|exceto|menos)\b").hit(&l) {
        return None;
    }
    let has = Rx::new(&format!(r"\b{}\b", group(&q, 1))).hit(&l);
    (has || rx!(r"\b(?:so|somente|apenas)\b").hit(&l)).then(|| yes(has, one))
}
