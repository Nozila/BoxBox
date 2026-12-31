//! Box Box in the command line. `faz` does a request and asks in the terminal before what matters, `plano` only says what would
//! be done, `desenha` puts a drawing in a file, `tela` says what is on the screen, `computador` how busy the computer is, and `painel` shows that on the phone. Only the
//! first one clicks, writes or opens anything.
#![forbid(unsafe_code)]
use boxbox_agente::agent::{Agent, Clock, End, Mark, Person, Stop};
use boxbox_agente::apps;
use boxbox_agente::chat::today;
use boxbox_agente::crossed::{crossed, speaks, spoken, English};
use boxbox_agente::english;
use boxbox_agente::deed;
use boxbox_agente::fluent::Known;
use boxbox_agente::{guide, haste, lesson, routine, vigil};
use boxbox_agente::hands::{Click, Look, Lost, Place, Screen};
use boxbox_agente::inquiry::Net;
use boxbox_agente::kit::Found;
use boxbox_agente::lang::{self, en};
use boxbox_agente::makers::{seeker, GEMINI, OWN};
use boxbox_agente::mind::Mind;
use boxbox_agente::native::{listed, WIDE};
use boxbox_agente::reflex::{self, Home};
use boxbox_agente::relief::{Choice, Place as Seat};
use boxbox_agente::sight::list;
use boxbox_agente::tasks::Did;
use boxbox_linha::book::Book;
use boxbox_linha::chest;
use boxbox_linha::console::{aside, shown, Console};
use boxbox_linha::crew::Work;
use boxbox_linha::engine::Engine;
use boxbox_linha::errands;
use boxbox_linha::fluency;
use boxbox_linha::home;
use boxbox_linha::ias;
use boxbox_linha::keys::Ring;
use boxbox_linha::mail::{self, Mail};
use boxbox_linha::yard::{self, Ground};
use boxbox_linha::panel::door::Door;
use boxbox_linha::panel::{self, Board};
use boxbox_linha::papers;
use boxbox_linha::playing::Games;
use boxbox_linha::plugs::{self, Plugs};
use boxbox_linha::porter;
use boxbox_linha::queue::Queue;
use boxbox_linha::screen::Reader;
use boxbox_linha::starts;
use boxbox_linha::sketch::{self, Company, Desk};
use boxbox_linha::tab::{self, Tab};
use boxbox_linha::talker::{screen as screen_work, watch, watch_alone, Job, Talker};
use boxbox_linha::web::Web;
use boxbox_sistema::machine::{disk, memory, Battery, Meter, Reading, Room, State};
use std::cell::RefCell;
use std::io::IsTerminal;
use std::path::Path;
use std::process::ExitCode;
use std::time::Duration;

const HELP: &str = "Box Box na linha de comando.

  boxbox-linha faz <pedido>              cumpre o pedido, perguntando aqui antes do que importa
  boxbox-linha faz --so-plano <pedido>   só diz o que faria, sem tocar em nada
  boxbox-linha plano <pedido>            o mesmo
  boxbox-linha conversa [frase]          responde e lembra: lembretes, compras, gastos, notas, agenda, contas e o que já foi
                                         dito. Sem a frase, fica conversando. conversa ajuda mostra exemplos
  boxbox-linha idioma [pt|en|sistema]    a língua da conversa e dos avisos
  boxbox-linha avisa                     fica aberto, avisa na hora o que você marcou, faz as suas tarefas e mede as partidas
                                         dos jogos. No Linux e no Mac, avisa ligar faz isso abrir sozinho com o computador,
                                         e avisa desligar tira
  boxbox-linha desenha <pedido> [arquivo.png]
                                         faz o desenho em uma imagem, sem abrir programa nenhum. Depois peça a mudança do
                                         mesmo jeito (desenha pinta a casa de azul), desenha tira o fundo ou
                                         desenha desfaz. A imagem pode ser PNG ou JPEG
  boxbox-linha tela [segundos]           espera (5 segundos, se você não disser) e lê a janela da frente
  boxbox-linha le <arquivo>              o que está escrito nele: texto, Word, Excel, PowerPoint ou PDF (até 30 páginas)
  boxbox-linha computador                processador, placa de vídeo, memória, disco, ventoinhas e bateria agora
  boxbox-linha ia                        as IAs que pensam, a ordem delas, o uso e os limites. ia ajuda mostra o resto
  boxbox-linha email                     liga o seu e-mail: leio sem marcar como lido e só mando com o seu sim. email ajuda
                                         mostra como
  boxbox-linha casa                      liga as luzes, o roteador e as câmeras da sua casa. casa ajuda mostra como
  boxbox-linha programas                 liga programas e serviços de outros (MCP) para a conversa usar, com o seu sim.
                                         programas ajuda mostra como
  boxbox-linha visita                    deixa outros programas deste computador perguntarem ao Box Box, só o que você
                                         permitir. visita ajuda mostra como
  boxbox-linha painel [endereço]         mostra o computador no celular, só para ver
  boxbox-linha --versao                  a versão dele

Enquanto ele trabalha, escreva parar e aperte Enter, ou aperte Ctrl+C, e ele para. Só s ou sim é um sim.
Na tela, terminais, senhas e bancos ele não lê e não usa. Um comando no terminal só roda depois de você ver e dizer sim.

A conversa fica neste computador, em conversa.json. No Windows é o mesmo arquivo do Box Box com janela.
  BOXBOX_PASTA           outra pasta para ela

O que não é um caminho pronto usa a IA que roda neste computador, em 127.0.0.1:
  BOXBOX_MOTOR_PORTA     a porta dela
  BOXBOX_MOTOR_CHAVE     a chave, se ela pedir uma
  BOXBOX_MOTOR_MODELO    o nome do modelo, se ela tiver mais de um. O mage-4b trabalha olhando a janela a cada passo
  BOXBOX_MOTOR_VE        sim, se o modelo entende imagens: só então ele recebe a da janela
  BOXBOX_MOTOR_COM_JOGO  sim, para ela trabalhar também com um jogo aberto. Sem isso, ela espera o jogo fechar
  BOXBOX_RESERVA_PORTA   outra IA deste computador, que continua a tarefa quando um jogo abre. Escolha uma que não use a
                         placa de vídeo. _CHAVE, _MODELO e _VE valem como nas de cima";

const NO_MIND: &str = "Nenhuma IA ligada: só faço o que tem caminho pronto. Diga a porta dela em BOXBOX_MOTOR_PORTA, ou veja boxbox-linha ia.";

/// The plan is worth something also without the screen: then it says so and goes on.
struct OrBlank(Reader);

impl Screen for OrBlank {
    fn look(&mut self) -> Result<Look, Lost> {
        self.0.look().or_else(|e| {
            if let Lost::Broken(why) = e {
                note(&format!("Sem ver a tela: {why}"));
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
        aside(&format!("{}...", crossed(what)));
    }

    fn allows(&mut self, _question: &str) -> bool {
        false
    }

    fn answers(&mut self, _question: &str) -> Option<String> {
        None
    }
}

/// Beside the answer, for the person to know.
fn note(what: &str) {
    aside(&crossed(what));
}

fn no(why: &str) -> End {
    End { says: why.to_owned(), ..End::default() }
}

/// The AI of this computer whose port, key and model are in the variables that begin like this.
fn named(name: &str, stop: &Stop) -> Option<Engine> {
    let says = |part: &str| std::env::var(format!("{name}_{part}")).unwrap_or_default();
    let engine = Engine::new(says("PORTA").trim().parse().ok()?, says("CHAVE").trim(), &says("MODELO"))?;
    Some(engine.seeing(yes(&says("VE"))).until(stop))
}

fn yes(said: &str) -> bool {
    ["sim", "yes"].iter().any(|y| said.trim().eq_ignore_ascii_case(y))
}

/// It leaves the computer to a game that is open, unless the person said otherwise.
fn engine(stop: &Stop, in_game: bool) -> Option<Engine> {
    let engine = named("BOXBOX_MOTOR", stop)?;
    let stays = in_game || yes(&std::env::var("BOXBOX_MOTOR_COM_JOGO").unwrap_or_default());
    Some(if stays { engine } else { engine.leaving(Games::here()) })
}

/// The one that goes on when a game opens. What it runs on is up to the person, so it does not leave.
fn reserve(stop: &Stop) -> Option<Engine> {
    named("BOXBOX_RESERVA", stop)
}

/// How a request is done.
enum Way<'a> {
    /// Only said how it would be.
    Plan,
    /// With whoever is in the terminal; one that is already open, in a conversation.
    With(Option<&'a mut Console<std::io::Stderr>>),
    /// By itself, with nobody to ask: what needs a yes is not done.
    Alone(&'a Stop),
}

/// The same in the language of the person. The plans and the rules read Portuguese.
fn does(job: &Job, way: Way) -> End {
    let request = job.request;
    let turned = if spoken() { english::turn(request) } else { None };
    let end = works(&Job { request: turned.as_deref().unwrap_or(request), ..*job }, way);
    // What to ask for is what the person wrote, and not how it was understood.
    let says = turned.map_or_else(|| end.says.clone(), |t| end.says.replace(&format!("“{t}”"), &format!("“{request}”")));
    End { says: crossed(&says), open: end.open.as_deref().map(crossed), did: end.did.iter().map(|d| crossed(d)).collect(), stuck: crossed(&end.stuck), ..end }
}

/// Does the request, or only says how it would be done.
fn works(job: &Job, way: Way) -> End {
    let (request, only_plan, alone) = (job.request, matches!(way, Way::Plan), matches!(way, Way::Alone(_)));
    let stop = match &way {
        Way::With(Some(c)) => c.stop(),
        Way::Alone(stop) => (*stop).clone(),
        _ => Stop::default(),
    };
    let file = home::file();
    let choice = ias::choice(file.as_deref()).unwrap_or_else(|why| {
        aside(why);
        None
    });
    let (engine, reserve) = (engine(&stop, choice.as_ref().is_some_and(|c| c.in_game)), reserve(&stop));
    let (mut reader, mut clock) = (Reader::new(request, &stop), Clock::default());
    // The one of this computer that was named here, and is not in the line, thinks alone: nothing leaves then.
    let choice = choice.filter(|c| engine.is_none() || c.seats.iter().any(|p| p.maker == OWN));
    let (ring, tab) = (Ring::here(), Tab::at(file.as_deref().map(|f| f.with_file_name(tab::FILE))));
    let line = choice.map(|c| Queue::new(c, engine.as_ref(), &ring, &tab, &stop)).filter(Queue::ready);
    let mut others: Vec<&dyn Mind> = reserve.iter().map(|e| e as &dyn Mind).collect();
    let mind = match (&engine, &line) {
        // One that works by looking is spoken to directly, and the line goes on from where it stops.
        (Some(e), Some(q)) if e.native() && q.at_home() => {
            others.extend(q.takes_over().then_some(q as &dyn Mind));
            Some(e as &dyn Mind)
        }
        (_, Some(q)) => Some(q as &dyn Mind),
        (e, None) => e.as_ref().map(|e| e as &dyn Mind),
    };
    // What the AI writes for the person is in the language of the person.
    let first = mind.filter(|_| spoken()).map(English);
    let next: Vec<English> = others.iter().copied().map(English).collect();
    let mind = first.as_ref().map(|m| m as &dyn Mind).or(mind);
    if spoken() {
        others = next.iter().map(|m| m as &dyn Mind).collect();
    }
    let (apps, browser) = reader.installed();
    // The voice wrote what it heard: from here on the request has the name that the program really has.
    let request = &apps::heard(request, &apps, browser.as_deref());
    reader = reader.about(request);
    if mind.is_some_and(Mind::native) || reserve.as_ref().is_some_and(Mind::native) {
        reader = reader.wide(WIDE as usize);
    }
    let shops = file.as_deref().and_then(home::shops);
    let home = Home { apps: apps.clone(), browser, mind: mind.is_some(), windows: cfg!(windows), point: home::point(), shops: shops.clone().unwrap_or_default() };
    let plans = |text: &str, some: bool| reflex::plan(text, &home, some).or_else(|| reflex::plan(&english::turn(text).filter(|_| spoken())?, &home, some));
    if mind.is_none() {
        note(NO_MIND);
    }
    let _busy = match &way {
        Way::With(Some(c)) if vigil::wanted(request).is_none() && !guide::wanted(request) && lesson::wanted(request).is_none() => Some(c.works()),
        _ => None,
    };
    let (mut blank, mut acting, mut nobody, mut console);
    let (screen, person): (&mut dyn Screen, &mut dyn Person) = match way {
        Way::Plan => {
            (blank, nobody) = (OrBlank(reader), Nobody);
            (&mut blank, &mut nobody)
        }
        Way::Alone(_) => {
            (acting, nobody) = (reader.acting(), Nobody);
            (&mut acting, &mut nobody)
        }
        Way::With(Some(c)) => {
            acting = reader.acting();
            (&mut acting, c)
        }
        Way::With(None) => {
            (acting, console) = (reader.acting(), Console::new(&stop));
            (&mut acting, &mut console)
        }
    };
    let begun = home::now();
    if !only_plan {
        let (waits, taught) = (vigil::wanted(request), lesson::wanted(request));
        if alone && (waits.is_some() || taught.is_some() || guide::wanted(request)) {
            return no("Isso eu só faço com você aqui.");
        }
        if let Some(what) = waits {
            return vigil::run(&what, screen, mind, person, &mut clock, &stop);
        }
        if let Some(name) = taught {
            let Some(mut ways) = file.as_deref().and_then(home::ways) else { return no("Não consegui ler o que eu já aprendi, então não vou gravar por cima.") };
            let end = lesson::Class { screen, person, pace: &mut clock, stop: &stop, apps: &apps, time: routine::stamp(begun) }.learn(&name, &mut ways);
            return match file.as_deref().filter(|_| end.good).map(|f| home::keep(f, &ways)) {
                Some(Err(e)) => no(&format!("Vi os passos, mas não consegui guardar: {e}")),
                _ => end,
            };
        }
        if guide::wanted(request) && !file.as_deref().and_then(home::ways).is_some_and(|w| lesson::knows(&w, request)) {
            return guide::run(request, screen, mind, person, &mut clock, &stop);
        }
    }
    let web = Web::here();
    let journal = file.as_deref().filter(|_| !only_plan).and_then(|f| home::Journal::begin(f, request));
    let write = |m: &Mark| journal.iter().for_each(|j| j.write(m));
    let mut agent = Agent::new(request, begun, screen, mind, person, &mut clock);
    agent.stop = stop;
    agent.reserve = others;
    agent.month_first = home::month_first();
    agent.plans = Some(&plans);
    agent.net = web.as_ref().map(|w| w as &dyn Net);
    (agent.apps, agent.shops, agent.windows) = (apps, shops, cfg!(windows));
    if only_plan {
        return agent.plan();
    }
    agent.ways = file.as_deref().and_then(home::ways);
    agent.tried = file.as_deref().map_or_else(String::new, |f| home::tried(f, request, begun));
    if agent.tried.is_empty() {
        job.before.clone_into(&mut agent.tried);
    }
    agent.given = job.given.map(str::to_owned);
    agent.journal = Some(&write);
    let end = agent.run();
    if let Some(f) = &file {
        let trail = Some(agent.left()).filter(|t| !end.good && !t.is_empty());
        if let Err(e) = home::try_later(f, request, home::now(), trail.as_deref()) {
            note(&format!("Não consegui guardar onde parei, então a próxima tentativa recomeça do início: {e}"));
        }
    }
    if let (true, Some(file), Some(ways)) = (agent.learned, &file, &agent.ways) {
        if let Err(e) = home::keep(file, ways) {
            note(&format!("Não consegui guardar este caminho para a próxima vez: {e}"));
        }
    }
    if let (true, Some(file), Some(shops)) = (agent.shopped, &file, &agent.shops) {
        // It is only a shorter way: without it everything works the same.
        let _ = home::keep_shops(file, shops);
    }
    end
}

/// Whoever is in the terminal while it draws.
struct Beside {
    console: RefCell<Console<std::io::Stderr>>,
    stop: Stop,
}

impl Company for Beside {
    fn says(&self, what: &str) {
        self.console.borrow_mut().shows(what);
    }

    fn allows(&self, question: &str) -> bool {
        self.console.borrow_mut().allows(question)
    }

    fn stopped(&self) -> bool {
        self.stop.pressed()
    }
}

const QUESTION: &str = "Para desenhar, o Gemini faz bem melhor do que a IA deste computador. Só o que você pediu para desenhar e o próprio desenho vão para o Google, pela sua chave. Uso o Gemini nos desenhos?";

/// A drawing in a file. No program is touched.
fn draws(said: &[String]) -> End {
    let (request, to) = sketch::apart(said);
    let (Some(file), Ok(here)) = (home::file(), std::env::current_dir()) else { return no("Não achei a sua pasta neste computador, e é nela que eu guardo o desenho para mudar depois.") };
    let stop = Stop::default();
    let choice = ias::choice(Some(&file)).unwrap_or_else(|why| {
        aside(why);
        None
    });
    let engine = engine(&stop, choice.as_ref().is_some_and(|c| c.in_game));
    let choice = choice.filter(|c| engine.is_none() || c.seats.iter().any(|p| p.maker == OWN));
    let (ring, tab) = (Ring::here(), Tab::at(Some(file.with_file_name(tab::FILE))));
    let line = |c: Choice| Queue::new(c, engine.as_ref(), &ring, &tab, &stop);
    let with = Beside { console: RefCell::new(Console::new(&stop)), stop: stop.clone() };
    let mut drawer = None;
    if let Some(c) = choice.as_ref().filter(|_| sketch::thinks(&request)) {
        let q = line(c.clone());
        let works = |p: &Seat| q.works(p);
        // Asked once, and only when there is somebody to answer.
        if c.offers(&works) && std::io::stdin().is_terminal() {
            let gemini = Seat::new(GEMINI, None);
            let yes = with.allows(QUESTION);
            if let Err(e) = ias::drawn_by(&file, yes.then_some(&gemini)) {
                note(&format!("Não consegui guardar essa escolha, então vou perguntar de novo: {e}"));
            }
            drawer = yes.then_some(gemini);
        } else {
            drawer = c.drawer(&works).cloned();
        }
    }
    let line = choice.map(|c| if let Some(d) = drawer { c.only(d) } else { c }).map(line).filter(Queue::ready);
    let mind = line.as_ref().map(|q| q as &dyn Mind).or(engine.as_ref().map(|e| e as &dyn Mind));
    let folder = file.parent().unwrap_or(&here);
    match (Desk { folder, here: &here, mind, nobody: NO_MIND, with: &with }).draw(&request, to.as_deref()) {
        Ok(says) => End { good: true, ..no(&says) },
        Err(why) => no(&why),
    }
}

/// What a file says. It is only read here, and nothing of it leaves the computer.
fn reads(file: &str) -> End {
    match papers::read(Path::new(file)) {
        Ok(says) => End { good: true, ..no(&says) },
        Err(why) => no(&why),
    }
}

fn screen(seconds: u64) -> End {
    if seconds > 0 {
        note(&format!("Ponha na frente a janela que eu devo ler. Leio em {seconds} s."));
        std::thread::sleep(Duration::from_secs(seconds));
    }
    match Reader::new("", &Stop::default()).look() {
        Ok(Look { sight, .. }) => match sight.shut {
            Some(why) => no(&why),
            None => End { good: true, says: if spoken() { listed(&sight) } else { list(&sight, 9000) }, ..End::default() },
        },
        Err(Lost::Broken(why)) => no(&why),
        Err(_) => no("Não consegui ler a tela."),
    }
}

/// Gigabytes as the main program counts them, with a comma.
fn room(r: Room) -> String {
    let giga = |n: u64| format!("{:.1}", n as f64 / 1_073_741_824.0).replace('.', if spoken() { "." } else { "," });
    format!("{} GB livres de {} GB", giga(r.free), giga(r.total))
}

const UNTOLD: &str = "não informado";

/// Only what was told, or that nothing was.
fn told(l: Vec<Option<String>>) -> String {
    let l: Vec<String> = l.into_iter().flatten().collect();
    if l.is_empty() { UNTOLD.to_owned() } else { l.join(", ") }
}

/// One line for each part of the computer.
fn parts(r: &Reading) -> Vec<String> {
    let used = |b: Option<f64>| b.map(|b| format!("{:.0}% em uso", b * 100.0));
    let warm = |t: Option<f64>| t.map(|t| format!("{t:.0} °C"));
    let mhz = |m: Option<f64>| m.map(|m| format!("{m:.0} MHz"));
    let mut l = vec![format!("Processador: {}", told(vec![used(r.busy)])), format!("Relógio do processador: {}", told(vec![mhz(r.mhz)])), format!("Temperatura do processador: {}", told(vec![warm(r.celsius)]))];
    for c in &r.cards {
        let fan = c.rpm.map(|n| format!("ventoinha a {n} rpm")).or(c.fan.map(|n| format!("ventoinha a {n}%")));
        let own = c.memory.map(|m| format!("memória com {}", room(m)));
        let what = if c.asleep { "desligada pelo sistema para economizar".to_owned() } else { told(vec![used(c.busy), warm(c.celsius), mhz(c.mhz), c.watts.map(|w| format!("{w:.0} W")), fan, own]) };
        // One without a name is called by its kind already.
        l.push(format!("Placa de vídeo {}: {what}", c.name.trim_start_matches("Placa de vídeo ")));
    }
    if r.cards.is_empty() {
        l.push(format!("Placa de vídeo: {UNTOLD}"));
    }
    let fans = r.fans.iter().map(|f| Some(if f.rpm == 0 { format!("{} parada", f.name) } else { format!("{} a {} rpm", f.name, f.rpm) }));
    l.push(format!("Ventoinhas: {}", told(fans.collect())));
    l.push(format!("Bateria: {}", match r.battery {
        Battery::Unknown => UNTOLD.to_owned(),
        Battery::Absent => "este computador não tem".to_owned(),
        Battery::Here { percent, state } => {
            let state = match state {
                State::Draining => Some("gastando"),
                State::Charging => Some("carregando"),
                State::Plugged => Some("na tomada"),
                State::Unknown => None,
            };
            told(vec![percent.map(|p| format!("{p}%")), state.map(str::to_owned)])
        }
    }));
    l
}

/// Read once, when it is asked. What the system does not tell is said, and the rest is still shown.
fn computer() -> End {
    let mut meter = Meter::open();
    std::thread::sleep(Duration::from_millis(700));
    let mut lines = parts(&meter.read());
    let home = std::env::home_dir().or_else(|| std::env::current_dir().ok()).and_then(|h| disk(&h).ok());
    lines.push(format!("Memória: {}", told(vec![memory().ok().map(room)])));
    lines.push(format!("Disco da sua pasta: {}", told(vec![home.map(room)])));
    End { good: true, says: lines.join("\n"), ..End::default() }
}

/// How much the AI may write at once: also a whole document, inside a call.
const LONG: usize = 3000;

/// Asks the line of AIs, or the one of this computer. None when there is none.
fn thinks(system: &str, user: &str, stop: &Stop) -> Option<Result<String, String>> {
    let file = home::file();
    let choice = ias::choice(file.as_deref()).unwrap_or_else(|why| {
        aside(why);
        None
    });
    let engine = engine(stop, choice.as_ref().is_some_and(|c| c.in_game));
    let choice = choice.filter(|c| engine.is_none() || c.seats.iter().any(|p| p.maker == OWN));
    let (ring, tab) = (Ring::here(), Tab::at(file.as_deref().map(|f| f.with_file_name(tab::FILE))));
    let queue = |c: Choice| Queue::new(c, engine.as_ref(), &ring, &tab, stop);
    let choice = choice.filter(|c| queue(c.clone()).ready()).or_else(|| engine.as_ref().map(|_| Choice::own()))?;
    // The order of a conversation: who writes nonsense when it talks goes after the others.
    let (spokes, all) = (fluency::read(), queue(choice.clone()));
    let print = |p: &Seat| fluency::print(p, engine.as_ref().map(Engine::model));
    let known = Known { choice: &choice, spokes: &spokes, print: &print, avoid: haste::avoided() };
    let order = known.line(&|p| all.works(p));
    if known.slow(&order.seats[0]) {
        haste::slower();
    }
    let line = queue(order);
    if let Some(why) = line.yields() {
        return Some(Err(why));
    }
    note("Pensando…");
    let said = line.tell(system, user, None, LONG).map_err(|e| e.0);
    if let Some(news) = line.last().filter(|_| said.is_ok()).and_then(|s| fluency::answered(&known, &s)) {
        note(&news);
    }
    Some(said)
}

/// Asks the AIs of this computer what is known, to know whether they hold a conversation. By the person, now.
fn measures() -> End {
    let stop = Stop::default();
    let choice = match ias::choice(home::file().as_deref()) {
        Ok(choice) => choice,
        Err(why) => return no(why),
    };
    let engine = engine(&stop, choice.as_ref().is_some_and(|c| c.in_game));
    match fluency::measure(choice, engine.as_ref(), &stop) {
        Ok(says) => End { good: true, ..no(&says) },
        Err(why) => no(&why),
    }
}

/// The same, when nobody needs the computer.
fn tends(still: &(dyn Fn() -> bool + Sync)) {
    fluency::tend(engine(&Stop::default(), false).as_ref(), still);
}

/// Whether there is any AI to ask.
fn minded(stop: &Stop) -> bool {
    let file = home::file();
    let choice = ias::choice(file.as_deref()).ok().flatten();
    let engine = engine(stop, choice.as_ref().is_some_and(|c| c.in_game));
    let (ring, tab) = (Ring::here(), Tab::at(file.as_deref().map(|f| f.with_file_name(tab::FILE))));
    engine.is_some() || choice.is_some_and(|c| Queue::new(c, None, &ring, &tab, stop).ready())
}

/// Searches the internet with what the person has set up. Nothing in the error: no key here searches.
fn seeks(question: &str, stop: &Stop) -> Found {
    let file = home::file();
    let choice = ias::choice(file.as_deref()).ok().flatten().ok_or(None)?;
    let (ring, tab) = (Ring::here(), Tab::at(file.as_deref().map(|f| f.with_file_name(tab::FILE))));
    Queue::new(choice, None, &ring, &tab, stop).search(&seeker(&today(home::now()), en()), question)
}

/// In the language of the person.
fn within(book: &Book, what: impl FnOnce() -> End) -> End {
    lang::place(home::money(), home::month_first());
    lang::within(home::english(book.folder()), what)
}

/// Says the language of the conversation, or keeps another.
fn tongue(to: Option<&str>) -> End {
    let Some(book) = Book::here() else { return no("Não achei a sua pasta neste computador, e é nela que essa escolha fica guardada.") };
    let to = to.map(|s| s.to_lowercase());
    let to = match to.as_deref() {
        None => None,
        Some("pt" | "português" | "portugues" | "portuguese") => Some("pt"),
        Some("en" | "inglês" | "ingles" | "english") => Some("en"),
        Some("sistema" | "system" | "auto") => Some("sistema"),
        _ => return no("Use boxbox-linha idioma pt, en ou sistema."),
    };
    if let Some(to) = to {
        if let Err(e) = home::keep_tongue(book.folder(), to) {
            return no(&format!("Não consegui guardar o idioma: {e}"));
        }
    }
    let says = if home::english(book.folder()) { "The conversation is in English. To change it: boxbox-linha language pt" } else { "A conversa está em português. Para mudar: boxbox-linha idioma en" };
    End { good: true, ..no(says) }
}

/// What is still in plain words from before is closed now. On Windows the program with the window does it.
fn closes(book: &Book) {
    if cfg!(not(windows)) {
        lang::within(home::english(book.folder()), || chest::all(book.folder()));
    }
}

/// The conversation: one sentence, or until the person leaves.
fn talks(said: &str) -> End {
    let Some(book) = Book::here() else { return no("Não achei a sua pasta neste computador, e é nela que a conversa fica guardada.") };
    closes(&book);
    within(&book.clone(), || {
        // The program closed in the middle of something the last time: that is told, and it only goes on when the person says so.
        if let Some(c) = home::file().and_then(|f| home::cut(&f, home::now())) {
            let did = c.did.iter().map(|d| crossed(d)).collect();
            if let Ok(says) = book.edit(|d| deed::recover(d, &c.request, &c.trail, did, c.open.as_deref().map(crossed).as_deref(), home::now())) {
                aside(&says);
            }
        }
        talk(book, said)
    })
}

/// Whoever talks, with what this computer has.
fn talker<T>(book: Book, stop: &Stop, what: impl FnOnce(&Talker) -> T) -> T {
    let think = |system: &str, user: &str| thinks(system, user, stop);
    let (state, get) = (|| computer().says, |url: &str| errands::get(url, stop));
    let search = |question: &str| seeks(question, stop);
    let minded = || minded(stop);
    let drawer = errands::drawer(&book);
    let folder = book.clone();
    let day = |city: &str| errands::day(&folder, stop, city);
    let mail = Mail::here(book.folder(), stop);
    let ground = Ground::here(book.folder(), stop);
    let links = Plugs::here(book.folder(), stop);
    let own = |what: &boxbox_agente::own::Own| errands::own(&folder, stop, what);
    let talker = Talker { book, think: &think, computer: &state, get: &get, search: &search, own: &own, drawer, mail: &mail, yard: &ground, links: &links, stop: stop.clone(), minded: &minded, day: &day, work: WORK };
    what(&talker)
}

fn talk(book: Book, said: &str) -> End {
    let mut act = |job: &Job, with: Option<&mut Console<std::io::Stderr>>| does(job, Way::With(with));
    let says = talker(book, &Stop::default(), |t| if said.trim().is_empty() { t.stay(&mut act) } else { t.once(said, &mut act) });
    End { good: true, ..no(&says) }
}

/// How a task is done when its time comes.
const WORK: Work = Work { does: task, acts: |book, s| screen_work(s) && !yard::ours(book.folder(), s), turns: |book, g, stop| talker(book.clone(), stop, |t| t.turns(g, home::now())), get: errands::get, mail: |book, who, seen, stop| boxbox_agente::post::came(who, seen, &Mail::here(book.folder(), stop)).map_err(boxbox_agente::post::Fault::says), tends };

/// In the thread of the tasks, with nobody to answer.
fn task(book: &Book, todo: &str, stop: &Stop) -> Did {
    let act = |request: &str| {
        // The work on the screen thinks in Portuguese, and what it says crosses before it gets here.
        let end = lang::within(false, || does(&Job { request, ..Job::default() }, Way::Alone(stop)));
        if end.good { Did::Acted(end.says) } else { Did::Broke(end.says) }
    };
    talker(book.clone(), stop, |t| t.alone(todo, home::now(), &act))
}

/// Stays on to tell what was marked.
fn watches(how: &[String]) -> End {
    let folder = how.get(1).map(Path::new).filter(|p| p.is_absolute());
    let Some(book) = folder.map(Book::at).or_else(Book::here) else { return no("Não achei a sua pasta neste computador, e é nela que os avisos ficam guardados.") };
    closes(&book);
    let what = match how.first().map(String::as_str) {
        None => |b: &Book| watch(b, WORK),
        Some(starts::ALONE) => |b: &Book| watch_alone(b, WORK),
        Some("ligar" | "liga" | "on") => starts::turn_on,
        Some("desligar" | "desliga" | "off") => |_: &Book| starts::turn_off(),
        Some(_) => return no("Use boxbox-linha avisa, avisa ligar ou avisa desligar."),
    };
    within(&book, || match what(&book) {
        Ok(says) => End { good: true, ..no(&says) },
        Err(why) => no(&why),
    })
}

fn tell(what: &str) {
    println!("{}", crossed(what));
}

/// Until the person tells it to stop. Everything that is answered here is in 127.0.0.1.
fn board(at: Option<&str>) -> End {
    let name = at.and_then(panel::address);
    if at.is_some() && name.is_none() {
        return no("Esse não é um endereço. Ele é parecido com meu-pc.minha-rede.ts.net:8443, e quem dá é o Tailscale.");
    }
    let (far, file) = (name.is_some(), home::file().map(|f| f.with_file_name("painel.json")));
    let board = match Board::open(panel::PORT, name, Door::open(file)) {
        Ok(b) => b,
        Err(e) => return no(&format!("O painel não abriu: {e}")),
    };
    tell(&format!("O painel está aberto na porta {}. Por enquanto ele só mostra: nada muda no computador pelo celular.", board.port()));
    if !far {
        tell("Este convite abre neste computador. Para o celular, veja o LEIA-ME.txt.");
    }
    if !board.remembers() {
        tell("Não consegui ler ou guardar a lista de aparelhos: quem entrar agora precisa de outro convite na próxima vez.");
    }
    let invite = || match board.invite() {
        Ok((code, link)) => tell(&format!("\nConvite: {code}\n{link}\nVale por 15 minutos e três aparelhos. Enter cria outro, esquecer desliga todos os aparelhos, parar fecha.")),
        Err(e) => tell(&format!("Não consegui criar o convite: {e}")),
    };
    invite();
    for line in std::io::stdin().lines().map_while(Result::ok) {
        match line.trim().to_lowercase().as_str() {
            "parar" | "sair" | "stop" | "exit" | "quit" => return End { good: true, ..no("Painel fechado.") },
            "esquecer" | "forget" => match board.forget() {
                Ok(n) => tell(&format!("Aparelhos desligados: {n}. O convite de antes também não vale mais.")),
                Err(e) => tell(&format!("Eles estão desligados agora, mas não consegui gravar isso e eles voltam na próxima vez: {e}")),
            },
            "" => invite(),
            _ => tell("Não entendi. Enter cria outro convite, esquecer desliga todos os aparelhos, parar fecha."),
        }
    }
    // Nobody at the keyboard: it stays open until it is ended.
    loop {
        std::thread::park();
    }
}

/// The commands in English, by the names that the help in English gives.
fn turned(mut args: Vec<String>) -> Vec<String> {
    let names = [("do", "faz"), ("plan", "plano"), ("chat", "conversa"), ("talk", "conversa"), ("language", "idioma"), ("notify", "avisa"), ("draw", "desenha"), ("screen", "tela"), ("read", "le"), ("computer", "computador"), ("ai", "ia"), ("mail", "email"), ("home", "casa"), ("programs", "programas"), ("visit", "visita"), ("panel", "painel"), ("help", "ajuda")];
    if let Some(what) = args.first_mut() {
        if let Some((_, to)) = names.iter().find(|n| n.0 == what.as_str()) {
            (*to).clone_into(what);
        }
    }
    for w in args.iter_mut().skip(1).filter(|w| *w == "--plan-only") {
        "--so-plano".clone_into(w);
    }
    args
}

fn main() -> ExitCode {
    let args = turned(std::env::args().skip(1).collect());
    speaks(Book::here().is_some_and(|b| home::english(b.folder())));
    let end = match args.split_first() {
        Some((what, [])) if matches!(what.as_str(), "--help" | "-h" | "--ajuda" | "ajuda") => End { good: true, ..no(HELP) },
        Some((what, [])) if matches!(what.as_str(), "--version" | "--versao") => End { good: true, ..no(concat!("boxbox-linha ", env!("CARGO_PKG_VERSION"))) },
        Some((what, rest)) if what == "le" && !rest.is_empty() => reads(&rest.join(" ")),
        Some((what, rest)) if what == "desenha" && !rest.concat().trim().is_empty() => draws(rest),
        Some((what, [])) if what == "computador" => computer(),
        Some((what, rest)) if what == "conversa" => talks(&rest.join(" ")),
        Some((what, rest)) if what == "avisa" && rest.len() < 3 => watches(rest),
        Some((what, rest)) if what == "idioma" && rest.len() < 2 => tongue(rest.first().map(String::as_str)),
        Some((what, rest)) if what == "ia" && matches!(rest, [w] if w == "medir" || w == "measure") => measures(),
        Some((what, rest)) if what == "ia" => match ias::run(&rest.iter().map(String::as_str).collect::<Vec<_>>()) {
            Ok(says) => End { good: true, ..no(&says) },
            Err(why) => no(&why),
        },
        Some((what, rest)) if what == "casa" => match yard::run(&rest.iter().map(String::as_str).collect::<Vec<_>>()) {
            Ok(says) => End { good: true, ..no(&says) },
            Err(why) => no(&why),
        },
        Some((what, rest)) if what == "programas" => match plugs::run(&rest.iter().map(String::as_str).collect::<Vec<_>>()) {
            Ok(says) => End { good: true, ..no(&says) },
            Err(why) => no(&why),
        },
        Some((what, rest)) if what == "visita" => match Book::here() {
            None => no("Não achei a sua pasta neste computador, e é nela que essa escolha fica guardada."),
            Some(book) => within(&book.clone(), || match porter::run(&rest.iter().map(String::as_str).collect::<Vec<_>>(), &book) {
                Ok(says) => End { good: true, ..no(&says) },
                Err(why) => no(&why),
            }),
        },
        Some((what, rest)) if what == "email" => match mail::run(&rest.iter().map(String::as_str).collect::<Vec<_>>()) {
            Ok(says) => End { good: true, ..no(&says) },
            Err(why) => no(&why),
        },
        Some((what, rest)) if what == "painel" && rest.len() < 2 => board(rest.first().map(String::as_str)),
        Some((what, rest)) if what == "plano" && !rest.concat().trim().is_empty() => does(&Job { request: &rest.join(" "), ..Job::default() }, Way::Plan),
        Some((what, rest)) if what == "faz" => {
            let words: Vec<&str> = rest.iter().map(String::as_str).filter(|w| *w != "--so-plano").collect();
            let request = words.join(" ");
            if request.trim().is_empty() || request.starts_with("--") { no(HELP) } else { does(&Job { request: &request, ..Job::default() }, if words.len() < rest.len() { Way::Plan } else { Way::With(None) }) }
        }
        Some((what, rest)) if what == "tela" && rest.len() < 2 => match rest.first().map_or(Ok(5), |s| s.parse::<u64>()) {
            Ok(seconds) => screen(seconds.min(60)),
            Err(_) => no(HELP),
        },
        _ => no(HELP),
    };
    // What is of a file, of the screen or of the conversation is told as it is.
    let content = end.good && args.first().is_some_and(|w| matches!(w.as_str(), "le" | "tela" | "conversa" | "faz" | "plano"));
    let end = if content { end } else { End { says: crossed(&end.says), ..end } };
    if end.good {
        if !end.says.is_empty() {
            println!("{}", shown(&end.says));
        }
        ExitCode::SUCCESS
    } else {
        eprintln!("{}", shown(&end.says));
        ExitCode::FAILURE
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_sistema::machine::{Card, Fan};

    #[test]
    fn the_commands_are_also_in_english() {
        let l = |s: &str| turned(s.split(' ').map(str::to_owned).collect()).join(" ");
        assert_eq!([l("do --plan-only open the notepad"), l("read do.txt"), l("faz do")], ["faz --so-plano open the notepad", "le do.txt", "faz do"]);
    }

    #[test]
    fn what_nobody_told_is_never_a_zero() {
        let none = Reading { busy: None, mhz: None, celsius: None, fans: Vec::new(), cards: Vec::new(), battery: Battery::Unknown };
        let l = parts(&none);
        assert!(l.len() == 6 && l.iter().all(|x| x.ends_with(": não informado")), "{l:?}");
        let card = Card { name: "Inventada".to_owned(), busy: Some(0.0), rpm: Some(0), celsius: Some(41.6), ..Card::default() };
        let asleep = Card { name: "Placa de vídeo 1414:6".to_owned(), asleep: true, ..Card::default() };
        let fans = vec![Fan { name: "CPU".to_owned(), rpm: 0 }, Fan { name: "Caixa".to_owned(), rpm: 900 }];
        let l = parts(&Reading { busy: Some(0.256), fans, cards: vec![card, asleep], battery: Battery::Here { percent: Some(80), state: State::Plugged }, ..none });
        assert_eq!(l, [
            "Processador: 26% em uso",
            "Relógio do processador: não informado",
            "Temperatura do processador: não informado",
            "Placa de vídeo Inventada: 0% em uso, 42 °C, ventoinha a 0 rpm",
            "Placa de vídeo 1414:6: desligada pelo sistema para economizar",
            "Ventoinhas: CPU parada, Caixa a 900 rpm",
            "Bateria: 80%, na tomada",
        ]);
    }
}
