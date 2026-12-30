//! The games that cost nothing for a while, asked from the stores themselves and, for the smaller ones, from a public list: Gifts of
//! src/Gifts.cs. The questions carry nothing about the person. Here is only what is understood; the network is of whoever calls.
use crate::clock::{when, Moment};
use crate::json::Json;
use crate::lang::t;
use crate::page;
use crate::rx::{group, rx};
use crate::tr;
use boxbox_guarda::text::plain;

/// Who is asked, and where.
pub const SHOPS: [(&str, &str); 3] = [
    ("Epic Games", "https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions?locale=pt-BR&country=BR&allowCountries=BR"),
    ("Steam", "https://store.steampowered.com/search/results/?query&start=0&count=50&maxprice=free&specials=1&category1=998&infinite=1&cc=br&l=brazilian"),
    ("GamerPower", "https://www.gamerpower.com/api/giveaways?platform=pc&type=game&sort-by=date"),
];
const FRONT: &str = "https://store.epicgames.com/pt-BR/free-games";

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Gift {
    pub title: String,
    pub shop: String,
    pub link: String,
    pub from: Option<Moment>,
    /// None when the store does not say when it ends.
    pub until: Option<Moment>,
    /// The store itself says so.
    pub official: bool,
    /// It is a code to be used in another store.
    pub key: bool,
}

/// The sentence asks for them.
pub fn asked(what: &str) -> bool {
    let all = plain(what);
    rx!(r"(?:^|\W)(?:jogo|jogos|game|games) (?:\w+ ){0,3}(?:gratis|gratuito|gratuitos|de graca)(?:\W|$)").hit(&all) && !rx!(r"\b(?:nao|sem|anot[ae]r?|lembr[ae]r?|lembrete|instal[ae]r?|baix[ae]r?|jog(?:ar|a|ue)|abr[aei]r?|compr[ae]r?|procur[ae]r?|pesquis[ae]r?)\b").hit(&all)
}

/// Only the pages of the stores, always encrypted. What comes from outside is never trusted with more than that.
fn good(link: &str) -> bool {
    rx!(r"^https://(?:store\.epicgames\.com|store\.steampowered\.com|www\.gamerpower\.com)(?:/[^\s@\\]*)?$").hit(link)
}

fn clean(s: &str) -> String {
    let s = page::plain_text(s);
    let s = rx!(r"[\p{C}\s]+").swap(&s, " ").trim().to_owned();
    if s.chars().count() > 90 { format!("{}…", s.chars().take(90).collect::<String>().trim_end()) } else { s }
}

fn bare(s: &str) -> String {
    plain(s).chars().filter(char::is_ascii_alphanumeric).collect()
}

/// "2026-12-31T16:00:00.000Z", or with a space in the middle.
fn moment(s: &str) -> Option<Moment> {
    let m = rx!(r"^(\d{4})-(\d\d)-(\d\d)[T ](\d\d):(\d\d)(?::(\d\d)(?:\.\d+)?)?Z?$").caps(s.trim())?;
    let n = |i: usize| group(&m, i).parse::<i64>().unwrap_or(0);
    Some(Moment::new(n(1), n(2), n(3), n(4), n(5))?.plus(n(6)))
}

fn at<'j>(j: &'j Json, path: &[&str]) -> Option<&'j Json> {
    path.iter().try_fold(j, |j, p| j.get(p))
}

fn many<'j>(j: &'j Json, path: &[&str]) -> &'j [Json] {
    at(j, path).map(Json::list).unwrap_or_default()
}

/// The list that the store of Epic uses for its own page: what is free now, and what comes next. `zone`: how far the clock of the
/// person is from the one of the world. None: it is not that list.
pub fn epic(json: &str, now: Moment, zone: i64) -> Option<Vec<Gift>> {
    let all = Json::read(json)?;
    let Json::List(all) = at(&all, &["data", "Catalog", "searchStore", "elements"])? else { return None };
    let day = |g: &Gift| g.from.map(|f| f.plus(-zone).midnight());
    let mut l: Vec<Gift> = Vec::new();
    for e in all {
        for kind in ["promotionalOffers", "upcomingPromotionalOffers"] {
            for o in many(e, &["promotions", kind]).iter().flat_map(|g| many(g, &["promotionalOffers"])) {
                let free = at(o, &["discountSetting", "discountPercentage"]).and_then(Json::number) == Some(0.0);
                let (Some(from), Some(until)) = (moment(&o.text("startDate")), moment(&o.text("endDate"))) else { continue };
                let (from, until) = (from.plus(zone), until.plus(zone));
                let title = clean(&e.text("title"));
                if !free || until <= now || title.is_empty() {
                    continue;
                }
                let hidden = from > now && title.to_ascii_lowercase().starts_with("mystery game");
                let more = many(e, &["offerMappings"]).iter().chain(many(e, &["catalogNs", "mappings"])).map(|m| m.text("pageSlug"));
                let slug = std::iter::once(e.text("productSlug")).chain(more).find(|s| !s.is_empty()).unwrap_or_default();
                let slug = slug.strip_suffix("/home").unwrap_or(&slug);
                let link = if !hidden && rx!(r"^[\w-]{2,120}$").hit(slug) { format!("https://store.epicgames.com/pt-BR/p/{slug}") } else { FRONT.to_owned() };
                let g = Gift { title: if hidden { t("Jogo surpresa") } else { title }, shop: "Epic Games".to_owned(), link, from: Some(from), until: Some(until), official: true, key: false };
                if !l.iter().any(|x| bare(&x.title) == bare(&g.title) && day(x) == day(&g)) {
                    l.push(g);
                }
            }
        }
    }
    Some(l)
}

/// The search of Steam, only what is really at 100% off: a game that is always free is not a gift.
pub fn steam(json: &str) -> Option<Vec<Gift>> {
    let html = Json::read(json)?.get("results_html")?.str()?.to_owned();
    let all = rx!(r#"(?s)<a\s[^>]*?data-ds-appid="(\d{1,10})"(.*?)</a>"#).all(&html);
    let one = all.iter().filter_map(|m| {
        let body = group(m, 2);
        let title = rx!(r#"class="title">([^<]+)<"#).caps(body)?;
        let free = body.contains("data-discount=\"100\"") && body.contains("data-price-final=\"0\"");
        free.then(|| Gift { title: clean(group(&title, 1)), shop: "Steam".to_owned(), link: format!("https://store.steampowered.com/app/{}/", group(m, 1)), official: true, ..Gift::default() })
    });
    Some(one.collect())
}

/// A public list kept by people, for the stores that have no list of their own.
pub fn others(json: &str, now: Moment) -> Option<Vec<Gift>> {
    let all = Json::read(json)?;
    let Json::List(all) = all else { return all.get("status").map(|_| Vec::new()) };
    let one = |e: &Json| {
        let title = clean(&e.text("title"));
        let m = rx!(r"(?i)^(.+?)\s*\(([^)]{2,30})\)\s*((?:Steam\s+)?Key\s+)?Giveaway$").caps(&title)?;
        let (status, link) = (e.text("status"), e.text("gamerpower_url"));
        if !e.text("type").eq_ignore_ascii_case("game") || !status.is_empty() && status != "Active" || !good(&link) {
            return None;
        }
        let until = moment(&e.text("end_date")).map(|t| t.midnight().plus(86_399));
        if until.is_some_and(|t| t <= now) {
            return None;
        }
        let shop = if rx!(r"(?i)^itch\.?io$").hit(group(&m, 2)) { "itch.io" } else { group(&m, 2) };
        Some(Gift { title: group(&m, 1).to_owned(), shop: shop.to_owned(), link, until, key: m.get(3).is_some(), ..Gift::default() })
    };
    Some(all.iter().filter_map(one).collect())
}

/// What each one said, in the order of [`SHOPS`]. None: it did not answer, or not with a list.
pub fn says(got: [Option<Vec<Gift>>; 3], now: Moment) -> String {
    if got.iter().all(Option::is_none) {
        return t("As lojas não responderam agora. Tente daqui a pouco.");
    }
    let silent: Vec<&str> = SHOPS.iter().zip(&got).filter(|(_, g)| g.is_none()).map(|(s, _)| s.0).collect();
    let mut l: Vec<Gift> = Vec::new();
    for g in got.into_iter().flatten().flatten().filter(|g| g.from.is_none_or(|f| f <= now)) {
        let (title, shop) = (bare(&g.title), bare(&g.shop));
        let same = |x: &Gift| bare(&x.title) == title && (bare(&x.shop) == shop || bare(&x.shop).starts_with("epic") && shop.starts_with("epic"));
        if !l.iter().any(same) {
            l.push(g);
        }
    }
    let left = |g: &Gift| g.until.map_or(String::new(), |u| if u.seconds() - now.seconds() < 48 * 3600 { tr!("Só até {}.", when(u, now)) } else { tr!("Vai até {}.", when(u, now)) });
    let mut s: Vec<String> = l.iter().filter(|g| g.official).map(|g| [format!("• {}, {}.", g.title, g.shop), left(g), g.link.clone()].join(" ").replace("  ", " ")).collect();
    if s.is_empty() && !silent.iter().any(|s| *s != SHOPS[2].0) {
        s.push(t("Nenhum jogo grátis para resgatar na Epic nem na Steam agora."));
    }
    s.extend(silent.iter().filter(|s| **s != SHOPS[2].0).map(|who| tr!("{} não respondeu agora.", who)));
    let rest: Vec<&Gift> = l.iter().filter(|g| !g.official).collect();
    if !rest.is_empty() {
        s.push(t("Em outras lojas:"));
        s.extend(rest.iter().take(8).map(|g| format!("• {}, {}. {}", g.title, g.shop, g.link)));
    }
    s.join("\n")
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_what_the_stores_said_is_told() {
        let now = Moment::new(2026, 12, 30, 18, 0).expect("a day");
        let gift = |title: &str, shop: &str, official: bool, until: Option<Moment>| Gift { title: title.to_owned(), shop: shop.to_owned(), link: "https://store.steampowered.com/".to_owned(), official, until, ..Gift::default() };
        let epic = vec![gift("Lua Torta", "Epic Games", true, Some(now.plus(19 * 3600))), Gift { from: Some(now.plus(60)), ..gift("Depois", "Epic Games", true, None) }];
        let other = vec![gift("Lua torta", "Epic Games Store", false, None), gift("Barco", "GOG", false, None)];
        let says_ = says([Some(epic), None, Some(other)], now);
        assert_eq!(says_, "• Lua Torta, Epic Games. Só até amanhã às 13:00. https://store.steampowered.com/\nSteam não respondeu agora.\nEm outras lojas:\n• Barco, GOG. https://store.steampowered.com/");
        assert!(says([None, None, None], now).starts_with("As lojas não responderam"));
        assert_eq!(says([Some(Vec::new()), Some(Vec::new()), None], now), "Nenhum jogo grátis para resgatar na Epic nem na Steam agora.");
    }

    #[test]
    fn only_the_stores_and_only_when_asked() {
        for bad in ["http://store.steampowered.com/app/1/", "https://store.steampowered.com.exemplo.com/", "https://a@store.steampowered.com/", "file:///c:/x.exe", "https://store.steampowered.com:444/", ""] {
            assert!(!good(bad), "{bad}");
        }
        assert!(good(FRONT) && epic("{}", Moment::since(0), 0).is_none() && steam("[]").is_none() && others("<html>", Moment::since(0)).is_none());
        for yes in ["quais jogos estão de graça?", "jogos grátis", "tem algum jogo grátis hoje?"] {
            assert!(asked(yes), "{yes}");
        }
        for no in ["instala um jogo grátis", "me lembra dos jogos grátis", "joga um jogo gratuito", "o jogo é bom", "anota jogo de graça"] {
            assert!(!asked(no), "{no}");
        }
    }
}
