//! What was seen while the person showed how something is done, turned into the same steps the agent already repeats. So a lesson follows
//! the same rules as everything else: what the agent may not do, it does not do because it was taught. `Lesson` of src/Lesson.cs.
use crate::agent::{good, no, End, Pace, Person, Stop};
use crate::apps::folder;
use crate::hands::Screen;
use crate::routine::{self, Routine};
use crate::rx::{group, rx};
use crate::steps::Line;
use crate::talk::list;
use boxbox_guarda::guard::{browser, judge, Question, Sight, Spot, Verdict};
use boxbox_guarda::text::{plain, short, units};

/// The steps so far, and what was left out.
#[derive(Debug, Clone, Default)]
pub struct Lesson {
    steps: Vec<Line>,
    skipped: Vec<String>,
    app: String,
    place: String,
    url: Option<String>,
}

fn step(verb: &str, target: &str, text: Option<&str>) -> Line {
    Line { verb: verb.to_owned(), target: target.to_owned(), text: text.map(str::to_owned), ..Line::default() }
}

fn named(name: &str) -> String {
    short(name, 120).trim_end_matches('…').to_owned()
}

impl Lesson {
    fn last(&self, verb: &str, target: &str) -> bool {
        self.steps.last().is_some_and(|l| l.verb == verb && l.target == target)
    }

    /// The last step only went somewhere, and nothing was done there.
    fn passing(&self) -> bool {
        self.steps.last().is_some_and(|l| matches!(l.verb.as_str(), "abrir" | "janela") && !l.target.contains('/'))
    }

    /// `name`: how the menu of the system calls the program, None when it is not there. Coming back to a window that is already the last one
    /// adds nothing.
    pub fn window(&mut self, app: &str, title: &str, name: Option<&str>) {
        let at = format!("{app}|{}", name.unwrap_or(title));
        if at == self.place {
            return;
        }
        (self.app, self.place, self.url) = (app.to_owned(), at, None);
        let of = if app == "explorer" { folder(title).map(|_| title) } else { None };
        let s = match of.or(name) {
            Some(to) => step("abrir", to, None),
            None => step("janela", short(title, 60).trim_end_matches('…'), None),
        };
        if self.passing() {
            self.steps.pop();
        }
        self.steps.push(s);
    }

    /// The page the browser is on: where it was when the lesson got there, and where the address bar took it.
    pub fn address(&mut self, url: &str, typed: bool) {
        let Some(url) = clean(url).filter(|u| self.url.as_ref() != Some(u)) else { return };
        let first = self.url.is_none();
        self.url = Some(url.clone());
        if !first && !typed {
            return;
        }
        if first && self.passing() && self.steps.last().is_some_and(|l| l.verb == "abrir") {
            self.steps.pop();
        }
        self.steps.push(step("abrir", &url, None));
    }

    /// `at`: in thousandths of the window, for what has no name.
    pub fn click(&mut self, name: &str, right: bool, twice: bool, at: (i32, i32)) {
        let name = named(name);
        if twice && (self.last("clicar", &name) || name.is_empty() && self.steps.last().is_some_and(|l| l.verb == "ponto")) {
            self.steps.pop();
        }
        if name.is_empty() {
            self.steps.push(step("ponto", &format!("{} {}", at.0, at.1), Some(&self.app.clone())));
        } else {
            self.steps.push(step(if right { "direito" } else if twice { "duplo" } else { "clicar" }, &name, None));
        }
    }

    /// The text that a field had when it was left. Which keys were pressed is never known here.
    pub fn field(&mut self, name: &str, text: &str) {
        let name = named(name);
        if self.last("clicar", &name) {
            self.steps.pop();
        }
        if self.last("escrever", &name) {
            self.steps.pop();
        }
        let at = Spot { kind: "campo".to_owned(), name: name.clone(), ..Spot::default() };
        let s = step("escrever", &name, Some(text));
        let (what, nowhere) = (crate::agent::step(&s), Sight::default());
        if judge(&Question { step: &what, at: Some(&at), window: Some(&nowhere), request: "", last_box: "", never: &[], buys: false }).verdict == Verdict::No {
            return self.skip("senha, documento ou cartão, que são só seus");
        }
        if units(text) > 1500 {
            return self.skip("um texto longo demais");
        }
        self.steps.push(s);
    }

    pub fn key(&mut self, key: &str) {
        if key != "esc" || !self.last("tecla", "esc") {
            self.steps.push(step("tecla", key, None));
        }
    }

    /// What was not looked at, told at the end so that nobody thinks it was learned.
    pub fn skip(&mut self, what: &str) {
        if !self.skipped.iter().any(|s| s == what) {
            self.skipped.push(what.to_owned());
        }
    }

    /// Without the last window, where nothing was done.
    pub fn steps(&self) -> Vec<String> {
        let mut n = self.steps.len();
        while n > 1 && matches!(self.steps[n - 1].verb.as_str(), "abrir" | "janela") && (self.steps[n - 1].verb == "janela" || !self.steps[n - 1].target.contains('/')) {
            n -= 1;
        }
        self.steps[..n].iter().map(Line::to_string).collect()
    }

    pub fn skipped(&self) -> Option<String> {
        (!self.skipped.is_empty()).then(|| list(&self.skipped))
    }
}

/// Without what the sites hang on the address to follow people around.
pub fn clean(url: &str) -> Option<String> {
    if url.is_empty() || url.contains(' ') {
        return None;
    }
    let url = if rx!("(?i)^https?://").hit(url) {
        url.to_owned()
    } else if url.contains(':') && !rx!(r"^[\w.-]+:\d").hit(url) {
        return None;
    } else {
        format!("https://{url}")
    };
    let url = url.split('#').next().unwrap_or("");
    let (path, query) = url.split_once('?').unwrap_or((url, ""));
    let (kind, rest) = path.split_once("://")?;
    let (host, way) = rest.split_once('/').map_or((rest, String::new()), |(h, w)| (h, format!("/{w}")));
    let host = host.rsplit('@').next().unwrap_or("").to_lowercase();
    let bare = host.split(':').next().unwrap_or("");
    if bare.is_empty() || !bare.contains('.') && bare != "localhost" {
        return None;
    }
    let follows = rx!("(?i)^(?:utm_.*|gclid|fbclid|ved|ei|sca_.*|gs_.*|sclient|oq|aqs|sourceid|source|ie|uact|sxsrf|rlz|biw|bih|dpr|iflsig|cvid|form|pc|qs|sk|sp|ghc|lq|pq|sc|token|session.*|sid|auth|key|code|state)$");
    let keep: Vec<&str> = query.split('&').filter(|p| p.split('=').next().is_some_and(|k| !k.is_empty() && !follows.hit(k))).collect();
    let way = if way.is_empty() { "/".to_owned() } else { way };
    Some(format!("{}://{host}{way}{}{}", kind.to_lowercase(), if keep.is_empty() { "" } else { "?" }, keep.join("&")))
}

/// "aprende a fechar o caixa", "vou te ensinar", "olha como eu faço": how it will be asked for, "" when it was not said. None: it is not
/// about teaching.
pub fn wanted(what: &str) -> Option<String> {
    let s = what.trim().trim_end_matches(['.', '!']);
    let p = plain(s);
    let m = rx!(r"^(?:(?:box ?box)[, ]+)?(?:aprend[ae] (?:comigo|vendo|me vendo|olhando)|(?:eu )?(?:vou|quero|posso) te (?:ensinar|mostrar)|deixa eu te (?:ensinar|mostrar)|(?:olha|ve|veja|observa) (?:como )?(?:eu )?(?:faco|fazendo)|grava (?:o que eu faco|meus passos)|aprende|aprenda)(?=$|[\s:,])[:,]?\s*(?:(?:uma|um|a|como(?: se)?(?: eu)?)(?=$|\s)\s*)?(.*)$").caps(&p)?;
    let rest = group(&m, 1);
    if rest.is_empty() || rx!("^(?:coisa|tarefa|isso|algo|fazer (?:uma coisa|isso)|passo a passo)(?: nova)?$").hit(rest) {
        return rx!("aprend[ae] (?:comigo|vendo|me vendo|olhando)|te (?:ensinar|mostrar)|faco|fazendo|grava|coisa|tarefa").hit(&p).then(String::new);
    }
    let (all, own) = (s.chars().count(), rest.chars().count());
    let name: String = if p.chars().count() == all { s.chars().skip(all - own).collect() } else { rest.to_owned() };
    (units(&name) <= 120).then_some(name)
}

/// Whether the person already showed how to do this, also with another word in the middle.
pub fn knows(ways: &[Routine], what: &str) -> bool {
    let taught: Vec<Routine> = ways.iter().filter(|r| r.taught).cloned().collect();
    routine::find(&taught, what).is_some() || routine::fit(&taught, what).is_some()
}

/// Kept as a way of the person. Teaching it again takes the place of the first.
pub fn keep(ways: &mut Vec<Routine>, name: &str, steps: Vec<String>, time: String) {
    ways.retain(|r| routine::key(&r.request) != routine::key(name));
    ways.push(Routine { request: name.to_owned(), steps, time, taught: true, ..Routine::default() });
}

/// How the mouse is now.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
pub struct Press {
    pub at: (i32, i32),
    pub left: bool,
    pub right: bool,
}

const BEAT: u64 = 20;
/// How often it looks again when nothing is clicked.
const LOOK: u64 = 900;

/// Watches the person do something, only between "aprende" and "terminei". It sees what was clicked and the text a field ended up with, by
/// the same description that screen readers use. The keyboard is not listened to.
struct Pupil {
    lesson: Lesson,
    seen: Sight,
    /// The field that is in use, and what it had when it was reached.
    field: Option<(Spot, String)>,
    /// Why the window in front is not looked at. It is only told when the lesson goes on after it: the last one is the terminal.
    blind: Option<String>,
}

impl Pupil {
    /// The field was left: what it has now is the step.
    fn leave(&mut self) {
        let Some((at, had)) = self.field.take() else { return };
        if at.value == had {
            return;
        }
        if at.name.trim().is_empty() { self.lesson.skip("um campo sem nome") } else { self.lesson.field(&at.name, &at.value) }
    }

    fn saw(&mut self, now: Sight, apps: &[String]) {
        if let Some(why) = &now.shut {
            // What was being written there is not kept either.
            self.field = None;
            if !self.lesson.steps.is_empty() {
                self.blind = Some(lower(why));
            }
            self.seen = now;
            return;
        }
        if let Some(why) = self.blind.take() {
            self.lesson.skip(&why);
        }
        let another = now.window != self.seen.window || now.app != self.seen.app || self.seen.shut.is_some();
        if another {
            self.leave();
            let bare = now.app.trim_end_matches(".exe").to_lowercase();
            let name = apps.iter().find(|a| plain(a).replace(' ', "") == bare || plain(&now.title).ends_with(&format!(" - {}", plain(a))));
            self.lesson.window(&bare, &now.title, name.map(String::as_str));
        }
        if browser(&now.app) && !now.address.is_empty() && (another || now.address != self.seen.address) {
            // Between clicks the page also changes by itself: only the first one of the window is a step.
            self.lesson.address(&now.address, false);
        }
        let focus = now.focus.clone().filter(|f| f.kind == "campo" && (now.address.is_empty() || f.value != now.address));
        match focus {
            Some(f) if f.secret => {
                self.leave();
                self.lesson.skip("a senha, que é só sua");
            }
            Some(f) => match &mut self.field {
                Some((at, _)) if at.name == f.name && !another => *at = f,
                _ => {
                    self.leave();
                    let had = f.value.clone();
                    self.field = Some((f, had));
                }
            },
            None => self.leave(),
        }
        self.seen = now;
    }

    fn clicked(&mut self, at: (i32, i32), right: bool, twice: bool) {
        let w = &self.seen;
        if w.shut.is_some() {
            return;
        }
        let holds = |x: &&Spot| x.kind != "texto" && !x.off && x.place.w > 0 && at.0 >= x.place.x && at.1 >= x.place.y && at.0 < x.place.x + x.place.w && at.1 < x.place.y + x.place.h;
        // The smallest one that is there is what was meant.
        let spot = w.spots.iter().filter(holds).min_by_key(|x| i64::from(x.place.w) * i64::from(x.place.h)).cloned();
        if spot.as_ref().is_some_and(|s| s.secret || s.kind == "campo" && s.value == w.address && !w.address.is_empty()) {
            return;
        }
        let p = w.place;
        let inside = p.w > 0 && p.h > 0 && at.0 >= p.x && at.1 >= p.y && at.0 < p.x + p.w && at.1 < p.y + p.h;
        if spot.is_none() && !inside {
            return;
        }
        let part = |n: i32, from: i32, size: i32| if size < 1 { 0 } else { (i64::from(n - from) * 1000 / i64::from(size)).clamp(0, 1000) as i32 };
        let where_ = (part(at.0, p.x, p.w), part(at.1, p.y, p.h));
        self.lesson.click(spot.as_ref().map_or("", |s| s.name.as_str()), right, twice, where_);
    }
}

fn lower(s: &str) -> String {
    crate::talk::lower(s.trim_end_matches('.'))
}

/// The talk with who is showing.
pub struct Class<'a> {
    pub screen: &'a mut dyn Screen,
    pub person: &'a mut dyn Person,
    pub pace: &'a mut dyn Pace,
    pub stop: &'a Stop,
    /// The names of the installed programs.
    pub apps: &'a [String],
    pub time: String,
}

const DEAF: &str = "Aprender vendo ainda não funciona neste sistema: ele não me deixa saber onde você clica. Peça a tarefa uma vez, e se eu acertar o caminho fica guardado.";
const NOTHING: &str = "Tudo bem, não guardei nada.";

impl Class<'_> {
    /// Watches until the person says it is over, and keeps the way in `ways` when there is something to keep.
    pub fn learn(&mut self, name: &str, ways: &mut Vec<Routine>) -> End {
        if self.screen.pointer().is_none() {
            return no(DEAF);
        }
        self.person.shows("Estou vendo. Faça do seu jeito, e depois escreva aqui: terminei. Para desistir, escreva parar");
        let mut p = Pupil { lesson: Lesson::default(), seen: Sight::default(), field: None, blind: None };
        let (mut was, mut looked, mut last, mut told) = (Press::default(), None::<u64>, None::<(u64, (i32, i32))>, 0);
        // The terminal it was asked in is in front, and is not part of it: it begins when another window comes.
        loop {
            if self.stop.pressed() {
                return no(NOTHING);
            }
            if let Some(line) = self.person.typed() {
                let l = plain(&line);
                let l = l.trim().trim_end_matches(['.', '!']);
                if matches!(l, "terminei" | "pronto" | "acabei" | "fim" | "done") {
                    break;
                }
                if matches!(l, "cancela" | "cancelar" | "desisto" | "cancel") {
                    return no(NOTHING);
                }
            }
            let now = self.pace.now();
            let press = self.screen.pointer().unwrap_or_default();
            if press.left && !was.left || press.right && !was.right {
                let twice = press.left && last.is_some_and(|(at, p)| now - at < 420 && (p.0 - press.at.0).abs() + (p.1 - press.at.1).abs() < 8);
                p.leave();
                p.clicked(press.at, press.right && !press.left, twice);
                last = Some((now, press.at));
            }
            if was.left && !press.left {
                if last.is_some_and(|(_, p)| (p.0 - press.at.0).abs() + (p.1 - press.at.1).abs() > 24) {
                    p.lesson.skip("arrastar, que eu ainda não sei repetir");
                }
                // What it caused takes a moment to be there.
                looked = Some(now.saturating_sub(LOOK - 250));
            }
            was = press;
            if !press.left && !press.right && looked.is_none_or(|at| now - at >= LOOK) {
                match self.screen.look() {
                    Ok(l) => p.saw(l.sight, self.apps),
                    Err(_) => p.lesson.skip("uma janela que não consegui ler"),
                }
                looked = Some(self.pace.now());
            }
            let n = p.lesson.steps.len();
            if n > told {
                told = n;
                self.person.because(&format!("Anotado: {}", p.lesson.steps[n - 1]));
            }
            told = told.min(n);
            self.pace.rest(BEAT);
        }
        // The terminal came to the front to be told that it is over: what was being written before is still a step.
        p.leave();
        let steps = p.lesson.steps();
        if steps.is_empty() {
            return no("Não vi nenhum passo que eu saiba repetir.");
        }
        let many = if steps.len() == 1 { "1 passo".to_owned() } else { format!("{} passos", steps.len()) };
        let name = if name.is_empty() { self.person.answers(&format!("Vi {many}. Como você vai pedir isso?")).unwrap_or_default().trim().to_owned() } else { name.to_owned() };
        if name.is_empty() {
            return no("Sem um nome, não guardei.");
        }
        keep(ways, &name, steps, self.time.clone());
        let left = p.lesson.skipped().map_or(String::new(), |s| format!(" Ficou de fora: {s}."));
        good(format!("Aprendi em {many}. Peça “{name}” e eu faço igual.{left} O teclado eu não escuto: atalho e Enter precisam ser contados no pedido."))
    }
}
