using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BoxBox
{
    /// "Quando eu sair de perto": the cover comes by itself, instead of the sleep of Windows, and the energy goes down with it. Off until the person turns it on.
    public sealed class LullSetup
    {
        public bool On { get; set; } public int Cover { get; set; } public int Dark { get; set; } public int Mains { get; set; } public int Battery { get; set; } public int Floor { get; set; } // minutes without a touch until the cover; minutes of cover until the screen goes off; minutes of rest until the real sleep, on the cable and on the battery; 0 is never; Floor: percent of battery that ends it
        public LullSetup() { Cover = 5; Dark = 10; Mains = 0; Battery = 30; Floor = 20; }
        public void Repair() { if (Cover < 1 || Cover > 120) Cover = 5; if (Dark < 0 || Dark > 240) Dark = 10; if (Mains < 0 || Mains > 720) Mains = 0; if (Battery < 0 || Battery > 720) Battery = 30; if (Floor < 5 || Floor > 60) Floor = 20; }
    }

    /// What this computer can do and how it is now. Asked from Windows; in the tests it is told.
    sealed class LullFacts
    {
        public double Idle; public bool Plugged = true, HasBattery, HasLid, LidShut, CanSleep, Standby, CanHibernate, Game, Media, Pad, Covered; public int Percent = -1; public double Heat = -1; public string Working;
    }

    /// The rest, one look at a time. Pure: the hours come from who calls it, and what it answers is done outside.
    sealed class Lull
    {
        internal enum Phase { Awake, Warning, Cover, Dark, Deep } internal const int Notice = 20; internal const double TooHot = 90;
        public Phase Now = Phase.Awake; public double Since, Hot; public string Why = ""; public int Left = -1; bool deep; double last;
        /// Whether the sleep of Windows is held now, and whether the screen may be put out by it.
        internal bool Holds { get { return hold && (Now == Phase.Cover || Now == Phase.Dark); } } bool hold;
        /// The energy goes down only while it rests, and only with nothing at work.
        internal bool Saves { get { return (Now == Phase.Cover || Now == Phase.Dark) && idleWork; } } bool idleWork;
        /// Why it does not begin. null: it may.
        internal static string Never(LullSetup s, LullFacts f) { return !s.On ? "off" : f.Game ? "game" : f.Media ? "media" : f.Pad ? "pad" : null; }
        /// passed: seconds since the last look. True when the phase is another one.
        internal bool Tick(LullSetup s, LullFacts f, double passed)
        {
            Phase was = Now; idleWork = f.Working == null; hold = f.Plugged || !f.Standby; /* a computer that only has the light sleep, on battery, takes this back by itself after some minutes: it is not promised */ string never = Never(s, f); bool touched = f.Idle < last; last = f.Idle; if (Now != Phase.Awake) Since += passed; Left = -1;
            if (Now == Phase.Awake) { if (never != null || f.Covered || deep && !touched && f.Idle > 5) return false; deep = false; if (f.Idle >= s.Cover * 60 - Notice && f.Idle >= 30) Go(Phase.Warning); else return false; }
            if (Now == Phase.Warning) { if (never != null || touched || f.Idle < 5) { Go(Phase.Awake); return was != Now; } Left = Math.Max(0, Notice - (int)Since); if (Since < Notice) return was != Now; Go(Phase.Cover); Left = -1; }
            if (Now == Phase.Deep) return was != Now; if (never == "off" || never == "game") { Go(Phase.Awake); return true; }
            Hot = f.Heat >= TooHot && idleWork ? Hot + passed : 0; if (f.HasBattery && !f.Plugged && f.LidShut) return Deep_("lid"); if (f.HasBattery && !f.Plugged && f.Percent >= 0 && f.Percent <= s.Floor) return Deep_("battery"); if (Hot >= 120) return Deep_("heat");
            double all = whole += passed; int limit = f.Plugged ? s.Mains : s.Battery; if (limit > 0 && all >= limit * 60 && idleWork) return Deep_("time");
            if (Now == Phase.Cover && s.Dark > 0 && Since >= s.Dark * 60) Go(Phase.Dark); return was != Now;
        }
        double whole; void Go(Phase p) { if (p == Phase.Cover && Now != Phase.Dark) whole = 0; Now = p; Since = 0; if (p == Phase.Awake) { Hot = whole = 0; Why = ""; } }
        bool Deep_(string why) { Go(Phase.Deep); Why = why; deep = true; return true; }
        /// A hand on the covered computer: the cover is lit, and the desktop is not shown. The count of the dark begins again.
        internal bool Lit() { if (Now != Phase.Dark) { if (Now == Phase.Cover) Since = 0; return false; } Now = Phase.Cover; Since = 0; return true; }
        /// The person came back, or the cover ended for any other reason.
        internal void End() { Go(Phase.Awake); deep = true; }
        /// 0 nothing it can do, 1 sleep, 2 hibernate. Hibernating keeps everything on the disk and spends almost nothing, so it comes first.
        internal static int How(LullFacts f) { return f.CanHibernate ? 2 : f.CanSleep || f.Standby ? 1 : 0; }
        internal static string Told(string why, int how) { string f = how == 2 ? Lang.T("hibernei") : Lang.T("suspendi"); return (why == "battery" ? Lang.T("A bateria chegou no limite que você escolheu, então ") : why == "lid" ? Lang.T("Você fechou a tampa na bateria, então ") : why == "heat" ? Lang.T("O computador esquentou parado, então ") : Lang.T("O tempo do descanso acabou, então ")) + f + "."; }
    }

    /// What is asked from Windows about energy, and what is asked of it. In the tests a false one answers.
    interface ILevers { bool Hold(bool on); bool Dark(); void Lit(); bool Sleep(bool deep); bool Off(); bool Lock(); }
    sealed class Levers : ILevers
    {
        [DllImport("kernel32")] static extern uint SetThreadExecutionState(uint what); [DllImport("user32")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l); [DllImport("powrprof")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake); [DllImport("user32", SetLastError = true)] static extern bool LockWorkStation();
        /// Holds only the sleep that comes by itself, and only from the thread that asked: when the program closes or falls, Windows forgets it.
        public bool Hold(bool on) { return SetThreadExecutionState(on ? 0x80000001 : 0x80000000) != 0; }
        public bool Dark() { return PostMessage((IntPtr)0xFFFF, 0x112, (IntPtr)0xF170, (IntPtr)2); }
        [DllImport("user32")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
        /// The screen comes back. The movement goes nowhere and carries our mark, so that the cover does not take it for a hand.
        public void Lit() { SetThreadExecutionState(2); mouse_event(1, 1, 0, 0, new IntPtr(Takeover.Stamp)); mouse_event(1, -1, 0, 0, new IntPtr(Takeover.Stamp)); }
        public bool Sleep(bool deep) { return SetSuspendState(deep, false, false); }
        /// Windows closes each program as always: one with something unsaved stops it, and nothing is forced.
        public bool Off() { try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /t 0") { UseShellExecute = false, CreateNoWindow = true })) return true; } catch (System.ComponentModel.Win32Exception) { return false; } }
        public bool Lock() { return LockWorkStation(); }
    }

    /// The abilities of this computer and its state, through what Windows documents.
    sealed class LullEye : NativeWindow, IDisposable
    {
        [DllImport("powrprof")] static extern int CallNtPowerInformation(int what, IntPtr a, int n, [Out] byte[] b, int m); [DllImport("user32", SetLastError = true)] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid what, uint flags); [DllImport("user32")] static extern bool UnregisterPowerSettingNotification(IntPtr h);
        [DllImport("xinput1_4", EntryPoint = "XInputGetState")] static extern int Pad_(int n, [Out] byte[] s);
        static readonly Guid Lid_ = new Guid("ba3e0f4d-b817-4094-a2d1-d56379e6a0f3"); IntPtr asked; volatile bool shut; internal bool Shut { get { return shut; } } readonly int[] pads = new int[4]; DateTime pad; readonly byte[] can = new byte[96];
        internal LullEye() { CreateParams p = new CreateParams(); p.Parent = new IntPtr(-3); CreateHandle(p); Guid g = Lid_; asked = RegisterPowerSettingNotification(Handle, ref g, 0); Able(can); }
        internal static bool Able(byte[] to) { try { return CallNtPowerInformation(4, IntPtr.Zero, 0, to, 76) == 0; } catch (DllNotFoundException) { return false; } }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x218 && m.WParam.ToInt64() == 0x8013 && m.LParam != IntPtr.Zero && (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid)) == Lid_) shut = Marshal.ReadInt32(m.LParam, 20) == 0; base.WndProc(ref m); }
        /// The answer of Windows, byte by byte: 2 lid, 5 S3, 6 S4, 8 there is a file to hibernate to, 20 the light sleep of new notebooks, 30 there is a battery.
        internal static void Fill(LullFacts f, byte[] c) { f.HasLid = c[2] != 0; f.CanSleep = c[5] != 0; f.CanHibernate = c[6] != 0 && c[8] != 0; f.Standby = c[20] != 0; f.HasBattery = c[30] != 0; }
        /// Somebody playing with a controller does not touch the mouse.
        bool Playing() { try { byte[] s = new byte[16]; for (int i = 0; i < 4; i++) { if (Pad_(i, s) != 0) continue; int n = BitConverter.ToInt32(s, 0); if (pads[i] != 0 && n != pads[i]) pad = DateTime.UtcNow; pads[i] = n; } } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } return (DateTime.UtcNow - pad).TotalSeconds < 120; }
        internal LullFacts Now() { LullFacts f = new LullFacts(); Fill(f, can); PowerStatus p = SystemInformation.PowerStatus; f.Plugged = p.PowerLineStatus != PowerLineStatus.Offline; f.Percent = p.BatteryLifePercent > 1 ? -1 : (int)Math.Round(p.BatteryLifePercent * 100); f.LidShut = f.HasLid && shut; f.Pad = Playing(); return f; }
        /// Watts leaving the battery now, -1 when it is not leaving or Windows does not say.
        internal static double Watts() { byte[] b = new byte[32]; try { if (CallNtPowerInformation(5, IntPtr.Zero, 0, b, 32) != 0 || b[1] == 0 || b[3] == 0) return -1; int r = BitConverter.ToInt32(b, 16); return r >= 0 || r == int.MinValue ? -1 : -r / 1000.0; } catch (DllNotFoundException) { return -1; } }
        public void Dispose() { if (asked != IntPtr.Zero) UnregisterPowerSettingNotification(asked); asked = IntPtr.Zero; DestroyHandle(); }
    }

    /// How much the rest spends on this computer. Only what the battery itself said during a rest, for long enough; there is no number of anybody else.
    public sealed class LullMeter
    {
        public double Watts { get; set; } public double Minutes { get; set; } public string When { get; set; } double sum; double time;
        internal const string File_ = "descanso-medido.json"; internal const double Least = 10;
        internal static LullMeter Load(string folder) { try { string f = Path.Combine(folder, File_); return (File.Exists(f) ? Store.Js().Deserialize<LullMeter>(File.ReadAllText(f)) : null) ?? new LullMeter(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new LullMeter(); }
        internal void Add(double watts, double seconds) { if (watts <= 0 || watts > 300 || seconds <= 0 || seconds > 60) return; sum += watts * seconds; time += seconds; }
        /// The rest ended. True when it was long enough to be a measure, which takes the place of the one before.
        internal bool Close(DateTime now) { double m = time / 60; bool ok = m >= Least; if (ok) { Watts = Math.Round(sum / time, 1); Minutes = Math.Round(m); When = Store.Stamp(now); } sum = time = 0; return ok; }
        internal bool Known { get { return Watts > 0 && Minutes >= Least; } }
        internal string Say { get { return Known ? string.Format(Lang.T("Medido neste computador: {0} W em média, em {1} minutos de descanso na bateria."), Watts.ToString("0.0", Lang.Culture), Minutes) : Lang.T("Ainda não medi neste computador. O número aparece depois de 10 minutos de descanso na bateria."); } }
    }
}
