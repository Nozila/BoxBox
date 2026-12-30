using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What to take to whoever repairs the computer: only what was recorded, what was tested and what was ruled out. No serial number, no name of the computer or of the person.
    static class Dossier
    {
        const int Most = 40; static readonly CultureInfo Br = Lang.Culture;
        static string On(DateTime t) { return t.ToString(Lang.F("dd/MM/yyyy HH:mm"), Br); }
        static string Last(List<Change> l, string kind) { Change r = null; foreach (Change c in l) if (c.Kind == kind && (r == null || c.When >= r.When)) r = c; return r == null ? null : r.Text; }
        static string Point(string s) { return string.IsNullOrEmpty(s) ? "" : s.EndsWith(".") ? s : s + "."; }
        /// machine, cpu and card: maker and model, as the parts say it themselves. pulled: how many times the person took the disk out.
        public static string Make(Ground g, Dictionary<string, List<Weighed>> weighed, List<Attempt> done, string machine, string cpu, string card, int pulled)
        {
            StringBuilder b = new StringBuilder(); Action<string> line = delegate(string s) { b.Append(s).Append("\r\n"); }; Action<string> head = delegate(string s) { b.Append("\r\n").Append(s).Append("\r\n"); }; line(Lang.T("Resumo das quedas deste computador")); line(Lang.T("Feito pelo Box Box em ") + On(g.Now) + Lang.T(", com o que o Windows registrou e o que foi medido aqui."));
            head(Lang.T("O computador")); foreach (string s in new string[] { machine, cpu, card, Last(g.Changes, "windows"), Last(g.Changes, "bios"), Last(g.Changes, "driver"), Last(g.Changes, "video-Intel"), Last(g.Changes, "video-AMD") }) if (!string.IsNullOrEmpty(s)) line("- " + s);
            List<Failure> falls = new List<Failure>(g.Falls); falls.Reverse(); head(Lang.T("Quedas em 60 dias: ") + falls.Count); if (falls.Count == 0) line(Lang.T("Nenhuma registrada.")); for (int i = 0; i < falls.Count && i < Most; i++) { Failure f = falls[i]; string code = f.Kind == "blue" || f.Kind == "game" ? f.Code ?? "" : "", sub = string.IsNullOrEmpty(f.Sub) ? "" : Lang.T(", detalhe ") + f.Sub; line("- " + On(f.When) + ": " + (f.Title ?? "").TrimEnd('.') + (code == "" ? "" : " (" + code + sub + ")") + (string.IsNullOrEmpty(f.Name) || (f.Title ?? "").Contains(f.Name) ? "" : ", " + f.Name) + "." + (string.IsNullOrEmpty(f.Before) ? "" : " " + Point(f.Before)) + (string.IsNullOrEmpty(f.Did) ? "" : " " + f.Did) + (Driver(g, f) == "" ? "" : " " + Driver(g, f))); } if (falls.Count > Most) line(Lang.T("E mais ") + (falls.Count - Most) + Lang.T(" antes dessas."));
            int gone = falls.FindAll(delegate(Failure f) { return f.Gone; }).Count; if (gone > 0) line(Lang.T("Em ") + gone + Lang.T(" delas o Windows anotou que a placa de vídeo deixou de existir de repente.")); foreach (string group in Proving.Groups) { Rate r = Proving.Pace(g, group, g.Now); if (r != null && r.Falls >= 2 && r.Hours > 0) line(Cross.Many(group) + r.Falls + Lang.T(" momentos separados em ") + r.Hours.ToString("0", Br) + (r.Loaded ? Lang.T(" h de uso pesado. ") : Lang.T(" h ligado. ")) + Lang.T("Maior tempo sem cair: ") + r.Longest.ToString("0", Br) + " h."); }
            if (pulled > 0) line(Lang.T("O disco externo foi tirado pela própria pessoa em outras ocasiões. Isso não é defeito e não está nesta conta.")); int asks = g.Unsure; if (asks > 0) line(Lang.T("Saídas de disco externo sem saber quem tirou, fora da conta: ") + asks + ".");
            List<string> turns = new List<string>(); List<Change> changed = g.Changes.FindAll(delegate(Change c) { return !c.First && !Changes.Light(c.Kind) && !c.Kind.StartsWith("versao:") && c.Kind != "motor"; }); changed.AddRange(g.Installed()); changed.Sort(delegate(Change x, Change y) { return x.When.CompareTo(y.When); }); foreach (Change c in changed) if (c.When > Ground.Earliest(g.Now) || c.Kind == "driver") turns.Add("- " + On(c.When) + ": " + c.Text); if (turns.Count > 0) { head(Lang.T("O que mudou no computador")); for (int i = Math.Max(0, turns.Count - Most); i < turns.Count; i++) line(turns[i]); }
            int whea = g.Facts.FindAll(delegate(Happening h) { return h.Kind == "whea"; }).Count, lost = g.Facts.FindAll(delegate(Happening h) { return h.Kind == "saiu" && h.Value == "PCI" && (h.Text ?? "").StartsWith("VEN_10DE", StringComparison.OrdinalIgnoreCase); }).Count; if (whea + lost > 0) { head(Lang.T("Outros sinais do Windows")); if (whea > 0) line(Lang.T("- Erros de hardware que o próprio computador corrigiu (WHEA): ") + whea); if (lost > 0) line(Lang.T("- Vezes em que uma peça da NVIDIA sumiu do barramento sem tela azul: ") + lost); }
            List<string> tested = new List<string>(); foreach (Attempt a in done) if (a.Answered || a.Going) tested.Add("- " + a.Title + ": " + Low(a.Verdict) + (a.Result == "limpa" || a.Result == "confirmada" ? ", " + a.Hours.ToString("0", Br) + Lang.T(" h sem queda") : "") + (a.Fell != null ? " (" + On(Store.Time(a.Fell)) + ")" : "") + "."); List<KeyValuePair<string, int>> under = Diagnosis.Under(g.Falls.FindAll(delegate(Failure f) { return f.Graphics; }), g.Changes); if (under.Count > 1) tested.Add("- " + Lang.T("Versões do driver da NVIDIA em que a placa já caiu: ") + string.Join(", ", under.ConvertAll(delegate(KeyValuePair<string, int> x) { return x.Key + " (" + x.Value + ")"; }).ToArray()) + "."); head(Lang.T("O que já foi testado")); if (tested.Count == 0) line(Lang.T("Nada ainda.")); foreach (string s in tested) line(s);
            Pick(weighed, delegate(Weighed w) { return w.Likely; }, 8, Lang.T("O que os registros apontam, sem ser prova"), head, line, true); Pick(weighed, delegate(Weighed w) { return w.State == "out"; }, 16, Lang.T("O que os registros descartam"), head, line, false);
            head(Lang.T("O que isto não prova")); line(Lang.T("Os registros mostram o que aconteceu junto, e não o defeito. Energia, solda e placa só se conferem com a máquina aberta.")); return Clean(b.ToString(), Environment.UserName, Environment.MachineName);
        }
        static string Low(string s) { return string.IsNullOrEmpty(s) ? "" : char.ToLower(s[0], Br) + s.Substring(1); }
        /// The version in force when the graphics chip fell.
        static string Driver(Ground g, Failure f) { if (!f.Graphics) return ""; List<KeyValuePair<string, int>> l = Diagnosis.Under(new List<Failure> { f }, g.Changes); return l.Count == 0 ? "" : Lang.T("Driver ") + l[0].Key + "."; }
        static void Pick(Dictionary<string, List<Weighed>> weighed, Predicate<Weighed> which, int most, string title, Action<string> head, Action<string> line, bool whole) { bool any = false; int n = 0; foreach (string group in Proving.Groups) { List<Weighed> l; if (!weighed.TryGetValue(group, out l)) continue; foreach (Weighed w in l) if (which(w) && n++ < most) { if (!any) { head(title); any = true; } line("- " + Cross.Many(group) + w.Title + (whole ? ". " + w.Text : Lang.T(": presente em ") + w.With + Lang.T(" de ") + Weighed.Count(w.Falls, w.Daily) + ".")); } } }
        /// The last look before it leaves: nothing here should have a name in it, and this makes sure.
        internal static string Clean(string s, string person, string machine)
        {
            s = Regex.Replace(s, @"[A-Za-z]:\\Users\\[^\\\r\n""]+", Lang.T("(pasta da pessoa)"), RegexOptions.IgnoreCase); s = Regex.Replace(s, @"\bS-1-5-21(?:-\d+)+\b|\b[\w.+-]+@[\w-]+\.[\w.-]+\b|\b(?:[0-9A-F]{2}[:-]){5}[0-9A-F]{2}\b|\b\d{1,3}(?:\.\d{1,3}){3}\b(?=\s*(?:/|:\d))", Lang.T("(tirado)"), RegexOptions.IgnoreCase);
            foreach (string name in new string[] { machine, person }) if (name != null && name.Trim().Length > 1) s = Regex.Replace(s, @"(?<![\p{L}\p{N}])" + Regex.Escape(name.Trim()) + @"(?![\p{L}\p{N}])", Lang.T("(nome)"), RegexOptions.IgnoreCase); return s;
        }
    }
}
