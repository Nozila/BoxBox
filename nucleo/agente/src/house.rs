//! The lights and appliances of the house, through the Home Assistant of the person: `House` of src/House.cs. Locks, alarms, gates and
//! garage doors are left out on purpose.
use crate::diary::{map, text};
use crate::json::Json;
use crate::lang::t;
use crate::rx::{group, rx};
use crate::talk::{is_in, list, literal, written};
use crate::tr;
use crate::yard::{Meant, Web, Who, Yard};
use boxbox_guarda::text::{plain, words};

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Gadget {
    pub id: String,
    pub name: String,
}

/// What is in casa.json, the same file of the program with the window.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct House {
    pub address: String,
    pub all: Vec<Gadget>,
}

const KINDS: [&str; 7] = ["light", "switch", "fan", "climate", "cover", "scene", "sensor"];
const NOUNS: [(&str, &str); 6] = [("light", "luz luzes lampada lampadas abajur"), ("fan", "ventilador ventiladores"), ("climate", "ar condicionado aquecedor climatizador"), ("cover", "cortina cortinas persiana persianas"), ("switch", "tomada tomadas"), ("scene", "cena")];
pub(crate) const QUIET: &str = "A casa não respondeu. O Home Assistant está ligado?";
pub(crate) const OTHER: &str = "Quem respondeu nesse endereço não é o Home Assistant.";

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Act {
    /// The service, the numbers of the gadgets with what more goes, and what to say when it is done.
    Do(String, String, String),
    /// What a sensor says now.
    Value(Gadget),
}

impl Gadget {
    fn kind(&self) -> &str {
        self.id.split('.').next().unwrap_or("")
    }
}

/// What closes the house: a gate moved by a plain switch, or by a scene, says so only in its name. A light over the gate is a light.
pub fn guards(id: &str, name: &str) -> bool {
    let said = plain(&format!("{} {name}", id.replace(['_', '.'], " ")));
    rx!(r"^(?:switch|cover|scene)\.").hit(id) && !rx!(r"\b(?:luz|luzes|lampadas?|lights?|lamp)\b").hit(&said) && rx!(r"\b(?:port(?:ao|oes|as?)|garage\w*|garagem|gates?|doors?|fechaduras?|lock|trancas?|trincos?|alarmes?|alarms?|cancelas?)\b").hit(&said)
}

/// Why it did not work.
fn wrong(code: u16) -> String {
    if matches!(code, 401 | 403) { t("O Home Assistant não aceitou a chave.") } else { tr!("O Home Assistant respondeu com erro {}.", code) }
}

fn tell(yard: &dyn Yard, address: &str, path: &str, body: Option<&str>) -> Result<String, String> {
    let url = format!("{}{path}", address.trim_end_matches('/'));
    let back = yard.ask(&Web { post: body.map(|b| ("application/json", b)), who: Who::House, ..Web::get(&url) }).ok_or_else(|| t(QUIET))?;
    if (200..300).contains(&back.code) { Ok(back.text()) } else { Err(wrong(back.code)) }
}

impl House {
    pub fn read(s: &str) -> Option<House> {
        let j = Json::read(s.trim_start_matches('\u{feff}'))?;
        let one = |x: &Json| Gadget { id: x.text("Id"), name: x.text("Name") };
        let all = j.get("All").map_or(&[][..], Json::list).iter().map(one).filter(|g| !g.name.is_empty() && !guards(&g.id, &g.name)).collect();
        Some(House { address: j.text("Address"), all })
    }

    pub fn write(&self) -> String {
        let all = self.all.iter().map(|g| map([("Id", text(&g.id)), ("Name", text(&g.name))])).collect();
        map([("Address", text(&self.address)), ("All", Json::List(all))]).write()
    }

    /// Asks the house what there is. `self`: what was known of it.
    pub fn learn(&self, address: &str, yard: &dyn Yard) -> Result<House, String> {
        let j = Json::read(&tell(yard, address, "/api/states", None)?).ok_or_else(|| t(OTHER))?;
        if !matches!(j, Json::List(_)) {
            return Err(t(OTHER));
        }
        let mut all: Vec<Gadget> = Vec::new();
        for x in j.list() {
            let has = x.get("attributes");
            let said = |k: &str| has.map_or(String::new(), |h| h.text(k));
            let (g, class) = (Gadget { id: x.text("entity_id"), name: said("friendly_name") }, said("device_class"));
            let shut = rx!("garage|gate|door|lock").hit(&class) || guards(&g.id, &g.name);
            let read = g.kind() != "sensor" || matches!(class.as_str(), "temperature" | "humidity");
            if !g.name.is_empty() && KINDS.contains(&g.kind()) && !shut && read && all.len() < 400 && rx!(r"^\w+\.\w+$").hit(&g.id) {
                all.push(g);
            }
        }
        // Right after it starts the list comes empty.
        if all.is_empty() && self.address == address && !self.all.is_empty() {
            return Err(t("A casa respondeu sem nenhum aparelho, então fiquei com a lista de antes. Se ela acabou de ligar, confira de novo daqui a pouco."));
        }
        Ok(House { address: address.to_owned(), all })
    }

    pub fn meant(&self, all: &str) -> Option<Meant> {
        if self.all.is_empty() {
            return None;
        }
        if let Some(m) = rx!("^ (?:qual (?:e )?a |quanto (?:esta|ta) a |como (?:esta|ta) a )?(temperatura|umidade) (?:d[aeo]s? |n[ao] )?(.+?)(?: agora| now| right now)? $").caps(all) {
            let w = words(&format!("{} {}", group(&m, 1), group(&m, 2)));
            let found = self.all.iter().find(|g| {
                let n = words(&g.name);
                let has = |y: &String| n.contains(y) || y == "temperatura" && n.iter().any(|x| x == "temperature") || y == "umidade" && n.iter().any(|x| x == "humidity");
                g.kind() == "sensor" && w.iter().all(has)
            });
            return found.map(|g| Meant::House(Act::Value(g.clone())));
        }
        self.plan(all)
    }

    fn plan(&self, all: &str) -> Option<Meant> {
        if rx!(" (?:teclado|tela|computador|pc|jogo|quando|lembra|todo|toda) ").hit(all) {
            return None;
        }
        let m = rx!("^ (?:pode |por favor )?(liga|ligue|ligar|acende|acenda|acender|ativa|ative|desliga|desligue|desligar|apaga|apague|apagar|abre|abra|abrir|fecha|feche|fechar|coloca|coloque|poe|bota|deixa|deixe) (.+) $").caps(all)?;
        let (verb, rest) = (group(&m, 1), group(&m, 2));
        let mut w: Vec<&str> = rest.split(' ').collect();
        let at = (1..w.len()).find(|i| w[*i].parse::<i64>().is_ok_and(|v| (0..=100).contains(&v)) && is_in(w[i - 1], "em a para pra no"));
        let to = at.and_then(|i| w[i].parse::<i64>().ok());
        if let Some(i) = at {
            w.truncate(i - 1);
        }
        let (off, open, shut, set) = (rx!("^(?:desl|apag)").hit(verb), verb.starts_with("ab"), verb.starts_with("fech"), rx!("^(?:coloc|poe|bota|deix)").hit(verb));
        if set && to.is_none() {
            return None;
        }
        let mut every = w.iter().any(|x| matches!(*x, "todas" | "todos" | "tudo"));
        w.retain(|x| !is_in(x, "a o as os da do das dos de no na nos nas todas todos minha meu casa graus por cento favor agora ai"));
        let mut kind = None;
        for (k, nouns) in NOUNS {
            let before = w.len();
            w.retain(|x| !is_in(x, nouns));
            if w.len() < before {
                kind = Some(k);
                every |= rest.contains(" luzes") || rest.starts_with("luzes") || rest.starts_with("as ");
                break;
            }
        }
        if kind.is_none() && w.is_empty() {
            return None;
        }
        let fits = |g: &&Gadget| {
            let lamp = kind == Some("light") && g.kind() == "switch" && rx!(r"\b(?:luz|lampada|abajur)\b").hit(&plain(&g.name));
            let name = words(&g.name);
            let moves = if open || shut { g.kind() == "cover" } else { g.kind() != "cover" || to.is_some() };
            g.kind() != "sensor" && (kind.is_none_or(|k| k == g.kind()) || lamp) && moves && !(off && g.kind() == "scene") && w.iter().all(|x| name.iter().any(|n| n == x))
        };
        let mut which: Vec<&Gadget> = self.all.iter().filter(fits).collect();
        if which.len() > 1 && !every {
            let exact = which.iter().find(|g| {
                let mut n = words(&g.name);
                n.retain(|x| !is_in(x, "da do de a o luz lampada"));
                n.len() == w.len() && !w.is_empty()
            });
            if let Some(g) = exact {
                which = vec![*g];
            } else {
                let l: Vec<String> = which.iter().take(5).map(|g| g.name.clone()).collect();
                return Some(Meant::Says(tr!("Qual? Tem {}.", list(&l))));
            }
        }
        let k = which.first()?.kind();
        let names = if which.len() == 1 { which[0].name.clone() } else { tr!("{} aparelhos", which.len()) };
        let (service, more, says) = if let Some(to) = to {
            let (service, field) = match k {
                "light" => ("light/turn_on", "brightness_pct"),
                "climate" if (10..=32).contains(&to) => ("climate/set_temperature", "temperature"),
                "cover" => ("cover/set_cover_position", "position"),
                "fan" => ("fan/set_percentage", "percentage"),
                _ => return None,
            };
            (service, format!(",\"{field}\":{to}"), format!("{names}{}{to}{}", t(" em §at"), if k == "climate" { " °C." } else { "%." }))
        } else {
            let (service, says) = match () {
                () if open => ("cover/open_cover", ": abrindo."),
                () if shut => ("cover/close_cover", ": fechando."),
                () => (if k == "scene" { "scene/turn_on" } else if off { "homeassistant/turn_off" } else { "homeassistant/turn_on" }, if off { ": desligado." } else { ": ligado." }),
            };
            (service, String::new(), names + &t(says))
        };
        let ids = Json::List(which.iter().map(|g| text(&g.id)).collect()).write();
        Some(Meant::House(Act::Do(service.to_owned(), format!("{{\"entity_id\":{ids}{more}}}"), says)))
    }
}

impl Act {
    pub fn run(&self, yard: &dyn Yard) -> String {
        self.tried(yard).unwrap_or_else(|why| why)
    }

    fn tried(&self, yard: &dyn Yard) -> Result<String, String> {
        let at = yard.house().address;
        match self {
            Act::Do(service, body, says) => tell(yard, &at, &format!("/api/services/{service}"), Some(body)).map(|_| says.clone()),
            Act::Value(g) => {
                let j = Json::read(&tell(yard, &at, &format!("/api/states/{}", g.id), None)?).ok_or_else(|| t(OTHER))?;
                let unit = j.get("attributes").map_or(String::new(), |a| a.text("unit_of_measurement"));
                let value = literal(&j.text("state")).map_or_else(|| t("sem leitura agora"), |v| written(v, 0, 1) + if unit == "%" { "" } else { " " } + &unit);
                Ok(format!("{}: {}.", g.name, value.trim_end()))
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::yard::tests::{hears, now, ok, Toy};
    use crate::yard::{meant, Back, Done};

    fn states() -> String {
        let one = |id: &str, name: &str, kind: &str| format!(r#"{{"entity_id":"{id}","attributes":{{"friendly_name":"{name}","device_class":"{kind}"}}}}"#);
        let l = [one("light.sala", "Luz da Sala", ""), one("light.quarto", "Quarto", ""), one("climate.quarto", "Ar do quarto", ""), one("cover.sala", "Cortina da sala", "curtain"), one("cover.garagem", "Portão", "garage"), one("switch.rele", "Portão da rua", ""), one("lock.porta", "Porta", ""), one("sensor.t", "Temperatura da sala", "temperature"), one("sensor.b", "Bateria", "battery"), one("switch.cafe", "Cafeteira", "")];
        format!("[{}]", l.join(","))
    }

    fn made() -> Toy {
        let mut yard = Toy::answers(|q| if q.ends_with("/api/states") { ok(&states()) } else if q.ends_with("sensor.t") { ok(r#"{"state":"23.4","attributes":{"unit_of_measurement":"°C"}}"#) } else { ok("[]") });
        yard.house = House::default().learn("http://127.0.0.1:8123/", &yard).expect("it answers");
        yard.said.borrow_mut().clear();
        yard
    }

    #[test]
    fn what_closes_the_house_stays_out() {
        let yard = made();
        assert_eq!(yard.house.all.len(), 6);
        assert_eq!(House::read(&yard.house.write()), Some(yard.house.clone()));
        assert!(guards("switch.x", "Portão") && !guards("switch.x", "Luz do portão") && !guards("light.portao", "Portão") && guards("scene.abrir_garagem", "Chegar"));
        // One that somebody wrote in the file does not come in either.
        assert_eq!(House::read(r#"{"Address":"a","All":[{"Id":"switch.r","Name":"Portão"}]}"#).map(|h| h.all.len()), Some(0));
        let empty = Toy::answers(|_| ok("[]"));
        assert!(yard.house.learn("http://127.0.0.1:8123/", &empty).is_err_and(|e| e.contains("lista de antes")) && House::default().learn("a", &empty).is_ok_and(|h| h.all.is_empty()));
        for (back, why) in [(None, "A casa não respondeu"), (Some(Back { code: 401, body: Vec::new() }), "O Home Assistant não aceitou a chave."), (Some(Back { code: 500, body: Vec::new() }), "O Home Assistant respondeu com erro 500."), (ok("<html>"), "Quem respondeu"), (ok("{}"), "Quem respondeu")] {
            assert!(House::default().learn("a", &Toy::answers(move |_| back.clone())).is_err_and(|e| e.starts_with(why)), "{why}");
        }
    }

    #[test]
    fn a_sentence_becomes_one_order() {
        let yard = made();
        let does = |what: &str| {
            yard.said.borrow_mut().clear();
            match hears(&yard, what) {
                None => "nada".to_owned(),
                Some(Done::Says(s)) => yard.said.borrow().first().map_or(s, |q| q.replace("http://127.0.0.1:8123/api/services/", "").replace(['{', '}', '"', '[', ']'], "").replace("entity_id:", "").replace(',', " ")),
                Some(Done::Asks(..)) => "pergunta".to_owned(),
            }
        };
        for (said, sent) in [
            ("acende a luz da sala", "homeassistant/turn_on light.sala"),
            ("apaga todas as luzes", "homeassistant/turn_off light.sala light.quarto"),
            ("coloca a luz do quarto em 40", "light/turn_on light.quarto brightness_pct:40"),
            ("deixa o ar do quarto em 23 graus", "climate/set_temperature climate.quarto temperature:23"),
            ("fecha a cortina", "cover/close_cover cover.sala"),
            ("liga a cafeteira", "homeassistant/turn_on switch.cafe"),
            ("abre a porta", "nada"),
            ("abre o portão", "nada"),
            ("apaga a luz do teclado", "nada"),
            ("liga o Discord", "nada"),
            ("apaga a luz", "Qual? Tem Luz da Sala e Quarto."),
        ] {
            assert_eq!(does(said), sent, "{said}");
        }
        assert_eq!(hears(&yard, "qual a temperatura da sala"), Some(Done::Says("Temperatura da sala: 23,4 °C.".to_owned())));
        assert_eq!(hears(&yard, "liga a cafeteira"), Some(Done::Says("Cafeteira: ligado.".to_owned())));
        assert_eq!(meant("liga a cafeteira", &Toy::default(), now()), None);
    }
}
