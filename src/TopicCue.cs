using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// One reminder tied to a conversation topic.
    public sealed class CueItem
    {
        public string Id { get; set; }
        public string Topic { get; set; }
        public string Text { get; set; }
        public string Created { get; set; }
    }

    /// Reminders triggered once per conversation when the user mentions a chosen topic
    /// (e.g. "quando eu falar do boleto, me lembra de pedir desconto").
    /// Stored encrypted in assuntos.json via Crypt.Names.
    static class TopicCue
    {
        internal const string File_ = "assuntos.json";
        const int MaxItems = 100;
        static readonly object gate = new object();
        static readonly HashSet<string> shown = new HashSet<string>();
        [ThreadStatic] static Reply handledReply;

        /// Overridden by tests to use an isolated temp directory.
        internal static string Folder;

        static string At
        {
            get
            {
                string f = Folder ?? Past.Folder;
                return string.IsNullOrEmpty(f) ? null : Path.Combine(f, File_);
            }
        }

        internal static void ClearShown()
        {
            lock (gate) shown.Clear();
        }

        internal static List<CueItem> All
        {
            get
            {
                string f = At;
                if (f == null || !Store.There(f)) return new List<CueItem>();
                try
                {
                    List<CueItem> l = Ai.Js().Deserialize<List<CueItem>>(Store.Text(f)) ?? new List<CueItem>();
                    l.RemoveAll(delegate(CueItem x)
                    {
                        return x == null || string.IsNullOrEmpty(x.Id) || string.IsNullOrEmpty(x.Topic) || string.IsNullOrEmpty(x.Text);
                    });
                    return l;
                }
                catch (IOException) { return new List<CueItem>(); }
                catch (UnauthorizedAccessException) { return new List<CueItem>(); }
                catch (ArgumentException) { return new List<CueItem>(); }
                catch (InvalidOperationException) { return new List<CueItem>(); }
            }
        }

        static bool Edit(Action<List<CueItem>> change)
        {
            string f = At;
            if (f == null) return false;
            using (Mutex m = new Mutex(false, "BoxBox.Assuntos"))
            {
                bool mine = false;
                try
                {
                    try { mine = m.WaitOne(3000); }
                    catch (AbandonedMutexException) { mine = true; }
                    if (!mine || Unread.Why(f) != null) return false;
                    lock (gate)
                    {
                        List<CueItem> l = All;
                        change(l);
                        return Store.Write(f, Ai.Js().Serialize(l));
                    }
                }
                finally { if (mine) m.ReleaseMutex(); }
            }
        }

        static readonly string[] StopWords = { "o", "a", "os", "as", "um", "uma", "de", "do", "da", "dos", "das", "no", "na", "nos", "nas", "sobre", "em" };

        static List<string> TopicTokens(string raw)
        {
            List<string> w = Talk.Words(raw ?? "");
            w.RemoveAll(delegate(string x) { return x.Length < 2 || Array.IndexOf(StopWords, x) >= 0; });
            return w;
        }

        static bool TokenMatches(string topicTok, string msgTok)
        {
            if (topicTok == msgTok) return true;
            // Exact regular plural/singular only (no stemming, no edit distance) so similar words like "boleto"/"boletim" never match.
            if (topicTok.Length >= 4 && msgTok == topicTok + "s") return true;
            if (msgTok.Length >= 4 && topicTok == msgTok + "s") return true;
            return false;
        }

        static bool MatchesTopic(string topic, List<string> msgTokens)
        {
            List<string> need = TopicTokens(topic);
            if (need.Count == 0 || msgTokens.Count == 0) return false;
            for (int i = 0; i < need.Count; i++)
            {
                string want = need[i];
                bool ok = false;
                for (int j = 0; j < msgTokens.Count; j++)
                {
                    if (TokenMatches(want, msgTokens[j])) { ok = true; break; }
                }
                if (!ok) return false;
            }
            return true;
        }

        static bool SameTopic(string a, string b)
        {
            List<string> ta = TopicTokens(a);
            List<string> tb = TopicTokens(b);
            if (ta.Count == 0 || ta.Count != tb.Count) return false;
            for (int i = 0; i < ta.Count; i++)
                if (!TokenMatches(ta[i], tb[i])) return false;
            return true;
        }

        static string CleanTopic(string s)
        {
            string c = Regex.Replace((s ?? "").Trim(), @"^(?:(?:sobre\s+)?(?:o|a|os|as|um|uma)|d[aeo]s?|n[ao]s?|em)\s+", "", RegexOptions.IgnoreCase);
            c = c.Trim(' ', ',', '.', ';', ':', '!', '?');
            return c.Length > 60 ? c.Substring(0, 60).Trim() : c;
        }

        static string CleanText(string s)
        {
            string c = (s ?? "").Trim().Trim(' ', ',', '.', ';', '!', '?');
            return c.Length > 200 ? c.Substring(0, 200).Trim() : c;
        }

        static Reply Mark(Reply r)
        {
            handledReply = r;
            return r;
        }

        static string ConvId(Diary d)
        {
            if (d == null) return Topic.Day;
            if (!string.IsNullOrEmpty(d.Into) && d.Into != Topic.New && d.Into != Topic.Home) return d.Into;
            return Topic.Now(d);
        }

        internal static Reply Answer(string text, string all, Diary d, Around a)
        {
            string raw = (text ?? "").Trim();
            if (raw.Length == 0) return null;

            // 1. Create: "quando eu falar do boleto, me lembra de pedir desconto"
            Match m1 = Regex.Match(raw, @"^(?:pode\s+|por\s+favor\s+)?quando\s+(?:eu\s+)?(?:falar|mencionar|comentar|perguntar|escrever|tocar\s+no\s+assunto)\s+(?:d[aeo]s?\s+|sobre\s+(?:o\s+|a\s+|os\s+|as\s+)?|em\s+|n[ao]s?\s+)?(.+?)[,;\s]+(?:me\s+)?(?:lembra|lembre|avisa|avise)(?:\s+de|\s+que|\s+para)?\s+(.+)$", RegexOptions.IgnoreCase);
            Match m2 = m1.Success ? null : Regex.Match(raw, @"^(?:pode\s+|por\s+favor\s+)?(?:me\s+)?(?:lembra|lembre|avisa|avise)\s+(?:de\s+|que\s+|para\s+)?(.+?)\s+quando\s+(?:eu\s+)?(?:falar|mencionar|comentar|perguntar|escrever|tocar\s+no\s+assunto)\s+(?:d[aeo]s?\s+|sobre\s+(?:o\s+|a\s+|os\s+|as\s+)?|em\s+|n[ao]s?\s+)?(.+)$", RegexOptions.IgnoreCase);
            if (m1.Success || (m2 != null && m2.Success))
            {
                string topic = CleanTopic(m1.Success ? m1.Groups[1].Value : m2.Groups[2].Value);
                string what = CleanText(m1.Success ? m1.Groups[2].Value : m2.Groups[1].Value);
                if (TopicTokens(topic).Count == 0 || what.Length < 2) return null;

                bool full = false;
                CueItem item = new CueItem
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Topic = topic,
                    Text = what,
                    Created = Store.Stamp(a == null ? DateTime.Now : a.Now)
                };
                bool ok = Edit(delegate(List<CueItem> l)
                {
                    l.RemoveAll(delegate(CueItem x) { return SameTopic(x.Topic, topic); });
                    if (l.Count >= MaxItems) { full = true; return; }
                    l.Add(item);
                });
                if (full) return Mark(new Reply(Lang.T("Já há lembretes de assunto demais. Apague um antes.")));
                if (!ok) return Mark(new Reply(Lang.T("Não consegui gravar. Tente de novo.")));
                return Mark(new Reply(Lang.T("Combinado. Quando você falar de ") + item.Topic + Lang.T(", eu te lembro: ") + item.Text + "."));
            }

            // 2. List: "quais lembretes por assunto eu tenho"
            if (Regex.IsMatch(all, "^ (?:(?:quais|que|meus|lista|listar|mostra|mostrar|ve|ver) )+lembretes? (?:por|de|ligad[oa]s? a) assuntos?(?: eu tenho| salvos| guardados)? $"))
            {
                List<CueItem> l = All;
                if (l.Count == 0) return Mark(new Reply(Lang.T("Você não tem nenhum lembrete ligado a assunto.")));
                List<string> rows = new List<string>();
                foreach (CueItem x in l) rows.Add("• " + x.Topic + ": " + x.Text);
                return Mark(new Reply(Lang.T("Seus lembretes por assunto:") + "\n" + string.Join("\n", rows.ToArray())));
            }

            // 3. Delete: "apaga o lembrete do boleto"
            Match del = Regex.Match(raw, @"^(?:pode\s+|por\s+favor\s+)?(?:apag[ae]|remov[ae]|exclu[ai]|tir[ae]|cancel[ae]|esquec[ae])\s+(?:o\s+)?lembrete\s+(?:de\s+assunto\s+|por\s+assunto\s+)?(?:d[aeo]s?\s+|sobre\s+(?:o\s+|a\s+|os\s+|as\s+)?)?(.+?)[.!?]*$", RegexOptions.IgnoreCase);
            if (del.Success)
            {
                string target = CleanTopic(del.Groups[1].Value);
                CueItem removed = null;
                List<CueItem> cur = All;
                CueItem hit = cur.Find(delegate(CueItem x) { return SameTopic(x.Topic, target); });
                if (hit == null) return null; // leave regular time-reminder deletion untouched
                bool ok = Edit(delegate(List<CueItem> l)
                {
                    int idx = l.FindIndex(delegate(CueItem x) { return x.Id == hit.Id; });
                    if (idx >= 0) { removed = l[idx]; l.RemoveAt(idx); }
                });
                if (!ok || removed == null) return Mark(new Reply(Lang.T("Não consegui gravar. Tente de novo.")));
                return Mark(new Reply(Lang.T("Apaguei o lembrete sobre ") + removed.Topic + "."));
            }

            return null;
        }

        /// Checks if any saved topic matches the user's message and appends the reminder at most once per conversation.
        internal static void Attach(string text, Diary d, Reply r)
        {
            Reply skipped = handledReply;
            handledReply = null;
            if (r == null || r == skipped || string.IsNullOrEmpty(text)) return;

            List<CueItem> all = All;
            if (all.Count == 0) return;

            List<string> msgTokens = Talk.Words(text);
            if (msgTokens.Count == 0) return;

            string conv = ConvId(d);
            List<string> notes = new List<string>();
            lock (gate)
            {
                foreach (CueItem x in all)
                {
                    string key = conv + "\n" + x.Id;
                    if (shown.Contains(key)) continue;
                    if (!MatchesTopic(x.Topic, msgTokens)) continue;
                    shown.Add(key);
                    notes.Add(Lang.T("Lembrete sobre ") + x.Topic + ": " + x.Text + ".");
                }
            }
            if (notes.Count == 0) return;

            string tail = "\n\n" + string.Join("\n", notes.ToArray());
            if (r.Later != null)
            {
                Func<string> prev = r.Later;
                r.Later = delegate { return (prev() ?? "") + tail; };
            }
            else
            {
                r.Text = (r.Text ?? "") + tail;
            }
        }
    }
}
