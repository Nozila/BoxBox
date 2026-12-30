//! "desenha": the request of the person as a picture in a file. No program is opened, clicked or painted in: it only reads and writes
//! the picture, and what is kept in the folder of Box Box to change it later and to undo. The drawing and the changes are
//! `boxbox_agente::artist` and `boxbox_agente::redraw`; here are the files, the fonts and who answers.
use crate::{home, store};
use crate::picture::{see_through, Picture};
use boxbox_agente::album::{self, Leaf, Page, Was};
use boxbox_agente::artist::{self, Amended, Studio};
use boxbox_agente::cutout;
use boxbox_agente::easel::Dots;
use boxbox_agente::mind::{Fault, Mind};
use boxbox_agente::photo;
use boxbox_agente::redraw::{self, Past};
use boxbox_agente::retouch::{self, Do};
use boxbox_agente::shapes::{Frame, Shape, WHITE};
use boxbox_agente::svg;
use boxbox_guarda::text::plain;
use std::cell::{Cell, RefCell};
use std::fs::{read, read_to_string, remove_file};
use std::io::ErrorKind;
use std::path::{Path, PathBuf};
use std::time::{SystemTime, UNIX_EPOCH};

/// Where the last picture that was made is.
const LAST: &str = "desenho-ultimo.txt";
/// The longest side of a new picture.
const LONG: f32 = 1280.0;
const NO_SHEET: &str = "Ainda não tem um desenho para mudar. Peça um primeiro, como boxbox-linha desenha um gato, ou diga o arquivo da imagem depois do pedido.";
const FAILED: &str = "Olhei o desenho, mas não consegui montar essa mudança. Não mexi em nada.";

/// Who is there while it draws.
pub trait Company {
    fn says(&self, what: &str);
    /// The picture of the person would leave this computer.
    fn allows(&self, question: &str) -> bool;
    fn stopped(&self) -> bool;
}

/// What is needed to draw.
pub struct Desk<'a> {
    /// Where Box Box keeps what is of the person.
    pub folder: &'a Path,
    /// Where a new picture goes when no file was said.
    pub here: &'a Path,
    pub mind: Option<&'a dyn Mind>,
    /// Said when nobody thinks here.
    pub nobody: &'a str,
    pub with: &'a dyn Company,
}

/// The AI, with what happened on the way.
struct Table<'a> {
    desk: &'a Desk<'a>,
    /// The picture was not made here, so it is asked before it goes to the internet.
    theirs: bool,
    agreed: Cell<Option<bool>>,
    fault: RefCell<Option<String>>,
}

impl Table<'_> {
    fn asked(&self, rule: &str, text: &str, seen: Option<&Dots>, most: usize) -> Result<String, Fault> {
        let mind = self.desk.mind.ok_or_else(|| Fault(self.desk.nobody.to_owned()))?;
        if let Some(why) = mind.yields() {
            return Err(Fault(why));
        }
        let Some(seen) = seen else { return mind.tell(rule, text, None, most) };
        if !mind.sees() {
            return Err(Fault("A IA em uso não vê imagens, e para isto ela precisa olhar o desenho.".to_owned()));
        }
        if self.theirs && mind.away() {
            let agreed = self.agreed.get().unwrap_or_else(|| self.desk.with.allows("Para isso eu preciso mandar essa imagem para a IA da internet. Posso?"));
            self.agreed.set(Some(agreed));
            if !agreed {
                return Err(Fault("Você preferiu não mandar a imagem.".to_owned()));
            }
        }
        mind.tell(rule, text, Some(&png(seen)), most)
    }

    /// Why it was not done, with what the AI had to say of it.
    fn why(&self, said: &str) -> String {
        let fault = self.fault.borrow();
        match fault.as_deref().filter(|f| *f != said) {
            Some(f) => format!("{said} {f}").trim().to_owned(),
            None => said.to_owned(),
        }
    }
}

impl Studio for Table<'_> {
    fn small(&self) -> bool {
        self.desk.mind.is_some_and(Mind::small)
    }

    fn ask(&self, rule: &str, text: &str, seen: Option<&Dots>, most: usize) -> Result<String, Fault> {
        let said = self.asked(rule, text, seen, most);
        *self.fault.borrow_mut() = said.as_ref().err().map(|f| f.0.clone());
        said
    }

    fn says(&self, what: &str) {
        if !what.is_empty() {
            self.desk.with.says(what);
        }
    }

    fn stopped(&self) -> bool {
        self.desk.with.stopped()
    }

    fn face(&self, name: &str) -> Option<Vec<u8>> {
        face(name)
    }
}

/// The font of the system for each kind of letter, the first one that is there.
fn face(name: &str) -> Option<Vec<u8>> {
    let l: &[&str] = if cfg!(windows) {
        match name {
            "grossa" => &["ariblk.ttf"],
            "serifa" => &["georgia.ttf"],
            "mao" => &["segoepr.ttf"],
            "normal" => &["seguisb.ttf"],
            _ => &["seguibl.ttf"],
        }
    } else if cfg!(target_os = "macos") {
        match name {
            "grossa" => &["Arial Black.ttf"],
            "serifa" => &["Georgia.ttf"],
            "mao" => &["Bradley Hand Bold.ttf", "Comic Sans MS.ttf"],
            "normal" => &["Arial Bold.ttf"],
            _ => &["Arial Rounded Bold.ttf", "Arial Black.ttf"],
        }
    } else {
        match name {
            "serifa" => &["dejavu/DejaVuSerif-Bold.ttf", "liberation/LiberationSerif-Bold.ttf", "liberation-serif/LiberationSerif-Bold.ttf"],
            _ => &["dejavu/DejaVuSans-Bold.ttf", "dejavu-sans-fonts/DejaVuSans-Bold.ttf", "liberation/LiberationSans-Bold.ttf", "liberation-sans/LiberationSans-Bold.ttf"],
        }
    };
    let last: &[&str] = if cfg!(windows) { &["arialbd.ttf"] } else if cfg!(target_os = "macos") { &["Arial Bold.ttf"] } else { &["dejavu/DejaVuSans.ttf", "TTF/DejaVuSans-Bold.ttf", "liberation2/LiberationSans-Bold.ttf"] };
    let folders: Vec<PathBuf> = if cfg!(windows) {
        std::env::var_os("SystemRoot").map(|r| Path::new(&r).join("Fonts")).into_iter().collect()
    } else {
        ["/System/Library/Fonts/Supplemental", "/usr/share/fonts/truetype", "/usr/share/fonts"].map(PathBuf::from).to_vec()
    };
    l.iter().chain(last).find_map(|f| folders.iter().find_map(|d| read(d.join(f)).ok()))
}

fn png(d: &Dots) -> Vec<u8> {
    let rgb = d.rgb.iter().flat_map(|c| [(c >> 16) as u8, (c >> 8) as u8, *c as u8]).collect();
    Picture { wide: d.wide, high: d.high, rgb }.png()
}

/// A picture that was opened, over white where it is transparent.
struct Opened {
    dots: Dots,
    bytes: Vec<u8>,
    through: bool,
}

fn dots(file: &[u8]) -> Option<(Dots, bool)> {
    let (d, through) = if photo::is(file) {
        (photo::read(file)?, false)
    } else {
        let (p, through) = Picture::seen(file)?;
        let rgb = p.rgb.as_chunks::<3>().0.iter().map(|c| u32::from(c[0]) << 16 | u32::from(c[1]) << 8 | u32::from(c[2])).collect();
        (Dots { wide: p.wide, high: p.high, rgb }, through)
    };
    (d.wide >= 8 && d.high >= 8).then_some((d, through))
}

fn opened(file: &Path) -> Result<Opened, String> {
    let bytes = read(file).map_err(|e| format!("Não consegui abrir {}: {e}", file.display()))?;
    let (dots, through) = dots(&bytes).ok_or_else(|| format!("{} não é uma imagem PNG ou JPEG que eu consiga ler, então não mexi nela.", file.display()))?;
    Ok(Opened { dots, bytes, through })
}

fn stamp() -> String {
    let now = home::now();
    let ((y, m, d), s) = (now.date(), now.seconds_of_day());
    format!("{y:04}-{m:02}-{d:02} {:02}:{:02}:{:02}", s / 3600, s / 60 % 60, s % 60)
}

/// A name for the file, from what was asked: "um gato de chapéu" is "gato-de-chapeu.png". Never one that is already there.
fn named(what: &str, here: &Path) -> PathBuf {
    let words: Vec<String> = plain(what).split(|c: char| !c.is_ascii_alphanumeric()).filter(|w| !w.is_empty()).map(str::to_owned).collect();
    let from = words.iter().position(|w| !matches!(w.as_str(), "um" | "uma" | "uns" | "umas" | "o" | "a" | "os" | "as" | "an" | "the")).unwrap_or(0);
    let mut name = String::new();
    for w in words[from.min(words.len())..].iter() {
        if name.len() + w.len() > 40 {
            break;
        }
        name = if name.is_empty() { w.clone() } else { format!("{name}-{w}") };
    }
    // Some of these names are not of files in Windows.
    if name.len() < 4 || name.len() == 4 && (name.starts_with("com") || name.starts_with("lpt")) {
        name = format!("desenho-{name}").trim_end_matches('-').to_owned();
    }
    free(here, &name)
}

/// A PNG with this name that is not there yet.
fn free(here: &Path, name: &str) -> PathBuf {
    let first = here.join(format!("{name}.png"));
    (2..).map(|n| here.join(format!("{name}-{n}.png"))).take(999).fold(first, |f, next| if f.exists() { next } else { f })
}

/// "gato.png" at the end of the request is the file, and not part of the drawing.
pub fn apart(said: &[String]) -> (String, Option<PathBuf>) {
    let picture = |f: &&String| Path::new(f).extension().is_some_and(|e| ["png", "jpg", "jpeg", "jfif"].iter().any(|x| e.eq_ignore_ascii_case(x)));
    let file = said.last().filter(|_| said.len() > 1).filter(picture);
    (said[..said.len() - usize::from(file.is_some())].join(" ").trim().to_owned(), file.map(PathBuf::from))
}

/// Does it need somebody who thinks? A color that changes is measured, and nobody is asked.
pub fn thinks(request: &str) -> bool {
    !cutout::wanted(request) && retouch::read(request).is_none_or(|l| l.iter().any(|w| w.kind == Do::Put))
}

/// The words after the verb: "desenha desenhe um gato" is also only "um gato".
fn bare(request: &str) -> &str {
    let first = request.split(' ').next().unwrap_or("");
    let rest = request[first.len()..].trim_start();
    if !rest.is_empty() && matches!(plain(first).as_str(), "desenha" | "desenhe" | "desenhar" | "draw") { rest } else { request }
}

/// The pieces as they are read back from the album: what is drawn from here on is always drawn from the same numbers.
fn settled(f: Leaf) -> Leaf {
    let (shapes, sheet): (Vec<Shape>, _) = svg::kept(&svg::write(&f.shapes, f.sheet));
    if shapes.is_empty() { f } else { Leaf { shapes, sheet, ..f } }
}

impl Desk<'_> {
    /// Does what was asked. What to tell the person, done or not.
    pub fn draw(&self, request: &str, to: Option<&Path>) -> Result<String, String> {
        if !artist::proper(request) {
            return Err("Esse tipo de desenho eu não faço.".to_owned());
        }
        let last = || read_to_string(self.folder.join(LAST)).ok().map(|f| PathBuf::from(f.trim())).filter(|f| f.is_absolute() && f.is_file());
        // With the file told, it is known which picture it is.
        if cutout::wanted(&if to.is_some() { request.replace("foto", "imagem") } else { request.to_owned() }) {
            return match to.map(Path::to_owned).or_else(last) {
                Some(f) => self.cut_out(&f),
                None => Err(NO_SHEET.to_owned()),
            };
        }
        let wants = retouch::read(request);
        // "desenha um sol no céu" is said to the drawing that is there; without one, it is a new drawing.
        let said_draw = bare(request) != request;
        let changes = wants.is_some() && !(said_draw && to.is_none_or(|f| !f.exists()) && last().is_none());
        let sheet = match to {
            Some(f) if f.exists() => Some(f.to_owned()),
            Some(f) if changes => return Err(format!("{} não existe, então não tem o que mudar.", f.display())),
            Some(f) if !f.extension().is_some_and(|e| e.eq_ignore_ascii_case("png")) => return Err("Eu gravo o desenho em PNG. Diga um nome que termine em .png.".to_owned()),
            Some(_) => None,
            None if changes => Some(last().ok_or(NO_SHEET)?),
            None => None,
        };
        let done = match (&sheet, &wants) {
            (Some(f), Some(w)) if w[0].kind == Do::Back => self.back(f),
            (Some(f), _) => self.change(request, f),
            (None, _) => self.fresh(bare(request), to.map_or_else(|| named(bare(request), self.here), Path::to_owned)),
        };
        done.map_err(|why| if why.is_empty() { "Parei. Não mexi em nada.".to_owned() } else { why })
    }

    fn pages(&self) -> Vec<Page> {
        store::text(&self.folder.join(album::FILE)).map_or(Vec::new(), |t| album::load(&t))
    }

    fn stack(&self) -> Vec<Was> {
        store::text(&self.folder.join(album::BEFORE)).map_or(Vec::new(), |t| album::stack(&t))
    }

    fn table(&self, theirs: bool) -> Table<'_> {
        Table { desk: self, theirs, agreed: Cell::new(None), fault: RefCell::new(None) }
    }

    /// For the next change. The picture is there already, so what fails here is only told.
    fn keeps(&self, leaf: &Leaf, sheet: &Dots, file: &Path) -> std::io::Result<()> {
        let mut l = self.pages();
        album::keep(&mut l, leaf, sheet, &stamp());
        home::write(&self.folder.join(album::FILE), album::save(&l).as_bytes())?;
        self.points(file)
    }

    fn points(&self, file: &Path) -> std::io::Result<()> {
        let whole = std::path::absolute(file)?;
        home::write(&self.folder.join(LAST), whole.to_string_lossy().as_bytes())
    }

    fn fresh(&self, what: &str, to: PathBuf) -> Result<String, String> {
        if what.chars().count() < 2 {
            return Err("Diga o que eu devo desenhar.".to_owned());
        }
        let (s, looks) = (self.table(false), if !self.mind.is_some_and(Mind::sees) { 0 } else if self.mind.is_some_and(Mind::small) { 1 } else { 2 });
        let made = artist::make(what, (1000, 800), looks, &s).map_err(|e| e.0)?.ok_or("")?;
        let (w, h) = made.sheet;
        let leaf = settled(Leaf::new(what, made.shapes, made.sheet, Frame { x: 0.0, y: 0.0, w, h }));
        let k = LONG / w.max(h);
        let picture = leaf.show(((w * k).round() as usize).max(16), ((h * k).round() as usize).max(16), WHITE);
        // It was not there when it began, and may be now.
        if to.exists() {
            return Err(format!("Já existe um arquivo em {}, e eu não escrevo por cima.", to.display()));
        }
        home::write(&to, &png(&picture)).map_err(|e| format!("O desenho ficou pronto, mas não consegui gravar em {}: {e}", to.display()))?;
        let kept = self.keeps(&leaf, &picture, &to);
        let note = made.note.map_or(String::new(), |n| format!(" {n}"));
        let kept = kept.err().map_or(String::new(), |e| format!(" Não consegui guardar as peças dele, então as mudanças vão sair piores: {e}"));
        Ok(format!("Pronto, o desenho está em {}.{note}{kept}", to.display()))
    }

    /// The drawing without the white around it, in a file of its own beside it.
    fn cut_out(&self, file: &Path) -> Result<String, String> {
        let Opened { dots, .. } = opened(file)?;
        let cut = cutout::clear(&dots).filter(|c| c.gone >= cutout::LEAST).ok_or("Esse desenho ocupa a folha inteira, então não sobrou fundo branco para tirar.")?;
        let name = file.file_stem().map_or("desenho".into(), std::ffi::OsStr::to_string_lossy);
        let to = free(file.parent().unwrap_or(self.here), &format!("{name}-sem-fundo"));
        home::write(&to, &see_through(&cut)).map_err(|e| format!("Não consegui gravar em {}: {e}", to.display()))?;
        Ok(format!("Pronto, tirei o fundo branco. A imagem está em {}. {} continua como estava.", to.display(), file.display()))
    }

    fn change(&self, request: &str, file: &Path) -> Result<String, String> {
        let (Opened { dots: under, bytes, through }, pages) = (opened(file)?, self.pages());
        let known = album::find(&pages, &under);
        let s = self.table(known.is_none());
        let past = Past { pages: &pages, before: None };
        let (picture, leaf, says) = match redraw::change(request, &under, &past, false, &s) {
            Some(Err(why)) if why.is_empty() => return Err(why),
            Some(Err(why)) => return Err(s.why(&why)),
            Some(Ok(c)) => {
                // Mine from end to end: all of it is drawn again, with the same soft edges.
                let mine = known.as_ref().is_some_and(|f| f.show(under.wide, under.high, WHITE) == under);
                let leaf = c.leaf.clone().map(settled);
                let picture = leaf.as_ref().filter(|_| mine).map_or_else(|| artist::laid(&under, &c.touch), |n| n.show(under.wide, under.high, WHITE));
                (picture, leaf, c.says())
            }
            None if s.small() => return Err("Mexer assim no que já está desenhado pede uma IA maior do que a deste computador. Não mexi em nada.".to_owned()),
            None => match artist::amend(request, &under, 2, &s) {
                Amended::Over(t) => (artist::laid(&under, &t), None, None),
                Amended::Fresh => return Err(format!("Isso parece outro desenho, e {} fica como está. Diga outro nome de arquivo, ou nenhum.", file.display())),
                Amended::Why(why) => return Err(s.why(if why.is_empty() { FAILED } else { &why })),
                Amended::Stopped => return Err(String::new()),
            },
        };
        if self.with.stopped() {
            return Err(String::new());
        }
        if picture == under {
            return Err("Isso já está assim no desenho, então não mexi em nada.".to_owned());
        }
        // A photo is not written over: another JPEG would lose a little of all of it each time.
        let whole = photo::is(&bytes);
        let to = if whole { free(file.parent().unwrap_or(self.here), &file.file_stem().map_or("desenho".into(), std::ffi::OsStr::to_string_lossy)) } else { file.to_owned() };
        let (file, was) = (to.as_path(), file);
        let name = self.before(&if whole { png(&under) } else { bytes }).map_err(|e| format!("Não consegui guardar como ele era antes, então não mexi nele: {e}"))?;
        home::write(file, &png(&picture)).map_err(|e| format!("Não consegui gravar em {}: {e}", file.display()))?;
        let kept = self.after(&name, &picture).and_then(|()| match &leaf {
            Some(l) => self.keeps(l, &picture, file),
            None => self.points(file),
        });
        let kept = kept.err().map_or(String::new(), |e| format!(" Mas não consegui guardar tudo para a próxima mudança: {e}"));
        let more = if whole { format!(" {} continua como estava.", was.display()) } else if through { " O que era transparente ficou branco.".to_owned() } else { String::new() };
        Ok(format!("{} Está em {}.{more} Para voltar, peça desfaz.{kept}", says.unwrap_or("Pronto, mudei o desenho."), file.display()))
    }

    /// Keeps the file as it is, byte by byte, before it is changed.
    fn before(&self, was: &[u8]) -> std::io::Result<String> {
        let since = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| d.as_nanos() / 100);
        // Counted from the year 1, as the main program does.
        let name = format!("desenho-antes-{}.png", since + 621_355_968_000_000_000);
        home::write(&self.folder.join(&name), was)?;
        let mut l = self.stack();
        let gone = album::push(&mut l, Was { file: name.clone(), after: None });
        home::write(&self.folder.join(album::BEFORE), album::unstack(&l).as_bytes())?;
        for f in gone {
            // One file more in the folder is not worth stopping for.
            let _ = remove_file(self.folder.join(f));
        }
        Ok(name)
    }

    fn after(&self, name: &str, sheet: &Dots) -> std::io::Result<()> {
        let mut l = self.stack();
        if let Some(w) = l.iter_mut().find(|w| w.file == name) {
            w.after = Some(album::look(sheet));
        }
        home::write(&self.folder.join(album::BEFORE), album::unstack(&l).as_bytes())
    }

    /// The same bytes that were there before the last change of this picture.
    fn back(&self, file: &Path) -> Result<String, String> {
        const NONE: &str = "Não tenho guardado como essa folha era antes, então não mexi em nada.";
        let (now, mut l) = (opened(file)?.dots, self.stack());
        let was = l.last().filter(|w| album::left(w, &now)).ok_or(NONE)?.file.clone();
        let old = match read(self.folder.join(&was)) {
            Ok(b) => b,
            Err(e) if e.kind() == ErrorKind::NotFound => return Err(NONE.to_owned()),
            Err(e) => return Err(format!("Não consegui abrir como ele era antes, então não mexi em nada: {e}")),
        };
        if !dots(&old).is_some_and(|(o, _)| album::shaped(&o, &now)) {
            return Err(NONE.to_owned());
        }
        home::write(file, &old).map_err(|e| format!("Não consegui gravar em {}: {e}", file.display()))?;
        l.pop();
        let kept = home::write(&self.folder.join(album::BEFORE), album::unstack(&l).as_bytes()).and_then(|()| self.points(file));
        if kept.is_ok() {
            // It is in the picture again.
            let _ = remove_file(self.folder.join(was));
        }
        Ok(format!("Pronto, o desenho voltou a ser como era antes. Está em {}.", file.display()))
    }
}

/// With an AI that was made up, in a folder that is thrown away.
#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::mind::Query;

    const CAT: &str = r##"ESTUDO: um gato sentado.
<svg viewBox="0 0 1000 800"><rect id="fundo" x="0" y="0" width="1000" height="800" fill="#DDEEFF"/><ellipse id="corpo" cx="500" cy="560" rx="170" ry="180" fill="#F08A2C"/><circle id="cabeca" cx="500" cy="300" r="130" fill="#F08A2C"/><circle id="olho" em="cabeca" cx="450" cy="290" r="26" fill="#FFFFFF"/><rect id="caixa" x="780" y="600" width="140" height="140" fill="#2F6FD0"/></svg>"##;

    struct Made {
        asked: Cell<usize>,
        away: bool,
    }

    impl Mind for Made {
        fn small(&self) -> bool {
            false
        }
        fn fill(&self, _: &Query) -> Result<String, Fault> {
            Err(Fault("não".to_owned()))
        }
        fn write(&self, _: &str, _: &str) -> Result<Vec<String>, Fault> {
            Err(Fault("não".to_owned()))
        }
        fn sees(&self) -> bool {
            self.away
        }
        fn away(&self) -> bool {
            self.away
        }
        fn tell(&self, _: &str, _: &str, _: Option<&[u8]>, _: usize) -> Result<String, Fault> {
            self.asked.set(self.asked.get() + 1);
            Ok(CAT.to_owned())
        }
    }

    struct Alone(Cell<usize>);

    impl Company for Alone {
        fn says(&self, _: &str) {}
        fn allows(&self, _: &str) -> bool {
            self.0.set(self.0.get() + 1);
            false
        }
        fn stopped(&self) -> bool {
            false
        }
    }

    struct Folder(PathBuf);

    impl Folder {
        fn new(name: &str) -> Folder {
            let f = std::env::temp_dir().join(format!("boxbox-desenha-{name}-{}", std::process::id()));
            std::fs::create_dir_all(&f).expect("a folder");
            Folder(f)
        }
    }

    impl Drop for Folder {
        fn drop(&mut self) {
            let _ = std::fs::remove_dir_all(&self.0);
        }
    }

    #[test]
    fn draws_changes_only_the_piece_and_goes_back() {
        let (f, mind, alone) = (Folder::new("gato"), Made { asked: Cell::new(0), away: false }, Alone(Cell::new(0)));
        let kept = f.0.join("guardado");
        let desk = Desk { folder: &kept, here: &f.0, mind: Some(&mind), nobody: "ninguém", with: &alone };
        assert_eq!(desk.draw("pinta a caixa de verde", None), Err(NO_SHEET.to_owned()));
        let said = desk.draw("um gato na caixa", None).expect("a drawing");
        let file = f.0.join("gato-na-caixa.png");
        assert!(said.contains("gato-na-caixa.png"), "{said}");
        let (first, asked) = (read(&file).expect("a file"), mind.asked.get());
        let (was, _) = dots(&first).expect("a picture");
        assert_eq!((was.wide, was.high), (1280, 1024));
        // The measured change asks nobody, and no dot away from the box is another one.
        desk.draw("pinta a caixa de verde", None).expect("a change");
        let now = opened(&file).expect("a picture").dots;
        assert_eq!(mind.asked.get(), asked);
        let differ: Vec<(usize, usize)> = (0..now.rgb.len()).filter(|i| now.rgb[*i] != was.rgb[*i]).map(|i| (i % 1280, i / 1280)).collect();
        assert!(differ.len() > 20_000 && differ.iter().all(|(x, y)| (997..=1179).contains(x) && (766..=949).contains(y)), "{}", differ.len());
        desk.draw("tira a caixa", Some(&file)).expect("one more change");
        desk.draw("desfaz", None).expect("the one before");
        assert_eq!(opened(&file).expect("a picture").dots, now);
        desk.draw("desfaz", None).expect("the first");
        assert_eq!(read(&file).expect("a file"), first);
        assert!(desk.draw("desfaz", None).is_err());
        // The same name again is another file.
        assert!(desk.draw("um gato na caixa", None).expect("another").contains("gato-na-caixa-2.png"));
        assert_eq!(read(&file).expect("a file"), first);
    }

    #[test]
    fn a_picture_of_the_person_only_leaves_with_their_yes() {
        let (f, mind, alone) = (Folder::new("foto"), Made { asked: Cell::new(0), away: true }, Alone(Cell::new(0)));
        let desk = Desk { folder: &f.0, here: &f.0, mind: Some(&mind), nobody: "ninguém", with: &alone };
        let file = f.0.join("minha.png");
        let mut d = Dots { wide: 300, high: 200, rgb: vec![WHITE; 60_000] };
        d.put(&Dots { wide: 80, high: 80, rgb: vec![0xD8_342B; 6400] }, 100, 60);
        std::fs::write(&file, png(&d)).expect("it is written");
        let why = desk.draw("tira a bola", Some(&file)).expect_err("nobody agreed");
        assert!(why.contains("não mandar a imagem"), "{why}");
        assert_eq!((mind.asked.get(), alone.0.get(), opened(&file).map(|o| o.dots)), (0, 1, Ok(d)));
        std::fs::write(f.0.join("texto.png"), "não é imagem").expect("it is written");
        assert!(desk.draw("tira a bola", Some(&f.0.join("texto.png"))).is_err());
        assert!(desk.draw("uma mulher nua", None).is_err());
    }

    #[test]
    fn takes_the_background_out_and_leaves_a_photo_as_it_was() {
        let (f, alone) = (Folder::new("recorte"), Alone(Cell::new(0)));
        let desk = Desk { folder: &f.0, here: &f.0, mind: None, nobody: "ninguém", with: &alone };
        let file = f.0.join("gota.png");
        let mut d = Dots { wide: 60, high: 40, rgb: vec![WHITE; 2400] };
        d.put(&Dots { wide: 20, high: 10, rgb: vec![0x2F_6FD0; 200] }, 20, 15);
        std::fs::write(&file, png(&d)).expect("it is written");
        let said = desk.draw("tira o fundo", Some(&file)).expect("it is cut");
        assert!(said.contains("gota-sem-fundo.png"), "{said}");
        let cut = opened(&f.0.join("gota-sem-fundo.png")).expect("a picture");
        assert_eq!((cut.dots.wide, cut.dots.high, cut.through), (36, 26, true));
        assert_eq!(opened(&file).map(|o| (o.dots, o.through)), Ok((d, false)));
        assert!(desk.draw("tira o fundo", None).is_err());
        // The sun of the photo of the common cases becomes another color in a file of its own.
        let row = include_str!("../../casos/comuns.txt").lines().map(|l| l.split('\t').collect::<Vec<_>>()).find(|l| l.get(1) == Some(&"foto")).expect("a photo");
        let (photo, jpeg) = (f.0.join("praia.JPG"), album::unbase64(row[2]).expect("base64"));
        std::fs::write(&photo, &jpeg).expect("it is written");
        let said = desk.draw("troca o vermelho por verde", Some(&photo)).expect("it is changed");
        assert!(said.contains("praia.png") && said.contains("praia.JPG continua como estava"), "{said}");
        assert_eq!(read(&photo).expect("a file"), jpeg);
        let was = opened(&photo).expect("a photo").dots;
        assert_ne!(opened(&f.0.join("praia.png")).expect("a picture").dots, was);
        desk.draw("desfaz", None).expect("it goes back");
        assert_eq!(opened(&f.0.join("praia.png")).expect("a picture").dots, was);
        assert!(desk.draw("um gato", Some(&f.0.join("gato.jpg"))).is_err_and(|why| why.contains(".png")));
        assert_eq!(["tira o fundo", "pinta o sol de azul", "coloca um chapéu no gato", "um gato"].map(thinks), [false, false, true, true]);
    }

    #[test]
    fn the_file_is_told_apart_from_the_request() {
        let l = |s: &str| s.split(' ').map(str::to_owned).collect::<Vec<_>>();
        assert_eq!(apart(&l("um gato gato.PNG")), ("um gato".to_owned(), Some(PathBuf::from("gato.PNG"))));
        assert_eq!(apart(&l("um gato")), ("um gato".to_owned(), None));
        assert_eq!(apart(&l("gato.png")), ("gato.png".to_owned(), None));
        assert_eq!((bare("desenhe um gato"), bare("desenhe"), bare("um gato")), ("um gato", "desenhe", "um gato"));
        let name = |s: &str| named(s, Path::new("nao-existe")).file_name().map(|n| n.to_string_lossy().into_owned());
        assert_eq!((name("um chapéu / ../azul").as_deref(), name("con").as_deref(), name("?").as_deref()), (Some("chapeu-azul.png"), Some("desenho-con.png"), Some("desenho.png")));
    }
}
