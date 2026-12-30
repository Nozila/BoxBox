//! For the programs that want a key and an address, like the extensions and the tools that talk to a service. They get a key that is not
//! real and the address of this door. The key only works here, for one account, while that program is open; when a request comes with it,
//! the real one takes its place and the request goes to the server of the account, and to no other.
use crate::fault::{Fault, Result};
use crate::fields::Secret;
use crate::keeper::{Keeper, Who};
use crate::seal::random;
use crate::send::Ask;
use crate::wire::{body, head, lines, size, Piece, Road};
use std::io::Write;
use std::net::{Ipv4Addr, SocketAddr, TcpListener, TcpStream};
use std::sync::atomic::{AtomicBool, AtomicUsize, Ordering};
use std::sync::{Arc, Mutex, PoisonError};
use std::time::Duration;

const HEAD: usize = 64 << 10;
const BODY: usize = 32 << 20;
const CROWD: usize = 32;

struct Lent {
    /// The sum of the false key: who reads this memory does not get even that one, and comparing says nothing by the time it takes.
    sum: [u8; 32],
    alias: String,
    program: String,
}

pub struct Door {
    at: SocketAddr,
    lent: Arc<Mutex<Vec<Lent>>>,
    shut: Arc<AtomicBool>,
}

/// What the program receives in the place of the key and of the address of the service.
#[derive(Debug)]
pub struct Loan {
    pub key: Secret,
    pub address: String,
}

fn sum(b: &[u8]) -> [u8; 32] {
    aws_lc_rs::digest::digest(&aws_lc_rs::digest::SHA256, b).as_ref().try_into().unwrap_or_default()
}

fn seconds() -> u64 {
    std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs())
}

impl Door {
    pub fn open(keeper: Arc<Mutex<Keeper>>, road: Arc<dyn Road>) -> Result<Door> {
        let door = TcpListener::bind((Ipv4Addr::LOCALHOST, 0)).map_err(|_| Fault::Net)?;
        let at = door.local_addr().map_err(|_| Fault::Net)?;
        let (lent, shut, crowd) = (Arc::new(Mutex::new(Vec::new())), Arc::new(AtomicBool::new(false)), Arc::new(AtomicUsize::new(0)));
        let d = Door { at, lent: lent.clone(), shut: shut.clone() };
        std::thread::spawn(move || {
            for tcp in door.incoming() {
                if shut.load(Ordering::Acquire) {
                    return;
                }
                let Ok(tcp) = tcp else { continue };
                if crowd.fetch_add(1, Ordering::AcqRel) >= CROWD {
                    crowd.fetch_sub(1, Ordering::AcqRel);
                    continue;
                }
                let (keeper, road, lent, crowd) = (keeper.clone(), road.clone(), lent.clone(), crowd.clone());
                std::thread::spawn(move || {
                    let _ = serve(tcp, at, &keeper, &*road, &lent);
                    crowd.fetch_sub(1, Ordering::AcqRel);
                });
            }
        });
        Ok(d)
    }
    /// The person said yes before (`Keeper::grant`); here only the false key is made.
    pub fn lend(&self, alias: &str, program: &str) -> Result<Loan> {
        let key: String = std::iter::once("boxbox-emprestada-".to_owned()).chain(random::<32>()?.iter().map(|b| format!("{b:02x}"))).collect();
        self.lent.lock().unwrap_or_else(PoisonError::into_inner).push(Lent { sum: sum(key.as_bytes()), alias: alias.to_owned(), program: program.to_owned() });
        Ok(Loan { key: Secret::new(key.into_bytes()), address: format!("http://{}", self.at) })
    }
    /// The program closed: what it had is not worth anything any more.
    pub fn end(&self, program: &str) {
        self.lent.lock().unwrap_or_else(PoisonError::into_inner).retain(|l| l.program != program);
    }
}

impl Drop for Door {
    fn drop(&mut self) {
        self.shut.store(true, Ordering::Release);
        // It is waiting for somebody: this is somebody.
        let _ = TcpStream::connect_timeout(&self.at, Duration::from_secs(1));
    }
}

fn say(to: &mut TcpStream, code: u16, why: Fault) -> Result<()> {
    let text = format!("{{\"error\":{{\"message\":\"boxbox: {}\",\"type\":\"boxbox\"}}}}", why.word());
    write!(to, "HTTP/1.1 {code} Box Box\r\nContent-Type: application/json\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{text}", text.len()).map_err(|_| Fault::Net)
}

fn serve(mut tcp: TcpStream, at: SocketAddr, keeper: &Mutex<Keeper>, road: &dyn Road, lent: &Mutex<Vec<Lent>>) -> Result<()> {
    tcp.set_read_timeout(Some(Duration::from_secs(30))).and_then(|()| tcp.set_write_timeout(Some(Duration::from_secs(60)))).map_err(|_| Fault::Net)?;
    let (alias, program, mut ask) = match hear(&mut tcp, at, keeper, lent) {
        Ok(a) => a,
        Err(f) => return say(&mut tcp, if f == Fault::NotGranted { 401 } else { 400 }, f),
    };
    let ready = {
        let mut k = keeper.lock().unwrap_or_else(PoisonError::into_inner);
        k.home(&alias, &std::mem::take(&mut ask.url)).and_then(|url| k.send(&Who::Program(program), &alias, Ask { url, ..ask }, seconds()))
    };
    let ready = match ready {
        Ok(r) => r,
        Err(f) => return say(&mut tcp, 403, f),
    };
    let (mut began, mut chunks) = (false, false);
    let mut out = tcp.try_clone().map_err(|_| Fault::Net)?;
    let r = road.go(&ready, &mut |p| {
        began = true;
        match p {
            Piece::Head(code, head) => {
                let mut b = format!("HTTP/1.1 {code} Box Box\r\n");
                head.iter().filter(|(_, v)| !v.contains(['\r', '\n'])).for_each(|(n, v)| b.push_str(&format!("{n}: {v}\r\n")));
                chunks = !(ready.bare || code == 204 || code == 304);
                b.push_str(if chunks { "Transfer-Encoding: chunked\r\nConnection: close\r\n\r\n" } else { "Connection: close\r\n\r\n" });
                out.write_all(b.as_bytes()).is_ok()
            }
            Piece::Body(b) => write!(out, "{:x}\r\n", b.len()).and_then(|()| out.write_all(b)).and_then(|()| out.write_all(b"\r\n")).is_ok(),
        }
    });
    match r {
        // The end is only said when it was the end: a cut answer has to look cut.
        Ok(()) if chunks => out.write_all(b"0\r\n\r\n").map_err(|_| Fault::Net),
        Ok(()) => Ok(()),
        Err(f) if !began => say(&mut tcp, 502, f),
        Err(f) => Err(f),
    }
}

/// Whose key it is, and what is asked. A page of the internet can also knock at a door of this computer, and it always says who it is.
fn hear(tcp: &mut TcpStream, at: SocketAddr, keeper: &Mutex<Keeper>, lent: &Mutex<Vec<Lent>>) -> Result<(String, String, Ask)> {
    let (text, rest) = head(tcp, Vec::new(), HEAD)?;
    let mut parts = text.split("\r\n");
    let first: Vec<&str> = parts.next().unwrap_or("").split(' ').collect();
    let [method, path, "HTTP/1.1" | "HTTP/1.0"] = first[..] else { return Err(Fault::BadRequest) };
    let all = lines(parts)?;
    let hosts: Vec<&str> = all.iter().filter(|(n, _)| n == "host").map(|(_, v)| v.as_str()).collect();
    if hosts != [at.to_string().as_str()] || !path.starts_with('/') || all.iter().any(|(n, _)| n == "origin" || n.starts_with("sec-fetch-")) {
        return Err(Fault::BadRequest);
    }
    // The false key comes where the program would put the real one, and each program has its own way.
    let said: Vec<[u8; 32]> = all.iter().flat_map(|(_, v)| v.split(' ')).filter(|v| v.starts_with("boxbox-emprestada-")).map(|v| sum(v.as_bytes())).collect();
    let (alias, program) = lent.lock().unwrap_or_else(PoisonError::into_inner).iter().find(|l| said.contains(&l.sum)).map(|l| (l.alias.clone(), l.program.clone())).ok_or(Fault::NotGranted)?;
    let mut said = Vec::new();
    if let Some(n) = size(&all)? {
        body(tcp, rest, n, &mut |b| {
            said.extend_from_slice(b);
            if said.len() > BODY { Err(Fault::TooBig) } else { Ok(true) }
        })?;
    }
    let slot = keeper.lock().unwrap_or_else(PoisonError::into_inner).slot(&alias)?;
    // Not even the false one goes out.
    let head = all.into_iter().filter(|(n, v)| *n != slot.header && !v.contains("boxbox-emprestada-")).collect();
    Ok((alias, program, Ask { method: method.to_owned(), url: path.to_owned(), head, body: said }))
}
