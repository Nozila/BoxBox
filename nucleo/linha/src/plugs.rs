//! The programs of others that the person connected, by MCP: how each one is opened and spoken to, and `boxbox-linha programas`. A program
//! of this computer is opened with a clean environment and ends with Box Box; a service is asked by the curl of the system, with the keys in
//! its input and no going to another address. On Windows the file is the same one of the program with the window. On the others the keys are
//! in what the system keeps for this person, and the file has only their names.
use crate::home;
use crate::keys::{Key, Keys, Ring};
use crate::service;
use crate::store;
use crate::web::{curl, Came};
use boxbox_agente::agent::Stop;
use boxbox_agente::album::base64;
use boxbox_agente::json::Json;
use boxbox_agente::lang::t;
use boxbox_agente::mcp::{self, Carrier, Fault, Links, Manner, Plug, Wire};
use boxbox_agente::tr;
use boxbox_sistema::process::{Kept, Line, Order};
use boxbox_sistema::turn;
use std::cell::RefCell;
use std::collections::HashMap;
use std::io::ErrorKind;
use std::path::{Path, PathBuf};
use std::time::{Duration, Instant};

pub const HELP: &str = "Programas e serviços de outros que emprestam as ferramentas deles para a conversa, pelo protocolo aberto MCP.

  boxbox-linha programas                         o que está ligado
  boxbox-linha programas ligar <endereço>        um serviço, que começa com https://. Se ele pedir uma chave, você digita sem aparecer
  boxbox-linha programas ligar <comando>         um programa deste computador, como npx -y nome. Ele só abre depois do seu sim
  boxbox-linha programas ligar <arquivo.json>    o bloco de configuração que os sites dão para copiar, salvo num arquivo
  boxbox-linha programas ferramentas <nome>      o que ele sabe fazer, e o que já roda sem perguntar
  boxbox-linha programas perguntar <nome>        volta a perguntar antes de cada ferramenta dele
  boxbox-linha programas desligar <nome>         deixa guardado, sem usar
  boxbox-linha programas tirar <nome>            tira daqui, com a chave guardada

Uma chave escrita no comando fica no histórico do terminal. Escreva NOME_DA_CHAVE=? e eu peço o valor sem mostrar.
Na conversa eu pergunto antes de usar cada ferramenta. As que só olham podem ganhar um “pode fazer sempre”.";

/// How long each thing may take, in seconds. The first time a program may be downloaded.
const OPEN_FIRST: u64 = 90;
const OPEN: u64 = 60;
const CALL: u64 = 90;
const LIST: u64 = 30;
/// Whatever was not used for this long closes, and gives the memory back.
const IDLE: Duration = Duration::from_secs(180);
const BIGGEST: usize = 8_000_000;
const BEAT: Duration = Duration::from_millis(100);
const LOST: &str = "Não achei a sua pasta de dados.";
const STOPPED: &str = "Parei.";

pub struct Plugs {
    file: PathBuf,
    keys: Box<dyn Keys>,
    stop: Stop,
    open: RefCell<HashMap<String, (Wire<Way>, Instant)>>,
}

/// Where the value of a name is, among the keys.
fn slot(id: &str, name: &str) -> String {
    format!("programa-{id}.{name}")
}

/// On Windows the whole file is closed. On the others what may be a key is not in it.
fn apart(header: bool, name: &str) -> bool {
    cfg!(not(windows)) && (header || mcp::private(name))
}

impl Plugs {
    pub fn here(folder: &Path, stop: &Stop) -> Plugs {
        Plugs { file: folder.join(mcp::FILE), keys: Box::new(Ring::here()), stop: stop.clone(), open: RefCell::default() }
    }

    /// The list of the file. An error is one that could not be read, which is not the same as empty.
    fn kept(&self) -> Result<Vec<Json>, String> {
        match home::unseal(&self.file) {
            Ok(s) => match Json::read(&s) {
                Some(Json::List(l)) => Ok(l),
                _ => Err("O arquivo das conexões está estragado, então não mexi nele.".to_owned()),
            },
            Err(e) if e.kind() == ErrorKind::NotFound => Ok(Vec::new()),
            Err(_) => Err("Não consegui abrir as suas conexões.".to_owned()),
        }
    }

    fn edit<T>(&self, change: impl FnOnce(&mut Vec<Json>) -> Result<T, String>) -> Result<T, String> {
        const DISK: &str = "Não consegui guardar as suas conexões.";
        std::fs::create_dir_all(self.file.parent().ok_or(DISK)?).map_err(|_| DISK)?;
        let _turn = turn::take("BoxBox.Conexoes", &store::beside(&self.file, ".conexoes"), Duration::from_secs(4)).map_err(|_| DISK)?;
        let mut l = self.kept()?;
        let got = change(&mut l)?;
        home::seal(&self.file, &Json::List(l).write()).map_err(|_| DISK)?;
        Ok(got)
    }

    /// Changes one of them, by its id.
    fn set(&self, id: &str, change: impl FnOnce(&mut Plug)) -> Result<(), String> {
        self.edit(|l| {
            let j = l.iter_mut().find(|j| j.text("Id") == id).ok_or("Essa conexão não está mais aqui.")?;
            let mut p = Plug::of(j);
            change(&mut p);
            bare(p).keep(j);
            Ok(())
        })
    }

    /// With its keys, for who opens it.
    fn whole(&self, p: &Plug) -> Plug {
        let mut p = p.clone();
        for (header, l) in [(false, &mut p.env), (true, &mut p.headers)] {
            for (name, value) in l.iter_mut().filter(|(n, v)| v.is_empty() && apart(header, n)) {
                if let Some(k) = self.keys.get(&slot(&p.id, name)) {
                    k.tell().clone_into(value);
                }
            }
        }
        p
    }

    /// Puts the keys where they belong. What is not kept there cannot be used later, so that is an error.
    fn lock(&self, p: &Plug) -> Result<(), String> {
        for (header, l) in [(false, &p.env), (true, &p.headers)] {
            for (name, value) in l.iter().filter(|(n, v)| !v.is_empty() && apart(header, n)) {
                let key = Key::word(value).ok_or_else(|| format!("O valor de {name} tem um sinal que não pode."))?;
                self.keys.put(&slot(&p.id, name), Some(&key))?;
            }
        }
        Ok(())
    }

    fn reach<T>(&self, p: &Plug, seconds: u64, what: impl FnOnce(&mut Wire<Way>) -> Result<T, Fault>) -> Result<T, Fault> {
        let mut open = self.open.borrow_mut();
        if !open.contains_key(&p.id) {
            let whole = self.whole(p);
            let way = if whole.url.is_some() { Way::Post(Box::new(Post::new(whole, &self.stop)?)) } else { Way::Pipe(Pipe::new(&whole, &self.stop)?) };
            let mut wire = Wire::new(way);
            wire.open(seconds)?;
            open.insert(p.id.clone(), (wire, Instant::now()));
        }
        let (wire, used) = open.get_mut(&p.id).ok_or_else(|| Fault::new(LOST))?;
        let got = what(wire);
        *used = Instant::now();
        if got.as_ref().is_err_and(|e| e.lost) {
            open.remove(&p.id);
        }
        got
    }

    /// Closes what was not used for a while.
    pub fn sweep(&self) {
        self.open.borrow_mut().retain(|_, (_, used)| used.elapsed() < IDLE);
    }

    fn shut(&self, id: &str) {
        self.open.borrow_mut().remove(id);
    }

    /// Connects and brings the list of tools. What came of it is in the one that is given back.
    fn tried(&self, p: &Plug) -> Plug {
        self.shut(&p.id);
        let got = self.reach(p, OPEN_FIRST, |w| w.list(LIST));
        let mut p = p.clone();
        match got {
            Ok(new) => {
                p.trouble = if new.is_empty() { t("Conectou, mas não oferece nenhuma ferramenta.") } else { String::new() };
                p.gifts = mcp::renewed(&p.gifts, new);
                p.locked = false;
            }
            Err(e) => {
                p.trouble = e.says;
                p.locked = e.key;
            }
        }
        p
    }
}

/// Without the keys that are in another place.
fn bare(mut p: Plug) -> Plug {
    for (header, l) in [(false, &mut p.env), (true, &mut p.headers)] {
        for (_, value) in l.iter_mut().filter(|(n, _)| apart(header, n)) {
            value.clear();
        }
    }
    p
}

impl Links for Plugs {
    fn all(&self) -> Vec<Plug> {
        self.kept().unwrap_or_default().iter().map(Plug::of).collect()
    }

    fn call(&self, plug: &Plug, tool: &str, args: &Json) -> String {
        let mut again = plug.url.is_some();
        loop {
            match self.reach(plug, OPEN, |w| w.call(tool, args, CALL)) {
                Ok(says) => return says,
                Err(e) if e.code != 0 => return t("A ferramenta recusou o pedido: ") + &e.says,
                // The service forgot this conversation, and did not do what was asked.
                Err(e) if e.lost && again => again = false,
                Err(e) => return e.says,
            }
        }
    }

    fn free(&self, id: &str, tool: &str) {
        let _ = self.set(id, |p| {
            for g in p.gifts.iter_mut().filter(|g| g.name == tool && mcp::calm(g)) {
                g.free = true;
            }
        });
    }
}

enum Way {
    Pipe(Pipe),
    Post(Box<Post>),
}

impl Carrier for Way {
    fn send(&mut self, m: &Json, id: Option<&str>, seconds: u64, manner: &Manner) -> Result<Json, Fault> {
        match self {
            Way::Pipe(p) => p.send(m, id, seconds),
            Way::Post(p) => p.send(m, id, seconds, manner),
        }
    }
}

// ---- a program of this computer, spoken to line by line. It lives only while it is being used

struct Pipe {
    kept: Option<Kept>,
    /// What must not come back in what it complains of.
    hides: Vec<String>,
    stop: Stop,
}

/// The same places the system looks in, so that "npx" is found. Never the current folder.
pub(crate) fn find(name: &str) -> Option<PathBuf> {
    let ends: &[&str] = if cfg!(not(windows)) || Path::new(name).extension().is_some() { &[""] } else { &[".exe", ".cmd", ".bat"] };
    let there = |at: PathBuf| ends.iter().map(|e| PathBuf::from(format!("{}{e}", at.display()))).find(|f| f.is_file());
    if Path::new(name).is_absolute() {
        return there(PathBuf::from(name));
    }
    if name.is_empty() || name.contains(['/', '\\']) {
        return None;
    }
    let path = std::env::var_os("PATH")?;
    std::env::split_paths(&path).filter(|d| d.is_absolute()).find_map(|d| there(d.join(name)))
}

impl Pipe {
    fn new(p: &Plug, stop: &Stop) -> Result<Pipe, Fault> {
        let none = || match p.command.as_str() {
            "npx" | "node" => tr!("Não achei o {} neste computador. Ele vem com o Node.js, em nodejs.org.", p.command),
            "uvx" | "uv" => tr!("Não achei o {} neste computador. Ele vem com o uv, em docs.astral.sh/uv.", p.command),
            _ => tr!("Não achei o programa “{}” neste computador.", p.command),
        };
        let program = find(&p.command).ok_or_else(|| Fault::new(&none()))?;
        let mut order = p.args.iter().fold(Order::new(program), |o, a| o.arg(a));
        order.folder = std::env::home_dir().filter(|h| h.is_dir());
        order.gives = p.env.iter().map(|(n, v)| (n.into(), v.into())).collect();
        order.most = BIGGEST;
        let kept = Kept::start(&order).map_err(|e| Fault::new(&tr!("O sistema não deixou abrir: {}", e)))?;
        Ok(Pipe { kept: Some(kept), hides: p.env.iter().map(|e| e.1.clone()).filter(|v| v.chars().count() > 5).collect(), stop: stop.clone() })
    }

    /// The last thing it complained of, without the keys it was given.
    fn last(&self) -> String {
        let said = self.kept.as_ref().and_then(Kept::last).unwrap_or_default();
        let said = self.hides.iter().fold(said, |s, k| s.replace(k.as_str(), "…"));
        let said: String = said.chars().map(|c| if c.is_control() { ' ' } else { c }).collect();
        if said.is_empty() { said } else { t(" Ele disse: ") + &boxbox_guarda::text::short(&said, 220) }
    }

    fn over(&self) -> Fault {
        // Its last words may still be on the way.
        std::thread::sleep(BEAT);
        Fault { lost: true, ..Fault::new(&(t("O programa fechou sozinho.") + &self.last())) }
    }

    fn send(&mut self, m: &Json, id: Option<&str>, seconds: u64) -> Result<Json, Fault> {
        let Some(kept) = &self.kept else { return Err(self.over()) };
        if !kept.say(m.write().as_bytes()) {
            return Err(self.over());
        }
        let Some(id) = id else { return Ok(Json::Null) };
        let until = Instant::now() + Duration::from_secs(seconds);
        loop {
            if self.stop.pressed() {
                return Err(Fault::new(&t(STOPPED)));
            }
            let left = until.saturating_duration_since(Instant::now());
            if left.is_zero() {
                return Err(Fault::new(&(tr!("O programa não respondeu em {} segundos.", seconds) + &self.last())));
            }
            let line = match kept.hear(left.min(BEAT)) {
                Line::Said(l) => l,
                Line::Quiet => continue,
                Line::Over => return Err(self.over()),
            };
            // What is not of the conversation is what some programs write by mistake.
            let Some(j) = std::str::from_utf8(&line).ok().and_then(|l| Json::read(l.trim())) else { continue };
            if let Some(answer) = mcp::replies(&j) {
                kept.say(answer.write().as_bytes());
            } else if j.get("method").is_none() && j.get("id").and_then(Json::str) == Some(id) {
                return Ok(j);
            }
        }
    }
}

impl Drop for Pipe {
    fn drop(&mut self) {
        if let Some(k) = self.kept.take() {
            k.close(Duration::from_millis(400));
        }
    }
}

// ---- a service of the internet, or on a port of this computer

struct Post {
    plug: Plug,
    url: String,
    curl: PathBuf,
    post: service::Post,
    session: Option<String>,
    manner: Manner,
    stop: Stop,
}

/// One line of the head of an answer.
fn head<'c>(c: &'c Came, name: &str) -> Option<&'c str> {
    c.head.iter().find(|(n, _)| n == name).map(|(_, v)| v.as_str())
}

/// The one that is ours, or an error that is of nobody.
fn ours(j: Json, id: Option<&str>) -> Option<Json> {
    let got = j.get("id").filter(|i| **i != Json::Null);
    let mine = id.is_none() || got.is_some_and(|g| g.str() == id) || got.is_none() && j.get("error").is_some();
    (matches!(j, Json::Map(_)) && mine).then_some(j)
}

impl Post {
    fn new(plug: Plug, stop: &Stop) -> Result<Post, Fault> {
        let none = || Fault::new(&t("Este sistema não tem o curl, e é ele que busca páginas."));
        let (curl, post) = (curl().ok_or_else(none)?, service::Post::here().ok_or_else(none)?);
        for (name, value) in &plug.headers {
            let named = !name.is_empty() && name.bytes().all(|b| b.is_ascii_alphanumeric() || b"-_.".contains(&b));
            if !named || value.chars().any(char::is_control) || !value.is_ascii() {
                return Err(Fault::new(&tr!("A chave ou o cabeçalho “{}” tem um sinal que não pode.", name)));
            }
        }
        Ok(Post { url: plug.url.clone().unwrap_or_default(), plug, curl, post, session: None, manner: Manner::default(), stop: stop.clone() })
    }

    fn order(&self, seconds: u64) -> Order {
        let (time, only) = (seconds.to_string(), if self.url.to_ascii_lowercase().starts_with("https:") { "=https" } else { "=http" });
        // The first one has to be this: nothing that is written in the settings of the person changes the others.
        let args = ["-q", "--silent", "--show-error", "--no-buffer", "--include", "--globoff", "--http1.1", "--proto", only, "--noproxy", "*", "--connect-timeout", "15", "--max-time", &time, "--user-agent", "box-box/4", "--config", "-"];
        let mut order = args.iter().fold(Order::new(&self.curl), |o, a| o.arg(*a));
        order.most = BIGGEST;
        order
    }

    /// What curl reads of who asks.
    fn who(&self) -> Vec<String> {
        let mut l = vec![format!("url = {}", service::quoted(&self.url))];
        let mut header = |n: &str, v: &str| l.push(format!("header = {}", service::quoted(&format!("{n}: {v}"))));
        header("Expect", "");
        for (n, v) in &self.plug.headers {
            header(n, v);
        }
        if let Some(v) = &self.manner.version {
            header("MCP-Protocol-Version", v);
        }
        if let Some(s) = &self.session {
            header("Mcp-Session-Id", s);
        }
        l
    }

    fn send(&mut self, m: &Json, id: Option<&str>, seconds: u64, manner: &Manner) -> Result<Json, Fault> {
        self.manner = manner.clone();
        let (method, mut l) = (m.text("method"), self.who());
        let mut header = |n: &str, v: &str| l.push(format!("header = {}", service::quoted(&format!("{n}: {v}"))));
        header("Content-Type", "application/json");
        header("Accept", "application/json, text/event-stream");
        if manner.modern {
            header("Mcp-Method", &method);
            if let Some(n) = m.get("params").and_then(|p| p.get("name")).and_then(Json::str) {
                let plain = !n.is_empty() && n.bytes().all(|b| b.is_ascii_graphic());
                header("Mcp-Name", &if plain { n.to_owned() } else { format!("=?base64?{}?=", base64(n.as_bytes())) });
            }
        }
        l.extend(self.post.body(&m.write()).ok_or_else(|| Fault::new(&t("Esse pedido é grande demais para o curl deste sistema.")))?);
        let came = self.told(&l.join("\n"), id, seconds)?;
        if (300..400).contains(&came.code) {
            let to = head(&came, "location").map_or(String::new(), |l| t(", para ") + &boxbox_guarda::text::short(l, 200));
            return Err(Fault::new(&(t("O endereço mudou de lugar") + &to + &t(". Use o novo, se confiar nele."))));
        }
        let body = || Json::read(String::from_utf8_lossy(&came.body).trim());
        if (200..300).contains(&came.code) {
            if let Some(s) = head(&came, "mcp-session-id").filter(|s| s.len() < 1000 && s.bytes().all(|b| b.is_ascii_graphic())) {
                self.session = Some(s.to_owned());
            }
            return match id {
                None => Ok(Json::Null),
                Some(_) => body().and_then(|j| ours(j, id)).ok_or_else(|| Fault::new(&t("O serviço terminou sem responder."))),
            };
        }
        if matches!(came.code, 401 | 403) {
            return Err(Fault { key: true, ..Fault::new(&t(if self.plug.headers.is_empty() { "O serviço pede uma chave." } else { "O serviço recusou a chave." })) });
        }
        if let Some(j) = body().and_then(|j| ours(j, None)).filter(|j| j.get("error").is_some_and(|e| *e != Json::Null)) {
            return Ok(j);
        }
        if method == "initialize" && came.code != 429 && (400..500).contains(&came.code) {
            if self.url.trim_end_matches('/').ends_with("/sse") {
                return Err(Fault::new(&t("Esse endereço usa a forma antiga de conexão (SSE). Procure no site do serviço o endereço que termina em /mcp.")));
            }
            return Err(Fault::refused(i64::from(came.code), &t("O serviço recusou a conexão.")));
        }
        if came.code == 404 && self.session.take().is_some() {
            return Err(Fault { lost: true, ..Fault::new(&t("A conexão expirou.")) });
        }
        Err(Fault::new(&if came.code == 429 { t("O serviço pediu para esperar um pouco.") } else { tr!("O serviço respondeu com o erro {}.", came.code) }))
    }

    /// What came. Of a stream of events, only the one that is ours, as soon as it is there: some keep it open after that.
    fn told(&self, config: &str, id: Option<&str>, seconds: u64) -> Result<Came, Fault> {
        let away = || Fault::new(&t("Não consegui falar com o serviço. Veja o endereço e a internet."));
        let late = || Fault::new(&tr!("O serviço não respondeu em {} segundos.", seconds));
        let mut kept = Kept::start(&self.order(seconds)).map_err(|_| away())?;
        kept.say(config.as_bytes());
        kept.hush();
        let until = Instant::now() + Duration::from_secs(seconds + 2);
        let (mut all, mut came, mut data) = (Vec::new(), None::<Came>, String::new());
        let ended = loop {
            if self.stop.pressed() {
                return Err(Fault::new(&t(STOPPED)));
            }
            if Instant::now() > until {
                return Err(late());
            }
            let mut line = match kept.hear(BEAT) {
                Line::Said(l) => l,
                Line::Quiet => continue,
                Line::Over => break true,
            };
            let Some(c) = &mut came else {
                line.push(b'\n');
                all.extend_from_slice(&line);
                if line == b"\r\n" {
                    came = Came::read(&all);
                }
                if all.len() > 256 << 10 {
                    return Err(away());
                }
                continue;
            };
            if c.body.len() + line.len() + data.len() > BIGGEST {
                return Err(Fault::new(&t("O serviço terminou sem responder.")));
            }
            if !head(c, "content-type").is_some_and(|k| k.to_ascii_lowercase().starts_with("text/event-stream")) {
                c.body.extend_from_slice(&line);
                c.body.push(b'\n');
                continue;
            }
            let line = String::from_utf8_lossy(&line);
            let line = line.trim_end_matches('\r');
            if let Some(d) = line.strip_prefix("data:") {
                data += if data.is_empty() { "" } else { "\n" };
                data += d.trim_start_matches(' ');
            } else if line.is_empty() && !data.is_empty() {
                if let Some(j) = Json::read(&std::mem::take(&mut data)).and_then(|j| ours(j, id)) {
                    c.body = j.write().into_bytes();
                    break false;
                }
            }
        };
        let why = if ended && came.as_ref().is_none_or(|c| c.body.is_empty()) { self.why(&kept) } else { None };
        match (why, came) {
            (Some(28), _) => Err(late()),
            (Some(35 | 51 | 53 | 58 | 59 | 60 | 66 | 77 | 80 | 83 | 90 | 91), _) => Err(Fault::new(&t("A conexão com o serviço não é segura, então não continuei."))),
            (_, None) => Err(away()),
            (Some(_), Some(_)) => Err(Fault::new(&t("A conexão com o serviço caiu."))),
            (None, Some(mut c)) => {
                // The last event may come without an empty line after it.
                if let Some(j) = Json::read(&data).and_then(|j| ours(j, id)).filter(|_| c.body.is_empty()) {
                    c.body = j.write().into_bytes();
                }
                Ok(c)
            }
        }
    }

    /// The number of the error of curl: "curl: (28) ...". Its words are not repeated.
    fn why(&self, kept: &Kept) -> Option<u32> {
        let until = Instant::now() + BEAT * 3;
        loop {
            let said = kept.last();
            if let Some(n) = said.as_deref().and_then(|s| s.split_once('(')?.1.split_once(')')?.0.parse().ok()) {
                return Some(n);
            }
            if Instant::now() > until {
                return None;
            }
            std::thread::sleep(BEAT / 4);
        }
    }
}

impl Drop for Post {
    /// The service is told that this conversation is over. It does not matter if it does not hear.
    fn drop(&mut self) {
        if self.session.is_some() {
            let config = self.who().join("\n") + "\nrequest = \"DELETE\"\n";
            let _ = boxbox_sistema::process::run(&Order { input: config.into_bytes(), time: Duration::from_secs(3), ..self.order(2) }, self.stop.flag());
        }
    }
}

// ---- the command

/// How the person is asked: a text that does not show, or a yes.
pub(crate) struct Asks<'a> {
    pub typed: &'a dyn Fn(&str) -> Result<String, String>,
    pub agrees: &'a dyn Fn(&str) -> bool,
}

fn agrees(question: &str) -> bool {
    eprintln!("{}", boxbox_agente::crossed::exact(question));
    let mut line = String::new();
    std::io::stdin().read_line(&mut line).is_ok() && matches!(boxbox_guarda::text::plain(line.trim()).as_str(), "sim" | "s" | "pode" | "yes" | "y")
}

pub fn run(args: &[&str]) -> Result<String, String> {
    let file = home::file().ok_or(LOST)?;
    let plugs = Plugs::here(file.parent().ok_or(LOST)?, &Stop::default());
    act(args, &plugs, &Asks { typed: &crate::yard::typed, agrees: &agrees })
}

fn state(p: &Plug) -> String {
    let how = if p.off {
        "desligado".to_owned()
    } else if p.locked {
        "pede uma chave".to_owned()
    } else if !p.trouble.is_empty() {
        p.trouble.clone()
    } else {
        match p.gifts.len() {
            1 => "1 ferramenta".to_owned(),
            n => format!("{n} ferramentas"),
        }
    };
    format!("{} ({}): {how}", p.name, p.says())
}

fn named(l: &[Plug], name: &str) -> Result<Plug, String> {
    let plain = |s: &str| boxbox_guarda::text::plain(s.trim());
    l.iter().find(|p| plain(&p.name) == plain(name) || p.id == plain(name)).cloned().ok_or_else(|| format!("Não há nenhum programa ligado com o nome {name}. Para ver os que há: boxbox-linha programas"))
}

pub(crate) fn act(args: &[&str], plugs: &Plugs, asks: &Asks) -> Result<String, String> {
    let all = || plugs.kept().map(|l| l.iter().map(Plug::of).collect::<Vec<_>>());
    match args {
        [] => {
            let l = all()?;
            Ok(if l.is_empty() { "Nenhum programa de outros está ligado aqui. Para ver como: boxbox-linha programas ajuda".to_owned() } else { l.iter().map(state).collect::<Vec<_>>().join("\n") })
        }
        ["ligar" | "on" | "add", what @ ..] if !what.is_empty() => join(what, plugs, asks),
        ["ferramentas" | "tools", name @ ..] if !name.is_empty() => {
            let p = named(&all()?, &name.join(" "))?;
            let one = |g: &mcp::Gift| {
                let how = if g.free { "roda sem perguntar" } else if mcp::calm(g) { "pergunto antes, e pode ganhar um sempre" } else { "pergunto toda vez" };
                format!("{}: {how}. {}", g.name, boxbox_guarda::text::short(&g.about, 160)).trim_end().to_owned()
            };
            Ok(if p.gifts.is_empty() { state(&p) } else { p.gifts.iter().map(one).collect::<Vec<_>>().join("\n") })
        }
        ["perguntar" | "ask", name @ ..] if !name.is_empty() => {
            let p = named(&all()?, &name.join(" "))?;
            plugs.set(&p.id, |p| p.gifts.iter_mut().for_each(|g| g.free = false))?;
            Ok(format!("Volto a perguntar antes de cada ferramenta: {}.", p.name))
        }
        ["desligar" | "off", name @ ..] if !name.is_empty() => {
            let p = named(&all()?, &name.join(" "))?;
            plugs.set(&p.id, |p| p.off = true)?;
            plugs.shut(&p.id);
            Ok(format!("Desligado: {}. Para voltar: boxbox-linha programas ligar {}", p.name, p.name))
        }
        ["tirar" | "remove", name @ ..] if !name.is_empty() => {
            let p = named(&all()?, &name.join(" "))?;
            plugs.edit(|l| {
                l.retain(|j| j.text("Id") != p.id);
                Ok(())
            })?;
            plugs.shut(&p.id);
            for (header, l) in [(false, &p.env), (true, &p.headers)] {
                for (n, _) in l.iter().filter(|(n, _)| apart(header, n)) {
                    plugs.keys.put(&slot(&p.id, n), None)?;
                }
            }
            Ok(format!("Tirei: {}.", p.name))
        }
        ["ajuda" | "help"] => Ok(HELP.to_owned()),
        _ => Err(HELP.to_owned()),
    }
}

/// What was written, as it was in one line. A block of settings may come in a file.
fn given(what: &[&str]) -> Result<String, String> {
    if let [one] = what {
        let file = Path::new(one);
        if file.extension().is_some_and(|e| e.eq_ignore_ascii_case("json")) && file.is_file() {
            return std::fs::read_to_string(file).map_err(|_| "Não consegui ler esse arquivo.".to_owned());
        }
        return Ok((*one).to_owned());
    }
    Ok(what.iter().map(|w| if w.contains(' ') { format!("\"{w}\"") } else { (*w).to_owned() }).collect::<Vec<_>>().join(" "))
}

fn join(what: &[&str], plugs: &Plugs, asks: &Asks) -> Result<String, String> {
    let had: Vec<Plug> = plugs.kept()?.iter().map(Plug::of).collect();
    // The name of one that is off.
    if let Ok(p) = named(&had, &what.join(" ")) {
        let p = plugs.tried(&Plug { off: false, ..p });
        plugs.set(&p.id, |x| *x = p.clone())?;
        return Ok(state(&p));
    }
    let mut says = Vec::new();
    for p in mcp::parse(&given(what)?)? {
        let now: Vec<Plug> = plugs.kept()?.iter().map(Plug::of).collect();
        let mut p = mcp::placed(&now, p);
        if let Some(was) = now.iter().find(|x| x.says() == p.says() && x.env.len() == p.env.len() && x.headers.len() == p.headers.len()) {
            says.push(format!("{} já estava ligado aqui.", was.name));
            continue;
        }
        if p.url.is_none() && !(asks.agrees)(&format!("Vou abrir este programa no seu computador, com a sua conta. Ele pode fazer tudo o que você pode, então só diga sim se confiar em quem fez:\n{}\nPosso? (sim ou não)", p.says())) {
            says.push(format!("Não abri: {}.", p.name));
            continue;
        }
        for (n, v) in p.env.iter_mut().chain(&mut p.headers).filter(|(_, v)| v == "?") {
            *v = (asks.typed)(&format!("Digite o valor de {n} e aperte Enter. Ele não aparece."))?;
        }
        plugs.lock(&p)?;
        let mut new = plugs.tried(&p);
        if new.locked && new.url.is_some() && new.headers.is_empty() {
            let key = (asks.typed)(&format!("{} pede uma chave. Cole a chave e aperte Enter. Ela não aparece.", p.name))?;
            let key = Key::new(&key).ok_or("Não recebi uma chave que sirva.")?;
            new.headers = vec![("Authorization".to_owned(), format!("Bearer {}", key.tell()))];
            plugs.lock(&new)?;
            new = plugs.tried(&new);
        }
        plugs.edit(|l| {
            let mut j = Json::Null;
            bare(new.clone()).keep(&mut j);
            l.push(j);
            Ok(())
        })?;
        says.push(state(&new));
    }
    Ok(says.join("\n"))
}

/// With programs and services that were made up, in 127.0.0.1, and through the real curl.
#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::mcp::Gift;
    use std::io::{BufRead, Read, Write};
    use std::net::TcpListener;
    use std::sync::{Arc, Mutex};
    use std::thread::spawn;

    #[derive(Default)]
    struct Made(RefCell<HashMap<String, Key>>);

    impl Keys for Made {
        fn get(&self, slot: &str) -> Option<Key> {
            self.0.borrow().get(slot).cloned()
        }
        fn put(&self, slot: &str, key: Option<&Key>) -> Result<(), String> {
            let mut l = self.0.borrow_mut();
            match key {
                Some(k) => l.insert(slot.to_owned(), k.clone()),
                None => l.remove(slot),
            };
            Ok(())
        }
    }

    fn plugs(name: &str) -> (PathBuf, Plugs) {
        let folder = std::env::temp_dir().join(format!("boxbox-programas-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        std::fs::create_dir_all(&folder).expect("a folder");
        let p = Plugs { keys: Box::<Made>::default(), ..Plugs::here(&folder, &Stop::default()) };
        (folder, p)
    }

    /// Not a test: it is the program that the next one opens.
    #[test]
    fn as_a_program() {
        if std::env::var_os("HORTA_TOKEN").is_none() {
            return;
        }
        let tell = |s: &str| {
            println!("{s}");
            let _ = std::io::stdout().flush();
        };
        let mut lines = std::io::stdin().lock().lines();
        while let Some(Ok(line)) = lines.next() {
            let Some(j) = Json::read(&line) else { continue };
            let id = j.text("id");
            let answer = |r: &str| tell(&format!(r#"{{"jsonrpc":"2.0","id":"{id}","result":{r}}}"#));
            match j.text("method").as_str() {
                "initialize" => answer(r#"{"protocolVersion":"2025-11-25"}"#),
                "tools/list" => answer(r#"{"tools":[{"name":"get_rain","description":"Rain of the garden","annotations":{"readOnlyHint":true}},{"name":"water_garden","description":"Waters it"}]}"#),
                "tools/call" if j.get("params").is_some_and(|p| p.text("name") == "get_rain") => {
                    // It asks something first, and only answers after it hears back.
                    tell(r#"{"jsonrpc":"2.0","id":9,"method":"ping"}"#);
                    let back = lines.next().and_then(Result::ok).unwrap_or_default();
                    answer(&format!(r#"{{"content":[{{"type":"text","text":"3 mm {}"}}]}}"#, if back.contains(r#""id":9,"result""#) { "ok" } else { "sem resposta" }));
                }
                "tools/call" => {
                    eprintln!("a chave horta-inventada não abre a torneira");
                    std::process::exit(3);
                }
                _ => {}
            }
        }
    }

    #[test]
    fn a_program_of_this_computer_is_opened_only_with_a_yes() {
        let (folder, plugs) = plugs("local");
        let me = std::env::current_exe().expect("my own path").to_string_lossy().into_owned();
        let block = Json::Map(vec![("mcpServers".to_owned(), Json::Map(vec![("Horta".to_owned(), Json::Map(vec![
            ("command".to_owned(), Json::Text(me)),
            ("args".to_owned(), Json::List(["--exact", "plugs::tests::as_a_program", "--nocapture"].map(|a| Json::Text(a.to_owned())).to_vec())),
            ("env".to_owned(), Json::Map(vec![("HORTA_TOKEN".to_owned(), Json::Text("?".to_owned()))])),
        ]))]))]);
        let file = folder.join("horta.json");
        std::fs::write(&file, block.write()).expect("a file");
        let file = file.to_string_lossy();
        let asked = RefCell::new(Vec::new());
        let add = |yes: bool| {
            act(&["ligar", &file], &plugs, &Asks {
                typed: &|_| Ok("horta-inventada".to_owned()),
                agrees: &|q| {
                    asked.borrow_mut().push(q.to_owned());
                    yes
                },
            })
        };
        assert_eq!(add(false), Ok("Não abri: Horta.".to_owned()));
        assert!(plugs.all().is_empty() && asked.borrow()[0].contains("as_a_program"));
        let says = add(true).expect("it connects");
        assert!(says.starts_with("Horta (") && says.ends_with("2 ferramentas"), "{says}");
        assert!(add(true).is_ok_and(|s| s.contains("já estava ligado")));
        // The key is in no text and, where the file is open, not in the file.
        let kept = home::unseal(&folder.join(mcp::FILE)).expect("the file");
        assert!(!says.contains("inventada") && kept.contains("inventada") == cfg!(windows), "{kept}");
        let (p, none) = (plugs.all().remove(0), Json::Map(Vec::new()));
        assert_eq!(plugs.call(&p, "get_rain", &none), "3 mm ok");
        assert_eq!(plugs.call(&p, "water_garden", &none), "O programa fechou sozinho. Ele disse: a chave … não abre a torneira");
        // It is opened again for the next one.
        assert_eq!(plugs.call(&p, "get_rain", &none), "3 mm ok");
        plugs.free("horta", "get_rain");
        plugs.free("horta", "water_garden");
        let run = |l: &[&str]| act(l, &plugs, &Asks { typed: &|_| Err(String::new()), agrees: &|_| false });
        assert_eq!(run(&["ferramentas", "horta"]), Ok("get_rain: roda sem perguntar. Rain of the garden\nwater_garden: pergunto toda vez. Waters it".to_owned()));
        assert!(run(&["perguntar", "Horta"]).is_ok() && !plugs.all()[0].gifts[0].free);
        assert!(run(&["desligar", "Horta"]).is_ok() && plugs.all()[0].off && run(&[]).is_ok_and(|s| s.ends_with("desligado")));
        assert!(run(&["tirar", "Horta"]).is_ok() && plugs.all().is_empty() && run(&["tirar", "Horta"]).is_err());
        let _ = std::fs::remove_dir_all(&folder);
    }

    /// One connection for each answer of the list. An answer that ends in "…" is left open.
    fn serves(answers: Vec<String>) -> (String, Arc<Mutex<Vec<String>>>) {
        let door = TcpListener::bind("127.0.0.1:0").expect("a port");
        let at = format!("http://{}/mcp", door.local_addr().expect("its address"));
        let heard = Arc::new(Mutex::new(Vec::new()));
        let keep = Arc::clone(&heard);
        spawn(move || {
            let mut open = Vec::new();
            for answer in answers {
                let Ok((mut s, _)) = door.accept() else { return };
                let (mut all, mut part) = (Vec::new(), [0; 4096]);
                loop {
                    let n = s.read(&mut part).unwrap_or(0);
                    all.extend_from_slice(&part[..n]);
                    let text = String::from_utf8_lossy(&all).into_owned();
                    let size = text.lines().find_map(|l| l.to_ascii_lowercase().strip_prefix("content-length:")?.trim().parse::<usize>().ok()).unwrap_or(0);
                    if n == 0 || text.split_once("\r\n\r\n").is_some_and(|(_, b)| b.len() >= size) {
                        keep.lock().expect("a list").push(text);
                        break;
                    }
                }
                let _ = s.write_all(answer.trim_end_matches('…').as_bytes());
                if answer.ends_with('…') {
                    open.push(s);
                }
            }
            std::thread::sleep(Duration::from_secs(30));
        });
        (at, heard)
    }

    fn json(code: &str, more: &str, body: &str) -> String {
        format!("HTTP/1.1 {code}\r\nContent-Type: application/json\r\n{more}Content-Length: {}\r\nConnection: close\r\n\r\n{body}", body.len())
    }

    fn result(id: u32, r: &str) -> String {
        format!(r#"{{"jsonrpc":"2.0","id":"c{id}","result":{r}}}"#)
    }

    #[test]
    fn a_service_is_asked_with_its_key_and_its_session() {
        let (folder, plugs) = plugs("longe");
        let hello = || json("200 OK", "Mcp-Session-Id: s1\r\n", &result(1, r#"{"protocolVersion":"2025-11-25"}"#));
        let went = || "HTTP/1.1 202 Accepted\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".to_owned();
        let event = format!("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n\r\nevent: message\ndata: {{\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\"}}\n\ndata: {}\n\n…", result(3, r#"{"content":[{"type":"text","text":"sol às 9h"}]}"#));
        let (at, heard) = serves(vec![
            json("401 Unauthorized", "", "{}"),
            hello(), went(), json("200 OK", "", &result(2, r#"{"tools":[{"name":"get_sky","description":"The sky","annotations":{"readOnlyHint":true}}]}"#)),
            event,
            json("404 Not Found", "", ""),
            hello(), went(), json("200 OK", "", &result(2, r#"{"content":[{"type":"text","text":"lua @ 21h"}]}"#)),
            "HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:1/outro\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".to_owned(),
        ]);
        let run = |l: &[&str]| act(l, &plugs, &Asks { typed: &|_| Ok("ceu-inventado".to_owned()), agrees: &|_| false });
        assert_eq!(run(&["ligar", &at]), Ok(format!("Local ({at}): 1 ferramenta")));
        let (p, args) = (plugs.all().remove(0), Json::Map(vec![("a".to_owned(), Json::Text("ana@exemplo.com".to_owned()))]));
        let began = Instant::now();
        assert_eq!(plugs.call(&p, "get_sky", &args), "sol às 9h");
        assert!(began.elapsed() < Duration::from_secs(15), "it waited for the end of what does not end");
        assert_eq!(plugs.call(&p, "get_sky", &args), "lua @ 21h");
        // It does not go to another address, and says where it was sent.
        assert_eq!(plugs.call(&p, "get_sky", &args), "O endereço mudou de lugar, para http://127.0.0.1:1/outro. Use o novo, se confiar nele.");
        let heard = heard.lock().expect("a list").clone();
        assert!(!heard[0].contains("Authorization") && heard[1..].iter().all(|h| h.contains("Authorization: Bearer ceu-inventado")), "{heard:#?}");
        assert!(!heard[1].contains("Mcp-Session-Id") && heard[2..6].iter().all(|h| h.contains("Mcp-Session-Id: s1")) && !heard[6].contains("Mcp-Session-Id"));
        assert!(heard[4].contains("\"a\":\"ana\\u0040exemplo.com\"") && heard[4].contains("MCP-Protocol-Version: 2025-11-25"));
        let _ = std::fs::remove_dir_all(&folder);
    }

    #[test]
    fn what_goes_wrong_is_said() {
        let (folder, plugs) = plugs("errado");
        let none = Json::Map(Vec::new());
        let ask = |answers: Vec<String>| {
            let (at, _) = serves(answers);
            plugs.call(&Plug { id: at.clone(), url: Some(at), ..Plug::default() }, "x", &none)
        };
        assert_eq!(ask(vec![json("500 Oops", "", "")]), "O serviço respondeu com o erro 500.");
        assert_eq!(ask(vec![json("429 Wait", "", "")]), "O serviço pediu para esperar um pouco.");
        assert_eq!(ask(vec![json("200 OK", "", "oi")]), "O serviço terminou sem responder.");
        // The greeting is refused, and then it is asked in the newer way.
        assert_eq!(ask(vec![json("400 Bad", "", "nada"), json("200 OK", "", &result(2, "{}")), json("200 OK", "", r#"{"id":"c3","error":{"code":-32602,"message":"falta a cidade"}}"#)]), "A ferramenta recusou o pedido: falta a cidade");
        let gone = TcpListener::bind("127.0.0.1:0").and_then(|l| l.local_addr()).expect("a port");
        let at = |u: String| Plug { id: u.clone(), url: Some(u), ..Plug::default() };
        assert_eq!(plugs.call(&at(format!("http://{gone}/")), "x", &none), "Não consegui falar com o serviço. Veja o endereço e a internet.");
        let odd = Plug { headers: vec![("X-A\r\nHost".to_owned(), "b".to_owned())], ..at("http://127.0.0.1:9/".to_owned()) };
        assert!(plugs.call(&odd, "x", &none).starts_with("A chave ou o cabeçalho"));
        assert_eq!(plugs.call(&Plug { id: "n".to_owned(), command: "programa-que-nao-existe".to_owned(), ..Plug::default() }, "x", &none), "Não achei o programa “programa-que-nao-existe” neste computador.");
        plugs.stop.press();
        assert_eq!(ask(vec![json("200 OK", "", "")]), "Parei.");
        let _ = std::fs::remove_dir_all(&folder);
    }

    #[test]
    fn a_file_that_does_not_open_is_not_written_over() {
        let (folder, plugs) = plugs("estragado");
        home::seal(&folder.join(mcp::FILE), "{meio").expect("a file");
        assert!(plugs.set("x", |p| p.off = true).is_err() && home::unseal(&folder.join(mcp::FILE)).is_ok_and(|s| s == "{meio"));
        // What another version wrote in it stays.
        home::seal(&folder.join(mcp::FILE), r#"[{"Id":"sol","Name":"Sol","Url":"https://sol.exemplo/mcp","Novo":7}]"#).expect("a file");
        plugs.set("sol", |p| p.gifts = vec![Gift { name: "a".to_owned(), ..Gift::default() }]).expect("it changes");
        assert!(home::unseal(&folder.join(mcp::FILE)).is_ok_and(|s| s.contains("\"Novo\":7") && s.contains("\"Name\":\"a\"")));
        assert!(plugs.set("lua", |_| ()).is_err());
        let _ = std::fs::remove_dir_all(&folder);
    }
}
