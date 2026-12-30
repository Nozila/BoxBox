using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What each kind of step always causes when it works. Anything else that moved on the screen meanwhile, a clock or an advertisement, is not a sign that it did.
    internal static class Effect_
    {
        static string Flat(string s) { return Regex.Replace(Talk.Plain(s ?? ""), @"\s+", " ").Trim(); }
        static Spot Only(Sight s, string name, Predicate<Spot> kind) { List<Spot> l = s.Spots.FindAll(delegate(Spot x) { return kind(x) && Spot.Short(x.Name, 120).TrimEnd('…') == name; }); return l.Count == 1 ? l[0] : null; }
        /// Why the last step did not work, or null when it did or when nobody can tell.
        internal static string Failed(Step did, Sight before, Sight now)
        {
            if (!Method.On("efeito") || did == null || string.IsNullOrEmpty(did.Target) || before == null || now == null || before.Shut != null || now.Shut != null || before.App != now.App || before.Title != now.Title || before.Address != now.Address || before.Window != now.Window || before.Sides.Count != now.Sides.Count || Blind.Asks(before, now) != null /* the page asks if it is really to be done: the step worked, and waits for the answer */) return null;
            if (did.Verb == "clicar") { Predicate<Spot> kind = delegate(Spot x) { return x.Kind == "caixa" || x.Kind == "opção"; }; Spot a = Only(before, did.Target, kind), b = Only(now, did.Target, kind); if (a == null || b == null || a.Kind != b.Kind || string.IsNullOrEmpty(a.Mark) || a.Mark != b.Mark || a.Kind == "opção" && !Regex.IsMatch(a.Mark, "^(?:des|não)")) return null; Method.Did("efeito"); return "“" + Spot.Short(did.Target, 50) + "” continua " + b.Mark + ": o clique não valeu"; }
            if (did.Verb == "escrever" && !string.IsNullOrEmpty(did.Text)) { Predicate<Spot> kind = delegate(Spot x) { return x.Kind == "campo"; }; Spot a = Only(before, did.Target, kind), b = Only(now, did.Target, kind); if (a == null || b == null || a.Secret || b.Secret || b.Value == null || (a.Value ?? "") != b.Value) return null; string want = Flat(did.Text.Replace("\\n", " ")); if (want.Length > 20) want = want.Substring(0, 20); if (want == "" || Flat(b.Value).Contains(want)) return null; Method.Did("efeito"); return "o campo “" + Spot.Short(did.Target, 50) + "” continua " + (b.Value.Trim() == "" ? "vazio" : "com o texto de antes") + ": o que foi escrito não entrou"; } return null;
        }
    }

    /// Two tries at the same thing that came to nothing, however different they were (by its number, by a point beside it, with two clicks), say that the way is another one, and not that the aim was bad.
    internal sealed class Detour
    {
        sealed class Try { public string Name, Where; public int X = -1, Y; } readonly List<Try> lost = new List<Try>();
        static bool Aims(string verb) { return verb == "clicar" || verb == "duplo" || verb == "ponto"; } /* the right button on the same thing is another way */
        static Try Of(Step s, Sight w) { Try t = new Try(); t.Where = w.App + "\n" + w.Title; Match m = Regex.Match(s.Target ?? "", @"(\d+)[ ,]+(\d+)$"); if (s.Verb == "ponto") { t.Name = Talk.Plain(s.Text ?? "").Trim(' ', '?', '.'); if (m.Success) { t.X = int.Parse(m.Groups[1].Value); t.Y = int.Parse(m.Groups[2].Value); } } else { string n = s.Target; if (string.IsNullOrEmpty(n) && s.Id >= 0) { Spot p = w.Get(s.Id); n = p == null ? "" : p.Name; } t.Name = Talk.Plain(n ?? "").Trim(); } return t; }
        static bool Same(Try a, Try b) { return a.Where == b.Where && (a.Name.Length > 1 && a.Name == b.Name || a.X >= 0 && b.X >= 0 && Math.Abs(a.X - b.X) <= 30 && Math.Abs(a.Y - b.Y) <= 30); }
        /// What the last step caused. Something that worked changes the screen, and what did not work before may work now.
        internal void Saw(Step s, Sight w, bool nothing) { if (s == null || w == null || w.Shut != null) return; if (!nothing) { lost.Clear(); return; } if (Aims(s.Verb)) lost.Add(Of(s, w)); }
        /// Why this step is not worth doing again, with what else there is on this very screen. null: it may go.
        internal string Block(Step s, Sight w, string request, Predicate<string> past)
        {
            if (!Method.On("desvio") || !Aims(s.Verb) || w == null || w.Shut != null) return null; Try t = Of(s, w); if (lost.FindAll(delegate(Try x) { return Same(x, t); }).Count < 2) return null; Method.Did("desvio"); string other = Others(w, request, past, t.Name); return "duas tentativas aí já não deram em nada, então o caminho é outro, e não outro ponto" + (other == "" ? "" : ". Nesta tela há: " + other);
        }
        /// The ways that this screen really has: the search of the program, what keeps the rest of the options, and what was not opened yet.
        internal static string Others(Sight w, string request, Predicate<string> past, string not)
        {
            List<string> l = new List<string>(); Spot find = w.Spots.Find(delegate(Spot x) { return x.Kind == "campo" && !x.Off && !Direct.IsBar(x, w) && Method.Search.IsMatch(Talk.Plain(x.Name)); }), more = Wits.More(w, request); if (find != null) l.Add("a busca “" + Spot.Short(find.Name, 40) + "”"); if (more != null && !past(more.Name) && Talk.Plain(more.Name).Trim() != not) l.Add("“" + Spot.Short(more.Name, 40) + "”"); List<string> ask = Method.About(request), doors = Wits.Doors(w, past); doors.RemoveAll(delegate(string n) { return Talk.Plain(n).Trim() == not || more != null && n == more.Name; }); doors.Sort(delegate(string a, string b) { int c = Shares(b, ask).CompareTo(Shares(a, ask)); return c != 0 ? c : w.Spots.FindIndex(delegate(Spot x) { return x.Name == a; }).CompareTo(w.Spots.FindIndex(delegate(Spot x) { return x.Name == b; })); });
            foreach (string d in doors) { if (l.Count >= 5) break; l.Add("“" + Spot.Short(d, 40) + "”"); } return string.Join(", ", l.ToArray());
        }
        static int Shares(string name, List<string> ask) { List<string> has = Talk.Words(Talk.Plain(name)); return ask.FindAll(delegate(string a) { return Method.Same(a, has); }).Count; }
        /// Said when it is not getting anywhere for the second time: the names of what is here, instead of advice that fits any screen. null: the advice.
        internal static string Hint(int stuck, Sight w, string request, Predicate<string> past) { if (stuck != 2 || !Method.On("desvio") || w == null || w.Shut != null) return null; string l = Others(w, request, past, ""); if (l == "") return null; Method.Did("desvio"); return "Continua parado. Ainda não aberto nesta tela: " + l + ". Também valem o botão direito, a dica do mouse e rolar."; }
    }

    public sealed partial class Runner
    {
        readonly Detour turn_ = new Detour(); Step miss_; int weighed_; // miss_: the step that did not even find its aim; weighed_: how many steps were already judged
    }
}
