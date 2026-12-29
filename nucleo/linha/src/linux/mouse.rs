//! What goes through the X server: dragging, clicking on a point, the picture of the window and what was copied. The mouse of the
//! person is only moved to drag and to click on what has no name, because nothing else can do it, and goes back to where it was.
use super::x11::X;
use super::{first, on, place, Id, Linux, Seen, ACTIVE, PASSWORD, SHOWING};
use crate::picture::Picture;
use crate::screen::{cannot, private, secret, HIDDEN, SECRET};
use boxbox_agente::agent::Stop;
use boxbox_agente::carry::{along, go, End, Mouse, Point};
use boxbox_agente::hands::{Click, Lost};
use boxbox_agente::json::Json;
use boxbox_guarda::guard::Area;
use std::thread::sleep;
use std::time::Duration;

const UNSURE: &str = "não consegui confirmar na tela qual é a janela certa, então não fiz nada";

/// The mouse with the button down, over one window.
struct Hand<'a> {
    x: &'a mut X,
    top: u32,
    from: Point,
    to: Point,
    stop: Stop,
}

impl Mouse for Hand<'_> {
    fn walk(&mut self, to: Point) -> bool {
        self.x.walk(to).is_ok()
    }
    fn halted(&mut self) -> bool {
        self.stop.pressed()
    }
    fn clear(&mut self) -> bool {
        self.x.on_top(self.top, self.to).unwrap_or(false)
    }
    fn home(&mut self) -> bool {
        self.x.on_top(self.top, self.from).unwrap_or(false)
    }
    fn rest(&mut self, ms: u64) {
        sleep(Duration::from_millis(ms));
    }
    fn cancel(&mut self) {
        let _ = self.x.escape();
    }
    /// There is nobody to tell if it fails, so it is tried again.
    fn drop(&mut self) {
        if self.x.button(false).is_err() {
            let _ = self.x.button(false);
        }
    }
}

/// The button goes down at the first point, `how` takes it to the end, and the mouse goes back to where the person had it.
fn hold(mut hand: Hand, was: Point, how: &mut dyn FnMut(&mut Hand) -> End) -> Result<(), Lost> {
    let begun = hand.x.walk(hand.from).and_then(|()| {
        sleep(Duration::from_millis(30));
        hand.x.button(true)
    });
    let end = match begun {
        Ok(()) => how(&mut hand),
        Err(_) => {
            hand.drop();
            End::Broken
        }
    };
    sleep(Duration::from_millis(60));
    let _ = hand.x.walk(was);
    match end {
        // Who asked to stop is told so by the loop.
        End::Dropped | End::Halted => Ok(()),
        End::Covered => Err(cannot("outra janela entrou no caminho, então devolvi ao lugar o que eu estava arrastando")),
        End::Broken => Err(cannot("a tela parou de obedecer no meio, e soltei o que eu estava arrastando")),
    }
}

/// Clicks where the mouse is. Whatever happens, the button goes up. `press` moves it down (true) and up.
pub(super) fn tap(how: Click, press: &mut dyn FnMut(bool) -> Result<(), String>) -> Result<(), String> {
    for i in 0..if how == Click::Twice { 2 } else { 1 } {
        if i > 0 {
            sleep(Duration::from_millis(60));
        }
        let down = press(true);
        sleep(Duration::from_millis(40));
        // There is nobody to tell if it fails, so it is tried again.
        let up = press(false).or_else(|_| press(false));
        down.and(up)?;
    }
    Ok(())
}

impl Linux {
    /// The window and what is at this point of it are where they were when the rules looked at them.
    fn unmoved(&mut self, window: &Id, (x, y): Point) -> Result<(), Lost> {
        self.after_asking(false)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        let (title, whole) = &self.whole;
        let same = window.name(&*bus).as_ref() == Some(title) && window.states(&*bus).is_some_and(|s| on(s, SHOWING)) && place(&*bus, window) == Some(*whole);
        let holds = |p: Area| p.w > 0 && x >= p.x && y >= p.y && x <= p.x + p.w && y <= p.y + p.h;
        let here: Vec<&Seen> = self.seen.iter().filter(|s| s.window == *window && holds(s.place)).collect();
        if !same || !holds(*whole) || here.iter().any(|s| place(&*bus, &s.id) != Some(s.place)) {
            return Err(Lost::Changed);
        }
        if here.iter().any(|s| s.role == PASSWORD || s.kind == "campo" && secret(&s.name)) {
            return Err(cannot(SECRET));
        }
        Ok(())
    }

    /// Clicks on a point of the window it works in, for what only shows in the picture.
    pub(super) fn touch(&mut self, at: Point, how: Click) -> Result<(), Lost> {
        let window = self.target.clone().ok_or(Lost::Changed)?;
        self.unmoved(&window, at)?;
        if !self.keys {
            return self.touch_there(&window, at, how);
        }
        let (_, was) = self.ready(&window, &[at], "não cliquei")?;
        let x = self.x()?;
        let did = x.walk(at).and_then(|()| {
            sleep(Duration::from_millis(30));
            tap(how, &mut |down| if how == Click::Right { x.menu(down) } else { x.button(down) })
        });
        sleep(Duration::from_millis(60));
        let _ = x.walk(was);
        did.map_err(cannot)
    }

    /// Goes through these points with the button down, for what is chosen, cut or moved by the picture.
    pub(super) fn trace(&mut self, line: &[Point]) -> Result<(), Lost> {
        let window = self.target.clone().ok_or(Lost::Changed)?;
        let (from, to) = line.first().copied().zip(line.last().copied()).ok_or(Lost::Changed)?;
        for end in [from, to] {
            self.unmoved(&window, end)?;
        }
        if !self.keys {
            return self.trace_there(&window, line);
        }
        let (top, was) = self.ready(&window, &[from, to], "não segurei o clique")?;
        let stop = self.stop.clone();
        hold(Hand { x: self.x()?, top, from, to, stop }, was, &mut |hand| along(hand, line))
    }

    /// The window is in front and nothing is over these points of it. What holds it in the X server, and where the mouse of the
    /// person is. `so` is what was not done when it is not.
    fn ready(&mut self, window: &Id, points: &[Point], so: &str) -> Result<(u32, Point), Lost> {
        self.x()?;
        let bus = self.bus().map_err(Lost::Broken)?;
        if !self.raise(window)? {
            return Err(cannot(format!("não consegui trazer a janela para a frente, então {so}")));
        }
        let one = self.twin(window)?;
        let said = place(&*bus, window);
        let x = self.x()?;
        // On an enlarged screen some programs count in points of another size, and the mouse would go somewhere else.
        if !said.map_or(Ok(false), |said| x.fits(one, said)).map_err(cannot)? {
            return Err(cannot(format!("os lugares que este programa diz não batem com os da tela (ela pode estar ampliada), então {so}")));
        }
        let top = x.top(one).map_err(cannot)?;
        for point in points {
            if !x.on_top(top, *point).map_err(cannot)? {
                return Err(cannot(format!("tem outra janela na frente desse ponto, então {so}")));
            }
        }
        let (was, down) = x.mouse().map_err(cannot)?;
        if down {
            return Err(cannot(format!("você está com um botão do mouse apertado, então {so}")));
        }
        Ok((top, was))
    }

    /// The line to the screen. When it falls it is not opened again: the count of what was copied would begin again too.
    pub(super) fn x(&mut self) -> Result<&mut X, Lost> {
        self.x.get_or_insert_with(X::connect).as_mut().map_err(|why| cannot(why.clone()))
    }

    /// The window of the X server that is this one: the one in front when it is there, or else the only one with its title. Two
    /// with the same title could be taken one for the other.
    fn twin(&mut self, window: &Id) -> Result<u32, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let title = window.name(&*bus).filter(|t| !t.is_empty()).ok_or_else(|| cannot(UNSURE))?;
        let front = window.states(&*bus).is_some_and(|s| on(s, ACTIVE));
        let x = self.x()?;
        let mut find = || {
            if front {
                let one = x.active()?;
                return Ok((x.title(one)? == title).then_some(one));
            }
            let mut same = Vec::new();
            for one in x.windows()? {
                if x.title(one)? == title {
                    same.push(one);
                }
            }
            Ok(same.first().copied().filter(|_| same.len() == 1))
        };
        let found: Result<Option<u32>, String> = find();
        let one = found.map_err(cannot)?.ok_or_else(|| cannot(UNSURE))?;
        // It is asked also by the name that it gives to the desktop, that is not always the one it gives to screen readers.
        for name in x.class(one).map_err(cannot)? {
            if let Some(why) = private(&name, &title, "", "") {
                return Err(cannot(why));
            }
        }
        Ok(one)
    }

    /// Takes one thing to another of the same window.
    pub(super) fn carry(&mut self, from: usize, to: usize) -> Result<(), Lost> {
        let (a, b) = (self.at(from)?, self.at(to)?);
        if [&a, &b].iter().any(|s| s.role == PASSWORD || secret(&s.name)) {
            return Err(cannot(SECRET));
        }
        if a.window != b.window {
            return Err(cannot("só sei arrastar dentro da mesma janela. Não fiz nada"));
        }
        if !self.keys {
            return self.carry_there(&a, &b);
        }
        self.x()?;
        let bus = self.bus().map_err(Lost::Broken)?;
        if !self.raise(&a.window)? {
            return Err(cannot("não consegui trazer a janela para a frente, então não arrastei nada"));
        }
        // The rules looked at what is over these two points, so they have to be the same ones.
        let mut point = |s: &Seen| {
            self.still(s)?;
            place(&*bus, &s.id).filter(|now| *now == s.place).and_then(|p| p.middle()).ok_or(Lost::Changed)
        };
        let (from, to) = (point(&a)?, point(&b)?);
        let (top, was) = self.ready(&a.window, &[from, to], "não arrastei nada")?;
        let stop = self.stop.clone();
        hold(Hand { x: self.x()?, top, from, to, stop }, was, &mut |hand| go(hand, from, to))
    }

    /// The picture of the window it works in, as large as the screen has it, and the piece of the screen that it shows. What is private was already refused by who
    /// asks, and is asked again here.
    pub(super) fn portrait(&mut self, request: &str) -> Result<(Picture, Option<Area>), Lost> {
        if self.guarded()? {
            return Err(cannot(HIDDEN));
        }
        if !self.keys {
            return self.portrait_there(request);
        }
        self.x()?;
        let window = self.target.clone().ok_or(Lost::Changed)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        let app = Id { path: super::ROOT.to_owned(), ..window.clone() }.name(&*bus).unwrap_or_default();
        if let Some(why) = private(&app, &window.name(&*bus).unwrap_or_default(), "", request) {
            return Err(cannot(why));
        }
        let mut one = self.twin(&window)?;
        let first = self.x()?.shot(one);
        let picture = match first {
            Err(_) if self.raise(&window)? => {
                // The desktop takes a moment to draw it.
                sleep(Duration::from_millis(150));
                one = self.twin(&window)?;
                self.x()?.shot(one)
            }
            other => other,
        };
        let picture = picture.map_err(cannot)?;
        // When the program counts in points of another size, nothing is clicked by the picture.
        let (said, x) = (place(&*bus, &window), self.x()?);
        let fits = said.is_some_and(|said| x.fits(one, said) == Ok(true));
        Ok((picture, x.part(one).ok().filter(|_| fits)))
    }

    /// The things of the last look that hold a password, asked again: some fields only become one after a click.
    fn guarded(&mut self) -> Result<bool, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let fields: Vec<Id> = self.seen.iter().filter(|s| s.kind == "campo").map(|s| s.id.clone()).collect();
        let role = |id: &Id| id.call(&*bus, "Accessible.GetRole", &[]).ok().as_ref().and_then(first).and_then(Json::number);
        Ok(fields.iter().any(|id| role(id) == Some(f64::from(PASSWORD))))
    }
}
