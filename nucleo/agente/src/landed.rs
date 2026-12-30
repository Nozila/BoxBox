//! What the program sees by itself at the end of a task: that a line came to say what was asked, that it is being done again, and
//! which line of a list came last or won. `Landed` of the C#. Each rule answers only when the screen leaves one reading. In any
//! doubt it says nothing, and the AI goes on deciding.
use crate::aim;
use crate::checks::{asked, asks, single, then, toward};
use crate::clock::Moment;
use crate::counted::counted;
use crate::gauge;
use crate::keen::{twin, LIGHT};
use crate::proofs;
use crate::rx::{escape, group, rx, Rx};
use crate::sequel::{self, Figure};
use crate::talk::written;
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::{plain, units, words};
use rust_decimal::Decimal;
use std::collections::HashSet;
use std::sync::LazyLock;

static ORDERS: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!(r"\b(?:{LIGHT}|anot(?:a|e|ar)|escrev(?:e|a|er)|avis(?:a|e|ar)|abr(?:e|a|ir)|fech(?:a|e|ar)|apag(?:a|ue|ar)|cri(?:a|e|ar)|compr(?:a|e|ar)|imprim(?:e|a|ir)|envi(?:a|e|ar)|traz|traga|trazer|tir(?:a|e|ar)|set|put|change|make|open|close|add|write|send)\b")));
const UNITS: [&str; 11] = ["zero", "um", "dois", "tres", "quatro", "cinco", "seis", "sete", "oito", "nove", "dez"];

/// A word that says nothing by itself.
pub(crate) fn small(w: &str) -> bool {
    rx!(r"^(?:de|da|do|das|dos|em|na|no|nas|nos|a|o|as|os|e|com|para|pra|por|ao|hoje|agora|the|of|in|at|to|and|is|now|today)$").hit(w)
}

/// The lines of a screen that tell something. Kept from every screen it went through, to know which one is new.
pub fn rows(screen: &str) -> Vec<String> {
    let texts = rx!(r"(?m)^\s*(?:\d+ )?texto (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen);
    let tabs = rx!(r"(?m)^\s*(?:\d+ )?aba (.+?) \[selecionad[ao]\]\s*$").all(screen);
    texts.iter().chain(&tabs).map(|m| group(m, 1).trim().to_owned()).collect()
}

fn number(w: String) -> String {
    if matches!(w.as_str(), "normal" | "original" | "default" | "standard") {
        return "padrao".to_owned();
    }
    let i = match w.as_str() {
        "uma" => Some(1),
        "duas" => Some(2),
        _ => UNITS.iter().position(|u| *u == w),
    };
    i.map_or(w, |i| i.to_string())
}

fn digits(w: &str) -> bool {
    rx!(r"^\d+$").hit(w)
}

/// The words, with "dois" as "2".
fn told(text: &str) -> Vec<String> {
    words(&plain(text)).into_iter().map(number).collect()
}

/// What is wanted, without what is refused ("inteira não"), without how it was ("tá em polegada", "de terça pra quinta") and
/// without what goes away ("troca a Ana por Bia").
pub fn wanted(request: &str) -> String {
    let t = rx!(r"\b(um|dois|tres|quatro|cinco|\d+) e meio\b").change(&plain(request), |m| format!("{},5", number(group(m, 1).to_owned())));
    let t = rx!(r"(?:^|(?<=[,.;:!]))[^,.;:!]*\bnao (?:quero|queria|precis\w+|gosto|gostei|interessa)\b\s*(?=[,.;:!]|$)").swap(&t, " ");
    let t = rx!(r"(?:^|(?<=[,.;:!]))[^,.;:!]*\bnao\b\s*(?=[,.;:!]|$)").swap(&t, " ");
    let t = rx!(r"\b(?:nao|sem|nunca|em vez d[eoa]|no lugar d[eoa]|menos|exceto|not|without|instead of|except)\b[^,.;:!]*").swap(&t, " ");
    let t = rx!(r"\b(?:ta|esta|estao|tava|estava|era|is|was) (?:(?:em|no|na|com|in|on|at) )?[\p{L}\d]+").swap(&t, " ");
    // "De terça pra quinta", and not "um de meia pra mim".
    let t = rx!(r"\b(?:de|do|da|from) [\p{L}\d]+ (?=(?:pra|para|pro|to)\b(?! (?:mim|eu|elas?|eles?|a gente|nos|me|us|him|her)\b))").swap(&t, " ");
    let gone = rx!(r"\b(troc\w*|troqu\w*|substitu\w*|replace) (?:(?:o|a|os|as|the) )?[\p{L}\d]+ (?=(?:por|pelo|pela|with|by)\b)");
    let (mut out, mut at) = (String::new(), 0);
    for m in gone.all(&t) {
        let Some(whole) = m.get(0) else { continue };
        out.extend([&t[at..whole.start()], group(&m, 1), " "]);
        at = whole.end();
    }
    out + &t[at..]
}

/// The words that say what is wanted: not the orders, not what was refused, not the small ones. `Landed.Asked`.
pub(crate) fn asked_for(request: &str) -> Vec<String> {
    words(&plain(&wanted(request))).into_iter().filter(|w| units(w) > 3 && !small(w) && !ORDERS.hit(w)).collect()
}

/// "Bota em centímetro": "Régua em polegadas" became "Régua em centímetros". The new line, or None. Every word that changed has
/// to be of the request, and every number of the request has to be there.
pub fn turned(request: &str, was: &HashSet<String>, screen: &str) -> Option<String> {
    if asks(request) || asked(request) || then(request).is_some() {
        return None;
    }
    let t = wanted(request);
    if rx!(r"\b(?:depois|tambem|cada|todos|todas|then|also|each|all|every)\b|\be (?:o|a|os|as|um|uma|pro|pra|no|na)\b").hit(&t) || ORDERS.all(&t).len() > 1 {
        return None;
    }
    // Somebody was named, and is not here.
    let here = plain(screen);
    if rx!(r"(?<=[\p{Ll},] )\p{Lu}\p{Ll}{2,}").all(request.trim()).iter().any(|m| !here.contains(&plain(group(m, 0)))) {
        return None;
    }
    let ask = told(&t);
    let of = |w: &String| ask.iter().any(|x| if digits(w) || units(w) < 4 { x == w } else { twin(x, w) });
    let old: HashSet<String> = was.iter().flat_map(|b| words(&plain(b))).collect();
    let before: Vec<Vec<String>> = was.iter().map(|b| told(b)).collect();
    rows(screen).into_iter().filter(|line| !was.contains(line)).find(|line| {
        let now = told(line);
        if ask.iter().any(|w| digits(w) && w != "1" && !now.contains(w)) {
            return false;
        }
        if whole(line, &ask, &old) {
            return true;
        }
        before.iter().any(|then| {
            if !now.iter().any(|w| units(w) > 3 && !digits(w) && then.contains(w)) || then.iter().all(|w| now.contains(w)) {
                return false;
            }
            let fresh: Vec<&String> = now.iter().filter(|w| !then.contains(w) && !small(w)).collect();
            fresh.iter().any(|w| units(w) > 3 || digits(w)) && fresh.into_iter().all(of)
        })
    })
}

/// "Racha em três partes iguais", and a line came saying "3 partes de R$ 30,00": every word of it is of the request, and what it
/// costs is only what follows. The number has to be there, and a word that was not on the screen.
fn whole(line: &str, ask: &[String], old: &HashSet<String>) -> bool {
    let (mut texts, mut numbers, mut fresh) = (0, 0, false);
    for w in told(&rx!(r"(?:R\$|US\$|\$|€)\s?\d[\d.,]*").swap(line, " ")).iter().filter(|w| !small(w)) {
        if !ask.iter().any(|x| if digits(w) || units(w) < 4 { x == w } else { twin(x, w) }) {
            return false;
        }
        numbers += usize::from(digits(w));
        texts += usize::from(!digits(w) && units(w) > 3);
        fresh |= !old.contains(w);
    }
    fresh && texts > 0 && numbers > 0
}

/// "No total, quanto deu o conserto?", with "Mão de obra: R$ 120,00" and "Madeira: R$ 85,00": all of them, when all are money
/// that was charged and nothing on the screen says it by itself.
pub fn total(request: &str, figures: &[Figure]) -> Option<String> {
    let t = plain(request);
    let all_of = rx!(r"\b(?:no total|ao todo|tudo junto|somando tudo|in total|altogether)\b");
    if !all_of.hit(&t) || rx!(r"\b(?:falt\w*|sobr\w+|rest\w+|left|menos|sem|without)\b").hit(&t) {
        return None;
    }
    let all: Vec<Figure> = figures.iter().filter(|f| f.unit.ends_with('$') || f.unit == "€").cloned().collect();
    let other = rx!(r"\b(?:descont\w*|pag[oa]s?|entrada|sinal|saldo|limite|troco|antes|media|cada|parcela|por|orcamento|total|subtotal|credito|devolv\w*|discount|paid|balance|limit|average|each|per|budget)\b");
    if !(2..=8).contains(&all.len()) || all.iter().any(|f| f.unit != all[0].unit || other.hit(&plain(&f.name))) {
        return None;
    }
    sequel::sum("soma", None, &all)
}

/// The lines of a list, with what each one says.
fn lines(screen: &str) -> Vec<String> {
    rx!(r"(?m)^\s*(?:\d+ )?(?:item|texto) (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen).iter().map(|m| group(m, 1).to_owned()).collect()
}

/// The only one of them. None when there is none, or more than one.
pub(crate) fn only<T>(mut l: impl Iterator<Item = T>) -> Option<T> {
    let one = l.next()?;
    l.next().is_none().then_some(one)
}

pub(crate) fn yes(is: bool, line: &str) -> String {
    format!("{}. {}.", if is { "Sim" } else { "Não" }, line.trim_end_matches('.'))
}

/// "Ainda cabe mais gente no barco das dez?", with "Barco das 10:00, 12 lugares, 10 ocupados": yes, and the line that shows it.
/// The only line that has both numbers and is the one asked about.
pub fn room(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let asks_room = rx!(r"\b(?:cabe|cabem|tem (?:vagas?|lugar(?:es)?)|(?:vagas?|lugar(?:es)?) (?:livres?|sobrando)|(?:esta|ta) (?:cheio|cheia|lotad[oa])|lotou|any (?:seats|room)|is there room|full)\b");
    if !t.contains('?') || !asks_room.hit(&t) || rx!(r"\b(?:qual|quais|quant[oa]s?|which|how many)\b").hit(&t) {
        return None;
    }
    let (ask, hour) = (told(request), proofs::hour(request));
    let seats = rx!(r"(\d+) (?:lugares|vagas|assentos|cadeiras|pessoas no maximo|seats|spots|places)\b");
    let taken = rx!(r"(\d+) (?:ocupad|inscrit|vendid|reservad|preenchid|confirmad|taken|sold|booked|filled)\w*");
    let meant = |l: &str, p: &str| match rx!(r"(?<!\d)(\d{1,2})(?::|h)(\d{2})?(?!\d)").caps(p) {
        Some(h) => {
            let sharp = matches!(group(&h, 2), "" | "00") && group(&h, 1).parse::<u8>().is_ok_and(|n| ask.contains(&n.to_string()));
            sharp || hour.as_ref().is_some_and(|r| r.hit(p))
        }
        None => words(&plain(l.split([',', ':']).next().unwrap_or(""))).iter().any(|w| units(w) > 3 && ask.contains(w)),
    };
    let found = lines(screen).into_iter().filter_map(|l| {
        let p = plain(&l);
        let (of, gone) = (seats.caps(&p)?, taken.caps(&p)?);
        let free = group(&of, 1).parse::<i64>().ok()? - group(&gone, 1).parse::<i64>().ok()?;
        meant(&l, &p).then_some((l, free))
    });
    let (line, free) = only(found)?;
    let full = rx!(r"\b(?:cheio|cheia|lotad[oa]|lotou|full)\b").hit(&t);
    (free >= 0).then(|| yes((free > 0) != full, &line))
}

/// "Em que página fala de vazamento?", and the line says "Instalação, página 5": it is about something else. True when what the
/// question is about is neither in the line nor in the name of the window.
pub fn offtopic(request: &str, line: &str, screen: &str) -> bool {
    if !asks(request) {
        return false;
    }
    let p = plain(request);
    let about = rx!(r"\b(?:fala|falam|trata|tratam|explica|explicam|ensina|talks|tells|explains) (?:mal |bem )?(?:como (?:se |eu )?[a-z]{2,}[aei]r )?(?:(?:de|do|da|dos|das|sobre|about|of|a|o|as|os|the|como) )*([a-z]{4,})");
    let Some(m) = about.caps(&p) else { return false };
    let head = rx!(r"^Janela: [^\r\n]*").caps(screen).map_or(String::new(), |m| group(&m, 0).to_owned());
    !words(&plain(&format!("{line} {head}"))).iter().any(|w| twin(w, group(&m, 1)))
}

/// "15/03/2027", as the only date of the text.
fn dated(s: &str) -> Option<Moment> {
    let all = rx!(r"(?<![\d/])(\d{1,2})/(\d{1,2})/(\d{4})(?![\d/])").all(s);
    let [m] = all.as_slice() else { return None };
    let n = |i| group(m, i).parse::<i64>().ok();
    Moment::new(n(3)?, n(2)?, n(1)?, 0, 0)
}

/// "A farinha de milho tá vencida?", with "Farinha de milho, vence em 15/03/2027": the calendar answers, and not a guess. Today is
/// what the screen says it is, or what the clock says. The only line whose whole name was asked about.
pub fn stale(request: &str, screen: &str, now: Moment) -> Option<String> {
    let t = plain(request);
    if !t.contains('?') || rx!(r"\b(?:qual|quais|quant[oa]s?|quando|que dia|which|when|how)\b").hit(&t) {
        return None;
    }
    let gone = rx!(r"\b(?:vencid[oa]s?|venceu|venceram|expirou|expirad[oa]s?|expired|fora da validade|passou da validade)\b").hit(&t);
    let good = rx!(r"\b(?:(?:na|dentro da) validade|ainda (?:vale|esta valend\w+|ta valend\w+)|still valid)\b").hit(&t);
    if gone == good {
        return None;
    }
    let shown = plain(screen);
    let says = rx!(r"\b(?:hoje|today)(?: e| is)?:? (\d{1,2}/\d{1,2}/\d{4})").caps(&shown).and_then(|m| dated(group(&m, 1)));
    let (today, ask) = (says.unwrap_or(now), words(&t));
    let found = lines(screen).into_iter().filter_map(|l| {
        let end = dated(&l).filter(|_| rx!(r"\b(?:venc|valid|expir)").hit(&plain(&l)))?;
        let name = words(&plain(l.split([',', ':', ';', '(']).next().unwrap_or("")));
        let mut name = name.iter().filter(|w| units(w) > 2 && !small(w) && !rx!(r"^(?:venc|valid|expir)").hit(w)).peekable();
        (name.peek().is_some() && name.all(|w| ask.iter().any(|a| a == w || twin(a, w)))).then_some((l, end))
    });
    let (line, end) = only(found)?;
    Some(yes((end.date() < today.date()) == gone, &line))
}

const OUT: &str = "tirar|remover|apagar|excluir|deletar|remove|delete|erase";

/// "Sopa em vez de macarrão", and the button only takes away, with another one beside it that changes one thing for another. Or
/// "some com a coluna", and the button puts one in. The right one, or None.
pub fn swap<'a>(request: &str, label: &str, others: &[&'a str]) -> Option<&'a str> {
    let (t, label) = (plain(request), plain(label));
    let label = label.trim();
    let puts = rx!(r"^(?:inserir|adicionar|incluir|criar|nov[oa]|insert|add|create|new)\b").hit(label);
    let takes = rx!(r"\b(?:som(?:e|ir) com|acab(?:a|e|ar) com|tir(?:a|e|ar)|remov(?:a|e|er)|apag(?:a|ue|ar)|exclu(?:a|i|ir)|elimin(?:a|e|ar)|get rid of|remove|delete)\b").hit(&t);
    let also = rx!(r"\b(?:p[oô]e|ponha|bot(?:a|e)|coloc(?:a|que|ar)|inclu\w+|insir\w+|inser\w+|adicion\w+|cri(?:a|e|ar)|nov[oa]s?|add|insert|create|new|put)\b").hit(&t);
    if puts && takes && !also {
        let want = words(&t);
        let out = Rx::new(&format!("^(?:{OUT}|eliminar)$"));
        return others.iter().copied().find(|o| {
            let w = words(&plain(o));
            w.len() > 1 && out.hit(&w[0]) && w.iter().any(|x| *x != w[0] && units(x) > 3 && want.contains(x))
        });
    }
    let trades = rx!(r"\b(?:em vez d[eoa]s?|no lugar d[eoa]s?|instead of|rather than|(?:troc|substitu|replac)\w* .+ (?:por|pel[oa]|with|by))\b").hit(&t);
    if !trades || !Rx::new(&format!(r"^(?:{OUT})\b")).hit(label) {
        return None;
    }
    others.iter().copied().find(|o| rx!(r"^(?:trocar|mudar|substituir|alterar|change|replace|swap)\b").hit(plain(o).trim()))
}

/// "Acaba com essa vibração": "Aplicar" was pressed and a new line says "Alterações aplicadas: vibração desligada". That line, or
/// None when it says that it failed, or that it went the other way.
pub fn applied(request: &str, pressed: &str, was: &HashSet<String>, screen: &str) -> Option<String> {
    let keeps = rx!(r"^(?:aplicar|salvar|confirmar|concluir|guardar|gravar|enviar|ok|apply|save|confirm|done|send)\b");
    if asks(request) || then(request).is_some() || !keeps.hit(plain(pressed).trim()) {
        return None;
    }
    let ask: Vec<String> = words(&wanted(request)).into_iter().filter(|w| units(w) > 4).collect();
    let (way, kept) = (toward(request), rx!(r"\b(?:aplicad|salv[ao]|enviad|guardad|gravad|concluid|atualizad|applied|saved|sent|updated)\w*\b"));
    rows(screen).into_iter().filter(|line| !was.contains(line)).find(|line| {
        let p = plain(line);
        let failed = rx!(r"\b(?:nao|sem|erro|falh\w+|not|error|failed)\b").hit(&p);
        let other = way > 0 && rx!(r"\b(?:deslig|desativ)\w+|\boff\b").hit(&p) || way < 0 && rx!(r"\b(?:ligad|ativad)\w*|\bon\b").hit(&p);
        kept.hit(&p) && !failed && !other && words(&p).iter().any(|w| units(w) > 4 && !kept.hit(w) && ask.iter().any(|a| twin(a, w)))
    })
}

/// "Quem vai cantar o solo?", with "Regência: Ana" and "Solo: Helena": the line that has the very name of what was asked. Only one
/// can have it.
pub fn role(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if !rx!(r"^\W*(?:e )?(?:quem|who)\b").hit(&t) || rx!(r"\b(?:nao|not|mais|menos|most|least)\b").hit(&t) {
        return None;
    }
    let ask = words(&t);
    let all = rx!(r"(?m)^\s*(?:\d+ )?(?:texto|item) (\p{L}[\p{L} ]{2,30}): (\p{Lu}[\p{L} ]{1,40})\s*$").all(screen);
    let one = only(all.iter().filter(|m| {
        let name = words(&plain(group(m, 1)));
        let mut name = name.iter().filter(|w| !small(w)).peekable();
        name.peek().is_some() && name.all(|w| ask.contains(w))
    }))?;
    (all.len() > 1).then(|| format!("{}: {}", group(one, 1), group(one, 2).trim()))
}

/// What the program answers by itself from what is on the screen, before any AI: room, expiry, who does what, the next dose, how
/// many instalments, how much it grew.
pub fn sure(request: &str, screen: &str, now: Moment) -> Option<String> {
    room(request, screen)
        .or_else(|| stale(request, screen, now))
        .or_else(|| role(request, screen))
        .or_else(|| gauge::at(request, screen))
        .or_else(|| dose(request, screen))
        .or_else(|| parts(request, screen))
        .or_else(|| grew(request, screen))
        .or_else(|| counted(request, screen))
        .or_else(|| gauge::until(request, screen))
        .or_else(|| gauge::saves(request, screen))
        .or_else(|| gauge::heads(request, screen))
        .or_else(|| aim::lapse(request, screen))
        .or_else(|| aim::best(request, "", screen))
        .or_else(|| gauge::unpriced(request, screen))
}

/// "Que horas ele toma o xarope de novo?", with "De 6 em 6 horas" and "Última dose: hoje, 08:00": the next one is a sum. None when
/// the screen says it by itself or there is more than one of each.
pub fn dose(request: &str, screen: &str) -> Option<String> {
    let (t, s) = (plain(request), plain(screen));
    let when = rx!(r"\b(?:que horas|quando|what time|when)\b").hit(&t) && rx!(r"\b(?:de novo|outra vez|proxim[oa]s?|again|next)\b").hit(&t);
    if !when || rx!(r"\b(?:proxim[oa]|next)\b[^\r\n]*\d{1,2}[:h]\d{2}").hit(&s) {
        return None;
    }
    let every = only(rx!(r"\b(?:de \d{1,2} em|a cada|every) (\d{1,2}) ?(?:h|horas?|hours?)\b").all(&s).into_iter())?;
    let last = only(rx!(r"\b(?:ultim[oa]|last)\b[^\r\n\d]*(\d{1,2})[:h](\d{2})\b").all(&s).into_iter())?;
    let n = |t: &str| t.parse::<u32>().ok();
    let (step, hour, minute) = (n(group(&every, 1))?, n(group(&last, 1))?, n(group(&last, 2))?);
    if !(1..=24).contains(&step) || hour > 23 || minute > 59 {
        return None;
    }
    let to = hour + step;
    Some(format!("{:02}:{minute:02}{}.", to % 24, if to > 23 { " do dia seguinte" } else { "" }))
}

/// "Quantos andares a obra subiu esse ano?", with "Em janeiro: 4 andares" and "Hoje: 11 andares": what is there now less what there
/// was. Only with one line of each, of the same thing.
pub fn grew(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let q = rx!(r"\b(?:quant[oa]s?|how (?:many|much)) (?:mais )?([\p{L}]{3,})?.*\b(subiu|cresceu|aumentou|engordou|ganhou|avancou|baixou|caiu|diminuiu|emagreceu|perdeu|grew|gained|rose|lost|dropped)\b").caps(&t)?;
    let less = rx!(r"^(?:baix|cai|dimin|emag|perd|lost|drop)").hit(group(&q, 2));
    let (mut olds, mut news) = (Vec::new(), Vec::new());
    for line in rows(screen) {
        let p = plain(&line);
        let Some(m) = rx!(r"^(.{2,30}?): (\d{1,6}(?:,\d+)?) ?([\p{L}]{1,20})\b").caps(&p) else { continue };
        let Ok(v) = group(&m, 2).replace(',', ".").parse::<Decimal>() else { continue };
        let one = (v, group(&m, 3).to_owned(), rx!(r": \d+(?:,\d+)? ?(\p{L}+)").caps(&line).map_or(String::new(), |m| group(&m, 1).to_owned()));
        if rx!(r"\b(?:hoje|agora|atual|atualmente|now|today|current)\b").hit(group(&m, 1)) {
            news.push(one);
        } else if rx!(r"\b(?:antes|inicio|comeco|inicial|ano passado|mes passado|(?:em|no|na|in) (?:janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro)|before|start|initial|last (?:year|month))\b").hit(group(&m, 1)) {
            olds.push(one);
        }
    }
    let ((was, unit, _), (now, last, said)) = (only(olds.into_iter())?, only(news.into_iter())?);
    if unit != last && !twin(&unit, &last) || if less { was <= now } else { now <= was } {
        return None;
    }
    let asked = group(&q, 1);
    if !asked.is_empty() && asked != last && !twin(asked, &last) && units(&last) > 2 {
        return None;
    }
    Some(format!("{} {said}.", written((now - was).abs(), 0, 2).replace('.', "")))
}

/// "Quando é o próximo eclipse que dá pra ver daqui?", answered with "20/01, não visível daqui" when the next line says "visível
/// daqui": the first one that does not deny it. None: nothing to correct.
pub fn denied(request: &str, says: &str, screen: &str) -> Option<String> {
    let (t, said) = (plain(request), plain(says));
    if rx!(r"\b(?:nao|sem|not|without)\b").hit(&t) || !rx!(r"\b(?:proxim[oa]|primeir[oa]|next|first)\b.*\b(?:que|com|that|with)\b").hit(&t) {
        return None;
    }
    let what = rx!(r"\bnao ([\p{L}]{4,})\b").caps(&said)?;
    let what = escape(group(&what, 1));
    let (is, not) = (Rx::new(&format!(r"\b{what}\b")), Rx::new(&format!(r"\bnao {what}\b")));
    let mut all = rows(screen);
    all.extend(rx!(r"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen).iter().map(|m| group(m, 1).trim().to_owned()));
    let at = all.iter().position(|r| said.contains(&plain(r.split(", ").next().unwrap_or(""))) && not.hit(&plain(r)))?;
    all[at + 1..].iter().find(|r| is.hit(&plain(r)) && !not.hit(&plain(r))).map(|r| format!("{}.", r.trim_end_matches('.')))
}

/// "Dá pra pagar em 10 vezes?", with "Cartão: em até 12 vezes sem juros": yes, and the line that says it.
pub fn parts(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let m = rx!(r"\b(?:em|in) (\d{1,2}) ?(?:x|vezes|parcelas|installments|payments)\b[^?]*\?").caps(&t)?;
    let found = lines(screen).into_iter().filter_map(|l| {
        let p = plain(&l);
        let most = rx!(r"\b(?:ate|up to) (\d{1,2}) ?(?:x|vezes|parcelas|installments|payments)\b").caps(&p)?;
        Some((l, group(&most, 1).parse::<u32>().ok()?))
    });
    let (line, most) = only(found)?;
    Some(yes(group(&m, 1).parse::<u32>().ok()? <= most, &line))
}

/// "Avisa que eu não vou poder ir": "Não vou" was pressed, and now it says "Sua resposta: não vou". The words of the button are of
/// the request, and they became the state. That line, or None.
pub fn echo(request: &str, pressed: &str, was: &HashSet<String>, screen: &str) -> Option<String> {
    let p = plain(pressed);
    let p = p.trim();
    if words(p).len() < 2 || asks(request) || !single(request) || !Rx::new(&format!(r"\b{}\b", escape(p))).hit(&plain(request)) {
        return None;
    }
    let state = |line: &str| line.find(": ").filter(|c| *c > 0).is_some_and(|c| plain(&line[c + 2..]).trim().trim_end_matches('.') == p);
    rows(screen).into_iter().find(|line| !was.contains(line) && state(line))
}

/// "Acrescenta uma linha no fim dessa tabela": "Inserir linha abaixo" was pressed, and a new line says "Linha 6, vazia, no fim da
/// tabela". Three things of the request in one line that was not there, right after the button that speaks of the first. A question,
/// or a button that only opens something, is not a result.
pub fn many(request: &str, pressed: &str, was: &HashSet<String>, screen: &str) -> Option<String> {
    let name = words(&plain(pressed));
    let first = name.first().filter(|w| name.len() > 1 && rx!(r"^[a-z]{3,}[aei]r$").hit(w))?;
    if rx!(r"^(?:abrir|ver|mostrar|exibir|editar|buscar|procurar|filtrar|voltar|escolher|selecionar)$").hit(first) || asks(request) || asked(request) || !single(request) {
        return None;
    }
    if Rx::new(&format!(r"(?m)^\s*\d+ botao (?:sim|confirm|cancel|continu|yes|{})", head(first))).hit(&plain(screen)) {
        return None;
    }
    let ask: Vec<String> = words(&wanted(request)).into_iter().filter(|w| units(w) > 2 && !small(w) && !ORDERS.hit(w)).collect();
    if !name.iter().any(|w| w != first && units(w) > 3 && ask.contains(w)) {
        return None;
    }
    let fails = |line: &str| line.contains('?') || rx!(r"\b(?:nao|sem|antes|erro|falh\w+|not|error|failed|before)\b").hit(&plain(line));
    rows(screen).into_iter().find(|line| !was.contains(line) && !fails(line) && words(&plain(line)).into_iter().filter(|w| ask.contains(w)).collect::<HashSet<_>>().len() > 2)
}

/// "Tira a falta da Helena", and the line still says "Helena, falta justificada": what had to go is there, beside the name. That
/// line, or None.
pub fn still(request: &str, screen: &str) -> Option<String> {
    if asks(request) {
        return None;
    }
    let p = plain(request);
    let m = rx!(r"\b(?:tir(?:a|e|ar)|remov(?:a|e|er)|apag(?:a|ue|ar)|remove|delete|clear) (?:a|o|as|os|the|essa|esse) ([a-z]{4,}) (?:del[ae]|d[aoe]|from|of)\b").caps(&p)?;
    let who = only(rx!(r"(?<=[\p{Ll},.] )\p{Lu}\p{Ll}{2,}").all(request.trim()).iter().map(|n| plain(group(n, 0))))?;
    rx!(r"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen).iter().map(|r| group(r, 1)).find(|l| {
        let l = words(&plain(l));
        let at = |w: &str| l.iter().position(|x| x == w);
        at(&who).zip(at(group(&m, 1))).is_some_and(|(who, what)| who < what)
    }).map(|l| l.trim().to_owned())
}

/// The first four letters.
fn head(w: &str) -> String {
    w.chars().take(4).collect()
}

/// "Fechei uma aba sem querer": "Reabrir aba fechada" was pressed, and there is a line that was not there, saying "reaberta". What
/// was pressed has to be about what was asked, by two words.
pub fn redid(request: &str, pressed: &str, was: &HashSet<String>, screen: &str) -> Option<String> {
    if asks(request) || asked(request) {
        return None;
    }
    let (name, ask) = (words(&plain(pressed)), words(&plain(request)));
    let first = name.first().filter(|w| name.len() > 1 && rx!(r"^[a-z]{4,}[aei]r$").hit(w))?;
    let near = |w: &str| ask.iter().any(|x| x == w || units(x) > 4 && units(w) > 4 && head(x) == head(w));
    if name.iter().filter(|w| *w != first && units(w) > 2 && !small(w) && near(w)).count() < 2 {
        return None;
    }
    let did = Rx::new(&format!("^{}[a-z]*(?:[aiu]d|rt|st|it)[oa]s?$", head(first)));
    rows(screen).into_iter().find(|line| !was.contains(line) && words(&plain(line)).iter().any(|w| did.hit(w)))
}

/// "A máquina já lavou tudo, agora é só secar", and the screen says "Lavando": it is doing again what was already done. What it
/// says, or None.
pub fn again(request: &str, screen: &str) -> Option<String> {
    let p = plain(request);
    let m = rx!(r"\bja (?:foi |foram )?([a-z]{3,}?)(?:ou|eu|iu|aram|eram|iram|ei|ad[oa]s?|id[oa]s?)\b").caps(&p)?;
    let now = Rx::new(&format!(r"(?m)^(?:janela: |\s*(?:\d+ )?texto )[^\r\n]*?\b({}(?:ando|endo|indo))\b", escape(group(&m, 1))));
    let s = plain(screen);
    let on = now.caps(&s)?;
    Some(format!("a tela diz “{}”, e isso a pessoa disse que já foi feito: pare e faça o que falta", group(&on, 1)))
}

/// "Vai ter intérprete na palestra de abertura?", and the list has "Palestra de abertura, 09:00": the answer is inside. The only
/// one that says two words of the question, and that was not opened yet.
pub fn inside<'s>(request: &str, seen: &'s Sight, past: &dyn Fn(&str) -> bool) -> Option<&'s Spot> {
    if seen.shut.is_some() || !asks(request) { None } else { spoken(request, seen, past) }
}

/// "Encerra a votação da fachada", in front of a list with "Cor da fachada, aberta" and with no button that does it: it is inside
/// that line. The line, or None.
pub fn entry(request: &str, seen: &Sight, past: &dyn Fn(&str) -> bool) -> Option<String> {
    if seen.shut.is_some() {
        return None;
    }
    if asks(request) {
        return own(request, seen).filter(|name| !past(name));
    }
    let all = words(&plain(request));
    let does = |x: &Spot| {
        let name = words(&plain(&x.name));
        name.first().is_some_and(|w| units(w) > 3 && all.iter().any(|a| units(a) > 3 && head(a) == head(w)))
    };
    if seen.spots.iter().any(|x| !x.off && matches!(x.kind.as_str(), "botão" | "menu") && does(x)) {
        return None;
    }
    spoken(request, seen, past).map(|s| s.name.clone())
}

/// The one line that says two words of the request, more than any other, and that was not opened yet.
fn spoken<'s>(request: &str, seen: &'s Sight, past: &dyn Fn(&str) -> bool) -> Option<&'s Spot> {
    let ask: Vec<String> = words(&plain(request)).into_iter().filter(|w| units(w) > 3).collect();
    let (mut best, mut most, mut tie) = (None, 1, false);
    for x in &seen.spots {
        if x.off || x.name.is_empty() || !matches!(x.kind.as_str(), "item" | "link" | "aba") || past(&x.name) {
            continue;
        }
        let same: HashSet<String> = words(&plain(&x.name)).into_iter().filter(|w| units(w) > 3 && ask.iter().any(|a| twin(a, w))).collect();
        if same.len() < 2 || same.len() < most {
            continue;
        }
        tie = same.len() == most && best.is_some();
        (most, best) = (same.len(), Some(x));
    }
    if best.is_some() {
        return best.filter(|_| !tie);
    }
    // "Encerra a votação da fachada", with "Cor da fachada, aberta": one word is enough when it is of one item alone, and not of the
    // whole window.
    // What says two of its words is there and cannot be opened, or was: another one is not what was asked for.
    let more = |x: &Spot| words(&plain(&x.name)).iter().filter(|w| units(w) > 3 && ask.iter().any(|a| twin(a, w))).collect::<HashSet<_>>().len() > 1;
    if seen.spots.iter().any(more) {
        return None;
    }
    let title = words(&plain(&seen.title));
    let tells = |w: &String| units(w) > 4 && !ORDERS.hit(w) && !title.iter().any(|h| twin(h, w)) && ask.iter().any(|a| twin(a, w));
    only(seen.spots.iter().filter(|x| !x.off && x.kind == "item" && words(&plain(&x.name)).iter().any(tells))).filter(|x| !past(&x.name))
}

/// "Nesse ônibus tem wifi?", with "Sua passagem: leito, 22:00" and an item "Leito, 22:00": what is asked is about that one, and it
/// opens. Only when one item alone is it.
fn own(request: &str, seen: &Sight) -> Option<String> {
    if !rx!(r"\b(?:nesse|nessa|neste|nesta|desse|dessa|deste|desta|esse|essa|este|esta|meu|minha|my|this)\b").hit(&plain(request)) {
        return None;
    }
    let mut one: Option<(usize, &Spot)> = None;
    for t in seen.spots.iter().filter(|t| t.kind == "texto") {
        let text = plain(&t.name);
        let Some(m) = rx!(r"^(?:sua|seu|minha|meu|your|my) [^:]{2,30}: (.{3,})$").caps(&text) else { continue };
        let mine = words(group(&m, 1));
        for (i, s) in seen.spots.iter().enumerate().filter(|(_, s)| !s.off && s.kind == "item") {
            let name = words(&plain(&s.name));
            if name.is_empty() || !name.iter().all(|x| mine.contains(x)) {
                continue;
            }
            if one.is_some_and(|o| o.0 != i) {
                return None;
            }
            one = Some((i, s));
        }
    }
    one.map(|o| o.1.name.clone())
}

/// What puts the rows in order.
#[derive(Clone, Copy, PartialEq, Eq)]
enum By {
    Date,
    Number,
}

/// "Qual nasceu por último", "quem ganhou a votação": the row, by its dates or its numbers. Every row has to have one, and only one.
pub fn first(request: &str, says: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if !rx!(r"\b(?:qual|quais|que|quem|which|what|who)\b").hit(&t) || rx!(r"\b(?:nao|penultim\w*|segund[oa]|terceir[oa]|proxim[oa]s?|da (?:lista|fila)|not|second|third|next)\b").hit(&t) {
        return None;
    }
    let ways = [
        (By::Date, true, rx!(r"\bpor ultimo\b|\bultim[oa]\b|\bmais recente\b|\b(?:last|latest|newest)\b").hit(&t)),
        (By::Date, false, rx!(r"\bprimeir[oa]\b|\bmais antig[oa]\b|\b(?:first|oldest|earliest)\b").hit(&t)),
        (By::Number, true, rx!(r"\b(?:ganhou|venceu|vencedor\w*|mais votad[oa]s?|won|winner)\b").hit(&t)),
        (By::Number, false, rx!(r"\b(?:perdeu|menos votad[oa]s?|lost)\b").hit(&t)),
    ];
    let mut one = ways.into_iter().filter(|w| w.2);
    let (Some((by, up, _)), None) = (one.next(), one.next()) else { return None };
    let say = plain(says);
    let (mut best, mut tie, mut named, mut count) = (None::<(f64, String)>, false, false, 0);
    let (mut unit, mut years, mut bare, mut winter, mut turn) = (None::<String>, false, false, false, false);
    for m in rx!(r"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen) {
        let l = group(&m, 1);
        let who = plain(l.split([',', ':']).next().unwrap_or(""));
        let who = who.trim();
        named |= units(who) > 1 && Rx::new(&format!(r"(?<![\p{{L}}\d]){}(?![\p{{L}}\d])", escape(who))).hit(&say);
        let v = match by {
            By::Date => {
                let d = rx!(r"(?<![\d/])(\d{1,2})/(\d{1,2})(?:/(\d{4}))?(?![\d/])").all(l);
                let [d] = d.as_slice() else { return None };
                let part = |i: usize| group(d, i).parse::<u32>().ok();
                let (day, month, year) = (part(1)?, part(2)?, part(3));
                if !(1..=12).contains(&month) || !(1..=31).contains(&day) {
                    return None;
                }
                (years, bare) = (years || year.is_some(), bare || year.is_none());
                (winter, turn) = (winter || month > 10, turn || month < 3);
                f64::from(year.unwrap_or(0) * 400 + month * 32 + day)
            }
            By::Number => {
                let d = rx!(r"(?<![\d.,:/])(\d+(?:\.\d{3})*(?:,\d+)?)(?![\d/:])\s?(%|\p{L}+)?").all(l);
                let [d] = d.as_slice() else { return None };
                let own = plain(group(d, 2)).trim_end_matches('s').to_owned();
                if unit.get_or_insert_with(|| own.clone()) != &own {
                    return None;
                }
                group(d, 1).replace('.', "").replace(',', ".").parse().ok()?
            }
        };
        count += 1;
        let had = best.as_ref().map(|b| b.0);
        if had.is_none_or(|b| if up { v > b } else { v < b }) {
            (best, tie) = (Some((v, l.to_owned())), false);
        } else if had == Some(v) {
            tie = true;
        }
    }
    // Without the year, December may be before January or after it.
    if count < 2 || tie || !named || years && bare || bare && winter && turn {
        return None;
    }
    // Who won by time is who took less.
    if by == By::Number && !rx!(r"^(?:voto|ponto|%|vote|point|pt)$").hit(unit.as_deref().unwrap_or("")) {
        return None;
    }
    best.map(|b| b.1)
}
