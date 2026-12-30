//! The router, by the language that it uses with the programs of the house: UPnP. `Portal` of src/Portal.cs. Reading changes nothing;
//! opening and closing only happen after the person reads what it does and says yes, and what is opened always has an hour to close.
//! https://openconnectivity.org/developer/specifications/upnp-resources/upnp/internet-gateway-device-igd-v-2-0/
use crate::diary::{map, text};
use crate::json::Json;
use crate::lang::t;
use crate::rx::{group, rx};
use crate::tr;
use crate::yard::{home, named, own, pieces, safe, xml, Done, Lan, Mark, Meant, Thing, Web, Yard};
use boxbox_guarda::text::words;

pub(crate) const QUIET: &str = "O roteador não respondeu.";
pub(crate) const FAR: &str = "Ainda não conversei com o seu roteador. Para ligar: boxbox-linha casa roteador <endereço dele>.";
const DAY: i64 = 86400;

/// A door of the router, open from the internet to a device of the house.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Gap {
    pub outside: i64,
    pub kind: String,
    pub to: String,
    pub why: String,
    /// Seconds until it closes by itself. Zero is never.
    pub left: i64,
    /// The only one that may enter. Empty is anybody.
    pub from: String,
}

/// Why it did not work, and the number that the router gave to that.
#[derive(Debug, Clone, PartialEq, Eq)]
struct Trouble(String, i64);

impl From<Trouble> for String {
    fn from(e: Trouble) -> String {
        e.0
    }
}

pub struct Portal {
    ip: String,
    control: String,
    kind: String,
}

/// A door to open or to close, as the question tells it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Door {
    pub open: bool,
    pub port: i64,
    pub kind: &'static str,
    /// The address of this computer.
    pub mine: String,
    pub seconds: i64,
    /// Another device: its number, its address, its name and whether it is, or seems, a camera.
    pub to: Option<(String, String, String, bool)>,
}

impl Portal {
    pub fn find(description: &str, ip: &str, yard: &dyn Yard) -> Result<Portal, String> {
        let at = own(description, ip).ok_or_else(|| t(QUIET))?;
        let d = yard.ask(&Web::get(&at)).filter(|b| b.code == 200).map(|b| xml(&b.body)).ok_or_else(|| t(QUIET))?;
        let mut ways = Vec::new();
        for s in d.all("service") {
            let kind = s.one("serviceType").unwrap_or_default();
            if let Some(to) = s.raw("controlURL").and_then(|c| within(&at, &c, ip)).filter(|_| rx!(r"^urn:schemas-upnp-org:service:WAN(?:IP|PPP)Connection:[12]$").hit(&kind)) {
                ways.push(Portal { ip: ip.to_owned(), control: to, kind });
            }
        }
        ways.sort_by_key(|w| w.kind.contains("PPP"));
        // Many offer the two kinds of connection and only use one.
        let lives = if ways.len() > 1 { ways.iter().position(|w| w.tell(yard, "GetStatusInfo", &[]).is_ok_and(|d| d.one("NewConnectionStatus").as_deref() == Some("Connected"))) } else { None };
        if ways.is_empty() {
            return Err(t("O roteador não deixa os programas da casa verem as portas dele. O UPnP está desligado, ou ele não tem."));
        }
        Ok(ways.swap_remove(lives.unwrap_or(0)))
    }

    fn of(yard: &dyn Yard) -> Result<Portal, String> {
        let lan = yard.lan();
        let r = router(&lan).ok_or_else(|| t(FAR))?;
        Portal::find(r.door("igd").unwrap_or(""), r.ip(), yard)
    }

    fn tell(&self, yard: &dyn Yard, what: &str, with: &[(&str, &str)]) -> Result<Mark, Trouble> {
        let with: String = with.iter().map(|(k, v)| format!("<{k}>{}</{k}>", safe(v))).collect();
        let kind = &self.kind;
        let body = format!("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:{what} xmlns:u=\"{kind}\">{with}</u:{what}></s:Body></s:Envelope>");
        let head = format!("SOAPAction: \"{kind}#{what}\"");
        let back = yard.ask(&Web { post: Some(("text/xml; charset=\"utf-8\"", &body)), head: Some(&head), ..Web::get(&self.control) }).ok_or_else(|| Trouble(t(QUIET), 0))?;
        let d = xml(&back.body);
        if back.code == 200 && d.all("Fault").is_empty() {
            return Ok(d);
        }
        let code = d.number("errorCode");
        Err(Trouble(
            match code {
                718 => t("Essa porta já está aberta para outro aparelho."),
                725 => t("Este roteador só abre portas sem hora para fechar, e isso eu não faço. Abra pelo painel dele."),
                606 => t("O roteador não deixa programas mudarem isso. Só pelo painel dele."),
                _ if matches!(back.code, 401 | 403) => t("O roteador não deixa programas mudarem isso. Só pelo painel dele."),
                c if c > 0 => tr!("O roteador recusou o pedido ({}).", c),
                _ => t("O roteador recusou o pedido."),
            },
            code,
        ))
    }

    /// The doors that programs opened. What was opened by hand in its panel may not be here.
    fn gaps(&self, yard: &dyn Yard) -> Result<Vec<Gap>, String> {
        let mut l = Vec::new();
        for n in 0..128 {
            let d = match self.tell(yard, "GetGenericPortMappingEntry", &[("NewPortMappingIndex", &format!("{n}"))]) {
                Ok(d) => d,
                Err(e) if n == 0 && e.1 == 0 => return Err(e.0),
                Err(_) => break,
            };
            let said = |k: &str| d.one(k).unwrap_or_default();
            let g = Gap { outside: d.number("NewExternalPort"), kind: if said("NewProtocol") == "UDP" { "UDP" } else { "TCP" }.to_owned(), to: said("NewInternalClient"), why: said("NewPortMappingDescription"), left: d.number("NewLeaseDuration"), from: said("NewRemoteHost") };
            if g.outside > 0 {
                l.push(g);
            }
        }
        Ok(l)
    }

    fn close(&self, g: &Gap, yard: &dyn Yard) -> Result<(), String> {
        Ok(self.tell(yard, "DeletePortMapping", &[("NewRemoteHost", &g.from), ("NewExternalPort", &g.outside.to_string()), ("NewProtocol", &g.kind)]).map(|_| ())?)
    }

    /// For how long is always said: nobody would remember a door that has no hour to close.
    fn open(&self, port: i64, kind: &str, to: &str, seconds: i64, yard: &dyn Yard) -> Result<String, String> {
        if !(1..=65535).contains(&port) || !matches!(kind, "TCP" | "UDP") || !home(to) || !(60..=DAY).contains(&seconds) {
            return Err(t("Essa porta não existe."));
        }
        if to == self.ip {
            return Err(t("Não abro porta para o próprio roteador."));
        }
        let (n, time) = (port.to_string(), seconds.to_string());
        self.tell(yard, "AddPortMapping", &[("NewRemoteHost", ""), ("NewExternalPort", &n), ("NewProtocol", kind), ("NewInternalPort", &n), ("NewInternalClient", to), ("NewEnabled", "1"), ("NewPortMappingDescription", "Box Box"), ("NewLeaseDuration", &time)])?;
        let is = |g: &&Gap| g.outside == port && g.kind == kind;
        let l = self.gaps(yard)?;
        // Some say yes and forget the hour.
        if let Some(g) = l.iter().find(is).filter(|g| g.to == to && g.left <= 0) {
            self.close(g, yard).map_err(|_| t("O roteador abriu sem hora para fechar e não me deixou fechar. Feche agora pelo painel dele."))?;
            return Err(t("O roteador abriu sem hora para fechar, então fechei de novo. Abra pelo painel dele."));
        }
        let head = t(if l.iter().any(|g| is(&g)) { "Porta aberta: " } else { "O roteador aceitou, mas a porta não aparece na lista dele: " });
        let shared = self.tell(yard, "GetExternalIPAddress", &[]).ok().and_then(|d| d.one("NewExternalIPAddress")).is_some_and(|ip| shared(&ip));
        Ok(format!("{head}{port} {kind}.") + &if shared { t(" O seu provedor divide o endereço, então quem está fora ainda pode não conseguir entrar.") } else { String::new() })
    }
}

/// An address inside the page of another one.
fn within(at: &str, to: &str, ip: &str) -> Option<String> {
    if to.contains("://") {
        return own(to, ip);
    }
    let (kind, host, port, path) = pieces(at)?;
    let folder = &path[..=path.split('?').next()?.rfind('/')?];
    own(&format!("{kind}://{host}:{port}{}{to}", if to.starts_with('/') { "" } else { folder }), ip)
}

/// The provider put many houses behind the same address: a door opened here leads nowhere.
fn shared(outside: &str) -> bool {
    outside.parse::<std::net::Ipv4Addr>().is_ok_and(|i| i.is_private() || i.is_loopback() || i.is_link_local() || i.octets()[0] == 100 && (64..128).contains(&i.octets()[1]))
}

fn router(lan: &Lan) -> Option<Thing<'_>> {
    lan.all().into_iter().find(|x| x.kind() == "router" && x.door("igd").is_some())
}

/// "quais portas estão abertas no roteador?"
pub fn lists(all: &str) -> bool {
    rx!("^ (?:(?:pode|por favor|box|me diz|me fala|me mostra|mostra|lista|ve|olha|veja) )*(?:quais|que) portas (?:estao |tem )?abertas?.*(?:roteador|modem|internet).*$").hit(all)
}

pub fn told(yard: &dyn Yard) -> Result<String, String> {
    let l: Vec<String> = Portal::of(yard)?.gaps(yard)?.iter().map(|g| tr!("{} {} para {}", g.outside, g.kind, g.to) + &if g.why.is_empty() { String::new() } else { format!(" ({})", g.why) }).collect();
    Ok(if l.is_empty() { t("Nenhuma aberta por programas da casa. As abertas à mão no painel podem não aparecer.") } else { tr!("Abertas: {}.", l.join(", ")) })
}

/// A door to open or to close, or what has to be asked before. None when it is about something else.
pub fn asked(all: &str, lan: &Lan, yard: &dyn Yard) -> Option<Meant> {
    let m = rx!(r"^ (?:pode )?(abre|abra|abrir|fecha|feche|fechar) (?:a )?porta (\d{1,5})(?: (tcp|udp))?((?: (?:n[ao] (?:meu )?(?:roteador|modem|internet)|p[a-z]* .+))*)(?: agora| ai| por favor)* *$").caps(all)?;
    let says = |s: &str| Some(Meant::Says(t(s)));
    let port = group(&m, 2).parse::<i64>().ok().filter(|p| (1..=65535).contains(p));
    let Some(port) = port else { return says("A porta é um número de 1 a 65535.") };
    let Some(r) = router(lan) else { return says(FAR) };
    let Some(mine) = yard.mine(r.ip()).filter(|m| home(m)) else { return says("Não achei uma rede de casa: confira o cabo ou o Wi-Fi.") };
    let open = group(&m, 1).starts_with("ab");
    let (seconds, to) = match whom(group(&m, 4), &mine, lan) {
        Ok(w) if open => w,
        Err(why) if open => return Some(Meant::Says(why)),
        _ => (0, None),
    };
    Some(Meant::Door(Door { open, port, kind: if group(&m, 3) == "udp" { "UDP" } else { "TCP" }, mine, seconds, to }))
}

type To = Option<(String, String, String, bool)>;

/// For how long and for whom, by the end of the sentence. The error is what to ask back. Without a device of the house in it, it is this
/// computer.
fn whom(tail: &str, mine: &str, lan: &Lan) -> Result<(i64, To), String> {
    let whole = format!(" {} ", tail.trim());
    let (mut tail, mut time) = (whole.clone(), 21600);
    if let Some(m) = rx!(r" por (\d{1,4}|uma?|duas|dois|meia) ?(h|horas?|m|min|minutos?|dias?) ").caps(&whole) {
        let unit = match group(&m, 2).as_bytes().first() {
            Some(b'h') => 3600,
            Some(b'd') => DAY,
            _ => 60,
        };
        time = match group(&m, 1) {
            "meia" => unit / 2,
            n if n.starts_with("um") => unit,
            n if n.starts_with('d') => 2 * unit,
            n => n.parse::<i64>().unwrap_or(0) * unit,
        };
        if !(60..=DAY).contains(&time) {
            return Err(t("Por conversa, abro por até um dia. Por quanto tempo?"));
        }
        tail = whole.replace(group(&m, 0), " ");
    }
    let Some(m) = rx!("^(?: n[ao] (?:meu )?(?:roteador|modem|internet))? p(?:ara|ra|ro|a) (?:(?:o|a|os|as|meu|minha|no|na) )*(.+?)(?: agora| ai| por favor)* $").caps(&tail) else { return Ok((time, None)) };
    let who = group(&m, 1);
    if rx!("^(?:mim|ca|aqui|este (?:pc|computador)|esse (?:pc|computador)|pc|computador|notebook)$").hit(who) {
        return Ok((time, None));
    }
    let l: Vec<Thing> = lan.all().into_iter().filter(|x| x.here() && x.kind() != "router").collect();
    if let Some(x) = named(&l, who, |x| x.title()) {
        let to = (x.ip() != mine).then(|| (x.id().to_owned(), x.ip().to_owned(), x.title(), matches!(x.kind(), "camera" | "maybe")));
        return Ok((time, to));
    }
    let device = words(who).iter().any(|w| rx!(r"^(?:playstation|ps\d|xbox|console|nintendo|switch|videogame|tv|televisao|camera|cameras|celular|telefone|tablet|impressora|servidor|nas|raspberry|notebook|computador|pc)$").hit(w));
    if device { Err(t("Não sei qual é esse aparelho. Diga o nome que aparece em “quem está na minha rede”.")) } else { Ok((time, None)) }
}

fn span(seconds: i64) -> String {
    match seconds {
        s if s >= DAY => tr!("{} dia", s / DAY),
        s if s >= 3600 => format!("{} h", s / 3600),
        s => format!("{} min", (s / 60).max(1)),
    }
}

/// The words of the question, always the same ones.
pub fn warn(d: &Door) -> String {
    let much = match d.port {
        21 => "arquivos",
        22 => "comandos a distância",
        23 => "comandos a distância, sem proteção",
        80 | 8080 => "a página de um aparelho",
        445 => "arquivos do Windows",
        3389 => "a tela do Windows",
        5900 => "a tela do computador",
        554 => "vídeo de câmera",
        8000 | 34567 | 37777 => "câmera ou gravador",
        _ => "",
    };
    let risk = if much.is_empty() { String::new() } else { tr!(" Essa porta costuma servir para {}.", t(much)) };
    let (port, kind, time) = (d.port, d.kind, span(d.seconds));
    match &d.to {
        Some((_, ip, name, cam)) => tr!("Abrir a porta {} {} da internet para outro aparelho da casa: {} ({}). Qualquer pessoa na internet vai poder tentar entrar nele por ela, por {}. Se ele tiver senha fraca, entra.", port, kind, name, ip, time) + &if *cam { t(" Ele é, ou parece, uma câmera: quem entrar vê a sua casa.") } else { String::new() } + &risk,
        None => tr!("Abrir a porta {} {} da internet para este computador ({}). Qualquer pessoa na internet vai poder tentar entrar por ela, por {}.", port, kind, d.mine, time) + &risk,
    }
}

/// Nothing is done here: it becomes a question.
pub fn ask(d: &Door, alone: bool) -> Done {
    if alone {
        return Done::Says(t("Abrir ou fechar porta precisa de um sim seu. Peça quando estiver aqui."));
    }
    let to = |f: fn(&(String, String, String, bool)) -> &String| d.to.as_ref().map_or(Json::Null, |x| text(f(x)));
    let data = map([("port", Json::Number(d.port as f64)), ("kind", text(d.kind)), ("mine", text(&d.mine)), ("seconds", Json::Number(d.seconds as f64)), ("to", to(|x| &x.1)), ("id", to(|x| &x.0))]);
    let ask = if d.open { warn(d) } else { tr!("Fechar a porta {} {} do roteador. O programa que a usa pode parar de receber conexões de fora.", d.port, d.kind) };
    Done::Asks(if d.open { "open" } else { "close" }, data, ask + &t("\nPara fazer, diga “pode fazer”."))
}

/// After the yes of the person, with exactly what the question said.
pub fn sure(open: bool, data: &Json, yard: &dyn Yard) -> Result<String, String> {
    let n = |k: &str| data.get(k).and_then(Json::number).map_or(0, |v| v as i64);
    let (port, kind, to) = (n("port"), data.text("kind"), data.text("to"));
    if !to.is_empty() && yard.lan().find(&data.text("id")).is_none_or(|x| x.ip() != to) {
        return Err(t("Esse aparelho mudou de endereço depois da pergunta. Peça de novo."));
    }
    let p = Portal::of(yard)?;
    if open {
        let to = if to.is_empty() { data.text("mine") } else { to };
        return p.open(port, &kind, &to, n("seconds"), yard);
    }
    let l = p.gaps(yard)?;
    let Some(g) = l.iter().find(|g| g.outside == port && g.kind == kind) else { return Err(t("Essa porta não estava aberta por UPnP.")) };
    p.close(g, yard)?;
    Ok(tr!("Porta fechada: {} {}.", port, kind))
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::yard::tests::{hears, now, ok, Toy};
    use crate::yard::{act, meant, sure as yes, Back};
    use std::cell::RefCell;
    use std::rc::Rc;

    type Kept = Rc<RefCell<Vec<Gap>>>;

    /// A router that was made up. `forgets`: it opens without an hour.
    fn made(forgets: bool) -> (Toy, Kept) {
        let kept = Kept::default();
        let l = kept.clone();
        let yard = Toy::answers(move |q| {
            let x = xml(q.split_once(' ').map_or("", |x| x.1).split_once("] ").map_or("", |x| x.1).as_bytes());
            let said = |k: &str| x.one(k).unwrap_or_default();
            let fault = |n: i64| Some(Back { code: 500, body: format!("<s:Fault><errorCode>{n}</errorCode></s:Fault>").into_bytes() });
            if q.ends_with("/desc.xml") {
                return ok("<root><service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>ctl</controlURL></service><service><serviceType>urn:schemas-upnp-org:service:Layer3Forwarding:1</serviceType><controlURL>/l3</controlURL></service></root>");
            }
            assert!(q.starts_with("http://192.168.0.1:49152/a/ctl [SOAPAction: \"urn:schemas-upnp-org:service:WANIPConnection:1#"), "{q}");
            let mut l = l.borrow_mut();
            if q.contains("#AddPortMapping") {
                l.push(Gap { outside: x.number("NewExternalPort"), kind: said("NewProtocol"), to: said("NewInternalClient"), why: said("NewPortMappingDescription"), left: if forgets { 0 } else { x.number("NewLeaseDuration") }, from: String::new() });
            } else if q.contains("#DeletePortMapping") {
                l.retain(|g| g.outside != x.number("NewExternalPort") || g.kind != said("NewProtocol"));
            } else if q.contains("#GetExternalIPAddress") {
                return ok("<a><NewExternalIPAddress>100.70.1.2</NewExternalIPAddress></a>");
            } else {
                let at = usize::try_from(x.number("NewPortMappingIndex")).unwrap_or(0);
                return l.get(at).map_or_else(|| fault(713), |g| ok(&format!("<a><NewExternalPort>{}</NewExternalPort><NewProtocol>{}</NewProtocol><NewInternalClient>{}</NewInternalClient><NewPortMappingDescription>{}</NewPortMappingDescription><NewLeaseDuration>{}</NewLeaseDuration></a>", g.outside, g.kind, g.to, g.why, g.left)));
            }
            ok("<a/>")
        });
        // The name in the address does not count: it is always the router itself.
        yard.lan.borrow_mut().add("192.168.0.1", "", "router", vec![("igd".to_owned(), text("http://lua.example:49152/a/desc.xml"))]);
        yard.lan.borrow_mut().add("192.168.0.12", "Console da Bia", "tv", Vec::new());
        (yard, kept)
    }

    #[test]
    fn a_door_only_opens_after_the_yes_and_has_an_hour_to_close() {
        let (yard, kept) = made(false);
        assert_eq!(hears(&yard, "quais portas estão abertas no roteador?"), Some(Done::Says("Nenhuma aberta por programas da casa. As abertas à mão no painel podem não aparecer.".to_owned())));
        yard.said.borrow_mut().clear();
        let asks = |what: &str| match hears(&yard, what) {
            Some(Done::Asks(tool, data, ask)) => (tool, data, ask),
            other => panic!("{what}: {other:?}"),
        };
        let (tool, data, ask) = asks("abre a porta 25565 udp para o meu jogo");
        assert_eq!(ask, "Abrir a porta 25565 UDP da internet para este computador (192.168.0.10). Qualquer pessoa na internet vai poder tentar entrar por ela, por 6 h.\nPara fazer, diga “pode fazer”.");
        assert!(kept.borrow().is_empty() && yard.said.borrow().is_empty());
        assert_eq!(yes(tool, &data, &yard), "Porta aberta: 25565 UDP. O seu provedor divide o endereço, então quem está fora ainda pode não conseguir entrar.");
        assert_eq!(*kept.borrow(), [Gap { outside: 25565, kind: "UDP".to_owned(), to: "192.168.0.10".to_owned(), why: "Box Box".to_owned(), left: 21600, from: String::new() }]);
        assert_eq!(hears(&yard, "quais portas estão abertas no roteador?"), Some(Done::Says("Abertas: 25565 UDP para 192.168.0.10 (Box Box).".to_owned())));
        let (tool, data, _) = asks("fecha a porta 25565 udp");
        assert_eq!((yes(tool, &data, &yard), kept.borrow().len()), ("Porta fechada: 25565 UDP.".to_owned(), 0));
        assert_eq!(yes(tool, &data, &yard), "Essa porta não estava aberta por UPnP.");
    }

    #[test]
    fn for_another_device_the_question_says_which_one() {
        let (yard, kept) = made(false);
        let Some(Done::Asks(tool, data, ask)) = hears(&yard, "abre a porta 3074 udp para o console da Bia por 2 horas") else { panic!("it asks") };
        assert!(ask.contains("Console da Bia (192.168.0.12)") && ask.contains("por 2 h."), "{ask}");
        yard.lan.borrow_mut().put("posto-192.168.0.12", "Ip", text("192.168.0.13"));
        assert!(yes(tool, &data, &yard).contains("mudou de endereço") && kept.borrow().is_empty());
        for (said, says) in [("abre a porta 80 para a câmera da garagem", "Não sei qual"), ("abre a porta 80 por 30 dias", "até um dia"), ("abre a porta 70000", "de 1 a 65535")] {
            assert!(matches!(hears(&yard, said), Some(Done::Says(s)) if s.contains(says)), "{said}");
        }
        let m = meant("abre a porta 80", &yard, now()).expect("a door");
        assert!(matches!(act(&m, &yard, true), Done::Says(s) if s.contains("precisa de um sim seu")));
        assert!(matches!(act(&m, &yard, false), Done::Asks(_, _, s) if s.contains("a página de um aparelho")));
        assert_eq!((hears(&yard, "abre a porta"), hears(&yard, "abre a porta da sala")), (None, None));
        assert!(matches!(hears(&Toy::default(), "abre a porta 80"), Some(Done::Says(s)) if s.starts_with("Ainda não conversei")));
    }

    #[test]
    fn a_door_without_an_hour_is_closed_again() {
        let (yard, kept) = made(true);
        let Some(Done::Asks(tool, data, _)) = hears(&yard, "abre a porta 80") else { panic!("it asks") };
        assert_eq!((yes(tool, &data, &yard), kept.borrow().len()), ("O roteador abriu sem hora para fechar, então fechei de novo. Abra pelo painel dele.".to_owned(), 0));
        // What is in the diary could have been changed by somebody: it goes through the same rules.
        for (k, v) in [("mine", text("203.0.113.7")), ("mine", text("192.168.0.1")), ("seconds", Json::Number(0.0)), ("port", Json::Number(0.0)), ("kind", text("X"))] {
            let mut bad = data.clone();
            bad.put(k, v);
            let _ = yes(tool, &bad, &yard);
            assert!(!yard.said.borrow().iter().skip(6).any(|q| q.contains("#AddPortMapping") && k != "seconds" && q.contains("203.0.113.7")) && kept.borrow().is_empty(), "{k}");
        }
        assert!(shared("10.1.1.1") && shared("100.64.0.1") && !shared("203.0.113.7") && !shared(""));
        assert_eq!(within("http://a:80/b/c.xml", "../d", "192.168.0.1").as_deref(), Some("http://192.168.0.1:80/b/../d"));
    }
}
