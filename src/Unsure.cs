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
        static bool Old(Unsure u, DateTime now) { return Old(u.Time, now); } internal static bool Old(string time, DateTime now) { double h = (now - Store.Time(time)).TotalHours; return h >= Hours || h < -1; }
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

    /// A message that is waiting for the internet. Time: when it was asked for; Parts and From as in Unsure; Trying: it was on its way, so it may have arrived.
    public sealed class Waiting_
    {
        public string Who { get; set; } public string Id { get; set; } public string Text { get; set; } public string At { get; set; } public string Time { get; set; } public List<int> Parts { get; set; } public int From { get; set; } public List<string> Files { get; set; } public string[][] Choices { get; set; } public bool Quiet { get; set; } public bool Notice { get; set; } public bool Dated { get; set; } public bool Trying { get; set; }
    }
    public sealed class Waitings { public List<Waiting_> All { get; set; } public Waitings() { All = new List<Waiting_>(); } }

    /// The line of what did not go yet, on the disk for a day, so that closing the program does not lose it. Only what failed once, or was behind it, gets here: with internet, nothing is written.
    static class Lineup
    {
        internal const string Name = "fila.dat"; internal const int Most = 50; static readonly Vault<Waitings> box = new Vault<Waitings>(Name, "BoxBox.Fila"); static readonly HashSet<string> held = new HashSet<string>(); /* the ones somebody in this program is taking care of now */ static DateTime swept; static readonly object gate = new object();
        internal static void Look(string folder) { lock (gate) { held.Clear(); swept = DateTime.MinValue; } box.Look(folder); }
        /// Adds them at the end, or changes the ones that are there without losing the place. False: the disk did not take it.
        internal static bool Keep(List<Waiting_> l, DateTime now)
        {
            l = l.FindAll(delegate(Waiting_ w) { return w.Text == null || w.Text.Length <= Doubts.Longest; }); if (l.Count == 0) return false; lock (gate) foreach (Waiting_ w in l) held.Add(w.Id);
            return box.Edit(delegate(Waitings x) { x.All.RemoveAll(delegate(Waiting_ y) { return Doubts.Old(y.Time, now); }); foreach (Waiting_ w in l) { int i = x.All.FindIndex(delegate(Waiting_ y) { return y.Id == w.Id; }); if (i < 0) x.All.Add(w); else x.All[i] = w; } if (x.All.Count > Most) x.All.RemoveRange(0, x.All.Count - Most); });
        }
        /// It went, or it is somebody else's matter now. When the disk refuses, it stays held, and out of what this program would send again.
        internal static void Drop(string id) { Predicate<Waiting_> one = delegate(Waiting_ y) { return y.Id == id; }; if (box.Now.All.Exists(one) && !box.Edit(delegate(Waitings x) { x.All.RemoveAll(one); })) return; lock (gate) held.Remove(id); }
        internal static void Free(string id) { lock (gate) held.Remove(id); }
        /// The ones of this account that nobody is taking care of, in their order. From here on they are of who asked.
        internal static List<Waiting_> Take(string who, DateTime now) { List<Waiting_> all = box.Now.All; if (all.Count == 0) return all; lock (gate) return all.FindAll(delegate(Waiting_ w) { return w.Who == who && !Doubts.Old(w.Time, now) && held.Add(w.Id); }); }
        internal static void Sweep(ICollection<string> who, DateTime now, bool must) { lock (gate) { if (!must && Math.Abs((now - swept).TotalMinutes) < 30) return; swept = now; } Predicate<Waiting_> gone = delegate(Waiting_ y) { return Doubts.Old(y.Time, now) || !who.Contains(y.Who); }; if (box.Now.All.Exists(gone)) box.Edit(delegate(Waitings x) { x.All.RemoveAll(gone); }); }
    }
}
