using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BoxBox
{
    /// Darkens the window except for one place, and slides that place somewhere else. The opening is a real one: what is under it can be used.
    public sealed class Beam : FrameworkElement
    {
        static readonly DependencyProperty HoleProperty = DependencyProperty.Register("Hole", typeof(Rect), typeof(Beam), new FrameworkPropertyMetadata(Rect.Empty, FrameworkPropertyMetadataOptions.AffectsRender));
        public Rect Hole { get { return (Rect)GetValue(HoleProperty); } } Rect goal = Rect.Empty; static readonly Brush dark = Frozen(); static Brush Frozen() { SolidColorBrush b = new SolidColorBrush(Color.FromArgb(178, 4, 4, 6)); b.Freeze(); return b; }
        public void To(Rect r, bool slide)
        {
            if (r == goal) return; Rect from = Hole; goal = r; BeginAnimation(HoleProperty, null); SetValue(HoleProperty, r); if (!slide || !Glide.On || from.IsEmpty || r.IsEmpty) return; RectAnimation a = new RectAnimation(from, r, TimeSpan.FromMilliseconds(440)); a.EasingFunction = new QuinticEase(); a.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(a, 60); BeginAnimation(HoleProperty, a);
        }
        protected override void OnRender(DrawingContext d)
        {
            Rect all = new Rect(0, 0, ActualWidth, ActualHeight), h = Hole; if (h.IsEmpty) { d.DrawRectangle(dark, null, all); return; } double r = Math.Min(22, h.Height / 2); GeometryGroup g = new GeometryGroup(); g.FillRule = FillRule.EvenOdd; g.Children.Add(new RectangleGeometry(all)); g.Children.Add(new RectangleGeometry(h, r, r)); d.DrawGeometry(dark, null, g); d.DrawRoundedRectangle(null, new Pen(TryFindResource("Accent") as Brush ?? Brushes.White, 2), h, r, r);
        }
    }

    /// The lap before the start: the first time the window opens, one minute through the parts this person installed, on the
    /// real screen and with everything working. It can be left at any moment and seen again from the settings.
    sealed partial class Ui
    {
        const int TourNow = 1; const double Wide_ = 344;
        sealed class Stop_ { public string Title, Text, Act; public Action Go, Do; public Func<FrameworkElement> At; }
        FrameworkElement pocket_; /* the card of the phone: it has no title to be found by */ List<Stop_> lap; int stop_ = -1, touring = -1; Grid tour; Face tourFace; /* it looks at what is lit */ Beam spot; Border tourCard; Canvas tourRoom; EventHandler tourLook; FrameworkElement tourAt;
        static FrameworkElement Under_(StackPanel p, string title) { FrameworkElement box = Titled(p, title); if (box != null) return box; for (int i = 0; i + 1 < p.Children.Count; i++) { TextBlock t = p.Children[i] as TextBlock; if (t != null && t.Text == title) return p.Children[i + 1] as FrameworkElement; } return null; }
        static FrameworkElement Titled(DependencyObject at, string title) { foreach (object o in LogicalTreeHelper.GetChildren(at)) { FrameworkElement e = o as FrameworkElement; if (e == null) continue; if (e is Border) { StackPanel s = ((Border)e).Child as StackPanel; TextBlock t = s == null || s.Children.Count == 0 ? null : s.Children[0] as TextBlock; if (t != null && t.Text == title) return e; } if (e is Panel) { FrameworkElement f = Titled(e, title); if (f != null) return f; } } return null; }
        List<Stop_> Lap()
        {
            List<Stop_> l = new List<Stop_>(); List<string> have = new List<string>(); foreach (Area a in Area.All) if (config.Has(a.Id) && a.Id != "keys") have.Add(a.Name); bool talks = config.Has("agent") || config.Has("day");
            l.Add(new Stop_ { Title = Lang.T("Bem-vindo ao Box Box"), Text = Lang.T("Uma volta de um minuto pelo que você instalou, na tela de verdade. O que estiver iluminado já funciona: pode mexer."), Go = delegate { } });
            if (have.Count > 1) l.Add(new Stop_ { Title = Lang.T("Cada parte em uma palavra"), Text = Talk.List(have) + Lang.T(". Toque em uma palavra para ver as páginas dela e o que está acontecendo agora. Em Ajustes, Setores, você liga ou desliga uma parte inteira."), Go = delegate { Page(Area.First(config, !plainBoard)); }, At = delegate { return Get<Glass>("Bar"); } });
            if (config.Has("agent")) l.Add(new Stop_ { Title = Lang.T("Peça do seu jeito"), Text = Lang.T("Escreva, fale, ou solte um documento ou uma foto aqui.") + (config.Agent.Key == AgentSetup.Usual ? Lang.T(" Com Ctrl + Shift + Espaço ele abre por cima de qualquer programa.") : ""), Act = Lang.T("Testar com uma conta"), Do = delegate { if (pending == null) AskFor(Lang.T("quanto é 15% de 340")); }, Go = delegate { Page("talk"); }, At = delegate { return Get<Border>("TalkCard"); } });
            if (talks) l.Add(new Stop_ { Title = Lang.T("Escolha quem pensa"), Text = Lang.T("Contas, lembretes e o estado do computador já funcionam sem nada disso. Para perguntas livres, use uma chave gratuita do Google ou baixe um modelo que roda aqui mesmo."), Go = delegate { Part("assist"); Page("settings"); SettingsTop(); }, At = delegate { return Under_(Get<StackPanel>("AssistPart"), Lang.T("Inteligência artificial")); } });
            if (config.Has("games")) l.Add(new Stop_ { Title = Lang.T("Abra um jogo e pronto"), Text = Lang.T("Ele reconhece o jogo sozinho, mede cada quadro e diz o que está segurando o FPS. Aqui só aparece o que foi medido."), Go = delegate { Page("now"); ScrollViewer v = Get<ScrollViewer>("NowPage"); v.ScrollToTop(); v.UpdateLayout(); if (Get<Grid>("Root").ActualHeight < 620) v.ScrollToVerticalOffset(Math.Max(0, Get<Grid>("PlayRow").TranslatePoint(new Point(), v).Y - 84)); /* in a low window the row goes up, or the words would lie over it */ }, At = delegate { Grid played = Get<Grid>("PlayRow"); return played.Visibility == Visibility.Visible ? (FrameworkElement)played : Get<Border>("JumpBox"); } });
            if (config.Has("pc") && !plainBoard) l.Add(new Stop_ { Title = Lang.T("Seu computador, do seu jeito"), Text = Lang.T("Energia, ventoinhas e temperatura máxima num lugar só. Vale na hora, e ele aplica de novo cada vez que abre."), Go = delegate { Page("machine"); Get<ScrollViewer>("MachinePage").ScrollToTop(); }, At = delegate { return Get<Grid>("BoardCard"); } });
            if (talks) l.Add(new Stop_ { Title = Lang.T("No bolso também"), Text = Lang.T("Fale com ele pelo celular, receba os avisos do computador e controle o desempenho de longe. Fica tudo desligado até você ligar."), Go = delegate { Part("links"); Page("settings"); SettingsTop(); }, At = delegate { return pocket_; } });
            l.Add(new Stop_ { Title = Lang.T("Tudo pronto"), Text = Lang.T("Deixe ligado para abrir junto com o Windows e ele já estará de prontidão quando um jogo abrir. Clique com o botão direito no ícone perto do relógio para os atalhos."), Go = delegate { Part("general"); Page("settings"); SettingsTop(); }, At = delegate { return Under_(Get<StackPanel>("GeneralPart"), Lang.T("No Windows")); } }); return l;
        }
        internal void Tour(int at)
        {
            if (tour != null) return; lap = Lap(); stop_ = -1; Grid root = Get<Grid>("Root"); tour = new Grid(); KeyboardNavigation.SetTabNavigation(tour, KeyboardNavigationMode.Continue); spot = new Beam(); tour.Children.Add(spot); tourRoom = new Canvas(); tour.Children.Add(tourRoom); tourCard = new Border(); tourCard.Style = Get<Border>("OptionBox").Style; tourCard.Width = Wide_; tourCard.Padding = new Thickness(22, 20, 22, 18); System.Windows.Media.Effects.DropShadowEffect e = new System.Windows.Media.Effects.DropShadowEffect(); e.BlurRadius = 36; e.ShadowDepth = 10; e.Direction = 270; e.Opacity = .45; tourCard.Effect = e; tourRoom.Children.Add(tourCard); root.Children.Add(tour);
            tourLook = delegate { Aim(true); }; root.LayoutUpdated += tourLook; Window.PreviewKeyDown += TourKeys; Stop(Math.Max(0, Math.Min(lap.Count - 1, at)));
        }
        void TourKeys(object o, KeyEventArgs e) { bool typing = Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is PasswordBox; if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; EndTour(); } else if (!typing && e.Key == System.Windows.Input.Key.Right) { e.Handled = true; Stop(stop_ + 1); } else if (!typing && e.Key == System.Windows.Input.Key.Left && stop_ > 0) { e.Handled = true; Stop(stop_ - 1); } }
        void EndTour()
        {
            if (tour == null) return; Grid root = Get<Grid>("Root"); root.LayoutUpdated -= tourLook; Window.PreviewKeyDown -= TourKeys; Grid old = tour; tour = null; spot = null; bool last = stop_ == lap.Count - 1; lap = null; if (!example) { config.Tour = TourNow; Changed(false); } if (last) Page(Area.First(config, !plainBoard));
            if (!Glide.On) { root.Children.Remove(old); return; } old.IsHitTestVisible = false; old.Opacity = 0; Glide.Run(old, UIElement.OpacityProperty, 1, 0, 0, Glide.Quick, Glide.Soft, delegate { root.Children.Remove(old); });
        }
        void Stop(int n)
        {
            if (tour == null || n < 0) return; if (n >= lap.Count) { EndTour(); return; } int from = stop_; bool forth = n > stop_; stop_ = n; Stop_ s = lap[n]; s.Go(); tour.UpdateLayout(); Get<Grid>("Root").UpdateLayout(); tourAt = s.At == null ? null : s.At();
            StackPanel p = new StackPanel(); tourFace = Face_(n == 0 ? 72 : 40, n == 0 ? Mood.Waiting : Mood.Calm, 9, null); tourFace.Margin = new Thickness(0, 0, 0, 14); p.Children.Add(tourFace);
            StackPanel marks = new StackPanel(); marks.Orientation = Orientation.Horizontal; marks.Margin = new Thickness(0, 0, 0, 14); for (int i = 0; i < lap.Count; i++) { Border m = new Border(); m.Width = i == n ? 26 : 12; m.Height = 4; m.CornerRadius = new CornerRadius(2); m.Margin = new Thickness(0, 0, 5, 0); m.SetResourceReference(Border.BackgroundProperty, i <= n ? "Accent" : "Track"); marks.Children.Add(m); } p.Children.Add(marks);
            TextBlock title = new TextBlock(); title.Text = s.Title; title.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); title.FontSize = n == 0 ? 24 : 19; title.FontWeight = FontWeights.SemiBold; title.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetLiveSetting(title, AutomationLiveSetting.Assertive); p.Children.Add(title); TextBlock text = Small(Tied(s.Text)); text.FontSize = 14; text.LineHeight = 21; text.TextWrapping = TextWrapping.Wrap; text.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(text);
            if (s.Act != null) { Action go = s.Do; Button b = Act(s.Act, delegate { go(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 14, 0, 0); p.Children.Add(b); }
            DockPanel end = new DockPanel(); end.Margin = new Thickness(0, 22, 0, 0); end.LastChildFill = false; bool last = n == lap.Count - 1; Button next = Act(n == 0 ? Lang.T("Começar") : last ? Lang.T("Terminar") : Lang.T("Próximo"), delegate { Stop(stop_ + 1); }); next.Style = (Style)Window.Resources["Primary"]; next.Padding = new Thickness(20, 8, 20, 9); DockPanel.SetDock(next, Dock.Right); end.Children.Add(next); if (n > 0) { Button back = Act(Lang.T("Voltar"), delegate { Stop(stop_ - 1); }); back.Margin = new Thickness(0, 0, 8, 0); DockPanel.SetDock(back, Dock.Right); end.Children.Add(back); } if (!last) { Button skip = Act(n == 0 ? Lang.T("Agora não") : Lang.T("Pular"), EndTour); DockPanel.SetDock(skip, Dock.Left); end.Children.Add(skip); } p.Children.Add(end);
            tourCard.Child = p; AutomationProperties.SetName(tourCard, s.Title); placed = Rect.Empty; Aim(from >= 0); if (from < 0) { Glide.Come(tourCard, 0, 18, 0, 420, 1); /* never see-through: it lies over the words of the page */ DoubleAnimation a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)); a.FillBehavior = FillBehavior.Stop; if (Glide.On) spot.BeginAnimation(UIElement.OpacityProperty, a); } else { int k = 0; foreach (UIElement u in p.Children) Glide.Come((FrameworkElement)u, forth ? 16 : -16, 0, 60 + k++ * 28, 300); }
            if (!example) Window.Dispatcher.BeginInvoke(new Action(delegate { if (tour != null && Window.IsActive) next.Focus(); }), DispatcherPriority.Input);
        }
        Rect placed = Rect.Empty;
        /// The end of the last row that fits, so that the light never cuts a sentence in half.
        static double Whole(FrameworkElement card, Visual root, double most) { Border b = card as Border; StackPanel p = b == null ? null : b.Child as StackPanel; double end = 0; if (p != null) foreach (FrameworkElement e in p.Children) { if (e.ActualHeight <= 0) continue; double low = e.TransformToAncestor(root).Transform(new Point(0, e.ActualHeight)).Y; if (low <= most) end = Math.Max(end, low); } return end < 160 ? most : end; }
        /// Finds the place again whenever the screen changes under it, and puts the words where there is room.
        void Aim(bool slide)
        {
            if (tour == null || tourFace == null || tourCard == null || tourCard.Child == null) return; /* the page of the first stop is still being laid out: there are no words to place yet */ Grid root = Get<Grid>("Root"); double w = root.ActualWidth, h = root.ActualHeight; if (w < 50 || h < 50) return; Rect r = Rect.Empty; if (tourAt != null && (example || tourAt.IsVisible) && tourAt.ActualHeight > 0) try { r = tourAt.TransformToAncestor(root).TransformBounds(new Rect(0, 0, tourAt.ActualWidth, tourAt.ActualHeight)); bool bar = tourAt == Get<Glass>("Bar"); double top = bar ? 4 : 50; r.Inflate(bar ? 4 : 8, bar ? 4 : 8); r = Rect.Intersect(r, new Rect(8, top, w - 16, h - top - 8)); if (!r.IsEmpty && (r.Width < 40 || r.Height < 30)) r = Rect.Empty; } catch (InvalidOperationException) { }
            if (!r.IsEmpty) { r = new Rect(Math.Round(r.X), Math.Round(r.Y), Math.Round(r.Width), Math.Round(r.Height)); }
            tourCard.Measure(new Size(Wide_, double.PositiveInfinity)); const double gap = 13, edge = 16; double tall_ = tourCard.DesiredSize.Height, under = h - edge - tall_ - gap - r.Y; bool beside = !r.IsEmpty && (r.Right + gap + Wide_ + edge <= w || r.X - gap - Wide_ >= edge); if (!r.IsEmpty && !beside && r.Height > under && r.Y - gap - tall_ < edge && under > 120) r.Height = Math.Floor(Whole(tourAt, root, r.Y + under) - r.Y); /* too big to have the words anywhere else: only the start of it is lit */ Rect now = new Rect(r.IsEmpty ? -1 : r.X + r.Width * 10000, r.IsEmpty ? -1 : r.Y + r.Height * 10000, w, h * 10000 + tourCard.DesiredSize.Height); if (now == placed) return; bool fresh = placed.IsEmpty && !slide; placed = now; spot.To(r, slide); tourFace.Watch = r.IsEmpty || PresentationSource.FromVisual(root) == null ? (Point?)null : root.PointToScreen(new Point(r.X + r.Width / 2, r.Y + r.Height / 2)); double cw = Wide_, ch = tourCard.DesiredSize.Height, x, y;
            if (r.IsEmpty) { x = (w - cw) / 2; y = (h - ch) / 2; } else if (r.Bottom + gap + ch + edge <= h) { x = r.X + (r.Width - cw) / 2; y = r.Bottom + gap; } else if (r.Y - gap - ch >= edge) { x = r.X + (r.Width - cw) / 2; y = r.Y - gap - ch; } else if (r.Right + gap + cw + edge <= w) { x = r.Right + gap; y = r.Y + (r.Height - ch) / 2; } else if (r.X - gap - cw >= edge) { x = r.X - gap - cw; y = r.Y + (r.Height - ch) / 2; } else { x = w - cw - edge; y = h - ch - edge; }
            x = Math.Round(Math.Max(edge, Math.Min(w - cw - edge, x))); y = Math.Round(Math.Max(edge, Math.Min(h - ch - edge, y))); if (fresh || double.IsNaN(Canvas.GetLeft(tourCard))) { Canvas.SetLeft(tourCard, x); Canvas.SetTop(tourCard, y); return; } Glide.To(tourCard, Canvas.LeftProperty, x, 1, 420); Glide.To(tourCard, Canvas.TopProperty, y, 1, 420);
        }
        /// A real window, out of the screen and never active, goes through every stop with each choice of parts and in two sizes.
        int Walk(string file) { string at = "o começo"; try { return Walk_(file, delegate(string s) { at = s; }); } catch (Exception e) { System.IO.File.WriteAllText(file, "caiu em " + at + "\r\n" + e); return -1; } }
        int Walk_(string file, Action<string> at)
        {
            Window.WindowStartupLocation = WindowStartupLocation.Manual; Window.Left = -9000; Window.Top = 100; Window.ShowActivated = false; Window.ShowInTaskbar = false; Window.Show(); Action<int> run = delegate(int ms) { DispatcherFrame f = new DispatcherFrame(); DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); };
            List<string> said = new List<string>(); int seen = 0, bad = 0; bool still = Glide.Still; Glide.Still = true; foreach (Size z in new Size[] { new Size(1320, 800), new Size(Window.MinWidth, Window.MinHeight) }) for (int m = 1; m < 1 << Area.All.Length; m++)
            {
                if (z.Width < 1320 && m != 31 && m != 1 && m != 6 && m != 16) continue; Window.Width = z.Width; Window.Height = z.Height; config.Areas = new List<string>(); for (int i = 0; i < Area.All.Length; i++) if ((m >> i & 1) == 1) config.Areas.Add(Area.All[i].Id); string which = string.Join("+", config.Areas.ToArray()); /* with all of them on, the list is no longer kept */ config.Repair(); Tabs_(); Page(Area.First(config, true)); Tour(0); int all = lap.Count;
                for (int n = 0; n < all; n++) { at(which + ", parada " + n + ", passo"); if (n > 0) Stop(n); Window.UpdateLayout(); run(15); at(which + ", parada " + n + (lap == null ? ", sem volta" : "") + (spot == null ? ", sem luz" : "")); Rect card = new Rect(Canvas.GetLeft(tourCard), Canvas.GetTop(tourCard), tourCard.ActualWidth, tourCard.ActualHeight), room = new Rect(0, 0, Get<Grid>("Root").ActualWidth, Get<Grid>("Root").ActualHeight); string why = n > 0 && spot.Hole.IsEmpty ? "sem lugar iluminado" : !room.Contains(card) ? "cartão fora da janela" : n > 0 && card.IntersectsWith(spot.Hole) ? "cartão sobre o que está iluminado" : null; seen++; if (why != null) { bad++; said.Add(z.Width + "x" + z.Height + " " + which + ", " + lap[n].Title + ": " + why); } }
                EndTour(); if (tour != null || Get<Grid>("Root").Children.Contains(tourRoom)) said.Add("não fechou");
            }
            Glide.Still = false; config.Areas = null; Tabs_(); Window.Width = 1320; Window.Height = 800; System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess(); me.Refresh(); double cpu = me.TotalProcessorTime.TotalMilliseconds; System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); Tour(0); for (int n = 1; n < lap.Count; n++) { run(1200); Stop(n); } run(1200); me.Refresh(); double moving = (me.TotalProcessorTime.TotalMilliseconds - cpu) / w.ElapsedMilliseconds * 100 / Environment.ProcessorCount; cpu = me.TotalProcessorTime.TotalMilliseconds; w.Restart(); run(3000); me.Refresh(); said.Add("andando: " + moving.ToString("0.00", Br) + "% do processador; parado: " + ((me.TotalProcessorTime.TotalMilliseconds - cpu) / w.ElapsedMilliseconds * 100 / Environment.ProcessorCount).ToString("0.00", Br) + "%"); EndTour(); run(400);
            said.Insert(0, seen + " paradas, " + bad + " com problema"); System.IO.File.WriteAllLines(file, said.ToArray()); Glide.Still = still; Window.Close(); return bad;
        }
        /// Only when the person opened the window by themselves, and never on top of a problem that is asking for attention.
        void FirstLap() { if (example || config.Tour >= TourNow || link.Page > 0) return; DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(900); t.Tick += delegate { t.Stop(); if (Window.IsVisible && Window.WindowState != WindowState.Minimized && config.Tour < TourNow) Tour(0); }; t.Start(); }
    }
}
