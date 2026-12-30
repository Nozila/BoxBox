//! The box of e-mail of the person: the line to its servers, and `boxbox-linha email`. The line is closed to others by rustls, and who
//! says that the server is really that one is the system. Where the box is stays in email.json, the same file of the program with the
//! window; the password is in what the system keeps for this person, and is only typed by the person.
use crate::home;
use crate::keys::{Key, Keys, Ring, MAIL};
use boxbox_agente::agent::Stop;
use boxbox_agente::json::Json;
use boxbox_agente::lang::t;
use boxbox_agente::mailman::{self, Sent, Who};
use boxbox_agente::post::{self, Fault, Letter, Post, Query, FAR, OFF};
use boxbox_sistema::hush::Hush;
use boxbox_sistema::random;
use rustls::crypto::CryptoProvider;
use rustls::pki_types::ServerName;
use rustls::{ClientConfig, ClientConnection, StreamOwned};
use rustls_platform_verifier::BuilderVerifierExt;
use std::io::{Error, ErrorKind, IsTerminal, Read, Result, Write};
use std::net::{TcpStream, ToSocketAddrs};
use std::path::{Path, PathBuf};
use std::sync::Arc;
use std::time::{Duration, Instant};

pub const HELP: &str = "O seu e-mail: leio sem marcar como lido e só mando o que você confirmar.

  boxbox-linha email                       se está ligado, e em qual endereço
  boxbox-linha email ligar <endereço>      liga, com uma senha de app digitada sem aparecer
  boxbox-linha email desligar              desliga, e apaga a senha guardada

Se o servidor do seu e-mail não for o de costume, ponha no fim: boxbox-linha email ligar <endereço> <servidor>";

const FILE: &str = "email.json";
const DIAL: Duration = Duration::from_secs(8);
const READS: Duration = Duration::from_secs(40);
const SENDS: Duration = Duration::from_secs(60);
const BEAT: Duration = Duration::from_millis(250);

/// Who does the sums of the closed line. rustls now prefers another one, that also exchanges keys that a quantum computer would not open,
/// but it needs a compiler of C and an assembler in the three systems. This one is as closed as the e-mail servers themselves are today.
#[allow(deprecated, reason = "only for not having the post-quantum exchange")]
fn provider() -> Arc<CryptoProvider> {
    Arc::new(rustls::crypto::ring::default_provider())
}

/// How the servers are reached. A test has its own, in this computer.
#[derive(Clone)]
pub struct Doors {
    config: Option<Arc<ClientConfig>>,
    imap: u16,
    smtp: u16,
}

impl Doors {
    /// Closed, or none: there is no other way in.
    fn here() -> Doors {
        let config = ClientConfig::builder_with_provider(provider()).with_safe_default_protocol_versions();
        let config = config.and_then(BuilderVerifierExt::with_platform_verifier).map(|c| Arc::new(c.with_no_client_auth()));
        Doors { config: config.ok(), imap: 993, smtp: 587 }
    }
}

/// A line that ends when it is late, or when the person says to stop.
struct Wire {
    tcp: TcpStream,
    until: Instant,
    stop: Stop,
}

impl Wire {
    fn to(host: &str, port: u16, time: Duration, stop: &Stop) -> Result<Wire> {
        let until = Instant::now() + time;
        let mut why = Error::from(ErrorKind::NotFound);
        for at in (host, port).to_socket_addrs()? {
            if stop.pressed() {
                return Err(ErrorKind::ConnectionAborted.into());
            }
            match TcpStream::connect_timeout(&at, DIAL) {
                Ok(tcp) => {
                    tcp.set_read_timeout(Some(BEAT))?;
                    tcp.set_write_timeout(Some(BEAT))?;
                    return Ok(Wire { tcp, until, stop: stop.clone() });
                }
                Err(e) => why = e,
            }
        }
        Err(why)
    }

    fn again<T>(&mut self, mut what: impl FnMut(&mut TcpStream) -> Result<T>) -> Result<T> {
        loop {
            if self.stop.pressed() {
                return Err(ErrorKind::ConnectionAborted.into());
            }
            if Instant::now() > self.until {
                // `TimedOut` would be tried again by who calls.
                return Err(ErrorKind::BrokenPipe.into());
            }
            match what(&mut self.tcp) {
                Err(e) if matches!(e.kind(), ErrorKind::WouldBlock | ErrorKind::TimedOut | ErrorKind::Interrupted) => {}
                done => return done,
            }
        }
    }
}

impl Read for Wire {
    fn read(&mut self, to: &mut [u8]) -> Result<usize> {
        self.again(|s| s.read(to))
    }
}

impl Write for Wire {
    fn write(&mut self, from: &[u8]) -> Result<usize> {
        self.again(|s| s.write(from))
    }
    fn flush(&mut self) -> Result<()> {
        self.again(TcpStream::flush)
    }
}

type Line = StreamOwned<ClientConnection, Wire>;

/// Why a line did not close.
enum Open {
    /// The server did not prove who it is.
    Unsafe,
    Fell,
}

/// The same line, closed to others. The server has to prove that it is `host` before anything of the person is said.
fn closed(wire: Wire, host: &str, doors: &Doors) -> std::result::Result<Line, Open> {
    let name = ServerName::try_from(host.to_owned()).map_err(|_| Open::Unsafe)?;
    let config = doors.config.clone().ok_or(Open::Unsafe)?;
    let mut line = StreamOwned::new(ClientConnection::new(config, name).map_err(|_| Open::Unsafe)?, wire);
    while line.conn.is_handshaking() {
        line.conn.complete_io(&mut line.sock).map_err(|e| if e.kind() == ErrorKind::InvalidData { Open::Unsafe } else { Open::Fell })?;
    }
    Ok(line)
}

/// Where the box is, as the program with the window keeps it.
fn kept(folder: &Path) -> Json {
    std::fs::read_to_string(folder.join(FILE)).ok().and_then(|s| Json::read(s.trim_start_matches('\u{feff}'))).unwrap_or(Json::Null)
}

pub struct Mail {
    folder: PathBuf,
    keys: Box<dyn Keys>,
    doors: Doors,
    stop: Stop,
}

/// What it takes to go in.
struct In {
    address: String,
    server: String,
    key: Key,
}

impl Mail {
    pub fn here(folder: &Path, stop: &Stop) -> Mail {
        Mail { folder: folder.to_owned(), keys: Box::new(Ring::here()), doors: Doors::here(), stop: stop.clone() }
    }

    fn way(&self) -> std::result::Result<In, Fault> {
        let (j, off) = (kept(&self.folder), || Fault::Told(t(OFF)));
        let address = j.text("Address").trim().to_owned();
        if address.is_empty() {
            return Err(off());
        }
        let server = Some(j.text("Server").trim().to_owned()).filter(|s| !s.is_empty()).map_or_else(|| post::host(&address), Ok).map_err(Fault::Told)?;
        Ok(In { address, server, key: self.keys.get(MAIL).ok_or_else(off)? })
    }

    fn box_of(&self, way: &In) -> std::result::Result<Line, Fault> {
        let wire = Wire::to(&way.server, self.doors.imap, READS, &self.stop).map_err(|_| Fault::Away(t(FAR)))?;
        closed(wire, &way.server, &self.doors).map_err(|why| match why {
            Open::Unsafe => Fault::Told(Sent::Open.says("")),
            Open::Fell => Fault::Away(t(FAR)),
        })
    }

    fn sends(&self, data: &Json) -> Sent {
        let Ok(way) = self.way() else { return Sent::Barred };
        let host = post::outgoing(&way.server);
        let mut name = [0; 16];
        let Ok(mut wire) = random::fill(&mut name).and_then(|()| Wire::to(&host, self.doors.smtp, SENDS, &self.stop)) else { return Sent::Never };
        if let Err(why) = mailman::greets(&mut wire) {
            return why;
        }
        let mut line = match closed(wire, &host, &self.doors) {
            Ok(line) => line,
            Err(Open::Unsafe) => return Sent::Open,
            Err(Open::Fell) => return Sent::Never,
        };
        let name = name.iter().map(|b| format!("{b:02x}")).collect::<String>();
        mailman::send(&mut line, &Who { address: &way.address, key: way.key.tell() }, data, &name, home::now(), home::zone())
    }
}

impl Post for Mail {
    /// "" when it is off.
    fn address(&self) -> String {
        self.way().map_or_else(|_| String::new(), |w| w.address)
    }

    fn read(&self, what: &Query) -> std::result::Result<Vec<Letter>, Fault> {
        let way = self.way()?;
        let mut line = self.box_of(&way)?;
        mailman::read(&mut line, &Who { address: &way.address, key: way.key.tell() }, what, home::now(), home::zone())
    }

    fn send(&self, data: &Json) -> String {
        self.sends(data).says(&data.text("para"))
    }
}

// ---- the command

/// The password, as the person types it.
fn typed(address: &str) -> std::result::Result<String, String> {
    let there = std::io::stdin().is_terminal();
    let hush = there.then(Hush::new).flatten();
    if there && hush.is_none() {
        return Err("Não consegui esconder o que é digitado neste terminal, então não vou pedir a senha aqui.".to_owned());
    }
    if there {
        let says = if post::spaced(address) { "Cole a senha de app, criada na sua conta de e-mail, e aperte Enter. Ela não aparece." } else { "Digite a senha do e-mail e aperte Enter. Ela não aparece. Se o seu e-mail tiver senha de app, use uma." };
        eprintln!("{}", boxbox_agente::crossed::crossed(says));
    }
    let mut line = String::new();
    std::io::stdin().read_line(&mut line).map_err(|_| "Não recebi uma senha.".to_owned())?;
    Ok(line)
}

pub fn run(args: &[&str]) -> std::result::Result<String, String> {
    let file = home::file().ok_or("Não achei a sua pasta de dados.")?;
    let mail = Mail::here(file.parent().ok_or("Não achei a sua pasta de dados.")?, &Stop::default());
    act(args, &mail, &typed)
}

fn act(args: &[&str], mail: &Mail, typed: &dyn Fn(&str) -> std::result::Result<String, String>) -> std::result::Result<String, String> {
    let file = mail.folder.join(FILE);
    let keep = |j: &Json| home::write(&file, j.write().as_bytes()).map_err(|e| format!("Não consegui guardar: {e}"));
    match args {
        [] => Ok(match mail.address() {
            a if a.is_empty() => "O e-mail está desligado. Para ligar: boxbox-linha email ligar <endereço>".to_owned(),
            a => format!("O e-mail está ligado: {a}. Leio sem marcar como lido e só mando o que você confirmar."),
        }),
        ["ligar" | "on", address, rest @ ..] if rest.len() < 2 => {
            let server = rest.first().map_or_else(|| post::host(address), |s| Ok((*s).to_owned()))?;
            if !post::addressed(address) || !post::served(&server) {
                return Err("Esse endereço de e-mail não parece certo.".to_owned());
            }
            let said = typed(address)?;
            let said = if post::spaced(address) { said.replace(' ', "") } else { said };
            let way = In { address: (*address).to_owned(), server, key: Key::word(&said).ok_or("Não recebi uma senha que sirva.")? };
            // Looked at before it is kept, so that a wrong one is known now.
            let mut line = mail.box_of(&way).map_err(Fault::says)?;
            mailman::enters(&mut line, &Who { address: &way.address, key: way.key.tell() }).map_err(Fault::says)?;
            let mut j = Some(kept(&mail.folder)).filter(|j| matches!(j, Json::Map(_))).unwrap_or(Json::Map(Vec::new()));
            j.put("Address", Json::Text(way.address.clone()));
            j.put("Server", Json::Text(way.server.clone()));
            mail.keys.put(MAIL, Some(&way.key))?;
            keep(&j)?;
            Ok(format!("E-mail ligado: {address}. Pergunte: tem e-mail novo?"))
        }
        ["desligar" | "off"] => {
            mail.keys.put(MAIL, None)?;
            let mut j = kept(&mail.folder);
            if let Json::Map(_) = j {
                j.put("Address", Json::Null);
                keep(&j)?;
            }
            Ok("E-mail desligado, e a senha saiu deste computador.".to_owned())
        }
        ["ajuda" | "help"] => Ok(HELP.to_owned()),
        _ => Err(HELP.to_owned()),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use rustls::pki_types::pem::PemObject;
    use rustls::pki_types::{CertificateDer, PrivateKeyDer};
    use rustls::{RootCertStore, ServerConfig, ServerConnection};
    use std::cell::RefCell;
    use std::net::TcpListener;
    use std::process::Command;
    use std::thread::{spawn, JoinHandle};

    const PASS: &str = "senha inventada";

    struct Made(RefCell<Option<Key>>);

    impl Keys for Made {
        fn get(&self, maker: &str) -> Option<Key> {
            self.0.borrow().clone().filter(|_| maker == MAIL)
        }
        fn put(&self, _: &str, key: Option<&Key>) -> std::result::Result<(), String> {
            *self.0.borrow_mut() = key.cloned();
            Ok(())
        }
    }

    /// A server of this computer, with a certificate made now. What it gives back is all that it was told.
    struct Server {
        port: u16,
        told: JoinHandle<String>,
    }

    fn folder(name: &str) -> PathBuf {
        let at = std::env::temp_dir().join(format!("boxbox-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&at);
        std::fs::create_dir_all(&at).expect("a folder");
        at
    }

    /// The certificate of "localhost", that nobody but the test trusts.
    fn proof(at: &Path) -> (CertificateDer<'static>, PrivateKeyDer<'static>) {
        std::fs::write(at.join("c.cnf"), "[req]\ndistinguished_name=d\nx509_extensions=x\nprompt=no\n[d]\nCN=localhost\n[x]\nsubjectAltName=DNS:localhost\nbasicConstraints=critical,CA:FALSE\nextendedKeyUsage=serverAuth\n").expect("written");
        let made = Command::new("openssl").current_dir(at).args(["req", "-x509", "-newkey", "rsa:2048", "-sha256", "-nodes", "-days", "30", "-config", "c.cnf", "-keyout", "k.pem", "-out", "c.pem"]).output().expect("openssl");
        assert!(made.status.success(), "{}", String::from_utf8_lossy(&made.stderr));
        (CertificateDer::from_pem_file(at.join("c.pem")).expect("a certificate"), PrivateKeyDer::from_pem_file(at.join("k.pem")).expect("a key"))
    }

    fn lines(s: &mut impl Read, told: &mut String) -> Option<String> {
        let mut l = Vec::new();
        let mut b = [0];
        while s.read(&mut b).ok()? == 1 {
            if b[0] == b'\n' {
                let l = String::from_utf8_lossy(&l).trim_end().to_owned();
                *told += &format!("{l}\n");
                return Some(l);
            }
            l.push(b[0]);
        }
        None
    }

    fn talks(s: &mut (impl Read + Write), told: &mut String, says: &dyn Fn(&str) -> String) {
        while let Some(l) = lines(s, told) {
            let back = says(&l);
            if !back.is_empty() && s.write_all(back.as_bytes()).and_then(|()| s.flush()).is_err() {
                return;
            }
        }
    }

    /// `open`: how it begins before the line is closed, up to STARTTLS.
    fn server((cert, key): (CertificateDer<'static>, PrivateKeyDer<'static>), open: bool, first: &'static str, says: impl Fn(&str) -> String + Send + 'static) -> Server {
        let door = TcpListener::bind("127.0.0.1:0").expect("a port");
        let port = door.local_addr().expect("its address").port();
        let config = ServerConfig::builder_with_provider(provider()).with_safe_default_protocol_versions().expect("versions").with_no_client_auth().with_single_cert(vec![cert], key).expect("a certificate");
        let told = spawn(move || {
            let (mut tcp, _) = door.accept().expect("somebody");
            tcp.set_read_timeout(Some(Duration::from_secs(20))).expect("set");
            let mut told = String::new();
            if open {
                tcp.write_all(b"220 oi\r\n").expect("said");
                lines(&mut tcp, &mut told);
                tcp.write_all(b"250-oi\r\n250 STARTTLS\r\n").expect("said");
                lines(&mut tcp, &mut told);
                tcp.write_all(b"220 vai\r\n").expect("said");
                told += "--\n";
            }
            let mut line = StreamOwned::new(ServerConnection::new(Arc::new(config)).expect("a server"), tcp);
            if line.write_all(first.as_bytes()).and_then(|()| line.flush()).is_ok() {
                talks(&mut line, &mut told, &says);
            }
            told
        });
        Server { port, told }
    }

    fn mail(at: &Path, trusts: Option<CertificateDer<'static>>, imap: u16, smtp: u16) -> Mail {
        let mut doors = Doors::here();
        if let Some(c) = trusts {
            let mut roots = RootCertStore::empty();
            roots.add(c).expect("it is added");
            let config = ClientConfig::builder_with_provider(provider()).with_safe_default_protocol_versions().expect("versions").with_root_certificates(roots).with_no_client_auth();
            doors.config = Some(Arc::new(config));
        }
        std::fs::write(at.join(FILE), r#"{"Address":"lia@exemplo.com","Server":"localhost","Brief":true}"#).expect("written");
        Mail { folder: at.to_owned(), keys: Box::new(Made(RefCell::new(Key::word(PASS)))), doors: Doors { imap, smtp, ..doors }, stop: Stop::default() }
    }

    fn imap(l: &str) -> String {
        let tag = l.split(' ').next().unwrap_or("").to_owned();
        let l = &l[tag.len()..];
        let head = "From: Ana <ana@exemplo.com>\r\nSubject: Festa\r\n\r\n";
        match l.trim() {
            s if s.starts_with("UID SEARCH") => format!("* SEARCH 5\r\n{tag} OK\r\n"),
            s if s.starts_with("UID FETCH") => format!("* 1 FETCH (UID 5 BODY[X] {{{}}}\r\n{head} BODY[TEXT] {{6}}\r\nVenha.)\r\n{tag} OK\r\n", head.len()),
            "LOGOUT" => String::new(),
            _ => format!("{tag} OK\r\n"),
        }
    }

    #[test]
    fn a_letter_comes_and_the_box_stays_as_it_was() {
        let at = folder("correio");
        let proof = proof(&at);
        let s = server((proof.0.clone(), proof.1.clone_key()), false, "* OK oi\r\n", imap);
        let l = mail(&at, Some(proof.0), s.port, 0).read(&Query { days: 3, most: 5, ..Query::default() }).expect("it is read");
        assert_eq!(l.iter().map(|e| (e.from.as_str(), e.subject.as_str(), e.text.as_str())).collect::<Vec<_>>(), [("Ana", "Festa", "Venha.")]);
        let told = s.told.join().expect("the server");
        assert!(told.contains("EXAMINE INBOX\n") && told.contains(PASS) && !["SELECT", "STORE", "EXPUNGE", "DELETE", "BODY["].iter().any(|w| told.contains(w)), "{told}");
        let _ = std::fs::remove_dir_all(at);
    }

    #[test]
    fn a_letter_goes_only_after_the_line_is_closed() {
        let at = folder("carta");
        let proof = proof(&at);
        let says = |l: &str| match l.split(' ').next().unwrap_or("") {
            "EHLO" => "250 AUTH PLAIN\r\n",
            "AUTH" => "235 ok\r\n",
            "MAIL" | "RCPT" | "." => "250 ok\r\n",
            "DATA" => "354 vai\r\n",
            _ => "",
        }.to_owned();
        let s = server((proof.0.clone(), proof.1.clone_key()), true, "", says);
        let data = post::order("ana@exemplo.com", "Ana", "Festa", "Chego às oito.", None);
        assert_eq!(mail(&at, Some(proof.0), 0, s.port).send(&data), "E-mail enviado para ana@exemplo.com.");
        let told = s.told.join().expect("the server");
        let (open, closed) = told.split_once("--\n").expect("two parts");
        assert_eq!(open, "EHLO [127.0.0.1]\nSTARTTLS\n");
        assert!(closed.contains("RCPT TO:<ana@exemplo.com>\n") && closed.contains("\n.\nQUIT\n") && !told.contains(PASS), "{told}");
        let _ = std::fs::remove_dir_all(at);
    }

    /// The certificate is not of anybody that the system knows: nothing of the person is said.
    #[test]
    fn a_server_that_does_not_prove_who_it_is_gets_nothing() {
        let at = folder("estranho");
        let proof = proof(&at);
        let s = server((proof.0.clone(), proof.1.clone_key()), false, "* OK oi\r\n", imap);
        let why = mail(&at, None, s.port, 0).read(&Query::default()).expect_err("it is refused").says();
        assert_eq!(why, "A conexão com o seu e-mail não era segura, então parei.");
        assert_eq!(s.told.join().expect("the server"), "");
        let s = server((proof.0, proof.1), true, "", |_| String::new());
        let says = mail(&at, None, 0, s.port).send(&post::order("ana@exemplo.com", "", "a", "b", None));
        assert_eq!((says.as_str(), s.told.join().expect("the server").as_str()), ("A conexão com o seu e-mail não era segura, então parei.", "EHLO [127.0.0.1]\nSTARTTLS\n--\n"));
        let _ = std::fs::remove_dir_all(at);
    }

    #[test]
    fn it_is_turned_on_only_when_the_password_is_right() {
        let at = folder("ligar");
        let proof = proof(&at);
        let on = ["ligar", "lia@exemplo.com", "localhost"];
        let typed = |_: &str| Ok(format!("{PASS}\n"));
        for good in [false, true] {
            let s = server((proof.0.clone(), proof.1.clone_key()), false, "* OK oi\r\n", move |l| if good || !l.contains("LOGIN") { imap(l) } else { format!("b1 NO {PASS}\r\n") });
            let mut m = mail(&at, Some(proof.0.clone()), s.port, 0);
            m.keys = Box::new(Made(RefCell::new(None)));
            std::fs::remove_file(at.join(FILE)).expect("it was there");
            assert_eq!(act(&on, &m, &|_| Err("não digitou".to_owned())), Err("não digitou".to_owned()));
            let told = act(&on, &m, &typed);
            assert_eq!((told.is_ok(), at.join(FILE).exists(), m.address().is_empty()), (good, good, !good), "{told:?}");
            assert!(!told.unwrap_or_else(|e| e).contains(PASS));
            assert!(s.told.join().expect("the server").contains("LOGIN"));
        }
        let m = mail(&at, None, 1, 1);
        assert!(act(&[], &m, &typed).is_ok_and(|s| s.starts_with("O e-mail está ligado: lia@exemplo.com.") && !s.contains(PASS)));
        assert!(act(&["desligar"], &m, &typed).is_ok() && m.address().is_empty());
        assert!(std::fs::read_to_string(at.join(FILE)).is_ok_and(|s| s.contains("Brief") && !s.contains("lia@")));
        assert_eq!(m.read(&Query::default()), Err(Fault::Told(OFF.to_owned())));
        assert!(act(&["ligar", "lia@hotmail.com"], &m, &typed).is_err_and(|e| e.starts_with("A Microsoft")) && act(&["ligar", "lia"], &m, &typed).is_err() && act(&["ligar", "lia@exemplo.com", "a b"], &m, &typed).is_err());
        let _ = std::fs::remove_dir_all(at);
    }
}
