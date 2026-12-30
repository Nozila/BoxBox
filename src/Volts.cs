using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace BoxBox
{
    /// One point of the curve that says how fast the graphics chip runs at each voltage. Mhz is the clock the chip came with, Shift what was added to it.
    public sealed class VoltPoint { public int Index, Mv, Mhz, Shift; public int Now { get { return Mhz + Shift; } } }

    /// What the person drew: megahertz to add at each voltage. Kept as text, "850:120;900:90", because it travels between processes and inside the profiles.
    public static class VoltPlan
    {
        public const int Most = 128, Lowest = -1500, Step = 15;
        public static SortedDictionary<int, int> Parse(string text)
        {
            SortedDictionary<int, int> d = new SortedDictionary<int, int>(); foreach (string x in (text ?? "").Split(';')) { string[] p = x.Split(':'); int mv, shift; if (d.Count >= Most || p.Length != 2 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out mv) || !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out shift) || mv < 300 || mv > 1500) continue; shift = Fit(shift); if (shift != 0) d[mv] = shift; } return d;
        }
        /// Never more on top than the search for the ideal point may use; down is free, because less clock at a voltage is always safe.
        public static int Fit(int shift) { return Math.Max(Lowest, Math.Min(GpuLimits.MaxOffset, (int)Math.Round(shift / (double)Step) * Step)); }
        public static string Text(IEnumerable<KeyValuePair<int, int>> d) { StringBuilder b = new StringBuilder(); foreach (KeyValuePair<int, int> x in d) if (x.Value != 0) b.Append(b.Length > 0 ? ";" : "").Append(x.Key.ToString(CultureInfo.InvariantCulture)).Append(':').Append(x.Value.ToString(CultureInfo.InvariantCulture)); return b.ToString(); }
        public static string Clean(string text) { return Text(Parse(text)); }
        /// The curve of this chip with what was drawn, by voltage.
        public static void Lay(List<VoltPoint> l, string text) { SortedDictionary<int, int> d = Parse(text); foreach (VoltPoint p in l) { int s; p.Shift = d.TryGetValue(p.Mv, out s) ? s : 0; } }
        public static string Of(List<VoltPoint> l) { SortedDictionary<int, int> d = new SortedDictionary<int, int>(); foreach (VoltPoint p in l) if (p.Shift != 0) d[p.Mv] = p.Shift; return Text(d); }
        /// Moves one point and keeps the curve climbing: the ones before never pass it and the ones after never stay below it.
        public static void Move(List<VoltPoint> l, int at, int shift)
        {
            if (at < 0 || at >= l.Count) return; l[at].Shift = Fit(shift); int now = l[at].Now; for (int i = at - 1; i >= 0; i--) if (l[i].Now > now) l[i].Shift = Down(now - l[i].Mhz); for (int i = at + 1; i < l.Count; i++) if (l[i].Now < now) l[i].Shift = Fit(now - l[i].Mhz);
        }
        static int Down(int shift) { return Math.Max(Lowest, (int)Math.Floor(shift / (double)Step) * Step); }
        /// The usual undervolt: from this voltage up the clock stays where it is, so the chip has no reason to ask for more voltage.
        public static void Flat(List<VoltPoint> l, int at) { if (at < 0 || at >= l.Count) return; int now = l[at].Now; for (int i = at + 1; i < l.Count; i++) l[i].Shift = Math.Min(l[i].Shift, Down(now - l[i].Mhz)); }
    }

    /// The curve of voltage and frequency, point by point, through the library of NVIDIA's own driver. NVIDIA does not document these calls: the layout below is the
    /// one open projects found and agree on, so every reading is checked and anything out of place makes this step aside. Reading needs no permission; writing does.
    sealed class VoltCurve
    {
        internal const int InfoSize = 6188, StatusSize = 7208, ControlSize = 9248, Head = 68, Slots = 255; const int InfoStep = 24, StatusStep = 28, ControlStep = 36, ShiftAt = 20;
        [DllImport("nvapi64", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain(); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int List_([Out] IntPtr[] chips, out int n); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Pass(IntPtr chip, byte[] data);
        static T Call<T>(uint id) where T : class { IntPtr p = Query(id); if (p == IntPtr.Zero) throw new EntryPointNotFoundException(); return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }
        IntPtr chip; byte[] original; // original: the table found before the first change
        int Open() { if (!CardLib.Same()) return CardLib.Old; if (chip != IntPtr.Zero) return 0; int r = Call<Plain>(0x0150E828)(), n; if (r != 0) return r; IntPtr[] all = new IntPtr[64]; r = Call<List_>(0xE5AC921F)(all, out n); if (r != 0) return r; if (n < 1) return -6; chip = all[0]; return 0; }
        static byte[] Clean(int size, byte[] mask) { byte[] b = new byte[size]; BitConverter.GetBytes(size | 1 << 16).CopyTo(b, 0); if (mask != null) Array.Copy(mask, 4, b, 4, 32); return b; }
        int Take(out byte[] info, out byte[] status, out byte[] control)
        {
            status = control = null; info = Clean(InfoSize, null); int r = Open(); if (r != 0) return r; if ((r = Call<Pass>(0x507B4B59)(chip, info)) != 0) return r; status = Clean(StatusSize, info); if ((r = Call<Pass>(0x21537AD4)(chip, status)) != 0) return r; control = Clean(ControlSize, info); return Call<Pass>(0x23F1B133)(chip, control);
        }
        /// null and a reason in code when this driver or this chip does not answer the way it is expected to.
        [HandleProcessCorruptedStateExceptions] public List<VoltPoint> Read(out int code)
        {
            try { byte[] a, b, c; code = Take(out a, out b, out c); if (code != 0) return null; List<VoltPoint> l = Parse(a, b, c); if (l == null) code = -996; else if (Moved(a)) code = ReadOnly; return l; } catch (AccessViolationException) { CardLib.Fell(); code = CardLib.Old; } catch (DllNotFoundException) { code = -999; } catch (EntryPointNotFoundException) { code = -998; } return null;
        }
        /// Newer drivers (610.88 was the first one seen here) say what each point belongs to in the first two numbers of the line, and not in the last two. The clocks and the voltages stayed where they were.
        /// Where that driver keeps what is added to each point could not be confirmed, because nothing was added to any. So this curve is shown and never written.
        internal const int ReadOnly = -994;
        internal static bool Moved(byte[] info) { bool old = false, now = false; for (int i = 0; i < Slots; i++) { if ((info[4 + i / 8] & 1 << i % 8) == 0) continue; int at = Head + i * InfoStep; old |= BitConverter.ToInt32(info, at + 20) == 1; now |= BitConverter.ToInt32(info, at) == 0 && BitConverter.ToInt32(info, at + 4) == 1; } return now && !old; }
        static bool Core(byte[] info, int i, bool moved) { int at = Head + i * InfoStep; return (info[4 + i / 8] & 1 << i % 8) != 0 && (moved ? BitConverter.ToInt32(info, at) == 0 && BitConverter.ToInt32(info, at + 4) == 1 : BitConverter.ToInt32(info, at + 16) != 1 && BitConverter.ToInt32(info, at + 20) == 1); }
        /// Only points of the graphics clock: the same table also has the ones of the memory. A curve that does not climb with the voltage was read wrong, and none is better than a wrong one.
        internal static List<VoltPoint> Parse(byte[] info, byte[] status, byte[] control)
        {
            bool moved = Moved(info); List<VoltPoint> l = new List<VoltPoint>(); for (int i = 0; i < Slots; i++)
            {
                if (!Core(info, i, moved)) continue; if (moved) for (int k = 0; k < ControlStep; k += 4) if (BitConverter.ToInt32(control, Head + i * ControlStep + k) != 0) return null; /* something is added here, and it is not known what */ VoltPoint p = new VoltPoint(); p.Index = i; int khz = BitConverter.ToInt32(status, Head + i * StatusStep + 4), uv = BitConverter.ToInt32(status, Head + i * StatusStep + 8), shift = BitConverter.ToInt32(control, Head + i * ControlStep + ShiftAt);
                if (khz == 0 && uv == 0) continue; if (khz < 50000 || khz > 6000000 || uv < 300000 || uv > 1500000 || Math.Abs((long)shift) > 3000000) return null; p.Mv = (int)Math.Round(uv / 1000.0); p.Shift = (int)Math.Round(shift / 1000.0); p.Mhz = (int)Math.Round((khz - (long)shift) / 1000.0); l.Add(p);
            }
            for (int i = 1; i < l.Count; i++) if (l[i].Mv <= l[i - 1].Mv || l[i].Now < l[i - 1].Now - 30) return null; return l.Count < 10 || l.Count > VoltPlan.Most ? null : l;
        }
        /// The table with what was drawn on top of what the chip came with. Everything else in it goes back exactly as it was read.
        internal static byte[] Lay(byte[] control, List<VoltPoint> l, IDictionary<int, int> want)
        {
            byte[] b = (byte[])control.Clone(); Array.Clear(b, 4, 32); foreach (VoltPoint p in l) { int s; if (!want.TryGetValue(p.Mv, out s)) s = 0; b[4 + p.Index / 8] |= (byte)(1 << p.Index % 8); BitConverter.GetBytes(VoltPlan.Fit(s) * 1000).CopyTo(b, Head + p.Index * ControlStep + ShiftAt); } return b;
        }
        /// The curve is still the one asked for: an order that only changes the clock limit must not write it all again.
        public bool Holds(IDictionary<int, int> want) { int code; List<VoltPoint> l = Read(out code); return l != null && Fits(l, want); }
        internal static bool Fits(List<VoltPoint> l, IDictionary<int, int> want) { foreach (VoltPoint p in l) { int s; want.TryGetValue(p.Mv, out s); if (Math.Abs(p.Shift - VoltPlan.Fit(s)) > VoltPlan.Step) return false; } return true; }
        /// Only the elevated helper may. What the driver kept is read back, and a difference takes everything away again.
        [HandleProcessCorruptedStateExceptions] public int Write(IDictionary<int, int> want)
        {
            try
            {
                byte[] a, b, c; int r = Take(out a, out b, out c); if (r != 0) return r; if (Moved(a)) return ReadOnly; List<VoltPoint> l = Parse(a, b, c); if (l == null) return -996; int known = 0; foreach (int mv in want.Keys) if (l.Exists(delegate(VoltPoint p) { return p.Mv == mv; })) known++; if (known < want.Count) return -995; // drawn on another chip, or on a curve that changed with the driver
                if (original == null) original = c; byte[] put = Lay(c, l, want); r = Call<Pass>(0x0733E009)(chip, put); if (r != 0) { Restore(); return r; } int code; List<VoltPoint> back = Read(out code); if (back == null) { Restore(); return code; }
                if (!Fits(back, want)) { Restore(); return -997; } return 0;
            }
            catch (AccessViolationException) { CardLib.Fell(); return CardLib.Old; } catch (DllNotFoundException) { return -999; } catch (EntryPointNotFoundException) { return -998; }
        }
        [HandleProcessCorruptedStateExceptions] public int Restore()
        {
            if (original == null) return 0; try { byte[] a, b, c; int r = Take(out a, out b, out c); if (r != 0) return r; List<VoltPoint> l = Parse(a, b, c); byte[] put = (byte[])original.Clone(); Array.Clear(put, 4, 32); if (l != null) foreach (VoltPoint p in l) put[4 + p.Index / 8] |= (byte)(1 << p.Index % 8); else for (int i = 0; i < Slots; i++) if (BitConverter.ToInt32(a, Head + i * InfoStep + 20) == 1) put[4 + i / 8] |= (byte)(a[4 + i / 8] & 1 << i % 8); r = Call<Pass>(0x0733E009)(chip, put); if (r == 0) original = null; return r; } catch (AccessViolationException) { CardLib.Fell(); return CardLib.Old; } catch (DllNotFoundException) { return -999; } catch (EntryPointNotFoundException) { return -998; }
        }
        /// Why there is no curve, for the person.
        public static string Why(int code) { return CardLib.Gone && code == CardLib.Old ? Lang.T("O driver da placa foi trocado com o Box Box aberto. Feche esta janela: ele reabre sozinho, e a curva volta.") : code == -999 ? Lang.T("O driver da NVIDIA não está neste computador.") : code == -998 || code == -9 || code == -104 ? Lang.T("Este driver não oferece a curva ponto a ponto.") : code == -996 ? Lang.T("A curva veio num formato que não reconheço, então prefiro não mexer.") : code == ReadOnly ? Lang.T("Com este driver da NVIDIA eu leio a curva, mas ainda não confirmei como mudar com segurança. Por enquanto ela é só para ver.") : code == -995 ? Lang.T("A curva da placa mudou desde o desenho, talvez com o driver. Leia de novo.") : code == -997 ? Lang.T("O driver não guardou a curva pedida. Voltei ao original.") : code == -137 ? Lang.T("O driver pediu a parte com permissão.") : Lang.T("O driver da NVIDIA recusou a curva (código ") + code + ")."; }
    }

    /// The side that asks for a curve. Apart from IGpu, because only NVIDIA's chips have it.
    interface ICurve { bool CurveReady { get; } void Curve(string plan); int CurveError { get; } bool CurveOn { get; } void Fans(string line); int FanError { get; } int FanNow { get; } }
}
