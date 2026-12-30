using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Finding an old conversation by any words that were said in it, in any order, and what was left halfway.
    static class Digs
    {
        internal sealed class Said { public Line Line; public string Plain; }
        /// What already left the conversation file, read once and put in order, so that each letter typed does not read it all again.
        internal sealed class Shelf { public long Size; public readonly Dictionary<string, List<Said>> All = new Dictionary<string, List<Said>>(); }
        internal sealed class Hit { public Topic Topic; public Line Line; public List<Line> Old; /* Old: it is no longer in the list, and these are its lines, to bring it back */ }
        static void Put(Dictionary<string, List<Said>> to, Line l) { if (string.IsNullOrEmpty(l.Text)) return; string id = l.Topic ?? Topic.Day; List<Said> all; if (!to.TryGetValue(id, out all)) to[id] = all = new List<Said>(); all.Add(new Said { Line = l, Plain = Talk.Plain(l.Text) }); }
        internal static Shelf Read(string folder) { Shelf s = new Shelf(); s.Size = Past.Size(folder); foreach (Line l in Past.Load(folder)) Put(s.All, l); return s; }
        /// The words that tell something. "hotel em Gramado" is looked for as "hotel" and "gramado".
        internal static List<string> Words(string what) { List<string> all = Talk.Words(what ?? ""), some = all.FindAll(delegate(string w) { return !Talk.In(w, "a o as os e de do da dos das em no na nos nas um uma com por para pra que sobre the of in on and to a"); }); return some.Count > 0 ? some : all; }
        /// Where a word begins with it. What is still being typed already finds.
        internal static int At(string plain, string word) { for (int i = 0; (i = plain.IndexOf(word, i, StringComparison.Ordinal)) >= 0; i++) if (i == 0 || !char.IsLetterOrDigit(plain[i - 1])) return i; return -1; }
        static Line Look(List<string> want, string name, IEnumerable<Said> lines)
        {
            HashSet<string> had = new HashSet<string>(); string title = Talk.Plain(name ?? ""); foreach (string w in want) if (At(title, w) >= 0) had.Add(w); Line best = null, end = null; int top = 0; foreach (Said s in lines) { int n = 0; foreach (string w in want) if (At(s.Plain, w) >= 0) { n++; had.Add(w); } end = s.Line; if (n > 0 && n >= top) { top = n; best = s.Line; } }
            foreach (string w in want) if (!had.Contains(w)) return null; return best ?? end ?? new Line { Text = "" };
        }
        /// Every conversation that has all the words, in its name or in what was said, the latest first. The quick questions come last, as one.
        internal static List<Hit> Find(Diary d, Shelf old, string what)
        {
            List<Hit> hits = new List<Hit>(); List<string> want = Words(what); if (want.Count == 0) return hits; Dictionary<string, List<Said>> now = new Dictionary<string, List<Said>>(); foreach (Line l in d.Talk) Put(now, l); List<Said> none = new List<Said>(); Func<string, List<Said>> of = delegate(string id) { List<Said> all = new List<Said>(), x; if (old != null && old.All.TryGetValue(id, out x)) all.AddRange(x); if (now.TryGetValue(id, out x)) all.AddRange(x); return all; };
            foreach (Topic t in d.Topics) { Line l = Look(want, t.Name, of(t.Id)); if (l != null) hits.Add(new Hit { Topic = t, Line = l }); }
            if (old != null) foreach (KeyValuePair<string, List<Said>> x in old.All) { if (x.Key == Topic.Day || Topic.Get(d, x.Key) != null) continue; List<Said> all = of(x.Key); string name = Topic.Cut((all.Find(delegate(Said s) { return s.Line.Mine; }) ?? all[0]).Line.Text); Line l = Look(want, name, all); if (l != null) hits.Add(new Hit { Line = l, Topic = new Topic { Id = x.Key, Name = name, Count = all.Count, Time = all[all.Count - 1].Line.Time }, Old = all.ConvertAll<Line>(delegate(Said s) { return s.Line; }) }); }
            hits.Sort(delegate(Hit a, Hit b) { return string.CompareOrdinal(b.Topic.Time, a.Topic.Time); }); Line day = Look(want, null, of(Topic.Day)); if (day != null) hits.Add(new Hit { Line = day, Topic = new Topic { Id = Topic.Day, Name = Topic.Title(d, null), Time = day.Time } }); return hits;
        }
        /// The piece of the sentence where the words are.
        internal static string Piece(string text, string what)
        {
            string s = Spot.Short((text ?? "").Replace('\n', ' '), 4000), plain = Talk.Plain(s); int at = -1; foreach (string w in Words(what)) { int i = At(plain, w); if (i >= 0 && (at < 0 || i < at)) at = i; } if (at > 24 && at < s.Length) s = "…" + s.Substring(at - 16).TrimStart(); return Spot.Short(s, 120);
        }
        /// What stopped in the middle or waits for an answer, the latest first. After two months nobody goes back to it.
        internal static List<Topic> Halves(Diary d, DateTime now) { List<Topic> l = d.Topics.FindAll(delegate(Topic t) { return t.Deed != null && t.Deed.Half != null && (now - Store.Time(t.Deed.Time)).TotalDays <= 60; }); l.Sort(delegate(Topic a, Topic b) { return string.CompareOrdinal(b.Deed.Time, a.Deed.Time); }); return l; }
        /// Back to the list, with what it was about, so that talking of it again goes on in it.
        internal static void Revive(Diary d, Hit h) { if (h.Old == null || Topic.Get(d, h.Topic.Id) != null) return; Topic t = new Topic { Id = h.Topic.Id, Name = h.Topic.Name, Time = h.Topic.Time }; d.Topics.Add(t); foreach (Line l in h.Old) Topic.Said(d, t.Id, l.Text, Store.Time(l.Time), l.Mine); d.Dirty = true; }
    }
}
