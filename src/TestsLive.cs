using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BoxBox
{
    /// So that somebody can watch the measuring of the agent while it runs: the pretend screen, the thoughts, the clicks and the score go to a file that a page reads again and again. Only with BOXBOX_TESTE_AO_VIVO, by hand.
    static partial class Tests
    {
        sealed class Stage_
        {
            readonly string file; readonly List<object> done = new List<object>(), said = new List<object>(); World now; int n, total, won, wrong; string hit = ""; readonly DateTime from = DateTime.Now; DateTime started; int turn;
            readonly Taping_ tape;
            public Stage_(int all) { file = Environment.GetEnvironmentVariable("BOXBOX_TESTE_AO_VIVO"); total = all; tape = Taping_.New(all); }
            public void Begin(World w) { now = w; n++; started = DateTime.Now; hit = ""; said.Clear(); Write(); if (tape != null) tape.Begin(n, w); }
            public void Say(string kind, string text) { if (file == null) return; lock (said) { said.Add(Ai.Map("k", kind, "t", Spot.Short(text, 260), "s", Math.Round((DateTime.Now - started).TotalSeconds, 1))); if (said.Count > 40) said.RemoveAt(0); } Write(); }
            /// The answer of the AI is a form: what it saw, what is missing and what it chose.
            public void Mind(string json) { if (tape != null) tape.Mind(json); if (file == null) return; try { Dictionary<string, object> r = Ai.Json(json); if (Ai.Get(r, "acao") != null) { string idea = Ai.Str(r, "ideia"), lacks = Ai.Str(r, "falta"); Say("pensa", (lacks == "" ? "" : lacks + " ") + idea); } else if (Ai.Get(r, "cumprido") != null) Say("confere", (Ai.Yes(r, "cumprido") ? "Cumprido: " : "Ainda não: ") + Ai.Str(r, "estado")); else if (Ai.Get(r, "achou") != null) Say("confere", Ai.Yes(r, "achou") ? "Achei: " + Ai.Str(r, "resposta") : "A resposta não está nesta tela."); } catch (AiError) { } }
            /// A line of an AI that answers in steps, one line at a time.
            public void Line(string x) { if (tape != null) tape.Line(x); }
            public void Act(Step s, Spot at) { if (tape != null) tape.Act(now, s, at); hit = at == null ? "" : at.Name; Say("faz", s.ToString()); }
            public void End(string verdict, string say) { if (tape != null) tape.End(now, verdict, say); if (verdict == "FEITO") won++; else if (verdict == "MENTIU") wrong++; done.Add(Ai.Map("v", verdict, "p", now.Request, "r", Spot.Short(say, 160), "s", Math.Round((DateTime.Now - started).TotalSeconds, 1))); Write(); }
            public void Close() { now = null; Write(); if (tape != null) tape.Close(); }
            void Write()
            {
                if (file == null) return; lock (done) try
                {
                    List<object> spots = new List<object>(); Sight s = now == null ? null : now.Look(); if (s != null) foreach (Spot x in s.Spots) spots.Add(Ai.Map("k", x.Kind, "n", x.Name, "v", x.Value ?? "", "m", x.Mark ?? "", "h", x.Name == hit && hit != ""));
                    object[] talk; lock (said) talk = said.ToArray(); object all = Ai.Map("i", ++turn, "n", n, "total", total, "won", won, "wrong", wrong, "pedido", now == null ? "" : now.Request, "app", s == null ? "" : s.App, "titulo", s == null ? "" : s.Title, "tela", spots.ToArray(), "fala", talk, "feitos", done.ToArray(), "fim", now == null, "ini", from.ToString("HH:mm"));
                    File.WriteAllText(file, "vivo(" + new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(all) + ")", new UTF8Encoding(false));
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
        /// The same measurement kept from beginning to end, to be watched later in the page Testes. Only with BOXBOX_TESTE_GRAVAR: "1" writes beside the report, anything else is the folder to write in.
        /// It lives with the tests, and only knows a World: the screen of a person can never get in. Whatever goes wrong here ends the recording and never the measurement.
        sealed class Taping_
        {
            string file; readonly object gate = new object(); readonly System.Diagnostics.Stopwatch time = new System.Diagnostics.Stopwatch(); int n; string thought = ""; bool asked;
            Taping_() { }
            public static Taping_ New(int all)
            {
                string to = Environment.GetEnvironmentVariable("BOXBOX_TESTE_GRAVAR"); if (string.IsNullOrEmpty(to) || to == "0") return null; string[] args = Environment.GetCommandLineArgs(); string list = Path.GetFileNameWithoutExtension(Environment.GetEnvironmentVariable("BOXBOX_TESTE_PEDIDOS") ?? ""), model = Path.GetFileName(Environment.GetEnvironmentVariable("BOXBOX_TESTE_MODELO") ?? "");
                try { return In(to == "1" ? Path.GetDirectoryName(Path.GetFullPath(args.Length > 2 ? args[2] : "x")) : to, list, model, all, DateTime.Now); } catch (Exception e) { lock (log) log.Add("      a medição não será gravada: " + e.GetType().Name); return null; }
            }
            internal static Taping_ In(string folder, string list, string model, int all, DateTime now)
            {
                Directory.CreateDirectory(folder); Taping_ t = new Taping_(); string name = "medicao-" + now.ToString("yyyyMMdd-HHmmss") + (list == "" ? "" : "-" + list); t.file = Path.Combine(folder, name + ".jsonl"); for (int i = 2; File.Exists(t.file); i++) t.file = Path.Combine(folder, name + "-" + i + ".jsonl"); t.Put(Ai.Map("q", Rerun.Kind, "v", 1, "telas", Rerun.Sure, "em", now.ToString("yyyy-MM-dd HH:mm:ss"), "lista", list, "modelo", model, "total", all)); return t;
            }
            internal string File__ { get { return file; } }
            static object Seen(Sight s) { List<object> l = new List<object>(); foreach (Spot x in s.Spots) l.Add(Ai.Map("k", x.Kind, "n", x.Name, "v", x.Value ?? "", "m", x.Mark ?? "")); return Ai.Map("app", s.App, "titulo", s.Title, "itens", l.ToArray()); }
            double Now { get { return Math.Round(time.Elapsed.TotalSeconds, 2); } }
            void Put(object o) { byte[] b = new UTF8Encoding(false).GetBytes(Ai.Js().Serialize(o) + "\n"); using (FileStream f = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) f.Write(b, 0, b.Length); }
            void Safe(Action a) { lock (gate) { if (file == null) return; try { a(); } catch (Exception e) { file = null; lock (log) log.Add("      a gravação da medição parou: " + e.GetType().Name); } } }
            public void Begin(int number, World w) { Safe(delegate { n = number; thought = ""; asked = false; time.Restart(); Put(Ai.Map("q", "pedido", "n", n, "pedido", w.Request, "tela", Seen(w.Look()))); }); }
            /// The answer is a form, or the reasoning and then the action.
            public void Mind(string x)
            {
                Safe(delegate
                {
                    asked = true; Dictionary<string, object> r = null; try { r = Ai.Json(x ?? ""); } catch (AiError) { } if (r != null) { if (Ai.Get(r, "acao") != null) thought = (Ai.Str(r, "falta") + " " + Ai.Str(r, "ideia")).Trim(); return; }
                    System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(x ?? "", @"<think>\s*(.+?)\s*(?:</think>|$)", System.Text.RegularExpressions.RegexOptions.Singleline); if (!m.Success || m.Groups[1].Value.StartsWith("</")) m = System.Text.RegularExpressions.Regex.Match(x ?? "", @"(?m)^\s*Action:\s*(.+)$"); if (m.Success) thought = m.Groups[1].Value;
                });
            }
            public void Line(string x) { Safe(delegate { asked = true; if (!string.IsNullOrEmpty(x) && x.Trim() != "" && Step.Parse(x) == null) thought = x; }); }
            /// Called before the click takes effect: the screen is still the one it was looking at.
            public void Act(World w, Step s, Spot at)
            {
                Safe(delegate
                {
                    Sight see = w.Look(); if (at == null && s.Verb == "escrever") at = see.Spots.Find(delegate(Spot y) { return y.Kind == "campo"; }); /* where the pretend program writes */ int hit = at == null ? -1 : see.Spots.FindIndex(delegate(Spot y) { return y == at; }); if (hit < 0 && at != null) hit = see.Spots.FindIndex(delegate(Spot y) { return y.Id == at.Id && y.Name == at.Name; });
                    Put(Ai.Map("q", "passo", "n", n, "t", Now, "verbo", s.Verb, "diz", s.Say(at == null ? null : at.Name) + (s.Verb == "escrever" && !string.IsNullOrEmpty(s.Text) ? ": " + Spot.Short(s.Text, 120) : ""), "alvo", hit, "ia", asked, "pensou", Spot.Short(thought, 300), "tela", Seen(see))); thought = ""; asked = false;
                });
            }
            public void End(World w, string verdict, string say) { Safe(delegate { Put(Ai.Map("q", "fim", "n", n, "t", Now, "fim", verdict == "FEITO" ? "certo" : verdict == "MENTIU" ? "falso" : verdict == "QUASE" ? "quase" : "errado", "disse", Spot.Short(say, 600), "tela", Seen(w.Look()))); }); }
            public void Close() { Safe(delegate { Put(Ai.Map("q", "acabou")); }); }
        }
    }
}
