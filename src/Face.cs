using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    /// The assistant: the mark of Box Box with a face. Its pupils follow the pointer, the tyre rolls while it thinks and the expression comes from
    /// Mind. Everything moves on springs, so any change can interrupt another. It draws often only while something moves; with the pointer still it
    /// settles, and then it only looks at where the pointer is a few times a second. While Awake is false it does nothing at all.
    public sealed class Face : FrameworkElement
    {
        struct Spring { public double At, Speed; public void Step(double to, double stiff, double damp, double t) { Speed += ((to - At) * stiff - Speed * damp) * t; At += Speed * t; } public void Set(double v) { At = v; Speed = 0; } public bool Still(double to) { return Math.Abs(Speed) < .004 && Math.Abs(At - to) < .002; } }
        [StructLayout(LayoutKind.Sequential)] struct Dot { public int X, Y; } [DllImport("user32")] static extern bool GetCursorPos(out Dot p);
        public static Color Of(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        static Brush Glow(uint a, uint b) { LinearGradientBrush s = new LinearGradientBrush(Of(a), Of(b), 90); s.Freeze(); return s; } static Brush Flat(uint a) { SolidColorBrush s = new SolidColorBrush(Of(a)); s.Freeze(); return s; }
        static void Add(StreamGeometryContext c, double[] p) { c.BeginFigure(new Point(p[0], p[1]), true, true); for (int i = 2; i < p.Length; i += 2) c.LineTo(new Point(p[i], p[i + 1]), true, true); }
        static Geometry Shape(params double[][] all) { StreamGeometry s = new StreamGeometry(); s.FillRule = FillRule.EvenOdd; using (StreamGeometryContext c = s.Open()) foreach (double[] p in all) Add(c, p); s.Freeze(); return s; }

        readonly DrawingVisual rubber = new DrawingVisual(), bands = new DrawingVisual(), eyes = new DrawingVisual(); readonly Visual[] all; readonly RotateTransform turn = new RotateTransform(); readonly ScaleTransform grow = new ScaleTransform(1, 1); readonly TranslateTransform lean = new TranslateTransform();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); readonly Stopwatch clock = new Stopwatch(); readonly Random luck = new Random(); Spring lookX, lookY, open, size, twist, bob, air; double spin, spun, blinkAt = 2, now, stillSince, busyAt, glanceX, glanceY, glanceAt = 5, voice; Dot pointer; Mood mood, shown; bool awake, hover, closing, rested; string drawn; Size area; Point? watch;
        Form form = Form.All[0]; Skin skin = Palette.All[0].Dark; Stare stare = Stare.Of(Mood.Calm).Copy(); Brush main, head, lit, hot;
        /// Ticks that drew something, for whoever measures.
        internal int Draws;
        public Face()
        {
            all = new Visual[] { rubber, bands, eyes }; TransformGroup w = new TransformGroup(); w.Children.Add(grow); w.Children.Add(lean); rubber.Transform = eyes.Transform = w; TransformGroup b = new TransformGroup(); b.Children.Add(turn); b.Children.Add(grow); b.Children.Add(lean); bands.Transform = b;
            foreach (Visual v in all) AddVisualChild(v); Paint(); open.Set(1); size.Set(1); timer.Tick += delegate { Tick(); }; IsVisibleChanged += delegate { Run(); }; Unloaded += delegate { timer.Stop(); };
        }
        protected override int VisualChildrenCount { get { return all == null ? 0 : all.Length; } } protected override Visual GetVisualChild(int i) { return all[i]; }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }
        protected override Size ArrangeOverride(Size s) { area = s; Body(); Put(); Look(); return s; }
        double K { get { return Math.Min(area.Width, area.Height) / 512; } } Point Middle { get { return new Point(area.Width / 2, area.Height / 2); } }
        Form Now_ { get { return Math.Min(area.Width, area.Height) <= Form.Little ? form.Tiny : form; } }
        public void Dress(Form f, Skin s) { if (f == form && s == skin) return; form = f; skin = s; Paint(); drawn = null; Body(); Look(); }
        void Paint() { main = Flat(skin.Band(shown)); head = Glow(skin.Head1, skin.Head2); lit = Glow(skin.Eye1, skin.Eye2); hot = Flat(skin.EyeHot); }
        /// The rubber never turns, so that it can sit on the floor when it goes flat; only the bands do.
        void Body()
        {
            double k = K; if (k <= 0) return; Point c = Middle; turn.CenterX = grow.CenterX = c.X; turn.CenterY = grow.CenterY = c.Y; double e = Math.Max(0, Math.Min(1, air.At));
            using (DrawingContext d = rubber.RenderOpen()) { d.PushTransform(new TranslateTransform(c.X, c.Y)); d.PushTransform(new ScaleTransform(k, k)); d.DrawGeometry(head, null, Shape(Form.Tread(e))); }
            using (DrawingContext d = bands.RenderOpen()) { d.PushTransform(new TranslateTransform(c.X, c.Y - Form.Lift * e * k)); d.PushTransform(new ScaleTransform(k * (1 - .02 * e), k * (1 - Form.Squash * e))); d.DrawGeometry(main, null, Shape(Now_.Bands)); } drawn = null;
        }

        /// The window decides the mood; the face changes behind a blink, the way a person would.
        public Mood Mood { get { return mood; } set { if (mood == value) return; mood = value; if (!awake) { Settle(); return; } closing = true; if (value == Mood.Startled) size.Speed += 2.4; else if (value == Mood.Happy || value == Mood.Better) { size.Speed += 1.6; twist.Speed += 420; bob.Speed -= 420; } else if (value == Mood.Record) { size.Speed += 2.6; twist.At -= 360; bob.Speed -= 900; } Run(); } }
        /// A place on the screen, in real pixels, to look at instead of the pointer. null: back to normal.
        public Point? Watch { get { return watch; } set { if (watch == value) return; watch = value; if (awake) Run(); } }
        /// Answers how loud who speaks is, 0 to 1. Asked only while it listens: the pupils grow with it.
        public Func<double> Hears;
        public bool Hover { set { hover = value; Run(); } }
        /// Clicked: a hop, and a turn that leaves the body where it was.
        public void Poke() { if (!awake) return; size.Speed -= 2.2; twist.At -= 180; bob.Speed -= 260; closing = true; Run(); }
        /// Once, when the window opens.
        public void Unfold() { if (!awake) return; size.Set(.3); twist.Set(-180); open.Set(0); Run(); }
        public bool Awake { get { return awake; } set { if (awake == value) return; awake = value; if (!awake) { timer.Stop(); clock.Reset(); Settle(); } else Run(); } }
        void Stir() { rested = false; busyAt = now; Pace(33); }
        void Pace(int ms) { if ((int)timer.Interval.TotalMilliseconds != ms) timer.Interval = TimeSpan.FromMilliseconds(ms); }
        void Run() { if (!awake || !IsVisible) { timer.Stop(); return; } if (!clock.IsRunning) { clock.Reset(); clock.Start(); now = 0; blinkAt = 1.5; glanceAt = 4; stillSince = 0; } Stir(); if (!timer.IsEnabled) timer.Start(); }
        void Settle() { shown = mood; closing = rested = false; air.Set(shown == Mood.Hurt ? 1 : 0); spun = spin = 0; Paint(); stare = Stare.Of(shown).Copy(); lookX.Set(stare.X); lookY.Set(stare.Y); open.Set(1); size.Set(Swell(shown)); twist.Set(0); bob.Set(0); turn.Angle = 0; Put(); Body(); Look(); }
        static double Swell(Mood m) { return m == Mood.Asleep ? .95 : m == Mood.Hurt ? .97 : m == Mood.Hot || m == Mood.Listening ? 1.02 : m == Mood.Startled || m == Mood.Happy || m == Mood.Better ? 1.03 : m == Mood.Record ? 1.04 : 1; }
        void Put() { grow.ScaleX = grow.ScaleY = Math.Max(.05, size.At); lean.X = lookX.At * 9 * K; lean.Y = (lookY.At * 7 + bob.At + Form.Drop * Math.Max(0, Math.Min(1, air.At))) * K; }

        const double Alive = 12, Drowsy = 60; // seconds after which a face that nobody is moving stops breathing, and then stops blinking
        internal void Tick()
        {
            double at = clock.Elapsed.TotalSeconds; Dot p; bool moved = GetCursorPos(out p) && (p.X != pointer.X || p.Y != pointer.Y); if (moved) { pointer = p; stillSince = busyAt = at; glanceX = glanceY = 0; glanceAt = at + 2.5; }
            if (rested && !moved && !(at > blinkAt && at - busyAt < Drowsy)) { now = at; return; } rested = false; double t = Math.Min(.11, at - now); now = at; if (t <= 0) return;
            bool aimed = watch != null && shown != Mood.Asleep && shown != Mood.Hurt; Stare to = aimed ? Stare.Aimed : Stare.Of(shown); double x = to.X, y = to.Y, quiet = now - busyAt;
            if ((aimed || to.Free) && PresentationSource.FromVisual(this) != null) { Point c = PointToScreen(Middle); double dx = (aimed ? watch.Value.X : pointer.X) - c.X, dy = (aimed ? watch.Value.Y : pointer.Y) - c.Y, far = Math.Sqrt(dx * dx + dy * dy); x = dx / (far + 110); y = dy / (far + 110); if (!aimed && quiet < Alive) { if (now > glanceAt) { glanceAt = now + 1.4 + luck.NextDouble() * 3; bool back = glanceX != 0; glanceX = back ? 0 : (luck.NextDouble() - .5) * 1.1; glanceY = back ? 0 : (luck.NextDouble() - .5) * .5; } if (now - stillSince > 2.5) { x += glanceX; y += glanceY; } } }
            else if (!aimed && shown == Mood.Thinking) { x = Math.Sin(now * 3) * .75; y = -.1 + Math.Cos(now * 3) * .4; }
            if (!closing && now > blinkAt && shown != Mood.Asleep) { closing = true; blinkAt = now + (luck.NextDouble() < .18 ? .28 : 2.4 + luck.NextDouble() * 4); }
            x = Math.Max(-1, Math.Min(1, x)); y = Math.Max(-1, Math.Min(1, y)); double lid = closing ? -.05 : 1 + (hover && shown != Mood.Asleep ? .12 : 0), last = shown == Mood.Asleep ? Drowsy : Alive, breath = quiet > last ? 0 : Math.Min(1, (last - quiet) / 2) * Math.Sin(now * (shown == Mood.Hot ? 7 : shown == Mood.Asleep ? 1.5 : 2)) * (shown == Mood.Hot || shown == Mood.Asleep ? .012 : .008), broad = Swell(shown) + (hover ? .05 : 0), flat = shown == Mood.Hurt ? 1 : 0;
            int parts = Math.Max(4, (int)Math.Ceiling(t / .009)); for (int i = 0; i < parts; i++) { double q = t / parts; lookX.Step(x, 190, 24, q); lookY.Step(y, 190, 24, q); open.Step(lid, closing ? 1500 : 620, closing ? 76 : 34, q); size.Step(broad + breath, 260, 15, q); twist.Step(0, 90, 11, q); bob.Step(0, 240, 14, q); air.Step(flat, 70, 15, q); }
            bool shifting = stare.Go(to, Math.Min(1, t * 11)); if (closing && open.At <= .08) { closing = false; if (shown != mood) { shown = mood; busyAt = now; stare = Stare.Of(shown).Copy(); Paint(); Body(); shifting = true; } }
            if (shown != Mood.Listening) voice = 0; else if (Hears != null) voice += (Math.Max(0, Math.Min(1, Hears())) - voice) * Math.Min(1, t * 14);
            // It rolls while it works. When it stops, the bands go on to the nearest place where they are at the sides, which comes twice in a turn.
            spin += ((shown == Mood.Thinking ? 420 : 0) - spin) * Math.Min(1, t * (shown == Mood.Thinking ? 3 : 7)); if (shown == Mood.Thinking) spun = (spun + spin * t) % 360; else if (spun > 0) { double rest = Math.Ceiling(spun / 180) * 180; spun += Math.Max(24, (rest - spun) * 7) * t; if (spun >= rest) spun = 0; }
            turn.Angle = spun + twist.At; if (Math.Abs(air.Speed) > .01) Body(); bool lively = closing || shifting || shown == Mood.Thinking || spun > 0 || shown == Mood.Listening && voice > .02 || Math.Abs(lookX.Speed) + Math.Abs(lookY.Speed) > .05 || Math.Abs(open.Speed) > .05 || Math.Abs(size.Speed) > .06 || Math.Abs(twist.Speed) > 2 || Math.Abs(bob.Speed) > 2 || Math.Abs(air.Speed) > .02;
            if (!lively && quiet > last && !(shown == Mood.Listening && Hears != null) && lookX.Still(x) && lookY.Still(y) && open.Still(lid) && size.Still(broad)) { rested = true; size.Set(broad); twist.Set(0); bob.Set(0); air.Set(flat); turn.Angle = 0; }
            Put(); Look(); Pace(rested ? 125 : lively ? 33 : shown == Mood.Hot ? 50 : 100);
        }
        void Look()
        {
            double k = K; if (k <= 0) return; double x = lookX.At, y = lookY.At, shut = 1 - Math.Max(0, Math.Min(1, open.At)), tall = 1 + Math.Max(0, open.At - 1), e = Math.Max(0, Math.Min(1, air.At)), high = stare.High, hole = stare.Pupil; if (shown == Mood.Listening) stare.Pupil *= .86 + .4 * voice; string key = shown + "|" + e.ToString("0.00") + "|" + open.At.ToString("0.00") + "|" + x.ToString("0.00") + "|" + y.ToString("0.00") + "|" + k.ToString("0.0000") + "|" + (stare.Wide + stare.High + 3 * stare.Round + 5 * stare.Top + 7 * stare.Low + 11 * stare.Slant + 13 * stare.Pupil + stare.Spin).ToString("0.000"); if (key == drawn) { stare.Pupil = hole; return; } drawn = key; Draws++;
            stare.High *= tall; double[][] left = stare.Eye(Now_, -1, x, y, shut, e), right = stare.Eye(Now_, 1, x, y, shut, e); stare.High = high; stare.Pupil = hole; double[][] both = new double[left.Length + right.Length][]; left.CopyTo(both, 0); right.CopyTo(both, left.Length);
            using (DrawingContext d = eyes.RenderOpen()) { d.PushTransform(new TranslateTransform(area.Width / 2, area.Height / 2)); d.PushTransform(new ScaleTransform(k, k)); d.DrawGeometry(shown == Mood.Hot ? hot : lit, null, Shape(both)); }
        }
    }
}
