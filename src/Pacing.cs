using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// How long a painting takes, and how much of it is worth painting. A drawing asked for in a few lines is not a hundred coats.
    /// The time is not a number of this or that computer: it starts as a guess and becomes what the first coats really took here.
    internal sealed partial class Easel
    {
        internal const int Few = 0, Usual = 1, Rich = 2, Real = 3;
        static readonly Regex few = new Regex(@"\b(?:poucos? (?:tracos?|riscos?|detalhes?|linhas?)|(?:bem |mais )?simples(?:inh[oa])?|simplesinh[oa]|basic[oa]|rapid(?:o|a|inho|inha)|so (?:o |um )?(?:contorno|esboco|rabisco)|rabisc\w*|esboco|sem (?:muito )?detalhes?|minimalist\w*|few (?:lines|strokes|details)|simple|quick|basic|rough|sketchy)\b"),
            real = new Regex(@"\b(?:realist\w*|hiper-?realist\w*|como (?:uma )?foto\w*|fotografic[oa]|realistic|photo-?realistic|lifelike)\b"), rich = new Regex(@"\b(?:(?:bem |muito |mais |super )?detalhad[oa]s?|(?:cheio|cheia|rico|rica|muitos?|com) (?:de |em )?detalhes?|caprichad[oa]|capricha|elaborad[oa]|detailed|intricate|elaborate)\b");
        /// How much was asked for, in the words of the person.
        internal static int Depth(string request) { string s = Talk.Plain(request ?? ""); return few.IsMatch(s) ? Few : real.IsMatch(s) ? Real : rich.IsMatch(s) ? Rich : Usual; }
        /// The same words for who draws: what was cut from the sentence with "no Paint, ..." is part of what was asked.
        internal static string Asked(string what, int depth) { return depth == Usual || Depth(what) == depth ? what : what + (depth == Few ? Lang.T(", em poucos traços") : depth == Real ? Lang.T(", realista") : Lang.T(", com muitos detalhes")); }
        /// The seconds of painting each one is worth.
        internal static double Budget(int depth) { return depth == Few ? 45 : depth == Usual ? 100 : depth == Rich ? 200 : 330; }
        static readonly int[][] steps = { new int[] { 38, 8 }, new int[] { 26, 10 }, new int[] { 18, 14 }, new int[] { 12, 24 }, new int[] { 8, 30 }, new int[] { 6, 0 } }, bare = { new int[] { 12, 0 }, new int[] { 8, 0 }, new int[] { 6, 0 } }; // bare: in a few lines nobody goes back to touch up what the brush did not reach
        /// The richest plan that fits in the time.
        internal static Easel Plan(Bitmap picture, Color key, bool covered, int depth)
        {
            double most = Budget(depth); Easel e = null; int[][] tries = depth == Few ? bare : steps; for (int i = 0; i < tries.Length; i++) { e = new Easel(); e.Make(picture, tries[i][0], tries[i][1], key, covered); e.Join(); if (e.Count <= Most && e.Full <= Most * 3 / 2 && e.Left(0) <= most * 1.5) break; } e.Trim(0, most); return e;
        }

        // ---- the time
        double dye = 1.1, work = 1; int dyes; double spent, thought; // seconds to change the color; how many times slower this computer is than the guess for the rest
        static double Guess(Coat c)
        {
            if (c.Pours != null) return .7 + .1 * c.Pours.Count; double far = 0; foreach (int[] l in c.Lines) for (int i = 0; i + 3 < l.Length; i += 2) far += Math.Sqrt((double)(l[i + 2] - l[i]) * (l[i + 2] - l[i]) + (double)(l[i + 3] - l[i + 1]) * (l[i + 3] - l[i + 1])); return .2 + c.Lines.Count * .012 + far * .00016;
        }
        /// What a coat really took. changed: the seconds spent choosing its color, below zero when it was already in the brush.
        internal void Took(Coat c, double changed, double rest)
        {
            if (changed >= 0) { dyes++; dye += (changed - dye) / Math.Min(dyes, 6); } spent += rest; thought += Guess(c); if (thought > .5) work = Math.Max(.2, Math.Min(12, spent / thought));
        }
        /// The seconds that are still to go, from this coat on.
        internal double Left(int from) { double t = 0; for (int i = from; i < Coats.Count; i++) t += Guess(Coats[i]) * work + (i == 0 || Coats[i].Ink != Coats[i - 1].Ink ? dye : 0); return t; }
        /// In the words of a person, never more exact than it is.
        internal static string Say(double seconds) { return seconds < 8 ? Lang.T("poucos segundos") : seconds < 55 ? (int)(Math.Ceiling(seconds / 5) * 5) + " s" : seconds < 100 ? Lang.T("1 minuto") : (int)Math.Round(seconds / 60) + Lang.T(" minutos"); }

        // ---- the same drawing with fewer changes
        void Reach_(bool[] on, Coat c)
        {
            int[] m = new int[on.Length]; foreach (int[] l in c.Lines) Stamp(m, l, c.Width + 2, 1); for (int i = 0; i < on.Length; i++) if (m[i] == 1) on[i] = true; if (c.Pours != null) { foreach (Pour p in c.Pours) for (int i = 0; i < on.Length; i++) if (p.Reach[i]) on[i] = true; foreach (Coat e in c.Else) Reach_(on, e); }
        }
        /// From this coat on, the ones that follow with the same color.
        int Run(int at) { int n = 1; while (at + n < Coats.Count && Coats[at + n].Ink == Coats[at].Ink) n++; return n; }
        /// Coats of one color that nothing separates become one: nobody goes back to a color to paint what could have been painted with it before.
        internal void Join()
        {
            List<List<Coat>> runs = new List<List<Coat>>(); for (int i = 0; i < Coats.Count; ) { int n = Run(i); runs.Add(Coats.GetRange(i, n)); i += n; } if (runs.Count < 150)
            {
                List<bool[]> at = runs.ConvertAll<bool[]>(delegate(List<Coat> r) { bool[] on = new bool[Wide * High]; foreach (Coat c in r) Reach_(on, c); return on; });
                for (int b = 1; b < runs.Count; b++)
                {
                    if (runs[b].Exists(delegate(Coat c) { return c.Pours != null; })) continue; for (int a = b - 1; a >= 0; a--)
                    {
                        if (runs[a][0].Ink == runs[b][0].Ink) { runs[a].AddRange(runs[b]); for (int i = 0; i < at[a].Length; i++) at[a][i] |= at[b][i]; runs.RemoveAt(b); at.RemoveAt(b); b--; break; }
                        bool cross = false; for (int i = 0; i < at[a].Length && !cross; i++) cross = at[a][i] && at[b][i]; if (cross) break;
                    }
                }
            }
            Coats.Clear(); foreach (List<Coat> r in runs) foreach (Coat c in r) { Coat last = Coats.Count == 0 ? null : Coats[Coats.Count - 1]; if (last != null && last.Ink == c.Ink && last.Width == c.Width && last.Pours == null && c.Pours == null) { Coat both = new Coat { Width = c.Width, Ink = c.Ink }; both.Lines.AddRange(last.Lines); both.Lines.AddRange(c.Lines); Coats[Coats.Count - 1] = both; } else Coats.Add(c); }
        }
        sealed class Bit { public List<Coat> All = new List<Coat>(); public double Loss; public bool Whole; public readonly List<bool[]> Parts = new List<bool[]>(); /* where each part of it leaves paint */ }
        /// Leaves out what is least missed, for the seconds it would take, until the rest fits. What is seen at once stays, whatever the time.
        internal void Trim(int from, double seconds)
        {
            if (Left(from) <= seconds) return; double[] paper = Eye(255, 255, 255); int size = Wide * High; int[] now = new int[size]; for (int i = 0; i < size; i++) now[i] = -1; for (int i = 0; i < from; i++) Own_(now, Coats[i]); int[] over = new int[size]; /* how many layers cover each place: the last one to go would leave bare paper */ for (int i = 0; i < size; i++) if (now[i] != -1) over[i] = 1; List<Bit> bits = new List<Bit>(); for (int i = from; i < Coats.Count; )
            {
                int n = Run(i), last = -1; for (int j = 0; j < n; j++) if (Coats[i + j].Pours != null || Coats[i + j].Width > 3) last = j; int[] was = (int[])now.Clone(); for (int j = 0; j <= last; j++) Own_(now, Coats[i + j]); int[] mid = (int[])now.Clone(); for (int j = last + 1; j < n; j++) Own_(now, Coats[i + j]);
                bool[] fat = Laid_(i, last + 1), slim = Laid_(i + last + 1, n - last - 1); for (int k = 0; k < size; k++) over[k] += (fat[k] ? 1 : 0) + (slim[k] ? 1 : 0); Bit whole = new Bit { Whole = true, Loss = Lost(was, now, paper) }; whole.Parts.Add(fat); whole.Parts.Add(slim); whole.All.AddRange(Coats.GetRange(i, n)); bits.Add(whole); if (last >= 0 && last + 1 < n) { Bit thin = new Bit { Loss = Lost(mid, now, paper) }; thin.Parts.Add(slim); thin.All.AddRange(Coats.GetRange(i + last + 1, n - last - 1)); bits.Add(thin); } i += n;
            }
            bits.Sort(delegate(Bit a, Bit b) { return (a.Loss / Cost(a)).CompareTo(b.Loss / Cost(b)); }); HashSet<bool[]> gone = new HashSet<bool[]>(); foreach (double most in new double[] { 2.5, 6 }) foreach (Bit b in bits) { if (b.Loss > most || b.Loss > 2.5 && Left(from) <= seconds * 1.4) continue; if (Left(from) <= seconds) break; if (Coats.FindAll(delegate(Coat c) { return b.All.Contains(c); }).Count >= Coats.Count - from) continue; /* the last one is where the whole sheet is checked */ List<bool[]> left = b.Parts.FindAll(delegate(bool[] p) { return !gone.Contains(p); }); int bare_ = 0; for (int k = 0; k < size; k++) { int less = 0; foreach (bool[] p in left) if (p[k]) less++; if (less > 0 && over[k] == less) bare_++; } if (bare_ > size * (b.Whole ? .0004 : .001)) continue; /* a hole is worse than a minute */ foreach (bool[] p in left) { gone.Add(p); for (int k = 0; k < size; k++) if (p[k]) over[k]--; } Coats.RemoveAll(delegate(Coat c) { return b.All.Contains(c); }); }
        }
        bool[] Laid_(int at, int n) { int[] on = new int[Wide * High]; for (int i = 0; i < on.Length; i++) on[i] = -1; for (int i = 0; i < n; i++) Own_(on, Coats[at + i]); return Array.ConvertAll<int, bool>(on, delegate(int v) { return v != -1; }); }
        double Cost(Bit b) { double t = b.Whole ? dye : 0; foreach (Coat c in b.All) t += Guess(c) * work; return t; }
        /// What was laid under everything only counts where it is the right color: anywhere else, a layer that is left out leaves a hole just the same.
        void Own_(int[] on, Coat c) { if (!c.Under || ground == null) { Lay_(on, c); return; } int[] all = (int[])on.Clone(); Lay_(all, c); for (int i = 0; i < on.Length; i++) if (ground[i]) on[i] = all[i]; }
        void Lay_(int[] on, Coat c) { int own = c.Ink.ToArgb(); foreach (int[] l in c.Lines) Stamp(on, l, c.Width, own); if (c.Pours != null) foreach (Pour p in c.Pours) { int v = on[p.Y * Wide + p.X]; for (int i = 0; i < on.Length; i++) if (p.Reach[i] && on[i] == v) on[i] = own; } }
        /// How much is missed: how different the colors are, and over how much of the sheet. An eye is small and very different; a shade is large and almost the same.
        static double Lost(int[] was, int[] now, double[] paper)
        {
            double sum = 0; int n = 0; Dictionary<long, double> seen = new Dictionary<long, double>(); for (int i = 0; i < was.Length; i++) { if (was[i] == now[i]) continue; long pair = ((long)(uint)was[i] << 32) | (uint)now[i]; double d; if (!seen.TryGetValue(pair, out d)) { Color a = Color.FromArgb(was[i]), b = Color.FromArgb(now[i]); d = Far(Eye(a.R, a.G, a.B), Eye(b.R, b.G, b.B)); if (was[i] == -1) d = Math.Max(d, .08); /* bare paper in the middle of a painting is a hole, however pale what goes there is */ seen[pair] = d; } sum += d; n++; } return n == 0 ? 0 : sum / Math.Sqrt(n);
        }
    }
}
