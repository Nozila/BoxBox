using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// How sure it is of what it heard, and what to do when it is not. The ear reads each sentence twice, with two different models: where they do not agree, one of them is wrong. A sentence like that is looked at again with what this computer and this person know, and nothing that cannot be undone is done before asking.
    internal static class Doubt
    {
        // ---- small words that the ear changes, put right by the grammar of a request
        const string Head = @"(?<head>^(?:(?:ei|oi|ok),?\s+)?(?:box,?[ -]?box[,.]?\s+)?(?:(?:por favor|agora|me),?\s+)*|\s(?:e|depois|ent[aã]o|a[ií])\s+(?:me\s+)?)";
        static readonly Regex Told = new Regex(Head + @"(?<verb>\p{L}{3,}i)(?=\s+\p{L})", RegexOptions.IgnoreCase), Of = new Regex(Head + @"(?<verb>(?:ach|procur|pesquis|busc|encontr)(?:a|e|ar)|busque|abr(?:e|a|ir))\s+d(?<art>[ao]s?)(?=\s+\p{L})", RegexOptions.IgnoreCase), Asks = new Regex("^(?:" + Reflex.More + "|descobre)$");
        /// It tells what happened instead of asking for something: "abri o Word ontem", "abri o jogo e não apareceu nada".
        static bool Tale(string s) { return Regex.IsMatch(" " + string.Join(" ", Talk.Words(s).ToArray()) + " ", " (?:ontem|anteontem|ja|passad[oa]|cedo|ha pouco|antes|nao|nada|porque|mas|quando) "); }
        /// "Abri um navegador" is "Abre um navegador": the last vowel of an order is said weakly. "Acha da receita" is "acha a receita": nobody asks to find "of" something.
        internal static string Grammar(string said)
        {
            if (string.IsNullOrEmpty(said) || Lang.En || said.TrimEnd().EndsWith("?") || Tale(said)) return said; string s = Told.Replace(said, delegate(Match m) { string v = m.Groups["verb"].Value, p = Talk.Plain(v).Trim(); return !Asks.IsMatch(p) && Asks.IsMatch(p.Substring(0, p.Length - 1) + "e") ? m.Groups["head"].Value + v.Substring(0, v.Length - 1) + "e" : m.Value; });
            return Of.Replace(s, delegate(Match m) { return m.Groups["head"].Value + m.Groups["verb"].Value + " " + m.Groups["art"].Value; });
        }

        // ---- the two readings
        sealed class Pair { internal string Old, Fresh, Kept; } static volatile Pair pair; static volatile string first; static volatile bool shaky;
        /// What each model wrote, and what stayed.
        internal static void Read(string old, string fresh, string kept) { Pair p = new Pair(); p.Old = old ?? ""; p.Fresh = fresh ?? ""; p.Kept = kept ?? ""; pair = p; }
        static string Letters(string s) { return Regex.Replace(Talk.Plain(s ?? ""), "[^a-z0-9]", ""); }
        /// The sentence is over. With only one reading there is nothing to compare: it counts as doubtful when the microphone hisses, or when the grammar came out broken.
        internal static void Ended(string text, bool noisy) { Pair p = pair; pair = null; bool two = p != null && p.Kept == text; first = two && p.Old != text ? p.Old : null; shaky = Of.IsMatch(text ?? "") && Grammar(text) != text || (two ? Differ(p.Old, p.Fresh) : noisy); }
        /// Do the two readings differ in a word that matters? One word is enough: "apaga" and "paga" are almost the same sentence. How the name was written and the small words do not count.
        internal static bool Differ(string a, string b) { return Core(a) != Core(b); }
        static string Core(string s) { List<string> w = Talk.Words(Grammar(Regex.Replace(s ?? "", @"^\s*(?:(?:\p{L}?[bv][oó]x\w*|ei|oi)[\s,.-]*)+", "", RegexOptions.IgnoreCase))); w.RemoveAll(delegate(string x) { return Talk.In(x, Small); }); return string.Join(" ", w.ToArray()); }
        internal static bool Shaky { get { return shaky; } } internal static string First { get { return first; } }

        // ---- the names that exist here
        static volatile List<string> own = new List<string>();
        /// The names this person uses with the program: their assistants, recipes and products. They also go as a hint to the second reading.
        internal static List<string> Own { get { return own; } }
        internal static void Learn(Diary d) { List<string> l = new List<string>(d.Setup.Names()); foreach (Mate m in d.Setup.Mates) l.Add(m.Name); foreach (Recipe r in d.Recipes) if (!string.IsNullOrEmpty(r.Title)) l.Add(r.Title); foreach (Product p in d.Setup.Products) l.Add(p.Name); own = l; }
        /// The whole name of something that exists on this computer, or that this person gave a name to.
        internal static bool Known(string name) { string n = Talk.Plain(name ?? "").Trim(' ', '.', ',', '!', '?'); if (n.Length < 3) return false; if (Apps.Site(n, null) != null || own.Exists(delegate(string x) { return Talk.Plain(x).Trim() == n; })) return true; return Apps.All.Exists(delegate(string[] a) { string p = Talk.Plain(a[0]).Trim(); return p == n || n.Length > 4 && !Sound.Usual(n) && Array.IndexOf(p.Split(' '), n) >= 0; }); }
        /// The second reading, except where the first one wrote a name that exists here and the second something that only sounds like it.
        internal static string Blend(string old, string fresh, Func<string, bool> known)
        {
            char[] gap = { ' ' }; string[] a = (old ?? "").Split(gap, StringSplitOptions.RemoveEmptyEntries), b = (fresh ?? "").Split(gap, StringSplitOptions.RemoveEmptyEntries); int n = a.Length, m = b.Length; if (n == 0 || m == 0 || n > 60 || m > 60) return fresh; string[] x = Array.ConvertAll<string, string>(a, Letters), y = Array.ConvertAll<string, string>(b, Letters); int[,] d = new int[n + 1, m + 1]; for (int r = n - 1; r >= 0; r--) for (int c = m - 1; c >= 0; c--) d[r, c] = x[r] == y[c] ? d[r + 1, c + 1] + 1 : Math.Max(d[r + 1, c], d[r, c + 1]);
            List<string> o = new List<string>(); int i = 0, j = 0, i0 = 0, j0 = 0; while (true)
            {
                bool end = i == n && j == m, same = !end && i < n && j < m && x[i] == y[j]; if (!end && !same) { if (j == m || i < n && d[i + 1, j] >= d[i, j + 1]) i++; else j++; continue; }
                int p = i - i0, q = j - j0; string was = string.Join(" ", a, i0, p), now = string.Join(" ", b, j0, q); if (q > 0) o.Add(p > 0 && p < 4 && q < 4 && known(was) && !known(now) && Sound.Alike(Sound.Key(was), Sound.Key(now)) >= .45 ? was : now); if (end) break; o.Add(b[j]); i0 = ++i; j0 = ++j;
            }
            return string.Join(" ", o.ToArray());
        }

        static readonly Regex Whom = new Regex(@"\b(?:mand(?:a|e|ar|ei|ou)|envi(?:a|e|ar)|encaminh(?:a|e|ar)|respond(?:e|a|er)|lig(?:a|ue|ar)|telefon(?:a|e|ar)|cham(?:a|e|ar)|avis(?:a|e|ar)|fal(?:a|e|ar)|diz|diga|escrev(?:e|a|er)|convers(?:a|e|ar)|pergunt(?:a|e|ar)|convid(?:a|e|ar)|mensage(?:m|ns)|recados?|e ?mail|zap|sms|audio|contato|send|text|call|tell|message|reply|write|invite)\b(?: [\p{L}\p{Nd}]+)*? (?:para|pra|pro|com|ao|a|o|do|da|de|to|with)(?: (?:o|a|meu|minha|the|my))?(?: \p{L}+)? $|^(?:\p{L}+ )*?(?:avis(?:a|e|ar)|cham(?:a|e|ar)|convid(?:a|e|ar)|call|text|tell|message|invite) $");
        /// Is this word where the name of somebody goes, "manda oi para a Nana", "avisa a Nana"? Names of people are in no list of this program, and the ear changes one that it does not know for another that it does: the message would go to somebody else. There the word stays as it was heard, and who asks before sending shows it.
        internal static bool Person(string[] words, int at) { return at > 0 && Whom.IsMatch(string.Join(" ", Talk.Words(string.Join(" ", words, 0, at)).ToArray()) + " "); }
        /// Where each word of a is in b, by the ones that are the same and by the places between them that have as many words on both sides. -1: nowhere.
        static int[] Places(string[] a, string[] b)
        {
            int n = a.Length, m = b.Length; int[] at = new int[n]; int[,] d = new int[n + 1, m + 1]; for (int r = n - 1; r >= 0; r--) for (int c = m - 1; c >= 0; c--) d[r, c] = a[r] == b[c] ? d[r + 1, c + 1] + 1 : Math.Max(d[r + 1, c], d[r, c + 1]);
            int i = 0, j = 0, i0 = 0, j0 = 0; while (true) { bool end = i == n || j == m; if (end) { i = n; j = m; } else if (a[i] != b[j]) { if (d[i + 1, j] >= d[i, j + 1]) i++; else j++; continue; } for (int k = i0; k < i; k++) at[k] = i - i0 == j - j0 ? j0 + k - i0 : -1; if (end) return at; at[i] = j; i0 = ++i; j0 = ++j; }
        }
        /// Three readings, each by a different model: a word that only one of them wrote gives its place to the one the other two agree on, when it sounds like it. Measured with two voices and hiss from 600 to 1200: "caveira de escritório" became "cadeira", and no right word was lost in 55 sentences. Names that exist here and numbers stay.
        internal static string Vote(string old, string kept, string third)
        {
            char[] gap = { ' ' }; string[] w = (kept ?? "").Split(gap, StringSplitOptions.RemoveEmptyEntries), a = Array.ConvertAll<string, string>(w, Letters), first = (old ?? "").Split(gap, StringSplitOptions.RemoveEmptyEntries), b = Array.ConvertAll<string, string>(first, Letters), c = Array.ConvertAll<string, string>((third ?? "").Split(gap, StringSplitOptions.RemoveEmptyEntries), Letters); if (a.Length == 0 || b.Length == 0 || c.Length == 0 || a.Length > 60 || b.Length > 60 || c.Length > 60) return kept; int[] p = Places(a, b), q = Places(a, c);
            for (int i = 0; i < w.Length; i++) { if (p[i] < 0 || q[i] < 0 || a[i].Length < 4 || b[p[i]] == a[i] || b[p[i]] != c[q[i]] || Regex.IsMatch(a[i] + b[p[i]], @"\d") || Known(w[i]) || Person(w, i) || Sound.Alike(Sound.Key(a[i]), Sound.Key(b[p[i]])) < .6) continue; string word = first[p[i]].Trim('.', ',', '!', '?'); w[i] = (i == 0 ? Talk.Upper(word) : word) + Regex.Match(w[i], @"[.,!?]*$").Value; } return string.Join(" ", w);
        }

        // ---- looking again
        /// What this person usually says in that place, when it sounds the same: at least three times, and far more than what was heard. lines: their own sentences.
        internal static string Habit(string text, IList<string> lines)
        {
            string[] w = text.Split(' '); List<string[]> past = new List<string[]>(); foreach (string l in lines) past.Add(Talk.Words(l).ToArray()); for (int i = 2; i < w.Length; i++)
            {
                string k = Letters(w[i]), p = Letters(w[i - 1]), q = Letters(w[i - 2]); if (k.Length < 4 || p.Length < 4 && q.Length < 4 || Known(w[i]) || Person(w, i)) continue; Dictionary<string, int> count = new Dictionary<string, int>(); foreach (string[] l in past) for (int j = 2; j < l.Length; j++) if (l[j - 1] == p && l[j - 2] == q) { int c; count.TryGetValue(l[j], out c); count[l[j]] = c + 1; }
                int mine; count.TryGetValue(k, out mine); foreach (KeyValuePair<string, int> x in count) if (x.Key != k && x.Value >= 3 && x.Value >= mine * 3 && Sound.Alike(Sound.Key(x.Key), Sound.Key(k)) >= .75) { w[i] = Written(lines, x.Key) + (w[i].EndsWith(",") ? "," : ""); break; }
            }
            return string.Join(" ", w);
        }
        /// The word that fits there by what is written on this computer: "receita de bola" becomes "receita de bolo" when the other word is what comes after "receita de" here, the two sound the same, and the one that was heard never does. Once is enough when the other reading heard it too; without that, twice. around: what was said to this person and the names of their recent files.
        internal static string Fits(string text, string other, IList<string> around)
        {
            if (around == null || around.Count == 0) return text; string[] w = text.Split(' '); List<string[]> all = new List<string[]>(); foreach (string l in around) all.Add(Talk.Words(l).ToArray()); List<string> also = Talk.Words(other ?? ""); for (int i = 1; i < w.Length; i++)
            {
                string k = Letters(w[i]), p = Letters(w[i - 1]), joint = ""; if (i > 1 && Talk.In(p, Small)) { joint = p; p = Letters(w[i - 2]); } if (k.Length < 4 || p.Length < 4 || Regex.IsMatch(k + p, @"\d") || Known(w[i]) || Person(w, i) || i <= 2 && Asks.IsMatch(p)) continue; Dictionary<string, int> seen = new Dictionary<string, int>(); bool mine = false;
                foreach (string[] l in all) { HashSet<string> here = new HashSet<string>(); for (int j = 0; j < l.Length; j++) { if (l[j] != p) continue; int at = j + 1; if (joint != "") { if (at >= l.Length || !Talk.In(l[at], Small)) continue; at++; } if (at < l.Length) here.Add(l[at]); } mine |= here.Contains(k); foreach (string x in here) { int c; seen.TryGetValue(x, out c); seen[x] = c + 1; } }
                if (mine) continue; string best = null; bool tie = false; foreach (KeyValuePair<string, int> x in seen) if (x.Key.Length >= 4 && (x.Value >= 2 || also.Contains(x.Key)) && Sound.Alike(Sound.Key(x.Key), Sound.Key(k)) >= .75) { tie = best != null; best = x.Key; } if (best != null && !tie) w[i] = Written(around, best) + (w[i].EndsWith(",") ? "," : "");
            }
            return string.Join(" ", w);
        }
        /// The names of what this person opened lately, as Windows keeps them. Only looked at when a sentence is in doubt, and kept nowhere.
        internal static Func<List<string>> Files = delegate
        {
            List<string> l = new List<string>(); try { string at = Environment.GetFolderPath(Environment.SpecialFolder.Recent); if (at == "") return l; foreach (string f in System.IO.Directory.GetFiles(at, "*.lnk")) { string n = System.IO.Path.GetFileNameWithoutExtension(f); int dot = n.LastIndexOf('.'); l.Add(dot > 0 && n.Length - dot <= 5 ? n.Substring(0, dot) : n); if (l.Count >= 400) break; } } catch (System.IO.IOException) { } catch (UnauthorizedAccessException) { } return l;
        };
        static string Written(IList<string> lines, string key) { foreach (string l in lines) foreach (string w in l.Split(' ')) if (Letters(w) == key) return w.Trim('.', ',', '!', '?'); return key; }
        /// Something of the person goes in it as it was heard, like what to search for or to write: a wrong word there is not caught by any name.
        internal static bool Loose(string text) { List<Step> plan = Reflex.Plan(text); return plan == null ? Reflex.Acts(text) : plan.Exists(delegate(Step s) { return s.Verb == "escrever" || s.Verb == "abrir" && (s.Target ?? "").StartsWith("http") && s.Target.IndexOf('=') > 0; }); }
        const string Third_ = "Um programa ouviu alguém falar com o computador e escreveu a frase. Ele às vezes troca uma palavra por outra de som quase igual. Escreva a frase que a pessoa provavelmente disse: troque só a palavra que não faz sentido ali por uma de som quase igual. Se a frase já faz sentido, repita sem mudar nada. Não responda à frase, não acrescente e não tire palavras.";
        const string Small = "o a os as um uma no na nos nas do da dos das de e em ao pro pra";
        /// Is it the same sentence, with at most two words changed for others that sound like them? No name of this computer and no number may change.
        internal static bool Close(string heard, string better)
        {
            List<string> a = Talk.Words(heard), b = Talk.Words(better); if (a.Count == 0 || a.Count != b.Count) return false; int changed = 0; for (int i = 0; i < a.Count; i++) { if (a[i] == b[i] || Talk.In(a[i], Small) && Talk.In(b[i], Small)) continue; if (Regex.IsMatch(a[i] + b[i], @"\d") || Known(a[i]) || Person(a.ToArray(), i) || Sound.Alike(Sound.Key(a[i]), Sound.Key(b[i])) < .6 || ++changed > 2) return false; } return changed > 0;
        }
        internal static int Patience = 2500; // milliseconds: more than that and the person is just waiting
        /// Asks the intelligence of this computer, for a short time; the sentence stays as it was when it does not know or takes long.
        static string Third(string text, string other)
        {
            string got = null; ManualResetEventSlim ready = new ManualResetEventSlim(); ThreadPool.QueueUserWorkItem(delegate { Relief.Inside = true; /* only the AI of this computer, even when one of the internet comes next in the line */ try { got = Ai.Str(Ai.Json(Inquiry.Think(Third_, "Frase: " + text + (other == null ? "" : "\nOutra leitura do mesmo som: " + other), "frase:string:300")), "frase"); } catch (Exception) { } finally { Relief.Inside = false; ready.Set(); } }); if (!ready.Wait(Patience) || got == null) return text; got = got.Trim().Trim('"', '“', '”').TrimEnd('.'); return Close(text, got) ? got : text;
        }
        /// A doubtful request, looked at again. mind: there is an intelligence on this computer that is free to be asked.
        internal static string Fix(string text, string other, IList<string> lines, bool mind, IList<string> around = null) { string s = Habit(text, lines); if (s == text) s = Fits(text, other, around); return s == text && mind && Loose(text) ? Third(text, other) : s; }

        // ---- asking before what cannot be undone
        static readonly Regex Risks = new Regex(@"(?:^|\b(?:e|depois|entao|ai|and|then) )(?:(?:por favor|pode|agora|me|please) )*(?:(?:apag|delet|remov|format|envi|mand|public|post|cancel|bloque|pag|compr)(?:a|e|ar|ue)|pague|bloqueie|publique|exclu(?:i|a|ir)|esvazi(?:a|e|ar)|desinstal(?:a|e|ar)|reinici(?:a|e|ar)|transf(?:ere|ira|erir)|respond(?:e|a|er)|deslig(?:a|ue|ar) (?:(?:o|meu|esse|este) )?(?:computador|pc|notebook|windows|tudo)|delete|remove|erase|send|post|publish|buy|pay|uninstall|format|restart|shut down)\b");
        internal static bool Risky(string text) { return Risks.IsMatch(string.Join(" ", Talk.Words(text ?? "").ToArray())); }
        static string Flat(string s) { return string.Join(" ", Talk.Words(s ?? "").ToArray()); }
        /// The answer to "is that it?": 1 yes, -1 no, 0 when it is something else, like the request said again.
        internal static int Answer(string text) { string p = Flat(text); return Regex.IsMatch(p, "^(?:(?:sim|isso|isso mesmo|e isso|e isso mesmo|pode|pode sim|pode fazer|faz|faca|confirmo|confirma|claro|ok|certo|exato|quero|com certeza|yes|yeah|yep|sure|do it|go ahead)(?: |$)){1,3}(?:por favor|please)?$") ? 1 : Regex.IsMatch(p, "^(?:nao|no|nope|errado|deixa|esquece|cancela|nao e isso|nao era isso|nao quero|deixa (?:pra|para) la|never mind)(?: (?:nao|obrigad[oa]|valeu))?$") ? -1 : 0; }
        /// "não, manda para o Leo": the request said again, without the "no".
        internal static string Again(string text) { return Regex.Replace(text, @"^\s*(?:n[aã]o|no)\s*[,.]?\s+(?:[eé]\s+(?:pra|para)\s+)?", "", RegexOptions.IgnoreCase); }
    }
}
