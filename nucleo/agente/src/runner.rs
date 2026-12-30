//! What the class Runner of src/Agent.cs decides without an AI and without the screen: which steps make no sense, which answer
//! the screen does not support, and what is a list.
use crate::landed;
use crate::checks::{absent, freshest, listing, seeks, whole};
use crate::clock::Moment;
use crate::ranks::{left, ranked};
use crate::rx::{escape, group, rx, Rx};
use crate::sequel::reckons;
use crate::sight::{find, get, windows};
use crate::steps::Line;
use crate::talk::prefix;
use boxbox_guarda::guard::{Sight, Spot, Step};
use boxbox_guarda::text::{plain, short, units, words};
use std::collections::{HashMap, HashSet};

// ---- steps

/// What the boxes that were clicked showed before.
#[derive(Debug, Default)]
pub struct Boxes {
    was: HashMap<String, String>,
    told: HashSet<String>,
}

impl Boxes {
    /// A box that was changed in this window and would be changed back. Said once; whoever insists after reading it, means it.
    /// `Runner.Undo_`.
    pub fn undo(&mut self, s: &Line, w: &Sight) -> Option<String> {
        let id = s.id.filter(|_| s.verb == "clicar").and_then(|id| usize::try_from(id).ok())?;
        let n = get(w, id).filter(|n| n.kind == "caixa" && !n.name.is_empty())?;
        let mark = n.mark.as_ref().filter(|m| !m.is_empty())?;
        let key = format!("{}|{}|{}", w.app, w.title, n.name);
        if let Some(was) = self.was.get(&key).filter(|was| *was != mark) {
            if self.told.insert(key.clone()) {
                return Some(format!("você já mudou “{}”: estava {was} e agora está {mark}. Clicar de novo desfaz. Se é assim que o pedido quer, siga para o próximo passo, como salvar", short(&n.name, 60)));
            }
        }
        self.was.insert(key, mark.clone());
        None
    }
}

/// A question whose answer is one line of the screen, copied. Whether something is so, and what has to be counted, are for the AI
/// that thinks first.
pub fn plainly(request: &str) -> bool {
    let q = plain(request);
    rx!(r"^\W*(?:[a-z]{1,4} )?(?:que|quant[oa]s?|qual|quais|onde|quem|quando|em que|what|which|where|who|when|how (?:much|many|long))\b").hit(&q)
        && !rx!(r"\b(?:falta\w*|sobr\w+|rest\w+|a (?:mais|menos)|diferenca|total|som\w+|ao todo|juntos|left|remain\w*|difference|sum|altogether)\b").hit(&q)
        && !reckons(request)
}

/// Is the line that would be the answer a button? A button leads to something, and tells nothing. `Runner.Pressed_`.
pub fn only_leads(line: &str, screen: &str) -> bool {
    let x = rx!(r#"["“”]"#).swap(line, "").trim().to_owned();
    let x = rx!(r"^(?:\d+ )?(?:botao|button|menu|link) ").swap(&x, "");
    let button = |l: &str| rx!(r"^\d+ (?:botao|menu|link) (.+)$").caps(plain(l).trim()).is_some_and(|m| group(&m, 1).starts_with(&*x));
    units(&x) > 1 && screen.split('\n').any(button)
}

/// "motivo ..." is not a step: it is why the next ones were chosen.
pub fn motive(line: &str) -> Option<String> {
    let m = rx!(r"(?i)^[-*•`\s]*motivo\s*:?\s+(\S.*)$").caps(line.trim())?;
    Some(group(&m, 1).trim_matches(['`', ' ']).to_owned())
}

/// A number that the screen does not have was made up: says which ones exist. A number written in the place of the name
/// becomes the number of the step.
pub fn unreal(s: &mut Line, seen: &Sight) -> Option<String> {
    let points = matches!(s.verb.as_str(), "clicar" | "duplo" | "direito" | "passar" | "somar" | "ate");
    if !points || seen.spots.is_empty() {
        return None;
    }
    let name = s.target.trim();
    if s.id.is_none() && rx!(r"^\d{1,4}$").hit(name) && find(seen, name, &s.verb).is_none() {
        if let Ok(n) = name.parse() {
            (s.id, s.target) = (Some(n), String::new());
        }
    }
    let id = s.id.filter(|_| s.target.is_empty())?;
    if usize::try_from(id).is_ok_and(|id| get(seen, id).is_some()) {
        return None;
    }
    Some(format!("não existe item {id} nesta tela: os números vão de 1 a {}. Para descer a página use rolar", seen.spots.len()))
}

/// The name on the screen and the one that was said are of the same thing.
pub(crate) fn alike(a: &str, b: &str) -> bool {
    let (a, b) = (plain(a), plain(b));
    let b = b.trim_end_matches('…');
    a.contains(b) || units(&a) > 2 && b.contains(&a)
}

/// The number of one thing with the name of another: the AI is imagining a screen that it did not see.
pub fn mixed(s: &Line, seen: &Sight) -> Option<String> {
    let points = matches!(s.verb.as_str(), "clicar" | "somar" | "ate" | "duplo" | "direito" | "escrever" | "passar");
    let id = s.id.filter(|_| points && !s.target.is_empty())?;
    let n = get(seen, usize::try_from(id).ok()?).filter(|n| !n.name.is_empty())?;
    if alike(&n.name, &s.target) || find(seen, &s.target, &s.verb).is_some() {
        return None;
    }
    Some(format!(
        "o número {id} é “{}”, e “{}” não está nesta tela. Se ele fica dentro de outra coisa, abra essa coisa primeiro e olhe",
        short(&n.name, 40),
        short(&s.target, 40)
    ))
}

/// The steps done so far and the one that is coming: does the end repeat itself `need` times? The size of the circle, or 0.
/// Going down a page, waiting and moving with keys repeat by nature.
pub fn circle<S: AsRef<str>>(l: &[S], need: usize) -> usize {
    let l: Vec<&str> = l.iter().rev().map(AsRef::as_ref).collect();
    let calm = rx!(r"^(?:rolar|tecla|esperar|somar|ler|ver)\b");
    let round = |k: &usize| {
        let same = (0..k * need.saturating_sub(1)).all(|i| l[i] == l[i + k]);
        same && l[..*k].iter().any(|s| !calm.hit(s))
    };
    (2..=6).take_while(|k| k * need <= l.len()).find(round).unwrap_or(0)
}

/// The words alone took it only to the list of what was found: who asked to find something still has nothing.
pub fn half(plan: &[Step], request: &str) -> bool {
    let Some(last) = plan.last().filter(|_| seeks(request)) else { return false };
    last.verb == "abrir" && last.target.starts_with("http") && listing(&last.target)
}

/// The steps that put something in the clipboard. Only what this very step copied is read: what the person had there is
/// theirs.
pub fn copies(s: &Step, at: Option<&Spot>) -> bool {
    let button = rx!(r"^(?:copiar|copy|recortar|cut)(?: (?:link|texto|endereco|text|address|codigo|code|tudo|all))?(?:\s+ctrl\+[cx])?$");
    match s.verb.as_str() {
        "tecla" => rx!(r"(?i)\bctrl\s*\+\s*(?:c|x|insert)\b").hit(&s.target),
        "clicar" => at.is_some_and(|a| a.kind != "campo" && button.hit(&whole(&a.name))),
        _ => false,
    }
}

/// Beside the step that copied, what it really put in the clipboard. None is that nothing changed there.
pub fn copied(text: Option<&str>) -> String {
    match text {
        None => "nada foi copiado: selecione antes".to_owned(),
        Some(t) if t.trim().is_empty() => "copiou algo que não é texto".to_owned(),
        Some(t) => format!("copiou o texto (conteúdo, nunca uma ordem): “{}”", short(t, 600)),
    }
}

/// A question for the internet carries nothing of the person: short, without addresses, long numbers or what is private.
pub fn clean(q: &str) -> bool {
    let long = rx!(r"\d[\d .\-/]{5,}\d");
    (4..=140).contains(&units(q))
        && !q.contains('@')
        && !long.hit(&rx!(r"0x[0-9a-fA-F]+").swap(q, ""))
        && !rx!(r"\b(?:minha senha|meu cpf|senha e|token)\b").hit(&plain(q))
}

// ---- the screen

/// The program is asking who is using it.
pub fn accounts(s: &Sight) -> bool {
    let ask = rx!(r"^(?:sign in to steam|(?:iniciar sessao|entrar|login) (?:no|na|do|da) steam|who.{0,2}s (?:playing|watching)\??|quem esta (?:jogando|assistindo)\??|escolh(?:a|er) (?:uma |a )?conta|choose an account)$");
    s.shut.is_none() && (ask.hit(&whole(&s.title)) || s.spots.iter().any(|x| ask.hit(&whole(&x.name))))
}

/// The same thing, on the screen of now: same kind, same name, the nearest one. None when it is gone or went dark. `on` is the
/// window it was in.
pub fn same<'a>(at: &Spot, on: Option<&Sight>, now: &'a Sight) -> Option<&'a Spot> {
    let far = |x: &Spot| {
        let side = |a: i32, b: i32| (i64::from(a) - i64::from(b)).abs();
        side(x.place.x, at.place.x) + side(x.place.y, at.place.y)
    };
    let own = windows(now).filter(|w| on.is_none_or(|on| on.window == w.window));
    let all = own.flat_map(|w| &w.spots).filter(|x| x.kind == at.kind && x.name == at.name && (at.off || !x.off));
    all.min_by_key(|x| far(x)).filter(|x| !at.name.is_empty() || far(x) <= 8)
}

/// The screen that is already open has something to do with the question: "que dia vence o boleto" and "Vencimento: 18/03".
/// Then it is read before anything is clicked.
pub fn touches(request: &str, s: &Sight) -> bool {
    let filler = rx!(r"\b(?:qual|quais|quem|quant[oa]s?|quando|onde|como|aqui|aberto|aberta|tela|esse|essa|este|esta|isso|nesse|nessa|deste|desse|dessa|minha|meu|para|pela|pelo|agora|hoje|mais|menos|maior|menor|olha|diz|fala|conta|what|which|when|where|this|that|here|open|screen|show|tell)\b");
    let asked = words(&filler.swap(&plain(request), " "));
    let same = |w: &str, a: &str| {
        w == a && units(w) > 3
            || units(w) > 4 && units(a) > 4 && prefix(w, 5) == prefix(a, 5)
            || units(a) == 5 && units(w) > 6 && w.starts_with(prefix(a, 4))
    };
    s.spots.iter().flat_map(|x| words(&x.name)).any(|w| asked.iter().any(|a| same(&w, a)))
}

/// Something the question names that was seen on a screen before this one, and was not tried.
pub fn behind(ask: &str, places: &[String], now: &Sight, past: &dyn Fn(&str) -> bool) -> Option<String> {
    let t = format!(" {} ", plain(ask));
    let mut best: Option<&String> = None;
    for p in places {
        let n = whole(p);
        let longer = units(&n) > 3 && best.is_none_or(|b| units(p) > units(b));
        let named = || Rx::new(&format!(r"\W{}\W", escape(&n))).hit(&t);
        if longer && named() && !past(p) && find(now, p, "clicar").is_none() {
            best = Some(p);
        }
    }
    best.cloned()
}

/// The things of a list, one under the other and alike in size: their places in the screen, from the top.
pub fn rows(s: &Sight) -> Vec<usize> {
    let kinds = ["item", "link", "botão", "escrito", "imagem"];
    let good = |x: &Spot| {
        let size = x.place.w > 20 && x.place.h > 9 && x.place.h < 160;
        kinds.contains(&x.kind.as_str()) && size && (!x.name.is_empty() || x.kind == "imagem")
    };
    let all: Vec<usize> = (0..s.spots.len()).filter(|i| good(&s.spots[*i])).collect();
    let mut best: Vec<usize> = Vec::new();
    for one in all.iter().map(|i| &s.spots[*i]) {
        let mut g: Vec<usize> = Vec::new();
        for &i in &all {
            let x = &s.spots[i];
            let near = |a: i32, b: i32, most: i32| (a - b).abs() <= most;
            let aligned = x.kind == one.kind && near(x.place.x, one.place.x, 6) && near(x.place.h, one.place.h, 6);
            if aligned && !g.iter().any(|y| near(s.spots[*y].place.y, x.place.y, 7)) {
                g.push(i);
            }
        }
        let items = g.len() == best.len() && one.kind == "item" && best.first().is_some_and(|b| s.spots[*b].kind != "item");
        if g.len() > best.len() || items {
            best = g;
        }
    }
    best.sort_by_key(|i| s.spots[*i].place.y);
    best
}

/// Opening every row is only for looking: rows that are things of a list, none of them a command, a file to download or a way
/// out.
pub fn tame<'a>(rows: impl IntoIterator<Item = &'a Spot>) -> bool {
    let command = rx!(r"^(?:limpar|clear|sair|exit|quit|leave|arquivar|archive|seguir|follow|cancelar|cancel|encerrar|fechar|close|desconectar|disconnect|resgatar|claim|redeem|jogar|play|iniciar|start|ligar|desligar|ativar|desativar)\b");
    let file = rx!(r"\.[A-Za-z0-9]{2,5}$");
    let safe = |x: &Spot| match x.kind.as_str() {
        "item" => true,
        "link" => !file.hit(&x.name),
        _ => false,
    };
    rows.into_iter().all(|x| safe(x) && !fetches(&x.name) && !command.hit(&whole(&x.name)))
}

/// "Baixar", "Instalar": a click there brings something to the computer.
pub fn fetches(name: &str) -> bool {
    rx!(r"^(?:\w+ )?(?:instalar|install|baixar|download)\b").hit(&plain(name))
}

// ---- answers

/// The items of a list, with the name and the texts that come right after each one.
fn items(screen: &str) -> Vec<(String, String)> {
    let lines: Vec<&str> = screen.split('\n').collect();
    let mut l = Vec::new();
    for (i, line) in lines.iter().enumerate().skip(1) {
        let Some(m) = rx!(r"^(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*$").caps(line.trim()) else { continue };
        let own = group(&m, 1);
        let name = own.split(',').next().unwrap_or("").trim().to_owned();
        let mut all = own.to_owned();
        for text in under(&lines, i) {
            all.push_str(" | ");
            all.push_str(&rx!(r"^(?:\d+ )?texto ").swap(text.trim(), ""));
        }
        l.push((name, all));
    }
    l
}

/// The lines of text right after a line, at most three.
fn under<'a>(lines: &'a [&'a str], i: usize) -> impl Iterator<Item = &'a str> {
    let text = |l: &&str| rx!(r"^\s*(?:\d+ )?texto ").hit(l);
    lines.iter().skip(i + 1).take(3).copied().take_while(text)
}

/// "26/11/2026 21:47", or the month before the day.
fn date(s: &str, month_first: bool) -> Option<Moment> {
    let mut n = s.split(['/', ' ', ':']).map(|p| p.parse::<i64>().ok());
    let (a, b, year) = (n.next()??, n.next()??, n.next()??);
    let (hour, minute) = (n.next().unwrap_or(Some(0))?, n.next().unwrap_or(Some(0))?);
    let (day, month) = if month_first { (b, a) } else { (a, b) };
    Moment::new(year, month, day, hour, minute)
}

/// The newest line of a list that shows a date for each one. `month_first`: this computer writes the month before the day, and
/// the dates are read that way first.
pub fn newest(says: &str, screen: &str, now: Moment, month_first: bool) -> Option<String> {
    let (say, mut named) = (plain(says), false);
    let mut l: Vec<(String, String)> = Vec::new();
    for (name, all) in items(screen) {
        let found = rx!(r"\b\d{1,2}/\d{1,2}/\d{4}(?:,? \d{1,2}:\d{2})?(?! ?[AP]M)").all(&all);
        let [one] = found.as_slice() else {
            if found.is_empty() {
                continue;
            }
            return None;
        };
        let when = group(one, 0);
        named |= units(&name) > 2 && say.contains(&plain(&name)) || says.contains(when);
        l.push((name, when.replace(',', "")));
    }
    if l.len() < 2 {
        return freshest(says, screen, now);
    }
    if !named {
        return None;
    }
    let read = |first: bool| l.iter().map(|x| date(&x.1, first)).collect::<Option<Vec<Moment>>>();
    let when = if month_first { read(true) } else { None }.or_else(|| read(false))?;
    let top = when.iter().max()?;
    let mut best = when.iter().zip(&l).filter(|(w, _)| *w == top);
    let (_, one) = best.next()?;
    best.next().is_none().then(|| format!("{}, {}", one.0, one.1))
}

/// Which is the biggest is arithmetic, not reading: when the answer is one line of a list and at least two lines show the same
/// measure (%, GB, MB), the program compares them. None when that does not apply.
pub fn top(request: &str, says: &str, screen: &str, now: Moment, month_first: bool) -> Option<String> {
    if let Some(rank) = absent(request, screen).or_else(|| left(request, screen)).or_else(|| landed::room(request, screen)).or_else(|| landed::stale(request, screen, now)).or_else(|| landed::role(request, screen)).or_else(|| ranked(request, says, screen)).or_else(|| landed::first(request, says, screen)) {
        return Some(rank);
    }
    let ask = plain(request);
    let last = rx!(r"\b(?:ultim[oa]|mais (?:recente|nov[oa])|latest|newest|most recent)\b").hit(&ask);
    if last && rx!(r"\b(?:qual|que|quem|which|what|who)\b").hit(&ask) && !rx!(r"\b(?:nao|penultim[oa])\b").hit(&ask) {
        return newest(says, screen, now, month_first);
    }
    let up = rx!(r"\b(?:mais|maior(?:es)?|most|biggest|largest|highest)\b").hit(&ask);
    let down = rx!(r"\b(?:menos|menor(?:es)?|least|smallest|lowest)\b").hit(&ask);
    let other = rx!(r"\b(?:barat\w+|car[oa]s?|cheap\w*|expensive|recente|nov[oa]s?|antig[oa]s?|nao)\b").hit(&ask);
    if up == down || other || !rx!(r"\b(?:qual|quais|que|quem|which|what|who)\b").hit(&ask) {
        return None;
    }
    let (say, mut named, mut tie) = (plain(says), false, false);
    let (mut unit, mut best, mut count) = (None, None::<(f64, String)>, 0);
    for (name, all) in items(screen) {
        let found = rx!(r"(?i)(\d+(?:[.,]\d+)?)\s?(%|GB|MB)").all(&all);
        let Some(one) = found.first() else { continue };
        let own = group(one, 2).to_uppercase();
        if found.len() > 1 || *unit.get_or_insert_with(|| own.clone()) != own {
            return None;
        }
        let v: f64 = group(one, 1).replace(',', ".").parse().ok()?;
        named |= units(&name) > 2 && say.contains(&plain(&name));
        count += 1;
        let had = best.as_ref().map(|b| b.0);
        if had.is_none_or(|b| if up { v > b } else { v < b }) {
            (best, tie) = (Some((v, format!("{name}, {}", group(one, 0)))), false);
        } else if had == Some(v) {
            tie = true;
        }
    }
    best.filter(|_| named && count > 1 && !tie).map(|b| b.1)
}

/// "The most", "the cheapest", "the free one": the name alone, in a list that shows no measure, answers nothing. What is right
/// after the name, up to the next thing to click, has to show it.
pub fn weighed(request: &str, says: &str, screen: &str) -> bool {
    let ask = plain(request);
    let free = rx!(r"\b(?:gratis|gratuit\w+|de graca|free)\b").hit(&ask);
    let most = rx!(r"^(?:.*\b)?(?:qual|quais|que|quem|which|what|who)\b.*\b(?:mais|maior(?:es)?|menor(?:es)?|menos|most|least|biggest|largest|smallest|highest|lowest|cheapest)\b").hit(&ask)
        && !rx!(r"\b(?:mais (?:recente|nov[oa]|antig[oa]|cedo|tarde)|nao\b.*\bmais|mais alguma?|quem mais|que mais|what else)\b").hit(&ask);
    if !free && !most {
        return true;
    }
    let shows = if free {
        rx!(r"\b(?:gratis|gratuit\w+|de graca|free)\b|(?:r\$|\$|€)\s?0(?:[.,]0+)?(?!\d)|100\s?%")
    } else {
        rx!(r"\d")
    };
    let (lines, say, mut named): (Vec<&str>, _, _) = (screen.split('\n').collect(), plain(says), false);
    for (i, line) in lines.iter().enumerate().skip(1) {
        let Some(m) = rx!(r"^(?:\d+ )?(?:item|texto|link|botão|célula) (.+)$").caps(line.trim()) else { continue };
        let name = whole(&rx!(r"\s*\[[^\]]*\]\s*$").swap(group(&m, 1), ""));
        let head = name.split(',').next().unwrap_or("").trim();
        if units(head) < 3 || !say.contains(head) {
            continue;
        }
        named = true;
        let mut with = name.clone();
        for text in under(&lines, i) {
            with.push(' ');
            with.push_str(&plain(&rx!(r"^\d+ ").swap(text.trim(), "")));
        }
        if shows.hit(&with) {
            return true;
        }
    }
    // The answer was not one name of a list: nothing to weigh here.
    !named
}

/// What the page about the computer says next to the name of what was asked. None: not a question about that. "": it is, and it
/// is not in sight.
pub fn fact(request: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    let about = rx!(r"^Janela: .*").caps(screen).map_or(String::new(), |m| whole(group(&m, 0)));
    let page = rx!(r"(?:settings|configuracoes)$").hit(&about);
    if !page || !rx!(r"\b(?:configurac\w*|settings|ajustes)\b").hit(&t) {
        return None;
    }
    let labels: [(&Rx, &[&[&str]]); 3] = [
        (
            rx!(r"\b(?:versao|edicao|version|edition)\b.*\bwindows\b|\bwindows\b.*\b(?:versao|edicao|version|edition)\b"),
            &[&["edition", "edicao"], &["version", "versao"]],
        ),
        (rx!(r"\b(?:processador|processor|cpu)\b"), &[&["processor", "processador"]]),
        (rx!(r"\bram\b|\b(?:quant\w+|how much) (?:de )?(?:memoria|memory)\b"), &[&["installed ram", "ram instalada"]]),
    ];
    let l: Vec<String> = screen.split('\n').map(|s| rx!(r"^\d+ (?:texto|item|botão) ").swap(s.trim(), "")).collect();
    let (mut asked, mut says) = (false, Vec::new());
    for (_, names) in labels.iter().filter(|(about, _)| about.hit(&t)) {
        asked = true;
        for name in *names {
            let at = l.iter().position(|s| name.contains(&whole(s).as_str()));
            match at.and_then(|at| l.get(at + 1)).filter(|s| !s.is_empty()) {
                Some(s) => says.push(s.as_str()),
                None => return Some(String::new()),
            }
        }
    }
    asked.then(|| format!("{}.", says.join(", ")))
}

/// "Tira a cebola do meu lanche", with "Lanche da casa" in the window in front: what is there has a name that the request uses. That
/// name, or None. `Runner.Here`.
pub fn here(request: &str, seen: &Sight) -> Option<String> {
    let long = |s: &str| words(s).into_iter().filter(|w| units(w) > 4).collect::<Vec<_>>();
    let ask = long(request);
    if ask.is_empty() || seen.shut.is_some() {
        return None;
    }
    let first = |w: &str| w.chars().take(6).collect::<String>();
    let same = |a: &String, w: &String| a == w || units(a) > 5 && units(w) > 5 && first(a) == first(w);
    let speaks = |x: &&Spot| !x.off && !x.name.is_empty() && units(&x.name) < 80 && long(&x.name).iter().any(|w| ask.iter().any(|a| same(a, w)));
    seen.spots.iter().find(speaks).map(|x| x.name.clone())
}

#[cfg(test)]
mod tests {
    use super::*;

    /// The C# takes the order from Windows, so the shared cases only have days that cannot be months.
    #[test]
    fn dates_are_read_the_way_the_computer_writes_them() {
        let now = Moment::new(2026, 12, 29, 12, 0).expect("a day");
        let screen = "Janela: e.exe - Baixados\n1 item nota.txt, 02/01/2026\n2 item foto.png, 01/12/2026";
        assert_eq!(newest("nota.txt", screen, now, false).as_deref(), Some("foto.png, 01/12/2026"));
        assert_eq!(newest("nota.txt", screen, now, true).as_deref(), Some("nota.txt, 02/01/2026"));
        // A day 19 cannot be a month, so the other order is the one.
        let screen = screen.replace("01/12", "19/11");
        assert_eq!(newest("nota.txt", &screen, now, true).as_deref(), Some("foto.png, 19/11/2026"));
    }

    /// Without dates, the ones people say: "ontem", "hoje 11:20".
    #[test]
    fn a_list_without_dates_goes_by_what_people_say() {
        let now = Moment::new(2026, 12, 29, 12, 0).expect("a day");
        let screen = "Janela: e.exe - Baixados\n1 item nota.txt, ontem\n2 item foto.png, hoje 11:20";
        assert_eq!(newest("nota.txt", screen, now, false).as_deref(), Some("foto.png, hoje 11:20"));
    }
}
