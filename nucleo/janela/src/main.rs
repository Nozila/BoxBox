//! Box Box with a window: the page of the day, with what is in conversa.json. It draws and asks; what a sentence means, what is kept and
//! how it is closed on the disk are the same of the command line.
#![windows_subsystem = "windows"]
#![deny(unsafe_code)]

mod photos;
mod work;

/// What the compiler of Slint writes.
#[allow(clippy::all, clippy::pedantic, unsafe_code)]
mod page {
    slint::include_modules!();
}

use boxbox_agente::lang::{self, t};
use boxbox_agente::talk::upper;
use boxbox_agente::today::{From, Post, Today};
use boxbox_linha::book::Book;
use boxbox_linha::home;
use page::{Dia, Idea, Part, Say, Tile};
use slint::{ComponentHandle, ModelRc, SharedString, VecModel};
use std::cell::RefCell;
use std::process::ExitCode;
use std::rc::Rc;
use std::sync::mpsc::{channel, Sender};
use work::{News, Order};

fn model<T: Clone + 'static>(l: Vec<T>) -> ModelRc<T> {
    ModelRc::new(VecModel::from(l))
}

fn shown(p: &Post) -> page::Post {
    let (draws, act) = match p.from {
        From::Event => (0, "Apagar"),
        From::Alarm => (0, "Cancelar"),
        From::Pact => (1, "Feito"),
        From::Chore => (-1, ""),
    };
    page::Post {
        group: p.group.as_str().into(),
        date: p.date.as_str().into(),
        hour: p.hour.as_str().into(),
        title: p.title.as_str().into(),
        note: p.note.as_str().into(),
        late: p.late(),
        whole: p.whole(),
        draws,
        act: if act.is_empty() { SharedString::new() } else { t(act).into() },
    }
}

/// Puts one day in the window.
fn fill(w: &Dia, y: &Today) {
    w.set_day(y.title.as_str().into());
    w.set_has_next(y.next.is_some());
    if let Some(n) = &y.next {
        w.set_big(n.big.as_str().into());
        w.set_left(n.left.as_str().into());
        w.set_next(shown(&n.post));
    }
    w.set_posts(model(y.posts.iter().map(shown).collect()));
    let tile = |x: &boxbox_agente::today::Tile| Tile {
        word: x.word.as_str().into(),
        number: x.number.as_str().into(),
        first: x.first.as_deref().unwrap_or("").into(),
        more: if x.more > 0 { format!("+{}", x.more).into() } else { SharedString::new() },
    };
    w.set_week(model(y.week.iter().map(tile).collect()));
    w.set_shopping(model(y.shopping.iter().map(SharedString::from).collect()));
    let many = |n: usize, one: &str, more: &str| if n == 0 { SharedString::new() } else { format!("{n} {}", t(if n == 1 { one } else { more })).into() };
    w.set_shopping_count(many(y.shopping.len(), "item", "itens"));
    w.set_bought(many(y.bought, "comprado", "comprados"));
    w.set_has_spent(y.spent.is_some());
    if let Some(s) = &y.spent {
        w.set_total(s.total.as_str().into());
        w.set_part(s.part.map_or(-1.0, |p| p as f32));
        w.set_spent_says(s.says.as_str().into());
        w.set_groups(model(s.groups.iter().map(|(name, says, of)| Part { name: name.as_str().into(), says: says.as_str().into(), of: *of as f32 }).collect()));
    }
    w.set_notes(model(y.notes.iter().map(SharedString::from).collect()));
    w.set_blank(y.blank());
    w.set_state(0);
}

/// Of `First_`, in src/DayPage.cs.
const IDEAS: [(&str, [&str; 3]); 3] = [
    ("Para não esquecer", ["Dentista segunda às 15h", "me lembra de pausar em 40 minutos", "fiquei de mandar o contrato sexta"]),
    ("Para a casa", ["põe café e leite na lista", "anota trocar a pasta térmica", "Minhas receitas"]),
    ("Para o bolso", ["gastei 40 no iFood", "Paguei 120 de internet", "Quanto gastei este mês?"]),
];

fn window() -> Result<Dia, slint::PlatformError> {
    let w = Dia::new()?;
    let english = lang::en();
    w.global::<Say>().on_t(move |s| lang::within(english, || t(&s)).into());
    // The letter of the program with the window, where there is one like it. The Mac already has its own.
    w.set_letter(if cfg!(windows) { "Segoe UI Variable Text" } else if cfg!(target_os = "linux") { "Inter" } else { "" }.into());
    let idea = |(head, says): &(&str, [&str; 3])| Idea { head: t(head).into(), says: model(says.iter().map(|s| upper(&t(s)).into()).collect()) };
    w.set_ideas(model(IDEAS.iter().map(idea).collect()));
    Ok(w)
}

/// Every button and field asks the worker. The posts of the page of now are kept here, for the button that is on each one.
fn wire(w: &Dia, orders: &Sender<Order>, page: &Rc<RefCell<Option<Today>>>) {
    let ask = |make: fn(String) -> Order| {
        let to = orders.clone();
        move |s: SharedString| drop(to.send(make(s.into())))
    };
    w.on_say(ask(Order::Say));
    w.on_put(ask(Order::Put));
    w.on_buy(ask(Order::Buy));
    w.on_unnote(ask(Order::Unnote));
    let to = orders.clone();
    w.on_clear(move || drop(to.send(Order::Clear)));
    let to = orders.clone();
    w.on_again(move || drop(to.send(Order::Look)));
    let (to, page) = (orders.clone(), page.clone());
    w.on_act(move |i| {
        let page = page.borrow();
        let post = page.as_ref().and_then(|y| usize::try_from(i).map_or(y.next.as_ref().map(|n| &n.post), |i| y.posts.get(i)));
        if let Some(p) = post {
            let _ = to.send(Order::Act(Box::new(p.clone())));
        }
    });
}

thread_local!(static PAGE: Rc<RefCell<Option<Today>>> = Rc::default());

fn told(w: &Dia, news: News) {
    match news.page {
        Some(Ok(y)) => {
            fill(w, &y);
            PAGE.with(|p| p.replace(Some(y)));
        }
        Some(Err(why)) => {
            w.set_why(why.into());
            w.set_state(2);
        }
        None => {}
    }
    if let Some(answer) = news.answer {
        w.set_answer(answer.into());
    }
}

fn open(book: Book) -> Result<(), slint::PlatformError> {
    let w = window()?;
    let (orders, asked) = channel();
    PAGE.with(|p| wire(&w, &orders, p));
    let (weak, english) = (w.as_weak(), lang::en());
    let shows = move |news: News| {
        let _ = weak.upgrade_in_event_loop(move |w| lang::within(english, || told(&w, news)));
    };
    let worker = std::thread::spawn(move || lang::within(english, || work::work(&book, &asked, shows)));
    let _ = orders.send(Order::Look);
    let end = w.run();
    // What was asked just before closing is still written.
    drop((w, orders));
    let _ = worker.join();
    end
}

fn main() -> ExitCode {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let Some(book) = Book::here() else { return ExitCode::FAILURE };
    let end = match args.iter().map(String::as_str).collect::<Vec<_>>()[..] {
        // With invented names, for the pictures of rust.yml.
        ["--fotos", folder] => photos::take(std::path::Path::new(folder)),
        _ => lang::within(home::english(book.folder()), || open(book.clone())),
    };
    match end {
        Ok(()) => ExitCode::SUCCESS,
        Err(why) => {
            eprintln!("{why}");
            ExitCode::FAILURE
        }
    }
}
