//! The line of AIs: each request goes to the first that can take it, the next one only enters in the situations that the person
//! left on, and the answer says who gave it and why. Relief and Thinker of src/Relief.cs and src/Models.cs, over the same file of
//! choices. Nobody here has a key or a network: whoever does is behind [`Wire`].
use crate::bill::{stamp, Bill, Rest, Usage};
use crate::haste;
use crate::json::Json;
use crate::makers::{self, GEMINI, OWN};
use crate::quota::{until, word, worth, Fail, Limit, Now, NEVER};
use crate::rx::{group, rx};

/// A service and one of its models. Without a model: of Gemini, the order that the program uses.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Place {
    pub maker: String,
    pub model: Option<String>,
}

impl Place {
    pub fn new(maker: &str, model: Option<&str>) -> Place {
        Place { maker: maker.to_owned(), model: model.filter(|m| !m.is_empty()).map(str::to_owned) }
    }

    /// "groq/modelo", as it is in the file.
    pub fn key(&self) -> String {
        format!("{}/{}", self.maker, self.model.as_deref().unwrap_or(""))
    }

    /// What the person calls it.
    pub fn name(&self) -> String {
        match &self.model {
            Some(m) => m.clone(),
            None if self.maker == GEMINI => "Gemini, automático".to_owned(),
            None => self.service().to_owned(),
        }
    }

    pub fn service(&self) -> &str {
        makers::get(&self.maker).map_or(self.maker.as_str(), |m| m.name)
    }
}

/// What the person allows to one place in a day, 0 for no ceiling. `eyes`: it may get pictures even when who comes first is on this
/// computer.
#[derive(Debug, Clone, Copy, Default, PartialEq)]
pub struct Bound {
    pub tokens: u64,
    pub cost: f64,
    pub eyes: bool,
}

/// In which situations the next of the line takes over. One that is off stops the request and says why.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Swap {
    off: Vec<&'static str>,
    /// Another model where the one of the person cannot see, and who goes first in each kind of request.
    kind: bool,
    /// Seconds before it is slow; 0 for the time that each request already has.
    pub wait: u64,
    /// When the one that stopped is asked again. See [`until`].
    pub back: u8,
    agent: Option<String>,
    image: Option<String>,
    talk: Option<String>,
}

impl Swap {
    fn read(j: Option<&Json>) -> Swap {
        let is_off = |name: &str| j.and_then(|j| j.flag(name)) == Some(false);
        let names = [("Minute", "minute"), ("Day", "day"), ("Down", "down"), ("Slow", "slow"), ("Cap", "cap"), ("Game", "game"), ("Full", "full")];
        let text = |name: &str| j.map(|j| j.text(name)).filter(|s| !s.is_empty());
        let count = |name: &str| j.and_then(|j| j.get(name)).and_then(Json::number).unwrap_or(0.0).max(0.0);
        Swap {
            off: names.into_iter().filter(|(n, _)| is_off(n)).map(|(_, why)| why).collect(),
            kind: !is_off("Kind"),
            wait: count("Wait").min(600.0) as u64,
            back: count("Back").min(3.0) as u8,
            agent: text("Agent"),
            image: text("Image"),
            talk: text("Talk"),
        }
    }

    /// Another one may take a kind of request.
    pub fn kind(&self) -> bool {
        self.kind
    }

    /// Who the person put to talk.
    pub fn talks(&self) -> Option<&String> {
        self.talk.as_ref().filter(|_| self.kind)
    }

    pub fn on(&self, why: &str) -> bool {
        let known = ["minute", "day", "slow", "cap", "game", "full"].contains(&why);
        !self.off.contains(&if known { why } else { "down" })
    }
}

/// What the person chose: the file ia.json.
#[derive(Debug, Clone, PartialEq)]
pub struct Choice {
    /// The first is who thinks. Never empty.
    pub seats: Vec<Place>,
    bounds: Vec<(String, Bound)>,
    pub rules: Swap,
    /// Where "other" answers.
    pub address: String,
    /// The one of this computer works also with a game open.
    pub in_game: bool,
    /// Who draws, once the person has said it. When it is the same that thinks, the whole line does.
    draws: Option<Place>,
}

fn whole(text: &str) -> Option<Json> {
    Json::read(text.trim_start_matches('\u{feff}')).filter(|j| matches!(j, Json::Map(_)))
}

fn map(j: Option<&Json>) -> Vec<(String, Json)> {
    match j {
        Some(Json::Map(l)) => l.clone(),
        _ => Vec::new(),
    }
}

impl Choice {
    /// None when it is not one: then nobody is chosen, and it is said.
    pub fn read(text: &str) -> Option<Choice> {
        let all = whole(text)?;
        let first = Some(all.text("Use")).filter(|u| makers::get(u).is_some()).unwrap_or_else(|| GEMINI.to_owned());
        let model = |maker: &str| all.get("Models").map(|m| m.text(maker)).filter(|m| !m.is_empty());
        let mut seats = vec![Place { model: model(&first), maker: first }];
        let next = all.get("Next").map(Json::list).unwrap_or_default();
        let mut later: Vec<Place> = next.iter().map(|p| Place::new(&p.text("Maker"), Some(&p.text("Model")))).collect();
        // Files from before the line had only this one.
        if later.is_empty() {
            later.push(Place::new(&all.text("Spare"), None));
        }
        for mut p in later.into_iter().filter(|p| makers::get(&p.maker).is_some()) {
            if p.model.is_none() && p.maker != GEMINI {
                p.model = model(&p.maker);
            }
            if !seats.contains(&p) && seats.len() < 12 {
                seats.push(p);
            }
        }
        let bound = |j: &Json| {
            let of = |name: &str| j.get(name).and_then(Json::number).unwrap_or(0.0).max(0.0);
            Bound { tokens: of("Tokens") as u64, cost: of("Cost"), eyes: j.flag("Eyes") == Some(true) }
        };
        let draws = Some(all.text("Draws")).filter(|d| makers::get(d).is_some());
        // It has the model that was chosen for its service, or the one it has in the line.
        let draws = draws.map(|d| Place { model: model(&d).or_else(|| seats.iter().find(|p| p.maker == d)?.model.clone()), maker: d });
        Some(Choice {
            draws,
            seats,
            bounds: map(all.get("Bounds")).into_iter().map(|(k, j)| (k, bound(&j))).collect(),
            rules: Swap::read(all.get("Rules")),
            address: all.text("Address"),
            in_game: all.flag("InGame") == Some(true),
        })
    }

    /// Who draws, when it is not the one that thinks: only who can work now. `Artist.Who` of src/Artist.cs.
    pub fn drawer(&self, able: &dyn Fn(&Place) -> bool) -> Option<&Place> {
        self.draws.as_ref().filter(|d| d.maker != self.seats[0].maker && able(d))
    }

    /// The one of this computer knows what things are made of and draws them badly. With the key of a big one it is worth asking, once.
    pub fn offers(&self, able: &dyn Fn(&Place) -> bool) -> bool {
        self.draws.is_none() && self.seats[0].maker == OWN && able(&Place::new(GEMINI, None))
    }

    /// The AI of this computer that was named outside of the file, alone.
    pub fn own() -> Choice {
        Choice { seats: vec![Place::new(OWN, None)], bounds: Vec::new(), rules: Swap::read(None), address: String::new(), in_game: false, draws: None }
    }

    /// The same, in the order of the conversation: who works on the screen does not go first here.
    pub fn talking(mut self, seats: Vec<Place>) -> Choice {
        self.rules.agent = None;
        Choice { seats, ..self }
    }

    /// Only this one, and nobody in its place: the person said yes to this one.
    pub fn only(self, place: Place) -> Choice {
        Choice { seats: vec![place], ..self }
    }

    pub fn bound(&self, key: &str) -> Bound {
        self.bounds.iter().find(|(k, _)| k == key).map(|(_, b)| *b).unwrap_or_default()
    }

    /// Does this one answer without anything leaving the computer?
    pub fn here(&self, maker: &str) -> bool {
        makers::get(maker).is_some_and(|m| m.local) || maker == "other" && loopback(&self.address)
    }

    /// Where it answers, always with a bar at the end. None when it may not go there.
    pub fn home(&self, maker: &str) -> Option<String> {
        let home = if maker == "other" { Some(self.address.trim()).filter(|a| allowed(a))? } else { makers::get(maker)?.home };
        (!home.is_empty()).then(|| format!("{}/", home.trim_end_matches('/')))
    }
}

/// "https" or not, and the machine, of an address with nothing odd in it.
fn machine(address: &str) -> Option<(bool, &str)> {
    let m = rx!(r"(?i)^(https?)://([a-z0-9.-]+|\[[0-9a-f:]+\])(?::[0-9]{1,5})?(?:/[a-z0-9._~/-]*)?\z").caps(address)?;
    Some((group(&m, 1).eq_ignore_ascii_case("https"), m.get(2)?.as_str().trim_matches(['[', ']'])))
}

fn loopback(address: &str) -> bool {
    let is = |h: &str| h.eq_ignore_ascii_case("localhost") || h.parse::<std::net::IpAddr>().is_ok_and(|ip| ip.is_loopback());
    machine(address.trim()).is_some_and(|(_, h)| is(h))
}

/// Without encryption only to this computer or to the network of the house: a key would travel in the open.
pub fn allowed(address: &str) -> bool {
    let house = |h: &str| h.parse::<std::net::Ipv4Addr>().is_ok_and(|ip| ip.is_private() || ip.is_link_local());
    machine(address).is_some_and(|(safe, h)| safe || loopback(address) || house(h))
}

/// Puts the line in this order in the file, and leaves everything else of it as it was.
pub fn line_up(file: &str, seats: &[Place]) -> Option<String> {
    let mut all = whole(file)?;
    let (first, next) = seats.split_first()?;
    let text = |s: Option<&str>| s.map_or(Json::Null, |s| Json::Text(s.to_owned()));
    let mut models = map(all.get("Models"));
    models.retain(|(n, _)| *n != first.maker);
    models.extend(first.model.as_ref().map(|m| (first.maker.clone(), Json::Text(m.clone()))));
    let one = |p: &Place| Json::Map(vec![("Maker".to_owned(), text(Some(&p.maker))), ("Model".to_owned(), text(p.model.as_deref()))]);
    all.put("Use", text(Some(&first.maker)));
    all.put("Models", Json::Map(models));
    all.put("Next", Json::List(next.iter().map(one).collect()));
    all.put("Spare", text(next.first().map(|p| p.maker.as_str())));
    Some(all.write())
}

/// Who draws from here on. None: the same that thinks.
pub fn draw_with(file: &str, place: Option<&Place>) -> Option<String> {
    let mut all = whole(file)?;
    let first = Choice::read(file)?.seats.swap_remove(0);
    let place = place.unwrap_or(&first);
    if let Some(m) = place.model.as_ref().filter(|_| place.maker != first.maker) {
        let mut models = Json::Map(map(all.get("Models")));
        models.put(&place.maker, Json::Text(m.clone()));
        all.put("Models", models);
    }
    all.put("Draws", Json::Text(place.maker.clone()));
    Some(all.write())
}

/// Changes what the person allows to one place. What it already had stays.
pub fn allow(file: &str, key: &str, change: &dyn Fn(&mut Bound)) -> Option<String> {
    let (mut all, mut b) = (whole(file)?, Choice::read(file)?.bound(key));
    change(&mut b);
    let mut bounds = Json::Map(map(all.get("Bounds")));
    bounds.put(key, Json::Map(vec![("Tokens".to_owned(), Json::Number(b.tokens as f64)), ("Cost".to_owned(), Json::Number(b.cost)), ("Eyes".to_owned(), Json::Bool(b.eyes))]));
    all.put("Bounds", bounds);
    Some(all.write())
}

// ---- asking

/// One request, the same for whoever takes it.
#[derive(Debug, Clone, Copy)]
pub struct Ask<'a> {
    pub system: &'a str,
    pub user: &'a str,
    pub shape: Option<&'a str>,
    pub picture: Option<&'a [u8]>,
    pub most: usize,
    /// It searches the internet before it answers. Only Gemini knows how.
    pub web: bool,
}

#[derive(Debug, Clone, Default, PartialEq)]
pub struct Got {
    pub text: String,
    pub usage: Usage,
    pub told: Vec<Limit>,
    /// The one that really answered, when the service chose, and why it was not the first of its order.
    pub model: Option<String>,
    pub slip: Option<String>,
    pub ms: u64,
    /// The pages that the search says it used: what each one is called and where it is.
    pub pages: Vec<(String, String)>,
}

/// Who really asks, and what it knows of this computer.
pub trait Wire {
    /// `wait` is how many milliseconds the person waits for this one, 0 for its own time.
    fn ask(&self, place: &Place, q: &Ask, wait: u64) -> Result<Got, Fail>;
    /// It has a key, a model and an address.
    fn able(&self, place: &Place) -> bool;
    fn sees(&self, place: &Place) -> bool;
    fn playing(&self) -> bool;
    fn stopped(&self) -> bool;
    fn now(&self) -> Now;
    fn rest(&self, ms: u64);
}

/// The running tab. When it cannot be written the change is kept for as long as the program is open.
pub trait Ledger {
    fn now(&self) -> Bill;
    fn edit(&self, change: &mut dyn FnMut(&mut Bill));
}

/// Who gave an answer, and why it was not the first of the line.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Said {
    pub who: String,
    pub why: Option<String>,
    pub stood: bool,
    pub place: Place,
    /// Tokens each second. 0 when nobody said.
    pub speed: u32,
}

#[derive(Clone, Copy)]
pub struct Relief<'a> {
    pub choice: &'a Choice,
    pub wire: &'a dyn Wire,
    pub ledger: &'a dyn Ledger,
}

/// "15:07", or the day too when it is not today.
pub fn hour(until: i64, now: i64) -> String {
    if until >= NEVER {
        return "você chamar de volta".to_owned();
    }
    let (day, t) = (stamp(until), stamp(now));
    let time = format!("{}{}", day[11..12].trim_start_matches('0'), &day[12..16]);
    if day[..10] == t[..10] { time } else { format!("{}/{}, {time}", &day[8..10], &day[5..7]) }
}

fn local(maker: &str) -> bool {
    makers::get(maker).is_some_and(|m| m.local)
}

impl Relief<'_> {
    /// The first of the person always stays, even without a key, for the reason to be told. The others only when they are ready.
    fn line(&self, pictures: bool) -> Vec<&Place> {
        let c = self.choice;
        let mut l: Vec<&Place> = c.seats.iter().enumerate().filter(|(i, p)| *i == 0 || self.wire.able(p)).map(|(_, p)| p).collect();
        let want = c.rules.image.as_ref().filter(|_| pictures).or(c.rules.agent.as_ref()).filter(|_| c.rules.kind);
        if let Some(at) = want.and_then(|w| l.iter().position(|p| p.key() == *w)) {
            let first = l.remove(at);
            l.insert(0, first);
        }
        l
    }

    /// The ceiling the person put, or the game that is open. None: it may be asked.
    fn barred(&self, p: &Place, bill: &Bill) -> Option<Fail> {
        if p.maker == OWN && !self.choice.in_game && self.wire.playing() {
            return Some(Fail::new(-7));
        }
        let (b, now) = (self.choice.bound(&p.key()), self.wire.now().here);
        let u = bill.day(&p.maker, p.model.as_deref(), now);
        if b.tokens > 0 && u.read + u.wrote >= b.tokens || b.cost > 0.0 && u.cost >= b.cost {
            return Some(Fail::new(-11));
        }
        (!local(&p.maker) && bill.most > 0 && bill.out(local, now) >= bill.most).then(|| Fail::new(-6))
    }

    /// Who would take a request now, without asking anybody.
    pub fn front(&self, pictures: bool) -> &Place {
        let (l, bill, now) = (self.line(pictures), self.ledger.now(), self.wire.now().here);
        let rules = &self.choice.rules;
        let free = |p: &&Place| {
            let rests = bill.resting(&p.key(), now).is_some_and(|r| rules.on(&r.why));
            !rests && !self.barred(p, &bill).is_some_and(|e| rules.on(e.why()))
        };
        l.iter().copied().find(free).or(l.first().copied()).unwrap_or(&self.choice.seats[0])
    }

    /// May this one get a picture that was taken for the first of the line?
    fn may(&self, p: &Place) -> bool {
        !self.choice.here(&self.choice.seats[0].maker) || self.choice.here(&p.maker) || self.choice.bound(&p.key()).eyes
    }

    /// Is there anybody in the line that may get a picture and understands it?
    pub fn sight(&self) -> bool {
        let c = self.choice;
        self.wire.sees(&c.seats[0]) || c.rules.kind && c.seats[1..].iter().any(|p| self.wire.able(p) && self.wire.sees(p) && self.may(p))
    }

    /// Could a picture leave this computer?
    pub fn away(&self) -> bool {
        self.choice.seats.iter().enumerate().any(|(i, p)| !self.choice.here(&p.maker) && (i == 0 || self.wire.able(p)) && self.may(p))
    }

    pub fn go(&self, q: &Ask) -> Result<(Got, Said), Fail> {
        let s = &self.choice.rules;
        let line = self.line(q.picture.is_some());
        let mut waited = false;
        loop {
            let (mut first, mut front, mut soon) = (None::<Fail>, None::<String>, 0);
            let (now, bill) = (self.wire.now().here, self.ledger.now());
            // Whoever rests is only asked again when nobody else could answer.
            let (mut go, mut late) = (Vec::new(), Vec::new());
            for (i, p) in line.iter().enumerate() {
                match bill.resting(&p.key(), now).filter(|r| line.len() > 1 && s.on(&r.why)) {
                    None => go.push(*p),
                    Some(r) => {
                        late.push(*p);
                        if i == 0 {
                            front = Some(format!("{}, descansa até {}", word(&r.why), hour(r.until, now)));
                        }
                    }
                }
            }
            go.append(&mut late);
            for (i, p) in go.iter().enumerate() {
                // The time of the person is over, and this is not the fault of the next one.
                if haste::left().is_err() {
                    return Err(first.unwrap_or(Fail::new(-3)));
                }
                let (more, chief, mut give) = (i + 1 < go.len(), *p == line[0], *q);
                if line.len() > 1 {
                    // A picture of the screen taken for the AI of this computer stays here: the spare one only gets the words.
                    give.picture = q.picture.filter(|_| self.may(p));
                    if give.picture.is_some() && s.kind && more && !self.wire.sees(p) {
                        if chief {
                            front = Some(word("sight").to_owned());
                        }
                        continue;
                    }
                }
                let e = match self.barred(p, &self.ledger.now()) {
                    Some(e) => e,
                    None => match self.wire.ask(p, &give, if s.on("slow") && more { s.wait * 1000 } else { 0 }) {
                        Ok(got) => return Ok(self.took(p, line[0], front, got)),
                        Err(e) => {
                            self.failed(p, &e);
                            e
                        }
                    },
                };
                if e.code == -9 || self.wire.stopped() {
                    return Err(Fail::new(-9));
                }
                self.rests(p, &e, if line.len() > 1 { s.back } else { 0 });
                if e.pause > 0 && (e.code == 429 || e.code >= 500) && (soon == 0 || e.pause < soon) {
                    soon = e.pause;
                }
                if chief {
                    front = Some(word(e.why()).to_owned());
                }
                let e = Fail { who: Some(p.maker.clone()), ..e };
                if !s.on(e.why()) {
                    return Err(e);
                }
                first.get_or_insert(e);
            }
            let Some(first) = first else { return Err(Fail::new(-12)) };
            // The limit by the minute goes away by itself.
            if waited || !worth(soon, 99) {
                return Err(first);
            }
            waited = true;
            for _ in 0..soon * 10 {
                if self.wire.stopped() {
                    return Err(Fail::new(-9));
                }
                self.wire.rest(100);
            }
        }
    }

    fn failed(&self, p: &Place, e: &Fail) {
        // What never got there is not a failure of the service.
        if !matches!(e.code, 0 | -1 | -4 | -5 | -7 | -9) {
            let now = self.wire.now().here;
            self.ledger.edit(&mut |b| b.fail(&p.maker, e.which.as_deref().or(p.model.as_deref()), e.code, &e.told, now));
        }
    }

    fn rests(&self, p: &Place, e: &Fail, back: u8) {
        let (key, now) = (p.key(), self.wire.now().here);
        let times = self.ledger.now().rests.iter().find(|r| r.key == key).map_or(0, |r| r.times) + 1;
        if let Some(until) = until(e, times, back, now) {
            self.ledger.edit(&mut |b| {
                b.rests.retain(|r| r.key != key);
                b.rests.push(Rest { key: key.clone(), until, why: e.why().to_owned(), times });
            });
        }
    }

    fn took(&self, p: &Place, front: &Place, why: Option<String>, got: Got) -> (Got, Said) {
        let (key, now) = (p.key(), self.wire.now().here);
        let model = got.model.clone().or_else(|| p.model.clone());
        self.ledger.edit(&mut |b| {
            b.rests.retain(|r| r.key != key);
            b.add(&p.maker, model.as_deref(), &got.usage, got.ms, &got.told, now);
        });
        let (name, stood) = (got.model.clone().unwrap_or_else(|| p.name()), p != front);
        let why = if stood {
            Some(format!("No lugar de {}: {}", front.name(), why.unwrap_or_else(|| word("down").to_owned())))
        } else if *p != self.choice.seats[0] {
            Some("Você pôs ela para este tipo de pedido".to_owned())
        } else {
            got.slip.clone()
        };
        let who = if name == p.service() { name } else { format!("{name}, {}", p.service()) };
        let speed = got.usage.wrote.filter(|_| got.ms > 0).map_or(0, |n| u32::try_from(n * 1000 / got.ms).unwrap_or(0));
        (got, Said { who, why, stood, place: p.clone(), speed })
    }
}

/// What to tell the person when nobody could answer: of who failed first, or of `first`, the first of the line. Never the words of
/// the service, that can have the key in them.
pub fn says(e: &Fail, first: &Place) -> String {
    let place = &e.who.as_deref().map_or_else(|| first.clone(), |maker| Place::new(maker, None));
    let n = match place.maker.as_str() {
        OWN => "A IA deste computador".to_owned(),
        "other" => "A IA que você configurou".to_owned(),
        _ => format!("O serviço {}", place.service()),
    };
    match e.code {
        -9 => "Parei.".to_owned(),
        -1 => format!("Falta a chave de {}. Para pôr: boxbox-linha ia chave {}", place.service(), place.maker),
        -4 => "O endereço da IA não está certo. Sem criptografia, só vale neste computador ou na rede da casa.".to_owned(),
        -5 => format!("Falta escolher o modelo de {}.", place.service()),
        -6 => "Cheguei ao limite de consultas à IA que você pôs para hoje.".to_owned(),
        -7 => "A IA deste computador espera o jogo fechar, para não tirar desempenho dele.".to_owned(),
        -12 => "Nenhuma IA da sua fila pode receber esta imagem.".to_owned(),
        0 if local(&place.maker) => format!("{n} não respondeu. Veja se ela está aberta."),
        0 => "Não consegui acessar a internet agora.".to_owned(),
        _ => format!("{n} não atendeu: {}.", word(e.why())),
    }
}
