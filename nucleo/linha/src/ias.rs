//! `boxbox-linha ia`: who is in the line of AIs, how much each one was used, what its service said of the limits, and the changes to
//! that. What nobody told is written as not told. A key is typed here and never written back.
use crate::fluency;
use crate::home;
use crate::keys::{Key, Keys, Ring};
use crate::queue::FILE;
use crate::tab::{self, Tab};
use boxbox_agente::bill::{tell, Bill};
use boxbox_agente::fluent::Spoke;
use boxbox_agente::json::Json;
use boxbox_agente::makers::{self, ALL, OWN};
use boxbox_agente::quota::{word, Limit};
use boxbox_agente::relief::{allow, allowed, draw_with, hour, line_up, Choice, Ledger, Place};
use boxbox_sistema::hush::Hush;
use std::io::{ErrorKind, IsTerminal};
use boxbox_agente::crossed::crossed;
use std::path::Path;

pub const HELP: &str = "As IAs que pensam, em ordem: quando uma para, a próxima continua.

  boxbox-linha ia                          a fila, o uso de hoje e os limites que cada serviço informou
  boxbox-linha ia fila <lugar> <lugar>...  põe a fila nesta ordem. Um lugar é serviço/modelo, ou só gemini
  boxbox-linha ia chave <serviço>          guarda a chave dele, digitada sem aparecer. Com tirar no fim, tira
  boxbox-linha ia imagem <lugar> sim       deixa mandar imagens da tela para ele, ou não
  boxbox-linha ia teto <lugar> <tokens>    para de usar ele no dia ao chegar nisso. 0 tira o teto
  boxbox-linha ia volta <lugar>            chama de volta quem está descansando
  boxbox-linha ia medir                    faz 6 perguntas às IAs deste computador, para saber se conversam bem
  boxbox-linha ia desenho <lugar>          quem faz os desenhos. Com o mesmo no lugar, volta a ser quem pensa
  boxbox-linha ia endereco <https://...>   onde responde o serviço other

Serviços: gemini, openrouter, openai, groq, opencode, opencode-go, other, e neste computador own, ollama e lmstudio.
own é a de BOXBOX_MOTOR_PORTA.";

const BROKEN: &str = "O arquivo das IAs está estragado, e ficou como estava.";
const UNTOLD: &str = "não informado";

/// What is in the file, "{}" when there is none. None when it could not be read.
fn text(file: &Path) -> Option<String> {
    match std::fs::read_to_string(file) {
        Ok(text) => Some(text),
        Err(e) if e.kind() == ErrorKind::NotFound => Some("{}".to_owned()),
        Err(_) => None,
    }
}

/// The choice of the person. None when there is no file; an error when it is broken.
pub fn choice(ways: Option<&Path>) -> Result<Option<Choice>, &'static str> {
    let Some(file) = ways.map(|w| w.with_file_name(FILE)).filter(|f| f.exists()) else { return Ok(None) };
    text(&file).and_then(|t| Choice::read(&t)).map(Some).ok_or(BROKEN)
}

fn place(said: &str) -> Option<Place> {
    let (maker, model) = said.split_once('/').unwrap_or((said, ""));
    makers::get(maker).map(|m| Place::new(m.id, Some(model)))
}

fn limit(q: &Limit, now: i64) -> String {
    let kind = if q.kind == "tokens" { "tokens" } else { "consultas" };
    let per = match q.per.as_deref() {
        Some("day") => "por dia",
        Some("minute") => "por minuto",
        _ => "por um tempo não informado",
    };
    let n = |v: i64| if v < 0 { UNTOLD.to_owned() } else { v.to_string() };
    let until = q.until.map_or(UNTOLD.to_owned(), |t| hour(t, now));
    format!("limite de {kind} {per}: {}, restam: {}, recomeça: {until}", n(q.most), n(q.left))
}

fn shown(c: &Choice, bill: &Bill, able: &dyn Fn(&Place) -> bool, talks: &dyn Fn(&Place) -> String, now: i64) -> String {
    let mut l = vec!["A fila das IAs:".to_owned()];
    for (i, p) in c.seats.iter().enumerate() {
        let (name, service) = (p.name(), p.service());
        l.push(format!("{}. {}{}", i + 1, crossed(&name), if name == service { String::new() } else { format!(", {}", crossed(service)) }));
        if !able(p) {
            l.push("   Ainda não dá para usar: falta a chave, o modelo ou o endereço".to_owned());
        }
        l.push(format!("   Hoje: {}", tell(&bill.day(&p.maker, p.model.as_deref(), now))));
        if let Some(r) = bill.resting(&p.key(), now) {
            l.push(format!("   Descansa até {}: {}", hour(r.until, now), word(&r.why)));
        }
        if c.here(&p.maker) {
            l.push("   Neste computador: nada sai dele".to_owned());
            l.extend(Some(talks(p)).filter(|s| !s.is_empty()).map(|s| format!("   {s}")));
            continue;
        }
        let limits = bill.limits(&p.maker, p.model.as_deref(), now);
        l.push(if limits.is_empty() { format!("   Limites do serviço: {UNTOLD}") } else { format!("   {}", limits.iter().map(|q| limit(q, now)).collect::<Vec<_>>().join("\n   ")) });
        let b = c.bound(&p.key());
        if b.tokens > 0 {
            l.push(format!("   Teto que você pôs: {} tokens por dia", b.tokens));
        }
        if c.here(&c.seats[0].maker) {
            l.push(format!("   Imagens da tela: {}", if b.eyes { "podem ir para ela" } else { "não vão para ela, só o texto" }));
        }
    }
    if let Some(d) = c.drawer(&|_| true) {
        l.push(format!("Quem desenha: {}{}", called(d), if able(d) { "" } else { "\n   Ainda não dá para usar: falta a chave, o modelo ou o endereço. Até lá, quem pensa também desenha" }));
    }
    l.push(format!("Limite de consultas por dia à internet: {}", if bill.most == 0 { "nenhum".to_owned() } else { bill.most.to_string() }));
    l.join("\n")
}

fn typed(service: &str) -> Option<Key> {
    let hush = std::io::stdin().is_terminal().then(Hush::new).flatten();
    if hush.is_some() {
        eprintln!("{}", crossed(&format!("Cole a chave de {service} e aperte Enter. Ela não aparece.")));
    } else if std::io::stdin().is_terminal() {
        eprintln!("{}", crossed("Não consegui esconder o que é digitado neste terminal, então não vou pedir a chave aqui."));
        return None;
    }
    let mut line = String::new();
    std::io::stdin().read_line(&mut line).ok()?;
    Key::new(&line)
}

fn free(tab: &Tab, is: &dyn Fn(&str) -> bool) {
    tab.edit(&mut |b| b.rests.retain(|r| !is(&r.key)));
}

/// What it says, and whether it went well.
pub fn run(args: &[&str]) -> Result<String, String> {
    let ways = home::file().ok_or("Não achei a sua pasta de dados.")?;
    let args = &turned(args);
    act(args, &ways, &Ring::here(), &|| std::env::var_os("BOXBOX_MOTOR_PORTA").is_some())
}

/// The same words in English. The names of the services and of the models are not touched.
fn turned<'a>(args: &[&'a str]) -> Vec<&'a str> {
    let mut l = args.to_vec();
    if let Some(what) = l.first_mut() {
        *what = match *what {
            "line" => "fila",
            "key" => "chave",
            "picture" => "imagem",
            "ceiling" => "teto",
            "back" => "volta",
            "measure" => "medir",
            "drawing" => "desenho",
            "address" => "endereco",
            "help" => "ajuda",
            same => same,
        };
    }
    if l.first().is_some_and(|w| *w != "fila") && l.len() > 1 {
        if let Some(last) = l.last_mut() {
            *last = match *last {
                "remove" => "tirar",
                "yes" => "sim",
                "no" => "não",
                "same" => "mesmo",
                same => same,
            };
        }
    }
    l
}

/// How it is called in the middle of a sentence.
fn called(p: &Place) -> String {
    p.model.clone().unwrap_or_else(|| p.service().to_owned())
}

/// The person said who draws. Told only when it could not be kept.
pub fn drawn_by(ways: &Path, place: Option<&Place>) -> std::io::Result<()> {
    let file = ways.with_file_name(FILE);
    let new = text(&file).and_then(|t| draw_with(&t, place)).ok_or(ErrorKind::InvalidData)?;
    home::write(&file, new.as_bytes())
}

fn act(args: &[&str], ways: &Path, keys: &dyn Keys, engine: &dyn Fn() -> bool) -> Result<String, String> {
    let (file, tab) = (ways.with_file_name(FILE), Tab::at(Some(ways.with_file_name(tab::FILE))));
    let was = text(&file).ok_or(BROKEN)?;
    let c = Choice::read(&was).ok_or(BROKEN)?;
    let keep = |new: Option<String>| home::write(&file, new.ok_or(BROKEN)?.as_bytes()).map_err(|e| format!("Não consegui guardar: {e}"));
    let one = |said: &str| place(said).filter(|p| c.seats.contains(p)).ok_or(format!("{said} não está na fila."));
    match args {
        [] => {
            let able = |p: &Place| match makers::get(&p.maker) {
                Some(m) if m.id == OWN => engine(),
                Some(m) if m.id == makers::GEMINI => keys.get(m.id).is_some(),
                Some(m) => p.model.is_some() && (m.local || if m.id == "other" { c.home(m.id).is_some() } else { keys.get(m.id).is_some() }),
                None => false,
            };
            let (spokes, own) = (fluency::read(), std::env::var("BOXBOX_MOTOR_MODELO").ok());
            let talks = |p: &Place| spokes.of(&p.key(), &fluency::print(p, own.as_deref())).map_or(String::new(), Spoke::row);
            Ok(shown(&c, &tab.now(), &able, &talks, home::now().seconds()))
        }
        ["fila", all @ ..] if !all.is_empty() => {
            let mut seats: Vec<Place> = Vec::new();
            for said in all {
                let p = place(said).ok_or(format!("Não conheço {said}. Os serviços são: {}.", ALL.iter().map(|m| m.id).collect::<Vec<_>>().join(", ")))?;
                if p.model.is_none() && !matches!(p.maker.as_str(), makers::GEMINI | OWN) {
                    return Err(format!("Falta o modelo: {said}/modelo."));
                }
                if !seats.contains(&p) {
                    seats.push(p);
                }
            }
            keep(line_up(&was, &seats))?;
            Ok(format!("Guardado. A fila agora: {}.", seats.iter().map(Place::name).collect::<Vec<_>>().join(", ")))
        }
        ["chave", id, rest @ ..] if matches!(rest, [] | ["tirar"]) => {
            let m = makers::get(id).filter(|m| m.id != OWN).ok_or(format!("{id} não usa chave, ou eu não conheço."))?;
            let key = if rest.is_empty() { Some(typed(m.name).ok_or("Não recebi uma chave que sirva.")?) } else { None };
            if key.as_ref().is_some_and(|k| k.odd(m.id)) {
                return Err(format!("Essa chave não parece ser de {}. Confira se copiou a certa.", m.name));
            }
            keys.put(m.id, key.as_ref())?;
            // What the old one was refused does not count.
            free(&tab, &|k| k.starts_with(&format!("{}/", m.id)));
            Ok(if key.is_some() { format!("Chave de {} guardada.", m.name) } else { format!("Chave de {} tirada.", m.name) })
        }
        ["imagem", said, yes @ ("sim" | "não" | "nao")] => {
            let (p, eyes) = (one(said)?, *yes == "sim");
            keep(allow(&was, &p.key(), &|b| b.eyes = eyes))?;
            Ok(format!("Guardado: {} {} receber imagens da tela.", p.name(), if eyes { "pode" } else { "não pode" }))
        }
        ["teto", said, n] => {
            let (p, n) = (one(said)?, n.parse::<u64>().map_err(|_| "O teto é um número de tokens.")?);
            keep(allow(&was, &p.key(), &|b| b.tokens = n))?;
            Ok(if n == 0 { format!("Guardado: {} está sem teto.", p.name()) } else { format!("Guardado: {} para ao chegar a {n} tokens no dia.", p.name()) })
        }
        ["volta", said] => {
            let p = one(said)?;
            free(&tab, &|k| k == p.key());
            Ok(format!("{} volta a ser usada.", p.name()))
        }
        ["desenho", "mesmo" | "mesma"] => {
            keep(draw_with(&was, None))?;
            Ok("Guardado: quem pensa também desenha.".to_owned())
        }
        ["desenho", said] => {
            let p = place(said).ok_or(format!("Não conheço {said}. Os serviços são: {}.", ALL.iter().map(|m| m.id).collect::<Vec<_>>().join(", ")))?;
            let p = if p.model.is_none() { c.seats.iter().find(|s| s.maker == p.maker).cloned().unwrap_or(p) } else { p };
            if p.model.is_none() && !matches!(p.maker.as_str(), makers::GEMINI | OWN) {
                return Err(format!("Falta o modelo: {said}/modelo."));
            }
            keep(draw_with(&was, Some(&p)))?;
            let goes = if c.here(&p.maker) { "Nada sai deste computador" } else { "Só o que você pedir para desenhar e o próprio desenho vão para o serviço dele" };
            Ok(format!("Guardado: {} faz os desenhos. {goes}.", called(&p)))
        }
        ["endereco" | "endereço", to] => {
            if !allowed(to) {
                return Err("Esse endereço não serve: precisa de https, ou ser deste computador ou da rede da casa.".to_owned());
            }
            let mut all = Json::read(was.trim_start_matches('\u{feff}')).ok_or(BROKEN)?;
            all.put("Address", Json::Text((*to).to_owned()));
            keep(Some(all.write()))?;
            free(&tab, &|k| k.starts_with("other/"));
            Ok("Endereço guardado.".to_owned())
        }
        ["ajuda"] => Ok(HELP.to_owned()),
        _ => Err(HELP.to_owned()),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_agente::bill::Usage;

    struct Made;

    impl Keys for Made {
        fn get(&self, maker: &str) -> Option<Key> {
            (maker == "groq").then(|| Key::new("gsk_inventada")).flatten()
        }
        fn put(&self, _: &str, _: Option<&Key>) -> Result<(), String> {
            Ok(())
        }
    }

    #[test]
    fn the_words_are_also_in_english() {
        assert_eq!(turned(&["picture", "groq/a", "yes"]), ["imagem", "groq/a", "sim"]);
        assert_eq!(turned(&["key", "groq", "remove"]), ["chave", "groq", "tirar"]);
        assert_eq!((turned(&["line", "own", "same"]), turned(&[])), (vec!["fila", "own", "same"], vec![]));
    }

    #[test]
    fn the_line_is_changed_and_shown_with_what_nobody_told() {
        let folder = std::env::temp_dir().join(format!("boxbox-ia-{}", std::process::id()));
        let ways = folder.join("rotinas.json");
        let go = |args: &str| act(&args.split_whitespace().collect::<Vec<_>>(), &ways, &Made, &|| true);
        assert_eq!(choice(Some(&ways)), Ok(None));
        assert_eq!(go("fila own groq/lua groq/lua openai/sol").as_deref(), Ok("Guardado. A fila agora: Direto no seu computador, lua, sol."));
        assert!(go("fila groq").is_err() && go("fila nada/x").is_err() && go("teto gemini 5").is_err() && go("imagem groq/lua talvez").is_err());
        assert!(go("teto groq/lua 900").is_ok() && go("imagem groq/lua sim").is_ok() && go("endereco http://lua.example/v1").is_err() && go("endereco https://lua.example/v1").is_ok());
        let now = home::now().seconds();
        let told = [Limit { kind: "requests".into(), per: None, most: 50, left: -1, until: None, at: now }];
        Tab::at(Some(ways.with_file_name(tab::FILE))).edit(&mut |b| b.add("groq", Some("lua"), &Usage::default(), 5, &told, now));
        assert!(go("desenho nada").is_err() && go("desenho openrouter").is_err());
        assert_eq!(go("desenho groq").as_deref(), Ok("Guardado: lua faz os desenhos. Só o que você pedir para desenhar e o próprio desenho vão para o serviço dele."));
        assert!(go("").is_ok_and(|all| all.contains("\nQuem desenha: lua\n")));
        assert!(go("desenho gemini").is_ok() && go("").is_ok_and(|all| all.contains("\nQuem desenha: Google Gemini\n   Ainda não dá")));
        assert!(go("desenho mesmo").is_ok() && go("").is_ok_and(|all| !all.contains("Quem desenha")));
        let all = go("").expect("the line");
        for says in ["1. Direto no seu computador\n", "2. lua, Groq\n   Hoje: 1 consulta, tokens não informados, custo não informado", "por um tempo não informado: 50, restam: não informado, recomeça: não informado", "Teto que você pôs: 900", "podem ir para ela", "3. sol, OpenAI\n   Ainda não dá para usar", "Limites do serviço: não informado"] {
            assert!(all.contains(says), "{says}\n{all}");
        }
        assert!(!all.contains("inventada"));
        std::fs::write(ways.with_file_name(FILE), "{quebrado").expect("it is written");
        assert!(go("fila gemini") == Err(BROKEN.to_owned()) && choice(Some(&ways)) == Err(BROKEN));
        assert_eq!(std::fs::read_to_string(ways.with_file_name(FILE)).ok().as_deref(), Some("{quebrado"));
        let _ = std::fs::remove_dir_all(folder);
    }
}
