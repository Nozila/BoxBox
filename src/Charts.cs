using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// A small line without axes for a monitor. From 0 to 100, or from 30 °C on when it shows heat, so that two of them can be compared.
    public sealed class Spark : FrameworkElement
    {
        int[] past = new int[0]; string ink = "Text"; public void Set(int[] p, string color) { past = p ?? new int[0]; ink = color; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 10 || h < 10) return; Brush b = TryFindResource(ink) as Brush ?? Brushes.Gray, line = TryFindResource("Line") as Brush; if (past.Length < 2) return; d.DrawRectangle(line, null, new Rect(0, h - 1, w, 1));
            double low = (Tag as string) == "heat" ? 30 : 0; double step = w / (Watcher.Kept - 1), left = w - (past.Length - 1) * step; StreamGeometry g = new StreamGeometry(), a = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) using (StreamGeometryContext e = a.Open()) { e.BeginFigure(new Point(left, h), true, true); for (int i = 0; i < past.Length; i++) { Point p = new Point(left + i * step, h - 1 - Math.Max(0, Math.Min(100, past[i]) - low) / (100 - low) * (h - 4)); if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); e.LineTo(p, false, false); } e.LineTo(new Point(w, h), false, false); }
            d.PushOpacity(.14); d.DrawGeometry(b, null, a); d.Pop(); Pen pen = new Pen(b, 1.8); pen.LineJoin = PenLineJoin.Round; d.DrawGeometry(null, pen, g);
        }
    }

    /// How full something is, as a bar. A tall one is made of blocks, that light up one after the other: the amount is read without measuring the bar with the eyes.
    public sealed class Meter : FrameworkElement
    {
        static readonly DependencyProperty LevelProperty = DependencyProperty.Register("Level", typeof(double), typeof(Meter), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        /* Cells: how far one thing has gone, in blocks as in the pages, also where the line is thin. Lines that are compared with each other stay whole. */ public bool Cells; double level = -1; string ink = "Text"; bool told; public void Set(double v, string color) { if (Math.Abs(v - level) < .002 && ink == color) return; level = v; if (ink != color) InvalidateVisual(); ink = color; double to = Math.Max(0, Math.Min(1, v)); if (told && Glide.Watched) Glide.To(this, LevelProperty, to, .015, Glide.Long); else { Glide.Halt(this, LevelProperty); SetValue(LevelProperty, to); } told = true; }
        protected override void OnRender(DrawingContext d) { double w = ActualWidth, h = ActualHeight, r = h / 2; if (h >= 12 || Cells) { Blocks(d, w, h); return; } d.DrawRoundedRectangle(TryFindResource("Fill") as Brush, null, new Rect(0, 0, w, h), r, r); double at = (double)GetValue(LevelProperty); if (level <= 0) return; d.DrawRoundedRectangle(TryFindResource(ink) as Brush, null, new Rect(0, 0, Math.Max(h, w * at), h), r, r); }
        void Blocks(DrawingContext d, double w, double h)
        {
            bool thin = h < 12; double gap = thin ? 2 : 3, round = thin ? 1.5 : 2; int n = Math.Max(1, (int)((w + gap) / (thin ? 6 : 9))); double step = (w + gap) / n, wide = step - gap, full = level <= 0 ? 0 : (double)GetValue(LevelProperty) * n; Brush none = TryFindResource("Fill") as Brush, ink = TryFindResource(this.ink) as Brush; for (int i = 0; i < n; i++) { Rect r = new Rect(i * step, 0, wide, h); d.DrawRoundedRectangle(none, null, r, round, round); double much = i == 0 && full > 0 ? 1 : Math.Max(0, Math.Min(1, full - i)); if (much <= .02) continue; d.PushOpacity(much); d.DrawRoundedRectangle(ink, null, r, round, round); d.Pop(); }
        }
    }

    /// One bar per logical processor. A full one stands out, because a single one is enough to hold a game back.
    public sealed class Cores : FrameworkElement
    {
        int[] use = new int[0]; public void Set(int[] v) { use = v ?? new int[0]; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d) { int n = use.Length; double w = ActualWidth, h = ActualHeight; if (n == 0 || w < 20) return; double step = w / n, wide = Math.Max(2, Math.Min(14, step - 3)); for (int i = 0; i < n; i++) { double x = i * step + (step - wide) / 2, high = Math.Max(2, use[i] / 100.0 * h), r = Math.Min(2.5, wide / 2); d.DrawRoundedRectangle(TryFindResource("Fill") as Brush, null, new Rect(x, 0, wide, h), r, r); d.DrawRoundedRectangle(TryFindResource(use[i] >= 95 ? "Hot" : "Cpu") as Brush, null, new Rect(x, h - high, wide, high), r, r); } }
    }

    /// Parts of a whole, side by side in a fixed order.
    public sealed class Shares : FrameworkElement
    {
        double[] part = new double[0]; string[] ink; public void Set(double[] p, string[] colors) { part = p; ink = colors; int n = 0; foreach (double x in p) if (x > .004) n++; Visibility = n > 1 ? Visibility.Visible : Visibility.Collapsed; /* one color from end to end says nothing */ InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, sum = 0, x = 0; foreach (double p in part) sum += p; if (sum <= 0 || w < 20) return; d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 5, 5)); int left = 0; foreach (double p in part) if (p > .004) left++; double room = w - 2 * (left - 1); for (int i = 0; i < part.Length; i++) { if (part[i] <= .004) continue; double wide = room * part[i] / sum; d.DrawRectangle(TryFindResource(ink[i]) as Brush, null, new Rect(x, 0, Math.Max(1, wide), h)); x += wide + 2; } d.Pop();
        }
    }

    /// How long the game spent at each frame rate, with the goal marked.
    public sealed class Bars : FrameworkElement
    {
        public Bars() { Glide.Reveal(this); }
        Report r; double at = -1; static readonly CultureInfo Br = Lang.Culture; List<Span_> few; public void Set(Report report) { r = report; few = Spans(r); Height = few == null ? 120 : few.Count * 28 + 2; InvalidateVisual(); }
        internal struct Span_ { public double From, To; public int Count; }
        /// When nearly all the time went to a few rates, the ones where almost nothing happened become one line, and each line can be read. null: the time is spread, and its shape is what matters.
        internal static List<Span_> Spans(Report r)
        {
            int n = r == null || r.Bars == null ? 0 : r.Bars.Length, most = 0; if (n == 0) return null; foreach (int b in r.Bars) most = Math.Max(most, b); if (most == 0) return null; int a = 0, z = n - 1; while (r.Bars[a] < most * .1) a++; while (r.Bars[z] < most * .1) z--; List<Span_> l = new List<Span_>(); Action<int, int> add = delegate(int i, int j) { while (i <= j && r.Bars[i] == 0) i++; while (j >= i && r.Bars[j] == 0) j--; if (i > j) return; Span_ s = new Span_(); s.From = r.From + i * r.Step; s.To = r.From + (j + 1) * r.Step - 1; for (int k = i; k <= j; k++) s.Count += r.Bars[k]; l.Add(s); };
            add(0, a - 1); for (int i = a; i <= z; i++) add(i, i); add(z + 1, n - 1); return l.Count > 6 ? null : l;
        }
        void Lines(DrawingContext d)
        {
            double all = 0, w = ActualWidth, left = 104, right = 52; foreach (Span_ s in few) all += s.Count; double[] parts = few.ConvertAll<double>(delegate(Span_ s) { return s.Count / all; }).ToArray(); int[] whole = Ui.Whole(parts); for (int i = 0; i < few.Count; i++) { Span_ s = few[i]; double y = i * 28 + 1, share = s.Count / all; FormattedText t = Words(s.From.ToString("0") + (s.To > s.From ? Lang.To + s.To.ToString("0") : "") + " FPS", "Text"), p = Words(Ui.Portion(share, whole[i]), "Text"); p.SetFontWeight(FontWeights.SemiBold); double room = Math.Max(10, w - left - Math.Max(right, p.Width + 14)); d.DrawText(t, new Point(0, y + 13 - t.Height / 2)); d.DrawText(p, new Point(w - p.Width, y + 13 - p.Height / 2)); d.DrawRoundedRectangle(TryFindResource("Track") as Brush, null, new Rect(left, y + 8, room, 10), 5, 5); d.DrawRoundedRectangle(TryFindResource(s.To + 1 > r.Goal * .97 ? "Accent" : "SoftText") as Brush, null, new Rect(left, y + 8, Math.Max(10, room * share), 10), 5, 5); }
        }
        protected override void OnMouseMove(MouseEventArgs e) { at = e.GetPosition(this).X; InvalidateVisual(); } protected override void OnMouseLeave(MouseEventArgs e) { at = -1; InvalidateVisual(); }
        FormattedText Words(string s, string ink) { return new FormattedText(s, Br, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 13, TryFindResource(ink) as Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight - 22; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight)); if (r == null || r.Bars.Length == 0 || w < 60) return; if (few != null) { Lines(d); return; } int n = r.Bars.Length, most = 1, all = 0; foreach (int b in r.Bars) { most = Math.Max(most, b); all += b; } double step = w / n, wide = Math.Max(2, Math.Min(26, step - 2)); int over = at < 0 ? -1 : (int)(at / step);
            for (int i = 0; i < n; i++) { double high = r.Bars[i] == 0 ? 0 : Math.Max(2, r.Bars[i] / (double)most * (h - 22)), from = r.From + i * r.Step; if (high == 0) continue; d.PushOpacity(from + r.Step > r.Goal * .97 ? 1 : .45); d.DrawRoundedRectangle(TryFindResource("Accent") as Brush, null, new Rect(i * step + (step - wide) / 2, h - high, wide, high), 3, 3); d.Pop(); }
            d.DrawRectangle(TryFindResource("Line") as Brush, null, new Rect(0, h, w, 1)); double goal = (r.Goal - r.From) / r.Step * step; if (goal >= 0 && goal <= w) { d.DrawLine(new Pen(TryFindResource("SoftText") as Brush, 1), new Point(goal, 0), new Point(goal, h)); FormattedText g = Words(Lang.T("Meta: ") + r.Goal, "SoftText"); d.DrawText(g, new Point(goal + 6 + g.Width > w ? goal - 6 - g.Width : goal + 6, 0)); }
            int skip = Math.Max(1, (int)Math.Ceiling(46 / step)); for (int i = 0; i < n; i += skip) { FormattedText t = Words((r.From + i * r.Step).ToString("0"), "SoftText"); d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, (i + .5) * step - t.Width / 2)), h + 4)); }
            if (over >= 0 && over < n) { FormattedText t = Words((r.From + over * r.Step).ToString("0") + (r.Step > 1 ? Lang.To + (r.From + (over + 1) * r.Step - 1).ToString("0") : "") + " FPS: " + (r.Bars[over] / (double)all).ToString("0.0%", Br) + Lang.T(" do tempo"), "Text"); double x = Math.Max(0, Math.Min(w - t.Width - 20, over * step - t.Width / 2)); d.DrawRoundedRectangle(TryFindResource("Card") as Brush, new Pen(TryFindResource("Line") as Brush, 1), new Rect(x, 0, t.Width + 20, t.Height + 10), 8, 8); d.DrawText(t, new Point(x + 10, 5)); }
        }
    }

    /// One bar for each day, today at the right. Says the day and the amount of the one under the pointer.
    public sealed class Columns : FrameworkElement
    {
        public Columns() { Glide.Reveal(this); }
        double[] v = new double[0]; Func<int, string> day; Func<int, string> many; double at = -1; static readonly CultureInfo Br = Lang.Culture; public void Set(double[] values, Func<int, string> when, Func<int, string> amount) { v = values; day = when; many = amount; InvalidateVisual(); }
        protected override void OnMouseMove(MouseEventArgs e) { at = e.GetPosition(this).X; InvalidateVisual(); } protected override void OnMouseLeave(MouseEventArgs e) { at = -1; InvalidateVisual(); }
        FormattedText Words(string s, string ink) { return new FormattedText(s, Br, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 13, TryFindResource(ink) as Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight - 22; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight)); int n = v.Length; if (n == 0 || w < 60) return; double most = 1; foreach (double x in v) most = Math.Max(most, x); double step = w / n, wide = Math.Max(3, Math.Min(18, step - 4)); int over = at < 0 ? -1 : Math.Min(n - 1, (int)(at / step)); Brush ink = TryFindResource("Accent") as Brush, past = TryFindResource("SoftText") as Brush; /* only today has the colour */
            for (int i = 0; i < n; i++) { if (v[i] <= 0) continue; double high = Math.Max(4, v[i] / most * (h - 30)), x = i * step + (step - wide) / 2, r = Math.Min(4, Math.Min(wide / 2, high)); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(x, h), true, true); c.LineTo(new Point(x, h - high + r), false, false); c.ArcTo(new Point(x + r, h - high), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false); c.LineTo(new Point(x + wide - r, h - high), false, false); c.ArcTo(new Point(x + wide, h - high + r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false); c.LineTo(new Point(x + wide, h), false, false); } d.PushOpacity(over >= 0 && over != i ? .4 : i == n - 1 || over == i ? 1 : .75); d.DrawGeometry(i == n - 1 ? ink : past, null, g); d.Pop(); }
            d.DrawRectangle(TryFindResource("Line") as Brush, null, new Rect(0, h, w, 1)); FormattedText a = Words(day(0), "SoftText"), z = Words(Lang.T("Hoje"), "Text"), mid = Words(day(n / 2), "SoftText"); d.DrawText(a, new Point(0, h + 4)); d.DrawText(mid, new Point((n / 2 + .5) * step - mid.Width / 2, h + 4)); d.DrawText(z, new Point(w - z.Width, h + 4));
            if (over >= 0) { FormattedText t = Words(day(over) + ": " + many((int)v[over]), "Text"); double x = Math.Max(0, Math.Min(w - t.Width - 20, (over + .5) * step - t.Width / 2 - 10)); d.DrawRoundedRectangle(TryFindResource("Card") as Brush, new Pen(TryFindResource("Line") as Brush, 1), new Rect(x, 0, t.Width + 20, t.Height + 8), 8, 8); d.DrawText(t, new Point(x + 10, 4)); }
        }
    }

    /// When the playing happens: a line for each day of the week, a square for each hour, stronger where there was more of it.
    public sealed class Week : FrameworkElement
    {
        internal const int Least = 3; const double Left_ = 48, Foot = 22; double[,] v = new double[7, 24]; double most; Point at = new Point(-1, -1); public Week() { Height = 7 * 18 + Foot; Glide.Reveal(this); }
        /// Minutes of each hour, Monday first. A session that goes past midnight belongs to both days.
        internal static double[,] Sum(List<Session> l) { double[,] r = new double[7, 24]; foreach (Session s in l) { DateTime t = Store.Time(s.When); if (t.Year < 2000 || s.Seconds <= 0) continue; DateTime end = t.AddSeconds(Math.Min(s.Seconds, 86400)); while (t < end) { DateTime next = t.Date.AddHours(t.Hour + 1); if (next > end) next = end; r[((int)t.DayOfWeek + 6) % 7, t.Hour] += (next - t).TotalMinutes; t = next; } } return r; }
        /// The three hours in a row that hold the most, and how much of everything they are. null when nothing stands out.
        internal static string Peak(double[,] m) { double all = 0, best = 0; int when = 0; double[] h = new double[24]; for (int d = 0; d < 7; d++) for (int i = 0; i < 24; i++) { h[i] += m[d, i]; all += m[d, i]; } for (int i = 0; i < 24; i++) { double x = h[i] + h[(i + 1) % 24] + h[(i + 2) % 24]; if (x > best + .001) { best = x; when = i; } } return all < 60 || best < all * .3 ? null : (best / all).ToString("0%", Lang.Culture) + Lang.T(" do tempo foi entre ") + when + " h" + Lang.T(" e ") + (when + 3) % 24 + " h."; }
        internal void Set(double[,] m) { v = m; most = 0; foreach (double x in m) most = Math.Max(most, x); InvalidateVisual(); }
        protected override void OnMouseMove(MouseEventArgs e) { at = e.GetPosition(this); InvalidateVisual(); } protected override void OnMouseLeave(MouseEventArgs e) { at = new Point(-1, -1); InvalidateVisual(); }
        FormattedText Words(string s, string ink) { return new FormattedText(s, Lang.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 13, TryFindResource(ink) as Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight - Foot; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight)); if (w < 200 || most <= 0) return; double wide = (w - Left_) / 24, high = h / 7; int col = at.X < Left_ || at.Y < 0 || at.Y >= h ? -1 : Math.Min(23, (int)((at.X - Left_) / wide)), row = col < 0 ? -1 : (int)(at.Y / high); Brush none = TryFindResource("Fill") as Brush, ink = TryFindResource("Accent") as Brush;
            for (int y = 0; y < 7; y++) { FormattedText n = Words(Day(y, true), "SoftText"); d.DrawText(n, new Point(0, y * high + (high - n.Height) / 2)); for (int x = 0; x < 24; x++) { Rect r = new Rect(Left_ + x * wide + 1.5, y * high + 1.5, wide - 3, high - 3); d.DrawRoundedRectangle(none, x == col && y == row ? new Pen(TryFindResource("Text") as Brush, 1) : null, r, 3, 3); if (v[y, x] <= 0) continue; d.PushOpacity(.25 + .75 * Math.Sqrt(v[y, x] / most)); d.DrawRoundedRectangle(ink, null, r, 3, 3); d.Pop(); } }
            for (int x = 0; x < 24; x += 3) d.DrawText(Words(x + " h", "SoftText"), new Point(Left_ + x * wide + 1.5, h + 3)); if (col < 0) return; FormattedText t = Words(Day(row, false) + ", " + col + " h: " + (v[row, col] < 1 ? Lang.T("nada") : Clock.Say((int)Math.Round(v[row, col]) * 60)), "Text"); double px = Math.Max(0, Math.Min(w - t.Width - 20, Left_ + (col + .5) * wide - t.Width / 2 - 10)), py = row < 2 ? (row + 1) * high + 4 : row * high - t.Height - 12; d.DrawRoundedRectangle(TryFindResource("Card") as Brush, new Pen(TryFindResource("Line") as Brush, 1), new Rect(px, py, t.Width + 20, t.Height + 8), 8, 8); d.DrawText(t, new Point(px + 10, py + 4));
        }
        static string Day(int i, bool brief) { DateTimeFormatInfo f = Lang.Culture.DateTimeFormat; string s = brief ? f.GetAbbreviatedDayName((DayOfWeek)((i + 1) % 7)) : f.GetDayName((DayOfWeek)((i + 1) % 7)); return Talk.Upper(s.TrimEnd('.')); }
    }

    /// The graphs of a benchmark. Those that run over time share one pointer, so a stutter can be read against the heat of that same second.
    public sealed class TestChart : FrameworkElement
    {
        public string Kind { get; set; } // frames, curve, temp, clock, watts or use
        static readonly CultureInfo Br = Lang.Culture; static double spot = -1; static event Action Moved; Test a, b; double inside = -1; const double Right = 62, Low = 22;
        public TestChart() { Glide.Reveal(this); Kind = "frames"; Loaded += delegate { Moved += Again; }; Unloaded += delegate { Moved -= Again; }; } void Again() { if (Kind != "curve") InvalidateVisual(); }
        public void Set(Test one, Test other) { a = one; b = other; InvalidateVisual(); }
        public static void Point(double seconds) { spot = seconds; if (Moved != null) Moved(); }
        bool Time { get { return Kind != "curve"; } } double Span { get { return a == null ? 1 : Math.Max(1, Math.Max(a.Sum.Seconds, b == null || Kind != "frames" ? 0 : b.Sum.Seconds)); } }
        protected override void OnMouseMove(MouseEventArgs e) { double x = e.GetPosition(this).X / Math.Max(1, ActualWidth - Right); if (Time) Point(x < 0 || x > 1 ? -1 : x * Span); else { inside = x < 0 || x > 1 ? -1 : x; InvalidateVisual(); } }
        protected override void OnMouseLeave(MouseEventArgs e) { inside = -1; if (Time) Point(-1); else InvalidateVisual(); }
        Brush Ink(string n) { return TryFindResource(n) as Brush ?? Brushes.Gray; }
        FormattedText Words(string s, string ink, bool strong) { return new FormattedText(s, Br, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, strong ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), 13, Ink(ink), VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        static Pen Round(Brush b, double w) { Pen p = new Pen(b, w); p.LineJoin = PenLineJoin.Round; p.StartLineCap = p.EndLineCap = PenLineCap.Round; return p; }

        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); double w = ActualWidth - Right, h = ActualHeight - Low; if (a == null || w < 40 || h < 30) return; if (Kind == "frames") Frames(d, w, h); else if (Kind == "curve") Curve(d, w, h); else Sensor(d, w, h);
        }
        void Grid(DrawingContext d, double w, double y, string label) { y = Math.Round(y) + .5; d.DrawLine(new Pen(Ink("Line"), 1), new Point(0, y), new Point(w, y)); FormattedText t = Words(label, "SoftText", false); d.DrawText(t, new Point(w + Right - t.Width, y - t.Height / 2)); }
        void Seconds(DrawingContext d, double w, double h) { double span = Span, step = span <= 40 ? 10 : span <= 80 ? 15 : 30; for (double s = 0; s <= span - step * .3; s += step) { FormattedText t = Words(s.ToString("0") + " s", "SoftText", false); d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, s / span * w - t.Width / 2)), h + 4)); } }
        void Tip(DrawingContext d, double x, double w, double y, params string[] lines)
        {
            List<FormattedText> l = new List<FormattedText>(); double wide = 0, high = 0; for (int i = 0; i < lines.Length; i++) { FormattedText t = Words(lines[i], i == 0 ? "Text" : "SoftText", i == 0); l.Add(t); wide = Math.Max(wide, t.Width); high += t.Height + 1; } double left = x + 12 + wide + 20 > w ? x - 32 - wide : x + 12;
            d.DrawRoundedRectangle(Ink("Card"), new Pen(Ink("Line"), 1), new Rect(left, y, wide + 20, high + 12), 9, 9); double at = y + 6; foreach (FormattedText t in l) { d.DrawText(t, new Point(left + 10, at)); at += t.Height + 1; }
        }
        static double Top(Test t) { Figures f = t.Sum; double slow = f.Sorted[(int)((f.Sorted.Length - 1) * .998)]; return Math.Max(25, Math.Min(120, Math.Max(f.Typical * 2.2, slow * 1.15))); }
        void Frames(DrawingContext d, double w, double h)
        {
            double top = Math.Max(Top(a), b == null ? 0 : Top(b)); Func<double, double> y = delegate(double ms) { return h - 2 - Math.Min(1, ms / top) * (h - 8); }; double before = double.MaxValue; foreach (int fps in new int[] { 15, 20, 30, 60, 144 }) { double at = y(1000.0 / fps); if (1000.0 / fps > top * .97 || Math.Abs(before - at) < 18) continue; before = at; Grid(d, w, at, fps + " FPS"); } Seconds(d, w, h);
            d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h))); if (b != null) Path(d, b, w, y, Round(Ink("SoftText"), 1.3), null); Path(d, a, w, y, Round(Ink("Text"), 1.8), Round(Ink("Hot"), 1.8)); d.Pop();
            if (spot < 0 || spot > Span) return; double x = spot / Span * w; d.DrawLine(new Pen(Ink("SoftText"), 1), new Point(x, 0), new Point(x, h)); double ms1 = Near(a, spot); List<string> tip = new List<string>(); if (ms1 > 0) { tip.Add(ms1.ToString("0.0", Br) + " ms, " + (1000 / ms1).ToString("0") + " FPS"); d.DrawEllipse(Ink("Text"), new Pen(Ink("Card"), 2), new Point(x, y(ms1)), 5, 5); } double[] e = Second(a, spot); if (e != null) tip.Add("CPU " + e[Test.CpuTemp].ToString("0") + Lang.T(" °C, placa ") + e[Test.GpuTemp].ToString("0") + " °C"); double ms2 = b == null ? 0 : Near(b, spot); if (ms2 > 0) tip.Add(Lang.T("Comparado: ") + ms2.ToString("0.0", Br) + " ms"); if (tip.Count > 0) Tip(d, x, w, 4, tip.ToArray());
        }
        /// One point per two pixels: the middle frame of that slice, and a spike when one of them took far longer.
        void Path(DrawingContext d, Test t, double w, Func<double, double> y, Pen line, Pen spike)
        {
            int columns = Math.Max(20, (int)(w / 2)), column = 0; double span = Span * 1000, sum = 0; List<double> here = new List<double>(); StreamGeometry g = new StreamGeometry(); bool open = false; List<Point[]> spikes = new List<Point[]>();
            using (StreamGeometryContext c = g.Open())
            {
                Action put = delegate { if (here.Count == 0) return; double most = 0; foreach (double v in here) most = Math.Max(most, v); here.Sort(); double mid = here[here.Count / 2]; Point p = new Point((column + .5) * w / columns, y(mid)); if (!open) { c.BeginFigure(p, false, false); open = true; } else c.LineTo(p, true, true); if (most > 25 && most > mid * 1.9 || here.Count == 1 && most > 60) spikes.Add(new Point[] { p, new Point(p.X, y(most)) }); here.Clear(); };
                foreach (int f in t.Frames) { sum += f / 1000.0; int k = Math.Min(columns - 1, (int)(sum / span * columns)); if (k != column) { put(); column = k; } here.Add(f / 1000.0); } put();
            }
            if (spike != null) foreach (Point[] s in spikes) d.DrawLine(spike, s[0], s[1]); d.DrawGeometry(null, line, g);
        }
        static double Near(Test t, double seconds) { double sum = 0, worst = 0, slice = t.Sum.Seconds / 400; foreach (int f in t.Frames) { sum += f / 1000000.0; if (sum > seconds + slice) break; if (sum >= seconds - slice) worst = Math.Max(worst, f / 1000.0); } return worst; }
        static double[] Second(Test t, double seconds) { double[] best = null; foreach (double[] e in t.Each) if (best == null || Math.Abs(e[0] - seconds) < Math.Abs(best[0] - seconds)) best = e; return best; }

        /// Across: share of the frames, stretched towards the slow end. Up: the rate that share reaches.
        static readonly double[] Marks = { .5, .9, .99, .999 }; static double Across(double share) { return Math.Log10(.5 / (1 - share)) / Math.Log10(.5 / .001); } static double Share(double x) { return 1 - .5 / Math.Pow(10, x * Math.Log10(.5 / .001)); }
        void Curve(DrawingContext d, double w, double h)
        {
            double top = Math.Max(a.Sum.Reached(.5), b == null ? 0 : b.Sum.Reached(.5)) * 1.12; Func<double, double> y = delegate(double fps) { return h - 1 - Math.Min(1, fps / top) * (h - 6); }; double each = top > 160 ? 60 : top > 70 ? 30 : 15; while (each / top * (h - 6) < 18) each *= 2; for (double f = 0; f < top; f += each) Grid(d, w, y(f), f.ToString("0") + " FPS");
            foreach (double m in Marks) { FormattedText t = Words((m * 100).ToString("0.#", Br) + "%", "SoftText", false); double x = Across(m) * w; d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, x - t.Width / 2)), h + 4)); }
            foreach (Test t in new Test[] { b, a }) { if (t == null) continue; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) for (int i = 0; i <= 120; i++) { Point p = new Point(i / 120.0 * w, y(t.Sum.Reached(Share(i / 120.0)))); if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); } d.DrawGeometry(null, Round(Ink(t == a ? "Text" : "SoftText"), t == a ? 2.2 : 1.6), g); }
            if (inside < 0) return; double s = Share(inside), xx = inside * w, one = a.Sum.Reached(s); d.DrawLine(new Pen(Ink("SoftText"), 1), new Point(xx, 0), new Point(xx, h)); d.DrawEllipse(Ink("Text"), new Pen(Ink("Card"), 2), new Point(xx, y(one)), 5, 5); string say = (s * 100).ToString(s > .98 ? "0.0" : "0", Br) + Lang.T("% dos quadros"); if (b == null) Tip(d, xx, w, 4, one.ToString("0") + Lang.T(" FPS ou mais"), say); else Tip(d, xx, w, 4, one.ToString("0") + Lang.T(" FPS ou mais"), say, Lang.T("Comparado: ") + b.Sum.Reached(s).ToString("0") + " FPS");
        }
        void Sensor(DrawingContext d, double w, double h)
        {
            int c = Kind == "temp" ? Test.CpuTemp : Kind == "clock" ? Test.CpuMhz : Kind == "watts" ? Test.CpuWatts : Test.CpuUse, g = Kind == "temp" ? Test.GpuTemp : Kind == "clock" ? Test.GpuMhz : Kind == "watts" ? Test.GpuWatts : Test.GpuUse; string unit = Kind == "temp" ? " °C" : Kind == "clock" ? " GHz" : Kind == "watts" ? " W" : "%"; double scale = Kind == "clock" ? .001 : 1, most = 0, least = double.MaxValue;
            foreach (double[] e in a.Each) foreach (int k in new int[] { c, g }) if (e[k] >= 0) { most = Math.Max(most, e[k] * scale); least = Math.Min(least, e[k] * scale); } if (least > most) return; double step = Kind == "temp" ? 10 : Kind == "clock" ? 1 : 20, low = Kind == "temp" ? Math.Floor((least - 2) / 10) * 10 : 0, top = Kind == "use" ? 100 : Math.Ceiling((most + step * .1) / step) * step; while ((top - low) / step > 3.1) step *= 2;
            Func<double, double> y = delegate(double v) { return h - 1 - (v * scale - low) / (top - low) * (h - 8); }; for (double v = low; v <= top + .001; v += step) Grid(d, w, y(v / scale), v.ToString("0") + unit); double x = 0; foreach (int k in new int[] { g, c }) { StreamGeometry s = new StreamGeometry(); bool open = false; using (StreamGeometryContext q = s.Open()) foreach (double[] e in a.Each) { if (e[k] < 0) { open = false; continue; } x = Math.Min(1, e[0] / Span) * w; Point p = new Point(x, y(e[k])); if (!open) { q.BeginFigure(p, false, false); open = true; } else q.LineTo(p, true, true); } d.DrawGeometry(null, Round(Ink(k == c ? "Cpu" : "Gpu"), 2), s); }
            Seconds(d, w, h); if (spot < 0 || spot > Span) return; double[] n = Second(a, spot); if (n == null) return; x = spot / Span * w; d.DrawLine(new Pen(Ink("SoftText"), 1), new Point(x, 0), new Point(x, h)); foreach (int k in new int[] { c, g }) if (n[k] >= 0) d.DrawEllipse(Ink(k == c ? "Cpu" : "Gpu"), new Pen(Ink("Card"), 2), new Point(x, y(n[k])), 5, 5); string f = Kind == "clock" ? "0.0" : "0"; Tip(d, x, w, 2, "CPU " + (n[c] * scale).ToString(f, Br) + unit, Lang.T("Placa ") + (n[g] * scale).ToString(f, Br) + unit);
        }
    }
}
