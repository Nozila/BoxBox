using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    /// What the computer is playing, two channels one after the other. Behind an interface so that the tests need no sound card.
    interface IPlaying : IDisposable { int Hertz { get; } /* false: the output is gone, like headphones taken out */ bool Drain(List<short> to); }

    /// The sound of the computer for who is using it from far. Nothing is listened to before somebody asks, and it stops three seconds after they stop asking. Only what the computer plays, never the microphone.
    sealed class Echo : IDisposable
    {
        internal const int Head = 24, Late = 3000; const int Wait = 1200; readonly Func<IPlaying> open; readonly Func<uint> tenths; readonly object turn = new object(); readonly Stopwatch watch = Stopwatch.StartNew(); IPlaying from; List<short> kept = new List<short>(); int waiting, cut = 1; uint sent; long asked = -9999, failed = -9999; readonly int[] last = new int[2], step = new int[2];
        public Echo(Func<IPlaying> open, Func<uint> tenths) { this.open = open; this.tenths = tenths; }
        internal bool On { get { return from != null; } }
        /// What played since the last time, at least 20 milliseconds of it, or an empty answer when the computer is silent. null: too many at once, or there is no output of sound.
        public byte[] Next(Func<bool> still)
        {
            Interlocked.Exchange(ref asked, watch.ElapsedMilliseconds); if (Interlocked.Increment(ref waiting) > 2) { Interlocked.Decrement(ref waiting); return null; } try
            {
                lock (turn)
                {
                    if (!still()) return null; if (from == null) { if (watch.ElapsedMilliseconds - failed < 1000) Thread.Sleep(300); try { from = open(); } catch (IOException) { failed = watch.ElapsedMilliseconds; return null; } catch (COMException) { failed = watch.ElapsedMilliseconds; return null; } cut = Math.Max(1, from.Hertz / 44000); kept.Clear(); last[0] = last[1] = step[0] = step[1] = 0; }
                    long until = watch.ElapsedMilliseconds + Wait; int hertz = from.Hertz / cut; while (true) { if (!from.Drain(kept)) { Close(); return Shut(new short[0], hertz); } if (kept.Count / 2 / cut >= hertz / 50 || watch.ElapsedMilliseconds > until) break; Interlocked.Exchange(ref asked, watch.ElapsedMilliseconds); Thread.Sleep(5); if (!still()) return null; }
                    int n = kept.Count / 2 / cut, most = hertz / 4; if (n > most) { int gone = (n - most) * cut * 2; kept.RemoveRange(0, gone); sent += (uint)(n - most); n = most; } /* it stood still for a while: what matters is now */ short[] o = new short[n * 2]; for (int i = 0; i < n; i++) for (int c = 0; c < 2; c++) { int sum = 0; for (int k = 0; k < cut; k++) sum += kept[(i * cut + k) * 2 + c]; o[i * 2 + c] = (short)(sum / cut); } kept.RemoveRange(0, n * cut * 2); return Shut(o, hertz);
                }
            }
            finally { Interlocked.Decrement(ref waiting); }
        }
        byte[] Shut(short[] o, int hertz) { int n = o.Length / 2; byte[] b = new byte[Head + n]; b[0] = 1; BitConverter.GetBytes(hertz).CopyTo(b, 4); BitConverter.GetBytes(sent).CopyTo(b, 8); BitConverter.GetBytes(tenths()).CopyTo(b, 12); for (int c = 0; c < 2; c++) { BitConverter.GetBytes((short)last[c]).CopyTo(b, 16 + c * 4); b[18 + c * 4] = (byte)step[c]; } for (int i = 0; i < n; i++) b[Head + i] = (byte)(Code(o[2 * i], 0) | Code(o[2 * i + 1], 1) << 4); sent += (uint)n; return b; }
        /// IMA ADPCM: each sample becomes four bits that say how far it is from the one before. A quarter of the size, and almost no work for either side.
        internal static readonly int[] Steps = { 7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 }; internal static readonly int[] Walk = { -1, -1, -1, -1, 2, 4, 6, 8 };
        int Code(int s, int c) { int size = Steps[step[c]], d = s - last[c], r = 0; if (d < 0) { r = 8; d = -d; } int got = size >> 3; if (d >= size) { r |= 4; d -= size; got += size; } if (d >= size >> 1) { r |= 2; d -= size >> 1; got += size >> 1; } if (d >= size >> 2) { r |= 1; got += size >> 2; } last[c] = Math.Max(-32768, Math.Min(32767, last[c] + ((r & 8) != 0 ? -got : got))); step[c] = Math.Max(0, Math.Min(88, step[c] + Walk[r & 7])); return r; }
        void Close() { if (from != null) from.Dispose(); from = null; kept.Clear(); }
        /// Asked once a second by the session.
        public void Look() { if (from == null || watch.ElapsedMilliseconds - Interlocked.Read(ref asked) < Late) return; Dispose(); }
        public void Dispose() { ThreadPool.QueueUserWorkItem(delegate { lock (turn) if (watch.ElapsedMilliseconds - Interlocked.Read(ref asked) >= Late || over) Close(); }); } bool over; internal void End() { over = true; Dispose(); }
    }
}
