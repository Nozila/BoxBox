//! The panel by the way a browser gets to it: a real connection to 127.0.0.1.
use boxbox_agente::json::Json;
use boxbox_linha::panel::door::Door;
use boxbox_linha::panel::Board;
use std::io::{Read, Write};
use std::net::TcpStream;

/// The number, the head and what came after it.
fn ask(port: u16, first: &str, head: &str, body: &str) -> (u16, String, Vec<u8>) {
    let mut line = TcpStream::connect(("127.0.0.1", port)).expect("it listens");
    let size = if body.is_empty() { String::new() } else { format!("Content-Length: {}\r\n", body.len()) };
    line.write_all(format!("{first} HTTP/1.1\r\n{head}{size}\r\n{body}").as_bytes()).expect("it hears");
    let mut all = Vec::new();
    line.read_to_end(&mut all).expect("it answers");
    let end = all.windows(4).position(|w| w == b"\r\n\r\n").expect("a head");
    let head = String::from_utf8_lossy(&all[..end]).into_owned();
    (head.split(' ').nth(1).and_then(|c| c.parse().ok()).expect("a number"), head, all[end + 4..].to_vec())
}

fn json(b: &[u8]) -> Json {
    Json::read(&String::from_utf8_lossy(b)).expect("it is JSON")
}

#[test]
fn a_phone_is_invited_and_only_looks() {
    let folder = std::env::temp_dir().join(format!("boxbox-painel-{}", std::process::id()));
    let file = folder.join("painel.json");
    let name = "meu-pc.lua-torta.ts.net:8443";
    let board = Board::open(0, Some(name.to_owned()), Door::open(Some(file.clone()))).expect("a port");
    let port = board.port();
    let host = format!("Host: 127.0.0.1:{port}\r\n");
    let mine = format!("{host}X-Box: 1\r\nOrigin: http://127.0.0.1:{port}\r\n");

    // The page opens for anybody of this computer, with rules that let nothing from outside in.
    let (code, head, page) = ask(port, "GET /", &host, "");
    assert!(code == 200 && head.contains("default-src 'none'") && head.contains("X-Frame-Options: DENY"), "{head}");
    assert!(String::from_utf8_lossy(&page).contains("content=\"direto\""));
    for f in ["app.js", "rede.js", "idioma.js", "fala.js", "sessoes.js", "tela.js", "app.css", "sw.js", "app.webmanifest", "icon-96.png", "icon-180.png", "icon-192.png", "icon-512.png"] {
        let (code, _, body) = ask(port, &format!("GET /{f}"), &host, "");
        assert!(code == 200 && !body.is_empty(), "{f}");
    }
    assert_eq!(ask(port, "GET /../Cargo.toml", &host, "").0, 404);

    // Another name, another page, or another way of asking.
    assert_eq!(ask(port, "GET /", "Host: outro.exemplo\r\n", "").0, 421);
    assert_eq!(ask(port, "GET /", "", "").0, 421);
    assert_eq!(ask(port, "GET /", &format!("Host: {name}\r\n"), "").0, 200);
    assert_eq!(ask(port, "DELETE /", &host, "").0, 400);

    // Nothing of the computer without an invitation.
    for path in ["state", "more", "screen", "sessions"] {
        assert_eq!(ask(port, &format!("GET /api/{path}"), &host, "").0, 401, "{path}");
    }
    let (shown, link) = board.invite().expect("a code");
    let right = format!("{{\"code\":\"{shown}\",\"who\":\"Android, Chrome\"}}");
    assert!(link.starts_with(&format!("https://{name}/#c=")) && link.ends_with(&shown.replace('-', "")));
    assert_eq!(ask(port, "POST /api/pair", &host, &right).0, 403);
    assert_eq!(ask(port, "POST /api/pair", &format!("{host}X-Box: 1\r\nOrigin: https://outro.exemplo\r\n"), &right).0, 403);
    let (code, _, said) = ask(port, "POST /api/pair", &mine, "{\"code\":\"IIII-IIII\"}");
    assert!(code == 403 && json(&said).flag("old") == Some(false));
    let (code, head, _) = ask(port, "POST /api/pair", &format!("{mine}X-Forwarded-Proto: https\r\n"), &right);
    assert!(code == 200 && head.contains("; HttpOnly; SameSite=Strict; ") && head.contains("; Secure"), "{head}");
    let cookie = head.lines().find_map(|l| l.strip_prefix("Set-Cookie: ")).and_then(|c| c.split(';').next()).expect("a key");
    let guest = format!("{host}Cookie: {cookie}\r\n");

    // It sees the computer.
    let (code, _, said) = ask(port, "GET /api/state?t=", &guest, "");
    let pc = json(&said);
    let pc = pc.get("pc").expect("the computer");
    let get = |n: &str| pc.get(n).and_then(Json::number).expect("a number");
    println!("{}", String::from_utf8_lossy(&said));
    assert!(code == 200 && (0.0..=100.0).contains(&get("cpuUse")) && get("ramAll") > 0.4 && get("ram") > 0.0 && get("ram") <= get("ramAll"));
    assert_eq!(ask(port, "GET /api/more", &guest, "").0, 200);

    // And changes nothing.
    let guest_post = format!("{mine}Cookie: {cookie}\r\n");
    for path in ["say", "press", "answer", "stop", "drop", "tick", "level", "session", "files/put", "live/ask", "bell"] {
        assert_eq!(ask(port, &format!("POST /api/{path}"), &guest_post, "{\"text\":\"abre o jogo\"}").0, 403, "{path}");
    }
    assert_eq!(ask(port, "GET /api/screen", &guest, "").0, 403);

    // Known after it opens again, and not after being told to leave.
    drop(board);
    let board = Board::open(0, None, Door::open(Some(file))).expect("a port");
    let guest = format!("Host: localhost:{}\r\nCookie: {cookie}\r\n", board.port());
    assert_eq!(ask(board.port(), "GET /api/sessions", &guest, "").0, 200);
    assert_eq!(board.forget().ok(), Some(1));
    assert_eq!(ask(board.port(), "GET /api/sessions", &guest, "").0, 401);
    let _ = std::fs::remove_dir_all(folder);
}

#[test]
fn the_next_port_when_the_first_is_taken() {
    let one = Board::open(0, None, Door::open(None)).expect("a port");
    let other = Board::open(one.port(), None, Door::open(None)).expect("the next one");
    assert!(other.port() > one.port() && !one.remembers());
}
