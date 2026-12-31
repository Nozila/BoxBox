using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// The library: the jacketArt of the games on a shelf, what asks to be updated, and for the one that is open, what every other page already knows of it.
    sealed partial class Ui
    {
        readonly Dictionary<string, ImageSource> jacketArt = new Dictionary<string, ImageSource>(); readonly Dictionary<string, Border> jackets = new Dictionary<string, Border>(); readonly HashSet<string> coverAsked = new HashSet<string>(); bool shelfOld; int seekStep = -1; List<string[]> seekSaw = new List<string[]>(); static readonly string[] SeekPlaces = { "Steam", "Epic", "GOG", "Xbox", "EA, Ubisoft, Battle.net", Lang.T("Pastas de jogos") };
        const double JacketWide = 120, JacketHigh = 158;
        /// What Downloads knows of this game; null when it knows nothing, or was not read yet.
        Loads.Load LoadOf_(string key) { if (loads == null || key == null) return null; GameInfo g = Of(key); if (example) return loads.Find(delegate(Loads.Load x) { return string.Equals(x.Name, g.Name, StringComparison.OrdinalIgnoreCase); }); return Its_(loads, g.App, g.Path); }
        int OldOnes_() { int n = 0; if (loads != null) foreach (string k in new List<string>(book.Games.Keys)) if (OnDisk_(k)) { Loads.Load x = LoadOf_(k); if (x != null && Stale(x)) n++; } if (loads != null) foreach (string k in onDisk.Keys) if (!book.Games.ContainsKey(k)) { Loads.Load x = LoadOf_(k); if (x != null && Stale(x)) n++; } return n; }
        /// What the shelf needs from the other pages, asked once and away from the window.
        void ShelfReads_()
        {
            if (example) { if (loads == null && staged_ == "") loads = SampleLoads(); if (pals == null && staged_ == "") pals = SamplePals(); return; } if (loads == null && !readingLoads && !loadsLost) ReadLoads(); if (palAccount == null) palAccount = Pals.Chosen(Folder); if (pals == null) ReadPals();
        }
        /// One game on the shelf: its cover, how long it was played, and a word over the cover when something is going on with it.
        FrameworkElement Volume_(string k, GameInfo g)
        {
            StackPanel s = new StackPanel(); s.Width = JacketWide; Grid front = new Grid(); front.Width = JacketWide; front.Height = JacketHigh; front.Children.Add(Jacket_(k, g, JacketWide, JacketHigh, true)); Loads.Load x = LoadOf_(k); bool away = g.External && g.Path != null && g.Path.Length > 3 && !example && !System.IO.Directory.Exists(g.Path.Substring(0, 3)), here = OnDisk_(k);
            string word = k == last.Key ? Lang.T("Aberto agora") : x != null && Going(x) ? Lang.T("Baixando") + (x.Total > 0 ? " " + Num(x.Part * 100, "0") + "%" : "") : x != null && Waiting(x) ? Lang.T("Em pausa") : x != null && Stale(x) ? Lang.T("Atualizar") : away ? Lang.T("Sem o disco") : null; if (!here || away) front.Children[0].Opacity = .5; if (word != null) front.Children.Add(Stamp_(word, k == last.Key || x != null && Stale(x))); s.Children.Add(front);
            TextBlock n = Label_(g.Name, 13.5); n.Margin = new Thickness(0, 8, 0, 0); n.ToolTip = g.Name; s.Children.Add(n); TextBlock h = Brief_(k == last.Key && g.Minutes <= 0 ? Lang.T("Aberto agora") : g.Minutes > 0 ? Long(g.Minutes * 60) : book.Games.ContainsKey(k) ? Lang.T("Pouco jogado") : here ? Lang.T("Nunca aberto") : Lang.T("Na sua conta")); h.FontWeight = FontWeights.Normal; s.Children.Add(h); return s;
        }
        FrameworkElement Stamp_(string word, bool strong)
        {
            Border b = new Border(); b.CornerRadius = new CornerRadius(9); b.Padding = new Thickness(6, 2, 6, 3); b.Margin = new Thickness(5); b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Bottom; TextBlock t = Label_(word, 11.5); if (strong) { b.SetResourceReference(Border.BackgroundProperty, "Solid"); t.SetResourceReference(TextBlock.ForegroundProperty, "OnSolid"); } else { b.Background = new SolidColorBrush(Color.FromArgb(214, 16, 17, 20)); t.Foreground = Brushes.White; } b.Child = t; return b;
        }
        /// The cover, when a store left one on this disk. Without it, one is made with the picture of the game over its own colour, and with nothing at all, its initials.
        Border Jacket_(string k, GameInfo g, double w, double h, bool shelf)
        {
            Border b = new Border(); b.Width = w; b.Height = h; b.CornerRadius = new CornerRadius(12); ImageSource art; if (jacketArt.TryGetValue(k, out art) && art != null) { b.Background = Filled(art); } else { ImageSource icon = Art.Icon(k, g, example || !book.Games.ContainsKey(k) && !onDisk.ContainsKey(k) ? null : Folder); b.SetResourceReference(Border.BackgroundProperty, "Chosen"); if (icon is BitmapSource) b.Background = new SolidColorBrush(Hue_((BitmapSource)icon)); FrameworkElement mark = Badge(k, g, w * .52); if (icon == null) { ((Border)mark).Background = Brushes.Transparent; ((TextBlock)((Border)mark).Child).FontSize = w * .28; } mark.HorizontalAlignment = HorizontalAlignment.Center; mark.VerticalAlignment = VerticalAlignment.Center; b.Child = mark; } if (shelf) jackets[k] = b; if (!coverAsked.Contains(k)) CoverAsk_(k, g); return b;
        }
        /// The middle colour of a picture, made dark enough to stand behind it.
        static Color Hue_(BitmapSource b)
        {
            try { byte[] p = new byte[8 * 8 * 4]; new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(8.0 / b.PixelWidth, 8.0 / b.PixelHeight)), PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(0, 0, 8, 8), p, 32, 0); double r = 0, g = 0, l = 0, a = 1; for (int i = 0; i < p.Length; i += 4) { double v = p[i + 3] / 255.0; a += v; l += p[i] * v; g += p[i + 1] * v; r += p[i + 2] * v; } return Color.FromRgb((byte)(r / a * .42), (byte)(g / a * .42), (byte)(l / a * .42)); } catch (ArgumentException) { return Color.FromRgb(44, 45, 51); }
        }
        readonly Queue<string[]> coverQueue = new Queue<string[]>(); bool covering;
        void CoverAsk_(string k, GameInfo g)
        {
            coverAsked.Add(k); if (example) { jacketArt[k] = SampleCover_(k); if (jacketArt[k] != null) { Border b; if (jackets.TryGetValue(k, out b)) { b.Child = null; b.Background = Filled(jacketArt[k]); } } return; } string app = g.App; Owned.Title own; if (app == null && mine_.TryGetValue(k, out own)) app = own.App; if (app == null && g.Source != "Steam" && g.Source != null) return; coverQueue.Enqueue(new string[] { k, app, g.Name }); if (covering) return; covering = true; CoverNext_();
        }
        void CoverNext_()
        {
            if (coverQueue.Count == 0) { covering = false; return; } string[] x = coverQueue.Dequeue(); string folder = Folder; System.Threading.ThreadPool.QueueUserWorkItem(delegate { ImageSource got = null; try { string f = Folio.Cover_(folder, x[1] ?? Library.SteamApp(x[2])); if (f != null) { BitmapImage i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 260; i.UriSource = new Uri(f); i.EndInit(); i.Freeze(); if (i.PixelHeight > i.PixelWidth) got = i; } } catch (Exception) { } /* a broken picture only costs the picture */ Window.Dispatcher.BeginInvoke(new Action(delegate { jacketArt[x[0]] = got; Border b; if (got != null) { if (jackets.TryGetValue(x[0], out b)) { b.Child = null; b.Background = Filled(got); } if (x[0] == game) Get<Border>("GameIcon").Child = Front_(game, Of(game)); List<Action> hang; if (hung_.TryGetValue(x[0], out hang)) foreach (Action a in hang) a(); } hung_.Remove(x[0]); CoverNext_(); }), System.Windows.Threading.DispatcherPriority.Background); });
        }
        /// What stands beside the name of the open game: its cover, or its picture.
        FrameworkElement Front_(string k, GameInfo g) { ImageSource art; return jacketArt.TryGetValue(k, out art) && art != null ? Jacket_(k, g, 66, 88, false) : Badge(k, g, 64); }
        /// The cover of a game as wide as the place it is given. One that is still on its way takes its place when it comes.
        readonly Dictionary<string, List<Action>> hung_ = new Dictionary<string, List<Action>>(); static bool drawn_; /* invented covers, one for each invented game */
        FrameworkElement Cover__(string k, GameInfo g)
        {
            Viewbox v = new Viewbox(); v.Stretch = Stretch.Uniform; Action draw = delegate { v.Child = Jacket_(k, g, 180, 250, false); }; bool had = coverAsked.Contains(k); draw(); ImageSource art; bool came = jacketArt.TryGetValue(k, out art); if (came && art != null && !had) draw(); else if (!came) { List<Action> l; if (!hung_.TryGetValue(k, out l)) hung_[k] = l = new List<Action>(); l.Add(draw); } return v;
        }
        static ImageSource Invented_(string k)
        {
            Only(); int n = 7; foreach (char c in k) n = (n * 31 + c) & 0xFFFFFF; Color[][] sky = { new Color[] { Color.FromRgb(24, 34, 74), Color.FromRgb(214, 120, 96) }, new Color[] { Color.FromRgb(16, 70, 82), Color.FromRgb(196, 214, 160) }, new Color[] { Color.FromRgb(72, 24, 40), Color.FromRgb(236, 168, 92) }, new Color[] { Color.FromRgb(40, 44, 60), Color.FromRgb(160, 186, 214) }, new Color[] { Color.FromRgb(30, 62, 40), Color.FromRgb(222, 206, 120) } }; Color[] on = sky[n % sky.Length]; DrawingVisual v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen())
            {
                d.DrawRectangle(new LinearGradientBrush(on[0], on[1], 90), null, new Rect(0, 0, 240, 340)); Brush light = new SolidColorBrush(Color.FromArgb(220, 255, 246, 222)); if (n / 7 % 3 == 0) d.DrawEllipse(null, new Pen(light, 7), new Point(120, 120), 46, 46); else d.DrawEllipse(light, null, new Point(60 + n / 11 % 120, 90), 22 + n / 13 % 20, 22 + n / 13 % 20);
                for (int i = 0; i < 3; i++) { byte t = (byte)(64 - i * 22); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext s = g.Open()) { double y = 200 + i * 40; s.BeginFigure(new Point(0, 340), true, true); s.LineTo(new Point(0, y), false, false); for (int x = 0; x <= 240; x += n % 2 == 0 ? 20 : 60) s.LineTo(new Point(x, y - 34 * Math.Sin(x / (26.0 + i * 11 + n % 9) + i + n % 5)), false, false); s.LineTo(new Point(240, 340), false, false); } d.DrawGeometry(new SolidColorBrush(Color.FromRgb((byte)(t * .7 + on[0].R * .2), (byte)(t * .7 + on[0].G * .2), (byte)(t * .8 + on[0].B * .2))), null, g); }
            }
            RenderTargetBitmap b = new RenderTargetBitmap(240, 340, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        /// Two jacketArt for the pictures of the program, drawn here: they belong to no game.
        static ImageSource SampleCover_(string k)
        {
            Only(); bool known = k == "days-gone" || k == "battlefield-6" || k == "hades"; if (!known && !drawn_) return null; bool cold = k != "days-gone"; if (!known) return Invented_(k); DrawingVisual v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) { d.DrawRectangle(new LinearGradientBrush(cold ? Color.FromRgb(38, 62, 92) : Color.FromRgb(120, 86, 52), cold ? Color.FromRgb(150, 176, 190) : Color.FromRgb(226, 184, 120), 90), null, new Rect(0, 0, 240, 320)); d.DrawEllipse(new SolidColorBrush(Color.FromArgb(200, 255, 244, 214)), null, new Point(cold ? 172 : 84, 96), 30, 30); for (int i = 0; i < 3; i++) { byte t = (byte)(70 - i * 24); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext s = g.Open()) { double y = 190 + i * 42; s.BeginFigure(new Point(0, 320), true, true); s.LineTo(new Point(0, y), false, false); for (int x = 0; x <= 240; x += 20) s.LineTo(new Point(x, y - 22 * Math.Sin(x / (34.0 + i * 9) + i + (cold ? 1 : 0))), false, false); s.LineTo(new Point(240, 320), false, false); } d.DrawGeometry(new SolidColorBrush(Color.FromRgb(t, (byte)(t + 6), (byte)(t + (cold ? 18 : 0)))), null, g); } } RenderTargetBitmap b = new RenderTargetBitmap(240, 320, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }

        // ---- what the other pages know of the open game
        void Known_()
        {
            StackPanel to = Get<StackPanel>("GameKnown"); to.Children.Clear(); to.Visibility = Visibility.Collapsed; if (game == null || !OnDisk_(game)) return; GameInfo g = Of(game); List<FrameworkElement> all = new List<FrameworkElement>(); Loads.Load x = LoadOf_(game); string at = game;
            if (x != null) { bool old = Stale(x), going = Going(x) || Waiting(x); string disk = string.IsNullOrEmpty(x.Disk) ? null : Lang.T("No disco ") + x.Disk.TrimEnd(':'); all.Add(Fact_("\uE896", Waiting(x) ? Lang.T("Em pausa") : going ? Lang.T("Baixando") : Lang.T("Tamanho"), going && x.Total > 0 ? Num(x.Part * 100, "0") + "%" : Drawer.Size(x.Size), old ? Lang.T("Há atualização") + (x.Total > 0 ? ", " + Drawer.Size(x.Total) : "") : going ? disk : x.When > DateTime.MinValue ? Lang.T("Atualizado ") + Talk.Lower(Clock.When(x.When, Moment_)) : disk, old, delegate { loadPick = Id_(x); loadDisk = x.Disk; shownLoads = null; Page("loads"); })); }
            else if (loads == null && (readingLoads || Waits_)) all.Add(Fact_("\uE896", Lang.T("Tamanho"), Lang.T("Lendo"), null, false, null));
            SavesFor_(g); if (savesOf == game) { if (saves != null && saves.Any) all.Add(Fact_("\uE74E", Lang.T("Último salvo"), Up_(Clock.When(saves.Last, Moment_)), saves.Kept.Count == 0 ? saves.Cloud != null ? Lang.T("Na nuvem da ") + saves.Cloud : Lang.T("Sem cópia guardada") : Count(saves.Kept.Count, Lang.T("cópia guardada"), Lang.T("cópias guardadas")), saves.Kept.Count == 0 && saves.Cloud == null, delegate { GamePart("about"); })); else if (savesBusy) all.Add(Fact_("\uE74E", Lang.T("Último salvo"), Lang.T("Procurando"), null, false, null)); }
            Session s_ = book.Sessions.Find(delegate(Session y) { return y.Id == at; }); if (s_ != null) all.Add(Fact_("\uE768", Lang.T("Última partida"), Long(s_.Seconds), Up_(Clock.When(Store.Time(s_.When), Moment_)), false, delegate { GamePart("log"); }));
            Test t = null; foreach (Test y in book.Tests) if (y.From == null && (y.Key == game) && (t == null || string.CompareOrdinal(y.When, t.When) > 0)) t = y; all.Add(t == null ? Fact_("\uE9D9", Lang.T("Benchmark"), Lang.T("Sem teste"), Lang.T("30 segundos bastam"), false, delegate { Page("bench"); }) : Fact_("\uE9D9", Lang.T("Último teste"), Num(t.Sum.Fps, "0") + " FPS", Up_(Clock.When(Store.Time(t.When), Moment_)), false, delegate { Page("bench"); }));
            List<string> who = new List<string>(); if (pals != null) foreach (Pals.One o in pals.List) if (o.State == "play" && string.Equals(o.Game, g.Name, StringComparison.OrdinalIgnoreCase)) who.Add(o.Name); if (who.Count > 0) all.Add(Fact_("\uE716", Lang.T("Jogando agora"), who.Count == 1 ? who[0] : Count(who.Count, Lang.T("amigo"), Lang.T("amigos")), who.Count == 1 ? Lang.T("Ver em Amigos") : Talk.List(who), false, delegate { Page("friends"); }));
            Grid row = new Grid(); for (int i = 0; i < all.Count; i++) { if (i > 0) { Border line = new Border(); line.Width = 1; line.HorizontalAlignment = HorizontalAlignment.Left; line.Margin = new Thickness(0, 8, 0, 8); line.SetResourceReference(Border.BackgroundProperty, "CardEdge"); Grid.SetColumn(line, i); row.Children.Add(line); } row.ColumnDefinitions.Add(new ColumnDefinition()); all[i].Margin = new Thickness(i == 0 ? 0 : 6, 0, 4, 0); Grid.SetColumn(all[i], i); row.Children.Add(all[i]); } Border b = Slab_(row); b.Padding = new Thickness(8); b.Margin = new Thickness(0, 0, 0, 18); to.Children.Add(b); to.Visibility = Visibility.Visible;
        }
        /// One thing about the game, and the way to the page that knows more.
        FrameworkElement Fact_(string glyph, string name, string value, string note, bool mark, Action go)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(12, 9, 10, 10); StackPanel s = new StackPanel(); StackPanel top = new StackPanel(); top.Orientation = Orientation.Horizontal; TextBlock g = Symbol(glyph, "SoftText"); g.FontSize = 13; g.Width = double.NaN; g.Margin = new Thickness(0, 2, 7, 0); top.Children.Add(g); top.Children.Add(Brief_(name)); s.Children.Add(top); TextBlock v = Label_(value, 17); v.Margin = new Thickness(0, 3, 0, 0); v.ToolTip = value; s.Children.Add(v); if (!string.IsNullOrEmpty(note)) { TextBlock n = Brief_(note); n.ToolTip = note; if (mark) { n.FontWeight = FontWeights.SemiBold; n.SetResourceReference(TextBlock.ForegroundProperty, dark ? "Accent" : "Text"); } s.Children.Add(n); } b.Content = s; AutomationProperties.SetName(b, name + ": " + value + (string.IsNullOrEmpty(note) ? "" : ", " + note)); if (go == null) b.IsHitTestVisible = b.Focusable = false; else { b.Cursor = System.Windows.Input.Cursors.Hand; b.Click += delegate { go(); }; } return b;
        }

        // ---- before there is any game
        /// How far the search is: one block for each place, the ones already read lit.
        FrameworkElement Seek_(double wide)
        {
            StackPanel s = new StackPanel(); int at = Math.Max(0, Math.Min(SeekPlaces.Length - 1, seekStep)); DockPanel d = new DockPanel(); TextBlock n = Brief_(at + 1 + Lang.T(" de ") + SeekPlaces.Length); DockPanel.SetDock(n, Dock.Right); d.Children.Add(n); d.Children.Add(Brief_(Lang.T("Lendo: ") + SeekPlaces[at])); s.Children.Add(d); Grid g = new Grid(); g.Margin = new Thickness(0, 7, 0, 2); for (int i = 0; i < SeekPlaces.Length; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); Border b = new Border(); b.Height = 8; b.CornerRadius = new CornerRadius(3); b.Margin = new Thickness(i == 0 ? 0 : 4, 0, 0, 0); b.SetResourceReference(Border.BackgroundProperty, i < at ? "Text" : i == at ? "SoftText" : "Fill"); Grid.SetColumn(b, i); g.Children.Add(b); } s.Children.Add(g); if (wide > 0) s.Width = wide; AutomationProperties.SetName(g, Lang.T("Lendo: ") + SeekPlaces[at]); return s;
        }
        void Seeking_()
        {
            StackPanel to = Get<StackPanel>("ShelfSeek"); to.Children.Clear(); bool on = searching || Waits_; to.Visibility = If(on); if (on) to.Children.Add(Seek_(0));
        }
        /// Nothing on the shelf: while it is being looked for, where it is; after that, where it was looked for and the ways to have the first one.
        void BareShelf_()
        {
            StackPanel to = Get<StackPanel>("GamesBlankAll"); to.Children.Clear(); bool look = searching || Waits_; if (look)
            {
                StackPanel s = new StackPanel(); s.Children.Add(Large_(Lang.T("Procurando os seus jogos"), 24)); TextBlock t = Small(Lang.T("Cada jogo aparece aqui assim que eu acho.")); t.FontSize = 14; t.Margin = new Thickness(0, 5, 0, 18); s.Children.Add(t); s.Children.Add(Seek_(0)); Border b = Slab_(s); b.Padding = new Thickness(26, 24, 26, 24); Put_(to, b); WrapPanel row = new WrapPanel(); for (int i = 0; i < 6; i++) { Border g = new Border(); g.Width = 150; g.Height = 198; g.CornerRadius = new CornerRadius(12); g.Margin = new Thickness(0, 0, 16, 0); g.Opacity = 1 - i * .15; g.SetResourceReference(Border.BackgroundProperty, "Fill"); row.Children.Add(g); } Put_(to, row); row.Margin = new Thickness(0, 24, 0, 0); return;
            }
            BareGames_(to, searchLost || Fails_);
        }
        /// The search half way: two stores answered, and what they had is already on the shelf.
        void SampleSeek_() { Only(); seekStep = 2; loads = SampleLoads(); foreach (string n in new string[] { "Torre de Cinza", "Porta Dupla", "Horta Miúda" }) { Installed.Entry e = new Installed.Entry(); e.Game = new GameInfo { Name = n, Source = n == "Porta Dupla" ? "Steam" : "Epic", Path = @"D:\x\" + n + ".exe" }; onDisk[Library.Slug(n)] = e; } }
        void ShowGamesAgain_() { shownGames = null; if (page == "games") ShowGames(); }
    }
}
