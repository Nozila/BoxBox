//! What is said by the work on the screen and by the commands, in the language of the person. Inside, all of it is in Portuguese: the AI
//! reads it, and the rules compare it. Only what comes out to the person crosses, whole, by the form it was made with: crossed.txt has
//! each form in the two languages, with `{}` where something else goes.
use crate::english;
use crate::lang::en;
use crate::mind::{Fault, Mind, Query};
use crate::native::Message;
use crate::rx::rx;
use std::collections::HashMap;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::OnceLock;

const ALL: &str = include_str!("crossed.txt");
static SPEAKS: AtomicBool = AtomicBool::new(false);

/// The person reads English, also where the work goes on in Portuguese.
pub fn speaks(english: bool) {
    SPEAKS.store(english, Ordering::Relaxed);
}

pub fn spoken() -> bool {
    en() || SPEAKS.load(Ordering::Relaxed)
}

/// The pieces between the marks, in the two languages.
type Form = (Vec<String>, Vec<String>);

struct Forms {
    whole: HashMap<String, String>,
    /// The ones with marks, from the most to the least that is written in them.
    open: Vec<Form>,
}

fn forms() -> &'static Forms {
    static F: OnceLock<Forms> = OnceLock::new();
    F.get_or_init(|| {
        let (mut whole, mut open) = (HashMap::new(), Vec::new());
        let bare = |s: &str| s.trim_end_matches('\r').replace("\\n", "\n");
        for (from, to) in ALL.lines().filter_map(|l| l.split_once('\t')).map(|(a, b)| (bare(a), bare(b))) {
            if from.contains("{}") {
                let cut = |s: &str| s.split("{}").map(str::to_owned).collect::<Vec<_>>();
                open.push((cut(&from), cut(&to)));
            } else {
                whole.insert(from, to);
            }
        }
        open.sort_by_key(|f: &Form| std::cmp::Reverse(f.0.iter().map(String::len).sum::<usize>()));
        Forms { whole, open }
    })
}

/// What is in each mark, when the text is of this form.
fn fit<'a>(form: &[String], s: &'a str) -> Option<Vec<&'a str>> {
    let (first, rest) = form.split_first()?;
    let (last, middle) = rest.split_last()?;
    let (mut s, mut l) = (s.strip_prefix(first.as_str())?.strip_suffix(last.as_str())?, Vec::new());
    for piece in middle {
        let at = s.char_indices().skip(1).find(|(i, _)| s[*i..].starts_with(piece.as_str()))?.0;
        l.push(&s[..at]);
        s = &s[at + piece.len()..];
    }
    l.push(s);
    l.iter().all(|g| !g.is_empty() && !g.contains('\n')).then_some(l)
}

const DEEP: usize = 4;

/// The text, when all of it is of a form that is known.
fn one(s: &str, deep: usize) -> Option<String> {
    let f = forms();
    if let Some(to) = f.whole.get(s) {
        return Some(to.clone());
    }
    let (form, gaps) = f.open.iter().find_map(|f| Some((f, fit(&f.0, s)?)))?;
    let mut out = form.1[0].clone();
    for (i, gap) in gaps.iter().enumerate() {
        // What is between quotes is the name of something, or what the person wrote.
        out += &if form.0[i].ends_with('“') || deep == 0 { (*gap).to_owned() } else { all(gap, deep - 1) };
        out += &form.1[i + 1];
    }
    Some(out)
}

/// The same, whether or not it is the beginning of a sentence, and with or without its last dot.
fn near(s: &str, deep: usize) -> Option<String> {
    let turned = |s: &str| {
        let c = s.chars().next()?;
        let other: String = if c.is_lowercase() { c.to_uppercase().collect() } else { c.to_lowercase().collect() };
        let to = one(&(other + &s[c.len_utf8()..]), deep)?;
        // "I" is always a capital.
        let mut l = to.chars();
        let first = l.next()?;
        let first: String = if c.is_uppercase() { first.to_uppercase().collect() } else if rx!(r"^I\b").hit(&to) { first.to_string() } else { first.to_lowercase().collect() };
        Some(first + l.as_str())
    };
    let any = |s: &str| one(s, deep).or_else(|| turned(s));
    any(s).or_else(|| match s.strip_suffix('.') {
        Some(s) => any(s).map(|t| if t.ends_with('.') { t } else { t + "." }),
        None => any(&format!("{s}.")).map(|t| t.strip_suffix('.').map(str::to_owned).unwrap_or(t)),
    })
}

fn all(s: &str, deep: usize) -> String {
    if let Some(to) = near(s, deep) {
        return to;
    }
    let part = |s: &str, by: &str| s.split(by).map(|p| all(p, deep)).collect::<Vec<_>>().join(by);
    if s.contains('\n') {
        return part(s, "\n");
    }
    // Sentence by sentence, and in a list thing by thing.
    let mut l = Vec::new();
    let mut from = 0;
    for m in rx!(r"[.!?…”](?= )").all(s).iter().filter_map(|c| c.get(0)) {
        l.push(&s[from..m.end()]);
        from = m.end() + 1;
    }
    if from > 0 {
        l.push(&s[from..]);
        // The longest run of them that is of one form, from each place on.
        let (mut out, mut i) = (Vec::new(), 0);
        while i < l.len() {
            let to = (i + 1..=l.len()).rev().filter(|j| j - i < l.len()).find_map(|j| near(&l[i..j].join(" "), deep).map(|t| (t, j)));
            let (t, j) = to.unwrap_or_else(|| (if s.contains(", ") && deep < DEEP { listed(l[i], deep) } else { l[i].to_owned() }, i + 1));
            out.push(t);
            i = j;
        }
        return out.join(" ");
    }
    if deep < DEEP { listed(s, deep) } else { s.to_owned() }
}

fn listed(s: &str, deep: usize) -> String {
    s.split(", ").map(|p| near(p, deep).unwrap_or_else(|| p.to_owned())).collect::<Vec<_>>().join(", ")
}

/// In the language of the person. What is not of any form, like what the AI wrote, stays as it is.
pub fn crossed(s: &str) -> String {
    if !spoken() || s.is_empty() {
        return s.to_owned();
    }
    let bare = s.trim_start_matches([' ', '\n']);
    let edge = &s[..s.len() - bare.len()];
    // A form may begin with the room before it.
    near(s, DEEP).unwrap_or_else(|| format!("{edge}{}", all(bare, DEEP)))
}

/// The step that is about to be done, for the person to agree to: only its form crosses, and what it carries is shown letter by letter.
pub fn exact(s: &str) -> String {
    spoken().then(|| near(s, 0)).flatten().unwrap_or_else(|| s.to_owned())
}

/// An AI that is told to write in English what the person is going to read.
pub struct English<'a>(pub &'a dyn Mind);

impl Mind for English<'_> {
    fn small(&self) -> bool {
        self.0.small()
    }

    fn fill(&self, q: &Query) -> Result<String, Fault> {
        self.0.fill(&Query { system: &english::system(q.system), ..*q })
    }

    fn write(&self, system: &str, user: &str) -> Result<Vec<String>, Fault> {
        self.0.write(&english::system(system), user)
    }

    fn sees(&self) -> bool {
        self.0.sees()
    }

    fn fill_seeing(&self, q: &Query, picture: &[u8]) -> Result<String, Fault> {
        self.0.fill_seeing(&Query { system: &english::system(q.system), ..*q }, picture)
    }

    fn write_seeing(&self, system: &str, user: &str, picture: &[u8]) -> Result<Vec<String>, Fault> {
        self.0.write_seeing(&english::system(system), user, picture)
    }

    fn tell(&self, system: &str, user: &str, picture: Option<&[u8]>, most: usize) -> Result<String, Fault> {
        self.0.tell(&english::system(system), user, picture, most)
    }

    fn native(&self) -> bool {
        self.0.native()
    }

    fn talk(&self, said: &[Message]) -> Result<String, Fault> {
        self.0.talk(said)
    }

    fn yields(&self) -> Option<String> {
        self.0.yields()
    }

    fn away(&self) -> bool {
        self.0.away()
    }

    fn note(&self) -> Option<String> {
        self.0.note()
    }

    fn search(&self, question: &str) -> Option<String> {
        self.0.search(question)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::lang::within;
    use std::path::Path;

    #[test]
    fn what_comes_out_is_in_the_language_of_the_person() {
        let to = |s: &str| within(true, || crossed(s));
        for (from, english) in [
            ("Parei. Nada mais vai ser feito.", "I stopped. Nothing else will be done."),
            ("Clicando em Salvar", "Clicking Salvar"),
            ("Escrever “Não consegui ler a tela.” em “Título”", "Type “Não consegui ler a tela.” in “Título”"),
            ("Processador: 26% em uso, 60 °C", "Processor: 26% in use, 60 °C"),
            ("Placa de vídeo Inventada: 0% em uso, ventoinha a 0 rpm, memória com 1.5 GB livres de 8.0 GB", "Graphics card Inventada: 0% in use, fan at 0 rpm, memory with 1.5 GB free of 8.0 GB"),
            ("Bateria: 80%, na tomada", "Battery: 80%, plugged in"),
            ("Memória: não informado\nDisco da sua pasta: não informado", "Memory: not reported\nDisk of your folder: not reported"),
            ("Não consegui avançar daqui: outra janela entrou no caminho, então devolvi ao lugar o que eu estava arrastando.", "I couldn't go on from here: another window got in the way, so I put what I was dragging back where it was."),
            ("não consegui trazer a janela para a frente, então não cliquei", "I couldn't bring the window to the front, so I didn't click"),
            ("Pronto, mudei o desenho. Está em C:\\Ana\\gato.png. Para voltar, peça desfaz.", "Done, I changed the drawing. It is at C:\\Ana\\gato.png. To go back, ask for undo."),
            ("Clicar em “Pagar” em loja.exemplo? Isso pode gastar R$ 20. Confira na tela.", "Click “Pagar” in loja.exemplo? This may cost R$ 20. Check it on the screen."),
            ("   Hoje: 3 consultas, 200 tokens, e 1 resposta sem informar, custo não informado", "   Today: 3 requests, 200 tokens, and 1 answer not reported, cost not reported"),
            ("I found it. The total is 20.", "I found it. The total is 20."),
            ("", ""),
        ] {
            assert_eq!(to(from), english, "{from}");
        }
        // What is agreed to is never another text than the one that is written.
        within(true, || {
            assert_eq!(exact("Escrever “Parei. Não mexi em nada.” em “Recado”"), "Type “Parei. Não mexi em nada.” in “Recado”");
            assert_eq!(exact("Parei. Pensando… e depois Apagar tudo"), "Parei. Pensando… e depois Apagar tudo");
        });
        // In Portuguese nothing changes.
        assert_eq!(crossed("Parei."), "Parei.");
    }

    /// A sentence that was changed in the program, and not here, would come out in Portuguese without anybody noticing.
    #[test]
    fn every_form_is_of_a_sentence_that_the_program_says() {
        fn read(folder: &Path, all: &mut String) {
            for f in std::fs::read_dir(folder).expect("a folder").flatten() {
                let f = f.path();
                if f.is_dir() {
                    read(&f, all);
                } else if f.extension().is_some_and(|e| e == "rs") {
                    *all += &std::fs::read_to_string(&f).expect("a source").replace("\r\n", "\n");
                }
            }
        }
        let mut all = String::new();
        for part in ["agente", "guarda", "linha"] {
            read(&Path::new(env!("CARGO_MANIFEST_DIR")).join("..").join(part).join("src"), &mut all);
        }
        let mut lost = Vec::new();
        let mut from = Vec::new();
        let apart = ALL.find("\n#").expect("two parts");
        for l in ALL.lines().filter(|l| l.contains('\t')) {
            let (a, b) = l.split_once('\t').expect("two languages");
            assert!(a.matches("{}").count() == b.matches("{}").count() && !b.is_empty(), "{l}");
            from.push(a.to_owned());
            // Of the ones that are put together from two sentences, each piece.
            let there = |p: &str| p.trim().len() < 12 || all.contains(p.trim()) || all.contains(&p.trim().replace('"', "\\\"")) || all.contains(&p.replace("\\n", "\n")) || p.trim().split(". ").all(|s| all.contains(s.trim_end_matches('.')));
            if ALL[..apart].contains(l) {
                lost.extend(a.split("{}").filter(|p| !there(p)).map(str::to_owned));
            }
        }
        assert!(lost.is_empty() && from.len() > 500, "{} {lost:#?}", from.len());
        let one = from.len();
        from.sort();
        from.dedup();
        assert_eq!(one, from.len());
    }
}
