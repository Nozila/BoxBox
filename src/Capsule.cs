using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace BoxBox
{
    /// A line of the last readings, filled underneath, as tall as what it tells: the lowest of them near the floor and the highest near the top.
    public sealed class Wave_ : FrameworkElement
    {
        double[] at = new double[0]; string ink = "Accent"; public void Set(double[] points, string color) { at = points ?? new double[0]; ink = color; InvalidateVisual(); }
        /// Uncovered from left to right.
        public void Fill(int ms) { double w = Width, h = Height; if (!Glide.On || double.IsNaN(w) || double.IsNaN(h)) return; RectangleGeometry g = new RectangleGeometry(new Rect(0, -4, w, h + 8)); RectAnimation a = new RectAnimation(new Rect(0, -4, 0, h + 8), g.Rect, TimeSpan.FromMilliseconds(ms)); a.EasingFunction = new QuinticEase(); a.FillBehavior = FillBehavior.Stop; Clip = g; g.BeginAnimation(RectangleGeometry.RectProperty, a); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; if (at.Length < 2 || w < 10 || h < 10) return; Brush b = TryFindResource(ink) as Brush ?? Brushes.Gray; double low = double.MaxValue, high = double.MinValue; foreach (double v in at) { low = Math.Min(low, v); high = Math.Max(high, v); } double span = Math.Max(high - low, Math.Max(1, Math.Abs(high) * .12)), mid = (high + low) / 2;
            StreamGeometry line = new StreamGeometry(), under = new StreamGeometry(); using (StreamGeometryContext c = line.Open()) using (StreamGeometryContext e = under.Open()) { e.BeginFigure(new Point(0, h), true, true); for (int i = 0; i < at.Length; i++) { Point p = new Point(i * w / (at.Length - 1), h * .5 - (at[i] - mid) / span * h * .72); if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); e.LineTo(p, false, false); } e.LineTo(new Point(w, h), false, false); }
            line.Freeze(); under.Freeze(); d.PushOpacity(.16); d.DrawGeometry(b, null, under); d.Pop(); Pen pen = new Pen(b, 2.4); pen.LineJoin = PenLineJoin.Round; pen.Freeze(); d.DrawGeometry(null, pen, line);
        }
    }
    /// How much of a whole: an open arc, or a closed ring.
    public sealed class Ring_ : FrameworkElement
    {
        static readonly DependencyProperty LevelProperty = DependencyProperty.Register("Level", typeof(double), typeof(Ring_), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        bool open; string ink = "Accent"; public void Set(double share, bool arc, string color) { open = arc; ink = color; BeginAnimation(LevelProperty, null); SetValue(LevelProperty, Math.Max(0, Math.Min(1, share))); InvalidateVisual(); }
        /// Fills from nothing up to where it is.
        public void Fill(int ms) { double to = (double)GetValue(LevelProperty); if (!Glide.On || to <= 0) return; DoubleAnimation a = new DoubleAnimation(0, to, TimeSpan.FromMilliseconds(ms)); a.EasingFunction = new QuinticEase(); a.FillBehavior = FillBehavior.Stop; BeginAnimation(LevelProperty, a); }
        protected override void OnRender(DrawingContext d)
        {
            double thick = open ? 12 : 7, r = Math.Min(ActualWidth, ActualHeight) / 2 - thick / 2 - 1; if (r < 4) return; Point m = new Point(ActualWidth / 2, ActualHeight / 2); Brush b = TryFindResource(ink) as Brush ?? Brushes.Gray, back = TryFindResource("Track") as Brush ?? Brushes.Gray; double from = open ? 135 : -90, all = open ? 270 : 359.9; Action<double, Brush> draw = delegate(double share, Brush with)
            {
                if (share <= 0) return; Func<double, Point> on = delegate(double a) { return new Point(m.X + r * Math.Cos(a * Math.PI / 180), m.Y + r * Math.Sin(a * Math.PI / 180)); }; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(on(from), false, false); c.ArcTo(on(from + all * share), new Size(r, r), 0, all * share > 180, SweepDirection.Clockwise, true, true); } g.Freeze(); Pen p = new Pen(with, thick); p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.Freeze(); d.DrawGeometry(null, p, g);
            }; draw(1, back); draw((double)GetValue(LevelProperty), b);
        }
    }

    /// The way around the window: a capsule of glass over the pages, with a word for each part. A word opens it into tiles, one for each page of the
    /// part, with what is going on there now. The first word is the person's own: the pages they pinned.
    sealed partial class Ui
    {
        internal const int Across = 4; const double Cell_ = 108, Seam_ = 10, Shut__ = 54, Wide__ = 812;
        /// Places the tiles in rows of four, in order, each one in the first hole where it fits: column and row of each. Gives back how many rows.
        internal static int Pack(List<int[]> sizes, List<int[]> at)
        {
            HashSet<int> taken = new HashSet<int>(); int rows = 0; at.Clear(); foreach (int[] s in sizes)
            {
                for (int n = 0; ; n++)
                {
                    int x = n % Across, y = n / Across; bool fits = x + s[0] <= Across; for (int i = 0; i < s[0] && fits; i++) for (int j = 0; j < s[1] && fits; j++) fits = !taken.Contains((y + j) * Across + x + i); if (!fits) continue;
                    for (int i = 0; i < s[0]; i++) for (int j = 0; j < s[1]; j++) taken.Add((y + j) * Across + x + i); at.Add(new int[] { x, y }); rows = Math.Max(rows, y + s[1]); break;
                }
            }
            return rows;
        }
        /// The size of each tile, in columns and rows.
        internal static int[] Size_(string id) { if (Array.IndexOf(new string[] { "now", "talk", "day", "machine" }, id) >= 0) return new int[] { 2, 2 }; if (Array.IndexOf(new string[] { "loads", "friends", "bench", "free", "hud", "#links", "#areas" }, id) >= 0) return new int[] { 1, 1 }; return new int[] { 2, 1 }; }
        /// A download that is going on asks for more room.
        int[] Room_(string id) { return id == "loads" && Down_ != null ? new int[] { 2, 1 } : Size_(id); }
        Loads.Load Down_ { get { return loads == null ? null : loads.Find(delegate(Loads.Load o) { return o.State == "down" && o.Total > 0; }); } }
        /// A tile takes the empty space at its right, so that no part ends in a hole.
        internal static void Widen(List<int[]> sizes, List<int[]> at, int rows)
        {
            HashSet<int> taken = new HashSet<int>(); for (int n = 0; n < at.Count; n++) for (int i = 0; i < sizes[n][0]; i++) for (int j = 0; j < sizes[n][1]; j++) taken.Add((at[n][1] + j) * Across + at[n][0] + i);
            for (int y = 0; y < rows; y++) for (int x = 1; x < Across; x++) { if (taken.Contains(y * Across + x)) continue; for (int k = 0; k < at.Count; k++) if (at[k][1] == y && sizes[k][1] == 1 && at[k][0] + sizes[k][0] == x) { sizes[k][0]++; taken.Add(y * Across + x); break; } }
        }
        internal static readonly Dictionary<string, string> Abouts = new Dictionary<string, string> {
            { "talk", Lang.T("Peça qualquer coisa por texto ou voz.") }, { "tasks", Lang.T("O que ele faz sozinho, com hora marcada.") }, { "mind", Lang.T("O que ele sabe de você. Corrija ou apague.") }, { "now", Lang.T("FPS agora e o que está segurando o jogo.") }, { "games", Lang.T("Os jogos de todas as lojas, com horas e salvos.") }, { "loads", Lang.T("O que está baixando e o que falta atualizar.") }, { "friends", Lang.T("Quem está online e jogando o quê.") }, { "free", Lang.T("Jogos de graça para resgatar hoje.") }, { "alerts", Lang.T("O que precisa de conserto, do mais sério ao menor.") }, { "bench", Lang.T("Meça antes e depois e compare.") }, { "reels", Lang.T("Seus vídeos e fotos de jogo.") }, { "hud", Lang.T("O painel que fica por cima do jogo.") },
            { "machine", Lang.T("Energia, ventoinhas, temperatura e placa.") }, { "controls", Lang.T("Tela, som, perfis e teclas de atalho.") }, { "desk", Lang.T("Teclado, mouse e microfone.") }, { "advice", Lang.T("O que melhorar no seu PC, com ganho e risco.") }, { "memory", Lang.T("As quedas, o calor e o que causou.") }, { "day", Lang.T("Agenda, compras, gastos e notas.") }, { "net", Lang.T("Quem está no seu Wi-Fi e as portas abertas.") }, { "cams", Lang.T("Ver as câmeras e receber aviso.") }, { "#general", Lang.T("Como o Box Box abre, aparece e o idioma.") }, { "#agent", Lang.T("O que ele pode fazer sozinho e onde nunca toca.") }, { "#assist", Lang.T("Quem pensa, a voz e o microfone.") }, { "#links", Lang.T("Celular, casa e mais.") }, { "#areas", Lang.T("Ligue só as partes que você usa.") } };
        /// Other words people use for each page, for the search. They are never shown.
        internal static readonly Dictionary<string, string> Calls = new Dictionary<string, string> {
            { "talk", "chat falar perguntar ia desenhar ask ai draw" }, { "tasks", "rotina meta organizar arquivos agendar lembrar routine goal files schedule" }, { "mind", "lembrar aprender memory remember learn" }, { "now", "fps quadro engasgo travando frame stutter" }, { "games", "steam epic gog xbox salvos conquistas instalar library saves achievements" }, { "loads", "baixar atualizar instalar disco update install disk" }, { "friends", "steam chat online" }, { "free", "epic promocao gratis gift" }, { "alerts", "problema erro conserto problem error fix" }, { "bench", "teste medir comparar test measure" }, { "reels", "gravar video captura clipe foto record clip photo" }, { "hud", "fps painel monitor sobreposicao overlay" },
            { "machine", "ventoinha calor quente undervolt bateria overclock cpu gpu placa processador energia fan heat hot battery power" }, { "controls", "brilho volume som hz ditado atalho perfil brightness sound dictation shortcut profile" }, { "desk", "luz rgb dpi macro logitech redragon teclado mouse microfone keyboard mic light" }, { "advice", "dica memoria peca melhorar tip upgrade" }, { "memory", "tela azul queda travou driver reiniciou crash blue screen" }, { "day", "agenda lembrete lista mercado dinheiro nota receita calendar reminder shopping money note recipe" }, { "net", "wifi roteador internet porta router port network" }, { "cams", "portao vigiar seguranca camera security" }, { "#general", "cor tema idioma iniciar windows atualizacao color theme language start" }, { "#agent", "permissao comprar terminal atalho permission buy" }, { "#assist", "chave gemini modelo voz key model voice" }, { "#links", "celular telefone whatsapp telegram signal sms casa alexa phone home" }, { "#areas", "desligar remover setor turn off remove" } };

        sealed class Leaf_ { public string Id, Name, Tab, Said; public Button Face; public Grid Inside; public bool Tall, Plain; public Button Pin; }
        string part_; bool finding; readonly List<Leaf_> leaves = new List<Leaf_>(); readonly List<Button> ways_ = new List<Button>(); DispatcherTimerSlim renew; int mark_ = -1; Lan leafLan; Cams leafCams; bool peeked;
        Glass Capsule { get { return Get<Glass>("Bar"); } }
        /// Every page there is with the parts in use: page, name and the tab it belongs to.
        List<string[]> All_() { List<string[]> l = new List<string[]>(); foreach (Area.Tab t in Area.Tabs) foreach (string[] p in Area.Open(t, config, !plainBoard)) l.Add(new string[] { p[0], p[1], t.Id }); foreach (string[] p in Under("settings")) l.Add(new string[] { p[0], p[1], "settings" }); return l; }
        /// What the person pinned, or a start for who never did. A page of a part that was turned off keeps its place for when the part comes back.
        List<string> Pins_() { return config.Pins ?? new List<string> { "machine", "games", "talk", "loads", "alerts" }; }
        void Words_()
        {
            StackPanel to = Get<StackPanel>("Nav"); while (to.Children.Count > 1) to.Children.RemoveAt(1); ways_.Clear(); Button mine = Get<Button>("Mine_"); mine.Tag = "mine"; ways_.Add(mine); List<string[]> l = new List<string[]>(); foreach (Area.Tab t in Area.Tabs) if (Area.Open(t, config, !plainBoard).Count > 0) l.Add(new string[] { t.Id, t.Name }); l.Add(new string[] { "settings", Lang.T("Ajustes") });
            foreach (string[] w in l) { string id = w[0]; Button b = new Button(); b.Tag = id; b.Style = (Style)Window.Resources["Word"]; StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; TextBlock t = new TextBlock(); t.Text = w[1]; s.Children.Add(t); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 7; dot.Margin = new Thickness(7, 2, 0, 0); dot.VerticalAlignment = VerticalAlignment.Center; dot.SetResourceReference(Shape.FillProperty, "Accent"); dot.Visibility = Visibility.Collapsed; s.Children.Add(dot); b.Content = s; AutomationProperties.SetName(b, w[1]); b.Click += delegate { Toggle_(id); }; b.MouseEnter += delegate { Over_(b); }; to.Children.Add(b); ways_.Add(b); }
            to.UpdateLayout(); if (part_ == null) { Capsule.BeginAnimation(FrameworkElement.WidthProperty, null); Capsule.Width = Shut_wide; }
        }
        double Shut_wide { get { StackPanel n = Get<StackPanel>("Nav"); n.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Math.Round(n.DesiredSize.Width) + 14; } }
        void Toggle_(string id) { if (part_ == id && !finding) Close_(); else Open_(id); }
        string Lit_ { get { return part_ ?? TabOf(page); } }
        /// A soft shade that goes along with the mouse from word to word.
        void Over_(Button b)
        {
            Border u = Get<Border>("Under_"); TranslateTransform t = (TranslateTransform)u.RenderTransform; if (t.IsFrozen) u.RenderTransform = t = new TranslateTransform(); double x = b.TransformToAncestor(Get<StackPanel>("Nav")).Transform(new Point()).X, w = b.ActualWidth; bool there = u.Opacity > .1; TimeSpan time = TimeSpan.FromMilliseconds(Moves ? 240 : 0); QuinticEase ease = new QuinticEase(); DoubleAnimation go = new DoubleAnimation(x, there ? time : TimeSpan.Zero), grow = new DoubleAnimation(w, there ? time : TimeSpan.Zero); go.EasingFunction = grow.EasingFunction = ease; if (!there) u.Width = w; else if (double.IsNaN(u.Width)) u.Width = u.ActualWidth; t.BeginAnimation(TranslateTransform.XProperty, go); u.BeginAnimation(FrameworkElement.WidthProperty, grow); u.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(Moves ? 120 : 0)));
        }
        /// The white drop behind the chosen word glides to the new one, stretching on the way.
        void Slide(bool moving)
        {
            if (!moving && part_ == null) { Capsule.BeginAnimation(FrameworkElement.WidthProperty, null); Capsule.Width = Shut_wide; } /* the first measure is made before the window has its letters */
            Button to = ways_.Find(delegate(Button b) { return (string)b.Tag == Lit_; }); foreach (Button b in ways_) { if (b == to) b.SetResourceReference(Control.ForegroundProperty, "OnSolid"); else b.ClearValue(Control.ForegroundProperty); if (b != ways_[0]) ((Ellipse)((StackPanel)b.Content).Children[1]).SetResourceReference(Shape.FillProperty, b == to ? "OnSolid" : "Accent"); AutomationProperties.SetItemStatus(b, b == to ? Lang.T("selecionada") : ""); } if (to == null) return;
            StackPanel nav = Get<StackPanel>("Nav"); nav.UpdateLayout(); if (to.ActualWidth < 1) return; double x = to.TransformToAncestor(nav).Transform(new Point()).X, w = to.ActualWidth; Border drop = Get<Border>("Slide"); TranslateTransform t = (TranslateTransform)Window.FindName("SlideAt"); double from = t.X, wide = drop.ActualWidth; t.BeginAnimation(TranslateTransform.XProperty, null); drop.BeginAnimation(FrameworkElement.WidthProperty, null); t.X = x; drop.Width = w; if (!moving || !Moves || wide < 1 || Math.Abs(from - x) < 1 && Math.Abs(wide - w) < 1) return;
            QuinticEase ease = new QuinticEase(); TimeSpan time = TimeSpan.FromMilliseconds(420); DoubleAnimation go = new DoubleAnimation(from, x, time), grow = new DoubleAnimation(wide, w, time); go.EasingFunction = grow.EasingFunction = ease; go.FillBehavior = grow.FillBehavior = FillBehavior.Stop; t.BeginAnimation(TranslateTransform.XProperty, go); drop.BeginAnimation(FrameworkElement.WidthProperty, grow);
        }
        /// Opens on a part, or goes from the one that is open to another.
        internal void Open_(string id)
        {
            string was = part_; if (was == null) { leafLan = null; leafCams = null; Peek_(); } part_ = id; finding = false; TextBox box = Get<TextBox>("Find"); if (box.Text != "") { bool held = loading; loading = true; box.Text = ""; loading = held; } Get<TextBlock>("FindHint").Visibility = Visibility.Visible; List<string> order = ways_.ConvertAll<string>(delegate(Button b) { return (string)b.Tag; }); int side = was == null || was == id ? 0 : Math.Sign(order.IndexOf(id) - order.IndexOf(was));
            List<string[]> all = All_(), l = id == "mine" ? Pins_().ConvertAll<string[]>(delegate(string p) { return all.Find(delegate(string[] x) { return x[0] == p; }); }).FindAll(delegate(string[] x) { return x != null; }) : all.FindAll(delegate(string[] x) { return x[2] == id; }); Lay_(l, false, was == null ? 2 : side); Slide(true); Renew_(true);
        }
        void Close_()
        {
            if (part_ == null) return; part_ = null; finding = false; mark_ = -1; Renew_(false); Grid tiles = Get<Grid>("Tiles"); tiles.IsEnabled = false; Get<TextBox>("Find").Text = ""; if (Keyboard.FocusedElement is DependencyObject && Capsule.IsAncestorOf((DependencyObject)Keyboard.FocusedElement)) Keyboard.ClearFocus(); Grow_(Shut_wide, Shut__, 27); Slide(true); Glass g = Capsule; Action done = delegate { if (part_ != null) return; tiles.Children.Clear(); leaves.Clear(); g.Near = false; g.Beneath = null; Get<FrameworkElement>("Foot").Visibility = Visibility.Collapsed; Get<Border>("Shade").Visibility = Visibility.Collapsed; g.Follow(true); };
            Border shade = Get<Border>("Shade"); if (!Moves) { shade.Opacity = 0; done(); return; } DoubleAnimation out_ = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)); out_.Completed += delegate { done(); }; shade.BeginAnimation(UIElement.OpacityProperty, out_); foreach (Leaf_ x in leaves) x.Face.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(130)));
        }
        void Grow_(double wide, double high, double round)
        {
            Glass g = Capsule; double w = g.ActualWidth > 0 ? g.ActualWidth : g.Width, h = g.ActualHeight > 0 ? g.ActualHeight : g.Height, r = g.Radius; g.BeginAnimation(FrameworkElement.WidthProperty, null); g.BeginAnimation(FrameworkElement.HeightProperty, null); g.BeginAnimation(Glass.RadiusProperty, null); g.Width = wide; g.Height = high; g.Radius = round; if (!Moves) return; TimeSpan time = TimeSpan.FromMilliseconds(460); QuinticEase ease = new QuinticEase(); Action<DependencyProperty, double, double> go = delegate(DependencyProperty p, double from, double to) { if (double.IsNaN(from) || Math.Abs(from - to) < .5) return; DoubleAnimation a = new DoubleAnimation(from, to, time); a.EasingFunction = ease; a.FillBehavior = FillBehavior.Stop; g.BeginAnimation(p, a); }; go(FrameworkElement.WidthProperty, w, wide); go(FrameworkElement.HeightProperty, h, high); go(Glass.RadiusProperty, r, round);
        }
        /// side: 2 coming out of the closed capsule, 1 or -1 from another word, 0 with nothing moving.
        void Lay_(List<string[]> l, bool plain, int side)
        {
            Grid tiles = Get<Grid>("Tiles"); tiles.Children.Clear(); tiles.RowDefinitions.Clear(); leaves.Clear(); mark_ = -1; tiles.IsEnabled = true; if (tiles.ColumnDefinitions.Count == 0) for (int i = 0; i < Across; i++) tiles.ColumnDefinitions.Add(new ColumnDefinition()); List<int[]> sizes = new List<int[]>(), at = new List<int[]>(); int cells = 0;
            foreach (string[] p in l) { int[] s = plain ? new int[] { 2, 1 } : part_ == "mine" && p[0] != "machine" && p[0] != "now" && Size_(p[0])[1] == 2 ? new int[] { 2, 1 } : Room_(p[0]); sizes.Add(s); cells += s[0] * s[1]; Leaf_ x = new Leaf_(); x.Id = p[0]; x.Name = p[1]; x.Tab = p[2]; x.Tall = s[1] == 2; x.Plain = plain; Dress_(x); leaves.Add(x); }
            bool more = part_ == "mine" && !plain && l.Count > 0 && cells % Across != 0; Button add = null; if (more) { sizes.Add(new int[] { Across - cells % Across, 1 }); add = new Button(); add.Style = (Style)Window.Resources["Leaf"]; StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Top; TextBlock t = new TextBlock(); t.Text = Lang.T("Fixar outra"); t.FontSize = 15; t.FontWeight = FontWeights.SemiBold; s.Children.Add(t); TextBlock how = Small(Lang.T("Toque na estrela do que você mais usa.")); how.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(how); add.Content = s; add.Click += delegate { Open_(TabOf(page)); }; }
            int rows = Pack(sizes, at); if (!plain) Widen(sizes, at, rows); for (int i = 0; i < rows; i++) tiles.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Cell_ + Seam_) });
            for (int i = 0; i < sizes.Count; i++) { Button b = i < leaves.Count ? leaves[i].Face : add; Grid.SetColumn(b, at[i][0]); Grid.SetRow(b, at[i][1]); Grid.SetColumnSpan(b, sizes[i][0]); Grid.SetRowSpan(b, sizes[i][1]); b.Margin = new Thickness(Seam_ / 2, 0, Seam_ / 2, Seam_); tiles.Children.Add(b); }
            if (l.Count == 0) { TextBlock none = Small(plain ? Lang.T("Nada com esse nome. Tente outra palavra, ou peça ao agente do seu jeito.") : Lang.T("Nada fixado ainda. Abra uma parte e toque na estrela do que você mais usa.")); none.FontSize = 14.5; none.VerticalAlignment = VerticalAlignment.Center; none.Margin = new Thickness(14, 0, 14, 8); Grid.SetColumnSpan(none, Across); tiles.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) }); tiles.Children.Add(none); }
            double high = l.Count == 0 ? 76 : rows * (Cell_ + Seam_); tiles.Height = high; Get<FrameworkElement>("Foot").Visibility = Visibility.Visible; Glass g = Capsule; g.Near = true; g.Beneath = Get<Grid>("Pages"); Border shade = Get<Border>("Shade"); if (shade.Visibility != Visibility.Visible || shade.Opacity < 1) { shade.Visibility = Visibility.Visible; shade.BeginAnimation(UIElement.OpacityProperty, null); shade.Opacity = 1; if (Moves) { DoubleAnimation a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)); a.FillBehavior = FillBehavior.Stop; shade.BeginAnimation(UIElement.OpacityProperty, a); } }
            double tall = Get<Grid>("Root").ActualHeight, most = Math.Max(300, (tall < 1 ? 800 : tall) - 28), want = 66 + high + 55; Get<ScrollViewer>("TilesAt").MaxHeight = Math.Max(120, most - 126); Grow_(Math.Max(Wide__, Shut_wide), Math.Min(most, want), 30); g.Follow(true); if (!Moves || side == 0) return; int n = 0; foreach (UIElement e in tiles.Children) { FrameworkElement f = e as FrameworkElement; if (f == null) continue; Glide.Come(f, side == 2 ? 0 : side * 44, side == 2 ? -18 : 0, (side == 2 ? 50 : 0) + n++ * (side == 2 ? 24 : 12), 380); }
        }
        void Dress_(Leaf_ x)
        {
            Button b = x.Face = new Button(); b.Style = (Style)Window.Resources["Leaf"]; b.Tag = x.Id; Grid all = new Grid(); StackPanel head = new StackPanel(); head.VerticalAlignment = VerticalAlignment.Top; head.IsHitTestVisible = false; TextBlock name = new TextBlock(); name.Text = x.Name; name.FontSize = 15; name.FontWeight = FontWeights.SemiBold; name.TextTrimming = TextTrimming.CharacterEllipsis; name.Margin = new Thickness(0, 0, 24, 0); DockPanel first = new DockPanel(); string drawn; if (WayGlyphs.TryGetValue(x.Id, out drawn)) { TextBlock g = new TextBlock(); g.Text = drawn; g.Style = (Style)Window.Resources["Glyph"]; g.FontSize = 15; g.Margin = new Thickness(0, 2, 9, 0); g.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); first.Children.Add(g); } first.Children.Add(name); head.Children.Add(first); x.Inside = new Grid(); x.Inside.IsHitTestVisible = false; all.Children.Add(x.Inside); all.Children.Add(head); if (x.Tall || x.Plain) { TextBlock about = Small(Abouts[x.Id]); about.Margin = new Thickness(0, 1, 0, 0); head.Children.Add(about); }
            string id = x.Id; if ((page == "settings" ? "#" + part : page) == id) b.SetResourceReference(Control.BorderBrushProperty, "Text"); b.Click += delegate { To_(id); }; b.MouseMove += delegate { int i = leaves.IndexOf(x); if (finding && mark_ != i) Mark_(i); };
            Button pin = x.Pin = new Button(); pin.Style = (Style)Window.Resources["Pin"]; pin.HorizontalAlignment = HorizontalAlignment.Right; pin.VerticalAlignment = VerticalAlignment.Top; pin.Margin = new Thickness(0, -6, -9, 0); pin.Opacity = 0; Action look = delegate { bool on = Pins_().Contains(id); pin.Content = on ? "\uE735" : "\uE734"; if (on) pin.SetResourceReference(Control.ForegroundProperty, "Accent"); else pin.ClearValue(Control.ForegroundProperty); string say = on ? Lang.T("Tirar de Meus") : Lang.T("Fixar em Meus"); pin.ToolTip = say; AutomationProperties.SetName(pin, say + ": " + x.Name); }; look(); pin.Click += delegate(object o, RoutedEventArgs e) { e.Handled = true; List<string> l = new List<string>(Pins_()); if (!l.Remove(id)) l.Add(id); config.Pins = l; Changed(false); if (part_ == "mine" && !finding) Open_("mine"); else look(); };
            RadialGradientBrush light = null; b.MouseMove += delegate(object o, MouseEventArgs e)
            {
                Border edge = b.Template.FindName("light", b) as Border; if (edge == null) return; if (light == null) { Color c = dark ? Colors.White : Colors.Black; light = new RadialGradientBrush(Color.FromArgb(200, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)); light.MappingMode = BrushMappingMode.Absolute; light.RadiusX = light.RadiusY = 130; edge.BorderBrush = light; } light.Center = light.GradientOrigin = e.GetPosition(edge); if (edge.Opacity < 1) edge.Opacity = 1; /* a thread of light on the edge, where the mouse is nearest */
            }; b.MouseLeave += delegate { Border edge = b.Template.FindName("light", b) as Border; if (edge != null) edge.Opacity = 0; }; b.MouseEnter += delegate { pin.Opacity = 1; }; b.MouseLeave += delegate { if (!pin.IsKeyboardFocused) pin.Opacity = 0; }; pin.GotKeyboardFocus += delegate { pin.Opacity = 1; }; pin.LostKeyboardFocus += delegate { if (!b.IsMouseOver) pin.Opacity = 0; }; all.Children.Add(pin); b.Content = all; Tell_(x);
        }
        void To_(string id) { if (id[0] == '#') { Part(id.Substring(1)); Page("settings"); SettingsTop(); } else Page(id); Close_(); }
        void Mark_(int n) { mark_ = n; for (int i = 0; i < leaves.Count; i++) if (i == n) leaves[i].Face.SetResourceReference(Control.BackgroundProperty, "Chosen"); else leaves[i].Face.ClearValue(Control.BackgroundProperty); }

        // ---- what each tile tells. Nothing is made up: what was not read yet shows what the page is for.
        sealed class Tale { public string Value, Note; public FrameworkElement Art; public string Key; public bool Big, Under, Wide; /* Under: the note is a sentence, and not the unit of the number */ }
        void Tell_(Leaf_ x)
        {
            Tale t = Tale_(x.Id, x.Tall) ?? new Tale(); bool fresh = x.Said == null; string now = t.Value + "|" + t.Note + "|" + t.Key; if (x.Said == now) return; x.Said = now; x.Inside.Children.Clear(); if (t.Art != null) { t.Art.HorizontalAlignment = t.Wide ? HorizontalAlignment.Stretch : HorizontalAlignment.Right; t.Art.VerticalAlignment = VerticalAlignment.Bottom; x.Inside.Children.Add(t.Art); if (fresh) { Ring_ r = t.Art as Ring_; Wave_ w = t.Art as Wave_; if (r != null) r.Fill(800); if (w != null) w.Fill(700); } }
            bool unit = !x.Tall && !t.Under && !string.IsNullOrEmpty(t.Value) && !string.IsNullOrEmpty(t.Note); if (t.Value == null && t.Note == null && !x.Tall && !x.Plain) t.Note = Abouts[x.Id]; StackPanel low = new StackPanel(); low.VerticalAlignment = VerticalAlignment.Bottom; low.HorizontalAlignment = HorizontalAlignment.Left; low.Margin = new Thickness(0, 0, t.Art == null || t.Wide ? 0 : t.Art.Width + 10, 0); if (t.Value != null) { TextBlock v = new TextBlock(); v.Text = t.Value; v.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); v.FontWeight = FontWeights.SemiBold; v.FontSize = t.Big ? 60 : 24; v.LineHeight = t.Big ? 62 : 28; v.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; v.TextWrapping = TextWrapping.NoWrap; v.TextTrimming = TextTrimming.CharacterEllipsis; if (unit) { v.Text = ""; v.Inlines.Add(new System.Windows.Documents.Run(t.Value)); System.Windows.Documents.Run u = new System.Windows.Documents.Run("  " + t.Note); u.FontSize = 13; u.FontWeight = FontWeights.Normal; u.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "SoftText"); v.Inlines.Add(u); } low.Children.Add(v); }
            if (t.Note != null && !unit) { TextBlock n = Small(t.Note); n.MaxHeight = x.Tall ? 57 : t.Value == null ? 38 : 19; n.TextTrimming = TextTrimming.CharacterEllipsis; low.Children.Add(n); } x.Inside.Children.Add(low); AutomationProperties.SetName(x.Face, x.Name + (t.Value == null ? "" : ": " + t.Value) + (t.Note == null ? "" : ". " + t.Note));
        }
        static Tale Say_(string value, string note, FrameworkElement art, string key) { Tale t = new Tale(); t.Value = value; t.Note = note; t.Art = art; t.Key = key; return t; }
        static FrameworkElement Sized_(FrameworkElement e, double w, double h, Thickness m) { e.Width = w; e.Height = h; e.Margin = m; return e; }
        Tale Tale_(string id, bool tall)
        {
            Stats s = last; bool playing = s.Game != null; switch (id)
            {
                case "now":
                    if (!playing) { string key = Latest; GameInfo g; return Say_(null, key != null && book.Games.TryGetValue(key, out g) && g != null && g.Name != null ? Lang.T("Nenhum jogo aberto. O último foi ") + g.Name + "." : Lang.T("Nenhum jogo aberto"), null, key); }
                    double[] fps = Array.ConvertAll<int, double>(s.Usual ?? new int[0], delegate(int u) { return u > 0 ? 10000.0 / u : 0; }); Wave_ line = null; if (fps.Length > 1) { line = new Wave_(); line.Set(fps, "Accent"); Sized_(line, tall ? 200 : 180, tall ? 110 : 56, new Thickness(0, 0, -16, -13)); } Tale live = Say_(s.Fps > 0 ? s.Fps.ToString("0") + (tall ? "" : " FPS") : "–", tall ? s.Name == null ? "FPS" : "FPS, " + s.Name : null, line, fps.Length == 0 ? "" : fps[fps.Length - 1].ToString("0") + fps.Length); live.Big = tall; return live;
                case "machine":
                    if (s.CpuTemp <= 0) return Say_(null, Lang.T("Sem leitura de temperatura agora."), null, "");
                    if (tall) { Ring_ d = new Ring_(); d.Set(s.CpuTemp / 105, true, s.CpuHot ? "Hot" : "Accent"); Tale hot = Say_(s.CpuTemp.ToString("0") + "°", Lang.T("Processador"), Sized_(d, 158, 158, new Thickness(0, 0, -2, -18)), s.CpuTemp.ToString("0") + s.CpuHot); hot.Big = true; return hot; }
                    int[] heat = s.Past != null && s.Past.Length > 4 ? s.Past[4] : null; Wave_ warm = null; if (heat != null && heat.Length > 1) { warm = new Wave_(); warm.Set(Array.ConvertAll<int, double>(heat, delegate(int v) { return v; }), "Cpu"); Sized_(warm, 190, 56, new Thickness(0, 0, -16, -13)); } return Say_(s.CpuTemp.ToString("0") + "°", null, warm, heat == null ? "" : heat.Length.ToString());
                case "games": return Shelf_();
                case "loads":
                    if (loads == null) return null; Loads.Load down = Down_; if (down != null) { StackPanel bar = new StackPanel(); DockPanel over = new DockPanel(); over.Margin = new Thickness(0, 0, 0, 8); string eta = Loads.Eta(down.Left, loadRate); TextBlock left = Small((eta == null ? "" : Lang.T("faltam ") + eta + "  ")); left.VerticalAlignment = VerticalAlignment.Bottom; TextBlock pc = new TextBlock(); pc.Text = Math.Floor(down.Part * 100) + "%"; pc.FontSize = 20; pc.FontWeight = FontWeights.SemiBold; DockPanel.SetDock(pc, Dock.Right); over.Children.Add(pc); DockPanel.SetDock(left, Dock.Right); over.Children.Add(left); TextBlock who = Small(down.Name); who.TextWrapping = TextWrapping.NoWrap; who.TextTrimming = TextTrimming.CharacterEllipsis; who.VerticalAlignment = VerticalAlignment.Bottom; over.Children.Add(who); bar.Children.Add(over); Meter m = new Meter(); m.Height = 14; m.Set(down.Part, "Accent"); bar.Children.Add(m); Tale going = Say_(null, "", bar, down.Name + pc.Text + eta); going.Wide = true; return going; } int old = loads.FindAll(delegate(Loads.Load o) { return o.State == "old" || o.State == "broken"; }).Count; return old == 0 ? Say_(loads.Count == 0 ? null : Lang.T("Em dia"), loads.Count == 0 ? Lang.T("Nenhum jogo instalado.") : null, null, "") : Say_(old.ToString(), Lang.T("para atualizar"), null, "");
                case "alerts": { string n = Going_("alerts"); if (n == null) return Say_(Lang.T("Tudo certo"), null, null, ""); List<Finding> open = Pending(null).FindAll(delegate(Finding f) { return !ledger.Quiet.Contains(Quoted(f)); }); Tale warn = Say_(n, open.Count == 0 ? n == "1" ? Lang.T("aviso para ver") : Lang.T("avisos para ver") : open[0].Title, null, ""); warn.Under = open.Count > 0; return warn; }
                case "friends": if (pals == null || pals.List == null) return null; { int on = pals.List.FindAll(delegate(Pals.One o) { return o.State != "off"; }).Count; return Say_(on.ToString(), Lang.T("online"), null, ""); }
                case "free": { Gifts g = gifts ?? (example ? SampleGifts() : gifts = Gifts.Read(Folder)); if (Store.Time(g.Time) == DateTime.MinValue) return null; int left = g.Now(Moment_).FindAll(delegate(Freebie o) { return !g.Took.Contains(o.Id); }).Count; return left == 0 ? Say_(null, Lang.T("Nada novo para resgatar."), null, "") : Say_(left.ToString(), Lang.T("para resgatar"), null, ""); }
                case "bench": return Bars_();
                case "hud": return Say_(new string[] { Lang.T("Desligado"), Lang.T("Só o FPS"), Lang.T("Inteligente"), Lang.T("Completo") }[Math.Max(0, Math.Min(3, config.Overlay))], null, null, "");
                case "controls":
                    {
                        if (lightNow < 0 && volumeNow < 0) return Say_(null, null, null, ""); StackPanel two = new StackPanel(); two.Orientation = Orientation.Horizontal; Action<string, int> bar = delegate(string of, int v)
                        {
                            if (v < 0) return; StackPanel one = new StackPanel(); one.Width = 160; one.Margin = new Thickness(0, 0, 24, 0); DockPanel head = new DockPanel(); TextBlock pc = new TextBlock(); pc.Text = v + "%"; pc.FontWeight = FontWeights.SemiBold; DockPanel.SetDock(pc, Dock.Right); head.Children.Add(pc); head.Children.Add(Small(of)); one.Children.Add(head); Meter m = new Meter(); m.Height = 6; m.Margin = new Thickness(0, 7, 0, 2); m.Set(v / 100.0, "Text"); one.Children.Add(m); two.Children.Add(one);
                        }; bar(Lang.T("Brilho"), lightNow); bar("Volume", volumeNow); Tale t = Say_(null, "", two, lightNow + "," + volumeNow); t.Wide = true; return t;
                    }
                case "advice":
                    {
                        if (rig == null || checks == null) return null; string at = bookStamp + "|" + checks.Count + Moment_.ToString("ddHH"); if (at != tipsAt) { tipsAt = at; tips = Sommelier.Make(rig, book, config, checks, last.Ready, Moment_).Tips.FindAll(delegate(Tip x) { return x.Kind != "good" && x.Kind != "wait"; }); }
                        if (tips.Count == 0) return Say_(null, Lang.T("Nada para mudar agora"), null, ""); Tale t = Say_(tips.Count.ToString(), tips[0].Title, null, ""); t.Under = true; return t;
                    }
                case "reels":
                    {
                        if (reels == null) return null; if (reels.Count == 0) return Say_(null, null, null, ""); StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; int n = 0, seen = 0; foreach (Reel_ r in reels) { if (n == 2) break; Border b = new Border(); b.Width = 88; b.Height = 50; b.CornerRadius = new CornerRadius(10); b.Margin = new Thickness(8, 0, 0, 0); System.Windows.Media.Imaging.BitmapSource i; if (reelPics.TryGetValue(r.File, out i)) { ImageBrush u = new ImageBrush(i); u.Stretch = Stretch.UniformToFill; b.Background = u; seen++; } else b.SetResourceReference(Border.BackgroundProperty, "Track"); row.Children.Add(b); n++; }
                        return Say_(reels.Count.ToString(), reels.Count == 1 ? Lang.T("vídeo ou foto") : Lang.T("vídeos e fotos"), Sized_(row, n * 96, 50, new Thickness(0)), n + "," + seen + reels[0].File);
                    }
                case "desk": return plainBoard || !config.Has("keys") ? Say_(null, null, null, "") : Say_(null, null, Keys_(), "");
                case "memory": { DateTime since = Moment_.AddDays(-7); int fell = book.Failures.FindAll(delegate(Failure f) { return f.When >= since && f.When <= Moment_; }).Count; int[] days = new int[7]; foreach (Failure f in book.Failures) { int d = (Moment_.Date - f.When.Date).Days; if (d >= 0 && d < 7) days[6 - d]++; } return Say_(fell == 0 ? Lang.T("Nenhuma queda") : fell.ToString(), fell == 0 ? Lang.T("em 7 dias") : fell == 1 ? Lang.T("queda em 7 dias") : Lang.T("quedas em 7 dias"), Days_(days), string.Join(",", Array.ConvertAll<int, string>(days, delegate(int d) { return d.ToString(); }))); }
                case "talk": return Chat_(tall);
                case "tasks": { int n = diary.Chores == null ? 0 : diary.Chores.Count; return n == 0 ? Say_(null, null, null, "") : Say_(n.ToString(), n == 1 ? Lang.T("tarefa marcada") : Lang.T("tarefas marcadas"), null, ""); }
                case "mind": { int n = diary.Memories.Count; return n == 0 ? Say_(null, null, null, "") : Say_(n.ToString(), n == 1 ? Lang.T("coisa que ele sabe") : Lang.T("coisas que ele sabe"), null, ""); }
                case "day": return Today_(tall);
                case "net": { Lan w = example ? lan ?? SampleLan() : leafLan; return w == null || w.All.Count == 0 ? Say_(null, null, null, "") : Say_(w.All.Count.ToString(), w.All.Count == 1 ? Lang.T("aparelho conhecido") : Lang.T("aparelhos conhecidos"), null, ""); }
                case "cams": { Cams c = example ? cams ?? SampleCams() : leafCams; return c == null || c.All.Count == 0 ? Say_(null, null, null, "") : Say_(c.All.Count.ToString(), c.All.Count == 1 ? Lang.T("câmera") : Lang.T("câmeras"), null, ""); }
                case "#areas": { int on = 0, all = 0; foreach (Area a in Area.All) if (a.Id != "keys" || !plainBoard) { all++; if (config.Has(a.Id)) on++; } return Say_(on + Lang.T(" de ") + all, null, null, ""); }
                case "#general": return Say_(dark ? Lang.T("Tema escuro") : Lang.T("Tema claro"), null, null, "");
                default: return Say_(null, null, null, "");
            }
        }
        /// The games played last, by their own drawings.
        Tale Shelf_()
        {
            List<string> keys = new List<string>(); foreach (Session q in book.Sessions) if (q.Id != null && !keys.Contains(q.Id) && book.Games.ContainsKey(q.Id)) { keys.Add(q.Id); if (keys.Count == 3) break; } int all = Math.Max(titles.Count, onDisk.Count); StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; foreach (string k in keys)
            {
                ImageSource pic = Art.Icon(k, book.Games[k], example ? null : System.IO.Path.Combine(Folder, "icones")); Border b = new Border(); b.Width = b.Height = 46; b.CornerRadius = new CornerRadius(12); b.Margin = new Thickness(8, 0, 0, 0); if (pic != null) { ImageBrush i = new ImageBrush(pic); i.Stretch = Stretch.UniformToFill; b.Background = i; } else { b.SetResourceReference(Border.BackgroundProperty, "Track"); TextBlock t = new TextBlock(); string n = book.Games[k].Name ?? "?"; t.Text = n.Substring(0, 1).ToUpper(); t.FontSize = 20; t.FontWeight = FontWeights.SemiBold; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; b.Child = t; } row.Children.Add(b);
            }
            return Say_(all == 0 ? null : all.ToString(), all == 0 ? keys.Count > 0 ? "" : null : all == 1 ? Lang.T("jogo") : Lang.T("jogos"), keys.Count == 0 ? null : Sized_(row, keys.Count * 54, 46, new Thickness(0)), string.Join(",", keys.ToArray()));
        }
        /// The last tests, the newest in light.
        Tale Bars_()
        {
            List<Test> l = book.Tests.FindAll(delegate(Test t) { return t.Sum != null && t.Sum.Fps > 0; }); if (l.Count == 0) return null; if (l.Count > 5) l = l.GetRange(0, 5); l.Reverse(); double top = 0; foreach (Test t in l) top = Math.Max(top, t.Sum.Fps); StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; string key = ""; for (int i = 0; i < l.Count; i++) { Border b = new Border(); b.Width = 11; b.Height = Math.Max(6, 46 * l[i].Sum.Fps / top); b.CornerRadius = new CornerRadius(4); b.Margin = new Thickness(5, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Bottom; b.SetResourceReference(Border.BackgroundProperty, i == l.Count - 1 ? "Text" : "Track"); row.Children.Add(b); key += l[i].Sum.Fps.ToString("0") + ","; }
            return Say_(l[l.Count - 1].Sum.Fps.ToString("0"), "FPS", Sized_(row, l.Count * 16, 46, new Thickness(0)), key);
        }
        /// One small bar for each of the last seven days, today at the end. A day with nothing is a dot on the floor.
        FrameworkElement Days_(int[] days)
        {
            int top = 1; foreach (int d in days) top = Math.Max(top, d); StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; for (int i = 0; i < days.Length; i++) { Border b = new Border(); b.Width = 9; b.Height = days[i] == 0 ? 5 : 12 + 32.0 * days[i] / top; b.CornerRadius = new CornerRadius(4); b.Margin = new Thickness(6, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Bottom; b.SetResourceReference(Border.BackgroundProperty, days[i] == 0 ? "Track" : i == days.Length - 1 ? "Text" : "SoftText"); row.Children.Add(b); } return Sized_(row, days.Length * 15, 46, new Thickness(0));
        }
        /// The keyboard as it is lit now: the brushes are the ones the lights move.
        FrameworkElement Keys_()
        {
            StackPanel all = new StackPanel(); for (int r = 0; r < 3; r++) { StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(r * 4, 0, 0, 4); for (int i = 0; i < 9; i++) { Border k = new Border(); k.Width = k.Height = 15; k.CornerRadius = new CornerRadius(4); k.Margin = new Thickness(0, 0, 4, 0); k.SetResourceReference(Border.BackgroundProperty, "Track"); Border lit = new Border(); lit.CornerRadius = new CornerRadius(4); lit.Background = glow[i / 3]; k.Child = lit; row.Children.Add(k); } all.Children.Add(row); } return Sized_(all, 182, 58, new Thickness(0, 0, -4, -3));
        }
        /// The last thing asked and the last answer.
        Tale Chat_(bool tall)
        {
            Line mine = diary.Talk.FindLast(delegate(Line x) { return x.Mine && !string.IsNullOrEmpty(x.Text); }), his = diary.Talk.FindLast(delegate(Line x) { return !x.Mine && !string.IsNullOrEmpty(x.Text); }); if (mine == null || his == null) return Say_(null, null, null, ""); string ask = Spot.Short(mine.Text.Replace('\n', ' '), 60), say = Spot.Short(his.Text.Replace('\n', ' '), 90); if (!tall) return Say_(null, say, null, "");
            StackPanel two = new StackPanel(); Action<string, bool> bubble = delegate(string t, bool me) { Border b = new Border(); b.CornerRadius = me ? new CornerRadius(16, 16, 5, 16) : new CornerRadius(16, 16, 16, 5); b.Padding = new Thickness(13, 7, 13, 8); b.Margin = new Thickness(me ? 40 : 0, me ? 0 : 7, me ? 0 : 40, 0); b.HorizontalAlignment = me ? HorizontalAlignment.Right : HorizontalAlignment.Left; b.SetResourceReference(Border.BackgroundProperty, me ? "Solid" : "Chosen"); TextBlock w = new TextBlock(); w.Text = t; w.FontSize = 13; w.TextWrapping = TextWrapping.Wrap; w.MaxHeight = 36; w.TextTrimming = TextTrimming.CharacterEllipsis; if (me) w.SetResourceReference(TextBlock.ForegroundProperty, "OnSolid"); b.Child = w; two.Children.Add(b); }; bubble(ask, true); bubble(say, false); return Say_(null, "", Sized_(two, 340, double.NaN, new Thickness(0)), ask + say);
        }
        /// The day of the month and what is still to come.
        Tale Today_(bool tall)
        {
            DateTime now = Moment_; List<KeyValuePair<DateTime, string>> l = new List<KeyValuePair<DateTime, string>>(); foreach (Event e in diary.Events) { DateTime t = Store.Time(e.At); if (t >= now && t < now.Date.AddDays(7)) l.Add(new KeyValuePair<DateTime, string>(t, e.Title)); } foreach (Alarm a in diary.Marks) { DateTime t = Store.Time(a.At); if (t >= now && t < now.Date.AddDays(7)) l.Add(new KeyValuePair<DateTime, string>(t, a.Text)); } l.Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return a.Key.CompareTo(b.Key); }); if (l.Count > 3) l = l.GetRange(0, 3); string key = now.Day.ToString(); StackPanel to = new StackPanel(); foreach (KeyValuePair<DateTime, string> x in l)
            {
                Border b = new Border(); b.CornerRadius = new CornerRadius(10); b.Padding = new Thickness(11, 5, 11, 6); b.Margin = new Thickness(0, 5, 0, 0); b.SetResourceReference(Border.BackgroundProperty, "Chosen"); DockPanel d = new DockPanel(); TextBlock h = new TextBlock(); h.Text = x.Key.Date == now.Date ? x.Key.ToString("HH:mm") : x.Key.ToString("ddd", Lang.Culture).TrimEnd('.'); h.Width = 44; h.FontSize = 13; h.FontWeight = FontWeights.SemiBold; d.Children.Add(h); TextBlock w = new TextBlock(); w.Text = x.Value ?? ""; w.FontSize = 13; w.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(w); b.Child = d; to.Children.Add(b); key += x.Key.Ticks + x.Value;
            }
            if (!tall) return l.Count == 0 ? Say_(now.Day.ToString(), Lang.T("Nada marcado"), null, key) : Say_(l[0].Key.Date == now.Date ? l[0].Key.ToString("HH:mm") : l[0].Key.ToString("ddd", Lang.Culture).TrimEnd('.'), l[0].Value, null, key); Tale t_ = Say_(now.Day.ToString(), l.Count == 0 ? Lang.T("Nada marcado para os próximos dias.") : null, l.Count == 0 ? null : Sized_(to, 212, double.NaN, new Thickness(0)), key); t_.Big = true; return t_;
        }

        /// Reads, away from the window, what only its own page used to read: opening the capsule must not wait for any of it.
        List<Tip> tips = new List<Tip>(); string tipsAt;
        /// The first pictures of the gallery, small.
        void Frames_() { for (int i = 0; reels != null && i < reels.Count && i < 2; i++) { string f = reels[i].File; if (reelPics.ContainsKey(f)) continue; ThreadPool.QueueUserWorkItem(delegate { System.Windows.Media.Imaging.BitmapSource b = Thumb_.Of(f, 428, 240); if (b != null) Window.Dispatcher.BeginInvoke(new Action(delegate { reelPics[f] = b; })); }); } }
        void Peek_()
        {
            Sense(); if (example) { if (reels == null) reels = SampleReels(); if (rig == null) rig = SampleRig(); if (checks == null) checks = new List<Check>(); }
            else
            {
                if (checks == null) LookAround(); if (reels != null) Frames_(); else if (!readingReels) { readingReels = true; string home = T.Home; ThreadPool.QueueUserWorkItem(delegate { List<Reel_> l = Reels.All(home); Window.Dispatcher.BeginInvoke(new Action(delegate { readingReels = false; reels = l; Frames_(); })); }); }
                if (rig == null && !rigged) { rigged = true; ThreadPool.QueueUserWorkItem(delegate { BoxBox.Rig found; try { found = BoxBox.Rig.Here(); } catch (Exception) { found = new BoxBox.Rig(); } Window.Dispatcher.BeginInvoke(new Action(delegate { rig = found; shownAdvice = null; if (page == "advice") Advice_(); })); }); }
            }
            if (example) { if (loads == null) loads = SampleLoads(); if (pals == null) pals = SamplePals(); return; } bool stores = loads == null && !peeked; peeked = true; ThreadPool.QueueUserWorkItem(delegate
            {
                List<Loads.Load> l = null; Lan w = null; Cams c = null; try { if (stores) { double r; l = Loads.All(out r, false); } w = Lan.Now; c = Cams.Now; } catch (System.IO.IOException) { } catch (UnauthorizedAccessException) { } catch (InvalidOperationException) { } Window.Dispatcher.BeginInvoke(new Action(delegate { if (l != null && loads == null) loads = l; leafLan = w; leafCams = c; if (part_ != null && !finding) foreach (Leaf_ x in leaves) Tell_(x); }));
            });
        }
        void Renew_(bool on) { if (example) return; if (renew == null) renew = new DispatcherTimerSlim(1000, delegate { if (part_ == null || finding || !Window.IsVisible || Window.WindowState == WindowState.Minimized) return; foreach (Leaf_ x in leaves) Tell_(x); }); renew.Run(on); }
        sealed class DispatcherTimerSlim { readonly System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(); public DispatcherTimerSlim(int ms, Action a) { t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { a(); }; } public void Run(bool on) { if (on) t.Start(); else t.Stop(); } }

        /// The pages whose name, purpose or other names have these words, the closest first.
        internal static List<string[]> Seek_(string text, List<string[]> all)
        {
            Func<string, string> flat = delegate(string s) { return Talk.Plain(s ?? "").Replace("-", ""); }; string q = flat(text).Trim(); if (q == "") return new List<string[]>(); Func<string, bool> starts = delegate(string s) { return (" " + System.Text.RegularExpressions.Regex.Replace(s, "[^a-z0-9]+", " ")).Contains(" " + q); }; List<KeyValuePair<int, string[]>> l = new List<KeyValuePair<int, string[]>>(); for (int i = 0; i < all.Count; i++) { string[] p = all[i]; string name = flat(p[1]), calls, about; Calls.TryGetValue(p[0], out calls); Abouts.TryGetValue(p[0], out about); int n = name.StartsWith(q) ? 0 : starts(name) ? 1 : starts(flat(calls)) ? 2 : starts(flat(about)) ? 3 : q.Length > 2 && name.Contains(q) ? 4 : 9; if (n < 9) l.Add(new KeyValuePair<int, string[]>(n * 100 + i, p)); }
            l.Sort(delegate(KeyValuePair<int, string[]> a, KeyValuePair<int, string[]> b) { return a.Key.CompareTo(b.Key); }); if (l.Count > 6) l = l.GetRange(0, 6); return l.ConvertAll<string[]>(delegate(KeyValuePair<int, string[]> x) { return x.Value; });
        }
        void Find_()
        {
            TextBox box = Get<TextBox>("Find"); Get<TextBlock>("FindHint").Visibility = Get<StackPanel>("FindKeys").Visibility = If(box.Text == ""); if (loading || part_ == null) return; if (box.Text.Trim() == "") { if (finding) Open_(part_); return; } finding = true; Lay_(Seek_(box.Text, All_()), true, 0); if (leaves.Count > 0) Mark_(0);
        }
        void WireCapsule()
        {
            Window.SizeChanged += delegate { if (part_ != null && !finding) Open_(part_); }; Button mine_ = Get<Button>("Mine_"); mine_.Click += delegate { Toggle_("mine"); }; mine_.MouseEnter += delegate { Over_(mine_); }; Get<StackPanel>("Nav").MouseLeave += delegate { Get<Border>("Under_").BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(Moves ? 180 : 0))); }; Get<Border>("Shade").MouseLeftButtonDown += delegate { Close_(); }; TextBox box = Get<TextBox>("Find"); box.MaxLength = 60; box.TextChanged += delegate { Find_(); };
            box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter && finding && mark_ >= 0 && mark_ < leaves.Count) { e.Handled = true; To_(leaves[mark_].Id); } else if (finding && leaves.Count > 0 && (e.Key == System.Windows.Input.Key.Down || e.Key == System.Windows.Input.Key.Up)) { e.Handled = true; Mark_((mark_ + (e.Key == System.Windows.Input.Key.Down ? 1 : leaves.Count - 1)) % leaves.Count); } };
            Window.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (tour != null) return; if (e.Key == System.Windows.Input.Key.K && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; if (part_ == null) Open_("mine"); box.Focus(); } else if (e.Key == System.Windows.Input.Key.Escape && part_ != null && !legendOpen && !cupOpen) { e.Handled = true; Close_(); } };
        }
    }
}
