//! The pages of a research: the class Web of src/Brain.cs. The system already has who speaks https and keeps the certificates up to
//! date, so its own curl brings each page, by its whole path and one hop at a time. Only addresses of the internet: what is of this
//! computer or of the network of the house is refused, and the address that was checked is the very one that is used.
use boxbox_agente::inquiry::Net;
use boxbox_guarda::address::Address;
use boxbox_sistema::process::{run, End, Order};
use std::net::{IpAddr, Ipv4Addr, Ipv6Addr, ToSocketAddrs};
use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::mpsc;
use std::time::{Duration, Instant};

/// How big a page may be, how long one hop and all of them may take, and how many hops there may be.
const BIGGEST: usize = 2 << 20;
const HOP: Duration = Duration::from_secs(12);
const ALL: Duration = Duration::from_secs(14);
const HOPS: usize = 6;

pub struct Web {
    curl: PathBuf,
}

/// The curl of the system, by its whole path.
pub(crate) fn curl() -> Option<PathBuf> {
    let curl = if cfg!(windows) {
        let root = std::env::var_os("SystemRoot").map_or_else(|| PathBuf::from(r"C:\Windows"), PathBuf::from);
        root.join("System32").join("curl.exe")
    } else {
        PathBuf::from("/usr/bin/curl")
    };
    (curl.is_absolute() && curl.is_file()).then_some(curl)
}

impl Web {
    /// None when this system does not have it: then what is asked of the internet is done in the browser alone.
    pub fn here() -> Option<Web> {
        curl().map(|curl| Web { curl })
    }

    /// The text at an address, or why there is none.
    pub fn page(&self, url: &str, stop: &AtomicBool) -> Result<String, String> {
        let mut at = Where::read(url).ok_or("Esse endereço não está certo.")?;
        for _ in 0..HOPS {
            let came = self.hop(&at, stop)?;
            match came.code {
                200..=299 => return came.text(),
                300..=399 => {
                    let next = came.header("location").and_then(|to| at.toward(to)).filter(|n| n.safe || !at.safe);
                    at = next.ok_or("Esse endereço leva a outro que eu não abro.")?;
                }
                n => return Err(format!("A página respondeu com erro {n}.")),
            }
        }
        Err("Esse endereço dá voltas demais.".to_owned())
    }

    fn hop(&self, at: &Where, stop: &AtomicBool) -> Result<Came, String> {
        const AWAY: &str = "Não consegui acessar a internet agora.";
        let port = if at.safe { 443 } else { 80 };
        let l: Vec<IpAddr> = (at.host.as_str(), port).to_socket_addrs().map_err(|_| AWAY)?.map(|a| a.ip()).collect();
        if l.is_empty() || !l.iter().copied().all(public) {
            return Err("Não consegui abrir esse endereço.".to_owned());
        }
        // Between this question and the next one the name could go somewhere else.
        let l: Vec<String> = l.iter().map(|ip| if ip.is_ipv6() { format!("[{ip}]") } else { ip.to_string() }).collect();
        let pin = format!("{}:{port}:{}", at.host, l.join(","));
        // The first one has to be this: nothing that is written in the settings of the person changes the others.
        let whole = at.whole();
        let args = ["-q", "--silent", "--include", "--globoff", "--http1.1", "--proto", "=http,https", "--noproxy", "*", "--max-time", "12", "--user-agent", "Mozilla/5.0", "--resolve", &pin, "--url", &whole];
        let mut order = args.iter().fold(Order::new(&self.curl), |o, a| o.arg(*a));
        (order.time, order.most) = (HOP + Duration::from_secs(1), BIGGEST);
        let told = run(&order, stop).map_err(|_| AWAY)?;
        match told.end {
            End::Itself(Some(0)) | End::Loud => Came::read(&told.out).ok_or_else(|| AWAY.to_owned()),
            _ => Err(AWAY.to_owned()),
        }
    }
}

impl Net for Web {
    fn pages(&self, urls: &[String], stop: &AtomicBool) -> Vec<Option<String>> {
        let (tell, news) = mpsc::channel();
        let mut got = vec![None; urls.len()];
        let over = std::sync::Arc::new(AtomicBool::new(false));
        for (i, url) in urls.iter().enumerate() {
            // Who is asking for a name cannot be interrupted, so it is left behind when the time is over.
            let (web, url, tell, over) = (Web { curl: self.curl.clone() }, url.clone(), tell.clone(), std::sync::Arc::clone(&over));
            let _ = std::thread::Builder::new().name("pagina".to_owned()).spawn(move || {
                let _ = tell.send((i, web.page(&url, &over).ok()));
            });
        }
        drop(tell);
        let until = Instant::now() + ALL;
        while Instant::now() < until && !stop.load(Ordering::Relaxed) {
            match news.recv_timeout(Duration::from_millis(100)) {
                Ok((i, page)) => got[i] = page,
                Err(mpsc::RecvTimeoutError::Timeout) => {}
                Err(mpsc::RecvTimeoutError::Disconnected) => break,
            }
        }
        over.store(true, Ordering::Relaxed);
        got
    }
}

/// An address of the internet, with nothing in it that is not the site and what is asked of it.
#[derive(Debug, Clone, PartialEq, Eq)]
struct Where {
    safe: bool,
    host: String,
    /// The path and the question, "/" at least.
    path: String,
}

impl Where {
    fn read(url: &str) -> Option<Where> {
        let url = url.trim();
        let (scheme, rest) = url.split_once("://").unwrap_or(("https", url));
        let safe = match scheme.to_ascii_lowercase().as_str() {
            "https" => true,
            "http" => false,
            _ => return None,
        };
        let a = Address::read(url)?;
        let who = &rest[..rest.find(['/', '?', '#']).unwrap_or(rest.len())];
        let port = who.rsplit_once(':').map(|(_, p)| p);
        let plain = !who.contains(['@', '[']) && port.is_none_or(|p| p == if safe { "443" } else { "80" });
        let named = a.host.bytes().all(|b| b.is_ascii_alphanumeric() || b"-._".contains(&b)) && !a.host.starts_with('-');
        if !plain || !named {
            return None;
        }
        // What is not a letter of an address goes the way that a browser sends it.
        let path: String = format!("{}{}", a.path, a.query).bytes().map(|b| if b.is_ascii_graphic() && !b"\"<>\\^`{|}".contains(&b) { char::from(b).to_string() } else { format!("%{b:02X}") }).collect();
        Some(Where { safe, host: a.host, path: if path.starts_with('/') { path } else { format!("/{path}") } })
    }

    fn whole(&self) -> String {
        format!("{}://{}{}", if self.safe { "https" } else { "http" }, self.host, self.path)
    }

    /// Where this sends to, that may be written from where it is.
    fn toward(&self, to: &str) -> Option<Where> {
        let (to, scheme) = (to.trim(), if self.safe { "https" } else { "http" });
        let bare = self.path.split('?').next().unwrap_or("/");
        let whole = match to {
            "" => return None,
            _ if to.split(['/', '?', '#']).next().is_some_and(|s| s.contains(':')) => to.to_owned(),
            _ if to.starts_with("//") => format!("{scheme}:{to}"),
            _ if to.starts_with('/') => format!("{scheme}://{}{to}", self.host),
            _ if to.starts_with(['?', '#']) => format!("{scheme}://{}{bare}{to}", self.host),
            _ => format!("{scheme}://{}{}{to}", self.host, &bare[..=bare.rfind('/').unwrap_or(0)]),
        };
        Where::read(&whole)
    }
}

/// What came, as it came.
pub(crate) struct Came {
    pub code: u16,
    pub head: Vec<(String, String)>,
    pub body: Vec<u8>,
}

impl Came {
    pub(crate) fn read(all: &[u8]) -> Option<Came> {
        let mut left = all;
        loop {
            let end = left.windows(4).position(|w| w == b"\r\n\r\n")?;
            let head = String::from_utf8_lossy(&left[..end]).into_owned();
            left = &left[end + 4..];
            let mut lines = head.split("\r\n");
            let code = lines.next()?.strip_prefix("HTTP/")?.split(' ').nth(1)?.parse().ok()?;
            // "Go on" comes before the answer.
            if (100..200).contains(&code) {
                continue;
            }
            let head = lines.filter_map(|l| l.split_once(':')).map(|(n, v)| (n.trim().to_ascii_lowercase(), v.trim().to_owned()));
            return Some(Came { code, head: head.collect(), body: left.to_vec() });
        }
    }

    fn header(&self, name: &str) -> Option<&str> {
        self.head.iter().find(|(n, _)| n == name).map(|(_, v)| v.as_str())
    }

    fn text(&self) -> Result<String, String> {
        let kind = self.header("content-type").unwrap_or("").to_ascii_lowercase();
        if !kind.is_empty() && !kind.starts_with("text/") && !["html", "json", "xml", "calendar"].iter().any(|k| kind.contains(k)) {
            return Err("Esse endereço não é uma página de texto.".to_owned());
        }
        let first = String::from_utf8_lossy(&self.body[..self.body.len().min(4096)]).to_ascii_lowercase();
        let set = charset(&kind).or_else(|| charset(&first)).unwrap_or_default();
        Ok(match set.as_str() {
            "iso-8859-1" | "latin1" | "windows-1252" | "cp1252" | "iso-8859-15" | "us-ascii" => self.body.iter().map(|b| western(*b)).collect(),
            _ => String::from_utf8_lossy(&self.body).into_owned(),
        })
    }
}

/// "text/html; charset=utf-8", or the same inside a page.
fn charset(said: &str) -> Option<String> {
    let after = said.split_once("charset=")?.1.trim_start_matches(['"', '\'']);
    let name: String = after.chars().take_while(|c| c.is_ascii_alphanumeric() || "-_".contains(*c)).collect();
    (!name.is_empty()).then_some(name)
}

/// A letter of the old western pages: the ones of Latin 1, and the marks that Windows put where it has nothing.
pub(crate) fn western(b: u8) -> char {
    const MARKS: [char; 32] = [
        '€', '\u{81}', '‚', 'ƒ', '„', '…', '†', '‡', 'ˆ', '‰', 'Š', '‹', 'Œ', '\u{8D}', 'Ž', '\u{8F}', '\u{90}', '‘', '’', '“', '”', '•', '–',
        '—', '˜', '™', 'š', '›', 'œ', '\u{9D}', 'ž', 'Ÿ',
    ];
    if (0x80..0xA0).contains(&b) { MARKS[usize::from(b - 0x80)] } else { char::from(b) }
}

/// Not of this computer nor of the network of the house.
fn public(ip: IpAddr) -> bool {
    match ip {
        IpAddr::V4(ip) => outside(ip),
        IpAddr::V6(ip) => inner(ip).map_or_else(|| far(ip), outside),
    }
}

fn outside(ip: Ipv4Addr) -> bool {
    let [a, b, c, _] = ip.octets();
    let shared = a == 100 && (64..128).contains(&b);
    let made = a == 198 && (18..20).contains(&b) || (a, b, c) == (192, 0, 0);
    !(a == 0 || a >= 224 || shared || made || ip.is_private() || ip.is_loopback() || ip.is_link_local())
}

fn far(ip: Ipv6Addr) -> bool {
    let first = ip.segments()[0];
    // Of the house, of the cable, of the old kind of the house, and of many at once.
    let near = first & 0xFE00 == 0xFC00 || first & 0xFFC0 == 0xFE80 || first & 0xFFC0 == 0xFEC0 || first & 0xFF00 == 0xFF00;
    !(near || ip.is_loopback() || ip.is_unspecified())
}

/// The old address that is inside a new one, written in the ways that lead to it.
fn inner(ip: Ipv6Addr) -> Option<Ipv4Addr> {
    let s = ip.segments();
    let at = |i: usize| Ipv4Addr::from((u32::from(s[i]) << 16) | u32::from(s[i + 1]));
    match s {
        [0, 0, 0, 0, 0, 0xFFFF, ..] | [0x64, 0xFF9B, 0, 0, 0, 0, ..] => Some(at(6)),
        [0x2002, ..] => Some(at(1)),
        _ => None,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_the_internet_is_read() {
        for ip in ["127.0.0.1", "10.1.2.3", "192.168.0.1", "172.20.0.1", "169.254.169.254", "100.64.0.1", "0.0.0.0", "224.0.0.1", "::1", "::", "fe80::1", "fd00::1", "ff02::1", "::ffff:192.168.0.1", "2002:7f00:1::", "64:ff9b::a00:1"] {
            assert!(!public(ip.parse().expect("an address")), "{ip}");
        }
        for ip in ["8.8.8.8", "172.32.0.1", "100.128.0.1", "2606:4700::1", "::ffff:8.8.8.8"] {
            assert!(public(ip.parse().expect("an address")), "{ip}");
        }
        if let Some(web) = Web::here() {
            let stop = AtomicBool::new(false);
            for u in ["http://127.0.0.1/", "http://localhost/", "https://127.1/"] {
                assert!(web.page(u, &stop).is_err(), "{u}");
            }
        }
    }

    #[test]
    fn an_address_has_only_the_site_and_what_is_asked() {
        let whole = |u: &str| Where::read(u).map(|w| w.whole());
        assert_eq!(whole("exemplo.com").as_deref(), Some("https://exemplo.com/"));
        assert_eq!(whole("HTTP://Exemplo.com:80?a=b c#d").as_deref(), Some("http://exemplo.com/?a=b%20c"));
        for u in ["file:///etc/passwd", "ftp://exemplo.com/", "https://ana:x@exemplo.com/", "https://exemplo.com:8080/", "http://exemplo.com:443/", "https://[::1]/", "https://-oexemplo.com/", ""] {
            assert_eq!(whole(u), None, "{u}");
        }
    }

    #[test]
    fn a_page_that_moved_is_followed() {
        let from = Where::read("https://exemplo.com/a/b?c=1").expect("an address");
        let to = |t: &str| from.toward(t).map(|w| w.whole());
        assert_eq!(to("/x").as_deref(), Some("https://exemplo.com/x"));
        assert_eq!(to("y?z=2").as_deref(), Some("https://exemplo.com/a/y?z=2"));
        assert_eq!(to("//outro.com/k").as_deref(), Some("https://outro.com/k"));
        assert_eq!(to("?d").as_deref(), Some("https://exemplo.com/a/b?d"));
        assert_eq!((to("javascript:x"), to("")), (None, None));
        // The one who asks sees that it is not safe any more, and does not go.
        assert!(from.toward("http://exemplo.com/").is_some_and(|w| !w.safe));
    }

    #[test]
    fn what_came_is_read_in_its_letters() {
        let came = |s: &[u8]| Came::read(s).map(|c| (c.code, c.text()));
        assert_eq!(came(b"HTTP/1.1 103 Early\r\nLink: a\r\n\r\nHTTP/1.1 200 OK\r\nContent-Type: text/html; charset=ISO-8859-1\r\n\r\nP\xE3o \x93bom\x94"), Some((200, Ok("Pão “bom”".to_owned()))));
        assert_eq!(came("HTTP/1.1 200 OK\r\n\r\nPão".as_bytes()), Some((200, Ok("Pão".to_owned()))));
        assert!(matches!(came(b"HTTP/1.1 200 OK\r\ncontent-type: application/pdf\r\n\r\n%PDF"), Some((200, Err(_)))));
        assert!(came(b"nada disso").is_none());
    }

    /// Needs the internet, so it is asked for by name.
    #[test]
    #[ignore = "usa a internet"]
    fn a_page_of_the_internet_comes() {
        let web = Web::here().expect("o curl do sistema");
        let pages = web.pages(&["https://example.com/".to_owned(), "https://localhost/".to_owned()], &AtomicBool::new(false));
        let page = pages[0].as_deref().expect("a página");
        assert!(boxbox_agente::page::title(page).contains("Example"), "{page}");
        assert_eq!(pages[1], None);
    }
}
