//! Taking something from one place to another with the button down: the class Carry of src/Fingers.cs. It only lets go at the end
//! when the end is still there; otherwise the thing goes back to where it came from.

/// A point of the screen.
pub type Point = (i32, i32);

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum End {
    Dropped,
    /// The person asked to stop.
    Halted,
    /// Another window came in the way.
    Covered,
    /// The system does not move the mouse any more.
    Broken,
}

/// A mouse whose button is already down.
pub trait Mouse {
    /// false when it did not move.
    fn walk(&mut self, to: Point) -> bool;
    /// It was asked to stop.
    fn halted(&mut self) -> bool;
    /// The destination still is what it was.
    fn clear(&mut self) -> bool;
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

pub fn go(mouse: &mut dyn Mouse, from: Point, to: Point) -> End {
    until(mouse, from, &mut |m| way(m, from, to))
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

fn way(mouse: &mut dyn Mouse, from: Point, to: Point) -> End {
    mouse.rest(90);
    for i in 1..=16 {
        if mouse.halted() {
            return End::Halted;
        }
        if i % 4 == 0 && !mouse.clear() {
            return End::Covered;
        }
        if !mouse.walk((from.0 + (to.0 - from.0) * i / 16, from.1 + (to.1 - from.1) * i / 16)) {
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
        Paper { stop, covered, home, breaks: 99, steps: 0, here: (10, 10), said: String::new() }
    }

    /// The same cases as `Carry_` of src/TestsAgent.cs.
    #[test]
    fn it_drops_there_or_brings_it_back() {
        let run = |stop, covered, home| {
            let mut m = paper(stop, covered, home);
            let end = go(&mut m, (10, 10), (170, 330));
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
        assert_eq!((go(&mut m, (10, 10), (170, 330)), m.said.as_str()), (End::Broken, "10,10"));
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
        let fell = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| go(&mut m, (0, 0), (9, 9))));
        assert!(fell.is_err() && m.said == "10,10");
    }
}
