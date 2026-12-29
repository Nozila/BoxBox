//! What goes through the X server: dragging, the picture of the window and what was copied. The mouse of the person is only
//! moved to drag, because nothing else can do it, and goes back to where it was.
use super::x11::X;
use super::{first, on, place, Id, Linux, Seen, ACTIVE, PASSWORD};
use crate::picture::{Picture, SIDE};
use crate::screen::{cannot, private, secret, SECRET};
use boxbox_agente::agent::Stop;
use boxbox_agente::carry::{go, End, Mouse, Point};
use boxbox_agente::hands::Lost;
use boxbox_agente::json::Json;
use std::thread::sleep;
use std::time::Duration;

const NO_SCREEN: &str = "neste ambiente gráfico (Wayland) um programa não pode mover o mouse nem ver a imagem de outra janela";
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

impl Linux {
    /// The line to the screen. When it falls it is not opened again: the count of what was copied would begin again too.
    pub(super) fn x(&mut self) -> Result<&mut X, Lost> {
        if !self.keys {
            return Err(cannot(NO_SCREEN));
        }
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
        let one = self.twin(&a.window)?;
        let said = place(&*bus, &a.window);
        let stop = self.stop.clone();
        let x = self.x()?;
        // On an enlarged screen some programs count in points of another size, and the mouse would go somewhere else.
        if !said.map_or(Ok(false), |said| x.fits(one, said)).map_err(cannot)? {
            return Err(cannot("os lugares que este programa diz não batem com os da tela (ela pode estar ampliada). Não arrastei nada"));
        }
        let top = x.top(one).map_err(cannot)?;
        for end in [from, to] {
            if !x.on_top(top, end).map_err(cannot)? {
                return Err(cannot("tem outra janela na frente"));
            }
        }
        let (was, down) = x.mouse().map_err(cannot)?;
        if down {
            return Err(cannot("você está com um botão do mouse apertado, então não arrastei nada"));
        }
        let mut hand = Hand { x, top, from, to, stop };
        let begun = hand.x.walk(from).and_then(|()| {
            sleep(Duration::from_millis(30));
            hand.x.button(true)
        });
        let end = match begun {
            Ok(()) => go(&mut hand, from, to),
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

    /// The picture of the window it works in. What is private was already refused by who asks, and is asked again here.
    pub(super) fn portrait(&mut self, request: &str) -> Result<Picture, Lost> {
        self.x()?;
        let window = self.target.clone().ok_or(Lost::Changed)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        let app = Id { path: super::ROOT.to_owned(), ..window.clone() }.name(&*bus).unwrap_or_default();
        if let Some(why) = private(&app, &window.name(&*bus).unwrap_or_default(), "", request) {
            return Err(cannot(why));
        }
        let one = self.twin(&window)?;
        let first = self.x()?.shot(one);
        let picture = match first {
            Err(_) if self.raise(&window)? => {
                // The desktop takes a moment to draw it.
                sleep(Duration::from_millis(150));
                let one = self.twin(&window)?;
                self.x()?.shot(one)
            }
            other => other,
        };
        Ok(picture.map_err(cannot)?.shrunk(SIDE))
    }

    /// The things of the last look that hold a password, asked again: some fields only become one after a click.
    pub(super) fn guarded(&mut self) -> Result<bool, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let fields: Vec<Id> = self.seen.iter().filter(|s| s.kind == "campo").map(|s| s.id.clone()).collect();
        let role = |id: &Id| id.call(&*bus, "Accessible.GetRole", &[]).ok().as_ref().and_then(first).and_then(Json::number);
        Ok(fields.iter().any(|id| role(id) == Some(f64::from(PASSWORD))))
    }
}
