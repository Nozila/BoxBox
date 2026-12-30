using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BoxBox
{
    /// When each part may rest. Only rules, with nothing of the computer inside, so that every one of them has a test.
    /// The warnings, the temperature limit, the clock of the graphics card and the voice are not here: they never slow down.
    internal static class Repose
    {
        internal const double Budget = 60, Turn = 9, Gone = 120; // Budget: milliseconds of processor per second the light may use; Turn: degrees of the colour circle in one step that still look like a fade; Gone: seconds without a touch
        /// How many colours per second. cost: milliseconds of processor for each one, measured on this computer while it runs, 0 = not known yet.
        /// Only the "normal" smoothness (15) gives way: who asked for the economic or for the maximum one gets exactly that.
        internal static double Light(int fps, bool gentle, double idle, string effect, double speed, int colors, double cost)
        {
            double most = idle > 600 ? Math.Min(3, fps) : gentle || idle > Gone ? Math.Min(6, fps) : fps; if (fps != 15 || most <= 8 || cost <= 0 || effect != "wave" && effect != "palette") return most;
            double around = Renderer.Rate(speed) * .2 * (effect == "wave" ? 360 : Math.Max(360, colors * 120)); return Math.Min(most, Math.Max(8, Math.Max(Budget / cost, around / Turn)));
        }
        /// The effects that go around at one speed: any step bigger or later than the others is seen.
        internal static bool Steady(string effect) { return effect == "wave" || effect == "palette"; }
        /// Colours per second for those, so that every one of them is a new colour: more than that would only repeat the last one now and then, which is what looks like a stumble. bright: 0 to 1.
        internal static double Even(double most, string effect, double speed, double bright) { return !Steady(effect) || most <= 8 ? most : Math.Max(8, Math.Min(most, Renderer.Rate(speed) * .2 * 6 * 255 * .78 * bright / 3)); }
        /// Seconds until the next look at a light in which nothing moves. closed: locked or switched off, and whatever changes that wakes it. The ones that wait for a key or a new setting are woken too; the look is only for the time without a touch and for a colour that another program changed.
        internal static double Still(string effect, bool visible, double dim, bool closed) { return dim == 0 && !visible ? closed ? 30 : 1 : visible && dim == 1 && (effect == "static" || effect == "typing" || effect == "keys") ? 5 : .1; }
        /// Milliseconds between two looks of the window at what the rest says. Behind a game or minimized, once a second: the numbers change once a second too.
        internal static int Window(bool active, bool minimized, bool playing) { return minimized || playing && !active ? 1000 : active ? 66 : 250; }
        /// With the screen off, the light that only decorates stands still in the colour it had. The ones that answer to something (sound, keys, use, heat) go on.
        internal static bool Holds(string effect, bool dark, bool lit) { return dark && lit && (effect == "wave" || effect == "palette" || effect == "aurora" || effect == "breath" || effect == "heart" || effect == "fire" || effect == "storm" || effect == "screen"); }
        /// The assistant on the taskbar blinks for somebody.
        internal static bool Blinks(double idle, bool dark) { return !dark && idle < Gone; }
        /// How old the mode and the fans of the board may be, in milliseconds. busy: a game or the window. Only the Fn keys change these two, and that takes somebody here.
        internal static int Panel(bool busy, bool strip, double idle, bool dark) { return busy ? 0 : strip && !dark && idle < Gone ? 2000 : 5000; }
        /// Seconds between two signs of life on the disk. They tell when the computer fell, so with anybody here, a game or the AI on the card it is each minute; with the screen off and nothing on, the disk may sleep.
        internal static int Alive(bool dark, bool playing, bool card) { return dark && !playing && !card ? 300 : 60; }
        /// The heavy half of the rounds (new version, network of the house, driver of the card, what came from the store): each ten minutes and when the computer wakes, and not at each percent of the battery nor in the first minute after opening, when Windows is still starting everything. The power cable is seen in every one of them.
        internal static bool Whole(bool timer, bool woke) { return timer || woke; } internal const int First = 60000, Round = 600000;
        /// The complete reading, which keeps the graphics chip awake, is only for a page that shows numbers and that can be seen.
        internal static bool Reads(bool page, bool minimized, bool dark) { return page && !minimized && !dark; }
    }

    /// What came due while another user of Windows had the screen. It was said where nobody could see it, so it is said again, once, when this person is back.
    sealed class Missed_
    {
        readonly List<string> all = new List<string>(); internal void Add(IEnumerable<string> l) { foreach (string s in l) if (!string.IsNullOrEmpty(s) && !all.Contains(s)) all.Add(s); if (all.Count > 20) all.RemoveRange(0, all.Count - 20); }
        /// null: nothing.
        internal string Take(bool away) { if (away || all.Count == 0) return null; string s = Lang.T("Enquanto outro usuário estava na tela: ") + string.Join("; ", all.ToArray()); all.Clear(); return s; }
    }
    /// Is the person of this session in front of the computer? Locked and somewhere else are two things: who changes the user of Windows, or takes the computer from far away, may come back without Windows ever saying "unlocked".
    internal sealed class Presence_
    {
        bool locked, off; internal bool Shut { get { return locked || off; } }
        /// Somebody else has the screen, or nobody: locked is not enough, because then the computer is still of this person.
        internal bool Away { get { return off; } }
        /// What Windows answers now, for when the program opened behind another user or a notice was lost. True when the person has just come back.
        internal bool Really(bool here) { bool was = Shut; off = !here; return was && !Shut; }
        [DllImport("wtsapi32", EntryPoint = "WTSQuerySessionInformationW")] static extern bool Ask_(IntPtr server, int session, int what, out IntPtr answer, out int size); [DllImport("wtsapi32", EntryPoint = "WTSFreeMemory")] static extern void Free_(IntPtr p);
        /// Is this session the one that has a screen? Any doubt is a yes: the program goes on as always.
        internal static Func<bool> Here = delegate { try { IntPtr p; int n; if (!Ask_(IntPtr.Zero, -1, 8, out p, out n) || p == IntPtr.Zero) return true; try { return n < 4 || Marshal.ReadInt32(p) != 4; } finally { Free_(p); } } catch (DllNotFoundException) { return true; } catch (EntryPointNotFoundException) { return true; } }; // 8: state of the connection; 4: disconnected
        [StructLayout(LayoutKind.Sequential)] struct Seat_ { public int Id; public IntPtr Name; public int State; } [DllImport("wtsapi32", EntryPoint = "WTSEnumerateSessionsW")] static extern bool Seats_(IntPtr server, int zero, int version, out IntPtr list, out int count);
        /// Does another user of Windows have a session, in front or behind? Then a game may be open there, and nobody here can see it. Any doubt is a yes: who asks only waits for the card to rest.
        internal static Func<bool> Crowd = delegate { try { IntPtr p; int n, me; using (System.Diagnostics.Process q = System.Diagnostics.Process.GetCurrentProcess()) me = q.SessionId; if (!Seats_(IntPtr.Zero, 0, 1, out p, out n)) return true; try { for (int i = 0; i < n; i++) { Seat_ s = (Seat_)Marshal.PtrToStructure(new IntPtr(p.ToInt64() + (long)i * Marshal.SizeOf(typeof(Seat_))), typeof(Seat_)); if (s.Id != 0 && s.Id != me && (s.State == 0 || s.State == 4)) return true; } return false; } finally { Free_(p); } } catch (DllNotFoundException) { return true; } catch (EntryPointNotFoundException) { return true; } }; // 0: the services of Windows; 0 and 4: in use, and left open
        /// True when the person has just come back.
        internal bool Told(Microsoft.Win32.SessionSwitchReason r)
        {
            bool was = Shut; switch (r)
            {
                case Microsoft.Win32.SessionSwitchReason.SessionLock: locked = true; break; case Microsoft.Win32.SessionSwitchReason.SessionUnlock: locked = off = false; break;
                case Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect: case Microsoft.Win32.SessionSwitchReason.RemoteDisconnect: off = true; break; case Microsoft.Win32.SessionSwitchReason.ConsoleConnect: case Microsoft.Win32.SessionSwitchReason.RemoteConnect: off = false; break;
            }
            return was && !Shut;
        }
    }

    /// The program in front that was already found not to be a game. Finding that out reads the lists of every store, and the same browser stays in front for hours: it is asked again only when another program comes, when the lists of the person change, or after a minute.
    internal sealed class Plain_
    {
        internal const int Again = 60; string key; DateTime at;
        internal Found Ask(string path, IList<string> added, IList<string> refused, DateTime now, Func<Found> look)
        {
            string k = path + "|" + (added == null ? "" : string.Join("/", added)) + "|" + (refused == null ? "" : string.Join("/", refused)); if (k == key && now >= at && (now - at).TotalSeconds < Again) return null; Found f = look(); key = f == null ? k : null; at = now; return f;
        }
    }

    /// Windows says when the screen goes off and when it comes back; nobody has to ask. If it never says, everything goes on as with the screen on.
    internal sealed class Eyes : NativeWindow, IDisposable
    {
        [DllImport("user32", SetLastError = true)] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid what, uint flags); [DllImport("user32")] static extern bool UnregisterPowerSettingNotification(IntPtr h);
        static readonly Guid Screen_ = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47"); // GUID_CONSOLE_DISPLAY_STATE: 0 off, 1 on, 2 dimmed
        static volatile bool dark; internal static bool Dark { get { return dark; } } readonly Action<bool> changed; IntPtr asked;
        /// changed comes on the thread that made this one.
        public Eyes(Action<bool> a) { changed = a; CreateParams p = new CreateParams(); p.Parent = new IntPtr(-3); CreateHandle(p); Guid g = Screen_; asked = RegisterPowerSettingNotification(Handle, ref g, 0); }
        internal static bool Off(Guid what, int size, int value) { return what == Screen_ && size == 4 && value == 0; }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x218 && m.WParam.ToInt64() == 0x8013 && m.LParam != IntPtr.Zero)
            {
                Guid what = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid)); if (what == Screen_) { bool now = Off(what, Marshal.ReadInt32(m.LParam, 16), Marshal.ReadInt32(m.LParam, 20)); if (now != dark) { dark = now; changed(now); } }
            }
            base.WndProc(ref m);
        }
        public void Dispose() { if (asked != IntPtr.Zero) UnregisterPowerSettingNotification(asked); asked = IntPtr.Zero; dark = false; DestroyHandle(); }
    }
}
