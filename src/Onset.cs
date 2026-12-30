using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// When the falls of one kind became more or less frequent, taken from the falls alone. Only then it looks at what changed in that stretch of time, so no change is accused for being remembered,
    /// and every one that fits is named, because the falls cannot tell one from the other.
    static class Onset
    {
        public const int Least = 4; const double Room = 3; /* hours needed on each side */ const double Sure = .025; /* two kinds of fall are looked at */ const int Draws = 2000;
        public sealed class Turn { public double Chance = 1, Hours0, Hours1; public int Falls0, Falls1, Falls; public DateTime From, To; public bool Loaded, Known; public bool Worse { get { return Falls1 / Hours1 > Falls0 / Hours0; } } }

        static double Part(int n, double h) { return n == 0 ? 0 : n * Math.Log(n / h); }
        /// How much better two rhythms explain the falls than one alone. at is in hours, and a fall right on it belongs to the later side.
        internal static double Gap(List<double> l, double all, double at) { int n = 0; foreach (double x in l) if (x < at) n++; return Part(n, at) + Part(l.Count - n, all - at) - Part(l.Count, all); }
        /// The best place always touches a fall: right on it, or right after it.
        static double Best(List<double> l, double all, out double at) { double most = 0; at = -1; foreach (double x in l) foreach (double t in new double[] { x, x + 1e-6 }) if (t >= Room && all - t >= Room) { double g = Gap(l, all, t); if (g > most) { most = g; at = t; } } return most; }
        /// The clock time of an hour of use. Between two uses there are many: late takes the last of them.
        internal static DateTime Clock(List<Slot> on, double h, bool late) { double sum = 0; for (int i = 0; i < on.Count; i++) { double w = on[i].Hours; if (h < sum + w - 1e-6 || !late && h <= sum + w + 1e-6 || i == on.Count - 1) return on[i].From.AddHours(Math.Max(0, Math.Min(w, h - sum))); sum += w; } return DateTime.MinValue; }

        /// on: the hours counted. falls: separate moments. null: too little of either to say anything.
        internal static Turn Find(List<DateTime> falls, List<Slot> on)
        {
            on = Slots.Join(on); if (on.Count == 0) return null; double all = Slots.Hours(on); List<double> l = new List<double>(); foreach (DateTime t in falls) if (Slots.Has(on, t, 600)) l.Add(Math.Min(all, Slots.Between(on, on[0].From, t))); l.Sort(); if (l.Count < Least || all < 2 * Room) return null;
            Turn r = new Turn { Falls = l.Count, Hours0 = all }; double at, most = Best(l, all, out at); if (at < 0) return r; Random dice = new Random(7); /* the same records always give the same answer */ int far = 0; for (int i = 0; i < Draws; i++) { List<double> x = new List<double>(); for (int k = 0; k < l.Count; k++) x.Add(dice.NextDouble() * all); double no; if (Best(x, all, out no) >= most - 1e-9) far++; }
            r.Chance = (far + 1.0) / (Draws + 1); r.Known = r.Chance <= Sure; r.Falls0 = l.FindAll(delegate(double x) { return x < at; }).Count; r.Falls1 = l.Count - r.Falls0; r.Hours0 = at; r.Hours1 = all - at; if (!r.Known) return r;
            double low = at, high = at; List<double> look = new List<double>(); for (int i = 0; i <= 600; i++) look.Add(Room + (all - 2 * Room) * i / 600); foreach (double x in l) { look.Add(x); look.Add(x + 1e-6); } foreach (double t in look) if (t >= Room && all - t >= Room && Gap(l, all, t) >= most - 1.92) { low = Math.Min(low, t); high = Math.Max(high, t); } // every moment nearly as good as the best one
            r.From = Clock(on, low, false); r.To = Clock(on, high, true); return r;
        }

        /// The falls with the same code and first detail as most of the group: another code may be another fault, and mixing them hides both.
        internal static List<Failure> Same(List<Failure> l, out string sign) { Dictionary<string, List<Failure>> by = new Dictionary<string, List<Failure>>(); sign = null; foreach (Failure f in l) { string k = f.Kind == "blue" ? f.Code + (string.IsNullOrEmpty(f.Sub) ? "" : " (" + f.Sub + ")") : ""; List<Failure> x; if (!by.TryGetValue(k, out x)) by[k] = x = new List<Failure>(); x.Add(f); } List<Failure> most = new List<Failure>(); foreach (KeyValuePair<string, List<Failure>> x in by) if (x.Value.Count > most.Count) { most = x.Value; sign = x.Key; } return most; }
        static List<DateTime> Apart(List<Failure> l, Ground g) { List<DateTime> all = new List<DateTime>(), r = new List<DateTime>(); foreach (Failure f in l) { DateTime t = g.Awake.Fell(f); if (t != DateTime.MinValue) all.Add(t); } all.Sort(); DateTime last = DateTime.MinValue; foreach (DateTime t in all) { if (last == DateTime.MinValue || (t - last).TotalHours >= 2) r.Add(t); last = t; } return r; }
        /// The hours that count for a group: of hard work when every fall came in them, and otherwise all the ones the computer was on.
        internal static List<Slot> Hours(Ground g, List<DateTime> falls, bool load, out bool loaded) { List<Slot> l = load ? g.Loaded() : new List<Slot>(); loaded = l.Count > 0; if (loaded) { List<DateTime> x = falls.FindAll(delegate(DateTime t) { return t >= l[0].From; }); loaded = x.Count >= 2 && !x.Exists(delegate(DateTime t) { return !Slots.Has(l, t, 600); }); } return loaded ? l : Slots.Since(g.Awake.On, Ground.Earliest(g.Now), g.Now); }

        public static List<Clue> Of(Ground g, List<Change> changes)
        {
            List<Clue> r = new List<Clue>(); if (g == null) return r; foreach (string group in new string[] { "placa", "sistema" })
            {
                string sign; List<Failure> all = g.Falls.FindAll(delegate(Failure f) { return Cross.Of(f) == group; }), l = Same(all, out sign); List<DateTime> t = Apart(l, g); bool loaded; Turn x = Find(t, Hours(g, t, group == "placa", out loaded)); if (x == null) continue; x.Loaded = loaded; string code = string.IsNullOrEmpty(sign) ? "" : Lang.T(" Conta só as de código ") + sign + "."; string unit = loaded ? Lang.T(" h com a placa ocupada") : Lang.T(" h ligado");
                if (!x.Known) { if (group == "placa") r.Add(new Clue { Sure = Lang.T("Sem prova"), Kind = "info", Title = Cross.Many(group) + Lang.T("sem um momento provado em que o ritmo mudou"), Text = x.Falls + Lang.T(" quedas separadas em ") + (x.Hours0 + x.Hours1).ToString("0", Lang.Culture) + unit + Lang.T(", num ritmo que o acaso explica. Nenhuma mudança do computador pode ser culpada só pela data.") + code }); continue; }
                List<string> with = new List<string>(); List<Change> every = new List<Change>(changes); every.AddRange(g.Installed()); every.Sort(delegate(Change a, Change b) { return a.When.CompareTo(b.When); }); foreach (Change c in every) if (!c.First && !Changes.Light(c.Kind) && !c.Kind.StartsWith("versao:") && c.When >= x.From.AddMinutes(-10) && c.When <= x.To && !with.Contains(c.Text)) with.Add(c.Text);
                string f_ = Lang.F("dd/MM HH:mm"), when = x.From.ToString(f_, Lang.Culture) + Lang.T(" e ") + x.To.ToString(f_, Lang.Culture); r.Add(new Clue { Sure = Lang.T("Suspeita"), Kind = x.Worse ? "bad" : "good", Title = Cross.Many(group) + (x.Worse ? Lang.T("ficaram mais frequentes entre ") : Lang.T("ficaram mais raras entre ")) + when, Text = Lang.T("Antes: ") + x.Falls0 + Lang.T(" em ") + x.Hours0.ToString("0", Lang.Culture) + unit + Lang.T(". Depois: ") + x.Falls1 + Lang.T(" em ") + x.Hours1.ToString("0", Lang.Culture) + " h." + (with.Count == 0 ? Lang.T(" Nada do que acompanho mudou nesse intervalo.") : with.Count == 1 ? Lang.T(" Nesse intervalo só mudou: ") + with[0] + "." : Lang.T(" Nesse intervalo mudaram: ") + string.Join(", ", with.GetRange(0, Math.Min(6, with.Count)).ToArray()) + (with.Count > 6 ? Lang.T(" e mais ") + (with.Count - 6) : "") + Lang.T(". Pelas quedas, não dá para separar um do outro.")) + code });
            }
            return r;
        }
    }
}
