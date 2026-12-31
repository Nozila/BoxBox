using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BoxBox
{
    /// One thing that happened, even when more than one camera saw it. Of is in the order of the hours; Head is the picture that tells it best.
    sealed class Affair_
    {
        public readonly List<Incident> Of = new List<Incident>(); public DateTime From, To; public Incident Head; public string Id { get { return Head.Id; } }
        /// 2 what the person asked for, 1 movement nobody could tell more of, 0 looked at and not what was asked.
        public int Rank { get { return Weave.Rank(Head); } }
        public bool Seen { get { return Of.TrueForAll(delegate(Incident x) { return x.Ack != null; }); } }
        /// The cameras by which it passed, in order.
        public List<string> Way { get { List<string> l = new List<string>(); foreach (Incident x in Of) if (l.Count == 0 || l[l.Count - 1] != x.Cam) l.Add(x.Cam); return l; } }
    }

    /// What the cameras saw, put together: from pictures of each camera to things that happened in the house. Only sums over what is kept; it looks at no picture.
    static class Weave
    {
        internal const int Gap = 90; // seconds between one and the next that still are the same thing: the time of going from one side of a house to the other
        internal static int Rank(Incident x) { return x.Match == "yes" ? 2 : x.Match == "no" ? 0 : 1; }
        /// The newest first. What the AI discarded never joins what matters.
        internal static List<Affair_> Join(List<Incident> all)
        {
            List<Incident> l = new List<Incident>(all); l.Sort(delegate(Incident a, Incident b) { int c = string.CompareOrdinal(a.At, b.At); return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id); }); List<Affair_> r = new List<Affair_>(); foreach (Incident x in l)
            {
                DateTime at = Store.Time(x.At), end = Store.Time(x.Until); if (end < at) end = at; Affair_ now = null; for (int i = r.Count - 1; i >= 0 && i >= r.Count - 4; i--) if ((Rank(x) == 0) == (r[i].Rank == 0) && (at - r[i].To).TotalSeconds <= Gap) { now = r[i]; break; } if (now == null) r.Add(now = new Affair_ { From = at, To = end, Head = x }); now.Of.Add(x); if (end > now.To) now.To = end; if (Rank(x) > Rank(now.Head) || Rank(x) == Rank(now.Head) && now.Head.Say == null && x.Say != null) now.Head = x;
            } r.Reverse(); return r;
        }
        /// What still waits for somebody, the asked first and then the newest.
        internal static List<Affair_> Queue(List<Affair_> all) { List<Affair_> l = all.FindAll(delegate(Affair_ a) { return a.Rank > 0 && !a.Seen; }), r = l.FindAll(delegate(Affair_ a) { return a.Rank == 2; }); r.AddRange(l.FindAll(delegate(Affair_ a) { return a.Rank == 1; })); return r; }
        /// What that camera kept of that moment. null when nothing moved in front of it.
        internal static Incident At(List<Incident> all, string cam, DateTime when) { return all.Find(delegate(Incident x) { if (x.Cam != cam) return false; DateTime a = Store.Time(x.Film ?? x.At), b = Store.Time(x.Until); return when >= a.AddSeconds(-3) && when <= (b < a ? a : b).AddSeconds(3); }); }
        /// How many of the last days the person said were for nothing, out of how many the person answered.
        internal static int False(List<Incident> all, string cam, DateTime now, out int judged) { int no = 0; judged = 0; foreach (Incident x in all) if (x.Cam == cam && x.Ack != null && Store.Time(x.At) > now.AddDays(-7)) { judged++; if (x.Ack == "no") no++; } return no; }
        /// A camera that warns for nothing teaches people to ignore it: from three false ones on, when they are half or more.
        internal static bool Loud(int no, int judged) { return no >= 3 && no * 2 >= judged; }

        // ---- searching by what the AI wrote. Where it wrote nothing, there is only the camera and the hour
        static readonly string[][] kinds = { new string[] { "people", "pessoa", "gente", "homem", "mulher", "alguem", "menino", "menina", "crianca", "entregador", "person", "people", "man", "woman", "someone", "child", "boy", "girl" }, new string[] { "car", "carro", "veiculo", "moto", "caminhao", "van", "onibus", "bicicleta", "vehicle", "truck", "motorcycle", "bus", "bike", "bicycle" }, new string[] { "animal", "cachorro", "cao", "gato", "passaro", "bicho", "dog", "cat", "bird" } };
        internal static string Bare(string s) { StringBuilder b = new StringBuilder(); foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' '); return b.ToString(); }
        static List<string> Words(string s) { List<string> l = new List<string>(); foreach (string w in Bare(s).Split(' ')) if (w != "") l.Add(w); return l; }
        static bool Same(string a, string b) { return a == b || a == b + "s" || b == a + "s"; }
        static string[] Kind(string w) { return Array.Find(kinds, delegate(string[] k) { return Array.Exists(k, delegate(string x) { return Same(w, x); }); }); }
        /// people, car or animal, by the words of the description. It is what the AI said, and not a measure.
        internal static bool Is(Incident x, string kind) { return Words(x.Say).Exists(delegate(string w) { string[] k = Kind(w); return k != null && k[0] == kind; }); }
        static readonly HashSet<string> small = new HashSet<string> { "a", "o", "as", "os", "um", "uma", "de", "da", "do", "com", "no", "na", "em", "e", "que", "the", "an", "of", "with", "in", "at", "on", "and" };
        internal static List<Incident> Find(List<Incident> all, string words)
        {
            List<string> want = Words(words).FindAll(delegate(string w) { return !small.Contains(w); }); return want.Count == 0 ? new List<Incident>() : all.FindAll(delegate(Incident x) { List<string> has = Words(x.Say + " " + x.Name); return want.TrueForAll(delegate(string w) { string[] k = Kind(w); return has.Exists(delegate(string h) { return Same(h, w) || w.Length > 3 && h.StartsWith(w) || k != null && (w == k[0] || w == "gente" || w == "bicho" || w == "veiculo" || w == "pessoa" || w == "person" || w == "vehicle") && Kind(h) == k; }); }); });
        }
    }
}
