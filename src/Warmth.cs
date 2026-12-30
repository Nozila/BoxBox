using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// What a graphics chip may offer besides the clocks: a temperature to stay under, and the wait between a command and the picture.
    interface IWarm { bool WarmReady { get; } void Extra(int degrees, bool lag); int WarmError { get; } double Lag { get; } }

    /// The temperature the card tries to stay under, the same limit other tuning programs show. NVIDIA gives the range; most notebooks give none, and then nothing is offered.
    sealed partial class Nvidia
    {
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetTemperatureThreshold")] static extern int WarmAt(IntPtr d, int kind, out uint t); [DllImport("nvml", EntryPoint = "nvmlDeviceSetTemperatureThreshold")] static extern int WarmSet(IntPtr d, int kind, ref int t);
        [DllImport("nvml", EntryPoint = "nvmlDeviceGetFanSpeed")] static extern int FanShare(IntPtr d, out uint percent); bool noShare;
        const int Lowest = 4, Current_ = 5, Highest_ = 6; int warmWas; // warmWas: found before the first change, to be given back
        /// least, most and now; most is 0 when this card does not let it change.
        internal static int[] Warmth(int a, int b, int now) { return a >= 40 && b <= 110 && b > a && now >= a && now <= b ? new int[] { a, b, now } : new int[] { 0, 0, 0 }; }
        int[] WarmRange() { try { uint a, b, now; if (WarmAt(device, Lowest, out a) == 0 && WarmAt(device, Highest_, out b) == 0 && WarmAt(device, Current_, out now) == 0) return Warmth((int)a, (int)b, (int)now); } catch (EntryPointNotFoundException) { } return Warmth(0, 0, 0); }
        /// Only the elevated helper may. 0 gives back what was there. What was never changed is never written.
        [HandleProcessCorruptedStateExceptions] public int Warm(int degrees)
        {
            try
            {
                if (degrees == 0 && warmWas == 0) return 0; if (!Open()) return 999; int[] r = WarmRange(); if (r[1] == 0) return 3; if (warmWas == 0) warmWas = r[2]; int to = degrees == 0 ? warmWas : Math.Max(r[0], Math.Min(r[1], degrees)), want = to, e = WarmSet(device, Current_, ref want); uint back; if (e == 0 && (WarmAt(device, Current_, out back) != 0 || back != to)) e = 996; if (degrees == 0 && e == 0) warmWas = 0; return e;
            }
            catch (AccessViolationException) { CardLib.Fell(); broken = true; return 995; } catch (DllNotFoundException) { return 998; } catch (EntryPointNotFoundException) { return 997; }
        }
        /// The clock of the memory, and the fans in percent where the card tells them.
        void Aside(Stats s) { uint v; if (Clock(device, 2, out v) == 0 && v > 0) s.VideoMhz = v; if (noShare) return; try { int e = FanShare(device, out v); if (e == 0 && v <= 200) s.FanShare = (int)v; else if (e == 3) noShare = true; } catch (EntryPointNotFoundException) { noShare = true; } }
    }

    /// How long a command takes to become a picture. Games with NVIDIA Reflex write it down for whoever asks Windows: a test command goes in, the game says which frame took it, and later that the frame is out. Nothing enters the game. Written from the public header of that log.
    public sealed class Waits
    {
        public const int Source = 0x0d216f06; public static readonly Guid Provider = new Guid("0d216f06-82a6-4d49-bc4f-8f38ae56efab"); const int Took = 8, Out = 5; readonly object gate = new object(); readonly Dictionary<ulong, long> on = new Dictionary<ulong, long>(); readonly Queue<double[]> last = new Queue<double[]>(); long asked, now;
        /// size: bytes of the event, which is what tells a command (4) from a mark of a frame (12, or 16 in the newer ones). at: in units of 100 ns.
        public void Take(int size, uint mark, ulong frame, long at)
        {
            lock (gate)
            {
                now = Math.Max(now, at); if (size == 4) { asked = at; return; } if (size != 12 && size != 16) return; if (mark == Took) { if (asked > 0 && at >= asked) { if (on.Count > 64) on.Clear(); if (!on.ContainsKey(frame)) on[frame] = asked; } asked = 0; return; }
                long from; if (mark != Out || !on.TryGetValue(frame, out from)) return; on.Remove(frame); double ms = (at - from) / 10000.0; if (ms < .5 || ms > 1000) return; last.Enqueue(new double[] { at, ms }); while (last.Count > 40) last.Dequeue();
            }
        }
        /// The middle one of the last ten seconds, in milliseconds. -1 while the game tells nothing.
        public double Now(long at) { lock (gate) { List<double> l = new List<double>(); foreach (double[] x in last) if (at - x[0] < 100000000) l.Add(x[1]); if (l.Count < 3) return -1; l.Sort(); return l[l.Count / 2]; } }
        public double Now() { long at; lock (gate) at = now; return Now(at); }
        public void Clear() { lock (gate) { on.Clear(); last.Clear(); asked = now = 0; } }
    }
}
