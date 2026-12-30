using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// How the thermostat reacts. The first values only have to be safe on any computer; the good ones are learned on each.
    public sealed class Gains
    {
        public double Soft { get; set; } public double Down { get; set; } public double Up { get; set; } public double Dead { get; set; } // how much of a new reading counts, MHz per °C each way, °C below the ceiling where nothing is done
        public int Rise { get; set; } public int Fall { get; set; } public double Wait { get; set; } // smallest change worth sending, in MHz, and the seconds between two of them
        public Gains() { Soft = 1; Down = 35; Up = 30; Rise = Fall = 50; }
        public Gains(double soft, double down, double up, double dead, int rise, int fall, double wait) { Soft = soft; Down = down; Up = up; Dead = dead; Rise = rise; Fall = fall; Wait = wait; }
        internal bool Sane { get { return Soft >= .2 && Soft <= 1 && Down >= 5 && Down <= 80 && Up >= 5 && Up <= 80 && Dead >= 0 && Dead <= 1.5 && Rise >= 25 && Rise <= 200 && Fall >= 25 && Fall <= 200 && Wait >= 0 && Wait <= 6; } }
    }

    /// Learns how this very processor heats up, while the thermostat is holding it, and tries other ways of reacting on that
    /// model before touching anything. The winner goes into use on trial and only stays if the real numbers agree.
    public sealed class Tamer
    {
        public sealed class Score { public double Seconds { get; set; } public double Heat { get; set; } public double Clock { get; set; } public double Over { get; set; } public int Sets { get; set; } internal double Temp { get { return Heat / Math.Max(1, Seconds); } } internal double Mhz { get { return Clock / Math.Max(1, Seconds); } } internal double Hot { get { return Over / Math.Max(1, Seconds); } } internal double Rate { get { return Sets * 60 / Math.Max(1, Seconds); } } }
        /// Next second: T + A + B * GHz^Power - C * T.
        public sealed class Model { public double A { get; set; } public double B { get; set; } public double C { get; set; } public double Power { get; set; } public double Error { get; set; } public double Still { get; set; } }
        public sealed class State { public string Chip { get; set; } public string Phase { get; set; } public Gains Now { get; set; } public Gains Before { get; set; } public Score Was { get; set; } public Score Is { get; set; } public Model Heat { get; set; } public double Rest { get; set; } public string When { get; set; } } // Phase: learn, trial, kept, undone, same
        const int Need = 600; const double Again = 5 * 3600; readonly string file; State s; readonly List<double[]> rows = new List<double[]>(); bool gap = true; internal Func<Action, bool> Later = delegate(Action a) { return System.Threading.ThreadPool.QueueUserWorkItem(delegate { a(); }); }; volatile bool busy; volatile State ready;
        public Tamer(string path, string chip) { file = path; s = Load(path); if (s.Chip != chip) { s = Fresh(); s.Chip = chip; } if (s.Phase == "trial") s.Is = new Score(); }
        static State Fresh() { State n = new State(); n.Phase = "learn"; n.Now = new Gains(); n.Is = new Score(); return n; }
        public static State Load(string path) { try { if (path != null && File.Exists(path)) { State l = Store.Js().Deserialize<State>(Store.Text(path)); if (l != null && l.Now != null && l.Now.Sane && l.Phase != null && (l.Before == null || l.Before.Sane) && (l.Phase != "trial" || l.Before != null && l.Was != null)) { if (l.Is == null) l.Is = new Score(); return l; } } } catch (Exception) { } return Fresh(); }
        public State Now { get { return s; } } public Gains Use { get { return s.Now; } }
        /// What was learned did not open at the start: as soon as it opens it is worth more than the little learned since then.
        internal void Late() { if (file == null || busy || !Store.Shut(file)) return; State had = Load(file); if (Store.Shut(file) || had.Chip != s.Chip) return; s = had; if (s.Phase == "trial") s.Is = new Score(); rows.Clear(); gap = true; ready = null; }
        void Save() { if (file != null) Store.Write(file, Store.Js().Serialize(s)); }
        /// The processor is not being held now, or a reading was missed: what comes next does not follow from what came before.
        public void Break() { gap = true; }
        /// sent: how many times the limit was really sent in this step. true when the way of reacting changed.
        public bool Add(double temp, double mhz, int ceiling, int sent, double seconds)
        {
            State done = ready; if (done != null) { ready = null; busy = false; s = done; rows.Clear(); Save(); if (s.Phase == "trial") return true; } if (temp < 0 || mhz <= 0 || seconds < .5 || seconds > 2) { Break(); return false; }
            Score w = s.Is; w.Seconds += seconds; w.Heat += temp * seconds; w.Clock += mhz * seconds; if (temp >= ceiling + 3) w.Over += seconds; w.Sets += sent;
            if (s.Phase == "trial") { if (w.Seconds < Need) return false; bool good = Better(s.Was, w); if (!good) s.Now = s.Before; s.Phase = good ? "kept" : "undone"; s.When = Store.Stamp(DateTime.Now); s.Rest = 0; if (!good) s.Is = new Score(); Save(); return !good; }
            if (s.Phase != "learn") { s.Rest += seconds; if (s.Rest < Again) return false; s.Phase = "learn"; s.Rest = 0; s.Is = new Score(); rows.Clear(); return false; }
            if (busy) return false; rows.Add(new double[] { temp, mhz, gap ? 0 : 1 }); gap = false; if (rows.Count < Need) return false; busy = true; List<double[]> copy = new List<double[]>(rows); State from = s; Later(delegate { State n; try { n = Think(from, copy, ceiling); } catch (Exception) { n = Next(from, "same", null); } ready = n; }); return false;
        }
        /// The real numbers of the trial: cooler or as cool, without giving clock away, and with less fuss.
        internal static bool Better(Score was, Score now) { return now.Temp >= was.Temp - .7 && now.Temp <= was.Temp + 1 && now.Hot <= was.Hot + .03 && now.Rate <= was.Rate * .9; }
        static State Next(State f, string phase, Model m) { State n = new State(); n.Chip = f.Chip; n.Phase = phase; n.Now = f.Now; n.Before = f.Before; n.Was = f.Is; n.Is = new Score(); n.Heat = m ?? f.Heat; n.When = Store.Stamp(DateTime.Now); return n; }
        static State Think(State f, List<double[]> l, int ceiling)
        {
            List<double> rest; Model m = Fit(l, out rest); if (m == null) return Next(f, "same", null); double most = 0; foreach (double[] r in l) most = Math.Max(most, r[1]); double free = Math.Max(most, PowerPlan.Top); Gains best = Choose(m, rest.GetRange(0, rest.Count / 2), f.Now, free, ceiling); if (best != null) { List<double> other = rest.GetRange(rest.Count / 2, rest.Count - rest.Count / 2); Score a = Try(m, other, f.Now, free, ceiling), b = Try(m, other, best, free, ceiling); if (b.Sets > a.Sets * .9 || b.Mhz < a.Mhz * .998 || b.Hot > a.Hot + .02) best = null; } /* chosen on one half of what was seen, proved on the other */ if (best == null) return Next(f, "same", m); State n = Next(f, "trial", m); n.Before = f.Now; n.Now = best; return n;
        }
        /// Least squares for several shapes of the curve; null when the readings do not explain the heat.
        internal static Model Fit(List<double[]> l, out List<double> rest)
        {
            Model best = null; rest = null; double mean = 0, still = 0; int n = 0; for (int i = 1; i < l.Count; i++) if (l[i][2] > 0) { mean += l[i][0] - l[i - 1][0]; n++; } if (n < 200) return null; mean /= n; for (int i = 1; i < l.Count; i++) if (l[i][2] > 0) still += Math.Pow(l[i][0] - l[i - 1][0] - mean, 2); still = Math.Sqrt(still / n);
            foreach (double p in new double[] { 1, 1.5, 2, 2.5, 3 })
            {
                double[,] a = new double[3, 4]; for (int i = 1; i < l.Count; i++) { if (l[i][2] <= 0) continue; double[] x = { 1, Math.Pow(l[i][1] / 1000, p), -l[i - 1][0] }; double y = l[i][0] - l[i - 1][0]; for (int j = 0; j < 3; j++) { for (int k = 0; k < 3; k++) a[j, k] += x[j] * x[k]; a[j, 3] += x[j] * y; } }
                double[] w = Solve(a); if (w == null || w[1] <= 0 || w[2] <= .003 || w[2] >= .95) continue; double e = 0; List<double> r = new List<double>(); for (int i = 1; i < l.Count; i++) if (l[i][2] > 0) { double d = l[i][0] - l[i - 1][0] - (w[0] + w[1] * Math.Pow(l[i][1] / 1000, p) - w[2] * l[i - 1][0]); e += d * d; r.Add(d); } e = Math.Sqrt(e / n);
                if (best == null || e < best.Error) { best = new Model { A = w[0], B = w[1], C = w[2], Power = p, Error = e, Still = still }; rest = r; }
            }
            return best != null && best.Error < best.Still * .97 ? best : null;
        }
        static double[] Solve(double[,] a)
        {
            for (int i = 0; i < 3; i++) { int top = i; for (int j = i + 1; j < 3; j++) if (Math.Abs(a[j, i]) > Math.Abs(a[top, i])) top = j; if (Math.Abs(a[top, i]) < 1e-9) return null; for (int k = 0; k < 4; k++) { double t = a[i, k]; a[i, k] = a[top, k]; a[top, k] = t; } for (int j = 0; j < 3; j++) if (j != i) { double f = a[j, i] / a[i, i]; for (int k = i; k < 4; k++) a[j, k] -= f * a[i, k]; } } return new double[] { a[0, 3] / a[0, 0], a[1, 3] / a[1, 1], a[2, 3] / a[2, 2] };
        }
        sealed class Paper : IClockLimit { public int Now, Sets; public bool Set(int mhz) { Now = mhz; Sets++; return true; } public void Restore() { Now = 0; Sets++; } }
        /// The real thermostat against the learned processor, with the same shakes that were seen on it, in the order they came.
        internal static Score Try(Model m, List<double> shakes, Gains g, double free, int ceiling)
        {
            Paper p = new Paper(); Thermostat t = new Thermostat(p); t.Use(g); double temp = ceiling; Score s = new Score(); for (int i = 0; i < shakes.Count + 40; i++) { double mhz = p.Now > 0 ? Math.Min(free, p.Now) : free; temp += m.A + m.B * Math.Pow(mhz / 1000, m.Power) - m.C * temp + (i < 40 ? 0 : shakes[i - 40]); temp = Math.Max(20, Math.Min(ceiling + 12, temp)); if (i == 40) p.Sets = 0; t.Tick(Math.Round(temp), mhz, ceiling, 1); if (i < 40) continue; s.Seconds++; s.Heat += temp; s.Clock += mhz; if (Math.Round(temp) >= ceiling + 3) s.Over++; } s.Sets = p.Sets; return s;
        }
        /// The best of all, or null when nothing beats what is in use by a margin worth a change. Losing clock is never accepted.
        internal static Gains Choose(Model m, List<double> shakes, Gains now, double free, int ceiling)
        {
            Score was = Try(m, shakes, now, free, ceiling); if (was.Sets < 5) return null; Gains best = null; double cost = .85;
            foreach (double soft in new double[] { .4, .6, 1 }) foreach (double down in new double[] { 10, 15, 22, 35 }) foreach (double up in new double[] { 10, 15, 22, 30 }) foreach (double dead in new double[] { 0, .5 }) foreach (int rise in new int[] { 50, 75, 100 }) foreach (double wait in new double[] { 0, 2, 4 })
            {
                Gains g = new Gains(soft, down, up, dead, rise, 50, wait); Score x = Try(m, shakes, g, free, ceiling); if (x.Mhz < was.Mhz * .999 || x.Hot > was.Hot + .01 || x.Temp > was.Temp + .5) continue; double c = (double)x.Sets / was.Sets - 40 * (x.Mhz / was.Mhz - 1); if (c < cost) { cost = c; best = g; }
            }
            return best;
        }
        public static string Words(State s)
        {
            CultureInfo br = Lang.Culture; if (s == null) return ""; if (s.Phase == "learn") return s.Is.Seconds < 60 ? "" : Lang.T("Aprendendo como este processador esquenta: ") + (Math.Min(1, s.Is.Seconds / Need)).ToString("0%", br) + "."; if (s.Phase == "trial") return Lang.T("Aprendi como este processador esquenta e estou testando um jeito mais calmo de segurar a temperatura.");
            if (s.Phase == "kept") return Lang.T("Ajustado para este processador: as trocas de limite foram de ") + s.Was.Rate.ToString("0.0", br) + Lang.T(" para ") + s.Is.Rate.ToString("0.0", br) + Lang.T(" por minuto, com média de ") + s.Is.Temp.ToString("0", br) + " °C."; if (s.Phase == "undone") return Lang.T("Testei outro jeito de segurar a temperatura e ele não foi melhor aqui, então voltei ao anterior."); return "";
        }
    }
}
