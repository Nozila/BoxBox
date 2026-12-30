using System;
using System.Threading;

namespace BoxBox
{
    /// NVIDIA's library belongs to the driver that was there when the program opened. Changing the driver under it makes any question to the old library fall, and take the program along.
    /// So the version is looked at before asking, and what still falls in the middle of the change stops there. After that the library is left alone until the program opens again, which it does by itself at a quiet time.
    static class CardLib
    {
        static string first; static int looked; static volatile bool gone; static DateTime since; static string last;
        internal static Func<string> Ask = delegate { DateTime at; return Changes.Driver(out at); };
        internal const int Old = -6; // the answer of what would have asked the old library
        /// The old library is no longer to be asked anything by this program.
        internal static bool Gone { get { return gone; } }
        internal static void Fell() { if (!gone) since = DateTime.UtcNow; gone = true; }
        /// Whether the library may be asked. The version comes from the registry, at most every two seconds.
        internal static bool Same()
        {
            if (gone) return false; int now = Environment.TickCount; if (first != null && unchecked(now - Volatile.Read(ref looked)) < 2000) return true; looked = now; string v; try { v = Ask(); } catch (Exception) { return true; } return Seen(v);
        }
        internal static bool Seen(string v) { if (first == null) { first = v ?? ""; return true; } if (first == "" || v == first) return true; /* gone from the registry in the middle of the change counts too */ Fell(); return false; }
        /// The new driver is in place and has not moved for a minute: time to open again, if nobody is in the middle of something.
        internal static bool Ready(string v, DateTime utc) { if (!gone || string.IsNullOrEmpty(v)) { last = null; return false; } if (v != last) { last = v; since = utc; return false; } return (utc - since).TotalSeconds >= 60; }
        /// Nobody in the middle of something: no game, no window, nothing being done, no question on the screen, and the hands off the computer for a minute.
        internal static bool Free(bool game, bool window, bool works, bool asks, double idle) { return !game && !window && !works && !asks && idle >= 60; }
        internal static void Forget() { first = last = null; looked = 0; gone = false; }
    }
}
