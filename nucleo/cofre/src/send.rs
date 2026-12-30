//! A request to a service, with the key put in its place here. Who asks says what it wants and gets the answer; the key, where it goes and
//! for which server are of the account.
use crate::chest::Account;
use crate::fault::{Fault, Result};
use crate::fields::Secret;
use crate::place::Address;
use zeroize::Zeroizing;

const BODY: usize = 32 << 20;
/// A shorter one would be found by chance in any answer.
pub const KEY_LEAST: usize = 8;

#[derive(Clone, Debug, Default)]
pub struct Ask {
    pub method: String,
    pub url: String,
    pub head: Vec<(String, String)>,
    pub body: Vec<u8>,
}

/// Ready to go, with the key inside. It is only opened by who sends it.
#[derive(Debug)]
pub struct Ready {
    pub to: Address,
    pub alias: String,
    pub(crate) head: Secret,
    pub(crate) body: Vec<u8>,
    pub(crate) key: Secret,
    pub(crate) bare: bool,
}

/// What this side writes, and what only makes sense between two neighbours.
fn ours(name: &str) -> bool {
    matches!(name, "host" | "connection" | "content-length" | "transfer-encoding" | "te" | "trailer" | "upgrade" | "expect" | "keep-alive" | "accept-encoding" | "authorization" | "forwarded" | "x-forwarded-host") || name.starts_with("proxy-")
}

pub(crate) fn token(s: &str) -> bool {
    !s.is_empty() && s.bytes().all(|c| c.is_ascii_alphanumeric() || b"!#$%&'*+-.^_`|~".contains(&c))
}

pub fn ready(account: &Account, key: Secret, ask: Ask) -> Result<Ready> {
    let to = Address::read(&ask.url).ok_or(Fault::BadAddress)?;
    if !to.straight() {
        return Err(Fault::BadAddress);
    }
    if !account.sites.iter().any(|s| s.fits(&to)) {
        return Err(Fault::NewPlace);
    }
    if !matches!(ask.method.as_str(), "GET" | "POST" | "PUT" | "PATCH" | "DELETE" | "HEAD") {
        return Err(Fault::BadRequest);
    }
    if ask.body.len() > BODY {
        return Err(Fault::TooBig);
    }
    if !account.slot.fine() || key.bytes().len() < KEY_LEAST || !key.bytes().iter().all(|c| (0x21..0x7f).contains(c)) {
        return Err(Fault::BadRequest);
    }
    let mut head = Zeroizing::new(Vec::with_capacity(4096 + key.bytes().len() + ask.head.iter().map(|(n, v)| n.len() + v.len() + 4).sum::<usize>() + to.path.len()));
    let mut line = |parts: &[&[u8]]| {
        parts.iter().for_each(|p| head.extend_from_slice(p));
        head.extend_from_slice(b"\r\n");
    };
    line(&[ask.method.as_bytes(), b" ", to.path.as_bytes(), b" HTTP/1.1"]);
    line(&[b"Host: ", to.who().as_bytes()]);
    for (name, value) in &ask.head {
        let low = name.to_ascii_lowercase();
        if !token(name) || !value.bytes().all(|c| c == b'\t' || (0x20..0x7f).contains(&c)) {
            return Err(Fault::BadRequest);
        }
        if !ours(&low) && low != account.slot.header {
            line(&[name.as_bytes(), b": ", value.as_bytes()]);
        }
    }
    line(&[account.slot.header.as_bytes(), b": ", account.slot.before.as_bytes(), key.bytes()]);
    line(&[b"Accept-Encoding: identity"]);
    line(&[b"Connection: close"]);
    if !ask.body.is_empty() || matches!(ask.method.as_str(), "POST" | "PUT" | "PATCH") {
        line(&[b"Content-Length: ", ask.body.len().to_string().as_bytes()]);
    }
    line(&[]);
    Ok(Ready { to, alias: account.alias.clone(), head: Secret::from(&head[..]), body: ask.body, key, bare: ask.method == "HEAD" })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::place::Site;

    fn account() -> Account {
        let mut a = Account::new("Horta", 1).expect("an account");
        a.sites.extend(Site::new("https://api.example.com/v1", true));
        a
    }
    fn ask(method: &str, url: &str) -> Ask {
        Ask { method: method.to_owned(), url: url.to_owned(), head: vec![("Accept".to_owned(), "*/*".to_owned())], body: Vec::new() }
    }
    fn key() -> Secret {
        Secret::from("sk-PLANTADA-123")
    }

    #[test]
    fn the_key_goes_only_to_its_server_and_in_its_place() {
        let mut a = ask("POST", "https://api.example.com/v1/chat");
        for (n, v) in [("Host", "outro.com"), ("AUTHORIZATION", "Bearer falsa"), ("Transfer-Encoding", "chunked"), ("Proxy-Authorization", "x"), ("Accept-Encoding", "gzip"), ("X-Meu", "ok")] {
            a.head.push((n.to_owned(), v.to_owned()));
        }
        a.body = b"oi".to_vec();
        let r = ready(&account(), key(), a).expect("it is fine");
        assert_eq!(
            r.head.text(),
            Some("POST /v1/chat HTTP/1.1\r\nHost: api.example.com\r\nAccept: */*\r\nX-Meu: ok\r\nauthorization: Bearer sk-PLANTADA-123\r\nAccept-Encoding: identity\r\nConnection: close\r\nContent-Length: 2\r\n\r\n")
        );
        assert!(!format!("{r:?}").contains("PLANTADA"));
    }

    #[test]
    fn everything_else_is_refused_before_anything_is_sent() {
        for (method, url, why) in [
            ("GET", "https://api.example.com.outro.com/v1/a", Fault::NewPlace),
            ("GET", "https://example.com/v1/a", Fault::NewPlace),
            ("GET", "https://api.example.com/v2/a", Fault::NewPlace),
            ("GET", "https://api.example.com:8443/v1/a", Fault::NewPlace),
            ("GET", "http://api.example.com/v1/a", Fault::BadAddress),
            ("GET", "https://api.example.com@outro.com/v1/a", Fault::BadAddress),
            ("GET", "https://api.example.com/v1/../v2", Fault::BadAddress),
            ("GET", "https://api.example.com/v1/a\r\nX: y", Fault::BadAddress),
            ("CONNECT", "https://api.example.com/v1/a", Fault::BadRequest),
            ("TRACE", "https://api.example.com/v1/a", Fault::BadRequest),
            ("GET / HTTP/1.1\r\nX:", "https://api.example.com/v1/a", Fault::BadRequest),
        ] {
            assert_eq!(ready(&account(), key(), ask(method, url)).map(|_| ()), Err(why), "{method} {url}");
        }
        for (n, v) in [("X", "a\r\nHost: outro.com"), ("X\r\nY", "a"), ("", "a"), ("X", "a\n"), ("X Y", "a"), ("X", "é")] {
            let mut a = ask("GET", "https://api.example.com/v1/a");
            a.head.push((n.to_owned(), v.to_owned()));
            assert_eq!(ready(&account(), key(), a).map(|_| ()), Err(Fault::BadRequest), "{n:?} {v:?}");
        }
        assert_eq!(ready(&account(), Secret::from("sk-1\r\nX: y"), ask("GET", "https://api.example.com/v1/a")).map(|_| ()), Err(Fault::BadRequest));
    }
}
