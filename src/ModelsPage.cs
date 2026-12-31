using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// What is known of each model, and where it came from. Tests that are not the same are never put in one ranking.
    static partial class Proved
    {
        /// Runs: list, finished, asked, and said to be finished without being. Only the first time each list was used. Hit of Aimed: buttons found in a picture. Pace: word pieces a second.
        internal sealed class Sheet { public string Id, Name, By, License, Print; public int[,] Runs; public int Hit, Aimed, Pace; internal int Lists { get { return Runs == null ? 0 : Runs.GetLength(0); } } internal int Sum(int what) { int n = 0; for (int i = 0; i < Lists; i++) n += Runs[i, what]; return n; } internal int Done { get { return Sum(1); } } internal int Of { get { return Sum(2); } } internal int False { get { return Sum(3); } } }
        internal sealed class Match { public string Id; public int Done, False; public double Seconds; }
        /// One thing that was seen, good or bad, with the count that says it.
        internal sealed class Point_ { public bool Good; public string Title, Text; }
        internal static Sheet Of(string id) { return Array.Find(sheets, delegate(Sheet s) { return s.Id == id; }); }
        /// The same file that was tested: another file under the same name inherits nothing.
        internal static Sheet Of(Gguf g) { Sheet s = Of(g.Id); return s != null && s.Print == Interview.Print(g) ? s : null; }

        /// What the numbers say in words, by fixed rules. Without a measure there is no point, good or bad.
        internal static List<Point_> Points(Sheet s)
        {
            List<Point_> l = new List<Point_>(); if (s == null) return l; int at = Array.FindIndex(Same, delegate(Match m) { return m.Id == s.Id; }); Action<bool, string, string> add = delegate(bool good, string title, string text) { l.Add(new Point_ { Good = good, Title = title, Text = text }); };
            if (at == 0) add(true, Lang.T("Foi a melhor na mesma prova"), Same[0].Done + Lang.T(" de ") + SameOf + Lang.T(" pedidos"));
            if (s.Of >= 60 && Ruling.Edge(s.Done, s.Of, false) > .5) add(true, Lang.T("Termina mais da metade"), Lang.T("Entre ") + (Ruling.Edge(s.Done, s.Of, false) * 100).ToString("0") + "%" + Lang.T(" e ") + (Ruling.Edge(s.Done, s.Of, true) * 100).ToString("0") + Lang.T("%, contando a sorte"));
            if (s.Pace >= Gguf.Reads * 3) add(true, Lang.T("Escreve depressa"), s.Pace + Lang.T(" tokens por segundo na placa"));
            if (s.Aimed > 0 && s.Hit * 3 >= s.Aimed * 2) add(true, Lang.T("Acha botões na imagem"), s.Hit + Lang.T(" de ") + s.Aimed + Lang.T(" no Paint"));
            if (s.Of > 0 && s.False * 10 >= s.Of) add(false, Lang.T("Diz pronto antes da hora"), s.False + Lang.T(" de ") + s.Of + Lang.T(" pedidos"));
            if (at >= 0 && Same[at].Done * 4 < SameOf) add(false, Lang.T("Foi mal na mesma prova"), Same[at].Done + Lang.T(" de ") + SameOf + Lang.T(" pedidos"));
            if (s.Aimed > 0 && s.Hit * 3 < s.Aimed * 2) add(false, Lang.T("Erra botões na imagem"), s.Aimed - s.Hit + Lang.T(" de ") + s.Aimed + Lang.T(" no Paint"));
            if (s.Of > 0 && s.Of < 60) add(false, Lang.T("Foi pouco medida"), Lang.T("Só ") + s.Of + Lang.T(" pedidos: pode mudar"));
            return l;
        }
    }

    /// One bar from end to end, in parts: what was finished, what was said to be and was not, and the rest.
    sealed class Share_ : FrameworkElement
    {
        readonly double[] parts; readonly string[] inks; internal Share_(double high, double[] parts, params string[] inks) { Height = high; this.parts = parts; this.inks = inks; SnapsToDevicePixels = true; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, all = 0, x = 0; foreach (double p in parts) all += p; if (w < 4 || all <= 0) return; d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), h / 2, h / 2));
            for (int i = 0; i < parts.Length; i++) { if (parts[i] <= 0) continue; double to = w * parts[i] / all; bool last = x + to > w - 1; d.DrawRectangle(TryFindResource(inks[i]) as Brush, null, new Rect(x, 0, Math.Max(1, to - (last ? 0 : 2)), h)); x += to; } d.Pop();
        }
    }
    /// Each test in a column: how high it is filled is how much was finished in it, and the count stands over it.
    sealed class Runs_ : FrameworkElement
    {
        readonly int[,] runs; internal Runs_(int[,] runs) { this.runs = runs; Height = 86; SnapsToDevicePixels = true; }
        protected override void OnRender(DrawingContext d)
        {
            int n = runs.GetLength(0); double wide = Math.Min(34, ActualWidth / n - 7), step = Math.Min(92, n < 2 ? 0 : (ActualWidth - wide) / (n - 1)), top = 19, high = ActualHeight - top; if (wide < 3) return; Brush ink = TryFindResource("Text") as Brush, back = TryFindResource("Track") as Brush, bar = TryFindResource("Accent") as Brush;
            for (int i = 0; i < n; i++)
            {
                double x = i * step, full = high * runs[i, 1] / runs[i, 2]; Rect all = new Rect(x, top, wide, high); d.PushClip(new RectangleGeometry(all, 5, 5)); d.DrawRectangle(back, null, all); d.DrawRectangle(bar, null, new Rect(x, top + high - full, wide, full)); d.Pop();
                FormattedText t = new FormattedText(runs[i, 1].ToString(), Lang.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 11.5, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip); d.DrawText(t, new Point(x + (wide - t.Width) / 2, 0));
            }
        }
    }

    /// The page of the models: which one for what, on this computer, and what is known of each.
    sealed partial class Ui
    {
        string modelTask = Curator.Screen, modelPick, modelKey; bool modelHeavy, modelSized; List<Exam_> modelMine = new List<Exam_>();
        void ModelsOpen_()
        {
            if (example) { SampleModels_(); ModelsFill_(); return; } if (!counted) { counted = true; Count_(); } modelKey = null; modelMine = Curator.Mine(here); ModelsFill_();
        }
        /// The model of this computer that is chosen now, by name. null when the AI is another one.
        string Brain__() { if (example) return Gguf.Shelf_[3].Name; if (Thinker.Now.Use != Motor.Id || Chosen == null) return null; Gguf g = Array.Find(Gguf.Shelf_, delegate(Gguf x) { return x.Id == Chosen; }) ?? here.Find(delegate(Gguf x) { return x.Id == Chosen; }); return g == null ? null : g.Name; }
        void SampleModels_()
        {
            if (counted) return; counted = true; bool none = staged_ == "vazio" || Waits_ || Fails_; sampleLocal = none ? null : "using"; Count_(); if (none) here = new List<Gguf>(); if (staged_ == "um") modelPick = "fara-4b"; if (staged_ == "parado") modelPick = "gemma4-e2b"; if (staged_ == "conta") modelTask = Curator.Talk_;
            if (staged_ == "muitos") { modelPick = "fara-4b"; Gguf g = Array.Find(Gguf.Shelf_, delegate(Gguf x) { return x.Id == modelPick; }); modelMine.Add(new Exam_ { Model = g.Id, Print = Interview.Print(g), Task = Curator.Screen, Test = Curator.Real, Done = 17, Of = 40, False = -1 }); }
        }
        /// What people sent about this one. In a picture with the state "muitos" they are invented, and the card says so.
        List<Voice> Voices_(string id)
        {
            if (example && staged_ == "muitos") return new List<Voice> { new Voice { Model = id, Task = Curator.Screen, Gb = 6, People = 14, Done = 168, Of = 224, Raters = 18, Mean = 4.3 }, new Voice { Model = id, Task = Curator.Screen, Gb = 8, People = 11, Done = 137, Of = 176, Raters = 11, Mean = 4.5 }, new Voice { Model = id, Task = Curator.Screen, Gb = 12, People = 3, Done = 30, Of = 44, Raters = 3, Mean = 4 } };
            return new List<Voice>(Curator.Crowd).FindAll(delegate(Voice v) { return v.Model == id && v.Task == modelTask; });
        }

        void ModelsFill_()
        {
            if (page != "models") return; double wide = Window.Width - 64; ScrollViewer all = Get<ScrollViewer>("ModelsPage"); if (all.ActualWidth > 1) wide = all.ActualWidth - 64; string lost = Fails_ ? Lang.T("O Windows não deixou abrir a pasta dos modelos: ") + @"C:\BoxBox\modelos." : example ? null : hereLost; bool wait = Waits_ || !example && !hereSeen && lost == null, calm = !example && Motor.Calm();
            Gguf used = here.Find(delegate(Gguf g) { return g.Id == Chosen; }); Gguf.Pick best = wait || video < 0 ? null : Gguf.Advise(video, ram, freeDisk < 0 ? long.MaxValue : freeDisk, calm, used, delegate(string id) { return here.Exists(delegate(Gguf h) { return h.Id == id; }); });
            List<Gguf> list = new List<Gguf>(Gguf.Shelf_); foreach (Gguf g in here) { Gguf x = g; int i = list.FindIndex(delegate(Gguf y) { return y.Id == x.Id; }); if (i >= 0) list[i] = g; else list.Add(g); }
            Gguf open = list.Find(delegate(Gguf g) { return g.Id == modelPick; }) ?? (best == null ? null : list.Find(delegate(Gguf g) { return g.Id == best.G.Id; })) ?? used ?? list.Find(delegate(Gguf g) { return Proved.Of(g) != null && Proved.Of(g).Of > 0; }) ?? list[0];
            int form = wide >= 1500 ? 3 : wide < 1000 ? 1 : 2; string key = form + "|" + modelTask + open.Id + modelHeavy + wait + lost + "|" + fetching + "|" + modelNote + "|" + Chosen + "|" + video + "|" + rating + "|" + trying + "|" + (best == null ? "" : best.G.Id + best.Why) + (int)(wide / 60); foreach (Gguf g in here) key += "," + g.Id + g.Speed; foreach (Exam_ e in modelMine) key += ";" + e.Model + e.Done + "/" + e.Of; if (key == modelKey) { FetchLook(); return; } modelKey = key;
            Get<TextBlock>("ModelsText").Text = wait ? Lang.T("Lendo o que há neste computador") : (video >= 1.5 ? Lang.T("Placa de ") + video.ToString("0.#", Lang.Culture) + " GB, " : Lang.T("Sem placa de vídeo para a IA, ")) + ram.ToString("0", Lang.Culture) + Lang.T(" GB de memória");
            Panel tools = Get<StackPanel>("ModelsTools"); if (tools.Children.Count == 0) tools.Children.Add(Pill_(Lang.T("Para que"), Array.ConvertAll<string, string>(Curator.Tasks, Curator.Title), Array.IndexOf(Curator.Tasks, modelTask), delegate(int v) { if (modelTask == Curator.Tasks[v]) return; modelTask = Curator.Tasks[v]; ModelsFill_(); }));
            Grid to = Get<Grid>("ModelsGrid"); if (!modelSized) { modelSized = true; to.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged && page == "models") Window.Dispatcher.BeginInvoke(new Action(ModelsFill_)); }; } Again_(to, delegate
            {
                to.Children.Clear(); to.ColumnDefinitions.Clear(); double[] parts = form == 3 ? new double[] { 1, 2, 1.25 } : form == 2 ? new double[] { 1, 2 } : new double[] { 1, 1.7 }; List<StackPanel> cols = new List<StackPanel>();
                for (int i = 0; i < parts.Length; i++) { if (i > 0) to.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); to.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(parts[i], GridUnitType.Star) }); StackPanel s = new StackPanel(); Grid.SetColumn(s, i * 2); to.Children.Add(s); cols.Add(s); }
                Action<StackPanel, FrameworkElement> put = delegate(StackPanel s, FrameworkElement e) { if (e == null) return; e.Margin = new Thickness(0, 0, 0, 14); s.Children.Add(e); };
                put(cols[0], ModelShelf_(list, open, best, wait, lost)); bool screen = modelTask == Curator.Screen, brief = !screen || !Measured_(open); /* a short sheet leaves room under it */ if (!wait) put(cols[1], ModelSheet_(open, lost != null)); if (!wait) put(cols[form == 3 ? 2 : brief ? 1 : 0], ModelHeard_(open)); put(cols[form == 3 && !wait ? 2 : 1], screen ? ModelSame_(wait ? null : open) : null);
            }); FetchLook();
        }

        /// The ones that fit first, and of those the ones that were measured. The heavy ones wait folded.
        FrameworkElement ModelShelf_(List<Gguf> list, Gguf open, Gguf.Pick best, bool wait, string lost)
        {
            StackPanel s = new StackPanel(); Border card = Slab_(s); card.Padding = new Thickness(12, 14, 12, 12); if (wait) { FrameworkElement r = Reading_(Lang.T("Lendo os modelos deste computador"), Lang.T("Leva alguns segundos.")); r.Margin = new Thickness(10, 6, 10, 8); s.Children.Add(r); return card; }
            if (lost != null) { FrameworkElement f = Failed_(Lang.T("Não consegui ler os modelos deste computador"), lost + Lang.T(" Nada foi apagado."), Retry_(delegate { counted = hereSeen = false; hereLost = null; ModelsOpen_(); })); f.Margin = new Thickness(10, 6, 10, 8); s.Children.Add(f); }
            List<Gguf> fit = new List<Gguf>(), heavy = new List<Gguf>(); foreach (Gguf g in list) if (best == null || g.Id != best.G.Id) (video >= 0 && Gguf.Fit(g.Bytes, video, ram) > 0 && !here.Contains(g) ? heavy : fit).Add(g);
            Comparison<Gguf> by = delegate(Gguf a, Gguf b) { bool x = Measured_(a), y = Measured_(b); return x != y ? x ? -1 : 1 : a.Bytes.CompareTo(b.Bytes); }; fit.Sort(by); heavy.Sort(by); bool bare = fit.Exists(Measured_); Gguf first = best == null ? null : list.Find(delegate(Gguf g) { return g.Id == best.G.Id; });
            Action<string> head = delegate(string t) { TextBlock h = Small(t); h.FontWeight = FontWeights.SemiBold; h.Margin = new Thickness(10, s.Children.Count == 0 ? 0 : 12, 10, 5); s.Children.Add(h); };
            if (first != null) { head(modelTask == Curator.Screen ? Lang.T("Recomendada para o seu computador") : Lang.T("Recomendada para usar o computador")); s.Children.Add(ModelLine_(first, open)); } if (fit.Count > 0) head(first == null ? Lang.T("Modelos") : Lang.T("Também cabem")); bool told = false; foreach (Gguf g in fit) { if (bare && !told && !Measured_(g)) { told = true; head(Lang.T("Ainda sem medida")); } s.Children.Add(ModelLine_(g, open)); }
            if (heavy.Count > 0) { bool shown = modelHeavy || heavy.Contains(open); Button more = new Button(); more.Style = (Style)Window.Resources["Row"]; more.Margin = new Thickness(0, 8, 0, 0); DockPanel d = new DockPanel(); TextBlock at = Symbol(shown ? "\uE70E" : "\uE70D", "SoftText"); at.FontSize = 11; at.Width = double.NaN; at.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(at, Dock.Right); d.Children.Add(at); d.Children.Add(Small(heavy.Count + (heavy.Count == 1 ? Lang.T(" pesada demais para a placa") : Lang.T(" pesadas demais para a placa")))); more.Content = d; AutomationProperties.SetName(more, Lang.T("Mostrar as mais pesadas")); more.Click += delegate { modelHeavy = !shown; if (shown && heavy.Contains(open)) modelPick = null; ModelsFill_(); }; s.Children.Add(more); if (shown) foreach (Gguf g in heavy) s.Children.Add(ModelLine_(g, open)); }
            if (modelTask == Curator.Screen) { TextBlock t = Small(Lang.T("As contagens vêm de provas diferentes: não são um ranking.")); t.FontSize = 12; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(10, 10, 10, 2); s.Children.Add(t); } return card;
        }
        bool Measured_(Gguf g) { if (modelTask != Curator.Screen) return Mine_(g) != null; Proved.Sheet s = Proved.Of(g); return s != null && s.Of > 0; }
        Exam_ Mine_(Gguf g) { string print = Interview.Print(g); Exam_ b = null; foreach (Exam_ e in modelMine) if (e.Model == g.Id && e.Print == print && e.Task == modelTask && e.Of > 0 && (b == null || e.Of > b.Of)) b = e; return b; }
        FrameworkElement ModelMark_(string by, double side) { Border b = new Border(); b.Width = b.Height = side; b.CornerRadius = new CornerRadius(side * .27); b.SetResourceReference(Border.BackgroundProperty, "Fill"); BrandMark m = new BrandMark { Who = Brands.Of(by) ?? by, Big = Math.Round(side * .5), Alone = true }; m.HorizontalAlignment = HorizontalAlignment.Center; m.VerticalAlignment = VerticalAlignment.Center; b.Child = m; b.VerticalAlignment = VerticalAlignment.Center; return b; }
        Button ModelLine_(Gguf g, Gguf open)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, 8, 12, 8); if (g.Id == open.Id) b.SetResourceReference(Control.BackgroundProperty, "Chosen"); DockPanel d = new DockPanel(); FrameworkElement mark = ModelMark_(g.By, 38); mark.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(mark); bool have = here.Exists(delegate(Gguf h) { return h.Id == g.Id; }); Proved.Sheet s = Proved.Of(g); Exam_ mine = Mine_(g); int done = modelTask == Curator.Screen ? s == null ? 0 : s.Done : mine == null ? 0 : mine.Done, of = modelTask == Curator.Screen ? s == null ? 0 : s.Of : mine == null ? 0 : mine.Of;
            if (of > 0) { StackPanel r = new StackPanel(); r.Width = 82; r.VerticalAlignment = VerticalAlignment.Center; r.Margin = new Thickness(12, 0, 0, 0); TextBlock n = Small(done + Lang.T(" de ") + of); n.FontSize = 12.5; n.HorizontalAlignment = HorizontalAlignment.Right; r.Children.Add(n); Share_ t = new Share_(5, new double[] { done, of - done }, "Text", "Track"); t.Margin = new Thickness(0, 5, 0, 0); r.Children.Add(t); DockPanel.SetDock(r, Dock.Right); d.Children.Add(r); }
            StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock name = Label_(g.Name, 14.5); w.Children.Add(name); w.Children.Add(Brief_(have ? Chosen == g.Id ? Lang.T("Em uso") : Lang.T("Neste computador") : Drawer.Size(g.Bytes))); d.Children.Add(w); b.Content = d; AutomationProperties.SetName(b, g.Name); if (of > 0) AutomationProperties.SetHelpText(b, done + Lang.T(" de ") + of); string id = g.Id; b.Click += delegate { modelPick = id; ModelsFill_(); }; return b;
        }

        /// A small label with a drawing. ink: the colour of the drawing. mine: it is about this computer.
        FrameworkElement Seal_(string glyph, string ink, string text, bool mine)
        {
            Border b = new Border(); b.CornerRadius = new CornerRadius(13); b.Padding = new Thickness(10, 4, 11, 5); b.Margin = new Thickness(0, 0, 7, 7); b.BorderThickness = new Thickness(1); b.SetResourceReference(Border.BackgroundProperty, "Fill"); b.SetResourceReference(Border.BorderBrushProperty, mine ? "SoftText" : "Clear"); StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; TextBlock g = Symbol(glyph, ink); g.FontSize = 12.5; g.Width = double.NaN; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0, 1, 7, 0); s.Children.Add(g); TextBlock t = new TextBlock(); t.Text = text; t.FontSize = 13; t.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(t); b.Child = s; return b;
        }
        TextBlock Over_(string text) { TextBlock t = Label_(text, 14); t.Margin = new Thickness(0, 20, 0, 9); return t; }
        /// A coloured dot, how many and what they are.
        FrameworkElement Key_(string ink, int n, string text) { StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.Margin = new Thickness(0, 0, 20, 4); Border b = new Border(); b.Width = b.Height = 9; b.CornerRadius = new CornerRadius(4.5); b.SetResourceReference(Border.BackgroundProperty, ink); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(0, 1, 7, 0); s.Children.Add(b); TextBlock t = new TextBlock(); t.FontWeight = FontWeights.SemiBold; t.Text = n.ToString(); if (n >= 0) s.Children.Add(t); TextBlock w = Small(text); w.Margin = new Thickness(n < 0 ? 0 : 5, 0, 0, 0); s.Children.Add(w); return s; }

        FrameworkElement ModelSheet_(Gguf g, bool blind)
        {
            StackPanel s = new StackPanel(); Border card = Slab_(s); card.Padding = new Thickness(24, 22, 24, 20); Proved.Sheet p = Proved.Of(g); bool screen = modelTask == Curator.Screen, have = here.Exists(delegate(Gguf h) { return h.Id == g.Id; }), busy = fetching == g.Id;
            FrameworkElement act = null; if (blind) act = null; else if (busy) act = Act(Lang.T("Cancelar"), delegate { fetchStop = true; }); else if (have && Chosen == g.Id) act = Seal_("\uE73E", "Good", Lang.T("Em uso"), false); else if (have) act = Strong_(Lang.T("Usar esta"), delegate { UseModel(g.Id); }); else { Button b = Strong_(g.Part > .001 && !example ? Lang.T("Continuar a baixar") : Lang.T("Baixar e usar"), delegate { FetchModel(g); }); b.IsEnabled = fetching == null; act = b; }
            DockPanel top = new DockPanel(); FrameworkElement mark = ModelMark_(g.By, 54); mark.Margin = new Thickness(0, 0, 16, 0); top.Children.Add(mark); if (act != null) { act.VerticalAlignment = VerticalAlignment.Center; act.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(act, Dock.Right); top.Children.Add(act); } StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock name = Large_(g.Name, 22); AutomationProperties.SetHeadingLevel(name, AutomationHeadingLevel.Level2); w.Children.Add(name); TextBlock by = Small(g.By + (p == null ? "" : ", " + Lang.T("licença ") + p.License) + ", " + Drawer.Size(g.Bytes)); by.TextWrapping = TextWrapping.Wrap; by.Margin = new Thickness(0, 2, 0, 0); w.Children.Add(by); top.Children.Add(w); s.Children.Add(top);
            if (busy) { fetchLine = Small(""); fetchLine.Margin = new Thickness(0, 14, 0, 0); AutomationProperties.SetLiveSetting(fetchLine, AutomationLiveSetting.Polite); s.Children.Add(fetchLine); Border track = new Border(); track.Height = 5; track.CornerRadius = new CornerRadius(2.5); track.Margin = new Thickness(0, 7, 0, 0); track.SetResourceReference(Border.BackgroundProperty, "Track"); fetchFill = new Border(); fetchFill.CornerRadius = new CornerRadius(2.5); fetchFill.HorizontalAlignment = HorizontalAlignment.Left; fetchFill.SetResourceReference(Border.BackgroundProperty, "Accent"); track.Child = fetchFill; s.Children.Add(track); } else { fetchLine = null; fetchFill = null; }
            if (modelNote != null) { TextBlock t = Small(modelNote); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 12, 0, 0); t.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); s.Children.Add(t); }
            // the cards it fits in: a sum with the size of the file, and the one where it was measured
            WrapPanel fits = new WrapPanel(); fits.Margin = new Thickness(0, 17, 0, -7); int own = Curator.Size(video); foreach (int gb in new int[] { 4, 6, 8, 12, 16 }) { int f = Gguf.Fit(g.Bytes, gb, 16); bool mine = gb == own; fits.Children.Add(Seal_(f == 0 ? "\uE73E" : "\uE711", f == 0 ? "Good" : "SoftText", gb + " GB" + (mine ? Lang.T(", a sua") : ""), mine)); } if (g.Sees) fits.Children.Add(Seal_("\uE7B3", "SoftText", Lang.T("Entende imagens"), false));
            s.Children.Add(fits); TextBlock sum = Small(Lang.T("Placas em que cabe inteira, pelo tamanho do arquivo.")); sum.FontSize = 12; sum.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(sum);
            if (!screen || p == null || p.Of == 0)
            {
                s.Children.Add(Over_(Lang.T("Nosso teste"))); s.Children.Add(new Share_(12, new double[] { 1 }, "Track")); StackPanel e = new StackPanel(); e.Margin = new Thickness(0, 12, 0, 2); e.Children.Add(Label_(screen ? Lang.T("Ainda não medimos esta") : Lang.T("Ainda não medimos conversa"), 15)); TextBlock t = Small(screen ? Lang.T("Quando ela fizer as provas, a contagem aparece aqui. Até lá, nenhum número.") : Lang.T("As provas que existem são de usar o computador. Conversar é outra coisa, e o número de uma não vale para a outra.")); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 3, 0, 0); e.Children.Add(t); s.Children.Add(e); return card;
            }
            int rest = p.Of - p.Done - p.False; DockPanel line = new DockPanel(); line.Margin = new Thickness(0, 20, 0, 9); TextBlock big = Large_((100.0 * p.Done / p.Of).ToString("0") + "%", 40); big.VerticalAlignment = VerticalAlignment.Bottom; line.Children.Add(big); StackPanel about = new StackPanel(); about.VerticalAlignment = VerticalAlignment.Center; about.Margin = new Thickness(14, 2, 0, 0); about.Children.Add(Label_(Lang.T("dos pedidos terminados no nosso teste"), 15)); TextBlock how = Small(p.Of + Lang.T(" pedidos inéditos, ") + p.Lists + (p.Lists == 1 ? Lang.T(" prova") : Lang.T(" provas")) + Lang.T(", em uma placa de 6 GB")); how.TextWrapping = TextWrapping.Wrap; about.Children.Add(how); line.Children.Add(about); s.Children.Add(line);
            Share_ bar = new Share_(14, new double[] { p.Done, p.False, rest }, "Accent", "Hot", "Track"); AutomationProperties.SetName(bar, p.Done + Lang.T(" de ") + p.Of); s.Children.Add(bar); WrapPanel keys = new WrapPanel(); keys.Margin = new Thickness(0, 10, 0, 0); keys.Children.Add(Key_("Accent", p.Done, Lang.T("terminou"))); keys.Children.Add(Key_("Hot", p.False, Lang.T("disse pronto sem estar"))); keys.Children.Add(Key_("Track", rest, Lang.T("não terminou"))); s.Children.Add(keys);
            List<Proved.Point_> points = Proved.Points(p); if (points.Count > 0) { StackPanel[] two = { new StackPanel(), new StackPanel() }; foreach (Proved.Point_ x in points) two[x.Good ? 0 : 1].Children.Add(ModelPoint_(x)); Grid both = Beside_(new double[] { 1, 1 }, two[0].Children.Count == 0 ? null : two[0], two[1].Children.Count == 0 ? null : two[1]); both.Margin = new Thickness(0, 16, 0, 0); s.Children.Add(both); }
            if (p.Lists > 1) { s.Children.Add(Over_(Lang.T("Quantos terminou em cada prova"))); Runs_ r = new Runs_(p.Runs); AutomationProperties.SetName(r, Lang.T("Quantos terminou em cada prova")); s.Children.Add(r); string odd = ""; for (int i = 0; i < p.Lists; i++) if (p.Runs[i, 2] != 20) odd = Lang.T(" A de ") + p.Runs[i, 1] + Lang.T(" tinha ") + p.Runs[i, 2] + "."; TextBlock t = Small(Lang.T("20 pedidos em cada uma, da mais antiga para a mais nova.") + odd); t.FontSize = 12; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 9, 0, 0); s.Children.Add(t); } return card;
        }
        FrameworkElement ModelPoint_(Proved.Point_ x)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 0, 0, 11); Border b = new Border(); b.Width = b.Height = 28; b.CornerRadius = new CornerRadius(14); b.SetResourceReference(Border.BackgroundProperty, "Fill"); b.VerticalAlignment = VerticalAlignment.Top; b.Margin = new Thickness(0, 3, 12, 0); TextBlock g = Symbol(x.Good ? "\uE73E" : "\uE7BA", x.Good ? "Good" : "Hot"); g.FontSize = 13; g.Width = double.NaN; g.Margin = new Thickness(0); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; b.Child = g; d.Children.Add(b); StackPanel w = new StackPanel(); TextBlock t = Label_(x.Title, 14); t.TextTrimming = TextTrimming.None; t.TextWrapping = TextWrapping.Wrap; w.Children.Add(t); TextBlock m = Small(x.Text); m.TextWrapping = TextWrapping.Wrap; w.Children.Add(m); d.Children.Add(w); return d;
        }

        /// The only place where one stands against another: the same requests and the same version of the program.
        FrameworkElement ModelSame_(Gguf open)
        {
            StackPanel s = new StackPanel(); Border card = Slab_(s); s.Children.Add(Top_(Lang.T("Todas na mesma prova"), Small(Proved.SameOf + Lang.T(" pedidos, ") + (Lang.En ? Proved.SameDayEn : Proved.SameDay)))); foreach (Proved.Match m in Proved.Same)
            {
                Proved.Sheet p = Proved.Of(m.Id); bool on = open != null && m.Id == open.Id; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 0); FrameworkElement mark = ModelMark_(p.By, 32); mark.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(mark); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Label_(p.Name, 13.5); if (!on) { n.FontWeight = FontWeights.Normal; } TextBlock c = Small(m.Done + Lang.T(" de ") + Proved.SameOf + ", " + m.Seconds.ToString("0", Lang.Culture) + Lang.T(" s por pedido")); c.FontSize = 12.5; if (on) c.SetResourceReference(TextBlock.ForegroundProperty, "Text"); DockPanel l = new DockPanel(); DockPanel.SetDock(c, Dock.Right); c.Margin = new Thickness(10, 0, 0, 0); l.Children.Add(c); l.Children.Add(n); w.Children.Add(l); Share_ t = new Share_(7, new double[] { m.Done, m.False, Proved.SameOf - m.Done - m.False }, on ? "Accent" : "Text", "Hot", "Track"); t.Margin = new Thickness(0, 5, 0, 0); AutomationProperties.SetName(t, p.Name + ": " + m.Done + Lang.T(" de ") + Proved.SameOf); w.Children.Add(t); d.Children.Add(w); s.Children.Add(d);
            }
            WrapPanel keys = new WrapPanel(); keys.Margin = new Thickness(0, 14, 0, 0); keys.Children.Add(Key_("Hot", -1, Lang.T("disse pronto sem estar"))); keys.Children.Add(Key_("Track", -1, Lang.T("não terminou"))); s.Children.Add(keys);
            TextBlock f = Small(Lang.T("Os mesmos pedidos e a mesma versão do Box Box, a ") + Proved.SameVersion + Lang.T(". O Box Box mudou depois, e esta prova não foi refeita com todas.")); f.FontSize = 12; f.TextWrapping = TextWrapping.Wrap; f.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(f); return card;
        }

        /// Five stars, filled up to the mean.
        FrameworkElement Stars_(double mean, double size)
        {
            Grid g = new Grid(); g.HorizontalAlignment = HorizontalAlignment.Left; for (int pass = 0; pass < 2; pass++) { StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.HorizontalAlignment = HorizontalAlignment.Left; for (int i = 0; i < 5; i++) { TextBlock t = new TextBlock(); t.Style = (Style)Window.Resources["Glyph"]; t.Text = pass == 0 ? "\uE734" : "\uE735"; t.FontSize = size; t.Width = size + 5; t.SetResourceReference(TextBlock.ForegroundProperty, pass == 0 ? "SoftText" : "Accent"); double part = Math.Max(0, Math.Min(1, mean - i)); if (pass == 1) t.Clip = new RectangleGeometry(new Rect(0, 0, size * part, size * 2)); s.Children.Add(t); } g.Children.Add(s); } AutomationProperties.SetName(g, mean > 0 ? mean.ToString("0.0", Lang.Culture) + Lang.T(" de 5") : Lang.T("Sem nota")); return g;
        }
        /// Who used it: this computer, and the others.
        FrameworkElement ModelHeard_(Gguf g)
        {
            StackPanel s = new StackPanel(); Border card = Slab_(s); List<Voice> all = Voices_(g.Id); Exam_ mine = Mine_(g); s.Children.Add(Top_(Lang.T("Quem usou"), example && staged_ == "muitos" ? Small(Lang.T("dados de exemplo")) : null));
            Func<string, int, int, string, FrameworkElement> row = delegate(string name, int done, int of, string aside) { StackPanel w = new StackPanel(); w.Margin = new Thickness(0, 12, 0, 0); DockPanel l = new DockPanel(); TextBlock c = Small(done + Lang.T(" de ") + of + aside); c.FontSize = 12.5; DockPanel.SetDock(c, Dock.Right); c.Margin = new Thickness(10, 0, 0, 0); l.Children.Add(c); l.Children.Add(Label_(name, 13.5)); w.Children.Add(l); Share_ t = new Share_(7, new double[] { done, of - done }, "Text", "Track"); t.Margin = new Thickness(0, 5, 0, 0); AutomationProperties.SetName(t, name + ": " + done + Lang.T(" de ") + of); w.Children.Add(t); return w; };
            int raters = 0; double sum = 0; foreach (Voice v in all) { raters += v.Raters; sum += v.Mean * v.Raters; } bool used = Chosen == g.Id && here.Exists(delegate(Gguf h) { return h.Id == g.Id; });
            if (used && rating == g.Id) { s.Children.Add(RateRow(g.Id, g.Name)); return card; }
            DockPanel top = new DockPanel(); top.Margin = new Thickness(0, 12, 0, 0); if (raters > 0) { TextBlock n = Large_((sum / raters).ToString("0.0", Lang.Culture), 30); n.Margin = new Thickness(0, 0, 14, 0); n.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(n); }
            if (used) { int lacks = example ? 0 : Votes.Load(Folder).Lacks(g.Id); Button rate = Chip(Lang.T("Avaliar"), delegate { Rate_(g.Id); }); rate.Margin = new Thickness(10, 0, 0, 0); rate.VerticalAlignment = VerticalAlignment.Center; rate.IsEnabled = lacks == 0; if (lacks > 0) { rate.ToolTip = Lang.T("Dá para avaliar depois de ") + Votes.Least + Lang.T(" minutos de trabalho dela. Faltam ") + lacks + "."; ToolTipService.SetShowOnDisabled(rate, true); } DockPanel.SetDock(rate, Dock.Right); top.Children.Add(rate); }
            StackPanel say = new StackPanel(); say.VerticalAlignment = VerticalAlignment.Center; say.Children.Add(Stars_(raters > 0 ? sum / raters : 0, 16)); TextBlock who = Small(raters == 0 ? Lang.T("Ninguém avaliou ainda") : raters + (raters == 1 ? Lang.T(" pessoa") : Lang.T(" pessoas"))); who.Margin = new Thickness(0, 4, 0, 0); say.Children.Add(who); top.Children.Add(say); s.Children.Add(top);
            all.Sort(delegate(Voice a, Voice b) { return a.Gb.CompareTo(b.Gb); }); foreach (Voice v in all) if (v.Of > 0) s.Children.Add(row(v.Gb <= 0 ? Lang.T("Sem placa") : Lang.T("Placa de ") + v.Gb + " GB", v.Done, v.Of, ", " + v.People + (v.People < Curator.Voices ? Lang.T(" PCs, é pouco") : " PCs")));
            Border cut = Rule(); cut.Margin = new Thickness(0, 14, 0, 0); s.Children.Add(cut); if (mine != null) s.Children.Add(row(Lang.T("Neste computador"), mine.Done, mine.Of, modelTask == Curator.Screen ? Lang.T(" pedidos seus") : Lang.T(" perguntas"))); else { StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal; p.Margin = new Thickness(0, 12, 0, 0); TextBlock i = Symbol("\uE7F8", "SoftText"); i.FontSize = 15; i.Width = 26; p.Children.Add(i); p.Children.Add(Small(Lang.T("Nada contado neste computador"))); s.Children.Add(p); } return card;
        }
    }
}
