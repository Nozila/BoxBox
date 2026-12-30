//! Changing the pieces of a drawing that is on the sheet: which ones are the thing that was said, what is done to them, and which dots
//! of the sheet change then. Nobody is asked where a hat goes when it can be measured, and everything else stays as it was. The second
//! half of src/Retouch.cs, with its numbers.
use crate::album::{self, Leaf, Page};
use crate::anatomy;
use crate::artist::{self, room, Studio, SYSTEM};
use crate::canvas::{clean, Canvas};
use crate::collage;
use crate::easel::{off, plan, Dots, SIDE};
use crate::flair::{self, gray};
use crate::retouch::{beside, called, differs, hue, numbers, only, read, spot, thing, wider, Do, Touch, Want};
use crate::rx::rx;
use crate::shapes::{floats, mix, part, Frame, Ink, Point, Shape, Sheet, WHITE};
use crate::svg;
use crate::veil;
use boxbox_guarda::text::{plain, words};
use std::collections::{HashMap, HashSet, VecDeque};

/// Why it was not done, to be told; "" when it was only stopped.
type Said<T> = Result<T, String>;

const DEEP: Ink = 0x0E_0C1E;
const WHERE: &str = "Não entendi para onde levar.";
const NO_COLOR: &str = "Não achei essa cor no desenho, então não mexi em nada.";
const WHICH: &str = "Você olha um desenho feito de peças numeradas e diz quais números formam a coisa pedida. Responda só os números, separados por espaço, sem explicar. Se essa coisa não está no desenho, responda só: nenhum";
const SPOT: &str = "Você diz onde uma coisa nova entra em um desenho feito de peças numeradas. Responda só uma linha, com três palavras: o número da peça em que ela encosta, o lado dessa peça (cima, baixo, esquerda, direita ou meio) e a largura da coisa nova em % da largura dessa peça.\nExemplo, um boné na cabeça, que é a peça 4: 4 cima 95\nExemplo, uma bola ao lado do menino, que é a peça 2: 2 direita 40\nSe ela não encosta em nada, como uma nuvem, responda: solta, e a largura em % da folha inteira. Exemplo: solta 20";
const SAME: &str = "cabeca rosto cara face head|telhado teto roof|sofa couch|porta door|janela window|sol sun|lua moon|nuvem cloud|arvore tree|casa house|olho eye|chapeu hat|gato cat|cachorro cao dog|carro car|flor flower|boca mouth|nariz nose|orelha ear|cabelo hair|ceu sky|mar sea|grama grass|chao ground floor|barco boat|mesa table|passaro passarinho bird|montanha mountain|estrela star|rabo cauda tail|asa wing|perna leg|braco arm|mao hand|corpo body|placa sign|estrada rua road|parede wall";
const NINE: [&str; 9] = ["em cima à esquerda", "em cima, no meio", "em cima à direita", "no meio, à esquerda", "no meio", "no meio, à direita", "embaixo à esquerda", "embaixo, no meio", "embaixo à direita"];

// ---- which pieces

/// A thing in the drawing: `own` has the pieces with its name, `all` also what is on them.
#[derive(Debug, Clone, Default)]
struct Group {
    own: Vec<usize>,
    all: Vec<usize>,
}

impl Group {
    fn of(l: &[usize]) -> Group {
        Group { own: l.to_vec(), all: l.to_vec() }
    }

    fn frame(&self, l: &Sheet) -> Frame {
        let mut b = Frame::default();
        for s in self.all.iter().map(|s| &l[*s]).filter(|s| s.of.is_none()) {
            let r = if s.ink.is_some() { s.frame().wider(s.width / 2.0, s.width / 2.0) } else { s.frame() };
            if r.w > 0.0 || r.h > 0.0 {
                b = if b.empty() { r } else { b.with(&r) };
            }
        }
        b
    }

    fn carry(&self, l: &mut Sheet, x: f32, y: f32) {
        for s in &self.all {
            l[*s].bend(|p| (p.0 + x, p.1 + y));
        }
    }

    fn stands(&self, l: &Sheet) -> bool {
        self.own.iter().any(|s| l[*s].casts) || self.own.iter().all(|s| alone(&l[*s]) && !in_air(&l[*s]))
    }
}

fn in_air(s: &Shape) -> bool {
    floats(s.id.as_deref().unwrap_or(""))
}

/// It is on nothing. In a picture of somebody else, what is around something does not carry it.
fn alone(s: &Shape) -> bool {
    s.on.as_ref().is_none_or(|o| o.starts_with('-'))
}

/// One of them, and the name that it has among the ones that mean the same.
fn stem(w: &str) -> String {
    let ends = [("oes", "ao"), ("aes", "ao"), ("ais", "al"), ("eis", "el"), ("ns", "m"), ("res", "r"), ("zes", "z"), ("s", "")];
    let end = ends.iter().find(|(e, _)| w.len() > e.len() + 1 && w.ends_with(e));
    let w = end.map_or(w.to_owned(), |(e, to)| format!("{}{to}", &w[..w.len() - e.len()]));
    SAME.split('|').find(|l| l.split(' ').any(|x| x == w)).and_then(|l| l.split(' ').next()).map_or(w, str::to_owned)
}

fn which() -> &'static crate::rx::Rx {
    rx!(r"^(?:(esquerd|left)|(direit|right)|(cima|alto|topo|top|upper)|(baixo|bottom|lower)|(meio|centro|middle)|(maior|grande|big|larg)|(menor|pequen|small)|(primeir|first)|(segund|second)|(terceir|third)|(ultim|last))")
}

fn small() -> &'static crate::rx::Rx {
    rx!(r"^(?:o|a|os|as|do|da|dos|das|de|no|na|nos|nas|em|com|e|que|esta|ta|fica|the|of|on|in|at|lado|mais|todos|todas|dois|duas|um|uma)$")
}

fn names(s: &Shape) -> Vec<String> {
    words(s.nick.as_deref().or(s.id.as_deref()).unwrap_or("")).iter().map(|w| stem(w)).collect()
}

/// Those that touch, or that are on each other, are one thing.
fn things(l: &Sheet, own: &[usize], sheet: Point) -> Vec<Group> {
    let one = |s: &usize| {
        let mut all = if l[*s].scene(sheet) { vec![*s] } else { l.kin(*s) };
        all.retain(|x| l[*x].of.is_none());
        Group { own: vec![*s], all }
    };
    let mut o: Vec<Group> = own.iter().map(one).collect();
    let by = sheet.0 * 0.008;
    let same = |a: &Group, b: &Group| {
        let nick = &l[a.own[0]].nick;
        a.all.iter().any(|x| b.all.contains(x)) || nick.is_some() && *nick != l[b.own[0]].nick && a.frame(l).wider(by, by).meets(&b.frame(l))
    };
    while let Some((i, j)) = (0..o.len()).flat_map(|i| (i + 1..o.len()).map(move |j| (i, j))).find(|(i, j)| same(&o[*i], &o[*j])) {
        let b = o.remove(j);
        let a = &mut o[i];
        for (to, from) in [(&mut a.own, b.own), (&mut a.all, b.all)] {
            from.into_iter().for_each(|x| if !to.contains(&x) { to.push(x) });
        }
    }
    o
}

fn place(b: &Frame, z: Point) -> &'static str {
    let third = |v: f32, all: f32| ((v * 3.0 / all) as i32).clamp(0, 2) as usize;
    let m = b.middle();
    NINE[third(m.1, z.1) * 3 + third(m.0, z.0)]
}

fn ink_of(s: &Shape) -> Ink {
    s.fill.or(s.ink).unwrap_or(0)
}

fn table(l: &Sheet, z: Point) -> String {
    let row = |(i, s): (usize, &usize)| {
        let (s, r) = (&l[*s], l[*s].frame());
        let share = |v: f32, all: f32| f64::from(v * 100.0 / all).round();
        format!("{} | {} | {} | {} | {}x{}\n", i + 1, s.id.as_deref().unwrap_or("sem nome"), called(ink_of(s)), place(&r, z), share(r.w, z.0), share(r.h, z.1))
    };
    l.order.iter().enumerate().filter(|(_, s)| l[**s].of.is_none()).map(row).collect()
}

/// The one that says what color the thing is.
fn main_of(l: &Sheet, of: &[usize]) -> Option<usize> {
    let (mut best, mut most) = (None, -1.0);
    for &s in of.iter().filter(|s| l[**s].tone.is_none() && l[**s].of.is_none()) {
        let a = l[s].area() * if l[s].fill.is_none() { 0.2 } else { 1.0 };
        if a > most {
            (best, most) = (Some(s), a);
        }
    }
    best.or_else(|| of.first().copied())
}

/// "O gato", in the drawing of a cat whose pieces are a head, a body and a tail.
fn is_subject(l: &Sheet, what: &str, head: &str) -> bool {
    if rx!("^(?:desenho|drawing|ele|ela|it)$").hit(head) {
        return true;
    }
    let n: Vec<String> = words(what).iter().filter(|w| !small().hit(w)).map(|w| stem(w)).collect();
    if n.first().is_none_or(|x| x != head) {
        return false;
    }
    let more = rx!(r"\s(?:e|and|com|with|n[oa]s?|em|on|in|perto|ao lado|do lado|segurando)\s").hit(&plain(what));
    !more || !l.order.iter().any(|s| l[*s].of.is_none() && names(&l[*s]).iter().any(|y| n[1..].contains(y)))
}

fn missing(l: &Sheet, name: &str) -> String {
    let mut has: Vec<String> = Vec::new();
    for s in l.order.iter().map(|s| &l[*s]).filter(|s| s.of.is_none() && s.id.is_some() && s.tone.is_none()) {
        let n = rx!(r"\s\d+$").swap(s.nick.as_deref().or(s.id.as_deref()).unwrap_or(""), "");
        let first = n.split(' ').next().unwrap_or("");
        if !has.contains(&n) && (first == n || !has.iter().any(|h| h == first)) {
            has.push(n);
        }
    }
    let have = if has.is_empty() { String::new() } else { format!("O que eu tenho nele: {}. ", has[..has.len().min(12)].join(", ")) };
    format!("Não achei isso no desenho que está na folha: {name}. {have}Não mexi em nada.")
}

/// Where the change happens.
struct Place<'a> {
    sheet: Point,
    /// What the whole drawing is.
    what: &'a str,
    /// The part that was painted, and all the room there is.
    area: Frame,
    field: Frame,
    seen: &'a Dots,
    asked: &'a str,
    /// What was wrong with it the last time.
    wrong: Option<&'a str>,
    s: &'a dyn Studio,
}

/// The things with this name. By the names of the pieces, by what the whole drawing is, and only then by asking. `host`: it is the one
/// that something is put on, so the largest one is good.
fn find(l: &Sheet, p: &Place, w: &Want, name: &str, host: bool) -> Said<Vec<Group>> {
    let words = words(name);
    let (mut nouns, mut pick, mut tint, mut of) = (Vec::new(), Vec::new(), None, None);
    for (i, x) in words.iter().enumerate() {
        if let Some(m) = which().caps(x).filter(|_| i > 0 || words.len() > 1) {
            pick.extend((1..12).filter(|k| m.get(*k).is_some()));
        } else if small().hit(x) {
            if !nouns.is_empty() && rx!("^(?:d[oae]s?|of)$").hit(x) && of.is_none() {
                of = Some(nouns.len());
            }
        } else if let Some(c) = hue(x).filter(|_| !nouns.is_empty()) {
            tint = Some(c);
        } else {
            nouns.push(stem(x));
        }
    }
    let Some(head) = nouns.first().cloned() else { return Err("Não entendi em que parte do desenho mexer. Diga o nome dela.".to_owned()) };
    let real = l.which(|s| s.of.is_none());
    let named = |is: &dyn Fn(&[String]) -> bool| -> Vec<usize> { real.iter().copied().filter(|s| is(&names(&l[*s]))).collect() };
    let main = &nouns[..of.unwrap_or(nouns.len())];
    let mut own = if main.len() > 1 { named(&|n| main.iter().all(|x| n.contains(x))) } else { Vec::new() };
    if own.is_empty() {
        own = named(&|n| n.first() == Some(&head));
    }
    if own.is_empty() {
        own = named(&|n| n.contains(&head));
    }
    if let Some(his) = of.and_then(|i| nouns.get(i)).filter(|_| own.len() > 1) {
        let his = named(&|n| n.contains(his));
        let near: Vec<usize> = own.iter().copied().filter(|s| his.iter().any(|h| l.kin(*h).contains(s))).collect();
        if !near.is_empty() {
            own = near;
        }
    }
    if own.is_empty() && is_subject(l, p.what, &head) {
        own = real.iter().copied().filter(|s| !l[*s].scene(p.sheet) && alone(&l[*s]) && !in_air(&l[*s])).collect();
    }
    let asked = own.is_empty();
    if asked {
        let text = format!("A coisa: {name}\nO desenho é: {}\n\nAs peças, da de trás para a da frente (número | nome | cor | onde | largura x altura, em % da folha):\n{}", p.what, table(l, p.sheet));
        let said = p.s.ask(WHICH, &text, Some(p.seen), 80).ok().and_then(|a| numbers(&a, l.order.len())).unwrap_or_default();
        own = said.iter().map(|n| l.order[n - 1]).filter(|s| l[*s].of.is_none()).collect();
        if own.is_empty() {
            return Err(missing(l, name));
        }
    }
    let mut g = things(l, &own, p.sheet);
    if let Some(want) = tint.map(called).filter(|_| g.len() > 1) {
        let f: Vec<Group> = g.iter().filter(|x| main_of(l, &x.own).is_some_and(|b| called(ink_of(&l[b])) == want)).cloned().collect();
        if !f.is_empty() {
            g = f;
        }
    }
    let size = |g: &Group| {
        let b = g.frame(l);
        b.w * b.h
    };
    let any = !pick.is_empty();
    for k in pick {
        let n = g.len();
        if n < 2 {
            break;
        }
        let of = |g: &Group| match k {
            3 | 4 => g.frame(l).middle().1,
            6 | 7 => size(g),
            _ => g.frame(l).middle().0,
        };
        g.sort_by(|a, b| of(a).total_cmp(&of(b)));
        let at = match k {
            1 | 3 | 7 | 8 => 0,
            9 => 1,
            10 => (n - 1).min(2),
            5 => n / 2,
            _ => n - 1,
        };
        g = vec![g.swap_remove(at)];
    }
    let many = words.iter().any(|x| !small().hit(x) && !which().hit(x) && stem(x) != *x && x.ends_with('s'));
    if g.len() > 1 && !asked && !w.all && !any && (host || matches!(w.kind, Do::Move | Do::Out)) && !many {
        if !host {
            return Err(format!("Tem mais de uma coisa com esse nome no desenho: {name} ({}). Diga qual: a da esquerda, a da direita, a maior, ou todas.", g.len()));
        }
        g.sort_by(|a, b| size(b).total_cmp(&size(a)));
        g.truncate(1);
    }
    Ok(g)
}

// ---- colors

fn light(c: Ink) -> f32 {
    (0.3 * part(c, 16) as f32 + 0.59 * part(c, 8) as f32 + 0.11 * part(c, 0) as f32) / 255.0
}

fn ends(c: Ink) -> (i32, i32) {
    let v = [16, 8, 0].map(|s| part(c, s));
    (v[0].min(v[1]).min(v[2]), v[0].max(v[1]).max(v[2]))
}

fn dull(c: Ink) -> bool {
    let (low, top) = ends(c);
    top - low < 14 || ((top - low) as f32) / (top as f32) < 0.16
}

/// Where a color is on the wheel, from 0 to 360.
fn wheel(c: Ink) -> f32 {
    let (low, top) = ends(c);
    if low == top {
        return 0.0;
    }
    let [r, g, b] = [16, 8, 0].map(|s| part(c, s) as f32 / 255.0);
    let d = (top - low) as f32 / 255.0;
    let h = 60.0 * if part(c, 16) == top { (g - b) / d } else if part(c, 8) == top { 2.0 + (b - r) / d } else { 4.0 + (r - g) / d };
    if h < 0.0 { h + 360.0 } else { h }
}

/// The same color in the light or in the shade?
pub fn kindred(c: Ink, of: Ink) -> bool {
    if off(c, of) < 36 {
        return true;
    }
    let apart = (light(c) - light(of)).abs();
    if dull(c) || dull(of) {
        return dull(c) && dull(of) && apart < 0.3;
    }
    let d = (wheel(c) - wheel(of)).abs();
    d.min(360.0 - d) < 24.0 && apart < 0.42
}

/// What was a shade of one color becomes the same shade of the other.
pub fn turned(c: Ink, of: Ink, to: Ink) -> Ink {
    let (a, b) = (light(c), light(of));
    if a > b { mix(to, WHITE, ((a - b) / (1.0 - b).max(0.12) * 0.9).min(0.85)) } else { mix(to, DEEP, ((b - a) / b.max(0.12) * 0.85).min(0.8)) }
}

/// Changes the colors of a shape that are of this family.
fn stain(s: &mut Shape, of: Ink, own: bool, to: &dyn Fn(Ink) -> Ink, blend: &dyn Fn(Ink, Ink, Ink) -> Ink) {
    if let Some(old) = s.fill.filter(|f| own || kindred(*f, of)) {
        let new = to(old);
        s.fill = Some(new);
        s.blend = s.blend.map(|b| blend(b, old, new));
    }
    let bare = own && s.fill.is_none();
    s.ink = s.ink.map(|i| if bare || kindred(i, of) { to(i) } else { i });
}

/// Is this piece made of the same thing, or does it only have a color like it? The door of a red house is brown, and stays brown.
fn is_part(l: &Sheet, g: &Group, s: usize, was: Ink) -> bool {
    let x = &l[s];
    let under = |o: &usize| x.id.as_ref().zip(l[*o].id.as_ref()).is_some_and(|(x, o)| x.strip_prefix(o.as_str()).is_some_and(|r| r.starts_with(' ')));
    g.own.contains(&s) || x.tone.is_some() || g.own.iter().any(under) || off(x.fill.unwrap_or(0), was) < 90
}

fn dye(l: &mut Sheet, g: &Group, w: &Want) {
    let to = w.ink.unwrap_or(0);
    // White stays white: the color of an eye is the one around the pupil.
    if words(&w.what).first().is_some_and(|x| stem(x) == "olho") && iris(l, g, to) {
        return;
    }
    let Some(big) = main_of(l, &g.own) else { return };
    let was = ink_of(&l[big]);
    for &s in &g.all {
        if s == big || l[s].text.is_none() && is_part(l, g, s, was) {
            stain(&mut l[s], was, s == big, &|c| turned(c, was, to), &turned);
        }
    }
}

fn iris(l: &mut Sheet, g: &Group, to: Ink) -> bool {
    let has = |s: &Shape, n: &str| names(s).iter().any(|x| x == n);
    let ring: Vec<usize> = g.all.iter().copied().filter(|s| has(&l[*s], "iris")).collect();
    for &s in &ring {
        (l[s].fill, l[s].blend) = (Some(to), None);
    }
    let mut put = !ring.is_empty();
    let dots: Vec<usize> = g.all.iter().copied().filter(|s| has(&l[*s], "pupila") || l[*s].on.is_some() && l[*s].fill.is_some_and(|f| light(f) < 0.2)).collect();
    for p in dots.into_iter().filter(|_| ring.is_empty()) {
        let m = l[p].middle();
        let Some(eye) = g.own.iter().copied().find(|e| *e != p && l[*e].inside(m)) else { continue };
        let (a, b) = (l[p].frame(), l[eye].frame());
        let k = (0.86 * (b.w / a.w.max(1.0)).min(b.h / a.h.max(1.0))).min(1.8);
        if k < 1.15 {
            continue;
        }
        let id = l[eye].id.clone();
        let mut i = l[p].copy(|q| (m.0 + (q.0 - m.0) * k, m.1 + (q.1 - m.1) * k));
        (i.fill, i.ink, i.blend, i.round, i.tone) = (Some(to), None, None, 0, None);
        (i.nick, i.id) = (Some("iris".to_owned()), Some(id.as_ref().map_or("iris".to_owned(), |e| format!("iris de {e}"))));
        i.on = id;
        let at = l.at(p).unwrap_or(0);
        l.insert(at, i);
        put = true;
    }
    put
}

fn tone(l: &mut Sheet, g: &Group, much: f32) {
    let Some(big) = main_of(l, &g.own) else { return };
    let (c, to) = (ink_of(&l[big]), if much > 0.0 { WHITE } else { DEEP });
    let more = |c: Ink| mix(c, to, much.abs());
    for &s in &g.all {
        if is_part(l, g, s, c) {
            stain(&mut l[s], c, false, &more, &|b, _, _| more(b));
        }
    }
}

// ---- doing it

/// What is in the way, for who looks for a free place: everything but the sky, the floor and the thing itself.
fn taken(l: &Sheet, g: Option<&Group>, sheet: Point) -> Vec<Frame> {
    let in_way = |s: &&usize| l[**s].of.is_none() && !l[**s].scene(sheet) && alone(&l[**s]) && g.is_none_or(|g| !g.all.contains(s));
    l.order.iter().filter(in_way).map(|s| l[*s].frame()).collect()
}

fn crowd(l: &[Frame], b: &Frame) -> f64 {
    let area = |f: Frame| f64::from(f.w) * f64::from(f.h);
    l.iter().map(|r| area(r.cut(b))).sum::<f64>() / area(*b).max(1.0)
}

fn free(l: &[Frame], b: &Frame, field: &Frame, high: f32, low: f32) -> Point {
    let (mut best, mut least) = ((field.x, high), f64::MAX);
    for j in 0..5 {
        for i in 0..13 {
            let r = Frame { x: field.x + field.w * 0.03 + (field.w * 0.94 - b.w) * i as f32 / 12.0, y: high + (low - high) * j as f32 / 4.0, w: b.w, h: b.h };
            let c = crowd(l, &r) * 10.0 + f64::from((j - 1_i32).abs()) * 0.02 + if i == 6 { 0.03 } else { 0.0 };
            if c < least - 1e-6 {
                (least, best) = (c, (r.x, r.y));
            }
        }
    }
    best
}

/// Where the feet of the other things are.
fn ground(l: &Sheet, g: Option<&Group>, sheet: Point, part: &Frame) -> f32 {
    let feet = l.order.iter().filter(|s| l[**s].of.is_none() && alone(&l[**s]) && !l[**s].scene(sheet) && !in_air(&l[**s]) && g.is_none_or(|g| !g.all.contains(s)));
    feet.map(|s| l[*s].frame().bottom()).reduce(f32::max).map_or(part.bottom() - part.h * 0.06, |low| low.min(part.bottom() - 2.0))
}

/// Inside of the room there is.
fn kept_in(field: &Frame, b: &Frame, at: Point) -> Point {
    ((field.right() - b.w - 1.0).min(at.0).max(field.x + 1.0), (field.bottom() - b.h - 1.0).min(at.1).max(field.y + 1.0))
}

/// Where the thing goes: the new corner of its box. None when the place said is a thing that is not there.
fn aim(l: &Sheet, g: &Group, w: &Want, host: Option<&Group>, p: &Place) -> Option<Point> {
    let (b, field, part, air) = (g.frame(l), &p.field, &p.area, floats(&w.what));
    let (mut x, mut y, gx, gy) = (b.x, b.y, field.w * 0.03, field.h * 0.04);
    let (stands, much, place) = (g.stands(l), w.much, w.place);
    let mid = b.x + b.w / 2.0;
    if let Some(host) = host {
        let h = host.frame(l);
        let (center, by) = (h.x + h.w / 2.0 - b.w / 2.0, (field.w * 0.012).max(h.w * 0.06));
        let foot = if stands { h.bottom() - b.h } else { h.y + h.h / 2.0 - b.h / 2.0 };
        let (left, right, need) = (h.x - field.x, field.right() - h.right(), b.w + by);
        let after = mid > h.x + h.w / 2.0;
        x = center;
        match place.unwrap_or("em") {
            to @ ("lado" | "direita de" | "esquerda de") => {
                let r = to == "direita de" || to == "lado" && (right >= need && (after || left < need) || right >= left && left < need);
                (x, y) = (if r { h.right() + by } else { h.x - by - b.w }, foot);
            }
            "sobre" => y = h.y - b.h + if air { -gy } else { b.h.min(h.h) * 0.06 },
            "sob" => y = h.bottom() + if air { gy } else { 0.0 },
            "atras" => (x, y) = (center + if right > left { 0.4 } else { -0.4 } * h.w, foot - h.h * 0.04),
            "frente" => y = h.bottom() - b.h * 0.82,
            "longe" => x = b.x + if after { 1.0 } else { -1.0 } * part.w * 0.25 * much,
            _ => y = h.y + h.h / 2.0 - b.h / 2.0,
        }
        return Some(kept_in(field, &b, (x, y)));
    }
    let ground = ground(l, Some(g), p.sheet, part);
    match place? {
        "direita" => x += part.w * 0.2 * much,
        "esquerda" => x -= part.w * 0.2 * much,
        "cima" => y -= part.h * 0.18 * much,
        "baixo" => y += part.h * 0.18 * much,
        "meio" => {
            x = field.x + field.w / 2.0 - b.w / 2.0;
            if !stands {
                y = field.y + field.h / 2.0 - b.h / 2.0;
            }
        }
        "alto" => y = field.y + gy,
        "chao" => y = ground - b.h,
        "ceu" => (x, y) = free(&taken(l, Some(g), p.sheet), &b, field, field.y + gy, field.y + field.h * 0.22),
        to if to.starts_with("canto") => {
            let low = to.contains("baixo") || !to.contains("cima") && !air && b.y + b.h / 2.0 > field.y + field.h * 0.5;
            let edge = if low { field.bottom() - gy - b.h } else { field.y + gy };
            let right = to.contains("direito") || !to.contains("esquerdo") && {
                let t = taken(l, Some(g), p.sheet);
                let at = |x: f32| crowd(&t, &Frame { x, y: edge, w: b.w, h: b.h });
                at(field.right() - gx - b.w) <= at(field.x + gx)
            };
            x = if right { field.right() - gx - b.w } else { field.x + gx };
            y = if low && stands { ground.max(field.bottom() - gy) - b.h } else { edge };
        }
        _ => return None,
    }
    Some(kept_in(field, &b, (x, y)))
}

/// In front of the other thing, or behind it.
fn stack(l: &mut Sheet, g: &Group, host: &[usize], behind: bool) {
    let mine: Vec<usize> = l.order.iter().copied().filter(|s| g.all.contains(s)).collect();
    l.order.retain(|s| !mine.contains(s));
    let at = host.iter().filter_map(|s| l.at(*s));
    let at = if behind { at.min().unwrap_or(l.order.len()) } else { at.max().map_or(0, |i| i + 1) };
    l.order.splice(at..at, mine);
}

/// Nothing stays over letters, eyes or a mouth. Only these may move.
fn lift(l: &mut Sheet, only: &[usize], p: &Place, asked: &str) {
    let ids = l.order.clone();
    let mut shapes: Vec<Shape> = ids.iter().map(|s| std::mem::take(&mut l[*s])).collect();
    let these: Vec<usize> = (0..ids.len()).filter(|i| only.contains(&ids[*i])).collect();
    let (order, _) = veil::lifted(&mut shapes, p.sheet, p.field, Some(&these), &format!("{} {asked}", p.asked));
    ids.iter().zip(shapes).for_each(|(s, shape)| l[*s] = shape);
    l.order = order.into_iter().map(|i| ids[i]).collect();
}

fn moved(l: &mut Sheet, g: &Group, w: &Want, host: Option<&Group>, p: &Place) -> Said<()> {
    let to = aim(l, g, w, host, p).ok_or(WHERE)?;
    let b = g.frame(l);
    let (dx, dy, place) = (to.0 - b.x, to.1 - b.y, w.place.unwrap_or(""));
    if dx.abs() + dy.abs() < p.sheet.0 * 0.004 && (host.is_none() || place != "atras" && place != "frente") {
        return Err("Isso já está nesse canto do desenho, então não mexi em nada.".to_owned());
    }
    g.carry(l, dx, dy);
    for &s in &g.own {
        if l.find(l[s].on.as_deref()).is_some_and(|on| !g.all.contains(&on)) {
            l[s].on = None;
        }
    }
    if let Some(host) = host.filter(|_| place != "longe") {
        stack(l, g, &host.all, place == "atras");
        if let Some(id) = main_of(l, &host.own).and_then(|m| l[m].id.clone()).filter(|_| place == "em" || place == "sobre") {
            for &s in g.own.iter() {
                l[s].on.get_or_insert_with(|| id.clone());
            }
        }
    }
    lift(l, &g.all, p, &format!("{place} {}", w.on.as_deref().unwrap_or("")));
    Ok(())
}

fn sized(l: &mut Sheet, g: &Group, k: f32, field: &Frame) -> Said<()> {
    let b = g.frame(l);
    let k = if k > 1.0 { k.min((field.w * 0.98 / b.w).min(field.h * 0.98 / b.h)) } else { k };
    if if k > 1.0 { k < 1.04 } else { b.w.max(b.h) * k < 8.0 } {
        return Err("Isso já está no maior ou no menor tamanho que cabe na folha, então não mexi em nada.".to_owned());
    }
    let mut at = b.middle();
    if let Some(on) = l.find(l[g.own[0]].on.as_deref()).filter(|on| !g.all.contains(on)) {
        let m = l[on].middle();
        if !l[on].frame().has(at) {
            at = (b.right().min(m.0).max(b.x), b.bottom().min(m.1).max(b.y));
        }
    } else if g.stands(l) {
        at.1 = b.bottom();
    }
    grow(l, &g.all, at, k);
    let n = g.frame(l);
    let back = |from: f32, to: f32, low: f32, top: f32| if from < low { low + 1.0 - from } else { (top - 1.0 - to).min(0.0).max(low + 1.0 - from) };
    let (mx, my) = (back(n.x, n.right(), field.x, field.right()), back(n.y, n.bottom(), field.y, field.bottom()));
    if mx != 0.0 || my != 0.0 {
        g.carry(l, mx, my);
    }
    Ok(())
}

fn grow(l: &mut Sheet, all: &[usize], at: Point, k: f32) {
    for &s in all {
        l[s].bend(|p| (at.0 + (p.0 - at.0) * k, at.1 + (p.1 - at.1) * k));
        if l[s].ink.is_some() {
            l[s].width = (l[s].width * k).max(3.0);
        }
    }
}

/// The new thing alone, as it would be drawn on a sheet of its own: this is what an AI does, and nothing else.
fn newly(named: &str, l: &Sheet, p: &Place, near: Option<Ink>) -> Said<Vec<Shape>> {
    let first = l.order.first().map(|s| &l[*s]);
    let (way, s) = (first.and_then(|f| f.way.clone()), p.s);
    let said = if s.small() {
        let pieces = collage::think(named, s).map_err(|e| e.0)?;
        pieces.map_or(String::new(), |l| collage::svg(&l, None))
    } else {
        let what = if p.what.is_empty() { String::new() } else { format!(" ({})", p.what) };
        let near = near.map_or(String::new(), |c| format!(", encostado em uma parte de cor #{c:06X}: a cor dele tem que se destacar"));
        let wrong = p.wrong.map_or(String::new(), |w| format!("\nA vez anterior não ficou boa: {w}"));
        let text = format!("Desenhe só isto, sozinho no meio da folha, visto de frente: {named}\nEle vai entrar em um desenho que já existe{what}{near}. Sem fundo, sem chão, sem sombra no chão e sem nada mais em volta.{wrong}");
        s.ask(&SYSTEM.replace(" De 30 a 60 formas,", " De 3 a 24 formas,"), &text, None, 4000).map_err(|e| e.0)?
    };
    let (mut new, z) = svg::drawn(&said, named, &mut Vec::new(), &|n| s.face(n));
    new.retain(|s| !s.scene(z) && s.of.is_none());
    if s.stopped() {
        return Err(String::new());
    }
    if new.is_empty() {
        return Err("Não consegui desenhar isso. Não mexi em nada.".to_owned());
    }
    let head = thing(&plain(named));
    let lit = first.map(|f| f.light);
    for i in 0..new.len() {
        let old = new[i].id.clone();
        let id = old.as_ref().map(|o| if *o == head || o.starts_with(&format!("{head} ")) { o.clone() } else { format!("{head} {o}") });
        for x in new.iter_mut().filter(|_| old.is_some()) {
            for on in [&mut x.on, &mut x.back] {
                if *on == old {
                    on.clone_from(&id);
                }
            }
        }
        let s = &mut new[i];
        s.nick = if s.nick.is_none() || s.nick == old { id.clone() } else { s.nick.as_ref().map(|n| format!("{head} {n}")) };
        (s.id, s.tag, s.casts) = (id, 0, false);
        s.way.clone_from(&way);
        s.light = lit.unwrap_or(s.light);
    }
    let l = Sheet::from(new);
    let main = main_of(&l, &l.order).filter(|_| l.all.iter().all(|s| s.id.is_none()));
    let mut new = l.all;
    if let Some(m) = main {
        (new[m].id, new[m].nick) = (Some(head.clone()), Some(head));
    }
    if way.is_some() {
        flair::dress(&mut new, z);
    }
    Ok(new)
}

fn added(l: &mut Sheet, w: &Want, p: &Place) -> Said<()> {
    let old = l.order.clone();
    let on = w.on.as_deref();
    let mut host = match on {
        Some(on) => find(l, p, w, if on == "ele" { "desenho" } else { on }, true)?.into_iter().next(),
        None => None,
    };
    let (fixed, inside) = (w.place, matches!(w.place, None | Some("em")));
    let mut told = None;
    if inside || fixed == Some("sobre") || host.is_some() {
        let near = on.filter(|o| *o != "ele").map_or(String::new(), |o| format!(", em {o}"));
        let wrong = p.wrong.map_or(String::new(), |w| format!("\nDa outra vez ficou ruim: {w}"));
        let text = format!("O desenho é: {}\nA coisa nova: {}{near}{wrong}\n\nAs peças (número | nome | cor | onde | largura x altura, em % da folha):\n{}", p.what, w.named, table(l, p.sheet));
        told = p.s.ask(SPOT, &text, Some(p.seen), 60).ok().and_then(|a| spot(&a, l.order.len()));
    }
    if p.s.stopped() {
        return Err(String::new());
    }
    let (at, mut side, wide) = told.map_or((None, None, 0.0), |(n, side, wide)| (n, Some(side), wide));
    if let Some(s) = at.map(|n| l.order[n - 1]).filter(|_| inside) {
        if host.as_ref().is_none_or(|h| h.all.contains(&s)) {
            host = Some(Group::of(&[s]));
        } else {
            side = Some("cima".to_owned());
        }
    }
    let main = host.as_ref().and_then(|h| main_of(l, &h.own));
    p.s.says("Desenhando a parte nova");
    let named = if w.many > 1 && w.named.ends_with('s') { format!("{} (só um exemplar)", w.named) } else { w.named.clone() };
    let new = newly(&named, l, p, main.and_then(|m| l[m].fill))?;
    let made: Vec<usize> = new.into_iter().map(|s| l.new_one(s)).collect();
    let (g, field, air, loose) = (Group::of(&made), &p.field, floats(&w.what), side.as_deref() == Some("solta"));
    // As large as it was said to be, or as things like it are.
    let b = g.frame(l);
    let to = match &host {
        Some(h) => h.frame(l).w * if wide > 0.0 && !loose { wide } else if matches!(fixed, Some("lado" | "atras" | "frente")) { 0.5 } else { 0.6 },
        None => p.area.w * if wide > 0.0 && loose { wide } else if air { 0.16 } else { 0.2 },
    };
    let k = (to / b.w).min((field.h * 0.7 / b.h).min(field.w * 0.8 / b.w)).max(12.0 / b.w.max(b.h));
    grow(l, &made, (b.x, b.y), k);
    let b = g.frame(l);
    let (sky, floor) = ((field.y + field.h * 0.04, field.y + field.h * 0.24), ground(l, None, p.sheet, &p.area) - b.h);
    let rests = host.is_some() && inside;
    let at = if let Some(h) = host.as_ref().filter(|_| inside).map(|h| h.frame(l)) {
        let m = main.map_or(h.middle(), |m| l[m].middle());
        let (over, aside) = (b.h.min(h.h) * 0.16, b.w.min(h.w) * 0.12);
        match side.as_deref().unwrap_or("cima") {
            "cima" | "solta" => (m.0 - b.w / 2.0, h.y - b.h + over),
            "baixo" => (m.0 - b.w / 2.0, h.bottom() - over),
            "esquerda" => (h.x - b.w + aside, m.1 - b.h / 2.0),
            "direita" => (h.right() - aside, m.1 - b.h / 2.0),
            _ => (m.0 - b.w / 2.0, m.1 - b.h / 2.0),
        }
    } else if fixed.is_some() {
        aim(l, &g, w, host.as_ref(), p).ok_or(WHERE)?
    } else {
        let (high, low) = if air { sky } else { (floor, floor) };
        free(&taken(l, None, p.sheet), &b, field, high, low)
    };
    let at = kept_in(field, &b, at);
    g.carry(l, at.0 - b.x, at.1 - b.y);
    if !rests && !air && !matches!(fixed, Some("sobre" | "ceu" | "alto" | "em")) {
        if let Some(m) = main_of(l, &made) {
            l[m].casts = true;
        }
    }
    // A name that is already there would take the new piece along with the old one.
    if made.iter().any(|s| l[*s].id.is_some() && l.order.iter().any(|x| l[*x].id == l[*s].id)) {
        let root = format!(" novo {}", l.order.len());
        for &s in &made {
            let s = &mut l[s];
            [&mut s.id, &mut s.on, &mut s.back].into_iter().flatten().for_each(|n| n.push_str(&root));
        }
    }
    if let Some(id) = main.and_then(|m| l[m].id.clone()).filter(|_| rests || matches!(fixed, Some("sobre" | "em"))) {
        for &s in &made {
            l[s].on.get_or_insert_with(|| id.clone());
        }
    }
    l.order.extend(&made);
    if let Some(h) = &host {
        let behind = fixed == Some("atras");
        let all = if behind {
            h.all.clone()
        } else {
            let kin: HashSet<usize> = h.own.iter().flat_map(|o| l.kin(*o)).collect();
            l.order.iter().copied().filter(|s| kin.contains(s) && !made.contains(s)).collect()
        };
        stack(l, &g, &all, behind);
    }
    for n in 2..=w.many {
        let mut copy: Vec<Shape> = made.iter().map(|s| l[*s].clone()).collect();
        let ids: Vec<Option<String>> = copy.iter().map(|s| s.id.clone()).collect();
        for s in &mut copy {
            if let Some(id) = &mut s.id {
                id.push_str(&format!(" {n}"));
            }
            if s.on.is_some() && ids.contains(&s.on) {
                s.on = s.on.as_ref().map(|o| format!("{o} {n}"));
            }
        }
        let copy: Vec<usize> = copy.into_iter().map(|s| l.new_one(s)).collect();
        let c = Group::of(&copy);
        let d = c.frame(l);
        let (high, low) = if air { sky } else { (d.y, d.y) };
        let at = free(&taken(l, Some(&c), p.sheet), &d, field, high, low);
        c.carry(l, at.0 - d.x, at.1 - d.y);
        l.order.extend(copy);
    }
    let new: Vec<usize> = l.order.iter().copied().filter(|s| !old.contains(s)).collect();
    lift(l, &new, p, &format!("{} {} {}", w.named, fixed.unwrap_or(""), on.unwrap_or("")));
    Ok(())
}

/// Where a thing and all that is on it are, for its shadow to be made again only when that changed.
fn trace(l: &Sheet, s: usize) -> Vec<i64> {
    l.kin(s).iter().map(|k| l[*k].frame()).flat_map(|r| [r.x, r.y, r.w, r.h]).map(|v| f64::from(v).round() as i64).collect()
}

fn swap(s: &mut Shape, from: Ink, to: Ink) -> bool {
    let (mut hit, same) = (false, called(from));
    if let Some(a) = s.fill.filter(|f| kindred(*f, from) || called(*f) == same) {
        let new = turned(a, from, to);
        s.fill = Some(new);
        s.blend = s.blend.map(|b| turned(b, a, new));
        hit = true;
    }
    if let Some(i) = s.ink.filter(|i| kindred(*i, from)) {
        s.ink = Some(turned(i, from, to));
        hit = true;
    }
    hit
}

/// The same drawing with what was asked.
fn done(f: &Leaf, wants: &[Want], p: &Place) -> Said<Leaf> {
    let mut l = Sheet::from(f.shapes.clone());
    let was: HashMap<String, Vec<i64>> = l.order.iter().filter(|s| l[**s].casts).filter_map(|s| Some((l[*s].id.clone()?, trace(&l, *s)))).collect();
    let bare = f.shapes.iter().any(|x| x.casts && x.id.is_none());
    for w in wants {
        if w.kind == Do::Swap {
            let (from, to) = (w.from.unwrap_or(0), w.ink.unwrap_or(0));
            let hits = l.order.clone().into_iter().filter(|s| swap(&mut l[*s], from, to)).count();
            if hits == 0 {
                return Err(NO_COLOR.to_owned());
            }
            continue;
        }
        if w.kind == Do::Put {
            added(&mut l, w, p)?;
            continue;
        }
        let g = match find(&l, p, w, &w.what, false) {
            Ok(g) => g,
            // It is not there: it is a new one.
            Err(_) if w.kind == Do::Move && w.on.is_some() => {
                added(&mut l, &Want { kind: Do::Put, ..w.clone() }, p)?;
                continue;
            }
            Err(why) => return Err(why),
        };
        let mut host = None;
        if let Some(on) = &w.on {
            let mut h = find(&l, p, w, on, true)?.swap_remove(0);
            if h.own.iter().any(|s| g[0].own.contains(s)) {
                return Err(WHERE.to_owned());
            }
            h.all.retain(|s| !g[0].all.contains(s));
            host = Some(h);
        }
        for x in &g {
            if p.s.stopped() {
                return Err(String::new());
            }
            match w.kind {
                Do::Dye => dye(&mut l, x, w),
                Do::Tone => tone(&mut l, x, w.much),
                Do::Out => {
                    let ids: Vec<String> = x.all.iter().filter_map(|s| l[*s].id.clone()).collect();
                    let all = &l.all;
                    l.order.retain(|s| !x.all.contains(s) && !all[*s].of.as_ref().is_some_and(|o| ids.contains(o)));
                }
                Do::Size => sized(&mut l, x, w.much, &p.field)?,
                _ => moved(&mut l, x, w, host.as_ref(), p)?,
            }
        }
        if l.order.is_empty() {
            return Err("Isso é o desenho inteiro. Se quer a folha em branco, peça uma folha nova.".to_owned());
        }
    }
    let cast: Vec<usize> = l.order.iter().copied().filter(|s| l[*s].casts && l[*s].id.as_ref().map_or(!bare, |id| was.get(id) != Some(&trace(&l, *s)))).collect();
    for &s in &cast {
        let n = l.order.len();
        let id = l[s].id.get_or_insert_with(|| format!("peca {n}")).clone();
        l.remove(|x| x.of.as_ref() == Some(&id));
    }
    if !cast.is_empty() {
        anatomy::cast(&mut l, f.sheet, Some(&cast));
        match l.order.first().and_then(|s| l[*s].way.clone()).as_deref() {
            Some("lapis") => l.which(|s| s.of.is_some()).into_iter().for_each(|s| l[s].fill = l[s].fill.map(gray)),
            Some("colorir") => l.remove(|s| s.of.is_some()),
            _ => {}
        }
    }
    Ok(Leaf { shapes: l.list(), ..f.clone() })
}

/// The same drawing with what was asked, when all of it was understood. `seen`: the sheet it is on, for who has to look at it.
pub fn remade(f: &Leaf, request: &str, seen: &Dots, s: &dyn Studio) -> Option<Said<Leaf>> {
    let field = f.field(seen.wide, seen.high);
    Some(done(f, &read(request)?, &Place { sheet: f.sheet, what: &f.what, area: f.area, field, seen, asked: request, wrong: None, s }))
}

// ---- from one version to the other, dot by dot

/// Each dot is the nearest one of the other size: no color that was not there.
fn nearest(p: &Dots, wide: usize, high: usize) -> Dots {
    if (p.wide, p.high) == (wide, high) {
        return p.clone();
    }
    let of = |v: usize, from: usize, to: usize| (((v as f64 + 0.5) * from as f64 / to as f64) as usize).min(from - 1);
    let rgb = (0..wide * high).map(|i| p.rgb[of(i / wide, p.high, high) * p.wide + of(i % wide, p.wide, wide)]).collect();
    Dots { wide, high, rgb }
}

/// How much smaller a sheet has to be for what changes to fit in what a brush paints.
fn fits(r: [usize; 4]) -> f32 {
    ((SIDE as f32 - 24.0) / (r[2] - r[0]).max(r[3] - r[1]) as f32).min(1.0)
}

fn less(w: usize, h: usize, k: f32) -> (usize, usize) {
    (((w as f32 * k) as usize).max(16), ((h as f32 * k) as usize).max(16))
}

/// Is what is on the sheet only what I drew? A scribble of the person in the middle of a color says no, and then it is never painted
/// over. The borders of the pieces do not count: no brush is exact there.
fn pure(seen: &Dots, drawn: &Dots) -> bool {
    let (w, h) = (seen.wide, seen.high);
    let mut odd = 0;
    for y in 4..h.saturating_sub(4) {
        for x in 4..w.saturating_sub(4) {
            let c = drawn.rgb[y * w + x];
            let flat = || (0..5).all(|j| (0..5).all(|i| off(drawn.rgb[(y + 2 * j - 4) * w + x + 2 * i - 4], c) < 20));
            odd += i32::from(off(seen.rgb[y * w + x], c) >= 70 && flat());
        }
    }
    f64::from(odd) < (w * h) as f64 * 0.00025
}

/// When most of a scene changes, the difference is a rag with a thousand ends, and all of it again takes fewer lines: the shorter one is
/// painted. Only over what is mine from end to end.
fn whole(f: &Leaf, n: &Leaf, (w, h): (usize, usize), t: &Touch) -> Option<Touch> {
    if !f.scene(&f.shapes) {
        return None;
    }
    let near = |v: f32, most: usize| (f64::from(v).round_ties_even() as usize).min(most);
    let (x, y) = (near(f.part.x * w as f32, w), near(f.part.y * h as f32, h));
    let (wide, high) = (near(f.part.w * w as f32, w - x), near(f.part.h * h as f32, h - y));
    if wide < 60 || high < 60 || ((t.picture.wide * t.picture.high) as f64) < 0.3 * (wide * high) as f64 {
        return None;
    }
    let (picture, of) = clean(&n.shapes, n.sheet, WHITE, SIDE as f32);
    // It does not sit in the same place any more.
    if (of.x - f.area.x).abs() + (of.y - f.area.y).abs() + (of.right() - f.area.right()).abs() + (of.bottom() - f.area.bottom()).abs() > n.sheet.0 * 0.01 {
        return None;
    }
    let (less, much) = (plan(&picture, None, true)?, plan(&t.picture, t.key, false)?);
    // And not much worse where there is no bucket.
    let shorter = less.count() as f64 * 1.1 < much.count() as f64 && (less.full() as f64) < much.full() as f64 * 1.4;
    shorter.then_some(Touch { picture, at: f.part, key: None })
}

/// The color that is really on the sheet for each one of the drawing: the brush had fewer of them, and what is uncovered has to be the
/// same as what is around it.
fn real(drawn: &Dots, seen: &Dots) -> HashMap<Ink, Ink> {
    let (a, w) = (&drawn.rgb, drawn.wide);
    let mut by: HashMap<Ink, Vec<(Ink, usize)>> = HashMap::new();
    for y in 1..drawn.high.saturating_sub(1) {
        for i in y * w + 1..y * w + w - 1 {
            let c = a[i];
            if a[i - 1] != c || a[i + 1] != c || a[i - w] != c || a[i + w] != c {
                continue;
            }
            let l = by.entry(c).or_default();
            let few = l.len() < 4096;
            match l.iter_mut().find(|(d, _)| *d == seen.rgb[i]) {
                Some((_, n)) => *n += 1,
                // A photo of a sheet has no end of colors: the ones that come late are few.
                None if few => l.push((seen.rgb[i], 1)),
                None => {}
            }
        }
    }
    let most = |(c, l): (Ink, Vec<(Ink, usize)>)| {
        let all: usize = l.iter().map(|x| x.1).sum();
        let (ink, best) = l.iter().fold((c, 0), |b, x| if x.1 > b.1 { *x } else { b });
        (all >= 12 && best as f64 > all as f64 * 0.4 && off(ink, c) < 110).then_some((c, ink))
    };
    by.into_iter().filter_map(most).collect()
}

/// The drawing as it was and as it is going to be, and the difference in the colors that are really on the sheet. None: nothing changes.
/// `brush`: it is painted by hand, line by line, and has to fit in what a hand has the patience for. `back`: it goes to how it was
/// before. Only then may all of it be painted again: a change of one piece never touches a dot away from it.
pub fn between(f: &Leaf, n: &Leaf, under: &Dots, brush: bool, back: bool) -> Option<Touch> {
    let (mut w, mut h) = (under.wide, under.high);
    let draw = |w: usize, h: usize| (f.draw(&f.shapes, w, h, WHITE), n.draw(&n.shapes, w, h, WHITE));
    let (mut a, mut b) = draw(w, h);
    let k = fits(differs(&a, &b, 1).1?);
    if brush && k < 1.0 {
        (w, h) = less(w, h, k);
        (a, b) = draw(w, h);
    }
    let u = nearest(under, w, h);
    let real = real(&a, &u);
    for c in a.rgb.iter_mut().chain(&mut b.rgb) {
        *c = real.get(c).copied().unwrap_or(*c);
    }
    let mine = pure(&u, &a);
    let grow = ((2.3 * f64::from(f.part.w) * w as f64 / SIDE as f64).ceil() as usize).max(2);
    let near = differs(&a, &b, 1).0;
    let mut gone: Vec<Ink> = Vec::new();
    for (c, _) in a.rgb.iter().zip(&near).filter(|(_, n)| **n) {
        if gone.len() < 40 && !gone.contains(c) {
            gone.push(*c);
        }
    }
    let near = wider(near, w, grow + 2);
    // A brush goes a little out of its place: what is left of the old piece around it goes too.
    for i in (0..near.len()).filter(|i| near[*i]) {
        if a.rgb[i] == b.rgb[i] && off(u.rgb[i], b.rgb[i]) > 60 && gone.iter().any(|c| off(*c, u.rgb[i]) < 30) {
            a.rgb[i] = b.rgb[i] ^ 0x80_8080;
        }
    }
    let t = only(&a, &b, 1, grow)?;
    let entire = if brush && back && mine { whole(f, n, (w, h), &t) } else { None };
    Some(entire.unwrap_or(t))
}

// ---- a drawing that somebody else made

/// The areas of one color of a picture, as pieces with a number and no name.
struct Map {
    w: usize,
    h: usize,
    at: Vec<usize>,
    inks: Vec<Ink>,
    leaf: Leaf,
    paper: usize,
}

fn regions(b: &Dots) -> Map {
    let k = (360.0 / b.wide.max(b.high) as f64).min(1.0);
    let (w, h) = (((b.wide as f64 * k) as usize).max(8), ((b.high as f64 * k) as usize).max(8));
    let small = b.centered(w, h);
    let (p, n) = (&small.rgb, w * h);
    let mut many: HashMap<Ink, usize> = HashMap::new();
    p.iter().for_each(|c| *many.entry(c & 0xF8_F8F8).or_default() += 1);
    let mut top: Vec<(Ink, usize)> = many.into_iter().collect();
    top.sort_by(|x, y| y.1.cmp(&x.1).then(x.0.cmp(&y.0)));
    let mut inks: Vec<Ink> = Vec::new();
    for (c, _) in top.iter().take_while(|(_, m)| *m as f64 >= n as f64 * 0.0004) {
        if inks.len() < 24 && inks.iter().all(|d| off(*c, *d) >= 42) {
            inks.push(c | 0x04_0404);
        }
    }
    if inks.is_empty() {
        inks.push(top[0].0);
    }
    let nearest = |c: Ink| (1..inks.len()).fold(0, |v, j| if off(c, inks[j]) < off(c, inks[v]) { j } else { v });
    let ink: Vec<usize> = p.iter().map(|c| nearest(*c)).collect();
    // The soft edge between two colors is not a third thing.
    let mut clear = ink.clone();
    for i in 0..n {
        let (x, y) = (i % w, i / w);
        let sides = [(x >= 2 && x + 2 < w).then(|| (i - 2, i + 2)), (y >= 2 && y + 2 < h).then(|| (i - 2 * w, i + 2 * w))];
        for (a, z) in sides.into_iter().flatten().filter(|(a, z)| ink[i] != ink[*a] && ink[i] != ink[*z]) {
            let (wide, one, two) = (off(p[a], p[z]), off(p[i], p[a]), off(p[i], p[z]));
            if wide > 60 && f64::from(one + two) < f64::from(wide) * 1.12 + 6.0 {
                clear[i] = if one < two { ink[a] } else { ink[z] };
                break;
            }
        }
    }
    let (mut at, mut been, mut tint, mut edge) = (vec![usize::MAX; n], vec![false; n], Vec::new(), VecDeque::new());
    for s in 0..n {
        if been[s] {
            continue;
        }
        let (mut all, mut j) = (vec![s], 0);
        been[s] = true;
        while j < all.len() {
            for q in beside(all[j], w, n).filter(|q| clear[*q] == clear[s]) {
                if !been[q] {
                    been[q] = true;
                    all.push(q);
                }
            }
            j += 1;
        }
        if all.len() >= (n / 2500).max(10) {
            all.iter().for_each(|i| at[*i] = tint.len());
            edge.extend(all);
            tint.push(clear[s]);
        }
    }
    // A dot on the edge of two belongs to the nearest one.
    while let Some(i) = edge.pop_front() {
        for q in beside(i, w, n) {
            if at[q] == usize::MAX {
                at[q] = at[i];
                edge.push_back(q);
            }
        }
    }
    if tint.is_empty() {
        tint.push(0);
        at.fill(0);
    }
    let (mut rim, mut box_) = (vec![0_usize; tint.len()], vec![[w, h, 0, 0]; tint.len()]);
    for (i, r) in at.iter().enumerate() {
        let (x, y, b) = (i % w, i / w, box_[*r]);
        rim[*r] += usize::from(x == 0 || y == 0 || x == w - 1 || y == h - 1);
        box_[*r] = [b[0].min(x), b[1].min(y), b[2].max(x + 1), b[3].max(y + 1)];
    }
    let paper = (1..rim.len()).fold(0, |p, i| if rim[i] > rim[p] { i } else { p });
    let z = (1000.0, 1000.0 * b.high as f32 / b.wide as f32);
    let (kx, ky) = (z.0 / w as f32, z.1 / h as f32);
    let piece = |(i, b): (usize, &[usize; 4])| {
        let (l, t, r, d) = (b[0] as f32 * kx, b[1] as f32 * ky, b[2] as f32 * kx, b[3] as f32 * ky);
        Shape { lines: vec![vec![(l, t), (r, t), (r, d), (l, d)]], closed: vec![true], fill: Some(inks[tint[i]]), free: true, tag: i + 1, on: Some(format!("-{i}")), ..Shape::default() }
    };
    let shapes = box_.iter().enumerate().map(piece).collect();
    Map { w, h, at, inks: tint.iter().map(|t| inks[*t]).collect(), leaf: Leaf::new("", shapes, z, Frame { x: 0.0, y: 0.0, w: z.0, h: z.1 }), paper }
}

impl Map {
    /// The picture with the number of each area on it, for who has to say which ones are the thing.
    fn numbered(&self, b: &Dots) -> Dots {
        let mut o = b.sized(1000, (1000 * b.high / b.wide).max(8));
        let mut sums = vec![(0, 0, 0); self.inks.len()];
        for (i, r) in self.at.iter().enumerate() {
            let s = &mut sums[*r];
            *s = (s.0 + i % self.w, s.1 + i / self.w, s.2 + 1);
        }
        let mut near = vec![(usize::MAX, 0); sums.len()];
        for (i, r) in self.at.iter().enumerate() {
            let (x, y, n) = sums[*r];
            let d = (i % self.w).abs_diff(x / n).pow(2) + (i / self.w).abs_diff(y / n).pow(2);
            near[*r] = near[*r].min((d, i));
        }
        for (n, (_, i)) in near.iter().enumerate().filter(|(_, (d, _))| *d < usize::MAX) {
            let (w, h) = room(n + 1, 2);
            let (x, y) = (i % self.w * o.wide / self.w, i / self.w * o.high / self.h);
            artist::number(&mut o, n + 1, (x.saturating_sub(w / 2), y.saturating_sub(h / 2)), 2, 0, Some(WHITE));
        }
        o
    }

    /// Every dot of the picture with the number of its area; on an edge, the area whose color it has.
    fn spread(&self, p: &Dots) -> Vec<usize> {
        let one = |i: usize| {
            let (mx, my) = ((i % p.wide * self.w / p.wide).min(self.w - 1), (i / p.wide * self.h / p.high).min(self.h - 1));
            let mut best = self.at[my * self.w + mx];
            let mut least = off(p.rgb[i], self.inks[best]);
            if least > 40 {
                for (j, k) in (-2_i32..3).flat_map(|j| (-2_i32..3).map(move |k| (j, k))) {
                    let (Some(u), Some(v)) = (mx.checked_add_signed(k as isize).filter(|u| *u < self.w), my.checked_add_signed(j as isize).filter(|v| *v < self.h)) else { continue };
                    let r = self.at[v * self.w + u];
                    let d = off(p.rgb[i], self.inks[r]) + 6 * (j.abs() + k.abs());
                    if r != best && d < least {
                        (least, best) = (d, r);
                    }
                }
            }
            best
        };
        (0..p.rgb.len()).map(one).collect()
    }

    /// What is behind a thing that goes away: the color of the nearest area that stays.
    fn mend(&self, p: &mut Dots, of: &mut [usize], hole: &[bool]) {
        let (w, n) = (p.wide, hole.len());
        let wide = wider(hole.to_vec(), w, 2);
        let (mut next, mut ink, mut has) = (VecDeque::new(), vec![0; n], vec![false; n]);
        for i in (0..n).filter(|i| !wide[*i]) {
            has[i] = true;
            if beside(i, w, n).any(|q| wide[q]) {
                let own = self.inks[of[i]];
                ink[i] = if off(p.rgb[i], own) < 60 { p.rgb[i] } else { own };
                next.push_back(i);
            }
        }
        if next.is_empty() {
            p.rgb.fill(self.inks[self.paper]);
        }
        while let Some(i) = next.pop_front() {
            for j in beside(i, w, n) {
                if !has[j] {
                    (has[j], ink[j], p.rgb[j], of[j]) = (true, ink[i], ink[i], of[i]);
                    next.push_back(j);
                }
            }
        }
    }
}

fn outside(wants: &[Want], under: &Dots, asked: &str, brush: bool, s: &dyn Studio) -> Said<Option<Touch>> {
    let mut m = regions(under);
    if m.inks.len() < 2 && !wants.iter().any(|w| w.kind == Do::Put) {
        return Err("Não achei nada separado para mexer nesse desenho. Não mexi em nada.".to_owned());
    }
    let (w, h, was, mut p) = (under.wide, under.high, under, under.clone());
    let (mut of, seen, z) = (m.spread(was), m.numbered(under), m.leaf.sheet);
    let area = m.leaf.area;
    let at = Place { sheet: z, what: "", area, field: area, seen: &seen, asked, wrong: None, s };
    let mut l = Sheet::from(m.leaf.shapes.clone());
    for x in wants {
        if s.stopped() {
            return Err(String::new());
        }
        if x.kind == Do::Swap {
            let (from, to) = (x.from.unwrap_or(0), x.ink.unwrap_or(0));
            let hit: Vec<bool> = m.inks.iter().map(|c| kindred(*c, from) || called(*c) == called(from)).collect();
            if !of.iter().any(|r| hit[*r]) {
                return Err(NO_COLOR.to_owned());
            }
            (0..p.rgb.len()).filter(|i| hit[of[*i]]).for_each(|i| p.rgb[i] = turned(p.rgb[i], from, to));
            continue;
        }
        if x.kind == Do::Put {
            added(&mut l, x, &at)?;
            let mut made = Sheet::from(l.order.iter().filter(|s| l[**s].tag == 0).map(|s| l[*s].clone()).collect::<Vec<_>>());
            anatomy::cast(&mut made, z, None);
            let mut c = Canvas::over(p, (w as f32 / z.0, h as f32 / z.1));
            c.draw(&made.list());
            p = c.dots;
            l.remove(|s| s.tag == 0);
            continue;
        }
        let (paper, stain) = (l.first(|s| s.tag == m.paper + 1), matches!(x.kind, Do::Dye | Do::Tone));
        let all = if rx!("^(?:fundo|background|papel|folha)$").hit(&x.what) { paper.iter().map(|p| Group::of(&[*p])).collect() } else { find(&l, &at, x, &x.what, false)? };
        let mut mine: Vec<usize> = Vec::new();
        for s in all.into_iter().flat_map(|g| g.all) {
            if !mine.contains(&s) && (Some(s) != paper || stain) {
                mine.push(s);
            }
        }
        if mine.is_empty() {
            return Err(missing(&l, &x.what));
        }
        let one = Group::of(&mine);
        let mut own = vec![false; m.inks.len()];
        mine.iter().for_each(|s| own[l[*s].tag - 1] = true);
        if stain {
            let mut count = vec![0_usize; own.len()];
            of.iter().for_each(|r| count[*r] += 1);
            let big = (0..own.len()).filter(|r| own[*r]).reduce(|a, b| if count[b] > count[a] { b } else { a }).map_or(0, |r| m.inks[r]);
            let to = |c: Ink| if x.kind == Do::Dye { turned(c, big, x.ink.unwrap_or(0)) } else { mix(c, if x.much > 0.0 { WHITE } else { DEEP }, x.much.abs()) };
            (0..own.len()).for_each(|r| own[r] = own[r] && kindred(m.inks[r], big));
            (0..p.rgb.len()).filter(|i| own[of[*i]]).for_each(|i| p.rgb[i] = to(p.rgb[i]));
            for r in (0..own.len()).filter(|r| own[*r]) {
                m.inks[r] = to(m.inks[r]);
                if let Some(s) = l.first(|s| s.tag == r + 1) {
                    l[s].fill = Some(m.inks[r]);
                }
            }
            continue;
        }
        let from = one.frame(&l);
        if x.kind == Do::Size {
            sized(&mut l, &one, x.much, &area)?;
        } else if x.kind == Do::Move {
            let host = match &x.on {
                Some(on) => find(&l, &at, x, on, true)?.into_iter().next(),
                None => None,
            };
            let to = aim(&l, &one, x, host.as_ref(), &at).ok_or(WHERE)?;
            one.carry(&mut l, to.0 - from.x, to.1 - from.y);
        }
        let (old, old_of) = (p.clone(), of.clone());
        let hole: Vec<bool> = of.iter().map(|r| own[*r]).collect();
        m.mend(&mut p, &mut of, &hole);
        if x.kind == Do::Out {
            continue;
        }
        let now = one.frame(&l);
        let (kx, ky, k) = (w as f32 / z.0, h as f32 / z.1, from.w / now.w);
        let low = |v: f32| (v as i64 - 1).max(0) as usize;
        for y in (low(now.y * ky)..h).take_while(|y| (*y as f32) < now.bottom() * ky + 1.0) {
            for u in (low(now.x * kx)..w).take_while(|u| (*u as f32) < now.right() * kx + 1.0) {
                let sx = ((from.x + ((u as f32 + 0.5) / kx - now.x) * k) * kx) as i64;
                let sy = ((from.y + ((y as f32 + 0.5) / ky - now.y) * k) * ky) as i64;
                if (0..w as i64).contains(&sx) && (0..h as i64).contains(&sy) && hole[sy as usize * w + sx as usize] {
                    let (to, from) = (y * w + u, sy as usize * w + sx as usize);
                    (p.rgb[to], of[to]) = (old.rgb[from], old_of[from]);
                }
            }
        }
    }
    Ok(shrunk(was, &p, 12, brush))
}

/// What is different, small enough for a brush.
fn shrunk(was: &Dots, now: &Dots, least: i32, brush: bool) -> Option<Touch> {
    let k = differs(was, now, least).1.map(fits)?;
    let (w, h) = if brush { less(was.wide, was.high, k) } else { (was.wide, was.high) };
    only(&nearest(was, w, h), &nearest(now, w, h), least, 1)
}

// ---- the whole thing

/// What goes over the drawing that is on the sheet.
#[derive(Debug, Clone, PartialEq)]
pub struct Change {
    pub touch: Touch,
    /// The pieces as they are after it. None when nobody knows them.
    pub leaf: Option<Leaf>,
    /// No AI was needed.
    pub mine: bool,
    /// It goes back to how the sheet was.
    pub undone: bool,
}

impl Change {
    /// What is said at the end when it was done without an AI; None to say the usual.
    pub fn says(&self) -> Option<&'static str> {
        self.mine.then_some(if self.undone { "Pronto, o desenho voltou a ser como era antes." } else { "Pronto, mudei só o que você pediu no desenho, e o resto ficou como estava." })
    }
}

/// What is kept of the sheet: the drawings that were made, and how it was before the last change, when that is known.
pub struct Past<'a> {
    pub pages: &'a [Page],
    pub before: Option<&'a Dots>,
}

/// What goes over the drawing that is on the sheet. None when it is not for here: a request that was not understood, or a drawing of
/// somebody else that a large AI sees better. The error is what to tell the person, "" when it was stopped.
pub fn change(request: &str, under: &Dots, past: &Past, brush: bool, s: &dyn Studio) -> Option<Said<Change>> {
    let wants = read(request)?;
    let r = if wants[0].kind == Do::Back { back(under, past, brush) } else { ahead(request, &wants, under, past, brush, s)? };
    Some(r.and_then(|c| c.ok_or_else(|| "Isso já está assim no desenho, então não mexi em nada.".to_owned())))
}

fn back(under: &Dots, past: &Past, brush: bool) -> Said<Option<Change>> {
    let before = past.before.ok_or("Não tenho guardado como essa folha era antes, então não mexi em nada.")?;
    let known = album::find(past.pages, under).zip(album::find(past.pages, before));
    // Both are known piece by piece: from the drawing itself, and not from a photo with every mark of the brush.
    let clean = known.filter(|_| brush).and_then(|(is, was)| between(&is, &was, under, brush, true));
    let touch = clean.or_else(|| shrunk(under, &nearest(before, under.wide, under.high), if brush { 24 } else { 1 }, brush));
    Ok(touch.map(|touch| Change { touch, leaf: None, mine: true, undone: true }))
}

fn ahead(request: &str, wants: &[Want], under: &Dots, past: &Past, brush: bool, s: &dyn Studio) -> Option<Said<Option<Change>>> {
    let puts = wants.iter().any(|w| w.kind == Do::Put);
    s.says("Olhando o que já está na folha");
    let Some(f) = album::find(past.pages, under) else {
        if puts && !s.small() {
            return None;
        }
        return Some(outside(wants, under, request, brush, s).map(|t| t.map(|touch| Change { touch, leaf: None, mine: !puts, undone: false })));
    };
    let field = f.field(under.wide, under.high);
    let mut wrong: Option<String> = None;
    for _ in 0..2 {
        if s.stopped() {
            return Some(Err(String::new()));
        }
        let p = Place { sheet: f.sheet, what: &f.what, area: f.area, field, seen: under, asked: request, wrong: wrong.as_deref(), s };
        let n = match done(&f, wants, &p) {
            Ok(n) => n,
            Err(why) => return Some(Err(why)),
        };
        let Some(touch) = between(&f, &n, under, brush, false) else { return Some(Ok(None)) };
        // What the program measured needs nobody to look at it; what an AI drew does.
        let bad = if puts && !s.small() { artist::fair(request, under, &artist::laid(under, &touch), s).ok().flatten() } else { None };
        if bad.is_none() {
            return Some(Ok(Some(Change { touch, leaf: Some(n), mine: !puts, undone: false })));
        }
        wrong = bad;
    }
    Some(Err("Tentei montar essa mudança, conferi e não ficou boa, então não mexi no desenho. Me diga de outro jeito, ou uma parte de cada vez.".to_owned()))
}
