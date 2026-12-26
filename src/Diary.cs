using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;

namespace Cerne
{
    public sealed class Jot { public string Text { get; set; } public string Time { get; set; } }
    public sealed class Item { public string Name { get; set; } public bool Done { get; set; } }
    public sealed class Spend { public decimal Value { get; set; } public string Title { get; set; } public string Group { get; set; } public string Time { get; set; } public bool Earned { get; set; } }
    /// Something somebody promised. Mine: the user did.
    public sealed class Pact { public string What { get; set; } public bool Mine { get; set; } public string Due { get; set; } public bool Done { get; set; } public string Time { get; set; } }
    public sealed class Alarm { public string Kind { get; set; } public string Text { get; set; } public string At { get; set; } } // timer, alarm or reminder
    public sealed class Line { public bool Mine { get; set; } public string Text { get; set; } public string Time { get; set; } }

    /// Everything the user told the assistant to keep. One file, only on this computer, written by the window and by the
    /// program near the clock, never by both at once.
    public sealed class Diary
    {
        public const string Name = "conversa.json"; const int Lines = 80;
        public List<Jot> Notes { get; set; } public List<Jot> Memories { get; set; } public List<Item> Shopping { get; set; } public List<Spend> Money { get; set; } public List<Pact> Pacts { get; set; } public List<Alarm> Alarms { get; set; } public List<Line> Talk { get; set; }
        public string City { get; set; } public decimal Budget { get; set; } public string Last { get; set; } // Last: the text of the alarm that rang most recently, so that it can be put off
        [ScriptIgnore] public bool Dirty;
        public Diary() { Repair(); }
        void Repair()
        {
            Notes = Clean(Notes); Memories = Clean(Memories); Shopping = Clean(Shopping); Money = Clean(Money); Pacts = Clean(Pacts); Alarms = Clean(Alarms); Talk = Clean(Talk); Alarms.RemoveAll(delegate(Alarm a) { return Store.Time(a.At) == DateTime.MinValue; }); if (Budget < 0) Budget = 0;
        }
        static List<T> Clean<T>(List<T> l) where T : class { if (l == null) return new List<T>(); l.RemoveAll(delegate(T x) { return x == null; }); return l; }

        public static Diary Parse(string json) { Diary d = new JavaScriptSerializer().Deserialize<Diary>(json) ?? new Diary(); d.Repair(); return d; }
        public string Json() { return new JavaScriptSerializer().Serialize(this); }
        public static Diary Load(string file)
        {
            try { if (File.Exists(file)) return Parse(File.ReadAllText(file)); } catch (IOException) { throw; } catch (Exception) { try { File.Copy(file, file + ".invalido", true); } catch (IOException) { } } return new Diary();
        }
        /// Reads, lets the caller change it and writes it back if it did. Returns what is on the disk now; false in saved when it could not be written.
        public static Diary Edit(string file, Action<Diary> change, out bool saved)
        {
            using (Mutex m = new Mutex(false, "Cerne.Diary"))
            {
                try { m.WaitOne(); } catch (AbandonedMutexException) { } try { Diary d = Load(file); change(d); saved = !d.Dirty || Store.Write(file, d.Json()); d.Dirty = false; return d; } finally { m.ReleaseMutex(); }
            }
        }
        public void Heard(bool mine, string text, DateTime now) { Line l = new Line(); l.Mine = mine; l.Text = text; l.Time = Store.Stamp(now); Talk.Add(l); if (Talk.Count > Lines) Talk.RemoveRange(0, Talk.Count - Lines); Dirty = true; }
        public Alarm Ring(string kind, string text, DateTime at) { Alarm a = new Alarm(); a.Kind = kind; a.Text = text ?? ""; a.At = Store.Stamp(at); Alarms.Add(a); Alarms.Sort(delegate(Alarm x, Alarm y) { return string.CompareOrdinal(x.At, y.At); }); Dirty = true; return a; }
        /// Takes out what has come due.
        public List<Alarm> Due(DateTime now) { List<Alarm> l = Alarms.FindAll(delegate(Alarm a) { return Store.Time(a.At) <= now; }); if (l.Count > 0) { Alarms.RemoveAll(delegate(Alarm a) { return l.Contains(a); }); Last = l[l.Count - 1].Text; Dirty = true; } return l; }
        public decimal Spent(string period, string group, DateTime now) { DateTime[] r = Purse.Range(period, now); decimal t = 0; foreach (Spend s in Money) { DateTime d = Store.Time(s.Time); if (!s.Earned && d >= r[0] && d < r[1] && (group == null || s.Group == group)) t += s.Value; } return t; }
        public List<Item> Missing { get { return Shopping.FindAll(delegate(Item i) { return !i.Done; }); } }
        public List<Pact> Open { get { return Pacts.FindAll(delegate(Pact p) { return !p.Done; }); } }
        /// Rings what has come due, noting it in the conversation. say: what to announce; rung: what was already announced, in case the
        /// disk refuses to forget it. Returns the seconds until the next one, or -1 when nothing is marked.
        public static double Check(string file, DateTime now, HashSet<string> rung, List<string> say)
        {
            if (!File.Exists(file)) return -1; bool saved; Diary d = Edit(file, delegate(Diary x) { foreach (Alarm a in x.Due(now)) { DateTime at = Store.Time(a.At); string t = Say(a) + ((now - at).TotalMinutes >= 2 ? " Era " + Clock.When(at, now) + "." : ""); x.Heard(false, t, now); if (rung.Add(a.At + a.Text)) say.Add(t); } }, out saved);
            return d.Alarms.Count == 0 ? -1 : Math.Max(.2, (Store.Time(d.Alarms[0].At) - now).TotalSeconds);
        }
        /// What an alarm says when it rings.
        public static string Say(Alarm a) { return a.Kind == "timer" ? a.Text == "" ? "Acabou o tempo do timer." : "Acabou o tempo: " + a.Text + "." : a.Kind == "alarm" ? a.Text == "" ? "Alarme das " + Store.Time(a.At).ToString("H:mm") + "." : "Alarme: " + a.Text + "." : a.Text + "."; }
    }

    /// Finding things by what they are about, tolerating plurals, conjugations and one wrong letter. No model: BM25, the
    /// classic measure of search engines, over the stems of the words.
    public static class Recall
    {
        const string Empty = "que com uma para pra por dos das nos nas aos pelo pela pelos pelas meu minha meus minhas seu sua seus suas ele ela eles elas isso isto aquilo esse essa este esta como mais mas foi sao era tem ter estao ser vai vou vem muito sobre qual quais quem onde quando porque nao sim pro num numa dele dela deles delas voce voces tudo nada algo algum alguma outro outra mesmo mesma tambem ainda depois antes agora hoje quantos quantas";
        static readonly string[] Ends = "amentos imentos amento imento acoes icoes acao icao mente ando endo indo aram eram iram ava iam ador edor idor ista ismo inha inho zinh oes aes ais eis ois is ns".Split(' ');
        public static string Stem(string w) { if (w.Length < 4) return w; foreach (string e in Ends) if (w.Length - e.Length >= 3 && w.EndsWith(e, StringComparison.Ordinal)) return w.Substring(0, w.Length - e.Length); if (w.EndsWith("s", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 1); return w.Length >= 4 && "aoe".IndexOf(w[w.Length - 1]) >= 0 ? w.Substring(0, w.Length - 1) : w; }
        public static List<string> Stems(string text) { List<string> l = new List<string>(); foreach (string w in Cerne.Talk.Words(text)) if (w.Length > 2 && !Cerne.Talk.In(w, Empty)) l.Add(Stem(w)); return l; }
        static bool Same(string a, string b) { return a == b || a.Length >= 5 && b.Length >= 5 && Cerne.Talk.Distance(a, b) <= 1; }
        /// 0 to 1: how much two sentences share.
        public static double Alike(string a, string b) { HashSet<string> x = new HashSet<string>(Stems(a)), y = new HashSet<string>(Stems(b)); if (x.Count == 0 || y.Count == 0) return 0; HashSet<string> all = new HashSet<string>(x); all.UnionWith(y); x.IntersectWith(y); return (double)x.Count / all.Count; }
        /// Positions of the texts that have to do with the question, the best first.
        public static List<int> Find(string question, IList<string> texts)
        {
            List<string> q = Stems(question); List<int> hits = new List<int>(); int n = texts.Count; if (q.Count == 0 || n == 0) return hits; List<List<string>> docs = new List<List<string>>(); double mean = 0; foreach (string t in texts) { List<string> d = Stems(t); docs.Add(d); mean += d.Count; } mean = Math.Max(1, mean / n); double[] score = new double[n];
            foreach (string w in new HashSet<string>(q)) { int with = 0; int[] times = new int[n]; for (int i = 0; i < n; i++) { foreach (string x in docs[i]) if (Same(x, w)) times[i]++; if (times[i] > 0) with++; } double rare = Math.Log(1 + (n - with + .5) / (with + .5)); for (int i = 0; i < n; i++) if (times[i] > 0) score[i] += rare * times[i] * 2.5 / (times[i] + 1.5 * (.25 + .75 * docs[i].Count / mean)); }
            for (int i = 0; i < n; i++) if (score[i] > 0) hits.Add(i); hits.Sort(delegate(int a, int b) { int c = score[b].CompareTo(score[a]); return c != 0 ? c : a.CompareTo(b); }); return hits;
        }
    }
}
