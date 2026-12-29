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
    /// changed, lasts under half a second and leaves nothing behind. With the window closed or covered, or with the animations of Windows off, it costs zero.
    public static class Glide
    {
        /// Pictures for documentation and tests are taken with everything already in its place.
        public static bool Still;
        public static bool On { get { return !Still && SystemParameters.ClientAreaAnimation; } }
        static readonly IEasingFunction soft = Frozen(new CubicEase()), quick = Frozen(new QuinticEase()), spring = Frozen(new BackEase { Amplitude = .5 });
        static IEasingFunction Frozen(EasingFunctionBase e) { e.Freeze(); return e; }

        static DoubleAnimationUsingKeyFrames Late(double from, double to, int wait, int ms, IEasingFunction ease)
        {
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames(); a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero))); if (wait > 0) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait)))); a.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait + ms)), ease)); a.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(a, 60); return a;
        }
        /// Comes in from a little way off. The place it ends in is the one it already had.
        public static void Come(FrameworkElement e, double x, double y, int wait, int ms)
        {
            if (!On || e == null) return; TranslateTransform t = e.RenderTransform as TranslateTransform; if (t == null || t.IsFrozen) { if (e.RenderTransform != null && e.RenderTransform != Transform.Identity) return; e.RenderTransform = t = new TranslateTransform(); }
            if (x != 0) t.BeginAnimation(TranslateTransform.XProperty, Late(x, 0, wait, ms, quick)); if (y != 0) t.BeginAnimation(TranslateTransform.YProperty, Late(y, 0, wait, ms, quick)); DoubleAnimationUsingKeyFrames clear = Late(0, e.Opacity, wait, ms, quick); if (e.ActualHeight > 60 && e.CacheMode == null) { BitmapCache c = new BitmapCache(VisualTreeHelper.GetDpi(e).DpiScaleX); c.SnapsToDevicePixels = true; e.CacheMode = c; clear.Completed += delegate { if (e.CacheMode == c) e.CacheMode = null; }; } clear.Completed += delegate { Frosted.Follow(false); }; /* the glass was cut while the card was still on its way */ e.BeginAnimation(UIElement.OpacityProperty, clear); // while it moves, a card is one picture: nothing inside it is drawn again
        }
        /// The blocks of a page arrive one after the other, from the side the user is going to. Only what fits on the screen moves; the rest is simply there.
        public static void Enter(FrameworkElement page, int side)
        {
            if (!On || page == null) return; page.UpdateLayout(); List<FrameworkElement> l = new List<FrameworkElement>(); Blocks(page, l, 0); double high = page.ActualHeight; int n = 0; foreach (FrameworkElement e in l)
            {
                double top; try { top = e.TransformToAncestor(page).Transform(new Point()).Y; } catch (InvalidOperationException) { continue; } if (top > high || top + e.ActualHeight < 0) continue; Come(e, side * 22, side == 0 ? 14 : 0, Math.Min(n, 7) * 30, 360); n++;
            }
        }
        /// Goes down until there is more than one thing to move.
        static void Blocks(DependencyObject at, List<FrameworkElement> to, int deep)
        {
            Panel p = at as Panel; if (p == null) { DependencyObject only = null; ScrollViewer s = at as ScrollViewer; if (s != null) only = s.Content as DependencyObject; else { Decorator d = at as Decorator; if (d != null) only = d.Child; } if (only != null && deep < 6) Blocks(only, to, deep + 1); return; }
            List<FrameworkElement> seen = new List<FrameworkElement>(); foreach (UIElement u in p.Children) { FrameworkElement e = u as FrameworkElement; if (e != null && e.Visibility == Visibility.Visible && e.ActualHeight > 0) seen.Add(e); } if (seen.Count == 1 && deep < 6 && seen[0] is Panel) Blocks(seen[0], to, deep + 1); else to.AddRange(seen);
        }
        /// New words in the same place: the old ones are already gone, the new ones settle.
        public static void Swap(FrameworkElement e, int wait) { Come(e, 0, 6, wait, 260); }
        /// A small jump, for the thing that was just chosen.
        public static void Pop(FrameworkElement e, double from)
        {
            if (!On || e == null) return; ScaleTransform s = e.RenderTransform as ScaleTransform; if (s == null || s.IsFrozen) { e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = s = new ScaleTransform(1, 1); } DoubleAnimationUsingKeyFrames a = Late(from, 1, 0, 320, spring); s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        /// A value that slides to the new one. A change too small to see is not animated.
        public static void To(FrameworkElement e, DependencyProperty what, double to, double least, int ms)
        {
            double now = (double)e.GetValue(what); e.BeginAnimation(what, null); e.SetValue(what, to); if (!On || !e.IsVisible || Math.Abs(now - to) < least) return; DoubleAnimation a = new DoubleAnimation(now, to, TimeSpan.FromMilliseconds(ms)); a.EasingFunction = soft; a.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(a, 60); e.BeginAnimation(what, a);
        }
        /// A graph is uncovered from left to right the first time its page is opened, and again on each new visit. The drawing itself is not redone.
        public static void Reveal(FrameworkElement e)
        {
            e.IsVisibleChanged += delegate
            {
                if (!On || !e.IsVisible) return; e.Dispatcher.BeginInvoke(new Action(delegate
                {
                    double w = e.ActualWidth, h = e.ActualHeight; if (w < 10 || h < 10 || !e.IsVisible) return; RectangleGeometry g = new RectangleGeometry(new Rect(-4, -40, w + 8, h + 80)); RectAnimation a = new RectAnimation(new Rect(-4, -40, 0, h + 80), g.Rect, TimeSpan.FromMilliseconds(620)); a.EasingFunction = soft; Timeline.SetDesiredFrameRate(a, 60); a.Completed += delegate { if (e.Clip == g) e.Clip = null; }; e.Clip = g; g.BeginAnimation(RectangleGeometry.RectProperty, a);
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            };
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
            if (glide) { Glide.To(this, p, to, 1, front ? 200 : 340); return; } if (HasAnimatedProperties && (double)GetAnimationBaseValue(p) == to) return; BeginAnimation(p, null); SetValue(p, to);
        }
        protected override void OnRender(DrawingContext d)
        {
            base.OnRender(d); double a = (double)GetValue(FromProperty), b = (double)GetValue(UpToProperty), h = ActualHeight; if (b - a < 1 || Ink == null) return; if (Orientation == Orientation.Vertical) { Rect v = new Rect(0, a, ActualWidth, b - a); double c = Math.Min(Round, (b - a) / 2); d.DrawRoundedRectangle(Ink, null, v, c, c); if (Rim != null) { v.Inflate(-.5, -.5); d.DrawRoundedRectangle(null, new Pen(Rim, 1), v, c - .5, c - .5); } return; } Rect r = Line > 0 ? new Rect(a, h - Line, b - a, Line) : new Rect(a, 0, b - a, h); double round = Line > 0 ? Line / 2 : Math.Min(Round, h / 2); d.DrawRoundedRectangle(Ink, null, r, round, round); if (Rim != null) { r.Inflate(-.5, -.5); d.DrawRoundedRectangle(null, new Pen(Rim, 1), r, round - .5, round - .5); }
        }
    }
}
