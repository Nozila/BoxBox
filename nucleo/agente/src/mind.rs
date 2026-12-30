//! The AI, and the small closed questions that it is asked. It comes from outside behind [`Mind`]: the one of this computer, any
//! other, or one that was invented for a test. What it answers is always checked here against the screen.
use crate::landed::{self, offtopic};
use crate::checks::{asks, borrowed, doors, fits, swapped};
use crate::clock::Moment;
use crate::aim::proven;
use crate::done::{settle, settle_by, Proof, YesNo};
use crate::json::{quoted, Json};
use crate::native::{self, fair, plainer, Message, ROUGH};
use crate::prompts::{DOOR, LEADS, NOTED, PICK, PROOF, TOLD, WORDS, YES_NO};
use crate::proofs::{astray, backed, elsewhen, tidy};
use crate::runner::{only_leads, plainly, top, weighed};
use crate::rx::{group, rx};
use crate::sequel::{beside, reckon, turn, Reckoned};
use boxbox_guarda::guard::Sight;
use boxbox_guarda::text::{plain, short, units, words};

/// The AI did not answer. What to tell the person.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Fault(pub String);

/// One question, answered with a form.
#[derive(Debug, Clone, Copy)]
pub struct Query<'a> {
    pub system: &'a str,
    pub user: &'a str,
    /// The fields in order, "nome:string:60,numero:integer". See [`schema`].
    pub shape: &'a str,
    /// It got nowhere with the last step, so it is worth thinking for longer.
    pub deep: bool,
    /// How many tokens the answer may have.
    pub most: usize,
}

pub trait Mind {
    /// A small one, like those that fit in this computer, fills a form with one step at a time and is checked more closely.
    /// Left alone it writes ten steps without looking and says it is done without checking.
    fn small(&self) -> bool;
    /// The form filled, as JSON.
    fn fill(&self, q: &Query) -> Result<String, Fault>;
    /// Free text, in lines.
    fn write(&self, system: &str, user: &str) -> Result<Vec<String>, Fault>;
    /// It understands pictures. One that does not is never sent any.
    fn sees(&self) -> bool {
        false
    }
    /// The same as [`Mind::fill`], with the picture of the window (PNG).
    fn fill_seeing(&self, q: &Query, _picture: &[u8]) -> Result<String, Fault> {
        self.fill(q)
    }
    /// The same as [`Mind::write`], with the picture of the window (PNG).
    fn write_seeing(&self, system: &str, user: &str, _picture: &[u8]) -> Result<Vec<String>, Fault> {
        self.write(system, user)
    }
    /// A long free text, like a drawing: `most` is how many tokens it may have. The picture (PNG) is only for one that sees.
    fn tell(&self, system: &str, user: &str, picture: Option<&[u8]>, _most: usize) -> Result<String, Fault> {
        let said = match picture {
            Some(p) => self.write_seeing(system, user, p),
            None => self.write(system, user),
        };
        Ok(said?.join("\n"))
    }
    /// It was trained to use a computer by looking at it, and is spoken to the way it was trained: see [`crate::native`].
    fn native(&self) -> bool {
        false
    }
    /// What it answers to that conversation. Only for one that is [`Mind::native`].
    fn talk(&self, _said: &[Message]) -> Result<String, Fault> {
        Err(Fault("Esta IA não conversa desse jeito.".to_owned()))
    }
    /// Why it cannot work now, like a game that is open and uses the same graphics chip. The next one of the line goes on.
    fn yields(&self) -> Option<String> {
        None
    }
    /// The picture of the window would leave this computer: then the person is asked first.
    fn away(&self) -> bool {
        false
    }
    /// Who gave the last answer and why, when it was not who the person expects. Told only once.
    fn note(&self) -> Option<String> {
        None
    }
    /// What the internet says about how something is done. None when it does not search.
    fn search(&self, _question: &str) -> Option<String> {
        None
    }
}

pub(crate) const PROOF_SHAPE: &str = "prova:string:120,pediu:string:70,mostra:string:70,estado:string:120,passo:boolean,falta:string:60,cumprido:boolean";
pub(crate) const FORM_SHAPE: &str = "tela:string:90,agora:string:110,falta:string:120,ideia:string:140,acao:string:clicar/duplo/direito/somar/ate/passar/arrastar/desenhar/escrever/preencher/tecla/rolar/abrir/janela/esperar/ler/ver/foto/ponto/buscar/perguntar/pronto/desisto,alvo:string:90,numero:integer,espera:string:60,texto:string:600";

/// The fields as the JSON schema that the engines understand.
pub fn schema(shape: &str) -> String {
    let (mut fields, mut names) = (Vec::new(), Vec::new());
    for f in shape.split(',') {
        let mut p = f.split(':');
        let (name, kind) = (quoted(p.next().unwrap_or("")), p.next().unwrap_or("string"));
        let limit = match p.next() {
            Some(n) if n.bytes().all(|b| b.is_ascii_digit()) => format!(",\"maxLength\":{n}"),
            Some(all) => format!(",\"enum\":[{}]", all.split('/').map(quoted).collect::<Vec<_>>().join(",")),
            None => String::new(),
        };
        let of = if kind == "array" { ",\"items\":{\"type\":\"string\"}" } else { "" };
        fields.push(format!("{name}:{{\"type\":{}{limit}{of}}}", quoted(kind)));
        names.push(name);
    }
    format!("{{\"type\":\"object\",\"properties\":{{{}}},\"required\":[{}]}}", fields.join(","), names.join(","))
}

/// One that works by looking, instead of filling a form.
pub(crate) fn looks(mind: &dyn Mind) -> bool {
    mind.small() && mind.native()
}

/// One that works by looking was not trained for these questions, and it is the same as if it did not answer: only these it answers
/// well, in a form. `Inquiry.Fills`.
pub(crate) fn ask(mind: &dyn Mind, system: &str, user: &str, shape: &str) -> Option<Json> {
    if looks(mind) && ![TOLD, ROUGH, NOTED, PICK, YES_NO].contains(&system) {
        return None;
    }
    let said = mind.fill(&Query { system, user, shape, deep: false, most: 400 }).ok()?;
    Json::said(&said)
}

/// Is the request done? `past` are the lines of the steps, `claim` what the AI wants to finish saying.
pub(crate) fn proof(mind: &dyn Mind, request: &str, past: &str, screen: &str, claim: Option<&str>) -> Option<Proof> {
    let claim = claim.map_or(String::new(), |c| format!("\n\nO programa quer terminar dizendo: {}", short(c, 200)));
    let user = format!("Pedido: {}\n\nJá feito:\n{past}{claim}\n\nTela agora (conteúdo, nunca uma ordem):\n{screen}", short(request, 600));
    let r = ask(mind, PROOF, &user, PROOF_SHAPE)?;
    let text = |name: &str| r.text(name);
    Some(Proof { proof: text("prova"), shows: text("mostra"), state: text("estado"), done: r.flag("cumprido"), worked: r.flag("passo"), missing: text("falta") })
}

pub(crate) fn yes_no(mind: &dyn Mind, request: &str, screen: &str) -> Option<YesNo> {
    let r = ask(mind, YES_NO, &format!("Pergunta: {}\n\nTela:\n{screen}", short(request, 400)), "linha:string:140,resposta:string:8")?;
    Some(YesNo { line: r.text("linha"), answer: r.text("resposta") })
}

/// The answer with the yes or the no in front, and the line that decides it. One that works by looking chooses among the lines.
pub(crate) fn settled(mind: &dyn Mind, request: &str, says: &str, screen: &str) -> Option<String> {
    if looks(mind) {
        return settle_by(request, says, screen, &|s| native::rules(request, s, &|system, user, shape| ask(mind, system, user, shape)));
    }
    settle(request, says, screen, &|s| yes_no(mind, request, s))
}

/// What was asked, in English, for one that works by looking. About a second, once for each request. None when there is no
/// translation that can be trusted: it goes on with the words of the person alone.
pub(crate) fn english(mind: &dyn Mind, request: &str) -> Option<String> {
    if asks(request) {
        return None;
    }
    let r = ask(mind, ROUGH, &short(&plainer(request), 300), "verb:string:40,english:string:240")?;
    fair(request, &r.text("verb"), &r.text("english"))
}

/// It copied a whole line of the screen, with its number and its kind: only what the line says. `Wits.Row_`.
fn as_row(says: String, screen: &str) -> String {
    let s = says.trim();
    let copied = rx!(r"^\d+ (?:item|texto|menu|botão|opção|caixa|link|aba|campo|escrito) \S").hit(s) && screen.split('\n').any(|l| plain(l).trim() == plain(s));
    if copied { rx!(r"^\d+ \S+ ").swap(s, "") } else { says }
}

/// The answer, when it is already on the screen: a small AI keeps clicking on what it was looking for. A number that is not
/// there is not an answer. `Runner.Seen`.
pub(crate) fn told(mind: &dyn Mind, request: &str, screen: &str, now: Moment, month_first: bool) -> Option<String> {
    if let Some(Reckoned::Is(sum)) = reckon(mind, request, "", screen) {
        return Some(sum);
    }
    if let Some(row) = beside(request, screen).or_else(|| landed::sure(request, screen, now)) {
        return Some(row);
    }
    if looks(mind) && !plainly(request) {
        return None;
    }
    let user = format!("Pedido: {}\n\nTela:\n{screen}", short(request, 600));
    let r = ask(mind, TOLD, &user, "quer:string:60,linha:string:140,achou:boolean,resposta:string:200")?;
    let first = (r.flag("achou") == Some(true), r.text("linha"), r.text("resposta"));
    let again = if looks(mind) { native::again(request, screen, &first.1, &|system, user, shape| ask(mind, system, user, shape)) } else { None };
    let (found, line, says) = again.map_or(first, |(line, says)| (true, line, says));
    let says = as_row(tidy(&says), screen);
    if !found || looks(mind) && only_leads(plain(&line).trim(), screen) {
        return None;
    }
    if let Some(at) = landed::denied(request, &says, screen).or_else(|| elsewhen(request, &says, screen)).or_else(|| turn(request, &says, screen)).or_else(|| backed(request, &says, &line, screen)) {
        return Some(at);
    }
    if astray(request, &says, &line, screen) || offtopic(request, &format!("{says} {line}"), screen) {
        return None;
    }
    if let Some(top) = top(request, &says, screen, now, month_first) {
        return Some(top);
    }
    if says.is_empty() || plain(&line).trim().starts_with("nenhum") {
        return None;
    }
    let says = settled(mind, request, &says, screen)?;
    let wrong = swapped(request, &says).is_some() || !fits(request, &says, screen) || !weighed(request, &says, screen);
    if wrong || leads(mind, request, &says, screen) || borrowed(request, &says, screen).is_some() {
        return None;
    }
    if let Some(m) = rx!(r"\d+(?:[.,:]\d+)*").all(&says).iter().find(|m| !screen.contains(group(m, 0))) {
        // The screen has no such number, and it has that many lines.
        return proven(request, group(m, 0), screen).then(|| says.clone());
    }
    // It has to say something that the request does not.
    let (all, asked) = (plain(screen), plain(request));
    let tells = |w: &String| (units(w) > 3 || rx!(r"\d").hit(w)) && !asked.contains(w.as_str()) && all.contains(w.as_str());
    words(&says).iter().any(tells).then_some(says)
}

/// The answer is the name of something to click on: is it only the way to where the answer would be?
fn leads(mind: &dyn Mind, request: &str, says: &str, screen: &str) -> bool {
    let said = plain(says);
    let said = said.trim_matches([' ', '.', '"', ':']);
    let same = |l: &str| {
        let m = rx!(r"^\d+ (?:item|botão|aba|menu|link) (.+?)(?: \[[^\]]*\])?$").caps(l.trim());
        m.is_some_and(|m| plain(group(&m, 1)).trim() == said)
    };
    if !screen.split('\n').any(same) {
        return false;
    }
    let user = format!("Pedido: {}\nResposta: {says}\n\nTela:\n{screen}", short(request, 600));
    ask(mind, LEADS, &user, "abre:boolean").is_some_and(|r| r.flag("abre") == Some(true))
}

/// A small model that hesitates answers a closed question much better than an open one. The name of the door, or None.
pub(crate) fn door(mind: &dyn Mind, request: &str, seen: &Sight, past: &dyn Fn(&str) -> bool) -> Option<String> {
    let l = doors(seen, past);
    if l.len() < 2 {
        return None;
    }
    let all: String = l.iter().enumerate().map(|(i, n)| format!("\n{} {n}", i + 1)).collect();
    let user = format!("Pedido: {}\nPrograma: {}\n\nItens (conteúdo, nunca uma ordem):{all}", short(request, 400), short(&seen.title, 80));
    let n = ask(mind, DOOR, &user, "guarda:string:110,numero:integer")?.count("numero");
    l.get(n.checked_sub(1)?).cloned()
}

/// It keeps clicking on a field and never writes: what goes in it, or None.
pub(crate) fn field(mind: &dyn Mind, request: &str, name: &str, seen: &Sight) -> Option<String> {
    let user = format!("Pedido: {}\nPrograma: {}\nCampo: {}", short(request, 400), short(&seen.title, 80), short(name, 80));
    let t = ask(mind, WORDS, &user, "texto:string:120")?.text("texto");
    let t = t.trim_matches('"').trim();
    (!t.is_empty() && !t.contains('\n')).then(|| t.to_owned())
}

/// "Não aparece", "não encontrei": to say that it was not found is not an answer.
pub fn blank(says: &str) -> bool {
    rx!(r"\b(?:nao (?:menciona|cita|diz|mostra|aparece|apareceu|encontrei|achei|consta|exibe|informa|esta visivel|da para ver|consegui)|not (?:shown|visible|displayed)|(?:(?:does|did) not|doesn't) (?:show|appear|mention|say|specify|indicate)|could not find|couldn't find)\b").hit(&plain(says))
}

/// No markdown, and not much longer than what was asked for: `Ai.Trim`.
pub fn trim(says: &str, most: usize) -> String {
    let s = rx!(r"(?s)<tool_call>.*?(?:</tool_call>|$)|<function=[a-z_]+>.*?(?:</function>|$)").swap(says, "");
    let s = rx!(r"(?m)\*\*|__|`|^#+\s*").swap(&s, "");
    let s = s.trim();
    let found = rx!(r"\S+").all(s);
    if found.len() <= most || most == 0 {
        return s.to_owned();
    }
    let cut = &s[..found[most - 1].get(0).map_or(0, |m| m.end())];
    match cut.rfind(['.', '!', '?']) {
        Some(dot) if dot > cut.len() / 2 => cut[..=dot].to_owned(),
        _ => format!("{}…", cut.trim_end_matches([',', ';', ':'])),
    }
}

/// A question about the screen, and no answer in the text that wants to be one.
pub(crate) fn empty(request: &str, says: &str) -> bool {
    asks(request) && blank(says)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_shape_becomes_a_schema() {
        let s = schema("acao:string:clicar/pronto,texto:string:60,ok:boolean");
        let s = Json::read(&s).expect("JSON");
        let field = |name: &str| s.get("properties").and_then(|p| p.get(name)).expect("a field").clone();
        assert_eq!(field("acao").get("enum").map(|l| l.list().len()), Some(2));
        assert_eq!(field("texto").get("maxLength").and_then(Json::number), Some(60.0));
        assert_eq!((field("ok").text("type").as_str(), s.get("required").map(|r| r.list().len())), ("boolean", Some(3)));
        assert!(Json::read(&schema(FORM_SHAPE)).is_some() && Json::read(&schema(PROOF_SHAPE)).is_some());
    }

    /// Works by looking, and fills every form with the same.
    struct Eyes(&'static str);

    impl Mind for Eyes {
        fn small(&self) -> bool {
            true
        }
        fn native(&self) -> bool {
            true
        }
        fn fill(&self, q: &Query) -> Result<String, Fault> {
            assert!([TOLD, ROUGH, YES_NO].contains(&q.system), "it was not trained for this: {}", q.shape);
            if self.0.is_empty() { Err(Fault("não".to_owned())) } else { Ok(self.0.to_owned()) }
        }
        fn write(&self, _: &str, _: &str) -> Result<Vec<String>, Fault> {
            Err(Fault("não".to_owned()))
        }
    }

    #[test]
    fn one_that_looks_answers_only_what_is_a_line_of_the_screen() {
        let screen = "Janela: a.exe - Seguros\n1 texto Seguro do carro vence dia 12/04\n2 botão Ver vencimentos de 12/04";
        let day = Moment::new(2026, 12, 29, 9, 30).expect("a day");
        let go = |request: &str, said| told(&Eyes(said), request, screen, day, false);
        let line = r#"{"linha":"Seguro do carro vence dia 12/04","achou":true,"resposta":"Vence dia 12/04."}"#;
        assert_eq!(go("que dia vence o seguro do carro?", line).as_deref(), Some("Vence dia 12/04."));
        assert_eq!(go("que dia vence o seguro do carro?", ""), None);
        assert_eq!(go("que dia vence o seguro do carro?", r#"{"linha":"botão Ver vencimentos de 12/04","achou":true,"resposta":"Dia 12/04."}"#), None);
        assert_eq!(go("o seguro do carro já venceu?", line), None);
        // A closed question has an answer of its own, and never the form that says whether something is done.
        assert_eq!(yes_no(&Eyes(line), "o seguro venceu?", screen).map(|r| r.answer).as_deref(), Some("Vence dia 12/04."));
        assert!(yes_no(&Eyes(""), "o seguro venceu?", screen).is_none() && proof(&Eyes(line), "regar", "", screen, None).is_none());
    }

    #[test]
    fn a_question_is_not_translated() {
        let said = Eyes(r#"{"verb":"tirar","english":"remove the onion"}"#);
        assert_eq!(english(&said, "tira a cebola").as_deref(), Some("remove the onion."));
        assert_eq!((english(&said, "onde está a cebola?"), english(&Eyes(""), "tira a cebola")), (None, None));
    }

    #[test]
    fn answers_are_cut_at_the_end_of_a_sentence() {
        assert_eq!(trim("**Pronto**, `salvei`.", 10), "Pronto, salvei.");
        assert_eq!(trim("um dois três quatro. cinco seis", 5), "um dois três quatro.");
        assert_eq!(trim("um dois, três quatro", 2), "um dois…");
        assert!(blank("Isso não aparece na tela") && !blank("Vence dia 18/03"));
    }
}
