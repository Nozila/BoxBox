using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// The mouse of the agent: a window of its own that no click ever reaches, so the mouse of the user stays theirs. It only
    /// spends anything while it moves; parked, it is a still picture.
    sealed class Pointer : IDisposable
    {
        [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("user32")] static extern int SetWindowLong(IntPtr h, int i, int v); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
        readonly Window window = new Window(); readonly Sprite sprite = new Sprite(); readonly IntPtr handle; Point from, to, now; double bend; bool flying; string next = ""; int flight; readonly Stopwatch time = new Stopwatch(); double k = 1, there = 1; /* there: how much Windows stretches this window on the screen it goes to */
        public Pointer()
        {
            window.WindowStyle = WindowStyle.None; window.AllowsTransparency = true; window.Background = Brushes.Transparent; window.ShowInTaskbar = false; window.ShowActivated = false; window.Topmost = true; window.ResizeMode = ResizeMode.NoResize; window.IsHitTestVisible = false; window.Title = "Box Box"; window.Width = window.Height = Sprite.Side; window.Content = sprite; handle = new WindowInteropHelper(window).EnsureHandle(); SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x20 | 0x80 | 0x8000000);
        }
        /// How long a flight takes: long enough to be followed, short enough not to hold the work.
        internal static double Slow = 1; internal static int Flight(double distance) { return distance < 3 ? 0 : (int)(Slow * Math.Max(120, Math.Min(300, 110 + distance * .16))); }
        /// Where it is at a moment of the flight, 0 to 1: a slight curve, slower at both ends.
        internal static Point Path(Point a, Point b, double bend, double t) { double e = t < .5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2; Vector v = b - a, side = new Vector(-v.Y, v.X); return a + v * e + side * bend * Math.Sin(Math.PI * e); }

        /// Goes to a point of the screen and then clicks ("press"), types ("type") or stays ("rest"). Answers how long it takes to arrive.
        public int Go(int x, int y, string then, Color accent, Point start)
        {
            sprite.Accent = accent; to = new Point(x, y); there = Pixels.Ratio(x, y); next = then; if (!window.IsVisible) { now = start; Place(); sprite.BeginAnimation(UIElement.OpacityProperty, null); sprite.Opacity = 1; window.Show(); PresentationSource s = PresentationSource.FromVisual(window); k = s == null || s.CompositionTarget == null ? 1 : s.CompositionTarget.TransformToDevice.M11; Place(); } else { sprite.BeginAnimation(UIElement.OpacityProperty, null); sprite.Opacity = 1; }
            sprite.Calm("rest"); from = now; double far = (to - from).Length; flight = SystemParameters.ClientAreaAnimation ? Flight(far) : 0; bend = to.X >= from.X ? -.07 : .07; time.Restart(); if (flight == 0) { now = to; Place(); Arrive(); return 0; } if (!flying) { flying = true; CompositionTarget.Rendering += Fly; } return flight;
        }
        void Fly(object o, EventArgs e) { double t = Math.Min(1, time.ElapsedMilliseconds / (double)Math.Max(1, flight)); now = Path(from, to, bend, t); Place(); if (t >= 1) { Land(); Arrive(); } }
        void Land() { if (flying) { flying = false; CompositionTarget.Rendering -= Fly; } }
        void Arrive() { if (next == "press") sprite.Press(); else sprite.Calm(next); }
        void Place() { double z = k * there; int side = (int)Math.Round(Sprite.Side * z); using (Pixels.Real()) SetWindowPos(handle, new IntPtr(-1), (int)Math.Round(now.X - Sprite.Tip * z), (int)Math.Round(now.Y - Sprite.Tip * z), side, side, 0x10); }
        public void Think() { if (window.IsVisible && !flying) sprite.Calm("think"); else next = next == "press" ? next : "think"; }
        public void Hide()
        {
            Land(); sprite.Calm("rest"); if (!window.IsVisible) return; if (!SystemParameters.ClientAreaAnimation) { window.Hide(); return; } DoubleAnimation a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)); a.Completed += delegate { if (sprite.Opacity < .02) window.Hide(); }; sprite.BeginAnimation(UIElement.OpacityProperty, a);
        }
        /// For the tests: where the tip is, whether clicks go through, and whether it is moving.
        internal Point At { get { return now; } } internal bool Through { get { return (GetWindowLong(handle, -20) & 0x8000020) == 0x8000020; } } internal bool Flying { get { return flying; } }
        public void Dispose() { Land(); window.Close(); }
    }

    /// The drawing: an arrow in the color of the app and, behind it, the tyre with a band on each side. It rolls while the agent thinks.
    sealed class Sprite : FrameworkElement
    {
        public const double Side = 112, Tip = 34; public Color Accent = Colors.Gold; string state = "rest";
        static readonly DependencyProperty TurnProperty = DependencyProperty.Register("Turn", typeof(double), typeof(Sprite), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)), PushProperty = DependencyProperty.Register("Push", typeof(double), typeof(Sprite), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Geometry arrow = Geometry.Parse("M 0,0 L 6.2,22.5 L 10.9,10.9 L 22.5,6.2 Z");
        internal double Turn { get { return (double)GetValue(TurnProperty); } set { SetValue(TurnProperty, value); } } internal double Push { get { return (double)GetValue(PushProperty); } set { SetValue(PushProperty, value); } }
        /// "rest", "think" or "type". Only the last two move.
        public void Calm(string how)
        {
            if (how == state) return; state = how; if (how == "rest" || !SystemParameters.ClientAreaAnimation) { BeginAnimation(TurnProperty, null); Turn = 0; InvalidateVisual(); return; } DoubleAnimation a = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(how == "type" ? 900 : 1300)); a.RepeatBehavior = RepeatBehavior.Forever; Timeline.SetDesiredFrameRate(a, 30); BeginAnimation(TurnProperty, a);
        }
        public void Press() { Calm("rest"); if (!SystemParameters.ClientAreaAnimation) return; DoubleAnimation a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)); a.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(a, 60); BeginAnimation(PushProperty, a); }
        protected override void OnRender(DrawingContext d) { Draw(d, state); }
        static Brush Flat(Color c, double a) { c.A = (byte)(255 * a); SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
        static Pen Line(Brush b, double w) { Pen p = new Pen(b, w); p.LineJoin = PenLineJoin.Round; p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.Freeze(); return p; }
        void Draw(DrawingContext d, string how)
        {
            Color ink = Color.FromRgb(20, 21, 24); double p = Push; d.PushTransform(new TranslateTransform(Tip, Tip)); if (p > 0 && p < 1) { double r = 5 + 21 * (1 - Math.Pow(1 - p, 3)); d.DrawEllipse(null, Line(Flat(ink, .5 * (1 - p)), 5), new Point(), r, r); d.DrawEllipse(null, Line(Flat(Accent, 1 - p), 2.6), new Point(), r, r); }
            double s = 1 - .15 * Math.Sin(Math.PI * Math.Min(1, p)) * (p < 1 ? 1 : 0); d.PushTransform(new ScaleTransform(s, s)); Point c = new Point(25, 25); d.DrawEllipse(Flat(ink, .22), null, new Point(c.X, c.Y + 2), 12.5, 12.5); if (how == "type") { d.DrawRoundedRectangle(Brushes.White, null, new Rect(c.X, c.Y - 9.2, 38, 18.4), 9.2, 9.2); d.DrawRoundedRectangle(Flat(ink, 1), null, new Rect(c.X, c.Y - 7.6, 36.4, 15.2), 7.6, 7.6); for (int i = 0; i < 3; i++) { double on = .35 + .65 * Math.Max(0, Math.Sin((Turn - i * 55) * Math.PI / 180)); d.DrawEllipse(Flat(Accent, on), null, new Point(c.X + 16.5 + i * 6.4, c.Y), 1.9, 1.9); } }
            d.DrawEllipse(Brushes.White, null, c, 11, 11); d.DrawEllipse(Flat(ink, 1), null, c, 9.6, 9.6); d.PushTransform(new RotateTransform(how == "think" ? Turn : 0, c.X, c.Y)); Pen band = Line(Flat(Accent, 1), 2.4); foreach (int side in new int[] { 0, 180 }) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext x = g.Open()) { x.BeginFigure(On(c, 6.7, side - 46), false, false); x.ArcTo(On(c, 6.7, side + 46), new Size(6.7, 6.7), 0, false, SweepDirection.Clockwise, true, true); } g.Freeze(); d.DrawGeometry(null, band, g); } d.Pop(); d.DrawEllipse(Flat(Color.FromRgb(92, 95, 104), 1), null, c, 2.5, 2.5);
            d.PushTransform(new TranslateTransform(0, 1.6)); d.DrawGeometry(null, Line(Flat(ink, .2), 7), arrow); d.Pop(); d.DrawGeometry(null, Line(Brushes.White, 5.6), arrow); d.DrawGeometry(Flat(ink, 1), Line(Flat(ink, 1), 3), arrow); d.DrawGeometry(Flat(Accent, 1), Line(Flat(Accent, 1), .8), arrow); d.Pop(); d.Pop();
        }
        static Point On(Point c, double r, double degrees) { double a = degrees * Math.PI / 180; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
        /// Every state over a bright and a dark page, twice the size below, for looking at the design.
        internal static int Shot(string png, Color accent)
        {
            DrawingVisual v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) for (int side = 0; side < 2; side++)
                {
                    d.DrawRectangle(new SolidColorBrush(side == 0 ? Color.FromRgb(250, 250, 252) : Color.FromRgb(34, 37, 44)), null, new Rect(0, side * 260, 860, 260)); int x = 0; foreach (string[] one in new string[][] { new string[] { "rest", "1", "parado" }, new string[] { "rest", "0.35", "clicando" }, new string[] { "think", "1", "pensando" }, new string[] { "type", "1", "escrevendo" } }) { Sprite s = new Sprite(); s.Accent = accent; s.Push = double.Parse(one[1], CultureInfo.InvariantCulture); s.Turn = one[0] == "think" ? 58 : one[0] == "type" ? 130 : 0; d.PushTransform(new TranslateTransform(x + 20, side * 260 - 14)); s.Draw(d, one[0]); d.Pop(); d.PushTransform(new TranslateTransform(x + 4, side * 260 + 30)); d.PushTransform(new ScaleTransform(2, 2)); s.Draw(d, one[0]); d.Pop(); d.Pop(); d.DrawText(new FormattedText(one[2], CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, side == 0 ? Brushes.Black : Brushes.White), new Point(x + 110, side * 260 + 28)); x += 212; }
                }
            RenderTargetBitmap b = new RenderTargetBitmap(860, 520, 96, 96, PixelFormats.Pbgra32); b.Render(v); PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (FileStream f = File.Create(png)) p.Save(f); return 0;
        }
    }
}
