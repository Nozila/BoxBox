using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BoxBox
{
    /// The covers of a shelf going by, one at a time: the one in front is wide and says which game it is, the others wait their turn at its side. It only walks while it is being seen, stops under the
    /// pointer and under the keyboard, and with less movement it stays where it is.
    public sealed class Passing : Canvas
    {
        internal sealed class One { public string Key, Name, About; public Func<Brush> Art; public Func<FrameworkElement> Mark; public Action Go; }
        sealed class Slot { public One Of; public int At; public Button Face; public Border Picture, Lit; public FrameworkElement Words, Mark; }
        const double Gap = 8; const int Rest = 4200, Walk = 760; readonly List<Slot> slots = new List<Slot>(); readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background); int count; double front, small; string shown = "";
        static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(Passing), new PropertyMetadata(0.0, delegate(DependencyObject o, DependencyPropertyChangedEventArgs e) { ((Passing)o).Lay(); }));
        /// Whether it may walk now: the menu open, the window in sight, movement allowed.
        internal Func<bool> May = delegate { return false; };
        public Passing()
        {
            ClipToBounds = true; timer.Interval = TimeSpan.FromMilliseconds(Rest); timer.Tick += delegate { Beat(); }; IsVisibleChanged += delegate { Wake(); }; Loaded += delegate { Wake(); }; Unloaded += delegate { timer.Stop(); BeginAnimation(AtProperty, null); };
        }
        internal bool Walking { get { return timer.IsEnabled; } } internal string Front { get { Slot s = slots.Find(delegate(Slot x) { return x.At == Turn; }); return s == null ? null : s.Of.Key; } }
        int Turn { get { return slots.Count == 0 ? 0 : (int)Math.Round((double)GetAnimationBaseValue(AtProperty)) % slots.Count; } }
        void Wake() { if (IsVisible && IsLoaded && Passes(count, Room(count, Width, small)) && May()) { if (!timer.IsEnabled) timer.Start(); } else timer.Stop(); }
        /// How many of the waiting ones fit beside the one in front, and whether there is anybody left to come.
        internal static int Room(int count, double wide, double small) { return small <= 0 || double.IsNaN(wide) ? 0 : Math.Max(1, (int)Math.Floor((wide * .52 + Gap * .5) / (small + Gap))); }
        internal static bool Passes(int count, int room) { return count > 1; }
        void Beat() { if (!IsVisible || !May()) { timer.Stop(); return; } if (IsMouseOver || IsKeyboardFocusWithin) return; Next(1); }
        /// The next one comes to the front.
        internal void Next(int by)
        {
            if (slots.Count < 2) return; int from = Turn; double was = from, to = from + by; SetValue(AtProperty, (double)((from + by) % slots.Count)); if (!May()) { BeginAnimation(AtProperty, null); Lay(); return; }
            DoubleAnimation a = new DoubleAnimation(was, to, TimeSpan.FromMilliseconds(Walk)); a.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }; a.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(a, 60); BeginAnimation(AtProperty, a);
        }
        /// Where one stands: how far it is from the front, going around. A little under zero while it leaves.
        internal static double Far(int at, double now, int all) { double d = (at - now) % all; if (d < 0) d += all; return d > all - 1 ? d - all : d; }
        /// Its left side and its width, in a row with no holes at any moment of the walk.
        internal static void Stand(double far, double front, double small, out double left, out double wide) { if (far <= 0) { wide = front; left = far * (front + Gap); } else if (far < 1) { wide = front + (small - front) * far; left = far * (front + Gap); } else { wide = small; left = front + Gap + (far - 1) * (small + Gap); } }
        void Lay()
        {
            double now = (double)GetValue(AtProperty); int all = slots.Count; if (all == 0) return; now %= all; foreach (Slot s in slots)
            {
                double far = all == 1 ? 0 : Far(s.At, now, all), left, wide; Stand(far, front, small, out left, out wide); double seen = Math.Max(0, Math.Min(1, count - far)); /* the same game comes back at the end only when its place is free */ bool there = seen > .01 && left < Width && left + wide > 0; s.Face.Visibility = there ? Visibility.Visible : Visibility.Collapsed; if (!there) continue; SetLeft(s.Face, left); s.Picture.Width = wide; double lead = Math.Max(0, 1 - Math.Abs(far) * 1.7); s.Words.Opacity = lead; if (s.Mark != null) s.Mark.Opacity = 1 - lead; s.Words.Visibility = lead > .01 ? Visibility.Visible : Visibility.Hidden; s.Face.Opacity = seen * (far <= 0 ? 1 : 1 - .34 * Math.Min(1, far)); s.Face.IsTabStop = far < .5 && far > -.5;
            }
        }
        /// The same games as before keep their place in the walk.
        internal void Fill(List<One> games, double wide, double high)
        {
            count = games.Count; Width = wide; Height = high; small = Math.Round(high * .68); front = count == 1 ? wide : Math.Max(wide * .46, wide - Gap - 2 * (small + Gap) + Gap); if (count == 2) front = wide - Gap - small; string key = wide + "x" + high; foreach (One o in games) key += "|" + o.Key + o.About; if (key == shown) { Wake(); return; } string had = Front; shown = key; BeginAnimation(AtProperty, null); slots.Clear(); Children.Clear();
            int turns = count > 1 && count < 5 ? 2 : 1; for (int i = 0; i < count * turns; i++) slots.Add(Make(games[i % count], i, high)); int at = had == null ? -1 : games.FindIndex(delegate(One o) { return o.Key == had; }); SetValue(AtProperty, (double)Math.Max(0, at)); Lay(); Wake();
        }
        Slot Make(One o, int at, double high)
        {
            Slot s = new Slot(); s.Of = o; s.At = at; Button b = new Button(); s.Face = b; b.SetResourceReference(StyleProperty, "Row"); b.Padding = new Thickness(0); b.Cursor = System.Windows.Input.Cursors.Hand; Border p = new Border(); s.Picture = p; p.Height = high; p.CornerRadius = new CornerRadius(12); Grid g = new Grid(); p.Child = g; bool low = high < 70;
            Brush art = o.Art(); if (art != null) p.Background = art; else { p.SetResourceReference(Border.BackgroundProperty, "Chosen"); FrameworkElement m = o.Mark(); m.HorizontalAlignment = HorizontalAlignment.Center; m.VerticalAlignment = low ? VerticalAlignment.Center : VerticalAlignment.Top; if (!low) m.Margin = new Thickness(0, high * .16, 0, 0); if (low) { Viewbox v = new Viewbox(); v.Width = v.Height = Math.Round(high * .5); v.Child = m; v.HorizontalAlignment = HorizontalAlignment.Center; v.VerticalAlignment = VerticalAlignment.Center; m = v; s.Mark = v; } g.Children.Add(m); }
            Grid words = new Grid(); s.Words = words; Border shade = new Border(); shade.CornerRadius = p.CornerRadius; LinearGradientBrush k = new LinearGradientBrush(Color.FromArgb((byte)(low ? 150 : 0), 8, 9, 12), Color.FromArgb(232, 8, 9, 12), low ? 0 : 90); if (!low) k.GradientStops.Insert(1, new GradientStop(Color.FromArgb(40, 8, 9, 12), .30)); if (!low) k.GradientStops.Insert(2, new GradientStop(Color.FromArgb(206, 8, 9, 12), .68)); k.Freeze(); shade.Background = k; words.Children.Add(shade); DockPanel d = new DockPanel(); d.Margin = new Thickness(11, 0, 9, low ? 0 : 8); d.VerticalAlignment = low ? VerticalAlignment.Center : VerticalAlignment.Bottom;
            if (o.Go != null) { Border c = new Border(); c.Width = c.Height = 30; c.CornerRadius = new CornerRadius(15); c.Background = Brushes.White; c.Margin = new Thickness(8, 0, 0, 0); c.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = "\uF5B0"; t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); t.FontSize = 12.5; t.Foreground = new SolidColorBrush(Color.FromRgb(14, 15, 18)); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; c.Child = t; DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); }
            StackPanel two = new StackPanel(); two.VerticalAlignment = VerticalAlignment.Center; TextBlock n = new TextBlock(), a = new TextBlock(); n.Text = o.Name; n.FontSize = 14.5; n.FontWeight = FontWeights.SemiBold; n.Foreground = Brushes.White; a.Text = o.About; a.FontSize = 12.5; a.Foreground = new SolidColorBrush(Color.FromRgb(206, 208, 214)); n.TextTrimming = a.TextTrimming = TextTrimming.CharacterEllipsis; two.Children.Add(n); if (!string.IsNullOrEmpty(o.About)) two.Children.Add(a); d.Children.Add(two); words.Children.Add(d); g.Children.Add(words);
            Border lit = new Border(); s.Lit = lit; lit.CornerRadius = p.CornerRadius; lit.BorderThickness = new Thickness(1.5); lit.BorderBrush = Brushes.White; lit.Opacity = 0; lit.IsHitTestVisible = false; g.Children.Add(lit); b.Content = p; b.MouseEnter += delegate { lit.Opacity = .8; }; b.MouseLeave += delegate { lit.Opacity = 0; }; string say = (o.Go == null ? "" : Lang.T("Jogar ", "do")) + o.Name; b.ToolTip = say; AutomationProperties.SetName(b, say); if (o.Go == null) b.IsEnabled = false; else b.Click += delegate { o.Go(); }; Children.Add(b); return s;
        }
        /// A cover that was still being read from the disk has come.
        internal void Paint(string key) { foreach (Slot s in slots) if (s.Of.Key == key) { Brush art = s.Of.Art(); if (art == null) continue; s.Picture.Background = art; Grid g = (Grid)s.Picture.Child; if (g.Children[0] != s.Words) g.Children.RemoveAt(0); } }
    }
}
