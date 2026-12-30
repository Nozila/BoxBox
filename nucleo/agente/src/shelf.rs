//! What is asked about the files of the person, and the yes that some of it waits for: the sentences of `Drawer` and of `Plugs.Answer`
//! of the C#. Nothing is touched here: who does it is given what was understood.
use crate::clock::Moment;
use crate::diary::{is, map, said, text, time, Diary};
use crate::json::Json;
use crate::porter;
use crate::lang::t;
use crate::{post, yard};
use crate::rx::{group, rx};
use crate::talk::{after, marks};
use crate::term;
use crate::tr;
use boxbox_guarda::text::{plain, words};

/// The six folders of the person where files may be touched, by the names that people call them.
pub const FOLDERS: [(&str, &str, &str); 6] = [
    ("downloads", "Downloads", "download downloads transferencias baixados"),
    ("desktop", "Área de trabalho", "desktop area"),
    ("documents", "Documentos", "documentos documento"),
    ("pictures", "Imagens", "imagens fotos"),
    ("videos", "Vídeos", "videos"),
    ("music", "Músicas", "musicas musica"),
];
/// How the program with the window knows that a question is about files.
pub const PLUG: &str = "arquivos-mexer";
/// A task that works on the screen alone, asked here: the program with the window does not know this one.
const TASKS: &str = "tarefas-linha";
/// How long a question waits for its answer.
const WAITS: i64 = 600;
/// Said at the end of what can be undone, and looked for in it.
pub const UNDO: &str = "“desfaz os arquivos”";

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Files {
    Undo,
    /// Puts the loose files of a folder in others, by kind or by month.
    Arrange(&'static str, bool),
    /// Only says how that would be.
    Looks(&'static str, bool),
    Heavy(&'static str),
    Find(String),
    /// Nothing to do: this is the answer.
    Says(String),
}

/// `all`: words with one space around each.
pub fn which(all: &str) -> Option<&'static str> {
    FOLDERS.iter().find(|f| f.2.split(' ').any(|w| all.contains(&format!(" {w} ")))).map(|f| f.0)
}

pub fn label(id: &str) -> String {
    t(FOLDERS.iter().find(|f| f.0 == id).map_or("", |f| f.1))
}

fn last(d: &Diary) -> Option<&Json> {
    d.list("Talk").iter().rev().find(|l| !is(l, "Mine"))
}

fn ago(since: Option<Moment>, now: Moment) -> i64 {
    since.map_or(i64::MAX, |t| (now.seconds() - t.seconds()).abs())
}

/// A sentence that is about files, with a rule. What puts a folder in order is done at once, because it can be undone.
pub fn asked(what: &str, d: &mut Diary, now: Moment) -> Option<Files> {
    let all = format!(" {} ", words(what).join(" "));
    if rx!(r"^ (?:desfaz|desfaca|desfazer|volta|volte) (?:a organizacao|os arquivos|a arrumacao|a bagunca)(?: .*)?$|^ (?:undo|put back|restore) (?:the |those |my )?(?:files|organization|tidying)(?: .*)?$").hit(&all) {
        return Some(Files::Undo);
    }
    // Only right after files were moved: the word belongs to other things too.
    if rx!(r"^ (?:desfaz|desfaca|desfazer|volta|volte|(?:coloca|coloque|poe|bota) de volta)(?: isso| isto| tudo)? $|^ (?:undo|put it back)(?: it| that| this| everything)? $").hit(&all) && last(d).is_some_and(|l| said(l, "Text").contains(&t(UNDO)) && ago(time(l, "Time"), now) < 3600) {
        return Some(Files::Undo);
    }
    if rx!(r"^ (?:pode organizar|pode arrumar|organiza sim|sim organiza|sim pode organizar|you can organi[sz]e(?: it| them)?|yes organi[sz]e(?: it| them)?|go ahead and organi[sz]e(?: it| them)?) $").hit(&all) {
        let plan = d.field("Plan").and_then(Json::str).unwrap_or("").to_owned();
        d.put("Plan", Json::Null);
        let x: Vec<&str> = plan.split('|').collect();
        let id = FOLDERS.iter().find(|f| x.len() == 3 && f.0 == x[0] && ago(Moment::stamped(x[2]), now) <= 900);
        return Some(id.map_or_else(|| Files::Says(t("Organizar qual pasta? Diga, por exemplo: organiza os downloads.")), |f| Files::Arrange(f.0, x[1] == "mes")));
    }
    let id = which(&all);
    let month = rx!(r" por (?:mes|data|datas|meses) ").hit(&all);
    if let Some(id) = id.filter(|_| rx!(r"^ (?:como (?:voce |vc |ce )?(?:organizaria|arrumaria|separaria)|(?:me )?mostra como (?:voce )?(?:ficaria|organizaria|arrumaria)|como ficaria) ").hit(&all)) {
        d.put("Plan", Json::Text(format!("{id}|{}|{}", if month { "mes" } else { "tipo" }, now.stamp())));
        return Some(Files::Looks(id, month));
    }
    if let Some(id) = id.filter(|_| rx!(r"^ (?:por favor )?(?:organiza|organize|organizar|arruma|arrume|arrumar|separa|separe) ").hit(&all) && !rx!(r" (?:e depois|e abre|e manda) ").hit(&all)) {
        d.put("Plan", Json::Null);
        return Some(Files::Arrange(id, month));
    }
    if let Some(id) = id.filter(|_| rx!(r"^ (?:o que (?:ta|esta|mais)? ?(?:ocupa|ocupando|pesa|pesando)|quanto (?:ocupa|pesa)|qual o tamanho) ").hit(&all)) {
        return Some(Files::Heavy(id));
    }
    let name = after(what, rx!(r"^(?:(?:acha|ache|procura|procure|busca|busque|encontra|encontre|onde (?:ta|esta|fica|foi parar)|cade)(?: pra mim| para mim)? (?:o |a |os |as |um |uma |meu |minha )?(?:arquivo|arquivos|documento|planilha|pdf)(?: chamado| de nome| com nome| do| da| de)?) "))?;
    (!name.is_empty()).then_some(Files::Find(name))
}

/// The person asked for files to be put somewhere or called something else. What only the AI thought of is asked first.
pub fn moves(said: &str) -> bool {
    rx!(r"\b(?:mov(?:e|a|er|imenta\w*)|mud(?:a|e|ar)|renome\w*|copi(?:a|e|ar)|duplic\w*|organiz\w*|arrum\w*|separ(?:a|e|ar)|guard(?:a|e|ar)|coloc(?:a|ar)|coloque|bot(?:a|e|ar)|poe|ponha|pass(?:a|e|ar)|jog(?:a|ue|ar)|lev(?:a|e|ar)|junt(?:a|e|ar)|troc(?:a|ar)|troque|cham(?:e|ar)|tir(?:a|e|ar)|move|rename|copy|put|sort|tidy|organi[sz]e)\b").hit(&plain(said))
}

/// The question that was the last thing said to the person, while it is still of now.
pub(crate) fn just_asked(d: &Diary, now: Moment) -> Option<String> {
    last(d).filter(|l| said(l, "Text").contains('?') && ago(time(l, "Time"), now) < WAITS).map(|l| said(l, "Text").to_owned())
}

/// The same, or a yes to the question that spoke of it.
pub fn wanted(request: &str, d: &Diary, now: Moment) -> bool {
    moves(request)
        || rx!(r"^(?:sim|pode|quero|isso|claro|ok|beleza|bora|manda|faz|faca|yes|sure|go ahead)\b").hit(plain(request).trim())
            && just_asked(d, now).is_some_and(|q| moves(&q))
}

/// What only the program with the window asks.
const THEIRS: [&str; 2] = ["sms", "disco"];
/// The person said "pode fazer sempre".
const ALWAYS: &str = "Always";

/// The connection that a question is of, and whether it is not to be asked again. None when it is one of ours.
pub fn linked(wish: &Json) -> Option<(String, bool)> {
    let plug = said(wish, "Plug");
    (![PLUG, TASKS, term::PLUG, post::PLUG, yard::PLUG, porter::PLUG, ""].contains(&plug) && !THEIRS.contains(&plug)).then(|| (plug.to_owned(), wish.flag(ALWAYS) == Some(true)))
}

/// Puts a question to wait. There is only one at a time.
pub fn waits(d: &mut Diary, tool: &str, data: &Json, ask: &str, now: Moment) {
    let plug = match tool {
        crate::tasks::TOOL => TASKS,
        term::TOOL => term::PLUG,
        post::TOOL => post::PLUG,
        _ if yard::TOOLS.contains(&tool) => yard::PLUG,
        _ => PLUG,
    };
    waits_of(d, plug, tool, data, ask, now);
}

/// The same, of who is said.
pub fn waits_of(d: &mut Diary, plug: &str, tool: &str, data: &Json, ask: &str, now: Moment) {
    d.put("Wish", map([("Plug", text(plug)), ("Tool", text(tool)), ("Data", Json::Text(data.write())), ("Time", Json::Text(now.stamp())), ("Ask", text(ask))]));
}

/// The answer to what was waiting.
#[derive(Debug, Clone, PartialEq)]
pub enum Reply {
    Says(String),
    /// It was a yes: this is to be done, `Tool` with `Data`.
    Goes(Json),
}

fn letters(s: &str) -> String {
    s.chars().filter(|c| c.is_alphanumeric()).flat_map(char::to_lowercase).collect()
}

/// Yes or no to what was waiting. Only what the person writes gets here, and a loose "sim" only counts right after the question.
pub fn answered(what: &str, d: &mut Diary, now: Moment) -> Option<Reply> {
    let wish = d.field("Wish").filter(|w| matches!(w, Json::Map(_)))?.clone();
    let all = words(what).join(" ");
    let always = rx!(r"^(?:sim )?pode (?:fazer|usar) sempre$").hit(&all);
    let yes = always || rx!(r"^(?:sim|pode|pode sim|sim pode|pode fazer|sim pode fazer|pode fazer sim|pode usar|faz|faca|confirmo)$").hit(&all);
    let no = rx!(r"^(?:nao|nao pode|nao pode fazer|nao faz|nao faca|nao precisa|deixa|deixa pra la|cancela|cancelar)$").hit(&all);
    if !yes && !no {
        return None;
    }
    let (clear, fresh) = (always || rx!(r"pode (?:fazer|usar)").hit(&all), ago(time(&wish, "Time"), now) <= WAITS);
    let (ask, before) = (said(&wish, "Ask"), last(d).map_or("", |l| said(l, "Text")));
    let shown = if ask.is_empty() { before.contains(&t("“pode fazer”")) } else { letters(before).contains(&letters(ask)) };
    // Asked by another program: the person has to say it whole.
    if !clear && (!fresh || !shown || !no && said(&wish, "Plug") == porter::PLUG) {
        return None;
    }
    const LATE: &str = "Esse pedido já passou da hora. Peça de novo, que eu mostro como vou fazer.";
    // Of something that this one does not know how to do: it stays there, for who asked.
    if !no && THEIRS.contains(&said(&wish, "Plug")) {
        return Some(Reply::Says(t("Essa pergunta é do programa com janela. Responda por lá, que é ele que faz.")));
    }
    // Something else was said since: that yes may have been for it.
    if !no && fresh && !shown && !before.is_empty() {
        let says = if ask.is_empty() { t(LATE) } else { ask.to_owned() };
        let mut wish = wish.clone();
        wish.put("Time", Json::Text(now.stamp()));
        d.put("Wish", wish);
        return Some(Reply::Says(says));
    }
    d.put("Wish", Json::Null);
    let mut wish = wish;
    if always {
        wish.put(ALWAYS, Json::Bool(true));
    }
    Some(if no {
        Reply::Says(t("Certo, não fiz."))
    } else if fresh {
        Reply::Goes(wish)
    } else {
        Reply::Says(t(LATE))
    })
}

/// What the order was given with.
pub fn data(wish: &Json) -> Json {
    Json::read(said(wish, "Data")).unwrap_or(Json::Null)
}

/// The files of the order, and where they go.
pub fn order(wish: &Json) -> (String, Vec<String>, String) {
    let data = data(wish);
    let files = data.get("arquivos").map_or(&[][..], Json::list).iter().filter_map(Json::str).map(str::to_owned).collect();
    (said(wish, "Tool").to_owned(), files, said(&data, "destino").to_owned())
}

pub(crate) const KINDS: [(&str, &str); 7] = [
    ("Imagens", "jpg jpeg png gif webp bmp heic svg tif tiff ico raw psd"),
    ("Vídeos", "mp4 mkv mov avi webm wmv m4v"),
    ("Músicas", "mp3 wav flac ogg m4a aac wma opus"),
    ("Documentos", "pdf doc docx odt txt md rtf ppt pptx odp epub"),
    ("Planilhas", "xls xlsx ods csv"),
    ("Compactados", "zip rar 7z tar gz iso xz zst bz2"),
    ("Instaladores", "exe msi msix appx dmg pkg deb rpm appimage flatpak"),
];

/// The folder where a file of this kind goes.
pub fn kind(end: &str) -> &'static str {
    KINDS.iter().find(|k| k.1.split(' ').any(|e| e == end)).map_or("Outros", |k| k.0)
}

/// It looks like it keeps passwords or keys: it is not read.
pub fn secret(name: &str) -> bool {
    rx!(r"senha|password|recovery|seed|carteira|wallet|\bchave|secret|credencia").hit(&plain(name))
}

/// The words of a name to look for. Empty when nothing is left to look for.
pub fn sought(name: &str) -> Vec<String> {
    let mut l = words(name);
    l.retain(|w| !crate::talk::is_in(w, "o a os as de do da dos das um uma meu minha arquivo arquivos pasta com que no na em"));
    l
}

/// Whether the name of a file has all of them.
pub fn has(file: &str, sought: &[String]) -> bool {
    let name = words(&rx!(r"[_\-.]+").swap(file, " "));
    sought.iter().all(|w| name.contains(w))
}

/// The name for a new file, without its end and with nothing that a system does not take.
pub fn clean(name: &str) -> String {
    let s = rx!(r#"[\x00-\x1f<>:"/\\|?*]"#).swap(name, " ");
    let s = rx!(r"\s+").swap(&s, " ");
    let s = rx!(r"(?i)\.(?:docx|xlsx|pptx|mp4|pdf|csv|txt|md|png|jpe?g)$").swap(s.trim_matches([' ', '.']), "");
    if s.is_empty() || rx!(r"(?i)^(?:con|prn|aux|nul|com\d|lpt\d)$").hit(&s) {
        return "Documento".to_owned();
    }
    crate::talk::prefix(&s, 80).trim().to_owned()
}

/// "1 arquivo", "3 arquivos".
pub fn many(n: usize) -> String {
    if n == 1 { t("1 arquivo") } else { tr!("{} arquivos", n) }
}

pub fn size(b: u64) -> String {
    match b {
        0x4000_0000.. => format!("{:.1} GB", b as f64 / 1_073_741_824.0).replace('.', &marks().1.to_string()),
        0x10_0000.. => format!("{} MB", (b as f64 / 1_048_576.0).round()),
        _ => format!("{} KB", (b >> 10).max(1)),
    }
}

/// "Downloads", "Documentos/Notas": the folder and what comes after it.
pub fn place(to: &str) -> Option<(&'static str, String)> {
    let to = to.replace('\\', "/");
    let (head, rest) = to.trim_matches('/').split_once('/').map_or((to.trim_matches('/').to_owned(), String::new()), |(h, r)| (h.to_owned(), r.to_owned()));
    Some((which(&format!(" {} ", words(&head).join(" ")))?, rest))
}

/// The question that is seen before the yes, with every file in it.
pub fn question(op: &str, files: &[String], goal: &str) -> String {
    let mut s = match op {
        "mover" => tr!("Posso mover para {}?", goal),
        "copiar" => tr!("Posso copiar para {}?", goal),
        "renomear" => tr!("Posso mudar o nome para {}?", goal),
        _ => t("Posso mandar para a Lixeira?"),
    };
    s.extend(files.iter().take(12).map(|f| format!("\n• {f}")));
    if files.len() > 12 {
        s += &tr!("\n… e mais {}", files.len() - 12);
    }
    s + &t("\nPara fazer, diga “pode fazer”.")
}

/// What the AI called it: the first letters decide.
pub fn action(what: &str) -> Option<&'static str> {
    let op = plain(what);
    let m = rx!(r"^\s*(mov|cop|ren|lix|apag)").caps(&op)?;
    Some(match group(&m, 1) {
        "mov" => "mover",
        "cop" => "copiar",
        "ren" => "renomear",
        _ => "lixeira",
    })
}
