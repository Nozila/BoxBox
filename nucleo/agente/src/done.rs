//! "Done" needs a proof on the screen: the order in which `Wits.Done` and `Wits.Settle` of src/Wits.cs go over the checks. The
//! AI is asked by whoever calls, and only when the program could not tell by itself.
use crate::compass;
use crate::checks::{again, asked, asks, clicked, closed, contrary, meant, owed, pending, pressed, shut, sure, swapped, then, took, unmarked, unmoved, unpicked, untaken, value, waiting, wider};
use crate::hope;
use crate::keen::{doing, proved};
use crate::proofs::{buttons, echo, gone, hollow, idle, named, opened, real, shown, turned, unturned};
use crate::rx::{escape, group, rx, Rx};
use crate::landed;
use crate::sequel;
use boxbox_guarda::text::{plain, short, units, words};

/// What the AI answers when it is asked whether the request is done.
#[derive(Debug, Clone, Default)]
pub struct Proof {
    /// "prova": the line of the screen that shows it.
    pub proof: String,
    /// "mostra": what that line shows.
    pub shows: String,
    /// "estado": how it is now, to be told to the person.
    pub state: String,
    /// "cumprido". None when it did not say.
    pub done: Option<bool>,
    /// "passo": whether the last step worked.
    pub worked: Option<bool>,
    /// "falta".
    pub missing: String,
}

/// Whether it is done, and how it is now or what is missing.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Judged {
    /// None when nobody could tell.
    pub done: Option<bool>,
    pub says: String,
}

fn judged(done: Option<bool>, says: impl Into<String>) -> Judged {
    Judged { done, says: says.into() }
}

fn not_yet(says: impl Into<String>) -> Judged {
    judged(Some(false), says)
}

/// Everything that a proof is compared with.
#[derive(Debug, Clone, Copy)]
pub struct Case<'a> {
    pub request: &'a str,
    /// The lines of the steps.
    pub past: &'a str,
    /// The screen of now, as the AI reads it.
    pub screen: &'a str,
    /// What the AI wants to finish saying.
    pub claim: Option<&'a str>,
    /// The first screen of all.
    pub start: Option<&'a str>,
}

impl Case<'_> {
    /// `think` asks the AI, and gives back None when there was no answer.
    pub fn done(&self, think: &dyn Fn() -> Option<Proof>) -> Judged {
        if let Some(j) = self.alone() {
            return j;
        }
        let Some(mut p) = think() else { return Judged::default() };
        let Some(done) = p.done else { return Judged::default() };
        let state = rx!(r"^[\s:;,.]+").swap(p.state.trim(), "");
        if !done {
            return not_yet(state);
        }
        // It left the proof empty and copied it beside.
        if hollow(&p.proof) {
            p.proof = shown(&p.shows, self.start, self.screen).unwrap_or_default();
        }
        if !asked(self.request) && !asks(self.request) && buttons(&p.proof, self.past, self.screen) {
            return not_yet("a prova são botões que ninguém apertou, e não o resultado");
        }
        if !rx!(r"[\p{L}\p{Nd}]").hit(&p.proof) {
            return judged(None, "falta ver o resultado na tela");
        }
        self.proved(&p, state)
    }

    /// For an AI that looked at the picture before it said that it is done: what can be read is checked here, and the rest is its
    /// word.
    pub fn looked(&self) -> Judged {
        let against = || {
            if asks(self.request) {
                return None;
            }
            contrary(self.request, self.screen).or_else(|| landed::again(self.request, self.screen)).or_else(|| self.left().map(|left| format!("falta clicar em {left}"))).or_else(|| compass::walked(self.request, self.past, self.start.unwrap_or(""), self.screen)).map(not_yet)
        };
        self.alone().or_else(against).unwrap_or_default()
    }

    /// What still has to be clicked.
    fn left(&self) -> Option<String> {
        let Case { request, past, screen, start, .. } = *self;
        waiting(request, past, screen).or_else(|| again(past, screen)).or_else(|| sure(request, past, start, screen)).or_else(|| value(request, past, screen))
    }

    /// What needs no AI: what was opened is there, what is still waiting to be clicked proves nothing.
    fn alone(&self) -> Option<Judged> {
        let Case { request, past, screen, claim, start } = *self;
        if let Some(there) = claim.and_then(|_| opened(request, past, screen)) {
            return Some(judged(Some(true), format!("Abri {there}")));
        }
        if !asks(request) {
            if let Some((bare, who)) = sequel::without(request, start, screen) {
                return Some(not_yet(format!("“{}” mudou, mas sem {who}: falta pôr {who}", short(&bare, 60))));
            }
        }
        if asked(request) || asks(request) {
            return None;
        }
        if let Some(still) = landed::still(request, screen) {
            return Some(not_yet(format!("“{}” continua na tela", short(&still, 60))));
        }
        let held = owed(request, past, screen).or_else(|| pending(request, past, screen));
        if let Some(held) = held.or_else(|| unmarked(request, screen)).or_else(|| unpicked(request, past, screen)) {
            return Some(not_yet(format!("falta clicar em {held}")));
        }
        let start = start.unwrap_or("");
        proved(request, past, start, screen).map(|now| judged(Some(true), now))
    }

    /// The AI says that it is done and shows a line for it.
    fn proved(&self, p: &Proof, state: String) -> Judged {
        let Case { request, past, screen, claim, start } = *self;
        let (question, proof) = (asks(request), p.proof.trim());
        if !question {
            if let Some(other) = contrary(request, screen) {
                return not_yet(other);
            }
            if let Some(left) = self.left().or_else(|| shut(request, past, proof, screen)) {
                return not_yet(format!("falta clicar em {left}"));
            }
            if let Some(why) = self.wide() {
                return not_yet(why);
            }
            let changed = gone(request, past, start, screen).or_else(|| turned(request, past, start, screen));
            if changed.or_else(|| named(request, past, start, screen)).is_some() {
                return judged(Some(true), state);
            }
        }
        if let Some(open) = hope::open(request, past, p.worked, &p.missing, proof) {
            return not_yet(open);
        }
        let told = claim.map_or_else(|| format!("{state} {proof}"), str::to_owned);
        if let Some(swap) = swapped(request, &told) {
            return not_yet(swap);
        }
        if let Some(why) = self.clickable(proof) {
            return not_yet(why);
        }
        let mut all = format!("{screen} {}", hope::bare(past));
        if question {
            all.extend([" ", request]);
        }
        let Some(real) = real(proof, &all) else {
            let field = if question { None } else { took(past, start, screen) };
            return field.map_or_else(|| not_yet(state), |line| judged(Some(true), line));
        };
        if let Some(why) = self.short_of(proof, &real, question) {
            return not_yet(why);
        }
        let says = if echo(&state, request) { String::new() } else { state };
        // A proof that is not on the screen was made up.
        let shown = plain(&real);
        let none = shown.trim().is_empty() || shown.trim().starts_with("nenhum");
        judged((!none).then_some(true), says)
    }

    /// The box that was just clicked takes the thing of the request with it, and everything else too.
    fn wide(&self) -> Option<String> {
        let last = self.past.trim_end().rsplit('\n').next()?;
        let m = rx!(r#"^\s*clicar(?: \d+)? "([^"]+)""#).caps(last)?;
        let clicked = group(&m, 1);
        let is_box = Rx::new(&format!(r"(?m)^\s*\d+ caixa {}\s*\[", escape(clicked)));
        let start = self.start.filter(|_| is_box.hit(self.screen))?;
        let rows = rx!(r"(?m)^\s*\d+ (?:item|botão|caixa|opção) (.+?)\s*$").all(start);
        let names: Vec<&str> = rows.iter().map(|m| group(m, 1)).collect();
        let wide = short(&wider(clicked, self.request, &names)?, 50);
        Some(format!("o pedido é sobre “{wide}”, e nada foi feito com ele: desfaça e mexa só nele"))
    }

    /// The proof is something that still has to be clicked, or was there all along.
    fn clickable(&self, proof: &str) -> Option<String> {
        let Case { request, past, screen, start, .. } = *self;
        let looks = asked(request);
        if let Some(m) = rx!(r"^\d+ (?:item|menu|botão|opção|link) ([^=\[\]]+)$").caps(proof).filter(|_| !looks) {
            let name = group(&m, 1);
            if meant(name, request) && !clicked(past, name) && !came(name, past, start.unwrap_or("")) {
                return Some(format!("falta clicar em {}", name.trim()));
            }
        }
        if let Some(still) = unmoved(request, past, proof, screen, start) {
            return Some(still);
        }
        let name = rx!(r"^\d+\s+").swap(proof, "");
        let name = rx!(r"^(?:menu|botão|opção|link)\s+").swap(&name, "").trim().to_owned();
        if looks || units(&name) < 2 || name.contains(['[', '=']) {
            return None;
        }
        let there = Rx::new(&format!(r"(?m)^\d+ (?:menu|botão|opção|link) {}\s*$", escape(&name)));
        let waits = there.hit(screen) && !clicked(past, &name);
        waits.then(|| format!("“{name}” é um botão que ainda dá para clicar, e não o resultado"))
    }

    /// The part of the proof that is really on the screen only shows that it got near.
    fn short_of(&self, proof: &str, real: &str, question: bool) -> Option<String> {
        let Case { request, past, screen, start, .. } = *self;
        if real != proof {
            if let Some(again) = unmoved(request, past, real, screen, start) {
                return Some(again);
            }
        }
        if question {
            return None;
        }
        if let Some(why) = unturned(request, past, real).or_else(|| untaken(request, past, real, screen)) {
            return Some(why);
        }
        // Only the number of the line was given.
        let full = rx!(r"^\d{1,3}$").hit(real).then(|| Rx::new(&format!(r"(?m)^\s*{} \S+ .+$", real.trim())));
        let line = full.and_then(|r| r.caps(screen).map(|m| group(&m, 0).trim().to_owned()));
        idle(request, past, line.as_deref().unwrap_or(real), screen, start)
    }
}

/// "Lanche da casa" became "Lanche da casa, sem cebola" after "Salvar": the line is what came out of it, and not something that
/// is still to be opened. `Wits.Came`.
pub fn came(name: &str, past: &str, start: &str) -> bool {
    let (name, last) = (plain(name).trim().to_owned(), past.trim_end().rsplit('\n').next().unwrap_or(""));
    let press = rx!(r#"^.*?\b(?:clicar|duplo)(?: \d+)? "([^"]+)"(?! -> (?:falhou|não fiz|não repeti))"#).caps(last);
    let keeps = rx!(r"^(?:ok|salvar|save|aplicar|apply|confirmar|confirm|concluir|concluido|done|gravar|definir|set)\b");
    if name.is_empty() || start.is_empty() || !press.is_some_and(|m| keeps.hit(plain(group(&m, 1)).trim())) {
        return false;
    }
    let rows = rx!(r"(?m)^\s*\d+ \S+ ([^\[\]=\r\n]{3,60}?)\s*(?:\[[^\]]*\])?\s*$").all(start);
    let olds: Vec<String> = rows.iter().map(|m| plain(group(m, 1)).trim().to_owned()).collect();
    let grew = |old: &String| units(old) > 2 && name.strip_prefix(old.as_str()).and_then(|r| r.chars().next()).is_some_and(|c| !c.is_alphanumeric());
    !olds.contains(&name) && olds.iter().any(grew)
}

/// "It is unlocked. If you want me to lock it, just say so", to who already said "if it is not locked, lock it": it offers what
/// was asked. The verb is of the request, so an offer of something else is only good manners. `Wits.Offers`.
pub fn offers(request: &str, says: &str) -> bool {
    let offer = rx!(r"\b(?:(?:se )?(?:voce )?(?:quiser|quer|prefere|preferir) que eu|posso|want me to|would you like me to|if you want,? i can|i can)\s+(?:(?:ja|a|o|as|os|it|also|tambem)\s+)*([a-z]{4,})");
    let says = plain(says);
    let Some(m) = offer.caps(&says) else { return false };
    let ask = then(request).map_or_else(|| if asks(request) { Vec::new() } else { words(request) }, |v| vec![v]);
    let to = group(&m, 1);
    let stem = &to[..if to.len() < 6 { to.len() - 1 } else { (to.len() - 3).max(4) }];
    ask.iter().any(|w| units(w) > 3 && w.starts_with(stem))
}

/// "Yes, what is on sale is not exchanged": the first word says the contrary of the rest. It may still be right ("yes, there is
/// nothing to pay"), so it is only asked to look at it again. `Wits.Twisted`.
pub fn twisted(says: &str) -> bool {
    let t = plain(says).trim().to_owned();
    rx!(r"^(?:sim|yes)\b[^.;!?]{0,120}\b(?:nao|nunca|nenhum\w*|not|never|no|isn'?t|aren'?t|doesn'?t|don'?t|can'?t)\b").hit(&t)
        && !rx!(r"^(?:sim|yes)\b[^.;!?]*\b(?:mas|porem|so que|embora|but|though|except|menos)\b").hit(&t)
}

/// It was asked in Portuguese and answered in English: only the words that nobody wrote, neither the person nor the screen, count.
/// `Wits.Foreign`.
pub fn foreign(request: &str, says: &str, screen: &str) -> bool {
    if crate::crossed::spoken() || says.is_empty() {
        return false;
    }
    let of = |s: &str| words(&plain(s));
    let here = |w: &&String| rx!("^(?:o|a|os|as|de|que|e|do|da|dos|das|no|na|nos|nas|em|para|com|um|uma|esta|estao|sao|foi|tem|nao|sim|por|ate|mais|voce|seu|sua|ao|se)$").hit(w);
    let there = |w: &&String| rx!("^(?:the|is|are|was|were|not|yes|and|of|with|there|has|have|this|that|your|you|from|above|below|until|after|before|items?|only|by|at|to|it|its|will|can|been|they)$").hit(w);
    let asks = |w: &&String| there(w) || rx!("^(?:what|which|who|where|when|how|why|does|did|could|please|my|any|show|tell|many|much)$").hit(w);
    let (ask, seen, l) = (of(request), of(screen), of(says));
    if ask.iter().filter(asks).count() > ask.iter().filter(here).count() {
        return false;
    }
    let away = l.iter().filter(there).filter(|w| !seen.contains(w) && !ask.contains(w)).count();
    away > 0 && away > l.iter().filter(here).count()
}

/// "Copiando 1.204 arquivos, 12%", that was not there before the button was pressed: what was asked began, and how long it takes is
/// up to the computer. The line, or None. `Wits.Going`.
pub fn going(request: &str, past: &str, start: &str, screen: &str) -> Option<String> {
    let waits = rx!(r"\b(?:quando|ate|depois|assim que|espera\w*|termin\w*|when|until|after|wait)\b").hit(&plain(request));
    if asked(request) || asks(request) || start.is_empty() || waits || pressed(past).is_empty() {
        return None;
    }
    let runs = |p: &str| {
        rx!(r"\b(?:em andamento|in progress)\b").hit(p)
            || rx!(r"\b[a-z]{3,}(?:ando|endo|indo|ing)\b").hit(p)
                && rx!(r"\d ?%|\b\d+ (?:de|of) \d+\b|\b(?:falta|faltam|resta|restam|remaining|left)\b|(?:\.\.\.|…)$").hit(p)
    };
    let lines = rx!(r"(?m)^\s*\d+ (?:texto|item|barra|andamento|escrito) ([^\r\n]{3,120}?)\s*$").all(screen);
    let goes = |l: &str| runs(&plain(l)) || doing(&plain(l), request, past);
    lines.iter().map(|m| group(m, 1).trim()).find(|l| !start.contains(l) && goes(l)).map(str::to_owned)
}

/// What the AI answers to a question of yes or no: the line of the screen that decides it, and "sim", "não" or "falta".
#[derive(Debug, Clone, Default)]
pub struct YesNo {
    pub line: String,
    pub answer: String,
}

/// "Próxima turma em agosto" does not answer "tem vaga?". The answer with the yes or the no in front and the line that decides
/// it, the same answer when it already has it, or None when the screen does not say. `think` is asked about the screen it gets,
/// and gives back None when the AI did not answer: then the answer stays as it was.
pub fn settle(request: &str, says: &str, screen: &str, think: &dyn Fn(&str) -> Option<YesNo>) -> Option<String> {
    settle_by(request, says, screen, &|s| decided(says, s, think))
}

/// The same, with who decides about the screen it gets.
pub(crate) fn settle_by(request: &str, says: &str, screen: &str, decide: &dyn Fn(&str) -> Option<String>) -> Option<String> {
    let ready = |s: &str| !closed(request) || rx!(r"^(?:sim|nao|yes|no|ainda nao|nenhum\w*)\b").hit(plain(says).trim()) && !foreign(request, says, s);
    let decided = |s: &str| if ready(s) { Some(says.to_owned()) } else { decide(s) };
    let got = decided(screen);
    if got.is_some() || !closed(request) {
        return got;
    }
    // It had already found the line that speaks of this, and then looked at another one: asked again with only that line.
    let own = says.trim().trim_end_matches(|c: char| c == '.' || c.is_whitespace());
    let has = |l: &&str| !l.starts_with("Janela: ") && plain(l).contains(&plain(own));
    let line = screen.split('\n').find(has).filter(|_| units(own) > 5)?;
    let title = screen.split('\n').next().unwrap_or("");
    decided(&format!("{title}\n{}", line.trim()))
}

fn decided(says: &str, screen: &str, think: &dyn Fn(&str) -> Option<YesNo>) -> Option<String> {
    let Some(r) = think(screen) else { return Some(says.to_owned()) };
    let answer = plain(&r.answer).trim().to_owned();
    let line = rx!(r"^(?:\d+ )?(?:texto|item|botão|menu|opção|link) ").swap(r.line.trim(), "").trim().to_owned();
    if units(&line) < 2 {
        return None;
    }
    // Copied with a wrong letter, the line of the screen is what counts.
    let line = if plain(screen).contains(&plain(&line)) { line } else { sequel::real(&line, screen)? };
    if answer.starts_with("sim") {
        Some(format!("Sim. {line}."))
    } else if answer.starts_with("nao") {
        Some(format!("Não. {line}."))
    } else {
        None
    }
}
