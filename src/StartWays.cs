using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// How much of a whole, as a smooth line, and in it how much it already was.
    public sealed class Pace_ : FrameworkElement
    {
        double part, was = -1; string ink = "Text"; public void Set(double share, double before, string color) { part = Math.Max(0, Math.Min(1, share)); was = before; ink = color; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d) { double w = ActualWidth, h = ActualHeight, r = h / 2; if (w < 10) return; d.DrawRoundedRectangle(TryFindResource("Track") as Brush, null, new Rect(0, 0, w, h), r, r); if (part > 0) d.DrawRoundedRectangle(TryFindResource(ink) as Brush, null, new Rect(0, 0, Math.Max(h, w * part), h), r, r); if (was > 0) d.DrawRoundedRectangle(TryFindResource("SoftText") as Brush, null, new Rect(0, 0, Math.Max(h, w * Math.Min(1, was)), h), r, r); }
    }

    /// The start of the conversation, a hub: every place the agent reaches is tied to the field, each one with its reading and with what to ask of it.
    sealed partial class Ui
    {
        readonly List<Action> startBeats = new List<Action>(); WrapPanel startChips;
        /// The readings of the start go on moving while it is open. Called once in each round of the window.
        void StartBeat_() { if (homely != true || page != "talk") return; foreach (Action a in startBeats) a(); }
        Course_ Course(Journey j, double high)
        {
            List<double> p = new List<double>(); List<bool> ok = new List<bool>(); bool open = false; foreach (Stride x in j.Steps) { p.Add(Math.Max(350, x.Ms)); ok.Add(x.State != "fail" && x.State != "doubt" && x.State != "stop"); open |= x.Open; } Course_ c = new Course_(); c.Height = high; c.Set(p.ToArray(), ok.ToArray(), j.End == "ok" ? 1 : open ? .7 : .6); c.ToolTip = Sum_(j); AutomationProperties.SetName(c, Sum_(j)); return c;
        }
        void Again__(Topic x, out string word, out Action go) { Deed d = x.Deed; string id = x.Id, again = Deed.First(d.Request ?? ""); bool asks = !string.IsNullOrEmpty(d.Question), goes = !asks && Fresh_(d, Moment_); word = asks ? Lang.T("Responder") : goes ? Lang.T("Continuar") : Lang.T("Pedir de novo"); go = delegate { GoTalk(id); if (goes) AskFor(Lang.T("Continua")); else if (!asks) Put_(again); }; }

        // ---- where the parts stand
        void WayHome_(bool on)
        {
            bool way = on; DockPanel hello = Get<DockPanel>("Hello"); StackPanel box = Get<StackPanel>("TalkBox"), lines = Get<StackPanel>("TalkLines"); TextBox ask = Get<TextBox>("Ask"); if (startChips == null) StartMake_(); foreach (FrameworkElement f in new FrameworkElement[] { Get<Button>("HelloCall"), Get<Face>("HelloFace") }) f.Width = f.Height = way ? 64 : 112; Get<Button>("HelloCall").Margin = new Thickness(0, 0, way ? 18 : 24, 0); hello.HorizontalAlignment = box.HorizontalAlignment = HorizontalAlignment.Stretch; startChips.Visibility = If(way && !Blind_ && !Waits_); if (!on) return; Get<TextBlock>("HelloText").FontSize = way ? 28 : 40; Get<TextBlock>("HelloText").LineHeight = way ? 34 : 46; if (!way) return;
            hello.MaxWidth = lines.MaxWidth = double.PositiveInfinity;
            hello.Margin = new Thickness(0, 2, 0, 14); hello.HorizontalAlignment = HorizontalAlignment.Center; DockPanel.SetDock(box, Dock.Top); box.Margin = new Thickness(0); box.MaxWidth = 680; ask.MinHeight = 44; ask.FontSize = Get<TextBlock>("AskHint").FontSize = 16; lines.Margin = new Thickness(0, 0, 12, 6);
        }
        void StartMake_()
        {
            startChips = new WrapPanel(); startChips.Margin = new Thickness(0, 0, -8, 2); Get<StackPanel>("TalkBox").Children.Insert(0, startChips);
        }
        void WayWelcome_(StackPanel to, List<string> ideas)
        {
            startBeats.Clear(); startChips.Children.Clear(); foreach (string x in ideas) { string say = x; if (startChips.Children.Count < 2) startChips.Children.Add(Idea_(say, delegate { Put_(say); })); } Button all = Idea_(Lang.T("Tudo o que eu sei fazer"), delegate { AskFor(Lang.T("Ajuda")); }); all.ToolTip = Lang.T("Exemplos por assunto"); startChips.Children.Add(all); Hub__(to);
        }

        // ---- the readings, that move
        /// One reading of now: its name, the number and the last minute and a half. past: which of the kept ones it is.
        FrameworkElement Vital_(string name, string ink, int past, bool heat, double size, double high, Func<Stats, string> says)
        {
            Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = last.Past == null ? new GridLength(1, GridUnitType.Star) : GridLength.Auto, MinWidth = last.Past == null ? 0 : size * 3.3 }); if (last.Past != null) g.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel s = new StackPanel(); TextBlock n = Figure_("", size); s.Children.Add(n); TextBlock of = last.Past == null ? Small(name) : Brief_(name); of.FontSize = 12.5; s.Children.Add(of); s.VerticalAlignment = last.Past == null ? VerticalAlignment.Top : VerticalAlignment.Center; g.Children.Add(s); Spark line = new Spark(); line.Height = high; line.VerticalAlignment = VerticalAlignment.Center; line.Margin = new Thickness(10, 0, 0, 0); if (heat) line.Tag = "heat"; if (last.Past != null) { Grid.SetColumn(line, 1); g.Children.Add(line); }
            Action beat = delegate { string v = says(last); n.Text = v ?? Lang.T("Sem leitura"); n.FontSize = v == null ? 14 : size; line.Set(v == null || last.Past == null || last.Past.Length <= past ? null : last.Past[past], ink); AutomationProperties.SetName(line, name + ": " + n.Text); }; beat(); startBeats.Add(beat); return g;
        }
        /// With nothing kept to draw, the three numbers stand side by side and take one line.
        void Pulse__(StackPanel to, double size, double high, double gap)
        {
            bool moves = last.Past != null; startBeats.Add(delegate { if (last.Past != null != moves) shownTalk = null; }); List<FrameworkElement> l = Vitals_(size, high); if (moves) { foreach (FrameworkElement v in l) { v.Margin = new Thickness(0, 0, 0, gap); to.Children.Add(v); } return; }
            Grid g = new Grid(); g.Margin = new Thickness(0, 0, 0, gap); for (int i = 0; i < l.Count; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 2 ? 1.15 : 1, GridUnitType.Star) }); l[i].VerticalAlignment = VerticalAlignment.Top; l[i].Margin = new Thickness(0, 0, 8, 0); Grid.SetColumn(l[i], i); g.Children.Add(l[i]); } to.Children.Add(g);
        }
        static string Degrees_(double t) { return t > 0 ? Num(t, "0") + " °C" : null; }
        List<FrameworkElement> Vitals_(double size, double high)
        {
            return new List<FrameworkElement> { Vital_(Lang.T("Processador"), "Cpu", 4, true, size, high, delegate(Stats s) { return Degrees_(s.CpuTemp); }), Vital_(Lang.T("Placa de vídeo"), "Gpu", 5, true, size, high, delegate(Stats s) { return Degrees_(s.GpuTemp); }), Vital_(last.TotalGb > 0 ? string.Format(Lang.T("RAM em uso, de {0} GB"), Num(last.TotalGb, "0")) : "RAM", "Text", 3, false, size, high, delegate(Stats s) { return s.TotalGb > 0 && s.FreeGb >= 0 ? Num(s.TotalGb - s.FreeGb, "0.0") + " GB" : null; }) };
        }
        /// The last match that was measured, as a line of its frame rate. null when there is none.
        Session LastRace_(out List<Moment> m) { List<Moment> l = null; Session q = book.Sessions.Find(delegate(Session x) { return x.Fps > 0 && book.Moments.TryGetValue(x.Id ?? "", out l) && l.Count > 12; }); m = q == null ? null : l; return q; }
        internal static double[] Along_(List<Moment> m, int most, Func<Moment, double> of) { int each = Math.Max(1, (m.Count + most - 1) / most); List<double> r = new List<double>(); for (int i = 0; i < m.Count; i += each) { double all = 0; int n = 0; for (int j = i; j < Math.Min(m.Count, i + each); j++) { double v = of(m[j]); if (double.IsNaN(v)) continue; all += v; n++; } r.Add(n == 0 ? double.NaN : all / n); } return r.ToArray(); }
        Trail_ Rates_(List<Moment> m, double high) { double[] v = Along_(m, 160, delegate(Moment x) { return x.Fps > 0 ? x.Fps : double.NaN; }); double top = 0; foreach (double x in v) if (!double.IsNaN(x)) top = Math.Max(top, x); Trail_ t = new Trail_(); t.Height = high; t.Set(0, top * 1.1, double.NaN, null, null, null); t.Run(v, "Text"); return t; }

        // ---- a: the agent speaks first
        /// The next things with a time, the same ones of the card of the start.
        List<Post> Next__(DateTime now) { if (Blind_) return new List<Post>(); List<Post> l = config.Has("day") ? Road_(now) : Road_(now, new List<Event>(), diary.Marks, new List<Pact>()); return l.FindAll(delegate(Post x) { return x.Own && !x.Late && !x.Whole && (x.At - now).TotalHours < 12; }); }

        // ---- b: the hub
        void Hub__(StackPanel to)
        {
            Grid all = new Grid(); Wires_ wires = new Wires_(); all.Children.Add(wires); List<Border> nodes = new List<Border>(); DateTime now = Moment_; List<Topic> half = Waiting_(); Action<Border, bool> put = delegate(Border b, bool hot) { nodes.Add(b); wires.Ends.Add(b); if (hot) wires.Lit.Add(b); };
            StackPanel pc = new StackPanel(); Pulse__(pc, 22, 30, 7); put(Node_("\uE950", Lang.T("Computador"), last.Game != null ? last.Name : Lang.T("Sem jogo aberto"), false, pc, null, Lang.T("Como está o PC?"), delegate { AskFor(Lang.T("Como está o PC?")); }), false);
            if (half.Count > 0) { Topic x = half[0]; string word; Action go; Again__(x, out word, out go); Journey j = string.IsNullOrEmpty(x.Deed.Steps) ? null : Walked(x.Deed.Steps); StackPanel q = new StackPanel(); TextBlock t = Large_(x.Name, 18); t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 42; q.Children.Add(t); if (j != null) { Course_ c = Course(j, 8); c.Margin = new Thickness(0, 9, 0, 0); q.Children.Add(c); } put(Node_("\uE8FD", Lang.T("Trabalhos"), x.Deed.Half ?? Lang.T("Ficou pela metade"), true, q, !string.IsNullOrEmpty(x.Deed.Question) ? x.Deed.Question : x.Deed.Said, word, go), true); }
            else { List<Effort_> done = Works_(1); StackPanel q = new StackPanel(); if (done.Count > 0) { Effort_ w = done[0]; string id = w.Topic == null ? Topic.Day : w.Topic.Id; TextBlock t = Large_(Up_(w.Asked.Text), 18); t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 42; q.Children.Add(t); if (w.Walk != null) { Course_ c = Course(w.Walk, 8); c.Margin = new Thickness(0, 9, 0, 0); q.Children.Add(c); } put(Node_("\uE8FD", Lang.T("Trabalhos"), Lang.T("Feito ") + Ago_(w.At), false, q, Craft.Bare(w.Said.Text).Replace('\n', ' '), Lang.T("Abrir a conversa"), delegate { GoTalk(id); }), false); } else put(Node_("\uE8FD", Lang.T("Trabalhos"), null, false, q, Lang.T("O que eu fizer no computador aparece aqui, com cada passo."), Lang.T("O que você sabe fazer?"), delegate { AskFor(Lang.T("Ajuda")); }), false); }
            if (config.Has("day")) { List<Post> road = Next__(now); StackPanel q = new StackPanel(); if (road.Count > 0) { q.Children.Add(Figure_(road[0].At <= now ? Lang.T("Agora") : Clock.Hour(road[0].At), 40)); TextBlock t = Label_(Up_(road[0].Title), 15); t.Margin = new Thickness(0, 4, 0, 0); q.Children.Add(t); } put(Node_("\uE787", Lang.T("Seu dia"), road.Count == 0 ? null : Left_(road[0], now), false, q, road.Count == 0 ? Lang.T("Nada marcado para as próximas horas.") : road.Count > 1 ? Lang.T("Depois: ") + Clock.Hour(road[1].At) + ", " + Up_(road[1].Title) : null, Lang.T("Ver o dia inteiro"), delegate { Page("day"); }), false); }
            if (config.Has("games")) { List<Moment> m; Session s = LastRace_(out m); StackPanel q = new StackPanel(); if (s != null) { DockPanel d = new DockPanel(); TextBlock n = Figure_(s.Fps.ToString("0"), 40), u = Small("FPS"); u.VerticalAlignment = VerticalAlignment.Bottom; u.Margin = new Thickness(5, 0, 12, 5); d.Children.Add(n); d.Children.Add(u); Trail_ t = Rates_(m, 44); d.Children.Add(t); q.Children.Add(d); } put(Node_("\uE7FC", Lang.T("Jogos"), s == null ? null : Up_(Ago_(Store.Time(s.When))), false, q, s == null ? Lang.T("A primeira partida medida aparece aqui.") : s.Title() + ", " + Long(s.Seconds), Lang.T("Quanto joguei esta semana?"), delegate { AskFor(Lang.T("Quanto joguei esta semana?")); }), false); }
            { StackPanel q = new StackPanel(); int n = diary.Memories.Count; if (n > 0) { DockPanel d = new DockPanel(); d.Children.Add(Figure_(n.ToString(), 40)); TextBlock u = Small(n == 1 ? Lang.T("coisa sobre você") : Lang.T("coisas sobre você")); u.VerticalAlignment = VerticalAlignment.Bottom; u.Margin = new Thickness(8, 0, 0, 5); d.Children.Add(u); q.Children.Add(d); } put(Node_("\uE82D", Lang.T("Memória"), null, false, q, n == 0 ? Lang.T("O que você contar de você fica aqui, e só aqui.") : Lang.T("A última: ") + diary.Memories[diary.Memories.Count - 1].Text, Lang.T("Ver e corrigir"), delegate { Page("mind"); }), false); }
            { Lan lan = Lan.Now; int here = example ? 9 : lan.All.FindAll(delegate(Thing x) { return x.Here; }).Count, known = example ? 14 : lan.All.Count; StackPanel q = new StackPanel(); if (known > 0) { DockPanel d = new DockPanel(); d.Children.Add(Figure_(here.ToString(), 40)); TextBlock u = Small(string.Format(Lang.T("de {0} aparelhos ligados"), known)); u.VerticalAlignment = VerticalAlignment.Bottom; u.Margin = new Thickness(8, 0, 0, 5); d.Children.Add(u); q.Children.Add(d); q.Children.Add(Pace__(here / (double)known)); } put(Node_("\uE80F", Lang.T("Casa e rede"), null, false, q, known == 0 ? Lang.T("Ainda não olhei a sua rede. Só olho quando você pede.") : null, known == 0 ? Lang.T("Olhar a rede") : Lang.T("Quem está na rede?"), delegate { if (known == 0) Page("net"); else AskFor(Lang.T("Quem está na rede?")); }), false); }
            Grid grid = new Grid(); grid.Margin = new Thickness(0, 30, 0, 0); all.Children.Add(grid); Action<int> lay = delegate(int cols) { grid.Children.Clear(); grid.ColumnDefinitions.Clear(); grid.RowDefinitions.Clear(); for (int i = 0; i < cols; i++) { if (i > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); grid.ColumnDefinitions.Add(new ColumnDefinition()); } for (int i = 0; i < nodes.Count; i++) { if (i % cols == 0) { if (i > 0) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) }); grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); } Grid.SetRow(nodes[i], i / cols * 2); Grid.SetColumn(nodes[i], i % cols * 2); grid.Children.Add(nodes[i]); } }; int now_ = 3; lay(3); all.SizeChanged += delegate(object o, SizeChangedEventArgs e) { int n = e.NewSize.Width < 760 ? 2 : 3; if (n != now_) { now_ = n; lay(n); } wires.InvalidateVisual(); }; grid.LayoutUpdated += delegate { double high = grid.ActualHeight + grid.ActualWidth; if (wires.Tag is double && (double)wires.Tag == high) return; wires.Tag = high; wires.InvalidateVisual(); }; to.Children.Add(all);
        }
        FrameworkElement Pace__(double part) { Pace_ p = new Pace_(); p.Height = 6; p.Margin = new Thickness(0, 9, 0, 0); p.Set(part, -1, "Text"); return p; }
        /// One place the agent reaches: what it is, how it is now, and the one thing most asked of it.
        Border Node_(string glyph, string name, string state, bool hot, FrameworkElement seen, string text, string ask, Action go)
        {
            DockPanel all = new DockPanel(); DockPanel top = new DockPanel(); TextBlock g = Symbol(glyph, "Text"); g.FontSize = 17; g.Width = 27; g.Margin = new Thickness(0); g.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(g); TextBlock k = Brief_(state ?? ""); k.VerticalAlignment = VerticalAlignment.Center; k.Margin = new Thickness(10, 0, 0, 0); k.TextAlignment = TextAlignment.Right; k.ToolTip = state; if (hot) { k.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); k.FontWeight = FontWeights.SemiBold; } TextBlock n = Label_(name, 15); n.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(n, Dock.Left); top.Children.Add(n); top.Children.Add(k); DockPanel.SetDock(top, Dock.Top); all.Children.Add(top);
            Button b; if (hot) { b = Strong_(ask, go); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 10, 0, 4); } else { b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(10, 7, 10, 8); b.Margin = new Thickness(-10, 6, -10, 0); DockPanel d = new DockPanel(); TextBlock far = Symbol("\uE76C", "SoftText"); far.FontSize = 11; far.Width = double.NaN; far.Margin = new Thickness(8, 0, 0, 0); far.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(far, Dock.Right); d.Children.Add(far); d.Children.Add(Label_(ask, 13.5)); b.Content = d; b.Click += delegate { go(); }; } AutomationProperties.SetName(b, name + ": " + ask); DockPanel.SetDock(b, Dock.Bottom); all.Children.Add(b);
            StackPanel mid = new StackPanel(); mid.Margin = new Thickness(0, 11, 0, 0); mid.Children.Add(seen); if (!string.IsNullOrEmpty(text)) { TextBlock t = Small(text); t.LineHeight = 18; t.MaxHeight = 36; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = text; t.Margin = new Thickness(0, 6, 0, 0); mid.Children.Add(t); } all.Children.Add(mid); Border c = Slab_(all); c.Padding = new Thickness(17, 13, 17, 8); c.Margin = new Thickness(0); return c;
        }
    }
}
