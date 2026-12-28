using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// The graphics chip as Windows itself knows it, whoever made it: AMD, Intel or an NVIDIA without its library. Temperature, use and
    /// memory come this way; watts and clock come from the library of the maker, when its driver left one.
    sealed class Adapter : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct List_ { public uint Count; public IntPtr Items; } [StructLayout(LayoutKind.Sequential)] struct Question { public uint Adapter; public int Kind; public IntPtr Data; public uint Size; } [StructLayout(LayoutKind.Sequential)] struct Handle { public uint Adapter; }
        [DllImport("gdi32")] static extern int D3DKMTEnumAdapters2(ref List_ a); [DllImport("gdi32")] static extern int D3DKMTQueryAdapterInfo(ref Question q); [DllImport("gdi32")] static extern int D3DKMTCloseAdapter(ref Handle h);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query); [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter); [DllImport("pdh")] static extern uint PdhCollectQueryData(IntPtr query); [DllImport("pdh")] static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("pdh", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
        public string Name = ""; public double Memory; uint handle; bool looked, none; IntPtr query, use, held; int reads; ICard card; bool asked;
        static bool Ask(uint adapter, int kind, IntPtr data, int size) { for (int i = 0; i < size; i += 4) Marshal.WriteInt32(data, i, 0); Question q = new Question(); q.Adapter = adapter; q.Kind = kind; q.Data = data; q.Size = (uint)size; return D3DKMTQueryAdapterInfo(ref q) == 0; }
        /// The adapter with the most memory of its own is the one that games run on.
        bool Find()
        {
            if (looked) return !none; looked = true; none = true; IntPtr list = Marshal.AllocHGlobal(16 * 20), data = Marshal.AllocHGlobal(2080); try
            {
                List_ a = new List_(); a.Count = 16; a.Items = list; if (D3DKMTEnumAdapters2(ref a) != 0) return false; string luid = null; double most = -1; for (int i = 0; i < a.Count; i++)
                {
                    uint h = (uint)Marshal.ReadInt32(list, i * 20); double own = Ask(h, 3, data, 24) ? Marshal.ReadInt64(data, 0) / 1073741824.0 : -1; string name = Ask(h, 8, data, 2080) ? Marshal.PtrToStringUni(data) : ""; bool drawn = name.IndexOf("Basic Render", StringComparison.OrdinalIgnoreCase) >= 0; if (own > most && !drawn) { if (!none) Close(handle); most = own; handle = h; Name = name; Memory = own; luid = "luid_0x" + Marshal.ReadInt32(list, i * 20 + 8).ToString("X8") + "_0x" + Marshal.ReadInt32(list, i * 20 + 4).ToString("X8") + "_phys_0"; none = false; } else Close(h);
                }
                if (none) return false; if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) { query = IntPtr.Zero; return true; } if (PdhAddEnglishCounter(query, @"\GPU Engine(*" + luid + @"*engtype_3D)\Utilization Percentage", IntPtr.Zero, out use) != 0) use = IntPtr.Zero; if (PdhAddEnglishCounter(query, @"\GPU Adapter Memory(" + luid + @"*)\Dedicated Usage", IntPtr.Zero, out held) != 0) held = IntPtr.Zero; return true;
            }
            catch (EntryPointNotFoundException) { return false; } finally { Marshal.FreeHGlobal(list); Marshal.FreeHGlobal(data); }
        }
        static void Close(uint h) { Handle c = new Handle(); c.Adapter = h; D3DKMTCloseAdapter(ref c); }
        /// The values of every instance of a counter, added; -1 when there are none.
        internal static double Sum(IntPtr counter) { double sum = -1; Each(counter, delegate(string n, double v) { sum = Math.Max(0, sum) + v; }); return sum; }
        internal static void Each(IntPtr counter, Action<string, double> one)
        {
            uint size = 0, n; if (counter == IntPtr.Zero) return; PdhGetFormattedCounterArray(counter, 0x200, ref size, out n, IntPtr.Zero); if (size == 0 || size > 1 << 21) return; IntPtr b = Marshal.AllocHGlobal((int)size); try { if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out n, b) != 0) return; for (int i = 0; i < n; i++) if (Marshal.ReadInt32(b, i * 24 + 8) <= 1) one(Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, i * 24)), BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, i * 24 + 16))); } finally { Marshal.FreeHGlobal(b); }
        }
        public void Read(Stats s)
        {
            if (!Find()) return; IntPtr data = Marshal.AllocHGlobal(64); try { if (Ask(handle, 62, data, 64)) { double t = Marshal.ReadInt32(data, 56) / 10.0; if (t > 5 && t < 125) s.GpuTemp = t; int fan = Marshal.ReadInt32(data, 48); if (fan > 0 && fan < 20000 && s.FanGpu <= 0) s.FanGpu = fan; } } finally { Marshal.FreeHGlobal(data); }
            if (query != IntPtr.Zero && PdhCollectQueryData(query) == 0 && ++reads > 1) { double u = Sum(use), m = Sum(held); if (u >= 0) s.GpuUse = Math.Min(100, u); if (m >= 0 && Memory > .2) { s.VideoUsed = Math.Min(Memory, m / 1073741824.0); s.VideoTotal = Memory; } }
            if (!asked) { asked = true; card = Cards.For(Name); } if (card != null) try { card.Read(s); } catch (Exception) { card = null; } // whatever an unknown driver does, the numbers of Windows stay
        }
        public void Dispose() { if (card != null) card.Dispose(); card = null; asked = false; if (query != IntPtr.Zero) PdhCloseQuery(query); query = use = held = IntPtr.Zero; if (looked && !none) Close(handle); looked = none = false; reads = 0; }
    }

    /// The processor's own numbers, asked to the machine, so that nothing here is tied to one model.
    public static class Chip
    {
        [DllImport("kernel32")] static extern bool GetLogicalProcessorInformationEx(int kind, IntPtr data, ref uint size); [DllImport("kernel32")] static extern uint GetSystemFirmwareTable(uint provider, uint id, byte[] data, uint size);
        /// Top: the fastest clock in MHz; Base: the one it holds without boost; Mixed: it has fast and small cores.
        public static readonly int Base, Top; public static readonly bool Mixed;
        /// The name the maker gave it, to notice when it is another one.
        public static string Name { get { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) return ((k == null ? null : k.GetValue("ProcessorNameString") as string) ?? "?").Trim(); } }
        static Chip()
        {
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) { object v = k == null ? null : k.GetValue("~MHz"); Base = v is int && (int)v > 400 ? (int)v : 2000; } int sure = Promised(); if (sure > 400) Base = sure; // the registry of a hybrid processor tells another number (3110 for one of 2500)
            uint size = GetSystemFirmwareTable(0x52534D42, 0, null, 0); byte[] b = new byte[size]; if (size > 8 && GetSystemFirmwareTable(0x52534D42, 0, b, size) == size) Top = Fastest(b); if (Top < Base * 1.05 || Top > 7500) Top = (int)(Base * 1.6); Mixed = Kinds() > 1;
        }
        /// The maximum speed in the board's own table, for the processor in use.
        internal static int Fastest(byte[] b) { int at = 8, top = 0; while (at + 4 < b.Length) { int kind = b[at], length = b[at + 1]; if (length < 4) break; if (kind == 4 && length > 0x18 && at + 0x18 < b.Length && (b[at + 0x18] & 0x40) != 0) top = Math.Max(top, b[at + 0x14] | b[at + 0x15] << 8); at += length; while (at + 1 < b.Length && (b[at] != 0 || b[at + 1] != 0)) at++; at += 2; if (kind == 127) break; } return top; }
        [DllImport("powrprof")] static extern int CallNtPowerInformation(int level, IntPtr give, int given, [Out] int[] take, int size);
        /// The speed without boost, as the power manager of Windows knows it. 0 when it does not say.
        static int Promised() { try { int n = Environment.ProcessorCount; int[] o = new int[n * 6]; if (CallNtPowerInformation(11, IntPtr.Zero, 0, o, o.Length * 4) != 0) return 0; int top = 0; for (int i = 0; i < n; i++) top = Math.Max(top, o[i * 6 + 1]); return top; } catch (DllNotFoundException) { return 0; } catch (EntryPointNotFoundException) { return 0; } }
        static int Kinds()
        {
            uint size = 0; try { GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref size); if (size == 0) return 1; IntPtr d = Marshal.AllocHGlobal((int)size); try { if (!GetLogicalProcessorInformationEx(0, d, ref size)) return 1; HashSet<byte> l = new HashSet<byte>(); for (int at = 0; at < size; at += Marshal.ReadInt32(d, at + 4)) l.Add(Marshal.ReadByte(d, at + 9)); return l.Count; } finally { Marshal.FreeHGlobal(d); } } catch (EntryPointNotFoundException) { return 1; }
        }
        /// What the small cores may do when the fast ones are held at mhz; the same number when all cores are alike.
        public static int Small(int mhz) { return Mixed ? (int)(mhz * .733) : mhz; }
    }

    /// A temperature from Windows' own zones on a computer that was never tested. Many boards leave a fixed number there, so a zone only
    /// counts after it was seen moving, and the hottest one that moves is taken.
    sealed class Zones
    {
        readonly Dictionary<string, double[]> seen = new Dictionary<string, double[]>();
        /// Kelvin times ten goes in, degrees come out, or -1 while no zone has earned trust.
        public double Take(IEnumerable<KeyValuePair<string, double>> now)
        {
            double best = -1; foreach (KeyValuePair<string, double> z in now) { double t = Math.Round(z.Value / 10 - 273.15, 1); if (t < 15 || t > 115) continue; double[] r; if (!seen.TryGetValue(z.Key, out r)) seen[z.Key] = r = new double[] { t, t }; r[0] = Math.Min(r[0], t); r[1] = Math.Max(r[1], t); if (r[1] - r[0] >= 4) best = Math.Max(best, t); } return best;
        }
    }
}
