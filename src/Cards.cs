using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace BoxBox
{
    /// What the drivers of AMD and Intel tell and Windows does not: watts, clock, and why the chip is holding back. Only reading; nothing here
    /// can change a setting. The libraries come with each driver and are never shipped with this program.
    interface ICard : IDisposable { bool Read(Stats s); }

    static class Cards
    {
        /// The reader for this chip, or null when its maker has none here.
        public static ICard For(string name) { string n = (name ?? "").ToUpperInvariant(); if (n.Contains("AMD") || n.Contains("RADEON")) return new CardGuard(new Radeon(), Amd); if (n.Contains("INTEL") || n.Contains("ARC(")) return new CardGuard(new Arc_(), Intel); return null; }
        /// Whether each of these drivers is still the one of when its library was first asked.
        internal static readonly DriverWatch Amd = new DriverWatch(delegate { return Installed_("amd"); }), Intel = new DriverWatch(delegate { return Installed_("intel"); });
        internal static DriverWatch Watch(string maker) { return maker == "amd" ? Amd : maker == "intel" ? Intel : null; }
        /// The driver of every chip of this maker, from the registry: the one inside the processor and the card usually share it. null: none.
        static string Installed_(string maker)
        {
            List<string> l = new List<string>(); for (int i = 0; i < 10; i++) try { using (Microsoft.Win32.RegistryKey b = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)) using (Microsoft.Win32.RegistryKey k = b.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\" + i.ToString("0000"))) { string v = k == null || Maker(k.GetValue("DriverDesc") as string) != maker ? null : k.GetValue("DriverVersion") as string; if (!string.IsNullOrEmpty(v) && !l.Contains(v)) l.Add(v); } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } catch (System.IO.IOException) { } return l.Count == 0 ? null : string.Join("|", l.ToArray());
        }
        /// "nvidia", "amd", "intel" or "".
        public static string Maker(string name) { string n = (name ?? "").ToUpperInvariant(); return n.Contains("NVIDIA") || n.Contains("GEFORCE") || n.Contains("QUADRO") ? "nvidia" : n.Contains("AMD") || n.Contains("RADEON") ? "amd" : n.Contains("INTEL") || n.Contains("ARC(") ? "intel" : ""; }
        internal static bool Fits(double v, double from, double to) { return v >= from && v <= to; }
        /// Watts that the card can really use. A card that is waking up has answered 590 W here, and it takes 85: one such reading between two good ones is left out, and so is anything far above its own limit (0: not known).
        internal static double Sane(double[] past, double v, double limit) { if (!Fits(v, 0, limit > 0 ? limit * 2 : 1000)) return -1; double a = past[0], b = past[1]; past[0] = b; past[1] = v; return b < 0 ? v : a < 0 ? Math.Min(b, v) : Math.Max(Math.Min(a, b), Math.Min(Math.Max(a, b), v)); }
        /// A resting card answers 12 W, then 590, then 12 again: between two good readings the last good one stays, for some twenty of them. After that nobody knows. kept: the value and how many were missed.
        internal static double Steady(double[] kept, double w) { if (w >= 0) { kept[0] = w; kept[1] = 0; return w; } return kept[0] >= 0 && ++kept[1] <= 20 ? kept[0] : -1; }
        /// The limit of the card in watts. In a laptop the driver does not tell the one that can be set, only the one in force and the largest it takes. 0: nobody knows.
        internal static double Ceiling(uint inForce, uint set, uint most) { uint v = Math.Max(inForce, Math.Max(set, most)); return v < 5000 || v > 1000000 ? 0 : v / 1000.0; }
        /// Loaded only from the folder of Windows, where the driver leaves it, so a file with the same name next to a game is never picked up.
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string name, IntPtr none, uint flags); [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr m, string name); [DllImport("kernel32")] static extern bool FreeLibrary(IntPtr m);
        internal static IntPtr Load(string name) { return LoadLibraryEx(name, IntPtr.Zero, 0x800); } internal static void Free(IntPtr m) { if (m != IntPtr.Zero) FreeLibrary(m); }
        internal static T Call<T>(IntPtr m, string name) where T : class { IntPtr p = GetProcAddress(m, name); return p == IntPtr.Zero ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }
    }

    /// Between the program and the library of a driver that may be changed at any moment. Once it was, nothing of the old one is called again, not even to say goodbye.
    sealed class CardGuard : ICard
    {
        readonly ICard card; readonly DriverWatch watch; public CardGuard(ICard c, DriverWatch w) { card = c; watch = w; }
        [HandleProcessCorruptedStateExceptions] public bool Read(Stats s) { if (!watch.Same()) return false; try { return card.Read(s); } catch (AccessViolationException) { watch.Fell(); return false; } }
        [HandleProcessCorruptedStateExceptions] public void Dispose() { if (watch.Same()) try { card.Dispose(); } catch (AccessViolationException) { watch.Fell(); } }
    }

    /// AMD, through ADL. The table of sensors is the same for the cards from 2019 on; older ones answer nothing and stay with what Windows tells.
    sealed class Radeon : ICard
    {
        delegate IntPtr Room(int size); delegate int Create(Room r, int connected, out IntPtr context); delegate int Destroy(IntPtr context); delegate int Count(IntPtr context, out int n); delegate int List_(IntPtr context, IntPtr info, int size); delegate int Query(IntPtr context, int adapter, IntPtr data);
        const int Info = 1572, Sensors = 256; readonly Room room = delegate(int size) { return Marshal.AllocCoTaskMem(size); }; IntPtr library, context, data; Query query; Destroy destroy; int at = -1; bool looked;
        void Open()
        {
            looked = true; library = Cards.Load("atiadlxx.dll"); if (library == IntPtr.Zero) return; Create create = Cards.Call<Create>(library, "ADL2_Main_Control_Create"); destroy = Cards.Call<Destroy>(library, "ADL2_Main_Control_Destroy"); Count count = Cards.Call<Count>(library, "ADL2_Adapter_NumberOfAdapters_Get"); List_ list = Cards.Call<List_>(library, "ADL2_Adapter_AdapterInfo_Get"); query = Cards.Call<Query>(library, "ADL2_New_QueryPMLogData_Get");
            int n; if (create == null || destroy == null || count == null || list == null || query == null || create(room, 1, out context) != 0) { context = IntPtr.Zero; return; } if (count(context, out n) != 0 || n <= 0 || n > 250) return; data = Marshal.AllocHGlobal(4 + Sensors * 8); IntPtr all = Marshal.AllocHGlobal(n * Info);
            try
            {
                for (int i = 0; i < n * Info; i += 4) Marshal.WriteInt32(all, i, 0); if (list(context, all, n * Info) != 0) return; double best = -1; List<int> seen = new List<int>();
                for (int i = 0; i < n; i++) { int index = Marshal.ReadInt32(all, i * Info + 4), bus = Marshal.ReadInt32(all, i * Info + 264); if (seen.Contains(bus)) continue; int[] v = Ask(index); if (v == null) continue; seen.Add(bus); double weight = Math.Max(Of(v, 73), Of(v, 23)) + (Of(v, 9) > 0 ? 1000 : 0); /* memory with its own sensor: the big chip, not the one inside the processor */ if (weight > best) { best = weight; at = index; } }
            }
            finally { Marshal.FreeHGlobal(all); }
        }
        int[] Ask(int adapter) { for (int i = 0; i < 4 + Sensors * 8; i += 4) Marshal.WriteInt32(data, i, 0); if (query(context, adapter, data) != 0) return null; int[] v = new int[Sensors]; bool any = false; for (int i = 0; i < Sensors; i++) { v[i] = Marshal.ReadInt32(data, 4 + i * 8) != 0 ? Marshal.ReadInt32(data, 8 + i * 8) : int.MinValue; any |= v[i] != int.MinValue; } return any ? v : null; }
        static double Of(int[] v, int sensor) { return v[sensor] == int.MinValue ? -1 : v[sensor]; }
        /// From the table to the readings. A number out of any reason is left out.
        internal static bool Take(int[] v, Stats s)
        {
            double clock = Of(v, 1), edge = Of(v, 8), hot = Of(v, 27), watts = Math.Max(Of(v, 23), Of(v, 73)), use = Of(v, 19), fan = Of(v, 14), why = Of(v, 35); if (Cards.Fits(clock, 1, 4500)) s.GpuMhz = clock; if (Cards.Fits(Of(v, 2), 1, 6000)) s.VideoMhz = Of(v, 2); if (Cards.Fits(edge, 5, 125)) s.GpuTemp = edge; else if (Cards.Fits(hot, 5, 130)) s.GpuTemp = hot; if (Cards.Fits(watts, 1, 900)) s.GpuWatts = watts; if (Cards.Fits(use, 0, 100)) s.GpuUse = use; if (Cards.Fits(fan, 1, 20000)) s.FanGpu = (int)fan;
            if (why >= 0) { s.GpuPower = ((int)why & 1) != 0; s.GpuHot = ((int)why & 2) != 0; } return clock > 0 || watts > 0;
        }
        public bool Read(Stats s) { if (!looked) Open(); if (at < 0) return false; int[] v = Ask(at); return v != null && Take(v, s); }
        public void Dispose() { if (context != IntPtr.Zero) destroy(context); if (data != IntPtr.Zero) Marshal.FreeHGlobal(data); Cards.Free(library); context = data = library = IntPtr.Zero; at = -1; looked = false; }
    }

    /// Intel, through the control library that comes with its driver. Watts come from an energy counter, so the first reading has none.
    sealed class Arc_ : ICard
    {
        delegate int Start(IntPtr args, out IntPtr api); delegate int Stop(IntPtr api); delegate int Devices(IntPtr api, ref uint count, IntPtr[] list); delegate int About(IntPtr device, IntPtr data); delegate int Telemetry(IntPtr device, IntPtr data);
        const int Size = 1024; IntPtr library, api, device, data; Telemetry telemetry; Stop stop; bool looked; double joules = -1, at = -1, busy = -1; bool shared; public string Name = "";
        void Open()
        {
            looked = true; library = Cards.Load("ControlLib.dll"); if (library == IntPtr.Zero) return; Start start = Cards.Call<Start>(library, "ctlInit"); stop = Cards.Call<Stop>(library, "ctlClose"); Devices devices = Cards.Call<Devices>(library, "ctlEnumerateDevices"); About about = Cards.Call<About>(library, "ctlGetDeviceProperties"); telemetry = Cards.Call<Telemetry>(library, "ctlPowerTelemetryGet"); if (start == null || stop == null || devices == null || about == null || telemetry == null) return;
            data = Marshal.AllocHGlobal(Size); IntPtr id = Marshal.AllocHGlobal(8); try
            {
                Clear(); Marshal.WriteInt32(data, 0, 36); Marshal.WriteInt32(data, 8, 1 << 16 | 1); if (start(data, out api) != 0) { api = IntPtr.Zero; return; } uint n = 0; if (devices(api, ref n, null) != 0 || n == 0 || n > 16) return; IntPtr[] all = new IntPtr[n]; if (devices(api, ref n, all) != 0) return;
                foreach (IntPtr d in all) { Clear(); Marshal.WriteInt32(data, 0, 320); Marshal.WriteByte(data, 4, 2); Marshal.WriteIntPtr(data, 8, id); Marshal.WriteInt32(data, 16, 8); bool known = about(d, data) == 0 && Marshal.ReadInt32(data, 64) == 0x8086, inside = known && (Marshal.ReadInt32(data, 188) & 1) != 0; string name = known ? Text(88, 100) : ""; if (known && (device == IntPtr.Zero || !inside)) { device = d; Name = name; shared = inside; if (!inside) break; } }
            }
            finally { Marshal.FreeHGlobal(id); }
        }
        void Clear() { for (int i = 0; i < Size; i += 4) Marshal.WriteInt32(data, i, 0); }
        string Text(int from, int most) { StringBuilder b = new StringBuilder(); for (int i = 0; i < most; i++) { byte c = Marshal.ReadByte(data, from + i); if (c == 0) break; b.Append((char)c); } return b.ToString().Trim(); }
        /// One value of the table, whatever its type; -1 when this chip does not have it.
        double Of(int from)
        {
            if (Marshal.ReadByte(data, from) == 0) return -1; int kind = Marshal.ReadInt32(data, from + 8); long raw = Marshal.ReadInt64(data, from + 16); switch (kind) { case 0: return (sbyte)raw; case 1: return (byte)raw; case 2: return (short)raw; case 3: return (ushort)raw; case 4: return (int)raw; case 5: return (uint)raw; case 6: case 7: return raw; case 8: return BitConverter.ToSingle(BitConverter.GetBytes((int)raw), 0); case 9: return BitConverter.Int64BitsToDouble(raw); default: return -1; }
        }
        public bool Read(Stats s)
        {
            if (!looked) Open(); if (device == IntPtr.Zero) return false; Clear(); Marshal.WriteInt32(data, 0, Size); Marshal.WriteByte(data, 4, 1); if (telemetry(device, data) != 0) { Clear(); Marshal.WriteInt32(data, 0, 808); if (telemetry(device, data) != 0) return false; }
            double now = Of(8), e = Math.Max(Of(32), Of(384)), clock = Of(80), temp = Of(104), work = Math.Max(Of(128), Of(152)), fan = Of(688); if (Cards.Fits(clock, 1, 4500)) s.GpuMhz = clock; if (Cards.Fits(temp, 5, 125)) s.GpuTemp = temp; if (Cards.Fits(fan, 1, 20000)) s.FanGpu = (int)fan; double step = at > 0 && now > at ? now - at : 0;
            if (step > .2 && step < 30) { if (!shared && e > joules && joules > 0) { /* inside a processor the counter is of the whole package */ double w = (e - joules) / step; if (Cards.Fits(w, .1, 600)) s.GpuWatts = w; } if (busy >= 0 && work >= busy) s.GpuUse = Math.Min(100, (work - busy) / step * 100); }
            at = now; joules = e; busy = work; s.GpuPower = Marshal.ReadByte(data, 200) != 0; s.GpuHot = Marshal.ReadByte(data, 201) != 0; s.GpuSpare = Marshal.ReadByte(data, 204) != 0; return clock > 0 || temp > 0;
        }
        public void Dispose() { if (api != IntPtr.Zero && stop != null) stop(api); if (data != IntPtr.Zero) Marshal.FreeHGlobal(data); Cards.Free(library); api = data = device = library = IntPtr.Zero; looked = false; joules = at = busy = -1; }
    }
}
