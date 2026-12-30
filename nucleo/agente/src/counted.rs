//! What a list or two lines of a screen say when they are counted: what is over, how much it went up, what there is, what is still
//! missing. The second half of `Landed` of the C#. A model that reads well still counts badly, and each rule here
//! answers only when the lines leave one reading.
use crate::keen::twin;
use crate::landed::{only, yes};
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
    let all: [fn(&str, &str) -> Option<String>; 5] = [ended, rose, stocked, lacks, pays];
    all.iter().find_map(|f| f(request, screen))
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
