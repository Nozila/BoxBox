//! The weather and what money is worth: which address answers, and what is said of its answer. `Web` of src/Brain.cs.
use crate::json::Json;
use crate::talk::{money, say};
pub use rust_decimal::Decimal;
use rust_decimal::RoundingStrategy;

pub const COINS: [&str; 8] = ["USD", "EUR", "GBP", "ARS", "JPY", "CAD", "CHF", "BTC"];
pub const NO_RATE: &str = "O serviço de cotação não respondeu direito. Tente daqui a pouco.";
pub const NO_SKY: &str = "O serviço do tempo não respondeu direito.";

pub fn rate_at(coin: &str) -> String {
    format!("https://economia.awesomeapi.com.br/json/last/{coin}-BRL")
}

/// Rounded as a person rounds, with a comma. `least`: how many digits after it are always there.
fn decimals(v: Decimal, most: u32, least: usize) -> String {
    let s = v.round_dp_with_strategy(most, RoundingStrategy::MidpointAwayFromZero).to_string();
    let (whole, after) = s.split_once('.').unwrap_or((&s, ""));
    let after = after.trim_end_matches('0');
    let after = format!("{after:0<least$}");
    if after.is_empty() { whole.to_owned() } else { format!("{whole},{after}") }
}

/// "1 USD = R$ 5,43. Hoje: +0,3%."
pub fn rate(json: &str, coin: &str, amount: Decimal, from_reais: bool) -> Option<String> {
    // What comes is in reais, whatever the language is.
    crate::lang::within(false, || worth(json, coin, amount, from_reais))
}

fn worth(json: &str, coin: &str, amount: Decimal, from_reais: bool) -> Option<String> {
    let o = Json::read(json)?;
    let o = o.get(&format!("{coin}BRL"))?;
    let read = |n: &str| o.get(n).and_then(Json::str).and_then(|s| s.trim().parse::<Decimal>().ok());
    let bid = read("bid").filter(|b| *b > Decimal::ZERO)?;
    let change = read("pctChange").map_or(String::new(), |m| format!(" Hoje: {}{}%.", if m > Decimal::ZERO { "+" } else { "" }, say(m)));
    let one = format!("1 {coin} = {}.", if bid < Decimal::new(1, 1) { format!("R$ {}", decimals(bid, 4, 4)) } else { money(bid) });
    if from_reais {
        let r = amount.checked_div(bid)?;
        return Some(format!("{} = {} {coin}. {one}", money(amount), if r < Decimal::new(1, 2) { decimals(r, 8, 0) } else { say(r) }));
    }
    Some(if amount == Decimal::ONE { one + &change } else { format!("{} {coin} = {}. {one}", say(amount), money(amount.checked_mul(bid)?)) })
}

/// Only the city goes, and not what comes after it.
pub fn place_at(city: &str) -> String {
    let name: String = city.split(',').next().unwrap_or("").trim().bytes().map(|b| if b.is_ascii_alphanumeric() || b"-_.~".contains(&b) { char::from(b).to_string() } else { format!("%{b:02X}") }).collect();
    format!("https://geocoding-api.open-meteo.com/v1/search?count=1&language=pt&format=json&name={name}")
}

/// Its name and where it is. None inside when there is no such city.
pub fn place(json: &str) -> Option<Option<(String, String)>> {
    let o = Json::read(json)?;
    let Some(p) = o.get("results").and_then(|l| l.list().first()) else { return Some(None) };
    let at = |n: &str| p.get(n).and_then(Json::number).filter(|v| v.abs() <= 180.0).map(|v| ((v * 10_000.0).round() / 10_000.0).to_string());
    Some(Some((p.get("name")?.str()?.to_owned(), format!("latitude={}&longitude={}", at("latitude")?, at("longitude")?))))
}

pub fn days_at(place: &str, days: i64) -> String {
    format!("https://api.open-meteo.com/v1/forecast?{place}&current=temperature_2m,apparent_temperature,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days={days}")
}

fn sky(code: i64) -> &'static str {
    match code {
        0 => "céu limpo",
        1 => "quase sem nuvens",
        2 => "parcialmente nublado",
        3 => "encoberto",
        45 | 48 => "neblina",
        51..=57 => "garoa",
        61 => "chuva fraca",
        63 => "chuva",
        65..=67 => "chuva forte",
        71..=77 | 85 | 86 => "neve",
        80..=82 => "pancadas de chuva",
        95.. => "tempestade",
        _ => "tempo variável",
    }
}

/// The weather day by day, for the AI to talk about.
pub fn days(json: &str, city: &str) -> Option<String> {
    let o = Json::read(json)?;
    let (now, d) = (o.get("current")?, o.get("daily")?);
    let whole = |v: Option<&Json>| v.and_then(Json::number).map_or("?".to_owned(), |v| (v + 0.0).round().to_string().replace("-0", "0"));
    let code = |v: Option<&Json>| sky(v.and_then(Json::number).map_or(-1, |n| n as i64));
    let mut s = format!("{city} agora: {} °C, {}.", whole(now.get("temperature_2m")), code(now.get("weather_code")));
    let of = |n: &str, i: usize| d.get(n).and_then(|l| l.list().get(i));
    for (i, day) in d.get("time")?.list().iter().enumerate() {
        s += &format!("\n{}: {}, {} a {} °C, chuva {}%", day.str()?, code(of("weather_code", i)), whole(of("temperature_2m_min", i)), whole(of("temperature_2m_max", i)), whole(of("precipitation_probability_max", i)));
    }
    Some(s)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_weather_and_the_money() {
        let said = r#"{"current":{"temperature_2m":21.6,"weather_code":3},"daily":{"time":["2026-12-30","2026-12-31"],"weather_code":[61,95],"temperature_2m_max":[28.4,30.5],"temperature_2m_min":[-0.4,18.5],"precipitation_probability_max":[80,null]}}"#;
        assert_eq!(days(said, "Lua Torta").as_deref(), Some("Lua Torta agora: 22 °C, encoberto.\n2026-12-30: chuva fraca, 0 a 28 °C, chuva 80%\n2026-12-31: tempestade, 19 a 31 °C, chuva ?%"));
        assert_eq!((days("{}", "x"), days("<html>", "x")), (None, None));
        let at = place(r#"{"results":[{"name":"São João","latitude":-22.12346,"longitude":-47.5}]}"#);
        assert_eq!(at, Some(Some(("São João".to_owned(), "latitude=-22.1235&longitude=-47.5".to_owned()))));
        assert_eq!((place(r#"{"generationtime_ms":0.5}"#), place("oi")), (Some(None), None));
        assert!(place_at("São João, na rua da Ana").ends_with("name=S%C3%A3o%20Jo%C3%A3o"));
    }
}
