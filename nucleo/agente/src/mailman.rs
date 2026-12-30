//! The talk with the servers of e-mail, over a line that somebody else opened and closed to others. Reading asks for the box in the mode
//! that cannot change anything (`EXAMINE`, `BODY.PEEK`), so no letter is marked as seen, moved or erased. `Letters` and `Outbox` of the
//! C#. The password goes to the server, and never into an error.
use crate::album::base64;
use crate::clock::Moment;
use crate::diary::said;
use crate::json::Json;
use crate::lang::t;
use crate::post::{addressed, letter, Fault, Letter, Query, FAR};
use crate::rx::{group, rx};
use crate::tr;
use boxbox_guarda::text::plain;
use std::io::{ErrorKind, Read, Write};

/// Longer than this is not a line, and bigger is not the beginning of a letter.
const LINE: usize = 200_000;
const PIECE: usize = 4_000_000;
const MONTHS: [&str; 12] = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
const WEEK: [&str; 7] = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

/// Who the person is for the server.
pub struct Who<'a> {
    pub address: &'a str,
    pub key: &'a str,
}

fn away(_: std::io::Error) -> Fault {
    Fault::Away(t(FAR))
}

/// Byte by byte, so that nothing of what comes next is taken: after one of these lines the talk may become a closed one.
fn line(s: &mut impl Read) -> std::io::Result<Vec<u8>> {
    let (mut l, mut b) = (Vec::new(), [0]);
    loop {
        s.read_exact(&mut b)?;
        match b[0] {
            b'\n' => {
                l.truncate(l.len() - usize::from(l.last() == Some(&b'\r')));
                return Ok(l);
            }
            _ if l.len() >= LINE => return Err(ErrorKind::InvalidData.into()),
            c => l.push(c),
        }
    }
}

// ---- reading

/// One line of the server, with the pieces that it sent whole.
#[derive(Default)]
struct Row {
    text: String,
    parts: Vec<Vec<u8>>,
}

struct Talk<'a, S> {
    s: &'a mut S,
    n: usize,
}

impl<S: Read + Write> Talk<'_, S> {
    fn next(&mut self) -> std::io::Result<Row> {
        let mut r = Row::default();
        loop {
            let l = line(self.s)?;
            let l = String::from_utf8_lossy(&l).into_owned();
            r.text += &l;
            let Some(m) = rx!(r"\{(\d+)\}$").caps(&l) else { return Ok(r) };
            let size = group(&m, 1).parse::<usize>().ok().filter(|n| *n <= PIECE).ok_or(ErrorKind::InvalidData)?;
            let mut b = vec![0; size];
            self.s.read_exact(&mut b)?;
            r.parts.push(b);
        }
    }

    /// Sends one order and gives back what came before the final word. None when the server refused.
    fn order(&mut self, what: &str) -> Result<Option<Vec<Row>>, Fault> {
        self.n += 1;
        let tag = format!("b{} ", self.n);
        let mut go = || {
            self.s.write_all(format!("{tag}{what}\r\n").as_bytes())?;
            self.s.flush()?;
            let mut l = Vec::new();
            loop {
                let r = self.next()?;
                match r.text.strip_prefix(&tag) {
                    Some(end) => return Ok(end.get(..2).is_some_and(|w| w.eq_ignore_ascii_case("ok")).then_some(l)),
                    // Many small lines are also too much.
                    None if l.len() > 100_000 => return Err(ErrorKind::InvalidData.into()),
                    None => l.push(r),
                }
            }
        };
        go().map_err(away)
    }
}

/// As a word of the server: what could end it, or begin another order, does not go.
fn quote(s: &str) -> String {
    let s: String = s.chars().filter(|c| !c.is_control()).collect();
    format!("\"{}\"", s.replace('\\', "\\\\").replace('"', "\\\""))
}

/// `zone`: seconds from the hour of the world to the one of here.
pub fn read(s: &mut (impl Read + Write), who: &Who, what: &Query, now: Moment, zone: i64) -> Result<Vec<Letter>, Fault> {
    let mut talk = Talk { s, n: 0 };
    let l = letters(&mut talk, who, what, now, zone);
    // It is over either way, and nobody waits for the goodbye.
    let _ = talk.s.write_all(b"b0 LOGOUT\r\n").and_then(|()| talk.s.flush());
    l
}

/// Only comes in, to know whether the password is right.
pub fn enters(s: &mut (impl Read + Write), who: &Who) -> Result<(), Fault> {
    let mut talk = Talk { s, n: 0 };
    let r = opened(&mut talk, who);
    let _ = talk.s.write_all(b"b0 LOGOUT\r\n").and_then(|()| talk.s.flush());
    r
}

fn opened<S: Read + Write>(talk: &mut Talk<S>, who: &Who) -> Result<(), Fault> {
    let told = |s: &str| Fault::Told(t(s));
    talk.next().map_err(away)?;
    talk.order(&format!("LOGIN {} {}", quote(who.address), quote(who.key)))?.ok_or_else(|| told("O e-mail não aceitou a senha. No Gmail, no Yahoo e no iCloud precisa ser uma senha de app."))?;
    talk.order("EXAMINE INBOX")?.ok_or_else(|| told("Não consegui abrir a caixa de entrada."))?;
    Ok(())
}

fn letters<S: Read + Write>(talk: &mut Talk<S>, who: &Who, what: &Query, now: Moment, zone: i64) -> Result<Vec<Letter>, Fault> {
    opened(talk, who)?;
    let (y, m, d) = now.plus(-what.days * 86_400).date();
    let about = what.about.as_deref().map(|a| plain(a).trim().to_owned()).filter(|a| !a.is_empty()).map(|a| quote(&a));
    let about = about.map_or(String::new(), |a| format!(" OR FROM {a} SUBJECT {a}"));
    let month = MONTHS[usize::try_from(m - 1).unwrap_or(0) % 12];
    let found = talk.order(&format!("UID SEARCH{} SINCE {d}-{month}-{y}{about}", if what.fresh { " UNSEEN" } else { "" }))?.ok_or_else(|| Fault::Told(t("O servidor não quis procurar.")))?;
    let mut ids: Vec<u64> = found.iter().filter(|r| rx!(r"(?i)^\* SEARCH\b").hit(&r.text)).flat_map(|r| r.text.split_whitespace().filter_map(|w| w.parse().ok()).collect::<Vec<_>>()).filter(|id| *id > what.after).collect();
    ids.sort_unstable();
    ids.dedup();
    let ids = &ids[ids.len().saturating_sub(what.most)..];
    if ids.is_empty() {
        return Ok(Vec::new());
    }
    let list = ids.iter().map(u64::to_string).collect::<Vec<_>>().join(",");
    let got = talk.order(&format!("UID FETCH {list} (UID BODY.PEEK[HEADER.FIELDS (FROM REPLY-TO MESSAGE-ID SUBJECT DATE CONTENT-TYPE CONTENT-TRANSFER-ENCODING)] BODY.PEEK[TEXT]<0.24000>)"))?.unwrap_or_default();
    let mut l: Vec<Letter> = got
        .iter()
        .filter_map(|r| {
            let uid = group(&rx!(r"\bUID (\d+)").caps(&r.text)?, 1).parse().ok().filter(|u| ids.contains(u))?;
            Some(Letter { uid, ..letter(r.parts.first()?, r.parts.get(1).map_or(&[][..], Vec::as_slice), zone) })
        })
        .collect();
    l.sort_by_key(|e| std::cmp::Reverse((e.when, e.uid)));
    Ok(l)
}

// ---- sending

/// How a letter ended.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Sent {
    Gone,
    /// The server was never reached, or the line fell before the letter was given.
    Never,
    /// The line fell after all of it was given: it may have gone.
    Maybe,
    /// The server did not take the password.
    Barred,
    /// The server did not take this letter.
    Refused,
    /// The line could not be closed to others.
    Open,
    Odd,
}

impl Sent {
    pub fn says(self, who: &str) -> String {
        match self {
            Sent::Gone => tr!("E-mail enviado para {}.", who),
            Sent::Never => t("Não consegui falar com o servidor que envia os seus e-mails. Nada foi mandado."),
            Sent::Maybe => t("A ligação caiu no meio. Não sei se o e-mail saiu: confira em Enviados antes de mandar de novo."),
            Sent::Barred => t("O e-mail recusou a entrada, e nada foi mandado. Use uma senha de app, não a sua senha."),
            Sent::Refused => t("O servidor recusou este e-mail, e nada foi mandado. Confira o endereço."),
            Sent::Open => t("A conexão com o seu e-mail não era segura, então parei."),
            Sent::Odd => t("Esse endereço de e-mail não parece certo."),
        }
    }
}

/// The number of an answer of the server, and all of its lines.
fn answer(s: &mut impl Read) -> std::io::Result<(u16, Vec<String>)> {
    let mut l = Vec::new();
    loop {
        let one = String::from_utf8_lossy(&line(s)?).into_owned();
        let code = one.get(..3).and_then(|c| c.parse().ok()).ok_or(ErrorKind::InvalidData)?;
        let more = one.as_bytes().get(3) == Some(&b'-');
        l.push(one.get(4..).unwrap_or("").to_owned());
        if !more {
            return Ok((code, l));
        }
        if l.len() > 1000 {
            return Err(ErrorKind::InvalidData.into());
        }
    }
}

fn says(s: &mut (impl Read + Write), what: &str) -> std::io::Result<(u16, Vec<String>)> {
    s.write_all(format!("{what}\r\n").as_bytes())?;
    s.flush()?;
    answer(s)
}

/// The beginning, on the open line: nothing of the person goes in it. Ok when the server is ready for the line to be closed.
pub fn greets(s: &mut (impl Read + Write)) -> Result<(), Sent> {
    let good = |r: std::io::Result<(u16, Vec<String>)>| r.map_err(|_| Sent::Never);
    let (code, _) = good(answer(s))?;
    let (hello, l) = good(says(s, "EHLO [127.0.0.1]"))?;
    if code != 220 || hello != 250 {
        return Err(Sent::Never);
    }
    if !l.iter().any(|x| x.trim().eq_ignore_ascii_case("starttls")) {
        return Err(Sent::Open);
    }
    if good(says(s, "STARTTLS"))?.0 == 220 { Ok(()) } else { Err(Sent::Open) }
}

/// The whole letter as it goes, in letters that every server takes.
pub fn written(from: &str, data: &Json, name: &str, now: Moment, zone: i64) -> String {
    let coded = |s: &str| {
        // Each piece has at most 75 letters, and none is cut in the middle of a character.
        let (mut l, mut one) = (Vec::new(), String::new());
        for c in s.chars() {
            if one.len() + c.len_utf8() > 42 {
                l.push(std::mem::take(&mut one));
            }
            one.push(c);
        }
        l.push(one);
        l.iter().map(|p| format!("=?utf-8?B?{}?=", base64(p.as_bytes()))).collect::<Vec<_>>().join("\r\n ")
    };
    let answers = said(data, "resposta");
    let answers = if rx!(r"^<[^<>\s]{3,240}>$").hit(answers) && answers.is_ascii() { format!("In-Reply-To: {answers}\r\nReferences: {answers}\r\n") } else { String::new() };
    let (y, m, d) = now.date();
    let at = |n: i64, l: &[&'static str]| l[usize::try_from(n).unwrap_or(0) % l.len()];
    let (off, s) = (zone.abs() / 60, now.seconds_of_day());
    let date = format!("{}, {d} {} {y:04} {:02}:{:02}:{:02} {}{:02}{:02}", at(now.weekday(), &WEEK), at(m - 1, &MONTHS), s / 3600, s % 3600 / 60, s % 60, if zone < 0 { '-' } else { '+' }, off / 60, off % 60);
    let text = said(data, "texto").replace("\r\n", "\n").replace('\n', "\r\n");
    let text = base64(text.as_bytes());
    let text = text.as_bytes().chunks(76).map(|l| String::from_utf8_lossy(l).into_owned()).collect::<Vec<_>>().join("\r\n");
    let home = from.rsplit('@').next().unwrap_or("localhost");
    format!("From: {from}\r\nTo: {}\r\nSubject: {}\r\nDate: {date}\r\nMessage-ID: <{name}@{home}>\r\n{answers}MIME-Version: 1.0\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n{text}\r\n", said(data, "para"), coded(said(data, "assunto")))
}

/// Gives one letter to the server, on a line that is already closed to others. `name`: what this letter is called, never the same.
pub fn send(s: &mut (impl Read + Write), who: &Who, data: &Json, name: &str, now: Moment, zone: i64) -> Sent {
    let to = said(data, "para");
    if !addressed(to) || !addressed(who.address) || !to.is_ascii() || !who.address.is_ascii() {
        return Sent::Odd;
    }
    let mut given = false;
    match gives(s, who, data, name, (now, zone), &mut given) {
        Ok(sent) => sent,
        Err(_) if given => Sent::Maybe,
        Err(_) => Sent::Never,
    }
}

fn gives(s: &mut (impl Read + Write), who: &Who, data: &Json, name: &str, (now, zone): (Moment, i64), given: &mut bool) -> std::io::Result<Sent> {
    let (hello, l) = says(s, "EHLO [127.0.0.1]")?;
    if hello != 250 {
        return Ok(Sent::Never);
    }
    let ways = l.iter().find_map(|x| x.trim().to_ascii_uppercase().strip_prefix("AUTH ").map(str::to_owned)).unwrap_or_default();
    let code = if ways.split(' ').any(|w| w == "PLAIN") || ways.is_empty() {
        says(s, &format!("AUTH PLAIN {}", base64(format!("\0{}\0{}", who.address, who.key).as_bytes())))?.0
    } else {
        let mut code = says(s, "AUTH LOGIN")?.0;
        for word in [who.address, who.key] {
            if code == 334 {
                code = says(s, &base64(word.as_bytes()))?.0;
            }
        }
        code
    };
    if code != 235 {
        return Ok(if code == 421 { Sent::Never } else { Sent::Barred });
    }
    let first = says(s, &format!("MAIL FROM:<{}>", who.address))?.0;
    let then = if first == 250 { says(s, &format!("RCPT TO:<{}>", said(data, "para")))?.0 } else { first };
    let ready = if matches!(then, 250 | 251) { says(s, "DATA")?.0 } else { then };
    if ready != 354 {
        let _ = says(s, "QUIT");
        return Ok(Sent::Refused);
    }
    s.write_all(written(who.address, data, name, now, zone).as_bytes())?;
    // From the dot on, the server may have it.
    *given = true;
    let (code, _) = says(s, ".")?;
    let _ = s.write_all(b"QUIT\r\n").and_then(|()| s.flush());
    Ok(if code / 100 == 2 { Sent::Gone } else { Sent::Refused })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::post::order;

    /// What the server says, and what it was told.
    struct Made {
        says: std::io::Cursor<Vec<u8>>,
        told: Vec<u8>,
    }

    impl Read for Made {
        fn read(&mut self, b: &mut [u8]) -> std::io::Result<usize> {
            self.says.read(b)
        }
    }

    impl Write for Made {
        fn write(&mut self, b: &[u8]) -> std::io::Result<usize> {
            self.told.extend(b);
            Ok(b.len())
        }
        fn flush(&mut self) -> std::io::Result<()> {
            Ok(())
        }
    }

    fn server(says: &str) -> Made {
        Made { says: std::io::Cursor::new(says.as_bytes().to_vec()), told: Vec::new() }
    }

    fn told(m: &Made) -> String {
        String::from_utf8_lossy(&m.told).into_owned()
    }

    const ME: Who = Who { address: "lia@exemplo.com", key: "se\"nha" };

    fn now() -> Moment {
        Moment::new(2026, 12, 30, 9, 5).expect("a day")
    }

    #[test]
    fn the_box_is_only_looked_at() {
        let head = "From: Ana <ana@exemplo.com>\r\nSubject: Festa\r\nDate: Wed, 30 Dec 2026 08:00:00 -0300\r\n\r\n";
        let text = "Venha\r\nb4 OK nada\r\n";
        let mut s = server(&format!("* OK oi\r\nb1 OK\r\n* 3 EXISTS\r\nb2 OK [READ-ONLY]\r\n* SEARCH 4 9 7\r\nb3 OK\r\n* 1 FETCH (UID 9 BODY[HEADER.FIELDS (FROM)] {{{}}}\r\n{head} BODY[TEXT]<0> {{{}}}\r\n{text})\r\n* 2 FETCH (UID 99 BODY[TEXT] {{2}}\r\nxx)\r\nb4 OK\r\n", head.len(), text.len()));
        let what = Query { about: Some("Ána\"\r\nb9 DELETE".to_owned()), fresh: true, days: 1, most: 2, after: 4 };
        let l = read(&mut s, &ME, &what, now(), -10800).expect("it is read");
        assert_eq!(l.iter().map(|e| (e.uid, e.from.as_str(), e.text.as_str())).collect::<Vec<_>>(), [(9, "Ana", "Venha\nb4 OK nada")]);
        let all = told(&s);
        assert!(all.starts_with("b1 LOGIN \"lia@exemplo.com\" \"se\\\"nha\"\r\nb2 EXAMINE INBOX\r\nb3 UID SEARCH UNSEEN SINCE 29-Dec-2026 OR FROM \"ana\\\"b9 delete\" SUBJECT "), "{all}");
        assert!(all.contains("b4 UID FETCH 7,9 (UID BODY.PEEK[") && all.ends_with("b0 LOGOUT\r\n") && !all.contains("SELECT") && !all.contains("STORE") && !all.contains(" BODY["), "{all}");
    }

    #[test]
    fn what_goes_wrong_is_told_without_the_password() {
        for (says, away, has) in [("* OK\r\nb1 NO se\"nha errada\r\n", false, "senha de app"), ("* OK\r\n", true, "servidor"), ("* OK\r\nb1 OK\r\nb2 NO\r\n", false, "caixa de entrada"), ("* OK\r\nb1 OK\r\nb2 OK {99999999}\r\n", true, "servidor")] {
            let why = read(&mut server(says), &ME, &Query::default(), now(), 0).expect_err("it did not work");
            assert_eq!(matches!(why, Fault::Away(_)), away, "{says}");
            let why = why.says();
            assert!(why.contains(has) && !why.contains("se\"nha"), "{why}");
        }
    }

    #[test]
    fn a_letter_leaves_once_and_whole() {
        let data = order("ana@exemplo.com", "Ana", "Reunião", "Olá\n.\nAté", Some("<1@exemplo.com>"));
        let mut s = server("250-oi\r\n250 AUTH LOGIN PLAIN\r\n235 ok\r\n250 ok\r\n250 ok\r\n354 vai\r\n250 foi\r\n");
        assert_eq!(send(&mut s, &ME, &data, "abc", now(), -10800), Sent::Gone);
        let all = told(&s);
        assert_eq!(all, format!("EHLO [127.0.0.1]\r\nAUTH PLAIN {}\r\nMAIL FROM:<lia@exemplo.com>\r\nRCPT TO:<ana@exemplo.com>\r\nDATA\r\nFrom: lia@exemplo.com\r\nTo: ana@exemplo.com\r\nSubject: =?utf-8?B?{}?=\r\nDate: Wed, 30 Dec 2026 09:05:00 -0300\r\nMessage-ID: <abc@exemplo.com>\r\nIn-Reply-To: <1@exemplo.com>\r\nReferences: <1@exemplo.com>\r\nMIME-Version: 1.0\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n{}\r\n.\r\nQUIT\r\n", base64(b"\0lia@exemplo.com\0se\"nha"), base64("Reunião".as_bytes()), base64("Olá\r\n.\r\nAté".as_bytes())));
    }

    #[test]
    fn what_is_not_sure_is_said_so() {
        let data = order("ana@exemplo.com", "", "Oi", "Oi", None);
        let begins = "250 AUTH LOGIN\r\n334 a\r\n334 b\r\n235 ok\r\n250 ok\r\n";
        for (says, sent) in [
            (format!("{begins}250 ok\r\n354 vai\r\n"), Sent::Maybe),
            (format!("{begins}250 ok\r\n354 vai\r\n554 não\r\n"), Sent::Refused),
            (format!("{begins}250 ok\r\n"), Sent::Never),
            (format!("{begins}550 não\r\n221 tchau\r\n"), Sent::Refused),
            ("250 AUTH PLAIN\r\n535 5.7.8 se\"nha\r\n".to_owned(), Sent::Barred),
            (String::new(), Sent::Never),
        ] {
            assert_eq!(send(&mut server(&says), &ME, &data, "a", now(), 0), sent, "{says}");
        }
        assert_eq!(send(&mut server(""), &ME, &order("áé@exemplo.com", "", "a", "b", None), "a", now(), 0), Sent::Odd);
        // Nothing of the person is said before the line is closed, and one that does not close is not used.
        let mut open = server("220 oi\r\n250 AUTH PLAIN\r\n");
        assert_eq!((greets(&mut open), told(&open).as_str()), (Err(Sent::Open), "EHLO [127.0.0.1]\r\n"));
        assert_eq!(greets(&mut server("220 oi\r\n250-x\r\n250 STARTTLS\r\n220 vai\r\n")), Ok(()));
    }
}
