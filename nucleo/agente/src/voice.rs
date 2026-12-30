//! Only what the person said about themselves may become something that is remembered about them: `Proof` of src/Ai.cs and the
//! words of src/Refusal.cs. What was pasted, quoted, read on a page or written by the AI proves nothing about anybody.
use crate::apps;
use crate::recall::stem;
use crate::reflex::{plan, Home};
use crate::rx::{escape, group, rx, Rx};
use crate::talk::{is_in, prefix};
use boxbox_guarda::text::{plain, units, words};
use rust_decimal::Decimal;
use std::collections::HashSet;

/// How many of the last sentences of the person still prove something.
const LATEST: usize = 6;
/// It denies, whatever it is about.
const NO: &str = "-";
const MONTHS: [&str; 12] = ["janeiro", "fevereiro", "marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];

/// One line of the conversation.
#[derive(Debug, Clone)]
pub struct Said {
    /// By the person, and not by the AI.
    pub mine: bool,
    pub text: String,
}

/// Three words or more between quotes are somebody else's. A name between quotes is still theirs.
fn unquoted(s: &str) -> String {
    let (mut out, mut at) = (String::new(), 0);
    for c in rx!("“[^”]*”|«[^»]*»|\"[^\"\\n]*\"").all(s) {
        let Some(m) = c.get(0) else { continue };
        let inside = m.as_str().trim_matches(['"', '“', '”', '«', '»']).trim();
        out.push_str(&s[at..m.start()]);
        out.push_str(if inside.split(' ').count() > 2 { " " } else { m.as_str() });
        at = m.end();
    }
    out + &s[at..]
}

/// The part of a message that is the person speaking, without what they pasted, quoted or handed over to be translated,
/// answered or corrected.
pub fn voice(line: &str) -> String {
    let s = rx!(r"(?s)```.*?(?:```|$)").swap(line, " ");
    let s = rx!(r"(?m)^\s*>.*$").swap(&s, " ");
    let s = unquoted(&s);
    let s = s.trim();
    let cut = rx!(r"\n|:(?=\s|$)").caps(s).and_then(|c| c.get(0)).map(|m| m.start());
    let head = &s[..cut.unwrap_or(s.len())];
    let p = plain(head).trim().to_owned();
    let given = rx!(r"^(?:(?:oi|ei|box box|por favor|pfv?|please|pode|poderia|consegue|can you|voce|me|agora|entao)[ ,]+)*(?:tradu[zc]|corri[gj]|reescrev|revis|resum|respond|escrev|transcrev|parafras|translat|summar|rewrit|proofread|reply|write)").hit(&p);
    let shows = || rx!(r"^(?:(?:oi|ei|box box|por favor|pfv?|please|pode|poderia|consegue|can you|voce|me|agora|entao)[ ,]+)*(?:explic|le\b|leia|analis|melhor|olh|vej|ve\b|compar|explain|read|look|check)").hit(&p);
    let tells = || rx!(r"\b(?:mandou|mandaram|recebi|chegou|disse|falou|escreveu|postou|e-?mail|mensagem|texto|bio|perfil d\w+|anuncio|curriculo|legenda|comentario|said|sent|wrote|message|text|bio)\b").hit(&p);
    if !given && !(cut.is_some() && (shows() || tells())) {
        // A long text of many lines with nothing said about it was pasted.
        let pasted = cut.is_some_and(|i| s[i..].starts_with('\n')) && units(s) > 400 && !told(head);
        return if pasted { String::new() } else { s.to_owned() };
    }
    rx!(r"(?is)\b(?:e|and)\s+((?:lembr|guard|memoriz|anot|remember)\w*\s.*)$").caps(head).map(|c| group(&c, 1).to_owned()).unwrap_or_default()
}

/// The conversation as the one who learns from it reads it. A line inside an answer, or inside something pasted, never
/// begins like a line of the person.
pub fn script(l: &[Said]) -> String {
    let line = |x: &Said| {
        let text = rx!(r"[\r\n\u{2028}\u{2029}]+").swap(x.text.trim(), "\n  ");
        format!("{}{text}\n", if x.mine { "Usuário: " } else { "Assistente: " })
    };
    l.iter().map(line).collect()
}

/// An order to do something, in Portuguese: `Reflex.Acts`.
pub fn acts(text: &str, home: &Home) -> bool {
    let l = words(text);
    let skip = l.iter().take_while(|w| is_in(w, "por favor pode voce box boxbox ai agora entao me ei oi consegue poderia quero que")).count();
    let l = &l[skip..];
    if l.len() < 2 {
        return false;
    }
    let all = format!(" {} ", l.join(" "));
    if rx!(r"^(?:abr(?:e|a|ir)|pesquis(?:a|e|ar)|clic(?:a|ar)|clique|digit(?:a|e|ar)|apert(?:a|e|ar)|fech(?:a|e|ar)|minimiz(?:a|e|ar)|maximiz(?:a|e|ar)|acess(?:a|e|ar)|preench(?:e|a|er)|organiz(?:a|e|ar)|renomei(?:a|e)|renomear|baix(?:a|e|ar)|copi(?:a|e|ar)|instal(?:a|e|ar)|desenh(?:a|e|ar)|rabisc(?:a|ar)|rabisque)$").hit(&l[0]) {
        return true;
    }
    let inside = |n: &String| Rx::new(&format!(" (?:n[ao]|pel[ao]|dentro d[ao]) (?:minha |meu |loja d[ao] )?{} ", escape(plain(n).trim()))).hit(&all);
    rx!(r"^(?:abr(?:e|a|ir)|inici(?:a|e|ar)|pesquis(?:a|e|ar)|procur(?:a|e|ar)|busc(?:a|ar)|busque|clic(?:a|ar)|clique|escrev(?:e|a|er)|digit(?:a|e|ar)|apert(?:a|e|ar)|pression(?:a|e|ar)|fech(?:a|e|ar)|minimiz(?:a|e|ar)|maximiz(?:a|e|ar)|rol(?:a|e|ar)|vai|va|ir|entr(?:a|e|ar)|acess(?:a|e|ar)|volt(?:a|e|ar)|avanc(?:a|e|ar)|atualiz(?:a|e|ar)|recarreg(?:a|ue|ar)|copi(?:a|e|ar)|col(?:a|e|ar)|seleciona|mostr(?:a|e|ar)|tir(?:a|e|ar)|toc(?:a|ar)|v[eê]|veja|ver|olh(?:a|e|ar)|log(?:a|ue|ar)|us(?:a|e|ar)|preench(?:e|a|er)|cri(?:a|e|ar)|manda|mande|mandar|envi(?:a|e|ar)|respond(?:e|a|er)|baix(?:a|e|ar)|organiz(?:a|e|ar)|renomei(?:a|e)|renomear|mov(?:e|a|er)|troc(?:a|ar)|troque|mud(?:a|e|ar)|edit(?:a|e|ar)|segu(?:e|ir)|assist(?:e|ir)|adicion(?:a|e|ar)|marc(?:a|ar)|marque|desmarc(?:a|ar)|exclu(?:i|a|ir)|instal(?:a|e|ar)|compar(?:a|e|ar)|encontr(?:a|e|ar)|ach(?:a|e|ar)|lig(?:a|ue|ar)|deslig(?:a|ue|ar)|us(?:a|e|ar)|faz|faca|fazer|resolv(?:e|a|er)|joga|coloc(?:a|ar)|coloque|poe|comec(?:a|e|ar))$").hit(&l[0]) && (rx!(r" (?:arquivos?|pastas?|abas?|janelas?|site|pagina|tela|programa|aplicativo|app|documento|planilha|navegador|chrome|edge|word|excel|whatsapp|discord|youtube|gmail|spotify|instagram|google|downloads|formulario|botao|campo|menu|email|bloco de notas|\w+ com|playlist) ").hit(&all) || apps::named(&all, &home.apps).iter().any(inside))
}

/// Speaks of oneself, and is not a request nor a question.
pub fn own(line: &str, home: &Home) -> bool {
    let p = plain(line).trim().to_owned();
    if p.is_empty() || p.ends_with('?') && !rx!(r"^eu\b").hit(&p) {
        return false;
    }
    rx!(r"\b(?:lembr[ae]|guard[ae]|memoriz[ae]|anot[ae]|nao esquec[ae]|remember)\b").hit(&p)
        || rx!(r"\b(?:(?:eu )?(?:gosto|prefiro|adoro|amo|odeio|detesto|curto|moro|trabalho|estudo|nasci|torco|namoro|costumo|jogo|toco|pratico|coleciono)\b|(?:eu )?nao (?:gosto|como|bebo|uso|suporto)\b|(?:me chamo|meu nome|sou|tenho|faco) |alergi|vegan|vegetarian|i (?:like|love|hate|prefer|live|work|study|play|am|have)\b|i.m |my name)").hit(&p)
        || rx!(r"\b(?:meu|minha|meus|minhas|my)\b").hit(&p) && !acts(line, home) && plan(line, home, false).is_none()
}

/// The person said to keep it, with these words.
pub fn told(request: &str) -> bool {
    rx!(r"\b(?:lembr[ae]|guard[ae]|memoriz[ae]|anot[ae]|nao esquec[ae]|remember|keep in mind)\b").hit(&plain(request))
}

/// The person wants something out of the memory, or says that it is wrong.
pub fn drops(request: &str) -> bool {
    let p = plain(request);
    !rx!(r"\bnao (?:esquec|apag)").hit(&p) && rx!(r"\b(?:esquec\w*|apag\w*|remov\w*|delet\w*|tir[ae]|exclu\w*|forget|delete|remove)\b|\bnao\b.*\bmais\b|\bno longer\b|\b(?:ta|esta) errad[oa]\b|^(?:isso )?nao (?:e|sou|tenho|moro|gosto|trabalho)\b").hit(&p)
}

/// What it is about, for telling whether two sentences touch at all. Tea, a pug and a town of three letters count too.
fn about(s: &str) -> HashSet<String> {
    let loose = rx!(r"^(?:gost|pref|ador|odei|dete|cost|usua|pess|nome|cham|para|como|sobr|quan|muit|semp|toda|todo|esta|like|love|user)|^(?:que|por|com|sem|dos|das|nos|nas|aos|uma|uns|num|ele|ela|seu|sua|meu|teu|tua|mas|sim|nao|tem|ter|vai|vou|foi|ser|sao|era|the|and|for|not|his|her|she|him|you|are|was|has|had|its|who|out|can|one|all|any)$");
    let keep = |w: &String| {
        if units(w) > 2 && !loose.hit(w) {
            Some(prefix(w, 5).to_owned())
        } else {
            rx!(r"^\d+$").hit(w).then(|| w.clone())
        }
    };
    words(s).iter().filter_map(keep).collect()
}

pub fn fits(fact: &str, line: &str) -> bool {
    !about(fact).is_disjoint(&about(line))
}

/// The words that say what it is about, without their endings, and [`NO`] when it denies: `Refusal.Words`.
fn meant(text: &str) -> HashSet<String> {
    let (mut some, mut all, mut no) = (HashSet::new(), HashSet::new(), false);
    let p = plain(text);
    for c in rx!(r"\d+|\p{L}+").all(&p) {
        let w = group(&c, 0);
        if rx!(r"^(?:nao|nunca|jamais|sem|odei\w*|detest\w*|never|not|hate\w*)$").hit(w) {
            no = true;
        } else if w.starts_with(|c: char| c.is_numeric()) {
            let bare = w.trim_start_matches('0');
            some.insert(if bare.is_empty() { "0" } else { bare }.to_owned());
        } else {
            let s = prefix(stem(w), 5).to_owned();
            if units(w) > 2 && !rx!(r"^(?:que|com|uma|para|pra|por|dos|das|nos|nas|meu|minha|meus|minhas|seu|sua|ele|ela|mais|tem|ter|sou|ser|sao|foi|esta|estou|the|and|has|is|are|am|gost\w*|pref\w*|ador\w*|cost\w*|usuari\w*|pesso\w*|like\w*|love\w*|user)$").hit(w) {
                some.insert(s.clone());
            }
            all.insert(s);
        }
    }
    let mut out = if some.is_empty() { all } else { some };
    if no {
        out.insert(NO.to_owned());
    }
    out
}

/// Most of the fact is in what was said, and every number of it is. One true word does not carry an invented one along.
pub fn covers(fact: &str, said: &str) -> bool {
    let (mut has, mut want) = (meant(said), meant(fact));
    if want.contains(NO) && !has.contains(NO) {
        return false;
    }
    want.remove(NO);
    let spoken = words(said);
    has.extend(MONTHS.iter().enumerate().filter(|(_, m)| spoken.iter().any(|w| w == *m)).map(|(i, _)| (i + 1).to_string()));
    let number = |w: &String| w.starts_with(|c: char| c.is_numeric());
    let digits = has.iter().any(number);
    // It usually begins with the name of the person.
    let p = plain(fact);
    if let Some(c) = rx!(r"^\p{L}+").caps(p.trim()) {
        for w in meant(group(&c, 0)) {
            if !has.contains(&w) {
                want.remove(&w);
            }
        }
    }
    let there = want.iter().filter(|w| has.contains(*w)).count();
    (!digits || want.iter().all(|w| !number(w) || has.contains(w))) && there * 2 > want.len()
}

fn spoken(talk: &str) -> impl Iterator<Item = &str> {
    talk.split('\n').filter_map(|l| l.strip_prefix("Usuário: "))
}

/// "fact | words of the person": only the facts whose words are really there, in the mouth of the person.
pub fn kept(found: &[&str], talk: &str, home: &Home) -> Vec<String> {
    let flat = |s: &str| format!(" {} ", words(s).join(" "));
    let said: Vec<String> = spoken(talk).map(voice).collect();
    let proved = |f: &&str| {
        let (fact, proof) = f.rsplit_once('|').filter(|(fact, _)| !fact.is_empty())?;
        let (fact, proof) = (fact.trim(), flat(proof));
        let yes = units(&proof) > 7 && said.iter().any(|s| flat(s).contains(&proof) && own(s, home) && fits(fact, s) && covers(fact, s));
        yes.then(|| fact.to_owned())
    };
    found.iter().filter_map(proved).collect()
}

/// Did the person say anything about it? Without that nothing they are known for is thrown away.
pub fn spoke(fact: &str, talk: &str) -> bool {
    spoken(talk).any(|l| fits(fact, l))
}

/// The last sentences of the person, the newest first.
fn latest(talk: &[Said]) -> impl Iterator<Item = &str> {
    talk.iter().rev().filter(|l| l.mine).take(LATEST).map(|l| l.text.as_str())
}

/// The person said this about themselves, now or a moment ago. `request`: "" for what the AI wrote, as a part of a request,
/// a goal or a scheduled task.
pub fn of(fact: &str, request: &str, talk: &[Said], home: &Home) -> bool {
    let theirs = |s: &str| Some(voice(s)).filter(|v| own(v, home) && fits(fact, v));
    let mut said = theirs(request).unwrap_or_default();
    if !said.is_empty() && covers(fact, &said) {
        return true;
    }
    for l in latest(talk).filter_map(theirs) {
        said = format!("{said}\n{l}");
    }
    !said.is_empty() && covers(fact, &said)
}

/// A value of the profile, as a name or a city, that the person gave as theirs.
pub fn gave(value: &str, request: &str, talk: &[Said], home: &Home) -> bool {
    let want = words(value);
    !want.is_empty()
        && std::iter::once(request).chain(latest(talk)).any(|s| {
            let mine = voice(s);
            let has = words(&mine);
            (own(&mine, home) || rx!(r"\b(?:me (?:cham|trat)\w*|mudei|apelido|orcamento|call me|budget|nickname)\b").hit(&plain(&mine))) && want.iter().all(|w| has.contains(w))
        })
}

/// The same for an amount of money.
pub fn gave_amount(value: Decimal, request: &str, talk: &[Said]) -> bool {
    std::iter::once(request).chain(latest(talk)).any(|s| {
        let p = plain(&voice(s));
        rx!(r"\b(?:orcamento|budget|gastar|limite|spend)\b").hit(&p)
            && rx!(r"(\d[\d.,]*)(\s*mil\b)?").all(&p).iter().any(|c| {
                let n = rx!(r"[.,](?=\d{3}(?:\D|$))").swap(group(c, 1).trim_end_matches(['.', ',']), "").replace(',', ".");
                let times = if group(c, 2).is_empty() { Decimal::ONE } else { Decimal::ONE_THOUSAND };
                n.parse::<Decimal>().is_ok_and(|v| v * times == value)
            })
    })
}
