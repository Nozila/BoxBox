using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the program is saying out loud, or just said, for whoever listens to know its own voice. It lives in memory, shared by the processes, and is never written to the disk.
    public sealed class Saying : IDisposable
    {
        const int Size = 32768; internal static string Channel = "BoxBox.Saying"; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; public Saying() { map = MemoryMappedFile.CreateOrOpen(Channel, Size); view = map.CreateViewAccessor(); }
        /// Which speech it is, 0 when there was none; until when it lasted, null while it goes on; and whether the person was invited to answer it.
        public long Id { get { return view.ReadInt64(0); } } public DateTime? End { get { long t = view.ReadInt64(8); return t == 0 ? (DateTime?)null : new DateTime(t, DateTimeKind.Utc); } }
        public string Text { get { int n = Math.Max(0, Math.Min(Size - 32, view.ReadInt32(16))); byte[] b = new byte[n]; view.ReadArray(24, b, 0, n); return Encoding.UTF8.GetString(b); } }
        public void Begin(string text) { byte[] b = Encoding.UTF8.GetBytes(text.Length > 9000 ? text.Substring(0, 9000) : text); view.Write(8, 0L); view.WriteArray(24, b, 0, b.Length); view.Write(16, b.Length); view.Write(0, DateTime.UtcNow.Ticks); }
        public void Over() { view.Write(8, DateTime.UtcNow.Ticks); }
        public void Dispose() { view.Dispose(); map.Dispose(); }
    }

    /// Takes the voice of the program out of what the microphone heard. The loudspeaker goes into the microphone, so the words of a person are the ones that are not in what is being said.
    public sealed class Murmur
    {
        string[] told = new string[0], read = new string[0]; readonly int[] at = new int[2]; bool found; int clean;
        /// Does the loudspeaker reach the microphone here? Taken for granted until two whole speeches go by without a word of them coming back, as with headphones.
        public bool Leaks = true; public long Id;
        /// text: as it is written. It is also compared in words, because the ear writes "35%" as it is said.
        public void Begin(long id, string text) { if (Id != 0) End(); Id = id; told = Talk.Words(text).ToArray(); read = Lang.En ? told : Talk.Words(Mouth.Aloud(text)).ToArray(); at[0] = at[1] = 0; found = false; }
        void End() { if (found) { Leaks = true; clean = 0; } else if (told.Length >= 12 && ++clean >= 2) Leaks = false; }

        static bool Same(string a, string b) { return a == b || a.Length >= 5 && b.Length >= 5 && Math.Abs(a.Length - b.Length) <= 2 && Talk.Distance(a, b) <= (Math.Min(a.Length, b.Length) >= 8 ? 2 : 1); }
        /// Marks the words of h that are in s in the same order: two or more together, or one long. What sits between two of those stretches is the same voice badly heard.
        static void Own(string[] h, string[] s, ref int near, bool[] own)
        {
            int i = 0, lastH = -1, lastS = -1, seen = -1; while (i < h.Length)
            {
                int best = 0, where = -1; for (int j = 0; j < s.Length; j++)
                {
                    int n = 0, letters = 0; while (i + n < h.Length && j + n < s.Length && Same(h[i + n], s[j + n])) letters += h[i + n++].Length; if (n == 0 || (n == 1 ? letters < 7 : letters < 6)) continue; if (n > best || n == best && Math.Abs(j - near) < Math.Abs(where - near)) { best = n; where = j; }
                }
                if (best == 0) { i++; continue; } int gap = i - lastH - 1, passed = where - lastS - 1; if (lastH >= 0 && gap <= 2 && passed >= 0 && passed <= gap + 3) for (int k = lastH + 1; k < i; k++) own[k] = true; for (int k = 0; k < best; k++) own[i + k] = true; i += best; lastH = i - 1; lastS = where + best - 1; seen = lastS;
            }
            if (seen >= 0) near = seen;
        }
        /// Is this short word what the program itself is about to say, or has just said?
        bool Near(string word) { string[][] all = { told, read }; for (int l = 0; l < 2; l++) for (int j = Math.Max(0, at[l] - 3); j < Math.Min(all[l].Length, at[l] + 14); j++) if (all[l][j] == word) return true; return false; }
        /// What a person said over it, from the first word that is theirs; null when there is nothing but the program. called: answers true when these words have the name in them.
        public string Left(string heard, Func<string, bool> called)
        {
            List<string> raw = new List<string>(), key = new List<string>(); foreach (string w in (heard ?? "").Split(new char[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)) { string piece = w; foreach (string k in Talk.Words(w)) { raw.Add(piece); key.Add(k); piece = ""; } } if (key.Count == 0) return null; if (told.Length == 0) return heard;
            string[] h = key.ToArray(); bool[] own = new bool[h.Length]; Own(h, told, ref at[0], own); Own(h, read, ref at[1], own); if (Array.IndexOf(own, true) >= 0) found = true; int end = h.Length, tail = 0; while (tail < h.Length && own[h.Length - 1 - tail]) tail++; if (tail >= 3) end -= tail; int need = Leaks ? 3 : 2;
            for (int i = 0; i < end; i++)
            {
                if (own[i]) continue; int j = i; while (j < end && !own[j]) j++; string run = string.Join(" ", raw.GetRange(i, j - i).ToArray()); if (Leaks && j - i == 1 && (i > 0 && own[i - 1] || j < h.Length && own[j]) && !Cues.Stop(run)) { i = j; continue; } /* a cut word at the edge of its own voice */
                bool stop = j == end && Cues.Stop(run) && !(Leaks && j - i == 1 && Near(h[i])); if (j - i >= need || stop || called != null && called(run)) return Regex.Replace(string.Join(" ", raw.GetRange(i, end - i).ToArray()), " {2,}", " ").Trim(); i = j;
            }
            return null;
        }
    }

    /// How a sentence changes on the way: what was corrected in the middle, what was given up, what goes on after a pause. Only words, no model.
    public static class Course
    {
        const string Sure = @"quer dizer|ou melhor|ali[aá]s|na verdade|corrigindo|i mean|or rather|actually", Loose = @"n[aã]o|no(?=\s*,)|wait|digo|espera|pera(?: a[ií])?";
        static readonly Regex Marker = new Regex(@"(?<=\S)(?<before>[\s,.;…]+)(?:(?<sure>" + Sure + @")|(?:" + Loose + @"))(?:(?<after>[\s,.;…]+)(?:(?<sure>" + Sure + @")|(?:" + Loose + @"))(?=[\s,.;…]|$))*(?<after>[\s,.;…]+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Off = new Regex(@"^(?<head>.*?)(?:(?<hard>\s*[,.;…]+\s*)|\s+)(?:ah,? |n[aã]o,? |mas )*(?:(?<any>esquece(?: isso| tudo)?|deixa (?:pra|para) l[aá]|never ?mind|forget (?:it|that))|cancela(?: isso| tudo)?|deixa quieto|n[aã]o precisa(?: mais)?|n[aã]o)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// Requests that carry the words of somebody: "não, aliás" may be part of the message, so nothing in them is touched.
        static readonly Regex Free = new Regex(@"\b(?:mand\w*|envi\w*|escrev\w*|dig[ai]\w*|diz\w*|fal[ae]\w*|respond\w*|anot\w*|avis\w*|pergunt\w*|cont[ae]|dit[ae]\w*|public\w*|post[ae]\w*|traduz\w*|send|write|say|tell|type|reply|text|note)\b");
        static readonly Regex Verb = new Regex("^(?:" + Reflex.More + "|aument[ae]|abaix[ae]|baix[ae]|diminu[ia]|sob[ea]|paus[ae]|lembr[ae]|me|desenh[ae]|calcul[ae]|open|close|play|search|turn|set|find|show|go)$");
        const string Joints = "e|depois|ent[aã]o|a[ií]|and|then"; static readonly Regex Joint = new Regex(@"\s+(?:" + Joints + @")\s+(?=(\S+))", RegexOptions.IgnoreCase | RegexOptions.RightToLeft);
        static readonly string[] Kinds = { "o a os as um uma the", "no na nos nas em dentro in on at", "do da dos das de of from", "pro pra para pros pras ao aos to for", "com with", "hoje amanha ontem segunda terca quarta quinta sexta sabado domingo today tomorrow" };
        static string Key(string w) { return Talk.Plain(w).Trim(' ', ',', '.', ';', '!', '?', '…', ':'); }
        static bool Num(string w) { decimal v; int n; List<Word> t = Talk.Read(w); return t.Count > 0 && !Talk.In(t[0].N, "um uma") && Talk.Number(t, 0, out v, out n); }

        /// "abre o Word não": said without the pause, it only counts for what is simple to open or change, and not when the "não" is part of what was asked.
        static readonly Regex Bare = new Regex(@"^(?<head>(?:abr[ae]|abrir|open|fech[ae]|fechar|desligu?[ae]|aument[ae]|abaix[ae]|paus[ae])\s.+?)\s+n[aã]o$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), Hung = new Regex(@"(?:^|\s)(?:ou|e|que|se|mas|or|do|da|de|o|a|sim)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// The request after its own corrections: "abre o Word, não, o Excel" is "abre o Excel". Empty when it was given up; the same text when there is nothing to change or no safe way of doing it.
        public static string Settle(string text)
        {
            string s = (text ?? "").Trim(), t = s.TrimEnd('.', '!', ' '); if (t == "" || s.EndsWith("?")) return s; Match off = Off.Match(t); if (off.Success && off.Groups["head"].Value.Trim() != "" && (off.Groups["hard"].Success || off.Groups["any"].Success && !Free.IsMatch(Talk.Plain(t)))) return ""; Match bare = Bare.Match(t); if (bare.Success && !Free.IsMatch(Talk.Plain(t)) && !Hung.IsMatch(bare.Groups["head"].Value) && (Reflex.Plan(bare.Groups["head"].Value) != null || Regex.IsMatch(Talk.Plain(bare.Groups["head"].Value), @"^\S+ (?:[oa]s? |the )?\S+$"))) return ""; /* one plain thing, also when this computer does not have it */ if (Free.IsMatch(Regex.Replace(Talk.Plain(t), @"(?<!\b(?:que|isso|isto|isso ai|ele|ela|nao|nem) )\bquer dizer\b", " "))) return s; /* "quer dizer" is the correction itself, not a request to say something */
            for (int turn = 0; turn < 4; turn++)
            {
                Match m = Marker.Match(t); if (!m.Success) break; string head = t.Substring(0, m.Index).Trim(), rest = t.Substring(m.Index + m.Length).Trim(); if (rest == "") break; string better = Merge(head, rest); if (better == null) break;
                bool hard = m.Groups["sure"].Success || Mark(m.Groups["before"].Value); foreach (Capture c in m.Groups["after"].Captures) hard |= Mark(c.Value); if (!hard && (Reflex.Plan(head) == null || Reflex.Plan(better) == null)) break; t = better; s = t;
            }
            return s;
        }
        static bool Mark(string s) { return s.IndexOfAny(new char[] { ',', '.', ';', '…' }) >= 0; }
        /// Puts the new piece in the place of the one it corrects. null when it is not clear which one that is.
        static string Merge(string head, string rest)
        {
            string[] r = rest.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); string first = Key(r[0]), before = ""; foreach (Match j in Joint.Matches(head)) if (Verb.IsMatch(Key(j.Groups[1].Value))) { before = head.Substring(0, j.Index + j.Length); break; } string clause = head.Substring(before.Length); if (Verb.IsMatch(first)) return before + rest;
            string[] c = clause.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (c.Length < 2) return null; Func<int, string> until = delegate(int n) { return before + string.Join(" ", c, 0, n) + " " + rest; }; Predicate<string> joint = delegate(string w) { string x = Key(w); return Array.Exists(Kinds, delegate(string k) { return Talk.In(x, k); }); };
            Func<int, string> swap = delegate(int i) // "às 8 de ligar", changed to "às 9", still has what to do in it; "o bloco de notas" is one name; anything else is for who understands the whole sentence
            {
                int more = i + 2; while (more < c.Length && !joint(c[more])) more++; if (more >= c.Length || Array.FindLastIndex(r, joint) > 0) return until(i); return Num(c[i + 1]) ? until(i) + " " + string.Join(" ", c, more, c.Length - more) : Talk.In(Key(c[more]), "de do da dos das of") ? until(i) : null;
            };
            for (int i = c.Length - 2; i > 0; i--) if (Key(c[i]) == first && !Num(c[i])) return swap(i); string kind = Array.Find(Kinds, delegate(string k) { return Talk.In(first, k); }); if (kind != null) { for (int i = c.Length - 1; i > 0; i--) if (Talk.In(Key(c[i]), kind)) return i == c.Length - 1 ? until(i) : swap(i); return null; }
            if (Num(r[0])) { int last = c.Length - 1; while (last > 0 && !Num(c[last])) last--; if (last == 0) return null; int from = last; while (from > 1 && Num(c[from - 1])) from--; bool only = Array.TrueForAll(r, Num); return until(from) + (only && last + 1 < c.Length ? " " + string.Join(" ", c, last + 1, c.Length - last - 1) : ""); }
            if (r.Length > 3) return null; for (int i = c.Length - 2; i > 0; i--) if (joint(c[i])) return until(i + 1); return c.Length == 2 && Verb.IsMatch(Key(c[0])) ? until(1) : null;
        }
        /// It ended in "não," or "quer dizer": the correction is still to come.
        public static bool Turning(string text) { Match m = Regex.Match((text ?? "").TrimEnd(' ', ',', '.', '…'), @"^(?<head>.*\S)[\s,.;…]+(?:(?<sure>" + Sure + ")|(?:" + Loose + "))$", RegexOptions.IgnoreCase); return m.Success && (m.Groups["sure"].Success || Reflex.Plan(m.Groups["head"].Value.TrimEnd(',', '.', ' ')) != null); }

        static readonly Regex Links = new Regex(@"^(?:(?:e|a[ií]|depois|ent[aã]o|mas|s[oó] que|tamb[eé]m|and|then|but|also)\s+)+", RegexOptions.IgnoreCase), Adds = new Regex(@"^(?:e|depois|entao|mas|so que|tambem|com|sem|no|na|nos|nas|em|dentro|pra|pro|para|por|de|do|da|as|ate|daqui|and|then|but|also|with|without|in|on|to|for|at|from) \S"), Fixes = new Regex(@"^(?:(?:ah|ops|opa|oops) )?(?:nao|quer dizer|alias|ou melhor|na verdade|corrigindo|digo|espera|pera|esquece|deixa (?:pra|para) la|cancela|actually|i mean|or rather|wait|never ?mind|forget it)\b");
        /// Does this, said right after a request, belong to it?
        public static bool Fixed(string text) { return Fixes.IsMatch(string.Join(" ", Talk.Words(text).ToArray())); }
        public static bool Goes(string text) { string p = string.Join(" ", Talk.Words(text).ToArray()); return Fixes.IsMatch(p) || Adds.IsMatch(p) && !Regex.IsMatch(p, "^e (?:ai|entao)(?: \\S+)?$"); }
        /// The two pieces as one sentence.
        public static string Join(string first, string more) { return first.TrimEnd('.', ' ', ',') + (Fixed(more) ? ", " : " ") + more; }
        /// Only the new piece, as a request of its own, for when the first one is already done.
        public static string Rest(string more) { string s = Links.Replace(more.Trim(), ""); return s == "" ? more : s; }
        /// The conversation is over.
        public static bool Bye(string text) { return Regex.IsMatch(string.Join(" ", Talk.Words(text).ToArray()), "^(?:(?:ta|ok|beleza|certo|valeu|obrigad[oa]|nao|entao) )*(?:tchau(?: tchau)?|ate (?:mais|logo|depois|amanha)|(?:era|e) (?:so )?isso(?: mesmo| ai| por hoje)?|era so|por hoje e so|so isso(?: mesmo)?|pode (?:parar de ouvir|descansar)|para de (?:me )?ouvir|bye(?: bye)?|goodbye|that s all|that is all|stop listening)$"); }
    }

    /// How long this person stops in the middle of a sentence, learned from the times they went on after it was taken for finished.
    public sealed class Breath
    {
        /// Tenths of a second added to the wait, 0 to 6.
        public int More; int calm; public Breath(int more) { More = Math.Max(0, Math.Min(6, more)); }
        /// It was cut short: they went on so many tenths later. True when the wait changed.
        public bool Cut(double tenths) { calm = 0; int was = More; More = Math.Min(6, Math.Max(More, (int)Math.Ceiling(tenths) + 1)); return More != was; }
        /// A sentence that really was whole. After many of them the wait goes back little by little.
        public bool Whole() { if (More == 0 || ++calm < 15) return false; calm = 0; More--; return true; }
    }
}
