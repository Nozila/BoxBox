using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// One color with one width of brush, and every line that goes with it: x, y, x, y, in the pixels of the plan.
    internal sealed class Coat { public int Width; public Color Ink; public List<int[]> Lines = new List<int[]>(); public string Hex { get { return "#" + Ink.R.ToString("X2") + Ink.G.ToString("X2") + Ink.B.ToString("X2"); } } }

    /// Turns a picture into what a hand does with a brush: few colors, the large areas first and with the thick brush, then
    /// what is left with a thinner one. What comes later may cover what came before, so the first lines can be long.
    internal sealed class Easel
    {
        internal const int Side = 640, Most = 2600; public int Wide, High; public List<Coat> Coats = new List<Coat>(); public int Count { get { int n = 0; foreach (Coat c in Coats) n += c.Lines.Count; return n; } }
        /// The plan with as much detail as fits in the number of lines a person has the patience to watch.
        internal static Easel Plan(Bitmap picture) { Easel e = null; int[][] tries = { new int[] { 14, 12, 5, 2 }, new int[] { 12, 12, 5 }, new int[] { 9, 14, 7 }, new int[] { 7, 16, 9 } }; foreach (int[] t in tries) { e = new Easel(); int[] w = new int[t.Length - 1]; Array.Copy(t, 1, w, 0, w.Length); e.Make(picture, t[0], w); if (e.Count <= Most) break; } return e; }
        byte[] label; Color[] ink;
        void Make(Bitmap from, int colors, int[] brushes)
        {
            double k = Side / (double)Math.Max(from.Width, from.Height); Wide = Math.Max(16, (int)Math.Round(from.Width * k)); High = Math.Max(16, (int)Math.Round(from.Height * k)); int[] p = new int[Wide * High];
            using (Bitmap b = new Bitmap(Wide, High, PixelFormat.Format32bppArgb)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(from, new Rectangle(0, 0, Wide, High), new Rectangle(0, 0, from.Width, from.Height), GraphicsUnit.Pixel); } BitmapData d = b.LockBits(new Rectangle(0, 0, Wide, High), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < High; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * Wide, Wide); } finally { b.UnlockBits(d); } }
            p = Calm(p); Colors(p, colors); int n = ink.Length; int[] area = new int[n], edge = new int[n]; for (int i = 0; i < label.Length; i++) { area[label[i]]++; int x = i % Wide, y = i / Wide; if (x == 0 || y == 0 || x == Wide - 1 || y == High - 1) edge[label[i]]++; }
            int back = 0; for (int i = 1; i < n; i++) if (edge[i] > edge[back]) back = i; bool paper = Math.Min(ink[back].R, Math.Min(ink[back].G, ink[back].B)) > 225; List<int> order = new List<int>(); for (int i = 0; i < n; i++) if (area[i] > 0 && i != back) order.Add(i); order.Sort(delegate(int a, int b) { return area[b].CompareTo(area[a]); }); if (!paper) order.Insert(0, back); // white is already on the paper
            int[] made = new int[label.Length]; for (int i = 0; i < made.Length; i++) made[i] = paper ? back : -1; bool[] want = new bool[label.Length], may = new bool[label.Length];
            for (int turn = 0; turn < brushes.Length; turn++) for (int o = 0; o < order.Count; o++)
            {
                int c = order[o], w = brushes[turn], left = 0; for (int i = 0; i < label.Length; i++) { want[i] = label[i] == c && made[i] != c; if (want[i]) left++; may[i] = label[i] == c || turn == 0 && order.IndexOf(label[i]) > o; } if (left < (w > 2 ? 60 : 25)) continue;
                Coat coat = new Coat { Width = w, Ink = ink[c], Lines = Rows(want, may, w) }; if (coat.Lines.Count == 0) continue; foreach (int[] l in coat.Lines) Stamp(made, l, w, c); Coats.Add(coat);
            }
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
                    if (few < Math.Max(2, w / 3)) continue; int from = Math.Min(b, Math.Max(a, first)), to = Math.Max(from, Math.Min(b, last)); o.Add(n % 2 == 0 ? new int[] { from, y, to, y } : new int[] { to, y, from, y });
                }
            }
            return o;
        }
        /// Only the places where the whole brush fits.
        bool[] Shrink(bool[] m, int r)
        {
            if (r == 0) return (bool[])m.Clone(); bool[] a = new bool[m.Length], b = new bool[m.Length]; for (int y = 0; y < High; y++) { int run = 0; for (int x = 0; x < Wide + r; x++) { run = x >= Wide || m[y * Wide + x] ? run + 1 : 0; if (x >= r) a[y * Wide + x - r] = run > Math.Min(2 * r, x); } } for (int x = 0; x < Wide; x++) { int run = 0; for (int y = 0; y < High + r; y++) { run = y >= High || a[y * Wide + x] ? run + 1 : 0; if (y >= r) b[(y - r) * Wide + x] = run > Math.Min(2 * r, y); } } return b;
        }
        void Stamp(int[] on, int[] l, int w, int c) { double r = w / 2.0; int a = Math.Min(l[0], l[2]), b = Math.Max(l[0], l[2]); for (int dy = -(int)r; dy <= (int)r; dy++) { int y = l[1] + dy, half = (int)Math.Sqrt(Math.Max(0, r * r - dy * dy)); if (y < 0 || y >= High) continue; for (int x = Math.Max(0, a - half); x <= Math.Min(Wide - 1, b + half); x++) on[y * Wide + x] = c; } }
        /// How it should look when the last line is done.
        internal Bitmap Show()
        {
            int[] on = new int[Wide * High]; for (int i = 0; i < on.Length; i++) on[i] = -1; foreach (Coat c in Coats) foreach (int[] l in c.Lines) Stamp(on, l, c.Width, c.Ink.ToArgb()); Bitmap b = new Bitmap(Wide, High, PixelFormat.Format32bppArgb); BitmapData d = b.LockBits(new Rectangle(0, 0, Wide, High), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < High; y++) Marshal.Copy(on, y * Wide, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), Wide); } finally { b.UnlockBits(d); } return b;
        }
        /// The white of the paper does not count, or an almost empty sheet would look right. The part of the picture that ended up with its own color on the screen, from 0 to 1. shot: the place where it was painted, already photographed.
        internal double Alike(Bitmap shot) { int yes = 0, all = 0; using (Bitmap b = Show()) for (int y = 4; y < High; y += 9) for (int x = 4; x < Wide; x += 9) { Color p = b.GetPixel(x, y), q; if (p.A == 0 || p.R + p.G + p.B > 735) continue; q = shot.GetPixel(Math.Min(shot.Width - 1, x * shot.Width / Wide), Math.Min(shot.Height - 1, y * shot.Height / High)); all++; if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) < 48) yes++; } return all == 0 ? 0 : yes / (double)all; }
    }
}
