//! The files with something of the person inside, closed before they touch the disk: `Crypt` of the C#, with the same first line and the
//! same names. On Windows it is DPAPI, and each of the two programs opens what the other closed. On the others there is no DPAPI: the
//! file is closed here with a key that only the keyring of the system has (Secret Service on Linux, Keychain on the Mac). Without one it
//! stays in plain words, only for its owner, and this is said and never kept quiet.
use crate::store::{self, beside, COPY};
use boxbox_agente::album::{base64, unbase64};
use boxbox_agente::diary::PAST;
use boxbox_agente::lang::t;
use std::fs::{copy, metadata, read, remove_file, rename, File, OpenOptions};
use std::io::{Error, ErrorKind, Read, Result, Write};
use std::path::Path;
use std::sync::Once;

const MARK: &str = "BOXBOX-COFRE-1";
const HEAD: &[u8] = b"BOXBOX-COFRE-1\n";
/// The plain words of before, while the closed ones take their place.
pub const OLD: &str = ".antigo";
/// The closed one, before it has its name.
const NEXT: &str = ".cofre";
/// What two versions wrote at the same time and could not be put together.
const BETWEEN: &str = ".entre-versoes";
/// The ones of `Crypt.Names`, and the cameras of this program.
const NAMES: [&str; 35] = [
    "conversa.json", "passos.json", "passos-agora.json", "passos-no-meio.json", "saiu-no-meio.txt", "rotinas.json", "desenhos.json", "desenho-antes.json", "buscas.json",
    "arquivos.json", "jogadas.json", "mesa.json", "avaliacoes.json", "avisos.json", "email.json", "casa.json", "rede.json", "portas.json", "cenas.json", "cameras.json",
    "ocorrencias.json", "tvs.json", "capa-volta.json", "amigos.json", "amigos-horas.json", "desejos.json", "desejos-gog.json", "epic-contas.json", "steam-direto.json", "steam-horas.json", "steam-visto.json",
    "steam-cartas.json", "steam-vendas.json", "steam-conquistas.json", "cameras-linha.json",
];
const ENDS: [&str; 8] = [COPY, ".novo", store::BROKEN, ".invalido-antes", ".invalido-visto", BETWEEN, OLD, NEXT];

/// Is it one of those, or the same on its way?
pub fn covers(file: &Path) -> bool {
    let mut n = file.file_name().unwrap_or_default().to_string_lossy().to_lowercase();
    loop {
        if NAMES.contains(&n.as_str()) {
            return true;
        }
        let Some(short) = ENDS.iter().find_map(|e| n.strip_suffix(e)).map(str::to_owned) else { return false };
        n = short;
    }
}

/// It was closed by another account or on another computer: here it never opens. It is kept, and not written over in silence.
#[derive(Debug)]
struct Foreign;

impl std::fmt::Display for Foreign {
    fn fmt(&self, f: &mut std::fmt::Formatter) -> std::fmt::Result {
        f.write_str(&t("Este arquivo foi fechado por outra conta, ou em outro computador."))
    }
}

impl std::error::Error for Foreign {}

fn strange() -> Error {
    Error::new(ErrorKind::InvalidData, Foreign)
}

pub fn foreign(e: &Error) -> bool {
    e.get_ref().is_some_and(|x| x.is::<Foreign>())
}

/// Nothing to do with the file: the system did not open it now.
fn not_now() -> Error {
    Error::other(t("O cofre do sistema não abriu agora, então não mexi no que está cifrado."))
}

pub fn is(b: &[u8]) -> bool {
    b.len() > HEAD.len() && b.starts_with(HEAD)
}

/// What is inside. What was never closed comes back as it is.
pub fn open(b: Vec<u8>) -> Result<Vec<u8>> {
    if is(&b) { system::unlock(&b[HEAD.len()..]) } else { Ok(b) }
}

/// Closed, or None when this system has no place for the key.
pub fn shut(b: &[u8]) -> Result<Option<Vec<u8>>> {
    Ok(system::lock(b)?.map(|c| [HEAD, &c].concat()))
}

/// Said once each time the program runs, by whoever is about to leave something in plain words.
pub fn plainly() {
    static SAID: Once = Once::new();
    if !cfg!(test) {
        SAID.call_once(|| eprintln!("{}", t("Atenção: não achei o cofre do sistema, então o que guardo de você fica em texto comum neste computador, só para a sua conta. No Linux, instale o secret-tool (libsecret-tools) e deixe o GNOME Keyring ou o KWallet aberto; no Mac, desbloqueie as Chaves.")));
    }
}

/// Closed when it can be; when not, as it is, and it is said.
pub fn best(b: &[u8]) -> Result<Vec<u8>> {
    Ok(shut(b)?.unwrap_or_else(|| {
        plainly();
        b.to_vec()
    }))
}

pub fn closed(file: &Path) -> bool {
    let mut b = Vec::new();
    File::open(file).and_then(|f| f.take(HEAD.len() as u64 + 1).read_to_end(&mut b)).is_ok() && is(&b)
}

// The file that only grows has a closed piece in each line, with one or more lines inside.

const PIECE: usize = 65_536;

pub fn is_row(line: &str) -> bool {
    line.strip_prefix(MARK).is_some_and(|r| r.starts_with(' '))
}

/// The lines inside of one piece. None: it does not open here, and has to stay as it is.
pub fn unrow(line: &str) -> Option<Vec<String>> {
    let Some(shut) = line.strip_prefix(MARK).and_then(|r| r.strip_prefix(' ')) else { return Some(vec![line.to_owned()]) };
    let text = String::from_utf8(system::unlock(&unbase64(shut)?).ok()?).ok()?;
    Some(text.split('\n').map(str::to_owned).collect())
}

/// Every line, open. The pieces that do not open here come closed, for who is going to write the file again.
pub fn unrowed(text: &str) -> Vec<String> {
    let full = |l: &&str| !l.trim_matches(['\0', ' ', '\u{feff}']).is_empty();
    text.split('\n').map(|l| l.trim_end_matches('\r')).filter(full).flat_map(|l| unrow(l).unwrap_or_else(|| vec![l.to_owned()])).collect()
}

/// The lines as they go to the disk, many in each piece. In plain words, and saying it, when there is no place for the key.
pub fn rows(lines: &[String]) -> Result<Vec<u8>> {
    fn close(now: &mut String, all: &mut String) -> Result<()> {
        if !now.is_empty() {
            match system::lock(now.as_bytes())? {
                Some(c) => all.extend([MARK, " ", &base64(&c)]),
                None => {
                    plainly();
                    all.push_str(now);
                }
            }
            all.push('\n');
            now.clear();
        }
        Ok(())
    }
    let (mut all, mut now) = (String::new(), String::new());
    for l in lines {
        if is_row(l) {
            close(&mut now, &mut all)?;
            all.extend([l, "\n"]);
            continue;
        }
        if !now.is_empty() {
            now.push('\n');
        }
        now.push_str(l);
        if now.len() > PIECE {
            close(&mut now, &mut all)?;
        }
    }
    close(&mut now, &mut all)?;
    Ok(all.into_bytes())
}

// From before: `Crypt.Settle`.

fn down(file: &Path, b: &[u8]) -> Result<()> {
    let mut how = OpenOptions::new();
    how.write(true).create(true).truncate(true);
    #[cfg(unix)]
    std::os::unix::fs::OpenOptionsExt::mode(&mut how, 0o600);
    let mut f = how.open(file)?;
    f.write_all(b)?;
    f.sync_all()
}

/// Writes over what was there and then erases it. On an SSD the disk itself decides where it writes, so this only stops who looks with
/// an ordinary program that brings erased files back.
fn wipe(file: &Path) {
    let over = |mut f: File| {
        let mut left = f.metadata()?.len();
        while left > 0 {
            let n = left.min(65_536);
            f.write_all(&vec![0; n as usize])?;
            left -= n;
        }
        f.sync_all()
    };
    let _ = OpenOptions::new().write(true).open(file).and_then(over);
    let _ = remove_file(file);
}

type Shut<'a> = &'a dyn Fn(&[u8]) -> Result<Option<Vec<u8>>>;
type Open<'a> = &'a dyn Fn(Vec<u8>) -> Result<Vec<u8>>;
type Closed<'a> = &'a dyn Fn(&Path) -> bool;

/// A fall in the middle of the change: the plain words are whole beside, and go back to their name or, when the closed one is good, go
/// away.
fn mend(file: &Path, open: Open, closed: Closed) -> Result<()> {
    let old = beside(file, OLD);
    if !old.exists() {
        if file.exists() {
            let _ = remove_file(beside(file, NEXT));
        }
        return Ok(());
    }
    if !file.exists() {
        return rename(&old, file);
    }
    if closed(file) {
        if open(read(file)?).is_ok() {
            wipe(&old);
        }
        return Ok(());
    }
    // Both in plain words: somebody that does not know the closed ones wrote after the fall. The one beside is kept too.
    let was = read(&old)?;
    if !was.is_empty() && was != read(file)? {
        down(&beside(file, BETWEEN), &best(&was)?)?;
    }
    wipe(&old);
    Ok(())
}

/// Closes one file that is still in plain words. The closed one is made beside, read back and compared, and only then takes the place;
/// the words of before only go away after the one that has the name was opened again. True when nothing is left to do. Whoever calls
/// holds the turn of the file.
pub fn settle(file: &Path) -> bool {
    settled(file, &shut, &open, &closed)
}

fn settled(file: &Path, shut: Shut, open: Open, closed: Closed) -> bool {
    let (next, old) = (beside(file, NEXT), beside(file, OLD));
    let turn = || -> Result<bool> {
        mend(file, open, closed)?;
        if !file.exists() || closed(file) {
            return Ok(true);
        }
        let was = read(file)?;
        if was.is_empty() {
            return Ok(true);
        }
        let Some(now) = shut(&was)? else { return Ok(false) };
        down(&next, &now)?;
        let was = open(was)?;
        if open(read(&next)?)? != was {
            return Ok(false);
        }
        let when = metadata(file)?.modified();
        // A copy, and not a second name of the same: it is written over when it goes away.
        copy(file, &old)?;
        store::patient(20, 15, || rename(&next, file))?;
        if !read(file).and_then(open).is_ok_and(|b| b == was) {
            rename(&old, file)?;
            return Ok(false);
        }
        if let Ok(when) = when {
            let _ = OpenOptions::new().write(true).open(file).and_then(|f| f.set_modified(when));
        }
        wipe(&old);
        Ok(true)
    };
    let good = turn().unwrap_or(false);
    if !good && file.exists() {
        let _ = remove_file(&next);
    }
    good
}

/// The file of the old conversations, from when it was in plain words or with lines that somebody added so.
pub fn settle_rows(file: &Path) -> bool {
    let words = |b: &[u8]| unrowed(&String::from_utf8_lossy(b));
    let shut = |b: &[u8]| {
        let now = rows(&words(b))?;
        Ok(String::from_utf8_lossy(&now).lines().all(is_row).then_some(now))
    };
    let closed = |f: &Path| read(f).is_ok_and(|b| String::from_utf8_lossy(&b).lines().all(|l| l.is_empty() || is_row(l)));
    settled(file, &shut, &|b| Ok(words(&b).join("\n").into_bytes()), &closed)
}

/// Everything of the folder that is still in plain words, at the start. On Windows the program with the window does it.
pub fn all(folder: &Path) {
    for n in NAMES {
        for f in ["", COPY, store::BROKEN].map(|e| folder.join(format!("{n}{e}"))) {
            if (f.exists() && !closed(&f)) || beside(&f, OLD).exists() {
                let _turn = store::held(&f);
                settle(&f);
            }
        }
    }
    let past = folder.join(PAST);
    if past.exists() || beside(&past, OLD).exists() {
        let _turn = store::held(&past);
        settle_rows(&past);
    }
}

#[cfg(not(unix))]
mod system {
    use super::{not_now, strange};
    use boxbox_sistema::vault;
    use std::io::Result;

    pub fn lock(b: &[u8]) -> Result<Option<Vec<u8>>> {
        // A refusal of a moment is asked again before anybody hears of it.
        for wait in [0, 40, 40] {
            std::thread::sleep(std::time::Duration::from_millis(wait));
            if let Ok(shut) = vault::close(b) {
                return Ok(Some(shut));
            }
        }
        Err(not_now())
    }

    /// When Windows opens what it has just closed, the fault is of the file and not of this moment.
    pub fn unlock(b: &[u8]) -> Result<Vec<u8>> {
        for wait in [0, 40, 40] {
            std::thread::sleep(std::time::Duration::from_millis(wait));
            if let Ok(open) = vault::open(b) {
                return Ok(open);
            }
        }
        Err(if vault::close(&[7]).and_then(|c| vault::open(&c)).is_ok_and(|b| b == [7]) { strange() } else { not_now() })
    }
}

#[cfg(unix)]
mod system {
    use super::{base64, not_now, strange, unbase64};
    use crate::keys::{Key, Keys, Ring, CHEST};
    use crate::{home, store};
    use boxbox_sistema::turn;
    use ring::aead::{Aad, LessSafeKey, Nonce, UnboundKey, CHACHA20_POLY1305};
    use ring::digest::{digest, SHA256};
    use ring::rand::{SecureRandom, SystemRandom};
    use std::io::Result;
    use std::path::Path;
    use std::sync::{Mutex, PoisonError};
    use std::time::{Duration, Instant};

    type Bytes = [u8; 32];
    /// What comes after the first line: how it was closed, which key it was, a number that is never used twice, and the rest.
    const KIND: &[u8] = b"BX1";
    const WHICH: usize = 8;
    const START: usize = KIND.len() + WHICH + 12;
    /// Beside the ways: the name of the key that was made here. While it is there, no other key is made: it would leave closed for good
    /// what the first one closed.
    const MADE: &str = "cofre-linha.txt";
    const AGAIN: Duration = Duration::from_secs(60);

    fn which(k: &Bytes) -> Vec<u8> {
        digest(&SHA256, k).as_ref()[..WHICH].to_vec()
    }

    fn told(ring: &dyn Keys) -> Option<Bytes> {
        unbase64(ring.get(CHEST)?.tell())?.try_into().ok()
    }

    pub(super) fn find(ring: &dyn Keys, mark: &Path, make: bool) -> Option<Bytes> {
        if let Some(k) = told(ring) {
            return Some(k);
        }
        if !make || mark.exists() {
            return None;
        }
        std::fs::create_dir_all(mark.parent()?).ok()?;
        let _turn = turn::take("BoxBox.Cofre", &store::beside(mark, ".cria"), Duration::from_secs(60)).ok()?;
        if let Some(k) = told(ring) {
            return Some(k);
        }
        let mut new: Bytes = [0; 32];
        SystemRandom::new().fill(&mut new).ok()?;
        ring.put(CHEST, Some(&Key::new(&base64(&new))?)).ok()?;
        // Kept for real, and not only accepted.
        told(ring).filter(|k| *k == new)?;
        store::put(mark, base64(&which(&new)).as_bytes(), false).ok()?;
        Some(new)
    }

    /// Asked of the system once. When it is not there, it is asked again only a minute later.
    fn key(make: bool) -> Option<Bytes> {
        static KEPT: Mutex<(Option<Bytes>, Option<Instant>)> = Mutex::new((None, None));
        if cfg!(test) {
            return Some([7; 32]);
        }
        let mut kept = KEPT.lock().unwrap_or_else(PoisonError::into_inner);
        if kept.0.is_none() && kept.1.is_none_or(|at| at.elapsed() > AGAIN) {
            kept.0 = home::file().and_then(|f| find(&Ring::here(), &f.with_file_name(MADE), make));
            // Only looking does not say that one cannot be made.
            kept.1 = (kept.0.is_none() && make).then(Instant::now);
        }
        kept.0
    }

    fn cipher(k: &Bytes) -> Result<LessSafeKey> {
        UnboundKey::new(&CHACHA20_POLY1305, k).map(LessSafeKey::new).map_err(|_| not_now())
    }

    pub(super) fn lock_with(k: &Bytes, b: &[u8]) -> Result<Vec<u8>> {
        let mut once = [0; 12];
        SystemRandom::new().fill(&mut once).map_err(|_| not_now())?;
        let mut body = b.to_vec();
        cipher(k)?.seal_in_place_append_tag(Nonce::assume_unique_for_key(once), Aad::from(super::HEAD), &mut body).map_err(|_| not_now())?;
        Ok([KIND, &which(k), &once, &body].concat())
    }

    pub(super) fn unlock_with(k: &Bytes, b: &[u8]) -> Result<Vec<u8>> {
        if b.len() < START || !b.starts_with(KIND) || b[KIND.len()..KIND.len() + WHICH] != which(k)[..] {
            return Err(strange());
        }
        let once: [u8; 12] = b[START - 12..START].try_into().map_err(|_| strange())?;
        let mut body = b[START..].to_vec();
        let n = cipher(k)?.open_in_place(Nonce::assume_unique_for_key(once), Aad::from(super::HEAD), &mut body).map_err(|_| strange())?.len();
        body.truncate(n);
        Ok(body)
    }

    pub fn lock(b: &[u8]) -> Result<Option<Vec<u8>>> {
        key(true).map(|k| lock_with(&k, b)).transpose()
    }

    pub fn unlock(b: &[u8]) -> Result<Vec<u8>> {
        // One of Windows does not open with any key of here.
        if !b.starts_with(KIND) {
            return Err(strange());
        }
        unlock_with(&key(false).ok_or_else(not_now)?, b)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::path::PathBuf;

    fn folder(name: &str) -> PathBuf {
        let f = std::env::temp_dir().join(format!("boxbox-cofre-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&f);
        std::fs::create_dir_all(&f).expect("a folder");
        f
    }

    fn has(file: &Path, what: &str) -> bool {
        read(file).is_ok_and(|b| b.windows(what.len()).any(|w| w == what.as_bytes()))
    }

    #[test]
    fn the_names_are_the_ones_of_the_csharp() {
        for n in ["conversa.json.copia", "CASA.JSON", "versao-4.9/email.json", "passos.json.invalido.novo", "conversa.json.antigo"] {
            assert!(covers(Path::new(n)), "{n}");
        }
        for n in ["boxbox.json", "partidas.json", "conversa.json.zip", "minha conversa.json", "ia.json", "conversas-antigas.txt"] {
            assert!(!covers(Path::new(n)), "{n}");
        }
        let theirs = include_str!("../../../src/Crypt.cs");
        let from = theirs.find("Names = {").expect("the names");
        let theirs: Vec<&str> = theirs[from..].split("};").next().expect("the list").split('"').skip(1).step_by(2).collect();
        assert_eq!(theirs, NAMES[..NAMES.len() - 1]);
    }

    #[test]
    fn what_is_written_is_closed_and_so_is_the_copy() {
        let folder = folder("grava");
        let file = folder.join("conversa.json");
        // From before, in plain words, with a fall in each step of the change.
        let plain = br#"{"Notes":[{"Text":"a horta da Ana"}]}"#;
        let c = shut(plain).expect("it closes").expect("a key");
        let all: [&[(&str, &[u8])]; 5] = [
            &[("", plain), (NEXT, &c[..c.len() / 2])],
            &[("", plain), (NEXT, &c)],
            &[(OLD, plain), (NEXT, &c)],
            &[("", &c), (OLD, plain)],
            &[("", &c), (OLD, &[0; 30])],
        ];
        for (i, left) in all.iter().enumerate() {
            for (e, b) in *left {
                std::fs::write(beside(&file, e), b).expect("written");
            }
            assert_eq!(store::load(&file).expect("it opens").as_deref(), Some(&plain[..]), "{i}");
            assert!(settle(&file) && closed(&file) && !beside(&file, OLD).exists() && !beside(&file, NEXT).exists(), "{i}");
            assert_eq!(store::load(&file).expect("it opens").as_deref(), Some(&plain[..]), "{i}");
            remove_file(&file).expect("gone");
        }
        std::fs::write(&file, plain).expect("written");
        store::put(&file, b"{\"a\":1}", true).expect("written");
        let copy = beside(&file, COPY);
        assert!(closed(&file) && closed(&copy) && !has(&copy, "horta"));
        assert_eq!((store::text(&file).ok().as_deref(), store::text(&copy).ok().as_deref()), (Some("{\"a\":1}"), std::str::from_utf8(plain).ok()));
        assert!(!store::spoilt(&file));
        // What does not come back the same does not take the place.
        std::fs::write(&file, plain).expect("written");
        assert!(!settled(&file, &shut, &|b| Ok(if is(&b) { vec![3] } else { b }), &closed));
        assert!(read(&file).is_ok_and(|b| b == plain) && !beside(&file, NEXT).exists());
        // Measurements stay as they are.
        store::put(&folder.join("consumo.json"), b"[1]", false).expect("written");
        assert!(has(&folder.join("consumo.json"), "[1]"));
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn one_of_another_account_is_kept_apart() {
        let folder = folder("alheio");
        let file = folder.join("casa.json");
        let mut far = shut(b"{\"a\":1}").expect("it closes").expect("a key");
        let end = far.len() - 1;
        far[end] ^= 0x5a;
        far[end - 20] ^= 0x5a;
        std::fs::write(&file, &far).expect("written");
        assert!(store::load(&file).is_err_and(|e| foreign(&e)) && store::spoilt(&file));
        store::put(&file, b"{\"b\":2}", true).expect("written");
        assert_eq!(store::text(&file).ok().as_deref(), Some("{\"b\":2}"));
        assert!(read(beside(&file, store::BROKEN)).is_ok_and(|b| b == far) && !beside(&file, COPY).exists());
        // One that broke in plain words is kept closed.
        let other = folder.join("email.json");
        std::fs::write(&other, "{\"Address\":\"lia@").expect("written");
        store::put(&other, b"{}", false).expect("written");
        let kept = beside(&other, store::BROKEN);
        assert!(closed(&kept) && store::text(&kept).is_ok_and(|s| s == "{\"Address\":\"lia@"));
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn each_line_has_a_piece_and_the_old_ones_are_read() {
        let l: Vec<String> = ["{\"Text\":\"um\"}", "{\"Text\":\"dois\"}"].map(str::to_owned).to_vec();
        let text = String::from_utf8(rows(&l).expect("it closes")).expect("text");
        assert!(text.lines().count() == 1 && is_row(&text) && !text.contains("um"));
        let far = format!("{MARK} {}", base64(&[9; 200]));
        let mixed = format!("{{\"Text\":\"zero\"}}\r\n\n{text}{far}\n");
        let open = unrowed(&mixed);
        assert_eq!(open, ["{\"Text\":\"zero\"}", &l[0], &l[1], &far]);
        // The one of another account goes back exactly as it was.
        let again = String::from_utf8(rows(&open).expect("it closes")).expect("text");
        assert!(again.lines().count() == 2 && again.ends_with(&format!("{far}\n")) && unrowed(&again) == open);
        let folder = folder("linhas");
        let file = folder.join("conversas-antigas.txt");
        std::fs::write(&file, mixed).expect("written");
        assert!(settle_rows(&file) && !has(&file, "zero") && read(&file).is_ok_and(|b| unrowed(&String::from_utf8_lossy(&b)) == open));
        let _ = std::fs::remove_dir_all(folder);
    }

    /// The keyring of an invented system.
    #[test]
    #[cfg(unix)]
    fn a_second_key_is_never_made_over_the_first() {
        use crate::keys::{Key, Keys};
        use std::cell::RefCell;
        #[derive(Default)]
        struct Made {
            key: RefCell<Option<Key>>,
            shut: bool,
        }
        impl Keys for Made {
            fn get(&self, _: &str) -> Option<Key> {
                self.key.borrow().clone()
            }
            fn put(&self, _: &str, key: Option<&Key>) -> std::result::Result<(), String> {
                if self.shut {
                    return Err("fechado".to_owned());
                }
                *self.key.borrow_mut() = key.cloned();
                Ok(())
            }
        }
        let folder = folder("chave");
        let mark = folder.join("cofre-linha.txt");
        assert!(system::find(&Made { shut: true, ..Made::default() }, &mark, true).is_none() && !mark.exists());
        let ring = Made::default();
        assert!(system::find(&ring, &mark, false).is_none());
        let k = system::find(&ring, &mark, true).expect("a key");
        assert_eq!(system::find(&ring, &mark, false), Some(k));
        let c = system::lock_with(&k, b"Lua Torta").expect("it closes");
        assert!(system::unlock_with(&k, &c).is_ok_and(|b| b == b"Lua Torta") && system::unlock_with(&[1; 32], &c).is_err_and(|e| foreign(&e)));
        // The keyring does not open: nothing new takes the place of the first.
        assert!(system::find(&Made::default(), &mark, true).is_none());
        assert!(!std::fs::read_to_string(&mark).expect("the mark").contains(ring.get("").expect("a key").tell()));
        let _ = std::fs::remove_dir_all(folder);
    }
}
