using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BoxBox
{
    /// What changed in a list, in a card or in a line of words. The pages go on drawing themselves again from nothing; here the drawing from before is
    /// compared with the new one, and only what is really new comes in, only what changed place slides there. The same thing drawn again does not move.
    public static partial class Glide
    {
        sealed class Row { public string Key; public FrameworkElement What; public Point At; public List<Row> In; }
        const int Many = 60, Budget = 10; /* a longer list is simply there; past the budget the eye does not follow */
        static readonly DependencyProperty KeptProperty = DependencyProperty.RegisterAttached("Kept", typeof(object), typeof(Glide)), RestlessProperty = DependencyProperty.RegisterAttached("Restless", typeof(int[]), typeof(Glide)), SaidProperty = DependencyProperty.RegisterAttached("Said", typeof(int), typeof(Glide)), LeavingProperty = DependencyProperty.RegisterAttached("Leaving", typeof(bool), typeof(Glide));
        static int left;

        /// Words without what counts: "Baixando 12%" and "Baixando 13%" are the same line.
        internal static string Bare(string s) { if (string.IsNullOrEmpty(s)) return ""; System.Text.StringBuilder b = new System.Text.StringBuilder(s.Length); foreach (char c in s) if (!char.IsDigit(c) && c != ',' && c != '.' && c != ' ') b.Append(c); return b.ToString(); }
        /// Who a row is: its first words. A card that is waiting or that failed is known by that, whatever it says.
        static string Name(DependencyObject o, int deep)
        {
            FrameworkElement e = o as FrameworkElement; if (e == null || deep > 7 || e.Visibility != Visibility.Visible) return ""; string tag = e.Tag as string; if (tag == "reading" || tag == "failed") return "~" + tag; TextBlock t = e as TextBlock; if (t != null) return t.Text.Length < 3 ? "" : Bare(t.Text); Decorator d = e as Decorator; if (d != null) return Name(d.Child, deep + 1);
            Panel p = e as Panel; if (p != null) { foreach (UIElement u in p.Children) { string n = Name(u, deep + 1); if (n != "") return n; } return ""; } ContentControl c = e as ContentControl; if (c == null) return ""; string s = c.Content as string; return s != null ? s.Length < 3 ? "" : Bare(s) : Name(c.Content as DependencyObject, deep + 1);
        }
        static Panel Inner(FrameworkElement e) { while (e is Decorator) e = ((Decorator)e).Child as FrameworkElement; return e is StackPanel || e is Grid || e is UniformGrid ? (Panel)e : null; }
        static Point Offset(FrameworkElement e) { TranslateTransform t = e.RenderTransform as TranslateTransform; return t == null ? new Point() : new Point(t.X, t.Y); }
        static List<Row> Rows(Panel p, int deep)
        {
            List<Row> l = new List<Row>(); Dictionary<string, int> seen = new Dictionary<string, int>(); string last = ""; foreach (UIElement u in p.Children)
            {
                FrameworkElement e = u as FrameworkElement; if (e == null || e.Visibility != Visibility.Visible) continue; string k = Name(e, 0); if (k == "") k = e.ActualHeight > 40 ? "~shape" : "-" + last; else last = k; /* a line between two rows goes with the one above it */ int n; if (seen.TryGetValue(k, out n)) { seen[k] = n + 1; k += "#" + n; } else seen[k] = 1;
                Row r = new Row { Key = k, What = e, At = e.TranslatePoint(new Point(), p) }; Panel inside = deep < 3 && e.ActualHeight > 110 ? Inner(e) : null; if (inside != null && inside.Children.Count <= Many) r.In = Rows(inside, deep + 1); l.Add(r);
            }
            return l;
        }
        /// Called before a panel is emptied and filled again.
        internal static void Keep(Panel p)
        {
            if (!On || p == null || Entering || !p.IsVisible || p.Children.Count > Many || p.GetValue(KeptProperty) != null) return; List<Row> was = Rows(p, 0); p.SetValue(KeptProperty, was); p.Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(delegate // after the filling, before the screen is drawn
            {
                p.ClearValue(KeptProperty); if (!On || Entering || !p.IsVisible || p.Children.Count > Many) return; p.UpdateLayout(); int[] calm = (int[])p.GetValue(RestlessProperty); if (calm == null) p.SetValue(RestlessProperty, calm = new int[2]); int now = Environment.TickCount; bool soon = calm[0] != 0 && now - calm[0] < 1500; if (soon && calm[1] >= 3) { calm[0] = now; return; } // something that is new every second is not news
                left = Budget; int n = 0; Compare(was, Rows(p, 0), ref n); if (left == Budget) return; calm[1] = soon ? calm[1] + 1 : 0; calm[0] = now;
            }));
        }
        /// Empties a panel that is about to be filled again.
        internal static void Clear(Panel p) { Keep(p); p.Children.Clear(); }
        static void Compare(List<Row> was, List<Row> now, ref int n)
        {
            Dictionary<string, Row> old = new Dictionary<string, Row>(), fresh = new Dictionary<string, Row>(); bool woke = was.Count == 0; foreach (Row r in was) { old[r.Key] = r; if (r.Key[0] == '~') woke = true; } foreach (Row r in now) fresh[r.Key] = r; for (int i = 0; i < now.Count && left > 0; i++)
            {
                Row r = now[i], o; if (old.TryGetValue(r.Key, out o)) { Point off = Offset(r.What); Vector d = o.At - r.At + new Vector(off.X, off.Y); if ((Math.Abs(d.X) > 1 || Math.Abs(d.Y) > 1) && Seen(r.What, d)) { Slip(r.What, d.X, d.Y); left--; } if (o.In != null && r.In != null) Compare(o.In, r.In, ref n); continue; }
                if (!woke && r.Key[0] != '~' && was.Count == now.Count && !fresh.ContainsKey(was[i].Key)) continue; /* the same row, with other words */ if (!Seen(r.What, new Vector())) continue; Come(r.What, 0, Near, n++ * Gap, Calm); left--;
            }
        }
        /// Whether it is inside the window, where it is or where it was.
        static bool Seen(FrameworkElement e, Vector from)
        {
            Window w = Window.GetWindow(e); if (w == null) return true; Rect r; try { r = e.TransformToAncestor(w).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight)); } catch (InvalidOperationException) { return false; } Rect all = new Rect(0, 0, w.ActualWidth, w.ActualHeight); if (r.IntersectsWith(all)) return true; r.Offset(from); return r.IntersectsWith(all);
        }
        /// Goes from where it stood to where it is, without fading: it is the same thing in another place.
        internal static void Slip(FrameworkElement e, double x, double y)
        {
            if (!On || Math.Abs(x) < 1 && Math.Abs(y) < 1) return; TranslateTransform t = Shifter(e); if (t == null) return; double left_ = Base(t, TranslateTransform.XProperty), top = Base(t, TranslateTransform.YProperty); if (Math.Abs(x) >= 1) Run(t, TranslateTransform.XProperty, left_ + x, left_, 0, Long, Swift, null); if (Math.Abs(y) >= 1) Run(t, TranslateTransform.YProperty, top + y, top, 0, Long, Swift, delegate { Frosted.Follow(false); });
        }
        /// Something opens or closes: it does so at once, and what is below it on the page goes along to its new place instead of jumping.
        internal static void Shift(FrameworkElement what, Action change)
        {
            if (!On || !what.IsVisible && VisualTreeHelper.GetParent(what) == null) { change(); return; } List<KeyValuePair<FrameworkElement, Point>> after = new List<KeyValuePair<FrameworkElement, Point>>(); DependencyObject at = what; List<FrameworkElement> found = new List<FrameworkElement>(); for (int deep = 0; deep < 24; deep++)
            {
                DependencyObject up = VisualTreeHelper.GetParent(at); if (up == null || up is ScrollContentPresenter || up is Window) break; StackPanel s = up as StackPanel; if (s != null && s.Orientation == Orientation.Vertical) for (int i = s.Children.IndexOf((UIElement)at) + 1; i > 0 && i < s.Children.Count; i++) { FrameworkElement e = s.Children[i] as FrameworkElement; if (e != null && e.IsVisible) found.Add(e); } at = up;
            }
            FrameworkElement top = at as FrameworkElement; if (top == null || top == what) { change(); return; } foreach (FrameworkElement e in found) if (e != top && after.Count < Budget * 2) after.Add(new KeyValuePair<FrameworkElement, Point>(e, e.TranslatePoint(new Point(), top))); change(); top.UpdateLayout(); left = Budget; foreach (KeyValuePair<FrameworkElement, Point> k in after) { if (!k.Key.IsVisible || left == 0) continue; Point off = Offset(k.Key); Vector d = k.Value - k.Key.TranslatePoint(new Point(), top) + new Vector(off.X, off.Y); if (Math.Abs(d.Y) < 1 || !Seen(k.Key, d)) continue; Slip(k.Key, 0, d.Y); left--; }
        }
        /// Something that floats over the page comes and goes. Asking again for what is already so changes nothing. gone: after it left, or at once when nothing moves.
        internal static void Show(FrameworkElement e, bool on, double y, Action gone)
        {
            bool leaving = (bool)e.GetValue(LeavingProperty), there = e.Visibility == Visibility.Visible && !leaving; if (on == there && !leaving) { if (!on && gone != null) gone(); return; } if (on) { e.ClearValue(LeavingProperty); Halt(e, UIElement.OpacityProperty); e.CacheMode = null; /* the picture of an arrival that was cut short would stay for ever */ e.IsHitTestVisible = true; e.Visibility = Visibility.Visible; if (y != 0) Come(e, 0, y, 0, Long); return; } if (leaving) return;
            Action end = delegate { e.ClearValue(LeavingProperty); e.IsHitTestVisible = true; e.CacheMode = null; e.Visibility = Visibility.Collapsed; if (gone != null) gone(); }; if (!On || !e.IsVisible) { Halt(e, UIElement.OpacityProperty); end(); return; } double now = e.Opacity; e.SetValue(LeavingProperty, true); e.IsHitTestVisible = false; /* what is under it answers from now on */ Run(e, UIElement.OpacityProperty, now, 0, 0, Quick, Soft, end);
        }
        /// The words of a line changed. Only another sentence settles; a number that ticks does not.
        internal static void Said(TextBlock t, string was, string now)
        {
            if (string.IsNullOrEmpty(was) || was == now || !On || Entering || !t.IsVisible || Bare(was) == Bare(now)) return; int at = (int)t.GetValue(SaidProperty), tick = Environment.TickCount; t.SetValue(SaidProperty, tick == 0 ? 1 : tick); if (at != 0 && tick - at >= 0 && tick - at < 2000) return; Swap(t, 0);
        }
        /// A value changed while the person was looking. The first one, and what was different when the page came back, are simply shown: counting up to them would show numbers that never were.
        internal static bool Watched { get { return On && !Entering; } }

        [StructLayout(LayoutKind.Sequential)] struct Spot { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
        [DllImport("user32")] static extern IntPtr WindowFromPoint(Spot p); [DllImport("user32")] static extern bool GetWindowRect(IntPtr w, out Box b); [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr w, out int id); static readonly int me = System.Diagnostics.Process.GetCurrentProcess().Id;
        /// Another program is over the five points of the window that are looked at. Asked only when something is about to move.
        internal static bool Covered(IntPtr w)
        {
            Box b; if (w == IntPtr.Zero || !GetWindowRect(w, out b)) return false; double[] x = { .5, .2, .8, .2, .8 }, y = { .5, .2, .2, .8, .8 }; for (int i = 0; i < 5; i++) { Spot p = new Spot(); p.X = b.L + (int)((b.R - b.L) * x[i]); p.Y = b.T + (int)((b.B - b.T) * y[i]); IntPtr top = WindowFromPoint(p); int id; if (top == IntPtr.Zero) return false; GetWindowThreadProcessId(top, out id); if (id == me) return false; } return true;
        }
    }

    /// What a control does under the finger, for the styles: the trigger says the value, and here it goes there, or is simply there when nothing may move.
    /// A switch that is already on when its page opens does not slide: only a change with the person looking does.
    public static class Feel
    {
        static DependencyProperty Make(string name, object start, PropertyChangedCallback on) { return DependencyProperty.RegisterAttached(name, start.GetType(), typeof(Feel), new PropertyMetadata(start, on)); }
        public static readonly DependencyProperty ShowProperty = Make("Show", 0.0, delegate(DependencyObject o, DependencyPropertyChangedEventArgs a) { Go((FrameworkElement)o, o, UIElement.OpacityProperty, (double)a.NewValue, (double)a.NewValue > 0 ? Glide.Touch : Glide.Quick, Glide.Soft); });
        public static double GetShow(DependencyObject o) { return (double)o.GetValue(ShowProperty); } public static void SetShow(DependencyObject o, double v) { o.SetValue(ShowProperty, v); }
        public static readonly DependencyProperty SizeProperty = Make("Size", 1.0, delegate(DependencyObject o, DependencyPropertyChangedEventArgs a)
        {
            FrameworkElement e = (FrameworkElement)o; ScaleTransform s = e.RenderTransform as ScaleTransform; if (s == null || s.IsFrozen) { e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = s = new ScaleTransform(1, 1); } double to = (double)a.NewValue; bool back = to == 1; foreach (DependencyProperty p in new DependencyProperty[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Go(e, s, p, to, back ? Glide.Calm : Glide.Touch, back ? Glide.Spring : Glide.Soft);
        });
        public static double GetSize(DependencyObject o) { return (double)o.GetValue(SizeProperty); } public static void SetSize(DependencyObject o, double v) { o.SetValue(SizeProperty, v); }
        public static readonly DependencyProperty RightProperty = Make("Right", 0.0, delegate(DependencyObject o, DependencyPropertyChangedEventArgs a) { FrameworkElement e = (FrameworkElement)o; TranslateTransform t = e.RenderTransform as TranslateTransform; if (t == null || t.IsFrozen) e.RenderTransform = t = new TranslateTransform(); Go(e, t, TranslateTransform.XProperty, (double)a.NewValue, Glide.Quick, Glide.Swift); });
        public static double GetRight(DependencyObject o) { return (double)o.GetValue(RightProperty); } public static void SetRight(DependencyObject o, double v) { o.SetValue(RightProperty, v); }
        /// A list that opens under its field comes down from it.
        public static readonly DependencyProperty DropProperty = Make("Drop", false, delegate(DependencyObject o, DependencyPropertyChangedEventArgs a) { if ((bool)a.NewValue) ((FrameworkElement)o).Loaded += delegate { Glide.Come((FrameworkElement)o, 0, -Glide.Near, 0, Glide.Quick); }; });
        public static bool GetDrop(DependencyObject o) { return (bool)o.GetValue(DropProperty); } public static void SetDrop(DependencyObject o, bool v) { o.SetValue(DropProperty, v); }
        static void Go(FrameworkElement e, DependencyObject o, DependencyProperty p, double to, int ms, IEasingFunction ease)
        {
            double now = (double)o.GetValue(p); Glide.Halt(o, p); o.SetValue(p, to); if (e.IsLoaded && e.IsVisible && Math.Abs(now - to) > .001 && Glide.On) Glide.Run(o, p, now, to, 0, ms, ease, null);
        }
    }
}
