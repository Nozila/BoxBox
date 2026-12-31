using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// How many times in a second the mouse really tells where it is. Only the notices are counted, on a thread of its own, and only while the page of the mouse is in front.
    /// Windows gives the notices of the mouse to one part of a program at a time: when another part is already listening, this one stays quiet and takes nothing from it.
    internal sealed class Polls : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32", SetLastError = true)] static extern uint GetRegisteredRawInputDevices([Out] Device[] d, ref uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header);
        /// The count itself, apart from Windows: in goes when each notice came, out comes the fastest quarter of a second of the last moments. A hand that slows down makes the mouse tell less, so the slow parts say nothing about it.
        internal sealed class Count
        {
            const double Part = .25, Long = 1.6; readonly Queue<double> all = new Queue<double>(); readonly Queue<double> window = new Queue<double>(); readonly Queue<KeyValuePair<double, int>> best = new Queue<KeyValuePair<double, int>>(); double first = -1, last = -9;
            internal void Take(double now) { if (now - last > .12) { window.Clear(); first = now; } last = now; window.Enqueue(now); while (now - window.Peek() > Part) window.Dequeue(); if (now - first >= Part) best.Enqueue(new KeyValuePair<double, int>(now, window.Count - 1)); while (best.Count > 0 && now - best.Peek().Key > Long) best.Dequeue(); }
            /// In a second; 0 until there is a quarter of a second of movement without a stop.
            internal int Hertz { get { int most = 0; foreach (KeyValuePair<double, int> b in best) most = Math.Max(most, b.Value); return (int)Math.Round(most / Part); } }
            internal bool Moving(double now) { return now - last < .12; }
        }
        sealed class Ear : NativeWindow
        {
            readonly Polls of; readonly byte[] raw = new byte[128]; internal Ear(Polls p) { of = p; CreateParams c = new CreateParams(); c.Parent = new IntPtr(-3); CreateHandle(c); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0xFF) { uint size = (uint)raw.Length; /* what no device sent, a program did */ if (GetRawInputData(m.LParam, 0x10000003, raw, ref size, 24) != uint.MaxValue && size >= 48 && BitConverter.ToInt32(raw, 0) == 0 && BitConverter.ToInt64(raw, 8) != 0 && (BitConverter.ToInt32(raw, 36) != 0 || BitConverter.ToInt32(raw, 40) != 0)) of.Heard(); Array.Clear(raw, 0, raw.Length); }
                base.WndProc(ref m);
            }
        }
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); readonly object gate = new object(); Count count = new Count(); Ear ear; Thread thread; ApplicationContext loop; volatile bool on; int last;
        void Heard() { lock (gate) { count.Take(clock.Elapsed.TotalSeconds); int h = count.Hertz; if (h > 0) last = h; } }
        /// The last number measured, and whether the hand is moving now.
        internal int Read(out bool moving) { lock (gate) { moving = count.Moving(clock.Elapsed.TotalSeconds); return last; } }
        static IntPtr Mine() { uint n = 0, size = (uint)Marshal.SizeOf(typeof(Device)); GetRegisteredRawInputDevices(null, ref n, size); if (n == 0) return IntPtr.Zero; Device[] d = new Device[n]; uint got = GetRegisteredRawInputDevices(d, ref n, size); if (got == uint.MaxValue) return new IntPtr(-1); for (int i = 0; i < got; i++) if (d[i].Page == 1 && d[i].Usage == 2) return d[i].Target == IntPtr.Zero ? new IntPtr(-1) : d[i].Target; return IntPtr.Zero; }
        static bool Ask(IntPtr to) { Device d = new Device(); d.Page = 1; d.Usage = 2; d.Flags = to == IntPtr.Zero ? 1u : 0x100u; d.Target = to; return RegisterRawInputDevices(new Device[] { d }, 1, (uint)Marshal.SizeOf(typeof(Device))); }
        /// Told at every step of the page whether there is a reason to count.
        internal void Look(bool wanted) { if (wanted) Start(); else Stop(); }
        internal void Start()
        {
            if (on) return; on = true; lock (gate) { count = new Count(); last = 0; } thread = new Thread(delegate() { ear = new Ear(this); if (Mine() == IntPtr.Zero) Ask(ear.Handle); loop = new ApplicationContext(); if (on) Application.Run(loop); if (Mine() == ear.Handle) Ask(IntPtr.Zero); ear.DestroyHandle(); }); thread.IsBackground = true; thread.Priority = ThreadPriority.BelowNormal; thread.SetApartmentState(ApartmentState.STA); thread.Start();
        }
        internal void Stop() { if (!on) return; on = false; ApplicationContext l = loop; Thread t = thread; if (l != null) l.ExitThread(); loop = null; thread = null; }
        public void Dispose() { Stop(); }
    }
}
