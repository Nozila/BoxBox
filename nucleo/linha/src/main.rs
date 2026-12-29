//! Box Box in the command line. `faz` does a request and asks in the terminal before what matters, `plano` only says what would
//! be done, `tela` says what is on the screen, and `computador` how busy the computer is. The last three never click, write or open anything.
#![forbid(unsafe_code)]
use boxbox_agente::agent::{Agent, Clock, End, Person, Stop};
use boxbox_agente::apps;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_agente::mind::Mind;
use boxbox_agente::native::WIDE;
use boxbox_agente::reflex::{self, Home};
use boxbox_agente::sight::list;
use boxbox_linha::console::{shown, Console};
use boxbox_linha::engine::Engine;
use boxbox_linha::home;
use boxbox_linha::screen::Reader;
use boxbox_sistema::machine::{disk, memory, Room, Ticks};
use std::process::ExitCode;
use std::time::Duration;

const HELP: &str = "Box Box na linha de comando.

  boxbox-linha faz <pedido>              cumpre o pedido, perguntando aqui antes do que importa
  boxbox-linha faz --so-plano <pedido>   só diz o que faria, sem tocar em nada
  boxbox-linha plano <pedido>            o mesmo
  boxbox-linha tela [segundos]           espera (5 segundos, se você não disser) e lê a janela da frente
  boxbox-linha computador                quanto do processador, da memória e do disco está em uso agora
  boxbox-linha --versao                  a versão dele

Enquanto ele trabalha, escreva parar e aperte Enter, ou aperte Ctrl+C, e ele para. Só s ou sim é um sim.
Terminais, senhas e bancos ele não lê e não usa.

O que não é um caminho pronto usa a IA que roda neste computador, em 127.0.0.1:
  BOXBOX_MOTOR_PORTA     a porta dela
  BOXBOX_MOTOR_CHAVE     a chave, se ela pedir uma
  BOXBOX_MOTOR_MODELO    o nome do modelo, se ela tiver mais de um. O mage-4b trabalha olhando a janela a cada passo
  BOXBOX_MOTOR_VE        sim, se o modelo entende imagens: só então ele recebe a da janela";

const NO_MIND: &str = "Nenhuma IA ligada: só faço o que tem caminho pronto. Diga a porta dela em BOXBOX_MOTOR_PORTA.";

/// The plan is worth something also without the screen: then it says so and goes on.
struct OrBlank(Reader);

impl Screen for OrBlank {
    fn look(&mut self) -> Result<Look, Lost> {
        self.0.look().or_else(|e| {
            if let Lost::Broken(why) = e {
                eprintln!("Sem ver a tela: {}", shown(&why));
            }
            Ok(Look::default())
        })
    }

    fn click(&mut self, at: Place, how: Click) -> Result<(), Lost> {
        self.0.click(at, how)
    }

    fn write(&mut self, at: Place, text: &str) -> Result<(), Lost> {
        self.0.write(at, text)
    }

    fn hold(&mut self, turn: u64, key: &str) -> Result<(), Lost> {
        self.0.hold(turn, key)
    }

    fn release(&mut self) {}
}

/// Nobody is asked anything here, and what is not asked is not allowed.
struct Nobody;

impl Person for Nobody {
    fn shows(&mut self, what: &str) {
        eprintln!("{}...", shown(what));
    }

    fn allows(&mut self, _question: &str) -> bool {
        false
    }

    fn answers(&mut self, _question: &str) -> Option<String> {
        None
    }
}

fn no(why: &str) -> End {
    End { says: why.to_owned(), ..End::default() }
}

fn engine(stop: &Stop) -> Option<Engine> {
    let says = |name: &str| std::env::var(name).unwrap_or_default();
    let port = says("BOXBOX_MOTOR_PORTA").trim().parse().ok()?;
    Some(Engine::new(port, says("BOXBOX_MOTOR_CHAVE").trim(), &says("BOXBOX_MOTOR_MODELO"))?.seeing(says("BOXBOX_MOTOR_VE").trim().eq_ignore_ascii_case("sim")).until(stop))
}

/// Does the request, or only says how it would be done.
fn does(request: &str, only_plan: bool) -> End {
    let stop = Stop::default();
    let (engine, mut reader, mut clock) = (engine(&stop), Reader::new(request, &stop), Clock::default());
    let mind = engine.as_ref().map(|e| e as &dyn Mind);
    let (apps, browser) = reader.installed();
    // The voice wrote what it heard: from here on the request has the name that the program really has.
    let request = &apps::heard(request, &apps, browser.as_deref());
    reader = reader.about(request);
    if mind.is_some_and(Mind::native) {
        reader = reader.wide(WIDE as usize);
    }
    let home = Home { apps: apps.clone(), browser, mind: mind.is_some(), windows: false, point: home::point() };
    let plans = |text: &str, some: bool| reflex::plan(text, &home, some);
    if mind.is_none() {
        eprintln!("{NO_MIND}");
    }
    let (mut blank, mut acting, mut nobody, mut console);
    let (screen, person): (&mut dyn Screen, &mut dyn Person) = if only_plan {
        (blank, nobody) = (OrBlank(reader), Nobody);
        (&mut blank, &mut nobody)
    } else {
        (acting, console) = (reader.acting(), Console::new(&stop));
        (&mut acting, &mut console)
    };
    let mut agent = Agent::new(request, home::now(), screen, mind, person, &mut clock);
    agent.stop = stop;
    agent.month_first = home::month_first();
    agent.plans = Some(&plans);
    agent.apps = apps;
    if only_plan {
        return agent.plan();
    }
    let file = home::file();
    agent.ways = file.as_deref().and_then(home::ways);
    let end = agent.run();
    if let (true, Some(file), Some(ways)) = (agent.learned, &file, &agent.ways) {
        if let Err(e) = home::keep(file, ways) {
            eprintln!("Não consegui guardar este caminho para a próxima vez: {e}");
        }
    }
    end
}

fn screen(seconds: u64) -> End {
    if seconds > 0 {
        eprintln!("Ponha na frente a janela que eu devo ler. Leio em {seconds} s.");
        std::thread::sleep(Duration::from_secs(seconds));
    }
    match Reader::new("", &Stop::default()).look() {
        Ok(Look { sight, .. }) => match sight.shut {
            Some(why) => no(&why),
            None => End { good: true, says: list(&sight, 9000), open: None },
        },
        Err(Lost::Broken(why)) => no(&why),
        Err(_) => no("Não consegui ler a tela."),
    }
}

/// Gigabytes as the main program counts them, with a comma.
fn room(r: Room) -> String {
    let giga = |n: u64| format!("{:.1}", n as f64 / 1_073_741_824.0).replace('.', ",");
    format!("{} GB livres de {} GB", giga(r.free), giga(r.total))
}

/// Read once, when it is asked. What the system does not tell is said, and the rest is still shown.
fn computer() -> End {
    let before = Ticks::now();
    std::thread::sleep(Duration::from_millis(700));
    let busy = before.and_then(|b| Ok(Ticks::now()?.since(b)));
    let busy = busy.ok().flatten().map(|b| format!("{:.0}% em uso", b * 100.0));
    let home = std::env::home_dir().or_else(|| std::env::current_dir().ok()).and_then(|h| disk(&h).ok());
    let all = [("Processador", busy), ("Memória", memory().ok().map(room)), ("Disco da sua pasta", home.map(room))];
    let good = all.iter().any(|(_, r)| r.is_some());
    let lines: Vec<String> = all.into_iter().map(|(n, r)| format!("{n}: {}", r.unwrap_or_else(|| "o sistema não disse".to_owned()))).collect();
    End { good, says: lines.join("\n"), open: None }
}

fn main() -> ExitCode {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let end = match args.split_first() {
        Some((what, [])) if matches!(what.as_str(), "--help" | "-h" | "--ajuda" | "ajuda") => End { good: true, ..no(HELP) },
        Some((what, [])) if matches!(what.as_str(), "--version" | "--versao") => End { good: true, ..no(concat!("boxbox-linha ", env!("CARGO_PKG_VERSION"))) },
        Some((what, [])) if what == "computador" => computer(),
        Some((what, rest)) if what == "plano" && !rest.concat().trim().is_empty() => does(&rest.join(" "), true),
        Some((what, rest)) if what == "faz" => {
            let words: Vec<&str> = rest.iter().map(String::as_str).filter(|w| *w != "--so-plano").collect();
            let request = words.join(" ");
            if request.trim().is_empty() || request.starts_with("--") { no(HELP) } else { does(&request, words.len() < rest.len()) }
        }
        Some((what, rest)) if what == "tela" && rest.len() < 2 => match rest.first().map_or(Ok(5), |s| s.parse::<u64>()) {
            Ok(seconds) => screen(seconds.min(60)),
            Err(_) => no(HELP),
        },
        _ => no(HELP),
    };
    if end.good {
        println!("{}", shown(&end.says));
        ExitCode::SUCCESS
    } else {
        eprintln!("{}", shown(&end.says));
        ExitCode::FAILURE
    }
}
