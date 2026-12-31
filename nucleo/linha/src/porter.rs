//! The door for the other programs of this computer, and `boxbox-linha visita`: who listens, reads the computer and keeps what the person
//! allowed. It is only in 127.0.0.1, it starts off, and what is answered is decided by [`boxbox_agente::porter`]. The key is shown once, when
//! it is made; what is kept is only enough to know it again.
use crate::bell::show;
use crate::book::Book;
use crate::console::{Console, Heard};
use crate::home;
use crate::playing::Games;
use crate::shops::{self, Shops};
use crate::store;
use crate::usher;
use boxbox_agente::agent::Stop;
use boxbox_agente::clock::Moment;
use boxbox_agente::crossed::crossed;
use boxbox_agente::diary::Diary;
use boxbox_agente::json::Json;
use boxbox_agente::lang::{en, within};
use boxbox_agente::porter::{described, Game, Host, Measures, Porch, Porter, BODY, HEAD, NAMES};
use boxbox_sistema::machine::{memory, Meter};
use boxbox_sistema::turn::{self, Turn};
use boxbox_sistema::{random, signal};
use ring::digest::{digest, SHA256};
use std::collections::HashMap;
use std::io::{self, Read, Write};
use std::net::{Ipv4Addr, SocketAddr, TcpListener, TcpStream};
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, AtomicUsize, Ordering};
use std::sync::mpsc::{self, Receiver, Sender};
use std::sync::{Arc, Mutex, MutexGuard, PoisonError};
use std::thread;
use std::time::{Duration, Instant};

pub const HELP: &str = "Outros programas deste computador perguntando ao Box Box, pelo protocolo aberto MCP. Nasce desligado, só atende dentro deste computador, e cada coisa precisa da sua permissão.

  boxbox-linha visita                     o que está permitido, e quem perguntou por último
  boxbox-linha visita ligar               liga e mostra a configuração para colar no outro programa, com a chave. Ela só aparece uma vez
  boxbox-linha visita permitir <nome>     medidas, jogos, lembretes ou criar_lembrete
  boxbox-linha visita proibir <nome>      tira a permissão
  boxbox-linha visita chave               faz outra chave, e a de antes para de valer
  boxbox-linha visita abrir               fica atendendo nesta janela
  boxbox-linha visita stdio               para o programa que só abre um comando, em vez de um endereço
  boxbox-linha visita desligar            desliga, e a chave para de valer

Com boxbox-linha avisa aberto, ele também atende. Um lembrete pedido por outro programa só é marcado depois do seu “pode fazer”.";

pub const FILE: &str = "visita-linha.json";
/// Not the one of the program with the window, that may be open too.
pub const PORT: u16 = 8777;
const TURN: &str = "BoxBox.Visita.Linha";
/// How many connections at once, how long each one may stay silent, and how long it may take in all.
const MOST: usize = 8;
const SILENCE: Duration = Duration::from_secs(10);
const WHOLE: Duration = Duration::from_secs(20);
const LOOK: Duration = Duration::from_secs(2);
const DISK: &str = "Não consegui gravar. Tente de novo.";

fn held<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(PoisonError::into_inner)
}

fn hex(b: &[u8]) -> String {
    b.iter().map(|b| format!("{b:02x}")).collect()
}

fn mark(key: &str) -> String {
    hex(digest(&SHA256, key.as_bytes()).as_ref())
}

/// The same time for a key that is wrong at the start and at the end.
fn same(key: &str, kept: &str) -> bool {
    let (a, b) = (mark(key), kept.as_bytes());
    a.len() == b.len() && a.bytes().zip(b).fold(0, |d, (x, y)| d | (x ^ y)) == 0
}

/// What the person decided, on the disk.
#[derive(Clone)]
pub struct Kept(pub PathBuf);

impl Kept {
    /// None when it could not be read: then nobody is answered.
    pub fn read(&self) -> Option<Porch> {
        match std::fs::read_to_string(&self.0) {
            Ok(s) => Porch::read(&s),
            Err(e) if e.kind() == io::ErrorKind::NotFound => Some(Porch { port: PORT, ..Porch::default() }),
            Err(_) => None,
        }
    }

    /// Whether this is the key that was shown.
    pub fn knows(&self, key: &str, p: &Porch) -> bool {
        same(key, &p.mark)
    }

    /// Somebody is answering now.
    pub fn open_now(&self) -> bool {
        turn::take(TURN, &store::beside(&self.0, ".aberta"), Duration::ZERO).is_err()
    }

    fn edit(&self, change: impl FnOnce(&mut Porch)) -> Result<Porch, String> {
        std::fs::create_dir_all(self.0.parent().ok_or(DISK)?).map_err(|_| DISK)?;
        let _turn = turn::take("BoxBox.Visita.Guarda", &store::beside(&self.0, ".visita"), Duration::from_secs(4)).map_err(|_| DISK)?;
        let mut p = self.read().ok_or(DISK)?;
        change(&mut p);
        home::write(&self.0, p.write().as_bytes()).map_err(|_| DISK)?;
        Ok(p)
    }
}

/// This computer, for who asks.
struct Real {
    book: Book,
    ring: Mutex<Sender<String>>,
}

impl Host for Real {
    fn now(&self) -> Moment {
        home::now()
    }

    fn measures(&self) -> Measures {
        let mut meter = Meter::open();
        thread::sleep(Duration::from_millis(700));
        let r = meter.read();
        let giga = |b: u64| b as f64 / 1_073_741_824.0;
        let card = r.cards.iter().filter(|c| !c.asleep).max_by(|a, b| a.busy.unwrap_or(-1.0).total_cmp(&b.busy.unwrap_or(-1.0)));
        let own = card.and_then(|c| c.memory);
        let all = memory().ok();
        Measures {
            cpu: [r.celsius, r.busy.map(|b| b * 100.0), r.mhz, None],
            gpu: card.map_or([None; 4], |c| [c.celsius, c.busy.map(|b| b * 100.0), c.mhz, c.watts]),
            video: [own.map(|m| giga(m.total.saturating_sub(m.free))), own.map(|m| giga(m.total))],
            memory: [all.map(|m| giga(m.free)), all.map(|m| giga(m.total))],
            game: Games::here().name(),
        }
    }

    fn games(&self) -> Vec<Game> {
        shops::played(self.book.folder(), &Shops::here()).into_iter().map(|p| Game { name: p.name, minutes: p.minutes, last: String::new() }).collect()
    }

    fn diary(&self) -> Result<Diary, String> {
        self.book.read()
    }

    fn edit(&self, change: &mut dyn FnMut(&mut Diary)) -> bool {
        self.book.edit(|d| change(d)).is_ok()
    }

    fn hides(&self) -> Vec<String> {
        let folder = std::env::home_dir().and_then(|h| Some(h.file_name()?.to_string_lossy().into_owned()));
        ["USERNAME", "USER", "LOGNAME", "COMPUTERNAME", "HOSTNAME"].iter().filter_map(|n| std::env::var(n).ok()).chain(folder).chain(std::fs::read_to_string("/etc/hostname").ok()).map(|n| n.trim().to_owned()).filter(|n| !n.is_empty()).collect()
    }

    fn rings(&self, what: &str) {
        let _ = held(&self.ring).send(what.to_owned());
    }
}

struct Inner {
    port: u16,
    kept: Kept,
    host: Box<dyn Host + Send + Sync>,
    porter: Mutex<Porter>,
    /// When the use of each one was last written, so that a busy caller does not wear the disk.
    noted: Mutex<HashMap<String, Instant>>,
    english: bool,
    since: Instant,
    open: AtomicUsize,
    over: AtomicBool,
}

/// Open while this lives.
pub struct Entry {
    inner: Arc<Inner>,
}

fn word(code: u16) -> &'static str {
    match code {
        200 => "OK",
        202 => "Accepted",
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        405 => "Method Not Allowed",
        411 => "Length Required",
        413 => "Payload Too Large",
        415 => "Unsupported Media Type",
        421 => "Misdirected Request",
        429 => "Too Many Requests",
        431 => "Request Header Fields Too Large",
        _ => "Internal Server Error",
    }
}

fn reply(to: &mut impl Write, code: u16, body: Option<&Json>) -> io::Result<()> {
    let text = body.map_or(String::new(), Json::write);
    let kind = if body.is_some() { "Content-Type: application/json\r\n" } else { "" };
    let more = match code {
        401 => "WWW-Authenticate: Bearer\r\n",
        405 => "Allow: POST\r\n",
        _ => "",
    };
    write!(to, "HTTP/1.1 {code} {}\r\n{kind}Content-Length: {}\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n{more}\r\n{text}", word(code), text.len())?;
    to.flush()
}

impl Entry {
    /// In the port that was kept or in one of the 11 after it.
    fn open(kept: Kept, host: Box<dyn Host + Send + Sync>) -> io::Result<Entry> {
        let port = kept.read().map_or(PORT, |p| p.port).max(1024);
        let mut ear = Err(io::ErrorKind::AddrInUse.into());
        for p in port..=port.saturating_add(11) {
            ear = TcpListener::bind((Ipv4Addr::LOCALHOST, p));
            if ear.is_ok() {
                break;
            }
        }
        let ear = ear?;
        let at = ear.local_addr()?.port();
        if at != port {
            let _ = kept.edit(|p| p.port = at);
        }
        let inner = Arc::new(Inner { port: at, kept, host, porter: Mutex::default(), noted: Mutex::default(), english: en(), since: Instant::now(), open: AtomicUsize::new(0), over: AtomicBool::new(false) });
        let mine = Arc::clone(&inner);
        thread::Builder::new().name("visita".to_owned()).spawn(move || mine.wait(&ear))?;
        Ok(Entry { inner })
    }

    pub fn port(&self) -> u16 {
        self.inner.port
    }
}

impl Drop for Entry {
    fn drop(&mut self) {
        self.inner.over.store(true, Ordering::SeqCst);
        // It is waiting for somebody, so somebody comes.
        let _ = TcpStream::connect_timeout(&SocketAddr::from((Ipv4Addr::LOCALHOST, self.inner.port)), Duration::from_secs(1));
    }
}

impl Inner {
    fn wait(self: Arc<Inner>, ear: &TcpListener) {
        while !self.over.load(Ordering::SeqCst) {
            let Ok((conn, _)) = ear.accept() else {
                thread::sleep(Duration::from_millis(200));
                continue;
            };
            if self.over.load(Ordering::SeqCst) {
                return;
            }
            if self.open.fetch_add(1, Ordering::SeqCst) >= MOST {
                self.open.fetch_sub(1, Ordering::SeqCst);
                continue;
            }
            let me = Arc::clone(&self);
            let went = thread::Builder::new().name("visitante".to_owned()).spawn(move || {
                let _ = within(me.english, || me.serve(conn));
                me.open.fetch_sub(1, Ordering::SeqCst);
            });
            if went.is_err() {
                self.open.fetch_sub(1, Ordering::SeqCst);
            }
        }
    }

    fn serve(&self, mut conn: TcpStream) -> io::Result<()> {
        conn.set_read_timeout(Some(SILENCE))?;
        conn.set_write_timeout(Some(SILENCE))?;
        let (began, mut all, mut part) = (Instant::now(), Vec::new(), [0; 4096]);
        let mut more = |conn: &mut TcpStream, all: &mut Vec<u8>| -> io::Result<bool> {
            let n = if began.elapsed() < WHOLE { conn.read(&mut part)? } else { 0 };
            all.extend_from_slice(&part[..n]);
            Ok(n > 0)
        };
        let end = loop {
            if let Some(i) = all.windows(4).position(|w| w == b"\r\n\r\n") {
                break i;
            }
            if all.len() >= HEAD {
                return reply(&mut conn, 431, None);
            }
            if !more(&mut conn, &mut all)? {
                return Ok(());
            }
        };
        let head: String = all[..end].iter().map(|b| if b.is_ascii() { char::from(*b) } else { '?' }).collect();
        let porch = self.kept.read().unwrap_or_default();
        let clock = self.since.elapsed().as_secs();
        let admitted = held(&self.porter).admit(&head, &porch, self.port, &|k| same(k, &porch.mark), clock);
        let (head, size) = match admitted {
            Ok(a) => a,
            Err(code) => return reply(&mut conn, code, None),
        };
        let mut body = all.split_off(end + 4);
        while body.len() < size.min(BODY) {
            if !more(&mut conn, &mut body)? {
                return Ok(());
            }
        }
        body.truncate(size);
        let mut notes = Vec::new();
        let (code, says) = held(&self.porter).take(&String::from_utf8_lossy(&body), &head, &porch, &*self.host, &mut |tool, who| notes.push((tool.to_owned(), who.map(str::to_owned))));
        reply(&mut conn, code, says.as_ref())?;
        for (tool, who) in notes {
            self.note(&tool, who.as_deref());
        }
        Ok(())
    }

    fn note(&self, tool: &str, who: Option<&str>) {
        let mut noted = held(&self.noted);
        if noted.get(tool).is_some_and(|t| t.elapsed() < Duration::from_secs(60)) {
            return;
        }
        noted.insert(tool.to_owned(), Instant::now());
        // What is only for the person to see does not hold who asked.
        let _ = self.kept.edit(|p| p.notes(tool, who, self.host.now()));
    }
}

/// Opens and closes what the person asked for, for whoever stays on.
pub struct Visits {
    book: Book,
    kept: Kept,
    door: Option<(Entry, Turn)>,
    looked: Option<Instant>,
    tell: Sender<String>,
    news: Receiver<String>,
}

impl Visits {
    pub fn new(book: &Book) -> Visits {
        let (tell, news) = mpsc::channel();
        Visits { book: book.clone(), kept: Kept(book.beside(FILE)), door: None, looked: None, tell, news }
    }

    /// The questions that came, for the person to see.
    pub fn look(&mut self) -> Vec<String> {
        if self.looked.is_none_or(|t| t.elapsed() > LOOK) {
            self.looked = Some(Instant::now());
            let on = self.kept.read().is_some_and(|p| p.on);
            if !on {
                self.door = None;
            } else if self.door.is_none() {
                let _ = self.open();
            }
        }
        self.news.try_iter().collect()
    }

    fn open(&mut self) -> Result<u16, String> {
        let turn = turn::take(TURN, &store::beside(&self.kept.0, ".aberta"), Duration::ZERO).map_err(|_| "A visita já está aberta em outra janela.")?;
        let host = Real { book: self.book.clone(), ring: Mutex::new(self.tell.clone()) };
        let entry = Entry::open(self.kept.clone(), Box::new(host)).map_err(|e| format!("Não consegui abrir a entrada neste computador: {e}"))?;
        let port = entry.port();
        self.door = Some((entry, turn));
        Ok(port)
    }
}

// ---- the command

fn setup(port: u16, key: &str) -> String {
    format!("{{\n  \"mcpServers\": {{\n    \"box-box\": {{\n      \"type\": \"http\",\n      \"url\": \"http://127.0.0.1:{port}/mcp\",\n      \"headers\": {{ \"Authorization\": \"Bearer {key}\" }}\n    }}\n  }}\n}}")
}

/// 256 bits, in letters that go in any file.
fn fresh() -> Result<String, String> {
    let mut b = [0; 32];
    random::fill(&mut b).map_err(|_| "Este sistema não me deu números para fazer uma chave.")?;
    Ok(boxbox_agente::album::base64(&b).trim_end_matches('=').replace('+', "-").replace('/', "_"))
}

fn with_key(kept: &Kept) -> Result<String, String> {
    let key = fresh()?;
    let p = kept.edit(|p| (p.on, p.mark) = (true, mark(&key)))?;
    Ok(format!("Cole isto no outro programa. A chave só aparece agora, e quem tiver ela pode perguntar o que você permitir.\n\n{}\n\nSe ele só abre um comando (stdio), cole este no lugar:\n\n{}", setup(p.port, &key), usher::setup(&key)))
}

fn state(p: &Porch) -> String {
    if !p.on {
        return "Desligado: nenhum outro programa pode perguntar nada. Para ligar: boxbox-linha visita ligar".to_owned();
    }
    let used = |n: &str| p.used.iter().find(|u| u.0 == n).map_or(String::new(), |u| format!(", usado em {}", u.1));
    let mut l = vec![format!("Ligado, só dentro deste computador, na porta {}. Atende enquanto boxbox-linha avisa ou visita abrir estiver aberto.", p.port)];
    l.extend(NAMES.iter().map(|n| if p.free.iter().any(|f| f == n) { format!("{n}: permitido{}", used(n)) } else { format!("{n}: não permitido") }));
    if !p.who.is_empty() {
        l.push(format!("O último a chegar disse se chamar “{}”.", p.who));
    }
    l.join("\n")
}

pub fn run(args: &[&str], book: &Book) -> Result<String, String> {
    if let ["abrir" | "open"] = args {
        return stays(book);
    }
    if let ["stdio" | "--mcp"] = args {
        return usher::run(book);
    }
    act(args, &book.beside(FILE))
}

fn act(args: &[&str], file: &Path) -> Result<String, String> {
    let kept = Kept(file.to_owned());
    match args {
        [] => kept.read().map(|p| state(&p)).ok_or_else(|| DISK.to_owned()),
        ["ligar" | "on" | "chave" | "key"] => with_key(&kept),
        ["desligar" | "off"] => {
            kept.edit(|p| (p.on, p.mark) = (false, String::new()))?;
            Ok("Desligado. A chave de antes não vale mais.".to_owned())
        }
        ["permitir" | "allow", name] | ["proibir" | "forbid", name] => {
            let name = NAMES.iter().find(|n| **n == name.replace(' ', "_")).ok_or("Dá para permitir medidas, jogos, lembretes ou criar_lembrete.")?;
            let yes = matches!(args[0], "permitir" | "allow");
            let p = kept.edit(|p| {
                p.free.retain(|f| f != name);
                if yes {
                    p.free.push((*name).to_owned());
                }
            })?;
            Ok(if yes { format!("Permitido: {name}. {}", described(name).1) } else { state(&p) })
        }
        ["ajuda" | "help"] => Ok(HELP.to_owned()),
        _ => Err(HELP.to_owned()),
    }
}

/// Answers in this window until the person says to stop.
fn stays(book: &Book) -> Result<String, String> {
    let mut visits = Visits::new(book);
    if !visits.kept.read().is_some_and(|p| p.on) {
        return Err("Ligue antes: boxbox-linha visita ligar".to_owned());
    }
    let port = visits.open()?;
    println!("{}", crossed(&format!("Atendendo os outros programas deste computador na porta {port}. Deixe esta janela aberta; parar ou Ctrl+C desliga.")));
    let stop = Stop::default();
    let mut console = Console::new(&stop);
    loop {
        for ask in visits.look() {
            println!("{}", crate::console::shown(&ask));
            show(&ask, &stop);
        }
        if visits.door.is_none() {
            return Ok("A visita foi desligada.".to_owned());
        }
        match console.heard(Duration::from_millis(250)) {
            Heard::Line(l) if matches!(l.trim().to_lowercase().as_str(), "parar" | "sair" | "stop" | "exit") => break,
            // Nobody at the keyboard: only the signal ends it.
            Heard::Over => thread::sleep(Duration::from_millis(250)),
            _ => {}
        }
        if signal::asked() || stop.pressed() {
            break;
        }
    }
    Ok("Parei de atender.".to_owned())
}

#[cfg(test)]
mod tests {
    use super::*;

    fn asked(port: u16, head: &str, body: &str) -> (u16, String) {
        let mut s = TcpStream::connect((Ipv4Addr::LOCALHOST, port)).expect("it is open");
        let _ = s.write_all(format!("POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nContent-Type: application/json\r\nContent-Length: {}\r\n{head}\r\n{body}", body.len()).as_bytes());
        let mut all = String::new();
        let _ = s.read_to_string(&mut all);
        (all.get(9..12).and_then(|c| c.parse().ok()).unwrap_or(0), all.split_once("\r\n\r\n").map_or(String::new(), |b| b.1.to_owned()))
    }

    #[test]
    fn only_who_has_the_key_is_answered_and_only_what_was_allowed() {
        let folder = std::env::temp_dir().join(format!("boxbox-visita-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        let (book, file) = (Book::at(&folder), Book::at(&folder).beside(FILE));
        assert!(act(&[], &file).is_ok_and(|s| s.starts_with("Desligado")));
        let mut visits = Visits::new(&book);
        assert!(visits.look().is_empty() && visits.door.is_none());
        let says = act(&["ligar"], &file).expect("it is on");
        let key = says.split_once("Bearer ").expect("the key").1.split('"').next().expect("its end").to_owned();
        assert!(key.len() == 43 && !std::fs::read_to_string(&file).expect("the file").contains(&key));
        let port = visits.open().expect("it opens");
        let mine = format!("Authorization: Bearer {key}\r\n");
        let list = r#"{"jsonrpc":"2.0","id":1,"method":"tools/list"}"#;
        assert_eq!((asked(port, "", list).0, asked(port, "Authorization: Bearer x\r\n", list).0, asked(port, &format!("{mine}Origin: http://a\r\n"), list).0), (401, 401, 403));
        assert_eq!(asked(port, &mine, list), (200, r#"{"jsonrpc":"2.0","id":1,"result":{"tools":[]}}"#.to_owned()));
        assert!(act(&["permitir", "senhas"], &file).is_err() && act(&["permitir", "criar lembrete"], &file).is_ok() && act(&["permitir", "medidas"], &file).is_ok());
        let at = home::now().plus(86_400).stamp().replace(' ', "T");
        let (code, got) = asked(port, &mine, &format!(r#"{{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{{"name":"criar_lembrete","arguments":{{"texto":"regar a horta","quando":"{at}"}}}}}}"#));
        assert!(code == 200 && got.contains("depende do sim"), "{got}");
        assert!(visits.look()[0].contains("regar a horta") && book.read().is_ok_and(|d| d.ringing() == 0));
        let (code, got) = asked(port, &mine, r#"{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"medidas","arguments":{}}}"#);
        assert!(code == 200 && got.contains("\"total_gb\":") && got.contains("\"jogo_aberto\":"), "{got}");
        // From another thread: the system gives the same turn again to who has it.
        let two = thread::scope(|s| s.spawn(|| Visits::new(&book).open().is_err()).join());
        assert!(two.is_ok_and(|refused| refused), "two doors at once");
        // Another key, and the one of before is over.
        act(&["chave"], &file).expect("another key");
        assert_eq!(asked(port, &mine, list).0, 401);
        act(&["desligar"], &file).expect("it is off");
        assert_eq!(asked(port, &mine, list).0, 403);
        visits.looked = None;
        visits.look();
        assert!(visits.door.is_none());
        let _ = std::fs::remove_dir_all(&folder);
    }
}
