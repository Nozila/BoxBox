using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    /// The computer as the thing it is, in the same matter as the keyboard: a notebook open, or the screen and the case of a desktop, with the face of the program alive on its screen. Neutral matter, with yellow for the processor and lilac for the graphics card, as in the rest of the program.
    sealed class Body3 : FrameworkElement
    {
        readonly string kind; readonly double yaw, pitch = 21 * Math.PI / 180; const double Far = 46; double k, left, top; internal readonly Face Tyre = new Face(); readonly DispatcherTimer turn = new DispatcherTimer(DispatcherPriority.Background);
        internal Body3(string what) { kind = what; yaw = (what == "notebook" ? -17 : what == "desktop" ? -33 : -27) * Math.PI / 180; Tyre.Pictured = true; Tyre.IsHitTestVisible = false; AddVisualChild(Tyre); turn.Interval = TimeSpan.FromSeconds(5); turn.Tick += delegate { if (!IsVisible) turn.Stop(); else if (!Glide.On) Tyre.Awake = false; else Tyre.Poke(); }; IsVisibleChanged += delegate { Wake(); }; Loaded += delegate { Wake(); }; Unloaded += delegate { turn.Stop(); Tyre.Awake = false; }; }
        /// It moves only while somebody can see it and Windows allows movement; without that, it is a still face.
        void Wake() { Window w = Window.GetWindow(this); if (!IsVisible || !Glide.On || w == null) { turn.Stop(); Tyre.Awake = false; return; } if (turn.IsEnabled) return; turn.Start(); Tyre.Awake = w.IsActive; Tyre.Unfold(); }
        protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return Tyre; }
        void Fit(Size s) { Rect e = Edge(); k = Math.Min(s.Width / e.Width, s.Height / e.Height); left = s.Width / 2 - (e.Left + e.Width / 2) * k; top = s.Height / 2 - (e.Top + e.Height / 2) * k; }
        /// The glass of the screen: a corner of it and its two sides.
        void Glass(out Vector3 o, out Vector3 u, out Vector3 v)
        {
            if (kind == "notebook") { const double lean = 17 * Math.PI / 180; Vector3 up = V(0, -Math.Sin(lean), Math.Cos(lean)); o = V(-7.6, -5.09, .5) + up * .75; u = V(15.2, 0, 0); v = up * 8.4; return; }
            bool one = kind == "aio"; double low = one ? 2 : 2.4, high = one ? 8.6 : 7.8, chin = one ? 1.1 : .35; o = V(-4.55, .02, low + chin); u = V(one ? 11.5 : 12.5, 0, 0); v = V(0, 0, high - chin - .25);
        }
        /// The face lies on the glass, with the same lean as it.
        protected override Size ArrangeOverride(Size s)
        {
            Fit(s); Vector3 o, u, v; Glass(out o, out u, out v); double side = v.Long * .72, n = Math.Max(1, side * k); Vector3 m = o + u * .5 + v * .5; Func<Vector3, double, Point> at = delegate(Vector3 way, double t) { Vector3 q = m + way * (t * side / way.Long / 2); return See(q.X, q.Y, q.Z); };
            Point r = at(u, 1), l = at(u, -1), b = at(v, -1), t_ = at(v, 1), c = See(m.X, m.Y, m.Z); Matrix x = new Matrix((r.X - l.X) / n, (r.Y - l.Y) / n, (b.X - t_.X) / n, (b.Y - t_.Y) / n, 0, 0); Point mid = x.Transform(new Point(n / 2, n / 2)); x.OffsetX = c.X - mid.X; x.OffsetY = c.Y - mid.Y; Tyre.RenderTransform = new MatrixTransform(x); Tyre.Measure(new Size(n, n)); Tyre.Arrange(new Rect(0, 0, n, n)); return s;
        }
        Point See(double x, double y, double z) { double a = x * Math.Cos(yaw) - y * Math.Sin(yaw), b = x * Math.Sin(yaw) + y * Math.Cos(yaw), down = b * Math.Sin(pitch) - z * Math.Cos(pitch), near = b * Math.Cos(pitch) + z * Math.Sin(pitch), s = Far / (Far - near); return new Point(left + a * s * k, top + down * s * k); }
        Rect Edge() { double[] r = kind == "notebook" ? new double[] { -8.2, 8.2, -9, 5.8, 0, 9.9 } : kind == "aio" ? new double[] { -8.4, 8.4, -2, 7.4, 0, 11 } : kind == "mini" ? new double[] { -10, 8.6, -2, 7.4, 0, 10.6 } : new double[] { -12.6, 8.6, -5.4, 7.4, 0, 11.4 }; double wk = k, wl = left, wt = top; k = 1; left = top = 0; Rect e = Rect.Empty; for (int i = 0; i < 8; i++) e.Union(See(r[i & 1], r[2 + (i >> 1 & 1)], r[4 + (i >> 2)])); k = wk; left = wl; top = wt; e.Inflate(.8, .6); return e; }
        internal double Tall(double wide) { Rect e = Edge(); return wide * e.Height / e.Width; }
        protected override Size MeasureOverride(Size room) { double w = double.IsInfinity(room.Width) ? 520 : room.Width, h = Tall(w); if (!double.IsInfinity(room.Height) && h > room.Height) { w *= room.Height / h; h = room.Height; } Tyre.Measure(new Size(w, h)); return new Size(w, h); }

        static Color C(uint v) { return Face.Of(v); } static Color Thin(Color c, double a) { return Color.FromArgb((byte)(a * 255), c.R, c.G, c.B); }
        static Brush Fall(Color a, Color b, double angle) { LinearGradientBrush g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; } static Brush Plain(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
        static readonly Brush topB = Fall(C(0x85888F), C(0x6B6E75), 90), frontB = Fall(C(0x5E6067), C(0x46484E), 90), sideB = Fall(C(0x4A4C52), C(0x37393E), 90), bedB = Plain(C(0x17181B)), capB = Fall(C(0x4A4D54), C(0x3A3C42), 90), hotB = Plain(C(0xFFD400)), glassB = Fall(C(0x232529), C(0x141518), 90), partB = Fall(C(0x6A6D75), C(0x4C4E55), 90), boardB = Fall(C(0x2B2D32), C(0x222428), 90), padB = Plain(C(0x5B5E65)), ringB = Plain(C(0xB9BCC4)), lilacB = Plain(C(0x9A8CF0)), shadeB = Plain(Color.FromArgb(56, 0, 0, 0));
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
        /// Where it touches the table: a flat shade, with no glow.
        void Rest(DrawingContext d, double x0, double x1, double y0, double y1) { d.DrawGeometry(shadeB, null, Plate(V(x0, y0, 0), V(x1 - x0, 0, 0), V(0, y1 - y0, 0), .8)); }

        protected override void OnRender(DrawingContext d)
        {
            if (ActualWidth < 20 || ActualHeight < 20) return; Fit(RenderSize);
            if (kind == "notebook") Notebook(d); else { if (kind == "desktop") Tower(d); else if (kind == "mini") { Rest(d, -9.9, -5.1, -2, 2.8); Box(d, -9.6, -5.4, -1.8, 2.4, .1, 1.7, .7, sideB, frontB, topB); Ring(d, V(-6.2, 2.4, .9), V(1, 0, 0), V(0, 0, 1), .16, hotB, null); for (int i = 0; i < 2; i++) d.DrawGeometry(bedB, null, Plate(V(-9 + i * .9, 2.41, .72), V(.6, 0, 0), V(0, 0, .3), .08)); } Screen(d); Keys(d, -4.4, 6.4, 3.6, 7, .1, .5, 15); }
        }
        void Notebook(DrawingContext d)
        {
            Rest(d, -8.4, 8.4, -5.4, 6.2); const double lean = 17 * Math.PI / 180, high = 9.6; Vector3 up = V(0, -Math.Sin(lean), Math.Cos(lean)); Func<double, double, double, Vector3> on = delegate(double x, double t, double f) { return V(x, -5.1 + f, .5) + up * t; };
            d.DrawGeometry(topB, null, Plate(on(-8, 0, -.3), V(16, 0, 0), up * high, .5)); d.DrawGeometry(bedB, rim, Plate(on(-8, 0, 0), V(16, 0, 0), up * high, .5)); Picture(d);
            Box(d, -8, 8, -5.4, 5.6, 0, .55, .55, sideB, frontB, topB); d.DrawGeometry(bedB, null, Plate(V(-7.3, -4.4, .551), V(14.6, 0, 0), V(0, 5.6, 0), .25)); Keys(d, -7.2, 7.2, -4.3, 1.1, .551, 0, 18); d.DrawGeometry(padB, rim, Plate(V(-3.1, 1.75, .551), V(5.2, 0, 0), V(0, 3.2, 0), .25));
        }
        void Picture(DrawingContext d) { Vector3 o, u, v; Glass(out o, out u, out v); d.DrawGeometry(glassB, null, Plate(o, u, v, .16)); }
        void Keys(DrawingContext d, double x0, double x1, double y0, double y1, double z, double body, int across)
        {
            if (body > 0) { Rest(d, x0 - .5, x1 + .5, y0 - .3, y1 + .7); Box(d, x0 - .25, x1 + .25, y0 - .25, y1 + .25, 0, z + body, .3, sideB, frontB, topB); z += body + .001; } double w = (x1 - x0) / across, h = (y1 - y0) / 6; for (int r = 0; r < 6; r++) for (double c = 0; c < across; )
            {
                double wide = r == 5 && c == 4 ? 5 : 1; bool hot = r == 2 && c == 2 || r == 3 && c > 0 && c < 4; /* the four that move in a game */ double x = x0 + c * w, y = y0 + r * h; d.DrawGeometry(hot ? hotB : capB, null, Plate(V(x + w * .1, y + h * .08, z + .16), V(w * (wide - .2), 0, 0), V(0, h * .72, 0), .12)); c += wide;
            }
        }
        void Screen(DrawingContext d)
        {
            bool one = kind == "aio"; double low = one ? 2 : 2.4, high = one ? 8.6 : 7.8, thick = one ? .7 : .4, x0 = -4.8, x1 = one ? 7.2 : 8.2; Rest(d, -.2, 3.6, -1.6, 1.8); Box(d, .1, 3.3, -1.4, 1.4, 0, .22, .6, sideB, frontB, topB); Box(d, 1.2, 2.2, -.9, -.5, .2, low + 1, .1, sideB, frontB, topB); Box(d, x0, x1, -thick, 0, low, low + high, .1, sideB, bedB, topB); d.DrawGeometry(bedB, rim, Plate(V(x0, .01, low), V(x1 - x0, 0, 0), V(0, 0, high), .25)); Picture(d);
        }
        /// The side of glass is the one that is seen, with the parts behind it: they are the ones any case has, and none is said to be the one of this computer.
        void Tower(DrawingContext d)
        {
            const double x0 = -12.2, x1 = -8, y0 = -5.2, y1 = 4.6, high = 11; Rest(d, x0 - .4, x1 + .3, y0, y1 + .6); Box(d, x0, x1, y0, y1, .25, high, .35, bedB, frontB, topB); double x = x0; Vector3 u = V(0, 1, 0), v = V(0, 0, 1);
            Func<double, double, double, double, double, Geometry> on = delegate(double y, double z, double w, double h, double r) { return Plate(V(x, y, z), V(0, w, 0), V(0, 0, h), r); }; d.DrawGeometry(boardB, null, on(-4.3, 3, 6.1, 7, .2)); d.DrawGeometry(partB, null, on(y0 + .35, .7, y1 - y0 - .7, 1.9, .15));
            Ring(d, V(x, -1.5, 8), u, v, 1.35, bedB, Line(C(0xFFD400), .2 * k)); Ring(d, V(x, -1.5, 8), u, v, .5, partB, null); for (int i = 0; i < 4; i++) { d.DrawGeometry(partB, null, on(.45 + i * .38, 6.7, .26, 2.6, .05)); d.DrawGeometry(ringB, null, on(.45 + i * .38, 9.1, .26, .3, .05)); } d.DrawGeometry(partB, rim, on(-4, 3.7, 7, 1.7, .2)); d.DrawGeometry(lilacB, null, on(-3.7, 4.98, 6.4, .24, .05)); for (int i = 0; i < 3; i++) Ring(d, V(x, -2.8 + i * 2.25, 4.4), u, v, .56, bedB, Line(C(0x8B8E97), .06 * k));
            d.DrawGeometry(Fall(Color.FromArgb(38, 255, 255, 255), Color.FromArgb(4, 255, 255, 255), 60), rim, on(y0 + .25, .5, y1 - y0 - .5, high - .75, .25)); for (int i = 0; i < 3; i++) { Vector3 at = V((x0 + x1) / 2, y1 + .01, 2.2 + i * 3.3); Ring(d, at, V(1, 0, 0), v, 1.42, bedB, Line(C(0xB9BCC4), .16 * k)); Ring(d, at, V(1, 0, 0), v, .42, partB, null); for (int b = 0; b < 7; b++) { double a = b * Math.PI * 2 / 7; Vector3 p = at + V(Math.Cos(a) * .5, 0, Math.Sin(a) * .5), q = at + V(Math.Cos(a + .5) * 1.15, 0, Math.Sin(a + .5) * 1.15); d.DrawLine(Line(C(0x6A6D75), .22 * k), See(p.X, p.Y, p.Z), See(q.X, q.Y, q.Z)); } }
        }
    }
}
