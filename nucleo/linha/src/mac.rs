//! The front window of a Mac, as the programs describe it to screen readers. It is read and used through `osascript`, that comes
//! with the system, and only after the person let it in the settings of the Mac, in Privacy, Accessibility. The picture of a
//! window comes from `screencapture`, also of the system, and needs Screen Recording in the same place.
use crate::picture::{Picture, SIDE};
use crate::screen::{add, cannot, closed, deaf, private, secret, tool, Hands, Trouble, HIDDEN, SECRET, YOURS};
use boxbox_agente::agent::Stop;
use boxbox_agente::apps;
use boxbox_agente::hands::{Click, Lost, Pieces, Shot};
use boxbox_agente::json::Json;
use boxbox_guarda::guard::{Area, Sight, Spot};
use boxbox_guarda::text::{plain, short};
use std::path::{Path, PathBuf};
use std::time::{Duration, Instant, SystemTime};

const TOOL: &str = "/usr/bin/osascript";
const OPENER: &str = "/usr/bin/open";
const CAMERA: &str = "/usr/sbin/screencapture";
const DENIED: &str = "O Mac ainda não deixou eu ler a tela. Libere em Ajustes do Sistema, Privacidade e Segurança, Acessibilidade, e tente de novo.";
const BLIND: &str = "O Mac ainda não deixou eu tirar a imagem de uma janela. Libere em Ajustes do Sistema, Privacidade e Segurança, Gravação de Tela, e tente de novo.";
const UNSURE: &str = "não consegui confirmar na tela qual é a janela certa, então não tirei a imagem";
const ODD: &str = "O Mac respondeu de um jeito que eu não entendi.";
const MOVED: &str = "A janela mudou enquanto eu lia. Tente de novo.";
/// The largest file of a picture that is opened.
const HEAVIEST: u64 = 1 << 28;
/// The longest text that goes in one call.
const LONGEST: usize = 100_000;

/// Every word that comes from outside arrives in `argv`, and never inside of the script.
/// "quem" says who is in front, or who this process is, and only the names of the others: a private window is never read. The
/// value of a password is not asked for.
const READ: &str = r#"
function run(argv) {
  var se = Application('System Events');
  var get = function (f, d) { try { var v = f(); return v === null || v === undefined ? d : v; } catch (e) { return d; } };
  var by = argv[1] ? { unixId: Number(argv[1]) } : { frontmost: true };
  var p = se.applicationProcesses.whose(by)[0];
  if (argv[0] === 'quem') {
    var shown = se.applicationProcesses.whose({ visible: true, backgroundOnly: false });
    return JSON.stringify({ app: p.name(), id: p.unixId(), titulos: get(function () { return p.windows.name(); }, []),
      abertos: get(function () { return shown.name(); }, []), ids: get(function () { return shown.unixId(); }, []) });
  }
  var windows = p.windows, titles = windows.name();
  var until = Date.now() + 12000, all = [], left = 400;
  var walk = function (at, deep, out, path) {
    if (deep > 25 || left <= 0 || Date.now() > until) return;
    var k = at.uiElements, n = get(function () { return k.length; }, 0);
    if (!n) return;
    var list = function (f) { return get(f, []); };
    var role = list(function () { return k.role(); }), sub = list(function () { return k.subrole(); });
    var name = list(function () { return k.title(); }), says = list(function () { return k.description(); });
    var on = list(function () { return k.enabled(); }), focus = list(function () { return k.focused(); });
    var at_ = list(function () { return k.position(); }), size = list(function () { return k.size(); });
    var each = function (i) {
      left--;
      var called = name[i] || says[i] || '';
      var secret = sub[i] === 'AXSecureTextField' || /senha|password|passphrase|cvv|^\s*terminal/i.test(called);
      var valued = /^AX(StaticText|TextField|TextArea|ComboBox|CheckBox|RadioButton|PopUpButton)$/.test(role[i] || '');
      var value = secret || !valued ? '' : get(function () { return k[i].value(); }, '');
      var page = role[i] === 'AXWebArea' ? get(function () { return k[i].attributes.byName('AXURL').value(); }, '') : '';
      out.push({ role: role[i] || '', sub: sub[i] || '', name: called, value: String(value).slice(0, 200), page: String(page),
        on: on[i] !== false, focus: focus[i] === true, at: at_[i] || [], size: size[i] || [], path: path + i });
      walk(k[i], deep + 1, out, path + i + '/');
    };
    for (var i = 0; i < n && left > 0; i++) each(i);
  };
  for (var w = 0; w < titles.length && w < 5; w++) {
    var out = [];
    if (argv.indexOf(String(w), 2) > 0) walk(windows[w], 0, out, '');
    all.push({ titulo: titles[w] || '', coisas: out, at: get(function () { return windows[w].position(); }, []), size: get(function () { return windows[w].size(); }, []) });
  }
  return JSON.stringify({ app: p.name(), janelas: all });
}
"#;

/// Does one thing, and says how it went: "ok", "mudou" when it is not what was seen, "senha", or "nao" when the program does not
/// offer it. argv: what, process, number of the window, its title, and then what each one needs.
const ACT: &str = r#"
function run(argv) {
  var se = Application('System Events'), what = argv[0];
  var get = function (f, d) { try { var v = f(); return v === null || v === undefined ? d : v; } catch (e) { return d; } };
  var end = function (r, more) { return JSON.stringify({ r: r, mais: more || '' }); };
  var p = se.applicationProcesses.whose({ unixId: Number(argv[1]) })[0];
  var w = p.windows[Number(argv[2])];
  if (!get(function () { return p.exists() && w.exists(); }, false)) return end('mudou');
  if (String(get(function () { return w.name(); }, '')).trim() !== argv[3]) return end('mudou');
  var called = function (x) { return String(get(function () { return x.title(); }, '') || get(function () { return x.description(); }, '')).trim(); };

  if (what === 'frente') {
    p.frontmost = true;
    get(function () { return w.actions.byName('AXRaise').perform(); }, 0);
    return end('ok');
  }
  if (what === 'rolar') {
    var bar = null, seen = 0, next = [w];
    while (next.length && seen < 250 && !bar) {
      var x = next.shift(), kids = get(function () { return x.uiElements(); }, []);
      for (var i = 0; i < kids.length && !bar; i++) {
        seen++;
        var role = get(function () { return kids[i].role(); }, '');
        if (role === 'AXScrollBar' && get(function () { return kids[i].orientation(); }, '') === 'AXVerticalOrientation') bar = kids[i];
        else next.push(kids[i]);
      }
    }
    if (!bar) return end('nao');
    try { bar.value = Math.max(0, Math.min(1, Number(bar.value()) + Number(argv[4]))); } catch (e) { return end('nao'); }
    return end('ok');
  }
  if (what === 'tecla') {
    p.frontmost = true;
    for (var t = 0; t < 20 && !p.frontmost(); t++) delay(0.05);
    if (!p.frontmost()) return end('nao');
    var at = get(function () { return p.attributes.byName('AXFocusedUIElement').value(); }, null);
    var leaves = argv[4] === '48' || argv[4] === '53';
    if (at && !leaves && (get(function () { return at.subrole(); }, '') === 'AXSecureTextField' || /senha|password|passphrase|cvv|^\s*terminal/i.test(called(at)))) return end('senha');
    var using = { using: argv.slice(6) };
    if (argv[4]) se.keyCode(Number(argv[4]), using); else se.keystroke(argv[5], using);
    return end('ok');
  }

  // By a point there may be nothing known there, and then it starts at the window.
  var it = w, chain = [];
  if (argv[4]) argv[4].split('/').forEach(function (i) { it = it.uiElements[Number(i)]; chain.push(it); });
  if (argv[4] && (get(function () { return it.role(); }, '') !== argv[5] || called(it) !== argv[6])) return end('mudou');
  if (get(function () { return it.enabled(); }, true) === false) return end('mudou');
  if (get(function () { return it.subrole(); }, '') === 'AXSecureTextField' && what !== 'foco') return end('senha');
  if (what === 'foco') {
    try { it.focused = true; } catch (e) { return end('nao'); }
    return end('ok');
  }
  if (what === 'escrever') {
    try { it.value = argv[7]; } catch (e) { return end('nao'); }
    return JSON.stringify({ r: 'ok', tem: String(get(function () { return it.value(); }, '')) });
  }
  // Whether it took it.
  var press = function (x, how) {
    var names = get(function () { return x.actions.name(); }, []);
    var want = { clicar: ['AXPress', 'AXPick'], duplo: ['AXOpen'], direito: ['AXShowMenu'] }[how];
    for (var a = 0; a < want.length; a++) {
      if (names.indexOf(want[a]) < 0) continue;
      x.actions.byName(want[a]).perform();
      return true;
    }
    if (how !== 'clicar' || !/^AX(Row|Cell)$/.test(get(function () { return x.role(); }, ''))) return false;
    try { x.selected = true; } catch (e) { return false; }
    return true;
  };
  if (what === 'ponto') {
    var x = Number(argv[7]), y = Number(argv[8]), how = argv[9];
    var now = get(function () { return w.position().concat(w.size()); }, []).map(Math.trunc).join(' ');
    if (now !== argv[10]) return end('mudou');
    // Down to the smallest thing that is there, and then up to the first one that takes a click.
    for (var deep = 0; deep < 25; deep++) {
      var under = it.uiElements, best = -1, least = Infinity;
      var spots = get(function () { return under.position(); }, []), sizes = get(function () { return under.size(); }, []);
      for (var u = 0; u < spots.length; u++) {
        var o = spots[u], z = sizes[u];
        if (!o || !z || x < o[0] || y < o[1] || x > o[0] + z[0] || y > o[1] + z[1] || z[0] * z[1] > least) continue;
        best = u; least = z[0] * z[1];
      }
      if (best < 0) break;
      it = under[best]; chain.push(it);
    }
    while (chain.length) {
      var one = chain.pop(), field = /^AX(TextField|TextArea|ComboBox)$/.test(get(function () { return one.role(); }, ''));
      if (get(function () { return one.subrole(); }, '') === 'AXSecureTextField') return end('senha');
      if (field && /senha|password|passphrase|cvv|^\s*terminal/i.test(called(one))) return end('senha');
      if (get(function () { return one.enabled(); }, true) === false) return end('nao');
      if (field && how === 'clicar') {
        try { one.focused = true; } catch (e) { return end('nao'); }
        return end('ok');
      }
      if (press(one, how)) return end('ok');
    }
    return end('nao');
  }
  return end(press(it, what) ? 'ok' : 'nao');
}
"#;

/// What was copied: how many times something was, or the text. What a safe marked as secret stays there.
const COPIED: &str = r#"
function run(argv) {
  ObjC.import('AppKit');
  var b = $.NSPasteboard.generalPasteboard;
  if (argv[0] === 'quantas') return String(b.changeCount);
  if (b.types.containsObject('org.nspasteboard.ConcealedType')) return '';
  var s = b.stringForType('public.utf8-plain-text');
  return s.isNil() ? '' : ObjC.unwrap(s).slice(0, 20000);
}
"#;

/// The number that the window has for who draws the screen: "ok" and the number, "licenca" when the person did not allow pictures
/// yet, or "nao" when it is not sure which one it is. argv: process, title, and where the window is, in four numbers.
const NUMBER: &str = r#"
function run(argv) {
  ObjC.import('CoreGraphics');
  var end = function (r, id) { return JSON.stringify({ r: r, id: String(id || '') }); };
  var may = true;
  try {
    ObjC.bindFunction('CGPreflightScreenCaptureAccess', ['bool', []]);
    ObjC.bindFunction('CGRequestScreenCaptureAccess', ['bool', []]);
    may = $.CGPreflightScreenCaptureAccess();
    // The system asks once, and puts us in the list where the person allows it.
    if (!may) $.CGRequestScreenCaptureAccess();
  } catch (e) { }
  if (!may) return end('licenca');
  // Only what is on the screen, without the things of the desk.
  var all = ObjC.deepUnwrap(ObjC.castRefToObject($.CGWindowListCopyWindowInfo(1 | 16, 0))) || [];
  var here = all.filter(function (w) {
    var b = w.kCGWindowBounds || {};
    return w.kCGWindowOwnerPID === Number(argv[0]) && [b.X, b.Y, b.Width, b.Height].every(function (v, i) { return Math.abs(v - Number(argv[2 + i])) < 2; });
  });
  var name = function (w) { return String(w.kCGWindowName || '').trim(); };
  var sure = here.filter(function (w) { return name(w) === argv[1]; });
  if (!sure.length) sure = here.filter(function (w) { return !name(w); });
  return sure.length === 1 ? end('ok', sure[0].kCGWindowNumber) : end('nao');
}
"#;

/// One run of a script with these words.
type Ask = dyn Fn(&str, &[&str]) -> Result<String, Trouble>;

/// The PNG of the window with this number, and of nothing that is over it.
type Camera = dyn Fn(&str) -> Result<Vec<u8>, Trouble>;

/// A folder that only this person opens, and that goes away with what is in it.
struct Folder(PathBuf);

impl Folder {
    fn new() -> std::io::Result<Folder> {
        let now = SystemTime::now().duration_since(SystemTime::UNIX_EPOCH).map_or(0, |d| d.as_nanos());
        let path = std::env::temp_dir().join(format!("boxbox-janela-{}-{now}", std::process::id()));
        let mut how = std::fs::DirBuilder::new();
        how.recursive(false);
        #[cfg(unix)]
        std::os::unix::fs::DirBuilderExt::mode(&mut how, 0o700);
        // It fails when somebody made one with this name before.
        how.create(&path)?;
        Ok(Folder(path))
    }
}

impl Drop for Folder {
    fn drop(&mut self) {
        let _ = std::fs::remove_dir_all(&self.0);
    }
}

/// The tool of the system only writes to a file, so the picture is on the disk until it is read, in a folder of its own.
fn photo(number: &str, stop: &Stop) -> Result<Vec<u8>, Trouble> {
    let said = |e: std::io::Error| Trouble::Said(e.to_string());
    let folder = Folder::new().map_err(said)?;
    let file = folder.0.join("janela.png");
    // Without the sound and without the shadow.
    tool(CAMERA, &["-x", "-o", "-t", "png", "-l", number, &file.to_string_lossy()], &[], 20, stop.flag())?;
    if std::fs::symlink_metadata(&file).map_err(said)?.len() > HEAVIEST {
        return Err(Trouble::Said("a imagem é grande demais".to_owned()));
    }
    std::fs::read(&file).map_err(said)
}

/// The picture is of the whole window, in points of any size. Otherwise nothing is clicked by it.
fn whole(p: &Picture, window: Area) -> bool {
    let (Ok(w), Ok(h)) = (usize::try_from(window.w), usize::try_from(window.h)) else { return false };
    let (across, down) = (p.wide * h, p.high * w);
    p.wide >= w && down > 0 && across.abs_diff(down) * 50 <= down
}

/// What the system does not let us do has its own reason; everything else says what it was.
fn reason(e: Trouble) -> String {
    let e = e.says();
    let denied = ["-1719", "-25211", "-1743", "not allowed", "assistive"].iter().any(|n| e.contains(n));
    if denied { DENIED.to_owned() } else { format!("Não consegui falar com este Mac: {}", short(&e, 200)) }
}

/// A process and the names of its windows, the one in front first.
#[derive(Debug, Clone, Default)]
struct Who {
    app: String,
    id: String,
    titles: Vec<String>,
    /// The others that show, with their numbers.
    open: Vec<(String, String)>,
}

fn who(ask: &Ask, id: &str) -> Result<Who, String> {
    let said = ask(READ, &["quem", id]).map_err(reason)?;
    let r = Json::read(said.trim()).ok_or(ODD)?;
    let list = |name: &str| r.get(name).map(Json::list).unwrap_or_default();
    let number = |j: &Json| j.number().map_or(String::new(), |n| format!("{n:.0}"));
    Ok(Who {
        app: r.text("app"),
        id: r.get("id").map(number).unwrap_or_default(),
        titles: list("titulos").iter().map(|t| t.str().unwrap_or("").trim().to_owned()).collect(),
        open: list("abertos").iter().zip(list("ids")).map(|(a, i)| (a.str().unwrap_or("").trim().to_owned(), number(i))).collect(),
    })
}

/// What is needed to touch a thing that was seen, and what it has to be still.
#[derive(Debug, Clone)]
struct Seen {
    window: String,
    title: String,
    path: String,
    role: String,
    /// The name the program gives to it, that is not always the one the AI reads.
    name: String,
    kind: String,
    secret: bool,
    place: Area,
}

fn holds(a: Area, (x, y): (i32, i32)) -> bool {
    a.w > 0 && a.h > 0 && x >= a.x && y >= a.y && x <= a.x + a.w && y <= a.y + a.h
}

fn read(ask: &Ask, who: &Who, request: &str) -> Result<(Sight, Vec<Seen>), String> {
    let app = &who.app;
    let first = who.titles.first().map_or("", String::as_str);
    if let Some(why) = private(app, first, "", request) {
        return Ok((closed(why), Vec::new()));
    }
    let many = who.titles.len().min(5);
    let open: Vec<String> = (0..many).filter(|i| private(app, &who.titles[*i], "", request).is_none()).map(|i| i.to_string()).collect();
    let words: Vec<&str> = ["tudo", &who.id].into_iter().chain(open.iter().map(String::as_str)).collect();
    let said = ask(READ, &words).map_err(reason)?;
    let r = Json::read(said.trim()).ok_or(ODD)?;
    // Another window may have come to the front in between, and nobody looked at which one it is.
    let all = r.get("janelas").map(Json::list).unwrap_or_default();
    if r.text("app") != *app || !(0..many).all(|i| all.get(i).is_some_and(|w| w.text("titulo") == who.titles[i])) {
        return Err(MOVED.to_owned());
    }
    let (mut main, mut seen) = (Sight { app: app.clone(), ..Sight::default() }, Vec::new());
    for i in open.iter().filter_map(|i| i.parse::<usize>().ok()) {
        let (s, l) = window(app, i, &all[i]);
        let why = private(app, &s.title, &s.address, request);
        if i == 0 {
            if let Some(why) = why {
                return Ok((closed(why), Vec::new()));
            }
            main = s;
        } else if why.is_none() {
            main.sides.push(Sight { kin: true, ..s });
        } else {
            continue;
        }
        seen.extend(l);
    }
    Ok((main, seen))
}

fn window(app: &str, i: usize, w: &Json) -> (Sight, Vec<Seen>) {
    let mut s = Sight { app: app.to_owned(), title: w.text("titulo"), window: i as u64 + 1, deep: i, place: area(w), ..Sight::default() };
    let mut seen = Vec::new();
    for x in w.get("coisas").map(Json::list).unwrap_or_default() {
        if s.address.is_empty() {
            s.address = x.text("page");
        }
        let Some(spot) = spot(x) else { continue };
        let (kind, secret, place) = (spot.kind.clone(), spot.secret, spot.place);
        if !add(&mut s, spot) {
            continue;
        }
        if x.flag("focus") == Some(true) {
            s.focus = s.spots.last().cloned();
        }
        let title = s.title.clone();
        let raw = x.get("name").and_then(Json::str).unwrap_or("").trim().to_owned();
        seen.push(Seen { window: i.to_string(), title, path: x.text("path"), role: x.text("role"), name: raw, kind, secret, place });
    }
    (s, seen)
}

/// Where a thing or a window is on the screen.
fn area(x: &Json) -> Area {
    let pair = |n: &str| {
        let l = x.get(n).map(Json::list).unwrap_or_default();
        let at = |i: usize| l.get(i).and_then(Json::number).map_or(0, |v| v as i32);
        (at(0), at(1))
    };
    let ((x, y), (w, h)) = (pair("at"), pair("size"));
    Area { x, y, w, h }
}

fn spot(x: &Json) -> Option<Spot> {
    let (role, sub, value) = (x.text("role"), x.text("sub"), x.text("value"));
    let kind = match role.as_str() {
        _ if sub == "AXTabButton" => "aba",
        "AXButton" => "botão",
        "AXCheckBox" => "caixa",
        "AXRadioButton" => "opção",
        "AXTextField" | "AXTextArea" | "AXComboBox" => "campo",
        "AXPopUpButton" => "lista",
        "AXMenuButton" | "AXMenuItem" | "AXMenuBarItem" => "menu",
        "AXLink" => "link",
        "AXImage" => "imagem",
        "AXRow" | "AXCell" => "item",
        "AXStaticText" | "AXHeading" => "texto",
        _ => return None,
    };
    let on = matches!(value.as_str(), "1" | "true");
    let mark = match kind {
        "caixa" | "opção" => Some(if on { "marcada" } else { "desmarcada" }),
        "aba" => on.then_some("selecionado"),
        _ => None,
    };
    let mut name = x.text("name");
    if name.is_empty() && kind == "texto" {
        name.clone_from(&value);
    }
    let secret = sub == "AXSecureTextField" || kind == "campo" && secret(&name);
    let keeps = matches!(kind, "campo" | "lista") && !secret;
    Some(Spot {
        kind: kind.to_owned(),
        name,
        value: if keeps { value } else { String::new() },
        secret,
        off: x.flag("on") == Some(false),
        mark: mark.map(str::to_owned),
        place: area(x),
    })
}

/// The keys of a Mac that are in the same place in every keyboard.
const KEYS: [(&str, &str); 26] = [
    ("enter", "36"), ("tab", "48"), ("space", "49"), ("backspace", "51"), ("esc", "53"), ("delete", "117"), ("home", "115"),
    ("end", "119"), ("pageup", "116"), ("pagedown", "121"), ("left", "123"), ("right", "124"), ("down", "125"), ("up", "126"),
    ("f1", "122"), ("f2", "120"), ("f3", "99"), ("f4", "118"), ("f5", "96"), ("f6", "97"), ("f7", "98"), ("f8", "100"),
    ("f9", "101"), ("f10", "109"), ("f11", "103"), ("f12", "111"),
];

/// A shortcut as it is in a Mac: the key by its place or by what it writes, and what is held with it. None when there it is
/// another thing: what hides, leaves the session or erases.
fn shortcut<'a>(keys: &[&'a str], app: &str) -> Option<(&'static str, &'a str, Vec<&'static str>)> {
    let (key, held) = keys.split_last()?;
    let has = |k: &str| held.contains(&k);
    let (ctrl, alt, shift, letter) = (has("ctrl"), has("alt"), has("shift"), key.chars().count() == 1);
    let erases = matches!(*key, "backspace" | "delete");
    let other = has("win")
        || ctrl && matches!(*key, "h" | "m")
        || ctrl && shift && *key == "q"
        || erases && plain(app).trim() == "finder"
        || alt && !ctrl && (letter || *key == "f4");
    if other {
        return None;
    }
    // Going back and forward in a browser.
    if alt && !ctrl && !shift && matches!(*key, "left" | "right") {
        return Some(("", if *key == "left" { "[" } else { "]" }, vec!["command down"]));
    }
    let code = KEYS.iter().find(|(n, _)| n == key).map(|(_, c)| *c);
    if code.is_none() && !letter {
        return None;
    }
    // By words, and not to the ends of the text.
    let word = ctrl && (erases || matches!(*key, "left" | "right" | "up" | "down"));
    let mut using = Vec::new();
    if ctrl {
        using.push(if *key == "tab" { "control down" } else if word { "option down" } else { "command down" });
    }
    if alt {
        using.push("option down");
    }
    if shift {
        using.push("shift down");
    }
    Some((code.unwrap_or(""), if code.is_some() { "" } else { key }, using))
}

/// How the programs of the Mac are called in Portuguese, and the name of their files.
const NAMES: [(&str, &str); 22] = [
    ("calculadora", "Calculator"), ("notas", "Notes"), ("calendario", "Calendar"), ("agenda", "Calendar"),
    ("lembretes", "Reminders"), ("mapas", "Maps"), ("fotos", "Photos"), ("musica", "Music"), ("contatos", "Contacts"),
    ("ajustes", "System Settings"), ("ajustes do sistema", "System Settings"), ("configuracoes", "System Settings"),
    ("mensagens", "Messages"), ("relogio", "Clock"), ("tempo", "Weather"), ("clima", "Weather"), ("pre-visualizacao", "Preview"),
    ("editor de texto", "TextEdit"), ("bloco de notas", "TextEdit"), ("livros", "Books"), ("bolsa", "Stocks"), ("casa", "Home"),
];

/// Every program of the folders where they live.
fn programs() -> Vec<(String, PathBuf)> {
    let home = std::env::var_os("HOME").map(|h| PathBuf::from(h).join("Applications"));
    let shared = ["/Applications", "/Applications/Utilities", "/System/Applications", "/System/Applications/Utilities"];
    let mut l = Vec::new();
    for folder in shared.into_iter().map(PathBuf::from).chain(home).filter(|p| p.is_absolute()) {
        for file in std::fs::read_dir(folder).into_iter().flatten().flatten().map(|f| f.path()) {
            if file.extension().is_some_and(|e| e == "app") {
                l.push((file.file_stem().unwrap_or_default().to_string_lossy().into_owned(), file));
            }
        }
    }
    l
}

/// The screen of a Mac.
pub struct Mac {
    ask: Box<Ask>,
    camera: Box<Camera>,
    stop: Stop,
    seen: Vec<Seen>,
    /// The process it works in, and the name and the first window it had in the last look.
    target: Option<Who>,
    /// It was asked for by its name, so it counts also when another one is in front.
    pinned: bool,
    /// Where the window of the last look was.
    whole: Area,
    /// The longest side of the pictures.
    most: usize,
}

impl Mac {
    pub fn new(stop: &Stop) -> Mac {
        let flag = stop.clone();
        let ask = move |script: &str, words: &[&str]| {
            let all: Vec<&str> = ["-l", "JavaScript", "-e", script].iter().chain(words).copied().collect();
            tool(TOOL, &all, &[], 25, flag.flag())
        };
        let flag = stop.clone();
        let camera = move |number: &str| photo(number, &flag);
        Mac { ask: Box::new(ask), camera: Box::new(camera), stop: stop.clone(), seen: Vec::new(), target: None, pinned: false, whole: Area::default(), most: SIDE }
    }

    /// Which program is worked in: the one in front, unless another was asked for by name or the front is the terminal where
    /// the person answers.
    fn choose(&self, front: Who) -> Who {
        let Some(old) = self.target.as_ref().filter(|t| t.id != front.id) else { return front };
        if !self.pinned && private(&front.app, "", "", "").is_none() {
            return front;
        }
        match who(&*self.ask, &old.id) {
            Ok(now) if now.app == old.app && !now.titles.is_empty() => Who { open: front.open, ..now },
            _ => front,
        }
    }

    /// What came of one thing that was asked of the program.
    fn act(&self, words: &[&str]) -> Result<Json, Lost> {
        let said = match (self.ask)(ACT, words) {
            // A button that opens a question only answers when the question is over: the next look tells what came of it.
            Err(Trouble::Late) => return Ok(Json::Null),
            r => r.map_err(|e| Lost::Broken(reason(e)))?,
        };
        let r = Json::read(said.trim()).ok_or_else(|| cannot(ODD))?;
        match r.text("r").as_str() {
            "ok" | "nao" => Ok(r),
            "senha" => Err(cannot(SECRET)),
            _ => Err(Lost::Changed),
        }
    }

    /// The same, with a thing of the last look.
    fn touch(&self, what: &str, s: &Seen, more: &[&str]) -> Result<Json, Lost> {
        let id = &self.target.as_ref().ok_or(Lost::Changed)?.id;
        let words: Vec<&str> = [what, id, &s.window, &s.title, &s.path, &s.role, &s.name].iter().chain(more).copied().collect();
        self.act(&words)
    }

    /// The same, with the first window of the last look.
    fn whole(&self, what: &str, more: &[&str]) -> Result<bool, Lost> {
        let t = self.target.as_ref().ok_or(Lost::Changed)?;
        let title = t.titles.first().map_or("", String::as_str);
        let words: Vec<&str> = [what, &t.id, "0", title].iter().chain(more).copied().collect();
        Ok(self.act(&words)?.text("r") != "nao")
    }

    /// The picture of the window of the last look, and where it is when the picture is of all of it.
    fn portrait(&self) -> Result<(Picture, Option<Area>), Lost> {
        if self.seen.iter().any(|s| s.secret || s.kind == "campo" && secret(&s.name)) {
            return Err(cannot(HIDDEN));
        }
        let (t, a) = (self.target.as_ref().ok_or(Lost::Changed)?, self.whole);
        if a.w <= 0 || a.h <= 0 {
            return Err(cannot(UNSURE));
        }
        let title = t.titles.first().map_or("", String::as_str);
        let place = [a.x, a.y, a.w, a.h].map(|n| n.to_string());
        let words: Vec<&str> = [t.id.as_str(), title].into_iter().chain(place.iter().map(String::as_str)).collect();
        let said = (self.ask)(NUMBER, &words).map_err(|e| Lost::Broken(reason(e)))?;
        let r = Json::read(said.trim()).ok_or_else(|| cannot(ODD))?;
        let number = match r.text("r").as_str() {
            "ok" => r.text("id"),
            "licenca" => return Err(cannot(BLIND)),
            _ => return Err(cannot(UNSURE)),
        };
        if number.is_empty() || !number.bytes().all(|b| b.is_ascii_digit()) {
            return Err(cannot(ODD));
        }
        let png = (self.camera)(&number).map_err(|e| cannot(format!("o Mac não tirou a imagem desta janela: {}", short(&e.says(), 120))))?;
        let picture = Picture::read(&png).ok_or_else(|| cannot("não consegui ler a imagem que o Mac tirou"))?;
        let area = Some(a).filter(|a| whole(&picture, *a));
        Ok((picture, area))
    }

    fn run_opener(&self, args: &[&str], what: &str) -> Result<(), Lost> {
        match tool(OPENER, args, &[], 20, self.stop.flag()) {
            Ok(_) | Err(Trouble::Late) => Ok(()),
            Err(Trouble::Said(why)) => Err(cannot(format!("{} não abriu: {}", short(what, 60), short(&why, 120)))),
        }
    }
}

impl Hands for Mac {
    fn look(&mut self, request: &str) -> Result<Sight, String> {
        (self.seen, self.whole) = (Vec::new(), Area::default());
        let now = self.choose(who(&*self.ask, "")?);
        let far = now.open.iter().filter(|(app, id)| *id != now.id && private(app, "", "", request).is_none());
        let others: Vec<String> = far.map(|(app, _)| short(app, 60)).take(8).collect();
        let (mut sight, seen) = read(&*self.ask, &now, request)?;
        // A terminal is never what it works in.
        if private(&now.app, "", "", request).is_none() {
            self.target = Some(now);
        }
        (self.seen, self.whole) = (seen, sight.place);
        sight.others = others;
        Ok(sight)
    }

    fn click(&mut self, at: usize, how: Click) -> Result<(), Lost> {
        let s = self.seen.get(at).ok_or(Lost::Changed)?;
        let (what, says) = match how {
            Click::Once if s.kind == "campo" => ("foco", "clique"),
            Click::Once => ("clicar", "clique"),
            Click::Twice => ("duplo", "dois cliques"),
            Click::Right => ("direito", "o botão direito"),
        };
        if self.touch(what, s, &[])?.text("r") == "nao" { Err(deaf(says, &s.name)) } else { Ok(()) }
    }

    /// What is there is pressed as any other thing, and the mouse of the person stays where it is.
    fn point(&mut self, at: (i32, i32), how: Click) -> Result<(), Lost> {
        let a = self.whole;
        if !holds(a, at) {
            return Err(Lost::Changed);
        }
        let here = || self.seen.iter().filter(|s| s.window == "0" && holds(s.place, at));
        if here().any(|s| s.secret || s.kind == "campo" && secret(&s.name)) {
            return Err(cannot(SECRET));
        }
        let least = here().min_by_key(|s| i64::from(s.place.w) * i64::from(s.place.h));
        let known = least.map_or(["", "", ""], |s| [&s.path, &s.role, &s.name]);
        let what = match how {
            Click::Once => "clicar",
            Click::Twice => "duplo",
            Click::Right => "direito",
        };
        let (x, y, place) = (at.0.to_string(), at.1.to_string(), format!("{} {} {} {}", a.x, a.y, a.w, a.h));
        let words: Vec<&str> = known.into_iter().chain([x.as_str(), &y, what, &place]).collect();
        if self.whole("ponto", &words)? {
            return Ok(());
        }
        Err(cannot("o que está nesse ponto não aceita clique pela acessibilidade, e eu não mexo no seu mouse. Não fiz nada"))
    }

    fn shot(&mut self, _request: &str) -> Result<Shot, Lost> {
        let (picture, area) = self.portrait()?;
        Ok(Shot { png: picture.fit(self.most).png(), area })
    }

    fn close(&mut self, _request: &str, tiles: &[Area]) -> Result<Pieces, Lost> {
        let (picture, area) = self.portrait()?;
        Ok(Pieces { pngs: tiles.iter().map(|t| picture.closer(*t).map(|p| p.png())).collect(), area })
    }

    fn wide(&mut self, most: usize) {
        self.most = most;
    }

    fn write(&mut self, at: usize, text: &str) -> Result<(), Lost> {
        let s = self.seen.get(at).ok_or(Lost::Changed)?;
        if s.secret || secret(&s.name) {
            return Err(cannot(SECRET));
        }
        if s.kind != "campo" || text.len() > LONGEST || text.contains('\0') {
            return Err(cannot("ali não dá para escrever isso"));
        }
        let r = self.touch("escrever", s, &[text])?;
        if r.text("r") == "nao" {
            return Err(deaf("texto", if s.name.is_empty() { "Este campo" } else { &s.name }));
        }
        // Some fields change what is written in them, and some only say that they took it.
        match r.get("tem").and_then(Json::str) {
            Some(has) if !has.split_whitespace().eq(text.split_whitespace()) => {
                Err(cannot(format!("escrevi, mas o campo ficou com “{}”", short(has, 80))))
            }
            _ => Ok(()),
        }
    }

    fn tap(&mut self, keys: &[&str]) -> Result<(), Lost> {
        let app = self.target.as_ref().map_or("", |t| t.app.as_str());
        let Some((code, key, using)) = shortcut(keys, app) else {
            return Err(cannot(format!("{} não faz a mesma coisa em um Mac, e eu não apertei", keys.join("+"))));
        };
        let words: Vec<&str> = [code, key].into_iter().chain(using).collect();
        if self.whole("tecla", &words)? { Ok(()) } else { Err(cannot("não consegui trazer a janela para a frente, e a tecla iria para outra. Não apertei nada")) }
    }

    fn scroll(&mut self, down: bool, times: u32) -> Result<(), Lost> {
        let by = f64::from(times.min(20)) * if down { 0.05 } else { -0.05 };
        if self.whole("rolar", &[&format!("{by:.2}")])? {
            return Ok(());
        }
        let page = if down { "pagedown" } else { "pageup" };
        (0..times.div_ceil(3)).try_for_each(|_| self.tap(&[page]))
    }

    fn open(&mut self, what: &str) -> Result<(), Lost> {
        let what = what.trim();
        let home = std::env::var_os("HOME").map(PathBuf::from).filter(|h| h.is_absolute());
        let folder = home.and_then(|h| crate::linux::programs::folder(what, "", &h));
        let web = what.starts_with("https://") || what.starts_with("http://");
        let had = who(&*self.ask, "").map_err(Lost::Broken)?.id;
        if web {
            self.run_opener(&[what], what)?;
        } else if what.contains("://") {
            return Err(cannot("esse tipo de endereço eu não abro neste sistema"));
        } else if let Some(folder) = folder {
            if folder.contains("://") {
                return Err(cannot("o Lixo deste Mac eu ainda não sei abrir"));
            }
            self.run_opener(&[&folder], what)?;
        } else {
            let bare = apps::bare(what);
            let known = NAMES.iter().find(|(n, _)| *n == plain(&bare).trim()).map_or(bare.as_str(), |(_, name)| *name);
            if let Some(why) = private(known, "", "", what).or_else(|| private(what, "", "", what)) {
                return Err(cannot(why));
            }
            let all = programs();
            let names: Vec<&str> = all.iter().map(|p| p.0.as_str()).collect();
            let site = || apps::site(&bare, None).or_else(|| (what.contains('.') && !what.contains([' ', '/'])).then(|| format!("https://{what}")));
            match apps::find(known, &names, None).map(|i| &all[i]) {
                Some((name, _)) if private(name, "", "", what).is_some() => return Err(cannot(YOURS)),
                Some((name, path)) => self.run_opener(&["-a", &path.to_string_lossy()], name)?,
                None => match site() {
                    Some(site) => self.run_opener(&[&site], what)?,
                    None => return Err(cannot(format!("não achei “{}” instalado", short(what, 60)))),
                },
            }
        }
        let from = Instant::now();
        while from.elapsed() < Duration::from_secs(15) && !self.stop.pressed() {
            std::thread::sleep(Duration::from_millis(250));
            let now = who(&*self.ask, "").map_err(Lost::Broken)?;
            let came = now.id != had || from.elapsed() > Duration::from_secs(3);
            if came && !now.titles.is_empty() && private(&now.app, "", "", "").is_none() {
                (self.target, self.pinned) = (Some(now), false);
                return Ok(());
            }
        }
        Err(cannot(format!("pedi para abrir {}, mas nenhuma janela apareceu para eu ler", short(what, 60))))
    }

    fn front(&mut self, title: &str) -> Result<(), Lost> {
        let want = plain(title).trim().to_owned();
        let all = who(&*self.ask, "").map_err(Lost::Broken)?;
        let open = || all.open.iter().filter(|(app, _)| private(app, "", "", "").is_none()).take(20);
        let (mut found, mut names) = (None, Vec::new());
        for (app, id) in open() {
            let Ok(w) = who(&*self.ask, id) else { continue };
            let shown: Vec<(usize, &String)> = w.titles.iter().enumerate().filter(|(_, t)| private(app, t, "", "").is_none()).collect();
            names.extend(shown.first().map(|(_, t)| short(if t.is_empty() { app } else { t }, 60)));
            let by_title = shown.iter().find(|(_, t)| plain(t).contains(&want)).map(|(i, _)| (true, *i));
            let by_app = shown.first().filter(|_| plain(app).contains(&want)).map(|(i, _)| (false, *i));
            if let Some((sure, i)) = by_title.or(by_app).filter(|_| !want.is_empty()) {
                if sure || found.is_none() {
                    found = Some((w.clone(), i));
                }
                if sure {
                    break;
                }
            }
        }
        let Some((w, i)) = found else {
            names.truncate(8);
            return Err(cannot(format!("não achei uma janela com “{}”. Abertas: {}", short(title, 60), names.join("; "))));
        };
        self.act(&["frente", &w.id, &i.to_string(), &w.titles[i]])?;
        (self.target, self.pinned) = (Some(w), true);
        Ok(())
    }

    fn clips(&mut self) -> Option<u64> {
        (self.ask)(COPIED, &["quantas"]).ok()?.trim().parse().ok()
    }

    fn clip(&mut self) -> Option<String> {
        (self.ask)(COPIED, &["texto"]).ok().map(|s| s.trim_end_matches('\n').to_owned())
    }

    fn installed(&self) -> (Vec<String>, Option<String>) {
        let all = programs().into_iter().map(|p| p.0).filter(|n| private(n, "", "", "").is_none()).collect::<Vec<_>>();
        let known = NAMES.iter().filter(|(_, n)| all.iter().any(|a| a == n)).map(|(p, _)| (*p).to_owned()).collect::<Vec<_>>();
        (all.into_iter().chain(known).collect(), Path::new("/Applications/Safari.app").exists().then(|| "Safari".to_owned()))
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::RefCell;
    use std::rc::Rc;

    const WHO: &str = r#"{"app":"Notas","id":70,"titulos":["Lista da Bia","Aviso"],"abertos":["Terminal","Notas","Mapas"],"ids":[9,70,71]}"#;
    const SHELL: &str = r#"{"app":"Terminal","id":9,"titulos":["bia"],"abertos":["Terminal","Notas"],"ids":[9,70]}"#;
    const ALL: &str = r#"{"app":"Notas","janelas":[{"titulo":"Lista da Bia","at":[0,0],"size":[600,440],"coisas":[
        {"role":"AXGroup","sub":"","name":"x","value":"","on":true,"focus":false,"at":[],"size":[],"path":"0"},
        {"role":"AXButton","sub":"","name":"Salvar","value":"","on":false,"focus":false,"at":[10,20],"size":[80,24],"path":"0/0"},
        {"role":"AXTextField","sub":"","name":"","value":"Pão","on":true,"focus":true,"at":[1.5,2],"size":[3,4],"path":"0/1"},
        {"role":"AXTextField","sub":"AXSecureTextField","name":"Chave","value":"nunca vem","on":true,"focus":false,"at":[],"size":[],"path":"1"},
        {"role":"AXCheckBox","sub":"","name":"Fixar","value":"1","on":true,"focus":false,"at":[],"size":[],"path":"2"},
        {"role":"AXStaticText","sub":"","name":"","value":"Falta o leite","on":true,"focus":false,"at":[],"size":[],"path":"3"}]},
        {"titulo":"Aviso","coisas":[{"role":"AXButton","sub":"","name":"Agora não","value":"","on":true,"focus":false,"at":[],"size":[],"path":"4/1"}]}]}"#;

    type Did = Rc<RefCell<Vec<String>>>;

    /// A Mac that answers these, and writes down what it was asked.
    fn mac(answer: impl Fn(&str, &[&str]) -> Result<String, Trouble> + 'static) -> (Mac, Did) {
        let did = Did::default();
        let told = Rc::clone(&did);
        let ask = move |script: &str, words: &[&str]| {
            told.borrow_mut().push(words.join("|"));
            answer(if script == ACT { "faz" } else if script == NUMBER { "numero" } else { words[0] }, words)
        };
        (Mac { ask: Box::new(ask), ..Mac::new(&Stop::default()) }, did)
    }

    fn notes(act: &'static str) -> (Mac, Did) {
        mac(move |what, _| Ok(match what { "quem" => WHO, "tudo" => ALL, _ => act }.to_owned()))
    }

    #[test]
    fn reads_the_window_and_the_one_beside() {
        let s = notes("").0.look("").expect("a window");
        let all: Vec<(&str, &str, &str)> = s.spots.iter().map(|x| (x.kind.as_str(), x.name.as_str(), x.value.as_str())).collect();
        assert_eq!(all, [("botão", "Salvar", ""), ("campo", "", "Pão"), ("campo", "Chave", ""), ("caixa", "Fixar", ""), ("texto", "Falta o leite", "")]);
        assert_eq!((s.spots[0].off, s.spots[0].place), (true, Area { x: 10, y: 20, w: 80, h: 24 }));
        assert_eq!((s.spots[2].secret, s.spots[3].mark.as_deref()), (true, Some("marcada")));
        assert_eq!(s.focus.as_ref().map(|f| f.value.as_str()), Some("Pão"));
        assert_eq!((s.sides.len(), s.sides[0].title.as_str(), s.others), (1, "Aviso", vec!["Mapas".to_owned()]));
    }

    #[test]
    fn a_private_window_is_never_asked_for() {
        let (mut m, did) = mac(|_, _| Ok(SHELL.to_owned()));
        let s = m.look("").expect("a window");
        assert!(s.shut.is_some() && s.title.is_empty() && m.target.is_none());
        assert_eq!((*did.borrow()).clone(), ["quem|"]);
        // A page of a bank is known by its address.
        let page = r#""coisas":[{"role":"AXWebArea","name":"","page":"https://www.nubank.com.br/x","path":"0"},"#;
        let (mut m, _) = mac(move |what, _| Ok(if what == "quem" { WHO.to_owned() } else { ALL.replacen("\"coisas\":[", page, 1) }));
        let s = m.look("").expect("a window");
        assert!(s.shut.is_some() && s.spots.is_empty() && m.seen.is_empty());
    }

    #[test]
    fn what_goes_wrong_is_said() {
        let (mut m, _) = mac(|_, _| Err(Trouble::Said("execution error: (-25211)".to_owned())));
        assert_eq!(m.look("").err().as_deref(), Some(DENIED));
        assert_eq!(mac(|_, _| Ok("oi".to_owned())).0.look("").err().as_deref(), Some(ODD));
        let (mut m, _) = mac(|what, _| Ok(if what == "quem" { WHO.to_owned() } else { ALL.replace("\"Notas\"", "\"Mapas\"") }));
        assert_eq!(m.look("").err().as_deref(), Some(MOVED));
    }

    #[test]
    fn acts_on_what_was_seen() {
        let (mut m, did) = notes(r#"{"r":"ok","tem":"-e $(ls)"}"#);
        m.look("").expect("a window");
        did.borrow_mut().clear();
        assert_eq!((m.click(3, Click::Once), m.click(1, Click::Once), m.click(5, Click::Once)), (Ok(()), Ok(()), Ok(())));
        assert_eq!((m.write(1, "-e $(ls)"), m.scroll(false, 4), m.tap(&["ctrl", "s"])), (Ok(()), Ok(()), Ok(())));
        assert!(matches!(m.write(1, "outra coisa"), Err(Lost::Broken(why)) if why.contains("ficou com")));
        assert_eq!(did.borrow()[..6], [
            "clicar|70|0|Lista da Bia|2|AXCheckBox|Fixar",
            "foco|70|0|Lista da Bia|0/1|AXTextField|",
            "clicar|70|1|Aviso|4/1|AXButton|Agora não",
            "escrever|70|0|Lista da Bia|0/1|AXTextField||-e $(ls)",
            "rolar|70|0|Lista da Bia|-0.20",
            "tecla|70|0|Lista da Bia||s|command down",
        ]);
    }

    /// The one of ALL without the password, whose picture is this one.
    fn album(number: &'static str, wide: usize, high: usize) -> (Mac, Did) {
        let open = ALL.replace("AXSecureTextField", "").replace("Chave", "Cor");
        let (mut m, did) = mac(move |what, _| Ok(match what { "quem" => WHO, "tudo" => &open, "numero" => number, _ => r#"{"r":"ok"}"# }.to_owned()));
        let taken = Rc::clone(&did);
        m.camera = Box::new(move |n| {
            taken.borrow_mut().push(format!("foto {n}"));
            Ok(Picture { wide, high, rgb: vec![9; wide * high * 3] }.png())
        });
        (m, did)
    }

    #[test]
    fn pictures_only_the_window_that_was_seen() {
        const FOUND: &str = r#"{"r":"ok","id":"412"}"#;
        let all = Area { x: 0, y: 0, w: 600, h: 440 };
        // A screen with two points for each one.
        let (mut m, did) = album(FOUND, 1200, 880);
        assert_eq!(m.look("").expect("a window").place, all);
        did.borrow_mut().clear();
        let shot = m.shot("").expect("a picture");
        assert_eq!((shot.area, &shot.png[16..24]), (Some(all), &[0, 0, 4, 176, 0, 0, 3, 112][..]));
        assert_eq!(*did.borrow(), ["70|Lista da Bia|0|0|600|440", "foto 412"]);
        assert!(m.close("", &boxbox_agente::near::TILES).is_ok_and(|p| p.area == Some(all) && p.pngs.iter().flatten().count() == 4));
        // Of another form: it is seen, and not clicked by.
        let (mut m, _) = album(FOUND, 1200, 700);
        m.look("").expect("a window");
        assert!(m.shot("").is_ok_and(|s| s.area.is_none()));
        for (said, why) in [(r#"{"r":"licenca"}"#, BLIND), (r#"{"r":"nao"}"#, UNSURE), (r#"{"r":"ok","id":"-1 x"}"#, ODD), ("oi", ODD)] {
            let (mut m, did) = album(said, 600, 440);
            m.look("").expect("a window");
            assert_eq!(m.shot(""), Err(cannot(why)));
            assert!(!did.borrow().iter().any(|d| d.starts_with("foto")));
        }
        // With a password in it the system is not even asked, and before a look there is no window.
        let (mut m, did) = notes("");
        m.look("").expect("a window");
        did.borrow_mut().clear();
        assert_eq!((m.shot(""), did.borrow().len()), (Err(cannot(HIDDEN)), 0));
        assert_eq!(album(FOUND, 1, 1).0.shot(""), Err(Lost::Changed));
    }

    #[test]
    fn clicks_on_a_point_by_what_is_there() {
        let (mut m, did) = album("", 1, 1);
        m.look("").expect("a window");
        did.borrow_mut().clear();
        assert_eq!((m.point((50, 30), Click::Once), m.point((300, 200), Click::Right), m.point((601, 2), Click::Once)), (Ok(()), Ok(()), Err(Lost::Changed)));
        assert_eq!(*did.borrow(), [
            "ponto|70|0|Lista da Bia|0/0|AXButton|Salvar|50|30|clicar|0 0 600 440",
            "ponto|70|0|Lista da Bia||||300|200|direito|0 0 600 440",
        ]);
        let (mut m, _) = notes(r#"{"r":"nao"}"#);
        m.look("").expect("a window");
        assert!(matches!(m.point((300, 200), Click::Once), Err(Lost::Broken(why)) if why.contains("nesse ponto")));
        m.seen[2].place = Area { x: 290, y: 190, w: 20, h: 20 };
        assert_eq!(m.point((300, 200), Click::Once), Err(cannot(SECRET)));
    }

    #[test]
    fn the_folder_of_the_picture_goes_away() {
        let folder = Folder::new().expect("a folder");
        let path = folder.0.clone();
        std::fs::write(path.join("janela.png"), "x").expect("a file");
        #[cfg(unix)]
        assert_eq!(std::os::unix::fs::PermissionsExt::mode(&std::fs::metadata(&path).expect("it is there").permissions()) & 0o777, 0o700);
        drop(folder);
        assert!(!path.exists());
    }

    #[test]
    fn what_cannot_be_done_is_said() {
        let (mut m, did) = notes(r#"{"r":"nao"}"#);
        m.look("").expect("a window");
        did.borrow_mut().clear();
        assert!(matches!(m.click(3, Click::Twice), Err(Lost::Broken(why)) if why.contains("Fixar")));
        assert_eq!(did.borrow().len(), 1);
        // A password is not even tried.
        assert_eq!((m.write(2, "x"), did.borrow().len()), (Err(cannot(SECRET)), 1));
        assert!(m.write(3, "x").is_err() && m.hold("a").is_err() && did.borrow().len() == 1);
        let (mut m, _) = notes(r#"{"r":"mudou"}"#);
        m.look("").expect("a window");
        assert_eq!(m.click(3, Click::Once), Err(Lost::Changed));
    }

    /// The person went to the terminal to answer: the work goes on in the window it was in.
    #[test]
    fn an_answer_in_the_terminal_does_not_change_the_window() {
        let turn = Rc::new(RefCell::new(0));
        let (mut m, _) = mac(move |what, words| {
            *turn.borrow_mut() += 1;
            Ok(match what { "quem" if words[1].is_empty() && *turn.borrow() > 2 => SHELL, "quem" => WHO, _ => ALL }.to_owned())
        });
        assert_eq!(m.look("").expect("a window").title, "Lista da Bia");
        assert_eq!(m.look("").expect("the same window").title, "Lista da Bia");
    }

    /// In a real Mac: what does not need the permission of the person.
    #[test]
    fn what_was_copied_and_what_is_installed() {
        if !cfg!(target_os = "macos") {
            return;
        }
        let mut m = Mac::new(&Stop::default());
        let was = m.clips().expect("a number");
        let script = "function run(argv) { var a = Application.currentApplication(); a.includeStandardAdditions = true; a.setTheClipboardTo(argv[0]); }";
        tool(TOOL, &["-l", "JavaScript", "-e", script, "pão da Bia"], &[], 25, Stop::default().flag()).expect("it is copied");
        assert!(m.clips().is_some_and(|n| n > was));
        assert_eq!(m.clip().as_deref(), Some("pão da Bia"));
        assert!(m.installed().0.iter().any(|n| n == "Calculator") && m.installed().0.iter().any(|n| n == "calculadora"));
    }

    #[test]
    fn shortcuts_as_a_mac_has_them() {
        let as_ = |keys: &str, app| shortcut(&keys.split('+').collect::<Vec<_>>(), app).map(|(c, k, u)| format!("{c}{k} {}", u.join(",")));
        assert_eq!(as_("ctrl+shift+t", "Safari").as_deref(), Some("t command down,shift down"));
        assert_eq!((as_("enter", "Notas").as_deref(), as_("ctrl+left", "Notas").as_deref()), (Some("36 "), Some("123 option down")));
        assert_eq!((as_("ctrl+tab", "Safari").as_deref(), as_("alt+left", "Safari").as_deref()), (Some("48 control down"), Some("[ command down")));
        for keys in ["win+d", "ctrl+shift+q", "ctrl+h", "alt+a", "alt+f4", "mute", "ctrl"] {
            assert_eq!(as_(keys, "Notas"), None, "{keys}");
        }
        assert!(as_("delete", "Finder").is_none() && as_("ctrl+backspace", "Finder").is_none() && as_("delete", "Notas").is_some());
    }
}
