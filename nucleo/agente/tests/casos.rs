//! The same cases as the C#, read from the same files by src/TestsAgent.cs. What passes here and not there, or the other way
//! round, is a difference between the two.
use boxbox_agente::clock::{self, Moment, Remind};
use boxbox_agente::form::{self, Form};
use boxbox_agente::{checks, course, lists, money, proofs, ranks, recall, steps, sums, talk};
use boxbox_guarda::guard::{judge, Area, Question, Sight, Spot, Step};

/// `\n`, `\t`, `\\` and `\uXXXX`.
fn unescaped(s: &str) -> String {
    let (mut out, mut c) = (String::new(), s.chars());
    while let Some(x) = c.next() {
        if x != '\\' {
            out.push(x);
            continue;
        }
        match c.next() {
            Some('n') => out.push('\n'),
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

/// "Título|botão:Sair|item:Som (não dá)": a window, with the things on it. "" is no window.
fn window(s: &str) -> Option<Sight> {
    let mut parts = s.split('|');
    let title = parts.next().filter(|t| !t.is_empty())?;
    let spot = |p: &str| {
        let (kind, name) = p.split_once(':').expect("kind:name");
        let (name, off) = name.strip_suffix(" (não dá)").map_or((name, false), |n| (n, true));
        Spot { kind: kind.to_owned(), name: name.to_owned(), off, ..Spot::default() }
    };
    Some(Sight { app: "app.exe".to_owned(), title: title.to_owned(), spots: parts.map(spot).collect(), ..Sight::default() })
}

/// The first screen of all, "" when there was none.
fn start(s: &str) -> Option<&str> {
    Some(s).filter(|s| !s.is_empty())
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

/// None is "nada" in the files.
fn answer(what: &str, a: &[String]) -> Option<String> {
    let s = |i: usize| a.get(i).map_or("", String::as_str);
    let past = |list: &str| {
        let l: Vec<String> = list.split('|').map(str::to_owned).collect();
        move |n: &str| l.iter().any(|x| x == n)
    };
    let step = |i: usize| Step { verb: s(i).to_owned(), target: s(i + 1).to_owned(), ..Step::default() };
    match what {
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
        "ganha da lista" => ranks::ranked(s(0), s(1), s(2)),
        "sumiu" => proofs::gone(s(0), s(1), start(s(2)), s(3)),
        "virou" => proofs::turned(s(0), s(1), start(s(2)), s(3)),
        "passou a chamar" => proofs::named(s(0), s(1), start(s(2)), s(3)),
        "hora dita" => yes(proofs::same_hour(s(0), s(1))),
        "virou o contrário" => checks::flipped(window(s(0)).as_ref(), window(s(1)).as_ref(), s(2)),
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
            let form = Form { verb: f(0), target: f(1), number, text: f(3), idea: f(4), now: f(5) };
            form.line(&window(s(6)).unwrap_or_default())
        }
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
        "raízes" => Some(recall::stems(s(0)).join(" ")),
        "parecida" => Some(rounded(recall::alike(s(0), s(1)))),
        "acha" => {
            let texts: Vec<&str> = s(1).split('|').collect();
            let hits: Vec<String> = recall::find(s(0), &texts).iter().map(usize::to_string).collect();
            Some(hits.join(" ")).filter(|l| !l.is_empty())
        }
        "sozinha" => yes(recall::alone(s(0))),
        "título" => Some(recall::title(s(0))),
        _ => panic!("nobody answers {what}"),
    }
}

fn same(name: &str, all: &str, least: usize) {
    let (mut seen, mut wrong) = (0, Vec::new());
    for line in all.lines().filter(|l| !l.is_empty() && !l.starts_with('#')) {
        let f: Vec<String> = line.split('\t').map(unescaped).collect();
        assert!(f.len() > 2, "{line}");
        let got = answer(&f[1], &f[2..]).unwrap_or_else(|| "nada".to_owned());
        seen += 1;
        if got != f[0] {
            wrong.push(format!("{line}\n    -> {got}"));
        }
    }
    println!("{name}: {seen} cases");
    assert!(seen >= least && wrong.is_empty(), "{name}: {seen} read, {} wrong:\n{}", wrong.len(), wrong.join("\n"));
}

#[test]
fn checks_the_screen_like_the_csharp() {
    same("conferencias.txt", include_str!("../../casos/conferencias.txt"), 470);
}

#[test]
fn understands_like_the_csharp() {
    same("pedidos.txt", include_str!("../../casos/pedidos.txt"), 190);
}

#[test]
fn reads_steps_and_remembers_like_the_csharp() {
    same("memoria.txt", include_str!("../../casos/memoria.txt"), 40);
}
