//! Nothing stays over letters, eyes or a mouth, unless it was asked for or is made for that, like glasses. Whoever says where a thing goes
//! may be wrong, so it is measured here: what covers them goes to the nearest free place, and when there is none it gets smaller. What is
//! worn on a head goes up on it, hair is cut above the eyes. src/Veil.cs, with its numbers.
use crate::rx::{rx, Rx};
use crate::shapes::{kin, off, Frame, Shape};
use boxbox_guarda::text::plain;

fn eye() -> &'static Rx {
    rx!(r"^(?:olh(?:o|os|inho|inhos)|pupilas?|iris|eyes?|pupils?)\b")
}
fn mouth() -> &'static Rx {
    rx!(r"^(?:bocas?|boquinha|labios?|sorrisos?|mouth|lips?|smile)\b")
}
fn hair() -> &'static Rx {
    rx!(r"\b(?:franj\w*|cabel\w*|mechas?|topete|peruca|juba|crina|hair|fringe|bangs|wig|mane)\b")
}
fn worn() -> &'static Rx {
    rx!(r"\b(?:chapeu\w*|cartola|bone|gorro|touca|boina|coroa|tiara|capuz|laco|lacinho|faixa|quepe|sombrero|turbante|hat|cap|crown|beanie|bow|helmet|capacete)\b")
}
/// What is made to be over the eyes.
fn meant() -> &'static Rx {
    rx!(r"\b(?:oculos|lentes?|mascara\w*|vendas?|vendad\w*|tapa ?olho|viseira|visor|elmo|lupa|binoculos?|monoculo|snorkel|glasses|sunglasses|goggles|mask|blindfold|patch|visor|palpebras?|cilios?|sobrancelhas?|lagrimas?|remela|brilhos?|eyelids?|lash\w*|brows?|eyebrows?|tears?)\b")
}
/// What is made to be on the mouth.
fn mouths() -> &'static Rx {
    rx!(r"\b(?:bigodes?|barba|cavanhaque|chupeta|cachimbo|cigarro|charuto|canudo|linguas?|dentes?|presas?|flauta|apito|gaita|trompete|microfone|nariz|focinho|bico|bochechas?|batom|mustache|moustache|beard|pipe|straw|tongue|teeth|tooth|nose|snout|beak|cheeks?)\b")
}
fn limb() -> &'static Rx {
    rx!(r"\b(?:bracos?|maos?|patas?|patinhas?|pernas?|dedos?|arms?|hands?|paws?|legs?|fingers?)\b")
}

fn is(r: &Rx, s: &Shape) -> bool {
    [&s.id, &s.nick].into_iter().flatten().any(|n| r.hit(&plain(n)))
}

/// One thing that must be seen, and the dots of the sheet where it is.
struct Seen {
    what: usize,
    at: Vec<usize>,
    frame: Frame,
    word: bool,
    lips: bool,
}

/// The sheet as a net of dots, 200 on its longest side.
struct Net {
    w: usize,
    h: usize,
    k: f32,
}

impl Net {
    fn new(sheet: (f32, f32)) -> Net {
        let k = sheet.0.max(sheet.1) / 200.0;
        let many = |v: f32| ((v / k).ceil() as usize).max(4);
        Net { w: many(sheet.0), h: many(sheet.1), k }
    }

    /// The dots a shape covers: its inside, and its line.
    fn put(&self, s: &Shape, m: &mut [bool]) {
        let b = s.frame();
        if s.fill.is_some() {
            for y in ((b.y / self.k) as usize..self.h).take_while(|y| *y as f32 * self.k <= b.bottom()) {
                for x in ((b.x / self.k) as usize..self.w).take_while(|x| *x as f32 * self.k <= b.right()) {
                    let i = y * self.w + x;
                    m[i] = m[i] || s.inside(((x as f32 + 0.5) * self.k, (y as f32 + 0.5) * self.k));
                }
            }
        }
        if s.ink.is_none() {
            return;
        }
        let r = f64::from((s.width / 2.0 / self.k - 0.5).max(0.0)).round_ties_even() as i32;
        for p in s.rim(400) {
            let (cx, cy) = ((p.0 / self.k).floor() as i32, (p.1 / self.k).floor() as i32);
            for y in cy - r..=cy + r {
                for x in cx - r..=cx + r {
                    if let Some(i) = self.index(x, y) {
                        m[i] = true;
                    }
                }
            }
        }
    }

    fn index(&self, x: i32, y: i32) -> Option<usize> {
        (x >= 0 && y >= 0 && x < self.w as i32 && y < self.h as i32).then(|| y as usize * self.w + x as usize)
    }

    fn of<'s>(&self, l: impl IntoIterator<Item = &'s Shape>) -> Vec<bool> {
        let mut m = vec![false; self.w * self.h];
        l.into_iter().filter(|s| s.of.is_none()).for_each(|s| self.put(s, &mut m));
        m
    }
}

fn dots(m: &[bool]) -> Vec<usize> {
    (0..m.len()).filter(|i| m[*i]).collect()
}

fn share(dots: &[usize], m: &[bool]) -> f64 {
    dots.iter().filter(|i| m[**i]).count() as f64 / dots.len().max(1) as f64
}

fn around<'s>(l: impl IntoIterator<Item = &'s Shape>) -> Frame {
    let mut l = l.into_iter();
    let first = l.next().map(Shape::frame).unwrap_or_default();
    l.filter(|s| s.of.is_none()).fold(first, |b, s| b.with(&s.frame()))
}

/// A drawing while its pieces are moved: the pieces stay where they are in the list, and what changes is the order they are painted in.
struct Sheet<'s> {
    l: &'s mut [Shape],
    order: Vec<usize>,
    size: (f32, f32),
    field: Frame,
    net: Net,
}

impl Sheet<'_> {
    fn at(&self, s: usize) -> usize {
        self.order.iter().position(|x| *x == s).unwrap_or(usize::MAX)
    }

    fn up(&self, s: usize) -> Option<usize> {
        let on = self.l[s].on.as_ref().filter(|o| !o.is_empty())?;
        self.order.iter().copied().find(|x| *x != s && self.l[*x].id.as_ref() == Some(on))
    }

    /// The piece, the one it is on, the one that one is on.
    fn line(&self, s: usize) -> Vec<usize> {
        let (mut o, mut next) = (Vec::new(), Some(s));
        while let Some(s) = next.filter(|s| !o.contains(s) && o.len() < 12) {
            o.push(s);
            next = self.up(s);
        }
        o
    }

    fn scene(&self, s: usize) -> bool {
        self.l[s].scene(self.size)
    }

    fn look(&self) -> Vec<Seen> {
        let n = &self.net;
        let one = |&what: &usize| {
            let s = &self.l[what];
            let (word, lips) = (s.text.is_some(), is(mouth(), s));
            if s.of.is_some() || s.lines.is_empty() || !word && !lips && !is(eye(), s) {
                return None;
            }
            let (frame, mut m) = (s.frame(), vec![false; n.w * n.h]);
            if word {
                for y in ((frame.y / n.k) as usize..n.h).take_while(|y| *y as f32 * n.k < frame.bottom()) {
                    for x in ((frame.x / n.k) as usize..n.w).take_while(|x| *x as f32 * n.k < frame.right()) {
                        m[y * n.w + x] = true;
                    }
                }
            } else {
                n.put(s, &mut m);
            }
            Some(Seen { what, at: dots(&m), frame, word, lips }).filter(|e| !e.at.is_empty())
        };
        self.order.iter().filter_map(one).collect()
    }

    /// The first thing that covers something it should not, with the ones it covers.
    fn covers(&self, all: &[Seen], done: &[usize], only: Option<&[usize]>) -> Option<(usize, Vec<usize>)> {
        for (j, &s) in self.order.iter().enumerate().skip(1) {
            let shape = &self.l[s];
            if shape.of.is_some() || shape.tone.is_some() || shape.text.is_some() || shape.fill.is_none() && shape.width < self.net.k || self.scene(s) {
                continue;
            }
            let (mut m, mut root, mut hit) = (None, None, Vec::new());
            for (n, e) in all.iter().enumerate() {
                if self.at(e.what) > j || !shape.frame().meets(&e.frame) {
                    continue;
                }
                let (face, way) = (self.line(e.what), self.line(s));
                if face.contains(&s) || way.iter().any(|x| all.iter().any(|q| q.what == *x)) {
                    continue;
                }
                // The whole thing it is a part of, up to what the face is on.
                let mut own = vec![s];
                own.extend(way.iter().skip(1).copied().take_while(|p| !(face.contains(p) || self.scene(*p) || self.at(*p) < self.at(e.what) && self.l[*p].frame().holds(&e.frame))));
                let r = own[own.len() - 1];
                if done.contains(&r) || only.map_or(self.l[r].free, |o| !o.contains(&r)) {
                    continue;
                }
                let allowed = |x: &usize| {
                    let x = &self.l[*x];
                    !e.word && (is(meant(), x) || is(limb(), x) || e.lips && is(mouths(), x)) || x.id.is_some() && face.iter().any(|f| self.l[*f].back == x.id)
                };
                if own.iter().any(allowed) {
                    continue;
                }
                // An eyelid, a cheek: part of the same face.
                let part = |on: usize| {
                    face.contains(&on) && (self.l[r].id.is_none() && self.l[r].area() < 3.0 * self.l[e.what].area() || off(self.l[r].fill, self.l[on].fill) < 60)
                };
                if !e.word && r == s && self.up(r).is_some_and(part) {
                    continue;
                }
                let m = m.get_or_insert_with(|| self.net.of([shape]));
                let over = e.at.iter().filter(|i| m[**i]).count();
                if over as f64 <= e.at.len() as f64 * if e.word { 0.015 } else { 0.12 } {
                    continue;
                }
                if *root.get_or_insert(r) == r {
                    hit.push(n);
                }
            }
            if let Some(root) = root {
                return Some((root, hit));
            }
        }
        None
    }

    /// Takes it to the nearest place where it covers nothing. false: there is none.
    fn away(&mut self, root: usize, all: &[Seen], hit: &[usize]) -> bool {
        let (face, first) = (self.line(all[hit[0]].what), all[hit[0]].frame);
        let kin: Vec<usize> = kin(self.l, &self.order, root).into_iter().filter(|s| !face.contains(s)).collect();
        let word = hit.iter().any(|e| all[*e].word);
        if !word && is(hair(), &self.l[root]) {
            self.cut(&kin, all, hit);
            return true;
        }
        let n = &self.net;
        let mut keep = vec![false; n.w * n.h];
        for e in all.iter().filter(|e| !(kin.contains(&e.what) || e.lips && is(mouths(), &self.l[root]))) {
            for i in &e.at {
                let (x, y) = ((i % n.w) as i32, (i / n.w) as i32);
                (-1..2).flat_map(|v| (-1..2).map(move |u| (u, v))).filter_map(|(u, v)| n.index(x + u, y + v)).for_each(|i| keep[i] = true);
            }
        }
        let these = || kin.iter().map(|s| &self.l[*s]);
        let mine = dots(&n.of(these()));
        if mine.is_empty() || mine.len() as f64 > (n.w * n.h) as f64 * 0.3 {
            return false;
        }
        let is_worn = is(worn(), &self.l[root]);
        let mut on = self.up(root).filter(|s| !self.scene(*s));
        // Worn on the head that has the eyes, whatever it was said to be on.
        if !word && is_worn {
            on = face.iter().copied().find(|s| !is(eye(), &self.l[*s]) && !is(mouth(), &self.l[*s])).or(on);
        }
        let tied = on.filter(|_| !word);
        let (mut hold, mut busy, mut held) = (None, vec![false; n.w * n.h], 0.0);
        if let Some(on) = tied {
            hold = Some(n.of([&self.l[on]])).filter(|h| share(&mine, h) != 0.0);
        } else {
            let mut frame = on;
            if frame.is_none() {
                let mut least = f64::MAX;
                for &s in self.order.iter().take_while(|s| **s != root) {
                    let x = &self.l[s];
                    if kin.contains(&s) || x.fill.is_none() || x.text.is_some() || self.scene(s) {
                        continue;
                    }
                    let big = x.area();
                    if big < least && big > f64::from(mine.len() as f32 * n.k * n.k) * 1.5 && share(&mine, &n.of([x])) > 0.85 {
                        (frame, least) = (Some(s), big);
                    }
                }
            }
            if let Some(b) = frame {
                let m = n.of([&self.l[b]]);
                held = share(&mine, &m).min(0.985);
                hold = Some(m);
            }
            let under = frame.map_or(Vec::new(), |b| self.line(b));
            for &s in &self.order {
                let x = &self.l[s];
                if x.of.is_none() && x.text.is_none() && !kin.contains(&s) && !under.contains(&s) && !self.scene(s) && frame.is_none_or(|b| !x.frame().holds(&self.l[b].frame())) {
                    n.put(x, &mut busy);
                }
            }
        }
        let b = around(these());
        let up = tied.is_some() && (is_worn || b.y + b.h / 2.0 < first.y + first.h / 2.0);
        let (was, casts, field) = (share(&mine, &busy), self.l[root].casts, self.field);
        for k in [1.0_f32, 0.85, 0.72, 0.6, 0.5, 0.4] {
            let mid = (b.x + b.w / 2.0, if up { b.bottom() } else { b.y + b.h / 2.0 });
            let small = |p: (f32, f32)| (mid.0 + (p.0 - mid.0) * k, mid.1 + (p.1 - mid.1) * k);
            let copy: Vec<Shape> = these()
                .map(|s| {
                    let mut s = s.clone();
                    s.bend(small);
                    s.width *= k;
                    s
                })
                .collect();
            let (c, dots) = (around(&copy), dots(&n.of(&copy)));
            if dots.is_empty() {
                return false;
            }
            let (mut x0, mut x1) = (((field.x - c.x) / n.k).ceil() as i32, ((field.right() - c.right()) / n.k).floor() as i32);
            let (y0, mut y1) = (((field.y - c.y) / n.k).ceil() as i32, ((field.bottom() - c.bottom()) / n.k).floor() as i32);
            if up {
                let far = (b.w * 0.12 / n.k) as i32;
                (y1, x0, x1) = (y1.min(0), x0.max(-far), x1.min(far));
            }
            let (mut best, many) = (None::<(i32, i32, i32)>, dots.len() as f64);
            for dy in y0..=y1 {
                for dx in x0..=x1 {
                    let cost = dx * dx * if up { 4 } else { 1 } + dy * dy * if casts { 9 } else { 1 };
                    if best.is_some_and(|b| cost >= b.0) {
                        continue;
                    }
                    let (mut touch, mut crowd, mut bad) = (0, 0, false);
                    for i in &dots {
                        let Some(j) = n.index((i % n.w) as i32 + dx, (i / n.w) as i32 + dy) else { continue };
                        if keep[j] {
                            bad = true;
                            break;
                        }
                        touch += i32::from(hold.as_ref().is_some_and(|h| h[j]));
                        crowd += i32::from(busy[j]);
                    }
                    let loose = hold.is_some() && f64::from(touch) < if tied.is_some() { (many * 0.03).max(2.0) } else { many * held };
                    if !bad && !loose && f64::from(crowd) <= many * (was + 0.03) {
                        best = Some((cost, dx, dy));
                    }
                }
            }
            let Some((_, bx, by)) = best else { continue };
            let step = n.k;
            for s in &kin {
                let s = &mut self.l[*s];
                s.bend(|p| {
                    let q = small(p);
                    (q.0 + bx as f32 * step, q.1 + by as f32 * step)
                });
                if s.ink.is_some() {
                    s.width = s.width.min(3.0).max(s.width * k);
                }
            }
            return true;
        }
        false
    }

    /// Hair stays on the head: only the part that falls over the eyes is cut, right above them, and at the sides it falls as it did.
    fn cut(&mut self, kin: &[usize], all: &[Seen], hit: &[usize]) {
        let k = self.net.k;
        for s in kin {
            let s = &mut self.l[*s];
            for (i, w) in s.lines.iter_mut().enumerate().filter(|(_, w)| !w.is_empty()) {
                let n = if s.fill.is_some() || s.closed.get(i).copied().unwrap_or(false) { w.len() } else { w.len() - 1 };
                let mut o = Vec::new();
                for i in 0..n {
                    let (a, b) = (w[i], w[(i + 1) % w.len()]);
                    let d = f64::from((a.0 - b.0) * (a.0 - b.0) + (a.1 - b.1) * (a.1 - b.1)).sqrt();
                    let parts = ((d / f64::from(k)) as i32).clamp(1, 200);
                    o.extend((0..parts).map(|j| (a.0 + (b.0 - a.0) * j as f32 / parts as f32, a.1 + (b.1 - a.1) * j as f32 / parts as f32)));
                }
                if n < w.len() {
                    o.push(w[w.len() - 1]);
                }
                *w = o;
            }
            let half = s.width / 2.0;
            s.bend(|mut p| {
                for e in hit.iter().map(|e| &all[*e].frame) {
                    let off = (e.x - k - p.0).max(p.0 - e.right() - k).max(0.0);
                    let most = e.y - 1.5 * k - half + off * 1.6;
                    if p.1 > most && off < e.h {
                        p.1 = most;
                    }
                }
                p
            });
        }
    }
}

/// `only`: the pieces that may move; None is all of them. `field`: where they may be. `asked`: the request, that may want it covered. What
/// is said back is what still covers something, for who drew it to change.
pub fn lift(shapes: &mut Vec<Shape>, size: (f32, f32), field: Frame, only: Option<&[usize]>, asked: &str) -> Vec<String> {
    let (order, notes) = lifted(shapes, size, field, only, asked);
    *shapes = order.into_iter().map(|i| std::mem::take(&mut shapes[i])).collect();
    notes
}

/// The same, with the pieces where they were and the order they are painted in said apart.
pub(crate) fn lifted(shapes: &mut Vec<Shape>, size: (f32, f32), field: Frame, only: Option<&[usize]>, asked: &str) -> (Vec<usize>, Vec<String>) {
    let (order, mut notes) = ((0..shapes.len()).collect(), Vec::new());
    let cover = rx!(r"\b(?:cobr\w*|tap\w*|escond\w*|na frente d\w*|por cima d\w*|em cima d\w*|sobre|cover\w*|hid\w*|over|in front of)\b.{0,24}\b(?:olh\w*|boca|rosto|cara|letr\w*|texto|nome|palavra|escrit\w*|eyes?|mouth|face|letters?|text|words?)\b");
    if shapes.len() < 2 || cover.hit(&plain(asked)) {
        return (order, notes);
    }
    let mut t = Sheet { l: shapes, order, size, field, net: Net::new(size) };
    let mut done = Vec::new();
    for _ in 0..12 {
        let all = t.look();
        let Some((root, hit)) = t.covers(&all, &done, only) else { break };
        done.push(root);
        if t.away(root, &all, &hit) {
            continue;
        }
        if hit.iter().any(|e| all[*e].word) {
            // No place for both: the letters go over it.
            let kin = kin(t.l, &t.order, root);
            let last = kin.iter().map(|k| t.at(*k)).max().unwrap_or(0);
            for e in hit.iter().map(|e| &all[*e]).filter(|e| e.word && !kin.contains(&e.what)) {
                t.order.retain(|s| *s != e.what);
                t.order.insert(last, e.what);
            }
        } else if t.l[root].tag > 0 {
            notes.push(format!("a forma {} tapa os olhos ou a boca", t.l[root].tag));
        }
    }
    (t.order, notes)
}
