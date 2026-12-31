using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Whether a game got more of the processor after something was changed, from the matches already played. It only says what the order of the matches could hardly do by chance:
    /// a change that came beside a gain is told as that, and never as its cause while the matches of the two sides were not mixed in time.
    static class Gain
    {
        public const int Least = 4 /* on each side: with three and three, the best possible order still happens by chance once in ten times */, Most = 25; const double Sure = .05, Small_ = .01;
        /// State: more, less, same (nothing proven) or wait (matches are missing). Mixed: the two sides took turns, so the weather and the map weigh on both.
        public sealed class Found { public string Game, Name, What, State = "wait"; public int Before, After; public double Clock0, Clock1, Fps0, Fps1, Heat0, Heat1, Watts0, Watts1, Chance = 1, Frames = 1; public bool Mixed; public List<string> With = new List<string>(); internal DateTime Last; }

        /// How often the same matches, dealt to the two sides by chance, would be at least this far apart. Exact, and with no idea about the shape of the numbers.
        internal static double Order(List<double> a, List<double> b)
        {
            int n = a.Count, all = n + b.Count; if (n == 0 || b.Count == 0) return 1; List<double> l = new List<double>(a); l.AddRange(b); List<double> s = new List<double>(l); s.Sort(); int[] rank = new int[all]; for (int i = 0; i < all; i++) rank[i] = s.IndexOf(l[i]) + s.LastIndexOf(l[i]) + 2; // twice the place, so that equals share it without fractions
            int most = 0, seen = 0; for (int i = 0; i < all; i++) { most += rank[i]; if (i < n) seen += rank[i]; } double[][] ways = new double[n + 1][]; for (int k = 0; k <= n; k++) ways[k] = new double[most + 1]; ways[0][0] = 1; for (int i = 0; i < all; i++) for (int k = Math.Min(n, i + 1); k > 0; k--) for (int t = most; t >= rank[i]; t--) ways[k][t] += ways[k - 1][t - rank[i]];
            double total = 0, far = 0, mean = n * (all + 1.0), gap = Math.Abs(seen - mean) - 1e-9; for (int t = 0; t <= most; t++) { total += ways[n][t]; if (Math.Abs(t - mean) >= gap) far += ways[n][t]; } return total <= 0 ? 1 : far / total;
        }
        static double Middle(List<double> l) { l = l.FindAll(delegate(double v) { return v > 0; }); if (l.Count == 0) return 0; l.Sort(); return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
        static double Middle(List<Session> l, Converter<Session, double> of) { return Middle(l.ConvertAll<double>(of)); }
        /// A match held at a fixed rate asks the processor for less, so its clock says nothing about what it could do.
        static bool Counts(Session s) { return s.Id != null && s.Seconds >= 600 && !s.Cut && s.CpuMhz > 0 && s.Lock < .4 && s.CpuSign != "misto" && s.CardSign != CardProof.Mixed /* changed halfway */ && Store.Time(s.When) != DateTime.MinValue; }
        static string Cpu(Session s) { return s.CpuSign ?? ""; } static string Card(Session s) { return s.CardSign ?? ""; }

        /// changes may be null: then only the choices written with each match are looked at.
        public static List<Found> Find(List<Session> all, List<Change> changes)
        {
            List<Found> r = new List<Found>(); Dictionary<string, List<Session>> games = new Dictionary<string, List<Session>>(); foreach (Session s in all) if (Counts(s)) { List<Session> l; if (!games.TryGetValue(s.Id, out l)) games[s.Id] = l = new List<Session>(); l.Add(s); }
            foreach (KeyValuePair<string, List<Session>> g in games)
            {
                List<Session> l = g.Value; l.Sort(delegate(Session a, Session b) { return Store.Time(a.When).CompareTo(Store.Time(b.When)); }); Session now = l[l.Count - 1]; List<string> done = new List<string>();
                for (int i = l.Count - 1; i >= 0; i--)
                {
                    Session m = l[i]; if (Cpu(m) != "" && !done.Contains("p" + Cpu(m))) { done.Add("p" + Cpu(m)); Add(r, m, Lang.T("os ajustes do processador"), l.FindAll(delegate(Session s) { return Cpu(s) == "" && Card(s) == Card(m); }), l.FindAll(delegate(Session s) { return Cpu(s) == Cpu(m) && Card(s) == Card(m); }), changes, null); }
                    if (Card(m) != "" && Card(m) != CardProof.Mixed && !done.Contains("c" + Card(m))) { done.Add("c" + Card(m)); Add(r, m, Lang.T("o ajuste da placa: ") + CardProof.Words(Card(m)), l.FindAll(delegate(Session s) { return s.CardSign == "" && Cpu(s) == Cpu(m); }), l.FindAll(delegate(Session s) { return Card(s) == Card(m) && Cpu(s) == Cpu(m); }), changes, null); }
                }
                if (changes != null) foreach (Change c in changes)
                {
                    if (c.First || c.Kind == "motor" || c.Kind.StartsWith("versao:") && c.Kind != "versao:" + g.Key) continue; DateTime at = c.When, from = DateTime.MinValue, to = DateTime.MaxValue; foreach (Change o in changes) if (o.Kind == c.Kind && o != c) { if (o.When <= at && o.When > from) from = o.When; if (o.When > at && o.When < to) to = o.When; }
                    Add(r, now, c.Text, l.FindAll(delegate(Session s) { DateTime t = Store.Time(s.When); return t >= from && t < at && Cpu(s) == Cpu(now) && Card(s) == Card(now); }), l.FindAll(delegate(Session s) { DateTime t = Store.Time(s.When); return t >= at && t < to && Cpu(s) == Cpu(now) && Card(s) == Card(now); }), changes, c);
                }
            }
            int tried = r.FindAll(delegate(Found f) { return f.State != "wait"; }).Count; foreach (Found f in r) if (f.State != "wait") { f.Chance = Math.Min(1, f.Chance * tried); f.Frames = Math.Min(1, f.Frames * tried); /* many things were looked at, and one of them always seems to work */ double by = f.Clock1 / f.Clock0 - 1; f.State = f.Chance <= Sure && Math.Abs(by) >= Small_ ? by > 0 ? "more" : "less" : "same"; }
            r.Sort(delegate(Found a, Found b) { int x = Rank(a).CompareTo(Rank(b)); return x != 0 ? x : a.State == "wait" ? Missing(a).CompareTo(Missing(b)) : a.Chance != b.Chance ? a.Chance.CompareTo(b.Chance) : b.Last.CompareTo(a.Last); }); return r;
        }
        static int Rank(Found f) { return f.State == "more" || f.State == "less" ? 0 : f.State == "same" ? 1 : 2; } static int Missing(Found f) { return Math.Max(0, Least - f.Before) + Math.Max(0, Least - f.After); }
        static void Add(List<Found> to, Session game, string what, List<Session> a, List<Session> b, List<Change> changes, Change self)
        {
            if (a.Count == 0 || b.Count == 0) return; if (a.Count > Most) a = a.GetRange(a.Count - Most, Most); if (b.Count > Most) b = b.GetRange(self == null ? b.Count - Most : 0, Most); /* the ones closest to the change */ Found f = new Found { Game = game.Id, Name = game.Title(), What = what, Before = a.Count, After = b.Count, Last = Store.Time(b[b.Count - 1].When) }; to.Add(f); if (a.Count < Least || b.Count < Least) return;
            f.State = "same"; f.Clock0 = Middle(a, delegate(Session s) { return s.CpuMhz; }); f.Clock1 = Middle(b, delegate(Session s) { return s.CpuMhz; }); f.Watts0 = Middle(a, delegate(Session s) { return s.CpuWatts; }); f.Watts1 = Middle(b, delegate(Session s) { return s.CpuWatts; }); f.Heat0 = Middle(a, delegate(Session s) { return s.CpuTemp; }); f.Heat1 = Middle(b, delegate(Session s) { return s.CpuTemp; }); f.Fps0 = Middle(a, delegate(Session s) { return s.Fps; }); f.Fps1 = Middle(b, delegate(Session s) { return s.Fps; });
            Converter<Session, double> clock = delegate(Session s) { return s.CpuMhz; }, frames = delegate(Session s) { return s.Fps; }; f.Chance = Order(a.ConvertAll<double>(clock), b.ConvertAll<double>(clock)); List<double> x = a.ConvertAll<double>(frames), y = b.ConvertAll<double>(frames); x.RemoveAll(delegate(double v) { return v <= 0; }); y.RemoveAll(delegate(double v) { return v <= 0; }); if (x.Count >= Least && y.Count >= Least) f.Frames = Order(x, y);
            List<Session> both = new List<Session>(a); both.AddRange(b); both.Sort(delegate(Session p, Session q) { return Store.Time(p.When).CompareTo(Store.Time(q.When)); }); int turns = 0; for (int i = 1; i < both.Count; i++) if (a.Contains(both[i]) != a.Contains(both[i - 1])) turns++; f.Mixed = turns >= 3;
            DateTime from = Store.Time(both[0].When), until = Store.Time(both[both.Count - 1].When); if (changes != null && !f.Mixed) foreach (Change c in changes) if (c != self && !c.First && c.When > from && c.When < until && (!c.Kind.StartsWith("versao:") || c.Kind == "versao:" + game.Id) && !f.With.Contains(c.Text)) f.With.Add(c.Text);
        }

        // ---- in words
        static string By(double from, double to) { double p = (to / from - 1) * 100; return (p > 0 ? "+" : "−") + Math.Abs(p).ToString("0.#", Lang.Culture) + "%"; }
        static string N(double v) { return v.ToString("N0", Lang.Culture); } static string More(int n) { return n == 1 ? Lang.T("1 partida") : n + Lang.T(" partidas"); }
        public static string Title(Found f) { string on = (f.Mixed ? Lang.T(" com ") : Lang.T(" depois de ")) + (f.What.Length > 1 && char.IsUpper(f.What[0]) && !char.IsUpper(f.What[1]) ? char.ToLower(f.What[0]) + f.What.Substring(1) : f.What); return f.State == "more" ? f.Name + Lang.T(" ganhou processador") + on : f.State == "less" ? f.Name + Lang.T(" perdeu processador") + on : f.State == "same" ? f.Name + Lang.T(": sem diferença provada no processador") + on : f.Name + Lang.T(": ainda não dá para comparar o processador"); }
        /// The same in one line, with the two numbers that matter; the whole reasoning is one touch away.
        public static string Brief(Found f)
        {
            if (f.State == "wait") return f.Name + ": " + (Missing(f) == 1 ? Lang.T("falta 1 partida para comparar o processador") : string.Format(Lang.T("faltam {0} partidas para comparar o processador"), Missing(f))); string on = f.What.Length > 1 && char.IsUpper(f.What[0]) && !char.IsUpper(f.What[1]) ? char.ToLower(f.What[0]) + f.What.Substring(1) : f.What;
            return f.State == "same" ? f.Name + ": " + Lang.T("nenhuma diferença provada com ") + on : f.Name + ": " + N(f.Clock0) + " → " + N(f.Clock1) + " MHz (" + By(f.Clock0, f.Clock1) + Lang.T(") com ") + on;
        }
        public static string Text(Found f)
        {
            if (f.State == "wait") { List<string> l = new List<string>(); if (f.Before < Least) l.Add(More(Least - f.Before) + Lang.T(" sem a mudança")); if (f.After < Least) l.Add(More(Least - f.After) + Lang.T(" com ela")); return Lang.T("Mudança: ") + f.What + Lang.T(". Faltam ") + string.Join(Lang.T(" e "), l.ToArray()) + Lang.T(", de 10 minutos ou mais e sem limite de FPS."); }
            string s = Lang.T("Clock no jogo: ") + N(f.Clock0) + Lang.T(" para ") + N(f.Clock1) + " MHz (" + By(f.Clock0, f.Clock1) + Lang.T("), valor do meio de ") + More(f.Before) + Lang.T(" sem e ") + More(f.After) + Lang.T(" com."); if (f.Heat0 > 0 && f.Heat1 > 0) s += Lang.T(" Calor: ") + N(f.Heat0) + Lang.T(" para ") + N(f.Heat1) + " °C."; if (f.Fps0 > 0 && f.Fps1 > 0) s += f.Frames <= Sure ? " FPS: " + By(f.Fps0, f.Fps1) + "." : Lang.T(" No FPS, nada que as partidas provem.");
            if (f.State == "same") return s + Lang.T(" Isso ainda cabe no que muda de uma partida para outra."); s += Lang.T(" Por acaso, isso apareceria em menos de 1 a cada ") + N(Math.Floor(1 / Math.Max(1e-6, f.Chance))) + Lang.T(" comparações."); if (f.Mixed) return s;
            return s + (f.With.Count > 0 ? Lang.T(" No mesmo período também mudou: ") + string.Join(", ", f.With.GetRange(0, Math.Min(3, f.With.Count)).ToArray()) + (f.With.Count > 3 ? Lang.T(" e mais ") + (f.With.Count - 3) : "") + Lang.T(". Não dá para separar um do outro.") : Lang.T(" As partidas de um lado vieram todas antes das do outro, então calor do ambiente e mapa também podem pesar."));
        }
    }
}
