//! Box Box in the command line. `plano` says what would be done for a request, `tela` says what is on the screen. Neither of
//! them clicks, writes or opens anything.
#![forbid(unsafe_code)]
use boxbox_agente::agent::{Agent, Clock, End, Person};
use boxbox_agente::clock::Moment;
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_agente::mind::Mind;
use boxbox_agente::sight::list;
use boxbox_linha::engine::Engine;
use boxbox_linha::screen::Reader;
use std::process::ExitCode;
use std::time::{Duration, SystemTime, UNIX_EPOCH};

const HELP: &str = "Box Box na linha de comando. Ele não clica, não escreve e não abre nada.

  boxbox-linha plano <pedido>     diz o que faria para cumprir o pedido
  boxbox-linha tela [segundos]    espera (5 segundos, se você não disser) e lê a janela da frente

O plano usa a IA que roda neste computador, em 127.0.0.1:
  BOXBOX_MOTOR_PORTA     a porta dela
  BOXBOX_MOTOR_CHAVE     a chave, se ela pedir uma
  BOXBOX_MOTOR_MODELO    o nome do modelo, se ela tiver mais de um";

/// The plan is worth something also without the screen: then it says so and goes on.
struct OrBlank(Reader);

impl Screen for OrBlank {
    fn look(&mut self) -> Result<Look, Lost> {
        self.0.look().or_else(|e| {
            if let Lost::Broken(why) = e {
                eprintln!("Sem ver a tela: {why}");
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
        eprintln!("{what}...");
    }

    fn allows(&mut self, _question: &str) -> bool {
        false
    }

    fn answers(&mut self, _question: &str) -> Option<String> {
        None
    }
}

fn engine() -> Option<Engine> {
    let says = |name: &str| std::env::var(name).unwrap_or_default();
    let port = says("BOXBOX_MOTOR_PORTA").trim().parse().ok()?;
    Engine::new(port, says("BOXBOX_MOTOR_CHAVE").trim(), &says("BOXBOX_MOTOR_MODELO"))
}

/// The day by the clock of the world; the plan does not depend on the hour.
fn today() -> Moment {
    let s = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| d.as_secs());
    Moment::since(i64::try_from(s).unwrap_or(0))
}

fn plan(request: &str) -> End {
    let (mut screen, mut clock) = (OrBlank(Reader::new(request)), Clock::default());
    let engine = engine();
    let mind = engine.as_ref().map(|e| e as &dyn Mind);
    if mind.is_none() {
        return End { says: "Para montar o plano eu preciso da IA deste computador. Diga a porta dela em BOXBOX_MOTOR_PORTA. Não fiz nada.".to_owned(), ..End::default() };
    }
    Agent::new(request, today(), &mut screen, mind, &mut Nobody, &mut clock).plan()
}

fn screen(seconds: u64) -> End {
    if seconds > 0 {
        eprintln!("Ponha na frente a janela que eu devo ler. Leio em {seconds} s.");
        std::thread::sleep(Duration::from_secs(seconds));
    }
    match Reader::new("").look() {
        Ok(Look { sight, .. }) => match sight.shut {
            Some(why) => End { says: why, ..End::default() },
            None => End { good: true, says: list(&sight, 9000), open: None },
        },
        Err(Lost::Broken(why)) => End { says: why, ..End::default() },
        Err(_) => End { says: "Não consegui ler a tela.".to_owned(), ..End::default() },
    }
}

fn main() -> ExitCode {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let end = match args.split_first() {
        Some((what, rest)) if what == "plano" && !rest.concat().trim().is_empty() => plan(&rest.join(" ")),
        Some((what, rest)) if what == "tela" && rest.len() < 2 => match rest.first().map_or(Ok(5), |s| s.parse::<u64>()) {
            Ok(seconds) => screen(seconds.min(60)),
            Err(_) => End { says: HELP.to_owned(), ..End::default() },
        },
        _ => End { says: HELP.to_owned(), ..End::default() },
    };
    if end.good {
        println!("{}", end.says);
        ExitCode::SUCCESS
    } else {
        eprintln!("{}", end.says);
        ExitCode::FAILURE
    }
}
