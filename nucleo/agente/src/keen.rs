//! What the screen proves by itself, before anybody is asked: `Wits.Proved` of src/Wits.cs and what it is made of. It is grammar
//! and the words of the request, and knows nothing of any program.
use crate::checks::{again, against, asked, asks, contrary, owed, pending, pressed, settled, side, single, sure, then, toward, unmarked, unpicked, value, waiting};
use crate::proofs::{became, grown};
use crate::recall::stems;
use crate::rx::{escape, group, rx, Rx};
use crate::talk::prefix;
use boxbox_guarda::guard::Sight;
use boxbox_guarda::text::{plain, short, units, words};
use std::collections::HashSet;
use std::sync::LazyLock;

/// What the screen proves, without any AI. None: it takes somebody to judge it.
pub fn proved(request: &str, past: &str, start: &str, screen: &str) -> Option<String> {
    let open = || owed(request, past, screen).or_else(|| pending(request, past, screen)).or_else(|| unmarked(request, screen)).or_else(|| unpicked(request, past, screen));
    if asked(request) || asks(request) || open().is_some() {
        return None;
    }
    let now = settled(request, start, screen).or_else(|| became(request, past, start, screen)).or_else(|| grown(request, past, start, screen));
    now.or_else(|| told(request, past, start, screen)).or_else(|| saved(request, past, start, screen))
}

/// It was like that before anybody touched it: "liga o wi-fi", and the switch is on. The name of the switch, or the line that says
/// it. Only for who asked to turn something on or off, or to do something if it was not done. `Wits.Already`.
pub fn already(request: &str, screen: &str) -> Option<String> {
    let Some(verb) = then(request) else {
        let (way, one) = side(request, screen, "(?:opção|caixa)");
        return (toward(request) != 0 && way > 0).then_some(one);
    };
    // "se não estiver fechada, fecha", and the screen says "Fechada"
    let is = Rx::new(&format!(r"\b(?:{})[oa]s?\b", stem(&verb)?));
    let lines = rx!(r"(?m)^\s*\d+ (?:texto|item|escrito) ([^\r\n]{3,90}?)\s*$").all(screen);
    lines.iter().map(|m| group(m, 1)).find(|l| is.hit(&plain(l)) && !denies(&plain(l))).map(|l| l.trim().to_owned())
}

/// The program in front already deals with what was asked: how it is called. Leaving it for a site or another program before looking
/// there is getting lost. `apps` are the programs that the request names. `Wits.Here`.
pub fn front(request: &str, w: &Sight, target: &str, apps: &[String]) -> Option<String> {
    let leaves = rx!(r"\b(?:site|internet|web|google|navegador|online|browser|abr(?:e|a|ir)|open|youtube)\b");
    if w.shut.is_some() || w.title.is_empty() || !apps.is_empty() || leaves.hit(&plain(request)) {
        return None;
    }
    let (ask, title) = (stems(request), stems(&w.title));
    // What it wants to open is what was asked for, and it is not here.
    if stems(&rx!(r"[^\p{L}]+").swap(target, " ")).iter().any(|s| ask.contains(s) && !title.contains(s)) {
        return None;
    }
    let there: HashSet<String> = title.into_iter().chain(w.spots.iter().flat_map(|x| stems(&x.name))).collect();
    let known = ask.iter().filter(|s| units(s) > 2 && there.contains(*s)).collect::<HashSet<_>>();
    (known.len() >= 2).then(|| w.title.clone())
}

// ---- the grammar

/// It says that it was not done, or not yet, or what would have to be done.
fn denies(p: &str) -> bool {
    rx!(r"\b(?:nao|sem|nenhum\w*|ainda|erro|falh\w*|recus\w*|aguard\w*|pendente\w*|tente|se|quando|not|no|error|failed|pending|if|when)\b|\?").hit(p)
}

const ODD: [(&str, &str); 13] = [
    ("abr(?:e|a|ir)", "abert"),
    ("fa(?:z|ca|zer)", "feit"),
    ("escrev(?:a|e|er)", "escrit"),
    ("pag(?:a|ue|ar)", "pag|pagad"),
    ("salv(?:a|e|ar)", "salv"),
    ("aceit(?:a|e|ar)", "aceit|aceitad"),
    ("imprim(?:a|e|ir)", "impress|imprimid"),
    ("suspend(?:a|e|er)", "suspens|suspendid"),
    ("acend(?:a|e|er)", "aces|acendid"),
    ("limp(?:a|e|ar)", "limp|limpad"),
    ("inclu(?:a|i|ir)", "inclus|incluid"),
    ("exclu(?:a|i|ir)", "excluid"),
    ("cobr(?:e|ir)", "cobert"),
];
static ODDS: LazyLock<Vec<(Rx, &str)>> = LazyLock::new(|| ODD.iter().map(|(verb, done)| (Rx::new(&format!("^{verb}$")), *done)).collect());

/// How the thing is called once the verb was done to it, without the last vowel: "aprova" gives "aprovad", "pede" gives "pedid",
/// "abre" gives "abert". It is grammar, and knows nothing of any request. None: too short to tell.
fn stem(verb: &str) -> Option<String> {
    let odd = ODDS.iter().find(|(v, _)| v.hit(verb)).map(|(_, done)| (*done).to_owned());
    odd.or_else(|| root(verb).map(|r| format!("{r}ad|{r}id")))
}

fn root(verb: &str) -> Option<String> {
    let m = rx!(r"^([a-z]{2,}?[a-z])(?:arem|erem|irem|ar|er|ir|a|e)$").caps(verb)?;
    let r = rx!(r"gu$").swap(&rx!(r"qu$").swap(group(&m, 1), "c"), "g");
    let r = rx!(r"ei$").swap(&r, "e");
    (r.len() > 2).then_some(r)
}

/// Verbs that say nothing of what is to be done: another word does.
pub(crate) const LIGHT: &str = "po(?:e|r|nha)|bot(?:a|e|ar)|coloc(?:a|ar)|coloque|mand(?:a|e|ar)|deix(?:a|e|ar)|pe(?:de|dir|ca)|faz|faca|fazer|quero|preciso|liga|ligue|ligar|ativa|ative|ativar|marca|marque|marcar|muda|mude|mudar|troca|troque|trocar|escolhe|escolha|escolher|salva|salve|salvar|usa|use|usar";
static IS_LIGHT: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!("^(?:{LIGHT})$")));
/// "Pede pra embrulhar": the second verb is the order.
static SECOND: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!(r"^(?:{LIGHT})\b.*?\b(?:pra|para)(?: (?:me|a gente|eles?|elas?))? ([a-z]{{3,}}r(?:em)?)\b")));

/// The parts of a request between its commas, each with the verbs that give an order in it: the first word, and in "pede pra
/// embrulhar" the second verb too.
fn orders(request: &str) -> Vec<(String, Vec<String>)> {
    let t = plain(request);
    let start = rx!(r"^(?:(?:por favor|pode|agora|entao|ai|ja|ei|oi|voce|so|me|please|now)\s+)*(?:(?:quero|queria|preciso)(?: que| de)?\s+)?");
    let one = |part: &str| {
        let p = start.swap(part.trim(), "");
        let first = rx!("^[a-z]{3,}").caps(&p).map(|m| group(&m, 0).to_owned());
        let verbs = first.into_iter().chain(SECOND.caps(&p).map(|m| group(&m, 1).to_owned())).collect();
        (p, verbs)
    };
    rx!(r"[,;:.!?]+").split(&t).into_iter().map(one).filter(|(p, _)| !p.is_empty()).collect()
}

/// Written like something that was done, and only the name of a thing: "Pedido mínimo: 30" does not say that anything was ordered.
fn thing(word: &str) -> bool {
    rx!("^(?:pedidos?|entradas?|saidas?|chamadas?|medidas?|partidas?|corridas?|comidas?|bebidas?|tomadas?|paradas?|jogadas?|batidas?|rodadas?|temporadas?|estados?)$").hit(word)
}

/// The same word, its plural, or one that starts like it. `Wits.Twin_`.
pub(crate) fn twin(a: &str, b: &str) -> bool {
    a == b || a.strip_suffix('s') == Some(b) || b.strip_suffix('s') == Some(a) || nasal(a, b) || nasal(b, a) || units(a) > 4 && units(b) > 4 && prefix(a, 5) == prefix(b, 5)
}

/// "Som" and "sons".
fn nasal(one: &str, many: &str) -> bool {
    one.strip_suffix('m').is_some_and(|r| units(r) > 1 && many.strip_suffix("ns") == Some(r))
}

/// Everything these words speak of is in what was pressed or is written there. One word that is nowhere, "a foto tremida", and it
/// cannot be told that it was that one.
fn covers(said: &str, but: &[String], about: &str) -> bool {
    let has = words(about);
    let empty = rx!("^(?:para|pela|pelo|esse|essa|este|esta|isso|isto|aqui|agora|favor|minhas?|meus|suas?|seus|dele|dela|dess[ea]s?|dest[ea]s?|ness[ea]s?|nest[ea]s?|mesmo|logo|gente|with|this|that|from|your|please)$");
    words(said).iter().all(|w| {
        let number = w.starts_with(|c: char| c.is_ascii_digit());
        if !number && units(w) < 4 || but.contains(w) || empty.hit(w) {
            return true;
        }
        if rx!(r"^(?:tudo|tod[oa]s?|all|every\w*)$").hit(w) {
            return has.iter().any(|x| rx!("^(?:tudo|tod[oa]s?|all)$").hit(x));
        }
        has.iter().any(|x| if number { x == w } else { twin(x, w) })
    })
}

/// The people and the numbers of the whole request, wherever they are in it.
fn names(request: &str, about: &str) -> bool {
    let all = format!(" {} ", words(about).join(" "));
    let said = rx!(r"(?<=[\p{L}\p{Nd},;] )\p{Lu}[\p{L}\p{Nd}]+|\d+").all(request);
    said.iter().all(|m| all.contains(&format!(" {} ", plain(group(m, 0)))))
}

/// Anything that was already known to say that it is not over yet.
fn open(request: &str, past: &str, start: &str, screen: &str) -> bool {
    contrary(request, screen).is_some()
        || waiting(request, past, screen).is_some()
        || again(past, screen).is_some()
        || sure(request, past, Some(start), screen).is_some()
        || value(request, past, screen).is_some()
}

/// The button that was pressed last, when it did something and is not there any more.
fn gone_button(past: &str, screen: &str) -> Option<String> {
    let last = past.trim_end().rsplit('\n').next().unwrap_or("");
    let m = rx!(r#"^\s*clicar(?: \d+)? "([^"]+)"(?!.* -> (?:falhou|não fiz|não repeti))"#).caps(last)?;
    let name = group(&m, 1).trim();
    let there = Rx::new(&format!(r"(?m)^\s*\d+ (?:botão|menu|link) {}(?: \[[^\]\r\n]*\])?\s*$", escape(name)));
    (!last.contains("nada mudou") && !there.hit(screen)).then(|| name.to_owned())
}

/// The title of the window and everything that was pressed.
fn about(past: &str, screen: &str) -> String {
    let title = rx!(r"^Janela: [^\r\n]*").caps(screen).map_or(String::new(), |m| group(&m, 0).to_owned());
    [title.as_str()].into_iter().chain(pressed(past)).collect::<Vec<_>>().join("\n")
}

/// "Aprova o relatório da Ana": "Aprovar" was pressed, it is gone, and a line that was not there says "Relatório aprovado". The
/// screen tells it in the very verb of the request, and everything the request speaks of is accounted for. That line, or None.
/// `Wits.Told`.
pub fn told(request: &str, past: &str, start: &str, screen: &str) -> Option<String> {
    if start.is_empty() || !single(request) || asked(request) || asks(request) {
        return None;
    }
    let press = plain(&gone_button(past, screen)?);
    if open(request, past, start, screen) {
        return None;
    }
    let (button, had, about) = (words(&press), plain(start), about(past, screen));
    let sure = rx!(r"^(?:sim|ok|confirm\w*|salvar|enviar|concluir|aplicar|finalizar|yes|save|send|apply|done|submit)\b").hit(&press);
    let rows = rx!(r"(?m)^\s*\d+ (?:texto|item) ([^\r\n]{3,90}?)\s*$").all(screen);
    let lines: Vec<&str> = rows.iter().map(|m| group(m, 1).trim()).filter(|l| !had.contains(&plain(l)) && !denies(&plain(l))).collect();
    let parts = orders(request);
    for (i, (part, verbs)) in parts.iter().enumerate() {
        if parts[i..].iter().any(|(p, _)| rx!(r"\b(?:nao|sem|not|don't|without)\b").hit(p)) {
            continue;
        }
        let said = undone_tail(part);
        for verb in verbs {
            let Some(stem) = stem(verb) else { continue };
            if !sure && !root(verb).is_some_and(|r| button.iter().any(|b| b.starts_with(&r))) {
                continue;
            }
            let done = Rx::new(&format!(r"\b(?:{stem})[oa]s?\b"));
            let says = |l: &&&str| {
                let all = format!("{about}\n{l}");
                done.all(&plain(l)).iter().any(|m| !thing(group(m, 0))) && covers(&said, verbs, &all) && names(request, &all)
            };
            if let Some(line) = lines.iter().find(says) {
                return Some((*line).to_owned());
            }
        }
    }
    None
}

/// "Que a Ana pediu": who did it before says nothing of what is to be done now.
fn undone_tail(part: &str) -> String {
    let at = rx!(r"\bque\b.*$").caps(part).and_then(|m| m.get(0).map(|g| (g.start(), g.end())));
    let Some((from, to)) = at else { return part.to_owned() };
    format!("{}{}{}", &part[..from], rx!(r"\b[a-z]+(?:ou|eu|iu|aram|eram|iram)\b|^que\b").swap(&part[from..to], " "), &part[to..])
}

/// "Quero receber o resumo por carta": the option "Receber o resumo por carta" was marked, "Salvar" was pressed and is gone, and
/// nothing says that it went wrong. The name of the option, or None. `Wits.Saved`.
pub fn saved(request: &str, past: &str, start: &str, screen: &str) -> Option<String> {
    if start.is_empty() || !single(request) || asked(request) || asks(request) || against(request) || toward(request) < 0 {
        return None;
    }
    let press = plain(&gone_button(past, screen)?);
    let keeps = rx!("^(?:ok|salvar|aplicar|concluir|concluido|save|apply|done)$").hit(&press);
    let wrong = rx!(r"\b(?:erro|falh\w+|invalid\w+|obrigatori\w+|tente|nao (?:foi|deu)|error|failed|required)\b");
    if !keeps || open(request, past, start, screen) || wrong.hit(&plain(screen)) {
        return None;
    }
    let clicks = rx!(r#"(?m)^\s*clicar(?: \d+)? "([^"]+)"([^\r\n]*)$"#).all(past);
    let mut marked = clicks.iter().filter_map(|m| {
        let (name, then) = (group(m, 1).trim(), group(m, 2));
        let now = format!("“{}” agora está ", short(name, 40));
        ["marcad", "selecionad", "ligad"].iter().any(|on| then.contains(&format!("{now}{on}"))).then_some(name)
    });
    // Two options were touched: which one was asked for is not for this rule.
    let name = marked.next().filter(|_| marked.next().is_none())?;
    let ask = words(request);
    let light: Vec<String> = ask.iter().filter(|w| IS_LIGHT.hit(w)).cloned().collect();
    let some = words(name).iter().any(|w| units(w) > 3 && !light.contains(w) && ask.iter().any(|x| twin(x, w)));
    let all = format!("{}\n{screen}", about(past, screen));
    (some && covers(request, &light, &all) && names(request, &all)).then(|| name.to_owned())
}

/// "Regando a horta da frente", without how much is left: it is what was asked when the verb is the one of the request or of the
/// button, or when it speaks of the same thing. "Carregando" alone says nothing. `Wits.Doing_`.
pub(crate) fn doing(line: &str, request: &str, past: &str) -> bool {
    let verbs = orders(request).into_iter().flat_map(|(_, v)| v);
    let mut about: Vec<String> = pressed(past).into_iter().flat_map(words).collect();
    let kin: HashSet<String> = verbs.chain(about.iter().cloned()).filter_map(|v| root(&v)).collect();
    about.extend(words(request));
    about.retain(|w| units(w) > 3 && !rx!("^(?:para|pela|pelo|esse|essa|este|esta|isso|aqui|agora)$").hit(w));
    let Some(m) = rx!(r"^\W*([a-z]{3,})(?:ando|endo|indo)\b").caps(line) else { return false };
    let all = group(&m, 0);
    if rx!(r"^\W*(?:comando|segundo|quando)$").hit(all) || denies(line) {
        return false;
    }
    kin.contains(group(&m, 1)) || words(&line[all.len()..]).iter().any(|w| units(w) > 3 && about.iter().any(|a| twin(a, w)))
}
