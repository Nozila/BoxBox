using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What was asked, against what is on the screen: the value that was named, the thing that was named, what is left, and the very words of the screen in the answer. Nothing here looks for a sentence: it works on the words and the numbers of both, and in any doubt it says null.
    internal static class Truly
    {
        const string Undo_ = "apag|exclu|remov|delet|descart|elimin|zer|desinstal|redefin|reset|esvazi|encerr|cancel|sair|eras|discard|wip|uninstall|delete|remove|empty";
        static readonly Regex Token_ = new Regex(@"\d+(?:[.,:/]\d+)*|[a-z]+"), Dull_ = new Regex("^(?:de|da|do|das|dos|em|na|no|nas|nos|a|o|as|os|e|com|para|pra|pro|por|ao|um|uma|que|se|me|meu|minha|como|the|of|in|at|to|and|is|my|a|an|as)$");
        /// The words and the numbers, with "um dia" and "1 dia", "duas horas" and "2 h", "um e meio" and "1,5" written in one way.
        internal static List<string> Said(string s)
        {
            string t = Talk.Plain(s ?? ""); t = Regex.Replace(t, @"(?<=\d) ?h\b(?!\d)", " hora"); t = Regex.Replace(t, @"(?<=\d) ?min\b", " minuto"); List<string> l = new List<string>(); foreach (Match m in Token_.Matches(Landed.Halves(t))) l.Add(Landed.Number_(m.Value)); return l;
        }
        internal static bool Like(string a, string b) { return Wits.Twin_(a, b) || a.Length > 3 && b.Length > 3 && !char.IsDigit(a[0]) && a.TrimEnd('s').TrimEnd('a', 'o', 'e') == b.TrimEnd('s').TrimEnd('a', 'o', 'e'); }
        static List<string> Core(List<string> l) { return l.FindAll(delegate(string w) { return !Dull_.IsMatch(w) && (w.Length > 2 || char.IsDigit(w[0])); }); }
        /// Each number that is wanted, with the word after it: "1 dia". A number with a comma needs no word.
        static List<string> Values(string request)
        {
            List<string> w = Said(Landed.Wanted(request)), l = new List<string>(); for (int i = 0; i < w.Count; i++) { if (!char.IsDigit(w[i][0])) continue; if (Regex.IsMatch(w[i], @"^\d+,\d+$")) l.Add(w[i]); else if (i + 1 < w.Count && (w[i] != "1" || Regex.IsMatch(w[i + 1], "^(?:segundo|minuto|hora|dia|semana|mes|ano|litro|quilo|metro|grau|day|hour|minute|week|month|year)")) /* "um aviso" is only an article */ && w[i + 1].Length > 2 && !Dull_.IsMatch(w[i + 1]) && !char.IsDigit(w[i + 1][0])) l.Add(w[i] + " " + w[i + 1]); } return l;
        }
        static bool Holds(string text, string value)
        {
            List<string> w = Said(text); string[] v = value.Split(' '); for (int i = 0; i < w.Count; i++) if (w[i] == v[0] && (v.Length == 1 || i + 1 < w.Count && Like(w[i + 1], v[1]))) return true; return false;
        }
        static bool Chosen(Spot x) { return x.Mark != null && !x.Mark.StartsWith("des", StringComparison.Ordinal); }
        /// "Um dia antes", with "10 minutos antes" chosen and "1 dia antes" beside it: the choice that has the value of the request and nothing that the request does not say. Its name, or null when it is chosen already or more than one has it.
        internal static string Due(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request) || Wits.Asked(request)) return null; List<string> want = Values(request); if (want.Count == 0) return null; List<string> ask = Said(Landed.Wanted(request)); string one = null; foreach (Spot x in seen.Spots)
            {
                if (x.Off || string.IsNullOrEmpty(x.Name) || x.Kind != "opção" && x.Kind != "caixa" || !want.Exists(delegate(string v) { return Holds(x.Name, v); }) || !Core(Said(x.Name)).TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); })) continue; if (Chosen(x) || one != null) return null; one = x.Name;
            }
            return one == null || past != null && past(one) ? null : one;
        }
        /// "Aviso: 1 dia antes" came to the screen, and "Aviso: 10 minutos antes" was there: the line that has the value of the request and speaks of the same thing. That line, or null.
        internal static string Valued(string request, ICollection<string> was, Sight seen)
        {
            if (seen == null || seen.Shut != null || was == null || Runner.Asks(request) || Wits.Asked(request) || Wits.Then(request) != null) return null; List<string> want = Values(request); if (want.Count != 1 || seen.Spots.Exists(delegate(Spot x) { return !x.Off && x.Kind == "botão" && Regex.IsMatch(Talk.Plain(x.Name ?? "").Trim(), "^(?:salvar|gravar|guardar|aplicar|confirmar|ok|enviar|save|apply|confirm|send)\\b"); })) return null; List<string> ask = Said(Landed.Wanted(request));
            foreach (Spot x in seen.Spots) { if (x.Kind == "campo" || x.Kind == "opção" || x.Kind == "caixa") continue; Match m = Regex.Match(x.Name ?? "", @"^([^:]{3,40}): (.{1,30})$"); if (!m.Success || was.Contains(x.Name) || !Holds(m.Groups[2].Value, want[0]) || Regex.IsMatch(Talk.Plain(x.Name), @"\b(?:nao|falta\w*|ainda|pendente|not|yet)\b") || !Core(Said(m.Groups[1].Value)).Exists(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); })) continue; return x.Name; } return null;
        }
        /// The program never takes away anything by its own idea: that a button has a word of the request is not enough when it erases and the request does not.
        internal static bool Harms(string request, string label)
        {
            Match m = Regex.Match(Talk.Plain(label ?? "").Trim(), "^(?:" + Undo_ + @")[a-z]*\b"); if (!m.Success) return false; return !Regex.IsMatch(Talk.Plain(Landed.Wanted(request)), @"\b(?:(?:" + Undo_ + @"|tir[aeo]|retir|limp|sum|livr|desist|acab|termin|fech|par[ae]|jog|clear|clean|close|stop)[a-z]*|some)\b") && !Regex.IsMatch(Talk.Plain(request ?? ""), @"\bnao (?:quero|vou|preciso|precisa) mais\b");
        }
        /// The one button that says almost only what the request says, with two of its things at least: there is nothing to look at before pressing it. Never one that sends, pays or erases.
        internal static string Clear(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request) || Wits.Asked(request)) return null; List<string> ask = Core(Said(Landed.Wanted(request))); string best = null; int most = 1; bool tie = false; foreach (Spot x in seen.Spots)
            {
                if (x.Off || string.IsNullOrEmpty(x.Name) || x.Kind != "botão" && x.Kind != "menu" && x.Kind != "opção" && x.Kind != "caixa" && x.Kind != "item") continue; List<string> own = Core(Said(x.Name)); int same = own.FindAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); }).Count; if (same < most || same < 2) continue; if (same == most && best != null) { tie = true; continue; } most = same; tie = false; best = same * 3 >= own.Count * 2 && !Chosen(x) && x.Kind != "item" ? x.Name : null; if (best == null) tie = true;
            }
            return best == null || tie || past(best) || Harms(request, best) || Regex.IsMatch(Talk.Plain(best), Guard.Risky) || Wits.Opposes(request, best) != null ? null : best;
        }
        /// Everything else here was tried: the only door that is left. null while there is more than one, or when it could do harm.
        internal static string Remaining(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request)) return null; List<Spot> all = seen.Spots.FindAll(delegate(Spot x) { return !x.Off && !string.IsNullOrEmpty(x.Name) && (x.Kind == "botão" || x.Kind == "menu" || x.Kind == "item") && !Regex.IsMatch(Talk.Plain(x.Name).Trim(), "^(?:voltar|fechar|cancelar|sair|back|close|cancel)$"); }), left = all.FindAll(delegate(Spot x) { return !past(x.Name); }); return all.Count < 2 || left.Count != 1 || Harms(request, left[0].Name) || Regex.IsMatch(Talk.Plain(left[0].Name), Guard.Risky) ? null : left[0].Name;
        }
        /// "Acha a receita de bolo de fubá", and "Bolo de fubá" was opened: the window has its name now, and there is nothing else to do. That name, or null.
        internal static string Arrived(string request, Step last, Sight before, Sight now)
        {
            string t = Talk.Plain(request ?? "").Trim(); if (last == null || last.Verb != "clicar" && last.Verb != "duplo" || before == null || now == null || now.Shut != null || !Wits.Single(request) || !Regex.IsMatch(t, @"^(?:(?:por favor|pode|agora|me|ai|quero|preciso)[ ,]+)*(?:ach|encontr|procur|busc|localiz|mostr|abr|find|show|open)[a-z]*\b") || Regex.IsMatch(t, @"\b(?:pra|para|to) [a-z]+(?:ar|er|ir)\b|\b(?:nao|sem|not|without)\b")) return null; Spot s = before.Spots.Find(delegate(Spot x) { return x.Name == last.Target && (x.Kind == "item" || x.Kind == "link"); }); if (s == null) return null;
            string head = Regex.Split(s.Name, @",|: | - ")[0].Trim(); List<string> ask = Said(request), own = Core(Said(head)); return own.Count == 0 || own.Count == 1 && own[0].Length < 5 || !own.TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); }) || (now.Title ?? "").IndexOf(head, StringComparison.OrdinalIgnoreCase) < 0 || (before.Title ?? "").IndexOf(head, StringComparison.OrdinalIgnoreCase) >= 0 ? null : head;
        }
        /// "Quero ser avisado se trocarem o portão", and the box "Mudança de portão" was pressed and is checked: it is as asked, and pressing it again would undo it. The name of the box, or null when the request turns something off, when another box could be the one, or when it still has to be saved.
        internal static string Marked(string request, Step last, Sight before, Sight now)
        {
            if (last == null || last.Verb != "clicar" || before == null || now == null || now.Shut != null || Runner.Asks(request) || Wits.Then(request) != null || Wits.Toward(request) < 0 || Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:nao|sem|tir\w*|remov\w*|para de|parar de|chega de|cancel\w*|escond\w*|ocult\w*|silenci\w*|not|without|stop|hide|remove)\b") || Regex.IsMatch(Talk.Plain(last.Target ?? "").Trim(), "^(?:nao|sem|ocultar|esconder|silenciar|desativar|desligar|bloquear|hide|mute|disable|block)\\b")) return null;
            Spot is_ = now.Spots.Find(delegate(Spot x) { return x.Kind == "caixa" && x.Name == last.Target; }), was = before.Spots.Find(delegate(Spot x) { return x.Kind == "caixa" && x.Name == last.Target; }); if (is_ == null || was == null || !Chosen(is_) || Chosen(was) || is_.Mark == null || now.Spots.Exists(delegate(Spot x) { return !x.Off && x.Kind == "botão" && Regex.IsMatch(Talk.Plain(x.Name ?? "").Trim(), "^(?:salvar|gravar|guardar|aplicar|confirmar|ok|concluir|save|apply|confirm|done)\\b"); })) return null;
            List<string> ask = Core(Said(request)), head = Said(now.Title); Func<Spot, int> same = delegate(Spot x) { return Core(Said(x.Name)).FindAll(delegate(string w) { return w.Length > 3 && !head.Exists(delegate(string h) { return Like(h, w); }) && ask.Exists(delegate(string a) { return Like(a, w); }); }).Count; }; int most = same(is_); return most == 0 || now.Spots.Exists(delegate(Spot x) { return x != is_ && x.Kind == "caixa" && same(x) >= most; }) ? null : is_.Name;
        }
        /// "Marcar 38 como lidas?" was answered with "Marcar como lidas", which says what the request says, and the question is gone.
        internal static bool Agreed(string request, Step last, Sight before, Sight now)
        {
            if (last == null || last.Verb != "clicar" || before == null || now == null || now.Shut != null || now.Spots.Count == 0 || Runner.Asks(request) || Wits.Then(request) != null || !Wits.Single(Landed.Wanted(request)) || !(before.Title ?? "").Contains("?") || (now.Title ?? "").Contains("?") || now.Spots.Exists(delegate(Spot x) { return x.Name == last.Target || x.Kind == "campo"; })) return false; List<string> ask = Core(Said(Landed.Wanted(request))), own = Core(Said(last.Target)); return own.Count > 1 && own.TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); });
        }
        const string Plan_ = @"\b(?:metas?|objetivos?|previst[oa]s?|previsao|planejad[oa]s?|esperad[oa]s?|estimad[oa]s?|ideal|limite|goal|target|planned|expected|estimated|limit)\b", Old_ = @"\b(?:antig[oa]s?|anterior(?:es)?|original|cancelad[oa]s?|old|previous|cancell?ed)\b";
        const string Moved_ = @"\b(?:adi(?:ou|aram|ado|ada|ei)|remarc\w+|reagend\w+|transferi\w+|mud(?:ou|aram|ado|ada)|troc(?:ou|aram|ado|ada)|nov[oa]|postponed|moved|rescheduled|changed|new)\b";
        static IEnumerable<string[]> Pairs(string screen) { foreach (Match m in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:texto|item) (([^:\r\n]{2,40}): (.+?))(?:\s*\[[^\]]*\])*\s*$")) yield return new string[] { m.Groups[1].Value, Talk.Plain(m.Groups[2].Value).Trim(), m.Groups[3].Value.Trim() }; }
        /// "Quanto sobrou?", with what came in and what went out: one less the other, and never what somebody hoped would be left. null when the screen says it by itself.
        internal static string Leftover(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"\b(?:quant[oa]s?|how (?:much|many))\b.*\b(?:sobr(?:ou|a|aram|am|ando)|rest(?:ou|a|am|aram)|left)\b") || Regex.IsMatch(t, @"\b(?:nao|not|" + Plan_.Substring(5))) return null; decimal into = 0, gone = 0; int ins = 0, outs = 0; string coin = null, unit = null; foreach (string[] p in Pairs(screen))
            {
                if (Regex.IsMatch(p[1], Plan_)) continue; if (Regex.IsMatch(p[1], @"\b(?:sobr\w+|saldo|rest\w+|disponivel|livre|left|balance|remaining|available|free)\b")) return null; Match m = Regex.Match(p[2], @"^(R\$|US\$|€|\$)? ?(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d{1,2}))? ?([\p{L}%]*)$"); if (!m.Success) continue; bool come = Regex.IsMatch(p[1], @"^(?:entrou|entradas?|receb\w+|receitas?|ganh\w+|mesada|salario|tinha|comprei|compramos|capacidade|orcamento|deposit\w+|income|received|had|budget|capacity)\b"), go = Regex.IsMatch(p[1], @"^(?:saiu|saidas?|gast\w+|despesas?|pag\w+|usad[oa]s?|usou|usei|consum\w+|spent|used|expenses?|paid)\b"); if (!come && !go) return null; /* another number, and nobody knows on which side it is */
                if (ins + outs > 0 && (coin != m.Groups[1].Value || !Wits.Twin_(unit, m.Groups[4].Value.ToLowerInvariant()))) return null; coin = m.Groups[1].Value; unit = m.Groups[4].Value.ToLowerInvariant(); decimal v = decimal.Parse(m.Groups[2].Value.Replace(".", "") + "." + (m.Groups[3].Success ? m.Groups[3].Value : "0"), System.Globalization.CultureInfo.InvariantCulture); if (come) { into += v; ins++; } else { gone += v; outs++; }
            }
            if (ins != 1 || outs == 0 || gone > into) return null; decimal left = into - gone; return coin != "" ? coin + " " + left.ToString("N2", Lang.Culture) + "." : left.ToString("0.##", Lang.Culture) + (unit == "" ? "" : " " + (unit.Length < 3 ? unit.ToUpperInvariant() : unit)) + ".";
        }
        /// "Pra quando ficou o que adiaram?", with the old date, the new one and the one of something else: the only line that says that it is the new one. null when there is none, or two.
        internal static string Newer(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"\b(?:quando|que (?:dia|data|horas?)|qual (?:e )?(?:o |a )?(?:nov[oa] )?(?:dia|data|horario|hora)|onde|when|what (?:day|date|time)|where)\b") || !Regex.IsMatch(t, Moved_) || Regex.IsMatch(t, @"\b(?:era|antes|antig\w+|was|before)\b")) return null; bool where = Regex.IsMatch(t, @"\b(?:onde|where)\b"); string one = null; bool old = false; foreach (string[] p in Pairs(screen)) { if (Regex.IsMatch(p[1], Old_)) { old = true; continue; } if (!Regex.IsMatch(p[1], @"^(?:nov[oa]|new|remarcad\w+|adiad\w+|agora|now)\b") || !where && !Regex.IsMatch(p[2], @"\d")) continue; if (one != null) return null; one = p[0]; } return one == null || !old && !Regex.IsMatch(Talk.Plain(one), "^nov|^new|^remarc|^adiad") ? null : one + ".";
        }
        /// The answer is of a line that tells what was planned, or what it was before, and the question did not ask for that. That line, or null.
        internal static string Stray(string request, string says, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Runner.Asks(request) || string.IsNullOrEmpty(says)) return null; List<string> given = new List<string>(); foreach (Match m in Regex.Matches(says, @"\d+(?:[.,:/]\d+)*")) given.Add(m.Value); if (given.Count != 1) return null; string bad = null; foreach (string[] p in Pairs(screen)) { if (!Regex.IsMatch(p[2], @"(?<![\d.,:/])" + Regex.Escape(given[0]) + @"(?![\d]|[.,:/]\d)")) continue; bool off = Regex.IsMatch(p[1], Plan_) && !Regex.IsMatch(t, Plan_) || Regex.IsMatch(p[1], Old_) && Regex.IsMatch(t, Moved_) && !Regex.IsMatch(t, @"\b(?:era|antes|antig\w+|was|before)\b"); if (!off || says.IndexOf(p[0], StringComparison.OrdinalIgnoreCase) >= 0 && says.Length > p[0].Length + 12) return null; bad = p[0]; } return bad;
        }
        /// The answer in the very words of the screen: "26 11" is "26/11" there, and "Molhinho de tomate" is "Molho de tomate". Only when one line alone can be the one; or else as it came.
        internal static string Copy(string says, string screen)
        {
            string s = (says ?? "").Trim(), bare = s.TrimEnd('.'); if (bare.Length < 4 || bare.Length > 80 || (screen ?? "").IndexOf(bare, StringComparison.OrdinalIgnoreCase) >= 0) return says; List<string> rows = new List<string>(); foreach (Match m in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:texto|item) (.+?)(?:\s*\[[^\]]*\])*\s*$")) rows.Add(m.Groups[1].Value);
            MatchCollection w = Regex.Matches(bare, @"[\p{L}\p{Nd}]+"); if (w.Count > 1 && Regex.IsMatch(bare, @"\d")) { List<string> k = new List<string>(); foreach (Match m in w) k.Add(Regex.Escape(m.Value)); string one = null; foreach (string row in rows) { Match m = Regex.Match(row, @"(?<![\p{L}\p{Nd}])" + string.Join(@"[^\p{L}\p{Nd}]{1,3}", k.ToArray()) + @"(?![\p{L}\p{Nd}])", RegexOptions.IgnoreCase); if (!m.Success) continue; if (one != null && one != m.Value) return says; one = m.Value; } return one ?? says; }
            if (w.Count < 2 || w.Count > 6) return says; string near = null; string plain = Talk.Plain(screen); foreach (string row in rows) { string name = Regex.Split(row, @", |: ")[0].Trim(); MatchCollection o = Regex.Matches(name, @"[\p{L}\p{Nd}]+"); if (o.Count != w.Count) continue; int off = 0; bool ok = true; for (int i = 0; i < o.Count && ok; i++) { string a = Talk.Plain(w[i].Value), b = Talk.Plain(o[i].Value); if (a == b) continue; off++; ok = a.Length > 4 && b.Length > 4 && a.Substring(0, 4) == b.Substring(0, 4) && !Regex.IsMatch(plain, @"\b" + Regex.Escape(a) + @"\b"); } if (!ok || off != 1) continue; if (near != null) return says; near = name; } return near == null ? says : near + ".";
        }
    }
}
