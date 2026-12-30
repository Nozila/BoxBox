//! Which of the things on the screen the request speaks of, by its words, by the same verb said in another way, and by what usually
//! keeps it. In any doubt it says None. `Compass` of the C#.
use crate::aim::{aim, nouns, pick};
use crate::checks::{asked, asks, opposes, root, ruins, single, then, widens};
use crate::keen::twin;
use crate::landed::wanted;
use crate::lang::t;
use crate::rather::{kindred, Past};
use crate::rx::{group, rx, Rx};
use crate::talk::prefix;
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::patterns::RISKY;
use boxbox_guarda::text::{plain, short, units, words};
use std::collections::HashSet;
use std::sync::LazyLock;

/// Things that a program keeps in the same place, whatever each one calls it.
const KEPT: [&str; 21] = [
    "escur|clar[oa]s?$|tema|cor$|cores$|aparenc|brilho|theme|dark|colou?r|appearance",
    "som$|sons$|volume|audio|barulh|sound",
    "letras?$|fontes?$|font",
    "vagas?$|garage|estacionam|parking",
    "senhas?$|seguranc|privacid|password|security|privacy",
    "fotos?$|imagem$|imagens$|galeria|photo|picture",
    "faturas?$|boletos?$|cobranc|invoice|bill",
    "remedi|medicament|comprimid|medicine",
    "luz$|luzes$|lampad|iluminac|light",
    "internet|wifi$|rede$|redes$|conexao|network",
    "lixeira|lixo|trash",
    "idioma|lingua$|linguas$|portugues|ingles|language",
    "viagem|viagens|viaj|ferias|ausen|travel|vacation|away",
    "avisos?$|notificac|alertas?$|notification",
    "atendente|humano|pessoa|agent$",
    "frio$|gelo$|gelad|quente|calor|temperatura",
    "comida|cardapio|jantar|almoco|pratos?$|refeic|meal",
    "despert|acord|alarme|soneca|alarm",
    "tecla|keyboard",
    "consulta|medic[oa]s?$|doutor|dentista|doctor",
    "aniversari|contatos?$|birthday",
];
static KEEPS: LazyLock<Vec<Rx>> = LazyLock::new(|| KEPT.iter().map(|k| Rx::new(&format!("^(?:{k})"))).collect());
static HARMS: LazyLock<Rx> = LazyLock::new(|| Rx::new(RISKY));

/// What finishes, keeps or answers, and what only holds other things: these are never a wrong turn because of their name.
fn stays(p: &str) -> bool {
    rx!(r"^(?:salvar|guardar|gravar|ok|sim|nao|confirm\w*|aplicar|conclu\w*|enviar|mandar|pronto|continuar|avancar|proxim[oa]|entendi|voltar|cancelar|fechar|sair|desfazer|usar|save|yes|no|confirm|apply|done|send|continue|next|back|cancel|close|undo)\b|^(?:(?:mais|outras)(?: opcoes| acoes)?|opcoes|menu|configurac\w+|ajustes|preferencias|editar|exibir|ver|ferramentas|arquivo|avancad\w+|geral|inicio|(?:nenhum[a]?|outr[oa]s?) .*|options|settings|preferences|edit|view|tools|file|more|other)$").hit(p)
}

fn same(a: &str, b: &str) -> bool {
    let (x, y) = (root(a), root(b));
    twin(a, b) || units(&x) > 3 && x == y
}

/// How many words of a name the request says. `near`: only by what they have to do with each other.
pub fn says(request: &str, name: &str, title: &str, near: bool) -> usize {
    let (want, head) = (wanted(request), words(title));
    let mut ask = nouns(&want);
    if rx!(r"\bmais uma?\b").hit(&plain(request)) {
        ask.push("1".to_owned());
    }
    ask.extend(rx!(r"\b\d+\b").all(&want).iter().map(|d| group(d, 0).to_owned()));
    let all: HashSet<String> = words(name).into_iter().collect();
    let told = |w: &&String| {
        let digit = rx!(r"^\d+$").hit(w);
        if !digit && units(w) < 3 || head.iter().any(|h| twin(h, w)) {
            return false;
        }
        ask.iter().any(|a| if digit { a == *w } else if near { KEEPS.iter().any(|k| k.hit(a) && k.hit(w)) } else { same(a, w) })
    };
    all.iter().filter(told).count()
}

fn size(name: &str, title: &str) -> usize {
    let head = words(title);
    nouns(name).iter().filter(|w| !head.iter().any(|h| twin(h, w))).count()
}

fn first(p: &str) -> &str {
    rx!("^[a-z]+").caps(p).map_or("", |m| group(&m, 0))
}

/// Is it the verb of the request, said in another way?
fn verb(request: &str, first: &str) -> bool {
    kindred(request, &[first.to_owned()]).is_some()
}

fn opens(x: &Spot) -> bool {
    matches!(x.kind.as_str(), "botão" | "menu" | "item" | "link" | "aba") && x.mark.is_none()
}

/// The only thing here that the request speaks of more than any other, not pressed yet. No thing that destroys, that pays, or that
/// does the contrary of what was asked.
pub fn to(request: &str, seen: &Sight, past: Past) -> Option<String> {
    if seen.shut.is_some() || asks(request) {
        return None;
    }
    let names: Vec<&str> = seen.spots.iter().map(|x| x.name.as_str()).collect();
    for near in [false, true] {
        let (mut one, mut most, mut tie) = (None, 0, false);
        for x in seen.spots.iter().filter(|x| !x.off && !x.name.is_empty() && units(&x.name) <= 70 && opens(x)) {
            let n = says(request, &x.name, &seen.title, near);
            let p = plain(&x.name).trim().to_owned();
            if n == 0 || stays(&p) || HARMS.hit(&p) || opposes(request, &x.name).is_some() || ruins(request, &x.name).is_some() || widens(request, &x.name, &names).is_some() {
                continue;
            }
            if x.kind != "item" {
                let v = first(&p);
                // "Ocultar coluna" has the thing and does something else with it.
                let other = units(v) > 3 && rx!("[aei]r$").hit(v) && says(request, v, "", false) == 0 && !verb(request, v);
                if n * 2 < size(&x.name, &seen.title) || other {
                    continue;
                }
            }
            if n > most {
                (most, one, tie) = (n, Some(&x.name), false);
            } else if n == most {
                tie = true;
            }
        }
        if let Some(one) = one {
            let loose = most < 2 && !single(request) && size(one, &seen.title) > 1;
            return (!tie && !past(one) && !loose).then(|| one.clone());
        }
    }
    None
}

/// "Põe a casa no modo viagem", and it pressed "Consumo" with "Modos da casa" beside it: what it chose has nothing to do with the
/// request, and one other thing does. None when what it chose may do.
pub fn better(request: &str, label: &str, seen: &Sight, past: Past) -> Option<String> {
    if seen.shut.is_some() || label.is_empty() || asks(request) {
        return None;
    }
    seen.spots.iter().find(|x| x.name == label).filter(|x| opens(x))?;
    let p = plain(label).trim().to_owned();
    let v = first(&p);
    if stays(&p) || says(request, label, &seen.title, false) > 0 || says(request, label, &seen.title, true) > 0 || !v.is_empty() && verb(request, v) {
        return None;
    }
    to(request, seen, past).filter(|one| one != label)
}

fn undoes(p: &str) -> bool {
    rx!(r"^(?:cancelar|desfazer|parar|encerrar|interromper|tirar|remover|desmarcar|fechar|excluir|cancel|undo|stop|end|remove|close)\b").hit(p)
}

/// A button that does something, with a word or the verb of the request in it: not a door, and not one that only opens what is to be
/// chosen.
pub fn acts(request: &str, pressed: &str) -> bool {
    let p = plain(pressed).trim().to_owned();
    let v = first(&p);
    let leads = rx!("^(?:abrir|ver|mostrar|exibir|escolher|selecionar|editar|trocar|mudar|alterar|corrigir|buscar|procurar|filtrar|gerenciar|configurar|escrever|criar|adicionar|open|view|show|choose|select|edit|change|search|manage|write|create|add)$");
    units(v) > 3 && rx!("[aei]r$").hit(v) && !leads.hit(v) && !undoes(&p) && (says(request, pressed, "", false) > 0 || verb(request, v))
}

/// "Gravar o capítulo" was pressed, it is gone, and "Cancelar gravação" came in its place: the program offers to undo it, so it was
/// done. What the screen says now, or None: when something waits to be confirmed, when another button there spoke of the request as
/// much, or when a line of the first screen that nobody opened is more of what was asked.
pub fn offers(request: &str, pressed: &str, before: &Sight, seen: &Sight, start: &str, past: Past) -> Option<String> {
    if seen.shut.is_some() || asks(request) || then(request).is_some() || !acts(request, pressed) || seen.title.contains('?') {
        return None;
    }
    let mine = says(request, pressed, "", false);
    let taps = |x: &Spot| !x.name.is_empty() && matches!(x.kind.as_str(), "botão" | "menu" | "link");
    let waits = |x: &Spot| {
        let p = plain(&x.name).trim().to_owned();
        x.name == pressed && taps(x)
            || matches!(x.kind.as_str(), "campo" | "opção")
            || x.kind == "texto" && (x.name.contains('?') || rx!(r"\b(?:nao|erro|falh\w+|not|error|failed)\b").hit(&p))
            || taps(x) && rx!(r"^(?:salvar|guardar|gravar|confirm\w*|aplicar|conclu\w*|enviar|mandar|ativar|sim|ok|continuar|avancar|save|apply|send|yes|continue)\b").hit(&p)
    };
    let rival = |x: &Spot| taps(x) && x.name != pressed && acts(request, &x.name) && says(request, &x.name, "", false) >= mine;
    if seen.spots.iter().any(waits) || before.spots.iter().any(rival) {
        return None;
    }
    let had = |x: &Spot| before.spots.iter().any(|y| y.name == x.name);
    let about: Vec<String> = words(pressed).into_iter().filter(|w| units(w) > 3).collect();
    let undo = |x: &Spot| {
        let p = plain(&x.name).trim().to_owned();
        if !taps(x) || had(x) || !undoes(&p) {
            return false;
        }
        let l = words(&p);
        if l.len() == 1 {
            return rx!("^(?:parar|stop)$").hit(&p) && rx!(r"^(?:tocar|iniciar|comecar|ouvir|play|start)\b").hit(&plain(pressed));
        }
        l.iter().any(|w| *w != l[0] && units(w) > 3 && about.iter().any(|a| prefix(a, 4) == prefix(w, 4)))
    };
    if !seen.spots.iter().any(undo) {
        return None;
    }
    let whole = nouns(request);
    let all = |s: &str| nouns(s).iter().filter(|w| whole.iter().any(|a| twin(a, w))).count();
    let (mut went, mut left) = (0, 0);
    for m in rx!(r"(?m)^\s*\d+ item (.+?)(?:\s*\[[^\]]*\])*\s*$").all(start) {
        let n = group(&m, 1).trim();
        let side = if past(n) { &mut went } else { &mut left };
        *side = all(n).max(*side);
    }
    if left > went || aim(request).is_some() && !pick(request, start).is_some_and(|p| past(&p)) {
        return None;
    }
    let line = seen.spots.iter().find(|x| x.kind == "texto" && !x.name.is_empty() && !had(x));
    Some(line.map_or_else(|| t("Pronto"), |x| x.name.clone()))
}

/// The page of the one thing it opened, with everything still to be done in it: "10:00, Dentista" was opened, and it says that the
/// hour was changed. What is missing, or None when something there may be the result.
pub fn walked(request: &str, past: &str, start: &str, screen: &str) -> Option<String> {
    let free = rx!(r"\b(?:toc|abr|ouv|assist|entr|vai|va|mostr|play|open|watch|listen|go)\w*\b");
    if start.is_empty() || asks(request) || asked(request) || free.hit(&plain(request)) {
        return None;
    }
    let head = rx!(r"^Janela: [^\r\n]*").caps(screen).map(|m| group(&m, 0))?;
    let title = plain(head);
    if start.contains(head) || rx!(r"\b[a-z]{2,}(?:ando|endo|indo|ad[oa]s?|id[oa]s?)\b|\?").hit(&title) {
        return None;
    }
    let last = past.trim_end().rsplit('\n').next().unwrap_or("");
    let m = rx!(r#"^\s*clicar(?: \d+)? "([^"]+)"(?!.* -> (?:falhou|não fiz|não repeti))"#).caps(last)?;
    let name = group(&m, 1);
    if rx!("[aei]r$").hit(first(plain(name).trim())) {
        return None;
    }
    let body = title.get(8..).unwrap_or("");
    let page = words(match title.rfind(" - ") {
        Some(cut) if cut > 8 => &title[8..cut],
        _ => body,
    });
    if !nouns(name).iter().any(|w| page.contains(w)) {
        return None;
    }
    let mut door = false;
    for l in screen.split('\n') {
        let Some(m) = rx!(r"^\d+ (texto|botão|menu|caixa|opção|campo|item) (.+)$").caps(l.trim()) else { continue };
        let p = plain(group(&m, 2)).trim().to_owned();
        if group(&m, 1) == "texto" {
            let done = rx!(r"\b(?!vestido|sabado|lado|estado|pedido|dado|cuidado|mercado|feriado|partida|medida|comida|bebida|entrada|chamada|cidade)[a-z]{3,}(?:ad|id)[oa]s?\b");
            if !start.contains(group(&m, 2)) && done.hit(&p) {
                return None;
            }
        } else if !rx!(r"^(?:voltar|cancelar|fechar|back|cancel|close)\b").hit(&p) {
            door = true;
        }
    }
    door.then(|| format!("“{}” só foi aberto, e nada foi mudado nele: falta fazer o pedido nesta página", short(name, 50)))
}

/// "Pagar" at the end of a request that did not speak of paying: what was asked ended before it. Why it is not pressed, or None.
pub fn costly(request: &str, label: &str) -> Option<String> {
    let pays = rx!(r"^(?:ir para o pagamento|pagar|comprar|finalizar (?:a |o )?(?:compra|pedido|pagamento)|fechar (?:a |o )?(?:compra|pedido|conta)|concluir (?:a |o )?(?:compra|pedido)|pay|buy|checkout|check out|place (?:your )?order)\b");
    let said = rx!(r"\b(?:pag[aou]\w*|pagu\w+|compr\w+|encomend\w+|assin\w+|finaliz\w+|fech\w+|conclu\w+|ped(?:e|ir|e me)|peca|pay|buy|order|purchase|checkout)\b");
    if asks(request) || !pays.hit(plain(label).trim()) || said.hit(&plain(request)) {
        return None;
    }
    Some("a pessoa não falou em pagar nem em comprar: isso não faz parte do pedido. Se o que ela pediu já aparece na tela, termine agora".to_owned())
}
