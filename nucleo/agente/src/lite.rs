//! Reads the tables of a SQLite file out of its bytes, and only that: no question, no index and no writing. It is how Lutris keeps what it
//! installed. A file that lies about its sizes gives fewer rows, never a crash. The form is the one of <https://sqlite.org/fileformat2.html>.
use crate::rx::rx;

#[derive(Debug, Clone, PartialEq)]
pub enum Cell {
    Null,
    Whole(i64),
    Real(f64),
    Text(String),
}

impl Cell {
    pub fn number(&self) -> Option<f64> {
        match self {
            Cell::Whole(n) => Some(*n as f64),
            Cell::Real(n) => Some(*n),
            Cell::Text(s) => s.trim().parse().ok(),
            Cell::Null => None,
        }
    }

    pub fn text(&self) -> &str {
        if let Cell::Text(s) = self { s } else { "" }
    }
}

/// The names of the columns, and the rows.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Table {
    columns: Vec<String>,
    pub rows: Vec<Vec<Cell>>,
}

impl Table {
    /// What a row has in this column. Null when there is no such column: a column that was added later is missing in the old rows.
    pub fn at<'r>(&self, row: &'r [Cell], name: &str) -> &'r Cell {
        self.columns.iter().position(|c| c == name).and_then(|i| row.get(i)).unwrap_or(&Cell::Null)
    }
}

/// How many rows, and how many pages in one table, are read at most.
const ROWS: usize = 20_000;
const PAGES: usize = 50_000;

struct File<'b> {
    b: &'b [u8],
    page: usize,
    /// What of each page is used.
    room: usize,
}

fn big(b: &[u8], at: usize, n: usize) -> Option<usize> {
    Some(b.get(at..at.checked_add(n)?)?.iter().fold(0, |v, x| v << 8 | usize::from(*x)))
}

/// Up to nine bytes, seven bits in each and eight in the last. The number and how many they were.
fn varint(b: &[u8]) -> Option<(u64, usize)> {
    let mut v = 0u64;
    for i in 0..9 {
        let c = *b.get(i)?;
        if i == 8 {
            return Some((v << 8 | u64::from(c), 9));
        }
        v = v << 7 | u64::from(c & 127);
        if c & 128 == 0 {
            return Some((v, i + 1));
        }
    }
    None
}

impl<'b> File<'b> {
    fn open(b: &'b [u8]) -> Option<File<'b>> {
        if !b.starts_with(b"SQLite format 3\0") {
            return None;
        }
        let page = match big(b, 16, 2)? {
            1 => 65_536,
            n => n,
        };
        let room = page.checked_sub(usize::from(*b.get(20)?))?;
        // 1 is UTF-8, the only one that anybody uses.
        (page >= 512 && page.is_power_of_two() && room >= 480 && big(b, 56, 4)? <= 1).then_some(File { b, page, room })
    }

    fn page(&self, n: usize) -> Option<&'b [u8]> {
        let from = n.checked_sub(1)?.checked_mul(self.page)?;
        self.b.get(from..from.checked_add(self.page)?)
    }

    /// The records of the table that begins in this page.
    fn records(&self, root: usize) -> Vec<Vec<u8>> {
        let (mut l, mut next, mut seen) = (Vec::new(), vec![root], 0);
        while let Some(n) = next.pop() {
            seen += 1;
            if seen > PAGES || l.len() >= ROWS {
                break;
            }
            let Some(p) = self.page(n) else { continue };
            let head = if n == 1 { 100 } else { 0 };
            let (Some(kind), Some(cells)) = (p.get(head).copied(), big(p, head + 3, 2)) else { continue };
            let list = head + if kind == 5 { 12 } else { 8 };
            let place = |i: usize| big(p, list + i * 2, 2);
            match kind {
                // The last first, because they come out from the end.
                5 => {
                    next.extend(big(p, head + 8, 4));
                    next.extend((0..cells).rev().filter_map(|i| big(p, place(i)?, 4)));
                }
                13 => l.extend((0..cells).filter_map(|i| self.record(p.get(place(i)?..)?))),
                _ => {}
            }
        }
        l
    }

    /// The bytes of one record. What does not fit in the page goes on in others.
    fn record(&self, cell: &[u8]) -> Option<Vec<u8>> {
        let (size, a) = varint(cell)?;
        let (_, b) = varint(&cell[a..])?;
        let (size, cell) = (usize::try_from(size).ok().filter(|s| *s <= self.b.len())?, &cell[a + b..]);
        let most = self.room - 35;
        if size <= most {
            return cell.get(..size).map(<[u8]>::to_vec);
        }
        let least = (self.room - 12) * 32 / 255 - 23;
        let here = least + (size - least) % (self.room - 4);
        let here = if here <= most { here } else { least };
        let mut all = cell.get(..here)?.to_vec();
        let mut next = big(cell, here, 4)?;
        while all.len() < size {
            let p = self.page(next)?;
            all.extend(p.get(4..4 + (size - all.len()).min(self.room - 4))?);
            next = big(p, 0, 4)?;
        }
        Some(all)
    }
}

fn cells(record: &[u8]) -> Option<Vec<Cell>> {
    let (head, mut at) = varint(record)?;
    let head = usize::try_from(head).ok()?;
    let (mut from, mut l) = (head, Vec::new());
    while at < head {
        let (kind, n) = varint(record.get(at..)?)?;
        at += n;
        let size = match kind {
            0 | 8 | 9 => 0,
            1..=4 => kind as usize,
            5 => 6,
            6 | 7 => 8,
            10 | 11 => return None,
            n => usize::try_from((n - 12) / 2).ok()?,
        };
        let b = record.get(from..from.checked_add(size)?)?;
        from += size;
        let whole = || b.iter().fold(if b.first().is_some_and(|x| x & 128 != 0) { -1 } else { 0 }, |v: i64, x| v << 8 | i64::from(*x));
        l.push(match kind {
            0 => Cell::Null,
            7 => Cell::Real(f64::from_bits(whole() as u64)),
            8 => Cell::Whole(0),
            9 => Cell::Whole(1),
            1..=6 => Cell::Whole(whole()),
            n if n % 2 == 1 => Cell::Text(String::from_utf8_lossy(b).into_owned()),
            // Bytes that are not text are of nobody here.
            _ => Cell::Null,
        });
    }
    Some(l)
}

/// The names of the columns, out of the sentence that made the table.
fn columns(made: &str) -> Vec<String> {
    let Some((_, inside)) = made.split_once('(') else { return Vec::new() };
    let (mut l, mut deep, mut one, mut quote) = (Vec::new(), 0, String::new(), None);
    for c in inside.chars() {
        match (quote, c) {
            (Some(q), c) if c == q => quote = None,
            (Some(_), _) => {}
            (None, '"' | '\'' | '`') => quote = Some(c),
            (None, '(') => deep += 1,
            (None, ')') if deep == 0 => break,
            (None, ')') => deep -= 1,
            (None, ',') if deep == 0 => {
                l.push(std::mem::take(&mut one));
                continue;
            }
            _ => {}
        }
        one.push(c);
    }
    l.push(one);
    l.retain(|c| !rx!(r"(?i)^\s*(?:constraint|primary|unique|check|foreign)\b").hit(c));
    l.iter().filter_map(|c| c.split_whitespace().next()).map(|c| c.trim_matches(['"', '`', '\'', '[', ']']).to_lowercase()).collect()
}

/// One table of the file, by its name. None when the file is another thing or has no such table.
pub fn table(file: &[u8], name: &str) -> Option<Table> {
    let f = File::open(file)?;
    let all: Vec<Vec<Cell>> = f.records(1).iter().filter_map(|r| cells(r)).collect();
    let own = all.iter().find(|r| r.len() > 4 && r[0].text() == "table" && r[1].text().eq_ignore_ascii_case(name))?;
    let Cell::Whole(root) = own[3] else { return None };
    let rows = f.records(usize::try_from(root).ok()?).iter().filter_map(|r| cells(r)).collect();
    Some(Table { columns: columns(own[4].text()), rows })
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Made with the SQLite of Python: 120 games in pages of 512 bytes, so there are pages in the middle and one text that takes several.
    const DB: &[u8] = include_bytes!("../../casos/lutris.db");

    #[test]
    fn a_table_is_read_whole() {
        let t = table(DB, "games").expect("the table");
        assert_eq!(t.rows.len(), 120);
        let one = t.rows.iter().find(|r| t.at(r, "name").text() == "Lua Torta").expect("the game");
        assert_eq!((t.at(one, "installed"), t.at(one, "playtime").number(), t.at(one, "directory").text()), (&Cell::Whole(1), Some(12.5), "/home/ana/Games/lua-torta"));
        assert_eq!((t.at(one, "year"), t.at(one, "nada"), t.at(one, "size").number()), (&Cell::Whole(-3), &Cell::Null, Some(7_000_000_000.0)));
        assert!(t.rows.iter().any(|r| t.at(r, "slug").text().len() == 3000 && t.at(r, "slug").text().bytes().all(|b| b == b'x')));
        assert!(table(DB, "outra").is_none() && table(b"nada", "games").is_none());
    }

    /// A file cut or spoiled anywhere still ends.
    #[test]
    fn a_spoiled_file_does_no_harm() {
        for cut in (0..DB.len()).step_by(257) {
            let _ = table(&DB[..cut], "games");
        }
        for at in (0..DB.len()).step_by(61) {
            let mut b = DB.to_vec();
            for x in b.iter_mut().skip(at).take(3) {
                *x = 0xFF;
            }
            let _ = table(&b, "games");
        }
    }
}
