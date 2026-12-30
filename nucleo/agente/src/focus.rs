//! What of a long page is worth telling: when everything does not fit, what the request speaks of comes first, instead of whatever
//! happens to be written at the top. Focus of src/Focus.cs.
use crate::inquiry::stretch;
use crate::method::{about, shares, usable};
use crate::rx::rx;
use crate::sight::{chosen, line, list as plainly};
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::{short, units};
use std::collections::HashSet;

/// Which of these stay, by their place among them. `size` is what each one costs and `most` how much there is. None when all fit.
fn pick(all: &[&Spot], ask: &[String], size: &[usize], most: usize) -> Option<HashSet<usize>> {
    if size.iter().sum::<usize>() <= most {
        return None;
    }
    let mut worth = vec![0; all.len()];
    for (i, s) in all.iter().enumerate() {
        let said = if s.secret { "" } else { s.value.as_str() };
        let same = shares(&format!("{} {said}", s.name), ask);
        let own = match s.kind.as_str() {
            "campo" | "caixa" | "opção" | "lista" => 40,
            "botão" | "aba" | "menu" => 30,
            "texto" if units(&s.name) > 40 || rx!(r"\d").hit(&s.name) => 26,
            "texto" => 12,
            _ => 20,
        };
        worth[i] = worth[i].max(if same > 0 { 100 + 10 * same } else { own });
        if same > 0 {
            // What is written right after it is what it says.
            for w in worth.iter_mut().skip(i + 1).take(2) {
                *w = (*w).max(60);
            }
        }
    }
    let mut order: Vec<usize> = (0..all.len()).collect();
    order.sort_by_key(|i| std::cmp::Reverse(worth[*i]));
    let (mut kept, mut left) = (HashSet::new(), most);
    for i in order {
        if size[i] <= left {
            kept.insert(i);
            left -= size[i];
        }
    }
    Some(kept)
}

/// The screen in words, as [`plainly`] writes it, letter by letter, while everything fits.
pub fn list(s: &Sight, request: &str, most: usize) -> String {
    if s.shut.is_some() {
        return plainly(s, most);
    }
    let ask = about(request);
    let mut named: HashSet<&str> = s.spots.iter().filter(|x| x.kind != "texto").map(|x| x.name.as_str()).collect();
    let tells = |x: &Spot| !x.name.is_empty() || !x.value.is_empty() || matches!(x.kind.as_str(), "campo" | "imagem");
    let all: Vec<(usize, &Spot)> = s.spots.iter().enumerate().filter(|(_, x)| tells(x) && (x.kind != "texto" || named.insert(&x.name))).collect();
    let size: Vec<usize> = all.iter().map(|(i, x)| units(&line(i + 1, x)) + 1).collect();
    let few = pick(&all.iter().map(|x| x.1).collect::<Vec<_>>(), &ask, &size, most);
    let screen = match few {
        None => plainly(s, most),
        Some(kept) => chosen(s, &kept.into_iter().map(|k| all[k].0).collect()) + "\n(há mais coisas, role para ver)",
    };
    screen + &far(s, &ask)
}

/// The same for an AI that receives a list with a fixed number of things.
pub fn few(s: &Sight, request: &str, most: usize) -> Option<Sight> {
    if s.shut.is_some() {
        return None;
    }
    let all: Vec<&Spot> = s.spots.iter().filter(|x| !x.name.is_empty() || x.kind == "campo").collect();
    let kept = pick(&all, &about(request), &vec![1; all.len()], most)?;
    let spots = all.into_iter().enumerate().filter(|(i, _)| kept.contains(i)).map(|(_, x)| x.clone()).collect();
    Some(Sight { spots, ..s.clone() })
}

/// What the request names and is below or above what can be seen: it can be used by its name, without going down the page to find
/// it. Only what says more of the request than anything in sight.
fn far(s: &Sight, ask: &[String]) -> String {
    if ask.is_empty() || s.rest.is_empty() {
        return String::new();
    }
    let best = s.spots.iter().filter(|x| usable(x)).map(|x| shares(&x.name, ask)).max().unwrap_or(0);
    let need = (best + 1).max(if ask.len() > 2 { 2 } else { 1 });
    let mut had: HashSet<&str> = s.spots.iter().map(|x| x.name.as_str()).collect();
    let fits = |x: &&Spot| usable(x) && (3..=90).contains(&units(&x.name)) && shares(&x.name, ask) >= need;
    let l: Vec<String> = s.rest.iter().filter(fits).filter(|x| had.insert(&x.name)).take(6).map(|x| format!("- {} {}", x.kind, short(&x.name, 90))).collect();
    if l.is_empty() { String::new() } else { format!("\n\nFora da vista, use pelo nome, sem número:\n{}", l.join("\n")) }
}

/// The stretch of the page that speaks of the question and is not in sight, without the menus: reading it is cheaper than going down
/// the page one screen at a time. None when there is none.
pub fn reading(s: &Sight, request: &str) -> Option<String> {
    let ask = about(request);
    if s.shut.is_some() || s.texts.len() < 12 || ask.is_empty() {
        return None;
    }
    let seen: HashSet<String> = s.spots.iter().map(|x| x.name.replace('\n', " ")).collect();
    // Short words among short words, with no number, are a menu.
    let small = |i: Option<usize>| i.and_then(|i| s.texts.get(i)).is_none_or(|t| units(t) < 25 && !rx!(r"\d").hit(t));
    let (mut once, mut hidden, mut l) = (HashSet::new(), false, Vec::new());
    for (i, raw) in s.texts.iter().enumerate() {
        let t = raw.trim();
        if t.is_empty() || !once.insert(t) {
            continue;
        }
        let same = shares(t, &ask) > 0;
        hidden |= same && !seen.contains(raw);
        if same || !(small(Some(i)) && small(i.checked_sub(1)) && small(Some(i + 1))) {
            l.push(t);
        }
    }
    (hidden && l.len() > 1).then(|| format!("Janela: {} - {}\n{}", s.app, short(&s.title, 120), stretch(&l.join("\n"), request, 3500)))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn what_was_asked_about_is_told_even_at_the_end() {
        let spot = |kind: &str, name: &str| Spot { kind: kind.into(), name: name.into(), ..Spot::default() };
        let mut s = Sight { app: "chrome.exe".into(), title: "Conta".into(), ..Sight::default() };
        s.spots = (0..120).map(|i| spot("link", &format!("Seção número {i}"))).collect();
        s.spots.extend([spot("texto", "Vencimento do boleto"), spot("texto", "18/03"), spot("botão", "Fechar")]);
        let ask = "que dia vence o boleto";
        let l = list(&s, ask, 1000);
        assert!(!plainly(&s, 1000).contains("Vencimento"));
        for x in ["121 texto Vencimento do boleto", "122 texto 18/03", "123 botão Fechar", "há mais coisas"] {
            assert!(l.contains(x), "{l}");
        }
        assert!(units(&l) < 1200 && list(&s, ask, 90_000) == plainly(&s, 90_000));
        let small = few(&s, ask, 90).expect("fewer");
        assert!(small.spots.len() == 90 && small.spots.iter().any(|x| x.name == "Vencimento do boleto") && few(&s, ask, 500).is_none());
        let mut low = Sight { spots: vec![spot("botão", "Fechar")], rest: vec![spot("link", "Segunda via do boleto"), spot("link", "Trabalhe conosco")], ..Sight::default() };
        assert!(list(&low, ask, 4500).ends_with("Fora da vista, use pelo nome, sem número:\n- link Segunda via do boleto"));
        low.spots.push(spot("botão", "Vence hoje: boleto"));
        assert!(!list(&low, ask, 4500).contains("Fora da vista"));
    }

    #[test]
    fn the_answer_is_down_the_page() {
        let mut s = Sight { app: "chrome.exe".into(), title: "Trocas".into(), ..Sight::default() };
        let menu = "Início,Moda,Casa,Festa,Bebês,Praia,Couro,Ajuda,Contato,Sobre,Mapa,Vagas";
        s.texts = menu.split(',').map(str::to_owned).collect();
        s.texts.extend(["As lojas físicas abrem de segunda a sábado, menos em feriados da cidade.".to_owned(), "O prazo para devolver o casaco é de 30 dias depois da entrega.".to_owned()]);
        let ask = "qual o prazo pra devolver o casaco?";
        let got = reading(&s, ask).expect("a stretch");
        assert!(got.starts_with("Janela: chrome.exe - Trocas\n") && got.contains("30 dias") && !got.contains("Bebês"), "{got}");
        assert_eq!(reading(&s, "quanto custa o frete para o interior?"), None);
        s.spots.push(Spot { kind: "texto".into(), name: s.texts[13].clone(), ..Spot::default() });
        assert_eq!(reading(&s, ask), None);
    }
}
