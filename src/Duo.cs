using System;
using System.Windows;
using System.Windows.Media;

namespace BoxBox
{
    /// The instrument of the house: the two bands of the tyre, lit from the bottom up in blocks. The left one is always the processor and the right one is always the
    /// graphics card, and where the face has its eyes stands the number that matters, put there by who uses it.
    public sealed class Duo : FrameworkElement
    {
        const int Blocks = 16; internal const double Half = 60 /* degrees that each band goes above and below the middle */, Thick = .15 /* of the radius */; const double Gap = 1.5;
        static DependencyProperty Make(string name) { return DependencyProperty.Register(name, typeof(double), typeof(Duo), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); }
        static readonly DependencyProperty LeftProperty = Make("Left"), RightProperty = Make("Right"); double left = -1, right = -1, mark; string inkLeft = "Cpu", inkRight = "Gpu"; bool told;
        /// From 0 to 1; below 0 there was no reading and nothing is lit. mark: where the left one is not allowed to pass, 0 for none.
        public void Set(double l, double r, string il, string ir, double limit)
        {
            if (Math.Abs(l - left) < .002 && Math.Abs(r - right) < .002 && il == inkLeft && ir == inkRight && limit == mark) return; left = l; right = r; inkLeft = il; inkRight = ir; mark = limit; Go(LeftProperty, l); Go(RightProperty, r); told = true; InvalidateVisual();
        }
        void Go(DependencyProperty p, double v) { double to = Math.Max(0, Math.Min(1, v)); if (told && Glide.Watched) Glide.To(this, p, to, .015, Glide.Long); else { Glide.Halt(this, p); SetValue(p, to); } }
        /// The radius that fits: the bands do not close above nor below, so a box can be lower than it is wide.
        internal static double Radius(double w, double h) { return Math.Max(0, Math.Min(w / 2, h / (2 * Math.Sin(Half * Math.PI / 180)))) - 1; }
        protected override void OnRender(DrawingContext d)
        {
            double r = Radius(ActualWidth, ActualHeight); if (r < 20) return; Point c = new Point(ActualWidth / 2, ActualHeight / 2); Band(d, c, r, true, (double)GetValue(LeftProperty), inkLeft); Band(d, c, r, false, (double)GetValue(RightProperty), inkRight); if (mark <= 0 || mark >= 1) return;
            double a = Angle(true, mark); Pen p = new Pen(TryFindResource("Text") as Brush, 3); p.StartLineCap = p.EndLineCap = PenLineCap.Round; d.DrawLine(p, On(c, r * (1 - Thick) - 5, a), On(c, r - 1, a));
        }
        static double Angle(bool west, double part) { double a = (Half - 2 * Half * part) * Math.PI / 180; return west ? Math.PI - a : a; }
        static Point On(Point c, double r, double a) { return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
        void Band(DrawingContext d, Point c, double r, bool west, double at, string ink)
        {
            Brush none = TryFindResource("Track") as Brush, lit = TryFindResource(ink) as Brush; double full = at * Blocks, thin = r * (1 - Thick), cut = Gap / r / (2 * Half * Math.PI / 180); for (int i = 0; i < Blocks; i++)
            {
                double from = Angle(west, i / (double)Blocks + cut), to = Angle(west, (i + 1.0) / Blocks - cut); SweepDirection there = west ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, back = west ? SweepDirection.Counterclockwise : SweepDirection.Clockwise; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext s = g.Open()) { s.BeginFigure(On(c, r, from), true, true); s.ArcTo(On(c, r, to), new Size(r, r), 0, false, there, false, false); s.LineTo(On(c, thin, to), false, false); s.ArcTo(On(c, thin, from), new Size(thin, thin), 0, false, back, false, false); }
                d.DrawGeometry(none, null, g); double much = i == 0 && full > 0 ? 1 : Math.Max(0, Math.Min(1, full - i)); if (much <= .02) continue; d.PushOpacity(much); d.DrawGeometry(lit, null, g); d.Pop();
            }
        }
    }
}
