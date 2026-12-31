using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace BoxBox
{
    /// The drawing of a choice made of blocks. Kept beside the item, so that its value and its name stay free.
    public static class Tile
    {
        public static readonly DependencyProperty GlyphProperty = DependencyProperty.RegisterAttached("Glyph", typeof(string), typeof(Tile), new PropertyMetadata(""));
        /// One line under the name: what this choice does.
        public static readonly DependencyProperty NoteProperty = DependencyProperty.RegisterAttached("Note", typeof(string), typeof(Tile), new PropertyMetadata(""));
        public static string GetNote(DependencyObject o) { return (string)o.GetValue(NoteProperty); } public static void SetNote(DependencyObject o, string v) { o.SetValue(NoteProperty, v); }
        public static string GetGlyph(DependencyObject o) { return (string)o.GetValue(GlyphProperty); } public static void SetGlyph(DependencyObject o, string v) { o.SetValue(GlyphProperty, v); }
    }

    /// One row: a drawing, the words and the control. When the control does not fit beside the words, it goes under them.
    public sealed class Fit : Panel
    {
        public const double Mark = 34, Gap = 20; bool under;
        FrameworkElement Control { get { return (FrameworkElement)Children[0]; } } FrameworkElement Words { get { return (FrameworkElement)Children[1]; } } FrameworkElement Glyph { get { return Children.Count > 2 ? (FrameworkElement)Children[2] : null; } }
        protected override Size MeasureOverride(Size s)
        {
            double left = 0; if (Glyph != null) { Glyph.Measure(new Size(Mark, double.PositiveInfinity)); left = Mark; } Size free = new Size(double.PositiveInfinity, double.PositiveInfinity); Control.Measure(free); double wide = double.IsInfinity(s.Width) ? 4000 : s.Width, side = Control.DesiredSize.Width; Panel p = Words as Panel; double title = 0; if (p != null && p.Children.Count > 0) { p.Children[0].Measure(free); title = p.Children[0].DesiredSize.Width; }
            double room = wide - left - side - (side > 0 ? Gap : 0); under = side > 0 && room < Math.Max(title, p != null && p.Children.Count > 1 && p.Children[1].Visibility == Visibility.Visible ? 150 : 0); if (under) { Control.Measure(new Size(Math.Max(0, wide - left), double.PositiveInfinity)); room = wide - left; } Words.Measure(new Size(Math.Max(0, room), double.PositiveInfinity));
            double high = under ? Words.DesiredSize.Height + 9 + Control.DesiredSize.Height : Math.Max(Words.DesiredSize.Height, Control.DesiredSize.Height); return new Size(double.IsInfinity(s.Width) ? left + Words.DesiredSize.Width + side + Gap : s.Width, Math.Max(high, Glyph == null ? 0 : Glyph.DesiredSize.Height));
        }
        protected override Size ArrangeOverride(Size s)
        {
            double left = Glyph == null ? 0 : Mark, side = Control.DesiredSize.Width, words = Words.DesiredSize.Height; if (under) { Words.Arrange(new Rect(left, 0, Math.Max(0, s.Width - left), words)); Control.Arrange(new Rect(left, words + 9, Math.Min(side, Math.Max(0, s.Width - left)), Control.DesiredSize.Height)); if (Glyph != null) Glyph.Arrange(new Rect(0, 0, Mark, words)); return s; }
            Words.Arrange(new Rect(left, 0, Math.Max(0, s.Width - left - side - (side > 0 ? Gap : 0)), s.Height)); Control.Arrange(new Rect(s.Width - side, 0, side, s.Height)); if (Glyph != null) Glyph.Arrange(new Rect(0, 0, Mark, s.Height)); return s;
        }
    }

    /// The colors of a light, as slices of a small disc. None of its own: the whole rainbow.
    public sealed class Swatch : FrameworkElement
    {
        static readonly string[] rainbow = { "#FF3B30", "#FFCC00", "#34C759", "#32ADE6", "#AF52DE" }; public static readonly DependencyProperty ColorsProperty = DependencyProperty.Register("Colors", typeof(string[]), typeof(Swatch), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender)); public string[] Colors { get { return (string[])GetValue(ColorsProperty); } set { SetValue(ColorsProperty, value); } }
        protected override void OnRender(DrawingContext d)
        {
            string[] c = Colors == null || Colors.Length == 0 ? rainbow : Colors; double r = Math.Min(ActualWidth, ActualHeight) / 2, each = 2 * Math.PI / c.Length; Point m = new Point(ActualWidth / 2, ActualHeight / 2); for (int i = 0; i < c.Length; i++)
            {
                SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c[i])); if (c.Length == 1) { d.DrawEllipse(b, null, m, r, r); return; } PathFigure f = new PathFigure(); f.IsClosed = true; f.StartPoint = m; double a = i * each - .02, z = (i + 1) * each + .02; f.Segments.Add(new LineSegment(new Point(m.X + r * Math.Sin(a), m.Y - r * Math.Cos(a)), false)); f.Segments.Add(new ArcSegment(new Point(m.X + r * Math.Sin(z), m.Y - r * Math.Cos(z)), new Size(r, r), 0, each > Math.PI, SweepDirection.Clockwise, false)); PathGeometry g = new PathGeometry(); g.Figures.Add(f); d.DrawGeometry(b, null, g);
            }
        }
    }

    /// Things side by side; what does not fit goes to the next line instead of being cut.
    public sealed class Flow : StackPanel
    {
        List<List<UIElement>> Lines(double wide) { List<List<UIElement>> all = new List<List<UIElement>>(); double x = 0; foreach (UIElement e in Children) { if (e.Visibility == Visibility.Collapsed) continue; double w = e.DesiredSize.Width; if (all.Count == 0 || x + w > wide + .5) { all.Add(new List<UIElement>()); x = -((FrameworkElement)e).Margin.Left; } all[all.Count - 1].Add(e); x += w; } return all; }
        static double High(List<UIElement> l) { double h = 0; foreach (UIElement e in l) h = Math.Max(h, e.DesiredSize.Height); return h; }
        protected override Size MeasureOverride(Size s) { foreach (UIElement e in Children) e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double wide = 0, high = 0; foreach (List<UIElement> l in Lines(s.Width)) { double w = -((FrameworkElement)l[0]).Margin.Left; foreach (UIElement e in l) w += e.DesiredSize.Width; wide = Math.Max(wide, w); high += High(l) + (high > 0 ? 8 : 0); } return new Size(Math.Min(wide, s.Width), high); }
        protected override Size ArrangeOverride(Size s) { double y = 0; foreach (List<UIElement> l in Lines(s.Width)) { double x = 0, h = High(l); foreach (UIElement e in l) { double back = x == 0 ? ((FrameworkElement)e).Margin.Left : 0; e.Arrange(new Rect(x - back, y, e.DesiredSize.Width, h)); x += e.DesiredSize.Width - back; } y += h + 8; } return s; }
    }


    /// A temperature as an arc that slides to its place, with the ceiling marked on it. The number is the biggest thing on its page.
    public sealed class HeatDial : FrameworkElement
    {
        const double Low = 30, High = 105; static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(HeatDial), new FrameworkPropertyMetadata(Low, FrameworkPropertyMetadataOptions.AffectsRender));
        double now = -1, cap; string under = "", name = "", ink = "Cpu"; bool hot;
        bool told; public void Set(string title, double t, double ceiling, string more, string color, bool warm) { if (Math.Abs(t - now) < .5 && cap == ceiling && under == more && hot == warm && name == title) return; bool same = Math.Abs(t - now) < .5; name = title; now = t; cap = ceiling; under = more ?? ""; ink = color; hot = warm; if (!same) { double to = Math.Max(Low, Math.Min(High, t)); if (told && Glide.Watched) Glide.To(this, AtProperty, to, .4, Glide.Long); else { Glide.Halt(this, AtProperty); SetValue(AtProperty, to); } told = true; } AutomationProperties.SetName(this, title + ": " + (t > 0 ? t.ToString("0") + " °C" : Lang.T("sem leitura")) + ". " + under); InvalidateVisual(); }
        FormattedText Words(string s, double size, string color, bool display, FontWeight w) { return new FormattedText(s, Lang.Culture, FlowDirection.LeftToRight, new Typeface(new FontFamily(display ? "Segoe UI Variable Display, Segoe UI" : "Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, w, FontStretches.Normal), size, TryFindResource(color) as Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, r = Math.Min(w / 2, (h + 8) / 1.72) - 12; if (r < 30) return; Point c = new Point(w / 2, r + 12); double at = (double)GetValue(AtProperty); Func<double, double> turn = delegate(double t) { return -135 + 270 * Math.Max(0, Math.Min(1, (t - Low) / (High - Low))); };
            Arc(d, c, r, -135, 135, "Fill", 12); if (now > 0) Arc(d, c, r, -135, Math.Max(-133, turn(at)), hot ? "Hot" : ink, 12);
            if (cap > Low && cap < High) { double a = turn(cap) * Math.PI / 180; Pen p = new Pen(TryFindResource("Text") as Brush, 3); p.StartLineCap = p.EndLineCap = PenLineCap.Round; d.DrawLine(p, On(c, r - 13, a), On(c, r + 9, a)); FormattedText l = Words(cap.ToString("0") + "°", 13, "SoftText", false, FontWeights.SemiBold); Point q = On(c, r - 27, a); d.DrawText(l, new Point(q.X - l.Width / 2, q.Y - l.Height / 2)); }
            FormattedText big = Words(now > 0 ? now.ToString("0") + "°" : "–", r * .62, "Text", true, FontWeights.Light), top = Words(name, 13, "SoftText", false, FontWeights.SemiBold), low = Words(under, 13, "SoftText", false, FontWeights.Normal); d.DrawText(big, new Point(c.X - big.Width / 2 + 3, c.Y - big.Height / 2)); d.DrawText(top, new Point(c.X - top.Width / 2, c.Y - big.Height / 2 - 10)); d.DrawText(low, new Point(c.X - low.Width / 2, c.Y + big.Height / 2 - 4));
        }
        static Point On(Point c, double r, double a) { return new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)); }
        void Arc(DrawingContext d, Point c, double r, double from, double to, string color, double thick) { double k = Math.PI / 180; Pen p = new Pen(TryFindResource(color) as Brush, thick); p.StartLineCap = p.EndLineCap = PenLineCap.Round; PathFigure f = new PathFigure(); f.StartPoint = On(c, r, from * k); f.Segments.Add(new ArcSegment(On(c, r, to * k), new Size(r, r), 0, to - from > 180, SweepDirection.Clockwise, true)); PathGeometry g = new PathGeometry(); g.Figures.Add(f); d.DrawGeometry(null, p, g); }
    }

    /// Thirty days side by side, with one mark for each failure. What would take a paragraph is seen at once: when they came together and when they stopped.
    public sealed class Falls : FrameworkElement
    {
        public const int Days = 30; List<Failure> all = new List<Failure>(); DateTime end; double over = -1; public Falls() { Glide.Reveal(this); }
        internal static string Ink(string kind) { return kind == "blue" || kind == "black" ? "Bad" : kind == "driver" ? "Hot" : kind == "disk" ? "Gpu" : "SoftText"; }
        Dictionary<string, Day> used; /* with no failure, what each day has is how long it was watched */
        public void Set(List<Failure> l, DateTime today, Dictionary<string, Day> days) { all = l; used = days; end = today.Date; InvalidateVisual(); }
        double Hours(DateTime day) { Day x; return used != null && used.TryGetValue(day.ToString("yyyy-MM-dd"), out x) && x != null ? x.Seconds / 3600 : 0; }
        protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e) { over = e.GetPosition(this).X; InvalidateVisual(); } protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e) { over = -1; InvalidateVisual(); }
        FormattedText Words(string s, string color) { return new FormattedText(s, Lang.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 13, TryFindResource(color) as Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight - 24; if (w < 100 || h < 20 || end == DateTime.MinValue) return; /* drawn before it was told anything */ d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight)); double step = w / Days, wide = Math.Min(24, step - 5); int at = over < 0 ? -1 : (int)(over / step), here = 0, high = 4; foreach (Failure f in all) high = Math.Max(high, all.FindAll(delegate(Failure g) { return g.When.Date == f.When.Date; }).Count); high = Math.Min(high, Math.Max(1, (int)(h / 11))); double each = (h - 6) / high; // the fullest day fills the height, so that few falls are still read from afar
            bool told_ = false; double longest = 1; if (used != null) for (int i = 0; i < Days; i++) longest = Math.Max(longest, Hours(end.AddDays(i - Days + 1)));
            for (int i = 0; i < Days; i++)
            {
                DateTime day = end.AddDays(i - Days + 1); double x = i * step + (step - wide) / 2; List<Failure> l = all.FindAll(delegate(Failure f) { return f.When.Date == day; }); l.Sort(delegate(Failure a, Failure b) { return string.CompareOrdinal(Ink(a.Kind), Ink(b.Kind)); }); if (i == at) here = l.Count; if (i == at) d.DrawRoundedRectangle(TryFindResource("Fill") as Brush, null, new Rect(x - 2, 0, wide + 4, h), 6, 6); d.DrawRoundedRectangle(TryFindResource(l.Count > 0 ? "SoftText" : "Track") as Brush, null, new Rect(x, h - 3, wide, 3), 1.5, 1.5);
                double hours = Hours(day); if (hours > 0) { double tall = Math.Max(6, (h - 28) * hours / longest); bool top = hours >= longest - .001 && at < 0 && !told_; d.PushOpacity(i == at || top ? .95 : .5); d.DrawRoundedRectangle(TryFindResource("SoftText") as Brush, null, new Rect(x, h - 5 - tall, wide, tall), 4, 4); d.Pop(); if (top) { told_ = true; FormattedText t = Words(hours.ToString("0.0", Lang.Culture) + " h", "Text"); d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, x + wide / 2 - t.Width / 2)), h - 5 - tall - 19)); } }
                int n = Math.Min(high, l.Count); for (int k = 0; k < n; k++) d.DrawRoundedRectangle(TryFindResource(Ink(l[k].Kind)) as Brush, null, new Rect(x, h - 6 - (k + 1) * each + 3, wide, Math.Max(4, each - 3)), 4, 4);
                if (at < 0 && (i == 0 || i == Days / 2 || i == Days - 1)) { FormattedText t = Words(i == Days - 1 ? Lang.T("Hoje") : day.ToString(Lang.F("d 'de' MMM"), Lang.Culture).TrimEnd('.'), "SoftText"); d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, x + wide / 2 - t.Width / 2)), h + 6)); }
            }
            if (at >= 0 && at < Days) { FormattedText t = Words(end.AddDays(at - Days + 1).ToString(Lang.F("d 'de' MMM"), Lang.Culture).TrimEnd('.') + ": " + (used == null ? here.ToString() : Hours(end.AddDays(at - Days + 1)).ToString("0.0", Lang.Culture) + Lang.T(" h de jogo")), "Text"); d.DrawText(t, new Point(Math.Max(0, Math.Min(w - t.Width, (at + .5) * step - t.Width / 2)), h + 6)); }
        }
    }

    /// The window: the pieces every page is made of. A row says what it is with a drawing and a name; the explanation is one touch away.
    sealed partial class Ui
    {
        static Dictionary<string, string> signs;
        /// The drawing of a row, by its name.
        internal static string Sign(string name)
        {
            if (signs == null)
            {
                signs = new Dictionary<string, string>(); string[] all = {
                    "Box Box no comando do mouse", "\uE962", "Mira", "\uE81D", "Mudo", "\uE74F", "Mesma luz da mesa", "\uE790", "Luz do mouse", "\uE706", "Cor", "\uE790", "Tempo de uma volta", "\uE823", "Intensidade", "\uE706", "Avisar quando carregar", "\uE83F", "Nível do aviso", "\uE9D9", "Gravar no mouse", "\uE74E", "Levar as macros", "\uE765", "Não desligue o mouse", "\uE7BA", "Devolver o que o mouse tinha", "\uE7A7", "Trazer do G HUB", "\uE896", "Perfil para qual programa?", "\uE8B7", "Macros dentro de jogos", "\uE7FC", "Mesma espera em todos", "\uE823", "Cor das luzes", "\uE790", "Sensibilidade", "\uE7C9", "Taxa de resposta", "\uEC4A", "Desfazer as escolhas", "\uE7A7", "Avisar com pouca bateria", "\uEA8F", "Volume de entrada", "\uE720", "Mudo no Windows", "\uE74F", "Mudo no aparelho", "\uE74F", "Padrão de captação", "\uE9E9", "Ganho", "\uE9D9", "Volume do fone", "\uE7F6", "Ouvir a própria voz", "\uE8BD", "Conferir o microfone", "\uE9D2",
                    "Abrir com o Windows", "\uE7E8", "Senha da capa", "\uE8D7", "Windows Hello", "\uE928", "Chave no celular", "\uE8EA", "Celular ligado ao Box Box", "\uE8EA", "Login do Windows", "\uE7EF", "Cobrir sozinha", "\uE823", "Descansar no lugar da suspensão", "\uE708", "Apagar a tela", "\uE7F4", "Tampa fechada", "\uE7F8", "Relógio", "\uE823", "Recado", "\uE70B", "O que está em andamento", "\uE9D5", "Fotografar quem mexer", "\uE722", "Avisar na capa", "\uE7BA", "Mandar para o meu celular", "\uE8EA", "Apagar sozinha depois de", "\uE74D", "Onde guardar as fotos", "\uE8B7", "Quando fazer isso", "\uE823", "Acordar os computadores da casa pelo celular", "\uE7E8", "Mostrar na barra de tarefas", "\uE90E", "Ao sair da tomada", "\uE83F", "Guardar o jeito de agora", "\uE74E", "Brilho", "\uE706", "Brilho geral", "\uE706", "Taxa de atualização", "\uE7F4", "Tom da tela", "\uE790", "Só à noite", "\uE708", "Volume", "\uE767", "Wi-Fi", "\uE701", "Bluetooth", "\uE702", "Travar a tecla Windows", "\uE72E", "Teste do processador", "\uEC4A", "Planilhas das partidas", "\uE8B7",
                    "Ditar em qualquer programa", "\uE720", "Arrumar a pontuação com a IA", "\uE8D2", "Avisar quando sair driver novo", "\uEA8F", "Memória da placa", "\uE964", "Limite de energia", "\uE945", "Modo Jogo", "\uE7FC", "Acalmar programas de fundo", "\uE708", "Abrir o ThrottleStop junto", "\uE8A7", "Usar o undervolt nos jogos", "\uE945", "Termostato do processador", "\uE9CA", "Limite da carga", "\uE83F", "Modo de energia", "\uE945", "Ventoinhas", "\uE9CA", "Modo estabilidade", "\uEA18",
                    "Atalho", "\uE765", "Deixar sempre aberto", "\uE718", "Mostrar o meu cursor", "\uE962", "Velocidade", "\uEC4A", "Olhar uma imagem da janela", "\uE7B3", "Outros programas e sites", "\uE72E", "Ensinar uma tarefa", "\uE7BE", "Comprar", "\uE7BF", "Usar o terminal", "\uE756", "Comandos que já rodaram", "\uE81C",
                    "Quem pensa", "\uE99A", "Chave", "\uE8D7", "Pôr mais uma", "\uE710", "Endereço", "\uE71B", "Modelo", "\uE950", "Aprender com a conversa", "\uE82D", "Guardar as conversas antigas", "\uE81C", "Usar o que foi dito por perto", "\uE720", "Procurar outros", "\uE721", "Onde guardar", "\uE8B7", "Responder com um jogo aberto", "\uE7FC", "Personalidade", "\uE76E", "Tamanho das respostas", "\uE8E9", "Com as suas palavras", "\uE70F", "Criar um assistente", "\uE77B", "Limite de consultas na internet", "\uE7BA", "Registro", "\uE81C",
                    "Reconhecimento de voz em português", "\uE896", "Atender pelo nome", "\uE720", "Nome", "\uE8EC", "Minha pronúncia", "\uE7BE", "Continuar ouvindo depois da resposta", "\uE720", "Responder em voz alta", "\uE789", "Voz real", "\uE77B", "Voz do Gemini", "\uE77B", "Falta uma voz em português no Windows", "\uE7BA", "Velocidade da voz do Windows", "\uEC4A", "Volume da voz", "\uE767", "Ficar em silêncio", "\uE708", "Seu nome", "\uE77B", "Cidade", "\uE707", "Orçamento do mês", "\uE8C7", "Resumo do dia", "\uE706", "Sua agenda", "\uE787", "Puxar conversa", "\uE8BD", "Modo", "\uE713", "Criar um aviso", "\uEA8F", "O que legendar", "\uE7F0",
                    "Avisar no celular", "\uEA8F", "Mexer na tela a pedido do celular", "\uE962", "Entender mensagens de voz", "\uE720", "Ver a tela pelo painel", "\uE7B3", "Ver as sessões de IA pelo painel", "\uE8BD", "Responder ao Claude pelo painel", "\uE724", "Sua caixa de entrada", "\uE715", "O que é a senha de app", "\uE8D7", "Contar no resumo do dia", "\uE706", "Ligar uma ferramenta", "\uE71B", "Cópia de tudo", "\uE74E", "Tarefas ensinadas", "\uE72D", "Atualizar", "\uE895", "Aprender sozinho", "\uE82D", "Guardar conversas antigas", "\uE81C", "O que o perfil guarda", "\uE74E", "Ouvido atento", "\uE720", "Reler a frase inteira", "\uE8EE", "Conversa sem fim marcado", "\uE8BD", "Parar de falar quando você fala", "\uE74F", "Tirar o Box Box deste computador", "\uE74D",
                    "O que aparece sobre o jogo", "\uE7F4", "Posição", "\uE759", "Canto para arrastar no jogo", "\uE962", "Tamanho", "\uE740", "Distância da borda", "\uE9A6", "Fundo", "\uE790", "Cantos", "\uE744", "Sumir enquanto está tudo bem", "\uED1A", "Cor do texto", "\uE8D2", "Cor do processador", "\uE950", "Cor da placa", "\uE7F4", "O assistente avisa no jogo", "\uEA8F", "Processador muda de cor em", "\uE9CA", "Placa muda de cor em", "\uE9CA", "FPS muda de cor abaixo de", "\uEC4A", "Gravar e parar", "\uE714", "Pausar e continuar", "\uE769", "Lista de onde ficam os salvos", "\uE74E", "Procurar novidades sozinho", "\uEA8F", "Parte com permissão sozinha", "\uE72E", "Salvar o que acabou de passar", "\uE81C", "Tirar foto", "\uE722", "Qualidade e pasta", "\uE8B7", "Trocar o modelo", "\uE895", "Esconder e mostrar", "\uE7B3", "Gravar um benchmark", "\uE9D9", "Atualizar a cada", "\uE823",
                    "Painel", "\uE8EA", "Mais pelo Painel", "\uE8EA", "SMS", "\uE8EA", "Slack", "\uE8F2", "Microsoft Teams", "\uE902", "Matrix", "\uE8BD", "Mattermost", "\uE8F2", "Zulip", "\uE8F2", "Signal", "\uE8BD", "E-mail", "\uE715", "Com o computador desligado", "\uE7E8", "Usar este computador pelo celular", "\uE8EA", "Ouvir o som do computador pelo celular", "\uE767", "Falar direto com o celular", "\uE717", "Usar outro computador daqui", "\uE7F8", "Trocar arquivos com o celular", "\uE8B7", "Pasta do celular", "\uE8B7", "Maior arquivo que o celular pode mandar", "\uE898", "Responder com IA pelo celular", "\uE99A", "WhatsApp", "\uE8BD", "Telegram", "\uE724", "Discord", "\uE8F2", "ntfy", "\uEA8F", "Outros canais", "\uE712", "Home Assistant", "\uE80F", "Apagar sem uso", "\uE708", "Suavidade da animação", "\uEC4A", "Idioma", "\uE774", "Volta de apresentação", "\uE7BE", "Apoiar o projeto", "\uEC32" }; for (int i = 0; i < all.Length; i += 2) signs[Lang.T(all[i])] = all[i + 1];
            }
            string s; return signs.TryGetValue(name ?? "", out s) || name == Lang.T("Aprender sozinho", "eu") && signs.TryGetValue(Lang.T("Aprender sozinho"), out s) ? s : null; /* said by himself, it is the same row with other words in English */
        }
        TextBlock Mark_(string glyph) { TextBlock g = Symbol(glyph, "SoftText"); g.FontSize = 17; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0); return g; }

        /// The name of a row and, one touch away, what it does. What costs something, or sends something away, starts with "!" and stays in sight.
        StackPanel Words_(string name, string sub)
        {
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = new TextBlock(); n.Text = name; if (sub == null) { s.Children.Add(n); return s; } if (sub.Trim() == "" || sub[0] == '!') { s.Children.Add(n); TextBlock seen = Small(sub.TrimStart('!')); seen.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(seen); return s; }
            StackPanel top = new StackPanel(); top.Orientation = Orientation.Horizontal; top.Children.Add(n); TextBlock more = Small(sub); more.Margin = new Thickness(0, 3, 0, 0); more.LineHeight = 19; more.Visibility = Visibility.Collapsed; top.Children.Add(Info_(name, more)); s.Children.Add(top); s.Children.Add(more); return s;
        }
        Button Info_(string name, TextBlock more)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Info"]; b.ToolTip = more.Text; AutomationProperties.SetName(b, Lang.T("Explicar: ") + name); AutomationProperties.SetHelpText(b, more.Text); b.Click += delegate { bool open = more.Visibility != Visibility.Visible; Glide.Shift(more, delegate { more.Visibility = If(open); }); b.Content = open ? "\uE711" : "\uE946"; if (open) Glide.Come(more, 0, -Glide.Near, 0, Glide.Calm); }; return b;
        }

        /// A choice among a few things, each one a block with its drawing.
        ListBox Blocks_(string[] names, string[] notes, string[] glyphs, Func<int> now, Action<int> set) { Action<bool> done = after; ListBox l = new ListBox(); l.Style = (Style)Window.Resources["Tiles"]; for (int i = 0; i < names.Length; i++) { ListBoxItem x = new ListBoxItem(); x.Content = names[i]; BoxBox.Tile.SetGlyph(x, glyphs[i]); BoxBox.Tile.SetNote(x, notes[i]); AutomationProperties.SetName(x, names[i]); AutomationProperties.SetHelpText(x, notes[i]); l.Items.Add(x); } rows.Add(delegate { l.SelectedIndex = now(); }); l.SelectionChanged += delegate { if (loading || l.SelectedIndex < 0) return; set(l.SelectedIndex); done(true); }; return l; }

        /// Ready answers under a field: one touch instead of typing.
        WrapPanel Ideas_(Action<string> use, params string[] all) { WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 2, 0, 6); foreach (string x in all) { string t = x; w.Children.Add(Chip(Up_(t), delegate { use(t); })); } return w; }

        /// A few choices whose names alone do not say what changes: one bar, and under each name the words that tell it from the others.
        ListBox Steps_(string[] names, string[] notes, Func<int> now, Action<int> set) { Action<bool> done = after; ListBox l = new ListBox(); l.Style = (Style)Window.Resources["Scale"]; for (int i = 0; i < names.Length; i++) { ListBoxItem x = new ListBoxItem(); x.Content = names[i]; BoxBox.Tile.SetNote(x, notes[i]); AutomationProperties.SetName(x, names[i]); AutomationProperties.SetHelpText(x, notes[i]); l.Items.Add(x); } rows.Add(delegate { l.SelectedIndex = now(); }); l.SelectionChanged += delegate { if (loading || l.SelectedIndex < 0) return; set(l.SelectedIndex); done(true); }; return l; }
        /// The tones of the screen: the sun, the sun going down and a candle, and the chosen one in the very white that the screen gets, so that the sample tells the truth. Dark words in the three, whatever the theme.
        ListBox Tones_(string[] names, string[] notes, Func<int> now, Action<int> set)
        {
            ListBox l = Steps_(names, notes, now, set); string[] drawn = { "M 16.6,12 A 4.6,4.6 0 1 1 7.4,12 A 4.6,4.6 0 1 1 16.6,12 Z M 12,1.8 V 4.2 M 12,19.8 V 22.2 M 1.8,12 H 4.2 M 19.8,12 H 22.2 M 4.8,4.8 L 6.5,6.5 M 17.5,17.5 L 19.2,19.2 M 19.2,4.8 L 17.5,6.5 M 6.5,17.5 L 4.8,19.2", "M 6.2,16.6 A 5.8,5.8 0 0 1 17.8,16.6 M 1.8,16.6 H 22.2 M 6.6,20.8 H 17.4 M 12,4.4 V 7 M 3.6,8.8 L 5.6,10.4 M 20.4,8.8 L 18.4,10.4", "M 12,2 C 14.6,5 15.6,6.8 15.6,8.6 A 3.6,3.6 0 0 1 8.4,8.6 C 8.4,6.8 9.4,5 12,2 Z M 12,12.2 V 14.4 M 8.2,14.4 H 15.8 V 22 H 8.2 Z" };
            for (int i = 0; i < l.Items.Count; i++) { ListBoxItem x = (ListBoxItem)l.Items[i]; System.Windows.Shapes.Path p = new System.Windows.Shapes.Path(); p.Data = Geometry.Parse(drawn[i]); p.StrokeThickness = 2; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; p.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding { Path = new PropertyPath(TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self }); Canvas c = new Canvas(); c.Width = c.Height = 24; c.Children.Add(p); Viewbox v = new Viewbox(); v.Width = v.Height = 19; v.Child = c; v.Margin = new Thickness(0, 0, 8, 0); StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; TextBlock t = new TextBlock(); t.Text = names[i]; t.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(v); s.Children.Add(t); x.Content = s; }
            l.Resources["OnSolid"] = Inked(ToneInk_); l.Resources["ScaleRim"] = Inked(Color.FromArgb(46, 0, 0, 0)); Action look = delegate { if (l.SelectedIndex >= 0) l.Resources["Solid"] = Inked(ToneOf_(l.SelectedIndex)); }; l.SelectionChanged += delegate { look(); }; look(); return l;
        }
        internal static readonly Color ToneInk_ = Color.FromRgb(23, 24, 27); internal static Color ToneOf_(int warmth) { double[] w = Switches.White(Switches.Tone(warmth)); return Color.FromRgb((byte)Math.Round(255 * w[0]), (byte)Math.Round(255 * w[1]), (byte)Math.Round(255 * w[2])); } static SolidColorBrush Inked(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
        /// Such a bar takes the whole width, under the row it belongs to.
        StackPanel Below_(string name, FrameworkElement row, ListBox bar) { StackPanel s = new StackPanel(); s.Children.Add(row); bar.Margin = new Thickness(0, 2, 0, 12); AutomationProperties.SetName(bar, name); s.Children.Add(bar); return s; }

        // ---- long words: the first sentence, and the rest when asked for
        internal static int Cut(string s)
        {
            if (s == null || s.Length <= 100) return -1; for (int i = s.IndexOf(". ", Math.Min(24, s.Length - 1), StringComparison.Ordinal); i > 0; i = s.IndexOf(". ", i + 1, StringComparison.Ordinal)) if (char.IsUpper(s[i + 2]) || char.IsDigit(s[i + 2]) || s[i + 2] == '“') return s.Length - i < 30 ? -1 : i + 1; return -1;
        }
        void Fold_(TextBlock t, string full)
        {
            full = Tied(full ?? ""); if (t.Tag as string == full) return; t.Tag = full; int cut = Cut(full.Replace('\u00A0', ' ')); if (cut < 0) { t.Text = full; return; } Unfold(t, full, cut, false);
        }
        void Unfold(TextBlock t, string full, int cut, bool open)
        {
            t.Inlines.Clear(); t.Inlines.Add(new Run((open ? full : full.Substring(0, cut)) + "  ")); Hyperlink h = new Hyperlink(new Run(open ? Lang.T("Menos") : Lang.T("Mais"))); h.TextDecorations = null; h.FontWeight = FontWeights.SemiBold; h.SetResourceReference(TextElement.ForegroundProperty, "Text"); h.Click += delegate { Glide.Shift(t, delegate { Unfold(t, full, cut, !open); }); Glide.Come(t, 0, open ? Glide.Near : -Glide.Near, 0, Glide.Calm); }; t.Inlines.Add(h);
        }

        // ---- a choice with the difference written in each part
        /// The arrows only walk; space or Enter chooses, so that crossing the row does not change the computer.
        void Walk_(ListBox l)
        {
            l.PreviewKeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e)
            {
                ListBoxItem at = System.Windows.Input.Keyboard.FocusedElement as ListBoxItem; int n = at == null ? -1 : l.Items.IndexOf(at); if (n < 0 || System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None) return; System.Windows.Input.Key k = e.Key; if (k == System.Windows.Input.Key.Space || k == System.Windows.Input.Key.Enter) { at.IsSelected = true; e.Handled = true; return; }
                int by = k == System.Windows.Input.Key.Left || k == System.Windows.Input.Key.Up ? -1 : k == System.Windows.Input.Key.Right || k == System.Windows.Input.Key.Down ? 1 : 0; if (by == 0) return; e.Handled = true; for (int i = n + by; i >= 0 && i < l.Items.Count; i += by) { ListBoxItem x = (ListBoxItem)l.Items[i]; if (!x.IsEnabled || x.Visibility != Visibility.Visible) continue; x.Focus(); return; }
            };
        }

        // ---- two columns
        StackPanel[] pair; double[] filled;
        /// From here on, each box goes to the column with less in it. null page: back to one.
        void Pair_(StackPanel page)
        {
            pair = null; if (page == null) return; Grid g = new Grid(); if (page.Children.Count > 1 || page.Children.Count == 1 && !(page.Children[0] is TextBlock)) g.Margin = new Thickness(0, 14, 0, 0); for (int i = 0; i < 3; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions[1].Width = new GridLength(14); pair = new StackPanel[] { new StackPanel(), new StackPanel() }; filled = new double[2]; Grid.SetColumn(pair[1], 2); g.Children.Add(pair[0]); g.Children.Add(pair[1]); page.Children.Add(g);
        }

        /// Rows written in the window's own file get the same drawing and the same hidden explanation as the ones made here.
        void Finish_(DependencyObject at)
        {
            foreach (object o in new List<object>(System.Linq.Enumerable.Cast<object>(LogicalTreeHelper.GetChildren(at))))
            {
                DependencyObject d = o as DependencyObject; if (d == null) continue; StackPanel s = d as StackPanel; TextBlock a = s != null && s.Children.Count > 0 && s.Orientation == Orientation.Vertical ? s.Children[0] as TextBlock : d as TextBlock; if (a == null || a.FontSize > 15 || a.FontWeight != FontWeights.SemiBold && Sign(a.Text) == null) { Finish_(d); continue; }
                string glyph = Sign(a.Text); TextBlock b = s != null && s.Children.Count == 2 ? s.Children[1] as TextBlock : null; if (b != null && string.IsNullOrEmpty(b.Name) && b.Text.Trim() != "") { s.Children.RemoveAt(0); StackPanel top = new StackPanel(); top.Orientation = Orientation.Horizontal; top.Children.Add(a); b.Visibility = Visibility.Collapsed; b.Margin = new Thickness(0, 3, 0, 0); top.Children.Add(Info_(a.Text, b)); s.Children.Insert(0, top); }
                if (glyph == null) continue; FrameworkElement whole = (FrameworkElement)(s ?? (FrameworkElement)a); CheckBox c = whole.Parent as CheckBox; if (c != null) { c.Content = null; DockPanel row = new DockPanel(); TextBlock m = Mark_(glyph); row.Children.Add(m); row.Children.Add(whole); c.Content = row; whole.VerticalAlignment = VerticalAlignment.Center; continue; } DockPanel p = whole.Parent as DockPanel; if (p != null) { p.Children.Insert(p.Children.IndexOf(whole), Mark_(glyph)); whole.VerticalAlignment = VerticalAlignment.Center; }
            }
        }
    }
}
