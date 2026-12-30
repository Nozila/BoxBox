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
        public void Fill() { double w = Width, h = Height; if (!Glide.On || double.IsNaN(w) || double.IsNaN(h)) return; Glide.Uncover(this, new Rect(0, -4, w, h + 8)); }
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
        bool open; string ink = "Accent"; public void Set(double share, bool arc, string color) { open = arc; ink = color; Glide.Halt(this, LevelProperty); SetValue(LevelProperty, Math.Max(0, Math.Min(1, share))); InvalidateVisual(); }
        /// Goes from where it was to where it is.
        bool told; /// The first one is simply there.
        public void To(double share, bool arc, string color) { double from = (double)GetValue(LevelProperty); Set(share, arc, color); double to = (double)GetValue(LevelProperty); bool first = !told; told = true; if (first || !Glide.Watched || Math.Abs(from - to) < .002) return; Glide.Run(this, LevelProperty, from, to, 0, Glide.Long, Glide.Swift, null); }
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
        internal const int Across = 4; const double Seam_ = 8, Tops_ = 48, Rims_ = 30, Shut__ = 54; /* what the edges and the first line of a tile take from it */
        /// Places the tiles in rows, in order, each one in the first hole where it fits: column and row of each. Gives back how many rows.
        internal static int Pack(List<int[]> sizes, List<int[]> at, int cols = Across)
        {
            HashSet<int> taken = new HashSet<int>(); int rows = 0; at.Clear(); foreach (int[] s in sizes)
            {
                for (int n = 0; ; n++)
                {
                    int x = n % cols, y = n / cols; bool fits = x + s[0] <= cols; for (int i = 0; i < s[0] && fits; i++) for (int j = 0; j < s[1] && fits; j++) fits = !taken.Contains((y + j) * cols + x + i); if (!fits) continue;
                    for (int i = 0; i < s[0]; i++) for (int j = 0; j < s[1]; j++) taken.Add((y + j) * cols + x + i); at.Add(new int[] { x, y }); rows = Math.Max(rows, y + s[1]); break;
                }
            }
            return rows;
        }
        /// The size of each tile, in columns and rows.
        internal static int[] Size_(string id) { if (Array.IndexOf(new string[] { "now", "talk", "day", "machine" }, id) >= 0) return new int[] { 2, 2 }; if (Array.IndexOf(new string[] { "bench", "hud" }, id) >= 0) return new int[] { 1, 1 }; return new int[] { 2, 1 }; }
        /// How many columns: as many as the window takes with room to read, and among those the one that leaves the fewest holes.
        internal static int Cols_(double window, int cells) { int most = window >= 1000 ? 6 : window >= 620 ? 4 : 2, best = most, least = int.MaxValue; for (int c = most; c >= 2; c -= 2) { if (c < most && (c < 4 || cells < 1)) break; int left = cells % c == 0 ? 0 : c - cells % c; if (left < least) { least = left; best = c; } } return best; }
        /// How wide the open capsule is, and how tall a row, for a window of this size.
        internal static double Room_(double window) { return window < Drawn_ ? window - 16 : Math.Min(window - 280, 1180); } /* never half under the buttons of the window */
        internal static double Row_(double window, int rows) { return Math.Max(112, Math.Min(122, Math.Floor((window - 28 - 131) / Math.Max(1, rows)))) - Seam_; }
        Loads.Load Down_ { get { return loads == null ? null : loads.Find(delegate(Loads.Load o) { return o.State == "down" && o.Total > 0; }); } }
        /// The tiles of a row share the empty space at its end, so that no part ends in a hole.
        internal static void Widen(List<int[]> sizes, List<int[]> at, int rows, int cols = Across)
        {
            int[,] who = new int[cols, Math.Max(1, rows)]; for (int x = 0; x < cols; x++) for (int y = 0; y < rows; y++) who[x, y] = -1; for (int n = 0; n < at.Count; n++) for (int i = 0; i < sizes[n][0]; i++) for (int j = 0; j < sizes[n][1]; j++) who[at[n][0] + i, at[n][1] + j] = n;
            for (int y = 0; y < rows; y++)
            {
                int end = cols; while (end > 0 && who[end - 1, y] < 0) end--; int free = cols - end; if (free == 0 || end == 0) continue; List<int> row = new List<int>(); int from = end; while (from > 0 && who[from - 1, y] >= 0 && sizes[who[from - 1, y]][1] == 1) { row.Insert(0, who[from - 1, y]); from = at[row[0]][0]; }
                if (row.Count == 0) { int n = who[end - 1, y]; bool all = at[n][1] == y; for (int j = y; j < y + sizes[n][1] && all; j++) for (int x = end; x < cols; x++) all &= who[x, j] < 0; if (all) { sizes[n][0] += free; for (int j = y; j < y + sizes[n][1]; j++) for (int x = end; x < cols; x++) who[x, j] = n; } continue; }
                while (free > 0) { int least = 0; for (int i = 1; i < row.Count; i++) if (sizes[row[i]][0] < sizes[row[least]][0]) least = i; sizes[row[least]][0]++; free--; } foreach (int n in row) { at[n][0] = from; for (int i = 0; i < sizes[n][0]; i++) who[from + i, y] = n; from += sizes[n][0]; }
            }
        }
        internal static readonly Dictionary<string, string> Abouts = new Dictionary<string, string> {
            { "talk", Lang.T("Peça qualquer coisa por texto ou voz.") }, { "tasks", Lang.T("O que ele faz sozinho, com hora marcada.") }, { "mind", Lang.T("O que ele sabe de você. Corrija ou apague.") }, { "trial", Lang.T("Veja o agente sendo medido, passo a passo.") }, { "now", Lang.T("FPS agora e o que está segurando o jogo.") }, { "games", Lang.T("Os jogos de todas as lojas, com horas e salvos.") }, { "loads", Lang.T("O que está baixando e o que falta atualizar.") }, { "friends", Lang.T("Quem está online e jogando o quê.") }, { "free", Lang.T("Jogos de graça para resgatar hoje.") }, { "alerts", Lang.T("O que precisa de conserto, do mais sério ao menor.") }, { "bench", Lang.T("Meça antes e depois e compare.") }, { "reels", Lang.T("Seus vídeos e fotos de jogo.") }, { "hud", Lang.T("O painel que fica por cima do jogo.") },
            { "machine", Lang.T("Energia, ventoinhas, temperatura e placa.") }, { "controls", Lang.T("Tela, som, perfis e teclas de atalho.") }, { "desk", Lang.T("Teclado, mouse e microfone.") }, { "advice", Lang.T("O que melhorar no seu PC, com ganho e risco.") }, { "memory", Lang.T("As quedas, o calor e o que causou.") }, { "day", Lang.T("Agenda, compras, gastos e notas.") }, { "net", Lang.T("Quem está no seu Wi-Fi e as portas abertas.") }, { "cams", Lang.T("Ver as câmeras e receber aviso.") }, { "#general", Lang.T("Como o Box Box abre, e o idioma.") }, { "#agent", Lang.T("O que ele pode fazer sozinho e onde nunca toca.") }, { "#assist", Lang.T("Quem pensa, a voz e o microfone.") }, { "#links", Lang.T("Celular, casa e mais.") }, { "#areas", Lang.T("Ligue só as partes que você usa.") } };
        /// Other words people use for each page, for the search. They are never shown.
        internal static readonly Dictionary<string, string> Calls = new Dictionary<string, string> {
            { "talk", "chat falar perguntar ia desenhar ask ai draw" }, { "tasks", "rotina meta organizar arquivos agendar lembrar routine goal files schedule" }, { "mind", "lembrar aprender memory remember learn" }, { "trial", "medicao laboratorio assistir gravacao agente watch lab replay agent" }, { "now", "fps quadro engasgo travando frame stutter" }, { "games", "steam epic gog xbox salvos conquistas instalar library saves achievements" }, { "loads", "baixar atualizar instalar disco update install disk" }, { "friends", "steam chat online" }, { "free", "epic promocao gratis gift" }, { "alerts", "problema erro conserto problem error fix" }, { "bench", "teste medir comparar test measure" }, { "reels", "gravar video captura clipe foto record clip photo" }, { "hud", "fps painel monitor sobreposicao overlay" },
            { "machine", "ventoinha calor quente undervolt bateria overclock cpu gpu placa processador energia fan heat hot battery power" }, { "controls", "brilho volume som hz ditado atalho perfil brightness sound dictation shortcut profile" }, { "desk", "luz rgb dpi macro logitech redragon teclado mouse microfone keyboard mic light" }, { "advice", "dica memoria peca melhorar tip upgrade" }, { "memory", "tela azul queda travou driver reiniciou crash blue screen" }, { "day", "agenda lembrete lista mercado dinheiro nota receita calendar reminder shopping money note recipe" }, { "net", "wifi roteador internet porta router port network" }, { "cams", "portao vigiar seguranca camera security" }, { "#general", "cor tema idioma iniciar windows atualizacao color theme language start" }, { "#agent", "permissao comprar terminal atalho permission buy" }, { "#assist", "chave gemini modelo voz key model voice" }, { "#links", "celular telefone whatsapp telegram signal sms casa alexa phone home" }, { "#areas", "desligar remover setor turn off remove" } };

        /// A piece taken from what is on the screen to be used in a new drawing, and where it was.
        struct Lent_ { public FrameworkElement What; public Panel From; public int At; }
        sealed class Leaf_ { public readonly List<Lent_> Lent = new List<Lent_>(); public string Id, Name, Tab, Said, Count; public Button Face; public Grid Cell, Inside; public bool Tall, Plain, Live; public double Broad, High; public Button Pin; public TextBlock Beside; public FrameworkElement Pulse; public readonly Dictionary<string, FrameworkElement> Kept = new Dictionary<string, FrameworkElement>(); }
        string part_; bool finding; readonly List<Leaf_> leaves = new List<Leaf_>(); readonly List<Button> ways_ = new List<Button>(); DispatcherTimerSlim renew; int mark_ = -1; Lan leafLan; Cams leafCams; bool peeked;
        Glass Capsule { get { return Get<Glass>("Bar"); } }
        /// Every page there is with the parts in use: page, name and the tab it belongs to.
        List<string[]> All_() { List<string[]> l = new List<string[]>(); foreach (Area.Tab t in Area.Tabs) foreach (string[] p in Area.Open(t, config, !plainBoard)) l.Add(new string[] { p[0], p[1], t.Id }); foreach (string[] p in Under("settings")) l.Add(new string[] { p[0], p[1], "settings" }); return l; }
        /// What the person pinned, or a start for who never did. A page of a part that was turned off keeps its place for when the part comes back.
        List<string> Pins_() { return config.Pins ?? new List<string> { "machine", "games", "talk", "loads", "alerts" }; }
        void Words_()
        {
            StackPanel to = Get<StackPanel>("Nav"); while (to.Children.Count > 1) to.Children.RemoveAt(1); Get<StackPanel>("Inked").Children.Clear(); ways_.Clear(); Button mine = Get<Button>("Mine_"); mine.Tag = "mine"; ways_.Add(mine); List<string[]> l = new List<string[]>(); foreach (Area.Tab t in Area.Tabs) if (Area.Open(t, config, !plainBoard).Count > 0) l.Add(new string[] { t.Id, t.Name }); l.Add(new string[] { "settings", Lang.T("Ajustes") });
            foreach (string[] w in l) { string id = w[0]; Button b = new Button(); b.Tag = id; b.Style = (Style)Window.Resources["Word"]; StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; TextBlock t = new TextBlock(); t.Text = w[1]; s.Children.Add(t); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 7; dot.Margin = new Thickness(7, 2, 0, 0); dot.VerticalAlignment = VerticalAlignment.Center; dot.SetResourceReference(Shape.FillProperty, "Accent"); dot.Visibility = Visibility.Collapsed; s.Children.Add(dot); TextBlock many = new TextBlock(); many.FontSize = 12.5; many.Opacity = .65; many.Margin = new Thickness(6, 1, 0, 0); many.VerticalAlignment = VerticalAlignment.Center; many.Visibility = Visibility.Collapsed; s.Children.Add(many); b.Content = s; AutomationProperties.SetName(b, w[1]); b.Click += delegate { Toggle_(id); }; b.MouseEnter += delegate { Over_(b); }; b.SizeChanged += delegate { Settle_(); }; to.Children.Add(b); ways_.Add(b); }
            foreach (Button b in ways_) Get<StackPanel>("Inked").Children.Add(Copy__(b)); to.UpdateLayout(); if (part_ == null) { Glide.Halt(Capsule, FrameworkElement.WidthProperty); Capsule.Width = Shut_wide; }
        }
        /// The same word in the ink that reads over the white drop. It is only seen where the drop is, so each word can be read at every moment of the way.
        static FrameworkElement Copy__(Button b)
        {
            Border f = new Border(); f.Padding = b.Padding; f.SetBinding(FrameworkElement.WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = b }); StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.HorizontalAlignment = HorizontalAlignment.Left; s.VerticalAlignment = VerticalAlignment.Center; foreach (UIElement u in ((StackPanel)b.Content).Children)
            {
                FrameworkElement o = (FrameworkElement)u, n; TextBlock t = u as TextBlock; if (t != null) { TextBlock x = new TextBlock(); if (t.ReadLocalValue(TextBlock.FontSizeProperty) != DependencyProperty.UnsetValue) x.FontSize = t.FontSize; if (t.ReadLocalValue(TextBlock.FontFamilyProperty) != DependencyProperty.UnsetValue) x.FontFamily = t.FontFamily; /* the star is a letter that only the font of the icons has */ x.TextAlignment = t.TextAlignment; x.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text") { Source = t }); x.SetResourceReference(TextBlock.ForegroundProperty, "OnSolid"); n = x; } else if (u is Ellipse) { Ellipse x = new Ellipse(); x.SetResourceReference(Shape.FillProperty, "OnSolid"); n = x; } else n = new Rectangle { Fill = new VisualBrush(u) { Stretch = Stretch.None } };
                if (t == null) { n.Width = o.Width; n.Height = o.Height; } n.Margin = o.Margin; n.VerticalAlignment = o.VerticalAlignment; n.Opacity = o.Opacity; n.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("Visibility") { Source = o }); s.Children.Add(n);
            }
            f.Child = s; return f;
        }
        /// With the menu open, each word tells how many pages are inside it.
        void Counts_() { List<string[]> all = All_(); foreach (Button b in ways_) { StackPanel s = b.Content as StackPanel; if (b == ways_[0] || s == null) continue; string id = (string)b.Tag; int n = all.FindAll(delegate(string[] x) { return x[2] == id; }).Count; TextBlock t = (TextBlock)s.Children[2]; t.Text = n.ToString(); t.Visibility = If(part_ != null && n > 1); } }
        double Shut_wide { get { Counts_(); StackPanel n = Get<StackPanel>("Nav"); n.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Math.Round(n.DesiredSize.Width) + 14; } }
        void Toggle_(string id) { if (part_ == id && !finding) Close_(); else Open_(id); }
        string Lit_ { get { return part_ ?? TabOf(page); } }
        /// A soft shade that goes along with the mouse from word to word.
        void Over_(Button b)
        {
            Border u = Get<Border>("Under_"); TranslateTransform t = (TranslateTransform)u.RenderTransform; if (t.IsFrozen) u.RenderTransform = t = new TranslateTransform(); double x = b.TransformToAncestor(Get<StackPanel>("Nav")).Transform(new Point()).X, w = b.ActualWidth; bool there = u.Opacity > .1; double from = t.X, wide = u.ActualWidth, seen = u.Opacity; Glide.Halt(t, TranslateTransform.XProperty); Glide.Halt(u, FrameworkElement.WidthProperty); Glide.Halt(u, UIElement.OpacityProperty); t.X = x; u.Width = w; u.Opacity = 1; if (!Moves) return; if (there && Math.Abs(from - x) > 1) Glide.Run(t, TranslateTransform.XProperty, from, x, 0, Glide.Calm, Glide.Swift, null); if (there && Math.Abs(wide - w) > 1) Glide.Run(u, FrameworkElement.WidthProperty, wide, w, 0, Glide.Calm, Glide.Swift, null); if (seen < 1) Glide.Run(u, UIElement.OpacityProperty, seen, 1, 0, Glide.Touch, Glide.Soft, null);
        }
        bool settling_;
        /// A word that gets or loses its dot pushes the ones after it: the drop goes along, and the menu keeps the same space on the two sides.
        void Settle_()
        {
            if (settling_) return; settling_ = true; Window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, (Action)delegate { settling_ = false; if (part_ == null && !Capsule.HasAnimatedProperties) Capsule.Width = Shut_wide; Slide(true); });
        }
        /// The white drop behind the chosen word glides to the new one, stretching on the way.
        void Slide(bool moving)
        {
            if (!moving && part_ == null) { Glide.Halt(Capsule, FrameworkElement.WidthProperty); Capsule.Width = Shut_wide; } /* the first measure is made before the window has its letters */
            Button to = ways_.Find(delegate(Button b) { return (string)b.Tag == Lit_; }); foreach (Button b in ways_) { AutomationProperties.SetItemStatus(b, b == to ? Lang.T("selecionada") : ""); } if (to == null) return;
            StackPanel nav = Get<StackPanel>("Nav"); nav.UpdateLayout(); if (to.ActualWidth < 1) return; double x = to.TransformToAncestor(nav).Transform(new Point()).X, w = to.ActualWidth; Border drop = Get<Border>("Slide"); TranslateTransform t = (TranslateTransform)Window.FindName("SlideAt"); double from = t.X, wide = drop.ActualWidth; Glide.Halt(t, TranslateTransform.XProperty); Glide.Halt(drop, FrameworkElement.WidthProperty); t.X = x; drop.Width = w; StackPanel inked = Get<StackPanel>("Inked"); RectangleGeometry hole = new RectangleGeometry(new Rect(x, 0, w, nav.ActualHeight), 20, 20); inked.Clip = hole; if (!moving || !Moves || wide < 1 || Math.Abs(from - x) < 1 && Math.Abs(wide - w) < 1) return;
            Glide.Run(t, TranslateTransform.XProperty, from, x, 0, Glide.Long, Glide.Swift, null); Glide.Run(drop, FrameworkElement.WidthProperty, wide, w, 0, Glide.Long, Glide.Swift, null); RectAnimation cut = new RectAnimation(new Rect(from, 0, wide, nav.ActualHeight), hole.Rect, TimeSpan.FromMilliseconds(Glide.Long)); cut.EasingFunction = Glide.Swift; cut.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(cut, 60); hole.BeginAnimation(RectangleGeometry.RectProperty, cut);
        }
        /// Opens on a part, or goes from the one that is open to another.
        internal void Open_(string id)
        {
            if (!pulling) Film_(); string was = part_; if (was == null) { leafLan = null; leafCams = null; Peek_(); } part_ = id; finding = false; TextBox box = Get<TextBox>("Find"); if (box.Text != "") { bool held = loading; loading = true; box.Text = ""; loading = held; } Get<TextBlock>("FindHint").Visibility = Visibility.Visible; List<string> order = ways_.ConvertAll<string>(delegate(Button b) { return (string)b.Tag; }); int side = was == null || was == id ? 0 : Math.Sign(order.IndexOf(id) - order.IndexOf(was));
            List<string[]> all = All_(), l = id == "mine" ? Pins_().ConvertAll<string[]>(delegate(string p) { return all.Find(delegate(string[] x) { return x[0] == p; }); }).FindAll(delegate(string[] x) { return x != null; }) : all.FindAll(delegate(string[] x) { return x[2] == id; }); Get<TextBlock>("FindHint").Text = Lang.T("Procurar entre as ") + all.Count + Lang.T(" páginas e os ajustes"); Counts_(); Lay_(l, false, was == null ? 2 : side); Slide(true); Renew_(true);
        }
        void Close_()
        {
            if (part_ == null) return; part_ = null; finding = false; mark_ = -1; Renew_(false); Grid tiles = Get<Grid>("Tiles"); tiles.IsEnabled = false; Get<TextBox>("Find").Text = ""; if (Keyboard.FocusedElement is DependencyObject && Capsule.IsAncestorOf((DependencyObject)Keyboard.FocusedElement)) Keyboard.ClearFocus(); Room__(0, 0); Grow_(Shut_wide, Shut__, 27); Slide(true); Glass g = Capsule; Action done = delegate { if (part_ != null) return; tiles.Children.Clear(); leaves.Clear(); g.Near = false; g.Beneath = null; Get<FrameworkElement>("Foot").Visibility = Visibility.Collapsed; Get<Border>("Shade").Visibility = Visibility.Collapsed; g.Follow(true); };
            Border shade = Get<Border>("Shade"); double lit = shade.Opacity; Glide.Halt(shade, UIElement.OpacityProperty); shade.Opacity = 0; if (!Moves) { done(); return; } Glide.Run(shade, UIElement.OpacityProperty, lit, 0, 0, Glide.Calm, Glide.Soft, done); foreach (Leaf_ x in leaves) { double had = x.Cell.Opacity; Glide.Halt(x.Cell, UIElement.OpacityProperty); x.Cell.Opacity = 0; Glide.Run(x.Cell, UIElement.OpacityProperty, had, 0, 0, Glide.Quick, Glide.Soft, null); }
        }
        bool fades_; /// While there is more below, the last tile that shows melts away instead of being cut by the search.
        static void Fade_(ScrollViewer v)
        {
            double h = v.ActualHeight; if (h < 60 || v.ScrollableHeight - v.VerticalOffset < 2) { v.OpacityMask = null; return; } LinearGradientBrush b = new LinearGradientBrush(); b.MappingMode = BrushMappingMode.Absolute; b.StartPoint = new Point(0, h - 34); b.EndPoint = new Point(0, h); b.GradientStops.Add(new GradientStop(Colors.Black, 0)); b.GradientStops.Add(new GradientStop(Colors.Transparent, 1)); b.Freeze(); v.OpacityMask = b;
        }
        /// The room of the tiles goes from one height to the other in the same time and curve as the panel around it, so the search under them goes along with its edge.
        void Room__(double from, double to)
        {
            ScrollViewer v = Get<ScrollViewer>("TilesAt"); Glide.Halt(v, FrameworkElement.HeightProperty); v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; growing_ = false; if (!Moves || pulling || from < 1 || Math.Abs(from - to) < 1) return; growing_ = true; v.OpacityMask = null; v.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; Glide.Run(v, FrameworkElement.HeightProperty, from, to, 0, Glide.Most, Glide.Swift, delegate { growing_ = false; v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; Fade_(v); });
        }
        bool growing_;
        void Grow_(double wide, double high, double round)
        {
            Glass g = Capsule; double w = g.ActualWidth > 0 ? g.ActualWidth : g.Width, h = g.ActualHeight > 0 ? g.ActualHeight : g.Height, r = g.Radius; Glide.Halt(g, FrameworkElement.WidthProperty); Glide.Halt(g, FrameworkElement.HeightProperty); Glide.Halt(g, Glass.RadiusProperty); g.Width = wide; g.Height = high; g.Radius = round; if (!Moves || pulling) return; Action<DependencyProperty, double, double> go = delegate(DependencyProperty p, double from, double to) { if (!double.IsNaN(from) && Math.Abs(from - to) >= .5) Glide.Run(g, p, from, to, 0, Glide.Most, Glide.Swift, null); }; go(FrameworkElement.WidthProperty, w, wide); go(FrameworkElement.HeightProperty, h, high); go(Glass.RadiusProperty, r, round);
        }
        /// side: 2 coming out of the closed capsule, 1 or -1 from another word, 0 with nothing moving.
        void Lay_(List<string[]> l, bool plain, int side)
        {
            Grid root = Get<Grid>("Root"); double window = root.ActualWidth < 1 ? 1320 : root.ActualWidth, tall = root.ActualHeight < 1 ? 800 : root.ActualHeight; Dictionary<string, Rect> stood = new Dictionary<string, Rect>(); Dictionary<string, Leaf_> had = new Dictionary<string, Leaf_>(); if (side == 0) foreach (Leaf_ o in leaves) if (o.Cell.ActualWidth > 0) { had[o.Id] = o; stood[o.Id] = new Rect(o.Cell.TranslatePoint(new Point(), Get<Grid>("Tiles")), new Size(o.Cell.ActualWidth, o.Cell.ActualHeight)); }
            ScrollViewer roll = Get<ScrollViewer>("TilesAt"); double stoodHigh = roll.ActualHeight, rolled = roll.VerticalOffset; Grid tiles = Get<Grid>("Tiles"); Image ghost = Moves && !pulling && (side == 1 || side == -1) ? Ghost_(tiles) : null; tiles.Children.Clear(); tiles.RowDefinitions.Clear(); tiles.ColumnDefinitions.Clear(); leaves.Clear(); mark_ = -1; tiles.IsEnabled = true; List<int[]> sizes = new List<int[]>(), at = new List<int[]>(); int cells = 0;
            foreach (string[] p in l) { int[] s = plain || part_ == "mine" && p[0] != "machine" && p[0] != "now" && Size_(p[0])[1] == 2 ? new int[] { 2, 1 } : Size_(p[0]); sizes.Add(s); cells += s[0] * s[1]; }
            int cols = Cols_(window, cells); bool more = part_ == "mine" && !plain && l.Count > 0 && cells % cols != 0; if (more) sizes.Add(new int[] { Math.Min(2, cols - cells % cols), 1 }); int rows = Pack(sizes, at, cols); Widen(sizes, at, rows, cols); double broad = Room_(window), cell = (broad - 24) / cols, high_ = Row_(tall, rows); for (int i = 0; i < cols; i++) tiles.ColumnDefinitions.Add(new ColumnDefinition()); for (int i = 0; i < rows; i++) tiles.RowDefinitions.Add(new RowDefinition { Height = new GridLength(high_ + Seam_) });
            for (int i = 0; i < l.Count; i++) { string[] p = l[i]; Leaf_ x = new Leaf_(), o; x.Id = p[0]; x.Name = p[1]; x.Tab = p[2]; x.Tall = sizes[i][1] == 2; x.Plain = plain; x.Broad = sizes[i][0] * cell - Seam_ - Rims_; x.High = sizes[i][1] * (high_ + Seam_) - Seam_ - Tops_; if (had.TryGetValue(x.Id, out o)) foreach (KeyValuePair<string, FrameworkElement> k in o.Kept) x.Kept[k.Key] = k.Value; Dress_(x); leaves.Add(x); }
            Button add = null; if (more) { add = new Button(); add.Style = (Style)Window.Resources["Leaf"]; StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Top; TextBlock t = new TextBlock(); t.Text = Lang.T("Mais um favorito"); t.FontSize = 15; t.FontWeight = FontWeights.SemiBold; s.Children.Add(t); TextBlock how = Small(Lang.T("Toque na estrela do que você mais usa.")); how.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(how); add.Content = s; add.Click += delegate { Open_(TabOf(page)); }; }
            for (int i = 0; i < sizes.Count; i++) { FrameworkElement b = i < leaves.Count ? (FrameworkElement)leaves[i].Cell : add; Grid.SetColumn(b, at[i][0]); Grid.SetRow(b, at[i][1]); Grid.SetColumnSpan(b, sizes[i][0]); Grid.SetRowSpan(b, sizes[i][1]); b.Margin = new Thickness(Seam_ / 2, 0, Seam_ / 2, Seam_); tiles.Children.Add(b); }
            if (l.Count == 0) { TextBlock none = Small(plain ? Lang.T("Nada com esse nome. Tente outra palavra, ou peça ao agente do seu jeito.") : Lang.T("Nenhum favorito ainda. Abra uma parte e toque na estrela do que você mais usa.")); none.FontSize = 14.5; none.VerticalAlignment = VerticalAlignment.Center; none.Margin = new Thickness(14, 0, 14, 8); Grid.SetColumnSpan(none, cols); tiles.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) }); tiles.Children.Add(none); }
            double high = l.Count == 0 ? 76 : rows * (high_ + Seam_); tiles.Height = high; Get<StackPanel>("Deck").Width = broad - 24; Get<FrameworkElement>("Foot").Visibility = Visibility.Visible; Glass g = Capsule; g.Near = true; g.Beneath = Get<Grid>("Pages"); Border shade = Get<Border>("Shade"); if (shade.Visibility != Visibility.Visible || shade.Opacity < 1) { double lit = shade.Visibility == Visibility.Visible ? shade.Opacity : 0; shade.Visibility = Visibility.Visible; Glide.Halt(shade, UIElement.OpacityProperty); shade.Opacity = 1; if (Moves) Glide.Run(shade, UIElement.OpacityProperty, lit, 1, 0, Glide.Long, Glide.Soft, null); }
            double most = Math.Max(300, tall - 28), want = 66 + high + 55; roll.MaxHeight = Math.Max(120, most - 126); if (!fades_) { fades_ = true; roll.ScrollChanged += delegate { if (!growing_) Fade_(roll); }; } Grow_(broad, Math.Min(most, want), 30); Room__(side == 2 ? 0 : stoodHigh, Math.Min(high, roll.MaxHeight)); g.Follow(true); if (!Moves || pulling) return;
            if (side == 0) { tiles.UpdateLayout(); foreach (Leaf_ x in leaves) { Rect r; if (!stood.TryGetValue(x.Id, out r)) { if (stood.Count > 0) Glide.Come(x.Cell, 0, Glide.Step, 60, Glide.Long); continue; } Point now = x.Cell.TranslatePoint(new Point(), tiles); Slip_(x.Cell, r.X - now.X, r.Y - now.Y); } return; }
            if (ghost != null) roll.ScrollToTop(); int n = 0; foreach (UIElement e in tiles.Children) { FrameworkElement f = e as FrameworkElement; if (f == null) continue; Glide.Come(f, side == 2 ? 0 : side * Glide.Far, side == 2 ? -Glide.Step : 0, side == 2 ? 48 + Math.Min(n, 3) * Glide.Gap : (ghost == null ? 0 : Glide.Touch) + Math.Min(n, 8) * 12, side == 2 ? Glide.Long : Glide.Calm); n++; }
            /* the old ones are gone when the new ones begin to be seen: never words over words. A canvas, because a shorter part would cut the picture */
            if (ghost != null) { Canvas under = new Canvas(); under.IsHitTestVisible = false; Grid.SetColumnSpan(under, Math.Max(1, cols)); Grid.SetRowSpan(under, Math.Max(1, tiles.RowDefinitions.Count)); Canvas.SetTop(ghost, -rolled); under.Children.Add(ghost); tiles.Children.Insert(0, under); under.Opacity = 0; Glide.Run(under, UIElement.OpacityProperty, 1, 0, 0, Glide.Touch, Going__, delegate { tiles.Children.Remove(under); }); }
        }
        static readonly IEasingFunction Going__ = new CubicEase { EasingMode = EasingMode.EaseIn }; /* it can be read almost to the end, and then it is gone */
        /// A picture of what was there, that leaves before the new one comes in: without it the panel stays empty for an instant.
        static Image Ghost_(Grid tiles)
        {
            double w = tiles.ActualWidth, h = tiles.ActualHeight; if (w < 1 || h < 1 || w > 4000 || h > 4000) return null; try { Matrix m = PresentationSource.FromVisual(tiles) == null ? Matrix.Identity : PresentationSource.FromVisual(tiles).CompositionTarget.TransformToDevice; DrawingVisual v = new DrawingVisual(); using (DrawingContext c = v.RenderOpen()) c.DrawRectangle(new VisualBrush(tiles) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h)); System.Windows.Media.Imaging.RenderTargetBitmap b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(w * m.M11), (int)Math.Ceiling(h * m.M22), 96 * m.M11, 96 * m.M22, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); Image i = new Image(); i.Source = b; i.Width = w; i.Height = h; i.Stretch = Stretch.Fill; i.HorizontalAlignment = HorizontalAlignment.Left; i.VerticalAlignment = VerticalAlignment.Top; i.IsHitTestVisible = false; i.Focusable = false; return i; } catch (Exception e) { if (e is OutOfMemoryException || e is System.Runtime.InteropServices.COMException || e is InvalidOperationException) return null; throw; }
        }
        bool pulling; /* the window is being resized: everything is simply in its new place */
        /// Glides from where it stood, without fading: it is the same thing in another place.
        static void Slip_(FrameworkElement e, double x, double y) { Glide.Slip(e, x, y); }
        void Dress_(Leaf_ x)
        {
            Button b = x.Face = new Button(); b.Style = (Style)Window.Resources["Leaf"]; b.Tag = x.Id; Grid all = x.Cell = new Grid(); all.Children.Add(b); Grid over = new Grid(); over.Margin = new Thickness(Rims_ / 2, 10, Rims_ / 2, 12); over.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); over.RowDefinitions.Add(new RowDefinition()); all.Children.Add(over);
            DockPanel first = new DockPanel(); first.IsHitTestVisible = false; first.Margin = new Thickness(0, 0, 30, 0); string drawn; if (x.Id != "?" && WayGlyphs.TryGetValue(x.Id, out drawn)) { TextBlock g = new TextBlock(); g.Text = drawn; g.Style = (Style)Window.Resources["Glyph"]; g.FontSize = 15; g.Margin = new Thickness(0, 2, 9, 0); g.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); first.Children.Add(g); }
            TextBlock name = new TextBlock(); name.Text = x.Name; name.FontSize = 14.5; name.FontWeight = FontWeights.SemiBold; name.TextTrimming = TextTrimming.CharacterEllipsis; x.Pulse = Dot_("Accent"); x.Pulse.Margin = new Thickness(8, 3, 0, 0); x.Pulse.VerticalAlignment = VerticalAlignment.Center; x.Pulse.Visibility = Visibility.Collapsed; x.Beside = Brief_(""); x.Beside.Margin = new Thickness(9, 2, 0, 0); name.MaxWidth = Math.Max(60, x.Broad - 54); first.Children.Add(name); first.Children.Add(x.Pulse); first.Children.Add(x.Beside); over.Children.Add(first); x.Inside = new Grid(); x.Inside.Margin = new Thickness(0, 6, 0, 0); Grid.SetRow(x.Inside, 1); over.Children.Add(x.Inside);
            string id = x.Id; if ((page == "settings" ? "#" + part : page) == id) b.SetResourceReference(Control.BorderBrushProperty, "Text"); b.Click += delegate { To_(id); }; b.MouseMove += delegate { int i = leaves.IndexOf(x); if (finding && mark_ != i) Mark_(i); };
            Button pin = x.Pin = new Button(); pin.Style = (Style)Window.Resources["Pin"]; pin.VerticalAlignment = VerticalAlignment.Center; pin.Opacity = 0;
            /* the arrow is always there: a tile that already tells a lot must still say that there is a page behind it */ Border way = new Border(); way.Height = way.MinWidth = 24; way.CornerRadius = new CornerRadius(12); way.VerticalAlignment = VerticalAlignment.Center; way.IsHitTestVisible = false; way.SetResourceReference(Border.BackgroundProperty, "Chosen"); StackPanel into = new StackPanel(); into.Orientation = Orientation.Horizontal; into.HorizontalAlignment = HorizontalAlignment.Center; TextBlock open = new TextBlock(); open.Text = Lang.T("Abrir"); open.FontSize = 12.5; open.FontWeight = FontWeights.SemiBold; open.Margin = new Thickness(11, 2, 5, 0); open.Visibility = Visibility.Collapsed; TextBlock arrow = new TextBlock(); arrow.Text = "\uE76C"; arrow.Style = (Style)Window.Resources["Glyph"]; arrow.FontSize = 10; arrow.VerticalAlignment = VerticalAlignment.Center; into.Children.Add(open); into.Children.Add(arrow); way.Child = into;
            StackPanel ends = new StackPanel(); ends.Orientation = Orientation.Horizontal; ends.HorizontalAlignment = HorizontalAlignment.Right; ends.VerticalAlignment = VerticalAlignment.Top; ends.Margin = new Thickness(0, 6, 9, 0); if (id != "?") ends.Children.Add(pin); ends.Children.Add(way);
            Action<bool> near = delegate(bool on) { bool word = on && x.Broad >= 230; open.Visibility = If(word); arrow.Margin = new Thickness(0, 0, word ? 9 : 0, 0); x.Beside.Opacity = on ? 0 : 1; way.SetResourceReference(Border.BackgroundProperty, on ? "Solid" : "Chosen"); foreach (TextBlock t in new TextBlock[] { open, arrow }) if (on) t.SetResourceReference(TextBlock.ForegroundProperty, "OnSolid"); else t.ClearValue(TextBlock.ForegroundProperty); if (on && word && Moves) Glide.Come(open, 5, 0, 0, 180); }; Action look = delegate { bool on = Pins_().Contains(id); pin.Content = on ? "\uE735" : "\uE734"; if (on) pin.SetResourceReference(Control.ForegroundProperty, "Accent"); else pin.ClearValue(Control.ForegroundProperty); string say = on ? Lang.T("Tirar dos favoritos") : Lang.T("Pôr nos favoritos"); pin.ToolTip = say; AutomationProperties.SetName(pin, say + ": " + x.Name); }; look(); pin.Click += delegate(object o, RoutedEventArgs e) { e.Handled = true; List<string> l = new List<string>(Pins_()); if (!l.Remove(id)) l.Add(id); config.Pins = l; Changed(false); if (part_ == "mine" && !finding) Open_("mine"); else look(); };
            RadialGradientBrush light = null; b.MouseMove += delegate(object o, MouseEventArgs e)
            {
                Border edge = b.Template.FindName("light", b) as Border; if (edge == null) return; if (light == null) { Color c = dark ? Colors.White : Colors.Black; light = new RadialGradientBrush(Color.FromArgb(200, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)); light.MappingMode = BrushMappingMode.Absolute; light.RadiusX = light.RadiusY = 130; edge.BorderBrush = light; } light.Center = light.GradientOrigin = e.GetPosition(edge); if (edge.Opacity < 1) edge.Opacity = 1; /* a thread of light on the edge, where the mouse is nearest */
            }; b.MouseLeave += delegate { Border edge = b.Template.FindName("light", b) as Border; if (edge != null) edge.Opacity = 0; }; b.GotKeyboardFocus += delegate { near(true); }; b.LostKeyboardFocus += delegate { if (!all.IsMouseOver) near(false); }; all.MouseEnter += delegate { pin.Opacity = 1; near(true); }; all.MouseLeave += delegate { if (!b.IsKeyboardFocused) near(false); if (!pin.IsKeyboardFocused) pin.Opacity = 0; }; pin.GotKeyboardFocus += delegate { pin.Opacity = 1; }; pin.LostKeyboardFocus += delegate { if (!all.IsMouseOver) pin.Opacity = 0; }; all.Children.Add(ends); Tell_(x);
        }
        /// Tells the tile again, only when something in it changed.
        void Tell_(Leaf_ x)
        {
            string key, tell; bool was = x.Live; x.Live = false; x.Lent.Clear(); within_ = x.Broad; FrameworkElement f = null; string mood = null; key = ""; tell = null; if (x.Id == "talk" || !Forced_) try { f = Fill_(x, out key, out tell); } catch (Exception) { if (example) throw; mood = "bad"; f = null; } /* one that breaks says so, and the others go on */ if (f == null) { x.Count = null; mood = mood ?? Mood_(x.Id); key = "void " + mood; f = Void_(x, mood, out tell); } string all = key + "|" + x.Count + "|" + x.Broad + "|" + x.High; if (x.Said == all) { Back_(x); return; } x.Said = all;
            Visual had = Keyboard.FocusedElement as Visual; string mark = had != null && x.Inside.IsAncestorOf(had) ? Mark__(had) : null; x.Inside.Children.Clear(); Quiet_(f); x.Inside.Children.Add(f); x.Beside.Text = x.Count ?? ""; AutomationProperties.SetName(x.Face, x.Name + ". " + (tell ?? (Abouts.ContainsKey(x.Id) ? Abouts[x.Id] : ""))); if (!string.IsNullOrEmpty(mark)) { x.Inside.UpdateLayout(); Control c = Spot__(x.Inside, mark); if (c != null) c.Focus(); }
            if (was == x.Live) return; x.Pulse.Visibility = If(x.Live); if (x.Live) Glide.Pop(x.Pulse, .3);
        }
        /// Nothing changed, so the new drawing is thrown away: the pieces it borrowed go back to the one that stays.
        static void Back_(Leaf_ x) { for (int i = x.Lent.Count - 1; i >= 0; i--) { Lent_ l = x.Lent[i]; Panel now = l.What.Parent as Panel; if (now == l.From) continue; if (now != null) now.Children.Remove(l.What); l.From.Children.Insert(Math.Min(l.At, l.From.Children.Count), l.What); } x.Lent.Clear(); }
        /// For the tests: opens a part, tells every tile again with nothing new, and says which ones lost a piece on the way.
        internal string Lost_(string id)
        {
            Open_(id); string bad = ""; foreach (Leaf_ x in leaves) { List<KeyValuePair<string, FrameworkElement>> had = new List<KeyValuePair<string, FrameworkElement>>(); foreach (KeyValuePair<string, FrameworkElement> k in x.Kept) if (Inside_(x, k.Value)) had.Add(k); for (int i = 0; i < 2; i++) Tell_(x); foreach (KeyValuePair<string, FrameworkElement> k in had) if (!Inside_(x, k.Value)) bad += x.Id + "/" + k.Key + " "; } return bad;
        }
        static bool Inside_(Leaf_ x, FrameworkElement e) { DependencyObject o = e; while (o != null && o != x.Inside) o = LogicalTreeHelper.GetParent(o); return o != null; }
        /// The first opening used to do all of its work at the click, and the menu took most of a second to move. Now the work is done before, when the window has nothing else to do, one tile at a time.
        void Ready_()
        {
            if (example || Glide.Still) return; Queue<string[]> todo = null; Action next = null; next = delegate { if (part_ != null) return; if (todo == null) { Peek_(); todo = new Queue<string[]>(All_()); } else { string[] p = todo.Dequeue(); Leaf_ x = new Leaf_(); x.Id = p[0]; x.Name = p[1]; x.Tab = p[2]; x.Tall = Size_(p[0])[1] == 2; x.Broad = 300; x.High = x.Tall ? 200 : 78; Dress_(x); x.Pulse.BeginAnimation(UIElement.OpacityProperty, null); x.Cell.Measure(new Size(330, 240)); } if (todo.Count > 0) Window.Dispatcher.BeginInvoke(next, System.Windows.Threading.DispatcherPriority.ApplicationIdle); };
            Window.Dispatcher.BeginInvoke(next, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        void To_(string id) { if (id == "?") { Asked_(Get<TextBox>("Find").Text); return; } if (id[0] == '#') { Part(id.Substring(1)); Page("settings"); SettingsTop(); } else Page(id); Close_(); }
        void Mark_(int n) { mark_ = n; for (int i = 0; i < leaves.Count; i++) if (i == n) leaves[i].Face.SetResourceReference(Control.BackgroundProperty, "Chosen"); else leaves[i].Face.ClearValue(Control.BackgroundProperty); }

        /// The keyboard as it is lit now: the brushes are the ones the lights move.
        FrameworkElement Keys_(int across, double size)
        {
            StackPanel all = new StackPanel(); for (int r = 0; r < 3; r++) { StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(r * 5, 0, 0, r == 2 ? 0 : 4); for (int i = 0; i < across; i++) { Border k = new Border(); k.Width = k.Height = size; k.CornerRadius = new CornerRadius(4); k.Margin = new Thickness(0, 0, 4, 0); k.SetResourceReference(Border.BackgroundProperty, "Track"); Border lit = new Border(); lit.CornerRadius = new CornerRadius(4); lit.Background = glow[Math.Min(2, i * 3 / across)]; k.Child = lit; row.Children.Add(k); } all.Children.Add(row); } return all;
        }

        /// Reads, away from the window, what only its own page used to read: opening the capsule must not wait for any of it.
        List<Tip> tips = new List<Tip>(); string tipsAt;
        /// The first pictures of the gallery, small.
        void Frames_() { for (int i = 0; reels != null && i < reels.Count && i < 2; i++) { string f = reels[i].File; if (reelPics.ContainsKey(f)) continue; Behind_(delegate { System.Windows.Media.Imaging.BitmapSource b = Thumb_.Of(f, 428, 240); if (b != null) Window.Dispatcher.BeginInvoke(new Action(delegate { reelPics[f] = b; })); }, delegate(string say) { /* the reel shows without its picture */ }); } }
        void Peek_()
        {
            Sense(); if (example) { if (loadRate <= 0) loadRate = 11.6e6; if (reels == null) reels = SampleReels(); if (rig == null) rig = SampleRig(); if (checks == null) checks = new List<Check>(); }
            else
            {
                if (palAccount == null) palAccount = Pals.Chosen(Folder); if (pals == null) ReadPals(); if (checks == null) LookAround(); if (reels != null) Frames_(); else if (!readingReels) { readingReels = true; string home = T.Home; Behind_(delegate { List<Reel_> l = Reels.All(home); Window.Dispatcher.BeginInvoke(new Action(delegate { readingReels = false; reels = l; Frames_(); })); }, delegate(string say) { readingReels = false; if (reels == null) reels = new List<Reel_>(); if (reels.Count == 0) reelShut = say; }); }
                if (rig == null && !rigged) { rigged = true; Behind_(delegate { BoxBox.Rig found; try { found = BoxBox.Rig.Here(); } catch (Exception) { found = new BoxBox.Rig(); } Window.Dispatcher.BeginInvoke(new Action(delegate { rig = found; shownAdvice = null; if (page == "advice") Advice_(); })); }, delegate(string say) { rig = new BoxBox.Rig(); shownAdvice = null; if (page == "advice") Advice_(); }); }
            }
            if (example) { if (loads == null) loads = SampleLoads(); if (pals == null) pals = SamplePals(); return; } if (Area.Film) ReadTrials(); bool stores = loads == null && !peeked; peeked = true; Behind_(delegate
            {
                bool lost = false; List<Loads.Load> l = null; Lan w = null; Cams c = null; try { if (stores) { double r; l = Loads.All(out r, false); } w = Lan.Now; c = Cams.Now; } catch (System.IO.IOException) { lost = true; } catch (UnauthorizedAccessException) { lost = true; } catch (InvalidOperationException) { lost = true; } Window.Dispatcher.BeginInvoke(new Action(delegate { leafLost = lost; peekDone = true; if (stores && loads == null) loadsLost = l == null; if (l != null && loads == null) loads = l; leafLan = w; leafCams = c; if (part_ != null && !finding) foreach (Leaf_ x in leaves) Tell_(x); }));
            }, delegate(string say) { leafLost = peekDone = true; if (stores && loads == null) loadsLost = true; if (part_ != null && !finding) foreach (Leaf_ x in leaves) Tell_(x); });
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
            TextBox box = Get<TextBox>("Find"); Get<TextBlock>("FindHint").Visibility = Get<StackPanel>("FindKeys").Visibility = If(box.Text == ""); if (loading || part_ == null) return; if (box.Text.Trim() == "") { if (finding) Open_(part_); return; } finding = true; List<string[]> found = Seek_(box.Text, All_()); if (found.Count > 5) found = found.GetRange(0, 5); if (config.Has("agent")) found.Add(new string[] { "?", Lang.T("Pedir ao agente: ") + "“" + box.Text.Trim() + "”", "agent" }); Lay_(found, true, 0); if (leaves.Count > 0) Mark_(0);
        }
        /// Under the width they were drawn for, the pages shrink all together, as a picture does; the capsule has its own way of fitting.
        internal const double Drawn_ = 1240;
        /// How much smaller: never so much that the smallest words of the pages, 13 points, get under 11. In a narrower window the page takes the room there is instead.
        internal const double Words_least = 13; internal static double Shrunk_(double window) { return Math.Min(1, Math.Max(11 / Words_least, window / Drawn_)); }
        /// The bar keeps its size when the page is made smaller, so the page starts lower: its first line stays where it is in a wide window, and so does the fade. The margin over the page, and where the fade starts and ends in its own measures.
        internal static double[] Beneath_(double z) { double top = 86 - 96 * z, end = (90 - top) / z; return new double[] { top, end - 100 / z, end }; }
        void Zoom_(double window)
        {
            if (window < 1) return; double z = Shrunk_(window); Glass.Zoom = z; Grid veil = Get<Grid>("Veil"); ScaleTransform was = veil.LayoutTransform as ScaleTransform; if (z >= 1) { if (was != null) veil.LayoutTransform = null; } else if (was == null || Math.Abs(was.ScaleX - z) > .001) veil.LayoutTransform = new ScaleTransform(z, z);
            if (under_ != null && !under_.IsFrozen) { double[] at = Beneath_(z); veil.Margin = new Thickness(0, at[0], 0, 0); under_.StartPoint = new Point(0, at[1]); under_.EndPoint = new Point(0, at[2]); }
            double words = (window - Shut_wide) / 2 - 30 - 22 - 14; /* from the edge to the menu, without the margin, the dot and a gap */ Get<StackPanel>("StateAt").Visibility = If(words > 70); Get<StackPanel>("StateWords").MaxWidth = Math.Max(0, Math.Min(230, words)); // the limit is on the words: a row that is too wide would be cut in the middle of a letter
        }
        void Again_() { if (part_ == null) return; pulling = true; try { if (finding) Find_(); else Open_(part_); } finally { pulling = false; } }
        void WireCapsule()
        {
            Window.ContentRendered += delegate { Film_(); Ready_(); };
            Window.SizeChanged += delegate { Zoom_(Get<Grid>("Root").ActualWidth); Again_(); }; Button mine_ = Get<Button>("Mine_"); mine_.Click += delegate { Toggle_("mine"); }; mine_.MouseEnter += delegate { Over_(mine_); }; Get<StackPanel>("Nav").MouseLeave += delegate { Border u = Get<Border>("Under_"); double seen = u.Opacity; Glide.Halt(u, UIElement.OpacityProperty); u.Opacity = 0; if (Moves) Glide.Run(u, UIElement.OpacityProperty, seen, 0, 0, Glide.Quick, Glide.Soft, null); }; Get<Border>("Shade").MouseLeftButtonDown += delegate { Close_(); }; TextBox box = Get<TextBox>("Find"); box.MaxLength = 60; box.TextChanged += delegate { Find_(); };
            box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter && finding && mark_ >= 0 && mark_ < leaves.Count) { e.Handled = true; To_(leaves[mark_].Id); } else if (finding && leaves.Count > 0 && (e.Key == System.Windows.Input.Key.Down || e.Key == System.Windows.Input.Key.Up)) { e.Handled = true; Mark_((mark_ + (e.Key == System.Windows.Input.Key.Down ? 1 : leaves.Count - 1)) % leaves.Count); } };
            Window.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (tour != null) return; if (e.Key == System.Windows.Input.Key.K && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; if (part_ == null) Open_("mine"); box.Focus(); } else if (e.Key == System.Windows.Input.Key.Escape && part_ != null && !cupOpen) { e.Handled = true; Close_(); } };
        }
    }
}
