//! Programs started by Box Box that cannot be left behind: they and what they start end together, they see only the part of
//! the environment that was given to them, and they cannot fill the memory with what they write.
//!
//! What this does not do: it is not a cage. The child reads and writes the same files as the person. On Linux and Mac a
//! program that leaves the group on purpose (`setsid`) gets away, and nobody ends the children if Box Box itself is killed.
//! On Windows neither happens, because the system itself ends the job.
//!
//! What the person asked to open is the opposite: [`open`] starts it and lets go of it.
use std::collections::VecDeque;
use std::ffi::OsString;
use std::io::{self, BufRead, BufReader, Read, Write};
use std::path::{Path, PathBuf};
use std::process::{Child, Command, ExitStatus, Stdio};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::mpsc::{self, Receiver, RecvTimeoutError, Sender};
use std::sync::{Arc, Mutex, PoisonError};
use std::thread;
use std::time::{Duration, Instant};

#[cfg(unix)]
#[path = "process/unix.rs"]
mod tree;
#[cfg(windows)]
#[path = "process/windows.rs"]
mod tree;

/// How often it looks at the child and at the stop button.
const BEAT: Duration = Duration::from_millis(15);
/// How long the last words may take to arrive after everything ended.
const LAST_WORDS: Duration = Duration::from_secs(2);

/// What a program needs to run at all. Everything else, keys and tokens included, stays here.
#[cfg(windows)]
const PASSES: &[&str] = &[
    "SystemRoot", "SystemDrive", "windir", "ComSpec", "PATH", "PATHEXT", "TEMP", "TMP", "OS", "NUMBER_OF_PROCESSORS",
    "PROCESSOR_ARCHITECTURE", "USERPROFILE", "APPDATA", "LOCALAPPDATA", "ProgramData", "ProgramFiles", "ProgramFiles(x86)",
    "ProgramW6432", "CommonProgramFiles", "CommonProgramFiles(x86)",
];
#[cfg(unix)]
const PASSES: &[&str] = &["PATH", "HOME", "USER", "LOGNAME", "SHELL", "TMPDIR", "TZ", "LANG", "LC_ALL", "LC_CTYPE"];

/// What to run, and how far it may go.
#[derive(Clone)]
pub struct Order {
    /// The whole path: nothing is looked up by its name, so nobody can put another program in the way.
    pub program: PathBuf,
    pub args: Vec<OsString>,
    pub folder: Option<PathBuf>,
    /// Added to the clean environment.
    pub gives: Vec<(OsString, OsString)>,
    /// What it reads from its standard input.
    pub input: Vec<u8>,
    pub time: Duration,
    /// How many bytes it may write to each of its two outputs. One more ends it.
    pub most: usize,
}

/// What it reads and what is given to it can have a key inside: only how much there is.
impl std::fmt::Debug for Order {
    fn fmt(&self, f: &mut std::fmt::Formatter) -> std::fmt::Result {
        let gives: Vec<&OsString> = self.gives.iter().map(|(name, _)| name).collect();
        f.debug_struct("Order").field("program", &self.program).field("args", &self.args).field("gives", &gives).field("input", &self.input.len()).finish_non_exhaustive()
    }
}

impl Order {
    /// One minute and one megabyte.
    pub fn new(program: impl Into<PathBuf>) -> Order {
        Order {
            program: program.into(),
            args: Vec::new(),
            folder: None,
            gives: Vec::new(),
            input: Vec::new(),
            time: Duration::from_secs(60),
            most: 1 << 20,
        }
    }

    pub fn arg(mut self, arg: impl Into<OsString>) -> Order {
        self.args.push(arg.into());
        self
    }

    fn command(&self) -> Command {
        let mut c = Command::new(&self.program);
        c.args(&self.args).env_clear();
        c.envs(PASSES.iter().filter_map(|name| Some((name, std::env::var_os(name)?))));
        c.envs(self.gives.iter().map(|(name, value)| (name, value)));
        if let Some(folder) = &self.folder {
            c.current_dir(folder);
        }
        c.stdin(if self.input.is_empty() { Stdio::null() } else { Stdio::piped() });
        c.stdout(Stdio::piped()).stderr(Stdio::piped());
        c
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum End {
    /// By itself, with this code. None when a signal ended it.
    Itself(Option<i32>),
    /// It took longer than it could.
    Late,
    /// It wrote more than it could.
    Loud,
    /// Somebody pressed stop.
    Stopped,
}

/// What came out of it, also when it was ended in the middle.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Told {
    pub end: End,
    pub out: Vec<u8>,
    pub err: Vec<u8>,
}

/// The child and everything it started. Whatever happens here, none of them is left when this goes away.
struct Held {
    child: Child,
    tree: tree::Tree,
    over: Option<ExitStatus>,
}

impl Held {
    fn start(order: &Order) -> io::Result<Held> {
        let mut command = order.command();
        tree::prepare(&mut command);
        let mut child = command.spawn()?;
        match tree::Tree::hold(&child) {
            Ok(tree) => Ok(Held { child, tree, over: None }),
            Err(e) => {
                let _ = child.kill();
                let _ = child.wait();
                Err(e)
            }
        }
    }

    /// Ends all of them. Only then the number of the child is given back to the system, so it is never of somebody else.
    fn finish(&mut self) -> io::Result<ExitStatus> {
        if let Some(over) = self.over {
            return Ok(over);
        }
        self.tree.end();
        let over = self.child.wait()?;
        self.over = Some(over);
        Ok(over)
    }
}

impl Drop for Held {
    fn drop(&mut self) {
        let _ = self.finish();
    }
}

enum News {
    Closed,
    Loud,
}

type Heard = Arc<Mutex<Vec<u8>>>;

/// Reads one output to its end, and keeps at most `most` bytes.
fn listen(mut from: impl Read + Send + 'static, most: usize, tell: Sender<News>) -> io::Result<Heard> {
    let heard = Heard::default();
    let keep = Arc::clone(&heard);
    thread::Builder::new().name("saida".to_owned()).spawn(move || {
        let mut piece = [0; 16 * 1024];
        loop {
            let n = match from.read(&mut piece) {
                Ok(0) => break,
                Ok(n) => n,
                Err(e) if e.kind() == io::ErrorKind::Interrupted => continue,
                Err(_) => break,
            };
            let mut kept = keep.lock().unwrap_or_else(PoisonError::into_inner);
            let fits = n.min(most - kept.len());
            kept.extend_from_slice(&piece[..fits]);
            if fits < n {
                let _ = tell.send(News::Loud);
                break;
            }
        }
        let _ = tell.send(News::Closed);
    })?;
    Ok(heard)
}

fn taken(heard: &Heard) -> Vec<u8> {
    std::mem::take(&mut *heard.lock().unwrap_or_else(PoisonError::into_inner))
}

/// Runs it to the end, to its time, to its size or until `stop` turns true. When this returns, what it started is over too.
pub fn run(order: &Order, stop: &AtomicBool) -> io::Result<Told> {
    if !order.program.is_absolute() {
        return Err(io::Error::new(io::ErrorKind::InvalidInput, "the program needs its whole path"));
    }
    let late = Instant::now() + order.time;
    let mut held = Held::start(order)?;
    let (tell, news) = mpsc::channel();
    let missing = || io::Error::other("the child has no output");
    let out = listen(held.child.stdout.take().ok_or_else(missing)?, order.most, tell.clone())?;
    let err = listen(held.child.stderr.take().ok_or_else(missing)?, order.most, tell)?;
    if let Some(mut to) = held.child.stdin.take() {
        let input = order.input.clone();
        // It may never read it. Then this waits until the child ends, and not us.
        thread::Builder::new().name("entrada".to_owned()).spawn(move || {
            let _ = to.write_all(&input);
        })?;
    }
    let mut open = 2;
    let cut = watch(&mut held, &news, &mut open, late, stop)?;
    let over = held.finish()?;
    let cut = if last_words(&news, open) { cut.or(Some(End::Loud)) } else { cut };
    Ok(Told { end: cut.unwrap_or(End::Itself(over.code())), out: taken(&out), err: taken(&err) })
}

/// How many lines may wait to be read, and how many of what it complains of are remembered.
const WAITS: usize = 64;
const LAST: usize = 12;

/// A program that stays, spoken to line by line. It, and what it started, end when this goes away.
pub struct Kept {
    held: Held,
    /// None after it was told that nothing else comes.
    to: Option<Sender<Vec<u8>>>,
    lines: Receiver<Vec<u8>>,
    said: Arc<Mutex<VecDeque<String>>>,
}

/// What was heard of it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Line {
    Said(Vec<u8>),
    /// Nothing in this time.
    Quiet,
    /// It ended, or closed its output.
    Over,
}

/// The lines of one output, without their end. One longer than `most` is thrown away whole.
fn lines(from: impl Read, most: usize, mut each: impl FnMut(Vec<u8>) -> bool) {
    let mut from = BufReader::new(from);
    let (mut line, mut long) = (Vec::new(), false);
    loop {
        let (n, end) = match from.fill_buf() {
            Ok([]) => break,
            Ok(b) => {
                let end = b.iter().position(|c| *c == b'\n');
                let piece = &b[..end.unwrap_or(b.len())];
                long = long || line.len() + piece.len() > most;
                if !long {
                    line.extend_from_slice(piece);
                }
                (piece.len() + usize::from(end.is_some()), end.is_some())
            }
            Err(e) if e.kind() == io::ErrorKind::Interrupted => continue,
            Err(_) => break,
        };
        from.consume(n);
        if end && !std::mem::take(&mut long) && !each(std::mem::take(&mut line)) {
            return;
        }
        if end {
            line.clear();
        }
    }
    if !line.is_empty() && !long {
        each(line);
    }
}

impl Kept {
    /// The time and the input of the order are not of this: it lives while it is held, and hears what [`Kept::say`] takes to it.
    /// `most`: how long a line may be.
    pub fn start(order: &Order) -> io::Result<Kept> {
        if !order.program.is_absolute() {
            return Err(io::Error::new(io::ErrorKind::InvalidInput, "the program needs its whole path"));
        }
        let mut held = Held::start(&Order { input: vec![0], ..order.clone() })?;
        let missing = || io::Error::other("the child has no output");
        let (out, err, mut input) = (held.child.stdout.take().ok_or_else(missing)?, held.child.stderr.take().ok_or_else(missing)?, held.child.stdin.take().ok_or_else(missing)?);
        let (tell, lines_) = mpsc::sync_channel(WAITS);
        let most = order.most;
        thread::Builder::new().name("linhas".to_owned()).spawn(move || lines(out, most, |l| tell.send(l).is_ok()))?;
        let said = Arc::new(Mutex::new(VecDeque::new()));
        let keep = Arc::clone(&said);
        thread::Builder::new().name("queixas".to_owned()).spawn(move || {
            lines(err, 4096, |l| {
                let mut kept = keep.lock().unwrap_or_else(PoisonError::into_inner);
                kept.push_back(String::from_utf8_lossy(&l).trim().to_owned());
                if kept.len() > LAST {
                    kept.pop_front();
                }
                true
            });
        })?;
        // It may never read, and then who waits is this thread.
        let (to, all) = mpsc::channel::<Vec<u8>>();
        thread::Builder::new().name("fala".to_owned()).spawn(move || {
            for l in all {
                if input.write_all(&l).and_then(|()| input.flush()).is_err() {
                    break;
                }
            }
        })?;
        Ok(Kept { held, to: Some(to), lines: lines_, said })
    }

    /// False when it is not listening any more.
    pub fn say(&self, line: &[u8]) -> bool {
        self.to.as_ref().is_some_and(|to| to.send([line, b"\n"].concat()).is_ok())
    }

    /// Nothing else comes: who reads to the end goes on.
    pub fn hush(&mut self) {
        self.to = None;
    }

    pub fn hear(&self, until: Duration) -> Line {
        match self.lines.recv_timeout(until) {
            Ok(l) => Line::Said(l),
            Err(RecvTimeoutError::Timeout) => Line::Quiet,
            Err(RecvTimeoutError::Disconnected) => Line::Over,
        }
    }

    /// The last thing it complained of, that says something.
    pub fn last(&self) -> Option<String> {
        self.said.lock().unwrap_or_else(PoisonError::into_inner).iter().rev().find(|s| s.chars().count() > 3).cloned()
    }

    /// Asks it to end by closing what it reads, and waits for this long. After that it is ended.
    pub fn close(mut self, wait: Duration) {
        self.to = None;
        let until = Instant::now() + wait;
        while Instant::now() < until && !self.held.tree.over(&mut self.held.child).unwrap_or(true) {
            thread::sleep(BEAT);
        }
    }
}

/// Starts a program that the person asked for, and that goes on when Box Box ends. It sees the environment of the person, but
/// not what is only of Box Box, whose names begin with `own`. Waits for `first` to see if it ends at once: the code it ended
/// with, or None while it runs.
pub fn open(program: &Path, args: &[OsString], own: &str, first: Duration) -> io::Result<Option<ExitStatus>> {
    if !program.is_absolute() {
        return Err(io::Error::new(io::ErrorKind::InvalidInput, "the program needs its whole path"));
    }
    let mut command = Command::new(program);
    command.args(args).stdin(Stdio::null()).stdout(Stdio::null()).stderr(Stdio::null());
    for (name, _) in std::env::vars_os().filter(|(name, _)| name.to_string_lossy().starts_with(own)) {
        command.env_remove(name);
    }
    tree::apart(&mut command);
    let (mut child, late) = (command.spawn()?, Instant::now() + first);
    while Instant::now() < late {
        if let Some(over) = child.try_wait()? {
            return Ok(Some(over));
        }
        thread::sleep(BEAT);
    }
    // Somebody has to hear that it ended, or it stays in the list of the system.
    let _ = thread::Builder::new().name("aberto".to_owned()).spawn(move || child.wait());
    Ok(None)
}

/// None when it ended by itself, or why it has to be ended.
fn watch(held: &mut Held, news: &Receiver<News>, open: &mut u32, late: Instant, stop: &AtomicBool) -> io::Result<Option<End>> {
    loop {
        if stop.load(Ordering::Relaxed) {
            return Ok(Some(End::Stopped));
        }
        if held.tree.over(&mut held.child)? {
            return Ok(None);
        }
        let left = late.saturating_duration_since(Instant::now());
        if left.is_zero() {
            return Ok(Some(End::Late));
        }
        match news.recv_timeout(left.min(BEAT)) {
            Ok(News::Loud) => return Ok(Some(End::Loud)),
            Ok(News::Closed) => *open -= 1,
            Err(RecvTimeoutError::Timeout) => {}
            // Both outputs are closed and it still runs.
            Err(RecvTimeoutError::Disconnected) => thread::sleep(left.min(BEAT)),
        }
    }
}

/// Waits for what was already written to be read. Whether it was too much. Somebody who got away with the output open does not
/// hold this for longer than [`LAST_WORDS`].
fn last_words(news: &Receiver<News>, mut open: u32) -> bool {
    let (until, mut loud) = (Instant::now() + LAST_WORDS, false);
    while open > 0 {
        match news.recv_timeout(until.saturating_duration_since(Instant::now())) {
            Ok(News::Closed) => open -= 1,
            Ok(News::Loud) => loud = true,
            Err(_) => break,
        }
    }
    loud
}
