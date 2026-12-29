using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace BoxBox
{
    public interface IClockLimit { bool Set(int mhz); void Restore(); }

    /// Windows' own "maximum processor frequency", in MHz. No driver and no administrator rights. What was there
    /// before is written to a file first, so that it also comes back after a power cut.
    public sealed class PowerPlan : IClockLimit
    {
        [DllImport("powrprof")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);
        [DllImport("powrprof")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr p);
        static Guid group = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        // First the efficiency cores, then the performance cores.
        static readonly Guid[] Settings = { new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"), new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101") };
        public static int Top { get { return Chip.Top; } }
        public sealed class Kept { public string Scheme { get; set; } public uint Small { get; set; } public uint Big { get; set; } }
        readonly string file; int now; bool saved;
        public PowerPlan(string path) { file = path; }
        static bool Active(out Guid g) { IntPtr p; g = Guid.Empty; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return false; g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return true; }
        static uint Read(Guid scheme, int i) { uint v; Guid s = Settings[i]; return PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref group, ref s, out v) == 0 ? v : 0; }
        static bool Write(Guid scheme, int i, uint v) { Guid s = Settings[i]; return PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref group, ref s, v) == 0; }
        /// 0 takes the limit away.
        public bool Set(int mhz)
        {
            if (mhz == now) return true; if (mhz <= 0) { Restore(); return true; } Guid g; if (!Active(out g)) return false;
            if (!saved) { Kept k = new Kept(); k.Scheme = g.ToString(); k.Small = Read(g, 0); k.Big = Read(g, 1); if (!Store.Write(file, new JavaScriptSerializer().Serialize(k))) return false; saved = true; }
            bool ok = Write(g, 1, (uint)mhz) & Write(g, 0, (uint)Chip.Small(mhz)); ok &= PowerSetActiveScheme(IntPtr.Zero, ref g) == 0; if (ok) now = mhz; else Restore(); return ok;
        }
        public void Restore()
        {
            now = 0; saved = false; if (!File.Exists(file)) return; Guid g;
            try { Kept k = new JavaScriptSerializer().Deserialize<Kept>(File.ReadAllText(file)); if (k != null && Guid.TryParse(k.Scheme, out g)) { Write(g, 0, k.Small); Write(g, 1, k.Big); Guid a; if (Active(out a)) PowerSetActiveScheme(IntPtr.Zero, ref a); } File.Delete(file); }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { }
        }
    }

    /// Asking the firmware for the temperature keeps a processor core busy for about 45 ms. Windows keeps the same number
    /// ready for almost nothing, so that one is used, and compared with the firmware now and then. If they disagree the
    /// firmware wins and is asked less often.
    public sealed class Thermometer
    {
        public volatile bool Often; readonly Func<double> exact, quick; double value = -1, since = 1e6; int wrong, right; public Thermometer(Func<double> firmware, Func<double> windows) { exact = firmware; quick = windows; }
        public bool Quick { get { return wrong < 2; } }
        public double Read(double seconds, double ceiling)
        {
            since += seconds; double q = Quick ? quick() : -1, wait = q >= 0 ? Often ? 4 : right >= 3 && q < ceiling - 15 ? 60 : 20 : value >= ceiling - 8 ? 2 : 5; if (since < wait - .1) { if (q >= 0) value = q; return value; }
            double e = exact(); since = 0; if (e < 0) return value = q; if (q >= 0) { if (Math.Abs(e - q) > 4) { wrong++; right = 0; since = 17; } else { wrong = 0; right++; } } /* three agreements in a row and a cool chip: the firmware is only asked once a minute */ return value = e;
        }
    }

    /// Holds the processor at the chosen temperature by trimming its clock a little at a time, which is what
    /// ThrottleStop's PROCHOT offset asks the chip to do. Below that temperature the processor is completely free.
    public sealed class Thermostat
    {
        public const int Step = 25; public static readonly int Floor = Lowest(Chip.Base); /* a little under the speed the maker promises for hours of work, whichever processor it is */ internal static int Lowest(int promised) { return (int)Math.Round(promised * .92 / 25) * 25; } int sent; double limit, ignored, idle, soft = -1, age = 1e6; readonly IClockLimit plan; Gains g = new Gains(); public void Use(Gains x) { if (x != null && x.Sane) g = x; }
        public int Limit { get { return sent; } } public bool Obeyed { get; private set; }
        public Thermostat(IClockLimit p) { plan = p; Obeyed = true; }
        public void Off() { limit = 0; if (sent != 0) plan.Restore(); sent = 0; ignored = idle = 0; soft = -1; age = 1e6; }
        public void Trust() { Obeyed = true; ignored = 0; }
        /// mhz is the measured clock of the performance cores, or negative when it is not known.
        public void Tick(double temp, double mhz, int target, double seconds)
        {
            if (temp < 0 || !Obeyed) { Off(); return; } age += seconds;
            // The reading comes in whole degrees and shakes. How much of a shake to follow is learned on each computer (Tamer). A real rise always counts at once.
            soft = soft < 0 ? temp : soft + (temp - soft) * g.Soft; double over = Math.Max(soft, temp > soft ? temp - 2 : soft) - target;
            if (limit > 0 && mhz > limit + 250) { ignored += seconds; if (ignored >= 20) { Obeyed = false; Off(); return; } } else ignored = 0;
            if (over >= .7)
            {
                // Start from what the processor is really doing: a limit above that would change nothing.
                double from = limit == 0 ? (mhz > 0 ? mhz : PowerPlan.Top) : mhz > 0 ? Math.Min(limit, mhz + 100) : limit; limit = Math.Max(Floor, from - Math.Min(160, g.Down * over) * Math.Min(1.5, seconds)); idle = 0;
            }
            else if (limit > 0 && over < -g.Dead)
            {
                limit += Math.Min(200, -over * g.Up) * Math.Min(1.5, seconds); idle = over <= -8 ? idle + seconds : 0; if (limit >= PowerPlan.Top || idle >= 15) limit = 0;
            }
            int to = (int)limit / Step * Step; if (to == sent || to != 0 && sent != 0 && (to > sent ? to - sent < g.Rise || age < g.Wait : sent - to < g.Fall || age < g.Wait && over < 4)) return; age = 0; if (to == 0) { plan.Restore(); sent = 0; } else if (plan.Set(to)) sent = to; else { Obeyed = false; Off(); }
        }
    }
}
