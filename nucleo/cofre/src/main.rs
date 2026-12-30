//! Who keeps the chest, in a program of its own. It is started by Windows, as Windows, answers only Box Box, and has no window.
#[cfg(windows)]
fn main() -> std::process::ExitCode {
    let asked: Vec<String> = std::env::args().skip(1).collect();
    match asked.first().map(String::as_str) {
        Some("servir") => windows::serve(),
        Some("chip") => {
            println!("{}", if boxbox_cofre::here::Here::new(false).has_chip() { "com chip de segurança" } else { "sem chip de segurança" });
            std::process::ExitCode::SUCCESS
        }
        _ => {
            println!("boxbox-cofre guarda as contas do Box Box. Quem abre este programa é o Windows.");
            std::process::ExitCode::from(2)
        }
    }
}

#[cfg(not(windows))]
fn main() -> std::process::ExitCode {
    println!("Neste sistema o cofre ainda não tem um programa só dele.");
    std::process::ExitCode::from(2)
}

#[cfg(windows)]
mod windows {
    use boxbox_cofre::fault::Result;
    use boxbox_cofre::here::Here;
    use boxbox_cofre::locks::Device;
    use boxbox_cofre::serve::{neighbour, read, write, Service, PIPE};
    use boxbox_cofre::wire::Internet;
    use boxbox_sistema::hall::{self, Hall};
    use std::collections::HashMap;
    use std::path::PathBuf;
    use std::process::ExitCode;
    use std::sync::atomic::{AtomicUsize, Ordering};
    use std::sync::{Arc, Mutex, PoisonError};
    use std::time::SystemTime;

    const CROWD: usize = 64;

    #[allow(clippy::unnecessary_wraps, reason = "it is what the service asks for")]
    fn device() -> Result<Box<dyn Device + Send>> {
        Ok(Box::new(Here::new(true)))
    }

    pub fn serve() -> ExitCode {
        if hall::me().ok().as_deref() != Some(hall::SYSTEM) {
            eprintln!("Só o Windows abre esta parte.");
            return ExitCode::from(3);
        }
        match run() {
            Ok(()) => ExitCode::SUCCESS,
            Err(why) => {
                eprintln!("{why}");
                ExitCode::from(4)
            }
        }
    }

    /// Not from a variable: this one could be changed by who starts it.
    fn root() -> std::io::Result<PathBuf> {
        let at = PathBuf::from(r"C:\ProgramData\BoxBox-Cofre");
        hall::room(&at)?;
        Ok(at)
    }

    fn run() -> std::result::Result<(), Box<dyn std::error::Error>> {
        let (root, mine, road) = (root()?, std::env::current_exe()?, Arc::new(Internet::new()?));
        let mut hall = Hall::open(PIPE, hall::RULES)?;
        let (people, crowd) = (Mutex::new(HashMap::<String, Arc<Service>>::new()), Arc::new(AtomicUsize::new(0)));
        loop {
            let Ok((mut pipe, who)) = hall.wait() else { continue };
            // The path is what Windows says of the program that came, and that folder only an administrator changes.
            if !neighbour(&mine, who.file.as_ref()) || crowd.load(Ordering::Acquire) >= CROWD {
                continue;
            }
            let service = {
                let mut all = people.lock().unwrap_or_else(PoisonError::into_inner);
                match all.get(&who.user) {
                    Some(s) => s.clone(),
                    None => {
                        let at = root.join(&who.user);
                        std::fs::create_dir_all(&at)?;
                        all.entry(who.user.clone()).or_insert(Arc::new(Service::new(&at, Some(device), road.clone()))).clone()
                    }
                }
            };
            crowd.fetch_add(1, Ordering::AcqRel);
            let crowd = crowd.clone();
            std::thread::spawn(move || {
                while let Ok(Some(ask)) = read(&mut pipe) {
                    let now = SystemTime::now().duration_since(SystemTime::UNIX_EPOCH).map_or(0, |d| d.as_secs());
                    if write(&mut pipe, &service.answer(&ask, now)).is_err() {
                        break;
                    }
                }
                crowd.fetch_sub(1, Ordering::AcqRel);
            });
        }
    }
}
