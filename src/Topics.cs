using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// One conversation about one thing. Its lines are in the diary, and the older ones in the file of old conversations.
    public sealed class Topic
    {
        public string Id { get; set; } public string Name { get; set; } public string Time { get; set; } public int Count { get; set; } public bool Named { get; set; } public List<string> About { get; set; } // Named: by the user or by the AI, and not only cut from the first sentence; About: what it talks of, to know when it comes back
        public Topic() { About = new List<string>(); }
        public const string Day = "dia", New = "nova"; const int Most = 40, Words = 60;
        public static string Title(Diary d, string id) { if (id == null || id == Day) return Lang.T("Dia a dia"); Topic t = Get(d, id); return t == null ? Lang.T("Conversa") : t.Name; }
        public static Topic Get(Diary d, string id) { return d.Topics.Find(delegate(Topic t) { return t.Id == id; }); }
        /// Where the last thing the user said is.
        public static string Now(Diary d) { for (int i = d.Talk.Count - 1; i >= 0; i--) if (d.Talk[i].Mine) return d.Talk[i].Topic ?? Day; return Day; }

        const string Joins = @"^(?:e|mas|ai|entao|agora|tambem|tb|isso|esse|essa|este|esta|desse|dessa|nesse|nessa|ele|ela|eles|elas|dele|dela|sim|nao|ok|certo|beleza|pode|pode ser|faz|faca|continua|continue|segue|de novo|outra vez|outro|outra|mais|menos|melhor|troca|muda|tira|poe|coloca|and|but|so|then|also|it|that|this|he|she|they|yes|no|again)\b";
        const string Starts = @"^(?:(?:oi|ei|opa|por favor|box box|entao|agora)[, ]+)*(?:qual|quais|quem|quando|quanto|quantos|quantas|onde|como|por ?que|o que|oq|me (?:ajuda|explica|diz|fala|conta|mostra)|preciso|quero|queria|escreve|escreva|cria|crie|faz um|faz uma|faca um|faca uma|monta|pesquisa|pesquise|procura|resume|traduz|planeja|what|who|when|where|how|why|which|help me|i need|i want|write|make|create|search)\b";
        /// The conversation a new sentence belongs to. Joining by mistake bothers less than breaking one in two, so it only starts another when the sentence is clearly a fresh request about something else.
        /// quick: it was answered by a rule, like the time or a reminder, and does not deserve a conversation of its own.
        public static string Place(Diary d, string text, DateTime now, bool quick)
        {
            string into = d.Into; d.Into = null; if (into != null && into != New && (into == Day || Get(d, into) != null)) return into; if (into == New) return Make(d, text, now).Id;
            Line mine = d.Talk.FindLast(delegate(Line l) { return l.Mine; }), end = d.Talk.Count == 0 ? null : d.Talk[d.Talk.Count - 1]; string last = mine == null ? Day : mine.Topic ?? Day; double gap = end == null || mine == null ? 1e6 : Math.Max(0, (now - Store.Time(end.Time)).TotalMinutes); if (quick) return gap < 3 ? last : Day;
            string p = Talk.Plain(text ?? "").Trim(); List<string> says = Recall.Stems(text ?? ""); bool goes = Regex.IsMatch(p, Joins) || says.Count == 0; Topic cur = Get(d, last); int near = cur == null ? 0 : Common(says, cur.About); if (gap < 15 && last != Day && (goes || end != null && !end.Mine && (end.Text ?? "").TrimEnd().EndsWith("?") || near > 0)) return last; bool fresh = Regex.IsMatch(p, Starts) || Reflex.Acts(text ?? "");
            Topic best = null; int top = 0; foreach (Topic t in d.Topics) { int c = Common(says, t.About); double days = (now - Store.Time(t.Time)).TotalDays; if (c < (days < 1 ? Math.Min(2, says.Count) : 2) || c * 3 < says.Count || days > 60) continue; if (c > top || c == top && best != null && string.CompareOrdinal(t.Time, best.Time) > 0) { top = c; best = t; } }
            if (best != null) return best.Id; if (gap < 15 && last != Day && !fresh) return last; if (says.Count == 0 || says.Count < 2 && !fresh) return gap < 15 ? last : Day; return Make(d, text, now).Id;
        }
        static int Common(List<string> a, List<string> b) { int n = 0; foreach (string x in new HashSet<string>(a)) if (b.Contains(x)) n++; return n; }
        static Topic Make(Diary d, string text, DateTime now)
        {
            // One question asked days ago and never touched again does not take a place in the list. What was said stays in the old conversations.
            d.Topics.RemoveAll(delegate(Topic x) { return x.Count <= 2 && (now - Store.Time(x.Time)).TotalDays > 2; }); Topic t = new Topic(); t.Id = Guid.NewGuid().ToString("N").Substring(0, 8); t.Name = Cut(text); t.Time = Store.Stamp(now); d.Topics.Add(t); if (d.Topics.Count > Most) { d.Topics.Sort(delegate(Topic a, Topic b) { return string.CompareOrdinal(a.Time, b.Time); }); d.Topics.RemoveRange(0, d.Topics.Count - Most); } d.Dirty = true; return t;
        }
        /// A line was said in it.
        public static void Said(Diary d, string id, string text, DateTime now)
        {
            Topic t = Get(d, id); if (t == null) return; t.Count++; t.Time = Store.Stamp(now); foreach (string s in Recall.Stems(text ?? "")) if (s.Length > 2 && !Regex.IsMatch(s, @"^\d+$") && !t.About.Contains(s)) t.About.Add(s); if (t.About.Count > Words) t.About.RemoveRange(Words / 2, t.About.Count - Words); // the first words say what it is about, and the last ones where it went
        }
        const string Fill = @"^(?:(?:oi|ei|opa|por favor|pfv|box|cara|mano|entao|agora|e|ai|voce|vc|eu|me|pode|poderia|consegue|preciso|quero|queria|gostaria|ajuda|ajude|ajudar|a|o|as|os|de|do|da|que|um|uma|pra|para|mim|no|na|abre|abra|abrir|pesquisa|pesquise|pesquisar|procura|procure|busca|busque|faz|faca|fazer|cria|crie|criar|escreve|escreva|monta|monte|explica|explique|diz|diga|fala|fale|mostra|mostre|acessa|acesse|entra|entre|please|can|you|the|open|search|for|help|to|i|want|need|make|create|write|tell|show)\s+)+";
        /// A name cut from the first sentence, for while there is no better one.
        internal static string Cut(string text)
        {
            string s = Regex.Replace(text ?? "", @"\s+", " ").Trim(), p = Talk.Plain(s); s = Regex.Split(s, @"(?<=.{12})[.!?,;:\n]")[0]; Match m = Regex.Match(p, Fill); if (p.Length == Regex.Replace(text ?? "", @"\s+", " ").Trim().Length && m.Success && m.Length < s.Length - 3) s = s.Substring(m.Length); string[] w = s.Split(' '); string got = ""; foreach (string x in w) { if ((got + " " + x).Length > 34) break; got = (got + " " + x).Trim(); } if (got == "") got = s.Length > 34 ? s.Substring(0, 33) + "…" : s; got = Regex.Replace(got, @"\s+(?:e|de|do|da|dos|das|a|o|as|os|que|para|pra|com|em|no|na|um|uma|the|of|to|and|for|in|with)$", "", RegexOptions.IgnoreCase).Trim(' ', ',', '.', '?', '!', ':'); return got == "" ? Lang.T("Conversa") : Talk.Upper(got);
        }
        /// The lines of one, in order, with the ones that are already in the file when they are asked for.
        public static List<Line> Lines(Diary d, string id, string folder)
        {
            Predicate<Line> its = delegate(Line l) { return (l.Topic ?? Day) == id; }; List<Line> now = d.Talk.FindAll(its); Topic t = Get(d, id); if (folder == null || t == null || t.Count <= now.Count) return now; List<Line> old = Past.Load(folder).FindAll(its); if (old.Count > 200) old.RemoveRange(0, old.Count - 200); old.AddRange(now); return old;
        }
        /// Out of the screen and out of the file: erasing is erasing.
        public static void Erase(Diary d, string id, string folder) { d.Talk.RemoveAll(delegate(Line l) { return (l.Topic ?? Day) == id; }); d.Topics.RemoveAll(delegate(Topic t) { return t.Id == id; }); if (d.Deed != null) d.Deed = null; d.Dirty = true; if (folder != null) Past.Drop(folder, id); }
        /// Two that are the same thing become one.
        public static void Merge(Diary d, string from, string to)
        {
            Topic a = Get(d, from), b = Get(d, to); if (from == to || a == null || to != Day && b == null) return; foreach (Line l in d.Talk) if (l.Topic == from) l.Topic = to; if (b != null) { b.Count += a.Count; foreach (string s in a.About) if (!b.About.Contains(s) && b.About.Count < Words) b.About.Add(s); if (string.CompareOrdinal(a.Time, b.Time) > 0) b.Time = a.Time; } d.Topics.Remove(a); d.Dirty = true;
        }
        /// Gives a short name to the one that is still called by its first sentence. One at a time, and only after there is an answer.
        public static void Baptize(Around a)
        {
            if (!Ai.Ready || a.Read == null) return; Diary d = a.Read(); if (d.Setup.Mode == "saver") return; Topic t = d.Topics.FindLast(delegate(Topic x) { return !x.Named && x.Count >= 2; }); if (t == null) return; string id = t.Id, talk = ""; foreach (Line l in Lines(d, id, null)) if (talk.Length < 900) talk += (l.Mine ? "pessoa: " : "assistente: ") + Spot.Short(l.Text, 200) + "\n"; if (talk == "") return;
            string name = Regex.Replace(Ai.Name(talk), @"[\r\n""“”.]+", " ").Trim(); a.Edit(delegate(Diary x) { Topic y = Get(x, id); if (y == null || y.Named) return; y.Named = true; if (name.Length > 2 && name.Length <= 40 && name.Split(' ').Length <= 6) y.Name = Talk.Upper(name); x.Dirty = true; });
        }
    }
}
