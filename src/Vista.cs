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
        // ---- furniture
        static Artist.Shape Flat(Artist.Shape like, string id, Color c, params PointF[] q) { Artist.Shape s = like.Twin_(); s.Id = id; s.Nick = null; s.On = like.Id; s.Back = null; s.Deep = 0; s.Casts = false; s.Round = 0; s.Grain = null; s.Fill = c; s.Lines.Add(q); s.Closed.Add(true); return s; }
        static Artist.Shape Seam(Artist.Shape like, string id, Color c, float w, params PointF[] q) { Artist.Shape s = Flat(like, id, Color.Empty, q); s.Closed[0] = false; s.Ink = c; s.Width = w; return s; }
        /// A sofa is not a block: who draws gives one box with that name, and here it gets its back, its arms, its cushions and its feet, each one in the same perspective. The same for a bed, a wardrobe, a chest of drawers and a bookcase. One that came with its parts drawn is left as it is.
        internal static void Furnish(List<Artist.Shape> l)
        {
            foreach (Artist.Shape box in l.FindAll(delegate(Artist.Shape s) { return s.Deep > 0 && s.Id != null && !s.Fill.IsEmpty; }))
            {
                Match m = Regex.Match(box.Id, @"^(?:(sofa|couch|poltrona|armchair)|(cama|bed)|(armario|guarda.?roupa|roupeiro|wardrobe|geladeira|fridge)|(comoda|gaveteiro|criado.?mudo|dresser)|(estante|prateleira|bookcase|bookshelf|livreiro))(?: \w+)?$"); if (!m.Success) continue; string id = box.Id; if (l.Exists(delegate(Artist.Shape s) { return s != box && (s.Id != null && s.Id.StartsWith(id + " ") && !Regex.IsMatch(s.Id, " (?:lado|tampa|fundo)$") || s.Id != null && Regex.IsMatch(s.Id, @"\b(?:encosto|assento|bracos?|cabeceira|colchao|portas?|gavetas?|livros?|prateleiras?|puxador\w*)\b") && s.On == id); })) continue;
                RectangleF b = Anatomy.Box(box); float x = b.X, y = b.Y, w = b.Width, h = b.Height, d = box.Deep; PointF to = box.Vanish; if (w < 40 || h < 30) continue; Func<float, float, float, PointF> at = delegate(float px, float py, float t) { return new PointF(px + (to.X - px) * d * t, py + (to.Y - py) * d * t); }; Color c = box.Fill, dark = Anatomy.Mix(c, Color.FromArgb(24, 22, 60), .34f), lit = Anatomy.Mix(c, Color.FromArgb(255, 246, 214), .26f), soft = Anatomy.Mix(c, Color.FromArgb(255, 246, 214), .1f); float line = Math.Max(4, Math.Min(w, h) * .022f); List<Artist.Shape> o = new List<Artist.Shape>(), after = new List<Artist.Shape>(); bool seat = m.Groups[1].Success, bed = m.Groups[2].Success;
                Action<string, float, float, float, float, float, float> block = delegate(string name, float bx, float by, float bw, float bh, float t0, float t1) { PointF p = at(bx, by, t0), q = at(bx + bw, by + bh, t0); Artist.Shape f = box.Twin_(); f.Id = id + " " + name; f.Nick = null; f.On = id; f.Back = null; f.Casts = false; f.Round = 0; float rest = (t1 - t0) * d / Math.Max(.05f, 1 - t0 * d); foreach (Artist.Shape s in Solid(f, p.X, p.Y, q.X - p.X, q.Y - p.Y, rest * 100, to)) { s.Deep = 0; if (s != f) s.On = id; s.Back = null; o.Add(s); } };
                if (seat)
                {
                    float foot = h * .08f, arm = Math.Min(w * .2f, Math.Max(w * .09f, h * .26f)), low = y + h * .5f, floor = y + h - foot, in0 = x + arm * .8f, in1 = x + w - arm * .8f; int n = Regex.IsMatch(id, "^(?:poltrona|armchair)") || w < h * 1.5f ? 1 : w > h * 2.7f ? 3 : 2; Color wood = Color.FromArgb(74, 48, 34); foreach (float fx in new float[] { x + arm * .3f, x + w - arm * .3f - foot }) after.Add(Flat(box, id + " pe", wood, at(fx, floor - 2, 0), at(fx + foot, floor - 2, 0), at(fx + foot * .8f, y + h, 0), at(fx + foot * .2f, y + h, 0)));
                    block("encosto", in0 - arm * .3f, y, in1 - in0 + arm * .6f, h * .8f, .62f, 1); for (int i = 1; i < n; i++) { float sx = in0 + (in1 - in0) * i / n; o.Add(Seam(box, id + " costura", dark, line, at(sx, y + h * .06f, .62f), at(sx, low, .62f))); } o.Add(Flat(box, id + " almofadas", lit, at(in0, low, 0), at(in1, low, 0), at(in1, low, .62f), at(in0, low, .62f))); o.Add(Seam(box, id + " dobra", dark, line, at(in0, low, .62f), at(in1, low, .62f)));
                    box.Lines.Clear(); box.Lines.Add(new PointF[] { new PointF(in0, low), new PointF(in1, low), new PointF(in1, floor), new PointF(in0, floor) }); o.Add(box); float cushion = low + (floor - low) * .46f; o.Add(Flat(box, id + " frente das almofadas", soft, new PointF(in0, low), new PointF(in1, low), new PointF(in1, cushion), new PointF(in0, cushion))); for (int i = 1; i < n; i++) { float sx = in0 + (in1 - in0) * i / n; o.Add(Seam(box, id + " costura", dark, line, at(sx, low, .6f), at(sx, low, 0), new PointF(sx, cushion))); } o.Add(Seam(box, id + " costura", dark, line, new PointF(in0, cushion), new PointF(in1, cushion))); bool rightFirst = to.X < x + w / 2; for (int i = 0; i < 2; i++) { bool r = (i == 0) == rightFirst; block(r ? "braco direito" : "braco esquerdo", r ? x + w - arm : x, y + h * .24f, arm, floor - y - h * .24f, 0, .95f); }
                    PointF rest_ = at(0, low, .34f); foreach (Artist.Shape s in l) { if (s.On != id || s.Fill.IsEmpty || o.Contains(s) || s.Id != null && Regex.IsMatch(s.Id, "^" + Regex.Escape(id) + " (?:lado|tampa|fundo)$")) continue; RectangleF r = Anatomy.Box(s); if (r.Width > w * .6f || r.Bottom < y || r.Y > y + h) continue; float dx = Math.Max(in0 + 4 - r.X, Math.Min(0, in1 - 4 - r.Right)); Anatomy.Shift(l, s, dx, rest_.Y - r.Bottom); } /* what is on a sofa is on the seat, and not stuck to the front */
                }
                else if (bed)
                {
                    Color sheet = Color.FromArgb(246, 242, 232), wood = Color.FromArgb(122, 78, 46); float top = y + h * .22f, foot = h * .16f; o.Add(Flat(box, id + " cabeceira", wood, at(x - w * .02f, y - h * .55f, 1), at(x + w * 1.02f, y - h * .55f, 1), at(x + w * 1.02f, y + h, 1), at(x - w * .02f, y + h, 1))); block("base", x, y + h * .5f, w, h * .5f - foot, 0, 1); o[o.Count - 1].Fill = wood; block("colchao", x, top, w, h * .32f, 0, 1); for (int i = o.Count - 1; i > 0 && o[i].Id.StartsWith(id + " colchao"); i--) o[i].Fill = o[i].Id.EndsWith(" lado") ? Anatomy.Mix(sheet, Color.FromArgb(60, 60, 110), .2f) : sheet;
                    for (int i = 0; i < 2; i++) { float px = x + w * (.08f + .45f * i), pw = w * .39f; after.Add(Flat(box, id + " travesseiro", Color.White, at(px, top - h * .03f, .72f), at(px + pw, top - h * .03f, .72f), at(px + pw, top - h * .22f, .93f), at(px, top - h * .22f, .93f))); after[after.Count - 1].Ink = Color.FromArgb(196, 196, 214); after[after.Count - 1].Width = line; }
                    box.Lines.Clear(); box.Lines.Add(new PointF[] { at(x, top, .62f), at(x + w, top, .62f), at(x + w, top, 0), new PointF(x + w, y + h * .66f), new PointF(x, y + h * .66f), at(x, top, 0) }); o.Add(box); o.Add(Flat(box, id + " dobra", lit, at(x, top, .62f), at(x + w, top, .62f), at(x + w, top, .5f), at(x, top, .5f))); o.Add(Seam(box, id + " costura", dark, line, new PointF(x, top), new PointF(x + w, top))); if (to.X > x + w + 1 || to.X < x - 1) { float s = to.X > x + w ? x + w : x; o.Add(Flat(box, id + " lateral", dark, at(s, top, 0), at(s, top, .62f), at(s, y + h * .66f, .62f), at(s, y + h * .66f, 0))); } foreach (float fx in new float[] { x, x + w - foot }) after.Add(Flat(box, id + " pe", wood, new PointF(fx, y + h - foot - 1), new PointF(fx + foot, y + h - foot - 1), new PointF(fx + foot, y + h), new PointF(fx, y + h)));
                }
                else
                {
                    if (l.Exists(delegate(Artist.Shape s) { return s.On == id && !Regex.IsMatch(s.Id ?? "", " (?:lado|tampa|fundo)$") && Anatomy.Within(s, box) > .7; })) continue; Color metal = Color.FromArgb(232, 214, 168); Action<string, float, float, float, float, Color> rect = delegate(string name, float rx, float ry, float rw, float rh, Color k) { o.Add(Flat(box, id + " " + name, k, new PointF(rx, ry), new PointF(rx + rw, ry), new PointF(rx + rw, ry + rh), new PointF(rx, ry + rh))); }; o.Add(box); float g = Math.Min(w, h) * .05f;
                    if (m.Groups[3].Success) { bool cold = Regex.IsMatch(id, "geladeira|fridge"); if (cold) { o.Add(Seam(box, id + " vao", dark, line, new PointF(x, y + h * .32f), new PointF(x + w, y + h * .32f))); rect("puxador", x + w * .12f, y + h * .12f, g, h * .14f, dark); rect("puxador", x + w * .12f, y + h * .38f, g, h * .22f, dark); } else { int n = w > h * .8f ? 3 : 2; for (int i = 0; i < n; i++) { float dw = (w - g * (n + 1)) / n, dx = x + g + i * (dw + g); rect("porta", dx, y + g, dw, h - 2.4f * g, soft); rect("puxador", i < n / 2 || n == 3 && i == 1 ? dx + dw - g * 1.4f : dx + g * .6f, y + h * .46f, g * .8f, h * .09f, metal); } } }
                    else if (m.Groups[4].Success) { int n = h > w * 1.1f ? 4 : h > w * .5f ? 3 : 2; for (int i = 0; i < n; i++) { float dh = (h - g * (n + 1)) / n, dy = y + g + i * (dh + g); rect("gaveta", x + g, dy, w - 2 * g, dh, soft); rect("puxador", x + w / 2 - w * .07f, dy + dh * .42f, w * .14f, Math.Max(5, dh * .14f), metal); } }
                    else { int n = Math.Max(2, Math.Min(5, (int)Math.Round(h / Math.Max(60, w * .34f)))); Color[] covers = { Color.FromArgb(192, 74, 58), Color.FromArgb(58, 110, 140), Color.FromArgb(226, 178, 74), Color.FromArgb(82, 134, 92), Color.FromArgb(120, 84, 140) }; for (int i = 0; i < n; i++) { float dh = (h - g * (n + 1)) / n, dy = y + g + i * (dh + g); rect("vao", x + g, dy, w - 2 * g, dh, dark); float px = x + g * 1.6f; for (int j = 0; px < x + w - g * 2; j++) { int luck = (i * 7 + j * 5 + i * j) % 11; float bw = Math.Max(9, w * (.05f + .012f * (luck % 4))); if (luck == 3 || luck == 9) { px += bw * 1.7f; continue; } if (px + bw > x + w - g * 1.4f) break; float bh = dh * (.62f + .06f * (luck % 5)); rect("livro", px, dy + dh - bh, bw - 2, bh, covers[(i * 2 + j) % covers.Length]); px += bw; } } }
                }
                foreach (Artist.Shape s in o) { if (s == box) break; s.Back = id; } /* what comes before the front is behind it, and stays there */ int spot = l.IndexOf(box); if (seat || bed) { List<Artist.Shape> old = l.FindAll(delegate(Artist.Shape s) { return s.Id == id + " lado" || s.Id == id + " tampa" || s.Id == id + " fundo"; }); foreach (Artist.Shape s in old) { spot = Math.Min(spot, l.IndexOf(s)); l.Remove(s); } spot = Math.Min(spot, l.IndexOf(box)); } l.Remove(box); if (seat) { o.InsertRange(0, after); } else o.AddRange(after); l.InsertRange(spot, o); box.Deep = seat || bed ? 0 : box.Deep;
            }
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
