using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Where each tile of the menu goes and how tall it is. The columns are all of the same width, in every part of the menu, and what the tile has to say
    /// decides its height, counted in lines of the menu: what is going on is tall, what is quiet is short, and what is empty is one line. The order never
    /// changes, down each column and then the next, so the hand learns it; only the heights do. The columns always end together.
    static class Colonnade
    {
        internal const double Line = 44, Seam = 8; /// The tallest tile there is, in lines.
        internal const int Tallest = 5;
        internal static double High(int lines) { return lines * (Line + Seam) - Seam; }
        /// How each height serves a tile: 0 is the one its content asks for, less is worse, and a height it does not have is out of question. least and most: between
        /// which it looks right; ideal: the one that shows all it has; weight: how much is lost with each line taken away, and more when only the name and a word are left.
        internal static double[] Ask(int least, int ideal, int most, double weight) { double[] w = new double[Tallest + 1]; for (int h = 0; h <= Tallest; h++) w[h] = h < Math.Max(1, least) || h > most ? double.NegativeInfinity : h <= ideal ? -weight * (ideal - h) - (h == 1 && ideal > 1 ? weight * 1.6 : 0) : -1.4 * (h - ideal); return w; }
        internal sealed class Place { public int Col, Row, High; }
        /// home: the column each one has when there is nothing in the way, or null. rows: how many lines the panel takes. null when it cannot be done in so many.
        internal static List<Place> Deal(List<double[]> ask, int cols, int most, int[] home, out int rows) { double worth; return Deal(ask, cols, most, home, out rows, out worth); }
        static List<Place> Deal(List<double[]> ask, int cols, int most, int[] home, out int rows, out double top)
        {
            int n = ask.Count; rows = 0; top = double.NegativeInfinity; List<Place> best = null; if (n == 0 || cols < 1) return null; for (int high = 1; high <= most; high++)
            {
                /* of[i, j]: the best way of filling a whole column with the tiles from i to j */ double[,] of = new double[n + 1, n + 1]; for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++) of[i, j] = double.NegativeInfinity;
                for (int i = 0; i < n; i++) { double[] at = new double[high + 1]; for (int h = 1; h <= high; h++) at[h] = double.NegativeInfinity; for (int j = i; j < n; j++) { at = Next(at, ask[j], high); of[i, j + 1] = at[high]; } }
                double[,] all = new double[cols + 1, n + 1]; int[,] cut = new int[cols + 1, n + 1]; for (int c = 0; c <= cols; c++) for (int j = 0; j <= n; j++) all[c, j] = c == 0 && j == 0 ? 0 : double.NegativeInfinity;
                for (int c = 1; c <= cols; c++) for (int j = c; j <= n; j++) for (int i = c - 1; i < j; i++) { double v = all[c - 1, i] + of[i, j]; if (double.IsNegativeInfinity(v)) continue; if (home != null) for (int k = i; k < j; k++) v -= 2.4 * Math.Abs(home[k] - (c - 1)); if (v > all[c, j]) { all[c, j] = v; cut[c, j] = i; } }
                double worth = all[cols, n] - .5 * high; if (double.IsNegativeInfinity(worth) || worth <= top + 1e-9) continue; top = worth; rows = high; best = new List<Place>(new Place[n]); int end = n; for (int c = cols; c >= 1; c--) { int from = cut[c, end]; Fill(ask, from, end, high, c - 1, best); end = from; }
            }
            return best;
        }
        /// The same, with the last row as one line of cards. null when it cannot be: then the columns only end together.
        internal static List<Place> Footed_(string part, List<double[]> ask, int cols, int most, int[] home, out int rows)
        {
            rows = 0; if (home == null || cols < 2 || Array.IndexOf(Footed, part) < 0) return null; double best = double.NegativeInfinity; List<Place> to = null; for (int foot = 2; foot <= 4; foot++)
            {
                List<double[]> with = new List<double[]>(); for (int i = 0; i < ask.Count; i++) { if (i + 1 < ask.Count && home[i + 1] == home[i]) { with.Add(ask[i]); continue; } double[] w = (double[])ask[i].Clone(); /* the one of the last row may be taller than it asked, and never shorter than it can be */ for (int h = 2; h <= Tallest; h++) if (double.IsNegativeInfinity(w[h]) && !double.IsNegativeInfinity(w[h - 1])) w[h] = w[h - 1] - 2.5; for (int h = 0; h <= Tallest; h++) if (h != foot) w[h] = double.NegativeInfinity; with.Add(w); }
                int lines; double worth; List<Place> at = Deal(with, cols, most, home, out lines, out worth); if (at == null || worth <= best) continue; bool stay = true; for (int i = 0; i < at.Count; i++) stay &= at[i].Col == home[i]; if (!stay) continue; best = worth; to = at; rows = lines;
            } return to;
        }
        /// The same, and never null: in more lines when they do not fit in so many, and, when the heights they ask for cannot make columns that end together, some taller than they asked.
        internal static List<Place> Place_(List<double[]> ask, int cols, int most, int[] home, out int rows)
        {
            rows = 0; for (int turn = 0; turn < 2; turn++) { for (int high = most; high <= Math.Max(most, ask.Count * Tallest); high++) { List<Place> at = Deal(ask, cols, high, home, out rows); if (at != null) return at; } ask = ask.ConvertAll<double[]>(delegate(double[] w) { double[] to = (double[])w.Clone(); for (int h = 2; h <= Tallest; h++) if (double.IsNegativeInfinity(to[h]) && !double.IsNegativeInfinity(to[h - 1])) to[h] = to[h - 1] - 6; return to; }); } return null;
        }
        static double[] Next(double[] at, double[] one, int high) { double[] to = new double[high + 1]; for (int h = 0; h <= high; h++) { to[h] = double.NegativeInfinity; for (int k = 1; k <= Math.Min(h, Tallest); k++) to[h] = Math.Max(to[h], at[h - k] + one[k]); } return to; }
        /// The heights of the tiles of one column, once it is known which they are.
        static void Fill(List<double[]> ask, int from, int end, int high, int col, List<Place> to)
        {
            List<double[]> way = new List<double[]>(); double[] at = new double[high + 1]; for (int h = 1; h <= high; h++) at[h] = double.NegativeInfinity; way.Add(at); for (int i = from; i < end; i++) { at = Next(at, ask[i], high); way.Add(at); } int left = high; for (int i = end - 1; i >= from; i--) { double[] was = way[i - from]; int pick = 1; double most = double.NegativeInfinity; for (int k = 1; k <= Math.Min(left, Tallest); k++) if (was[left - k] + ask[i][k] > most) { most = was[left - k] + ask[i][k]; pick = k; } left -= pick; to[i] = new Place { Col = col, Row = left, High = pick }; }
        }
        /// How many columns: few pages stay in two, so that the panel is only as wide as what is in it. A list of answers is one.
        internal static int Cols(double window, int pages, bool list, string part = null) { return list || pages < 2 || window < 620 ? 1 : window < 1000 || pages < 5 || part == "settings" ? 2 : 3; }
        /// The column where each page of a part lives, by what it is about, and the order down each column.
        internal static readonly Dictionary<string, string[]> Homes = new Dictionary<string, string[]> { { "games", new string[] { "now hud bench", "games loads alerts", "player friends free reels" } }, { "pc", new string[] { "machine", "desk controls cloak now", "alerts advice memory" } }, { "agent", new string[] { "doing #assist", "talk", "tasks mind models trial" } }, { "day", new string[] { "day", "cams net" } }, { "settings", new string[] { "#general #agent #assist", "#links #areas" } } };
        /// The parts whose last row is one line of cards: the last one of each column has the same height as the others, so that they begin and end together.
        static readonly string[] Footed = { "games" };
        /// The same with two columns.
        static readonly Dictionary<string, string[]> Halves = new Dictionary<string, string[]> { { "games", new string[] { "now hud games bench", "loads player friends free reels alerts" } }, { "pc", new string[] { "machine desk controls cloak", "now alerts advice memory" } }, { "agent", new string[] { "doing talk", "#assist tasks mind models trial" } }, { "settings", new string[] { "#general #agent", "#assist #links #areas" } } };
        internal static int Home(string part, string id, int cols = 3) { string[] l; if (part != null && (cols == 2 && Halves.TryGetValue(part, out l) || Homes.TryGetValue(part, out l))) for (int i = 0; i < l.Length; i++) if (Array.IndexOf(l[i].Split(' '), id) >= 0) return i; return -1; }
        /// In the order of the homes. One that is not in them stays at the end, so that a new page is never lost.
        internal static void Sort(string part, List<string[]> pages, int cols = 3) { string[] l; if (part == null || !(cols == 2 && Halves.TryGetValue(part, out l)) && !Homes.TryGetValue(part, out l)) return; List<string> order = new List<string>(string.Join(" ", l).Split(' ')); List<string[]> was = new List<string[]>(pages); Func<string[], int> at = delegate(string[] p) { int i = order.IndexOf(p[0]); return i < 0 ? 99 + was.IndexOf(p) : i; }; pages.Sort(delegate(string[] a, string[] b) { return at(a).CompareTo(at(b)); }); }
    }
}
