using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace BoxBox
{
    /// A message that may not have reached the person: only what it takes to send it again if they ask. Who: a print of the account it goes to; Parts: the pieces in doubt; From: the first piece that was never tried.
    public sealed class Unsure
    {
        public string Who { get; set; } public string Id { get; set; } public string Text { get; set; } public string At { get; set; } public string Time { get; set; } public List<int> Parts { get; set; } public int From { get; set; } public List<string> Files { get; set; }
    }
    public sealed class Unsures { public List<Unsure> All { get; set; } public Unsures() { All = new List<Unsure>(); } }

    /// They outlive the program for a day, ciphered with the key of this user of Windows, like the connections. Nothing here sends anything: it only answers when the person asks.
    static class Doubts
    {
        internal const string Name = "duvidas.dat"; internal const int Most = 20, Longest = 60000; internal const double Hours = 24; static readonly Vault<Unsures> box = new Vault<Unsures>(Name, "BoxBox.Duvidas"); static readonly List<Unsure> here = new List<Unsure>(); static DateTime swept; static readonly object gate = new object();
        internal static void Look(string folder) { lock (gate) { here.Clear(); swept = DateTime.MinValue; box.Look(folder); } }
        /// A date from the future is a clock that was wrong, and does not count as fresh for ever.
        static bool Old(Unsure u, DateTime now) { double h = (now - Store.Time(u.Time)).TotalHours; return h >= Hours || h < -1; }
        /// What the disk does not take is remembered while the program is open.
        internal static void Keep(Unsure u, DateTime now)
        {
            if (u.Text != null && u.Text.Length > Longest) return; bool ok = box.Edit(delegate(Unsures x) { x.All.RemoveAll(delegate(Unsure y) { return Old(y, now) || y.Id == u.Id; }); x.All.Add(u); if (x.All.Count > Most) x.All.RemoveRange(0, x.All.Count - Most); }); if (!ok) lock (gate) { here.RemoveAll(delegate(Unsure y) { return y.Id == u.Id; }); here.Add(u); if (here.Count > Most) here.RemoveAt(0); }
        }
        /// Out of the list before they are sent: falling in between loses one, and never sends it twice.
        internal static List<Unsure> Take(string who, DateTime now)
        {
            List<Unsure> got = new List<Unsure>(); Predicate<Unsure> mine = delegate(Unsure y) { return y.Who == who; }; if (box.Now.All.Exists(mine)) { List<Unsure> l = null; if (box.Edit(delegate(Unsures x) { l = x.All.FindAll(mine); x.All.RemoveAll(mine); }) && l != null) got.AddRange(l); } lock (gate) { got.AddRange(here.FindAll(mine)); here.RemoveAll(mine); } got.RemoveAll(delegate(Unsure y) { return Old(y, now); }); return got;
        }
        /// What passed its day, or belongs to an account that is not connected any more, is erased. Looked at each half hour, and costs nothing when there is none.
        internal static void Sweep(ICollection<string> who, DateTime now, bool must)
        {
            lock (gate) { if (!must && Math.Abs((now - swept).TotalMinutes) < 30) return; swept = now; } Predicate<Unsure> gone = delegate(Unsure y) { return Old(y, now) || !who.Contains(y.Who); }; lock (gate) here.RemoveAll(gone); if (box.Now.All.Exists(gone)) box.Edit(delegate(Unsures x) { x.All.RemoveAll(gone); });
        }
    }
}
