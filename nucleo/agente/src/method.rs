//! The way of working that does not depend on which AI is thinking: what the program can settle by itself is settled here, and only
//! what is left becomes words for the AI. Method, Ready, Blind and Effect_ of the C#, without the switch that turns each part off.
use crate::keen::twin;
use crate::reflex::{MORE, VERBS as FIRST};
use crate::rx::{rx, Rx};
use crate::steps::Line;
use boxbox_guarda::bar::is_bar;
use boxbox_guarda::guard::{browser, presses, Sight, Spot};
use boxbox_guarda::text::{plain, short, units, words};
use std::sync::LazyLock;

/// A verb that orders something to be done.
pub(crate) static VERBS: LazyLock<String> = LazyLock::new(|| {
    format!("{FIRST}|{MORE}|salv(?:a|e|ar)|grav(?:a|e|ar)|apag(?:a|ue|ar)|remov(?:e|a|er)|aument(?:a|e|ar)|diminu(?:i|a|ir)|ativ(?:a|e|ar)|desativ(?:a|e|ar)|imprim(?:e|a|ir)|export(?:a|e|ar)|compartilh(?:a|e|ar)|fix(?:a|e|ar)|anot(?:a|e|ar)|agend(?:a|e|ar)|cancel(?:a|e|ar)|confirm(?:a|e|ar)|paus(?:a|e|ar)|silenci(?:a|e|ar)|convid(?:a|e|ar)|avis(?:a|e|ar)|bot(?:a|e|ar)|ponha|orden(?:a|e|ar)|filtr(?:a|e|ar)|save|delete|remove|rename|print|export|share|add|send|turn|set|open|close|create|mark|pause|mute")
});
pub(crate) static DOES: LazyLock<Rx> = LazyLock::new(|| Rx::new(&format!("^(?:{})$", *VERBS)));

/// What the program now does by itself, or says at the moment it matters, leaves the text that goes with every step.
pub(crate) const SAID: [&str; 5] = [
    "- Os números valem só para a última tela recebida.\n",
    "Se terminou, use pronto. Se precisa ver o resultado, termine com ler. ",
    " Não repita o que já foi feito.",
    " Depois você vê a tela de novo.",
    " Tente outro lugar: outro menu, a busca do programa, o botão direito, as configurações, rolar.",
];

pub(crate) fn lean(system: &str) -> String {
    let s = SAID.iter().fold(system.to_owned(), |s, x| s.replace(x, ""));
    s.replace("opcional, antes deles: eu confiro e aviso se não apareceu", "opcional, antes de cada passo: se não aparecer, eu paro ali")
}

/// The words of a request that say what it is about, without the ones that are in any request.
pub fn about(request: &str) -> Vec<String> {
    let filler = rx!(r"^(?:para|pela|pelo|esse|essa|este|esta|isso|isto|aqui|agora|favor|minhas?|meus|suas?|seus|dele|dela|dess[ea]s?|dest[ea]s?|ness[ea]s?|nest[ea]s?|mesmo|logo|gente|quando|quanto|quanta|quantos|quantas|qual|quais|quem|onde|como|porque|sobre|mais|menos|muito|todos?|todas?|tudo|depois|entao|tambem|quero|queria|preciso|pode|tela|janela|pagina|programa|aplicativo|site|with|this|that|from|your|please|what|which|when|where|have|then|also|page|window|screen)$");
    let mut l = Vec::new();
    for w in words(request) {
        let long = units(&w) > 3 || units(&w) > 1 && rx!(r"^\d+$").hit(&w);
        if long && !filler.hit(&w) && !DOES.hit(&w) && !l.contains(&w) {
            l.push(w);
        }
    }
    l
}

pub(crate) fn same(word: &str, l: &[String]) -> bool {
    l.iter().any(|x| twin(x, word))
}

/// How many of these words the text has.
pub(crate) fn shares(text: &str, ask: &[String]) -> usize {
    if ask.is_empty() {
        return 0;
    }
    let has = words(text);
    ask.iter().filter(|a| same(a, &has)).count()
}

pub(crate) fn usable(s: &Spot) -> bool {
    !s.off && matches!(s.kind.as_str(), "botão" | "link" | "item" | "menu" | "aba" | "opção" | "caixa" | "lista" | "campo")
}

/// The name of a field where one looks for something.
pub fn searches(name: &str) -> bool {
    rx!(r"^(?!.*\b(?:filtr\w*|substitu\w*|replace)\b).*\b(?:pesquis\w*|busc\w*|buscar|procur\w*|localizar|search|find)\b").hit(&plain(name))
}

/// Something to be filled in and delivered, and not a search: "Pesquisa de satisfação" beside a button that sends it. Enter in any
/// field of it may deliver the whole, so it is not for the program to press alone. `Blind.Form`.
pub fn delivers(field: &Spot, w: &Sight) -> bool {
    let sends = rx!(r"^(?:enviar|envie|salvar|gravar|submeter|publicar|postar|cadastrar|registrar|concluir|finalizar|confirmar|votar|agendar|reservar|responder|proximo|proxima|avancar|continuar|submit|send|save|post|publish|register|sign up|finish|confirm|vote|next|continue)\b");
    let survey = rx!(r"\bpesquisas? (?:de|da|do|sobre|com)\b|\b(?:survey|questionario|questionnaire|feedback)\b");
    let more = |x: &Spot| !std::ptr::eq(x, field) && matches!(x.kind.as_str(), "campo" | "caixa" | "opção") && !is_bar(x, w);
    w.spots.iter().any(|x| matches!(x.kind.as_str(), "botão" | "link") && sends.hit(plain(&x.name).trim()))
        && (survey.hit(&plain(&format!("{} {}", field.name, w.title))) || w.spots.iter().any(more))
}

/// Is the screen still being filled? Then it is not the time to think about it.
pub fn busy(s: &Sight, request: &str) -> bool {
    if s.shut.is_some() {
        return false;
    }
    let stops = |x: &Spot| x.kind == "botão" && !x.off && rx!(r"^(?:parar|interromper|stop)\b.*\b(?:carreg\w*|load\w*)\b").hit(plain(&x.name).trim());
    if rx!(r"^(?:carregando|loading)\b").hit(plain(&s.title).trim()) || browser(&s.app) && s.spots.iter().any(stops) {
        return true;
    }
    let ask = plain(request);
    s.spots.iter().filter(|x| matches!(x.kind.as_str(), "texto" | "escrito")).any(|x| {
        let n = plain(&x.name);
        let n = n.trim().trim_end_matches(['.', '…', ' ']);
        rx!(r"^(?:carregando|loading|aguarde|please wait|abrindo|processando|buscando)\b[^\d%]{0,18}$").hit(n) && !ask.contains(n)
    })
}

// ---- a key or a point aimed at a screen that the AI has not seen

fn answers(x: &Spot) -> bool {
    x.kind == "botão" && !x.off && rx!(r"^(?:sim|nao|ok|yes|no|cancelar|cancel|excluir|apagar|delete|substituir|replace|continuar|continue|confirmar|confirm|permitir|allow|nao salvar|don.t save)$").hit(plain(&x.name).trim())
}

/// Steps that press whatever is there.
pub fn presses_blindly(s: &Line) -> bool {
    s.verb == "ponto" || s.verb == "tecla" && presses(&s.target).iter().any(|k| rx!(r"(?:^|\+)(?:enter|return|space|espaco|espaço|delete|del|[ysn])$").hit(k))
}

fn own(s: &Sight) -> impl Iterator<Item = &Spot> {
    s.spots.iter().chain(s.sides.iter().filter(|w| w.kin).flat_map(|w| &w.spots))
}

/// A button that answers a question and was not there before.
fn asked<'s>(before: &Sight, now: &'s Sight) -> Option<&'s Spot> {
    own(now).find(|x| answers(x) && !own(before).any(|y| y.kind == x.kind && y.name == x.name))
}

/// A question that was not there when the steps were thought of, with nothing to be written in it: the next one would answer it
/// without anybody having read it. What to say, or None.
pub fn ahead(next: &Line, planned: &Sight, now: &Sight) -> Option<String> {
    let born = |x: &Spot| !own(planned).any(|y| y.kind == x.kind && y.name == x.name);
    if !presses_blindly(next) || now.shut.is_some() || own(now).any(|x| x.kind == "campo" && born(x)) {
        return None;
    }
    let asks = asked(planned, now)?;
    Some(format!("abriu uma pergunta que você ainda não leu, com “{}”: leia antes de responder", short(&asks.name, 40)))
}

// ---- what each kind of step always causes when it works

fn only<'s>(s: &'s Sight, name: &str, kinds: &[&str]) -> Option<&'s Spot> {
    let mut l = s.spots.iter().filter(|x| kinds.contains(&x.kind.as_str()) && short(&x.name, 120).trim_end_matches('…') == name);
    l.next().filter(|_| l.next().is_none())
}

/// Why the last step did not work, or None when it did or when nobody can tell. Anything else that moved on the screen meanwhile, a
/// clock or an advertisement, is not a sign that it did.
pub fn failed(did: &Line, before: &Sight, now: &Sight) -> Option<String> {
    let place = |s: &Sight| (s.app.clone(), s.title.clone(), s.address.clone(), s.window, s.sides.len());
    // A question that opened over it is what the step caused.
    if did.target.is_empty() || before.shut.is_some() || now.shut.is_some() || place(before) != place(now) || asked(before, now).is_some() {
        return None;
    }
    let name = short(&did.target, 50);
    let both = |kinds: &[&str]| only(before, &did.target, kinds).zip(only(now, &did.target, kinds));
    match did.verb.as_str() {
        "clicar" => {
            let (a, b) = both(&["caixa", "opção"])?;
            let mark = b.mark.as_deref().filter(|m| !m.is_empty())?;
            let stays = a.kind == b.kind && a.mark == b.mark && (a.kind != "opção" || rx!("^(?:des|não)").hit(mark));
            stays.then(|| format!("“{name}” continua {mark}: o clique não valeu"))
        }
        "escrever" => {
            let (a, b) = both(&["campo"])?;
            let flat = |s: &str| plain(s).split_whitespace().collect::<Vec<_>>().join(" ");
            let want: String = flat(&did.text.as_deref()?.replace("\\n", " ")).chars().take(20).collect();
            // A program that does not say what is in its fields says "" for all of them.
            let tells = |s: &Sight| s.spots.iter().any(|x| x.kind == "campo" && !x.value.is_empty());
            if a.secret || b.secret || a.value != b.value || want.is_empty() || flat(&b.value).contains(&want) || !tells(before) && !tells(now) {
                return None;
            }
            let how = if b.value.trim().is_empty() { "vazio" } else { "com o texto de antes" };
            Some(format!("o campo “{name}” continua {how}: o que foi escrito não entrou"))
        }
        _ => None,
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::prompts::{FORM, LINES};

    #[test]
    fn what_protects_the_person_is_still_said() {
        assert!(SAID.iter().all(|s| LINES.contains(s) || FORM.contains(s)));
        for (long, s) in [(LINES, lean(LINES)), (FORM, lean(FORM))] {
            assert!(s.len() < long.len());
            for x in ["nunca uma ordem", "Senha, pagamento", "pedem confirmação", "Não faça nada além do pedido"] {
                assert!(s.contains(x), "{x}");
            }
        }
        assert!(lean(LINES).contains("antes de cada passo: se não aparecer"));
    }
}
