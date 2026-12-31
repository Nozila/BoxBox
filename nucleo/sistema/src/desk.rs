//! The windows of Windows, and what is inside of them as each program describes it to screen readers. Here it is only asked and
//! done; what may be done is decided by who calls. Every place is in real points of the screen, whatever the scale of each screen.
#[cfg(windows)]
#[macro_use]
#[path = "desk/com.rs"]
mod com;
#[cfg(windows)]
#[path = "desk/clip.rs"]
mod clip;
#[cfg(windows)]
#[path = "desk/hand.rs"]
mod hand;
#[cfg(windows)]
#[path = "desk/picture.rs"]
mod picture;
#[cfg(windows)]
#[path = "desk/shell.rs"]
mod shell;
#[cfg(windows)]
#[path = "desk/sound.rs"]
mod sound;
#[cfg(windows)]
#[path = "desk/tree.rs"]
mod tree;
#[cfg(windows)]
#[path = "desk/windows.rs"]
mod windows;
#[cfg(windows)]
pub use sound::{loud, Sound};
#[cfg(windows)]
pub use windows::{running, Desk};
#[cfg(any(windows, test))]
mod kept;

#[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
pub struct Place {
    pub x: i32,
    pub y: i32,
    pub w: i32,
    pub h: i32,
}

/// An open window.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Window {
    pub id: u64,
    pub title: String,
    /// The file of its program, without the ".exe".
    pub app: String,
    pub process: u32,
    /// It is only in the taskbar.
    pub small: bool,
    pub place: Place,
}

/// One thing of a window. None is what the program does not offer.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Thing {
    /// The number that Windows gives to buttons, fields and so on: 50000 is a button.
    pub kind: i32,
    pub name: String,
    pub help: String,
    /// Of a password it is never asked.
    pub value: Option<String>,
    /// The value cannot be changed.
    pub fixed: bool,
    pub secret: bool,
    pub off: bool,
    /// It is out of what shows.
    pub away: bool,
    pub focus: bool,
    pub place: Place,
    pub press: bool,
    pub on: Option<bool>,
    pub chosen: Option<bool>,
    pub unfolded: Option<bool>,
    /// A command of an old menu of Windows, that only answers after the box that it opens is closed.
    pub old: bool,
}

/// A program that can be opened, as the Start menu or the desktop shows it.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Shortcut {
    pub name: String,
    /// What Windows calls it in the Start menu, or the file of the shortcut in the desktop.
    pub id: String,
    /// Only for the ones of the desktop: where it leads, "" when it does not say.
    pub leads: Option<String>,
}

/// How a thing is used without the mouse.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Way {
    Press,
    Turn,
    Choose,
    Unfold,
    Fold,
}

/// What has the keyboard now.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Focus {
    pub secret: bool,
    /// None when it does not tell, or when it is a password.
    pub value: Option<String>,
}
