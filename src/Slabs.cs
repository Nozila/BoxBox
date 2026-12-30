using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// Rectangles as big as what each child weighs, the way the map of a disk is read: the eye finds what takes the room before reading a word.
    /// The children come from the heaviest to the lightest, and each one weighs more than zero.
    public sealed class Mosaic : Panel
    {
        const double Seam = 6, Least = 160, Low = 92;
        /// How many fit side by side.
        internal static int Across(double w) { return Math.Max(1, (int)((w + Seam) / (Least + Seam))); }
        /// Rows that fill the width, the first ones with fewer and so larger pieces. Every piece can be read, whatever the sizes are: an area as big as the game
        /// gave one of 70 GB the whole map and left the one beside it a sliver with one letter. The true proportion is in the band of the disk.
        internal static Rect[] Lay(int n, double w, double h) { return Lay(n, w, h, null); }
        /// With the sizes, the bigger one of a row is wider, and none gets narrower than what can be read.
        internal static Rect[] Lay(int n, double w, double h, IList<double> sizes)
        {
            Rect[] r = new Rect[n]; if (n == 0 || w <= 0 || h <= 0) return r; int most = Across(w), rows = (n + most - 1) / most; double best = double.MaxValue; for (int k = rows; k <= n; k++) { double tall = (h + Seam) / k - Seam; if (k > (n + most - 1) / most && tall < Low) break; double wide = (w + Seam) * k / n - Seam, far = Math.Abs(Math.Log(wide / Math.Max(1, tall) / 1.7)); if (far < best) { best = far; rows = k; } }
            int at = 0; double y = 0, high = (h + Seam) / rows; for (int k = 0; k < rows; k++) { int here = n / rows + (k >= rows - n % rows ? 1 : 0); double wide = (w + Seam) / here, low = Math.Min(wide, Least + Seam), rest = w + Seam - low * here, all = 0, x = 0; for (int i = 0; i < here && sizes != null; i++) all += Math.Max(0, sizes[at + i]); for (int i = 0; i < here; i++) { double own = all > 0 ? low + rest * Math.Max(0, sizes[at]) / all : wide; r[at++] = new Rect(x, y, Math.Max(0, own - Seam), Math.Max(0, high - Seam)); x += own; } y += high; } return r;
        }
        internal readonly List<double> Sizes = new List<double>(); IList<double> Told { get { return Sizes.Count == InternalChildren.Count ? Sizes : null; } }
        protected override Size MeasureOverride(Size s) { Size room = new Size(double.IsInfinity(s.Width) ? 0 : s.Width, double.IsInfinity(s.Height) ? 0 : s.Height); Rect[] r = Lay(InternalChildren.Count, room.Width, room.Height, Told); for (int i = 0; i < r.Length; i++) InternalChildren[i].Measure(r[i].Size); return room; }
        protected override Size ArrangeOverride(Size s) { Rect[] r = Lay(InternalChildren.Count, s.Width, s.Height, Told); for (int i = 0; i < r.Length; i++) InternalChildren[i].Arrange(r[i]); return s; }
    }

    /// The pieces that Downloads, Friends, Free and Gallery are put together with: glass of different sizes side by side, a number that is
    /// read from far, and the same page before it has anything, while it asks and when it fails.
    sealed partial class Ui
    {
        /// Which state of a page a picture shows. Only the pictures set it.
        string staged_ = "";
        Border Slab_(UIElement inside) { Border b = new Border(); b.Style = Get<Border>("NoticedBox").Style; b.CornerRadius = new CornerRadius(20); b.Padding = new Thickness(22, 17, 22, 19); b.Child = inside; return b; }
        /// The number that leads a card, thin as in every page of measures. A name or a sentence of that size stays strong: Large_.
        TextBlock Figure_(string text, double size) { TextBlock t = Large_(text, size); t.FontWeight = FontWeights.Light; return t; }
        TextBlock Large_(string text, double size) { TextBlock t = new TextBlock(); t.Text = Tied(text); t.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); t.FontWeight = FontWeights.SemiBold; t.FontSize = size; t.LineHeight = Math.Round(size * 1.1); t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.TextTrimming = TextTrimming.CharacterEllipsis; System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); return t; }
        TextBlock Label_(string text, double size) { TextBlock t = new TextBlock(); t.Text = text; t.FontSize = size; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }
        /// A small text that never takes more than one line.
        TextBlock Brief_(string text) { TextBlock t = Small(text); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }
        /// The first line of a slab: what it is about and, at the right, what can be done with all of it.
        FrameworkElement Top_(string title, FrameworkElement aside) { TextBlock t = Label_(title, 15); t.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); return new Header_(t, aside); }
        void Put_(StackPanel to, FrameworkElement e) { if (e == null) return; e.Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, 0, 0); to.Children.Add(e); }
        /// Side by side, all as tall as the tallest. What is null is left out, and the others share its room.
        static Grid Beside_(double[] parts, params FrameworkElement[] all)
        {
            Grid g = new Grid(); for (int i = 0; i < all.Length; i++) { if (all[i] == null) continue; if (g.ColumnDefinitions.Count > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(parts[i], GridUnitType.Star) }); all[i].Margin = new Thickness(0); Grid.SetColumn(all[i], g.ColumnDefinitions.Count - 1); g.Children.Add(all[i]); } return g;
        }
        /// One over the other, all as tall as each other, filling the height there is.
        static Grid Above_(List<FrameworkElement> all) { Grid g = new Grid(); foreach (FrameworkElement e in all) { if (g.RowDefinitions.Count > 0) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) }); g.RowDefinitions.Add(new RowDefinition()); e.Margin = new Thickness(0); Grid.SetRow(e, g.RowDefinitions.Count - 1); g.Children.Add(e); } return g; }
        /// The card that one of the older builders makes, taken out of the column, to stand beside another one. null when it made none.
        Border Loose_(Action<StackPanel> make) { StackPanel s = new StackPanel(); make(s); if (s.Children.Count == 0) return null; Border b = s.Children[0] as Border; s.Children.Clear(); if (b != null) { b.CornerRadius = new CornerRadius(20); b.Padding = new Thickness(22, 17, 22, 19); } return b; }
        /// A button that says what it does before the click.
        Button Told_(Button b, string about) { TextBlock t = Label_(b.Content as string ?? "", 13.5); StackPanel s = new StackPanel(); s.Children.Add(t); if (about != null) { TextBlock m = Small(about); s.Children.Add(m); AutomationProperties.SetHelpText(b, about); } b.Style = (Style)Window.Resources["Leaf"]; b.Padding = new Thickness(14, 8, 14, 9); b.Content = s; return b; }
        /// The state of a whole page or of a part of it: big words, why, and the way out of it.
        Border State_(string glyph, string title, string text, params Button[] ways)
        {
            DockPanel d = new DockPanel(); TextBlock g = Symbol(glyph, glyph == "\uE783" ? "Hot" : "SoftText"); g.FontSize = 40; g.Width = 72; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(6, 0, 10, 0); Face face = Face_(60, Temper.Page(glyph, title), glyph == "\uE783" ? 5 : 4, g); face.VerticalAlignment = VerticalAlignment.Center; face.Margin = new Thickness(4, 0, 24, 0); g.Visibility = Visibility.Collapsed; d.Children.Add(face); d.Children.Add(g); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Large_(title, 24); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); if (text != null) { TextBlock m = Small(text); m.FontSize = 14; m.LineHeight = 21; m.MaxWidth = 720; m.HorizontalAlignment = HorizontalAlignment.Left; m.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(m); }
            WrapPanel row = new WrapPanel(); foreach (Button b in ways) if (b != null) { b.Margin = new Thickness(0, 14, 9, 0); row.Children.Add(b); } if (row.Children.Count > 0) s.Children.Add(row); d.Children.Add(s); Border x = Slab_(d); x.Padding = new Thickness(22, 30, 26, 32); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); return x;
        }
        Button Strong_(string text, Action click) { Button b = Act(text, click); b.Style = (Style)Window.Resources["Primary"]; b.FontSize = 14; b.Padding = new Thickness(18, 8, 18, 9); return b; }
        /// The shape of what is about to come. It does not blink: the words of the page say what is being waited for.
        Border Ghost_(double high, params double[] lines)
        {
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Top; for (int i = 0; i < lines.Length; i++) { Border b = new Border(); b.Height = i == 1 ? 46 : 14; b.CornerRadius = new CornerRadius(7); b.Margin = new Thickness(0, i == 0 ? 2 : 14, 0, 0); b.SetResourceReference(Border.BackgroundProperty, "Fill"); Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(lines[i], GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(.001, 1 - lines[i]), GridUnitType.Star) }); g.Children.Add(b); s.Children.Add(g); }
            Border x = Slab_(s); x.Height = high; return x;
        }
        /// The drawing of a game by its name, when this computer has one; if not, its initials.
        FrameworkElement Cube_(string name, string steam, double size)
        {
            foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && string.Equals(g.Value.Name, name, StringComparison.OrdinalIgnoreCase)) return Badge(g.Key, g.Value, size); return Badge("loja:" + (steam ?? name), new GameInfo { Name = name, App = steam }, size);
        }

        // ---- a page that is drawn again keeps the keyboard where it was
        static string Mark__(DependencyObject o) { FrameworkElement f = o as FrameworkElement; if (f == null) return null; if (f.Tag is string && (string)f.Tag != "") return "#" + f.Tag; string n = AutomationProperties.GetName(f); if (!string.IsNullOrEmpty(n)) return n; ContentControl c = f as ContentControl; return c == null ? null : c.Content as string; }
        static Control Spot__(DependencyObject at, string mark) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) { DependencyObject o = VisualTreeHelper.GetChild(at, i); Control c = o as Control; if (c != null && c.Focusable && Mark__(c) == mark) return c; c = Spot__(o, mark); if (c != null) return c; } return null; }
        void Again_(FrameworkElement area, Action build)
        {
            Visual had = Keyboard.FocusedElement as Visual; string mark = had != null && area.IsAncestorOf(had) ? Mark__(had) : null; Glide.Keep(area as Panel); build(); if (string.IsNullOrEmpty(mark)) return; area.UpdateLayout(); Control c = Spot__(area, mark); if (c != null) c.Focus();
        }
    }

    /// The title of a card and what stands at its right end. When the two do not fit in one line the second goes under the title: neither covers the other.
    sealed class Ends_ : Panel
    {
        /// The words under a bar: what there is now ends where the filled part ends, and the most there can be stands at the end of the bar.
        readonly double part; readonly UIElement now, far;
        internal Ends_(double part, UIElement now, UIElement far) { this.part = Math.Max(0, Math.Min(1, part)); this.now = now; this.far = far; Children.Add(now); if (far != null) Children.Add(far); }
        protected override Size MeasureOverride(Size s) { double high = 0, wide = 0; foreach (UIElement e in Children) { e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); high = Math.Max(high, e.DesiredSize.Height); wide += e.DesiredSize.Width; } return new Size(double.IsInfinity(s.Width) ? wide : Math.Min(s.Width, wide), high); }
        protected override Size ArrangeOverride(Size s) { double end = far == null ? s.Width : s.Width - far.DesiredSize.Width; if (far != null) far.Arrange(new Rect(new Point(Math.Max(0, end), 0), far.DesiredSize)); now.Arrange(new Rect(new Point(Math.Max(0, Math.Min(s.Width * part - now.DesiredSize.Width, end - (far == null ? 0 : 12) - now.DesiredSize.Width)), 0), now.DesiredSize)); return s; }
    }
    sealed class Header_ : Panel
    {
        const double Gap = 14; readonly UIElement title, aside;
        internal Header_(UIElement title, UIElement aside) { this.title = title; this.aside = aside; Children.Add(title); if (aside != null) Children.Add(aside); }
        protected override Size MeasureOverride(Size s)
        {
            Size free = new Size(double.PositiveInfinity, double.PositiveInfinity); title.Measure(free); if (aside == null) { title.Measure(new Size(s.Width, free.Height)); return title.DesiredSize; } aside.Measure(free); double both = title.DesiredSize.Width + Gap + aside.DesiredSize.Width; if (both <= s.Width) return new Size(both, Math.Max(title.DesiredSize.Height, aside.DesiredSize.Height));
            title.Measure(new Size(s.Width, free.Height)); aside.Measure(new Size(s.Width, free.Height)); return new Size(Math.Max(title.DesiredSize.Width, aside.DesiredSize.Width), title.DesiredSize.Height + 2 + aside.DesiredSize.Height);
        }
        protected override Size ArrangeOverride(Size s)
        {
            if (aside == null) { title.Arrange(new Rect(s)); return s; } Size a = title.DesiredSize, b = aside.DesiredSize; if (a.Width + Gap + b.Width <= s.Width + .01) { title.Arrange(new Rect(0, (s.Height - a.Height) / 2, a.Width, a.Height)); aside.Arrange(new Rect(s.Width - b.Width, (s.Height - b.Height) / 2, b.Width, b.Height)); }
            else { title.Arrange(new Rect(0, 0, Math.Min(a.Width, s.Width), a.Height)); aside.Arrange(new Rect(0, a.Height + 2, Math.Min(b.Width, s.Width), b.Height)); } return s;
        }
    }

    /// Columns of the same width where each row is only as tall as what is in it. In the common grid one tall piece stretches every row, and the short ones get a hole under them.
    sealed class Tiers_ : System.Windows.Controls.Primitives.UniformGrid
    {
        List<double> highs = new List<double>();
        int Across { get { return Math.Max(1, Columns); } }
        List<UIElement> Shown { get { List<UIElement> l = new List<UIElement>(); foreach (UIElement e in InternalChildren) if (e.Visibility != Visibility.Collapsed) l.Add(e); return l; } }
        protected override Size MeasureOverride(Size s)
        {
            List<UIElement> l = Shown; int n = Across; double wide = 0, high = 0; highs = new List<double>(); for (int i = 0; i < l.Count; i++) { l[i].Measure(new Size(s.Width / n, double.PositiveInfinity)); wide = Math.Max(wide, l[i].DesiredSize.Width); if (i % n == 0) highs.Add(0); highs[i / n] = Math.Max(highs[i / n], l[i].DesiredSize.Height); } foreach (double h in highs) high += h; return new Size(double.IsInfinity(s.Width) ? wide * n : Math.Min(s.Width, wide * n), high);
        }
        protected override Size ArrangeOverride(Size s)
        {
            List<UIElement> l = Shown; int n = Across; double each = s.Width / n, y = 0; for (int i = 0; i < l.Count; i++) { if (i > 0 && i % n == 0) y += highs[i / n - 1]; l[i].Arrange(new Rect(i % n * each, y, each, highs[i / n])); } return s;
        }
    }
}
