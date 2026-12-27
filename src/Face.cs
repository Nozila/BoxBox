using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    /// The assistant: the mark of Box Box with a face. Its eyes follow the pointer, the body depends on the Form and the
    /// expression comes from Mind. Everything moves on springs, so any change can interrupt another. It draws often only
    /// while something moves, and not at all while Awake is false.
    public sealed class Face : FrameworkElement
    {
        struct Spring { public double At, Speed; public void Step(double to, double stiff, double damp, double t) { Speed += ((to - At) * stiff - Speed * damp) * t; At += Speed * t; } public void Set(double v) { At = v; Speed = 0; } }
        [StructLayout(LayoutKind.Sequential)] struct Dot { public int X, Y; } [DllImport("user32")] static extern bool GetCursorPos(out Dot p);
        public static Color Of(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        static Brush Glow(uint a, uint b) { LinearGradientBrush s = new LinearGradientBrush(Of(a), Of(b), 90); s.Freeze(); return s; } static Brush Flat(uint a) { SolidColorBrush s = new SolidColorBrush(Of(a)); s.Freeze(); return s; }
        static uint Mix(uint a, uint b, double k) { uint r = 0; for (int s = 0; s < 24; s += 8) r |= (uint)((a >> s & 255) * (1 - k) + (b >> s & 255) * k) << s; return r; }
        static Geometry Shape(double[] p) { StreamGeometry s = new StreamGeometry(); s.FillRule = FillRule.EvenOdd; using (StreamGeometryContext c = s.Open()) { c.BeginFigure(new Point(p[0], p[1]), true, true); for (int i = 2; i < p.Length; i += 2) c.LineTo(new Point(p[i], p[i + 1]), true, true); } s.Freeze(); return s; }

        readonly DrawingVisual back = new DrawingVisual(), under = new DrawingVisual(), core = new DrawingVisual(), front = new DrawingVisual(), over = new DrawingVisual(), eyes = new DrawingVisual(); readonly Visual[] all; readonly RotateTransform turn = new RotateTransform(); readonly ScaleTransform grow = new ScaleTransform(1, 1), beat = new ScaleTransform(1, 1); readonly TranslateTransform lean = new TranslateTransform(), moon = new TranslateTransform();
        readonly Transform still; readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); readonly Stopwatch clock = new Stopwatch(); readonly Random luck = new Random(); Spring lookX, lookY, open, size, twist, bob, aim, air; double fan, spin, spun, blinkAt = 2, now, stillSince, glanceX, glanceY, glanceAt = 5, melt, loud, orbit = .6; Dot pointer; Mood mood, shown; bool awake, hover, closing; string drawn; Size area;
        Form form = Form.All[0]; Skin skin = Palette.All[0].Dark; Brush main, second, head, rim, lit, hot, ash, ink, whole; // whole: the main color running over all the bars together
        public Face()
        {
            all = new Visual[] { back, under, core, front, over, eyes }; TransformGroup t = new TransformGroup(); t.Children.Add(grow); t.Children.Add(turn); t.Children.Add(lean); back.Transform = t; t = new TransformGroup(); t.Children.Add(beat); t.Children.Add(lean); core.Transform = t; TransformGroup f = new TransformGroup(); f.Children.Add(grow); f.Children.Add(lean); front.Transform = f; TransformGroup m = new TransformGroup(); m.Children.Add(moon); m.Children.Add(grow); m.Children.Add(lean); under.Transform = over.Transform = still = m; eyes.Transform = lean;
            foreach (Visual v in all) AddVisualChild(v); over.Transform = back.Transform; Paint(); open.Set(1); size.Set(1); timer.Tick += delegate { Tick(); }; IsVisibleChanged += delegate { Run(); }; Unloaded += delegate { timer.Stop(); };
        }
        protected override int VisualChildrenCount { get { return all == null ? 0 : all.Length; } } protected override Visual GetVisualChild(int i) { return all[i]; }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }
        protected override Size ArrangeOverride(Size s) { area = s; Body(); Look(); return s; }
        double K { get { return Math.Min(area.Width, area.Height) / 512; } } Point Middle { get { return new Point(area.Width / 2, area.Height / 2); } }
        public void Dress(Form f, Skin s) { if (f == form && s == skin) return; form = f; skin = s; turn.Angle = 0; spun = 0; over.Transform = Wheel ? back.Transform : still; over.Opacity = 1; Paint(); drawn = null; Body(); Look(); }
        bool Wheel { get { return form.Turn == "wheel"; } }
        void Paint() { main = Wheel ? Flat(skin.Band(shown)) : Glow(skin.A1, skin.A2); LinearGradientBrush w = new LinearGradientBrush(Of(skin.A1), Of(skin.A2), new Point(0, -200), new Point(0, 200)); w.MappingMode = BrushMappingMode.Absolute; w.Freeze(); whole = w; second = Flat(skin.B); head = Glow(skin.Head1, skin.Head2); rim = Glow(Mix(skin.Head1, 0xFFFFFF, .28), Mix(skin.Head2, 0xFFFFFF, .08)); lit = Glow(skin.Eye1, skin.Eye2); hot = Glow(Mix(skin.EyeHot, 0xFFFFFF, .35), skin.EyeHot); ash = Glow(Mix(skin.Eye2, skin.Head1, .45), Mix(skin.Eye2, skin.Head2, .55)); ink = Glow(skin.EyeOnBody(true), skin.EyeOnBody(false)); }
        void Draw(DrawingVisual v, List<Piece> l, double k, bool edge)
        {
            using (DrawingContext d = v.RenderOpen()) { d.PushTransform(new TranslateTransform(Middle.X, Middle.Y)); d.PushTransform(new ScaleTransform(k, k)); if (form.Turn == "wave") foreach (double[] p in Form.Waves(melt, loud)) d.DrawGeometry(whole, null, Shape(p)); else foreach (Piece p in l) d.DrawGeometry(p.Role == 'a' ? main : p.Role == 'b' ? second : head, p.Role == 'h' && edge ? new Pen(rim, 5) : null, Shape(form.Turn == "melt" ? Form.Melt(melt) : p.P)); }
        }
        void Body()
        {
            double k = K; if (k <= 0) return; if (Wheel) { Round(k); return; } Point c = Middle; turn.CenterX = grow.CenterX = beat.CenterX = c.X; turn.CenterY = grow.CenterY = beat.CenterY = c.Y; Draw(back, form.Back, k, false); Draw(core, form.Core, k, true); Draw(front, form.Front, k, false);
            back.CacheMode = form.Turn == "fan" ? new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX * 1.5) : null; foreach (DrawingVisual v in new DrawingVisual[] { under, over }) using (DrawingContext d = v.RenderOpen()) if (form.Turn == "orbit") d.DrawEllipse(main, new Pen(second, 0), c, 30 * k, 30 * k); Moon(); drawn = null;
        }
        /// The tyre: the rubber never turns, so that it can sit on the floor when it goes flat; only the bands do.
        void Round(double k)
        {
            Point c = Middle; turn.CenterX = grow.CenterX = beat.CenterX = c.X; turn.CenterY = grow.CenterY = beat.CenterY = c.Y; moon.X = moon.Y = 0; under.Opacity = 1; back.CacheMode = null; using (core.RenderOpen()) { } using (front.RenderOpen()) { } using (back.RenderOpen()) { } double e = Math.Max(0, Math.Min(1, air.At));
            using (DrawingContext d = under.RenderOpen()) { d.PushTransform(new TranslateTransform(c.X, c.Y)); d.PushTransform(new ScaleTransform(k, k)); d.DrawGeometry(head, null, Shape(Form.Tread(e))); }
            using (DrawingContext d = over.RenderOpen()) { d.PushTransform(new TranslateTransform(c.X, c.Y - Form.Lift * e * k)); d.PushTransform(new ScaleTransform(k * (1 - .02 * e), k * (1 - Form.Squash * e))); foreach (Piece p in form.Front) d.DrawGeometry(main, null, Shape(p.P)); } drawn = null;
        }
        void Moon() { if (form.Turn != "orbit") return; double[] p = Form.OnOrbit(orbit, 1.015); moon.X = p[0] * K; moon.Y = p[1] * K; bool near = Math.Sin(orbit) > 0; over.Opacity = near ? 1 : 0; under.Opacity = near ? 0 : 1; }

        /// The window decides the mood; the face changes behind a blink, the way a person would.
        public Mood Mood { get { return mood; } set { if (mood == value) return; mood = value; if (!awake) { Settle(); return; } closing = true; if (value == Mood.Startled) size.Speed += 2.4; else if (value == Mood.Happy || value == Mood.Better) { size.Speed += 1.6; twist.Speed += 420; if (Wheel) bob.Speed -= 300; } else if (value == Mood.Record) { size.Speed += 2.6; twist.Speed += 900; bob.Speed -= 620; } Run(); } }
        public double Fan { set { if (Math.Abs(value - fan) < 40) return; fan = value; Run(); } }
        public bool Hover { set { hover = value; Run(); } }
        /// Clicked: a hop, and a turn that leaves the body where it was.
        public void Poke() { if (!awake) return; size.Speed -= 2.2; twist.At -= form.Turn == "fan" || Wheel ? 180 : form.Turn == "gaze" ? 360 : 14; bob.Speed -= 260; closing = true; Run(); }
        /// Once, when the window opens.
        public void Unfold() { if (!awake) return; size.Set(.3); twist.Set(form.Turn == "fan" || form.Turn == "gaze" || Wheel ? -180 : -20); open.Set(0); Run(); }
        public bool Awake { get { return awake; } set { if (awake == value) return; awake = value; if (!awake) { timer.Stop(); clock.Reset(); Settle(); } else Run(); } }
        void Run() { if (!awake || !IsVisible) { timer.Stop(); return; } if (!clock.IsRunning) { clock.Reset(); clock.Start(); now = 0; blinkAt = 1.5; glanceAt = 4; stillSince = 0; } timer.Interval = TimeSpan.FromMilliseconds(33); if (!timer.IsEnabled) timer.Start(); }
        void Settle() { shown = mood; closing = false; air.Set(shown == Mood.Hurt ? 1 : 0); spun = spin = 0; if (Wheel) { Paint(); turn.Angle = 0; } Goal g = Aim(shown); lookX.Set(g.X); lookY.Set(g.Y); open.Set(g.Open); size.Set(g.Size); twist.Set(0); bob.Set(0); aim.Set(0); if (form.Turn == "gaze") turn.Angle = 0; Body(); Look(); }

        struct Goal { public double Open, Size, X, Y, Tilt; public bool Free; } // Free: the eyes are free to follow the pointer
        static Goal Aim(Mood m)
        {
            Goal g = new Goal(); g.Open = 1; g.Size = 1; g.Free = true; if (m == Mood.Asleep) { g.Open = .1; g.Size = .93; g.Y = .55; g.Free = false; } else if (m == Mood.Focus) g.Open = .7; else if (m == Mood.Hot) { g.Open = .86; g.Size = 1.03; } else if (m == Mood.Startled) { g.Open = 1.22; g.Size = 1.05; } else if (m == Mood.Hurt) { g.Size = .94; g.Y = .4; g.Tilt = 14; g.Free = false; } else if (m == Mood.Happy || m == Mood.Better) g.Size = 1.04; else if (m == Mood.Record) g.Size = 1.07; else if (m == Mood.Listening) { g.Open = 1.08; g.Size = 1.03; } else if (m == Mood.Thinking) { g.Y = -.6; g.X = .5; g.Free = false; } return g;
        }
        void Tick()
        {
            double at = clock.Elapsed.TotalSeconds, t = Math.Min(.11, at - now); now = at; if (t <= 0) return; Goal g = Aim(shown); double x = g.X, y = g.Y, side = 0; Dot p; if (GetCursorPos(out p) && (p.X != pointer.X || p.Y != pointer.Y)) { pointer = p; stillSince = now; glanceX = glanceY = 0; glanceAt = now + 2.5; }
            if (g.Free && PresentationSource.FromVisual(this) != null) { Point c = PointToScreen(Middle); double dx = pointer.X - c.X, dy = pointer.Y - c.Y, far = Math.Sqrt(dx * dx + dy * dy); x = dx / (far + 150); y = dy / (far + 150); if (now > glanceAt) { glanceAt = now + 1.4 + luck.NextDouble() * 3; bool back = glanceX != 0; glanceX = back ? 0 : (luck.NextDouble() - .5) * 1.1; glanceY = back ? 0 : (luck.NextDouble() - .5) * .5; } if (now - stillSince > 2.5) { x += glanceX; y += glanceY; } side = Math.Max(-34, Math.Min(34, y * 42)); }
            else if (shown == Mood.Thinking) { x = Math.Sin(now * 1.7) * .7; y = -.45 + Math.Cos(now * 1.7) * .25; }
            if (!closing && now > blinkAt && shown != Mood.Asleep) { closing = true; blinkAt = now + (luck.NextDouble() < .18 ? .28 : 2.4 + luck.NextDouble() * 4); }
            if (Wheel) g.Tilt = 0; double lid = closing ? -.05 : g.Open + (shown == Mood.Listening ? .1 * Math.Sin(now * 9) : 0) + (hover && shown != Mood.Asleep ? .12 : 0), breath = Math.Sin(now * (shown == Mood.Hot ? 7 : shown == Mood.Asleep ? 1.3 : 2)) * (shown == Mood.Hot ? .014 : .008); int parts = Math.Max(4, (int)Math.Ceiling(t / .009)); for (int i = 0; i < parts; i++) { double q = t / parts; lookX.Step(Math.Max(-1, Math.Min(1, x)), 190, 24, q); lookY.Step(Math.Max(-1, Math.Min(1, y)), 190, 24, q); open.Step(lid, closing ? 1500 : 620, closing ? 76 : 34, q); size.Step(g.Size + breath + (hover ? .05 : 0), 260, 15, q); twist.Step(g.Tilt, 90, 11, q); bob.Step(0, 240, 14, q); aim.Step(side, 60, 13, q); air.Step(shown == Mood.Hurt ? 1 : 0, 70, 15, q); }
            if (closing && open.At <= .08) { closing = false; if (shown != mood) { shown = mood; drawn = null; if (Wheel) { Paint(); Round(K); } } }
            bool turning = fan > 200 && shown != Mood.Hurt && shown != Mood.Asleep; spin += ((turning ? Math.Max(8, Math.Min(46, fan / 140)) : 0) - spin) * Math.Min(1, t * 1.5); if (form.Turn == "fan") spun = (spun + spin * t) % 360; turn.Angle = form.Turn == "gaze" ? aim.At + twist.At : form.Turn == "fan" ? spun + twist.At : twist.At * .35;
            if (Wheel)
            {
                // It spins while it works. When it stops, the bands go on to the nearest place where they are at the sides, which comes twice in a turn.
                spin += ((shown == Mood.Thinking ? 420 : 0) - spin) * Math.Min(1, t * (shown == Mood.Thinking ? 3 : 7)); if (shown == Mood.Thinking) spun = (spun + spin * t) % 360; else if (spun > 0) { double rest = Math.Ceiling(spun / 180) * 180; spun += Math.Max(24, (rest - spun) * 7) * t; if (spun >= rest) spun = 0; } turn.Angle = spun + twist.At; if (Math.Abs(air.Speed) > .01) Round(K);
            }
            if (form.Turn == "melt") { melt += t * (shown == Mood.Hot ? 3.4 : shown == Mood.Asleep ? .35 : 1.1); Draw(back, form.Back, K, false); } else if (form.Turn == "wave") { double want = shown == Mood.Hot ? .9 : shown == Mood.Thinking || shown == Mood.Happy || shown == Mood.Startled ? .7 : shown == Mood.Focus ? .4 : shown == Mood.Asleep || shown == Mood.Hurt ? .04 : .2; loud += ((hover ? Math.Max(want, .6) : want) - loud) * Math.Min(1, t * 4); melt += t * (shown == Mood.Asleep ? .3 : .55 + loud * .5); Draw(back, form.Back, K, false); } else if (form.Turn == "orbit" && shown != Mood.Hurt) { orbit = (orbit + t * (shown == Mood.Asleep ? .15 : .5 + spin / 40)) % (2 * Math.PI); Moon(); }
            grow.ScaleX = grow.ScaleY = Math.Max(.05, size.At); beat.ScaleX = beat.ScaleY = Math.Max(.05, 1 + (size.At - 1) * .55); lean.X = lookX.At * 9 * K; lean.Y = lookY.At * 7 * K + bob.At * K; Look();
            bool lively = closing || Math.Abs(lookX.Speed) + Math.Abs(lookY.Speed) > .05 || Math.Abs(open.Speed) > .05 || Math.Abs(size.Speed) > .06 || Math.Abs(twist.Speed) > 2 || Math.Abs(bob.Speed) > 2 || Math.Abs(aim.Speed) > 2 || Math.Abs(air.Speed) > .02 || Wheel && spun > 0 || shown == Mood.Thinking || shown == Mood.Listening || hover, slides = form.Turn == "fan" ? spin > 1 : form.Turn == "orbit" || form.Turn == "melt" || form.Turn == "wave"; int wait = lively ? 33 : slides && shown != Mood.Asleep || shown == Mood.Hot ? 50 : 100; if (timer.Interval.Milliseconds != wait) timer.Interval = TimeSpan.FromMilliseconds(wait);
        }
        void Look()
        {
            double k = K; if (k <= 0) return; double e = Math.Max(.06, open.At), x = lookX.At, y = lookY.At; string key = shown + "|" + air.At.ToString("0.00") + "|" + e.ToString("0.00") + "|" + x.ToString("0.00") + "|" + y.ToString("0.00") + "|" + k.ToString("0.0000"); if (key == drawn) return; drawn = key;
            using (DrawingContext d = eyes.RenderOpen())
            {
                bool dark = form.DarkEyes; double big = form.EyeWide / 50; Brush b = dark ? ink : shown == Mood.Hot ? hot : !Wheel && (shown == Mood.Asleep || shown == Mood.Hurt) ? ash : lit; d.PushTransform(new TranslateTransform(area.Width / 2 + x * 34 * form.Roam * k, area.Height / 2 + (form.EyeTop + y * 28 - 4 - (Wheel ? Form.Lift * Math.Max(0, air.At) : 0)) * k)); d.PushTransform(new ScaleTransform(k, k)); Pen pen = new Pen(b, 32 * big); pen.StartLineCap = pen.EndLineCap = PenLineCap.Round; pen.LineJoin = PenLineJoin.Round;
                for (int side = -1; side <= 1; side += 2)
                {
                    // The eye that is turned away looks a little narrower, which gives the ball its roundness.
                    double w = form.EyeWide * (1 - .16 * Math.Max(0, side * x)), h = Math.Max(9, form.EyeHigh * e), c = side * form.Apart * (1 - .06 * Math.Abs(x));
                    if ((shown == Mood.Happy || shown == Mood.Better || shown == Mood.Record) && e > .4) { StreamGeometry a = new StreamGeometry(); using (StreamGeometryContext q = a.Open()) { double lift = 34 * big * Math.Min(1, e), half = (Wheel ? 29 : 34) * big; q.BeginFigure(new Point(c - half, lift * .45), false, false); q.QuadraticBezierTo(new Point(c, -lift * 1.6), new Point(c + half, lift * .45), true, true); } d.DrawGeometry(null, new Pen(b, (k < .12 ? 22 : 17) * big) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, a); }
                    else if (shown == Mood.Hurt && Wheel && e > .4) { double r = 30 * big, slope = side * 9; StreamGeometry a = new StreamGeometry(); using (StreamGeometryContext q = a.Open()) { q.BeginFigure(new Point(c - r, -slope), false, false); q.QuadraticBezierTo(new Point(c, 26 * big), new Point(c + r, slope), true, true); } d.DrawGeometry(null, new Pen(b, 24 * big) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, a); }
                    else if (shown == Mood.Hurt && e > .4) { double r = 26 * big; d.DrawLine(pen, new Point(c - r, -r), new Point(c + r, r)); d.DrawLine(pen, new Point(c + r, -r), new Point(c - r, r)); }
                    else
                    {
                        Geometry eye = new RectangleGeometry(new Rect(c - w / 2, -h / 2, w, h), Math.Min(w, h) / 2, Math.Min(w, h) / 2);
                        if (shown == Mood.Hot && e > .4) { double low = h * .30, high = h * .02; StreamGeometry lid = new StreamGeometry(); using (StreamGeometryContext q = lid.Open()) { double outer = c + side * (w / 2 + 6), inner = c - side * (w / 2 + 6); q.BeginFigure(new Point(outer, -h / 2 + low), true, true); q.LineTo(new Point(inner, -h / 2 + high), false, false); q.LineTo(new Point(inner, h), false, false); q.LineTo(new Point(outer, h), false, false); } eye = Geometry.Combine(eye, lid, GeometryCombineMode.Intersect, null); }
                        d.DrawGeometry(b, null, eye);
                    }
                }
            }
        }
    }
}
