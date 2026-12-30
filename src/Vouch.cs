using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Where each advice comes from and what it already gave on this very computer. An advice that was tried here and gave nothing is told as that, and one whose numbers nobody measured is not told at all.
    static class Vouch
    {
        const int Few = 2; /* matches: with a single one, a bad night would be an advice */
        /// What each advice moves, in the words of the changes that are written down. "card": the setup of the graphics card written with every match. Empty: it is done outside, and nobody writes it down.
        static readonly Dictionary<string, string> Moves = new Dictionary<string, string> { { "uv", "card" }, { "uv-on", "card" }, { "oc", "card" }, { "fans", "ventoinha" }, { "ram", "ram" }, { "more", "ram" } };
        static readonly string[] Play = { "uv", "oc", "fans", "cpu-uv", "more", "hz", "bar" };

        internal static void Fill(Sommelier r, Book b, List<Session> l)
        {
            bool card = l.Exists(delegate(Session s) { return s.GpuTemp > 0 || s.GpuWatts > 0 || s.GpuMhz > 0; }), chip = l.Exists(delegate(Session s) { return s.CpuTemp > 0; });
            r.Tips.RemoveAll(delegate(Tip t) { return t.Kind == "try" && (string.IsNullOrEmpty(t.Proof) || Array.IndexOf(Play, t.Id) >= 0 && l.Count < Few || (t.Id == "uv" || t.Id == "oc") && !card || t.Id == "cpu-uv" && !chip); }); List<Gain.Found> found = null;
            foreach (Tip t in r.Tips)
            {
                t.Source = Of(t.Id, r); string what; if (t.Kind == "wait" || !Moves.TryGetValue(t.Id ?? "", out what)) { if (t.Kind == "try") t.Result = Lang.T("Ainda sem medida aqui. Compare no Benchmark, antes e depois."); continue; } if (found == null) found = Gain.Find(b.Sessions, b.Changes);
                Gain.Found best = null; foreach (Gain.Found f in found) if (Fits(f, what, b.Changes) && (best == null || Rank(f) < Rank(best))) best = f; if (best == null) { if (t.Kind == "try") t.Result = Lang.T("Nunca foi testado aqui, então não digo quanto rende."); continue; }
                t.Result = Gain.Title(best) + ". " + Gain.Text(best); if (t.Kind == "try" && (best.State == "less" || best.State == "same") && !Won(found, what, b.Changes)) { t.Kind = "tested"; t.Weight = Math.Min(t.Weight, 20); }
            }
        }
        static int Rank(Gain.Found f) { return f.State == "more" ? 0 : f.State == "less" ? 1 : f.State == "same" ? 2 : 3; }
        static bool Won(List<Gain.Found> l, string what, List<Change> changes) { return l.Exists(delegate(Gain.Found f) { return f.State == "more" && Fits(f, what, changes); }); }
        static bool Fits(Gain.Found f, string what, List<Change> changes) { return what == "card" ? f.What.StartsWith(Lang.T("o ajuste da placa: "), StringComparison.Ordinal) || changes.Exists(delegate(Change c) { return c.Kind == "undervolt" && c.Value != "0" && c.Text == f.What; }) : changes.Exists(delegate(Change c) { return c.Kind == what && c.Text == f.What; }); }
        static string Of(string id, Sommelier r)
        {
            string play = Lang.T("Partidas medidas neste computador") + " (" + r.Matches + ")"; switch (id) { case "steady": return Lang.T("Registros de queda do Windows"); case "clean": return Lang.T("Temperatura e clock da placa, dia a dia"); case "ram": return r.Matches > 0 ? Lang.T("Leitura dos pentes e partidas medidas") : Lang.T("Leitura dos pentes"); case "bar": return Lang.T("Leitura da placa e partidas medidas"); case "hz": return Lang.T("Taxa da tela e partidas medidas"); case "uv-on": return Lang.T("Teste do ajuste e partidas com ele"); default: return play; }
        }
    }
}
