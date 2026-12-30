//! The closed line to the server, and what comes back. The server has to prove who it is before one letter of the request leaves, and a way
//! to another address is only told, never walked.
use crate::fault::{Fault, Result};
use crate::scrub::Scrub;
use crate::send::{token, Ready};
use rustls::pki_types::ServerName;
use rustls::{ClientConfig, ClientConnection, StreamOwned};
use rustls_platform_verifier::BuilderVerifierExt;
use std::io::{self, Read, Write};
use std::net::{TcpStream, ToSocketAddrs};
use std::sync::Arc;
use std::time::Duration;

const DIAL: Duration = Duration::from_secs(8);
/// A model may think for a long time before the first word.
const READS: Duration = Duration::from_secs(300);
const HEAD: usize = 64 << 10;

/// What comes back, in order: first the head, and then pieces of the body.
#[derive(Debug, PartialEq, Eq)]
pub enum Piece<'a> {
    Head(u16, Vec<(String, String)>),
    Body(&'a [u8]),
}

/// Who takes a request to its server. tell gives back false when nobody wants the rest.
pub trait Road: Send + Sync {
    fn go(&self, what: &Ready, tell: &mut dyn FnMut(Piece) -> bool) -> Result<()>;
}

/// The keys of the line are exchanged in two ways at once, X25519 and ML-KEM-768, when the server knows the second: who keeps what goes by
/// today, to open it when there is a computer for that, needs to break both.
pub(crate) fn sums() -> Arc<rustls::crypto::CryptoProvider> {
    Arc::new(rustls::crypto::aws_lc_rs::default_provider())
}

pub struct Internet {
    config: Arc<ClientConfig>,
    /// Only for the tests, that have their server in this computer.
    at: Option<(String, u16)>,
}

impl Internet {
    /// Who says that a server is itself is the system, and no variable of the environment changes the way: not even a proxy.
    pub fn new() -> Result<Internet> {
        let c = ClientConfig::builder_with_provider(sums()).with_safe_default_protocol_versions().and_then(BuilderVerifierExt::with_platform_verifier);
        Ok(Internet { config: Arc::new(c.map_err(|_| Fault::Tls)?.with_no_client_auth()), at: None })
    }
    fn dial(&self, what: &Ready) -> Result<TcpStream> {
        let (host, port) = self.at.clone().unwrap_or((what.to.host.clone(), what.to.port));
        let all = (host.as_str(), port).to_socket_addrs().map_err(|_| Fault::Net)?;
        let tcp = all.into_iter().find_map(|a| TcpStream::connect_timeout(&a, DIAL).ok()).ok_or(Fault::Net)?;
        tcp.set_read_timeout(Some(READS)).and_then(|()| tcp.set_write_timeout(Some(DIAL * 4))).and_then(|()| tcp.set_nodelay(true)).map_err(|_| Fault::Net)?;
        Ok(tcp)
    }
}

fn why(e: &io::Error) -> Fault {
    if e.get_ref().is_some_and(|x| x.is::<rustls::Error>()) { Fault::Tls } else { Fault::Net }
}

impl Road for Internet {
    fn go(&self, what: &Ready, tell: &mut dyn FnMut(Piece) -> bool) -> Result<()> {
        let name = ServerName::try_from(what.to.host.clone()).map_err(|_| Fault::BadAddress)?;
        let mut tcp = self.dial(what)?;
        let mut line = ClientConnection::new(self.config.clone(), name).map_err(|_| Fault::Tls)?;
        while line.is_handshaking() {
            line.complete_io(&mut tcp).map_err(|e| why(&e))?;
        }
        let mut s = StreamOwned::new(line, tcp);
        s.write_all(what.head.bytes()).and_then(|()| s.write_all(&what.body)).and_then(|()| s.flush()).map_err(|e| why(&e))?;
        relay(&mut s, what, tell)
    }
}

/// Reads the head of a message, and what came after it in the same piece. first: what already came.
pub(crate) fn head(from: &mut impl Read, first: Vec<u8>, most: usize) -> Result<(String, Vec<u8>)> {
    let (mut all, mut part) = (first, [0u8; 4096]);
    loop {
        if let Some(i) = all.windows(4).position(|w| w == b"\r\n\r\n") {
            let rest = all.split_off(i + 4);
            all.truncate(i);
            return Ok((String::from_utf8(all).map_err(|_| Fault::BadRequest)?, rest));
        }
        if all.len() > most {
            return Err(Fault::TooBig);
        }
        let n = from.read(&mut part).map_err(|e| why(&e))?;
        if n == 0 {
            return Err(Fault::Net);
        }
        all.extend_from_slice(&part[..n]);
    }
}

/// The lines after the first. An odd one is refused: two readers could understand two things.
pub(crate) fn lines<'a>(all: impl Iterator<Item = &'a str>) -> Result<Vec<(String, String)>> {
    let one = |l: &str| l.split_once(':').filter(|(n, v)| token(n) && !v.contains(['\r', '\n', '\0'])).map(|(n, v)| (n.to_ascii_lowercase(), v.trim().to_owned()));
    all.map(one).collect::<Option<_>>().ok_or(Fault::BadRequest)
}

/// How long the body is.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(crate) enum Size {
    Known(u64),
    Chunks,
    /// Until the other side closes.
    Open,
}

/// None: nobody said.
pub(crate) fn size(head: &[(String, String)]) -> Result<Option<Size>> {
    let all = |name: &str| head.iter().filter(|(n, _)| n == name).map(|(_, v)| v.as_str()).collect::<Vec<_>>();
    match (&all("transfer-encoding")[..], &all("content-length")[..]) {
        ([], []) => Ok(None),
        ([one], []) if one.eq_ignore_ascii_case("chunked") => Ok(Some(Size::Chunks)),
        ([], [n, rest @ ..]) if rest.iter().all(|r| r == n) && n.bytes().all(|c| c.is_ascii_digit()) => n.parse().map(|n| Some(Size::Known(n))).map_err(|_| Fault::BadRequest),
        _ => Err(Fault::BadRequest),
    }
}

/// first: what already came with the head. each gives back false to stop.
pub(crate) fn body(from: &mut impl Read, first: Vec<u8>, size: Size, each: &mut dyn FnMut(&[u8]) -> Result<bool>) -> Result<()> {
    let mut all = io::Cursor::new(first).chain(from);
    let mut part = vec![0u8; 16 << 10];
    let mut pass = |all: &mut dyn Read, mut left: u64, open: bool| -> Result<bool> {
        while left > 0 {
            let most = usize::try_from(left).unwrap_or(usize::MAX).min(part.len());
            match all.read(&mut part[..most]).map_err(|e| why(&e))? {
                0 if open => return Ok(true),
                0 => return Err(Fault::Net),
                n => {
                    left -= n as u64;
                    if !each(&part[..n])? {
                        return Ok(false);
                    }
                }
            }
        }
        Ok(true)
    };
    let line = |all: &mut dyn Read| -> Result<String> {
        let (mut l, mut one) = (Vec::new(), [0u8; 1]);
        while !l.ends_with(b"\r\n") {
            if l.len() > 1024 || all.read(&mut one).map_err(|e| why(&e))? == 0 {
                return Err(Fault::Net);
            }
            l.push(one[0]);
        }
        l.truncate(l.len() - 2);
        String::from_utf8(l).map_err(|_| Fault::BadRequest)
    };
    match size {
        Size::Known(n) => pass(&mut all, n, false).map(|_| ()),
        Size::Open => pass(&mut all, u64::MAX, true).map(|_| ()),
        Size::Chunks => loop {
            let l = line(&mut all)?;
            let n = l.split(';').next().unwrap_or("").trim();
            let n = Some(n).filter(|n| !n.is_empty() && n.bytes().all(|c| c.is_ascii_hexdigit())).and_then(|n| u64::from_str_radix(n, 16).ok()).ok_or(Fault::BadRequest)?;
            if n == 0 {
                while !line(&mut all)?.is_empty() {}
                return Ok(());
            }
            if !pass(&mut all, n, false)? {
                return Ok(());
            }
            if !line(&mut all)?.is_empty() {
                return Err(Fault::BadRequest);
            }
        },
    }
}

/// The answer, without the value in it and without what is only between us and the server.
pub(crate) fn relay(from: &mut impl Read, what: &Ready, tell: &mut dyn FnMut(Piece) -> bool) -> Result<()> {
    let put = format!("[{}]", what.alias);
    let mut first = Vec::new();
    let (code, all, rest) = loop {
        let (text, rest) = head(from, first, HEAD)?;
        let mut parts = text.split("\r\n");
        let code = parts.next().unwrap_or("").strip_prefix("HTTP/1.").and_then(|f| f.get(2..5)).and_then(|c| c.parse::<u16>().ok()).ok_or(Fault::BadRequest)?;
        let all = lines(parts)?;
        // "Go on": the real one comes after.
        if !(100..200).contains(&code) {
            break (code, all, rest);
        }
        if code == 101 {
            return Err(Fault::BadRequest);
        }
        first = rest;
    };
    // Packed, the value could be inside without being seen.
    if all.iter().any(|(n, v)| n == "content-encoding" && !v.eq_ignore_ascii_case("identity") && !v.is_empty()) {
        return Err(Fault::Opaque);
    }
    let clean = |s: &str| String::from_utf8_lossy(&Scrub::all(&what.key, &put, s.as_bytes())).into_owned();
    let size = size(&all)?.unwrap_or(Size::Open);
    let shown = all.iter().filter(|(n, _)| !matches!(n.as_str(), "connection" | "transfer-encoding" | "content-length" | "keep-alive" | "trailer" | "upgrade" | "alt-svc")).map(|(n, v)| (clean(n), clean(v))).collect();
    if !tell(Piece::Head(code, shown)) || what.bare || code == 204 || code == 304 {
        return Ok(());
    }
    let mut scrub = Scrub::new(&what.key, &put);
    let mut goes = true;
    body(from, rest, size, &mut |b| {
        let b = scrub.push(b);
        goes = b.is_empty() || tell(Piece::Body(&b));
        Ok(goes)
    })?;
    let last = scrub.end();
    if goes && !last.is_empty() {
        tell(Piece::Body(&last));
    }
    Ok(())
}

/// A server of this computer, that answers what the test wants and keeps what it heard.
#[cfg(test)]
pub(crate) mod server {
    use super::*;
    use rustls::pki_types::pem::PemObject;
    use rustls::pki_types::{CertificateDer, PrivateKeyDer};
    use rustls::{RootCertStore, ServerConfig, ServerConnection};
    use std::net::TcpListener;
    use std::sync::Mutex;

    pub struct Server {
        pub road: Internet,
        pub heard: Arc<Mutex<Vec<String>>>,
    }

    /// name: for whom the certificate is. Every request is heard whole and gets the same answer.
    pub fn new(name: &str, answer: impl Fn(&str) -> Vec<u8> + Send + 'static) -> Server {
        static NEXT: std::sync::atomic::AtomicU32 = std::sync::atomic::AtomicU32::new(0);
        let at = std::env::temp_dir().join(format!("boxbox-cofre-tls-{}-{}", std::process::id(), NEXT.fetch_add(1, std::sync::atomic::Ordering::Relaxed)));
        std::fs::create_dir_all(&at).expect("a folder");
        std::fs::write(at.join("c.cnf"), format!("[req]\ndistinguished_name=d\nx509_extensions=e\nprompt=no\n[d]\nCN={name}\n[e]\nsubjectAltName=DNS:{name}\n")).expect("it is written");
        let made = std::process::Command::new("openssl").current_dir(&at).args(["req", "-x509", "-newkey", "rsa:2048", "-sha256", "-nodes", "-days", "30", "-config", "c.cnf", "-keyout", "k.pem", "-out", "c.pem"]).output().expect("openssl");
        assert!(made.status.success(), "{}", String::from_utf8_lossy(&made.stderr));
        let (cert, key) = (CertificateDer::from_pem_file(at.join("c.pem")).expect("a certificate"), PrivateKeyDer::from_pem_file(at.join("k.pem")).expect("a key"));
        std::fs::remove_dir_all(&at).expect("it goes away");
        let mut roots = RootCertStore::empty();
        roots.add(cert.clone()).expect("it is trusted");
        let client = ClientConfig::builder_with_provider(sums()).with_safe_default_protocol_versions().expect("versions").with_root_certificates(roots).with_no_client_auth();
        let config = Arc::new(ServerConfig::builder_with_provider(sums()).with_safe_default_protocol_versions().expect("versions").with_no_client_auth().with_single_cert(vec![cert], key).expect("a server"));
        let door = TcpListener::bind("127.0.0.1:0").expect("a door");
        let port = door.local_addr().expect("an address").port();
        let heard = Arc::new(Mutex::new(Vec::new()));
        let ears = heard.clone();
        std::thread::spawn(move || {
            for tcp in door.incoming().flatten() {
                let mut s = StreamOwned::new(ServerConnection::new(config.clone()).expect("a line"), tcp);
                let Ok((text, rest)) = head(&mut s, Vec::new(), HEAD) else { continue };
                let all = lines(text.split("\r\n").skip(1)).expect("it is right");
                let mut said = Vec::new();
                if let Some(n) = size(&all).expect("a size") {
                    let _ = body(&mut s, rest, n, &mut |b| {
                        said.extend_from_slice(b);
                        Ok(true)
                    });
                }
                let by = s.conn.negotiated_key_exchange_group().map(|g| g.name());
                assert_eq!(by, Some(rustls::NamedGroup::X25519MLKEM768), "the two exchanges at once");
                let whole = format!("{text}\r\n\r\n{}", String::from_utf8_lossy(&said));
                let back = answer(&whole);
                ears.lock().expect("nobody fell").push(whole);
                let _ = s.write_all(&back).and_then(|()| s.flush());
                s.conn.send_close_notify();
                let _ = s.flush();
            }
        });
        Server { road: Internet { config: Arc::new(client), at: Some(("127.0.0.1".to_owned(), port)) }, heard }
    }

    /// The same server, seen by who only trusts what the system trusts.
    pub fn stranger(s: &Server) -> Internet {
        Internet { at: s.road.at.clone(), ..Internet::new().expect("the system answers") }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::chest::Account;
    use crate::fields::Secret;
    use crate::place::Site;
    use crate::send::{ready, Ask};

    const KEY: &str = "sk-PLANTADA-123";

    fn asks(path: &str) -> Ready {
        let mut a = Account::new("Horta", 1).expect("an account");
        a.sites.extend(Site::new("api.example.com", false));
        ready(&a, Secret::from(KEY), Ask { method: "POST".into(), url: format!("https://api.example.com{path}"), head: Vec::new(), body: b"oi".to_vec() }).expect("it is fine")
    }
    fn gone(road: &dyn Road, what: &Ready) -> (Result<()>, u16, Vec<(String, String)>, String) {
        let (mut code, mut lines, mut all) = (0, Vec::new(), Vec::new());
        let r = road.go(what, &mut |p| {
            match p {
                Piece::Head(c, l) => (code, lines) = (c, l),
                Piece::Body(b) => all.extend_from_slice(b),
            }
            true
        });
        (r, code, lines, String::from_utf8(all).expect("words"))
    }

    #[test]
    fn a_server_that_says_the_key_back_is_covered() {
        let s = server::new("api.example.com", |heard| {
            let echo = format!("ouvi {} e {}", heard.lines().find(|l| l.starts_with("authorization")).unwrap_or(""), "c2stUExBTlRBREEtMTIz");
            let (a, b) = echo.split_at(echo.len() / 2 - 9);
            format!("HTTP/1.1 401 No\r\nX-Eco: {KEY}\r\nTransfer-Encoding: chunked\r\n\r\n{:x}\r\n{a}\r\n{:x};x=y\r\n{b}\r\n0\r\n\r\n", a.len(), b.len()).into_bytes()
        });
        let what = asks("/v1");
        let (r, code, lines, text) = gone(&s.road, &what);
        assert_eq!((r, code), (Ok(()), 401));
        assert!(s.heard.lock().expect("nobody fell")[0].contains(KEY), "the server got it");
        assert_eq!(text, format!("ouvi authorization: Bearer [{0}] e [{0}]", what.alias));
        assert_eq!(lines, [("x-eco".to_owned(), format!("[{}]", what.alias))]);
    }

    #[test]
    fn a_way_to_another_place_is_told_and_not_walked() {
        let s = server::new("api.example.com", |_| format!("HTTP/1.1 302 Found\r\nLocation: https://outro.com/?k={KEY}\r\nContent-Length: 0\r\n\r\n").into_bytes());
        let what = asks("/v1");
        let (r, code, lines, _) = gone(&s.road, &what);
        assert_eq!((r, code), (Ok(()), 302));
        assert_eq!(lines, [("location".to_owned(), format!("https://outro.com/?k=[{}]", what.alias))]);
        assert_eq!(s.heard.lock().expect("nobody fell").len(), 1);
    }

    #[test]
    fn who_does_not_prove_who_it_is_hears_nothing() {
        let s = server::new("outro.com", |_| b"HTTP/1.1 200 OK\r\n\r\n".to_vec());
        assert_eq!(gone(&s.road, &asks("/v1")).0, Err(Fault::Tls), "the name is of another");
        let s = server::new("api.example.com", |_| b"HTTP/1.1 200 OK\r\n\r\n".to_vec());
        assert_eq!(gone(&server::stranger(&s), &asks("/v1")).0, Err(Fault::Tls), "nobody that the system trusts signed it");
        assert!(s.heard.lock().expect("nobody fell").is_empty());
    }

    #[test]
    fn an_answer_that_cannot_be_looked_at_is_not_given() {
        let s = server::new("api.example.com", |_| b"HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: 3\r\n\r\nabc".to_vec());
        assert_eq!(gone(&s.road, &asks("/v1")), (Err(Fault::Opaque), 0, Vec::new(), String::new()));
    }

    #[test]
    fn odd_answers_are_refused() {
        let what = asks("/v1");
        let hear = |b: &str| relay(&mut b.as_bytes(), &what, &mut |_| true);
        assert_eq!((hear("HTTP/1.1 100 Continue\r\n\r\n"), hear("HTTP/1.1 103 Early\r\nLink: x\r\n\r\nHTTP/1.1 204 No\r\n\r\n")), (Err(Fault::Net), Ok(())));
        for odd in [
            "FTP 200\r\n\r\n",
            "HTTP/1.1 200 OK\r\nsem dois pontos\r\n\r\n",
            "HTTP/1.1 200 OK\r\nContent-Length: 3\r\nTransfer-Encoding: chunked\r\n\r\n",
            "HTTP/1.1 200 OK\r\nContent-Length: 3\r\nContent-Length: 4\r\n\r\nabc",
            "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n-1\r\n",
            "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n1\r\nab\r\n0\r\n\r\n",
        ] {
            assert_eq!(hear(odd), Err(Fault::BadRequest), "{odd:?}");
        }
        assert_eq!(hear("HTTP/1.1 200 OK\r\nContent-Length: 9\r\n\r\nabc"), Err(Fault::Net), "cut");
        assert_eq!(hear("HTTP/1.1 200 OK\r\n\r\nabc"), Ok(()));
    }
}
