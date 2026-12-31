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
        internal static string System_ = "Você desenha com o mouse, em traços, como quem usa um lápis. Dada uma coisa, monte o desenho dela com partes simples, da maior para a menor.\nforma: em até 25 palavras, as partes que fazem alguém reconhecer essa coisa, e o tamanho e o lugar de cada uma.\npartes: uma parte atrás da outra, separadas por ponto e vírgula. Cada parte é um tipo, dois-pontos e pontos \"x y\" separados por vírgula, em números inteiros de 0 a 1000. x cresce para a direita e y cresce para BAIXO: o topo é y perto de 0 e o chão é y perto de 1000. Use a área quase toda, no máximo 14 partes, e faça uma encostar na outra onde elas se tocam de verdade.\nTipos:\nlinha: reta de ponto a ponto, aberta\nfechado: reta de ponto a ponto que volta ao começo\ncurva: linha suave que passa por todos os pontos, aberta\nvolta: contorno suave que passa por todos os pontos e fecha\nmetade: só o lado ESQUERDO de uma coisa simétrica, do topo até o fundo, começando e terminando em x 500. O lado direito sai sozinho, igual\ncírculo: x do centro, y do centro, raio\noval: x do centro, y do centro, raio para os lados, raio para cima\nsombra: a região fechada que fica riscada, por onde a luz não bate. Só quando pedirem sombra ou volume\nExemplos:\numa casa: fechado: 200 450, 500 150, 800 450, 800 900, 200 900; fechado: 430 900, 430 650, 570 650, 570 900\num coração: metade: 500 320, 400 190, 240 180, 150 330, 220 540, 500 900\num rosto feliz: círculo: 500 500 400; círculo: 360 400 40; círculo: 640 400 40; curva: 300 620, 400 730, 500 760, 600 730, 700 620\numa bola com sombra: círculo: 500 450 350; sombra: 640 140, 800 300, 840 500, 720 730, 540 790, 690 600, 720 380; oval: 500 860 330 40";
        internal const string Form = "forma:string:260,partes:string:1400";
        /// The strokes of what the AI answered: parts by name or, from who prefers it, a path of the web.
        internal static List<List<PointF>> Lines(string said) { return Regex.IsMatch(said ?? "", @"\bM\s*-?\d") ? Parse(said) : Parts(said); }
        /// "metade: 500 50, 350 600, 500 900; sombra: ..." A small AI knows where a line goes through much better than it knows the handles of a curve, and what is alike on both sides it only has to get right once.
        internal static List<List<PointF>> Parts(string said)
        {
            List<List<PointF>> all = new List<List<PointF>>(); foreach (Match m in Regex.Matches(Talk.Plain(said ?? ""), @"\b(linha|fechado|curva|volta|metade|circulo|oval|sombra)\s*:?\s*((?:[-\d.]+[\s,()]*)+)"))
            {
                string kind = m.Groups[1].Value; List<float> n = new List<float>(); foreach (Match x in Regex.Matches(m.Groups[2].Value, @"-?\d+(?:\.\d+)?")) { float v; if (float.TryParse(x.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) n.Add(Math.Max(-500, Math.Min(1500, v))); } if (all.Count > 160) break;
                if (kind == "circulo" || kind == "oval") { int each = kind == "oval" ? 4 : 3; if (n.Count < each) continue; float w = Math.Abs(n[2]), h = kind == "oval" ? Math.Abs(n[3]) : w; if (w < 1 || h < 1) continue; List<PointF> o = new List<PointF>(); for (int i = 0; i <= 48; i++) { double a = Math.PI * 2 * i / 48 - Math.PI / 2; o.Add(new PointF(n[0] + (float)(w * Math.Cos(a)), n[1] + (float)(h * Math.Sin(a)))); } all.Add(o); continue; }
                List<PointF> l = new List<PointF>(); for (int i = 0; i + 1 < n.Count; i += 2) { PointF p = new PointF(n[i], n[i + 1]); if (l.Count == 0 || l[l.Count - 1] != p) l.Add(p); } if (l.Count < 2) continue; bool round = kind != "linha" && kind != "curva" && kind != "metade"; if (round && l.Count > 2 && l[0] == l[l.Count - 1]) l.RemoveAt(l.Count - 1);
                if (kind == "metade") all.Add(Both(l)); else if (kind == "linha") all.Add(l); else if (kind == "fechado") { l.Add(l[0]); all.Add(l); } else if (l.Count < 3) all.Add(l); else if (kind == "sombra") all.AddRange(Hatch(Smooth(l, true, l[0], l[0]), 26)); else all.Add(Smooth(l, kind == "volta", After(l[1], l[0]), After(l[l.Count - 2], l[l.Count - 1])));
            }
            return all;
        }
        static PointF After(PointF a, PointF b) { return new PointF(2 * b.X - a.X, 2 * b.Y - a.Y); }
        /// A soft line that goes through every point (Catmull-Rom). before and after: what would come outside the ends.
        static List<PointF> Smooth(List<PointF> l, bool closed, PointF before, PointF after)
        {
            List<PointF> o = new List<PointF> { l[0] }; int c = l.Count; for (int i = 0; i < (closed ? c : c - 1); i++) { PointF p = l[i], q = l[(i + 1) % c], a = i > 0 ? l[i - 1] : closed ? l[c - 1] : before, b = i + 2 < c ? l[i + 2] : closed ? l[(i + 2) % c] : after; for (int k = 1; k <= 12; k++) { float t = k / 12f, u = t * t, v = u * t; o.Add(new PointF(.5f * (2 * p.X + (q.X - a.X) * t + (2 * a.X - 5 * p.X + 4 * q.X - b.X) * u + (3 * p.X - a.X - 3 * q.X + b.X) * v), .5f * (2 * p.Y + (q.Y - a.Y) * t + (2 * a.Y - 5 * p.Y + 4 * q.Y - b.Y) * u + (3 * p.Y - a.Y - 3 * q.Y + b.Y) * v))); } } return o;
        }
        /// The left side and its reflection. Where the line meets the middle going up it is a tip; going sideways, it is round.
        static List<PointF> Both(List<PointF> l)
        {
            float mid = Math.Abs(l[0].X - l[l.Count - 1].X) < 60 ? l[0].X : 500; if (l[0].X != mid) l.Insert(0, new PointF(mid, l[0].Y)); if (l[l.Count - 1].X != mid) l.Add(new PointF(mid, l[l.Count - 1].Y)); Func<PointF, PointF, PointF> end = delegate(PointF next, PointF tip) { return Math.Abs(next.Y - tip.Y) > 1.2 * Math.Abs(next.X - tip.X) ? After(next, tip) : new PointF(2 * mid - next.X, next.Y); };
            List<PointF> o = l.Count < 3 ? new List<PointF>(l) : Smooth(l, false, end(l[1], l[0]), end(l[l.Count - 2], l[l.Count - 1])); for (int i = o.Count - 2; i >= 0; i--) o.Add(new PointF(2 * mid - o[i].X, o[i].Y)); return o;
        }
        /// Shade the way a pencil does it: slanted lines side by side, only inside the region.
        static List<List<PointF>> Hatch(List<PointF> l, float gap)
        {
            List<List<PointF>> o = new List<List<PointF>>(); float low = float.MaxValue, high = float.MinValue; foreach (PointF p in l) { low = Math.Min(low, p.X + p.Y); high = Math.Max(high, p.X + p.Y); } bool back = false; for (float s = low + gap; s < high && o.Count < 60; s += gap * 1.414f)
            {
                List<float> x = new List<float>(); for (int i = 0; i < l.Count; i++) { PointF p = l[i], q = l[(i + 1) % l.Count]; float a = p.X + p.Y - s, b = q.X + q.Y - s; if (a < 0 == b < 0) continue; x.Add(p.X + (q.X - p.X) * a / (a - b)); } x.Sort(); for (int i = 0; i + 1 < x.Count; i += 2) { if (x[i + 1] - x[i] < 8) continue; PointF p = new PointF(x[i], s - x[i]), q = new PointF(x[i + 1], s - x[i + 1]); o.Add(back ? new List<PointF> { q, p } : new List<PointF> { p, q }); back = !back; }
            }
            return o;
        }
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
        /// To draw is to move the mouse with the button down, in front of the person; "cria uma imagem de um gato" is something else, a file ready to use, and belongs to Papers.
        /// What is asked to be drawn, or null: "abre o paint e desenha uma gota de água" gives "uma gota de água".
        /// "Abre o programa de pintura, que eu vou rabiscar uma ideia": who draws is the person.
        internal static bool Theirs(string request) { return Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:(?:vou|(?:ele|ela|a gente) vai|eles vao|elas vao|i'll|i will|i'm going to) |(?:pra|para) (?:eu|mim|ele|ela|eles|elas|gente|a gente|minha \w+|meu \w+) |(?:so|for) (?:i|me|her|him|we) (?:can |to )?)(?:(?:poder|tentar|ficar|try to) )?(?:desenhar|rabiscar|desenhando|rabiscando|draw|sketch)\b"); }
        internal static string Wanted(string request) { if (Theirs(request)) return null; if (Regex.IsMatch(Talk.Plain(request ?? ""), @"\b(?:paint|canvas|krita|gimp)\b")) request = Regex.Replace(request, @"\b(?:fa[zç]a?|fazer|cri[ae]|criar|make)\s+(?:(?:pra mim|para mim|a[ií]|l[aá]|nele)\s+)?(?=(?:um|uma|uns|umas|a|an)\s+(?!(?:nov[oa]\s+)?(?:desenho|rabisco|pasta|arquivo|documento|c[oó]pia|print|backup|texto|v[ií]deo|folder|file|copy|teste|new)\b))", "desenha ", RegexOptions.IgnoreCase); /* in a program for drawing, "faz um carro" is to draw it */ request = Regex.Replace(request ?? "", @"\b(?:fa[zç]a?|fazer|cri[ae]|criar)((?:\s+(?:pra mim|para mim|ai|aí|la|lá|nele|nela|me))*)\s+(?:um|uma)\s+(?:desenho|rabisco)\s+(?:(?:de|do|da)\s+)?", "desenha$1 ", RegexOptions.IgnoreCase); Match m = Regex.Match(request ?? "", @"\b(?:desenh(?:a|e|ar)|rabisc(?:a|ar)|rabisque|draw|sketch)\b(?:\s+(?:ai|aí|pra mim|para mim|me|nele|nela|la|lá))*\s+(.{3,120})$", RegexOptions.IgnoreCase); if (!m.Success) return null; string s = Regex.Split(m.Groups[1].Value, @"(?i)\s+(?:e depois|e entao|e então|depois|e (?:salv|mand|envi|escrev|abr|fech|pint|color)\w*|and then|then)\b|[.;\n]|,\s*(?:e|mas)\b")[0].Trim(' ', ',', '.', '!'); s = Regex.Replace(s, @"(?i)\s+(?:n[oa]s?|in|on)\s+(?:the\s+)?(?:espa[cç]o|tela|paint|canvas|quadro|folha|meio|centro|screen)\b.*$", "").Trim(); return s.Length < 3 || Regex.IsMatch(Talk.Plain(s), @"^(?:n[oa]s? |isso|isto|algo$|it$|that$)") ? null : s; }
        /// "bota um chapéu no gato", with a drawing open: something to change in it, and not a button of the program.
        internal static bool Change(string request) { string r = Talk.Plain(request ?? "").Trim(); return Regex.IsMatch(r, @"^(?:(?:agora|entao|e|ai|no paint)\s*,?\s+)*(?:me\s+)?(?:coloc\w*|ponh?a|poe|por|bot\w*|adicion\w*|acrescent\w*|tir[ae]\w*|remov\w*|apag\w*|mud\w*|troc\w*|pint\w*|color\w*|aument\w*|diminu\w*|deix\w*|faz|faca|corrig\w*|consert\w*|conserte|melhor\w*|add|put|remove|change|paint|make|give|fix)\b.{4,}") && !Regex.IsMatch(r, @"\b(?:salv\w*|save|abr\w*|open|fech\w*|close|print|zoom|janela|window|desfa\w*|desfe\w*|undo|refa[zc]\w*|redo|copi\w*|copy|col[ae]|paste|imprim\w*|envi\w*|mand\w*|send|arquivo|file|pasta|folder|ferramenta|tool|pincel|brush|volume|musica|music|modo|mode)\b"); }
        /// Is the drawing all that was asked for? "desenha um gato no paint" says where, not something else to do.
        /// How it is to be drawn is not something else to do: "poucos traços", "bem simples", "com muitos detalhes".
        const string Manner_ = @",?\s*(?:(?:com|em|de|bem|muito|mais|super|de forma|de um jeito)\s+)*(?:poucos? (?:tra[cç]os?|riscos?|detalhes?|linhas?)|muitos? detalhes?|simples(?:inh[oa])?|b[aá]sic[oa]|r[aá]pid[oa]|detalhad[oa]|caprichad[oa]|realista|minimalista|few (?:lines|strokes)|simple|detailed|realistic)";
        internal static bool Whole(string request, string what) { string r = (request ?? "").TrimEnd(' ', '.', '!'); int at = r.LastIndexOf(what, StringComparison.Ordinal); return at >= 0 && Regex.IsMatch(r.Substring(at + what.Length), @"^(?:" + Manner_ + @")*(?:\s+(?:n[oa]s?|in|on|com|usando)\s+(?:o\s+|a\s+|the\s+)?(?:espa[cç]o|tela|paint|canvas|quadro|folha|meio|centro|screen|cores|cor|sombras?)(?:\s+(?:em branco|branca|do paint|da tela|aberto|aberta|e (?:cor|cores|sombras?)))?)*(?:" + Manner_ + @")*(?:,?\s*(?:por favor|pfv?|please))?$", RegexOptions.IgnoreCase); }
        /// Replaced by the tests.
        internal static Func<string, string> Think = delegate(string what) { return Ai.Text(Ai.Smart, System_, "Desenhe: " + what, Form, 1200, 45000); };
        internal const string Blank = "nada apareceu na tela: a ferramenta escolhida não risca", Flood = "em vez de riscar, a ferramenta mudou a área toda", Dot = "esse traço começa e termina no mesmo lugar, e isso é um clique, e não um risco: dê pontos afastados";
        /// It goes nowhere.
        internal static bool Still(List<Point> l) { return l.TrueForAll(delegate(Point p) { return Math.Abs(p.X - l[0].X) < 8 && Math.Abs(p.Y - l[0].Y) < 8; }); }
        internal static Rectangle Around(List<List<Point>> ink) { int l = int.MaxValue, t = l, r = int.MinValue, b = r; foreach (List<Point> k in ink) foreach (Point p in k) { l = Math.Min(l, p.X); t = Math.Min(t, p.Y); r = Math.Max(r, p.X); b = Math.Max(b, p.Y); } return Rectangle.FromLTRB(l - 24, t - 24, r + 24, b + 24); }
        /// The tool that draws freely, by the name programs give it. had: the ones already tried.
        internal static Spot Tool(Sight s, HashSet<string> had) { foreach (string kind in new string[] { Kit_.Pencil, Kit_.Brush, Kit_.Free }) { Spot p = s.Spots.Find(delegate(Spot x) { return Kit_.Button(x) && !had.Contains(x.Name) && Regex.IsMatch(Kit_.Name(x), kind); }); if (p != null) return p; } return null; }
        /// Did the line show up where the mouse went? hit: how much of the way has something new under it; spill: how much of the rest of the place changed too.
        internal static void Judge(Bitmap a, Bitmap b, List<List<Point>> ink, Point corner, out double hit, out double spill)
        {
            int yes = 0, all = 0; bool[,] way = new bool[a.Width / 8 + 2, a.Height / 8 + 2]; foreach (List<Point> l in ink) foreach (Point p in l) { int x = p.X - corner.X, y = p.Y - corner.Y; if (x < 3 || y < 3 || x >= a.Width - 3 || y >= a.Height - 3) continue; all++; for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) way[Math.Max(0, x / 8 + i), Math.Max(0, y / 8 + j)] = true; bool one = false; for (int i = -2; i < 3 && !one; i++) for (int j = -2; j < 3 && !one; j++) one = Apart(a.GetPixel(x + i, y + j), b.GetPixel(x + i, y + j)); if (one) yes++; } hit = all == 0 ? 0 : yes / (double)all;
            int more = 0, rest = 0; for (int y = 4; y < a.Height; y += 8) for (int x = 4; x < a.Width; x += 8) if (!way[x / 8, y / 8]) { rest++; if (Apart(a.GetPixel(x, y), b.GetPixel(x, y))) more++; } spill = rest == 0 ? 0 : more / (double)rest;
        }
        static bool Apart(Color p, Color q) { return Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 45; }
    }

    /// What a program for drawing shows of itself: the tools, the colors and the sizes, by the names and values its controls have, whatever the program is.
    internal static class Kit_
    {
        internal const string Pencil = @"^(?:pencil|lapis|lapiz|crayon)$", Brush = @"^(?:brush(?:es)?|paint ?brush|pincel|pinceis|pinceles|freehand brush|basic brush|pen|caneta|pluma|marker|marcador)$", Free = @"^(?:freehand|free draw|mao livre|a mao livre|desenho livre|draw|desenhar|dibujar|scribble|rabisco)$", Fill = @"^(?:fill|bucket|bucket fill|paint bucket|flood fill|balde|balde de tinta|preenchimento|preencher(?: com cor)?|fill with color|relleno)$", Rubber = @"^(?:eraser|rubber|borracha|goma|borrador)$";
        internal static bool Button(Spot p) { return (p.Kind == "botão" || p.Kind == "opção" || p.Kind == "item") && !p.Off && !string.IsNullOrEmpty(p.Name); }
        /// "Paintbrush Tool (B)" and "Ferramenta Pincel" say the same as "pincel".
        internal static string Name(Spot p) { string n = Talk.Plain(p.Name ?? ""); n = Regex.Replace(n, @"\([^)]*\)|\b(?:ctrl|shift|alt)\+\S+|\s[-–—:]\s.*$", " "); return Regex.Replace(Regex.Replace(n, @"\b(?:the|tool|tools|ferramentas?|herramienta|(?<=ferramenta )de)\b", " "), @"[\s.…]+", " ").Trim(); }
        static readonly string[] names = "black preto negro 000000|white branco blanco FFFFFF|gray grey cinza gris 808080|red vermelho rojo FF0000|orange laranja naranja FF7F27|yellow amarelo amarillo FFF200|green verde 22B14C|blue azul 3F48CC|purple roxo violeta violet morado A349A4|pink rosa FFAEC9|brown marrom marron B97A57|turquoise turquesa cyan ciano 00A2E8|indigo 3F48CC|gold dourado ouro FFC90E|lime lima B5E61D|magenta FF00FF|navy 000080|teal 008080|maroon bordo 800000|olive oliva 808000|lavender lavanda C8BFE7|beige bege EFE4B0".Split('|');
        /// The color that the name of a little square says, by its code or by its name. Empty when it is not a color.
        internal static Color Ink(string name)
        {
            string n = Talk.Plain(name ?? "").Trim(); Match m = Regex.Match(n, @"^(?:[a-z ]+[:\s])?#([0-9a-f]{6})$"); if (m.Success) return ColorTranslator.FromHtml("#" + m.Groups[1].Value); m = Regex.Match(n, @"\brgb\D{0,4}(\d{1,3})\D{1,4}(\d{1,3})\D{1,4}(\d{1,3})\b"); if (m.Success) return Color.FromArgb(Math.Min(255, int.Parse(m.Groups[1].Value)), Math.Min(255, int.Parse(m.Groups[2].Value)), Math.Min(255, int.Parse(m.Groups[3].Value)));
            n = Regex.Replace(n, @"^(?:color|cor|colour)\s*:?\s+", ""); float k = 0; if (Regex.IsMatch(n, @"^(?:dark|deep)\b|\bescur[oa]$|\boscuro$")) k = -.4f; else if (Regex.IsMatch(n, @"^(?:light|pale)\b|\bclar[oa]$")) k = .5f; n = Regex.Replace(n, @"^(?:dark|deep|light|pale)\s+|\s+(?:escur[oa]|oscuro|clar[oa])$", ""); foreach (string l in names) { string[] w = l.Split(' '); for (int i = 0; i < w.Length - 1; i++) if (w[i] == n) { Color c = ColorTranslator.FromHtml("#" + w[w.Length - 1]); return k == 0 ? c : Anatomy.Mix(c, k < 0 ? Color.Black : Color.White, Math.Abs(k)); } } return Color.Empty;
        }
        /// The field that takes the code of a color, by its name or by already having one.
        internal static bool Code(string name, string value) { string n = Talk.Plain(name ?? ""), v = (value ?? "").Trim(); return Regex.IsMatch(v, "^#?[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?$") && (v[0] == '#' || Regex.IsMatch(n, @"\b(?:hex\w*|html|colou?r|cor|codigo)\b")) || v == "" && Regex.IsMatch(n, @"\b(?:hex(?:adecimal)?|html)\b"); }
        internal static Spot Field(Sight s) { return s.Spots.Find(delegate(Spot p) { return p.Kind == "campo" && !p.Off && !p.Secret && Code(p.Name, p.Value); }); }
        /// The little squares with a color of their own, when there are enough of them to be a palette.
        internal static List<KeyValuePair<Spot, Color>> Palette(Sight s) { List<KeyValuePair<Spot, Color>> l = new List<KeyValuePair<Spot, Color>>(); foreach (Spot p in s.Spots) { if (!Button(p) || p.Away || p.W > 90 || p.H > 90) continue; Color c = Ink(p.Name); if (!c.IsEmpty) l.Add(new KeyValuePair<Spot, Color>(p, c)); } return l.Count < 6 ? new List<KeyValuePair<Spot, Color>>() : l; }
        /// The closest one, as the eye sees it.
        internal static KeyValuePair<Spot, Color> Closest(List<KeyValuePair<Spot, Color>> l, Color c) { KeyValuePair<Spot, Color> best = l[0]; double least = double.MaxValue; foreach (KeyValuePair<Spot, Color> p in l) { double d = Easel.Apart(c, p.Value); if (d < least) { least = d; best = p; } } return best; }
        /// Only a program with something to draw with: a page with colors to choose for a shirt is not one.
        internal static bool Studio(Sight s) { return Sketch.Tool(s, new HashSet<string>()) != null; }
        /// The button that makes a new layer, when the program shows one: over the drawing of somebody else, what enters goes on a sheet of its own, and what was there stays whole under it.
        internal static Spot Layer(Sight s) { return s.Spots.Find(delegate(Spot p) { return p.Kind == "botão" && !p.Off && !p.Away && Regex.IsMatch(Name(p), @"^(?:(?:add|new|create)(?: a)?(?: new)? layer|(?:adicionar|nova|criar|inserir)(?: uma)?(?: nova)? camada)$"); }); }
        static readonly Regex wide = new Regex(@"^(?:brush |pencil |stroke |line |pen |tool )?(?:size|width|thickness|diameter)$|^(?:tamanho|espessura|largura|diametro|grossura|tamano|grosor)(?: d[oae] (?:pincel|traco|linha|lapis|caneta|ferramenta|pincel))?$");
        internal static Spot Width(Sight s) { foreach (string kind in new string[] { "controle", "campo", "lista" }) { Spot p = s.Spots.Find(delegate(Spot x) { return x.Kind == kind && !x.Off && wide.IsMatch(Name(x)); }); if (p != null) return p; } return null; }
    }
}
