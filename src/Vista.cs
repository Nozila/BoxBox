using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The place where the drawing happens: how far each thing is, where the lines meet, where the sun is and where each shadow falls. An AI says "it is far"
    /// or "this box is deep"; the numbers of the perspective are for the program to work out.
    internal static class Vista
    {
        /// What nobody expects to be touching anything.
        static readonly Regex floats = new Regex(@"\b(?:sol|lua|nuvem|nuvens|estrelas?|planetas?|cometa|passaros?|passarinhos?|gaivotas?|aviao|avioes|balao|baloes|pipa|borboletas?|abelhas?|vagalumes?|bolhas?|flocos?|gotas?|arco iris|raio|raios|fumaca|nota musical|coracao|coracoes|sun|moon|clouds?|stars?|birds?|plane|balloons?|kite|butterfl(?:y|ies)|bubbles?|snowflakes?)\b");
        internal static bool Floats(string name) { string s = Talk.Plain(name ?? ""); return floats.IsMatch(s) && !Regex.IsMatch(s, @"\b(?:brinco|colar|estampa|desenho d|olhos?|camisa)\b"); }
        /// The sky and the floor go from side to side: they are where things are, and not something that has a left and a right.
        internal static bool Scene(Artist.Shape s, SizeF sheet) { RectangleF b = Anatomy.Box(s); return !s.Fill.IsEmpty && b.Width >= sheet.Width * .9f && b.X <= sheet.Width * .05f && (b.Y <= sheet.Height * .05f || b.Bottom >= sheet.Height * .95f); }
        /// "500 300", where the lines that go away meet. In the middle, a little above the center, when nothing is said.
        internal static PointF Vanish(string said, SizeF sheet) { Match m = Regex.Match(said ?? "", @"^\s*(-?\d+(?:\.\d+)?)[\s,]+(-?\d+(?:\.\d+)?)\s*$"); return m.Success ? new PointF(float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) : new PointF(sheet.Width / 2, sheet.Height * .42f); }
        /// A box: it is given by its front, and the faces that go away from who looks are found here. The front comes last, that is what is nearest.
        internal static List<Artist.Shape> Solid(Artist.Shape front, float x, float y, float w, float h, float deep, PointF to)
        {
            deep = Math.Max(4, Math.Min(85, deep)) / 100; front.Deep = deep; front.Vanish = to; if (front.Id == null) front.Id = "caixa " + x.ToString("0") + " " + y.ToString("0"); List<Artist.Shape> o = new List<Artist.Shape>(); PointF a = new PointF(x, y), b = new PointF(x + w, y), c = new PointF(x + w, y + h), d = new PointF(x, y + h); Func<PointF, PointF> far = delegate(PointF p) { return new PointF(p.X + (to.X - p.X) * deep, p.Y + (to.Y - p.Y) * deep); };
            Action<string, float, PointF[]> face = delegate(string name, float k, PointF[] q) { Artist.Shape s = front.Twin_(); s.Id = front.Id + " " + name; s.On = s.Back = front.Id; s.Round = 0; s.Casts = false; s.Fill = k > 0 ? Anatomy.Mix(front.Fill, Color.FromArgb(255, 246, 214), k) : Anatomy.Mix(front.Fill, Color.FromArgb(24, 22, 60), -k); if (name == "lado" && s.Grain == "tabuas") s.Grain = null; s.Lines.Add(q); s.Closed.Add(true); o.Add(s); };
            bool left = front.Light.X < 0; if (to.X > x + w + 1) face("lado", left ? -.3f : .16f, new PointF[] { b, far(b), far(c), c }); else if (to.X < x - 1) face("lado", left ? .16f : -.3f, new PointF[] { a, far(a), far(d), d }); if (to.Y < y - 1) face("tampa", .26f, new PointF[] { a, b, far(b), far(a) }); else if (to.Y > y + h + 1) face("fundo", -.38f, new PointF[] { d, c, far(c), far(d) });
            foreach (Artist.Shape s in o) s.Deep = 0; front.Lines.Add(new PointF[] { a, b, c, d }); front.Closed.Add(true); o.Add(front); return o;
        }
        /// A roof on a box goes back as far as the box does, and hides its lid.
        internal static void Roofs(List<Artist.Shape> l)
        {
            foreach (Artist.Shape box in l.FindAll(delegate(Artist.Shape s) { return s.Deep > 0 && s.Id != null; }))
            {
                RectangleF b = Anatomy.Box(box); Artist.Shape roof = l.Find(delegate(Artist.Shape s) { if (s.On != box.Id || s.Fill.IsEmpty || s.Id == box.Id + " tampa") return false; RectangleF r = Anatomy.Box(s); return r.Width >= b.Width * .92f && r.Y < b.Y - b.Height * .1f && Math.Abs(r.Bottom - b.Y) < b.Height * .2f; }); if (roof == null) continue; l.RemoveAll(delegate(Artist.Shape s) { return s.Id == box.Id + " tampa"; }); if (roof.Id == null) roof.Id = "telhado de " + box.Id; if (roof.Lines.Count != 1 || l.Exists(delegate(Artist.Shape s) { return s != roof && s.Id != null && s.Id.StartsWith(roof.Id + " "); })) continue; /* it drew the other side by itself */
                float k = box.Deep; PointF to = box.Vanish; List<PointF> all = new List<PointF>(roof.Lines[0]); foreach (PointF p in roof.Lines[0]) all.Add(new PointF(p.X + (to.X - p.X) * k, p.Y + (to.Y - p.Y) * k)); Artist.Shape side = roof.Twin_(); side.Id = roof.Id + " lado"; side.On = side.Back = roof.Id; side.Round = 0; side.Grain = null; side.Casts = false; side.Fill = Anatomy.Mix(roof.Fill, Color.FromArgb(24, 22, 60), .28f); side.Lines.Add(Hull(all)); side.Closed.Add(true); l.Insert(l.IndexOf(roof), side);
            }
        }
        /// The string around all the nails.
        internal static PointF[] Hull(List<PointF> p) { p = new List<PointF>(p); p.Sort(delegate(PointF a, PointF b) { return a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y); }); List<PointF> o = new List<PointF>(); for (int pass = 0; pass < 2; pass++) { int from = o.Count; foreach (PointF q in p) { while (o.Count >= from + 2) { PointF a = o[o.Count - 2], b = o[o.Count - 1]; if (((double)b.X - a.X) * (q.Y - a.Y) - ((double)b.Y - a.Y) * (q.X - a.X) > 0) break; o.RemoveAt(o.Count - 1); } o.Add(q); } o.RemoveAt(o.Count - 1); p.Reverse(); } return o.ToArray(); }
        /// "5 -90 -30 0.8": the same thing again and again, each time that far from the last one and that much smaller. A row of trees or of windows is asked for once, and what is on it goes along.
        internal static void Repeat(List<Artist.Shape> l, int most)
        {
            foreach (Artist.Shape s in new List<Artist.Shape>(l))
            {
                if (s.Again == null) continue; float[] v = s.Again; s.Again = null; int n = Math.Max(1, Math.Min(12, (int)v[0])); float k = Math.Max(.4f, Math.Min(1.6f, v[3])); List<Artist.Shape> all = Anatomy.Kin(l, s); all.Sort(delegate(Artist.Shape a, Artist.Shape b) { return l.IndexOf(a).CompareTo(l.IndexOf(b)); }); RectangleF box = Anatomy.Box(s); foreach (Artist.Shape x in all) box = RectangleF.Union(box, Anatomy.Box(x)); PointF foot = new PointF(box.X + box.Width / 2, box.Bottom); int back = l.IndexOf(all[0]), front = l.IndexOf(all[all.Count - 1]) + 1; float dx = 0, dy = 0, size = 1;
                for (int i = 2; i <= n && l.Count + all.Count <= most; i++)
                {
                    dx += v[1] * size; dy += v[2] * size; size *= k; float mx = dx, my = dy, z = size; List<Artist.Shape> copy = all.ConvertAll<Artist.Shape>(delegate(Artist.Shape x) { Artist.Shape c = Anatomy.Copy(x, delegate(PointF p) { return new PointF(foot.X + mx + (p.X - foot.X) * z, foot.Y + my + (p.Y - foot.Y) * z); }); c.Id = x.Id == null ? null : x.Id + " " + i; c.Width = x.Ink.IsEmpty ? x.Width : Math.Max(3, x.Width * z); if (c.On != null && all.Exists(delegate(Artist.Shape q) { return q.Id == c.On; })) c.On += " " + i; if (c.Back != null && all.Exists(delegate(Artist.Shape q) { return q.Id == c.Back; })) c.Back += " " + i; c.Nick = x.Nick ?? x.Id; return c; }); if (k < .999f) l.InsertRange(back, copy); else { l.InsertRange(front, copy); front += copy.Count; }
                }
            }
        }
        /// The sun that is in the drawing is the light of the drawing. null when there is none.
        internal static PointF? Sun(List<Artist.Shape> l, SizeF sheet)
        {
            Artist.Shape sun = l.Find(delegate(Artist.Shape s) { return s.Id != null && Regex.IsMatch(s.Id, @"^(?:(?:o|a) )?(?:sol|lua|sun|moon)\b") && !Regex.IsMatch(s.Id, @"\b(?:reflexo|raios?|brilho)\b") && Anatomy.Middle(s).Y < sheet.Height * .6f && s.On == null; }); if (sun == null) return null; double x = 0, y = 0, all = 0; foreach (Artist.Shape s in l) { if (s == sun || Scene(s, sheet) || s.On == sun.Id || Floats(s.Id)) continue; double a = Anatomy.Area(s); PointF m = Anatomy.Middle(s); x += m.X * a; y += m.Y * a; all += a; } if (all < 1) return null; PointF at = Anatomy.Middle(sun); double dx = at.X - x / all, dy = Math.Min(-sheet.Height * .12, at.Y - y / all), n = Math.Sqrt(dx * dx + dy * dy); return new PointF((float)(dx / n), (float)(dy / n));
        }
        /// What is far takes the color of the air: "longe" and "meio".
        internal static void Air(List<Artist.Shape> l, SizeF sheet)
        {
            Artist.Shape sky = l.Find(delegate(Artist.Shape s) { return Scene(s, sheet) && Anatomy.Box(s).Y <= sheet.Height * .05f; }); if (sky == null) return; Color air = sky.Blend.IsEmpty ? sky.Fill : Anatomy.Mix(sky.Fill, sky.Blend, .7f); foreach (Artist.Shape s in l) { float k = s.Far == 2 ? .46f : s.Far == 1 ? .24f : 0; if (k == 0) continue; s.Far = 0; if (!s.Fill.IsEmpty) s.Fill = Anatomy.Mix(s.Fill, air, k); if (!s.Blend.IsEmpty) s.Blend = Anatomy.Mix(s.Blend, air, k); if (!s.Ink.IsEmpty) s.Ink = Anatomy.Mix(s.Ink, air, k); }
        }
        /// The shadow of what stands, with its own shape, lying on the floor on the side away from the light. null when there is no room for it to lie down.
        internal static Artist.Shape Lying(List<Artist.Shape> kin, float ground, PointF light, SizeF sheet, Color ink)
        {
            float top = ground; foreach (Artist.Shape s in kin) top = Math.Min(top, Anatomy.Box(s).Y); float high = ground - top, lean = Math.Max(-1.05f, Math.Min(1.05f, -light.X / Math.Max(.35f, Math.Abs(light.Y)) * .75f)), flat = Math.Min(.26f, (sheet.Height - ground - 3) * .92f / Math.Max(1, high)); if (high < 20 || flat < .07f) return null; Artist.Shape o = new Artist.Shape { Fill = ink, Light = light };
            foreach (Artist.Shape s in kin)
            {
                if (s.Tone != null || s.Text != null) continue; List<PointF[]> rims = new List<PointF[]>(); if (!s.Fill.IsEmpty) rims.AddRange(s.Lines); else if (s.Width >= 5) using (GraphicsPath p = new GraphicsPath()) { foreach (PointF[] w in s.Lines) { p.StartFigure(); p.AddLines(w); } using (Pen pen = new Pen(Color.Black, s.Width)) p.Widen(pen, null, .8f); PointF[] q = p.PathPoints; byte[] t = p.PathTypes; List<PointF> now = new List<PointF>(); for (int i = 0; i <= q.Length; i++) { if (i == q.Length || (t[i] & 7) == 0) { if (now.Count > 2) rims.Add(now.ToArray()); now = new List<PointF>(); if (i == q.Length) break; } now.Add(q[i]); } }
                foreach (PointF[] w in rims) { PointF[] q = Array.ConvertAll<PointF, PointF>(w, delegate(PointF p) { float up = ground - p.Y; return new PointF(p.X + up * lean, ground + up * flat); }); if (Anatomy.Turned(q) < 0) Array.Reverse(q); /* all the same way around, or two that cross would leave a hole */ o.Lines.Add(q); o.Closed.Add(true); }
            }
            return o.Lines.Count == 0 ? null : o;
        }
    }
}
