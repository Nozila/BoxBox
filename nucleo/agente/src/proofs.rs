//! Whether what is shown really proves that the request was done: the part of src/Wits.cs that compares the first screen, what
//! was done and the screen of now. Nothing here asks an AI. A screen is the text the AI reads, one thing on each line.
use crate::checks::{against, asked, clicked, closed, matched, pressed, single, whole};
use crate::clock;
use crate::rx::{escape, group, rx, Rx};
use crate::talk::{self, prefix};
use boxbox_guarda::text::{plain, units, words};
use std::collections::HashMap;

/// The name of a line of the screen, without its number, its kind and its marks.
fn body(line: &str) -> String {
    let line = rx!(r"^\d+ \S+ ").swap(line.trim(), "");
    rx!(r"(?:\s*\[[^\]]*\])+$").swap(&line, "").trim().to_owned()
}

/// What the very last step clicked, when it went through.
fn last_click(past: &str) -> Option<&str> {
    let line = past.trim().rsplit('\n').next()?;
    let m = rx!(r#"(?i)^\s*clicar(?: \d+)? "([^"]+)"(?!.* -> (?:falhou|não fiz|não repeti))"#).caps(line)?;
    Some(group(&m, 1))
}

/// Both looks are of the same window.
fn same_window(start: &str, screen: &str) -> bool {
    let title = |s: &str| s.split('\n').next().unwrap_or("").trim().to_owned();
    title(start) == title(screen)
}

/// The words of taking something away.
fn takes(plain: &str) -> bool {
    rx!(r"\b(?:tir[ae]|tirar|remov\w*|apag\w*|exclu\w*|delet\w*|elimin\w*|remove|delete|erase|clear)\b").hit(plain)
}

fn is_item(line: &str) -> bool {
    rx!(r"^\d+ item ").hit(line.trim())
}

/// What was asked to go away went away. A thing that left the screen cannot be quoted as a proof: it was in the list, the
/// button that takes it out was clicked, and in the same window, with nothing waiting for an answer, the rest of the list
/// stayed and it did not. Gives back what left, or None.
pub fn gone(request: &str, past: &str, start: Option<&str>, screen: &str) -> Option<String> {
    let start = start?;
    if !takes(&plain(request)) || !same_window(start, screen) {
        return None;
    }
    let waits = rx!(r"^\d+ botao (?:cancelar|cancel|salvar|save|confirmar|confirm|aplicar|apply|ok)\b");
    if screen.split('\n').any(|l| waits.hit(&plain(l))) || !takes(&plain(last_click(past)?)) {
        return None;
    }
    let now: Vec<String> = screen.split('\n').map(body).collect();
    let was = start.split('\n').filter(|l| is_item(l)).map(body);
    let (stay, mut left): (Vec<String>, Vec<String>) = was.partition(|b| now.contains(b));
    let came = screen.split('\n').filter(|l| is_item(l)).any(|l| !stay.contains(&body(l)));
    if left.len() != 1 || came {
        return None;
    }
    let one = left.pop()?;
    let name = words(&one);
    let rest: Vec<String> = stay.iter().flat_map(|s| words(s)).collect();
    let named = |w: &String| units(w) > 2 && !takes(w) && name.contains(w) && !rest.contains(w);
    let by_name = words(request).iter().any(named);
    let by_hour = || hour(request).is_some_and(|h| h.hit(&one) && !stay.iter().any(|s| h.hit(s)));
    (by_name || by_hour()).then(|| one.clone())
}

/// The line shows the time that the request speaks of.
pub fn same_hour(request: &str, line: &str) -> bool {
    hour(request).is_some_and(|h| h.hit(line))
}

/// The time the request speaks of, the way a clock would show it: "das 6 e meia" is 06:30, or 18:30 when nothing says which.
/// None without one.
pub(crate) fn hour(request: &str) -> Option<Rx> {
    let at = rx!(r"(?i)\bd[aeo]s?\b(?=\s+(?:\d|\p{L}+\s+(?:e\b|horas?\b|da\b)))").swap(request, "às");
    let t = clock::time(&talk::read(&at))?;
    let (h, m) = (t.hour, t.minute);
    let late = if t.exact || h > 11 { String::new() } else { format!("|{}", h + 12) };
    let sharp = if m == 0 { "|h" } else { "" };
    Some(Rx::new(&format!(r"(?<![\d:])(?:0?{h}{late})(?:[:h]{m:02}{sharp})(?![\d:])")))
}

/// A line of the screen without its number and its kind.
fn said(line: &str) -> String {
    rx!(r"^\d+ \S+ ").swap(line.trim(), "")
}

/// "Tem lugar na sessão das 9 da noite?", answered with the one of 19:00: the line of the hour that was asked is the answer.
/// None when it spoke of the right hour, or when no line or more than one has it.
pub fn elsewhen(request: &str, says: &str, screen: &str) -> Option<String> {
    let at = hour(request)?;
    if at.hit(says) || !rx!(r"\d{1,2}[:h]\d{2}").hit(says) {
        return None;
    }
    let mut lines = screen.split('\n').filter(|l| !l.starts_with("Janela: ")).map(said).filter(|l| at.hit(l));
    let one = lines.next()?;
    lines.next().is_none().then_some(one)
}

/// "Precisa ter alguém em casa?", "Sim, precisa", and the line it read says "só com assinatura de quem recebe": the yes only
/// repeats the question, so the line goes with it, for the person to see why. None when the line is not on the screen or does
/// not settle it.
pub fn backed(request: &str, says: &str, line: &str, screen: &str) -> Option<String> {
    let needs = rx!(r"\b(?:precis|necessari|obrigatori|need|must|required)");
    if !closed(request) || hour(request).is_some() || !needs.hit(&plain(request)) {
        return None;
    }
    let line = said(line);
    let line = line.trim_end_matches('.');
    let end = line.to_lowercase();
    let has = |l: &str| !l.starts_with("Janela: ") && l.trim_end().trim_end_matches('.').to_lowercase().ends_with(&end);
    if units(line) < 8 || !screen.split('\n').any(has) {
        return None;
    }
    let tells = plain(line);
    let settles = rx!(r"^\W*(?:sim|yes)\b").hit(&plain(says))
        && rx!(r"\b(?:so (?:com|mediante|para)|somente|apenas com|obrigatori\w*|necessari\w*|exige|requer|only with|required|must)\b").hit(&tells)
        && !rx!(r"\b(?:nao|sem|not|without)\b").hit(&tells);
    settles.then(|| format!("{}: {line}.", says.trim().trim_end_matches('.')))
}

/// The same word, or one that starts like it.
fn like(a: &str, b: &str) -> bool {
    a == b || units(a) > 4 && units(b) > 4 && prefix(a, 5) == prefix(b, 5)
}

/// "Alinhamento: Centro" was pressed and now it says "Alinhamento: Esquerda", or "Seu lugar: 12B, meio" became "15A, janela":
/// the same label, with a value that brings what was asked and that the old one did not have. What it says now, or None.
pub fn became(request: &str, past: &str, start: &str, screen: &str) -> Option<String> {
    let t = plain(request);
    if against(request) || rx!(r"\b(?:e|depois|and|then|nao|not)\b").hit(&t) {
        return None;
    }
    let empty = rx!(r"^(?:para|pela|pelo|esse|essa|este|esta|isso|mais|como|minha|minhas|meus|suas|seus|with|this|that|from|your)$");
    // "mesa" and "tema" are names too.
    let ask: Vec<String> = words(&t).into_iter().filter(|w| units(w) > 3 && !empty.hit(w)).collect();
    let hits = |s: &str| -> Vec<String> { words(s).into_iter().filter(|w| ask.iter().any(|a| like(a, w))).collect() };
    let row = rx!(r"^([^,:=\[\]]{2,40})(?:: | = )([^\[\]]{2,60}?)$");
    let line = rx!(r"(?m)^\s*\d+ (?:item|botão|menu|lista|link|texto) (.+?)\s*$");
    let split = |s: &str| row.caps(s).map(|m| (whole(group(&m, 1)), group(&m, 2).to_owned()));
    // Of two lines with the same name, the last one is what counts; what was pressed only counts when it is not one of them.
    let mut was: HashMap<String, String> = line.all(start).iter().filter_map(|m| split(group(m, 1))).collect();
    for (name, old) in pressed(past).into_iter().filter_map(split) {
        was.entry(name).or_insert(old);
    }
    line.all(screen).iter().map(|m| group(m, 1)).find_map(|l| {
        let (name, now) = split(l)?;
        let had = hits(was.get(&name)?);
        // "essa buzina me assusta, bota passarinho" names what was there, and not the row; "tá no meio, põe na direita" names the old
        // value too.
        let new = (!hits(&name).is_empty() || !had.is_empty()) && hits(&now).iter().any(|w| !had.iter().any(|h| like(h, w)));
        new.then(|| l.to_owned())
    })
}

/// "12 páginas" became "12 páginas, numeradas", or "Relatório.zip" came beside "Relatório", after the button with the very verb
/// of the request: a line grew, or a new one came that has an old one inside, with what the button said it would do. That line,
/// or None.
pub fn grown(request: &str, past: &str, start: &str, screen: &str) -> Option<String> {
    let top = |s: &str| rx!(r"^Janela: [^\r\n]*").caps(s).map_or_else(String::new, |m| whole(group(&m, 0)));
    if start.is_empty() || !single(request) || against(request) || top(start) != top(screen) {
        return None;
    }
    let ask: Vec<String> = words(request).into_iter().filter(|w| units(w) > 3).collect();
    let about = |l: &Vec<String>| l.iter().any(|w| units(w) > 4 && ask.iter().any(|a| like(a, w)));
    let did: Vec<String> = pressed(past).into_iter().map(words).filter(about).flatten().filter(|w| units(w) > 2).collect();
    let row = rx!(r"(?m)^\s*(?:\d+ )?(item|texto) ([^\[\]\r\n]{2,80}?)\s*$");
    let old: Vec<(&str, String)> = row.all(start).iter().map(|m| (group(m, 2).trim(), whole(group(m, 2)))).collect();
    row.all(screen).iter().find_map(|m| {
        let (item, now) = (group(m, 1) == "item", group(m, 2).trim());
        let n = whole(now);
        let grew = |(was, o): &(&str, String)| {
            let more = n.strip_prefix(o.as_str()).filter(|more| units(o) > 2 && rx!(r"^(?:[.,;:]| [-(])").hit(more));
            more.is_some_and(|more| (!item || matched(was, request) > 0) && words(more).iter().any(|w| did.iter().any(|d| like(d, w))))
        };
        (!old.iter().any(|o| o.1 == n) && old.iter().any(grew)).then(|| now.to_owned())
    })
}

/// Two or more of the things quoted as proof are buttons that are still there and that nobody pressed.
pub fn buttons(proof: &str, past: &str, screen: &str) -> bool {
    let waits = |x: &&str| {
        let name = rx!(r"^(?:\d+ )?(?:botão )?").swap(x.trim(), "");
        let name = name.trim_end_matches(['.', ' ']);
        units(name) > 1 && Rx::new(&format!(r"(?m)^\s*\d+ botão {}\s*$", escape(name))).hit(screen) && !clicked(past, name)
    };
    rx!(r"\s*[;\n]\s*").split(proof).iter().filter(|x| waits(x)).count() > 1
}

/// What was said to be on the screen, when it is one of its lines and was not there at the start.
pub fn shown(says: &str, start: Option<&str>, screen: &str) -> Option<String> {
    let s = whole(says);
    if units(&s) < 4 || start.is_some_and(|x| plain(x).contains(&s)) {
        return None;
    }
    let told = |l: &&str| {
        rx!(r"^\s*(?:\d+ )?(?:item|texto) ").hit(l) && whole(&rx!(r"^(?:\d+ )?(?:item|texto)\s+").swap(l.trim(), "")) == s
    };
    screen.split('\n').find(told).map(|l| l.trim().to_owned())
}

/// "nada." is not an answer to a question: what was read on the screen is.
pub fn hollow(says: &str) -> bool {
    rx!(r"^(?:nada|nenhum[a]?|nothing|none|n/?a|pronto|feito|done)[.!]?$").hit(&whole(says))
}

/// "põe uma legenda: tarde no lago", and a small AI writes "digitar tarde no lago no campo Legenda": what goes in the field is
/// what comes after the colon of the request.
pub fn payload(request: &str, text: &str) -> String {
    let after = rx!(r"^[^:]*\p{L}\s*:\s+([^:\r\n]{2,120}?)\s*$").caps(request);
    let want = after.as_ref().map_or("", |m| group(m, 1).trim_matches([' ', '"', '“', '”']));
    let (asked, wrote) = (plain(want), whole(text));
    let order = rx!(r"^(?:digit|escrev|corrig|apag|substitu|coloc|preench|type|write|replace|clear|fix)\w*\b").hit(&wrote)
        && !rx!(r"^(?:digit|escrev|corrig|apag|substitu|coloc|preench|type|write|replace|clear|fix)").hit(&asked);
    if !want.is_empty() && order && plain(text).contains(&asked) { want.to_owned() } else { text.to_owned() }
}

/// "digitar Trovador no campo Novo nome": the field gets only what is between the verb and the place, when the request has those
/// words.
pub fn bare(request: &str, text: &str) -> String {
    let order = rx!(r#"(?i)^\s*(?:digit(?:ar|e|a)|escrev(?:er|a|e)|preench(?:er|a|e)|colo(?:car|ca|que)|type|write|enter)\s+(?:o (?:nome|texto|valor) |a (?:palavra|frase) |com |the (?:name|text) )?["“'‘]?(.{1,120}?)["”'’]?\s+(?:n[oa]|em|in|into)\s+(?:o |a |the )?(?:campo|caixa|barra|field|box)\b"#);
    let Some(m) = order.caps(text) else { return text.to_owned() };
    let (want, ask) = (group(&m, 1).trim(), plain(request));
    // Not `hit`: a name may have an emoji, and `seen` would change it on one side only.
    let there = || Rx::new(&format!(r"(?<!\w){}(?!\w)", escape(&plain(want)))).caps(&ask).is_some();
    let place = rx!(r"\b(?:digit|escrev|type|write)\w* .*\b(?:campo|caixa|barra|field|box)\b.*\b(?:n[oa]|in)\b");
    if !want.is_empty() && there() && !place.hit(&ask) { want.to_owned() } else { text.to_owned() }
}

/// A name that was typed in a form is now the name of what is on the screen: the form closed and the window took it. Gives
/// back the line, or None.
pub fn named(request: &str, past: &str, start: Option<&str>, screen: &str) -> Option<String> {
    let (start, ask) = (start?, format!(" {} ", plain(request)));
    if !rx!(r"\b(?:renome\w*|rename|cham\w*|cri[ae]\w*|create|nome|name|titulo|title|call)\b").hit(&ask) {
        return None;
    }
    let step = rx!(r"(?i)^\s*escrever[^|]*\| (.{2,60}?)(?: (?:->|=>) .*)?$");
    let typed = past.trim().rsplit('\n').enumerate().find_map(|(ago, l)| {
        let m = step.caps(l).filter(|_| !rx!(r"-> (?:falhou|não fiz|não repeti)").hit(l))?;
        Some((ago, whole(group(&m, 1))))
    });
    let (ago, text) = typed?;
    let form = rx!(r"^\d+ (?:campo .*= |botão (?:Cancelar|Cancel|Salvar|Save)\b)");
    // Nothing was done after it was typed, or the form is still there.
    if text.is_empty() || ago == 0 || !ask.contains(&text) || screen.split('\n').any(|l| form.hit(l.trim())) {
        return None;
    }
    let tells = Rx::new(&format!(r"(?<![\p{{L}}\d]){}(?![\p{{L}}\d])", escape(&text)));
    let title = |s: &str| s.split('\n').next().unwrap_or("").trim().to_owned();
    let now = title(screen);
    (tells.hit(&plain(&now)) && !tells.hit(&plain(&title(start)))).then_some(now)
}

/// "2 botão Volume 35" is "Volume" and "35".
fn told(line: &str) -> Option<(&str, &str)> {
    let m = rx!(r"^\d+ botão (\p{L}[\p{L} ]*?)[ :,]+(.*\d.*)$").caps(line.trim())?;
    Some((group(&m, 1), group(&m, 2).trim()))
}

/// The button that told how it was tells now what the person asked for: "Velocidade 1x" became "Velocidade 1,5x" after 1,5x
/// was chosen. Gives it back, or None.
pub fn turned(request: &str, past: &str, start: Option<&str>, screen: &str) -> Option<String> {
    let start = start.filter(|s| same_window(s, screen))?;
    let chose = whole(last_click(past)?);
    let number = rx!(r"\d+(?:[.,]\d+)?").caps(&chose).map(|m| group(&m, 0).to_owned())?;
    let said = Rx::new(&format!(r"[^\d.,]{}(?![\d]|[.,]\d)", escape(&number)));
    if !said.hit(&format!(" {} ", plain(request))) {
        return None;
    }
    let was: Vec<(&str, &str)> = start.split('\n').filter_map(told).collect();
    let now = screen.split('\n').find(|l| {
        told(l).is_some_and(|(head, value)| whole(value) == chose && was.iter().any(|(h, v)| *h == head && *v != value))
    });
    now.map(body)
}

/// "Ao iniciar, nova guia" is a setting that opens a list: when neither its name nor its value is in the request, being there
/// proves nothing. Tells so, or None.
pub fn beside(request: &str, proof: &str, screen: &str) -> Option<String> {
    if asked(request) || !single(request) || against(request) {
        return None;
    }
    let said = plain(proof);
    let rows = rx!(r"(?m)^\s*\d+ item ([^,:\[\]\r\n]{2,34}), ([^,\[\]\r\n]{2,30}?)\s*$").all(screen);
    let other = rows.iter().find(|m| {
        let row = plain(&format!("{}, {}", group(m, 1), group(m, 2)));
        said.contains(&row) && !words(&row).iter().any(|w| units(w) > 2 && matched(w, request) > 0)
    })?;
    let (name, value) = (group(other, 1).trim(), group(other, 2).trim());
    Some(format!("“{name}” ainda está em “{value}”: isso não mostra que o pedido foi feito"))
}

/// Getting near is not doing. What a small AI most often takes for the result: the title of the window it opened, the line it
/// has just picked, a name that was already in the list, or a window still waiting for its last button. Tells what is
/// missing, or None. `start` is the first screen of all.
pub fn idle(request: &str, past: &str, proof: &str, screen: &str, start: Option<&str>) -> Option<String> {
    let bare = rx!(r"^(?:Janela:\s*)?(?:\d+ )?(?:(?:item|texto|menu|botão|aba|link|opção) )?").swap(proof.trim(), "");
    let bare = rx!(r"\s*\[[^\]]*\]\s*$").swap(&bare, "").trim().to_owned();
    if whole(&bare).is_empty() {
        return None;
    }
    let lines: Vec<&str> = screen.split('\n').collect();
    let opens = rx!(r"\b(?:abr|entr|mostr|selecion|escolh|toc|vai|va|open|go|show|select|play)\w*\b").hit(&plain(request));
    if !opens {
        if let Some(why) = near(request, past, &bare, &lines, start) {
            return Some(why);
        }
    }
    if let Some(why) = beside(request, proof, screen) {
        return Some(why);
    }
    let keeps = rx!(r"^(?:ok|salvar|save|exportar|export|converter|convert|criar|create|conectar|connect|confirmar|confirm|concluir|done|aplicar|apply|renomear|rename|instalar|install)$");
    let (mut keep, mut way) = (None, false);
    for l in &lines {
        let Some(m) = rx!(r"^\d+ botão (.+)$").caps(l.trim()) else { continue };
        let name = group(&m, 1).trim();
        let b = whole(name);
        if name.contains('[') {
            continue;
        }
        if b == "cancelar" || b == "cancel" {
            way = true;
        } else if keeps.hit(&b) {
            keep = Some(name);
        }
    }
    if let Some(keep) = keep.filter(|k| way && !clicked(past, k)) {
        return Some(format!("a janela ainda espera: falta apertar “{keep}”"));
    }
    let last = held(request, past, &lines, way)?;
    Some(format!("a escolha foi feita, mas ainda não vale: falta apertar “{last}”"))
}

/// The part of [`idle`] for what was only opened, picked, or in the list all along.
fn near(request: &str, past: &str, bare: &str, lines: &[&str], start: Option<&str>) -> Option<String> {
    let (name, title) = (whole(bare), lines[0]);
    let (mut item, mut text, mut act) = (false, false, false);
    for l in &lines[1..] {
        let Some(m) = rx!(r"^\d+ (\S+) (.+?)(?: \[[^\]]*\])*$").caps(l.trim()) else { continue };
        if whole(group(&m, 2)) == name {
            match group(&m, 1) {
                "item" => item = true,
                "texto" => text = true,
                _ => act = true,
            }
        }
    }
    let (more, window) = (text || act, title.starts_with("Janela: "));
    let titled = window && plain(title).contains(&name);
    let chosen = clicked(past, bare);
    if !act && chosen && (item || titled) {
        return Some(format!("“{bare}” só foi aberto ou escolhido: falta fazer o pedido com ele"));
    }
    if !more && !item && titled {
        return Some(format!("“{bare}” é só o nome da janela que abriu: falta fazer o pedido nela"));
    }
    // It was not there before the click, and the window is the same: that is what the click did.
    let click = rx!(r"^\s*(?:clicar|duplo) (?!.*-> (?:falhou|não fiz|não repeti))");
    let born = window
        && start.is_some_and(|s| same_window(s, title) && !plain(s).contains(&name))
        && past.trim_end().rsplit('\n').next().is_some_and(|l| click.hit(l));
    if !item || more || born {
        return None;
    }
    if chosen {
        return Some(format!("“{bare}” só foi escolhido: falta fazer o pedido com ele"));
    }
    let makes = rx!(r"\b(?:cri|adicion|acrescent|inclu|bot|poe|ponha|coloc|renome|salv|nov|baix|copi|col|duplic|mov|anot|marc|agend|create|add|put|rename|save|new|download|copy|paste|move)\w*\b");
    (!makes.hit(&plain(request))).then(|| format!("“{bare}” está na lista, e isso não mostra que o pedido foi feito"))
}

/// The last thing it did was to change something in this window, and the button that makes it count is still there: one that
/// confirms, or one that says what was asked ("Silenciar", when the request is to silence). `way`: there is a "Cancelar".
/// The `Pending` of the C# that is only used by [`idle`]; the other one is in [`crate::checks::pending`].
pub fn held(request: &str, past: &str, lines: &[&str], way: bool) -> Option<String> {
    let ask = plain(request);
    if rx!(r"\b(?:nao|sem|not|without|dont|don't) (?:salv|aplic|confirm|grav|sav|apply|envi|mand|send)\w*").hit(&ask) {
        return None;
    }
    let step = rx!(r#"(?i)^\s*(?:clicar|duplo|escrever)(?: \d+)? "([^"]+)"(?!.* -> (?:falhou|não fiz|não repeti))"#);
    let did = past.trim().rsplit('\n').find_map(|l| step.caps(l).map(|m| whole(group(&m, 1))))?;
    let edits = |l: &&str| {
        let row = rx!(r"^\d+ (\S+) (.+?)(?: = .*)?(?: \[([^\]]*)\])*$").caps(l.trim());
        row.is_some_and(|m| matches!(group(&m, 1), "campo" | "opção" | "caixa") && whole(group(&m, 2)) == did)
    };
    if !lines.iter().any(edits) {
        return None;
    }
    let mut sure = None;
    for l in lines {
        let Some(m) = rx!(r"^\d+ botão ([^\[\]]+)$").caps(l.trim()) else { continue };
        let name = group(&m, 1).trim();
        let b = whole(name);
        if rx!(r"^(?:nao|not|don.?t|cancel)").hit(&b) {
            continue;
        }
        if way && b.split(' ').count() <= 3 && says(b.split(' ').next().unwrap_or(""), request) {
            return Some(name.to_owned());
        }
        let firm = rx!(r"^(?:ok|salvar|save|aplicar|apply|confirmar|confirm|concluir|done|definir|set|gravar)\b(?! como| as)").hit(&b)
            || matches!(b.as_str(), "enviar" | "send") && rx!(r"\b(?:envi|mand|respond|send|reply)\w*\b").hit(&ask);
        if firm && (sure.is_none() || rx!(r"^(?:salvar|save|aplicar|apply)").hit(&b)) {
            sure = Some(name.to_owned());
        }
    }
    sure
}

/// "silencia" and "Silenciar", "renomeia" and "Renomear": the same thing to do.
fn says(button: &str, request: &str) -> bool {
    let size = button.chars().count();
    let stem = prefix(button, size.saturating_sub(3).max(4));
    size > 4 && words(request).iter().any(|w| units(w) > 3 && w.starts_with(stem))
}

/// Asked for more or for less of something: showing how much there is proves nothing while nobody touched it.
pub fn unturned(request: &str, past: &str, proof: &str) -> Option<String> {
    let turns = rx!(r"\b(?:aument|diminu|abaix|reduz|increas|decreas|lower|raise|turn (?:up|down))\w*\b");
    if !turns.hit(&plain(request)) || rx!(r"\b(?:tecla|escrever|arrastar|ponto|tracar)\b").hit(past) {
        return None;
    }
    let proof = plain(proof);
    let touched = |name: &&str| {
        let name = rx!(r"\s*[,=\[].*$").swap(&plain(name), "").trim().to_owned();
        !name.is_empty() && proof.contains(&name)
    };
    let none = !pressed(past).iter().any(touched);
    none.then(|| "isso mostra como está, mas nada foi mudado ainda".to_owned())
}

/// It was asked to open something, the last click was on it, and now it is the text of the page and no longer something to
/// click. The name, or None.
pub fn opened(request: &str, past: &str, screen: &str) -> Option<String> {
    if !rx!(r"^\s*(?:abr\w*|open)\b").hit(&plain(request)) || !single(request) {
        return None;
    }
    let name = pressed(past).pop()?;
    let row = |kinds: &str| Rx::new(&format!(r"(?m)^\s*\d+ (?:{kinds}) {}\s*$", escape(name))).hit(screen);
    (units(name) > 2 && row("texto") && !row("item|menu|botão|opção|link|aba")).then(|| name.to_owned())
}

/// It quoted one line of the screen and answered with a number that is in another: the two do not speak of the same thing. A
/// quote that is not on the screen says nothing here.
pub fn astray(request: &str, says: &str, line: &str, screen: &str) -> bool {
    let line = rx!(r"^\d+ (?:item|menu|botão|opção|link|aba|campo|texto|imagem|escrito) ").swap(line.trim(), "");
    let line = line.trim();
    if units(line) < 3 || !screen.to_lowercase().contains(&line.to_lowercase()) {
        return false;
    }
    rx!(r"\d+(?:[.,:]\d+)*").all(says).iter().any(|m| {
        let number = Rx::new(&format!(r"(?<![\d]){}(?!\d)", escape(group(m, 0))));
        !number.hit(line) && !number.hit(request)
    })
}

/// A small model sometimes leaves a piece of the format at the end of the answer.
pub fn tidy(says: &str) -> String {
    rx!(r#"\\[\s\\"{}]*$"#).swap(says.trim(), "").trim().to_owned()
}

/// A small model quotes the line that proves it and then explains it in its own words. What counts are the pieces that are
/// really on the screen. None when none is.
pub fn real(proof: &str, all: &str) -> Option<String> {
    let filler = rx!(r"^(?:visive(?:l|is)|botao|botoes|texto|opcao|presente|aparece|aparecem|mostra|agora|tela|janela|item|menu|esta|com|visible|button|atual|tambem|indicando|indica|que|qual|foi|ele|ela|uma|por|para|the|and|this|now|screen|window|shows?|text)$");
    let on = plain(all);
    let there = |part: &&str| {
        let w: Vec<String> = words(part).into_iter().filter(|w| !filler.hit(w)).collect();
        w.iter().any(|w| on.contains(w)) && w.iter().all(|w| units(w) < 3 || on.contains(w))
    };
    let parts = rx!(r"[;\n]+|(?<=\p{L}{3})\.\s+|,\s+(?:indicando|mostrando|o que|e )").split(proof);
    let l: Vec<&str> = parts.into_iter().filter(there).map(str::trim).collect();
    (!l.is_empty()).then(|| l.join("; "))
}

/// Repeating the request is not telling the result.
pub fn echo(says: &str, request: &str) -> bool {
    let s = rx!(r"^\s*(?:o\s+)?(?:pedido|request)\s*(?:e|is)?\s*:?\s*").swap(&plain(says), "");
    let s = s.trim_matches([' ', '.', '!', '"']);
    !s.is_empty() && plain(request).contains(s) && s.split(' ').count() > 3
}

/// "Pronto, desenhei", "Coloquei o chapéu": told as finished.
pub fn over(said: &str) -> bool {
    rx!(r" (?:pronto|feito|terminei|concluido|[a-z]{2,}ei|abri|escrevi) ").hit(&format!(" {} ", words(said).join(" ")))
}
