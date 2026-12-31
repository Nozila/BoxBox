//! What somebody means when they answer "which one?": a position, a color, any of them, or a name. The rest of the sentence, like a code
//! said along with it, is not part of the name. `Which` of src/Which.cs.
use crate::easel::Dots;
use crate::rx::{group, rx, Rx};
use boxbox_guarda::guard::{Area, Sight, Spot};
use boxbox_guarda::text::plain;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum At {
    /// Counted from zero.
    From(usize),
    /// Counted from the end, zero is the last one.
    Back(usize),
    Middle,
}

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Which {
    pub at: Option<At>,
    /// The position said along with the color.
    pub also: Option<At>,
    pub color: Option<&'static str>,
    pub name: String,
}

const ORDERS: [&str; 6] = ["primeir[oa]|first|1[oa]?", "segund[oa]|second|2[oa]?", "terceir[oa]|third|3[oa]?", "quart[oa]|fourth|4[oa]?", "quint[oa]|fifth|5[oa]?", "sext[oa]|sixth|6[oa]?"];
const COLORS: [(&str, &str); 10] = [
    ("white", "branc[oa]s?|branquinh[oa]|clarinh[oa]|(?:fundo|foto|mais) clar[oa]|white"),
    ("black", "pret[oa]s?|escur[oa]s?|negr[oa]s?|black|dark"),
    ("red", "vermelh[oa]s?|red"),
    ("orange", "laranjas?|orange"),
    ("yellow", "amarel[oa]s?|dourad[oa]s?|yellow|gold"),
    ("green", "verdes?|green"),
    ("blue", "azu[li]s?|azul|blue"),
    ("purple", "rox[oa]s?|lilas|violeta|purple"),
    ("pink", "rosas?|pink"),
    ("gray", "cinzas?|gr[ae]y"),
];

fn colored(text: &str) -> Option<(&'static str, String)> {
    COLORS.iter().find_map(|(name, says)| Rx::new(&format!(r"\b(?:{says})\b")).caps(text).map(|m| (*name, group(&m, 0).to_owned())))
}

impl Which {
    pub fn read(answer: &str) -> Which {
        let s = rx!(r"\s+").swap(answer, " ").trim().to_owned();
        let p = plain(&s);
        let first = rx!(r"[,;.!?]| e (?:o|a|os|as|com|se|depois|ai|usa|usar|coloca|bota)\b| mas | que | and ").split(&p)[0].trim().to_owned();
        let head = if first.is_empty() { p.clone() } else { first };
        let mut c = Which::default();
        let own = rx!(r"(?i)[,;.!?]| e (?:o|a|os|as|com|se|depois|usa|usar|coloca|bota)\b| mas | que | and ").split(&s)[0].trim().to_owned();
        let own = rx!(r"(?i)^(?:(?:pode ser|pode usar|eu quero|quero|usa|use|usar|entra|entre|entrar|escolhe|escolha|escolher|seleciona|clica|vai|coloca|sim|é|e|a|o|as|os|na|no|da|do|com|em|conta|perfil|chamad[ao]|nome|the|use|pick|account)[ ,:]+)+").swap(&own, "");
        own.trim_matches([' ', '"', '“', '”', '\'']).clone_into(&mut c.name);
        if head.split(' ').count() > 8 {
            return c;
        }
        c.color = colored(&head).map(|c| c.0);
        let right = rx!(r"\b(?:direita|right)\b").hit(&head);
        let alone = !rx!(r"\d").hit(&head) || rx!(r"^(?:(?:a|o|conta|numero|opcao|e|perfil|number|usa|use|usar|pode|ser|quero|foto|imagem) )*\d[ao]?$").hit(&head);
        let order = ORDERS.iter().position(|o| Rx::new(&format!(r"\b(?:{o})\b")).hit(&head)).filter(|_| alone);
        c.at = match order {
            Some(i) if right => Some(At::Back(i)),
            Some(i) => Some(At::From(i)),
            None if right || rx!(r"\b(?:ultim[ao]|last)\b").hit(&head) => Some(At::Back(0)),
            None if rx!(r"\b(?:esquerda|left)\b").hit(&head) => Some(At::From(0)),
            None if rx!(r"\b(?:do meio|central|middle)\b").hit(&head) => Some(At::Middle),
            None if rx!(r"\b(?:qualquer|tanto faz|(?:voce|vc) (?:que )?(?:escolhe|decide|sabe)|a que quiser|any|whatever|either)\b").hit(&head) => Some(At::From(0)),
            None => None,
        };
        if c.color.is_some() {
            c.also = c.at.take();
        }
        c
    }

    /// The position in a row of so many.
    pub fn within(at: Option<At>, count: usize) -> Option<usize> {
        match at? {
            At::From(i) => Some(i),
            At::Back(i) => count.checked_sub(1 + i),
            At::Middle => (count % 2 == 1).then_some(count / 2),
        }
        .filter(|i| *i < count)
    }
}

/// The account the person already described in the request itself, in few words: "a de fundo branco no seletor" is not to be asked again.
/// "" when nothing was said.
pub fn told(request: &str) -> String {
    let p = rx!(r"\bme conta\b").swap(&plain(request), " ");
    if let Some(n) = rx!(r"\b(?:conta|perfil|usuario)\s+(?:(?:d[ao] )?steam\s+)?(?:chamad[oa]|de nome|com (?:o )?nome(?: de)?)\s+([\w.-]{2,30})").caps(&p) {
        return group(&n, 1).to_owned();
    }
    let (mut color, mut order) = (None, None);
    for part in rx!(r"[,;.!?\n]| e (?=(?:descobr|ach|list|ve|mostr|abr|entr|dentro|me |diz|pega)\w*)").split(&p) {
        if !rx!(r"\b(?:contas?|perfil|usuario|account|profile|seletor)\b").hit(part) {
            continue;
        }
        color = color.or_else(|| colored(part).map(|c| c.1));
        order = order.or_else(|| rx!(r"\b(?:primeir[oa]|segund[oa]|terceir[oa]|quart[oa]|ultim[oa]|first|second|third|last)\b").caps(part).map(|m| group(&m, 0).to_owned()));
    }
    match (color, order) {
        (None, order) => order.unwrap_or_default(),
        (Some(c), None) => format!("de fundo {c}"),
        (Some(c), Some(o)) => format!("{o} de fundo {c}"),
    }
}

/// The pictures that are there to be chosen, in the order they are read: their places in the list. The small ones around them are
/// decoration.
pub fn row(s: &Sight) -> Vec<usize> {
    let big = |least: i32| -> Vec<usize> { (0..s.spots.len()).filter(|i| s.spots[*i].kind == "imagem" && s.spots[*i].place.w >= least && s.spots[*i].place.h >= least).collect() };
    let mut l = big(60);
    if l.is_empty() {
        l = big(32);
    }
    if l.is_empty() {
        l = cards(s);
    }
    let size = |i: usize| i64::from(s.spots[i].place.w) * i64::from(s.spots[i].place.h);
    let most = l.iter().map(|i| size(*i)).max().unwrap_or(0);
    l.retain(|i| size(*i) * 2 >= most);
    // Lines first, from the top, and in each one from the left.
    l.sort_by_key(|i| (s.spots[*i].place.y, s.spots[*i].place.x));
    let mut lines: Vec<Vec<usize>> = Vec::new();
    for i in l {
        let p = s.spots[i].place;
        match lines.last_mut().filter(|line| {
            let q = s.spots[line[0]].place;
            (p.y + p.h / 2 - q.y - q.h / 2).abs() <= p.h.min(q.h) / 2
        }) {
            Some(line) => line.push(i),
            None => lines.push(vec![i]),
        }
    }
    for line in &mut lines {
        line.sort_by_key(|i| s.spots[*i].place.x);
    }
    lines.concat()
}

/// Some programs describe each account as a button or an item, and not as a picture: the biggest ones that have the same size.
fn cards(s: &Sight) -> Vec<usize> {
    let fits = |x: &Spot| matches!(x.kind.as_str(), "item" | "botão" | "link") && x.place.w >= 48 && x.place.h >= 48 && x.place.w < x.place.h * 3;
    let all: Vec<usize> = (0..s.spots.len()).filter(|i| fits(&s.spots[*i])).collect();
    let size = |i: usize| i64::from(s.spots[i].place.w) * i64::from(s.spots[i].place.h);
    let mut best: Vec<usize> = Vec::new();
    for a in &all {
        let one = s.spots[*a].place;
        let g: Vec<usize> = all.iter().copied().filter(|i| (s.spots[*i].place.w - one.w).abs() <= 12 && (s.spots[*i].place.h - one.h).abs() <= 12).collect();
        if g.len() > 1 && best.first().is_none_or(|b| size(*a) > size(*b)) {
            best = g;
        }
    }
    best
}

fn is(color: &str, (r, g, b): (u8, u8, u8)) -> bool {
    let (r, g, b) = (f64::from(r) / 255.0, f64::from(g) / 255.0, f64::from(b) / 255.0);
    let (v, low) = (r.max(g).max(b), r.min(g).min(b));
    let s = if v == 0.0 { 0.0 } else { (v - low) / v };
    match color {
        "white" => return v > 0.8 && s < 0.16,
        "black" => return v < 0.22,
        "gray" => return s < 0.16 && (0.22..=0.8).contains(&v),
        _ if s < 0.28 || v < 0.25 => return false,
        _ => {}
    }
    let d = v - low;
    let h = if v == r { (g - b) / d } else if v == g { 2.0 + (b - r) / d } else { 4.0 + (r - g) / d };
    let h = (h * 60.0 + 360.0) % 360.0;
    match color {
        "red" => !(15.0..345.0).contains(&h),
        "orange" => (15.0..42.0).contains(&h),
        "yellow" => (42.0..70.0).contains(&h),
        "green" => (70.0..170.0).contains(&h),
        "blue" => (170.0..260.0).contains(&h),
        "purple" => (260.0..300.0).contains(&h),
        "pink" => (300.0..345.0).contains(&h),
        _ => false,
    }
}

/// How much of the border of a picture, which is where its background shows, has that color.
fn share(b: &Dots, (left, top, right, bottom): (i32, i32, i32, i32), color: &str) -> f64 {
    let (wide, high) = (b.wide as i32, b.high as i32);
    let (left, top, right, bottom) = (left.max(0), top.max(0), right.min(wide), bottom.min(high));
    let (w, h) = (right - left, bottom - top);
    if w < 12 || h < 12 {
        return 0.0;
    }
    let (mut all, mut hit) = (0, 0);
    for y in (top + 2..bottom - 2).step_by(2) {
        for x in (left + 2..right - 2).step_by(2) {
            let u = (f64::from(x - left) * 2.0 / f64::from(w) - 1.0).abs();
            let v = (f64::from(y - top) * 2.0 / f64::from(h) - 1.0).abs();
            if u.max(v) < 0.55 {
                continue;
            }
            all += 1;
            let ink = b.rgb[y as usize * b.wide + x as usize];
            hit += i32::from(is(color, ((ink >> 16) as u8, (ink >> 8) as u8, ink as u8)));
        }
    }
    if all == 0 { 0.0 } else { f64::from(hit) / f64::from(all) }
}

/// The one that stands out by that color: its place in the row. Two alike, or none: None. `frame`: what the picture covers.
pub fn by_color(b: &Dots, frame: Area, s: &Sight, row: &[usize], color: &str) -> Option<usize> {
    if frame.w <= 0 || frame.h <= 0 {
        return None;
    }
    let (kx, ky) = (b.wide as f64 / f64::from(frame.w), b.high as f64 / f64::from(frame.h));
    let (mut top, mut next, mut best) = (0.0, 0.0, None);
    for (n, i) in row.iter().enumerate() {
        let p = s.spots[*i].place;
        let (x, y) = ((f64::from(p.x - frame.x) * kx) as i32, (f64::from(p.y - frame.y) * ky) as i32);
        let v = share(b, (x, y, x + (f64::from(p.w) * kx) as i32, y + (f64::from(p.h) * ky) as i32), color);
        if v > top {
            (next, top, best) = (top, v, Some(n));
        } else {
            next = f64::max(next, v);
        }
    }
    best.filter(|_| top >= 0.3 && top - next >= 0.15)
}

/// The words that appeared next to a picture while the mouse is over it, when they may be a name.
pub fn under(s: &Sight, pic: &Spot) -> Option<String> {
    let p = pic.place;
    let near = |x: &&Spot| {
        let q = x.place;
        x.kind == "escrito" && q.x < p.x + p.w + 40 && q.x + q.w > p.x - 40 && q.y < p.y + p.h + 60 && q.y + q.h > p.y - 60
    };
    let tip = s.spots.iter().find(near).map(|x| x.name.trim())?;
    (!tip.is_empty() && !rx!(r"^(?:who.{0,2}s .*|\+|x)$").hit(plain(tip).trim())).then(|| boxbox_guarda::text::short(tip, 40))
}
