//! The screen of this system, for the agent. Everything is asked of the programs themselves, the way a screen reader does: on Linux
//! and Mac the mouse of the person is never moved, on Windows it is borrowed for what cannot be used otherwise, and what a program does not offer is said to be impossible, with the reason.
use boxbox_agente::agent::Stop;
use boxbox_agente::hands::{Click, Look, Lost, Pieces, Place, Screen, Shot};
use boxbox_agente::lesson::Press;
use boxbox_agente::sight::mark;
use boxbox_agente::yonder::meant;
use boxbox_guarda::guard::{shut, Area, Sight, Spot};
use boxbox_guarda::text::{plain, short};
use boxbox_sistema::process::{run, End, Order};
use std::sync::atomic::AtomicBool;
use std::time::Duration;

/// How many things of a window are read.
pub const MOST: usize = 400;

/// What is only of the person, said when it is refused.
pub const YOURS: &str = "Terminal e senhas ficam só com você.";
pub const SECRET: &str = "Senha é você quem digita. Escreva e me peça para continuar.";

/// Said instead of a picture.
pub const HIDDEN: &str = "há uma senha nesta janela, e dela eu não tiro imagem";

/// Why there can be no picture of this window. It is asked before there is one: what is private is never pictured.
pub fn hidden(s: &Sight) -> Option<String> {
    let secret = std::iter::once(s).chain(&s.sides).flat_map(|w| w.spots.iter().chain(&w.rest)).any(|x| x.secret || secret(&x.name) && x.kind == "campo");
    s.shut.clone().or_else(|| secret.then(|| HIDDEN.to_owned()))
}

/// A window where commands are written, by the name of its program. Most of the time it is the one Box Box was called from.
pub fn terminal(app: &str) -> bool {
    const IN: [&str; 14] = [
        "terminal", "konsole", "xterm", "alacritty", "ghostty", "wezterm", "tilix", "ptyxis", "terminator", "iterm", "warp",
        "guake", "yakuake", "tilda",
    ];
    const IS: [&str; 7] = ["kitty", "foot", "kgx", "console", "st", "hyper", "rio"];
    let a = plain(app).trim().to_owned();
    let last = a.rsplit('.').next().unwrap_or("");
    IN.iter().any(|n| a.contains(n)) || IS.iter().any(|n| *n == a || *n == last)
}

/// Why this window is not read. The rules of the guard, and the terminals and safes that only exist outside Windows.
pub fn private(app: &str, title: &str, address: &str, request: &str) -> Option<String> {
    const SAFES: [&str; 14] = [
        "keychain", "acesso as chaves", "seahorse", "senhas", "passwords", "kwallet", "keepass", "bitwarden", "1password",
        "polkit", "script editor", "editor de script", "automator", "securityagent",
    ];
    let a = plain(app);
    if terminal(app) || SAFES.iter().any(|n| a.contains(n)) || a.trim() == "secrets" {
        return Some(YOURS.to_owned());
    }
    shut(app, title, address, request, &[])
}

/// A window that is not read says only why.
pub fn closed(why: String) -> Sight {
    Sight { shut: Some(why), ..Sight::default() }
}

/// The same, with how much the request is about it: of a window that is not read, only this is kept.
pub fn barred(why: String, (app, title, address): (&str, &str, &str), request: &str) -> Sight {
    let site = address.split("://").last().unwrap_or("").split(['/', '?', ':']).next().unwrap_or("").trim_start_matches("www.").split('.').next().unwrap_or("");
    Sight { meant: meant(request, app, &format!("{title} {site}")), ..closed(why) }
}

/// From here there is nowhere to go: the screen is locked, or a game is in front.
pub fn stuck(why: &str) -> Sight {
    Sight { stuck: true, ..closed(why.to_owned()) }
}

/// A field that asks for what only the person writes, also when the program does not say that it is a password; and the
/// terminal that some editors have inside.
pub fn secret(name: &str) -> bool {
    let n = plain(name);
    ["senha", "password", "passphrase", "cvv"].iter().any(|w| n.contains(w)) || n.trim_start().starts_with("terminal")
}

/// Puts one more thing in the window. What has no name says nothing, unless it can be written in. Whether it was put.
pub fn add(s: &mut Sight, spot: Spot) -> bool {
    if spot.name.is_empty() && spot.kind != "campo" || s.spots.len() >= MOST {
        return false;
    }
    if !spot.name.is_empty() {
        s.texts.push(spot.name.clone());
    }
    s.spots.push(spot);
    true
}

/// Shortcuts of the system and not of a program: they open a terminal or a box of commands, leave the session or change of
/// window without anybody having looked at it.
pub fn of_system(keys: &[&str]) -> bool {
    let has = |k: &str| keys.contains(&k);
    let key = keys.iter().find(|k| !matches!(**k, "ctrl" | "alt" | "shift" | "win")).copied().unwrap_or("");
    let function = key.len() > 1 && key.starts_with('f') && key[1..].bytes().all(|b| b.is_ascii_digit());
    match (has("win"), has("ctrl"), has("alt")) {
        (true, ..) => !matches!(key, "d" | "up" | "down" | "left" | "right") || has("ctrl") || has("alt"),
        (_, true, true) => function || matches!(key, "t" | "l" | "delete" | "backspace" | "space" | "esc" | "q"),
        (_, _, true) => matches!(key, "tab" | "space" | "f1" | "f2" | "esc"),
        (_, true, _) => matches!(key, "space" | "esc"),
        _ => false,
    }
}

/// Why a tool of the system gave nothing back.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Trouble {
    /// It did not answer in time. What was asked may have happened.
    Late,
    Said(String),
}

impl Trouble {
    pub fn says(self) -> String {
        match self {
            Trouble::Late => "demorou demais para responder".to_owned(),
            Trouble::Said(why) => why,
        }
    }
}

/// Runs a tool of the system by its whole path and gives back what it wrote, or what it complained about.
pub fn tool(program: &str, args: &[&str], gives: &[&str], seconds: u64, stop: &AtomicBool) -> Result<String, Trouble> {
    let mut order = args.iter().fold(Order::new(program), |o, a| o.arg(*a));
    order.time = Duration::from_secs(seconds);
    order.most = 16 << 20;
    order.gives = gives.iter().filter_map(|n| Some(((*n).into(), std::env::var_os(n)?))).collect();
    let told = run(&order, stop).map_err(|e| Trouble::Said(format!("{program}: {e}")))?;
    match told.end {
        End::Itself(Some(0)) => String::from_utf8(told.out).map_err(|_| Trouble::Said(format!("{program}: não é texto"))),
        End::Late => Err(Trouble::Late),
        End::Stopped => Err(Trouble::Said("parei".to_owned())),
        _ => Err(Trouble::Said(String::from_utf8_lossy(&told.err).trim().to_owned())),
    }
}

/// Nothing was done, and this is why.
pub fn cannot(why: impl Into<String>) -> Lost {
    Lost::Broken(why.into())
}

/// What a program does not offer.
pub fn deaf(what: &str, name: &str) -> Lost {
    let name = if name.is_empty() { "isso".to_owned() } else { format!("“{}”", short(name, 60)) };
    cannot(format!("{name} não aceita {what} pela acessibilidade, e eu não mexo no seu mouse. Não fiz nada"))
}

/// What each system knows how to do. A place is the one of a thing of the last look, in the list that the AI reads. Whoever
/// implements it checks that the thing is still the same before touching it.
pub trait Hands {
    fn look(&mut self, request: &str) -> Result<Sight, String>;
    fn click(&mut self, at: usize, how: Click) -> Result<(), Lost>;
    fn write(&mut self, at: usize, text: &str) -> Result<(), Lost>;
    /// Takes one thing to another with the button of the mouse down.
    fn drag(&mut self, _from: usize, _to: usize) -> Result<(), Lost> {
        Err(cannot("arrastar eu ainda não sei neste sistema"))
    }
    /// The picture of the window of the last look. Only for what [`hidden`] already let go.
    fn shot(&mut self, _request: &str) -> Result<Shot, Lost> {
        Err(cannot("ver a imagem de uma janela eu ainda não sei neste sistema"))
    }
    /// The same picture from near, only in these pieces.
    fn close(&mut self, _request: &str, _tiles: &[Area]) -> Result<Pieces, Lost> {
        Err(cannot("ver a imagem de uma janela eu ainda não sei neste sistema"))
    }
    /// Goes through these points of the screen with the button of the mouse down. Both ends have to be of the window of the last look
    /// and of no other.
    fn stroke(&mut self, _line: &[(i32, i32)]) -> Result<(), Lost> {
        Err(cannot("segurar o clique e arrastar pela imagem eu ainda não sei neste sistema"))
    }
    /// Clicks on a point of the screen, that has to be of the window of the last look and of no other.
    fn point(&mut self, _at: (i32, i32), _how: Click) -> Result<(), Lost> {
        Err(cannot("clicar por um ponto da imagem eu ainda não sei neste sistema"))
    }
    /// The mouse stays over a thing, to read what it says about itself. It goes back at the next look.
    fn hover(&mut self, _at: usize) -> Result<(), Lost> {
        Err(Lost::Unable)
    }
    /// How long the longest side of the pictures should be, for an AI that wants them larger than the others do.
    fn wide(&mut self, _most: usize) {}
    /// A whole shortcut.
    fn tap(&mut self, keys: &[&str]) -> Result<(), Lost>;
    fn hold(&mut self, _key: &str) -> Result<(), Lost> {
        Err(cannot("segurar uma tecla eu ainda não sei neste sistema"))
    }
    fn release(&mut self) {}
    fn scroll(&mut self, down: bool, times: u32) -> Result<(), Lost>;
    fn open(&mut self, what: &str) -> Result<(), Lost>;
    /// Works in another window from here on, by a part of its title.
    fn front(&mut self, title: &str) -> Result<(), Lost>;
    fn clips(&mut self) -> Option<u64> {
        None
    }
    fn clip(&mut self) -> Option<String> {
        None
    }
    /// The person is using the mouse or the keyboard now. It answers at once.
    fn busy(&mut self) -> bool {
        false
    }
    /// Where their mouse is and which buttons are down. None: this system does not tell.
    fn pointer(&mut self) -> Option<Press> {
        None
    }
    /// The names of the installed programs, and the browser that opens links.
    fn installed(&self) -> (Vec<String>, Option<String>);
}

/// The hands of this system.
fn system(stop: &Stop) -> Option<Box<dyn Hands>> {
    if cfg!(target_os = "linux") {
        Some(Box::new(crate::linux::Linux::new(stop)))
    } else if cfg!(target_os = "macos") {
        Some(Box::new(crate::mac::Mac::new(stop)))
    } else {
        windows(stop)
    }
}

#[cfg(windows)]
fn windows(stop: &Stop) -> Option<Box<dyn Hands>> {
    Some(Box::new(crate::windows::Windows::new(stop)))
}

#[cfg(not(windows))]
fn windows(_: &Stop) -> Option<Box<dyn Hands>> {
    None
}

/// The screen of now, for the agent.
pub struct Reader {
    system: Option<Box<dyn Hands>>,
    request: String,
    turn: u64,
    /// The last look.
    seen: Sight,
    /// Without it, it only looks.
    acts: bool,
}

impl Reader {
    /// It looks, and every action is answered with [`Lost::Unable`].
    pub fn new(request: &str, stop: &Stop) -> Reader {
        Reader { system: system(stop), request: request.to_owned(), turn: 0, seen: Sight::default(), acts: false }
    }

    /// The same, that also acts.
    pub fn acting(self) -> Reader {
        Reader { acts: true, ..self }
    }

    /// The same, for this request.
    pub fn about(self, request: &str) -> Reader {
        Reader { request: request.to_owned(), ..self }
    }

    /// The same, with pictures of this size.
    pub fn wide(mut self, most: usize) -> Reader {
        if let Some(system) = self.system.as_mut() {
            system.wide(most);
        }
        self
    }

    pub fn installed(&self) -> (Vec<String>, Option<String>) {
        self.system.as_ref().map(|s| s.installed()).unwrap_or_default()
    }

    fn hands(&mut self) -> Result<&mut dyn Hands, Lost> {
        match self.system.as_deref_mut().filter(|_| self.acts) {
            Some(hands) => Ok(hands),
            None => Err(Lost::Unable),
        }
    }

    /// For what is done on what was seen: a yes is for the screen it was said about.
    fn fresh(&mut self, turn: u64) -> Result<&mut dyn Hands, Lost> {
        let same = turn == self.turn;
        let hands = self.hands()?;
        if same { Ok(hands) } else { Err(Lost::Changed) }
    }

    /// Nothing private is pictured: the window is asked about before, and again after, because it may change in between. A
    /// picture of what became private is thrown away.
    fn pictured<T>(&mut self, turn: u64, take: impl FnOnce(&mut dyn Hands, &str) -> Result<T, Lost>) -> Result<T, Lost> {
        let (request, why) = (self.request.clone(), hidden(&self.seen));
        let hands = self.fresh(turn)?;
        if let Some(why) = why {
            return Err(cannot(why));
        }
        let picture = take(hands, &request)?;
        let was = std::mem::take(&mut self.seen);
        let now = self.look()?.sight;
        if let Some(why) = hidden(&now) {
            return Err(cannot(why));
        }
        // Looking again changed the turn, unless everything is where it was.
        if was.window != now.window || was.place != now.place || was.spots.len() != now.spots.len() || mark(&was) != mark(&now) {
            return Err(Lost::Changed);
        }
        self.turn = turn;
        Ok(picture)
    }

    /// Where there is no picture there is no point either: a window with a password is only used by the names of its things.
    fn aimed(&mut self, turn: u64) -> Result<&mut dyn Hands, Lost> {
        let why = hidden(&self.seen);
        let hands = self.fresh(turn)?;
        match why {
            Some(why) => Err(cannot(why)),
            None => Ok(hands),
        }
    }
}

impl Screen for Reader {
    fn look(&mut self) -> Result<Look, Lost> {
        self.turn += 1;
        let Some(system) = self.system.as_mut() else {
            return Err(cannot("neste sistema eu ainda não sei ler a tela"));
        };
        self.seen = closed(String::new());
        self.seen = system.look(&self.request).map_err(Lost::Broken)?;
        Ok(Look { turn: self.turn, sight: self.seen.clone() })
    }

    fn busy(&mut self) -> bool {
        self.acts && self.system.as_mut().is_some_and(|s| s.busy())
    }

    fn pointer(&mut self) -> Option<Press> {
        self.system.as_mut()?.pointer()
    }

    fn shot(&mut self, turn: u64) -> Result<Shot, Lost> {
        self.pictured(turn, |hands, request| hands.shot(request))
    }

    fn close(&mut self, turn: u64, tiles: &[Area]) -> Result<Pieces, Lost> {
        self.pictured(turn, |hands, request| hands.close(request, tiles))
    }

    fn drag(&mut self, from: Place, to: Place) -> Result<(), Lost> {
        if to.turn != from.turn {
            return Err(Lost::Changed);
        }
        self.fresh(from.turn)?.drag(from.index, to.index)
    }

    fn click(&mut self, at: Place, how: Click) -> Result<(), Lost> {
        self.fresh(at.turn)?.click(at.index, how)
    }

    fn point(&mut self, turn: u64, at: (i32, i32), how: Click) -> Result<(), Lost> {
        self.aimed(turn)?.point(at, how)
    }

    fn hover(&mut self, at: Place) -> Result<(), Lost> {
        self.fresh(at.turn)?.hover(at.index)
    }

    fn stroke(&mut self, turn: u64, line: &[(i32, i32)]) -> Result<(), Lost> {
        self.aimed(turn)?.stroke(line)
    }

    fn write(&mut self, at: Place, text: &str) -> Result<(), Lost> {
        self.fresh(at.turn)?.write(at.index, text)
    }

    fn tap(&mut self, turn: u64, keys: &[&str]) -> Result<bool, Lost> {
        let hands = self.fresh(turn)?;
        if of_system(keys) {
            return Err(cannot("esse atalho é do sistema e fica só com a pessoa. Para trocar de janela use: janela <parte do título>"));
        }
        hands.tap(keys).map(|()| true)
    }

    fn hold(&mut self, turn: u64, key: &str) -> Result<(), Lost> {
        self.fresh(turn)?.hold(key)
    }

    fn release(&mut self) {
        if let Some(system) = self.system.as_mut() {
            system.release();
        }
    }

    fn scroll(&mut self, turn: u64, down: bool, times: u32) -> Result<(), Lost> {
        self.fresh(turn)?.scroll(down, times)
    }

    fn open(&mut self, what: &str) -> Result<(), Lost> {
        self.hands()?.open(what)
    }

    fn front(&mut self, title: &str) -> Result<(), Lost> {
        self.hands()?.front(title)
    }

    fn clips(&mut self) -> Option<u64> {
        self.hands().ok()?.clips()
    }

    fn clip(&mut self) -> Option<String> {
        self.hands().ok()?.clip()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn terminals_and_safes_are_not_read() {
        for app in ["gnome-terminal-server", "org.gnome.Console", "iTerm2", "kitty", "Senhas", "KeePassXC", "Acesso às Chaves"] {
            assert!(private(app, "x", "", "").is_some(), "{app}");
        }
        assert!(private("Firefox", "Nubank - Entrar", "", "").is_some());
        assert!(private("Firefox", "Entrar", "https://nubank.com.br/conta", "").is_some());
        assert_eq!(private("Files", "Documentos", "", ""), None);
        assert!(terminal("Terminal") && !terminal("Senhas") && !terminal("Notas"));
        assert!(secret("Sua senha") && secret("Terminal 1, bash") && !secret("Nome"));
    }

    #[test]
    fn shortcuts_of_the_system_stay_with_the_person() {
        for keys in ["ctrl+alt+t", "alt+f2", "win", "win+r", "ctrl+space", "alt+tab", "ctrl+alt+f3", "ctrl+alt+delete"] {
            assert!(of_system(&keys.split('+').collect::<Vec<_>>()), "{keys}");
        }
        for keys in ["ctrl+s", "alt+left", "f5", "win+down", "ctrl+shift+t", "f", "enter", "alt+f4", "ctrl+alt+s"] {
            assert!(!of_system(&keys.split('+').collect::<Vec<_>>()), "{keys}");
        }
    }

    fn field(name: &str, secret: bool) -> Sight {
        Sight { spots: vec![Spot { kind: "campo".to_owned(), name: name.to_owned(), secret, ..Spot::default() }], ..Sight::default() }
    }

    #[test]
    fn what_is_private_has_no_picture() {
        assert_eq!(hidden(&field("Nome", false)), None);
        assert_eq!(hidden(&closed(YOURS.to_owned())).as_deref(), Some(YOURS));
        for s in [field("Nome", true), field("Sua senha", false), Sight { sides: vec![field("x", true)], ..field("Nome", false) }] {
            assert_eq!(hidden(&s).as_deref(), Some(HIDDEN));
        }
    }

    /// Hands that see these windows, one after the other, and write down each picture that is taken.
    struct Album(Vec<Sight>, std::rc::Rc<std::cell::Cell<usize>>);

    impl Hands for Album {
        fn look(&mut self, _: &str) -> Result<Sight, String> {
            Ok(if self.0.len() > 1 { self.0.remove(0) } else { self.0[0].clone() })
        }
        fn click(&mut self, _: usize, _: Click) -> Result<(), Lost> {
            Err(Lost::Unable)
        }
        fn write(&mut self, _: usize, _: &str) -> Result<(), Lost> {
            Err(Lost::Unable)
        }
        fn shot(&mut self, _: &str) -> Result<Shot, Lost> {
            self.1.set(self.1.get() + 1);
            Ok(Shot { png: vec![1], area: None })
        }
        fn close(&mut self, _: &str, tiles: &[Area]) -> Result<Pieces, Lost> {
            self.1.set(self.1.get() + 1);
            Ok(Pieces { pngs: vec![None; tiles.len()], area: None })
        }
        fn point(&mut self, _: (i32, i32), _: Click) -> Result<(), Lost> {
            Ok(())
        }
        fn stroke(&mut self, _: &[(i32, i32)]) -> Result<(), Lost> {
            Ok(())
        }
        fn tap(&mut self, _: &[&str]) -> Result<(), Lost> {
            Err(Lost::Unable)
        }
        fn scroll(&mut self, _: bool, _: u32) -> Result<(), Lost> {
            Err(Lost::Unable)
        }
        fn open(&mut self, _: &str) -> Result<(), Lost> {
            Err(Lost::Unable)
        }
        fn front(&mut self, _: &str) -> Result<(), Lost> {
            Err(Lost::Unable)
        }
        fn installed(&self) -> (Vec<String>, Option<String>) {
            Default::default()
        }
    }

    #[test]
    fn the_rules_decide_before_the_picture_and_again_after() {
        let go = |all: Vec<Sight>| {
            let taken = std::rc::Rc::default();
            let system: Box<dyn Hands> = Box::new(Album(all, std::rc::Rc::clone(&taken)));
            let mut r = Reader { system: Some(system), request: String::new(), turn: 0, seen: Sight::default(), acts: true };
            let turn = r.look().expect("a look").turn;
            let said = r.shot(turn);
            if said.is_ok() {
                // From near it is the same window, with the same rules.
                assert!(r.close(turn, &[Area::default()]).is_ok_and(|p| p.pngs == [None]) && taken.replace(1) == 2);
                let secret = std::mem::replace(&mut r.seen, field("Nome", true));
                assert_eq!((r.close(turn, &[]), taken.get()), (Err(Lost::Broken(HIDDEN.to_owned())), 1));
                r.seen = secret;
            }
            (said, taken.get(), r.turn == turn)
        };
        let plain = || field("Nome", false);
        let no = |why: &str| Err(Lost::Broken(why.to_owned()));
        assert_eq!(go(vec![plain()]), (Ok(Shot { png: vec![1], area: None }), 1, true));
        assert_eq!(go(vec![field("Nome", true)]), (no(HIDDEN), 0, true));
        assert_eq!(go(vec![closed(YOURS.to_owned())]), (no(YOURS), 0, true));
        assert_eq!(go(vec![plain(), closed(YOURS.to_owned())]), (no(YOURS), 1, false));
        assert_eq!(go(vec![plain(), field("Outro", false)]), (Err(Lost::Changed), 1, false));
        let moved = Sight { place: boxbox_guarda::guard::Area { x: 5, y: 0, w: 90, h: 90 }, ..plain() };
        assert_eq!(go(vec![plain(), moved]), (Err(Lost::Changed), 1, false));
        // A point is of the last look, and of a window that could be pictured.
        let click = |s: Sight, old: u64| {
            let system: Box<dyn Hands> = Box::new(Album(vec![s], std::rc::Rc::default()));
            let mut r = Reader { system: Some(system), request: String::new(), turn: 0, seen: Sight::default(), acts: true };
            let turn = r.look().expect("a look").turn;
            let did = r.point(turn - old, (1, 1), Click::Once);
            assert_eq!(r.stroke(turn - old, &[(1, 1), (9, 9)]), did);
            did
        };
        assert_eq!((click(plain(), 0), click(plain(), 1), click(field("Nome", true), 0)), (Ok(()), Err(Lost::Changed), Err(Lost::Broken(HIDDEN.to_owned()))));
    }

    /// Hands that write down what they were told.
    struct Told(std::rc::Rc<std::cell::RefCell<Vec<String>>>);

    impl Told {
        fn did(&self, what: String) -> Result<(), Lost> {
            self.0.borrow_mut().push(what);
            Ok(())
        }
    }

    impl Hands for Told {
        fn look(&mut self, _: &str) -> Result<Sight, String> {
            Ok(Sight::default())
        }
        fn click(&mut self, at: usize, _: Click) -> Result<(), Lost> {
            self.did(format!("clicar {at}"))
        }
        fn write(&mut self, at: usize, text: &str) -> Result<(), Lost> {
            self.did(format!("escrever {at} {text}"))
        }
        fn drag(&mut self, from: usize, to: usize) -> Result<(), Lost> {
            self.did(format!("arrastar {from} {to}"))
        }
        fn tap(&mut self, keys: &[&str]) -> Result<(), Lost> {
            self.did(keys.join("+"))
        }
        fn scroll(&mut self, _: bool, times: u32) -> Result<(), Lost> {
            self.did(format!("rolar {times}"))
        }
        fn open(&mut self, what: &str) -> Result<(), Lost> {
            self.did(format!("abrir {what}"))
        }
        fn front(&mut self, title: &str) -> Result<(), Lost> {
            self.did(format!("janela {title}"))
        }
        fn installed(&self) -> (Vec<String>, Option<String>) {
            Default::default()
        }
    }

    #[test]
    fn only_looks_until_it_is_let_act_and_only_on_the_last_look() {
        let told = std::rc::Rc::default();
        let make = |acts| Reader { system: Some(Box::new(Told(std::rc::Rc::clone(&told)))), request: String::new(), turn: 0, seen: Sight::default(), acts };
        let mut r = make(false);
        let look = r.look().expect("a look");
        let at = Place { turn: look.turn, index: 2 };
        assert_eq!(r.click(at, Click::Once), Err(Lost::Unable));
        assert_eq!((r.write(at, "x"), r.tap(look.turn, &["a"]), r.open("notas")), (Err(Lost::Unable), Err(Lost::Unable), Err(Lost::Unable)));
        assert_eq!((r.front("x"), r.scroll(look.turn, true, 1), r.hold(look.turn, "a")), (Err(Lost::Unable), Err(Lost::Unable), Err(Lost::Unable)));
        assert_eq!((r.drag(at, at), r.shot(look.turn)), (Err(Lost::Unable), Err(Lost::Unable)));
        assert!(told.borrow().is_empty());

        let mut r = make(true);
        let look = r.look().expect("a look");
        let at = Place { turn: look.turn, index: 2 };
        assert_eq!((r.click(at, Click::Once), r.tap(look.turn, &["ctrl", "s"])), (Ok(()), Ok(true)));
        assert!(matches!(r.tap(look.turn, &["alt", "f2"]), Err(Lost::Broken(_))));
        assert_eq!(r.drag(at, Place { index: 3, ..at }), Ok(()));
        assert_eq!(r.drag(at, Place { turn: 0, index: 3 }), Err(Lost::Changed));
        let _ = r.look();
        assert_eq!((r.click(at, Click::Once), r.tap(look.turn, &["enter"])), (Err(Lost::Changed), Err(Lost::Changed)));
        assert_eq!(*told.borrow(), ["clicar 2", "ctrl+s", "arrastar 2 3"]);
    }
}
