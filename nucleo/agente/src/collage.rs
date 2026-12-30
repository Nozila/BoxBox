//! How an AI of a few gigabytes draws: it says which pieces there are, the size of each and what each one touches, like cut paper, and
//! the program cuts and glues. Only a piece with an outline of its own is asked again, alone, in its own box. What comes out is the same
//! drawing the big ones write, and goes through the same checks. src/Collage.cs.
use crate::artist::Studio;
use crate::grain::{self, safe};
use crate::mind::Fault;
use crate::rx::{group, rx};
use crate::shapes::Point;
use boxbox_guarda::text::plain;
use std::f64::consts::PI;

pub(crate) const RULE: &str = "Você monta desenhos com peças simples, como recortes de papel colorido. As peças têm nome de gente: chapeu, olho, telhado. A folha vai de 0 a 1000 para a direita e de 0 a 800 para BAIXO: o topo é y perto de 0. Escreva uma peça por linha, da que fica atrás para a que fica na frente, de 5 a 16 peças, sem mais nada:\nnome | forma | centro x, centro y, largura, altura | #cor | nome da peça em que encosta | extras\nformas: oval, retangulo, redondo (cantos redondos), triangulo (ponta para cima), triangulo baixo, trapezio, losango, gota, lua, nuvem, linha, livre (contorno próprio, até 3 peças), caixa (bloco visto em perspectiva: prédio, mesa, celeiro), fundo (vai de um lado ao outro da folha: céu, chão, parede, mar), texto PALAVRA (letras prontas, só se o pedido tiver palavras)\nextras, separados por vírgula: par (existe outra igual do outro lado: escreva só uma), gira 20 (graus), volume (massa redonda, com luz e sombra), atras (fica atrás da peça em que encosta), chao (pisa no chão e faz sombra), longe (está distante), degrade #cor (a cor vira essa outra embaixo), e um material: tijolo, madeira, tabuas, grama, pelo, escama, pedra, agua, folhas, ladrilho, listras, pontos\nSe o pedido é um lugar, comece pelos fundos: primeiro o céu, depois o chão. Senão, comece pela peça maior, no meio da folha, com quase metade da altura. Compare os tamanhos: cada peça tem que ter o tamanho certo perto da maior. As peças que fazem reconhecer a coisa não podem faltar.\nExemplo, uma borboleta:\ncorpo | oval | 500, 400, 80, 420 | #4A3328 | - | volume\nasa de cima | gota | 340, 270, 300, 260 | #F08A24 | corpo | par, gira 300, atras\nasa de baixo | oval | 370, 500, 220, 200 | #F5B041 | corpo | par, atras\nmancha | oval | 320, 260, 90, 80 | #FFFFFF | asa de cima |\nantena | linha | 465, 150, 60, 100 | #4A3328 | corpo | par, gira 180\nolho | oval | 482, 215, 18, 22 | #111111 | corpo | par";
const FREE: &str = "Você desenha o contorno de uma peça só, dentro de uma caixa de 0 a 100 para a direita e de 0 a 100 para BAIXO. Responda só com os pontos do contorno, de 6 a 18, na ordem de quem dá a volta por fora, escritos assim: 10 90, 20 40, 50 5, 80 40, 90 90";
pub(crate) const AGAIN: &str = "\n\nA imagem mostra como ficou de verdade. Olhe a imagem: o que falta, o que está grande ou pequeno demais, o que está fora do lugar? Escreva de novo só as linhas erradas, inteiras e com o mesmo nome, e as peças que faltam. Para tirar uma peça: nome | fora. Se está bom, responda: bom";

#[derive(Debug, Clone, Default, PartialEq)]
pub struct Piece {
    pub name: String,
    kind: String,
    ink: String,
    on: String,
    /// The line it came in, to be shown back.
    line: String,
    grain: Option<&'static str>,
    blend: Option<String>,
    text: Option<String>,
    stands: bool,
    away: bool,
    deep: f32,
    at: Point,
    size: Point,
    turn: f32,
    pair: bool,
    round: bool,
    behind: bool,
    /// The outline that is only of this one.
    own: Option<Vec<Point>>,
}

fn clean(s: &str) -> String {
    rx!("[^a-z0-9 ]+").swap(&plain(s), " ").trim().to_owned()
}

pub fn read(said: &str) -> Vec<Piece> {
    let mut l: Vec<Piece> = Vec::new();
    for raw in said.split('\n').map(str::trim) {
        let c: Vec<&str> = raw.trim_matches('|').split('|').collect();
        if c.len() < 4 || l.len() >= 40 {
            continue;
        }
        let n: Vec<f32> = rx!(r"-?\d+(?:\.\d+)?").all(c[2]).iter().filter_map(|m| group(m, 0).parse::<f32>().ok()).map(|v| v.clamp(-400.0, 1400.0)).collect();
        let (name, ink) = (clean(c[0]), rx!("#[0-9A-Fa-f]{6}").caps(c[3]).map(|m| group(&m, 0).to_owned()));
        let ([x, y, w, h, ..], Some(ink), false) = (&n[..], ink, name.is_empty()) else { continue };
        if w.abs() < 2.0 && h.abs() < 2.0 {
            continue;
        }
        let more = c.get(5).copied().unwrap_or("");
        let extra = clean(more);
        let has = |w: &str| extra.split(' ').any(|x| x == w);
        let mut p = Piece {
            name,
            kind: clean(c[1]),
            ink,
            on: c.get(4).map_or(String::new(), |o| clean(o)),
            line: raw.to_owned(),
            grain: extra.split(' ').filter(|p| *p != "sol" && *p != "par").find_map(grain::kind),
            blend: rx!(r"(?i)degrad\w*\s*(#[0-9A-F]{6})").caps(more).map(|m| group(&m, 1).to_owned()),
            text: rx!(r"(?i)^texto\s*:?\s*(.+)$").caps(c[1].trim()).map(|m| group(&m, 1).trim_matches([' ', '"', '“', '”']).to_owned()),
            stands: has("chao"),
            away: has("longe"),
            deep: rx!(r"\bfundura (\d+)").caps(&extra).and_then(|m| group(&m, 1).parse().ok()).unwrap_or(35.0),
            at: (*x, *y),
            size: (w.abs().max(2.0), h.abs().max(2.0)),
            turn: rx!(r"gira\s*(-?\d+)").caps(more).and_then(|m| group(&m, 1).parse::<f32>().ok()).unwrap_or(0.0) % 360.0,
            pair: has("par"),
            round: has("volume"),
            behind: has("atras"),
            own: None,
        };
        match l.iter().find(|q| q.name == p.name) {
            None => l.push(p),
            Some(q) if q.at == p.at => {}
            Some(_) => {
                // The table shown back carries the new name, or the correction would come as one more piece.
                let n = (2..).find(|n| !l.iter().any(|q| q.name == format!("{} {n}", p.name))).unwrap_or(2);
                p.name = format!("{} {n}", p.name);
                let rest = p.line.trim_start_matches(['|', ' ']);
                p.line = format!("{} {}", p.name, &rest[rest.find('|').unwrap_or(0)..]);
                l.push(p);
            }
        }
    }
    l
}

/// The same pieces with the ones it wrote again in their places, and without the ones it took out. None: nothing changed.
pub fn mend(l: &[Piece], said: &str) -> Option<Vec<Piece>> {
    let mut o = l.to_vec();
    for m in rx!(r"(?im)^\W*([^|\n]+?)\s*\|\s*(?:fora|tira|remove)\b").all(said) {
        let name = clean(group(&m, 1));
        o.retain(|p| p.name != name);
    }
    let mut any = o.len() < l.len();
    for mut p in read(said) {
        match o.iter_mut().find(|q| q.name == p.name) {
            None => o.push(p),
            Some(q) if q.line == p.line => continue,
            Some(q) => {
                if p.kind == q.kind {
                    p.own = q.own.take();
                }
                *q = p;
            }
        }
        any = true;
    }
    (any && o.len() > 2).then_some(o)
}

pub(crate) fn table(l: &[Piece]) -> String {
    l.iter().map(|p| format!("{}\n", p.line)).collect()
}

/// Points that go around, given inside of a box from 0 to 100.
fn rim(said: &str) -> Option<Vec<Point>> {
    let all = rx!(r"(-?\d+(?:\.\d+)?)[\s;]+(-?\d+(?:\.\d+)?)").all(said);
    let of = |s: &str| s.parse::<f32>().unwrap_or(0.0).clamp(0.0, 100.0);
    let o: Vec<Point> = all.iter().take(60).map(|m| (of(group(m, 1)), of(group(m, 2)))).collect();
    (o.len() > 3).then_some(o)
}

/// The outline of a piece from -1 to 1, and if it is a soft one. Whatever was drawn fills the box from side to side: the box is what
/// gives the proportion.
fn outline(p: &Piece) -> (Vec<Point>, bool) {
    if let Some(own) = &p.own {
        let (l, t, r, b) = own.iter().fold((999.0_f32, 999.0_f32, -999.0_f32, -999.0_f32), |(l, t, r, b), q| (l.min(q.0), t.min(q.1), r.max(q.0), b.max(q.1)));
        if r - l > 5.0 && b - t > 5.0 {
            return (own.iter().map(|q| ((q.0 - l) / (r - l) * 2.0 - 1.0, (q.1 - t) / (b - t) * 2.0 - 1.0)).collect(), true);
        }
    }
    let k = |start: &str| p.kind.starts_with(start);
    let short = |x: f64, y: f64| (x.clamp(-1.0, 1.0) as f32, y.clamp(-1.0, 1.0) as f32);
    let o = if k("ret") || k("quad") {
        vec![(-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0)]
    } else if k("tri") && p.kind.contains("baixo") {
        vec![(-1.0, -1.0), (1.0, -1.0), (0.0, 1.0)]
    } else if k("tri") {
        vec![(0.0, -1.0), (1.0, 1.0), (-1.0, 1.0)]
    } else if k("trap") {
        vec![(-0.62, -1.0), (0.62, -1.0), (1.0, 1.0), (-1.0, 1.0)]
    } else if k("nuv") {
        let puffs = [[-0.62, 0.4, 0.38, 0.55, 90.0, 262.0], [-0.12, -0.1, 0.46, 0.9, 196.0, 318.0], [0.58, 0.32, 0.42, 0.66, 246.0, 450.0]];
        let puff = |v: [f32; 6]| {
            (0..=12).map(move |i| f64::from(v[4] + (v[5] - v[4]) * i as f32 / 12.0) * PI / 180.0).map(move |t| short(f64::from(v[0]) + f64::from(v[2]) * t.cos(), f64::from(v[1]) + f64::from(v[3]) * t.sin()))
        };
        puffs.into_iter().flat_map(puff).collect()
    } else if k("los") {
        vec![(0.0, -1.0), (1.0, 0.0), (0.0, 1.0), (-1.0, 0.0)]
    } else if k("lua") {
        let out = (0..=24).map(|i| PI * (0.5 + f64::from(i) / 24.0)).map(|t| ((1.0 + 2.0 * t.cos()) as f32, t.sin() as f32));
        out.chain((1..24).map(|i| PI * (1.5 - f64::from(i) / 24.0)).map(|t| ((1.0 + 1.1 * t.cos()) as f32, t.sin() as f32))).collect()
    } else {
        let around = |i: u32| {
            let (mut s, mut c) = (PI * f64::from(i) / 24.0).sin_cos();
            if k("red") {
                let q = (c.abs().powi(5) + s.abs().powi(5)).powf(-0.2);
                (s, c) = (s * q, c * q);
            } else if k("gota") {
                c *= ((1.0 + s) / 2.0).max(0.0).powf(0.75) * 1.32;
            }
            (c.clamp(-1.0, 1.0) as f32, s as f32)
        };
        (0..48).map(around).collect()
    };
    (o, false)
}

/// A number without what comes after the comma.
fn whole(v: f64) -> String {
    (v.round_ties_even() as i64).to_string()
}

/// The pieces as the drawing every AI writes, with what touches what said in it.
pub fn svg(l: &[Piece], light: Option<&str>) -> String {
    let mut b = format!("<svg viewBox=\"0 0 1000 800\" luz=\"{}\">", light.unwrap_or("esquerda cima"));
    let num = |v: f32| whole(f64::from(v));
    for (i, p) in l.iter().enumerate() {
        let on = l.iter().enumerate().find(|(j, q)| *j != i && q.name == p.on).map(|(_, q)| q);
        let mut more = format!(" id=\"{}\"", p.name);
        if let Some(on) = on {
            more += &format!(" em=\"{}\"", on.name);
            if p.behind {
                more += &format!(" atras=\"{}\"", on.name);
            }
        }
        if p.pair && on.is_none_or(|o| !o.pair) {
            more += &format!(" par=\"{}\"", on.map_or("500", |o| &o.name));
        }
        let (line, words) = (p.kind.starts_with("linha"), p.kind.starts_with("texto"));
        if !line && !words {
            more += &p.grain.map_or(String::new(), |g| format!(" textura=\"{g}\""));
            more += &p.blend.as_ref().map_or(String::new(), |c| format!(" degrade=\"{c}\""));
        }
        more += if p.stands { " chao=\"sim\"" } else { "" };
        more += if p.away { " plano=\"longe\"" } else { "" };
        let ((x, y), (w, h), ink) = (p.at, p.size, &p.ink);
        if p.kind.starts_with("fundo") {
            let top = (y - h / 2.0).max(0.0);
            b += &format!("<rect{more} x=\"0\" y=\"{}\" width=\"1000\" height=\"{}\" fill=\"{ink}\"/>", num(top), num(if y + h / 2.0 > 700.0 { 800.0 - top } else { h }));
            continue;
        }
        if p.kind.starts_with("caixa") {
            b += &format!("<caixa{more} x=\"{}\" y=\"{}\" width=\"{}\" height=\"{}\" fundura=\"{}\" fill=\"{ink}\"/>", num(x - w / 2.0), num(y - h / 2.0), num(w), num(h), num(p.deep));
            continue;
        }
        if let Some(text) = &p.text {
            b += &format!("<texto{more} diz=\"{}\" x=\"{}\" y=\"{}\" font-size=\"{}\" text-anchor=\"middle\" fill=\"{ink}\"/>", safe(text), num(x), num(y + h * 0.35), num((h * 1.2).max(40.0)));
            continue;
        }
        let (sin, cos) = (f64::from(p.turn) * PI / 180.0).sin_cos();
        let at = |q: Point| {
            let (u, v) = (f64::from(q.0 * w / 2.0), f64::from(q.1 * h / 2.0));
            format!("{} {}", whole(f64::from(x) + u * cos - v * sin), whole(f64::from(y) + u * sin + v * cos))
        };
        if line {
            b += &format!("<path{more} d=\"M{} L{}\" fill=\"none\" stroke=\"{ink}\" stroke-width=\"7\"/>", at((-1.0, -1.0)), at((1.0, 1.0)));
            continue;
        }
        let (o, soft) = outline(p);
        let n = o.len();
        let mut d = format!("M{}", at(o[0]));
        if soft {
            for i in 0..n {
                let (w, x, y, z) = (o[(i + n - 1) % n], o[i], o[(i + 1) % n], o[(i + 2) % n]);
                d += &format!(" C{} {} {}", at((x.0 + (y.0 - w.0) / 6.0, x.1 + (y.1 - w.1) / 6.0)), at((y.0 - (z.0 - x.0) / 6.0, y.1 - (z.1 - x.1) / 6.0)), at(y));
            }
        } else {
            o[1..].iter().for_each(|q| d += &format!(" L{}", at(*q)));
        }
        b += &format!("<path{more}{} d=\"{d} Z\" fill=\"{ink}\"/>", if p.round { " volume=\"redondo\"" } else { "" });
    }
    b + "</svg>"
}

/// Asks for the pieces, and then only for the outlines that are not a simple shape. None when it could not.
pub(crate) fn think(what: &str, s: &dyn Studio) -> Result<Option<Vec<Piece>>, Fault> {
    let mut l = Vec::new();
    for _ in 0..2 {
        if l.len() < 3 && !s.stopped() {
            l = read(&s.ask(RULE, &format!("Desenhe: {what}"), None, 1100)?);
        }
    }
    if l.len() < 3 || s.stopped() {
        return Ok(None);
    }
    cut(&mut l, what, s);
    Ok(Some(l))
}

/// Without an answer it is an oval, that is better than a hole.
pub(crate) fn cut(l: &mut [Piece], what: &str, s: &dyn Studio) {
    for p in l.iter_mut().filter(|p| p.own.is_none() && p.kind.starts_with("livre")).take(3) {
        if s.stopped() {
            return;
        }
        s.says(&format!("Recortando a peça: {}", p.name));
        let (w, h) = p.size;
        let how = if w > h * 1.3 { "mais larga do que alta" } else if h > w * 1.3 { "mais alta do que larga" } else { "quase tão alta quanto larga" };
        let text = format!("O desenho é: {what}\nA peça é: {}, {how}", p.name);
        p.own = s.ask(FREE, &text, None, 260).ok().and_then(|a| rim(&a));
    }
}
