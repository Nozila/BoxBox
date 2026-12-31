using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// One or two readings through time, on one scale, with the line that must not be crossed and the stretches that matter marked. With no words under it, it is only the drawing.
    public sealed class Trail_ : NetGraph_
    {
        readonly List<double[]> runs = new List<double[]>(); readonly List<string> inks = new List<string>(); double low, high = 1, limit = double.NaN; string said; string[] feet; double[][] lit = new double[0][]; string litInk = "Text"; Func<double, string> tell; string unit = "";
        /// limit: NaN when there is none; feet: null leaves only the drawing; NaN in a reading is a gap.
        internal void Set(double from, double to, double line, string name, string[] foot, string of) { low = from; high = Math.Max(from + 1e-6, to); limit = line; said = name; feet = foot; unit = of ?? ""; runs.Clear(); inks.Clear(); InvalidateVisual(); }
        internal void Run(double[] v, string ink) { runs.Add(v ?? new double[0]); inks.Add(ink); InvalidateVisual(); }
        /// spans: from and to, each from 0 to 1.
        internal void Light(double[][] spans, string ink) { lit = spans ?? new double[0][]; litInk = ink; InvalidateVisual(); }
        /// What the pointer reads, from the place it is in.
        internal void Tells(Func<double, string> say) { tell = say; }
        protected override void OnRender(DrawingContext d)
        {
            bool bare = feet == null; double full = ActualWidth, w = bare ? full : full - 56, h = bare ? ActualHeight - 1 : ActualHeight - 22; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, full, ActualHeight)); if (w < 20 || h < 10) return; Func<double, double> y = delegate(double v) { return h - 1 - Math.Max(0, Math.Min(1, (v - low) / (high - low))) * (h - 6); };
            foreach (double[] s in lit) { double a = s[0] * w, b = Math.Max(a + 1.5, s[1] * w); d.PushOpacity(.13); d.DrawRectangle(Ink(litInk), null, new Rect(a, 0, b - a, h)); d.Pop(); }
            if (!bare) { double each = Step(high - low, 3); for (double v = Math.Ceiling(low / each) * each; v <= high + 1e-9; v += each) { Rule(d, 0, w, y(v)); FormattedText t = Words(v.ToString("0.#", Lang.Culture) + unit, "SoftText"); d.DrawText(t, new Point(full - t.Width, Math.Max(-1, y(v) - t.Height / 2))); } for (int i = 0; i < feet.Length; i++) { FormattedText t = Words(feet[i], "SoftText"); double at = feet.Length == 1 ? 0 : i / (feet.Length - 1.0) * w; d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, at - t.Width / 2)), h + 5)); } } else Rule(d, 0, w, h - .5);
            for (int k = 0; k < runs.Count; k++)
            {
                double[] v = runs[k]; if (v.Length < 2) continue; StreamGeometry g = new StreamGeometry(), under = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) using (StreamGeometryContext u = under.Open()) { bool open = false; double end = 0; for (int i = 0; i < v.Length; i++) { double x = i * w / (v.Length - 1); if (double.IsNaN(v[i])) { if (open) u.LineTo(new Point(end, h), false, false); open = false; continue; } Point p = new Point(x, y(v[i])); if (!open) { c.BeginFigure(p, false, false); u.BeginFigure(new Point(x, h), true, true); u.LineTo(p, false, false); open = true; } else { c.LineTo(p, true, true); u.LineTo(p, false, false); } end = x; } if (open) u.LineTo(new Point(end, h), false, false); }
                d.PushOpacity(.12); d.DrawGeometry(Ink(inks[k]), null, under); d.Pop(); d.DrawGeometry(null, Round(Ink(inks[k]), 1.8), g);
            }
            if (!double.IsNaN(limit)) { Pen p = new Pen(Ink("Hot"), 1.5); p.DashStyle = new DashStyle(new double[] { 3, 3 }, 0); double at = y(limit); d.DrawLine(p, new Point(0, at), new Point(w, at)); if (said != null) { FormattedText t = Words(said, "Hot"); double over = at - t.Height - 2 < 0 ? at + 2 : at - t.Height - 2; d.DrawRoundedRectangle(Ink("Card"), null, new Rect(0, over, t.Width + 8, t.Height), 3, 3); d.DrawText(t, new Point(4, over)); } }
            if (At < 0 || At > w || tell == null) return; string say = tell(At / w); if (say == null) return; d.DrawLine(new Pen(Ink("SoftText"), 1), new Point(At, 0), new Point(At, h)); Tip(d, At, full, say.Split('\n'));
        }
    }

    /// The lines that tie one place to many, drawn behind them: straight down from it, along the gaps, and into each one from above.
    public sealed class Wires_ : FrameworkElement
    {
        internal readonly List<FrameworkElement> Ends = new List<FrameworkElement>(); internal readonly HashSet<FrameworkElement> Lit = new HashSet<FrameworkElement>();
        protected override void OnRender(DrawingContext d)
        {
            if (Ends.Count == 0) return; List<Rect> at = new List<Rect>(); foreach (FrameworkElement e in Ends) at.Add(e.ActualWidth < 1 ? Rect.Empty : new Rect(e.TranslatePoint(new Point(0, 0), this), new Size(e.ActualWidth, e.ActualHeight))); if (at.Exists(delegate(Rect r) { return r.IsEmpty; })) return; double top = double.MaxValue, mid = ActualWidth / 2; foreach (Rect r in at) top = Math.Min(top, r.Y); double bus = top / 2; List<Rect> first = at.FindAll(delegate(Rect r) { return r.Y < top + 1; });
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < Ends.Count; i++) // the ones that ask for attention are drawn over the others
            {
                bool hot = Lit.Contains(Ends[i]); if (hot != (pass == 1)) continue; Rect r = at[i]; double x = r.X + r.Width / 2; List<Point> way = new List<Point> { new Point(mid, 0), new Point(mid, bus) }; if (r.Y > top + 1) { double gap = first.Count < 2 ? -8 : first[0].Right + (first[1].X - first[0].Right) / 2; foreach (Rect f in first) { int n = first.IndexOf(f); if (n + 1 < first.Count) { double here = f.Right + (first[n + 1].X - f.Right) / 2; if (Math.Abs(here - x) < Math.Abs(gap - x)) gap = here; } } way.Add(new Point(gap, bus)); way.Add(new Point(gap, r.Y - bus)); way.Add(new Point(x, r.Y - bus)); } else way.Add(new Point(x, bus)); way.Add(new Point(x, r.Y));
                Brush ink = TryFindResource(hot ? "Accent" : "Track") as Brush; Pen p = new Pen(ink, hot ? 2.5 : 2); p.LineJoin = PenLineJoin.Round; p.StartLineCap = p.EndLineCap = PenLineCap.Round; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(way[0], false, false); for (int k = 1; k < way.Count; k++) { if (k + 1 == way.Count) { c.LineTo(way[k], true, true); break; } Vector a = way[k] - way[k - 1], b = way[k + 1] - way[k]; double turn = Math.Min(9, Math.Min(a.Length, b.Length) / 2); if (turn < 1) { c.LineTo(way[k], true, true); continue; } a.Normalize(); b.Normalize(); c.LineTo(way[k] - a * turn, true, true); c.QuadraticBezierTo(way[k], way[k] + b * turn, true, true); } } d.DrawGeometry(null, p, g); d.DrawEllipse(ink, null, new Point(x, r.Y), 4, 4);
            }
        }
    }
}
