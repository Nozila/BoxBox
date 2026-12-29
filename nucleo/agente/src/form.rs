//! The answer of a small AI, that fills a form instead of writing commands, as the line that the agent knows how to carry out:
//! `Wits.Line` of src/Wits.cs, with its usual mistakes put right. Reading the JSON is left to who asks the AI.
use crate::checks::{asks, meant, whole};
use crate::rx::{escape, group, rx, Rx};
use crate::sight::{get, list, numbered as things};
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::patterns::RISKY;
use boxbox_guarda::text::{plain, units, words};
use std::sync::LazyLock;

const VERBS: [&str; 23] = [
    "clicar", "duplo", "direito", "somar", "ate", "passar", "arrastar", "desenhar", "escrever", "preencher", "tecla", "rolar",
    "abrir", "janela", "esperar", "ler", "ver", "foto", "ponto", "buscar", "perguntar", "pronto", "desisto",
];

#[derive(Debug, Clone, Default)]
pub struct Form {
    /// "acao".
    pub verb: String,
    /// "alvo".
    pub target: String,
    /// "numero", 0 for none.
    pub number: usize,
    /// "texto".
    pub text: String,
    /// "ideia": what it means to do, in its own words.
    pub idea: String,
    /// "agora": the line of the screen that made it choose.
    pub now: String,
    /// "falta": what it says is missing.
    pub missing: String,
    /// "tela": where it says it is.
    pub place: String,
}

/// Why a step was chosen, to be shown to the person.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Thought {
    pub why: Option<String>,
    /// The line of the screen that made it choose. Only when it is really there.
    pub line: Option<String>,
}

/// Something that only has to be clicked.
fn presses(s: &Spot) -> bool {
    let kind = matches!(s.kind.as_str(), "item" | "menu" | "botão" | "opção" | "link");
    kind && !s.off && s.mark.is_none() && s.value.is_empty() && !s.name.is_empty()
}

/// "Mais", "…": what is inside only shows when it is opened, and opening it changes nothing.
pub fn overflow(name: &str) -> bool {
    rx!(r"^(?:mais(?: (?:opcoes|acoes))?|more(?: (?:options|actions))?|opcoes|options|menu|\.\.\.|…)$").hit(&whole(name))
}

/// It chose "clicar" and explained that it was with the right button, or only the mouse over it. The explanation is what it
/// meant.
fn button(says: &str) -> Option<&'static str> {
    let t = plain(says);
    if rx!(r"\b(?:botao direito|clic\w* (?:com o )?direito|clique direito|right.?click|right button)\b").hit(&t) {
        return Some("direito");
    }
    let over = rx!(r"\b(?:pass\w+ o mouse|mouse em cima|mouse sobre|hover)\b").hit(&t);
    (over && !rx!(r"\b(?:clic|cliq|click)\w*").hit(&t)).then_some("passar")
}

/// "Enter para confirmar a pasta": the key is there, with the reason after it. None when it does not begin with one.
pub fn key(said: &str) -> Option<String> {
    let m = rx!(r"^(?:(?:aperte|apertar|pressione|pressionar|press|tecla|a tecla|key) )*((?:(?:ctrl|alt|shift) ?\+ ?)+[a-z0-9]|(?:(?:ctrl|alt|shift) ?\+ ?)*(?:enter|esc|tab|delete|backspace|f\d{1,2}|home|end))\b(?! ?\+)(?=$|[ .,;:]+(?:para|pra|to|e|and|no|na|in)\b|[ .]*$)");
    let said = whole(said);
    let found = m.caps(&said)?;
    Some(group(&found, 1).replace(' ', ""))
}

/// "3=Ana | 4=Silva": several fields in one answer, one line for each. None when one of the numbers is not a field, so that
/// nothing is written in the wrong place.
pub fn fill(text: &str, seen: &Sight) -> Option<String> {
    let mut l = Vec::new();
    for part in rx!(r"\s*\|\s*|\s*\n\s*").split(text).into_iter().filter(|p| !p.is_empty()) {
        let m = rx!(r"^(\d{1,4})\s*=\s*(.+)$").caps(part)?;
        let id = group(&m, 1).parse().ok()?;
        let field = get(seen, id).filter(|f| f.kind == "campo" && !f.off && !f.secret)?;
        l.push(format!("escrever {id} {}| {}", quoted(&field.name), group(&m, 2).trim().trim_matches('"')));
    }
    (!l.is_empty()).then(|| l.join("\n"))
}

/// The name between quotes and a space after it, or nothing when there is no name.
fn quoted(name: &str) -> String {
    if name.is_empty() {
        String::new()
    } else {
        format!("\"{}\" ", name.replace('"', ""))
    }
}

/// The name came cut or with something of its own at the end: the only thing on the screen that begins the same way.
pub fn begun(said: &str, seen: &Sight) -> Option<String> {
    let said = whole(said);
    let (mut one, mut best, mut tie) = (None, 0, false);
    for s in seen.spots.iter().filter(|s| presses(s)) {
        let name = whole(&s.name);
        let same = name.chars().zip(said.chars()).take_while(|(a, b)| a == b).count();
        if same < 10 || same * 2 < name.chars().count().min(said.chars().count()) {
            continue;
        }
        if same == best {
            tie = true;
        } else if same > best {
            (one, best, tie) = (Some(&s.name), same, false);
        }
    }
    one.filter(|_| !tie).cloned()
}

/// "botão Exportar" is the thing called "Exportar": the kind written before the name is not part of it.
fn named(at: &str, spot: Option<&Spot>, seen: &Sight) -> String {
    if at.is_empty() || seen.spots.iter().any(|s| s.name == at) {
        return at.to_owned();
    }
    let spot = spot.filter(|s| !s.name.is_empty());
    let kind = rx!(r"(?i)^(?:o |a )?(?:botão|item|campo|menu|aba|lista|caixa|opção|link|ícone|texto)$");
    let bare = rx!(r"(?i)^(?:o |a )?(?:botão|item|campo|menu|aba|lista|caixa|opção|link|ícone)\s+(?:de |do |da )?(?=\S)").swap(at, "");
    let want = whole(&bare);
    if let Some(s) = spot {
        let same = whole(&s.name) == want || units(&bare) > 2 && plain(&s.name).starts_with(&want);
        // Only the kind, with the right number, is also that thing.
        if kind.hit(at) || units(&s.name) > 1 && same {
            return s.name.clone();
        }
    }
    if seen.spots.iter().any(|s| whole(&s.name) == want) {
        return bare;
    }
    begun(&bare, seen).unwrap_or_else(|| at.to_owned())
}

/// The words in one line, with a space on each side.
fn spaced(s: &str) -> String {
    format!(" {} ", words(s).join(" "))
}

/// It says "done" to a question and leaves the answer blank, but copied the line with it: that line, when it is about one or
/// two things that are really there and says more than the request does. It is still checked like any other answer.
fn copied(line: &str, seen: &Sight, request: &str) -> Option<String> {
    let line = rx!(r"^\d+ (?:texto|item|botão|menu|aba|link|campo|caixa|opção|escrito)\s+").swap(line.trim(), "");
    if units(&line) < 2 || line.contains('\n') {
        return None;
    }
    let (all, asked, said) = (plain(&list(seen, 6000)), plain(request), spaced(&line));
    if rx!(r"\d+(?:[.,:]\d+)*").all(&line).iter().any(|m| !all.contains(group(m, 0))) {
        return None;
    }
    let named = |s: &&Spot| {
        let n = spaced(&s.name);
        units(&n) > 4 && said.contains(&n)
    };
    if !(1..=2).contains(&seen.spots.iter().filter(named).count()) {
        return None;
    }
    let tells = |w: &String| (units(w) > 3 || rx!(r"\d").hit(w)) && !asked.contains(w.as_str()) && all.contains(w.as_str());
    words(&line).iter().any(tells).then_some(line)
}

fn click(id: usize, name: &str) -> String {
    format!("clicar {id} \"{}\"", name.replace('"', ""))
}

impl Form {
    /// Why it chose the step, in its own words, and the line of the screen that made it choose: `Wits.Thought`.
    pub fn thought(&self, screen: &str) -> Thought {
        let line = rx!(r"^\d+\s+(?:(?:botão|item|campo|menu|aba|lista|caixa|opção|link|texto|escrito|imagem|área)\s+)?").swap(self.now.trim(), "");
        let line = line.trim_matches([' ', '"', '“', '”']);
        let there = units(line) > 2 && plain(screen).contains(plain(line).trim());
        let why = [&self.idea, &self.missing].into_iter().map(|s| s.trim()).find(|s| !s.is_empty());
        Thought { why: why.map(str::to_owned), line: there.then(|| line.to_owned()) }
    }

    /// "Abro o menu Exibir para procurar…", written next to "pronto": it tells what comes next, and not something that is over.
    fn plans(&self, name: &str) -> bool {
        static ASKED: LazyLock<Rx> = LazyLock::new(|| Rx::new(RISKY));
        let (n, say) = (whole(name), plain(&format!("{} {}", self.text, self.idea)));
        let lacks = rx!(r"\b(?:preciso|precisa|falta|encontrar|achar|abrir|need|find)\b");
        let next = || Rx::new(&format!(r"\b(?:abro|abrir|abra|clicar|clico|clique|entrar|entro|acessar|acesso|open|click)\b[^.;]{{0,40}}\b{}\b", escape(&n)));
        units(&n) > 2 && !ASKED.hit(&n) && plain(&self.target).contains(&n) && lacks.hit(&plain(&self.missing)) && next().hit(&say)
    }

    /// It says "done" while pointing at the very thing that still has to be clicked. The step it meant, or None. `past`: what
    /// was already clicked.
    pub fn almost(&self, seen: &Sight, request: &str, past: &dyn Fn(&str) -> bool) -> Option<String> {
        if self.verb.trim().to_lowercase() != "pronto" {
            return None;
        }
        let mut id = self.number;
        if id == 0 {
            let lines = format!("{}\n{}", self.now, self.target);
            let m = rx!(r"(?m)^\s*(\d+) (?:item|menu|botão|opção|link)\b").caps(&lines);
            id = m.and_then(|m| group(&m, 1).parse().ok()).unwrap_or(0);
        }
        let at = get(seen, id).filter(|s| presses(s) && !past(&s.name));
        if asks(request) && self.text.trim().is_empty() {
            if let Some(s) = at {
                return Some(click(id, &s.name));
            }
            let all = [&self.target, &self.now, &self.missing, &self.idea, &self.place];
            let all = spaced(&all.map(String::as_str).join(" "));
            let tab = |s: &Spot| s.kind == "aba" && s.mark.is_none() && !s.off;
            let said = |s: &Spot| units(&s.name) > 2 && !past(&s.name) && all.contains(&spaced(&s.name));
            let mut own = things(seen).take(seen.spots.len());
            if let Some((id, s)) = own.find(|(_, s)| (presses(s) || tab(s)) && said(s)) {
                return Some(click(id, &s.name));
            }
            if let Some(read) = copied(&self.now, seen, request) {
                return Some(format!("pronto {read}"));
            }
        }
        at.filter(|s| meant(&s.name, request) || self.plans(&s.name)).map(|s| click(id, &s.name))
    }

    /// None when it says nothing that can be done. Several fields come as several lines.
    pub fn line(&self, seen: &Sight) -> Option<String> {
        let (mut verb, mut id) = (self.verb.trim().to_lowercase(), self.number);
        let mut at = self.target.trim().trim_matches(['"', ' ']).to_owned();
        // "Botão 1: Vídeo" is the line "1 botão Vídeo".
        let counted = rx!(r"(?i)^(?:bot[ãa]o|item|menu|op[çc][ãa]o|link|linha|button)\s+(\d+)\s*[:=.)-]*\s+(\S.*)$").caps(&at);
        if let Some(line) = counted.map(|m| format!("{} {}", group(&m, 1), group(&m, 2))) {
            at = line;
        }
        let mut text = self.text.trim().to_owned();
        let known = |v: &str| VERBS.contains(&v);
        let odd = verb == "ponto" && !rx!(r"\d+\D+\d+").hit(&text) || !verb.is_empty() && !known(&verb);
        // A verb it made up, with something to click on.
        if odd && get(seen, id).is_some() {
            verb = "clicar".to_owned();
        }
        if !known(&verb) {
            return None;
        }
        // "Done: press enter" is not done.
        let key_ = rx!(r"(?i)^tecla\s*:?\s+(\S.{0,20})$").caps(&text).map(|m| group(&m, 1).to_owned());
        if let Some(k) = key_.filter(|_| verb == "pronto") {
            (verb, text) = ("tecla".to_owned(), k);
        }
        if verb == "clicar" {
            let meant = button(&text).or_else(|| button(&self.idea));
            let right = button(&self.now).filter(|b| *b == "direito");
            if let Some(b) = meant.or(right) {
                verb = b.to_owned();
            }
        }
        // The number, or the whole line, where the name should be.
        if !seen.spots.iter().any(|s| s.name == at) {
            if let Some((k, name)) = numbered(&at, seen) {
                (id, at) = (k, name);
            }
        }
        let spot = get(seen, id);
        if spot.is_none() {
            id = 0;
        }
        at = named(&at, spot, seen);
        if verb == "passar" && spot.is_some_and(|s| overflow(&s.name)) {
            verb = "clicar".to_owned();
        }
        // Opening what is on the screen is clicking on it.
        if verb == "abrir" && spot.is_some_and(presses) {
            verb = "clicar".to_owned();
        }
        if let Some(s) = spot.filter(|_| at.is_empty()) {
            at.clone_from(&s.name);
        }
        match verb.as_str() {
            "escrever" => typed(id, at, &text, seen),
            "preencher" => fill(&text, seen),
            // It is not in the picture: somebody has to look closer, and nothing is clicked by guess.
            "ponto" if rx!(r"^nao\b").hit(&plain(&text)) => {
                Some(if at.is_empty() { "ver".to_owned() } else { format!("ponto nao | {at}") })
            }
            _ => said(&verb, id, at, text),
        }
    }
}

/// "3 botão Salvar" is the third thing, when that is its name.
fn numbered(at: &str, seen: &Sight) -> Option<(usize, String)> {
    let m = rx!(r"^(\d+)(?:\s+(?:botão|item|campo|menu|aba|lista|caixa|opção|link|texto|escrito|imagem)\b)?\s*(.*)$").caps(at)?;
    let id = group(&m, 1).parse().ok()?;
    let (s, rest) = (get(seen, id)?, group(&m, 2));
    (rest.is_empty() || plain(&s.name).contains(&whole(rest))).then(|| (id, s.name.clone()))
}

fn typed(mut id: usize, mut at: String, text: &str, seen: &Sight) -> Option<String> {
    if text.is_empty() {
        return None;
    }
    // The label of a field is not the field.
    if get(seen, id).is_none_or(|s| s.kind == "texto" || s.kind == "botão") {
        let mut fields = seen.spots.iter().enumerate().filter(|(_, s)| s.kind == "campo" && !s.off);
        if let (Some((i, s)), None) = (fields.next(), fields.next()) {
            (id, at) = (i + 1, s.name.clone());
        }
    }
    let number = match id {
        0 if at.is_empty() => "- ".to_owned(),
        0 => String::new(),
        _ => format!("{id} "),
    };
    Some(format!("escrever {number}{}| {}", quoted(&at), text.replace('\n', "\\n")))
}

fn said(verb: &str, id: usize, at: String, text: String) -> Option<String> {
    let number = if id > 0 { format!("{id} ") } else { String::new() };
    let to = format!("{number}{}", quoted(&at)).trim().to_owned();
    // What it wrote or, without it, what it pointed at.
    let either = if text.is_empty() { &at } else { &text };
    let line = match verb {
        "clicar" | "duplo" | "direito" | "somar" | "ate" | "passar" => (!to.is_empty()).then(|| format!("{verb} {to}"))?,
        "arrastar" => (!to.is_empty() && !text.is_empty()).then(|| format!("{verb} {to} | {text}"))?,
        "ler" | "ver" => verb.to_owned(),
        "foto" if plain(&format!("{text}{at}")).contains("janela") => "foto janela".to_owned(),
        "foto" => "foto tela".to_owned(),
        "esperar" if text.is_empty() => "ler".to_owned(),
        "esperar" if rx!(r"^(?:sumir|sair) ").hit(&plain(&text)) => format!("esperar {}", text.replace('\n', " ")),
        "esperar" => format!("esperar \"{}\"", text.replace('"', "").replace('\n', " ")),
        "ponto" => format!("ponto {} | {at}", rx!(r"[^\d ]+").swap(&text, " ").trim()),
        "rolar" if rx!(r"^(?:baixo|cima)\b").hit(&text) => format!("rolar {text}"),
        "rolar" => "rolar baixo 5".to_owned(),
        "tecla" => {
            let key = key(&text).or_else(|| key(&at)).unwrap_or_else(|| either.clone());
            (!key.is_empty()).then(|| format!("tecla {key}"))?
        }
        "desenhar" | "abrir" | "janela" => (!either.is_empty()).then(|| format!("{verb} {either}"))?,
        "pronto" => format!("pronto {text}"),
        _ => format!("{verb} {either}"),
    };
    Some(line)
}
