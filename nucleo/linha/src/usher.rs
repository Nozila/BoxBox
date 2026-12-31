//! The way in for a program that opens a command instead of calling an address: `boxbox-linha visita stdio`. It reads one message per line,
//! takes it to the door of [`crate::porter`] and writes back what came. It decides nothing: the key comes from who opened it, so opening the
//! command without the key gives nothing, and what is allowed is what the door allows. `Usher` of src/Usher.cs.
use crate::porter::{Kept, FILE};
use crate::book::Book;
use boxbox_agente::album::base64;
use boxbox_agente::crossed::crossed;
use boxbox_agente::json::{quoted, Json};
use boxbox_agente::porter::BODY;
use std::io::{self, Read, Write};
use std::net::{Ipv4Addr, SocketAddr, TcpStream};
use std::time::Duration;
use std::{process, thread};

pub const ENV: &str = "BOXBOX_CHAVE";
const TIME: Duration = Duration::from_secs(15);
const BIGGEST: u64 = 4 << 20;

type Heads = Vec<(&'static str, String)>;
/// The number of what came, 0 when nothing did, and the body.
type Came = (u16, String);

/// What the other program needs, in the form most of them accept.
pub fn setup(key: &str) -> String {
    let exe = std::env::current_exe().map_or("boxbox-linha".to_owned(), |p| p.display().to_string());
    format!("{{\n  \"mcpServers\": {{\n    \"box-box\": {{\n      \"command\": {},\n      \"args\": [\"visita\", \"stdio\"],\n      \"env\": {{ \"{ENV}\": \"{key}\" }}\n    }}\n  }}\n}}", quoted(&exe))
}

/// Until the other side closes, or Box Box does.
pub fn run(book: &Book) -> Result<String, String> {
    let (kept, key) = (Kept(book.beside(FILE)), std::env::var(ENV).unwrap_or_default());
    let watched = kept.clone();
    // Without Box Box there is nothing to take, and a copy left open would hold the file of the program when it is time to update.
    thread::spawn(move || {
        let mut gone = 0;
        while gone < 2 {
            thread::sleep(Duration::from_secs(2));
            gone = if watched.open_now() { 0 } else { gone + 1 };
        }
        process::exit(0);
    });
    go(&mut io::stdin().lock(), &mut io::stdout().lock(), &|body, head| post(&kept, &key, body, head));
    Ok(String::new())
}

/// A line longer than the door takes is thrown away as it comes, so it never fills the memory.
fn go(from: &mut dyn Read, to: &mut dyn Write, post: &dyn Fn(&str, &Heads) -> Came) {
    let (mut part, mut line, mut big) = (vec![0; 1 << 16], Vec::new(), false);
    while let Ok(n @ 1..) = from.read(&mut part) {
        for piece in part[..n].split_inclusive(|b| *b == b'\n') {
            let text = piece.strip_suffix(b"\n").unwrap_or(piece);
            if big || line.len() + text.len() > BODY {
                big = true;
                line.clear();
            } else {
                line.extend_from_slice(text);
            }
            if text.len() == piece.len() {
                continue;
            }
            let back = if big { Some(wrong(None, -32600, &crossed("Mensagem grande demais."))) } else { take(&String::from_utf8_lossy(&line), post) };
            big = false;
            line.clear();
            if back.is_some_and(|b| to.write_all(format!("{b}\n").as_bytes()).and_then(|()| to.flush()).is_err()) {
                return;
            }
        }
    }
}

fn wrong(id: Option<&Json>, code: i32, why: &str) -> String {
    format!("{{\"jsonrpc\":\"2.0\",\"id\":{},\"error\":{{\"code\":{code},\"message\":{}}}}}", id.unwrap_or(&Json::Null).write(), quoted(why))
}

/// The answer to one line. None when it takes none.
fn take(text: &str, post: &dyn Fn(&str, &Heads) -> Came) -> Option<String> {
    if text.trim().is_empty() {
        return None;
    }
    let read = |s: &str| Json::read(s).filter(|j| matches!(j, Json::Map(_)));
    let Some(m) = read(text) else { return Some(wrong(None, -32700, "Parse error")) };
    let (id, with) = (m.get("id").filter(|i| **i != Json::Null), m.get("params"));
    let what = m.get("method").and_then(Json::str);
    if what.is_none() && (m.get("result").is_some() || m.get("error").is_some()) {
        return None;
    }
    let waits = what.is_none() || id.is_some();
    let mut head = Heads::new();
    if let Some(version) = with.and_then(|w| w.get("_meta")?.get("io.modelcontextprotocol/protocolVersion")?.str()) {
        head.push(("MCP-Protocol-Version", safe(version)));
        head.extend(what.map(|w| ("Mcp-Method", safe(w))));
        head.extend(with.and_then(|w| w.get("name")?.str()).map(|n| ("Mcp-Name", safe(n))));
    }
    let (code, came) = post(text, &head);
    if !waits {
        return None;
    }
    Some(if read(&came).is_some() { came.replace(['\r', '\n'], " ") } else { wrong(id, -32000, &crossed(why(code))) })
}

/// A header takes only plain letters; the rest goes in the form the protocol gives for it.
fn safe(s: &str) -> String {
    let plain = !s.is_empty() && s.bytes().all(|b| b.is_ascii_graphic()) && !s.starts_with("=?");
    if plain { s.to_owned() } else { format!("=?base64?{}?=", base64(s.as_bytes())) }
}

fn why(code: u16) -> &'static str {
    match code {
        0 => "O Box Box não respondeu. Deixe aberto neste computador boxbox-linha avisa ou boxbox-linha visita abrir, e tente de novo.",
        403 => "A entrada para outros programas está desligada no Box Box. Para ligar: boxbox-linha visita ligar.",
        401 => "A chave deste programa não serve. Faça outra com boxbox-linha visita chave e copie a configuração de novo.",
        429 => "Muitas tentativas com a chave errada. Espere um minuto.",
        _ => "O Box Box não aceitou este pedido.",
    }
}

/// Turned off or with another key, nothing goes out: whoever took that port while Box Box is closed must not hear the key.
fn post(kept: &Kept, key: &str, body: &str, head: &Heads) -> Came {
    let refused = |code| (code, String::new());
    let Some(p) = kept.read() else { return refused(0) };
    if !p.on || p.mark.is_empty() {
        return refused(403);
    }
    if !kept.knows(key, &p) {
        return refused(401);
    }
    if !kept.open_now() {
        return refused(0);
    }
    carry(p.port, key, body, head).unwrap_or_default()
}

fn carry(port: u16, key: &str, body: &str, head: &Heads) -> io::Result<Came> {
    let mut to = TcpStream::connect_timeout(&SocketAddr::from((Ipv4Addr::LOCALHOST, port)), Duration::from_secs(5))?;
    to.set_read_timeout(Some(TIME))?;
    to.set_write_timeout(Some(TIME))?;
    let more: String = head.iter().map(|(n, v)| format!("{n}: {v}\r\n")).collect();
    to.write_all(format!("POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nAuthorization: Bearer {key}\r\nContent-Type: application/json\r\nAccept: application/json, text/event-stream\r\nContent-Length: {}\r\n{more}Connection: close\r\n\r\n{body}", body.len()).as_bytes())?;
    let mut all = Vec::new();
    to.take(BIGGEST).read_to_end(&mut all)?;
    let all = String::from_utf8_lossy(&all);
    let code = all.get(9..12).and_then(|c| c.parse().ok()).unwrap_or(0);
    Ok((code, all.split_once("\r\n\r\n").map_or(String::new(), |b| b.1.to_owned())))
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::RefCell;

    fn told(lines: &str, post: &dyn Fn(&str, &Heads) -> Came) -> Vec<String> {
        let mut out = Vec::new();
        go(&mut lines.as_bytes(), &mut out, post);
        String::from_utf8(out).expect("text").lines().map(str::to_owned).collect()
    }

    #[test]
    fn each_line_has_its_answer_and_a_notice_has_none() {
        let heads = RefCell::new(Vec::new());
        let post = |body: &str, head: &Heads| {
            heads.borrow_mut().push(head.clone());
            if body.contains("quebra") { (500, "<html>".to_owned()) } else { (200, "{\"jsonrpc\":\"2.0\",\r\n\"id\":1,\"result\":{}}".to_owned()) }
        };
        let long = "x".repeat(BODY + 1);
        let lines = format!("{{\"id\":1,\"method\":\"tools/list\"}}\n\n{{\"method\":\"notifications/initialized\"}}\nnão é nada\n[1]\n{long}\n{{\"id\":\"b\",\"method\":\"quebra\"}}\n{{\"id\":7,\"result\":{{}}}}\n");
        let l = told(&lines, &post);
        assert_eq!(l.len(), 5, "{l:?}");
        assert_eq!(l[0], "{\"jsonrpc\":\"2.0\",  \"id\":1,\"result\":{}}");
        assert!(l[1].contains("-32700") && l[2].contains("-32700") && l[3].contains("-32600") && l[3].len() < 200 && l[4].contains("\"id\":\"b\"") && l[4].contains("-32000"));
        assert_eq!(heads.borrow().len(), 3);
        assert!(heads.borrow().iter().all(Vec::is_empty));
        // One that did not end yet is not a message.
        assert!(told("{\"id\":1,\"method\":\"a\"}", &post).is_empty());
        heads.borrow_mut().clear();
        told("{\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"criar lembrete\",\"_meta\":{\"io.modelcontextprotocol/protocolVersion\":\"2026-07-28\"}}}\n", &post);
        assert_eq!(heads.borrow()[0], [("MCP-Protocol-Version", "2026-07-28".to_owned()), ("Mcp-Method", "tools/call".to_owned()), ("Mcp-Name", "=?base64?Y3JpYXIgbGVtYnJldGU=?=".to_owned())]);
    }
}
