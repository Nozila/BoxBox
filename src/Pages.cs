using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace BoxBox
{
    /// The window, second part: monitors, benchmark, driver and recommended graphics.
    sealed partial class Ui
    {
        // ---- monitors
        void Monitors(Stats s, bool live)
        {
            bool play = s.Game != null; Func<int, int[]> old = delegate(int i) { return s.Past != null && s.Past.Length > i ? s.Past[i] : null; }; Get<Spark>("CpuSpark").Set(old(4), s.CpuHot ? "Hot" : "Cpu"); Get<Spark>("GpuSpark").Set(old(5), s.Near ? "Hot" : "Gpu"); Say("CpuModel", cpuName); Say("GpuModel", gpuName);
            Say("CpuClock", s.CpuMhz > 0 ? Num(s.CpuMhz / 1000, "0.00") + " GHz" : "–"); Say("CpuPower", s.CpuWatts > 0 ? Num(s.CpuWatts, "0") + " W" : "–"); Say("CpuLoad", s.CpuUse < 0 ? "–" : Num(s.CpuUse, "0") + "%"); Say("CpuFan", s.FanCpu < 0 ? "–" : s.FanCpu == 0 ? Lang.T("Parada") : Num(s.FanCpu, "0"));
            Say("GpuClock", s.GpuMhz > 0 ? Num(s.GpuMhz / 1000, "0.00") + " GHz" : "–"); Say("GpuPower", s.GpuWatts > 0 ? Num(s.GpuWatts, "0") + " W" : "–"); Say("GpuLoad", s.GpuUse < 0 ? "–" : Num(s.GpuUse, "0") + "%"); Say("GpuFan", s.FanGpu < 0 ? "–" : s.FanGpu == 0 ? Lang.T("Parada") : Num(s.FanGpu, "0"));
            Say("CoreText", s.Core < 0 ? "–" : Num(s.Core, "0") + "%"); Get<Cores>("CoreBars").Set(s.Cores); double full = s.VideoTotal > 0 ? s.VideoUsed / s.VideoTotal : 0, used = s.TotalGb - s.FreeGb; Say("VideoText", s.VideoTotal > 0 ? Num(s.VideoUsed, "0.0") + Lang.T(" de ") + Num(s.VideoTotal, "0.0") + " GB" : "–"); Get<Meter>("VideoMeter").Set(full, full >= .95 ? "Hot" : "Gpu");
            double force = Facts.Load(s.GpuUse, s.GpuMhz, book.Facts.Best); Say("VideoNote", play && force >= 0 ? Lang.T("Usando ") + Percent(force) + Lang.T(" da força que ela já mostrou aqui") : full <= 0 ? Lang.T("Este driver não informa") : full >= .95 ? Lang.T("Quase cheia") : Num(s.VideoTotal - s.VideoUsed, "0.0") + Lang.T(" GB livres")); Say("RamText", s.FreeGb < 0 ? "–" : Num(used, "0.0") + Lang.T(" de ") + Num(s.TotalGb, "0.0") + " GB"); Get<Meter>("RamMeter").Set(s.TotalGb > 0 ? used / s.TotalGb : 0, s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory ? "Hot" : "Accent"); Say("RamNote", s.FreeGb < 0 ? Lang.T("Sem leitura") : play && s.Heavy.Count > 0 ? Lang.T("Fora o jogo: ") + string.Join(", ", s.Heavy.ToArray()) : Num(s.FreeGb, "0.0") + Lang.T(" GB livres"));
            Say("BatteryText", s.Unplugged ? Lang.T("Na bateria") : s.Charge > 0 ? Lang.T("Na tomada, até ") + s.Charge + "%" : Lang.T("Na tomada")); Tint("BatteryText", s.Unplugged ? "Hot" : "SoftText"); Holder(s, live);
        }
        string cpuName = "", gpuName = "";
        /// "12th Gen Intel(R) Core(TM) i5-12500H" -> "Core i5-12500H"
        internal static string Short(string n) { if (n == null) return ""; n = System.Text.RegularExpressions.Regex.Replace(n, @"\((R|TM|C)\)|\d+th Gen|Intel|AMD|NVIDIA|GeForce|Laptop GPU|CPU|Processor|\d+-Core|@.*$", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return System.Text.RegularExpressions.Regex.Replace(n, @"\s+", " ").Trim(); }
        void Names_()
        {
            if (example && Grand) { cpuName = "Ryzen 7 9800X3D"; gpuName = "RTX 5090"; return; } if (example) { cpuName = "Ryzen 7 5800H"; gpuName = "RTX 3060"; return; } using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) if (k != null) cpuName = Short(k.GetValue("ProcessorNameString") as string); gpuName = Short(DriverNews.Chip());
        }

        // ---- benchmark
        Test chosen, other; string shownTests, sure;
        void ShowTests()
        {
            if (shownBlank != BlankKey_(config)) TestBlank_(); /* another shortcut or another area was chosen since */ List<Test> all = book.Tests; ListBox list = Get<ListBox>("TestList"); string key = bookSeen + bookLost + all.Count + "|" + (all.Count > 0 ? all[0].File + all[0].When : ""); if (key == shownTests) return; bool fresh = shownTests != null; shownTests = key; if (fresh || chosen == null || !all.Contains(chosen)) chosen = all.Count > 0 ? all[0] : null; if (other != null && !all.Contains(other) || other == chosen) other = null; FillTests(); TestDetail();
        }
        void FillTests()
        {
            ListBox list = Get<ListBox>("TestList"); loading = true; list.Items.Clear(); foreach (Test t in book.Tests) { ListBoxItem i = new ListBoxItem(); i.Tag = t; DockPanel d = new DockPanel(); TextBlock n = new TextBlock(); n.Text = t.Sum.Fps.ToString("0"); n.FontSize = 22; n.FontWeight = FontWeights.SemiBold; n.Width = 48; n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock a = new TextBlock(); a.Text = t.Title; a.TextTrimming = TextTrimming.CharacterEllipsis; w.Children.Add(a); w.Children.Add(Small(TestWhen(t) + (t == other ? Lang.T(", comparado") : ""))); d.Children.Add(w); i.Content = d; AutomationProperties.SetName(i, t.Title + ", " + n.Text + " FPS, " + TestWhen(t)); list.Items.Add(i); if (t == chosen) list.SelectedItem = i; }
            loading = false; Get<Border>("TestSide").Visibility = If(book.Tests.Count > 0);
        }
        string TestWhen(Test t) { DateTime d = Store.Time(t.When); return (d.Date == Today.Date ? Lang.T("Hoje") : d.Date == Today.Date.AddDays(-1) ? Lang.T("Ontem") : d.ToString(Lang.F("d 'de' MMMM"), Lang.Culture)) + ", " + Clock.Hour(d); }
        void TestDetail()
        {
            Get<StackPanel>("TestBody").Visibility = Get<DockPanel>("TestHero").Visibility = If(chosen != null); Room_(); StackPanel none = Get<StackPanel>("TestEmpty"); none.Visibility = If(chosen == null); for (int i = none.Children.Count - 1; i >= 0; i--) if ((none.Children[i] as FrameworkElement).Tag as string == "gap") none.Children.RemoveAt(i); if (chosen == null) { FrameworkElement gap = Gap_(); if (gap != null) { Border box = Slab_(gap); box.Padding = new Thickness(22, 4, 22, 4); box.Margin = new Thickness(0, 0, 0, 24); box.Tag = "gap"; none.Children.Insert(0, box); } return; } Figures f = chosen.Sum, g = other == null ? null : other.Sum; sure = null; Say("TestTitle", f.Headline()); Say("TestText", f.Detail()); Say("TestAbout", chosen.Title + ". " + TestWhen(chosen) + (chosen.Cut ? Lang.T(", interrompido") : "") + (chosen.Setup == "" ? "" : Lang.T(", com ") + chosen.Setup) + "."); Get<Button>("DropTest").Content = Lang.T("Apagar");
            Numbers_(f, g); foreach (string c in new string[] { "Frames", "Curve", "Temp", "Clock", "Watts", "Use" }) Get<TestChart>("Chart" + c).Set(chosen, other); bool real; Get<StackPanel>("VersusBox").Visibility = If(other != null); if (other != null) { Say("VersusTitle", Lang.T("Comparado com ") + other.Title + ", " + Talk.Lower(TestWhen(other))); Say("VersusText", Figures.Compare(chosen, other, out real)); } Get<StackPanel>("FramesKey").Visibility = Get<StackPanel>("CurveKey").Visibility = If(other != null);
            ComboLike(); Laps_(); StackPanel[] in_ = new StackPanel[3]; StackPanel t = null; string[] parts = { Lang.T("Quadros"), Lang.T("Processador e placa"), Lang.T("Energia e memória") }; Action<int> part = delegate(int n) { t = in_[n] = new StackPanel(); t.Children.Add(Figure(true, parts[n], Lang.T("Este teste"), Lang.T("Comparado"), Lang.T("Diferença"))); }; part(0);
            Action<string, double, double, string, string, bool> row = delegate(string name, double x, double y, string format, string unit, bool more) { t.Children.Add(Rule()); double d = y > 0 && x >= 0 ? x / y - 1 : 0; t.Children.Add(Figure(false, name, x < 0 ? "–" : Num(x, format) + unit, g == null || y < 0 ? "–" : Num(y, format) + unit, g == null || y <= 0 || x < 0 ? "" : Math.Abs(d) < .01 ? Lang.T("Igual") : (d > 0 ? "+" : "−") + Num(Math.Abs(d) * 100, "0") + "%" + (d > 0 == more ? Lang.T(", melhor") : Lang.T(", pior")))); };
            if (g != null) /* with nothing to compare, these three are already on top */ { row(Lang.T("Média de FPS"), f.Fps, g == null ? -1 : g.Fps, "0.0", "", true); row(Lang.T("1% mais lentos"), f.Low, g == null ? -1 : g.Low, "0.0", " FPS", true); row(Lang.T("0,1% mais lentos"), f.Lowest, g == null ? -1 : g.Lowest, "0.0", " FPS", true); } int goal = config.Hud.FpsWarn > 0 ? config.Hud.FpsWarn : 60; row(Lang.T("Tempo abaixo de ") + goal + " FPS", f.Under(goal) * 100, g == null ? -1 : g.Under(goal) * 100, "0.0", "%", false); row(Lang.T("99% dos quadros em até"), f.Most, g == null ? -1 : g.Most, "0.0", " ms", false); row(Lang.T("Variação entre quadros"), f.Pace, g == null ? -1 : g.Pace, "0.00", " ms", false); row(Lang.T("Tempo perdido em engasgos"), f.Lost * 100, g == null ? -1 : g.Lost * 100, "0.0", "%", false); part(1);
            row(Lang.T("Processador"), f.Mean[Test.CpuTemp], g == null ? -1 : g.Mean[Test.CpuTemp], "0", " °C", false); row(Lang.T("Clock do processador"), f.Mean[Test.CpuMhz] / 1000, g == null ? -1 : g.Mean[Test.CpuMhz] / 1000, "0.00", " GHz", true); row(Lang.T("Placa de vídeo"), f.Mean[Test.GpuTemp], g == null ? -1 : g.Mean[Test.GpuTemp], "0", " °C", false); row(Lang.T("Clock da placa"), f.Mean[Test.GpuMhz] / 1000, g == null ? -1 : g.Mean[Test.GpuMhz] / 1000, "0.00", " GHz", true); part(2); row(Lang.T("FPS por watt"), f.PerWatt, g == null ? -1 : g.PerWatt, "0.00", "", true); row(Lang.T("Memória de vídeo, máximo"), f.MostVideo, g == null ? -1 : g.MostVideo, "0.0", " GB", false); row(Lang.T("RAM livre, mínimo"), f.LeastFree, g == null ? -1 : g.LeastFree, "0.0", " GB", true); testParts = in_; Parts_(true);
        }
        StackPanel[] testParts; int partsIn;
        /// The numbers in as many columns as keep the name beside its value. Compared, each line has four things in it, and takes the double of the room.
        void Parts_(bool again)
        {
            Grid to = Get<Grid>("TestTable"); double w = to.ActualWidth; if (testParts == null || w < 100) return; int n = other == null ? w >= 760 ? 3 : w >= 480 ? 2 : 1 : w >= 860 ? 2 : 1; if (!again && n == partsIn) return; partsIn = n; foreach (UIElement e in to.Children) ((Panel)e).Children.Clear(); to.Children.Clear(); to.ColumnDefinitions.Clear();
            for (int c = 0; c < n; c++) { StackPanel s = new StackPanel(); s.Margin = new Thickness(c == 0 ? 0 : 18, 0, c == n - 1 ? 0 : 18, 0); to.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(s, c); to.Children.Add(s); } for (int i = 0; i < testParts.Length; i++) { StackPanel p = (StackPanel)to.Children[Math.Min(i, n - 1)]; testParts[i].Margin = new Thickness(0, p.Children.Count == 0 ? 0 : 14, 0, 0); p.Children.Add(testParts[i]); }
        }
        /// Two cards side by side where both fit, and the four charts in one row or in two. The list of recordings ends with what is beside it, and rolls when there are many.
        void Room_()
        {
            Grid pair = Get<Grid>("TestPair"); double w = pair.ActualWidth; if (w >= 100) { bool one = w < 900; Border a = Get<Border>("TestAgain"), b = Get<Border>("TestFlow"); Grid.SetColumnSpan(a, one ? 3 : 1); Grid.SetColumnSpan(b, one ? 3 : 1); Grid.SetColumn(b, one ? 0 : 2); Grid.SetRow(b, one ? 1 : 0); b.Margin = new Thickness(0, one ? 14 : 0, 0, 0); Get<System.Windows.Controls.Primitives.UniformGrid>("TestWhy").Columns = w < 1040 ? 2 : 4; }
            FrameworkElement hero = Get<DockPanel>("TestHero"); double free = (chosen == null ? Get<StackPanel>("TestEmpty") : hero).DesiredSize.Height - Get<Border>("TestMake").DesiredSize.Height - 14; Get<Border>("TestSide").MaxHeight = Math.Max(230, free);
        }
        void WireBench_()
        {
            Get<Grid>("TestTable").SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) Parts_(false); }; Get<Grid>("TestPair").SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) Room_(); }; Get<Border>("TestMake").SizeChanged += delegate { Room_(); };
            ListBox list = Get<ListBox>("TestList"); list.PreviewMouseWheel += delegate(object o, System.Windows.Input.MouseWheelEventArgs e) { ScrollViewer v = Inner_(list); if (v == null || v.ScrollableHeight > 0) return; e.Handled = true; Get<ScrollViewer>("TestScroll").RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent }); }; /* a list with nothing to roll does not hold the wheel of the page */
        }
        static ScrollViewer Inner_(DependencyObject o) { ScrollViewer v = o as ScrollViewer; for (int i = 0; v == null && i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(o); i++) v = Inner_(System.Windows.Media.VisualTreeHelper.GetChild(o, i)); return v; }
        /// The five numbers that say how it went, side by side; with another test open, how much each one changed.
        void Numbers_(Figures f, Figures g)
        {
            System.Windows.Controls.Primitives.UniformGrid to = Get<System.Windows.Controls.Primitives.UniformGrid>("TestNumbers"); to.Children.Clear(); Action<string, string, double, double, bool, string> one = delegate(string value, string name, double x, double y, bool more, string ink)
            {
                StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Style = (Style)Window.Resources["Number"]; n.FontSize = to.Children.Count == 0 ? 60 : 44; n.LineHeight = 64; n.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; n.Text = value; if (y >= 0 && x >= 0) n.ToolTip = Num(x, "0.0"); if (ink != null) n.SetResourceReference(TextBlock.ForegroundProperty, ink); s.Children.Add(n); TextBlock t = Small(name); t.Margin = new Thickness(2, 0, 10, 0); s.Children.Add(t);
                if (g != null && y > 0 && x >= 0) { double d = x / y - 1; TextBlock c = new TextBlock(); c.FontSize = 13; c.FontWeight = FontWeights.SemiBold; c.Margin = new Thickness(2, 3, 0, 0); c.Text = Math.Abs(d) < .01 ? Lang.T("Igual") : (d > 0 ? "+" : "−") + Num(Math.Abs(d) * 100, "0") + "%"; c.SetResourceReference(TextBlock.ForegroundProperty, Math.Abs(d) < .01 ? "SoftText" : d > 0 == more ? "Good" : "Hot"); s.Children.Add(c); } to.Children.Add(s);
            };
            one(f.Fps.ToString("0"), Lang.T("FPS em média"), f.Fps, g == null ? 0 : g.Fps, true, null); one(f.Low.ToString("0"), Lang.T("1% mais lentos"), f.Low, g == null ? 0 : g.Low, true, null); one(f.Lowest < 0 ? "–" : f.Lowest.ToString("0"), Lang.T("0,1% mais lentos"), f.Lowest, g == null ? 0 : g.Lowest, true, null); one(f.Stutters.ToString("0"), f.Stutters == 1 ? Lang.T("Engasgo") : Lang.T("Engasgos"), f.Stutters, g == null ? 0 : g.Stutters, false, f.Stutters > 0 ? "Hot" : null);
            bool cpu = f.CpuShare >= f.GpuShare; double held = Math.Max(f.CpuShare, f.GpuShare); if (held > 0) one((held * 100).ToString("0") + "%", cpu ? Lang.T("Do tempo no limite do processador") : Lang.T("Do tempo no limite da placa"), -1, 0, false, cpu ? "Cpu" : "Gpu");
        }
        Grid Figure(bool head, params string[] cells)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, head ? 4 : 8, 0, 8); double[] wide = { 2, 1, 1, 1.2 }; int n = other == null ? 2 : 4; for (int i = 0; i < (head && other == null ? 1 : n); i++) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(wide[i], GridUnitType.Star); g.ColumnDefinitions.Add(c); TextBlock t = new TextBlock(); t.Text = cells[i]; if (i > 0) { t.HorizontalAlignment = HorizontalAlignment.Right; if (!head) t.FontWeight = i == 1 ? FontWeights.SemiBold : FontWeights.Normal; } if (head) { t.FontSize = 13; if (i == 0) t.FontWeight = FontWeights.SemiBold; t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); } Grid.SetColumn(t, i); g.Children.Add(t); } return g;
        }
        /// The recordings it can be compared with: same game first, up to four.
        void ComboLike()
        {
            ListBox p = Get<ListBox>("VersusList"); bool was = loading; loading = true; p.Items.Clear(); List<Test> l = book.Tests.FindAll(delegate(Test t) { return t != chosen && t.Key == chosen.Key; }); if (l.Count > 3) l.RemoveRange(3, l.Count - 3); Get<Border>("VersusPick").Visibility = If(l.Count > 0); foreach (Test t in l) { Test pick = t; ListBoxItem b = new ListBoxItem(); b.Content = Num(t.Sum.Fps, "0") + " FPS, " + Talk.Lower(TestWhen(t)); b.Tag = pick; b.IsSelected = t == other; p.Items.Add(b); } if (l.Count > 0) { ListBoxItem none = new ListBoxItem(); none.Content = Lang.T("Nenhum"); none.IsSelected = other == null; p.Items.Insert(0, none); } loading = was;
        }
        void TestState(Stats s)
        {
            Button go = Get<Button>("Record"); bool can = example || Setup.EveryFrame; go.Content = s.Test == 2 ? Lang.T("Parar") : s.Test == 1 ? Lang.T("Cancelar") : Lang.T("Gravar teste"); go.IsEnabled = can && (s.Game != null || s.Test > 0); Get<Border>("TestUnlock").Visibility = If(!can);
            Say("RecordText", s.Test == 1 ? Lang.T("Volte para o jogo. A gravação começa sozinha em 2 segundos.") : s.Test == 2 ? Lang.T("Gravando, faltam ") + s.TestLeft + Lang.T(" segundos. Fique no jogo.") : s.Test == 3 ? s.TestText ?? "" : s.Game == null ? Lang.T("Abra um jogo para gravar.") : Lang.T("Ou use Ctrl + Shift + F10 dentro do jogo."));
        }

        // ---- driver
        DriverNews news; bool asking, newsRead; string newsAt;
        /// Once a day by itself, when the page of the card is open. The last answer is shown meanwhile.
        void NewsAlone_()
        {
            if (example) return; DateTime now = DateTime.Now; if (!newsRead) { newsRead = true; Unasked.Turn t = Unasked.Get(Folder, "nvidia"); if (news == null && (news = DriverNews.Back(Unasked.Last(t, now))) != null) newsAt = t.Had; } if (!asking && Alone_("nvidia", 24)) AskNews(true);
        }
        void AskNews(bool alone)
        {
            asking = true; string at = Folder; DriverText(); ThreadPool.QueueUserWorkItem(delegate { DriverNews n; try { n = DriverNews.Ask(DriverNews.Chip()); } catch (Exception) { n = new DriverNews { Problem = Lang.T("A pergunta para a NVIDIA falhou. Confira a internet e tente de novo.") }; } if (n.Problem == null) Unasked.Got(at, "nvidia", n.Kept, DateTime.Now); Window.Dispatcher.BeginInvoke(new Action(delegate { asking = false; if (n.Problem == null || !alone || news == null) { news = n; newsAt = n.Problem == null ? Store.Stamp(DateTime.Now) : null; } DriverText(); if (page == "games") Stuck_(); })); });
        }
        void DriverText()
        {
            DateTime since = DateTime.MinValue; string mine = example ? "598.12" : Changes.Driver(out since); if (example && news == null) news = SampleNews(); int falls = Failures.Stock(book.Failures, 7, Today); Get<Border>("DriverCard").Visibility = If(mine != null && !noNvidia); Elsewhere(); if (mine == null) return; if (!noNvidia) NewsAlone_(); Say("DriverTitle", Lang.T("Driver da NVIDIA ") + mine); bool newer = news != null && news.Problem == null && DriverNews.Newer(news.Version, mine);
            Say("DriverText", asking ? Lang.T("Perguntando para a NVIDIA.") : news == null ? !example && Unasked.On(Folder) ? Lang.T("Procuro no site da NVIDIA uma vez por dia, sem mandar nada seu, e nunca com um jogo aberto.") : Lang.T("Procuro no site da NVIDIA só quando você pede, sem mandar nada seu.") : news.Problem != null ? news.Problem : newer ? Lang.T("Saiu o ") + news.Version + (news.Date == null ? "" : Lang.T(", de ") + Dated_(news.Date)) + (news.Size == null ? "" : ", " + news.Size) + "." + Checked_(newsAt, DateTime.Now).Replace(Lang.T(" Conferido "), "\n" + Lang.T(" Conferido ").Trim() + " ") : Lang.T("É o mais novo para esta placa.") + Checked_(newsAt, DateTime.Now) + (falls > 0 ? Lang.T(" Mesmo assim a placa caiu nos últimos dias, então a causa pode ser outra.") : ""));
            DriverCase_(newer && !asking ? Case_(mine, since) : null); Button b = Get<Button>("DriverGo"); b.IsEnabled = !asking; DateTime at = Store.Time(newsAt); bool fresh = !newer && news != null && news.Problem == null && at > DateTime.MinValue && (DateTime.Now - at).TotalHours < 24; b.Visibility = If(!asking && !fresh); b.Content = newer && news.Page != null ? Lang.T("Abrir na NVIDIA") : Lang.T("Procurar atualização");
        }
        void DriverClick()
        {
            if (news != null && news.Problem == null && news.Page != null && (string)Get<Button>("DriverGo").Content == Lang.T("Abrir na NVIDIA")) { try { System.Diagnostics.Process.Start(news.Page); } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu o navegador.")); } return; } if (!asking && !example) AskNews(false);
        }

        void WirePages()
        {
            OnList("TestSeconds", delegate(int v) { config.TestSeconds = v; }); Get<Button>("Record").Click += delegate { link.Command = 5; tick = 2; }; Get<Button>("Film").Click += delegate { link.Command = BoxBox.Clip.Toggle; tick = 2; }; Get<FrameworkElement>("FilmArea").Visibility = BoxBox.Clip.Here || config.Tape.Own || example ? Visibility.Visible : Visibility.Collapsed; Get<Button>("DriverGo").Click += delegate { DriverClick(); }; Get<Button>("TestUnlockGo").Click += delegate { Unlock(); };
            ListBox versus = Get<ListBox>("VersusList"); versus.SelectionChanged += delegate { ListBoxItem i = versus.SelectedItem as ListBoxItem; if (loading || i == null) return; other = i.Tag as Test; Window.Dispatcher.BeginInvoke(new Action(delegate { FillTests(); TestDetail(); })); };
            ListBox tests = Get<ListBox>("TestList"); tests.SelectionChanged += delegate { ListBoxItem i = tests.SelectedItem as ListBoxItem; if (loading || i == null) return; chosen = (Test)i.Tag; if (other == chosen || other != null && other.Key != chosen.Key) other = null; FillTests(); TestDetail(); Get<ScrollViewer>("TestScroll").ScrollToTop(); };
            Get<Button>("DropTest").Click += delegate { if (chosen == null || chosen.File == null) return; if (sure != chosen.File) { sure = chosen.File; Get<Button>("DropTest").Content = Lang.T("Apagar mesmo?"); return; } try { File.Delete(chosen.File); book.Tests.Remove(chosen); } catch (IOException) { Fail_(Lang.T("Não consegui apagar: outro programa está usando esse teste.")); } catch (UnauthorizedAccessException) { Fail_(Lang.T("O Windows não deixou apagar esse teste.")); } chosen = null; shownTests = null; ShowTests(); };
            WireLaps(); WireBench_(); WirePlan(); WireDials(); WireFits(); WireControls(); WireCloak(); WireReels(); WireLook(); WireDesk(); WireHud(); WireAssist(); WireLinks(); WireBlanks(); WireElsewhere(); Get<Button>("FreeAgain").Click += delegate { Seek(true); shownGifts = null; Gifts_(); };
        }

        /// A recording that never happened, only for the pictures and the tests.
        internal static Test Imagined(string key, string name, string part, string when, double ms, bool cpu, int seed)
        {
            Random r = new Random(seed); Test t = new Test(); t.When = when; t.Key = key; t.Name = name; t.Part = part; t.Driver = "598.12"; t.File = when; List<int> f = new List<int>(); double sum = 0, drift = 0; int second = 0; while (sum < 60000) { drift += (r.NextDouble() - .5) * .35 - drift * .02; double v = ms + drift + 1.6 * Math.Sin(sum / 7000) + (r.NextDouble() - .5) * 1.6; if (r.NextDouble() < .0022) v *= 2.6 + r.NextDouble() * 1.6; f.Add((int)(v * 1000)); sum += v; if (sum / 1000 >= second + 1) { second++; double k = Math.Sin(second / 9.0); t.Each.Add(new double[] { sum / 1000, Math.Round(94 + k + r.NextDouble()), 3100 + 160 * k + r.Next(60), 56 + r.Next(9), 36 + 2 * k, Math.Round((cpu ? 70 : 82) + second / 20.0), (cpu ? 1690 : 1980) + r.Next(40), (cpu ? 84 : 98) + r.Next(2), (cpu ? 36 : 48) + r.NextDouble() * 2, 1.9 - second * .006, 97, 5.1 + second * .008, cpu ? 1 : r.NextDouble() < .8 ? 2 : 0 }); } } t.Frames = f.ToArray(); return t;
        }
    }
}
