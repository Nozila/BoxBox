//! The sound, the brightness, the wireless parts and the music that is playing, by a sentence: `Switches.Answer` of src/Switches.cs and
//! the short commands of `Songs` of src/Music.cs. What was asked for is understood here; the system is moved by a [`Panel`], and what is
//! told is what it says afterwards.
use crate::diary::Diary;
use crate::lang::t;
use crate::recall::stems;
use crate::rx::{group, rx, Rx};
use crate::talk::{is_in, read, Word};
use crate::tr;
use boxbox_guarda::text::{plain, units, words};

/// This system has no way of doing it.
pub const NOWAY: i64 = -2;

/// What is turned and read. The tests put a pretend one here.
pub trait Panel {
    /// "volume", "light", "mute", "wifi" and "bluetooth": 1 when it was done. With a "?" after, how it is now: from 0 to 100, or 0 and 1;
    /// -1 when there is none and [`NOWAY`] when this system does not let it be known.
    fn turn(&self, what: &str, to: i64) -> i64;
    /// The players that are open. None when the system does not answer.
    fn tracks(&self) -> Option<Vec<Track>>;
    fn press(&self, on: &Track, act: Act) -> bool;
    /// A moment, for the player to change.
    fn nap(&self);
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Act {
    Now,
    Pause,
    Play,
    Next,
    Back,
}

/// A player as the system sees it now.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Track {
    pub id: String,
    pub player: String,
    pub title: String,
    pub who: String,
    pub on: bool,
}

impl Track {
    fn say(&self) -> String {
        if self.who.is_empty() { format!("“{}”", self.title) } else { tr!("“{}”, de {}", self.title, self.who) }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Song {
    pub act: Act,
    /// The player that was named.
    pub player: Option<&'static str>,
}

/// A percentage that was said, or -1.
fn amount(all: &str) -> i64 {
    let n = rx!(r" (\d{1,3})(?: por cento| ?%)? ").caps(all).and_then(|m| group(&m, 1).parse::<i64>().ok()).filter(|n| *n <= 100);
    n.unwrap_or_else(|| {
        if rx!(" (?:no|ao) (?:maximo|talo) ").hit(all) {
            100
        } else if rx!(" (?:no|ao) minimo ").hit(all) {
            5
        } else if rx!(" (?:na|pela) metade ").hit(all) {
            50
        } else {
            -1
        }
    })
}

fn refused(what: &str, windows: bool) -> String {
    match (what, windows) {
        ("", true) => t("O Windows não deixou mudar isso."),
        ("", false) => t("O sistema não deixou mudar isso."),
        (what, true) => tr!("O Windows não deixou mudar o {}.", what),
        (what, false) => tr!("O sistema não deixou mudar o {}.", what),
    }
}

/// "Volume em 30", "aumenta o brilho", "desliga o bluetooth". None when it is about something else.
pub fn answer(what: &str, panel: &dyn Panel, windows: bool) -> Option<String> {
    let all = format!(" {} ", words(what).join(" "));
    if units(&all) > 70 || rx!(" (?:quando|se|depois|todo|toda|cada|amanha|daqui|lembra|lembre|lembrar|lembrete|avisa|avise|anota|agenda|marca|spotify|deezer|tidal|vlc|itunes|player|youtube|video|musica|discord|steam|jogo|teclado|luz|luzes|traffic|trading|vendas|compras) ").hit(&all) {
        return None;
    }
    let off = rx!("^ (?:pode )?(?:desliga|desligue|desligar|desativa|desative|desativar) ").hit(&all);
    let on = rx!("^ (?:pode )?(?:liga|ligue|ligar|ativa|ative|ativar) ").hit(&all);
    for (id, said, name) in [("wifi", rx!(" (?:wifi|wi-fi|wi fi) "), "Wi-Fi"), ("bluetooth", rx!(" bluetooth "), "Bluetooth")] {
        if !(on || off) || !said.hit(&all) {
            continue;
        }
        return Some(match panel.turn(&format!("{id}?"), 0) {
            NOWAY => tr!("Neste sistema eu não consigo mudar o {}.", name),
            ..0 => tr!("Não encontrei {} neste computador.", name),
            now if now == i64::from(on) => if on { tr!("{} já está ligado.", name) } else { tr!("{} já está desligado.", name) },
            _ if panel.turn(id, i64::from(on)) != 1 => refused(name, windows),
            _ => if on { tr!("{} ligado.", name) } else { tr!("{} desligado.", name) },
        });
    }
    let more = rx!(" (?:aumenta|aumente|aumentar|sobe|suba|subir|mais) ").hit(&all);
    let less = rx!(" (?:diminui|diminua|diminuir|abaixa|abaixe|abaixar|baixa|baixe|baixar|reduz|reduza|menos) ").hit(&all);
    let to = amount(&all);
    for (id, said) in [("volume", rx!(" (?:volume|som) ")), ("light", rx!(" brilho (?!do teclado)"))] {
        if !said.hit(&all) {
            continue;
        }
        let sound = id == "volume";
        let none = |found: i64| match (sound, found) {
            (true, NOWAY) => t("Neste sistema eu não consigo mudar o volume."),
            (false, NOWAY) => t("Neste sistema eu não consigo mudar o brilho."),
            (true, _) => t("Não encontrei uma saída de som."),
            (false, _) if windows => t("Esta tela não deixa o Windows mudar o brilho."),
            _ => t("Esta tela não deixa mudar o brilho."),
        };
        if sound && rx!("^ (?:pode )?(?:muta|mute|silencia|silencie|tira|tire|desliga|corta) ").hit(&all) {
            let got = panel.turn("mute", 1);
            return Some(if got == 1 { t("Som desligado.") } else { none(got) });
        }
        if sound && to < 0 && rx!("^ (?:pode )?(?:desmuta|desmute|liga|ligue|volta|volte) ").hit(&all) {
            let got = panel.turn("mute", 0);
            return Some(if got == 1 { t("Som ligado.") } else { none(got) });
        }
        let asks = rx!("^ (?:qual|quanto|como|em quanto) ").hit(&all);
        let sets = to >= 0 && rx!("^ (?:pode )?(?:volume|som|brilho|coloca|coloque|poe|bota|deixa|deixe|muda|mude|ajusta|define) ").hit(&all);
        if !asks && !more && !less && !sets {
            continue;
        }
        let now = panel.turn(&format!("{id}?"), 0);
        if now < 0 {
            return Some(none(now));
        }
        let told = |v: i64| tr!("{} em §at{}%.", if sound { "Volume".to_owned() } else { t("Brilho") }, v);
        if asks {
            return Some(told(now));
        }
        let to = if to < 0 { now + if more { 10 } else { -10 } } else { to }.clamp(i64::from(!sound), 100);
        return Some(if panel.turn(id, to) == 1 { told(to) } else { refused("", windows) });
    }
    None
}

// ---- music

const NOUN: &str = "musica|musicas|som|faixa|cancao|player";
const SMALL: &str = "a o as os um uma e essa esse esta este isso isto da do de na no pra para pro ai aqui agora ja vez so mais me";
const STRONG: &str = "toca|toque|tocar|play";
const WEAK: &str = "poe|ponha|por|coloca|coloque|colocar|bota|bote|botar|solta|solte|roda|rode|ouvir|escutar|ouve|escuta|liga";
/// A player: its name, how people say it, and what the system calls it. The longest way of saying comes first.
const PLAYERS: [(&str, &str, &str); 8] = [
    ("YouTube Music", "youtube music|yt music|you tube music", r"youtube.?music|ytmusic|music\.youtube"),
    ("Spotify", "spotify|spotfy|spotifai|espotifai", "spotify"),
    ("Apple Music", "apple music|itunes", "applemusic|itunes|com.apple.music"),
    ("Amazon Music", "amazon music", "amazon.?music"),
    ("Deezer", "deezer", "deezer"),
    ("TIDAL", "tidal", "tidal"),
    ("VLC", "vlc", "vlc|videolan"),
    ("Media Player", "windows media player|media player", "zunemusic|wmplayer"),
];

fn player(id: &str) -> Option<&'static str> {
    let id = id.to_lowercase();
    PLAYERS.iter().find(|p| Rx::new(p.2).hit(&id)).map(|p| p.0)
}

fn flat(l: &[Word]) -> String {
    let mut s = " ".to_owned();
    for w in l {
        s += &w.n;
        s.push(' ');
    }
    s
}

fn any(s: &str, of: &str) -> bool {
    Rx::new(&format!(" (?:{of}) ")).hit(s)
}

/// Nothing in it is outside of these words: one that is, and the sentence was about something else.
fn closed(s: &str, more: &str) -> bool {
    let known = Rx::new(&format!("^(?:{more})$"));
    s.split_whitespace().all(|w| is_in(w, SMALL) || known.hit(w))
}

/// "Pausa a música", "próxima", "que música é essa?". None when it is not one of these.
pub fn song(what: &str) -> Option<Song> {
    if units(what) > 160 || what.contains('\n') {
        return None;
    }
    let asks = what.trim_end().ends_with('?');
    let mut l: Vec<Word> = read(what.trim()).into_iter().filter(|w| w.raw != "?" && w.raw != ",").collect();
    while l.len() > 1 && (is_in(&l[0].n, "por favor pode voce poderia consegue me ai agora entao oi ei eu quero queria gostaria vamos quer de") || l[0].n == "que" && is_in(&l[1].n, "voce toque ponha coloque bote solte")) {
        if l[0].n == "por" && l[1].n != "favor" {
            break;
        }
        l.remove(0);
    }
    let mut s = flat(&l);
    let names = PLAYERS.map(|p| p.1).join("|");
    let mut on = None;
    let place = Rx::new(&format!(" (?:no|na|do|da|pelo|pela|o|a) (?:(?:app|aplicativo|programa) (?:do |da )?)?({names})(?= )"));
    let last = place.all(&s).last().and_then(|m| Some((m.get(0)?.start()..m.get(0)?.end(), group(m, 1).to_owned())));
    if let Some((at, said)) = last {
        on = PLAYERS.iter().find(|p| p.1.split('|').any(|x| x == said)).map(|p| p.0);
        s.replace_range(at, "");
    }
    if on.is_none() && any(&s, "youtube|twitch|netflix") {
        return None;
    }
    while let Some(end) = rx!(" (?:por favor|pra mim|para mim|pra gente|ai) $").caps(&s).map(|m| group(&m, 0).len()).filter(|n| *n < s.len()) {
        s.truncate(s.len() - end);
        s.push(' ');
    }
    let mut l: Vec<&str> = s.split_whitespace().collect();
    if l.len() > 2 && l.last() == Some(&"agora") {
        l.pop();
    }
    if l.len() > 1 && l[0] == "me" {
        l.remove(0);
    }
    if l.is_empty() || l.len() > 18 {
        return None;
    }
    let s = format!(" {} ", l.join(" "));
    asked(&s, on).or_else(|| if asks { None } else { control(&s, on) })
}

fn asked(s: &str, on: Option<&'static str>) -> Option<Song> {
    let sings = any(s, "tocando|canta|cantando|ouvindo|escutando|rolando");
    let about = any(s, "musica|som|faixa|cancao|banda|artista|cantor|cantora") && any(s, "essa|esse|esta|este|isso|isto|ta|toca|nome|qual");
    let words = format!("{NOUN}|que|qual|quem|como|nome|chama|se|banda|artista|cantor|cantora|ta|toca|tocar|tocando|canta|cantando|ouvindo|escutando|rolando|estou|to|sabe|diz|diga|fala|fale");
    (any(s, "que|qual|quem|nome") && (sings || about) && closed(s, &words)).then_some(Song { act: Act::Now, player: on })
}

fn control(s: &str, on: Option<&'static str>) -> Option<Song> {
    let first = s.split_whitespace().next()?;
    let noun = any(s, NOUN) || on.is_some();
    let begins = |of: &str| Rx::new(&format!("^(?:{of})$")).hit(first);
    let is = |act: Act, more: String| closed(s, &format!("{NOUN}|{more}")).then_some(Song { act, player: on });
    let go = begins(&format!("pula|pule|pular|passa|passe|passar|avanca|avance|troca|troque|vai|toca|toque|{WEAK}"));
    if any(s, "proxima") || (noun || go) && any(s, "proximo|outra|seguinte") || go && rx!("^(?:pul|pass|avanc|troc)").hit(first) && (noun || any(s, "essa")) {
        return is(Act::Next, format!("proxima|proximo|outra|seguinte|pula|pule|pular|passa|passe|passar|avanca|avance|troca|troque|vai|toca|toque|{WEAK}"));
    }
    if rx!("^ (?:volta|volte|voltar) (?:a tocar|com a musica|com o som) ").hit(s) {
        return is(Act::Play, "volta|volte|voltar|tocar|com".to_owned());
    }
    if any(s, "anterior") && (noun || matches!(first, "toca" | "volta")) || begins("volta|volte|voltar") && noun {
        return is(Act::Back, "anterior|volta|volte|voltar|toca|toque|vai|passada".to_owned());
    }
    if begins("pausa|pause|pausar") || rx!("^ (?:da|de) (?:um |o )?(?:pause|pausa) ").hit(s) || begins("para|pare|parar") && (noun || any(s, "tocar")) || begins("desliga|desligue|tira|tire|corta") && any(s, "musica|musicas") {
        return is(Act::Pause, "pausa|pause|pausar|para|pare|parar|tocar|desliga|desligue|tira|tire|corta".to_owned());
    }
    if begins(&format!("despausa|despause|{STRONG}")) || rx!("^ (?:da|de) (?:um |o )?play ").hit(s) || begins(&format!("continua|continue|continuar|retoma|retome|{WEAK}")) && any(s, NOUN) {
        return is(Act::Play, format!("despausa|despause|continua|continue|continuar|retoma|retome|tocar|tocando|alguma|qualquer|coisa|{STRONG}|{WEAK}"));
    }
    None
}

/// The one that a request is about: the one that was named, or the one that is making music.
fn pick(all: &[Track], o: &Song) -> Option<Track> {
    let named = |t: &&Track| o.player.is_none_or(|p| player(&t.id) == Some(p));
    let worth = |t: &&Track| (if t.on == (o.act != Act::Play) { 8 } else { 0 }) + if player(&t.id).is_some() { 4 } else { 0 } + i32::from(!t.title.is_empty());
    let mut best: Option<&Track> = None;
    for t in all.iter().filter(named) {
        if best.is_none_or(|b| worth(&t) > worth(&b)) {
            best = Some(t);
        }
    }
    best.cloned()
}

/// Looks until it is as expected, or the time ends. What was seen last of that player, None when it is gone.
fn until(panel: &dyn Panel, id: &str, times: usize, good: impl Fn(&Track) -> bool) -> Option<Track> {
    let mut last = None;
    for _ in 0..times {
        last = panel.tracks().and_then(|l| l.into_iter().find(|t| t.id == id));
        if last.as_ref().is_some_and(&good) {
            break;
        }
        panel.nap();
    }
    last
}

/// Does it, and tells what the player says afterwards.
pub fn play(o: &Song, panel: &dyn Panel) -> String {
    let Some(all) = panel.tracks() else { return t("Não consegui perguntar ao sistema o que está tocando.") };
    let missing = || o.player.map_or_else(|| t("Nada tocando neste computador agora."), |p| tr!("{} não está tocando nada neste computador agora.", p));
    let Some(now) = pick(&all, o) else { return if o.act == Act::Play { t("Nenhum player aberto para continuar.") } else { missing() } };
    let (on, refused) = (tr!(" no {}.", now.player), || tr!("{} não aceitou o pedido.", now.player));
    let (named, id) = (!now.title.is_empty(), now.id.as_str());
    match o.act {
        Act::Now if !named => if now.on { tr!("{} está tocando, mas não diz o nome da música.", now.player) } else { tr!("{} está aberto, mas parado.", now.player) },
        Act::Now => (if now.on { t("É ") } else { t("Está em pausa: ") }) + &now.say() + "," + &on,
        Act::Pause if !now.on => missing(),
        Act::Play if now.on => t("Já está tocando") + &(if named { format!(" {}", now.say()) } else { String::new() }) + &on,
        act if !panel.press(&now, act) => refused(),
        Act::Pause => {
            let still = until(panel, id, 8, |x| !x.on).is_some_and(|x| x.on);
            (if still { t("Pedi a pausa, mas ele ainda diz que está tocando") } else { t("Pausei") }) + &on
        }
        Act::Play => match until(panel, id, 10, |x| x.on).filter(|x| x.on) {
            Some(x) => t("Tocando") + &(if x.title.is_empty() { String::new() } else { format!(" {}", x.say()) }) + &on,
            None => t("Pedi para continuar, mas ele ainda não diz que está tocando") + &on,
        },
        act => {
            let other = |x: &Track| !x.title.is_empty() && (&x.title, &x.who) != (&now.title, &now.who);
            match until(panel, id, 12, other).filter(other) {
                Some(x) => (if x.on { t("Agora é ") } else { t("Troquei, mas está em pausa: ") }) + &x.say() + &on,
                None if !named => t("Pedi, mas esse player não diz qual música está tocando") + &on,
                None if act == Act::Next => tr!("Pedi a próxima, mas ainda mostra {}", now.say()) + &on,
                None => tr!("Pedi a anterior, mas ainda mostra {}", now.say()) + &on + &t(" Se ela só voltou ao começo, peça de novo."),
            }
        }
    }
}

// ---- both

struct Nothing;

impl Panel for Nothing {
    fn turn(&self, _: &str, _: i64) -> i64 {
        0
    }
    fn tracks(&self) -> Option<Vec<Track>> {
        None
    }
    fn press(&self, _: &Track, _: Act) -> bool {
        false
    }
    fn nap(&self) {}
}

/// Whether a sentence is about the sound, the brightness, the Wi-Fi or the Bluetooth. Nothing is turned.
pub fn asks(what: &str) -> bool {
    answer(what, &Nothing, false).is_some()
}

/// Whatever of here the sentence asks for, done. None when it is about something else.
pub fn turn(what: &str, panel: &dyn Panel, windows: bool) -> Option<String> {
    song(what).map(|o| play(&o, panel)).or_else(|| answer(what, panel, windows))
}

/// The change has to be in what the person said, or in the question that they have just answered: some word of it, whichever. What only
/// the AI thought of is asked first, never done. `Kit.Wanted`.
pub fn wanted(order: &str, request: &str, d: &Diary, now: crate::clock::Moment) -> bool {
    let want = stems(order);
    let common = |s: &str| stems(s).iter().any(|w| want.contains(w));
    !request.is_empty() && (common(request) || said_yes(request) && crate::shelf::just_asked(d, now).is_some_and(|q| common(&q)))
}

fn said_yes(request: &str) -> bool {
    rx!(r"^(?:sim|pode|quero|isso|claro|ok|beleza|bora|manda|faz|faca|por favor|aceito|yes|sure|go ahead|please)\b").hit(plain(request).trim())
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::RefCell;

    struct Radio(RefCell<Vec<Track>>, RefCell<Vec<Act>>);

    impl Panel for Radio {
        fn turn(&self, what: &str, _: i64) -> i64 {
            if what.starts_with("bluetooth") { NOWAY } else { -1 }
        }
        fn tracks(&self) -> Option<Vec<Track>> {
            Some(self.0.borrow().clone())
        }
        fn press(&self, on: &Track, act: Act) -> bool {
            self.1.borrow_mut().push(act);
            for x in self.0.borrow_mut().iter_mut().filter(|x| x.id == on.id) {
                match act {
                    Act::Pause => x.on = false,
                    Act::Play => x.on = true,
                    Act::Next => "Maré".clone_into(&mut x.title),
                    _ => {}
                }
            }
            true
        }
        fn nap(&self) {}
    }

    fn track(id: &str, title: &str, on: bool) -> Track {
        Track { id: id.to_owned(), player: player(id).unwrap_or("Outro").to_owned(), title: title.to_owned(), who: "Leo".to_owned(), on }
    }

    #[test]
    fn the_music_that_is_playing() {
        let r = Radio(RefCell::new(vec![track("org.mpris.firefox", "Vídeo", false), track("org.mpris.spotify", "Lua Torta", true)]), RefCell::default());
        let says = |what: &str| turn(what, &r, false).unwrap_or_else(|| "nada".to_owned());
        assert_eq!(says("que música é essa?"), "É “Lua Torta”, de Leo, no Spotify.");
        assert_eq!(says("próxima música"), "Agora é “Maré”, de Leo no Spotify.");
        assert_eq!(says("volta a música"), "Pedi a anterior, mas ainda mostra “Maré”, de Leo no Spotify. Se ela só voltou ao começo, peça de novo.");
        assert_eq!((says("pausa a música"), says("pausa a música")), ("Pausei no Spotify.".to_owned(), "Nada tocando neste computador agora.".to_owned()));
        assert_eq!(says("continua a música no Spotify"), "Tocando “Maré”, de Leo no Spotify.");
        assert_eq!(says("pausa o deezer"), "Deezer não está tocando nada neste computador agora.");
        assert_eq!(*r.1.borrow(), [Act::Next, Act::Back, Act::Pause, Act::Play]);
        for other in ["toca Lua Torta", "para o timer", "a música acabou", "que música combina com churrasco?", "volta para casa", "pausa a tarefa do café"] {
            assert_eq!(says(other), "nada", "{other}");
        }
    }

    #[test]
    fn what_a_system_does_not_have_is_said() {
        let r = Radio(RefCell::default(), RefCell::default());
        let says = |what: &str| answer(what, &r, false).unwrap_or_default();
        assert_eq!((says("liga o bluetooth"), says("desliga o wifi")), ("Neste sistema eu não consigo mudar o Bluetooth.".to_owned(), "Não encontrei Wi-Fi neste computador.".to_owned()));
        assert_eq!((says("volume em 30"), says("aumenta o brilho")), ("Não encontrei uma saída de som.".to_owned(), "Esta tela não deixa mudar o brilho.".to_owned()));
        assert!(asks("abaixa o volume") && song("pausa a música").is_some() && !asks("abaixa a música do carro do vizinho") && !asks("volume de vendas do mês"));
    }
}
