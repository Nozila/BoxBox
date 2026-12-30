//! Changing a drawing that is already on the sheet: what was asked is understood here, without an AI, and only the dots that change are
//! painted again. The first half of src/Retouch.cs, with its expressions; the other one, that changes the pieces, is in
//! redraw.rs.
use crate::easel::{apart, off, Dots};
use crate::rx::{group, rx, Captures, Rx};
use crate::shapes::{mix, Frame};
use boxbox_guarda::text::plain;
use std::sync::LazyLock;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Do {
    Dye,
    Tone,
    Swap,
    Move,
    Size,
    Out,
    Put,
    Back,
}

/// One thing to do.
#[derive(Debug, Clone, PartialEq)]
pub struct Want {
    pub kind: Do,
    /// The piece, in plain words, and the same as the person wrote it.
    pub what: String,
    pub named: String,
    /// The other piece it is said to be on or near.
    pub on: Option<String>,
    /// Where, in a few words that are always the same.
    pub place: Option<&'static str>,
    pub ink: Option<u32>,
    pub from: Option<u32>,
    pub much: f32,
    pub all: bool,
    pub new: bool,
    pub many: u32,
}

const OUT: &str = r"tir\w*|remov\w+|apag\w+|elimin\w+|delet\w+|arranc\w+|remove|erase|take (?:off|away|out)|get rid of";
const PUT: &str = r"coloc\w*|ponh?a|poe|por|bot[ae]\w*|adicion\w*|acrescent\w*|inclu\w*|desenh\w*|faz|faca|fazer|da|de|quero|add|put|draw|give (?:it|him|her)|give";
const DYE: &str = r"pint\w*|color\w*|ting\w*|paint|dye";
const TURN: &str = r"deix\w*|faz|faca|fazer|torn\w*|mud\w*|troc\w*|transform\w*|bot[ae]\w*|coloc\w*|ponh?a|poe|vir\w*|quero|make|turn|change";
const MOVE: &str = r"mov\w*|mex\w*|lev[ae]\w*|arrast\w*|empurr\w*|desloc\w*|pass[ae]\w*|jog[au]\w*|aproxim\w*|afast\w*|mud[ae]\w*|coloc\w*|bot[ae]\w*|ponh?a|poe|deix\w*|sob[ae]\w*|sub[ai]\w*|desc[ae]\w*|abaix\w*|levant\w*|move|put|bring|push|raise|lower";
const BIG: &str = r"aument\w*|cresc\w*|ampli\w+|engrand\w*|enlarge|grow";
const SMALL: &str = r"diminu\w*|encolh\w*|reduz\w*|shrink|reduce";
/// "a" is one more thing only after an English verb: "a lua" is the moon that is already there.
const ENGLISH: &str = r"^(?:add|put|draw|give(?: (?:it|him|her))?|make|paint|change|turn|replace|dye|enlarge|move|bring)\s+";
const TOWARD: &str = r"(?:(?:um pouco|um pouquinho|bem|muito|bastante|so um pouco|a bit|a little|much|far)\s+)?(?:(?:mais|more)\s+)?(?:(?:para|pra|pro|ate|ao?|n[oa]|d[oa]|to|in|on|at)\s+(?:o |a |the )?)?(?:(?:mais|more)\s+)?";
/// Each name of a color, with it.
const HUES: &str = "vermelho D8342B|red D8342B|azul 2F6FD0|blue 2F6FD0|verde 3E9B4F|green 3E9B4F|amarelo F6CB2E|yellow F6CB2E|laranja F08A2C|orange F08A2C|roxo 7A46B4|purple 7A46B4|lilas B79AE0|violeta 6E44C0|violet 6E44C0|rosa F08DB0|pink F08DB0|magenta D63A9A|marrom 7A4B2A|brown 7A4B2A|castanho 6B4226|bege E4D0AC|beige E4D0AC|creme F3E6C8|preto 23232B|negro 23232B|black 23232B|branco FAFAF7|white FAFAF7|cinza 8D9098|cinzento 8D9098|gray 8D9098|grey 8D9098|dourado D9A62B|gold D9A62B|prateado B9BEC8|prata B9BEC8|silver B9BEC8|turquesa 35B8B0|turquoise 35B8B0|ciano 2FB4D6|cyan 2FB4D6|vinho 7A1F36|bordo 7A1F36|salmao F2917C|coral F4775E|marinho 1E3564|navy 1E3564|limao A8D435|lime A8D435|ruivo C2571F";

/// An expression made of the lists above, built once.
macro_rules! made {
    ($($p:tt)*) => {{
        static R: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!($($p)*)));
        &*R
    }};
}

/// Where it is, in relation to another thing.
const SPOTS: [(&str, &str); 9] = [
    ("lado", r"(?:d[oe]|ao|no) lado d[oae]s?|(?:bem )?(?:perto|junto) d[oae]s?|next to|beside|near"),
    ("sobre", r"(?:em cima|acima|por cima|no topo|no alto) d[oae]s?|sobre|on top of|above|over"),
    ("sob", r"(?:em ?baixo|abaixo|debaixo) d[oae]s?|under|below"),
    ("atras", r"(?:atras|detras|por tras) d[oae]s?|behind"),
    ("frente", r"(?:na|em|a) frente d[oae]s?|in front of"),
    ("direita de", r"[aà] direita d[oae]s?|(?:to )?the right of"),
    ("esquerda de", r"[aà] esquerda d[oae]s?|(?:to )?the left of"),
    ("longe", r"longe d[oae]s?|(?:far |away )from"),
    ("em", r"n[oa]s?|dentro d[oae]s?|em|on|in|onto|inside"),
];
/// Where it is on the sheet.
const SIDES: [(&str, &str); 15] = [
    ("canto direito cima", r"canto (?:de cima|superior|do alto) (?:a |da |na )?direit\w+|canto direito (?:de cima|superior)|canto superior direito|(?:top|upper) right(?: corner)?"),
    ("canto esquerdo cima", r"canto (?:de cima|superior|do alto) (?:a |da |na )?esquerd\w+|canto esquerdo (?:de cima|superior)|(?:top|upper) left(?: corner)?"),
    ("canto direito baixo", r"canto (?:de baixo|inferior) (?:a |da |na )?direit\w+|canto direito (?:de baixo|inferior)|(?:bottom|lower) right(?: corner)?"),
    ("canto esquerdo baixo", r"canto (?:de baixo|inferior) (?:a |da |na )?esquerd\w+|canto esquerdo (?:de baixo|inferior)|(?:bottom|lower) left(?: corner)?"),
    ("canto direito", r"canto (?:da )?direit\w+|right corner"),
    ("canto esquerdo", r"canto (?:da )?esquerd\w+|left corner"),
    ("canto", r"cant(?:o|inho)|corner"),
    ("meio", r"meio|centro|middle|center"),
    ("ceu", r"ceu|sky"),
    ("chao", r"chao|floor|ground"),
    ("alto", r"alto|topo|top"),
    ("direita", r"(?:lado )?direit[oa]|right"),
    ("esquerda", r"(?:lado )?esquerd[oa]|left"),
    ("cima", r"cima|up(?:wards)?|alto|higher"),
    ("baixo", r"baixo|down(?:wards)?|lower"),
];
static BESIDE: LazyLock<Vec<(&str, Rx)>> = LazyLock::new(|| SPOTS.iter().map(|(n, p)| (*n, Rx::new(&format!(r"^(.+?)\s+(?:(?:para|pra|bem|mais|um pouco|to)\s+)*(?:{p})\s+(.+)$")))).collect());
static ASIDE: LazyLock<Vec<(&str, Rx)>> = LazyLock::new(|| SIDES.iter().map(|(n, p)| (*n, Rx::new(&format!(r"^(.+?)\s+{TOWARD}(?:{p})(?:\s+(?:da folha|do papel|da tela|do desenho|of the (?:page|sheet)))?$")))).collect());

fn span(m: &Captures) -> std::ops::Range<usize> {
    m.get(0).map_or(0..0, |m| m.start()..m.end())
}

// ---- colors

fn hues() -> impl Iterator<Item = (&'static str, u32)> {
    HUES.split('|').filter_map(|h| h.split_once(' ')).filter_map(|(n, c)| Some((n, u32::from_str_radix(c, 16).ok()?)))
}

/// The color a name says, for one or many, he or she, light or dark.
pub fn hue(said: &str) -> Option<u32> {
    let s = plain(said);
    let s = s.trim_matches([' ', '.', '!', ',']);
    if let Some(m) = rx!(r"^#?([0-9a-f]{6})$").caps(s).filter(|_| rx!("[0-9#]").hit(s)) {
        return u32::from_str_radix(group(&m, 1), 16).ok();
    }
    let s = rx!(r"^(?:(?:na |da |a |de |em |com |numa? |the )?(?:cor|color|colour|tom)(?: de| da| do| of)?|bem|mais|todo|toda|de|em|a|uns?|um) ").swap(s, "").replace('-', " ");
    let mut s = rx!(r"^cor de |^cor ").swap(&s, "");
    let mut k: f32 = 0.0;
    let how = rx!(r"\s(clar\w*|escur\w*|bebe|pastel|celeste|vivo|viva|vivos|vivas|forte|fortes|bem \w+)$|^(light|dark|pale|deep|bright)\s");
    let found = how.caps(&s).map(|m| (span(&m), format!("{}{}", group(&m, 1), group(&m, 2)).replace("bem ", "")));
    if let Some((at, h)) = found {
        k = if rx!("^(?:clar|bebe|pastel|celeste|light|pale)").hit(&h) { 0.42 } else if rx!("^(?:escur|dark|deep)").hit(&h) { -0.38 } else { 0.0 };
        s.replace_range(at, "");
        s = s.trim().to_owned();
    }
    if let Some(two) = rx!(r"^\w+ (marinho|limao|turquesa|vinho)$").caps(&s).map(|m| group(&m, 1).to_owned()) {
        s = two;
    }
    let tries = [
        s.clone(),
        rx!("s$").swap(&s, ""),
        rx!("a?s?$").swap(&s, "") + "o",
        rx!("ns$").swap(&s, "m"),
        rx!("is$").swap(&s, "l"),
        rx!("es$").swap(&s, ""),
    ];
    let c = tries.iter().find_map(|t| hues().find(|(n, _)| n == t))?.1;
    Some(if k == 0.0 { c } else { mix(c, if k > 0.0 { 0xFF_FFFF } else { 0x0C_0C18 }, k.abs()) })
}

/// The name of the color that is nearest to this one, in the light or in the shade.
pub fn called(c: u32) -> &'static str {
    let (mut best, mut least) = ("", f64::MAX);
    for (n, d) in hues().filter(|(n, _)| rx!("^(?:vermelho|azul|verde|amarelo|laranja|roxo|rosa|marrom|bege|preto|branco|cinza|dourado|turquesa)$").hit(n)) {
        for near in [d, mix(d, 0xFF_FFFF, 0.4), mix(d, 0, 0.35)] {
            let f = apart(c, near);
            if f < least {
                (least, best) = (f, n);
            }
        }
    }
    best
}

// ---- understanding the request

/// How much is a word on its own, wherever it is said, and never a part of the name of a piece.
const LITTLE: &str = r"(?:so |just )?(?:um |a )?(?:pouco|pouquinho|tiquinho|tantinho|bit)(?! (?:de|of)\b)|a little|levemente|ligeiramente|de leve|slightly";
const LOTS: &str = r"muito|muitissimo|bastante|bem|demais|much|very|really|a lot|far(?! from\b| away\b)";
/// What comes after "a very", when it says how the thing is and not where it goes.
const HOW: &str = r"^(?!(?:(?:mais|more) )?(?:para|pra|pro|ate|ao?s?|n[oa]s?|d[oa]s?|em|perto|junto|longe|acima|abaixo|embaixo|debaixo|atras|dentro|os?|uma?|uns|umas|the|an?|to|in|on|at|near|next|above|below|under|behind|inside|up|down|left|right|higher|lower|(?:alto|baixo)$|cima|direit\w+|esquerd\w+|mais|more)\b)\w";

/// Takes these out of the plain text, and the same letters out of what the person wrote when both have as many.
fn cut_out(s: &mut String, raw: &mut String, at: std::ops::Range<usize>, same: bool) {
    if same {
        let (from, many) = (s[..at.start].chars().count(), s[at.clone()].chars().count());
        *raw = raw.chars().take(from).chain(raw.chars().skip(from + many)).collect();
    }
    s.replace_range(at, "");
}

/// Takes how much out of the request, in both ways it is written, and says how strong it was. In a new thing "um chapéu bem alto" is
/// how the hat is, and stays with it.
fn degree(s: &mut String, raw: &mut String) -> f32 {
    let same = s.chars().count() == raw.chars().count();
    let put = made!(r"^(?:{PUT})\b").hit(s) && !sizes(s) && !rx!(r"\b(?:clar[oa]s?|escur[oa]s?|lighter|darker)$").hit(s);
    let (mut little, mut lots, mut from) = (false, rx!(r"\b(?:enorme|gigante\w*|huge|far from)\b").hit(s), 0);
    // The third group is only right after the verb: "deixa menos o ...".
    let how = made!(r"(?<![\w-])(?:(mais ou menos|more or less|(?:mais|more)(?= (?:[oa]s?|the|d[oae]s?|from) |$))|({LITTLE}|((?:menos|less)(?= (?:[oa]s?|the) ))|(?:menos|less)(?= (?:para|pra|to|d[oae]s?|from) |$))|({LOTS}))(?![\w-])[\s,]*");
    while let Some((at, few, much, third)) = how.after(s, from).map(|m| (span(&m), m.get(2).is_some(), m.get(4).is_some(), m.get(3).is_some())) {
        if third && !rx!(r"^\w+ $").hit(&s[..at.start]) {
            from = at.start + 1;
            continue;
        }
        let quoted = s[..at.start].chars().filter(|c| matches!(c, '"' | '“' | '”')).count() % 2 == 1;
        if quoted || put && at.end < s.len() && made!("{HOW}").hit(&s[at.end..]) {
            from = at.end;
            continue;
        }
        (little, lots, from) = (little || few, lots || much, at.start);
        cut_out(s, raw, at, same);
    }
    for t in [Some(s), same.then_some(raw)].into_iter().flatten() {
        t.truncate(t.trim_end_matches([' ', ',']).len());
    }
    if little { 0.45 } else if lots { 2.0 } else { 1.0 }
}

/// The thing, without what is said around it.
pub(crate) fn thing(s: &str) -> String {
    let s = rx!(r"^(?:(?:tod[oa]s?|os dois|as duas|both|all|um pouco|um pouquinho|pouco|a bit|\d|dois|duas|tres|quatro|cinco|two|three|four|five|o|a|os|as|um|uma|uns|umas|the|an?|de|do|da|esse|essa|esses|essas|este|esta|this|that|tamanho d[oae]s?|cor d[oae]s?|size of|color of|mais)\s+)+").swap(s.trim_matches([' ', ',', '.', '!', '?', ':']), "");
    rx!(r"\s+(?:fica\w*|ser|seja\w*|to be|ficasse|dele|dela|deles|delas|um pouco|um pouquinho|bem|muito|bastante|mais|a bit|a little|much)+$").swap(&s, "").trim().to_owned()
}

fn step(big: bool, force: f32) -> f32 {
    match (big, force > 1.0, force < 1.0) {
        (true, true, _) => 1.8,
        (true, _, true) => 1.16,
        (true, ..) => 1.38,
        (_, true, _) => 0.5,
        (_, _, true) => 0.86,
        _ => 0.7,
    }
}

/// How many times, when a number was said, and the text without it.
fn times(s: &str) -> (Option<f32>, String) {
    let r = rx!(r"\s*\b(?:em |by |in |pra |para |pel[oa] )?(?:(\d{1,3}) ?(?:%|por cento|percent)|(dobro|twice|double)|(metade|half)|(\d) vezes)(?: (?:do tamanho|the size|as big|maior|menor))?");
    let Some(m) = r.caps(s) else { return (None, s.to_owned()) };
    let at = span(&m);
    let rest = format!("{}{}", &s[..at.start], &s[at.end..]);
    let rest = rx!(r"\s+(?:[oa]|com o|com a|ao|a)$").swap(&rest, "").trim().to_owned();
    let number = |i: usize| group(&m, i).parse::<f32>().ok();
    let k = if let Some(n) = number(1) { 1.0 + n.clamp(1.0, 300.0) / 100.0 } else if m.get(2).is_some() { 2.0 } else if m.get(3).is_some() { 0.5 } else { number(4).unwrap_or(1.0).clamp(1.0, 5.0) };
    (Some(k), rest)
}

/// The same piece of what the person wrote: the plain text has as many letters, and not as many bytes.
fn same(raw: &str, all: &str, from: usize, to: usize) -> String {
    raw.chars().skip(all[..from].chars().count()).take(all[from..to].chars().count()).collect()
}

struct Reader<'t> {
    s: &'t str,
    raw: &'t str,
    w: Want,
}

impl Reader<'_> {
    fn what(&mut self, t: &str) {
        self.w.all = rx!(r"\b(?:tod[oa]s|os dois|as duas|both|all)\b").hit(t);
        self.w.what = thing(t);
        let at = self.s.find(&self.w.what).filter(|_| !self.w.what.is_empty() && self.s.chars().count() == self.raw.chars().count());
        self.w.named = at.map_or_else(|| self.w.what.clone(), |at| same(self.raw, self.s, at, at + self.w.what.len()));
    }

    /// With a name that says something.
    fn done(self, kind: Do) -> Option<Want> {
        (self.w.what.chars().count() >= 2).then_some(Want { kind, ..self.w })
    }

    /// "o sol para o canto direito", "um chapéu na cabeça do gato", "a árvore do lado da casa".
    fn place(&mut self, s: &str) -> bool {
        for (name, r) in ASIDE.iter() {
            let Some(m) = r.caps(s).filter(|m| !rx!(r"\b(?:do|da|no|na|em) lado$").hit(group(m, 1))) else { continue };
            self.w.place = Some(name);
            self.what(group(&m, 1));
            return true;
        }
        for (name, r) in BESIDE.iter() {
            let Some(m) = r.caps(s) else { continue };
            self.w.place = Some(name);
            let on = thing(group(&m, 2));
            self.what(group(&m, 1));
            let good = on.chars().count() > 1;
            self.w.on = Some(on);
            return good;
        }
        let Some(m) = rx!(r"^(.+?)\s+(nel[ea]s?|on (?:it|him|her|them))$").caps(s) else { return false };
        (self.w.place, self.w.on) = (Some("em"), Some("ele".to_owned()));
        self.what(group(&m, 1));
        true
    }
}

fn one(s: &str, raw: &str) -> Option<Want> {
    let w = Want { kind: Do::Dye, what: String::new(), named: String::new(), on: None, place: None, ink: None, from: None, much: 1.0, all: false, new: false, many: 1 };
    let (mut s, mut raw) = (s.to_owned(), raw.to_owned());
    let force_ = degree(&mut s, &mut raw);
    // "menos escuro" is lighter.
    let less = rx!(r"\b(?:menos|less) (?=(?:clar|escur|grande|pequen|light|dark|big|small)\w*$)").caps(&s).map(|m| span(&m));
    let lesser = less.is_some();
    if let Some(at) = less {
        let same = s.chars().count() == raw.chars().count();
        cut_out(&mut s, &mut raw, at, same);
    }
    let (s, raw) = (s.as_str(), raw.as_str());
    let mut r = Reader { s, raw, w };
    let tone = |light: bool| if light { 0.3 } else { -0.3 } * if force_ > 1.0 { 1.6 } else if force_ < 1.0 { 0.6 } else { 1.0 };
    let light = |s: &str| rx!("^(?:clar|light)").hit(s);
    // One more thing, and not the one that is there.
    let more = |text: &str| made!(r"^\w+\s+(?:um|uma|an)\s|{ENGLISH}a\s").hit(text);
    if let Some(m) = made!(r"^(?:{OUT})\s+(.+)$").caps(s) {
        let t = group(&m, 1);
        if rx!(r"^(?:o |todo o |the )?(?:fundo|background)$|^(?:tudo|everything|(?:uma? )?(?:foto|print))\b|^a cor\b").hit(t) || force_ < 1.0 || rx!("^(?:um |a )?(?:pouco|pouquinho|bit|little) ").hit(t) {
            // A bit of it is not all of it.
            return None;
        }
        r.what(t);
        return r.done(Do::Out);
    }
    let swap = rx!(r"^(?:troc\w*|mud\w*|substitu\w*|change|replace|turn)\s+(?:(?:tudo )?(?:o que (?:e|esta|for)|a cor|as partes|the)\s+)?(?:o |a )?(.+?)\s+(?:pel[oa]|por|para|pra|with|to|into)\s+(?:o |a )?(.+)$");
    if let Some((from, to)) = swap.caps(s).and_then(|m| Some((hue(group(&m, 1))?, hue(group(&m, 2))?))) {
        return Some(Want { kind: Do::Swap, from: Some(from), ink: Some(to), ..r.w });
    }
    let toned = made!(r"^(?:(?:{TURN}|{DYE})\s+)(.+?)\s+(?:(?:um pouco|um pouquinho|bem|muito|a bit|a little|much)\s+)*(?:mais\s+|more\s+)?(?:(?:um pouco|a bit)\s+)?(clar[oa]s?|escur[oa]s?|lighter|darker|clarear|escurecer)$");
    if let Some(m) = toned.caps(s).filter(|m| hue(group(m, 1).rsplit(' ').next().unwrap_or("")).is_none()) {
        r.w.much = tone(light(group(&m, 2)) != lesser);
        r.what(group(&m, 1));
        return r.done(Do::Tone);
    }
    if let Some(m) = rx!(r"^(clare\w*|escure\w*|lighten|darken)\s+(.+)$").caps(s) {
        r.w.much = tone(light(group(&m, 1)));
        r.what(group(&m, 2));
        return r.done(Do::Tone);
    }
    // The color comes last, and it is the longest end that is one.
    if let Some(m) = made!(r"^(?:{DYE}|{TURN})\s+(.+)$").caps(s) {
        let rest = rx!(r"^(?:a )?cor (?=d[oae]s? )").swap(group(&m, 1), "");
        let t: Vec<&str> = rest.split(' ').collect();
        if let Some((i, c)) = (1..t.len()).find_map(|i| Some((i, hue(&t[i..].join(" "))?))) {
            let head = rx!(r"\s+(?:(?:para|pra|de|em|com|na|to|in|with|n[oa]|da|a|o|cor|color|ser|seja|ficar?|toda?|todos?|todas?|bem|fique|virar?|into)\s*)+$").swap(&t[..i].join(" "), "");
            let head = rx!(r"^(?:com )?(?:a )?cor (?:d[oae]s? )").swap(&head, "");
            // "coloca um chapéu vermelho" is a new hat.
            if !made!(r"^\w+\s+(?:um|uma|uns|umas|an)\s|{ENGLISH}a\s").hit(s) || made!("^(?:{DYE})").hit(s) {
                r.w.ink = Some(c);
                r.what(&head);
                return r.done(Do::Dye);
            }
        }
    }
    if let Some(m) = made!(r"^(?:({BIG})|({SMALL}))\s+(.+)$").caps(s) {
        let big = m.get(1).is_some();
        let (k, t) = times(group(&m, 3));
        r.w.much = match k {
            Some(k) if big => k.max(1.0 / k),
            Some(k) => k.min(1.0 / k),
            None => step(big, force_),
        };
        r.what(&rx!(r"\s+(?:um pouco|um pouquinho|bem|muito|bastante|a bit|a little|a lot)$").swap(&t, ""));
        return r.done(Do::Size);
    }
    let sized = made!(r"^(?:{TURN}|aument\w*)\s+(.+?)\s+((?:(?:um pouco|um pouquinho|bem|muito|bastante|a bit|a little|much|a lot)\s+)*(?:mais\s+)?(maior(?:es)?|menor(?:es)?|grandes?|pequen[oa]s?|gigantes?|enormes?|bigger|larger|smaller|huge|tiny|big|small)|com o dobro do tamanho|o dobro do tamanho|(?:com |pel)?a metade do tamanho|twice (?:as big|the size)|half the size)$");
    if let Some(m) = sized.caps(s).filter(|_| !more(s)) {
        let how = group(&m, 2);
        let big = rx!(r"\b(?:menor|menores|pequen\w+|smaller|small|tiny)\b").hit(how) == lesser;
        r.w.much = times(how).0.unwrap_or_else(|| step(big, if rx!("gigant|enorm|huge|tiny").hit(how) { 2.0 } else { force_ }));
        r.what(group(&m, 1));
        return r.done(Do::Size);
    }
    let m = made!(r"^({MOVE}|{PUT})\s+(.+)$").caps(s)?;
    let (verb, text) = (group(&m, 1), group(&m, 2));
    let (mut thing_, english) = (text, made!(r"{ENGLISH}a\s").hit(s));
    let counted = if english {
        rx!(r"^(?!mais (?:para|pra|perto|longe)\b)(?:(mais )?(?:(uma?|an?|outr[oa]|another)|uns|umas|some|(\d|dois|duas|tres|quatro|cinco|two|three|four|five))|mais)\s+")
    } else {
        rx!(r"^(?!mais (?:para|pra|perto|longe)\b)(?:(mais )?(?:(uma?|an|outr[oa]|another)|uns|umas|some|(\d|dois|duas|tres|quatro|cinco|two|three|four|five))|mais)\s+")
    };
    let new = counted.caps(text);
    r.w.new = new.is_some() || rx!("^(?:adicion|acrescent|inclu|desenh|add|draw)").hit(verb);
    let kind = if r.w.new { Do::Put } else { Do::Move };
    if let Some(m) = new {
        let n = group(&m, 3);
        r.w.many = match n {
            "" if m.get(2).is_some() || group(&m, 0).trim() == "mais" => 1,
            "" | "tres" | "three" => 3,
            "dois" | "duas" | "two" => 2,
            "quatro" | "four" => 4,
            n => n.parse().unwrap_or(5).clamp(1, 6),
        };
    }
    if let Some(up) = rx!("^(?:(sob|sub|levant|raise)|(desc|abaix|lower)|(aproxim)|(afast))").caps(verb) {
        if !r.place(thing_) {
            r.what(thing_);
        }
        if r.w.place.is_none_or(|p| p == "em") {
            r.w.place = if up.get(1).is_some() { Some("cima") } else if up.get(2).is_some() { Some("baixo") } else { None };
        }
        if up.get(3).is_some() || up.get(4).is_some() {
            let of = rx!(r"^(.+?)\s+(?:d[oae]s?|from|to)\s+(.+)$").caps(thing_)?;
            r.what(group(&of, 1));
            r.w.on = Some(thing(group(&of, 2)));
            r.w.place = Some(if up.get(3).is_some() { "lado" } else { "longe" });
        }
        r.w.much = force_;
        r.w.place?;
        return r.done(kind);
    }
    r.w.much = force_;
    if !r.place(thing_) {
        if !r.w.new {
            return None;
        }
        thing_ = text;
        r.what(thing_);
    }
    // Another drawing, and not one more piece of this one.
    if r.w.on.is_none() && r.w.place.is_none() && rx!("^(?:desenh|draw|faz|faca|fazer|quero|da$|de$|give)").hit(verb) || r.w.new && r.w.what.chars().count() > 90 {
        return None;
    }
    r.done(kind)
}

/// What was asked, one by one, or None when it is not all understood: then nobody guesses half of it.
pub fn read(request: &str) -> Option<Vec<Want>> {
    let raw = rx!(r"\s+").swap(request, " ");
    let mut raw = raw.trim_matches([' ', '.', '!', '?']).to_owned();
    let mut all = plain(&raw);
    if all.chars().count() != raw.chars().count() {
        raw.clone_from(&all);
    }
    let elsewhere = rx!(r"\b(?:volume|musica|music|song|playlist|modo|mode|janela d[oa] (?:programa|paint|navegador)|window|zoom|brilho da tela|pincel|brush|ferramenta|tool|arquivo|file|pasta|folder|salv\w*|save|abr[aei]\w*|open|fech\w*|close|spotify|youtube|site|video|mensagem|message|whatsapp|email|lembrete|reminder|alarme|alarm|timer|print|luz d[oae]|luzes|copi\w*|copy|col[ae]r?|paste|imprim\w*|manda\w*|envi\w*|send|jogo|game)\b");
    if !(4..=240).contains(&all.chars().count()) || elsewhere.hit(&all) {
        return None;
    }
    let polite = rx!(r"^(?:(?:agora|entao|ai|ok|beleza|por favor|please|now|no paint|no desenho|nesse desenho|voce (?:pode|consegue)|pode|podia|da pra|can you|could you|(?:eu )?(?:quero|queria|preciso|gostaria) que (?:voce )?|me)\s*,?\s+)+");
    if let Some(at) = polite.caps(&all).map(|m| span(&m).end) {
        (raw, all) = (same(&raw, &all, at, all.len()), all[at..].to_owned());
    }
    let tail = rx!(r"(?:\s*,?\s*(?:por favor|please|pfv?|pra mim|para mim|for me|no desenho|do desenho|desse desenho|nesse desenho|in the drawing|no paint|ai|tambem|agora|now))+$");
    if let Some(at) = tail.caps(&all).map(|m| span(&m).start) {
        (raw, all) = (same(&raw, &all, 0, at), all[..at].to_owned());
    }
    let back = rx!(r"^(?:desfaz|desfaca|desfazer|undo|reverte|reverter|volta|volte|voltar|deixa|deixe|go back|put it back)(?: (?:o que (?:voce )?fez|isso|essa mudanca|a (?:ultima )?mudanca|a ultima|o desenho|it|that|the change))?(?: (?:como|ao que|pra como|para como|do jeito que|to how it|as it|to what it) (?:ele |tava|estava|era|was)+(?: antes| before)?| atras| pra tras)?$");
    if back.hit(&all) && !rx!(r"^(?:deix[ae]|volt[ae])(?: isso| o desenho)?$").hit(&all) {
        return Some(vec![Want { kind: Do::Back, what: String::new(), named: String::new(), on: None, place: None, ink: None, from: None, much: 1.0, all: false, new: false, many: 1 }]);
    }
    let cut = made!(r"\s*(?:[,;.]\s*(?:e\s+|and\s+)?|\s(?:e|and)\s+(?:(?:depois|tambem|then|also)\s+)?)(?=(?:{OUT}|{DYE}|{BIG}|{SMALL}|coloca|coloque|ponha|poe|bota|bote|adiciona|adicione|deixa|deixe|muda|mude|troca|troque|move|mova|leva|leve|add|put|make|change)\b)");
    let (mut parts, mut from) = (Vec::new(), 0);
    for m in cut.all(&all).iter().filter_map(|m| m.get(0)) {
        if m.start() > from {
            parts.push((from, m.start()));
            from = m.end();
        }
    }
    parts.push((from, all.len()));
    let mut l: Vec<Want> = Vec::new();
    for (a, b) in parts {
        // "o sol maior e vermelho": two things about the same piece.
        let part = all[a..b].trim();
        let pair = made!(r"^(\S+)\s+(.+?)\s+((?:(?:{LITTLE}|{LOTS}|mais|menos|more|less)\s+)*\S+)\s+(?:e|and)\s+((?:(?:{LITTLE}|{LOTS}|mais|menos|more|less)\s+)*\S+(?: (?:claro|escuro|clara|escura))?)$").caps(part).filter(|m| sizes(group(m, 3)) != sizes(group(m, 4)));
        let two = pair.and_then(|m| {
            let half = |i: usize| format!("{} {} {}", group(&m, 1), group(&m, 2), group(&m, i));
            let (x, y) = (half(3), half(4));
            Some((one(&x, &x)?, one(&y, &y)?)).filter(|(x, y)| x.what == y.what && x.kind != y.kind)
        });
        if let Some((x, y)) = two {
            l.extend([x, y]);
            continue;
        }
        let mut w = one(part, same(&raw, &all, a, b).trim())?;
        if let Some(last) = l.last().filter(|_| rx!(r"^(?:el[ea]s?|it|them|isso|n?el[ea])$").hit(&w.what)) {
            w.what.clone_from(&last.what);
            w.named.clone_from(&last.what);
        }
        l.push(w);
    }
    (l.len() <= 6).then_some(l)
}

fn sizes(s: &str) -> bool {
    rx!(r"\b(?:maior(?:es)?|menor(?:es)?|grandes?|pequen[oa]s?|enormes?|gigantes?|bigger|larger|smaller|big|small|huge|tiny)$").hit(s)
}

// ---- what an AI answers

/// The numbers of the pieces in an answer; empty when it says that there is none, None when it said something else.
pub fn numbers(said: &str, most: usize) -> Option<Vec<usize>> {
    let said = plain(said);
    if rx!(r"\b(?:nenhum\w*|none|nao (?:esta|tem|ha|existe))\b").hit(&said) {
        return Some(Vec::new());
    }
    if rx!("[a-z]{4,}").all(&said).len() > 12 {
        return None;
    }
    let mut o = Vec::new();
    for n in rx!(r"\d{1,3}").all(&said).iter().filter_map(|m| group(m, 0).parse().ok()) {
        if (1..=most).contains(&n) && !o.contains(&n) {
            o.push(n);
        }
    }
    (!o.is_empty()).then_some(o)
}

/// Where a new thing goes: the piece it touches, on which side of it, and how wide it is for that piece. No piece is a thing that touches
/// none, with a part of the whole sheet.
pub fn spot(said: &str, most: usize) -> Option<(Option<usize>, String, f32)> {
    let said = plain(said);
    if let Some(m) = rx!(r"\b(\d{1,3})\W+(cima|baixo|esquerda|direita|meio)\W+(\d{1,3})\b").caps(&said) {
        let n = group(&m, 1).parse().ok().filter(|n| (1..=most).contains(n))?;
        return Some((Some(n), group(&m, 2).to_owned(), group(&m, 3).parse::<f32>().ok()?.clamp(5.0, 400.0) / 100.0));
    }
    let m = rx!(r"\bsolt[ao]\W+(\d{1,3})\b").caps(&said)?;
    Some((None, "solta".to_owned(), group(&m, 1).parse::<f32>().ok()?.clamp(4.0, 90.0) / 100.0))
}

// ---- from one version to the other, dot by dot

/// What is painted again: the picture, where it goes on the sheet, from 0 to 1, and the color that stands for what must not be touched.
/// Without that color nothing is left out.
#[derive(Debug, Clone, PartialEq)]
pub struct Touch {
    pub picture: Dots,
    pub at: Frame,
    pub key: Option<u32>,
}

/// Where two sheets of the same size are different: each dot, and the rectangle around them (left, top, right, bottom).
pub(crate) type Apart = (Vec<bool>, Option<[usize; 4]>);

pub(crate) fn differs(a: &Dots, b: &Dots, least: i32) -> Apart {
    let at: Vec<bool> = a.rgb.iter().zip(&b.rgb).map(|(a, b)| a != b && off(*a, *b) >= least).collect();
    let around = (0..at.len()).filter(|i| at[*i]).map(|i| (i % a.wide, i / a.wide)).fold([usize::MAX, usize::MAX, 0, 0], |r, (x, y)| [r[0].min(x), r[1].min(y), r[2].max(x + 1), r[3].max(y + 1)]);
    (at, (around[2] > 0).then_some(around))
}

/// The dots at the side of this one.
pub(crate) fn beside(i: usize, w: usize, all: usize) -> impl Iterator<Item = usize> {
    [(!i.is_multiple_of(w)).then(|| i - 1), (i % w < w - 1).then_some(i + 1), i.checked_sub(w), Some(i + w).filter(|u| *u < all)].into_iter().flatten()
}

pub(crate) fn wider(mut at: Vec<bool>, w: usize, by: usize) -> Vec<bool> {
    for _ in 0..by {
        let mut next = at.clone();
        for i in (0..at.len()).filter(|i| at[*i]) {
            beside(i, w, at.len()).for_each(|u| next[u] = true);
        }
        at = next;
    }
    at
}

/// Only the dots that change, in the color they are going to have, and a color that is in none of them where nothing is to be touched.
/// `grow`: how far around it goes too, because a brush does not end where the numbers say. None when they are the same.
pub fn only(was: &Dots, now: &Dots, least: i32, grow: usize) -> Option<Touch> {
    let (w, h) = (now.wide, now.high);
    if (was.wide, was.high) != (w, h) {
        return None;
    }
    let (at, around) = differs(was, now, least);
    let [x0, y0, x1, y1] = around?;
    let at = wider(at, w, grow);
    let (x0, y0, x1, y1) = (x0.saturating_sub(grow + 4), y0.saturating_sub(grow + 4), (x1 + grow + 4).min(w), (y1 + grow + 4).min(h));
    let inks: std::collections::HashSet<u32> = at.iter().zip(&now.rgb).filter(|(a, _)| **a).map(|(_, c)| c & 0xF8_F8F8).collect();
    let (mut key, mut far) = (0, -1);
    for c in [0xFF_00FF, 0x00_FF00, 0x00_FFFF, 0xFF_FF00, 0x00_00FF, 0xFF_0000] {
        let near = inks.iter().map(|d| off(c, *d)).min().unwrap_or(i32::MAX);
        if near > far {
            (far, key) = (near, c);
        }
    }
    let rgb = (y0..y1).flat_map(|y| y * w + x0..y * w + x1).map(|i| if at[i] { now.rgb[i] } else { key }).collect();
    let part = |v: usize, of: usize| v as f32 / of as f32;
    let at = Frame { x: part(x0, w), y: part(y0, h), w: part(x1 - x0, w), h: part(y1 - y0, h) };
    Some(Touch { picture: Dots { wide: x1 - x0, high: y1 - y0, rgb }, at, key: Some(key) })
}
