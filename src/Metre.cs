using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BoxBox
{
    /// Keeps an animation on a grid of equal steps. The colour of each step is the one of its place on the grid, not of the moment the thread
    /// really woke, and a step that was lost is skipped instead of pushing all the others. Nothing here spins: the thread sleeps in between.
    internal sealed class Metre : IDisposable
    {
        sealed class Bell : WaitHandle { public Bell(IntPtr h) { SafeWaitHandle = new SafeWaitHandle(h, true); } }
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr CreateWaitableTimerEx(IntPtr a, string name, uint flags, uint access); [DllImport("kernel32")] static extern bool SetWaitableTimer(SafeWaitHandle h, ref long due, int every, IntPtr a, IntPtr b, bool wake);
        readonly Bell bell; readonly WaitHandle[] both; readonly AutoResetEvent wake;
        /// The timer of high resolution of Windows 10 1803 on. It leaves the clock of the whole computer as it is; without it, the ordinary wait is used.
        public Metre(AutoResetEvent wake) { this.wake = wake; IntPtr h = CreateWaitableTimerEx(IntPtr.Zero, null, 2, 0x1F0003); if (h != IntPtr.Zero) { bell = new Bell(h); both = new WaitHandle[] { wake, bell }; } }
        /// The next place of the grid after now. A late thread falls on the same grid it left.
        internal static double Next(double due, double now, double step) { due += step; if (due <= now) due += (Math.Floor((now - due) / step) + 1) * step; return due; }
        /// True when somebody called before the time.
        public bool Wait(double seconds)
        {
            if (seconds <= 0) return wake.WaitOne(0); if (bell == null) return wake.WaitOne((int)Math.Ceiling(seconds * 1000)); long due = -(long)(seconds * 10000000); if (due == 0) return wake.WaitOne(0); if (!SetWaitableTimer(bell.SafeWaitHandle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) return wake.WaitOne((int)Math.Ceiling(seconds * 1000)); return WaitHandle.WaitAny(both) == 0;
        }
        public void Dispose() { if (bell != null) bell.Close(); }
    }
}
