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
        static string Stem_(string w) { return Regex.Replace(w, "(?:ao|oes|aes|aos)$|(?<=[aeou])(?:l|is)$", ""); }
        /// What the person wants, without the part that is only about what is not wanted: "um dia antes, 10 minutos não adianta" is one day.
        internal static string Want(string request)
        {
            string[] all = Regex.Split(Talk.Plain(request ?? ""), @"(?<=[,.;:!])\s|\b(?:mas|porem|but)\b"); List<string> l = new List<string>(); foreach (string c in all) if (!Regex.IsMatch(c, @"\b(?:nao|nem|not|don't)\b")) l.Add(c); return Landed.Wanted(l.Count == 0 || string.Join("", l.ToArray()).Trim().Length < 4 ? request : string.Join(" ", l.ToArray()));
        }
        internal static bool Like(string a, string b) { return Wits.Twin_(a, b) || a.Length > 4 && b.Length > 4 && a != Stem_(a) && Stem_(a).Length > 3 && Stem_(a) == Stem_(b) || a.Length > 3 && b.Length > 3 && !char.IsDigit(a[0]) && a.TrimEnd('s').TrimEnd('a', 'o', 'e') == b.TrimEnd('s').TrimEnd('a', 'o', 'e'); }
        static List<string> Core(List<string> l) { return l.FindAll(delegate(string w) { return !Dull_.IsMatch(w) && (w.Length > 2 || char.IsDigit(w[0])); }); }
        /// Each number that is wanted, with the word after it: "1 dia". A number with a comma needs no word.
        static List<string> Values(string request)
        {
            List<string> w = Said(Want(request)), l = new List<string>(); for (int i = 0; i < w.Count; i++) { if (!char.IsDigit(w[i][0])) continue; if (Regex.IsMatch(w[i], @"^\d+,\d+$")) l.Add(w[i]); else if (i + 1 < w.Count && (w[i] != "1" || Regex.IsMatch(w[i + 1], "^(?:segundo|minuto|hora|dia|semana|mes|ano|litro|quilo|metro|grau|day|hour|minute|week|month|year)")) /* "um aviso" is only an article */ && w[i + 1].Length > 2 && !Dull_.IsMatch(w[i + 1]) && !char.IsDigit(w[i + 1][0])) l.Add(w[i] + " " + w[i + 1]); } return l;
        }
        static bool Holds(string text, string value)
        {
            List<string> w = Said(text); string[] v = value.Split(' '); for (int i = 0; i < w.Count; i++) if (w[i] == v[0] && (v.Length == 1 || i + 1 < w.Count && Like(w[i + 1], v[1]))) return true; return false;
        }
        static bool Chosen(Spot x) { return x.Mark != null && !x.Mark.StartsWith("des", StringComparison.Ordinal); }
        /// "Um dia antes", with "10 minutos antes" chosen and "1 dia antes" beside it: the choice that has the value of the request and nothing that the request does not say. Its name, or null when it is chosen already or more than one has it.
        internal static string Due(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request) || Wits.Asked(request)) return null; List<string> want = Values(request); if (want.Count == 0) return null; List<string> ask = Said(Want(request)); string one = null; foreach (Spot x in seen.Spots)
            {
                if (x.Off || string.IsNullOrEmpty(x.Name) || x.Kind != "opção" && x.Kind != "caixa" || !want.Exists(delegate(string v) { return Holds(x.Name, v); }) || !Core(Said(x.Name)).TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); })) continue; if (Chosen(x) || one != null) return null; one = x.Name;
            }
            return one == null || past != null && past(one) ? null : one;
        }
        /// "Aviso: 1 dia antes" came to the screen, and "Aviso: 10 minutos antes" was there: the line that has the value of the request and speaks of the same thing. That line, or null.
        internal static string Valued(string request, ICollection<string> was, Sight seen)
        {
            if (seen == null || seen.Shut != null || was == null || Runner.Asks(request) || Wits.Asked(request) || Wits.Then(request) != null) return null; List<string> want = Values(request); if (want.Count != 1 || seen.Spots.Exists(delegate(Spot x) { return !x.Off && x.Kind == "botão" && Regex.IsMatch(Talk.Plain(x.Name ?? "").Trim(), "^(?:salvar|gravar|guardar|aplicar|confirmar|ok|enviar|save|apply|confirm|send)\\b"); })) return null; List<string> ask = Said(Want(request));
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
            if (seen == null || seen.Shut != null || Runner.Asks(request) || Wits.Asked(request)) return null; List<string> ask = Core(Said(Want(request))); string best = null; int most = 1; bool tie = false; foreach (Spot x in seen.Spots)
            {
                if (x.Off || string.IsNullOrEmpty(x.Name) || x.Kind != "botão" && x.Kind != "menu" && x.Kind != "opção" && x.Kind != "caixa" && x.Kind != "item") continue; List<string> own = Core(Said(x.Name)); int same = own.FindAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); }).Count; if (same < most || same < 2) continue; if (same == most && best != null) { tie = true; continue; } most = same; tie = false; best = same * 3 >= own.Count * 2 && !Chosen(x) && x.Kind != "item" ? x.Name : null; if (best == null) tie = true;
            }
            return best == null || tie || past(best) || Harms(request, best) || Regex.IsMatch(Talk.Plain(best), Guard.Risky) || Wits.Opposes(request, best) != null ? null : best;
        }
        /// The door that starts with the verb of the request, said in the same way or in another. When there is more than one, "some com a linha dessa tabela" takes away the line: the table only says where it is. sole: with no other word of the request in it, only when it is the only one.
        internal static string Verb(string request, Sight seen, Predicate<string> past, bool sole)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request) || Wits.Asked(request)) return null; string want = (Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:em vez d[eoa]|no lugar d[eoa]|instead of)\b") ? "troca, " : "") + Want(request); List<string> doors = Wits.Doors(seen, past); foreach (Spot x in seen.Spots) if (!x.Off && (x.Kind == "botão" || x.Kind == "menu") && !string.IsNullOrEmpty(x.Name) && Regex.IsMatch(Talk.Plain(x.Name).Trim(), "^(?:" + Undo_ + ")") && !doors.Contains(x.Name) && !past(x.Name)) doors.Add(x.Name); List<string> kin = doors.FindAll(delegate(string d) { return Landed.Meant(want, new List<string> { d }) != null; }); if (kin.Count == 0) return null; List<string> what = Core(Said(Regex.Replace(want, @"\b[nd](?:ess|est|aquel)[aei]s? [a-z]+", " "))), own = kin.FindAll(delegate(string d) { List<string> w = Core(Said(d)); return w.Count > 1 && w.GetRange(1, w.Count - 1).Exists(delegate(string o) { return what.Exists(delegate(string a) { return Like(a, o); }); }); }); return own.Count == 1 ? own[0] : own.Count == 0 && sole && kin.Count == 1 && Core(Said(kin[0])).Count < 3 ? kin[0] : null;
        }
        /// Everything else here was tried: the only door that is left. null while there is more than one, or when it could do harm.
        internal static string Remaining(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null) return null; List<Spot> all = seen.Spots.FindAll(delegate(Spot x) { return !x.Off && !string.IsNullOrEmpty(x.Name) && (x.Kind == "botão" || x.Kind == "menu" || x.Kind == "item") && !Regex.IsMatch(Talk.Plain(x.Name).Trim(), "^(?:voltar|fechar|cancelar|sair|back|close|cancel)$"); }), left = all.FindAll(delegate(Spot x) { return !past(x.Name); }); return all.Count < 2 || left.Count != 1 || Harms(request, left[0].Name) || Regex.IsMatch(Talk.Plain(left[0].Name), Guard.Risky) ? null : left[0].Name;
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
            if (last == null || last.Verb != "clicar" || before == null || now == null || now.Shut != null || Runner.Asks(request) || Wits.Then(request) != null || Wits.Toward(request) < 0 || Wits.Toward(request) == 0 && !Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:quer\w+|gostaria|me avis\w+|mostr\w+|marc\w+|bot[ae]\w*|poe|ponha|coloc\w+|inclu\w+|permit\w+|precis\w+|want|show|add|include|allow|need)\b") || Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:nao|sem|tir\w*|remov\w*|para de|parar de|chega de|cancel\w*|escond\w*|ocult\w*|silenci\w*|not|without|stop|hide|remove)\b") || Regex.IsMatch(Talk.Plain(last.Target ?? "").Trim(), "^(?:nao|sem|ocultar|esconder|silenciar|desativar|desligar|bloquear|hide|mute|disable|block)\\b")) return null;
            Spot is_ = now.Spots.Find(delegate(Spot x) { return x.Kind == "caixa" && x.Name == last.Target; }), was = before.Spots.Find(delegate(Spot x) { return x.Kind == "caixa" && x.Name == last.Target; }); if (is_ == null || was == null || !Chosen(is_) || Chosen(was) || is_.Mark == null || now.Spots.Exists(delegate(Spot x) { return !x.Off && x.Kind == "botão" && Regex.IsMatch(Talk.Plain(x.Name ?? "").Trim(), "^(?:salvar|gravar|guardar|aplicar|confirmar|ok|concluir|save|apply|confirm|done)\\b"); })) return null;
            List<string> ask = Core(Said(request)), head = Said(now.Title); Func<Spot, int> same = delegate(Spot x) { return Core(Said(x.Name)).FindAll(delegate(string w) { return w.Length > 3 && !head.Exists(delegate(string h) { return Like(h, w); }) && ask.Exists(delegate(string a) { return Like(a, w); }); }).Count; }; int most = same(is_); return most == 0 || now.Spots.Exists(delegate(Spot x) { return x != is_ && x.Kind == "caixa" && same(x) >= most; }) ? null : is_.Name;
        }
        /// "Marcar 38 como lidas?" was answered with "Marcar como lidas", which says what the request says, and the question is gone.
        internal static bool Agreed(string request, Step last, Sight before, Sight now)
        {
            if (last == null || last.Verb != "clicar" || before == null || now == null || now.Shut != null || now.Spots.Count == 0 || Runner.Asks(request) || Wits.Then(request) != null || !Wits.Single(Landed.Wanted(request)) || !(before.Title ?? "").Contains("?") || (now.Title ?? "").Contains("?") || now.Spots.Exists(delegate(Spot x) { return x.Name == last.Target || x.Kind == "campo"; })) return false; List<string> ask = Core(Said(Landed.Wanted(request))), own = Core(Said(last.Target)); return own.Count > 1 && own.TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); });
        }
        const string Plan_ = @"\b(?:metas?|objetivos?|previst[oa]s?|previsao|planejad[oa]s?|esperad[oa]s?|estimad[oa]s?|goal|target|planned|expected|estimated)\b", Old_ = @"\b(?:antig[oa]s?|anterior(?:es)?|original|cancelad[oa]s?|old|previous|cancell?ed)\b";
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
        const string No_ = @"\b(?:nao|sem|proibid\w+|interditad\w+|fechad\w+|indisponive\w+|esgotad\w+|negad\w+|bloquead\w+|suspens\w+|cancelad\w+|em (?:analise|andamento|preparo|transito)|pendente\w*|aguardando|previst\w+|not|closed|forbidden|unavailable|pending)\b", Yes_ = @"\b(?:sim|pront[oa]s?|concluid\w+|chegou|ready|liberad\w+|permitid\w+|abert\w+|disponive\w+|aceit\w+|inclus\w+|incluid\w+|gratis|livres?|yes|open|allowed|available|included|free)\b";
        /// "Caminhão passa na ponte?", with "Caminhões: proibido"; "aceita vale?", with "Aceita: dinheiro, vale" and "Não aceita: cheque"; "tem tomada?", with "Tomadas: 8". The only line that decides it, with the yes or the no in front. null when two do, or when the question itself is turned around.
        internal static string Allowed(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Wits.Closed(request) || Regex.IsMatch(t, No_) || Regex.IsMatch(t, @"\b(?:so|somente|apenas|only|todos|todas|all|depois|antes|ate|\d+)\b")) return null; List<string> ask = Core(Said(Regex.Replace(t, @"\b[nd](?:ess|est|aquel)[aei]s? [a-z]+", " "))); string one = null; bool yes = false; foreach (Match r in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:texto|item) (.+?)(?:\s*\[[^\]]*\])*\s*$"))
            {
                string row = r.Groups[1].Value.TrimEnd('.'), p = Talk.Plain(row); bool is_; Match l = Regex.Match(p, @"^(?:(?!so |somente |apenas |only |nao |not )([a-z]+) )?(so |somente |apenas |only )?(nao |not )?(aceit|cobr|inclu|serv|atend|permit|receb|entreg|oferec|tem|accept|cover|serve|allow)[a-z]*:? (.+)$"), k = Regex.Match(p, @"^([^:,]{3,40})[:,] (.+)$"); if (l.Success)
                {
                    if (!Regex.IsMatch(t, @"\b" + l.Groups[4].Value) && !(l.Groups[4].Value == "aceit" && Regex.IsMatch(t, @"\bpag(?:ar|a|o|amento)\b"))) continue; List<string> verb = ask.FindAll(delegate(string w) { return !Regex.IsMatch(w, "^(?:" + l.Groups[4].Value + "|pag|dar?$|pode|poss|aqui)"); }); List<List<string>> parts = new List<List<string>>(); foreach (string part in Regex.Split(l.Groups[5].Value, @",| e | ou | and | or |;")) parts.Add(Core(Said(part)).FindAll(delegate(string w) { return !char.IsDigit(w[0]); })); bool has = parts.Exists(delegate(List<string> x) { return x.Count > 0 && Like(x[0], x[0]) && x.FindAll(delegate(string w) { return verb.Exists(delegate(string a) { return Like(a, w); }); }).Count == Math.Min(x.Count, x.Count > 2 ? 1 : x.Count) && verb.Exists(delegate(string a) { return Like(a, x[0]); }); }); if (!has && !l.Groups[2].Success) continue; if (!has && verb.Count == 0) continue; is_ = has != l.Groups[3].Success;
                }
                else if (k.Success)
                {
                    List<string> name = Core(Said(k.Groups[1].Value)); if (name.Count == 0 || !Regex.IsMatch(k.Groups[1].Value, "^(?:situacao|status|estado|state)$") && !name.TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); })) continue; List<string> rest = ask.FindAll(delegate(string a) { return !name.Exists(delegate(string w) { return Like(a, w); }); }); bool list = Regex.IsMatch(k.Groups[2].Value, @",| e | and ") && !char.IsDigit(k.Groups[2].Value[0]) && Array.Exists(Regex.Split(k.Groups[2].Value, @",| e | and "), delegate(string part) { List<string> w = Core(Said(part)); return w.Count > 0 && w.TrueForAll(delegate(string x) { return rest.Exists(delegate(string a) { return Like(a, x); }); }); }); bool no = Regex.IsMatch(k.Groups[2].Value, No_), ok = Regex.IsMatch(k.Groups[2].Value, Yes_); Match n = Regex.Match(k.Groups[2].Value, @"^(\d{1,5})\b(?![.,:/]\d)"); if (no && ok && !Regex.IsMatch(k.Groups[2].Value, "^(?:nao|not)\\b")) return null; if (no) is_ = false; else if (ok || list) is_ = true; else if (n.Success && Regex.IsMatch(t, @"\b(?:tem|ha|existe\w*|is there|are there)\b") && !Regex.IsMatch(t, @"\b(?:tem|ha) [a-z]+ (?:com|de|sem|que)\b") && !Regex.IsMatch(k.Groups[2].Value, @"\b(?:quebrad\w+|desligad\w+|ocupad\w+|broken|busy)\b")) is_ = int.Parse(n.Groups[1].Value) > 0; else continue;
                }
                else continue; if (one != null) return null; one = row; yes = is_;
            }
            return one == null ? null : (yes ? Lang.T("Sim") : Lang.T("Não")) + ". " + one + ".";
        }
        /// "Quem canta o solo?", "que horas é o embarque?", "quanto é a multa?": the only line whose name is wholly in the question, when what it says is of the kind that was asked for: a name, a time or a day, an amount.
        internal static string Labelled(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); Match q = Regex.Match(t, @"^\W*(?:(?:e|a|ate|as|pra|para|de|com) )?(quem|who|que horas?|quando|que dia|what time|when|quanto (?:e|custa|ta|esta|sai|fica)|how much is)\b"); if (!q.Success || Regex.IsMatch(t, @"\b(?:nao|not|mais|menos|most|least|depois|antes|apos|falta\w*|sobr\w+|before|after|until|total|junt\w+)\b") || Regex.IsMatch(t, Moved_)) return null; string k = q.Groups[1].Value; bool who = Regex.IsMatch(k, "^(?:quem|who)$"), day = Regex.IsMatch(k, "^(?:quando|que dia|when)$"), cost = Regex.IsMatch(k, "^(?:quanto|how much)"); List<string> ask = Core(Said(t)); string one = null; int rows = 0; foreach (string[] p in Pairs(screen))
            {
                string v = p[2]; bool fits = who ? Regex.IsMatch(v, @"^\p{Lu}[\p{L} ]{1,40}$") : cost ? Regex.IsMatch(v, @"^(?:R\$|US\$|€|\$) ?\d[\d.,]*$") : Regex.IsMatch(v, @"^\d{1,2}:\d{2}\b") || day && Regex.IsMatch(v, @"^\d{1,2}/\d{1,2}\b"); if (!fits) continue; rows++; List<string> l = Core(Said(p[1])); if (l.Count == 0 || !l.TrueForAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); })) continue; if (one != null) return null; one = p[0];
            }
            return rows < 2 ? null : one;
        }
        static readonly string[] Months_ = { "janeiro", "fevereiro", "marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro" };
        const string Now_ = @"\b(?:hoje|agora|atual(?:mente)?|(?:este|esse|neste|nesse) (?:mes|ano)|now|today|current|this (?:month|year))\b", Then_ = @"\b(?:antes|inicio|comeco|inicial|primeir[oa]|ontem|passad[oa]|anterior|before|start|initial|last|previous|yesterday|(?:em|in|no fim de) (?:janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro))\b", Have_ = @"\b(?:voce tem|tenho|seu saldo|saldo|seus|suas|juntad\w+|juntou|ja|you have|your|so far)\b";
        /// What is between two amounts of the same kind, when the question asks how much it went up or down, how much is missing, or how much is saved. Which two: the only ones there are, or the one of now and the one of before, or what the person has and the thing that was named. The program does the sum; in any doubt it says null.
        internal static string Gap(string request, string screen)
        {
            string t = Talk.Plain(request ?? ""); if (!Regex.IsMatch(t, @"\b(?:quant[oa]s?|how (?:much|many|long))\b") || Regex.IsMatch(t, @"%|\bpor ?cento\b|\bporcentagem\b|\b(?:nao|not)\b")) return null; Match turn = Regex.Match(t, @"\b(?:(subi\w*|cresce\w*|aument\w*|engord\w*|encarec\w*|avanc\w*|ganhou|grew|gained|rose|increased)|(baix\w*|caiu|cairam|diminu\w*|emagrec\w*|perde\w*|lost|dropped|fell))\b"); bool lack = Regex.IsMatch(t, @"\b(?:falta\w*|juntar|ainda (?:preciso|tenho que)|preciso ainda|(?:more|still) .*need|until)\b"), save = Regex.IsMatch(t, @"\b(?:economiz\w+|poup\w+|desconto|diferenca|a mais|a menos|mais (?:caro|cara|barato|barata)|save|difference)\b"); if ((turn.Success ? 1 : 0) + (lack ? 1 : 0) + (save ? 1 : 0) != 1) return null;
            List<string> rows = new List<string>(), unit = new List<string>(), show = new List<string>(); List<decimal> v = new List<decimal>(); foreach (Match r in Regex.Matches(screen ?? "", @"(?m)^\s*(?:\d+ )?(?:texto|item) (.+?)(?:\s*\[[^\]]*\])*\s*$"))
            {
                string row = r.Groups[1].Value; Match c = Regex.Match(row, @"^[^:]{2,30}: (\d{1,2}):(\d{2})$"); if (c.Success) { rows.Add(Talk.Plain(row)); unit.Add("clock"); show.Add(""); v.Add(int.Parse(c.Groups[1].Value) * 60 + int.Parse(c.Groups[2].Value)); continue; } MatchCollection n = Regex.Matches(row, @"(R\$|US\$|€|\$) ?(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d{1,2}))?"); if (n.Count == 0) n = Regex.Matches(row, @"(?<![\d.,:/])()(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d{1,2}))?(?![\d:/%]|[.,]\d) (\p{L}+)"); if (n.Count != 1) continue; string u = n[0].Groups[1].Value != "" ? n[0].Groups[1].Value : Talk.Plain(n[0].Groups[4].Value); if (u.Length > 1 && Dull_.IsMatch(u)) continue; if (Regex.IsMatch(Talk.Plain(row), @"\b(?:cada|por mes|mensal|each|per)\b|\d ?x\b|\b(?:parcelas|vezes|installments|payments) (?:de|of)\b")) return null; rows.Add(Talk.Plain(row)); unit.Add(u); show.Add(n[0].Groups[1].Value != "" ? "" : n[0].Groups[4].Value); v.Add(decimal.Parse(n[0].Groups[2].Value.Replace(".", "") + "." + (n[0].Groups[3].Success ? n[0].Groups[3].Value : "0"), System.Globalization.CultureInfo.InvariantCulture));
            }
            Func<string, string, bool> one_ = delegate(string a, string b) { return a == b || Wits.Twin_(a, b); }; string kind = null; for (int i = 0; i < unit.Count; i++) for (int j = i + 1; j < unit.Count; j++) if (one_(unit[i], unit[j])) { if (kind != null && !one_(kind, unit[i])) return null; kind = unit[i]; } if (kind == null) return null; List<string> ask = Core(Said(t)); Match thing = Regex.Match(t, @"\bquant[oa]s ([a-z]{4,})"); if (kind.Length > 2 && kind != "clock" && thing.Success && !Regex.IsMatch(thing.Groups[1].Value, "^(?:ainda|mais|falta)") && !Like(thing.Groups[1].Value, kind)) return null;
            List<int> l = new List<int>(); for (int i = 0; i < unit.Count; i++) if (one_(unit[i], kind)) l.Add(i); int a_ = -1, b_ = -1; Func<string, int> only = delegate(string of) { List<int> x = l.FindAll(delegate(int i) { return Regex.IsMatch(rows[i], of); }); return x.Count == 1 ? x[0] : -1; }; Func<int, int> named = delegate(int but) { List<int> x = l.FindAll(delegate(int i) { return i != but && Core(Said(rows[i])).Exists(delegate(string w) { return !one_(w, kind) && !char.IsDigit(w[0]) && ask.Exists(delegate(string q) { return Like(q, w); }); }); }); return x.Count == 1 ? x[0] : -1; };
            if (turn.Success) { a_ = only(Now_); if (a_ < 0) return null; int month = Array.FindIndex(Months_, delegate(string m) { return rows[a_].StartsWith(m, StringComparison.Ordinal); }); b_ = month >= 0 && l.Count > 2 ? only("^" + Months_[(month + 11) % 12] + @"\b") : l.Count == 2 ? l[0] == a_ ? l[1] : l[0] : only(Then_); if (b_ < 0 || b_ == a_) return null; if (turn.Groups[2].Success) { int x = a_; a_ = b_; b_ = x; } }
            else if (lack) { b_ = only(kind == "clock" ? Now_ : Have_); if (b_ < 0) return null; a_ = named(b_); if (a_ < 0) return null; }
            else { if (l.Count != 2) return null; a_ = v[l[0]] > v[l[1]] ? l[0] : l[1]; b_ = a_ == l[0] ? l[1] : l[0]; }
            decimal d = v[a_] - v[b_]; if (d <= 0) return null; return kind == "clock" ? Abacus.Lasts_(d) + "." : show[a_] == "" ? kind + " " + d.ToString("N2", Lang.Culture) + "." : d.ToString("0.##", Lang.Culture) + " " + show[a_] + ".";
        }
        /// A question, and it clicked on a line that opens nothing: it was pointing at the answer. The line, with the yes or the no in front when that was the question. null when the click led somewhere.
        internal static string Pointed(string request, Step last, Sight before, Sight now)
        {
            if (last == null || last.Verb != "clicar" && last.Verb != "duplo" || before == null || now == null || now.Shut != null || before.Mark != now.Mark || !Runner.Asks(request) || Wits.Asked(request)) return null; Spot s = now.Spots.Find(delegate(Spot x) { return x.Name == last.Target && (x.Kind == "item" || x.Kind == "texto" || x.Kind == "caixa"); }); if (s == null) return null; string t = Talk.Plain(request), screen = now.List(6000); if (Regex.IsMatch(t, @"\b(?:quant[oa]s|how many|por ?que|como|why|how)\b") || Regex.IsMatch(t, @"\bquanto\b") && (!Regex.IsMatch(s.Name, @"\d") || Wits.Reckons(request) || Values(request).Count > 0 || Regex.IsMatch(t, @"\b(?:\d+|duas|dois|tres|quatro|cinco|seis|se|total|tudo|juntos?|two|three|if|all)\b")) || !Typed(request, s.Name) || Stray(request, s.Name, screen) != null) return null;
            if (!Wits.Closed(request)) return s.Name.TrimEnd('.') + "."; string p = Talk.Plain(s.Name); bool no = Regex.IsMatch(p, No_), yes = Regex.IsMatch(p, Yes_); return no == yes || Regex.IsMatch(t, No_) ? null : (yes ? Lang.T("Sim") : Lang.T("Não")) + ". " + s.Name.TrimEnd('.') + ".";
        }
        /// Is the answer of the kind that was asked for? Money for what is paid, an hour for "que horas", a day for "quando", and not only a number for "quem".
        internal static bool Typed(string request, string says)
        {
            string t = Talk.Plain(request ?? ""), s = Talk.Plain(says ?? ""); if (Regex.IsMatch(s, @"\b(?:nao|sem|nada|nenhum\w*|gratis|gratuit\w+|not|none|free)\b")) return true; if (Regex.IsMatch(t, @"\bquanto\b[^,;]*\b(?:pag(?:ar|o|a|ei|amos)|custa|custou|gast(?:ei|ou|amos|ar))\b|\bhow much\b[^,;]*\b(?:pay|cost|spent)\b")) { Match n = Regex.Match(s, @"\d+(?:[.,]\d+)* ?([a-z%]*)"); return n.Success && (Regex.IsMatch(s, @"r\$|us\$|\$|€|\b(?:reais|real|dolar\w*|euros?)\b") || n.Groups[1].Value == ""); }
            if (Regex.IsMatch(t, @"\b(?:que horas?|what time)\b")) return Regex.IsMatch(s, @"\d ?(?::|h\b|hora)|\b(?:meio dia|meia noite|noon|midnight|tarde|manha|noite)\b|\d{1,2}h\d|^\W*(?:as )?\d{1,2}\W*$"); if (Regex.IsMatch(t, @"^\W*(?:(?:e|pra|para|desde|ate) )?(?:quando|que dia|when|what day)\b")) return Regex.IsMatch(s, @"\d|\b(?:hoje|amanha|ontem|segunda|terca|quarta|quinta|sexta|sabado|domingo|semana|mes|ano|today|tomorrow|yesterday|\w+day|week|month|year|agora|now|janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro)\b"); if (Regex.IsMatch(t, @"^\W*(?:(?:e|de|com|pra|para) )?(?:quem|who)\b")) return Regex.IsMatch(s, "[a-z]{2}"); return true;
        }
        /// A program is set and stands still, with "Iniciar" there: "põe pra lavar no delicado" asks for the washing, and not only for the choice. The button, or null when the request was only to choose.
        internal static string Unstarted(string request, Step last, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || last == null || last.Verb != "clicar" || Runner.Asks(request) || Wits.Asked(request) || Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:escolh\w*|selecion\w*|mud\w*|troc\w*|alter\w*|deix\w*|configur\w*|nao|sem|so depois|choose|select|change|not|without)\b")) return null; List<Spot> go = seen.Spots.FindAll(delegate(Spot x) { return !x.Off && x.Kind == "botão" && Regex.IsMatch(Talk.Plain(x.Name ?? "").Trim(), "^(?:iniciar|comecar|dar partida|start|begin)(?: [a-z]+)?$"); }); return go.Count != 1 || past(go[0].Name) || !seen.Spots.Exists(delegate(Spot x) { return x.Kind == "texto" && Regex.IsMatch(Talk.Plain(x.Name ?? ""), @"\b(?:parad\w+|pausad\w+|desligad\w+|aguardando|nao iniciad\w+|em espera|stopped|idle|paused|waiting)\b"); }) ? null : go[0].Name;
        }
        /// The option it chose is the one the request speaks of, "Padrão" for "o tema normal" too, and the button that makes it count is there: pressing anything else would lose it. The button, or null.
        internal static string Keep(string request, Step last, Sight seen, Predicate<string> past)
        {
            if (last == null || last.Verb != "clicar" || seen == null || seen.Shut != null || Runner.Asks(request) || Wits.Asked(request)) return null; string b = Wits.Unsaved(request, last.Target, seen, delegate(string n) { return false; } /* it may have been pressed for the choice before this one */); if (b == null) return null; List<string> ask = Core(Said(Want(request))); Func<string, int> same = delegate(string n) { return Core(Said(n)).FindAll(delegate(string w) { return ask.Exists(delegate(string a) { return Like(a, w); }); }).Count; }; int most = same(last.Target); return most == 0 || seen.Spots.Exists(delegate(Spot x) { return x.Kind == "opção" && x.Name != last.Target && same(x.Name) >= most; }) ? null : b;
        }
        /// "As que ainda não paguei", and it went to "Só pagas": a word of the button is the very one that the request denies.
        internal static bool Denies(string request, string label)
        {
            string p = Talk.Plain(label ?? ""); if (Regex.IsMatch(p, @"\b(?:nao|sem|not|without)\b")) return false; foreach (Match m in Regex.Matches(Talk.Plain(request ?? ""), @"\b(?:ainda nao|nao|not|haven.?t|didn.?t) (?:(?:foi|foram|esta|estao|tem|e|sao|o|a|os|as|foi|been|yet) )*([a-z]{4,})")) { string root = m.Groups[1].Value; if (root.Length > 5) root = root.Substring(0, root.Length - 2); root = Regex.Replace(root, "gu?$", "g"); if (root.Length < 3 || Regex.IsMatch(m.Groups[1].Value, "^(?:quero|queria|preciso|precisa|gosto|mais|muito|pode|posso|para|esse|essa|deixa)$")) continue; if (Core(Said(p)).Exists(delegate(string w) { return w.StartsWith(root.TrimEnd('u'), StringComparison.Ordinal); })) return true; } return false;
        }
        /// The only other choice of the same list, when the one it went for is refused, or when the request is to switch and there are two of them. Its name, or null.
        internal static string Other(string request, string but, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null) return null; List<Spot> all = seen.Spots.FindAll(delegate(Spot x) { return x.Kind == "opção" && !x.Off && !string.IsNullOrEmpty(x.Name); }), l = all.FindAll(delegate(Spot x) { return x.Name != but && !Chosen(x) && !past(x.Name) && !Denies(request, x.Name); }); return all.Count < 2 || l.Count != 1 ? null : l[0].Name;
        }
        internal static string Switch(string request, Sight seen, Predicate<string> past)
        {
            if (seen == null || seen.Shut != null || Runner.Asks(request) || !Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:troc(?:a|ar|ue)|invert(?:e|er|a)|alterna|alternar|switch|swap|flip)\b")) return null; List<Spot> all = seen.Spots.FindAll(delegate(Spot x) { return x.Kind == "opção" && !x.Off; }); return all.Count != 2 || !Chosen(all[0]) && !Chosen(all[1]) || Chosen(all[0]) && Chosen(all[1]) ? null : Other(request, null, seen, past);
        }
        /// The button only opened the page that has its name, nothing was said there, and there is more than one thing to choose from: the way is open and nothing was done. What to say, or null.
        internal static string Way(string request, Step last, Sight before, Sight now, ICollection<string> was)
        {
            if (last == null || last.Verb != "clicar" || before == null || now == null || now.Shut != null || Runner.Asks(request) || Wits.Asked(request) || string.IsNullOrEmpty(last.Target) || Regex.IsMatch(Talk.Plain(request ?? "").Trim(), @"^(?:(?:por favor|pode|agora|me|ai|quero|preciso)[ ,]+)*(?:abr|entr|vai|va|mostr|ach|encontr|procur|ver|open|go|show|find)[a-z]*\b")) return null; Spot s = before.Spots.Find(delegate(Spot x) { return x.Name == last.Target; }); if (s == null || s.Kind != "botão" && s.Kind != "menu" || (now.Title ?? "").IndexOf(last.Target, StringComparison.OrdinalIgnoreCase) != 0 || (before.Title ?? "").IndexOf(last.Target, StringComparison.OrdinalIgnoreCase) == 0) return null; if (now.Spots.Exists(delegate(Spot x) { return x.Kind == "texto" && !was.Contains(x.Name); }) || now.Spots.FindAll(delegate(Spot x) { return !x.Off && (x.Kind == "botão" || x.Kind == "menu" || x.Kind == "opção" || x.Kind == "caixa") && !Regex.IsMatch(Talk.Plain(x.Name ?? "").Trim(), "^(?:voltar|fechar|cancelar|back|close|cancel)$"); }).Count < 2) return null; return "“" + Spot.Short(last.Target, 40) + "” só abriu esta parte, e nada foi escolhido aqui ainda";
        }
        /// The very words to be written, when the request gives them: after "escrito", "chamada", "com o nome", or after "que" when what comes before says only where: "bota no mural que amanhã tem ensaio". null when it does not.
        internal static string Quoted(string request)
        {
            string r = (request ?? "").Trim().TrimEnd('.', '!'); Match m = Regex.Match(r, @"\b(?:escrit[oa]s?|dizendo(?: que)?|chamad[oa]s?|(?:com o|de) nome(?: de)?|com o (?:texto|título)|written|saying|called|named)\s*:?\s+[“""']?([^,;:“”""\r\n]{2,120})[”""']?$", RegexOptions.IgnoreCase); if (!m.Success) m = Regex.Match(r, @"^(?:(?:por favor|pode|agora),? )?(?:bota|bote|põe|ponha|coloca|coloque|posta|poste|publica|publique|escreve|escreva|anota|anote|avisa|avise|put|post|write) (?:aí )?(?:no|na|nos|nas|pro|pra|pros|pras|ao|à|em|on|in|to) (?:(?!\bque\b|\bthat\b)[^,;:\r\n]){2,50}? (?:que|that) ([^;:\r\n]{4,200})$", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.Trim() : null;
        }
        /// What was written, words of the request, was kept, and a new line of the screen has it: "Peso, 68 kg, hoje". That line, or null while there is still a field to fill in.
        internal static string Written(string request, List<Step> done, ICollection<string> was, Sight seen)
        {
            if (done == null || done.Count < 2 || seen == null || seen.Shut != null || was == null || Runner.Asks(request) || Wits.Then(request) != null || !Wits.Single(Quoted(request) == null ? Want(request) : "escreve") || seen.Spots.Exists(delegate(Spot x) { return x.Kind == "campo"; }) || (seen.Title ?? "").Contains("?")) return null; string text = null; for (int i = done.Count - 1; i >= 0 && i >= done.Count - 3 && text == null; i--) if (done[i].Verb == "escrever") text = (done[i].Text ?? "").Trim().TrimEnd('.'); if (string.IsNullOrEmpty(text) || Regex.IsMatch(Talk.Plain(request), @"\b(?:procur|busc|pesquis|ach|encontr|find|search|look for)\w*\b|\b(?:ver|veja|see)\b") || Regex.IsMatch(Talk.Plain(done[done.Count - 1].Target ?? "").Trim(), "^(?:procurar|buscar|pesquisar|search|find)\\b")) return null; string t = Talk.Plain(text), quote = Quoted(request); if (quote != null ? Talk.Plain(quote) != t : t.Length < 2 || !Regex.IsMatch(Talk.Plain(request), @"(?<![\p{L}\p{Nd}])" + Regex.Escape(t) + @"(?![\p{L}\p{Nd}])")) return null;
            foreach (Spot x in seen.Spots) if ((x.Kind == "texto" || x.Kind == "item") && !string.IsNullOrEmpty(x.Name) && !was.Contains(x.Name) && Regex.IsMatch(Talk.Plain(x.Name), @"(?<![\p{L}\p{Nd}.,])" + Regex.Escape(t) + @"(?![\p{L}\p{Nd}])") && !Regex.IsMatch(Talk.Plain(x.Name), @"\b(?:nao|erro|invalid\w*|falhou|pendente|rascunho|not|error|failed|draft)\b")) return x.Name; return null;
        }
        /// A question, no field to write in, and it writes: that is the answer, and not something for the program. What it wrote, or null.
        internal static string Told(string request, Step s, Sight seen)
        {
            return s == null || s.Verb != "escrever" || seen == null || seen.Shut != null || !Runner.Asks(request) || Wits.Asked(request) || string.IsNullOrEmpty(s.Text) || s.Text.Trim().Length > 160 || seen.Spots.Exists(delegate(Spot x) { return x.Kind == "campo"; }) || !Regex.IsMatch(s.Text, @"[\p{L}\p{Nd}]") || !Typed(request, s.Text) ? null : s.Text.Trim();
        }
        /// "Yes — it is compatible" to a question in Portuguese: the yes or the no in the language of the person, with the line of the screen that says it when there is one.
        internal static string Home(string request, string says, string screen)
        {
            Match m = Regex.Match((says ?? "").Trim(), @"^(yes|no)\b", RegexOptions.IgnoreCase); if (!m.Success || !Wits.Closed(request) || !Wits.Foreign(request, says, screen)) return null; bool yes = m.Value.ToLowerInvariant() == "yes"; string row = Allowed(request, screen); return row != null && row.StartsWith(yes ? Lang.T("Sim") : Lang.T("Não"), StringComparison.Ordinal) ? row : (yes ? Lang.T("Sim") : Lang.T("Não")) + ".";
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
