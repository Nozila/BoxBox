using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// The time of every single frame, handed from the elevated helper to the ordinary side. Slot 0 counts, the rest is a circle.
    public sealed class FrameRing : IDisposable
    {
        public const string Channel = "BoxBox.Frames"; const int Room = 8192; readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view;
        public FrameRing(string name, bool create) { map = create ? MemoryMappedFile.CreateOrOpen(name, 4 + Room * 4) : MemoryMappedFile.OpenExisting(name); view = map.CreateViewAccessor(0, 4 + Room * 4); }
        public int Count { get { return view.ReadInt32(0); } }
        public void Push(double ms) { int n = Count; view.Write(4 + (n & Room - 1) * 4, (int)(ms * 1000)); System.Threading.Thread.MemoryBarrier(); view.Write(0, n + 1); }
        /// Everything new since the last question, in microseconds.
        public void Take(ref int at, List<int> to) { int n = Count; if (n - at > Room || n < at) at = n - Math.Min(n, Room); for (; at < n; at++) to.Add(view.ReadInt32(4 + (at & Room - 1) * 4)); }
        public void Dispose() { view.Dispose(); map.Dispose(); }
    }

    /// One recording: every frame, plus the sensors once per second.
    public sealed class Test
    {
        public string From { get; set; } /* the program that measured it, null when it was this one */ public string When { get; set; } public string Key { get; set; } public string Name { get; set; } public string Part { get; set; } public string Driver { get; set; } public bool Cut { get; set; } public bool Steady { get; set; } public int Cap { get; set; } public int Offset { get; set; } public Dictionary<string, string> Settings { get; set; } // options of the game, as its own file had them
        public int[] Frames { get; set; }       // microseconds
        public List<double[]> Each { get; set; } // see the constants below
        public const int At = 0, CpuTemp = 1, CpuMhz = 2, CpuUse = 3, CpuWatts = 4, GpuTemp = 5, GpuMhz = 6, GpuUse = 7, GpuWatts = 8, Free = 9, Core = 10, Video = 11, Limit = 12, Columns = 13; // Limit: 0 nobody, 1 processor, 2 graphics chip
        [ScriptIgnore] public string File; Figures figures; [ScriptIgnore] public Figures Sum { get { return figures ?? (figures = new Figures(this)); } }
        public Test() { Frames = new int[0]; Each = new List<double[]>(); }
        public string Title { get { return (Name ?? Lang.T("Jogo")) + (Part == null ? "" : ", " + Part.ToLowerInvariant()); } }
        /// The settings in force, in words.
        public string Setup { get { List<string> l = new List<string>(); if (Steady) l.Add(Lang.T("modo estabilidade")); if (From != null) l.Add(Lang.T("medido pelo ") + From); if (Cap > 0) l.Add(Lang.T("placa até ") + Cap + " MHz"); if (Offset > 0) l.Add("undervolt +" + Offset + " MHz"); if (!string.IsNullOrEmpty(Driver)) l.Add("driver " + Driver); return string.Join(", ", l.ToArray()); } }

        static readonly Dictionary<string, Test> read = new Dictionary<string, Test>();
        static JavaScriptSerializer Json { get { JavaScriptSerializer j = new JavaScriptSerializer(); j.MaxJsonLength = 1 << 26; return j; } }
        public bool Save(string folder) { try { Directory.CreateDirectory(folder); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } File = Path.Combine(folder, (Store.Time(When)).ToString("yyyyMMdd-HHmmss") + "_" + Key + (From == null ? "" : Foreign_ + Library.Slug(From)) + ".json"); return Store.Write(File, Json.Serialize(this)); }
        const string Foreign_ = "_de-"; // files brought from other programs have their own room in the list, because they are often old
        /// Newest first. A file that cannot be understood is skipped and left where it is.
        public static List<Test> Load(string folder)
        {
            List<Test> l = new List<Test>(); if (!Directory.Exists(folder)) return l; string[] all = Directory.GetFiles(folder, "*.json"); Array.Sort(all, StringComparer.OrdinalIgnoreCase); Array.Reverse(all);
            int[] room = { 40, 20 }; foreach (string f in all) { int side = f.IndexOf(Foreign_, StringComparison.Ordinal) >= 0 ? 1 : 0; if (l.FindAll(delegate(Test x) { return x.From == null == (side == 0); }).Count >= room[side]) continue; Test t; lock (read) if (read.TryGetValue(f, out t)) { l.Add(t); continue; } try { t = Json.Deserialize<Test>(System.IO.File.ReadAllText(f)); } catch (ArgumentException) { continue; } catch (InvalidOperationException) { continue; } catch (IOException) { continue; } if (t == null || t.Frames == null || t.Frames.Length < 100 || t.Each == null) continue; t.Each.RemoveAll(delegate(double[] e) { return e == null || e.Length < Columns; }); t.File = f; lock (read) read[f] = t; l.Add(t); }
            return l;
        }
    }

    /// What a recording amounts to. Every number here can be traced back to the frames.
    public sealed class Figures
    {
        public readonly double Seconds, Fps, Low, Lowest = -1, Typical, Most, Pace, Stutters, Lost, Watts = -1, PerWatt = -1, CpuShare, GpuShare, LeastFree = -1, MostVideo = -1; public readonly double[] Mean = new double[Test.Columns]; public readonly double[] Sorted; public readonly List<double> Blocks = new List<double>();
        public Figures(Test t)
        {
            int n = t.Frames.Length; Sorted = new double[n]; if (n == 0) return; double sum = 0, usual = 0, block = 0; int inside = 0; List<double> steps = new List<double>(n);
            for (int i = 0; i < n; i++)
            {
                double ms = t.Frames[i] / 1000.0; Sorted[i] = ms; sum += ms; if (i > 0) steps.Add(Math.Abs(ms - t.Frames[i - 1] / 1000.0)); if (usual > 0 && ms > 25 && ms > 2.5 * usual) { Stutters++; Lost += ms - usual; } else usual = usual == 0 ? ms : usual * .95 + ms * .05;
                block += ms; inside++; if (block >= 5000) { Blocks.Add(inside * 1000 / block); block = 0; inside = 0; }
            }
            Array.Sort(Sorted); steps.Sort(); Seconds = sum / 1000; Fps = n * 1000 / sum; Low = Slowest(.01); if (n >= 2000) Lowest = Slowest(.001); Typical = Sorted[n / 2]; Most = Sorted[(int)((n - 1) * .99)]; Pace = steps.Count == 0 ? 0 : steps[steps.Count / 2]; Lost /= sum;
            for (int c = 1; c < Test.Columns; c++) { double s = 0; int k = 0; foreach (double[] e in t.Each) if (e[c] >= 0) { s += e[c]; k++; } Mean[c] = k == 0 ? -1 : s / k; }
            if (Mean[Test.CpuWatts] > 0 && Mean[Test.GpuWatts] > 0) { Watts = Mean[Test.CpuWatts] + Mean[Test.GpuWatts]; PerWatt = Fps / Watts; } foreach (double[] e in t.Each) { if (e[Test.Limit] == 1) CpuShare += 1.0 / t.Each.Count; if (e[Test.Limit] == 2) GpuShare += 1.0 / t.Each.Count; if (e[Test.Free] >= 0 && (LeastFree < 0 || e[Test.Free] < LeastFree)) LeastFree = e[Test.Free]; MostVideo = Math.Max(MostVideo, e[Test.Video]); }
        }
        double Slowest(double part) { int k = Math.Max(1, (int)(Sorted.Length * part)); double t = 0; for (int i = 0; i < k; i++) t += Sorted[Sorted.Length - 1 - i]; return k * 1000 / t; }
        /// Share of the time spent on frames that took longer than this rate asks.
        public double Under(double fps) { double all = 0, slow = 0, line = 1000 / fps; foreach (double ms in Sorted) { all += ms; if (ms > line * 1.02) slow += ms; } return all <= 0 ? 0 : slow / all; }
        /// Frames per second that the given share of the frames reaches.
        public double Reached(double share) { return Sorted.Length == 0 ? 0 : 1000 / Sorted[(int)Math.Min(Sorted.Length - 1, share * Sorted.Length)]; }

        public string Headline() { double each = Stutters / Math.Max(1, Seconds) * 60; return each < 1 && Low >= Fps * .7 ? Lang.T("Fluido do começo ao fim") : each < 4 && Low >= Fps * .5 ? Lang.T("Fluido na maior parte do tempo") : Lang.T("Com engasgos"); }
        public string Detail()
        {
            string s = Stutters == 0 ? Lang.T("Nenhum engasgo em ") + Seconds.ToString("0") + Lang.T(" segundos.") : Stutters + (Stutters == 1 ? Lang.T(" engasgo em ") : Lang.T(" engasgos em ")) + Seconds.ToString("0") + Lang.T(" segundos.");
            if (CpuShare >= .5) s += Lang.T(" O processador foi o limite em ") + (CpuShare * 100).ToString("0") + Lang.T("% do tempo."); else if (GpuShare >= .5) s += Lang.T(" A placa foi o limite em ") + (GpuShare * 100).ToString("0") + Lang.T("% do tempo."); if (LeastFree >= 0 && LeastFree < Stats.LowMemory) s += Lang.T(" A RAM livre chegou a ") + LeastFree.ToString("0.0", Lang.Culture) + " GB."; return s;
        }
        /// Whether the difference is bigger than how much each recording goes up and down by itself.
        public static string Compare(Test a, Test b, out bool real)
        {
            Figures x = a.Sum, y = b.Sum; double d = x.Fps / y.Fps - 1; real = false; string size = (d >= 0 ? "+" : "−") + Math.Abs(d * 100).ToString(Math.Abs(d) < .01 ? "0.0" : "0", Lang.Culture) + Lang.T("% de FPS"); if (a.Key != b.Key) return size + Lang.T(". São jogos diferentes, então a comparação não diz muito."); if (x.Blocks.Count < 4 || y.Blocks.Count < 4) return size + Lang.T(". Os testes são curtos demais para confiar nisso.");
            double error = Math.Sqrt(Spread(x.Blocks) / x.Blocks.Count + Spread(y.Blocks) / y.Blocks.Count) / y.Fps; real = Math.Abs(d) > 2 * error && Math.Abs(d) > .01; double low = x.Low > 0 && y.Low > 0 ? x.Low / y.Low - 1 : 0; string but = d * low < 0 && Math.Abs(low) >= .05 ? Lang.T(" Já o 1% mais lento ") + (low < 0 ? Lang.T("piorou ") : Lang.T("melhorou ")) + Math.Abs(low * 100).ToString("0") + Lang.T("%, e é ele que você sente como travada.") : ""; return real ? size + Lang.T(", acima do sobe e desce normal de cada teste.") + but + Lang.T(" Repita no mesmo trecho para confirmar.") : size + Lang.T(". Está dentro do sobe e desce normal do jogo, então pode ser só acaso.");
        }
        static double Spread(List<double> l) { double m = 0, s = 0; foreach (double v in l) m += v / l.Count; foreach (double v in l) s += (v - m) * (v - m); return l.Count < 2 ? 0 : s / (l.Count - 1); }
    }

    /// Records while the game is in front. Lives on the monitor's thread; only Toggle comes from outside.
    public sealed class Bench
    {
        readonly FrameRing ring; readonly string folder; readonly List<int> frames = new List<int>(); Test test; double ready, patience, silent, got, shown; int at, state; string text; volatile bool asked; // state: 0 nothing, 1 waiting for the game, 2 recording, 3 telling the result
        public Bench(FrameRing r, string f) { ring = r; folder = f; } public void Toggle() { asked = true; } public int State { get { return state; } }
        public void Tick(Config c, Stats s, bool front, double passed)
        {
            if (asked) { asked = false; if (state == 1) Tell(Lang.T("Teste cancelado.")); else if (state == 2) End(true); else if (s.Game == null) Tell(Lang.T("Abra um jogo antes de gravar.")); else { state = 1; ready = 0; patience = 180; text = null; } }
            if (state == 1) { if (s.Game == null) Tell(Lang.T("O jogo fechou antes do teste.")); else if (front) { ready += passed; if (ready >= 2) Begin(s); } else if ((patience -= passed) <= 0) Tell(Lang.T("Desisti de esperar o jogo voltar.")); }
            else if (state == 2)
            {
                if (s.Game == null || !front) End(true); else
                {
                    int had = frames.Count; ring.Take(ref at, frames); for (int i = had; i < frames.Count; i++) got += frames[i] / 1000000.0; silent = frames.Count > had ? 0 : silent + passed;
                    test.Each.Add(new double[] { Math.Round(got, 2), s.CpuTemp, Math.Round(s.CpuMhz), Math.Round(s.CpuUse), Math.Round(s.CpuWatts, 1), s.GpuTemp, s.GpuMhz, s.GpuUse, Math.Round(s.GpuWatts, 1), Math.Round(s.FreeGb, 2), Math.Round(s.Core), Math.Round(s.VideoUsed, 2), s.Limit() == "cpu" ? 1 : s.Limit() == "gpu" ? 2 : 0 });
                    if (silent > 5) Tell(Lang.T("Não recebi os quadros do jogo. Abra o Box Box e clique em Liberar.")); else if (got >= c.TestSeconds - .01) End(false);
                }
            }
            else if (state == 3 && (shown -= passed) <= 0) { state = 0; text = null; }
            s.Test = state; s.TestLeft = state == 2 ? (int)Math.Ceiling(Math.Max(0, c.TestSeconds - got)) : 0; s.TestText = text;
        }
        void Begin(Stats s) { state = 2; got = silent = 0; frames.Clear(); at = ring.Count; test = new Test(); test.When = Store.Stamp(DateTime.Now); test.Key = s.Key ?? "jogo"; test.Name = s.Name; test.Part = s.Part; test.Steady = s.Steady; test.Cap = s.Cap; test.Offset = s.Offset; GameFile g = GameFile.Read(s.Exe, s.Part); test.Settings = g == null ? null : g.Snapshot(); }
        void End(bool early)
        {
            if (got < 10 || frames.Count < 200) { Tell(Lang.T("O teste durou pouco e não foi salvo.")); return; } test.Cut = early; test.Frames = frames.ToArray(); DateTime d; test.Driver = Changes.Driver(out d); Figures f = test.Sum;
            Tell(test.Save(folder) ? Lang.T("Média ") + f.Fps.ToString("0") + Lang.T(", 1% mais lentos ") + f.Low.ToString("0") + Lang.T(". Salvo no Box Box.") : Lang.T("Não consegui salvar o teste."));
        }
        void Tell(string t) { state = 3; shown = 9; text = t; frames.Clear(); }
    }

    /// The window: the benchmark before the first test. The same table that the comparison fills, with its places still open.
    sealed partial class Ui
    {
        internal static string HowTo_(int key) { return Lang.T("Com o jogo aberto, toque em Gravar teste") + (key == 0 ? "." : Lang.T(" ou aperte ") + Hud.Say(key) + Lang.T(" sem sair dele.")); }
        string shownBlank; internal static string BlankKey_(Config c) { return Hud.Say(c.Hud.KeyTest) + "|" + c.Has("pc"); }
        void TestBlank_()
        {
            StackPanel to = Get<StackPanel>("TestEmptyTiles"); to.Children.Clear(); shownBlank = BlankKey_(config); if (manner_ != "") { BareTests_(to); return; } Grid g = new Grid(); foreach (double w in new double[] { 1.25, 1, 1 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
            Action<FrameworkElement, int, int> put = delegate(FrameworkElement e, int row, int column) { while (g.RowDefinitions.Count <= row) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Grid.SetRow(e, row); Grid.SetColumn(e, column); g.Children.Add(e); };
            string[] when = { Lang.T("Antes"), Lang.T("Depois") }, how = { HowTo_(config.Hud.KeyTest), Lang.T("Mude uma coisa só e grave de novo, no mesmo lugar do jogo.") }; for (int i = 0; i < 2; i++) { StackPanel s = new StackPanel(); s.Margin = new Thickness(0, 0, 24, 18); s.Children.Add(Large_(when[i], 28)); TextBlock t = Small(how[i]); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(t); put(s, 0, i + 1); }
            string[][] rows = { new string[] { Lang.T("Média de FPS"), Lang.T("E os 1% e 0,1% mais lentos.") }, new string[] { Lang.T("Engasgos"), Lang.T("Com o tempo de cada quadro.") }, new string[] { Lang.T("Calor e consumo"), Lang.T("Do processador e da placa, com clock e uso.") } }; for (int r = 0; r < rows.Length; r++)
            {
                Border line = Rule(); Grid.SetColumnSpan(line, 3); put(line, 2 * r + 1, 0); StackPanel s = new StackPanel(); s.Margin = new Thickness(0, 13, 24, 13); s.Children.Add(Label_(rows[r][0], 15)); s.Children.Add(Small(rows[r][1])); put(s, 2 * r + 2, 0); for (int c = 1; c < 3; c++) { TextBlock none = Large_("\u2013", 30); none.VerticalAlignment = VerticalAlignment.Center; none.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); System.Windows.Automation.AutomationProperties.SetName(none, when[c - 1] + ", " + rows[r][0] + ": " + Lang.T("Ainda sem teste")); put(none, 2 * r + 2, c); }
            }
            Border end = Rule(); Grid.SetColumnSpan(end, 3); put(end, 7, 0); TextBlock last = new TextBlock(); last.Text = Tied(Lang.T("Digo se o ganho passa do sobe e desce normal ou se foi acaso.")); last.TextWrapping = TextWrapping.Wrap; last.FontWeight = FontWeights.SemiBold; last.Margin = new Thickness(0, 15, 0, 0); Grid.SetColumnSpan(last, 3); put(last, 8, 0); Border b = Slab_(g); b.Padding = new Thickness(24, 22, 24, 20); to.Children.Add(b);
            Button pc = !config.Has("pc") ? null : Exit_("\uE945", Lang.T("Modo de energia"), Lang.T("Em Desempenho, com as ventoinhas."), delegate { Page("machine"); }), driver = !config.Has("pc") ? null : Exit_("\uE950", Lang.T("Driver de vídeo"), Lang.T("Em Diagnóstico, com a data do seu."), delegate { MemoryPart("pc"); Page("memory"); }); Border ways = Exits_(Lang.T("O que vale mudar entre um e outro"), 3, Exit_("\uE7FC", Lang.T("Gráficos do jogo"), Lang.T("Na Biblioteca, em cada jogo."), delegate { Page("games"); }), pc, driver); if (ways != null) Put_(to, ways);
        }
    }
}
