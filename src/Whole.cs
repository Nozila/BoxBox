using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The parts of a request, each with what shows that somebody dealt with it. Whether it came out right is for who judges; this only says that nobody touched it.
    internal static class Shares_
    {
        static readonly Regex Cut = new Regex(@"\s*(?:[,;]|\.\s)\s*(?:(?:e|and)\s+)?(?:(?:depois|entao|then|tambem|also|ai)\s+)?(?:me\s+|ja\s+)?(?=(?:" + Method.Verbs + @")\b)|\s+(?:e|and|depois|then)\s+(?:(?:depois|entao|then|tambem|also|ai)\s+)?(?:me\s+|ja\s+)?(?=(?:" + Method.Verbs + @")\b)"), First = new Regex("^(?:" + Method.Verbs + ")$");
        internal static List<string> Split(string request) { List<string> l = new List<string>(); foreach (string p in Cut.Split(Talk.Plain(request ?? "").Trim().TrimEnd('.', '!'))) if (p.Trim() != "") l.Add(p.Trim()); return l; }
        static string Root(string verb) { Match m = Regex.Match(verb, "^([a-z]{3,}?)(?:ar|er|ir|ue|a|e|i)$"); return m.Success ? m.Groups[1].Value : verb; }
        /// A key that does by itself what a verb says.
        static readonly string[][] Keys = { new string[] { "salv|grav|save", "ctrl+s" }, new string[] { "copi", "ctrl+c" }, new string[] { "col", "ctrl+v" }, new string[] { "imprim|print", "ctrl+p" }, new string[] { "pesquis|procur|busc|busqu|envi|mand|send|confirm", "enter" }, new string[] { "fech|close", "alt+f4|ctrl+w" }, new string[] { "apag|exclu|remov|delete|remove", "delete|del" } };
        static bool Touched(string part, string evidence, List<Step> done)
        {
            List<string> has = Talk.Words(Talk.Plain(evidence)), words = Talk.Words(part); foreach (string w in Method.About(part)) { if (Method.Same(w, has)) return true; foreach (string o in Sight.Alias(w)) if (Talk.Plain(evidence).Contains(o)) return true; } string verb = words.Find(delegate(string w) { return First.IsMatch(w); }); if (verb == null) return true; string root = Root(verb); if (root.Length < 3) return true;
            foreach (string end in new string[] { "ar", "er", "ir" }) foreach (string o in Sight.Alias(root + end)) if (Regex.IsMatch(Talk.Plain(evidence), @"\b" + Regex.Escape(o) + @"\b")) return true; if (has.Exists(delegate(string x) { return x.StartsWith(root, StringComparison.Ordinal); })) return true; foreach (string[] k in Keys) if (Regex.IsMatch(root, "^(?:" + k[0] + ")")) foreach (string key in k[1].Split('|')) if (done.Exists(delegate(Step s) { return s.Verb == "tecla" && Strokes.Each(s.Target).Contains(key); })) return true; return false;
        }
        static readonly Regex Already = new Regex(@"\bja (?:esta|estao|estava|estavam|ta|tava|era|eram|tinha|tinham|havia|existia|existe|foi|vem|vinha)\b|\bnao (?:ha|havia|tinha|existe|existia)\b|\b(?:already|there (?:was|is) no)\b");
        /// "O modo noturno já estava ligado": nothing was done about it because there was nothing to do. It counts when it says this of the part that is left, or of nothing that belongs to another part. Whether it is true is seen by who judges the end, on the screen.
        internal static bool Was(string request, string left, string said)
        {
            List<string> mine = Method.About(left); foreach (string clause in Regex.Split(Talk.Plain(said ?? ""), @"[.;,:]|\b(?:e|mas|and|but)\b")) { if (!Already.IsMatch(clause)) continue; List<string> has = Talk.Words(clause); if (mine.Exists(delegate(string w) { return Method.Same(w, has); }) || !Split(request).Exists(delegate(string p) { return p != left && Method.About(p).Exists(delegate(string w) { return Method.Same(w, has); }); })) return true; } return false;
        }
        /// The part that nothing speaks of: no step, nothing they caused and nothing on the screen, when every step that was done belongs to another part. null when there is none, or when it cannot be told.
        internal static string Left(string request, List<Step> done, List<string> told, Sight now)
        {
            if (!Method.On("partes") || now == null || now.Shut != null || done.Count == 0 || Runner.Asks(request) || Wits.Then(request) != null || Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:nao|sem|not|don.?t|without|se|if|ou|or)\b")) return null; List<string> parts = Split(request); if (parts.Count < 2) return null;
            StringBuilder b = new StringBuilder(now.All); foreach (Spot x in now.Spots) b.Append('\n').Append(x.Name).Append(' ').Append(x.Secret ? "" : x.Value); foreach (Sight s in now.Sides) b.Append('\n').Append(s.Title); foreach (string t in told) if (!t.StartsWith("quis ", StringComparison.Ordinal) && !Regex.IsMatch(t, " -> (?:falhou|não fiz|não repeti)")) b.Append('\n').Append(t); string all = b.ToString(), left = null; foreach (string p in parts) if (!Touched(p, all, done)) { if (left != null) return null; left = p; } if (left == null) return null;
            foreach (Step s in done) { if (!Regex.IsMatch(s.Verb, "^(?:clicar|duplo|direito|ponto|tecla|arrastar|escrever|somar|ate|desenhar|tracar)$")) continue; string own = (s.Target ?? "") + " " + (s.Text ?? ""); if (!parts.Exists(delegate(string p) { return p != left && Touched(p, own, new List<Step> { s }); })) return null; /* this one may be how it was done */ } Method.Did("partes"); return left;
        }
    }

    public sealed partial class Runner
    {
        /// It says "done" and a part of the request was never touched. Said once for each part.
        string Part_(string raw, Sight seen) { if (done.Count == 0 || !Regex.IsMatch(raw ?? "", @"^\W*pronto\b", RegexOptions.IgnoreCase)) return null; string left = Shares_.Left(request, done, told, seen); return left == null || Shares_.Was(request, left, raw) || !peeked.Add("parte " + left) ? null : left; }
    }
}
