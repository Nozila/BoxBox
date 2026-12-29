//! The front window of a Mac, as the programs describe it to screen readers. It is read through `osascript`, that comes with
//! the system, and only after the person let it in the settings of the Mac, in Privacy, Accessibility.
use crate::screen::{add, closed, private, tool};
use boxbox_agente::json::Json;
use boxbox_guarda::guard::{Area, Sight, Spot};

const TOOL: &str = "/usr/bin/osascript";
const DENIED: &str = "O Mac ainda não deixou eu ler a tela. Libere em Ajustes do Sistema, Privacidade e Segurança, Acessibilidade, e tente de novo.";

/// First only who is in front, and then what is in it: a private window is never read. The value of a password is not asked for.
const SCRIPT: &str = r#"
function run(argv) {
  var se = Application('System Events');
  var p = se.applicationProcesses.whose({ frontmost: true })[0];
  var get = function (f, d) { try { var v = f(); return v === null || v === undefined ? d : v; } catch (e) { return d; } };
  var windows = p.windows;
  var titles = windows.name();
  if (argv[0] === 'quem') return JSON.stringify({ app: p.name(), titulos: titles });
  var until = Date.now() + 12000, all = [], left = 400;
  var walk = function (at, deep, out) {
    if (deep > 25 || left <= 0 || Date.now() > until) return;
    var k = at.uiElements, n = get(function () { return k.length; }, 0);
    if (!n) return;
    var list = function (f) { return get(f, []); };
    var role = list(function () { return k.role(); }), sub = list(function () { return k.subrole(); });
    var name = list(function () { return k.title(); }), says = list(function () { return k.description(); });
    var on = list(function () { return k.enabled(); }), focus = list(function () { return k.focused(); });
    var at_ = list(function () { return k.position(); }), size = list(function () { return k.size(); });
    for (var i = 0; i < n && left > 0; i++) {
      left--;
      var secret = sub[i] === 'AXSecureTextField';
      var valued = /^AX(StaticText|TextField|TextArea|ComboBox|CheckBox|RadioButton|PopUpButton)$/.test(role[i] || '');
      var value = secret || !valued ? '' : get(function () { return k[i].value(); }, '');
      out.push({ role: role[i] || '', sub: sub[i] || '', name: name[i] || says[i] || '', value: String(value).slice(0, 200),
        on: on[i] !== false, focus: focus[i] === true, at: at_[i] || [], size: size[i] || [] });
      walk(k[i], deep + 1, out);
    }
  };
  for (var w = 0; w < titles.length && w < 5; w++) {
    var out = [];
    if (argv.indexOf(String(w)) > 0) walk(windows[w], 0, out);
    all.push({ titulo: titles[w] || '', coisas: out });
  }
  return JSON.stringify({ app: p.name(), janelas: all });
}
"#;

/// One run of the script with these words.
type Ask<'a> = &'a dyn Fn(&[&str]) -> Result<String, String>;

pub fn front(request: &str) -> Result<Sight, String> {
    let ask = |words: &[&str]| {
        let all: Vec<&str> = ["-l", "JavaScript", "-e", SCRIPT].iter().chain(words).copied().collect();
        tool(TOOL, &all, &[], 25)
    };
    read(&ask, request)
}

fn odd() -> String {
    "O Mac respondeu de um jeito que eu não entendi.".to_owned()
}

pub fn read(ask: Ask, request: &str) -> Result<Sight, String> {
    let run = |words: &[&str]| -> Result<Json, String> {
        let said = ask(words).map_err(|e| {
            let denied = ["-1719", "-25211", "-1743", "not allowed", "assistive"].iter().any(|n| e.contains(n));
            if denied { DENIED.to_owned() } else { format!("Não consegui ler a tela deste Mac: {e}") }
        })?;
        Json::read(said.trim()).ok_or_else(odd)
    };
    let who = run(&["quem"])?;
    let app = who.text("app");
    let titles: Vec<&str> = who.get("titulos").map(Json::list).unwrap_or_default().iter().map(|t| t.str().unwrap_or("")).collect();
    if let Some(why) = private(&app, titles.first().unwrap_or(&""), request) {
        return Ok(closed(why));
    }
    let open: Vec<String> = (0..titles.len().min(5)).filter(|i| private(&app, titles[*i], request).is_none()).map(|i| i.to_string()).collect();
    let words: Vec<&str> = ["tudo"].into_iter().chain(open.iter().map(String::as_str)).collect();
    let r = run(&words)?;
    // Another program may have come to the front in between, and nobody looked at who it is.
    let all = r.get("janelas").map(Json::list).unwrap_or_default();
    let same = |i: usize| all.get(i).map(|w| w.text("titulo")) == titles.get(i).map(|t| t.trim().to_owned());
    if r.text("app") != app || !(0..titles.len().min(5)).all(same) {
        return Err("A janela da frente mudou enquanto eu lia. Tente de novo.".to_owned());
    }
    let mut windows = open.iter().filter_map(|i| i.parse::<usize>().ok()).map(|i| window(&app, i, &all[i]));
    let mut s = windows.next().unwrap_or_else(|| Sight { app: app.clone(), ..Sight::default() });
    s.sides = windows.map(|w| Sight { kin: true, ..w }).collect();
    Ok(s)
}

fn window(app: &str, i: usize, w: &Json) -> Sight {
    let mut s = Sight { app: app.to_owned(), title: w.text("titulo"), window: i as u64 + 1, deep: i, ..Sight::default() };
    for x in w.get("coisas").map(Json::list).unwrap_or_default() {
        if let Some(spot) = spot(x) {
            add(&mut s, spot, x.flag("focus") == Some(true));
        }
    }
    s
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
    let secret = sub == "AXSecureTextField";
    let keeps = matches!(kind, "campo" | "lista") && !secret;
    let pair = |n: &str| {
        let l = x.get(n).map(Json::list).unwrap_or_default();
        let at = |i: usize| l.get(i).and_then(Json::number).map_or(0, |v| v as i32);
        (at(0), at(1))
    };
    let ((x_, y), (w, h)) = (pair("at"), pair("size"));
    Some(Spot {
        kind: kind.to_owned(),
        name,
        value: if keeps { value } else { String::new() },
        secret,
        off: x.flag("on") == Some(false),
        mark: mark.map(str::to_owned),
        place: Area { x: x_, y, w, h },
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::RefCell;

    const WHO: &str = r#"{"app":"Notas","titulos":["Lista da Bia","Aviso"]}"#;
    const ALL: &str = r#"{"app":"Notas","janelas":[{"titulo":"Lista da Bia","coisas":[
        {"role":"AXGroup","sub":"","name":"x","value":"","on":true,"focus":false,"at":[],"size":[]},
        {"role":"AXButton","sub":"","name":"Salvar","value":"","on":false,"focus":false,"at":[10,20],"size":[80,24]},
        {"role":"AXTextField","sub":"","name":"","value":"Pão","on":true,"focus":true,"at":[1.5,2],"size":[3,4]},
        {"role":"AXTextField","sub":"AXSecureTextField","name":"Senha","value":"nunca vem","on":true,"focus":false,"at":[],"size":[]},
        {"role":"AXCheckBox","sub":"","name":"Fixar","value":"1","on":true,"focus":false,"at":[],"size":[]},
        {"role":"AXStaticText","sub":"","name":"","value":"Falta o leite","on":true,"focus":false,"at":[],"size":[]}]},
        {"titulo":"Aviso","coisas":[{"role":"AXButton","sub":"","name":"Agora não","value":"","on":true,"focus":false,"at":[],"size":[]}]}]}"#;

    #[test]
    fn reads_the_window_and_the_one_beside() {
        let s = read(&|w| Ok(if w[0] == "quem" { WHO } else { ALL }.to_owned()), "").expect("a window");
        let all: Vec<(&str, &str, &str)> = s.spots.iter().map(|x| (x.kind.as_str(), x.name.as_str(), x.value.as_str())).collect();
        assert_eq!(all, [("botão", "Salvar", ""), ("campo", "", "Pão"), ("campo", "Senha", ""), ("caixa", "Fixar", ""), ("texto", "Falta o leite", "")]);
        assert_eq!((s.spots[0].off, s.spots[0].place), (true, Area { x: 10, y: 20, w: 80, h: 24 }));
        assert_eq!((s.spots[2].secret, s.spots[3].mark.as_deref()), (true, Some("marcada")));
        assert_eq!(s.focus.as_ref().map(|f| f.value.as_str()), Some("Pão"));
        assert_eq!((s.sides.len(), s.sides[0].title.as_str()), (1, "Aviso"));
    }

    #[test]
    fn a_private_window_is_never_asked_for() {
        let asked = RefCell::new(0);
        let ask = |_: &[&str]| {
            *asked.borrow_mut() += 1;
            Ok(r#"{"app":"Terminal","titulos":["bia"]}"#.to_owned())
        };
        let s = read(&ask, "").expect("a window");
        assert!(s.shut.is_some() && s.title.is_empty());
        assert_eq!(*asked.borrow(), 1);
    }

    #[test]
    fn what_goes_wrong_is_said() {
        assert_eq!(read(&|_| Err("execution error: (-25211)".to_owned()), "").err().as_deref(), Some(DENIED));
        assert_eq!(read(&|_| Ok("oi".to_owned()), "").err(), Some(odd()));
        let other = ALL.replace("\"Notas\"", "\"Mapas\"");
        assert!(read(&|w| Ok(if w[0] == "quem" { WHO.to_owned() } else { other.clone() }), "").is_err());
    }
}
