using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What cannot be done twice by mistake: sending, publishing, buying, deleting. The AI reads what it did and still repeats itself at times, so this is counted here and not left to it.
    sealed class Twice
    {
        sealed class Mark { public string Name, Text; public int X, Y, Done, Told; public bool Warned; }
        readonly List<Mark> marks = new List<Mark>(); readonly HashSet<string> agreed = new HashSet<string>(); readonly bool many; readonly string before;
        /// before: the trail of the last try at this same request, null when this is the first.
        internal Twice(string request, string before) { many = Many(request); this.before = before; }
        /// The person asked for several, or for it to be done again: then the same button twice is what they want.
        internal static bool Many(string request) { return Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:tod[oa]s|cada|varios|varias|dois|duas|tres|quatro|cinco|\d+ ?(?:x|vez|vezes|times|copias|copies|mensagens|messages|itens|items|unidades)|de novo|outra vez|novamente|repet\w+|again|repeat|twice|each|every|all|both|two|three|several)\b"); }
        /// A button with an effect outside the screen, that comes true each time it is pressed. Alone or with what it acts on; "Pedidos enviados" is a place, not an act.
        internal static bool Final(string name)
        {
            return Regex.IsMatch(Talk.Plain(name ?? "").Trim(), @"^(?:enviar|envie|mandar|publicar|postar|comentar|responder|encaminhar|compartilhar|comprar|pagar|doar|transferir|finalizar|concluir (?:compra|pedido)|fazer pedido|confirmar|inscrever|cadastrar|criar|agendar|reservar|assinar|excluir|apagar|deletar|remover|adicionar ao carrinho|send|post|publish|tweet|comment|reply|forward|share|buy|pay|donate|transfer|check ?out|place (?:your )?order|confirm|submit|sign up|register|create|schedule|book|subscribe|delete|remove|add to (?:cart|basket))\b") && Talk.Words(name).Count <= 6;
        }
        /// What the step would make come true, or null when doing it twice harms nobody. An enter only counts right after something was written, and never in a box of search or of address.
        static string Act(Step s, Spot at, List<Step> done, string box)
        {
            if ((s.Verb == "clicar" || s.Verb == "duplo") && at != null) return at.Kind != "campo" && at.Kind != "aba" && Final(at.Name) ? at.Name : null; if (s.Verb != "tecla" || !Regex.IsMatch(s.Target ?? "", @"^(?:ctrl ?\+ ?)?(?:enter|return)$", RegexOptions.IgnoreCase)) return null;
            string text = Wrote(done); return done.Count > 0 && done[done.Count - 1].Verb == "escrever" && Regex.IsMatch(text ?? "", @"\p{L}{2}") && !Regex.IsMatch(Talk.Plain(box ?? ""), @"\b(?:busc\w*|pesquis\w*|procur\w*|search|find|endereco|address|url|filtr\w*|filter)\b") ? "enter" : null;
        }
        static string Wrote(List<Step> done) { Step w = done.FindLast(delegate(Step x) { return x.Verb == "escrever"; }); return w == null ? null : (w.Text ?? "").Trim(); }
        /// From the first time until now, did it go to something it had not used before? Another person, another page, another thing chosen: then the same button is another act.
        static bool Moved(List<Step> done, int from)
        {
            HashSet<string> was = new HashSet<string>(); for (int i = 0; i < done.Count; i++)
            {
                Step x = done[i]; bool goes = x.Verb == "abrir" || x.Verb == "janela" || x.Verb == "clicar" || x.Verb == "duplo" || x.Verb == "direito" || x.Verb == "somar" || x.Verb == "ponto" || x.Verb == "arrastar"; if (!goes && x.Verb != "escrever") continue; string k = goes ? "v|" + Talk.Plain(x.Target ?? "") + "|" + x.Id : "t|" + (x.Text ?? "").Trim(); if (i < from) was.Add(k); else if (i > from && !was.Contains(k)) return true;
            }
            return false;
        }
        /// What the step before led to, in the words kept beside it. Nothing written means nobody saw: for something like this, that counts as done.
        internal static bool Took(string told) { int i = (told ?? "").IndexOf(" => ", StringComparison.Ordinal); return i < 0 || !Regex.IsMatch(told.Substring(i), "nada mudou|não teve efeito|nada apareceu|falhou|não adiantou"); }
        /// Did the try before this one, or the one that was cut, already do it?
        static bool Earlier(string trail, string name)
        {
            foreach (string l in (trail ?? "").Split('\n')) { int i = l.IndexOf(" => ", StringComparison.Ordinal), j = l.IndexOf(" -> ", StringComparison.Ordinal), at = i < 0 ? j : j < 0 ? i : Math.Min(i, j); string act = at < 0 ? l : l.Substring(0, at), end = at < 0 ? "" : l.Substring(at + 4); if (!Regex.IsMatch(act, @"^\s*(?:clicar|duplo|Cliquei em|Dei dois cliques em|I clicked|Clicked)\b", RegexOptions.IgnoreCase) || !Regex.IsMatch(Talk.Plain(act), @"\b" + Regex.Escape(Talk.Plain(name).Trim()) + @"\W*$")) continue; if (Regex.IsMatch(end, "^(?:deu certo|o programa fechou aqui)") || at == i && at >= 0 && Took(l)) return true; }
            return false;
        }
        /// null: go on. Starting with "não": for the AI, the first time. Otherwise a question for the person, because only they can want it twice.
        internal string Stops(Step s, Spot at, List<Step> done, List<string> told, string box, out bool ask)
        {
            ask = false; if (many) return null; string name = Act(s, at, done, box); if (name == null) return null; string key = Talk.Plain(name), text = Wrote(done); if (agreed.Contains(key)) return null;
            Mark m = marks.FindLast(delegate(Mark x) { return x.Name == key && x.Text == text && (at == null || Math.Abs(x.X - at.X) < 9 && Math.Abs(x.Y - at.Y) < 9) && !Moved(done, x.Done) && Took(x.Told < told.Count ? told[x.Told] : null); }); string what = name == "enter" ? Lang.T("Eu já enviei este texto") : Lang.T("Eu já cliquei em “") + Spot.Short(name, 50) + "”";
            if (m == null) { if (marks.Exists(delegate(Mark x) { return x.Name == key; }) || name == "enter" || !Earlier(before, name)) return null; ask = true; agreed.Add(key); return what + Lang.T(" na tentativa anterior deste pedido. Faço de novo?"); }
            if (!m.Warned) { m.Warned = true; return "não fiz de novo: isso já foi feito neste pedido e teve efeito. Veja na tela o resultado; se o pedido está cumprido, termine com pronto, e se não está, faça só o que falta"; } ask = true; return what + Lang.T(" neste pedido, e funcionou. Faço de novo?");
        }
        /// The step was carried out and is the last of both lists.
        internal void Done(Step s, Spot at, List<Step> done, List<string> told, string box) { List<Step> old = done.GetRange(0, Math.Max(0, done.Count - 1)); string name = Act(s, at, old, box); if (name != null) marks.Add(new Mark { Name = Talk.Plain(name), Text = Wrote(old), X = at == null ? 0 : at.X, Y = at == null ? 0 : at.Y, Done = done.Count - 1, Told = told.Count - 1 }); }
    }

    public sealed partial class Runner
    {
        Twice twice_; Twice Acts_ { get { return twice_ ?? (twice_ = new Twice(Deed.First(request), Before)); } }
        /// null: carry on, perhaps after asking. Otherwise what the AI is told instead of doing it.
        string Twice_(Step s, Spot at, ref Guard.Verdict v, ref string why) { if (Way != "ia" || v == Guard.Verdict.No) return null; bool ask; string say = Acts_.Stops(s, at, done, told, box, out ask); if (say == null) return null; if (!ask) return say; v = Guard.Verdict.Ask; why = say; return null; }
    }
}
