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

namespace Cerne
{
    /// The window, second part: monitors, benchmark, driver and recommended graphics.
    sealed partial class Ui
    {
        // ---- monitors
        void Monitors(Stats s, bool live)
        {
            bool play = s.Game != null; Func<int, int[]> old = delegate(int i) { return s.Past != null && s.Past.Length > i ? s.Past[i] : null; }; Get<Spark>("CpuSpark").Set(old(4), s.CpuHot ? "Hot" : "Cpu"); Get<Spark>("GpuSpark").Set(old(5), s.Near ? "Hot" : "Gpu"); Say("CpuModel", cpuName); Say("GpuModel", gpuName);
            Say("CpuClock", s.CpuMhz > 0 ? Num(s.CpuMhz / 1000, "0.00") + " GHz" : "–"); Say("CpuPower", s.CpuWatts > 0 ? Num(s.CpuWatts, "0") + " W" : "–"); Say("CpuLoad", s.CpuUse < 0 ? "–" : Num(s.CpuUse, "0") + "%"); Say("CpuFan", s.FanCpu < 0 ? "–" : s.FanCpu == 0 ? "Parada" : Num(s.FanCpu, "0"));
            Say("GpuClock", s.GpuMhz > 0 ? Num(s.GpuMhz / 1000, "0.00") + " GHz" : "–"); Say("GpuPower", s.GpuWatts > 0 ? Num(s.GpuWatts, "0") + " W" : "–"); Say("GpuLoad", s.GpuUse < 0 ? "–" : Num(s.GpuUse, "0") + "%"); Say("GpuFan", s.FanGpu < 0 ? "–" : s.FanGpu == 0 ? "Parada" : Num(s.FanGpu, "0"));
            Say("CoreText", s.Core < 0 ? "–" : Num(s.Core, "0") + "%"); Get<Cores>("CoreBars").Set(s.Cores); double full = s.VideoTotal > 0 ? s.VideoUsed / s.VideoTotal : 0, used = s.TotalGb - s.FreeGb; Say("VideoText", s.VideoTotal > 0 ? Num(s.VideoUsed, "0.0") + " de " + Num(s.VideoTotal, "0.0") + " GB" : "–"); Get<Meter>("VideoMeter").Set(full, full >= .95 ? "Hot" : "Gpu");
            double force = Facts.Load(s.GpuUse, s.GpuMhz, book.Facts.Best); Say("VideoNote", play && force >= 0 ? "Usando " + Percent(force) + " da força que ela já mostrou aqui" : full <= 0 ? "Sem leitura" : full >= .95 ? "Quase cheia" : Num(s.VideoTotal - s.VideoUsed, "0.0") + " GB livres"); Say("RamText", s.FreeGb < 0 ? "–" : Num(used, "0.0") + " de " + Num(s.TotalGb, "0.0") + " GB"); Get<Meter>("RamMeter").Set(s.TotalGb > 0 ? used / s.TotalGb : 0, s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory ? "Hot" : "Accent"); Say("RamNote", s.FreeGb < 0 ? "Sem leitura" : play && s.Heavy.Count > 0 ? "Fora o jogo: " + string.Join(", ", s.Heavy.ToArray()) : Num(s.FreeGb, "0.0") + " GB livres");
            Say("BatteryText", s.Unplugged ? "Na bateria" : s.Charge > 0 ? "Na tomada, até " + s.Charge + "%" : "Na tomada"); Tint("BatteryText", s.Unplugged ? "Hot" : "SoftText"); Holder(s, live);
        }
        string cpuName = "", gpuName = "";
        /// "12th Gen Intel(R) Core(TM) i5-12500H" -> "Core i5-12500H"
        internal static string Short(string n) { if (n == null) return ""; n = System.Text.RegularExpressions.Regex.Replace(n, @"\((R|TM|C)\)|\d+th Gen|Intel|AMD|NVIDIA|GeForce|Laptop GPU|CPU|Processor|\d+-Core|@.*$", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return System.Text.RegularExpressions.Regex.Replace(n, @"\s+", " ").Trim(); }
        void Names_()
        {
            if (example) { cpuName = "Core i5-12500H"; gpuName = "RTX 4050"; return; } using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) if (k != null) cpuName = Short(k.GetValue("ProcessorNameString") as string); gpuName = Short(DriverNews.Chip());
        }

        // ---- benchmark
        Test chosen, other; string shownTests, sure;
        void ShowTests()
        {
            List<Test> all = book.Tests; ListBox list = Get<ListBox>("TestList"); string key = all.Count + "|" + (all.Count > 0 ? all[0].File + all[0].When : ""); if (key == shownTests) return; bool fresh = shownTests != null; shownTests = key; if (fresh || chosen == null || !all.Contains(chosen)) chosen = all.Count > 0 ? all[0] : null; if (other != null && !all.Contains(other) || other == chosen) other = null; FillTests(); TestDetail();
        }
        void FillTests()
        {
            ListBox list = Get<ListBox>("TestList"); loading = true; list.Items.Clear(); foreach (Test t in book.Tests) { ListBoxItem i = new ListBoxItem(); i.Tag = t; DockPanel d = new DockPanel(); TextBlock n = new TextBlock(); n.Text = t.Sum.Fps.ToString("0"); n.FontSize = 22; n.FontWeight = FontWeights.SemiBold; n.Width = 48; n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock a = new TextBlock(); a.Text = t.Title; a.TextTrimming = TextTrimming.CharacterEllipsis; w.Children.Add(a); w.Children.Add(Small(TestWhen(t) + (t == other ? ", comparado" : ""))); d.Children.Add(w); i.Content = d; AutomationProperties.SetName(i, t.Title + ", " + n.Text + " FPS, " + TestWhen(t)); list.Items.Add(i); if (t == chosen) list.SelectedItem = i; }
            loading = false; Get<TextBlock>("NoTests").Visibility = If(book.Tests.Count == 0);
        }
        string TestWhen(Test t) { DateTime d = Store.Time(t.When); return (d.Date == Today.Date ? "Hoje" : d.Date == Today.Date.AddDays(-1) ? "Ontem" : d.ToString("d 'de' MMMM", Br)) + ", " + d.ToString("HH:mm"); }
        void TestDetail()
        {
            Get<StackPanel>("TestBody").Visibility = If(chosen != null); Get<StackPanel>("TestEmpty").Visibility = If(chosen == null); if (chosen == null) return; Figures f = chosen.Sum, g = other == null ? null : other.Sum; sure = null; Say("TestTitle", f.Headline()); Say("TestText", f.Detail()); Say("TestAbout", chosen.Title + ". " + TestWhen(chosen) + (chosen.Cut ? ", interrompido" : "") + (chosen.Setup == "" ? "" : ", com " + chosen.Setup) + "."); Get<Button>("DropTest").Content = "Apagar";
            Say("TestFps", f.Fps.ToString("0")); Say("TestLow", f.Low.ToString("0")); Say("TestLowest", f.Lowest < 0 ? "–" : f.Lowest.ToString("0")); foreach (string c in new string[] { "Frames", "Curve", "Temp", "Clock", "Watts", "Use" }) Get<TestChart>("Chart" + c).Set(chosen, other); bool real; Get<Border>("VersusBox").Visibility = If(other != null); if (other != null) { Say("VersusTitle", "Comparado com " + other.Title + ", " + TestWhen(other).ToLowerInvariant()); Say("VersusText", Figures.Compare(chosen, other, out real)); } Get<StackPanel>("FramesKey").Visibility = Get<StackPanel>("CurveKey").Visibility = If(other != null);
            ComboLike(); StackPanel t = Get<StackPanel>("TestTable"); t.Children.Clear(); t.Children.Add(Figure(true, "", "Este teste", "Comparado", "Diferença"));
            Action<string, double, double, string, string, bool> row = delegate(string name, double x, double y, string format, string unit, bool more) { t.Children.Add(Rule()); double d = y > 0 && x >= 0 ? x / y - 1 : 0; t.Children.Add(Figure(false, name, x < 0 ? "–" : Num(x, format) + unit, g == null || y < 0 ? "–" : Num(y, format) + unit, g == null || y <= 0 || x < 0 ? "" : Math.Abs(d) < .01 ? "Igual" : (d > 0 ? "+" : "−") + Num(Math.Abs(d) * 100, "0") + "%" + (d > 0 == more ? ", melhor" : ", pior"))); };
            row("Média de FPS", f.Fps, g == null ? -1 : g.Fps, "0.0", "", true); row("1% mais lentos", f.Low, g == null ? -1 : g.Low, "0.0", " FPS", true); row("0,1% mais lentos", f.Lowest, g == null ? -1 : g.Lowest, "0.0", " FPS", true); row("99% dos quadros em até", f.Most, g == null ? -1 : g.Most, "0.0", " ms", false); row("Variação entre quadros", f.Pace, g == null ? -1 : g.Pace, "0.00", " ms", false); row("Tempo perdido em engasgos", f.Lost * 100, g == null ? -1 : g.Lost * 100, "0.0", "%", false); row("FPS por watt", f.PerWatt, g == null ? -1 : g.PerWatt, "0.00", "", true);
            row("Processador", f.Mean[Test.CpuTemp], g == null ? -1 : g.Mean[Test.CpuTemp], "0", " °C", false); row("Clock do processador", f.Mean[Test.CpuMhz] / 1000, g == null ? -1 : g.Mean[Test.CpuMhz] / 1000, "0.00", " GHz", true); row("Placa de vídeo", f.Mean[Test.GpuTemp], g == null ? -1 : g.Mean[Test.GpuTemp], "0", " °C", false); row("Clock da placa", f.Mean[Test.GpuMhz] / 1000, g == null ? -1 : g.Mean[Test.GpuMhz] / 1000, "0.00", " GHz", true); row("Memória de vídeo, máximo", f.MostVideo, g == null ? -1 : g.MostVideo, "0.0", " GB", false); row("RAM livre, mínimo", f.LeastFree, g == null ? -1 : g.LeastFree, "0.0", " GB", true);
        }
        Grid Figure(bool head, params string[] cells)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, head ? 14 : 10, 0, 10); double[] wide = { 2, 1, 1, 1.2 }; int n = other == null ? 2 : 4; for (int i = 0; i < n; i++) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(wide[i], GridUnitType.Star); g.ColumnDefinitions.Add(c); TextBlock t = new TextBlock(); t.Text = cells[i]; if (i > 0) { t.HorizontalAlignment = HorizontalAlignment.Right; if (!head) t.FontWeight = i == 1 ? FontWeights.SemiBold : FontWeights.Normal; } if (head) { t.FontSize = 13; t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); } Grid.SetColumn(t, i); g.Children.Add(t); } return g;
        }
        /// The recordings it can be compared with: same game first, up to four.
        void ComboLike()
        {
            WrapPanel p = Get<WrapPanel>("VersusList"); p.Children.Clear(); List<Test> l = book.Tests.FindAll(delegate(Test t) { return t != chosen && t.Key == chosen.Key; }); if (l.Count > 4) l.RemoveRange(4, l.Count - 4); Get<StackPanel>("VersusPick").Visibility = If(l.Count > 0); foreach (Test t in l) { Test pick = t; Button b = new Button(); b.Content = Num(t.Sum.Fps, "0") + " FPS, " + TestWhen(t).ToLowerInvariant(); b.FontSize = 13; b.Padding = new Thickness(14, 6, 14, 7); b.Margin = new Thickness(0, 0, 8, 8); if (t == other) b.Style = (Style)Window.Resources["Primary"]; b.Click += delegate { other = other == pick ? null : pick; FillTests(); TestDetail(); }; p.Children.Add(b); }
        }
        void TestState(Stats s)
        {
            Button go = Get<Button>("Record"); bool can = example || Setup.EveryFrame; go.Content = s.Test == 2 ? "Parar" : s.Test == 1 ? "Cancelar" : "Gravar teste"; go.IsEnabled = can && (s.Game != null || s.Test > 0); Get<Border>("TestUnlock").Visibility = If(!can);
            Say("RecordText", s.Test == 1 ? "Volte para o jogo. A gravação começa sozinha em 2 segundos." : s.Test == 2 ? "Gravando, faltam " + s.TestLeft + " segundos. Fique no jogo." : s.Test == 3 ? s.TestText ?? "" : s.Game == null ? "Abra um jogo para gravar." : "Ou use Ctrl + Shift + F10 dentro do jogo.");
        }

        // ---- driver
        DriverNews news; bool asking;
        void DriverText()
        {
            DateTime since; string mine = example ? "621.47" : Changes.Driver(out since); int falls = Failures.Stock(book.Failures, 7, Today); Get<Border>("DriverCard").Visibility = If(mine != null); if (mine == null) return; Say("DriverTitle", "Driver da NVIDIA " + mine); bool newer = news != null && news.Problem == null && DriverNews.Newer(news.Version, mine);
            Say("DriverText", asking ? "Perguntando para a NVIDIA." : news == null ? "Procuro no site da NVIDIA só quando você pede, sem mandar nada seu." : news.Problem != null ? news.Problem : newer ? "Saiu o " + news.Version + (news.Date == null ? "" : ", de " + news.Date) + (news.Size == null ? "" : ", " + news.Size) + ". " + (falls > 0 ? "Vale testar, já que a placa caiu nos últimos dias." : "Se está tudo bem, não precisa ter pressa.") : "É o mais novo para esta placa." + (falls > 0 ? " Mesmo assim a placa caiu nos últimos dias, então a causa pode ser outra." : ""));
            Button b = Get<Button>("DriverGo"); b.IsEnabled = !asking; b.Content = newer && news.Page != null ? "Abrir na NVIDIA" : "Procurar atualização";
        }
        void DriverClick()
        {
            if (news != null && news.Problem == null && news.Page != null && (string)Get<Button>("DriverGo").Content == "Abrir na NVIDIA") { System.Diagnostics.Process.Start(news.Page); return; } asking = true; DriverText(); ThreadPool.QueueUserWorkItem(delegate { DriverNews n = DriverNews.Ask(DriverNews.Chip()); Window.Dispatcher.BeginInvoke(new Action(delegate { asking = false; news = n; DriverText(); })); });
        }

        // ---- the driver's settings for one game
        Dictionary<uint, uint> driver; string driverOf, driverNote;
        void Graphics(GameInfo g, List<Session> of, GameProfile p)
        {
            ShowReport(game, p);
            string exe = g.Path; Get<Border>("DriverBox").Visibility = Get<TextBlock>("DriverHead").Visibility = If(exe != null); if (exe == null) return; if (driverOf != game) { driverOf = game; driver = null; driverNote = null; if (example) driver = new Dictionary<uint, uint>(); else { string key = game; ThreadPool.QueueUserWorkItem(delegate { Dictionary<uint, uint> d = DriverProfile.Read(exe); Window.Dispatcher.BeginInvoke(new Action(delegate { if (driverOf != key) return; driver = d; if (d == null) driverNote = "Não consegui ler os ajustes do driver."; DriverChoices(); })); }); } } DriverChoices();
        }
        void DriverChoices()
        {
            bool was = loading; loading = true; foreach (KeyValuePair<string, uint> x in new Dictionary<string, uint> { { "DrvLimit", DriverProfile.Limit }, { "DrvSync", DriverProfile.Sync }, { "DrvPower", DriverProfile.Power }, { "DrvQueue", DriverProfile.Queue } }) { ListBox b = Get<ListBox>(x.Key); b.IsEnabled = driver != null; uint v; string tag = driver != null && driver.TryGetValue(x.Value, out v) ? v.ToString() : "-"; b.SelectedItem = null; if (driver != null) foreach (ListBoxItem i in b.Items) if ((string)i.Tag == tag) b.SelectedItem = i; } loading = was; Say("DriverNote", driverNote ?? "São os mesmos ajustes do NVIDIA App. Valem na próxima vez que o jogo abrir.");
        }
        void DriverChoice(string list, uint id)
        {
            ListBox b = Get<ListBox>(list); b.SelectionChanged += delegate { ListBoxItem i = b.SelectedItem as ListBoxItem; if (loading || i == null || game == null || driver == null || example) return; string exe = Of(game).Path; if (exe == null) return; uint? v = (string)i.Tag == "-" ? (uint?)null : uint.Parse((string)i.Tag); int r = DriverProfile.Write(exe, id, v, true); if (r == 0) { if (v == null) driver.Remove(id); else driver[id] = v.Value; driverNote = "Guardado no driver. Vale na próxima vez que o jogo abrir."; } else driverNote = r == -137 ? "O Windows não deixou mudar o driver sem permissão de administrador." : "O driver recusou a mudança (código " + r + "). Nada mudou."; DriverChoices(); };
        }

        void WirePages()
        {
            OnList("OverlayLevel", delegate(int v) { config.Overlay = v; }); OnList("Corner", delegate(int v) { config.Corner = v; }); OnList("TestSeconds", delegate(int v) { config.TestSeconds = v; }); Get<Button>("Record").Click += delegate { link.Command = 5; tick = 2; }; Get<Button>("DriverGo").Click += delegate { DriverClick(); }; Get<Button>("TestUnlockGo").Click += delegate { Unlock(); };
            ListBox tests = Get<ListBox>("TestList"); tests.SelectionChanged += delegate { ListBoxItem i = tests.SelectedItem as ListBoxItem; if (loading || i == null) return; chosen = (Test)i.Tag; if (other == chosen || other != null && other.Key != chosen.Key) other = null; FillTests(); TestDetail(); Get<ScrollViewer>("TestScroll").ScrollToTop(); };
            Get<Button>("DropTest").Click += delegate { if (chosen == null || chosen.File == null) return; if (sure != chosen.File) { sure = chosen.File; Get<Button>("DropTest").Content = "Apagar mesmo?"; return; } try { File.Delete(chosen.File); book.Tests.Remove(chosen); } catch (IOException) { } catch (UnauthorizedAccessException) { } chosen = null; shownTests = null; ShowTests(); };
            WirePlan(); DriverChoice("DrvLimit", DriverProfile.Limit); DriverChoice("DrvSync", DriverProfile.Sync); DriverChoice("DrvPower", DriverProfile.Power); DriverChoice("DrvQueue", DriverProfile.Queue);
        }

        /// A recording that never happened, only for the pictures and the tests.
        internal static Test Imagined(string key, string name, string part, string when, double ms, bool cpu, int seed)
        {
            Random r = new Random(seed); Test t = new Test(); t.When = when; t.Key = key; t.Name = name; t.Part = part; t.Driver = "621.47"; t.File = when; List<int> f = new List<int>(); double sum = 0, drift = 0; int second = 0; while (sum < 60000) { drift += (r.NextDouble() - .5) * .35 - drift * .02; double v = ms + drift + 1.6 * Math.Sin(sum / 7000) + (r.NextDouble() - .5) * 1.6; if (r.NextDouble() < .0022) v *= 2.6 + r.NextDouble() * 1.6; f.Add((int)(v * 1000)); sum += v; if (sum / 1000 >= second + 1) { second++; double k = Math.Sin(second / 9.0); t.Each.Add(new double[] { sum / 1000, Math.Round(94 + k + r.NextDouble()), 3100 + 160 * k + r.Next(60), 56 + r.Next(9), 36 + 2 * k, Math.Round((cpu ? 70 : 82) + second / 20.0), (cpu ? 1690 : 1980) + r.Next(40), (cpu ? 84 : 98) + r.Next(2), (cpu ? 36 : 48) + r.NextDouble() * 2, 1.9 - second * .006, 97, 5.1 + second * .008, cpu ? 1 : r.NextDouble() < .8 ? 2 : 0 }); } } t.Frames = f.ToArray(); return t;
        }
    }
}
