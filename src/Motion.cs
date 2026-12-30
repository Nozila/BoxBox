using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BoxBox
{
    /// Everything that moves in the window. Nothing here runs on its own: each movement starts with something the user did or a value that
    /// changed, lasts under half a second and leaves nothing behind. It costs zero with the window closed or covered, with a game open or with
    /// the animations of Windows off: then everything is simply in its place.
    ///
    /// One scale for the whole program. What answers a finger takes Touch, what leaves takes Quick, what changes in place takes Calm, what arrives takes
    /// Long, and nothing, with its wait, goes past Most: a longer number asked for by a page is cut here. Distances: Near for words, Step for a card, Far for a page.
    public static partial class Glide
    {
        internal const int Touch = 90, Quick = 160, Calm = 240, Long = 320, Most = 440, Panel = 200 /* the menu, from the click to all of it in place */, Gap = 24; internal const double Near = 6, Step = 14, Far = 24;
        /// Pictures for documentation and tests are taken with everything already in its place.
        public static bool Still;
        /// A game is open: the window says so when it reads the numbers.
        internal static bool Playing;
        /// What Windows allows: its own setting for animations, and nothing filling the screen.
        internal static Func<bool> Allowed = delegate { return SystemParameters.ClientAreaAnimation && !Senses.Filled; };
        /// Whether the window is out of sight. null: there is no window to ask about.
        internal static Func<bool> Away;
        static bool free, seen; static int freeAt, seenAt; const int Fresh = 250; /* ms an answer is good for: many things ask at the same time */
        static bool Old(ref int at) { int now = Environment.TickCount; if (at != 0 && now - at >= 0 && now - at < Fresh) return false; at = now == 0 ? 1 : now; return true; }
        internal static void Forget() { freeAt = seenAt = 0; }
        /// Movement is allowed, wherever the window is.
        internal static bool Free { get { if (Still || Playing) return false; if (Old(ref freeAt)) free = Allowed(); return free; } }
        public static bool On { get { if (!Free) return false; if (Away == null) return true; if (Old(ref seenAt)) seen = !Away(); return seen; } }
        internal static int Fit(int ms) { return Math.Min(ms, Most); }
        internal static readonly IEasingFunction Soft = Frozen(new CubicEase()), Swift = Frozen(new QuinticEase()), Spring = Frozen(new BackEase { Amplitude = .35 });
        static IEasingFunction Frozen(EasingFunctionBase e) { e.Freeze(); return e; }

        static DoubleAnimationUsingKeyFrames Late(double from, double to, int wait, int ms, IEasingFunction ease, double before)
        {
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames(); a.KeyFrames.Add(new DiscreteDoubleKeyFrame(wait > 0 ? before : from, KeyTime.FromTimeSpan(TimeSpan.Zero))); if (wait > 0) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait)))); a.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait + ms)), ease)); a.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(a, 60); return a;
        }
        static readonly DependencyProperty RunsProperty = DependencyProperty.RegisterAttached("Runs", typeof(Dictionary<DependencyProperty, object>), typeof(Glide));
        /// How many values are on their way now. With nothing moving it is zero, and nothing is left attached to what moved.
        internal static int Moving;
        internal static bool Runs(DependencyObject o, DependencyProperty p) { Dictionary<DependencyProperty, object> d = (Dictionary<DependencyProperty, object>)o.GetValue(RunsProperty); return d != null && d.ContainsKey(p); }
        /// Goes to a value that the property already has under the movement. A new one takes the place of the old one.
        internal static void Run(DependencyObject o, DependencyProperty p, double from, double to, int wait, int ms, IEasingFunction ease, Action done, double before = double.NaN)
        {
            Dictionary<DependencyProperty, object> d = (Dictionary<DependencyProperty, object>)o.GetValue(RunsProperty); if (d == null) o.SetValue(RunsProperty, d = new Dictionary<DependencyProperty, object>()); object mine = new object(); if (!d.ContainsKey(p)) Moving++; d[p] = mine; ms = Fit(ms); DoubleAnimationUsingKeyFrames a = Late(from, to, Math.Min(wait, Most - ms), ms, ease ?? Swift, double.IsNaN(before) ? from : before);
            a.Completed += delegate { object last; if (!d.TryGetValue(p, out last) || last != mine) return; Halt(o, p); if (done != null) done(); }; ((IAnimatable)o).BeginAnimation(p, a);
        }
        internal static void Halt(DependencyObject o, DependencyProperty p) { Dictionary<DependencyProperty, object> d = (Dictionary<DependencyProperty, object>)o.GetValue(RunsProperty); if (d != null && d.Remove(p)) Moving--; ((IAnimatable)o).BeginAnimation(p, null); }
        /// The transform that moves it, made when there is none. null: it already has one of another kind, and that one is not touched.
        static TranslateTransform Shifter(FrameworkElement e) { TranslateTransform t = e.RenderTransform as TranslateTransform; if (t != null && !t.IsFrozen) return t; if (t == null && e.RenderTransform != null && e.RenderTransform != Transform.Identity) return null; t = t == null ? new TranslateTransform() : new TranslateTransform(t.X, t.Y); e.RenderTransform = t; return t; }
        static double Base(DependencyObject o, DependencyProperty p) { return (double)((IAnimatable)o).GetAnimationBaseValue(p); }
        /// Comes in from a little way off. The place it ends in is the one it already had. One that is still arriving is left alone: starting again would hide it twice.
        public static void Come(FrameworkElement e, double x, double y, int wait, int ms, double from = 0, bool unseen = false)
        {
            if (!On || e == null || Runs(e, UIElement.OpacityProperty)) return; TranslateTransform t = Shifter(e); if (t == null) return; ms = Math.Min(ms, Long); double left = Base(t, TranslateTransform.XProperty), top = Base(t, TranslateTransform.YProperty); 
            BitmapCache c = null; double high = e.ActualHeight; if (high > 60 && high * e.ActualWidth < 1600000 && e.CacheMode == null) { c = new BitmapCache(VisualTreeHelper.GetDpi(e).DpiScaleX); c.SnapsToDevicePixels = true; e.CacheMode = c; } double half = c == null ? 0 : .49; /* a picture is put on whole points, always down: coming from the left or from above it would wait one point short and jump at the end */ if (x != 0) Run(t, TranslateTransform.XProperty, left + x, left + (x < 0 ? half : 0), wait, ms, Swift, null); if (y != 0) Run(t, TranslateTransform.YProperty, top + y, top + (y < 0 ? half : 0), wait, ms, Swift, null); // while it moves, a card is one picture: nothing inside it is drawn again. One much taller than the window would cost more memory than it saves
            Run(e, UIElement.OpacityProperty, from, Base(e, UIElement.OpacityProperty), wait, ms, Swift, delegate { if (c != null && e.CacheMode == c) e.CacheMode = null; Frosted.Follow(false); }, unseen ? 0 : from); // unseen: nothing of it until its turn comes. The glass was cut while the card was still on its way
        }
        static int entered; /// A page is arriving: what is filled inside it does not move again on its own.
        internal static void Arriving() { entered = Environment.TickCount; if (entered == 0) entered = 1; }
        static bool Entering { get { int t = Environment.TickCount - entered; return entered != 0 && t >= 0 && t < Most; } }
        /// How much of a page can be seen in its very first picture. The page before is already gone, and from nothing there would be an empty window in between.
        internal const double Seen_ = .4;
        /// The blocks of a page arrive one after the other, from the side the user is going to. Only what fits on the screen moves; the rest is simply there.
        public static void Enter(FrameworkElement page, int side)
        {
            if (!On || page == null) return; Arriving(); page.UpdateLayout(); List<FrameworkElement> l = new List<FrameworkElement>(); Blocks(page, l, 0); double high = page.ActualHeight; int n = 0; foreach (FrameworkElement e in l)
            {
                double top; try { top = e.TransformToAncestor(page).Transform(new Point()).Y; } catch (InvalidOperationException) { continue; } if (top > high || top + e.ActualHeight < 0) continue; Come(e, side * Far, side == 0 ? Step : 0, Math.Min(n, 5) * Gap, Long, Seen_); n++;
            }
        }
        /// Goes down until there is more than one thing to move.
        static void Blocks(DependencyObject at, List<FrameworkElement> to, int deep)
        {
            Panel p = at as Panel; if (p == null) { DependencyObject only = null; ScrollViewer s = at as ScrollViewer; if (s != null) only = s.Content as DependencyObject; else { Decorator d = at as Decorator; if (d != null) only = d.Child; } if (only != null && deep < 6) Blocks(only, to, deep + 1); return; }
            List<FrameworkElement> seen = new List<FrameworkElement>(); foreach (UIElement u in p.Children) { FrameworkElement e = u as FrameworkElement; if (e != null && e.Visibility == Visibility.Visible && e.ActualHeight > 0) seen.Add(e); } if (seen.Count == 1 && deep < 6 && seen[0] is Panel) Blocks(seen[0], to, deep + 1); else to.AddRange(seen);
        }
        /// New words in the same place: the old ones are already gone, the new ones settle.
        public static void Swap(FrameworkElement e, int wait) { Come(e, 0, Near, wait, Calm); }
        /// A small jump, for the thing that was just chosen.
        public static void Pop(FrameworkElement e, double from)
        {
            if (!On || e == null) return; ScaleTransform s = e.RenderTransform as ScaleTransform; if (s == null || s.IsFrozen) { e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = s = new ScaleTransform(1, 1); } Run(s, ScaleTransform.ScaleXProperty, from, 1, 0, Long, Spring, null); Run(s, ScaleTransform.ScaleYProperty, from, 1, 0, Long, Spring, null);
        }
        /// A value that slides to the new one. A change too small to see is not animated.
        public static void To(FrameworkElement e, DependencyProperty what, double to, double least, int ms)
        {
            double now = (double)e.GetValue(what); Halt(e, what); e.SetValue(what, to); if (!On || !e.IsVisible || double.IsNaN(now) || double.IsNaN(to) || Math.Abs(now - to) < least) return; Run(e, what, now, to, 0, ms, Soft, null);
        }
        /// A graph is uncovered from left to right the first time it is seen. Coming back to the page changes nothing in it, so it is simply there.
        public static void Reveal(FrameworkElement e)
        {
            bool told = false; e.IsVisibleChanged += delegate
            {
                if (told || !On || !e.IsVisible) return; Geometry veil = null; if (e.Clip == null) e.Clip = veil = new RectangleGeometry(new Rect(0, 0, 0, 0)); /* its size is only known after the first picture: until then it is covered, or it would be seen whole, vanish and be drawn again */ e.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (veil != null && e.Clip == veil) e.Clip = null; double w = e.ActualWidth, h = e.ActualHeight; if (told || w < 10 || h < 10 || !e.IsVisible) return; told = true; Uncover(e, new Rect(-4, -40, w + 8, h + 80));
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            };
        }
        internal static void Uncover(FrameworkElement e, Rect whole)
        {
            Rect shut = new Rect(whole.X, whole.Y, 0, whole.Height); RectangleGeometry g = new RectangleGeometry(shut); RectAnimation a = new RectAnimation(shut, whole, TimeSpan.FromMilliseconds(Most)); a.EasingFunction = Soft; Timeline.SetDesiredFrameRate(a, 60); Moving++; a.Completed += delegate { Moving--; if (e.Clip == g) e.Clip = null; g.BeginAnimation(RectangleGeometry.RectProperty, null); }; e.Clip = g; g.BeginAnimation(RectangleGeometry.RectProperty, a);
        }
    }

    /// The row behind a list of choices. It draws the mark of the chosen one itself, and the mark glides: the front edge leaves first and the back edge catches up.
    public sealed class Rail : StackPanel
    {
        static DependencyProperty Make(string name, Type type, object start) { return DependencyProperty.Register(name, type, typeof(Rail), new FrameworkPropertyMetadata(start, FrameworkPropertyMetadataOptions.AffectsRender)); }
        public static readonly DependencyProperty InkProperty = Make("Ink", typeof(Brush), null), RimProperty = Make("Rim", typeof(Brush), null), FromProperty = Make("From", typeof(double), 0.0), UpToProperty = Make("UpTo", typeof(double), 0.0), RoundProperty = Make("Round", typeof(double), 14.0), InsetProperty = Make("Inset", typeof(double), 0.0), LineProperty = Make("Line", typeof(double), 0.0);
        public Brush Ink { get { return (Brush)GetValue(InkProperty); } set { SetValue(InkProperty, value); } }
        public Brush Rim { get { return (Brush)GetValue(RimProperty); } set { SetValue(RimProperty, value); } }
        public double Round { get { return (double)GetValue(RoundProperty); } set { SetValue(RoundProperty, value); } }
        /// How much shorter than the item the mark is, on each side.
        public double Inset { get { return (double)GetValue(InsetProperty); } set { SetValue(InsetProperty, value); } }
        /// 0: the mark is as tall as the row. Otherwise, a line this thick along the bottom.
        public double Line { get { return (double)GetValue(LineProperty); } set { SetValue(LineProperty, value); } }
        /// Every choice as wide as the others, filling the width there is.
        public bool Even { get; set; }
        UIElement chosen;
        public Rail() { AddHandler(Selector.SelectedEvent, new RoutedEventHandler(delegate { InvalidateArrange(); })); AddHandler(Selector.UnselectedEvent, new RoutedEventHandler(delegate { InvalidateArrange(); })); }
        protected override Size ArrangeOverride(Size size)
        {
            Size r = base.ArrangeOverride(size); UIElement now = null; double x = 0, from = 0, to = 0, each = Even && InternalChildren.Count > 0 ? size.Width / InternalChildren.Count : 0; if (each > 0) { r = size; for (int i = 0; i < InternalChildren.Count; i++) InternalChildren[i].Arrange(new Rect(i * each, 0, each, size.Height)); } foreach (UIElement e in InternalChildren) { double w = each > 0 ? each : Orientation == Orientation.Vertical ? e.DesiredSize.Height : e.DesiredSize.Width; if (now == null && Selector.GetIsSelected(e)) { now = e; from = x + Inset; to = x + w - Inset; } x += w; }
            bool glide = now != null && chosen != null && now != chosen && InternalChildren.Contains(chosen); if (now == null) from = to = 0; Edge(FromProperty, from, glide, to < (double)GetValue(UpToProperty)); Edge(UpToProperty, to, glide, to > (double)GetValue(UpToProperty)); chosen = now; return r;
        }
        void Edge(DependencyProperty p, double to, bool glide, bool front)
        {
            if (glide) { Glide.To(this, p, to, 1, front ? Glide.Quick : Glide.Long); return; } if (Glide.Runs(this, p) && (double)GetAnimationBaseValue(p) == to) return; Glide.Halt(this, p); SetValue(p, to);
        }
        protected override void OnRender(DrawingContext d)
        {
            base.OnRender(d); double a = (double)GetValue(FromProperty), b = (double)GetValue(UpToProperty), h = ActualHeight; if (b - a < 1 || Ink == null) return; if (Orientation == Orientation.Vertical) { Rect v = new Rect(0, a, ActualWidth, b - a); double c = Math.Min(Round, (b - a) / 2); d.DrawRoundedRectangle(Ink, null, v, c, c); if (Rim != null) { v.Inflate(-.5, -.5); d.DrawRoundedRectangle(null, new Pen(Rim, 1), v, c - .5, c - .5); } return; } Rect r = Line > 0 ? new Rect(a, h - Line, b - a, Line) : new Rect(a, 0, b - a, h); double round = Line > 0 ? Line / 2 : Math.Min(Round, h / 2); d.DrawRoundedRectangle(Ink, null, r, round, round); if (Rim != null) { r.Inflate(-.5, -.5); d.DrawRoundedRectangle(null, new Pen(Rim, 1), r, round - .5, round - .5); }
        }
    }
}
