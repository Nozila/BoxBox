using System;
using System.Windows;
using System.Windows.Media;

namespace BoxBox
{
    /// The computer as the thing it is, in the same matter as the keyboard: a notebook open, or the screen and the case of a desktop, with the light it has at this moment.
    sealed class Body3 : FrameworkElement
    {
        readonly string kind; readonly double yaw, pitch = 21 * Math.PI / 180; const double Far = 46; double k, left, top; internal Func<Color[]> Own;
        internal Body3(string what) { kind = what; yaw = (what == "notebook" ? -17 : what == "desktop" ? -33 : -27) * Math.PI / 180; }
        Point See(double x, double y, double z) { double a = x * Math.Cos(yaw) - y * Math.Sin(yaw), b = x * Math.Sin(yaw) + y * Math.Cos(yaw), down = b * Math.Sin(pitch) - z * Math.Cos(pitch), near = b * Math.Cos(pitch) + z * Math.Sin(pitch), s = Far / (Far - near); return new Point(left + a * s * k, top + down * s * k); }
        Rect Edge() { double[] r = kind == "notebook" ? new double[] { -8.2, 8.2, -9, 5.8, 0, 9.9 } : kind == "aio" ? new double[] { -8.4, 8.4, -2, 7.4, 0, 11 } : kind == "mini" ? new double[] { -10, 8.6, -2, 7.4, 0, 10.6 } : new double[] { -12.6, 8.6, -5.4, 7.4, 0, 11.4 }; double wk = k, wl = left, wt = top; k = 1; left = top = 0; Rect e = Rect.Empty; for (int i = 0; i < 8; i++) e.Union(See(r[i & 1], r[2 + (i >> 1 & 1)], r[4 + (i >> 2)])); k = wk; left = wl; top = wt; e.Inflate(.8, .6); return e; }
        internal double Tall(double wide) { Rect e = Edge(); return wide * e.Height / e.Width; }
        protected override Size MeasureOverride(Size room) { double w = double.IsInfinity(room.Width) ? 520 : room.Width, h = Tall(w); if (!double.IsInfinity(room.Height) && h > room.Height) { w *= room.Height / h; h = room.Height; } return new Size(w, h); }

        static Color C(uint v) { return Face.Of(v); } static Color Thin(Color c, double a) { return Color.FromArgb((byte)(a * 255), c.R, c.G, c.B); }
        static Brush Fall(Color a, Color b, double angle) { LinearGradientBrush g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; } static Brush Plain(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
        static readonly Brush topB = Fall(C(0x2B2D34), C(0x1C1D22), 90), frontB = Fall(C(0x26282E), C(0x0E0F12), 90), sideB = Fall(C(0x1A1B1F), C(0x0C0D0F), 90), bedB = Plain(C(0x0B0C0E)), capB = Fall(C(0x3A3C44), C(0x26282D), 90), glassB = Fall(C(0x15171C), C(0x08090B), 60), partB = Fall(C(0x34363E), C(0x202227), 90), boardB = Fall(C(0x16181C), C(0x101114), 90);
        static Pen Line(Color c, double t) { Pen p = new Pen(Plain(c), t); p.LineJoin = PenLineJoin.Round; p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.Freeze(); return p; } static readonly Pen rim = Line(Color.FromArgb(40, 255, 255, 255), 1);
        static Geometry Shape(params Point[] p) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(p[0], true, true); for (int i = 1; i < p.Length; i++) c.LineTo(p[i], true, true); } g.Freeze(); return g; }
        /// A flat face with round corners: o is a corner, u and v the two sides of it.
        Geometry Plate(Vector3 o, Vector3 u, Vector3 v, double round)
        {
            double lu = u.Long, lv = v.Long; Point[] p = new Point[24]; double[][] c = { new double[] { 0, 0, 180 }, new double[] { 1, 0, 270 }, new double[] { 1, 1, 0 }, new double[] { 0, 1, 90 } }; int n = 0; foreach (double[] q in c) for (int i = 0; i < 6; i++) { double a = (q[2] + i * 18) * Math.PI / 180, s = (q[0] == 0 ? round : lu - round) + Math.Cos(a) * round, t = (q[1] == 0 ? round : lv - round) + Math.Sin(a) * round; Vector3 at = o + u * (s / lu) + v * (t / lv); p[n++] = See(at.X, at.Y, at.Z); } return Shape(p);
        }
        struct Vector3 { public double X, Y, Z; public Vector3(double x, double y, double z) { X = x; Y = y; Z = z; } public double Long { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } } public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); } public static Vector3 operator *(Vector3 a, double t) { return new Vector3(a.X * t, a.Y * t, a.Z * t); } } static Vector3 V(double x, double y, double z) { return new Vector3(x, y, z); }
        /// The three faces that are seen of a box: the left one, the one in front and the one on top.
        void Box(DrawingContext d, double x0, double x1, double y0, double y1, double z0, double z1, double round, Brush side, Brush front, Brush over)
        {
            d.DrawGeometry(side, null, Plate(V(x0, y0, z0), V(0, y1 - y0, 0), V(0, 0, z1 - z0), Math.Min(.06, round))); d.DrawGeometry(front, null, Plate(V(x0, y1, z0), V(x1 - x0, 0, 0), V(0, 0, z1 - z0), Math.Min(.06, round))); d.DrawGeometry(front, null, Plate(V(x0, y0, z1), V(x1 - x0, 0, 0), V(0, y1 - y0, 0), Math.Min(.06, round))); /* nothing is seen through the corners */ d.DrawGeometry(over, rim, Plate(V(x0, y0, z1), V(x1 - x0, 0, 0), V(0, y1 - y0, 0), round));
        }
        void Ring(DrawingContext d, Vector3 o, Vector3 u, Vector3 v, double r, Brush fill, Pen edge) { Point[] p = new Point[40]; for (int i = 0; i < 40; i++) { double a = i * Math.PI / 20; Vector3 q = o + u * (Math.Cos(a) * r) + v * (Math.Sin(a) * r); p[i] = See(q.X, q.Y, q.Z); } d.DrawGeometry(fill, edge, Shape(p)); }
        void Glow(DrawingContext d, double x, double y, double wide, double high, Color c) { Point p = See(x, y, 0); RadialGradientBrush b = new RadialGradientBrush(); b.GradientStops.Add(new GradientStop(Thin(c, .34), 0)); b.GradientStops.Add(new GradientStop(Thin(c, .12), .5)); b.GradientStops.Add(new GradientStop(Thin(c, 0), 1)); b.Freeze(); d.DrawEllipse(b, null, p, wide * k, high * k); }

        protected override void OnRender(DrawingContext d)
        {
            if (ActualWidth < 20 || ActualHeight < 20) return; Rect e = Edge(); k = Math.Min(ActualWidth / e.Width, ActualHeight / e.Height); left = ActualWidth / 2 - (e.Left + e.Width / 2) * k; top = ActualHeight / 2 - (e.Top + e.Height / 2) * k; Color[] l = Own != null ? Own() : Keybed.Lights == null ? null : Keybed.Lights(); if (l == null || l.Length < 3 || Keybed.On != null && !Keybed.On()) l = new Color[] { C(0x3A3C44), C(0x3A3C44), C(0x3A3C44) };
            if (kind == "notebook") Notebook(d, l); else { if (kind == "desktop") Tower(d, l); else if (kind == "mini") { Box(d, -9.6, -5.4, -1.8, 2.4, .1, 1.7, .7, sideB, frontB, topB); Ring(d, V(-6.2, 2.4, .9), V(1, 0, 0), V(0, 0, 1), .16, Plain(l[0]), null); for (int i = 0; i < 2; i++) d.DrawGeometry(bedB, null, Plate(V(-9 + i * .9, 2.41, .72), V(.6, 0, 0), V(0, 0, .3), .08)); } Screen(d); Keys(d, l, -4.4, 6.4, 3.6, 7, .1, .5, 15); }
        }
        void Notebook(DrawingContext d, Color[] l)
        {
            for (int i = 0; i < 3; i++) Glow(d, -5 + i * 5, 5.4, 5.5, 1.6, l[i]); const double lean = 17 * Math.PI / 180, high = 9.6; Vector3 up = V(0, -Math.Sin(lean), Math.Cos(lean)); Func<double, double, double, Vector3> on = delegate(double x, double t, double f) { return V(x, -5.1 + f, .5) + up * t; };
            d.DrawGeometry(topB, null, Plate(on(-8, 0, -.3), V(16, 0, 0), up * high, .5)); d.DrawGeometry(bedB, rim, Plate(on(-8, 0, 0), V(16, 0, 0), up * high, .5)); Picture(d, on(-7.6, .75, .01), V(15.2, 0, 0), up * 8.4);
            Box(d, -8, 8, -5.4, 5.6, 0, .55, .55, sideB, frontB, topB); d.DrawGeometry(bedB, null, Plate(V(-7.3, -4.4, .551), V(14.6, 0, 0), V(0, 5.6, 0), .25)); Keys(d, l, -7.2, 7.2, -4.3, 1.1, .551, 0, 18); d.DrawGeometry(boardB, rim, Plate(V(-3.1, 1.75, .551), V(5.2, 0, 0), V(0, 3.2, 0), .25));
        }
        /// What is on the screen: only a light, with nothing that could be taken for a real picture.
        void Picture(DrawingContext d, Vector3 o, Vector3 u, Vector3 v)
        {
            Geometry g = Plate(o, u, v, .16); d.DrawGeometry(glassB, null, g); d.PushClip(g); Vector3 m = o + u * .5 + v * .45; Point c = See(m.X, m.Y, m.Z); double r = u.Long * .62 * k; RadialGradientBrush b = new RadialGradientBrush(); b.GradientStops.Add(new GradientStop(Color.FromArgb(70, 150, 170, 210), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 150, 170, 210), 1)); b.Freeze(); d.DrawEllipse(b, null, c, r, r * .75);
            Func<double, double, Point> at = delegate(double s, double t) { Vector3 q = o + u * s + v * t; return See(q.X, q.Y, q.Z); }; d.DrawGeometry(Plain(Color.FromArgb(13, 255, 255, 255)), null, Shape(at(.52, 1), at(.8, 1), at(.42, 0), at(.14, 0))); d.DrawGeometry(Plain(Color.FromArgb(9, 255, 255, 255)), null, Shape(at(.86, 1), at(.92, 1), at(.54, 0), at(.48, 0))); d.Pop();
        }
        void Keys(DrawingContext d, Color[] l, double x0, double x1, double y0, double y1, double z, double body, int across)
        {
            if (body > 0) { Glow(d, (x0 + x1) / 2, y1, 6, 1.3, l[1]); Box(d, x0 - .25, x1 + .25, y0 - .25, y1 + .25, 0, z + body, .3, sideB, frontB, topB); z += body + .001; } double w = (x1 - x0) / across, h = (y1 - y0) / 6; for (int r = 0; r < 6; r++) for (double c = 0; c < across; )
            {
                double wide = r == 5 && c == 4 ? 5 : 1; Color of = l[Math.Min(2, (int)(c * 3 / across))]; double x = x0 + c * w, y = y0 + r * h; d.DrawGeometry(Plain(Thin(of, .8)), null, Plate(V(x + w * .04, y + h * .06, z), V(w * (wide - .08), 0, 0), V(0, h * .92, 0), .12)); d.DrawGeometry(capB, null, Plate(V(x + w * .1, y + h * .08, z + .16), V(w * (wide - .2), 0, 0), V(0, h * .72, 0), .12)); c += wide;
            }
        }
        void Screen(DrawingContext d)
        {
            bool one = kind == "aio"; double low = one ? 2 : 2.4, high = one ? 8.6 : 7.8, thick = one ? .7 : .4, x0 = -4.8, x1 = one ? 7.2 : 8.2; Box(d, .1, 3.3, -1.4, 1.4, 0, .22, .6, sideB, frontB, topB); Box(d, 1.2, 2.2, -.9, -.5, .2, low + 1, .1, sideB, frontB, topB); Box(d, x0, x1, -thick, 0, low, low + high, .1, sideB, bedB, topB); d.DrawGeometry(bedB, rim, Plate(V(x0, .01, low), V(x1 - x0, 0, 0), V(0, 0, high), .25)); double chin = one ? 1.1 : .35; Picture(d, V(x0 + .25, .02, low + chin), V(x1 - x0 - .5, 0, 0), V(0, 0, high - chin - .25));
        }
        /// The side of glass is the one that is seen, with the parts behind it: they are the ones any case has, and none is said to be the one of this computer.
        void Tower(DrawingContext d, Color[] l)
        {
            const double x0 = -12.2, x1 = -8, y0 = -5.2, y1 = 4.6, high = 11; Glow(d, x0 - .6, .4, 6.4, 2.2, l[0]); Glow(d, -9.9, y1 + .4, 4.6, 1.5, l[1]); Box(d, x0, x1, y0, y1, .25, high, .35, bedB, frontB, topB); double x = x0; Vector3 u = V(0, 1, 0), v = V(0, 0, 1);
            Func<double, double, double, double, double, Geometry> on = delegate(double y, double z, double w, double h, double r) { return Plate(V(x, y, z), V(0, w, 0), V(0, 0, h), r); }; d.DrawGeometry(boardB, null, on(-4.3, 3, 6.1, 7, .2)); d.DrawGeometry(partB, null, on(y0 + .35, .7, y1 - y0 - .7, 1.9, .15));
            Ring(d, V(x, -1.5, 8), u, v, 1.35, bedB, Line(l[0], .2 * k)); Ring(d, V(x, -1.5, 8), u, v, .5, partB, null); for (int i = 0; i < 4; i++) { d.DrawGeometry(partB, null, on(.45 + i * .38, 6.7, .26, 2.6, .05)); d.DrawGeometry(Plain(l[1]), null, on(.45 + i * .38, 9.1, .26, .3, .05)); } d.DrawGeometry(partB, rim, on(-4, 3.7, 7, 1.7, .2)); d.DrawGeometry(Plain(l[1]), null, on(-3.7, 5.05, 6.4, .14, .05)); for (int i = 0; i < 3; i++) Ring(d, V(x, -2.8 + i * 2.25, 4.4), u, v, .56, bedB, Line(C(0x45474F), .06 * k));
            d.DrawGeometry(Fall(Color.FromArgb(38, 255, 255, 255), Color.FromArgb(4, 255, 255, 255), 60), rim, on(y0 + .25, .5, y1 - y0 - .5, high - .75, .25)); for (int i = 0; i < 3; i++) { Vector3 at = V((x0 + x1) / 2, y1 + .01, 2.2 + i * 3.3); Ring(d, at, V(1, 0, 0), v, 1.42, bedB, Line(l[Math.Min(2, i)], .2 * k)); Ring(d, at, V(1, 0, 0), v, .42, partB, null); for (int b = 0; b < 7; b++) { double a = b * Math.PI * 2 / 7; Vector3 p = at + V(Math.Cos(a) * .5, 0, Math.Sin(a) * .5), q = at + V(Math.Cos(a + .5) * 1.15, 0, Math.Sin(a + .5) * 1.15); d.DrawLine(Line(C(0x33353C), .22 * k), See(p.X, p.Y, p.Z), See(q.X, q.Y, q.Z)); } }
        }
    }
}
