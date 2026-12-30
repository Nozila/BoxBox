//! The portals of the desktop (xdg-desktop-portal), that are the only way from one program to another on Wayland. The system
//! itself asks the person, in a window of its own, and that question is never answered, hidden or remembered here: what it
//! allows ends with this program, and what was refused is not asked again until it is started again.
use super::dbus::{Bus, Fault, Note, BUS, LATE, V};
use crate::console::shown;
use boxbox_agente::agent::Stop;
use boxbox_guarda::text::short;
use std::path::{Path, PathBuf};
use std::time::{Duration, Instant, SystemTime};

#[cfg(test)]
#[cfg(unix)]
pub(crate) mod paper;

const DESK: &str = "org.freedesktop.portal.Desktop";
const PATH: &str = "/org/freedesktop/portal/desktop";
const REMOTE: &str = "org.freedesktop.portal.RemoteDesktop";
const CAST: &str = "org.freedesktop.portal.ScreenCast";
const SHOT: &str = "org.freedesktop.portal.Screenshot";
const CLIPBOARD: &str = "org.freedesktop.portal.Clipboard";
const REQUEST: &str = "org.freedesktop.portal.Request";
const SESSION: &str = "org.freedesktop.portal.Session";

/// The bits of `AvailableDeviceTypes`, the one of a window in `AvailableSourceTypes`, and the one of the window in front in
/// `AvailableTargets`.
const KEYBOARD: u64 = 1;
const POINTER: u64 = 2;
const WINDOW: u64 = 2;
const FRONT: u64 = 8;
/// The button that chooses, in linux/input-event-codes.h.
const LEFT: i64 = 0x110;
const RIGHT: i64 = 0x111;

/// How long the person has to answer the system, and how often it is looked at whether they gave up.
const PATIENCE: Duration = Duration::from_secs(120);
const BEAT: Duration = Duration::from_millis(100);
/// The portal may have to be started first.
const WAKES: Duration = Duration::from_secs(25);
/// The largest text that is read from the clipboard, for how long, and the largest file of a picture.
const LONGEST: usize = 4 << 20;
const READS: Duration = Duration::from_secs(2);
const PICTURE: u64 = 64 << 20;

/// How many times in one request the person is asked to take the picture by hand.
const BY_HAND: u32 = 3;

const ENDED: &str = "a permissão que o sistema tinha dado acabou, e não peço de novo sozinho";

type Said<T> = Result<T, String>;

/// What is asked for, each one by itself.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub(crate) enum What {
    Keys,
    Mouse,
    Picture,
}

/// Why there is no permission.
#[derive(Debug, Clone, PartialEq, Eq)]
enum No {
    Refused,
    Ended,
    Late,
    Stopped,
    Broken(String),
}

impl No {
    fn says(self) -> String {
        match self {
            No::Refused => "a permissão foi recusada na janela do sistema, e não peço de novo sozinho".to_owned(),
            No::Ended => "o sistema encerrou o pedido de permissão sem aceitar".to_owned(),
            No::Late => "ninguém respondeu à janela de permissão do sistema".to_owned(),
            No::Stopped => "parei antes da permissão do sistema".to_owned(),
            No::Broken(why) => why,
        }
    }
}

struct Keys {
    path: String,
    /// What is copied can be read too.
    clip: bool,
}

struct Mouse {
    path: String,
    stream: u64,
    size: (i32, i32),
    /// The window that it was asked for.
    over: String,
}

pub(crate) struct Portal {
    bus: Bus,
    /// The name of the portal in the bus. Any program can send something that looks like an answer; only this one is heard.
    owner: String,
    stop: Stop,
    pub(crate) patience: Duration,
    count: u32,
    /// A session that is still being asked for.
    opening: Option<String>,
    keys: Option<Keys>,
    mouse: Option<Mouse>,
    /// Why each one is not asked for any more.
    no: Vec<(What, String)>,
    /// Pictures that the person took by hand.
    taken: u32,
    gone: bool,
    clips: u64,
    /// The forms of what was copied last.
    forms: Vec<String>,
}

/// Said in the terminal just before the system asks, so that its window is not a surprise.
fn tell(what: &str) {
    eprintln!("{}", shown(&boxbox_agente::crossed::crossed(what)));
}

impl Portal {
    pub(crate) fn connect(stop: &Stop) -> Said<Portal> {
        Portal::begin(Bus::session()?, stop)
    }

    pub(crate) fn begin(mut bus: Bus, stop: &Stop) -> Said<Portal> {
        let from = |interface: &str| format!("type='signal',sender='{DESK}',interface='{interface}'");
        let falls = format!("type='signal',sender='{0}',interface='{0}',member='NameOwnerChanged',arg0='{DESK}'", BUS[0]);
        for rule in [from(REQUEST), from(SESSION), from(CLIPBOARD), falls] {
            bus.ask([BUS[0], BUS[1], BUS[2], "AddMatch"], "s", &[V::Text(rule)], LATE).map_err(Fault::says)?;
        }
        let r = bus.ask([DESK, PATH, "org.freedesktop.DBus.Peer", "Ping"], "", &[], WAKES);
        let owner = r.map_err(|e| format!("o xdg-desktop-portal não está instalado ou não respondeu ({})", short(&e.says(), 120)))?.sender;
        Ok(Portal {
            bus, owner, stop: stop.clone(), patience: PATIENCE, count: 0, opening: None, keys: None, mouse: None, no: Vec::new(), taken: 0, gone: false,
            clips: 0, forms: Vec::new(),
        })
    }

    // ---- questions and answers

    fn call(&mut self, interface: &str, member: &str, sig: &str, body: &[V]) -> Said<Note> {
        let r = self.bus.ask([DESK, PATH, interface, member], sig, body, LATE);
        self.tidy();
        r.map_err(|e| format!("o portal do sistema não fez o que pedi: {}", short(&e.says(), 120)))
    }

    /// A property of a portal, None when this desktop does not have it.
    fn property(&mut self, interface: &str, name: &str) -> Option<V> {
        let r = self.bus.ask([DESK, PATH, "org.freedesktop.DBus.Properties", "Get"], "ss", &[V::text(interface), V::text(name)], LATE).ok()?;
        match r.body.into_iter().next()? {
            V::Any(_, v) => Some(*v),
            _ => None,
        }
    }

    fn has(&mut self, interface: &str, name: &str, bit: u64) -> bool {
        self.property(interface, name).and_then(|v| v.word()).is_some_and(|n| n & bit != 0)
    }

    /// Takes the news that change what is allowed, and leaves only the answers that somebody may be waiting for.
    fn tidy(&mut self) {
        for n in std::mem::take(&mut self.bus.news) {
            let text = |i: usize| n.body.get(i).and_then(V::str);
            if n.sender == BUS[0] && n.is(BUS[2], "NameOwnerChanged") {
                if text(0) == Some(DESK) && text(2) != Some(&self.owner) {
                    (self.gone, self.opening, self.keys, self.mouse) = (true, None, None, None);
                }
            } else if n.sender != self.owner {
                // Somebody else that wants to pass for it.
            } else if n.is(SESSION, "Closed") {
                self.opening.take_if(|p| *p == n.path);
                if self.keys.take_if(|k| k.path == n.path).is_some() {
                    self.no.push((What::Keys, ENDED.to_owned()));
                }
                if self.mouse.take_if(|m| m.path == n.path).is_some() {
                    self.no.push((What::Mouse, ENDED.to_owned()));
                }
            } else if n.is(CLIPBOARD, "SelectionOwnerChanged") {
                let own = self.keys.as_ref().is_some_and(|k| k.clip && text(0) == Some(&k.path));
                let Some(more) = n.body.get(1).filter(|_| own) else { continue };
                if more.get("session_is_owner").and_then(V::flag) != Some(true) {
                    self.clips += 1;
                    self.forms = more.get("mime_types").map(V::list).unwrap_or_default().iter().filter_map(V::str).map(str::to_owned).collect();
                }
            } else if n.is(REQUEST, "Response") {
                self.bus.news.push_back(n);
            }
        }
    }

    fn token(&mut self) -> String {
        self.count += 1;
        format!("boxbox{}_{}", std::process::id(), self.count)
    }

    /// Asks for something that the system may ask the person about, and waits for what comes of it.
    fn request(&mut self, interface: &str, member: &str, sig: &str, mut body: Vec<V>, mut options: Vec<V>) -> Result<V, No> {
        let token = self.token();
        let hoped = format!("{PATH}/request/{}/{token}", self.bus.name.trim_start_matches(':').replace('.', "_"));
        options.push(V::option("handle_token", "s", V::Text(token)));
        body.push(V::List(options));
        let session = self.opening.is_some();
        let r = self.call(interface, member, sig, &body).map_err(No::Broken)?;
        // Old versions give another name than the one that was agreed on.
        let given = r.body.first().and_then(V::str).unwrap_or(&hoped).to_owned();
        let owner = self.owner.clone();
        let good = |n: &Note| n.sender == owner && n.is(REQUEST, "Response") && (n.path == given || n.path == hoped);
        let until = Instant::now() + self.patience;
        loop {
            if let Some(n) = self.bus.hear(&good, Instant::now() + BEAT).map_err(No::Broken)? {
                let mut body = n.body.into_iter();
                return match (body.next().and_then(|v| v.word()), body.next()) {
                    (Some(0), Some(results @ V::List(_))) => Ok(results),
                    (Some(1), _) => Err(No::Refused),
                    _ => Err(No::Ended),
                };
            }
            self.tidy();
            if self.gone {
                return Err(No::Broken("o portal do sistema fechou no meio do pedido".to_owned()));
            }
            if session && self.opening.is_none() {
                return Err(No::Ended);
            }
            let stopped = self.stop.pressed();
            if stopped || Instant::now() >= until {
                // The question is taken from the screen: nobody waits for its answer any more.
                let _ = self.bus.ask([DESK, &given, REQUEST, "Close"], "", &[], LATE);
                return Err(if stopped { No::Stopped } else { No::Late });
            }
        }
    }

    /// What was refused once, or ended, is not asked again.
    fn may(&mut self, what: What) -> Said<()> {
        self.tidy();
        if self.gone {
            return Err("o portal do sistema fechou".to_owned());
        }
        self.no.iter().find(|n| n.0 == what).map_or(Ok(()), |n| Err(n.1.clone()))
    }

    fn keep<T>(&mut self, what: What, r: Result<T, No>) -> Said<T> {
        r.map_err(|no| {
            let stopped = no == No::Stopped;
            let why = no.says();
            if !stopped {
                self.no.push((what, why.clone()));
            }
            why
        })
    }

    /// Opens a session with this and nothing else. It is never asked to be remembered by the system: that would be a permission
    /// that goes on after this program, and only the person can want that.
    fn session(&mut self, device: u64, clip: bool) -> Result<(String, V), No> {
        let token = self.token();
        let r = self.request(REMOTE, "CreateSession", "a{sv}", vec![], vec![V::option("session_handle_token", "s", V::Text(token))])?;
        let path = r.get("session_handle").and_then(V::str).filter(|p| p.starts_with(&format!("{PATH}/session/"))).ok_or(No::Ended)?.to_owned();
        self.opening = Some(path.clone());
        let r = self.start(&path, device, clip);
        self.opening = None;
        if r.is_err() {
            self.close(&path);
        }
        r.map(|results| (path, results))
    }

    fn start(&mut self, path: &str, device: u64, clip: bool) -> Result<V, No> {
        let types = |n: u64| V::option("types", "u", V::Word(n));
        self.request(REMOTE, "SelectDevices", "oa{sv}", vec![V::text(path)], vec![types(device)])?;
        if device == POINTER {
            let one = V::option("multiple", "b", V::Flag(false));
            self.request(CAST, "SelectSources", "oa{sv}", vec![V::text(path)], vec![types(WINDOW), one])?;
        }
        if clip {
            // Without it the keys still work, and nothing is said about what was copied.
            let _ = self.call(CLIPBOARD, "RequestClipboard", "oa{sv}", &[V::text(path), V::List(vec![])]);
        }
        let results = self.request(REMOTE, "Start", "osa{sv}", vec![V::text(path), V::text("")], vec![])?;
        let given = results.get("devices").and_then(V::word).unwrap_or(0);
        if given & device == device { Ok(results) } else { Err(No::Refused) }
    }

    fn close(&mut self, path: &str) {
        let _ = self.bus.ask([DESK, path, SESSION, "Close"], "", &[], LATE);
        self.tidy();
    }

    // ---- the keyboard

    /// The keys can be pressed. true when the person was asked for it just now, and then the screen may have changed.
    pub(crate) fn keys(&mut self) -> Said<bool> {
        self.may(What::Keys)?;
        if self.keys.is_some() {
            return Ok(false);
        }
        if !self.has(REMOTE, "AvailableDeviceTypes", KEYBOARD) {
            return Err("o portal deste ambiente gráfico não deixa apertar teclas (falta o RemoteDesktop)".to_owned());
        }
        let clip = self.property(CLIPBOARD, "version").is_some();
        let more = if clip { " e ler o que for copiado" } else { "" };
        tell(&format!("O sistema vai perguntar se o Box Box pode apertar teclas{more}. Responda na janela dele."));
        let r = self.session(KEYBOARD, clip);
        let (path, results) = self.keep(What::Keys, r)?;
        let clip = clip && results.get("clipboard_enabled").and_then(V::flag) == Some(true);
        (self.clips, self.forms, self.keys) = (0, Vec::new(), Some(Keys { path, clip }));
        if clip {
            // Some desktops tell at once what was already there. That is of the person, and is not something new.
            let _ = self.bus.hear(&|_| false, Instant::now() + 3 * BEAT);
            self.tidy();
        }
        Ok(true)
    }

    fn notify(&mut self, what: What, member: &str, sig: &str, body: Vec<V>) -> Said<()> {
        self.may(what)?;
        let path = match what {
            What::Keys => self.keys.as_ref().map(|k| k.path.clone()),
            What::Mouse => self.mouse.as_ref().map(|m| m.path.clone()),
            What::Picture => None,
        };
        let path = path.ok_or_else(|| ENDED.to_owned())?;
        let body = [vec![V::Text(path), V::List(vec![])], body].concat();
        self.call(REMOTE, member, &format!("oa{{sv}}{sig}"), &body)?;
        self.may(what)
    }

    /// A key by its place, as the kernel counts them.
    pub(crate) fn place(&mut self, code: u32, down: bool) -> Said<()> {
        self.notify(What::Keys, "NotifyKeyboardKeycode", "iu", vec![V::Int(code.into()), V::Word(down.into())])
    }

    /// A key by what it writes, whatever the keyboard is.
    pub(crate) fn symbol(&mut self, symbol: u32, down: bool) -> Said<()> {
        self.notify(What::Keys, "NotifyKeyboardKeysym", "iu", vec![V::Int(symbol.into()), V::Word(down.into())])
    }

    // ---- the mouse

    /// The mouse can be moved over one window, that the person chooses in the window of the system.
    pub(crate) fn mouse(&mut self, over: &str, title: &str) -> Said<bool> {
        self.may(What::Mouse)?;
        if self.mouse.as_ref().is_some_and(|m| m.over == over) {
            return Ok(false);
        }
        self.leave_mouse();
        if !self.has(REMOTE, "AvailableDeviceTypes", POINTER) {
            return Err("o portal deste ambiente gráfico não deixa mover o mouse (falta o RemoteDesktop)".to_owned());
        }
        if !self.has(CAST, "AvailableSourceTypes", WINDOW) {
            return Err("o portal deste ambiente gráfico não deixa escolher uma janela só (falta o ScreenCast de janelas)".to_owned());
        }
        tell(&format!("O sistema vai perguntar em qual janela o Box Box pode usar o mouse. Escolha “{}”.", short(title, 60)));
        let r = self.session(POINTER, false);
        let (path, results) = self.keep(What::Mouse, r)?;
        let Some((stream, size)) = window(&results) else {
            self.close(&path);
            let why = "o sistema deu a tela inteira e não uma janela, e nela eu não sei onde as coisas estão".to_owned();
            return self.keep(What::Mouse, Err(No::Broken(why)));
        };
        self.mouse = Some(Mouse { path, stream, size, over: over.to_owned() });
        Ok(true)
    }

    /// The size of the window that the person chose.
    pub(crate) fn room(&self) -> Option<(i32, i32)> {
        self.mouse.as_ref().map(|m| m.size)
    }

    /// Goes to a point of that window.
    pub(crate) fn walk(&mut self, (x, y): (i32, i32)) -> Said<()> {
        let stream = self.mouse.as_ref().map_or(0, |m| m.stream);
        self.notify(What::Mouse, "NotifyPointerMotionAbsolute", "udd", vec![V::Word(stream), V::Real(x.into()), V::Real(y.into())])
    }

    pub(crate) fn button(&mut self, down: bool) -> Said<()> {
        self.notify(What::Mouse, "NotifyPointerButton", "iu", vec![V::Int(LEFT), V::Word(down.into())])
    }

    /// The same with the button that opens the menu.
    pub(crate) fn menu(&mut self, down: bool) -> Said<()> {
        self.notify(What::Mouse, "NotifyPointerButton", "iu", vec![V::Int(RIGHT), V::Word(down.into())])
    }

    /// Gives the mouse back. The system lets go of what was down.
    pub(crate) fn leave_mouse(&mut self) {
        if let Some(m) = self.mouse.take() {
            self.close(&m.path);
        }
    }

    /// The same with the keyboard, for when a key does not want to go up.
    pub(crate) fn leave_keys(&mut self) {
        if let Some(k) = self.keys.take() {
            self.close(&k.path);
            self.no.push((What::Keys, ENDED.to_owned()));
        }
    }

    // ---- what was copied

    /// How many times something was copied since it was allowed to know it.
    pub(crate) fn clips(&mut self) -> Option<u64> {
        self.keys.as_ref().filter(|k| k.clip)?;
        // What it told before this answer has come too.
        self.bus.ask([DESK, PATH, "org.freedesktop.DBus.Peer", "Ping"], "", &[], LATE).ok()?;
        self.tidy();
        self.keys.as_ref().map(|_| self.clips)
    }

    /// The text that was copied. None when it is not text, or when a safe of passwords says that it is one.
    pub(crate) fn clip(&mut self) -> Option<String> {
        const TEXTS: [&str; 4] = ["text/plain;charset=utf-8", "text/plain;charset=UTF-8", "UTF8_STRING", "text/plain"];
        self.tidy();
        let path = self.keys.as_ref().filter(|k| k.clip)?.path.clone();
        if self.forms.iter().any(|f| f == "x-kde-passwordManagerHint") {
            return None;
        }
        let form = TEXTS.into_iter().find(|t| self.forms.iter().any(|f| f == t))?;
        let mut r = self.call(CLIPBOARD, "SelectionRead", "os", &[V::Text(path), V::text(form)]).ok()?;
        let which = r.body.first()?.word()? as usize;
        let gift = (which < r.gifts.len()).then(|| r.gifts.swap_remove(which))?;
        String::from_utf8(gift(LONGEST, READS).ok()?).ok()
    }

    // ---- the picture

    /// The file with the picture of the window in front, and whether the person is who chose it. A portal that takes that window alone
    /// is asked for it. Where that does not exist, the window of the system itself lets the person take it: then nobody tells which
    /// one it is of, and whoever calls has to be sure of it. The whole screen is never asked for: it could show something private.
    pub(crate) fn shot(&mut self, title: &str) -> Said<(PathBuf, bool)> {
        self.may(What::Picture)?;
        let how = if self.has(SHOT, "AvailableTargets", FRONT) {
            vec![V::option("target", "u", V::Word(FRONT)), V::option("interactive", "b", V::Flag(false))]
        } else {
            if self.property(SHOT, "version").is_none() {
                return Err("este ambiente gráfico não tem o portal de imagens (Screenshot)".to_owned());
            }
            if self.taken >= BY_HAND {
                return Err(format!("este ambiente gráfico só tira a imagem de uma janela pela sua mão, e {BY_HAND} vezes no mesmo pedido já é o bastante"));
            }
            self.taken += 1;
            tell(&format!("O sistema vai abrir a captura de tela dele. Escolha só a janela “{}”, e não a tela inteira.", short(title, 60)));
            vec![V::option("interactive", "b", V::Flag(true))]
        };
        let by_hand = how.len() == 1;
        let r = self.request(SHOT, "Screenshot", "sa{sv}", vec![V::text("")], how);
        let r = self.keep(What::Picture, r)?;
        let file = r.get("uri").and_then(V::str).and_then(local).ok_or_else(|| "o portal do sistema não disse onde está a imagem".to_owned())?;
        Ok((file, by_hand))
    }

    /// The mouse was already allowed over this window.
    pub(crate) fn lent(&mut self, over: &str) -> bool {
        self.may(What::Mouse).is_ok() && self.mouse.as_ref().is_some_and(|m| m.over == over)
    }
}

/// The stream of one window and its size. None when it is of something else, or of more than one.
fn window(results: &V) -> Option<(u64, (i32, i32))> {
    let [one] = results.get("streams")?.list() else { return None };
    let [V::Word(stream), more] = one.list() else { return None };
    let [V::Int(w), V::Int(h)] = more.get("size")?.list() else { return None };
    (more.get("source_type")?.word()? == WINDOW).then_some(())?;
    Some((*stream, (i32::try_from(*w).ok()?, i32::try_from(*h).ok()?)))
}

/// The path of a "file:///..." of this computer.
fn local(uri: &str) -> Option<PathBuf> {
    let rest = uri.strip_prefix("file://")?;
    let (b, mut all, mut at) = (rest.strip_prefix("localhost").unwrap_or(rest).as_bytes(), Vec::new(), 0);
    while let Some(c) = b.get(at) {
        let code = if *c == b'%' { Some(std::str::from_utf8(b.get(at + 1..at + 3)?).ok()?) } else { None };
        all.push(code.map_or(Some(*c), |h| u8::from_str_radix(h, 16).ok())?);
        at += if code.is_some() { 3 } else { 1 };
    }
    let path = String::from_utf8(all).ok().filter(|p| p.starts_with('/') && !p.contains('\0'))?;
    Some(path.into())
}

/// Reads the file of a picture that was just made, when it is wanted, and deletes it either way: it was made for us, and nobody
/// else knows that it is there. What is older than the request is of the person, and is neither read nor deleted.
pub(crate) fn collect(path: &Path, since: SystemTime, wanted: bool) -> Option<Vec<u8>> {
    let is = std::fs::symlink_metadata(path).ok()?;
    let new = is.modified().ok()? + Duration::from_secs(2) >= since;
    if !is.is_file() || !new {
        return None;
    }
    let data = (wanted && is.len() <= PICTURE).then(|| std::fs::read(path).ok()).flatten();
    let _ = std::fs::remove_file(path);
    data
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_files_of_this_computer() {
        assert_eq!(local("file:///home/ana/Imagens/Captura%20de%20tela%C3%A7.png"), Some("/home/ana/Imagens/Captura de telaç.png".into()));
        assert_eq!(local("file://localhost/a"), Some("/a".into()));
        for bad in ["http://a/b", "file://outro/a", "/a", "file:///a%0", "file:///a%zz", "file:///a%00b", "file:///%FF", "file:///%é"] {
            assert_eq!(local(bad), None, "{bad}");
        }
    }

    #[test]
    fn only_one_window_and_never_the_whole_screen() {
        let one = |kind: u64, w: i64| {
            let size = V::Group(vec![V::Int(w), V::Int(440)]);
            V::Group(vec![V::Word(58), V::List(vec![V::option("source_type", "u", V::Word(kind)), V::option("size", "(ii)", size)])])
        };
        let of = |l: Vec<V>| window(&V::List(vec![V::option("streams", "a(ua{sv})", V::List(l))]));
        assert_eq!(of(vec![one(WINDOW, 600)]), Some((58, (600, 440))));
        assert_eq!((of(vec![one(1, 600)]), of(vec![]), of(vec![one(WINDOW, 1), one(WINDOW, 1)]), of(vec![one(WINDOW, 1 << 40)])), (None, None, None, None));
        assert_eq!((window(&V::List(vec![])), of(vec![V::Group(vec![V::Word(1), V::List(vec![])])])), (None, None));
    }

    #[test]
    fn the_file_of_the_picture_does_not_stay() {
        let path = std::env::temp_dir().join(format!("boxbox-foto-{}", std::process::id()));
        let (now, hour) = (SystemTime::now(), Duration::from_secs(3600));
        let write = || std::fs::write(&path, b"foto").expect("a file");
        write();
        assert_eq!((collect(&path, now + hour, true), path.exists()), (None, true));
        assert_eq!((collect(&path, now, true), path.exists()), (Some(b"foto".to_vec()), false));
        write();
        assert_eq!((collect(&path, now, false), path.exists()), (None, false));
        assert_eq!((collect(&path, now, true), collect(&std::env::temp_dir(), now, true)), (None, None));
    }
}
