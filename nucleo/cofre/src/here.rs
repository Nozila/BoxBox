//! This computer: its chip, its Windows and its clipboard.
use crate::fault::{Fault, Result};
use crate::fields::{Fields, Secret};
use crate::keeper::Board;
use crate::locks::Device;
use crate::seal::{self, random, Suite, KEY};
use boxbox_sistema::board;
use boxbox_sistema::chip::{Chip, Keep};
use boxbox_sistema::vault;
use std::time::Duration;

const NAME: &str = "BoxBox-cofre-1";
/// How long what was copied waits to be pasted.
const STAYS: Duration = Duration::from_secs(20);

fn system(e: &std::io::Error) -> Fault {
    Fault::System(e.raw_os_error().unwrap_or(-1))
}

/// Closed twice. Outside by Windows (DPAPI), for the account that this runs in: that is all symmetric, and a quantum computer does not
/// change it. Inside with a key that only the chip opens: that one is RSA, which a quantum computer would open, and alone it would not
/// do. Both are needed, so who takes the disk needs the chip too, and who one day breaks RSA still has the other in front.
pub struct Here {
    chip: Option<Chip>,
}

impl Here {
    /// Without a chip it is only Windows, and `id` says so.
    pub fn new(machine: bool) -> Here {
        Here { chip: Chip::open(Keep::Chip, NAME, machine).ok() }
    }
    pub fn has_chip(&self) -> bool {
        self.chip.is_some()
    }
}

impl Device for Here {
    fn id(&self) -> u8 {
        if self.chip.is_some() { 2 } else { 1 }
    }
    fn wrap(&self, open: &[u8]) -> Result<Vec<u8>> {
        let mut f = Fields::new();
        match &self.chip {
            Some(c) => {
                let key = zeroize::Zeroizing::new(random::<KEY>()?);
                f.put(2, c.close(&key[..]).map_err(|e| system(&e))?);
                f.put(3, seal::seal(Suite::Aes, &key[..], "chip", &[], open)?);
            }
            None => f.put(1, open),
        }
        vault::close(f.pack().bytes()).map_err(|e| system(&e))
    }
    fn unwrap(&self, closed: &[u8]) -> Result<Secret> {
        let f = Secret::new(vault::open(closed).map_err(|_| Fault::Broken)?);
        let f = Fields::read(f.bytes()).ok_or(Fault::Broken)?;
        match (f.get(1), f.get(2), f.get(3), &self.chip) {
            (Some(open), None, None, _) => Ok(Secret::from(open)),
            (None, Some(key), Some(body), Some(c)) => {
                let key = Secret::new(c.open_(key).map_err(|_| Fault::Broken)?);
                seal::open(Suite::Aes, key.bytes(), "chip", &[], body)
            }
            _ => Err(Fault::Broken),
        }
    }
}

/// The clipboard of who runs this.
pub struct Clip;
impl Board for Clip {
    fn put(&mut self, value: &Secret) -> Result<()> {
        let token = board::put(value.text().ok_or(Fault::Broken)?).map_err(|e| system(&e))?;
        std::thread::spawn(move || {
            std::thread::sleep(STAYS);
            (0..20).any(|_| board::forget(&token) || {
                std::thread::sleep(Duration::from_millis(500));
                false
            })
        });
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn this_windows_opens_what_it_closed() {
        let h = Here { chip: None };
        let shut = h.wrap(b"Lua Torta").expect("it closes");
        assert_eq!(h.unwrap(&shut).expect("it opens").bytes(), b"Lua Torta");
        assert!(!shut.windows(9).any(|w| w == b"Lua Torta") && h.unwrap(b"outra coisa").is_err());
    }

    /// With a key that Windows keeps in the place of the chip: the path is the same.
    #[test]
    fn with_a_chip_both_are_needed() {
        let name = format!("boxbox-cofre-teste-{}", std::process::id());
        let with = |n: &str| Here { chip: Some(Chip::open(Keep::Soft, n, false).expect("a key")) };
        let (mine, other) = (with(&name), with(&format!("{name}-b")));
        let shut = mine.wrap(b"Lua Torta").expect("it closes");
        assert_eq!((mine.id(), mine.unwrap(&shut).expect("it opens").bytes()), (2, &b"Lua Torta"[..]));
        assert_eq!(other.unwrap(&shut), Err(Fault::Broken), "another chip");
        assert_eq!(Here { chip: None }.unwrap(&shut), Err(Fault::Broken), "no chip");
        // Who opens the line of Windows still finds the inside closed.
        let inside = vault::open(&shut).expect("it opens");
        assert!(!inside.windows(9).any(|w| w == b"Lua Torta"));
        for h in [mine, other] {
            h.chip.expect("a key").delete().expect("it goes away");
        }
    }
}
