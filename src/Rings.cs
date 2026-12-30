using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace BoxBox
{
    /// Somebody held by the two bands of the tyre, the way the brand holds its eyes. The colour of the bands says how the person is: yellow while playing.
    public sealed class Hug : Grid
    {
        const double Half = 44; string ink = "SoftText"; public string Ink { get { return ink; } set { ink = value; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext d)
        {
            base.OnRender(d); double size = Math.Min(ActualWidth, ActualHeight), thick = Math.Max(2.5, size * .05), r = size / 2 - thick / 2; if (r < 8) return; Point c = new Point(ActualWidth / 2, ActualHeight / 2); Pen p = new Pen(TryFindResource(ink) as Brush, thick); p.StartLineCap = p.EndLineCap = PenLineCap.Round;
            foreach (double middle in new double[] { 0, 180 }) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext s = g.Open()) { s.BeginFigure(On(c, r, middle - Half), false, false); s.ArcTo(On(c, r, middle + Half), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false); } d.DrawGeometry(null, p, g); }
        }
        static Point On(Point c, double r, double degrees) { double a = degrees * Math.PI / 180; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
    }

    /// The way from this computer to the internet, and every device of the house under it. It is the map and the list at once: each thing is where it stands, and opens there.
    sealed partial class Ui
    {
        /// A drawing on a plate, to stand for a device.
        Border Plate_(string glyph, double size, string ink)
        {
            Border b = new Border(); b.Width = b.Height = size; b.CornerRadius = new CornerRadius(size * .3); b.SetResourceReference(Border.BackgroundProperty, "Chosen"); TextBlock g = Symbol(glyph, ink); g.Width = double.NaN; g.FontSize = Math.Round(size * .45); g.Margin = new Thickness(0); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; b.Child = g; return b;
        }
        /// What could not say its name is told apart by its address, and not by the same words many times.
        internal static string Called_(Thing t) { return t.Nick == null && t.Name == null && t.Model == null && t.Brand == null && !string.IsNullOrEmpty(t.Ip) ? t.Ip : t.Title; }
        static string Sort_(Thing t) { string kind = Lan.Kind(t.Kind), who = Called_(t); return who == t.Ip ? kind : kind + (string.IsNullOrEmpty(t.Brand) || who.Contains(t.Brand) || kind.Contains(t.Brand) ? "" : ", " + t.Brand); }
        void Unfold_(Thing t) { openThing = openThing == t.Id ? null : t.Id; thingNote = null; if (openThing != null) Meet_(t); NetFill(); }
        Button Station_(string glyph, string title, string about, Thing t)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(8, 8, 14, 8); DockPanel d = new DockPanel(); Border p = Plate_(glyph, 52, "Text"); p.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(p); StackPanel s = new StackPanel(); s.MaxWidth = 200; s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Label_(title, 16); n.ToolTip = title; s.Children.Add(n); if (!string.IsNullOrEmpty(about)) s.Children.Add(Brief_(about)); d.Children.Add(s); b.Content = d; AutomationProperties.SetName(b, title + (string.IsNullOrEmpty(about) ? "" : ", " + about));
            if (t == null) b.IsHitTestVisible = b.Focusable = false; else { b.ToolTip = Lang.T("Ver o que se sabe dele"); if (openThing == t.Id) b.SetResourceReference(Control.BackgroundProperty, "Picked"); b.Click += delegate { Unfold_(t); }; } return b;
        }
        static Meter Lane__(double level) { Meter m = new Meter(); m.Height = 12; m.MinWidth = 40; m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(16, 0, 10, 0); m.Set(level, "Accent"); return m; }
        /// Somebody that was not here before: who it is, asked where it is seen.
        Border Guest_(Thing t, bool first)
        {
            DockPanel d = new DockPanel(); Border p = Plate_(Lan.Glyph(t.Kind), 60, "Accent"); p.VerticalAlignment = VerticalAlignment.Top; p.Margin = new Thickness(0, 2, 18, 0); d.Children.Add(p); StackPanel s = new StackPanel(); TextBlock tag = Label_(Lang.T("Novo na rede"), 13); tag.SetResourceReference(TextBlock.ForegroundProperty, "Accent"); if (!dark) tag.SetResourceReference(TextBlock.ForegroundProperty, "Text"); s.Children.Add(tag); TextBlock n = Large_(Called_(t), 24); n.TextWrapping = TextWrapping.Wrap; s.Children.Add(n); TextBlock why = Small((Called_(t) == t.Ip ? "" : t.Ip + ". ") + (t.Proof == null ? "" : t.Proof + " ") + Lang.T("Se é de alguém da casa, dê um nome. Se ninguém conhece, troque a senha do Wi-Fi.")); why.LineHeight = 19; why.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(why);
            FrameworkElement line = Nickname_(t, first, Act(Lang.T("Já conheço"), delegate { if (example) return; Saved_(Lan.Edit(delegate(Lan w) { Thing x = w.Find(t.Id); if (x != null) x.New = false; })); netFresh.Remove(t.Id); NetFill(); })); line.Margin = new Thickness(0, 14, 0, 0); s.Children.Add(line); d.Children.Add(s); return Slab_(d);
        }
        FrameworkElement Nickname_(Thing t, bool strong, Button more)
        {
            TextBox nick = new TextBox(); nick.Width = 230; nick.MaxLength = 40; nick.Text = t.Nick ?? ""; AutomationProperties.SetName(nick, Lang.T("Apelido")); Action keep = delegate { string v = nick.Text.Trim(); if (example) return; Saved_(Lan.Edit(delegate(Lan w) { Thing x = w.Find(t.Id); if (x != null) { x.Nick = v == "" ? null : v; x.New = false; } })); netFresh.Remove(t.Id); Focus_(); NetFill(); }; nick.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; keep(); } }; FrameworkElement box = Hinted(nick, Lang.T("De quem é? Celular da Ana")); Button ok = strong ? Strong_(Lang.T("Guardar"), keep) : Act(Lang.T("Guardar"), keep); return more == null ? Side(box, ok) : Side(box, ok, more);
        }
        /// Which cards go to the right (1) and which to the left (0) so that both sides end as near to each other as they can. When the right one is empty, the first card is there, seen at once.
        internal static int[] Even_(double left, double right, double[] high)
        {
            int n = high.Length, best = 0; double least = double.MaxValue; if (n > 12) n = 12; for (int m = 0; m < 1 << n; m++) { if (n > 0 && right == 0 && (m & 1) == 0) continue; double a = left, b = right; for (int i = 0; i < n; i++) if ((m >> i & 1) == 1) b += high[i]; else a += high[i]; double off = Math.Abs(a - b); if (off < least - 1) { least = off; best = m; } } int[] at = new int[high.Length]; for (int i = 0; i < at.Length; i++) at[i] = i < n ? best >> i & 1 : i % 2; return at;
        }
        static double Tall_(StackPanel s, double wide) { double h = 0; foreach (UIElement e in s.Children) { e.Measure(new Size(wide, double.PositiveInfinity)); h += e.DesiredSize.Height; } return h; }
        /// The cards that are not the list, spread under the two columns. What is open in the list does not count, so that nothing jumps when a device opens.
        int[] netSides = new int[0];
        void Share_(StackPanel left, StackPanel right, List<FrameworkElement> cards, double wide, ref int[] sides, bool keep)
        {
            if (wide < 1) wide = Window.Width - 64; if (!keep || sides.Length != cards.Count) { double a = Tall_(left, (wide - 14) * 1.35 / 2.35), b = Tall_(right, (wide - 14) / 2.35); double[] high = new double[cards.Count]; for (int i = 0; i < high.Length; i++) { right.Children.Add(cards[i]); cards[i].Measure(new Size((wide - 14) / 2.35, double.PositiveInfinity)); high[i] = cards[i].DesiredSize.Height + 14; right.Children.Remove(cards[i]); } /* each one is measured inside the page: out of it, nothing has a size */ sides = Even_(a, b, high); }
            for (int i = 0; i < cards.Count; i++) { StackPanel to = sides[i] == 1 ? right : left; cards[i].Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, 0, 0); to.Children.Add(cards[i]); }
        }
    }
}
