//! The lines the AI writes, "clicar 12 "Salvar como"", as things to do: `Step.Parse` of src/Agent.cs.
use crate::rx::{group, rx};
use boxbox_guarda::address::host;
use boxbox_guarda::text::{short, units};
use std::fmt;

const VERBS: [&str; 23] = [
    "ler", "duplo", "direito", "clicar", "somar", "ate", "esperar", "janela", "abrir", "escrever", "tecla", "rolar", "ponto",
    "perguntar", "pronto", "passar", "arrastar", "desenhar", "tracar", "ver", "foto", "buscar", "desisto",
];
const QUOTES: [char; 3] = ['"', '“', '”'];

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Line {
    pub verb: String,
    pub target: String,
    pub text: Option<String>,
    /// The number of the thing in the last look, None to go by its name.
    pub id: Option<i32>,
    /// Waits until it leaves the screen.
    pub away: bool,
}

impl Line {
    /// None when the line is not a step: whatever else the AI writes is never carried out.
    pub fn parse(line: &str) -> Option<Line> {
        let line = rx!(r"^(?:[-*•]\s+|\d+[.)]\s+)|`").swap(line.trim(), "");
        let m = rx!(r"(?is)^([a-zç]+)(?:\s+(.*))?$").caps(line.trim())?;
        let mut verb = group(&m, 1).to_lowercase();
        if !VERBS.contains(&verb.as_str()) {
            return None;
        }
        let mut rest = group(&m, 2).trim();
        // "abrir abrir o Paint para desenhar": the sentence where only the name should be.
        let told = rx!(r#"(?is)^["“]?(?:tentar\s+)?(?:abrir|abra|abre|open(?=\s+the\b))\s+(?:(?:o|a|os|as|the)\s+)?(.+?)(?:\s+(?:para|pra|via|usando|e|to|using|and)\s.*)?["”.\s]*$"#);
        if let Some(name) = told.caps(rest).filter(|_| matches!(verb.as_str(), "abrir" | "tecla")).and_then(|t| t.get(1)) {
            (verb, rest) = ("abrir".to_owned(), name.as_str());
        }
        let mut s = Line { verb, ..Line::default() };
        match s.verb.as_str() {
            "perguntar" | "pronto" | "desisto" | "buscar" => {
                let text = rest.trim_start_matches(['|', ' ']).trim_matches('"').to_owned();
                let blank = text.is_empty() && matches!(s.verb.as_str(), "perguntar" | "buscar");
                s.text = Some(text);
                (!blank).then_some(s)
            }
            "desenhar" => {
                let last = rest.rsplit('|').next().unwrap_or("");
                let text = last.trim_matches([' ', '"', '“', '”']).to_owned();
                (!text.is_empty()).then_some(Line { text: Some(text), ..s })
            }
            "tracar" => {
                let way = rx!(r"^((?:\d{1,4}[ ,;]+){3,120}\d{1,4})\s*(?:\|\s*(.*))?$").caps(rest)?;
                let target = rx!(r"[ ,;]+").swap(group(&way, 1), " ");
                Some(Line { target, text: way.get(2).map(|t| t.as_str().to_owned()), ..s })
            }
            _ => s.of(rest),
        }
    }

    fn of(mut self, mut rest: &str) -> Option<Line> {
        let verb = self.verb.clone();
        let is = |all: &[&str]| all.contains(&verb.as_str());
        if let Some((before, after)) = rest.split_once('|').filter(|_| !is(&["abrir"])) {
            self.text = Some(after.strip_prefix(' ').unwrap_or(after).to_owned());
            rest = before.trim();
        }
        if is(&["escrever"]) {
            self.text = Some(self.text?.replace("\\n", "\n"));
        }
        let numbered = rx!(r"^#?(\d+)(?:\s+(.*))?$").caps(rest);
        if let Some(n) = numbered.filter(|_| !is(&["ponto", "abrir", "janela", "tecla", "rolar"])) {
            self.id = Some(group(&n, 1).parse().ok()?);
            rest = n.get(2).map_or("", |r| r.as_str());
        }
        self.target = rest.trim().trim_matches(QUOTES).trim().to_owned();
        if is(&["escrever"]) && self.target == "-" {
            self.target.clear();
        }
        if is(&["esperar"]) {
            let off = rx!(r#"(?i)^(?:sumir|sair)\s*:?\s+["“]?(.+?)["”]?$"#).caps(&self.target).map(|m| group(&m, 1).to_owned());
            if let Some(what) = off {
                self.away = true;
                self.target = what;
            }
        }
        if is(&["foto"]) {
            self.target = if self.target.contains("janela") { "janela" } else { "tela" }.to_owned();
            self.id = None;
        }
        let nowhere = is(&["ponto"]) && !rx!(r"^(?:(?:duplo|direito) +)?\d{1,4}[ ,]+\d{1,4}$").hit(&self.target);
        let nothing = is(&["arrastar"]) && self.text.as_deref().unwrap_or("").is_empty();
        let blank = !is(&["ler", "ver", "escrever"]) && self.id.is_none() && self.target.is_empty();
        (!nowhere && !nothing && !blank).then_some(self)
    }
}

/// A name that fits in one line of what the person sees.
pub(crate) fn cut(s: &str) -> String {
    let s = s.replace('\n', " ");
    if units(&s) > 46 { short(&s, 46) } else { s }
}

/// "https://www.exemplo.com/x" is "exemplo.com", and a program is its own name.
pub(crate) fn opened(target: &str) -> String {
    let web = rx!(r"(?i)^https?://").hit(target);
    if web { host(target).replace("www.", "") } else { cut(target) }
}

impl Line {
    /// What the person sees while it happens. `name` is the one on the screen, "" when there is none.
    pub fn doing(&self, name: &str) -> String {
        let n = cut(if name.is_empty() { &self.target } else { name });
        let text = self.text.as_deref().unwrap_or("");
        match self.verb.as_str() {
            "abrir" => format!("Abrindo {}", opened(&self.target)),
            "janela" => format!("Indo para {n}"),
            "clicar" => format!("Clicando em {n}"),
            "duplo" => format!("Abrindo {n}"),
            "direito" => format!("Botão direito em {n}"),
            "passar" => format!("Olhando {n}"),
            "arrastar" => match crate::hands::goal(self).filter(|g| !g.target.is_empty()) {
                Some(goal) => format!("Arrastando {n} para {}", cut(&goal.target)),
                None => format!("Arrastando {n}"),
            },
            "ver" => "Olhando a imagem da janela".to_owned(),
            "escrever" if n.is_empty() => "Escrevendo".to_owned(),
            "escrever" => format!("Escrevendo em {n}"),
            "tracar" => "Segurando o clique".to_owned(),
            "tecla" => format!("Apertando {}", self.target),
            "rolar" => "Rolando a tela".to_owned(),
            "esperar" => format!("Esperando {n}"),
            "ler" => "Olhando a tela".to_owned(),
            _ => text.to_owned(),
        }
    }
}

/// The line again, the way it is kept and shown to the AI.
impl fmt::Display for Line {
    fn fmt(&self, f: &mut fmt::Formatter) -> fmt::Result {
        f.write_str(&self.verb)?;
        if let Some(id) = self.id {
            write!(f, " {id}")?;
        }
        if self.target.is_empty() {
            if self.verb == "escrever" && self.id.is_none() {
                f.write_str(" -")?;
            }
        } else if matches!(self.verb.as_str(), "ponto" | "tecla" | "rolar" | "abrir") {
            write!(f, " {}", self.target)?;
        } else {
            write!(f, " \"{}\"", self.target)?;
        }
        match &self.text {
            Some(t) => write!(f, " | {}", t.replace('\n', "\\n")),
            None => Ok(()),
        }
    }
}
