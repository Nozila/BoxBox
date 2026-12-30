//! Draws with its own head: it studies the subject the way an illustrator does, writes the shapes, looks at what came out, says what is
//! wrong and draws again. What it judges worse than before is thrown away. No picture comes ready from anywhere. src/Artist.cs.
use crate::anatomy;
use crate::canvas::{bounds, clean, seen, show, Canvas};
use crate::collage;
use crate::easel::{off, Dots, SIDE};
use crate::flair;
use crate::grain;
use crate::mind::Fault;
use crate::retouch::Touch;
use crate::rx::{group, rx};
use crate::shapes::{part, Frame, Ink, Point, Shape, WHITE};
use crate::svg::{self, cut, longer, numbered, patch, tags};
use boxbox_guarda::text::{plain, short};
use std::collections::{BTreeMap, HashMap, HashSet};

pub(crate) const SYSTEM: &str = "Você é um grande ilustrador: anatomia, perspectiva, luz, cor e composição são a sua profissão. Você vai pintar com o mouse num programa simples, então cada forma vira pinceladas de cor lisa.\nPrimeiro pense como artista, em até 120 palavras, depois de \"ESTUDO:\": o que faz alguém reconhecer isso na hora; a pose e o gesto que contam a história; a silhueta; de onde vem a luz; a paleta de 6 a 10 cores.\nDepois escreva só o desenho, em um bloco <svg viewBox=\"0 0 1000 800\">, usando apenas path (com M L C Q Z), ellipse, circle, rect, polygon, polyline e line, cada um com fill e, quando for traço, stroke e stroke-width de 4 ou mais. Sem linearGradient, filtro, imagem, transform, use, style ou opacidade.\nNão calcule a olho o que é relação entre peças: diga a relação nestes atributos, que o programa mede e acerta por você.\nid=\"cabeca\" dá nome a uma peça. em=\"cabeca\" diz em que peça esta encosta ou fica: ela é encostada e vem na frente. atras=\"cabeca\" põe esta atrás daquela.\npar=\"cabeca\" faz a outra igual, espelhada no eixo da cabeca. De cada par (olho, orelha, braço, asa, janela) escreva SÓ UMA e o que está em cima dela com em= (a pupila em=\"olho\"), que é repetido junto. De perfil ou de três quartos, não use par: escreva as duas.\nluz=\"esquerda cima\" no <svg> é de onde vem a luz, uma só para tudo. volume=\"redondo\" (ou \"suave\", ou \"brilhante\" para metal, vidro e olho) dá luz e sombra em degradê à peça: use nas 2 a 6 massas principais, e não desenhe sombra própria nelas. chao=\"sim\" na peça que pisa no chão faz a sombra dela no chão. Uma sombra ou brilho a mais é uma forma própria, em um tom da mesma cor, com tom=\"sombra\" ou tom=\"brilho\" e em= na peça.\nSuperfície: textura=\"tijolo\" (ou madeira, tabuas, grama, pelo, escama, pontos, listras, xadrez, pedra, agua, folhas, ladrilho, estrelas, neve, chuva) cobre a peça com esse material, e degrade=\"#cor\" faz a cor da peça virar essa outra de cima para baixo: céu, mar e parede ficam melhores assim. Use em poucas peças grandes, e não desenhe os tijolos um a um.\nProfundidade: <caixa x y width height fundura=\"40\" fill/> é um bloco visto em perspectiva (casa, prédio, mesa, caixote, livro): você dá só a face da frente e o programa faz as outras até o ponto de fuga, que é fuga=\"500 330\" no <svg>. repete=\"5 90 -20 0.8\" repete a peça 5 vezes, com o que ela leva em cima, cada vez andando 90 e -20 e com 0.8 do tamanho: postes, árvores, janelas, cerca. plano=\"longe\" ou plano=\"meio\" clareia o que está distante.\nTexto, só se o pedido tiver: <text x y font-size text-anchor=\"middle\" fill em=\"placa\">PALAVRA</text>; o programa faz as letras e as centraliza na peça.\nDê id em português a toda peça que tem nome. Coisa com várias peças começa pelo nome dela: arvore tronco, arvore copa. solto=\"sim\" é para o que não encosta em nada.\nTrabalhe em camadas, do fundo para a frente: chão, massas grandes, formas médias, sombras e luzes que faltarem, contorno só onde ajuda, detalhes e olhos por último. De 30 a 60 formas, com números inteiros, sem comentários nem grupos. Curvas de verdade, partes que se ligam, proporções certas, tudo dentro da folha, ocupando quase ela toda.";
const AGAIN: &str = "\n\nA imagem mostra como ele ficou de verdade. Olhe como um professor de desenho exigente. Escreva depois de \"CRÍTICA:\", em até 120 palavras, os defeitos que você VÊ: anatomia, proporção, o que está solto, escondido, confuso ou sem graça, e se a ação do pedido está clara. Depois escreva só as linhas que mudam, e nada das que já estão boas:\n12 <path .../>   (refaz a forma 12)\n12+ <path .../>   (põe uma forma nova logo depois da 12, na frente dela)\n12 fora   (tira a forma 12)\nQuem vem depois fica na frente. Se uma forma muda de lugar na ordem, tire de onde está e ponha onde deve.";
const JUDGE: &str = "Você é um professor de desenho. A imagem tem dois desenhos do mesmo pedido, A à esquerda e B à direita. Responda só com a letra do melhor: o que se reconhece mais rápido, com as partes certas e no lugar. Se forem iguais, responda A.";
const CLOSER: &str = "\n\nDesta vez a imagem traz o desenho AMPLIADO em quatro partes: 1 em cima à esquerda, 2 em cima à direita, 3 embaixo à esquerda, 4 embaixo à direita, com um pouco de repetição nas bordas. A régua fina mostra as coordenadas da folha. Procure o que só se vê de perto: olho, boca, mão, encaixe entre peças, contorno torto, detalhe que falta. Mude só o que está errado.";
const ROWS: &str = "Você é um professor de desenho. Cada linha numerada da imagem mostra a mesma parte de um desenho de dois jeitos, A à esquerda e B à direita. Para cada linha, em ordem, responda só o número e a letra do melhor, assim: 1 A. Se forem iguais, A.";
const AMEND: &str = "\n\nA folha não está em branco: a imagem mostra o desenho que já está nela, e a folha é a imagem inteira, com o canto de cima à esquerda em 0,0. Olhe o desenho antes de tudo. As linhas finas com números são uma régua para você achar as coordenadas: não fazem parte do desenho.\nSe o pedido é outro desenho, que não tem a ver com esse, responda só: NOVO\nSe o pedido mexe nesse desenho, comece por \"ESTUDO:\" e diga, em até 80 palavras, em que ponto exato da folha fica a parte em que você vai mexer, com as coordenadas dela, de que tamanho tem que ser o que entra, como encosta no que já existe e que luz e cores combinam. Depois escreva o bloco <svg> só com as formas novas, que vão ser pintadas por cima. A forma nova que encosta no que já existe leva em=\"folha\"; o que está em cima dela usa id e em= como sempre. O que já está na folha continua lá: não refaça, não ponha fundo. Para tirar alguma coisa, cubra só ela, com formas finas que seguem o traço dela e com a cor exata do que está atrás de cada pedaço: fora do corpo, a cor do papel; por cima do corpo, a cor do corpo ali.\nPara mudar a cor do que já existe, ou apagar traços finos, não desenhe por cima: antes do <svg>, escreva uma linha por região:\ntroca x1 y1 x2 y2 #antiga #nova\nTudo o que tem a cor antiga dentro desse retângulo passa a ter a nova. Quando é para trocar em toda parte, escreva: troca tudo #antiga #nova\nFaça o retângulo justo, com um pouco de folga, e use mais de uma linha se a mesma coisa tem tons diferentes ou se o fundo muda. Se as trocas bastam, não escreva o <svg>.";
const OVER: &str = "\n\nA imagem mostra a folha com as suas formas novas já por cima do desenho que existia. As linhas finas com números são só uma régua. Olhe como um professor de desenho exigente. Escreva depois de \"CRÍTICA:\", em até 80 palavras, os defeitos que você VÊ no que entrou: lugar, tamanho, encaixe com o que já existia, se tapou o que não devia, se o pedido ficou claro. Depois escreva só as linhas que mudam:\n12 <path .../>   (refaz a forma 12)\n12+ <path .../>   (põe uma forma nova logo depois da 12)\n12 fora   (tira a forma 12)\nPara refazer as trocas de cor, escreva todas de novo, uma por linha: troca x1 y1 x2 y2 #antiga #nova\nSe está bom, não escreva linha nenhuma.";
const PROOF: &str = "Você confere a mudança pedida em um desenho. À esquerda está como era, à direita como ficou. Responda sim só se o pedido foi cumprido, a mudança encosta onde deve, sem nada flutuando nem sobrando pedaço do que era para sair, e o resto do desenho não foi estragado. Se não, responda não e, em até 25 palavras, o que está errado e onde.";

/// Who draws, and who follows what goes on.
pub trait Studio {
    /// An AI of a few gigabytes knows what things are made of and draws them badly: it is asked for one step at a time.
    fn small(&self) -> bool;
    /// The rule, the text, a picture or none, and how long the answer may be.
    fn ask(&self, rule: &str, text: &str, seen: Option<&Dots>, most: usize) -> Result<String, Fault>;
    fn says(&self, _what: &str) {}
    fn stopped(&self) -> bool {
        false
    }
    /// The file of a font. See [`crate::letters::Faces`].
    fn face(&self, _name: &str) -> Option<Vec<u8>> {
        None
    }
}

/// What it does not draw.
pub fn proper(what: &str) -> bool {
    !rx!(r"\b(?:nu|nua|nus|nuas|nude\w*|naked|pelad\w*|sem roupa|sem blusa|sem camisa|porno\w*|porn\w*|sex\w*|erotic\w*|hentai|nsfw|penis|vagina|vulva|topless|seios?|peitos? de fora|bunda|orgia|estupr\w*|lingerie)\b").hit(&plain(what))
}

/// "Abre o programa de pintura, que eu vou rabiscar uma ideia": who draws is the person. `Sketch.Theirs`.
pub fn theirs(request: &str) -> bool {
    rx!(r"\b(?:(?:vou|(?:ele|ela|a gente) vai|eles vao|elas vao|i'll|i will|i'm going to) |(?:pra|para) (?:eu|mim|ele|ela|eles|elas|gente|a gente|minha \w+|meu \w+) |(?:so|for) (?:i|me|her|him|we) (?:can |to )?)(?:(?:poder|tentar|ficar|try to) )?(?:desenhar|rabiscar|desenhando|rabiscando|draw|sketch)\b").hit(&plain(request))
}

/// What is asked to be drawn: "abre o paint e desenha uma gota de água" gives "uma gota de água". "cria uma imagem de um gato" is something
/// else, a file ready to use. `Sketch.Wanted` of src/Sketch.cs.
pub fn asked(request: &str) -> Option<String> {
    if theirs(request) {
        return None;
    }
    let mut r = request.to_owned();
    if rx!(r"\b(?:paint|canvas|krita|gimp)\b").hit(&plain(request)) {
        // In a program for drawing, "faz um carro" is to draw it.
        r = rx!(r"(?i)\b(?:fa[zç]a?|fazer|cri[ae]|criar|make)\s+(?:(?:pra mim|para mim|a[ií]|l[aá]|nele)\s+)?(?=(?:um|uma|uns|umas|a|an)\s+(?!(?:nov[oa]\s+)?(?:desenho|rabisco|pasta|arquivo|documento|c[oó]pia|print|backup|texto|v[ií]deo|folder|file|copy|teste|new)\b))").swap(&r, "desenha ");
    }
    let make = rx!(r"(?i)\b(?:fa[zç]a?|fazer|cri[ae]|criar)((?:\s+(?:pra mim|para mim|ai|aí|la|lá|nele|nela|me))*)\s+(?:um|uma)\s+(?:desenho|rabisco)\s+(?:(?:de|do|da)\s+)?");
    if let Some((at, who)) = make.caps(&r).and_then(|m| Some((m.get(0)?.start()..m.get(0)?.end(), group(&m, 1).to_owned()))) {
        r.replace_range(at, &format!("desenha{who} "));
    }
    let what = rx!(r"(?i)\b(?:desenh(?:a|e|ar)|rabisc(?:a|ar)|rabisque|draw|sketch)\b(?:\s+(?:ai|aí|pra mim|para mim|me|nele|nela|la|lá))*\s+(.{3,120})$").caps(&r).map(|m| group(&m, 1).to_owned())?;
    let first = rx!(r"(?i)\s+(?:e depois|e entao|e então|depois|e (?:salv|mand|envi|escrev|abr|fech|pint|color)\w*|and then|then)\b|[.;\n]|,\s*(?:e|mas)\b").split(&what)[0].trim_matches([' ', ',', '.', '!']).to_owned();
    let s = rx!(r"(?i)\s+(?:n[oa]s?|in|on)\s+(?:the\s+)?(?:espa[cç]o|tela|paint|canvas|quadro|folha|meio|centro|screen)\b.*$").swap(&first, "").trim().to_owned();
    (s.chars().count() >= 3 && !rx!(r"^(?:n[oa]s? |isso|isto|algo$|it$|that$)").hit(&plain(&s))).then_some(s)
}

/// A drawing that is ready.
#[derive(Debug, Clone, PartialEq)]
pub struct Drawing {
    pub shapes: Vec<Shape>,
    pub sheet: Point,
    /// What the person should know about it.
    pub note: Option<String>,
}

fn tidy(what: &str) -> String {
    short(rx!(r"\s+").swap(what, " ").trim(), 300)
}

// ---- pictures for it to look at

const GRAY: Ink = 0x80_8080;
/// The numbers, five dots wide: a system without fonts needs them too.
const DIGITS: [[u8; 7]; 10] = [
    [14, 17, 19, 21, 25, 17, 14],
    [4, 12, 4, 4, 4, 4, 14],
    [14, 17, 1, 2, 4, 8, 31],
    [31, 2, 4, 2, 1, 17, 14],
    [2, 6, 10, 18, 31, 2, 2],
    [31, 16, 30, 1, 1, 17, 14],
    [6, 8, 16, 30, 17, 17, 14],
    [31, 1, 2, 4, 8, 8, 8],
    [14, 17, 17, 14, 17, 17, 14],
    [14, 17, 17, 15, 1, 2, 12],
];

/// How many dots a number takes, in this size.
pub(crate) fn room(n: usize, size: usize) -> (usize, usize) {
    ((n.to_string().len() * 6 + 1) * size, 9 * size)
}

/// A number with a box behind it, from this corner on.
pub(crate) fn number(d: &mut Dots, n: usize, (x, y): (usize, usize), size: usize, ink: Ink, paper: Option<Ink>) {
    let (w, h) = room(n, size);
    let text = n.to_string();
    for v in y..(y + h).min(d.high) {
        for u in x..(x + w).min(d.wide) {
            let (i, j) = ((u - x) / size, (v - y) / size);
            let on = (1..8).contains(&j) && i >= 1 && (i - 1) % 6 < 5 && text.as_bytes().get((i - 1) / 6).is_some_and(|c| DIGITS[usize::from(c - b'0')][j - 1] >> (4 - (i - 1) % 6) & 1 == 1);
            if let Some(c) = if on { Some(ink) } else { paper } {
                d.rgb[v * d.wide + u] = c;
            }
        }
    }
}

/// The same picture with a ruler over it: pointing at a place is what an AI does worst. `step`: how far one line is from the next.
fn ruled(d: &mut Dots, sheet: Point, step: usize, k: Point, zero: Point) {
    let gray = |c: &mut Ink| *c = crate::shapes::mix(*c, 0x78_7878, 0.33);
    for i in (step..sheet.0.max(sheet.1) as usize + 1).step_by(step).filter(|i| (*i as f32) < sheet.0.max(sheet.1)) {
        let (x, y) = ((i as f32 - zero.0) * k.0, (i as f32 - zero.1) * k.1);
        if x > 0.0 && x < d.wide as f32 && (i as f32) < sheet.0 {
            (0..d.high).for_each(|v| gray(&mut d.rgb[v * d.wide + x as usize]));
            number(d, i, (x as usize + 1, 0), 1, 0x50_5050, None);
        }
        if y > 0.0 && y < d.high as f32 && (i as f32) < sheet.1 {
            (0..d.wide).for_each(|u| gray(&mut d.rgb[y as usize * d.wide + u]));
            number(d, i, (0, y as usize), 1, 0x50_5050, None);
        }
    }
}

/// Two of them side by side.
fn beside(a: &Dots, b: &Dots, (wide, high): (usize, usize), edge: usize) -> Dots {
    let mut o = Dots { wide: 2 * wide + 20, high: high + 2 * edge, rgb: vec![GRAY; (2 * wide + 20) * (high + 2 * edge)] };
    o.put(&a.sized(wide, high), 0, edge);
    o.put(&b.sized(wide, high), wide + 20, edge);
    o
}

/// One part, as large as it fits.
fn near(l: &[Shape], sheet: Point, of: Frame, (wide, high): (usize, usize), ruler: bool) -> Dots {
    let (w, h) = (wide as f32, high as f32);
    let k = (w / of.w).min(h / of.h);
    let zero = (of.x - (w / k - of.w) / 2.0, of.y - (h / k - of.h) / 2.0);
    let mut o = seen(l, wide, high, k, zero);
    if ruler {
        ruled(&mut o, sheet, 50, (k, k), zero);
    }
    o
}

/// The four corners of what was drawn, each with some of the others.
fn zones(l: &[Shape], sheet: Point) -> Vec<Frame> {
    let page = Frame { x: 0.0, y: 0.0, w: sheet.0, h: sheet.1 };
    let all = l.iter().map(bounds).filter(|b| !b.empty() && b.w <= sheet.0 * 0.8).reduce(|a, b| a.with(&b)).unwrap_or_default().cut(&page);
    let all = if all.w < sheet.0 * 0.1 || all.h < sheet.1 * 0.1 { page } else { all };
    let (w, h) = (all.w * 0.56, all.h * 0.56);
    (0..4).map(|i| Frame { x: if i % 2 == 0 { all.x } else { all.right() - w }, y: if i < 2 { all.y } else { all.bottom() - h }, w, h }).collect()
}

fn closer(l: &[Shape], sheet: Point, parts: &[Frame]) -> Dots {
    let mut o = Dots { wide: 1410, high: 1130, rgb: vec![GRAY; 1410 * 1130] };
    for (i, p) in parts.iter().enumerate() {
        let (x, y) = (i % 2 * 710, i / 2 * 570);
        o.put(&near(l, sheet, *p, (700, 560), true), x, y);
        number(&mut o, i + 1, (x + 660, y + 515), 4, 0xDC_143C, None);
    }
    o
}

// ---- what it answers

/// What it said before drawing, in one short line, for the person to follow the thinking.
pub fn thought(said: &str, mark: &str) -> String {
    let find = |s: &str, w: &str| s.char_indices().map(|(i, _)| i).find(|i| s[*i..].chars().zip(w.chars()).filter(|(a, b)| a.to_lowercase().eq(b.to_lowercase())).count() == w.chars().count());
    let s = &said[..find(said, "<svg").unwrap_or(said.len())];
    let s = rx!(r"```\w*|[*#]+").swap(s, "");
    let from = find(&s, mark).map_or(0, |i| i + s[i..].chars().take(mark.chars().count()).map(char::len_utf8).sum::<usize>());
    let s = rx!(r"\s+").swap(&s[from..], " ");
    let s = s.trim_matches([' ', ':']);
    short(rx!(r"^.{20,}?[.;!?](?=\s|$)").caps(s).map_or(s, |m| group(&m, 0)), 140)
}

/// Enough to be a drawing, and not a sheet with nothing on it.
fn worth(l: &[Shape], b: &Dots) -> bool {
    let (mut seen, mut white, mut all) = (HashSet::new(), 0, 0);
    for y in (2..b.high).step_by((b.high / 40).max(1)) {
        for x in (2..b.wide).step_by((b.wide / 40).max(1)) {
            let c = b.rgb[y * b.wide + x];
            all += 1;
            white += i32::from([16, 8, 0].iter().all(|s| part(c, *s) > 245));
            seen.insert(c);
        }
    }
    l.len() > 2 && seen.len() > 1 && f64::from(white) < f64::from(all) * 0.985
}

fn measured(notes: &[String]) -> String {
    if notes.is_empty() {
        return String::new();
    }
    format!("\n\nMedido pelo programa, com os números da lista:\n- {}", notes[..notes.len().min(8)].join("\n- "))
}

/// The same drawing with the manner written in it and the words as they were asked for.
fn own(said: &str, what: &str) -> String {
    flair::mark(&grain::exact(&svg::only(said), what), what)
}

/// One version of the drawing, and how it looks.
struct Version {
    shapes: Vec<Shape>,
    sheet: Point,
    seen: Dots,
    svg: String,
    notes: Vec<String>,
}

struct Work<'a> {
    what: String,
    to: (usize, usize),
    s: &'a dyn Studio,
}

impl Work<'_> {
    fn tried(&self, svg: String) -> Option<Version> {
        let mut notes = Vec::new();
        let (shapes, sheet) = svg::drawn(&svg, &self.what, &mut notes, &|n| self.s.face(n));
        let seen = show(&shapes, sheet, self.to);
        worth(&shapes, &seen).then_some(Version { shapes, sheet, seen, svg, notes })
    }

    fn better(&self, a: &Dots, b: &Dots) -> Result<bool, Fault> {
        let two = beside(a, b, (600, 480), 10);
        Ok(rx!(r"^\W*B\b").hit(&self.s.ask(JUDGE, &format!("Pedido: {}", self.what), Some(&two), 60)?))
    }

    /// Somebody who was not told what it is looks at it. Without the request in the question, an AI that draws badly does not fool
    /// itself. What was seen comes too.
    fn known(&self, b: &Dots, all: bool) -> Result<(bool, String), Fault> {
        let how = if all { "O que este desenho mostra? Cite cada coisa que aparece, com a cor e onde está, em até 40 palavras." } else { "O que este desenho mostra? Responda em uma frase curta." };
        let seen = short(&self.s.ask("Diga só o que você vê de verdade, sem supor.", how, Some(b), if all { 160 } else { 80 })?, 300);
        let same = if all { "A pessoa reconheceu todos os seres e objetos que o pedido cita? Detalhe de estilo não conta." } else { "A pessoa reconheceu a coisa principal do pedido?" };
        let text = format!("Pedido: {}\nQuem viu o desenho, sem saber o pedido, disse: {seen}\n{same}", self.what);
        let said = self.s.ask("Você confere se uma descrição fala da mesma coisa que um pedido. Responda só sim ou não.", &text, None, 10)?;
        Ok((rx!(r"(?i)^\W*sim\b").hit(&said), seen))
    }

    /// Asks for the rest of a drawing that was cut, as many times as it takes to close it, up to three. What was already drawn is never
    /// lost.
    fn rest(&self, said: String) -> String {
        if !cut(&said) {
            return said;
        }
        let mut svg = svg::only(&said);
        for _ in 0..3 {
            if self.s.stopped() {
                break;
            }
            let old = tags(&svg);
            self.s.says(&format!("O desenho é grande e a resposta veio em partes. Já são {} formas, pedindo o resto", old.len()));
            let text = format!("Desenhe: {}\n\nVocê já escreveu estas formas, e a sua resposta foi cortada pelo tamanho:\n{}\nContinue de onde parou: escreva só as formas que faltam, na ordem, sem repetir nenhuma e sem estudar de novo. Quando o desenho estiver completo, termine com </svg>.", self.what, numbered(&svg));
            let Ok(more) = self.s.ask(SYSTEM, &text, None, 9000) else { break };
            let new: Vec<String> = tags(&more).into_iter().filter(|t| !old.contains(t)).collect();
            if new.is_empty() {
                break;
            }
            svg = longer(&svg, &new);
            if more.to_ascii_lowercase().contains("</svg>") {
                break;
            }
        }
        let from = said.to_ascii_lowercase().find("<svg").unwrap_or(0);
        format!("{}{svg}", &said[..from])
    }

    /// In steps that a small one can do: the pieces, then their outlines, and the program glues.
    fn glued(&self, looks: usize) -> Result<Option<Version>, Fault> {
        self.s.says(&format!("Separando as peças de {}", self.what));
        let Some(mut pieces) = collage::think(&self.what, self.s)? else { return Ok(None) };
        let Some(mut best) = self.tried(own(&collage::svg(&pieces, None), &self.what)) else { return Ok(None) };
        for _ in 0..looks {
            if self.s.stopped() {
                break;
            }
            self.s.says("Olhando o desenho com olho crítico");
            let text = format!("O pedido: {}\n\nAs suas peças até aqui:\n{}{}", self.what, collage::table(&pieces), collage::AGAIN);
            let Ok(said) = self.s.ask(collage::RULE, &text, Some(&best.seen), 700) else { break };
            let Some(mut next) = collage::mend(&pieces, &said).filter(|_| !self.s.stopped()) else { break };
            collage::cut(&mut next, &self.what, self.s);
            let Some(v) = self.tried(own(&collage::svg(&next, None), &self.what)) else { continue };
            match self.better(&best.seen, &v.seen) {
                Ok(true) => (best, pieces) = (v, next),
                Ok(false) => {}
                Err(_) => break,
            }
        }
        Ok(Some(best))
    }

    /// Looks at it and changes what is wrong. The first time as a whole, and then each part from near. None: there is nothing more to do.
    fn looked(&self, v: &Version, close: bool) -> Result<Option<Option<Version>>, Fault> {
        let what = &self.what;
        self.s.says(if close { "Olhando cada parte de perto" } else { "Olhando o desenho com olho crítico" });
        let parts = if close { zones(&v.shapes, v.sheet) } else { Vec::new() };
        let from_near = close.then(|| closer(&v.shapes, v.sheet, &parts));
        let text = format!("O pedido: {what}\n\nO seu desenho até aqui, uma forma por linha, com o número dela:\n{}{}{}{AGAIN}", numbered(&v.svg), measured(&v.notes), if close { CLOSER } else { "" });
        let said = self.s.ask(SYSTEM, &text, Some(from_near.as_ref().unwrap_or(&v.seen)), 5000)?;
        if self.s.stopped() {
            return Ok(None);
        }
        let Some(next) = patch(&v.svg, &said).map(|n| own(&n, what)) else {
            // It found nothing to change.
            return Ok(if close { None } else { Some(None) });
        };
        let Some(n) = self.tried(next) else { return Ok(Some(None)) };
        self.s.says(&thought(&said, "CRÍTICA"));
        if close && n.sheet == v.sheet && !said.to_ascii_lowercase().contains("<svg") {
            let some = self.picked(v, &said, &n.shapes, &parts)?;
            return Ok(Some(some.and_then(|s| self.tried(own(&s, what)))));
        }
        Ok(Some(self.better(&v.seen, &n.seen)?.then_some(n)))
    }

    /// Each change belongs to the part where it is, and each part is judged by itself: a good eye is not lost because the paw got worse.
    /// None when nothing got better.
    fn picked(&self, v: &Version, said: &str, now: &[Shape], parts: &[Frame]) -> Result<Option<String>, Fault> {
        let mut by: BTreeMap<usize, Vec<&str>> = BTreeMap::new();
        for raw in said.split('\n') {
            let Some(m) = rx!(r"(?i)^[\s`*-]*(\d{1,3})\s*(\+)?\s*[:.)]?\s*(?:fora\b|(<(?:path|ellipse|circle|rect|polygon|polyline|line|texto|caixa)\b[^<>]*?/?>))").caps(raw) else { continue };
            let n: usize = group(&m, 1).parse().unwrap_or(0);
            let was = v.shapes.iter().find(|s| m.get(2).is_none() && n > 0 && s.tag == n).map(bounds);
            let one = m.get(3).and_then(|t| {
                let (l, _) = svg::read(&format!("<svg viewBox=\"0 0 {} {}\">{}</svg>", v.sheet.0.round(), v.sheet.1.round(), t.as_str()), 9, &crate::letters::no_faces);
                l.first().map(bounds)
            });
            let at = was.into_iter().chain(one).reduce(|a, b| a.with(&b)).unwrap_or_default();
            let share = |i: &usize| {
                let b = at.cut(&parts[*i]);
                b.w * b.h
            };
            let zone = (0..parts.len()).fold(0, |z, i| if share(&i) > share(&z) { i } else { z });
            by.entry(zone).or_default().push(raw);
        }
        if by.is_empty() {
            return Ok(None);
        }
        let mut o = Dots { wide: 1010, high: by.len() * 410, rgb: vec![GRAY; 1010 * by.len() * 410] };
        for (i, zone) in by.keys().enumerate() {
            o.put(&near(&v.shapes, v.sheet, parts[*zone], (500, 400), false), 0, i * 410);
            o.put(&near(now, v.sheet, parts[*zone], (500, 400), false), 510, i * 410);
            number(&mut o, i + 1, (4, i * 410 + 4), 3, 0xDC_143C, None);
        }
        let answer = self.s.ask(ROWS, &format!("Pedido: {}\nSão {} linhas.", self.what, by.len()), Some(&o), 80)?;
        let votes = rx!(r"(?:\b(\d)\s*[:.)-]?\s*)?\b([AB])\b").all(&answer);
        let mut good = String::new();
        for (i, rows) in by.values().enumerate() {
            let own = votes.iter().rfind(|m| group(m, 1) == (i + 1).to_string());
            let vote = own.or_else(|| votes.first().filter(|m| votes.len() == 1 && m.get(1).is_none()));
            if vote.is_some_and(|m| group(m, 2) == "B") {
                rows.iter().for_each(|r| good.extend([r, "\n"]));
            }
        }
        Ok(if good.is_empty() { None } else { patch(&v.svg, &good) })
    }
}

/// The whole work. looks: how many times it looks at it and tries to do better. to: the size of what it looks at. None: it was stopped.
/// The fault says why there is no drawing.
pub fn make(what: &str, to: (usize, usize), looks: usize, s: &dyn Studio) -> Result<Option<Drawing>, Fault> {
    let (w, small) = (Work { what: tidy(what), to, s }, s.small());
    let what = &w.what;
    let mut best = if small { w.glued(looks)? } else { None };
    let mut study = String::new();
    for _ in 0..if small { 1 } else { 2 } {
        if s.stopped() {
            return Ok(None);
        }
        if best.is_some() {
            break;
        }
        s.says(&format!("Estudando como desenhar {what}"));
        let more = if study.is_empty() { String::new() } else { format!("\n\nO seu estudo já está pronto:\n{study}\n\nNão estude de novo. Escreva agora o bloco <svg> inteiro.") };
        let mut said = s.ask(SYSTEM, &format!("Desenhe: {what}{}{more}", flair::advice(what)), None, if small { 3000 } else { 9000 })?;
        if s.stopped() {
            return Ok(None);
        }
        if !small {
            said = w.rest(said);
        }
        best = w.tried(own(&said, what));
        if best.is_some() {
            s.says(&thought(&said, "ESTUDO"));
        } else if !said.to_ascii_lowercase().contains("<svg") {
            // A light one sometimes stops after the study.
            study = short(said.trim(), 1500);
        }
    }
    if s.stopped() {
        return Ok(None);
    }
    let Some(mut best) = best else { return Err(Fault("A inteligência artificial em uso não conseguiu montar esse desenho com cor.".to_owned())) };
    for i in 0..if small { 0 } else { looks } {
        // What it already has is good enough when nobody answers.
        match w.looked(&best, i > 0) {
            Ok(Some(Some(v))) => best = v,
            Ok(Some(None)) => {}
            Ok(None) | Err(_) => break,
        }
        if s.stopped() {
            break;
        }
    }
    if small && !s.stopped() && !w.known(&best.seen, false)?.0 {
        return Err(Fault("Com a IA deste computador, o desenho com cor saiu irreconhecível. Com uma IA maior, pela internet, sai bem melhor.".to_owned()));
    }
    let mut note = None;
    if !small && looks > 0 && !s.stopped() {
        s.says("Conferindo se dá para reconhecer");
        let mut sure = w.known(&best.seen, true);
        if let Ok((false, saw)) = &sure {
            // One more try, with what somebody else saw in it.
            let text = format!("O pedido: {what}\n\nQuem olhou o seu desenho sem saber o pedido viu só isto: {saw}\nRefaça o que não foi reconhecido e ponha o que faltou, com tamanho e contraste para se ver na hora.\n\nO seu desenho até aqui, uma forma por linha, com o número dela:\n{}{}{AGAIN}", numbered(&best.svg), measured(&best.notes));
            let next = if s.stopped() { Ok(String::new()) } else { s.ask(SYSTEM, &text, Some(&best.seen), 5000) };
            match next {
                Err(e) => sure = Err(e),
                Ok(said) => {
                    if let Some(v) = patch(&best.svg, &said).filter(|_| !s.stopped()).and_then(|n| w.tried(own(&n, what))) {
                        match w.known(&v.seen, true) {
                            Ok((true, saw)) => (best, sure) = (v, Ok((true, saw))),
                            Ok(_) => {}
                            Err(e) => sure = Err(e),
                        }
                    }
                }
            }
        }
        if matches!(sure, Ok((false, _))) {
            note = Some("Mas olhei o resultado sem saber o pedido e não reconheci o que era: não ficou bom. Diga o que mudar que eu mexo nele, ou peça de novo com mais detalhes.".to_owned());
        }
    }
    if s.stopped() {
        return Ok(None);
    }
    Ok(Some(Drawing { shapes: best.shapes, sheet: best.sheet, note }))
}

// ---- over a drawing that is there

/// What goes over the drawing that is there.
#[derive(Debug, Clone, PartialEq)]
pub enum Amended {
    Over(Touch),
    /// The request is another drawing, that has nothing to do with this one.
    Fresh,
    Why(String),
    Stopped,
}

/// The shapes over a picture, 1000 dots wide.
fn over(under: &Dots, l: &[Shape], sheet: Point) -> Dots {
    const MORE: usize = 3;
    let high = ((1000.0 * under.high as f64 / under.wide as f64).round_ties_even() as usize).max(8);
    let small = under.sized(1000, high);
    if l.is_empty() {
        return small;
    }
    let (w, h) = (1000 * MORE, high * MORE);
    let big = Dots { wide: w, high: h, rgb: (0..w * h).map(|i| small.rgb[i / w / MORE * 1000 + i % w / MORE]).collect() };
    let mut c = Canvas::over(big, (w as f32 / sheet.0, h as f32 / sheet.1));
    c.draw(l);
    c.dots.less(MORE)
}

/// Where the drawing is on the sheet, with room around it: seen from near, a whisker is in its place.
fn around(b: &Dots) -> (usize, usize, usize, usize) {
    let mut many: HashMap<Ink, usize> = HashMap::new();
    let (mut paper, mut top) = (0, 0);
    for y in (6..b.high.saturating_sub(6)).step_by(3) {
        for x in (6..b.wide.saturating_sub(6)).step_by(3) {
            let c = b.rgb[y * b.wide + x];
            let n = many.entry(c).or_default();
            *n += 1;
            if *n > top {
                (top, paper) = (*n, c);
            }
        }
    }
    let (mut l, mut t, mut r, mut d) = (b.wide, b.high, 0, 0);
    for y in (6..b.high.saturating_sub(6)).step_by(2) {
        for x in (6..b.wide.saturating_sub(6)).step_by(2) {
            if off(b.rgb[y * b.wide + x], paper) >= 40 {
                (l, t, r, d) = (l.min(x), t.min(y), r.max(x), d.max(y));
            }
        }
    }
    let all = (0, 0, b.wide, b.high);
    if r <= l || d <= t {
        return all;
    }
    let (mx, my) = (((r - l) / 4).max(20), ((d - t) / 4).max(20));
    let (x, y) = (l.saturating_sub(mx), t.saturating_sub(my));
    let (w, h) = ((r + mx).min(b.wide) - x, (d + my).min(b.high) - y);
    if (w * h) as f64 > 0.7 * (b.wide * b.high) as f64 || w < 60 || h < 60 { all } else { (x, y, w, h) }
}

/// The colors that are really there, so that it does not have to guess them.
fn inks(b: &Dots) -> String {
    let mut many: HashMap<Ink, usize> = HashMap::new();
    for y in (1..b.high).step_by(2) {
        for x in (1..b.wide).step_by(2) {
            *many.entry(b.rgb[y * b.wide + x]).or_default() += 1;
        }
    }
    let mut l: Vec<(Ink, usize)> = many.into_iter().filter(|(_, n)| *n >= 4).collect();
    l.sort_by(|a, b| b.1.cmp(&a.1).then(a.0.cmp(&b.0)));
    let mut o: Vec<Ink> = Vec::new();
    for (c, _) in l {
        if o.len() < 14 && o.iter().all(|e| off(*e, c) >= 40) {
            o.push(c);
        }
    }
    o.iter().map(|c| format!("#{c:06X}")).collect::<Vec<_>>().join(" ")
}

fn swap() -> &'static crate::rx::Rx {
    rx!(r"(?im)^[\s`*-]*troca\s+(?:tudo|(\d+)[\s,]+(\d+)[\s,]+(\d+)[\s,]+(\d+))[\s,]+(#[0-9a-f]{6})\b\W*(?:por|para)?\W*(#[0-9a-f]{6})\b")
}

/// One color for another inside a corner of the sheet, as a shape made of the very dots that have it. An eye turns blue and a whisker
/// goes away without a patch over it.
fn swaps(said: &str, under: &Dots, sheet: Point) -> Vec<Shape> {
    let (kx, ky) = (sheet.0 / under.wide as f32, sheet.1 / under.high as f32);
    let mut o = Vec::new();
    for m in swap().all(said) {
        if o.len() == 24 {
            break;
        }
        let n = |i: usize| group(&m, i).parse::<f32>().unwrap_or(9999.0).min(9999.0);
        let v = if m.get(1).is_some() { [n(1), n(2), n(3), n(4)] } else { [0.0, 0.0, 9999.0, 9999.0] };
        let hex = |i: usize| u32::from_str_radix(group(&m, i).trim_start_matches('#'), 16).unwrap_or(0);
        let (a, mut s) = (hex(5), Shape { fill: Some(hex(6)), ..Shape::default() });
        let low = |a: f32, b: f32, k: f32| (a.min(b) / k) as usize;
        let top = |a: f32, b: f32, k: f32, most: usize| ((a.max(b) / k) as usize).min(most - 1);
        for y in low(v[1], v[3], ky)..=top(v[1], v[3], ky, under.high) {
            let (mut from, last) = (None, top(v[0], v[2], kx, under.wide));
            for x in low(v[0], v[2], kx)..=last + 1 {
                if x <= last && off(under.rgb[y * under.wide + x], a) < 70 {
                    from = from.or(Some(x));
                } else if let Some(start) = from.take() {
                    let (l, r, t, d) = ((start as f32 - 0.6) * kx, (x as f32 + 0.6) * kx, (y as f32 - 0.6) * ky, (y as f32 + 1.6) * ky);
                    s.add(vec![(l, t), (r, t), (r, d), (l, d)], true);
                }
            }
        }
        if !s.lines.is_empty() {
            o.push(s);
        }
    }
    o
}

fn listed(said: &str) -> String {
    swap().all(said).iter().map(|m| group(m, 0).trim()).collect::<Vec<_>>().join("\n")
}

/// A background nobody asked for would hide the drawing of the person.
fn only(mut l: Vec<Shape>, sheet: Point, what: &str) -> Vec<Shape> {
    if !rx!(r"\b(?:fundo|background|ceu|cenario|paisagem|sky)\b").hit(&plain(what)) {
        l.retain(|s| {
            let b = bounds(s).cut(&Frame { x: 0.0, y: 0.0, w: sheet.0, h: sheet.1 });
            b.w < sheet.0 * 0.8 || b.h < sheet.1 * 0.8 || s.fill.is_none()
        });
    }
    l
}

/// Before one line is painted: did it come out as asked, and did it spoil nothing? What is wrong, or none.
pub(crate) fn fair(what: &str, was: &Dots, now: &Dots, s: &dyn Studio) -> Result<Option<String>, Fault> {
    let two = beside(was, now, (800, (800 * was.high / was.wide).max(8)), 0);
    let said = s.ask(PROOF, &format!("Pedido: {what}"), Some(&two), 120)?;
    let said = said.trim();
    Ok((!rx!(r"(?i)^\W*sim\b").hit(said)).then(|| short(&rx!(r"(?i)^\W*n[ãa]o\W*").swap(said, ""), 220)))
}

/// Measured, before anybody is asked: a hat does not cover half of the cat. A mask or a coat does, and that is what they are for.
fn spoiled(what: &str, new: &[Shape], under: &Dots, sheet: Point) -> Option<String> {
    if rx!(r"\b(?:cor|cores|pint\w*|color\w*|troc\w*|mud\w*|transform\w*|apag\w*|tir\w*|remov\w*|substitu\w*|refa\w*|cobr\w*|mascara|capacete|elmo|fantasia|roupa|vestid\w*|armadura|capa|casaco|cobertor|manta|mask|helmet|costume|armou?r|clothes|dress|coat|blanket|fundo|paint|change|remove|replace)\b").hit(&plain(what)) {
        return None;
    }
    let part = anatomy::covered(new, under, sheet);
    (part > 0.55).then(|| format!("as formas novas taparam {}% do desenho que já existia; o que entra tem que ser menor e ficar no seu lugar", (part * 100.0).round()))
}

/// Looks at what is on the sheet and draws only what the request adds or changes.
pub fn amend(what: &str, page: &Dots, looks: usize, s: &dyn Studio) -> Amended {
    let (x, y, w, h) = around(page);
    match amend_on(&tidy(what), &page.piece(x, y, w, h), looks, s) {
        Err(e) => Amended::Why(e.0),
        Ok(Amended::Over(t)) => {
            let (pw, ph, w, h) = (page.wide as f32, page.high as f32, w as f32, h as f32);
            let at = Frame { x: (x as f32 + t.at.x * w) / pw, y: (y as f32 + t.at.y * h) / ph, w: t.at.w * w / pw, h: t.at.h * h / ph };
            Amended::Over(Touch { at, ..t })
        }
        Ok(o) => o,
    }
}

/// What is laid over the sheet: the new colors of what is there, and then the new shapes.
struct Layer {
    dyed: Vec<Shape>,
    new: Vec<Shape>,
    sheet: Point,
}

impl Layer {
    fn all(&self) -> Vec<Shape> {
        self.dyed.iter().chain(&self.new).cloned().collect()
    }
}

fn amend_on(what: &str, under: &Dots, looks: usize, s: &dyn Studio) -> Result<Amended, Fault> {
    let high = ((1000.0 * under.high as f64 / under.wide as f64).round_ties_even() as usize).max(8);
    let view = format!("0 0 1000 {high}");
    let rule = SYSTEM.replace("0 0 1000 800", &view).replace(" De 30 a 60 formas,", " De 3 a 30 formas,").replace("tudo dentro da folha, ocupando quase ela toda", "do tamanho certo para o que já está na folha");
    s.says("Olhando o que já está na folha");
    let (sheet, inks) = ((1000.0, high as f32), format!("\nAs cores que estão na folha: {}", inks(under)));
    let with_ruler = |mut d: Dots| {
        let k = (d.wide as f32 / sheet.0, d.high as f32 / sheet.1);
        ruled(&mut d, sheet, 100, k, (0.0, 0.0));
        d
    };
    let old = over(under, &[], sheet);
    let layer = |text: &str, said: &str| {
        let (l, z) = svg::drawn(text, what, &mut Vec::new(), &|n| s.face(n));
        let new = anatomy::lean(only(l, z, what), under, z, anatomy::touching(what));
        let sheet = if new.is_empty() { sheet } else { z };
        Layer { dyed: swaps(said, under, sheet), new, sheet }
    };
    let (mut now, mut svg, mut dyes) = (None, format!("<svg viewBox=\"{view}\"></svg>"), String::new());
    for _ in 0..2 {
        let said = s.ask(&rule, &format!("Pedido: {what}{inks}{AMEND}"), Some(&with_ruler(old.clone())), 6000)?;
        if s.stopped() {
            return Ok(Amended::Stopped);
        }
        if !said.to_ascii_lowercase().contains("<svg") && rx!(r"^\W*NOVO\b").hit(&said) {
            return Ok(Amended::Fresh);
        }
        let l = layer(&said, &said);
        if !l.new.is_empty() || !l.dyed.is_empty() {
            if !l.new.is_empty() {
                svg = svg::only(&said);
            }
            dyes = listed(&said);
            s.says(&thought(&said, "ESTUDO"));
            now = Some(l);
            break;
        }
    }
    let Some(mut now) = now else { return Ok(Amended::Why("Olhei o desenho, mas não consegui montar essa mudança. Não mexi em nada.".to_owned())) };
    let mut best = over(under, &now.all(), now.sheet);
    let mut wrong = None;
    for i in 0.. {
        wrong = match spoiled(what, &now.new, under, now.sheet) {
            Some(w) => Some(w),
            None => match fair(what, &old, &best, s) {
                Ok(w) => w,
                Err(_) => break,
            },
        };
        let Some(why) = wrong.as_ref().filter(|_| i <= looks && !s.stopped()) else { break };
        s.says("Olhando o desenho com olho crítico");
        let dyed = if dyes.is_empty() { String::new() } else { format!("\n\nAs trocas de cor que você fez:\n{dyes}") };
        let text = format!("O pedido: {what}\n\nQuem conferiu disse que ainda não está bom: {why}{dyed}\n\nAs suas formas novas, uma por linha, com o número:\n{}{inks}{OVER}", numbered(&svg));
        let Ok(said) = s.ask(&rule, &text, Some(&with_ruler(best.clone())), 3000) else { break };
        if s.stopped() {
            return Ok(Amended::Stopped);
        }
        let next = patch(&svg, &said);
        let mut l = layer(next.as_ref().unwrap_or(&svg), &said);
        if next.is_none() && l.dyed.is_empty() {
            continue;
        }
        if l.dyed.is_empty() {
            l.dyed.clone_from(&now.dyed);
        }
        if l.dyed.is_empty() && l.new.is_empty() {
            continue;
        }
        let b = over(under, &l.all(), l.sheet);
        s.says(&thought(&said, "CRÍTICA"));
        let two = beside(&best, &b, (600, 480), 10);
        let Ok(vote) = s.ask(JUDGE, &format!("Pedido: {what}"), Some(&two), 60) else { break };
        if rx!(r"^\W*B\b").hit(&vote) {
            (best, now) = (b, l);
            svg = next.unwrap_or(svg);
            dyes = Some(listed(&said)).filter(|d| !d.is_empty()).unwrap_or(dyes);
        }
    }
    if s.stopped() {
        return Ok(Amended::Stopped);
    }
    if wrong.is_some() {
        return Ok(Amended::Why("Tentei montar essa mudança, conferi e não ficou boa, então não mexi no desenho. Me diga de outro jeito, ou uma parte de cada vez.".to_owned()));
    }
    let (l, sheet) = (now.all(), now.sheet);
    let far = |c: Ink| l.iter().flat_map(|s| [s.fill, s.ink]).flatten().map(|d| off(c, d)).min().unwrap_or(i32::MAX);
    let key = [0xFF_00FF, 0x00_FF00, 0x00_FFFF, 0xFF_FF00, 0x00_00FF].into_iter().reduce(|a, b| if far(b) > far(a) { b } else { a }).unwrap_or(0xFF_00FF);
    let at = clean(&l, sheet, key, 16.0).1;
    let side = (at.w / sheet.0 * under.wide as f32).max(at.h / sheet.1 * under.high as f32).min(SIDE as f32).max(24.0);
    let (picture, at) = clean(&l, sheet, key, side);
    Ok(Amended::Over(Touch { picture, at: Frame { x: at.x / sheet.0, y: at.y / sheet.1, w: at.w / sheet.0, h: at.h / sheet.1 }, key: Some(key) }))
}

/// How the sheet would be with that over it.
pub fn laid(under: &Dots, t: &Touch) -> Dots {
    let mut o = under.clone();
    let (w, h) = (under.wide as f32, under.high as f32);
    let near = |v: f32| f64::from(v).round_ties_even() as i64;
    let (x0, y0) = (near(t.at.x * w), near(t.at.y * h));
    let (wide, high) = (near(t.at.w * w).max(1), near(t.at.h * h).max(1));
    for y in y0.max(0)..(y0 + high).min(under.high as i64) {
        for x in x0.max(0)..(x0 + wide).min(under.wide as i64) {
            let of = |v: i64, from: i64, to: i64, size: usize| (((v - from) as f64 + 0.5) * size as f64 / to as f64) as usize;
            let (u, v) = (of(x, x0, wide, t.picture.wide), of(y, y0, high, t.picture.high));
            let c = t.picture.rgb[v.min(t.picture.high - 1) * t.picture.wide + u.min(t.picture.wide - 1)];
            if Some(c) != t.key {
                o.rgb[y as usize * under.wide + x as usize] = c;
            }
        }
    }
    o
}

/// One color from end to end: nothing was drawn on it yet.
pub fn bare(b: &Dots) -> bool {
    let first = b.rgb.first().copied().unwrap_or(WHITE);
    b.rgb.iter().filter(|c| **c == first).count() as f64 >= b.rgb.len() as f64 * 0.995
}
