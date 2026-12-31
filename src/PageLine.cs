using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace BoxBox
{
    /// What is behind the words of the line of pages. "a": a drawer of the same glass as the menu, held to the chosen word by a short neck, with a lit place under the page that is open. "b": a leaning board of times, with a yellow band on it.
    sealed class LineArt_ : FrameworkElement
    {
        static DependencyProperty P(string name) { return DependencyProperty.Register(name, typeof(double), typeof(LineArt_), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); }
        internal static readonly DependencyProperty FromProperty = P("From"), WideProperty = P("Wide"), AtProperty = P("At"), SpanProperty = P("Span"), NeckProperty = P("Neck"); /* the board, the page that is open inside of it, and the word of the menu it hangs from */ internal string Way = "a"; internal List<double> Seams = new List<double>();
        internal const double Top = 6, High = 32, Lean = 7; double V(DependencyProperty p) { return (double)GetValue(p); }
        Brush Ink(string n) { return TryFindResource(n) as Brush ?? Brushes.Gray; }
        /// Whether the words are light here: it is the palette in use that says it, and not the window.
        internal static bool Dim(FrameworkElement e) { SolidColorBrush b = e.TryFindResource("Text") as SolidColorBrush; return b == null || b.Color.R + b.Color.G + b.Color.B > 382; }
        /// The glass of the menu, as it looks with nothing behind it: opaque enough for what scrolls under it never to touch the words.
        static Brush Body(bool night, bool neck = false) { LinearGradientBrush b = night ? new LinearGradientBrush(Color.FromArgb(250, 0x31, 0x32, 0x36), Color.FromArgb(250, 0x29, 0x2A, 0x2E), 90) : new LinearGradientBrush(Color.FromArgb(250, 0xEE, 0xEE, 0xF1), Color.FromArgb(250, 0xE8, 0xE8, 0xEC), 90); if (neck && night) { b.GradientStops.Insert(0, new GradientStop(Color.FromArgb(250, 0x52, 0x53, 0x59), 0)); b.GradientStops[1].Offset = .3; } /* the neck is under the shadow of the menu: it starts lighter, to be seen as one piece with it */ b.Freeze(); return b; }
        static Geometry Leaning(double l, double r, double top, double foot, double lean) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(l + lean, top), true, true); c.LineTo(new Point(r + lean, top), true, true); c.LineTo(new Point(r - lean, foot), true, true); c.LineTo(new Point(l - lean, foot), true, true); } g.Freeze(); return g; }
        /// The pill and its neck in one piece, with the two inner corners round.
        static Geometry Hung(double l, double w, double neck) { double t = Top, f = Top + High, r = High / 2, n = 20, k = Top; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(l + r, t), true, true); neck = Math.Max(l + r + n + k, Math.Min(l + w - r - n - k, neck)); if (w > 2 * (r + n + k)) { c.LineTo(new Point(neck - n - k, t), true, true); c.QuadraticBezierTo(new Point(neck - n, t), new Point(neck - n, 0), true, true); c.LineTo(new Point(neck - n, -4), true, true); c.LineTo(new Point(neck + n, -4), true, true); c.LineTo(new Point(neck + n, 0), true, true); c.QuadraticBezierTo(new Point(neck + n, t), new Point(neck + n + k, t), true, true); } c.LineTo(new Point(l + w - r, t), true, true); c.ArcTo(new Point(l + w - r, f), new Size(r, r), 0, true, SweepDirection.Clockwise, true, true); c.LineTo(new Point(l + r, f), true, true); c.ArcTo(new Point(l + r, t), new Size(r, r), 0, true, SweepDirection.Clockwise, true, true); } g.Freeze(); return g; }
        protected override void OnRender(DrawingContext d)
        {
            double l = V(FromProperty), w = V(WideProperty), at = l + V(AtProperty), span = V(SpanProperty); if (w < 40) return; double t = Top, f = Top + High;
            if (Way == "a") { d.DrawGeometry(Body(Dim(this), true), null, Hung(l, w, V(NeckProperty))); if (span > 0) d.DrawRoundedRectangle(Ink("Chosen"), null, new Rect(at, t + 3, span, High - 6), (High - 6) / 2, (High - 6) / 2); return; }
            d.DrawGeometry(Body(Dim(this)), null, Leaning(l, l + w, t, f, Lean)); Pen thin = new Pen(Ink("Line"), 1); foreach (double s in Seams) if (span <= 0 || Math.Abs(l + s - at) > 2 && Math.Abs(l + s - at - span) > 2) d.DrawLine(thin, new Point(l + s + Lean * .55, t + 8), new Point(l + s - Lean * .55, f - 8));
            if (span <= 0) return; d.DrawGeometry(Ink("Chosen"), null, Leaning(at, at + span, t, f, Lean)); d.DrawGeometry(Ink("Accent"), null, Leaning(at, at + 4, t, f, Lean));
        }
    }

    /// The thin line under the menu: the names of the pages of the part that is open, each one click away. It is turned off until the person says yes to it.
    sealed partial class Ui
    {
        internal static string LineDraft_ = "a"; /* the drawer that the person chose; "": none, "b": the other one, only for pictures and tests */ static bool Line_On { get { return LineDraft_ != ""; } }
        const double Line_high = 40, Line_top = 68; StackPanel line_; LineArt_ lineArt_; string lineFor_, lineTab_; static ControlTemplate lineLook_; readonly List<LineCell_> lineCells_ = new List<LineCell_>(); bool lineBusy_;
        sealed class LineCell_ { public string Id; public Button Face; public TextBlock Sign, Name, Tell; public FrameworkElement Dot; public bool Live; }
        /// How much lower the pages start, so that nothing passes behind the line.
        static double Line_room { get { return Line_On ? Line_high : 0; } }
        /// With the big menu open the line is the first thing in it: the tiles start under it.
        static double Line_in { get { return Line_On ? 34 : 0; } } static double Roof_ { get { return 61 + Line_in; } }
        string PageHere_ { get { return page == "settings" ? "#" + part : page; } }

        /// What is going on in a page now, short enough for the line: null when there is nothing the person would want to know from here.
        string LineLive_(string id)
        {
            Stats s = last; switch (id)
            {
                case "machine": return s != null && s.CpuTemp > 0 ? s.CpuTemp.ToString("0") + "°" : null;
                case "now": return s != null && s.Game != null && s.Fps > 0 ? s.Fps.ToString("0") + " FPS" : null;
                case "alerts": case "loads": case "bench": return s == null ? null : Going_(id);
                case "free": { List<Freebie> l = Free_(); return l == null || l.Count == 0 ? null : l.Count.ToString(); }
                case "friends": { int n = Here_().Count; return n == 0 ? null : n.ToString(); }
                default: return null;
            }
        }
        /// The second line of the board: what is going on, or else what the page is for.
        string LineTell_(string id, out bool live)
        {
            string s = LineLive_(id); live = s != null; if (live) return id == "machine" ? s.Replace("°", " °C") : id == "alerts" ? s + " " + (s == "1" ? Lang.T("aberto") : Lang.T("abertos")) : id == "free" ? s + " " + Lang.T("para pegar") : id == "friends" ? s + " online" : s; if (id == "hud") return Hud.Levels[Math.Max(0, Math.Min(Hud.Levels.Length - 1, config.Overlay))]; string say; return LineWords_.TryGetValue(id, out say) ? say : "";
        }
        internal static readonly Dictionary<string, string> LineWords_ = new Dictionary<string, string> {
            { "talk", Lang.T("Texto ou voz") }, { "tasks", Lang.T("Hora marcada") }, { "mind", Lang.T("O que eu sei") }, { "models", Lang.T("IA no seu PC") }, { "trial", Lang.T("Passo a passo") }, { "now", Lang.T("Sem jogo") }, { "alerts", Lang.T("Tudo certo") }, { "games", Lang.T("Seus jogos") }, { "loads", Lang.T("Nada baixando") }, { "friends", Lang.T("Ninguém online") }, { "player", Lang.T("Contas e horas") }, { "free", Lang.T("Nada agora") }, { "bench", Lang.T("Compare o FPS") }, { "reels", Lang.T("Vídeos e fotos") }, { "machine", Lang.T("Energia e calor") }, { "controls", Lang.T("Tela e som") }, { "cloak", Lang.T("Cobre a tela") }, { "desk", Lang.T("Teclado e mouse") }, { "advice", Lang.T("O que melhorar") }, { "memory", Lang.T("Quedas e causas") }, { "day", Lang.T("Agenda e notas") }, { "net", Lang.T("Quem está nela") }, { "cams", Lang.T("Imagem ao vivo") }, { "#general", Lang.T("Abrir e guardar") }, { "#agent", Lang.T("O que ele pode") }, { "#assist", Lang.T("Quem pensa") }, { "#links", Lang.T("Celular e casa") }, { "#areas", Lang.T("Ligar e desligar") } };

        LineCell_ LineCell(string id, string name)
        {
            LineCell_ x = new LineCell_(); x.Id = id; Button b = x.Face = new Button(); b.Tag = id; b.Cursor = Cursors.Hand; b.Height = LineArt_.High; b.SetResourceReference(FrameworkElement.FocusVisualStyleProperty, "Focus"); b.Template = lineLook_ ?? (lineLook_ = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"Button\"><Grid Background=\"Transparent\"><ContentPresenter Margin=\"{TemplateBinding Padding}\" HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\" VerticalAlignment=\"Center\"/></Grid></ControlTemplate>")); AutomationProperties.SetName(b, name);
            x.Name = new TextBlock(); x.Name.Text = name; x.Name.FontSize = 13; x.Name.VerticalAlignment = VerticalAlignment.Center; x.Tell = new TextBlock(); x.Tell.VerticalAlignment = VerticalAlignment.Center;
            if (LineDraft_ == "b") { StackPanel two = new StackPanel(); x.Name.LineHeight = 15; x.Tell.LineHeight = 13; x.Name.LineStackingStrategy = x.Tell.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; x.Tell.FontSize = 11; two.Children.Add(x.Name); two.Children.Add(x.Tell); b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Content = two; }
            else
            {
                StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; string glyph; x.Sign = new TextBlock(); x.Sign.Style = (Style)Window.Resources["Glyph"]; x.Sign.Text = WayGlyphs.TryGetValue(id, out glyph) ? glyph : ""; x.Sign.FontSize = 13; x.Sign.Margin = new Thickness(0, 1, 7, 0); x.Sign.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(x.Sign); x.Name.Margin = new Thickness(0, 0, 0, 1); row.Children.Add(x.Name);
                System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse(); dot.Width = dot.Height = 6; dot.Margin = new Thickness(7, 1, 0, 0); dot.VerticalAlignment = VerticalAlignment.Center; dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Accent"); x.Dot = dot; row.Children.Add(dot); x.Tell.FontSize = 12; x.Tell.FontWeight = FontWeights.SemiBold; x.Tell.Margin = new Thickness(6, 0, 0, 1); row.Children.Add(x.Tell); b.HorizontalContentAlignment = HorizontalAlignment.Center; b.Content = row;
            }
            b.MouseEnter += delegate { LineInk_(x); }; b.MouseLeave += delegate { LineInk_(x); }; b.Click += delegate { bool held = b.IsKeyboardFocused; To_(id); PageLine_(); if (held) b.Focus(); }; return x;
        }
        void PageLine_()
        {
            if (!Line_On || lineBusy_) return; Grid root = Get<Grid>("Root"); if (line_ == null)
            {
                Get<FrameworkElement>("Deck").Margin = new Thickness(0, 14 + Line_in, 0, 0);
                line_ = new StackPanel(); line_.Orientation = Orientation.Horizontal; line_.HorizontalAlignment = HorizontalAlignment.Left; line_.VerticalAlignment = VerticalAlignment.Top; line_.Margin = new Thickness(0, Line_top + LineArt_.Top, 0, 0); line_.RenderTransform = new TranslateTransform(); KeyboardNavigation.SetTabNavigation(line_, KeyboardNavigationMode.Once); KeyboardNavigation.SetDirectionalNavigation(line_, KeyboardNavigationMode.Cycle); System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(line_, true);
                lineArt_ = new LineArt_(); lineArt_.Way = LineDraft_; lineArt_.IsHitTestVisible = false; lineArt_.VerticalAlignment = VerticalAlignment.Top; lineArt_.Height = LineArt_.Top + LineArt_.High; lineArt_.Margin = new Thickness(0, Line_top, 0, 0);
                FrameworkElement shade = Get<FrameworkElement>("Shade"); foreach (FrameworkElement f in new FrameworkElement[] { lineArt_, line_ }) { if (Grid.GetRowSpan(shade) > 1) Grid.SetRowSpan(f, Grid.GetRowSpan(shade)); root.Children.Insert(root.Children.IndexOf(shade), f); } /* the big menu and its shade go over it */
            }
            string open = part_ ?? soon_; bool was = line_.IsVisible; double window = root.ActualWidth; if (window < 1) return; /* the click on a part shows its pages at once, over the panel that is still growing: before choosing one is when the person needs to know what there is */ Panel.SetZIndex(line_, open == null ? 0 : 6); Panel.SetZIndex(lineArt_, open == null ? 0 : 5);
            lineBusy_ = true; try
            {
                string tab = open ?? TabOf(page), now = tab; List<string[]> l = tab == "mine" ? List__(tab) : Under(tab); line_.Visibility = lineArt_.Visibility = If(l.Count > 0); if (l.Count == 0) return; double limit = open == null ? window - 32 : Panel_(window, Colonnade.Cols(window, List__(tab).Count, false, tab), false) - 24; foreach (string[] p in l) now += "|" + p[0] + p[1]; bool fresh = now != lineFor_, other = lineTab_ != null && lineTab_ != tab; if (fresh)
                {
                    lineFor_ = now; line_.Children.Clear(); lineCells_.Clear(); foreach (string[] p in l) { LineCell_ x = LineCell(p[0], p[1]); lineCells_.Add(x); line_.Children.Add(x.Face); }
                }
                lineTab_ = tab; int step = 0; double wide; do { foreach (LineCell_ x in lineCells_) LineSay_(x, step); Stale_(line_); line_.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); wide = line_.DesiredSize.Width; } while (wide + 2 * LinePad_ > limit && ++step < 4);
                StackPanel nav = Get<StackPanel>("Nav"); nav.UpdateLayout(); double bar = Shut_wide, left = (window - bar) / 2, neck = window / 2; Button word = ways_.Find(delegate(Button b) { return (string)b.Tag == tab; }); if (word != null && word.ActualWidth > 0) neck = left + 7 + word.TransformToAncestor(nav).Transform(new Point()).X + word.ActualWidth / 2;
                double whole = wide + 2 * LinePad_, from = Math.Round(LineFrom_(window, left, bar, whole, neck)), at = LinePad_, span = 0; List<double> seams = new List<double>(); double x_ = LinePad_; foreach (LineCell_ x in lineCells_) { double w = x.Face.DesiredSize.Width; if (x.Id == PageHere_) { at = x_; span = w; } if (x_ > LinePad_) seams.Add(x_); x_ += w; }
                bool moves = Moves && was && Window.IsVisible; lineArt_.Seams = seams; Act_(LineArt_.FromProperty, from, moves); Act_(LineArt_.WideProperty, whole, moves); Act_(LineArt_.NeckProperty, neck, moves); Act_(LineArt_.AtProperty, at, moves); Act_(LineArt_.SpanProperty, span, moves); lineArt_.InvalidateVisual(); ((TranslateTransform)line_.RenderTransform).X = from + LinePad_;
                if (fresh && other && moves) for (int i = 0; i < lineCells_.Count; i++) Glide.Come(lineCells_[i].Face, 0, -4, Math.Min(i, 5) * 14, Glide.Quick); /* they come down from the menu, one just after the other */ AutomationProperties.SetName(line_, Lang.T("Páginas desta parte"));
            }
            finally { lineBusy_ = false; }
        }
        /// What changed inside does not reach the one outside until the next layout: measured before that, it would answer with the width of before.
        static void Stale_(DependencyObject o) { UIElement u = o as UIElement; if (u != null) u.InvalidateMeasure(); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Stale_(VisualTreeHelper.GetChild(o, i)); }
        static double LinePad_ { get { return LineDraft_ == "b" ? 0 : 3; } }
        /// Under the word it belongs to, without leaving the width of the menu; a line wider than the menu stays in the middle of the window.
        internal static double LineFrom_(double window, double left, double bar, double whole, double neck) { return whole >= bar ? (window - whole) / 2 : Math.Max(left, Math.Min(left + bar - whole, neck - whole / 2)); }
        void Act_(DependencyProperty p, double to, bool moves) { double from = (double)lineArt_.GetValue(p); if (Math.Abs(from - to) < .5) return; Glide.Halt(lineArt_, p); lineArt_.SetValue(p, to); if (moves) Glide.Run(lineArt_, p, from, to, 0, Glide.Panel, Glide.Swift, null); }
        /// step: how much is left out for everything to fit. The names are never cut: first go the signs of the other pages, then the air between them.
        void LineSay_(LineCell_ x, int step)
        {
            bool on = x.Id == PageHere_, live; string say; if (LineDraft_ == "b") { say = LineTell_(x.Id, out live); x.Tell.Text = say; x.Tell.Visibility = If(step < 2 || on || live); x.Face.Padding = new Thickness(step == 0 ? 17 : step == 1 ? 13 : step == 2 ? 11 : 9, 0, step == 0 ? 20 : step == 1 ? 15 : step == 2 ? 11 : 8, 0); }
            else { say = LineLive_(x.Id); live = say != null; bool waits = x.Id == "alerts" && live; x.Tell.Text = say ?? ""; x.Tell.Visibility = If(live); x.Dot.Visibility = If(waits); x.Tell.Margin = new Thickness(waits ? 5 : 6, 0, 0, 1); x.Sign.Visibility = If(step == 0 || on && step < 3); double air = step < 2 ? 12 : step == 2 ? 10 : 8; x.Face.Padding = new Thickness(air, 0, air, 0); }
            x.Live = live; AutomationProperties.SetHelpText(x.Face, say ?? ""); LineInk_(x);
        }
        /// The page that is open is the only one in the strong ink.
        void LineInk_(LineCell_ x)
        {
            bool on = x.Id == PageHere_, strong = on || x.Face.IsMouseOver; x.Name.SetResourceReference(TextBlock.ForegroundProperty, strong ? "Text" : "SoftText"); x.Name.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal; if (x.Sign != null) x.Sign.SetResourceReference(TextBlock.ForegroundProperty, on && LineArt_.Dim(x.Face) ? "Accent" : strong ? "Text" : "SoftText"); x.Tell.SetResourceReference(TextBlock.ForegroundProperty, x.Live ? "Text" : "SoftText");
            AutomationProperties.SetItemStatus(x.Face, on ? Lang.T("selecionada") : ""); KeyboardNavigation.SetTabIndex(x.Face, on ? 0 : 1);
        }
    }
}
