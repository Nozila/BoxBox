using System;
using System.Collections.Generic;
using System.IO;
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

    /// Radeon, through ADLX (GPUOpen). The interfaces are tables of functions, and the position of each one comes from the order of the public headers.
    sealed class RadeonTune : ICardTune
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Full(out ulong v); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Begin(ulong v, out IntPtr system); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int End();
        delegate int Out(IntPtr me, out IntPtr o); delegate int With(IntPtr me, IntPtr gpu, out IntPtr o); delegate int Can(IntPtr me, IntPtr gpu, out byte yes); delegate int Ask(IntPtr me, [MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr o); delegate int Number(IntPtr me, out int v); delegate int Put(IntPtr me, int v); delegate int Range(IntPtr me, out Span s); delegate int Ranges(IntPtr me, out Span speed, out Span temp); delegate uint Many(IntPtr me); delegate int One(IntPtr me, uint i, out IntPtr o); delegate int Give(IntPtr me, IntPtr o); delegate int Judge(IntPtr me, IntPtr o, out int bad); delegate int Leave(IntPtr me); delegate int Bit(IntPtr me, out byte v); delegate int Turn(IntPtr me, byte v);
        [StructLayout(LayoutKind.Sequential)] struct Span { public int Min, Max, Step; }
        IntPtr library, system, tuning, gpu, clock, power, fan, memory, steps, memorySteps; RadeonLook look; End end; bool looked; readonly List<IntPtr> held = new List<IntPtr>();
        internal static T At<T>(IntPtr o, int slot) where T : class { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size), typeof(T)); }
        internal static bool Good(int r) { return r >= 0 && r <= 2; } // done, already on, already initialized
        IntPtr Keep(IntPtr p) { if (p != IntPtr.Zero) held.Add(p); return p; }
        void Open()
        {
            if (looked) return; looked = true; library = Cards.Load("amdadlx64.dll"); if (library == IntPtr.Zero) return; Full full = Cards.Call<Full>(library, "ADLXQueryFullVersion"); Begin begin = Cards.Call<Begin>(library, "ADLXInitialize"); end = Cards.Call<End>(library, "ADLXTerminate"); ulong v; if (full == null || begin == null || end == null || !Good(full(out v)) || !Good(begin(v, out system)) || system == IntPtr.Zero) { system = IntPtr.Zero; return; }
            IntPtr list; if (!Good(At<Out>(system, 1)(system, out list)) || Keep(list) == IntPtr.Zero) return; uint n = At<Many>(list, 3)(list); for (uint i = 0; i < Math.Min(n, 8); i++) { IntPtr g; if (!Good(At<One>(list, 11)(list, i, out g)) || Keep(g) == IntPtr.Zero) continue; int kind; if (gpu == IntPtr.Zero || Good(At<Number>(g, 5)(g, out kind)) && kind == 2) gpu = g; } if (gpu == IntPtr.Zero) return; IntPtr services; if (Good(At<Out>(system, 7)(system, out services)) && Keep(services) != IntPtr.Zero) look = new RadeonLook(services, gpu, held); if (!Good(At<Out>(system, 8)(system, out tuning)) || Keep(tuning) == IntPtr.Zero) { tuning = IntPtr.Zero; return; }
            clock = Part(8, 14, "IADLXManualGraphicsTuning2"); power = Part(11, 17, "IADLXManualPowerTuning"); fan = Part(10, 16, "IADLXManualFanTuning"); memory = Part(9, 15, "IADLXManualVRAMTuning2");
            if (clock == IntPtr.Zero) steps = Part(8, 14, "IADLXManualGraphicsTuning1"); if (memory == IntPtr.Zero) memorySteps = Part(9, 15, "IADLXManualVRAMTuning1");
        }
        IntPtr Part(int can, int get, string id) { byte yes; IntPtr any, o; if (!Good(At<Can>(tuning, can)(tuning, gpu, out yes)) || yes == 0 || !Good(At<With>(tuning, get)(tuning, gpu, out any)) || Keep(any) == IntPtr.Zero) return IntPtr.Zero; return Good(At<Ask>(any, 2)(any, id, out o)) ? Keep(o) : IntPtr.Zero; }
        IntPtr Where(string id, out int range) { range = id == "clock" ? 6 : id == "volts" ? 9 : id == "memory" ? 7 : 3; return id == "power" ? power : id == "memory" ? memory : id == "clock" || id == "volts" ? clock : IntPtr.Zero; }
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
        public List<Dial_> Dials() { Open(); if (gpu == IntPtr.Zero) return null; List<Dial_> l = new List<Dial_>(); foreach (string id in new string[] { "power", "clock", "volts", "memory" }) { int r; IntPtr o = Where(id, out r); if (o == IntPtr.Zero) { Dial_ old = Step_(id); if (old != null) l.Add(old); continue; } Span s; int? now; if (!Good(At<Range>(o, r)(o, out s)) || s.Max <= s.Min || (now = Get(id)) == null) continue; l.Add(new Dial_ { Id = id, Min = s.Min, Max = s.Max, Step = Math.Max(1, s.Step), Now = now.Value, Unit = id == "power" ? "%" : id == "volts" ? " mV" : " MHz" }); } int? still = Get("zero"); if (still != null) l.Add(new Dial_ { Id = "zero", Switch = true, Max = 1, Now = still.Value }); if (look != null) look.Add(l); return l.Count == 0 && !Fans ? null : l; }
        /// Whether the fans may stop with little work. Only where the card has it.
        int? Still() { byte v; return fan != IntPtr.Zero && Good(At<Bit>(fan, 8)(fan, out v)) && v != 0 && Good(At<Bit>(fan, 9)(fan, out v)) ? v != 0 ? 1 : 0 : (int?)null; }
        public int? Get(string id) { if (id == "zero") return Still(); if (look != null && look.Has(id)) return look.Get(id); int r, v; IntPtr o = Where(id, out r); if (o == IntPtr.Zero) { o = Stairs(id, out r); List<int[]> now = o == IntPtr.Zero ? null : Climb(o, r); return now == null ? (int?)null : now[now.Count - 1][id == "volts" ? 1 : 0]; } return Good(At<Number>(o, r + 1)(o, out v)) ? v : (int?)null; }
        public int Set(string id, int value) { if (id == "zero") { if (Still() == null) return -1; int z = At<Turn>(fan, 10)(fan, (byte)(value > 0 ? 1 : 0)); return Good(z) ? 0 : z; } if (look != null && look.Has(id)) return look.Set(id, value); int r; IntPtr o = Where(id, out r); if (o == IntPtr.Zero) return Climb(id, value); int e = At<Put>(o, r + 2)(o, value); return Good(e) ? 0 : e; }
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
        public void Dispose() { for (int i = held.Count - 1; i >= 0; i--) At<Leave>(held[i], 1)(held[i]); held.Clear(); if (system != IntPtr.Zero && end != null) end(); Cards.Free(library); library = system = tuning = gpu = clock = power = fan = memory = steps = memorySteps = IntPtr.Zero; look = null; looked = false; }
    }

    /// Arc and the chips inside Intel's processors, through the graphics control library (IGCL).
    sealed class ArcTune : ICardTune
    {
        delegate int Start(IntPtr args, out IntPtr api); delegate int Stop(IntPtr api); delegate int Devices(IntPtr api, ref uint count, IntPtr[] list); delegate int About(IntPtr device, IntPtr data); delegate int Plain(IntPtr device); delegate int Read_(IntPtr device, out double v); delegate int Write_(IntPtr device, double v);
        const int Size = 1024, Table = 908; IntPtr library, api, device, data; ArcLook look; Stop stop; bool looked, accepted; IntPtr[] fans = new IntPtr[0]; readonly Dictionary<string, double> scale = new Dictionary<string, double>();
        static readonly string[] Names = { "offset|8|GpuFrequencyOffset", "extra|56|GpuMaxVoltageOffset", "power|200|PowerLimit", "temp|248|TemperatureLimit" };
        void Clear() { for (int i = 0; i < Size; i += 4) Marshal.WriteInt32(data, i, 0); }
        void Open()
        {
            if (looked) return; looked = true; library = Cards.Load("ControlLib.dll"); if (library == IntPtr.Zero) return; Start start = Cards.Call<Start>(library, "ctlInit"); stop = Cards.Call<Stop>(library, "ctlClose"); Devices devices = Cards.Call<Devices>(library, "ctlEnumerateDevices"), blowers = Cards.Call<Devices>(library, "ctlEnumFans"); About about = Cards.Call<About>(library, "ctlGetDeviceProperties"), wing = Cards.Call<About>(library, "ctlFanGetProperties"); if (start == null || stop == null || devices == null || about == null) return;
            data = Marshal.AllocHGlobal(Size); IntPtr id = Marshal.AllocHGlobal(8); try
            {
                Clear(); Marshal.WriteInt32(data, 0, 36); Marshal.WriteInt32(data, 8, 1 << 16 | 1); if (start(data, out api) != 0) { api = IntPtr.Zero; return; } uint n = 0; if (devices(api, ref n, null) != 0 || n == 0 || n > 16) return; IntPtr[] all = new IntPtr[n]; if (devices(api, ref n, all) != 0) return;
                foreach (IntPtr d in all) { Clear(); Marshal.WriteInt32(data, 0, 320); Marshal.WriteByte(data, 4, 2); Marshal.WriteIntPtr(data, 8, id); Marshal.WriteInt32(data, 16, 8); if (about(d, data) != 0 || Marshal.ReadInt32(data, 64) != 0x8086) continue; bool inside = (Marshal.ReadInt32(data, 188) & 1) != 0; if (device == IntPtr.Zero || !inside) device = d; if (!inside) break; }
                if (device != IntPtr.Zero) look = new ArcLook(device, Cards.Call<ArcLook.Pass>(library, "ctlGetSupported3DCapabilities"), Cards.Call<ArcLook.Pass>(library, "ctlGetSet3DFeature")); n = 0; if (device == IntPtr.Zero || blowers == null || wing == null || blowers(device, ref n, null) != 0 || n == 0 || n > 8) return; IntPtr[] f = new IntPtr[n]; if (blowers(device, ref n, f) != 0) return; List<IntPtr> open = new List<IntPtr>(); foreach (IntPtr x in f) { Clear(); Marshal.WriteInt32(data, 0, 24); if (wing(x, data) == 0 && Marshal.ReadByte(data, 5) != 0 && (Marshal.ReadInt32(data, 8) & 4) != 0 && (Marshal.ReadInt32(data, 12) & 2) != 0) open.Add(x); } fans = open.ToArray(); // the ones that take a table, in percent
            }
            finally { Marshal.FreeHGlobal(id); }
        }
        /// Newer drivers use the unit they tell; older ones always megahertz, milliwatts and degrees.
        T Way<T>(string name, string what) where T : class { return Cards.Call<T>(library, "ctlOverclock" + name + what + "V2") ?? Cards.Call<T>(library, "ctlOverclock" + name + what); } bool New(string name) { return Cards.Call<Plain>(library, "ctlOverclock" + name + "SetV2") != null; }
        internal static double Whole(int unit) { return unit == 10 ? 1000 : unit == 3 ? .001 : 1; } // milliwatts are shown as watts, and volts as millivolts
        internal static bool Known(string id, int unit) { return id == "offset" ? unit == 0 : id == "extra" ? unit == 3 || unit == 11 || unit == 13 : id == "power" ? unit == 4 || unit == 10 || unit == 11 : unit == 5 || unit == 11; }
        public List<Dial_> Dials()
        {
            Open(); if (device == IntPtr.Zero) return null; List<Dial_> l = new List<Dial_>(); About props = Cards.Call<About>(library, "ctlOverclockGetProperties"); bool tunes = props != null; if (tunes) { Clear(); Marshal.WriteInt32(data, 0, 440); Marshal.WriteByte(data, 4, 1); if (props(device, data) != 0) { Clear(); Marshal.WriteInt32(data, 0, 296); tunes = props(device, data) == 0; } tunes &= Marshal.ReadByte(data, 5) != 0; }
            if (tunes) foreach (string x in Names)
            {
                string[] p = x.Split('|'); int at = int.Parse(p[1]), unit = Marshal.ReadInt32(data, at + 4); if (Marshal.ReadByte(data, at) == 0 || !Known(p[0], unit)) continue; double k = Whole(unit), low = Real(at + 8) / k, high = Real(at + 16) / k, step = Real(at + 24) / k; scale[p[0]] = New(p[2]) ? k : p[0] == "power" ? 1000 : 1; int? now = Get(p[0]); if (now == null || high <= low || high - low > 100000) continue; l.Add(new Dial_ { Id = p[0], Min = (int)Math.Ceiling(low), Max = (int)Math.Floor(high), Step = Math.Max(1, (int)Math.Round(step)), Now = now.Value, Unit = p[0] == "offset" ? " MHz" : unit == 11 ? "%" : p[0] == "temp" ? " °C" : p[0] == "extra" ? " mV" : " W" });
            }
            if (look != null) look.Add(l); return l.Count == 0 && !Fans ? null : l;
        }
        double Real(int at) { return BitConverter.Int64BitsToDouble(Marshal.ReadInt64(data, at)); }
        static string Named(string id) { foreach (string x in Names) if (x.StartsWith(id + "|")) return x.Split('|')[2]; return null; }
        public int? Get(string id) { if (look != null && look.Has(id)) return look.Get(id); string n = Named(id); double v; if (n == null || !scale.ContainsKey(id)) return null; Read_ r = Way<Read_>(n, "Get"); return r != null && r(device, out v) == 0 ? (int)Math.Round(v / scale[id]) : (int?)null; }
        public int Set(string id, int value) { if (look != null && look.Has(id)) return look.Set(id, value); string n = Named(id); if (n == null || !scale.ContainsKey(id)) return -1; if (!accepted) return -2; Write_ w = Way<Write_>(n, "Set"); return w == null ? -1 : w(device, value * scale[id]); }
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
        public void Dispose() { if (api != IntPtr.Zero && stop != null) stop(api); if (data != IntPtr.Zero) Marshal.FreeHGlobal(data); Cards.Free(library); api = data = device = library = IntPtr.Zero; fans = new IntPtr[0]; look = null; scale.Clear(); looked = accepted = false; }
    }

    /// Puts the choices for a Radeon or an Arc in force while a game is open, and gives the card back afterwards. What was there is on the disk before the first change.
    sealed class CardKeeper : IDisposable
    {
        public sealed class Was { public string Brand { get; set; } public Dictionary<string, int> Before { get; set; } public Dictionary<string, int> Put { get; set; } public bool Fan { get; set; } public string FanBefore { get; set; } }
        readonly string file; readonly Func<string, ICardTune> make; readonly string brand; ICardTune card; string now = ""; public int Error { get; private set; } public string Clash { get; private set; } /* what the driver turned off by itself, because it does not work together with something else */ public bool On { get { return now != ""; } }
        public CardKeeper(string path, string maker, Func<string, ICardTune> open) { file = path; brand = maker; make = open; }
        internal static ICardTune For(string maker) { return maker == "amd" ? new RadeonTune() : maker == "intel" ? (ICardTune)new ArcTune() : null; }
        internal static string Sign(Dictionary<string, int> want, string fans) { List<string> l = new List<string>(); if (want != null) foreach (KeyValuePair<string, int> x in want) l.Add(x.Key + "=" + x.Value); l.Sort(string.CompareOrdinal); return string.Join(",", l.ToArray()) + (string.IsNullOrEmpty(fans) ? "" : "|" + fans); }
        /// The curve through as many points as the card keeps, inside its own limits, and never slower when hotter.
        internal static List<int[]> Spread(FanLine line, int n, int cold, int hot, int least, int most) { if (line == null || !line.Any || n < 2 || hot <= cold || most <= least) return null; List<int[]> l = new List<int[]>(); int from = Math.Max(cold, line.Points[0][0]), to = Math.Min(hot, line.Points[line.Points.Count - 1][0]); if (to - from < n) { from = cold; to = hot; } for (int i = 0; i < n; i++) { int t = from + (to - from) * i / (n - 1); FanLine again = FanLine.Parse(line.Text); l.Add(new int[] { t, Math.Max(least, Math.Min(most, again.At(t, 0, 200))) }); } return l; }
        Was Kept() { try { return File.Exists(file) ? new JavaScriptSerializer().Deserialize<Was>(File.ReadAllText(file)) : null; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        public bool Left { get { return File.Exists(file); } }
        /// How the card was before this program: with a game open, what the driver answers is already the choice, and not the original.
        public static void Original(string file, List<Dial_> l) { Was w = new CardKeeper(file, null, null).Kept(); if (w == null || w.Before == null || l == null) return; foreach (Dial_ d in l) { int v; if (w.Before.TryGetValue(d.Id, out v)) d.Now = v; } }
        public void Set(Dictionary<string, int> want, string fans, bool accepted)
        {
            string sign = Sign(want, fans); if (sign != "" && accepted) sign += "+"; if (sign == now) return; if (now != "" || Left) Restore(); now = sign; Error = 0; Clash = null; if (sign == "") return; if (Left) { Error = -5; return; } /* the way back is still owed: writing it down again now would take the choice for the original */ if (card == null) card = make(brand); List<Dial_> all = card == null ? null : card.Dials(); if (all == null) { Error = -1; return; } if (card.Waiver && Deep(want)) { if (!accepted) { Error = -2; return; } card.Accept(); }
            Was w = new Was(); w.Brand = brand; w.Before = new Dictionary<string, int>(); w.Put = new Dictionary<string, int>(); if (want != null) foreach (Dial_ d in all) { int v, on; if (!want.TryGetValue(d.Id, out v)) continue; if (d.Under != null) { Dial_ up = all.Find(delegate(Dial_ y) { return y.Id == d.Under; }); if (!want.TryGetValue(d.Under, out on)) on = up == null ? 0 : up.Now; if (on < d.UnderAt) continue; } v = d.Fit(v); if (v == d.Now) continue; w.Before[d.Id] = d.Now; w.Put[d.Id] = v; } FanLine line = FanLine.Parse(fans); w.Fan = line.Any && card.Fans; w.FanBefore = w.Fan ? card.FanNow() : ""; if (w.Fan && w.FanBefore == null) w.Fan = false; /* without the way back, the fans stay with the card */ if (w.Put.Count == 0 && !w.Fan) return;
            if (!Keep(w)) { Error = -3; return; } foreach (KeyValuePair<string, int> x in w.Put) { int e = card.Set(x.Key, x.Value); int? back = e == 0 ? card.Get(x.Key) : null; Dial_ d = all.Find(delegate(Dial_ y) { return y.Id == x.Key; }); if (e != 0 || back == null || Math.Abs(back.Value - x.Value) > d.Slack) { Back(); now = sign; Error = e != 0 ? e : -4; return; } }
            if (w.Fan) { int e = card.Blow(line); if (e != 0) { Back(); now = sign; Error = e; return; } } if (Side(w, all)) Keep(w);
        }
        /// Some settings turn others off by themselves. What the driver did on its own is written down too, to be given back, and what was asked and did not stay is told.
        bool Side(Was w, List<Dial_> all)
        {
            bool more = false; List<string> lost = new List<string>(); foreach (Dial_ d in all) { if (!d.Look) continue; int? v = card.Get(d.Id); if (v == null) continue; int put; if (w.Put.TryGetValue(d.Id, out put)) { if (v.Value == put) continue; lost.Add(CardLook.Name(d.Id)); w.Put[d.Id] = v.Value; more = true; } else if (v.Value != d.Now) { w.Before[d.Id] = d.Now; w.Put[d.Id] = v.Value; more = true; } } Clash = lost.Count == 0 ? null : string.Join(", ", lost.ToArray()); return more;
        }
        bool Keep(Was w) { return Store.Write(file, new JavaScriptSerializer().Serialize(w)); }
        /// Something that touches the chip itself, and not only the picture.
        internal static bool Deep(Dictionary<string, int> want) { if (want != null) foreach (string k in want.Keys) if (!CardLook.Has(k)) return true; return false; }
        void Back() { string keep = now; Restore(); now = keep; }
        /// Only gives back what is still the way it was left; a value changed in the program of the maker stays.
        public void Restore()
        {
            now = ""; Was w = Kept(); if (w == null) return; if (w.Brand != brand || w.Before == null || w.Put == null) { Drop(); return; } if (card == null) card = make(brand); if (card == null) return; if (card.Dials() == null) { card.Dispose(); card = null; return; } /* the driver is not answering now, as right after the start: the original stays written down, and it is asked again later */ if (card.Waiver && Deep(w.Before)) card.Accept(); bool ok = true; List<KeyValuePair<string, int>> last = new List<KeyValuePair<string, int>>(w.Before); last.Reverse(); // a level goes back while its switch is still on
            foreach (KeyValuePair<string, int> x in last) { int? v = card.Get(x.Key); int put; if (v == null || !w.Put.TryGetValue(x.Key, out put) || v.Value != put) continue; if (card.Set(x.Key, x.Value) != 0) ok = false; }
            if (w.Fan) ok &= card.Calm(w.FanBefore) == 0; if (ok) Drop();
        }
        void Drop() { try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public void Dispose() { if (On || Left) Restore(); if (card != null) card.Dispose(); card = null; }
        public static string Why(int e) { return e == -1 ? Lang.T("O driver desta placa não oferece estes ajustes.") : e == -2 ? Lang.T("Falta aceitar o aviso da Intel, em Desempenho.") : e == -4 ? Lang.T("A placa não guardou o valor pedido. Voltei ao original.") : e == -5 ? Lang.T("O driver ainda não deixou a placa voltar ao original, então não mudei mais nada nela. Tento de novo quando o jogo fechar.") : Lang.T("O driver recusou o ajuste da placa (código ") + e + Lang.T("). Voltei ao original."); }
    }

    sealed partial class Ui
    {
        List<Dial_> cardDials; bool cardAsked, cardFans, cardWaiver, cardWired; string cardSeen, cardLost, cardSaid; Action cardShow = delegate { };
        /// The card at the top of the page, which is what the person sees first: still asking, the driver did not answer, nothing to adjust, or where the settings are.
        void CardSay_()
        {
            if (!noNvidia) return; string state = Fails_ || !example && cardLost != null ? "bad" : Waits_ || !example && cardDials == null ? "read" : (example ? SampleDials() : cardDials).Count == 0 ? "none" : "on", name = gpuName == "" ? Lang.T("Placa de vídeo") : gpuName, now = state + cardLost + name; if (now == cardSaid) return; cardSaid = now;
            string rest = Lang.T(" Temperatura, uso e memória vêm do próprio Windows. O resto do Box Box é igual: FPS, overlay, benchmark e os gráficos de cada jogo."); Get<Border>("OtherGpu").Child = state == "bad" ? Failed_(name + Lang.T(": o driver não respondeu"), (cardLost ?? Broke_(new COMException())) + Lang.T(" Nada foi mudado na placa."), Retry_(delegate { cardLost = null; cardAsked = false; CardSee(last); })) : state == "read" ? Reading_(name + Lang.T(": perguntando ao driver"), Lang.T("Leva alguns segundos.")) : Nothing("\uE950", name + (state == "none" ? Lang.T(": nada para ajustar") : Lang.T(": dá para ajustar")), (state == "none" ? Lang.T("O driver desta placa não oferece ajustes.") : Lang.T("Os ajustes estão mais abaixo, em Ajuste da placa.")) + rest);
        }
        internal static string DialName(string id) { return CardLook.Has(id) ? CardLook.Name(id) : id == "extra" ? Lang.T("Voltagem a mais ou a menos") : id == "power" ? Lang.T("Limite de energia") : id == "clock" ? Lang.T("Clock máximo") : id == "volts" ? Lang.T("Voltagem") : id == "memory" ? Lang.T("Memória da placa") : id == "offset" ? Lang.T("Clock a mais ou a menos") : Lang.T("Limite de temperatura"); }
        static string DialSays(string id) { return CardLook.Has(id) ? CardLook.Says(id) : id == "extra" ? Lang.T("Mais voltagem aguenta mais clock, esquenta mais e gasta a placa mais cedo.") : id == "power" ? Lang.T("Menos watts, menos calor e um pouco menos de FPS.") : id == "volts" ? Lang.T("Mais baixa esquenta menos, até o ponto em que a placa falha.") : id == "temp" ? Lang.T("Acima disso a placa baixa o clock sozinha.") : id == "memory" ? Lang.T("Sobe o clock da memória. Riscos ou cores erradas no jogo querem dizer que passou do ponto.") : Lang.T("Mais clock sem voltagem para ele é o que faz a placa falhar."); }
        /// The newest cards of AMD count from what the chip decides by itself, so the same choice is a difference and not a value.
        static string DialName(Dial_ d) { return d.Min < 0 && d.Id == "clock" ? DialName("offset") : d.Min < 0 && d.Id == "volts" ? Lang.T("Voltagem a mais ou a menos") : DialName(d.Id); }
        /// Only with a card of AMD or of Intel and none of NVIDIA. The driver is asked once.
        void CardSee(Stats s)
        {
            CardSay_(); if (!noNvidia) return; if (example) { if (Fails_ || Waits_) return; cardAsked = true; cardDials = SampleDials(); } if (!cardAsked) { cardAsked = true; Behind_(delegate { List<Dial_> l = null; bool wind = false, waiver = false; string who; using (Adapter a = new Adapter()) { a.Read(new Stats()); who = Cards.Maker(a.Name); } using (ICardTune t = CardKeeper.For(who)) if (t != null) { l = t.Dials(); CardKeeper.Original(System.IO.Path.Combine(Folder, "placa-original.json"), l); wind = l != null && t.Fans; waiver = t.Waiver; } Window.Dispatcher.BeginInvoke(new Action(delegate { cardDials = l ?? new List<Dial_>(); cardFans = wind; cardWaiver = waiver; if (wind) FanSee(); CardSee(last); })); }, delegate(string say) { cardLost = say; cardDials = null; CardSay_(); }); }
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
            if (chip.Count > 0) { if (cardWaiver) chip.Insert(0, Switch(Lang.T("Aceito o aviso da Intel"), Lang.T("A Intel exige: mudar clock, energia e temperatura pode deixar o computador instável e afetar a garantia."), delegate { return config.CardAccepted; }, delegate(bool v) { config.CardAccepted = v; if (!v) config.CardDrop(); })); TextBlock note = Small(Lang.T("Só nos jogos, pela biblioteca oficial do driver. Nesta marca não há teste automático: mude pouco de cada vez. Se o computador cair com isto ligado, volto ao original e não uso mais.")); note.Margin = new Thickness(0, 11, 0, 11); chip.Add(note); }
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
