//! The shopping list as people speak of it, "põe leite e ovo na lista", "acabou o café": `Grocery` of src/Talk.cs.
use crate::talk::{is_in, join, one_of, read, upper, Word};
use boxbox_guarda::text::{plain, units, words};

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Order {
    Add(Vec<String>),
    Remove(Vec<String>),
    Read,
    Clear,
}

const ADD: &str = "poe coloca coloque colocar bota bote botar adiciona adicione adicionar inclui inclua incluir acrescenta acrescente acrescentar anota anote anotar joga jogar mete";
const TAKE: &str = "tira tire tirar remove remova remover apaga apague apagar risca risque riscar";
const ARTICLES: &str = "o a os as um uma uns umas de do da dos das mais pra para";
const NOT: &str = "mercado compras feira bateria tempo paciencia reuniao aula jogo filme dinheiro lista isso aquilo tudo nada fps ram memoria espaco";
const HOURS: &str = "minuto minutos hora horas segundo segundos dia dias semana semanas";
const OVER: [&str; 10] = [
    "acabou",
    "acabaram",
    "ta acabando",
    "esta acabando",
    "preciso comprar",
    "precisa comprar",
    "tem que comprar",
    "temos que comprar",
    "falta comprar",
    "faltou",
];

/// Without the courtesies at the beginning, at most three of them.
pub(crate) fn without(t: &mut Vec<Word>, set: &str) {
    let n = t.iter().take(3).take_while(|w| is_in(&w.n, set)).count();
    t.drain(..n);
}

/// The words in one line, with a space after each.
pub(crate) fn line(t: &[Word]) -> String {
    t.iter().map(|w| w.n.clone() + " ").collect()
}

/// None when it is not about the shopping list.
pub fn parse(text: &str) -> Option<Order> {
    let mut t = read(text);
    t.retain(|w| w.raw != "?");
    without(&mut t, "eu pode me vai por favor");
    if t.is_empty() {
        return None;
    }
    let all = line(&t);
    let list = t.iter().position(|w| w.n == "lista");
    let named = list.is_some_and(|l| l > 0);
    if named && one_of(&t, 0, "limpa limpar zera zerar esvazia esvaziar") {
        return Some(Order::Clear);
    }
    let changes = t.iter().any(|w| is_in(&w.n, ADD) || is_in(&w.n, TAKE));
    if list.is_some() && one_of(&t, 0, "o oque que le ler leia qual quais fala mostra como lista minha") && !changes
        || all.starts_with("o que falta comprar")
        || all.starts_with("que falta comprar")
    {
        return Some(Order::Read);
    }
    let (remove, from) = if named && one_of(&t, 0, TAKE) {
        (true, 1)
    } else if all.starts_with("ja comprei ") {
        (true, 2)
    } else if named && one_of(&t, 0, ADD) {
        (false, 1)
    } else {
        let s = OVER.iter().find(|s| all.strip_prefix(**s).is_some_and(|r| r.starts_with(' ')))?;
        (false, s.split(' ').count())
    };
    let l = items(&t, from, list);
    if l.is_empty() {
        return None;
    }
    Some(if remove { Order::Remove(l) } else { Order::Add(l) })
}

fn items(t: &[Word], mut from: usize, list: Option<usize>) -> Vec<String> {
    let mut to = t.len();
    if let Some(at) = list.filter(|l| *l >= from) {
        to = at;
        while to > from && one_of(t, to - 1, "na da pra para a nossa minha") {
            to -= 1;
        }
        if to == from {
            (from, to) = (at + 1, t.len());
        }
    }
    let Some(said) = t.get(from..to) else { return Vec::new() };
    said.split(|w| w.raw == "," || w.raw == "e").filter_map(item).collect()
}

fn item(mut one: &[Word]) -> Option<String> {
    while let [first, rest @ ..] = one {
        if !is_in(&first.n, ARTICLES) {
            break;
        }
        one = rest;
    }
    while let [rest @ .., last] = one {
        if !is_in(&last.n, "ai tambem hoje agora por favor") {
            break;
        }
        one = rest;
    }
    let name = join(one, 0, one.len());
    let good = (1..=5).contains(&one.len()) && units(&name) >= 2 && !is_in(&plain(&name), NOT);
    (good && !one.iter().any(|w| is_in(&w.n, HOURS))).then(|| upper(&name))
}

/// Joins repeated things: no accent, no article, simple singular.
pub fn key(name: &str) -> String {
    let mut w = words(name);
    w.retain(|x| !is_in(x, ARTICLES));
    if let Some(last) = w.last_mut().filter(|l| units(l) > 3 && l.ends_with('s')) {
        last.pop();
    }
    w.join(" ")
}
