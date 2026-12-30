//! Who may see the panel. An invitation is worth 15 minutes and three devices; each device gets a key of its own, and here only the
//! print of that key is kept, so the file does not open the panel. The rules are the ones of `Door` and `Pair_` in src/Board.cs.
use boxbox_agente::sum::sha256;
use crate::home;
use crate::picture::base64;
use boxbox_agente::json::{quoted, Json};
use boxbox_sistema::random;
use std::io::{self, ErrorKind};
use std::path::PathBuf;
use std::time::{Duration, Instant, SystemTime, UNIX_EPOCH};

/// Without the ones that are mistaken for others: I, L, O, 0 and 1.
const LETTERS: &[u8; 31] = b"ABCDEFGHJKMNPQRSTUVWXYZ23456789";
const WORTH: Duration = Duration::from_secs(15 * 60);
const USES: u32 = 3;
const WRONG: u32 = 6;
const CALM: Duration = Duration::from_secs(5 * 60);
const MOST: usize = 12;

#[derive(Debug, Clone, PartialEq)]
struct Guest {
    print: String,
    who: String,
    /// Seconds since 1970.
    since: u64,
    last: u64,
}

#[derive(Debug, PartialEq)]
pub enum Refused {
    /// Too many wrong ones: nothing is looked at for a while.
    Calm,
    Wrong { old: bool },
    /// The system gave no numbers to make a key of.
    Broken,
}

pub struct Door {
    code: Option<(String, Instant)>,
    uses: u32,
    wrong: u32,
    calm: Option<Instant>,
    guests: Vec<Guest>,
    /// None: they are only remembered while this is open.
    file: Option<PathBuf>,
}

fn seconds() -> u64 {
    SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| d.as_secs())
}

fn print(key: &str) -> String {
    base64(&sha256(key.as_bytes()))
}

/// Takes the same time whatever is different.
fn same(a: &str, b: &str) -> bool {
    a.len() == b.len() && a.bytes().zip(b.bytes()).fold(0, |d, (a, b)| d | (a ^ b)) == 0
}

/// What the device says that it is, short because it is shown.
fn person(s: &str) -> String {
    let s: String = s.chars().filter(|c| !c.is_control()).collect();
    let s: String = s.trim().chars().take(40).collect();
    if s.is_empty() { "você".to_owned() } else { s }
}

fn read(text: &str) -> Option<Vec<Guest>> {
    let all = Json::read(text)?;
    let Json::List(l) = all.get("convidados")? else { return None };
    let when = |g: &Json, n: &str| g.get(n).and_then(Json::number).map_or(0, |n| n as u64);
    l.iter().map(|g| Some(Guest { print: Some(g.text("chave")).filter(|p| p.len() == 44)?, who: person(&g.text("quem")), since: when(g, "desde"), last: when(g, "visto") })).collect()
}

impl Door {
    /// The ones that were already invited. A file that is there and is not understood stays as it is, and then nobody is remembered.
    pub fn open(file: Option<PathBuf>) -> Door {
        let (guests, file) = match file.as_deref().map(home::unseal) {
            None => (Vec::new(), None),
            Some(Err(e)) if e.kind() == ErrorKind::NotFound => (Vec::new(), file),
            Some(text) => text.ok().and_then(|t| read(&t)).map_or((Vec::new(), None), |l| (l, file)),
        };
        Door { code: None, uses: 0, wrong: 0, calm: None, guests, file }
    }

    /// Whether who is invited now is still known after this closes.
    pub fn remembers(&self) -> bool {
        self.file.is_some()
    }

    /// A new invitation, that takes the place of the one before.
    pub fn invite(&mut self, now: Instant) -> io::Result<String> {
        let mut code = String::new();
        while code.len() < 8 {
            let mut b = [0u8; 16];
            random::fill(&mut b)?;
            // Only the bytes where each letter has the same chance.
            let fair = b.iter().filter(|b| usize::from(**b) < LETTERS.len() * 8).map(|b| char::from(LETTERS[usize::from(*b) % LETTERS.len()]));
            code.extend(fair.take(8 - code.len()));
        }
        self.code = Some((code.clone(), now));
        self.uses = 0;
        Ok(code)
    }

    /// The key of this device from now on.
    pub fn pair(&mut self, code: &str, who: &str, now: Instant) -> Result<String, Refused> {
        if self.calm.is_some_and(|until| now < until) {
            return Err(Refused::Calm);
        }
        let code: String = code.to_uppercase().chars().filter(char::is_ascii_alphanumeric).collect();
        let waits = self.code.as_ref().filter(|(_, from)| self.uses < USES && now.duration_since(*from) < WORTH);
        if !waits.is_some_and(|(right, _)| same(right, &code)) {
            let old = waits.is_none();
            self.wrong += 1;
            if self.wrong >= WRONG {
                self.wrong = 0;
                self.calm = Some(now + CALM);
            }
            return Err(Refused::Wrong { old });
        }
        let mut b = [0u8; 32];
        random::fill(&mut b).map_err(|_| Refused::Broken)?;
        let key = base64(&b).trim_end_matches('=').replace('+', "-").replace('/', "_");
        self.wrong = 0;
        self.uses += 1;
        if self.uses >= USES {
            self.code = None;
        }
        if self.guests.len() >= MOST {
            self.guests.remove(0);
        }
        self.guests.push(Guest { print: print(&key), who: person(who), since: seconds(), last: seconds() });
        // Without the disk it is still a guest, until this closes.
        let _ = self.keep();
        Ok(key)
    }

    /// Whoever comes with this cookie was invited.
    pub fn knows(&mut self, cookie: &str) -> bool {
        let Some(key) = cookie.split(';').filter_map(|c| c.trim().strip_prefix("box=")).next_back().filter(|k| k.len() == 43) else { return false };
        let (print, now) = (print(key), seconds());
        let Some(g) = self.guests.iter_mut().find(|g| same(&g.print, &print)) else { return false };
        if now.saturating_sub(g.last) > 3600 {
            g.last = now;
            let _ = self.keep();
        }
        true
    }

    /// Nobody is a guest any more, and the invitation is not worth anything.
    pub fn forget(&mut self) -> io::Result<usize> {
        let many = std::mem::take(&mut self.guests).len();
        self.code = None;
        self.keep().map(|()| many)
    }

    fn keep(&self) -> io::Result<()> {
        let Some(file) = &self.file else { return Ok(()) };
        let one = |g: &Guest| format!("{{\"chave\":{},\"quem\":{},\"desde\":{},\"visto\":{}}}", quoted(&g.print), quoted(&g.who), g.since, g.last);
        home::seal(file, &format!("{{\"convidados\":[{}]}}\n", self.guests.iter().map(one).collect::<Vec<_>>().join(",")))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn an_invitation_is_worth_three_devices_and_15_minutes() {
        let (mut d, now) = (Door::open(None), Instant::now());
        assert_eq!(d.pair("", "", now), Err(Refused::Wrong { old: true }));
        let code = d.invite(now).expect("a code");
        assert!(code.len() == 8 && code.bytes().all(|b| LETTERS.contains(&b)), "{code}");
        let typed = format!(" {}-{}", &code[..4], &code[4..]).to_lowercase();
        let keys: Vec<String> = (0..3).map(|_| d.pair(&typed, "Android, Chrome", now + Duration::from_secs(899)).expect("it is right")).collect();
        assert!(keys.iter().all(|k| k.len() == 43 && d.knows(&format!("a=1; box={k}"))) && keys[0] != keys[1]);
        assert_eq!(d.pair(&code, "", now), Err(Refused::Wrong { old: true }));
        assert!(!d.knows("") && !d.knows("box=") && !d.knows(&format!("box={}", "a".repeat(43))) && !d.knows(&format!("box={}", d.guests[0].print)));
        let code = d.invite(now).expect("a code");
        assert_eq!(d.pair(&code, "", now + WORTH), Err(Refused::Wrong { old: true }));
        assert_eq!(d.forget().ok(), Some(3));
        assert!(!d.knows(&format!("box={}", keys[0])));
    }

    #[test]
    fn who_guesses_has_to_wait() {
        let (mut d, now) = (Door::open(None), Instant::now());
        let code = d.invite(now).expect("a code");
        for _ in 0..WRONG {
            assert_eq!(d.pair("IIIIIIII", "", now), Err(Refused::Wrong { old: false }));
        }
        assert_eq!(d.pair(&code, "", now + CALM - Duration::from_secs(1)), Err(Refused::Calm));
        assert!(d.pair(&code, "", now + CALM).is_ok());
    }

    #[test]
    fn the_file_has_no_key_and_one_not_understood_stays() {
        let folder = std::env::temp_dir().join(format!("boxbox-porta-{}", std::process::id()));
        let (file, now) = (folder.join("painel.json"), Instant::now());
        let mut d = Door::open(Some(file.clone()));
        let code = d.invite(now).expect("a code");
        let key = d.pair(&code, "Bia \"celular\"\n", now).expect("it is right");
        let text = home::unseal(&file).expect("it is there");
        assert!(!text.contains(&key) && !text.contains(&code) && text.contains(&print(&key)));
        // On Windows nobody else reads it, not even who it is about.
        assert!(!cfg!(windows) || !std::fs::read(&file).expect("it is there").windows(3).any(|w| w == b"Bia"));
        let mut again = Door::open(Some(file.clone()));
        assert!(again.knows(&format!("box={key}")) && again.guests[0].who == "Bia \"celular\"" && again.remembers());
        // More than the most: the oldest one leaves.
        for _ in 0..MOST {
            let code = again.invite(now).expect("a code");
            again.pair(&code, "", now).expect("it is right");
        }
        assert!(again.guests.len() == MOST && !again.knows(&format!("box={key}")));
        std::fs::write(&file, "{ meio").expect("it is written");
        let mut odd = Door::open(Some(file.clone()));
        let code = odd.invite(now).expect("a code");
        assert!(odd.pair(&code, "", now).is_ok() && !odd.remembers());
        assert_eq!(std::fs::read_to_string(&file).ok().as_deref(), Some("{ meio"));
        let _ = std::fs::remove_dir_all(folder);
    }
}
