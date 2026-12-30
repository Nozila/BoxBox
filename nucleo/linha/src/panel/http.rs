//! The little of HTTP that the panel needs: one question in each connection, small, and everything that is odd is refused.
use std::io::{self, Read, Write};

const HEAD: usize = 16_384;
const BODY: usize = 65_536;

/// Nothing from outside enters the page, and no other page can put this one inside of it. The same of `Tell` in src/Board.cs.
const RULES: &str = "X-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\nCross-Origin-Opener-Policy: same-origin\r\nContent-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; connect-src 'self'; manifest-src 'self'; worker-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n";

#[derive(Debug, Default)]
pub struct Ask {
    pub method: String,
    pub path: String,
    pub query: String,
    pub body: String,
    head: Vec<(String, String)>,
}

impl Ask {
    pub fn head(&self, name: &str) -> Option<&str> {
        self.head.iter().rev().find(|(n, _)| n.eq_ignore_ascii_case(name)).map(|(_, v)| v.as_str())
    }

    /// None when it is not a question that this understands.
    pub fn hear(from: &mut impl Read) -> Option<Ask> {
        let (mut all, mut part) = (Vec::new(), [0u8; 4096]);
        let end = loop {
            if let Some(i) = all.windows(4).position(|w| w == b"\r\n\r\n") {
                break i;
            }
            if all.len() >= HEAD {
                return None;
            }
            let n = from.read(&mut part).ok().filter(|n| *n > 0)?;
            all.extend_from_slice(&part[..n]);
        };
        let mut a = Ask::read(&String::from_utf8_lossy(&all[..end]))?;
        let size = a.head("content-length").map_or(Some(0), |s| s.parse::<usize>().ok()).filter(|s| *s <= BODY)?;
        let mut body = all.split_off(end + 4);
        while body.len() < size {
            let n = from.read(&mut part).ok().filter(|n| *n > 0)?;
            body.extend_from_slice(&part[..n]);
        }
        body.truncate(size);
        a.body = String::from_utf8_lossy(&body).into_owned();
        Some(a)
    }

    fn read(head: &str) -> Option<Ask> {
        let mut lines = head.split("\r\n");
        let first: Vec<&str> = lines.next()?.split(' ').collect();
        let [method, to, version] = first[..] else { return None };
        if !version.starts_with("HTTP/1.") {
            return None;
        }
        let (path, query) = to.split_once('?').unwrap_or((to, ""));
        let mut a = Ask { method: method.to_owned(), path: path.to_owned(), query: query.to_owned(), ..Ask::default() };
        for l in lines {
            let (name, value) = l.split_once(':').filter(|(n, _)| !n.is_empty())?;
            // Two answers for the same thing are for whoever wants two readers to understand different things.
            if matches!(name.to_ascii_lowercase().as_str(), "host" | "content-length") && a.head(name).is_some() {
                return None;
            }
            a.head.push((name.to_owned(), value.trim().to_owned()));
        }
        a.head("transfer-encoding").is_none().then_some(a)
    }
}

pub struct Reply {
    pub code: u16,
    kind: &'static str,
    body: Vec<u8>,
    /// Lines of the head, each one with its end.
    more: String,
}

impl Reply {
    pub fn blank(code: u16) -> Reply {
        Reply { code, kind: "text/plain", body: Vec::new(), more: "Cache-Control: no-store\r\n".to_owned() }
    }

    pub fn json(code: u16, text: impl Into<String>) -> Reply {
        Reply { kind: "application/json; charset=utf-8", body: text.into().into_bytes(), ..Reply::blank(code) }
    }

    /// A part of the page: the browser may keep it, and asks if it is still that one.
    pub fn file(kind: &'static str, body: impl Into<Vec<u8>>) -> Reply {
        Reply { code: 200, kind, body: body.into(), more: "Cache-Control: no-cache\r\n".to_owned() }
    }

    pub fn with(mut self, line: &str) -> Reply {
        self.more.push_str(line);
        self.more.push_str("\r\n");
        self
    }

    pub fn tell(&self, to: &mut impl Write) -> io::Result<()> {
        let word = match self.code {
            200 => "OK",
            400 => "Bad Request",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            421 => "Misdirected Request",
            429 => "Too Many Requests",
            _ => "Internal Server Error",
        };
        let head = format!("HTTP/1.1 {} {word}\r\nContent-Type: {}\r\nContent-Length: {}\r\nConnection: close\r\n{RULES}{}\r\n", self.code, self.kind, self.body.len(), self.more);
        to.write_all(head.as_bytes())?;
        to.write_all(&self.body)?;
        to.flush()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn hear(s: &str) -> Option<Ask> {
        Ask::hear(&mut s.as_bytes())
    }

    #[test]
    fn a_question_is_understood_or_refused() {
        let a = hear("POST /api/pair?t=1 HTTP/1.1\r\nHost: localhost:8747\r\nX-Box: 1\r\nContent-Length: 4\r\n\r\n{}é e o resto").expect("it is fine");
        assert_eq!((a.method.as_str(), a.path.as_str(), a.query.as_str(), a.body.as_str()), ("POST", "/api/pair", "t=1", "{}é"));
        assert_eq!((a.head("x-box"), a.head("HOST"), a.head("cookie")), (Some("1"), Some("localhost:8747"), None));
        for odd in [
            "",
            "GET / HTTP/1.1\r\n",
            "GET /\r\n\r\n",
            "GET / HTTP/2\r\n\r\n",
            "GET / HTTP/1.1\r\nsem dois pontos\r\n\r\n",
            "GET / HTTP/1.1\r\nHost: a\r\nhost: b\r\n\r\n",
            "POST / HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n0\r\n\r\n",
            "POST / HTTP/1.1\r\nContent-Length: 70000\r\n\r\n",
            "POST / HTTP/1.1\r\nContent-Length: -1\r\n\r\n",
            "POST / HTTP/1.1\r\nContent-Length: 9\r\n\r\ncurto",
        ] {
            assert!(hear(odd).is_none(), "{odd:?}");
        }
        assert!(hear(&format!("GET / HTTP/1.1\r\nX: {}\r\n\r\n", "a".repeat(30_000))).is_none());
    }
}
