//! A line to the D-Bus of the session that stays open: what the portals allow is only allowed while it is. The numbers and the
//! limits are the ones of the D-Bus specification. Whatever comes from it is measured before it is believed.
use std::collections::VecDeque;
use std::io::{ErrorKind, Read, Write};
use std::path::PathBuf;
use std::time::{Duration, Instant};

/// How long whoever answers by itself may take. People are given more, by who asks them.
pub(crate) const LATE: Duration = Duration::from_secs(8);
/// The largest message that is read, and the most things in it. What the portals say is far smaller.
const BIGGEST: usize = 1 << 20;
const MOST: usize = 50_000;
/// How deep one thing can be inside of others, and how many files can come with one message.
const DEEPEST: u8 = 32;
const GIFTS: usize = 16;
/// The news that nobody took yet.
const WAITING: usize = 256;

pub(crate) const BUS: [&str; 3] = ["org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus"];

type Said<T> = Result<T, String>;

/// An open file that came, that is read up to so many bytes and for so long.
pub(crate) type Gift = Box<dyn FnOnce(usize, Duration) -> std::io::Result<Vec<u8>> + Send>;

pub(crate) trait Line: Read + Write + Send {
    /// The first file that came and was not taken yet.
    fn gift(&mut self) -> Option<Gift>;
}

#[cfg(unix)]
impl Line for boxbox_sistema::line::Line {
    fn gift(&mut self) -> Option<Gift> {
        let gift = boxbox_sistema::line::Line::gift(self)?;
        Some(Box::new(move |most, time| gift.drain(most, time)))
    }
}

/// Where a bus can be.
#[derive(Debug, Clone, PartialEq, Eq)]
pub(crate) enum Place {
    File(PathBuf),
    /// A name that is in no folder.
    Name(Vec<u8>),
}

#[cfg(unix)]
pub(crate) fn open(place: &Place) -> std::io::Result<Box<dyn Line>> {
    use boxbox_sistema::line::Line;
    Ok(Box::new(match place {
        Place::File(path) => Line::open(path)?,
        Place::Name(name) => Line::named(name)?,
    }))
}

#[cfg(not(unix))]
pub(crate) fn open(_place: &Place) -> std::io::Result<Box<dyn Line>> {
    Err(ErrorKind::Unsupported.into())
}

#[cfg(unix)]
use boxbox_sistema::line::me;

#[cfg(not(unix))]
fn me() -> u32 {
    0
}

/// The places of an address like "unix:path=/run/user/1000/bus,guid=0;unix:abstract=x", in their order.
pub(crate) fn places(address: &str) -> Vec<Place> {
    let bytes = |s: &str| -> Option<Vec<u8>> {
        let (b, mut all, mut at) = (s.as_bytes(), Vec::new(), 0);
        while let Some(c) = b.get(at) {
            if *c == b'%' {
                all.push(u8::from_str_radix(s.get(at + 1..at + 3)?, 16).ok()?);
                at += 3;
            } else {
                all.push(*c);
                at += 1;
            }
        }
        (!all.is_empty() && !all.contains(&0)).then_some(all)
    };
    let one = |l: &str| {
        let (key, value) = l.split_once('=')?;
        match key {
            "path" => Some(Place::File(String::from_utf8(bytes(value)?).ok()?.into())),
            "abstract" => bytes(value).map(Place::Name),
            _ => None,
        }
    };
    address.split(';').filter_map(|a| a.trim().strip_prefix("unix:")?.split(',').find_map(one)).collect()
}

// ---- what is said

/// One thing that is said. Its kind is written beside it, in the signature, and not here.
#[derive(Debug, Clone, PartialEq)]
pub(crate) enum V {
    Byte(u8),
    Flag(bool),
    Int(i64),
    Word(u64),
    Real(f64),
    /// Also the paths and the signatures.
    Text(String),
    List(Vec<V>),
    /// Several things that go together, or a key and what it has.
    Group(Vec<V>),
    /// Anything, with its signature.
    Any(String, Box<V>),
}

impl V {
    pub(crate) fn text(s: &str) -> V {
        V::Text(s.to_owned())
    }

    /// One option: its name, the signature of what it has, and what it has.
    pub(crate) fn option(name: &str, sig: &str, v: V) -> V {
        V::Group(vec![V::text(name), V::Any(sig.to_owned(), Box::new(v))])
    }

    pub(crate) fn str(&self) -> Option<&str> {
        if let V::Text(s) = self { Some(s) } else { None }
    }

    pub(crate) fn word(&self) -> Option<u64> {
        if let V::Word(n) = self { Some(*n) } else { None }
    }

    pub(crate) fn int(&self) -> Option<i64> {
        if let V::Int(n) = self { Some(*n) } else { None }
    }

    pub(crate) fn flag(&self) -> Option<bool> {
        if let V::Flag(b) = self { Some(*b) } else { None }
    }

    /// What is in a list or in a group, nothing when it is neither.
    pub(crate) fn list(&self) -> &[V] {
        if let V::List(l) | V::Group(l) = self { l } else { &[] }
    }

    /// What an `a{sv}` has under this name.
    pub(crate) fn get(&self, name: &str) -> Option<&V> {
        self.list().iter().find_map(|x| match x.list() {
            [V::Text(n), V::Any(_, v)] if n == name => Some(&**v),
            _ => None,
        })
    }
}

/// How long the first whole kind of this signature is. None when it is not one.
fn first(sig: &[u8], lists: u8, groups: u8) -> Option<usize> {
    const PLAIN: &[u8] = b"ybnqiuxtdsogh";
    match *sig.first()? {
        b'a' if lists == DEEPEST => None,
        b'a' if sig.get(1) == Some(&b'{') => {
            PLAIN.contains(sig.get(2)?).then_some(())?;
            if groups == DEEPEST {
                return None;
            }
            let n = 3 + first(sig.get(3..)?, lists + 1, groups + 1)?;
            (sig.get(n) == Some(&b'}')).then_some(n + 1)
        }
        b'a' => Some(1 + first(&sig[1..], lists + 1, groups)?),
        b'(' if groups < DEEPEST => {
            let mut n = 1;
            while *sig.get(n)? != b')' {
                n += first(&sig[n..], lists, groups + 1)?;
            }
            (n > 1).then_some(n + 1)
        }
        b'v' => Some(1),
        c if PLAIN.contains(&c) => Some(1),
        _ => None,
    }
}

/// The kinds of a signature, one by one. None when something in it is not a kind.
fn kinds(sig: &str) -> Option<Vec<&str>> {
    if sig.len() > 255 {
        return None;
    }
    let (mut l, mut left) = (Vec::new(), sig);
    while !left.is_empty() {
        let n = first(left.as_bytes(), 0, 0)?;
        l.push(left.get(..n)?);
        left = &left[n..];
    }
    Some(l)
}

/// What is inside of "(...)" or "{...}". The key and the value of the second are two kinds as well.
fn inside(sig: &str) -> Option<Vec<&str>> {
    kinds(sig.get(1..sig.len() - 1)?)
}

fn align(sig: &str) -> usize {
    match sig.as_bytes().first() {
        Some(b'n' | b'q') => 2,
        Some(b'b' | b'i' | b'u' | b's' | b'o' | b'a' | b'h') => 4,
        Some(b'x' | b't' | b'd' | b'(' | b'{') => 8,
        _ => 1,
    }
}

/// "/", or "/one/two_2".
fn path(s: &str) -> bool {
    let word = |p: &str| !p.is_empty() && p.bytes().all(|b| b.is_ascii_alphanumeric() || b == b'_');
    s == "/" || s.strip_prefix('/').is_some_and(|r| r.split('/').all(word))
}

fn fill(out: &mut Vec<u8>, to: usize) {
    out.resize(out.len().div_ceil(to) * to, 0);
}

/// Writes one thing of this kind. None when it is of another one or does not fit.
fn put(out: &mut Vec<u8>, sig: &str, v: &V) -> Option<()> {
    fill(out, align(sig));
    match (sig.as_bytes().first()?, v) {
        (b'y', V::Byte(b)) => out.push(*b),
        (b'b', V::Flag(b)) => out.extend(u32::from(*b).to_le_bytes()),
        (b'n', V::Int(n)) => out.extend(i16::try_from(*n).ok()?.to_le_bytes()),
        (b'i', V::Int(n)) => out.extend(i32::try_from(*n).ok()?.to_le_bytes()),
        (b'x', V::Int(n)) => out.extend(n.to_le_bytes()),
        (b'q', V::Word(n)) => out.extend(u16::try_from(*n).ok()?.to_le_bytes()),
        (b'u' | b'h', V::Word(n)) => out.extend(u32::try_from(*n).ok()?.to_le_bytes()),
        (b't', V::Word(n)) => out.extend(n.to_le_bytes()),
        (b'd', V::Real(n)) => out.extend(n.to_le_bytes()),
        (b's' | b'o', V::Text(s)) if !s.contains('\0') && (sig == "s" || path(s)) => {
            out.extend(u32::try_from(s.len()).ok()?.to_le_bytes());
            out.extend_from_slice(s.as_bytes());
            out.push(0);
        }
        (b'g', V::Text(s)) => {
            kinds(s)?;
            out.push(s.len() as u8);
            out.extend_from_slice(s.as_bytes());
            out.push(0);
        }
        (b'v', V::Any(kind, v)) => {
            (kinds(kind)?.len() == 1).then_some(())?;
            put(out, "g", &V::text(kind))?;
            put(out, kind, v)?;
        }
        (b'a', V::List(l)) => {
            let (kind, size) = (&sig[1..], out.len());
            out.extend([0; 4]);
            fill(out, align(kind));
            let from = out.len();
            l.iter().try_for_each(|x| put(out, kind, x))?;
            let many = (out.len() - from) as u32;
            out[size..size + 4].copy_from_slice(&many.to_le_bytes());
        }
        (b'(' | b'{', V::Group(l)) => {
            let kinds = inside(sig)?;
            (kinds.len() == l.len()).then_some(())?;
            kinds.iter().zip(l).try_for_each(|(k, x)| put(out, k, x))?;
        }
        _ => return None,
    }
    Some(())
}

/// Reads a message. The places count from its beginning.
struct In<'a> {
    b: &'a [u8],
    at: usize,
    big: bool,
    /// How many things can still be read.
    left: usize,
}

impl<'a> In<'a> {
    fn take(&mut self, many: usize) -> Option<&'a [u8]> {
        let b = self.b.get(self.at..self.at.checked_add(many)?)?;
        self.at += many;
        Some(b)
    }

    /// What is between two things is always zero.
    fn skip(&mut self, to: usize) -> Option<()> {
        let many = self.at.div_ceil(to) * to - self.at;
        self.take(many)?.iter().all(|b| *b == 0).then_some(())
    }

    /// The number that so many bytes are.
    fn number(&mut self, many: usize) -> Option<u64> {
        self.skip(many)?;
        let (b, big) = (self.take(many)?, self.big);
        Some((0..many).fold(0, |n, i| n << 8 | u64::from(b[if big { i } else { many - 1 - i }])))
    }

    fn word(&mut self, size: usize) -> Option<String> {
        let b = self.take(size)?;
        (self.take(1)? == [0] && !b.contains(&0)).then_some(())?;
        String::from_utf8(b.to_vec()).ok()
    }

    /// One thing of this kind, that is inside of so many others.
    fn get(&mut self, sig: &str, deep: u8) -> Option<V> {
        self.left = self.left.checked_sub(1)?;
        if deep > 2 * DEEPEST {
            return None;
        }
        self.skip(align(sig))?;
        Some(match *sig.as_bytes().first()? {
            b'y' => V::Byte(self.take(1)?[0]),
            b'b' => match self.number(4)? {
                n @ 0..=1 => V::Flag(n == 1),
                _ => return None,
            },
            b'n' => V::Int(i64::from(self.number(2)? as i16)),
            b'i' => V::Int(i64::from(self.number(4)? as i32)),
            b'x' => V::Int(self.number(8)? as i64),
            b'q' => V::Word(self.number(2)?),
            b'u' | b'h' => V::Word(self.number(4)?),
            b't' => V::Word(self.number(8)?),
            b'd' => V::Real(f64::from_bits(self.number(8)?)),
            b's' | b'o' => {
                let size = self.number(4)? as usize;
                let s = self.word(size)?;
                (sig == "s" || path(&s)).then_some(())?;
                V::Text(s)
            }
            b'g' => {
                let size = usize::from(self.take(1)?[0]);
                let s = self.word(size)?;
                kinds(&s)?;
                V::Text(s)
            }
            b'v' => {
                let V::Text(kind) = self.get("g", deep + 1)? else { return None };
                (kinds(&kind)?.len() == 1).then_some(())?;
                let v = self.get(&kind, deep + 1)?;
                V::Any(kind, Box::new(v))
            }
            b'a' => {
                let (size, kind) = (self.number(4)? as usize, sig.get(1..)?);
                self.skip(align(kind))?;
                let end = self.at.checked_add(size).filter(|end| *end <= self.b.len())?;
                let mut l = Vec::new();
                while self.at < end {
                    l.push(self.get(kind, deep + 1)?);
                }
                (self.at == end).then_some(())?;
                V::List(l)
            }
            b'(' | b'{' => V::Group(inside(sig)?.into_iter().map(|k| self.get(k, deep + 1)).collect::<Option<_>>()?),
            _ => return None,
        })
    }
}

// ---- messages

pub(crate) const CALL: u8 = 1;
pub(crate) const REPLY: u8 = 2;
pub(crate) const ERROR: u8 = 3;
pub(crate) const SIGNAL: u8 = 4;

/// The names of what goes in the head of a message, by their numbers.
const NAMES: [(u8, &str); 9] = [(1, "o"), (2, "s"), (3, "s"), (4, "s"), (5, "u"), (6, "s"), (7, "s"), (8, "g"), (9, "u")];

/// One message.
#[derive(Default)]
pub(crate) struct Note {
    pub(crate) kind: u8,
    pub(crate) serial: u32,
    /// Which of ours it answers.
    pub(crate) reply: u32,
    pub(crate) path: String,
    pub(crate) interface: String,
    pub(crate) member: String,
    pub(crate) error: String,
    pub(crate) sender: String,
    pub(crate) body: Vec<V>,
    pub(crate) gifts: Vec<Gift>,
}

impl Note {
    pub(crate) fn is(&self, interface: &str, member: &str) -> bool {
        self.kind == SIGNAL && self.interface == interface && self.member == member
    }
}

/// Writes a whole message. The head is told as (number, what it has), without the signature, that is put here.
pub(crate) fn write(kind: u8, serial: u32, mut head: Vec<(u8, V)>, sig: &str, body: &[V]) -> Option<Vec<u8>> {
    let mut end = Vec::new();
    let all = kinds(sig)?;
    (all.len() == body.len()).then_some(())?;
    all.iter().zip(body).try_for_each(|(k, v)| put(&mut end, k, v))?;
    if !sig.is_empty() {
        head.push((8, V::text(sig)));
    }
    let named = |(n, v): (u8, V)| {
        let sig = NAMES.iter().find(|x| x.0 == n)?.1;
        Some(V::Group(vec![V::Byte(n), V::Any(sig.to_owned(), Box::new(v))]))
    };
    let head = V::List(head.into_iter().map(named).collect::<Option<_>>()?);
    let mut out = vec![b'l', kind, 0, 1];
    out.extend(u32::try_from(end.len()).ok()?.to_le_bytes());
    out.extend(serial.to_le_bytes());
    put(&mut out, "a(yv)", &head)?;
    fill(&mut out, 8);
    out.extend(end);
    (out.len() <= BIGGEST).then_some(out)
}

/// How long the message that begins with these 16 bytes is, None when it is not one or is too large.
pub(crate) fn size(head: &[u8]) -> Option<usize> {
    let big = match head.first()? {
        b'l' => false,
        b'B' => true,
        _ => return None,
    };
    (head.get(3) == Some(&1)).then_some(())?;
    let mut read = In { b: head, at: 4, big, left: MOST };
    let (body, _, fields) = (read.number(4)? as usize, read.number(4)?, read.number(4)? as usize);
    let all = fields.checked_add(16)?.checked_next_multiple_of(8)?.checked_add(body)?;
    (all <= BIGGEST).then_some(all)
}

/// Reads a whole message, and how many files come with it.
pub(crate) fn read(b: &[u8]) -> Option<(Note, usize)> {
    (size(b)? == b.len()).then_some(())?;
    let mut read = In { b, at: 8, big: b[0] == b'B', left: MOST };
    let mut n = Note { kind: b[1], serial: read.number(4)? as u32, ..Note::default() };
    (n.serial != 0 && n.kind != 0).then_some(())?;
    let (mut sig, mut gifts) = (String::new(), 0);
    for field in read.get("a(yv)", 0)?.list() {
        let [V::Byte(number), V::Any(kind, v)] = field.list() else { return None };
        let Some((_, right)) = NAMES.iter().find(|x| x.0 == *number) else { continue };
        (kind == right).then_some(())?;
        let text = || v.str().map(str::to_owned);
        match number {
            1 => n.path = text()?,
            2 => n.interface = text()?,
            3 => n.member = text()?,
            4 => n.error = text()?,
            5 => n.reply = v.word()? as u32,
            7 => n.sender = text()?,
            8 => sig = text()?,
            9 => gifts = v.word()? as usize,
            _ => {}
        }
    }
    read.skip(8)?;
    for kind in kinds(&sig)? {
        n.body.push(read.get(kind, 0)?);
    }
    (read.at == b.len() && gifts <= GIFTS).then_some((n, gifts))
}

// ---- the line

/// Why something that was asked did not happen.
#[derive(Debug, Clone, PartialEq, Eq)]
pub(crate) enum Fault {
    /// Whoever was asked said no: the name of the error and what it says.
    No(String, String),
    /// The line is not there any more, or nobody answered.
    Fell(String),
}

impl Fault {
    pub(crate) fn says(self) -> String {
        match self {
            Fault::No(name, says) if says.trim().is_empty() => name,
            Fault::No(_, says) | Fault::Fell(says) => says,
        }
    }
}

pub(crate) struct Bus {
    line: Box<dyn Line>,
    had: Vec<u8>,
    serial: u32,
    /// Our name in it, like ":1.42".
    pub(crate) name: String,
    /// The signals that came and nobody took.
    pub(crate) news: VecDeque<Note>,
    /// Why it cannot be used any more. After one broken message nothing that follows can be believed.
    fallen: Option<String>,
}

const BROKEN: &str = "o D-Bus respondeu de um jeito que eu não entendi";

impl Bus {
    /// The bus of the session of the person.
    pub(crate) fn session() -> Said<Bus> {
        let says = |name: &str| std::env::var(name).ok().filter(|v| !v.is_empty());
        let mut all = places(&says("DBUS_SESSION_BUS_ADDRESS").unwrap_or_default());
        if let (true, Some(folder)) = (all.is_empty(), says("XDG_RUNTIME_DIR")) {
            all.push(Place::File(PathBuf::from(folder).join("bus")));
        }
        let mut last = "não achei o D-Bus desta sessão".to_owned();
        for place in all {
            match open(&place).map_err(|e| format!("o D-Bus desta sessão não atendeu: {e}")).and_then(Bus::begin) {
                Ok(bus) => return Ok(bus),
                Err(why) => last = why,
            }
        }
        Err(last)
    }

    /// Says who we are, by the number of the person in this system, and gets a name.
    pub(crate) fn begin(line: Box<dyn Line>) -> Said<Bus> {
        let mut bus = Bus { line, had: Vec::new(), serial: 0, name: String::new(), news: VecDeque::new(), fallen: None };
        let who: String = me().to_string().bytes().map(|b| format!("{b:02x}")).collect();
        let until = Instant::now() + LATE;
        bus.send(format!("\0AUTH EXTERNAL {who}\r\n").as_bytes())?;
        if !bus.words(until)?.starts_with("OK") {
            return Err("o D-Bus desta sessão não me aceitou".to_owned());
        }
        // Without it only what was copied cannot be read, and who needs it finds no file.
        bus.send(b"NEGOTIATE_UNIX_FD\r\n")?;
        bus.words(until)?;
        bus.send(b"BEGIN\r\n")?;
        let hello = bus.ask([BUS[0], BUS[1], BUS[2], "Hello"], "", &[], LATE).map_err(Fault::says)?;
        bus.name = hello.body.first().and_then(V::str).filter(|n| n.starts_with(':')).ok_or(BROKEN)?.to_owned();
        Ok(bus)
    }

    fn send(&mut self, what: &[u8]) -> Said<()> {
        self.line.write_all(what).and_then(|()| self.line.flush()).map_err(|e| format!("a ligação com o D-Bus caiu: {e}"))
    }

    /// Waits until so many bytes are there. false when the time is over.
    fn wait(&mut self, many: usize, until: Instant) -> Said<bool> {
        let mut piece = [0; 16 * 1024];
        while self.had.len() < many {
            match self.line.read(&mut piece) {
                Ok(0) => return Err("o D-Bus fechou a ligação".to_owned()),
                Ok(n) => self.had.extend_from_slice(&piece[..n]),
                Err(e) if matches!(e.kind(), ErrorKind::Interrupted | ErrorKind::WouldBlock | ErrorKind::TimedOut) => {
                    if Instant::now() >= until {
                        return Ok(false);
                    }
                }
                Err(e) => return Err(format!("a ligação com o D-Bus caiu: {e}")),
            }
        }
        Ok(true)
    }

    fn take(&mut self, many: usize) -> Vec<u8> {
        let rest = self.had.split_off(many.min(self.had.len()));
        std::mem::replace(&mut self.had, rest)
    }

    /// One line of the beginning, that is still spoken in words.
    fn words(&mut self, until: Instant) -> Said<String> {
        loop {
            if let Some(end) = self.had.windows(2).position(|w| w == b"\r\n") {
                return Ok(String::from_utf8_lossy(&self.take(end + 2)).trim().to_owned());
            }
            if self.had.len() > 4096 {
                return Err(BROKEN.to_owned());
            }
            if !self.wait(self.had.len() + 1, until)? {
                return Err("o D-Bus desta sessão não respondeu".to_owned());
            }
        }
    }

    /// The next message, None when the time is over.
    fn next(&mut self, until: Instant) -> Said<Option<Note>> {
        if let Some(why) = &self.fallen {
            return Err(why.clone());
        }
        let r = self.message(until);
        if let Err(why) = &r {
            self.fallen = Some(why.clone());
        }
        r
    }

    fn message(&mut self, until: Instant) -> Said<Option<Note>> {
        if !self.wait(16, until)? {
            return Ok(None);
        }
        let many = size(&self.had[..16]).ok_or(BROKEN)?;
        if !self.wait(many, until)? {
            return Ok(None);
        }
        let b = self.take(many);
        let (mut note, gifts) = read(&b).ok_or(BROKEN)?;
        for _ in 0..gifts {
            note.gifts.push(self.line.gift().ok_or(BROKEN)?);
        }
        Ok(Some(note))
    }

    fn keep(&mut self, note: Note) {
        if note.kind == SIGNAL {
            if self.news.len() >= WAITING {
                self.news.pop_front();
            }
            self.news.push_back(note);
        }
    }

    /// Calls [who, path, interface, method] and waits for the answer. The news that come before it are kept.
    pub(crate) fn ask(&mut self, [to, path, interface, member]: [&str; 4], sig: &str, body: &[V], time: Duration) -> Result<Note, Fault> {
        if let Some(why) = &self.fallen {
            return Err(Fault::Fell(why.clone()));
        }
        self.serial = self.serial.checked_add(1).unwrap_or(1);
        let head = vec![(1, V::text(path)), (6, V::text(to)), (2, V::text(interface)), (3, V::text(member))];
        let b = write(CALL, self.serial, head, sig, body).ok_or_else(|| Fault::Fell("não consegui escrever o pedido ao portal".to_owned()))?;
        if let Err(why) = self.send(&b) {
            // Half of it may have gone.
            self.fallen = Some(why.clone());
            return Err(Fault::Fell(why));
        }
        let until = Instant::now() + time;
        loop {
            let Some(note) = self.next(until).map_err(Fault::Fell)? else {
                return Err(Fault::Fell("o portal demorou demais para responder".to_owned()));
            };
            match note.kind {
                REPLY if note.reply == self.serial => return Ok(note),
                ERROR if note.reply == self.serial => {
                    let says = note.body.first().and_then(V::str).unwrap_or_default().to_owned();
                    return Err(Fault::No(note.error, says));
                }
                _ => self.keep(note),
            }
            if Instant::now() > until {
                return Err(Fault::Fell("o portal demorou demais para responder".to_owned()));
            }
        }
    }

    /// The first of the news that is this one, waiting for it. The others are kept.
    pub(crate) fn hear(&mut self, good: &dyn Fn(&Note) -> bool, until: Instant) -> Said<Option<Note>> {
        loop {
            if let Some(i) = self.news.iter().position(good) {
                return Ok(self.news.remove(i));
            }
            match self.next(until)? {
                Some(note) => self.keep(note),
                None => return Ok(None),
            }
            // Who never stops talking does not keep us here.
            if Instant::now() > until && !self.news.back().is_some_and(good) {
                return Ok(None);
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn bytes(hex: &str) -> Vec<u8> {
        let hex: String = hex.split_whitespace().collect();
        (0..hex.len() / 2).map(|i| u8::from_str_radix(&hex[2 * i..2 * i + 2], 16).expect("hex")).collect()
    }

    /// Written by another program, from the specification: the first call of all, a signal of a portal and the same signal with
    /// the largest byte first.
    const HELLO: &str = "
        6c01000100000000010000006e00000001016f00150000002f6f72672f667265656465736b746f702f4442757300000006017300140000
        006f72672e667265656465736b746f702e444275730000000002017300140000006f72672e667265656465736b746f702e444275730000
        0000030173000500000048656c6c6f000000
    ";
    const RESPONSE: &str = "
        6c0400017800000007000000ac00000001016f00300000002f6f72672f667265656465736b746f702f706f7274616c2f6465736b746f70
        2f726571756573742f315f34322f616e610000000000000000020173001e0000006f72672e667265656465736b746f702e706f7274616c
        2e5265717565737400000301730008000000526573706f6e7365000000000000000006017300050000003a312e34320000000701730004
        0000003a312e3900000000080167000675617b73767d000000000000000000700000000700000064657669636573000175000003000000
        00000000060000006c696761646f00016200000001000000000000000700000073747265616d730009612875617b73767d290000200000
        00000000003a000000180000000400000073697a6500042869692900005802000048feffff
    ";
    const RESPONSE_BIG: &str = "
        420400010000007800000007000000ac01016f00000000302f6f72672f667265656465736b746f702f706f7274616c2f6465736b746f70
        2f726571756573742f315f34322f616e610000000000000000020173000000001e6f72672e667265656465736b746f702e706f7274616c
        2e5265717565737400000301730000000008526573706f6e7365000000000000000006017300000000053a312e34320000000701730000
        0000043a312e3900000000080167000675617b73767d000000000000000000000000700000000764657669636573000175000000000003
        00000000000000066c696761646f00016200000000000001000000000000000773747265616d730009612875617b73767d290000000000
        20000000000000003a000000180000000473697a65000428696929000000000258fffffe48
    ";

    fn said(b: &[u8]) -> Option<Note> {
        read(b).map(|x| x.0)
    }

    #[test]
    fn writes_the_bytes_of_the_specification() {
        let head = vec![(1, V::text(BUS[1])), (6, V::text(BUS[0])), (2, V::text(BUS[2])), (3, V::text("Hello"))];
        assert_eq!(write(CALL, 1, head, "", &[]), Some(bytes(HELLO)));
    }

    #[test]
    fn reads_what_others_wrote_in_both_orders() {
        for hex in [RESPONSE, RESPONSE_BIG] {
            let n = said(&bytes(hex)).expect("a message");
            assert!(n.is("org.freedesktop.portal.Request", "Response") && n.serial == 7 && n.sender == ":1.9", "{}", n.sender);
            assert_eq!(n.path, "/org/freedesktop/portal/desktop/request/1_42/ana");
            let [code, results] = &n.body[..] else { panic!("two things") };
            assert_eq!((code.word(), results.get("devices").and_then(V::word)), (Some(0), Some(3)));
            let stream = &results.get("streams").expect("streams").list()[0];
            assert_eq!(stream.list()[0].word(), Some(58));
            let size: Vec<_> = stream.list()[1].get("size").expect("a size").list().iter().map(V::int).collect();
            assert_eq!(size, [Some(600), Some(-440)]);
            assert_eq!((results.get("ligado").and_then(V::flag), results.get("nada").is_none()), (Some(true), true));
        }
    }

    #[test]
    fn everything_comes_back_as_it_went() {
        let sig = "ybnqiuxtdsoga{sv}a{sv}(i(ss))av";
        let body = vec![
            V::Byte(7), V::Flag(true), V::Int(-2), V::Word(65_535), V::Int(-70_000), V::Word(4_000_000_000), V::Int(i64::MIN),
            V::Word(u64::MAX), V::Real(-0.5), V::text("pão da Bia"), V::text("/a/b_2"), V::text("a{sv}"), V::List(vec![]),
            V::List(vec![V::option("x", "as", V::List(vec![V::text("a"), V::text("")]))]),
            V::Group(vec![V::Int(1), V::Group(vec![V::text("Leo"), V::text("")])]),
            V::List(vec![V::Any("t".to_owned(), Box::new(V::Word(1))), V::Any("y".to_owned(), Box::new(V::Byte(1)))]),
        ];
        let b = write(REPLY, 9, vec![(5, V::Word(3))], sig, &body).expect("bytes");
        let n = said(&b).expect("a message");
        assert_eq!((n.kind, n.reply, n.body), (REPLY, 3, body));
        // Of another kind, too large, not a path, with a zero in the middle, or with less than it says.
        let no = |sig: &str, v: V| assert_eq!(write(CALL, 1, vec![], sig, &[v]), None, "{sig}");
        no("u", V::Int(1));
        no("i", V::Int(1 << 40));
        no("o", V::text("sem barra"));
        no("o", V::text("/a//b"));
        no("s", V::text("a\0b"));
        no("v", V::Any("ss".to_owned(), Box::new(V::text("a"))));
        no("(ss)", V::Group(vec![V::text("a")]));
        no("s", V::text(&"a".repeat(BIGGEST)));
    }

    #[test]
    fn signatures_are_whole_and_not_too_deep() {
        assert_eq!(kinds("oa{sv}(ii)aas"), Some(vec!["o", "a{sv}", "(ii)", "aas"]));
        for bad in ["a", "(", "()", "(i", "{sv}", "a{vs}", "a{s}", "a{sss}", "z", "a{s", "i)", "é"] {
            assert_eq!(kinds(bad), None, "{bad}");
        }
        let lists = |n: usize| format!("{}y", "a".repeat(n));
        let groups = |n: usize| format!("{}y{}", "(".repeat(n), ")".repeat(n));
        assert!(kinds(&lists(32)).is_some() && kinds(&lists(33)).is_none());
        assert!(kinds(&groups(32)).is_some() && kinds(&groups(33)).is_none());
        assert!(kinds(&"y".repeat(255)).is_some() && kinds(&"y".repeat(256)).is_none());
    }

    /// A body that says of itself whatever it wants.
    fn made(sig: &str, body: &[u8]) -> Option<Note> {
        let mut b = write(SIGNAL, 1, vec![(1, V::text("/a")), (8, V::text(sig))], "", &[]).expect("a head");
        b[4..8].copy_from_slice(&(body.len() as u32).to_le_bytes());
        b.extend_from_slice(body);
        said(&b)
    }

    #[test]
    fn hostile_messages_are_refused() {
        assert!(made("s", &[1, 0, 0, 0, b'a', 0]).is_some() && made("ay", &[2, 0, 0, 0, 1, 2]).is_some());
        // Lengths that are not true.
        assert!(made("s", &[0xFF, 0xFF, 0xFF, 0xFF, b'a', 0]).is_none() && made("s", &[2, 0, 0, 0, b'a', 0]).is_none());
        assert!(made("ay", &[0xFF, 0xFF, 0xFF, 0x7F, 1]).is_none() && made("ay", &[1, 0, 0, 0, 1, 2]).is_none());
        assert!(made("au", &[6, 0, 0, 0, 1, 0, 0, 0, 1, 0]).is_none() && made("g", &[9, b's', 0]).is_none());
        // No end, no letters, a yes that is neither, and what should be empty and is not.
        assert!(made("s", &[1, 0, 0, 0, b'a', 1]).is_none() && made("s", &[1, 0, 0, 0, 0xFF, 0]).is_none());
        assert!(made("b", &[2, 0, 0, 0]).is_none() && made("yu", &[1, 0, 9, 0, 1, 0, 0, 0]).is_none());
        assert!(made("o", &[1, 0, 0, 0, b'a', 0]).is_none() && made("v", &[2, b's', b's', 0]).is_none());
        // One inside of the other, for ever.
        let deep = |n: usize| [&[1, b'v', 0].repeat(n)[..], &[1, b'y', 0, 7]].concat();
        assert!(made("v", &deep(10)).is_some() && made("v", &deep(70)).is_none() && made("v", &deep(100_000)).is_none());
        // More things than anybody needs, and more bytes.
        let many = |n: u32| [&n.to_le_bytes()[..], &vec![1; n as usize]].concat();
        assert!(made("ay", &many(1000)).is_some() && made("ay", &many(MOST as u32)).is_none());
        let mut head = bytes(HELLO)[..16].to_vec();
        for (at, with) in [(4, u32::MAX), (12, u32::MAX), (12, 1 << 27), (4, BIGGEST as u32)] {
            let mut b = head.clone();
            b[at..at + 4].copy_from_slice(&with.to_le_bytes());
            assert_eq!(size(&b), None);
        }
        head[0] = b'x';
        assert_eq!((size(&head), size(&[]), size(b"l")), (None, None, None));
        // A number of files that is not one, a head of the wrong kind, and a message that is nobody's answer.
        assert!(read(&write(SIGNAL, 1, vec![(9, V::Word(17))], "", &[]).expect("bytes")).is_none());
        assert!(read(&write(SIGNAL, 0, vec![], "", &[]).expect("bytes")).is_none());
    }

    #[test]
    fn a_message_that_was_cut_or_changed_never_breaks_us() {
        for hex in [HELLO, RESPONSE, RESPONSE_BIG] {
            let good = bytes(hex);
            assert!((0..good.len()).all(|n| said(&good[..n]).is_none()));
            for at in 0..good.len() {
                for with in 0..=255 {
                    let mut bad = good.clone();
                    bad[at] = with;
                    let _ = read(&bad);
                }
            }
        }
    }

    #[test]
    fn addresses_are_read_in_their_order() {
        let file = |s: &str| Place::File(s.into());
        assert_eq!(places("unix:path=/run/user/1000/bus"), [file("/run/user/1000/bus")]);
        assert_eq!(places("tcp:host=x;unix:abstract=/tmp/d%2db,guid=0;unix:guid=1,path=/a%20b"), [Place::Name(b"/tmp/d-b".to_vec()), file("/a b")]);
        assert!(places("").is_empty() && places("unix:path=").is_empty() && places("unix:path=%zz;unix:path=%2;unix:tmpdir=/tmp").is_empty());
        assert!(places("unix:path=%é").is_empty());
    }

    /// A line that already has everything it will say.
    struct Tape(Vec<u8>, Vec<Gift>);

    impl Read for Tape {
        fn read(&mut self, to: &mut [u8]) -> std::io::Result<usize> {
            let n = to.len().min(self.0.len()).min(13);
            to[..n].copy_from_slice(&self.0[..n]);
            self.0.drain(..n);
            Ok(n)
        }
    }

    impl Write for Tape {
        fn write(&mut self, what: &[u8]) -> std::io::Result<usize> {
            Ok(what.len())
        }
        fn flush(&mut self) -> std::io::Result<()> {
            Ok(())
        }
    }

    impl Line for Tape {
        fn gift(&mut self) -> Option<Gift> {
            self.1.pop()
        }
    }

    fn tape(words: &str, more: &[Vec<u8>], gifts: Vec<Gift>) -> Said<Bus> {
        Bus::begin(Box::new(Tape([words.as_bytes(), &more.concat()].concat(), gifts)))
    }

    #[test]
    fn begins_keeps_the_news_and_falls_only_once() {
        let words = "OK 1234\r\nAGREE_UNIX_FD\r\n";
        let reply = |to: u64, sig: &str, body: &[V]| write(REPLY, 5, vec![(5, V::Word(to))], sig, body).expect("bytes");
        let hello = reply(1, "s", &[V::text(":1.42")]);
        let news = write(SIGNAL, 6, vec![(1, V::text("/a")), (2, V::text("a.b")), (3, V::text("C"))], "", &[]).expect("bytes");
        let with = write(REPLY, 7, vec![(5, V::Word(2)), (9, V::Word(1))], "h", &[V::Word(0)]).expect("bytes");
        let gift: Gift = Box::new(|_, _| Ok(b"oi".to_vec()));
        let mut bus = tape(words, &[hello.clone(), news, reply(99, "", &[]), with.clone()], vec![gift]).expect("a bus");
        assert_eq!(bus.name, ":1.42");
        let mut r = bus.ask(["a.b", "/a", "a.b", "D"], "", &[], LATE).expect("an answer");
        assert_eq!(r.gifts.pop().expect("a file")(10, LATE).expect("bytes"), b"oi");
        assert!(bus.hear(&|n| n.is("a.b", "C"), Instant::now()).expect("news").is_some());
        // The other side is gone, and it says so every time.
        for _ in 0..2 {
            assert!(matches!(bus.ask(["a.b", "/a", "a.b", "D"], "", &[], LATE), Err(Fault::Fell(why)) if why.contains("fechou")));
        }
        // It speaks of a file that did not come.
        let mut bus = tape(words, &[hello, with], vec![]).expect("a bus");
        assert!(matches!(bus.ask(["a.b", "/a", "a.b", "D"], "", &[], LATE), Err(Fault::Fell(why)) if why == BROKEN));
        assert!(tape("REJECTED EXTERNAL\r\n", &[], vec![]).is_err() && tape(&"x".repeat(9000), &[], vec![]).is_err());
        assert!(tape(words, &[reply(1, "s", &[V::text("sem nome")])], vec![]).is_err());
    }
}
