using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What a small model slips on when it reads a screen, and what the program can settle by itself: the order of a list, the last time taken for the next one, a line copied with a wrong letter.
    /// Each rule answers only when the screen leaves one reading. In any doubt it says null, and the AI goes on deciding.
    internal static class Sequel
    {
        static readonly Regex Lead = new Regex(@"^\s*(?:\d+ (item|texto|opção|caixa) |(?!\d+ (?:botão|menu|link|aba|campo|escrito) |Janela: ))(.+?)\s*$"); /* the last answer is checked against the bare lines, without the number and the kind */ static readonly Regex Clock_ = new Regex(@"\b(\d{1,2})[:h](\d{2})\b");
        static string Bare(string row) { return Regex.Replace(row, @"^\d{1,3}[.)ºª]?\s+(?=\p{L})", "").Trim(); }

        /// "Quem se apresenta logo depois da Bruna?": the row right after hers. Only in a list whose order can be trusted: the rows are together, their numbers and hours go up, and one single row is of who was named.
        internal static string Beside(string request, string screen)
        {
            Match m = Regex.Match(Talk.Plain(request ?? "").Trim(), @"^\W*(?:e )?(?:(?:em|de|pra|para|a|in|to) )?(?:quem|qual|o que|que \w+|who|what|which)\b(?!.*\b(?:data|dia|horas?|quanto)\b).*?\b(?:(?:logo |imediatamente |right |just )?(depois|apos|antes|after|before)) (?:d[aeo]s? |do que |of |the |a |o )?(.+?)\W*$"); if (!m.Success || !Regex.IsMatch(m.Value, @"^\W*(?:e )?(?:quem|who)\b|\b(?:logo|imediatamente|right|just|vem|passa|toca|entra|comes|plays)\b")) return null; // "que remédio eu tomo depois do almoço?" is answered by the row of lunch, not by the one after it
            List<string> name = Talk.Words(m.Groups[2].Value); if (name.Count == 0 || name[0].Length < 3) return null; List<string> rows = new List<string>(); int last = -2, n = -1; bool apart = false; foreach (string l in (screen ?? "").Split('\n')) { n++; Match r = Lead.Match(l); if (!r.Success || r.Groups[1].Value != "item") continue; if (last >= 0 && n != last + 1) apart = true; last = n; rows.Add(r.Groups[2].Value); }
            if (apart || rows.Count < 2) return null; int at = -1; for (int i = 0; i < rows.Count; i++) if (Talk.Words(Talk.Plain(Bare(rows[i]))).Contains(name[0])) { if (at >= 0) return null; at = i; } if (at < 0) return null; // the first word names it; "no recital" that comes after is only the place
            int num = -1, hour = -1; foreach (string r in rows) { Match k = Regex.Match(r, @"^(\d{1,3})[.)ºª]"); if (k.Success) { int v = int.Parse(k.Groups[1].Value); if (num >= 0 && v != num + 1) return null; num = v; } Match c = Clock_.Match(r); if (c.Success) { int v = int.Parse(c.Groups[1].Value) * 60 + int.Parse(c.Groups[2].Value); if (v < hour) return null; hour = v; } }
            string way = m.Groups[1].Value; int to = at + (way == "antes" || way == "before" ? -1 : 1); return to < 0 || to >= rows.Count ? null : Bare(rows[to]);
        }

        const string Past_ = @"\b(?:ultim[oa]s?|anterior(?:es)?|last|previous)\b", Next_ = @"\b(?:proxim[oa]s?|seguintes?|next|upcoming)\b";
        /// "Quando eu tenho que trocar o filtro?", answered with "Última troca: 10/09" while the screen also has "Próxima troca: 10/03". The other line, or null.
        internal static string Turn(string request, string says, string screen)
        {
            string q = Talk.Plain(request ?? ""), a = Talk.Plain(says ?? ""); if (!Regex.IsMatch(q, @"\b(?:quando|que dia|qual (?:e )?a data|when|what day)\b")) return null; bool old = Regex.IsMatch(q, Past_ + @"|\b(?:foi|fiz|foram|troquei|did|was|were)\b"), ahead = Regex.IsMatch(q, Next_ + @"|\b(?:tenho que|tem que|preciso|precisa|devo|deve|vou|vai|sera|vence|have to|need to|should|must|will|due)\b"); if (old == ahead) return null;
            string wrong = ahead ? Past_ : Next_, right = ahead ? Next_ : Past_; List<string[]> l = new List<string[]>(); foreach (string s in (screen ?? "").Split('\n')) { Match r = Lead.Match(s); if (!r.Success) continue; string t = Talk.Plain(r.Groups[2].Value); int c = t.IndexOf(':'); if (c > 0) l.Add(new string[] { t.Substring(0, c), t.Substring(c + 1).Trim(), r.Groups[2].Value }); }
            Func<string, string, string> thing = delegate(string label, string word) { return Regex.IsMatch(label, word) ? Regex.Replace(Regex.Replace(label, word, " "), @"\W+", " ").Trim() : null; }; foreach (string[] x in l) { string of = thing(x[0], wrong); if (string.IsNullOrEmpty(of) || x[1].Length < 3 || !a.Contains(x[1])) continue; List<string[]> twin = l.FindAll(delegate(string[] y) { return thing(y[0], right) == of; }); if (twin.Count == 1 && twin[0][1] != x[1]) return twin[0][2]; } return null;
        }

        /// "Põe o Rafa no lugar dela", and "Domingo: Ana" became "Domingo: ninguém": the line changed, and without who was to come in. That line, or null. Only for a name, written with a capital: "por favor" and "por um mais barato" say nothing about who.
        internal static string Without(string request, string start, string screen, out string who)
        {
            who = null; string q = Talk.Plain(request ?? ""); Match m = Regex.Match(q, @"\b(?:poe|ponha|bota|bote|coloca|coloque|put)\s+(?:o |a |os |as |the )?(\p{L}{3,})\s+(?:no lugar|em vez|in place|instead)\b"); if (!m.Success) m = Regex.Match(q, @"\b(?:troc|substitu|mud|replac|swap|chang)\w*\s+[^.;!?]+?\s+(?:por|pel[oa]|with|for)\s+(?:o |a |the )?(\p{L}{3,})\b"); if (!m.Success || start == null) return null;
            foreach (Match w in Regex.Matches(request, @"\p{L}+")) if (char.IsUpper(w.Value[0]) && Talk.Plain(w.Value) == m.Groups[1].Value) who = w.Value; if (who == null) return null;
            Func<string, Dictionary<string, string>> rows = delegate(string s) { Dictionary<string, string> d = new Dictionary<string, string>(); foreach (string l in (s ?? "").Split('\n')) { Match r = Lead.Match(l); if (!r.Success) continue; string t = r.Groups[2].Value; int c = t.IndexOf(':'); if (c > 1 && c < t.Length - 1 && Regex.IsMatch(t.Substring(0, c), @"\p{L}")) d[t.Substring(0, c).Trim()] = t.Substring(c + 1).Trim(); } return d; };
            Dictionary<string, string> was = rows(start); string got = null; foreach (KeyValuePair<string, string> x in rows(screen)) { string old; if (!was.TryGetValue(x.Key, out old) || old == x.Value) continue; if (Talk.Words(Talk.Plain(x.Value)).Contains(m.Groups[1].Value)) return null; got = x.Key + ": " + x.Value; } return got;
        }

        /// The line of the screen that was copied with a letter or two wrong, as it really is; null when none is close, two are, or one denies what the other says.
        internal static string Real(string line, string screen)
        {
            string p = Talk.Plain(line ?? "").Trim(); if (p.Length < 10) return null; string best = null; double top = 0, second = 0; foreach (string s in (screen ?? "").Split('\n')) { Match r = Lead.Match(s); if (!r.Success) continue; string t = Talk.Plain(r.Groups[2].Value).Trim(); double k = 1 - Apart(p, t) / (double)Math.Max(p.Length, t.Length); if (k > top) { second = top; top = k; best = r.Groups[2].Value; } else if (k > second) second = k; }
            if (best == null || top < .8 || top - second < .15) return null; string b = Talk.Plain(best); const string no = @"\b(?:nao|sem|nunca|nem|not|no|without|never)\b"; if (Regex.Matches(p, no).Count != Regex.Matches(b, no).Count) return null; foreach (Match d in Regex.Matches(b, @"\d+")) if (!Regex.IsMatch(p, @"(?<!\d)" + d.Value + @"(?!\d)")) return null; return best; // a number that differs is another fact, not a slip
        }
        static int Apart(string a, string b) { int[] was = new int[b.Length + 1]; for (int j = 0; j <= b.Length; j++) was[j] = j; for (int i = 1; i <= a.Length; i++) { int[] now = new int[b.Length + 1]; now[0] = i; for (int j = 1; j <= b.Length; j++) now[j] = Math.Min(Math.Min(now[j - 1], was[j]) + 1, was[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1)); was = now; } return was[b.Length]; }

        /// In a difference what is taken away is never bigger than what there was. When the whole and one of the parts changed places, the biggest one is the whole.
        internal static object[] Whole(object[] whole, List<object[]> parts)
        {
            if (whole == null || parts.Count == 0) return whole; object[] big = whole; foreach (object[] p in parts) { if ((string)p[2] != (string)whole[2]) return whole; if ((decimal)p[1] > (decimal)big[1]) big = p; } if (big == whole) return whole; parts.Remove(big); if (!parts.Contains(whole)) parts.Insert(0, whole); return big;
        }
    }
}
