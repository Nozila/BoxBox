//! Touching the things of a window of Linux through their own accessibility actions. Before each one the thing is asked again
//! who it is: what changed since it was looked at is not touched.
use super::wayland::BEHIND;
use super::{first, on, programs, Id, Linux, Seen, ACTIVE, ENABLED, PASSWORD, SENSITIVE, SHOWING};
use crate::screen::{cannot, deaf, private, Trouble, SECRET};
use boxbox_agente::apps;
use boxbox_agente::hands::{Click, Lost};
use boxbox_agente::json::Json;
use boxbox_guarda::guard::browser;
use boxbox_guarda::text::{plain, short};
use std::collections::HashSet;
use std::time::{Duration, Instant};

const KEYBOARD: [&str; 4] =
    ["call", "org.a11y.atspi.Registry", "/org/a11y/atspi/registry/deviceeventcontroller", "org.a11y.atspi.DeviceEventController"];
/// How a key is pressed: `AtspiKeySynthType`.
const DOWN: &str = "0";
const UP: &str = "1";
const SYMBOL: &str = "3";
/// The longest text that goes in one call.
const LONGEST: usize = 100_000;

/// The keys that are in the same place in every keyboard, by the number X gives to them.
const PLACES: [(&str, u32); 19] = [
    ("ctrl", 37), ("shift", 50), ("alt", 64), ("win", 133), ("enter", 36), ("esc", 9), ("tab", 23), ("space", 65),
    ("backspace", 22), ("delete", 119), ("insert", 118), ("home", 110), ("up", 111), ("pageup", 112), ("left", 113),
    ("right", 114), ("end", 115), ("down", 116), ("pagedown", 117),
];
/// The keys by the symbol that they write, whatever the keyboard is.
const SYMBOLS: [(&str, u32); 19] = [
    ("enter", 0xff0d), ("esc", 0xff1b), ("tab", 0xff09), ("space", 0x20), ("backspace", 0xff08), ("delete", 0xffff),
    ("insert", 0xff63), ("home", 0xff50), ("left", 0xff51), ("up", 0xff52), ("right", 0xff53), ("down", 0xff54),
    ("pageup", 0xff55), ("pagedown", 0xff56), ("end", 0xff57), ("volumedown", 0x1008_ff11), ("mute", 0x1008_ff12),
    ("volumeup", 0x1008_ff13), ("playpause", 0x1008_ff14),
];

fn placed(key: &str) -> Option<u32> {
    PLACES.iter().find(|(n, _)| *n == key).map(|(_, code)| *code)
}

fn symbol(key: &str) -> Option<u32> {
    if let Some((_, s)) = SYMBOLS.iter().find(|(n, _)| *n == key) {
        return Some(*s);
    }
    match key.as_bytes() {
        [one] => Some(u32::from(*one)),
        [b'f', n @ ..] => std::str::from_utf8(n).ok()?.parse::<u32>().ok().filter(|n| (1..=12).contains(n)).map(|n| 0xffbd + n),
        _ => None,
    }
}

/// Which of the actions of a thing is this click, or None. The names are the ones of GTK, Qt, Firefox and Chromium.
fn action(kind: &str, how: Click, names: &[String]) -> Option<usize> {
    const PRESS: [&str; 10] = ["click", "press", "jump", "toggle", "check", "uncheck", "select", "switch", "dodefault", "dodefaultaction"];
    const OPEN: [&str; 6] = ["activate", "open", "expand", "collapse", "expandorcontract", "showmenu"];
    let bare: Vec<String> = names.iter().map(|n| plain(n).chars().filter(char::is_ascii_alphanumeric).collect()).collect();
    let one = |all: &[&str]| all.iter().find_map(|a| bare.iter().position(|n| n == a));
    match how {
        // An item is opened by two clicks: one only chooses it.
        Click::Once if kind == "item" => one(&PRESS),
        Click::Once => one(&PRESS).or_else(|| one(&OPEN)),
        Click::Twice => one(&["activate", "open", "doubleclick"]),
        // In a list of choices this is the list itself, and not the menu of the right button.
        Click::Right if kind == "lista" => None,
        Click::Right => one(&["showcontextmenu", "contextmenu", "showmenu", "menu", "popupmenu"]),
    }
}

fn yes(r: &Json) -> bool {
    matches!(first(r), Some(Json::Bool(true)))
}

/// What was asked was done, or may have been: a button that opens a question only answers when the question is over, and the
/// next look tells what came of it.
fn done(r: Result<Json, Trouble>) -> Result<bool, Lost> {
    match r {
        Ok(r) => Ok(yes(&r)),
        Err(Trouble::Late) => Ok(true),
        Err(Trouble::Said(why)) => Err(cannot(format!("o programa não respondeu: {}", short(&why, 120)))),
    }
}

impl Linux {
    pub(super) fn at(&self, at: usize) -> Result<Seen, Lost> {
        self.seen.get(at).cloned().ok_or(Lost::Changed)
    }

    /// The same thing, with the same name, that can be used, in the same window.
    pub(super) fn still(&mut self, s: &Seen) -> Result<(), Lost> {
        self.after_asking(false)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        let window = s.window.name(&*bus).as_deref() == Some(&s.title);
        let shows = window && s.window.states(&*bus).is_some_and(|w| on(w, SHOWING));
        if !shows || s.id.role(&*bus) != Some(s.role) || s.id.name(&*bus).as_deref() != Some(&s.name) {
            return Err(Lost::Changed);
        }
        let states = s.id.states(&*bus).unwrap_or(0);
        if !on(states, SHOWING) || !on(states, ENABLED) && !on(states, SENSITIVE) {
            return Err(Lost::Changed);
        }
        Ok(())
    }

    fn actions(&mut self, id: &Id) -> Result<Vec<String>, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let many = id.property(&*bus, "Action.NActions").and_then(|n| n.number()).unwrap_or(0.0) as usize;
        let name = |i: usize| {
            let r = id.call(&*bus, "Action.GetName", &["i", &i.to_string()]).ok();
            r.as_ref().and_then(first).and_then(Json::str).unwrap_or("").to_owned()
        };
        Ok((0..many.min(12)).map(name).collect())
    }

    /// Does the action with this number.
    fn does(&mut self, id: &Id, which: usize) -> Result<bool, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        done(id.call(&*bus, "Action.DoAction", &["i", &which.to_string()]))
    }

    pub(super) fn press(&mut self, at: usize, how: Click) -> Result<(), Lost> {
        let s = self.at(at)?;
        self.still(&s)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        let once = how == Click::Once;
        let good = if once && s.kind == "campo" {
            done(s.id.call(&*bus, "Component.GrabFocus", &[]))?
        } else if let Some(which) = action(&s.kind, how, &self.actions(&s.id)?) {
            self.does(&s.id, which)?
        } else if once && matches!(s.kind.as_str(), "item" | "aba" | "opção") {
            self.choose_in(&s)?
        } else {
            return Err(deaf(match how { Click::Once => "clique", Click::Twice => "dois cliques", Click::Right => "o botão direito" }, &s.name));
        };
        if good { Ok(()) } else { Err(cannot(format!("“{}” recusou o clique", short(&s.name, 60)))) }
    }

    /// Chooses one of a list or of the tabs, asking for it to whoever holds them.
    fn choose_in(&mut self, s: &Seen) -> Result<bool, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let place = s.id.call(&*bus, "Accessible.GetIndexInParent", &[]).ok();
        let place = place.as_ref().and_then(first).and_then(Json::number).filter(|n| *n >= 0.0);
        let Some(place) = place else { return Err(deaf("clique", &s.name)) };
        let _ = s.parent.call(&*bus, "Selection.ClearSelection", &[]);
        let r = s.parent.call(&*bus, "Selection.SelectChild", &["i", &(place as i32).to_string()]);
        done(r).map_err(|_| deaf("clique", &s.name))
    }

    pub(super) fn fill(&mut self, at: usize, text: &str) -> Result<(), Lost> {
        let s = self.at(at)?;
        if s.role == PASSWORD || crate::screen::secret(&s.name) {
            return Err(cannot(SECRET));
        }
        if s.kind != "campo" || text.len() > LONGEST || text.contains('\0') {
            return Err(cannot("ali não dá para escrever isso"));
        }
        self.still(&s)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        match s.id.call(&*bus, "EditableText.SetTextContents", &["s", text]) {
            Ok(r) if yes(&r) => {}
            Err(Trouble::Late) => {}
            _ => return Err(deaf("texto", if s.name.is_empty() { "Este campo" } else { &s.name })),
        }
        // Some fields change what is written in them, and some only say that they took it.
        let has = s.id.call(&*bus, "Text.GetText", &["ii", "0", "-1"]).ok();
        let has = has.as_ref().and_then(first).and_then(Json::str);
        let same = |a: &str| a.split_whitespace().eq(text.split_whitespace());
        match has {
            Some(has) if !same(has) => Err(cannot(format!("escrevi, mas o campo ficou com “{}”", short(has, 80)))),
            _ => Ok(()),
        }
    }

    // ---- the keyboard

    /// The window that was seen is in front and has the keyboard, and it is not a password that waits for the keys.
    fn listening(&mut self, keys: &[&str]) -> Result<(), Lost> {
        let window = self.target.clone().ok_or(Lost::Changed)?;
        let secret = self.focus.and_then(|i| self.seen.get(i)).is_some_and(|f| f.role == PASSWORD || crate::screen::secret(&f.name));
        if secret && !matches!(keys, ["esc" | "tab"]) {
            return Err(cannot(SECRET));
        }
        self.after_asking(false)?;
        let title = self.seen.first().map(|s| s.title.clone());
        let bus = self.bus().map_err(Lost::Broken)?;
        if title.is_some() && window.name(&*bus) != title {
            return Err(Lost::Changed);
        }
        if !self.keys {
            self.let_in(&window, "")?;
            let asked = self.portal()?.keys().map_err(cannot)?;
            self.after_asking(asked)?;
        }
        if !self.in_front(&window)? {
            let why = if self.keys { "não consegui trazer a janela para a frente, e a tecla iria para outra. Não apertei nada" } else { BEHIND };
            return Err(cannot(why));
        }
        Ok(())
    }

    /// Brings a window to the front, and waits for the desktop to do it.
    pub(super) fn raise(&mut self, window: &Id) -> Result<bool, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        for i in 0..12 {
            if window.states(&*bus).is_some_and(|s| on(s, ACTIVE)) {
                return Ok(true);
            }
            if i == 0 {
                let _ = window.call(&*bus, "Component.GrabFocus", &[]);
            }
            if self.stop.pressed() {
                break;
            }
            std::thread::sleep(Duration::from_millis(80));
        }
        Ok(false)
    }

    fn key(&mut self, code: u32, how: &str) -> Result<(), Lost> {
        if !self.keys {
            let portal = self.portal()?;
            return match how {
                SYMBOL => {
                    let r = portal.symbol(code, true);
                    // It goes up also when nobody knows whether it went down.
                    if portal.symbol(code, false).is_err() && portal.symbol(code, false).is_err() {
                        portal.leave_keys();
                    }
                    r
                }
                // X counts the places of the keys from 8 on, and the kernel from 0.
                _ => portal.place(code - 8, how == DOWN),
            }
            .map_err(cannot);
        }
        let bus = self.bus().map_err(Lost::Broken)?;
        let code = code.to_string();
        let words: Vec<&str> = KEYBOARD.iter().copied().chain(["GenerateKeyboardEvent", "isu", &code, "", how]).collect();
        bus(&words).map(|_| ()).map_err(|e| cannot(format!("o sistema não apertou a tecla: {}", short(&e.says(), 120))))
    }

    pub(super) fn shortcut(&mut self, keys: &[&str]) -> Result<(), Lost> {
        // Enter on something that has an action is that action, also where keys cannot be pressed.
        if !self.keys && matches!(keys, ["enter" | "space"]) {
            if let Some(s) = self.focus.and_then(|i| self.seen.get(i)).cloned() {
                if s.role == PASSWORD || crate::screen::secret(&s.name) {
                    return Err(cannot(SECRET));
                }
                let names = self.actions(&s.id)?;
                if let Some(which) = action(&s.kind, Click::Once, &names) {
                    self.still(&s)?;
                    return self.does(&s.id, which).map(|_| ());
                }
            }
        }
        let (held, last) = keys.split_at(keys.len().saturating_sub(1));
        let unknown = || cannot(format!("não sei apertar {} neste sistema", keys.join("+")));
        let held: Option<Vec<u32>> = held.iter().map(|k| placed(k).filter(|_| matches!(*k, "ctrl" | "alt" | "shift" | "win"))).collect();
        let last = last.first().and_then(|k| symbol(k));
        let (Some(held), Some(last)) = (held, last) else { return Err(unknown()) };
        self.listening(keys)?;
        let all = held.iter().try_for_each(|code| {
            self.held.push(*code);
            self.key(*code, DOWN)
        });
        let r = all.and_then(|()| self.key(last, SYMBOL));
        self.up();
        r
    }

    pub(super) fn down(&mut self, key: &str) -> Result<(), Lost> {
        let Some(code) = placed(key).filter(|_| key != "win") else {
            return Err(cannot("neste sistema eu só seguro setas, espaço, enter, shift e ctrl: as letras mudam de lugar em cada teclado"));
        };
        if self.held.is_empty() {
            self.listening(&[key])?;
        }
        self.held.push(code);
        self.key(code, DOWN)
    }

    /// Lets go of everything, the last one first. There is nobody to tell if it fails, so each one is tried twice.
    pub(super) fn up(&mut self) {
        while let Some(code) = self.held.pop() {
            if self.key(code, UP).is_err() && self.key(code, UP).is_err() && !self.keys {
                // The system lets go of everything when the permission is given back.
                if let Ok(portal) = self.portal() {
                    portal.leave_keys();
                }
            }
        }
    }

    // ---- the window

    pub(super) fn roll(&mut self, down: bool, times: u32) -> Result<(), Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let value = |id: &Id, what: &str| id.property(&*bus, &format!("Value.{what}")).and_then(|v| v.number());
        let mut best: Option<(i32, Id, f64, f64, f64)> = None;
        for bar in self.bars.iter().take(4) {
            let (now, low, high) = (value(&bar.id, "CurrentValue"), value(&bar.id, "MinimumValue"), value(&bar.id, "MaximumValue"));
            let (Some(now), Some(high)) = (now, high) else { continue };
            let (low, tall) = (low.unwrap_or(0.0), super::place(&*bus, &bar.id).map_or(1, |p| p.h));
            if high > low && best.as_ref().is_none_or(|b| tall > b.0) {
                best = Some((tall, bar.id.clone(), now, low, high));
            }
        }
        let Some((_, bar, now, low, high)) = best else {
            // The key does the same where there is no bar to move.
            let page = if down { "pagedown" } else { "pageup" };
            return (0..times.div_ceil(3)).try_for_each(|_| self.shortcut(&[page]));
        };
        // Three lines each time, as the wheel does, or a piece of the way when it is not counted in points.
        let line = if high - low > 200.0 { 60.0 } else { (high - low) * 0.05 };
        let step = line * f64::from(times) * if down { 1.0 } else { -1.0 };
        let to = (now + step).clamp(low, high);
        let words = ["set-property", &bar.own, &bar.path, "org.a11y.atspi.Value", "CurrentValue", "d", &format!("{to:.4}")];
        bus(&words).map(|_| ()).map_err(|_| cannot("a barra de rolagem desta janela não aceita ser movida pela acessibilidade"))
    }

    pub(super) fn bring(&mut self, title: &str) -> Result<(), Lost> {
        let want = plain(title).trim().to_owned();
        let bus = self.bus().map_err(Lost::Broken)?;
        let mut open: Vec<(String, String, Id)> = Vec::new();
        for p in super::programs(&*bus, "") {
            let shown = p.windows.iter().map(|w| &p.nodes[*w]).filter(|w| private(&p.app, &w.name, "", "").is_none());
            open.extend(shown.map(|w| (p.app.clone(), w.name.clone(), w.id.clone())));
        }
        let by = |good: &dyn Fn(&str, &str) -> bool| open.iter().find(|(app, name, _)| good(plain(name).trim(), plain(app).trim()));
        let found = by(&|name, _| name == want).or_else(|| by(&|name, _| name.contains(&want))).or_else(|| by(&|_, app| app.contains(&want)));
        let Some((_, _, id)) = found.filter(|_| !want.is_empty()) else {
            let names: Vec<String> = open.iter().filter(|w| !w.1.is_empty()).take(8).map(|w| short(&w.1, 60)).collect();
            return Err(cannot(format!("não achei uma janela com “{}”. Abertas: {}", short(title, 60), names.join("; "))));
        };
        let id = id.clone();
        // What it does there does not need the window in front; only the keys do, and they ask again.
        self.raise(&id)?;
        (self.target, self.pinned) = (Some(id), true);
        Ok(())
    }

    /// The windows of now, by the name of their programs.
    fn now(&mut self) -> Result<Vec<(String, Id, bool)>, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let all = super::programs(&*bus, "").into_iter();
        Ok(all.flat_map(|p| p.windows.iter().map(|w| (p.app.clone(), p.nodes[*w].id.clone(), p.nodes[*w].is(ACTIVE))).collect::<Vec<_>>()).collect())
    }

    pub(super) fn start(&mut self, what: &str) -> Result<(), Lost> {
        let had: HashSet<Id> = self.now()?.into_iter().map(|w| w.1).collect();
        let name = programs::open(what)?;
        let (from, web) = (Instant::now(), name.is_empty());
        // It works in the window that comes, also when the desktop leaves it behind the terminal.
        while from.elapsed() < Duration::from_secs(15) && !self.stop.pressed() {
            std::thread::sleep(Duration::from_millis(250));
            let now = self.now()?;
            let own = |app: &str| if web { browser(app) } else { apps::find(&name, &[app], None).is_some() || apps::find(app, &[&name], None).is_some() };
            let new = now.iter().find(|w| !had.contains(&w.1));
            // Some programs only show the window they already had.
            let old = || now.iter().find(|w| own(&w.0)).filter(|_| from.elapsed() > Duration::from_secs(3));
            if let Some(w) = new.or_else(old) {
                (self.target, self.pinned) = (Some(w.1.clone()), !w.2);
                return Ok(());
            }
        }
        Err(cannot(format!("pedi para abrir {}, mas nenhuma janela apareceu para eu ler", short(what, 60))))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn each_click_is_the_right_action() {
        let pick = |kind: &str, how, names: &[&str]| action(kind, how, &names.iter().map(|n| (*n).to_owned()).collect::<Vec<_>>());
        assert_eq!(pick("botão", Click::Once, &["SetFocus", "Press"]), Some(1));
        assert_eq!(pick("botão", Click::Once, &["click"]), Some(0));
        assert_eq!(pick("lista", Click::Once, &["ShowMenu"]), Some(0));
        assert_eq!(pick("item", Click::Once, &["expand or contract", "edit", "activate"]), None);
        assert_eq!(pick("item", Click::Twice, &["expand or contract", "edit", "activate"]), Some(2));
        assert_eq!((pick("botão", Click::Twice, &["click"]), pick("botão", Click::Right, &["click"])), (None, None));
        assert_eq!((pick("link", Click::Right, &["jump", "showContextMenu"]), pick("lista", Click::Right, &["ShowMenu"])), (Some(1), None));
        assert_eq!(pick("texto", Click::Once, &[]), None);
    }

    #[test]
    fn keys_have_their_numbers() {
        assert_eq!((symbol("s"), symbol("f5"), symbol("f12"), symbol("enter")), (Some(0x73), Some(0xffc2), Some(0xffc9), Some(0xff0d)));
        assert_eq!((symbol("ctrl"), symbol("f13"), symbol("+")), (None, None, Some(0x2b)));
        assert_eq!((placed("ctrl"), placed("w")), (Some(37), None));
    }
}
