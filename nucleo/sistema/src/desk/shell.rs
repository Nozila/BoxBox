//! The programs of the Start menu, as Windows itself lists them, and the shortcuts of the desktop: `Apps.Shell_` and `Apps.Desk` of
//! src/Agent.cs. Nothing is opened here.
use super::com::{Com, Object};
use super::Shortcut;
use std::ffi::{c_void, OsString};
use std::mem::zeroed;
use std::os::windows::ffi::{OsStrExt, OsStringExt};
use std::path::{Path, PathBuf};
use std::ptr::null_mut;
use std::sync::mpsc::channel;
use std::thread;
use std::time::Duration;
use windows_sys::core::GUID;
use windows_sys::Win32::System::Com::{CoCreateInstance, CoInitializeEx, CoTaskMemFree, CoUninitialize, CLSCTX_INPROC_SERVER, COINIT_APARTMENTTHREADED};
use windows_sys::Win32::UI::Shell::{BHID_EnumItems, FOLDERID_AppsFolder, FOLDERID_Desktop, FOLDERID_PublicDesktop, SHGetKnownFolderItem, SHGetKnownFolderPath, ShellLink};

const ITEM: GUID = GUID::from_u128(0x43826d1e_e718_42ee_bc55_a1e261c37bfe);
const ITEMS: GUID = GUID::from_u128(0x70629033_e363_4a28_a567_0db78006e6d7);
const LINK: GUID = GUID::from_u128(0x000214f9_0000_0000_c000_000000000046);
const FILE: GUID = GUID::from_u128(0x0000010b_0000_0000_c000_000000000046);
/// The name that a person sees, and the one that opens it from its folder.
const SHOWN: i32 = 0;
const INNER: i32 = 0x8001_8001_u32 as i32;
/// More than any menu has.
const MOST: usize = 3000;

interface!(Item {
    bind = 3 (context: Object, how: *const GUID, form: *const GUID) -> Object;
    name = 5 (how: i32) -> *mut u16;
});
interface!(Items {});
orders!(Items { next = 3 (many: u32, to: *mut Object, got: *mut u32); });
interface!(Link { form = 0 (form: *const GUID) -> Object; });
orders!(Link { path = 3 (to: *mut u16, many: i32, about: *mut c_void, how: u32); });
interface!(File {});
orders!(File { load = 5 (file: *const u16, how: u32); });

/// A text that Windows gave to be let go of here.
fn taken(at: *mut u16) -> OsString {
    if at.is_null() {
        return OsString::new();
    }
    // SAFETY: Windows gave it with a zero at the end, nothing is read after that, and it is let go of once, after it is copied.
    unsafe {
        let n = (0..).take_while(|i| *at.add(*i) != 0).count();
        let all = OsString::from_wide(std::slice::from_raw_parts(at, n));
        CoTaskMemFree(at.cast::<c_void>().cast_const());
        all
    }
}

fn said(at: Option<*mut u16>) -> String {
    at.map(taken).unwrap_or_default().to_string_lossy().into_owned()
}

fn menu() -> Option<Vec<Shortcut>> {
    let mut p = null_mut();
    // SAFETY: the two names live through the call, and `p` is ours. What comes is an object of the form that was asked.
    let good = unsafe { SHGetKnownFolderItem(&FOLDERID_AppsFolder, 0, null_mut(), &ITEM, &mut p) } >= 0;
    let folder = Item(Com::new(p).filter(|_| good)?);
    let items = Items(Com::new(folder.bind(null_mut(), &BHID_EnumItems, &ITEMS)?)?);
    let mut l = Vec::new();
    while l.len() < MOST {
        let (mut one, mut got) = (null_mut(), 0);
        if !items.next(1, &mut one, &mut got) || got == 0 {
            break;
        }
        let Some(item) = Com::new(one).map(Item) else { break };
        let (name, id) = (said(item.name(SHOWN)), said(item.name(INNER)));
        if !name.is_empty() && !id.is_empty() {
            l.push(Shortcut { name, id, leads: None });
        }
    }
    Some(l)
}

fn folder(which: &GUID) -> Option<PathBuf> {
    let mut at = null_mut();
    // SAFETY: the name lives through the call, and `at` is ours. It is let go of also when it did not go well, as Windows asks.
    let good = unsafe { SHGetKnownFolderPath(which, 0, null_mut(), &mut at) } >= 0;
    let path = PathBuf::from(taken(at));
    (good && path.is_absolute()).then_some(path)
}

/// Where a shortcut leads. "" when it does not say.
fn leads(file: &Path) -> String {
    let find = || {
        let mut p = null_mut();
        // SAFETY: the two names live through the call, and `p` is ours. What comes is an object of the form that was asked.
        let good = unsafe { CoCreateInstance(&ShellLink, null_mut(), CLSCTX_INPROC_SERVER, &LINK, &mut p) } >= 0;
        let link = Link(Com::new(p).filter(|_| good)?);
        let from = File(Com::new(link.form(&FILE)?)?);
        let wide: Vec<u16> = file.as_os_str().encode_wide().chain([0]).collect();
        let mut b = [0u16; 1024];
        let good = from.load(wide.as_ptr(), 0) && link.path(b.as_mut_ptr(), b.len() as i32, null_mut(), 0);
        good.then(|| String::from_utf16_lossy(b.split(|c| *c == 0).next().unwrap_or(&[])))
    };
    find().unwrap_or_default()
}

/// The shortcuts of these folders that are not in the list yet.
fn loose(l: &mut Vec<Shortcut>, folders: &[PathBuf]) {
    for file in folders.iter().filter_map(|f| std::fs::read_dir(f).ok()).flat_map(|d| d.flatten()).map(|f| f.path()) {
        let kind = file.extension().map(|e| e.to_string_lossy().to_lowercase()).unwrap_or_default();
        let name = file.file_stem().map(|s| s.to_string_lossy().into_owned()).unwrap_or_default();
        if !matches!(kind.as_str(), "lnk" | "url") || l.len() >= MOST || l.iter().any(|x| x.name.to_lowercase() == name.to_lowercase()) {
            continue;
        }
        let leads = if kind == "lnk" { leads(&file) } else { String::new() };
        l.push(Shortcut { name, id: file.to_string_lossy().into_owned(), leads: Some(leads) });
    }
}

/// In a thread of its own, with the kind of apartment that the shell asks for. Nothing of COM leaves it.
fn alone<T: Send + 'static>(f: impl FnOnce() -> T + Send + 'static) -> Option<T> {
    let (send, wait) = channel();
    let run = move || {
        // SAFETY: it takes only a number, and is undone below, by this same thread, after everything that `f` made is gone.
        let good = unsafe { CoInitializeEx(std::ptr::null(), COINIT_APARTMENTTHREADED as u32) } >= 0;
        if good {
            let got = f();
            // SAFETY: as above.
            unsafe { CoUninitialize() };
            // Nobody waits any more when it is late.
            let _ = send.send(got);
        }
    };
    thread::Builder::new().spawn(run).ok()?;
    wait.recv_timeout(Duration::from_secs(20)).ok()
}

pub(super) fn programs() -> Vec<Shortcut> {
    alone(|| {
        let mut l = menu().unwrap_or_default();
        loose(&mut l, &[&FOLDERID_Desktop, &FOLDERID_PublicDesktop].into_iter().filter_map(folder).collect::<Vec<_>>());
        l
    })
    .unwrap_or_default()
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::process::Command;

    /// Shortcuts made here, that lead to a file that was made up. None of them is opened.
    #[test]
    fn a_shortcut_says_where_it_leads() {
        let at = std::env::temp_dir().join(format!("boxbox-atalhos-{}", std::process::id()));
        std::fs::create_dir_all(&at).expect("a folder");
        std::fs::write(at.join("lua.exe"), "nada").expect("a file");
        std::fs::write(at.join("Site da Ana.url"), "[InternetShortcut]\nURL=https://exemplo.com\n").expect("a file");
        std::fs::write(at.join("Notas.txt"), "x").expect("a file");
        std::fs::write(at.join("Quebrado.lnk"), "x").expect("a file");
        let make = "$s = (New-Object -ComObject WScript.Shell).CreateShortcut($env:TESTE + '\\Lua Torta.lnk'); $s.TargetPath = $env:TESTE + '\\lua.exe'; $s.Save()";
        let made = Command::new("powershell.exe").args(["-NoProfile", "-NonInteractive", "-Command", make]).env("TESTE", &at).status();
        assert!(made.expect("PowerShell").success());
        let from = at.clone();
        let mut l = alone(move || {
            let mut l = vec![Shortcut { name: "site da ana".to_owned(), ..Shortcut::default() }];
            loose(&mut l, &[from]);
            l
        })
        .expect("an answer");
        l.sort_by(|a, b| a.name.cmp(&b.name));
        let told: Vec<(&str, String)> = l.iter().map(|s| (s.name.as_str(), s.leads.as_deref().unwrap_or("-").rsplit('\\').next().unwrap_or("").to_owned())).collect();
        assert_eq!(told, [("Lua Torta", "lua.exe".to_owned()), ("Quebrado", String::new()), ("site da ana", "-".to_owned())]);
        let _ = std::fs::remove_dir_all(at);
    }

    /// Only counts: the names are of whoever uses the computer.
    #[test]
    fn the_start_menu_has_programs() {
        let l = programs();
        println!("programas: {}", l.len());
        assert!(!l.is_empty() && l.iter().all(|s| !s.name.is_empty() && !s.id.is_empty()));
    }
}
