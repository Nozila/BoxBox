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
    /// Two other drawings of the page of the overlay, still to be chosen from. Nobody who uses the program sees them: only a picture says which one it wants.
    /// "a": one picture of the game, as wide as the page, with the panel in its real size, and the tools in a tray under it.
    /// "b": the panels themselves are the choice, side by side, and under them the whole screen with everything that is adjusted open.
    sealed partial class Ui
    {
        internal static string Draft__ = ""; Action hudShown_, hudStaged_, hudPlaced_;
        void WireHudWay_(StackPanel to)
        {
            near = new Border(); near.CornerRadius = new CornerRadius(14); near.ClipToBounds = true; near.Background = HudScene_(1600); Grid over = new Grid(); Canvas c = new Canvas(); real = new Image(); real.Stretch = Stretch.Uniform; real.Focusable = true; real.Cursor = Cursors.SizeAll; real.FocusVisualStyle = (Style)Window.Resources["Focus"]; AutomationProperties.SetName(real, Lang.T("Lugar do painel na tela. Setas movem.")); RenderOptions.SetBitmapScalingMode(real, BitmapScalingMode.HighQuality); c.Children.Add(real); over.Children.Add(c); over.Children.Add(Off_()); near.Child = over;
            dragged = new Border(); stageNote = Small(""); stageNote.TextWrapping = TextWrapping.NoWrap; stageNote.TextTrimming = TextTrimming.CharacterEllipsis; WireReel(near);
            Drag_(real, c, delegate { return new Size(near.ActualWidth, NearHigh); }); real.KeyDown += delegate(object o, KeyEventArgs e) { int x = e.Key == Press.Left ? -5 : e.Key == Press.Right ? 5 : 0, y = e.Key == Press.Up ? -5 : e.Key == Press.Down ? 5 : 0; if (x == 0 && y == 0) return; e.Handled = true; H.X = Math.Max(0, Math.Min(100, H.X + x)); H.Y = Math.Max(0, Math.Min(100, H.Y + y)); Changed(true); };
            hudPlaced_ = delegate { offBox.VerticalAlignment = H.Y <= 50 ? VerticalAlignment.Bottom : VerticalAlignment.Top; }; if (Draft__ == "b") HudWall_(to); else HudBench_(to);
        }
        Brush HudScene_(int wide)
        {
            string art = Art.Hero("2807960"); foreach (GameInfo x in book.Games.Values) if (art == null && x != null) art = Art.Hero(x.App); if (art != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.UriSource = new Uri(art); i.DecodePixelWidth = wide; i.CacheOption = BitmapCacheOption.OnLoad; i.EndInit(); ImageBrush b = new ImageBrush(i); b.Stretch = Stretch.UniformToFill; return b; } catch (Exception) { } painted = true; return Track();
        }
        /// Off, the frames, the one that opens by itself, everything, and the one put together by hand.
        static readonly string[] LevelSigns = { "\uE7E8", "\uEC4A", "\uE945", "\uE9D9", "\uE70F" };
        void Level_(int n) { if (n > 0) lit = n; config.Overlay = n; hudTab = n == Hud.Own ? "own" : hudTab == "own" ? "place" : hudTab; Changed(true); }
        /// Under the picture: where the numbers come from and how the panel is moved.
        FrameworkElement HudFoot_()
        {
            DockPanel d = new DockPanel(); TextBlock how = Brief_(Lang.T("Arraste o painel, ou use as setas")); DockPanel.SetDock(how, Dock.Right); how.Margin = new Thickness(18, 0, 0, 0); d.Children.Add(how); d.Children.Add(stageNote); d.Margin = new Thickness(6, 9, 6, 0); return d;
        }
        Button HudReset_() { Button b = Act(Lang.T("Voltar ao original"), delegate { config.Hud = new Hud(); config.Hud.Repair(); Changed(true); }); b.VerticalAlignment = VerticalAlignment.Center; return b; }
        TextBlock HudHow_() { TextBlock t = Small(Lang.T("É uma janela por cima do jogo. O Box Box não entra nele. Não aparece em jogos antigos com tela cheia exclusiva.")); t.VerticalAlignment = VerticalAlignment.Center; t.LineHeight = 18; return t; }
        static string[] Nine_ { get { return new string[] { Lang.T("Em cima, à esquerda"), Lang.T("Em cima, no meio"), Lang.T("Em cima, à direita"), Lang.T("No meio, à esquerda"), Lang.T("No centro"), Lang.T("No meio, à direita"), Lang.T("Embaixo, à esquerda"), Lang.T("Embaixo, no meio"), Lang.T("Embaixo, à direita"), Lang.T("Onde arrastei") }; } }
        /// A small screen with the nine places in it: the place is touched where it is, and not read in a list.
        FrameworkElement HudSpots_()
        {
            StackPanel s = new StackPanel(); DockPanel top = new DockPanel(); TextBlock at = Brief_(""); at.Margin = new Thickness(10, 0, 0, 0); at.TextAlignment = TextAlignment.Right; TextBlock name = new TextBlock(); name.Text = Lang.T("Posição"); top.Children.Add(name); top.Children.Add(at); s.Children.Add(top); Border screen = new Border(); screen.Height = 104; screen.CornerRadius = new CornerRadius(10); screen.Margin = new Thickness(0, 9, 0, 0); screen.Padding = new Thickness(5); screen.SetResourceReference(Border.BackgroundProperty, "Fill"); System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid(); g.Columns = g.Rows = 3; string[] names = Nine_; List<Border> marks = new List<Border>();
            for (int i = 0; i < 9; i++)
            {
                int k = i; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(6, 7, 6, 7); b.ToolTip = names[i]; AutomationProperties.SetName(b, Lang.T("Posição") + ": " + names[i]); Border m = new Border(); m.Height = 10; m.Width = 34; m.CornerRadius = new CornerRadius(3); m.HorizontalAlignment = i % 3 == 0 ? HorizontalAlignment.Left : i % 3 == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right; m.VerticalAlignment = i / 3 == 0 ? VerticalAlignment.Top : i / 3 == 1 ? VerticalAlignment.Center : VerticalAlignment.Bottom; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Stretch; b.Content = m; marks.Add(m); b.Click += delegate { H.X = k % 3 * 50; H.Y = k / 3 * 50; Changed(true); }; g.Children.Add(b);
            }
            screen.Child = g; s.Children.Add(screen); rows.Add(delegate { int n = H.X % 50 == 0 && H.Y % 50 == 0 ? H.Y / 50 * 3 + H.X / 50 : 9; at.Text = names[n]; for (int i = 0; i < 9; i++) marks[i].SetResourceReference(Border.BackgroundProperty, i == n ? "Accent" : "Track"); }); return s;
        }
        /// The pieces of the own panel in two parts: what is in it, and how it looks.
        FrameworkElement HudOwn_(UIElement made)
        {
            StackPanel inside = (StackPanel)made, look = new StackPanel(); FrameworkElement two = (FrameworkElement)inside.Children[0]; List<UIElement> rest = new List<UIElement>(); for (int i = 2; i < inside.Children.Count; i++) rest.Add(inside.Children[i]); inside.Children.Clear(); foreach (UIElement e in rest) look.Children.Add(e); Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.75, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); two.Margin = new Thickness(0, 4, 0, 8); Grid.SetColumn(look, 2); g.Children.Add(two); g.Children.Add(look);
            g.SizeChanged += delegate(object o, SizeChangedEventArgs e) { bool one = e.NewSize.Width < 900; Grid.SetColumnSpan(two, one ? 3 : 1); Grid.SetRow(look, one ? 1 : 0); Grid.SetColumn(look, one ? 0 : 2); Grid.SetColumnSpan(look, one ? 3 : 1); }; return g;
        }

        // ---- a: the picture and its tray
        void HudBench_(StackPanel to)
        {
            StackPanel all = new StackPanel(); Border card = Slab_(all); card.Padding = new Thickness(12, 12, 12, 14); all.Children.Add(near); all.Children.Add(HudFoot_());
            ListBox look = Blocks_(Hud.Levels, Hud.Notes, LevelSigns, delegate { return config.Overlay; }, delegate(int n) { if (n > 0) lit = n; config.Overlay = n; hudTab = n == Hud.Own ? "own" : hudTab == "own" ? "place" : hudTab; }); AutomationProperties.SetName(look, Lang.T("O que aparece sobre o jogo")); Walk_(look); look.Margin = new Thickness(-1, 10, -1, 0); all.Children.Add(look);
            StackPanel tray = new StackPanel(); tray.Margin = new Thickness(10, 14, 10, 0); tabs = new ListBox(); tabs.Style = (Style)Window.Resources["Segments"]; tabs.HorizontalAlignment = HorizontalAlignment.Left; tabs.Margin = new Thickness(-4, 0, 0, 6); AutomationProperties.SetName(tabs, Lang.T("Partes dos ajustes")); tray.Children.Add(tabs); tabs.SelectionChanged += delegate { ListBoxItem i = tabs.SelectedItem as ListBoxItem; if (loading || i == null) return; hudTab = (string)i.Tag; Tabbed_(); };
            HudRows_(delegate(string id, string name, UIElement[] l)
            {
                ListBoxItem i = new ListBoxItem(); i.Content = name; i.Tag = id; tabs.Items.Add(i); StackPanel q = new StackPanel(); q.Tag = id; q.MinHeight = 132; if (id == "own") q.Children.Add(HudOwn_(l[0])); else
                {
                    System.Windows.Controls.Primitives.UniformGrid g = Fitted_(id == "place" ? 400 : id == "keys" ? 480 : 370, id == "tips" ? 3 : 2); g.Margin = new Thickness(0, 0, -30, 0); UIElement[] put = l; if (id == "place") put = new UIElement[] { l[2], l[4], l[3], l[5], l[1] }; for (int k = 0; k < put.Length; k++) { FrameworkElement e = (FrameworkElement)put[k]; e.Margin = new Thickness(0, 8, 30, 8); g.Children.Add(e); } if (id == "ink") { g.Children.Clear(); StackPanel one = new StackPanel(), other = new StackPanel(); for (int k = 0; k < l.Length; k++) (k < 3 ? one : other).Children.Add(l[k]); other.Margin = new Thickness(18, 0, 0, 0); q.Children.Add(Pair__(1.4, one, other)); } else if (id != "place") q.Children.Add(g); else { DockPanel d = new DockPanel(); FrameworkElement spots = HudSpots_(); spots.Width = 236; spots.VerticalAlignment = VerticalAlignment.Top; spots.Margin = new Thickness(0, 7, 34, 0); d.Children.Add(spots); d.Children.Add(g); q.Children.Add(d); }
                } tray.Children.Add(q);
            }); all.Children.Add(tray); to.Children.Add(card); DockPanel end = new DockPanel(); end.Margin = new Thickness(6, 12, 6, 0); Button reset = HudReset_(); DockPanel.SetDock(reset, Dock.Right); reset.Margin = new Thickness(18, 0, 0, 0); end.Children.Add(reset); end.Children.Add(HudHow_()); to.Children.Add(end);
            Action size = delegate { double view = Get<ScrollViewer>("HudPage").ActualHeight; if (view < 100) view = Window.Height - 40; near.Height = NearHigh = Math.Max(300, Math.Min(680, view - 505)); Fit_(realWide, realHigh); if (!dragging) Position(); }; near.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) size(); }; Get<ScrollViewer>("HudPage").SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.HeightChanged) size(); }; near.Height = NearHigh = 340;
        }

        // ---- b: the panels are the choice
        readonly List<Image> walls = new List<Image>(); readonly List<Button> wallOf = new List<Button>(); string walled;
        void HudWall_(StackPanel to)
        {
            System.Windows.Controls.Primitives.UniformGrid g = Fitted_(178, 5); g.Margin = new Thickness(0, 0, -12, 0); Brush scene = HudScene_(700); for (int i = 0; i < Hud.Levels.Length; i++)
            {
                int n = i; StackPanel s = new StackPanel(); Border b = new Border(); b.Height = 196; b.CornerRadius = new CornerRadius(12); b.Background = scene; b.Padding = new Thickness(10); Image p = new Image(); p.Stretch = Stretch.Uniform; p.StretchDirection = StretchDirection.DownOnly; p.HorizontalAlignment = HorizontalAlignment.Center; p.VerticalAlignment = VerticalAlignment.Center; RenderOptions.SetBitmapScalingMode(p, BitmapScalingMode.HighQuality); b.Child = p; walls.Add(p); s.Children.Add(b);
                DockPanel d = new DockPanel(); d.Margin = new Thickness(4, 10, 4, 0); TextBlock on = Symbol("\uE73E", "Text"); on.FontSize = 14; on.Width = double.NaN; on.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(on, Dock.Right); d.Children.Add(on); TextBlock sign = Symbol(LevelSigns[i], "Text"); sign.FontSize = 16; sign.Width = 26; sign.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(sign); d.Children.Add(Label_(Hud.Levels[i], 15)); s.Children.Add(d); TextBlock note = Small(Hud.Notes[i]); note.Margin = new Thickness(4, 1, 4, 0); s.Children.Add(note); Button x = new Button(); x.Style = (Style)Window.Resources["Leaf"]; x.Padding = new Thickness(8, 8, 8, 8); x.Margin = new Thickness(0, 0, 12, 12); x.Content = s; x.Click += delegate { Level_(n); }; wallOf.Add(x); g.Children.Add(x);
                rows.Add(delegate { bool has = config.Overlay == n; on.Visibility = If(has); x.SetResourceReference(Control.BorderBrushProperty, has ? "Accent" : "Edge"); AutomationProperties.SetName(x, Hud.Levels[n] + ". " + Hud.Notes[n] + (has ? ". " + Lang.T("Em uso") : "")); });
            }
            to.Children.Add(g); hudStaged_ = Walls_; StackPanel seen = new StackPanel(); seen.Children.Add(near); seen.Children.Add(HudFoot_()); Border left = Slab_(seen); left.Padding = new Thickness(12, 12, 12, 13); Dictionary<string, Border> cards = new Dictionary<string, Border>();
            HudRows_(delegate(string id, string name, UIElement[] l) { StackPanel s = new StackPanel(); s.Children.Add(Top_(id == "own" ? Lang.T("O que entra no seu painel") : name, null)); if (id == "own") s.Children.Add(HudOwn_(l[0])); else if (id == "tips") { System.Windows.Controls.Primitives.UniformGrid wide = Fitted_(330, 3); wide.Margin = new Thickness(0, 5, -34, 5); foreach (UIElement e in l) { ((FrameworkElement)e).Margin = new Thickness(0, 7, 34, 7); wide.Children.Add(e); } s.Children.Add(wide); } else { StackPanel q = new StackPanel(); q.Margin = new Thickness(0, 4, 0, 0); foreach (UIElement e in l) { FrameworkElement f = (FrameworkElement)e; f.Margin = new Thickness(0, 8, 0, 8); } Rows_(q, l); s.Children.Add(q); } Border b = Slab_(s); b.Padding = new Thickness(22, 17, 22, 11); cards[id] = b; });
            StackPanel about = new StackPanel(); about.Children.Add(HudHow_()); Button reset = HudReset_(); reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(0, 12, 0, 0); about.Children.Add(reset); StackPanel beside = new StackPanel(); Put_(beside, cards["place"]); Put_(beside, Slab_(about)); Grid two = Pair__(1.25, left, beside); two.Margin = new Thickness(0, 2, 0, 0); to.Children.Add(two); cards["own"].Margin = new Thickness(0, 14, 0, 0); to.Children.Add(cards["own"]); rows.Add(delegate { cards["own"].Visibility = If(config.Overlay == Hud.Own); });
            Grid low = Pair__(1.32, cards["ink"], cards["keys"]); low.Margin = new Thickness(0, 14, 0, 0); to.Children.Add(low); cards["tips"].Margin = new Thickness(0, 14, 0, 0); to.Children.Add(cards["tips"]);
            near.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) { near.Height = NearHigh = Math.Round(e.NewSize.Width * 9 / 16); Fit_(realWide, realHigh); if (!dragging) Position(); } }; near.Height = NearHigh = 380; near.VerticalAlignment = VerticalAlignment.Top;
        }
        /// Two columns that become one when there is no room for both.
        static Grid Pair__(double part, FrameworkElement a, FrameworkElement b)
        {
            Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(part, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Grid.SetColumn(b, 2); g.Children.Add(a); g.Children.Add(b); g.SizeChanged += delegate(object o, SizeChangedEventArgs e) { bool one = e.NewSize.Width < 1040; Grid.SetColumnSpan(a, one ? 3 : 1); Grid.SetRow(b, one ? 1 : 0); Grid.SetColumn(b, one ? 0 : 2); Grid.SetColumnSpan(b, one ? 3 : 1); b.Margin = new Thickness(0, one ? 14 : 0, 0, 0); }; return g;
        }
        /// Each choice drawn by the same hand that draws it in the game, with the numbers of the same match. Only again when a setting changes.
        void Walls_()
        {
            string key = version + "|" + (fold.Shown == null ? "" : fold.Shown.Name) + dark; if (key == walled || fold.Shown == null) return; walled = key; for (int i = 1; i < walls.Count; i++) { Config c = config.Clone(); c.Overlay = i; c.Hud.Scale = 100; using (System.Drawing.Bitmap b = Overlay.Draw(c, fold.Shown, 2f, 1)) walls[i].Source = Picture(b); walls[i].MaxWidth = walls[i].Source.Width / 2; }
        }
    }
}
