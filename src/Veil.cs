using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Nothing stays over letters, eyes or a mouth, unless it was asked for or is made for that, like glasses. Whoever says where a thing goes may be wrong, so it is measured here:
    /// what covers them goes to the nearest free place, and when there is none it gets smaller. What is worn on a head goes up on it, hair is cut above the eyes.
    internal static class Veil
    {
        /// The request being drawn, in the words of the person.
        internal static string Asked;
        const string Eye_ = @"^(?:olh(?:o|os|inho|inhos)|pupilas?|iris|eyes?|pupils?)\b", Mouth_ = @"^(?:bocas?|boquinha|labios?|sorrisos?|mouth|lips?|smile)\b";
        static readonly Regex eye = new Regex(Eye_), mouth = new Regex(Mouth_), hair = new Regex(@"\b(?:franj\w*|cabel\w*|mechas?|topete|peruca|juba|crina|hair|fringe|bangs|wig|mane)\b"), worn = new Regex(@"\b(?:chapeu\w*|cartola|bone|gorro|touca|boina|coroa|tiara|capuz|laco|lacinho|faixa|quepe|sombrero|turbante|hat|cap|crown|beanie|bow|helmet|capacete)\b"),
            meant = new Regex(@"\b(?:oculos|lentes?|mascara\w*|vendas?|vendad\w*|tapa ?olho|viseira|visor|elmo|lupa|binoculos?|monoculo|snorkel|glasses|sunglasses|goggles|mask|blindfold|patch|visor|palpebras?|cilios?|sobrancelhas?|lagrimas?|remela|brilhos?|eyelids?|lash\w*|brows?|eyebrows?|tears?)\b"),
            mouths = new Regex(@"\b(?:bigodes?|barba|cavanhaque|chupeta|cachimbo|cigarro|charuto|canudo|linguas?|dentes?|presas?|flauta|apito|gaita|trompete|microfone|nariz|focinho|bico|bochechas?|batom|mustache|moustache|beard|pipe|straw|tongue|teeth|tooth|nose|snout|beak|cheeks?)\b"), limb = new Regex(@"\b(?:bracos?|maos?|patas?|patinhas?|pernas?|dedos?|arms?|hands?|paws?|legs?|fingers?)\b"),
            cover = new Regex(@"\b(?:cobr\w*|tap\w*|escond\w*|na frente d\w*|por cima d\w*|em cima d\w*|sobre|cover\w*|hid\w*|over|in front of)\b.{0,24}\b(?:olh\w*|boca|rosto|cara|letr\w*|texto|nome|palavra|escrit\w*|eyes?|mouth|face|letters?|text|words?)\b");
        /// One thing that must be seen, and the dots of the sheet where it is.
        sealed class Seen { public Artist.Shape What; public List<int> At = new List<int>(); public RectangleF Box; public bool Word, Lips; }
        sealed class Net
        {
            public int W, H; public float K; internal Net(SizeF z) { K = Math.Max(z.Width, z.Height) / 200; W = Math.Max(4, (int)Math.Ceiling(z.Width / K)); H = Math.Max(4, (int)Math.Ceiling(z.Height / K)); }
            /// The dots a shape covers: its inside, and its line.
            internal void Put(Artist.Shape s, bool[] m)
            {
                RectangleF b = Anatomy.Box(s); if (!s.Fill.IsEmpty && s.Fill.A > 140) for (int y = Math.Max(0, (int)(b.Y / K)); y < H && y * K <= b.Bottom; y++) for (int x = Math.Max(0, (int)(b.X / K)); x < W && x * K <= b.Right; x++) if (!m[y * W + x] && Anatomy.Inside(s, new PointF((x + .5f) * K, (y + .5f) * K))) m[y * W + x] = true;
                if (s.Ink.IsEmpty) return; int r = (int)Math.Round(Math.Max(0, s.Width / 2 / K - .5f)); foreach (PointF p in Anatomy.Rim(s, 400)) { int cx = (int)Math.Floor(p.X / K), cy = (int)Math.Floor(p.Y / K); for (int y = cy - r; y <= cy + r; y++) for (int x = cx - r; x <= cx + r; x++) if (x >= 0 && y >= 0 && x < W && y < H) m[y * W + x] = true; }
            }
            internal bool[] Of(List<Artist.Shape> l) { bool[] m = new bool[W * H]; foreach (Artist.Shape s in l) if (s.Of == null) Put(s, m); return m; }
            internal List<int> On(bool[] m) { List<int> o = new List<int>(); for (int i = 0; i < m.Length; i++) if (m[i]) o.Add(i); return o; }
        }
        static Artist.Shape Up(List<Artist.Shape> l, Artist.Shape s) { return string.IsNullOrEmpty(s.On) ? null : l.Find(delegate(Artist.Shape x) { return x != s && x.Id == s.On; }); }
        static List<Artist.Shape> Line(List<Artist.Shape> l, Artist.Shape s) { List<Artist.Shape> o = new List<Artist.Shape>(); while (s != null && !o.Contains(s) && o.Count < 12) { o.Add(s); s = Up(l, s); } return o; }
        static string Name(Artist.Shape s) { return Talk.Plain((s.Id ?? "") + " " + (s.Nick ?? "")).Trim(); }
        static bool Is(Regex r, Artist.Shape s) { return s.Id != null && r.IsMatch(Talk.Plain(s.Id)) || s.Nick != null && r.IsMatch(Talk.Plain(s.Nick)); }
        static List<Seen> Look(List<Artist.Shape> l, Net n)
        {
            List<Seen> o = new List<Seen>(); foreach (Artist.Shape s in l)
            {
                if (s.Of != null || s.Lines.Count == 0) continue; bool word = s.Text != null, lips = Is(mouth, s); if (!word && !lips && !Is(eye, s)) continue; Seen e = new Seen { What = s, Word = word, Lips = lips, Box = Anatomy.Box(s) }; bool[] m = new bool[n.W * n.H]; if (word) { RectangleF b = e.Box; for (int y = Math.Max(0, (int)(b.Y / n.K)); y < n.H && y * n.K < b.Bottom; y++) for (int x = Math.Max(0, (int)(b.X / n.K)); x < n.W && x * n.K < b.Right; x++) m[y * n.W + x] = true; } else n.Put(s, m); e.At = n.On(m); if (e.At.Count > 0) o.Add(e);
            }
            return o;
        }
        /// only: the pieces that may move; null is all of them. field: where they may be.
        internal static void Lift(List<Artist.Shape> l, SizeF sheet, RectangleF field, List<Artist.Shape> only, string asked, List<string> notes)
        {
            if (l.Count < 2 || asked != null && cover.IsMatch(Talk.Plain(asked))) return; Net n = new Net(sheet); List<Artist.Shape> done = new List<Artist.Shape>(); for (int pass = 0; pass < 12; pass++)
            {
                List<Seen> all = Look(l, n); if (all.Count == 0) return; Artist.Shape root = null; List<Seen> hit = new List<Seen>(); for (int j = 1; j < l.Count && root == null; j++)
                {
                    Artist.Shape s = l[j]; if (s.Of != null || s.Tone != null || s.Text != null || s.Fill.IsEmpty && s.Width < n.K || Vista.Scene(s, sheet)) continue; bool[] m = null; foreach (Seen e in all)
                    {
                        if (l.IndexOf(e.What) > j || !Anatomy.Box(s).IntersectsWith(e.Box)) continue; List<Artist.Shape> face = Line(l, e.What), way = Line(l, s); if (face.Contains(s) || way.Exists(delegate(Artist.Shape x) { return all.Exists(delegate(Seen q) { return q.What == x; }); })) continue; Artist.Shape r = s; List<Artist.Shape> own = new List<Artist.Shape> { s }; foreach (Artist.Shape p in way) { if (p == s) continue; if (face.Contains(p) || Vista.Scene(p, sheet) || l.IndexOf(p) < l.IndexOf(e.What) && Anatomy.Box(p).Contains(e.Box)) break; r = p; own.Add(p); }
                        if (done.Contains(r) || r.Free && only == null || only != null && !only.Contains(r)) continue; if (own.Exists(delegate(Artist.Shape x) { return !e.Word && (Is(meant, x) || Is(limb, x) || e.Lips && Is(mouths, x)) || x.Id != null && face.Exists(delegate(Artist.Shape f) { return f.Back == x.Id; }); })) continue;
                        Artist.Shape on = Up(l, r); if (!e.Word && r == s && on != null && face.Contains(on) && (r.Id == null && Anatomy.Area(r) < 3 * Anatomy.Area(e.What) || Math.Abs(r.Fill.R - on.Fill.R) + Math.Abs(r.Fill.G - on.Fill.G) + Math.Abs(r.Fill.B - on.Fill.B) < 60)) continue; /* an eyelid, a cheek: part of the same face */
                        if (m == null) { m = new bool[n.W * n.H]; n.Put(s, m); } int over = 0; foreach (int i in e.At) if (m[i]) over++; if (over <= e.At.Count * (e.Word ? .015 : .12)) continue; if (root == null) root = r; if (r == root) hit.Add(e);
                    }
                }
                if (root == null) return; done.Add(root); if (!Away(l, n, root, all, hit, field, sheet)) { Seen word = hit.Find(delegate(Seen e) { return e.Word; }); if (word != null) { List<Artist.Shape> kin = Anatomy.Kin(l, root); int last = 0; foreach (Artist.Shape k in kin) last = Math.Max(last, l.IndexOf(k)); foreach (Seen e in hit) if (e.Word && !kin.Contains(e.What)) { l.Remove(e.What); l.Insert(last, e.What); } } /* no place for both: the letters go over it */ else if (notes != null && root.Tag > 0) notes.Add("a forma " + root.Tag + " tapa os olhos ou a boca"); }
            }
        }
        static bool Away(List<Artist.Shape> l, Net n, Artist.Shape root, List<Seen> all, List<Seen> hit, RectangleF field, SizeF sheet)
        {
            List<Artist.Shape> kin = Anatomy.Kin(l, root), face = Line(l, hit[0].What); kin.RemoveAll(delegate(Artist.Shape s) { return face.Contains(s); }); bool word = hit.Exists(delegate(Seen e) { return e.Word; }); if (!word && Is(hair, root)) { Cut(l, kin, hit, n.K); return true; }
            bool[] keep = new bool[n.W * n.H]; foreach (Seen e in all) { if (kin.Contains(e.What) || e.Lips && Is(mouths, root)) continue; foreach (int i in e.At) for (int y = -1; y < 2; y++) for (int x = -1; x < 2; x++) { int u = i % n.W + x, v = i / n.W + y; if (u >= 0 && v >= 0 && u < n.W && v < n.H) keep[v * n.W + u] = true; } }
            List<int> mine = n.On(n.Of(kin)); if (mine.Count == 0 || mine.Count > n.W * n.H * .3) return false; Artist.Shape on = Up(l, root); if (on != null && Vista.Scene(on, sheet)) on = null; if (!word && Is(worn, root)) on = face.Find(delegate(Artist.Shape s) { return !Is(eye, s) && !Is(mouth, s); }) ?? on; /* worn on the head that has the eyes, whatever it was said to be on */ bool tied = on != null && !word; bool[] hold = null, busy = new bool[n.W * n.H]; double held = 0; int at = l.IndexOf(root);
            if (tied) { hold = n.Of(new List<Artist.Shape> { on }); if (Share(mine, hold) == 0) hold = null; } else
            {
                Artist.Shape box = on; double least = double.MaxValue; if (box == null) for (int i = 0; i < at; i++) { Artist.Shape s = l[i]; if (kin.Contains(s) || s.Fill.IsEmpty || s.Text != null || Vista.Scene(s, sheet)) continue; double big = Anatomy.Area(s); if (big < least && big > mine.Count * n.K * n.K * 1.5 && Share(mine, n.Of(new List<Artist.Shape> { s })) > .85) { box = s; least = big; } }
                if (box != null) { hold = n.Of(new List<Artist.Shape> { box }); held = Math.Min(.985, Share(mine, hold)); } List<Artist.Shape> under = box == null ? new List<Artist.Shape>() : Line(l, box); foreach (Artist.Shape s in l) if (s.Of == null && s.Text == null && !kin.Contains(s) && !under.Contains(s) && !Vista.Scene(s, sheet) && (box == null || !Anatomy.Box(s).Contains(Anatomy.Box(box)))) n.Put(s, busy);
            }
            RectangleF b = Around(kin); bool up = tied && (Is(worn, root) || b.Y + b.Height / 2 < hit[0].Box.Y + hit[0].Box.Height / 2); double was = Share(mine, busy); foreach (float k in new float[] { 1, .85f, .72f, .6f, .5f, .4f })
            {
                PointF mid = new PointF(b.X + b.Width / 2, up ? b.Bottom : b.Y + b.Height / 2); Func<PointF, PointF> small = delegate(PointF p) { return new PointF(mid.X + (p.X - mid.X) * k, mid.Y + (p.Y - mid.Y) * k); }; List<Artist.Shape> copy = kin.ConvertAll<Artist.Shape>(delegate(Artist.Shape s) { Artist.Shape o = Anatomy.Copy(s, small); o.Width = s.Width * k; return o; }); RectangleF c = Around(copy); /* on a net with room around it, so that nothing is lost at the border */ List<int> dots = n.On(n.Of(copy)); if (dots.Count == 0) return false;
                int x0 = (int)Math.Ceiling((field.X - c.X) / n.K), x1 = (int)Math.Floor((field.Right - c.Right) / n.K), y0 = (int)Math.Ceiling((field.Y - c.Y) / n.K), y1 = (int)Math.Floor((field.Bottom - c.Bottom) / n.K); if (up) { y1 = Math.Min(0, y1); int far = (int)(b.Width * .12f / n.K); x0 = Math.Max(x0, -far); x1 = Math.Min(x1, far); } double best = double.MaxValue; int bx = 0, by = 0;
                for (int dy = y0; dy <= y1; dy++) for (int dx = x0; dx <= x1; dx++)
                {
                    double cost = dx * dx * (up ? 4 : 1) + dy * dy * (root.Casts ? 9 : 1); if (cost >= best) continue; int touch = 0, crowd = 0; bool bad = false; foreach (int i in dots) { int x = i % n.W + dx, y = i / n.W + dy; if (x < 0 || y < 0 || x >= n.W || y >= n.H) continue; int j = y * n.W + x; if (keep[j]) { bad = true; break; } if (hold != null && hold[j]) touch++; if (busy[j]) crowd++; }
                    if (bad || tied && hold != null && touch < Math.Max(2, dots.Count * .03) || !tied && hold != null && touch < dots.Count * held || crowd > dots.Count * (was + .03)) continue; best = cost; bx = dx; by = dy;
                }
                if (best == double.MaxValue) continue; foreach (Artist.Shape s in kin) { Anatomy.Bend(s, delegate(PointF p) { PointF q = small(p); return new PointF(q.X + bx * n.K, q.Y + by * n.K); }); if (!s.Ink.IsEmpty) s.Width = Math.Max(Math.Min(s.Width, 3), s.Width * k); } return true;
            }
            return false;
        }
        static double Share(List<int> dots, bool[] m) { int c = 0; foreach (int i in dots) if (m[i]) c++; return c / (double)Math.Max(1, dots.Count); }
        static RectangleF Around(List<Artist.Shape> l) { RectangleF b = Anatomy.Box(l[0]); foreach (Artist.Shape s in l) if (s.Of == null) b = RectangleF.Union(b, Anatomy.Box(s)); return b; }
        /// Hair stays on the head: only the part that falls over the eyes is cut, right above them, and at the sides it falls as it did.
        static void Cut(List<Artist.Shape> l, List<Artist.Shape> kin, List<Seen> hit, float k)
        {
            foreach (Artist.Shape s in kin)
            {
                for (int w = 0; w < s.Lines.Count; w++) { List<PointF> o = new List<PointF>(); PointF[] p = s.Lines[w]; int n = s.Closed[w] || !s.Fill.IsEmpty ? p.Length : p.Length - 1; for (int i = 0; i < n; i++) { PointF a = p[i], b = p[(i + 1) % p.Length]; double d = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); int parts = Math.Max(1, Math.Min(200, (int)(d / k))); for (int j = 0; j < parts; j++) o.Add(new PointF(a.X + (b.X - a.X) * j / parts, a.Y + (b.Y - a.Y) * j / parts)); } if (n < p.Length) o.Add(p[p.Length - 1]); s.Lines[w] = o.ToArray(); }
                Anatomy.Bend(s, delegate(PointF p) { foreach (Seen e in hit) { float off = Math.Max(0, Math.Max(e.Box.X - k - p.X, p.X - e.Box.Right - k)), most = e.Box.Y - 1.5f * k - s.Width / 2 + off * 1.6f; if (p.Y > most && off < e.Box.Height) p.Y = most; } return p; });
            }
        }
    }
}
