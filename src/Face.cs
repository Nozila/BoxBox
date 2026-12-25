using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Cerne
{
    /// The assistant: the mark of Cerne with a face. Its eyes follow the pointer, the blades are its body, and the
    /// expression comes from Mind. Everything moves on springs, so any change can interrupt another. It draws often only
    /// while something moves, and not at all while Awake is false.
    public sealed class Face : FrameworkElement
    {
        struct Spring { public double At, Speed; public void Step(double to, double stiff, double damp, double t) { Speed += ((to - At) * stiff - Speed * damp) * t; At += Speed * t; } public void Set(double v) { At = v; Speed = 0; } }
        [StructLayout(LayoutKind.Sequential)] struct Dot { public int X, Y; } [DllImport("user32")] static extern bool GetCursorPos(out Dot p);
        static readonly Geometry Blade = Make(); static readonly Brush Deep = Solid(31, 91, 255), Pale = Solid(76, 155, 255);
        static readonly Brush Ember = Glow(255, 170, 84, 255, 106, 43), Flame = Glow(255, 122, 100, 255, 52, 48), Ash = Glow(196, 120, 78, 160, 84, 48), Head = Glow(44, 47, 58, 13, 14, 18), Rim = Glow(96, 104, 126, 34, 37, 46);
        static Brush Glow(byte r, byte g, byte b, byte r2, byte g2, byte b2) { LinearGradientBrush s = new LinearGradientBrush(Color.FromRgb(r, g, b), Color.FromRgb(r2, g2, b2), 90); s.Freeze(); return s; }
        static Brush Solid(byte r, byte g, byte b) { SolidColorBrush s = new SolidColorBrush(Color.FromRgb(r, g, b)); s.Freeze(); return s; }
        static Geometry Make()
        {
            const double gap = Mark.Gap, a = Mark.Blade / 2, far = -gap - 2 * a; StreamGeometry s = new StreamGeometry(); using (StreamGeometryContext c = s.Open()) { c.BeginFigure(new Point(-gap - a, far), true, true); c.LineTo(new Point(-gap, far), true, true); c.LineTo(new Point(-gap, -gap - a), true, true); c.ArcTo(new Point(-gap - a, -gap), new Size(a, a), 0, false, SweepDirection.Clockwise, true, true); c.ArcTo(new Point(far, -gap - a), new Size(a, a), 0, false, SweepDirection.Clockwise, true, true); c.ArcTo(new Point(-gap - a, far), new Size(a, a), 0, false, SweepDirection.Clockwise, true, true); }
            Geometry g = Geometry.Combine(s, new EllipseGeometry(new Point(), Mark.Hole, Mark.Hole), GeometryCombineMode.Exclude, null); g.Freeze(); return g;
        }

        readonly DrawingVisual blades = new DrawingVisual(), core = new DrawingVisual(), eyes = new DrawingVisual(); readonly RotateTransform turn = new RotateTransform(); readonly ScaleTransform grow = new ScaleTransform(1, 1), beat = new ScaleTransform(1, 1); readonly TranslateTransform lean = new TranslateTransform();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); readonly Stopwatch clock = new Stopwatch(); readonly Random luck = new Random(); Spring lookX, lookY, open, size, twist, bob; double fan, spin, blinkAt = 2, now, stillSince, glanceX, glanceY, glanceAt = 5; Dot pointer; Mood mood, shown; bool awake, hover, closing; string drawn;
        public Face()
        {
            TransformGroup t = new TransformGroup(); t.Children.Add(grow); t.Children.Add(turn); t.Children.Add(lean); blades.Transform = t; t = new TransformGroup(); t.Children.Add(beat); t.Children.Add(lean); core.Transform = t; eyes.Transform = lean; foreach (Visual v in new Visual[] { blades, core, eyes }) AddVisualChild(v); open.Set(1); size.Set(1); timer.Tick += delegate { Tick(); }; IsVisibleChanged += delegate { Run(); }; Unloaded += delegate { timer.Stop(); };
        }
        protected override int VisualChildrenCount { get { return 3; } } protected override Visual GetVisualChild(int i) { return i == 0 ? blades : i == 1 ? core : eyes; }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }
        protected override Size ArrangeOverride(Size s) { area = s; Body(); Look(); return s; }
        Size area; double K { get { return Math.Min(area.Width, area.Height) / 512; } } Point Middle { get { return new Point(area.Width / 2, area.Height / 2); } }
        void Body()
        {
            double k = K; if (k <= 0) return; Point c = Middle; turn.CenterX = grow.CenterX = beat.CenterX = c.X; turn.CenterY = grow.CenterY = beat.CenterY = c.Y;
            using (DrawingContext d = blades.RenderOpen()) { d.PushTransform(new TranslateTransform(c.X, c.Y)); d.PushTransform(new ScaleTransform(k, k)); for (int i = 0; i < 4; i++) { d.DrawGeometry(i % 2 == 0 ? Deep : Pale, null, Blade); d.PushTransform(new RotateTransform(90)); } } blades.CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX * 1.5); Core(c, k);
        }
        void Core(Point c, double k) { using (DrawingContext d = core.RenderOpen()) d.DrawEllipse(Head, new Pen(Rim, 7 * k), c, (Mark.Core - 3.5) * k, (Mark.Core - 3.5) * k); drawn = null; }

        /// The window decides the mood; the face changes behind a blink, the way a person would.
        public Mood Mood { get { return mood; } set { if (mood == value) return; mood = value; if (!awake) { Settle(); return; } closing = true; if (value == Mood.Startled) size.Speed += 2.4; else if (value == Mood.Happy) { size.Speed += 1.6; twist.Speed += 420; } Run(); } }
        public double Fan { set { if (Math.Abs(value - fan) < 40) return; fan = value; Run(); } }
        public bool Hover { set { hover = value; Run(); } }
        /// Clicked: a hop and half a turn, which leaves the blades where they were.
        public void Poke() { if (!awake) return; size.Speed -= 2.2; twist.At -= 180; bob.Speed -= 260; closing = true; Run(); }
        /// Once, when the window opens.
        public void Unfold() { if (!awake) return; size.Set(.3); twist.Set(-180); open.Set(0); Run(); }
        public bool Awake { get { return awake; } set { if (awake == value) return; awake = value; if (!awake) { timer.Stop(); clock.Reset(); Settle(); } else Run(); } }
        void Run() { if (!awake || !IsVisible) { timer.Stop(); return; } if (!clock.IsRunning) { clock.Reset(); clock.Start(); now = 0; blinkAt = 1.5; glanceAt = 4; stillSince = 0; } timer.Interval = TimeSpan.FromMilliseconds(33); if (!timer.IsEnabled) timer.Start(); }
        void Settle() { shown = mood; closing = false; Goal g = Aim(shown); lookX.Set(g.X); lookY.Set(g.Y); open.Set(g.Open); size.Set(g.Size); twist.Set(0); bob.Set(0); Body(); Look(); }

        struct Goal { public double Open, Size, X, Y, Tilt; public bool Free; } // Free: the eyes are free to follow the pointer
        static Goal Aim(Mood m)
        {
            Goal g = new Goal(); g.Open = 1; g.Size = 1; g.Free = true; if (m == Mood.Asleep) { g.Open = .1; g.Size = .93; g.Y = .55; g.Free = false; } else if (m == Mood.Focus) g.Open = .7; else if (m == Mood.Hot) { g.Open = .86; g.Size = 1.03; } else if (m == Mood.Startled) { g.Open = 1.22; g.Size = 1.05; } else if (m == Mood.Hurt) { g.Size = .94; g.Y = .4; g.Tilt = 14; g.Free = false; } else if (m == Mood.Happy) g.Size = 1.04; else if (m == Mood.Thinking) { g.Y = -.6; g.X = .5; g.Free = false; } return g;
        }
        void Tick()
        {
            double at = clock.Elapsed.TotalSeconds, t = Math.Min(.06, at - now); now = at; if (t <= 0) return; Goal g = Aim(shown); double x = g.X, y = g.Y; Dot p; if (GetCursorPos(out p) && (p.X != pointer.X || p.Y != pointer.Y)) { pointer = p; stillSince = now; glanceX = glanceY = 0; glanceAt = now + 2.5; }
            if (g.Free && PresentationSource.FromVisual(this) != null) { Point c = PointToScreen(Middle); double dx = pointer.X - c.X, dy = pointer.Y - c.Y, far = Math.Sqrt(dx * dx + dy * dy); x = dx / (far + 150); y = dy / (far + 150); if (now > glanceAt) { glanceAt = now + 1.4 + luck.NextDouble() * 3; bool back = glanceX != 0; glanceX = back ? 0 : (luck.NextDouble() - .5) * 1.1; glanceY = back ? 0 : (luck.NextDouble() - .5) * .5; } if (now - stillSince > 2.5) { x += glanceX; y += glanceY; } }
            else if (shown == Mood.Thinking) { x = Math.Sin(now * 1.7) * .7; y = -.45 + Math.Cos(now * 1.7) * .25; }
            if (!closing && now > blinkAt && shown != Mood.Asleep) { closing = true; blinkAt = now + (luck.NextDouble() < .18 ? .28 : 2.4 + luck.NextDouble() * 4); }
            double lid = closing ? -.05 : g.Open + (hover && shown != Mood.Asleep ? .12 : 0), breath = Math.Sin(now * (shown == Mood.Hot ? 7 : shown == Mood.Asleep ? 1.3 : 2)) * (shown == Mood.Hot ? .014 : .008); for (int i = 0; i < 4; i++) { double q = t / 4; lookX.Step(Math.Max(-1, Math.Min(1, x)), 190, 24, q); lookY.Step(Math.Max(-1, Math.Min(1, y)), 190, 24, q); open.Step(lid, closing ? 1500 : 620, closing ? 76 : 34, q); size.Step(g.Size + breath + (hover ? .05 : 0), 260, 15, q); twist.Step(g.Tilt, 90, 11, q); bob.Step(0, 240, 14, q); }
            if (closing && open.At <= .08) { closing = false; if (shown != mood) { shown = mood; Core(Middle, K); } }
            bool turning = fan > 200 && shown != Mood.Hurt && shown != Mood.Asleep; spin += ((turning ? Math.Max(8, Math.Min(46, fan / 140)) : 0) - spin) * Math.Min(1, t * 1.5); turn.Angle = (turn.Angle - lastTwist + spin * t + twist.At) % 360; lastTwist = twist.At; grow.ScaleX = grow.ScaleY = Math.Max(.05, size.At); beat.ScaleX = beat.ScaleY = Math.Max(.05, 1 + (size.At - 1) * .55); lean.X = lookX.At * 9 * K; lean.Y = lookY.At * 7 * K + bob.At * K; Look();
            bool lively = closing || Math.Abs(lookX.Speed) + Math.Abs(lookY.Speed) > .05 || Math.Abs(open.Speed) > .05 || Math.Abs(size.Speed) > .06 || Math.Abs(twist.Speed) > 2 || Math.Abs(bob.Speed) > 2 || shown == Mood.Thinking || hover; int wait = lively ? 33 : spin > 1 || shown == Mood.Hot ? 50 : 100; if (timer.Interval.Milliseconds != wait) timer.Interval = TimeSpan.FromMilliseconds(wait);
        }
        double lastTwist;
        void Look()
        {
            double k = K; if (k <= 0) return; double e = Math.Max(.06, open.At), x = lookX.At, y = lookY.At; string key = shown + "|" + e.ToString("0.00") + "|" + x.ToString("0.00") + "|" + y.ToString("0.00") + "|" + k.ToString("0.0000"); if (key == drawn) return; drawn = key;
            using (DrawingContext d = eyes.RenderOpen())
            {
                d.PushTransform(new TranslateTransform(area.Width / 2 + x * 34 * k, area.Height / 2 + (y * 28 - 4) * k)); d.PushTransform(new ScaleTransform(k, k)); Brush lit = shown == Mood.Hot ? Flame : shown == Mood.Asleep || shown == Mood.Hurt ? Ash : Ember; Pen pen = new Pen(lit, 32); pen.StartLineCap = pen.EndLineCap = PenLineCap.Round; pen.LineJoin = PenLineJoin.Round;
                for (int side = -1; side <= 1; side += 2)
                {
                    // The eye that is turned away looks a little narrower, which gives the ball its roundness.
                    double w = Mark.EyeWide * (1 - .16 * Math.Max(0, side * x)), h = Mark.EyeHigh * e, c = side * Mark.EyeApart * (1 - .06 * Math.Abs(x));
                    if (shown == Mood.Happy && e > .4) { StreamGeometry a = new StreamGeometry(); using (StreamGeometryContext q = a.Open()) { double lift = 36 * Math.Min(1, e); q.BeginFigure(new Point(c - 33, lift * .45), false, false); q.QuadraticBezierTo(new Point(c, -lift * 1.6), new Point(c + 33, lift * .45), true, true); } d.DrawGeometry(null, pen, a); }
                    else if (shown == Mood.Hurt && e > .4) { double r = 27; d.DrawLine(pen, new Point(c - r, -r), new Point(c + r, r)); d.DrawLine(pen, new Point(c + r, -r), new Point(c - r, r)); }
                    else
                    {
                        Geometry eye = new RectangleGeometry(new Rect(c - w / 2, -h / 2, w, h), Math.Min(w, h) / 2, Math.Min(w, h) / 2);
                        if (shown == Mood.Hot && e > .4) { double low = h * .30, high = h * .02; StreamGeometry lid = new StreamGeometry(); using (StreamGeometryContext q = lid.Open()) { double outer = c + side * (w / 2 + 6), inner = c - side * (w / 2 + 6); q.BeginFigure(new Point(outer, -h / 2 + low), true, true); q.LineTo(new Point(inner, -h / 2 + high), false, false); q.LineTo(new Point(inner, h), false, false); q.LineTo(new Point(outer, h), false, false); } eye = Geometry.Combine(eye, lid, GeometryCombineMode.Intersect, null); }
                        d.DrawGeometry(lit, null, eye);
                    }
                }
            }
        }
    }
}
