using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    public sealed class Recipe
    {
        public string Title { get; set; } public string Serves { get; set; } public List<string> Needs { get; set; } public List<string> Steps { get; set; } public string Source { get; set; } public string Time { get; set; }
        public Recipe() { Needs = new List<string>(); Steps = new List<string>(); }
        /// The time a step asks for, in seconds, or 0: "asse por 40 minutos".
        public static int Wait(string step)
        {
            int a, b, s = Clock.Span(Talk.Read(step), out a, out b); if (s >= 30 && s <= 6 * 3600) return s; /* a recipe in English says it in English, whatever the language of the person is */ s = Clock.Span(Talk.Read(Regex.Replace(step ?? "", @"\b(hour|minute|second)(s?)\b(?: and\b)?", delegate(Match m) { string w = m.Groups[1].Value.ToLowerInvariant(); return (w == "hour" ? "hora" : w == "minute" ? "minuto" : "segundo") + m.Groups[2].Value; }, RegexOptions.IgnoreCase)), out a, out b); return s >= 30 && s <= 6 * 3600 ? s : 0;
        }
        /// The ingredients that answer "quanto de sal?".
        public List<string> About(string question)
        {
            List<string> asked = Talk.Words(question); asked.RemoveAll(delegate(string w) { return w.Length < 3 || Talk.In(w, "quanto quanta quantos quantas vai leva precisa tem pra por que qual coloco ponho usa uso uma dos das"); }); return Needs.FindAll(delegate(string n) { return Talk.Words(n).Exists(delegate(string w) { return asked.Exists(delegate(string q) { return w == q || q.Length >= 4 && w.StartsWith(q, StringComparison.Ordinal); }); }); });
        }
    }
    /// The recipe being cooked and where the cook is.
    public sealed class Stove { public string Title { get; set; } public int Step { get; set; } public string Time { get; set; } }

    /// Following a recipe step by step with dirty hands, and getting recipes out of pages and pasted text.
    public static class Cook
    {
        public const int Minutes = 180;
        static bool Starts(string s, params string[] any) { foreach (string a in any) if (s == a || s.StartsWith(a + " ", StringComparison.Ordinal) || a.EndsWith("*") && s.StartsWith(a.TrimEnd('*'), StringComparison.Ordinal)) return true; return false; }
        /// next, back, repeat, needs, timer, end, much or a step number; null when it is not about the recipe.
        public static string Command(string text)
        {
            List<string> w = Talk.Words(text); if (w.Count == 0 || w.Count > 6) return null; string f = w[0], all = string.Join(" ", w.ToArray()); int n; decimal v; int to;
            if (Talk.In(f, "proximo proxima avanca avancar segue seguir seguinte pronto feito foi") && w.Count <= 3 || Starts(all, "pode ir", "vai pro proximo")) return "next"; if (Talk.In(f, "volta voltar anterior") && w.Count <= 3) return "back"; if (Talk.In(f, "repete repita repetir") || Starts(all, "de novo", "o que eu faco")) return "repeat";
            if (Starts(all, "ingrediente*", "quais os ingredientes", "o que vai", "o que leva")) return "needs"; if (Talk.In(f, "comeca comecar inicia iniciar liga ligar marca marcar ativa ativar") && w.Exists(delegate(string x) { return x.StartsWith("timer") || x == "taimer" || x == "tempo" || x == "cronometro"; })) return "timer";
            if (Starts(all, "terminei a receita", "acabou a receita", "fim da receita", "para a receita", "sair da receita", "encerra a receita")) return "end"; if (Talk.In(f, "quanto quanta quantos quantas") && w.Count >= 2) return "much"; if (f == "passo" && w.Count == 2) { if (int.TryParse(w[1], out n)) return n > 0 ? n.ToString(CultureInfo.InvariantCulture) : null; if (Talk.Number(Talk.Read(w[1]), 0, out v, out to) && v > 0 && v < 100) return ((int)v).ToString(CultureInfo.InvariantCulture); } return null;
        }
        public static string Step(Recipe r, int i) { int s = Recipe.Wait(r.Steps[i]); return Lang.T("Passo ") + (i + 1) + Lang.T(" de ") + r.Steps.Count + ". " + r.Steps[i] + (s > 0 ? Lang.T(" Quer um timer de ") + Clock.Say(s) + Lang.T("? Diga \"começa o timer\".") : ""); }
        public static Recipe Now(Diary d) { return d.Stove == null ? null : d.Recipes.Find(delegate(Recipe r) { return r.Title == d.Stove.Title; }); }
        public static Recipe Find(Diary d, string name) { List<int> f = Recall.Find(name, d.Recipes.ConvertAll(delegate(Recipe r) { return r.Title; })); return f.Count > 0 ? d.Recipes[f[0]] : d.Recipes.Find(delegate(Recipe r) { return Talk.Plain(r.Title) == Talk.Plain(name); }); }
        public static string Start(Diary d, Recipe r, DateTime now) { Stove s = new Stove(); s.Title = r.Title; s.Time = Store.Stamp(now); d.Stove = s; d.Dirty = true; return Lang.T("Vamos de ") + Talk.Lower(r.Title) + ". " + (r.Steps.Count == 1 ? Lang.T("1 passo") : r.Steps.Count + Lang.T(" passos")) + Lang.T(". Diga \"ingredientes\" para ouvir a lista ou \"próximo\" para seguir.\n") + Step(r, 0); }
        /// Carries out one command of the recipe that is open.
        public static string Do(Diary d, string command, string text, DateTime now)
        {
            Recipe r = Now(d); if (r == null) { d.Stove = null; d.Dirty = true; return Lang.T("Essa receita foi apagada."); } Stove s = d.Stove; s.Time = Store.Stamp(now); s.Step = Math.Max(0, Math.Min(r.Steps.Count - 1, s.Step)); d.Dirty = true; int n;
            switch (command)
            {
                case "next": if (s.Step + 1 >= r.Steps.Count) return Lang.T("Esse era o último passo. Diga \"terminei a receita\" para encerrar."); s.Step++; return Step(r, s.Step); case "back": if (s.Step > 0) s.Step--; return Step(r, s.Step); case "repeat": return Step(r, s.Step);
                case "needs": return r.Needs.Count == 0 ? Lang.T("Esta receita não tem lista de ingredientes.") : Lang.T("Vai ") + Talk.List(r.Needs.ConvertAll<string>(Talk.Lower)) + "."; case "much": List<string> a = r.About(text); return a.Count == 0 ? Lang.T("Não achei isso nos ingredientes.") : Talk.Upper(Talk.List(a.ConvertAll<string>(Talk.Lower))) + ".";
                case "timer": int w = Recipe.Wait(r.Steps[s.Step]); if (w == 0) return Lang.T("Este passo não fala em tempo. Diga, por exemplo: timer de 10 minutos."); d.Ring("timer", r.Title + Lang.T(", passo ") + (s.Step + 1), now.AddSeconds(w)); return Lang.T("Timer de ") + Clock.Say(w) + Lang.T(" correndo. Toca às ") + Clock.Hour(now.AddSeconds(w)) + ".";
                case "end": d.Stove = null; return Lang.T("Receita encerrada. Bom apetite!");
            }
            if (!int.TryParse(command, out n)) return null; if (n > r.Steps.Count) return Lang.T("A receita vai até o passo ") + r.Steps.Count + "."; s.Step = n - 1; return Step(r, s.Step);
        }
        public static void Save(Diary d, Recipe r, DateTime now) { d.Recipes.RemoveAll(delegate(Recipe x) { return Talk.Plain(x.Title) == Talk.Plain(r.Title); }); r.Time = Store.Stamp(now); d.Recipes.Add(r); if (d.Recipes.Count > 200) d.Recipes.RemoveAt(0); d.Dirty = true; }

        // ---- out of pasted text
        /// null when there is no way to tell the ingredients from the steps.
        public static Recipe FromText(string text)
        {
            Recipe r = new Recipe(); int part = 0; foreach (string raw in (text ?? "").Split('\n', '\r'))
            {
                string line = raw.Trim(); if (line == "") continue; string n = Talk.Plain(line).Trim(' ', ':', '-', '–', '•', '*', '#'); if (Starts(n, "ingredient*")) { part = 1; continue; } if (Starts(n, "modo de preparo*", "preparo*", "modo de fazer*", "como fazer*", "instruc*", "passo a passo*", "instruct*", "method*", "directions*", "preparation*")) { part = 2; continue; }
                string item = Page.Clean(Regex.Replace(line.TrimStart(' ', '-', '–', '•', '*', '·', '#'), @"^(?:passo\s*)?\d{1,2}\s*[.)\-:º°]\s+", "", RegexOptions.IgnoreCase)); if (item == "") continue; if (part == 0) { if (r.Title == null) r.Title = item; } else if (part == 1) r.Needs.Add(item); else r.Steps.AddRange(Split(item));
            }
            if (r.Needs.Count == 0 || r.Steps.Count == 0) return null; r.Title = Short(r.Title ?? Lang.T("Receita")); return r;
        }
        static string Short(string s) { return s.Length > 80 ? s.Substring(0, 80).TrimEnd() + "…" : s; }
        /// A long paragraph becomes steps of one or two sentences.
        static List<string> Split(string s)
        {
            List<string> l = new List<string>(); if (s.Length <= 220) { l.Add(s); return l; } string now = ""; foreach (string x in Regex.Split(s, @"(?<=[.!])\s+")) { if (now.Length + x.Length > 200 && now != "") { l.Add(now); now = ""; } now += (now == "" ? "" : " ") + x; } if (now != "") l.Add(now); return l;
        }

        // ---- out of a page: most recipe sites carry the recipe in a form made for machines (schema.org)
        public static Recipe FromPage(string html, string source)
        {
            JavaScriptSerializer js = new JavaScriptSerializer(); js.MaxJsonLength = int.MaxValue; js.RecursionLimit = 60; foreach (Match m in Regex.Matches(html, @"<script[^>]*application/ld\+json[^>]*>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline)) { try { Dictionary<string, object> d = Look(js.DeserializeObject(m.Groups[1].Value.Trim()), 0); Recipe r = d == null ? null : Build(d); if (r != null) { r.Source = source; return r; } } catch (ArgumentException) { } catch (InvalidOperationException) { } } return null;
        }
        static Dictionary<string, object> Look(object o, int deep)
        {
            if (deep > 8) return null; Dictionary<string, object> d = o as Dictionary<string, object>; if (d != null) { object t; if (d.TryGetValue("@type", out t)) { object[] many = t as object[] ?? new object[] { t }; foreach (object x in many) if (string.Equals(x as string, "recipe", StringComparison.OrdinalIgnoreCase)) return d; } foreach (string k in new string[] { "@graph", "mainEntity" }) if (d.TryGetValue(k, out t)) { Dictionary<string, object> f = Look(t, deep + 1); if (f != null) return f; } return null; }
            object[] l = o as object[]; if (l != null) foreach (object x in l) { Dictionary<string, object> f = Look(x, deep + 1); if (f != null) return f; } return null;
        }
        static void Gather(object o, List<string> to, int deep)
        {
            if (deep > 8) return; string s = o as string; if (s != null) { to.AddRange(Split(Page.Clean(s))); return; } object[] l = o as object[]; if (l != null) { foreach (object x in l) Gather(x, to, deep + 1); return; } Dictionary<string, object> d = o as Dictionary<string, object>; if (d == null) return; object v; if (d.TryGetValue("itemListElement", out v)) Gather(v, to, deep + 1); else if (d.TryGetValue("text", out v) || d.TryGetValue("name", out v)) to.Add(Page.Clean(v as string));
        }
        static Recipe Build(Dictionary<string, object> d)
        {
            Recipe r = new Recipe(); object v; r.Title = Short(Page.Clean(d.TryGetValue("name", out v) ? v as string : null)); if (r.Title == "") r.Title = Lang.T("Receita"); if (d.TryGetValue("recipeIngredient", out v) || d.TryGetValue("ingredients", out v)) foreach (object x in v as object[] ?? new object[] { v }) { string n = Page.Clean(x as string); if (n != "") r.Needs.Add(n); }
            if (d.TryGetValue("recipeInstructions", out v)) Gather(v, r.Steps, 0); r.Steps.RemoveAll(delegate(string s) { return s.Length < 4; }); if (r.Steps.Count == 0) return null; if (d.TryGetValue("recipeYield", out v)) { object[] l = v as object[]; if (l != null) v = l.Length > 0 ? l[0] : null; r.Serves = v == null ? null : Page.Clean(Convert.ToString(v, CultureInfo.InvariantCulture)); } return r;
        }
    }

    /// The text of a web page without menus, scripts and decoration.
    public static class Page
    {
        public static string Clean(string s) { if (string.IsNullOrEmpty(s)) return ""; s = Regex.Replace(s, "<[^>]+>", " "); return Regex.Replace(Decode(s), @"\s+", " ").Trim(); }
        /// Twice, because some sites encode twice: "&amp;eacute;".
        static string Decode(string s) { return System.Net.WebUtility.HtmlDecode(System.Net.WebUtility.HtmlDecode(s)); }
        public static string Title(string html) { Match m = Regex.Match(html, @"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline); return m.Success ? Clean(m.Groups[1].Value) : ""; }
        public static string Read(string html, int most)
        {
            const RegexOptions o = RegexOptions.IgnoreCase | RegexOptions.Singleline; string s = Regex.Replace(html, @"<(script|style|noscript|svg|iframe|canvas|template|head)\b[^>]*>.*?</\1>", " ", o); s = Regex.Replace(s, "<!--.*?-->", " ", o); foreach (string tag in new string[] { "article", "main" }) { Match m = Regex.Match(s, "<" + tag + @"\b[^>]*>.*</" + tag + ">", o); if (m.Success) { string t = Prose(m.Value, most); if (t.Length >= 350) return t; } }
            return Prose(Regex.Replace(s, @"<(nav|footer|header|aside|form|menu|dialog)\b[^>]*>.*?</\1>", " ", o), most);
        }
        static string Prose(string s, int most)
        {
            s = Regex.Replace(s, @"\s+", " "); s = Regex.Replace(s, @"<tr\b.*?</tr>", delegate(Match m) { return Regex.Replace(m.Value, @"<br\s*/?>|</(?:p|div|li|h[1-6])>", " ", RegexOptions.IgnoreCase); }, RegexOptions.IgnoreCase | RegexOptions.Singleline); // a line of a table stays in one line
            s = Regex.Replace(s, @"<br\s*/?>|</(?:p|div|li|h[1-6]|tr|blockquote|section|article)>", "\n", RegexOptions.IgnoreCase); s = Decode(Regex.Replace(s, "<[^>]+>", " ")); StringBuilder b = new StringBuilder(); string last = ""; foreach (string raw in s.Split('\n')) { string line = Regex.Replace(raw, @"\s+", " ").Trim(); if (line.Length < 3 || line == last) continue; last = line; if (b.Length > 0) b.Append('\n'); b.Append(line); if (b.Length > most) break; } return b.Length > most ? b.ToString(0, most).TrimEnd() + "…" : b.ToString();
        }
    }
}
