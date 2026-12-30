//! The conversation in English: what is asked in it becomes the same request in Portuguese, that is what the rules read. What the person
//! wrote inside it, like a name or a note, is never translated, and what is not one of the forms goes to the AI as it was written. The
//! forms are the ones of src/English.cs, in formas.txt.
use crate::lang::month_first;
use crate::rx::{group, rx, Rx};
use crate::talk::list_with;
use boxbox_guarda::text::units;
use std::sync::OnceLock;

const FORMS: &str = include_str!("formas.txt");
const THINGS: &str = "timer=timer|alarm=alarme|cpu=do processador|processor=do processador|gpu=da placa|graphics card=da placa|card=da placa|on=liga|off=desliga|show=liga|hide=desliga|overlay=o overlay|keyboard=o teclado|keyboard light=o teclado|keyboard lights=o teclado|keyboard lighting=o teclado|stability mode=o modo estabilidade|taskbar numbers=a barra de tarefas|taskbar readout=a barra de tarefas|taskbar strip=a barra de tarefas|settings=ajustes|games=jogos|library=jogos|benchmark=benchmark|diagnostics=diagnóstico|downloads=downloads|desktop=desktop|documents=documentos|pictures=imagens|photos=imagens|videos=videos|music=musicas| by date=por data| by month=por mês|times=vezes|multiplied by=vezes|plus=mais|minus=menos|divided by=dividido por|over=dividido por|formal=formal|informal=informal|calm=mais calmo|cheerful=mais animado|normal=normal";
const SPANS: &str = "today=hoje|yesterday=ontem|this week=essa semana|this month=esse mês|last month=mês passado|tomorrow=amanhã|next week=semana que vem";
const UNITS: &str = "mile=milhas|miles=milhas|mi=milhas|km=km|kilometer=km|kilometers=km|kilometre=km|kilometres=km|meter=metros|meters=metros|metre=metros|metres=metros|m=metros|cm=cm|centimeters=cm|mm=mm|foot=pes|feet=pes|ft=pes|inch=polegadas|inches=polegadas|in=polegadas|yard=jardas|yards=jardas|pound=libras|pounds=libras|lb=libras|lbs=libras|kg=kg|kilo=kg|kilos=kg|kilograms=kg|gram=gramas|grams=gramas|g=gramas|ounce=oncas|ounces=oncas|oz=oncas|liter=litros|liters=litros|litre=litros|litres=litros|l=litros|ml=ml|gallon=galoes|gallons=galoes|celsius=celsius|c=celsius|fahrenheit=fahrenheit|f=fahrenheit|kelvin=kelvin|mph=mph|miles per hour=mph|miles an hour=mph|kmh=kmh|km/h=kmh|hour=horas|hours=horas|minute=minutos|minutes=minutos|second=segundos|seconds=segundos|day=dias|days=dias|gb=gb|mb=mb|tb=tb|kb=kb";
const TONGUES: &str = "english=inglês|spanish=espanhol|french=francês|italian=italiano|german=alemão|japanese=japonês|chinese=chinês|mandarin=chinês|korean=coreano|portuguese=português";
const COINS: &str = "dollar=dólar|euro=euro|pound=libra esterlina|bitcoin=bitcoin";
const COUNT: &str = "zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty";
const MONTHS: &str = "jan feb mar apr may jun jul aug sep oct nov dec";

/// What the AI is told last, when the person reads English.
pub const ORDER: &str = "\n\nIMPORTANT: the user speaks English. These instructions are in Portuguese, but everything the user will read or hear must be written in natural English: answers, titles, reasons, questions, file contents and spoken text. Commands, field names and tool names stay exactly as they were given.";

fn of(pairs: &str, s: &str) -> String {
    let low = s.to_lowercase();
    pairs.split('|').filter_map(|p| p.split_once('=')).find(|p| p.0 == low).map_or(s, |p| p.1).to_owned()
}

fn clean(text: &str) -> String {
    let s = rx!(r"[ \t]+").swap(&text.replace(['\u{2019}', '\u{2018}'], "'"), " ");
    let s = rx!(r"(?i)^(?:(?:hey|ok|okay|please|now|so|and)[, ]+)*(?:(?:can|could|would|will) you (?:please )?|i(?:'d| would) like you to |i want you to )?(?:please )?").swap(s.trim(), "");
    rx!(r"(?i)(?:,? please)?[.!?\s]*$").swap(&s, "")
}

/// What this program itself says to write, and that the forms do not have.
const OWN: [(&str, &str); 18] = [
    ("always go ahead|go ahead always", "pode fazer sempre"),
    ("(?:yes,? )?go ahead", "pode fazer"),
    ("undo (?:the )?files", "desfaz os arquivos"),
    ("(?:yes,? )?(?:you can|go ahead and) organi[sz]e(?: it| them)?", "pode organizar"),
    (r"(?:(?:set|put|turn) )?(?:the )?(?:volume|sound) (?:to |at |down to |up to )?(\d{1,3}) ?(?:%|percent)?", "volume em {1}"),
    (r"(?:turn|bring) (?:the )?(?:volume|sound) up|(?:turn|bring) up (?:the )?(?:volume|sound)|(?:raise|increase) (?:the )?(?:volume|sound)", "aumenta o volume"),
    (r"(?:turn|bring) (?:the )?(?:volume|sound) down|(?:turn|bring) down (?:the )?(?:volume|sound)|(?:lower|decrease|reduce) (?:the )?(?:volume|sound)", "abaixa o volume"),
    (r"mute(?: (?:the )?(?:volume|sound|computer|pc))?|turn off (?:the )?sound", "tira o som"),
    (r"unmute(?: (?:the )?(?:volume|sound|computer|pc))?|turn on (?:the )?sound", "liga o som"),
    (r"(?:(?:set|put|turn) )?(?:the )?(?:screen )?brightness (?:to |at |down to |up to )?(\d{1,3}) ?(?:%|percent)?", "brilho em {1}"),
    (r"(?:turn|bring) (?:the )?(?:screen )?brightness up|(?:turn|bring) up (?:the )?(?:screen )?brightness|(?:raise|increase) (?:the )?(?:screen )?brightness", "aumenta o brilho"),
    (r"(?:turn|bring) (?:the )?(?:screen )?brightness down|(?:turn|bring) down (?:the )?(?:screen )?brightness|(?:lower|decrease|reduce|dim) (?:the )?(?:screen )?brightness", "abaixa o brilho"),
    (r"(?:what's|what is|how loud is) (?:the |my )?(?:volume|sound)(?: level| at)?", "qual o volume"),
    (r"(?:what's|what is) (?:the |my )?(?:screen )?brightness(?: level| at)?", "qual o brilho"),
    (r"(?:turn|switch) (on|off) (?:the |my )?(wi-?fi|bluetooth)", "{1m} o {2}"),
    (r"(?:turn|switch) (?:the |my )?(wi-?fi|bluetooth) (on|off)", "{2m} o {1}"),
    (r"(?:what|which) games? (?:do i have|are)(?: installed)?(?: (?:on|in) (?:this|my) (?:pc|computer|laptop))?|(?:list|show)(?: me)? (?:all )?my games", "quais jogos tenho instalados"),
    (r"(?:let me know|notify me|alert me|tell me) when (?:a |an |any |the )?(?:new )?(?:file|download) (?:arrives|shows up|finishes|is done)(?: in (?:the |my )?downloads)?", "me avisa quando chegar um arquivo nos downloads"),
];

/// Each one is built when a sentence first gets to it.
struct Form {
    asks: &'static str,
    ready: OnceLock<Rx>,
    says: &'static str,
}

fn forms() -> &'static [Form] {
    static ALL: OnceLock<Vec<Form>> = OnceLock::new();
    ALL.get_or_init(|| {
        let l = FORMS.lines().filter(|l| !l.starts_with('#')).filter_map(|l| l.split_once('\t'));
        OWN.into_iter().chain(l).map(|(asks, says)| Form { asks, ready: OnceLock::new(), says }).collect()
    })
}

/// The same request in Portuguese, or None when it is none of these.
pub fn turn(text: &str) -> Option<String> {
    if text.is_empty() || units(text) > 300 || text.contains('\n') {
        return None;
    }
    let (s, whole) = (clean(text), text.trim().trim_end_matches(['.', '!', '?']));
    let s = if s.is_empty() { whole.to_owned() } else { s };
    let ways: &[&str] = if s == whole { &[&s] } else { &[whole, &s] };
    for one in ways {
        for f in forms() {
            let Some(m) = f.ready.get_or_init(|| Rx::new(&format!("(?i)^(?:{})$", f.asks))).caps(one) else { continue };
            let mut o = String::new();
            for part in f.says.split_inclusive('}') {
                let Some((before, mark)) = part.split_once('{') else {
                    o += part;
                    continue;
                };
                o += before;
                let mut mark = mark.chars();
                let i = mark.next().and_then(|c| c.to_digit(10)).unwrap_or(0) as usize;
                if let Some(v) = m.get(i) {
                    o += &put(v.as_str(), mark.next().unwrap_or('}'));
                }
            }
            let once = |s: &str| rx!(r" {2,}").swap(s, " ");
            let o = rx!(r"\s+(?:com|no|de|para|em)\s*$|\bcom (?=(?:hoje|ontem|ess[ea]|mês)\b)|\bde (?=no total)").swap(&once(&o), "");
            return Some(once(&o).trim().to_owned());
        }
    }
    let told = rx!(r"(?i)^(?:tell|show|give) me (?:about )?(.+)$").caps(&s)?;
    turn(group(&told, 1))
}

fn put(v: &str, how: char) -> String {
    let bare = v.trim_matches([' ', ',']);
    match how {
        't' => time(v),
        'a' if v.trim().is_empty() => String::new(),
        'a' if rx!(r"(?i)^(?:at|in|on|tomorrow|today|tonight) ").hit(bare) => time(bare),
        'a' => time(&format!("at {bare}")),
        'c' => rx!(r"[^\d.,]").swap(v, "").trim_end_matches(['.', ',']).to_owned(),
        'i' => rx!(r"(?i),? and ").swap(v, " e "),
        'l' => of(TONGUES, v),
        'e' => format!("em {}", of(TONGUES, v)),
        'k' => of(COINS, v),
        'm' => of(THINGS, v),
        'p' => of(SPANS, v),
        'u' => of(UNITS, v),
        'w' => often(v),
        's' => rx!(r"(?i)^(?:please |to )").swap(v, ""),
        _ => v.to_owned(),
    }
}

/// "every weekday" -> "de segunda a sexta".
fn often(s: &str) -> String {
    let s = s.to_lowercase();
    let known = match s.as_str() {
        "daily" | "every day" | "each day" => "todo dia",
        "on weekdays" => "de segunda a sexta",
        "on weekends" => "todo fim de semana",
        s if s.ends_with("weekday") => "de segunda a sexta",
        s if s.ends_with("weekend") => "todo fim de semana",
        s if s.ends_with("half hour") => "a cada meia hora",
        s if s.ends_with("hour") => "de hora em hora",
        s if s.ends_with("minute") => "a cada 1 minuto",
        s if s.ends_with("other day") => "a cada 2 dias",
        s if s.ends_with("week") => "toda segunda",
        s if s.ends_with("month") => "todo dia 1",
        s if s.ends_with("morning") => "toda manhã",
        s if s.ends_with("afternoon") => "toda tarde",
        s if s.contains("evening") || s.contains("night") => "toda noite",
        _ => "",
    };
    if !known.is_empty() {
        return known.to_owned();
    }
    if let Some(m) = rx!(r"(\d+) (minutos|horas|dias)").caps(&digits(&s)) {
        return format!("a cada {}", group(&m, 0));
    }
    let l: Vec<String> = rx!(r"monday|tuesday|wednesday|thursday|friday|saturday|sunday").all(&s).iter().map(|m| week(group(m, 0)).to_owned()).collect();
    if l.is_empty() { "todo dia".to_owned() } else { format!("toda {}", list_with(&l, " e ")) }
}

fn week(d: &str) -> &'static str {
    match d.to_lowercase().get(..2) {
        Some("mo") => "segunda",
        Some("tu") => "terça",
        Some("we") => "quarta",
        Some("th") => "quinta",
        Some("fr") => "sexta",
        Some("sa") => "sábado",
        _ => "domingo",
    }
}

fn counted(s: &str) -> usize {
    let s = s.to_lowercase();
    COUNT.split('|').position(|c| c == s).unwrap_or(0)
}

/// Numbers in words and units, next to each other: "ten minutes" -> "10 minutos".
fn digits(s: &str) -> String {
    let s = rx!(r"(?i)\bhalf an hour\b").swap(s, "30 minutes");
    let s = rx!(r"(?i)\ban hour and a half\b").swap(&s, "90 minutes");
    let s = rx!(r"(?i)\b(?:an?) (?=(?:minutes?|mins?|hours?|hrs?|seconds?|secs?|days?|weeks?)\b)").swap(&s, "1 ");
    let s = rx!(r"(?i)\b(twenty|thirty|forty|fifty|sixty)(?:[- ](one|two|three|four|five|six|seven|eight|nine))?(?=[ -](?:minutes?|mins?|hours?|hrs?|seconds?|secs?|days?|weeks?)\b)").change(&s, |m| {
        let ten = ["twenty", "thirty", "forty", "fifty", "sixty"].iter().position(|t| *t == group(m, 1).to_lowercase()).unwrap_or(0);
        (ten * 10 + 20 + counted(group(m, 2))).to_string()
    });
    let s = rx!(r"(?i)\b(?:zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty)(?=[ -](?:minutes?|mins?|hours?|hrs?|seconds?|secs?|days?|weeks?|o'?clock|am|pm|a\.m\.|p\.m\.)\b)|(?:(?<=\bat )|(?<=\bpast )|(?<=\bto ))(?:zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty)\b(?! \w+ly\b)").change(&s, |m| counted(group(m, 0)).to_string());
    rx!(r"(?i)(\d+)[ -]?(minutes?|mins?|hours?|hrs?|seconds?|secs?|days?|weeks?)\b").change(&s, |m| match (group(m, 1), group(m, 2).to_lowercase().chars().next()) {
        (n, Some('w')) => format!("{} dias", n.parse::<i64>().ok().and_then(|n| n.checked_mul(7)).unwrap_or(0)),
        (n, Some('m')) => format!("{n} minutos"),
        (n, Some('h')) => format!("{n} horas"),
        (n, Some('s')) => format!("{n} segundos"),
        (n, _) => format!("{n} dias"),
    })
}

/// The parts of a sentence that say when, in Portuguese. The rest stays as the person wrote it.
pub fn time(s: &str) -> String {
    let s = format!(" {} ", digits(s));
    let s = rx!(r"(?i)\b(\d+ (?:minutos|horas|segundos|dias)) from now\b").change(&s, |m| format!("em {}", group(m, 1)));
    let s = rx!(r"(?i)\bin (?=\d+ (?:minutos|horas|segundos|dias)\b)").swap(&s, "em ");
    let s = rx!(r"(?i)(?:(?<=\d minutos)|(?<=\d horas)) and (?=\d+ (?:minutos|segundos)\b)").swap(&s, " e ");
    let s = rx!(r"(?i)\bhalf past (\d{1,2})\b").change(&s, |m| format!("at {}:30", group(m, 1)));
    let s = rx!(r"(?i)\bquarter past (\d{1,2})\b").change(&s, |m| format!("at {}:15", group(m, 1)));
    let s = rx!(r"(?i)\bquarter to (\d{1,2})\b").change(&s, |m| match group(m, 1).parse::<i64>() {
        Ok(h) => format!("at {}:45", if h == 1 { 12 } else { h - 1 }),
        Err(_) => group(m, 0).to_owned(),
    });
    let mut s = s.replace("at at ", "at ");
    let mut part = String::new();
    let of_day = rx!(r"(?i)\btonight\b|\b(?:in the|at|this|tomorrow|(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)) (morning|afternoon|evening|night)\b").caps(&s).and_then(|m| {
        let (all, named) = (m.get(0)?, m.get(1).map(|p| p.as_str().to_lowercase()));
        let said = all.as_str().to_lowercase();
        let first = said.split(' ').next().unwrap_or("");
        let to = match first {
            _ if named.is_none() => "today",
            "this" => "today",
            "in" | "at" => "",
            day => day,
        };
        Some((all.start()..all.end(), named.unwrap_or_else(|| "night".to_owned()), to.to_owned()))
    });
    if let Some((at, named, to)) = of_day {
        s.replace_range(at, &to);
        part = named;
    }
    let found = std::cell::Cell::new(false);
    let clock = |h: i64, m: i64| {
        found.set(true);
        format!("às {h}:{m:02}")
    };
    s = rx!(r"(?i)\b(?:(?:at|by|for|around|until) )?(?:noon|midday)\b").change(&s, |_| clock(12, 0));
    s = rx!(r"(?i)\b(?:(?:at|by|for|around|until) )?midnight\b").change(&s, |_| clock(0, 0));
    if !found.get() {
        let hour = rx!(r"(?i)\b(?:(?:at|by|for|around|until) )?(\d{1,2})(?::(\d\d))? ?(am|pm|a\.m\.|p\.m\.)(?=\W)|\b(?:at|by|around|until) (\d{1,2})(?::(\d\d))?(?: o'?clock)?(?![\d/%]|\.\d)|\b(\d{1,2}):(\d\d)\b");
        let to = hour.caps(&s).and_then(|m| {
            let g = [1, 4, 6].into_iter().find(|g| m.get(*g).is_some())?;
            let n = |i: usize| m.get(i).map_or(Some(0), |x| x.as_str().parse::<i64>().ok());
            let (mut h, min) = (n(g)?, n(g + 1)?);
            if h > 23 || min > 59 {
                return None;
            }
            let (morning, all) = (part == "morning", m.get(0)?);
            let all = all.start()..all.end();
            if g == 1 {
                let pm = group(&m, 3).to_lowercase().starts_with('p');
                h = if pm && h < 12 { h + 12 } else if !pm && h == 12 { 0 } else { h };
            } else if morning && h == 12 {
                h = 0;
            } else if !part.is_empty() && !morning && h < 12 {
                h += 12;
            } else if morning {
                return Some((all, clock(h, min) + " da manhã"));
            }
            Some((all, clock(h, min)))
        });
        if let Some((at, to)) = to {
            s.replace_range(at, &to);
        }
    }
    if !found.get() && !part.is_empty() {
        let at = match part.as_str() {
            "morning" => "9:00 da manhã",
            "afternoon" => "14:00",
            "evening" => "19:00",
            _ => "20:00",
        };
        s = format!("{} às {at} ", s.trim_end());
    }
    let s = rx!(r"(?i)\b(?:the )?day after tomorrow\b").swap(&s, "depois de amanhã");
    let s = rx!(r"(?i)\b(?:by |on )?tomorrow\b").swap(&s, "amanhã");
    let s = rx!(r"(?i)\b(?:by |for )?today\b").swap(&s, "hoje");
    let s = rx!(r"(?i)\b(?:on |by |next |this |for )*(monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b").change(&s, |m| week(group(m, 1)).to_owned());
    let s = rx!(r"(?i)\b(?:on |by |for )?(?:the )?(jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)\.? (\d{1,2})(?:st|nd|rd|th)?\b(?!:)").change(&s, |m| date(group(m, 2), group(m, 1)));
    let s = rx!(r"(?i)\b(?:on |by |for )?(?:the )?(\d{1,2})(?:st|nd|rd|th)? (?:of )?(jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)\b").change(&s, |m| date(group(m, 1), group(m, 2)));
    let s = rx!(r"(?i)\b(?:on |by |for )?(?<!dia )(\d{1,2})/(\d{1,2})\b").change(&s, |m| if month_first() { format!("dia {}/{}", group(m, 2), group(m, 1)) } else { format!("dia {}/{}", group(m, 1), group(m, 2)) });
    let s = rx!(r"(?i)\b(?:on |by |for )?the (\d{1,2})(?:st|nd|rd|th)\b").change(&s, |m| format!("dia {}", group(m, 1)));
    rx!(r" {2,}").swap(&s, " ").trim().to_owned()
}

fn date(day: &str, month: &str) -> String {
    let m = month.to_lowercase();
    let m = MONTHS.split(' ').position(|x| Some(x) == m.get(..3)).map_or(0, |i| i + 1);
    format!("dia {day}/{m}")
}

/// Does this ask for something to be done on the screen?
pub fn acts(text: &str) -> bool {
    let s = clean(text);
    s.contains(' ') && rx!(r"(?i)^(?:open|launch|start|close|quit|click|press|type|scroll|go to|visit|search|google|play|send|reply|fill|download|install|uninstall|copy|paste|move|rename|create|delete|switch|minimize|maximize|sign in|log in|save|upload|find|look for|book|post|follow|add|remove|select|check out|buy|order|message|text|email)\b").hit(&s) && !s.ends_with('?')
}

/// What an AI is told, for someone that reads English.
pub fn system(s: &str) -> String {
    let s = rx!(r"[Ff]ale portugu[eê]s do Brasil").swap(s, "Fale inglês");
    rx!(r"em portugu[eê]s do Brasil").swap(&s, "em inglês") + ORDER
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_form_is_built_and_no_text_breaks_it() {
        assert!(forms().len() > 230);
        for f in forms() {
            let _ = Rx::new(&format!("(?i)^(?:{})$", f.asks));
            assert!(f.says.split('{').skip(1).all(|p| p.split_once('}').is_some_and(|(m, _)| m.len() <= 2)), "{}", f.says);
        }
        for s in ["", "?", "remind me", "remind me at 99:99 to x", "on the 99th of may", "timer for 99999999999999999999 weeks", "every", "é às 5pm ção", "set a timer for ", "{1t}", "remind me to pay {2} at 5"] {
            let _ = (turn(s), time(s), acts(s));
        }
        assert_eq!(turn("remind me to pay {2} at 5").as_deref(), Some("me lembra de pay {2} às 5:00"));
        assert_eq!(["set the volume to 30%", "turn the volume down", "turn off Wi-Fi", "switch bluetooth on", "which games do I have installed?"].map(|s| turn(s).unwrap_or_default()), ["volume em 30", "abaixa o volume", "desliga o Wi-Fi", "liga o bluetooth", "quais jogos tenho instalados"]);
        assert_eq!(["Go ahead.", "undo the files", "you can organize"].map(|s| turn(s).unwrap_or_default()), ["pode fazer", "desfaz os arquivos", "pode organizar"]);
        // What the help shows is understood, just as it is there.
        let help = crate::lang::within(true, || crate::lang::t(crate::chat::texts()[0]));
        let all: Vec<&str> = help.lines().skip(1).filter(|l| !l.contains("AI:") && !l.contains("computer:") && !l.contains("erminal")).filter_map(|l| l.split_once(": ")).flat_map(|l| l.1.split(", ")).collect();
        let lost: Vec<&&str> = all.iter().filter(|s| turn(s).is_none()).collect();
        assert!(all.len() > 20 && lost.is_empty(), "{lost:?}");
        assert!(acts("open steam and show my friends list") && !acts("why is the sky blue?"));
        assert!(system("Fale português do Brasil, curto.").starts_with("Fale inglês, curto."));
    }
}
