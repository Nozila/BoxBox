using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// One thing the driver of AMD or of Intel lets a program choose, with the limits it gives itself.
    public sealed class Dial_
    {
        public string Id; public int Min, Max, Step = 1, Now; public string Unit = "";
        public bool Look, Switch; public int[] Values; public string[] Names; public string Under; public int UnderAt = 1; // Look: it changes the picture, not the chip; Switch: yes or no; Values and Names: a list; Under: only means something with that other one at UnderAt or more
        /// These come back exactly as asked, or they were refused. A clock may come back rounded by the driver.
        public int Slack { get { return Look || Switch ? 0 : Step; } }
        public int Fit(int v) { if (Values != null) return Array.IndexOf(Values, v) >= 0 ? v : Now; v = Math.Max(Min, Math.Min(Max, v)); return Math.Min(Max, Min + (int)Math.Round((v - Min) / (double)Math.Max(1, Step)) * Math.Max(1, Step)); }
    }

    /// The official library of a maker, already installed with its driver. Written from the public headers of each one, and not yet proven on a real card.
    interface ICardTune : IDisposable
    {
        List<Dial_> Dials(); /* null: no library, or this card is not open to it */ int Set(string id, int value); int? Get(string id); bool Waiver { get; } /* asks the person to accept its terms first */ void Accept();
        bool Fans { get; } string FanNow(); /* the curve in force, to give it back; null = it did not say */ int Blow(FanLine line); int Calm(string before); /* gives the fans back, with what FanNow had said */
    }

    /// A choice that is written on each screen: with two of them and one off, what is on that one can only go back when it is on again.
    interface IEachScreen { int Count(string id); /* how many answer for this choice now; 0: it is not of the screens */ int GiveBack(string id, int put, int before); /* each one still as it was left goes back; 0 when all of those did */ }

    /// A card whose driver lets the curve of voltage and clock be drawn. Bend adds megahertz at each voltage to the curve of the factory; an empty one gives the factory back.
    interface IBend { List<VoltPoint> Curve(); /* null: not open here */ int Bend(IDictionary<int, int> shifts); }

    /// Radeon, through ADLX (GPUOpen). The interfaces are tables of functions, and the position of each one comes from the order of the public headers.
    sealed class RadeonTune : ICardTune, IEachScreen
    {
        public int Count(string id) { return screen == null || !screen.Has(id) ? 0 : screen.Count(id); } public int GiveBack(string id, int put, int before) { return screen == null || !screen.Has(id) ? -1 : screen.GiveBack(id, put, before); }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Full(out ulong v); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Begin(ulong v, out IntPtr system); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int End();
        delegate int Out(IntPtr me, out IntPtr o); delegate int With(IntPtr me, IntPtr gpu, out IntPtr o); delegate int Can(IntPtr me, IntPtr gpu, out byte yes); delegate int Ask(IntPtr me, [MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr o); delegate int Number(IntPtr me, out int v); delegate int Put(IntPtr me, int v); delegate int Range(IntPtr me, out Span s); delegate int Ranges(IntPtr me, out Span speed, out Span temp); delegate uint Many(IntPtr me); delegate int One(IntPtr me, uint i, out IntPtr o); delegate int Give(IntPtr me, IntPtr o); delegate int Judge(IntPtr me, IntPtr o, out int bad); delegate int Leave(IntPtr me); delegate int Bit(IntPtr me, out byte v); delegate int Turn(IntPtr me, byte v);
        [StructLayout(LayoutKind.Sequential)] struct Span { public int Min, Max, Step; }
        IntPtr library, system, tuning, gpu, clock, power, fan, memory, steps, memorySteps; RadeonLook look; RadeonScreen screen; End end; bool looked; readonly List<IntPtr> held = new List<IntPtr>();
        internal static T At<T>(IntPtr o, int slot) where T : class { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size), typeof(T)); }
        internal static bool Good(int r) { return r >= 0 && r <= 2; } // done, already on, already initialized
        IntPtr Keep(IntPtr p) { if (p != IntPtr.Zero) held.Add(p); return p; }
        void Open()
        {
            if (looked) return; looked = true; library = Cards.Load("amdadlx64.dll"); if (library == IntPtr.Zero) return; Full full = Cards.Call<Full>(library, "ADLXQueryFullVersion"); Begin begin = Cards.Call<Begin>(library, "ADLXInitialize"); end = Cards.Call<End>(library, "ADLXTerminate"); ulong v; if (full == null || begin == null || end == null || !Good(full(out v)) || !Good(begin(v, out system)) || system == IntPtr.Zero) { system = IntPtr.Zero; return; }
            IntPtr list; if (!Good(At<Out>(system, 1)(system, out list)) || Keep(list) == IntPtr.Zero) return; uint n = At<Many>(list, 3)(list); for (uint i = 0; i < Math.Min(n, 8); i++) { IntPtr g; if (!Good(At<One>(list, 11)(list, i, out g)) || Keep(g) == IntPtr.Zero) continue; int kind; if (gpu == IntPtr.Zero || Good(At<Number>(g, 5)(g, out kind)) && kind == 2) gpu = g; } if (gpu == IntPtr.Zero) return; IntPtr services; if (Good(At<Out>(system, 7)(system, out services)) && Keep(services) != IntPtr.Zero) look = new RadeonLook(services, gpu, held); IntPtr shown; if (Good(At<Out>(system, 3)(system, out shown)) && Keep(shown) != IntPtr.Zero) screen = new RadeonScreen(shown, held); if (!Good(At<Out>(system, 8)(system, out tuning)) || Keep(tuning) == IntPtr.Zero) { tuning = IntPtr.Zero; return; }
            clock = Part(8, 14, "IADLXManualGraphicsTuning2"); power = Part(11, 17, "IADLXManualPowerTuning"); fan = Part(10, 16, "IADLXManualFanTuning"); memory = Part(9, 15, "IADLXManualVRAMTuning2");
            if (clock == IntPtr.Zero) steps = Part(8, 14, "IADLXManualGraphicsTuning1"); if (memory == IntPtr.Zero) memorySteps = Part(9, 15, "IADLXManualVRAMTuning1");
        }
        IntPtr Part(int can, int get, string id) { byte yes; IntPtr any, o; if (!Good(At<Can>(tuning, can)(tuning, gpu, out yes)) || yes == 0 || !Good(At<With>(tuning, get)(tuning, gpu, out any)) || Keep(any) == IntPtr.Zero) return IntPtr.Zero; return Good(At<Ask>(any, 2)(any, id, out o)) ? Keep(o) : IntPtr.Zero; }
        IntPtr Where(string id, out int range) { range = id == "clock" ? 6 : id == "volts" ? 9 : id == "memory" || id == "current" ? 7 : 3; return id == "power" ? power : id == "current" ? Ampere() : id == "memory" ? memory : id == "clock" || id == "volts" || id == "floor" ? clock : IntPtr.Zero; }
        /// The limit of current lives beside the one of energy, and only some cards have it.
        IntPtr Ampere() { byte v; return power != IntPtr.Zero && Good(At<Bit>(power, 6)(power, out v)) && v != 0 ? power : IntPtr.Zero; }
        /// A card older than the RX 6000 keeps a list of clocks, each with its voltage. Only the last one, the top, is offered here: the others stay as the card has them. ranges: where its functions start in the table; the memory has four others before them.
        IntPtr Stairs(string id, out int ranges) { ranges = id == "memory" ? 7 : 3; return id == "memory" ? memorySteps : id == "clock" || id == "volts" ? steps : IntPtr.Zero; }
        List<int[]> Climb(IntPtr o, int ranges)
        {
            IntPtr l; if (!Good(At<Out>(o, ranges + 1)(o, out l)) || l == IntPtr.Zero) return null; try { uint n = At<Many>(l, 3)(l); if (n == 0 || n > 16) return null; List<int[]> r = new List<int[]>(); for (uint i = 0; i < n; i++) { IntPtr p; if (!Good(At<One>(l, 11)(l, i, out p)) || p == IntPtr.Zero) return null; int mhz, mv; bool ok = Good(At<Number>(p, 3)(p, out mhz)) & Good(At<Number>(p, 5)(p, out mv)); At<Leave>(p, 1)(p); if (!ok) return null; r.Add(new int[] { mhz, mv }); } return r; } finally { At<Leave>(l, 1)(l); }
        }
        /// The top step with its limits. It never goes below the step before it, which the driver would refuse. null when there is nothing to choose.
        internal static Dial_ Top(string id, List<int[]> now, int min, int max, int step) { if (now == null || now.Count == 0) return null; int k = id == "volts" ? 1 : 0, at = now[now.Count - 1][k]; if (now.Count > 1) min = Math.Max(min, now[now.Count - 2][k]); if (at <= 0 || max <= min || at < min || at > max) return null; return new Dial_ { Id = id, Min = min, Max = max, Step = Math.Max(1, step), Now = at, Unit = id == "volts" ? " mV" : " MHz" }; }
        Dial_ Step_(string id) { int r; IntPtr o = Stairs(id, out r); Span mhz, mv; if (o == IntPtr.Zero || !Good(At<Ranges>(o, r)(o, out mhz, out mv))) return null; Span s = id == "volts" ? mv : mhz; return Top(id, Climb(o, r), s.Min, s.Max, s.Step); }
        int Climb(string id, int value)
        {
            int r; IntPtr o = Stairs(id, out r), l; if (o == IntPtr.Zero) return -1; List<int[]> now = Climb(o, r); if (now == null || !Good(At<Out>(o, r + 2)(o, out l)) || l == IntPtr.Zero) return -1; now[now.Count - 1][id == "volts" ? 1 : 0] = value;
            try { if (At<Many>(l, 3)(l) != now.Count) return -2; for (int i = 0; i < now.Count; i++) { IntPtr p; if (!Good(At<One>(l, 11)(l, (uint)i, out p)) || p == IntPtr.Zero) return -3; int a = At<Put>(p, 4)(p, now[i][0]), b = At<Put>(p, 6)(p, now[i][1]); At<Leave>(p, 1)(p); if (!Good(a) || !Good(b)) return -4; } int bad, e = At<Judge>(o, r + 3)(o, l, out bad); if (!Good(e)) return e; e = At<Give>(o, r + 4)(o, l); return Good(e) ? 0 : e; } finally { At<Leave>(l, 1)(l); }
        }
        public List<Dial_> Dials() { Open(); if (gpu == IntPtr.Zero) return null; List<Dial_> l = new List<Dial_>(); foreach (string id in new string[] { "power", "current", "floor", "clock", "volts", "memory" }) { int r; IntPtr o = Where(id, out r); if (o == IntPtr.Zero) { Dial_ old = Step_(id); if (old != null) l.Add(old); continue; } Span s; int? now; if (!Good(At<Range>(o, r)(o, out s)) || s.Max <= s.Min || (now = Get(id)) == null) continue; l.Add(new Dial_ { Id = id, Min = s.Min, Max = s.Max, Step = Math.Max(1, s.Step), Now = now.Value, Unit = id == "power" || id == "current" ? "%" : id == "volts" ? " mV" : " MHz" }); } int? still = Get("zero"); if (still != null) l.Add(new Dial_ { Id = "zero", Switch = true, Max = 1, Now = still.Value }); if (look != null) look.Add(l); if (screen != null) screen.Add(l); return l.Count == 0 && !Fans ? null : l; }
        /// Whether the fans may stop with little work. Only where the card has it.
        int? Still() { byte v; return fan != IntPtr.Zero && Good(At<Bit>(fan, 8)(fan, out v)) && v != 0 && Good(At<Bit>(fan, 9)(fan, out v)) ? v != 0 ? 1 : 0 : (int?)null; }
        public int? Get(string id) { if (id == "zero") return Still(); if (screen != null && screen.Has(id)) return screen.Get(id); if (look != null && look.Has(id)) return look.Get(id); int r, v; IntPtr o = Where(id, out r); if (o == IntPtr.Zero) { o = Stairs(id, out r); List<int[]> now = o == IntPtr.Zero ? null : Climb(o, r); return now == null ? (int?)null : now[now.Count - 1][id == "volts" ? 1 : 0]; } return Good(At<Number>(o, r + 1)(o, out v)) ? v : (int?)null; }
        public int Set(string id, int value) { if (id == "zero") { if (Still() == null) return -1; int z = At<Turn>(fan, 10)(fan, (byte)(value > 0 ? 1 : 0)); return Good(z) ? 0 : z; } if (screen != null && screen.Has(id)) return screen.Set(id, value); if (look != null && look.Has(id)) return look.Set(id, value); int r; IntPtr o = Where(id, out r); if (o == IntPtr.Zero) return Climb(id, value); int e = At<Put>(o, r + 2)(o, value); return Good(e) ? 0 : e; }
        public bool Waiver { get { return false; } } public void Accept() { } public bool Fans { get { return fan != IntPtr.Zero; } }
        public string FanNow()
        {
            IntPtr l; if (fan == IntPtr.Zero || !Good(At<Out>(fan, 4)(fan, out l)) || l == IntPtr.Zero) return null; try { List<string> s = new List<string>(); uint n = At<Many>(l, 3)(l); for (uint i = 0; i < Math.Min(n, 16); i++) { IntPtr p; if (!Good(At<One>(l, 11)(l, i, out p))) return null; int speed, temp; bool ok = Good(At<Number>(p, 3)(p, out speed)) & Good(At<Number>(p, 5)(p, out temp)); At<Leave>(p, 1)(p); if (!ok) return null; s.Add(temp + ":" + speed); } return string.Join(";", s.ToArray()); } finally { At<Leave>(l, 1)(l); }
        }
        public int Blow(FanLine line) { List<int[]> l = Shape(line); return l == null ? -1 : Give_(l); }
        public int Calm(string before) { List<int[]> l = new List<int[]>(); foreach (string s in (before ?? "").Split(';')) { string[] p = s.Split(':'); int t, v; if (p.Length == 2 && int.TryParse(p[0], out t) && int.TryParse(p[1], out v)) l.Add(new int[] { t, v }); } return Give_(l); }
        /// points: temperature and speed of each state, as many as this card keeps.
        int Give_(List<int[]> points)
        {
            IntPtr l; if (fan == IntPtr.Zero || !Good(At<Out>(fan, 5)(fan, out l)) || l == IntPtr.Zero) return -1; try { uint n = At<Many>(l, 3)(l); if (n == 0 || n > 16 || points.Count != n) return -2; for (uint i = 0; i < n; i++) { IntPtr p; if (!Good(At<One>(l, 11)(l, i, out p))) return -3; int a = At<Put>(p, 6)(p, points[(int)i][0]), b = At<Put>(p, 4)(p, points[(int)i][1]); At<Leave>(p, 1)(p); if (!Good(a) || !Good(b)) return -4; } int bad, e = At<Judge>(fan, 6)(fan, l, out bad); if (!Good(e)) return e; e = At<Give>(fan, 7)(fan, l); return Good(e) ? 0 : e; } finally { At<Leave>(l, 1)(l); }
        }
        /// The curve of the person seen through the points and the limits of this card.
        List<int[]> Shape(FanLine line) { Span speed, temp; IntPtr l; if (fan == IntPtr.Zero || !Good(At<Ranges>(fan, 3)(fan, out speed, out temp)) || !Good(At<Out>(fan, 5)(fan, out l)) || l == IntPtr.Zero) return null; int n = (int)Math.Min(16, At<Many>(l, 3)(l)); At<Leave>(l, 1)(l); return CardKeeper.Spread(line, n, temp.Min, temp.Max, speed.Min, speed.Max); }
        public void Dispose() { for (int i = held.Count - 1; i >= 0; i--) At<Leave>(held[i], 1)(held[i]); held.Clear(); if (system != IntPtr.Zero && end != null) end(); Cards.Free(library); library = system = tuning = gpu = clock = power = fan = memory = steps = memorySteps = IntPtr.Zero; look = null; screen = null; looked = false; }
    }

    /// Arc and the chips inside Intel's processors, through the graphics control library (IGCL).
    sealed class ArcTune : ICardTune, IBend, IEachScreen
    {
        public int Count(string id) { return screen == null || !screen.Has(id) ? 0 : screen.Count(id); } public int GiveBack(string id, int put, int before) { return screen == null || !screen.Has(id) ? -1 : screen.GiveBack(id, put, before); }
        delegate int Start(IntPtr args, out IntPtr api); delegate int Stop(IntPtr api); delegate int Devices(IntPtr api, ref uint count, IntPtr[] list); delegate int About(IntPtr device, IntPtr data); delegate int Plain(IntPtr device); delegate int Read_(IntPtr device, out double v); delegate int Write_(IntPtr device, double v); delegate int Trace(IntPtr device, int kind, int detail, ref uint n, [In, Out] uint[] points); delegate int Draw(IntPtr device, uint n, uint[] points);
        const int Size = 1024, Table = 908; IntPtr library, api, device, data; ArcLook look; ArcScreen screen; Stop stop; bool looked, accepted; IntPtr[] fans = new IntPtr[0]; readonly Dictionary<string, double> scale = new Dictionary<string, double>();
        static readonly string[] Names = { "offset|8|GpuFrequencyOffset", "extra|56|GpuMaxVoltageOffset", "power|200|PowerLimit", "temp|248|TemperatureLimit", "memory|296|VramMemSpeedLimit" }; double curveTop; // the highest clock the driver takes in a curve, 0 = no curve here
        void Clear() { for (int i = 0; i < Size; i += 4) Marshal.WriteInt32(data, i, 0); }
        void Open()
        {
            if (looked) return; looked = true; library = Cards.Load("ControlLib.dll"); if (library == IntPtr.Zero) return; Start start = Cards.Call<Start>(library, "ctlInit"); stop = Cards.Call<Stop>(library, "ctlClose"); Devices devices = Cards.Call<Devices>(library, "ctlEnumerateDevices"), blowers = Cards.Call<Devices>(library, "ctlEnumFans"); About about = Cards.Call<About>(library, "ctlGetDeviceProperties"), wing = Cards.Call<About>(library, "ctlFanGetProperties"); if (start == null || stop == null || devices == null || about == null) return;
            data = Marshal.AllocHGlobal(Size); IntPtr id = Marshal.AllocHGlobal(8); try
            {
                Clear(); Marshal.WriteInt32(data, 0, 36); Marshal.WriteInt32(data, 8, 1 << 16 | 1); if (start(data, out api) != 0) { api = IntPtr.Zero; return; } uint n = 0; if (devices(api, ref n, null) != 0 || n == 0 || n > 16) return; IntPtr[] all = new IntPtr[n]; if (devices(api, ref n, all) != 0) return;
                foreach (IntPtr d in all) { Clear(); Marshal.WriteInt32(data, 0, 320); Marshal.WriteByte(data, 4, 2); Marshal.WriteIntPtr(data, 8, id); Marshal.WriteInt32(data, 16, 8); if (about(d, data) != 0 || Marshal.ReadInt32(data, 64) != 0x8086) continue; bool inside = (Marshal.ReadInt32(data, 188) & 1) != 0; if (device == IntPtr.Zero || !inside) device = d; if (!inside) break; }
                if (device != IntPtr.Zero) { look = new ArcLook(device, Cards.Call<ArcLook.Pass>(library, "ctlGetSupported3DCapabilities"), Cards.Call<ArcLook.Pass>(library, "ctlGetSet3DFeature")); screen = new ArcScreen(device, Cards.Call<ArcScreen.List_>(library, "ctlEnumerateDisplayOutputs"), Cards.Call<ArcLook.Pass>(library, "ctlGetIntelArcSyncInfoForMonitor"), Cards.Call<ArcLook.Pass>(library, "ctlGetIntelArcSyncProfile"), Cards.Call<ArcLook.Pass>(library, "ctlSetIntelArcSyncProfile")); } n = 0; if (device == IntPtr.Zero || blowers == null || wing == null || blowers(device, ref n, null) != 0 || n == 0 || n > 8) return; IntPtr[] f = new IntPtr[n]; if (blowers(device, ref n, f) != 0) return; List<IntPtr> open = new List<IntPtr>(); foreach (IntPtr x in f) { Clear(); Marshal.WriteInt32(data, 0, 24); if (wing(x, data) == 0 && Marshal.ReadByte(data, 5) != 0 && (Marshal.ReadInt32(data, 8) & 4) != 0 && (Marshal.ReadInt32(data, 12) & 2) != 0) open.Add(x); } fans = open.ToArray(); // the ones that take a table, in percent
            }
            finally { Marshal.FreeHGlobal(id); }
        }
        /// Newer drivers use the unit they tell; older ones always megahertz, milliwatts and degrees.
        T Way<T>(string name, string what) where T : class { return Cards.Call<T>(library, "ctlOverclock" + name + what + "V2") ?? Cards.Call<T>(library, "ctlOverclock" + name + what); } bool New(string name) { return Cards.Call<Plain>(library, "ctlOverclock" + name + "SetV2") != null; }
        internal static double Whole(int unit) { return unit == 10 ? 1000 : unit == 3 || unit == 1 || unit == 12 ? .001 : 1; } // milliwatts are shown as watts, volts as millivolts, and the speed of the memory in millions instead of billions
        internal static bool Known(string id, int unit) { return id == "offset" ? unit == 0 : id == "extra" ? unit == 3 || unit == 11 || unit == 13 : id == "power" ? unit == 4 || unit == 10 || unit == 11 : id == "memory" ? unit == 1 || unit == 2 || unit == 12 : unit == 5 || unit == 11; }
        public List<Dial_> Dials()
        {
            Open(); if (device == IntPtr.Zero) return null; List<Dial_> l = new List<Dial_>(); About props = Cards.Call<About>(library, "ctlOverclockGetProperties"); bool tunes = props != null; if (tunes) { Clear(); Marshal.WriteInt32(data, 0, 440); Marshal.WriteByte(data, 4, 1); if (props(device, data) != 0) { Clear(); Marshal.WriteInt32(data, 0, 296); tunes = props(device, data) == 0; } tunes &= Marshal.ReadByte(data, 5) != 0; }
            if (tunes) foreach (string x in Names)
            {
                string[] p = x.Split('|'); int at = int.Parse(p[1]), unit = Marshal.ReadInt32(data, at + 4); if (Marshal.ReadByte(data, at) == 0 || !Known(p[0], unit)) continue; double k = Whole(unit), low = Real(at + 8) / k, high = Real(at + 16) / k, step = Real(at + 24) / k; scale[p[0]] = New(p[2]) ? k : p[0] == "power" ? 1000 : 1; int? now = Get(p[0]); if (now == null || high <= low || high - low > 100000) continue; l.Add(new Dial_ { Id = p[0], Min = (int)Math.Ceiling(low), Max = (int)Math.Floor(high), Step = Math.Max(1, (int)Math.Round(step)), Now = now.Value, Unit = p[0] == "offset" ? " MHz" : p[0] == "memory" ? unit == 12 ? " MB/s" : " MT/s" : unit == 11 ? "%" : p[0] == "temp" ? " °C" : p[0] == "extra" ? " mV" : " W" });
            }
            curveTop = 0; if (tunes && Marshal.ReadByte(data, 4) > 0 && Marshal.ReadByte(data, 344) != 0 && Marshal.ReadByte(data, 392) != 0 && Marshal.ReadInt32(data, 396) == 0) curveTop = Real(408);
            if (look != null) look.Add(l); if (screen != null) screen.Add(l); return l.Count == 0 && !Fans ? null : l;
        }
        // ---- the curve: the one of the factory, and the one in force
        uint[] Points(int kind)
        {
            Trace t = Cards.Call<Trace>(library, "ctlOverclockReadVFCurve"); if (t == null || device == IntPtr.Zero) return null; foreach (int detail in new int[] { 2, 1, 0 }) { uint n = 0; if (t(device, kind, detail, ref n, null) != 0 || n < 3 || n > VoltPlan.Most) continue; uint[] p = new uint[n * 2]; if (t(device, kind, detail, ref n, p) == 0 && n * 2 == p.Length) return p; } return null;
        }
        /// Megahertz of a curve at one voltage, in a straight line between two points.
        internal static double Between(uint[] p, double mv) { int n = p.Length / 2; if (mv <= p[0]) return p[1]; for (int i = 1; i < n; i++) if (mv <= p[2 * i]) return p[2 * i] == p[2 * i - 2] ? p[2 * i + 1] : p[2 * i - 1] + (p[2 * i + 1] - (double)p[2 * i - 1]) * (mv - p[2 * i - 2]) / (p[2 * i] - (double)p[2 * i - 2]); return p[2 * n - 1]; }
        /// The driver may answer the curve in force with other voltages than the ones of the factory, so it is read at the ones of the factory. A curve that does not climb was read wrong, and none is better than a wrong one.
        internal static List<VoltPoint> Pair(uint[] stock, uint[] live)
        {
            if (stock == null || live == null || stock.Length < 6 || live.Length < 6) return null; foreach (uint[] p in new uint[][] { stock, live }) for (int i = 0; i < p.Length; i += 2) if (p[i] < 300 || p[i] > 1500 || p[i + 1] < 50 || p[i + 1] > 6000 || i > 0 && (p[i] <= p[i - 2] || p[i + 1] < p[i - 1])) return null; List<VoltPoint> l = new List<VoltPoint>(); for (int i = 0; i < stock.Length; i += 2) l.Add(new VoltPoint { Index = i / 2, Mv = (int)stock[i], Mhz = (int)stock[i + 1], Shift = (int)Math.Round(Between(live, stock[i]) - stock[i + 1]) }); return l;
        }
        public List<VoltPoint> Curve() { return curveTop <= 0 || Cards.Call<Draw>(library, "ctlOverclockWriteCustomVFCurve") == null ? null : Pair(Points(0), Points(1)); }
        internal static uint[] Lay(List<VoltPoint> l, IDictionary<int, int> shifts, double top) { uint[] p = new uint[l.Count * 2]; for (int i = 0; i < l.Count; i++) { int s; shifts.TryGetValue(l[i].Mv, out s); double v = l[i].Mhz + s; if (v > l[i].Mhz) v = Math.Max(l[i].Mhz, Math.Min(top, v)); v = Math.Max(50, v); p[2 * i] = (uint)l[i].Mv; p[2 * i + 1] = i > 0 ? Math.Max(p[2 * i - 1], (uint)v) : (uint)v; } return p; }
        public int Bend(IDictionary<int, int> shifts) { if (!accepted) return -2; List<VoltPoint> l = Curve(); Draw d = Cards.Call<Draw>(library, "ctlOverclockWriteCustomVFCurve"); return l == null || d == null ? -1 : d(device, (uint)l.Count, Lay(l, shifts, curveTop)); }
        internal const int Reset = 0x40000024, Restart = 0x40000025;
        double Real(int at) { return BitConverter.Int64BitsToDouble(Marshal.ReadInt64(data, at)); }
        static string Named(string id) { foreach (string x in Names) if (x.StartsWith(id + "|")) return x.Split('|')[2]; return null; }
        public int? Get(string id) { if (screen != null && screen.Has(id)) return screen.Get(id); if (look != null && look.Has(id)) return look.Get(id); string n = Named(id); double v; if (n == null || !scale.ContainsKey(id)) return null; Read_ r = Way<Read_>(n, "Get"); return r != null && r(device, out v) == 0 ? (int)Math.Round(v / scale[id]) : (int?)null; }
        public int Set(string id, int value)
        {
            if (screen != null && screen.Has(id)) return screen.Set(id, value); if (look != null && look.Has(id)) return look.Set(id, value); string n = Named(id); if (n == null || !scale.ContainsKey(id)) return -1; if (!accepted) return -2; Write_ w = Way<Write_>(n, "Set"); if (w == null) return -1; Read_ r = Way<Read_>(n, "Get"); double was = 0; bool known = r != null && r(device, out was) == 0; int e = w(device, value * scale[id]);
            if ((e == Reset || e == Restart) && known) w(device, was); return e; // kept for the next start: a choice that only comes in after the game is gone is taken back at once
        }
        public bool Waiver { get { return true; } } public void Accept() { if (accepted || device == IntPtr.Zero) return; Plain p = Cards.Call<Plain>(library, "ctlOverclockWaiverSet"); accepted = p != null && p(device) == 0; }
        public bool Fans { get { return fans.Length > 0; } } public string FanNow() { return ""; }
        public int Calm(string before)
        {
            Plain free = Cards.Call<Plain>(library, "ctlFanSetDefaultMode"); int bad = free == null ? -1 : 0; if (free != null) foreach (IntPtr f in fans) { int r = free(f); if (r != 0) bad = r; } return bad;
        }
        public int Blow(FanLine line)
        {
            About set = Cards.Call<About>(library, "ctlFanSetSpeedTableMode"); if (set == null || !Fans) return -1; Clear(); Fill(data, line); foreach (IntPtr f in fans) { int r = set(f, data); if (r != 0) { Calm(""); return r; } } return 0;
        }
        static void Fill(IntPtr b, FanLine line) { Marshal.WriteInt32(b, 0, Table); Marshal.WriteInt32(b, 8, line.Points.Count); for (int i = 0; i < line.Points.Count; i++) { int at = 12 + i * 28; Marshal.WriteInt32(b, at, 28); Marshal.WriteInt32(b, at + 8, line.Points[i][0]); Marshal.WriteInt32(b, at + 12, 16); Marshal.WriteInt32(b, at + 20, line.Points[i][1]); Marshal.WriteInt32(b, at + 24, 1); } }
        public void Dispose() { if (api != IntPtr.Zero && stop != null) stop(api); if (data != IntPtr.Zero) Marshal.FreeHGlobal(data); Cards.Free(library); api = data = device = library = IntPtr.Zero; fans = new IntPtr[0]; look = null; screen = null; curveTop = 0; scale.Clear(); looked = accepted = false; }
    }

    /// The same care of CardGuard for what changes the card: the library is only asked while its driver is the one it came with, and what falls in the middle of the change does not take the program along.
    class TuneGuard : ICardTune, IEachScreen
    {
        public int Count(string id) { IEachScreen s = Card as IEachScreen; return s == null ? 0 : Safe(delegate { return s.Count(id); }, 0); } public int GiveBack(string id, int put, int before) { IEachScreen s = Card as IEachScreen; return s == null ? -1 : Safe(delegate { return s.GiveBack(id, put, before); }, CardKeeper.Swapped); }
        protected readonly ICardTune Card; protected readonly DriverWatch Watch; public TuneGuard(ICardTune c, DriverWatch w) { Card = c; Watch = w; }
        [HandleProcessCorruptedStateExceptions] protected T Safe<T>(Func<T> ask, T none) { if (!Watch.Same()) return none; try { return ask(); } catch (AccessViolationException) { Watch.Fell(); return none; } }
        public List<Dial_> Dials() { return Safe(Card.Dials, null); } public int? Get(string id) { return Safe(delegate { return Card.Get(id); }, null); } public int Set(string id, int value) { return Safe(delegate { return Card.Set(id, value); }, CardKeeper.Swapped); }
        public bool Waiver { get { return Card.Waiver; } } public void Accept() { Safe(delegate { Card.Accept(); return true; }, false); } public bool Fans { get { return Card.Fans; } } public string FanNow() { return Safe(Card.FanNow, null); }
        public int Blow(FanLine line) { return Safe(delegate { return Card.Blow(line); }, CardKeeper.Swapped); } public int Calm(string before) { return Safe(delegate { return Card.Calm(before); }, CardKeeper.Swapped); } public void Dispose() { Safe(delegate { Card.Dispose(); return true; }, false); }
    }
    sealed class BendGuard : TuneGuard, IBend
    {
        public BendGuard(ICardTune c, DriverWatch w) : base(c, w) { } public List<VoltPoint> Curve() { return Safe(((IBend)Card).Curve, null); } public int Bend(IDictionary<int, int> shifts) { return Safe(delegate { return ((IBend)Card).Bend(shifts); }, CardKeeper.Swapped); }
    }

    /// Puts the choices for a Radeon or an Arc in force while a game is open, and gives the card back afterwards. What was there is on the disk before the first change.
    sealed class CardKeeper : IDisposable
    {
        public sealed class Was { public string Brand { get; set; } public Dictionary<string, int> Before { get; set; } public Dictionary<string, int> Put { get; set; } public bool Fan { get; set; } public string FanBefore { get; set; } public Dictionary<string, int> CurveBefore { get; set; } public Dictionary<string, int> CurvePut { get; set; } /* on how many screens each choice was written */ public Dictionary<string, int> Wide { get; set; } }
        readonly string file; readonly Func<string, ICardTune> make; readonly string brand; ICardTune card; string now = ""; public int Error { get; private set; } public string Clash { get; private set; } /* what the driver turned off by itself, because it does not work together with something else */ public bool On { get { return now != ""; } }
        public CardKeeper(string path, string maker, Func<string, ICardTune> open) { file = path; brand = maker; make = open; }
        internal static ICardTune For(string maker) { return maker == "amd" ? new TuneGuard(new RadeonTune(), Cards.Amd) : maker == "intel" ? new BendGuard(new ArcTune(), Cards.Intel) : null; }
        internal const int Swapped = -7; /* the driver was changed with the program open */ int Lost(int e) { DriverWatch w = Cards.Watch(brand); return w != null && w.Gone ? Swapped : e; }
        internal static string Sign(Dictionary<string, int> want, string fans) { List<string> l = new List<string>(); if (want != null) { foreach (KeyValuePair<string, int> x in want) if (!Bent(x.Key)) l.Add(x.Key + "=" + x.Value); SortedDictionary<int, int> c = Drawn(want); if (c.Count > 0) { int h = 17; foreach (KeyValuePair<int, int> x in c) h = unchecked((h * 31 + x.Key) * 31 + x.Value); l.Add("curve=" + (h & 0xFFFFFF)); } } l.Sort(string.CompareOrdinal); return string.Join(",", l.ToArray()) + (string.IsNullOrEmpty(fans) ? "" : "|" + fans); }
        /// A point of the curve of voltage is kept with the other choices, "v850" with the megahertz to add there, so it goes with the game, with the profiles and away after a fall like all of them.
        internal static bool Bent(string id) { return id.Length > 3 && id[0] == 'v' && char.IsDigit(id[1]); }
        internal static SortedDictionary<int, int> Drawn(Dictionary<string, int> want) { SortedDictionary<int, int> d = new SortedDictionary<int, int>(); int mv; if (want != null) foreach (KeyValuePair<string, int> x in want) if (Bent(x.Key) && int.TryParse(x.Key.Substring(1), out mv) && VoltPlan.Fit(x.Value) != 0) d[mv] = VoltPlan.Fit(x.Value); return d; }
        static Dictionary<string, int> Text_(IEnumerable<KeyValuePair<int, int>> l) { Dictionary<string, int> d = new Dictionary<string, int>(); foreach (KeyValuePair<int, int> x in l) if (x.Value != 0) d[x.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)] = x.Value; return d; }
        static SortedDictionary<int, int> Back_(Dictionary<string, int> l) { SortedDictionary<int, int> d = new SortedDictionary<int, int>(); int mv; if (l != null) foreach (KeyValuePair<string, int> x in l) if (int.TryParse(x.Key, out mv)) d[mv] = x.Value; return d; }
        /// The driver says that it may keep a curve a little different from the one asked for.
        internal static bool Near(List<VoltPoint> now, IDictionary<int, int> want) { if (now == null) return false; foreach (VoltPoint p in now) { int s; want.TryGetValue(p.Mv, out s); if (Math.Abs(p.Shift - s) > 30) return false; } return true; }
        /// The curve through as many points as the card keeps, inside its own limits, and never slower when hotter.
        internal static List<int[]> Spread(FanLine line, int n, int cold, int hot, int least, int most) { if (line == null || !line.Any || n < 2 || hot <= cold || most <= least) return null; List<int[]> l = new List<int[]>(); int from = Math.Max(cold, line.Points[0][0]), to = Math.Min(hot, line.Points[line.Points.Count - 1][0]); if (to - from < n) { from = cold; to = hot; } for (int i = 0; i < n; i++) { int t = from + (to - from) * i / (n - 1); FanLine again = FanLine.Parse(line.Text); l.Add(new int[] { t, Math.Max(least, Math.Min(most, again.At(t, 0, 200))) }); } return l; }
        Was Kept() { return Read_(file); }
        /// What a screen that was off could not give back: it waits apart, so that the rest of the card is free again.
        string Later { get { return file + ".depois"; } } public bool Owes { get { return File.Exists(Later); } }
        void Owed_()
        {
            Was w = Read_(Later); if (w == null) return; if (w.Brand != brand || w.Before == null || w.Put == null) { Gone_(Later); return; } if (card != null) { card.Dispose(); card = null; } /* the screens are only counted when the library opens, and one that came back later would not be seen */ card = make(brand); if (card == null || card.Dials() == null) return; bool more = false;
            foreach (string k in new List<string>(w.Put.Keys)) { int back, wide; if (Wide_(w, k, out wide) && w.Before.TryGetValue(k, out back)) { if (((IEachScreen)card).GiveBack(k, w.Put[k], back) == 0 && ((IEachScreen)card).Count(k) >= wide) { w.Put.Remove(k); w.Before.Remove(k); more = true; } continue; } int? v = card.Get(k); if (v == null) continue; if (v.Value == w.Put[k] && w.Before.TryGetValue(k, out back) && card.Set(k, back) != 0) continue; w.Put.Remove(k); w.Before.Remove(k); more = true; } if (w.Put.Count == 0) Gone_(Later); else if (more) Store.Write(Later, new JavaScriptSerializer().Serialize(w));
        }
        /// It was written on more than one screen, so each one is given back by itself.
        bool Wide_(Was w, string id, out int n) { n = 0; return card is IEachScreen && w.Wide != null && w.Wide.TryGetValue(id, out n) && n > 1; }
        static void Gone_(string f) { try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        static Was Read_(string f) { try { return File.Exists(f) ? new JavaScriptSerializer().Deserialize<Was>(File.ReadAllText(f)) : null; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        public bool Left { get { return File.Exists(file); } }
        /// How the card was before this program: with a game open, what the driver answers is already the choice, and not the original.
        public static void Original(string file, List<Dial_> l) { Was w = new CardKeeper(file, null, null).Kept(); if (w == null || w.Before == null || l == null) return; foreach (Dial_ d in l) { int v; if (w.Before.TryGetValue(d.Id, out v)) d.Now = v; } }
        public void Set(Dictionary<string, int> want, string fans, bool accepted)
        {
            string sign = Sign(want, fans); if (sign != "" && accepted) sign += "+"; if (sign == now) return; if (now != "" || Left || Owes) Restore(); now = sign; Error = 0; Clash = null; if (sign == "") return; Trail.Did("ajustes 1"); if (Left) { Error = Lost(-5); return; } /* the way back is still owed: writing it down again now would take the choice for the original */ if (card == null) card = make(brand); List<Dial_> all = card == null ? null : card.Dials(); if (all == null) { Error = Lost(-1); return; } if (card.Waiver && Deep(want)) { if (!accepted) { Error = -2; return; } card.Accept(); }
            Was w = new Was(); w.Brand = brand; w.Before = new Dictionary<string, int>(); w.Put = new Dictionary<string, int>(); SortedDictionary<int, int> drawn = Drawn(want); IBend bend = card as IBend; if (drawn.Count > 0) { List<VoltPoint> at = bend == null ? null : bend.Curve(); foreach (int mv in drawn.Keys) if (at == null || !at.Exists(delegate(VoltPoint p) { return p.Mv == mv; })) { Error = -6; return; } SortedDictionary<int, int> live = new SortedDictionary<int, int>(); foreach (VoltPoint p in at) live[p.Mv] = p.Shift; w.CurveBefore = Text_(live); w.CurvePut = Text_(drawn); } if (want != null) foreach (Dial_ d in all) { int v, on; if (!want.TryGetValue(d.Id, out v) || d.Id == "offset" && drawn.Count > 0 /* one hand at a time on the curve */) continue; if (d.Under != null) { Dial_ up = all.Find(delegate(Dial_ y) { return y.Id == d.Under; }); if (!want.TryGetValue(d.Under, out on)) on = up == null ? 0 : up.Now; if (on < d.UnderAt) continue; } v = d.Fit(v); if (v == d.Now) continue; w.Before[d.Id] = d.Now; w.Put[d.Id] = v; } FanLine line = FanLine.Parse(fans); w.Fan = line.Any && card.Fans; w.FanBefore = w.Fan ? card.FanNow() : ""; if (w.Fan && w.FanBefore == null) w.Fan = false; /* without the way back, the fans stay with the card */ if (w.Put.Count == 0 && !w.Fan && w.CurvePut == null) return;
            if (!Keep(w)) { Error = -3; return; } foreach (KeyValuePair<string, int> x in new List<KeyValuePair<string, int>>(w.Put)) { int e = card.Set(x.Key, x.Value); int? back = e == 0 ? card.Get(x.Key) : null; if (back != null && back.Value != x.Value) { w.Put[x.Key] = back.Value; Keep(w); } /* the driver rounded it: what is written down is what is there, or it would look like somebody else changed it and never go back */ Dial_ d = all.Find(delegate(Dial_ y) { return y.Id == x.Key; }); if (e != 0 || back == null || Math.Abs(back.Value - x.Value) > d.Slack) { Back(); now = sign; Error = e != 0 ? e : -4; return; } }
            if (w.CurvePut != null) { int e = bend.Bend(drawn); List<VoltPoint> there = e == 0 ? bend.Curve() : null; if (there != null) { SortedDictionary<int, int> real = new SortedDictionary<int, int>(); foreach (VoltPoint p in there) real[p.Mv] = p.Shift; w.CurvePut = Text_(real); Keep(w); } /* the one the driver kept, to be known again when it is time to give back */ if (e != 0 || !Near(there, drawn)) { Back(); now = sign; Error = e != 0 ? e : -4; return; } }
            if (w.Fan) { int e = card.Blow(line); if (e != 0) { Back(); now = sign; Error = e; return; } } if (Side(w, all)) Keep(w);
        }
        /// Some settings turn others off by themselves. What the driver did on its own is written down too, to be given back, and what was asked and did not stay is told.
        bool Side(Was w, List<Dial_> all)
        {
            bool more = false; List<string> lost = new List<string>(); foreach (Dial_ d in all) { if (!d.Look) continue; int? v = card.Get(d.Id); if (v == null) continue; int put; if (w.Put.TryGetValue(d.Id, out put)) { if (v.Value == put) continue; lost.Add(CardLook.Name(d.Id)); w.Put[d.Id] = v.Value; more = true; } else if (v.Value != d.Now) { w.Before[d.Id] = d.Now; w.Put[d.Id] = v.Value; more = true; } } Clash = lost.Count == 0 ? null : string.Join(", ", lost.ToArray()); return more;
        }
        bool Keep(Was w) { IEachScreen s = card as IEachScreen; if (w.Wide == null) w.Wide = new Dictionary<string, int>(); if (s != null) foreach (string k in w.Put.Keys) if (!w.Wide.ContainsKey(k)) w.Wide[k] = s.Count(k); return Store.Write(file, new JavaScriptSerializer().Serialize(w)); }
        /// Something that touches the chip itself, and not only the picture.
        internal static bool Deep(Dictionary<string, int> want) { if (want != null) foreach (string k in want.Keys) if (!CardLook.Has(k)) return true; return false; }
        void Back() { string keep = now; Restore(); now = keep; }
        /// Only gives back what is still the way it was left; a value changed in the program of the maker stays.
        public void Restore()
        {
            now = ""; Owed_(); Was w = Kept(), owed = new Was { Brand = brand, Before = new Dictionary<string, int>(), Put = new Dictionary<string, int>(), Wide = new Dictionary<string, int>() }; if (w == null) return; Was had = Read_(Later); if (had != null && had.Before != null && had.Put != null) foreach (string k in had.Put.Keys) if (had.Before.ContainsKey(k)) { int n; owed.Before[k] = had.Before[k]; owed.Put[k] = had.Put[k]; if (had.Wide != null && had.Wide.TryGetValue(k, out n)) owed.Wide[k] = n; } if (w.Brand != brand || w.Before == null || w.Put == null) { Drop(); return; } if (card == null) card = make(brand); if (card == null) return; Trail.Did("ajustes 0"); if (card.Dials() == null) { card.Dispose(); card = null; return; } /* the driver is not answering now, as right after the start: the original stays written down, and it is asked again later */ if (card.Waiver && (w.CurvePut != null || Deep(w.Before))) card.Accept(); bool ok = true; if (w.CurvePut != null) { IBend b = card as IBend; List<VoltPoint> at = b == null ? null : b.Curve(); if (at == null) ok = false; else if (Near(at, Back_(w.CurvePut))) ok = b.Bend(Back_(w.CurveBefore)) == 0; } List<KeyValuePair<string, int>> last = new List<KeyValuePair<string, int>>(w.Before); last.Reverse(); // a level goes back while its switch is still on
            foreach (KeyValuePair<string, int> x in last) { int put, wide; if (!w.Put.TryGetValue(x.Key, out put)) continue; if (Wide_(w, x.Key, out wide)) { IEachScreen s = (IEachScreen)card; if (s.GiveBack(x.Key, put, x.Value) != 0) ok = false; if (s.Count(x.Key) < wide) { owed.Before[x.Key] = x.Value; owed.Put[x.Key] = put; owed.Wide[x.Key] = wide; } continue; } int? v = card.Get(x.Key); if (v == null) { owed.Before[x.Key] = x.Value; owed.Put[x.Key] = put; continue; } if (v.Value != put) continue; if (card.Set(x.Key, x.Value) != 0) ok = false; }
            if (w.Fan) ok &= card.Calm(w.FanBefore) == 0; if (ok && owed.Put.Count > 0) ok = Store.Write(Later, new JavaScriptSerializer().Serialize(owed)); if (ok) Drop();
        }
        void Drop() { Gone_(file); }
        internal string Brand { get { return brand; } } internal string Sign_ { get { return now; } }
        /// Leaves the choices on the card, because the game goes on without the program. Whoever comes next adopts them, or gives them back.
        internal void Let() { now = ""; if (card != null) card.Dispose(); card = null; } internal void Adopt(string sign) { if (Left) now = sign; }
        public void Dispose() { if (On || Left) Restore(); if (card != null) card.Dispose(); card = null; }
        public static string Why(int e) { return e == Swapped ? Lang.T("O driver da placa foi trocado com o Box Box aberto. Ele reabre sozinho em uma hora calma, e os seus ajustes voltam com ele.") : e == -1 ? Lang.T("O driver desta placa não oferece estes ajustes.") : e == -2 ? Lang.T("Falta aceitar o aviso da Intel, em Desempenho.") : e == -4 ? Lang.T("A placa não guardou o valor pedido. Voltei ao original.") : e == -6 ? Lang.T("A curva desta placa mudou desde o desenho, talvez com o driver. Desenhe de novo.") : e == ArcTune.Reset || e == ArcTune.Restart ? Lang.T("Esta placa só troca isso depois de reiniciar. Como o ajuste é só do jogo, deixei no original.") : e == -5 ? Lang.T("O driver ainda não deixou a placa voltar ao original, então não mudei mais nada nela. Tento de novo quando o jogo fechar.") : Lang.T("O driver recusou o ajuste da placa (código ") + e + Lang.T("). Voltei ao original."); }
    }

    sealed partial class Ui
    {
        List<Dial_> cardDials; List<VoltPoint> cardCurve; VoltGraph cardGraph; bool cardAsked, cardFans, cardWaiver, cardWired; string cardSeen, cardLost, cardSaid; Action cardShow = delegate { };
        /// The card at the top of the page, which is what the person sees first: still asking, the driver did not answer, nothing to adjust, or where the settings are.
        void CardSay_()
        {
            if (!noNvidia) return; string state = Fails_ || !example && cardLost != null ? "bad" : Waits_ || !example && cardDials == null ? "read" : (example ? SampleDials() : cardDials).Count == 0 ? "none" : "on", name = gpuName == "" ? Lang.T("Placa de vídeo") : gpuName, now = state + cardLost + name; if (now == cardSaid) return; cardSaid = now;
            string rest = Lang.T(" Temperatura, uso e memória vêm do próprio Windows. O resto do Box Box é igual: FPS, overlay, benchmark e os gráficos de cada jogo."); Get<Border>("OtherGpu").Child = state == "bad" ? Failed_(name + Lang.T(": o driver não respondeu"), (cardLost ?? Broke_(new COMException())) + Lang.T(" Nada foi mudado na placa."), Retry_(delegate { cardLost = null; cardAsked = false; CardSee(last); })) : state == "read" ? Reading_(name + Lang.T(": perguntando ao driver"), Lang.T("Leva alguns segundos.")) : Nothing("\uE950", name + (state == "none" ? Lang.T(": nada para ajustar") : Lang.T(": dá para ajustar")), (state == "none" ? Lang.T("O driver desta placa não oferece ajustes.") : Lang.T("Os ajustes estão mais abaixo, em Ajuste da placa.")) + rest);
        }
        internal static string DialName(string id) { return CardLook.Has(id) ? CardLook.Name(id) : id == "curve" ? Lang.T("Curva de voltagem") : id == "floor" ? Lang.T("Clock mínimo") : id == "current" ? Lang.T("Limite de corrente") : id == "extra" ? Lang.T("Voltagem a mais ou a menos") : id == "power" ? Lang.T("Limite de energia") : id == "clock" ? Lang.T("Clock máximo") : id == "volts" ? Lang.T("Voltagem") : id == "memory" ? Lang.T("Memória da placa") : id == "offset" ? Lang.T("Clock a mais ou a menos") : Lang.T("Limite de temperatura"); }
        static string DialSays(string id) { return CardLook.Has(id) ? CardLook.Says(id) : id == "floor" ? Lang.T("Impede o clock de cair em cena leve. Mais alto, mais calor.") : id == "current" ? Lang.T("Quanta corrente a placa pode puxar. Menos, menos calor nos picos.") : id == "extra" ? Lang.T("Mais voltagem aguenta mais clock, esquenta mais e gasta a placa mais cedo.") : id == "power" ? Lang.T("Menos watts, menos calor e um pouco menos de FPS.") : id == "volts" ? Lang.T("Mais baixa esquenta menos, até o ponto em que a placa falha.") : id == "temp" ? Lang.T("Acima disso a placa baixa o clock sozinha.") : id == "memory" ? Lang.T("Sobe o clock da memória. Riscos ou cores erradas no jogo querem dizer que passou do ponto.") : Lang.T("Mais clock sem voltagem para ele é o que faz a placa falhar."); }
        /// The newest cards of AMD count from what the chip decides by itself, so the same choice is a difference and not a value.
        static string DialName(Dial_ d) { return d.Min < 0 && d.Id == "floor" ? Lang.T("Clock mínimo, a mais ou a menos") : d.Min < 0 && d.Id == "clock" ? DialName("offset") : d.Min < 0 && d.Id == "volts" ? Lang.T("Voltagem a mais ou a menos") : DialName(d.Id); }
        /// Only with a card of AMD or of Intel and none of NVIDIA. The driver is asked once.
        void CardSee(Stats s)
        {
            CardSay_(); if (!noNvidia) return; if (example) { if (Fails_ || Waits_) return; cardAsked = true; cardDials = SampleDials(); if (cardCurve == null) cardCurve = SampleCurve(); } if (!cardAsked) { cardAsked = true; Behind_(delegate { List<Dial_> l = null; List<VoltPoint> bent = null; bool wind = false, waiver = false; string who; using (Adapter a = new Adapter()) { a.Read(new Stats()); who = Cards.Maker(a.Name); } using (ICardTune t = CardKeeper.For(who)) if (t != null) { l = t.Dials(); if (l != null && t is IBend) bent = ((IBend)t).Curve(); CardKeeper.Original(System.IO.Path.Combine(Folder, "placa-original.json"), l); wind = l != null && t.Fans; waiver = t.Waiver; } DriverWatch old = Cards.Watch(who); bool gone = l == null && old != null && old.Gone; Window.Dispatcher.BeginInvoke(new Action(delegate { if (gone) { cardLost = Lang.T("O driver da placa foi trocado com o Box Box aberto. Feche esta janela e abra de novo."); cardDials = null; CardSay_(); return; } cardDials = l ?? new List<Dial_>(); cardCurve = bent; cardFans = wind; cardWaiver = waiver; if (wind) FanSee(); CardSee(last); })); }, delegate(string say) { cardLost = say; cardDials = null; CardSay_(); }); }
            if (cardDials == null || cardDials.Count == 0) return; if (!cardWired) WireCard(); string key = cardGame + "|" + (config.Game(cardGame) != null && config.Game(cardGame).Card != null) + CardKeeper.Sign(config.CardFor(cardGame), "") + config.CardAccepted + config.GameMode + book.Games.Count; if (key == cardSeen) return; cardSeen = key; cardShow();
        }
        /// An invented card, only for the pictures of the screens.
        static List<Dial_> SampleDials() { return new List<Dial_> { new Dial_ { Id = "power", Min = -10, Max = 15, Unit = "%" }, new Dial_ { Id = "volts", Min = 700, Max = 1200, Step = 5, Now = 1100, Unit = " mV" }, CardLook.Turn("zero", true), CardLook.Turn("lag", true), CardLook.Turn("chill", false), CardLook.Turn("frtc", true), CardLook.Level("frtcat", "frtc", 141, 30, 300, 1), CardLook.Turn("sharp", false), CardLook.Level("sharpat", "sharp", 50, 0, 100, 1), CardLook.Pick("vsync", 1, delegate { return true; }), CardLook.Turn("fluid", false) }; }
        string cardGame; ComboBox cardScope; // null: every game
        /// The choices being changed now. For a game that still follows the others, it gets a copy of theirs.
        Dictionary<string, int> CardMine() { if (cardGame == null) return config.CardSet; if (config.Game(cardGame) == null) config.Remember(cardGame, Of(cardGame).Name); GameProfile g = config.Game(cardGame); if (g.Card == null) g.Card = new Dictionary<string, int>(config.CardSet); return g.Card; }
        int CardAt(Dial_ d) { int v; return config.CardFor(cardGame).TryGetValue(d.Id, out v) ? v : d.Now; }
        void CardPut(Dial_ d, int v)
        {
            Dictionary<string, int> c = CardMine(); if (v == d.Now) c.Remove(d.Id); else c[d.Id] = v; if (v <= 0) return; foreach (string other in CardLook.Against(d.Id)) { Dial_ o = cardDials.Find(delegate(Dial_ x) { return x.Id == other; }); if (o == null || CardAt(o) == 0) continue; if (o.Now == 0) c.Remove(other); else c[other] = 0; }
        }
        /// The curve over the one of the factory. It goes with the other choices: only in games, for all of them or for one, and away after a fall.
        FrameworkElement CardBend(Func<bool> open, List<Action> mine)
        {
            StackPanel p = new StackPanel(); p.Margin = new Thickness(0, 11, 0, 4); TextBlock head = new TextBlock(); head.Text = Lang.T("Curva de voltagem"); head.FontWeight = FontWeights.SemiBold; p.Children.Add(head); TextBlock say = Small(Lang.T("Quanto clock a placa faz em cada voltagem. Tracejado: a de fábrica. Com a curva, o clock a mais acima não entra.")); say.Margin = new Thickness(0, 2, 0, 8); p.Children.Add(say);
            VoltGraph g = cardGraph = new VoltGraph(); g.Height = 210; System.Windows.Automation.AutomationProperties.SetName(g, Lang.T("Curva de voltagem e clock. Setas para os lados escolhem o ponto, para cima e para baixo mudam o clock.")); p.Children.Add(g); TextBlock at = new TextBlock(); at.FontWeight = FontWeights.SemiBold; at.MinWidth = 230; at.VerticalAlignment = VerticalAlignment.Center; at.Margin = new Thickness(0, 0, 12, 0);
            Action tell = delegate { VoltPoint v = g.Point; at.Text = v == null ? "" : v.Mv + " mV: " + v.Now + " MHz" + (v.Shift == 0 ? Lang.T(", original") : " (" + (v.Shift > 0 ? "+" : "−") + Math.Abs(v.Shift) + ")"); }; Action keep = delegate { if (loading) return; Dictionary<string, int> c = CardMine(); foreach (string k in new List<string>(c.Keys)) if (CardKeeper.Bent(k)) c.Remove(k); foreach (VoltPoint v in cardCurve) if (v.Shift != 0) c["v" + v.Mv] = v.Shift; g.InvalidateVisual(); tell(); Changed(false); cardSeen = null; CardSee(last); }; g.Chosen = tell; g.Changed = keep;
            WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 10, 0, 0); w.Children.Add(at); Action<int> by = delegate(int n) { if (g.Point == null) return; VoltPlan.Move(cardCurve, g.At, g.Point.Shift + n); keep(); }; foreach (Button b in new Button[] { Act("−15 MHz", delegate { by(-VoltPlan.Step); }), Act("+15 MHz", delegate { by(VoltPlan.Step); }), Act(Lang.T("Segurar o clock daqui em diante"), delegate { VoltPlan.Flat(cardCurve, g.At); keep(); }), Act(Lang.T("Voltar ao original"), delegate { foreach (VoltPoint v in cardCurve) v.Shift = 0; keep(); }) }) { b.Margin = new Thickness(0, 0, 8, 8); w.Children.Add(b); } p.Children.Add(w);
            mine.Add(delegate { SortedDictionary<int, int> d = CardKeeper.Drawn(config.CardFor(cardGame)); foreach (VoltPoint v in cardCurve) { int s; v.Shift = d.TryGetValue(v.Mv, out s) ? s : 0; } g.Set(cardCurve); tell(); p.IsEnabled = open(); p.Opacity = p.IsEnabled ? 1 : .5; }); return p;
        }
        FrameworkElement CardRow(Dial_ d, Func<bool> open)
        {
            FrameworkElement line; if (d.Switch) line = Switch(DialName(d), DialSays(d.Id), delegate { return CardAt(d) > 0; }, delegate(bool v) { CardPut(d, v ? 1 : 0); }); else if (d.Values != null) line = Line(DialName(d), DialSays(d.Id), Options(d.Names, delegate { return Array.IndexOf(d.Values, CardAt(d)); }, delegate(int i) { CardPut(d, d.Values[i]); })); else line = Line(DialName(d), DialSays(d.Id), Slide(d.Min, d.Max, d.Step, d.Unit, delegate { return CardAt(d); }, delegate(int v) { CardPut(d, v); }));
            rows.Add(delegate { bool may = CardLook.Has(d.Id) || open(); line.IsEnabled = may; line.Opacity = may ? 1 : .5; }); if (d.Under == null) return line; Dial_ up = cardDials.Find(delegate(Dial_ x) { return x.Id == d.Under; }); return Shown(line, delegate { return up != null && CardAt(up) >= d.UnderAt; });
        }
        void WireCard()
        {
            cardWired = true; board = Get<StackPanel>("CurveArea"); pair = null; rows = new List<Action>(); List<Action> mine = rows; first = true; after = delegate(bool all) { Changed(false); cardSeen = null; CardSee(last); }; Func<bool> open = delegate { return !cardWaiver || config.CardAccepted; };
            cardScope = new ComboBox(); cardScope.Width = 190; cardScope.SelectionChanged += delegate { ComboBoxItem i = cardScope.SelectedItem as ComboBoxItem; if (loading || i == null) return; cardGame = (string)i.Tag; cardSeen = null; CardSee(last); }; FrameworkElement scope = Line(Lang.T("Vale para"), Lang.T("Entra quando o jogo abre e volta ao que era quando fecha, ou no próximo início se o computador cair."), cardScope);
            Button same = Act(Lang.T("Usar o mesmo de todos os jogos"), delegate { GameProfile g = config.Game(cardGame); if (g == null) return; g.Card = null; Changed(false); cardSeen = null; CardSee(last); }); same.HorizontalAlignment = HorizontalAlignment.Left; same.Margin = new Thickness(0, 0, 0, 11); Shown(same, delegate { GameProfile g = cardGame == null ? null : config.Game(cardGame); return g != null && g.Card != null; });
            TextBlock off = Small(Lang.T("Parado: ligue o Modo Jogo, acima, para isto valer.")); off.Margin = new Thickness(0, 0, 0, 11); off.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); Shown(off, delegate { return !config.GameMode && config.CardFor(cardGame).Count > 0; });
            List<UIElement> chip = new List<UIElement>(), look = new List<UIElement>(); foreach (Dial_ d in cardDials) (CardLook.Has(d.Id) ? look : chip).Add(CardRow(d, open));
            if (cardCurve != null) chip.Add(CardBend(open, mine)); if (chip.Count > 0) { if (cardWaiver) chip.Insert(0, Switch(Lang.T("Aceito o aviso da Intel"), Lang.T("A Intel exige: mudar clock, energia e temperatura pode deixar o computador instável e afetar a garantia."), delegate { return config.CardAccepted; }, delegate(bool v) { config.CardAccepted = v; if (!v) config.CardDrop(); })); TextBlock note = Small(Lang.T("Só nos jogos, pela biblioteca oficial do driver. Nesta marca não há teste automático: mude pouco de cada vez. Se o computador cair com isto ligado, volto ao original e não uso mais.")); note.Margin = new Thickness(0, 11, 0, 11); chip.Add(note); }
            if (look.Count > 0) { TextBlock note = Small(Lang.T("São as opções do driver, só com o jogo aberto. Algumas não funcionam juntas: ao ligar uma, a outra desliga.")); note.Margin = new Thickness(0, 11, 0, 11); look.Add(note); } List<UIElement> top = chip.Count > 0 ? chip : look; top.InsertRange(0, new UIElement[] { scope, same, off });
            if (chip.Count > 0) { Box(Lang.T("Ajuste da placa"), chip.ToArray()); boxed.Margin = new Thickness(0, 0, 0, 14); } if (look.Count > 0) { Box(Lang.T("Imagem e resposta nos jogos"), look.ToArray()); boxed.Margin = new Thickness(0, 0, 0, 14); }
            cardShow = delegate
            {
                bool was = loading; loading = true; try
                {
                    List<KeyValuePair<string, GameInfo>> l = new List<KeyValuePair<string, GameInfo>>(); foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && g.Value.Seconds > 0) l.Add(g); if (cardScope.Items.Count != l.Count + 1) { l.Sort(delegate(KeyValuePair<string, GameInfo> a, KeyValuePair<string, GameInfo> b) { return b.Value.Seconds.CompareTo(a.Value.Seconds); }); cardScope.Items.Clear(); cardScope.Items.Add(new ComboBoxItem { Content = Lang.T("Todos os jogos") }); foreach (KeyValuePair<string, GameInfo> g in l) cardScope.Items.Add(new ComboBoxItem { Content = g.Value.Name, Tag = g.Key }); }
                    foreach (ComboBoxItem i in cardScope.Items) if ((string)i.Tag == cardGame) cardScope.SelectedItem = i; foreach (Action a in mine) a();
                }
                finally { loading = was; }
            };
        }
    }
}
