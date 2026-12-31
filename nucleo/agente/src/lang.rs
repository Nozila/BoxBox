//! The language of what the person reads. The program is written in Portuguese, and en.txt has the English of each text, with the same
//! words of src/idiomas/en.txt. A text without a pair stays as it is, and a test says which one.
use std::cell::Cell;
use std::collections::HashMap;
use std::fmt::Display;
use std::sync::OnceLock;

const EN: &str = include_str!("en.txt");
static PLACE: OnceLock<(String, bool)> = OnceLock::new();
thread_local!(static ENGLISH: Cell<bool> = const { Cell::new(false) });

pub fn en() -> bool {
    ENGLISH.with(Cell::get)
}

/// The sign of the money of the place, and whether the month comes before the day in it.
pub fn place(sign: &str, month_first: bool) {
    let _ = PLACE.set((sign.to_owned(), month_first));
}

/// Only while `f` runs, and only in this thread: what works by the side of it stays in Portuguese.
pub fn within<T>(english: bool, f: impl FnOnce() -> T) -> T {
    let was = ENGLISH.with(|h| h.replace(english));
    let out = f();
    ENGLISH.with(|h| h.set(was));
    out
}

pub(crate) fn month_first() -> bool {
    PLACE.get().is_none_or(|p| p.1)
}

/// "R$ 35,90" in Portuguese, "$35.90" in English: a sign of one letter has no space after it.
pub(crate) fn sign() -> String {
    if !en() {
        return "R$ ".to_owned();
    }
    let s = PLACE.get().map_or("$", |p| &p.0);
    if s.chars().count() == 1 { s.to_owned() } else { format!("{s} ") }
}

fn pairs() -> &'static HashMap<String, String> {
    static ALL: OnceLock<HashMap<String, String>> = OnceLock::new();
    ALL.get_or_init(|| read(EN))
}

fn read(all: &str) -> HashMap<String, String> {
    all.lines().filter_map(|l| l.split_once('\t')).filter(|(k, _)| !k.is_empty()).map(|(k, v)| (k.replace("\\n", "\n"), v.replace("\\n", "\n"))).collect()
}

/// The text in the language of the person.
pub fn t(s: &str) -> String {
    // "Faltam §items": the same words with another sense, that in English are others.
    let bare = s.split_once('§').map_or(s, |x| x.0);
    let found = if en() { pairs().get(s).or_else(|| pairs().get(bare)) } else { None };
    found.map_or_else(|| bare.to_owned(), Clone::clone)
}

/// Each piece between the marks in the language of the person, and what goes in each mark as it came.
pub fn fill(form: &str, with: &[&dyn Display]) -> String {
    let mut out = String::new();
    for (i, piece) in form.split("{}").enumerate() {
        if i > 0 {
            out += &with[i - 1].to_string();
        }
        out += &t(piece);
    }
    out
}

/// `format!` in the language of the person. The marks are only `{}`.
#[macro_export]
macro_rules! tr {
    ($form:literal $(, $with:expr)* $(,)?) => {
        $crate::lang::fill($form, &[$(&$with as &dyn ::std::fmt::Display),*])
    };
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::rx::group;
    use crate::rx::rx;

    /// The ones that are not written inside of `t(` or of `tr!(`.
    fn others() -> Vec<String> {
        let mut l: Vec<String> = crate::shelf::FOLDERS.iter().map(|f| f.1.to_owned()).collect();
        l.extend(crate::shelf::KINDS.iter().map(|k| k.0.to_owned()));
        l.extend(crate::money::groups().map(str::to_owned));
        l.extend(crate::chat::texts().iter().map(|s| (*s).to_owned()));
        l.extend([crate::dross::LOST, crate::post::OFF, crate::post::FAR, crate::prices::SILENT, crate::house::QUIET, crate::house::OTHER, crate::lamps::QUIET, crate::lamps::NOT, crate::lamps::SHUT, crate::gate::QUIET, crate::gate::FAR, crate::cam::QUIET, crate::cam::NONE, crate::cam::WHO].map(str::to_owned));
        // The ones that are chosen first and said after.
        for (source, e) in [
            (include_str!("term.rs"), rx!(r#"(?:const (?:ADMIN|SHIELD|HIDES|DISK|KEYS|LOGS|WHOLE|OFF): &str = |=> |\{\r?\n        )"([^"]+\.)"()"#)),
            (include_str!("stores.rs"), rx!(r#"=> "( [^"]+)"()"#)),
            (include_str!("own.rs"), rx!(r#"=> "([^"]*…)"()"#)),
            (include_str!("counsel.rs"), rx!(r#"put\("([^"]+)", "([^"]+)"\)"#)),
        ] {
            let source = source.split("#[cfg(test)]").next().unwrap_or("");
            let some: Vec<String> = e.all(source).iter().flat_map(|m| [group(m, 1).to_owned(), group(m, 2).to_owned()]).filter(|s| !s.is_empty()).collect();
            assert!(some.len() > 2, "{some:?}");
            l.extend(some);
        }
        l
    }

    /// The texts inside of each call, with the ones between the marks apart.
    fn texts(source: &str) -> Vec<String> {
        let source = source.split("#[cfg(test)]").next().unwrap_or("");
        let mut l = Vec::new();
        for m in rx!(r"(?:[^\w.:]t|\btr!|lang::t)\(").all(source) {
            let from = m.get(0).expect("all of it").end();
            let (mut depth, mut text, mut cut) = (1, None::<String>, source[from..].chars());
            while let Some(c) = cut.next() {
                match (&mut text, c) {
                    (Some(s), '\\') => match cut.next() {
                        Some('n') => s.push('\n'),
                        Some(other) => s.push(other),
                        None => break,
                    },
                    (Some(_), '"') => l.extend(text.take()),
                    (Some(s), c) => s.push(c),
                    (None, '"') => text = Some(String::new()),
                    (None, '(') => depth += 1,
                    (None, ')') => depth -= 1,
                    _ => {}
                }
                if depth == 0 {
                    break;
                }
            }
        }
        l.iter().flat_map(|s| s.split("{}")).map(str::to_owned).collect()
    }

    /// The texts with a name: `const HOW: &str = "...";`, one or a list.
    fn named(source: &str) -> Vec<String> {
        let l = rx!(r#"(?s)\nconst (?!FILE|WATCH|PLUG|MINE|ALONE)[A-Z_]+: (?:&str|\[&str; 2]) = .*?;\n"#).all(source);
        l.iter().flat_map(|m| rx!(r#""((?:[^"\\]|\\.)*)""#).all(m.get(0).expect("all of it").as_str()).iter().map(|x| x.get(1).expect("a text").as_str().replace("\\\"", "\"")).collect::<Vec<_>>()).collect()
    }

    #[test]
    fn every_text_has_its_english_and_it_is_the_one_of_the_program_with_the_window() {
        let (theirs, own) = (read(include_str!("../../../src/idiomas/en.txt")), pairs());
        let mut all = others();
        for s in [include_str!("aim.rs"), include_str!("deed.rs"), include_str!("dross.rs"), include_str!("compass.rs"), include_str!("counsel.rs"), include_str!("knobs.rs"), include_str!("lite.rs"), include_str!("moments.rs"), include_str!("own.rs"), include_str!("played.rs"), include_str!("stores.rs"), include_str!("term.rs"), include_str!("mcp.rs"), include_str!("porter.rs"), include_str!("post.rs"), include_str!("prices.rs"), include_str!("yard.rs"), include_str!("house.rs"), include_str!("lamps.rs"), include_str!("gate.rs"), include_str!("cam.rs"), include_str!("mailman.rs"), include_str!("../../linha/src/plugs.rs"), include_str!("../../linha/src/shops.rs"), include_str!("../../linha/src/terminal.rs"), include_str!("goals.rs"), include_str!("tasks.rs"), include_str!("facts.rs"), include_str!("../../linha/src/crew.rs"), include_str!("chat.rs"), include_str!("clock.rs"), include_str!("diary.rs"), include_str!("cells.rs"), include_str!("cook.rs"), include_str!("craft.rs"), include_str!("gifts.rs"), include_str!("kit.rs"), include_str!("past.rs"), include_str!("prints.rs"), include_str!("shelf.rs"), include_str!("sums.rs"), include_str!("talk.rs"), include_str!("today.rs"), include_str!("../../linha/src/drawer.rs"), include_str!("../../linha/src/errands.rs"), include_str!("../../linha/src/talker.rs"), include_str!("../../linha/src/book.rs"), include_str!("../../linha/src/chest.rs"), include_str!("../../linha/src/home.rs"), include_str!("../../linha/src/starts.rs")] {
            all.extend(texts(s));
        }
        assert!(all.len() > 200, "{}", all.len());
        for s in [include_str!("../../linha/src/drawer.rs"), include_str!("../../linha/src/errands.rs"), include_str!("../../linha/src/talker.rs"), include_str!("../../linha/src/starts.rs")] {
            all.extend(named(s));
        }
        // Names of fields, and what is the same in the two.
        let same = |s: &str| !s.chars().any(char::is_alphabetic) || matches!(s, "Text" | "Value" | "Title" | "What" | "quiet" | "normal") || own.get(s).is_some_and(|v| !v.is_empty());
        let lost: Vec<&String> = all.iter().filter(|s| !same(s)).collect();
        assert!(lost.is_empty(), "sem inglês: {lost:#?}");
        let (common, _) = EN.split_once("\n#").expect("two parts");
        // On Windows the lines may come with two signs at their end.
        let common = common.trim_end_matches('\r');
        for (k, v) in read(common) {
            assert_eq!(theirs.get(&k), Some(&v), "{k}");
        }
        let mine: Vec<String> = read(EN).into_keys().filter(|k| !theirs.contains_key(k)).collect();
        assert_eq!(mine.len(), own.len() - read(common).len(), "o que já existe em idiomas/en.txt sai de lá");
    }

    #[test]
    fn the_language_is_only_of_who_asked_for_it() {
        assert_eq!((t("Anotado: "), t("Faltam §items")), ("Anotado: ".to_owned(), "Faltam ".to_owned()));
        within(true, || {
            assert!(t("Anotado: ") != "Anotado: " && t("sem par") == "sem par" && sign() == "$");
            assert_eq!(std::thread::spawn(en).join().ok(), Some(false));
        });
        assert!(!en());
    }
}
