using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What an AI does worst in a drawing is numbers: it writes the second eye without measuring the first. Here the program measures: what is a pair
    /// becomes one, what belongs together touches, what was hidden by its own order comes forward. It knows nothing about cats or cars, only about shapes.
    internal static class Anatomy
    {
        internal sealed class Axis { public PointF At, Along, Across; public float Wide, High; /* the size of what it divides */ }
        // ---- measuring
        internal static RectangleF Box(Artist.Shape s) { float l = float.MaxValue, t = l, r = float.MinValue, b = r; foreach (PointF[] w in s.Lines) foreach (PointF q in w) { l = Math.Min(l, q.X); t = Math.Min(t, q.Y); r = Math.Max(r, q.X); b = Math.Max(b, q.Y); } return r < l ? RectangleF.Empty : RectangleF.FromLTRB(l, t, r, b); }
        internal static double Turned(PointF[] w) { double a = 0; for (int i = 0; i < w.Length; i++) { PointF p = w[i], q = w[(i + 1) % w.Length]; a += (double)p.X * q.Y - (double)q.X * p.Y; } return a / 2; }
        static bool Solid(Artist.Shape s) { return !s.Fill.IsEmpty; }
        /// What it covers of the sheet; a line covers its length by its width.
        internal static double Area(Artist.Shape s) { double a = 0; if (Solid(s)) foreach (PointF[] w in s.Lines) a += Turned(w); a = Math.Abs(a); if (a < 1) foreach (PointF[] w in s.Lines) for (int i = 1; i < w.Length; i++) a += Far(w[i - 1], w[i]) * Math.Max(1, s.Width); return a; }
        internal static PointF Middle(Artist.Shape s)
        {
            double a = 0, x = 0, y = 0; if (Solid(s)) foreach (PointF[] w in s.Lines) for (int i = 0; i < w.Length; i++) { PointF p = w[i], q = w[(i + 1) % w.Length]; double c = (double)p.X * q.Y - (double)q.X * p.Y; a += c; x += (p.X + q.X) * c; y += (p.Y + q.Y) * c; } if (Math.Abs(a) > 2) { PointF m = new PointF((float)(x / 3 / a), (float)(y / 3 / a)); if (Box(s).Contains(m)) return m; }
            double all = 0; x = y = 0; foreach (PointF[] w in s.Lines) for (int i = 1; i < w.Length; i++) { double d = Far(w[i - 1], w[i]); all += d; x += (w[i - 1].X + w[i].X) / 2 * d; y += (w[i - 1].Y + w[i].Y) / 2 * d; } RectangleF b = Box(s); return all < .01 ? new PointF(b.X + b.Width / 2, b.Y + b.Height / 2) : new PointF((float)(x / all), (float)(y / all));
        }
        static double Far(PointF a, PointF b) { double x = a.X - b.X, y = a.Y - b.Y; return Math.Sqrt(x * x + y * y); }
        /// Points along the outline, all at the same distance.
        internal static List<PointF> Rim(Artist.Shape s, int most)
        {
            double all = 0; for (int k = 0; k < s.Lines.Count; k++) { PointF[] w = s.Lines[k]; for (int i = 1; i < w.Length; i++) all += Far(w[i - 1], w[i]); if (s.Closed[k] || Solid(s)) all += Far(w[w.Length - 1], w[0]); } double step = Math.Max(all / most, .01), left = 0; List<PointF> o = new List<PointF>(); for (int k = 0; k < s.Lines.Count; k++) { PointF[] w = s.Lines[k]; int n = s.Closed[k] || Solid(s) ? w.Length : w.Length - 1; for (int i = 0; i < n && o.Count < 2 * most; i++) { PointF p = w[i], q = w[(i + 1) % w.Length]; double d = Far(p, q); while (left < d && o.Count < 2 * most) { float t = (float)(left / d); o.Add(new PointF(p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t)); left += step; } left -= d; } } if (o.Count == 0) o.Add(s.Lines[0][0]); return o;
        }
        internal static bool Inside(Artist.Shape s, PointF p)
        {
            if (!Solid(s)) return false; int turns = 0; foreach (PointF[] w in s.Lines) for (int i = 0; i < w.Length; i++) { PointF a = w[i], b = w[(i + 1) % w.Length]; if (a.Y <= p.Y == b.Y <= p.Y) continue; double side = ((double)b.X - a.X) * (p.Y - a.Y) - ((double)p.X - a.X) * (b.Y - a.Y); if (a.Y <= p.Y && side > 0) turns++; else if (a.Y > p.Y && side < 0) turns--; } return turns != 0;
        }
        internal static double Within(Artist.Shape small, Artist.Shape big) { List<PointF> r = Rim(small, 60); int n = 0; foreach (PointF p in r) if (Inside(big, p)) n++; return n / (double)r.Count; }
        /// How far one is from the other, and which way to go to touch it. 0 when they already do.
        internal static double Gap(Artist.Shape a, Artist.Shape b, out PointF way)
        {
            way = PointF.Empty; List<PointF> p = Rim(a, 160), q = Rim(b, 160); double best = double.MaxValue; foreach (PointF x in p) { if (Inside(b, x)) return 0; foreach (PointF y in q) { double d = Far(x, y); if (d < best) { best = d; way = new PointF(y.X - x.X, y.Y - x.Y); } } } foreach (PointF y in q) if (Inside(a, y)) return 0; best -= ((a.Ink.IsEmpty ? 0 : a.Width) + (b.Ink.IsEmpty ? 0 : b.Width)) / 2; return Math.Max(0, best);
        }
        static bool Alike(Color a, Color b, int most) { return a.IsEmpty == b.IsEmpty && Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= most; }

        // ---- moving
        internal static Artist.Shape Copy(Artist.Shape s, Func<PointF, PointF> to) { Artist.Shape o = s.Twin_(); foreach (PointF[] w in s.Lines) o.Lines.Add(Array.ConvertAll<PointF, PointF>(w, delegate(PointF p) { return to(p); })); o.Closed.AddRange(s.Closed); return o; }
        internal static void Bend(Artist.Shape s, Func<PointF, PointF> to) { foreach (PointF[] w in s.Lines) for (int i = 0; i < w.Length; i++) w[i] = to(w[i]); }
        static PointF Flip(PointF p, Axis a) { float d = 2 * ((p.X - a.At.X) * a.Across.X + (p.Y - a.At.Y) * a.Across.Y); return new PointF(p.X - d * a.Across.X, p.Y - d * a.Across.Y); }
        static Artist.Shape Find(List<Artist.Shape> l, string id) { if (string.IsNullOrEmpty(id)) return null; return l.Find(delegate(Artist.Shape s) { return s.Id == id; }); }
        /// What goes along when a part moves: what was said to be on it, and the details drawn inside of it.
        internal static List<Artist.Shape> Kin(List<Artist.Shape> l, Artist.Shape s)
        {
            List<Artist.Shape> o = new List<Artist.Shape> { s }; for (int i = 0; i < o.Count; i++) { Artist.Shape p = o[i]; int at = l.IndexOf(p); double big = Area(p); for (int j = 0; j < l.Count; j++) { Artist.Shape x = l[j]; if (o.Contains(x)) continue; if (x.On != null ? p.Id != null && x.On == p.Id : j > at && Solid(p) && Area(x) < big && Within(x, p) > .9) o.Add(x); } } return o;
        }
        internal static void Shift(List<Artist.Shape> l, Artist.Shape s, float x, float y) { foreach (Artist.Shape k in Kin(l, s)) Bend(k, delegate(PointF p) { return new PointF(p.X + x, p.Y + y); }); }
        static int Depth(List<Artist.Shape> l, Artist.Shape s) { int n = 0; for (Artist.Shape p = Find(l, s.On); p != null && p != s && n < 12; p = Find(l, p.On)) n++; return n; }

        // ---- the axis
        /// How different a shape is from its own reflection: 0 is the same.
        static double Uneven(List<PointF> rim, PointF at, double turn, double size) { Axis a = Line(at, turn); double sum = 0; foreach (PointF p in rim) { PointF q = Flip(p, a); double best = double.MaxValue; foreach (PointF r in rim) { double x = q.X - r.X, y = q.Y - r.Y, d = x * x + y * y; if (d < best) best = d; } sum += Math.Sqrt(best); } return sum / rim.Count / size; }
        static Axis Line(PointF at, double turn) { double f = turn * Math.PI / 180; return new Axis { At = at, Along = new PointF((float)-Math.Sin(f), (float)Math.Cos(f)), Across = new PointF((float)Math.Cos(f), (float)Math.Sin(f)) }; }
        /// The line that divides a shape into two equal sides, also when the head is tilted. odd: how far from equal they are.
        internal static Axis Of(Artist.Shape s, out double odd)
        {
            PointF at = Middle(s); List<PointF> rim = Rim(s, 90); RectangleF b = Box(s); double size = Math.Max(1, Math.Sqrt((double)b.Width * b.Width + (double)b.Height * b.Height)), turn = 0; odd = Uneven(rim, at, 0, size); if (odd > .012) for (int t = -40; t <= 40; t += 2) { double u = Uneven(rim, at, t, size); if (u < odd * .7) { odd = u; turn = t; } }
            Axis a = Line(at, turn); float l = 0, r = 0, up = 0, down = 0; foreach (PointF p in rim) { float x = (p.X - at.X) * a.Across.X + (p.Y - at.Y) * a.Across.Y, y = (p.X - at.X) * a.Along.X + (p.Y - at.Y) * a.Along.Y; l = Math.Min(l, x); r = Math.Max(r, x); up = Math.Min(up, y); down = Math.Max(down, y); } a.Wide = Math.Max(1, r - l); a.High = Math.Max(1, down - up); return a;
        }
        static float Side(PointF p, Axis a) { return (p.X - a.At.X) * a.Across.X + (p.Y - a.At.Y) * a.Across.Y; } static float Level(PointF p, Axis a) { return (p.X - a.At.X) * a.Along.X + (p.Y - a.At.Y) * a.Along.Y; }
        /// The same shape seen in a mirror? Its place and its size do not count.
        static bool Mirrored(Artist.Shape a, Artist.Shape b, Axis x)
        {
            if (!Alike(a.Fill, b.Fill, 42) || !Alike(a.Ink, b.Ink, 42) || a.Lines.Count != b.Lines.Count || a.Closed[0] != b.Closed[0]) return false; double p = Area(a), q = Area(b); if (p < 1 || q < 1 || p / q < .5 || p / q > 2) return false; Artist.Shape f = Copy(b, delegate(PointF v) { return Flip(v, x); }); RectangleF m = Box(a), n = Box(f); float wide = Math.Max(m.Width, m.Height * .12f), high = Math.Max(m.Height, m.Width * .12f), w2 = Math.Max(n.Width, n.Height * .12f), h2 = Math.Max(n.Height, n.Width * .12f); if (wide <= 0 || w2 <= 0 || wide / w2 < .55 || wide / w2 > 1.8 || high / h2 < .55 || high / h2 > 1.8) return false;
            List<PointF> r = Rim(a, 48), s = Rim(f, 48); double sum = 0; foreach (PointF u in r) { double best = double.MaxValue; foreach (PointF v in s) { double dx = (u.X - m.X - m.Width / 2) / wide - (v.X - n.X - n.Width / 2) / w2, dy = (u.Y - m.Y - m.Height / 2) / high - (v.Y - n.Y - n.Height / 2) / h2; best = Math.Min(best, dx * dx + dy * dy); } sum += Math.Sqrt(best); } return sum / r.Count < .11;
        }

        // ---- the whole check
        /// Puts the drawing right and says, in notes, what it could not decide by itself. The numbers in the notes are the ones of the list the AI sees.
        internal static List<Artist.Shape> Set(List<Artist.Shape> from, SizeF sheet, List<string> notes, bool uneven = false)
        {
            List<Artist.Shape> l = new List<Artist.Shape>(from); Vista.Furnish(l); Vista.Roofs(l); Vista.Repeat(l, 260); PointF? sun = Vista.Sun(l, sheet); if (sun != null) foreach (Artist.Shape s in l) s.Light = sun.Value; Vista.Air(l, sheet); float full = Math.Max(sheet.Width, sheet.Height); if (l.Count == 0) return l; notes = notes ?? new List<string>(); List<Artist.Shape> deep = new List<Artist.Shape>(l); Dictionary<Artist.Shape, int> level = new Dictionary<Artist.Shape, int>(); foreach (Artist.Shape s in l) level[s] = Depth(l, s); Dictionary<Artist.Shape, int> was = new Dictionary<Artist.Shape, int>(); for (int i = 0; i < l.Count; i++) was[l[i]] = i; deep.Sort(delegate(Artist.Shape a, Artist.Shape b) { return level[a] != level[b] ? level[a].CompareTo(level[b]) : was[a].CompareTo(was[b]); });
            foreach (Artist.Shape s in deep) // what was said to be on something touches it, and is not under it
            {
                Artist.Shape p = Find(l, s.On); if (p == null || p == s || level[s] > 11 || s.Text != null || s.Free) continue; PointF way; double gap = Gap(s, p, out way); if (gap > 0) { RectangleF b = Box(s); double far = Math.Max(.01, Far(way, PointF.Empty)), k = 1 + Math.Min(.06 * Math.Max(b.Width, b.Height), .02 * full) / far; Shift(l, s, (float)(way.X * k), (float)(way.Y * k)); }
                int at = l.IndexOf(s), over = l.IndexOf(p); if (s.Back == null && at < over && Within(s, p) > .6) { l.RemoveAt(at); int after = l.IndexOf(p) + 1; while (after < l.Count && was[l[after]] < was[s]) after++; l.Insert(after, s); }
            }
            foreach (Artist.Shape s in deep) { Artist.Shape f = Find(l, s.Back); if (f == null || f == s) continue; int at = l.IndexOf(s), to = l.IndexOf(f); if (at > to) { l.RemoveAt(at); l.Insert(to, s); } }
            foreach (Artist.Shape s in deep) if (s.Text != null) { Artist.Shape sign = Find(l, s.On); BoxBox.Grain.Seat(s, sign, sheet, sign == null || !deep.Exists(delegate(Artist.Shape x) { return x != s && x.Text != null && (x.On == s.On || Inside(sign, Middle(x))); })); }
            foreach (Artist.Shape s in deep) Lit(l, s);
            Dictionary<Artist.Shape, Artist.Shape> twin = new Dictionary<Artist.Shape, Artist.Shape>(); Twins(l, deep, twin); if (!uneven) Pairs(l, twin, notes, sheet); if (!uneven && l[0].Way == null) Flair.Face(l); Loose(l, twin, sheet, notes); Veil.Lift(l, sheet, new RectangleF(PointF.Empty, sheet), null, Veil.Asked, notes); Hidden(l, sheet, notes); Fit(l, sheet); Cast(l, sheet); Flair.Dress(l, sheet); return l;
        }
        /// One light for the whole drawing: a shade on the side of the light goes to the other side of what it is on.
        static void Lit(List<Artist.Shape> l, Artist.Shape s)
        {
            if (s.Tone == null) return; Artist.Shape p = Find(l, s.On); if (p == null) { int at = l.IndexOf(s); double small = double.MaxValue; for (int i = 0; i < at; i++) if (Solid(l[i]) && Area(l[i]) > Area(s) * 1.2 && Area(l[i]) < small && Inside(l[i], Middle(s))) { small = Area(l[i]); p = l[i]; } } if (p == null || p == s) return;
            Turn(p, s); PointF c = Middle(p), m; for (int i = 0; i < 9 && Within(s, p) < .97 && Area(s) < Area(p) * .5; i++) { m = Middle(s); float gx = (c.X - m.X) * .14f, gy = (c.Y - m.Y) * .14f; Bend(s, delegate(PointF q) { return new PointF(m.X + (q.X - m.X) * .97f + gx, m.Y + (q.Y - m.Y) * .97f + gy); }); } // a shine that leaks out of the pupil bites it
        }
        static void Turn(Artist.Shape p, Artist.Shape s)
        {
            PointF c = Middle(p), m = Middle(s), u = s.Light; double r = Math.Max(1, Math.Sqrt(Area(p) / Math.PI)), side = ((m.X - c.X) * u.X + (m.Y - c.Y) * u.Y) / r; if (s.Tone == "brilho" ? side > -.1 : side < .1) return; if (s.Tone == "sombra" && m.Y < c.Y && Math.Abs(m.X - c.X) < .18 * r) return; /* across the top and in the middle: it is what is above that throws it, like the chin on the neck */  Func<PointF, PointF> turn = delegate(PointF q) { float d = 2 * ((q.X - c.X) * u.X + (q.Y - c.Y) * u.Y); return new PointF(c.X + (m.X - c.X) * -.15f + q.X - c.X - d * u.X + (float)(.3 * side * r * u.X) * .5f, c.Y + (m.Y - c.Y) * -.15f + q.Y - c.Y - d * u.Y + (float)(.3 * side * r * u.Y) * .5f); }; Artist.Shape t = Copy(s, turn); if (Within(t, p) >= Within(s, p) - .3) Bend(s, turn);
        }
        /// "par": it wrote one eye, and the other one is its reflection. What is on it is repeated too, and a shine stays on the side of the light.
        static void Twins(List<Artist.Shape> l, List<Artist.Shape> deep, Dictionary<Artist.Shape, Artist.Shape> twin)
        {
            Dictionary<Artist.Shape, Axis> by = new Dictionary<Artist.Shape, Axis>(); foreach (Artist.Shape s in deep)
            {
                if (!l.Contains(s)) continue; Artist.Shape on = Find(l, s.On), other = null; if (on != null) twin.TryGetValue(on, out other); if (s.Twin == null && other == null) continue; Axis a = null; if (other != null) a = by[on]; else { float x; Artist.Shape host = Find(l, s.Twin); if (host == s) host = null; if (host == null && float.TryParse(s.Twin, NumberStyles.Float, CultureInfo.InvariantCulture, out x)) { a = Line(new PointF(x, 0), 0); a.Wide = a.High = x; } else { host = host ?? on; if (host == null) continue; double odd; a = Of(host, out odd); if (odd > .06) { a = Line(new PointF(Middle(host).X, Middle(host).Y), 0); RectangleF b = Box(host); a.Wide = Math.Max(1, b.Width); a.High = Math.Max(1, b.Height); a.At = new PointF(b.X + b.Width / 2, a.At.Y); } } }
                Artist.Shape t; if (other != null && s.Tone != null) { PointF p = Middle(on), q = Middle(other); t = Copy(s, delegate(PointF v) { return new PointF(v.X + q.X - p.X, v.Y + q.Y - p.Y); }); } else { float off = Side(Middle(s), a); if (other == null && Math.Abs(off) < .04 * a.Wide) { Shift(l, s, -off * a.Across.X, -off * a.Across.Y); continue; } /* it is in the middle: it has no other */ t = Copy(s, delegate(PointF v) { return Flip(v, a); }); }
                PointF m = Middle(t); RectangleF z = Box(t); double near = Math.Max(z.Width, z.Height) * .6, own = Area(t); Artist.Shape same = l.Find(delegate(Artist.Shape e) { return e != s && !twin.ContainsKey(e) && !twin.ContainsValue(e) && Alike(e.Fill, t.Fill, 60) && Alike(e.Ink, t.Ink, 60) && Area(e) > own * .4 && Area(e) < own * 2.5 && Far(Middle(e), m) < near && Far(Middle(e), m) < Far(Middle(e), Middle(s)); }); if (same != null) { t.Id = same.Id; l.Remove(same); } // it wrote both, and said it was one
                if (t.Id == null && s.Id != null) t.Id = s.Id + " 2"; if (other != null && other.Id != null) t.On = other.Id; /* what is on the second eye belongs to the second eye */ twin[s] = t; by[s] = a; l.Insert(l.IndexOf(s) + 1, t);
            }
        }
        sealed class Two { public Artist.Shape A, B, Host; public Axis By; public double Odd; public PointF WasA, WasB; }
        /// Nobody said it, but there are exactly two of them, alike, one on each side: a crooked eye is a mistake of numbers, and not an idea.
        /// "Um olho maior que o outro", "piscando": the two are different because it was asked, and nobody makes them equal.
        internal static bool Uneven(string what) { return Regex.IsMatch(Talk.Plain(what ?? ""), @"\b(?:maior|menor|diferente|mais \w+) (?:do )?que [oa] outr[oa]\b|\bum[a]? (?:\w+ ){1,4}e [oa] outr[oa]\b|\b(?:diferentes|assimetric\w*|tort[oa]s?|desigua\w*|pisca(?:ndo|da|dela)?|vesg[oa]s?)\b|\bthan the other\b|\bone (?:\w+ ){1,5}and the other\b|\b(?:asymmetric\w*|uneven|crooked|lopsided|mismatched|winking|cross-eyed)\b"); }
        static void Pairs(List<Artist.Shape> l, Dictionary<Artist.Shape, Artist.Shape> twin, List<string> notes, SizeF sheet)
        {
            List<Artist.Shape> free = l.FindAll(delegate(Artist.Shape s) { return !twin.ContainsKey(s) && !twin.ContainsValue(s) && s.Lines.Count > 0 && s.Text == null && s.Again == null && !s.Free && !Vista.Floats(s.Id); }), hosts = l.FindAll(delegate(Artist.Shape s) { return Solid(s) && !Vista.Scene(s, sheet); }); /* two clouds are in the same sky, and that does not make them a pair: only something with a left and a right does */ if (free.Count > 160) return; Dictionary<Artist.Shape, double> size = new Dictionary<Artist.Shape, double>(), odd = new Dictionary<Artist.Shape, double>(); Dictionary<Artist.Shape, PointF> mid = new Dictionary<Artist.Shape, PointF>(); Dictionary<Artist.Shape, Axis> axes = new Dictionary<Artist.Shape, Axis>(); foreach (Artist.Shape s in l) { size[s] = Area(s); mid[s] = Middle(s); }
            hosts.Sort(delegate(Artist.Shape a, Artist.Shape b) { return size[a].CompareTo(size[b]); }); List<Two> all = new List<Two>(); Dictionary<Artist.Shape, int> mates = new Dictionary<Artist.Shape, int>(); for (int i = 0; i < free.Count; i++) for (int j = i + 1; j < free.Count; j++)
                {
                    Artist.Shape a = free[i], b = free[j]; if (!Alike(a.Fill, b.Fill, 42) || !Alike(a.Ink, b.Ink, 42) || size[a] > 2 * size[b] || size[b] > 2 * size[a]) continue; Artist.Shape host = null; for (int pass = 0; pass < 2 && host == null; pass++) foreach (Artist.Shape h in hosts) { if (h == a || h == b || size[h] < 3 * Math.Max(size[a], size[b])) continue; if (pass == 0 ? Inside(h, mid[a]) && Inside(h, mid[b]) : Around(h, mid[a]) && Around(h, mid[b])) { host = h; break; } }
                    if (host == null) continue; Axis x; double o; if (!axes.TryGetValue(host, out x)) { axes[host] = x = Of(host, out o); odd[host] = o; } if (odd[host] > .05) continue; float p = Side(mid[a], x), q = Side(mid[b], x); if (p * q >= 0 || Math.Min(Math.Abs(p), Math.Abs(q)) < .015 * x.Wide || !Mirrored(a, b, x)) continue; Two t = new Two { A = a, B = b, Host = host, By = x, WasA = mid[a], WasB = mid[b] }; all.Add(t); foreach (Artist.Shape s in new Artist.Shape[] { a, b }) { int n; mates.TryGetValue(s, out n); mates[s] = n + 1; }
                }
            all.RemoveAll(delegate(Two t) { return mates[t.A] != 1 || mates[t.B] != 1; }); /* three or more alike are spots or teeth */ all.Sort(delegate(Two a, Two b) { return size[b.A].CompareTo(size[a.A]); }); List<Two> done = new List<Two>(); foreach (Two t in all)
            {
                Axis x = t.By; Two eye = done.Find(delegate(Two e) { return size[e.A] > size[t.A] && (Near(e.A, e.WasA, t.WasA) && Near(e.B, e.WasB, t.WasB) || Near(e.A, e.WasA, t.WasB) && Near(e.B, e.WasB, t.WasA)); }); PointF ca = t.WasA, cb = t.WasB, ta, tb;
                if (eye != null) // inside of a pair, like where the eyes look: the same place in each one, and a white shine is never mirrored
                {
                    bool cross = Far(eye.WasA, t.WasA) > Far(eye.WasB, t.WasA); PointF ea = cross ? eye.WasB : eye.WasA, eb = cross ? eye.WasA : eye.WasB, na = Middle(cross ? eye.B : eye.A), nb = Middle(cross ? eye.A : eye.B); float wide = Box(eye.A).Width + Box(eye.A).Height, ax = (ca.X - ea.X) * x.Across.X + (ca.Y - ea.Y) * x.Across.Y, ay = (ca.X - ea.X) * x.Along.X + (ca.Y - ea.Y) * x.Along.Y, bx = (cb.X - eb.X) * x.Across.X + (cb.Y - eb.Y) * x.Across.Y, by = (cb.X - eb.X) * x.Along.X + (cb.Y - eb.Y) * x.Along.Y; if (Math.Abs(ay - by) > .3 * wide || Math.Abs(ax - bx) > .4 * wide) continue; bool mirror = t.A.Fill.GetBrightness() < .9f && ax * bx < 0 && Math.Min(Math.Abs(ax), Math.Abs(bx)) > .06 * wide; float mx = mirror ? (ax - bx) / 2 : (ax + bx) / 2, my = (ay + by) / 2; ta = Go(na, x, mx, my); tb = Go(nb, x, mirror ? -mx : mx, my);
                }
                else
                {
                    float pa = Side(ca, x), pb = Side(cb, x), la = Level(ca, x), lb = Level(cb, x), off = (pa + pb) / 2, high = (la + lb) / 2; if (Math.Abs(la - lb) > .12f * x.High) { if (t.A.Tag > 0 && t.B.Tag > 0) notes.Add("as formas " + t.A.Tag + " e " + t.B.Tag + " parecem um par, mas uma está " + Math.Abs(la - lb).ToString("0") + " mais alta que a outra"); continue; }
                    if (Math.Abs(off) > .05f * x.Wide) { if (Math.Abs(la - lb) > .06f * x.High) continue; /* turned to one side: only the height is a matter of being right */ Move(l, t.A, Go(ca, x, 0, high - la)); Move(l, t.B, Go(cb, x, 0, high - lb)); done.Add(t); continue; } float half = (Math.Abs(pa) + Math.Abs(pb)) / 2; ta = Go(x.At, x, pa < 0 ? -half : half, high); tb = Go(x.At, x, pa < 0 ? half : -half, high);
                }
                RectangleF za = Box(t.A), zb = Box(t.B); float kx = za.Width < .5f || zb.Width < .5f ? 1 : (float)Math.Sqrt(zb.Width / za.Width), ky = za.Height < .5f || zb.Height < .5f ? 1 : (float)Math.Sqrt(zb.Height / za.Height); Bend(t.A, delegate(PointF v) { return new PointF(ta.X + (v.X - ca.X) * kx, ta.Y + (v.Y - ca.Y) * ky); }); Axis here = new Axis { At = ta, Across = x.Across, Along = x.Along }; Artist.Shape n = Copy(t.A, delegate(PointF v) { PointF w = Flip(v, here); return new PointF(w.X + tb.X - ta.X, w.Y + tb.Y - ta.Y); }); t.B.Lines.Clear(); t.B.Lines.AddRange(n.Lines); t.B.Closed.Clear(); t.B.Closed.AddRange(n.Closed); done.Add(t);
            }
        }
        static bool Around(Artist.Shape h, PointF p) { RectangleF b = Box(h); b.Inflate(b.Width * .12f, b.Height * .12f); return b.Contains(p); }
        static bool Near(Artist.Shape e, PointF was, PointF p) { RectangleF b = Box(e); return Math.Abs(p.X - was.X) < b.Width * .55f && Math.Abs(p.Y - was.Y) < b.Height * .55f; }
        static PointF Go(PointF p, Axis a, float across, float along) { return new PointF(p.X + across * a.Across.X + along * a.Along.X, p.Y + across * a.Across.Y + along * a.Along.Y); }
        static void Move(List<Artist.Shape> l, Artist.Shape s, PointF to) { PointF c = Middle(s); Bend(s, delegate(PointF p) { return new PointF(p.X + to.X - c.X, p.Y + to.Y - c.Y); }); }
        /// A round thing, yellow or white, high in a sky: nobody gave it a name, and it is where it should be.
        static bool Glows(List<Artist.Shape> l, Artist.Shape s, SizeF sheet)
        {
            RectangleF b = Box(s); if (b.Width < 1 || b.Height < 1 || b.Width / b.Height < .75f || b.Width / b.Height > 1.35f || b.Y + b.Height / 2 > sheet.Height * .5f || Area(s) < b.Width * b.Height * .7f || !(s.Fill.R > 215 && s.Fill.G > 170)) return false; return l.Exists(delegate(Artist.Shape x) { return x != s && Vista.Scene(x, sheet) && Inside(x, Middle(s)); });
        }
        /// A tail that almost touches the body was meant to touch it.
        static void Loose(List<Artist.Shape> l, Dictionary<Artist.Shape, Artist.Shape> twin, SizeF sheet, List<string> notes)
        {
            double page = (double)sheet.Width * sheet.Height, full = Math.Max(sheet.Width, sheet.Height); foreach (Artist.Shape s in new List<Artist.Shape>(l))
            {
                double own = Area(s); if (!Solid(s) || s.On != null || s.Tone != null || s.Free || s.Text != null || Vista.Floats(s.Id) || s.Id == null && Glows(l, s, sheet) || own > page * .2 || own < page * .0005 || twin.ContainsKey(s) || twin.ContainsValue(s) || l.FindAll(delegate(Artist.Shape x) { return Alike(x.Fill, s.Fill, 42) && Area(x) > own * .5 && Area(x) < own * 2; }).Count > 2) continue; double best = double.MaxValue; PointF go = PointF.Empty; bool held = false; int who = 0; foreach (Artist.Shape x in l) { double big = Area(x); if (x == s || !Solid(x) || big < own * .35 || Alike(x.Fill, Color.White, 20) && big > page * .8) continue; PointF way; double gap = Gap(s, x, out way); if (gap <= 0) { if (big < page * .5 && Box(x).Height > sheet.Height * .1f) { held = true; break; } continue; } if (big > own * 1.2 && gap < best) { best = gap; go = way; who = x.Tag; } }
                if (held || best > full * .06) continue; if (best > full * .018) { if (s.Tag > 0 && who > 0) notes.Add("a forma " + s.Tag + " está solta, a " + best.ToString("0") + " da forma " + who); continue; } double far = Math.Max(.01, Far(go, PointF.Empty)), k = 1 + full * .006 / far; Shift(l, s, (float)(go.X * k), (float)(go.Y * k));
            }
        }
        /// A small detail that was drawn before what it is on. What is big and hidden may be so on purpose, and is only told.
        static void Hidden(List<Artist.Shape> l, SizeF sheet, List<string> notes)
        {
            float k = 260 / Math.Max(sheet.Width, sheet.Height); int w = Math.Max(4, (int)(sheet.Width * k)), h = Math.Max(4, (int)(sheet.Height * k)); int[] top = new int[w * h], own = new int[l.Count + 1], seen = new int[l.Count + 1]; int[][] on = new int[l.Count + 1][]; using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) using (Graphics g = Graphics.FromImage(b)) for (int i = 0; i < l.Count; i++) { g.ResetTransform(); g.Clear(Color.Black); g.ScaleTransform(k, k); Artist.Shape s = l[i], f = Copy(s, delegate(PointF p) { return p; }); f.Round = 0; if (!f.Fill.IsEmpty) f.Fill = Color.White; if (!f.Ink.IsEmpty) f.Ink = Color.White; Artist.Fill(g, new List<Artist.Shape> { f }); int[] c = Dots(b); List<int> mine = new List<int>(); for (int j = 0; j < c.Length; j++) if ((c[j] & 255) > 127) { top[j] = i + 1; mine.Add(j); } on[i + 1] = mine.ToArray(); }
            foreach (int t in top) seen[t]++; List<Artist.Shape> was = new List<Artist.Shape>(l); for (int i = was.Count - 1; i >= 0; i--)
            {
                int[] mine = on[i + 1]; if (mine.Length < 6 || seen[i + 1] > mine.Length * .04) continue; Dictionary<int, int> by = new Dictionary<int, int>(); int most = 0; foreach (int j in mine) { int n; by.TryGetValue(top[j], out n); by[top[j]] = ++n; if (most == 0 || n > by[most]) most = top[j]; } if (most <= i + 1) continue; Artist.Shape s = was[i]; int cover = -1, many = 0; for (int j = i + 1; j < was.Count; j++) if (on[j + 1].Length > mine.Length * 2.5 && Within(s, was[j]) > .97) { cover = j; many++; } if (many > 3) cover = -1;
                if (cover >= 0 && s.Back == null && !Alike(s.Fill, was[cover].Fill, 60)) { l.Remove(s); l.Insert(l.IndexOf(was[cover]) + 1, s); } else if (s.Tag > 0 && was[most - 1].Tag > 0) notes.Add("a forma " + s.Tag + " não aparece: está toda atrás da forma " + was[most - 1].Tag);
            }
        }
        static int[] Dots(Bitmap b) { int[] p = new int[b.Width * b.Height]; BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * b.Width, b.Width); } finally { b.UnlockBits(d); } return p; }
        /// Everything on the sheet. A drawing without a background that went past the side is made smaller, whole.
        static void Fit(List<Artist.Shape> l, SizeF sheet)
        {
            RectangleF all = RectangleF.Empty; foreach (Artist.Shape s in l) { RectangleF b = Box(s); if (b.Width > sheet.Width * .9f && b.Height > sheet.Height * .3f) return; if (b.Right < -sheet.Width * .25f || b.Bottom < -sheet.Height * .25f || b.Left > sheet.Width * 1.25f || b.Top > sheet.Height * 1.25f) continue; /* a slip of one digit, far from the sheet: making room for it would shrink all the rest */ float r = s.Ink.IsEmpty ? 0 : s.Width / 2; b.Inflate(r + .1f, r + .1f); all = all.IsEmpty ? b : RectangleF.Union(all, b); } float slack = Math.Max(sheet.Width, sheet.Height) * .01f; if (all.IsEmpty || all.Left > -slack && all.Top > -slack && all.Right < sheet.Width + slack && all.Bottom < sheet.Height + slack) return;
            float k = Math.Min(1, Math.Min(sheet.Width * .96f / all.Width, sheet.Height * .96f / all.Height)), x = Math.Max(sheet.Width * .02f, Math.Min(sheet.Width * .98f - all.Width * k, all.X)), y = Math.Max(sheet.Height * .02f, Math.Min(sheet.Height * .98f - all.Height * k, all.Y)); foreach (Artist.Shape s in l) { Bend(s, delegate(PointF p) { return new PointF(x + (p.X - all.X) * k, y + (p.Y - all.Y) * k); }); s.Width *= k; }
        }
        /// The shadow on the floor, on the side away from the light, in a darker tone of what is there.
        /// Half of the width of what is on the floor, a little above it.
        static float Foot(List<Artist.Shape> l, List<Artist.Shape> tall, float ground, RectangleF b) { float x0 = float.MaxValue, x1 = float.MinValue; foreach (Artist.Shape s in tall) foreach (PointF p in Rim(s, 160)) if (p.Y > ground - b.Height * .06f) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); } return x1 < x0 ? 0 : (x1 - x0) / 2 * 1.05f; }
        internal static void Cast(List<Artist.Shape> l, SizeF sheet) { Cast(l, sheet, null); }
        /// only: the ones that moved, or null for all.
        internal static void Cast(List<Artist.Shape> l, SizeF sheet, List<Artist.Shape> only)
        {
            foreach (Artist.Shape s in new List<Artist.Shape>(l))
            {
                if (!s.Casts || only != null && !only.Contains(s)) continue; RectangleF b = Box(s); foreach (Artist.Shape k in Kin(l, s)) b = RectangleF.Union(b, Box(k)); float ground = b.Bottom, rx = b.Width * .52f, ry = Math.Max(4, Math.Min(rx * .16f, sheet.Height * .05f)), cx = b.X + b.Width / 2 - s.Light.X * b.Width * .16f; ground = Math.Min(ground, sheet.Height - ry - 1); rx = Math.Max(4, Math.Min(rx, Math.Min(cx, sheet.Width - cx) - 1)); int at = l.IndexOf(s); foreach (Artist.Shape k in Kin(l, s)) if (l.IndexOf(k) >= 0) at = Math.Min(at, l.IndexOf(k)); Color under = Color.White; for (int i = 0; i < at; i++) if (Inside(l[i], new PointF(cx, ground))) under = l[i].Fill; Color dim = Mix(under, Color.FromArgb(28, 30, 58), .24f); Artist.Shape o = new Artist.Shape { Fill = dim, Light = s.Light, Way = s.Way }; if (s.Id != null) { o.Id = "sombra de " + s.Id; o.Of = s.Id; } List<Artist.Shape> tall = Kin(l, s); tall.RemoveAll(delegate(Artist.Shape k) { return k.Of != null; }); Artist.Shape lying = Math.Min(under.R, Math.Min(under.G, under.B)) > 236 || Math.Abs(s.Light.X) < .25f ? null : Vista.Lying(tall, b.Bottom, s.Light, sheet, dim); if (lying != null) { o.Lines.AddRange(lying.Lines); o.Closed.AddRange(lying.Closed); PointF[] foot = new PointF[24]; float half = Math.Max(5, Foot(l, tall, b.Bottom, b)); for (int i = 0; i < 24; i++) foot[i] = new PointF(b.X + b.Width / 2 + half * (float)Math.Cos(Math.PI * i / 12), b.Bottom - 1 + Math.Min(9, half * .2f) * (float)Math.Sin(Math.PI * i / 12)); if (Turned(foot) < 0) Array.Reverse(foot); if (half < b.Width * .4f) { o.Lines.Add(foot); o.Closed.Add(true); } /* where a ball touches the floor it is dark */ l.Insert(at, o); continue; } /* on a floor it lies down with its own shape; on white paper a soft patch is enough */ PointF[] e = new PointF[48]; for (int i = 0; i < 48; i++) e[i] = new PointF(cx + rx * (float)Math.Cos(Math.PI * i / 24), ground + ry * (float)Math.Sin(Math.PI * i / 24)); o.Lines.Add(e); o.Closed.Add(true); l.Insert(at, o);
            }
        }

        // ---- over a drawing that is there
        /// The dots of the sheet that are not paper.
        static bool[] Drawn(Bitmap under, out int w, out int h)
        {
            double k = Math.Min(1, 240.0 / Math.Max(under.Width, under.Height)); w = Math.Max(4, (int)(under.Width * k)); h = Math.Max(4, (int)(under.Height * k)); int[] p; using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) { using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(under, new Rectangle(0, 0, w, h)); } p = Dots(b); } Dictionary<int, int> many = new Dictionary<int, int>(); int paper = 0, top = 0; for (int i = 0; i < p.Length; i++) { int x = i % w, y = i / w; if (x > 2 && y > 2 && x < w - 3 && y < h - 3) continue; int n; many.TryGetValue(p[i] & 0xF8F8F8, out n); many[p[i] & 0xF8F8F8] = ++n; if (n > top) { top = n; paper = p[i]; } } Color c = Color.FromArgb(paper); return Array.ConvertAll<int, bool>(p, delegate(int v) { Color d = Color.FromArgb(v); return Math.Abs(c.R - d.R) + Math.Abs(c.G - d.G) + Math.Abs(c.B - d.B) > 48; });
        }
        /// "Um chapéu no gato" touches the cat. "Um sol", "uma nuvem no céu", "uma flor do lado da casa" do not, however near they are: by the words, and never by the distance alone.
        internal static bool Touching(string what)
        {
            string s = Talk.Plain(what ?? ""); if (Vista.Floats(Regex.Replace(s, @"\b(?:n[oa]s?|em|d[oa]s?|on|of)\s.*$", ""))) return false; if (Regex.IsMatch(s, @"\b(?:do lado|ao lado|perto|longe|atras|em volta|ao redor|acima|voando|flutuando|solt[oa]|next to|beside|near|behind|around|flying|floating)\b")) return false; Match m = Regex.Match(s, @"\b(?:n[oa]s?|nel[ea]s?|em cima d\w+|sobre|on|onto)\b\s*(?:the\s+)?(\w+)?"); return !m.Success || !Regex.IsMatch(m.Groups[1].Value, @"^(?:ceu|fundo|cantos?|folha|alto|topo|lado|ar|meio|centro|horizonte|chao|direita|esquerda|desenho|paisagem|sky|corner|background|air|ground|left|right)$");
        }
        /// What enters and stops just short of the drawing that is there is taken to it, all together: a hat does not float.
        internal static List<Artist.Shape> Lean(List<Artist.Shape> l, Bitmap under, SizeF sheet, bool touching = true)
        {
            if (l.Count == 0 || l.Exists(delegate(Artist.Shape s) { return s.Free; })) return l; bool said = l.Exists(delegate(Artist.Shape s) { return s.On == "folha"; }); /* it told that it rests on what is there */ if (!said && (!touching || l.Exists(delegate(Artist.Shape s) { return Vista.Floats(s.Id); }))) return l; int w, h; bool[] on = Drawn(under, out w, out h); float kx = sheet.Width / w, ky = sheet.Height / h; double best = double.MaxValue, full = Math.Max(sheet.Width, sheet.Height); PointF go = PointF.Empty; List<PointF> dots = new List<PointF>(); for (int i = 0; i < on.Length; i++) if (on[i]) dots.Add(new PointF((i % w + .5f) * kx, (i / w + .5f) * ky)); foreach (Artist.Shape s in l) { foreach (PointF d in dots) if (Inside(s, d)) return l; foreach (PointF r in Rim(s, 60)) foreach (PointF d in dots) { double f = (d.X - r.X) * (double)(d.X - r.X) + (d.Y - r.Y) * (double)(d.Y - r.Y); if (f < best) { best = f; go = new PointF(d.X - r.X, d.Y - r.Y); } } }
            best = best == double.MaxValue ? best : Math.Sqrt(best); if (best < 1.5 * kx || best > full * (said ? .25 : .05)) return l; float k = 1 + (float)(full * (said ? .03 : .012) / best); foreach (Artist.Shape s in l) Bend(s, delegate(PointF p) { return new PointF(p.X + go.X * k, p.Y + go.Y * k); }); return l;
        }
        /// How much of the drawing that was there is under the new shapes, from 0 to 1.
        internal static double Covered(List<Artist.Shape> l, Bitmap under, SizeF sheet) { int w, h, all = 0, hid = 0; bool[] on = Drawn(under, out w, out h); for (int i = 0; i < on.Length; i++) if (on[i]) { all++; PointF p = new PointF((i % w + .5f) * sheet.Width / w, (i / w + .5f) * sheet.Height / h); if (l.Exists(delegate(Artist.Shape s) { return Inside(s, p); })) hid++; } return all == 0 ? 0 : hid / (double)all; }

        // ---- light and volume
        internal static Color Mix(Color a, Color b, float k) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)Math.Round(a.R + (b.R - a.R) * k))), Math.Max(0, Math.Min(255, (int)Math.Round(a.G + (b.G - a.G) * k))), Math.Max(0, Math.Min(255, (int)Math.Round(a.B + (b.B - a.B) * k)))); }
        /// Where the light comes from: words or a place on the sheet. From above, to the left, when nothing is said.
        internal static PointF From(string said, SizeF sheet)
        {
            string s = Talk.Plain(said ?? ""); float x = 0, y = 0; Match m = Regex.Match(s, @"^\s*(-?\d+(?:\.\d+)?)[\s,]+(-?\d+(?:\.\d+)?)\s*$"); if (m.Success) { x = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - sheet.Width / 2; y = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) - sheet.Height / 2; } else { if (s.Contains("esquerda") || s.Contains("left")) x = -1; if (s.Contains("direita") || s.Contains("right")) x = 1; if (Regex.IsMatch(s, @"\b(?:cima|alto|topo|top|above)\b")) y = -1; if (Regex.IsMatch(s, @"\b(?:baixo|bottom|below)\b")) y = 1; if (x != 0 && y == 0) y = -.6f; } double n = Math.Sqrt(x * x + y * y); return n < .01 ? new PointF(-.6f, -.8f) : new PointF((float)(x / n), (float)(y / n));
        }
        /// From the lightest to the darkest, with the color itself in the middle. A shade is colder and not only darker; what is already almost white gets no light.
        internal static Color[] Tones(Color c, int round)
        {
            Color warm = Color.FromArgb(255, 246, 214), cold = Color.FromArgb(24, 22, 60); double light = (.3 * c.R + .59 * c.G + .11 * c.B) / 255; float up = light > .93 ? 0 : 1, down = light < .12 ? .5f : 1; Color shine = round == 3 ? Mix(c, Color.White, .82f * up) : Mix(c, warm, .42f * up); return new Color[] { shine, Mix(c, warm, .2f * up), c, Mix(c, cold, .1f * down), Mix(c, cold, .19f * down), Mix(c, cold, .29f * down) };
        }
        /// Swells the shape like a balloon, as far as its outline lets it, and says how much light each place of it gets. On a circle it is a perfect ball. (The surface is the root of what solves "bends the same everywhere, zero at the edge".)
        internal static float[] Swell(bool[] m, int w, int h, PointF light, float flat)
        {
            float[] u = new float[m.Length]; int turns = 3 * Math.Max(w, h); double fast = 2 / (1 + Math.PI / Math.Max(w, h)); for (int t = 0; t < turns; t++) for (int odd = 0; odd < 2; odd++) for (int y = 1; y < h - 1; y++) for (int x = 1 + (y + odd & 1); x < w - 1; x += 2) { int i = y * w + x; if (m[i]) u[i] += (float)(fast * ((u[i - 1] + u[i + 1] + u[i - w] + u[i + w] + 1) / 4 - u[i])); } float top = 0; foreach (float v in u) top = Math.Max(top, v);
            float[] o = new float[m.Length]; double lz = .8, lx = light.X * .6, ly = light.Y * .6; for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = y * w + x; if (!m[i]) continue; double high = 2 * Math.Sqrt(Math.Max(.05, u[i])), dx = (u[i + 1] - u[i - 1]) * 2 / high * flat, dy = (u[i + w] - u[i - w]) * 2 / high * flat, n = Math.Sqrt(dx * dx + dy * dy + 1); o[i] = (float)((-dx * lx - dy * ly + lz) / n); } return o;
        }
        static readonly float[] Steps = { .975f, .87f, .52f, .3f, .08f };
        /// Flat bands of tone inside of a shape, so that a brush of one color at a time paints what looks like a gradient.
        internal static void Shade(Graphics g, Artist.Shape s, GraphicsPath path)
        {
            using (GraphicsPath p = (GraphicsPath)path.Clone()) using (Matrix m = g.Transform)
            {
                p.Transform(m); RectangleF b = p.GetBounds(); b.Intersect(new RectangleF(-3000, -3000, 9000, 9000)); int x0 = (int)Math.Floor(b.X) - 2, y0 = (int)Math.Floor(b.Y) - 2, w = (int)Math.Ceiling(b.Width) + 5, h = (int)Math.Ceiling(b.Height) + 5; if (b.Width < 14 || b.Height < 14 || w > 2400 || h > 2400) return; double k = Math.Min(1, 110.0 / Math.Max(w, h)); int sw = Math.Max(8, (int)Math.Ceiling(w * k)) + 2, sh = Math.Max(8, (int)Math.Ceiling(h * k)) + 2; bool[] full, small; using (Matrix to = new Matrix()) { to.Translate(-x0, -y0); p.Transform(to); full = Mask(p, w, h); } using (Matrix to = new Matrix((float)k, 0, 0, (float)k, 1, 1)) { p.Transform(to); small = Mask(p, sw, sh); }
                float[] lit = Swell(small, sw, sh, s.Light, s.Round == 1 ? .55f : 1); Grow(lit, small, sw, sh); Color[] tone = Tones(s.Fill, s.Round); if (s.Way == "lapis") tone = Array.ConvertAll<Color, Color>(tone, Flair.Gray); bool big = Math.Min(w, h) >= 34; int[] o = new int[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; if (!full[i]) continue; double fx = Math.Max(0, Math.Min(sw - 1.001, x * k + 1)), fy = Math.Max(0, Math.Min(sh - 1.001, y * k + 1)); int ix = (int)fx, iy = (int)fy; double ax = fx - ix, ay = fy - iy, v = (lit[iy * sw + ix] * (1 - ax) + lit[iy * sw + ix + 1] * ax) * (1 - ay) + (lit[(iy + 1) * sw + ix] * (1 - ax) + lit[(iy + 1) * sw + ix + 1] * ax) * ay; int t = 0; while (t < 5 && v < Steps[t]) t++; if (!big) t = t < 2 ? s.Round == 3 && t == 0 ? 0 : 1 : t < 4 ? 2 : 4; if (t == 0 && s.Round == 1) t = 1; if (t != 2) o[i] = Color.FromArgb(255, tone[t]).ToArgb(); }
                using (Bitmap over = new Bitmap(w, h, PixelFormat.Format32bppArgb)) { BitmapData d = over.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); try { for (int y = 0; y < h; y++) Marshal.Copy(o, y * w, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w); } finally { over.UnlockBits(d); } GraphicsState keep = g.Save(); g.ResetTransform(); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(over, new Rectangle(x0, y0, w, h), 0, 0, w, h, GraphicsUnit.Pixel); g.Restore(keep); }
            }
        }
        static bool[] Mask(GraphicsPath p, int w, int h) { using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Black); g.PixelOffsetMode = PixelOffsetMode.Half; g.FillPath(Brushes.White, p); int[] c = Dots(b); bool[] m = new bool[c.Length]; for (int i = 0; i < m.Length; i++) m[i] = (c[i] & 255) > 127; return m; } }
        /// The edge takes the light of its neighbor, so that the round border has no dirt.
        static void Grow(float[] v, bool[] m, int w, int h) { bool[] has = (bool[])m.Clone(); for (int t = 0; t < 3; t++) { bool[] now = (bool[])has.Clone(); for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = y * w + x; if (has[i]) continue; float sum = 0; int n = 0; foreach (int j in new int[] { i - 1, i + 1, i - w, i + w }) if (has[j]) { sum += v[j]; n++; } if (n > 0) { v[i] = sum / n; now[i] = true; } } has = now; } }
    }
}
