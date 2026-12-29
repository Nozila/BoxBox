using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// One color with one width of brush, and every line that goes with it, each one a single touch of the brush: x, y, x, y and so on, in the pixels of the plan.
    internal sealed class Coat { public int Width; public Color Ink; public List<int[]> Lines = new List<int[]>(); public string Hex { get { return "#" + Ink.R.ToString("X2") + Ink.G.ToString("X2") + Ink.B.ToString("X2"); } } }

    /// Turns a picture into what a hand does with a brush: few colors, the large areas first and with the thick brush, then
    /// around the edge of each one in a single movement, and at last the thin lines. What comes later may cover what came before.
    internal sealed class Easel
    {
        internal const int Side = 640, Most = 2600; public int Wide, High; public List<Coat> Coats = new List<Coat>(); public int Count { get { int n = 0; foreach (Coat c in Coats) n += c.Lines.Count; return n; } }
        /// The plan with as much detail as fits in the number of lines a person has the patience to watch.
        internal static Easel Plan(Bitmap picture) { return Plan(picture, Color.Empty, false); }
        /// key: the color that stands for what must not be touched. covered: the sheet is not white, so white has to be painted too.
        internal static Easel Plan(Bitmap picture, Color key, bool covered) { Easel e = null; int[][] tries = { new int[] { 26, 8 }, new int[] { 18, 14 }, new int[] { 12, 24 }, new int[] { 8, 0 } }; foreach (int[] t in tries) { e = new Easel(); e.Make(picture, t[0], t[1], key, covered); if (e.Count <= Most) break; } return e; }
        byte[] label; Color[] ink; int[] made;
        void Make(Bitmap from, int colors, int thin, Color key, bool covered)
        {
            int long_ = Math.Max(from.Width, from.Height); double k = (key.IsEmpty ? Side : Math.Min(Side, long_)) / (double)long_; Wide = Math.Max(16, (int)Math.Round(from.Width * k)); High = Math.Max(16, (int)Math.Round(from.Height * k)); int[] p = new int[Wide * High];
            using (Bitmap b = new Bitmap(Wide, High, PixelFormat.Format32bppArgb)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(from, new Rectangle(0, 0, Wide, High), new Rectangle(0, 0, from.Width, from.Height), GraphicsUnit.Pixel); } BitmapData d = b.LockBits(new Rectangle(0, 0, Wide, High), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < High; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * Wide, Wide); } finally { b.UnlockBits(d); } }
            int[] raw = p; p = Calm(p); Colors(p, colors); int n = ink.Length; int[] area = new int[n], edge = new int[n]; for (int i = 0; i < label.Length; i++) { area[label[i]]++; int x = i % Wide, y = i / Wide; if (x == 0 || y == 0 || x == Wide - 1 || y == High - 1) edge[label[i]]++; }
            int back = 0; for (int i = 1; i < n; i++) if (edge[i] > edge[back]) back = i; if (!key.IsEmpty) { back = 0; double[] no = Eye(key.R, key.G, key.B); for (int i = 1; i < n; i++) if (Far(Eye(ink[i].R, ink[i].G, ink[i].B), no) < Far(Eye(ink[back].R, ink[back].G, ink[back].B), no)) back = i; } bool paper = !key.IsEmpty || !covered && Math.Min(ink[back].R, Math.Min(ink[back].G, ink[back].B)) > 225; List<int> order = new List<int>(); for (int i = 0; i < n; i++) if (area[i] > 0 && i != back) order.Add(i); order.Sort(delegate(int a, int b) { return area[b].CompareTo(area[a]); }); if (!paper) order.Insert(0, back); // white is already on the paper
            made = new int[label.Length]; for (int i = 0; i < made.Length; i++) made[i] = paper ? back : -1; bool[] want = new bool[label.Length], may = new bool[label.Length];
            for (int o = 0; o < order.Count; o++) { int c = order[o]; for (int i = 0; i < label.Length; i++) { want[i] = label[i] == c && made[i] != c; may[i] = order.IndexOf(label[i]) >= o; } if (Left(want) >= 150) Lay(12, c, Rows(want, may, 12)); }
            foreach (int c in order)
            {
                int off = 0; for (int i = 0; i < label.Length; i++) { may[i] = label[i] == c; if (may[i] != (made[i] == c)) off++; } if (off < 12) continue;
                List<int[]> l = new List<int[]>(); foreach (List<Point> e in Edges(Shrink(may, 1))) if (e.Count >= 6) l.Add(Fewer(Smooth(e, true))); Lay(3, c, l);
                for (int i = 0; i < label.Length; i++) want[i] = may[i] && made[i] != c; if (Left(want) > 40) Lay(5, c, Rows(want, may, 5));
                if (thin == 0) continue; for (int i = 0; i < label.Length; i++) want[i] = may[i] && made[i] != c; l = new List<int[]>(); foreach (List<Point> e in Follow(Bone(want), 4)) l.Add(Fewer(Smooth(e, false))); Lay(2, c, l);
            }
            if (thin > 0) Fine(raw, thin, key.IsEmpty ? -1 : back);
        }
        static int Left(bool[] m) { int n = 0; foreach (bool b in m) if (b) n++; return n; }
        void Lay(int w, int c, List<int[]> lines) { if (lines.Count == 0) return; foreach (int[] l in lines) Stamp(made, l, w, c); Coats.Add(new Coat { Width = w, Ink = ink[c], Lines = lines }); }
        static double[] Eye(int c) { return Eye(c >> 16 & 255, c >> 8 & 255, c & 255); }
        /// The string of a balloon, the spokes of a wheel: calming the picture erased them, so it is looked at once more, against what is painted. Each line has one color from end to end.
        void Fine(int[] raw, int least, int never)
        {
            double[][] eyes = Array.ConvertAll<Color, double[]>(ink, delegate(Color c) { return Eye(c.R, c.G, c.B); }); double[] white = Eye(255, 255, 255); bool[] miss = new bool[raw.Length]; for (int i = 0; i < raw.Length; i++) miss[i] = Far(Eye(raw[i]), made[i] < 0 ? white : eyes[made[i]]) > .006;
            bool[] fat = Shrink(miss, 2); for (int i = 0; i < fat.Length; i++) fat[i] = !fat[i]; fat = Shrink(fat, 3); for (int i = 0; i < miss.Length; i++) miss[i] &= fat[i]; List<int[]>[] by = new List<int[]>[ink.Length];
            foreach (List<Point> way in Follow(Bone(miss), least))
            {
                int[][] v = { new int[way.Count], new int[way.Count], new int[way.Count] }; for (int i = 0; i < way.Count; i++) for (int t = 0; t < 3; t++) { int x = way[i].X, y = way[i].Y, own = raw[y * Wide + x] >> (16 - 8 * t) & 255, sum = 0, n = 0; for (int dy = -1; dy < 2; dy++) for (int dx = -1; dx < 2; dx++) if (x + dx >= 0 && y + dy >= 0 && x + dx < Wide && y + dy < High) { sum += raw[(y + dy) * Wide + x + dx] >> (16 - 8 * t) & 255; n++; } v[t][i] = Math.Max(0, Math.Min(255, (int)(own + .6 * (own - sum / (double)n)))); }
                foreach (int[] t in v) Array.Sort(t); int mid = way.Count / 2, c = 0; double[] is_ = Eye(v[0][mid], v[1][mid], v[2][mid]); for (int j = 1; j < eyes.Length; j++) if (Far(eyes[j], is_) < Far(eyes[c], is_)) c = j; if (c == never) continue; int has = 0; foreach (Point q in way) if (made[q.Y * Wide + q.X] == c) has++; if (has > way.Count * .6) continue; if (by[c] == null) by[c] = new List<int[]>(); by[c].Add(Fewer(Smooth(way, false)));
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
        void Colors(int[] p, int most)
        {
            int[] many = new int[32768]; foreach (int c in p) many[(c >> 19 & 31) << 10 | (c >> 11 & 31) << 5 | c >> 3 & 31]++; List<int> bins = new List<int>(); for (int i = 0; i < many.Length; i++) if (many[i] > 0) bins.Add(i); double[][] q = new double[bins.Count][]; int top = 0; for (int i = 0; i < q.Length; i++) { int b = bins[i]; q[i] = Eye((b >> 10) * 8 + 4, (b >> 5 & 31) * 8 + 4, (b & 31) * 8 + 4); if (many[b] > many[bins[top]]) top = i; }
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
                    if (few < Math.Max(2, w / 3)) continue; int from = Math.Min(b, Math.Max(a, first)), to = Math.Max(from, Math.Min(b, last)); if (Wide > 4 * r) { from = Math.Max(r, Math.Min(Wide - 1 - r, from)); to = Math.Max(from, Math.Min(Wide - 1 - r, to)); } /* the round tip of the brush stays inside: past the side of the picture it leaves waves */ o.Add(n % 2 == 0 ? new int[] { from, y, to, y } : new int[] { to, y, from, y });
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
        /// How it should look when the last line is done.
        internal Bitmap Show() { return Show(-1); }
        internal Bitmap Show(int paper)
        {
            int[] on = new int[Wide * High]; for (int i = 0; i < on.Length; i++) on[i] = paper; foreach (Coat c in Coats) foreach (int[] l in c.Lines) Stamp(on, l, c.Width, c.Ink.ToArgb()); Bitmap b = new Bitmap(Wide, High, PixelFormat.Format32bppArgb); BitmapData d = b.LockBits(new Rectangle(0, 0, Wide, High), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < High; y++) Marshal.Copy(on, y * Wide, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), Wide); } finally { b.UnlockBits(d); } return b;
        }
        /// The white of the paper does not count, or an almost empty sheet would look right. The part of the picture that ended up with its own color on the screen, from 0 to 1. shot: the place where it was painted, already photographed.
        internal double Alike(Bitmap shot) { int yes = 0, all = 0; using (Bitmap b = Show()) for (int y = 4; y < High; y += 9) for (int x = 4; x < Wide; x += 9) { Color p = b.GetPixel(x, y), q; if (p.A == 0 || p.R + p.G + p.B > 735) continue; q = shot.GetPixel(Math.Min(shot.Width - 1, x * shot.Width / Wide), Math.Min(shot.Height - 1, y * shot.Height / High)); all++; if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) < 48) yes++; } return all == 0 ? 0 : yes / (double)all; }
    }
}
