//! The numbers of the screen, for any question that compares, counts or subtracts. The words of the question say which way and which
//! measure; the lines say how much. In any doubt it says None, and the AI goes on deciding. `Abacus` of the C#.
use crate::checks::asks;
use crate::keen::twin;
use crate::landed::only;
use crate::lang::t;
use crate::rx::{escape, group, rx, Captures, Rx};
use crate::sight::list;
use boxbox_guarda::guard::Sight;
use crate::talk::prefix;
use boxbox_guarda::text::{plain, units, words};
use std::cmp::Ordering;
use std::sync::LazyLock;

/// A number with what it measures. "n:ponto" is a count of points, and "n" a number with nothing beside it.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Fig {
    pub kind: String,
    /// The word that comes before it.
    label: String,
    pub v: f64,
    /// How much one of its unit is.
    one: f64,
}

/// Which way a sentence compares, and by what. No kinds: by the only number that each line has.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Goal {
    pub way: i8,
    pub rank: usize,
    pub kinds: &'static [&'static str],
    pub unit: String,
    swift: bool,
}

const MONTHS: [&str; 12] = ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];

/// Each measure in the same unit as the others of its kind: metres, grams, seconds, megabytes, minutes of the clock.
const UNITS: [(&str, &str, f64); 23] = [
    ("km|quilometros?|kilometers?", "size", 1000.0),
    ("m|metros?|meters?", "size", 1.0),
    ("cm|centimetros?", "size", 0.01),
    ("mm|milimetros?", "size", 0.001),
    ("kg|quilos?|kilos?", "weight", 1000.0),
    ("g|gramas?|grams?", "weight", 1.0),
    ("t|toneladas?", "weight", 1e6),
    ("tb", "data", 1_048_576.0),
    ("gb", "data", 1024.0),
    ("mb", "data", 1.0),
    ("kb", "data", 1.0 / 1024.0),
    ("l|litros?|liters?", "volume", 1000.0),
    ("ml", "volume", 1.0),
    ("km/h|mbps|megas?", "speed", 1.0),
    ("%|por cento", "share", 1.0),
    ("°c?|ºc?|graus?", "heat", 1.0),
    ("segundos?|seg|s", "time", 1.0),
    ("minutos?|minutes?|min", "time", 60.0),
    ("horas?|hours?|h", "time", 3600.0),
    ("dias?|days?", "time", 86400.0),
    ("semanas?|weeks?", "time", 604_800.0),
    ("mes|meses|months?", "time", 2_592_000.0),
    ("anos?|years?", "time", 31_536_000.0),
];
static MEASURES: LazyLock<Vec<(Rx, &str, f64)>> = LazyLock::new(|| {
    let end = |u: &str| if u.starts_with(['%', '°']) { "" } else { r"(?![\p{L}\d/])" };
    UNITS.iter().map(|(u, kind, one)| (Rx::new(&format!(r"(?<![\d.,])(\d{{1,3}}(?:\.\d{{3}})+(?:,\d+)?|\d+(?:[.,]\d{{1,2}})?) ?(?:{u}){}", end(u))), *kind, *one)).collect()
});

fn num(s: &str) -> f64 {
    let s = if rx!(r"^\d{1,3}(?:\.\d{3})+(?:,\d+)?$").hit(s) { s.replace('.', "") } else { s.to_owned() };
    s.replace(',', ".").parse().unwrap_or(0.0)
}

/// Finds one shape after the other, and what one took is not there for the next.
struct Finder {
    text: String,
    found: Vec<Fig>,
}

impl Finder {
    fn take(&mut self, r: &Rx, read: impl Fn(&Captures) -> Option<(String, f64, f64)>) {
        for m in r.all(&self.text) {
            let (Some((kind, v, one)), Some(at)) = (read(&m), m.get(0).map(|w| w.start())) else { continue };
            let from = self.text[..at].char_indices().rev().nth(23).map_or(0, |(i, _)| i);
            let label = rx!(r"([a-z]{3,})[^a-z\d]*(?:(?:as|a|de|em|o|ate)\s+)?$").caps(&self.text[from..at]).map_or(String::new(), |w| group(&w, 1).to_owned());
            self.found.push(Fig { kind, label, v, one });
        }
        self.text = r.change(&self.text, |m| "~".repeat(group(m, 0).chars().count()));
    }
}

fn part(m: &Captures, i: usize) -> f64 {
    group(m, i).parse().unwrap_or(0.0)
}

/// The day as a number that grows with it, and whether it has the year.
fn day(m: &Captures, d: f64, n: f64) -> Option<(String, f64, f64)> {
    let year = m.get(3).is_some();
    Some((if year { "date" } else { "day" }.to_owned(), part(m, 3) * 400.0 + n * 32.0 + d, 1.0))
}

/// Every number of a piece of text with what it measures.
pub fn figs(text: &str) -> Vec<Fig> {
    let mut f = Finder { text: plain(text), found: Vec::new() };
    let of = |kind: &str, v: f64| Some((kind.to_owned(), v, 1.0));
    f.take(rx!(r"(?<![\d/])(\d{1,2})/(\d{1,2})(?:/(\d{4}))?(?![\d/])"), |m| {
        let (d, n) = (part(m, 1), part(m, 2));
        (d > 0.0 && d < 32.0 && n > 0.0 && n < 13.0).then(|| day(m, d, n)).flatten()
    });
    f.take(rx!(r"(?<!\d)(\d{1,2})[ºo]? de (jan|fev|mar|abr|mai|jun|jul|ago|set|out|nov|dez)[a-z]*(?: de (\d{4}))?\b"), |m| {
        let n = MONTHS.iter().zip(1_u8..).find(|(x, _)| **x == group(m, 2)).map_or(0, |(_, n)| n);
        day(m, part(m, 1), f64::from(n))
    });
    f.take(rx!(r"(?<![\d:])(\d{1,3}):([0-5]\d)(?![\d:])"), |m| of("clock", part(m, 1) * 60.0 + part(m, 2)));
    f.take(rx!(r"(?<![\d.,])(\d{1,2}) ?(?:h|horas?)(?: ?(?:e )?([0-5]?\d)(?: ?(?:min(?:utos?)?|m))?)\b"), |m| of("both", part(m, 1) * 60.0 + part(m, 2)));
    f.take(rx!(r"(?<![\d.,])(\d{1,2})h\b"), |m| of("both", part(m, 1) * 60.0));
    f.take(rx!(r"(r\$|us\$|\$|€) ?(\d{1,3}(?:\.\d{3})+(?:,\d+)?|\d+(?:[.,]\d{1,2})?)(?![\d])"), |m| of("money", num(group(m, 2))));
    f.take(rx!(r"(?<![\d.,])(\d{1,3}(?:\.\d{3})+(?:,\d+)?|\d+(?:[.,]\d{1,2})?) (?:reais|real|dolares|euros?)\b"), |m| of("money", num(group(m, 1))));
    for (r, kind, one) in MEASURES.iter() {
        f.take(r, |m| Some(((*kind).to_owned(), num(group(m, 1)) * one, *one)));
    }
    f.take(rx!(r"(?<![\d.,])(\d{1,3}(?:\.\d{3})+(?:,\d+)?|\d+(?:[.,]\d{1,2})?) ([a-z]{3,})\b"), |m| of(&format!("n:{}", group(m, 2)), num(group(m, 1))));
    f.take(rx!(r"(?<![\d.,a-z])(\d{1,3}(?:\.\d{3})+(?:,\d+)?|\d+(?:[.,]\d{1,2})?)(?![\d.,]*\d|[a-z])"), |m| of("n", num(group(m, 1))));
    f.found
}

/// What a line says after its own name: in "Posto 2, 1,4 km" the 2 is part of the name.
pub fn rest(row: &str) -> String {
    let row = rx!(r"^\d{1,3}(?:[.)ºª]) ?(?=\p{L})").swap(row, "");
    let Some(m) = rx!(r"^(.*?)(?:,(?!\d) ?|: | [-–|·•] |; )(.+)$").caps(&row) else { return String::new() };
    if rx!(r"\p{L}{3}").hit(group(&m, 1)) { group(&m, 2).to_owned() } else { row.clone() }
}

/// The words that compare, the way, by what, and whether being fast or new turns the way around for some of them.
type Way = (&'static str, i8, &'static [&'static str], bool);
const WAYS: [Way; 22] = [
    (r"mais (?:barat[oa]s?|em conta|economic[oa]s?|acessive(?:l|is))|menor preco|(?:cust|sa|pag)\w* menos|cheapest", -1, &["money"], false),
    (r"mais (?:car[oa]s?|salgad[oa]s?)|maior preco|(?:cust|pag)\w* mais|most expensive", 1, &["money"], false),
    (r"mais (?:perto|proxim[oa]s? (?:d|a|n)\w*)|menos longe|closest|nearest", -1, &["size", "time"], false),
    (r"mais (?:longe|distantes?|afastad[oa]s?)|farthest|furthest", 1, &["size", "time"], false),
    (r"mais (?:curt[oa]s?)|shortest", -1, &["time", "size", "clock"], false),
    (r"mais (?:long[oa]s?|comprid[oa]s?)|longest", 1, &["time", "size", "clock"], false),
    (r"mais leves?|pes\w* menos|lightest", -1, &["weight", "data"], false),
    (r"mais pesad[oa]s?|pes\w* mais|heaviest", 1, &["weight", "data"], false),
    (r"mais rapid[oa]s?|fastest|quickest", -1, &["time", "speed"], true),
    (r"mais lent[oa]s?|slowest", 1, &["time", "speed"], true),
    (r"(?:demor|lev|dur)\w* menos(?: tempo)?|(?:em|ha) menos tempo|menos tempo", -1, &["time", "clock"], false),
    (r"mais demorad[oa]s?|(?:demor|lev|dur)\w* mais(?: tempo)?|ha mais tempo|mais tempo", 1, &["time", "clock"], false),
    (r"mais (?:velh[oa]s?|idos[oa]s?|antig[oa]s?)|oldest", 1, &["time", "day", "date"], true),
    (r"mais (?:nov[oa]s?|jovens?|recentes?)|cacul\w+|youngest|newest", -1, &["time", "day", "date"], true),
    (r"mais cedo|mais urgentes?|earliest|(?:venc|cheg|sai|sae|acab|termin|comec|abr|fech|nasc|parte|ocorr|acontec)\w* (?:primeiro|antes)", -1, &["clock", "day", "date"], false),
    (r"mais tarde|latest|(?:venc|cheg|sai|acab|termin|comec|abr|fech|nasc|parte|ocorr|acontec)\w* por ultimo", 1, &["clock", "day", "date"], false),
    (r"mais quentes?|hottest|warmest", 1, &["heat"], false),
    (r"mais (?:fri[oa]s?|fresc[oa]s?|gelad[oa]s?)|coldest|coolest", -1, &["heat"], false),
    (r"na frente|na lideranca|lider\w*|ganhando|em primeiro(?: lugar)?|ganhou|venceu|campe\w+|vencedor\w*|mais votad[oa]s?|melhor (?:colocad[oa]|nota|pontuacao)|winning|winner|won", 1, &["share", "n"], false),
    (r"em ultimo(?: lugar)?|na lanterna|lanterninha|perdendo|perdeu|menos votad[oa]s?|pior (?:colocad[oa]|nota|pontuacao)|losing", -1, &["share", "n"], false),
    // The next two are only read together: any number, more or less of it.
    (r"maior(?:es)?|mais (?:alt[oa]s?|fund[oa]s?|larg[oa]s?|chei[oa]s?|grandes?|cheg\w+|vendid[oa]s?|jogad[oa]s?|usad[oa]s?|vist[oa]s?)|biggest|largest|highest|tallest|(?:[a-z]{2,}(?:a|e|am|em|ou|eu|iu|aram|eram|iram)|tem) mais", 1, &[], false),
    (r"menor(?:es)?|mais (?:baix[oa]s?|ras[oa]s?|estreit[oa]s?|vazi[oa]s?|pequen[oa]s?)|smallest|lowest|(?:[a-z]{2,}(?:a|e|am|em|ou|eu|iu|aram|eram|iram)|tem) menos", -1, &[], false),
];
static READ: LazyLock<Vec<Rx>> = LazyLock::new(|| WAYS.iter().map(|w| Rx::new(&format!(r"\b(?:{})\b", w.0))).collect());

/// "Mais em conta" is the least money, "vence primeiro" the earliest date. None when it does not compare, or denies.
pub fn aim(request: &str) -> Option<Goal> {
    let t = plain(request);
    if rx!(r"\b(?:nao|sem|exceto|mais ou menos|mais alg\w+|mais (?:de|do que|que) |menos (?:de|do que|que) |not|without)\b").hit(&t) {
        return None;
    }
    let named = WAYS.len() - 2;
    let at = match (0..named).find(|i| READ[*i].hit(&t)) {
        Some(i) => i,
        None => only((named..WAYS.len()).filter(|i| READ[*i].hit(&t)))?,
    };
    let (_, way, kinds, swift) = WAYS[at];
    let mut g = Goal { way, rank: 1, kinds, unit: String::new(), swift };
    if kinds.contains(&"share") {
        "ponto|voto|gol|vitoria|medalha|estrela|acerto|nota|point|vote|goal|win".clone_into(&mut g.unit);
    } else if at >= named {
        if let Some(u) = rx!(r"\b(mais|menos|maior numero de|menor numero de|most|fewest) ([a-z]{4,})\b").caps(&t) {
            let u = group(&u, 2);
            if rx!("^(?:gente|pessoas?)$").hit(u) {
                "pessoa|aluno|inscrit|convidad|visitante|passageiro|people".clone_into(&mut g.unit);
            } else if !rx!(r"^(?:espaco|memoria|lugar|luga\w*|aqui|hoje|agora|desse|dessa|nesse|nessa|entre|dentro|neste|nesta|cheg\w+|vendid\w+|grande\w*|larg\w+|chei\w+|vazi\w+|baix\w+|pequen\w+|estreit\w+|alt[oa]s?|fund[oa]s?|vist\w+|usad\w+|jogad\w+)$").hit(u) {
                u.clone_into(&mut g.unit);
            }
        }
    }
    if rx!(r"\b(?:segund[oa] (?:mais|maior|menor|lugar|colocad[oa])|second)\b").hit(&t) {
        g.rank = 2;
    } else if rx!(r"\b(?:terceir[oa] (?:mais|maior|menor|lugar|colocad[oa])|third)\b").hit(&t) {
        g.rank = 3;
    }
    Some(g)
}

fn fits(g: &Goal, f: &Fig) -> bool {
    if let Some(own) = f.kind.strip_prefix("n:").filter(|_| !g.unit.is_empty()) {
        return g.unit.split('|').any(|u| twin(u, own) || own.starts_with(u));
    }
    if g.kinds.is_empty() {
        return g.unit.is_empty();
    }
    g.kinds.iter().any(|x| *x == f.kind || f.kind == "both" && matches!(*x, "time" | "clock"))
}

/// The words of a sentence that name something.
pub(crate) fn nouns(s: &str) -> Vec<String> {
    words(s).into_iter().filter(|w| units(w) > 2 && !dull(w) && !w.starts_with(|c: char| c.is_ascii_digit())).collect()
}

fn dull(w: &str) -> bool {
    rx!(r"^(?:que|qual|quais|quem|quant\w+|onde|quando|para|pra|por|com|sem|das?|dos?|nas?|nos?|uma?s?|o|a|os|as|e|em|no|na|de|do|ao|meu|minha|meus|minhas|seu|sua|seus|suas|nosso|nossa|esses?|essas?|estes?|estas?|desses?|dessas?|destes?|destas?|nesses?|nessas?|nestes?|nestas?|isso|isto|aqui|ali|la|lah|dele|dela|deles|delas|ele|ela|eles|elas|eu|voce|vc|gente|mim|mais|menos|maior|menor|melhor|pior|muito|muita|tudo|todo|toda|todos|todas|tem|ter|tenho|tava|esta|estao|estou|sao|ser|foi|vai|vou|vao|ja|ainda|agora|hoje|entao|porque|logo|favor|quero|queria|preciso|pode|the|of|in|on|at|to|is|are|my|this|that|which|what|who|and|for|with)$").hit(w)
}

/// Every line of a screen: what it is, and what it says.
fn screen_rows(screen: &str) -> Vec<(String, String)> {
    rx!(r"(?m)^\s*(?:\d+ )?(item|opção|texto) (.+?)(?:\s*\[[^\]]*\])*\s*$").all(screen).iter().map(|m| (group(m, 1).to_owned(), group(m, 2).to_owned())).collect()
}

/// The first four letters.
fn four(w: &str) -> &str {
    prefix(w, 4)
}

/// The number of a line that counts for this, or None when there is not exactly one.
fn counted(g: &Goal, row: &str, ask: &[String]) -> Option<Fig> {
    let mut fit: Vec<Fig> = figs(&rest(row)).into_iter().filter(|f| fits(g, f)).collect();
    if fit.len() > 1 {
        fit.retain(|f| units(&f.label) > 2 && ask.iter().any(|a| twin(a, &f.label) || units(a) > 3 && units(&f.label) > 3 && four(a) == four(&f.label)));
    }
    let mut f = only(fit.into_iter())?;
    // "1h10" is an hour of the day or a stretch of time: the question says which.
    if f.kind == "both" && !g.kinds.is_empty() {
        let lasts = g.kinds.contains(&"time");
        if lasts { "time" } else { "clock" }.clone_into(&mut f.kind);
        f.v *= if lasts { 60.0 } else { 1.0 };
    }
    if let Some(own) = f.kind.strip_prefix("n:") {
        f.kind = format!("n:{}", own.trim_end_matches('s'));
    }
    Some(f)
}

/// The line that wins, among the ones that count the same thing. Only what the sentence names is compared: "o suco mais barato", in a
/// list with pies too, is one of the juices.
pub fn pick(request: &str, screen: &str) -> Option<String> {
    let g = aim(request)?;
    let (told, items): (Vec<_>, Vec<_>) = screen_rows(screen).into_iter().partition(|r| r.0 == "texto");
    let mut items: Vec<String> = items.into_iter().map(|r| r.1.trim().to_owned()).collect();
    if items.len() < 2 {
        let size = told.len();
        let pair = |x: &String| rx!(r"^\p{L}[\p{L} ]{1,30}: ").hit(x) && !rx!(r"^(?:total|media|soma|subtotal|meta|limite|hoje|agora|ontem|maximo|minimo)\b").hit(&plain(x));
        items = told.into_iter().map(|r| r.1.trim().to_owned()).filter(pair).collect();
        if items.len() != size || size < 2 {
            return None;
        }
    }
    let ask = nouns(request);
    for of in &ask {
        let some: Vec<String> = items.iter().filter(|x| words(x).iter().any(|y| twin(of, y))).cloned().collect();
        if some.len() > 1 && some.len() < items.len() && !g.unit.contains(of.as_str()) {
            items = some;
        } else if some.len() == 1 {
            return None;
        }
    }
    let (mut best, mut kind) = (Vec::new(), None::<String>);
    for row in &items {
        let f = counted(&g, row, &ask)?;
        let first = kind.get_or_insert_with(|| f.kind.clone());
        let same = *first == f.kind || first.strip_prefix("n:").is_some_and(|a| twin(a, f.kind.strip_prefix("n:").unwrap_or("")));
        if !same {
            return None;
        }
        best.push(f.v);
    }
    let kind = kind?;
    let turns = g.swift && matches!(kind.as_str(), "speed" | "day" | "date");
    let up = (g.way > 0) != turns;
    // Without the year, December may be before January or after it.
    if kind == "day" && best.iter().any(|v| *v >= 352.0) && best.iter().any(|v| *v < 96.0) {
        return None;
    }
    let mut order: Vec<usize> = (0..items.len()).collect();
    order.sort_by(|a, b| {
        let c = best[*a].partial_cmp(&best[*b]).unwrap_or(Ordering::Equal);
        if up { c.reverse() } else { c }
    });
    let at = g.rank - 1;
    let mine = *order.get(at)?;
    let ties = |i: Option<&usize>| i.is_some_and(|i| best[*i].total_cmp(&best[mine]).is_eq());
    if at > 0 && ties(order.get(at - 1)) || ties(order.get(at + 1)) {
        return None;
    }
    items.get(mine).cloned()
}

/// "Qual dá menos trabalho?", "quem vendeu mais?": the winner, when the question asks for one thing, puts no other condition, and is
/// about this screen. `says`: what the AI answered, which shows that it is.
pub fn best(request: &str, says: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if !rx!(r"\b(?:qual|quem|que|onde|quanto|which|what|who|where)\b").hit(&t)
        || rx!(r"\b(?:quais|quant[oa]s|que horas)\b").hit(&t)
        || rx!(r"\b(?:com|que (?:tem|tenha|aceit\w+|abr\w+|fic\w+|serv\w+|cab\w+|vem|venha|da|de)|abert[oa]s?|disponive\w+|livres?|ate|acima|abaixo|entre|depois|antes d\w+)\b(?! (?:(?:a|o|as|os) )?(?:mais|menos|maior|menor)\b)").hit(&t)
        || rx!(r"\b(?:mais|menos|maior|menor)\b.*\b(?:com|que (?:tem|tenha|aceit\w+|abr\w+|fic\w+|serv\w+|cab\w+|vem|venha)|abert[oa]s?|disponive\w+|livres?|ate|acima|abaixo)\b").hit(&t)
    {
        return None;
    }
    let one = pick(request, screen)?;
    let ask = nouns(request);
    if rx!(r"\b[dn]?(?:ess|est)[ea]s?\b|\baqui\b").hit(&t) || nouns(screen).iter().any(|w| ask.iter().any(|a| twin(a, w))) {
        return Some(one);
    }
    let say = plain(says);
    let told = screen_rows(screen).iter().any(|(_, r)| {
        let who = plain(r.split([',', ':']).next().unwrap_or(""));
        units(who.trim()) > 2 && say.contains(who.trim())
    });
    told.then_some(one)
}

/// "Traça o caminho até o mais perto", and it went to another one: the row that the words of the request pick by their numbers. None
/// when it chose right, or what it chose is not one of them.
pub fn better(request: &str, label: &str, seen: &Sight) -> Option<String> {
    let row = |name: &str, on: bool| seen.spots.iter().any(|x| x.name == name && matches!(x.kind.as_str(), "item" | "opção") && !(on && x.off));
    if seen.shut.is_some() || asks(request) || !row(label, false) {
        return None;
    }
    let one = pick(request, &list(seen, 6000))?;
    (one != label && row(&one, true) && !figs(&rest(label)).is_empty()).then_some(one)
}

fn has(row: &str, w: &str) -> bool {
    let end = |x: &str| x.trim_end_matches('s').trim_end_matches(['a', 'o']).to_owned();
    words(row).iter().any(|x| twin(x, w) || units(x) > 4 && units(w) > 4 && end(x) == end(w))
}

/// A number of the answer that the screen does not have, and that it proves all the same: so many lines are as the question says, or
/// it is what is between two numbers of the same kind when the question asks for what is left, what changed or what is saved.
pub fn proven(request: &str, number: &str, screen: &str) -> bool {
    let t = plain(request);
    let number = if rx!(r"^\d{1,3}(?:\.\d{3})+").hit(number) { number.replace('.', "") } else { number.to_owned() };
    let Ok(n) = number.replace(',', ".").trim().parse::<f64>() else { return false };
    if !rx!(r"\b(?:quant[oa]s?|how (?:many|much|long))\b").hit(&t) {
        return false;
    }
    let near = |v: f64| (v - n).abs() < 0.005;
    let all = screen_rows(screen);
    if rx!(r"\b(?:falt|rest|sobr|ainda|economiz|poup|diferenca|desconto|a mais|a menos|subi|aument|cresc|caiu|baix|diminu|perd|ganh|encarec|left|save|more than)\w*").hit(&t) {
        if all.len() > 8 {
            return false;
        }
        let f: Vec<Fig> = all.iter().flat_map(|r| figs(&r.1)).collect();
        let (hours, days) = (rx!(r"\bhoras?\b").hit(&t), rx!(r"\bdias?\b").hit(&t));
        return f.iter().any(|a| {
            f.iter().any(|b| {
                let k = a.kind.trim_end_matches('s');
                if a.v <= b.v || k != b.kind.trim_end_matches('s') {
                    return false;
                }
                let d = match k {
                    "clock" if hours => (a.v - b.v) / 60.0,
                    "time" if days => (a.v - b.v) / 86400.0,
                    "time" if hours => (a.v - b.v) / 3600.0,
                    "time" => (a.v - b.v) / 60.0,
                    _ => a.v - b.v,
                };
                near(d) || k != "time" && (near(d / a.one) || near(d / b.one))
            })
        });
    }
    let items: Vec<&String> = all.iter().filter(|r| r.0 != "texto").map(|r| &r.1).collect();
    if items.len() < 2 || rx!(r"\b(?:nao|not|mais|menos|total|ao todo)\b").hit(&t) {
        return false;
    }
    let state = nouns(request);
    let split: Vec<&String> = state.iter().filter(|w| (1..items.len()).contains(&items.iter().filter(|x| has(x, w)).count())).collect();
    let yes: Vec<&&String> = items.iter().filter(|x| split.iter().all(|w| has(x, w))).collect();
    if yes.is_empty() || !split.is_empty() && yes.iter().any(|x| rx!(r"\b(?:nao|sem|quase|meio|meia|metade|not|almost|half)\b").hit(&plain(x))) {
        return false;
    }
    // "Quebradas" is nowhere here: they were counted, and nobody knows whether they are.
    if split.is_empty() && !state.last().is_some_and(|w| has(screen, w)) {
        return false;
    }
    u32::try_from(yes.len()).is_ok_and(|c| near(f64::from(c)))
}

/// "Reino Gelado ocupa mais espaço, com 91 GB": it wrote the answer without copying the line, and one line of the screen has all of
/// it, the name and the number. That line, or None.
pub fn tells(request: &str, says: &str, screen: &str) -> Option<String> {
    let a = words(says);
    if a.len() < 2 || rx!(r"\b(?:nao|nem|sem|not|no)\b").hit(&plain(says)) {
        return None;
    }
    let digit = |w: &String| w.starts_with(|c: char| c.is_ascii_digit());
    let whole = |row: &String| {
        let l: Vec<String> = words(row).into_iter().filter(|w| units(w) > 2 && !dull(w) || digit(w)).collect();
        l.len() > 1 && l.iter().any(digit) && l.iter().any(|w| units(w) > 2 && !digit(w)) && l.iter().all(|w| a.contains(w))
    };
    let one = only(screen_rows(screen).into_iter().map(|r| r.1).filter(whole))?;
    let (own, ask) = (words(&one), words(request));
    (!a.iter().any(|w| digit(w) && !own.contains(w) && !ask.contains(w))).then_some(one)
}

/// Whole minutes of a sum of minutes, without going around by a cast.
fn whole(minutes: f64) -> u32 {
    format!("{:.0}", minutes.round_ties_even()).parse().unwrap_or(0)
}

fn lasts(m: u32) -> String {
    match (m / 60, m % 60) {
        (0, m) => format!("{m}{}", if m == 1 { t(" minuto") } else { t(" minutos") }),
        (h, 0) => format!("{h} h"),
        (h, m) => format!("{h} h {m} min"),
    }
}

/// "Quanto tempo dura a oficina?", with "Início: 14:00" and "Fim: 15:30"; or "que horas acaba?", with when it starts and how long it
/// takes. None when the screen says it by itself or has more than one of each.
pub fn lapse(request: &str, screen: &str) -> Option<String> {
    let q = plain(request);
    let span = rx!(r"\bquanto tempo\b.*\b(?:dura|demora|leva|vai durar|vai demorar|vai levar)\b|\bquantas horas\b.*\b(?:dura|demora|leva)\b|\bhow long\b").hit(&q);
    let end = rx!(r"\bque horas\b.*\b(?:acab|termin|cheg|encerr|fica pront)\w*|\bwhat time\b.*\b(?:ends?|finish\w*|arrives?)\b").hit(&q);
    if span == end || rx!(r"\b(?:nao|falta\w*|ainda|pra|para|ate|not)\b").hit(&q) {
        return None;
    }
    let (mut from, mut to, mut takes) = (None::<f64>, None::<f64>, None::<f64>);
    for (kind, row) in screen_rows(screen) {
        let row = plain(&row);
        let f = figs(&row);
        let Some(first) = f.first() else { continue };
        if kind != "texto" {
            return None;
        }
        if rx!(r"\b(\d{1,2}):(\d{2}) (?:as|a|ate) (\d{1,2}):(\d{2})\b").hit(&row) {
            if from.is_some() || to.is_some() {
                return None;
            }
            (from, to) = (Some(first.v), Some(f.get(1)?.v));
            continue;
        }
        if f.len() != 1 {
            return None;
        }
        let label = rx!("^([a-z]+)").caps(&row).map_or(String::new(), |m| group(&m, 1).to_owned());
        let had = if first.kind == "clock" {
            if rx!("^(?:inicio|comeco|comeca|entrada|saida|partida|abre|abertura|sai|start|begins?|departure)$").hit(&label) {
                from.replace(first.v)
            } else if rx!("^(?:fim|final|termino|termina|acaba|chegada|chega|encerramento|fecha|end|ends|arrival)$").hit(&label) {
                to.replace(first.v)
            } else {
                None
            }
        } else if rx!("^(?:duracao|dura|tempo|viagem|leva|duration|takes)$").hit(&label) && matches!(first.kind.as_str(), "time" | "both") {
            takes.replace(if first.kind == "time" { first.v / 60.0 } else { first.v })
        } else {
            None
        };
        if had.is_some() {
            return None;
        }
    }
    if span {
        let (from, to) = (from?, to?);
        return (takes.is_none() && whole(from) != whole(to)).then(|| format!("{}.", lasts(whole((to - from + 1440.0) % 1440.0))));
    }
    let takes = takes.filter(|n| to.is_none() && *n <= 1440.0)?;
    let at = whole(from? + takes);
    Some(format!("{:02}:{:02}{}.", at / 60 % 24, at % 60, if at >= 1440 { t(" do dia seguinte") } else { String::new() }))
}

/// Nothing here opens, and nothing here can be pressed: what is not written on it will not be found by looking longer.
pub fn bare(seen: &Sight) -> bool {
    seen.shut.is_none()
        && seen.sides.is_empty()
        && seen.spots.iter().filter(|x| x.kind == "texto" && !x.name.is_empty()).count() > 1
        && seen.spots.iter().all(|x| matches!(x.kind.as_str(), "texto" | "escrito" | "imagem"))
}

/// Words of a text as they are in another, whatever is between them.
pub(crate) fn phrase(name: &str) -> Rx {
    let l: Vec<String> = plain(name).split_whitespace().map(escape).collect();
    Rx::new(&format!(r"\b{}\b", l.join(r"\W+")))
}
