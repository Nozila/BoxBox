using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace BoxBox
{
    /// One match from its beginning to its end, in the same blocks as the bands of the tyre: how hard one part worked in each slice of it. The slices in which it was at its limit are the bright ones.
    public sealed class Effort : FrameworkElement
    {
        internal sealed class Slice { public double Value = -1, Full; }
        const double Right = 48, Low = 22, Head = 9 /* half a label, so that the one of the top stands on its line */; List<Slice> all = new List<Slice>(); double minutes, bottom, top = 100; string ink = "Gpu", unit = "%"; public Effort() { Glide.Reveal(this); }
        internal void Set(List<Slice> l, double length, double from, double to, string color, string sign) { all = l; minutes = length; bottom = from; top = to; ink = color; unit = sign; InvalidateVisual(); }
        /// At most so many slices of the same number of readings, the one left over at the end too. A slice without any reading stays empty instead of being guessed.
        internal static List<Slice> Cut(List<Moment> m, int most, Func<Moment, double> value, Func<Moment, double> full)
        {
            List<Slice> l = new List<Slice>(); int each = Math.Max(1, (int)Math.Ceiling(m.Count / (double)most)); for (int i = 0; i < m.Count; i += each)
            {
                Slice s = new Slice(); int n = 0, end = Math.Min(m.Count, i + each); double sum = 0; for (int j = i; j < end; j++) { double v = value(m[j]); if (v > 0) { sum += v; n++; if (full(m[j]) >= .5) s.Full++; } } if (n > 0) { s.Value = sum / n; s.Full /= n; } l.Add(s);
            }
            return l;
        }
        FormattedText Words(string s) { return new FormattedText(s, Lang.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 12.5, TryFindResource("SoftText") as Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth - Right, h = ActualHeight - Low - Head; if (w < 80 || h < 30 || all.Count == 0) return; d.PushTransform(new TranslateTransform(0, Head)); Pen line = new Pen(TryFindResource("Line") as Brush, 1); foreach (double v in new double[] { top, (top + bottom) / 2 }) { double y = Math.Round((1 - (v - bottom) / (top - bottom)) * (h - 1)) + .5; d.DrawLine(line, new Point(0, y), new Point(w, y)); FormattedText t = Words(v.ToString("0") + unit); d.DrawText(t, new Point(w + Right - t.Width, y - t.Height / 2)); }
            Brush lit = TryFindResource(ink) as Brush; double step = w / all.Count, gap = Math.Min(3, step * .3); for (int i = 0; i < all.Count; i++) { Slice s = all[i]; if (s.Value < 0) continue; double tall = Math.Max(3, Math.Min(1, (s.Value - bottom) / (top - bottom)) * (h - 1)); d.PushOpacity(.34 + .66 * s.Full); d.DrawRoundedRectangle(lit, null, new Rect(i * step, h - tall, step - gap, tall), 2, 2); d.Pop(); }
            double each = minutes <= 6 ? 1 : minutes <= 14 ? 2 : minutes <= 35 ? 5 : minutes <= 70 ? 10 : 30; for (double m = 0; m <= minutes + .01; m += each) { FormattedText t = Words(m.ToString("0") + " min"); double x = m / Math.Max(minutes, .1) * w; if (x + t.Width / 2 > w + Right) break; d.DrawText(t, new Point(m == 0 ? 0 : x - t.Width / 2, h + 5)); } d.Pop();
        }
    }
}
