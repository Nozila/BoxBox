using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// What the graphs of the network share: the letters, the lines and the words beside the pointer.
    public abstract class NetGraph_ : FrameworkElement
    {
        protected double At = -1; protected override void OnMouseMove(MouseEventArgs e) { At = e.GetPosition(this).X; InvalidateVisual(); } protected override void OnMouseLeave(MouseEventArgs e) { At = -1; InvalidateVisual(); }
        protected Brush Ink(string n) { return TryFindResource(n) as Brush ?? Brushes.Gray; }
        protected FormattedText Words(string s, string ink, double size = 12) { return new FormattedText(s, Lang.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), size, Ink(ink), VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        protected static Pen Round(Brush b, double w) { Pen p = new Pen(b, w); p.LineJoin = PenLineJoin.Round; p.StartLineCap = p.EndLineCap = PenLineCap.Round; return p; }
        protected void Rule(DrawingContext d, double from, double to, double y) { y = Math.Round(y) + .5; d.DrawLine(new Pen(Ink("Line"), 1), new Point(from, y), new Point(to, y)); }
        protected void Tip(DrawingContext d, double x, double w, params string[] lines)
        {
            List<FormattedText> l = new List<FormattedText>(); double wide = 0, high = 0; for (int i = 0; i < lines.Length; i++) { if (lines[i] == null) continue; FormattedText t = Words(lines[i], l.Count == 0 ? "Text" : "SoftText", 13); l.Add(t); wide = Math.Max(wide, t.Width); high += t.Height + 1; } double left = x + 12 + wide + 20 > w ? Math.Max(0, x - 32 - wide) : x + 12;
            d.DrawRoundedRectangle(Ink("Card"), new Pen(Ink("Line"), 1), new Rect(left, 2, wide + 20, high + 12), 9, 9); double at = 8; foreach (FormattedText t in l) { d.DrawText(t, new Point(left + 10, at)); at += t.Height + 1; }
        }
        /// 1, 2 or 5 of something, so that the marks are numbers one reads at once.
        internal static double Step(double top, int most) { if (top <= 0) return 1; double raw = top / most, ten = Math.Pow(10, Math.Floor(Math.Log10(raw))); foreach (double k in new double[] { 1, 2, 5, 10 }) if (ten * k >= raw - 1e-9) return ten * k; return ten * 10; }
    }

    /// How long the way takes, through time: until the router and until the internet, on the same scale. A look that nobody answered is a mark at the top, and never a zero.
    public sealed class Strand_ : NetGraph_
    {
        double[] x = new double[0], a = new double[0], b = new double[0]; string[] feet = new string[0]; Func<int, string> when; string near = "Text", far = "Accent"; double gap = .02; string gone = "Bad"; int few = 1; // gone: the colour of what nobody answered; few: from how many in a row it takes that colour
        /// xs: from 0 to 1; one and two: milliseconds, -1 lost, -2 not asked; hole: how far apart two looks still are the same line.
        internal void Set(double[] xs, double[] one, double[] two, string[] foot, Func<int, string> hour, string ink1, string ink2, double hole, string lost, int least) { gone = lost; few = least; x = xs; a = one; b = two; feet = foot ?? new string[0]; when = hour; near = ink1; far = ink2; gap = hole; InvalidateVisual(); }
        /// The top of the scale: what is common fits with room, and one odd spike does not flatten all the others.
        internal static double Top(double[] a, double[] b) { List<double> l = new List<double>(); foreach (double[] v in new double[][] { a, b }) if (v != null) foreach (double d in v) if (d >= 0) l.Add(d); if (l.Count == 0) return 10; l.Sort(); return Math.Max(5, Math.Min(l[l.Count - 1] * 1.12, l[(int)((l.Count - 1) * .97)] * 1.7)); }
        bool Gone(int i) { return b != null && b[i] == -1; }
        protected override void OnRender(DrawingContext d)
        {
            double full = ActualWidth, w = full - 52, h = ActualHeight - 22; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, full, ActualHeight)); if (w < 30 || h < 16) return; double top = Top(a, b), each = Step(top, 3); Func<double, double> y = delegate(double ms) { return h - 1 - Math.Min(1, ms / top) * (h - 9); };
            { for (double v = 0; v <= top; v += each) { Rule(d, 0, w, y(v)); FormattedText t = Words(v.ToString("0.#", Lang.Culture) + " ms", "SoftText"); d.DrawText(t, new Point(full - t.Width, Math.Max(-1, y(v) - t.Height / 2))); } for (int i = 0; i < feet.Length; i++) { FormattedText t = Words(feet[i], "SoftText"); double at = feet.Length == 1 ? 0 : i / (feet.Length - 1.0) * w; d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, at - t.Width / 2)), h + 5)); } }
            foreach (double[] v in new double[][] { b, a }) { if (v == null) continue; string ink = v == a ? near : far; StreamGeometry g = new StreamGeometry(), under = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) using (StreamGeometryContext u = under.Open()) { bool open = false; double last = 0; for (int i = 0; i < v.Length; i++) { if (v[i] < 0 || open && x[i] - x[i - 1] > gap) { if (open) u.LineTo(new Point(last, h), false, false); open = false; if (v[i] < 0) continue; } Point p = new Point(x[i] * w, y(v[i])); if (!open) { c.BeginFigure(p, false, false); u.BeginFigure(new Point(p.X, h), true, true); u.LineTo(p, false, false); open = true; } else { c.LineTo(p, true, true); u.LineTo(p, false, false); } last = p.X; } if (open) u.LineTo(new Point(last, h), false, false); } d.PushOpacity(v == a ? .06 : .12); d.DrawGeometry(Ink(ink), null, under); d.Pop(); d.DrawGeometry(null, Round(Ink(ink), 1.8), g); }
            for (int i = 0; i < x.Length; i++) { if (!Gone(i)) continue; int n = i; while (n + 1 < x.Length && Gone(n + 1) && x[n + 1] - x[n] <= gap) n++; string red = n - i + 1 >= few ? gone : "SoftText"; double from = Math.Max(0, Math.Min(w - 2.5, x[i] * w - 1.2)), wide = Math.Max(2.5, Math.Min(w, x[n] * w + 1.2) - from); if (n - i > 3) { d.PushOpacity(.1); d.DrawRectangle(Ink(red), null, new Rect(from, 0, wide, h)); d.Pop(); } d.DrawRoundedRectangle(Ink(red), null, new Rect(from, 0, wide, n - i > 3 ? 4 : 11), 1, 1); i = n; }
            if (At < 0 || At > w || x.Length == 0) return; int best = 0; for (int i = 1; i < x.Length; i++) if (Math.Abs(x[i] * w - At) < Math.Abs(x[best] * w - At)) best = i; double px = x[best] * w; d.DrawLine(new Pen(Ink("SoftText"), 1), new Point(px, 0), new Point(px, h)); foreach (double[] v in new double[][] { b, a }) if (v != null && v[best] >= 0) d.DrawEllipse(Ink(v == a ? near : far), new Pen(Ink("Card"), 2), new Point(px, y(v[best])), 4.5, 4.5);
            Func<double, string> say = delegate(double ms) { return ms == -1 ? Lang.T("sem resposta") : Ui.Ms_(ms); }; Tip(d, px, full, when == null ? null : when(best), b != null && b[best] > -1.5 ? Lang.T("Internet: ") + say(b[best]) : null, a != null && a[best] > -1.5 ? Lang.T("Roteador: ") + say(a[best]) : null);
        }
    }

    /// What comes in over the line and what goes out under it. Each side has its own scale, written on it, because what is sent is always so much less.
    public sealed class Tide_ : NetGraph_
    {
        List<double[]> l = new List<double[]>(); string ink = "Accent"; internal void Set(List<double[]> all, string color) { l = all; ink = color; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); if (w < 40 || h < 40) return; double mid = Math.Round(h * .64), most0 = 1e5, most1 = 1e5; foreach (double[] v in l) { most0 = Math.Max(most0, v[0]); most1 = Math.Max(most1, v[1]); } double step = w / (Nerve.Kept - 1), from = w - (l.Count - 1) * step;
            for (int k = 0; k < 2; k++) { if (l.Count < 2) break; StreamGeometry g = new StreamGeometry(), line = new StreamGeometry(); double most = k == 0 ? most0 : most1, room = k == 0 ? mid - 18 : h - mid - 18; using (StreamGeometryContext c = g.Open()) using (StreamGeometryContext e = line.Open()) { c.BeginFigure(new Point(from, mid), true, true); for (int i = 0; i < l.Count; i++) { double off = l[i][k] / most * room; Point p = new Point(from + i * step, k == 0 ? mid - off : mid + off); c.LineTo(p, false, false); if (i == 0) e.BeginFigure(p, false, false); else e.LineTo(p, true, true); } c.LineTo(new Point(w, mid), false, false); } string color = k == 0 ? ink : "SoftText"; d.PushOpacity(.2); d.DrawGeometry(Ink(color), null, g); d.Pop(); d.DrawGeometry(null, Round(Ink(color), 1.5), line); }
            Rule(d, 0, w, mid); d.DrawText(Words(string.Format(Lang.T("Pico de {0} baixando"), Ui.Rate_(most0)), "SoftText"), new Point(0, -2)); FormattedText t = Words(string.Format(Lang.T("Pico de {0} enviando"), Ui.Rate_(most1)), "SoftText"); d.DrawText(t, new Point(0, h - t.Height + 1)); if (l.Count < 2 || At < from) return; int at = Math.Max(0, Math.Min(l.Count - 1, (int)Math.Round((At - from) / step))); double x = from + at * step; d.DrawLine(new Pen(Ink("SoftText"), 1), new Point(x, 14), new Point(x, h - 14)); Tip(d, x, w, "\u2193 " + Ui.Rate_(l[at][0]), "\u2191 " + Ui.Rate_(l[at][1]), string.Format(Lang.T("Há {0} s"), l.Count - 1 - at));
        }
    }

    /// The Wi-Fis around, by channel and by how strong each one arrives. Ours is filled; the ones that share its place are what fights with it.
    public sealed class Air_ : NetGraph_
    {
        static readonly int[] Low = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 }, High = { 36, 40, 44, 48, 52, 56, 60, 64, 100, 104, 108, 112, 116, 120, 124, 128, 132, 136, 140, 144, 149, 153, 157, 161, 165 }; List<Radio_> l = new List<Radio_>(); string ink = "Accent"; internal void Set(List<Radio_> all, string color) { l = all ?? new List<Radio_>(); ink = color; InvalidateVisual(); }
        /// Only the channels of the band in use: the others do not touch it.
        internal static int[] Marks(int mhz, List<Radio_> l) { if (mhz < 3000) return Low; if (mhz < 5925) return High; List<int> all = new List<int>(); foreach (Radio_ r in l) if (r.Mhz >= 5925 && !all.Contains(r.Channel)) all.Add(r.Channel); all.Sort(); return all.ToArray(); }
        /// How many of the others are heard in the same place as ours. In 2.4 GHz each one covers its neighbours too.
        internal static int Rivals(List<Radio_> l) { Radio_ own = l.Find(delegate(Radio_ r) { return r.Mine; }); if (own == null) return -1; int n = 0; foreach (Radio_ r in l) if (!r.Mine && (own.Mhz < 3000 ? r.Mhz < 3000 && Math.Abs(r.Channel - own.Channel) < 5 : r.Mhz == own.Mhz)) n++; return n; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight - 18; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight)); Radio_ own = l.Find(delegate(Radio_ r) { return r.Mine; }); int mhz = own != null ? own.Mhz : l.Count > 0 ? l[0].Mhz : 2400; int[] marks = Marks(mhz, l); if (w < 60 || h < 20 || marks.Length == 0) return; double each = w / marks.Length, wide = mhz < 3000 ? each * 2.2 : each * .62, mine = own == null ? -999 : (Array.IndexOf(marks, own.Channel) + .5) * each; Rule(d, 0, w, h); double before = -99; for (int i = 0; i < marks.Length; i++) { bool must = own != null && marks[i] == own.Channel; FormattedText t = Words(marks[i].ToString(), must ? "Text" : "SoftText", 11); double at = (i + .5) * each, x = at - t.Width / 2; if (!must && (x < before + 7 || Math.Abs(mine - at) < 24)) continue; d.DrawText(t, new Point(x, h + 3)); before = x + t.Width; }
            List<Radio_> order = new List<Radio_>(l); order.Sort(delegate(Radio_ a, Radio_ b) { return a.Mine.CompareTo(b.Mine); }); d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h + 1))); foreach (Radio_ r in order) { int at = Array.IndexOf(marks, r.Channel); if (at < 0 || (r.Mhz < 3000) != (mhz < 3000) || (r.Mhz >= 5925) != (mhz >= 5925)) continue; double x = (at + .5) * each, high = Math.Max(3, Math.Min(1, (r.Rssi + 95) / 50.0) * (h - 4)); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(x - wide, h), true, false); c.BezierTo(new Point(x - wide * .55, h - high * 1.28), new Point(x + wide * .55, h - high * 1.28), new Point(x + wide, h), true, true); } Brush b = Ink(r.Mine ? ink : "SoftText"); d.PushOpacity(r.Mine ? .3 : .1); d.DrawGeometry(b, null, g); d.Pop(); d.PushOpacity(r.Mine ? 1 : .55); d.DrawGeometry(null, new Pen(b, r.Mine ? 2 : 1), g); d.Pop(); } d.Pop();
        }
    }

    /// How strong the Wi-Fi arrives, on the scale the cards use.
    public sealed class Reach_ : NetGraph_
    {
        int now; string ink = "Accent"; internal void Set(int rssi, string color) { now = rssi; ink = color; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth; if (w < 40) return; Func<double, double> x = delegate(double v) { return Math.Max(0, Math.Min(1, (v + 90) / 60)) * w; }; d.DrawRoundedRectangle(Ink("Fill"), null, new Rect(0, 0, w, 8), 4, 4); if (now < 0) d.DrawRoundedRectangle(Ink(ink), null, new Rect(0, 0, Math.Max(8, x(now)), 8), 4, 4); double last = -9; foreach (int v in new int[] { -90, -70, -50, -30 }) { FormattedText t = Words("\u2212" + -v, "SoftText", 11); double at = Math.Max(0, Math.Min(w - t.Width, x(v) - t.Width / 2)); if (at < last + 6) continue; d.DrawText(t, new Point(at, 11)); last = at + t.Width; }
        }
    }
}
