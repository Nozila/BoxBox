//! The cameras of the house, by ONVIF: `Onvif` and `Peek` of src/Cams.cs, only what a photo needs. The password never comes here, and
//! never goes open over the network.
use crate::clock::Moment;
use crate::diary::{map, text};
use crate::json::Json;
use crate::lang::t;
use crate::tr;
use crate::yard::{own, pieces, safe, xml, Back, Mark, Web, Who, Yard};

const DEVICE: &str = "http://www.onvif.org/ver10/device/wsdl";
const MEDIA: &str = "http://www.onvif.org/ver10/media/wsdl";
pub(crate) const QUIET: &str = "A câmera não respondeu.";
pub(crate) const NONE: &str = "A câmera não ofereceu fotos.";
pub(crate) const WHO: &str = "A câmera não aceitou o usuário ou a senha.";

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Cam {
    pub id: String,
    pub name: String,
    pub ip: String,
    /// Where it is talked to.
    pub onvif: String,
    /// Where its photo is.
    pub shot: String,
}

pub fn read(s: &str) -> Vec<Cam> {
    let j = Json::read(s.trim_start_matches('\u{feff}'));
    let one = |x: &Json| Cam { id: x.text("Id"), name: x.text("Name"), ip: x.text("Ip"), onvif: x.text("Onvif"), shot: x.text("Shot") };
    j.as_ref().and_then(|j| j.get("All")).map_or(&[][..], Json::list).iter().map(one).filter(|c| crate::yard::home(&c.ip) && !c.name.is_empty()).collect()
}

pub fn write(l: &[Cam]) -> String {
    let one = |c: &Cam| map([("Id", text(&c.id)), ("Name", text(&c.name)), ("Ip", text(&c.ip)), ("Onvif", text(&c.onvif)), ("Shot", text(&c.shot))]);
    map([("All", Json::List(l.iter().map(one).collect()))]).write()
}

struct Talk<'a> {
    yard: &'a dyn Yard,
    cam: &'a Cam,
    /// How far the clock of the camera is: a password proved at another hour is refused.
    off: i64,
}

impl Talk<'_> {
    fn say(&self, to: &str, space: &str, body: &str, open: bool) -> Result<Mark, String> {
        let hour = |s: i64| Moment::since(s).stamp().replace(' ', "T") + "Z";
        let head = if open { None } else { self.yard.proof(&self.cam.id, &hour(self.yard.world() + self.off)) }.map_or(String::new(), |[who, once, proof]| {
            let (created, wss) = (hour(self.yard.world() + self.off), "http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss");
            format!("<s:Header><o:Security s:mustUnderstand=\"1\" xmlns:o=\"{wss}-wssecurity-secext-1.0.xsd\"><o:UsernameToken><o:Username>{}</o:Username><o:Password Type=\"{wss}-username-token-profile-1.0#PasswordDigest\">{proof}</o:Password><o:Nonce EncodingType=\"{wss}-soap-message-security-1.0#Base64Binary\">{once}</o:Nonce><u:Created xmlns:u=\"{wss}-wssecurity-utility-1.0.xsd\">{created}</u:Created></o:UsernameToken></o:Security></s:Header>", safe(&who))
        });
        let body = format!("<?xml version=\"1.0\" encoding=\"UTF-8\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:n=\"{space}\" xmlns:t=\"http://www.onvif.org/ver10/schema\">{head}<s:Body>{body}</s:Body></s:Envelope>");
        let who = if open { Who::Nobody } else { Who::Cam(&self.cam.id) };
        let back = self.yard.ask(&Web { post: Some(("application/soap+xml; charset=utf-8", &body)), who, ..Web::get(to) }).ok_or_else(|| t(QUIET))?;
        let d = xml(&back.body);
        let fault = !d.all("Fault").is_empty();
        let refused = ["NotAuthorized", "FailedAuthentication", "not authorized"].iter().any(|w| back.text().contains(w));
        if matches!(back.code, 401 | 403) || fault && refused {
            return Err(t(WHO));
        }
        if fault || back.code >= 400 { Err(t("A câmera recusou o pedido.")) } else { Ok(d) }
    }

    /// The camera says what time it thinks it is, without asking who is there.
    fn hour(&mut self, at: &str) {
        let Ok(d) = self.say(at, DEVICE, "<n:GetSystemDateAndTime/>", true) else { return };
        if let Some(u) = d.all("UTCDateTime").first() {
            let n = |k: &str| u.number(k);
            if let Some(m) = Moment::new(n("Year"), n("Month"), n("Day"), n("Hour"), n("Minute")) {
                self.off = m.seconds() - Moment::since(0).seconds() + n("Second").clamp(0, 59) - self.yard.world();
            }
        }
    }
}

/// Where the photo of this camera is. Only the address that the person gave is asked.
pub fn learn(cam: &Cam, yard: &dyn Yard) -> Result<String, String> {
    let mut c = Talk { yard, cam, off: 0 };
    let at = own(&cam.onvif, &cam.ip).ok_or_else(|| t("Esse endereço não é da sua rede."))?;
    c.hour(&at);
    let d = c.say(&at, DEVICE, "<n:GetCapabilities><n:Category>All</n:Category></n:GetCapabilities>", false)?;
    let media = d.all("Media").first().and_then(|m| m.raw("XAddr")).and_then(|u| own(&u, &cam.ip)).ok_or_else(|| t(NONE))?;
    let p = c.say(&media, MEDIA, "<n:GetProfiles/>", false)?;
    let mut l: Vec<(i64, &str)> = p.all("Profiles").into_iter().map(|p| (p.number("Width"), p.attribute("token"))).filter(|p| !p.1.is_empty() && p.1.len() <= 100).take(32).collect();
    l.sort_by_key(|p| -p.0);
    let mut why = t(NONE);
    for (_, token) in l {
        match c.say(&media, MEDIA, &format!("<n:GetSnapshotUri><n:ProfileToken>{}</n:ProfileToken></n:GetSnapshotUri>", safe(token)), false) {
            Ok(d) => if let Some(shot) = d.raw("Uri").and_then(|u| own(&u, &cam.ip)) {
                return Ok(shot);
            },
            Err(e) if e == t(WHO) => return Err(e),
            Err(e) => why = e,
        }
    }
    Err(why)
}

fn shot(cam: &Cam, yard: &dyn Yard) -> Result<Vec<u8>, String> {
    let at = own(&cam.shot, &cam.ip).ok_or_else(|| t(NONE))?;
    match yard.ask(&Web { who: Who::Cam(&cam.id), ..Web::get(&at) }) {
        None => Err(t(QUIET)),
        Some(Back { code: 401 | 403, .. }) => Err(t(WHO)),
        Some(b) if b.code == 200 && (b.body.starts_with(&[0xFF, 0xD8, 0xFF]) || b.body.starts_with(b"\x89PNG")) => Ok(b.body),
        Some(_) => Err(t("A câmera respondeu algo que não é uma foto.")),
    }
}

/// One photo, now, and where it was left.
pub fn photo(cam: &Cam, yard: &dyn Yard) -> Result<String, String> {
    let at = yard.photo(cam, &shot(cam, yard)?).ok_or_else(|| t("Não consegui gravar. Tente de novo."))?;
    Ok(tr!("A foto da câmera {}, de agora, está em {}", cam.name, at))
}

/// Where a camera is usually talked to, from what the person wrote: "192.168.0.21", or that with a port or the whole address.
pub fn door(said: &str) -> Option<(String, String)> {
    let whole = if said.contains("://") { said.to_owned() } else { format!("http://{said}/") };
    let (kind, ip, port, path) = pieces(&whole)?;
    crate::yard::home(ip).then(|| (ip.to_owned(), format!("{kind}://{ip}:{port}{}", if path == "/" { "/onvif/device_service" } else { path })))
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::yard::tests::{hears, ok, Toy};
    use crate::yard::Done;

    fn made() -> Cam {
        Cam { id: "c1".to_owned(), name: "Portão".to_owned(), ip: "192.168.0.21".to_owned(), onvif: "http://192.168.0.21:80/onvif/device_service".to_owned(), shot: String::new() }
    }

    #[test]
    fn a_camera_says_where_its_photo_is() {
        let yard = Toy::answers(|q| {
            ok(if q.contains("GetSystemDateAndTime") {
                assert!(!q.contains("Username"), "{q}");
                "<a><UTCDateTime><Time><Hour>0</Hour><Minute>0</Minute><Second>7</Second></Time><Date><Year>2020</Year><Month>1</Month><Day>1</Day></Date></UTCDateTime></a>"
            } else if q.contains("GetCapabilities") {
                "<a><Media><XAddr>http://10.9.9.9/onvif/media</XAddr></Media></a>"
            } else if q.contains("GetProfiles") {
                "<a><Profiles token=\"p\"><Width>640</Width></Profiles><Profiles token=\"g&amp;\"><Width>1920</Width></Profiles></a>"
            } else if q.contains("<n:ProfileToken>g&amp;</n:ProfileToken>") {
                "<a><MediaUri><Uri>http://10.9.9.9:81/foto.jpg?a=1&amp;b=2</Uri></MediaUri></a>"
            } else {
                "<a/>"
            })
        });
        assert_eq!(learn(&made(), &yard).as_deref(), Ok("http://192.168.0.21:81/foto.jpg?a=1&b=2"));
        let said = yard.said.borrow();
        // Whatever it says, only its own address is called, and the hour is the one of the camera.
        assert!(said.iter().all(|q| q.starts_with("http://192.168.0.21:")) && said[1].contains(">prova 2020-01-01T00:00:07Z</o:Password>") && said[1].contains("<u:Created xmlns:u=") && said[2].starts_with("http://192.168.0.21:80/onvif/media "), "{said:?}");
        for (back, why) in [(None, QUIET), (Some(Back { code: 401, body: Vec::new() }), WHO), (ok("<a><Fault><Reason>Sender not authorized</Reason></Fault></a>"), WHO), (ok("<a><Fault/></a>"), "A câmera recusou o pedido."), (ok("<a/>"), NONE)] {
            assert_eq!(learn(&made(), &Toy::answers(move |_| back.clone())), Err(why.to_owned()));
        }
    }

    #[test]
    fn a_photo_is_a_photo() {
        let mut yard = Toy::answers(|q| Some(Back { code: 200, body: if q.ends_with("/a.jpg") { vec![0xFF, 0xD8, 0xFF, 0xE0] } else { b"<html>".to_vec() } }));
        yard.cams = vec![Cam { shot: "http://192.168.0.21/a.jpg".to_owned(), ..made() }];
        assert_eq!(hears(&yard, "mostra a câmera do portão"), Some(Done::Says("A foto da câmera Portão, de agora, está em Portão.jpg".to_owned())));
        assert!(shot(&Cam { shot: "http://192.168.0.21/b".to_owned(), ..made() }, &yard).is_err_and(|e| e.contains("não é uma foto")) && shot(&made(), &yard).is_err());
        assert_eq!(read(&write(&yard.cams)), yard.cams);
        assert_eq!(read(r#"{"All":[{"Name":"Fora","Ip":"203.0.113.7"}]}"#), []);
        assert_eq!(door("192.168.0.21:8000"), Some(("192.168.0.21".to_owned(), "http://192.168.0.21:8000/onvif/device_service".to_owned())));
        assert_eq!((door("lua.example"), door("203.0.113.7")), (None, None));
    }
}
