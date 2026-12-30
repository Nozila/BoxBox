using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The recognition of speech knows the words of one language, and programs have names from another: "abre a Steam" is heard as "abre o time". Right after a verb that opens, what was heard is compared by its sound with what is installed here. Nothing else in the sentence is touched.
    internal static class Sound
    {
        /// How a name sounds to who writes in Portuguese.
        internal static string Key(string name)
        {
            string s = Regex.Replace(Talk.Plain(name), "[^a-z0-9]", ""); foreach (string[] r in new string[][] { new string[] { "ph", "f" }, new string[] { "lh", "l" }, new string[] { "nh", "n" }, new string[] { "sh|ch", "x" }, new string[] { "th", "t" }, new string[] { "ea|ee|y", "i" }, new string[] { "oo|ou|w", "u" }, new string[] { "ck|qu|q|c", "k" }, new string[] { "z", "s" }, new string[] { "^[ei]s(?=[ptk])", "s" }, new string[] { "h", "" }, new string[] { "n$", "m" } }) s = Regex.Replace(s, r[0], r[1]); s = Regex.Replace(s, @"(.)\1", "$1"); return s.Length > 3 ? Regex.Replace(s, "[aeiou]$", "") : s;
        }
        static double Cost(char a, char b) { const string v = "aeiou"; if (a == b) return 0; if (v.IndexOf(a) >= 0 && v.IndexOf(b) >= 0 || "lr".IndexOf(a) >= 0 && "lr".IndexOf(b) >= 0 || "mn".IndexOf(a) >= 0 && "mn".IndexOf(b) >= 0 || "dt".IndexOf(a) >= 0 && "dt".IndexOf(b) >= 0 || "bp".IndexOf(a) >= 0 && "bp".IndexOf(b) >= 0 || "gk".IndexOf(a) >= 0 && "gk".IndexOf(b) >= 0) return .5; return 1; }
        /// From 0, nothing alike, to 1, the same sound.
        internal static double Alike(string a, string b)
        {
            if (a.Length < 3 || b.Length < 3) return a == b ? 1 : 0; double[,] d = new double[a.Length + 1, b.Length + 1]; for (int i = 0; i <= a.Length; i++) d[i, 0] = i; for (int j = 0; j <= b.Length; j++) d[0, j] = j; for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + Cost(a[i - 1], b[j - 1])); return 1 - d[a.Length, b.Length] / Math.Max(a.Length, b.Length);
        }
        static readonly HashSet<string> Common = new HashSet<string> { "google", "microsoft", "windows", "launcher", "games", "studio", "client", "center", "desktop", "player", "media", "tools", "settings", "control", "update", "helper", "app" };
        static readonly Regex Opens = new Regex(@"\b(abre|abra|abrir|abri|open)\s+((?:o|a|os|as|meu|minha|the|my)\s+)?(.+)$", RegexOptions.IgnoreCase);
        /// Something that "abre" opens already: a program, a folder, a screen of the settings or an address.
        static bool Known(string name) { if (Apps.Find(name) != null) return true; List<Step> l = Reflex.Plan("abre " + name); return l != null && l.Count > 0 && l[0].Verb == "abrir" && (Apps.Own(l[0].Target) || Apps.Settings(l[0].Target) || l[0].Target.IndexOf(':') > 0 || Apps.Find(l[0].Target) != null); }
        internal static string Mend(string said)
        {
            if (string.IsNullOrEmpty(said)) return said; string s = Regex.Replace(Doubt.Grammar(said), @"^((?:box box,?\s+)?)obra(?=\s)", "$1abre", RegexOptions.IgnoreCase); s = Regex.Replace(s, @"\babri(?=\s+(?:o|a|os|as|meu|minha)\s)", "abre", RegexOptions.IgnoreCase); Match m = Opens.Match(s); if (!m.Success) return Placed(s); string[] w = m.Groups[3].Value.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int most = 0; while (most < w.Length && most < 3 && (most == 0 || !Regex.IsMatch(Talk.Plain(w[most]), "^(?:e|depois|entao|ai|and|then|(?:" + Reflex.More + "))$"))) most++;
            for (int n = 1; n <= most; n++) { string name = string.Join(" ", w, 0, n); if (Known(name)) return Placed(s); } int took; string best = Nearest(w, most, 0, out took);
            return best == null ? Placed(s) : s.Substring(0, m.Groups[3].Index) + best + (took < w.Length ? " " + string.Join(" ", w, took, w.Length - took) : "");
        }
        /// The installed program whose name sounds most like the first words; null when none does, or two do as much. floor: how alike it has to be, when more than usual.
        static string Nearest(string[] w, int most, double floor, out int took)
        {
            string best = null; double top = 0; took = 0; bool tie = false;
            for (int n = 1; n <= most; n++) { string heard = Key(string.Join("", w, 0, n)); if (heard.Length < 3) continue; foreach (string[] a in Apps.All) { List<string> names = new List<string> { a[0] }; foreach (string p in Talk.Words(Talk.Plain(a[0]))) if (p.Length > 4 && !Common.Contains(p)) names.Add(p); foreach (string x in names) { string k = Key(x); double v = Alike(heard, k); if (v < Math.Max(floor, Math.Min(heard.Length, k.Length) < 6 ? .75 : .7) || v < top) continue; if (v == top && best != null && Key(best) != Key(a[0])) { bool was = Apps.Tips(best) != "", is_ = Apps.Tips(a[0]) != ""; if (was == is_) { tie = true; continue; } if (was) continue; } /* as alike as the other one: the one this program knows its way around in */ tie = false; top = v; best = a[0]; took = n; } } }
            return tie ? null : best;
        }
        internal static bool Usual(string word) { return Common.Contains(word); }
        static readonly Regex Shuts = new Regex(@"^((?:(?:ei|oi)\s+)?(?:box,?\s?box,?\s+)?(?:fech(?:a|e|ar)|minimiz(?:a|e|ar)|maximiz(?:a|e|ar)|close|minimize)\s+(?:(?:o|a|the)\s+)?)(\S+(?:\s\S+){0,2})$", RegexOptions.IgnoreCase), At = new Regex(@"^(.*\S\s(?:n[oa]|pel[oa]|dentro\s+d[oa])\s+)(\S+(?:\s\S+){0,2}?)$", RegexOptions.IgnoreCase | RegexOptions.RightToLeft);
        const string Plain_ = "tudo aba abas guia janela janelas isso isto tela programa programas jogo jogos aplicativo pagina porta site arquivo pasta computador casa internet lista mesa conta grupo celular rua mercado agenda conversa volume notebook banco quarto sala escola trabalho";
        /// The same for a program named in other places of a request: what to close, and where to do something ("toca lofi no espotifai"). There ordinary words are more common than names, so it has to sound almost the same.
        static string Placed(string s)
        {
            string t = s.TrimEnd('.', '!'); Match m = Shuts.Match(t); if (!m.Success) { if (!Regex.IsMatch(Talk.Plain(s), @"^(?:(?:ei|oi) )?(?:box,? ?box,? )?(?:me )?(?:" + Reflex.More + @"|toque|fala)\b")) return s; m = At.Match(t); } if (!m.Success) return s; string[] w = m.Groups[2].Value.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0 || Talk.In(Talk.Plain(w[0]).Trim(), Plain_) || Doubt.Known(m.Groups[2].Value) || Doubt.Known(w[0])) return s; string said = Talk.Plain(m.Groups[2].Value).Trim(); string[] near = Apps.Find(said); if (near != null && said.Length > 5 && Talk.Distance(Talk.Plain(near[0]).Trim(), said) == 1) return m.Groups[1].Value + near[0]; /* one letter away: it would be found, but the sentence shows the right name */ if (Known(m.Groups[2].Value)) return s; int took; string best = Nearest(w, w.Length, .84, out took); return best == null || took < w.Length ? s : m.Groups[1].Value + best;
        }
    }
}
