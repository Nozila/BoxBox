//! A service of AI on the internet, asked by the curl of the system. The key and the question go in through its input, so they are
//! in no list of programs and in no file, and what the service writes when it refuses is understood and thrown away. There is no
//! going to another address: whoever answers is who was asked.
use crate::keys::Key;
use crate::web::Came;
use boxbox_agente::makers::{answer, pages, question, How, Maker, GEMINI};
use boxbox_agente::quota::{judge, read, Fail, Now};
use boxbox_agente::relief::{allowed, Ask, Got};
use boxbox_sistema::process::{run, End, Order};
use std::path::PathBuf;
use std::sync::atomic::AtomicBool;
use std::time::{Duration, Instant};

const BIGGEST: usize = 8 << 20;
/// How long a line of what curl reads may be, in every version of it.
const LINE: usize = 45_000;

pub struct Post {
    curl: PathBuf,
    /// "8.5" is (8, 5).
    version: (u32, u32),
}

/// Where to, with which key, for how long.
pub struct To<'a> {
    pub maker: &'a Maker,
    pub home: &'a str,
    pub key: Option<&'a Key>,
    pub model: &'a str,
    pub time: Duration,
}

fn version(told: &str) -> Option<(u32, u32)> {
    let mut n = told.strip_prefix("curl ")?.split(['.', ' ', '-']).map(|n| n.parse().ok());
    Some((n.next()??, n.next()??))
}

/// Between quotes, as curl reads it.
pub(crate) fn quoted(s: &str) -> String {
    format!("\"{}\"", s.replace('\\', "\\\\").replace('"', "\\\"").replace('\n', "\\n").replace('\r', "\\r").replace('\t', "\\t"))
}

/// The question in pieces that fit in a line.
fn pieces(body: &str) -> Vec<&str> {
    let (mut l, mut left) = (Vec::new(), body);
    while left.len() > LINE {
        let mut at = LINE;
        while !left.is_char_boundary(at) {
            at -= 1;
        }
        l.push(&left[..at]);
        left = &left[at..];
    }
    l.push(left);
    l
}

impl Post {
    /// None when the system does not have it.
    pub fn here() -> Option<Post> {
        let curl = crate::web::curl()?;
        let told = run(&Order { time: Duration::from_secs(10), ..Order::new(&curl).arg("-q").arg("--version") }, &AtomicBool::new(false)).ok()?;
        Some(Post { curl, version: version(&String::from_utf8_lossy(&told.out))? })
    }

    /// A picture fits in the question. Between these versions a line that is long ends the program.
    pub fn carries(&self) -> bool {
        !((7, 74)..(7, 82)).contains(&self.version)
    }

    /// The lines with what is asked. A text that begins with @ would be the name of a file, so there is none.
    pub(crate) fn body(&self, body: &str) -> Option<Vec<String>> {
        let body = &body.replace('@', "\\u0040");
        match self.version {
            // Each piece goes right after the one before.
            v if v >= (7, 82) => Some(pieces(body).into_iter().map(|p| format!("json = {}", quoted(p))).collect()),
            _ if !self.carries() && quoted(body).len() > 90_000 => None,
            _ => Some(vec![format!("data-binary = {}", quoted(body))]),
        }
    }

    /// What curl reads. None when this question does not fit in the one of this system.
    fn says(&self, to: &To, path: &str, body: &str) -> Option<String> {
        let mut l = vec![format!("url = {}", quoted(&format!("{}{path}", to.home)))];
        let mut header = |s: &str| l.push(format!("header = {}", quoted(s)));
        header("Content-Type: application/json");
        header("Accept: application/json");
        header("Expect:");
        if let Some(key) = to.key {
            header(&if to.maker.id == GEMINI { format!("x-goog-api-key: {}", key.tell()) } else { format!("Authorization: Bearer {}", key.tell()) });
        }
        if to.maker.id == GEMINI {
            header("Api-Revision: 2026-05-20");
        }
        if to.maker.id.starts_with("opencode") {
            header(&format!("x-opencode-session: boxbox-{}", std::process::id()));
        }
        l.extend(self.body(body)?);
        Some(l.join("\n") + "\n")
    }

    fn send(&self, to: &To, path: &str, body: &str, stop: &AtomicBool) -> Result<Came, Fail> {
        if !allowed(to.home) {
            return Err(Fail::new(-4));
        }
        let config = self.says(to, path, body).ok_or(Fail::new(-10))?;
        let (time, only) = (format!("{:.1}", to.time.as_secs_f64()), if to.home.to_ascii_lowercase().starts_with("https:") { "=https" } else { "=http" });
        let agent = concat!("BoxBox/", env!("CARGO_PKG_VERSION"));
        // The first one has to be this: nothing that is written in the settings of the person changes the others.
        let args = ["-q", "--silent", "--include", "--globoff", "--http1.1", "--proto", only, "--noproxy", "*", "--connect-timeout", "10", "--max-time", &time, "--user-agent", agent, "--config", "-"];
        let order = args.iter().fold(Order::new(&self.curl), |o, a| o.arg(*a));
        let order = Order { input: config.into_bytes(), time: to.time + Duration::from_secs(2), most: BIGGEST, ..order };
        let told = run(&order, stop).map_err(|_| Fail::new(0))?;
        match told.end {
            End::Itself(Some(0)) => Came::read(&told.out).ok_or(Fail::new(-2)),
            End::Itself(Some(28)) | End::Late => Err(Fail::new(-3)),
            End::Stopped => Err(Fail::new(-9)),
            End::Loud => Err(Fail::new(-2)),
            End::Itself(_) => Err(Fail::new(0)),
        }
    }

    /// One question to one model. What it does not know how to follow is asked once more without that.
    pub fn ask(&self, to: &To, q: &Ask, now: Now, stop: &AtomicBool) -> Result<Got, Fail> {
        let (start, mut how) = (Instant::now(), How::default());
        loop {
            let (path, body) = question(to.maker, to.model, q, how, &|p| crate::picture::base64(p));
            let left = to.time.saturating_sub(start.elapsed());
            if left.is_zero() {
                return Err(Fail::new(-3));
            }
            let came = self.send(&To { time: left, ..*to }, path, &body, stop)?;
            let text = String::from_utf8_lossy(&came.body);
            if (200..300).contains(&came.code) {
                let pages = if q.web { pages(&text) } else { Vec::new() };
                let (text, usage) = answer(to.maker, &text, now)?;
                let ms = u64::try_from(start.elapsed().as_millis()).unwrap_or(0);
                return Ok(Got { text, usage, told: read(to.maker.id, &came.head, now), ms, pages, ..Got::default() });
            }
            let e = judge(to.maker.id, i32::from(came.code), &text, &came.head, now);
            let less = if to.maker.id == GEMINI { How { bare: true, ..how } } else { How { plain: q.shape.is_some(), ..how } };
            if !matches!(e.code, 400 | 422) || less == how {
                return Err(e);
            }
            how = less;
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::makers::get;

    #[test]
    fn what_goes_to_curl_is_one_question_only() {
        let post = |version| Post { curl: PathBuf::new(), version };
        let key = Key::new("gsk_inventada\"\\").expect("a key");
        let to = To { maker: get("groq").expect("a maker"), home: "https://lua.example/v1/", key: Some(&key), model: "a", time: Duration::from_secs(1) };
        let said = post((8, 5)).says(&to, "chat/completions", "{\"a\":\"b\\n\"}").expect("it fits");
        assert!(said.contains("header = \"Authorization: Bearer gsk_inventada\\\"\\\\\"\n") && said.contains("url = \"https://lua.example/v1/chat/completions\"\n"), "{said}");
        assert!(said.ends_with("json = \"{\\\"a\\\":\\\"b\\\\n\\\"}\"\n"), "{said}");
        let long = format!("{{{}", "ã\"".repeat(40_000));
        let all = pieces(&long);
        assert!(all.len() > 2 && all.concat() == long && all.iter().all(|p| quoted(p).len() < 100_000));
        assert!(post((7, 81)).says(&to, "x", &long).is_none() && post((7, 81)).says(&to, "x", "{}").is_some_and(|s| s.contains("data-binary")));
        assert!(post((7, 68)).says(&to, "x", &long).is_some());
        assert_eq!((version("curl 8.5.0 (x86_64)"), version("curl 7.81.0"), version("wget 1")), (Some((8, 5)), Some((7, 81)), None));
    }

    #[test]
    fn it_only_goes_where_a_key_may_go() {
        let post = Post { curl: PathBuf::from("/nada"), version: (8, 5) };
        let to = To { maker: get("other").expect("a maker"), home: "http://lua.example/v1/", key: None, model: "a", time: Duration::from_secs(1) };
        assert_eq!(post.send(&to, "x", "{}", &AtomicBool::new(false)).err().map(|e| e.code), Some(-4));
    }
}
