//! conversa.json on the disk, the same file that the program with the window writes: one at a time, never over one that did not open,
//! and what no longer fits goes to the file of old conversations before it leaves this one. `Diary.Edit` and `Past.Add` of the C#.
use crate::{chest, home, store};
use boxbox_agente::diary::{Diary, FILE, PAST};
use boxbox_agente::json::Json;
use boxbox_agente::lang::t;
use boxbox_agente::tr;
use boxbox_sistema::registry::{self, Hive};
use boxbox_sistema::turn;
use std::collections::HashSet;
use std::fs::{create_dir_all, metadata, read, remove_file, File, OpenOptions};
use std::io::{ErrorKind, Read, Result, Seek, SeekFrom, Write};
use std::path::{Path, PathBuf};
use std::thread::sleep;
use std::time::{Duration, SystemTime};

/// Past this, years of talk, the older half goes.
const MOST: u64 = 24 << 20;
/// Small pieces at the end, before they become a few large ones.
const LOOSE: usize = 150;
const TURN: Duration = Duration::from_secs(15);

#[derive(Debug, Clone)]
pub struct Book {
    file: PathBuf,
}

/// Where the program with the window keeps its things, when it is in this computer; the folder of this one when it is not.
fn folder() -> Option<PathBuf> {
    if let Some(given) = std::env::var_os("BOXBOX_PASTA").map(PathBuf::from).filter(|p| p.is_absolute()) {
        return Some(given);
    }
    let own = home::file()?.parent()?.to_owned();
    let listed = registry::text(Hive::Person, r"Software\Microsoft\Windows\CurrentVersion\Uninstall\BoxBox", "InstallLocation").map(PathBuf::from);
    let usual = std::env::var_os("LOCALAPPDATA").map(|l| PathBuf::from(l).join("Programs").join("BoxBox"));
    let installed = |f: &PathBuf| cfg!(windows) && f.is_absolute() && f.join("BoxBox.exe").is_file();
    Some(listed.into_iter().chain(usual).find(installed).unwrap_or(own))
}

impl Book {
    pub fn here() -> Option<Book> {
        Some(Book { file: folder()?.join(FILE) })
    }

    pub fn at(folder: &Path) -> Book {
        Book { file: folder.join(FILE) }
    }

    pub fn folder(&self) -> &Path {
        self.file.parent().unwrap_or(&self.file)
    }

    /// A file of this name in the same folder.
    pub fn beside(&self, name: &str) -> PathBuf {
        self.file.with_file_name(name)
    }

    /// When it was written and how big it is, to know that somebody changed it without reading it.
    pub fn mark(&self) -> Option<(SystemTime, u64)> {
        let m = metadata(&self.file).ok()?;
        Some((m.modified().ok()?, m.len()))
    }

    /// What is there. An error when it is there and did not open: then nothing is written over it.
    pub fn read(&self) -> std::result::Result<Diary, String> {
        let name = self.file.display();
        let sound = |b: &[u8]| Diary::read(std::str::from_utf8(b).ok()?);
        let mut bytes = Vec::new();
        // Whoever does not wait for a turn can be caught in the middle of writing: nothing is called broken before it was read three
        // times.
        for wait in [0, 60, 60] {
            sleep(Duration::from_millis(wait));
            let got = store::load(&self.file).map_err(|e| tr!("O arquivo da conversa está aqui e não abriu, então não mexi nele: {} ({})", name, e))?;
            let Some(got) = got else { return Ok(Diary::default()) };
            if let Some(d) = sound(&got) {
                return Ok(d);
            }
            bytes = got;
        }
        let before = || store::load(&store::beside(&self.file, store::COPY)).ok().flatten().and_then(|b| sound(&b));
        // The power went out while it was being written: the size is there and the words are not.
        if bytes.iter().all(|b| b.is_ascii_whitespace() || *b == 0) {
            return Ok(before().unwrap_or_default());
        }
        let kept = store::aside(&self.file);
        before().filter(|_| kept).ok_or_else(|| tr!("O arquivo da conversa está estragado, então não mexi nele: {}. Para começar outro, mude o nome desse", name))
    }

    /// Reads, lets it be changed and writes it back if it was. Nobody else changes it in the meantime.
    pub fn edit<T>(&self, change: impl FnOnce(&mut Diary) -> T) -> std::result::Result<T, String> {
        let cannot = |e: std::io::Error| tr!("Não consegui guardar a conversa: {}", e);
        let folder = self.file.parent().unwrap_or(Path::new("."));
        create_dir_all(folder).map_err(cannot)?;
        let _turn = turn::take("BoxBox.Diary", &store::beside(&self.file, ".caderno"), TURN).map_err(|e| match e.kind() {
            ErrorKind::WouldBlock => t("Outro programa está mexendo na conversa e não soltou. Tente de novo daqui a pouco."),
            _ => cannot(e),
        })?;
        let mut d = self.read()?;
        let had = d.sizes();
        let got = change(&mut d);
        let less = d.sizes().iter().zip(&had).any(|(now, had)| now < had);
        // The old ones first: a sentence is always in at least one of the two files.
        if d.keeps_past() && !d.fallen.is_empty() && self.add(&d.fallen).is_err() {
            d.back();
        }
        if d.dirty {
            store::put(&self.file, d.write().as_bytes(), !less).map_err(cannot)?;
            // What was erased does not stay in the copy either.
            if less {
                let _ = remove_file(store::beside(&self.file, store::COPY));
            }
        }
        Ok(got)
    }

    fn past(&self) -> PathBuf {
        self.file.with_file_name(PAST)
    }

    /// Puts the lines that fell off the conversation in the file of the old ones. Those already there, from a time when only the
    /// conversation could not be written, do not go twice.
    fn add(&self, lines: &[Json]) -> Result<()> {
        let file = self.past();
        let _turn = store::held(&file);
        let end = tail(&file)?;
        let fresh: Vec<String> = lines.iter().filter(|l| !end.lines.contains(&same(l))).map(Json::write).collect();
        if fresh.is_empty() {
            return Ok(());
        }
        let (big, mut torn) = (metadata(&file).is_ok_and(|m| m.len() > MOST), end.torn);
        if big || end.pieces >= LOOSE {
            let all = chest::unrowed(&String::from_utf8_lossy(&read(&file)?));
            store::placed(&file, &chest::rows(&all[if big { all.len() / 2 } else { 0 }..])?, false)?;
            torn = false;
        }
        let mut more = chest::rows(&fresh)?;
        // The last time was cut in the middle: only that line is lost.
        if torn {
            more.insert(0, b'\n');
        }
        let mut how = OpenOptions::new();
        how.append(true).create(true);
        #[cfg(unix)]
        std::os::unix::fs::OpenOptionsExt::mode(&mut how, 0o600);
        let mut out = how.open(&file)?;
        let was = out.metadata()?.len();
        let wrote = out.write_all(&more).and_then(|()| out.sync_all());
        if wrote.is_err() {
            let _ = out.set_len(was);
        }
        wrote
    }

    /// Every old line. A piece that is not one is skipped.
    pub fn old(&self) -> Vec<Json> {
        let bytes = read(self.past()).unwrap_or_default();
        chest::unrowed(&String::from_utf8_lossy(&bytes)).iter().filter_map(|l| Json::read(l)).filter(|l| l.get("Text").and_then(Json::str).is_some()).collect()
    }
}

/// What makes two lines the same one: `Past.Key`. Never the text of it, because the C# changes the order of the names from one time to
/// the next, and leaves out nothing where this one leaves out what is empty.
fn same(line: &Json) -> Vec<String> {
    let given = |n: &str| line.get(n).filter(|x| **x != Json::Null);
    let yes = |n: &str| given(n).is_some_and(|x| *x == Json::Bool(true));
    let words = ["Text", "Time", "Topic", "Steps", "By", "With"].map(|n| given(n).map_or("\u{1}".to_owned(), Json::write));
    [yes("Mine"), yes("Out")].map(|x| x.to_string()).into_iter().chain(words).collect()
}

/// The last part of the file, open, enough to know what the last time left there.
#[derive(Default)]
struct End {
    lines: HashSet<Vec<String>>,
    /// How many closed pieces are in it.
    pieces: usize,
    /// It does not end where a line ends.
    torn: bool,
}

fn tail(file: &Path) -> Result<End> {
    let mut f = match File::open(file) {
        Err(e) if e.kind() == ErrorKind::NotFound => return Ok(End::default()),
        f => f?,
    };
    let from = f.metadata()?.len().saturating_sub(262_144);
    f.seek(SeekFrom::Start(from))?;
    let mut b = Vec::new();
    f.read_to_end(&mut b)?;
    let text = String::from_utf8_lossy(&b);
    let pieces = text.lines().filter(|l| chest::is_row(l)).count();
    let lines = chest::unrowed(&text).iter().filter_map(|l| Json::read(l)).filter(|l| matches!(l, Json::Map(_))).map(|l| same(&l)).collect();
    Ok(End { lines, pieces, torn: !b.is_empty() && !b.ends_with(b"\n") })
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::chat::rules;
    use boxbox_agente::clock::Moment;
    use boxbox_agente::diary::How;
    use std::fs::write;

    fn place(name: &str) -> (PathBuf, Book) {
        let folder = std::env::temp_dir().join(format!("boxbox-caderno-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        create_dir_all(&folder).expect("a folder");
        (folder.clone(), Book::at(&folder))
    }

    fn day() -> Moment {
        Moment::new(2026, 12, 30, 9, 12).expect("a day")
    }

    fn says(book: &Book, what: &str) -> Option<String> {
        book.edit(|d| rules(what, d, day(), &Vec::new)).expect("it is written")
    }

    #[test]
    fn what_this_does_not_know_goes_back_as_it_came() {
        let (folder, book) = place("campos");
        let was = r#"{"Notes":[{"Text":"Regar","Time":"2026-01-01 08:00:00","Cor":"azul"}],"Setup":{"Wake":"Box Box","Volume":80,"Rules":[{"Id":"vendas","On":true}]},"Trip":null,"Shopping":[{"Name":"Café","Done":false,"Preço":12.50}],"Novo":{"a":[1,9007199254740993,"x\u0027y"]},"Budget":0}"#;
        write(folder.join(FILE), format!("\u{feff}{was}")).expect("written");
        assert_eq!(says(&book, "tira o café da lista").as_deref(), Some("Risquei café. Não falta mais nada."));
        let now = store::text(&folder.join(FILE)).expect("read");
        assert_eq!(now, was.replace("\"Done\":false", "\"Done\":true").replace("12.50", "12.5").replace("\\u0027", "'"));
        assert_eq!(store::text(&folder.join("conversa.json.copia")).expect("the one of before"), format!("\u{feff}{was}"));
        // Nothing changed, and nothing is written.
        let mark = book.mark();
        assert_eq!((says(&book, "lista de compras").as_deref(), book.mark()), (Some("A lista de compras está vazia."), mark));
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn one_that_did_not_open_stays() {
        let (folder, book) = place("estragado");
        for bad in ["{\"Notes\":[", "[]", "texto", "{} x"] {
            write(folder.join(FILE), bad).expect("written");
            let why = book.edit(|d| rules("anota regar", d, day(), &Vec::new)).expect_err("it is broken");
            assert!(why.contains("não mexi nele"), "{why}");
            assert_eq!(read(folder.join(FILE)).expect("read"), bad.as_bytes());
        }
        // The version of before takes the place, and the broken one is kept apart.
        write(folder.join("conversa.json.copia"), r#"{"Notes":[{"Text":"Antiga","Time":"2026-01-01 08:00:00"}]}"#).expect("written");
        assert_eq!(says(&book, "minhas notas").as_deref(), Some("Suas notas:\n• Antiga"));
        assert_eq!(says(&book, "anota regar").as_deref(), Some("Anotado: regar."));
        assert_eq!(store::text(&folder.join("conversa.json.invalido")).expect("kept"), "{} x");
        // Only zeros: the light went out.
        let _ = remove_file(folder.join("conversa.json.copia"));
        write(folder.join(FILE), [0; 300]).expect("written");
        assert_eq!(says(&book, "minhas notas").as_deref(), Some("Você ainda não anotou nada."));
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn two_programs_at_once_lose_nothing() {
        let (folder, book) = place("juntos");
        let hands: Vec<_> = (0..4)
            .map(|who| {
                let book = book.clone();
                std::thread::spawn(move || (0..12).for_each(|i| assert!(says(&book, &format!("anota coisa {who} {i}")).is_some())))
            })
            .collect();
        for h in hands {
            h.join().expect("a hand");
        }
        let d = Json::read(&store::text(&folder.join(FILE)).expect("read")).expect("JSON");
        assert_eq!(d.get("Notes").map(|n| n.list().len()), Some(48));
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn the_old_lines_go_to_their_file_and_are_found() {
        let (folder, book) = place("antigas");
        let how = || How { quick: true, ..How::default() };
        let talk = |i: i64| book.edit(|d| (d.heard(true, &format!("pergunta {i} sobre tomate"), day().plus(i * 60), &how()), d.heard(false, &format!("resposta {i}"), day().plus(i * 60), &how())));
        for i in 0..50 {
            talk(i).expect("written");
        }
        assert_eq!(book.old().len(), 20);
        let got = book.edit(|d| rules("o que a gente falou sobre pergunta 3", d, day().plus(9000), &|| book.old())).expect("read");
        assert!(got.as_deref().is_some_and(|s| s.contains("“pergunta 3 sobre tomate” resposta 3")), "{got:?}");
        // The same line does not go twice, and a cut one only loses itself.
        let first = book.old();
        book.add(&first[18..]).expect("nothing new");
        assert_eq!(book.old().len(), 20);
        // Nor when the C# wrote it, with the names in another order and the empty ones there.
        let was = r#"{"Out":false,"Steps":null,"Text":"às 7h","Topic":"dia","With":["a.txt"],"By":null,"Time":"2026-01-01 08:00:00","Mine":true}"#;
        let same = r#"{"Mine":true,"Text":"\u00e0s 7h","Time":"2026-01-01 08:00:00","Topic":"dia","With":["a.txt"]}"#;
        let other = r#"{"Mine":true,"Text":"às 7h","Time":"2026-01-01 08:00:00","Topic":"dia","With":["b.txt"]}"#;
        for (l, many) in [(was, 21), (same, 21), (other, 22), (was, 22)] {
            book.add(&[Json::read(l).expect("JSON")]).expect("written");
            assert_eq!(book.old().len(), many, "{l}");
        }
        let mut out = OpenOptions::new().append(true).open(book.past()).expect("open");
        out.write_all(b"{\"Mine\":tr").expect("half");
        drop(out);
        talk(60).expect("written");
        assert_eq!(book.old().len(), 24);
        // Nothing of it can be read on the disk, and many small pieces become a few.
        assert!(!read(book.past()).expect("there").windows(6).any(|w| w == b"tomate"));
        for i in 0..160 {
            book.add(&[Json::read(&format!("{{\"Text\":\"linha {i}\",\"Mine\":true}}")).expect("JSON")]).expect("written");
        }
        assert!(book.old().len() == 184 && String::from_utf8_lossy(&read(book.past()).expect("there")).lines().count() < 60);
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn what_was_erased_is_not_in_the_copy() {
        let (folder, book) = place("apagado");
        says(&book, "lembra que minha chave fica no vaso");
        says(&book, "anota regar");
        assert!(folder.join("conversa.json.copia").exists());
        assert_eq!(says(&book, "esquece que minha chave fica no vaso").as_deref(), Some("Esqueci: minha chave fica no vaso."));
        let now = store::text(&folder.join(FILE)).expect("read");
        assert!(!folder.join("conversa.json.copia").exists() && !now.contains("vaso") && now.contains("Refused"), "{now}");
        let _ = std::fs::remove_dir_all(folder);
    }
}
