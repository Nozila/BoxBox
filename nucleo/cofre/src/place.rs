//! Where a value may go. An address is only taken when there is one way of reading it: what two programs could understand in two ways is
//! refused, and what goes out is written again from what was understood, never copied from what was asked.
use crate::fields::Fields;

/// An address that goes closed (https). The fragment is left out: it never leaves the browser.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Address {
    pub host: String,
    pub port: u16,
    /// With the question at the end, and always with the first bar.
    pub path: String,
}

/// The name of a server: letters, numbers, dashes and dots. A name with accents comes as browsers write it, xn--, and is never the same
/// as the one it imitates.
fn host(s: &str) -> Option<String> {
    let s = s.to_ascii_lowercase();
    let part = |p: &str| !p.is_empty() && p.len() <= 63 && !p.starts_with('-') && !p.ends_with('-') && p.bytes().all(|c| c.is_ascii_alphanumeric() || c == b'-');
    let last = s.rsplit('.').next()?;
    // A number is an address without a name, and a number is not proof of who is there.
    (s.len() <= 253 && s.contains('.') && s.split('.').all(part) && !last.bytes().all(|c| c.is_ascii_digit()) && !last.starts_with("0x")).then_some(s)
}

impl Address {
    pub fn read(s: &str) -> Option<Address> {
        if s.len() > 8192 || !s.bytes().all(|c| (0x21..0x7f).contains(&c) && c != b'\\') {
            return None;
        }
        let rest = s.get(..8).filter(|h| h.eq_ignore_ascii_case("https://")).map(|_| &s[8..])?;
        let end = rest.find(['/', '?', '#']).unwrap_or(rest.len());
        let (who, path) = rest.split_at(end);
        // "https://instagram.com@example.com": who has an @ falls here, because it is not a letter of a name.
        let (name, port) = match who.split_once(':') {
            Some((name, port)) => (name, port.bytes().all(|c| c.is_ascii_digit()).then(|| port.parse::<u16>().ok()).flatten().filter(|p| *p != 0)?),
            None => (who, 443),
        };
        let path = path.split('#').next().unwrap_or("");
        let path = if path.starts_with('/') { path.to_owned() } else { format!("/{path}") };
        Some(Address { host: host(name)?, port, path })
    }
    /// The place where the way goes back: a server may walk it before looking at who may enter.
    pub fn straight(&self) -> bool {
        let path = self.path.split('?').next().unwrap_or("").to_ascii_lowercase().replace("%2e", ".");
        !path.contains("%2f") && !path.contains("%5c") && !path.contains("//") && !path.split('/').any(|p| p == "." || p == "..")
    }
    /// Only who it is, for a log.
    pub fn who(&self) -> String {
        if self.port == 443 { self.host.clone() } else { format!("{}:{}", self.host, self.port) }
    }
}

/// A place of the internet that an account belongs to.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Site {
    host: String,
    port: u16,
    /// Empty: any page of it.
    path: String,
}

impl Site {
    /// "instagram.com", or the whole address. The page is only kept when it is asked for: most sites change theirs.
    pub fn new(said: &str, path: bool) -> Option<Site> {
        let said = said.trim();
        let a = Address::read(&if said.contains("://") { said.to_owned() } else { format!("https://{said}") })?;
        let way = if path { a.path.split('?').next().unwrap_or("").trim_end_matches('/').to_owned() } else { String::new() };
        a.straight().then_some(Site { host: a.host, port: a.port, path: way })
    }
    /// The same name, letter by letter, with or without "www.". Not what is under it: in many places anybody can have a name under
    /// another, and a page there would get what belongs to the first.
    pub fn fits(&self, a: &Address) -> bool {
        let bare = |h: &str| h.strip_prefix("www.").filter(|r| r.contains('.')).unwrap_or(h).to_owned();
        let page = a.path.split('?').next().unwrap_or("");
        let under = page.strip_prefix(self.path.as_str()).is_some_and(|r| self.path.is_empty() || r.is_empty() || r.starts_with('/'));
        bare(&self.host) == bare(&a.host) && self.port == a.port && (self.path.is_empty() || a.straight()) && under
    }
    pub fn who(&self) -> String {
        let at = if self.port == 443 { self.host.clone() } else { format!("{}:{}", self.host, self.port) };
        at + &self.path
    }
    /// The address of something in it, for who only says the rest of the way.
    pub fn at(&self, rest: &str) -> String {
        format!("https://{}:{}{}{rest}", self.host, self.port, self.path)
    }
    pub(crate) fn pack(&self) -> Fields {
        Fields::new().with(1, &self.host).with(2, self.port.to_le_bytes()).with(3, &self.path)
    }
    pub(crate) fn read(f: &Fields) -> Option<Site> {
        let port = u16::from_le_bytes(f.get(2)?.try_into().ok()?);
        Some(Site { host: host(&f.text(1))?, port, path: f.text(3) })
    }
}

/// A program of this computer: where its file is and who signed it. A file can be changed by another of the same name; the signature
/// cannot. Without a signature it is never known for sure.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct App {
    pub file: String,
    pub signer: String,
}

impl App {
    pub fn fits(&self, other: &App) -> bool {
        !self.signer.is_empty() && self.signer == other.signer && self.file.to_lowercase().replace('/', "\\") == other.file.to_lowercase().replace('/', "\\")
    }
    fn name(&self) -> String {
        self.file.rsplit(['\\', '/']).next().unwrap_or("").to_lowercase()
    }
    /// A browser, by who signs it: any window can say that it is showing any address.
    pub fn browser(&self) -> bool {
        const ALL: [(&str, &str); 6] = [
            ("chrome.exe", "Google LLC"),
            ("msedge.exe", "Microsoft Corporation"),
            ("firefox.exe", "Mozilla Corporation"),
            ("brave.exe", "Brave Software, Inc."),
            ("opera.exe", "Opera Norway AS"),
            ("vivaldi.exe", "Vivaldi Technologies AS"),
        ];
        let name = self.name();
        ALL.iter().any(|(file, who)| *file == name && *who == self.signer)
    }
}

/// Where the field is, as this side saw it: the address that the browser itself gives, and never words of the page.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Place {
    /// top: the page. frame: the piece of page where the field is, that may be of somebody else.
    Page { browser: App, top: String, frame: String },
    App(App),
}

impl Place {
    /// Only who it is: the rest of an address tells what the person was doing.
    pub fn who(&self) -> String {
        match self {
            Place::Page { top, .. } => Address::read(top).map_or_else(|| "?".to_owned(), |a| a.who()),
            Place::App(a) => a.name(),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_one_way_of_reading() {
        let a = Address::read("HTTPS://WWW.Example.com:8443/a/b?c=d#e").expect("it is fine");
        assert_eq!((a.host.as_str(), a.port, a.path.as_str()), ("www.example.com", 8443, "/a/b?c=d"));
        assert_eq!(Address::read("https://example.com?x=1").map(|a| a.path).as_deref(), Some("/?x=1"));
        for odd in [
            "",
            "http://example.com/",
            "example.com",
            "https://",
            "https:///example.com",
            "https:/example.com",
            "https://example",
            "https://example.com.",
            "https://.example.com",
            "https://exa mple.com",
            "https://example.com\\@outro.com",
            "https://example.com@outro.com/",
            "https://ana:senha@example.com/",
            "https://example.com:443@outro.com/",
            "https://example.com:0/",
            "https://example.com:99999/",
            "https://example.com:+443/",
            "https://example.com:/",
            "https://127.0.0.1/",
            "https://0x7f.1/",
            "https://1.0x1/",
            "https://[::1]/",
            "https://exámple.com/",
            "https://example.com/\r\nHost: outro.com",
            "https://example.com\t.outro.com/",
            "https://-example.com/",
            "https://example%2ecom/",
            "javascript:alert(1)",
            "data:text/html,https://example.com/",
        ] {
            assert_eq!(Address::read(odd), None, "{odd:?}");
        }
    }

    #[test]
    fn who_looks_like_it_is_not_it() {
        let site = Site::new("instagram.com", false).expect("it is fine");
        let fits = |s: &str| Address::read(s).is_some_and(|a| site.fits(&a));
        for good in ["https://instagram.com/", "https://www.instagram.com/accounts/login/?next=%2F", "https://INSTAGRAM.com:443/"] {
            assert!(fits(good), "{good}");
        }
        for bad in [
            "https://instagram.com.example.com/",
            "https://login.instagram.com/",
            "https://evil-instagram.com/",
            "https://instagram.co/",
            "https://lnstagram.com/",
            "https://xn--nstagram-dya.com/",
            "https://example.com/instagram.com/",
            "https://example.com/?u=https://instagram.com/",
            "https://example.com/#instagram.com",
            "https://instagram.com:8443/",
            "https://www.www.instagram.com/",
            "http://instagram.com/",
        ] {
            assert!(!fits(bad), "{bad}");
        }
        assert!(!Site::new("www.com", false).expect("a name").fits(&Address::read("https://com.com/").expect("a name")));
    }

    #[test]
    fn a_part_of_a_site_is_only_that_part() {
        let site = Site::new("https://api.example.com/v1/", true).expect("it is fine");
        let fits = |s: &str| Address::read(s).is_some_and(|a| site.fits(&a));
        assert!(fits("https://api.example.com/v1") && fits("https://api.example.com/v1/chat?x=/../") && !fits("https://api.example.com/v10/chat") && !fits("https://api.example.com/v2"));
        for back in ["https://api.example.com/v1/../v2", "https://api.example.com/v1/%2e%2E/v2", "https://api.example.com/v1/..%2fv2", "https://api.example.com/v1//v2"] {
            assert!(!fits(back), "{back}");
        }
        assert_eq!(site.at("/chat"), "https://api.example.com:443/v1/chat");
    }

    #[test]
    fn a_program_is_known_by_who_signed_it() {
        let app = |file: &str, signer: &str| App { file: file.to_owned(), signer: signer.to_owned() };
        let steam = app(r"C:\Program Files (x86)\Steam\steam.exe", "Valve Corp.");
        assert!(steam.fits(&app(r"c:\program files (x86)\steam\STEAM.exe", "Valve Corp.")));
        assert!(!steam.fits(&app(r"C:\Users\Ana\Downloads\steam.exe", "Valve Corp.")) && !steam.fits(&app(r"C:\Program Files (x86)\Steam\steam.exe", "")));
        assert!(!app("a.exe", "").fits(&app("a.exe", "")));
        assert!(app(r"C:\x\chrome.exe", "Google LLC").browser() && !app(r"C:\x\chrome.exe", "").browser() && !app(r"C:\x\outro.exe", "Google LLC").browser());
    }
}
