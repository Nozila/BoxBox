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
            public Stage_(int all) { file = Environment.GetEnvironmentVariable("BOXBOX_TESTE_AO_VIVO"); total = all; }
            public void Begin(World w) { now = w; n++; started = DateTime.Now; hit = ""; said.Clear(); Write(); }
            public void Say(string kind, string text) { if (file == null) return; lock (said) { said.Add(Ai.Map("k", kind, "t", Spot.Short(text, 260), "s", Math.Round((DateTime.Now - started).TotalSeconds, 1))); if (said.Count > 40) said.RemoveAt(0); } Write(); }
            /// The answer of the AI is a form: what it saw, what is missing and what it chose.
            public void Mind(string json) { if (file == null) return; try { Dictionary<string, object> r = Ai.Json(json); if (Ai.Get(r, "acao") != null) { string idea = Ai.Str(r, "ideia"), lacks = Ai.Str(r, "falta"); Say("pensa", (lacks == "" ? "" : lacks + " ") + idea); } else if (Ai.Get(r, "cumprido") != null) Say("confere", (Ai.Yes(r, "cumprido") ? "Cumprido: " : "Ainda não: ") + Ai.Str(r, "estado")); else if (Ai.Get(r, "achou") != null) Say("confere", Ai.Yes(r, "achou") ? "Achei: " + Ai.Str(r, "resposta") : "A resposta não está nesta tela."); } catch (AiError) { } }
            public void Act(Step s, Spot at) { hit = at == null ? "" : at.Name; Say("faz", s.ToString()); }
            public void End(string verdict, string say) { if (verdict == "FEITO") won++; else if (verdict == "MENTIU") wrong++; done.Add(Ai.Map("v", verdict, "p", now.Request, "r", Spot.Short(say, 160), "s", Math.Round((DateTime.Now - started).TotalSeconds, 1))); Write(); }
            public void Close() { now = null; Write(); }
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
    }
}
