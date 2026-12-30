using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// One step as the person can read it afterwards.
    public sealed class Stride
    {
        public int N { get; set; } public string Say { get; set; } public string Why { get; set; } /* the words of the AI, or the rule of the program that decided; null when there was none */ public bool Rule { get; set; } public string Saw { get; set; } public string Act { get; set; } public string Asked { get; set; } public string Got { get; set; } public int Ms { get; set; } public int Times { get; set; }
        /// "now", "wait" for the person, "ok", "none" it was accepted and nothing changed, "fail", "skip" the program did not let it happen, "doubt" it wanted to end and something was missing, "stop".
        public string State { get; set; } internal long From; internal bool Loose; // Loose: the name of the thing is only known once it is found
        internal bool Open { get { return State == "now" || State == "wait"; } }
    }

    /// Everything that was done for one request, written down while it happens. What is secret never gets in here.
    public sealed class Journey
    {
        internal const int Most = 40; public string Id { get; set; } public string Request { get; set; } public string Now { get; set; } public string Wait { get; set; } /* the question that is open */ public List<string> Ahead { get; set; } /* the steps already known that come next */ public List<Stride> Steps { get; set; } public int Cut { get; set; } /* how many of the first steps no longer fit */
        public string End { get; set; } /* null while it works; "ok", "fail", "stop", "ask" when it stopped for lack of an answer */ public string Said { get; set; } public string Proof { get; set; } public int Ms { get; set; } public int At { get; set; } // At: the clock of Windows when this was written, so that whoever reads it can go on counting
        /// The result was seen on the screen and nothing went wrong on the way.
        internal bool Proven { get { return End == "ok" && !string.IsNullOrEmpty(Proof) && Cut == 0 && !Steps.Exists(delegate(Stride s) { return s.State == "fail" || s.State == "doubt" || s.State == "skip" || s.State == "stop"; }); } }
        readonly object gate = new object(); readonly HashSet<string> secrets = new HashSet<string>(); int version, last; internal Func<long> Clock = delegate { return 0; }; internal Action Saving = delegate { }; /* called before what comes next can have any effect */ internal int Version { get { return Thread.VolatileRead(ref version); } }
        public Journey() { Id = Guid.NewGuid().ToString("N").Substring(0, 12); Steps = new List<Stride>(); }

        // ---- what may not be written
        const string Words = @"c[oó]digo|pin|senha|code|password|passcode|token|cvv|cvc";
        /// From now on this never shows, and it goes away from what was already written.
        internal void Secret(string text)
        {
            if (string.IsNullOrEmpty(text)) return; lock (gate) { string t = text.Trim(); if (t.Length > 2) secrets.Add(t); foreach (Match m in Regex.Matches(t, @"\d(?:[ -]?\d){2,}")) secrets.Add(m.Value); foreach (Stride s in Steps) { s.Say = Hide(s.Say, 100); s.Why = Hide(s.Why, 200); s.Saw = Hide(s.Saw, 160); s.Act = Hide(s.Act, 200); s.Asked = Hide(s.Asked, 240); s.Got = Hide(s.Got, 240); } Request = Hide(Request, 300); Now = Hide(Now, 100); Wait = Hide(Wait, 240); version++; }
        }
        internal string Hide(string s, int most)
        {
            if (string.IsNullOrEmpty(s)) return null; s = Secrets.Cover(s); List<string> l = new List<string>(secrets); l.Sort(delegate(string a, string b) { return b.Length.CompareTo(a.Length); }); foreach (string x in l) s = Regex.Replace(s, Regex.Escape(x), "••••", RegexOptions.IgnoreCase); s = Regex.Replace(s, @"\d(?:[ .-]?\d){12,18}", "••••"); /* a card */
            s = Regex.Replace(s, @"\b((?:" + Words + @")\b(?:\s*[:=]\s*|\s+(?:é|e|is)\s+)[""“]?)(?!você\b|sua?\b|your?\b)[^\s""”,;]+", "$1••••", RegexOptions.IgnoreCase); if (Regex.IsMatch(s, @"\b(?:" + Words + @"|c[oó]digos|verifica\w+|verification)\b", RegexOptions.IgnoreCase)) s = Regex.Replace(s, @"\d(?:[ -]?\d){2,}", "••••"); return Spot.Short(s, most);
        }
        /// What is secret in the request itself has to be known before the first step.
        internal void Asks(string request)
        {
            foreach (Match m in Regex.Matches(request ?? "", @"\b(?:" + Words + @")\b[^\d\n]{0,24}(\d{3,8})\b", RegexOptions.IgnoreCase)) Secret(m.Groups[1].Value); foreach (Match m in Regex.Matches(request ?? "", @"\b(?:" + Words + @")\b(?:\s*[:=]\s*|\s+(?:é|is)\s+)[""“]?([^\s""”,;]{3,})", RegexOptions.IgnoreCase)) Secret(m.Groups[1].Value); lock (gate) { Request = Hide(request, 300); version++; }
        }

        // ---- while it happens
        Stride Last { get { return Steps.FindLast(delegate(Stride s) { return s.Open; }); } }
        void Put(Stride s) { s.N = ++last; s.Times = 1; Steps.Add(s); if (Steps.Count > Most) { Steps.RemoveAt(0); Cut++; } version++; }
        internal Stride Begin(string say, string why, bool rule, string saw) { lock (gate) { Stride s = new Stride { State = "now", Say = Hide(say, 100), Why = Hide(why, 200), Rule = rule, Saw = Hide(saw, 160), From = Clock() }; Now = s.Say; Put(s); Saving(); return s; } }
        /// The sentence of this second.
        internal void Doing(string say) { lock (gate) { string t = Hide(say, 100); Stride s = Last; if (s != null && s.Loose) { s.Loose = false; s.Say = t; version++; } if (t != Now) { Now = t; version++; } } }
        internal string Reason { get { lock (gate) { Stride s = Last; return s == null ? null : s.Why; } } }
        /// bad: what went wrong, null when it worked. act: what was really done, only given when it was.
        internal void Ended(Stride s, string bad, string act)
        {
            lock (gate)
            {
                if (!s.Open) return; s.State = bad == null ? "ok" : "fail"; if (bad != null) s.Got = Hide(Inner.Say(bad), 240); s.Act = Hide(act, 200); s.Ms = (int)(Clock() - s.From); int i = Steps.IndexOf(s); Stride was = i > 0 ? Steps[i - 1] : null;
                if (was != null && !was.Open && was.Asked == null && s.Asked == null && was.Say == s.Say && was.Act == s.Act && (was.State == s.State || was.State == "none" && s.State == "ok")) { was.Times++; was.Ms += s.Ms; was.Got = s.Got; was.Why = s.Why; was.Rule = s.Rule; was.Saw = s.Saw; was.State = s.State; Steps.RemoveAt(i); } version++; Saving();
            }
        }
        internal void Halt(Stride s) { lock (gate) { if (!s.Open) return; s.State = "stop"; s.Ms = (int)(Clock() - s.From); version++; } }
        /// Something that was chosen and not carried out.
        internal void Skip(string state, string say, string why, bool rule, string got) { lock (gate) { Stride was = Steps.Count == 0 ? null : Steps[Steps.Count - 1], s = new Stride { State = state, Say = Hide(say, 100), Why = Hide(why, 200), Rule = rule, Got = Hide(Inner.Say(got), 240) }; if (was != null && was.State == state && was.Say == s.Say && was.Got == s.Got) { was.Times++; version++; } else Put(s); } }
        /// What the last step really changed on the screen, which is only known after looking again.
        internal void Caused(string got)
        {
            if (string.IsNullOrEmpty(got)) return; if (got.StartsWith("deu certo: ")) got = got.Substring(11); if (got.StartsWith("copiou o texto")) got = Lang.T("copiou o texto"); /* what was copied is of the person */ lock (gate) { Stride s = Steps.Count == 0 ? null : Steps[Steps.Count - 1]; if (s == null || s.State != "ok" || s.Asked != null && s.Act == null) return; string t = Hide(Inner.Cause(got), 240); if (s.Got == t) return; s.Got = t; if (got.StartsWith("nada mudou") || got.StartsWith("nada foi copiado")) s.State = "none"; version++; }
        }
        /// A yes or no in the middle of a step, or before one.
        internal void Waits(string q) { lock (gate) { Stride s = Last; if (s == null) s = Begin(Lang.T("Pedindo o seu ok"), Lang.T("Este passo só acontece se você deixar."), true, null); s.State = "wait"; s.Asked = Wait = Hide(q, 240); version++; } }
        internal void Allowed(bool yes) { lock (gate) { Wait = null; Stride s = Last; if (s == null) return; bool alone = s.Say == Hide(Lang.T("Pedindo o seu ok"), 100); s.State = "now"; s.Asked += yes ? Lang.T(" Você deixou.") : Lang.T(" Fiquei sem o seu ok."); if (alone) Ended(s, yes ? null : Lang.T("Fiquei sem o seu ok."), null); version++; Saving(); } }
        internal Stride Questions(string q) { lock (gate) { Stride s = Begin(Lang.T("Perguntando a você"), Lang.T("Falta uma informação que só você tem."), true, null); s.State = "wait"; s.Asked = Wait = Hide(q, 240); return s; } }
        internal void Told(Stride s, string q, string a) { if (Which.Secret(q, a)) Secret(a); lock (gate) { Wait = null; bool none = string.IsNullOrEmpty((a ?? "").Trim()); if (!s.Open) return; if (!none) s.Got = Hide(Lang.T("Você respondeu: ") + Which.Veil(q, a), 240); Ended(s, none ? Lang.T("Fiquei sem a sua resposta.") : null, null); } }
        internal void Next(List<string> l) { lock (gate) { Ahead = l == null || l.Count == 0 ? null : l.ConvertAll<string>(delegate(string s) { return Hide(s, 60); }); version++; } }
        /// end: "ok", "fail", "stop" or "ask". read: a line that is on the screen and shows the result.
        internal void Finish(string end, string said, string read)
        {
            lock (gate) { foreach (Stride s in Steps) if (s.Open) { s.State = "stop"; s.Ms = (int)(Clock() - s.From); } End = end; Said = Hide(said, 300); Now = Wait = null; Ahead = null; Ms = (int)Clock(); Stride l = Steps.Count == 0 ? null : Steps[Steps.Count - 1]; Proof = end != "ok" ? null : l != null && l.State == "ok" && l.Got != null && (l.Asked == null || l.Act != null) ? l.Got : Hide(read, 160); version++; }
        }

        /// The last word, when the bar knows better why it stopped.
        internal void Told_(string say) { lock (gate) { if (End == null) End = "fail"; Said = Hide(say, 300); version++; } }

        // ---- in words
        /// What a step is called before it happens.
        internal static string Name(Step s) { return s.Verb == "escolher" ? Lang.T("Escolhendo a conta") : s.Verb == "perguntar" ? Lang.T("Perguntando a você") : s.Say(null); }
        /// Exactly what was done, whole. hush: a code went by in this task, or there is a password field on the screen, so nothing that was typed is written.
        internal static string Did(Step s, bool hush)
        {
            switch (s.Verb) { case "escrever": return Lang.T("Escrevi “") + (hush || Regex.IsMatch(Talk.Plain(s.Text ?? ""), @"\b(?:senha|password|passcode|pin|cvv|codigo|token)\b") ? "••••" : Which.Veil(s.Target, s.Text ?? "")) + "”" + (s.Target == "" ? "" : Lang.T(" em ") + s.Target); case "abrir": return Lang.T("Abri ") + s.Target; case "tecla": return Lang.T("Apertei ") + s.Target; case "ponto": return Lang.T("Cliquei no ponto ") + s.Target; case "rolar": return Lang.T("Rolei: ") + s.Target; case "clicar": case "duplo": case "direito": return s.Target == "" ? null : (s.Verb == "clicar" ? Lang.T("Cliquei em ") : s.Verb == "duplo" ? Lang.T("Dei dois cliques em ") : Lang.T("Cliquei com o botão direito em ")) + s.Target; default: return null; }
        }
        internal static string Lasted(int ms) { return ms < 10000 ? (Math.Max(0, ms) / 1000.0).ToString("0.0", Lang.Culture) + " s" : ms < 60000 ? ms / 1000 + " s" : ms / 60000 + " min " + ms / 1000 % 60 + " s"; }
        /// Of the steps, those that did not do what they were for.
        internal int Bad { get { int n = 0; foreach (Stride s in Steps) if (s.State == "fail" || s.State == "none" || s.State == "skip" || s.State == "doubt") n += s.Times; return n; } }
        internal string Json() { lock (gate) { if (End == null) Ms = (int)Clock(); At = Environment.TickCount; foreach (Stride s in Steps) if (s.Open) s.Ms = (int)(Clock() - s.From); return Store.Js().Serialize(this); } }
        internal static Journey Parse(string json) { try { Journey j = Store.Js().Deserialize<Journey>(json); return Fine(j) ? j : null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        internal static bool Fine(Journey j) { if (j == null || string.IsNullOrEmpty(j.Id) || j.Steps == null) return false; j.Steps.RemoveAll(delegate(Stride s) { return s == null || string.IsNullOrEmpty(s.Say); }); return true; }
    }

    /// Where the steps are kept: the ones of the last requests in one file, and the request of this moment in another, only while somebody is looking at it.
    public static class Journal
    {
        internal const string Name = "passos.json", Live = "passos-agora.json"; internal const int Most = 30, Size = 400000;
        static void Locked(Action a) { using (Mutex m = new Mutex(false, "BoxBox.Steps")) { try { m.WaitOne(); } catch (AbandonedMutexException) { } try { a(); } finally { m.ReleaseMutex(); } } }
        public static List<Journey> Load(string folder)
        {
            string f = Path.Combine(folder, Name); try { if (!File.Exists(f)) return new List<Journey>(); List<Journey> l = Store.Js().Deserialize<List<Journey>>(Store.Text(f)) ?? new List<Journey>(); l.RemoveAll(delegate(Journey j) { return !Journey.Fine(j); }); return l; } catch (IOException) { } /* it was already waited for, and what did not open is not written over */ catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new List<Journey>();
        }
        static bool Save(string folder, List<Journey> l)
        {
            if (l.Count > Most) l.RemoveRange(0, l.Count - Most); List<string> parts = l.ConvertAll<string>(delegate(Journey j) { return Store.Js().Serialize(j); }); int all = 2; int from = parts.Count; while (from > 0 && (all += parts[from - 1].Length + 1) <= Size) from--; return Store.Write(Path.Combine(folder, Name), "[" + string.Join(",", parts.GetRange(from, parts.Count - from).ToArray()) + "]");
        }
        /// One more finished request. false when there is nothing to keep or the disk did not take it.
        public static bool Keep(string folder, Journey j) { if (j.Steps.Count == 0) return false; bool ok = false; Journey copy = Journey.Parse(j.Json()); if (copy == null) return false; Locked(delegate { List<Journey> l = Load(folder); l.RemoveAll(delegate(Journey x) { return x.Id == j.Id; }); l.Add(copy); ok = Save(folder, l); }); return ok; }
        /// What the person erased from the conversation goes away from here too.
        public static void Drop(string folder, ICollection<string> ids) { if (ids.Count == 0 || !File.Exists(Path.Combine(folder, Name))) return; Locked(delegate { List<Journey> l = Load(folder); if (l.RemoveAll(delegate(Journey j) { return ids.Contains(j.Id); }) > 0) Save(folder, l); }); }
        internal static Journey Reading(string folder) { try { string f = Path.Combine(folder, Live); return File.Exists(f) ? Journey.Parse(Crypt.Text(f)) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        internal static void Gone(string folder) { try { File.Delete(Path.Combine(folder, Live)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// Writes down the request of this moment twice a second, and only when something changed and the conversation is on the screen.
    sealed class Scribe : IDisposable
    {
        readonly Timer timer; readonly object gate = new object(); readonly string folder; readonly Journey journey; readonly Func<bool> watched; int wrote = -1; bool over; readonly object middle = new object(); /* apart from the other, because it is taken with the journey already held */
        public Scribe(string folder, Journey j, Func<bool> watched) { this.folder = folder; journey = j; this.watched = watched; Journal.Gone(folder); Save(); j.Saving = Save; timer = new Timer(delegate { Look(); }, null, 500, 500); }
        internal void Look() { if (!System.Threading.Monitor.TryEnter(gate)) return; try { int v = journey.Version; if (over || v == wrote || !watched()) return; if (Store.Write(Path.Combine(folder, Journal.Live), journey.Json())) wrote = v; } finally { System.Threading.Monitor.Exit(gate); } }
        /// Every step reaches the disk before it is done, so that a program that closes in the middle knows where it was.
        void Save() { lock (middle) if (!over) Store.Write(Path.Combine(folder, Midst.Name), journey.Json(), false); }
        public void Dispose() { timer.Dispose(); lock (gate) { lock (middle) { over = true; if (!Midst.Leaving) Midst.Gone(folder); } Journal.Gone(folder); } }
    }
}
