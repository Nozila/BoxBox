using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    /// The assistant: the mark of Box Box with a face. Its pupils follow the pointer, or read, or look for something, and the expression comes from
    /// Mind and Temper. Everything moves on springs, so any change can interrupt another. Each drawing costs the whole window about a thousandth of a second,
    /// so what counts is how many there are: it moves in short pushes and stands still between them, asleep until the next one. While Awake is false it
    /// only changes from one still face to another, and while nobody can see it, not even that.
    public sealed class Face : FrameworkElement
    {
        struct Spring { public double At, Speed; public void Step(double to, double stiff, double damp, double t) { Speed += ((to - At) * stiff - Speed * damp) * t; At += Speed * t; } public void Set(double v) { At = v; Speed = 0; } public bool Still(double to) { return Math.Abs(Speed) < .004 && Math.Abs(At - to) < .002; } }
        [StructLayout(LayoutKind.Sequential)] struct Dot { public int X, Y; } [DllImport("user32")] static extern bool GetCursorPos(out Dot p);
        public static Color Of(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        static Brush Glow(uint a, uint b) { LinearGradientBrush s = new LinearGradientBrush(Of(a), Of(b), 90); s.Freeze(); return s; } static Brush Flat(uint a) { SolidColorBrush s = new SolidColorBrush(Of(a)); s.Freeze(); return s; }
        static void Add(StreamGeometryContext c, double[] p) { c.BeginFigure(new Point(p[0], p[1]), true, true); for (int i = 2; i < p.Length; i += 2) c.LineTo(new Point(p[i], p[i + 1]), true, true); }
        static Geometry Shape(params double[][] all) { StreamGeometry s = new StreamGeometry(); s.FillRule = FillRule.EvenOdd; using (StreamGeometryContext c = s.Open()) foreach (double[] p in all) Add(c, p); s.Freeze(); return s; }

        readonly DrawingVisual rubber = new DrawingVisual(), bands = new DrawingVisual(), eyes = new DrawingVisual(); readonly Visual[] all; readonly RotateTransform turn = new RotateTransform(); readonly ScaleTransform grow = new ScaleTransform(1, 1); readonly TranslateTransform lean = new TranslateTransform(); readonly SolidColorBrush main = new SolidColorBrush();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); readonly Stopwatch clock = new Stopwatch(); readonly Random luck = new Random(); Spring lookX, lookY, open, size, roll, bob, air; double rollTo, blinkAt = 2, now, stillSince, busyAt, glanceX, glanceY, glanceAt = 5, voice, beatAt, goX, goY, dye = 1, says, saysTo, wink, winkUntil, due; int beat; Color dyed, dyeing; Dot pointer; Mood mood, shown; bool awake, hover, pressed, closing, rested, stale; readonly double[] drawn = new double[Stare.Fields + 6], next = new double[Stare.Fields + 6]; bool blank = true; Size area; Point? watch;
        Form form = Form.All[0]; Skin skin = Palette.All[0].Dark; Stare stare = Stare.Of(Mood.Calm).Copy(); Brush head, lit, hot;
        /// Ticks that drew something, for whoever measures.
        internal int Draws;
        public Face()
        {
            all = new Visual[] { rubber, bands, eyes }; TransformGroup w = new TransformGroup(); w.Children.Add(grow); w.Children.Add(lean); rubber.Transform = eyes.Transform = w; TransformGroup b = new TransformGroup(); b.Children.Add(turn); b.Children.Add(grow); b.Children.Add(lean); bands.Transform = b;
            foreach (Visual v in all) AddVisualChild(v); Paint(); open.Set(1); size.Set(1); timer.Tick += delegate { Tick(); }; IsVisibleChanged += delegate { Fresh(); Run(); Sort_(); }; Loaded += delegate { Sort_(); }; Unloaded += delegate { timer.Stop(); Sort_(); }; lock (born) { born.RemoveAll(delegate(WeakReference w_) { return !w_.IsAlive; }); born.Add(new WeakReference(this)); }
        }
        protected override int VisualChildrenCount { get { return all == null ? 0 : all.Length; } } protected override Visual GetVisualChild(int i) { return all[i]; }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }
        protected override Size ArrangeOverride(Size s) { area = s; if (stale) Settle(true); Body(); Put(); Look(); return s; }
        double K { get { return Math.Min(area.Width, area.Height) / 512; } } Point Middle { get { return new Point(area.Width / 2, area.Height / 2); } }
        Form Now_ { get { return Math.Min(area.Width, area.Height) <= Form.Little ? form.Tiny : form; } }
        public void Dress(Form f, Skin s) { if (f == form && s == skin) return; form = f; skin = s; Paint(); blank = true; Body(); Look(); }
        void Paint() { dye = 1; main.Color = dyed = dyeing = Of(skin.Band(shown)); head = Glow(skin.Head1, skin.Head2); lit = Glow(skin.Eye1, skin.Eye2); hot = Flat(skin.EyeHot); }
        /// The rubber never turns, so that it can sit on the floor when it goes flat; only the bands do.
        void Body()
        {
            double k = K; if (k <= 0) return; Point c = Middle; turn.CenterX = grow.CenterX = c.X; turn.CenterY = grow.CenterY = c.Y; double e = Math.Max(0, Math.Min(1, air.At));
            using (DrawingContext d = rubber.RenderOpen()) { d.PushTransform(new TranslateTransform(c.X, c.Y)); d.PushTransform(new ScaleTransform(k, k)); d.DrawGeometry(head, null, Shape(Form.Tread(e))); }
            using (DrawingContext d = bands.RenderOpen()) { d.PushTransform(new TranslateTransform(c.X, c.Y - Form.Lift * e * k)); d.PushTransform(new ScaleTransform(k * (1 - .02 * e), k * (1 - Form.Squash * e))); d.DrawGeometry(main, null, Shape(Now_.Bands)); } blank = true;
        }

        /// The window decides the mood; the face comes in with the gesture of that one, from wherever it was.
        public Mood Mood
        {
            get { return mood; }
            set
            {
                if (mood == value) return; mood = value; if (!awake || !Seen) { Settle(false); return; } Gesture g = Gesture.Of(value); size.Speed = size.Speed * .3 + g.Size; roll.Speed = roll.Speed * .3 + g.Roll; bob.Speed = bob.Speed * .3 + g.Bob; if (g.Morph && shown != Mood.Asleep) Become(); else closing = true; Run();
            }
        }
        /// The new one is on. The bands go on in the same direction to where they rest in it, and their color passes through the ones in between.
        void Become()
        {
            shown = mood; Gesture g = Gesture.Of(shown); busyAt = now; beat = 0; beatAt = now + (g.Rolls ? .1 : g.Path == null ? 0 : Math.Min(.5, g.Every)); saysTo = 0; if (g.Path != null) { goX = g.Path[0]; goY = g.Path[1]; } double rest = Gesture.Turned(shown); rollTo = rest + 180 * Math.Ceiling((roll.At - 40 - rest) / 180) + 360 * g.Turns; dyed = main.Color; dyeing = Of(skin.Band(shown)); dye = dyed == dyeing ? 1 : 0;
        }
        /// A place on the screen, in real pixels, to look at instead of the pointer. null: back to normal.
        public Point? Watch { get { return watch; } set { if (watch == value) return; watch = value; if (awake) Run(); } }
        /// Answers how loud who speaks is, 0 to 1. Asked only while it listens: the pupils grow with it.
        public Func<double> Hears;
        public bool Hover { set { if (hover == value) return; hover = value; Run(); } }
        /// Held down: it goes down under the finger.
        public bool Pressed { set { if (pressed == value) return; pressed = value; Run(); } }
        /// Clicked: a hop, a wink and half a turn, which leaves the body where it was.
        public void Poke() { if (!awake) return; pressed = false; size.Speed -= 2.2; rollTo += 180; bob.Speed -= 260; winkUntil = clock.Elapsed.TotalSeconds + .3; Run(); }
        /// Once, when the window opens.
        public void Unfold() { if (!awake) return; size.Set(.3); roll.At = rollTo - 180; open.Set(0); Run(); }
        public bool Awake { get { return awake; } set { if (awake == value) { Fresh(); return; } awake = value; if (!awake) { timer.Stop(); clock.Reset(); Settle(false); } else { Fresh(); Run(); } } }
        bool Seen { get { return hand || IsVisible && (Glide.Away == null || !Glide.Away()); } }
        /// What changed while nobody was looking is drawn now, once.
        public void Fresh() { if (stale && Seen) Settle(true); }
        void Stir() { rested = false; busyAt = now; Pace(33); }
        void Pace(int ms) { if ((int)timer.Interval.TotalMilliseconds != ms) timer.Interval = TimeSpan.FromMilliseconds(ms); }
        void Run() { if (!awake || !IsVisible) { timer.Stop(); return; } if (!clock.IsRunning) { clock.Reset(); clock.Start(); now = 0; blinkAt = 1.5; glanceAt = 4; stillSince = winkUntil = 0; beatAt = .3; } Stir(); if (!timer.IsEnabled) timer.Start(); }
        void Settle(bool sure)
        {
            if (!sure && !Seen) { stale = true; return; } stale = false; shown = mood; closing = rested = pressed = false; air.Set(shown == Mood.Hurt ? 1 : 0); Paint(); stare = Stare.Of(shown).Copy(); lookX.Set(stare.X); lookY.Set(stare.Y); open.Set(1); size.Set(Gesture.Swell(shown)); roll.Set(rollTo = Gesture.Turned(shown)); bob.Set(0); says = saysTo = wink = 0; beat = 0; Gesture g = Gesture.Of(shown); if (g.Path != null) { goX = g.Path[0]; goY = g.Path[1]; } turn.Angle = roll.At; Put(); Body(); Look();
        }
        void Put() { double s = Math.Max(.05, size.At); if (Math.Abs(grow.ScaleX - s) > .0004) grow.ScaleX = grow.ScaleY = s; double x = lookX.At * 9 * K, y = (lookY.At * 7 + bob.At + Form.Drop * Math.Max(0, Math.Min(1, air.At))) * K; if (Math.Abs(lean.X - x) > .02) lean.X = x; if (Math.Abs(lean.Y - y) > .02) lean.Y = y; }

        const double Alive = 12, Drowsy = 60; // seconds after which a face that nobody is moving stops breathing, and then stops blinking
        void Tick() { Tick(clock.Elapsed.TotalSeconds); }
        /// For the pictures and the tests: a face with a clock moved by hand, that nobody has to see.
        internal void Move(double seconds) { Tick(seconds); }
        internal void Mood_(Mood m) { bool was = awake; awake = hand = true; Mood = m; awake = was; } bool hand; internal bool Still_ { get { return rested; } } internal Mood Shown { get { return shown; } }
        void Tick(double at)
        {
            Gesture g = Gesture.Of(shown); bool aimed = watch != null && g.Path == null && shown != Mood.Asleep && shown != Mood.Hurt; Stare to = aimed && shown == Mood.Calm ? Stare.Aimed : Stare.Of(shown); bool follows = to.Free && !aimed;
            Dot p; bool moved = GetCursorPos(out p) && (p.X != pointer.X || p.Y != pointer.Y) && follows; pointer = p; if (moved) { stillSince = busyAt = at; glanceX = glanceY = 0; glanceAt = at + 2.5; }
            if (rested && !moved && at < due) { now = at; return; } rested = false; double t = Math.Min(.11, at - now); now = at; if (t <= 0) return;
            double x = to.X, y = to.Y, quiet = now - busyAt; bool works = g.Path != null, drowsy = !works && quiet > (shown == Mood.Asleep ? 0 : Drowsy), breathes = !works && quiet < Alive && K > .15 || shown == Mood.Asleep && quiet < Drowsy && K > .15; // on a small one a breath is less than half a pixel
            if (works && now >= beatAt && shown == mood) { beatAt = now + g.Every * (g.Every < .4 ? 1 : .88 + .24 * luck.NextDouble()); goX = g.Path[2 * beat]; goY = g.Path[2 * beat + 1]; beat = (beat + 1) % (g.Path.Length / 2); if (g.Rolls) rollTo += 180; bob.Speed += g.Hop; if (g.Lid > 0) saysTo = saysTo > 0 ? 0 : g.Lid * (.6 + .4 * luck.NextDouble()); }
            if ((aimed || to.Free) && PresentationSource.FromVisual(this) != null) { Point c = PointToScreen(Middle); double dx = (aimed ? watch.Value.X : pointer.X) - c.X, dy = (aimed ? watch.Value.Y : pointer.Y) - c.Y, far = Math.Sqrt(dx * dx + dy * dy); x = dx / (far + 110); y = dy / (far + 110); if (!aimed && quiet < Alive) { if (now > glanceAt) { glanceAt = now + 1.4 + luck.NextDouble() * 3; bool back = glanceX != 0; glanceX = back ? 0 : (luck.NextDouble() - .5) * 1.1; glanceY = back ? 0 : (luck.NextDouble() - .5) * .5; } if (now - stillSince > 2.5) { x += glanceX; y += glanceY; } } }
            else if (works && !aimed) { x = goX; y = goY; }
            if (!closing && !drowsy && now > blinkAt && shown != Mood.Asleep && shown != Mood.Relieved) { closing = true; blinkAt = now + (luck.NextDouble() < .18 && shown != Mood.Tired ? .28 : 2.4 + luck.NextDouble() * 4); }
            x = Math.Max(-1, Math.Min(1, x)); y = Math.Max(-1, Math.Min(1, y)); double lid = closing ? -.05 : 1 + (hover && shown != Mood.Asleep ? .12 : 0), breath = breathes ? Math.Sin(now * (shown == Mood.Hot ? 7 : shown == Mood.Asleep ? 1.5 : 2)) * (shown == Mood.Hot || shown == Mood.Asleep ? .012 : .008) : 0, broad = Gesture.Swell(shown) + (hover ? .05 : 0) - (pressed ? .11 : 0), flat = shown == Mood.Hurt ? 1 : 0, heavy = shown == Mood.Tired ? .35 : 1; bool darts = works && !aimed && !to.Free;
            if (darts) { /* an eye that reads jumps from one place to the next */ lookX.Speed = lookY.Speed = 0; lookX.At = Math.Abs(x - lookX.At) < .06 ? x : lookX.At + (x - lookX.At) * .72; lookY.At = Math.Abs(y - lookY.At) < .06 ? y : lookY.At + (y - lookY.At) * .72; }
            int parts = Math.Max(4, (int)Math.Ceiling(t / .009)); for (int i = 0; i < parts; i++) { double q = t / parts; if (!darts) { lookX.Step(x, 190, 24, q); lookY.Step(y, 190, 24, q); } open.Step(lid, (closing ? 1500 : 620) * heavy, closing ? 76 : 34, q); size.Step(broad + breath, 260, 15, q); roll.Step(rollTo, 240, 25, q); bob.Step(0, 240, 14, q); air.Step(flat, 70, 15, q); }
            if (closing && open.At <= .08) { closing = false; if (shown != mood) { Become(); g = Gesture.Of(shown); to = Stare.Of(shown); stare = to.Copy(); } } bool shifting = stare.Go(to, Math.Min(1, t * g.Quick)); if (Math.Abs(saysTo - says) > .005) { says += (saysTo - says) * .6; shifting = true; } double shut = now < winkUntil && shown != Mood.Asleep ? 1 : 0; if (shut != wink) { wink = Math.Abs(shut - wink) < .08 ? shut : wink + (shut - wink) * .62; shifting = true; }
            if (dye < 1) { dye = Math.Min(1, dye + t * 6); main.Color = Color.FromRgb((byte)(dyed.R + (dyeing.R - dyed.R) * dye), (byte)(dyed.G + (dyeing.G - dyed.G) * dye), (byte)(dyed.B + (dyeing.B - dyed.B) * dye)); shifting = true; }
            if (shown != Mood.Listening) voice = 0; else if (Hears != null) voice += (Math.Max(0, Math.Min(1, Hears())) - voice) * Math.Min(1, t * 14);
            bool rolling = Math.Abs(roll.Speed) > 6 || Math.Abs(roll.At - rollTo) > .6; if (!rolling) { roll.Set(rollTo); if (rollTo >= 720 || rollTo < 0) { double less = 180 * Math.Floor(rollTo / 180); rollTo -= less; roll.At -= less; } } if (turn.Angle != roll.At) turn.Angle = roll.At; if (Math.Abs(air.Speed) > .01) Body();
            bool lively = closing || shifting || rolling || shown == Mood.Listening && voice > .02 || Math.Abs(lookX.Speed) + Math.Abs(lookY.Speed) > .05 || darts && (lookX.At != x || lookY.At != y) || Math.Abs(open.Speed) > .05 || Math.Abs(size.Speed) > .06 || Math.Abs(bob.Speed) > 2 || Math.Abs(air.Speed) > .02;
            due = Math.Min(drowsy || shown == Mood.Asleep || shown == Mood.Relieved ? double.MaxValue : blinkAt, works ? beatAt : double.MaxValue); if (follows && !drowsy && quiet < Alive) due = Math.Min(due, glanceAt); if (now < winkUntil) due = Math.Min(due, winkUntil);
            if (!lively && !breathes && !(shown == Mood.Listening && Hears != null) && (darts || lookX.Still(x) && lookY.Still(y)) && open.Still(lid) && size.Still(broad)) { rested = true; size.Set(broad); bob.Set(0); air.Set(flat); }
            Put(); Look(); double wait = (due - now) * 1000; Pace(lively ? 33 : !rested ? shown == Mood.Hot ? 66 : shown == Mood.Listening ? 66 : breathes ? 160 : 66 : (int)Math.Max(15, Math.Min(follows ? 125 : 1000, wait + 2)));
        }

        // ---- the pointer and the finger
        /// It opens the eyes a little when pointed at, goes down when held, and hops when let go. Pointing says which face this is and why.
        public Face Touch()
        {
            MouseEnter += delegate { Hover = true; }; MouseLeave += delegate { Hover = false; Pressed = false; }; MouseLeftButtonDown += delegate { Pressed = true; }; MouseLeftButtonUp += delegate { Poke(); }; ToolTip = ""; ToolTipOpening += delegate { ToolTip = Moods.Name(mood) + ". " + Moods.When(mood); }; return this;
        }

        // ---- one face at a time
        /// How much this one matters when there is more than one in the same window, and what stands in its place when it is not the one. Without a Stand the place stays empty.
        public int Rank = 5; /* Pictured: it is on the screen of a drawn computer, and does not count as one more face */ internal bool Pictured; public FrameworkElement Stand; static readonly List<WeakReference> born = new List<WeakReference>();
        internal static List<Face> Living(DependencyObject root) { List<Face> l = new List<Face>(); lock (born) foreach (WeakReference w in born) { Face f = w.Target as Face; if (f != null && f.Dispatcher.CheckAccess()) l.Add(f); } l.RemoveAll(delegate(Face f) { UIElement home = VisualTreeHelper.GetParent(f) as UIElement; return home == null || !home.IsVisible || root != null && !root.Equals(f) && !((Visual)root).IsAncestorOf(f); }); return l; }
        Visual home; [ThreadStatic] static List<Visual> sorting;
        /// One came or went: once everything is in its place, the window chooses again.
        void Sort_() { PresentationSource p = PresentationSource.FromVisual(this); if (p != null) home = p.RootVisual; Visual at = home; if (sorting == null) sorting = new List<Visual>(); if (at == null || sorting.Contains(at)) return; sorting.Add(at); Dispatcher.BeginInvoke(new Action(delegate { sorting.Remove(at); Lone(at); }), DispatcherPriority.Loaded); }
        /// The same face never shows up twice on one screen: the one that matters most stays, and the first one when they matter the same.
        internal static Face Lone(DependencyObject root) { List<Face> l = Living(root); l.RemoveAll(delegate(Face f) { return f.Pictured; }); Face best = null; foreach (Face f in l) if (best == null || f.Rank > best.Rank) best = f; foreach (Face f in l) { Visibility v = f == best ? Visibility.Visible : f.Stand != null ? Visibility.Collapsed : Visibility.Hidden; if (f.Visibility != v) f.Visibility = v; if (f.Stand != null) { v = f == best ? Visibility.Collapsed : Visibility.Visible; if (f.Stand.Visibility != v) f.Stand.Visibility = v; } } return best; }
        void Look()
        {
            double k = K; if (k <= 0) return; double x = lookX.At, y = lookY.At, shut = 1 - Math.Max(0, Math.Min(1, open.At)), tall = 1 + Math.Max(0, open.At - 1), e = Math.Max(0, Math.Min(1, air.At)), high = stare.High, hole = stare.Pupil, low = stare.Low, one = stare.One; if (shown == Mood.Listening) stare.Pupil *= .86 + .4 * voice; stare.High *= tall; stare.Low += says; stare.One = Math.Max(one, wink);
            next[0] = x; next[1] = y; next[2] = shut; next[3] = e; next[4] = k; next[5] = shown == Mood.Hot ? 1 : 0; stare.Write(next, 6); bool same = !blank; for (int i = 0; i < next.Length && same; i++) same = Math.Abs(next[i] - drawn[i]) < (i == 4 ? 1e-6 : .008);
            if (!same)
            {
                next.CopyTo(drawn, 0); blank = false; Draws++; double[][] left = stare.Eye(Now_, -1, x, y, shut, e), right = stare.Eye(Now_, 1, x, y, shut, e), both = new double[left.Length + right.Length][]; left.CopyTo(both, 0); right.CopyTo(both, left.Length);
                using (DrawingContext d = eyes.RenderOpen()) { d.PushTransform(new TranslateTransform(area.Width / 2, area.Height / 2)); d.PushTransform(new ScaleTransform(k, k)); d.DrawGeometry(shown == Mood.Hot ? hot : lit, null, Shape(both)); }
            }
            stare.High = high; stare.Pupil = hole; stare.Low = low; stare.One = one;
        }
    }
}
