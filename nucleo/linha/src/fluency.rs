//! How each model of this computer talks: where that is kept, what the answers of every day show, and the questions that measure it. What
//! is known of them, and what comes of it, is in [`fluent`].
use crate::home;
use crate::keys::Ring;
use crate::playing::Games;
use crate::queue::Queue;
use crate::store::beside;
use crate::tab::{self, Tab};
use crate::{engine::Engine, ias};
use boxbox_agente::agent::Stop;
use boxbox_agente::crossed::crossed;
use boxbox_agente::fluent::{self, Known, Spokes};
use boxbox_agente::haste;
use boxbox_agente::makers::OWN;
use boxbox_agente::mind::Mind;
use boxbox_agente::relief::{Choice, Place, Said};
use boxbox_sistema::machine::{Battery, Meter, State};
use boxbox_sistema::turn;
use std::cell::RefCell;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::Duration;

/// Of its own: the program with the window keeps its own, of the models that it brought.
pub const FILE: &str = "conversa-modelos-linha.json";
const TURN: &str = "BoxBox.Conversa.Linha";
/// How long one question of the test may take.
const EACH: u64 = 40_000;

thread_local! {
    /// The model of this computer that gave the last answer in this thread, and which version of it.
    static GAVE: RefCell<Option<(String, String)>> = const { RefCell::new(None) };
    /// What was already told of who answered.
    static TOLD: RefCell<Option<String>> = const { RefCell::new(None) };
}

fn file() -> Option<PathBuf> {
    home::file().map(|f| f.with_file_name(FILE))
}

pub fn read() -> Spokes {
    file().and_then(|f| std::fs::read_to_string(f).ok()).and_then(|s| Spokes::load(&s)).unwrap_or_default()
}

/// Not kept is not measured: it is seen again another time.
fn edit(file: &Path, change: impl FnOnce(&mut Spokes) -> bool) -> Option<()> {
    std::fs::create_dir_all(file.parent()?).ok()?;
    let _turn = turn::take(TURN, &beside(file, ".guarda"), Duration::from_millis(1500)).ok()?;
    // One that is broken is of no use to anybody, and what is in it is measured again.
    let mut all = std::fs::read_to_string(file).ok().and_then(|s| Spokes::load(&s)).unwrap_or_default();
    if change(&mut all) {
        home::write(file, all.save().as_bytes()).ok()?;
    }
    Some(())
}

/// Which version of it is here: of the one of the variables, the name it was given.
pub fn print(p: &Place, own: Option<&str>) -> String {
    fluent::print(if p.maker == OWN { own.unwrap_or("") } else { p.model.as_deref().unwrap_or("") })
}

/// Somebody answered: what the person has to know of it, and only when it is something new.
pub fn answered(known: &Known, said: &Said) -> Option<String> {
    let print = (known.print)(&said.place);
    GAVE.set(known.choice.here(&said.place.maker).then(|| (said.place.key(), print.clone())));
    let (says, once) = known.says(said);
    if once {
        file().and_then(|f| edit(&f, |s| {
            s.told(&said.place.key(), &print);
            true
        }));
    }
    let news = says.is_some() && TOLD.with_borrow(|t| *t != says);
    TOLD.set(says.clone());
    says.filter(|_| news)
}

/// Whether the last answer was one. What it takes to know is in every conversation, and the test is only of the beginning.
pub fn seen(good: bool) {
    let Some((key, print)) = GAVE.take() else { return };
    if !good {
        haste::avoid(&key);
    }
    file().and_then(|f| edit(&f, |s| s.seen(&key, &print, good)));
}

/// Asks everything and keeps what came of it. None when it was stopped in the middle, or it did not answer at all.
fn take(choice: &Choice, place: &Place, engine: Option<&Engine>, stop: &Stop) -> Option<usize> {
    let (ring, tab) = (Ring::here(), Tab::at(home::file().map(|f| f.with_file_name(tab::FILE))));
    let line = Queue::new(choice.clone().only(place.clone()), engine, &ring, &tab, stop);
    let mut speed = 0;
    let right = fluent::examine(&mut |ask| {
        let _each = haste::brief(EACH);
        let said = line.tell(fluent::SYSTEM, ask, None, 300);
        speed = line.last().map_or(speed, |s| s.speed);
        match said {
            Ok(says) => Some(says),
            // Nothing, or too late, is a wrong answer. Not being there is not one.
            Err(_) => haste::fell().filter(|_| !stop.pressed()).map(|_| String::new()),
        }
    })?;
    let print = print(place, engine.map(Engine::model));
    edit(&file()?, |s| {
        s.keep(&place.key(), &print, right, speed);
        true
    })?;
    Some(right)
}

/// Asked by the person: all of this computer that are in the line, one after the other.
pub fn measure(choice: Option<Choice>, engine: Option<&Engine>, stop: &Stop) -> Result<String, String> {
    let choice = choice.or_else(|| engine.map(|_| Choice::own())).ok_or("Não há uma IA deste computador na fila.")?;
    let l: Vec<&Place> = choice.seats.iter().filter(|p| choice.here(&p.maker)).collect();
    if l.is_empty() {
        return Err("Não há uma IA deste computador na fila.".to_owned());
    }
    let mut says = Vec::new();
    for p in l {
        eprintln!("{}", crossed(&format!("Fazendo 6 perguntas a {}…", p.name())));
        let right = take(&choice, p, engine, stop).ok_or_else(|| format!("{} não respondeu, então não medi. Veja se ela está aberta e se nenhum jogo está rodando.", p.name()))?;
        says.push(format!("{}: acertou {right} de 6 perguntas. {}", p.name(), if right * 6 < 6 * 5 { "Para conversar, a próxima da fila passa na frente dela." } else { "Conversa bem." }));
    }
    Ok(says.join("\n"))
}

/// Nobody is using the computer for anything heavy, and it is on the cable. What it does not tell is not taken as busy.
fn free(meter: &mut Meter) -> bool {
    let r = meter.read();
    let calm = r.cards.iter().all(|c| c.busy.is_none_or(|b| b < 0.2)) && r.busy.is_none_or(|b| b < 0.35);
    calm && !matches!(r.battery, Battery::Here { state: State::Draining, .. })
}

/// Measures who has to be measured, in the background, when the computer is free. It gives up as soon as `still` says no, or a game opens.
pub fn tend(engine: Option<&Engine>, still: &(dyn Fn() -> bool + Sync)) {
    let Some(choice) = ias::choice(home::file().as_deref()).ok().flatten().or_else(|| engine.map(|_| Choice::own())) else { return };
    let (spokes, own) = (read(), engine.map(Engine::model));
    let print = |p: &Place| print(p, own);
    let known = Known { choice: &choice, spokes: &spokes, print: &print, avoid: None };
    let Some(place) = known.due().filter(|p| p.maker != OWN || engine.is_some()) else { return };
    let mut meter = Meter::open();
    // The first look only counts from where the next one goes.
    meter.read();
    std::thread::sleep(Duration::from_secs(2));
    if !free(&mut meter) || Games::here().open() || !still() {
        return;
    }
    let (stop, over) = (engine.map_or_else(Stop::default, Engine::stop), AtomicBool::new(false));
    std::thread::scope(|s| {
        s.spawn(|| {
            let games = Games::here();
            while !over.load(Ordering::Relaxed) {
                if !still() || games.open() {
                    stop.press();
                }
                std::thread::sleep(Duration::from_millis(250));
            }
        });
        take(&choice, place, engine, &stop);
        over.store(true, Ordering::Relaxed);
    });
}
