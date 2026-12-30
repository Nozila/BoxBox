//! What Linux writes about the parts of the computer, in folders that anybody may read: hwmon, DRM, cpufreq and power_supply. What
//! is not there is not told, and never becomes a zero. A graphics chip that is asleep is left asleep: asking it would wake it up.
//! `root` is "/", or the folder of a test.
use super::{Battery, Card, Fan, Room, State};
use std::fs::{read_dir, read_to_string};
use std::path::{Path, PathBuf};

/// The hwmon names of the processors, and of the graphics chips.
const CHIPS: [&str; 6] = ["coretemp", "k10temp", "zenpower", "cpu_thermal", "soc_thermal", "cpu-thermal"];
const CARDS: [&str; 5] = ["amdgpu", "radeon", "nouveau", "i915", "xe"];

fn text(file: &Path) -> Option<String> {
    read_to_string(file).ok().map(|t| t.trim().to_owned()).filter(|t| !t.is_empty())
}

fn number(file: &Path) -> Option<f64> {
    text(file)?.parse().ok()
}

/// What is in the folder with this beginning and then a number, in order: "card0", and not "card0-eDP-1".
fn each(folder: &Path, start: &str) -> Vec<PathBuf> {
    let turn = |p: &Path| p.file_name()?.to_str()?.strip_prefix(start)?.parse::<u32>().ok();
    let mut l: Vec<(u32, PathBuf)> = read_dir(folder).into_iter().flatten().flatten().filter_map(|f| Some((turn(&f.path())?, f.path()))).collect();
    l.sort();
    l.into_iter().map(|(_, p)| p).collect()
}

/// "temp1_input" and the others like it, with what each one is called.
fn inputs(folder: &Path, kind: &str) -> Vec<(String, f64)> {
    let mut l = Vec::new();
    for i in 1..33 {
        if let Some(n) = number(&folder.join(format!("{kind}{i}_input"))) {
            l.push((text(&folder.join(format!("{kind}{i}_label"))).unwrap_or_default(), n));
        }
    }
    l
}

/// From thousandths. A sensor that is off or not connected gives a number that no part of a computer has.
fn warm(thousandths: f64) -> Option<f64> {
    Some(thousandths / 1000.0).filter(|t| (1.0..=150.0).contains(t))
}

fn hottest(l: impl Iterator<Item = f64>) -> Option<f64> {
    l.filter_map(warm).reduce(f64::max)
}

pub(super) fn heat(root: &Path) -> Option<f64> {
    let mut all = Vec::new();
    for h in each(&root.join("sys/class/hwmon"), "hwmon") {
        if text(&h.join("name")).is_some_and(|n| CHIPS.contains(&n.as_str())) {
            all.extend(inputs(&h, "temp"));
        }
    }
    // The whole chip comes before each core, and the real one before the one that AMD raises for the fans.
    for name in ["Package id", "Tdie", "Tctl", ""] {
        if let Some(t) = hottest(all.iter().filter(|(n, _)| n.starts_with(name)).map(|(_, t)| *t)) {
            return Some(t);
        }
    }
    let zones = each(&root.join("sys/class/thermal"), "thermal_zone").into_iter();
    let of_chip = zones.filter(|z| text(&z.join("type")).is_some_and(|t| t == "x86_pkg_temp" || t.starts_with("cpu") || t.starts_with("soc")));
    hottest(of_chip.filter_map(|z| number(&z.join("temp"))))
}

/// One that is stopped says zero, and that is what it is doing.
pub(super) fn fans(root: &Path) -> Vec<Fan> {
    let mut l = Vec::new();
    for h in each(&root.join("sys/class/hwmon"), "hwmon") {
        let chip = text(&h.join("name")).unwrap_or_default();
        if CARDS.contains(&chip.as_str()) {
            continue;
        }
        for (i, (name, rpm)) in inputs(&h, "fan").into_iter().enumerate().filter(|(_, (_, rpm))| (0.0..20_000.0).contains(rpm)) {
            l.push(Fan { name: if name.is_empty() { format!("{chip} {}", i + 1) } else { name }, rpm: rpm as u32 });
        }
    }
    l
}

/// The clock of the core that is running the fastest now, in MHz.
pub(super) fn clock(root: &Path) -> Option<f64> {
    let cores = each(&root.join("sys/devices/system/cpu"), "cpu").into_iter();
    let fastest = cores.filter_map(|c| number(&c.join("cpufreq/scaling_cur_freq"))).reduce(f64::max).map(|k| k / 1000.0);
    let told = || {
        let all = text(&root.join("proc/cpuinfo"))?;
        let mhz = all.lines().filter_map(|l| l.strip_prefix("cpu MHz")?.split_once(':')?.1.trim().parse::<f64>().ok());
        mhz.reduce(f64::max)
    };
    fastest.or_else(told).filter(|m| *m > 1.0)
}

/// Whether there is a card of NVIDIA that is awake.
#[cfg_attr(not(target_os = "linux"), allow(dead_code))]
pub(super) fn green(root: &Path) -> bool {
    let is = |c: &PathBuf| text(&c.join("device/vendor")).as_deref() == Some("0x10de") && !asleep(&c.join("device"));
    each(&root.join("sys/class/drm"), "card").iter().any(is)
}

fn asleep(device: &Path) -> bool {
    text(&device.join("power/runtime_status")).is_some_and(|s| s == "suspended")
}

/// `nvidia` is what the library of NVIDIA told about its cards, that say almost nothing here.
pub(super) fn cards(root: &Path, nvidia: Vec<Card>) -> Vec<Card> {
    let (mut l, mut told) = (Vec::new(), false);
    for c in each(&root.join("sys/class/drm"), "card") {
        let device = c.join("device");
        let Some(vendor) = text(&device.join("vendor")) else { continue };
        let maker = match vendor.as_str() {
            "0x10de" => "NVIDIA",
            "0x1002" => "AMD",
            "0x8086" => "Intel",
            _ => "Placa de vídeo",
        };
        let id = |s: &str| s.trim_start_matches("0x").to_owned();
        let name = format!("{maker} {}:{}", id(&vendor), id(&text(&device.join("device")).unwrap_or_default()));
        if asleep(&device) {
            l.push(Card { name, asleep: true, ..Card::default() });
            continue;
        }
        if vendor == "0x10de" && !nvidia.is_empty() {
            // It counts them by itself, so all of them go together, in the place of the first.
            if !std::mem::replace(&mut told, true) {
                l.extend(nvidia.iter().cloned());
            }
            continue;
        }
        let get = |n: &str| number(&device.join(n));
        let mut card = Card { name, busy: get("gpu_busy_percent").filter(|b| (0.0..=100.0).contains(b)).map(|b| b / 100.0), ..Card::default() };
        if let (Some(total), Some(used)) = (get("mem_info_vram_total").filter(|t| *t > 0.0), get("mem_info_vram_used")) {
            card.memory = Some(Room { total: total as u64, free: (total - used).max(0.0) as u64 });
        }
        card.mhz = ["gt_act_freq_mhz", "gt_cur_freq_mhz"].iter().find_map(|n| number(&c.join(n)).filter(|m| *m > 0.0));
        for h in each(&device.join("hwmon"), "hwmon") {
            let heats = inputs(&h, "temp");
            card.celsius = card.celsius.or_else(|| heats.iter().find(|(n, _)| n == "edge").or(heats.first()).and_then(|(_, t)| warm(*t)));
            card.rpm = card.rpm.or_else(|| inputs(&h, "fan").first().map(|(_, r)| *r as u32));
            let watts = ["power1_average", "power1_input"].iter().find_map(|n| number(&h.join(n)));
            card.watts = card.watts.or(watts.filter(|w| *w > 0.0).map(|w| w / 1e6));
            card.mhz = card.mhz.or_else(|| inputs(&h, "freq").first().map(|(_, f)| *f / 1e6).filter(|m| *m > 0.0));
        }
        l.push(card);
    }
    if l.is_empty() { nvidia } else { l }
}

/// Of the computer itself: a mouse or a headset has one too, and says that it is of a device.
pub(super) fn battery(root: &Path) -> Battery {
    let Ok(all) = read_dir(root.join("sys/class/power_supply")) else { return Battery::Unknown };
    let (mut full, mut now, mut plain, mut many, mut states) = (0.0, 0.0, 0.0, 0.0, Vec::new());
    for b in all.flatten().map(|f| f.path()) {
        let is = |n: &str, what: &str| text(&b.join(n)).as_deref() == Some(what);
        if !is("type", "Battery") || is("scope", "Device") || is("present", "0") {
            continue;
        }
        states.push(text(&b.join("status")).unwrap_or_default());
        if let Some(p) = number(&b.join("capacity")).filter(|p| (0.0..=100.0).contains(p)) {
            // Two batteries count by how much each one holds.
            let holds = ["energy_full", "charge_full"].iter().find_map(|n| number(&b.join(n))).unwrap_or(0.0);
            (full, now, plain, many) = (full + holds, now + holds * p, plain + p, many + 1.0);
        }
    }
    if states.is_empty() {
        return Battery::Absent;
    }
    let any = |s: &str| states.iter().any(|x| x == s);
    let state = if any("Discharging") {
        State::Draining
    } else if any("Charging") {
        State::Charging
    } else if any("Full") || any("Not charging") {
        State::Plugged
    } else {
        State::Unknown
    };
    let percent = if full > 0.0 { Some(now / full) } else { (many > 0.0).then_some(plain / many) };
    Battery::Here { percent: percent.map(|p| p.round() as u8), state }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A computer made of these files, each one with what it has.
    struct Desk(PathBuf);

    impl Desk {
        fn new(name: &str, files: &[(&str, &str)]) -> Desk {
            let root = std::env::temp_dir().join(format!("boxbox-pecas-{name}-{}", std::process::id()));
            let _ = std::fs::remove_dir_all(&root);
            for (file, what) in files {
                let file = root.join(file);
                std::fs::create_dir_all(file.parent().expect("a folder")).expect("a folder");
                std::fs::write(file, format!("{what}\n")).expect("a file");
            }
            Desk(root)
        }
    }

    impl Drop for Desk {
        fn drop(&mut self) {
            let _ = std::fs::remove_dir_all(&self.0);
        }
    }

    #[test]
    fn nothing_there_is_nothing_told() {
        let d = Desk::new("vazio", &[("proc/cpuinfo", "processor : 0")]);
        assert_eq!((heat(&d.0), clock(&d.0), battery(&d.0)), (None, None, Battery::Unknown));
        assert!(fans(&d.0).is_empty() && cards(&d.0, Vec::new()).is_empty() && !green(&d.0));
        // A desktop has the folder, and only the mouse has a battery.
        let d = Desk::new("mouse", &[("sys/class/power_supply/hid/type", "Battery"), ("sys/class/power_supply/hid/scope", "Device"), ("sys/class/power_supply/hid/capacity", "40")]);
        assert_eq!(battery(&d.0), Battery::Absent);
    }

    #[test]
    fn a_notebook_with_a_card_of_amd() {
        let d = Desk::new("amd", &[
            ("sys/class/hwmon/hwmon0/name", "k10temp"),
            ("sys/class/hwmon/hwmon0/temp1_label", "Tctl"),
            ("sys/class/hwmon/hwmon0/temp1_input", "75000"),
            ("sys/class/hwmon/hwmon0/temp3_label", "Tdie"),
            ("sys/class/hwmon/hwmon0/temp3_input", "65125"),
            ("sys/class/hwmon/hwmon1/name", "nct6775"),
            ("sys/class/hwmon/hwmon1/fan1_input", "0"),
            ("sys/class/hwmon/hwmon1/fan2_input", "1450"),
            ("sys/class/hwmon/hwmon1/fan2_label", "CPU Fan"),
            ("sys/class/hwmon/hwmon1/temp1_input", "31000"),
            ("sys/devices/system/cpu/cpu0/cpufreq/scaling_cur_freq", "1400000"),
            ("sys/devices/system/cpu/cpu1/cpufreq/scaling_cur_freq", "4250000"),
            ("sys/class/drm/card1-DP-1/status", "connected"),
            ("sys/class/drm/card1/device/vendor", "0x1002"),
            ("sys/class/drm/card1/device/device", "0x73bf"),
            ("sys/class/drm/card1/device/gpu_busy_percent", "37"),
            ("sys/class/drm/card1/device/mem_info_vram_total", "8589934592"),
            ("sys/class/drm/card1/device/mem_info_vram_used", "2147483648"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/name", "amdgpu"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/temp1_label", "edge"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/temp1_input", "52000"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/temp2_label", "junction"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/temp2_input", "61000"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/fan1_input", "0"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/power1_average", "43000000"),
            ("sys/class/drm/card1/device/hwmon/hwmon4/freq1_input", "2100000000"),
            ("sys/class/power_supply/AC/type", "Mains"),
            ("sys/class/power_supply/BAT0/type", "Battery"),
            ("sys/class/power_supply/BAT0/status", "Discharging"),
            ("sys/class/power_supply/BAT0/capacity", "50"),
            ("sys/class/power_supply/BAT0/energy_full", "20000000"),
            ("sys/class/power_supply/BAT1/type", "Battery"),
            ("sys/class/power_supply/BAT1/status", "Unknown"),
            ("sys/class/power_supply/BAT1/capacity", "100"),
            ("sys/class/power_supply/BAT1/energy_full", "60000000"),
        ]);
        assert_eq!((heat(&d.0), clock(&d.0)), (Some(65.125), Some(4250.0)));
        assert_eq!(fans(&d.0), [Fan { name: "nct6775 1".to_owned(), rpm: 0 }, Fan { name: "CPU Fan".to_owned(), rpm: 1450 }]);
        let card = Card {
            name: "AMD 1002:73bf".to_owned(),
            busy: Some(0.37),
            celsius: Some(52.0),
            memory: Some(Room { total: 8 << 30, free: 6 << 30 }),
            watts: Some(43.0),
            mhz: Some(2100.0),
            rpm: Some(0),
            ..Card::default()
        };
        assert_eq!(cards(&d.0, Vec::new()), [card]);
        assert_eq!(battery(&d.0), Battery::Here { percent: Some(88), state: State::Draining });
    }

    #[test]
    fn a_sleeping_card_is_not_woken_up() {
        let files = [
            ("sys/class/drm/card0/device/vendor", "0x8086"),
            ("sys/class/drm/card0/device/device", "0x46a6"),
            ("sys/class/drm/card0/gt_act_freq_mhz", "0"),
            ("sys/class/drm/card0/gt_cur_freq_mhz", "350"),
            ("sys/class/drm/card1/device/vendor", "0x10de"),
            ("sys/class/drm/card1/device/device", "0x2520"),
            ("sys/class/drm/card1/device/power/runtime_status", "suspended"),
            ("sys/class/hwmon/hwmon2/name", "coretemp"),
            ("sys/class/hwmon/hwmon2/temp1_input", "-273150"),
            ("sys/class/thermal/thermal_zone0/type", "acpitz"),
            ("sys/class/thermal/thermal_zone0/temp", "27800"),
            ("sys/class/thermal/thermal_zone1/type", "x86_pkg_temp"),
            ("sys/class/thermal/thermal_zone1/temp", "48000"),
        ];
        let d = Desk::new("dorme", &files);
        let intel = Card { name: "Intel 8086:46a6".to_owned(), mhz: Some(350.0), ..Card::default() };
        let nvidia = Card { name: "NVIDIA 10de:2520".to_owned(), asleep: true, ..Card::default() };
        assert_eq!((cards(&d.0, Vec::new()), green(&d.0), heat(&d.0)), (vec![intel.clone(), nvidia], false, Some(48.0)));
        // Awake, its own library tells about it.
        let d = Desk::new("acorda", &files.map(|(f, w)| (f, if w == "suspended" { "active" } else { w })));
        let told = Card { name: "Placa Inventada".to_owned(), watts: Some(80.0), ..Card::default() };
        assert_eq!((cards(&d.0, vec![told.clone()]), green(&d.0)), (vec![intel, told], true));
    }
}
