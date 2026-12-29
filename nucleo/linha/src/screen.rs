//! The screen of this system, only to be read. Whatever would act answers that it does not know how: this program never clicks.
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_guarda::guard::{shut, Sight, Spot};
use boxbox_guarda::text::plain;
use boxbox_sistema::process::{run, End, Order};
use std::sync::atomic::AtomicBool;
use std::time::Duration;

/// How many things of a window are read.
pub const MOST: usize = 400;

/// Why this window is not read. The rules of the guard, and the terminals and safes that only exist outside Windows.
pub fn private(app: &str, title: &str, request: &str) -> Option<String> {
    const IN: [&str; 21] = [
        "terminal", "konsole", "xterm", "alacritty", "ghostty", "wezterm", "tilix", "ptyxis", "terminator", "iterm", "warp",
        "keychain", "acesso as chaves", "seahorse", "senhas", "passwords", "kwallet", "keepass", "bitwarden", "1password", "polkit",
    ];
    const IS: [&str; 7] = ["kitty", "foot", "kgx", "console", "st", "hyper", "secrets"];
    let a = plain(app).trim().to_owned();
    let last = a.rsplit('.').next().unwrap_or("");
    if IN.iter().any(|n| a.contains(n)) || IS.iter().any(|n| *n == a || *n == last) {
        return Some("Terminal e senhas ficam só com você.".to_owned());
    }
    shut(app, title, "", request, &[])
}

/// A window that is not read says only why.
pub fn closed(why: String) -> Sight {
    Sight { shut: Some(why), ..Sight::default() }
}

/// Puts one more thing in the window. What has no name says nothing, unless it can be written in.
pub fn add(s: &mut Sight, spot: Spot, focused: bool) {
    if spot.name.is_empty() && spot.kind != "campo" || s.spots.len() >= MOST {
        return;
    }
    if !spot.name.is_empty() {
        s.texts.push(spot.name.clone());
    }
    if focused {
        s.focus = Some(spot.clone());
    }
    s.spots.push(spot);
}

/// Runs a tool of the system by its whole path and gives back what it wrote, or what it complained about.
pub fn tool(program: &str, args: &[&str], gives: &[&str], seconds: u64) -> Result<String, String> {
    let mut order = args.iter().fold(Order::new(program), |o, a| o.arg(*a));
    order.time = Duration::from_secs(seconds);
    order.most = 16 << 20;
    order.gives = gives.iter().filter_map(|n| Some(((*n).into(), std::env::var_os(n)?))).collect();
    let told = run(&order, &AtomicBool::new(false)).map_err(|e| format!("{program}: {e}"))?;
    match told.end {
        End::Itself(Some(0)) => String::from_utf8(told.out).map_err(|_| format!("{program}: não é texto")),
        End::Late => Err(format!("{program}: demorou demais")),
        _ => Err(String::from_utf8_lossy(&told.err).trim().to_owned()),
    }
}

/// How this system reads its front window.
fn read(request: &str) -> Result<Sight, String> {
    if cfg!(target_os = "linux") {
        crate::linux::front(request)
    } else if cfg!(target_os = "macos") {
        crate::mac::front(request)
    } else {
        Err("No Windows quem lê a tela é o programa principal do Box Box.".to_owned())
    }
}

/// The screen of now, for the agent.
#[derive(Debug)]
pub struct Reader {
    request: String,
    turn: u64,
}

impl Reader {
    pub fn new(request: &str) -> Reader {
        Reader { request: request.to_owned(), turn: 0 }
    }
}

impl Screen for Reader {
    fn look(&mut self) -> Result<Look, Lost> {
        self.turn += 1;
        read(&self.request).map(|sight| Look { turn: self.turn, sight }).map_err(Lost::Broken)
    }

    fn click(&mut self, _at: Place, _how: Click) -> Result<(), Lost> {
        Err(Lost::Unable)
    }

    fn write(&mut self, _at: Place, _text: &str) -> Result<(), Lost> {
        Err(Lost::Unable)
    }

    fn hold(&mut self, _turn: u64, _key: &str) -> Result<(), Lost> {
        Err(Lost::Unable)
    }

    fn release(&mut self) {}
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn terminals_and_safes_are_not_read() {
        for app in ["gnome-terminal-server", "org.gnome.Console", "iTerm2", "kitty", "Senhas", "KeePassXC", "Acesso às Chaves"] {
            assert!(private(app, "x", "").is_some(), "{app}");
        }
        assert!(private("Firefox", "Nubank - Entrar", "").is_some());
        assert_eq!(private("Files", "Documentos", ""), None);
    }
}
