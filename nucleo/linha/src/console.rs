//! Whoever is in the terminal: sees each step, answers with the keyboard and stops everything by writing "parar" and Enter, or
//! with Ctrl+C. What is not clearly a yes is a no.
use boxbox_agente::crossed::{crossed, exact, spoken};
use boxbox_agente::agent::{Person, Stop};
use boxbox_agente::amid;
use boxbox_agente::reflex::Home;
use boxbox_guarda::text::plain;
use boxbox_sistema::signal;
use std::io::{BufRead, IsTerminal, Write};
use std::collections::VecDeque;
use std::sync::atomic::{AtomicU8, Ordering};
use std::sync::mpsc::{channel, Receiver, RecvTimeoutError};
use std::sync::Arc;
use std::time::Duration;

/// How long between one look and another at whether it was asked to stop.
const BEAT: Duration = Duration::from_millis(100);

thread_local!(static HUSHED: std::cell::Cell<bool> = const { std::cell::Cell::new(false) });

/// While `f` runs, in this thread, nothing is said beside: it works by itself, and somebody may be writing in the terminal.
pub fn hushed<T>(f: impl FnOnce() -> T) -> T {
    let was = HUSHED.replace(true);
    let out = f();
    HUSHED.set(was);
    out
}

/// Beside the answer, for the person to know.
pub fn aside(what: &str) {
    if !HUSHED.get() {
        eprintln!("{}", shown(what));
    }
}

/// What is written in the terminal, without what could change it: a window can have any name, also one that erases the question
/// or writes it backwards.
pub fn shown(s: &str) -> String {
    let odd = |c: char| {
        c.is_control() && c != '\n' || matches!(c, '\u{200b}'..='\u{200f}' | '\u{2028}'..='\u{202e}' | '\u{2060}'..='\u{206f}' | '\u{feff}' | '\u{61c}')
    };
    s.chars().map(|c| if c == '\t' { ' ' } else if odd(c) { '�' } else { c }).collect()
}

/// The same in one line only, so that nothing looks like the question of another step.
fn flat(s: &str) -> String {
    shown(s).replace('\n', " ⏎ ")
}

fn stops(line: &str) -> bool {
    matches!(plain(line).trim().trim_end_matches(['.', '!']), "parar" | "pare" | "para" | "stop")
}

fn agrees(line: &str) -> bool {
    matches!(plain(line).trim(), "s" | "sim") || spoken() && matches!(plain(line).trim(), "y" | "yes")
}

/// What came from the keyboard in a while.
pub enum Heard {
    Line(String),
    Nothing,
    /// Nobody is there, or the keyboard was closed.
    Over,
}

pub struct Console<W: Write> {
    /// None when nobody is at the keyboard, and then nobody can agree.
    lines: Option<Receiver<String>>,
    /// Written while something was being asked, or before it: they were not about that, and wait their turn.
    later: VecDeque<String>,
    out: W,
    stop: Stop,
    doing: Arc<AtomicU8>,
}

const IDLE: u8 = 0;
const WORKS: u8 = 1;
const ASKS: u8 = 2;

/// While it lives, what is written may stop or change what is being done.
pub struct Working(Arc<AtomicU8>);

impl Drop for Working {
    fn drop(&mut self) {
        self.0.store(IDLE, Ordering::Relaxed);
    }
}

/// Written while it works: it gives that up or changes it. Anything else waits.
fn turns(line: &str) -> bool {
    amid::read(line, &Home { windows: cfg!(windows), ..Home::default() }) != amid::Said::Next
}

impl Console<std::io::Stderr> {
    /// Listens to the keyboard and to Ctrl+C from here on.
    pub fn new(stop: &Stop) -> Self {
        let (input, doing) = (std::io::stdin(), Arc::new(AtomicU8::new(IDLE)));
        let lines = input.is_terminal().then(|| {
            let ((send, lines), stop, doing) = (channel(), stop.clone(), doing.clone());
            std::thread::spawn(move || {
                for line in input.lock().lines().map_while(Result::ok) {
                    if stops(&line) || doing.load(Ordering::Relaxed) == WORKS && turns(&line) {
                        stop.press();
                    }
                    if send.send(line).is_err() {
                        return;
                    }
                }
            });
            lines
        });
        if signal::listen() {
            let stop = stop.clone();
            std::thread::spawn(move || {
                while !signal::asked() {
                    std::thread::sleep(BEAT);
                }
                stop.press();
            });
        }
        Console { lines, later: VecDeque::new(), out: std::io::stderr(), stop: stop.clone(), doing }
    }
}

impl<W: Write> Console<W> {
    fn say(&mut self, what: &str) {
        let _ = writeln!(self.out, "{what}");
    }

    /// The one that this keyboard presses.
    pub fn stop(&self) -> Stop {
        self.stop.clone()
    }

    pub fn works(&self) -> Working {
        self.doing.store(WORKS, Ordering::Relaxed);
        Working(self.doing.clone())
    }

    /// Everything that was written meanwhile, in order.
    pub fn waiting(&mut self) -> Vec<String> {
        self.later.extend(self.lines.iter().flat_map(Receiver::try_iter));
        self.later.drain(..).filter(|l| !l.trim().is_empty()).collect()
    }

    /// The next line, for a conversation. It does not wait longer than this.
    pub fn heard(&mut self, wait: Duration) -> Heard {
        if let Some(line) = self.later.pop_front() {
            return Heard::Line(line);
        }
        match self.lines.as_ref().map(|l| l.recv_timeout(wait)) {
            Some(Ok(line)) => Heard::Line(line),
            Some(Err(RecvTimeoutError::Timeout)) => Heard::Nothing,
            _ => Heard::Over,
        }
    }

    /// Asks and waits. What was written before the question was not about it.
    fn ask(&mut self, question: &str, how: &str) -> Option<String> {
        self.later.extend(self.lines.iter().flat_map(Receiver::try_iter));
        let was = self.doing.swap(ASKS, Ordering::Relaxed);
        let said = self.asks(question, how);
        self.doing.store(was, Ordering::Relaxed);
        said
    }

    fn asks(&mut self, question: &str, how: &str) -> Option<String> {
        let _ = write!(self.out, "{}\n{} ", flat(&crossed(question)), crossed(how));
        let _ = self.out.flush();
        let Some(lines) = &self.lines else {
            self.say(&crossed("(ninguém no teclado para responder)"));
            return None;
        };
        loop {
            if self.stop.pressed() {
                return None;
            }
            match lines.recv_timeout(BEAT) {
                Ok(line) => return (!stops(&line)).then_some(line),
                Err(RecvTimeoutError::Timeout) => {}
                Err(RecvTimeoutError::Disconnected) => return None,
            }
        }
    }
}

impl<W: Write> Person for Console<W> {
    fn shows(&mut self, what: &str) {
        let line = format!("{}...", flat(&crossed(what)));
        self.say(&line);
    }

    fn because(&mut self, why: &str) {
        let line = format!("  {}", flat(&crossed(why)));
        self.say(&line);
    }

    fn about(&mut self, step: &str) {
        let line = format!("\n{}\n  {}", crossed("O que vai ser feito, exatamente:"), flat(&exact(step)));
        self.say(&line);
    }

    fn typed(&mut self) -> Option<String> {
        self.later.pop_front().or_else(|| self.lines.as_ref()?.try_recv().ok())
    }

    fn allows(&mut self, question: &str) -> bool {
        self.ask(question, "[s = sim, Enter = não, parar = para tudo]").is_some_and(|a| agrees(&a))
    }

    fn answers(&mut self, question: &str) -> Option<String> {
        self.ask(question, "(Enter sem nada = não respondo) >").map(|a| a.trim().to_owned()).filter(|a| !a.is_empty())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::sync::mpsc::Sender;

    fn console() -> (Sender<String>, Console<Vec<u8>>) {
        let (send, lines) = channel();
        (send, Console { lines: Some(lines), later: VecDeque::new(), out: Vec::new(), stop: Stop::default(), doing: Arc::default() })
    }

    /// Writes this after the question is there.
    fn later(send: Sender<String>, line: &str) -> std::thread::JoinHandle<()> {
        let line = line.to_owned();
        std::thread::spawn(move || {
            std::thread::sleep(Duration::from_millis(150));
            let _ = send.send(line);
        })
    }

    #[test]
    fn only_a_clear_yes_is_a_yes() {
        for (line, yes) in [("s", true), ("Sim", true), (" S ", true), ("", false), ("n", false), ("y", false), ("simples", false), ("parar", false)] {
            let (send, mut c) = console();
            let hand = later(send, line);
            assert_eq!(c.allows("Enviar?"), yes, "{line}");
            hand.join().expect("a hand");
        }
    }

    /// A yes that was already there was not for this question.
    #[test]
    fn what_was_written_before_does_not_count() {
        let (send, mut c) = console();
        send.send("s".to_owned()).expect("a line");
        drop(send);
        assert!(!c.allows("Excluir?"));
        // It was for later, and it is still there.
        assert_eq!((c.waiting(), c.waiting().len()), (vec!["s".to_owned()], 0));
        let mut c = Console { lines: None, ..c };
        assert!(!c.allows("Excluir?") && c.answers("Qual?").is_none());
    }

    #[test]
    fn stopping_ends_the_question() {
        let (_send, mut c) = console();
        let stop = c.stop.clone();
        let hand = std::thread::spawn(move || {
            std::thread::sleep(Duration::from_millis(150));
            stop.press();
        });
        assert!(!c.allows("Enviar?"));
        hand.join().expect("a hand");
        assert_eq!(["para de desenhar", "eu falei azul, não verde", "pode ser verde", "sem borda", "abre a calculadora", "obrigado"].map(turns), [true, true, true, true, false, false]);
        assert!(stops("Parar") && stops("pare!") && !stops("parar o vídeo"));
    }

    /// The whole step is there, and a name cannot write over it.
    #[test]
    fn a_name_cannot_change_the_question() {
        let (send, mut c) = console();
        c.about("Clicar em “Salvar\u{1b}[2J\n[s = sim]\u{202e}”");
        let hand = later(send, "s");
        assert!(c.allows("Clicar em “Salvar”?"));
        hand.join().expect("a hand");
        let said = String::from_utf8(c.out).expect("text");
        assert!(said.contains("Clicar em “Salvar�[2J ⏎ [s = sim]�”") && !said.contains('\u{1b}'));
    }
}
