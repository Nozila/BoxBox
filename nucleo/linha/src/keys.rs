//! The keys of the services of AI, each in what the system keeps for this person: a file closed by Windows, as the C# leaves it, the
//! keyring of Linux and the one of the Mac. On those two there is never a file, because it would be open. A key is only shown to the
//! service it is of: it has no place in a text, in an error or in what is written for debugging.
use crate::home;
use boxbox_agente::makers::{ALL, GEMINI, OWN};
use boxbox_sistema::process::{run, End, Order};
use std::path::{Path, PathBuf};
use std::sync::atomic::AtomicBool;
use std::time::Duration;

/// The key itself. It cannot be printed.
#[derive(Clone, PartialEq, Eq)]
pub struct Key(String);

impl std::fmt::Debug for Key {
    fn fmt(&self, f: &mut std::fmt::Formatter) -> std::fmt::Result {
        f.write_str("Key(…)")
    }
}

impl Key {
    /// None when it is empty or could break the question in two.
    pub fn new(said: &str) -> Option<Key> {
        let said = said.trim();
        (!said.is_empty() && said.len() < 1000 && said.bytes().all(|b| b.is_ascii_graphic())).then(|| Key(said.to_owned()))
    }

    /// The password of an e-mail, that may have spaces in the middle.
    pub fn word(said: &str) -> Option<Key> {
        let said = said.trim();
        (!said.is_empty() && said.len() < 1000 && said.bytes().all(|b| b.is_ascii_graphic() || b == b' ')).then(|| Key(said.to_owned()))
    }

    /// Only for whoever sends it to its service.
    pub(crate) fn tell(&self) -> &str {
        &self.0
    }

    /// The key of one service in the place of another.
    pub fn odd(&self, maker: &str) -> bool {
        boxbox_agente::makers::odd(maker, &self.0)
    }
}

/// Where the keys are. A test has its own, with keys that were made up.
pub trait Keys {
    fn get(&self, maker: &str) -> Option<Key>;
    /// None takes it away.
    fn put(&self, maker: &str, key: Option<&Key>) -> Result<(), String>;
}

/// The ones of this person.
pub struct Ring {
    folder: Option<PathBuf>,
}

/// "groq" is in BOXBOX_CHAVE_GROQ when the system has no place for it.
fn variable(maker: &str) -> String {
    format!("BOXBOX_CHAVE_{}", maker.to_ascii_uppercase().replace(['-', '.'], "_"))
}

fn known(maker: &str) -> bool {
    let cam = || maker.strip_prefix("camera-").is_some_and(boxbox_agente::yard::home);
    // One of a program that the person connected: only on the systems where these are not in its own file.
    let plug = || cfg!(not(windows)) && maker.strip_prefix("programa-").is_some_and(|m| m.len() < 200 && m.contains('.') && m.bytes().all(|b| b.is_ascii_alphanumeric() || b"-_.".contains(&b)));
    [MAIL, HOUSE, CHEST].contains(&maker) || cam() || plug() || maker != OWN && ALL.iter().any(|m| m.id == maker)
}

fn file(folder: &Path, maker: &str) -> PathBuf {
    folder.join(if maker == GEMINI { "chave.dat".to_owned() } else { format!("chave-{maker}.dat") })
}

/// Where the password of the e-mail is, among the keys.
pub const MAIL: &str = "email";
/// And the key of Home Assistant, in the same place as the program with the window has it.
pub const HOUSE: &str = "casa";

/// The key of what is closed on the disk, where there is no DPAPI: see [`crate::chest`].
pub const CHEST: &str = "cofre";

/// Where the person and the password of the camera of this address are.
pub fn camera(ip: &str) -> String {
    format!("camera-{ip}")
}
const SERVICE: &str = "boxbox";
const LOST: &str = "O sistema não guardou a chave.";

impl Ring {
    pub fn here() -> Ring {
        Ring { folder: home::file().and_then(|f| f.parent().map(Path::to_path_buf)) }
    }

    fn kept(&self, maker: &str) -> Option<Key> {
        if cfg!(windows) {
            return Key::word(&home::unseal(&file(self.folder.as_deref()?, maker)).ok()?);
        }
        let told = tool(&if cfg!(target_os = "macos") { mac_get(maker) } else { linux(&["lookup", "service", SERVICE, "account", maker]) })?;
        Key::word(&told)
    }
}

impl Keys for Ring {
    fn get(&self, maker: &str) -> Option<Key> {
        if !known(maker) {
            return None;
        }
        Key::word(&std::env::var(variable(maker)).unwrap_or_default()).or_else(|| self.kept(maker))
    }

    fn put(&self, maker: &str, key: Option<&Key>) -> Result<(), String> {
        if !known(maker) {
            return Err("Não conheço esse serviço.".to_owned());
        }
        if cfg!(windows) {
            let file = file(self.folder.as_deref().ok_or(LOST)?, maker);
            return match key {
                Some(k) => home::seal(&file, k.tell()).map_err(|_| LOST.to_owned()),
                None => match std::fs::remove_file(&file) {
                    Err(e) if e.kind() != std::io::ErrorKind::NotFound => Err("Não consegui tirar a chave.".to_owned()),
                    _ => Ok(()),
                },
            };
        }
        let order = match (cfg!(target_os = "macos"), key) {
            (true, Some(k)) => mac_put(maker, k),
            (true, None) => mac(&["delete-generic-password", "-s", SERVICE, "-a", maker]),
            (false, Some(k)) => Order { input: k.tell().as_bytes().to_vec(), ..linux(&["store", "--label=Box Box", "service", SERVICE, "account", maker]) },
            (false, None) => linux(&["clear", "service", SERVICE, "account", maker]),
        };
        if tool(&order).is_some() || key.is_none() {
            return Ok(());
        }
        Err(format!("{LOST} Sem um chaveiro aberto, a chave pode vir na variável {}, só enquanto o programa roda.", variable(maker)))
    }
}

/// What it wrote, or None when it did not go well. Its errors are not repeated to anybody.
fn tool(order: &Order) -> Option<String> {
    let told = run(order, &AtomicBool::new(false)).ok()?;
    (told.end == End::Itself(Some(0))).then(|| String::from_utf8(told.out).ok()).flatten()
}

fn quick(program: &str, args: &[&str]) -> Order {
    let order = args.iter().fold(Order::new(program), |o, a| o.arg(*a));
    // The keyring may be locked, and then the system asks the person for its password in a window of its own.
    Order { time: Duration::from_secs(60), most: 64 << 10, ..order }
}

fn linux(args: &[&str]) -> Order {
    let gives = ["DBUS_SESSION_BUS_ADDRESS", "XDG_RUNTIME_DIR", "DISPLAY", "WAYLAND_DISPLAY"].into_iter().filter_map(|n| Some((n.into(), std::env::var_os(n)?)));
    Order { gives: gives.collect(), ..quick("/usr/bin/secret-tool", args) }
}

fn mac(args: &[&str]) -> Order {
    quick("/usr/bin/security", args)
}

fn mac_get(maker: &str) -> Order {
    mac(&["find-generic-password", "-s", SERVICE, "-a", maker, "-w"])
}

/// In its input, and not in what everybody can see of a program that runs.
fn mac_put(maker: &str, key: &Key) -> Order {
    let safe = key.tell().replace('\\', "\\\\").replace('"', "\\\"");
    Order { input: format!("add-generic-password -U -s {SERVICE} -a {maker} -w \"{safe}\"\n").into_bytes(), ..mac(&["-i"]) }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_key_is_never_in_what_can_be_seen() {
        let key = Key::new(" gsk_inventada\"1 \n").expect("a key");
        assert_eq!((format!("{key:?}"), key.odd("groq"), key.odd("openai")), ("Key(…)".to_owned(), false, true));
        assert!(Key::new("").is_none() && Key::new("a b").is_none() && Key::new("a\r\nHost: x").is_none() && Key::new("chavé").is_none());
        if cfg!(not(windows)) {
            let stored = Order { input: key.tell().as_bytes().to_vec(), ..linux(&["store"]) };
            for order in [mac_put("groq", &key), stored] {
                assert!(!order.args.iter().any(|a| a.to_string_lossy().contains("inventada")) && !format!("{order:?}").contains("inventada"));
            }
        }
        assert_eq!((variable("opencode-go").as_str(), known("own"), known("../x")), ("BOXBOX_CHAVE_OPENCODE_GO", false, false));
    }

    /// In a folder of its own, with a key that was made up.
    #[test]
    #[cfg(windows)]
    fn the_file_is_closed_and_comes_back() {
        let folder = std::env::temp_dir().join(format!("boxbox-chaves-{}", std::process::id()));
        let ring = Ring { folder: Some(folder.clone()) };
        let key = Key::new("sk-or-inventada").expect("a key");
        assert_eq!(ring.put("openrouter", Some(&key)), Ok(()));
        let bytes = std::fs::read(folder.join("chave-openrouter.dat")).expect("a file");
        assert!(!bytes.windows(9).any(|w| w == b"inventada") && ring.kept("openrouter") == Some(key));
        assert!(ring.put("openrouter", None).is_ok() && ring.kept("openrouter").is_none() && ring.put("nada", None).is_err());
        let _ = std::fs::remove_dir_all(folder);
    }
}
