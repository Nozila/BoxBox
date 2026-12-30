using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// A key or a point aimed at a screen that the AI has not seen.
    internal static class Blind
    {
        static readonly Regex Choice = new Regex(@"^(?:sim|nao|ok|yes|no|cancelar|cancel|excluir|apagar|delete|substituir|replace|continuar|continue|confirmar|confirm|permitir|allow|nao salvar|don.t save)$");
        internal static bool Kind(Step s) { return s.Verb == "ponto" || s.Verb == "tecla" && Strokes.Each(s.Target).Exists(delegate(string k) { return Regex.IsMatch(k, @"(?:^|\+)(?:enter|return|space|espaco|espaço|delete|del|[ysn])$"); }); }
        static readonly Regex Delivers = new Regex(@"^(?:enviar|envie|salvar|gravar|submeter|publicar|postar|cadastrar|registrar|concluir|finalizar|confirmar|votar|agendar|reservar|responder|proximo|proxima|avancar|continuar|submit|send|save|post|publish|register|sign up|finish|confirm|vote|next|continue)\b"), Survey = new Regex(@"\bpesquisas? (?:de|da|do|sobre|com)\b|\b(?:survey|questionario|questionnaire|feedback)\b");
        /// Something to be filled in and delivered, and not a search: "Pesquisa de satisfação" beside a button that sends it. Enter in any field of it may deliver the whole, so it is not for the program to press alone.
        internal static bool Form(Spot field, Sight w)
        {
            if (field == null || w == null || !w.Spots.Exists(delegate(Spot x) { return (x.Kind == "botão" || x.Kind == "link") && Delivers.IsMatch(Talk.Plain(x.Name).Trim()); })) return false; return Survey.IsMatch(Talk.Plain(field.Name + " " + w.Title)) || w.Spots.Exists(delegate(Spot x) { return x != field && (x.Kind == "campo" || x.Kind == "caixa" || x.Kind == "opção") && !Direct.IsBar(x, w); });
        }
        static List<Spot> All(Sight s) { List<Spot> l = new List<Spot>(s.Spots); foreach (Sight x in s.Sides) if (x.Kin) l.AddRange(x.Spots); return l; }
        /// The button that answers a question that was not on the screen before. null: nobody is asking.
        internal static Spot Asks(Sight before, Sight now) { List<Spot> had = All(before); return All(now).Find(delegate(Spot x) { return x.Kind == "botão" && !x.Off && Choice.IsMatch(Talk.Plain(x.Name).Trim()) && !had.Exists(delegate(Spot y) { return y.Kind == x.Kind && y.Name == x.Name; }); }); }
        /// A question that was not there when the steps were thought of, with nothing to be written in it: the next one would answer it without anybody having read it. What to say, or null.
        internal static string Ahead(Step next, Sight planned, Sight now)
        {
            if (!Method.On("cego") || !Kind(next) || planned == null || now == null || now.Shut != null) return null; List<Spot> had = All(planned), has = All(now); Predicate<Spot> born = delegate(Spot x) { return !had.Exists(delegate(Spot y) { return y.Kind == x.Kind && y.Name == x.Name; }); }; if (has.Exists(delegate(Spot x) { return x.Kind == "campo" && born(x); })) return null; Spot asks = Asks(planned, now); if (asks == null) return null; Method.Did("cego"); return "abriu uma pergunta que você ainda não leu, com “" + Spot.Short(asks.Name, 40) + "”: leia antes de responder";
        }
    }

    public sealed partial class Runner
    {
        /// What it hoped to see before the next step of the same answer. false: it did not come, and what was planned on top of it is not worth doing.
        bool Came_(string hoped, Sight before) { if (!Method.On("espero")) return true; Stopwatch w = Stopwatch.StartNew(); int most = Patience < 1000 ? 5 : 2500; while (true) { Sight now = hands.Look(); if (Hope.Met(hoped, before, now) != false) return true; if (w.ElapsedMilliseconds >= most) { Method.Did("espero"); return false; } Pause(120); Check(); } }
        /// The next step of the same answer, against the screen as it is now. Why it has to wait, or null.
        string Unread_(Step s, Sight planned) { if (!Method.On("cego") || !Blind.Kind(s)) return null; Step last = done.Count == 0 ? null : done[done.Count - 1]; Sight now = last != null && (last.Verb == "clicar" || last.Verb == "duplo" || last.Verb == "ponto" || last.Verb == "tecla") ? Stir_(planned, 500) : hands.Look(); string no = Blind.Ahead(s, planned, now); if (no == null && now.Mark != planned.Mark) sight = now; return no; }
        /// The words are in the search field and nothing came of it: confirming is always the next step, and nobody has to be asked for it.
        void Enter_()
        {
            if (!Method.On("busca") || done.Count == 0) return; Step last = done[done.Count - 1]; if (last.Verb != "escrever" || string.IsNullOrEmpty(last.Target) || string.IsNullOrEmpty(last.Text) || last.Text.IndexOf('\n') >= 0 || !Method.Search.IsMatch(Talk.Plain(last.Target)) || Regex.IsMatch(Talk.Plain(request), @"\b(?:escrev|digit|anot|preench|type|write|fill)\w*\b") || sight == null || sight.Shut != null) return;
            Sight was = sight, now = Stir_(was, 400); if (now.Shut != null || now.Title != was.Title || now.Address != was.Address) return; Spot f = now.Spots.Find(delegate(Spot x) { return x.Kind == "campo" && !x.Secret && x.Name == last.Target; }); if (f == null || f.Value != null && !f.Value.Contains(last.Text.Trim()) || Blind.Form(f, now)) return; if (!Guard.Browser(now.App)) { HashSet<string> had = new HashSet<string>(); foreach (Spot x in was.Spots) had.Add(x.Name); foreach (Spot x in now.Spots) { if (x.Kind != "campo" && x.Kind != "botão" && x.Name != "" && !had.Contains(x.Name)) return; } foreach (Spot x in was.Spots) if (x.Kind != "campo" && x.Kind != "botão" && x.Name != "" && !now.Spots.Exists(delegate(Spot y) { return y.Name == x.Name; })) return; } /* it already searches while one types */
            Step enter = new Step("tecla", "enter", null); string why; if (Guard.Judge(enter, null, now, request + extra, f.Name, never, out why) != Guard.Verdict.Go) return; sight = now; Method.Did("busca"); thought = Rule_(Lang.T("O texto já estava na busca, e faltava confirmar.")); bool no = refused; string bad = Do(enter); if (bad != null) { refused = no; told.Add(enter + " -> falhou: " + bad); }
        }
    }
}
