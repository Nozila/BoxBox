using System;
using System.Collections.Generic;
using System.IO;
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
            if (need > have + Slack) { if (t.ToolTip != null) return null; return (wraps ? "palavra partida (" + worst + ")" : "cortado") + ", tem " + have.ToString("0") + " e precisa de " + need.ToString("0"); }
            Geometry g = LayoutInformation.GetLayoutClip(t); if (g != null && (g.Bounds.Width < t.ActualWidth - Slack || g.Bounds.Height < t.ActualHeight - Slack)) return "coberto pela borda, mostra " + g.Bounds.Width.ToString("0") + " x " + g.Bounds.Height.ToString("0") + " de " + t.ActualWidth.ToString("0") + " x " + t.ActualHeight.ToString("0");
            if (wraps && s.Length <= 40 && s.IndexOf('\n') < 0 && Pressed(t) && !Note(t) && t.ActualHeight > 1.7 * Math.Max(double.IsNaN(t.LineHeight) ? 0 : t.LineHeight, t.FontSize * 1.33)) return "botão em " + Math.Round(t.ActualHeight / (t.FontSize * 1.33)) + " linhas"; return null;
        }
        /// Every fault under this element. wide: where the page ends.
        internal static List<string> All(FrameworkElement root, double wide) { List<string> l = new List<string>(); Look(root, root, wide, l); return l; }
        static void Look(DependencyObject o, FrameworkElement root, double wide, List<string> to)
        {
            UIElement u = o as UIElement; if (u != null && (u.Visibility != Visibility.Visible || u.Opacity < .01)) return; if (o is Popup) return; TextBlock t = o as TextBlock; if (t != null)
            {
                string why = Of(t); if (why == null && t.ActualWidth > 0 && !Icon(Said(t)) && Said(t).Trim() != "") { double right = t.TranslatePoint(new Point(Math.Min(t.ActualWidth, Wide(t, Said(t))), 0), root).X; if (right > wide + Slack && !Slides(t)) why = "sai da janela por " + (right - wide).ToString("0"); }
                if (why != null) { string line = "“" + Said(t).Replace('\n', ' ') + "”: " + why; if (!to.Contains(line)) to.Add(line); } return;
            }
            string empty = Hollow(o as Border); if (empty != null && !to.Contains(empty)) to.Add(empty); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Look(VisualTreeHelper.GetChild(o, i), root, wide, to);
        }
        static bool Slides(DependencyObject o) { while (o != null) { ScrollViewer v = o as ScrollViewer; if (v != null && v.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled) return true; o = VisualTreeHelper.GetParent(o); } return false; }
        /// A card with words that is much taller than what is in it.
        static string Hollow(Border b)
        {
            if (b == null || b.CornerRadius.TopLeft != 20 || b.ActualHeight < 260 || b.Child == null) return null; double top = b.ActualHeight, end = 0; string first = null; Reach_(b.Child, b, ref top, ref end, ref first); if (first == null || end <= top || end - top > .5 * b.ActualHeight) return null; return "cartão de “" + first + "”: alto e vazio, " + b.ActualHeight.ToString("0") + " para " + (end - top).ToString("0") + " de conteúdo";
        }
        static void Reach_(DependencyObject o, Border b, ref double top, ref double end, ref string first)
        {
            FrameworkElement f = o as FrameworkElement; if (f != null && f.Visibility != Visibility.Visible) return; int n = VisualTreeHelper.GetChildrenCount(o); TextBlock t = o as TextBlock; Border plain = o as Border; if (f != null && f.ActualHeight > 0 && (n == 0 || t != null || plain != null && plain.Background != null && plain.Child == null || o is ButtonBase)) { double y = f.TranslatePoint(new Point(), b).Y; top = Math.Min(top, y); end = Math.Max(end, y + f.ActualHeight); if (t != null && first == null && !Icon(Said(t))) first = Said(t); } if (t != null) return; for (int i = 0; i < n; i++) Reach_(VisualTreeHelper.GetChild(o, i), b, ref top, ref end, ref first);
        }
    }

    sealed partial class Ui
    {
        /// Goes through every page, every part of Settings and every part of the menu in the widths asked for, without a window, and writes what does not fit.
        bool menuOnly_; /// Only the menu, when that is what changed.
        int Cuts_(string file, double[] widths)
        {
            preview.Stop(); Glide.Still = true; FrameworkElement root = Get<Grid>("Root"); Window.Content = null; Border back = new Border(); back.Child = root; back.Resources = Window.Resources; NameScope.SetNameScope(back, NameScope.GetNameScope(Window)); System.Windows.Documents.TextElement.SetFontFamily(back, Window.FontFamily); System.Windows.Documents.TextElement.SetFontSize(back, 14); List<string> said = new List<string>(); int seen = 0, bad = 0;
            foreach (double w in widths)
            {
                Action settle = delegate { back.Measure(new Size(w, tall)); back.Arrange(new Rect(0, 0, w, tall)); back.UpdateLayout(); };
                Action<int> wait = delegate(int ms) { System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { back.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); System.Threading.Thread.Sleep(10); } settle(); };
                Action<string, FrameworkElement> take = delegate(string name, FrameworkElement at) { settle(); wait(180); settle(); seen++; foreach (string line in Cuts.All(at, at.ActualWidth)) { bad++; said.Add(w.ToString("0") + " | " + name + " | " + line); } };
                settle(); Zoom_(w); settle(); List<string> pages = new List<string>(Names); if (menuOnly_) pages.Clear(); pages.Remove("settings"); foreach (string p in pages) try { Page(p); take(p, Named(p)); } catch (Exception e) { bad++; said.Add(w.ToString("0") + " | " + p + " | não abriu: " + e.GetType().Name + " " + e.Message); }
                if (!menuOnly_) foreach (string p in new string[] { "general", "agent", "assist", "links", "areas" }) { Part(p); Page("settings"); take("settings:" + p, Named("settings")); if (p != "areas") { Unfold_("*"); take("settings:" + p + ":aberto", Named("settings")); } }
                foreach (string id in new string[] { "mine", "agent", "games", "pc", "day", "settings" }) { Open_(id); take("menu:" + id, Capsule); } Close_(); settle();
            }
            said.Insert(0, seen + " telas medidas em " + (Lang.En ? "inglês" : "português") + ", " + bad + " com texto que não cabe"); File.WriteAllLines(file, said.ToArray()); return 0;
        }
    }
}
