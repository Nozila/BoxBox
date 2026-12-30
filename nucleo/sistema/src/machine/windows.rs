use super::nvml::{Library, Nvml};
use super::{Battery, Card, Reading, Room, Ticks};
use std::ffi::{c_void, CStr};
use std::io;
use std::mem::{size_of, zeroed};
use std::os::windows::ffi::OsStrExt;
use std::path::Path;
use std::ptr::{null, null_mut};
use windows_sys::Wdk::Graphics::Direct3D::{
    D3DKMTCloseAdapter, D3DKMTEnumAdapters2, D3DKMTQueryAdapterInfo, D3DKMT_ADAPTERINFO, D3DKMT_ADAPTERREGISTRYINFO, D3DKMT_ADAPTER_PERFDATA,
    D3DKMT_CLOSEADAPTER, D3DKMT_ENUMADAPTERS2, D3DKMT_QUERYADAPTERINFO, D3DKMT_SEGMENTSIZEINFO, KMTQAITYPE_ADAPTERPERFDATA,
    KMTQAITYPE_ADAPTERREGISTRYINFO, KMTQAITYPE_GETSEGMENTSIZE,
};
use windows_sys::Win32::Foundation::{FreeLibrary, FILETIME, HMODULE};
use windows_sys::Win32::Storage::FileSystem::GetDiskFreeSpaceExW;
use windows_sys::Win32::System::LibraryLoader::{GetProcAddress, LoadLibraryExW, LOAD_LIBRARY_SEARCH_SYSTEM32};
use windows_sys::Win32::System::Performance::{
    PdhAddEnglishCounterW, PdhCloseQuery, PdhCollectQueryData, PdhGetFormattedCounterArrayW, PdhOpenQueryW, PDH_CSTATUS_NEW_DATA,
    PDH_FMT_COUNTERVALUE_ITEM_W, PDH_FMT_DOUBLE, PDH_HCOUNTER, PDH_HQUERY,
};
use windows_sys::Win32::System::Power::{GetSystemPowerStatus, SYSTEM_POWER_STATUS};
use windows_sys::Win32::System::SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX};
use windows_sys::Win32::System::Threading::GetSystemTimes;

pub(super) fn ticks() -> io::Result<Ticks> {
    let zero = FILETIME { dwLowDateTime: 0, dwHighDateTime: 0 };
    let (mut idle, mut kernel, mut user) = (zero, zero, zero);
    // SAFETY: the three are ours and live through the call.
    if unsafe { GetSystemTimes(&mut idle, &mut kernel, &mut user) } == 0 {
        return Err(io::Error::last_os_error());
    }
    let whole = |t: FILETIME| u64::from(t.dwHighDateTime) << 32 | u64::from(t.dwLowDateTime);
    // The time of the kernel already has the idle one in it.
    Ok(Ticks { idle: whole(idle), all: whole(kernel) + whole(user) })
}

pub(super) fn memory() -> io::Result<Room> {
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut m: MEMORYSTATUSEX = unsafe { zeroed() };
    m.dwLength = size_of::<MEMORYSTATUSEX>() as u32;
    // SAFETY: `m` is ours, lives through the call and says its own size.
    if unsafe { GlobalMemoryStatusEx(&mut m) } == 0 {
        return Err(io::Error::last_os_error());
    }
    Ok(Room { total: m.ullTotalPhys, free: m.ullAvailPhys })
}

pub(super) fn disk(folder: &Path) -> io::Result<Room> {
    let path: Vec<u16> = folder.as_os_str().encode_wide().chain([0]).collect();
    let (mut free, mut total) = (0, 0);
    // SAFETY: `path` ends in zero, and the numbers are ours and live through the call. The one that is null is not wanted.
    if unsafe { GetDiskFreeSpaceExW(path.as_ptr(), &mut free, &mut total, null_mut()) } == 0 {
        return Err(io::Error::last_os_error());
    }
    Ok(Room { total, free })
}

fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}

/// A library of the folder of Windows, let go when this goes away.
struct Open(HMODULE);

impl Library for Open {
    fn find(&self, name: &CStr) -> Option<*const c_void> {
        // SAFETY: the library is open while this lives, and the name ends in zero.
        unsafe { GetProcAddress(self.0, name.as_ptr().cast()) }.map(|f| f as *const c_void)
    }
}

impl Drop for Open {
    fn drop(&mut self) {
        // SAFETY: it is what `LoadLibraryExW` gave, and it is let go only here.
        unsafe { FreeLibrary(self.0) };
    }
}

fn nvidia() -> Option<Nvml<Open>> {
    let name = wide("nvml.dll");
    // SAFETY: the name ends in zero. Only the folder of Windows is looked in, where the driver puts it.
    let lib = unsafe { LoadLibraryExW(name.as_ptr(), null_mut(), LOAD_LIBRARY_SEARCH_SYSTEM32) };
    if lib.is_null() { None } else { Nvml::open(Open(lib)) }
}

/// The counters of Windows. Most of them are the difference between two moments.
struct Counters(PDH_HQUERY);

impl Counters {
    fn open() -> Option<Counters> {
        let mut q = null_mut();
        // SAFETY: `q` is ours and lives through the call.
        (unsafe { PdhOpenQueryW(null(), 0, &mut q) } == 0).then_some(Counters(q))
    }

    fn add(&self, path: &str) -> Option<PDH_HCOUNTER> {
        let (path, mut c) = (wide(path), null_mut());
        // SAFETY: the query is open, the path ends in zero, and `c` is ours and lives through the call.
        (unsafe { PdhAddEnglishCounterW(self.0, path.as_ptr(), 0, &mut c) } == 0).then_some(c)
    }

    fn collect(&self) -> bool {
        // SAFETY: the query is open.
        unsafe { PdhCollectQueryData(self.0) == 0 }
    }

    /// Every instance of a counter that has a value now. It may go over a hundred, as the clock with boost does.
    fn each(&self, counter: PDH_HCOUNTER) -> Vec<(String, f64)> {
        // PDH_FMT_NOCAP100 of pdh.h, that windows-sys does not have.
        const HOW: u32 = PDH_FMT_DOUBLE | 0x8000;
        let (mut size, mut many) = (0u32, 0u32);
        // SAFETY: with no room given it only says how much it needs.
        unsafe { PdhGetFormattedCounterArrayW(counter, HOW, &mut size, &mut many, null_mut()) };
        if size == 0 || size > 1 << 21 {
            return Vec::new();
        }
        // The items come first and their names after them. In eights, so that the numbers are where they have to be.
        let mut room = vec![0u64; (size as usize).div_ceil(8)];
        let items: *mut PDH_FMT_COUNTERVALUE_ITEM_W = room.as_mut_ptr().cast();
        // SAFETY: `items` has `size` bytes, that are ours and live through the call.
        if unsafe { PdhGetFormattedCounterArrayW(counter, HOW, &mut size, &mut many, items) } != 0 {
            return Vec::new();
        }
        let mut l = Vec::new();
        for i in 0..many as usize {
            // SAFETY: it wrote this many items at the beginning of `room`, that is still here.
            let item = unsafe { &*items.add(i) };
            if item.FmtValue.CStatus <= PDH_CSTATUS_NEW_DATA {
                // SAFETY: the name is inside of `room` and ends in zero, and a double was asked for.
                l.push(unsafe { (text(item.szName), item.FmtValue.Anonymous.doubleValue) });
            }
        }
        l
    }
}

impl Drop for Counters {
    fn drop(&mut self) {
        // SAFETY: it is open, and it is closed only here.
        unsafe { PdhCloseQuery(self.0) };
    }
}

/// How much one program draws in three dimensions, in percent: `Busy` of src/Monitor.cs. Something is open while it is looked at.
pub struct Drawing(Option<(Counters, PDH_HCOUNTER)>);

impl Drawing {
    pub fn of(process: u32) -> Drawing {
        let open = || {
            let all = Counters::open()?;
            let one = all.add(&format!(r"\GPU Engine(pid_{process}_*engtype_3D)\Utilization Percentage"))?;
            all.collect();
            Some((all, one))
        };
        Drawing(open())
    }

    /// Since the last time. 0 when Windows does not tell.
    pub fn now(&self) -> f64 {
        let told = self.0.as_ref().filter(|(all, _)| all.collect());
        told.map_or(0.0, |(all, one)| all.each(*one).iter().map(|(_, v)| v.min(100.0)).sum())
    }
}

/// # Safety
/// It has to end in zero.
unsafe fn text(from: *const u16) -> String {
    let mut n = 0;
    // SAFETY: the caller promises a zero, and nothing is read after it.
    while unsafe { *from.add(n) } != 0 {
        n += 1;
    }
    // SAFETY: these were just read.
    String::from_utf16_lossy(unsafe { std::slice::from_raw_parts(from, n) })
}

/// A graphics chip as Windows itself knows it, whoever made it. `Adapter` of src/Adapter.cs.
struct Adapter {
    handle: u32,
    name: String,
    memory: u64,
    busy: Option<PDH_HCOUNTER>,
    held: Option<PDH_HCOUNTER>,
}

impl Adapter {
    fn ask<T: Copy>(handle: u32, kind: i32) -> Option<T> {
        // SAFETY: it is only called for plain structures of numbers, and all zeros is a valid one.
        let mut data: T = unsafe { zeroed() };
        let mut q = D3DKMT_QUERYADAPTERINFO { hAdapter: handle, Type: kind, pPrivateDriverData: (&raw mut data).cast(), PrivateDriverDataSize: size_of::<T>() as u32 };
        // SAFETY: `q` says where `data` is and how large, and both are ours and live through the call.
        (unsafe { D3DKMTQueryAdapterInfo(&mut q) } == 0).then_some(data)
    }

    /// The ones that are a chip. What Windows draws by itself, and the screens that do not exist, are left out.
    fn all(counters: Option<&Counters>) -> Vec<Adapter> {
        let mut list = [D3DKMT_ADAPTERINFO::default(); 16];
        let mut e = D3DKMT_ENUMADAPTERS2 { NumAdapters: list.len() as u32, pAdapters: list.as_mut_ptr() };
        // SAFETY: `e` says where `list` is and how many fit in it, and both are ours and live through the call.
        if unsafe { D3DKMTEnumAdapters2(&mut e) } != 0 {
            return Vec::new();
        }
        let mut l = Vec::new();
        for a in &list[..(e.NumAdapters as usize).min(list.len())] {
            let mut one = Adapter { handle: a.hAdapter, name: String::new(), memory: 0, busy: None, held: None };
            let named = Adapter::ask::<D3DKMT_ADAPTERREGISTRYINFO>(one.handle, KMTQAITYPE_ADAPTERREGISTRYINFO);
            one.name = named.map_or(String::new(), |n| String::from_utf16_lossy(n.AdapterString.split(|c| *c == 0).next().unwrap_or(&[])));
            one.memory = Adapter::ask::<D3DKMT_SEGMENTSIZEINFO>(one.handle, KMTQAITYPE_GETSEGMENTSIZE).map_or(0, |s| s.DedicatedVideoMemorySize);
            if one.memory == 0 || one.name.contains("Basic Render") {
                continue;
            }
            let luid = format!("luid_0x{:08X}_0x{:08X}_phys_0", a.AdapterLuid.HighPart, a.AdapterLuid.LowPart);
            one.busy = counters.and_then(|c| c.add(&format!(r"\GPU Engine(*{luid}*engtype_3D)\Utilization Percentage")));
            one.held = counters.and_then(|c| c.add(&format!(r"\GPU Adapter Memory({luid}*)\Dedicated Usage")));
            l.push(one);
        }
        l
    }

    fn read(&self, counters: Option<&Counters>) -> Card {
        let sum = |c: Option<PDH_HCOUNTER>| {
            let all = counters.zip(c).map(|(q, c)| q.each(c)).unwrap_or_default();
            (!all.is_empty()).then(|| all.iter().map(|(_, v)| v).sum::<f64>())
        };
        let now = Adapter::ask::<D3DKMT_ADAPTER_PERFDATA>(self.handle, KMTQAITYPE_ADAPTERPERFDATA);
        let used = sum(self.held).map(|u| (u.max(0.0) as u64).min(self.memory));
        Card {
            name: self.name.clone(),
            busy: sum(self.busy).map(|b| (b / 100.0).clamp(0.0, 1.0)),
            celsius: now.map(|n| f64::from(n.Temperature) / 10.0).filter(|t| *t > 5.0 && *t < 125.0),
            memory: used.map(|used| Room { total: self.memory, free: self.memory - used }),
            // Zero is also what a driver that does not know it says.
            rpm: now.map(|n| n.FanRPM).filter(|r| *r > 0 && *r < 20_000),
            ..Card::default()
        }
    }
}

impl Drop for Adapter {
    fn drop(&mut self) {
        // SAFETY: the handle came from Windows, and it is let go only here.
        unsafe { D3DKMTCloseAdapter(&D3DKMT_CLOSEADAPTER { hAdapter: self.handle }) };
    }
}

pub(super) fn battery() -> Battery {
    // SAFETY: it is a plain structure of numbers, and all zeros is a valid one.
    let mut b: SYSTEM_POWER_STATUS = unsafe { zeroed() };
    // SAFETY: `b` is ours and lives through the call.
    if unsafe { GetSystemPowerStatus(&mut b) } == 0 {
        return Battery::Unknown;
    }
    super::powered(b.ACLineStatus, b.BatteryFlag, b.BatteryLifePercent)
}

/// The temperature of the processor and the other fans need a driver or the maker of the computer: the zones that Windows shows are
/// often a fixed number, and one reading does not tell which ones are.
pub(super) struct Meter {
    before: Option<Ticks>,
    adapters: Vec<Adapter>,
    speed: Option<PDH_HCOUNTER>,
    nominal: Option<PDH_HCOUNTER>,
    counters: Option<Counters>,
}

impl Meter {
    pub(super) fn open() -> Meter {
        let counters = Counters::open();
        let adapters = Adapter::all(counters.as_ref());
        let add = |path: &str| counters.as_ref().and_then(|c| c.add(path));
        let speed = add(r"\Processor Information(*)\% Processor Performance");
        let nominal = add(r"\Processor Information(0,0)\Processor Frequency");
        if let Some(c) = &counters {
            c.collect();
        }
        Meter { before: ticks().ok(), adapters, speed, nominal, counters }
    }

    /// The core that is running the fastest now.
    fn clock(&self) -> Option<f64> {
        let c = self.counters.as_ref()?;
        let nominal = c.each(self.nominal?).first()?.1;
        let most = c.each(self.speed?).into_iter().filter(|(n, _)| !n.contains("_Total")).map(|(_, v)| v).reduce(f64::max)?;
        Some(nominal * most / 100.0).filter(|m| *m > 1.0)
    }

    pub(super) fn read(&mut self) -> Reading {
        let now = ticks().ok();
        let busy = now.zip(std::mem::replace(&mut self.before, now)).and_then(|(now, before)| now.since(before));
        let counters = self.counters.as_ref().filter(|c| c.collect());
        let mut cards: Vec<Card> = self.adapters.iter().map(|a| a.read(counters)).collect();
        if cards.iter().any(|c| c.name.contains("NVIDIA")) {
            super::joined(&mut cards, nvidia().map(|n| n.cards()).unwrap_or_default());
        }
        Reading { busy, mhz: counters.and_then(|_| self.clock()), celsius: None, fans: Vec::new(), cards, battery: battery() }
    }
}
