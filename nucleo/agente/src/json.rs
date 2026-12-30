//! The little of JSON that this needs: to read what an AI, the engine or a system answers, and to write a text inside a
//! question. What is not JSON is None, and never a guess.

#[derive(Debug, Clone, PartialEq)]
pub enum Json {
    Null,
    Bool(bool),
    Number(f64),
    /// A number with more digits than the one above can hold. It only goes back to where it came from as it was.
    Long(String),
    Text(String),
    List(Vec<Json>),
    Map(Vec<(String, Json)>),
}

/// How many lists inside lists are followed. What comes from outside cannot fill the stack.
const DEEP: usize = 64;

impl Json {
    pub fn read(text: &str) -> Option<Json> {
        let mut r = Reader { text, at: 0 };
        let v = r.value(0)?;
        r.blank();
        (r.at == text.len()).then_some(v)
    }

    /// What an AI answers: without what it thought first, and without the marks of a piece of code around it.
    pub fn said(text: &str) -> Option<Json> {
        let text = text.rsplit("</think>").next().unwrap_or(text).trim();
        let text = text.strip_prefix("```json").or_else(|| text.strip_prefix("```")).unwrap_or(text);
        Json::read(text.strip_suffix("```").unwrap_or(text))
    }

    pub fn get(&self, name: &str) -> Option<&Json> {
        match self {
            Json::Map(l) => l.iter().rev().find(|(n, _)| n == name).map(|(_, v)| v),
            _ => None,
        }
    }

    /// The things of a list; nothing when it is something else.
    pub fn list(&self) -> &[Json] {
        match self {
            Json::List(l) => l,
            _ => &[],
        }
    }

    pub fn str(&self) -> Option<&str> {
        match self {
            Json::Text(s) => Some(s),
            _ => None,
        }
    }

    pub fn number(&self) -> Option<f64> {
        match self {
            Json::Number(n) => Some(*n),
            Json::Long(n) => n.parse().ok(),
            _ => None,
        }
    }

    /// As it goes in a file.
    pub fn write(&self) -> String {
        match self {
            Json::Null => "null".to_owned(),
            Json::Bool(b) => b.to_string(),
            Json::Number(n) => n.to_string(),
            Json::Long(n) => n.clone(),
            Json::Text(s) => quoted(s),
            Json::List(l) => format!("[{}]", l.iter().map(Json::write).collect::<Vec<_>>().join(",")),
            Json::Map(l) => format!("{{{}}}", l.iter().map(|(n, v)| format!("{}:{}", quoted(n), v.write())).collect::<Vec<_>>().join(",")),
        }
    }

    /// Puts this in the place of what the field had. Whatever else is there stays as it was.
    pub fn put(&mut self, name: &str, value: Json) {
        if let Json::Map(l) = self {
            match l.iter_mut().rev().find(|(n, _)| n == name) {
                Some((_, v)) => *v = value,
                None => l.push((name.to_owned(), value)),
            }
        }
    }

    /// The list of a field, to be changed. One that is not there, or is something else, is made.
    pub fn list_mut(&mut self, name: &str) -> &mut Vec<Json> {
        if !matches!(self, Json::Map(_)) {
            *self = Json::Map(Vec::new());
        }
        if !matches!(self.get(name), Some(Json::List(_))) {
            self.put(name, Json::List(Vec::new()));
        }
        match self {
            Json::Map(l) => match l.iter_mut().rev().find(|(n, _)| n == name) {
                Some((_, Json::List(l))) => l,
                _ => unreachable!("it was just made"),
            },
            _ => unreachable!("it was just made"),
        }
    }

    /// A field with text, "" when it is not there or is "null".
    pub fn text(&self, name: &str) -> String {
        let s = self.get(name).and_then(Json::str).unwrap_or("").trim();
        if s.eq_ignore_ascii_case("null") { String::new() } else { s.to_owned() }
    }

    pub fn flag(&self, name: &str) -> Option<bool> {
        match self.get(name) {
            Some(Json::Bool(b)) => Some(*b),
            _ => None,
        }
    }

    /// A field with a whole number, also when it came between quotes. 0 when there is none.
    pub fn count(&self, name: &str) -> usize {
        match self.get(name) {
            Some(Json::Number(n)) if n.fract() == 0.0 && (0.0..1e9).contains(n) => *n as usize,
            Some(Json::Text(s)) => s.trim().parse().unwrap_or(0),
            _ => 0,
        }
    }
}

/// The text between quotes, as it goes inside JSON.
pub fn quoted(s: &str) -> String {
    let mut o = String::with_capacity(s.len() + 2);
    o.push('"');
    for c in s.chars() {
        match c {
            '"' => o.push_str("\\\""),
            '\\' => o.push_str("\\\\"),
            '\n' => o.push_str("\\n"),
            c if (c as u32) < 0x20 => o.push_str(&format!("\\u{:04x}", c as u32)),
            c => o.push(c),
        }
    }
    o.push('"');
    o
}

struct Reader<'a> {
    text: &'a str,
    at: usize,
}

impl Reader<'_> {
    fn peek(&self) -> Option<u8> {
        self.text.as_bytes().get(self.at).copied()
    }

    fn blank(&mut self) {
        while matches!(self.peek(), Some(b' ' | b'\n' | b'\r' | b'\t')) {
            self.at += 1;
        }
    }

    fn take(&mut self, what: &str) -> Option<()> {
        let rest = self.text.get(self.at..)?;
        rest.starts_with(what).then(|| self.at += what.len())
    }

    fn value(&mut self, deep: usize) -> Option<Json> {
        if deep > DEEP {
            return None;
        }
        self.blank();
        match self.peek()? {
            b'"' => self.string().map(Json::Text),
            b'{' => self.map(deep),
            b'[' => self.items(deep),
            b't' => self.take("true").map(|()| Json::Bool(true)),
            b'f' => self.take("false").map(|()| Json::Bool(false)),
            b'n' => self.take("null").map(|()| Json::Null),
            _ => self.digits(),
        }
    }

    fn digits(&mut self) -> Option<Json> {
        let rest = self.text.get(self.at..)?;
        let end = rest.find(|c: char| !matches!(c, '0'..='9' | '-' | '+' | '.' | 'e' | 'E')).unwrap_or(rest.len());
        let n = rest[..end].parse::<f64>().ok().filter(|n| n.is_finite())?;
        self.at += end;
        let long = rest[..end].bytes().filter(u8::is_ascii_digit).count() > 15 && n.to_string() != rest[..end];
        Some(if long { Json::Long(rest[..end].to_owned()) } else { Json::Number(n) })
    }

    /// Whether there is another one after this, or None when neither a comma nor the end is there.
    fn more(&mut self, end: &str) -> Option<bool> {
        self.blank();
        if self.take(end).is_some() {
            return Some(false);
        }
        self.take(",").map(|()| true)
    }

    fn items(&mut self, deep: usize) -> Option<Json> {
        self.take("[")?;
        self.blank();
        let mut l = Vec::new();
        if self.take("]").is_some() {
            return Some(Json::List(l));
        }
        loop {
            l.push(self.value(deep + 1)?);
            if !self.more("]")? {
                return Some(Json::List(l));
            }
        }
    }

    fn map(&mut self, deep: usize) -> Option<Json> {
        self.take("{")?;
        self.blank();
        let mut l = Vec::new();
        if self.take("}").is_some() {
            return Some(Json::Map(l));
        }
        loop {
            self.blank();
            let name = self.string()?;
            self.blank();
            self.take(":")?;
            l.push((name, self.value(deep + 1)?));
            if !self.more("}")? {
                return Some(Json::Map(l));
            }
        }
    }

    fn string(&mut self) -> Option<String> {
        self.take("\"")?;
        let mut o = String::new();
        loop {
            let c = self.text.get(self.at..)?.chars().next()?;
            self.at += c.len_utf8();
            match c {
                '"' => return Some(o),
                '\\' => o.push(self.escaped()?),
                c => o.push(c),
            }
        }
    }

    fn escaped(&mut self) -> Option<char> {
        let c = self.peek()?;
        self.at += 1;
        Some(match c {
            b'n' => '\n',
            b't' => '\t',
            b'r' => '\r',
            b'b' => '\u{8}',
            b'f' => '\u{c}',
            b'"' | b'\\' | b'/' => char::from(c),
            b'u' => {
                let high = self.hex()?;
                if !(0xD800..0xDC00).contains(&high) {
                    // Half of a pair alone is no letter.
                    return Some(char::from_u32(high).unwrap_or('\u{FFFD}'));
                }
                let from = self.at;
                let low = self.take("\\u").and_then(|()| self.hex()).filter(|l| (0xDC00..0xE000).contains(l));
                let Some(low) = low else {
                    self.at = from;
                    return Some('\u{FFFD}');
                };
                char::from_u32(0x10000 + ((high - 0xD800) << 10) + (low - 0xDC00))?
            }
            _ => return None,
        })
    }

    fn hex(&mut self) -> Option<u32> {
        let digits = self.text.get(self.at..self.at + 4).filter(|d| d.bytes().all(|b| b.is_ascii_hexdigit()))?;
        self.at += 4;
        u32::from_str_radix(digits, 16).ok()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn reads_what_an_ai_answers() {
        let r = Json::said("<think>hm</think>```json\n{\"acao\": \"clicar\", \"numero\": \"3\", \"cumprido\": false, \"l\": [1, 2.5]}\n```");
        let r = r.expect("a form");
        assert_eq!((r.text("acao").as_str(), r.count("numero"), r.flag("cumprido")), ("clicar", 3, Some(false)));
        assert_eq!(r.get("l").map(|l| l.list().len()), Some(2));
        assert_eq!((r.text("nada").as_str(), r.count("nada"), r.flag("acao")), ("", 0, None));
    }

    #[test]
    fn every_letter_goes_and_comes_back() {
        let s = "a \"b\" \\ c\n\t\u{1}é 😀 / {}";
        assert_eq!(Json::read(&quoted(s)), Some(Json::Text(s.to_owned())));
        assert_eq!(Json::read(r#""\u00e9\ud83d\ude00\ud83dx""#), Some(Json::Text("é😀\u{FFFD}x".to_owned())));
    }

    #[test]
    fn what_was_read_is_written_the_same() {
        let s = r#"{"a":[1,2.5,null,true],"b":"x \"y\"","c":{}}"#;
        let mut j = Json::read(s).expect("JSON");
        assert_eq!(j.write(), s);
        j.put("b", Json::Null);
        j.put("d", Json::Number(300_000_000.0));
        assert_eq!(j.write(), r#"{"a":[1,2.5,null,true],"b":null,"c":{},"d":300000000}"#);
    }

    #[test]
    fn a_long_number_is_not_rounded() {
        let s = r#"{"a":[9007199254740993,0.1,0.12345678901234567890,-12345678901234567],"b":2}"#;
        let mut j = Json::read(s).expect("JSON");
        assert_eq!(j.write(), s);
        j.list_mut("b").push(Json::Null);
        j.list_mut("c");
        assert_eq!(j.list_mut("a").len(), 4);
        assert!(j.write().ends_with(r#""b":[null],"c":[]}"#));
    }

    #[test]
    fn what_is_not_json_is_nothing() {
        for s in ["", "{", "{\"a\"}", "[1,]", "[1 2]", "\"a", "tru", "{} x", "clicar 3", "\"\\x\"", "1e999"] {
            assert_eq!(Json::read(s), None, "{s}");
        }
        assert_eq!(Json::read(&"[".repeat(100_000)), None);
        assert_eq!(Json::read(&format!("{}{}", "[".repeat(60), "]".repeat(60))).map(|l| l.list().len()), Some(1));
    }
}
