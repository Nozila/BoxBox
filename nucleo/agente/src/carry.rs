//! Taking something from one place to another with the button down: the class Carry of src/Fingers.cs and the ways of src/Span.cs.
//! It only lets go at the end when the end is still there; otherwise the thing goes back to where it came from.
use boxbox_guarda::guard::{files, Area};

/// A point of the screen.
pub type Point = (i32, i32);

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum End {
    Dropped,
    /// The person asked to stop.
    Halted,
    /// Another window came in the way.
    Covered,
    /// The mouse did not get to where it was going: from one monitor to another the system may leave it beside the place.
    Missed,
    /// The system does not move the mouse any more.
    Broken,
}

/// The monitor that has this point.
pub fn on(walls: &[Area], p: Point) -> Option<usize> {
    walls.iter().position(|r| p.0 >= r.x && p.1 >= r.y && p.0 < r.x + r.w && p.1 < r.y + r.h)
}

/// The same point, or the nearest one that is on a monitor: between two of different heights there are places that exist on none.
fn near(walls: &[Area], p: Point) -> Point {
    if on(walls, p).is_some() {
        return p;
    }
    let keep = |r: &Area| (p.0.clamp(r.x, r.x + r.w - 1), p.1.clamp(r.y, r.y + r.h - 1));
    let far = |q: &Point| i64::from(q.0 - p.0).pow(2) + i64::from(q.1 - p.1).pow(2);
    walls.iter().filter(|r| r.w > 0 && r.h > 0).map(keep).min_by_key(far).unwrap_or(p)
}

/// The way of something that is dragged, always over a monitor and ending exactly where it was asked. To another monitor it goes
/// in shorter steps, so that the programs on the way see it pass. None: one of the ends is on no monitor. `Span.Route`.
pub fn route(walls: &[Area], from: Point, to: Point) -> Option<Vec<Point>> {
    let (a, b) = (on(walls, from), on(walls, to));
    if !walls.is_empty() && (a.is_none() || b.is_none()) {
        return None;
    }
    let (x, y) = (i64::from(to.0) - i64::from(from.0), i64::from(to.1) - i64::from(from.1));
    let n = if a == b { 16 } else { ((x as f64).hypot(y as f64) / 90.0).ceil().clamp(16.0, 48.0) as i64 };
    let at = |i: i64| near(walls, ((i64::from(from.0) + x * i / n) as i32, (i64::from(from.1) + y * i / n) as i32));
    Some((1..=n).map(at).collect())
}

/// May something be dragged into the window of another program? Only out of a folder, because that is what is always asked before.
/// `Span.May`.
pub fn may(app: &str, same: bool) -> bool {
    same || files(app)
}

/// A mouse whose button is already down.
pub trait Mouse {
    /// false when it did not move.
    fn walk(&mut self, to: Point) -> bool;
    /// It was asked to stop.
    fn halted(&mut self) -> bool;
    /// The destination still is what it was.
    fn clear(&mut self) -> bool;
    /// The mouse really is at the end of the way.
    fn landed(&mut self) -> bool {
        true
    }
    /// The place it came from is still free.
    fn home(&mut self) -> bool;
    fn rest(&mut self, ms: u64);
    /// Gives up what is being dragged.
    fn cancel(&mut self);
    /// The button goes up.
    fn drop(&mut self);
}

/// Whatever happens on the way, a panic included, the button goes up once.
struct Held<'a>(&'a mut dyn Mouse);

impl Drop for Held<'_> {
    fn drop(&mut self) {
        self.0.drop();
    }
}

/// `way` is every place that it passes, the last one being the end: see [`route`].
pub fn go(mouse: &mut dyn Mouse, from: Point, way: &[Point]) -> End {
    until(mouse, from, &mut |m| pass(m, way))
}

/// Goes through every point of a line, and only lets go at the end of it: what a stroke of the picture is.
pub fn along(mouse: &mut dyn Mouse, line: &[Point]) -> End {
    match line.first() {
        Some(from) => until(mouse, *from, &mut |m| follow(m, line)),
        None => {
            mouse.drop();
            End::Broken
        }
    }
}

/// The same line with no point farther than `gap` from the next one: a program that only sees the ends would leave out the
/// middle. `Sketch.Even`.
pub fn even(line: &[Point], gap: i32) -> Vec<Point> {
    let mut all: Vec<Point> = line.first().copied().into_iter().collect();
    for two in line.windows(2) {
        let (p, q) = (two[0], two[1]);
        let far = f64::from(q.0 - p.0).hypot(f64::from(q.1 - p.1));
        let n = ((far / f64::from(gap.max(1))).ceil() as i32).max(1);
        for k in 1..=n {
            let x = (p.0 + (q.0 - p.0) * k / n, p.1 + (q.1 - p.1) * k / n);
            if all.last() != Some(&x) {
                all.push(x);
            }
        }
    }
    all
}

fn until(mouse: &mut dyn Mouse, from: Point, how: &mut dyn FnMut(&mut dyn Mouse) -> End) -> End {
    let held = Held(mouse);
    let end = how(held.0);
    if end != End::Dropped {
        held.0.walk(from);
        held.0.rest(60);
        if !held.0.home() {
            held.0.cancel();
            held.0.rest(60);
        }
    }
    end
}

fn pass(mouse: &mut dyn Mouse, way: &[Point]) -> End {
    let Some(to) = way.last() else { return End::Broken };
    mouse.rest(90);
    for (i, p) in (1..).zip(way) {
        if mouse.halted() {
            return End::Halted;
        }
        if i % 4 == 0 && !mouse.clear() {
            return End::Covered;
        }
        if !mouse.walk(*p) {
            return End::Broken;
        }
        mouse.rest(14);
    }
    // A slow program takes a moment to see where it is.
    for _ in 0..8 {
        mouse.rest(20);
        if mouse.halted() {
            return End::Halted;
        }
    }
    if !mouse.landed() {
        mouse.walk(*to);
        mouse.rest(40);
        if !mouse.landed() {
            return End::Missed;
        }
    }
    if mouse.clear() { End::Dropped } else { End::Covered }
}

fn follow(mouse: &mut dyn Mouse, line: &[Point]) -> End {
    mouse.rest(30);
    for (i, p) in line.iter().enumerate() {
        if mouse.halted() {
            return End::Halted;
        }
        if i % 16 == 15 && !mouse.clear() {
            return End::Covered;
        }
        if !mouse.walk(*p) {
            return End::Broken;
        }
        mouse.rest(4);
    }
    // A program that was still busy with the points before may lose the last one, and what is dropped there is refused: once it had
    // time, it sees the mouse arrive again.
    if let [.., before, last] = line {
        mouse.rest(100);
        if !mouse.walk(*before) || !mouse.walk(*last) {
            return End::Broken;
        }
    }
    for _ in 0..8 {
        mouse.rest(20);
        if mouse.halted() {
            return End::Halted;
        }
    }
    if mouse.clear() { End::Dropped } else { End::Covered }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A made up mouse, that is asked to stop after so many steps, and whose destination is covered after so many.
    struct Paper {
        stop: usize,
        covered: usize,
        home: bool,
        breaks: usize,
        /// How many times it is not where it should.
        lost: usize,
        steps: usize,
        here: Point,
        said: String,
    }

    impl Mouse for Paper {
        fn walk(&mut self, to: Point) -> bool {
            assert!(self.steps != 77, "a mouse that falls");
            self.steps += 1;
            self.here = to;
            self.steps != self.breaks
        }
        fn halted(&mut self) -> bool {
            self.steps >= self.stop
        }
        fn clear(&mut self) -> bool {
            self.steps < self.covered
        }
        fn landed(&mut self) -> bool {
            self.lost = self.lost.saturating_sub(1);
            self.lost == 0
        }
        fn home(&mut self) -> bool {
            self.home
        }
        fn rest(&mut self, _: u64) {}
        fn cancel(&mut self) {
            self.said.push_str("esc ");
        }
        fn drop(&mut self) {
            self.said.push_str(&format!("{},{}", self.here.0, self.here.1));
        }
    }

    fn paper(stop: usize, covered: usize, home: bool) -> Paper {
        Paper { stop, covered, home, breaks: 99, lost: 0, steps: 0, here: (10, 10), said: String::new() }
    }

    fn straight() -> Vec<Point> {
        route(&[], (10, 10), (170, 330)).expect("a way")
    }

    /// Three monitors: the main one, a tall one at its right and one that stands at its left. The same of src/TestsSpan.cs.
    const WALLS: [Area; 3] = [Area { x: 0, y: 0, w: 1920, h: 1080 }, Area { x: 1920, y: -600, w: 3840, h: 2160 }, Area { x: -1080, y: -420, w: 1080, h: 1920 }];

    #[test]
    fn the_way_is_always_over_a_monitor() {
        let which = |x, y| on(&WALLS, (x, y));
        assert_eq!([which(1919, 1079), which(1920, -600), which(5759, 1559), which(-1080, 1499), which(500, -1), which(5760, 0)], [Some(0), Some(1), Some(1), Some(2), None, None]);
        let close = |x, y| near(&WALLS, (x, y));
        assert_eq!([close(500, -30), close(1900, -300), close(9000, 0), close(-1081, 1501), close(10, 10)], [(500, 0), (1920, -300), (5759, 0), (-1080, 1499), (10, 10)]);
        assert_eq!(near(&[], (5, 6)), (5, 6));
        for (from, to) in [((100, 100), (900, 900)), ((100, 1070), (5000, -590)), ((-1000, 1490), (1900, 10)), ((-1000, -400), (5700, 1500))] {
            let way = route(&WALLS, from, to).expect("a way");
            assert!(way.iter().all(|p| on(&WALLS, *p).is_some()) && way.last() == Some(&to) && (16..=48).contains(&way.len()), "{from:?} {to:?}");
        }
        assert_eq!(route(&WALLS, (100, 500), (3700, 500)).map(|w| w.len()), Some(40));
        assert_eq!((route(&WALLS, (500, 1200), (10, 10)), route(&WALLS, (10, 10), (6000, 0))), (None, None));
        let blind = straight();
        assert_eq!((blind.len(), blind[7], blind[15]), (16, (90, 170), (170, 330)));
        assert!(may("explorer", false) && may("org.gnome.Nautilus", false) && may("Finder", false) && may("chrome", true) && !may("chrome", false) && !may("", false));
    }

    /// On another monitor the mouse may stay beside the place: it goes there once more, and then the thing is brought back.
    #[test]
    fn it_only_lets_go_where_it_was_asked() {
        let run = |lost| {
            let mut m = Paper { lost, ..paper(99, 99, true) };
            let end = go(&mut m, (10, 10), &straight());
            (end, m.said)
        };
        assert_eq!((run(1), run(2)), ((End::Dropped, "170,330".to_owned()), (End::Dropped, "170,330".to_owned())));
        assert_eq!(run(3), (End::Missed, "10,10".to_owned()));
    }

    /// The same cases as `Carry_` of src/TestsAgent.cs.
    #[test]
    fn it_drops_there_or_brings_it_back() {
        let run = |stop, covered, home| {
            let mut m = paper(stop, covered, home);
            let end = go(&mut m, (10, 10), &straight());
            (end, m.said)
        };
        assert_eq!(run(99, 99, true), (End::Dropped, "170,330".to_owned()));
        for stop in [0, 5, 16] {
            assert_eq!(run(stop, 99, true), (End::Halted, "10,10".to_owned()), "{stop}");
        }
        for covered in [6, 16] {
            assert_eq!(run(99, covered, true), (End::Covered, "10,10".to_owned()), "{covered}");
        }
        assert_eq!(run(5, 99, false), (End::Halted, "esc 10,10".to_owned()));
        let mut m = Paper { breaks: 3, ..paper(99, 99, true) };
        assert_eq!((go(&mut m, (10, 10), &straight()), m.said.as_str()), (End::Broken, "10,10"));
    }

    #[test]
    fn a_stroke_goes_through_every_point_or_goes_back() {
        let line = even(&[(10, 10), (170, 10), (170, 100)], 9);
        assert!(line.windows(2).all(|p| (p[1].0 - p[0].0).abs() <= 9 && (p[1].1 - p[0].1).abs() <= 9 && p[0] != p[1]));
        assert!(line.first() == Some(&(10, 10)) && line.contains(&(170, 10)) && line.last() == Some(&(170, 100)));
        assert_eq!((even(&[(5, 5), (5, 5)], 9), even(&[], 9)), (vec![(5, 5)], vec![]));
        let run = |stop, covered, home| {
            let mut m = paper(stop, covered, home);
            let end = along(&mut m, &line);
            (end, m.steps, m.said)
        };
        assert_eq!(run(99, 99, true), (End::Dropped, line.len() + 2, "170,100".to_owned()));
        assert_eq!(run(5, 99, true), (End::Halted, 6, "10,10".to_owned()));
        assert_eq!(run(99, 3, true), (End::Covered, 16, "10,10".to_owned()));
        assert_eq!(run(5, 99, false).2, "esc 10,10");
        let mut m = paper(99, 99, true);
        assert_eq!((along(&mut m, &[]), m.said.as_str()), (End::Broken, "10,10"));
    }

    #[test]
    fn a_fall_on_the_way_also_lets_go() {
        let mut m = Paper { steps: 77, stop: 99, covered: 99, ..paper(99, 99, true) };
        let fell = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| go(&mut m, (0, 0), &[(9, 9)])));
        assert!(fell.is_err() && m.said == "10,10");
    }
}
