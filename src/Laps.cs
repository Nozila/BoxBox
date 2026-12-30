using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The same stretch recorded more than once with the same settings. One recording is one draw: the middle of several says what the computer does, and the odd one shows itself.
    sealed class Laps
    {
        public const int Enough = 3; public const double Odd_ = .03; // three is the least that shows which one is out of line; 3% from the middle is the usual line of those who test hardware
        public readonly List<Test> All = new List<Test>(), Odd = new List<Test>(); public double Fps, Low, Spread; // Spread: from the slowest to the fastest that count, as a share of the middle
        public int Good { get { return All.Count - Odd.Count; } } public int Missing { get { return Math.Max(0, Enough - Good); } }

        static bool Same(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            int n = a == null ? 0 : a.Count; if (n != (b == null ? 0 : b.Count)) return false; if (n > 0) foreach (KeyValuePair<string, string> k in a) { string v; if (!b.TryGetValue(k.Key, out v) || v != k.Value) return false; } return true;
        }
        /// Whether two recordings are the same stretch in the same conditions, as far as was written down.
        internal static bool Alike(Test a, Test b) { return a.Key == b.Key && a.Part == b.Part && a.From == b.From && a.Setup == b.Setup && Same(a.Settings, b.Settings); }
        static double Middle(List<double> l) { if (l.Count == 0) return 0; l.Sort(); return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
        static double Middle(List<Test> l, Converter<Test, double> of) { return Middle(l.ConvertAll<double>(of)); }
        public static Laps Of(Test t, List<Test> all)
        {
            Laps r = new Laps(); foreach (Test x in all) if (x == t || !x.Cut && Alike(x, t)) r.All.Add(x); if (r.All.Count == 0) r.All.Add(t); double mid = Middle(r.All, delegate(Test x) { return x.Sum.Fps; }); if (r.All.Count >= Enough) foreach (Test x in r.All) if (mid > 0 && Math.Abs(x.Sum.Fps / mid - 1) > Odd_) r.Odd.Add(x);
            if (r.Odd.Count * 2 >= r.All.Count) r.Odd.Clear(); /* when half of them disagree, nobody is the odd one: the stretch itself changes */ List<Test> l = r.Kept; r.Fps = Middle(l, delegate(Test x) { return x.Sum.Fps; }); r.Low = Middle(l, delegate(Test x) { return x.Sum.Low; }); double least = double.MaxValue, most = 0; foreach (Test x in l) { least = Math.Min(least, x.Sum.Fps); most = Math.Max(most, x.Sum.Fps); } r.Spread = r.Fps > 0 ? (most - least) / r.Fps : 0; return r;
        }
        internal List<Test> Kept { get { return All.FindAll(delegate(Test x) { return !Odd.Contains(x); }); } }
        public bool Loose { get { return Good >= Enough && Spread > 2 * Odd_; } }
        public string Title { get { return All.Count == 1 ? Lang.T("Gravado uma vez só") : Good + Lang.T(" repetições, ") + Fps.ToString("0.0", Lang.Culture) + Lang.T(" FPS no meio"); } }
        public string Text
        {
            get
            {
                if (All.Count == 1) return Lang.T("Grave o mesmo trecho mais 2 vezes sem mudar nada. Com 3 eu digo qual fugiu do normal e quanto o jogo varia sozinho.");
                string s = Lang.T("1% mais lentos em ") + Low.ToString("0.0", Lang.Culture) + Lang.T(" FPS. Do menor ao maior, ") + (Spread * 100).ToString("0.0", Lang.Culture) + "%."; if (Loose) return s + Lang.T(" É muito para o mesmo trecho: o caminho mudou de uma vez para outra, ou o calor. Grave sempre no mesmo lugar, com o jogo já quente.");
                if (Odd.Count > 0) s += Odd.Count == 1 ? Lang.T(" Uma ficou mais de 3% longe das outras e não entra na conta.") : " " + Odd.Count + Lang.T(" ficaram mais de 3% longe das outras e não entram na conta."); return s + (Missing > 0 ? Lang.T(" Falta ") + (Missing == 1 ? Lang.T("1 repetição") : Missing + Lang.T(" repetições")) + Lang.T(" para eu confiar.") : "");
            }
        }
        /// Two groups, with the honesty the number of recordings allows. null while one of the sides has a single one.
        public static string Compare(Laps a, Laps b, out bool real)
        {
            real = false; if (a.All.Count < 2 || b.All.Count < 2 || a.All.Exists(delegate(Test x) { return b.All.Contains(x); })) return null; double d = b.Fps > 0 ? a.Fps / b.Fps - 1 : 0; string size = (d >= 0 ? "+" : "−") + Math.Abs(d * 100).ToString("0.0", Lang.Culture) + Lang.T("% de FPS entre os grupos");
            if (a.Missing > 0 || b.Missing > 0) return size + Lang.T(". Com 3 repetições de cada lado eu digo se é de verdade."); List<double> x_ = a.Kept.ConvertAll<double>(delegate(Test t) { return t.Sum.Fps; }), y_ = b.Kept.ConvertAll<double>(delegate(Test t) { return t.Sum.Fps; }); x_.Sort(); y_.Sort(); bool apart = x_[0] > y_[y_.Count - 1] || y_[0] > x_[x_.Count - 1]; double chance = Gain.Order(x_, y_);
            if (!apart && chance > .05) return size + Lang.T(". Os dois grupos se misturam, então pode ser só acaso."); real = chance <= .05; return size + (real ? Lang.T(". Por acaso isso acontece em menos de 1 vez em 20.") : Lang.T(". Nenhuma repetição de um lado alcançou as do outro. Com 4 de cada lado deixa de ser sorte."));
        }
    }

    /// A recording as a file other programs open, and the files of other programs as recordings. Only facts of the formats: the columns of PresentMon, which OCAT and FrameView also use, and the names CapFrameX gives to its own.
    static class LapFile
    {
        internal const long Most = 60L << 20; static readonly CultureInfo Dot = CultureInfo.InvariantCulture;
        static string Cell(double v, string format) { return v < 0 ? "" : v.ToString(format, Dot); }
        static string Plain(string s) { return Regex.Replace(s ?? "", "[,;\"\\r\\n]+", " ").Trim(); }
        /// One line for each frame. The sensors are read once a second, so each frame carries the reading of its second.
        public static string Csv(Test t)
        {
            StringBuilder s = new StringBuilder("Application,TimeInSeconds,MsBetweenPresents,CpuTempC,CpuMHz,CpuUsePercent,CpuWatts,GpuTempC,GpuMHz,GpuUsePercent,GpuWatts,FreeRamGB,VideoMemoryGB\r\n"); string name = Plain(t.Title); double at = 0; int e = 0;
            foreach (int f in t.Frames)
            {
                at += f / 1000000.0; while (e + 1 < t.Each.Count && t.Each[e][Test.At] < at) e++; double[] r = t.Each.Count == 0 ? null : t.Each[e]; s.Append(name).Append(',').Append(at.ToString("0.000000", Dot)).Append(',').Append((f / 1000.0).ToString("0.000", Dot));
                foreach (int c in new int[] { Test.CpuTemp, Test.CpuMhz, Test.CpuUse, Test.CpuWatts, Test.GpuTemp, Test.GpuMhz, Test.GpuUse, Test.GpuWatts, Test.Free, Test.Video }) s.Append(',').Append(r == null ? "" : Cell(r[c], "0.##")); s.Append("\r\n");
            }
            return s.ToString();
        }
        /// What a file of another program holds. bad says, in words, why nothing came. key finds the game by its name, so that the recording stands beside the ones made here.
        public static List<Test> Read(string path, Converter<string, string> key, out string bad)
        {
            bad = null; string text; DateTime when; try { FileInfo i = new FileInfo(path); if (i.Length > Most) { bad = Lang.T("O arquivo passa de 60 MB. Exporte um trecho menor."); return new List<Test>(); } when = i.LastWriteTime; text = File.ReadAllText(path); } catch (IOException) { bad = Lang.T("Não consegui abrir o arquivo. Ele pode ter mudado de lugar ou estar em uso."); return new List<Test>(); } catch (UnauthorizedAccessException) { bad = Lang.T("O Windows não deixou ler esse arquivo."); return new List<Test>(); }
            List<Test> l = text.TrimStart('\uFEFF', ' ', '\r', '\n', '\t').StartsWith("{", StringComparison.Ordinal) ? Json(text, when) : Lines(text, when); l.RemoveAll(delegate(Test t) { double all = 0; foreach (int f in t.Frames) all += f; return t.Frames.Length < 200 || all < 10e6; }); if (l.Count == 0) { bad = Lang.T("Não achei nesse arquivo pelo menos 10 segundos de quadros. Leio o CSV do PresentMon, do OCAT e do FrameView, e o arquivo do CapFrameX."); return l; }
            foreach (Test t in l) { string k = key == null ? null : key(t.Name); t.Key = k ?? Library.Slug(t.Name); if (string.IsNullOrEmpty(t.Key)) t.Key = "jogo"; } return l;
        }
        static string Named(string s) { s = Plain(s); if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4); return s == "" ? Lang.T("Jogo") : s.Length > 80 ? s.Substring(0, 80) : s; }
        static int[] Micro(IEnumerable<double> ms) { List<int> l = new List<int>(); foreach (double v in ms) if (v > 0 && v < 60000) l.Add((int)Math.Round(v * 1000)); return l.ToArray(); }
        internal static List<Test> Lines(string text, DateTime when)
        {
            Dictionary<string, List<double>> all = new Dictionary<string, List<double>>(); Dictionary<string, string> names = new Dictionary<string, string>(); int time = -1, who = -1, chain = -1; char cut = ',';
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim('\r', '\uFEFF', ' '); if (line == "") continue; if (time < 0)
                {
                    cut = line.IndexOf(';') >= 0 && line.IndexOf(',') < 0 ? ';' : ','; string[] h = line.Split(cut); foreach (string want in new string[] { "MsBetweenPresents", "FrameTime", "MsBetweenAppStart" }) if (time < 0) time = Array.FindIndex(h, delegate(string x) { return string.Equals(x.Trim(' ', '"'), want, StringComparison.OrdinalIgnoreCase); });
                    who = Array.FindIndex(h, delegate(string x) { return string.Equals(x.Trim(' ', '"'), "Application", StringComparison.OrdinalIgnoreCase); }); chain = Array.FindIndex(h, delegate(string x) { return string.Equals(x.Trim(' ', '"'), "SwapChainAddress", StringComparison.OrdinalIgnoreCase); }); continue;
                }
                string[] c = line.Split(cut); double v; if (c.Length <= time || !double.TryParse(cut == ';' ? c[time].Replace(',', '.') : c[time], NumberStyles.Float, Dot, out v)) continue; string n = who >= 0 && who < c.Length ? c[who].Trim(' ', '"') : "", id = n + "\t" + (chain >= 0 && chain < c.Length ? c[chain] : ""); List<double> l; if (!all.TryGetValue(id, out l)) { all[id] = l = new List<double>(); names[id] = n; } l.Add(v);
            }
            string best = null; foreach (string k in all.Keys) if (best == null || all[k].Count > all[best].Count) best = k; List<Test> r = new List<Test>(); if (best == null) return r; /* the file may hold the desktop and other windows too: the game is the one that drew the most */ r.Add(new Test { When = Store.Stamp(when), Name = Named(names[best]), From = "PresentMon", Frames = Micro(all[best]) }); return r;
        }
        static object At(object o, string k) { Dictionary<string, object> d = o as Dictionary<string, object>; object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
        internal static List<Test> Json(string text, DateTime when)
        {
            List<Test> r = new List<Test>(); object o; try { o = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text.TrimStart('\uFEFF')); } catch (ArgumentException) { return r; } catch (InvalidOperationException) { return r; } object info = At(o, "Info"); object[] runs = At(o, "Runs") as object[]; if (runs == null) return r;
            DateTime made; if (DateTime.TryParse(At(info, "CreationDate") as string, Dot, DateTimeStyles.None, out made)) when = made; string name = At(info, "GameName") as string, driver = At(info, "GPUDriverVersion") as string; if (string.IsNullOrEmpty(name)) name = At(info, "ProcessName") as string;
            for (int i = 0; i < runs.Length; i++)
            {
                object[] ms = At(At(runs[i], "CaptureData"), "MsBetweenPresents") as object[]; if (ms == null) continue; List<double> l = new List<double>(); foreach (object m in ms) if (m is int || m is decimal || m is double || m is long) l.Add(Convert.ToDouble(m, Dot)); driver = driver == null ? null : Plain(driver); if (driver != null && driver.Length > 24) driver = driver.Substring(0, 24);
                r.Add(new Test { When = Store.Stamp(when.AddSeconds(i)), Name = Named(name), Driver = driver, From = "CapFrameX", Frames = Micro(l) }); // several runs in one file are several recordings, and Laps puts them together again
            }
            return r;
        }
    }

    /// The window, benchmark: the repetitions, and the way in and out for the files of other programs.
    sealed partial class Ui
    {
        string lapNote; bool lapBusy; Test lapFor;
        void Laps_()
        {
            StackPanel to = Get<StackPanel>("LapBox"); to.Children.Clear(); if (chosen == null) return; if (lapFor != chosen) { lapFor = chosen; lapNote = null; } Laps a = Laps.Of(chosen, book.Tests); StackPanel s = new StackPanel(); DockPanel d = new DockPanel(); TextBlock n = Figure_(a.Fps.ToString("0"), 44); n.MinWidth = 84; n.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(n, a.Title); d.Children.Add(n);
            StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(a.Title, 16); t.TextWrapping = TextWrapping.Wrap; w.Children.Add(t); TextBlock x = Small(a.Text); x.TextWrapping = TextWrapping.Wrap; x.LineHeight = 19; x.Margin = new Thickness(0, 3, 0, 0); w.Children.Add(x); d.Children.Add(w); s.Children.Add(d);
            if (a.All.Count > 1) { s.Children.Add(new Border { Height = 10 }); foreach (Test each in a.All) { Test one = each; bool odd = a.Odd.Contains(one); s.Children.Add(Rule()); DockPanel r = new DockPanel(); r.Margin = new Thickness(0, 9, 0, 9); TextBlock v = new TextBlock(); v.Text = Num(one.Sum.Fps, "0.0") + Lang.T(" FPS, 1% em ") + Num(one.Sum.Low, "0.0"); v.FontWeight = one == chosen ? FontWeights.SemiBold : FontWeights.Normal; v.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(v, Dock.Right); r.Children.Add(v); if (odd) { FrameworkElement g = Tag(Lang.T("Fora da conta")); g.Margin = new Thickness(0, 0, 16, 0); DockPanel.SetDock(g, Dock.Right); r.Children.Add(g); } TextBlock m = Small(TestWhen(one) + (one == chosen ? Lang.T(", este") : "")); m.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(m); s.Children.Add(r); } }
            if (other != null) { bool real; string say = Laps.Compare(a, Laps.Of(other, book.Tests), out real); if (say != null) { s.Children.Add(Rule()); TextBlock c = new TextBlock(); c.Text = Tied(say); c.TextWrapping = TextWrapping.Wrap; c.FontWeight = FontWeights.SemiBold; c.Margin = new Thickness(0, 12, 0, 2); s.Children.Add(c); } }
            TextBlock h = new TextBlock(); h.Text = Lang.T("Repetições"); h.Style = (Style)Window.Resources["Head"]; to.Children.Add(h); Border b = Slab_(s); b.Padding = new Thickness(24, 18, 24, 16); to.Children.Add(b);
            Say("LapNote", lapNote ?? ""); Get<TextBlock>("LapNote").Visibility = If(!string.IsNullOrEmpty(lapNote));
        }
        /// The key of a game that is already known by this name; without one, the file starts a game of its own.
        string LapKey(string name)
        {
            string s = Library.Slug(name); if (string.IsNullOrEmpty(s)) return null; foreach (Test t in book.Tests) if (t.From == null && (t.Key == s || Library.Slug(t.Name ?? "") == s)) return t.Key; foreach (KeyValuePair<string, GameProfile> p in config.Profiles) if (Library.Slug(p.Value.Name ?? "") == s || Library.Slug(Path.GetFileNameWithoutExtension(p.Key)) == s) return p.Key; return null;
        }
        void WireLaps()
        {
            Get<Button>("LapSave").Click += delegate
            {
                if (chosen == null || example) return; Test t = chosen; Microsoft.Win32.SaveFileDialog o = new Microsoft.Win32.SaveFileDialog(); o.Title = Lang.T("Exportar o teste"); o.Filter = Lang.T("Tabela CSV|*.csv"); string name = t.Title; foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, ' '); o.FileName = name + " " + Store.Time(t.When).ToString("yyyy-MM-dd HH-mm") + ".csv"; if (o.ShowDialog(Window) != true) return;
                try { File.WriteAllText(o.FileName, LapFile.Csv(t), new UTF8Encoding(false)); lapNote = Lang.T("Exportado. Vai o tempo de cada quadro e os sensores, sem nada sobre você."); } catch (IOException e) { lapNote = Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { lapNote = Lang.T("O Windows não deixou gravar nessa pasta."); } Laps_();
            };
            Get<Button>("LapOpen").Click += delegate
            {
                if (example || lapBusy) return; Microsoft.Win32.OpenFileDialog o = new Microsoft.Win32.OpenFileDialog(); o.Title = Lang.T("Abrir a medição de outro programa"); o.Filter = Lang.T("Medições|*.csv;*.json"); if (o.ShowDialog(Window) != true) return; string path = o.FileName, folder = Path.Combine(Folder, "testes"); lapBusy = true; LapSay(Lang.T("Lendo o arquivo."));
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { string bad; List<Test> l = LapFile.Read(path, null, out bad); Window.Dispatcher.BeginInvoke(new Action(delegate { lapBusy = false; if (bad != null) { LapSay(bad); return; } int kept = 0; foreach (Test t in l) { t.Key = LapKey(t.Name) ?? t.Key; if (t.Save(folder)) kept++; } if (kept == 0) { LapSay(Lang.T("Não consegui salvar o teste.")); return; } LapSay(Lang.T("Aberto de ") + l[0].From + ": " + l[0].Name + "."); book.Tests = Test.Load(folder); chosen = book.Tests.Find(delegate(Test t) { return t.File == l[0].File; }) ?? chosen; other = null; lapFor = chosen; FillTests(); TestDetail(); })); });
            };
        }
        void LapSay(string text) { Say("LapRead", text); Get<TextBlock>("LapRead").Visibility = If(!string.IsNullOrEmpty(text)); }
    }
}
