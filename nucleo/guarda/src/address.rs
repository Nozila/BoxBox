//! Addresses, read by hand. In doubt there is no address, and what has no address is not opened. Where a browser would
//! understand something that .NET leaves as it is (wide letters, invisible characters, "%65" for "e"), it is read like the
//! browser reads it, so this is never softer than the C#.
use crate::text::{clear, units, visible};
use unicode_normalization::UnicodeNormalization;

#[derive(Debug, PartialEq, Eq)]
pub struct Address {
    pub host: String,
    pub path: String,
    /// With its "?", empty when there is none.
    pub query: String,
}

/// "https" of "https://a.com", in small letters.
fn scheme(u: &str) -> Option<(String, &str)> {
    let (s, rest) = u.split_once("://")?;
    let letters = !s.is_empty() && s.bytes().all(|b| b.is_ascii_alphabetic());
    letters.then(|| (s.to_ascii_lowercase(), rest))
}

impl Address {
    /// The scheme can be left out, as people do.
    pub fn read(u: &str) -> Option<Address> {
        let u = u.trim();
        let rest = scheme(u).map_or(u, |(_, rest)| rest);
        let end = rest.find(['/', '?', '#']).unwrap_or(rest.len());
        let (who, rest) = rest.split_at(end);
        // A browser takes "\" for "/", so what comes after it is not where it goes.
        if who.contains('\\') {
            return None;
        }
        let place = match who.split_once('@') {
            Some((_, p)) if p.contains('@') => return None,
            Some((_, p)) => p,
            None => who,
        };
        let host = host_of(place)?;
        let rest = rest.split('#').next().unwrap_or("");
        let (path, query) = rest.split_at(rest.find('?').unwrap_or(rest.len()));
        Some(Address {
            host,
            path: path.to_owned(),
            query: query.to_owned(),
        })
    }

    /// How long the query is on the way out, where a space takes three characters.
    pub fn query_size(&self) -> usize {
        let plain = |c: char| c.is_ascii_alphanumeric() || "-_.~!*'();:@&=+$,/?[]%".contains(c);
        let size = |c: char| if plain(c) { 1 } else { 3 * c.len_utf8() };
        self.query.chars().map(size).sum()
    }

    /// Everything that goes to the site, as a person reads it.
    pub fn sent(&self) -> String {
        let path = if self.path.is_empty() { "/" } else { &self.path };
        decode(&format!("{path}{}", self.query))
    }
}

/// The name of the site, or None when it does not look like one.
fn host_of(place: &str) -> Option<String> {
    if let Some(six) = place.strip_prefix('[') {
        let (inside, port) = six.split_once(']')?;
        let good = inside.contains(':') && inside.bytes().all(|b| b.is_ascii_hexdigit() || b == b':' || b == b'.');
        return (good && port_ok(port)).then(|| format!("[{}]", inside.to_ascii_lowercase()));
    }
    let at = place.find(':').unwrap_or(place.len());
    let (name, port) = place.split_at(at);
    let folded: String = visible(name).nfkc().collect::<String>().replace('\u{3002}', ".").to_lowercase();
    let folded = if folded.contains("xn--") { clear(&spelled(&folded)) } else { folded };
    let part = |p: &str| !p.is_empty() && p.chars().all(|c| c.is_alphanumeric() || c == '-' || c == '_' || is_mark(c));
    let good = folded.strip_suffix('.').unwrap_or(&folded).split('.').all(part);
    (good && port_ok(port) && units(&folded) < 256).then_some(folded)
}

/// "xn--po-sia.com" is how "pão.com" travels. A name that does not make sense stays as it came.
fn spelled(name: &str) -> String {
    let part = |p: &str| p.strip_prefix("xn--").and_then(letters).unwrap_or_else(|| p.to_owned());
    name.split('.').map(part).collect::<Vec<_>>().join(".")
}

/// The letters of one part of such a name, as RFC 3492 tells.
fn letters(part: &str) -> Option<String> {
    let (plain, tail) = part.rsplit_once('-').unwrap_or(("", part));
    let mut out: Vec<char> = plain.chars().collect();
    let (mut n, mut i, mut bias, mut first) = (128u32, 0u32, 72u32, true);
    let mut digits = tail.bytes().peekable();
    while digits.peek().is_some() {
        let (old, mut weight, mut k) = (i, 1u32, 36u32);
        loop {
            let d = match digits.next()? {
                c @ b'a'..=b'z' => u32::from(c - b'a'),
                c @ b'0'..=b'9' => u32::from(c - b'0') + 26,
                _ => return None,
            };
            i = i.checked_add(d.checked_mul(weight)?)?;
            let t = k.saturating_sub(bias).clamp(1, 26);
            if d < t {
                break;
            }
            weight = weight.checked_mul(36 - t)?;
            k += 36;
        }
        let size = u32::try_from(out.len()).ok()? + 1;
        let mut delta = (i - old) / if first { 700 } else { 2 };
        delta += delta / size;
        bias = 0;
        while delta > 455 {
            delta /= 35;
            bias += 36;
        }
        bias += 36 * delta / (delta + 38);
        first = false;
        n = n.checked_add(i / size)?;
        i %= size;
        out.insert(i as usize, char::from_u32(n)?);
        i += 1;
    }
    Some(out.into_iter().collect())
}

fn is_mark(c: char) -> bool {
    unicode_normalization::char::is_combining_mark(c)
}

/// "" or ":443".
fn port_ok(port: &str) -> bool {
    match port.strip_prefix(':') {
        None => port.is_empty(),
        Some("") => true,
        Some(n) => n.bytes().all(|b| b.is_ascii_digit()) && n.parse::<u16>().is_ok(),
    }
}

/// The site an address goes to, or "" when it is not one: `Guard.Host`.
pub fn host(u: &str) -> String {
    Address::read(u).map_or_else(String::new, |a| a.host)
}

/// "mail.google.com" is "google.com", "www.loja.com.br" is "loja.com.br": `Guard.Site`.
pub fn site(host: &str) -> String {
    let p: Vec<&str> = host.split('.').collect();
    let country = p.len() > 2 && units(p[p.len() - 1]) == 2 && units(p[p.len() - 2]) <= 3;
    let n = if country { 3 } else { 2 };
    if p.len() <= n {
        host.replace("www.", "")
    } else {
        p[p.len() - n..].join(".")
    }
}

/// "%C3%A9" becomes "é". What is not text stays as it came: `Uri.UnescapeDataString`.
pub fn decode(s: &str) -> String {
    let b = s.as_bytes();
    let hex = |i: usize| b.get(i).and_then(|&c| char::from(c).to_digit(16));
    let (mut out, mut i) = (String::with_capacity(s.len()), 0);
    while i < b.len() {
        let mut run = Vec::new();
        while b.get(i + 3 * run.len()) == Some(&b'%') {
            let at = i + 3 * run.len();
            match (hex(at + 1), hex(at + 2)) {
                (Some(h), Some(l)) => run.push((h * 16 + l) as u8),
                _ => break,
            }
        }
        if run.is_empty() {
            let c = s[i..].chars().next().unwrap_or('\u{FFFD}');
            out.push(c);
            i += c.len_utf8();
            continue;
        }
        i += 3 * run.len();
        for piece in run.utf8_chunks() {
            out.push_str(piece.valid());
            for x in piece.invalid() {
                out.push_str(&format!("%{x:02X}"));
            }
        }
    }
    out
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Written so that the C# does not see where they go. Here they are what the browser would open.
    #[test]
    fn hidden_names_are_read_like_a_browser_reads_them() {
        for u in [
            "https://nu\u{AD}bank.com.br/",
            "https://ｎubank.com.br/",
            "https://nubank。com。br/",
            "https://a@nubank.com.br:443/x",
            "NUBANK.com.br",
        ] {
            assert_eq!(host(u), "nubank.com.br", "{u}");
        }
    }

    /// Each one was made with the "punycode" of Python.
    #[test]
    fn names_that_travel_written_another_way() {
        assert_eq!(host("https://xn--po-sia.com/x"), "pão.com");
        assert_eq!(host("https://xn--bcher-kva.com"), "bücher.com");
        assert_eq!(host("https://www.xn--pypal-4ve.com"), "www.paypal.com", "a Cyrillic letter in the middle");
        assert_eq!(letters("fiqs8s").as_deref(), Some("中国"));
        assert_eq!((letters("a!"), letters("99999999")), (None, None));
    }

    #[test]
    fn in_doubt_there_is_no_address() {
        for u in [
            "",
            "https:///a.com",
            "https://a.com\\@b.com",
            "https://a%6e.com",
            "https://a .com",
            "https://a..com",
            "https://a.com:99999",
            "https://a.com:x",
            "https://a:b@c@d.com",
            "https://?x",
            "about:blank",
            "https://[a]/",
            "https://.",
        ] {
            assert_eq!(Address::read(u), None, "{u}");
        }
    }

    #[test]
    fn what_is_sent_is_read_whole() {
        let a = Address::read("https://a.com/x%20y?q=%C3%A9&b=%zz%FF#frag").expect("an address");
        assert_eq!(a.sent(), "/x y?q=é&b=%zz%FF");
        assert_eq!(Address::read("https://a.com?q=é b").map(|a| a.query_size()), Some(13));
        assert_eq!(decode("100%"), "100%");
    }
}
