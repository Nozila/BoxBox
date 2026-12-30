using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Which rules had something to say, and how it goes without one of them. Only the build of the replay calls it: tools/repeticao/instrumenta.py puts it around the rules.
    internal static class Tracer
    {
        internal static string Off; internal static string[] Group; /* names turned off together; "Class.*" is all of it */ internal static readonly HashSet<string> Fired = new HashSet<string>(); internal static readonly Dictionary<string, long[]> Spent = new Dictionary<string, long[]>();
        static bool Out(string name) { return name == Off || Group != null && Array.Exists(Group, delegate(string g) { return g == name || g.EndsWith("*") && name.StartsWith(g.Substring(0, g.Length - 1), StringComparison.Ordinal); }); }
        /// What each rule took, with the ones it calls inside it.
        internal static void Cost(string name, long from) { long t = System.Diagnostics.Stopwatch.GetTimestamp() - from; lock (Spent) { long[] s; if (!Spent.TryGetValue(name, out s)) Spent[name] = s = new long[2]; s[0] += t; s[1]++; } }
        internal static string Go(string name, string v) { if (v == null) return null; if (Out(name)) return null; lock (Fired) Fired.Add(name); return v; }
        internal static bool Go(string name, bool v) { if (!v || Out(name)) return false; lock (Fired) Fired.Add(name); return true; }
        internal static bool? Go(string name, bool? v) { if (v == null || Out(name)) return null; lock (Fired) Fired.Add(name); return v; }
    }
    static partial class Tests
    {
        /// The requests of the lists that were already used, answered with what the real model said when it was measured, by the screen it was on. No model and no graphics card: it says what the rules do with those answers, and where there is no answer kept it says so instead of guessing.
        sealed class Taped_
        {
            sealed class Said { public int Ms; public string Text; }
            readonly Dictionary<string, List<Said>> all = new Dictionary<string, List<Said>>(); readonly Dictionary<string, int> visits = new Dictionary<string, int>(); internal World On; internal int Turn, Looks, Asks, Blank; internal double Ms; internal bool Lost; internal Action Halt = delegate { };
            internal Taped_(string file)
            {
                using (FileStream f = File.OpenRead(file)) using (GZipStream z = new GZipStream(f, CompressionMode.Decompress)) using (StreamReader r = new StreamReader(z, Encoding.UTF8)) for (string l = r.ReadLine(); l != null; l = r.ReadLine()) { string[] p = l.Split('\t'); if (p.Length != 7) continue; string key = Key(p[1], p[2], p[3]); List<Said> s; if (!all.TryGetValue(key, out s)) all[key] = s = new List<Said>(); s.Add(new Said { Ms = int.Parse(p[4]), Text = p[6] }); }
            }
            static string Key(string request, string room, string kind) { return request + "\n" + (kind == "english,verb" ? "" : room) + "\n" + kind; }
            internal void Begin(World w, int turn) { On = w; Turn = turn; Looks = Asks = Blank = 0; Ms = 0; Lost = false; visits.Clear(); }
            void Spend(int ms) { Ms += ms; if (Ms > 60000) Halt(); }
            Said Next(string kind, Predicate<string> fits)
            {
                string key = Key(On.Request, On.At, kind); List<Said> l; if (!all.TryGetValue(key, out l)) return null; int n; visits.TryGetValue(key, out n); visits[key] = n + 1; for (int i = 0; i < l.Count; i++) { Said s = l[(Turn + n + i) % l.Count]; if (fits == null || fits(s.Text)) return s; } return null;
            }
            internal string Look(List<object> messages) { lock (all) { Looks++; Said s = Next("olha", null); if (s == null) { Lost = true; Halt(); throw new AiError(-2); } Spend(s.Ms); return Regex.Replace(s.Text, @"</think> ?", "</think>\n").Replace("  <tool_call>", "\n<tool_call>"); } }
            internal string Think(string system, string user, string shape)
            {
                if (!Inquiry.Fills(system)) throw new AiError(-2); lock (all)
                {
                    Asks++; Spend(1500); Dictionary<string, string[]> asks = new Dictionary<string, string[]>(); foreach (string p in Regex.Split(shape, @",(?=[a-z0-9]+:(?:string|boolean|integer|number))")) { string[] x = p.Split(new char[] { ':' }, 3); asks[x[0]] = x.Length > 2 && x[2].IndexOf('/') >= 0 ? x[2].Split('/') : null; } List<string> names = new List<string>(asks.Keys); names.Sort(string.CompareOrdinal); Said s = Next(string.Join(",", names.ToArray()), delegate(string t) { try { Dictionary<string, object> r = Ai.Json(t); foreach (KeyValuePair<string, string[]> a in asks) if (a.Value != null && Array.IndexOf(a.Value, Ai.Str(r, a.Key)) < 0) return false; return true; } catch (AiError) { return false; } }); if (s == null) { Blank++; throw new AiError(-2); } return s.Text;
                }
            }
        }
        static void Replay_()
        {
            string file = Environment.GetEnvironmentVariable("BOXBOX_TESTE_GRAVADO"), lists = Environment.GetEnvironmentVariable("BOXBOX_TESTE_LISTAS"), from = Environment.GetEnvironmentVariable("BOXBOX_TESTE_PASTA") ?? "src"; int times; if (!int.TryParse(Environment.GetEnvironmentVariable("BOXBOX_TESTE_VEZES"), out times)) times = 3; bool each = Environment.GetEnvironmentVariable("BOXBOX_TESTE_UMA_A_UMA") == "1", talk = Environment.GetEnvironmentVariable("BOXBOX_TESTE_PASSOS") == "1"; if (file == null || lists == null) { log.Add("      faltou a gravação ou as listas"); return; }
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Ai.Use(dir); Func<List<string[]>> had = Apps.Source; Func<string, string> search = Runner.Search; Func<List<object>, string> looks = Native.Ask; Func<string, string, string, string> think = Inquiry.Think; Func<bool> holds = Ai.Holds; Taped_ tape = new Taped_(file); World.Quick = true; int kept = Regex.CacheSize, room; if (int.TryParse(Environment.GetEnvironmentVariable("BOXBOX_TESTE_CACHE"), out room)) Regex.CacheSize = room; List<string[]> groups = new List<string[]>(); string sets = Environment.GetEnvironmentVariable("BOXBOX_TESTE_GRUPOS"); if (sets != null) foreach (string l in File.ReadAllLines(sets)) if (l != "" && l[0] != '#') groups.Add(new string[] { l.Split(':')[0], l.Substring(l.IndexOf(':') + 1).Trim() }); try
            {
                Thinker.Edit(delegate(Thinker t) { t.Use = Motor.Id; t.Models[Motor.Id] = "mage-4b"; }); Ai.Holds = delegate { return true; }; Apps.Source = delegate { return new List<string[]> { new string[] { "Discord", "discord" }, new string[] { "Paint", "mspaint" }, new string[] { "Excel", "excel" }, new string[] { "Steam", "steam" }, new string[] { "Spotify", "spotify" }, new string[] { "Word", "winword" }, new string[] { "Firefox", "firefox" }, new string[] { "Calculadora", "calculatorapp" } }; }; Apps.Forget(); Runner.Search = delegate { return ""; }; Native.Ask = tape.Look; Inquiry.Think = tape.Think; if (!Native.Fits()) { Check("o modelo da gravação é dos que olham a tela", false); return; }
                if (Environment.GetEnvironmentVariable("BOXBOX_TESTE_CUSTO") == "1") { Clocked_(tape, lists, from); return; }
                foreach (string n in lists.Split(','))
                {
                    string[] text = File.ReadAllLines(Path.Combine(from, "laboratorio-" + n + ".txt")); int count = World.Load(text).Count; for (int i = 0; i < count; i++) for (int turn = 0; turn < times; turn++)
                    {
                        Tracer.Off = null; Tracer.Group = null; lock (Tracer.Fired) Tracer.Fired.Clear(); string got = Played_(tape, World.Load(text)[i], turn, talk), rules; lock (Tracer.Fired) { List<string> l = new List<string>(Tracer.Fired); l.Sort(string.CompareOrdinal); rules = string.Join(" ", l.ToArray()); } log.Add("R|" + n + "|" + i + "|" + turn + "|" + got + "|" + rules); foreach (string[] g in groups) { Tracer.Group = g[1].Split(' '); log.Add("G|" + g[0] + "|" + n + "|" + i + "|" + turn + "|" + Played_(tape, World.Load(text)[i], turn, false)); } Tracer.Group = null; if (!each || turn > 0 || got.StartsWith("SEM")) continue;
                        foreach (string rule in rules.Split(' ')) { if (rule == "") continue; Tracer.Off = rule; string bare = Played_(tape, World.Load(text)[i], turn, false); if (bare.Split('|')[0] != got.Split('|')[0]) log.Add("A|" + n + "|" + i + "|" + rule + "|" + got.Split('|')[0] + "|" + bare); } Tracer.Off = null;
                    }
                }
            }
            finally { Regex.CacheSize = kept; Tracer.Group = null; Tracer.Off = null; World.Quick = false; Runner.Search = search; Native.Ask = looks; Inquiry.Think = think; Ai.Holds = holds; Apps.Source = had; Apps.Forget(); Wipe(dir); }
        }
        /// The processor time of everything around the model: once to warm up, then the same requests twice with the clock on. In a process of its own, with nothing else running in it.
        static void Clocked_(Taped_ tape, string lists, string from)
        {
            double ms = 0; int looks = 0, acts = 0, all = 0; for (int pass = 0; pass < 3; pass++)
            {
                System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess(); TimeSpan was = me.TotalProcessorTime; if (pass == 1) lock (Tracer.Spent) Tracer.Spent.Clear(); foreach (string n in lists.Split(',')) { string[] text = File.ReadAllLines(Path.Combine(from, "laboratorio-" + n + ".txt")); int count = World.Load(text).Count; for (int i = 0; i < count; i++) { World w = World.Load(text)[i]; Played_(tape, w, pass, false); if (pass == 0) continue; looks += tape.Looks; acts += w.Acts; all++; } }
                me.Refresh(); if (pass > 0) ms += (me.TotalProcessorTime - was).TotalMilliseconds;
            }
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture; log.Add("C|" + Regex.CacheSize + "|" + all + "|" + looks + "|" + acts + "|" + ms.ToString("0", c)); List<KeyValuePair<string, long[]>> l = new List<KeyValuePair<string, long[]>>(Tracer.Spent); l.Sort(delegate(KeyValuePair<string, long[]> a, KeyValuePair<string, long[]> b) { return b.Value[0].CompareTo(a.Value[0]); }); for (int i = 0; i < l.Count && i < 25; i++) log.Add("T|" + l[i].Key + "|" + (l[i].Value[0] * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0", c) + "|" + l[i].Value[1]);
        }
        /// Result, seconds the model would have taken, looks, questions, the screen where it ended, the request and what it said.
        static string Played_(Taped_ tape, World w, int turn, bool talk)
        {
            tape.Begin(w, turn); bool good = false; string say; Runner r = new Runner(w, w.Request, null, new List<string>()); r.Patience = 40; r.Ask = delegate { return true; }; r.Question = delegate { return null; }; tape.Halt = r.Stop; if (talk) w.Did = delegate(Step s, Spot at) { lock (log) log.Add("P|" + w.At + "|" + s.Verb + " " + (at == null ? s.Target : at.Name) + (s.Text == null ? "" : " = " + s.Text)); }; using (new Timer(delegate { r.Stop(); }, null, 60000, -1)) try { say = r.Run(out good); } catch (Exception e) { say = "caiu: " + e.GetType().Name; }
            bool there = w.Goal.StartsWith("/") ? Regex.IsMatch(say, w.Goal.Trim('/')) : w.At == w.Goal; return (there && good ? "FEITO" : tape.Lost ? "SEM" : there ? "QUASE" : good ? "MENTIU" : "NAO") + "|" + (tape.Ms / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "|" + tape.Looks + "|" + tape.Asks + "|" + w.At + "|" + w.Request.Replace("|", "/") + "|" + Regex.Replace(say, @"[|\r\n]+", " / ");
        }
    }
}
