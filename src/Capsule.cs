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
        /// The open one is the instrument of the pages in a small size: blocks, lit from the left.
        void Blocks_(DrawingContext d, Point c, double far, double near, Brush none, Brush lit)
        {
            Func<double, double, Point> on = delegate(double q, double a) { return new Point(c.X + q * Math.Cos(a), c.Y + q * Math.Sin(a)); }; double rad = Math.PI / 180, first = 135 * rad, whole = 270 * rad; int n = Math.Max(8, (int)Math.Round(whole * far / 9)); double cut = 1 / far, full = (double)GetValue(LevelProperty) * n; for (int i = 0; i < n; i++)
            {
                double a = first + whole * i / n + cut, z = first + whole * (i + 1) / n - cut; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext s = g.Open()) { s.BeginFigure(on(far, a), true, true); s.ArcTo(on(far, z), new Size(far, far), 0, false, SweepDirection.Clockwise, false, false); s.LineTo(on(near, z), false, false); s.ArcTo(on(near, a), new Size(near, near), 0, false, SweepDirection.Counterclockwise, false, false); } g.Freeze();
                d.DrawGeometry(none, null, g); double much = i == 0 && full > 0 ? 1 : Math.Max(0, Math.Min(1, full - i)); if (much <= .02) continue; d.PushOpacity(much); d.DrawGeometry(lit, null, g); d.Pop();
            }
        }
        protected override void OnRender(DrawingContext d)
        {
            double thick = open ? 12 : 7, r = Math.Min(ActualWidth, ActualHeight) / 2 - thick / 2 - 1; if (r < 4) return; Point m = new Point(ActualWidth / 2, ActualHeight / 2); Brush b = TryFindResource(ink) as Brush ?? Brushes.Gray, back = TryFindResource("Track") as Brush ?? Brushes.Gray; if (open) { Blocks_(d, m, r + thick / 2, r - thick / 2, back, b); return; } double from = -90, all = 359.9; Action<double, Brush> draw = delegate(double share, Brush with)
            {
                if (share <= 0) return; Func<double, Point> on = delegate(double a) { return new Point(m.X + r * Math.Cos(a * Math.PI / 180), m.Y + r * Math.Sin(a * Math.PI / 180)); }; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(on(from), false, false); c.ArcTo(on(from + all * share), new Size(r, r), 0, all * share > 180, SweepDirection.Clockwise, true, true); } g.Freeze(); Pen p = new Pen(with, thick); p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.Freeze(); d.DrawGeometry(null, p, g);
            }; draw(1, back); draw((double)GetValue(LevelProperty), b);
        }
    }

    /// The way around the window: a capsule of glass over the pages, with a word for each part. A word opens it into tiles, one for each page of the
    /// part, with what is going on there now. The first word is the person's own: the pages they pinned.
    sealed partial class Ui
    {
        const double Tops_ = 52, Rims_ = 30, Shut__ = 54; /* what the edges and the first line of a tile take from it */
        /// How wide a column of the menu is in this window: the same in every part, so that nothing changes width when the part changes. And the whole panel, with this many of them.
        internal static double Room_(double window) { return window < Drawn_ ? window - 16 : Math.Min(window - 280, 1180); } /* never half under the buttons of the window */
        internal static double Column_(double window) { return (Room_(window) - 24) / Colonnade.Cols(window, 9, false); }
        internal static double Panel_(double window, int cols, bool list) { return Math.Min(Room_(window), Column_(window) * (list ? 2 : Math.Max(cols, window < 620 ? 1 : 2)) + 24); }
        Loads.Load Down_ { get { return loads == null ? null : loads.Find(delegate(Loads.Load o) { return o.State == "down" && o.Total > 0; }); } }
        internal static readonly Dictionary<string, string> Abouts = new Dictionary<string, string> {
            { "talk", Lang.T("Peça qualquer coisa por texto ou voz.") }, { "tasks", Lang.T("O que eu faço sozinho, com hora marcada.") }, { "mind", Lang.T("O que eu sei de você. Corrija ou apague.") }, { "trial", Lang.T("Veja como eu me saio nos testes, passo a passo.") }, { "now", Lang.T("FPS agora e o que está segurando o jogo.") }, { "games", Lang.T("Os jogos de todas as lojas, com horas e salvos.") }, { "loads", Lang.T("O que está baixando e o que falta atualizar.") }, { "friends", Lang.T("Quem está online e jogando o quê.") }, { "free", Lang.T("Jogos de graça para resgatar hoje.") }, { "alerts", Lang.T("O que precisa de conserto, do mais sério ao menor.") }, { "bench", Lang.T("Meça antes e depois e compare.") }, { "reels", Lang.T("Seus vídeos e fotos de jogo.") }, { "hud", Lang.T("O painel que fica por cima do jogo.") },
            { "machine", Lang.T("Energia, ventoinhas, temperatura e placa.") }, { "controls", Lang.T("Tela, som, perfis e teclas de atalho.") }, { "cloak", Lang.T("Cobre a tela enquanto você sai, com o PC trabalhando.") }, { "desk", Lang.T("Teclado, mouse e microfone.") }, { "advice", Lang.T("O que melhorar no seu PC, com ganho e risco.") }, { "memory", Lang.T("As quedas, o calor e o que causou.") }, { "day", Lang.T("Agenda, compras, gastos e notas.") }, { "net", Lang.T("Quem está no seu Wi-Fi e as portas abertas.") }, { "cams", Lang.T("Ver as câmeras e receber aviso.") }, { "#general", Lang.T("Como eu abro, e o idioma.") }, { "#agent", Lang.T("O que eu posso fazer sozinho e onde nunca toco.") }, { "#assist", Lang.T("Quem pensa, a voz e o microfone.") }, { "#links", Lang.T("Celular, casa e mais.") }, { "#areas", Lang.T("Ligue só as partes que você usa.") } };
        /// Other words people use for each page, for the search. They are never shown.
        internal static readonly Dictionary<string, string> Calls = new Dictionary<string, string> {
            { "talk", "chat falar perguntar ia desenhar ask ai draw" }, { "tasks", "rotina meta organizar arquivos agendar lembrar routine goal files schedule" }, { "mind", "lembrar aprender memory remember learn" }, { "trial", "medicao laboratorio assistir gravacao agente watch lab replay agent" }, { "now", "fps quadro engasgo travando frame stutter" }, { "games", "steam epic gog xbox salvos conquistas instalar library saves achievements" }, { "loads", "baixar atualizar instalar disco update install disk" }, { "friends", "steam chat online" }, { "free", "epic promocao gratis gift" }, { "alerts", "problema erro conserto problem error fix" }, { "bench", "teste medir comparar test measure" }, { "reels", "gravar video captura clipe foto record clip photo" }, { "hud", "fps painel monitor sobreposicao overlay" },
            { "machine", "ventoinha calor quente undervolt bateria overclock cpu gpu placa processador energia fan heat hot battery power" }, { "controls", "brilho volume som hz ditado atalho perfil brightness sound dictation shortcut profile" }, { "cloak", "privacidade preta senha digital webcam foto bloquear sair hibernar suspender desligar continuar rodando descanso shut down privacy cover lock away sleep" }, { "desk", "luz rgb dpi macro logitech redragon teclado mouse microfone keyboard mic light" }, { "advice", "dica memoria peca melhorar tip upgrade" }, { "memory", "tela azul queda travou driver reiniciou crash blue screen" }, { "day", "agenda lembrete lista mercado dinheiro nota receita calendar reminder shopping money note recipe" }, { "net", "wifi roteador internet porta router port network" }, { "cams", "portao vigiar seguranca camera security" }, { "#general", "cor tema idioma iniciar windows atualizacao color theme language start" }, { "#agent", "permissao comprar terminal atalho permission buy" }, { "#assist", "chave gemini modelo voz key model voice" }, { "#links", "celular telefone whatsapp telegram signal sms casa alexa phone home" }, { "#areas", "desligar remover setor turn off remove" } };

        /// A piece taken from what is on the screen to be used in a new drawing, and where it was.
        struct Lent_ { public FrameworkElement What; public Panel From; public int At; }
        sealed class Leaf_ { public readonly List<Lent_> Lent = new List<Lent_>(); public string Id, Name, Tab, Said, Count; public Button Face; public Grid Cell, Inside; public int Lines; public bool Plain, Live; public double Broad, High; public Rect Spot; public Button Pin; public TextBlock Beside; public FrameworkElement Pulse; public readonly Dictionary<string, FrameworkElement> Kept = new Dictionary<string, FrameworkElement>(); }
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
        void Counts_() { List<string[]> all = All_(); foreach (Button b in ways_) { StackPanel s = b.Content as StackPanel; if (b == ways_[0] || s == null) continue; string id = (string)b.Tag; int n = all.FindAll(delegate(string[] x) { return x[2] == id; }).Count; TextBlock t = (TextBlock)s.Children[2]; t.Text = n.ToString(); t.Visibility = If((part_ ?? soon_) != null && n > 1); } }
        double Shut_wide { get { Counts_(); StackPanel n = Get<StackPanel>("Nav"); n.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Math.Round(n.DesiredSize.Width) + 14; } }
        /// The click is answered in the next picture, with the drop, the numbers and the room for them. The tiles, that take longer to make the first time, come right after it.
        void Toggle_(string id)
        {
            if (part_ == id && !finding) { Close_(); return; } if (part_ != null || !Moves || Capsule.HasAnimatedProperties) { Open_(id); return; } bool waits = soon_ != null; soon_ = id; Counts_(); StackPanel nav = Get<StackPanel>("Nav"); nav.UpdateLayout(); Capsule.Width = Math.Max(Capsule.ActualWidth, nav.ActualWidth + 30); Slide(true); if (waits) return;
            EventHandler once = null; once = delegate { CompositionTarget.Rendering -= once; Window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, (Action)delegate { if (soon_ != null && part_ == null) Open_(soon_); }); }; CompositionTarget.Rendering += once;
        }
        string soon_; string Lit_ { get { return part_ ?? soon_ ?? TabOf(page); } }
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
        const double Tail_ = 72; /// The white drop behind the chosen word goes to the new one and pulls its tail along.
        void Slide(bool moving)
        {
            if (!moving && part_ == null) { Glide.Halt(Capsule, FrameworkElement.WidthProperty); Capsule.Width = Shut_wide; } /* the first measure is made before the window has its letters */
            Button to = ways_.Find(delegate(Button b) { return (string)b.Tag == Lit_; }); foreach (Button b in ways_) { AutomationProperties.SetItemStatus(b, b == to ? Lang.T("selecionada") : ""); } if (to == null) return;
            StackPanel nav = Get<StackPanel>("Nav"); nav.UpdateLayout(); if (to.ActualWidth < 1) return; double x = to.TransformToAncestor(nav).Transform(new Point()).X, w = to.ActualWidth; Border drop = Get<Border>("Slide"); TranslateTransform t = (TranslateTransform)Window.FindName("SlideAt"); double from = t.X, wide = drop.ActualWidth; Glide.Halt(t, TranslateTransform.XProperty); Glide.Halt(drop, FrameworkElement.WidthProperty); t.X = x; drop.Width = w; StackPanel inked = Get<StackPanel>("Inked"); RectangleGeometry hole = new RectangleGeometry(new Rect(x, 0, w, nav.ActualHeight), 20, 20); inked.Clip = hole; if (!moving || !Moves || wide < 1 || Math.Abs(from - x) < 1 && Math.Abs(wide - w) < 1) return;
            /* it covers the new word and its number from the first moment, and what comes after is only its tail, shorter each time: never half a word in it */ double left = from < x ? Math.Max(from, x - Tail_) : x, right = from + wide > x + w ? Math.Min(from + wide, x + w + Tail_) : x + w;
            Glide.Run(t, TranslateTransform.XProperty, left, x, 0, Glide.Panel, Glide.Swift, null); Glide.Run(drop, FrameworkElement.WidthProperty, right - left, w, 0, Glide.Panel, Glide.Swift, null); RectAnimation cut = new RectAnimation(new Rect(left, 0, right - left, nav.ActualHeight), hole.Rect, TimeSpan.FromMilliseconds(Glide.Panel)); cut.EasingFunction = Glide.Swift; cut.FillBehavior = FillBehavior.Stop; Timeline.SetDesiredFrameRate(cut, 60); hole.BeginAnimation(RectangleGeometry.RectProperty, cut);
        }
        /// The pages of one part, or the ones the person chose.
        List<string[]> List__(string id) { List<string[]> all = All_(); return id == "mine" ? Pins_().ConvertAll<string[]>(delegate(string p) { return all.Find(delegate(string[] x) { return x[0] == p; }); }).FindAll(delegate(string[] x) { return x != null; }) : all.FindAll(delegate(string[] x) { return x[2] == id; }); }
        /// Opens on a part, or goes from the one that is open to another.
        internal void Open_(string id)
        {
            if (!pulling) Film_(); soon_ = null; string was = part_; if (was == null) { leafLan = null; leafCams = null; Peek_(); } part_ = id; finding = false; TextBox box = Get<TextBox>("Find"); if (box.Text != "") { bool held = loading; loading = true; box.Text = ""; loading = held; } Get<TextBlock>("FindHint").Visibility = Visibility.Visible; List<string> order = ways_.ConvertAll<string>(delegate(Button b) { return (string)b.Tag; }); int side = was == null || was == id ? 0 : Math.Sign(order.IndexOf(id) - order.IndexOf(was));
            List<string[]> all = All_(), l = List__(id); Get<TextBlock>("FindHint").Text = Lang.T("Procurar entre as ") + all.Count + Lang.T(" páginas e os ajustes"); Counts_(); Colonnade.Sort(id, l); Lay_(l, false, was == null ? 2 : side); Slide(true); Renew_(true);
        }
        void Close_()
        {
            if (part_ == null) { if (soon_ != null) { soon_ = null; Slide(false); } return; } part_ = null; finding = false; mark_ = -1; gated_.Clear(); after_ = 0; if (Moves) Early_(); Renew_(false); Unpeep_(); Grid tiles = Get<Grid>("Tiles"); tiles.IsEnabled = false; Get<TextBox>("Find").Text = ""; if (Keyboard.FocusedElement is DependencyObject && Capsule.IsAncestorOf((DependencyObject)Keyboard.FocusedElement)) Keyboard.ClearFocus(); Room__(0, 0); Grow_(Shut_wide, Shut__, 27); Slide(true); Glass g = Capsule; Action done = delegate { if (part_ != null) return; tiles.Children.Clear(); leaves.Clear(); Entire__(); g.Near = false; g.Beneath = null; Get<FrameworkElement>("Foot").Visibility = Visibility.Collapsed; Get<Border>("Shade").Visibility = Visibility.Collapsed; g.Follow(true); };
            Border shade = Get<Border>("Shade"); double lit = shade.Opacity; Glide.Halt(shade, UIElement.OpacityProperty); shade.Opacity = 0; if (!Moves) { done(); return; } Glide.Run(shade, UIElement.OpacityProperty, lit, 0, 0, Glide.Panel, Glide.Soft, done);
        }
        bool fades_; /// While there is more below, the last tile that shows melts away instead of being cut by the search.
        static void Fade_(ScrollViewer v)
        {
            double h = v.ActualHeight; if (h < 60 || v.ScrollableHeight - v.VerticalOffset < 2) { v.OpacityMask = null; return; } LinearGradientBrush b = new LinearGradientBrush(); b.MappingMode = BrushMappingMode.Absolute; b.StartPoint = new Point(0, h - 34); b.EndPoint = new Point(0, h); b.GradientStops.Add(new GradientStop(Colors.Black, 0)); b.GradientStops.Add(new GradientStop(Colors.Transparent, 1)); b.Freeze(); v.OpacityMask = b;
        }
        /// The room of the tiles goes from one height to the other in the same time and curve as the panel around it, so the search under them goes along with its edge.
        void Room__(double from, double to)
        {
            ScrollViewer v = Get<ScrollViewer>("TilesAt"); Glide.Halt(v, FrameworkElement.HeightProperty); v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; growing_ = false; if (!Moves || pulling || from < 1 || Math.Abs(from - to) < 1) return; growing_ = true; from_ = from; v.OpacityMask = null; v.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; Glide.Run(v, FrameworkElement.HeightProperty, from, to, after_, Glide.Panel, Glide.Swift, delegate { growing_ = false; v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; Fade_(v); });
        }
        double from_; double Tall_now_ { get { double v = Get<ScrollViewer>("TilesAt").Height; return double.IsNaN(v) ? from_ : v; } } /* before the first picture of the movement there is no height yet: it is where it starts */
        bool growing_; int after_; /* the panel waits for what is still leaving the part of it that goes away */ Size grown_; readonly System.Diagnostics.Stopwatch laidFor_ = new System.Diagnostics.Stopwatch();
        /// What is on the panel but does not fit in it yet, with its place among the tiles.
        readonly List<KeyValuePair<FrameworkElement, Rect>> gated_ = new List<KeyValuePair<FrameworkElement, Rect>>(); double gateSide_;
        /// Whether the words of a tile are whole inside a panel of this size: 19 is what the tile leaves around them at the sides, and 20 under them.
        bool Fits__(Rect r, double w, double h)
        {
            if (!Moves || pulling || Math.Abs(w - grown_.Width) < 1.5 && Math.Abs(h - grown_.Height) < 1.5) return true; double left = (w - Get<Grid>("Tiles").Width) / 2 + r.X + 19, low = h - 8; if (growing_) low = Math.Min(low, 61 + Tall_now_); return left >= 12 && left + r.Width - 38 <= w - 12 && 61 + r.Bottom - 20 <= low;
        }
        /// A movement only counts from the next picture on: whoever asks for the layout before that gets the size of the end, and everything would come in at once.
        bool early_; void Early_() { early_ = true; EventHandler once = null; once = delegate { CompositionTarget.Rendering -= once; early_ = false; }; CompositionTarget.Rendering += once; }
        /// Closing, what is inside stays where it is, as wide as the panel at every moment, and melts at the edge that comes up over it: the room is never empty and no word is cut. In its own measures: how much smaller it is, where it is still whole, where nothing is left, and how much of it is seen.
        internal static double[] Melt__(double w, double h, double wide, double high) { if (wide < 1 || high < 1) return new double[] { 1, 0, 0, 0 }; double k = Math.Max(.1, Math.Min(1, (w - 24) / wide)), end = Math.Max(0, (h - 63) / k), left = end / high; return new double[] { k, Math.Max(0, end - Math.Min(Soft_, end * .6)), end, Math.Min(1, left * 2.2) }; }
        const double Soft_ = 64; void Gather_(double w, double h)
        {
            StackPanel deck = Get<StackPanel>("Deck"); double[] m = Melt__(w, h, deck.ActualWidth, deck.ActualHeight); ScaleTransform t = deck.RenderTransform as ScaleTransform; if (t == null || t.IsFrozen) { deck.RenderTransformOrigin = new Point(.5, 0); deck.RenderTransform = t = new ScaleTransform(); } t.ScaleX = t.ScaleY = m[0]; deck.Opacity = m[3]; if (m[2] >= deck.ActualHeight) { deck.OpacityMask = null; return; }
            LinearGradientBrush b = new LinearGradientBrush(Colors.Black, Colors.Transparent, new Point(0, m[1]), new Point(0, m[2])); b.MappingMode = BrushMappingMode.Absolute; b.Freeze(); deck.OpacityMask = b;
        }
        void Entire__() { StackPanel deck = Get<StackPanel>("Deck"); deck.RenderTransform = Transform.Identity; deck.Opacity = 1; deck.OpacityMask = null; }
        /// At each size the panel takes on its way: what fits now comes in, and no word is ever seen in half.
        void Gate_(double w, double h)
        {
            if (early_) return; for (int i = gated_.Count - 1; i >= 0; i--) { FrameworkElement e = gated_[i].Key; if (!Fits__(gated_[i].Value, w, h)) continue; gated_.RemoveAt(i); e.Visibility = Visibility.Visible; Glide.Come(e, gateSide_ * Glide.Near, 0, 0, Math.Max(60, Glide.Panel - (int)laidFor_.ElapsedMilliseconds), Glide.Seen_); }
            FrameworkElement foot = Get<FrameworkElement>("Foot"); if (foot.Visibility == Visibility.Hidden && part_ != null) { Rect r = new Rect(0, Get<ScrollViewer>("TilesAt").MaxHeight, 38, 0); r.Y = Math.Min(Get<Grid>("Tiles").Height, r.Y); if (!Moves || pulling || 61 + (growing_ ? Tall_now_ : r.Y) + 46 <= h - 6) foot.Visibility = Visibility.Visible; }
        }
        void Grow_(double wide, double high, double round, double lift = 0)
        {
            Glass g = Capsule; double w = g.ActualWidth > 0 ? g.ActualWidth : g.Width; if (wide > w && w < Shut_wide + 1) { StackPanel nav = Get<StackPanel>("Nav"); nav.UpdateLayout(); w = Math.Min(wide, Math.Max(w, nav.ActualWidth + 30)); } /* the numbers came in beside the words: it begins already as wide as them, and none is cut */ double h = g.ActualHeight > 0 ? g.ActualHeight : g.Height, r = g.Radius; h += lift; Glide.Halt(g, FrameworkElement.WidthProperty); Glide.Halt(g, FrameworkElement.HeightProperty); Glide.Halt(g, Glass.RadiusProperty); g.Width = grown_.Width = wide; g.Height = grown_.Height = high; g.Radius = round; if (!Moves || pulling) return; Action<DependencyProperty, double, double> go = delegate(DependencyProperty p, double from, double to) { if (!double.IsNaN(from) && Math.Abs(from - to) >= .5) Glide.Run(g, p, from, to, after_, Glide.Panel, Glide.Swift, delegate { if (part_ != null) Gate_(grown_.Width, grown_.Height); }); }; go(FrameworkElement.WidthProperty, w, wide); go(FrameworkElement.HeightProperty, h, high); go(Glass.RadiusProperty, r, round);
        }
        /// side: 2 coming out of the closed capsule, 1 or -1 from another word, 0 with nothing moving.
        void Lay_(List<string[]> l, bool plain, int side)
        {
            Grid root = Get<Grid>("Root"); double window = root.ActualWidth < 1 ? 1320 : root.ActualWidth, tall = root.ActualHeight < 1 ? 800 : root.ActualHeight; Dictionary<string, Rect> stood = new Dictionary<string, Rect>(); Dictionary<string, Leaf_> had = new Dictionary<string, Leaf_>(); if (side == 0) foreach (Leaf_ o in leaves) if (o.Cell.ActualWidth > 0) { had[o.Id] = o; stood[o.Id] = new Rect(o.Cell.TranslatePoint(new Point(), Get<Grid>("Tiles")), new Size(o.Cell.ActualWidth, o.Cell.ActualHeight)); }
            ScrollViewer roll = Get<ScrollViewer>("TilesAt"); double stoodHigh = roll.ActualHeight; Grid tiles = Get<Grid>("Tiles"); gated_.Clear(); tiles.Children.Clear(); tiles.RowDefinitions.Clear(); tiles.ColumnDefinitions.Clear(); leaves.Clear(); mark_ = -1; tiles.IsEnabled = true; laid_ = l;
            int cols = Colonnade.Cols(window, l.Count, plain, part_), rows = 0; double cell = plain ? Panel_(window, 1, true) - 24 : Column_(window); if (cols == 1) cell = Panel_(window, 1, plain) - 24; List<double[]> ask = Asks_(l, plain, cell - Colonnade.Seam - Rims_); asked_ = Said__(ask); int most_ = Math.Max(1, (int)((Math.Max(300, tall - 28) - 126) / (Colonnade.Line + Colonnade.Seam))); int[] home = null; string kept = cols + ":" + string.Join(",", l.ConvertAll<string>(delegate(string[] p) { return p[0]; }).ToArray()); if (cols > 1 && part_ != "mine") { home = new int[l.Count]; for (int i = 0; i < l.Count; i++) { home[i] = Colonnade.Home(part_, l[i][0], cols); if (home[i] < 0) home[i] = cols - 1; } } else if (cols > 1) stayed_.TryGetValue(kept, out home); /* the ones the person chose have no home: they stay where they were the last time */
            List<Colonnade.Place> at = null; if (l.Count > 0) at = Colonnade.Place_(ask, cols, Math.Min(most_, Most_), home, out rows); if (at != null && cols > 1 && part_ == "mine") stayed_[kept] = at.ConvertAll<int>(delegate(Colonnade.Place x) { return x.Col; }).ToArray(); double broad = Panel_(window, cols, plain); for (int i = 0; i < cols; i++) tiles.ColumnDefinitions.Add(new ColumnDefinition()); for (int i = 0; i < rows; i++) tiles.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Colonnade.Line + Colonnade.Seam) });
            for (int i = 0; i < l.Count; i++) { string[] p = l[i]; Leaf_ x = new Leaf_(), o; x.Id = p[0]; x.Name = p[1]; x.Tab = p[2]; x.Lines = at[i].High; x.Plain = plain; x.Broad = cell - Colonnade.Seam - Rims_; x.High = Colonnade.High(x.Lines) - Tops_; if (had.TryGetValue(x.Id, out o)) foreach (KeyValuePair<string, FrameworkElement> k in o.Kept) x.Kept[k.Key] = k.Value; Dress_(x); leaves.Add(x); }
            for (int i = 0; i < leaves.Count; i++) { FrameworkElement b = leaves[i].Cell; Grid.SetColumn(b, at[i].Col); Grid.SetRow(b, at[i].Row); Grid.SetRowSpan(b, at[i].High); b.Margin = new Thickness(Colonnade.Seam / 2, 0, Colonnade.Seam / 2, Colonnade.Seam); tiles.Children.Add(b); }
            if (l.Count == 0) { TextBlock none = Small(plain ? Lang.T("Nada com esse nome. Tente outra palavra, ou me peça do seu jeito.") : Lang.T("Nenhum favorito ainda. Abra uma parte e toque na estrela do que você mais usa.")); none.FontSize = 14.5; none.VerticalAlignment = VerticalAlignment.Center; none.Margin = new Thickness(14, 0, 14, 8); Grid.SetColumnSpan(none, cols); tiles.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) }); tiles.Children.Add(none); }
            double high = l.Count == 0 ? 76 : rows * (Colonnade.Line + Colonnade.Seam); tiles.Height = high; tiles.Width = broad - 24; tiles.HorizontalAlignment = HorizontalAlignment.Center; Deck_(Moves && !pulling && Capsule.ActualWidth > 0 ? Capsule.ActualWidth : broad); Get<FrameworkElement>("Foot").Visibility = side == 2 && Moves && !pulling ? Visibility.Hidden : Visibility.Visible; Glass g = Capsule; g.Near = true; g.Beneath = Get<Grid>("Pages"); Border shade = Get<Border>("Shade"); if (shade.Visibility != Visibility.Visible || shade.Opacity < 1) { double lit = shade.Visibility == Visibility.Visible ? shade.Opacity : 0; shade.Visibility = Visibility.Visible; Glide.Halt(shade, UIElement.OpacityProperty); shade.Opacity = 1; if (Moves) Glide.Run(shade, UIElement.OpacityProperty, lit, 1, 0, Glide.Panel, Glide.Soft, null); }
            double most = Math.Max(300, tall - 28), want = 66 + high + 55; roll.MaxHeight = Math.Max(120, most - 126); if (!fades_) { fades_ = true; roll.ScrollChanged += delegate { if (!growing_) Fade_(roll); }; } after_ = side == 0 && !plain && Capsule.ActualHeight > Math.Min(most, want) + 1 && l.Exists(delegate(string[] q) { return stood.ContainsKey(q[0]); }) ? Glide.Most - Glide.Panel : 0; laidFor_.Restart(); if (Moves && !pulling) Early_(); double each = tiles.Width / Math.Max(1, cols), line = Colonnade.Line + Colonnade.Seam, lift = 0; if (Moves && !pulling && Math.Abs(side) == 1 && l.Count > 0)
            {
                /* the new part is never an empty panel: it starts already as tall as the shortest tile that its width can hold */ double edge = (Capsule.ActualWidth - tiles.Width) / 2 + 7, least = double.PositiveInfinity; for (int i = 0; i < at.Count; i++) if (edge + at[i].Col * each >= 0 && edge + (at[i].Col + 1) * each - 14 <= Capsule.ActualWidth) least = Math.Min(least, (at[i].Row + at[i].High) * line - 19); if (!double.IsInfinity(least)) lift = Math.Max(0, Math.Min(Math.Min(high, roll.MaxHeight), least) - stoodHigh);
            }
            Grow_(broad, Math.Min(most, want), 30, lift); Room__(side == 2 ? 0 : stoodHigh + lift, Math.Min(high, roll.MaxHeight)); g.Follow(true); if (!Moves || pulling) return;
            /* the old ones leave at once and the new ones come in as soon as the panel has room for the whole of them: nothing over nothing, and no word in half */
            gateSide_ = side == 2 ? 0 : side; double w0 = Capsule.ActualWidth, h0 = Capsule.ActualHeight + lift; if (side == 2) w0 = h0 = 0; else if (side != 0) roll.ScrollToTop(); if (side == 0) tiles.UpdateLayout(); for (int i = 0; i < tiles.Children.Count; i++)
            {
                FrameworkElement f = (FrameworkElement)tiles.Children[i]; Rect r = i < leaves.Count ? new Rect(at[i].Col * each, at[i].Row * line, each, at[i].High * line) : new Rect(0, 0, tiles.Width, 76), old; if (i < leaves.Count) leaves[i].Spot = r; if (!Fits__(r, w0, h0)) { f.Visibility = Visibility.Hidden; gated_.Add(new KeyValuePair<FrameworkElement, Rect>(f, r)); continue; }
                if (side != 0) { Glide.Come(f, side * Glide.Near, 0, 0, Glide.Panel, Glide.Seen_); continue; } if (i >= leaves.Count) continue; if (stood.TryGetValue(leaves[i].Id, out old)) { Point now = f.TranslatePoint(new Point(), tiles); Slip_(f, old.X - now.X, old.Y - now.Y); } else if (stood.Count > 0) Glide.Come(f, 0, Glide.Near, 60, Glide.Panel);
            }
        }
        const int Most_ = 8; /* the menu is a menu: more than this and the least important ones are told in one line */ List<string[]> laid_ = new List<string[]>(); string asked_ = ""; readonly Dictionary<string, int[]> stayed_ = new Dictionary<string, int[]>(); internal string sampleNear_; /// Only for the pictures: the tile with the mouse over it.
        /// What each tile asks for. One that breaks asks for a line, where it says so.
        List<double[]> Asks_(List<string[]> l, bool plain, double wide) { within_ = wide; return l.ConvertAll<double[]>(delegate(string[] p) { if (plain) return Colonnade.Ask(1, 1, 1, 1); try { return Ask_(p[0], wide); } catch (Exception) { if (example) throw; return Colonnade.Ask(1, 1, 2, 1); } }); }
        static string Said__(List<double[]> ask) { string s = ""; foreach (double[] a in ask) { foreach (double v in a) s += (double.IsInfinity(v) ? "x" : v.ToString("0.0")) + ","; s += ";"; } return s; }
        /// Something began, ended or came in: the tiles take their new heights. Never under the hand: with the mouse or the keyboard in one of them, it waits.
        void Resettle_() { if (part_ == null || finding || leaves.Count == 0) return; Grid tiles = Get<Grid>("Tiles"); if (!example && (tiles.IsMouseOver || tiles.IsKeyboardFocusWithin)) return; if (Said__(Asks_(laid_, false, leaves[0].Broad)) == asked_) return; Lay_(laid_, false, 0); }
        bool decked_; /// What is inside is as wide as the panel at every moment, so that the search grows with it instead of being cut at the sides; the tiles are already in the width they will have.
        void Deck_(double panel) { StackPanel deck = Get<StackPanel>("Deck"); Entire__(); deck.Width = Math.Max(200, panel - 24); if (decked_) return; decked_ = true; Capsule.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (part_ == null) { if (!early_ && Moves) Gather_(e.NewSize.Width, e.NewSize.Height); return; } if (e.WidthChanged) deck.Width = Math.Max(200, e.NewSize.Width - 24); Gate_(e.NewSize.Width, e.NewSize.Height); }; }
        bool pulling; /* the window is being resized: everything is simply in its new place */
        /// Glides from where it stood, without fading: it is the same thing in another place.
        static void Slip_(FrameworkElement e, double x, double y) { Glide.Slip(e, x, y); }
        void Dress_(Leaf_ x)
        {
            bool line = x.Lines == 1; Button b = x.Face = new Button(); b.Style = (Style)Window.Resources["Leaf"]; b.Tag = x.Id; Quiet__(b, line); Grid all = x.Cell = new Grid(); all.Children.Add(b); Grid over = new Grid(); over.Margin = new Thickness(Rims_ / 2, 10, Rims_ / 2, 12); over.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) }); over.RowDefinitions.Add(new RowDefinition()); all.Children.Add(over); if (line) over.Margin = new Thickness(Rims_ / 2, 10, Rims_ / 2, 10);
            /* the first line is in the same place whatever the height, so that nothing jumps when the tile grows */ DockPanel first = new DockPanel(); first.Margin = new Thickness(0, 0, 25, 0); TextBlock g = new TextBlock(); string drawn; if (x.Id == "?") drawn = "\uE8BD"; else if (!WayGlyphs.TryGetValue(x.Id, out drawn)) drawn = ""; g.Text = drawn; g.Style = (Style)Window.Resources["Glyph"]; g.FontSize = 15; g.Width = 17; g.Margin = new Thickness(0, 1, 9, 0); g.IsHitTestVisible = false; g.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); first.Children.Add(g);
            TextBlock name = new TextBlock(); name.Text = x.Name; name.FontSize = 14.5; name.FontWeight = FontWeights.SemiBold; name.TextTrimming = TextTrimming.CharacterEllipsis; name.VerticalAlignment = VerticalAlignment.Center; name.IsHitTestVisible = false; x.Pulse = Dot_("Accent"); x.Pulse.Margin = new Thickness(8, 2, 0, 0); x.Pulse.VerticalAlignment = VerticalAlignment.Center; x.Pulse.Visibility = Visibility.Collapsed; x.Pulse.IsHitTestVisible = false; x.Beside = Brief_(""); x.Beside.TextAlignment = TextAlignment.Right; x.Beside.HorizontalAlignment = HorizontalAlignment.Right; x.Beside.VerticalAlignment = VerticalAlignment.Center; x.Beside.Margin = new Thickness(10, 1, 0, 0); x.Beside.IsHitTestVisible = false; name.MaxWidth = Math.Max(60, x.Broad - 54); first.Children.Add(name); first.Children.Add(x.Pulse); x.Inside = new Grid(); if (line) { string about; if (x.Plain && x.Broad > 480 && Abouts.TryGetValue(x.Id, out about)) { TextBlock says = Brief_(about); says.Margin = new Thickness(12, 1, 0, 0); says.VerticalAlignment = VerticalAlignment.Center; says.IsHitTestVisible = false; first.Children.Add(says); } x.Inside.Margin = new Thickness(12, 0, 0, 0); first.Children.Add(x.Inside); } else { first.Children.Add(x.Beside); x.Inside.Margin = new Thickness(0, 6, 0, 0); Grid.SetRow(x.Inside, 1); over.Children.Add(x.Inside); } over.Children.Add(first);
            string id = x.Id; if ((page == "settings" ? "#" + part : page) == id) b.SetResourceReference(Control.BorderBrushProperty, "SoftText"); b.Click += delegate { To_(id); }; b.MouseMove += delegate { int i = leaves.IndexOf(x); if (finding && mark_ != i) Mark_(i); };
            /* the star takes the place of the drawing while the mouse is near: it never covers what the tile says */ Button pin = x.Pin = new Button(); pin.Style = (Style)Window.Resources["Pin"]; pin.HorizontalAlignment = HorizontalAlignment.Left; pin.VerticalAlignment = VerticalAlignment.Top; pin.Margin = new Thickness(8, 6, 0, 0); pin.Opacity = 0; if (id == "?") pin.Visibility = Visibility.Collapsed;
            /* the arrow is always there: a tile that already tells a lot must still say that there is a page behind it */ Border way = new Border(); way.Width = way.Height = 24; way.CornerRadius = new CornerRadius(12); way.HorizontalAlignment = HorizontalAlignment.Right; way.VerticalAlignment = VerticalAlignment.Top; way.Margin = new Thickness(0, 10, 10, 0); way.IsHitTestVisible = false; TextBlock arrow = new TextBlock(); arrow.Text = "\uE76C"; arrow.Style = (Style)Window.Resources["Glyph"]; arrow.FontSize = 10; arrow.HorizontalAlignment = HorizontalAlignment.Center; arrow.VerticalAlignment = VerticalAlignment.Center; arrow.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); way.Child = arrow; Panel ends = all; ends.Children.Add(way);
            Action<bool> near = delegate(bool on) { if (on) way.SetResourceReference(Border.BackgroundProperty, "Solid"); else way.Background = null; arrow.SetResourceReference(TextBlock.ForegroundProperty, on ? "OnSolid" : "SoftText"); if (id != "?") g.Opacity = pin.Opacity > 0 ? 0 : 1; }; Action<bool> star = delegate(bool on) { pin.Opacity = on ? 1 : 0; g.Opacity = on && id != "?" ? 0 : 1; }; Action look = delegate { bool on = Pins_().Contains(id); pin.Content = on ? "\uE735" : "\uE734"; if (on) pin.SetResourceReference(Control.ForegroundProperty, "Accent"); else pin.ClearValue(Control.ForegroundProperty); string say = on ? Lang.T("Tirar dos favoritos") : Lang.T("Pôr nos favoritos"); pin.ToolTip = say; AutomationProperties.SetName(pin, say + ": " + x.Name); }; look(); pin.Click += delegate(object o, RoutedEventArgs e) { e.Handled = true; List<string> l = new List<string>(Pins_()); if (!l.Remove(id)) l.Add(id); config.Pins = l; Changed(false); if (part_ == "mine" && !finding) Open_("mine"); else look(); };
            RadialGradientBrush light = null; b.MouseMove += delegate(object o, MouseEventArgs e)
            {
                Border edge = b.Template.FindName("light", b) as Border; if (edge == null) return; if (light == null) { Color c = dark ? Colors.White : Colors.Black; light = new RadialGradientBrush(Color.FromArgb(200, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)); light.MappingMode = BrushMappingMode.Absolute; light.RadiusX = light.RadiusY = 130; edge.BorderBrush = light; } light.Center = light.GradientOrigin = e.GetPosition(edge); if (edge.Opacity < 1) edge.Opacity = 1; /* a thread of light on the edge, where the mouse is nearest */
            }; b.MouseLeave += delegate { Border edge = b.Template.FindName("light", b) as Border; if (edge != null) edge.Opacity = 0; }; b.GotKeyboardFocus += delegate { near(true); }; b.LostKeyboardFocus += delegate { if (!all.IsMouseOver) near(false); }; all.MouseEnter += delegate { star(true); near(true); }; all.MouseLeave += delegate { if (!pin.IsKeyboardFocused) star(false); if (!b.IsKeyboardFocused) near(false); }; pin.GotKeyboardFocus += delegate { star(true); }; pin.LostKeyboardFocus += delegate { if (!all.IsMouseOver) star(false); }; all.Children.Add(pin); Tell_(x); if (example && sampleNear_ == id) { star(true); near(true); b.SetResourceReference(Control.BackgroundProperty, "Chosen"); }
        }
        /// A line is not a card: no edge and hardly any ground, so that what matters now is what stands out.
        static void Quiet__(Button b, bool line) { if (line) { b.SetResourceReference(Control.BackgroundProperty, "Fill"); b.BorderBrush = Brushes.Transparent; } else b.ClearValue(Control.BackgroundProperty); }
        /// Tells the tile again, only when something in it changed.
        void Tell_(Leaf_ x)
        {
            string key, tell; bool was = x.Live; x.Live = false; x.Lent.Clear(); within_ = x.Broad; FrameworkElement f = null; string mood = null; key = ""; tell = null; if (x.Id == "talk" || x.Id == "hud" || !Forced_) try { f = Fill_(x, out key, out tell); } catch (Exception) { if (example) throw; mood = "bad"; f = null; } /* one that breaks says so, and the others go on */ if (f == null) { x.Count = null; mood = mood ?? Mood_(x.Id); key = "void " + mood; f = Void_(x, mood, out tell); } string all = key + "|" + x.Count + "|" + x.Broad + "|" + x.Lines; if (x.Said == all) { Back_(x); return; } x.Said = all;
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
        void To_(string id) { if (id == "?") { Asked_(Get<TextBox>("Find").Text); return; } if (id[0] == '#') { Part(id.Substring(1)); Page("settings"); SettingsTop(); } else Page(id); Close_(); }
        void Mark_(int n) { mark_ = n; for (int i = 0; i < leaves.Count; i++) if (i == n) leaves[i].Face.SetResourceReference(Control.BackgroundProperty, "Chosen"); else Quiet__(leaves[i].Face, leaves[i].Lines == 1); }

        /// The keyboard as it is lit now: the brushes are the ones the lights move.
        FrameworkElement Keys_(int across, double size)
        {
            StackPanel all = new StackPanel(); for (int r = 0; r < 3; r++) { StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(0, 0, 0, r == 2 ? 0 : 3); for (int i = 0; i < across; i++) { Border k = new Border(); k.Width = k.Height = size; k.CornerRadius = new CornerRadius(size * .27); k.Margin = new Thickness(0, 0, i == across - 1 ? 0 : 3, 0); k.SetResourceReference(Border.BackgroundProperty, "Track"); Border lit = new Border(); lit.CornerRadius = new CornerRadius(size * .27); lit.Background = glow[Math.Min(2, i * 3 / across)]; k.Child = lit; row.Children.Add(k); } all.Children.Add(row); } return all;
        }

        /// Reads, away from the window, what only its own page used to read: opening the capsule must not wait for any of it.
        List<Tip> tips = new List<Tip>(); string tipsAt;
        /// The first pictures of the gallery, small.
        void Frames_() { for (int i = 0; reels != null && i < reels.Count && i < 3; i++) { string f = reels[i].File; if (reelPics.ContainsKey(f)) continue; Behind_(delegate { System.Windows.Media.Imaging.BitmapSource b = Thumb_.Of(f, 428, 240); if (b != null) Window.Dispatcher.BeginInvoke(new Action(delegate { reelPics[f] = b; })); }, delegate(string say) { /* the reel shows without its picture */ }); } }
        void Peek_()
        {
            Sense(); if (example) { if (loadRate <= 0) loadRate = 11800000; if (reels == null) reels = SampleReels(); if (rig == null) rig = SampleRig(); if (checks == null) checks = new List<Check>(); }
            else
            {
                if (palAccount == null) palAccount = Pals.Chosen(Folder); if (pals == null) ReadPals(); if (checks == null) LookAround(); if (reels != null) Frames_(); else if (!readingReels) { readingReels = true; string home = T.Home; Behind_(delegate { List<Reel_> l = Reels.All(home); Window.Dispatcher.BeginInvoke(new Action(delegate { readingReels = false; reels = l; Frames_(); })); }, delegate(string say) { readingReels = false; if (reels == null) reels = new List<Reel_>(); if (reels.Count == 0) reelShut = say; }); }
                if (rig == null && !rigged) { rigged = true; Behind_(delegate { BoxBox.Rig found; try { found = BoxBox.Rig.Here(); } catch (Exception) { found = new BoxBox.Rig(); } Window.Dispatcher.BeginInvoke(new Action(delegate { rig = found; shownAdvice = null; if (page == "advice") Advice_(); })); }, delegate(string say) { rig = new BoxBox.Rig(); shownAdvice = null; if (page == "advice") Advice_(); }); }
            }
            if (example) { bool other = staged_ == "parado" || staged_ == "muitos"; if (loads == null) loads = other ? SampleLoads(staged_) : SampleLoads(); if (pals == null) pals = other ? SamplePals(staged_) : SamplePals(); return; } if (Area.Film) ReadTrials(); bool stores = loads == null && !peeked; peeked = true; Behind_(delegate
            {
                bool lost = false; List<Loads.Load> l = null; Lan w = null; Cams c = null; try { if (stores) { double r; l = Loads.All(out r, false); } w = Lan.Now; c = Cams.Now; } catch (System.IO.IOException) { lost = true; } catch (UnauthorizedAccessException) { lost = true; } catch (InvalidOperationException) { lost = true; } Window.Dispatcher.BeginInvoke(new Action(delegate { leafLost = lost; peekDone = true; if (stores && loads == null) loadsLost = l == null; if (l != null && loads == null) loads = l; leafLan = w; leafCams = c; if (part_ != null && !finding) { Resettle_(); foreach (Leaf_ x in leaves) Tell_(x); } }));
            }, delegate(string say) { leafLost = peekDone = true; if (stores && loads == null) loadsLost = true; if (part_ != null && !finding) { Resettle_(); foreach (Leaf_ x in leaves) Tell_(x); } });
        }
        void Renew_(bool on) { if (example) return; if (renew == null) renew = new DispatcherTimerSlim(1000, delegate { if (part_ == null || finding || !Window.IsVisible || Window.WindowState == WindowState.Minimized) return; Resettle_(); foreach (Leaf_ x in leaves) Tell_(x); }); renew.Run(on); }
        sealed class DispatcherTimerSlim { readonly System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(); public DispatcherTimerSlim(int ms, Action a) { t.Interval = TimeSpan.FromMilliseconds(ms); t.Tick += delegate { a(); }; } public void Run(bool on) { if (on) t.Start(); else t.Stop(); } }

        /// The pages whose name, purpose or other names have these words, the closest first.
        internal static List<string[]> Seek_(string text, List<string[]> all)
        {
            Func<string, string> flat = delegate(string s) { return Talk.Plain(s ?? "").Replace("-", ""); }; string q = flat(text).Trim(); if (q == "") return new List<string[]>(); Func<string, bool> starts = delegate(string s) { return (" " + System.Text.RegularExpressions.Regex.Replace(s, "[^a-z0-9]+", " ")).Contains(" " + q); }; List<KeyValuePair<int, string[]>> l = new List<KeyValuePair<int, string[]>>(); for (int i = 0; i < all.Count; i++) { string[] p = all[i]; string name = flat(p[1]), calls, about; Calls.TryGetValue(p[0], out calls); Abouts.TryGetValue(p[0], out about); int n = name.StartsWith(q) ? 0 : starts(name) ? 1 : starts(flat(calls)) ? 2 : starts(flat(about)) ? 3 : q.Length > 2 && name.Contains(q) ? 4 : 9; if (n < 9) l.Add(new KeyValuePair<int, string[]>(n * 100 + i, p)); }
            l.Sort(delegate(KeyValuePair<int, string[]> a, KeyValuePair<int, string[]> b) { return a.Key.CompareTo(b.Key); }); if (l.Count > 6) l = l.GetRange(0, 6); return l.ConvertAll<string[]>(delegate(KeyValuePair<int, string[]> x) { return x.Value; });
        }
        void Find_()
        {
            TextBox box = Get<TextBox>("Find"); bool wrote = box.Text.Trim() != ""; Get<TextBlock>("FindHint").Visibility = If(box.Text == ""); { UIElementCollection keys = Get<StackPanel>("FindKeys").Children; ((TextBlock)((Border)keys[0]).Child).Text = wrote ? "Enter" : "Ctrl"; keys[1].Visibility = If(!wrote); } /* the key that opens the one that is lit */ if (loading || part_ == null) return; if (box.Text.Trim() == "") { if (finding) Open_(part_); return; } finding = true; List<string[]> found = Seek_(box.Text, All_()); if (found.Count > 5) found = found.GetRange(0, 5); if (config.Has("agent")) found.Add(new string[] { "?", Lang.T("Me pedir: ") + "“" + box.Text.Trim() + "”", "agent" }); Lay_(found, true, 0); if (leaves.Count > 0) Mark_(0);
        }
        /// Under the width they were drawn for, the pages shrink all together, as a picture does; the capsule has its own way of fitting.
        internal const double Drawn_ = 1240;
        /// How much smaller: never so much that the smallest words of the pages, 13 points, get under 11. In a narrower window the page takes the room there is instead.
        internal const double Words_least = 13; internal static double Shrunk_(double window) { return Math.Min(1, Math.Max(11 / Words_least, window / Drawn_)); }
        /// The bar keeps its size when the page is made smaller, so the page starts lower: its first line stays where it is in a wide window, and so does the fade. The margin over the page, and where the fade starts and ends in its own measures.
        internal static double[] Beneath_(double z) { double top = 86 - 96 * z, end = (90 - top) / z; return new double[] { top, end - 100 / z, end }; }
        /// Beside the menu, with no game: the whole sentence where it fits, and the short one instead of a cut one.
        string CornerWords_ { get { return Get<StackPanel>("StateWords").MaxWidth < 124 ? Lang.T("Sem jogo") : Lang.T("Nenhum jogo aberto"); } }
        void Zoom_(double window)
        {
            if (window < 1) return; double z = Shrunk_(window); Glass.Zoom = z; Grid veil = Get<Grid>("Veil"); ScaleTransform was = veil.LayoutTransform as ScaleTransform; if (z >= 1) { if (was != null) veil.LayoutTransform = null; } else if (was == null || Math.Abs(was.ScaleX - z) > .001) veil.LayoutTransform = new ScaleTransform(z, z);
            if (under_ != null && !under_.IsFrozen) { double[] at = Beneath_(z); veil.Margin = new Thickness(0, at[0], 0, 0); under_.StartPoint = new Point(0, at[1]); under_.EndPoint = new Point(0, at[2]); }
            double words = (window - Shut_wide) / 2 - 30 - 22 - 14; /* from the edge to the menu, without the margin, the dot and a gap */ Get<StackPanel>("StateAt").Visibility = If(words > 70); Get<StackPanel>("StateWords").MaxWidth = Math.Max(0, Math.Min(230, words)); if (last != null && last.Game == null && !last.Tuning && config.Has("games")) Say("StatusTitle", CornerWords_); // the limit is on the words: a row that is too wide would be cut in the middle of a letter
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
