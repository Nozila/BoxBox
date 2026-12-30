using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// A door of the router that was opened with an hour to close.
    public sealed class Latch { public int Port { get; set; } public string Kind { get; set; } public string To { get; set; } public string Until { get; set; } public string Said { get; set; } /* what the router calls it, when it did not keep the name */ }

    /// The router closes by itself what was opened with an hour, even with this computer off. This is the second lock: it writes down each one before it opens, and looks after the hour if it is really shut, also when the program was off at that moment.
    static class Doorman
    {
        internal const string File_ = "portas.json"; static readonly object gate = new object(); static Timer timer; static int busy; static string At { get { return Lan.Folder == null ? null : Path.Combine(Lan.Folder, File_); } }
        internal static List<Latch> All { get { string f = At; for (int i = 0; f != null && i < 4; i++) try { if (!Store.There(f)) break; /* in the middle of a swap it is away for an instant, and that is not an empty list */ List<Latch> l = Ai.Js().Deserialize<List<Latch>>(File.ReadAllText(f)) ?? new List<Latch>(); l.RemoveAll(delegate(Latch x) { return x == null || x.Port < 1 || x.Port > 65535 || x.Kind != "TCP" && x.Kind != "UDP" || !Yard.Home(x.To); }); return l; } catch (IOException) { Thread.Sleep(30); } catch (UnauthorizedAccessException) { Thread.Sleep(30); } catch (ArgumentException) { break; } catch (InvalidOperationException) { break; } return new List<Latch>(); } }
        static bool Edit(Action<List<Latch>> change) { if (At == null) return false; using (Mutex m = new Mutex(false, "BoxBox.Portas")) { bool mine = false; try { try { mine = m.WaitOne(3000); } catch (AbandonedMutexException) { mine = true; } if (!mine || Unread.Why(At) != null) return false; lock (gate) { List<Latch> l = All; change(l); return Store.Write(At, Ai.Js().Serialize(l)); } } finally { if (mine) m.ReleaseMutex(); } } }
        internal static bool Note(int port, string kind, string to, DateTime until) { return Edit(delegate(List<Latch> l) { l.RemoveAll(delegate(Latch x) { return x.Port == port && x.Kind == kind; }); l.Add(new Latch { Port = port, Kind = kind, To = to, Until = Store.Stamp(until) }); }); }
        internal static bool Ours(string why) { return string.IsNullOrEmpty(why) || why == "Box Box"; }
        internal static void Called(int port, string kind, string said) { Edit(delegate(List<Latch> l) { Latch x = l.Find(delegate(Latch y) { return y.Port == port && y.Kind == kind; }); if (x != null) x.Said = said; }); }
        /// Open to where this program opened it, after the hour, whatever the router calls it now.
        internal static bool Overdue(Gap g, DateTime now) { return g.On && All.Exists(delegate(Latch x) { return x.Port == g.Outside && x.Kind == g.Kind && x.To == g.To && Store.Time(x.Until).AddSeconds(90) <= now; }); }
        /// The ones that carry a name nobody here gave: until when they are left alone. It may be another program in the same door, so it is not closed, and it is not forgotten either.
        static readonly Dictionary<string, DateTime> doubt = new Dictionary<string, DateTime>();
        internal static void Forget(int port, string kind) { if (All.Exists(delegate(Latch x) { return x.Port == port && x.Kind == kind; })) Edit(delegate(List<Latch> l) { l.RemoveAll(delegate(Latch x) { return x.Port == port && x.Kind == kind; }); }); }
        /// Is this still the network of the router the person showed? In another house nothing is asked of anybody. Replaced by the tests.
        internal static Func<bool> Home_ = delegate { Subnet n = Subnet.Now(); string known = Lan.Now.Gate; if (n == null || n.Category == 0 || known == null) return false; byte[] m = new Air(n.Mine).Mac(n.Gate); return (m == null ? n.Gate.ToString() : Lan.Mac_(m)) == known; };
        /// Closes what should already be closed, and only what this program opened. Gives back how many. The router gets a minute and a half to do it first.
        internal static int Round(DateTime now)
        {
            List<Latch> late = All.FindAll(delegate(Latch x) { DateTime t; lock (doubt) if (doubt.TryGetValue(x.Port + x.Kind, out t) && now < t && t < now.AddHours(2)) return false; return Store.Time(x.Until).AddSeconds(90) <= now; }); if (late.Count == 0 || !Home_()) return 0; Thing r = Lan.Now.All.Find(delegate(Thing t) { return t.Kind == "router" && Portal.Can(t); }); if (r == null) return 0; int shut = 0; try
            {
                Portal p = Portal.Of(r); p.Read(); foreach (Latch x in late) { Gap g = p.Gaps.Find(delegate(Gap y) { return y.Outside == x.Port && y.Kind == x.Kind && y.To == x.To; }); if (g == null) { if (p.Whole) Forget(x.Port, x.Kind); } else if (Ours(g.Why) || x.Said != null && x.Said == g.Why) { p.Close(g); shut++; } else if (x.Said != null) Forget(x.Port, x.Kind); /* the name it had is gone: that one closed, and this is of somebody else */ else lock (doubt) doubt[x.Port + x.Kind] = now.AddHours(1); }
            }
            catch (PortalTrouble) { } catch (UriFormatException) { } /* it stays written, and is tried again */ return shut;
        }
        internal static void Start() { if (timer == null) timer = new Timer(delegate { if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return; try { Round(DateTime.Now); } catch (Exception) { } finally { busy = 0; } }, null, 20000, 60000); }
    }
}
