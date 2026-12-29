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
        public static readonly DependencyProperty WeightProperty = DependencyProperty.RegisterAttached("Weight", typeof(double), typeof(Mosaic), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentMeasure));
        public static double GetWeight(DependencyObject o) { return (double)o.GetValue(WeightProperty); } public static void SetWeight(DependencyObject o, double v) { o.SetValue(WeightProperty, v); }
        const double Seam = 6;
        /// Each strip takes as many as it can while they get closer to a square.
        internal static Rect[] Lay(double[] weights, double w, double h)
        {
            Rect[] r = new Rect[weights.Length]; double sum = 0, x = 0, y = 0; foreach (double v in weights) sum += v; if (sum <= 0 || w <= 0 || h <= 0) return r; double k = w * h / sum; for (int i = 0; i < weights.Length; )
            {
                double side = Math.Max(.001, Math.Min(w, h)), area = 0, worst = double.MaxValue; int to = i; while (to < weights.Length) { double next = area + weights[to] * k, thin = next / side, least = weights[to] * k, bad = least <= 0 ? double.MaxValue : Math.Max(weights[i] * k / (thin * thin), thin * thin / least); if (to > i && bad > worst) break; worst = bad; area = next; to++; }
                if (area <= 0) break; double thick = area / side, at = 0; bool stand = w >= h; for (int j = i; j < to; j++) { double along = weights[j] * k / thick; r[j] = stand ? new Rect(x, y + at, thick, along) : new Rect(x + at, y, along, thick); at += along; }
                if (stand) { x += thick; w = Math.Max(0, w - thick); } else { y += thick; h = Math.Max(0, h - thick); } i = to;
            }
            return r;
        }
        /// The lightest ones still get room to be read and clicked: under this share they would be a sliver at the edge.
        internal static double[] Seen_(double[] w) { double sum = 0; foreach (double v in w) sum += v; double[] r = new double[w.Length]; for (int i = 0; i < w.Length; i++) r[i] = Math.Max(w[i], sum * Math.Min(.04, .5 / Math.Max(1, w.Length))); return r; }
        Rect[] Places(Size s) { double[] w = new double[InternalChildren.Count]; for (int i = 0; i < w.Length; i++) w[i] = GetWeight(InternalChildren[i]); w = Seen_(w); Rect[] r = Lay(w, s.Width + Seam, s.Height + Seam); for (int i = 0; i < r.Length; i++) r[i] = new Rect(r[i].X, r[i].Y, Math.Max(0, r[i].Width - Seam), Math.Max(0, r[i].Height - Seam)); return r; }
        protected override Size MeasureOverride(Size s) { Size room = new Size(double.IsInfinity(s.Width) ? 0 : s.Width, double.IsInfinity(s.Height) ? 0 : s.Height); Rect[] r = Places(room); for (int i = 0; i < r.Length; i++) InternalChildren[i].Measure(r[i].Size); return room; }
        protected override Size ArrangeOverride(Size s) { Rect[] r = Places(s); for (int i = 0; i < r.Length; i++) InternalChildren[i].Arrange(r[i]); return s; }
    }

    /// The pieces that Downloads, Friends, Free and Gallery are put together with: glass of different sizes side by side, a number that is
    /// read from far, and the same page before it has anything, while it asks and when it fails.
    sealed partial class Ui
    {
        /// Which state of a page a picture shows. Only the pictures set it.
        string staged_ = "";
        Border Slab_(UIElement inside) { Border b = new Border(); b.Style = Get<Border>("NoticedBox").Style; b.CornerRadius = new CornerRadius(20); b.Padding = new Thickness(22, 17, 22, 19); b.Child = inside; return b; }
        TextBlock Large_(string text, double size) { TextBlock t = new TextBlock(); t.Text = Tied(text); t.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); t.FontWeight = FontWeights.SemiBold; t.FontSize = size; t.LineHeight = Math.Round(size * 1.1); t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.TextTrimming = TextTrimming.CharacterEllipsis; System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); return t; }
        TextBlock Label_(string text, double size) { TextBlock t = new TextBlock(); t.Text = text; t.FontSize = size; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }
        /// A small text that never takes more than one line.
        TextBlock Brief_(string text) { TextBlock t = Small(text); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }
        /// The first line of a slab: what it is about and, at the right, what can be done with all of it.
        DockPanel Top_(string title, FrameworkElement aside) { DockPanel d = new DockPanel(); if (aside != null) { aside.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(aside, Dock.Right); d.Children.Add(aside); } TextBlock t = Label_(title, 15); t.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); d.Children.Add(t); return d; }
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
        Button Told_(Button b, string about) { TextBlock t = Label_(b.Content as string ?? "", 13.5); StackPanel s = new StackPanel(); s.Children.Add(t); if (about != null) { TextBlock m = Small(about); m.FontSize = 12.5; s.Children.Add(m); AutomationProperties.SetHelpText(b, about); } b.Style = (Style)Window.Resources["Leaf"]; b.Padding = new Thickness(14, 8, 14, 9); b.Content = s; return b; }
        /// The state of a whole page or of a part of it: big words, why, and the way out of it.
        Border State_(string glyph, string title, string text, params Button[] ways)
        {
            DockPanel d = new DockPanel(); TextBlock g = Symbol(glyph, glyph == "\uE783" ? "Hot" : "SoftText"); g.FontSize = 40; g.Width = 72; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(6, 0, 10, 0); d.Children.Add(g); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Large_(title, 24); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); if (text != null) { TextBlock m = Small(text); m.FontSize = 14; m.LineHeight = 21; m.MaxWidth = 720; m.HorizontalAlignment = HorizontalAlignment.Left; m.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(m); }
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
}
