using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// How an AI of a few gigabytes draws: it says which pieces there are, the size of each and what each one touches, like cut paper, and the program cuts
    /// and glues. Only a piece with an outline of its own is asked again, alone, in its own box. What comes out is the same drawing the big ones write, and goes through the same checks.
    internal static class Collage
    {
        internal const string Rule = "Você monta desenhos com peças simples, como recortes de papel colorido. A folha vai de 0 a 1000 para a direita e de 0 a 800 para BAIXO: o topo é y perto de 0. Escreva uma peça por linha, da que fica atrás para a que fica na frente, de 5 a 16 peças, sem mais nada:\nnome | forma | centro x, centro y, largura, altura | #cor | nome da peça em que encosta | extras\nformas: oval, retangulo, redondo (cantos redondos), triangulo (ponta para cima), triangulo baixo, trapezio, losango, gota, lua, linha, livre (contorno próprio, até 3 peças)\nextras, separados por vírgula: par (existe outra igual do outro lado: escreva só uma), gira 20 (graus), volume (massa redonda, com luz e sombra), atras (fica atrás da peça em que encosta)\nComece pela peça maior, no meio da folha, com quase metade da altura. Compare os tamanhos: cada peça tem que ter o tamanho certo perto da maior. As peças que fazem reconhecer a coisa não podem faltar.\nExemplo, uma borboleta:\ncorpo | oval | 500, 400, 80, 420 | #4A3328 | - | volume\nasa de cima | gota | 340, 270, 300, 260 | #F08A24 | corpo | par, gira 300, atras\nasa de baixo | oval | 370, 500, 220, 200 | #F5B041 | corpo | par, atras\nmancha | oval | 320, 260, 90, 80 | #FFFFFF | asa de cima |\nantena | linha | 465, 150, 60, 100 | #4A3328 | corpo | par, gira 180\nolho | oval | 482, 215, 18, 22 | #111111 | corpo | par";
        internal const string Free = "Você desenha o contorno de uma peça só, dentro de uma caixa de 0 a 100 para a direita e de 0 a 100 para BAIXO. Responda só com os pontos do contorno, de 6 a 18, na ordem de quem dá a volta por fora, escritos assim: 10 90, 20 40, 50 5, 80 40, 90 90";
        internal sealed class Piece { public string Name, Kind, Ink, On, Line; public float X, Y, W, H, Turn; public bool Pair, Round, Behind; public List<PointF> Own; }
        static string Clean(string s) { return Regex.Replace(Talk.Plain(s ?? ""), @"[^a-z0-9 ]+", " ").Trim(); }
        internal static List<Piece> Read(string said)
        {
            List<Piece> l = new List<Piece>(); foreach (string raw in (said ?? "").Split('\n'))
            {
                string[] c = raw.Trim().Trim('|').Split('|'); if (c.Length < 4 || l.Count >= 40) continue; Piece p = new Piece { Name = Clean(c[0]), Kind = Clean(c[1]), Line = raw.Trim() }; MatchCollection n = Regex.Matches(c[2], @"-?\d+(?:\.\d+)?"); Match ink = Regex.Match(c[3], "#[0-9A-Fa-f]{6}"); if (p.Name == "" || n.Count < 4 || !ink.Success) continue; float[] v = new float[4]; for (int i = 0; i < 4; i++) v[i] = Math.Max(-400, Math.Min(1400, float.Parse(n[i].Value, CultureInfo.InvariantCulture))); p.X = v[0]; p.Y = v[1]; p.W = Math.Abs(v[2]); p.H = Math.Abs(v[3]); if (p.W < 2 && p.H < 2) continue; p.W = Math.Max(2, p.W); p.H = Math.Max(2, p.H); p.Ink = ink.Value; p.On = c.Length > 4 ? Clean(c[4]) : ""; string x = c.Length > 5 ? Clean(c[5]) : ""; p.Pair = Regex.IsMatch(x, @"\bpar\b"); p.Round = Regex.IsMatch(x, @"\bvolume\b"); p.Behind = Regex.IsMatch(x, @"\batras\b"); Match t = Regex.Match(c.Length > 5 ? c[5] : "", @"gira\s*(-?\d+)"); if (t.Success) p.Turn = float.Parse(t.Groups[1].Value) % 360; int had = l.FindIndex(delegate(Piece q) { return q.Name == p.Name; }); if (had < 0) l.Add(p); else if (l[had].X != p.X || l[had].Y != p.Y) { int n_ = 2; while (l.Exists(delegate(Piece q) { return q.Name == p.Name + " " + n_; })) n_++; p.Name += " " + n_; string rest = p.Line.TrimStart('|', ' '); p.Line = p.Name + " " + rest.Substring(rest.IndexOf('|')); l.Add(p); } /* the table shown back carries the new name, or the correction would come as one more piece */
            }
            return l;
        }
        /// The same pieces with the ones it wrote again in their places, and without the ones it took out. null: nothing changed.
        internal static List<Piece> Mend(List<Piece> l, string said)
        {
            List<Piece> o = new List<Piece>(l); bool any = false; foreach (Match m in Regex.Matches(said ?? "", @"(?im)^\W*([^|\n]+?)\s*\|\s*(?:fora|tira|remove)\b")) any |= o.RemoveAll(delegate(Piece p) { return p.Name == Clean(m.Groups[1].Value); }) > 0; foreach (Piece p in Read(said)) { int at = o.FindIndex(delegate(Piece q) { return q.Name == p.Name; }); if (at < 0) { o.Add(p); any = true; } else if (o[at].Line != p.Line) { if (p.Kind == o[at].Kind) p.Own = o[at].Own; o[at] = p; any = true; } } return any && o.Count > 2 ? o : null;
        }
        internal static string Table(List<Piece> l) { StringBuilder b = new StringBuilder(); foreach (Piece p in l) b.Append(p.Line).Append('\n'); return b.ToString(); }
        /// Points that go around, given inside of a box from 0 to 100.
        internal static List<PointF> Rim(string said) { List<PointF> o = new List<PointF>(); foreach (Match m in Regex.Matches(said ?? "", @"(-?\d+(?:\.\d+)?)[\s;]+(-?\d+(?:\.\d+)?)")) if (o.Count < 60) o.Add(new PointF(Math.Max(0, Math.Min(100, float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))), Math.Max(0, Math.Min(100, float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))))); return o.Count < 4 ? null : o; }
        /// The outline of a piece from -1 to 1. Whatever was drawn fills the box from side to side: the box is what gives the proportion.
        static List<PointF> Shape(Piece p, out bool soft)
        {
            soft = false; Func<float[], List<PointF>> f = delegate(float[] v) { List<PointF> o = new List<PointF>(); for (int i = 0; i + 1 < v.Length; i += 2) o.Add(new PointF(v[i], v[i + 1])); return o; }; string k = p.Kind; if (p.Own != null) { soft = true; float l = 999, t = 999, r = -999, b = -999; foreach (PointF q in p.Own) { l = Math.Min(l, q.X); r = Math.Max(r, q.X); t = Math.Min(t, q.Y); b = Math.Max(b, q.Y); } if (r - l > 5 && b - t > 5) return p.Own.ConvertAll<PointF>(delegate(PointF q) { return new PointF((q.X - l) / (r - l) * 2 - 1, (q.Y - t) / (b - t) * 2 - 1); }); soft = false; }
            if (k.StartsWith("ret") || k.StartsWith("quad")) return f(new float[] { -1, -1, 1, -1, 1, 1, -1, 1 }); if (k.StartsWith("tri")) return k.Contains("baixo") ? f(new float[] { -1, -1, 1, -1, 0, 1 }) : f(new float[] { 0, -1, 1, 1, -1, 1 }); if (k.StartsWith("trap")) return f(new float[] { -.62f, -1, .62f, -1, 1, 1, -1, 1 }); if (k.StartsWith("los")) return f(new float[] { 0, -1, 1, 0, 0, 1, -1, 0 });
            List<PointF> a = new List<PointF>(); if (k.StartsWith("lua")) { for (int i = 0; i <= 24; i++) { double t = Math.PI * (.5 + i / 24.0); a.Add(new PointF((float)(1 + 2 * Math.Cos(t)), (float)Math.Sin(t))); } for (int i = 1; i < 24; i++) { double t = Math.PI * (1.5 - i / 24.0); a.Add(new PointF((float)(1 + 1.1 * Math.Cos(t)), (float)Math.Sin(t))); } return a; }
            for (int i = 0; i < 48; i++) { double t = Math.PI * i / 24, c = Math.Cos(t), s = Math.Sin(t); if (k.StartsWith("red")) { double q = Math.Pow(Math.Pow(Math.Abs(c), 5) + Math.Pow(Math.Abs(s), 5), -.2); c *= q; s *= q; } else if (k.StartsWith("gota")) c *= Math.Pow(Math.Max(0, (1 + s) / 2), .75) * 1.32; a.Add(new PointF((float)Math.Max(-1, Math.Min(1, c)), (float)s)); } return a;
        }
        /// The pieces as the drawing every AI writes, with what touches what said in it.
        internal static string Svg(List<Piece> l, string light)
        {
            StringBuilder b = new StringBuilder("<svg viewBox=\"0 0 1000 800\" luz=\"" + (light ?? "esquerda cima") + "\">"); foreach (Piece p in l)
            {
                Piece on = l.Find(delegate(Piece q) { return q != p && q.Name == p.On; }); string more = " id=\"" + p.Name + "\"" + (on == null ? "" : " em=\"" + on.Name + "\"" + (p.Behind ? " atras=\"" + on.Name + "\"" : "")); if (p.Pair && (on == null || !on.Pair)) more += " par=\"" + (on == null ? "500" : on.Name) + "\"";
                double f = p.Turn * Math.PI / 180, cos = Math.Cos(f), sin = Math.Sin(f); Func<PointF, string> at = delegate(PointF q) { double x = q.X * p.W / 2, y = q.Y * p.H / 2; return Math.Round(p.X + x * cos - y * sin).ToString("0") + " " + Math.Round(p.Y + x * sin + y * cos).ToString("0"); };
                if (p.Kind.StartsWith("linha")) { b.Append("<path" + more + " d=\"M" + at(new PointF(-1, -1)) + " L" + at(new PointF(1, 1)) + "\" fill=\"none\" stroke=\"" + p.Ink + "\" stroke-width=\"7\"/>"); continue; } bool soft; List<PointF> o = Shape(p, out soft); StringBuilder d = new StringBuilder("M" + at(o[0])); if (!soft) for (int i = 1; i < o.Count; i++) d.Append(" L" + at(o[i])); else for (int i = 0; i < o.Count; i++) { PointF w = o[(i + o.Count - 1) % o.Count], x = o[i], y = o[(i + 1) % o.Count], z = o[(i + 2) % o.Count]; d.Append(" C" + at(new PointF(x.X + (y.X - w.X) / 6, x.Y + (y.Y - w.Y) / 6)) + " " + at(new PointF(y.X - (z.X - x.X) / 6, y.Y - (z.Y - x.Y) / 6)) + " " + at(y)); }
                b.Append("<path" + more + (p.Round ? " volume=\"redondo\"" : "") + " d=\"" + d + " Z\" fill=\"" + p.Ink + "\"/>");
            }
            return b.Append("</svg>").ToString();
        }
        /// Asks for the pieces, and then only for the outlines that are not a simple shape. null when it could not.
        internal static List<Piece> Think(string what, Func<bool> stop, Action<string> say)
        {
            List<Piece> l = null; for (int i = 0; i < 2 && (l == null || l.Count < 3); i++) { l = Read(Artist.Ask(Rule, "Desenhe: " + what, null, 1100)); if (stop()) return null; } if (l.Count < 3) return null; Outline(l, what, stop, say); return l;
        }
        internal static void Outline(List<Piece> l, string what, Func<bool> stop, Action<string> say) { int free = 0; foreach (Piece p in l) if (p.Own == null && p.Kind.StartsWith("livre") && free++ < 3 && !stop()) { say(Lang.T("Recortando a peça: ") + p.Name); try { p.Own = Rim(Artist.Ask(Free, "O desenho é: " + what + "\nA peça é: " + p.Name + ", " + (p.W > p.H * 1.3 ? "mais larga do que alta" : p.H > p.W * 1.3 ? "mais alta do que larga" : "quase tão alta quanto larga"), null, 260)); } catch (AiError) { } } } // without an answer it is an oval, that is better than a hole
        internal const string Again = "\n\nA imagem mostra como ficou de verdade. Olhe a imagem: o que falta, o que está grande ou pequeno demais, o que está fora do lugar? Escreva de novo só as linhas erradas, inteiras e com o mesmo nome, e as peças que faltam. Para tirar uma peça: nome | fora. Se está bom, responda: bom";
    }
}
