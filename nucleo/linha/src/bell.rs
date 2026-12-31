//! What was marked, told when its time comes. The clock is looked at every time and never counted: after the computer slept, what
//! passed is told at once, with the hour it was for.
use crate::book::Book;
use crate::crew::{idle, rests};
use crate::screen::tool;
use boxbox_agente::agent::Stop;
use boxbox_agente::chat::summary;
use boxbox_agente::clock::Moment;
use boxbox_agente::diary::Rung;
use boxbox_agente::goals::{self, Goal};
use boxbox_agente::tasks::{self, Chore};
use std::collections::HashSet;
use std::path::Path;
use std::time::SystemTime;

/// The program with the window rings at the very second. Where there is one, it goes first, and what it takes is not told twice.
const GRACE: i64 = if cfg!(windows) { 3 } else { 0 };

pub struct Bell {
    book: Book,
    grace: i64,
    /// What was already told, in case the disk refuses to forget it.
    rung: HashSet<String>,
    seen: Option<Option<(SystemTime, u64)>>,
    next: Option<Moment>,
    trouble: Option<String>,
    /// The tasks too, and the ones whose time has come. Without who does them, they are not even taken.
    does: bool,
    due: (Vec<Chore>, Vec<Goal>),
    /// When it last looked for one that was cut in the middle.
    woke: Option<Moment>,
}

/// Something to tell the person.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Notice {
    pub says: String,
    /// Not in the hours of silence, nor in the quiet mode.
    pub loud: bool,
}

impl Bell {
    pub fn new(book: Book) -> Bell {
        Bell { book, grace: GRACE, rung: HashSet::new(), seen: None, next: None, trouble: None, does: false, due: (Vec::new(), Vec::new()), woke: None }
    }

    /// The same, for who also does the tasks.
    pub fn doing(book: Book) -> Bell {
        Bell { does: true, ..Bell::new(book) }
    }

    /// The tasks and the goals whose time has come since the last time.
    pub fn due(&mut self) -> (Vec<Chore>, Vec<Goal>) {
        std::mem::take(&mut self.due)
    }

    /// What was being done when the program closed. Looked for once a minute, and only when nobody is doing one.
    fn cut(&mut self, now: Moment) -> Vec<Notice> {
        if !self.does || self.woke.is_some_and(|w| (now.seconds() - w.seconds()).abs() < 60) {
            return Vec::new();
        }
        let (first, alone) = (self.woke.is_none(), !cfg!(windows));
        self.woke = Some(now);
        if self.book.mark().is_some() && first && alone && self.book.read().is_ok_and(|d| goals::left(&d, now).is_some_and(|s| s > 0)) && rests(&self.book) {
            // A goal belongs for a while to who took it, and that one is gone.
            let _ = self.book.edit(|d| goals::wake(d, now));
        }
        if self.book.mark().is_none() || !self.book.read().is_ok_and(|d| tasks::cut(&d, now, alone)) || !idle(&self.book) {
            return Vec::new();
        }
        let told = self.book.edit(|d| (d.mode() != "quiet" && !d.asleep(now), tasks::wake(d, now, alone)));
        told.map_or_else(|_| Vec::new(), |(loud, l)| l.into_iter().map(|says| Notice { says, loud }).collect())
    }

    /// When the next one is, as of the last look.
    pub fn next(&self) -> Option<Moment> {
        self.next
    }

    /// Looks at the clock, and at the diary only when somebody changed it or something has come due.
    pub fn look(&mut self, now: Moment) -> Vec<Notice> {
        let mut told = self.cut(now);
        let mark = self.book.mark();
        if self.seen.is_some_and(|s| s == mark) && self.next.is_none_or(|at| at.plus(self.grace) > now) {
            return told;
        }
        if mark.is_none() {
            (self.seen, self.next) = (Some(None), None);
            return told;
        }
        let (rung, grace, does, due) = (&mut self.rung, self.grace, self.does, &mut self.due);
        let left = self.book.edit(|d| {
            let loud = d.mode() != "quiet" && !d.asleep(now);
            let l = d.check(now, grace, rung);
            told.extend(l.into_iter().map(|r| Notice { says: if let Rung::Says(s) = r { s } else { summary(d, now, None) }, loud }));
            if !does {
                return d.left(now);
            }
            let (l, lost) = tasks::due(d, now, grace);
            due.0.extend(l);
            due.1.extend(goals::due(d, now, grace));
            told.extend(lost.into_iter().map(|says| Notice { says, loud }));
            [d.left(now), tasks::left(d, now), goals::left(d, now)].into_iter().flatten().min()
        });
        match left {
            Ok(left) => {
                (self.next, self.trouble) = (left.map(|s| now.plus(s)), None);
                self.seen = Some(self.book.mark());
            }
            // Said once, and tried again when the file changes or a minute later.
            Err(why) => {
                if self.trouble.as_ref() != Some(&why) {
                    told.push(Notice { says: why.clone(), loud: false });
                    self.trouble = Some(why);
                }
                (self.seen, self.next) = (Some(mark), Some(now.plus(60)));
            }
        }
        told
    }
}

/// The notice of the system, that shows also with the terminal behind other windows. False when there is none.
pub fn show(says: &str, stop: &Stop) -> bool {
    if cfg!(target_os = "macos") {
        let script = ["-e", "on run argv", "-e", "display notification (item 1 of argv) with title \"Box Box\"", "-e", "end run"];
        let args: Vec<&str> = script.into_iter().chain([says]).collect();
        return tool("/usr/bin/osascript", &args, &["HOME", "USER"], 10, stop.flag()).is_ok();
    }
    let program = "/usr/bin/notify-send";
    if !cfg!(target_os = "linux") || !Path::new(program).exists() {
        return false;
    }
    let text = says.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;");
    let needs = ["HOME", "DBUS_SESSION_BUS_ADDRESS", "XDG_RUNTIME_DIR", "DISPLAY", "WAYLAND_DISPLAY"];
    tool(program, &["--app-name=Box Box", "--urgency=critical", "--", "Box Box", &text], &needs, 10, stop.flag()).is_ok()
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::chat::rules;

    #[test]
    fn each_one_rings_once_and_at_its_time() {
        let folder = std::env::temp_dir().join(format!("boxbox-sino-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        let (book, day) = (Book::at(&folder), Moment::new(2026, 12, 30, 9, 12).expect("a day"));
        let (mut bell, mut other) = (Bell { grace: 0, ..Bell::new(book.clone()) }, Bell { grace: 3, ..Bell::new(book.clone()) });
        assert!(bell.look(day).is_empty() && bell.next().is_none());
        let ask = |what: &str, at: Moment| book.edit(|d| rules(what, d, at, &Vec::new)).expect("it is written").expect("a rule");
        ask("timer de 10 minutos", day);
        ask("me lembra de regar em 2 horas", day);
        assert!(bell.look(day.plus(599)).is_empty() && other.look(day.plus(599)).is_empty());
        assert_eq!(bell.next(), Some(day.plus(600)));
        let says = |l: Vec<Notice>| l.into_iter().map(|n| (n.says, n.loud)).collect::<Vec<_>>();
        assert_eq!(says(bell.look(day.plus(600))), [("Acabou o tempo do timer.".to_owned(), true)]);
        // The one that gives way finds nothing left.
        assert!(bell.look(day.plus(601)).is_empty() && other.look(day.plus(603)).is_empty());
        // Put off, and then the computer slept.
        assert_eq!(ask("adia por 5 minutos", day.plus(610)), "Não há nada que tenha tocado para adiar.");
        let late = says(other.look(day.plus(4 * 3600)));
        assert_eq!(late, [("Regar. Era hoje às 11:12.".to_owned(), true)]);
        assert_eq!(ask("soneca", day.plus(4 * 3600)), "Adiei para daqui a 10 minutos.");
        ask("modo discreto", day.plus(4 * 3600));
        assert_eq!(says(bell.look(day.plus(4 * 3600 + 600))), [("Regar.".to_owned(), false)]);
        // The file broke: it is said once, it is not touched, and it goes on when it is whole again.
        std::fs::write(folder.join("conversa.json"), "{quebrado").expect("written");
        let _ = std::fs::remove_file(folder.join("conversa.json.copia"));
        let at = day.plus(5 * 3600);
        assert!(bell.look(at).first().is_some_and(|n| n.says.contains("não mexi nele")) && bell.look(at.plus(120)).is_empty());
        std::fs::write(folder.join("conversa.json"), "{}").expect("written");
        ask("timer de 1 minuto", at.plus(130));
        assert_eq!(bell.look(at.plus(190)).len(), 1);
        let _ = std::fs::remove_dir_all(folder);
    }
}
