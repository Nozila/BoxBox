//! The last thing done on the screen: what was asked, how it ended and, when it stopped for lack of an answer, what it was asking. It is
//! what makes "a primeira", said later, go on with the task. `Deed` of src/Which.cs, in the same diary as the C#.
use crate::clock::Moment;
use crate::diary::{is, map, said, text, time, Diary};
use crate::json::Json;
use crate::lang::t;
use crate::reflex::{plan, Home};
use crate::rx::rx;
use crate::talk::{list, lower};
use crate::topics;
use crate::tr;
use crate::twice::covered;
use crate::voice::acts;
use boxbox_guarda::text::{plain, short, words};

/// What a yes, right after it, is of.
fn offer() -> String {
    t("Quer que eu abra essa conversa?")
}

const HALT: &str = "Parei. Nada mais vai ser feito.";
/// "eu falei level, não horas": the same task again, with the words of the person. Nobody rewrites them on the way.
pub const WRONG: &str = ". Correção da pessoa: ";

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Deed {
    pub request: String,
    /// What it was asking when it stopped.
    pub question: Option<String>,
    pub said: String,
    /// Every step and what it caused, for whoever goes on.
    pub trail: String,
    /// What stopped it.
    pub stuck: String,
    /// The steps in the words of a person.
    pub did: Vec<String>,
    pub good: bool,
    /// It stopped because the person wanted.
    pub quit: bool,
    /// The program closed in the middle of it.
    pub cut: bool,
    pub at: Option<Moment>,
}

impl Deed {
    fn read(j: &Json) -> Option<Deed> {
        let did = j.get("Did").map_or(&[][..], Json::list).iter().filter_map(Json::str).map(str::to_owned).collect();
        let own = |n: &str| said(j, n).to_owned();
        let d = Deed { request: own("Request"), question: j.get("Question").and_then(Json::str).map(str::to_owned), said: own("Said"), trail: own("Trail"), stuck: own("Stuck"), did, good: is(j, "Good"), quit: is(j, "Quit"), cut: is(j, "Cut"), at: time(j, "Time") };
        (!d.request.is_empty()).then_some(d)
    }

    fn write(&self) -> Json {
        let own = |s: &str| if s.is_empty() { Json::Null } else { text(s) };
        map([("Request", text(&self.request)), ("Question", self.question.as_deref().map_or(Json::Null, text)), ("Said", own(&self.said)), ("Time", self.at.map_or(Json::Null, |m| Json::Text(m.stamp()))), ("Trail", own(&self.trail)), ("Stuck", own(&self.stuck)), ("Did", Json::List(self.did.iter().map(|s| text(s)).collect())), ("Good", Json::Bool(self.good)), ("Quit", Json::Bool(self.quit)), ("Steps", Json::Null), ("Cut", Json::Bool(self.cut))])
    }

    fn minutes(&self, now: Moment) -> f64 {
        self.at.map_or(f64::MAX, |at| (now.seconds() - at.seconds()) as f64 / 60.0)
    }

    pub fn fresh(&self, now: Moment) -> bool {
        (-1.0..15.0).contains(&self.minutes(now))
    }

    /// The person told it to stop. It does not come back by itself, nor with a loose "pronto".
    pub fn halted(&self) -> bool {
        self.quit || self.said == HALT || self.said == t(HALT)
    }

    /// The one of the conversation in use, for as long as somebody comes back to it; without one there, the last of all, for a few minutes.
    pub fn current(d: &Diary, now: Moment) -> Option<Deed> {
        let own = topics::deed(d, &topics::now(d)).and_then(Deed::read).filter(|w| w.minutes(now) < 48.0 * 60.0);
        own.or_else(|| Deed::last(d).filter(|w| w.fresh(now)))
    }

    /// The last of all.
    pub fn last(d: &Diary) -> Option<Deed> {
        d.field("Deed").and_then(Deed::read)
    }

    /// How it ended is written in the conversation it was asked in.
    pub fn keep(&self, d: &mut Diary) {
        let j = self.write();
        let id = topics::now(d);
        topics::done(d, &id, j.clone());
        d.put("Deed", j);
    }

    /// Was the end of it the last thing said in its conversation? Then what comes next is about it, whatever the hour.
    fn ends(&self, d: &Diary, now: Moment) -> bool {
        if self.fresh(now) {
            return true;
        }
        let head = |s: &str| plain(&short(s, 60));
        let end = head(self.question.as_deref().unwrap_or(&self.said));
        topics::answer(d).is_some_and(|l| !end.is_empty() && (head(l) == end || head(l) == head(&self.said)))
    }

    /// The last thing said in the conversation is how it ended.
    fn told(&self, d: &Diary) -> bool {
        let head = |s: &str| plain(&short(s, 60));
        topics::answer(d).is_some_and(|l| head(l) == head(&self.said))
    }

    /// The conversation, other than this one, where something was left: what stopped comes before what ended. Its number, its name and
    /// the work.
    fn elsewhere(d: &Diary, here: &str, now: Moment) -> Option<(String, String, Deed)> {
        let mut best: Option<(String, String, Deed)> = None;
        for (id, name, j) in topics::deeds(d).filter(|t| t.0 != here) {
            let Some(w) = Deed::read(j).filter(|w| w.lives(now)) else { continue };
            if best.as_ref().is_none_or(|(_, _, b)| !w.good && b.good || w.good == b.good && w.at > b.at) {
                best = Some((id.to_owned(), name.to_owned(), w));
            }
        }
        best
    }

    /// Somebody may still come back to it.
    fn lives(&self, now: Moment) -> bool {
        self.minutes(now).abs() <= 48.0 * 60.0
    }

    pub fn tell(&self) -> String {
        self.says(false)
    }

    /// What it did and where it stopped, from what was written down while it worked. No AI: it cannot remember it differently. `away`: told
    /// from another conversation, where "tenta de novo" would not reach it.
    fn says(&self, away: bool) -> String {
        let mut s = t("No pedido “") + &short(first(&self.request), 90) + "”, ";
        if self.did.is_empty() {
            s += &t("não cheguei a fazer nenhum passo.");
        } else {
            s += &(list(&self.did[self.did.len().saturating_sub(6)..]) + ".");
        }
        if self.good {
            return s + &t(" Terminei, até onde eu vi na tela.");
        }
        if let Some(q) = self.question.as_deref().filter(|q| !q.is_empty()) {
            return s + &t(" Parei esperando a sua resposta: ") + q;
        }
        if !self.stuck.is_empty() {
            s += &(t(" Travei aqui: ") + &lower(self.stuck.trim_end_matches('.')) + ".");
        } else if !self.said.is_empty() {
            s += &format!(" {}.", self.said.trim_end_matches('.'));
        }
        if away { s } else { s + &t(" Diga o que faltou, ou “tenta de novo”, e eu continuo daí.") }
    }
}

/// What comes of a sentence that is about the last work, before anything else tries it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Next {
    Says(String),
    /// The person accepted to go to another conversation: what they said, and this, go there.
    Opens { says: String, topic: String },
    /// Told to the person, and the request that goes to the agent with what they answered.
    Does { says: String, request: String, given: Option<String> },
}

/// "Continua", "tenta de novo", "eu falei level", "a primeira", "onde você parou?". None: it is not about it. `minded`: there is an AI.
pub fn next(what: &str, d: &mut Diary, now: Moment, home: &Home) -> Option<Next> {
    let p = plain(what).trim().to_owned();
    // "sim", right after it offered the conversation where the work stopped.
    if rx!(r"^(?:sim|s|quero|pode|claro|isso|ok|abr[ae]|abrir|yes|yeah|sure|open)(?:[, ]+(?:sim|pode|quero|abr[ae]|abrir|essa|ela|a conversa|conversa|la|por favor|open|it|please))*[ .!]*$").hit(&p) {
        let end = d.list("Talk").last().filter(|l| !is(l, "Mine") && said(l, "Text").ends_with(&offer()));
        if let Some((topic, _, w)) = end.and_then(|l| Deed::elsewhere(d, topics::of(l), now)) {
            return Some(Next::Opens { says: t("Abri a conversa. ") + &w.tell(), topic });
        }
    }
    if itself(what) {
        let here = topics::now(d);
        if let Some(w) = topics::deed(d, &here).and_then(Deed::read).filter(|w| w.lives(now)) {
            return Some(Next::Says(w.tell()));
        }
        if let Some((_, name, w)) = Deed::elsewhere(d, &here, now) {
            let head = if w.good { t("Nesta conversa eu não fiz nada na tela. O último trabalho foi na conversa “") } else { t("Nesta conversa eu não travei em nada. O que parou foi na conversa “") };
            return Some(Next::Says(format!("{head}{name}”. {} {}", w.says(true), offer())));
        }
        return Deed::last(d).filter(|w| w.lives(now)).map(|w| Next::Says(w.tell()));
    }
    let w = Deed::current(d, now)?;
    if w.question.is_none() && home.mind && !w.said.is_empty() && corrects(what) && w.told(d) {
        return Some(Next::Does { says: t("Certo, entendi errado. Vou de novo, com o seu pedido inteiro."), request: mend(&w.request, &w.said, what), given: None });
    }
    if w.question.is_some() && w.ends(d, now) && answers(what, home) {
        let told = Deed { question: None, ..w.clone() };
        told.keep(d);
        return Some(Next::Does { says: t("Entendi. Continuo de onde parei."), request: w.request, given: Some(what.to_owned()) });
    }
    // What was covered is not in the file: it has to be said again.
    let whole = |w: &Deed| if w.request.contains("••••") { mend(&w.request, "", &t("o número coberto você pergunta para mim")) } else { w.request.clone() };
    if rx!(r"^(?:pode )?(?:continua|continuar|continue|segue|prossiga|go on|keep going)[ .!]*$").hit(&p) {
        if w.good {
            return Some(Next::Says(t("Esse pedido eu já terminei. Se quiser mudar alguma coisa, me diga o quê.")));
        }
        return Some(Next::Does { says: t("Certo. Continuo de onde parei."), request: whole(&w), given: None });
    }
    let again = rx!(r"^(?:(?:mas|cara|po|mano|nao|entao|agora)[, ]+)*(?:tenta|tente|faz|faca|try)(?: isso)? (?:de novo|outra vez|novamente|again)[ .!]*$").hit(&p);
    again.then(|| Next::Does { says: t("Vou tentar de novo."), request: whole(&w), given: None })
}

/// "eu falei level, não horas", with the whole request in front.
pub fn mend(request: &str, says: &str, what: &str) -> String {
    let wrong = !says.is_empty() && !rx!("^(?:Cheguei|Parei|Tentei|I got|Stopped|I tried)").hit(says);
    format!("{}{WRONG}{}{}", request.trim_end_matches(['.', ' ']), what.trim().trim_end_matches('.'), if wrong { format!(" (a resposta “{}” estava errada)", short(says, 120)) } else { String::new() })
}

/// Between the request and the answer that was missing, when the two go together.
const MARK: char = '\u{2}';

pub fn join(request: &str, given: Option<&str>) -> String {
    given.map_or_else(|| request.to_owned(), |g| format!("{request}{MARK}{g}"))
}

pub fn split(both: &str) -> (&str, Option<&str>) {
    both.split_once(MARK).map_or((both, None), |(r, g)| (r, Some(g)))
}

/// What the person wrote of it last.
pub fn told(request: &str) -> &str {
    request.rsplit(WRONG).next().unwrap_or(request)
}

/// The same request, whatever was corrected in it.
pub fn same(a: &str, b: &str) -> bool {
    plain(first(a)).trim() == plain(first(b)).trim()
}

/// The request without what was corrected in it.
pub fn first(request: &str) -> &str {
    request.split(WRONG).next().unwrap_or(request)
}

/// "pode ser uma nega maluca", said while it works: the same task, with that changed. Only makes sense with something going on.
pub fn amends(what: &str, home: &Home) -> bool {
    let p = plain(what).trim().trim_end_matches(['.', '!', ' ']).to_owned();
    let song = rx!(r"^(?:muda|mude|troca|troque|pula|pule) (?:de |a |essa |esta |para a |pra )?(?:proxima )?(?:musica|faixa)$").hit(&p);
    (2..=30).contains(&words(&p).len())
        && !p.ends_with('?')
        && !song
        && plan(what, home, false).is_none()
        && (rx!(r"^(?:(?:ah|ai|ei|nao|mas|e|olha|cara|mano|box box|na verdade|alias|entao|melhor|pensando bem|actually|no|wait)[,. ]+)*(?:pode ser |troca |troque |muda |mude |em vez d|ao inves d|no lugar d|prefiro |quero (?:que seja |uma? |outr[oa] |com |sem )|que seja |tem que ser |so que |sem |com (?:mais|menos) |mais (?:clar|escur|barat|perto|curt|long|simpl|rapid)|menos |esquece .{3,40} (?:e|faz|quero) |instead |make it |change (?:it )?to |rather |i.d rather |without |(?:faz|faca|deixa|bota|coloca|poe|usa|pinta|make|do|put|paint) (?:ele|ela|eles|elas|isso|isto|it|them|that)\b)").hit(&p) || turns(&p))
}

/// "na verdade, ..." turns what was asked, whatever comes after it, unless it is a question.
fn turns(p: &str) -> bool {
    rx!(r"^(?:.{0,24}[, ])?(?:na verdade|alias|melhor|pensando bem|actually)[, ]+\S+ \S").hit(p)
        && !rx!(r"^(?:.{0,24}[, ])?(?:na verdade|alias|melhor|pensando bem|actually)[, ]+(?:que |qual|quem|quando|onde|quant|como |por ?que |what|who|when|where|how|why)").hit(p)
}

/// The person says that what was done is not what they asked.
pub fn corrects(what: &str) -> bool {
    let p = plain(what).trim().to_owned();
    !p.is_empty() && !p.ends_with('?') && words(&p).len() <= 30 && rx!(r"^(?:(?:nao|nn|n|no|cara|mano|po|poxa|mas|ue|but|dude)[,.! ]+)*(?:eu (?:falei|pedi|disse|perguntei|quis dizer)(?! (?:com|pr[ao]|para) )|(?:isso )?(?:ta|esta) errad[oa]|errou|errad[oa]\b|nao (?:era|foi|e) (?:isso|ess[ea]|o que)|nao (?:pedi|falei|perguntei) |(?:tu|vc|voce) (?:so|apenas|esqueceu|parou|nao (?:fez|clicou|abriu|terminou|desenhou|escreveu|mandou|salvou))\b|(?:agora |agr )?falta |era (?:pra|para) |quis dizer |faltou |(?:(?:isso|isto|esse desenho|o desenho|ele|ela)(?: ai)? )?(?:(?:nao|nn|n) (?:se )?parec\w* (?:com )?(?:nada|o que|oq|com o que|(?:um|uma) )|(?:nao|nn|n) ficou (?:bom|boa|igual|parecid|como)|(?:nao|nn|n) tem nada a ver|(?:ta|esta|ficou) (?:muito |bem )?(?:horrivel|ruim|pessim|feio|feia|nada a ver))|i (?:said|asked|meant) |(?:that.?s |it.?s )?wrong\b|(?:that.?s )?not what i )").hit(&p)
}

/// A sentence that may bring back what the person had stopped.
pub fn resumes(what: &str, home: &Home) -> bool {
    acts(what, home) || plan(what, home, false).is_some() || corrects(what) || rx!(r"\b(?:continu\w*|retom\w*|recomec\w*|de novo|novamente|outra vez|volta a|segue|prossig\w*|refaz\w*|tent[ae]\w*|desenh\w*|continue|resume|again|go on|retry)\b").hit(&plain(what))
}

/// "onde vc travou?", "por que parou?": the person asks about the work itself, and not about a game or the computer.
pub fn itself(what: &str) -> bool {
    let p = format!(" {} ", rx!(r"[^a-z0-9]+").swap(&plain(what), " ").trim());
    if words(&p).len() > 14 || rx!(r" (?:jogo|pc|computador|notebook|windows|fps|internet|placa|processador|game) ").hit(&p) {
        return false;
    }
    rx!(r" (?:onde|aonde|por ?que|porque|pq|qual|quais|o que|oq|como|em que|where|why|what) .*(?:vc|voce|tu|sua|teu|tua|you|your) (?:\w+ ){0,3}(?:trav\w+|empac\w+|parou|parando|parado|errou|falhou|conseguiu|tentou|duvida|dificuldade|problema|perdido|perdeu|fez|fazendo|stuck|stopped|failed|did|problem) ").hit(&p)
        || rx!(r" (?:onde|por ?que|porque|pq|o que|oq) (?:que )?(?:trav\w+|empac\w+|parou|deu errado|falhou|aconteceu) $").hit(&p)
        || rx!(r" (?:vc|voce|tu) (?:ta |esta )?(?:trav\w+|empac\w+|perdido) ").hit(&p)
}

/// Is this sentence the answer that was missing? Another request, another question, or asking to go on without answering is not.
pub fn answers(what: &str, home: &Home) -> bool {
    let p = plain(what).trim().to_owned();
    !p.is_empty() && words(&p).len() <= 30 && !p.ends_with('?') && !acts(what, home) && plan(what, home, false).is_none() && !rx!(r"^(?:pode )?(?:continua|continuar|continue|segue|prossiga|go on|keep going|(?:tenta|tente|faz|faca|try)(?: isso)? (?:de novo|outra vez|novamente|again))[ .!]*$").hit(&p) && !rx!(r"^(?:quem|quando|quanto|quantos|quantas|onde|por ?que|como|o que|oq|que horas|deixa|esquece|esqueca|cancela|nao precisa|obrigad[oa]|valeu|who|when|what|why|how|never mind|forget it)\b").hit(&p)
}

/// What the AI of the conversation is told of the last work, so that "agora manda pra Ana" is about it.
pub fn before(d: &Diary, now: Moment) -> String {
    let Some(w) = Deed::current(d, now) else { return String::new() };
    let steps = if w.trail.is_empty() { String::new() } else { format!(" Os passos dados, e no que deram:\n{}\nSe perguntarem o que você fez ou onde parou, responda por estes passos, sem inventar.", crate::talk::prefix(&w.trail, 900)) };
    let quit = if w.halted() { " Foi a pessoa que mandou parar: só volte a isso se ela pedir com todas as letras." } else { "" };
    format!("\nA última coisa feita na tela foi “{}”, e terminou assim: “{}”.{steps}{quit} Se a mensagem de agora continuar, corrigir ou completar isso, chame usar_computador com o pedido original inteiro, palavra por palavra, mais a correção. Não troque o que a pessoa quer pelo que apareceu na resposta errada. Não responda como se fosse outro assunto.", crate::talk::prefix(&w.request, 300), crate::talk::prefix(&w.said, 300))
}

// ---- cut in the middle: `Midst`

const AGREED: &str = "Já teve o sim da pessoa e pode já ter sido feito: ";

/// The step that nobody saw end.
pub const OPEN: &str = "o programa fechou aqui; olhe na tela se já aconteceu antes de repetir";

/// What was written while it worked: what had a yes goes first, because it may not be done twice without the person noticing. The end is
/// what matters most, so the beginning is what goes away when it is long.
pub fn trail(steps: &str, open: Option<&str>, agreed: &[String]) -> String {
    let mut all = steps.to_owned();
    if let Some(s) = open {
        all += &format!("{}{s} -> {OPEN}", if all.is_empty() { "" } else { "\n" });
    }
    let n = all.chars().count();
    if n > 1300 {
        all = format!("…{}", all.chars().skip(n - 1300).collect::<String>());
    }
    covered(&agreed.iter().fold(all, |all, s| format!("{AGREED}{}\n{all}", s.replace('\n', " "))))
}

/// The last try was cut in the middle of something, or of what had a yes.
pub fn dangling(before: &str) -> bool {
    before.contains(OPEN) || before.contains(AGREED)
}

/// A question for something that already had a yes before the program closed says so. The second yes is of the person, and never a
/// repetition that nobody noticed.
pub fn warn(before: &str, question: &str) -> String {
    let had = |s: &str| s.strip_prefix(AGREED).is_some_and(|s| crate::recall::alike(s, question) >= 0.4);
    if before.lines().any(had) { question.to_owned() + &t("\nAtenção: você já tinha deixado isto antes de o programa fechar, e pode já ter sido feito. Confira antes.") } else { question.to_owned() }
}

/// What was going on when the program closed becomes something that can be continued, and what the person is told.
pub fn recover(d: &mut Diary, request: &str, trail: &str, did: Vec<String>, open: Option<&str>, at: Moment) -> String {
    let stuck = open.map_or_else(|| t("o programa fechou no meio"), |s| t("o programa fechou enquanto eu fazia isto: ") + &lower(s));
    Deed { request: covered(request), said: t("O programa fechou no meio."), trail: trail.to_owned(), stuck, did, cut: true, at: Some(at), ..Deed::default() }.keep(d);
    tr!("Da outra vez o programa fechou no meio de “{}”. Diga continua, e eu sigo daí.", short(first(request), 90))
}
