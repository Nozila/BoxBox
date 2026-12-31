//! The same cases as the C#, read from the same files by src/TestsAgent.cs. What passes here and not there, or the other way
//! round, is a difference between the two.
use boxbox_agente::clock::{self, Moment, Remind};
use boxbox_agente::done::{self, Case, Proof, YesNo};
use boxbox_agente::form::{self, Form};
use boxbox_agente::json::Json;
use boxbox_agente::news;
use boxbox_agente::places::{self, Place};
use boxbox_agente::reflex::{self, Home};
use boxbox_agente::routine::{self, Routine};
use boxbox_agente::{counsel, knobs, moments, played, porter, yonder, compass, aim, stores, term};
use boxbox_agente::{agent, amid, deed, dross, guide, haste, lesson, vigil, which, album, anatomy, apps, artist, canvas, chat, checks, collage, cook, counted, course, craft, cutout, deck, detour, diary, direct, easel, english, facts, flair, fluent, gauge, gifts, goals, grain, hope, house, inquiry, keen, kit, landed, lang, letters, lists, mailman, mcp, method, mind, money, native, near, page, papers, parts, photo, post, preview, prices, proof, proofs, quota, ranks, rather, recall, redraw, retouch, runner, sequel, shapes, shelf, sight, steps, strokes, sums, svg, talk, tasks, tools, twice, veil, voice, yard};
use boxbox_guarda::guard::{judge, presses, Area, Question, Sight, Spot, Step};

/// `\n`, `\r`, `\t`, `\\` and `\uXXXX`.
fn unescaped(s: &str) -> String {
    let (mut out, mut c) = (String::new(), s.chars());
    while let Some(x) = c.next() {
        if x != '\\' {
            out.push(x);
            continue;
        }
        match c.next() {
            Some('n') => out.push('\n'),
            Some('r') => out.push('\r'),
            Some('t') => out.push('\t'),
            Some('u') => {
                let code: String = c.by_ref().take(4).collect();
                out.extend(u32::from_str_radix(&code, 16).ok().and_then(char::from_u32));
            }
            Some(other) => out.push(other),
            None => {}
        }
    }
    out
}

/// "campo:Nome = Ana [senha] (não dá)": the kind, the name, the value, the mark and whether it is off.
fn spot(p: &str) -> Spot {
    let (kind, rest) = p.split_once(':').expect("kind:name");
    let (rest, off) = rest.strip_suffix(" (não dá)").map_or((rest, false), |n| (n, true));
    let marked = rest.strip_suffix(']').and_then(|r| r.rsplit_once(" ["));
    let (rest, mark) = marked.map_or((rest, None), |(r, m)| (r, Some(m.to_owned())));
    let (name, value) = rest.split_once(" = ").unwrap_or((rest, ""));
    Spot { kind: kind.to_owned(), name: name.to_owned(), value: value.to_owned(), mark, off, ..Spot::default() }
}

/// "Bia, 6 anos|Altura: 90": the lines of the screens before.
fn rows_of(s: &str) -> std::collections::HashSet<String> {
    s.split('|').filter(|l| !l.is_empty()).map(str::to_owned).collect()
}

/// "Título|botão:Sair|item:Som (não dá)": a window, with the things on it. "" is no window. What comes after "+Título" is in
/// another window of the same program, and after "~Título" in one of another program.
fn window(s: &str) -> Option<Sight> {
    let mut parts = s.split('|');
    let title = parts.next().filter(|t| !t.is_empty())?;
    let one = |app: &str, title: &str| Sight { app: app.to_owned(), title: title.to_owned(), ..Sight::default() };
    let mut main = one("app.exe", title);
    for p in parts {
        let side = match p.chars().next() {
            Some('+') => one("app.exe", &p[1..]),
            Some('~') => one("outro.exe", &p[1..]),
            _ => {
                main.sides.last_mut().map_or(&mut main.spots, |w| &mut w.spots).push(spot(p));
                continue;
            }
        };
        let window = main.sides.len() as u64 + 1;
        main.sides.push(Sight { kin: p.starts_with('+'), deep: 1, window, ..side });
    }
    Some(main)
}

/// "x y w h;x y w h": where each thing is, the ones of the windows beside included.
fn placed(mut w: Sight, places: &str) -> Sight {
    let Sight { spots, sides, .. } = &mut w;
    let all = spots.iter_mut().chain(sides.iter_mut().flat_map(|s| &mut s.spots));
    for (x, p) in all.zip(places.split(';').filter(|p| !p.is_empty())) {
        let n: Vec<i32> = p.split(' ').map(|n| n.parse().expect("a number")).collect();
        x.place = Area { x: n[0], y: n[1], w: n[2], h: n[3] };
    }
    w
}

/// The first screen of all, "" when there was none.
fn start(s: &str) -> Option<&str> {
    Some(s).filter(|s| !s.is_empty())
}

/// "menu:Exibir|item:Som": what was seen on the screens before.
fn seen_before(s: &str) -> Vec<Place> {
    let pair = |p: &str| p.split_once(':').map(|(a, b)| (a.to_owned(), b.to_owned())).expect("kind:name");
    s.split('|').map(pair).collect()
}

/// "sim", "não" or "" for what was not said.
fn maybe(s: &str) -> Option<bool> {
    (!s.is_empty()).then(|| s == "sim")
}

fn tells(b: Option<bool>) -> String {
    b.map_or("não sei", |b| if b { "sim" } else { "não" }).to_owned()
}

fn yes(b: bool) -> Option<String> {
    Some(if b { "sim" } else { "não" }.to_owned())
}

fn moment(s: &str) -> Moment {
    Moment::parse(s).expect("yyyy-mm-dd hh:mm")
}

fn stamp(m: Moment) -> String {
    let (y, mo, d) = m.date();
    let s = m.seconds_of_day();
    format!("{y:04}-{mo:02}-{d:02} {:02}:{:02}", s / 3600, s % 3600 / 60)
}

fn rounded(x: f64) -> String {
    let s = format!("{x:.3}");
    let s = s.trim_end_matches('0').trim_end_matches('.');
    let s = if s == "-0" { "0" } else { s };
    s.to_owned()
}

fn labelled(s: String, label: Option<String>) -> String {
    label.map_or(s.clone(), |l| format!("{s} {l}"))
}

fn timer(text: &str) -> Option<String> {
    Some(match clock::parse(text)? {
        clock::Order::Timer { seconds, label } => labelled(format!("timer {seconds}"), label),
        clock::Order::Alarm { hour, minute, tomorrow, label } => {
            labelled(format!("alarm {hour}:{minute}{}", if tomorrow { " +" } else { "" }), label)
        }
        clock::Order::CancelTimer => "cancel-timer".to_owned(),
        clock::Order::CancelAlarm => "cancel-alarm".to_owned(),
        clock::Order::Status => "status".to_owned(),
    })
}

fn shopping(text: &str) -> Option<String> {
    Some(match lists::parse(text)? {
        lists::Order::Add(l) => format!("add {}", l.join(",")),
        lists::Order::Remove(l) => format!("remove {}", l.join(",")),
        lists::Order::Read => "read".to_owned(),
        lists::Order::Clear => "clear".to_owned(),
    })
}

const PERIODS: [(&str, money::Period); 5] = [
    ("today", money::Period::Today),
    ("yesterday", money::Period::Yesterday),
    ("week", money::Period::Week),
    ("month", money::Period::Month),
    ("lastMonth", money::Period::LastMonth),
];

fn spending(text: &str) -> Option<String> {
    Some(match money::parse(text)? {
        money::Order::Spend { value, title, group } => format!("spend {} {title} {group}", value.normalize()),
        money::Order::Earn { value, title } => format!("earn {} {title} Entrada", value.normalize()),
        money::Order::Sum { period, group } => {
            let name = PERIODS.iter().find(|p| p.1 == period).map_or("", |p| p.0);
            labelled(format!("sum {name}"), group.map(str::to_owned))
        }
        money::Order::Undo => "undo".to_owned(),
        money::Order::Budget(v) => format!("budget {}", v.normalize()),
    })
}

fn sum(text: &str) -> Option<String> {
    let a = sums::solve(text)?;
    Some(match a.right {
        Some(true) => a.line + " (certo)",
        Some(false) => a.line + " (errado)",
        None => a.line,
    })
}

fn taken(text: &str, now: Moment) -> String {
    let mut t = talk::read(text);
    let (day, timed) = clock::take(&mut t, now);
    let when = day.map_or("nada".to_owned(), stamp);
    format!("{when} {} [{}]", if timed { "com hora" } else { "sem hora" }, talk::join(&t, 0, t.len()))
}

/// The invented computer of rotinas.txt. The C# has the same one.
fn home(mind: bool) -> Home {
    let apps = ["Steam", "Discord", "Calculator", "Notepad", "Settings", "Google Chrome"].map(str::to_owned).to_vec();
    Home { apps, mind, windows: true, ..Home::default() }
}

fn way(l: Option<Vec<steps::Line>>) -> Option<String> {
    l.map(|l| l.iter().map(ToString::to_string).collect::<Vec<_>>().join("; "))
}

fn parsed(steps: &str) -> Vec<steps::Line> {
    steps.lines().map(|l| steps::Line::parse(l).expect("a step")).collect()
}

/// A window with a size, for who looks at the picture of it.
fn pictured(w: Sight, places: &str) -> Sight {
    Sight { place: Area { x: 0, y: 0, w: 1000, h: 1000 }, ..placed(w, places) }
}

/// The conversations with who looks at the screen, one for each time it was asked: the role and the parts of each message.
fn looked(request: &str, w: &Sight, note: &str, times: &str) -> Vec<Vec<String>> {
    let (mut n, mut all) = (native::Native::default(), Vec::new());
    for _ in 0..times.parse().expect("a number") {
        let mut ask = |l: &[native::Message]| {
            let part = |p: &native::Part| match p {
                native::Part::Text(t) => t.clone(),
                native::Part::Picture(_) => "imagem".to_owned(),
            };
            all.push(l.iter().map(|m| format!("{}: {}", m.role, m.parts.iter().map(part).collect::<Vec<_>>().join(" + "))).collect());
            Ok("<think>x</think>\nAction: Click \"Desligar\".\n".to_owned())
        };
        n.next(request, w, None, note, &mut ask).expect("an answer");
    }
    all
}

/// "640x200 FFFFFF;r 10 10 90 50 D8342B;c 300 90 40 2F6FD0;l 0 0 90 90 4 000000;g;n": the size and the paper, then rectangles, circles
/// and lines, a light that grows to the right, and noise.
fn drawing(s: &str) -> easel::Dots {
    let mut parts = s.split(';');
    let (size, paper) = parts.next().and_then(|p| p.split_once(' ')).expect("size and paper");
    let (wide, high) = size.split_once('x').map(|(w, h)| (w.parse().expect("wide"), h.parse().expect("high"))).expect("a size");
    let mut d = easel::Dots { wide, high, rgb: vec![u32::from_str_radix(paper, 16).expect("a color"); wide * high] };
    for p in parts {
        over(&mut d, p);
    }
    d
}

fn over(d: &mut easel::Dots, shape: &str) {
    let p: Vec<&str> = shape.split(' ').collect();
    let n: Vec<i64> = p[1..p.len().max(2) - 1].iter().map(|n| n.parse().expect("a number")).collect();
    let ink = u32::from_str_radix(p[p.len() - 1], 16).unwrap_or(0);
    for (i, dot) in d.rgb.iter_mut().enumerate() {
        let (x, y) = ((i % d.wide) as i64, (i / d.wide) as i64);
        let lighter = |by: i64| [16, 8, 0].iter().fold(0, |c, s| c << 8 | (i64::from(*dot >> s & 255) + by).clamp(0, 255) as u32);
        let inside = match p[0] {
            "g" => {
                *dot = lighter(x * 60 / d.wide as i64);
                false
            }
            "n" => {
                *dot = lighter((x * 7 + y * 13) % 9 - 4);
                false
            }
            "r" => x >= n[0] && y >= n[1] && x < n[0] + n[2] && y < n[1] + n[3],
            "c" => (x - n[0]).pow(2) + (y - n[1]).pow(2) <= n[2] * n[2],
            "l" => {
                let (vx, vy, ux, uy) = (n[2] - n[0], n[3] - n[1], x - n[0], y - n[1]);
                let (long, along, side) = (vx * vx + vy * vy, vx * ux + vy * uy, vx * uy - vy * ux);
                along >= 0 && along <= long && 4 * side * side <= n[4] * n[4] * long
            }
            other => panic!("no shape {other}"),
        };
        if inside {
            *dot = ink;
        }
    }
}

fn planned(s: &str, key: &str, covered: &str) -> easel::Easel {
    easel::plan(&drawing(s), u32::from_str_radix(key, 16).ok(), covered == "coberta").expect("a plan")
}

/// Every coat: the width, the color and how many lines, or how many pours. The number at the end changes when one point does.
fn coats(e: &easel::Easel) -> String {
    let mut sum = 2_166_136_261_u32;
    let mut add = |v: i32| sum = (sum ^ v as u32).wrapping_mul(16_777_619);
    let mut said = Vec::new();
    for c in &e.coats {
        c.lines.iter().flatten().for_each(|v| add(*v));
        for p in &c.pours {
            add(p.x as i32);
            add(p.y as i32);
            add(p.reach.iter().filter(|r| **r).count() as i32);
        }
        said.push(format!("{} {:06X} {}{}", c.width, c.ink, c.lines.len(), if c.pours.is_empty() { String::new() } else { format!(" balde {}", c.pours.len()) }));
    }
    format!("{}x{} {} {} | {} | {sum}", e.wide, e.high, e.count(), e.full(), said.join("; "))
}

/// Each pour, over what was painted before it: is the place closed in the screen with this over it, and did it come out well?
fn pours(mut e: easel::Easel, patch: &str) -> String {
    let (all, mut said) = (std::mem::take(&mut e.coats), Vec::new());
    for c in all {
        let mut was = e.show(0xFF_FFFF);
        let poured = !c.pours.is_empty();
        e.coats.push(c.clone());
        if poured {
            let mut now = e.show(0xFF_FFFF);
            for p in patch.split(';').filter(|p| !p.is_empty()) {
                over(&mut was, p);
            }
            let shut: Vec<&str> = c.pours.iter().map(|p| if e.closed(p, &was, 1.0, (0, 0)) { "sim" } else { "não" }).collect();
            let before = e.poured(&c, &was, &was, 1.0, (0, 0));
            let after = e.poured(&c, &was, &now, 1.0, (0, 0));
            over(&mut now, "r 0 0 60 60 123456");
            said.push(format!("{} {} {} {}", shut.join(" "), before as i32, after as i32, e.poured(&c, &was, &now, 1.0, (0, 0)) as i32));
        }
    }
    said.join("; ")
}

/// "boné|cabeca|C6413A||0|solta,3|360 380 500 210 640 380": the name, what it is on, the inside, the line, how thick it is, what is said
/// of it, and its points.
fn piece(s: &str) -> shapes::Shape {
    let p: Vec<&str> = s.split('|').collect();
    let text = |i: usize| Some(p[i].to_owned()).filter(|t| !t.is_empty());
    let ink = |i: usize| u32::from_str_radix(p[i], 16).ok();
    let n: Vec<f32> = p[6].split(' ').map(|n| n.parse().expect("a number")).collect();
    let says = |what: &str| p[5].split(',').any(|m| m == what);
    let tag = p[5].split(',').find_map(|m| m.parse().ok()).unwrap_or(0);
    let (fill, line) = (ink(2), ink(3));
    let points = n.chunks(2).map(|p| (p[0], p[1])).collect();
    let (width, free, casts) = (p[4].parse().unwrap_or(0.0), says("solta"), says("pisa"));
    shapes::Shape { lines: vec![points], closed: vec![fill.is_some()], id: text(0), on: text(1), fill, ink: line, width, text: says("texto").then(|| "x".to_owned()), free, casts, tag, ..shapes::Shape::default() }
}

fn lifted(drawing: &str, asked: &str, only: &str) -> String {
    let mut l: Vec<shapes::Shape> = drawing.split(';').map(piece).collect();
    let these: Vec<usize> = (0..l.len()).filter(|i| only.split(',').any(|n| l[*i].id.as_deref() == Some(n))).collect();
    let field = shapes::Frame { x: 0.0, y: 0.0, w: 1000.0, h: 800.0 };
    let notes = veil::lift(&mut l, (1000.0, 800.0), field, if only.is_empty() { None } else { Some(&these) }, asked);
    let tenth = |v: f32| (f64::from(v) * 10.0).floor();
    let one = |s: &shapes::Shape| {
        let b = s.frame();
        format!("{} {} {} {} {}", s.id.as_deref().unwrap_or("-"), tenth(b.x), tenth(b.y), tenth(b.w), tenth(b.h))
    };
    l.iter().map(one).chain(notes).collect::<Vec<_>>().join("; ")
}

fn wanted(w: &retouch::Want) -> String {
    let color = |c: Option<u32>| c.map_or("-".to_owned(), |c| format!("{c:06X}"));
    let text = |s: Option<&str>| s.unwrap_or("-").to_owned();
    let marks = [(w.all, " todos"), (w.new, " novo")].iter().filter(|m| m.0).map(|m| m.1).collect::<String>();
    format!("{:?} [{}] [{}] {} [{}] {} {} {} {}{marks}", w.kind, w.what, w.named, text(w.place), text(w.on.as_deref()), color(w.ink), color(w.from), rounded(f64::from(w.much)), w.many)
}

/// None is "nada" in the files.
/// Each piece with its colors, its relations and where it is, in tenths; then what was said about them.
fn listed(l: &[shapes::Shape], notes: Vec<String>) -> String {
    let tenth = |v: f32| (f64::from(v) * 10.0).floor();
    let hex = |c: Option<u32>| c.map_or("-".to_owned(), |c| format!("{c:06X}"));
    let one = |s: &shapes::Shape| {
        let b = s.frame();
        let mut o = format!("{} {} {}", s.id.as_deref().unwrap_or("-"), hex(s.fill), hex(s.ink));
        if s.ink.is_some() {
            o += &format!(" {}", tenth(s.width));
        }
        for (k, v) in [("em", &s.on), ("atrás", &s.back), ("de", &s.of)] {
            o += &v.as_ref().map_or(String::new(), |v| format!(" {k} {v}"));
        }
        o += &s.grain.map_or(String::new(), |g| format!(" {g}"));
        o += &s.blend.map_or(String::new(), |c| format!(" até {}", hex(Some(c))));
        format!("{o} [{} {} {} {}] {}", tenth(b.x), tenth(b.y), tenth(b.w), tenth(b.h), s.lines.iter().map(Vec::len).sum::<usize>())
    };
    l.iter().map(one).chain(notes).collect::<Vec<_>>().join("; ")
}

/// The colors of these places of the sheet, when the drawing is ready to become strokes.
fn colors(svg: &str, places: &str) -> String {
    let (l, sheet) = svg::drawn(svg, "", &mut Vec::new(), &letters::no_faces);
    let (d, at) = canvas::clean(&l, sheet, shapes::WHITE, easel::SIDE as f32);
    let k = d.wide as f32 / at.w;
    let color = |p: &str| {
        let n: Vec<f32> = p.split(' ').map(|n| n.parse().expect("a number")).collect();
        let (x, y) = (((n[0] - at.x) * k) as usize, ((n[1] - at.y) * k) as usize);
        format!("{:06X}", d.rgb[y.min(d.high - 1) * d.wide + x.min(d.wide - 1)])
    };
    format!("{}x{} {}", d.wide, d.high, places.split(';').map(color).collect::<Vec<_>>().join(" "))
}

/// An AI that was invented: what it answers, by what it is asked.
struct Told<'a>(&'a str, &'a str, &'a str);

impl artist::Studio for Told<'_> {
    fn small(&self) -> bool {
        false
    }

    fn ask(&self, rule: &str, _: &str, _: Option<&easel::Dots>, _: usize) -> Result<String, boxbox_agente::mind::Fault> {
        let of = [("Você olha", self.0), ("Você diz onde", self.1), ("Você confere", "Sim")];
        Ok(of.iter().find(|(start, _)| rule.starts_with(start)).map_or(self.2, |(_, said)| said).to_owned())
    }
}

/// Where it goes, in parts of ten thousand of the sheet, and the color that is left out.
fn painted(t: Option<&retouch::Touch>) -> String {
    let Some(t) = t else { return "igual".to_owned() };
    let n = |v: f32| (f64::from(v) * 10_000.0).round_ties_even();
    format!("{} {} {} {} {}", n(t.at.x), n(t.at.y), n(t.at.w), n(t.at.h), t.key.map_or("-".to_owned(), |k| format!("{k:06X}")))
}

fn remade(a: &[String], dots: bool) -> Option<String> {
    let s = |i: usize| a.get(i).map_or("", String::as_str);
    let (shapes, sheet) = svg::drawn(s(0), s(1), &mut Vec::new(), &letters::no_faces);
    let frame = |x: f32, y: f32, w: f32, h: f32| shapes::Frame { x, y, w, h };
    let f = album::Leaf { what: s(1).to_owned(), shapes, sheet, area: frame(0.0, 0.0, 1000.0, 800.0), part: frame(0.05, 0.05, 0.9, 0.9) };
    let page = f.draw(&f.shapes, 1000, 700, shapes::WHITE);
    Some(match redraw::remade(&f, s(2), &page, &Told(s(3), s(4), s(5)))? {
        Err(why) => why,
        Ok(n) if dots => painted(redraw::between(&f, &n, &page, true, false).as_ref()),
        Ok(n) => listed(&n.shapes, Vec::new()),
    })
}

/// Each step with what it caused after " > "; the first word is the kind of the thing, when it is one of the screen, and its place.
fn again(request: &str, before: &str, steps: &str) -> String {
    use boxbox_agente::steps::Line;
    let (mut twice, mut done, mut told, mut field) = (twice::Twice::new(request), Vec::new(), Vec::new(), String::new());
    let mut says = |line: &str| {
        let (step, caused) = line.split_once(" > ").map_or((line, None), |(s, c)| (s, Some(c)));
        let (thing, step) = step.split_once('#').expect("a kind");
        let s = Line::parse(step).expect("a step");
        let at = thing.split_once(',').map(|(kind, x)| Spot { kind: kind.to_owned(), name: s.target.clone(), place: Area { x: x.parse().expect("a place"), y: 50, w: 0, h: 0 }, ..Spot::default() });
        match twice.stops(&s, at.as_ref(), (&done, &told), &field, before) {
            Some(twice::Stop::Ask(why)) => return why,
            Some(twice::Stop::Told(_)) => return "não".to_owned(),
            None => {}
        }
        if let Some(at) = at.as_ref().filter(|_| matches!(s.verb.as_str(), "clicar" | "escrever")) {
            field.clone_from(&at.name);
        }
        done.push(s.clone());
        told.push(caused.map_or_else(|| step.to_owned(), |c| format!("{step} => {c}")));
        twice.did(&s, at.as_ref(), (&done, &told), &field);
        "vai".to_owned()
    };
    steps.split(" ;; ").map(&mut says).collect::<Vec<_>>().join("; ")
}

fn answer(what: &str, a: &[String]) -> Option<String> {
    let s = |i: usize| a.get(i).map_or("", String::as_str);
    let past = |list: &str| {
        let l: Vec<String> = list.split('|').map(str::to_owned).collect();
        move |n: &str| l.iter().any(|x| x == n)
    };
    let step = |i: usize| Step { verb: s(i).to_owned(), target: s(i + 1).to_owned(), ..Step::default() };
    let steps_of = |list: &str| -> Vec<Step> {
        let one = |x: &str| x.split_once(' ').map(|(v, t)| Step { verb: v.to_owned(), target: t.to_owned(), ..Step::default() });
        list.split('|').filter_map(one).collect()
    };
    let screen = |i: usize| window(s(i)).expect("a window");
    let day = moment("2026-12-29 12:00");
    match what {
        "foto" => {
            let d = photo::read(&album::unbase64(s(0)).expect("base64"))?;
            let dots = (0..d.high).step_by(4).flat_map(|y| (0..d.wide).step_by(3).map(move |x| y * d.wide + x));
            Some(dots.fold(format!("{}x{}", d.wide, d.high), |o, i| format!("{o} {:06X}", d.rgb[i])))
        }
        "fundo tirado" => cutout::clear(&drawing(s(0))).map(|c| {
            let sum = c.argb.iter().fold(0_u32, |s, v| s.wrapping_mul(31).wrapping_add(*v));
            let row = &c.argb[c.high / 2 * c.wide..(c.high / 2 + 1) * c.wide];
            row.iter().step_by(3).fold(format!("{}x{} {} {sum}", c.wide, c.high, (c.gone * 10_000.0).round_ties_even()), |o, v| format!("{o} {v:08X}"))
        }),
        "vale uma vez só" => yes(twice::lasting(s(0))),
        "pediu várias vezes" => yes(twice::many(s(0))),
        "duas vezes" => Some(again(s(0), s(1), s(2))),
        "número coberto" => Some(twice::covered(s(0))),
        "quer tirar o fundo" => yes(cutout::wanted(s(0))),
        "o que desenhar" => artist::asked(s(0)),
        "quantos riscos" => coats(&planned(s(0), s(1), s(2))).split('|').next().map(|c| c.trim().to_owned()),
        "riscos" => Some(coats(&planned(s(0), s(1), s(2)))),
        "desenho lido" => Some(listed(&svg::read(s(0), svg::MOST, &letters::no_faces).0, Vec::new())),
        "desenho medido" => {
            let mut notes = Vec::new();
            let (l, _) = svg::drawn(s(0), s(1), &mut notes, &letters::no_faces);
            Some(listed(&l, notes))
        }
        "desenho corrigido" => svg::patch(s(0), s(1)),
        "cores do desenho" => Some(colors(s(0), s(1))),
        "letras exatas" => Some(grain::exact(s(0), s(1))),
        "palavras pedidas" => Some(grain::wanted(s(0)).join("|")).filter(|w| !w.is_empty()),
        "material" => grain::kind(s(0)).map(str::to_owned),
        "jeito do desenho" => Some(flair::of(s(0)).to_owned()),
        "peças mudadas" => remade(a, false),
        "onde pinta de novo" => remade(a, true),
        "desenho de fora" => {
            let past = redraw::Past { pages: &[], before: None };
            Some(match redraw::change(s(1), &drawing(s(0)), &past, true, &Told(s(2), "", ""))? {
                Err(why) => why,
                Ok(c) => painted(Some(&c.touch)),
            })
        }
        "desenho guardado" => {
            let (l, z) = svg::drawn(s(0), "", &mut Vec::new(), &letters::no_faces);
            let o = svg::write(&l, z);
            let (l, z) = svg::kept(&o);
            Some(if svg::write(&l, z) == o { o } else { "outro".to_owned() })
        }
        "recortes" => Some(collage::svg(&collage::read(s(0)), None)),
        "recortes remendados" => collage::mend(&collage::read(s(0)), s(1)).map(|l| collage::table(&l)),
        "encosta no desenho" => yes(anatomy::touching(s(0))),
        "se desenha" => yes(artist::proper(s(0))),
        "o que pensou" => Some(artist::thought(s(0), s(1))),
        "imagem em outro tamanho" => {
            let (d, z) = (drawing(s(0)), s(1).split(' ').collect::<Vec<_>>());
            let (w, h) = (z[0].parse().expect("wide"), z[1].parse::<usize>().expect("high"));
            let d = if z.len() > 2 { d.soft(w, h) } else { d.sized(w, h) };
            let dot = |c: &u32| if c >> 16 == c & 255 && c >> 8 & 255 == c & 255 { (c & 255).to_string() } else { format!("{c:06X}") };
            Some(d.rgb[h / 2 * w..(h / 2 + 1) * w].iter().map(dot).collect::<Vec<_>>().join(" "))
        }
        "não tapa" => Some(lifted(s(0), s(1), s(2))),
        "está no ar" => yes(shapes::floats(s(0))),
        "mudar no desenho" => retouch::read(s(0)).map(|l| l.iter().map(wanted).collect::<Vec<_>>().join(" + ")),
        "cor dita" => retouch::hue(s(0)).map(|c| format!("{c:06X} {}", retouch::called(c))),
        "números das peças" => retouch::numbers(s(0), s(1).parse().expect("a number")).map(|l| format!("[{}]", l.iter().map(usize::to_string).collect::<Vec<_>>().join(" "))),
        "onde entra" => retouch::spot(s(0), s(1).parse().expect("a number")).map(|(n, side, wide)| format!("{} {side} {}", n.unwrap_or(0), rounded(f64::from(wide)))),
        "só o que muda" => {
            let was = drawing(s(0));
            let mut now = was.clone();
            for p in s(1).split(';').filter(|p| !p.is_empty()) {
                over(&mut now, p);
            }
            let t = retouch::only(&was, &now, s(2).parse().expect("a number"), s(3).parse().expect("a number"))?;
            let sum = t.picture.rgb.iter().fold(2_166_136_261_u32, |sum, c| (sum ^ c).wrapping_mul(16_777_619));
            let dots = |v: f32, of: usize| (f64::from(v) * of as f64).round();
            Some(format!("{} {} {} {} {:06X} {sum}", dots(t.at.x, was.wide), dots(t.at.y, was.high), t.picture.wide, t.picture.high, t.key.unwrap_or(0)))
        }
        "balde" => Some(pours(planned(s(0), "", ""), s(1))),
        "ficou igual" => {
            let e = planned(s(0), "", "");
            let mut shot = e.show(0xFF_FFFF);
            for p in s(1).split(';').filter(|p| !p.is_empty()) {
                over(&mut shot, p);
            }
            let again = e.again(&shot).map_or("tudo".to_owned(), |l| l.iter().map(|c| format!("{} {:06X} {}", c.width, c.ink, c.lines.len())).collect::<Vec<_>>().join("; "));
            Some(format!("{} | {again}", (e.alike(&shot) * 1000.0).floor()))
        }
        "lado" => Some(checks::way(s(0)).to_string()),
        "medida" => checks::measure(s(0)).map(str::to_owned),
        "mede" => yes(checks::fits(s(0), s(1), s(2))),
        "maior" => {
            let pair = |r: &str| r.split_once('=').map(|(a, b)| (a.to_owned(), b.to_owned())).expect("name=rest");
            let rows: Vec<(String, String)> = s(1).split(';').map(pair).collect();
            checks::most(s(0), &rows)
        }
        "liga" => Some(checks::toward(s(0)).to_string()),
        "parte única" => yes(checks::single(s(0))),
        "procura" => yes(checks::asked(s(0))),
        "pergunta" => yes(checks::asks(s(0))),
        "fala de" => yes(checks::meant(s(0), s(1))),
        "trocada" => checks::swapped(s(0), s(1)),
        "emprestada" => checks::borrowed(s(0), s(1), s(2)),
        "confirmada" => yes(checks::confirmed(s(0), Some(&step(1)), window(s(3)).as_ref(), window(s(4)).as_ref())),
        "chegou" => yes(checks::reached(s(0), Some(&step(1)), window(s(3)).as_ref(), window(s(4)).as_ref())),
        "escolhendo" => checks::choosing(s(0), Some(&step(1)), window(s(3)).as_ref(), window(s(4)).as_ref()),
        "qual da lista" => Some(checks::nth(s(0)).to_string()),
        "valor" => checks::value(s(0), s(1), s(2)),
        "palavras" => Some(checks::matched(s(0), s(1)).to_string()),
        "sem aplicar" => checks::pending(s(0), s(1), s(2)),
        "desmarcada" => checks::unmarked(s(0), s(1)),
        "mudou" => checks::settled(s(0), s(1), s(2)),
        // The C# knows more requests by itself, and the cases that depend on that are in course.rs.
        "desistiu" => yes(course::dropped(s(0), &|_| false)),
        "portas" => Some(checks::doors(&window(s(0)).expect("a window"), &past(s(1))).join(",")).filter(|l| !l.is_empty()),
        "ajuste" => yes(checks::settings(&window(s(0)).expect("a window"), &past(s(1)))),
        "parada" => checks::unmoved(s(0), s(1), s(2), s(3), Some(s(4)).filter(|x| !x.is_empty())),
        "intocada" => checks::untaken(s(0), s(1), s(2), s(3)),
        "há quanto" => checks::ago(s(0), moment(s(1))).map(rounded),
        "mais nova" => checks::freshest(s(0), s(1), moment(s(2))),
        "fechada" => checks::shut(s(0), s(1), s(2), s(3)),
        "esperando" => checks::waiting(s(0), s(1), s(2)),
        "contrária" => checks::contrary(s(0), s(1)),
        "trava" => {
            let n = |s: &str| s.split(' ').map(|n| n.parse().expect("a number")).collect::<Vec<i32>>();
            let area = |v: &[i32]| Area { x: v[0], y: v[1], w: v[2], h: v[3] };
            let mut w = window(s(3)).expect("a window");
            w.place = area(&[0, 0, 1000, 1000]);
            for (x, spot) in (0..).step_by(100).zip(&mut w.spots) {
                spot.place = area(&[x, 0, 50, 50]);
            }
            let at = s(4).parse::<usize>().ok().map(|i| &w.spots[i - 1]);
            let room = if s(5).is_empty() { Area::default() } else { area(&n(s(5))) };
            let text = Some(s(2).to_owned()).filter(|t| !t.is_empty());
            let step = Step { text, room, ..step(0) };
            let q = Question { step: &step, at, window: Some(&w), request: "arruma isso", last_box: "", never: &[], buys: false };
            Some(format!("{:?}", judge(&q).verdict))
        }
        "quanto resta" => ranks::left(s(0), s(1)),
        "mudou o valor" => proofs::became(s(0), s(1), s(2), s(3)),
        "prova são botões" => yes(proofs::buttons(s(0), s(1), s(2))),
        "resposta vazia" => yes(proofs::hollow(s(0))),
        "texto do campo" => Some(proofs::payload(s(0), s(1))),
        "nome no campo" => Some(proofs::bare(s(0), s(1))),
        "só uma parte" => yes(checks::narrows(s(0))),
        "faz o contrário" => checks::opposes(s(0), s(1)),
        "vale para tudo" => checks::widens(s(0), s(1), &s(2).split(';').collect::<Vec<_>>()),
        "falta escolher" => checks::unpicked(s(0), s(1), s(2)),
        "cresceu" => proofs::grown(s(0), s(1), s(2), s(3)),
        "o que foi mostrado" => proofs::shown(s(0), start(s(1)), s(2)),
        "quem olha faz" => {
            let call = |c: &str| format!("<tool_call>\n{{\"name\": \"computer_use\", \"arguments\": {{{c}}}}}\n</tool_call>\n");
            let calls: String = s(1).split('#').filter(|c| !c.is_empty()).map(call).collect();
            let reply = format!("<think>x</think>\nAction: {}\n{calls}", s(0));
            native::Native::default().lines(&reply, s(0), &pictured(screen(2), s(3)))
        }
        "quem olha sabe" => Some(native::held(s(0))),
        "faz se não estiver" => checks::then(s(0)),
        "falta fazer" => checks::owed(s(0), s(1), s(2)),
        "mudou na tela" => Some(news::news(window(s(0)).as_ref(), &screen(1))),
        "já estava assim" => keen::already(s(0), s(1)),
        "a tela conta" => keen::told(s(0), s(1), s(2), s(3)),
        "a opção ficou salva" => keen::saved(s(0), s(1), s(2), s(3)),
        "a tela prova" => keen::proved(s(0), s(1), s(2), s(3)),
        "já trata disso" => keen::front(s(0), &window(s(1)).unwrap_or_default(), s(2), &apps::named(s(0), &home(false).apps)),
        "linha copiada" => yes(native::stands(s(0), s(1), s(2))),
        "tecla à toa" => yes(native::rests(s(0), s(1), start(s(2)), s(3))),
        "linhas para escolher" => native::choices(s(0)).map(|l| l.into_iter().map(|r| r.0).collect::<Vec<_>>().join("/")),
        "a linha responde" => yes(native::speaks(s(0), s(1), s(2))),
        "quem olha se perde" => {
            let (mut n, w) = (native::Native::default(), pictured(screen(3), s(4)));
            let reply = format!("<think>x</think>\nAction: {}\n<tool_call>{{\"name\": \"computer_use\", \"arguments\": {{{}}}}}</tool_call>", s(1), s(2));
            let said = n.next(s(0), &w, None, s(5), &mut |_| Ok(reply.clone())).expect("an answer");
            n.found(s(0), &w, said, s(5), &|_| false, &|_, _, _| Json::said(s(6)))
        }
        "já está aberto" => runner::here(s(0), &screen(1)),
        "sim que nega" => yes(done::twisted(s(0))),
        "está em andamento" => done::going(s(0), s(1), s(2), s(3)),
        "oferece o pedido" => yes(done::offers(s(0), s(1))),
        "cresceu ao salvar" => yes(done::came(s(0), s(1), s(2))),
        "o último passo mudou" => native::since(window(s(0)).as_ref(), window(s(1)).as_ref()),
        "quem olha mira" => Some(native::aims(s(0), &s(1).split(';').map(str::to_owned).collect::<Vec<_>>()).join("/")),
        "pedido em inglês" => native::fair(s(0), s(1), s(2)),
        "resposta é uma linha" => yes(runner::plainly(s(0))),
        "resposta é um botão" => yes(runner::only_leads(s(0), s(1))),
        "desfaz a caixa" => {
            let (mut boxes, step) = (runner::Boxes::default(), steps::Line { verb: "clicar".to_owned(), id: s(0).parse().ok(), ..steps::Line::default() });
            s(1).split('#').map(|w| boxes.undo(&step, &window(w).expect("a window"))).last().flatten()
        }
        "quem olha recebe" => Some(native::listed(&pictured(screen(0), s(1)))),
        "quem olha ouve" => looked(s(0), &pictured(screen(1), ""), s(2), s(3)).pop().map(|l| l[1..].join("\n")),
        "quem olha lembra" => {
            let l = looked("desliga a rega", &pictured(screen(0), ""), "", s(1));
            Some(l.iter().map(|m| m.len().to_string()).collect::<Vec<_>>().join(" "))
        }
        "da hora pedida" => proofs::elsewhen(s(0), s(1), s(2)),
        "sim com a linha" => proofs::backed(s(0), s(1), s(2), s(3)),
        "ganha da lista" => ranks::ranked(s(0), s(1), s(2)),
        "sumiu" => proofs::gone(s(0), s(1), start(s(2)), s(3)),
        "virou" => proofs::turned(s(0), s(1), start(s(2)), s(3)),
        "passou a chamar" => proofs::named(s(0), s(1), start(s(2)), s(3)),
        "hora dita" => yes(proofs::same_hour(s(0), s(1))),
        "virou o contrário" => checks::flipped(window(s(0)).as_ref(), window(s(1)).as_ref(), s(2)),
        "andou" => checks::stepped(window(s(0)).as_ref(), window(s(1)).as_ref(), s(2), s(3)),
        "adiou" => checks::later(window(s(0)).as_ref(), window(s(1)).as_ref(), s(2), s(3)),
        "pede de novo" => checks::again(s(0), s(1)),
        "falta confirmar" => checks::sure(s(0), s(1), start(s(2)), s(3)),
        "atrás de mais" => checks::more(&screen(1), s(0)).map(|x| x.name.clone()),
        "quantos faltaram" => checks::absent(s(0), s(1)),
        "campo ficou" => checks::took(s(0), start(s(1)), s(2)),
        "leva tudo junto" => checks::wider(s(0), s(1), &s(2).split('|').collect::<Vec<_>>()),
        "não fala do pedido" => proofs::beside(s(0), s(1), s(2)),
        "chegar perto" => proofs::idle(s(0), s(1), s(2), s(3), start(s(4))),
        "sem mexer" => proofs::unturned(s(0), s(1), s(2)),
        "aberto" => proofs::opened(s(0), s(1), s(2)),
        "de outra linha" => yes(proofs::astray(s(0), s(1), s(2), s(3))),
        "limpa" => Some(proofs::tidy(s(0))),
        "o que está na tela" => proofs::real(s(0), s(1)),
        "repete o pedido" => yes(proofs::echo(s(0), s(1))),
        "conta como feito" => yes(proofs::over(s(0))),
        "sim ou não" => yes(checks::closed(s(0))),
        "quer achar" => yes(checks::seeks(s(0))),
        "página de busca" => yes(checks::listing(s(0))),
        "compara" => yes(checks::compares(s(0))),
        "sobre a tela" => yes(checks::about(s(0))),
        "mesma direção" => yes(checks::agrees(s(0), s(1))),
        "pode ter acabado" => yes(checks::could(&step(1), s(0))),
        "desfeito" => yes(checks::undone(s(0), Some(&step(1)), window(s(3)).as_ref(), window(s(4)).as_ref())),
        "tecla dita" => form::key(s(0)),
        "campos" => form::fill(s(0), &window(s(1)).expect("a window")),
        "começa igual" => form::begun(s(0), &window(s(1)).expect("a window")),
        "formulário" => {
            let f = |i: usize| s(i).to_owned();
            let number = s(2).parse().unwrap_or(0);
            let form = Form { verb: f(0), target: f(1), number, text: f(3), idea: f(4), now: f(5), ..Form::default() };
            form.line(&window(s(6)).unwrap_or_default())
        }
        "espera ver" => hope::line(s(0)),
        "campo espera" => hope::form(s(0)),
        "apareceu" => {
            let now = window(s(2)).map(|w| Sight {
                read: s(3) == "lida",
                shut: (s(3) == "fechada").then(|| "particular".to_owned()),
                ..w
            });
            Some(tells(hope::met(s(0), window(s(1)).as_ref(), now.as_ref())))
        }
        "não veio" => Some(hope::missed(s(0))),
        "sem o esperado" => Some(hope::bare(s(0))),
        "último passo" => hope::last(&s(0).split('\n').collect::<Vec<_>>()).map(|i| i.to_string()),
        "deu em nada" => yes(hope::idle(s(0))),
        "ficou faltando" => hope::open(s(0), s(1), maybe(s(2)), s(3), s(4)),
        "só abriu" => yes(hope::only_opened(&steps_of(s(0)), s(1))),
        "não achou" => near::missing(s(0)),
        "botão do ponto" => Some(near::how(s(0))),
        "onde está" => near::read(s(0)).map(|(x, y)| format!("{x} {y}")),
        "ponto inteiro" => {
            let n = |i: usize| s(i).parse::<i32>().expect("a number");
            let (x, y) = near::whole(near::TILES[n(0) as usize], (n(1), n(2)));
            Some(format!("{x} {y}"))
        }
        "pedaço" => {
            let n = |i: usize| s(i).parse::<i32>().expect("a number");
            let p = near::part(near::TILES[n(0) as usize], n(1), n(2));
            Some(format!("{} {} {} {}", p.x, p.y, p.w, p.h))
        }
        "do que fala" => Some(method::about(s(0)).join(" ")),
        "campo de busca" => yes(method::searches(s(0))),
        "ainda carregando" => {
            let w = window(s(0)).map(|w| Sight { app: if s(2).is_empty() { w.app.clone() } else { s(2).to_owned() }, ..w });
            yes(method::busy(&w.expect("a window"), s(1)))
        }
        "formulário para enviar" => {
            let w = window(s(0)).map(|w| Sight { app: if s(2).is_empty() { w.app.clone() } else { s(2).to_owned() }, ..w }).expect("a window");
            yes(method::delivers(w.spots.iter().find(|x| x.name == s(1)).expect("the field"), &w))
        }
        "sem ler" => method::ahead(&steps::Line::parse(s(0)).expect("a step"), &screen(1), &screen(2)),
        "não valeu" => method::failed(&steps::Line::parse(s(0)).expect("a step"), &screen(1), &screen(2)),
        "partes do pedido" => Some(parts::split(s(0)).join("|")),
        "parte esquecida" => {
            let l: Vec<String> = s(1).split('|').map(str::to_owned).collect();
            let done: Vec<steps::Line> = l.iter().filter_map(|x| steps::Line::parse(x.split(" => ").next()?)).collect();
            let done: Vec<steps::Line> = done.into_iter().map(|x| steps::Line { id: None, ..x }).collect();
            parts::left(s(0), &done, &l, &screen(2)).filter(|p| !parts::was(s(0), p, s(3)))
        }
        "para onde a barra vai" => direct::goes(s(0)),
        "aba própria" => {
            let mut w = screen(1);
            w.app = s(2).to_owned();
            let line = steps::Line::parse(s(0)).expect("a step");
            let at = w.spots.iter().find(|x| x.name == line.target);
            direct::tab(&line, at, &w, steps::Line::parse(s(3)).as_ref(), s(4))
        }
        "tela do ajuste" => direct::panel(s(0), window(s(1)).as_ref(), &home(false).apps),
        "endereço da busca" => direct::shape(s(0), s(1)),
        "caminhos desta tela" => Some(detour::others(&screen(0), s(1), &past(s(2)), s(3))).filter(|l| !l.is_empty()),
        "pergunta na internet" => yes(inquiry::asks(s(0))),
        "quer pesquisa" => yes(inquiry::wanted(s(0))),
        "quer uma coisa só" => yes(inquiry::single(s(0))),
        "só o primeiro" => yes(inquiry::ranks(s(0))),
        "site do endereço" => Some(inquiry::host(s(0))).filter(|h| !h.is_empty()),
        "melhores linhas" => Some(inquiry::best(s(0), s(1), s(2).parse().expect("a number"))),
        "trecho da página" => Some(inquiry::stretch(s(0), s(1), s(2).parse().expect("a number"))),
        "buscas do pedido" => Some(inquiry::queries(s(0), &s(1).split('|').filter(|q| !q.is_empty()).map(str::to_owned).collect::<Vec<_>>()).join("|")),
        "texto da página" => Some(page::read(s(0), s(1).parse().expect("a number"))),
        "título da página" => Some(page::title(s(0))),
        "resultados da busca" => {
            let link = |p: &str| p.split_once('=').map(|(n, u)| Spot { kind: "link".to_owned(), name: n.to_owned(), url: u.to_owned(), ..Spot::default() });
            let w = Sight { spots: s(0).split('|').filter_map(link).collect(), ..Sight::default() };
            let l = inquiry::results(&w, &mut Default::default());
            Some(l.into_iter().map(|f| format!("{}={}", f.title, f.url)).collect::<Vec<_>>().join("|")).filter(|l| !l.is_empty())
        }
        "só o plano" => preview::only(s(0)),
        "passo limpo" => preview::clean(s(0)),
        "conta o plano" => Some(preview::tell(&s(0).split('|').map(str::to_owned).collect::<Vec<_>>(), s(1))),
        "por quê" => {
            let form = Form { idea: s(0).to_owned(), missing: s(1).to_owned(), now: s(2).to_owned(), ..Form::default() };
            let t = form.thought(s(3));
            let or = |x: Option<String>| x.unwrap_or_else(|| "nada".to_owned());
            Some(format!("{} / {}", or(t.why), or(t.line)))
        }
        "quase pronto" => {
            let f = |i: usize| s(i).to_owned();
            let form = Form {
                verb: f(0),
                target: f(4),
                number: s(5).parse().unwrap_or(0),
                text: f(6),
                idea: f(7),
                now: f(8),
                missing: f(9),
                place: f(10),
            };
            form.almost(&screen(1), s(2), &past(s(3)))
        }
        "sim ou não na tela" => {
            let r = YesNo { line: s(3).to_owned(), answer: s(4).to_owned() };
            done::settle(s(0), s(1), s(2), &|_| Some(r.clone()).filter(|r| r.answer != "erro"))
        }
        "terminou" => {
            let case = Case { request: s(0), past: s(1), screen: s(2), claim: start(s(3)), start: start(s(4)) };
            let p = Proof {
                proof: s(5).to_owned(),
                state: s(6).to_owned(),
                done: maybe(s(7)),
                worked: maybe(s(8)),
                missing: s(9).to_owned(),
                shows: s(10).to_owned(),
            };
            let j = case.done(&|| Some(p.clone()).filter(|p| p.state != "erro"));
            Some(format!("{}: {}", tells(j.done), j.says))
        }
        "terminou olhando" => {
            let j = Case { request: s(0), past: s(1), screen: s(2), claim: start(s(3)), start: start(s(4)) }.looked();
            Some(format!("{}: {}", tells(j.done), j.says))
        }
        "linhas" => {
            let w = screen(0);
            let rows: Vec<usize> = (0..w.spots.len()).filter(|i| w.spots[*i].kind == s(1)).collect();
            let l: Vec<String> = checks::lines(&w, &rows).into_iter().map(|(a, b)| format!("{a}={b}")).collect();
            Some(l.join(";"))
        }
        "única medida" => checks::only(s(0)),
        "sem salvar" => places::unsaved(s(0), s(1), &screen(2), &past(s(3))),
        "sem confirmar" => places::unkept(window(s(0)).as_ref(), window(s(1)).as_ref()).map(|b| b.name.clone()),
        "alterada" => yes(places::altered(&screen(0), &screen(1))),
        "cópia" => Some(sight::list(&places::kept(&screen(0)), 4000)),
        "outros caminhos" => Some(places::elsewhere(&seen_before(s(0)), &screen(1), &past(s(2)))),
        "sem tentar" => places::untried(&seen_before(s(0)), &screen(1), s(2), &past(s(3))),
        "conta da lista" => runner::top(s(0), s(1), s(2), day, false),
        "tem a medida" => yes(runner::weighed(s(0), s(1), s(2))),
        "sobre o computador" => runner::fact(s(0), s(1)),
        "número inventado" => {
            let mut l = steps::Line::parse(s(0)).expect("a step");
            let no = runner::unreal(&mut l, &screen(1));
            Some(no.unwrap_or_else(|| l.to_string()))
        }
        "número trocado" => runner::mixed(&steps::Line::parse(s(0)).expect("a step"), &screen(1)),
        "anda em círculo" => {
            let l: Vec<&str> = s(0).split(',').collect();
            Some(runner::circle(&l, s(1).parse().expect("a number")).to_string())
        }
        "tem a ver" => yes(runner::touches(s(0), &screen(1))),
        "ficou atrás" => {
            let l: Vec<String> = s(1).split('|').map(str::to_owned).collect();
            runner::behind(s(0), &l, &screen(2), &past(s(3)))
        }
        "só a busca" => yes(runner::half(&steps_of(s(0)), s(1))),
        "vai para a internet" => yes(runner::clean(s(0))),
        "só coisas de lista" => yes(runner::tame(&screen(0).spots)),
        "traz para cá" => yes(runner::fetches(s(0))),
        "lista na tela" => {
            let w = placed(screen(0), s(1));
            Some(runner::rows(&w).iter().map(|i| w.spots[*i].name.as_str()).collect::<Vec<_>>().join(","))
        }
        "quem está usando" => yes(runner::accounts(&screen(0))),
        "copia" => {
            let at = Some(s(2)).filter(|x| !x.is_empty()).map(spot);
            yes(runner::copies(&step(0), at.as_ref()))
        }
        "a mesma coisa" => {
            let (then, now) = (placed(screen(0), s(1)), placed(screen(3), s(4)));
            let at = sight::get(&then, s(2).parse().expect("a number")).expect("a thing");
            let on = sight::windows(&then).find(|w| w.spots.iter().any(|x| std::ptr::eq(x, at)));
            runner::same(at, on, &now).and_then(|x| sight::number(&now, x)).map(|n| n.to_string())
        }
        "motivo" => runner::motive(s(0)),
        "outros nomes" => Some(sight::alias(s(0)).join(",")),
        "acha na tela" => {
            let w = screen(0);
            let x = sight::find(&w, s(1), s(2))?;
            sight::number(&w, x).map(|n| format!("{n} {}", x.name))
        }
        "parecidos" => Some(sight::close(&screen(0), s(1))),
        "tela em palavras" => Some(sight::list(&screen(0), s(1).parse().expect("a number"))),
        "número" => talk::number(&talk::read(s(0)), 0).map(|(v, n)| format!("{} {n}", v.normalize())),
        "dinheiro" => talk::cash(&talk::read(s(0))).map(|(v, from, to)| format!("{} {from} {to}", talk::money(v))),
        "conta" => sum(s(0)),
        "unidade" => sums::convert(s(0)),
        "timer" => timer(s(0)),
        "duração" => Some(clock::say(s(0).parse().expect("seconds"))),
        "lembrete" => {
            let now = moment(s(1));
            let r = clock::remind(s(0), now)?;
            assert!(!matches!(&r, Remind::Ring(what, ..) if what.is_empty()));
            Some(clock::remind_says(&r, now))
        }
        "combinado" => {
            let due = Some(s(0)).filter(|d| !d.is_empty()).map(moment);
            Some(stamp(clock::reminder(due, s(1) == "sim", moment(s(2)))))
        }
        "quando" => Some(clock::when(moment(s(0)), moment(s(1)))),
        "tira a data" => Some(taken(s(0), moment(s(1)))),
        "compras" => shopping(s(0)),
        "mesma coisa" => Some(lists::key(s(0))),
        "gasto" => spending(s(0)),
        "período" => {
            let p = PERIODS.iter().find(|p| p.0 == s(0)).expect("a period").1;
            money::range(p, moment(s(1))).map(|(a, b)| format!("{} {}", stamp(a), stamp(b)))
        }
        "passo" => steps::Line::parse(s(0)).map(|l| l.to_string()),
        "atalho" => strokes::parse(s(0)).map(|l| {
            let press = |p: &Vec<strokes::Key>| p.iter().map(|k| k.code.to_string()).collect::<Vec<_>>().join("+");
            l.iter().map(press).collect::<Vec<_>>().join(" ")
        }),
        "segura" => Some(strokes::held(s(0)).to_string()),
        "sem o tempo" => Some(strokes::bare(s(0))),
        "cada aperto" => Some(presses(s(0)).join(" ")),
        "tecla pedida" => yes(agent::unasked(s(0), s(1)).is_none()),
        "só o nome" => Some(apps::bare(s(0))),
        "programa" => apps::find(s(0), &home(false).apps, None).map(|i| home(false).apps[i].clone()),
        "como soa" => Some(apps::sound(s(0))),
        "a voz ouviu" => Some(apps::heard(s(0), &s(1).split('|').collect::<Vec<_>>(), None)),
        "programas ditos" => Some(apps::named(s(0), &home(false).apps).join(",")).filter(|l| !l.is_empty()),
        "site" => apps::site(s(0), Some(s(1)).filter(|q| !q.is_empty())),
        "pasta" => yes(apps::folder(s(0)).is_some()),
        "ajuste do Windows" => apps::panel(s(0)),
        "conta em teclas" => reflex::sum(s(0)),
        "direto" => way(reflex::plan(s(0), &home(false), false)),
        "direto com IA" => way(reflex::plan(s(0), &home(true), false)),
        "começo direto" => way(reflex::plan(s(0), &home(true), true)),
        "é tarefa" => yes(reflex::purpose(s(0))),
        "chave" => Some(routine::key(s(0))),
        "caminho" => {
            let steps = s(1).lines().map(str::to_owned).collect();
            let all = [Routine { request: s(0).to_owned(), steps, ..Routine::default() }];
            let same = routine::find(&all, s(2)).map(|i| all[i].steps.clone());
            same.or_else(|| routine::fit(&all, s(2)).map(|(_, steps)| steps)).map(|l| l.join("; "))
        }
        "vale guardar" => yes(routine::worth(&parsed(s(0)), s(1))),
        "é desenho" => yes(routine::drawn(s(0))),
        "caminhos do programa" => {
            let steps = s(1).lines().map(str::to_owned).collect();
            let all = [Routine { request: s(0).to_owned(), steps, ..Routine::default() }];
            Some(routine::near(&all, s(2), &[s(3).to_owned()]))
        }
        "raízes" => Some(recall::stems(s(0)).join(" ")),
        "parecida" => Some(rounded(recall::alike(s(0), s(1)))),
        "acha" => {
            let texts: Vec<&str> = s(1).split('|').collect();
            let hits: Vec<String> = recall::find(s(0), &texts).iter().map(usize::to_string).collect();
            Some(hits.join(" ")).filter(|l| !l.is_empty())
        }
        "cursor na barra" => {
            let w = Sight { app: s(1).to_owned(), ..window(s(0)).expect("a window") };
            let done: Vec<steps::Line> = s(2).split(';').filter_map(steps::Line::parse).collect();
            let line = steps::Line::parse(&format!("escrever - | {}", s(3))).expect("a step");
            let step = Step { verb: line.verb.clone(), text: line.text.clone(), ..Step::default() };
            let at = direct::aimed(&line, &w, &done).map(|(_, x)| x);
            let never = ["lojalua".to_owned()];
            let q = Question { step: &step, at: at.as_ref(), window: Some(&w), request: "faz isso", last_box: "", never: &never, buys: false };
            Some(format!("{:?}", judge(&q).verdict))
        }
        "quanto falta" => Some(quota::span(s(0), s(1).parse().expect("a time")).floor().to_string()),
        "recusa" => {
            let head: Vec<(String, String)> = s(3).split('|').filter_map(|h| h.split_once('=')).map(|(n, v)| (n.to_owned(), v.to_owned())).collect();
            let now = quota::Now { here: 1_798_556_400, utc: 1_798_556_400 };
            let e = quota::judge(s(0), s(1).parse().expect("a code"), s(2), &head, now);
            let n = |v: i64| if v < 0 { "não informado".to_owned() } else { v.to_string() };
            let told: Vec<String> = e.told.iter().map(|q| format!("{} {} {} {}", q.kind, q.per.as_deref().unwrap_or("não informado"), n(q.most), n(q.left))).collect();
            // The day of the services of Google ends by the clock of the moment.
            let pause = if s(0) == "gemini" && e.daily { "a virada".to_owned() } else { e.pause.to_string() };
            Some(format!("{} {} {pause}{}", e.code, e.why(), told.iter().map(|t| format!("; {t}")).collect::<String>()))
        }
        "descansa" => {
            let e = quota::Fail { pause: s(1).parse().expect("seconds"), daily: s(2) == "dia", ..quota::Fail::new(s(0).parse().expect("a code")) };
            let at = 1_798_556_400;
            quota::until(&e, s(3).parse().expect("times"), s(4).parse().expect("a choice"), at).map(|t| if t >= quota::NEVER { "nunca".to_owned() } else { (t - at).to_string() })
        }
        "pesquisa em inglês" => yes(inquiry::english(s(0))),
        // What comes after the kind and the size is the name of a piece and what is in it, one after the other.
        "lê o arquivo" => {
            let pieces = |name: &str| a[2..].chunks(2).find(|p| p[0] == name).map(|p| p[1].clone());
            Some(papers::read(s(0), &pieces, s(1).parse().expect("a size")).expect("a kind").unwrap_or_else(|_| "danificado".to_owned()))
        }
        "sozinha" => yes(recall::alone(s(0))),
        "título" => Some(recall::title(s(0))),
        "assunto" => Some(recall::subject(s(0))),
        "voz" => Some(voice::voice(s(0))),
        "de si" => yes(voice::own(s(0), &home(false))),
        "ordem" => yes(voice::acts(s(0), &home(false))),
        "manda guardar" => yes(voice::told(s(0))),
        "manda esquecer" => yes(voice::drops(s(0))),
        "sai da fala" => yes(voice::fits(s(0), s(1))),
        "foi dito" => yes(voice::covers(s(0), s(1))),
        "como se lê" => Some(voice::script(&spoken(s(0)))),
        "fica" => Some(voice::kept(&s(0).split('/').collect::<Vec<_>>(), &voice::script(&spoken(s(1))), &home(false)).join("/")).filter(|l| !l.is_empty()),
        "falou disso" => yes(voice::spoke(s(0), &voice::script(&spoken(s(1))))),
        "guarda" => yes(voice::of(s(0), s(1), &spoken(s(2)), &home(false))),
        "perfil" => yes(voice::gave(s(0), s(1), &spoken(s(2)), &home(false))),
        "orçamento" => yes(voice::gave_amount(s(0).parse().expect("an amount"), s(1), &spoken(s(2)))),
        "quem vem depois" => sequel::beside(s(0), s(1)),
        "a outra data" => sequel::turn(s(0), s(1), s(2)),
        "veio o pedido" => landed::turned(s(0), &rows_of(s(1)), s(2)),
        "feito de novo" => landed::redid(s(0), s(1), &rows_of(s(2)), s(3)),
        "de novo" => landed::again(s(0), s(1)),
        "o que se quer" => Some(landed::wanted(s(0))),
        "está dentro" => landed::inside(s(0), &window(s(1)).expect("a window"), &|n| s(2).split('|').any(|p| p == n)).map(|x| x.name.clone()),
        "receita de um texto" => Some(cook::from_text(s(0)).map_or_else(none, |r| dish(&r))),
        "receita de uma página" => Some(cook::from_page(s(0), "x").map_or_else(none, |r| dish(&r))),
        "comando da cozinha" => Some(cook::command(s(0)).unwrap_or_else(none)),
        "arquivo ou tela" => Some(if chat::paper(s(0)) { "arquivo" } else { "tela" }.to_owned()),
        "critérios lidos" => Some(craft::read(s(0)).join("/")).filter(|l| !l.is_empty()),
        "critério cumprido" => {
            let (points, said): (Vec<String>, Vec<String>) = (s(0).split('\n').map(str::to_owned).collect(), s(1).split(';').filter(|x| !x.is_empty()).map(str::to_owned).collect());
            Some(craft::sort(&points, &said, s(2)).iter().map(|m| if m.met() { format!("sim: {}", m.proof) } else { format!("não: {}", m.lacks) }).collect::<Vec<_>>().join("/"))
        }
        "critério mudado" => craft::changes(s(0)).map(|c| match c {
            craft::Change::Swap(n, to) => format!("s{n} {to}"),
            craft::Change::Drop(n) => format!("d{n} "),
            craft::Change::Add(to) => format!("a0 {to}"),
        }),
        "apresentação" => Some(slides(s(0))),
        "de graça na Epic" => given(gifts::epic(s(0), moment(s(1)), 0)),
        "de graça na Steam" => given(gifts::steam(s(0))),
        "de graça em outras" => given(gifts::others(s(0), moment(s(1)))),
        "próxima dose" => landed::dose(s(0), s(1)),
        "quanto cresceu" => landed::grew(s(0), s(1)),
        "o que nega" => landed::denied(s(0), s(1), s(2)),
        "em quantas vezes" => landed::parts(s(0), s(1)),
        "virou resposta" => landed::echo(s(0), s(1), &rows_of(s(2)), s(3)),
        "muitas do pedido" => landed::many(s(0), s(1), &rows_of(s(2)), s(3)),
        "cabe gente" => landed::room(s(0), s(1)),
        "soma do total" => landed::total(s(0), &sequel::figures(s(1))),
        "outro assunto" => yes(landed::offtopic(s(0), s(1), s(2))),
        "já venceu" => landed::stale(s(1), s(2), moment(s(0))),
        "trocar ou tirar" => landed::swap(s(0), s(1), &s(2).split('|').collect::<Vec<_>>()).map(str::to_owned),
        "ainda está lá" => landed::still(s(0), s(1)),
        "foi aplicado" => landed::applied(s(0), s(1), &rows_of(s(2)), s(3)),
        "quem faz o quê" => landed::role(s(0), s(1)),
        "item do pedido" => landed::entry(s(0), &screen(1), &past(s(2))),
        "casa" => {
            let all = "light.sala|Luz da Sala;light.quarto|Quarto;light.varanda|Luz da varanda;climate.quarto|Ar do quarto;cover.sala|Cortina da sala;fan.sala|Ventilador da sala;switch.cafe|Cafeteira;switch.abajur|Abajur azul;scene.filme|Filme;sensor.t|Temperatura da sala;sensor.u|Umidade do quarto";
            let all = all.split(';').filter_map(|g| g.split_once('|')).map(|(id, name)| house::Gadget { id: id.to_owned(), name: name.to_owned() }).collect();
            let there = Dwelling { house: house::House { address: "http://127.0.0.1".to_owned(), all }, lan: yard::Lan::default(), sent: std::cell::RefCell::default() };
            let says = match yard::act(&yard::meant(s(0), &there, morning())?, &there, false) {
                yard::Done::Says(says) | yard::Done::Asks(_, _, says) => says,
            };
            Some(there.sent.take() + &says)
        }
        "porta do roteador" => {
            let mut lan = yard::Lan::default();
            lan.add("192.168.0.1", "Roteador", "router", vec![("igd".to_owned(), Json::Text("http://192.168.0.1:1/a.xml".to_owned()))]);
            lan.add("192.168.0.12", "Console da Bia", "tv", Vec::new());
            lan.add("192.168.0.21", "Quintal", "camera", Vec::new());
            for (ip, id) in [("192.168.0.12", "k"), ("192.168.0.21", "c")] {
                lan.put(&format!("posto-{ip}"), "Id", Json::Text(id.to_owned()));
            }
            let there = Dwelling { house: house::House::default(), lan, sent: std::cell::RefCell::default() };
            Some(match yard::act(&yard::meant(s(0), &there, morning())?, &there, false) {
                yard::Done::Says(says) => says,
                yard::Done::Asks(tool, data, ask) => format!("{ask} / {tool} {}", data.write()),
            }.replace('\n', " / "))
        }
        "preço" => Some(prices::cost(s(0), "br", morning(), 0, &|url| Some(s(if url.contains("storesearch") { 1 } else { 2 }).to_owned()))),
        "correio" => match s(0) {
            "servidor" => Some(post::host(s(1)).unwrap_or_else(|why| if why.starts_with("A Microsoft") { "não dá" } else { "inválido" }.to_owned())),
            "saída" => post::host(s(1)).ok().map(|h| post::outgoing(&h)),
            "endereço" => yes(post::addressed(s(1))),
            "palavras" => Some(post::spelled(s(1))),
            "escreve" => post::writes(s(1)).map(|w| format!("{}{}|{}|{}", if w.reply { "responde " } else { "" }, w.to, w.about.unwrap_or_default(), w.says.unwrap_or_default())),
            what => {
                let (letters, now) = ((2..).map(s).take_while(|l| !l.is_empty()).map(str::to_owned).collect::<Vec<_>>(), Moment::parse("2026-12-30 09:00").expect("an hour"));
                let there = Letters(letters, now);
                let says = if what == "manda" { post::writes(s(1)).map(|w| post::prepared(&w, &there).map_or_else(|why| why, |d| post::question(&d, ""))) } else { post::asked(s(1)).map(|ask| post::tell(&ask, &there, now)) };
                says.map(|s| s.replace('\n', " / "))
            }
        },
        "contado aqui" => {
            let of: fn(&str, &str) -> Option<String> = match s(0) {
                "quantos" => counted::tally,
                "na frente" => counted::lead,
                "acabou" => counted::out,
                "subiu" => counted::rose,
                "tem" => counted::stocked,
                "falta" => counted::lacks,
                "vizinho" => counted::ahead,
                "período" => counted::period,
                "paga" => counted::pays,
                "já acabou" => counted::ended,
                "a hora de" => gauge::at,
                "falta até" => gauge::until,
                "economiza" => gauge::saves,
                "comigo" => gauge::heads,
                "sem preço" => gauge::unpriced,
                other => panic!("nobody counts {other}"),
            };
            of(s(1), s(2))
        }
        "o certo ao lado" => {
            let (w, past) = (screen(2), past(s(4)));
            match s(0) {
                "só um" => rather::alone(s(1), &w, &past),
                "opção" => rather::choice(s(1), s(3), &w),
                "caixa" => rather::ticked(s(1), s(3), &w, &past),
                "guarda" => rather::keeps(s(1), s(3), &w, &past),
                "falta salvar" => places::unsaved(s(1), s(3), &w, &past),
                "melhor" => rather::rather(s(1), s(3), &w),
                "caminhos" => Some(native::ways(s(1), &w, &past).join("|")),
                "lixeira" => rather::bins(s(1), &w, &past),
                "sem perder" => rather::leaving(s(1), s(3), s(5), &w, &past),
                "sai daqui" => native::leaves(s(1), &w, &past),
                "caixa pronta" => gauge::boxed(s(1), &s(3).split('|').map(str::to_owned).collect::<Vec<_>>(), &w, &past),
                "hora antiga" => gauge::unmoved(s(1), &w, &past),
                "um passo" => gauge::notch(s(1), &w),
                "chegou no número" => gauge::level(s(1), &w),
                "mesmo verbo" => rather::kindred(s(1), &native::ways(s(1), &w, &past)),
                "volta cedo" => yes(w.spots.iter().find(|x| x.name == s(3)).is_some_and(|x| native::hasty(s(1), &w, x, &past))),
                other => panic!("nobody weighs {other}"),
            }
        }
        "linhas novas" => {
            let of = |i: usize| s(i).split('|').map(str::to_owned).collect::<std::collections::HashSet<_>>();
            Some(native::news(&of(0), &of(1), s(2), s(3), a.get(4).map(|by| (by.as_str(), s(5)))).join(" | ")).filter(|l| !l.is_empty())
        }
        "foi ditado" => Some(rather::dictated(s(0), s(1))),
        "contador subiu" => rather::scored(s(0), s(1), s(2), s(3)),
        "uma palavra mudou" => rather::shifted(s(0), s(1), s(2)),
        "em outra língua" => yes(done::foreign(s(0), s(1), s(2))),
        "falta valer" => checks::pending(s(0), s(1), s(2)),
        "mais de todos" => ranks::ranked(s(0), s(1), s(2)),
        "última ou primeira" => landed::first(s(0), s(1), s(2)),
        "não fala disso" => yes(mind::blank(s(0))),
        "troca de pessoa" => sequel::without(s(0), start(s(1)), s(2)).map(|(line, who)| format!("{line} | {who}")),
        "linha copiada errada" => sequel::real(s(0), s(1)),
        "pede conta" => yes(sequel::reckons(s(0))),
        "números da tela" => Some(sequel::figures(s(0)).iter().map(figure).collect::<Vec<_>>().join("; ")).filter(|l| !l.is_empty()),
        "conta da tela" => {
            let l = sequel::figures(s(1));
            let of = |i: usize| s(i).split(',').filter_map(|n| l.get(n.parse::<usize>().ok()?).cloned()).collect::<Vec<_>>();
            let (whole, mut parts) = (of(2).pop(), of(3));
            let whole = if s(0) == "diferença" { whole.map(|w| sequel::total(w, &mut parts)) } else { whole };
            sequel::sum(s(0), whole.as_ref(), &parts)
        }
        "tarefa marcada" => tasks::schedule(s(0), moment(s(1))).map(|(c, rest)| format!("{} | {} | {rest}", c.when(moment(s(1))), c.next.map_or(String::new(), |n| n.stamp()))),
        "uma vez só" => tasks::single(s(0), moment(s(1))).map(|(c, rest)| format!("{} | {rest}", c.next.map_or(String::new(), |n| n.stamp()))),
        "fica de olho" => tasks::watch(s(0), moment(s(1))).map(|c| format!("{} | {}", c.eye, c.write().get("Every").and_then(Json::number).unwrap_or(0.0))),
        "pedido de meta" => goals::asked(s(0)),
        "meta provada" => yes(goals::proven(s(0), s(1))),
        "meta do mundo" => yes(goals::worldly(s(0))),
        "metas" => goals::answer(s(1), &mut diary::Diary::default(), moment(s(0)), &|| true),
        "tarefas" => Some(tasked(&mut diary::Diary::default(), &mut moment(s(0)), s(1)).join(" ¦ ")),
        "terminal pode" => term::refuse(s(0), true),
        "terminal risco" => term::risk(s(0), true),
        "terminal digitado" => term::typed(s(0)),
        "loja estado" => {
            let n = |i: usize| s(i).parse::<u64>().expect("a number");
            Some(stores::state(n(0), n(1), n(2)).to_owned())
        }
        "loja qual" => Some(stores::which(s(0), &games(s(1))).iter().map(|g| g.name.clone()).collect::<Vec<_>>().join("; ")),
        "loja diz" => stores::says(&stores::asked(s(0))?, &games(s(1))),
        "quanto joguei" => {
            let one = |p: &str| {
                let p: Vec<&str> = p.trim().split('|').collect();
                played::Played { name: p[0].to_owned(), minutes: p[1].parse().expect("minutes"), from: p[2].to_owned() }
            };
            let l: Vec<played::Played> = s(1).split(';').filter(|p| !p.is_empty()).map(one).collect();
            played::asked(s(0)).then(|| played::answer(s(0), &l, None))
        }
        "conselho pede" => yes(counsel::asked(s(0))),
        "ajuste diz" => {
            let panel = Panel_(std::cell::RefCell::default());
            let says = knobs::answer(s(0), &panel, true)?;
            Some(format!("{says} |{}", panel.0.borrow()))
        }
        "música pede" => knobs::song(s(0)).map(|o| {
            let act = match o.act {
                knobs::Act::Now => "now",
                knobs::Act::Pause => "pause",
                knobs::Act::Play => "play",
                knobs::Act::Next => "next",
                knobs::Act::Back => "back",
            };
            act.to_owned() + &o.player.map_or(String::new(), |p| format!("@{p}"))
        }),
        "espera" => moments::eye(s(0)).map(|(eye, then)| format!("{eye} > {then}").replace('|', "/")),
        "espera diz" => Some(moments::say(s(0))),
        "vigia" => {
            let mut c = tasks::Chore::default();
            (c.id, c.eye, c.seen) = ("a".to_owned(), s(0).to_owned(), Some(s(1).to_owned()).filter(|s| !s.is_empty()));
            let mut guard = moments::Guard::default();
            let look = |one: &str| {
                let on = one == "s";
                let power = one.trim_end_matches(['+', '-']).parse::<i64>().ok().map(|n| (n, one.ends_with('+')));
                let now = moments::Now { game: &|| on, running: &|_| on, power: &|| power, files: &|_, _, _| Vec::new(), others: &[], world: 0 };
                guard.look(&mut c, &now).unwrap_or_else(none)
            };
            let l: Vec<String> = s(2).split(' ').map(look).collect();
            Some(format!("{} # {}", l.join(" ¦ "), c.seen.unwrap_or_default()))
        }
        "esperas" => Some(tasked(&mut diary::Diary::default(), &mut moment("2026-12-30 10:00"), s(0)).join(" ¦ ")),
        "tarefas na hora" => {
            let (from, mut d) = (moment(s(0)), diary::Diary::default());
            tasked(&mut d, &mut from.clone(), s(1));
            let world = tasks::World { bid: &|_| Err("sem internet".to_owned()), page: &|_| Err("sem internet".to_owned()), mail: &|_, _| Err("sem internet".to_owned()), acts: &|_| false, does: &|_| tasks::Did::Broke("ninguém".to_owned()) };
            let all = s(2).split(',').map(|m| {
                let at = from.plus(m.parse::<i64>().expect("minutes") * 60);
                let say: Vec<String> = tasks::due(&mut d, at, 0).0.into_iter().map(|mut c| {
                    let says = c.run(at, false, &world);
                    c.settle(&mut d);
                    says.unwrap_or_else(|| "quieta".to_owned())
                }).collect();
                format!("{} [{}]", if say.is_empty() { "nada".to_owned() } else { say.join(" + ") }, tasks::all(&d).iter().map(|c| c.state(at)).collect::<Vec<_>>().join("; "))
            });
            Some(all.collect::<Vec<_>>().join(" ¦ "))
        }
        "conversa" | "caderno" => {
            let (mut now, mut d) = (moment(s(0)), start_diary(s(1)));
            let said = talked(&mut d, &mut now, s(2));
            Some(if what == "conversa" { said.join(" ¦ ") } else { dump(&d) })
        }
        "onde parou" => {
            let (now, mut d, home) = (moment("2026-12-30 09:00"), start_diary(s(0)), home(false));
            let name = |d: &diary::Diary| {
                let all = Json::read(&d.write()).expect("JSON");
                let at = all.get("Talk").and_then(|l| l.list().iter().rev().find(|x| x.flag("Mine") == Some(true)).map(|x| x.text("Topic"))).unwrap_or_default();
                all.get("Topics").and_then(|l| l.list().iter().find(|t| t.text("Id") == at).map(|t| t.text("Name"))).unwrap_or_default()
            };
            let all = s(1).split('¦').map(|x| {
                let (says, into) = match deed::next(x.trim(), &mut d, now, &home) {
                    Some(deed::Next::Says(says)) => (says, d.here()),
                    Some(deed::Next::Opens { says, topic }) => (says, topic),
                    _ => return none(),
                };
                for (mine, text) in [(true, x.trim()), (false, says.as_str())] {
                    d.heard(mine, text, now, &diary::How { into: Some(&into), ..diary::How::default() });
                }
                format!("{says} [{}]", name(&d))
            });
            Some(all.collect::<Vec<_>>().join(" ¦ "))
        }
        "conversa bem" => {
            if s(0) == "mal" {
                let n: Vec<u32> = s(1).split('/').map(|n| n.parse().expect("a number")).collect();
                return yes(fluent::Spoke { right: n[0], of: n[1], good: n[2], bad: n[3], ..fluent::Spoke::default() }.poor());
            }
            let mut l = s(1).split('¦').map(|x| x.trim().to_owned());
            fluent::examine(&mut |_| l.next()).map(|n| n.to_string())
        }
        "demora" => yes(haste::long(s(0), false)),
        "toca" => {
            let (mut now, mut d, mut rung) = (moment(s(0)), start_diary(s(1)), std::collections::HashSet::new());
            let from = now;
            talked(&mut d, &mut now, s(2));
            let mut out = Vec::new();
            for m in s(3).split(',') {
                let at = from.plus(m.parse::<i64>().expect("minutes") * 60);
                let l = d.check(at, 0, &mut rung).into_iter().map(|r| if let diary::Rung::Says(s) = r { s } else { "resumo".to_owned() }).collect::<Vec<_>>().join(" + ");
                out.push(format!("{l} ({})", d.left(at).map_or("nada".to_owned(), |n| n.to_string())));
            }
            Some(format!("{} ¦ {}", out.join(" ¦ "), dump(&d)))
        }
        "em português" => english::turn(s(0)),
        "hora em português" => Some(english::time(s(0))),
        "conversa em inglês" => {
            let (mut now, mut d) = (moment(s(0)), diary::Diary::default());
            // The tests of the C# are of someone in Brazil that reads English.
            lang::place("R$", false);
            Some(lang::within(true, || talked(&mut d, &mut now, s(1))).join(" ¦ "))
        }
        "chamada" => tools::meant(s(0)).map(|(name, with)| {
            let Json::Map(l) = with else { panic!("not a map") };
            let value = |v: &Json| match v {
                Json::Bool(b) => tells(Some(*b)),
                Json::Text(t) => t.clone(),
                Json::Null => String::new(),
                v => v.write(),
            };
            format!("{name} {}", l.iter().map(|(n, v)| format!("{n}={}", value(v))).collect::<Vec<_>>().join("; ")).trim_end().to_owned()
        }),
        "conta exata" => tools::eval(s(0)).map(tools::written),
        "fala da pessoa" => Some(proof::voice(s(0))).filter(|v| !v.is_empty()),
        "fala de si" => yes(proof::own(s(0))),
        "pediu para esquecer" => yes(proof::drops(s(0))),
        "é da pessoa" | "é o nome dela" | "é o orçamento dela" => {
            let l: Vec<String> = s(2).split('¦').map(str::trim).filter(|x| !x.is_empty()).map(|x| format!("{{\"Mine\":true,\"Text\":{},\"Time\":\"2026-12-30T09:00:00\"}}", boxbox_agente::json::quoted(x))).collect();
            let d = start_diary(&format!("{{\"Talk\":[{}]}}", l.join(",")));
            yes(match what {
                "é da pessoa" => proof::of(s(0), s(1), &d),
                "é o nome dela" => proof::gave(s(0), s(1), &d),
                _ => proof::gave_money(s(0).parse().expect("an amount"), s(1), &d),
            })
        }
        "dia da agenda" => kit::day(s(0)).map(|(t, timed)| format!("{}{}", t.stamp().replace('T', " "), if timed { "" } else { ", o dia todo" })),
        "quanto vale" => facts::rate(s(0), s(1), s(2).parse().expect("an amount"), s(3) == "sim"),
        "ferramentas" => {
            let (mut now, mut d) = (moment(s(0)), start_diary(s(1)));
            talked(&mut d, &mut now, s(2));
            d.heard(true, s(3), now, &diary::How::default());
            let house = Alone(std::cell::RefCell::new(d));
            let mut k = kit::Kit::new(s(3), now, &house, true);
            let run = |x: &str| {
                let (name, with) = x.trim().split_once(' ').expect("a call");
                k.run(name, &Json::read(with).expect("a map")).replace('\n', " / ")
            };
            let l: Vec<String> = s(4).split('¦').map(run).collect();
            let d = house.0.borrow();
            Some(format!("{} # {}", l.join(" ¦ "), dump(&d)))
        }
        "diz que fez" => yes(chat::claims(s(0))),
        "programa de outros" => Some(lent(a)),
        "visita" => Some(visited(a)),
        "trabalho na tela" => worked(a),
        "sem pressa" => Some(native::plainer(s(0))),
        "número da tela" => match s(0) {
            "ganha" => aim::best(s(1), s(2), s(3)),
            "dura" => aim::lapse(s(1), s(3)),
            "prova" => yes(aim::proven(s(1), s(2), s(3))),
            "linha" => aim::tells(s(1), s(2), s(3)),
            "números" => Some(aim::figs(s(1)).iter().map(|f| format!("{} {}", f.kind, (f.v * 100.0).round() / 100.0)).collect::<Vec<_>>().join("; ")),
            "resto" => Some(aim::rest(s(1))),
            "rumo" => aim::aim(s(1)).map(|g| format!("{} {} {} {}", g.way, g.rank, if g.kinds.is_empty() { "tudo".to_owned() } else { g.kinds.join(",") }, g.unit)),
            other => panic!("nobody counts {other}"),
        },
        "qual da tela" => {
            let (w, past) = (screen(2), past(s(4)));
            match s(0) {
                "número" => aim::better(s(1), s(3), &w),
                "nada abre" => yes(aim::bare(&w)),
                "fala" => Some(compass::says(s(1), s(3), &w.title, s(4) == "perto").to_string()),
                "vai" => compass::to(s(1), &w, &past),
                "melhor" => compass::better(s(1), s(3), &w, &past),
                "faz" => yes(compass::acts(s(1), s(3))),
                "desfaz" => compass::offers(s(1), s(3), &screen(5), &w, s(6), &past),
                "só abriu" => compass::walked(s(1), s(3), s(4), s(5)),
                "paga" => compass::costly(s(1), s(3)),
                "estraga" => checks::ruins(s(1), s(3)),
                "pergunta" => yes(checks::asks(s(1))),
                other => panic!("nobody points at {other}"),
            }
        }
        "outro lugar" => {
            let apps = ["Paint", "Bloco de Notas", "Discord", "Krita", "Calculadora"].map(str::to_owned);
            let here = yonder::Here { apps: &apps, browser: None };
            match s(0) {
                "onde" => Some(yonder::to(s(1), here).join(", ")),
                "só abrir" => yes(yonder::only(s(1), here)),
                "é dela" => Some(yonder::meant(s(1), s(2), s(3)).to_string()),
                "conta" => Some(yonder::told(&Sight { others: s(1).split('|').filter(|o| !o.is_empty()).map(str::to_owned).collect(), ..Sight::default() })),
                other => panic!("nobody goes to {other}"),
            }
        }
        _ => panic!("nobody answers {what}"),
    }
}

/// What is said about the work on the screen, before it, while it goes on and after it.
fn worked(a: &[String]) -> Option<String> {
    let s = |i: usize| a.get(i).map_or("", String::as_str);
    let home = home(false);
    match s(0) {
        "resposta" => Some(match dross::of(s(2), s(1), s(1)) {
            None => "ok",
            Some(dross::Odd::Empty) => "vazia",
            Some(dross::Odd::Query) => "busca",
            Some(dross::Odd::Call) => "chamada",
            Some(dross::Odd::Thought) => "pensamento",
            Some(dross::Odd::Foreign) => "alfabeto",
            Some(dross::Odd::Tongue) => "idioma",
            Some(dross::Odd::Loop) => "repetida",
            Some(dross::Odd::Babble) => "confusa",
        }
        .to_owned()),
        "ia buscar" => Some(dross::wanted(s(1))),
        "de dentro" => Some(dross::bare(s(1))),
        "quebrada" => yes(dross::murky(s(1))),
        "não entendeu" => Some(dross::asking(s(1))),
        "critério" => yes(craft::fits(s(1), true)),
        "fala de si" => yes(deed::itself(s(1))),
        "responde" => yes(deed::answers(s(1), &home)),
        "corrige" => yes(deed::corrects(s(1))),
        "muda" => yes(deed::amends(s(1), &home)),
        "volta" => yes(deed::resumes(s(1), &home)),
        "junta" => Some(deed::mend(s(1), s(2), s(3))),
        "qual" => {
            let c = which::Which::read(s(1));
            Some(c.color.map(str::to_owned).or_else(|| which::Which::within(c.at, 3).map(|n| n.to_string())).unwrap_or(c.name))
        }
        "qual já dita" => Some(which::told(s(1))).filter(|w| !w.is_empty()),
        "aprende" => lesson::wanted(s(1)).map(|n| if n.is_empty() { "(sem nome)".to_owned() } else { n }),
        "endereço" => lesson::clean(s(1)),
        "guia" => yes(guide::wanted(s(1))),
        "procurado" => guide::sought(s(1)),
        "de olho" => vigil::wanted(s(1)),
        "para" => yes(amid::ends(s(1))),
        "segura" => {
            let state = [amid::State::None, amid::State::Works, amid::State::Asks, amid::State::Sure][s(2).parse::<usize>().expect("a number")];
            Some(if amid::holds(s(1), state, &home) { "fica" } else { "outro" }.to_owned())
        }
        "enquanto" => Some((amid::read(s(1), &home) as i32 + 1).to_string()),
        "data" => {
            clock::zone(-3 * 3600);
            Some(clock::human(s(1), s(2), moment("2026-12-30 09:00")))
        }
        other => panic!("nobody works with {other}"),
    }
}

/// Each game with what is known of it. None: that is not a list.
fn given(l: Option<Vec<gifts::Gift>>) -> Option<String> {
    let when = |t: Option<Moment>| t.map(|t| t.stamp()).unwrap_or_default();
    Some(l?.iter().map(|g| format!("{}|{}|{}|{}|{}|{}", g.title, g.shop, g.link, when(g.from), when(g.until), if g.key { "código" } else { "" })).collect::<Vec<_>>().join(" ¦ "))
}

fn none() -> String {
    "nada".to_owned()
}

fn dish(r: &cook::Recipe) -> String {
    let times: Vec<String> = r.steps.iter().map(|s| cook::wait(s).to_string()).collect();
    format!("{} / {} / {} / {} / {}", r.title, r.serves, r.needs.join("; "), r.steps.join("; "), times.join(" "))
}

/// The games of the stores: "name|store|state|got|total|size", with ";" between.
fn games(all: &str) -> Vec<stores::Game> {
    let state = |s: &str| ["down", "pause", "part", "wait", "check", "build", "leave", "old", "broken"].into_iter().find(|x| *x == s).unwrap_or("");
    let one = |p: &str| {
        let p: Vec<&str> = p.trim().split('|').collect();
        let n = |i: usize| p[i].parse().expect("a number");
        stores::Game { name: p[0].to_owned(), source: p[1].to_owned(), app: p[0].to_owned(), state: state(p[2]), got: n(3), total: n(4), size: n(5), ..stores::Game::default() }
    };
    all.split(';').filter(|p| !p.is_empty()).map(one).collect()
}

/// Everything at 40, the Bluetooth off and the Wi-Fi on. What was turned is written down.
struct Panel_(std::cell::RefCell<String>);

impl knobs::Panel for Panel_ {
    fn turn(&self, what: &str, to: i64) -> i64 {
        match what {
            "bluetooth?" => 0,
            "wifi?" => 1,
            w if w.ends_with('?') => 40,
            w => {
                self.0.borrow_mut().push_str(&format!(" {w}{to}"));
                1
            }
        }
    }
    fn tracks(&self) -> Option<Vec<knobs::Track>> {
        None
    }
    fn press(&self, _: &knobs::Track, _: knobs::Act) -> bool {
        false
    }
    fn nap(&self) {}
}

/// A house with nothing but the diary.
struct Alone(std::cell::RefCell<diary::Diary>);

/// A box with these letters: "uid¦head¦body" each.
struct Letters(Vec<String>, Moment);

/// What the server says, and nobody hears what it is told.
struct Script(std::io::Cursor<Vec<u8>>);

impl std::io::Read for Script {
    fn read(&mut self, to: &mut [u8]) -> std::io::Result<usize> {
        self.0.read(to)
    }
}

impl std::io::Write for Script {
    fn write(&mut self, from: &[u8]) -> std::io::Result<usize> {
        Ok(from.len())
    }
    fn flush(&mut self) -> std::io::Result<()> {
        Ok(())
    }
}

/// The house of the common cases: whoever is asked says yes, and what was sent is kept.
struct Dwelling {
    house: house::House,
    lan: yard::Lan,
    sent: std::cell::RefCell<String>,
}

fn morning() -> Moment {
    Moment::parse("2026-12-30 09:00").expect("an hour")
}

impl yard::Yard for Dwelling {
    fn house(&self) -> house::House {
        self.house.clone()
    }
    fn lan(&self) -> yard::Lan {
        self.lan.clone()
    }
    fn edit(&self, _: &dyn Fn(&mut yard::Lan)) -> bool {
        false
    }
    fn cams(&self) -> Vec<boxbox_agente::cam::Cam> {
        Vec::new()
    }
    fn mine(&self, _: &str) -> Option<String> {
        Some("192.168.0.10".to_owned())
    }
    fn ask(&self, q: &yard::Web) -> Option<yard::Back> {
        let body = match q.post {
            Some((_, body)) => {
                *self.sent.borrow_mut() = format!("{} {body} ", q.url.strip_prefix("http://127.0.0.1/api/services/")?);
                "[]"
            }
            None if q.url.ends_with("sensor.t") => r#"{"state":"23.4","attributes":{"unit_of_measurement":"°C"}}"#,
            None => r#"{"state":"unknown","attributes":{"unit_of_measurement":"%"}}"#,
        };
        Some(yard::Back { code: 200, body: body.as_bytes().to_vec() })
    }
    fn line(&self, _: &str, _: u16, _: &[u8], _: bool) -> Option<Vec<u8>> {
        None
    }
    fn proof(&self, _: &str, _: &str) -> Option<[String; 3]> {
        None
    }
    fn photo(&self, _: &boxbox_agente::cam::Cam, _: &[u8]) -> Option<String> {
        None
    }
    fn world(&self) -> i64 {
        0
    }
}

impl post::Post for Letters {
    fn address(&self) -> String {
        String::new()
    }
    fn read(&self, what: &post::Query) -> Result<Vec<post::Letter>, post::Fault> {
        let l: Vec<Vec<&str>> = self.0.iter().map(|l| l.split('¦').collect()).collect();
        let mut says = format!("* OK pronto\r\nb1 OK\r\n* 9 EXISTS\r\nb2 OK [READ-ONLY]\r\n* SEARCH {}\r\nb3 OK\r\n", l.iter().map(|p| p[0]).collect::<Vec<_>>().join(" "));
        for p in &l {
            says += &format!("* 1 FETCH (UID {} BODY[HEADER.FIELDS (FROM)] {{{}}}\r\n{} BODY[TEXT]<0> {{{}}}\r\n{})\r\n", p[0], p[1].len(), p[1], p[2].len(), p[2]);
        }
        let mut wire = Script(std::io::Cursor::new((says + "b4 OK\r\n").into_bytes()));
        mailman::read(&mut wire, &mailman::Who { address: "", key: "x" }, what, self.1, 0)
    }
    fn send(&self, _: &Json) -> String {
        unreachable!("nobody said yes")
    }
}

impl kit::House for Alone {
    fn stopped(&self) -> bool {
        false
    }

    fn diary(&self) -> diary::Diary {
        self.0.borrow().clone()
    }

    fn edit(&self, change: &mut dyn FnMut(&mut diary::Diary) -> String) -> Result<String, String> {
        Ok(change(&mut self.0.borrow_mut()))
    }

    fn old(&self) -> Vec<Json> {
        Vec::new()
    }

    fn step(&self, _: &str) {}

    fn search(&self, _: &str) -> kit::Found {
        Err(None)
    }
    fn gifts(&self) -> String {
        String::new()
    }
    fn own(&self, _: &boxbox_agente::own::Own) -> Option<String> {
        None
    }
    fn battery(&self) -> bool {
        true
    }
    fn folder(&self, _: &str) -> String {
        String::new()
    }
    fn sheet(&self, _: &str, _: &str, _: &str, _: &str) -> Result<(Json, String), String> {
        Err(String::new())
    }
    fn source(&self, _: &str) -> Result<String, String> {
        Err(String::new())
    }
    fn page(&self, _: &str) -> String {
        "Loja\nPreços".to_owned()
    }

    fn rate(&self, _: &str, _: facts::Decimal, _: bool) -> String {
        String::new()
    }

    fn weather(&self, _: &str, _: i64) -> String {
        String::new()
    }

    fn computer(&self) -> String {
        String::new()
    }

    fn files(&self, _: &shelf::Files) -> String {
        String::new()
    }

    fn read(&self, _: &str) -> String {
        "nota.txt\noi".to_owned()
    }

    fn make(&self, _: &str, _: &str, _: &str) -> Result<String, String> {
        Err(String::new())
    }

    fn order(&self, _: &str, _: &str, _: &str) -> Result<(&'static str, Json, String), String> {
        Err(String::new())
    }

    fn shift(&self, _: &str, _: &Json) -> String {
        String::new()
    }
}

fn start_diary(s: &str) -> diary::Diary {
    if s.is_empty() { diary::Diary::default() } else { diary::Diary::read(s).expect("a diary") }
}

/// The sentences between "¦". "+5 " in front: five minutes later. "? ": it was not for a rule.
fn tasked(d: &mut diary::Diary, now: &mut clock::Moment, all: &str) -> Vec<String> {
    let home = Home { windows: true, ..Home::default() };
    let able = tasks::Able { acts: &|s| voice::acts(s, &home), lacks: &|_, _| None, battery: &|| true, mail: &|| true };
    all.split('¦').map(|part| {
        let mut x = part.trim();
        if let Some((n, rest)) = x.strip_prefix('+').and_then(|r| r.split_once(' ')) {
            *now = now.plus(n.parse::<i64>().expect("minutes") * 60);
            x = rest;
        }
        match tasks::answer(x, d, *now, &able) {
            None => "nada".to_owned(),
            Some(tasks::Reply::Says(says)) => says.replace('\n', " / "),
            Some(tasks::Reply::Asks(..)) => "pergunta".to_owned(),
        }
    }).collect()
}

fn talked(d: &mut diary::Diary, now: &mut Moment, all: &str) -> Vec<String> {
    let acts = |s: &str| voice::acts(s, &home(false));
    let mut out = Vec::new();
    for mut x in all.split('¦').map(str::trim).filter(|x| !x.is_empty()) {
        if let Some((n, rest)) = x.strip_prefix('+').and_then(|r| r.split_once(' ')) {
            (*now, x) = (now.plus(n.parse::<i64>().expect("minutes") * 60), rest);
        }
        let (free, x) = x.strip_prefix("? ").map_or((false, x), |r| (true, r));
        let says = if free { "Certo.".to_owned() } else { chat::rules(if lang::en() { english::turn(x) } else { None }.as_deref().unwrap_or(x), d, *now, &Vec::new).unwrap_or_else(|| "nada".to_owned()) };
        d.heard(true, x, *now, &diary::How { quick: !free, acts: Some(&acts), ..diary::How::default() });
        d.heard(false, &says, *now, &diary::How::default());
        out.push(says.replace('\n', " / "));
    }
    out
}

/// What is in the diary, in the same words for the two versions.
fn dump(d: &diary::Diary) -> String {
    let all = Json::read(&d.write()).expect("JSON");
    let topics = all.get("Topics").map_or(Vec::new(), |l| l.list().to_vec());
    let topic = |id: &str| topics.iter().find(|t| t.text("Id") == id).map_or(id.to_owned(), |t| t.text("Name"));
    let mut out = Vec::new();
    let value = |v: Option<&Json>, name: &str| match v {
        Some(Json::Bool(b)) => if *b { "sim" } else { "não" }.to_owned(),
        Some(Json::Number(n)) => rounded(*n),
        Some(Json::Text(s)) if name == "Topic" || name == "Doubt" => topic(s),
        Some(Json::Text(s)) => s.replace('\n', " / "),
        Some(Json::List(l)) => l.iter().filter_map(Json::str).collect::<Vec<_>>().join(" "),
        _ => String::new(),
    };
    for (list, fields) in [("Alarms", "Kind Text At Made"), ("Shopping", "Name Done"), ("Money", "Value Title Group Time Earned"), ("Pacts", "What Mine Due Done Timed"), ("Events", "Title At Minutes"), ("Notes", "Text Time"), ("Memories", "Text Time"), ("Topics", "Name Time Count About Doubt"), ("Talk", "Mine Topic")] {
        let l = all.get(list).map_or(&[][..], Json::list);
        if !l.is_empty() {
            out.push(format!("{list}: {}", l.iter().map(|x| fields.split(' ').map(|f| value(x.get(f), f)).collect::<Vec<_>>().join("|")).collect::<Vec<_>>().join("; ")));
        }
    }
    let none = Json::Null;
    let setup = all.get("Setup").unwrap_or(&none);
    for (name, v) in [("Refused", all.get("Refused")), ("Last", all.get("Last")), ("City", all.get("City")), ("Name", setup.get("Name")), ("Mode", setup.get("Mode"))] {
        let v = value(v, name);
        if !v.is_empty() && v != "normal" {
            out.push(format!("{name}: {v}"));
        }
    }
    if all.flag("Unsure") == Some(true) {
        out.push("Unsure".to_owned());
    }
    out.join(" # ")
}

fn figure(f: &sequel::Figure) -> String {
    format!("{} = {} {}", f.name, f.value.normalize(), f.unit).trim_end().to_owned()
}

/// "eu: moro em Recife|ia: que bom": the last lines of a conversation.
fn spoken(l: &str) -> Vec<voice::Said> {
    let line = |x: &str| voice::Said { mine: x.starts_with("eu: "), text: x[4..].to_owned() };
    l.split('|').filter(|x| !x.is_empty()).map(line).collect()
}

/// Windows rounds on its way when it changes the size of a picture or fills a shape, and nobody knows where. Only there the answers may be
/// this far: two steps of 255 in a color, one dot at the edge of what is painted, and a few of the thinnest lines.
fn near(kind: &str, a: &str, b: &str) -> bool {
    let (a, b): (Vec<&str>, Vec<&str>) = (a.split(' ').collect(), b.split(' ').collect());
    let number = |s: &str| s.parse::<u32>().ok();
    let within = |a: &str, b: &str, most: u32| a == b || number(a).zip(number(b)).is_some_and(|(a, b)| a.abs_diff(b) <= most);
    let color = |s: &str| if s.len() == 6 { u32::from_str_radix(s, 16).ok() } else { number(s).map(|v| v * 0x01_0101) };
    let alike = |a: &str, b: &str| color(a).zip(color(b)).is_some_and(|(a, b)| [16, 8, 0].iter().all(|s| (a >> s & 255).abs_diff(b >> s & 255) <= 2));
    a.len() == b.len()
        && a.iter().zip(&b).all(|(a, b)| match kind {
            "imagem em outro tamanho" => alike(a, b),
            "onde pinta de novo" | "desenho de fora" => within(a, b, 10),
            "quantos riscos" => within(a, b, 5),
            _ => false,
        })
}

/// The computer that another program asks about.
struct Near(std::cell::RefCell<diary::Diary>, porter::Measures);

impl porter::Host for Near {
    fn now(&self) -> Moment {
        Moment::new(2026, 12, 30, 9, 0).expect("a moment")
    }
    fn measures(&self) -> porter::Measures {
        self.1.clone()
    }
    fn games(&self) -> Vec<porter::Game> {
        Vec::new()
    }
    fn diary(&self) -> Result<diary::Diary, String> {
        Ok(self.0.borrow().clone())
    }
    fn edit(&self, change: &mut dyn FnMut(&mut diary::Diary)) -> bool {
        change(&mut self.0.borrow_mut());
        true
    }
    fn hides(&self) -> Vec<String> {
        Vec::new()
    }
    fn rings(&self, _: &str) {}
}

/// Another program of this computer at the door: what is hidden, who comes in, and what is answered.
fn visited(a: &[String]) -> String {
    const KEY: &str = "chave-de-teste-que-ninguem-adivinha";
    let s = |i: usize| a.get(i).map_or("", String::as_str);
    match s(0) {
        "cobre" => return porter::cover(s(1), &[]),
        "chaves" => return porter::masked(s(1)),
        _ => {}
    }
    let free = if s(0).starts_with("porta") { "" } else { s(2) };
    let porch = porter::Porch { on: s(0) != "porta fechada", mark: KEY.to_owned(), free: free.split(',').filter(|f| !f.is_empty()).map(str::to_owned).collect(), ..porter::Porch::default() };
    let mut p = porter::Porter::default();
    if s(0).starts_with("porta") {
        let size = if s(4) == "-" { String::new() } else { format!("\r\nContent-Length: {}", s(4).len()) };
        let head = format!("{} {} HTTP/1.1{}{size}", s(1), s(2), s(3).split(';').filter(|h| !h.is_empty()).map(|h| format!("\r\n{}", h.replace("CHAVE", KEY))).collect::<String>());
        let mut near = |body: &str, head: &porter::Head| p.take(body, head, &porch, &beside(""), &mut |_, _| ()).0;
        let came = porter::Porter::default().admit(&head, &porch, 0, &|k| k == KEY, 0);
        return match came {
            Err(code) => code,
            Ok((head, _)) => near(s(4), &head),
        }.to_string();
    }
    let head = s(1).split(';').filter_map(|h| h.split_once(':')).map(|(n, v)| (n.to_owned(), v.trim().to_owned())).collect();
    let (code, said) = p.take(s(3), &head, &porch, &beside(s(4)), &mut |_, _| ());
    format!("{code} {}", said.map_or("nada".to_owned(), |j| j.write()))
}

fn beside(measures: &str) -> Near {
    let n: Vec<Option<f64>> = measures.split(' ').map(|v| v.parse().ok().filter(|v: &f64| *v >= 0.0)).chain([None; 12]).collect();
    let m = porter::Measures { cpu: [n[0], n[1], n[2], n[3]], gpu: [n[4], n[5], n[6], n[7]], video: [n[8], n[9]], memory: [n[10], n[11]], game: None };
    let d = r#"{"Alarms":[{"Kind":"timer","Text":"bolo","At":"2026-12-30 09:20:00"},{"Kind":"reminder","Text":"ligar para o Leo","At":"2026-12-30 11:00:00"}]}"#;
    Near(std::cell::RefCell::new(diary::Diary::read(d).expect("a diary")), m)
}

/// What is accepted as a program of others, what may get an "always", the question, and the shape of the data.
fn lent(a: &[String]) -> String {
    let s = |i: usize| a.get(i).map_or("", String::as_str);
    if s(0) == "liga" {
        let one = |p: &mcp::Plug| {
            let env: String = p.env.iter().map(|(n, v)| format!(" {n}={v}")).chain(p.headers.iter().map(|(n, v)| format!(" {n}: {v}"))).collect();
            format!("{} [{}] {}{env}", p.name, p.id, p.says())
        };
        return mcp::parse(s(1)).map_or_else(|why| why, |l| l.iter().map(one).collect::<Vec<_>>().join(" + "));
    }
    if s(0) == "forma" {
        return mcp::shape(&Json::read(s(1)).expect("JSON"), 0).write();
    }
    let g = mcp::Gift { name: s(1).to_owned(), about: s(2).to_owned(), shape: s(3).to_owned(), reads: s(0) != "calma sem dizer", free: false };
    let with = if s(4).is_empty() { Json::Map(Vec::new()) } else { Json::read(s(4)).expect("JSON") };
    if s(0) == "pergunta" {
        return mcp::tell(&mcp::Plug { name: "Lua".to_owned(), ..mcp::Plug::default() }, &g, &with).replace('\n', " / ");
    }
    if mcp::calm_with(&g, &with) { "sempre" } else { "toda vez" }.to_owned()
}

fn same(name: &str, all: &str, least: usize) {
    let (mut seen, mut wrong) = (0, Vec::new());
    for line in all.lines().filter(|l| !l.is_empty() && !l.starts_with('#')) {
        let f: Vec<String> = line.split('\t').map(unescaped).collect();
        assert!(f.len() > 2, "{line}");
        if f[1].starts_with("disco") {
            continue;
        }
        let got = answer(&f[1], &f[2..]).unwrap_or_else(|| "nada".to_owned());
        seen += 1;
        if got != f[0] && !near(&f[1], &f[0], &got) {
            wrong.push(format!("{line}\n    -> {got}"));
        }
    }
    println!("{name}: {seen} cases");
    assert!(seen >= least && wrong.is_empty(), "{name}: {seen} read, {} wrong:\n{}", wrong.len(), wrong.join("\n"));
}

#[test]
fn checks_the_screen_like_the_csharp() {
    same("conferencias.txt", include_str!("../../casos/conferencias.txt"), 700);
}

#[test]
fn understands_like_the_csharp() {
    same("pedidos.txt", include_str!("../../casos/pedidos.txt"), 190);
}

#[test]
fn reads_steps_and_remembers_like_the_csharp() {
    same("memoria.txt", include_str!("../../casos/memoria.txt"), 120);
}

/// Each slide: what it is about, what is said aloud, and what is drawn on it, with its colors. Not where nor how big: the letters are others.
fn slides(text: &str) -> String {
    let drawn = |i: &deck::Item| {
        let (kind, t) = match &i.what {
            deck::What::Box => ("box", String::new()),
            deck::What::Round => ("round", String::new()),
            deck::What::Text { text, .. } => ("text", text.replace('\n', "/")),
            deck::What::List(l, _) => ("list", l.join("/")),
            deck::What::Grid { rows, .. } => ("grid", rows.iter().map(|r| r.join("|")).collect::<Vec<_>>().join("/")),
            deck::What::Bars(l, unit) => ("bars", format!("{} {unit}", l.iter().map(|(n, v)| format!("{n}={v}")).collect::<Vec<_>>().join("/"))),
        };
        format!("{kind} {} {} {t}", i.ink, i.fill)
    };
    let one = |s: &deck::Slide| format!("{} ({}) {}: {}", s.title, s.note, s.back, s.drawn.iter().filter(|i| i.role != "number").map(drawn).collect::<Vec<_>>().join("; "));
    deck::Deck::read(text).slides.iter().map(one).collect::<Vec<_>>().join(" ¦ ")
}

/// The ones that the C# answers through `casos/Comuns.cs`, put beside its tests only while they are compiled. The kind "disco" is
/// answered by tests/arquivos.rs of boxbox-linha, that is who touches the disk.
#[test]
fn does_the_same_as_the_csharp() {
    same("comuns.txt", include_str!("../../casos/comuns.txt"), 20);
}

#[test]
fn knows_the_ways_like_the_csharp() {
    same("rotinas.txt", include_str!("../../casos/rotinas.txt"), 110);
}
