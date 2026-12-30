using System;
using System.Threading;

namespace BoxBox
{
    /// The library of each maker belongs to the driver that was there when the program opened. Changing the driver under it makes any question to the old library fall, and take the program along.
    /// So the version is looked at before asking, and what still falls in the middle of the change stops there. After that the library is left alone until the program opens again, which it does by itself at a quiet time.
    sealed class DriverWatch
    {
        string first, last; int looked; volatile bool gone; DateTime since; internal Func<string> Ask;
        internal DriverWatch(Func<string> version) { Ask = version; }
        /// The old library is no longer to be asked anything by this program.
        internal bool Gone { get { return gone; } }
        internal void Fell() { if (!gone) since = DateTime.UtcNow; gone = true; }
        /// Whether the library may be asked. The version comes from the registry, at most every two seconds.
        internal bool Same()
        {
            if (gone) return false; int now = Environment.TickCount; if (first != null && unchecked(now - Volatile.Read(ref looked)) < 2000) return true; looked = now; string v; try { v = Ask(); } catch (Exception) { return true; } return Seen(v);
        }
        internal bool Seen(string v) { if (first == null) { first = v ?? ""; return true; } if (first == "" || v == first) return true; /* gone from the registry in the middle of the change counts too */ Fell(); return false; }
        /// The new driver is in place and has not moved for a minute: time to open again, if nobody is in the middle of something.
        internal bool Ready(string v, DateTime utc) { if (!gone || string.IsNullOrEmpty(v)) { last = null; return false; } if (v != last) { last = v; since = utc; return false; } return (utc - since).TotalSeconds >= 60; }
        internal void Forget() { first = last = null; looked = 0; gone = false; }
    }

    /// The one of NVIDIA, and what is asked about all of them.
    static class CardLib
    {
        static readonly DriverWatch mine = new DriverWatch(delegate { DateTime at; return Changes.Driver(out at); }); internal static Func<string> Ask { get { return mine.Ask; } set { mine.Ask = value; } }
        internal const int Old = -6; // the answer of what would have asked the old library
        internal static bool Gone { get { return mine.Gone; } } internal static void Fell() { mine.Fell(); } internal static bool Same() { return mine.Same(); } internal static bool Seen(string v) { return mine.Seen(v); } internal static bool Ready(string v, DateTime utc) { return mine.Ready(v, utc); } internal static void Forget() { mine.Forget(); }
        /// Nobody in the middle of something: no game, no window, nothing being done, no question on the screen, and the hands off the computer for a minute.
        internal static bool Free(bool game, bool window, bool works, bool asks, double idle) { return !game && !window && !works && !asks && idle >= 60; }
        /// Some driver was changed, and every one that was is in place again.
        internal static bool Settled(DateTime utc) { bool any = false, ready = true; foreach (DriverWatch w in new DriverWatch[] { mine, Cards.Amd, Cards.Intel }) { if (!w.Gone) continue; any = true; string v; try { v = w.Ask(); } catch (Exception) { v = null; } ready &= w.Ready(v, utc); } return any && ready; }
        internal static bool Any { get { return Gone || Cards.Amd.Gone || Cards.Intel.Gone; } }
    }
}
