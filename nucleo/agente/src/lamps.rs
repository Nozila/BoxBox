//! Accessories that answer to anybody in the house, by the way that their makers document: `Smart` of src/Smart.cs. Shelly, WLED,
//! Tasmota, Yeelight and the old plugs of TP-Link. The ones that only answer to the account of the maker, or to who pressed a button,
//! stay out.
use crate::diary::{map, text};
use crate::json::Json;
use crate::lang::t;
use crate::rx::{group, rx, Rx};
use crate::talk::is_in;
use crate::tr;
use crate::yard::{named, Done, Lan, Thing, Web, Yard};
use boxbox_guarda::text::{plain, words};

pub const WAYS: [&str; 5] = ["shelly", "wled", "tasmota", "yeelight", "kasa"];
pub(crate) const QUIET: &str = "O aparelho não respondeu. Ele está ligado?";
pub(crate) const NOT: &str = "O aparelho recusou o pedido.";
pub(crate) const SHUT: &str = "Portões, portas, fechaduras e alarmes ficam de fora do Box Box, por segurança. Use o aplicativo do aparelho.";

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Lamp {
    pub thing: String,
    pub name: String,
    pub on: bool,
    /// From 1 to 100. None leaves it as it is.
    pub bright: Option<i64>,
}

pub fn way(x: Thing) -> Option<&'static str> {
    WAYS.into_iter().find(|w| x.door(w).is_some())
}

/// A relay can be the button of a gate. What closes the house stays out, whatever plug it hangs from.
fn guards(x: Thing) -> bool {
    matches!(way(x), Some("shelly" | "tasmota" | "kasa")) && crate::house::guards("switch.", &x.title())
}

/// A relay whose name does not say what it turns on. It waits for one yes of the person, that is kept with it.
fn vague(x: Thing) -> bool {
    !x.sure() && x.kind() != "light" && matches!(way(x), Some("shelly" | "tasmota" | "kasa")) && !guards(x) && !rx!(r"\b(?:luz|luzes|lampadas?|luminarias?|lustre|spots?|refletor|abajur|leds?|fita|pisca|arvore|lights?|lamps?|bulb|tomadas?|plug|outlet|ventilador|exaustor|fan|heater|aquecedor|chuveiro|cafeteira|coffee|chaleira|geladeira|freezer|fogao|forno|micro ?ondas|maquina|lavadora|secadora|tv|televisao|som|radio|caixa|computador|pc|monitor|impressora|roteador|carregador|charger|bomba|irrigacao|aquario|ar condicionado|umidificador)\b").hit(&plain(&x.title()).replace(['_', '-'], " "))
}

fn unsure(x: Thing) -> String {
    tr!("{}: o nome desse relé não diz o que ele liga, e um relé pode ser o botão de um portão.", x.title())
}

pub fn asked(all: &str, lan: &Lan) -> Option<Lamp> {
    let m = rx!(r"^ (?:pode )?(liga|ligue|acende|acenda|desliga|desligue|apaga|apague|coloca|coloque|poe|deixa) (?:a |o )?(.+?)(?: (?:em|a) (\d{1,3})(?: por cento)?)?(?: agora| ai| por favor)* *$").caps(all)?;
    let (verb, who, bright) = (group(&m, 1), group(&m, 2), group(&m, 3).parse::<i64>().ok().map(|b| b.min(100)));
    if rx!("^(?:coloc|poe|deix)").hit(verb) && bright.is_none() || words(who).iter().all(|x| is_in(x, "a o da do de luz lampada tomada")) {
        return None;
    }
    let l: Vec<Thing> = lan.all().into_iter().filter(|x| way(*x).is_some() && x.here()).collect();
    let one = named(&l, who, |x| x.title()).filter(|_| !l.is_empty())?;
    Some(Lamp { thing: one.id().to_owned(), name: one.title(), on: !rx!("^(?:desl|apag)").hit(verb), bright })
}

pub fn act(l: &Lamp, yard: &dyn Yard, alone: bool) -> Done {
    let lan = yard.lan();
    let Some(x) = lan.find(&l.thing) else { return Done::Says(t("Esse aparelho não está mais na lista da rede.")) };
    if !vague(x) {
        return Done::Says(set(x, l, yard).unwrap_or_else(|why| why));
    }
    if alone {
        return Done::Says(unsure(x) + &t(" Peça uma vez quando estiver aqui, para confirmar."));
    }
    let data = map([("id", text(x.id())), ("on", Json::Bool(l.on)), ("bright", Json::Number(l.bright.unwrap_or(-1) as f64))]);
    let does = t(if l.on { "ligo" } else { "desligo" });
    Done::Asks("relay", data, unsure(x) + &tr!(" Se não for, libero esse relé daqui para a frente e {} agora.", does) + &t("\nPara fazer, diga “pode fazer”."))
}

/// The yes to a relay: it is kept, and what was asked is done.
pub fn sure(data: &Json, yard: &dyn Yard) -> String {
    let id = data.text("id");
    if yard.lan().find(&id).is_none() {
        return t("Esse aparelho não está mais na lista da rede.");
    }
    if !yard.edit(&|l| {
        l.put(&id, "Sure", Json::Bool(true));
    }) {
        return t("Não consegui gravar. Tente de novo.");
    }
    let lan = yard.lan();
    let Some(x) = lan.find(&id) else { return t("Esse aparelho não está mais na lista da rede.") };
    let bright = data.get("bright").and_then(Json::number).map(|b| b as i64).filter(|b| *b >= 0);
    set(x, &Lamp { thing: id.clone(), name: x.title(), on: data.flag("on") == Some(true), bright }, yard).unwrap_or_else(|why| why)
}

fn ask(yard: &dyn Yard, x: Thing, path: &str, body: Option<&str>) -> Result<Json, String> {
    let at = x.door("port").map_or_else(|| x.ip().to_owned(), |p| format!("{}:{p}", x.ip()));
    let back = yard.ask(&Web { post: body.map(|b| ("application/json", b)), ..Web::get(&format!("http://{at}{path}")) }).ok_or_else(|| t(QUIET))?;
    match back.code {
        401 => Err(t("Esse aparelho tem senha. Controle ele pelo Home Assistant ou pelo aplicativo da marca.")),
        200..300 => Ok(Json::read(&back.text()).unwrap_or(Json::Null)),
        _ => Err(t(NOT)),
    }
}

/// One line of text there and one back. https://www.yeelight.com/download/Yeelight_Inter-Operation_Spec.pdf
fn bulb(yard: &dyn Yard, x: Thing, what: &str, with: &str) -> Result<(), String> {
    let port = x.door("yeelight").and_then(|p| p.parse().ok()).filter(|p| *p > 0).unwrap_or(55443);
    let back = yard.line(x.ip(), port, format!("{{\"id\":1,\"method\":\"{what}\",\"params\":[{with}]}}\r\n").as_bytes(), false).ok_or_else(|| t(QUIET))?;
    let j = Json::read(&String::from_utf8_lossy(&back)).ok_or_else(|| t(QUIET))?;
    if j.get("error").is_some() { Err(t(NOT)) } else { Ok(()) }
}

/// The old plugs of TP-Link hide the text with each letter of the one before.
pub fn hide(s: &str) -> Vec<u8> {
    let mut k = 171;
    let mut b = u32::try_from(s.len()).unwrap_or(0).to_be_bytes().to_vec();
    b.extend(s.bytes().map(|c| {
        k ^= c;
        k
    }));
    b
}

pub fn bare(b: &[u8]) -> String {
    let mut k = 171;
    let l: Vec<u8> = b.iter().map(|c| c ^ std::mem::replace(&mut k, *c)).collect();
    String::from_utf8_lossy(&l).into_owned()
}

fn kasa(yard: &dyn Yard, x: Thing, what: &str) -> Result<Json, String> {
    let port = x.door("kasa").and_then(|p| p.parse().ok()).filter(|p| *p > 0).unwrap_or(9999);
    yard.line(x.ip(), port, &hide(what), true).and_then(|b| Json::read(&bare(&b))).ok_or_else(|| t(QUIET))
}

fn set(x: Thing, l: &Lamp, yard: &dyn Yard) -> Result<String, String> {
    if guards(x) {
        return Err(t(SHUT));
    }
    let on = l.on && l.bright != Some(0);
    let bright = l.bright.filter(|b| on && *b > 0);
    let word = if on { "on" } else { "off" };
    let more = bright.map_or(String::new(), |b| format!("&brightness={b}"));
    // Only what has light has how much of it: a plug would say yes and do nothing of it.
    let mut dims = true;
    match way(x) {
        Some("wled") => {
            let bri = bright.map_or(String::new(), |b| format!(",\"bri\":{}", (b * 255 / 100).max(1)));
            ask(yard, x, "/json/state", Some(&format!("{{\"on\":{on}{bri}}}")))?;
        }
        Some("shelly") if x.door("shelly") == Some("1") => {
            let j = ask(yard, x, "/status", None)?;
            dims = j.get("relays").is_none_or(|r| r.list().is_empty());
            ask(yard, x, &if dims { format!("/light/0?turn={word}{more}") } else { format!("/relay/0?turn={word}") }, None)?;
        }
        Some("shelly") => {
            let Json::Map(has) = ask(yard, x, "/rpc/Shelly.GetStatus", None)? else { return Err(t(QUIET)) };
            let first = has.iter().find_map(|(k, _)| Rx::new(r"^(switch|light):(\d)$").caps(k).map(|m| (group(&m, 1).to_owned(), group(&m, 2).to_owned())));
            let (kind, n) = first.ok_or_else(|| t("Esse aparelho não aceita isso pela rede."))?;
            dims = kind == "light";
            ask(yard, x, &format!("/rpc/{}.Set?id={n}&on={on}{}", if dims { "Light" } else { "Switch" }, if dims { more.as_str() } else { "" }), None)?;
        }
        Some("tasmota") => {
            dims = false;
            ask(yard, x, &format!("/cm?cmnd=Power%20{word}"), None)?;
        }
        Some("yeelight") => {
            bulb(yard, x, "set_power", &format!("\"{word}\",\"smooth\",400"))?;
            if let Some(b) = bright {
                bulb(yard, x, "set_bright", &format!("{b},\"smooth\",400"))?;
            }
        }
        Some(_) => {
            dims = false;
            let j = kasa(yard, x, &format!("{{\"system\":{{\"set_relay_state\":{{\"state\":{}}}}}}}", i32::from(on)))?;
            if j.get("system").and_then(|s| s.get("set_relay_state")?.get("err_code")?.number()) != Some(0.0) {
                return Err(t(NOT));
            }
        }
        None => return Err(t("Esse aparelho não aceita isso pela rede.")),
    }
    Ok(match bright {
        Some(b) if dims => format!("{}{}{b}%.", l.name, t(" em §at")),
        _ => l.name.clone() + &t(if on { ": ligado." } else { ": desligado." }),
    })
}

/// How something is talked to, by kind of talk, as it is in the list of the network.
pub type Doors = Vec<(String, Json)>;

/// What is at an address that the person gave: its kind, how to talk to it and the name that it gives itself. Only that one is asked.
pub fn learn(ip: &str, port: Option<u16>, yard: &dyn Yard) -> Option<(&'static str, Doors, String)> {
    let at = port.map_or_else(|| ip.to_owned(), |p| format!("{ip}:{p}"));
    let get = |path: &str| yard.ask(&Web::get(&format!("http://{at}{path}"))).filter(|b| b.code == 200).and_then(|b| Json::read(&b.text()));
    let doors = |way: &str, how: &str| {
        let mut l = vec![(way.to_owned(), text(how))];
        l.extend(port.map(|p| ("port".to_owned(), text(&p.to_string()))));
        l
    };
    let name = |j: &Json, k: &str| crate::yard::clean(&j.text(k)).unwrap_or_default();
    if let Some(j) = get("/shelly") {
        let new = j.get("gen").and_then(Json::number).is_some_and(|g| g >= 2.0);
        if new || j.get("type").is_some() {
            return Some(("plug", doors("shelly", if new { "2" } else { "1" }), name(&j, "name")));
        }
    }
    if let Some(j) = get("/json/info").filter(|j| j.text("brand") == "WLED") {
        return Some(("light", doors("wled", "1"), name(&j, "name")));
    }
    if let Some(j) = get("/cm?cmnd=Status") {
        if let Some(s) = j.get("Status") {
            return Some(("plug", doors("tasmota", "1"), name(s, "DeviceName")));
        }
    }
    let bulb_at = port.unwrap_or(55443);
    let says = yard.line(ip, bulb_at, b"{\"id\":1,\"method\":\"get_prop\",\"params\":[\"power\",\"name\"]}\r\n", false);
    if let Some(l) = says.and_then(|b| Json::read(&String::from_utf8_lossy(&b))).and_then(|j| j.get("result").cloned()).filter(|r| !r.list().is_empty()) {
        return Some(("light", vec![("yeelight".to_owned(), text(&bulb_at.to_string()))], l.list().get(1).and_then(Json::str).and_then(crate::yard::clean).unwrap_or_default()));
    }
    let plug = port.unwrap_or(9999);
    let j = yard.line(ip, plug, &hide("{\"system\":{\"get_sysinfo\":{}}}"), true).and_then(|b| Json::read(&bare(&b)))?;
    let info = j.get("system")?.get("get_sysinfo")?;
    Some(("plug", vec![("kasa".to_owned(), text(&plug.to_string()))], name(info, "alias")))
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::yard::tests::{hears, now, ok, Toy};
    use crate::yard::{act as does, meant, sure as yes, Back};

    fn yard(way: &str, how: &str, name: &str, back: impl Fn(&str) -> Option<Back> + 'static) -> Toy {
        let y = Toy::answers(back);
        y.lan.borrow_mut().add("192.168.0.40", name, if matches!(way, "wled" | "yeelight") { "light" } else { "plug" }, vec![(way.to_owned(), text(how))]);
        y
    }

    #[test]
    fn each_maker_is_talked_to_in_its_own_way() {
        let yes_ = |_: &str| ok("{}");
        let gen1 = |q: &str| ok(if q.ends_with("/status") { r#"{"relays":[{"ison":false}]}"# } else { "{}" });
        let gen2 = |q: &str| ok(if q.ends_with("GetStatus") { r#"{"sys":{},"light:0":{"output":true}}"# } else { "{}" });
        let bulb_ = |_: &str| ok("{\"id\":1,\"result\":[\"ok\"]}\r\n");
        let plug = |_: &str| Some(Back { code: 0, body: hide(r#"{"system":{"set_relay_state":{"err_code":0}}}"#)[4..].to_vec() });
        for (y, said, says, last) in [
            (yard("wled", "1", "Fita da sala", yes_), "coloca a fita da sala em 40", "Fita da sala em 40%.", "http://192.168.0.40/json/state {\"on\":true,\"bri\":102}"),
            (yard("shelly", "1", "Tomada do café", gen1), "liga a tomada do café", "Tomada do café: ligado.", "http://192.168.0.40/relay/0?turn=on"),
            (yard("shelly", "2", "Luz do corredor", gen2), "deixa a luz do corredor em 30", "Luz do corredor em 30%.", "http://192.168.0.40/rpc/Light.Set?id=0&on=true&brightness=30"),
            (yard("tasmota", "1", "Ventilador do quarto", yes_), "desliga o ventilador do quarto", "Ventilador do quarto: desligado.", "http://192.168.0.40/cm?cmnd=Power%20off"),
            (yard("yeelight", "55443", "Abajur azul", bulb_), "apaga o abajur azul", "Abajur azul: desligado.", "192.168.0.40:55443 {\"id\":1,\"method\":\"set_power\",\"params\":[\"off\",\"smooth\",400]}"),
            (yard("kasa", "9999", "Luminária", plug), "acende a luminária", "Luminária: ligado.", "192.168.0.40:9999 {\"system\":{\"set_relay_state\":{\"state\":1}}}"),
        ] {
            assert_eq!(hears(&y, said), Some(Done::Says(says.to_owned())), "{said}");
            assert_eq!(y.said.borrow().last().map(String::as_str), Some(last));
        }
        let refuses = yard("tasmota", "1", "Luz azul", |_| Some(Back { code: 401, body: Vec::new() }));
        assert!(matches!(hears(&refuses, "acende a luz azul"), Some(Done::Says(s)) if s.starts_with("Esse aparelho tem senha")));
        assert_eq!(hears(&yard("tasmota", "1", "Luz azul", |_| None), "acende a luz azul"), Some(Done::Says(QUIET.to_owned())));
        assert_eq!((hears(&refuses, "acende a luz verde"), hears(&refuses, "acende a luz"), hears(&refuses, "coloca a luz azul na lista")), (None, None, None));
    }

    #[test]
    fn a_relay_that_may_be_a_gate_waits_for_one_yes() {
        let y = yard("tasmota", "1", "Entrada", |_| ok("{}"));
        let m = meant("liga a entrada", &y, now()).expect("it is a relay");
        assert!(matches!(does(&m, &y, true), Done::Says(s) if s.ends_with("Peça uma vez quando estiver aqui, para confirmar.")));
        let Done::Asks(tool, data, ask) = does(&m, &y, false) else { panic!("it asks") };
        assert!(ask.contains("botão de um portão") && ask.ends_with("“pode fazer”.") && y.said.borrow().is_empty());
        assert_eq!(yes(tool, &data, &y), "Entrada: ligado.");
        // It is not asked again.
        assert_eq!(hears(&y, "desliga a entrada"), Some(Done::Says("Entrada: desligado.".to_owned())));
        let gate = yard("tasmota", "1", "Portão", |_| ok("{}"));
        assert_eq!((hears(&gate, "liga o portão"), gate.said.borrow().len()), (Some(Done::Says(SHUT.to_owned())), 0));
    }

    #[test]
    fn only_the_address_that_was_given_is_asked() {
        assert_eq!((hide("{}"), bare(&hide("Lua Torta")[4..])), (vec![0, 0, 0, 2, 0xD0, 0xAD], "Lua Torta".to_owned()));
        let kind = |back: fn(&str) -> Option<Back>| {
            let y = Toy::answers(back);
            let got = learn("127.0.0.1", Some(8080), &y);
            assert!(y.said.borrow().iter().all(|q| q.contains("127.0.0.1:8080")), "{:?}", y.said.borrow());
            got.map(|(k, d, n)| format!("{k} {} {n}", d[0].0))
        };
        assert_eq!(kind(|q| if q.ends_with("/shelly") { ok(r#"{"gen":3,"name":"Café"}"#) } else { None }).as_deref(), Some("plug shelly Café"));
        assert_eq!(kind(|q| if q.ends_with("/json/info") { ok(r#"{"brand":"WLED","name":"Fita"}"#) } else { ok("<html>") }).as_deref(), Some("light wled Fita"));
        assert_eq!(kind(|q| if q.ends_with("Status") { ok(r#"{"Status":{"DeviceName":"Bomba"}}"#) } else { None }).as_deref(), Some("plug tasmota Bomba"));
        assert_eq!(kind(|q| if q.contains("get_prop") { ok(r#"{"id":1,"result":["on","Abajur"]}"#) } else { None }).as_deref(), Some("light yeelight Abajur"));
        assert_eq!(kind(|q| if q.contains("get_sysinfo") { Some(Back { code: 0, body: hide(r#"{"system":{"get_sysinfo":{"alias":"Som"}}}"#)[4..].to_vec() }) } else { None }).as_deref(), Some("plug kasa Som"));
        assert_eq!(kind(|_| None), None);
    }
}
