//! The files of a person that does not exist, on the disk: the cases of the kind "disco" of comuns.txt, that the C# answers through
//! casos/Comuns.cs. And the documents that are made here, read back.
use boxbox_agente::diary::{Diary, How};
use boxbox_agente::shelf::{answered, asked, order, waits, Reply};
use boxbox_agente::clock::Moment;
use boxbox_agente::english;
use boxbox_agente::lang::{en, within};
use boxbox_linha::drawer::Drawer;
use boxbox_linha::{home, papers};
use std::fs::{create_dir_all, read_dir, read_to_string, remove_dir_all, rename, write, File};
use std::path::{Path, PathBuf};
use std::time::{Duration, SystemTime};

fn folder(name: &str) -> PathBuf {
    let root = std::env::temp_dir().join(format!("boxbox-{name}-{}", std::process::id()));
    let _ = remove_dir_all(&root);
    for f in ["Downloads", "Desktop", "Documents", "Pictures", "Videos", "Music", "lista"] {
        create_dir_all(root.join(f)).expect("a folder");
    }
    root
}

fn bin(f: &Path, _: Moment) -> bool {
    let mut to = f.as_os_str().to_owned();
    to.push(".lixo");
    rename(f, to).is_ok()
}

/// Every file under it, as "~/Downloads/nota.txt".
fn left(at: &Path, root: &Path, l: &mut Vec<String>) {
    for f in read_dir(at).expect("a folder").flatten() {
        if f.path().is_dir() {
            if f.file_name() != "lista" {
                left(&f.path(), root, l);
            }
        } else {
            l.push(same(&f.path().display().to_string(), root));
        }
    }
}

/// Without what changes from one computer, and from one day, to another.
fn same(s: &str, root: &Path) -> String {
    let root = root.display().to_string();
    let s = s.replace(&format!("{root}{}", std::path::MAIN_SEPARATOR), "~/").replace(&root, "~").replace('\\', "/").replace('\n', " / ");
    let (c, mut o, mut i) = (s.chars().collect::<Vec<char>>(), String::new(), 0);
    const MONTHS: &str = "Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec";
    let shape = |i: usize, of: &str| c.len() >= i + of.len() && of.chars().zip(&c[i..]).all(|(o, c)| if o == '0' { c.is_ascii_digit() } else { o == *c });
    while i < c.len() {
        if shape(i, "00/00/0000") {
            o += "DIA";
            i += 10;
        } else if shape(i, "0000-00") && !shape(i, "0000-000") {
            o += "MÊS";
            i += 7;
        } else if let Some(n) = [12, 11].into_iter().find(|n| c.len() >= i + n && MONTHS.contains(&c[i..i + 3].iter().collect::<String>()) && (shape(i + 3, " 00, 0000") && *n == 12 || shape(i + 3, " 0, 0000") && *n == 11)) {
            o += "DIA";
            i += n;
        } else {
            o.push(c[i]);
            i += 1;
        }
    }
    o
}

fn disk(files: &str, all: &str) -> String {
    let (root, now) = (folder("disco"), home::now());
    for (i, x) in files.split('|').enumerate() {
        let (name, what) = x.split_once('=').unwrap_or((x, "x"));
        let f = root.join(name);
        create_dir_all(f.parent().expect("a folder")).expect("a folder");
        write(&f, what).expect("written");
        let at = SystemTime::now() - Duration::from_secs(3600 * (i as u64 + 1));
        File::options().write(true).open(&f).and_then(|f| f.set_modified(at)).expect("a time");
    }
    let (drawer, mut d, mut o) = (Drawer::at(&root, &root.join("lista").join("arquivos.json"), bin), Diary::default(), Vec::new());
    for x in all.split('¦') {
        let (how, rest) = x.trim().split_once(' ').expect("what to do");
        let says = if how == "diz" {
            let turned = if en() { english::turn(rest) } else { None };
            let (said, rest) = (rest, turned.as_deref().unwrap_or(rest));
            let says = match answered(rest, &mut d, now) {
                Some(Reply::Says(says)) => says,
                Some(Reply::Goes(wish)) => {
                    let (tool, files, goal) = order(&wish);
                    drawer.shift(&tool, &files, &goal, now)
                }
                None => asked(rest, &mut d, now).map_or_else(|| "nada".to_owned(), |f| drawer.files(&f, now)),
            };
            d.heard(true, said, now, &How::default());
            says
        } else {
            let mut p = rest.split(';').chain(["", ""]);
            let mut next = || p.next().unwrap_or("").trim_start();
            match (drawer.order(next(), &next().replace('+', "|"), next()), how) {
                (Err(why), _) => why,
                (Ok((tool, data, ask)), "pergunta") => {
                    waits(&mut d, tool, &data, &ask, now);
                    ask
                }
                (Ok((tool, data, _)), _) => {
                    let files: Vec<String> = data.get("arquivos").expect("files").list().iter().filter_map(|f| f.str()).map(str::to_owned).collect();
                    drawer.shift(tool, &files, &data.text("destino"), now)
                }
            }
        };
        d.heard(false, &says, now, &How::default());
        o.push(same(&says, &root));
    }
    let mut l = Vec::new();
    left(&root, &root, &mut l);
    l.sort();
    let _ = remove_dir_all(&root);
    format!("{} # {}", o.join(" ¦ "), l.join(", "))
}

#[test]
fn moves_files_like_the_csharp() {
    let (mut seen, mut wrong) = (0, Vec::new());
    for line in include_str!("../../casos/comuns.txt").lines() {
        let f: Vec<String> = line.split('\t').map(|s| s.replace("\\\\", "\\")).collect();
        if f.get(1).is_none_or(|k| !k.starts_with("disco")) {
            continue;
        }
        let got = within(f[1] != "disco", || disk(&f[2], &f[3]));
        seen += 1;
        if got != f[0] {
            wrong.push(format!("{line}\n    -> {got}"));
        }
    }
    assert!(seen >= 11 && wrong.is_empty(), "comuns.txt: {seen} read, {} wrong:\n{}", wrong.len(), wrong.join("\n"));
}

#[test]
fn a_document_is_made_and_read_back() {
    let root = folder("feitos");
    let d = Drawer::at(&root, &root.join("lista").join("arquivos.json"), bin);
    let at = |n: &str| root.join("Documents").join("Box Box").join(n);
    let read = |n: &str| papers::read(&at(n)).unwrap_or_else(|e| e);
    assert_eq!(d.make("word", "Carta: para/Ana.docx", "# Oi & tchau\n\nTexto **forte** <fim>\n- um item").as_deref(), Ok("Criei Carta para Ana.docx em Documentos, pasta Box Box."));
    let said = read("Carta para Ana.docx");
    assert!(["Oi & tchau", "Texto forte <fim>", "um item"].iter().all(|x| said.contains(x)) && !said.contains("**"), "{said}");
    // The same name again is another file, and the first one stays as it was.
    assert_eq!(d.make("docx", "Carta para Ana", "outra").as_deref(), Ok("Criei Carta para Ana (2).docx em Documentos, pasta Box Box."));
    assert!(read("Carta para Ana.docx").contains("um item"));
    d.make("planilha", "contas", "Conta;Valor;Dia\nLuz;R$ 120,50;30/12/2026\nÁgua;80;02/01/2027").expect("made");
    let said = read("contas.xlsx");
    assert!(["Conta", "Luz", "120.5", "Água", "80"].iter().all(|x| said.contains(x) || said.contains(&x.replace('.', ","))), "{said}");
    d.make("csv", "lista", "a;b\n1;2").expect("made");
    assert!(read_to_string(at("lista.csv")).is_ok_and(|s| s.starts_with('\u{feff}') && s.contains("a;b") && s.ends_with('\n')));
    d.make("txt", "con", "oi").expect("made");
    assert!(at("Documento.txt").is_file() && d.make("mp4", "x", "y").is_err());
    let _ = remove_dir_all(root);
}

/// Nothing that leads out of the folders of the person is touched, nor what is hidden.
#[test]
fn only_the_folders_of_the_person() {
    let root = folder("fora");
    let d = Drawer::at(&root, &root.join("lista").join("arquivos.json"), bin);
    write(root.join("segredo.txt"), "x").expect("written");
    write(root.join("Downloads").join("nota.txt"), "x").expect("written");
    let why = |names: &str, to: &str| d.order("mover", names, to).expect_err("it is refused");
    let up = root.join("Downloads").join("..").join("segredo.txt");
    for f in [root.join("segredo.txt").display().to_string(), up.display().to_string(), "../segredo.txt".to_owned(), "Downloads/../../segredo.txt".to_owned()] {
        assert!(why(&f, "Documentos").starts_with("Só mexo em arquivos de Downloads"), "{f}");
    }
    for to in [root.display().to_string(), "Documentos/../..".to_owned(), "/".to_owned(), String::new()] {
        assert!(why("nota.txt", &to).starts_with("Falta o destino"), "{to}");
    }
    #[cfg(unix)]
    {
        write(root.join("Downloads").join(".oculto.txt"), "x").expect("written");
        std::os::unix::fs::symlink(&root, root.join("Downloads").join("atalho")).expect("a link");
        assert!(why("Downloads/.oculto.txt", "Documentos").contains("escondido"));
        assert!(why("Downloads/atalho/segredo.txt", "Documentos").starts_with("Só mexo"));
        assert!(why("nota.txt", "Downloads/atalho").starts_with("Falta o destino"));
        assert_eq!(d.files(&boxbox_agente::shelf::Files::Find("segredo".to_owned()), home::now()), "Não achei nenhum arquivo com “segredo” no nome nas suas pastas.");
    }
    let _ = remove_dir_all(root);
}
