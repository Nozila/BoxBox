//! The keys that can be pressed, by name: `Strokes` of src/Agent.cs. What a rule says about them is in `guard::presses`.
use crate::rx::{group, rx};
use boxbox_guarda::text::plain;

/// Every name and the number Windows gives to the key. The first name of a key is the one that the screens receive.
const NAMES: [(&str, u8); 45] = [
    ("ctrl", 17), ("control", 17), ("shift", 16), ("alt", 18), ("win", 91), ("windows", 91), ("enter", 13), ("return", 13),
    ("esc", 27), ("escape", 27), ("tab", 9), ("space", 32), ("espaco", 32), ("backspace", 8), ("delete", 46), ("del", 46),
    ("insert", 45), ("home", 36), ("end", 35), ("pageup", 33), ("pagedown", 34), ("up", 38), ("down", 40), ("left", 37),
    ("right", 39), ("cima", 38), ("baixo", 40), ("esquerda", 37), ("direita", 39), ("volumeup", 175), ("volumedown", 174),
    ("mute", 173), ("playpause", 179), ("+", 187), ("plus", 187), ("-", 189), ("minus", 189), (",", 188), (".", 190),
    ("f1", 112), ("f2", 113), ("f3", 114), ("f4", 115), ("f5", 116), ("f6", 117),
];

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Key {
    pub name: String,
    pub code: u8,
}

fn key(x: &str) -> Option<Key> {
    if let Some((_, code)) = NAMES.iter().find(|(n, _)| *n == x) {
        let name = NAMES.iter().find(|(_, c)| c == code).map_or(x, |(n, _)| n);
        return Some(Key { name: name.to_owned(), code: *code });
    }
    let code = match x.as_bytes() {
        [c @ (b'a'..=b'z' | b'0'..=b'9')] => c.to_ascii_uppercase(),
        [b'f', n @ b'7'..=b'9'] => n - b'0' + 111,
        [b'f', b'1', n @ b'0'..=b'2'] => n - b'0' + 121,
        _ => return None,
    };
    Some(Key { name: x.to_owned(), code })
}

/// The number of a key that has this name.
pub fn code(name: &str) -> Option<u8> {
    key(name).map(|k| k.code)
}

/// "w 3s": for how many seconds it stays down, up to 10. 0 is a press like any other.
pub fn held(text: &str) -> u32 {
    let m = rx!(r"\S\s+([0-9]{1,2})\s?s$").caps(text);
    m.and_then(|m| group(&m, 1).parse().ok()).map_or(0, |n: u32| n.min(10))
}

/// Without the time.
pub fn bare(text: &str) -> String {
    rx!(r"(?<=\S)\s+[0-9]{1,2}\s?s$").swap(text.trim(), "")
}

/// "ctrl+a ctrl+c": each press, with the keys in the order they go down. None when one of them does not exist.
pub fn parse(text: &str) -> Option<Vec<Vec<Key>>> {
    let all = plain(text);
    let press = |p: &str| {
        let p = p.strip_suffix("++").map_or_else(|| p.to_owned(), |head| format!("{head}+plus"));
        let keys: Option<Vec<Key>> = p.split('+').map(key).collect();
        keys.filter(|k| k.len() <= 4)
    };
    let l: Option<Vec<Vec<Key>>> = all.trim().split(' ').filter(|p| !p.is_empty()).map(press).collect();
    l.filter(|l| (1..=12).contains(&l.len()))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_key_has_one_name() {
        let names = |s: &str| parse(s).map(|l| l.concat().into_iter().map(|k| k.name).collect::<Vec<_>>().join(" "));
        assert_eq!(names("Control+Espaço").as_deref(), Some("ctrl space"));
        assert_eq!((names("ctrl++").as_deref(), names("+")), (Some("ctrl +"), None));
        let functions: Vec<u8> = (1..=12).map(|i| parse(&format!("f{i}")).expect("a key")[0][0].code).collect();
        assert_eq!(functions, (112..=123).collect::<Vec<u8>>());
    }
}
