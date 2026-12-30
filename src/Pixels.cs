using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// Two screens can have different scales, 150% on the notebook and 100% on the monitor. Windows then gives this program invented positions on the second one, so that it believes in a single scale, while the description of the buttons
    /// speaks of the real ones: the click lands beside the thing. Between Real() and its end this thread, and no other, sees and says real pixels.
    internal sealed class Pixels : IDisposable
    {
        [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr how); [DllImport("user32")] static extern IntPtr GetThreadDpiAwarenessContext(); [DllImport("user32")] static extern int GetAwarenessFromDpiAwarenessContext(IntPtr how); [DllImport("user32")] static extern uint GetDpiForSystem(); [DllImport("shcore")] static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);
        [StructLayout(LayoutKind.Sequential)] struct At { public int X, Y; } [DllImport("user32")] static extern IntPtr MonitorFromPoint(At p, uint how);
        IntPtr was; Pixels(IntPtr was) { this.was = was; }
        /// Ends on the same thread that began it. On a Windows from before 2016, which has no such thing, it changes nothing.
        internal static Pixels Real()
        {
            try { IntPtr old = SetThreadDpiAwarenessContext((IntPtr)(-4)); if (old == IntPtr.Zero) old = SetThreadDpiAwarenessContext((IntPtr)(-3)); return new Pixels(old); } catch (EntryPointNotFoundException) { return new Pixels(IntPtr.Zero); }
        }
        public void Dispose() { if (was == IntPtr.Zero) return; IntPtr back = was; was = IntPtr.Zero; SetThreadDpiAwarenessContext(back); }
        /// Does this thread see real pixels now? null when this Windows cannot tell.
        internal static bool? Seen { get { try { return GetAwarenessFromDpiAwarenessContext(GetThreadDpiAwarenessContext()) == 2; } catch (EntryPointNotFoundException) { return null; } } }
        /// How much larger things are on the screen that has this point, compared with the one scale this program believes in. Windows stretches our own windows by this much there.
        internal static double Ratio(int x, int y) { try { using (Real()) { At p = new At(); p.X = x; p.Y = y; uint a, b, all = GetDpiForSystem(); return GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out a, out b) != 0 ? 1 : Of(a, all); } } catch (EntryPointNotFoundException) { return 1; } catch (DllNotFoundException) { return 1; } }
        /// The scale of the monitor that has this real point: 1 is 100%, 1.5 is 150%. On a Windows that cannot tell, the one scale of everything.
        internal static double Scale(int x, int y) { try { using (Real()) { At p = new At(); p.X = x; p.Y = y; uint a, b; if (GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out a, out b) == 0) return Of(a, 96); } } catch (EntryPointNotFoundException) { } catch (DllNotFoundException) { } using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96.0; }
        internal static double Of(uint screen, uint all) { return screen == 0 || all == 0 ? 1 : Math.Max(.25, Math.Min(5, screen / (double)all)); }
        /// The screen that has a point given in real pixels.
        internal static Rectangle Screen(int x, int y, bool free) { using (Real()) { System.Windows.Forms.Screen s = System.Windows.Forms.Screen.FromPoint(new Point(x, y)); return free ? s.WorkingArea : s.Bounds; } }
    }
}
