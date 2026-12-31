//! Pictures of the page as the window draws it, with an invented day: full, with little, empty, reading and when it did not open.
use crate::page::Look;
use crate::{fill, window};
use boxbox_agente::clock::Moment;
use boxbox_agente::diary::Diary;
use boxbox_agente::lang;
use boxbox_agente::today::{example, today};
use boxbox_linha::picture::Picture;
use slint::{ComponentHandle, LogicalSize, Timer, TimerMode};
use std::path::Path;
use std::time::Duration;

struct Shot {
    name: &'static str,
    scene: &'static str,
    english: bool,
    dark: bool,
    wide: f32,
}

const SHOTS: [Shot; 11] = [
    Shot { name: "cheia", scene: "cheia", english: false, dark: true, wide: 1180.0 },
    Shot { name: "cheia-larga", scene: "cheia", english: false, dark: true, wide: 1600.0 },
    Shot { name: "cheia-estreita", scene: "cheia", english: false, dark: true, wide: 700.0 },
    Shot { name: "cheia-claro", scene: "cheia", english: false, dark: false, wide: 1180.0 },
    Shot { name: "cheia-en", scene: "cheia", english: true, dark: true, wide: 900.0 },
    Shot { name: "resposta", scene: "resposta", english: false, dark: true, wide: 1180.0 },
    Shot { name: "resposta-claro", scene: "resposta", english: false, dark: false, wide: 1180.0 },
    Shot { name: "pouca", scene: "pouca", english: false, dark: true, wide: 1180.0 },
    Shot { name: "vazia", scene: "vazia", english: false, dark: true, wide: 1180.0 },
    Shot { name: "lendo", scene: "lendo", english: false, dark: true, wide: 1180.0 },
    Shot { name: "erro", scene: "erro", english: false, dark: true, wide: 1180.0 },
];

pub fn take(folder: &Path) -> Result<(), slint::PlatformError> {
    std::fs::create_dir_all(folder).map_err(|e| e.to_string())?;
    for shot in &SHOTS {
        lang::within(shot.english, || one(folder, shot))?;
    }
    Ok(())
}

fn one(folder: &Path, shot: &Shot) -> Result<(), slint::PlatformError> {
    let w = window()?;
    let now = Moment::new(2026, 12, 30, 18, 0).unwrap_or_else(|| Moment::since(0));
    w.global::<Look>().set_dark(shot.dark);
    let day = match shot.scene {
        "vazia" => Diary::default(),
        scene => example(scene == "pouca", now),
    };
    fill(&w, &today(&day, now));
    match shot.scene {
        "lendo" => w.set_state(1),
        "erro" => {
            w.set_why("O arquivo da conversa está aqui e não abriu, então não mexi nele: conversa.json".into());
            w.set_state(2);
        }
        "resposta" => w.set_answer("Anotei R$ 40,00, Mercado. No mês: R$ 735,90.".into()),
        _ => {}
    }
    w.window().set_size(LogicalSize::new(shot.wide, 780.0));
    let (weak, file) = (w.as_weak(), folder.join(format!("{}.png", shot.name)));
    let wait = Timer::default();
    wait.start(TimerMode::SingleShot, Duration::from_millis(700), move || {
        let Some(w) = weak.upgrade() else { return };
        match w.window().take_snapshot() {
            Ok(p) => {
                let rgb = p.as_slice().iter().flat_map(|c| [c.r, c.g, c.b]).collect();
                let picture = Picture { wide: p.width() as usize, high: p.height() as usize, rgb };
                println!("{}: {}x{}, {:?}", file.display(), picture.wide, picture.high, std::fs::write(&file, picture.png()));
            }
            Err(why) => println!("{}: {why}", file.display()),
        }
        let _ = slint::quit_event_loop();
    });
    w.run()
}
