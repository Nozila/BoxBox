//! The conversation in the terminal, with the memory of the program with the window: what has a rule is answered from the diary, what
//! asks for something on the screen goes to the agent, and the rest to the AI, that only talks.
use crate::bell::{show, Bell, Notice};
use crate::book::Book;
use crate::console::{shown, Console, Heard};
use crate::home;
use boxbox_agente::agent::Stop;
use boxbox_agente::chat::{asked, beyond, claims, heard, room, rules, writing, NOTHING};
use boxbox_agente::clock::{when, Moment};
use boxbox_agente::diary::{Diary, How};
use boxbox_agente::mind::trim;
use boxbox_agente::reflex::Home;
use boxbox_agente::voice::acts;
use boxbox_guarda::text::plain;
use boxbox_sistema::{signal, turn};
use std::io::{BufRead, ErrorKind, IsTerminal, Write};
use std::time::{Duration, Instant};

const LOST: &str = "Isso eu ainda não sei responder. Escreva \"ajuda\" para ver o que eu entendo. Com uma inteligência artificial ligada, eu respondo perguntas livres: veja boxbox-linha ia.";
const EMPTY: &str = "Oi. O que você precisa?";
/// Held by the one that stays on to tell what was marked.
const WATCH: &str = "BoxBox.Avisa";
const BEAT: Duration = Duration::from_millis(250);

/// Asks the AI: what it is told, and the message. None when there is none.
pub type Think<'a> = &'a dyn Fn(&str, &str) -> Option<Result<String, String>>;
/// Does a request on the screen, and says how it ended.
pub type Does<'a> = &'a mut dyn FnMut(&str, Option<&mut Console<std::io::Stderr>>) -> String;

pub struct Talker<'a> {
    pub book: Book,
    pub think: Think<'a>,
    /// Pressed by "parar" and by Ctrl+C, also while the AI thinks.
    pub stop: Stop,
}

/// What there is to say, or what has to be done first.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Turn {
    Says(String),
    /// The request, for the agent. What comes out of it goes to [`Talker::did`].
    Does(String),
}

fn orders(what: &str) -> bool {
    acts(what, &Home { windows: cfg!(windows), ..Home::default() })
}

impl Talker<'_> {
    /// Writes in the diary. When the disk does not let it, that is said, and the conversation goes on without it.
    fn keep(&self, change: impl FnOnce(&mut Diary)) {
        if let Err(why) = self.book.edit(change) {
            eprintln!("Esta parte da conversa não ficou guardada. {}", shown(&why));
        }
    }

    pub fn hear(&self, said: &str, now: Moment) -> Turn {
        let what = heard(said);
        if what.trim().is_empty() {
            return Turn::Says(EMPTY.to_owned());
        }
        let by_rule = self.book.edit(|d| {
            let says = beyond(&what, now, &orders).map(str::to_owned).or_else(|| rules(&what, d, now, &|| self.book.old()))?;
            let how = || How { quick: true, ..How::default() };
            d.heard(true, &what, now, &how());
            d.heard(false, &says, now, &how());
            Some(says)
        });
        match by_rule {
            Ok(Some(says)) => return Turn::Says(says),
            Ok(None) => {}
            // What depends on the diary is not answered as if it had been kept.
            Err(why) if rules(&what, &mut Diary::default(), now, &Vec::new).is_some() => return Turn::Says(why),
            Err(_) => {}
        }
        self.keep(|d| d.heard(true, &what, now, &How { acts: Some(&orders), ..How::default() }));
        if orders(&what) {
            return Turn::Does(what);
        }
        let (d, from) = (self.book.read().unwrap_or_default(), Instant::now());
        let (system, user) = asked(&what, &d, now);
        let says = match (self.think)(&system, &user) {
            None => LOST.to_owned(),
            Some(Err(why)) => return Turn::Says(why),
            Some(Ok(says)) => {
                let says = trim(says.rsplit("</think>").next().unwrap_or(""), room(&d));
                if says.is_empty() {
                    return Turn::Says("A IA não respondeu nada. Pergunte de novo.".to_owned());
                }
                if claims(&says) && !writing(&what) { NOTHING.to_owned() } else { says }
            }
        };
        self.did(&says, now.plus(i64::try_from(from.elapsed().as_secs()).unwrap_or(0)));
        Turn::Says(says)
    }

    /// How it ended, in the conversation of the sentence that asked for it.
    pub fn did(&self, says: &str, now: Moment) {
        self.keep(|d| d.heard(false, says, now, &How::default()));
    }

    fn answer(&self, said: &str, does: Does, console: Option<&mut Console<std::io::Stderr>>) -> String {
        match self.hear(said, home::now()) {
            Turn::Says(says) => says,
            Turn::Does(request) => {
                let says = does(&request, console);
                self.did(&says, home::now());
                says
            }
        }
    }

    /// One sentence, and what is still needed for what it marked to ring.
    pub fn once(&self, said: &str, does: Does) -> String {
        let had = self.marked();
        let says = self.answer(said, does, None);
        let more = self.marked() > had;
        if more && !watched(&self.book) {
            eprintln!("{}", if cfg!(windows) { "Para tocar na hora, o Box Box com janela precisa estar aberto, ou deixe aberto: boxbox-linha avisa" } else { "Para tocar na hora, deixe aberto: boxbox-linha avisa" });
        }
        says
    }

    fn marked(&self) -> usize {
        self.book.read().map_or(0, |d| d.ringing())
    }

    /// Until the person leaves. What was marked rings here too.
    pub fn stay(&self, does: Does) -> String {
        if !std::io::stdin().is_terminal() {
            for line in std::io::stdin().lock().lines().map_while(Result::ok).filter(|l| !l.trim().is_empty()) {
                println!("{}", shown(&self.once(&line, does)));
            }
            return String::new();
        }
        let mut console = Console::new(&self.stop);
        let mut bell = Bell::new(self.book.clone());
        println!("{}\nEscreva sair para terminar.", self.book.read().map_or(EMPTY.to_owned(), |d| hello(&d)));
        loop {
            prompt();
            let line = loop {
                ring(&mut bell, &self.stop, true);
                match console.heard(BEAT) {
                    Heard::Line(l) => break l,
                    Heard::Nothing if signal::asked() => return "Até mais.".to_owned(),
                    Heard::Nothing => {}
                    Heard::Over => return "Até mais.".to_owned(),
                }
            };
            if leaves(&line) {
                return "Até mais.".to_owned();
            }
            if line.trim().is_empty() {
                continue;
            }
            self.stop.lift();
            println!("{}", shown(&self.answer(&line, does, Some(&mut console))));
        }
    }
}

fn hello(d: &Diary) -> String {
    let name = d.name().split(' ').next().unwrap_or("");
    if name.is_empty() { EMPTY.to_owned() } else { format!("Oi, {name}. O que você precisa?") }
}

fn leaves(line: &str) -> bool {
    matches!(plain(line).trim().trim_end_matches(['.', '!']), "sair" | "sai" | "tchau" | "parar" | "fim" | "exit" | "quit")
}

fn prompt() {
    print!("> ");
    let _ = std::io::stdout().flush();
}

fn watched(book: &Book) -> bool {
    turn::take(WATCH, &book.beside("avisa"), Duration::ZERO).is_err_and(|e| e.kind() == ErrorKind::WouldBlock)
}

/// Tells what has come due. In the middle of a conversation the line of the person is given back.
fn ring(bell: &mut Bell, stop: &Stop, talking: bool) {
    let now = home::now();
    let l = bell.look(now);
    for Notice { says, loud } in &l {
        println!("{}[{}] {}{}", if talking { "\r" } else { "" }, now.hour(), shown(says), if *loud { "\u{7}" } else { "" });
        let _ = std::io::stdout().flush();
        show(says, stop);
    }
    if talking && !l.is_empty() {
        prompt();
    }
}

/// Stays on only to tell what was marked, until it is told to stop.
pub fn watch(book: &Book) -> Result<String, String> {
    let file = book.beside("avisa");
    if let Some(folder) = file.parent() {
        std::fs::create_dir_all(folder).map_err(|e| format!("Não consegui abrir a pasta da conversa: {e}"))?;
    }
    let _mine = turn::take(WATCH, &file, Duration::ZERO).map_err(|e| match e.kind() {
        ErrorKind::WouldBlock => "Os avisos já estão ligados em outra janela.".to_owned(),
        _ => format!("Não consegui ligar os avisos: {e}"),
    })?;
    let stop = Stop::default();
    let mut console = Console::new(&stop);
    let mut bell = Bell::new(book.clone());
    println!("De olho no que você marcou. Deixe esta janela aberta; parar ou Ctrl+C desliga.");
    let mut told = None;
    loop {
        ring(&mut bell, &stop, false);
        if told != Some(bell.next()) {
            told = Some(bell.next());
            println!("{}", bell.next().map_or("Nada marcado por enquanto.".to_owned(), |t| format!("O próximo é {}.", when(t, home::now()))));
        }
        match console.heard(BEAT) {
            Heard::Line(l) if leaves(&l) => break,
            // Nobody at the keyboard: only the signal ends it.
            Heard::Over => std::thread::sleep(BEAT),
            _ => {}
        }
        if signal::asked() || stop.pressed() {
            break;
        }
    }
    Ok("Avisos desligados.".to_owned())
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::RefCell;

    #[test]
    fn a_conversation_with_memory() {
        let folder = std::env::temp_dir().join(format!("boxbox-conversa-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&folder);
        let (told, gives) = (RefCell::new(Vec::new()), RefCell::new(Some(Ok("**Regue** de manhã.".to_owned()))));
        let think = |system: &str, user: &str| {
            told.borrow_mut().push((system.to_owned(), user.to_owned()));
            gives.borrow().clone()
        };
        let t = Talker { book: Book::at(&folder), think: &think, stop: Stop::default() };
        let day = Moment::new(2026, 12, 30, 9, 12).expect("a day");
        let says = |what: &str, at: i64| match t.hear(what, day.plus(at)) {
            Turn::Says(s) => s,
            Turn::Does(r) => format!("faz: {r}"),
        };
        assert_eq!(says("box box, lembra que eu planto tomate em vaso", 0), "Guardei: eu planto tomate em vaso.");
        assert!(says("  ", 0) == EMPTY && told.borrow().is_empty());
        assert_eq!(says("como cuidar do tomate no calor?", 5), "Regue de manhã.");
        assert!(told.borrow()[0].0.contains("- Eu planto tomate em vaso") && told.borrow()[0].1 == "como cuidar do tomate no calor?");
        says("e quanto de água?", 60);
        assert!(told.borrow()[1].1.contains("Pessoa: como cuidar do tomate no calor?\nVocê: Regue de manhã.\n"), "{:?}", told.borrow()[1]);
        // What it says that it did is not true: here it only talks.
        *gives.borrow_mut() = Some(Ok("Pronto, lembrete criado para as 8.".to_owned()));
        assert_eq!(says("cuida disso pra mim então", 70), NOTHING);
        *gives.borrow_mut() = Some(Err("O serviço está ocupado.".to_owned()));
        assert_eq!(says("por que a folha amarela?", 80), "O serviço está ocupado.");
        *gives.borrow_mut() = None;
        assert_eq!(says("por que o céu é azul?", 90), LOST);
        // What is for the screen, and what is for later.
        assert_eq!(says("abre o navegador", 100), "faz: abre o navegador");
        let asked = told.borrow().len();
        for later in ["todo dia às 8h me lembra de regar", "me avisa quando o dólar passar de 6", "abre o navegador amanhã às 8h", "toda segunda abre o navegador", "de hora em hora abre o site da loja", "todo dia às 7h30, pesquisa notícias"] {
            assert!(says(later, 110).contains("por aqui"), "{later}");
        }
        assert_eq!(says("lembra que eu corro todo dia", 115), "Guardei: eu corro todo dia.");
        assert_eq!(told.borrow().len(), asked);
        assert_eq!(t.book.read().expect("a diary").ringing(), 0);
        // A broken file: it is said, and nothing is made up.
        std::fs::write(folder.join("conversa.json"), "{quebrado").expect("written");
        let _ = std::fs::remove_file(folder.join("conversa.json.copia"));
        assert!(says("anota comprar adubo", 120).contains("não mexi nele"));
        assert_eq!(std::fs::read_to_string(folder.join("conversa.json")).ok().as_deref(), Some("{quebrado"));
        let _ = std::fs::remove_dir_all(folder);
    }

    #[test]
    fn only_a_goodbye_leaves() {
        assert!(leaves("Sair") && leaves("tchau!") && !leaves("sair de casa às 8") && !leaves("para o timer"));
    }
}
