//! The devices of the house: how they are talked to, and `boxbox-linha casa`. Only the ones that the person put in, by their address, or
//! that the program with the window already knows: nothing is searched for in the network. The keys and passwords are only typed by the
//! person, are in what the system keeps for this person, and go to curl through its input. The one of a camera never goes open.
use crate::home;
use crate::keys::{Key, Keys, Ring, HOUSE};
use crate::service::quoted;
use crate::web::{curl, Came};
use boxbox_agente::agent::Stop;
use boxbox_agente::album::base64;
use boxbox_agente::cam::{self, Cam};
use boxbox_agente::gate::Portal;
use boxbox_agente::house::House;
use boxbox_agente::json::Json;
use boxbox_agente::relief::allowed;
use boxbox_agente::yard::{clean, home as near, meant, own, pieces, Back, Lan, Web, Who, Yard};
use boxbox_agente::{lamps, shelf};
use boxbox_sistema::hush::Hush;
use boxbox_sistema::process::{run as start, End, Order};
use boxbox_sistema::random;
use ring::digest::{Context, SHA1_FOR_LEGACY_USE_ONLY};
use std::io::{IsTerminal, Read, Write};
use std::net::{IpAddr, TcpStream, UdpSocket};
use std::path::{Path, PathBuf};
use std::time::{Duration, Instant, SystemTime, UNIX_EPOCH};

pub const HELP: &str = "A sua casa: as luzes, o roteador e as câmeras. Só falo com o que você colocar aqui; não procuro nada na sua rede.

  boxbox-linha casa                                 o que está ligado
  boxbox-linha casa ligar <endereço>                o Home Assistant, com a chave digitada sem aparecer
  boxbox-linha casa desligar                        desliga, e apaga a chave guardada
  boxbox-linha casa aparelho <endereço> [nome]      uma luz ou tomada: Shelly, WLED, Tasmota, Yeelight ou Kasa
  boxbox-linha casa roteador <endereço>             o roteador, para ver as portas abertas. Abrir ou fechar pede o seu sim
  boxbox-linha casa camera <endereço> [nome]        uma câmera ONVIF, com o usuário e a senha dela digitados sem aparecer
  boxbox-linha casa tirar <endereço>                tira daqui, com a senha guardada

Depois é só pedir na conversa: apaga a luz da sala, mostra a câmera do portão, quais portas estão abertas no roteador.";

const FILE: &str = "casa.json";
const LAN: &str = "rede.json";
/// The ones of the program with the window have more than this one understands, and are not touched.
const CAMS: &str = "cameras-linha.json";
const WAIT: Duration = Duration::from_secs(8);
const DIAL: Duration = Duration::from_secs(4);
const LOST: &str = "Não achei a sua pasta de dados.";

pub struct Ground {
    folder: PathBuf,
    keys: Box<dyn Keys>,
    curl: Option<PathBuf>,
    stop: Stop,
    /// Where routers say who they are. A test has its own.
    ssdp: u16,
}

fn file(at: &Path) -> Option<String> {
    std::fs::read_to_string(at).ok()
}

/// It needs no screen: it is of the house.
pub fn ours(folder: &Path, what: &str) -> bool {
    meant(what, &Ground::here(folder, &Stop::default()), home::now()).is_some()
}

impl Ground {
    pub fn here(folder: &Path, stop: &Stop) -> Ground {
        Ground { folder: folder.to_owned(), keys: Box::new(Ring::here()), curl: curl(), stop: stop.clone(), ssdp: 1900 }
    }

    /// What is in casa.json, with or without the key.
    fn kept(&self) -> House {
        file(&self.folder.join(FILE)).and_then(|s| House::read(&s)).unwrap_or_default()
    }

    fn keep(&self, name: &str, what: &str) -> Result<(), String> {
        home::write(&self.folder.join(name), what.as_bytes()).map_err(|e| format!("Não consegui guardar: {e}"))
    }

    fn call(&self, q: &Web, key: Option<&Key>) -> Option<Back> {
        let (kind, host, ..) = pieces(q.url)?;
        let house = q.who == Who::House;
        if if house { !allowed(q.url) } else { !near(host) } {
            return None;
        }
        let mut l = vec![format!("url = {}", quoted(q.url)), "header = \"Expect:\"".to_owned()];
        l.extend(q.head.map(|h| format!("header = {}", quoted(h))));
        if let Some((kind, body)) = q.post {
            l.push(format!("header = {}", quoted(&format!("Content-Type: {kind}"))));
            l.push(format!("data-binary = {}", quoted(body)));
        }
        match (key, house) {
            (Some(k), true) => l.push(format!("header = {}", quoted(&format!("Authorization: Bearer {}", k.tell())))),
            // Only the hidden way: a device that wants the password open does not get it.
            (Some(k), false) => l.extend(["digest".to_owned(), format!("user = {}", quoted(k.tell()))]),
            _ => {}
        }
        let most = match q.who {
            Who::House => 32 << 20,
            Who::Cam(_) => 8 << 20,
            Who::Nobody => 1 << 20,
        };
        let (time, only) = (WAIT.as_secs().to_string(), format!("={kind}"));
        // The first one has to be this: nothing that is written in the settings of the person changes the others.
        let args = ["-q", "--silent", "--include", "--globoff", "--http1.1", "--proto", &only, "--noproxy", "*", "--connect-timeout", "4", "--max-time", &time, "--user-agent", "BoxBox", "--config", "-"];
        let mut order = args.iter().fold(Order::new(self.curl.as_ref()?), |o, a| o.arg(*a));
        if !house {
            // A device of the house signs its own certificate, and its address was already proved to be private.
            order = order.arg("--insecure");
        }
        let told = start(&Order { input: (l.join("\n") + "\n").into_bytes(), time: WAIT + Duration::from_secs(2), most, ..order }, self.stop.flag()).ok()?;
        if told.end != End::Itself(Some(0)) {
            return None;
        }
        let mut came = Came::read(&told.out)?;
        // The first answer only said how to prove who is asking.
        while came.code == 401 && came.body.starts_with(b"HTTP/") {
            came = Came::read(&came.body)?;
        }
        Some(Back { code: came.code, body: came.body })
    }

    /// The same, with a key that is still being proved.
    fn proving(&self, key: &Key) -> Ground {
        Ground { folder: self.folder.clone(), keys: Box::new(Held(key.clone())), curl: self.curl.clone(), stop: self.stop.clone(), ssdp: self.ssdp }
    }

    /// The router says where it describes itself. Only this one is asked.
    fn describes(&self, ip: &str) -> Option<String> {
        let at: IpAddr = ip.parse().ok()?;
        let s = UdpSocket::bind("0.0.0.0:0").ok()?;
        s.connect((at, self.ssdp)).ok()?;
        s.set_read_timeout(Some(Duration::from_millis(500))).ok()?;
        let until = Instant::now() + DIAL;
        for kind in ["1", "2"] {
            s.send(format!("M-SEARCH * HTTP/1.1\r\nHOST: {ip}:{}\r\nMAN: \"ssdp:discover\"\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:{kind}\r\n\r\n", self.ssdp).as_bytes()).ok()?;
        }
        let mut b = [0; 2048];
        while Instant::now() < until && !self.stop.pressed() {
            let Ok(n) = s.recv(&mut b) else { continue };
            let said = String::from_utf8_lossy(&b[..n]).into_owned();
            let at = said.lines().filter_map(|l| l.split_once(':')).find(|(k, _)| k.trim().eq_ignore_ascii_case("location")).and_then(|(_, v)| own(v.trim(), ip));
            if at.is_some() {
                return at;
            }
        }
        None
    }
}

impl Yard for Ground {
    fn house(&self) -> House {
        let h = self.kept();
        if h.address.is_empty() || h.all.is_empty() || self.keys.get(HOUSE).is_none() { House::default() } else { h }
    }

    fn lan(&self) -> Lan {
        file(&self.folder.join(LAN)).and_then(|s| Lan::read(&s)).unwrap_or_default()
    }

    fn edit(&self, change: &dyn Fn(&mut Lan)) -> bool {
        let at = self.folder.join(LAN);
        // What did not open is never written over.
        let mut l = match std::fs::read_to_string(&at) {
            Ok(s) => match Lan::read(&s) {
                Some(l) => l,
                None => return false,
            },
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => Lan::default(),
            Err(_) => return false,
        };
        change(&mut l);
        home::write(&at, l.0.write().as_bytes()).is_ok()
    }

    fn cams(&self) -> Vec<Cam> {
        file(&self.folder.join(CAMS)).map_or_else(Vec::new, |s| cam::read(&s))
    }

    /// Nothing is sent: the system only says by where it would go.
    fn mine(&self, of: &str) -> Option<String> {
        let s = UdpSocket::bind("0.0.0.0:0").ok()?;
        s.connect((of.parse::<IpAddr>().ok()?, 9)).ok()?;
        Some(s.local_addr().ok()?.ip().to_string())
    }

    fn ask(&self, q: &Web) -> Option<Back> {
        match q.who {
            Who::Nobody => self.call(q, None),
            Who::House => self.call(q, Some(&self.keys.get(HOUSE)?)),
            // What it is asked may already prove who is asking. Only when that is not enough does curl prove it, and then it first sends
            // the question empty.
            Who::Cam(id) => self.call(q, None).and_then(|b| match self.keys.get(id).filter(|_| b.code == 401) {
                Some(key) => self.call(q, Some(&key)),
                None => Some(b),
            }),
        }
    }

    fn line(&self, ip: &str, port: u16, says: &[u8], sized: bool) -> Option<Vec<u8>> {
        let at: IpAddr = ip.parse().ok().filter(|_| near(ip))?;
        let mut s = TcpStream::connect_timeout(&(at, port).into(), DIAL).ok()?;
        s.set_read_timeout(Some(DIAL)).ok()?;
        s.set_write_timeout(Some(DIAL)).ok()?;
        s.write_all(says).ok()?;
        if sized {
            let mut n = [0; 4];
            s.read_exact(&mut n).ok()?;
            let n = usize::try_from(u32::from_be_bytes(n)).ok().filter(|n| (2..=65536).contains(n))?;
            let mut b = vec![0; n];
            return s.read_exact(&mut b).is_ok().then_some(b);
        }
        let until = Instant::now() + DIAL;
        let mut l = Vec::new();
        for b in std::io::BufReader::new(s).bytes() {
            let b = b.ok().filter(|_| l.len() < 8192 && Instant::now() < until)?;
            if b != b'\n' {
                l.push(b);
            } else if String::from_utf8_lossy(&l).contains("\"method\"") {
                // It tells everybody what changed, in between.
                l.clear();
            } else {
                return Some(l);
            }
        }
        None
    }

    fn proof(&self, cam: &str, created: &str) -> Option<[String; 3]> {
        let key = self.keys.get(cam)?;
        let (who, pass) = key.tell().split_once(':')?;
        let mut once = [0; 16];
        random::fill(&mut once).ok()?;
        let mut h = Context::new(&SHA1_FOR_LEGACY_USE_ONLY);
        for part in [&once[..], created.as_bytes(), pass.as_bytes()] {
            h.update(part);
        }
        Some([who.to_owned(), base64(&once), base64(h.finish().as_ref())])
    }

    fn photo(&self, cam: &Cam, photo: &[u8]) -> Option<String> {
        let folder = self.folder.join("cameras");
        let at = folder.join(format!("{}.{}", shelf::clean(&cam.name), if photo.starts_with(b"\x89PNG") { "png" } else { "jpg" }));
        home::write(&at, photo).ok()?;
        Some(at.to_string_lossy().into_owned())
    }

    fn world(&self) -> i64 {
        SystemTime::now().duration_since(UNIX_EPOCH).ok().and_then(|d| i64::try_from(d.as_secs()).ok()).unwrap_or(0)
    }
}

// ---- the command

type Typed<'a> = &'a dyn Fn(&str) -> Result<String, String>;

/// What must not be seen, as the person types it.
pub(crate) fn typed(says: &str) -> Result<String, String> {
    let there = std::io::stdin().is_terminal();
    let hush = there.then(Hush::new).flatten();
    if there && hush.is_none() {
        return Err("Não consegui esconder o que é digitado neste terminal, então não vou pedir isso aqui.".to_owned());
    }
    if there {
        eprintln!("{}", boxbox_agente::crossed::crossed(says));
    }
    let mut line = String::new();
    std::io::stdin().read_line(&mut line).map_err(|_| "Não recebi nada.".to_owned())?;
    Ok(line.trim_end_matches(['\r', '\n']).to_owned())
}

pub fn run(args: &[&str]) -> Result<String, String> {
    let file = home::file().ok_or(LOST)?;
    act(args, &Ground::here(file.parent().ok_or(LOST)?, &Stop::default()), &typed)
}

fn state(g: &Ground) -> String {
    let (house, cams, lan) = (g.house(), g.cams(), g.lan());
    let things: Vec<String> = lan.all().iter().filter(|x| lamps::way(**x).is_some() || x.door("igd").is_some()).map(|x| format!("{} ({})", x.title(), x.ip())).collect();
    let mut l = Vec::new();
    if !house.all.is_empty() {
        l.push(format!("Home Assistant: {} aparelhos, em {}.", house.all.len(), house.address));
    }
    if !things.is_empty() {
        l.push(format!("Na sua rede: {}.", things.join(", ")));
    }
    if !cams.is_empty() {
        l.push(format!("Câmeras: {}.", cams.iter().map(|c| format!("{} ({})", c.name, c.ip)).collect::<Vec<_>>().join(", ")));
    }
    if l.is_empty() { "Nada da sua casa está ligado aqui. Para ver como: boxbox-linha casa ajuda".to_owned() } else { l.join("\n") }
}

/// "192.168.0.40", or that with a port.
fn spot(said: &str) -> Result<(String, Option<u16>), String> {
    let (ip, port) = said.split_once(':').map_or((said, None), |(ip, p)| (ip, Some(p)));
    let port = port.map(|p| p.parse::<u16>().ok().filter(|p| *p > 0).ok_or(())).transpose();
    match port {
        Ok(port) if near(ip) => Ok((ip.to_owned(), port)),
        _ => Err("Esse não é um endereço da sua rede. Ele é assim: 192.168.0.40".to_owned()),
    }
}

fn act(args: &[&str], g: &Ground, typed: Typed) -> Result<String, String> {
    const DISK: &str = "Não consegui gravar. Tente de novo.";
    match args {
        [] => Ok(state(g)),
        ["ligar" | "on", address] => {
            let address = if address.contains("://") { (*address).to_owned() } else { format!("http://{address}") };
            if pieces(&address).is_none() {
                return Err("Esse endereço não está certo.".to_owned());
            }
            if !allowed(&address) {
                return Err("Fora da sua rede, o endereço precisa começar com https.".to_owned());
            }
            let key = Key::new(&typed("Cole a chave de acesso, criada no seu perfil do Home Assistant, em Segurança, e aperte Enter. Ela não aparece.")?).ok_or("Não recebi uma chave que sirva.")?;
            // Looked at before it is kept, so that a wrong one is known now.
            let new = g.kept().learn(&address, &g.proving(&key))?;
            g.keys.put(HOUSE, Some(&key))?;
            g.keep(FILE, &new.write())?;
            Ok(format!("Casa ligada: {} aparelhos. Fechaduras, alarmes e portões ficam de fora. Peça: apaga a luz da sala.", new.all.len()))
        }
        ["desligar" | "off"] => {
            g.keys.put(HOUSE, None)?;
            if g.folder.join(FILE).exists() {
                g.keep(FILE, &House::default().write())?;
            }
            Ok("Home Assistant desligado, e a chave saiu deste computador.".to_owned())
        }
        ["aparelho" | "device", at, name @ ..] => {
            let (ip, port) = spot(at)?;
            let (kind, doors, own) = lamps::learn(&ip, port, g).ok_or("Não reconheci uma luz ou tomada nesse endereço. Eu falo com Shelly, WLED, Tasmota, Yeelight e as tomadas Kasa antigas.")?;
            let name = Some(name.join(" ")).filter(|n| !n.is_empty()).or(Some(own)).and_then(|n| clean(&n)).unwrap_or_default();
            if name.is_empty() {
                return Err(format!("Esse aparelho não tem nome. Diga um: boxbox-linha casa aparelho {at} abajur da sala"));
            }
            if g.edit(&|l| l.add(&ip, &name, kind, doors.clone())) { Ok(format!("Coloquei: {name}. Peça: acende {name}.")) } else { Err(DISK.to_owned()) }
        }
        ["roteador" | "router", at] => {
            let (ip, desc) = if at.contains("://") {
                let ip = pieces(at).map(|p| p.1).filter(|h| near(h)).ok_or("Esse não é um endereço da sua rede. Ele é assim: 192.168.0.40")?;
                (ip.to_owned(), own(at, ip))
            } else {
                let (ip, _) = spot(at)?;
                let desc = g.describes(&ip);
                (ip, desc)
            };
            let desc = desc.ok_or("O roteador não respondeu por UPnP. Ou ele está desligado no painel, ou esse não é o endereço dele.")?;
            Portal::find(&desc, &ip, g)?;
            if g.edit(&|l| l.add(&ip, "", "router", vec![("igd".to_owned(), Json::Text(desc.clone()))])) { Ok("Roteador ligado. Pergunte: quais portas estão abertas no roteador?".to_owned()) } else { Err(DISK.to_owned()) }
        }
        ["camera" | "câmera", at, name @ ..] => {
            let (ip, onvif) = cam::door(at).ok_or("Esse não é um endereço da sua rede. Ele é assim: 192.168.0.40")?;
            let who = typed("Digite o usuário da câmera e aperte Enter. Ele não aparece.")?;
            let pass = typed("Digite a senha da câmera e aperte Enter. Ela não aparece.")?;
            let key = Key::word(&format!("{}:{pass}", who.trim())).filter(|_| !who.trim().is_empty() && !who.contains(':')).ok_or("Não recebi um usuário e uma senha que sirvam.")?;
            let name = clean(&name.join(" ")).unwrap_or_else(|| format!("Câmera {}", ip.rsplit('.').next().unwrap_or("")));
            let mut new = Cam { id: crate::keys::camera(&ip), name, ip, onvif, shot: String::new() };
            new.shot = cam::learn(&new, &g.proving(&key))?;
            g.keys.put(&new.id, Some(&key))?;
            let mut l = g.cams();
            l.retain(|c| c.ip != new.ip);
            l.push(new.clone());
            g.keep(CAMS, &cam::write(&l))?;
            Ok(format!("Câmera ligada: {}. Peça: mostra a câmera {}.", new.name, new.name))
        }
        ["tirar" | "remove", at] => {
            let (ip, _) = spot(at)?;
            let mut l = g.cams();
            let had = l.len();
            l.retain(|c| c.ip != ip);
            if l.len() < had {
                g.keys.put(&crate::keys::camera(&ip), None)?;
                g.keep(CAMS, &cam::write(&l))?;
            }
            let there = g.lan().all().iter().any(|x| x.ip() == ip);
            if there && !g.edit(&|l| {
                l.drop(&ip);
            }) {
                return Err(DISK.to_owned());
            }
            if there || l.len() < had { Ok(format!("Tirei o que estava em {ip}.")) } else { Err(format!("Não há nada em {ip}.")) }
        }
        ["ajuda" | "help"] => Ok(HELP.to_owned()),
        _ => Err(HELP.to_owned()),
    }
}

/// A key that is still being proved.
struct Held(Key);

impl Keys for Held {
    fn get(&self, _: &str) -> Option<Key> {
        Some(self.0.clone())
    }
    fn put(&self, _: &str, _: Option<&Key>) -> Result<(), String> {
        Err(String::new())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::yard::{act as does, Done};
    use std::cell::RefCell;
    use std::collections::HashMap;
    use std::net::TcpListener;
    use std::sync::{Arc, Mutex};
    use std::thread::spawn;

    const PASS: &str = "senha inventada";

    #[derive(Default)]
    struct Made(RefCell<HashMap<String, Key>>);

    impl Keys for Made {
        fn get(&self, slot: &str) -> Option<Key> {
            self.0.borrow().get(slot).cloned()
        }
        fn put(&self, slot: &str, key: Option<&Key>) -> Result<(), String> {
            let mut l = self.0.borrow_mut();
            match key {
                Some(k) => l.insert(slot.to_owned(), k.clone()),
                None => l.remove(slot),
            };
            Ok(())
        }
    }

    fn ground(name: &str) -> Ground {
        let folder = std::env::temp_dir().join(format!("boxbox-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        std::fs::create_dir_all(&folder).expect("a folder");
        Ground { folder, keys: Box::new(Made::default()), curl: curl(), stop: Stop::default(), ssdp: 1 }
    }

    type Said = Arc<Mutex<Vec<String>>>;

    /// A device of this computer. What it answers is the whole answer, with its head.
    fn device(says: impl Fn(&str) -> Vec<u8> + Send + 'static) -> (u16, Said) {
        let door = TcpListener::bind("127.0.0.1:0").expect("a port");
        let port = door.local_addr().expect("its address").port();
        let said = Said::default();
        let kept = said.clone();
        spawn(move || {
            for tcp in door.incoming() {
                let Ok(mut tcp) = tcp else { return };
                let _ = tcp.set_read_timeout(Some(Duration::from_secs(5)));
                let mut all = Vec::new();
                let mut b = [0; 4096];
                // The whole of it: what is after the head is as long as the head says.
                while let Ok(n) = tcp.read(&mut b) {
                    all.extend(&b[..n]);
                    let s = String::from_utf8_lossy(&all).into_owned();
                    let long = s.to_ascii_lowercase().split_once("content-length: ").and_then(|x| x.1.split("\r\n").next()?.parse::<usize>().ok()).unwrap_or(0);
                    let web = s.starts_with("GET ") || s.starts_with("POST ");
                    if n == 0 || !web || s.split_once("\r\n\r\n").is_some_and(|x| x.1.len() >= long) {
                        break;
                    }
                }
                let s = String::from_utf8_lossy(&all).into_owned();
                let back = says(&s);
                kept.lock().expect("the list").push(s);
                let _ = tcp.write_all(&back);
            }
        });
        (port, said)
    }

    fn http(code: &str, body: &[u8]) -> Vec<u8> {
        [format!("HTTP/1.1 {code}\r\nContent-Length: {}\r\nConnection: close\r\n\r\n", body.len()).as_bytes(), body].concat()
    }

    fn says(g: &Ground, what: &str) -> String {
        match meant(what, g, home::now()).map(|m| does(&m, g, false)) {
            Some(Done::Says(s)) => s,
            other => format!("{other:?}"),
        }
    }

    #[test]
    fn home_assistant_with_a_key_that_is_never_told() {
        let g = ground("casa");
        let (port, said) = device(|q| match q {
            q if !q.contains("Authorization: Bearer chave-inventada-123456\r\n") => http("401 X", b""),
            q if q.starts_with("GET /api/states ") => http("200 OK", r#"[{"entity_id":"light.sala","attributes":{"friendly_name":"Luz da sala"}},{"entity_id":"lock.porta","attributes":{"friendly_name":"Porta"}}]"#.as_bytes()),
            _ => http("200 OK", b"[]"),
        });
        let at = format!("127.0.0.1:{port}");
        assert_eq!(act(&["ligar", &at], &g, &|_| Ok("outra-chave-inventada".to_owned())), Err("O Home Assistant não aceitou a chave.".to_owned()));
        assert!(!g.folder.join(FILE).exists() && g.house() == House::default());
        let good = |_: &str| Ok("chave-inventada-123456".to_owned());
        assert!(act(&["ligar", &at], &g, &good).is_ok_and(|s| s.starts_with("Casa ligada: 1 aparelhos.")));
        assert_eq!(says(&g, "apaga a luz da sala"), "Luz da sala: desligado.");
        let last = said.lock().expect("the list").last().cloned().unwrap_or_default();
        assert!(last.starts_with("POST /api/services/homeassistant/turn_off HTTP/1.1") && last.ends_with(r#"{"entity_id":["light.sala"]}"#), "{last}");
        assert!(act(&[], &g, &good).is_ok_and(|s| s.contains("1 aparelhos") && !s.contains("chave-inventada")) && !file(&g.folder.join(FILE)).unwrap_or_default().contains("chave-inventada"));
        assert!(act(&["ligar", "http://lua.example"], &g, &good).is_err_and(|e| e.contains("https")) && act(&["ligar", "a b"], &g, &good).is_err());
        assert!(act(&["desligar"], &g, &good).is_ok() && g.house() == House::default() && meant("apaga a luz da sala", &g, home::now()).is_none());
        let _ = std::fs::remove_dir_all(&g.folder);
    }

    #[test]
    fn a_light_a_router_and_what_leaves() {
        let mut g = ground("aparelhos");
        let (port, said) = device(|q| if q.starts_with("GET /json/info ") { http("200 OK", br#"{"brand":"WLED","name":"Fita"}"#) } else if q.starts_with("POST /json/state ") { http("200 OK", b"{}") } else { http("404 X", b"") });
        let none = |_: &str| Err(String::new());
        assert_eq!(act(&["aparelho", &format!("127.0.0.1:{port}"), "fita", "da", "sala"], &g, &none).as_deref(), Ok("Coloquei: fita da sala. Peça: acende fita da sala."));
        assert_eq!(says(&g, "coloca a fita da sala em 50"), "fita da sala em 50%.");
        assert!(said.lock().expect("the list").last().is_some_and(|q| q.ends_with(r#"{"on":true,"bri":127}"#)));
        for out in ["203.0.113.7", "lua.example", "127.0.0.1:0", ""] {
            assert!(act(&["aparelho", out], &g, &none).is_err() && act(&["roteador", out], &g, &none).is_err(), "{out}");
        }
        assert!(act(&["tirar", "127.0.0.1"], &g, &none).is_ok() && act(&["tirar", "127.0.0.1"], &g, &none).is_err() && g.lan().all().is_empty());
        // The router tells another address, and only its own is called.
        let (port, _) = device(|_| http("200 OK", b"<root><service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>/ctl</controlURL></service></root>"));
        let s = UdpSocket::bind("127.0.0.1:0").expect("a port");
        g.ssdp = s.local_addr().expect("its address").port();
        spawn(move || {
            let mut b = [0; 512];
            let (_, to) = s.recv_from(&mut b).expect("a question");
            s.send_to(format!("HTTP/1.1 200 OK\r\nLOCATION: http://192.168.77.1:{port}/desc.xml\r\n\r\n").as_bytes(), to).expect("said");
        });
        assert!(act(&["roteador", "127.0.0.1"], &g, &none).is_ok_and(|s| s.starts_with("Roteador ligado.")));
        assert_eq!(g.lan().all()[0].door("igd"), Some(format!("http://127.0.0.1:{port}/desc.xml").as_str()));
        std::fs::write(g.folder.join(LAN), "{quebrado").expect("written");
        assert!(!g.edit(&|_| {}) && file(&g.folder.join(LAN)).as_deref() == Some("{quebrado"));
        assert!(g.mine("127.0.0.1").as_deref() == Some("127.0.0.1") && !g.photo(&Cam { name: "../fora".to_owned(), ..Cam::default() }, b"x").is_none_or(|p| !p.contains("cameras")));
        let _ = std::fs::remove_dir_all(&g.folder);
    }

    #[test]
    fn a_camera_gets_the_password_hidden_or_not_at_all() {
        let g = ground("camera");
        let (port, said) = device(|q| match q {
            q if q.starts_with("GET /foto") && !q.contains("Authorization: Digest ") => b"HTTP/1.1 401 X\r\nWWW-Authenticate: Digest realm=\"c\", nonce=\"n1\", qop=\"auth\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".to_vec(),
            q if q.starts_with("GET /foto") => http("200 OK", &[0xFF, 0xD8, 0xFF, 0xE0, 0, 13, 10, 13, 10, 1]),
            q if q.starts_with("GET /aberta") => b"HTTP/1.1 401 X\r\nWWW-Authenticate: Basic realm=\"c\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".to_vec(),
            q if q.contains("GetCapabilities") => http("200 OK", b"<a><Media><XAddr>http://10.0.0.9:9/media</XAddr></Media></a>"),
            q if q.contains("GetProfiles") => http("200 OK", b"<a><Profiles token=\"p\"/></a>"),
            q if q.contains("GetSnapshotUri") => http("200 OK", b"<a><Uri>http://10.0.0.9:9/foto</Uri></a>"),
            _ => http("400 X", b""),
        });
        let typed = |s: &str| Ok(if s.contains("usuário") { "lia" } else { PASS }.to_owned());
        let cam = Cam { id: crate::keys::camera("127.0.0.1"), name: "Portão".to_owned(), ip: "127.0.0.1".to_owned(), onvif: format!("http://127.0.0.1:{port}/onvif"), shot: format!("http://127.0.0.1:{port}/foto") };
        g.keys.put(&cam.id, Key::word(&format!("lia:{PASS}")).as_ref()).expect("kept");
        g.keep(CAMS, &cam::write(std::slice::from_ref(&cam))).expect("written");
        let told = says(&g, "mostra a câmera do portão");
        let at = told.strip_prefix("A foto da câmera Portão, de agora, está em ").unwrap_or_else(|| panic!("{told}"));
        assert_eq!(std::fs::read(at).expect("a photo"), [0xFF, 0xD8, 0xFF, 0xE0, 0, 13, 10, 13, 10, 1]);
        let open = Cam { shot: format!("http://127.0.0.1:{port}/aberta"), ..cam.clone() };
        assert_eq!(cam::photo(&open, &g), Err("A câmera não aceitou o usuário ou a senha.".to_owned()));
        // The address of the media has no port that is of anybody: it was asked, and nobody was there.
        assert!(act(&["camera", &format!("127.0.0.1:{port}"), "Quintal"], &g, &typed).is_err());
        let all = said.lock().expect("the list").join("\n");
        assert!(all.contains("username=\"lia\"") && all.contains("<o:Username>lia</o:Username>") && !all.contains(PASS) && !all.contains("Authorization: Basic"), "{all}");
        assert!(act(&["camera", "203.0.113.7"], &g, &typed).is_err() && act(&["camera", "127.0.0.1"], &g, &|_| Ok(String::new())).is_err_and(|e| e.contains("usuário")));
        assert!(act(&["tirar", "127.0.0.1"], &g, &typed).is_ok() && g.keys.get(&cam.id).is_none() && g.cams().is_empty());
        let _ = std::fs::remove_dir_all(&g.folder);
    }

    #[test]
    fn a_plug_that_hides_what_it_says() {
        let g = ground("tomada");
        let (port, _) = device(|_| lamps::hide(r#"{"system":{"set_relay_state":{"err_code":0}}}"#));
        assert!(g.line("127.0.0.1", port, &lamps::hide("{}"), true).is_some_and(|b| lamps::bare(&b).contains("err_code")));
        let (port, _) = device(|_| b"{\"method\":\"props\"}\r\n{\"id\":1,\"result\":[\"ok\"]}\r\n".to_vec());
        assert!(g.line("127.0.0.1", port, b"{}\r\n", false).is_some_and(|b| b.starts_with(b"{\"id\":1")));
        assert!(g.line("203.0.113.7", 80, b"x", false).is_none() && g.ask(&Web::get("http://203.0.113.7/")).is_none() && g.ask(&Web::get("file:///a")).is_none());
        let _ = std::fs::remove_dir_all(&g.folder);
    }
}
