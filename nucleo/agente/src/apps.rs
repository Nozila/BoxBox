//! The names of programs, sites, folders and settings that a request may say: the tables of `Apps` of src/Agent.cs. Which
//! programs there are comes in the call; the places inside Steam, Spotify and Discord stay in the C#, that opens them.
use crate::rx::{group, rx, Rx};
use crate::talk::distance;
use boxbox_guarda::text::{plain, units, words};

/// What people call them, and the names they are installed with.
const NICK: [(&str, &[&str]); 20] = [
    ("navegador", &["google chrome", "microsoft edge", "firefox"]),
    ("chrome", &["google chrome"]),
    ("edge", &["microsoft edge"]),
    ("calculadora", &["calculator"]),
    ("bloco de notas", &["notepad"]),
    ("explorador de arquivos", &["file explorer"]),
    ("arquivos", &["explorador de arquivos", "file explorer"]),
    ("configuracoes", &["configuracoes do windows", "settings"]),
    ("vscode", &["visual studio code"]),
    ("vs code", &["visual studio code"]),
    ("zap", &["whatsapp"]),
    ("fotos", &["photos"]),
    ("camera", &["camera"]),
    ("loja", &["microsoft store"]),
    ("excel", &["excel", "microsoft excel"]),
    ("word", &["word", "microsoft word"]),
    ("stim", &["steam"]),
    ("estim", &["steam"]),
    ("istim", &["steam"]),
    ("discordi", &["discord"]),
];

/// A site, its first page and where a search in it goes: what is looked for takes the place of the "{}".
const SITES: [(&str, &str, &str); 25] = [
    ("google", "https://www.google.com/", "https://www.google.com/search?q={}"),
    ("youtube", "https://www.youtube.com/", "https://www.youtube.com/results?search_query={}"),
    ("gmail", "https://mail.google.com/", ""),
    ("maps", "https://www.google.com/maps", "https://www.google.com/maps/search/{}"),
    ("google maps", "https://www.google.com/maps", "https://www.google.com/maps/search/{}"),
    ("drive", "https://drive.google.com/", ""),
    ("google drive", "https://drive.google.com/", ""),
    ("agenda do google", "https://calendar.google.com/", ""),
    ("whatsapp", "https://web.whatsapp.com/", ""),
    ("netflix", "https://www.netflix.com/", "https://www.netflix.com/search?q={}"),
    ("twitch", "https://www.twitch.tv/", "https://www.twitch.tv/search?term={}"),
    ("github", "https://github.com/", "https://github.com/search?q={}"),
    ("instagram", "https://www.instagram.com/", ""),
    ("twitter", "https://x.com/", "https://x.com/search?q={}"),
    ("x", "https://x.com/", "https://x.com/search?q={}"),
    ("facebook", "https://www.facebook.com/", ""),
    ("linkedin", "https://www.linkedin.com/", ""),
    ("reddit", "https://www.reddit.com/", "https://www.reddit.com/search/?q={}"),
    ("amazon", "https://www.amazon.com.br/", "https://www.amazon.com.br/s?k={}"),
    ("mercado livre", "https://www.mercadolivre.com.br/", "https://lista.mercadolivre.com.br/{}"),
    ("wikipedia", "https://pt.wikipedia.org/", "https://pt.wikipedia.org/w/index.php?search={}"),
    ("spotify", "https://open.spotify.com/", "https://open.spotify.com/search/{}"),
    ("chatgpt", "https://chatgpt.com/", ""),
    ("steam", "https://store.steampowered.com/", "https://store.steampowered.com/search/?term={}"),
    ("ifood", "https://www.ifood.com.br/", ""),
];

/// The folders that have a name for everybody.
const FOLDERS: [&str; 9] =
    ["downloads", "documentos", "area de trabalho", "imagens", "videos", "musicas", "lixeira", "meu computador", "este computador"];

/// The screens of the settings of Windows. Never privacy, sign-in, security, proxy or recovery.
const PANELS: [(&str, &str); 46] = [
    ("bluetooth", "bluetooth"), ("wifi", "network-wifi"), ("wi-fi", "network-wifi"), ("wi fi", "network-wifi"),
    ("internet", "network"), ("rede", "network"), ("som", "sound"), ("audio", "sound"), ("tela", "display"),
    ("monitor", "display"), ("bateria", "powersleep"), ("energia", "powersleep"), ("armazenamento", "storagesense"),
    ("aplicativos", "appsfeatures"), ("notificacoes", "notifications"), ("papel de parede", "personalization-background"),
    ("tema", "themes"), ("mouse", "mousetouchpad"), ("teclado", "typing"), ("fala", "speech"), ("voz", "speech"),
    ("impressora", "printers"), ("data e hora", "dateandtime"), ("windows update", "windowsupdate"),
    ("atualizacoes", "windowsupdate"), ("sobre", "about"), ("sistema", "about"), ("contas", "yourinfo"),
    ("inicializacao", "startupapps"), ("jogos", "gaming-gamebar"), ("luz noturna", "nightlight"),
    ("night light", "nightlight"), ("nao perturbe", "quiethours"), ("nao incomodar", "quiethours"),
    ("modo aviao", "network-airplanemode"), ("area de transferencia", "clipboard"), ("multitarefa", "multitasking"),
    ("barra de tarefas", "taskbar"), ("tela de bloqueio", "lockscreen"), ("idioma do windows", "regionlanguage"),
    ("aplicativos padrao", "defaultapps"), ("programas padrao", "defaultapps"), ("acessibilidade", "easeofaccess"),
    ("reproducao de video", "videoplayback"), ("caneta", "pen"), ("lupa", "easeofaccess-magnifier"),
];

/// "minha steam software", "o aplicativo do Spotify", "Discord no meu pc": only the name.
pub fn bare(name: &str) -> String {
    let w = plain(name).trim().to_owned();
    let w = rx!(r"(?:[\s,]+(?:entao|agora|ai|por favor|pra mim|para mim|de novo|logo|rapidinho|ja))+$").swap(&w, "");
    let w = rx!(r"^(?:(?:entao|ai|agora|o|a|os|as|um|uma|meu|minha|meus|minhas|do|da|de|no|na|programa|aplicativo|app|software|launcher|cliente|jogo)\s+)+").swap(&w, "");
    let end = rx!(r"(?:\s+(?:(?:que|ja) .*instalad[oa].*|(?:aqui|instalad[oa]|programa|aplicativo|app|software|launcher|desktop)|(?:no|do|neste|nesse) (?:meu )?(?:pc|computador|notebook|windows)))+$");
    end.swap(&w, "").trim().to_owned()
}

/// The place in the list of the program with this name, or None. `browser` is the one that opens links in this computer.
pub fn find<S: AsRef<str>>(name: &str, apps: &[S], browser: Option<&str>) -> Option<usize> {
    let (w, own) = (plain(name).trim().to_owned(), bare(name));
    if units(&w) < 2 {
        return None;
    }
    let mut tries = vec![w.as_str()];
    if own != w && units(&own) > 1 {
        tries.push(&own);
    }
    let named = |i: usize| plain(apps[i].as_ref()).trim().to_owned();
    if matches!(own.as_str(), "navegador" | "browser" | "navegador de internet") {
        let mine = plain(browser.unwrap_or("")).trim().to_owned();
        let same = |i: &usize| named(*i) == mine || named(*i) == format!("{mine} browser");
        if let Some(i) = (0..apps.len()).find(same).filter(|_| !mine.is_empty()) {
            return Some(i);
        }
    }
    for (nick, all) in NICK {
        if nick == w || nick == own {
            tries.extend(all);
        }
    }
    let (mut best, mut top) = (None, 0);
    for t in tries {
        for i in 0..apps.len() {
            let n = named(i);
            if rx!(r"\b(?:uninstall|desinstalar|readme|help|ajuda|manual|website|documentation)\b").hit(&n) && n != t {
                continue;
            }
            let v = near(&n, t);
            if v > top {
                (best, top) = (Some(i), v);
            }
        }
    }
    best
}

/// How a word sounds, whether it was written by whoever heard it ("pente", "estime", "discorde") or is the name of a program in
/// English ("Paint", "Steam", "Discord"). Only good to compare one with the other.
pub fn sound(word: &str) -> String {
    let steps: [(&Rx, &str); 10] = [
        (rx!(r"[^a-z]"), ""),
        (rx!(r"^e(?=s[ptkcm])"), ""),
        (rx!(r"ea|ee|ie"), "i"),
        (rx!(r"ai|ay|ei|ey"), "e"),
        (rx!(r"oo|ou|w"), "u"),
        (rx!(r"ph"), "f"),
        (rx!(r"sh|ch(?=[aeiou])"), "x"),
        (rx!(r"ck|qu|q|k|ch"), "c"),
        (rx!(r"th"), "t"),
        (rx!(r"y"), "i"),
    ];
    let w = steps.iter().fold(plain(word), |w, (what, by)| what.swap(&w, by));
    // Two of the same letter are one.
    let (mut one, mut l) = (String::with_capacity(w.len()), w.chars().peekable());
    while let Some(c) = l.next() {
        l.next_if_eq(&c);
        one.push(c);
    }
    rx!(r"[ei]$").swap(&one, "")
}

/// "abre o pente": no program has that name, and exactly one sounds like it. The voice wrote what it heard. Anything else stays
/// as it was said.
pub fn heard<S: AsRef<str>>(request: &str, apps: &[S], browser: Option<&str>) -> String {
    let order = rx!(r"(?i)\b(?:abr(?:e|a|ir)|inici(?:a|e|ar)|open|launch|start)\s+(?:(?:o|a|meu|minha|the|my)\s+)?([\p{L}]{4,})(?=\s*(?:$|[,.;!?]|\s(?:e|and|pra|para|a[ií]|then|depois|por)\b))");
    let meant = || {
        let said = order.caps(request)?.get(1)?;
        let own = sound(said.as_str());
        let common = rx!(r"^(?:porta|portas|janela|pagina|pasta|site|aba|arquivo|navegador|camera|musica|video|jogo|loja)s?$");
        if units(&own) < 3 || common.hit(&plain(said.as_str())) || find(said.as_str(), apps, browser).is_some() {
            return None;
        }
        let mut like: Vec<String> = apps.iter().map(|a| rx!(r"(?i)^(?:Microsoft|Google)\s+").swap(a.as_ref().trim(), "")).collect();
        like.retain(|n| !n.contains(' ') && sound(n) == own);
        let one = like.pop().filter(|n| like.iter().all(|x| x == n))?;
        Some(format!("{}{one}{}", &request[..said.start()], &request[said.end()..]))
    };
    meant().unwrap_or_else(|| request.to_owned())
}

/// How much the name of a program is the one that was said.
fn near(n: &str, t: &str) -> usize {
    let (long, size) = (units(n), units(t));
    if n == t {
        100
    } else if n.starts_with(&format!("{t} ")) {
        80 - (long - size).min(20)
    } else if size >= 4 && format!(" {n} ").contains(&format!(" {t} ")) {
        55 - ((long - size) / 2).min(20)
    } else if size >= 5 && n.replace(' ', "") == t.replace(' ', "") {
        90
    } else if size >= 6 && distance(n, t) <= 1 {
        60
    } else {
        0
    }
}

/// The installed programs that a sentence names.
pub fn named<S: AsRef<str>>(text: &str, apps: &[S]) -> Vec<String> {
    let (all, mut l) = (format!(" {} ", words(text).join(" ")), Vec::<String>::new());
    for a in apps.iter().map(AsRef::as_ref) {
        let n = plain(a).trim().to_owned();
        if units(&n) > 3 && all.contains(&format!(" {n} ")) && !l.iter().any(|x| x == a) {
            l.push(a.to_owned());
        }
    }
    l
}

/// The address of a site by its name or, with something to look for, of that search in it.
pub fn site(name: &str, query: Option<&str>) -> Option<String> {
    let n = plain(name).trim().to_owned();
    let (_, home, search) = SITES.iter().find(|s| s.0 == n)?;
    match query {
        None => Some((*home).to_owned()),
        Some(q) => (!search.is_empty()).then(|| search.replace("{}", &escaped(q))),
    }
}

/// "a b" is "a%20b": `Uri.EscapeDataString`.
pub fn escaped(s: &str) -> String {
    let mut o = String::with_capacity(s.len());
    for b in s.bytes() {
        if b.is_ascii_alphanumeric() || matches!(b, b'-' | b'_' | b'.' | b'~') {
            o.push(char::from(b));
        } else {
            o.push_str(&format!("%{b:02X}"));
        }
    }
    o
}

/// "a pasta de imagens": the folder that everybody has, by the name it has here.
pub fn folder(name: &str) -> Option<&'static str> {
    let n = plain(name);
    // "Meu computador" is the name of one: only when it is not is "meu" left out.
    let bare = rx!(r"^(?:(?:pasta|a|o|os|as|de|da|do|das|dos) )+").swap(n.trim(), "");
    let mine = rx!(r"^(?:(?:pasta|a|o|os|as|de|da|do|das|dos|meus|minhas|meu|minha) )+").swap(n.trim(), "");
    let named = |n: &str| FOLDERS.into_iter().find(|f| *f == n);
    named(&bare).or_else(|| named(&mine))
}

/// "as configurações de som", "a tela da luz noturna do Windows": the address of that screen.
pub fn panel(name: &str) -> Option<String> {
    let n = plain(name).trim().to_owned();
    let at = |what: &str| PANELS.iter().find(|p| p.0 == what).map(|p| format!("ms-settings:{}", p.1));
    let ask = rx!(r"^(?:as |a )?(?:configuracao|configuracoes|ajustes?|opcoes)(?: do windows)?(?: de| do| da)? (.+?)(?: (?:do|no) windows)?$");
    if let Some(m) = ask.caps(&n) {
        return at(group(&m, 1));
    }
    let m = rx!(r"^(?:as |a |o |os )?(.+?) (?:(?:do|no) windows|n[oa]s (?:configuracoes|ajustes)(?: do windows)?)$").caps(&n)?;
    let whole = group(&m, 1);
    at(whole).or_else(|| at(&rx!(r"^(?:tela|pagina|painel|parte|area) (?:de |do |da |dos |das )?").swap(whole, "")))
}

#[cfg(test)]
mod tests {
    use super::*;
    use boxbox_guarda::guard;

    #[test]
    fn every_screen_of_the_settings_can_be_opened() {
        assert!(PANELS.iter().all(|p| guard::settings(&format!("ms-settings:{}", p.1))));
    }

    #[test]
    fn the_browser_is_the_one_of_this_computer() {
        let apps = ["Google Chrome", "Firefox"];
        assert_eq!(find("meu navegador", &apps, Some("Firefox")), Some(1));
        assert_eq!(find("navegador", &apps, None), Some(0));
        assert_eq!(find("navegador", &["Notas"], Some("Firefox")), None);
    }
}
