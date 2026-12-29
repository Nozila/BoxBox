using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// The curve of voltage and clock. A point is chosen with the mouse or with the arrows to the sides, and goes up and down by dragging or with the other two arrows.
    public sealed class VoltGraph : FrameworkElement
    {
        List<VoltPoint> all = new List<VoltPoint>(); int at = -1; bool dragging; public Action Changed = delegate { }, Chosen = delegate { }; const double Left = 46, Low = 24, Top = 10;
        public VoltGraph() { Focusable = true; FocusVisualStyle = null; Cursor = Cursors.Cross; ClipToBounds = true; }
        public int At { get { return at; } } public VoltPoint Point { get { return at >= 0 && at < all.Count ? all[at] : null; } }
        public void Set(List<VoltPoint> l) { all = l ?? new List<VoltPoint>(); if (at >= all.Count) at = -1; if (at < 0 && all.Count > 0) at = all.Count / 2; InvalidateVisual(); Chosen(); }
        double Span { get { return Math.Max(1, all[all.Count - 1].Mv - all[0].Mv); } }
        int Floor { get { int v = 99999; foreach (VoltPoint p in all) v = Math.Min(v, Math.Min(p.Mhz, p.Now)); return Math.Max(0, v / 200 * 200); } } int Roof { get { int v = 0; foreach (VoltPoint p in all) v = Math.Max(v, Math.Max(p.Mhz, p.Now)); return v / 200 * 200 + 200; } }
        double X(int mv) { return Left + (ActualWidth - Left - 8) * (mv - all[0].Mv) / Span; } double Y(double mhz) { int f = Floor; return Top + (ActualHeight - Top - Low) * (1 - (mhz - f) / Math.Max(1, Roof - f)); }
        void Write(DrawingContext d, string s, double x, double y, bool right) { FormattedText t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, TryFindResource("SoftText") as Brush, 1); d.DrawText(t, new Point(right ? x - t.Width : x - t.Width / 2, y)); }
        void Path_(DrawingContext d, bool shipped, Pen pen) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) for (int i = 0; i < all.Count; i++) { Point p = new Point(X(all[i].Mv), Y(shipped ? all[i].Mhz : all[i].Now)); if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); } d.DrawGeometry(null, pen, g); }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (all.Count < 2 || ActualWidth < 120) return; Brush text = TryFindResource("Text") as Brush, track = TryFindResource("Track") as Brush, soft = TryFindResource("SoftText") as Brush; Pen grid = new Pen(track, 1), shipped = new Pen(soft, 1.4), mine = new Pen(text, 2.4); shipped.DashStyle = new DashStyle(new double[] { 3, 3 }, 0); int f = Floor, r = Roof, step = r - f > 1600 ? 400 : 200;
            for (int m = f; m <= r; m += step) { double y = Math.Round(Y(m)) + .5; d.DrawLine(grid, new Point(Left, y), new Point(ActualWidth - 8, y)); Write(d, m.ToString(), Left - 8, y - 8, true); } int first = (all[0].Mv + 99) / 100 * 100; for (int v = first; v <= all[all.Count - 1].Mv; v += 100) Write(d, v + " mV", Math.Min(X(v), ActualWidth - 26), ActualHeight - 17, false);
            Path_(d, true, shipped); Path_(d, false, mine); VoltPoint p = Point; if (p == null) return; double px = X(p.Mv), py = Y(p.Now); d.DrawLine(new Pen(soft, 1), new Point(px, Top), new Point(px, ActualHeight - Low)); d.DrawEllipse(text, null, new Point(px, py), 5.5, 5.5); if (IsKeyboardFocused) d.DrawEllipse(null, new Pen(text, 1.5), new Point(px, py), 9, 9);
        }
        int Near(double x) { int best = -1; double far = 1e9; for (int i = 0; i < all.Count; i++) { double w = Math.Abs(X(all[i].Mv) - x); if (w < far) { far = w; best = i; } } return best; }
        void Pull(double y) { if (Point == null) return; int f = Floor, before = Point.Shift; double mhz = f + (1 - (y - Top) / Math.Max(1, ActualHeight - Top - Low)) * (Roof - f); VoltPlan.Move(all, at, (int)Math.Round(mhz - Point.Mhz)); if (Point.Shift != before) { InvalidateVisual(); Chosen(); } }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); if (all.Count == 0) return; Point p = e.GetPosition(this); at = Near(p.X); dragging = Math.Abs(Y(all[at].Now) - p.Y) < 16; if (dragging) CaptureMouse(); InvalidateVisual(); Chosen(); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) Pull(e.GetPosition(this).Y); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!dragging) return; dragging = false; ReleaseMouseCapture(); Changed(); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { if (dragging) { dragging = false; Changed(); } }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (all.Count == 0) return; if (e.Key == Key.Left || e.Key == Key.Right) { at = Math.Max(0, Math.Min(all.Count - 1, at + (e.Key == Key.Left ? -1 : 1))); Chosen(); } else if (e.Key == Key.Up || e.Key == Key.Down) { VoltPlan.Move(all, at, all[at].Shift + (e.Key == Key.Up ? VoltPlan.Step : -VoltPlan.Step)); Chosen(); Changed(); } else return; InvalidateVisual(); e.Handled = true;
        }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); } protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); } protected override AutomationPeer OnCreateAutomationPeer() { return new FrameworkElementAutomationPeer(this); }
    }
}
