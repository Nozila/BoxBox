//! What an AI writes when it draws: an `<svg>` with a few kinds of shape and the relations between them in attributes of ours. Reading it
//! is `Artist.Read` of src/Artist.cs; keeping it, with each point where it ended up, is `Album.Write`.
use crate::anatomy;
use crate::grain::{self, bare_text, one_tag, safe};
use crate::letters::Faces;
use crate::rx::{group, rx};
use crate::shapes::{Ink, Point, Shape, Tone};
use crate::vista;
use boxbox_guarda::text::plain;
use std::f64::consts::PI;

/// How many shapes an answer may have.
pub const MOST: usize = 260;
/// The sheet of who does not say.
pub const SHEET: Point = (1000.0, 800.0);

/// Where this is, whatever its letters are. The same place in the text that came.
fn spot(s: &str, what: &str) -> Option<usize> {
    s.as_bytes().windows(what.len()).position(|w| w.eq_ignore_ascii_case(what.as_bytes()))
}

fn last_spot(s: &str, what: &str) -> Option<usize> {
    s.as_bytes().windows(what.len()).rposition(|w| w.eq_ignore_ascii_case(what.as_bytes()))
}

/// The value of an attribute, that comes after a space and between quotes of any kind.
pub fn attr<'t>(tag: &'t str, name: &str) -> Option<&'t str> {
    let b = tag.as_bytes();
    let blank = |i: usize| b.get(i).is_some_and(u8::is_ascii_whitespace);
    let skip = |mut i: usize| {
        while blank(i) {
            i += 1;
        }
        i
    };
    (1..b.len()).filter(|i| blank(i - 1) && b.get(*i..i + name.len()).is_some_and(|w| w.eq_ignore_ascii_case(name.as_bytes()))).find_map(|i| {
        let at = skip(i + name.len());
        let open = skip(at + 1);
        let quote = *b.get(open).filter(|q| b[at] == b'=' && matches!(q, b'"' | b'\''))?;
        let end = b[open + 1..].iter().position(|c| *c == quote)?;
        Some(&tag[open + 1..open + 1 + end])
    })
}

fn real(s: &str) -> Option<f32> {
    s.parse::<f64>().ok().map(|v| v as f32).filter(|v| v.is_finite())
}

/// The number that a text begins with.
fn number(s: Option<&str>) -> Option<f32> {
    real(group(&rx!(r"^\s*([-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?)").caps(s?)?, 1))
}

pub(crate) fn numbers(s: &str) -> Vec<f32> {
    rx!(r"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?").all(s).iter().filter_map(|m| real(group(m, 0))).collect()
}

/// The names of the web for colors, the ones that Windows knows.
const NAMES: &str = "aliceblue:F0F8FF antiquewhite:FAEBD7 aqua:00FFFF aquamarine:7FFFD4 azure:F0FFFF beige:F5F5DC bisque:FFE4C4 black:000000 blanchedalmond:FFEBCD blue:0000FF blueviolet:8A2BE2 brown:A52A2A burlywood:DEB887 cadetblue:5F9EA0 chartreuse:7FFF00 chocolate:D2691E coral:FF7F50 cornflowerblue:6495ED cornsilk:FFF8DC crimson:DC143C cyan:00FFFF darkblue:00008B darkcyan:008B8B darkgoldenrod:B8860B darkgray:A9A9A9 darkgreen:006400 darkkhaki:BDB76B darkmagenta:8B008B darkolivegreen:556B2F darkorange:FF8C00 darkorchid:9932CC darkred:8B0000 darksalmon:E9967A darkseagreen:8FBC8F darkslateblue:483D8B darkslategray:2F4F4F darkturquoise:00CED1 darkviolet:9400D3 deeppink:FF1493 deepskyblue:00BFFF dimgray:696969 dodgerblue:1E90FF firebrick:B22222 floralwhite:FFFAF0 forestgreen:228B22 fuchsia:FF00FF gainsboro:DCDCDC ghostwhite:F8F8FF gold:FFD700 goldenrod:DAA520 gray:808080 green:008000 greenyellow:ADFF2F honeydew:F0FFF0 hotpink:FF69B4 indianred:CD5C5C indigo:4B0082 ivory:FFFFF0 khaki:F0E68C lavender:E6E6FA lavenderblush:FFF0F5 lawngreen:7CFC00 lemonchiffon:FFFACD lightblue:ADD8E6 lightcoral:F08080 lightcyan:E0FFFF lightgoldenrodyellow:FAFAD2 lightgray:D3D3D3 lightgreen:90EE90 lightpink:FFB6C1 lightsalmon:FFA07A lightseagreen:20B2AA lightskyblue:87CEFA lightslategray:778899 lightsteelblue:B0C4DE lightyellow:FFFFE0 lime:00FF00 limegreen:32CD32 linen:FAF0E6 magenta:FF00FF maroon:800000 mediumaquamarine:66CDAA mediumblue:0000CD mediumorchid:BA55D3 mediumpurple:9370DB mediumseagreen:3CB371 mediumslateblue:7B68EE mediumspringgreen:00FA9A mediumturquoise:48D1CC mediumvioletred:C71585 midnightblue:191970 mintcream:F5FFFA mistyrose:FFE4E1 moccasin:FFE4B5 navajowhite:FFDEAD navy:000080 oldlace:FDF5E6 olive:808000 olivedrab:6B8E23 orange:FFA500 orangered:FF4500 orchid:DA70D6 palegoldenrod:EEE8AA palegreen:98FB98 paleturquoise:AFEEEE palevioletred:DB7093 papayawhip:FFEFD5 peachpuff:FFDAB9 peru:CD853F pink:FFC0CB plum:DDA0DD powderblue:B0E0E6 purple:800080 red:FF0000 rosybrown:BC8F8F royalblue:4169E1 saddlebrown:8B4513 salmon:FA8072 sandybrown:F4A460 seagreen:2E8B57 seashell:FFF5EE sienna:A0522D silver:C0C0C0 skyblue:87CEEB slateblue:6A5ACD slategray:708090 snow:FFFAFA springgreen:00FF7F steelblue:4682B4 tan:D2B48C teal:008080 thistle:D8BFD8 tomato:FF6347 turquoise:40E0D0 violet:EE82EE wheat:F5DEB3 white:FFFFFF whitesmoke:F5F5F5 yellow:FFFF00 yellowgreen:9ACD32";

fn paint(s: Option<&str>, none: Option<Ink>) -> Option<Ink> {
    let Some(s) = s else { return none };
    let s = s.trim().to_lowercase();
    if matches!(s.as_str(), "" | "none" | "transparent") {
        return None;
    }
    if let Some(h) = s.strip_prefix('#').filter(|h| h.bytes().all(|b| b.is_ascii_hexdigit())) {
        match h.len() {
            6 => return u32::from_str_radix(h, 16).ok(),
            3 => return u32::from_str_radix(h, 16).ok().map(|v| ((v >> 8) * 0x11) << 16 | ((v >> 4 & 15) * 0x11) << 8 | ((v & 15) * 0x11)),
            _ => {}
        }
    }
    if let Some(m) = rx!(r"^rgb\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$").caps(&s) {
        return Some((1..4).fold(0, |c, i| c << 8 | group(&m, i).parse::<u32>().unwrap_or(0).min(255)));
    }
    NAMES.split(' ').filter_map(|n| n.split_once(':')).find(|(n, _)| *n == s).and_then(|(_, c)| u32::from_str_radix(c, 16).ok()).or(none)
}

fn add(p: &mut Shape, o: Vec<Point>, closed: bool) {
    let good = |q: &Point| q.0.abs() <= 50_000.0 && q.1.abs() <= 50_000.0;
    if (2..=20_000).contains(&o.len()) && o.iter().all(good) {
        p.add(o, closed);
    }
}

/// A path of the web, with capitals (places) and small letters (from where it is).
fn follow(d: &str, p: &mut Shape) {
    let (mut now, mut at, mut first, mut bend, mut last) = (None::<Vec<Point>>, (0.0, 0.0), (0.0, 0.0), (0.0, 0.0), ' ');
    let known = |c: char| "MmLlHhVvCcSsQqTtAaZz".contains(c);
    let mut rest = d.find(known).map_or("", |i| &d[i..]);
    while let Some(c) = rest.chars().next() {
        let end = rest[1..].find(known).map_or(rest.len(), |i| i + 1);
        let n = numbers(&rest[1..end]);
        rest = &rest[end..];
        let (k, near) = (c.to_ascii_uppercase(), c.is_ascii_lowercase());
        if k == 'Z' {
            if let Some(w) = now.take() {
                add(p, w, true);
            }
            (at, last) = (first, 'Z');
            continue;
        }
        let need = match k {
            'H' | 'V' => 1,
            'C' => 6,
            'S' | 'Q' => 4,
            'A' => 7,
            _ => 2,
        };
        for (i, n) in n.chunks_exact(need).enumerate() {
            let (bx, by) = if near { at } else { (0.0, 0.0) };
            if k == 'M' && i == 0 {
                if let Some(w) = now.take() {
                    add(p, w, false);
                }
                at = (n[0] + bx, n[1] + by);
                (first, now, last) = (at, Some(vec![at]), 'M');
                continue;
            }
            let way = now.get_or_insert_with(|| vec![at]);
            let to = match k {
                'H' => (n[0] + bx, at.1),
                'V' => (at.0, n[0] + by),
                _ => (n[need - 2] + bx, n[need - 1] + by),
            };
            // A curve that says only half of itself goes on from the one before it.
            let mirror = |kind: char| if last == kind { (2.0 * at.0 - bend.0, 2.0 * at.1 - bend.1) } else { at };
            match k {
                'C' | 'S' => {
                    let a = if k == 'C' { (n[0] + bx, n[1] + by) } else { mirror('C') };
                    let b = (n[need - 4] + bx, n[need - 3] + by);
                    way.extend(crate::canvas::bezier(at, a, b, to, 16));
                    (bend, last) = (b, 'C');
                }
                'Q' | 'T' => {
                    let a = if k == 'Q' { (n[0] + bx, n[1] + by) } else { mirror('Q') };
                    way.extend((1..=14).map(|j| {
                        let t = j as f32 / 14.0;
                        let u = 1.0 - t;
                        let of = |a: f32, b: f32, c: f32| u * u * a + 2.0 * u * t * b + t * t * c;
                        (of(at.0, a.0, to.0), of(at.1, a.1, to.1))
                    }));
                    (bend, last) = (a, 'Q');
                }
                'A' => {
                    arc(way, at, to, n);
                    last = 'A';
                }
                _ => {
                    way.push(to);
                    last = 'L';
                }
            }
            at = to;
        }
    }
    if let Some(w) = now {
        add(p, w, false);
    }
}

/// The arc of an ellipse between two places, by the rule of the web: how wide, how high, how turned, the long way, and to which side.
fn arc(o: &mut Vec<Point>, a: Point, b: Point, n: &[f32]) {
    let (mut rx, mut ry, large, sweep) = (f64::from(n[0]).abs(), f64::from(n[1]).abs(), n[3] != 0.0, n[4] != 0.0);
    if rx < 0.01 || ry < 0.01 || a == b {
        o.push(b);
        return;
    }
    let (sin, cos) = (f64::from(n[2]) * PI / 180.0).sin_cos();
    let (dx, dy) = (f64::from(a.0 - b.0) / 2.0, f64::from(a.1 - b.1) / 2.0);
    let (x, y) = (cos * dx + sin * dy, cos * dy - sin * dx);
    let over = x * x / (rx * rx) + y * y / (ry * ry);
    if over > 1.0 {
        rx *= over.sqrt();
        ry *= over.sqrt();
    }
    let side = if large == sweep { -1.0 } else { 1.0 };
    let q = ((rx * rx * ry * ry - rx * rx * y * y - ry * ry * x * x) / (rx * rx * y * y + ry * ry * x * x)).max(0.0).sqrt() * side;
    let (cx, cy) = (q * rx * y / ry, -q * ry * x / rx);
    let (mx, my) = (cos * cx - sin * cy + f64::from(a.0 + b.0) / 2.0, sin * cx + cos * cy + f64::from(a.1 + b.1) / 2.0);
    let (t0, t1) = (((y - cy) / ry).atan2((x - cx) / rx), ((-y - cy) / ry).atan2((-x - cx) / rx));
    let mut d = t1 - t0;
    if sweep && d < 0.0 {
        d += 2.0 * PI;
    }
    if !sweep && d > 0.0 {
        d -= 2.0 * PI;
    }
    let many = ((d.abs() * 10.0).ceil() as u32).max(4);
    o.extend((1..=many).map(|i| {
        let t = t0 + d * f64::from(i) / f64::from(many);
        let (u, v) = (rx * t.cos(), ry * t.sin());
        ((mx + cos * u - sin * v) as f32, (my + sin * u + cos * v) as f32)
    }));
}

pub(crate) fn ellipse(cx: f32, cy: f32, rx: f32, ry: f32) -> Vec<Point> {
    (0..48).map(|i| PI * f64::from(i) / 24.0).map(|t| (cx + rx * t.cos() as f32, cy + ry * t.sin() as f32)).collect()
}

fn rectangle(x: f32, y: f32, w: f32, h: f32, r: f32) -> Vec<Point> {
    if r < 1.0 {
        return vec![(x, y), (x + w, y), (x + w, y + h), (x, y + h)];
    }
    let corner = |c: usize| {
        let at = (if c < 2 { x + w - r } else { x + r }, if c == 1 || c == 2 { y + h - r } else { y + r });
        (0..=8).map(move |i| PI * (c as f64 - 1.0 + f64::from(i) / 8.0) / 2.0).map(move |t| (at.0 + r * t.cos() as f32, at.1 + r * t.sin() as f32))
    };
    (0..4).flat_map(corner).collect()
}

/// The `<svg ...>` that a drawing begins with.
fn head(s: &str) -> String {
    rx!("(?i)^<svg[^>]*>").caps(s).map_or(String::new(), |m| group(&m, 0).to_owned())
}

/// The shapes of an answer, as they were written, and the size of the sheet. One that was cut in the middle still gives the shapes that
/// arrived whole.
pub fn read(said: &str, most: usize, faces: Faces) -> (Vec<Shape>, Point) {
    let said = one_tag(said);
    let (mut l, mut sheet) = (Vec::new(), SHEET);
    let Some(from) = spot(&said, "<svg") else { return (l, sheet) };
    let s = &said[from..];
    let s = &s[..spot(s, "</svg").unwrap_or(s.len())];
    let top = head(s);
    let view = numbers(attr(&top, "viewBox").unwrap_or(""));
    let (mut x0, mut y0) = (0.0, 0.0);
    if let [x, y, w, h] = view[..] {
        (x0, y0) = (x, y);
        if w > 10.0 && h > 10.0 && w <= 20_000.0 && h <= 20_000.0 {
            sheet = (w, h);
        }
    }
    let name = |v: Option<&str>| v.map(|v| plain(v).trim_matches([' ', '#']).to_owned()).filter(|v| !v.is_empty());
    let way = attr(&top, "estilo").map(str::to_owned);
    let light = anatomy::light(attr(&top, "luz").unwrap_or(""), sheet);
    let vanish = vista::vanish(attr(&top, "fuga").unwrap_or(""), sheet);
    for (tag, m) in (1..).zip(rx!(r"(?i)<(path|ellipse|circle|rect|polygon|polyline|line|texto|caixa)\b([^<>]*?)/?>").all(s)) {
        if l.len() >= most {
            break;
        }
        let (kind, a) = (group(&m, 1).to_ascii_lowercase(), format!(" {}", group(&m, 2)));
        let get = |k: &str| attr(&a, k);
        let word = |k: &str| name(get(k));
        let yes = |k: &str| word(k).is_some_and(|v| !v.starts_with('n'));
        let n = |k: &str| number(get(k)).unwrap_or(0.0);
        let again = numbers(get("repete").unwrap_or(""));
        let line = kind == "line" || kind == "polyline";
        let width = number(get("stroke-width")).map_or(1.0, |w| w.clamp(0.0, 200.0));
        let mut p = Shape {
            tag,
            light,
            id: word("id"),
            on: word("em"),
            twin: word("par"),
            back: word("atras"),
            tone: word("tom").and_then(|t| [("sombra", Tone::Shade), ("brilho", Tone::Shine)].into_iter().find(|x| x.0 == t).map(|x| x.1)),
            round: match word("volume").as_deref() {
                None => 0,
                Some(v) if v.starts_with('n') => 0,
                Some("suave") => 1,
                Some("brilhante") => 3,
                Some(_) => 2,
            },
            casts: yes("chao"),
            nick: word("nome").or_else(|| word("id")),
            of: word("de"),
            grain: grain::kind(get("textura").unwrap_or("")),
            blend: paint(get("degrade"), None),
            far: word("plano").map_or(0, |v| if v.starts_with("long") { 2 } else { u8::from(v.starts_with("mei")) }),
            free: yes("solto"),
            vanish: (vanish.0 - x0, vanish.1 - y0),
            way: way.clone(),
            again: again.first().map(|n| [*n, again.get(1).copied().unwrap_or(80.0), again.get(2).copied().unwrap_or(0.0), again.get(3).copied().unwrap_or(1.0)]),
            fill: paint(get("fill"), if line { None } else { Some(0) }),
            ink: paint(get("stroke"), None).filter(|_| width > 0.0),
            width,
            ..Shape::default()
        };
        if p.fill.is_none() && p.ink.is_none() {
            continue;
        }
        match kind.as_str() {
            "texto" => {
                let size = if n("font-size") <= 0.0 { 60.0 } else { n("font-size") };
                grain::write(&mut p, &bare_text(get("diz").unwrap_or("")), &grain::Place { at: (n("x"), n("y")), size, anchor: get("text-anchor"), face: get("letra") }, faces);
                p.ink = None;
                p.fill = p.fill.or(Some(0x1F_2433));
            }
            "caixa" => {
                let (w, h) = (n("width"), n("height"));
                if w > 0.0 && h > 0.0 && p.fill.is_some() {
                    let to = p.vanish;
                    l.extend(vista::solid(p, (n("x") - x0, n("y") - y0, w, h), number(get("fundura")).unwrap_or(35.0), to));
                }
                continue;
            }
            "path" => follow(get("d").unwrap_or(""), &mut p),
            "polygon" | "polyline" => add(&mut p, numbers(get("points").unwrap_or("")).as_chunks::<2>().0.iter().map(|q| (q[0], q[1])).collect(), kind == "polygon"),
            "line" => add(&mut p, vec![(n("x1"), n("y1")), (n("x2"), n("y2"))], false),
            "rect" => {
                let (w, h) = (n("width"), n("height"));
                if w <= 0.0 || h <= 0.0 {
                    continue;
                }
                add(&mut p, rectangle(n("x"), n("y"), w, h, n("rx").max(n("ry")).min(w.min(h) / 2.0)), true);
            }
            _ => {
                let (rx, ry) = if kind == "circle" { (n("r"), n("r")) } else { (n("rx"), n("ry")) };
                if rx <= 0.0 || ry <= 0.0 {
                    continue;
                }
                add(&mut p, ellipse(n("cx"), n("cy"), rx, ry), true);
            }
        }
        if !p.lines.is_empty() {
            if x0 != 0.0 || y0 != 0.0 {
                p.bend(|q| (q.0 - x0, q.1 - y0));
            }
            l.push(p);
        }
    }
    (l, sheet)
}

/// The shapes of an answer after the program measured them. What it saw and did not decide alone goes in the notes.
pub fn drawn(said: &str, asked: &str, notes: &mut Vec<String>, faces: Faces) -> (Vec<Shape>, Point) {
    let (l, sheet) = read(said, MOST, faces);
    (anatomy::set(l, sheet, asked, notes), sheet)
}

// ---- the text of a drawing

const TAG: &str = r"<(?:path|ellipse|circle|rect|polygon|polyline|line|texto|caixa)\b[^<>]*?/?>";

/// The shapes one by one, as they were written.
pub fn tags(svg: &str) -> Vec<String> {
    let all = rx!(r"(?i)<(?:path|ellipse|circle|rect|polygon|polyline|line|texto|caixa)\b[^<>]*?/?>").all(svg);
    all.iter().take(MOST).map(|m| rx!(r"\s+").swap(group(m, 0), " ")).collect()
}

/// Each one with its number.
pub fn numbered(svg: &str) -> String {
    (1..).zip(tags(svg)).map(|(i, t)| format!("{i} {t}\n")).collect()
}

/// Only the drawing of an answer, closed even when it was cut.
pub fn only(said: &str) -> String {
    let said = one_tag(said);
    let Some(i) = spot(&said, "<svg") else { return String::new() };
    let s = &said[i..];
    match spot(s, "</svg>").filter(|j| *j > 0) {
        Some(j) => s[..j + 6].to_owned(),
        None => s.rfind("/>").map_or(String::new(), |j| format!("{}</svg>", &s[..j + 2])),
    }
}

/// The answer ended before the drawing did: the service has a limit of size, and says nothing when it is reached.
pub fn cut(said: &str) -> bool {
    spot(said, "<svg").is_some() && spot(said, "</svg>").is_none() && !tags(&only(said)).is_empty()
}

/// More shapes at the end of a drawing.
pub fn longer(svg: &str, more: &[String]) -> String {
    format!("{}{}</svg>", &svg[..last_spot(svg, "</svg>").unwrap_or(svg.len())], more.concat())
}

/// The same drawing with only what it asked to change. None when it asked for nothing. The numbers are the ones it saw, whatever the
/// order it answers in.
pub fn patch(svg: &str, said: &str) -> Option<String> {
    let said = one_tag(said);
    if spot(&said, "<svg").is_some() {
        return Some(only(&said));
    }
    let mut l = tags(svg);
    let (mut after, mut any) = (vec![String::new(); l.len() + 1], false);
    let row = {
        static R: std::sync::LazyLock<crate::rx::Rx> = std::sync::LazyLock::new(|| crate::rx::Rx::new(&format!(r"(?i)^[\s`*-]*(\d{{1,3}})\s*(\+)?\s*[:.)]?\s*(?:(fora)\b|({TAG}))")));
        &*R
    };
    for m in said.split('\n').filter_map(|raw| row.caps(raw)) {
        let (Some(n), more) = (group(&m, 1).parse::<usize>().ok().filter(|n| *n <= l.len()), m.get(2).is_some()) else { continue };
        if n == 0 && !more {
            continue;
        }
        any = true;
        match (m.get(3).is_some(), more) {
            (true, true) => {}
            (true, false) => l[n - 1].clear(),
            (false, true) => after[n].push_str(group(&m, 4)),
            (false, false) => group(&m, 4).clone_into(&mut l[n - 1]),
        }
    }
    any.then(|| {
        let mut o = head(svg) + &after[0];
        for (t, a) in l.iter().zip(&after[1..]) {
            o.push_str(t);
            o.push_str(a);
        }
        o + "</svg>"
    })
}

/// A number with two places at most.
fn short(v: f32) -> String {
    let s = format!("{:.2}", (f64::from(v) * 100.0).round_ties_even() / 100.0);
    let s = s.trim_end_matches('0').trim_end_matches('.');
    if s == "-0" { "0".to_owned() } else { s.to_owned() }
}

/// The shapes after everything was measured, with each point where it ended up: read again, they are the same drawing, dot by dot.
pub fn write(l: &[Shape], sheet: Point) -> String {
    let way = l.first().and_then(|s| s.way.as_ref()).map_or(String::new(), |w| format!(" estilo=\"{w}\""));
    let mut b = format!("<svg viewBox=\"0 0 {} {}\"{way}>", short(sheet.0), short(sheet.1));
    let hex = |c: Option<Ink>| c.map_or("none".to_owned(), |c| format!("#{c:06X}"));
    for s in l {
        b.push_str("<path");
        let mut put = |k: &str, v: Option<&str>| {
            if let Some(v) = v.filter(|v| !v.is_empty()) {
                b.push_str(&format!(" {k}=\"{}\"", v.replace(['"', '<', '>'], "")));
            }
        };
        put("id", s.id.as_deref());
        put("nome", s.nick.as_deref().filter(|_| s.nick != s.id));
        put("em", s.on.as_deref());
        put("de", s.of.as_deref());
        put("tom", s.tone.map(|t| if t == Tone::Shade { "sombra" } else { "brilho" }));
        put("volume", [None, Some("suave"), Some("redondo"), Some("brilhante")][usize::from(s.round.min(3))]);
        put("chao", s.casts.then_some("sim"));
        put("solto", s.free.then_some("sim"));
        put("textura", s.grain);
        put("degrade", s.blend.map(|c| hex(Some(c))).as_deref());
        put("sol", Some(&format!("{} {}", short(s.light.0 * 100.0), short(s.light.1 * 100.0))));
        if s.vanish != (0.0, 0.0) {
            put("foge", Some(&format!("{} {}", short(s.vanish.0), short(s.vanish.1))));
        }
        put("escrito", s.text.as_deref().map(safe).as_deref());
        put("fill", Some(&hex(s.fill)));
        if s.ink.is_some() {
            put("stroke", Some(&hex(s.ink)));
            put("stroke-width", Some(&short(s.width)));
        }
        b.push_str(" d=\"");
        for (w, closed) in s.lines.iter().zip(&s.closed) {
            for (j, p) in w.iter().enumerate() {
                b.push_str(&format!("{}{} {}", if j == 0 { 'M' } else { 'L' }, short(p.0), short(p.1)));
            }
            if *closed {
                b.push('Z');
            }
        }
        b.push_str("\"/>\n");
    }
    b + "</svg>"
}

/// A drawing that was kept.
pub fn kept(svg: &str) -> (Vec<Shape>, Point) {
    let (mut l, sheet) = read(svg, 2000, &crate::letters::no_faces);
    let tags = rx!(r"<path\b[^<>]*>").all(svg);
    let pair = |s: Option<&str>| s.and_then(|s| s.split_once(' ')).and_then(|(x, y)| Some((real(x)?, real(y)?)));
    for s in &mut l {
        let Some(t) = s.tag.checked_sub(1).and_then(|i| tags.get(i)).map(|m| group(m, 0)) else { continue };
        if let Some(p) = pair(attr(t, "sol")) {
            s.light = (p.0 / 100.0, p.1 / 100.0);
        }
        if let Some(p) = pair(attr(t, "foge")) {
            s.vanish = p;
        }
        if let Some(said) = attr(t, "escrito") {
            s.text = Some(bare_text(said));
        }
    }
    (l, sheet)
}
