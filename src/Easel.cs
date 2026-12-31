using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// One color with one width of brush, and every line that goes with it, each one a single touch of the brush: x, y, x, y and so on, in the pixels of the plan.
    internal sealed class Coat { public int Width; public Color Ink; public List<int[]> Lines = new List<int[]>(); /* Pours: where the bucket is poured, one touch each, and Else the same thing with the brush, for the program that has no bucket or when the closed place is not closed on the screen */ public List<Pour> Pours; public List<Coat> Else; public bool Under; /* laid below everything, so that no paper shows between two shapes */ public string Hex { get { return "#" + Ink.R.ToString("X2") + Ink.G.ToString("X2") + Ink.B.ToString("X2"); } } }

    /// One touch of the bucket: x and y, and every place it may reach. What is outside of it must never change.
    internal sealed class Pour { public int X, Y; public System.Collections.BitArray Reach; }

    /// Turns a picture into what a hand does with a brush: few colors, the large areas first and with the thick brush, then
    /// around the edge of each one in a single movement, and at last the thin lines. What comes later may cover what came before.
    internal sealed partial class Easel
    {
        internal const int Side = 640, Sharp = 960; /* for a drawing with small letters: a picture of this size keeps it */ internal const int Most = 2600; public int Wide, High; public List<Coat> Coats = new List<Coat>(); public int Count { get { int n = 0; foreach (Coat c in Coats) n += c.Lines.Count + (c.Pours == null ? 0 : c.Pours.Count); return n; } }
        /// The most it takes, when the bucket cannot be used.
        internal int Full { get { int n = 0; foreach (Coat c in Plain()) n += c.Lines.Count; return n; } }
        /// The same plan with only the brush.
        internal List<Coat> Plain() { List<Coat> l = new List<Coat>(); foreach (Coat c in Coats) if (c.Pours == null) l.Add(c); else l.AddRange(c.Else); return l; }
        /// The plan with as much detail as fits in the number of lines a person has the patience to watch.
        internal static Easel Plan(Bitmap picture) { return Plan(picture, Color.Empty, false); }
        /// key: the color that stands for what must not be touched. covered: the sheet is not white, so white has to be painted too.
        internal static Easel Plan(Bitmap picture, Color key, bool covered) { Easel e = null; int[][] tries = { new int[] { 38, 8 }, new int[] { 18, 14 }, new int[] { 12, 24 }, new int[] { 8, 0 } }; foreach (int[] t in tries) { e = new Easel(); e.Make(picture, t[0], t[1], key, covered); if (e.Count <= Most && e.Full <= Most * 3 / 2) break; } return e; }
        bool[] ground; /* where the color that was laid under everything is the right one */ byte[] label; Color[] ink; int[] made, core; /* core: the same as made, but only where the color is certain, in the middle of each line: the edge of a brush is soft, and a bucket goes through what is soft */ bool pours; int blind = -2;
        void Make(Bitmap from, int colors, int thin, Color key, bool covered)
        {
            int long_ = Math.Max(from.Width, from.Height); double k = (key.IsEmpty ? long_ == Sharp ? Sharp : Side : Math.Min(Side, long_)) / (double)long_; Wide = Math.Max(16, (int)Math.Round(from.Width * k)); High = Math.Max(16, (int)Math.Round(from.Height * k)); int[] p = new int[Wide * High];
            using (Bitmap b = new Bitmap(Wide, High, PixelFormat.Format32bppArgb)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(from, new Rectangle(0, 0, Wide, High), new Rectangle(0, 0, from.Width, from.Height), GraphicsUnit.Pixel); } BitmapData d = b.LockBits(new Rectangle(0, 0, Wide, High), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < High; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * Wide, Wide); } finally { b.UnlockBits(d); } }
            HashSet<int> tones = new HashSet<int>(); foreach (int v in p) { tones.Add(v); if (tones.Count > 90) break; } bool flat = tones.Count <= 90; /* what I drew has no noise to take away, and calming it would erase the shine of one eye and not of the other */ int[] raw = p; if (!flat) p = Calm(p); Colors(p, colors, flat); int none = -1; /* what stands for "do not touch" has no thin parts to paint */ if (!key.IsEmpty) { double[] no_ = Eye(key.R, key.G, key.B); none = 0; for (int i = 1; i < ink.Length; i++) if (Far(Eye(ink[i].R, ink[i].G, ink[i].B), no_) < Far(Eye(ink[none].R, ink[none].G, ink[none].B), no_)) none = i; } Split(none); int n = ink.Length; int[] area = new int[n], edge = new int[n]; for (int i = 0; i < label.Length; i++) { area[label[i]]++; int x = i % Wide, y = i / Wide; if (x == 0 || y == 0 || x == Wide - 1 || y == High - 1) edge[label[i]]++; }
            int back = 0; for (int i = 1; i < n; i++) if (edge[i] > edge[back]) back = i; if (!key.IsEmpty) { back = 0; double[] no = Eye(key.R, key.G, key.B); for (int i = 1; i < n; i++) if (Far(Eye(ink[i].R, ink[i].G, ink[i].B), no) < Far(Eye(ink[back].R, ink[back].G, ink[back].B), no)) back = i; } bool paper = !key.IsEmpty || !covered && Math.Min(ink[back].R, Math.Min(ink[back].G, ink[back].B)) > 225; List<int> order = new List<int>(); for (int i = 0; i < n; i++) if (area[i] > 0 && i != back) order.Add(i); order.Sort(delegate(int a, int b) { bool x = a >= bases, y = b >= bases; return x != y ? x.CompareTo(y) : area[b].CompareTo(area[a]); }); /* what is thin goes over what is thick, whatever the size */ if (!paper) order.Insert(0, back); // white is already on the paper
            made = new int[label.Length]; for (int i = 0; i < made.Length; i++) made[i] = paper ? back : -1; core = (int[])made.Clone(); pours = key.IsEmpty && !covered; blind = !key.IsEmpty ? back : covered ? -1 : -2; /* what is under a drawing that was there is not one color */ bool[] want = new bool[label.Length], may;
            int[] turn = new int[n]; for (int i = 0; i < n; i++) turn[i] = order.IndexOf(i); // a color may go over the ones that come later, that will cover it, and never over the ones already done: so each one is finished at once, and is chosen only once in the program
            for (int o = 0; o < order.Count; o++)
            {
                int c = order[o]; may = new bool[label.Length]; if (o == 0 && (key.IsEmpty ? covered || !paper : label.Length - area[back] > 24000)) { int first_ = Coats.Count; bool[] all = new bool[label.Length]; for (int i = 0; i < all.Length; i++) all[i] = key.IsEmpty || label[i] != back; if (!key.IsEmpty) all = Shrink(all, 2); /* away from what must not be touched: nothing would clean it there */ if (key.IsEmpty && !covered) { List<int[]> rows_ = Rows(all, all, Broad); int low_ = High - 1 - Broad / 2; if (rows_.Count > 0 && low_ - rows_[rows_.Count - 1][1] > 2) rows_.Add(new int[] { Broad / 2 - 1, low_, Wide - Broad / 2, low_ }); Lay(Broad, c, rows_); Lay(12, c, Around(all, all, 6)); /* the round ends of the thick lines leave notches along the sides, and one line around closes them all */ } else { Lay(3, c, Around(all, all, 1)); Lay(Broad, c, Rows(all, all, Broad)); } for (int i = 0; i < all.Length; i++) want[i] = all[i] && made[i] != c; if (Left(want) > 0) Lay(12, c, Rows(want, all, 12)); pours = true; if (key.IsEmpty && !covered) { ground = new bool[label.Length]; for (int i = 0; i < ground.Length; i++) ground[i] = label[i] == c || label[i] >= bases && from_[label[i] - bases] == c; for (int i = first_; i < Coats.Count; i++) Coats[i].Under = true; } } /* a large change, or a drawing over another one, begins with one color under all of it: over it the bucket works again */ for (int i = 0; i < label.Length; i++) { want[i] = label[i] == c && made[i] != c; may[i] = turn[label[i]] >= o; } if (c >= bases) { Thin(c, turn, o); continue; } if (covered && key.IsEmpty && o == 1) pours = true; /* from here on all that is there is mine */ if (pours && c < bases) may = Zone(want, may); int much = Left(want); if (much >= 150 && !(pours && Bucket(c, want, may))) { if (much > 9000) Lay(Broad, c, Rows(want, may, Broad)); for (int i = 0; i < label.Length; i++) want[i] = label[i] == c && made[i] != c; if (Left(want) >= 150) Lay(12, c, Rows(want, may, 12)); } int off = 0; for (int i = 0; i < label.Length; i++) { want[i] = label[i] == c && made[i] != c; if (want[i]) off++; } if (off < 12) { if (thin > 0) { Last(want, c); } continue; } /* few are left, and they may be seen */
                List<int[]> l = new List<int[]>(); foreach (List<Point> e in Edges(Shrink(may, 1))) if (e.Count >= 6) foreach (KeyValuePair<List<Point>, bool> k_ in Needed(e, want)) l.Add(Fewer(Smooth(k_.Key, k_.Value))); Lay(3, c, l);
                for (int i = 0; i < label.Length; i++) want[i] = label[i] == c && made[i] != c; if (Left(want) > 40) Lay(5, c, Rows(want, may, 5));
                if (thin == 0) continue; Rest(want, c); l = new List<int[]>(); foreach (List<Point> e in Follow(Bone(want), 4)) l.Add(Fewer(Smooth(e, false))); Lay(2, c, l); Last(want, c);
            }
            if (thin > 0) Fine(raw, flat ? Math.Max(14, thin) : thin, key.IsEmpty ? -1 : back, flat);
        }
        int bases; int[] thick, from_; /* the colors from bases on are the thin parts of another one, from_, with this thickness */
        /// The joints between the bricks and the wall in the shade have the same color, and are not the same thing: the thin part of a color is painted after everything that is thick, as lines over a surface that is already done, and not as a hundred pieces around them.
        void Split(int none)
        {
            bases = ink.Length; List<Color> inks = new List<Color>(ink); List<int> wide = new List<int>(), own = new List<int>(); bool[] m = new bool[label.Length], been = new bool[label.Length]; int[] todo = new int[label.Length]; bool[] lines = new bool[label.Length]; for (int c = 0; c < bases; c++) { for (int i = 0; i < m.Length; i++) m[i] = label[i] == c; bool[] body = Swell(Shrink(m, 2), 2); for (int i = 0; i < m.Length; i++) if (m[i] && !body[i]) lines[i] = true; } /* bricks with a line between them are one wall */ for (int c = 0; c < bases && inks.Count < 250; c++)
            {
                int all = 0; for (int i = 0; i < m.Length; i++) { m[i] = label[i] == c; been[i] = false; if (m[i]) all++; } if (all < 60 || c == none) continue; bool[] with = new bool[m.Length]; for (int i = 0; i < m.Length; i++) with[i] = m[i] || lines[i]; bool[] fat = Swell(Shrink(with, 3), 4), slim = new bool[m.Length]; Knots(m, fat); int many = 0; for (int s = 0; s < m.Length; s++)
                {
                    if (!m[s] || fat[s] || been[s]) continue; int n = 0, l = Wide, r = 0, t = High, b = 0; todo[n++] = s; been[s] = true; for (int j = 0; j < n; j++) { int x = todo[j] % Wide, y = todo[j] / Wide; l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); for (int k = 0; k < 8; k++) { int u = x + Dx[k], v = y + Dy[k]; if (!In(m, u, v) || fat[v * Wide + u] || been[v * Wide + u]) continue; been[v * Wide + u] = true; todo[n++] = v * Wide + u; } } if (n < 14 || Math.Max(r - l, b - t) < 7) continue; many += n; for (int j = 0; j < n; j++) slim[todo[j]] = true;
                }
                if (many < 60) continue; int bone = Math.Max(1, Left(Bone(slim))); int next = inks.Count; inks.Add(ink[c]); own.Add(c); wide.Add(Math.Max(2, Math.Min(6, (int)Math.Round(many / (double)bone + .3)))); for (int i = 0; i < m.Length; i++) if (slim[i]) label[i] = (byte)next;
            }
            ink = inks.ToArray(); thick = wide.ToArray(); from_ = own.ToArray();
        }
        /// Where two lines cross, or one gets a little thicker, it is still a line: a lump with no real body, that touches what is thin, goes with it, and nobody draws a way around each one.
        void Knots(bool[] m, bool[] fat)
        {
            bool[] body = Shrink(m, 4), been = new bool[m.Length]; List<int> all = new List<int>(); for (int s = 0; s < m.Length; s++)
            {
                if (!m[s] || !fat[s] || been[s]) continue; all.Clear(); all.Add(s); been[s] = true; bool solid = false, thin = false; for (int j = 0; j < all.Count; j++) { int x = all[j] % Wide, y = all[j] / Wide; solid |= body[all[j]]; for (int k = 0; k < 8; k++) { int u = x + Dx[k], v = y + Dy[k]; if (!In(m, u, v)) continue; int i = v * Wide + u; if (!fat[i]) thin = true; else if (!been[i]) { been[i] = true; all.Add(i); } } }
                if (!solid && thin && all.Count < 200) foreach (int i in all) fat[i] = false;
            }
        }
        /// Places at this distance or nearer, in a square.
        bool[] Swell(bool[] m, int r) { bool[] a = Array.ConvertAll<bool, bool>(m, delegate(bool b) { return !b; }); a = Shrink(a, r); for (int i = 0; i < a.Length; i++) a[i] = !a[i]; return a; }
        /// What is thin is done in two ways, along its middle and along its borders, and the one with fewer lines stays: the joints of a wall ask for the first, a drawing to color and a tuft of grass for the second.
        void Thin(int c, int[] turn, int o)
        {
            bool[] own = new bool[label.Length], want = new bool[label.Length]; for (int i = 0; i < own.Length; i++) own[i] = label[i] == c; int[] was = (int[])made.Clone(), sure = (int[])core.Clone(), made_ = null, core_ = null; int from = Coats.Count, least = int.MaxValue; List<Coat> best = null; for (int way = 0; way < 2; way++)
            {
                made = (int[])was.Clone(); core = (int[])sure.Clone(); for (int i = 0; i < want.Length; i++) want[i] = own[i] && made[i] != c; if (way == 0) Along(c, want, thick[c - bases], turn, o); else Lay(3, c, Around(own, want, 1)); Rest(want, c); List<int[]> more = new List<int[]>(); foreach (List<Point> e in Follow(Bone(want), 5)) more.Add(Fewer(Smooth(e, false))); Lay(2, c, more); Last(want, c);
                int n = 0; for (int i = from; i < Coats.Count; i++) n += Coats[i].Lines.Count; if (n < least) { least = n; best = Coats.GetRange(from, Coats.Count - from); made_ = made; core_ = core; } Coats.RemoveRange(from, Coats.Count - from);
            }
            made = made_; core = core_; Coats.AddRange(best);
        }
        /// Along the middle of what is thin, one line for each.
        void Along(int c, bool[] want, int most, int[] turn, int o)
        {
            List<int[]>[] by = new List<int[]>[8]; int[] mark = new int[label.Length]; int n = 0; foreach (List<Point> e in Follow(Bone(want), 3))
            {
                int[] l = Fewer(Smooth(e, false)); int w = Math.Min(6, most + 1), x0 = Wide, x1 = 0, y0 = High, y1 = 0; for (int i = 0; i + 1 < l.Length; i += 2) { x0 = Math.Min(x0, l[i]); x1 = Math.Max(x1, l[i]); y0 = Math.Min(y0, l[i + 1]); y1 = Math.Max(y1, l[i + 1]); } x0 = Math.Max(0, x0 - 5); y0 = Math.Max(0, y0 - 5); x1 = Math.Min(Wide - 1, x1 + 5); y1 = Math.Min(High - 1, y1 + 5);
                for (; w > 2; w--) { n++; Stamp(mark, l, w, n); int all = 0, off = 0; for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int i = y * Wide + x; if (mark[i] != n) continue; all++; if (turn[label[i]] < o) off++; } if (off <= all * .19) break; } /* the thickest that stays on the line: the hole of a letter is not filled */ if (by[w] == null) by[w] = new List<int[]>(); by[w].Add(l);
            }
            for (int w = 7; w > 1; w--) if (by[w] != null) Lay(w, c, by[w]);
        }
        /// Where a color is laid when there is a bucket: its own place, the thin lines that go over it, and two dots into the neighbors that come later and cover them. Nobody paints the middle of another one, so that it is still one single color when its turn comes.
        bool[] Zone(bool[] want, bool[] may) { bool[] near = Swell(want, 2), far = Swell(want, 4), o = new bool[want.Length]; for (int i = 0; i < o.Length; i++) o[i] = may[i] && (near[i] || far[i] && label[i] >= bases); return o; }
        /// What is still missing of a color, without the single row of dots beside what already has it: nobody sees that one, and it would take a hundred lines.
        bool Strange(int i) { if (made[i] < 0) return true; int x = i % Wide, y = i / Wide; for (int dy = -2; dy < 3; dy++) for (int dx = -2; dx < 3; dx++) { int u = x + dx, v = y + dy; if (u >= 0 && v >= 0 && u < Wide && v < High && label[v * Wide + u] == made[i]) return false; } return true; }
        void Rest(bool[] want, int c)
        {
            for (int i = 0; i < want.Length; i++)
            {
                want[i] = false; if (label[i] != c || made[i] == c) continue; int x = i % Wide, y = i / Wide; bool rim = x > 0 && made[i - 1] == c || x < Wide - 1 && made[i + 1] == c || y > 0 && made[i - Wide] == c || y < High - 1 && made[i + Wide] == c, next = rim && !Strange(i); want[i] = !next; /* only what has the color of the neighbor passes for its border: bare paper, or what was laid under everything, is seen */
            }
        }
        /// The small leftovers, and again what one touch did not reach of them, while it is something that is seen.
        void Last(bool[] want, int c) { for (int turn = 0; turn < 3; turn++) { Rest(want, c); if (turn > 0) for (int i = 0; i < want.Length; i++) want[i] = want[i] && Strange(i); List<int[]> l = Dabs(want); if (l.Count == 0) return; Lay(2, c, l); } }
        /// The middle of a nostril, that the brush went around and did not reach: one touch.
        List<int[]> Dabs(bool[] want)
        {
            Predicate<int> seen = delegate(int j) { return made[j] < 0 || blind != -2 && Strange(j); }; /* over another drawing even one dot of the old color is seen */ bool[] been = new bool[want.Length]; List<int[]> o = new List<int[]>(); for (int i = 0; i < want.Length; i++) { if (!want[i] || been[i]) continue; been[i] = true; List<int> all = new List<int> { i }; for (int j = 0; j < all.Count; j++) for (int k = 0; k < 8; k++) { int x = all[j] % Wide + Dx[k], y = all[j] / Wide + Dy[k]; if (!In(want, x, y) || been[y * Wide + x]) continue; been[y * Wide + x] = true; all.Add(y * Wide + x); } if (all.Count < 4 && !all.Exists(seen)) continue; int l = Wide, r = 0, t = High, b = 0; foreach (int j in all) { l = Math.Min(l, j % Wide); r = Math.Max(r, j % Wide); t = Math.Min(t, j / Wide); b = Math.Max(b, j / Wide); } if (Math.Min(r - l, b - t) < 1 && all.Count < 6 && !all.Exists(seen) || r - l > 8 || b - t > 8) continue; int cx = (l + r + 1) / 2, cy = (t + b + 1) / 2; if (r - l > 4) o.Add(new int[] { l + 1, cy, r, cy }); else if (b - t > 4) o.Add(new int[] { cx, t + 1, cx, b }); else o.Add(new int[] { cx, cy, cx, cy }); } return o;
        }
        /// Of the way around an area, only what is next to where this color is missing. true: all of it, back to where it began.
        List<KeyValuePair<List<Point>, bool>> Needed(List<Point> way, bool[] want)
        {
            int n = way.Count, first = -1; bool[] near = new bool[n]; for (int i = 0; i < n; i++) { Point p = way[i]; for (int dy = -2; dy < 3 && !near[i]; dy++) for (int dx = -2; dx < 3 && !near[i]; dx++) near[i] = In(want, p.X + dx, p.Y + dy); } bool[] on = new bool[n]; for (int i = 0; i < n; i++) if (near[i]) for (int j = -3; j < 4; j++) on[((i + j) % n + n) % n] = true; List<KeyValuePair<List<Point>, bool>> o = new List<KeyValuePair<List<Point>, bool>>(); for (int i = 0; i < n && first < 0; i++) if (!on[i]) first = i; if (first < 0) { o.Add(new KeyValuePair<List<Point>, bool>(way, true)); return o; }
            List<Point> run = null; for (int k = 0; k <= n; k++) { int i = (first + k) % n; if (on[i] && k < n) { if (run == null) run = new List<Point>(); run.Add(way[i]); } else if (run != null) { o.Add(new KeyValuePair<List<Point>, bool>(run, false)); run = null; } } return o;
        }
        static int Left(bool[] m) { int n = 0; foreach (bool b in m) if (b) n++; return n; }
        void Lay(int w, int c, List<int[]> lines) { if (lines.Count == 0) return; foreach (int[] l in lines) { Stamp(made, l, w, c); Stamp(core, l, Math.Max(2, w - 1), c); } Coats.Add(new Coat { Width = w, Ink = ink[c], Lines = lines }); }
        internal const int Broad = 32;
        List<int[]> Inside(List<int[]> l, int by) { foreach (int[] p in l) for (int i = 0; i + 1 < p.Length; i += 2) { p[i] = Math.Max(by, Math.Min(Wide - 1 - by, p[i])); p[i + 1] = Math.Max(by, Math.Min(High - 1 - by, p[i + 1])); } return l; }
        List<int[]> Around(bool[] may, bool[] want, int deep) { List<int[]> l = new List<int[]>(); foreach (List<Point> e in Edges(Shrink(may, deep))) if (e.Count >= 6) foreach (KeyValuePair<List<Point>, bool> k in Needed(e, want)) l.Add(Fewer(Smooth(k.Key, k.Value))); return Inside(l, deep); }
        /// The line around, the bucket in the middle, and one more line on the inner side, where the soft edge of the first one met the old color. The bucket is only for a place that is proved to be closed: everything it could reach, with every line at its thinnest, is a place where this color may be. false: with so little to fill, or nothing closed, the brush is better.
        bool Bucket(int c, bool[] want, bool[] may)
        {
                        int[] was = (int[])made.Clone(), sure = (int[])core.Clone(); int from = Coats.Count; Lay(3, c, Around(may, may, 1)); /* all the way around, and not only where this color is missing: a line with a gap closes nothing */ bool[] left = new bool[label.Length], seen = new bool[label.Length], soft = new bool[label.Length], mine = new bool[label.Length]; for (int i = 0; i < left.Length; i++) left[i] = label[i] == c && made[i] != c; List<Pour> all = new List<Pour>(); int[] todo = new int[label.Length];
            for (int s = 0; s < left.Length; s++)
            {
                if (!left[s] || seen[s] || core[s] == blind) continue; int v = core[s], n = 0, need = 0; bool shut = true; todo[n++] = s; seen[s] = true; for (int j = 0; j < n; j++) { int i = todo[j], x = i % Wide, y = i / Wide; if (!may[i] || x == 0 || y == 0 || x == Wide - 1 || y == High - 1) shut = false; if (left[i]) need++; if (x > 0 && !seen[i - 1] && core[i - 1] == v) { seen[i - 1] = true; todo[n++] = i - 1; } if (x < Wide - 1 && !seen[i + 1] && core[i + 1] == v) { seen[i + 1] = true; todo[n++] = i + 1; } if (y > 0 && !seen[i - Wide] && core[i - Wide] == v) { seen[i - Wide] = true; todo[n++] = i - Wide; } if (y < High - 1 && !seen[i + Wide] && core[i + Wide] == v) { seen[i + Wide] = true; todo[n++] = i + Wide; } }
                if (!shut || need < 90) continue; bool[] at = new bool[label.Length]; for (int j = 0; j < n; j++) at[todo[j]] = made[todo[j]] == v; int spot = -1; foreach (int r in new int[] { 14, 7, 4, 2 }) { bool[] deep = Shrink(at, r); double best = double.MaxValue, mx = 0, my = 0; int many = 0; for (int i = 0; i < deep.Length; i++) if (deep[i]) { mx += i % Wide; my += i / Wide; many++; } for (int i = 0; i < deep.Length && many > 0; i++) if (deep[i]) { double dx = i % Wide - mx / many, dy = i / Wide - my / many, d = dx * dx + dy * dy; if (d < best) { best = d; spot = i; } } if (spot >= 0) break; } if (spot < 0) continue;
                Pour p = new Pour { X = spot % Wide, Y = spot / Wide, Reach = new System.Collections.BitArray(label.Length) }; for (int j = 0; j < n; j++) { int i = todo[j]; p.Reach[i] = true; if (made[i] == v) mine[i] = true; else soft[i] = true; } all.Add(p);
            }
            if (all.Count > 0)
            {
                int[] now = (int[])made.Clone(), nows = (int[])core.Clone(); int before = Coats.Count; for (int i = 0; i < left.Length; i++) left[i] = left[i] && mine[i]; int much = Left(left); if (much > 9000) Lay(Broad, c, Rows(left, may, Broad)); for (int i = 0; i < left.Length; i++) left[i] = left[i] && made[i] != c; if (Left(left) >= 150) Lay(12, c, Rows(left, may, 12)); for (int i = 0; i < left.Length; i++) left[i] = left[i] && made[i] != c; if (Left(left) > 40) Lay(5, c, Rows(left, may, 5)); List<Coat> brush = Coats.GetRange(before, Coats.Count - before); Coats.RemoveRange(before, Coats.Count - before); int lines = 0; foreach (Coat b in brush) lines += b.Lines.Count; made = now; core = nows; List<int[]> ring = Around(may, soft, 3);
                if (lines >= all.Count + ring.Count + 8) { for (int i = 0; i < mine.Length; i++) if (mine[i]) made[i] = core[i] = c; Coats.Add(new Coat { Width = 5, Ink = ink[c], Pours = all, Else = brush }); Lay(5, c, ring); return true; }
            }
            made = was; core = sure; Coats.RemoveRange(from, Coats.Count - from); return false;
        }
        /// How far one color is from another, for the eye.
        internal static double Apart(Color a, Color b) { return Far(Eye(a.R, a.G, a.B), Eye(b.R, b.G, b.B)); }
        static double[] Eye(int c) { return Eye(c >> 16 & 255, c >> 8 & 255, c & 255); }
        /// The string of a balloon, the spokes of a wheel: calming the picture erased them, so it is looked at once more, against what is painted. Each line has one color from end to end.
        void Fine(int[] raw, int least, int never, bool flat)
        {
            double[][] eyes = Array.ConvertAll<Color, double[]>(ink, delegate(Color c) { return Eye(c.R, c.G, c.B); }); double[] white = Eye(255, 255, 255); bool[] miss = new bool[raw.Length]; for (int i = 0; i < raw.Length; i++) miss[i] = Far(Eye(raw[i]), made[i] < 0 ? white : eyes[made[i]]) > .006;
            bool[] fat = Shrink(miss, 2); for (int i = 0; i < fat.Length; i++) fat[i] = !fat[i]; fat = Shrink(fat, 3); for (int i = 0; i < miss.Length; i++) miss[i] &= fat[i]; List<int[]>[] by = new List<int[]>[ink.Length];
            foreach (List<Point> way in Follow(Bone(miss), least))
            {
                int[][] v = { new int[way.Count], new int[way.Count], new int[way.Count] }; for (int i = 0; i < way.Count; i++) for (int t = 0; t < 3; t++) { int x = way[i].X, y = way[i].Y, own = raw[y * Wide + x] >> (16 - 8 * t) & 255, sum = 0, n = 0; for (int dy = -1; dy < 2; dy++) for (int dx = -1; dx < 2; dx++) if (x + dx >= 0 && y + dy >= 0 && x + dx < Wide && y + dy < High) { sum += raw[(y + dy) * Wide + x + dx] >> (16 - 8 * t) & 255; n++; } v[t][i] = Math.Max(0, Math.Min(255, (int)(own + .6 * (own - sum / (double)n)))); }
                foreach (int[] t in v) Array.Sort(t); int mid = way.Count / 2, c = 0; double[] is_ = Eye(v[0][mid], v[1][mid], v[2][mid]); for (int j = 1; j < eyes.Length; j++) if (Far(eyes[j], is_) < Far(eyes[c], is_)) c = j; if (flat) { int[] n = new int[eyes.Length]; foreach (Point q in way) { int is__ = label[q.Y * Wide + q.X]; n[is__ < bases ? is__ : from_[is__ - bases]]++; } for (int j = 0; j < n.Length; j++) if (n[j] > n[c]) c = j; if (n[c] * 2 < way.Count) continue; } /* flat colors are known, there is nothing to guess */ if (c == never) continue; int has = 0; foreach (Point q in way) { int on = made[q.Y * Wide + q.X]; if (on == c || on >= bases && from_[on - bases] == c) has++; } if (has > way.Count * .6) continue; if (by[c] == null) by[c] = new List<int[]>(); by[c].Add(Fewer(Smooth(way, false)));
            }
            for (int c = 0; c < by.Length; c++) if (by[c] != null) Lay(2, c, by[c]);
        }
        static readonly int[] Dx = { 1, 1, 0, -1, -1, -1, 0, 1 }, Dy = { 0, 1, 1, 1, 0, -1, -1, -1 };
        bool In(bool[] m, int x, int y) { return x >= 0 && y >= 0 && x < Wide && y < High && m[y * Wide + x]; }
        /// Walks around every area, and around the holes in it too, until it is back where it began.
        List<List<Point>> Edges(bool[] m)
        {
            bool[] been = new bool[m.Length]; List<List<Point>> o = new List<List<Point>>(); for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++)
            {
                if (!m[y * Wide + x] || been[y * Wide + x] || In(m, x - 1, y)) continue; List<Point> way = new List<Point> { new Point(x, y) }; been[y * Wide + x] = true; int px = x, py = y, d = 4, first = -1; for (int n = 0; n < 20000; n++)
                {
                    int e = -1; for (int k = 1; k < 9; k++) if (In(m, px + Dx[(d + k) % 8], py + Dy[(d + k) % 8])) { e = (d + k) % 8; break; } if (e < 0 || px == x && py == y && e == first) break; if (first < 0) first = e; px += Dx[e]; py += Dy[e]; way.Add(new Point(px, py)); d = (e + 4) % 8; if (!In(m, px - 1, py)) been[py * Wide + px] = true;
                }
                o.Add(way);
            }
            return o;
        }
        /// The staircase of the pixels becomes the curve it stands for. round: the end meets the beginning.
        static List<PointF> Smooth(List<Point> way, bool round)
        {
            int n = way.Count; List<PointF> o = new List<PointF>(); for (int i = 0; i < n; i++) { if (n < 7 || !round && (i < 2 || i > n - 3)) { o.Add(way[i]); continue; } double x = 0, y = 0; for (int j = -2; j < 3; j++) { Point p = way[(i + j + n) % n]; int k = 3 - Math.Abs(j); x += p.X * k; y += p.Y * k; } o.Add(new PointF((float)(x / 9), (float)(y / 9))); } if (round && n > 6) o.Add(o[0]); return o;
        }
        /// Only the points that bend the line.
        static int[] Fewer(List<PointF> p)
        {
            bool[] keep = new bool[p.Count]; keep[0] = keep[p.Count - 1] = true; Stack<int[]> todo = new Stack<int[]>(); todo.Push(new int[] { 0, p.Count - 1 }); while (todo.Count > 0)
            {
                int[] t = todo.Pop(); PointF a = p[t[0]], b = p[t[1]]; double vx = b.X - a.X, vy = b.Y - a.Y, n = Math.Sqrt(vx * vx + vy * vy), most = .6; int at = -1; for (int i = t[0] + 1; i < t[1]; i++) { double x = p[i].X - a.X, y = p[i].Y - a.Y, d = n > 1e-6 ? Math.Abs(vx * y - vy * x) / n : Math.Sqrt(x * x + y * y); if (d > most) { most = d; at = i; } } if (at < 0) continue; keep[at] = true; todo.Push(new int[] { t[0], at }); todo.Push(new int[] { at, t[1] });
            }
            List<int> o = new List<int>(); for (int i = 0; i < p.Count; i++) if (keep[i]) { o.Add((int)Math.Round(p[i].X)); o.Add((int)Math.Round(p[i].Y)); } if (o.Count == 2) { o.Add(o[0]); o.Add(o[1]); } return o.ToArray();
        }
        /// Peels the shape from both sides until only the middle of it is left (Zhang and Suen).
        bool[] Bone(bool[] m)
        {
            bool[] o = (bool[])m.Clone(); List<int> on = new List<int>(), off = new List<int>(); for (int i = 0; i < o.Length; i++) if (o[i]) on.Add(i); int[] nx = { 0, 1, 1, 1, 0, -1, -1, -1 }, ny = { -1, -1, 0, 1, 1, 1, 0, -1 }; bool[] q = new bool[8]; for (bool more = true; more; )
            {
                more = false; for (int turn = 0; turn < 2; turn++)
                {
                    off.Clear(); foreach (int i in on) { int x = i % Wide, y = i / Wide, n = 0, steps = 0; for (int k = 0; k < 8; k++) if (q[k] = In(o, x + nx[k], y + ny[k])) n++; if (n < 2 || n > 6) continue; for (int k = 0; k < 8; k++) if (!q[k] && q[(k + 1) % 8]) steps++; if (steps != 1) continue; if (turn == 0 ? q[0] && q[2] && q[4] || q[2] && q[4] && q[6] : q[0] && q[2] && q[6] || q[0] && q[4] && q[6]) continue; off.Add(i); }
                    if (off.Count == 0) continue; more = true; foreach (int i in off) o[i] = false; on.RemoveAll(delegate(int i) { return !o[i]; });
                }
            }
            return o;
        }
        /// The lines of the bones, from end to end. Where they cross, it goes on as straight as it can.
        List<List<Point>> Follow(bool[] m, int least)
        {
            bool[] left = (bool[])m.Clone(); List<int> from = new List<int>(), rest = new List<int>(); for (int i = 0; i < m.Length; i++) if (m[i]) { int n = 0; for (int k = 0; k < 8; k++) if (In(m, i % Wide + Dx[k], i / Wide + Dy[k])) n++; (n == 1 ? from : rest).Add(i); } from.AddRange(rest); List<List<Point>> o = new List<List<Point>>(); foreach (int start in from)
            {
                if (!left[start]) continue; left[start] = false; List<Point> way = new List<Point> { new Point(start % Wide, start / Wide) }; while (true)
                {
                    Point p = way[way.Count - 1], was = way[Math.Max(0, way.Count - 6)]; int best = -1, many = 0; double top = 0; for (int k = 0; k < 8; k++) { if (!In(left, p.X + Dx[k], p.Y + Dy[k])) continue; many++; double ahead = ((p.X - was.X) * Dx[k] + (p.Y - was.Y) * Dy[k]) / Math.Sqrt(Dx[k] * Dx[k] + Dy[k] * Dy[k]); if (best < 0 || ahead > top) { best = k; top = ahead; } }
                    if (best < 0) break; if (many == 2) foreach (int k in new int[] { (best + 1) % 8, (best + 7) % 8 }) if (In(left, p.X + Dx[k], p.Y + Dy[k])) left[(p.Y + Dy[k]) * Wide + p.X + Dx[k]] = false; Point to = new Point(p.X + Dx[best], p.Y + Dy[best]); way.Add(to); left[to.Y * Wide + to.X] = false;
                }
                if (way.Count >= least) o.Add(way);
            }
            return o;
        }
        /// Each pixel becomes the middle one of its neighbors: noise goes away and the edges stay.
        int[] Calm(int[] p)
        {
            int[] o = new int[p.Length]; byte[] v = new byte[25]; for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) { int all = 0; for (int shift = 0; shift < 24; shift += 8) { int n = 0; for (int j = -2; j < 3; j++) { int row = Math.Max(0, Math.Min(High - 1, y + j)) * Wide; for (int i = -2; i < 3; i++) v[n++] = (byte)(p[row + Math.Max(0, Math.Min(Wide - 1, x + i))] >> shift); } Array.Sort(v); all |= v[12] << shift; } o[y * Wide + x] = all; } return o;
        }
        /// A color the way the eye tells it from another (OKLab), with the tint weighing more than the light.
        static double[] Eye(int r, int g, int b)
        {
            double x = Line(r), y = Line(g), z = Line(b), l = Math.Pow(.4122 * x + .5363 * y + .0515 * z, 1 / 3.0), m = Math.Pow(.2119 * x + .6807 * y + .1074 * z, 1 / 3.0), s = Math.Pow(.0883 * x + .2817 * y + .6300 * z, 1 / 3.0); return new double[] { .2105 * l + .7936 * m - .0041 * s, 1.6 * (1.9780 * l - 2.4286 * m + .4506 * s), 1.6 * (.0259 * l + .7828 * m - .8087 * s) };
        }
        static double Line(int v) { double x = v / 255.0; return x > .04045 ? Math.Pow((x + .055) / 1.055, 2.4) : x / 12.92; } static double Far(double[] a, double[] b) { double x = a[0] - b[0], y = a[1] - b[1], z = a[2] - b[2]; return x * x + y * y + z * z; }
        /// The colors most different from each other that take up some room, and not the most common ones: a thin branch stays brown.
        /// The colors of something drawn here are known, and each one stays exactly what it is: a post is not painted with the color of a roof because the two are alike, and does not change when the roof does. Only when there are more than fit does one that has little of it go with the nearest.
        void Own(int[] p, int most)
        {
            Dictionary<int, int> many = new Dictionary<int, int>(); foreach (int c in p) { int n; many.TryGetValue(c & 0xFFFFFF, out n); many[c & 0xFFFFFF] = n + 1; } List<int> all = new List<int>(many.Keys); all.Sort(delegate(int a, int b) { return many[a] != many[b] ? many[b].CompareTo(many[a]) : a.CompareTo(b); }); double[][] q = all.ConvertAll<double[]>(delegate(int c) { return Eye(c); }).ToArray(); double few = p.Length * .0002; List<int> mid = new List<int> { 0 }; double[] gap = new double[q.Length]; for (int i = 0; i < q.Length; i++) gap[i] = Far(q[i], q[0]); while (mid.Count < most) { int at = -1; double best = 0; for (int i = 0; i < q.Length; i++) { int n = many[all[i]]; if (n <= few) break; double s = gap[i] * Math.Sqrt(n); if (gap[i] > .0007 && s > best) { best = s; at = i; } } if (at < 0) break; mid.Add(at); for (int i = 0; i < q.Length; i++) gap[i] = Math.Min(gap[i], Far(q[i], q[at])); }
            Dictionary<int, byte> to = new Dictionary<int, byte>(); for (int i = 0; i < q.Length; i++) { int near = 0; for (int j = 1; j < mid.Count; j++) if (Far(q[i], q[mid[j]]) < Far(q[i], q[mid[near]])) near = j; to[all[i]] = (byte)near; } ink = mid.ConvertAll<Color>(delegate(int i) { return Color.FromArgb(255, Color.FromArgb(all[i])); }).ToArray(); label = new byte[p.Length]; for (int i = 0; i < p.Length; i++) label[i] = to[p[i] & 0xFFFFFF];
        }
        void Colors(int[] p, int most, bool flat)
        {
            if (flat) { int even = 0; for (int i = 1; i < p.Length; i++) if (p[i] == p[i - 1]) even++; if (even > p.Length * .8) { Own(p, most); return; } } /* few colors, and in areas of one color: grain is not a drawing */ int[] many = new int[32768]; foreach (int c in p) many[(c >> 19 & 31) << 10 | (c >> 11 & 31) << 5 | c >> 3 & 31]++; List<int> bins = new List<int>(); for (int i = 0; i < many.Length; i++) if (many[i] > 0) bins.Add(i); double[][] q = new double[bins.Count][]; int top = 0; for (int i = 0; i < q.Length; i++) { int b = bins[i]; q[i] = Eye((b >> 10) * 8 + 4, (b >> 5 & 31) * 8 + 4, (b & 31) * 8 + 4); if (many[b] > many[bins[top]]) top = i; }
            List<double[]> mid = new List<double[]> { (double[])q[top].Clone() }; double[] gap = new double[q.Length]; for (int i = 0; i < q.Length; i++) gap[i] = Far(q[i], mid[0]); double few = p.Length * .0002; while (mid.Count < most) { int at = -1; double best = 0; for (int i = 0; i < q.Length; i++) { int n = many[bins[i]]; if (n <= few) continue; double s = gap[i] * Math.Sqrt(n); if (s > best) { best = s; at = i; } } if (at < 0 || gap[at] < .0012) break; mid.Add((double[])q[at].Clone()); for (int i = 0; i < q.Length; i++) gap[i] = Math.Min(gap[i], Far(q[i], q[at])); }
            int[] to = new int[q.Length]; for (int round = 0; round < 13; round++) { double[][] sum = new double[mid.Count][]; for (int j = 0; j < sum.Length; j++) sum[j] = new double[4]; for (int i = 0; i < q.Length; i++) { int near = 0; double d = double.MaxValue; for (int j = 0; j < mid.Count; j++) { double f = Far(q[i], mid[j]); if (f < d) { d = f; near = j; } } to[i] = near; double n = many[bins[i]]; for (int t = 0; t < 3; t++) sum[near][t] += q[i][t] * n; sum[near][3] += n; } if (round == 12) break; for (int j = 0; j < sum.Length; j++) if (sum[j][3] > 0) mid[j] = new double[] { sum[j][0] / sum[j][3], sum[j][1] / sum[j][3], sum[j][2] / sum[j][3] }; }
            byte[] map = new byte[32768]; for (int i = 0; i < to.Length; i++) map[bins[i]] = (byte)to[i]; byte[] raw = new byte[p.Length]; long[,] tone = new long[mid.Count, 4]; for (int i = 0; i < p.Length; i++) { int c = p[i], j = raw[i] = map[(c >> 19 & 31) << 10 | (c >> 11 & 31) << 5 | c >> 3 & 31]; tone[j, 0] += c >> 16 & 255; tone[j, 1] += c >> 8 & 255; tone[j, 2] += c & 255; tone[j, 3]++; }
            ink = new Color[mid.Count]; for (int j = 0; j < ink.Length; j++) { long n = Math.Max(1, tone[j, 3]); ink[j] = Color.FromArgb((int)((tone[j, 0] + n / 2) / n), (int)((tone[j, 1] + n / 2) / n), (int)((tone[j, 2] + n / 2) / n)); }
            label = new byte[p.Length]; int[] vote = new int[ink.Length]; for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) { Array.Clear(vote, 0, vote.Length); int win = raw[y * Wide + x]; for (int j = -2; j < 3; j++) for (int i = -2; i < 3; i++) { int u = x + i, v = y + j; if (u < 0 || v < 0 || u >= Wide || v >= High) continue; vote[raw[v * Wide + u]]++; } for (int j = 0; j < vote.Length; j++) if (vote[j] > vote[win]) win = j; label[y * Wide + x] = (byte)win; }
        }
        /// Lines side by side, there and back like a hand does. They begin and end where the color is missing, and only go through where it may be.
        List<int[]> Rows(bool[] want, bool[] may, int w)
        {
            int r = w / 2, step = w < 5 ? Math.Max(1, w - 1) : w - 2, n = 0; bool[] ok = Shrink(may, r); List<int[]> o = new List<int[]>(); for (int y = r; y < High - r; y += step, n++)
            {
                for (int x = 0; x < Wide; x++)
                {
                    if (!ok[y * Wide + x]) continue; int a = x; while (x < Wide && ok[y * Wide + x]) x++; int b = x - 1, first = -1, last = -1, few = 0; for (int u = Math.Max(0, a - r); u <= Math.Min(Wide - 1, b + r); u++) { bool miss = false; for (int v = Math.Max(0, y - step / 2); v <= Math.Min(High - 1, y + step / 2) && !miss; v++) miss = want[v * Wide + u]; if (!miss) continue; few++; if (first < 0) first = u; last = u; }
                    if (few < Math.Max(2, w / 3)) continue; int from = Math.Min(b, Math.Max(a, first)), to = Math.Max(from, Math.Min(b, last)); if (Wide > 4 * r) { from = Math.Max(r - 1, Math.Min(Wide - r, from)); to = Math.Max(from, Math.Min(Wide - r, to)); } /* the round tip of the brush stays inside: past the side of the picture it leaves waves */ o.Add(n % 2 == 0 ? new int[] { from, y, to, y } : new int[] { to, y, from, y });
                }
            }
            return o;
        }
        /// Only the places where the whole brush fits.
        bool[] Shrink(bool[] m, int r)
        {
            if (r == 0) return (bool[])m.Clone(); bool[] a = new bool[m.Length], b = new bool[m.Length]; for (int y = 0; y < High; y++) { int run = 0; for (int x = 0; x < Wide + r; x++) { run = x >= Wide || m[y * Wide + x] ? run + 1 : 0; if (x >= r) a[y * Wide + x - r] = run > Math.Min(2 * r, x); } } for (int x = 0; x < Wide; x++) { int run = 0; for (int y = 0; y < High + r; y++) { run = y >= High || a[y * Wide + x] ? run + 1 : 0; if (y >= r) b[(y - r) * Wide + x] = run > Math.Min(2 * r, y); } } return b;
        }
        void Stamp(int[] on, int[] l, int w, int c)
        {
            double r = w / 2.0; int top = w == 2 ? 0 : (int)r; for (int at = 0; at + 3 < l.Length; at += 2) { int n = Math.Max(Math.Abs(l[at + 2] - l[at]), Math.Abs(l[at + 3] - l[at + 1])); for (int i = 0; i <= n; i++) { int cx = n == 0 ? l[at] : (int)Math.Round(l[at] + (l[at + 2] - l[at]) * (double)i / n), cy = n == 0 ? l[at + 1] : (int)Math.Round(l[at + 1] + (l[at + 3] - l[at + 1]) * (double)i / n); for (int dy = -(int)r; dy <= top; dy++) { int y = cy + dy, half = w == 2 ? 1 : (int)Math.Sqrt(Math.Max(0, r * r - dy * dy)); if (y < 0 || y >= High) continue; for (int x = Math.Max(0, cx - half); x <= Math.Min(Wide - 1, cx + (w == 2 ? 0 : half)); x++) on[y * Wide + x] = c; } } }
        }
        int[] On(int paper) { int[] on = new int[Wide * High]; for (int i = 0; i < on.Length; i++) on[i] = paper; foreach (Coat c in Coats) { int own = c.Ink.ToArgb(); foreach (int[] l in c.Lines) Stamp(on, l, c.Width, own); if (c.Pours != null) foreach (Pour p in c.Pours) { int v = on[p.Y * Wide + p.X]; for (int i = 0; i < on.Length; i++) if (p.Reach[i] && on[i] == v) on[i] = own; } } return on; }
        static int[] Dots(Bitmap b) { int[] p = new int[b.Width * b.Height]; BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * b.Width, b.Width); } finally { b.UnlockBits(d); } return p; }
        static int Off(int a, int b) { return Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255)); }
        bool Near(Pour p, int x, int y) { for (int j = -2; j < 3; j++) for (int i = -2; i < 3; i++) { int u = x + i, v = y + j; if (u >= 0 && v >= 0 && u < Wide && v < High && p.Reach[v * Wide + u]) return true; } return false; }
        /// Is this place really closed on the screen? The bucket is poured first in a photo of it, the way the program would do it and also as if it went through colors that are almost the same; if it gets anywhere it should not, it is not poured. shot: the screen; left and top: where the plan begins in it; k: how many dots of the screen one of the plan takes.
        internal bool Closed(Pour p, Bitmap shot, double k, int left, int top)
        {
            int w = shot.Width, h = shot.Height, s = (top + (int)(p.Y * k)) * w + left + (int)(p.X * k); int[] c = Dots(shot); if (s < 0 || s >= c.Length) return false; foreach (int most in new int[] { 0, 36 }) { bool[] been = new bool[c.Length]; int[] todo = new int[c.Length]; int n = 0; todo[n++] = s; been[s] = true; for (int j = 0; j < n; j++) { int i = todo[j], x = i % w, y = i / w; if (x == 0 || y == 0 || x == w - 1 || y == h - 1 || !Near(p, (int)Math.Floor((x - left) / k), (int)Math.Floor((y - top) / k))) return false; if (!been[i - 1] && Off(c[i - 1], c[s]) <= most) { been[i - 1] = true; todo[n++] = i - 1; } if (!been[i + 1] && Off(c[i + 1], c[s]) <= most) { been[i + 1] = true; todo[n++] = i + 1; } if (!been[i - w] && Off(c[i - w], c[s]) <= most) { been[i - w] = true; todo[n++] = i - w; } if (!been[i + w] && Off(c[i + w], c[s]) <= most) { been[i + w] = true; todo[n++] = i + w; } } if (n < 24) return false; } return true;
        }
        /// After it: 0 it filled what it should and nothing else, 1 it did not fill, 2 it went out of its place.
        internal int Poured(Coat c, Bitmap was, Bitmap now, double k, int left, int top)
        {
            int[] a = Dots(was), b = Dots(now); int w = was.Width, all = 0, yes = 0, bad = 0, ink = c.Ink.ToArgb(); for (int i = 0; i < a.Length; i++) { int x = (int)Math.Floor((i % w - left) / k), y = (int)Math.Floor((i / w - top) / k); bool inside = x >= 0 && y >= 0 && x < Wide && y < High && c.Pours.Exists(delegate(Pour p) { return p.Reach[y * Wide + x]; }); if (inside) { all++; if (Off(b[i], ink) < 40) yes++; } else if (Off(a[i], b[i]) > 40 && !c.Pours.Exists(delegate(Pour p) { return Near(p, x, y); })) bad++; } return bad > 40 ? 2 : yes < all * .9 ? 1 : 0;
        }
        /// How it should look when the last line is done.
        internal Bitmap Show() { return Show(-1); }
        internal Bitmap Show(int paper)
        {
            int[] on = On(paper); Bitmap b = new Bitmap(Wide, High, PixelFormat.Format32bppArgb); BitmapData d = b.LockBits(new Rectangle(0, 0, Wide, High), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < High; y++) Marshal.Copy(on, y * Wide, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), Wide); } finally { b.UnlockBits(d); } return b;
        }
        /// The white of the paper does not count, or an almost empty sheet would look right. The part of the picture that ended up with its own color on the screen, from 0 to 1. shot: the place where it was painted, already photographed.
        internal double Alike(Bitmap shot) { int yes = 0, all = 0; using (Bitmap b = Show()) for (int y = 4; y < High; y += 9) for (int x = 4; x < Wide; x += 9) { Color p = b.GetPixel(x, y), q; if (p.A == 0 || p.R + p.G + p.B > 735) continue; q = shot.GetPixel(Math.Min(shot.Width - 1, x * shot.Width / Wide), Math.Min(shot.Height - 1, y * shot.Height / High)); all++; if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) < 48) yes++; } return all == 0 ? 0 : yes / (double)all; }
        /// What came out wrong on the screen, seen from near: only the lines that pass there, and the ones that were over them, in the same order. Empty when it is right, null when so much is wrong that another coat is not the answer. The edges are not looked at: there the program mixes the colors by itself.
        internal List<Coat> Again(Bitmap shot)
        {
            const int Cell = 6; int w = Wide / Cell, h = High / Cell, bad = 0, all = 0; bool[] off = new bool[w * h]; int[] on = On(-1);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int px = x * Cell + 3, py = y * Cell + 3, own = on[py * Wide + px]; if (own == -1) continue; bool plain = true; for (int dy = -3; dy < 4 && plain; dy++) for (int dx = -3; dx < 4 && plain; dx++) plain = px + dx < Wide && py + dy < High && on[(py + dy) * Wide + px + dx] == own; if (!plain) continue; all++; Color p = Color.FromArgb(own), q = shot.GetPixel(Math.Min(shot.Width - 1, px * shot.Width / Wide), Math.Min(shot.Height - 1, py * shot.Height / High)); if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 48) { off[y * w + x] = true; bad++; } }
            List<Coat> o = new List<Coat>(); if (all == 0 || bad == 0) return o; if (bad > all * .5) return null; bool[] dirty = new bool[Wide * High]; int real = 0; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { if (!off[y * w + x]) continue; bool near = x > 0 && off[y * w + x - 1] || x < w - 1 && off[y * w + x + 1] || y > 0 && off[(y - 1) * w + x] || y < h - 1 && off[(y + 1) * w + x]; if (!near) continue; real++; for (int dy = 0; dy < Cell; dy++) for (int dx = 0; dx < Cell; dx++) dirty[(y * Cell + dy) * Wide + x * Cell + dx] = true; } if (real == 0) return o;
            int[] mine = new int[Wide * High]; int turn = 0, many = 0; foreach (Coat c in Plain()) { Coat n = new Coat { Width = c.Width, Ink = c.Ink }; foreach (int[] l in c.Lines) { turn++; Stamp(mine, l, c.Width, turn); int x0 = Wide, x1 = 0, y0 = High, y1 = 0; for (int i = 0; i + 1 < l.Length; i += 2) { x0 = Math.Min(x0, l[i]); x1 = Math.Max(x1, l[i]); y0 = Math.Min(y0, l[i + 1]); y1 = Math.Max(y1, l[i + 1]); } x0 = Math.Max(0, x0 - c.Width); y0 = Math.Max(0, y0 - c.Width); x1 = Math.Min(Wide - 1, x1 + c.Width); y1 = Math.Min(High - 1, y1 + c.Width); bool hit = false; for (int y = y0; y <= y1 && !hit; y++) for (int x = x0; x <= x1 && !hit; x++) hit = mine[y * Wide + x] == turn && dirty[y * Wide + x]; if (!hit) continue; for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (mine[y * Wide + x] == turn) dirty[y * Wide + x] = true; n.Lines.Add(l); many++; } if (n.Lines.Count > 0) o.Add(n); } return many > Full * .7 ? null : o;
        }
    }
}
