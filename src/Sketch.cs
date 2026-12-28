using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Drawing by hand: the mouse goes down, follows a line and comes up. What to draw comes as a path, in the notation that
    /// every AI knows from the web (M, L, C, Q, Z). Where to draw is found on the screen, in any program.
    internal static class Sketch
    {
        internal const string System_ = "Você desenha com o mouse, em traços, como quem usa um lápis. Dada uma coisa, escreva o contorno dela.\nforma: em até 20 palavras, as partes que fazem alguém reconhecer essa coisa e onde cada uma fica.\ncaminho: um caminho SVG, só com os comandos M, L, C, Q e Z em maiúsculas e números inteiros de 0 a 1000. x cresce para a direita e y cresce para BAIXO: o topo é y perto de 0. Cada M levanta o lápis e começa outro traço. Use a área quase toda, no máximo 14 traços, e feche com Z o que é fechado.\nExemplos:\numa casa: M200 900 L200 450 L500 150 L800 450 L800 900 Z M430 900 L430 650 L570 650 L570 900\num coração: M500 900 C100 600 100 150 500 350 C900 150 900 600 500 900 Z\num rosto feliz: M500 100 C1030 100 1030 900 500 900 C-30 900 -30 100 500 100 Z M350 350 L350 430 M650 350 L650 430 M300 600 Q500 820 700 600";
        internal const string Form = "forma:string:200,caminho:string:1400";
        /// The strokes of a path, each one a list of points close to each other. Empty when it is not a path.
        internal static List<List<PointF>> Parse(string path)
        {
            List<List<PointF>> all = new List<List<PointF>>(); List<PointF> now = null; PointF at = new PointF(), first = at; char how = ' '; List<float> n = new List<float>(); int many = 0;
            Action flush = delegate
            {
                int need = how == 'M' || how == 'L' ? 2 : how == 'C' ? 6 : how == 'Q' ? 4 : how == 'H' || how == 'V' ? 1 : 0; if (need == 0) { n.Clear(); return; }
                for (int i = 0; i + need <= n.Count && many < 6000; i += need)
                {
                    PointF to = how == 'H' ? new PointF(n[i], at.Y) : how == 'V' ? new PointF(at.X, n[i]) : new PointF(n[i + need - 2], n[i + need - 1]); if (how == 'M' && i == 0) { now = new List<PointF> { to }; all.Add(now); first = at = to; continue; } if (now == null) { now = new List<PointF> { at }; all.Add(now); }
                    int steps = how == 'C' || how == 'Q' ? 24 : 1; for (int k = 1; k <= steps; k++) { float t = k / (float)steps, u = 1 - t; many++; now.Add(how == 'C' ? new PointF(u * u * u * at.X + 3 * u * u * t * n[i] + 3 * u * t * t * n[i + 2] + t * t * t * to.X, u * u * u * at.Y + 3 * u * u * t * n[i + 1] + 3 * u * t * t * n[i + 3] + t * t * t * to.Y) : how == 'Q' ? new PointF(u * u * at.X + 2 * u * t * n[i] + t * t * to.X, u * u * at.Y + 2 * u * t * n[i + 1] + t * t * to.Y) : to); } at = to;
                }
                n.Clear();
            };
            foreach (Match m in Regex.Matches(path ?? "", @"([MLCQHVZ])|(-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase))
            {
                if (m.Groups[2].Success) { float v; if (float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) n.Add(Math.Max(-2000, Math.Min(3000, v))); continue; } flush(); how = char.ToUpperInvariant(m.Value[0]); if (how == 'Z' && now != null) { now.Add(first); at = first; now = null; }
            }
            flush(); all.RemoveAll(delegate(List<PointF> l) { return l.Count < 2; }); if (all.Count > 40) all.RemoveRange(40, all.Count - 40); return all;
        }
        /// The same drawing, whole and with its proportions, in the middle of a place of the screen.
        internal static List<List<Point>> Fit(List<List<PointF>> l, Rectangle to)
        {
            float a = float.MaxValue, b = a, c = float.MinValue, d = c; foreach (List<PointF> s in l) foreach (PointF p in s) { a = Math.Min(a, p.X); b = Math.Min(b, p.Y); c = Math.Max(c, p.X); d = Math.Max(d, p.Y); } List<List<Point>> o = new List<List<Point>>(); float wide = c - a, high = d - b; if (l.Count == 0 || Math.Max(wide, high) < 1) return o; float k = Math.Min(to.Width * .7f / Math.Max(1, wide), to.Height * .7f / Math.Max(1, high)); float x = to.X + (to.Width - wide * k) / 2, y = to.Y + (to.Height - high * k) / 2;
            foreach (List<PointF> s in l) o.Add(Even(s.ConvertAll<Point>(delegate(PointF p) { return new Point((int)Math.Round(x + (p.X - a) * k), (int)Math.Round(y + (p.Y - b) * k)); }), 9)); return o;
        }
        /// Points never farther than this from each other: a program that only sees the ends would leave out the middle.
        internal static List<Point> Even(List<Point> l, int gap)
        {
            List<Point> o = new List<Point> { l[0] }; for (int i = 1; i < l.Count; i++) { Point p = l[i - 1], q = l[i]; double far = Math.Sqrt(((double)q.X - p.X) * (q.X - p.X) + ((double)q.Y - p.Y) * (q.Y - p.Y)); int n = Math.Max(1, (int)Math.Ceiling(far / gap)); for (int k = 1; k <= n; k++) { Point x = new Point(p.X + (q.X - p.X) * k / n, p.Y + (q.Y - p.Y) * k / n); if (x != o[o.Count - 1]) o.Add(x); } } return o;
        }
        /// Where one can draw: the area the program itself describes or, without one, the largest part of the window with nothing in it.
        internal static Rectangle Room(Sight s)
        {
            Rectangle all = new Rectangle(s.Left, s.Top, s.Width, s.Height); Spot best = null; foreach (Spot p in s.Spots) if (p.Kind == "área" && (best == null || (long)p.W * p.H > (long)best.W * best.H)) best = p; if (best != null) return Rectangle.Intersect(all, new Rectangle(best.X, best.Y, best.W, best.H)); if (s.Width < 200 || s.Height < 200) return Rectangle.Empty;
            const int N = 40; bool[,] full = new bool[N, N]; foreach (Spot p in s.Spots) { if ((long)p.W * p.H > (long)s.Width * s.Height / 3) continue; int x0 = Math.Max(0, (p.X - s.Left) * N / s.Width), x1 = Math.Min(N - 1, (p.X + p.W - s.Left) * N / s.Width), y0 = Math.Max(0, (p.Y - s.Top) * N / s.Height), y1 = Math.Min(N - 1, (p.Y + p.H - s.Top) * N / s.Height); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) full[y, x] = true; } for (int x = 0; x < N; x++) full[0, x] = full[1, x] = full[N - 1, x] = true; for (int y = 0; y < N; y++) full[y, 0] = full[y, N - 1] = true;
            int[] up = new int[N]; int top = 0; Rectangle r = Rectangle.Empty; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) up[x] = 0; for (int y = 0; y < N; y++) { for (int x = 0; x < N; x++) up[x] = full[y, x] ? 0 : up[x] + 1; for (int x = 0; x < N; x++) { int low = up[x]; for (int z = x; z < N && low > 0; z++) { low = Math.Min(low, up[z]); if (low * (z - x + 1) > top) { top = low * (z - x + 1); r = new Rectangle(x, y - low + 1, z - x + 1, low); } } } }
            return top < N * N / 12 ? Rectangle.Empty : new Rectangle(s.Left + r.X * s.Width / N, s.Top + r.Y * s.Height / N, r.Width * s.Width / N, r.Height * s.Height / N);
        }
        /// What is asked to be drawn, or null: "abre o paint e desenha uma gota de água" gives "uma gota de água".
        internal static string Wanted(string request) { Match m = Regex.Match(request ?? "", @"\b(?:desenh(?:a|e|ar)|rabisc(?:a|ar)|rabisque|draw|sketch)\b(?:\s+(?:ai|aí|pra mim|para mim|me|nele|nela|la|lá))*\s+(.{3,120})$", RegexOptions.IgnoreCase); if (!m.Success) return null; string s = Regex.Split(m.Groups[1].Value, @"(?i)\s+(?:e depois|e entao|e então|depois|e (?:salv|mand|envi|escrev|abr|fech|pint|color)\w*|and then|then)\b|[.;\n]|,\s*(?:e|mas)\b")[0].Trim(' ', ',', '.', '!'); s = Regex.Replace(s, @"(?i)\s+(?:n[oa]s?|in|on)\s+(?:the\s+)?(?:espa[cç]o|tela|paint|canvas|quadro|folha|meio|centro|screen)\b.*$", "").Trim(); return s.Length < 3 || Regex.IsMatch(Talk.Plain(s), @"^(?:n[oa]s? |isso|isto|algo$|it$|that$)") ? null : s; }
        /// Replaced by the tests.
        internal static Func<string, string> Think = delegate(string what) { return Ai.Text(Ai.Smart, System_, "Desenhe: " + what, Form, 1200, 45000); };
        internal const string Blank = "nada apareceu na tela: a ferramenta escolhida não risca", Flood = "em vez de riscar, a ferramenta mudou a área toda";
        /// The tool that draws freely, by the name programs give it. had: the ones already tried.
        internal static Spot Tool(Sight s, HashSet<string> had) { foreach (string kind in new string[] { @"^(?:pencil|lapis)\b", @"^(?:brush(?:es)?|pincel|pinceis|pen|caneta|marker|marcador)\b", @"^(?:freehand|mao livre|draw|desenhar)\b" }) { Spot p = s.Spots.Find(delegate(Spot x) { return (x.Kind == "botão" || x.Kind == "opção" || x.Kind == "item") && !x.Off && !had.Contains(x.Name) && Regex.IsMatch(Talk.Plain(x.Name).Trim(), kind); }); if (p != null) return p; } return null; }
        /// Did the line show up where the mouse went? hit: how much of the way has something new under it; spill: how much of the rest of the place changed too.
        internal static void Judge(Bitmap a, Bitmap b, List<List<Point>> ink, Point corner, out double hit, out double spill)
        {
            int yes = 0, all = 0; bool[,] way = new bool[a.Width / 8 + 2, a.Height / 8 + 2]; foreach (List<Point> l in ink) foreach (Point p in l) { int x = p.X - corner.X, y = p.Y - corner.Y; if (x < 3 || y < 3 || x >= a.Width - 3 || y >= a.Height - 3) continue; all++; for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) way[Math.Max(0, x / 8 + i), Math.Max(0, y / 8 + j)] = true; bool one = false; for (int i = -2; i < 3 && !one; i++) for (int j = -2; j < 3 && !one; j++) one = Apart(a.GetPixel(x + i, y + j), b.GetPixel(x + i, y + j)); if (one) yes++; } hit = all == 0 ? 0 : yes / (double)all;
            int more = 0, rest = 0; for (int y = 4; y < a.Height; y += 8) for (int x = 4; x < a.Width; x += 8) if (!way[x / 8, y / 8]) { rest++; if (Apart(a.GetPixel(x, y), b.GetPixel(x, y))) more++; } spill = rest == 0 ? 0 : more / (double)rest;
        }
        static bool Apart(Color p, Color q) { return Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 45; }
    }
}
