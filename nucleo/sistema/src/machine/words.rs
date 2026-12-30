//! What the tools of a Mac write about its battery and its graphics chip. Temperature and fans are left out: there they only come by
//! a way that Apple does not describe. What a tool does not say is not told, and never becomes a zero.
use super::{Battery, Card, Room, State};

/// `pmset -g batt`.
pub(super) fn battery(text: &str) -> Battery {
    if !text.contains("Now drawing from") {
        return Battery::Unknown;
    }
    let Some(line) = text.lines().find(|l| l.contains("InternalBattery") && !l.contains("present: false")) else { return Battery::Absent };
    let percent = line.split_once('%').and_then(|(before, _)| before.rsplit(|c: char| !c.is_ascii_digit()).next()?.parse().ok()).filter(|p| *p <= 100);
    let mut parts = line.split(';').skip(1).map(str::trim);
    let state = match parts.next().unwrap_or("") {
        "discharging" => State::Draining,
        "charging" | "finishing charge" => State::Charging,
        "charged" | "AC attached" => State::Plugged,
        _ => State::Unknown,
    };
    Battery::Here { percent, state }
}

/// `ioreg -r -d 1 -w 0 -c IOAccelerator`: one block for each chip. The ones of AMD and Intel tell more than the ones of Apple.
pub(super) fn cards(text: &str) -> Vec<Card> {
    let mut l = Vec::new();
    for block in text.split("+-o ").skip(1) {
        let line = |name: &str| block.lines().find_map(|l| l.trim_start_matches([' ', '|']).strip_prefix(name)?.trim_start().strip_prefix('='));
        let Some(stats) = line("\"PerformanceStatistics\"") else { continue };
        let of = |name: &str| -> Option<f64> {
            let after = stats.split_once(&format!("\"{name}\"="))?.1;
            after.split([',', '}']).next()?.trim().parse().ok()
        };
        let some = |name: &str| of(name).filter(|n| *n > 0.0);
        let name = line("\"model\"").and_then(|m| m.split('"').nth(1)).unwrap_or_else(|| block.split([' ', '@']).next().unwrap_or(""));
        let memory = some("vramUsedBytes").zip(some("vramFreeBytes")).map(|(used, free)| Room { total: (used + free) as u64, free: free as u64 });
        l.push(Card {
            name: name.to_owned(),
            busy: of("Device Utilization %").filter(|b| (0.0..=100.0).contains(b)).map(|b| b / 100.0),
            celsius: some("Temperature(C)").filter(|t| *t < 150.0),
            memory,
            watts: some("Total Power(W)"),
            mhz: some("Core Clock(MHz)"),
            rpm: some("Fan Speed(RPM)").map(|r| r as u32),
            ..Card::default()
        });
    }
    l
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_battery_of_a_mac() {
        let b = |line: &str| battery(&format!("Now drawing from 'AC Power'\n{line}"));
        let here = |percent, state| Battery::Here { percent: Some(percent), state };
        assert_eq!(b(" -InternalBattery-0 (id=4653155)\t85%; discharging; 4:12 remaining present: true"), here(85, State::Draining));
        assert_eq!(b(" -InternalBattery-0 (id=4653155)\t100%; charged; 0:00 remaining present: true"), here(100, State::Plugged));
        assert_eq!(b(" -InternalBattery-0 (id=4653155)\t80%; AC attached; not charging present: true"), here(80, State::Plugged));
        assert_eq!(b(" -InternalBattery-0 (id=4653155)\t7%; charging; (no estimate) present: true"), here(7, State::Charging));
        assert_eq!((b(""), battery("")), (Battery::Absent, Battery::Unknown));
    }

    #[test]
    fn the_chips_of_a_mac() {
        let apple = "+-o AGXAcceleratorG13G  <class AGXAcceleratorG13G, id 0x100000311>\n  | {\n  |   \"PerformanceStatistics\" = {\"In use system memory\"=123,\"Device Utilization %\"=12,\"Tiler Utilization %\"=3}\n  |   \"model\" = \"Apple M1\"\n  | }\n";
        let amd = "+-o AMDRadeonX6000_AmdNavi23GraphicsAccelerator  <class X>\n    {\n      \"PerformanceStatistics\" = {\"Temperature(C)\"=54,\"Device Utilization %\"=0,\"Fan Speed(RPM)\"=0,\"Total Power(W)\"=21,\"Core Clock(MHz)\"=1200,\"vramUsedBytes\"=1073741824,\"vramFreeBytes\"=3221225472}\n    }\n";
        let all = cards(&format!("{apple}\n{amd}+-o Outra  <class Y>\n    {{\n    }}\n"));
        assert_eq!(all.len(), 2);
        assert_eq!(all[0], Card { name: "Apple M1".to_owned(), busy: Some(0.12), ..Card::default() });
        let memory = Some(Room { total: 4 << 30, free: 3 << 30 });
        let name = "AMDRadeonX6000_AmdNavi23GraphicsAccelerator".to_owned();
        assert_eq!(all[1], Card { name, busy: Some(0.0), celsius: Some(54.0), watts: Some(21.0), mhz: Some(1200.0), memory, ..Card::default() });
        assert!(cards("").is_empty());
    }
}
