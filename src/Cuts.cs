using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    /// Which words of a page do not fit where they are. It measures what WPF laid out, and nothing has to be on the screen.
    static class Cuts
    {
        internal static bool Told; // a picture asked for the list
        const double Slack = 1.5; // a difference nobody sees
        static bool Icon(string s) { foreach (char c in s) if (!char.IsWhiteSpace(c) && (c < '\uE000' || c > '\uF8FF')) return false; return true; }
        static FormattedText Drawn(TextBlock t, string s) { return new FormattedText(s, Lang.Culture, t.FlowDirection, new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, Brushes.Black, 1); }
        static double Wide(TextBlock t, string s) { return Drawn(t, s).Width; }
        static bool Pressed(DependencyObject o) { for (int i = 0; o != null && i < 8; i++) { if (o is ButtonBase || o is ListBoxItem || o is ComboBox) { StackPanel many = ((ContentControl_(o)) as StackPanel); return many == null || many.Orientation == Orientation.Horizontal; } o = VisualTreeHelper.GetParent(o); } return false; }
        /// The line that explains, under the name of a button or of a choice: it may take two lines, the name may not.
        static bool Note(TextBlock t) { DependencyObject o = t; for (int i = 0; o != null && i < 8; i++) { if (o is ButtonBase || o is ListBoxItem || o is ComboBox) { TextBlock first = First(o); return first != null && first != t; } o = VisualTreeHelper.GetParent(o); } return false; }
        static TextBlock First(DependencyObject o) { TextBlock t = o as TextBlock; if (t != null) return t.Visibility == Visibility.Visible && Said(t).Trim() != "" && !Icon(Said(t)) ? t : null; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { t = First(VisualTreeHelper.GetChild(o, i)); if (t != null) return t; } return null; }
        static object ContentControl_(DependencyObject o) { ContentControl c = o as ContentControl; return c == null ? null : c.Content; }
        static string Said(TextBlock t) { return new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text.Replace("\r", ""); }
        /// null when the words fit. A name that is cut and shows whole when the mouse rests on it is not a fault.
        internal static string Of(TextBlock t)
        {
            string s = Said(t); if (s.Trim().Length < 2 || Icon(s) || t.ActualWidth < 1) return null; double have = t.ActualWidth - t.Padding.Left - t.Padding.Right, need = 0; bool wraps = t.TextWrapping != TextWrapping.NoWrap; string worst = "";
            foreach (string piece in wraps ? s.Split(' ', '\n') : s.Split('\n')) { double w = Wide(t, piece); if (w > need) { need = w; worst = piece; } }
            double loose = System.Windows.Documents.Typography.GetNumeralAlignment(t) == FontNumeralAlignment.Tabular ? Math.Max(Slack, need * .015) : Slack; /* figures of one width are laid out differently from how they are measured here */ if (need > have + loose) { if (t.ToolTip != null) return null; return (wraps ? "palavra partida (" + worst + ")" : "cortado") + ", tem " + have.ToString("0") + " e precisa de " + need.ToString("0"); }
            Geometry g = LayoutInformation.GetLayoutClip(t); if (g != null && (g.Bounds.Width < t.ActualWidth - Slack || g.Bounds.Height < t.ActualHeight - Slack)) return "coberto pela borda, mostra " + g.Bounds.Width.ToString("0") + " x " + g.Bounds.Height.ToString("0") + " de " + t.ActualWidth.ToString("0") + " x " + t.ActualHeight.ToString("0");
            if (wraps && s.Length <= 40 && s.IndexOf('\n') < 0 && Pressed(t) && !Note(t) && t.ActualHeight > 1.7 * Math.Max(double.IsNaN(t.LineHeight) ? 0 : t.LineHeight, t.FontSize * 1.33)) return "botão em " + Math.Round(t.ActualHeight / (t.FontSize * 1.33)) + " linhas"; return null;
        }
        /// Every fault under this element. wide: where the page ends.
        internal static List<string> All(FrameworkElement root, double wide) { List<string> l = new List<string>(); List<Ink> at = new List<Ink>(); Look(root, root, wide, l, at); Near(at, l); return l; }

        // ---- words over words
        sealed class Ink { public string Say; public Rect At; }
        const double Apart = 2; // points that must be left between two texts
        /// Words on top of other words, or so close that they read as one.
        static void Near(List<Ink> at, List<string> to)
        {
            for (int i = 0; i < at.Count; i++) for (int k = i + 1; k < at.Count; k++)
            {
                Ink a = at[i], b = at[k]; if (a.Say == b.Say) continue; /* the same word twice, one over the other, is how a chosen word changes colour */ double x = Math.Max(a.At.Left, b.At.Left) - Math.Min(a.At.Right, b.At.Right), y = Math.Max(a.At.Top, b.At.Top) - Math.Min(a.At.Bottom, b.At.Bottom); if (x >= Apart || y >= Apart) continue; bool over = x < -3 && y < -2; if (!over && (a.Say.Length < 3 || b.Say.Length < 3)) continue; /* a number and its unit */
                string line = "“" + b.Say + "”: " + (over ? "por cima de" : "encostado em") + " “" + a.Say + "”"; if (!to.Contains(line)) to.Add(line);
            }
        }
        /// Letters take less than the whole line they are in: this much is empty above and below them.
        static Rect Letters(Rect r) { double up = r.Height * .2, down = r.Height * .15; return new Rect(r.X, r.Y + up, r.Width, Math.Max(0, r.Height - up - down)); }
        static void Add(string say, Rect r, Visual from, FrameworkElement root, List<Ink> to)
        {
            say = say.Replace('\n', ' ').Trim(); if (say == "" || Icon(say)) return; r = from == root ? r : from.TransformToAncestor(root).TransformBounds(r); for (DependencyObject o = from; o != null && o != root; o = VisualTreeHelper.GetParent(o)) { ScrollContentPresenter p = o as ScrollContentPresenter; if (p != null) r.Intersect(p.TransformToAncestor(root).TransformBounds(new Rect(0, 0, p.ActualWidth, p.ActualHeight))); if (r.IsEmpty) return; } if (r.Width > 1 && r.Height > 1) to.Add(new Ink { Say = say, At = r });
        }
        static void Words(TextBlock t, FrameworkElement root, List<Ink> to)
        {
            if (t.ActualWidth < 1 || t.ActualHeight < 1) return; string s = Said(t); if (s.Trim() == "") return; double w = 0; foreach (string piece in s.Split('\n')) w = Math.Max(w, Wide(t, piece)); w += t.Padding.Left + t.Padding.Right; if (t.TextWrapping != TextWrapping.NoWrap || t.TextTrimming != TextTrimming.None) w = Math.Min(w, t.ActualWidth); double x = t.TextAlignment == TextAlignment.Right ? t.ActualWidth - w : t.TextAlignment == TextAlignment.Center ? (t.ActualWidth - w) / 2 : 0; double lines = Math.Max(1, Math.Round(t.ActualHeight / (t.FontSize * 1.33))), each = t.ActualHeight / lines; Rect one = Letters(new Rect(0, 0, 1, each)); Add(s, new Rect(x, one.Y, w, t.ActualHeight - each + one.Height), t, root, to);
        }
        /// The words that a graph draws by itself: they are not elements, only letters in a drawing.
        static void Drawn(Visual v, FrameworkElement root, List<Ink> to) { DrawingGroup g = VisualTreeHelper.GetDrawing(v); if (g == null) return; List<GlyphRunDrawing> all = new List<GlyphRunDrawing>(); List<Matrix> how = new List<Matrix>(); Runs(g, Matrix.Identity, all, how); Rect had = Rect.Empty; string say = ""; double line = double.NaN; for (int i = 0; i <= all.Count; i++) { GlyphRun r = i < all.Count ? all[i].GlyphRun : null; Rect at = Rect.Empty; double y = 0; if (r != null) { double w = 0; foreach (double a in r.AdvanceWidths) w += a; double size = r.FontRenderingEmSize; at = Rect.Transform(Letters(new Rect(r.BaselineOrigin.X, r.BaselineOrigin.Y - size * 1.05, w, size * 1.33)), how[i]); y = how[i].Transform(r.BaselineOrigin).Y; } if (r != null && !had.IsEmpty && Math.Abs(y - line) < .5 && at.Left >= had.Right - 1 && at.Left - had.Right < 5) { had.Union(at); say += Read(r); continue; } if (!had.IsEmpty) Add(say, had, v, root, to); had = at; line = y; say = r == null ? "" : Read(r); } }
        static string Read(GlyphRun r) { if (r.Characters == null) return ""; char[] c = new char[r.Characters.Count]; r.Characters.CopyTo(c, 0); return new string(c); }
        static void Runs(DrawingGroup g, Matrix m, List<GlyphRunDrawing> to, List<Matrix> how) { if (g.Opacity < .01) return; if (g.Transform != null) { Matrix own = g.Transform.Value; own.Append(m); m = own; } foreach (Drawing d in g.Children) { DrawingGroup in_ = d as DrawingGroup; GlyphRunDrawing t = d as GlyphRunDrawing; if (in_ != null) Runs(in_, m, to, how); else if (t != null && t.GlyphRun != null) { to.Add(t); how.Add(m); } } }

        // ---- what marks the chosen one, and the room on the two sides
        /// The mark of a row of choices has to be exactly under the chosen one, and the row has to have the same room at its two ends.
        static string Marked(Rail r)
        {
            UIElement on = null, first = null, last = null; foreach (UIElement e in r.Children) { if (e.Visibility != Visibility.Visible) continue; if (first == null) first = e; last = e; if (on == null && Selector.GetIsSelected(e)) on = e; } if (first == null || r.Orientation == Orientation.Vertical) return null;
            if (on != null) { double a = on.TranslatePoint(new Point(), r).X + r.Inset, b = a + on.RenderSize.Width - 2 * r.Inset, from = (double)r.GetValue(Rail.FromProperty), to = (double)r.GetValue(Rail.UpToProperty); if (Math.Abs(a - from) > Slack || Math.Abs(b - to) > Slack) return "destaque fora de “" + Name(on) + "”: vai de " + from.ToString("0") + " a " + to.ToString("0") + ", e a escolha de " + a.ToString("0") + " a " + b.ToString("0"); }
            Border box = VisualTreeHelper.GetParent(r) as Border; ListBox list = box == null ? null : box.TemplatedParent as ListBox; if (list == null || list.Background == null || list.HorizontalAlignment == HorizontalAlignment.Stretch) return null; return Sides(first, last, box, "barra de “" + Name(first) + "”");
        }
        static string Name(UIElement e) { TextBlock t = First(e); return t == null ? e.GetType().Name : Said(t).Trim(); }
        internal static string Sides(UIElement first, UIElement last, FrameworkElement box, string who) { double left = first.TranslatePoint(new Point(), box).X, right = box.ActualWidth - last.TranslatePoint(new Point(last.RenderSize.Width, 0), box).X; return Math.Abs(left - right) > Slack ? who + ": folga de " + left.ToString("0") + " de um lado e de " + right.ToString("0") + " do outro" : null; }
        /// A plate in the middle of its place, with a row of things inside.
        static string Middle(Border b)
        {
            if (b == null || b.HorizontalAlignment != HorizontalAlignment.Center || b.Background == null || b.Padding.Left != b.Padding.Right || b.ActualWidth < 40) return null; StackPanel s = b.Child as StackPanel; if (s == null || s.Orientation != Orientation.Horizontal || s.HorizontalAlignment == HorizontalAlignment.Left || s.HorizontalAlignment == HorizontalAlignment.Right || s.Margin.Left != s.Margin.Right) return null; UIElement first = null, last = null; foreach (UIElement e in s.Children) if (e.Visibility == Visibility.Visible) { if (first == null) first = e; last = e; } return first == null ? null : Sides(first, last, b, "barra de “" + Name(first) + "”");
        }

        // ---- holes between rows
        /// Where what is seen of this element is: a plate counts whole, and what has no plate counts by what is in it.
        static Rect Shape(DependencyObject o, FrameworkElement to)
        {
            FrameworkElement f = o as FrameworkElement; if (f != null && (f.Visibility != Visibility.Visible || f.Opacity < .01)) return Rect.Empty; Border b = o as Border; bool plate = b != null && (b.Background != null && b.Background != Brushes.Transparent || b.BorderBrush != null && b.BorderThickness.Top > 0) && b.ActualHeight > 0; SolidColorBrush flat = b == null ? null : b.Background as SolidColorBrush; if (plate && flat != null && flat.Color.A == 0 && (b.BorderBrush == null || b.BorderThickness.Top == 0)) plate = false; int n = VisualTreeHelper.GetChildrenCount(o); if (f != null && f.ActualHeight > 0 && (plate || o is TextBlock || n == 0 && !(o is Panel) && !(o is Border))) return f.TransformToAncestor(to).TransformBounds(new Rect(0, 0, f.ActualWidth, f.ActualHeight)); Rect all = Rect.Empty; for (int i = 0; i < n; i++) { Rect r = Shape(VisualTreeHelper.GetChild(o, i), to); if (!r.IsEmpty) all.Union(r); } return all;
        }
        /// Rows of a grid or of things that wrap: the room between one row and the next is about the same everywhere.
        static string Holes(Panel p)
        {
            if (!(p is UniformGrid) && !(p is WrapPanel) || p.Children.Count < 2) return null; List<double> tops = new List<double>(), ends = new List<double>(), at = new List<double>(); string name = null; foreach (UIElement e in p.Children)
            {
                if (e.Visibility != Visibility.Visible || e.RenderSize.Height < 1) continue; FrameworkElement f = e as FrameworkElement; double y = f == null ? e.TranslatePoint(new Point(), p).Y : LayoutInformation.GetLayoutSlot(f).Top; Rect r = Shape(e, p); if (r.IsEmpty) continue; if (name == null) name = Name(e); int row = at.FindIndex(delegate(double v) { return Math.Abs(v - y) < 3; }); if (row < 0) { at.Add(y); tops.Add(r.Top); ends.Add(r.Bottom); } else { tops[row] = Math.Min(tops[row], r.Top); ends[row] = Math.Max(ends[row], r.Bottom); }
            }
            double most = 0, least = double.MaxValue; for (int i = 1; i < at.Count; i++) { double gap = tops[i] - ends[i - 1]; most = Math.Max(most, gap); least = Math.Min(least, gap); } return at.Count > 1 && (most > 56 || at.Count > 2 && most - least > 24) ? "fileiras de “" + name + "”: vão de " + most.ToString("0") + (at.Count > 2 ? ", e em outra de " + least.ToString("0") : "") : null;
        }
        static void Look(DependencyObject o, FrameworkElement root, double wide, List<string> to, List<Ink> at)
        {
            UIElement u = o as UIElement; if (u != null && (u.Visibility != Visibility.Visible || u.Opacity < .01)) return; if (o is Popup) return; TextBlock t = o as TextBlock; if (t != null)
            {
                Words(t, root, at);
                string why = Of(t); if (why == null && t.ActualWidth > 0 && !Icon(Said(t)) && Said(t).Trim() != "") { double right = t.TranslatePoint(new Point(Math.Min(t.ActualWidth, Wide(t, Said(t))), 0), root).X; if (right > wide + Slack && !Slides(t)) why = "sai da janela por " + (right - wide).ToString("0"); }
                if (why != null) { string line = "“" + Said(t).Replace('\n', ' ') + "”: " + why; if (!to.Contains(line)) to.Add(line); } return;
            }
            if (u != null) Drawn(u, root, at); foreach (string bad in new string[] { Hollow(o as Border), Middle(o as Border), o is Rail ? Marked((Rail)o) : null, o is Panel ? Holes((Panel)o) : null }) if (bad != null && !to.Contains(bad)) to.Add(bad); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Look(VisualTreeHelper.GetChild(o, i), root, wide, to, at);
        }
        /// Of what is found after something changed, only what a change can break: words that got cut have the full text in another place.
        internal static bool Moved(string line) { return line.Contains("por cima de “") || line.Contains("encostado em “") || line.StartsWith("destaque ") || line.Contains("folga de ") || line.StartsWith("fileiras "); }
        /// "3" and "31 jogos" with three digits, and a name with its longest surname. What has a unit is a measure, and does not grow like that.
        internal static string Swollen(string s, List<string> names)
        {
            foreach (string n in names) if (s == n || s.StartsWith(n + ",")) return n + ": a Volta das Onze Luas" + s.Substring(n.Length); return Regex.Replace(s, @"^\d{1,2}(?=$| (?!(?:min|h|s|ms|W|GB|MB|MHz|GHz|FPS|DPI|Hz|m|x|de|of|dias|days)\b)\p{L}{2,})", "888");
        }
        static bool Slides(DependencyObject o) { while (o != null) { ScrollViewer v = o as ScrollViewer; if (v != null && v.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled) return true; o = VisualTreeHelper.GetParent(o); } return false; }
        /// A card with words that is much taller than what is in it.
        static string Hollow(Border b)
        {
            if (b == null || b.CornerRadius.TopLeft != 20 || b.ActualHeight < 260 || b.Child == null) return null; double top = b.ActualHeight, end = 0; string first = null; Reach_(b.Child, b, ref top, ref end, ref first); if (first == null || end <= top || end - top > .62 * b.ActualHeight || b.ActualHeight - (end - top) < 150) return null; return "cartão de “" + first + "”: alto e vazio, " + b.ActualHeight.ToString("0") + " para " + (end - top).ToString("0") + " de conteúdo";
        }
        static void Reach_(DependencyObject o, Border b, ref double top, ref double end, ref string first)
        {
            FrameworkElement f = o as FrameworkElement; if (f != null && f.Visibility != Visibility.Visible) return; int n = VisualTreeHelper.GetChildrenCount(o); TextBlock t = o as TextBlock; Border plain = o as Border; if (f != null && f.ActualHeight > 0 && (n == 0 || t != null || plain != null && plain.Background != null && plain.Child == null || o is ButtonBase)) { double y = f.TranslatePoint(new Point(), b).Y; top = Math.Min(top, y); end = Math.Max(end, y + f.ActualHeight); if (t != null && first == null && !Icon(Said(t))) first = Said(t); } if (t != null) return; for (int i = 0; i < n; i++) Reach_(VisualTreeHelper.GetChild(o, i), b, ref top, ref end, ref first);
        }
    }

    sealed partial class Ui
    {
        /// The page as it gets when something in it changes while it is open: counts with more digits and longer names. Gives back what puts it as it was; null when nothing here can change.
        Action Swell_(FrameworkElement page_)
        {
            List<string> names = new List<string>(); foreach (GameInfo g in book.Games.Values) if (!string.IsNullOrEmpty(g.Name)) names.Add(g.Name); foreach (string n in new string[] { last.Name, diary.Setup.Name, diary.Setup.Nick }) if (!string.IsNullOrEmpty(n)) names.Add(n); List<KeyValuePair<TextBlock, string>> had = new List<KeyValuePair<TextBlock, string>>(); Swell_(page_, names, had); if (had.Count == 0) return null; return delegate { foreach (KeyValuePair<TextBlock, string> p in had) p.Key.Text = p.Value; };
        }
        static void Swell_(DependencyObject o, List<string> names, List<KeyValuePair<TextBlock, string>> had)
        {
            UIElement u = o as UIElement; if (u != null && u.Visibility != Visibility.Visible) return; TextBlock t = o as TextBlock; if (t != null)
            {
                if (t.TemplatedParent != null || System.Windows.Data.BindingOperations.IsDataBound(t, TextBlock.TextProperty) || t.Inlines.Count != 1 || !(t.Inlines.FirstInline is System.Windows.Documents.Run)) return; string s = t.Text, now = Cuts.Swollen(s, names); if (now == s) return; had.Add(new KeyValuePair<TextBlock, string>(t, s)); t.Text = now; return;
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Swell_(VisualTreeHelper.GetChild(o, i), names, had);
        }
        /// The menu while a word gets and loses its dot: the drop stays under the chosen word, and the two ends keep the same room.
        List<string> Dots_(Action<int> wait)
        {
            List<string> l = new List<string>(); string was = page; Button games = ways_.Find(delegate(Button b) { return (string)b.Tag == "games"; }); if (games == null) return l; UIElement dot = ((StackPanel)games.Content).Children[1]; Visibility had = dot.Visibility; foreach (string id in new string[] { "games", "memory", "day" })
            {
                Page(id); for (int i = 0; i < 3; i++) { if (i > 0) dot.Visibility = dot.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; wait(60); foreach (string s in new string[] { Dropped_(), Cuts.Sides(ways_[0], ways_[ways_.Count - 1], Capsule, "menu") }) if (s != null && !l.Contains(id + ": " + s)) l.Add(id + ": " + s); }
            }
            dot.Visibility = had; Page(was); wait(60); return l;
        }
        /// null when the white drop is exactly under the chosen word.
        string Dropped_() { Button on = ways_.Find(delegate(Button b) { return (string)b.Tag == Lit_; }); if (on == null) return null; double x = on.TranslatePoint(new Point(), Get<StackPanel>("Nav")).X, drop = ((TranslateTransform)Window.FindName("SlideAt")).X, wide = Get<Border>("Slide").ActualWidth; return Math.Abs(x - drop) > 1 || Math.Abs(wide - on.ActualWidth) > 1 ? "destaque fora da palavra: está em " + drop.ToString("0") + " com " + wide.ToString("0") + ", e ela em " + x.ToString("0") + " com " + on.ActualWidth.ToString("0") : null; }
        /// Goes through every page, every part of Settings and every part of the menu in the widths asked for, without a window, and writes what does not fit.
        bool menuOnly_; /// Only the menu, when that is what changed.
        int Cuts_(string file, double[] widths)
        {
            preview.Stop(); Glide.Still = true; FrameworkElement root = Get<Grid>("Root"); Window.Content = null; Border back = new Border(); back.Child = root; back.Resources = Window.Resources; NameScope.SetNameScope(back, NameScope.GetNameScope(Window)); System.Windows.Documents.TextElement.SetFontFamily(back, Window.FontFamily); System.Windows.Documents.TextElement.SetFontSize(back, 14); List<string> said = new List<string>(); int seen = 0, bad = 0;
            foreach (double w in widths)
            {
                Action settle = delegate { back.Measure(new Size(w, tall)); back.Arrange(new Rect(0, 0, w, tall)); back.UpdateLayout(); };
                Action<int> wait = delegate(int ms) { System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { back.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); System.Threading.Thread.Sleep(10); } settle(); };
                Action<string, FrameworkElement> take = delegate(string name, FrameworkElement at) { settle(); wait(180); settle(); seen++; List<string> calm = Cuts.All(at, at.ActualWidth); foreach (string line in calm) { bad++; said.Add(w.ToString("0") + " | " + name + " | " + line); } Action back_ = Swell_(at); if (back_ == null) return; settle(); wait(40); seen++; foreach (string line in Cuts.All(at, at.ActualWidth)) if (!calm.Contains(line) && Cuts.Moved(line)) { bad++; said.Add(w.ToString("0") + " | " + name + ":mudou | " + line); } back_(); settle(); };
                settle(); Zoom_(w); settle(); List<string> pages = new List<string>(Names); if (menuOnly_) pages.Clear(); pages.Remove("settings"); foreach (string p in pages) try { Page(p); take(p, Named(p)); } catch (Exception e) { bad++; said.Add(w.ToString("0") + " | " + p + " | não abriu: " + e.GetType().Name + " " + e.Message); }
                if (!menuOnly_) foreach (string p in new string[] { "general", "agent", "assist", "links", "areas" }) { Part(p); Page("settings"); take("settings:" + p, Named("settings")); if (p != "areas") { Unfold_("*"); take("settings:" + p + ":aberto", Named("settings")); } }
                foreach (string line in Dots_(wait)) { bad++; said.Add(w.ToString("0") + " | menu:mudou | " + line); } seen++;
                foreach (string id in new string[] { "mine", "agent", "games", "pc", "day", "settings" }) { Open_(id); take("menu:" + id, Capsule); } Close_(); settle();
            }
            said.Insert(0, seen + " telas medidas em " + (Lang.En ? "inglês" : "português") + ", " + bad + " com texto que não cabe"); File.WriteAllLines(file, said.ToArray()); return 0;
        }
    }
}
