using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Press = System.Windows.Input.Key;

namespace BoxBox
{
    /// The page of the overlay: the panels themselves are the choice, side by side and at work, and under them the whole screen with everything that is adjusted open.
    sealed partial class Ui
    {
        Brush HudScene_(int wide)
        {
            string art = Art.Hero("2807960"); foreach (GameInfo x in book.Games.Values) if (art == null && x != null) art = Art.Hero(x.App); if (art != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.UriSource = new Uri(art); i.DecodePixelWidth = wide; i.CacheOption = BitmapCacheOption.OnLoad; i.EndInit(); ImageBrush b = new ImageBrush(i); b.Stretch = Stretch.UniformToFill; return b; } catch (Exception) { } painted = true; return Track();
        }
        /// Off, the frames, the one that opens by itself, everything, and the one put together by hand.
        static readonly string[] LevelSigns = { "\uE7E8", "\uEC4A", "\uE945", "\uE9D9", "\uE70F" };
        void Level_(int n) { if (n > 0) lit = n; config.Overlay = n; Changed(true); }
        /// Under the picture: where the numbers come from and how the panel is moved.
        FrameworkElement HudFoot_()
        {
            DockPanel d = new DockPanel(); TextBlock how = Brief_(Lang.T("Arraste o painel, ou use as setas")); DockPanel.SetDock(how, Dock.Right); how.Margin = new Thickness(18, 0, 0, 0); d.Children.Add(how); d.Children.Add(stageNote); d.Margin = new Thickness(6, 9, 6, 0); return d;
        }
        Button HudReset_() { Button b = Act(Lang.T("Voltar ao original"), delegate { config.Hud = new Hud(); config.Hud.Repair(); Changed(true); }); b.VerticalAlignment = VerticalAlignment.Center; return b; }
        TextBlock HudHow_() { TextBlock t = Small(Lang.T("É uma janela por cima do jogo. O Box Box não entra nele. Não aparece em jogos antigos com tela cheia exclusiva.")); t.VerticalAlignment = VerticalAlignment.Center; t.LineHeight = 18; return t; }
        /// The pieces of the own panel in two parts: what is in it, and how it looks.
        FrameworkElement HudOwn_(UIElement made)
        {
            StackPanel inside = (StackPanel)made, look = new StackPanel(); FrameworkElement two = (FrameworkElement)inside.Children[0]; List<UIElement> rest = new List<UIElement>(); for (int i = 2; i < inside.Children.Count; i++) rest.Add(inside.Children[i]); inside.Children.Clear(); foreach (UIElement e in rest) look.Children.Add(e); Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.75, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); two.Margin = new Thickness(0, 4, 0, 8); Grid.SetColumn(look, 2); g.Children.Add(two); g.Children.Add(look);
            g.SizeChanged += delegate(object o, SizeChangedEventArgs e) { bool one = e.NewSize.Width < 900; Grid.SetColumnSpan(two, one ? 3 : 1); Grid.SetRow(look, one ? 1 : 0); Grid.SetColumn(look, one ? 0 : 2); Grid.SetColumnSpan(look, one ? 3 : 1); }; return g;
        }

        /// One of the panels to choose from: its picture, what opens and closes in it, and the settings it would have.
        sealed class Wall_ { public Border On; public Image See; public Config Set; public readonly Unfold Fold = new Unfold(); public double Wide, High, Tall; }
        readonly List<Wall_> walls = new List<Wall_>(); string walled; const double WallHigh = 196, WallRim = 10;
        void HudWall_(StackPanel to)
        {
            near = new Border(); near.CornerRadius = new CornerRadius(14); near.ClipToBounds = true; near.Background = HudScene_(1600); Grid over = new Grid(); Canvas c = new Canvas(); real = new Image(); real.Stretch = Stretch.Uniform; real.Focusable = true; real.Cursor = Cursors.SizeAll; real.FocusVisualStyle = (Style)Window.Resources["Focus"]; AutomationProperties.SetName(real, Lang.T("Lugar do painel na tela. Setas movem.")); RenderOptions.SetBitmapScalingMode(real, BitmapScalingMode.HighQuality); c.Children.Add(real); over.Children.Add(c); over.Children.Add(Off_()); near.Child = over; stageNote = Small(""); stageNote.TextWrapping = TextWrapping.NoWrap; stageNote.TextTrimming = TextTrimming.CharacterEllipsis; WireReel(near);
            Drag_(real, c, delegate { return new Size(near.ActualWidth, NearHigh); }); real.KeyDown += delegate(object o, KeyEventArgs e) { int x = e.Key == Press.Left ? -5 : e.Key == Press.Right ? 5 : 0, y = e.Key == Press.Up ? -5 : e.Key == Press.Down ? 5 : 0; if (x == 0 && y == 0) return; e.Handled = true; H.X = Math.Max(0, Math.Min(100, H.X + x)); H.Y = Math.Max(0, Math.Min(100, H.Y + y)); Changed(true); };
            System.Windows.Controls.Primitives.UniformGrid g = Fitted_(170, 5); g.Margin = new Thickness(0, 0, -12, 0); Brush scene = HudScene_(700); for (int i = 0; i < Hud.Levels.Length; i++)
            {
                int n = i; StackPanel s = new StackPanel(); Wall_ w = new Wall_(); Border b = w.On = new Border(); b.Height = WallHigh; b.CornerRadius = new CornerRadius(12); b.Background = scene; Image p = w.See = new Image(); p.Stretch = Stretch.Uniform; p.HorizontalAlignment = HorizontalAlignment.Center; p.VerticalAlignment = VerticalAlignment.Top; RenderOptions.SetBitmapScalingMode(p, BitmapScalingMode.HighQuality); b.Child = p; b.SizeChanged += delegate { Snug_(w); }; if (i > 0) walls.Add(w); s.Children.Add(b);
                DockPanel d = new DockPanel(); d.Margin = new Thickness(4, 10, 4, 0); TextBlock on = Symbol("\uE73E", "Text"); on.FontSize = 14; on.Width = double.NaN; on.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(on, Dock.Right); d.Children.Add(on); TextBlock sign = Symbol(LevelSigns[i], "Text"); sign.FontSize = 16; sign.Width = 26; sign.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(sign); d.Children.Add(Label_(Hud.Levels[i], 15)); s.Children.Add(d); TextBlock note = Small(Hud.Notes[i]); note.Margin = new Thickness(4, 1, 4, 0); s.Children.Add(note); Button x_ = new Button(); x_.Style = (Style)Window.Resources["Leaf"]; x_.Padding = new Thickness(8, 8, 8, 8); x_.Margin = new Thickness(0, 0, 12, 12); x_.Content = s; x_.Click += delegate { Level_(n); }; g.Children.Add(x_);
                rows.Add(delegate { bool has = config.Overlay == n; on.Visibility = If(has); x_.SetResourceReference(Control.BorderBrushProperty, has ? "Accent" : "Edge"); AutomationProperties.SetName(x_, Hud.Levels[n] + ". " + Hud.Notes[n] + (has ? ". " + Lang.T("Em uso") : "")); });
            }
            to.Children.Add(g); StackPanel seen = new StackPanel(); seen.Children.Add(near); seen.Children.Add(HudFoot_()); Border left = Slab_(seen); left.Padding = new Thickness(12, 12, 12, 13); Dictionary<string, Border> cards = new Dictionary<string, Border>();
            HudRows_(delegate(string id, string name, UIElement[] l) { StackPanel s = new StackPanel(); s.Children.Add(Top_(id == "own" ? Lang.T("O que entra no seu painel") : name, null)); if (id == "own") s.Children.Add(HudOwn_(l[0])); else if (id == "tips") { System.Windows.Controls.Primitives.UniformGrid wide = Fitted_(330, 3); wide.Margin = new Thickness(0, 5, -34, 5); foreach (UIElement e in l) { ((FrameworkElement)e).Margin = new Thickness(0, 7, 34, 7); wide.Children.Add(e); } s.Children.Add(wide); } else { StackPanel q = new StackPanel(); q.Margin = new Thickness(0, 4, 0, 0); foreach (UIElement e in l) { FrameworkElement f = (FrameworkElement)e; f.Margin = new Thickness(0, 8, 0, 8); } Rows_(q, l); s.Children.Add(q); } Border b = Slab_(s); b.Padding = new Thickness(22, 17, 22, 11); cards[id] = b; });
            StackPanel about = new StackPanel(); about.Children.Add(HudHow_()); Button reset = HudReset_(); reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(0, 12, 0, 0); about.Children.Add(reset); StackPanel beside = new StackPanel(); Put_(beside, cards["place"]); Put_(beside, Slab_(about)); Grid two = Pair__(1.25, left, beside, 860); two.Margin = new Thickness(0, 2, 0, 0); to.Children.Add(two); cards["own"].Margin = new Thickness(0, 14, 0, 0); to.Children.Add(cards["own"]); rows.Add(delegate { cards["own"].Visibility = If(config.Overlay == Hud.Own); });
            Grid low = Pair__(1.25, cards["ink"], cards["keys"]); low.Margin = new Thickness(0, 14, 0, 0); to.Children.Add(low); cards["tips"].Margin = new Thickness(0, 14, 0, 0); to.Children.Add(cards["tips"]);
            /* the shape of a screen, and up to a taller one when the settings beside it need more room than that */ Action shape = delegate { double w = near.ActualWidth, least = w * 9 / 16; if (w < 60) return; double spare = Grid.GetRow(beside) > 0 ? 0 : beside.DesiredSize.Height - 27 - seen.Children[1].DesiredSize.Height, high = Math.Round(Math.Max(least, Math.Min(w * .78, spare))); if (Math.Abs(high - NearHigh) < 1) return; near.Height = NearHigh = high; Fit_(realWide, realHigh); if (!dragging) Position(); }; near.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (!e.WidthChanged) return; Fit_(realWide, realHigh); shape(); if (!dragging) Position(); }; beside.SizeChanged += delegate { shape(); }; near.Height = NearHigh = 380; near.VerticalAlignment = VerticalAlignment.Top;
        }
        /// Two columns that become one when there is no room for both.
        static Grid Pair__(double part, FrameworkElement a, FrameworkElement b, double least = 1040)
        {
            Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(part, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Grid.SetColumn(b, 2); g.Children.Add(a); g.Children.Add(b); g.SizeChanged += delegate(object o, SizeChangedEventArgs e) { bool one = e.NewSize.Width < least; Grid.SetColumnSpan(a, one ? 3 : 1); Grid.SetRow(b, one ? 1 : 0); Grid.SetColumn(b, one ? 0 : 2); Grid.SetColumnSpan(b, one ? 3 : 1); b.Margin = new Thickness(0, one ? 14 : 0, 0, 0); }; return g;
        }
        /// Each choice drawn by the same hand that draws it in the game, at the same second of the same match. With a game open they stay as they are, and are only drawn again when a setting changes.
        void Walls_(Stats s, bool live, bool still)
        {
            string key = version + "|" + dark; bool other = key != walled; if (live && !other) return; walled = key; for (int i = 0; i < walls.Count; i++) { Wall_ w = walls[i]; if (other) { w.Set = config.Clone(); w.Set.Overlay = i + 1; w.Set.Hud.Scale = 100; w.Tall = 0; } w.Fold.Take(w.Set, s, still || live); Hang_(w); }
        }
        void Hang_(Wall_ w)
        {
            double k = Math.Max(1.25, Sharp_); using (System.Drawing.Bitmap b = Overlay.Draw(w.Set, w.Fold.Shown, (float)k, w.Fold.Open)) { w.See.Source = Picture(b); w.Wide = b.Width / k; w.High = b.Height / k; } bool tells = w.Set.Overlay == 1 ? false : w.Set.Overlay == Hud.Own ? w.Set.Hud.Pieces.Contains("tip") : w.Set.Hud.Tips; w.Tall = Math.Max(w.Tall, w.High + (tells && w.Fold.Open == 0 ? w.Set.Overlay == Hud.Own ? 49 : w.Set.Overlay == 3 ? 57 : 54 : 0)); Snug_(w);
        }
        /// The room of the warning is always kept: when one opens, the panel grows down and its numbers stay where they were.
        void Snug_(Wall_ w) { if (w.Wide < 1) return; double wide = w.On.ActualWidth > 60 ? w.On.ActualWidth - 2 * WallRim : 150, high = WallHigh - 2 * WallRim, k = Math.Min(1, Math.Min(wide / w.Wide, high / w.Tall)); w.See.Width = w.Wide * k; w.See.Height = w.High * k; w.See.Margin = new Thickness(0, WallRim + (high - w.Tall * k) / 2, 0, 0); }
    }
}
