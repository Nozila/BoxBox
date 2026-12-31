//! Who does the tasks whose time has come: one after the other, in a thread of its own, so that an alarm never waits for them. `Work_` of
//! src/Host.cs. The diary is only open to take one and to write what came of it.
use crate::bell::Notice;
use crate::book::Book;
use crate::console::hushed;
use crate::eyes::watch;
use crate::home;
use crate::playing::Games;
use boxbox_agente::agent::Stop;
use boxbox_agente::diary::How;
use boxbox_agente::facts::{bid, rate_at, NO_RATE};
use boxbox_agente::goals::Goal;
use boxbox_agente::lang::{t, within};
use boxbox_agente::page;
use boxbox_agente::post::Came;
use boxbox_agente::talk::lower;
use boxbox_agente::tasks::{Chore, Did, World};
use boxbox_agente::tr;
use boxbox_sistema::turn::{self, Turn};
use std::io::ErrorKind;
use std::path::Path;
use std::sync::mpsc::{channel, Receiver, Sender};
use std::thread::{self, JoinHandle};
use std::time::{Duration, Instant};

/// Held while one is being done, so that two programs never use the screen at once, and whoever opens knows that nobody was cut.
const DOING: &str = "BoxBox.Tarefas";
const PURSUING: &str = "BoxBox.Metas";
const TENDING: &str = "BoxBox.Medida.Linha";
/// From the notice that the screen is going to be used to the first click.
const WARNS: Duration = Duration::from_secs(5);

/// How a task is done: what it needs is made there, in the thread of the tasks.
#[derive(Clone, Copy)]
pub struct Work {
    pub does: fn(&Book, &str, &Stop) -> Did,
    /// Whether it is work on the screen.
    pub acts: fn(&Book, &str) -> bool,
    /// One turn of a goal. True when there is more to do right now.
    pub turns: fn(&Book, &mut Goal, &Stop) -> bool,
    /// A text of the internet.
    pub get: fn(&str, &Stop) -> Result<String, String>,
    /// What came in the e-mail from somebody after the last one that was seen.
    pub mail: fn(&Book, &str, Option<u64>, &Stop) -> Result<Came, String>,
    /// Measures how the AIs of this computer talk, for as long as it may go on.
    pub tends: fn(&(dyn Fn() -> bool + Sync)),
}

pub struct Crew {
    to: Option<(Sender<Chore>, Sender<Goal>)>,
    from: Receiver<Notice>,
    stop: Stop,
    own: Vec<JoinHandle<()>>,
}

/// Nobody is doing one now, here or in another terminal.
pub fn idle(book: &Book) -> bool {
    turn::take(DOING, &book.beside("tarefas"), Duration::ZERO).is_ok()
}

/// The same, for the goals.
pub fn rests(book: &Book) -> bool {
    turn::take(PURSUING, &book.beside("metas"), Duration::ZERO).is_ok()
}

/// Its turn, waited for as long as it takes: another one may be in the middle of a long one. None when it was told to stop.
fn held(name: &str, beside: &Path, stop: &Stop) -> Option<Turn> {
    loop {
        match turn::take(name, beside, Duration::from_secs(1)) {
            Ok(held) => return Some(held),
            Err(e) if e.kind() == ErrorKind::WouldBlock && !stop.pressed() => {}
            Err(_) => return None,
        }
    }
}

/// A thread that takes what comes, one after the other, in the language of the person and saying nothing beside.
fn hand<T: Send + 'static>(book: &Book, stop: &Stop, (name, beside): (&'static str, &'static str), todo: Receiver<T>, each: impl Fn(&Book, T, &Stop) + Send + 'static) -> JoinHandle<()> {
    let (book, stop) = (book.clone(), stop.clone());
    thread::spawn(move || {
        hushed(|| {
            within(home::english(book.folder()), || {
                while let Ok(first) = todo.recv() {
                    let _held = held(name, &book.beside(beside), &stop);
                    let mut next = Some(first);
                    while let Some(c) = next.filter(|_| !stop.pressed()) {
                        each(&book, c, &stop);
                        next = todo.try_recv().ok();
                    }
                }
            });
        });
    })
}

impl Crew {
    pub fn new(book: &Book, work: Work) -> Crew {
        let ((to, todo), (more, far), (tells, from), stop) = (channel(), channel(), channel(), Stop::default());
        let also = tells.clone();
        let (eyes, blink, begins) = (book.clone(), stop.clone(), to.clone());
        let (rest, halt) = (book.clone(), stop.clone());
        let own = vec![
            hand(book, &stop, (DOING, "tarefas"), todo, move |book, c, stop| one(book, c, work, stop, &tells)),
            // Apart, because one can take half an hour, and a task has its hour.
            hand(book, &stop, (PURSUING, "metas"), far, move |book, g, stop| pursue(book, g, work, stop, &also)),
            thread::spawn(move || hushed(|| within(home::english(eyes.folder()), || watch(&eyes, &blink, &begins)))),
            thread::spawn(move || hushed(|| within(home::english(rest.folder()), || tends(&rest, work, &halt)))),
        ];
        Crew { to: Some((to, more)), from, stop, own }
    }

    pub fn takes(&self, (l, goals): (Vec<Chore>, Vec<Goal>)) {
        if let Some((to, more)) = &self.to {
            for c in l {
                let _ = to.send(c);
            }
            for g in goals {
                let _ = more.send(g);
            }
        }
    }

    /// What there is to tell since the last time.
    pub fn told(&self) -> Vec<Notice> {
        self.from.try_iter().collect()
    }
}

impl Drop for Crew {
    /// What was in the middle stays written as begun: whoever opens next tells it.
    fn drop(&mut self) {
        self.stop.press();
        self.to = None;
        for own in self.own.drain(..) {
            let _ = own.join();
        }
    }
}

/// How long the conversation has to be quiet before the AI is asked anything that nobody asked, and how long between two tries.
const QUIET: Duration = Duration::from_secs(600);
const RETRY: Duration = Duration::from_secs(3600);

/// When nobody talks for a while, what is not known of the AIs is measured. The first word of the person ends it.
fn tends(book: &Book, work: Work, stop: &Stop) {
    let (mut mark, mut since, mut wait) = (book.mark(), Instant::now(), QUIET);
    while !stop.pressed() {
        thread::sleep(Duration::from_secs(1));
        let now = book.mark();
        if now != mark {
            (mark, since, wait) = (now, Instant::now(), QUIET);
        } else if since.elapsed() >= wait && idle(book) && rests(book) {
            if let Ok(_mine) = turn::take(TENDING, &book.beside("medida"), Duration::ZERO) {
                (work.tends)(&|| !stop.pressed() && book.mark() == mark);
            }
            (since, wait) = (Instant::now(), RETRY);
        }
    }
}

/// Works on a goal, one turn after the other, writing each one down: closing the program loses at most the turn that was going.
fn pursue(book: &Book, mut g: Goal, work: Work, stop: &Stop, tells: &Sender<Notice>) {
    loop {
        let more = (work.turns)(book, &mut g, stop);
        // Stopped by the program that closes, and not by the person: the turn is not counted, and the next to open goes on.
        if stop.pressed() {
            return;
        }
        let now = home::now();
        if more {
            g.hold(now);
        }
        let kept = book.edit(|d| {
            let mine = g.settle(d);
            if mine && !g.going() {
                d.heard(false, &g.told(), now, &How { apart: true, ..How::default() });
            }
            (mine, d.mode() != "quiet" && !d.asleep(now))
        });
        let Ok((true, loud)) = kept else { return };
        if !g.going() {
            let _ = tells.send(Notice { says: g.told(), loud });
        }
        if !more {
            return;
        }
    }
}

fn one(book: &Book, mut c: Chore, work: Work, stop: &Stop, tells: &Sender<Notice>) {
    let now = home::now();
    let loud = book.read().is_ok_and(|d| d.mode() != "quiet" && !d.asleep(now));
    let coin = |id: &str| (work.get)(&rate_at(id), stop).and_then(|json| bid(&json, id).ok_or_else(|| t(NO_RATE)));
    let page = |at: &str| (work.get)(&if at.contains("://") { at.to_owned() } else { format!("https://{at}") }, stop).map(|html| page::read(&html, 60_000));
    let mail = |who: &str, seen: Option<u64>| (work.mail)(book, who, seen, stop);
    let acts = |todo: &str| (work.acts)(book, todo);
    let does = |todo: &str| {
        if acts(todo) {
            let _ = tells.send(Notice { says: tr!("Hora da tarefa: {}. Vou usar a tela.", lower(todo)), loud });
            thread::sleep(WARNS);
        }
        if stop.pressed() { Did::Later(String::new()) } else { (work.does)(book, todo, stop) }
    };
    let says = c.run(now, Games::here().open(), &World { bid: &coin, page: &page, mail: &mail, acts: &acts, does: &does });
    if stop.pressed() {
        return;
    }
    let kept = book.edit(|d| {
        c.settle(d);
        if let Some(says) = &says {
            d.heard(false, says, home::now(), &How { apart: true, out: c.eye.starts_with("mail|"), ..How::default() });
        }
    });
    let lost = kept.err().map(|why| tr!("Fiz a tarefa, e isso não ficou guardado. {}", why));
    for says in says.into_iter().chain(lost).filter(|s| !s.trim().is_empty()) {
        let _ = tells.send(Notice { says, loud });
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::bell::Bell;
    use boxbox_agente::tasks::{self, Able, Reply};
    use std::time::Instant;

    fn acts(s: &str) -> bool {
        s.to_lowercase().starts_with("abre ")
    }

    /// One that works on the screen, asked for, agreed, and to be done now.
    fn ready(name: &str) -> Book {
        let folder = std::env::temp_dir().join(format!("boxbox-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        // The system of who runs this may be in any language.
        std::fs::create_dir_all(&folder).expect("a folder");
        home::keep_tongue(&folder, "pt").expect("written");
        let (book, now) = (Book::at(&folder), home::now());
        let able = Able { acts: &acts, lacks: &|_, _| None, battery: &|| true, mail: &|| true };
        book.edit(|d| {
            let Some(Reply::Asks(data, _)) = tasks::answer("todo dia às 8h abre o YouTube", d, now, &able) else { panic!("no question") };
            tasks::agreed(d, &data, now);
            tasks::answer("faz a tarefa youtube", d, now, &able).expect("it is there");
        })
        .expect("written");
        book
    }

    fn hears(bell: &mut Bell, crew: &Crew, least: usize) -> Vec<String> {
        let (mut l, from) = (Vec::new(), Instant::now());
        while l.len() < least && from.elapsed() < Duration::from_secs(40) {
            l.extend(bell.look(home::now()).into_iter().map(|n| n.says));
            crew.takes(bell.due());
            l.extend(crew.told().into_iter().map(|n| n.says));
            thread::sleep(Duration::from_millis(50));
        }
        l
    }

    #[test]
    fn a_task_is_done_and_told_once() {
        let book = ready("turma");
        let work = Work { does: |_, todo, _| Did::Acted(format!("Pronto, {todo}.")), acts: |_, todo| acts(todo), turns: |_, _, _| false, get: |_, _| Err("sem internet".to_owned()), mail: |_, _, _, _| Err(String::new()), tends: |_| {} };
        {
            let (mut bell, crew) = (Bell::doing(book.clone()), Crew::new(&book, work));
            assert_eq!(hears(&mut bell, &crew, 2), ["Hora da tarefa: abre o YouTube. Vou usar a tela.", "Fiz “abre o YouTube”: Pronto, Abre o YouTube."]);
            assert!(bell.look(home::now()).is_empty() && bell.due().0.is_empty());
            // It is told a moment before the turn is given back.
            assert!((0..100).any(|_| {
                thread::sleep(Duration::from_millis(50));
                idle(&book)
            }));
        }
        assert!(book.read().expect("read").write().contains("Pronto, Abre o YouTube."));
        // One that only tells takes no task away from who does them.
        let mut plain = Bell::new(book.clone());
        assert!(plain.look(home::now()).is_empty() && plain.next().is_none());
        let _ = std::fs::remove_dir_all(book.folder());
    }

    /// It was closed in the middle: nothing is said to be done, and it is told by the next one.
    #[test]
    fn what_is_cut_stays_as_begun() {
        let book = ready("corte");
        let work = Work {
            does: |_, _, stop| {
                while !stop.pressed() {
                    thread::sleep(Duration::from_millis(20));
                }
                Did::Acted("Não devia dizer.".to_owned())
            },
            acts: |_, todo| acts(todo),
            turns: |_, _, _| false,
            get: |_, _| Err(String::new()),
            mail: |_, _, _, _| Err(String::new()),
            tends: |_| {},
        };
        {
            let (mut bell, crew) = (Bell::doing(book.clone()), Crew::new(&book, work));
            assert_eq!(hears(&mut bell, &crew, 1).len(), 1);
            assert!(!idle(&book));
        }
        // The other test of here has the same turn for a while.
        assert!((0..200).any(|_| {
            thread::sleep(Duration::from_millis(50));
            idle(&book)
        }));
        let later = home::now().plus(120);
        let told = Bell::doing(book.clone()).look(later);
        assert!(told.len() == 1 && told[0].says.starts_with("Parei no meio de “abre o YouTube”"), "{told:?}");
        assert!(!book.read().expect("read").write().contains("Não devia dizer"));
        let _ = std::fs::remove_dir_all(book.folder());
    }
}
