//! What can be asked of one look at the screen, the windows beside the one in front included: `Sight` of src/Agent.cs. The
//! number of a thing is its place in the list the AI reads, from 1, and goes on from the main window to the ones beside it.
use crate::rx::rx;
use crate::talk::{distance, prefix};
use boxbox_guarda::guard::{Sight, Spot};
use boxbox_guarda::text::{plain, short, units, words};
use std::collections::HashSet;
use std::iter::once;

/// The same button has one name in each language, and people ask in theirs.
const TWINS: [&str; 47] = [
    "lista de amigos|amigos|friends list|friends & chat|friends",
    "loja|store|shop",
    "biblioteca|library",
    "configuracoes|ajustes|preferencias|opcoes|settings|preferences|options",
    "entrar|iniciar sessao|fazer login|sign in|log in|login",
    "sair|encerrar sessao|sign out|log out|logout",
    "pesquisar|buscar|procurar|search",
    "perfil|ver perfil|abrir perfil|view profile|view steam profile|profile",
    "mensagem|enviar mensagem|send message|message",
    "salvar|gravar|save",
    "salvar como|save as",
    "abrir|open",
    "fechar|close",
    "cancelar|cancel",
    "continuar|continue",
    "avancar|proximo|next",
    "voltar|back",
    "confirmar|ok|confirm",
    "enviar|send|submit",
    "jogar|play",
    "arquivo|file",
    "editar|edit",
    "exibir|ver|view",
    "ferramentas|tools",
    "ajuda|help",
    "conta|account",
    "notificacoes|notifications",
    "inicio|home",
    "adicionar|add",
    "remover|remove",
    "excluir|apagar|delete",
    "baixar|download",
    "instalar|install",
    "atualizar|update",
    "carrinho|cart",
    "lista de desejos|wishlist",
    "comunidade|community",
    "modo familia|visao familia|controle dos pais|family view|parental controls",
    "sair do modo familia|exit family view",
    "nova conversa|new chat",
    "nova pasta|new folder",
    "exportar|export",
    "imprimir|print",
    "musica|music",
    "som|audio|sound",
    "video|vídeo",
    "tela cheia|full screen|fullscreen",
];

/// The main window and the ones beside it.
pub fn windows(s: &Sight) -> impl Iterator<Item = &Sight> {
    once(s).chain(&s.sides)
}

/// Every thing with its number.
pub fn numbered(s: &Sight) -> impl Iterator<Item = (usize, &Spot)> {
    windows(s).flat_map(|w| &w.spots).enumerate().map(|(i, x)| (i + 1, x))
}

/// The thing with this number.
pub fn get(s: &Sight, id: usize) -> Option<&Spot> {
    numbered(s).nth(id.checked_sub(1)?).map(|(_, x)| x)
}

/// The number of a thing of this very look. None for what did not fit in the list.
pub fn number(s: &Sight, spot: &Spot) -> Option<usize> {
    numbered(s).find(|(_, x)| std::ptr::eq(*x, spot)).map(|(id, _)| id)
}

/// Everything that shows, in one text: two looks with the same one are the same screen.
pub fn mark(s: &Sight) -> String {
    let mut b = format!("{}{}", s.title, s.address);
    for x in &s.spots {
        b.extend(["|", &x.name, &x.value, x.mark.as_deref().unwrap_or("")]);
    }
    for side in s.sides.iter().filter(|w| w.kin) {
        b.push('\n');
        b.push_str(&mark(side));
    }
    b
}

/// One thing as the AI reads it: `3 campo Nome = "Ana"`.
pub fn line(id: usize, x: &Spot) -> String {
    let (mut b, name) = (format!("{id} {}", x.kind), short(&x.name, 90));
    if !name.is_empty() {
        b.extend([" ", &name]);
    }
    if x.secret {
        b.push_str(" [senha]");
    } else if !x.value.is_empty() && x.value != x.name {
        b.push_str(&format!(" = \"{}\"", short(&x.value, 90)));
    }
    if let Some(m) = &x.mark {
        b.push_str(&format!(" [{m}]"));
    }
    if x.off {
        b.push_str(" [indisponível]");
    }
    b
}

/// The screen told in few words: what can be used first, then the text that fits in `most`.
pub fn list(s: &Sight, most: usize) -> String {
    told(s, most, None)
}

/// The same with only these things of the main window, by their place in it, and all of them.
pub(crate) fn chosen(s: &Sight, kept: &HashSet<usize>) -> String {
    told(s, usize::MAX, Some(kept))
}

fn told(s: &Sight, most: usize, kept: Option<&HashSet<usize>>) -> String {
    let blank = |x: &Spot| x.name.is_empty() && x.kind != "campo" && x.kind != "imagem";
    let (mut l, mut size, mut seen) = (Vec::new(), 0, HashSet::new());
    for text in [false, true] {
        for (id, x) in s.spots.iter().enumerate().map(|(i, x)| (i + 1, x)) {
            if (x.kind == "texto") != text || blank(x) && x.value.is_empty() || kept.is_some_and(|k| !k.contains(&(id - 1))) {
                continue;
            }
            if !seen.insert(x.name.as_str()) && text {
                continue;
            }
            let line = line(id, x);
            size += units(&line) + 1;
            if size > most {
                break;
            }
            l.push((id, line));
        }
    }
    l.sort();
    let mut o = format!("Janela: {} - {}", s.app, short(&s.title, 120));
    if !s.address.is_empty() {
        o.push_str(&format!("\nEndereço: {}", short(&s.address, 200)));
    }
    for (_, line) in &l {
        o.extend(["\n", line]);
    }
    if l.len() < s.spots.len() && kept.is_none() {
        o.push_str("\n(há mais coisas, role para ver)");
    }
    let mut id = s.spots.len();
    for w in &s.sides {
        let place = if w.deep < s.deep { ", na frente" } else { ", atrás" };
        let own = if w.kin { ", do mesmo programa" } else { "" };
        o.push_str(&format!("\n\nTambém na tela{place}{own}: {} - {}", w.app, short(&w.title, 90)));
        let shown = w.spots.iter().enumerate().filter(|(_, x)| !blank(x) && (w.kin || x.kind != "texto"));
        for (i, x) in shown.take(if w.kin { 60 } else { 14 }) {
            o.extend(["\n", &line(id + i + 1, x)]);
        }
        id += w.spots.len();
    }
    if !s.others.is_empty() {
        o.push_str(&format!("\nOutras janelas: {}", s.others.join("; ")));
    }
    o
}

/// The other names of a button.
pub fn alias(name: &str) -> Vec<&'static str> {
    let want = plain(name).trim().to_owned();
    let mut l = Vec::new();
    for all in TWINS.iter().filter(|t| t.split('|').any(|x| x == want)) {
        for x in all.split('|') {
            if x != want && !l.contains(&x) {
                l.push(x);
            }
        }
    }
    l
}

/// The thing with this name: the same words, then the beginning, then anywhere, always preferring what can be used. First in
/// the windows of the program, then by its name in another language, and at last in the windows of the others.
pub fn find<'a>(s: &'a Sight, name: &str, verb: &str) -> Option<&'a Spot> {
    let own = |name: &str| once(s).chain(s.sides.iter().filter(|w| w.kin)).find_map(|w| one(w, name, verb));
    own(name)
        .or_else(|| alias(name).into_iter().find_map(own))
        .or_else(|| s.sides.iter().filter(|w| !w.kin).find_map(|w| one(w, name, verb)))
}

fn one<'a>(s: &'a Sight, name: &str, verb: &str) -> Option<&'a Spot> {
    let (want, said) = (plain(name).trim().to_owned(), words(name));
    if want.is_empty() {
        return None;
    }
    let (mut best, mut top) = (None, 0.0);
    let all = s.spots.iter().map(|x| (x, false)).chain(s.rest.iter().map(|x| (x, true)));
    for (x, hidden) in all {
        let Some(mut v) = fits(x, &want, &said) else { continue };
        if verb == "escrever" {
            v += if x.kind == "campo" || x.kind == "lista" { 0.12 } else { -0.3 };
        }
        if hidden {
            v -= 0.1;
        }
        if v > top + 1e-9 {
            (best, top) = (Some(x), v);
        }
    }
    best.filter(|_| top >= 0.35)
}

/// How much the name of a thing is the one that is looked for, from 0 to 1.
fn fits(x: &Spot, want: &str, said: &[String]) -> Option<f64> {
    let n = plain(&short(&x.name, 200)).trim().to_owned();
    if n.is_empty() {
        return None;
    }
    let (long, size) = (units(&n), units(want));
    let begins = n.strip_prefix(want).is_some_and(|r| r.starts_with([' ', ',']));
    let all = || {
        let has = words(&n);
        said.len() > 1 && said.iter().all(|w| has.contains(w))
    };
    let mut v: f64 = if n == want {
        1.0
    } else if begins {
        0.86
    } else if apart(&n, want) {
        0.72
    } else if all() {
        0.6
    } else if size >= 5 && long < size + 3 && distance(&n, want) <= 1 {
        0.58
    } else {
        return None;
    };
    // One word in the middle of a whole sentence says nothing about it.
    if v < 0.8 && said.len() == 1 && matches!(x.kind.as_str(), "caixa" | "opção" | "botão") && words(&n).len() > 5 {
        v -= 0.4;
    }
    if long > size {
        v -= ((long - size) as f64 / 900.0).min(0.1);
    }
    if x.kind == "texto" {
        v -= 0.2;
    }
    if x.off {
        v -= 0.15;
    }
    Some(v)
}

/// The first time it is there, it is not a piece of a longer word.
fn apart(n: &str, want: &str) -> bool {
    let letter = |c: Option<char>| c.is_some_and(|c| rx!(r"[\p{L}\p{Nd}]").hit(c.encode_utf8(&mut [0; 4])));
    n.split_once(want).is_some_and(|(a, b)| !letter(a.chars().next_back()) && !letter(b.chars().next()))
}

/// Things with a name close to the one that was not found, to be told to who asked for it. "" when there is none.
pub fn close(s: &Sight, name: &str) -> String {
    let mut said = words(name);
    said.retain(|w| units(w) > 2);
    let alike = |x: &str, y: &str| {
        x == y || units(x) > 4 && units(y) > 4 && (y.starts_with(prefix(x, 4)) || distance(x, y) <= 2)
    };
    let near = |x: &Spot| {
        let has = words(&x.name);
        said.iter().any(|w| has.iter().any(|y| alike(w, y)))
    };
    let (mut l, mut id) = (Vec::new(), 0);
    for w in windows(s) {
        // The ones of other programs also have numbers.
        let own = std::ptr::eq(w, s) || w.kin;
        for x in &w.spots {
            id += 1;
            if own && l.len() < 4 && !x.name.is_empty() && near(x) {
                l.push(format!("{id} \"{}\"", short(&x.name, 40)));
            }
        }
    }
    if l.is_empty() {
        String::new()
    } else {
        format!(". Parecidos nesta tela: {}", l.join(", "))
    }
}
