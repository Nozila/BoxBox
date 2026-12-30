//! `avisa ligar`: what was marked is told also after the computer was turned off and on. Only when the person asks: a file in the folder
//! where the system looks for what opens with the session of this person, without any permission of the administrator, and taking it off
//! is erasing that file. What was opened by it ends by itself when the file is gone.
use crate::book::Book;
use boxbox_agente::lang::t;
use boxbox_agente::tr;
use boxbox_sistema::process;
use std::fs::{create_dir_all, read_to_string, remove_file, rename, write};
use std::io::ErrorKind;
use std::path::{Path, PathBuf};
use std::time::Duration;

/// Told to the one that opens by itself: it writes nothing in the terminal, because there is none.
pub const ALONE: &str = "--sozinho";
/// It is in every file that is made here. One of this name without it is of somebody else, and stays as it is.
const MINE: &str = "Box Box, avisos";
const HOW: &str = "Agora os avisos abrem sozinhos com o computador, e já estão ligados. Para desligar: boxbox-linha avisa desligar";
const WINDOWS: &str = "No Windows, quem avisa e abre sozinho é o Box Box com janela: ligue em Ajustes, em Abrir com o Windows.";
const NO_NOTICE: &str = "Falta o notify-send, que mostra o aviso na tela. Ele vem no pacote libnotify-bin (Debian, Ubuntu) ou libnotify (Fedora, Arch). Instale e peça de novo. Não liguei nada.";
const LOOSE: &str = "O programa está numa pasta que o sistema apaga ou muda de lugar. Ponha ele numa pasta fixa e peça de novo. Não liguei nada.";
const NOWHERE: &str = "Não achei a pasta do que abre com o computador. Não liguei nada.";

/// Where the file is in this system. None where it is another program that does this.
fn place() -> Option<PathBuf> {
    let from = |name: &str| std::env::var_os(name).map(PathBuf::from).filter(|p| p.is_absolute());
    if cfg!(target_os = "macos") {
        return Some(from("HOME")?.join("Library/LaunchAgents/com.boxbox.avisa.plist"));
    }
    Some(from("XDG_CONFIG_HOME").or_else(|| Some(from("HOME")?.join(".config")))?.join("autostart/boxbox-avisa.desktop"))
}

/// One of the parts of the line of a .desktop: between quotes, with what its rules ask for before each sign, and then what the rules of
/// the value ask for before each bar.
fn quoted(s: &str) -> String {
    let mut out = String::from("\"");
    for c in s.chars() {
        match c {
            '"' | '`' | '$' => out.extend(['\\', '\\', c]),
            '\\' => out += "\\\\\\\\",
            '%' => out += "%%",
            c => out.push(c),
        }
    }
    out + "\""
}

fn desktop(program: &str, folder: &str) -> String {
    format!("[Desktop Entry]\nType=Application\nName={MINE}\nExec={} avisa {ALONE} {}\nTerminal=false\nNoDisplay=true\nX-GNOME-Autostart-enabled=true\n", quoted(program), quoted(folder))
}

fn agent(program: &str, folder: &str) -> String {
    let safe = |s: &str| s.replace('&', "&amp;").replace('<', "&lt;").replace('>', "&gt;");
    let args: String = [program, "avisa", ALONE, folder].map(|a| format!("\n    <string>{}</string>", safe(a))).concat();
    format!("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n<!-- {MINE} -->\n<plist version=\"1.0\">\n<dict>\n  <key>Label</key>\n  <string>com.boxbox.avisa</string>\n  <key>ProgramArguments</key>\n  <array>{args}\n  </array>\n  <key>RunAtLoad</key>\n  <true/>\n  <key>ProcessType</key>\n  <string>Background</string>\n</dict>\n</plist>\n")
}

/// What is there now: None when nothing is, and whether it is ours.
fn there(file: &Path) -> Result<Option<bool>, String> {
    match read_to_string(file) {
        Ok(s) => Ok(Some(s.contains(MINE))),
        Err(e) if e.kind() == ErrorKind::NotFound => Ok(None),
        Err(e) if e.kind() == ErrorKind::InvalidData => Ok(Some(false)),
        Err(e) => Err(tr!("Não consegui ler {}: {}", file.display(), e)),
    }
}

/// It is still to be there. An error of the disk is not a no.
pub fn on() -> bool {
    place().is_some_and(|f| !matches!(there(&f), Ok(None | Some(false))))
}

fn other(file: &Path) -> String {
    tr!("Já existe outro arquivo com esse nome, e não é meu. Não mexi nele: {}", file.display())
}

fn put(file: &Path, program: &str, folder: &str) -> Result<(), String> {
    if there(file)? == Some(false) {
        return Err(other(file));
    }
    let what = if file.extension().is_some_and(|e| e == "plist") { agent(program, folder) } else { desktop(program, folder) };
    let beside = file.with_extension("novo");
    let made = file.parent().map_or(Ok(()), create_dir_all).and_then(|()| write(&beside, what)).and_then(|()| rename(&beside, file));
    made.map_err(|e| {
        let _ = remove_file(&beside);
        tr!("Não consegui ligar os avisos: {}", e)
    })
}

fn take(file: &Path) -> Result<String, String> {
    match there(file)? {
        None => Ok(t("Os avisos já não abriam sozinhos. Não mudei nada.")),
        Some(false) => Err(other(file)),
        Some(true) => remove_file(file).map(|()| t("Os avisos não abrem mais sozinhos com o computador, e o que estava ligado assim já vai parar.")).map_err(|e| tr!("Não consegui desligar os avisos: {}", e)),
    }
}

/// A place where the program will not be tomorrow: the one that the Mac makes for what was just downloaded, and the temporary ones.
fn loose(program: &Path) -> bool {
    program.starts_with(std::env::temp_dir()) || program.starts_with("/tmp") || program.components().any(|c| c.as_os_str() == "AppTranslocation") || program.starts_with("/Volumes") || program.starts_with("/media")
}

pub fn turn_on(book: &Book) -> Result<String, String> {
    if cfg!(windows) {
        return Err(t(WINDOWS));
    }
    if cfg!(target_os = "linux") && !Path::new("/usr/bin/notify-send").exists() {
        return Err(t(NO_NOTICE));
    }
    let program = std::env::current_exe().map_err(|e| tr!("Não consegui ligar os avisos: {}", e))?;
    if loose(&program) {
        return Err(t(LOOSE));
    }
    let file = place().ok_or_else(|| t(NOWHERE))?;
    let (Some(path), Some(folder)) = (program.to_str(), book.folder().to_str()) else { return Err(t(LOOSE)) };
    if path.contains('\n') || folder.contains('\n') {
        return Err(t(LOOSE));
    }
    put(&file, path, folder)?;
    // From now on, and not only after the next time that the computer is turned on. One that is already open goes on, and this one ends.
    let args = ["avisa".into(), ALONE.into(), book.folder().into()];
    if process::open(&program, &args, "BOXBOX_", Duration::ZERO).is_err() {
        return Ok(t("Os avisos vão abrir sozinhos na próxima vez que você entrar no computador. Até lá, deixe aberto: boxbox-linha avisa"));
    }
    Ok(t(HOW))
}

pub fn turn_off() -> Result<String, String> {
    if cfg!(windows) {
        return Err(t(WINDOWS));
    }
    place().map_or_else(|| Err(t(NOWHERE)), |f| take(&f))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn it_is_put_and_taken_and_what_is_of_others_stays() {
        let folder = std::env::temp_dir().join(format!("boxbox-abre-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        for name in ["autostart/boxbox-avisa.desktop", "LaunchAgents/com.boxbox.avisa.plist"] {
            let file = folder.join(name);
            assert!(take(&file).is_ok_and(|s| s.starts_with("Os avisos já não abriam")));
            put(&file, "/home/ana/meus programas/boxbox-linha", "/home/ana/a & b").expect("it is put");
            put(&file, "/home/ana/boxbox-linha", "/home/ana/a & b").expect("it is put again");
            let says = read_to_string(&file).expect("it is there");
            assert!(says.contains("/home/ana/boxbox-linha") && says.contains(ALONE) && !says.contains("meus programas"), "{says}");
            assert_eq!(std::fs::read_dir(file.parent().expect("a folder")).expect("a folder").count(), 1);
            assert!(take(&file).is_ok_and(|s| s.starts_with("Os avisos não abrem mais")) && !file.exists());
            write(&file, "[Desktop Entry]\nName=Outra coisa").expect("written");
            assert!(put(&file, "/a", "/b").is_err() && take(&file).is_err() && read_to_string(&file).is_ok_and(|s| s.ends_with("Outra coisa")));
        }
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn a_path_is_only_a_path() {
        assert_eq!(quoted("/home/ana/50% \"x\" $HOME `id` \\ fim"), "\"/home/ana/50%% \\\\\"x\\\\\" \\\\$HOME \\\\`id\\\\` \\\\\\\\ fim\"");
        assert!(desktop("/a b", "/c").contains("\nExec=\"/a b\" avisa --sozinho \"/c\"\n"));
        assert!(agent("/a<b>&c", "/d").contains("<string>/a&lt;b&gt;&amp;c</string>\n    <string>avisa</string>\n    <string>--sozinho</string>\n    <string>/d</string>"));
        assert!(loose(&std::env::temp_dir().join("boxbox-linha")) && loose(Path::new("/private/var/folders/x/AppTranslocation/y/boxbox-linha")) && !loose(Path::new("/usr/bin/boxbox-linha")));
    }

    /// The Mac itself says whether the file is one that it takes.
    #[cfg(target_os = "macos")]
    #[test]
    fn the_mac_reads_it() {
        let file = std::env::temp_dir().join(format!("boxbox-{}.plist", std::process::id()));
        write(&file, agent("/Users/ana/a & <b>/boxbox-linha", "/Users/ana")).expect("written");
        assert!(std::process::Command::new("/usr/bin/plutil").arg("-lint").arg(&file).status().is_ok_and(|s| s.success()));
        let _ = remove_file(file);
    }
}
