//! The house in the conversation: Home Assistant, the lights and plugs of the network, the doors of the router and the cameras:
//! src/HomeTalk.cs, src/Yard.cs and what is used of src/Lan.cs. The same rules for the person and for the AI. Nothing is searched for
//! here: only the devices that the person put in, or that the program with the window found, are talked to. What they answer comes
//! from a stranger, and never leads to another address.
use crate::cam::{self, Cam};
use crate::clock::Moment;
use crate::diary::{map, text};
use crate::gate::{self, Door};
use crate::house::{self, House};
use crate::json::Json;
use crate::lamps::{self, Lamp};
use crate::lang::{en, t};
use crate::rx::{group, rx};
use crate::talk::{is_in, list};
use crate::tr;
use boxbox_guarda::text::words;
use std::net::Ipv4Addr;

/// The question about a door or a relay, among what waits for a yes. The same words of the other program.
pub const PLUG: &str = "porta";
pub const TOOLS: [&str; 3] = ["open", "close", "relay"];
const UNTIL: &str = "(?: agora| ai| por favor)* *$";

/// Who has to be recognized by who is asked. The words themselves never come here.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Who<'a> {
    Nobody,
    /// The key of Home Assistant.
    House,
    /// The person and the password of the camera with this number. It only goes hidden.
    Cam(&'a str),
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Web<'a> {
    pub url: &'a str,
    /// What is sent, and of what kind it is.
    pub post: Option<(&'a str, &'a str)>,
    pub head: Option<&'a str>,
    pub who: Who<'a>,
}

impl<'a> Web<'a> {
    pub fn get(url: &'a str) -> Web<'a> {
        Web { url, post: None, head: None, who: Who::Nobody }
    }
}

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Back {
    pub code: u16,
    pub body: Vec<u8>,
}

impl Back {
    pub fn text(&self) -> String {
        String::from_utf8_lossy(&self.body).into_owned()
    }
}

/// What this needs of the computer and of the network of the house.
pub trait Yard {
    /// Empty when it is off.
    fn house(&self) -> House;
    fn lan(&self) -> Lan;
    /// False when it was not written.
    fn edit(&self, change: &dyn Fn(&mut Lan)) -> bool;
    fn cams(&self) -> Vec<Cam>;
    /// The address of this computer in the network of that one.
    fn mine(&self, of: &str) -> Option<String>;
    /// None when nobody answered. A refusal is an answer.
    fn ask(&self, q: &Web) -> Option<Back>;
    /// Bytes there and bytes back. `sized`: four bytes say how many come; without it, one line.
    fn line(&self, ip: &str, port: u16, says: &[u8], sized: bool) -> Option<Vec<u8>>;
    /// The person of a camera, something used only once, and the password mixed with it and with the hour.
    fn proof(&self, cam: &str, created: &str) -> Option<[String; 3]>;
    /// Keeps a photo, and says where.
    fn photo(&self, cam: &Cam, photo: &[u8]) -> Option<String>;
    /// Seconds of the hour of the world.
    fn world(&self) -> i64;
}

/// One that has nothing: a test, and who has no network of the house.
pub struct Nothing;

impl Yard for Nothing {
    fn house(&self) -> House {
        House::default()
    }
    fn lan(&self) -> Lan {
        Lan::default()
    }
    fn edit(&self, _: &dyn Fn(&mut Lan)) -> bool {
        false
    }
    fn cams(&self) -> Vec<Cam> {
        Vec::new()
    }
    fn mine(&self, _: &str) -> Option<String> {
        None
    }
    fn ask(&self, _: &Web) -> Option<Back> {
        None
    }
    fn line(&self, _: &str, _: u16, _: &[u8], _: bool) -> Option<Vec<u8>> {
        None
    }
    fn proof(&self, _: &str, _: &str) -> Option<[String; 3]> {
        None
    }
    fn photo(&self, _: &Cam, _: &[u8]) -> Option<String> {
        None
    }
    fn world(&self) -> i64 {
        0
    }
}

// ---- the addresses

/// Only this computer and the private ranges. An address of the internet is never one of the house.
pub fn home(host: &str) -> bool {
    host.parse::<Ipv4Addr>().is_ok_and(|i| i.is_private() || i.is_loopback())
}

/// The pieces of an address: how it is talked to, who, the port and the path.
pub fn pieces(url: &str) -> Option<(&str, &str, u16, &str)> {
    let m = rx!(r#"^(https?)://([^/?#:@\s"\\]+)(?::(\d{1,5}))?([/?][^\s#"\\<>]*)?(?:#\S*)?$"#).caps(url.trim())?;
    let (kind, port) = (group(&m, 1), group(&m, 3));
    let port = if port.is_empty() { if kind == "https" { 443 } else { 80 } } else { port.parse().ok().filter(|p| *p > 0)? };
    let path = m.get(4).map_or("/", |p| p.as_str());
    Some((m.get(1)?.as_str(), m.get(2)?.as_str(), port, path))
}

/// An address that the device gave, always read as being in the device itself: the name in it does not count.
pub fn own(url: &str, ip: &str) -> Option<String> {
    let (kind, _, port, path) = pieces(url).filter(|_| home(ip) && url.len() <= 2048)?;
    let path = if path.starts_with('?') { format!("/{path}") } else { path.to_owned() };
    Some(format!("{kind}://{ip}:{port}{path}"))
}

/// A name that somebody else wrote, ready for one line.
pub fn clean(s: &str) -> Option<String> {
    let s = s.replace(|c: char| c.is_control() || matches!(c, '<' | '>' | '\u{200b}'..='\u{200f}' | '\u{202a}'..='\u{202e}' | '\u{2066}'..='\u{2069}' | '\u{feff}'), " ");
    let s = s.split_whitespace().collect::<Vec<_>>().join(" ");
    let brief: String = s.chars().take(80).collect();
    (!s.is_empty()).then(|| if brief == s { s } else { format!("{}…", brief.trim()) })
}

// ---- what they write

/// A mark of XML, whatever its prefix: each brand uses its own.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Mark {
    pub name: String,
    pub has: Vec<(String, String)>,
    pub says: String,
    pub kids: Vec<Mark>,
}

fn bare(name: &str) -> &str {
    name.rsplit(':').next().unwrap_or(name)
}

fn plain(s: &str) -> String {
    rx!("&(lt|gt|quot|apos|amp|#([0-9]{1,7})|#x([0-9A-Fa-f]{1,6}));").change(s, |m| match group(m, 1) {
        "lt" => "<".to_owned(),
        "gt" => ">".to_owned(),
        "quot" => "\"".to_owned(),
        "apos" => "'".to_owned(),
        "amp" => "&".to_owned(),
        _ => group(m, 2).parse().ok().or_else(|| u32::from_str_radix(group(m, 3), 16).ok()).and_then(char::from_u32).map_or(String::new(), String::from),
    })
}

/// Text inside a mark.
pub fn safe(s: &str) -> String {
    s.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;").replace('"', "&quot;").replace('\'', "&apos;")
}

/// Empty when it is not XML, when it brings definitions of its own or when it is too deep.
pub fn xml(b: &[u8]) -> Mark {
    let s = String::from_utf8_lossy(b);
    if b.len() > 1 << 20 || s.contains("<!DOCTYPE") || s.contains("<!ENTITY") {
        return Mark::default();
    }
    let mut open = vec![Mark::default()];
    let mut at = 0;
    for m in rx!(r#"<!--(?s:.*?)-->|<\?(?s:.*?)\?>|<!\[CDATA\[(?s:(.*?))\]\]>|<(/?)([\w:.\-]+)((?:\s+[\w:.\-]+\s*=\s*(?:"[^"]*"|'[^']*'))*)\s*(/?)>"#).all(&s) {
        let Some(all) = m.get(0) else { continue };
        let Some(top) = open.last_mut() else { return Mark::default() };
        top.says += &plain(&s[at..all.start()]);
        at = all.end();
        if let Some(raw) = m.get(1) {
            top.says += raw.as_str();
        } else if group(&m, 3).is_empty() {
        } else if group(&m, 2) == "/" {
            let Some(done) = open.pop().filter(|d| d.name == bare(group(&m, 3))) else { return Mark::default() };
            let Some(up) = open.last_mut() else { return Mark::default() };
            up.kids.push(done);
        } else {
            let has = rx!(r#"([\w:.\-]+)\s*=\s*(?:"([^"]*)"|'([^']*)')"#).all(group(&m, 4)).iter().map(|a| (bare(group(a, 1)).to_owned(), plain(&(group(a, 2).to_owned() + group(a, 3))))).collect();
            let new = Mark { name: bare(group(&m, 3)).to_owned(), has, ..Mark::default() };
            if group(&m, 5) == "/" {
                top.kids.push(new);
            } else if open.len() > 48 {
                return Mark::default();
            } else {
                open.push(new);
            }
        }
    }
    if open.len() == 1 { open.remove(0) } else { Mark::default() }
}

impl Mark {
    /// Every one with this name, at any depth.
    pub fn all(&self, name: &str) -> Vec<&Mark> {
        self.kids.iter().flat_map(|k| (k.name == name).then_some(k).into_iter().chain(k.all(name))).collect()
    }

    fn told(&self) -> String {
        self.kids.iter().fold(self.says.clone(), |s, k| s + &k.told())
    }

    /// What the first one with this name says.
    pub fn one(&self, name: &str) -> Option<String> {
        self.all(name).first().and_then(|m| clean(&m.told()))
    }

    /// The same, as it came: an address may be long.
    pub fn raw(&self, name: &str) -> Option<String> {
        self.all(name).first().map(|m| m.told().trim().to_owned()).filter(|s| !s.is_empty())
    }

    pub fn number(&self, name: &str) -> i64 {
        self.one(name).and_then(|s| s.parse().ok()).unwrap_or(0)
    }

    pub fn attribute(&self, name: &str) -> &str {
        self.has.iter().find(|h| h.0 == name).map_or("", |h| &h.1)
    }
}

// ---- who is in the house

/// The devices, in rede.json: the same file of the program with the window. What this does not know stays there as it was.
#[derive(Debug, Clone, PartialEq)]
pub struct Lan(pub Json);

impl Default for Lan {
    fn default() -> Lan {
        Lan(map([("All", Json::List(Vec::new()))]))
    }
}

#[derive(Debug, Clone, Copy)]
pub struct Thing<'a>(pub &'a Json);

/// In the order that they are told.
const KINDS: [(&str, &str); 14] = [("router", "Roteador"), ("computer", "Computador"), ("camera", "Câmera"), ("maybe", "Talvez câmera"), ("tv", "TV ou caixa de TV"), ("speaker", "Caixa de som"), ("echo", "Echo"), ("amazon", "Amazon"), ("printer", "Impressora"), ("hub", "Central da casa"), ("light", "Luz"), ("plug", "Tomada ou relé"), ("gadget", "Acessório"), ("apple", "Apple")];

impl<'a> Thing<'a> {
    fn said(self, name: &str) -> Option<&'a str> {
        self.0.get(name).and_then(Json::str).filter(|s| !s.is_empty())
    }
    pub fn id(self) -> &'a str {
        self.said("Id").unwrap_or("")
    }
    pub fn ip(self) -> &'a str {
        self.said("Ip").unwrap_or("")
    }
    pub fn kind(self) -> &'a str {
        self.said("Kind").unwrap_or("")
    }
    pub fn title(self) -> String {
        let named = ["Nick", "Name", "Model"].iter().find_map(|n| self.said(n));
        named.map_or_else(|| self.said("Brand").map_or_else(|| t("Não identificado"), |b| tr!("Aparelho {}", b)), str::to_owned)
    }
    pub fn door(self, kind: &str) -> Option<&'a str> {
        self.0.get("Doors")?.get(kind)?.str()
    }
    pub fn doors(self) -> &'a [(String, Json)] {
        match self.0.get("Doors") {
            Some(Json::Map(l)) => l,
            _ => &[],
        }
    }
    pub fn here(self) -> bool {
        self.0.flag("Here") == Some(true)
    }
    /// The person said that this relay is not a gate.
    pub fn sure(self) -> bool {
        self.0.flag("Sure") == Some(true)
    }
    fn told(self) -> String {
        let named = self.said("Nick").or(self.said("Name")).is_some();
        let kind = KINDS.iter().find(|k| k.0 == self.kind()).map(|k| k.1);
        self.title() + &kind.filter(|_| !named).map_or(String::new(), |k| format!(" ({})", t(k)))
    }
    fn order(self) -> usize {
        KINDS.iter().position(|k| k.0 == self.kind()).unwrap_or(99)
    }
}

impl Lan {
    pub fn read(s: &str) -> Option<Lan> {
        Json::read(s.trim_start_matches('\u{feff}')).filter(|j| matches!(j, Json::Map(_))).map(Lan)
    }

    pub fn all(&self) -> Vec<Thing<'_>> {
        self.0.get("All").map_or(&[][..], Json::list).iter().map(Thing).collect()
    }

    pub fn find(&self, id: &str) -> Option<Thing<'_>> {
        self.all().into_iter().find(|t| t.id() == id && !id.is_empty())
    }

    /// Puts something in one of them. False when it is not there.
    pub fn put(&mut self, id: &str, name: &str, value: Json) -> bool {
        let found = self.0.list_mut("All").iter_mut().find(|x| Thing(x).id() == id);
        found.map(|x| x.put(name, value)).is_some()
    }

    /// One that the person put in, by its address. The one that was there before leaves.
    pub fn add(&mut self, ip: &str, name: &str, kind: &str, doors: Vec<(String, Json)>) {
        let l = self.0.list_mut("All");
        let known = l.iter().position(|x| Thing(x).ip() == ip);
        let mut new = known.map_or_else(|| map([("Id", text(&format!("posto-{ip}"))), ("Ip", text(ip)), ("Open", Json::List(Vec::new()))]), |i| l.remove(i));
        new.put("Kind", text(kind));
        new.put("Here", Json::Bool(true));
        new.put("Sure", Json::Bool(false));
        new.put("Doors", Json::Map(doors));
        if !name.is_empty() {
            new.put("Nick", text(name));
        }
        l.push(new);
    }

    /// False when it was not there.
    pub fn drop(&mut self, ip: &str) -> bool {
        let l = self.0.list_mut("All");
        let had = l.len();
        l.retain(|x| Thing(x).ip() != ip);
        l.len() < had
    }
}

/// The one whose name has all these words. More than one, and none is chosen.
pub fn named<'t, T>(l: &'t [T], said: &str, name: impl Fn(&T) -> String) -> Option<&'t T> {
    let mut w = words(said);
    w.retain(|x| !is_in(x, "a o as os da do das dos de no na meu minha camera cameras tv televisao"));
    if w.is_empty() {
        return if let [one] = l { Some(one) } else { None };
    }
    let mut f = l.iter().filter(|x| {
        let n = words(&name(x));
        w.iter().all(|y| n.contains(y))
    });
    f.next().filter(|_| f.next().is_none())
}

// ---- the sentence

#[derive(Debug, Clone, PartialEq)]
pub enum Meant {
    Says(String),
    House(house::Act),
    Lamp(Lamp),
    /// Which doors of the router are open.
    Doors,
    Door(Door),
    /// A photo of the camera with this number.
    Cam(String),
}

/// What there is to say, or a question that waits for a yes: which tool, with what, and the words of the question.
#[derive(Debug, Clone, PartialEq)]
pub enum Done {
    Says(String),
    Asks(&'static str, Json, String),
}

/// What becomes of a sentence, out of its groups.
type Turns<'a> = &'a dyn Fn(&dyn Fn(usize) -> String) -> String;

/// The same requests in English, turned into the ones that the rules know.
fn turned(all: &str) -> String {
    let please = "^ (?:please |can you )?";
    let r = |p: &str, s: &str, by: Turns| crate::rx::Rx::new(p).change(s, |m| by(&|i| group(m, i).to_owned()));
    let mut s = r(&format!("{please}(?:what (?:s|is) |how (?:s|is) )?the (temperature|humidity) (?:in|of|at) (?:the )?"), all, &|g| format!(" {} ", if g(1) == "humidity" { "umidade" } else { "temperatura" }));
    s = r(&format!("{please}turn (on|off) (?:the |my )?(.+?)(?: please| now)* $"), &s, &|g| format!(" {} {} ", if g(1) == "on" { "liga" } else { "desliga" }, g(2)));
    s = r(&format!(r"{please}set (?:the |my )?(.+?) (?:to|at) (\d+)(?: percent| degrees)? $"), &s, &|g| format!(" coloca {} em {} ", g(1), g(2)));
    s = r(&format!("{please}(?:who|what) (?:s|is|are)? ?(?:on|connected to|using) (?:my |the )?(?:network|wifi|wi fi) $"), &s, &|_| " quem esta na minha rede ".to_owned());
    s = r(&format!("{please}(?:open|show|show me) (?:my |the )?(.+?) camera $"), &s, &|g| format!(" abre a camera {} ", g(1)));
    s = r(&format!(r"{please}open port (\d+)(?: (tcp|udp))?(?: for (?!\d|an? hour|a day)(?:the |my )?(.+?))?(?: for (\d+|an?|one) (hour|minute|day)s?)?(?: please| now)* $"), &s, &|g| {
        let to = if g(3).is_empty() { String::new() } else { format!(" para {}", g(3)) };
        let n = if g(4).starts_with('a') || g(4) == "one" { "1".to_owned() } else { g(4) };
        let time = if n.is_empty() { String::new() } else { format!(" por {n} {}", match g(5).as_str() { "hour" => "horas", "day" => "dias", _ => "minutos" }) };
        format!(" abre a porta {} {}{to}{time} ", g(1), g(2))
    });
    s = r(&format!(r"{please}close port (\d+)(?: (tcp|udp))? $"), &s, &|g| format!(" fecha a porta {} {} ", g(1), g(2)));
    s = r(&format!("{please}(?:what|which) ports are open (?:on|in) (?:my |the )?router $"), &s, &|_| " quais portas estao abertas no roteador ".to_owned());
    // "open the curtain" is of the house, and a program with that name was already answered by others.
    s = r("^ (open|close) (?:the |my )?(.+) $", &s, &|g| format!(" {} {} ", if g(1) == "open" { "abre" } else { "fecha" }, g(2)));
    rx!(" +").swap(&s, " ")
}

/// What the sentence asks of the house, or None when it is about something else. Nobody is called to know it.
pub fn meant(what: &str, yard: &dyn Yard, now: Moment) -> Option<Meant> {
    let mut all = format!(" {} ", words(what).join(" "));
    if en() {
        all = turned(&all);
    }
    let house = yard.house();
    if let Some(act) = house.meant(&all) {
        return Some(act);
    }
    let lan = yard.lan();
    if gate::lists(&all) {
        return Some(Meant::Doors);
    }
    gate::asked(&all, &lan, yard).or_else(|| who(&all, &lan, now)).or_else(|| camera(&all, yard)).or_else(|| lamps::asked(&all, &lan).map(Meant::Lamp))
}

fn who(all: &str, lan: &Lan, now: Moment) -> Option<Meant> {
    const ASK: &str = "^ (?:(?:pode|por favor|box|me diz|me fala|me mostra|mostra|lista|ve|olha|veja) )*";
    let hit = |p: &str| crate::rx::Rx::new(&format!("{ASK}{p}{UNTIL}")).hit(all);
    let cams = hit(r"(?:quais|quantas|tem|que)? ?cameras (?:eu )?(?:tem|tenho|estao|ha|na|no)\b.*(?:rede|wi ?fi|casa)");
    let tvs = hit(r"(?:quais|que) (?:sao )?(?:as )?(?:minhas )?(?:tvs|televisoes|smart tvs?)\b.*");
    let echo = hit(r"(?:quais|que) (?:sao )?(?:as |os )?(?:minhas |meus )?(?:alexas?|echos?)\b.*");
    let anybody = hit("(?:quem|quais aparelhos|quantos aparelhos|quais dispositivos|quantos dispositivos|o que|que aparelhos)(?: que)? (?:e |esta |estao |ta |tao |tem |ha |usa |usando )*(?:conectad[oa]s? |ligad[oa]s? |usando )?(?:n[ao]|a|o|em) ?(?:minha |meu )?(?:rede|wi ?fi|internet)(?: de casa| da casa)?");
    let fresh = hit("(?:tem )?(?:algum )?(?:aparelho|dispositivo|alguem) (?:novo|estranho|diferente|desconhecido) (?:n[ao]) (?:minha |meu )?(?:rede|wi ?fi)");
    if !(cams || tvs || echo || anybody || fresh) {
        return None;
    }
    let mut l = lan.all();
    let Some(when) = lan.0.get("When").and_then(Json::str).and_then(Moment::stamped) else {
        let own: Vec<String> = l.iter().map(|t| t.told()).collect();
        let head = t("Por aqui eu não procuro quem está na sua rede.");
        return Some(Meant::Says(head + " " + &if own.is_empty() { t("Para colocar uma luz, uma tomada ou uma câmera, veja boxbox-linha casa ajuda.") } else { tr!("Os que você colocou: {}.", list(&own)) }));
    };
    l.retain(|x| if fresh { x.0.flag("New") == Some(true) } else { x.here() && if cams { matches!(x.kind(), "camera" | "maybe") } else if tvs { x.kind() == "tv" } else { !echo || matches!(x.kind(), "echo" | "amazon") } });
    let looked = tr!(" Olhei {}.", crate::talk::lower(&crate::clock::when(when, now)));
    if l.is_empty() {
        return Some(Meant::Says(t(if fresh { "Nenhum aparelho novo." } else { "Não vi nenhum." }) + &looked));
    }
    l.sort_by_key(|x| x.order());
    let mut names: Vec<String> = l.iter().map(|x| x.told()).collect();
    if names.len() > 15 {
        let more = names.len() - 15;
        names.truncate(15);
        names.push(tr!("e mais {}", more));
    }
    Some(Meant::Says(tr!("{} {}: {}.", l.len(), t(if l.len() == 1 { "aparelho" } else { "aparelhos" }), names.join(", ")) + &looked))
}

fn camera(all: &str, yard: &dyn Yard) -> Option<Meant> {
    if !all.contains(" camera") {
        return None;
    }
    if rx!("^ (?:o que|que|oq) (?:as |a )?cameras? .*(?:viu|viram|gravou|gravaram|pegou|pegaram) |^ (?:pode )?(?:fica de olho|vigia|vigie|vigiar) .*cameras? |^ (?:pode )?(?:para|pare|parar) de (?:vigiar|olhar) .*cameras? |^ (?:teve|houve|tem) (?:alguma )?(?:ocorrencia|movimento) nas? cameras? ").hit(all) {
        return Some(Meant::Says(t("Vigiar as câmeras e guardar o que elas viram ainda é só no Box Box para Windows. Aqui eu tiro uma foto: “mostra a câmera do portão”.")));
    }
    let m = crate::rx::Rx::new(&format!("^ (?:(?:pode|por favor|box|me diz|me fala|me mostra|mostra|lista|ve|olha|veja|tira|uma|foto|da|de) )*(?:abre|abra|abrir|ver|quero ver|mostra|olha)? ?(?:a |as |minhas? )*cameras?(?: (?:d[aeo]s? )?(.+?))?{UNTIL}")).caps(all)?;
    let (cams, about) = (yard.cams(), group(&m, 1));
    if cams.is_empty() {
        return Some(Meant::Says(t("Você ainda não colocou nenhuma câmera aqui. Para colocar: boxbox-linha casa camera <endereço> <nome>.")));
    }
    Some(named(&cams, about, |c| c.name.clone()).map_or_else(|| Meant::Says(tr!("Qual câmera? Tem {}.", list(&cams.iter().map(|c| c.name.clone()).collect::<Vec<_>>()))), |c| Meant::Cam(c.id.clone())))
}

/// Does what was asked. `alone`: there is nobody to say yes.
pub fn act(what: &Meant, yard: &dyn Yard, alone: bool) -> Done {
    Done::Says(match what {
        Meant::Says(s) => s.clone(),
        Meant::House(a) => a.run(yard),
        Meant::Lamp(l) => return lamps::act(l, yard, alone),
        Meant::Doors => gate::told(yard).unwrap_or_else(|why| why),
        Meant::Door(d) => return gate::ask(d, alone),
        Meant::Cam(id) => match yard.cams().iter().find(|c| c.id == *id) {
            Some(c) => cam::photo(c, yard).unwrap_or_else(|why| why),
            None => t("A câmera não respondeu."),
        },
    })
}

/// After the yes of the person, with exactly what the question said.
pub fn sure(tool: &str, data: &Json, yard: &dyn Yard) -> String {
    match tool {
        "relay" => lamps::sure(data, yard),
        _ => gate::sure(tool == "open", data, yard).unwrap_or_else(|why| why),
    }
}

/// Only a question: nothing changes in the house because of it.
pub fn only(ask: &str) -> bool {
    rx!("^(?:quem|quais|quantos|quantas|o que|oq|que|teve|houve|tem) ").hit(&words(ask).join(" "))
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;
    use std::cell::RefCell;

    /// A house that was made up: what it answers, and what it was asked.
    #[derive(Default)]
    pub(crate) struct Toy {
        pub house: House,
        pub lan: RefCell<Lan>,
        pub cams: Vec<Cam>,
        pub said: RefCell<Vec<String>>,
        #[allow(clippy::type_complexity)]
        pub back: Option<Box<dyn Fn(&str) -> Option<Back>>>,
    }

    impl Toy {
        pub(crate) fn answers(back: impl Fn(&str) -> Option<Back> + 'static) -> Toy {
            Toy { back: Some(Box::new(back)), ..Toy::default() }
        }
        fn says(&self, what: String) -> Option<Back> {
            let back = self.back.as_ref().and_then(|b| b(&what));
            self.said.borrow_mut().push(what);
            back
        }
    }

    impl Yard for Toy {
        fn house(&self) -> House {
            self.house.clone()
        }
        fn lan(&self) -> Lan {
            self.lan.borrow().clone()
        }
        fn edit(&self, change: &dyn Fn(&mut Lan)) -> bool {
            change(&mut self.lan.borrow_mut());
            true
        }
        fn cams(&self) -> Vec<Cam> {
            self.cams.clone()
        }
        fn mine(&self, _: &str) -> Option<String> {
            Some("192.168.0.10".to_owned())
        }
        fn ask(&self, q: &Web) -> Option<Back> {
            self.says(format!("{}{} {}", q.url, q.head.map_or(String::new(), |h| format!(" [{h}]")), q.post.map_or("", |p| p.1)).trim().to_owned())
        }
        fn line(&self, ip: &str, port: u16, says: &[u8], sized: bool) -> Option<Vec<u8>> {
            self.says(format!("{ip}:{port} {}", if sized { lamps::bare(&says[4..]) } else { String::from_utf8_lossy(says).trim().to_owned() })).map(|b| b.body)
        }
        fn proof(&self, _: &str, created: &str) -> Option<[String; 3]> {
            Some(["lia".to_owned(), "bg==".to_owned(), format!("prova {created}")])
        }
        fn photo(&self, cam: &Cam, _: &[u8]) -> Option<String> {
            Some(format!("{}.jpg", cam.name))
        }
        fn world(&self) -> i64 {
            0
        }
    }

    pub(crate) fn ok(body: &str) -> Option<Back> {
        Some(Back { code: 200, body: body.as_bytes().to_vec() })
    }

    pub(crate) fn now() -> Moment {
        Moment::new(2026, 5, 20, 12, 0).expect("a day")
    }

    pub(crate) fn hears(yard: &Toy, what: &str) -> Option<Done> {
        meant(what, yard, now()).map(|m| act(&m, yard, false))
    }

    #[test]
    fn an_address_of_the_house_never_leads_out_of_it() {
        assert!(home("192.168.0.7") && home("127.0.0.1") && home("172.31.0.1") && !home("172.32.0.1") && !home("203.0.113.7") && !home("lua.example"));
        assert_eq!(own("http://203.0.113.7:49152/desc.xml?a=1", "192.168.0.1").as_deref(), Some("http://192.168.0.1:49152/desc.xml?a=1"));
        assert_eq!(own("https://lua.example", "10.0.0.2").as_deref(), Some("https://10.0.0.2:443/"));
        for bad in ["ftp://192.168.0.1/a", "http://192.168.0.1:0/", "http://192.168.0.1:99999/", "http://lia@192.168.0.1/", "http://a b/", "", "http://192.168.0.1/\"\nurl"] {
            assert_eq!(own(bad, "192.168.0.1"), None, "{bad}");
        }
        assert_eq!(own("http://192.168.0.1/", "203.0.113.7"), None);
    }

    #[test]
    fn what_a_device_writes_is_read_with_care() {
        let x = xml(b"<?xml version=\"1.0\"?><s:a xmlns:s='u'><!-- <b/> --><s:b k=\"1 &amp; 2\"> Lua &lt;torta&gt;\n</s:b><c/><d><b><![CDATA[<x>]]></b></d></s:a>");
        assert_eq!((x.one("b").as_deref(), x.all("b").len(), x.all("b")[0].attribute("k"), x.all("b")[1].says.as_str()), (Some("Lua torta"), 2, "1 & 2", "<x>"));
        for bad in ["<!DOCTYPE a [<!ENTITY b \"c\">]><a>&b;</a>", "<a><b></a>", "<a>", "</a>", &"<a>".repeat(60)] {
            assert_eq!(xml(bad.as_bytes()), Mark::default(), "{bad}");
        }
        assert_eq!((clean(" a\u{202e}\n<b> "), clean(" \u{7} "), clean(&"á".repeat(90)).map(|s| s.chars().count())), (Some("a b".to_owned()), None, Some(81)));
    }

    #[test]
    fn who_is_here_and_nothing_is_searched_for() {
        let yard = Toy::default();
        let says = |what: &str| match hears(&yard, what) {
            Some(Done::Says(s)) => s,
            other => format!("{other:?}"),
        };
        assert!(says("quem está na minha rede?").starts_with("Por aqui eu não procuro"));
        yard.lan.borrow_mut().add("192.168.0.31", "Cozinha", "echo", Vec::new());
        assert!(says("quem está na minha rede?").ends_with("Os que você colocou: Cozinha."));
        yard.lan.borrow_mut().add("192.168.0.1", "", "router", Vec::new());
        yard.lan.borrow_mut().0.put("When", text("2026-05-20 11:50:00"));
        for s in ["quem está na minha rede?", "quem tá no meu wifi", "quais aparelhos estão conectados na rede"] {
            let said = says(s);
            assert!(said.starts_with("2 aparelhos: Não identificado (Roteador), Cozinha. Olhei "), "{s}: {said}");
        }
        assert!(says("quais são minhas alexas").starts_with("1 aparelho: Cozinha.") && says("tem algum aparelho novo na minha rede").starts_with("Nenhum aparelho novo."));
        for other in ["abre o Spotify", "liga o computador da sala", "aumenta o volume", "coloca uma música", "quem ganhou o jogo ontem", "me avisa quando o dólar passar de 6"] {
            assert_eq!(hears(&yard, other), None, "{other}");
        }
        assert!(yard.said.borrow().is_empty() && only("quem está na minha rede") && !only("abre a porta 80"));
    }

    #[test]
    fn the_cameras_by_their_names() {
        let mut yard = Toy::default();
        assert!(matches!(hears(&yard, "mostra a câmera do portão"), Some(Done::Says(s)) if s.starts_with("Você ainda não colocou")));
        yard.cams = ["Portão", "Quintal"].map(|n| Cam { id: n.to_owned(), name: n.to_owned(), ..Cam::default() }).to_vec();
        assert_eq!(meant("mostra a câmera do portão", &yard, now()), Some(Meant::Cam("Portão".to_owned())));
        assert_eq!(hears(&yard, "abre a câmera da garagem"), Some(Done::Says("Qual câmera? Tem Portão e Quintal.".to_owned())));
        assert!(matches!(hears(&yard, "o que a câmera do portão viu"), Some(Done::Says(s)) if s.starts_with("Vigiar as câmeras")));
    }

    #[test]
    fn the_same_in_english() {
        for (said, turns) in [("turn off the hall light please", " desliga hall light "), ("set the lamp to 40 percent", " coloca lamp em 40 "), ("who is on my network", " quem esta na minha rede "), ("open port 3074 udp for the console for 2 hours", " abre a porta 3074 udp para console por 2 horas "), ("open port 80 for an hour", " abre a porta 80 por 1 horas "), ("close port 80", " fecha a porta 80 "), ("what's the temperature in the kitchen", " temperatura kitchen ")] {
            assert_eq!(turned(&format!(" {} ", words(said).join(" "))), turns, "{said}");
        }
    }
}
