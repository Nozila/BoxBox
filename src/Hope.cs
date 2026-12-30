using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What the AI said it would see after a step, compared with what the screen shows. The comparison is made here, by the
    /// words, and never by the AI itself, which tends to see what it hoped for. Saying it is optional: without it nothing changes.
    internal static class Hope
    {
        const string Filler = @"^(?:janela|tela|menu|botao|campo|aba|lista|pagina|caixa|opcao|opcoes|item|texto|mensagem|aviso|dialogo|programa|aplicativo|abrir|abre|aberto|aberta|abrindo|aparecer|aparece|mostrar|mostra|ver|com|que|uma|uns|dos|das|seu|sua|para|por|nos|nas|pelo|pela|the|and|with|window|screen|page|button|field|tab|list|dialog|open|opened|shows?|nova|novo|new|algum|alguma|resultado|nada|vazio|nenhum\w*)$";
        internal const string Note = "(esperava ver “";
        /// "espero Salvar como" is not a step: it is what should show up because of the steps. null when the line is something else.
        internal static string Line(string raw) { Match m = Regex.Match((raw ?? "").Trim(), @"^[-*•`\s]*espero\b\s*(?:ver\b)?\s*:?\s*(\S.*)$", RegexOptions.IgnoreCase); return m.Success ? Clean(m.Groups[1].Value) : null; }
        /// The same, from the form that a small AI fills. null when it left it out.
        internal static string Form(string json) { try { return Clean(Ai.Str(Ai.Json(json), "espera")); } catch (AiError) { return null; } }
        static string Clean(string s) { s = Spot.Short(Regex.Replace(s ?? "", "[\"“”`|]", " "), 60).TrimEnd('.', '…', ' '); return s == "" ? null : s; }
        static List<string> Said(string s) { List<string> l = Talk.Words(Talk.Plain(s ?? "")); l.RemoveAll(delegate(string w) { return w.Length < 3 && !Regex.IsMatch(w, @"\d") || Regex.IsMatch(w, Filler); }); return l; }
        static bool Like(string a, string b) { return a == b || a.Length > 4 && b.Length > 4 && a.Substring(0, 5) == b.Substring(0, 5); }
        static HashSet<string> Shown(Sight s)
        {
            HashSet<string> h = new HashSet<string>(); List<Sight> all = new List<Sight> { s }; all.AddRange(s.Sides); foreach (Sight w in all) { h.UnionWith(Talk.Words(Talk.Plain(w.Title + " " + w.Address))); foreach (string t in w.Texts) h.UnionWith(Talk.Words(Talk.Plain(t))); foreach (Spot x in w.Spots) h.UnionWith(Talk.Words(Talk.Plain(x.Name + " " + (x.Secret ? "" : x.Value) + " " + x.Mark))); } return h;
        }
        /// true: it showed up, and was not there before. false: nothing of it is on the screen. null: nobody can tell, like when it was already there or only a part of it came.
        internal static bool? Met(string hoped, Sight before, Sight now)
        {
            if (string.IsNullOrEmpty(hoped) || before == null || now == null || before.Shut != null || now.Shut != null || now.Spots.Count == 0) return null; bool gone = false; Match off = Regex.Match(Talk.Plain(hoped), @"^(?:sumir|sair|que suma|fechar)\b\s*(.*)$"); if (off.Success) { gone = true; hoped = off.Groups[1].Value; }
            List<string> want = Said(hoped); if (want.Count == 0) return null; HashSet<string> was = Shown(before), has = Shown(now); Func<HashSet<string>, List<string>, int> count = delegate(HashSet<string> h, List<string> l) { return l.FindAll(delegate(string w) { return h.Contains(w) || new List<string>(h).Exists(delegate(string x) { return Like(x, w); }); }).Count; };
            int old = count(was, want), there = count(has, want); if (gone) return there == want.Count ? false : there == 0 && old > 0 ? (bool?)true : null; if (there == want.Count) return old < want.Count ? (bool?)true : null; if (there > 0 || now.Read) return null; /* letters read from a picture may have come out wrong */
            foreach (string other in Sight.Alias(hoped)) { List<string> l = Said(other); if (l.Count > 0 && count(has, l) == l.Count) return null; } /* the program speaks another language */ return false;
        }
        /// Goes beside the step, in what was done.
        internal static string Missed(string hoped) { return " " + Note + hoped + "”, e não aconteceu)"; }
        /// What was only hoped for is not on the screen, and cannot be quoted as if it were.
        internal static string Bare(string past) { return Regex.Replace(past ?? "", @" \(esperava ver “[^”]*”, e não aconteceu\)", ""); }
        /// The line of the last step: what it wanted to do and was not let is not a step.
        internal static int Last(List<string> told) { return told.FindLastIndex(delegate(string x) { return !x.StartsWith("quis ", StringComparison.Ordinal); }); }
        /// The screen itself says that the last step came to nothing.
        internal static bool Idle(string past) { List<string> l = new List<string>((past ?? "").Trim().Split('\n')); int i = Last(l); if (i < 0) return false; for (; i < l.Count; i++) if (l[i].Contains(Note) || l[i].Contains("=> nada mudou")) return true; return false; }

        // ---- the two questions before it says that it finished
        internal const string Rule = "\npasso: false se o último passo de \"Já feito\" não deu no que devia.\nfalta: a parte do pedido que ainda não foi feita, ou nada.", Shape = "passo:boolean,falta:string:60,";
        static readonly Regex Nothing = new Regex(@"^(?:nada|nenhum\w*|nao falta\w*|nao ha|sem|vazio|none|nothing|no|tudo|n/?a|ja|concluid\w+|complet\w+|feito|pronto)\b");
        /// Did the last step work, and is the whole request done? The answers only count together with what the program saw by itself: a step that the screen shows that came to nothing, or a part that is in the request and in no step. What is missing, or null.
        internal static string Open(string request, string past, Dictionary<string, object> r)
        {
            if (Ai.Get(r, "passo") is bool && !Ai.Yes(r, "passo") && Idle(past)) return Lang.T("o último passo não deu o resultado esperado"); if (Runner.Asks(request) || Wits.Single(request)) return null; string left = Ai.Str(r, "falta").Trim(' ', '.', '"'), plain = Talk.Plain(left).Trim(); if (plain.Length < 3 || Nothing.IsMatch(plain)) return null;
            List<string> part = Said(Regex.Replace(plain, @"^falta(?:m|ndo)?\b", "")), ask = Said(request), did = new List<string>(); foreach (string l in Bare(past).Split('\n')) if (!l.StartsWith("quis ", StringComparison.Ordinal) && !Regex.IsMatch(l, " -> (?:falhou|não fiz|não repeti)")) did.AddRange(Said(l)); did.AddRange(Said(Ai.Str(r, "prova"))); Predicate<string> isDone = delegate(string w) { return did.Exists(delegate(string x) { return Like(x, w); }); };
            if (part.Count == 0 || !part.Exists(delegate(string w) { return ask.Exists(delegate(string x) { return Like(x, w); }); }) || part.TrueForAll(isDone)) return null; return Lang.T("falta ") + Regex.Replace(left, @"^falta(?:m|ndo)?\s+", "", RegexOptions.IgnoreCase);
        }
        /// It only opened things, and the request asks for more than opening: that it is open proves nothing.
        internal static bool Short(List<Step> done, string request) { return done.Count > 0 && !Runner.Asks(request) && done.TrueForAll(delegate(Step x) { return x.Verb == "abrir" || x.Verb == "janela"; }) && !Wits.Could(new Step("abrir", "", null), request); }
    }
}
