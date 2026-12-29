//! What Windows and the programs wrote about themselves, only to read. The other systems have nothing like it, and answer nothing.

/// Where to look: what is of this person, of the computer, or of the kinds of files and addresses.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Hive {
    Person,
    Computer,
    Kinds,
}

#[cfg(windows)]
mod system {
    use super::Hive;
    use std::ptr::{null, null_mut};
    use windows_sys::Win32::System::Registry::{
        RegCloseKey, RegEnumKeyExW, RegGetValueW, RegOpenKeyExW, HKEY, HKEY_CLASSES_ROOT, HKEY_CURRENT_USER, HKEY_LOCAL_MACHINE, KEY_ENUMERATE_SUB_KEYS, RRF_RT_REG_SZ,
    };

    fn root(hive: Hive) -> HKEY {
        match hive {
            Hive::Person => HKEY_CURRENT_USER,
            Hive::Computer => HKEY_LOCAL_MACHINE,
            Hive::Kinds => HKEY_CLASSES_ROOT,
        }
    }

    fn wide(s: &str) -> Vec<u16> {
        s.encode_utf16().chain([0]).collect()
    }

    pub fn text(hive: Hive, key: &str, name: &str) -> Option<String> {
        let (key, name, mut b) = (wide(key), wide(name), vec![0u16; 4096]);
        let mut size = (b.len() * 2) as u32;
        // SAFETY: the two names end in zero. It writes at most `size` bytes in `b`, that is ours, and everything lives through the call.
        let r = unsafe { RegGetValueW(root(hive), key.as_ptr(), name.as_ptr(), RRF_RT_REG_SZ, null_mut(), b.as_mut_ptr().cast(), &mut size) };
        (r == 0).then(|| String::from_utf16_lossy(b.split(|c| *c == 0).next().unwrap_or(&[])))
    }

    pub fn keys(hive: Hive, key: &str) -> Vec<String> {
        let (key, mut open, mut l) = (wide(key), null_mut(), Vec::new());
        // SAFETY: the name ends in zero, and `open` is ours. What it opens is closed below.
        if unsafe { RegOpenKeyExW(root(hive), key.as_ptr(), 0, KEY_ENUMERATE_SUB_KEYS, &mut open) } != 0 {
            return l;
        }
        for i in 0..10_000 {
            let mut b = [0u16; 256];
            let mut n = b.len() as u32;
            // SAFETY: the key is open. It writes at most `n` letters in `b`, that is ours, and says how many they were.
            if unsafe { RegEnumKeyExW(open, i, b.as_mut_ptr(), &mut n, null(), null_mut(), null_mut(), null_mut()) } != 0 {
                break;
            }
            l.push(String::from_utf16_lossy(&b[..(n as usize).min(b.len())]));
        }
        // SAFETY: it was opened above, and is closed once.
        unsafe { RegCloseKey(open) };
        l
    }
}

#[cfg(not(windows))]
mod system {
    use super::Hive;

    pub fn text(_: Hive, _: &str, _: &str) -> Option<String> {
        None
    }

    pub fn keys(_: Hive, _: &str) -> Vec<String> {
        Vec::new()
    }
}

/// A text. With no name it is the one of the key itself.
pub fn text(hive: Hive, key: &str, name: &str) -> Option<String> {
    system::text(hive, key, name)
}

/// The keys inside of this one.
pub fn keys(hive: Hive, key: &str) -> Vec<String> {
    system::keys(hive, key)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn what_every_windows_has() {
        const VERSION: &str = r"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        assert_eq!(text(Hive::Computer, VERSION, "ProductName").is_some_and(|n| n.contains("Windows")), cfg!(windows));
        assert_eq!(keys(Hive::Computer, r"SOFTWARE\Microsoft").iter().any(|k| k == "Windows"), cfg!(windows));
        assert!(text(Hive::Person, r"Software\Nada Disso", "x").is_none() && keys(Hive::Kinds, "nada disso").is_empty());
        assert_eq!(text(Hive::Kinds, ".txt", "").is_some_and(|k| !k.is_empty()), cfg!(windows));
    }
}
