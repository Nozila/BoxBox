using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What the person chose for the mouse. On: Box Box is in charge of it; the rest only counts while it is. 0 = as the mouse had it.
    public sealed class MouseSetup
    {
        public bool On { get; set; } public int Dpi { get; set; } public int Rate { get; set; } /* ms between two reports */ public List<int> Buttons { get; set; } /* what each button does, by its number; null = as it came */ public bool Low { get; set; } // say when the battery is low
        public MouseSetup() { Low = true; }
        public void Repair() { if (Dpi < 0 || Dpi > 60000) Dpi = 0; if (Rate < 0 || Rate > 8) Rate = 0; if (!MouseWire.Safe(Buttons)) Buttons = null; }
        internal bool Same(MouseSetup o) { return o != null && On == o.On && Dpi == o.Dpi && Rate == o.Rate && Low == o.Low && MouseWire.Alike(Buttons, o.Buttons); }
    }

    /// One reading of the mouse, as the window shows it. Negative numbers mean "it did not say".
    public sealed class MouseState
    {
        public string Where { get; set; }        // "" not looked yet, "none", "hub", "asleep" or "here"
        public string Name { get; set; } public int Millivolts { get; set; } public int Percent { get; set; } public bool Exact { get; set; } /* the mouse itself said the percentage */ public int Power { get; set; } // Power: 0 on battery, 1 charging, 2 full, 3 plugged in and not charging
        public int Dpi { get; set; } public int Low { get; set; } public int High { get; set; } public int Step { get; set; } public int[] Fixed { get; set; } // a range with a step, or only these values
        public int Rate { get; set; } public int[] Rates { get; set; } public int Mode { get; set; } /* 1 the memory of the mouse is in charge, 2 the computer is, -1 it has no such memory */ public int[] Buttons { get; set; }
        public bool Held { get; set; } public string Trouble { get; set; } // Held: Box Box is in charge right now
        public MouseState() { Where = ""; Millivolts = Percent = Dpi = Rate = Mode = -1; Fixed = Rates = Buttons = new int[0]; }
        public MouseState Copy() { return (MouseState)MemberwiseClone(); }
        [ScriptIgnore] public bool Weak { get { return Percent >= 0 && Percent <= 15 && Power == 0; } }
    }

    /// A mouse of Logitech, spoken to in the same way as its lights (HID++ 2.0). The facts of the protocol come from the Linux kernel
    /// (hid-logitech-hidpp), Solaar, libratbag and cvuchener/hidpp. Everything written here lives in the memory that the mouse loses
    /// with the power: the functions that write its profiles (0x8100, 5 to 8) are not even in this file.
    internal sealed class MouseWire
    {
        /// How it was before Box Box took charge. It outlives the connection: a mouse that slept may come back still changed.
        internal sealed class Before { public int Mode = -1, Dpi, Rate; public byte[] Map; }
        readonly Logi.IWire wire; readonly byte who, volts, level, old, dpi, rate, memory, map; readonly int buttons; public readonly string Name; int low, high, step; int[] exact = new int[0], rates = new int[0]; public Before Was; public string Trouble; bool refused;
        MouseWire(Logi.IWire w, byte id) { wire = w; who = id; dpi = Logi.Index(w, id, 0x2201); if (dpi == 0) return; Name = Logi.Called(w, id) ?? "Logitech"; volts = Logi.Index(w, id, 0x1001); level = Logi.Index(w, id, 0x1004); old = Logi.Index(w, id, 0x1000); rate = Logi.Index(w, id, 0x8060); memory = Logi.Index(w, id, 0x8100); map = Logi.Index(w, id, 0x8110); byte[] n = map == 0 ? null : Ask(map, 0); buttons = n == null ? 0 : Math.Min(16, (int)n[0]); }
        byte[] Ask(byte feature, int fn, params byte[] a) { return feature == 0 ? null : Logi.Ask(wire, who, feature, fn, a); }
        /// The first mouse behind a port: a receiver answers for up to six things, a cable for one.
        internal static MouseWire Find(Logi.IWire w)
        {
            foreach (byte id in new byte[] { 1, 2, 3, 4, 5, 6, 0xFF }) { if (Logi.Ask(w, id, 0, 1, 0, 0, 0x5A) == null) continue; MouseWire m = new MouseWire(w, id); if (m.dpi != 0 && m.Limits()) return m; } return null;
        }

        // ---- what the numbers mean
        /// Percentage by the voltage of a lithium cell at rest: the points at every ten of the curve that the Linux kernel uses for these
        /// mice (hidpp20_map_battery_capacity), with a straight line between them. An estimate: load, cold and age move the voltage.
        static readonly int[][] curve = { new int[] { 4186, 100 }, new int[] { 4067, 90 }, new int[] { 3989, 80 }, new int[] { 3922, 70 }, new int[] { 3859, 60 }, new int[] { 3811, 50 }, new int[] { 3778, 40 }, new int[] { 3751, 30 }, new int[] { 3717, 20 }, new int[] { 3671, 10 }, new int[] { 3537, 1 } };
        internal static int Percent(int mv)
        {
            if (mv < 2500 || mv > 5000) return -1; if (mv >= curve[0][0]) return 100; for (int i = 1; i < curve.Length; i++) if (mv >= curve[i][0]) return (int)Math.Round(curve[i][1] + (double)(curve[i - 1][1] - curve[i][1]) * (mv - curve[i][0]) / (curve[i - 1][0] - curve[i][0])); return 0;
        }
        /// The list of resolutions: values one after the other, where one above 0xE000 is not a value but the step between its neighbours.
        internal static bool Values(byte[] p, out int low, out int high, out int step, out int[] exact)
        {
            List<int> l = new List<int>(); step = 0; for (int i = 1; i + 1 < p.Length; i += 2) { int v = p[i] << 8 | p[i + 1]; if (v == 0) break; if (v > 0xE000) step = v - 0xE000; else l.Add(v); } l.Sort(); low = l.Count == 0 ? 0 : l[0]; high = l.Count == 0 ? 0 : l[l.Count - 1]; exact = step > 0 ? new int[0] : l.ToArray(); return l.Count > 0;
        }
        /// The closest resolution that this mouse has.
        internal static int Near(int want, int low, int high, int step, int[] exact)
        {
            if (exact != null && exact.Length > 0) { int best = exact[0]; foreach (int v in exact) if (Math.Abs(v - want) < Math.Abs(best - want)) best = v; return best; } want = Math.Max(low, Math.Min(high, want)); return step <= 0 ? want : Math.Min(high, low + (int)Math.Round((want - low) / (double)step) * step);
        }
        /// Bit 0 is 1 ms, bit 7 is 8 ms.
        internal static int[] Every(byte bits) { List<int> l = new List<int>(); for (int i = 0; i < 8; i++) if ((bits >> i & 1) == 1) l.Add(i + 1); return l.ToArray(); }
        /// A choice of buttons that leaves nobody without the two clicks.
        internal static bool Safe(List<int> l) { return l != null && l.Count >= 2 && l.Count <= 16 && l.Contains(1) && l.Contains(2) && l.TrueForAll(delegate(int v) { return v >= 0 && v <= 16; }); }
        internal static bool Alike(List<int> a, List<int> b) { if (a == null || b == null) return a == b; if (a.Count != b.Count) return false; for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false; return true; }

        // ---- reading
        bool Limits() { byte[] p = Ask(dpi, 1, 0); if (p == null || !Values(p, out low, out high, out step, out exact)) return false; p = Ask(rate, 0); if (p != null) rates = Every(p[0]); return true; }
        int Dpi { get { byte[] p = Ask(dpi, 2, 0); return p == null ? -1 : p[1] << 8 | p[2]; } }
        int Rate { get { byte[] p = Ask(rate, 1); return p == null ? -1 : p[0]; } }
        int Mode { get { byte[] p = Ask(memory, 2); return p == null ? -1 : p[0]; } }
        byte[] Map { get { byte[] p = buttons == 0 ? null : Ask(map, 3); if (p == null) return null; byte[] m = new byte[buttons]; Array.Copy(p, m, buttons); return m; } }
        /// Everything at once, or null when the mouse does not answer: asleep, switched off or far away.
        internal MouseState Read()
        {
            MouseState s = new MouseState(); s.Dpi = Dpi; if (s.Dpi < 0) return null; s.Where = "here"; s.Name = Name; s.Low = low; s.High = high; s.Step = step; s.Fixed = exact; s.Rates = rates; s.Rate = Rate; s.Mode = Mode; byte[] m = Map; if (m != null) s.Buttons = Array.ConvertAll<byte, int>(m, delegate(byte b) { return b; }); s.Held = Was != null; s.Trouble = Trouble; Battery(s); return s;
        }
        void Battery(MouseState s)
        {
            byte[] p; if ((p = Ask(level, 1)) != null) { s.Percent = p[0] > 0 && p[0] <= 100 ? p[0] : -1; s.Exact = true; s.Power = p[2] == 0 ? 0 : p[2] == 3 ? 2 : p[2] < 3 ? 1 : 3; }
            else if ((p = Ask(volts, 0)) != null) { s.Millivolts = p[0] << 8 | p[1]; bool cable = (p[2] & 0x80) != 0; int how = p[2] & 7; s.Power = !cable ? 0 : how == 0 ? 1 : how == 1 ? 2 : 3; s.Percent = cable ? s.Power == 2 ? 100 : -1 : Percent(s.Millivolts); } // the cable pushes the voltage up, so it says nothing about the charge
            else if ((p = Ask(old, 0)) != null) { s.Percent = p[0] > 0 && p[0] <= 100 ? p[0] : -1; s.Exact = true; s.Power = p[2] == 0 ? 0 : p[2] == 3 ? 2 : p[2] == 1 || p[2] == 2 || p[2] == 4 ? 1 : 3; }
        }

        // ---- changing, always in the memory that is lost
        bool SetDpi(int v) { return Ask(dpi, 3, 0, (byte)(v >> 8), (byte)v) != null && Dpi == v; }
        bool SetRate(int v) { return Ask(rate, 2, (byte)v) != null && Rate == v; }
        bool SetMap(byte[] m) { if (Ask(map, 4, m) == null) return false; byte[] now = Map; if (now == null) return false; for (int i = 0; i < m.Length; i++) if (now[i] != m[i]) return false; return true; }
        /// Puts the choices in force and checks each one by reading it back. False when the mouse did not answer; a refusal goes to Trouble.
        internal bool Take(MouseSetup want)
        {
            if (refused) return true; int mode = -1, now = Dpi; if (now < 0 || memory != 0 && (mode = Mode) < 0) return false;
            if (Was == null || memory != 0 && mode != 2)
            {
                // Already obeying a computer when Box Box arrives: left like this by a program that closed badly. It goes back to its own memory in the end.
                bool left = memory != 0 && mode == 2; Before b = new Before(); b.Mode = memory == 0 ? -1 : 1; b.Dpi = left ? 0 : now; b.Rate = left ? 0 : Math.Max(0, Rate); b.Map = left ? null : Map; Was = b;
                if (memory != 0 && !left && (Ask(memory, 1, 2) == null || Mode != 2)) { Ask(memory, 1, 1); Was = null; refused = true; /* not asked again until the person turns it off and on */ Trouble = Lang.T("O mouse não aceitou passar o comando ao computador. Nada foi mudado."); return true; }
            }
            List<string> no = new List<string>(); int d = want.Dpi > 0 ? Near(want.Dpi, low, high, step, exact) : Was.Dpi, r = want.Rate > 0 && Array.IndexOf(rates, want.Rate) >= 0 ? want.Rate : Was.Rate; // what was not chosen stays as it felt before
            if (d > 0 && Dpi != d && !SetDpi(d)) no.Add(Lang.T("a sensibilidade")); if (r > 0 && rates.Length > 0 && Rate != r && !SetRate(r)) no.Add(Lang.T("a taxa de resposta"));
            if (buttons > 0) { byte[] m = Wanted(want.Buttons), at = Map; if (at != null && !Equal(at, m) && !SetMap(m)) no.Add(Lang.T("os botões")); }
            Trouble = no.Count == 0 ? null : Lang.T("O mouse não aceitou mudar ") + string.Join(Lang.T(" e "), no.ToArray()) + "."; return true;
        }
        byte[] Wanted(List<int> l) { byte[] m = new byte[buttons]; for (int i = 0; i < buttons; i++) m[i] = Safe(l) && i < l.Count ? (byte)l[i] : Was.Map != null ? Was.Map[i] : (byte)(i + 1); return List_(m) ? m : Was.Map ?? Plain(); }
        byte[] Plain() { byte[] m = new byte[buttons]; for (int i = 0; i < buttons; i++) m[i] = (byte)(i + 1); return m; }
        static bool List_(byte[] m) { return Array.IndexOf(m, (byte)1) >= 0 && Array.IndexOf(m, (byte)2) >= 0; }
        static bool Equal(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        /// Gives everything back. The mode goes last: from there on the profile saved in the mouse is in charge again. False when it did not answer.
        internal bool Free()
        {
            Before b = Was; if (b == null) { refused = false; Trouble = null; return true; } int now = Dpi; if (now < 0) return false; if (buttons > 0) { byte[] back = b.Map ?? Plain(), at = Map; if (at != null && !Equal(at, back)) SetMap(back); } if (b.Rate > 0 && Rate != b.Rate) SetRate(b.Rate); if (b.Dpi > 0 && now != b.Dpi) SetDpi(b.Dpi); if (b.Mode == 1 && Mode == 2 && Ask(memory, 1, 1) == null) return false; Was = null; Trouble = null; return true;
        }
        internal bool Gone { get { Hid.Wire w = wire as Hid.Wire; return w != null && w.Broken; } } // the receiver was pulled out, which is not the same as a mouse that sleeps
        internal void Close() { wire.Close(); }
    }

    /// Follows the mouse on a thread of its own: reads the battery now and then, keeps the choices in force and gives everything back in the end.
    /// It asks nothing when nobody is at the computer, so that a wireless mouse can sleep, and leaves the mouse alone while G HUB is open.
    internal sealed class Mice : IDisposable
    {
        readonly object gate = new object(); readonly AutoResetEvent wake = new AutoResetEvent(false); readonly ManualResetEvent calm = new ManualResetEvent(true); readonly Thread thread; readonly MiceBoard board; MouseSetup want = new MouseSetup { Low = false }; volatile bool stopping, resting; MouseWire mouse; MouseWire.Before kept; string keptName; bool said; volatile MouseState last = new MouseState();
        public Func<double> Idle = delegate { return Sensors.IdleSeconds(); }; public Func<bool> Hub = delegate { return HubOpen(); }; public Func<MouseWire> Find; public Action<MouseState> Weak = delegate { }; public int Often = 2000, Holding = 15000, Seldom = 300000; bool ports;
        public Mice(MiceBoard b) { board = b; Find = delegate { return Look(); }; thread = new Thread(Run, 256 * 1024); thread.IsBackground = true; thread.Start(); }
        public MouseState Last { get { return last; } }
        /// The battery for the warnings of a game: only when it is low, on battery and was read from a mouse that answered; -1 otherwise.
        public int Left { get { MouseState s = last; bool on; lock (gate) on = want.Low; return on && s.Weak && s.Where != "none" && s.Where != "hub" ? s.Percent : -1; } }
        public void Apply(MouseSetup s) { lock (gate) { resting = false; if (s.Same(want)) return; MouseSetup c = new MouseSetup(); c.On = s.On; c.Dpi = s.Dpi; c.Rate = s.Rate; c.Low = s.Low; c.Buttons = s.Buttons == null ? null : new List<int>(s.Buttons); want = c; } wake.Set(); }
        /// Windows is closing: gives the mouse back now, and waits a little for it.
        public void Rest() { calm.Reset(); resting = true; wake.Set(); calm.WaitOne(1500); }
        internal static bool HubOpen() { bool any = false; foreach (string n in new string[] { "lghub_agent", "lghub" }) foreach (Process p in Process.GetProcessesByName(n)) { any = true; p.Dispose(); } return any; }
        MouseWire Look()
        {
            ports = false; foreach (Hid.Port p in Hid.Ports())
            {
                if (stopping || p.Page != 0xFF00 || p.Usage != 2 || p.Out != 20 || p.Path.IndexOf("vid_046d", StringComparison.OrdinalIgnoreCase) < 0) continue; ports = true; Hid.Wire w = Hid.Wire.Open(p.Path); if (w == null) continue; MouseWire m = MouseWire.Find(w); if (m != null) return m; w.Close();
            }
            return null;
        }
        void Drop(bool give) { if (mouse == null) return; if (give && !mouse.Free()) { kept = mouse.Was; keptName = mouse.Name; } else kept = null; mouse.Close(); mouse = null; }
        void Tell(MouseState s) { last = s; if (board != null) board.Say(s); }
        void Run()
        {
            Stopwatch clock = Stopwatch.StartNew(); double search = 0; int bad = 0; WaitHandle[] bells = board == null ? new WaitHandle[] { wake } : new WaitHandle[] { wake, board.Asked };
            while (!stopping)
            {
                MouseSetup w; lock (gate) w = want; bool open = board != null && board.Open; if (resting) { Drop(true); search = 0; calm.Set(); wake.WaitOne(); continue; }
                if (!w.On && !w.Low && !open && kept == null && (mouse == null || mouse.Free())) { Drop(true); Tell(new MouseState()); search = 0; WaitHandle.WaitAny(bells); continue; }
                int next = open ? Often : w.On ? Holding : Seldom; if (!open && Idle() > 60) { WaitHandle.WaitAny(bells, w.On ? 1000 : 10000); continue; } // with a choice in force, whoever comes back finds it at once
                if (Hub()) { if (mouse != null) { mouse.Close(); mouse = null; kept = null; } /* G HUB puts its own choices in: giving back would fight with it */ Tell(new MouseState { Where = "hub" }); search = 0; WaitHandle.WaitAny(bells, Math.Min(next, 15000)); continue; }
                double now = clock.Elapsed.TotalMilliseconds; if (mouse == null && now >= search)
                {
                    ports = false; mouse = Find(); bad = 0; search = clock.Elapsed.TotalMilliseconds + (open ? 3000 : 30000); if (mouse != null && kept != null && keptName == mouse.Name) mouse.Was = kept; kept = mouse == null ? kept : null;
                    if (mouse == null) { MouseState s = last.Where == "here" || last.Where == "asleep" ? last.Copy() : new MouseState(); s.Where = ports ? "asleep" : "none"; if (!ports) s = new MouseState { Where = "none" }; s.Held = false; Tell(s); }
                }
                if (mouse != null)
                {
                    bool ok = w.On ? mouse.Take(w) : mouse.Free(); MouseState s = ok ? mouse.Read() : null;
                    if (s != null) { bad = 0; Tell(s); if (s.Weak) { if (!said && w.Low) { said = true; Weak(s); } } else if (s.Power != 0 || s.Percent > 22) said = false; }
                    else { s = last.Copy(); s.Where = "asleep"; Tell(s); if (++bad >= 40 || mouse.Gone) { kept = mouse.Was; keptName = mouse.Name; mouse.Close(); mouse = null; search = clock.Elapsed.TotalMilliseconds + 2000; } }
                }
                WaitHandle.WaitAny(bells, mouse == null ? open ? 3000 : w.On || ports ? Math.Min(next, 30000) : next : bad > 0 && w.On ? Math.Min(next, 1500) : next);
            }
            Drop(true); calm.Set();
        }
        public void Dispose() { stopping = true; wake.Set(); thread.Join(4000); }
    }

    /// Where the program near the clock leaves what it read from the mouse, and where the window says that somebody is looking.
    internal sealed class MiceBoard : IDisposable
    {
        const int Size = 8192; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; readonly Mutex gate; readonly EventWaitHandle asked;
        public MiceBoard(string name, bool create) { map = create ? MemoryMappedFile.CreateOrOpen(name + ".Mouse", Size) : MemoryMappedFile.OpenExisting(name + ".Mouse"); view = map.CreateViewAccessor(); gate = new Mutex(false, name + ".Mouse.Gate"); asked = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Mouse.Asked"); }
        public WaitHandle Asked { get { return asked; } }
        /// Said by the window every second or so while the page is in front; it stops counting by itself if the window dies.
        public void Look() { bool was = Open; view.Write(0, DateTime.UtcNow.Ticks); if (!was) asked.Set(); }
        public bool Open { get { double s = (DateTime.UtcNow - new DateTime(Math.Max(0, Math.Min(DateTime.MaxValue.Ticks, view.ReadInt64(0))))).TotalSeconds; return s >= 0 && s < 5; } }
        void Locked(Action a) { try { gate.WaitOne(); } catch (AbandonedMutexException) { } try { a(); } finally { gate.ReleaseMutex(); } }
        public void Say(MouseState s) { byte[] b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(s)); if (b.Length > Size - 16) return; Locked(delegate { view.Write(8, b.Length); view.WriteArray(16, b, 0, b.Length); }); }
        public MouseState Read() { byte[] b = null; Locked(delegate { int n = view.ReadInt32(8); if (n > 0 && n <= Size - 16) { b = new byte[n]; view.ReadArray(16, b, 0, n); } }); return b == null ? new MouseState() : new JavaScriptSerializer().Deserialize<MouseState>(Encoding.UTF8.GetString(b)) ?? new MouseState(); }
        public void Dispose() { view.Dispose(); map.Dispose(); gate.Dispose(); asked.Dispose(); }
    }

    /// What the Blue Yeti X says about its own controls. -1 = it did not say.
    public sealed class YetiState { public int Muted, Gain, Phones, Blend, Pattern; public YetiState() { Muted = Gain = Phones = Blend = Pattern = -1; } }

    /// The controls that live inside the Blue Yeti X, the same ones as its knob and buttons (HID++ 2.0, features 0x8330, 0x8350, 0x8360 and 0x8370).
    /// No public document of the maker describes them. What is here was measured on real microphones by at least one open project and matches
    /// between them: OpenLogi (pull requests 2726 and 2904), blue-yeti-x-linux and yeti-x-ptt. Whatever nobody measured was left out.
    /// Only for the Yeti X (046D:0AAF): the Yeti GX uses the mute the other way round.
    internal sealed class YetiMic
    {
        const byte Me = 0xFF; readonly Logi.IWire wire; readonly byte pattern, blend, phones, mic; YetiMic(Logi.IWire w) { wire = w; pattern = Index(0x8330); blend = Index(0x8350); phones = Index(0x8360); mic = Index(0x8370); }
        /// This microphone hands over an answer only when the next question comes, hence the late kind of question.
        byte[] Ask(byte feature, int fn, params byte[] a) { return Logi.Put(wire, Me, feature, fn, true, a); }
        byte Index(int f) { byte[] r = Ask(0, 0, (byte)(f >> 8), (byte)f); return r == null ? (byte)0 : r[0]; }
        internal static bool Mine(Hid.Port p) { return p.Page == 0xFF43 && p.Usage == 0x0702 && p.Out == 20 && p.Path.IndexOf("vid_046d&pid_0aaf", StringComparison.OrdinalIgnoreCase) >= 0; }
        internal static YetiMic Find() { foreach (Hid.Port p in Hid.Ports()) if (Mine(p)) { Hid.Wire w = Hid.Wire.Open(p.Path); if (w == null) continue; YetiMic y = Open(w); if (y != null) return y; w.Close(); } return null; }
        internal static YetiMic Open(Logi.IWire w) { YetiMic y = new YetiMic(w); return y.pattern == 0 && y.phones == 0 && y.mic == 0 ? null : y; }
        /// Function 2 with the field: the answer repeats the field, its kind (0 yes or no, 2 a level) and then the value.
        int Field(byte feature, byte field, byte kind, int most) { if (feature == 0) return -1; byte[] p = Ask(feature, 2, 0, field); return p == null || p[1] != field || p[2] != kind || p[3] > most ? -1 : p[3]; }
        internal YetiState Read()
        {
            YetiState s = new YetiState(); s.Muted = Field(mic, 0, 0, 1); s.Gain = Field(mic, 1, 2, 100); s.Phones = Field(phones, 0, 2, 100); byte[] p = pattern == 0 ? null : Ask(pattern, 1); if (p != null && p[0] >= 1 && p[0] <= 4) s.Pattern = p[0];
            p = blend == 0 ? null : Ask(blend, 2, 0, 0, 0); /* the first byte is what tells reading (0) from writing (1) */ if (p != null && p[0] == 0 && p[2] <= 100) s.Blend = p[2]; return s;
        }
        /// Function 3 with the kind and the value, repeated in the answer.
        bool Put(byte feature, byte kind, int v) { if (feature == 0) return false; byte[] p = Ask(feature, 3, 0, kind, (byte)v); return p != null && p[1] == kind && p[2] == v; }
        static int Level(int v) { return Math.Max(0, Math.Min(100, v)); }
        internal bool Mute(bool on) { return Put(mic, 0, on ? 1 : 0); } internal bool Gain(int v) { return Put(mic, 2, Level(v)); } internal bool Phones(int v) { return Put(phones, 2, Level(v)); }
        internal bool Pattern(int v) { if (pattern == 0 || v < 1 || v > 4) return false; byte[] p = Ask(pattern, 2, (byte)v); return p != null && p[0] == v; }
        internal bool Blend(int v) { if (blend == 0) return false; v = Level(v); byte[] p = Ask(blend, 2, 1, 0, (byte)v); return p != null && p[0] == 1 && p[2] == v; }
        /// Read only: which functions it announces and what each control says now. No serial number is asked for.
        internal string Report()
        {
            StringBuilder s = new StringBuilder("Blue Yeti X (046D:0AAF)\r\n"); byte set = Index(1); byte[] n = set == 0 ? null : Ask(set, 0); if (n == null) s.AppendLine(Lang.T("Funções: não respondeu")); else { List<string> l = new List<string>(); for (byte i = 1; i <= Math.Min(n[0], (byte)40); i++) { byte[] f = Ask(set, 1, i); l.Add(f == null ? i + "=?" : i + "=" + (f[0] << 8 | f[1]).ToString("X4")); } s.AppendLine(Lang.T("Funções: ") + string.Join(" ", l.ToArray())); }
            foreach (object[] q in new object[][] { new object[] { Lang.T("Mudo"), mic, 2, new byte[] { 0, 0 } }, new object[] { Lang.T("Ganho"), mic, 2, new byte[] { 0, 1 } }, new object[] { Lang.T("Fone"), phones, 2, new byte[] { 0, 0 } }, new object[] { Lang.T("Mistura"), blend, 2, new byte[] { 0, 0, 0 } }, new object[] { Lang.T("Padrão de captação"), pattern, 1, new byte[0] } }) { byte[] p = (byte)q[1] == 0 ? null : Ask((byte)q[1], (int)q[2], (byte[])q[3]); s.AppendLine(q[0] + ": " + ((byte)q[1] == 0 ? Lang.T("não tem") : p == null ? Lang.T("não respondeu") : BitConverter.ToString(p, 0, 6))); } return s.ToString();
        }
        internal void Close() { wire.Close(); }
    }

    /// A microphone, or the headphone output of one, as Windows sees it. Any maker. Nothing here opens the microphone: the meter shows what
    /// passes while some other program is using it.
    internal sealed class SoundEnd
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Finder { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFinder { [PreserveSig] int All(int flow, int state, out IMany l); [PreserveSig] int Usual(int flow, int role, out IEnd d); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMany { [PreserveSig] int Count(out int n); [PreserveSig] int Item(int i, out IEnd d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnd { [PreserveSig] int Activate(ref Guid id, int how, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Store(int access, out IStore s); }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { int Count(); int At(); [PreserveSig] int Get(ref Key k, out Value v); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume { int A(); int B(); int C(); int D(); [PreserveSig] int Set(float v, IntPtr who); int F(); [PreserveSig] int Get(out float v); int H(); int I(); int J(); int K(); [PreserveSig] int Mute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr who); [PreserveSig] int Muted([MarshalAs(UnmanagedType.Bool)] out bool m); }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPeak { [PreserveSig] int Now(out float v); }
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Set; public int Id; } [StructLayout(LayoutKind.Sequential)] struct Value { public short Kind, A, B, C; public IntPtr P, Q; } [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value v);
        public readonly string Name; readonly IVolume volume; readonly IPeak peak; SoundEnd(string n, IVolume v, IPeak p) { Name = n; volume = v; peak = p; }
        static object Part(IEnd d, Type t) { Guid g = t.GUID; object o; return d.Activate(ref g, 23, IntPtr.Zero, out o) == 0 ? o : null; }
        static string Called(IEnd d) { IStore s; if (d.Store(0, out s) != 0) return ""; Key k = new Key { Set = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 }; Value v; if (s.Get(ref k, out v) != 0) return ""; try { return v.Kind == 31 ? Marshal.PtrToStringUni(v.P) ?? "" : ""; } finally { PropVariantClear(ref v); } }
        internal static bool Ours(string name) { foreach (string w in new string[] { "yeti", "logitech", "blue snowball" }) if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        /// The one of this maker, if there is one, or the one that Windows uses. Of the outputs, only the headphone jack of the microphone itself. null = none.
        internal static SoundEnd Find(bool input)
        {
            try
            {
                IFinder f = (IFinder)new Finder(); IMany l; IEnd one = null, d; string name = null; int n; if (f.All(input ? 1 : 0, 1, out l) == 0 && l.Count(out n) == 0) for (int i = 0; i < n; i++) if (l.Item(i, out d) == 0) { string s = Called(d); if (input ? Ours(s) : s.IndexOf("yeti", StringComparison.OrdinalIgnoreCase) >= 0) { if (one == null || s.IndexOf("yeti", StringComparison.OrdinalIgnoreCase) >= 0) { one = d; name = s; } } }
                if (one == null && input && f.Usual(1, 0, out d) == 0) { one = d; name = Called(d); } if (one == null) return null; IVolume v = Part(one, typeof(IVolume)) as IVolume; return v == null ? null : new SoundEnd(name, v, Part(one, typeof(IPeak)) as IPeak);
            }
            catch (COMException) { return null; } catch (InvalidCastException) { return null; }
        }
        /// 0 to 100, -1 when the device is gone.
        internal int Level { get { try { float v; return volume.Get(out v) == 0 ? (int)Math.Round(v * 100) : -1; } catch (COMException) { return -1; } catch (InvalidComObjectException) { return -1; } } }
        internal bool SetLevel(int v) { try { return volume.Set(Math.Max(0, Math.Min(100, v)) / 100f, IntPtr.Zero) == 0; } catch (COMException) { return false; } }
        internal bool Muted { get { try { bool m; return volume.Muted(out m) == 0 && m; } catch (COMException) { return false; } } } internal bool SetMuted(bool m) { try { return volume.Mute(m, IntPtr.Zero) == 0; } catch (COMException) { return false; } }
        internal double Peak { get { try { float v; return peak != null && peak.Now(out v) == 0 ? Math.Max(0, Math.Min(1, (double)v)) : 0; } catch (COMException) { return 0; } } }
    }
}
