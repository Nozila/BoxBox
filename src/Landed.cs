using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the program sees by itself at the end of a task: that a line came to say what was asked, that it is being done again, and which line of a list came last or won.
    /// Each rule answers only when the screen leaves one reading. In any doubt it says null, and the AI goes on deciding.
    internal static class Landed
    {
        static readonly Regex Row_ = new Regex(@"(?m)^\s*(?:\d+ )?texto (.+?)(?:\s*\[[^\]]*\])*\s*$"), Tab_ = new Regex(@"(?m)^\s*(?:\d+ )?aba (.+?) \[selecionad[ao]\]\s*$"), Item_ = new Regex(@"(?m)^\s*(?:\d+ )?item (.+?)(?:\s*\[[^\]]*\])*\s*$");
        static readonly Regex Orders = new Regex(@"\b(?:" + Wits.Light_ + @"|anot(?:a|e|ar)|escrev(?:e|a|er)|avis(?:a|e|ar)|abr(?:e|a|ir)|fech(?:a|e|ar)|apag(?:a|ue|ar)|cri(?:a|e|ar)|compr(?:a|e|ar)|imprim(?:e|a|ir)|envi(?:a|e|ar)|traz|traga|trazer|tir(?:a|e|ar)|set|put|change|make|open|close|add|write|send)\b");
        static readonly string[] Units = { "zero", "um", "dois", "tres", "quatro", "cinco", "seis", "sete", "oito", "nove", "dez" };
        static readonly Regex Small = new Regex("^(?:de|da|do|das|dos|em|na|no|nas|nos|a|o|as|os|e|com|para|pra|por|ao|hoje|agora|the|of|in|at|to|and|is|now|today)$");
        /// The lines of a screen that tell something. Kept from every screen it went through, to know which one is new.
        internal static List<string> Rows(string screen) { List<string> l = new List<string>(); foreach (Match m in Row_.Matches(screen ?? "")) l.Add(m.Groups[1].Value.Trim()); foreach (Match m in Tab_.Matches(screen ?? "")) l.Add(m.Groups[1].Value.Trim()); return l; }
        static string Number(string w) { int i = w == "uma" ? 1 : w == "duas" ? 2 : Array.IndexOf(Units, w); return i < 0 ? w : i.ToString(); }
        static bool Digits(string w) { return Regex.IsMatch(w, @"^\d+$"); }
        /// What is wanted, without what is refused ("inteira não"), without how it was ("tá em polegada", "de terça pra quinta") and without what goes away ("troca a Ana por Bia").
        internal static string Wanted(string request)
        {
            string t = Talk.Plain(request ?? ""); t = Regex.Replace(t, @"(?:^|(?<=[,.;:!]))[^,.;:!]*\bnao\b\s*(?=[,.;:!]|$)", " "); t = Regex.Replace(t, @"\b(?:nao|sem|nunca|em vez d[eoa]|no lugar d[eoa]|menos|exceto|not|without|instead of|except)\b[^,.;:!]*", " ");
            t = Regex.Replace(t, @"\b(?:ta|esta|estao|tava|estava|era|is|was) (?:(?:em|no|na|com|in|on|at) )?[\p{L}\d]+", " "); t = Regex.Replace(t, @"\b(?:de|do|da|from) [\p{L}\d]+ (?=(?:pra|para|pro|to)\b(?! (?:mim|eu|elas?|eles?|a gente|nos|me|us|him|her)\b))", " "); /* "de terça pra quinta", and not "um de meia pra mim" */ return Regex.Replace(t, @"\b(troc\w*|troqu\w*|substitu\w*|replace) (?:(?:o|a|os|as|the) )?[\p{L}\d]+ (?=(?:por|pelo|pela|with|by)\b)", "$1 ");
        }
        /// "Bota em centímetro": "Régua em polegadas" became "Régua em centímetros". The new line, or null. Every word that changed has to be of the request, and every number of the request has to be there.
        internal static string Turned(string request, ICollection<string> was, string screen)
        {
            if (was == null || was.Count == 0 || Runner.Asks(request) || Wits.Asked(request) || Wits.Then(request) != null) return null; string t = Wanted(request); if (Regex.IsMatch(t, @"\b(?:depois|tambem|cada|todos|todas|then|also|each|all|every)\b|\be (?:o|a|os|as|um|uma|pro|pra|no|na)\b") || Orders.Matches(t).Count > 1) return null;
            List<string> ask = Talk.Words(t).ConvertAll<string>(Number), old = new List<string>(); foreach (string w in was) old.AddRange(Talk.Words(w)); foreach (Match m in Regex.Matches((request ?? "").Trim(), @"(?<=[\p{Ll},] )\p{Lu}\p{Ll}{2,}")) if (Talk.Plain(screen).IndexOf(Talk.Plain(m.Value), StringComparison.Ordinal) < 0) return null; /* somebody was named, and is not here */
            foreach (string line in Rows(screen))
            {
                if (was.Contains(line)) continue; List<string> now = Talk.Words(line).ConvertAll<string>(Number); if (ask.Exists(delegate(string w) { return Digits(w) && w != "1" && !now.Contains(w); })) continue;
                foreach (string before in was)
                {
                    List<string> then = Talk.Words(before).ConvertAll<string>(Number); if (!now.Exists(delegate(string w) { return w.Length > 3 && !Digits(w) && then.Contains(w); })) continue; List<string> fresh = now.FindAll(delegate(string w) { return !then.Contains(w) && !Small.IsMatch(w); }); if (fresh.Count == 0 || !then.Exists(delegate(string w) { return !now.Contains(w); })) continue;
                    if (fresh.Exists(delegate(string w) { return w.Length > 3 || Digits(w); }) && fresh.TrueForAll(delegate(string w) { return ask.Exists(delegate(string x) { return Digits(w) || w.Length < 4 ? x == w : Wits.Twin_(x, w); }); })) return line;
                }
            }
            return null;
        }
        /// "Fechei uma aba sem querer": "Reabrir aba fechada" was pressed, and there is a line that was not there, saying "reaberta". What was pressed has to be about what was asked, by two words.
        internal static string Redid(string request, string pressed, ICollection<string> was, string screen)
        {
            if (pressed == null || was == null || Runner.Asks(request) || Wits.Asked(request)) return null; List<string> name = Talk.Words(pressed), ask = Talk.Words(request ?? ""); if (name.Count < 2 || !Regex.IsMatch(name[0], "^[a-z]{4,}[aei]r$")) return null; List<string> about = name.FindAll(delegate(string w) { return w != name[0] && w.Length > 2 && !Small.IsMatch(w) && ask.Exists(delegate(string x) { return x == w || x.Length > 4 && w.Length > 4 && x.Substring(0, 4) == w.Substring(0, 4); }); }); if (about.Count < 2) return null;
            Regex did = new Regex("^" + name[0].Substring(0, 4) + "[a-z]*(?:[aiu]d|rt|st|it)[oa]s?$"); foreach (string line in Rows(screen)) if (!was.Contains(line) && Talk.Words(line).Exists(delegate(string w) { return did.IsMatch(w); })) return line; return null;
        }
        /// "A máquina já lavou tudo, agora é só secar", and the screen says "Lavando": it is doing again what was already done. What it says, or null.
        internal static string Again(string request, string screen)
        {
            Match m = Regex.Match(Talk.Plain(request ?? ""), @"\bja (?:foi |foram )?([a-z]{3,}?)(?:ou|eu|iu|aram|eram|iram|ei|ad[oa]s?|id[oa]s?)\b"); if (!m.Success || m.Groups[1].Value.Length < 3) return null; Match on = Regex.Match(Talk.Plain(screen ?? ""), @"(?m)^(?:janela: |\s*(?:\d+ )?texto )[^\r\n]*?\b(" + Regex.Escape(m.Groups[1].Value) + @"(?:ando|endo|indo))\b"); return on.Success ? "a tela diz “" + on.Groups[1].Value + "”, e isso a pessoa disse que já foi feito: pare e faça o que falta" : null;
        }
        /// "Vai ter intérprete na palestra de abertura?", and the list has "Palestra de abertura, 09:00": the answer is inside. The only one that says two words of the question, and that was not opened yet.
        internal static Spot Inside(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || !Runner.Asks(request)) return null; List<string> ask = Talk.Words(request ?? "").FindAll(delegate(string w) { return w.Length > 3; }); Spot best = null; int most = 1; bool tie = false;
            foreach (Spot x in seen.Spots) { if (x.Off || string.IsNullOrEmpty(x.Name) || x.Kind != "item" && x.Kind != "link" && x.Kind != "aba" || past(x.Name)) continue; HashSet<string> same = new HashSet<string>(); foreach (string w in Talk.Words(x.Name)) if (w.Length > 3 && ask.Exists(delegate(string a) { return Wits.Twin_(a, w); })) same.Add(w); if (same.Count < 2 || same.Count < most) continue; tie = same.Count == most && best != null; most = same.Count; best = x; } return tie ? null : best;
        }
        static readonly Regex Day = new Regex(@"(?<![\d/])(\d{1,2})/(\d{1,2})(?:/(\d{4}))?(?![\d/])");
        /// "Qual nasceu por último", "quem ganhou a votação": the row, by its dates or its numbers. Every row has to have one, and only one.
        internal static string First(string request, string says, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"\b(?:qual|quais|que|quem|which|what|who)\b") || Regex.IsMatch(t, @"\b(?:nao|penultim\w*|segund[oa]|terceir[oa]|proxim[oa]s?|da (?:lista|fila)|not|second|third|next)\b")) return null;
            bool late = Regex.IsMatch(t, @"\bpor ultimo\b|\bultim[oa]\b|\bmais recente\b|\b(?:last|latest|newest)\b"), early = Regex.IsMatch(t, @"\bprimeir[oa]\b|\bmais antig[oa]\b|\b(?:first|oldest|earliest)\b"), won = Regex.IsMatch(t, @"\b(?:ganhou|venceu|vencedor\w*|mais votad[oa]s?|won|winner)\b"), lost = Regex.IsMatch(t, @"\b(?:perdeu|menos votad[oa]s?|lost)\b"); if ((late ? 1 : 0) + (early ? 1 : 0) + (won ? 1 : 0) + (lost ? 1 : 0) != 1) return null;
            string best = null, unit = null, say = Talk.Plain(says ?? ""); double top = 0; bool tie = false, named = false, years = false, bare = false, winter = false, turn = false; int n = 0; foreach (Match m in Item_.Matches(screen ?? ""))
            {
                string l = m.Groups[1].Value, who = Talk.Plain(Regex.Split(l, @"[,:]")[0]).Trim(); double v; if (who.Length > 1 && Regex.IsMatch(say, @"(?<![\p{L}\d])" + Regex.Escape(who) + @"(?![\p{L}\d])")) named = true;
                if (late || early) { MatchCollection d = Day.Matches(l); if (d.Count != 1) return null; int day = int.Parse(d[0].Groups[1].Value), month = int.Parse(d[0].Groups[2].Value); if (month < 1 || month > 12 || day < 1 || day > 31) return null; if (d[0].Groups[3].Success) years = true; else bare = true; if (month > 10) winter = true; if (month < 3) turn = true; v = (d[0].Groups[3].Success ? int.Parse(d[0].Groups[3].Value) * 400 : 0) + month * 32 + day; }
                else { MatchCollection d = Regex.Matches(l, @"(?<![\d.,:/])(\d+(?:\.\d{3})*(?:,\d+)?)(?![\d/:])\s?(%|\p{L}+)?"); if (d.Count != 1) return null; string u = Talk.Plain(d[0].Groups[2].Value).TrimEnd('s'); if (unit != null && unit != u) return null; unit = u; v = double.Parse(d[0].Groups[1].Value.Replace(".", "").Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture); }
                n++; if (best == null || (late || won ? v > top : v < top)) { best = l; top = v; tie = false; } else if (v == top) tie = true;
            }
            if (n < 2 || tie || !named || years && bare || bare && winter && turn) return null; /* without the year, December may be before January or after it */ if ((won || lost) && !Regex.IsMatch(unit ?? "", "^(?:voto|ponto|%|vote|point|pt)$")) return null; /* who won by time is who took less */ return best;
        }
    }
}
