using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the person erased from the memory, or put right in it. The AI may hear the same thing again in an old conversation, and it does not come back by itself: only when the person asks for it to be kept.
    /// The words are not written down, only a number for each one: enough to recognize the same thing, and nobody reads there what was erased.
    static class Refusal
    {
        const int Most = 200; const string No = "-", Loose = "^(?:que|com|uma|para|pra|por|dos|das|nos|nas|meu|minha|meus|minhas|seu|sua|ele|ela|mais|tem|ter|sou|ser|sao|foi|esta|estou|the|and|has|is|are|am|gost\\w*|pref\\w*|ador\\w*|cost\\w*|usuari\\w*|pesso\\w*|like\\w*|love\\w*|user)$";
        /// The words that say what it is about, without their endings, and "-" when it denies.
        internal static HashSet<string> Words(string text, List<string> names)
        {
            HashSet<string> some = new HashSet<string>(), all = new HashSet<string>(); bool no = false; foreach (Match m in Regex.Matches(Talk.Plain(text ?? ""), @"\d+|\p{L}+"))
            {
                string w = m.Value; if (Regex.IsMatch(w, @"^(?:nao|nunca|jamais|sem|odei\w*|detest\w*|never|not|hate\w*)$")) { no = true; continue; } if (char.IsDigit(w[0])) { w = w.TrimStart('0'); some.Add(w == "" ? "0" : w); continue; }
                string s = Recall.Stem(w); if (s.Length > 5) s = s.Substring(0, 5); all.Add(s); if (w.Length > 2 && !Regex.IsMatch(w, Loose) && (names == null || !names.Exists(delegate(string x) { return Talk.Plain(x) == w; }))) some.Add(s);
            }
            if (some.Count == 0) some = all; if (no) some.Add(No); return some;
        }
        static string Mark(string w) { if (w == No) return No; uint h = 2166136261; foreach (char c in w) h = unchecked((h ^ c) * 16777619); return h.ToString("x8"); }
        static HashSet<string> Marks(Diary d, string text) { HashSet<string> o = new HashSet<string>(); foreach (string w in Words(text, d.Setup.Names())) o.Add(Mark(w)); return o; }
        static bool Same(HashSet<string> a, HashSet<string> b) { if (a.Contains(No) != b.Contains(No)) return false; int both = 0; foreach (string x in a) if (x != No && b.Contains(x)) both++; int all = a.Count + b.Count - (a.Contains(No) ? 2 : 0) - both; return all > 0 && both * 10 >= all * 6; }
        /// The same thing, whatever the numbers in it and whether it is denied.
        internal static bool Topic(Diary d, string a, string b) { HashSet<string> x = Words(a, d.Setup.Names()), y = Words(b, d.Setup.Names()); Predicate<string> loose = delegate(string w) { return w == No || char.IsDigit(w[0]); }; x.RemoveWhere(loose); y.RemoveWhere(loose); return x.Count > 0 && Same(x, y); }
        static int Find(Diary d, HashSet<string> s) { return d.Refused.FindIndex(delegate(string x) { return Same(new HashSet<string>(x.Split(' ')), s); }); }
        internal static bool Has(Diary d, string text) { return Find(d, Marks(d, text)) >= 0; }
        internal static void Note(Diary d, string text) { HashSet<string> s = Marks(d, text); if (s.Count == 0 || Find(d, s) >= 0) return; d.Refused.Add(string.Join(" ", new List<string>(s).ToArray())); if (d.Refused.Count > Most) d.Refused.RemoveAt(0); d.Dirty = true; }
        /// The person wants it after all.
        internal static void Lift(Diary d, string text) { HashSet<string> s = Marks(d, text); for (int i; (i = Find(d, s)) >= 0; ) { d.Refused.RemoveAt(i); d.Dirty = true; } }
    }
}
