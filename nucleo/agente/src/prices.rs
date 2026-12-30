//! What a game costs, the wish list of Steam and the achievements: `Wishes` of src/Wishes.cs, `Feats` of src/Folio.cs and the questions
//! of src/Orders.cs. Only looking: nothing is bought, added or taken, and nobody signs in. The number of the account goes to Steam only
//! when the person asks for that list.
use crate::chat::MONTHS;
use crate::clock::{Moment, MONTHS_EN};
use crate::diary::{map, text};
use crate::json::Json;
use crate::lang::{en, t};
use crate::rx::{group, rx};
use crate::stores::{clean, which, Game};
use crate::talk::{is_in, list, prefix};
use crate::tr;
use boxbox_guarda::text::{plain, words};

pub(crate) const SILENT: &str = "A Steam não respondeu. Veja a internet e tente de novo.";
/// How many wishes are followed, and how many go in one question.
const MOST: usize = 400;
const PAGE: usize = 50;
/// The first number that Steam gives to a person.
const FIRST: u64 = 76_561_197_960_265_728;

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Ask {
    Price(String),
    /// The wish list, of this account when it was said.
    Wishes(Option<String>),
    /// The achievements of a game.
    Won(String),
}

/// Gets a text of the internet. None when it did not come.
pub type Gets<'a> = &'a dyn Fn(&str) -> Option<String>;

pub fn asked(what: &str) -> Option<Ask> {
    let all = format!(" {} ", words(what).join(" "));
    if let Some(m) = rx!("^ (?:quantas conquistas (?:eu )?(?:tenho|ja tenho|fiz|peguei|faltam) (?:no|na|em|do|da)|(?:minhas )?conquistas (?:do|da|no|na)) (?:jogo )?(.+) $").caps(&all) {
        return Some(Ask::Won(group(&m, 1).to_owned()));
    }
    if let Some(m) = rx!("^ (?:quanto (?:custa|ta custando|esta custando|ta|esta)|(?:qual (?:e )?)?o? ?preco (?:do|da|de)|preco (?:do|da)) (?:o |a )?(jogo )?(.+?)( na steam)? $").caps(&all).filter(|m| m.get(1).is_some() || m.get(3).is_some()) {
        return Some(Ask::Price(group(&m, 2).to_owned()));
    }
    if all.contains(" lista de desejos ") && !rx!(" (?:adiciona|adicione|coloca|poe|bota|tira|remove|abre|abrir|entra|anota|lembra) ").hit(&all) {
        let of = rx!(" lista de desejos (?:d[aeo] )?(?:conta )?(?:d[aeo] )?(.+) $").caps(&all).map(|m| group(&m, 1).to_owned());
        return Some(Ask::Wishes(of.filter(|w| !is_in(w, "steam agora hoje conta"))));
    }
    None
}

// ---- the account

/// The people that signed in to Steam here: the name of each one, and the number of the account.
pub fn accounts(text: &str) -> Vec<(String, String)> {
    let mut l: Vec<(String, String)> = Vec::new();
    let mut open: Option<String> = None;
    for m in rx!(r#""(7656\d{13})"\s*\{|"PersonaName"\s+"((?:[^"\\]|\\.)*)""#).all(text) {
        if m.get(1).is_some() {
            open = Some(group(&m, 1).to_owned());
        } else if let Some(id) = open.take() {
            l.push((rx!(r"\\(.)").change(group(&m, 2), |c| group(c, 1).to_owned()), id));
        }
    }
    // Two with the same name are told apart by the end of the number.
    let twin = |n: &str| l.iter().filter(|a| a.0 == n).count() > 1;
    l.iter().map(|(n, id)| (if twin(n) { format!("{n} ({})", &id[id.len() - 4..]) } else { n.clone() }, id.clone())).collect()
}

/// Who a folder of Steam is of.
pub fn who(folder: &str, people: &[(String, String)]) -> String {
    let id = folder.parse::<u64>().ok().and_then(|n| n.checked_add(FIRST)).map(|n| n.to_string());
    people.iter().find(|p| Some(&p.1) == id.as_ref()).map_or_else(|| tr!("Conta {}", folder), |p| p.0.clone())
}

// ---- the wishes

#[derive(Debug, Clone, Default, PartialEq)]
pub struct Wish {
    pub app: String,
    pub name: String,
    pub price: String,
    pub before: String,
    pub cut: i64,
    pub ends: Option<Moment>,
    pub out: Option<Moment>,
    pub free: bool,
    pub rank: i64,
}

fn number(j: Option<&Json>) -> i64 {
    match j {
        Some(Json::Number(n)) if n.fract() == 0.0 && n.abs() < 9e15 => *n as i64,
        Some(Json::Text(s) | Json::Long(s)) => s.trim().parse().unwrap_or(0),
        _ => 0,
    }
}

fn app(j: Option<&Json>) -> Option<String> {
    let n = number(j);
    (n > 0 && n < 10_000_000_000).then(|| n.to_string())
}

/// `zone`: seconds from the hour of the world to the one of here.
fn moment(j: Option<&Json>, zone: i64) -> Option<Moment> {
    let n = number(j);
    (n > 0 && n <= 4_102_444_800).then(|| Moment::since(n + zone))
}

fn wanted(json: &str) -> Vec<Wish> {
    let mut l: Vec<Wish> = Vec::new();
    let all = Json::read(json);
    for x in all.as_ref().and_then(|a| a.get("response")?.get("items")).map_or(&[][..], Json::list) {
        if let Some(app) = app(x.get("appid")).filter(|a| l.len() < MOST && !l.iter().any(|y| y.app == *a)) {
            l.push(Wish { app, rank: number(x.get("priority")).min(100_000), ..Wish::default() });
        }
    }
    l
}

/// Fills the name and the price of the ones that came in the answer, and says how many.
fn priced(json: &str, l: &mut [Wish], now: Moment, zone: i64) -> usize {
    let mut n = 0;
    let all = Json::read(json);
    for x in all.as_ref().and_then(|a| a.get("response")?.get("store_items")).map_or(&[][..], Json::list) {
        let name = clean(&x.text("name"));
        let Some(o) = app(x.get("appid")).and_then(|a| l.iter_mut().find(|o| o.app == a)).filter(|_| !name.is_empty()) else { continue };
        let p = x.get("best_purchase_option");
        let said = |k: &str| p.map_or(String::new(), |p| p.text(k));
        prefix(&name, 90).clone_into(&mut o.name);
        o.free = x.flag("is_free") == Some(true);
        (o.price, o.before) = (said("formatted_final_price"), said("formatted_original_price"));
        o.cut = number(p.and_then(|p| p.get("discount_pct"))).clamp(0, 100);
        o.ends = p.and_then(|p| p.get("active_discounts")).map_or(&[][..], Json::list).iter().filter_map(|d| moment(d.get("discount_end_date"), zone)).next_back();
        o.out = moment(x.get("release").and_then(|r| r.get("steam_release_date")), zone).filter(|d| *d > now);
        n += 1;
    }
    n
}

fn escaped(s: &str) -> String {
    s.bytes().map(|b| if b.is_ascii_alphanumeric() || b"-_.~".contains(&b) { char::from(b).to_string() } else { format!("%{b:02X}") }).collect()
}

fn speech() -> &'static str {
    if en() { "english" } else { "brazilian" }
}

/// `land`: "br", where the person is, that rules the money.
fn at(apps: &[&str], land: &str) -> String {
    let ids: Vec<String> = apps.iter().map(|a| format!("{{\"appid\":{a}}}")).collect();
    let ask = format!("{{\"ids\":[{}],\"context\":{{\"language\":\"{}\",\"country_code\":\"{}\"}},\"data_request\":{{\"include_release\":true}}}}", ids.join(","), speech(), land.to_uppercase());
    format!("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json={}", escaped(&ask))
}

fn day(d: Moment, year: bool) -> String {
    let (y, m, on) = d.date();
    let m = usize::try_from(m - 1).unwrap_or(0) % 12;
    match (en(), year) {
        (true, true) => format!("{} {on}, {y}", MONTHS_EN[m]),
        (true, false) => format!("{} {on}", MONTHS_EN[m]),
        (false, true) => format!("{on} de {} de {y}", MONTHS[m]),
        (false, false) => format!("{on} de {}", MONTHS[m]),
    }
}

/// "R$ 18,49, 75% a menos que R$ 73,99, até 2 de janeiro".
fn told(o: &Wish, now: Moment) -> String {
    if let Some(from) = o.out.filter(|d| *d > now) {
        return tr!("Sai em {}", day(from, true));
    }
    if o.free {
        return t("Gratuito");
    }
    if o.price.is_empty() {
        return t("Sem preço na loja");
    }
    if o.cut == 0 {
        return o.price.clone();
    }
    let until = o.ends.filter(|d| *d > now).map_or(String::new(), |d| tr!(", até §until{}", day(d, false)));
    tr!("{}, {}% a menos que {}{}", o.price, o.cut, o.before, until)
}

/// The price of one game by its name. The search of the store is only believed when the name is really the one that was said.
pub fn cost(name: &str, land: &str, now: Moment, zone: i64, get: Gets) -> String {
    let bare = |s: &str| rx!(r"[^a-z0-9]+").swap(&plain(s), " ").trim().to_owned();
    let Some(json) = get(&format!("https://store.steampowered.com/api/storesearch/?term={}&cc={land}&l={}", escaped(name), speech())) else { return t(SILENT) };
    let (found, want) = (Json::read(&json), bare(name));
    let (mut best, mut score) = (None, 0);
    for x in found.as_ref().and_then(|f| f.get("items")).map_or(&[][..], Json::list) {
        let n = clean(&x.text("name"));
        let b = bare(&n);
        let s = if b == want {
            3
        } else if b.starts_with(&format!("{want} ")) {
            2
        } else {
            i32::from(format!(" {b} ").contains(&format!(" {want} ")))
        };
        if let Some(app) = app(x.get("id")).filter(|_| !n.is_empty() && s > score) {
            (best, score) = (Some(Wish { app, name: n, ..Wish::default() }), s);
        }
    }
    let Some(o) = best else { return tr!("Não achei esse jogo na Steam: {}.", name) };
    let mut l = [o];
    let json = get(&at(&[&l[0].app], land)).unwrap_or_default();
    if priced(&json, &mut l, now, zone) == 0 { t(SILENT) } else { tr!("{}, na Steam: {}.", l[0].name, told(&l[0], now)) }
}

/// The list as it is in desejos.json, the same file of the program with the window.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Wishes {
    pub account: String,
    pub time: Option<Moment>,
    pub list: Vec<Wish>,
}

impl Wishes {
    pub fn read(text: &str) -> Wishes {
        let Some(j) = Json::read(text.trim_start_matches('\u{feff}')) else { return Wishes::default() };
        let stamp = |x: &Json, k: &str| Moment::stamped(&x.text(k));
        let one = |x: &Json| Wish { app: app(Some(&Json::Text(x.text("App")))).unwrap_or_default(), name: x.text("Name"), price: x.text("Price"), before: x.text("Before"), cut: number(x.get("Cut")), ends: stamp(x, "Ends"), out: stamp(x, "Out"), free: x.flag("Free") == Some(true), rank: number(x.get("Rank")) };
        let list = j.get("List").map_or(&[][..], Json::list).iter().map(one).filter(|o| !o.app.is_empty() && !o.name.is_empty()).collect();
        Wishes { account: j.text("Account"), time: stamp(&j, "Time"), list }
    }

    pub fn write(&self) -> String {
        let stamp = |d: Option<Moment>| d.map_or(Json::Null, |d| Json::Text(d.stamp()));
        let some = |s: &str| if s.is_empty() { Json::Null } else { text(s) };
        let one = |o: &Wish| map([("App", text(&o.app)), ("Name", text(&o.name)), ("Price", some(&o.price)), ("Before", some(&o.before)), ("Cut", Json::Number(o.cut as f64)), ("Ends", stamp(o.ends)), ("Out", stamp(o.out)), ("Free", Json::Bool(o.free)), ("Link", Json::Null), ("Rank", Json::Number(o.rank as f64))]);
        map([("Account", text(&self.account)), ("Time", stamp(self.time)), ("List", Json::List(self.list.iter().map(one).collect()))]).write()
    }

    /// More than an hour.
    pub fn old(&self, now: Moment) -> bool {
        self.time.is_none_or(|t| t > now || now.seconds() - t.seconds() >= 3600)
    }

    /// Asks Steam. An error is why it did not work.
    pub fn fresh(account: &str, land: &str, now: Moment, zone: i64, get: Gets) -> Result<Wishes, String> {
        if !rx!(r"^7656\d{13}$").hit(account) {
            return Err(t("Não achei essa conta."));
        }
        let mut l = wanted(&get(&format!("https://api.steampowered.com/IWishlistService/GetWishlist/v1/?steamid={account}")).ok_or_else(|| t(SILENT))?);
        if l.is_empty() {
            return Err(t("A Steam não mostrou nenhum jogo. A lista está vazia ou o perfil é privado. Em Privacidade, na Steam, os detalhes dos jogos precisam estar públicos."));
        }
        let mut got = 0;
        for some in l.chunks_mut(PAGE) {
            let apps: Vec<&str> = some.iter().map(|o| o.app.as_str()).collect();
            let json = get(&at(&apps, land)).ok_or_else(|| t(SILENT))?;
            got += priced(&json, some, now, zone);
        }
        if got == 0 {
            return Err(t(SILENT));
        }
        l.retain(|o| !o.name.is_empty());
        // The bigger discount first, then the order that the person gave them.
        l.sort_by_key(|o| (-o.cut, if o.rank == 0 { i64::MAX } else { o.rank }));
        Ok(Wishes { account: account.to_owned(), time: Some(now), list: l })
    }

    /// `late`: Steam did not answer now.
    pub fn says(&self, now: Moment, late: bool) -> String {
        let cut: Vec<&Wish> = self.list.iter().filter(|o| o.cut > 0).collect();
        let some = cut.iter().take(4).map(|o| format!("{}, {}", o.name, told(o, now))).collect::<Vec<_>>().join("; ");
        let s = match cut.len() {
            0 => tr!("Nenhum dos {} jogos da sua lista está com desconto.", self.list.len()),
            1 => tr!("Um jogo da sua lista está com desconto: {}.", some),
            n => tr!("{} jogos da sua lista estão com desconto: {}.", n, some),
        };
        s + &if late { t(" A Steam não respondeu agora. Isto é da última vez.") } else { String::new() }
    }
}

/// Which account the wishes are of: the one that was said, the one of before, or the only one of this computer. An error is the question.
pub fn whose(said: Option<&str>, before: &str, people: &[(String, String)]) -> Result<String, String> {
    if let Some(name) = said {
        let flat = |s: &str| format!(" {} ", words(s).join(" "));
        let l: Vec<_> = people.iter().filter(|p| flat(&p.0).contains(&flat(name))).collect();
        if let [one] = l[..] {
            return Ok(one.1.clone());
        }
    } else if !before.is_empty() {
        return Ok(before.to_owned());
    } else if let [one] = people {
        return Ok(one.1.clone());
    }
    if people.is_empty() {
        return Err(t("Não achei uma conta da Steam neste computador."));
    }
    let names: Vec<String> = people.iter().map(|p| p.0.clone()).collect();
    Err(tr!("Qual conta da Steam? {}. Diga assim: lista de desejos da conta {}.", list(&names), names[0]))
}

// ---- the achievements

/// How many of how many, from what Steam keeps of the page of a game. None when it is not there.
pub fn feats(json: &str) -> Option<(i64, i64)> {
    let all = Json::read(json)?;
    let d = all.list().iter().find_map(|p| match p.list() {
        [name, what, ..] if name.str() == Some("achievements") => what.get("data"),
        _ => None,
    })?;
    let (got, of) = (number(d.get("nAchieved")), number(d.get("nTotal")));
    (of > 0 && (0..=of).contains(&got)).then_some((got, of))
}

/// The name of an account, how many it has, and how many there are.
pub type Has = (String, i64, i64);

/// `kept`: what each account has of a game of Steam, with its name. None when it is not clear which game it is.
pub fn won(said: &str, games: &[Game], kept: &dyn Fn(&str) -> Vec<Has>) -> Option<String> {
    let [g] = which(said, games)[..] else { return None };
    if g.source != "Steam" {
        return Some(tr!("{}: as conquistas da {} não ficam em um arquivo aberto neste disco.", g.name, g.source));
    }
    let mut l = kept(&g.app);
    l.sort_by_key(|x| -x.1);
    if l.is_empty() {
        return Some(tr!("A Steam ainda não guardou as conquistas de {} neste disco. Ela guarda quando a página do jogo é aberta nela.", g.name));
    }
    let each: Vec<String> = l.iter().map(|(who, got, of)| tr!("{} de {}", got, of) + &if l.len() > 1 { format!(" ({who})") } else { String::new() }).collect();
    Some(format!("{}: {}.", g.name, each.join("; ")))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn now() -> Moment {
        Moment::new(2026, 12, 30, 9, 0).expect("a day")
    }

    #[test]
    fn the_wishes_are_kept_as_the_other_program_keeps_them() {
        let get = |url: &str| -> Option<String> {
            assert!(url.starts_with("https://api.steampowered.com/"), "{url}");
            Some(if url.contains("GetWishlist") { r#"{"response":{"items":[{"appid":10,"priority":2},{"appid":20,"priority":1},{"appid":20},{"appid":"x"}]}}"# } else { r#"{"response":{"store_items":[{"appid":10,"name":"Lua Torta™","best_purchase_option":{"formatted_final_price":"R$ 18,49","formatted_original_price":"R$ 73,99","discount_pct":75,"active_discounts":[{"discount_end_date":1767355200}]}},{"appid":20,"name":"Maré","is_free":true}]}}"# }.to_owned())
        };
        let w = Wishes::fresh("76561197960265729", "br", now(), 0, &get).expect("it came");
        assert_eq!(Wishes::read(&w.write()), w);
        assert_eq!((w.list[0].name.as_str(), w.old(now()), w.old(now().plus(3600))), ("Lua Torta", false, true));
        assert_eq!(w.says(now(), true), "Um jogo da sua lista está com desconto: Lua Torta, R$ 18,49, 75% a menos que R$ 73,99. A Steam não respondeu agora. Isto é da última vez.");
        assert!(Wishes::fresh("1", "br", now(), 0, &get).is_err() && Wishes::fresh("76561197960265729", "br", now(), 0, &|_| None) == Err(SILENT.to_owned()));
        assert_eq!(Wishes::read("{quebrado"), Wishes::default());
    }

    #[test]
    fn the_account_is_never_guessed() {
        let people = accounts("\"users\"\n{\n\"76561197960265729\"\n{\n\"AccountName\" \"lia\"\n\"PersonaName\" \"Lia \\\"Lua\\\"\"\n}\n\"76561197960265730\"\n{\n\"PersonaName\" \"Bia\"\n}\n}");
        assert_eq!(people, [("Lia \"Lua\"".to_owned(), "76561197960265729".to_owned()), ("Bia".to_owned(), "76561197960265730".to_owned())]);
        assert_eq!(whose(Some("bia"), "", &people).as_deref(), Ok("76561197960265730"));
        assert!(whose(None, "", &people).is_err_and(|e| e.starts_with("Qual conta da Steam? Lia \"Lua\" e Bia.")) && whose(Some("ana"), "", &people).is_err() && whose(None, "", &[]).is_err());
        assert_eq!((whose(None, "7", &people), whose(None, "", &people[1..])), (Ok("7".to_owned()), Ok("76561197960265730".to_owned())));
        assert_eq!((who("2", &people), who("9", &people)), ("Bia".to_owned(), "Conta 9".to_owned()));
        assert_eq!((asked("lista de desejos da conta Bia"), asked("minha lista de desejos"), asked("põe café na lista de desejos")), (Some(Ask::Wishes(Some("bia".to_owned()))), Some(Ask::Wishes(None)), None));
    }

    #[test]
    fn the_achievements_of_each_account() {
        let games = [Game { name: "Lua Torta".to_owned(), source: "Steam".to_owned(), app: "10".to_owned(), ..Game::default() }, Game { name: "Ilha".to_owned(), source: "Epic".to_owned(), app: "i".to_owned(), ..Game::default() }];
        let one = feats(r#"[["achievements",{"data":{"nAchieved":12,"nTotal":40}}]]"#);
        assert_eq!((one, feats("[]"), feats(r#"[["achievements",{"data":{"nAchieved":50,"nTotal":40}}]]"#)), (Some((12, 40)), None, None));
        let kept = |_: &str| vec![("Bia".to_owned(), 3, 40), ("Lia".to_owned(), 12, 40)];
        assert_eq!(won("lua torta", &games, &kept).as_deref(), Some("Lua Torta: 12 de 40 (Lia); 3 de 40 (Bia)."));
        assert!(won("ilha", &games, &kept).is_some_and(|s| s.starts_with("Ilha: as conquistas da Epic não")) && won("nada", &games, &kept).is_none() && won("lua torta", &games, &|_| Vec::new()).is_some_and(|s| s.starts_with("A Steam ainda não guardou")));
    }
}
