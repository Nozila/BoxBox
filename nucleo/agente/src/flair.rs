//! The manner of a drawing. The words of the request say it, or else the subject does: a face is not made the way a street is. Each one
//! has what to tell who draws and what the program does by itself. src/Flair.cs.
use crate::easel::Dots;
use crate::grain;
use crate::rx::{rx, Rx};
use crate::shapes::{brightness, part, Ink, Point, Shape, Sheet, WHITE};
use boxbox_guarda::text::plain;

const PORTRAIT: &str = "retrato";
const LAND: &str = "paisagem";

/// The name of each manner, the words that ask for it and what is told to who draws.
fn ways() -> [(&'static str, &'static Rx, &'static str); 6] {
    [
        ("pixel", rx!(r"\b(?:pixel ?art|pixelad[oa]|pixels|8 ?bits?|16 ?bits?)\b"), "Estilo pixel art: a folha vira uma grade de 64 quadrados de largura. Use formas grandes e retas, nada mais fino do que 16, poucas cores fortes, silhueta clara e sem volume."),
        ("colorir", rx!(r"\b(?:(?:para|pra) (?:colorir|pintar)|de colorir|so (?:o )?contorno|line ?art|coloring|colouring|outline only)\b"), "Estilo página para colorir: cada coisa é uma área fechada, com espaço para pintar dentro. Escreva as formas cheias como sempre: o programa deixa só o contorno. Sem sombra, sem textura, sem detalhe miúdo."),
        ("lapis", rx!(r"\b(?:a lapis|(?:com|de|no) lapis|grafite|preto e branco|esboco|croqui|pencil|charcoal|carvao|black and white|sketchy)\b"), "Estilo lápis: só tons de cinza, luz e sombra bem marcadas, contorno fino e escuro onde a forma vira."),
        ("chapado", rx!(r"\b(?:minimalist\w*|flat|chapad[oa]|logotipo|logo|icone|icon|simples|geometric[oa])\b"), "Estilo chapado: de 6 a 20 formas geométricas limpas, 3 a 5 cores, muito espaço vazio em volta, sem textura, sem volume e sem contorno."),
        ("quadrinho", rx!(r"\b(?:quadrinhos?|hq|gibi|comics?|cartum|cartoon|desenho animado|manga|anime)\b"), "Estilo quadrinho: contorno escuro em volta de cada peça grande, cores fortes e lisas, expressão exagerada, pose com movimento. O contorno quem põe é o programa: não o desenhe."),
        ("fofo", rx!(r"\b(?:fof[oa]s?|fofinh[oa]s?|kawaii|infantil|para crianca|cute|bebe)\b"), "Estilo fofo: cabeça grande, com quase metade da altura, corpo pequeno e redondo, olhos grandes, afastados e abaixo do meio do rosto, bochechas rosadas, cores claras, cantos redondos."),
    ]
}

fn bust() -> &'static Rx {
    rx!(r"\b(?:retrato|rosto|busto|cara de|portrait|face)\b")
}

fn land() -> &'static Rx {
    rx!(r"\b(?:paisagem|cenario|praia|floresta|cidade|rua|estrada|montanhas?|campo|fazenda|deserto|lago|rio|cachoeira|por do sol|nascer do sol|noite|quarto|sala|cozinha|ceu|jardim|parque|vila|castelo|landscape|beach|forest|city|street|road|mountains?|sunset|night|room|garden)\b")
}

/// The name of the manner, "" when the subject asks for none in special.
pub fn of(what: &str) -> &'static str {
    let s = plain(what);
    let named = ways().into_iter().find(|w| w.1.hit(&s)).map(|w| w.0);
    named.unwrap_or(if bust().hit(&s) { PORTRAIT } else if land().hit(&s) { LAND } else { "" })
}

/// What is said to who draws, after the rule that is the same for all.
pub fn advice(what: &str) -> String {
    let (way, s) = (of(what), plain(what));
    let mut o = ways().into_iter().find(|w| w.0 == way).map_or(String::new(), |w| format!("\n{}", w.2));
    if bust().hit(&s) {
        o += "\nRetrato de uma pessoa inventada: rosto oval um pouco mais alto do que largo, olhos na metade da altura da cabeça, com a distância de um olho entre eles, base do nariz na metade entre os olhos e o queixo, boca um terço abaixo do nariz, orelhas da linha dos olhos à do nariz. Dê id a cabeca, cabelo atras, cabelo, sobrancelha, olho, iris, pupila, nariz, boca, orelha, pescoco, roupa. O cabelo é uma massa com forma, com 2 ou 3 mechas em outro tom; a sombra do pescoço e a do lado do nariz dão o volume; o fundo é uma cor lisa que faz o rosto saltar.";
    } else if rx!(r"\b(?:retrato|rosto|pessoa|mulher|homem|menin[oa]|moc[oa]|senhor[a]?|velh[oa]|garot[oa]|crianca|portrait|face of|woman|man|girl|boy)\b").hit(&s) {
        o += "\nPessoa inventada, de corpo inteiro: de 6 a 7 cabeças e meia de altura (criança, 4 a 5), quadril no meio do corpo, mãos na altura do meio da coxa, peso apoiado em um pé, roupa com dobras em outro tom.";
    }
    if land().hit(&s) {
        o += "\nCenário: a folha toda pintada, em três distâncias, com a mais longe mais clara e menor (plano=\"longe\", plano=\"meio\" e a da frente sem nada), a linha do horizonte fora do meio, e um caminho para o olho seguir até o assunto.";
    }
    if !grain::wanted(what).is_empty() {
        o += "\nO pedido tem palavras para aparecer no desenho: escreva-as com <text>, exatamente como foram pedidas, sobre uma peça que as mostre bem.";
    }
    o
}

/// The manner goes written in the drawing itself, so that it is still there when a piece is changed days later.
pub fn mark(svg: &str, what: &str) -> String {
    let way = of(what);
    if way.is_empty() || way == PORTRAIT || way == LAND {
        return svg.to_owned();
    }
    rx!(r"(?i)^<svg\b(?![^>]*\sestilo=)").swap(svg, &format!("<svg estilo=\"{way}\""))
}

pub(crate) fn gray(c: Ink) -> Ink {
    let v = (0.3 * f64::from(part(c, 16)) + 0.59 * f64::from(part(c, 8)) + 0.11 * f64::from(part(c, 0))).round_ties_even() as u32;
    v << 16 | v << 8 | v
}

/// What a manner does to the shapes, after they are all in their places.
pub(crate) fn dress(l: &mut Vec<Shape>, sheet: Point) {
    let Some(way) = l.first().and_then(|s| s.way.clone()) else { return };
    let full = sheet.0.max(sheet.1);
    if way == "colorir" {
        l.retain(|s| s.tone.is_none() && s.of.is_none());
    }
    for s in l {
        let (scene, small) = (s.scene(sheet), f64::from(full * full) * 0.0011);
        // A large piece gets a line around it.
        let bare = s.fill.is_some() && s.ink.is_none() && !scene && s.tone.is_none() && s.of.is_none() && s.text.is_none();
        match way.as_str() {
            "chapado" => s.round = 0,
            "pixel" => {
                s.round = 0;
                if s.ink.is_some() {
                    s.width = s.width.max(full / 64.0);
                }
            }
            "lapis" => {
                for c in [&mut s.fill, &mut s.ink, &mut s.blend] {
                    *c = c.map(gray);
                }
                if bare && s.area() > small {
                    (s.ink, s.width) = (Some(0x34_3434), full * 0.0045);
                }
            }
            "quadrinho" if bare && s.area() > small => (s.ink, s.width) = (Some(0x1C_1A26), full * 0.006),
            "colorir" => {
                let eye = s.fill.is_some_and(|f| brightness(f) < 0.22) && s.area() < f64::from(full * full) * 0.0035;
                s.round = 0;
                if eye {
                    continue;
                }
                (s.grain, s.blend) = (None, None);
                if s.fill.is_some() {
                    s.fill = Some(WHITE);
                    if !scene || s.frame().y > sheet.1 * 0.05 {
                        (s.ink, s.width) = (Some(0x18_181C), full * 0.0065);
                    }
                } else {
                    (s.ink, s.width) = (Some(0x18_181C), s.width.min(full * 0.0065).max(4.0));
                }
            }
            _ => {}
        }
    }
}

/// Squares: the color in the middle of each one takes all of it. `across`: how many dots 64 of them take.
pub(crate) fn squares(b: &mut Dots, across: f32) {
    let each = (across / 64.0).max(3.0);
    let cells = |most: usize| (0..).map(move |i| ((i as f32 * each) as usize, most.min(((i + 1) as f32 * each) as usize))).take_while(move |c| c.0 < most);
    for (y0, y1) in cells(b.high) {
        for (x0, x1) in cells(b.wide).filter(|c| c.1 > c.0 && y1 > y0) {
            let c = b.rgb[(y0 + y1) / 2 * b.wide + (x0 + x1) / 2];
            for y in y0..y1 {
                b.rgb[y * b.wide + x0..y * b.wide + x1].fill(c);
            }
        }
    }
}

/// Where the eyes, the nose and the mouth are in a face seen from the front, told by the measure of people and not by the eye of who
/// wrote the numbers. Only what is far from its place moves, and the exaggerations of a cartoon are left alone.
pub(crate) fn face(l: &mut Sheet) {
    let named = |l: &Sheet, words: &Rx| l.first(|s| s.fill.is_some() && s.id.as_ref().is_some_and(|i| words.hit(i)));
    let Some(head) = named(l, rx!("^(?:cabeca|rosto|face)$")) else { return };
    let Some(eye) = named(l, rx!("^(?:olho|olhos|eye)$")) else { return };
    let h = l[head].frame();
    if h.h < 40.0 || h.h < h.w * 0.95 {
        return;
    }
    let place = |s: &Shape| (s.middle().1 - h.y) / h.h;
    let mut put = |words: &Rx, low: f32, high: f32, to: f32| {
        for s in l.which(|s| s.id.as_ref().is_some_and(|i| words.hit(i))) {
            let at = place(&l[s]);
            if (0.0..=1.0).contains(&at) && !(at >= low && at <= high) {
                l.shift(s, 0.0, (to - at) * h.h);
            }
        }
        place(&l[eye])
    };
    let e = put(rx!("^(?:olho|olhos|eye)(?: 2)?$"), 0.42, 0.58, 0.5);
    put(rx!("^(?:sobrancelha|sobrancelhas|eyebrow)(?: 2)?$"), e - 0.2, e - 0.055, e - 0.11);
    put(rx!("^(?:nariz|nose)(?: 2)?$"), e + 0.08, e + 0.25, e + 0.18);
    put(rx!("^(?:boca|labios|mouth)(?: 2)?$"), e + 0.24, e + 0.36, e + 0.29);
    put(rx!("^(?:orelha|orelhas|ear)(?: 2)?$"), e - 0.04, e + 0.15, e + 0.06);
}
