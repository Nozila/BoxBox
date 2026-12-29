//! The same cases and the same words as the C#, read from the same files. What passes here and not there, or the other way
//! round, is a difference between the two.
use boxbox_guarda::guard::Area;
use boxbox_guarda::{guard, patterns as p, Question, Sight, Spot, Step, Verdict};

fn plain(s: &str) -> String {
    let (mut out, mut rest) = (String::new(), s);
    while let Some(i) = rest.find('\\') {
        out.push_str(&rest[..i]);
        rest = &rest[i + 1..];
        if let Some(four) = rest.strip_prefix('u').and_then(|r| r.get(..4)) {
            out.extend(u32::from_str_radix(four, 16).ok().and_then(char::from_u32));
            rest = &rest[5..];
        } else {
            out.push('\\');
            rest = rest.strip_prefix('\\').unwrap_or(rest);
        }
    }
    out + rest
}

fn lines(all: &str) -> impl Iterator<Item = &str> {
    all.lines().filter(|l| !l.is_empty() && !l.starts_with('#'))
}

/// "botão:Excluir 100 100 120 40"
fn thing(said: &str) -> Spot {
    let mut p = said.rsplitn(5, ' ');
    let mut n = || p.next().and_then(|n| n.parse().ok()).expect("a number");
    let (h, w, y, x) = (n(), n(), n(), n());
    let (kind, name) = p.next().and_then(|s| s.split_once(':')).expect("kind:name");
    Spot { kind: kind.to_owned(), name: name.to_owned(), place: Area { x, y, w, h }, ..Spot::default() }
}

#[test]
fn answers_like_the_csharp() {
    let (mut seen, mut wrong) = (0, Vec::new());
    for line in lines(include_str!("../../casos/travas.txt")) {
        let f: Vec<String> = line.split('\t').map(plain).collect();
        assert!(f.len() == 10 || f.len() == 11, "{line}");
        let step = Step { verb: f[1].clone(), target: f[2].clone(), text: Some(f[3].clone()).filter(|t| !t.is_empty()), ..Step::default() };
        let mut at = Spot { kind: f[4].clone(), name: f[5].clone(), ..Spot::default() };
        let mut window = Sight { app: f[6].clone(), title: f[7].clone(), address: f[8].clone(), ..Sight::default() };
        if let Some(others) = f.get(10) {
            at.place = Area { x: 130, y: 110, w: 60, h: 20 };
            window.place = Area { x: 0, y: 0, w: 1000, h: 1000 };
            window.spots.push(at.clone());
            window.spots.extend(others.split(';').map(thing));
        }
        let q = Question {
            step: &step,
            at: Some(&at).filter(|a| !a.kind.is_empty()),
            window: Some(&window).filter(|w| !w.app.is_empty()),
            request: &f[9],
            last_box: "",
            never: &[],
            buys: false,
        };
        let got = match guard::judge(&q).verdict {
            Verdict::Go => "Go",
            Verdict::Ask => "Ask",
            Verdict::No => "No",
        };
        seen += 1;
        if got != f[0] {
            wrong.push(format!("{line} -> {got}"));
        }
    }
    assert!(seen > 30 && wrong.is_empty(), "{seen} read, wrong:\n{}", wrong.join("\n"));
}

#[test]
fn looks_for_the_same_words() {
    let mut seen = 0;
    for line in lines(include_str!("../../casos/padroes.txt")) {
        let (name, words) = line.split_once(" = ").expect("name = words");
        let same = match name {
            "Peeks" => words == p::PEEKS,
            "Money" => words == p::MONEY,
            "Cash" => words == p::CASH,
            "Goods" => words == p::GOODS,
            "Ending" => words == p::ENDING,
            "Risky" => words == p::RISKY,
            "Vault" => words == p::VAULT,
            "Bank" => words == p::BANK,
            "BankTitle" => words == p::BANK_TITLE,
            "Talks" => words == p::TALKS,
            "TalkBox" => words == p::TALK_BOX,
            "Script" => words == p::SCRIPT,
            "Private" => words == p::PRIVATE,
            "Shop" => words == p::SHOP,
            "Places" => p::PLACES.contains(&words),
            "Panels" => p::PANELS.contains(&words),
            _ => false,
        };
        assert!(same, "{name}");
        seen += 1;
    }
    assert!(seen > 14 + p::PLACES.len());
}
