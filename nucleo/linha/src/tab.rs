//! consumo.json, the running tab of the AIs, that the C# also writes: one program at a time, and never in the way of an answer. What
//! the disk refuses is kept here for as long as the program is open.
use crate::home;
use boxbox_agente::bill::Bill;
use boxbox_agente::relief::Ledger;
use boxbox_sistema::turn;
use std::cell::RefCell;
use std::fs::read_to_string;
use std::io::ErrorKind;
use std::path::PathBuf;
use std::time::Duration;

pub const FILE: &str = "consumo.json";

pub struct Tab {
    file: Option<PathBuf>,
    apart: RefCell<Option<Bill>>,
}

impl Tab {
    pub fn at(file: Option<PathBuf>) -> Tab {
        Tab { file, apart: RefCell::new(None) }
    }

    /// None when it is there and could not be understood: then it stays as it is.
    fn read(&self) -> Option<Bill> {
        match read_to_string(self.file.as_deref()?) {
            Ok(text) => Bill::load(&text),
            Err(e) if e.kind() == ErrorKind::NotFound => Some(Bill::default()),
            Err(_) => None,
        }
    }

    fn write(&self, change: &mut dyn FnMut(&mut Bill)) -> Option<()> {
        let file = self.file.as_deref()?;
        std::fs::create_dir_all(file.parent()?).ok()?;
        let _turn = turn::take("BoxBox.Bill", file, Duration::from_millis(1500)).ok()?;
        let mut bill = self.read()?;
        change(&mut bill);
        bill.sweep(home::now().seconds());
        home::write(file, bill.save().as_bytes()).ok()
    }
}

impl Ledger for Tab {
    fn now(&self) -> Bill {
        self.apart.borrow().clone().or_else(|| self.read()).unwrap_or_default()
    }

    fn edit(&self, change: &mut dyn FnMut(&mut Bill)) {
        let was = self.now();
        if self.write(change).is_some() {
            *self.apart.borrow_mut() = None;
            return;
        }
        let mut bill = was;
        change(&mut bill);
        *self.apart.borrow_mut() = Some(bill);
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::bill::Usage;

    #[test]
    fn it_is_written_and_what_is_broken_stays() {
        let folder = std::env::temp_dir().join(format!("boxbox-consumo-{}", std::process::id()));
        let (file, now) = (folder.join(FILE), home::now().seconds());
        let mut adds = |b: &mut Bill| b.add("groq", Some("a"), &Usage { read: Some(7), wrote: Some(1), cost: None }, 5, &[], now);
        Tab::at(Some(file.clone())).edit(&mut adds);
        Tab::at(Some(file.clone())).edit(&mut adds);
        assert_eq!(Tab::at(Some(file.clone())).now().day("groq", Some("a"), now).read, 14);
        std::fs::write(&file, "{quebrado").expect("it is written");
        let tab = Tab::at(Some(file.clone()));
        tab.edit(&mut adds);
        tab.edit(&mut adds);
        assert_eq!((tab.now().day("groq", Some("a"), now).read, read_to_string(&file).ok().as_deref()), (14, Some("{quebrado")));
        let _ = std::fs::remove_dir_all(folder);
    }
}
