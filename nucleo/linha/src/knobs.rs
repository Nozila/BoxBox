//! The sound, the brightness, the Wi-Fi, the Bluetooth and the music of each system, by the tools that come with it. What a system does not
//! let be changed from outside is said, and nothing is installed for it.
use crate::screen::tool;
use boxbox_agente::json::Json;
use boxbox_agente::knobs::{Act, Panel, Track, NOWAY};
use std::path::Path;
use std::sync::atomic::AtomicBool;
use std::time::Duration;

pub struct Real<'a> {
    pub stop: &'a AtomicBool,
}

const NEEDS: [&str; 5] = ["XDG_RUNTIME_DIR", "DBUS_SESSION_BUS_ADDRESS", "DISPLAY", "WAYLAND_DISPLAY", "PULSE_SERVER"];

/// Where a tool of the system is. None when it is not there.
fn found(name: &str) -> Option<String> {
    ["/usr/bin", "/bin", "/usr/sbin", "/sbin", "/usr/local/bin", "/run/current-system/sw/bin"].iter().map(|f| format!("{f}/{name}")).find(|p| Path::new(p).is_file())
}

impl Real<'_> {
    fn ask(&self, name: &str, args: &[&str]) -> Option<String> {
        tool(&found(name)?, args, &NEEDS, 8, self.stop).ok()
    }

    /// A fixed script of the PowerShell of Windows. What changes goes in the end, already as a number or between quotes.
    fn shell(&self, script: &str) -> Option<String> {
        let root = std::env::var("SystemRoot").unwrap_or_else(|_| r"C:\Windows".to_owned());
        let script = format!("$ErrorActionPreference='Stop'\n[Console]::OutputEncoding=[Text.Encoding]::UTF8\n{script}");
        tool(&format!(r"{root}\System32\WindowsPowerShell\v1.0\powershell.exe"), &["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", &script], &[], 20, self.stop).ok()
    }

    fn sound(&self, to: Option<Loud>) -> i64 {
        if cfg!(windows) {
            return heard(to);
        }
        if cfg!(target_os = "macos") {
            return self.sound_mac(to);
        }
        self.sound_linux(to)
    }

    fn sound_mac(&self, to: Option<Loud>) -> i64 {
        let script = match to {
            None => "output volume of (get volume settings)".to_owned(),
            Some(Loud::At(v)) => format!("set volume output volume {v}"),
            Some(Loud::Mute(b)) => format!("set volume output muted {b}"),
        };
        match (self.ask("osascript", &["-e", &script]), to) {
            (Some(s), None) => s.trim().parse().unwrap_or(-1),
            (got, _) => i64::from(got.is_some()),
        }
    }

    /// PipeWire, PulseAudio and ALSA, in this order: each computer has one of them, or none.
    fn sound_linux(&self, to: Option<Loud>) -> i64 {
        const SINK: &str = "@DEFAULT_AUDIO_SINK@";
        if let Some(now) = self.ask("wpctl", &["get-volume", SINK]).as_deref().and_then(pipe) {
            return match to {
                None => now,
                Some(Loud::At(v)) => {
                    let part = format!("{}.{:02}", v / 100, v % 100);
                    i64::from(self.ask("wpctl", &["set-volume", SINK, &part]).is_some())
                }
                Some(Loud::Mute(b)) => i64::from(self.ask("wpctl", &["set-mute", SINK, if b { "1" } else { "0" }]).is_some()),
            };
        }
        const PULSE: &str = "@DEFAULT_SINK@";
        if let Some(now) = self.ask("pactl", &["get-sink-volume", PULSE]).as_deref().and_then(share) {
            return match to {
                None => now,
                Some(Loud::At(v)) => i64::from(self.ask("pactl", &["set-sink-volume", PULSE, &format!("{v}%")]).is_some()),
                Some(Loud::Mute(b)) => i64::from(self.ask("pactl", &["set-sink-mute", PULSE, if b { "1" } else { "0" }]).is_some()),
            };
        }
        let Some(now) = self.ask("amixer", &["sget", "Master"]).as_deref().and_then(share) else { return -1 };
        match to {
            None => now,
            Some(Loud::At(v)) => i64::from(self.ask("amixer", &["-q", "sset", "Master", &format!("{v}%")]).is_some()),
            Some(Loud::Mute(b)) => i64::from(self.ask("amixer", &["-q", "sset", "Master", if b { "mute" } else { "unmute" }]).is_some()),
        }
    }

    fn light(&self, to: Option<i64>) -> i64 {
        if cfg!(target_os = "macos") {
            return NOWAY;
        }
        if cfg!(windows) {
            let script = match to {
                None => "@(Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightness)[0].CurrentBrightness".to_owned(),
                Some(v) => format!("$m=@(Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightnessMethods)[0]\n[void](Invoke-CimMethod -InputObject $m -MethodName WmiSetBrightness -Arguments @{{Timeout=[uint32]1;Brightness=[byte]{v}}})\n1"),
            };
            return self.shell(&script).and_then(|s| s.trim().parse().ok()).unwrap_or(-1);
        }
        let Some((name, now, top)) = screen_light(Path::new("/sys/class/backlight")) else { return -1 };
        let Some(to) = to else { return (now * 100 + top / 2) / top };
        let raw = (top * to / 100).max(1).to_string();
        // The session of the person may do it without any permission of the administrator.
        let asked = self.ask("busctl", &["call", "org.freedesktop.login1", "/org/freedesktop/login1/session/auto", "org.freedesktop.login1.Session", "SetBrightness", "ssu", "backlight", &name, &raw]);
        i64::from(asked.or_else(|| self.ask("brightnessctl", &["-q", "-c", "backlight", "-d", &name, "set", &raw])).is_some())
    }

    fn radio(&self, bluetooth: bool, to: Option<bool>) -> i64 {
        if cfg!(windows) {
            let kind = if bluetooth { "Bluetooth" } else { "WiFi" };
            let change = to.map_or_else(|| "if($r.State -eq 'On'){1}else{0}".to_owned(), |on| format!("$got=Wait-Op ($r.SetStateAsync('{}')) ([Windows.Devices.Radios.RadioAccessStatus])\nif($got -eq 'Allowed'){{1}}else{{0}}", if on { "On" } else { "Off" }));
            let script = format!("{WAITS}$k=[Windows.Devices.Radios.Radio,Windows.System.Devices,ContentType=WindowsRuntime]\n[void][Windows.Devices.Radios.RadioAccessStatus,Windows.System.Devices,ContentType=WindowsRuntime]\n[void](Wait-Op ($k::RequestAccessAsync()) ([Windows.Devices.Radios.RadioAccessStatus]))\n$l=Wait-Op ($k::GetRadiosAsync()) ([System.Collections.Generic.IReadOnlyList[Windows.Devices.Radios.Radio]])\n$r=@($l|Where-Object{{$_.Kind -eq '{kind}'}})[0]\nif($r -eq $null){{-1;exit}}\n{change}");
            return self.shell(&script).and_then(|s| s.trim().parse().ok()).unwrap_or(if to.is_none() { -1 } else { 0 });
        }
        if cfg!(target_os = "macos") {
            if bluetooth {
                return NOWAY;
            }
            let Some(card) = self.ask("networksetup", &["-listallhardwareports"]).as_deref().and_then(airport) else { return -1 };
            return match to {
                None => self.ask("networksetup", &["-getairportpower", &card]).map_or(-1, |s| i64::from(s.trim_end().ends_with("On"))),
                Some(on) => i64::from(self.ask("networksetup", &["-setairportpower", &card, if on { "on" } else { "off" }]).is_some_and(|s| !s.contains("Error"))),
            };
        }
        if bluetooth {
            if found("bluetoothctl").is_none() {
                return -1;
            }
            return match to {
                None => self.ask("bluetoothctl", &["show"]).as_deref().and_then(powered).unwrap_or(-1),
                Some(on) => i64::from(self.ask("bluetoothctl", &["power", if on { "on" } else { "off" }]).is_some_and(|s| s.contains("succeeded"))),
            };
        }
        if found("nmcli").is_none() {
            return NOWAY;
        }
        match to {
            None if !self.ask("nmcli", &["-t", "-f", "TYPE", "device"]).is_some_and(|s| s.lines().any(|l| l == "wifi")) => -1,
            None => self.ask("nmcli", &["-t", "radio", "wifi"]).map_or(-1, |s| i64::from(s.trim() == "enabled")),
            Some(on) => i64::from(self.ask("nmcli", &["radio", "wifi", if on { "on" } else { "off" }]).is_some()),
        }
    }

    fn players_windows(&self) -> Option<Vec<Track>> {
        let script = format!("{WAITS}{SESSIONS}foreach($s in $m.GetSessions()){{$p=$null\ntry{{$p=Wait-Op ($s.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])}}catch{{}}\n@($s.SourceAppUserModelId,$s.GetPlaybackInfo().PlaybackStatus,$p.Title,$p.Artist) -replace '[\\t\\r\\n]',' ' -join \"`t\"}}");
        Some(self.shell(&script)?.lines().filter_map(row).collect())
    }

    fn players_mac(&self) -> Vec<Track> {
        let mut l = Vec::new();
        for (app, at) in [("Spotify", "/Applications/Spotify.app"), ("Music", "/System/Applications/Music.app")] {
            if !Path::new(at).exists() {
                continue;
            }
            let script = format!("if application \"{app}\" is not running then return \"\"\ntell application \"{app}\"\nif player state is stopped then return \"{app}\" & tab & \"Stopped\" & tab & tab\nreturn \"{app}\" & tab & (player state as string) & tab & (name of current track) & tab & (artist of current track)\nend tell");
            l.extend(self.ask("osascript", &["-e", &script]).iter().flat_map(|s| s.lines()).filter_map(row));
        }
        l
    }

    fn bus(&self, args: &[&str]) -> Option<String> {
        self.ask("busctl", &[&["--user", "--json=short"], args].concat())
    }

    fn players_linux(&self) -> Option<Vec<Track>> {
        let all = Json::read(self.bus(&["list"])?.trim())?;
        let names = all.list().iter().map(|j| j.text("name")).filter(|n| n.starts_with(MPRIS));
        let one = |name: String| {
            let said = self.bus(&["get-property", &name, "/org/mpris/MediaPlayer2", "org.mpris.MediaPlayer2.Player", "PlaybackStatus", "Metadata"])?;
            let called = self.bus(&["get-property", &name, "/org/mpris/MediaPlayer2", "org.mpris.MediaPlayer2", "Identity"]);
            mpris(&name, called.as_deref().unwrap_or(""), &said)
        };
        Some(names.take(12).filter_map(one).collect())
    }
}

const MPRIS: &str = "org.mpris.MediaPlayer2.";

#[derive(Debug, Clone, Copy)]
enum Loud {
    At(i64),
    Mute(bool),
}

#[cfg(windows)]
fn heard(to: Option<Loud>) -> i64 {
    use boxbox_sistema::desk::{loud, Sound};
    let got = match to {
        None => loud(Sound::Now),
        Some(Loud::At(v)) => loud(Sound::At(v.clamp(0, 100) as f32 / 100.0)),
        Some(Loud::Mute(b)) => loud(Sound::Mute(b)),
    };
    match (got, to) {
        (None, _) => -1,
        (Some(v), None) => (f64::from(v) * 100.0).round() as i64,
        (Some(_), _) => 1,
    }
}

#[cfg(not(windows))]
fn heard(_: Option<Loud>) -> i64 {
    -1
}

/// How the PowerShell of Windows waits for what the newer parts of the system answer later.
const WAITS: &str = "Add-Type -AssemblyName System.Runtime.WindowsRuntime
$as=@([System.WindowsRuntimeSystemExtensions].GetMethods()|Where-Object{$_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'})[0]
function Wait-Op($op,$kind){$k=$as.MakeGenericMethod($kind).Invoke($null,@($op))
[void]$k.Wait(5000)
$k.Result}
";
const SESSIONS: &str = "$k=[Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager,Windows.Media.Control,ContentType=WindowsRuntime]
$m=Wait-Op ($k::RequestAsync()) $k
";

/// "Volume: 0.40 [MUTED]".
fn pipe(s: &str) -> Option<i64> {
    let v: f64 = s.trim().strip_prefix("Volume:")?.split_whitespace().next()?.parse().ok()?;
    Some(if s.contains("[MUTED]") { 0 } else { (v * 100.0).round() as i64 })
}

/// The first percentage in it.
fn share(s: &str) -> Option<i64> {
    let (before, _) = s.split_once('%')?;
    let at = before.rfind(|c: char| !c.is_ascii_digit()).map_or(0, |i| i + before[i..].chars().next().map_or(1, char::len_utf8));
    before[at..].parse().ok()
}

/// The first screen of the folder that has a light: its name, how much it is and how much it can be.
fn screen_light(root: &Path) -> Option<(String, i64, i64)> {
    let mut l: Vec<_> = std::fs::read_dir(root).ok()?.flatten().map(|e| e.path()).collect();
    l.sort();
    let n = |p: &Path, f: &str| std::fs::read_to_string(p.join(f)).ok()?.trim().parse::<i64>().ok();
    l.iter().find_map(|p| Some((p.file_name()?.to_string_lossy().into_owned(), n(p, "brightness")?, n(p, "max_brightness").filter(|m| *m > 0)?)))
}

/// The card of the Wi-Fi, in the list of a Mac.
fn airport(s: &str) -> Option<String> {
    let after = s.split_once("Hardware Port: Wi-Fi").or_else(|| s.split_once("Hardware Port: AirPort"))?.1;
    after.lines().find_map(|l| l.trim().strip_prefix("Device:")).map(|d| d.trim().to_owned()).filter(|d| !d.is_empty())
}

fn powered(s: &str) -> Option<i64> {
    let line = s.lines().find_map(|l| l.trim().strip_prefix("Powered:"))?;
    Some(i64::from(line.trim() == "yes"))
}

/// A player in one line: its id, how it is, the song and who sings, with a tab between.
fn row(line: &str) -> Option<Track> {
    let p: Vec<&str> = line.trim_end_matches(['\r', '\n']).split('\t').collect();
    let [id, how, title, who] = p[..] else { return None };
    let short = id.rsplit('!').next().unwrap_or(id);
    let short = if short.is_empty() || short == "App" { id.split(['_', '!']).next().unwrap_or(id) } else { short };
    (!id.is_empty()).then(|| Track { id: id.to_owned(), player: known(id).unwrap_or_else(|| short.trim_end_matches(".exe").to_owned()), title: title.trim().to_owned(), who: who.trim().to_owned(), on: how.trim().eq_ignore_ascii_case("playing") })
}

/// How people call a player that has an odd name in the system.
fn known(id: &str) -> Option<String> {
    let id = id.to_lowercase();
    let l = [("spotify", "Spotify"), ("youtube", "YouTube Music"), ("msedge", "Edge"), ("microsoftedge", "Edge"), ("chrome", "Chrome"), ("chromium", "Chromium"), ("firefox", "Firefox"), ("308046b0af4a39cb", "Firefox"), ("brave", "Brave"), ("vlc", "VLC"), ("zunemusic", "Media Player"), ("applemusic", "Apple Music"), ("deezer", "Deezer"), ("tidal", "TIDAL"), ("rhythmbox", "Rhythmbox"), ("elisa", "Elisa")];
    l.iter().find(|k| id.contains(k.0)).map(|k| k.1.to_owned())
}

/// What a player of Linux told: two lines, one for each question.
fn mpris(name: &str, called: &str, said: &str) -> Option<Track> {
    let mut l = said.lines().filter_map(|l| Json::read(l.trim()));
    let how = l.next()?.text("data");
    let song = l.next().unwrap_or(Json::Null);
    let of = |k: &str| song.get("data").and_then(|d| d.get(k)).and_then(|v| v.get("data"));
    let title = of("xesam:title").and_then(Json::str).unwrap_or("").trim().to_owned();
    let who: Vec<&str> = of("xesam:artist").map_or(&[][..], Json::list).iter().filter_map(Json::str).filter(|s| !s.is_empty()).collect();
    let own = Json::read(called.trim()).map(|j| j.text("data")).filter(|s| !s.is_empty());
    let id = name.strip_prefix(MPRIS).unwrap_or(name);
    Some(Track { id: name.to_owned(), player: own.or_else(|| known(id)).unwrap_or_else(|| id.split('.').next().unwrap_or(id).to_owned()), title, who: who.join(", "), on: how == "Playing" })
}

impl Panel for Real<'_> {
    fn turn(&self, what: &str, to: i64) -> i64 {
        match what {
            "volume?" => self.sound(None),
            "volume" => {
                // Asking for a volume is asking to hear: a computer that was mute does not stay mute.
                if to > 0 {
                    self.sound(Some(Loud::Mute(false)));
                }
                self.sound(Some(Loud::At(to.clamp(0, 100))))
            }
            "mute" => self.sound(Some(Loud::Mute(to == 1))),
            "light?" => self.light(None),
            "light" => self.light(Some(to.clamp(1, 100))),
            "wifi?" => self.radio(false, None),
            "wifi" => self.radio(false, Some(to == 1)),
            "bluetooth?" => self.radio(true, None),
            "bluetooth" => self.radio(true, Some(to == 1)),
            _ => NOWAY,
        }
    }

    fn tracks(&self) -> Option<Vec<Track>> {
        if cfg!(windows) {
            self.players_windows()
        } else if cfg!(target_os = "macos") {
            Some(self.players_mac())
        } else {
            self.players_linux()
        }
    }

    fn press(&self, on: &Track, act: Act) -> bool {
        if cfg!(windows) {
            let call = match act {
                Act::Now => return true,
                Act::Pause => "TryPauseAsync",
                Act::Play => "TryPlayAsync",
                Act::Next => "TrySkipNextAsync",
                Act::Back => "TrySkipPreviousAsync",
            };
            let script = format!("{WAITS}{SESSIONS}$s=@($m.GetSessions()|Where-Object{{$_.SourceAppUserModelId -eq '{}'}})[0]\nif(Wait-Op ($s.{call}()) ([bool])){{1}}else{{0}}", on.id.replace(['\'', '’', '‘', '\n', '\r'], ""));
            return self.shell(&script).is_some_and(|s| s.trim() == "1");
        }
        if cfg!(target_os = "macos") {
            let call = match act {
                Act::Now => return true,
                Act::Pause => "pause",
                Act::Play => "play",
                Act::Next => "next track",
                Act::Back => "previous track",
            };
            return matches!(on.id.as_str(), "Spotify" | "Music") && self.ask("osascript", &["-e", &format!("tell application \"{}\" to {call}", on.id)]).is_some();
        }
        let call = match act {
            Act::Now => return true,
            Act::Pause => "Pause",
            Act::Play => "Play",
            Act::Next => "Next",
            Act::Back => "Previous",
        };
        self.bus(&["call", &on.id, "/org/mpris/MediaPlayer2", "org.mpris.MediaPlayer2.Player", call]).is_some()
    }

    fn nap(&self) {
        std::thread::sleep(Duration::from_millis(300));
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn what_each_tool_writes() {
        assert_eq!((pipe("Volume: 0.40\n"), pipe("Volume: 1.00 [MUTED]"), pipe("erro")), (Some(40), Some(0), None));
        assert_eq!((share("Volume: front-left: 26214 /  40% / -23,88 dB"), share("  Mono: Playback 45 [70%] [-9.00dB] [on]"), share("nada")), (Some(40), Some(70), None));
        assert_eq!(airport("Hardware Port: Ethernet\nDevice: en1\n\nHardware Port: Wi-Fi\nDevice: en0\nEthernet Address: 00\n").as_deref(), Some("en0"));
        assert_eq!((powered("Controller 00\n\tPowered: yes\n"), powered("\tPowered: no"), powered("No default controller available")), (Some(1), Some(0), None));
        let t = row("Spotify.exe\tPlaying\tLua Torta\tLeo\r").expect("a player");
        assert_eq!((t.player.as_str(), t.title.as_str(), t.on), ("Spotify", "Lua Torta", true));
        assert_eq!(row("Outro.exe\tPaused\t\t").map(|t| (t.player, t.on)), Some(("Outro".to_owned(), false)));
        assert!(row("lixo").is_none());
        let t = mpris("org.mpris.MediaPlayer2.firefox.instance_1", r#"{"type":"s","data":"Mozilla Firefox"}"#, "{\"type\":\"s\",\"data\":\"Playing\"}\n{\"type\":\"a{sv}\",\"data\":{\"xesam:title\":{\"type\":\"s\",\"data\":\"Lua Torta\"},\"xesam:artist\":{\"type\":\"as\",\"data\":[\"Leo\",\"Ana\"]}}}").expect("a player");
        assert_eq!((t.player.as_str(), t.title.as_str(), t.who.as_str(), t.on), ("Mozilla Firefox", "Lua Torta", "Leo, Ana", true));
    }

    #[test]
    fn the_light_of_a_screen() {
        let root = std::env::temp_dir().join(format!("boxbox-brilho-{}", std::process::id()));
        std::fs::create_dir_all(root.join("tela0")).expect("a folder");
        assert_eq!(screen_light(&root), None);
        std::fs::write(root.join("tela0/brightness"), "300\n").and_then(|()| std::fs::write(root.join("tela0/max_brightness"), "600\n")).expect("written");
        assert_eq!(screen_light(&root), Some(("tela0".to_owned(), 300, 600)));
        let _ = std::fs::remove_dir_all(root);
    }

    /// Only asked, never changed: a computer without sound, like the one of the tests, has to answer too.
    #[test]
    fn this_computer_answers() {
        let stop = AtomicBool::new(false);
        let real = Real { stop: &stop };
        for what in ["volume?", "light?", "wifi?", "bluetooth?"] {
            let v = real.turn(what, 0);
            assert!((NOWAY..=150).contains(&v), "{what}: {v}");
        }
        println!("players: {:?}", real.tracks().map(|l| l.len()));
    }
}
