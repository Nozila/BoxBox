using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// One thing a hand did on the covered computer. Kind: 0 moved, 1 pressed the button of the mouse, 2 a key, 3 the lock of Windows was asked with its own keys.
    struct CloakInput { public int Kind, X, Y, Key, Scan; public bool Shift, Alt, Caps, Abs; }

    /// Holds the keyboard and the mouse while the cover is there. What the agent and the phone send carries a mark and goes through; everything else stops here. Never with a game open: there the cover does not hold anything.
    sealed class CloakHold : IDisposable
    {
        delegate IntPtr Seen(int code, IntPtr what, IntPtr data); [DllImport("user32", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int kind, Seen s, IntPtr module, uint thread); [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h); [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr what, IntPtr data); [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n); [DllImport("user32")] static extern short GetKeyState(int k);
        [StructLayout(LayoutKind.Sequential)] internal struct At { public int X, Y; } [DllImport("user32")] static extern bool GetCursorPos(out At p); [DllImport("user32")] static extern IntPtr WindowFromPoint(At p); [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        readonly object gate = new object(); readonly List<CloakInput> waiting = new List<CloakInput>(); readonly HashSet<int> down = new HashSet<int>(); readonly Action wake; Thread thread; ApplicationContext loop; Seen keys, mouse; IntPtr keysAt, mouseAt; int buttons; bool shift, alt, win;
        /// Asking: the dialog of Windows is open, and what goes to it, and only to it, passes without being looked at.
        internal volatile bool Asking, Touched, Ready, Failed; internal int Beat = Environment.TickCount, Heard = Environment.TickCount - 60000, Ours = Environment.TickCount - 60000;
        internal CloakHold(Action wake) { this.wake = wake; }
        internal void Start()
        {
            thread = new Thread(delegate()
            {
                using (Pixels.Real()) { keys = Key; mouse = Mouse_; keysAt = SetWindowsHookEx(13, keys, GetModuleHandle(null), 0); mouseAt = SetWindowsHookEx(14, mouse, GetModuleHandle(null), 0); Failed = keysAt == IntPtr.Zero || mouseAt == IntPtr.Zero; Ready = true; loop = new ApplicationContext(); System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 1000; t.Tick += delegate { Beat = Environment.TickCount; if (stop) loop.ExitThread(); }; t.Start(); if (!stop) Application.Run(loop); t.Dispose(); Loose(); }
            }); thread.IsBackground = true; thread.Priority = ThreadPriority.Highest; thread.SetApartmentState(ApartmentState.STA); thread.Start(); // Windows takes the hold away from who answers late
        }
        volatile bool stop; void Loose() { lock (gate) { if (keysAt != IntPtr.Zero) UnhookWindowsHookEx(keysAt); if (mouseAt != IntPtr.Zero) UnhookWindowsHookEx(mouseAt); keysAt = mouseAt = IntPtr.Zero; } }
        /// Lets go at once.
        public void Dispose() { stop = true; if (thread != null && thread.IsAlive && loop != null) { ApplicationContext l = loop; try { l.ExitThread(); } catch (InvalidOperationException) { } } }
        internal List<CloakInput> Take() { lock (gate) { List<CloakInput> l = new List<CloakInput>(waiting); waiting.Clear(); return l; } }
        void Give(CloakInput i) { lock (gate) { int n = waiting.Count; if (i.Kind == 0 && n > 0 && waiting[n - 1].Kind == 0) { CloakInput w = waiting[n - 1]; i.X += w.X; i.Y += w.Y; waiting[n - 1] = i; } else if (n < 400) waiting.Add(i); if (n > 0) return; } wake(); }
        /// Where this event goes, from its numbers. Pure, for the tests. mark: what its sender left on it.
        internal static bool Passes(long mark, bool asking, bool toWindows) { return mark == Takeover.Stamp || asking && toWindows; }
        internal static bool Finger(long mark) { return (mark & 0xFFFFFF00) == 0xFF515700; } // what Windows leaves on what a finger or a pen became
        IntPtr Key(int code, IntPtr what, IntPtr data)
        {
            if (code < 0 || stop) return CallNextHookEx(IntPtr.Zero, code, what, data); int k = Marshal.ReadInt32(data), scan = Marshal.ReadInt32(data, 4), flags = Marshal.ReadInt32(data, 8); long mark = Marshal.ReadIntPtr(data, 16).ToInt64(); bool up = (flags & 0x80) != 0; if (mark == Takeover.Stamp) { Ours = Environment.TickCount; return CallNextHookEx(IntPtr.Zero, code, what, data); } Heard = Environment.TickCount; if (Passes(mark, Asking, Asking && CloakSeen.Is(GetForegroundWindow()))) return CallNextHookEx(IntPtr.Zero, code, what, data);
            if (k == 0x10 || k == 0xA0 || k == 0xA1) shift = !up; if (k == 0x12 || k == 0xA4 || k == 0xA5) alt = !up; if (k == 0x5B || k == 0x5C) win = !up; if (up) { lock (down) if (!down.Remove(k)) return CallNextHookEx(IntPtr.Zero, code, what, data); return new IntPtr(1); } /* a key that was already down when the cover came is let up, or it would stay down for the others */ lock (down) down.Add(k);
            CloakInput i = new CloakInput(); i.Kind = win && k == 0x4C ? 3 : 2; i.Key = k; i.Scan = scan; i.Shift = shift; i.Alt = alt; i.Caps = (GetKeyState(0x14) & 1) != 0; Give(i); return new IntPtr(1);
        }
        IntPtr Mouse_(int code, IntPtr what, IntPtr data)
        {
            if (code < 0 || stop) return CallNextHookEx(IntPtr.Zero, code, what, data); int m = what.ToInt32(); At p = new At { X = Marshal.ReadInt32(data), Y = Marshal.ReadInt32(data, 4) }; long mark = Marshal.ReadIntPtr(data, 24).ToInt64(); if (mark == Takeover.Stamp) { Ours = Environment.TickCount; return CallNextHookEx(IntPtr.Zero, code, what, data); } Heard = Environment.TickCount; if (Asking && (m == 0x200 || CloakSeen.Is(WindowFromPoint(p)))) return CallNextHookEx(IntPtr.Zero, code, what, data); if (Finger(mark)) Touched = true;
            At now; GetCursorPos(out now); CloakInput i = new CloakInput(); i.X = p.X - now.X; i.Y = p.Y - now.Y; if (m == 0x200) { if (i.X != 0 || i.Y != 0) Give(i); return new IntPtr(1); } bool press = m == 0x201 || m == 0x204 || m == 0x207 || m == 0x20B, lift = m == 0x202 || m == 0x205 || m == 0x208 || m == 0x20C; if (press) { buttons++; i.Kind = 1; i.Abs = Finger(mark); i.X = p.X; i.Y = p.Y; i.Key = m == 0x201 ? 1 : 2; Give(i); return new IntPtr(1); } if (lift) { if (buttons == 0) return CallNextHookEx(IntPtr.Zero, code, what, data); buttons--; } return new IntPtr(1);
        }
    }

    /// The dialog of Windows itself, and nobody that only looks like it: the program has to be the one inside the folder of Windows.
    static class CloakSeen
    {
        [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr w, out int id); [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, int how); [DllImport("kernel32")] static extern IntPtr OpenProcess(uint how, bool inherit, int id); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, int how, StringBuilder s, ref int n); [DllImport("advapi32")] static extern bool OpenProcessToken(IntPtr p, uint how, out IntPtr t); [DllImport("advapi32")] static extern bool GetTokenInformation(IntPtr t, int what, out int v, int n, out int m);
        static readonly Dictionary<int, string> names = new Dictionary<int, string>();
        internal static string Path_(IntPtr w) { int id; GetWindowThreadProcessId(w, out id); return id == 0 ? "" : Of(id); }
        static string Of(int id) { lock (names) { string s; if (names.TryGetValue(id, out s)) return s; if (names.Count > 200) names.Clear(); s = ""; IntPtr p = OpenProcess(0x1000, false, id); if (p != IntPtr.Zero) { StringBuilder b = new StringBuilder(520); int n = 520; if (QueryFullProcessImageName(p, 0, b, ref n)) s = b.ToString(); CloseHandle(p); } names[id] = s; return s; } }
        internal static void Forget() { lock (names) names.Clear(); }
        internal static bool Ask(string path) { return string.Equals(path, Path.Combine(Environment.SystemDirectory, "CredentialUIBroker.exe"), StringComparison.OrdinalIgnoreCase); }
        internal static bool Is(IntPtr w) { return w != IntPtr.Zero && Ask(Path_(GetAncestor(w, 2))); }
        /// The part of Windows that shows the notices.
        internal static bool Notices(string path) { return Path.GetFileName(path ?? "").Equals("ShellExperienceHost.exe", StringComparison.OrdinalIgnoreCase) && (path ?? "").StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase); }
        /// A program opened as administrator is above us: Windows does not let anybody below hold the keyboard while it is in front.
        internal static bool Above(IntPtr w)
        {
            int id; if (w == IntPtr.Zero) return false; GetWindowThreadProcessId(w, out id); if (id == 0 || Self) return false; IntPtr p = OpenProcess(0x1000, false, id), t; if (p == IntPtr.Zero) return false; try { if (!OpenProcessToken(p, 8, out t)) return true; try { int v, n; return GetTokenInformation(t, 20, out v, 4, out n) && v != 0; } finally { CloseHandle(t); } } finally { CloseHandle(p); }
        }
        static bool? self; static bool Self { get { if (self == null) using (System.Security.Principal.WindowsIdentity i = System.Security.Principal.WindowsIdentity.GetCurrent()) self = new System.Security.Principal.WindowsPrincipal(i).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); return self.Value; } }
    }
}
