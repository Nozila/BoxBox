//! The same as mouse.rs where there is no X server to ask: everything goes through the portals, that ask the person first. What
//! a portal does not tell is asked of the accessibility, and what neither of them tells is refused.
use super::mouse::tap;
use super::portal::{collect, Portal};
use super::{on, place, place_by, Ask, Id, Linux, Seen, ACTIVE, ROOT, SHOWING};
use crate::picture::Picture;
use crate::screen::{cannot, private};
use boxbox_agente::agent::Stop;
use boxbox_agente::carry::{along, go, route, End, Mouse, Point};
use boxbox_agente::hands::{Click, Lost};
use boxbox_guarda::guard::Area;
use std::thread::sleep;
use std::time::{Duration, SystemTime};

pub(super) const BEHIND: &str = "a janela certa não está na frente, e no Wayland só você pode trazê-la. Clique nela e me peça de novo. Não fiz nada";
const NOT_LENT: &str = "no Wayland o mouse só vai aonde o sistema deixar, e eu não peço essa permissão só para olhar. Não passei o mouse ali";
const UNSURE: &str = "não consegui confirmar que a imagem é da janela certa, então joguei fora";

/// The mouse of the portal with the button down. Its places count from the corner of the window, not of the screen.
struct Hand<'a> {
    portal: &'a mut Portal,
    bus: &'a Ask<'a>,
    window: Id,
    title: String,
    /// What it is dropped on. None for a stroke, that only answers for the window; its title may change as soon as it begins.
    to: Option<Seen>,
    stop: Stop,
}

impl Hand<'_> {
    fn active(&self) -> bool {
        self.window.states(self.bus).is_some_and(|s| on(s, ACTIVE))
    }

    fn there(&self) -> bool {
        if self.to.is_none() {
            return self.active();
        }
        self.window.states(self.bus).is_some_and(|s| on(s, SHOWING)) && self.window.name(self.bus).as_deref() == Some(&self.title)
    }
}

impl Mouse for Hand<'_> {
    fn walk(&mut self, to: Point) -> bool {
        self.portal.walk(to).is_ok()
    }
    fn halted(&mut self) -> bool {
        self.stop.pressed()
    }
    /// Nobody tells what is over a point here, but a thing that moved or a window that closed is noticed.
    fn clear(&mut self) -> bool {
        self.there() && self.to.as_ref().is_none_or(|to| place(self.bus, &to.id) == Some(to.place))
    }
    fn home(&mut self) -> bool {
        self.there()
    }
    fn rest(&mut self, ms: u64) {
        sleep(Duration::from_millis(ms));
    }
    /// Only the mouse was allowed, and no key. Giving it back is what ends the drag.
    fn cancel(&mut self) {
        self.portal.leave_mouse();
    }
    fn drop(&mut self) {
        if self.portal.button(false).is_err() && self.portal.button(false).is_err() {
            self.portal.leave_mouse();
        }
    }
}

/// The button goes down at the first point, and `how` takes it to the end.
fn hold(mut hand: Hand, from: Point, how: &mut dyn FnMut(&mut Hand) -> End) -> Result<(), Lost> {
    let begun = hand.portal.walk(from).and_then(|()| {
        sleep(Duration::from_millis(30));
        hand.portal.button(true)
    });
    if let Err(why) = begun {
        hand.drop();
        return Err(cannot(why));
    }
    // If the button went down in another window, that one is in front now.
    sleep(Duration::from_millis(60));
    if !hand.active() {
        hand.drop();
        hand.portal.leave_mouse();
        return Err(cannot("o mouse não caiu na janela certa, então soltei na hora e não arrastei nada"));
    }
    match how(&mut hand) {
        // Who asked to stop is told so by the loop.
        End::Dropped | End::Halted => Ok(()),
        End::Covered => Err(cannot("a janela mudou no caminho, então devolvi ao lugar o que eu estava arrastando")),
        End::Broken | End::Missed => Err(cannot("o sistema parou de obedecer no meio, e soltei o que eu estava arrastando")),
    }
}

/// Another window of the same size is open, so it cannot be told which one the person chose. Private ones are asked for their
/// size and nothing else.
fn rivals(bus: &Ask, window: &Id, size: (i32, i32)) -> bool {
    let root = Id { own: "org.a11y.atspi.Registry".to_owned(), path: ROOT.to_owned() };
    let mut roots = root.children(bus);
    roots.dedup();
    let windows = roots.into_iter().take(60).flat_map(|r| Id { path: ROOT.to_owned(), ..r }.children(bus).into_iter().take(30));
    windows.filter(|w| w != window && w.states(bus).is_some_and(|s| on(s, SHOWING))).any(|w| place_by(bus, &w, "1").is_some_and(|a| near((a.w, a.h), size)))
}

fn near(a: (i32, i32), b: (i32, i32)) -> bool {
    (a.0 - b.0).abs() <= 1 && (a.1 - b.1).abs() <= 1
}

/// The picture has the form of the window. It may be larger, on an enlarged screen, or have no shadow around it.
fn alike(picture: &Picture, window: Area) -> bool {
    let ratio = |a: usize, b: i32| a as f64 / f64::from(b.max(1));
    let (w, h) = (ratio(picture.wide, window.w), ratio(picture.high, window.h));
    (w / h - 1.0).abs() <= 0.15 && w > 0.7 && w < 4.5
}

/// The picture is the whole window, with nothing cut around it: only then a point of one is the same point of the other. It may be
/// enlarged, by quarters as the desktops do.
fn whole(picture: &Picture, window: Area) -> bool {
    let of = |a: usize, b: i32| a as f64 / f64::from(b.max(1));
    let (w, h) = (of(picture.wide, window.w), of(picture.high, window.h));
    let near = |long: i32| 1.5 / f64::from(long.max(1));
    let scale = (w * 4.0).round() / 4.0;
    scale >= 1.0 && (w - scale).abs() <= near(window.w) && (h - scale).abs() <= near(window.h)
}

impl Linux {
    /// Clicks on a point of the window. Whoever calls already made sure that nothing there moved.
    pub(super) fn touch_there(&mut self, window: &Id, at: Point, how: Click) -> Result<(), Lost> {
        let point = self.within(window, &[at], "não cliquei")?.first().copied().ok_or(Lost::Changed)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        let portal = self.portal()?;
        let did = portal.walk(point).and_then(|()| {
            sleep(Duration::from_millis(30));
            tap(how, &mut |down| {
                if how == Click::Right { portal.menu(down)? } else { portal.button(down)? }
                if !down {
                    return Ok(());
                }
                // If the button went down in another window, that one is in front now.
                sleep(Duration::from_millis(60));
                let here = window.states(&*bus).is_some_and(|s| on(s, ACTIVE));
                here.then_some(()).ok_or_else(|| "o clique saiu, mas a janela certa deixou de estar na frente: olhe a tela antes de seguir".to_owned())
            })
        });
        if did.is_err() {
            portal.leave_mouse();
        }
        did.map_err(cannot)
    }

    /// Goes through these points of the window with the button down. Whoever calls already made sure that nothing at the ends moved.
    pub(super) fn trace_there(&mut self, window: &Id, line: &[Point]) -> Result<(), Lost> {
        let line = self.within(window, line, "não segurei o clique")?;
        let from = line.first().copied().ok_or(Lost::Changed)?;
        let (bus, stop, title) = (self.bus().map_err(Lost::Broken)?, self.stop.clone(), self.whole.0.clone());
        let hand = Hand { portal: self.portal()?, bus: &*bus, window: window.clone(), title, to: None, stop };
        hold(hand, from, &mut |hand| along(hand, &line))
    }

    /// The mouse stays over a point of the window. It is only a look, so nobody is asked anything for it: it is done where the mouse
    /// was already lent, for a click or a drag. Nobody tells where it was, so it does not go back.
    pub(super) fn over_there(&mut self, window: &Id, at: Point) -> Result<(), Lost> {
        if !self.portal()?.lent(&format!("{}{}", window.own, window.path)) {
            return Err(cannot(NOT_LENT));
        }
        let point = self.within(window, &[at], "não passei o mouse ali")?.first().copied().ok_or(Lost::Changed)?;
        let portal = self.portal()?;
        portal.walk((point.0 - 1, point.1)).and_then(|()| portal.walk(point)).map_err(cannot)?;
        sleep(Duration::from_millis(900));
        Ok(())
    }

    /// The same points counted from the corner of the window, with the mouse of the portal over it. `so` is what was not done when
    /// it cannot be.
    fn within(&mut self, window: &Id, points: &[Point], so: &str) -> Result<Vec<Point>, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        if !self.in_front(window)? {
            return Err(cannot(BEHIND));
        }
        let lost = || cannot(format!("este programa não diz onde as coisas estão dentro da janela dele, então {so}"));
        let (all, own) = (place_by(&*bus, window, "1").ok_or_else(lost)?, self.whole.1);
        let from = |a: Area, corner: Area| (a.x - corner.x, a.y - corner.y);
        // The two ways of counting have to agree on something that is known.
        let agree = self.seen.iter().find(|s| s.window == *window && s.place.w > 0).is_none_or(|s| {
            place_by(&*bus, &s.id, "1").is_some_and(|p| from(p, all) == from(s.place, own))
        });
        let points: Vec<Point> = points.iter().map(|at| (at.0 - own.x, at.1 - own.y)).collect();
        let inside = points.iter().all(|p| p.0 >= 0 && p.1 >= 0 && p.0 < all.w && p.1 < all.h);
        if !agree || (all.w, all.h) != (own.w, own.h) || !inside {
            return Err(lost());
        }
        if rivals(&*bus, window, (all.w, all.h)) {
            return Err(cannot(format!("há outra janela do mesmo tamanho, e eu não saberia em qual delas o mouse está, então {so}")));
        }
        let title = self.whole.0.clone();
        let asked = self.portal()?.mouse(&format!("{}{}", window.own, window.path), &title).map_err(cannot)?;
        self.asked |= asked;
        if !self.portal()?.room().is_some_and(|room| near(room, (all.w, all.h))) {
            self.portal()?.leave_mouse();
            return Err(cannot(format!("a janela escolhida no pedido do sistema não tem o tamanho desta, então {so}")));
        }
        self.after_asking(false)?;
        Ok(points)
    }

    /// The line to the portals. When it falls it is not opened again: what the person allowed fell with it.
    pub(super) fn portal(&mut self) -> Result<&mut Portal, Lost> {
        let stop = self.stop.clone();
        let portal = self.portal.get_or_insert_with(|| Portal::connect(&stop)).as_mut();
        portal.map_err(|why| cannot(format!("neste ambiente gráfico (Wayland) um programa só age em outro pelo portal do sistema, e ele não atendeu: {why}")))
    }

    /// The system asked the person just now. Meanwhile the screen may have become another one, so what is known of it does not
    /// count any more: it is looked at again, and the rules decide again.
    pub(super) fn after_asking(&mut self, asked: bool) -> Result<(), Lost> {
        self.asked |= asked;
        if self.asked { Err(Lost::Changed) } else { Ok(()) }
    }

    /// The window is in front, or comes to be. After a question of the system it takes a moment to be again.
    pub(super) fn in_front(&mut self, window: &Id) -> Result<bool, Lost> {
        for _ in 0..if self.keys { 1 } else { 3 } {
            if self.raise(window)? {
                return Ok(true);
            }
            if self.stop.pressed() {
                break;
            }
        }
        Ok(false)
    }

    /// The title of a window that is not private. It is asked again before anything is asked of the system.
    pub(super) fn let_in(&mut self, window: &Id, request: &str) -> Result<String, Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        let app = Id { path: ROOT.to_owned(), ..window.clone() }.name(&*bus).unwrap_or_default();
        let title = window.name(&*bus).unwrap_or_default();
        match private(&app, &title, "", request) {
            Some(why) => Err(cannot(why)),
            None => Ok(title),
        }
    }

    /// Takes one thing to another of the same window. Whoever calls already refused passwords and two windows.
    pub(super) fn carry_there(&mut self, a: &Seen, b: &Seen) -> Result<(), Lost> {
        let bus = self.bus().map_err(Lost::Broken)?;
        for s in [a, b] {
            self.still(s)?;
            // The rules looked at what is in these two places, so they have to be the same ones.
            place(&*bus, &s.id).filter(|now| *now == s.place).ok_or(Lost::Changed)?;
        }
        if !self.in_front(&a.window)? {
            return Err(cannot(BEHIND));
        }
        let lost = || cannot("este programa não diz onde as coisas estão dentro da janela dele. Não arrastei nada");
        let all = place_by(&*bus, &a.window, "1").ok_or_else(lost)?;
        let point = |s: &Seen| {
            let (x, y) = place_by(&*bus, &s.id, "1").and_then(|p| p.middle())?;
            let (x, y) = (x - all.x, y - all.y);
            (x >= 0 && y >= 0 && x < all.w && y < all.h).then_some((x, y))
        };
        let (from, to) = (point(a).ok_or_else(lost)?, point(b).ok_or_else(lost)?);
        if rivals(&*bus, &a.window, (all.w, all.h)) {
            return Err(cannot("há outra janela do mesmo tamanho, e eu não saberia em qual delas o mouse está. Não arrastei nada"));
        }
        let over = format!("{}{}", a.window.own, a.window.path);
        let asked = self.portal()?.mouse(&over, &a.title).map_err(cannot)?;
        self.asked |= asked;
        if !self.portal()?.room().is_some_and(|room| near(room, (all.w, all.h))) {
            // The person may have chosen another one, or its size changed. The next time it is asked again.
            self.portal()?.leave_mouse();
            return Err(cannot("a janela escolhida no pedido do sistema não tem o tamanho desta. Não arrastei nada"));
        }
        self.after_asking(false)?;
        let stop = self.stop.clone();
        let hand = Hand { portal: self.portal()?, bus: &*bus, window: a.window.clone(), title: a.title.clone(), to: Some(b.clone()), stop };
        let way = route(&[], from, to).ok_or(Lost::Changed)?;
        hold(hand, from, &mut |hand| go(hand, from, &way))
    }

    /// The picture of the window it works in, that has to be the one in front before and after it is taken.
    pub(super) fn portrait_there(&mut self, request: &str) -> Result<(Picture, Option<Area>), Lost> {
        let window = self.target.clone().ok_or(Lost::Changed)?;
        let bus = self.bus().map_err(Lost::Broken)?;
        let title = self.let_in(&window, request)?;
        if !self.in_front(&window)? {
            return Err(cannot(BEHIND));
        }
        let since = SystemTime::now();
        let (file, by_hand) = self.portal()?.shot(&title).map_err(cannot)?;
        // The window of the system was in front, and this one takes a moment to be again.
        let same = (!by_hand || self.in_front(&window)?) && window.states(&*bus).is_some_and(|s| on(s, ACTIVE)) && window.name(&*bus).as_deref() == Some(&title);
        // It is deleted also when it is not wanted, and then nobody opens it.
        let data = collect(&file, since, same);
        if !same {
            return Err(cannot(UNSURE));
        }
        let picture = data.and_then(|d| Picture::read(&d)).ok_or_else(|| cannot("não consegui ler a imagem que o portal do sistema tirou"))?;
        // One that the person took may be of anything: only its size says which window it is of, and only when no other has it.
        let fits = |a: &Area| if by_hand { whole(&picture, *a) && !rivals(&*bus, &window, (a.w, a.h)) } else { alike(&picture, *a) };
        let all = place_by(&*bus, &window, "1").filter(fits).ok_or_else(|| cannot(UNSURE))?;
        let area = place(&*bus, &window).filter(|_| whole(&picture, all));
        Ok((picture, area))
    }

    /// Only asked just before a step that copies, and never over a window that is not read.
    pub(super) fn clips_there(&mut self) -> Option<u64> {
        if self.seen.is_empty() {
            return None;
        }
        let asked = self.portal().ok()?.keys().ok()?;
        self.asked |= asked;
        self.portal().ok()?.clips()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_picture_has_the_form_of_its_window() {
        let window = Area { x: 0, y: 0, w: 652, h: 492 };
        let of = |wide, high| alike(&Picture { wide, high, rgb: Vec::new() }, window);
        // Whole, without the shadow, and twice as large.
        assert!(of(652, 492) && of(600, 440) && of(1304, 984) && of(1200, 880));
        // The whole screen, a tall window and a small one.
        assert!(!of(1920, 1080) && !of(500, 900) && !of(300, 226) && !of(652, 0));
        // It is only clicked by one that has all of the window, also when the shadow that is missing has the form of it.
        let of = |wide, high, w, h| whole(&Picture { wide, high, rgb: Vec::new() }, Area { w, h, ..window });
        assert!(of(652, 492, 652, 492) && of(1304, 984, 652, 492) && of(815, 615, 652, 492) && of(653, 493, 652, 492));
        assert!(!of(600, 440, 652, 492) && !of(1200, 880, 652, 492) && !of(600, 600, 652, 652) && !of(1200, 1200, 652, 652) && !of(600, 440, 0, 0));
    }
}
