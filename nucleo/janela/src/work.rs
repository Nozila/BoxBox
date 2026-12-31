//! What touches the disk, away from the window: one order at a time, and once in a while a look at whether somebody else wrote in the
//! same file. The window never waits for this.
use boxbox_agente::chat::{heard, rules};
use boxbox_agente::clock::Moment;
use boxbox_agente::diary::Diary;
use boxbox_agente::lang::{en, t};
use boxbox_agente::today::{act, buy, today, unnote, Post, Today};
use boxbox_agente::english;
use boxbox_linha::book::Book;
use boxbox_linha::home;
use std::sync::mpsc::{Receiver, RecvTimeoutError};
use std::time::{Duration, Instant, SystemTime, UNIX_EPOCH};

pub enum Order {
    Look,
    Say(String),
    Put(String),
    Act(Box<Post>),
    Buy(String),
    Clear,
    Unnote(String),
}

/// What goes to the window: the page, when it is another one, and what he answered.
pub struct News {
    pub page: Option<Result<Today, String>>,
    pub answer: Option<String>,
}

/// The hour here. On Linux and on the Mac the zone is asked of another program, so it is not asked at every second.
struct Clock {
    zone: i64,
    asked: Instant,
}

impl Clock {
    fn new() -> Clock {
        Clock { zone: home::zone(), asked: Instant::now() }
    }

    fn now(&mut self) -> Moment {
        if self.asked.elapsed() > Duration::from_secs(600) {
            *self = Clock::new();
        }
        let s = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| i64::try_from(d.as_secs()).unwrap_or(0));
        Moment::since(s + self.zone)
    }
}

fn says(what: &str, d: &mut Diary, now: Moment, book: &Book) -> String {
    let what = heard(what);
    let turned = if en() { english::turn(&what) } else { None };
    let found = rules(turned.as_deref().unwrap_or(&what), d, now, &|| book.old());
    found.unwrap_or_else(|| t("Isso eu ainda não faço por esta janela. No terminal, boxbox-linha conversa responde."))
}

/// Does it and tells what came of it. The words of an error are ready for the person.
fn does(order: Order, book: &Book, now: Moment) -> Option<String> {
    let done = match order {
        Order::Look => return None,
        Order::Say(what) => book.edit(|d| Some(says(&what, d, now, book))),
        Order::Put(what) => book.edit(|d| rules(&format!("põe {what} na lista"), d, now, &Vec::new)),
        Order::Act(p) => book.edit(|d| act(d, &p)).map(|_| None),
        Order::Buy(name) => book.edit(|d| buy(d, &name)).map(|_| None),
        Order::Clear => book.edit(|d| rules("limpa a lista", d, now, &Vec::new)),
        Order::Unnote(note) => book.edit(|d| unnote(d, &note)).map(|_| None),
    };
    done.unwrap_or_else(Some)
}

/// Until the window is closed.
pub fn work(book: &Book, orders: &Receiver<Order>, shows: impl Fn(News)) {
    let mut clock = Clock::new();
    let (mut mark, mut kept, mut last) = (None, None::<Result<Diary, String>>, None);
    loop {
        let (answer, asked) = match orders.recv_timeout(Duration::from_secs(1)) {
            Ok(order) => (does(order, book, clock.now()), true),
            Err(RecvTimeoutError::Timeout) => (None, false),
            Err(RecvTimeoutError::Disconnected) => return,
        };
        let now = book.mark();
        if asked || kept.is_none() || now != mark {
            mark = now;
            kept = Some(book.read());
        }
        let page = kept.as_ref().map(|d| d.as_ref().map(|d| today(d, clock.now())).map_err(Clone::clone));
        let page = page.filter(|p| last.as_ref() != Some(p));
        if page.is_some() || answer.is_some() {
            if page.is_some() {
                last.clone_from(&page);
            }
            shows(News { page, answer });
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::sync::mpsc::channel;

    #[test]
    fn what_is_asked_is_done_and_what_another_program_writes_appears() {
        let folder = std::env::temp_dir().join(format!("boxbox-janela-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        std::fs::create_dir_all(&folder).expect("a folder");
        let book = Book::at(&folder);
        let ((order, orders), (tell, news)) = (channel(), channel());
        let of = book.clone();
        let worker = std::thread::spawn(move || work(&of, &orders, |n| drop(tell.send(n))));
        let wait = || news.recv_timeout(Duration::from_secs(20)).expect("news");
        let page = |n: News| n.page.expect("a page").expect("it opens");
        assert!(page(wait()).blank());
        order.send(Order::Say("põe café na lista".to_owned())).expect("sent");
        let n = wait();
        assert_eq!(n.answer.as_deref(), Some("Coloquei café na lista."));
        assert_eq!(page(n).shopping, ["Café"]);
        order.send(Order::Buy("Café".to_owned())).expect("sent");
        assert_eq!(page(wait()).bought, 1);
        order.send(Order::Say("conta uma história".to_owned())).expect("sent");
        assert!(wait().answer.is_some_and(|a| a.contains("boxbox-linha conversa")));
        // The command line, or the program with the window of before.
        book.edit(|d| rules("anota regar a horta", d, home::now(), &Vec::new)).expect("written");
        assert_eq!(page(wait()).notes, ["Regar a horta"]);
        drop(order);
        worker.join().expect("it ends with the window");
        let _ = std::fs::remove_dir_all(folder);
    }
}
