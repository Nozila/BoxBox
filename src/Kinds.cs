using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Xml;

namespace BoxBox
{
    /// One core of this processor, with the numbers Windows gives to its threads. Rank: 0 for the smallest kind, more for the faster ones.
    public sealed class Heart
    {
        public int Group, Rank; public List<int> Threads = new List<int>(); static List<Heart> here;
        [DllImport("kernel32")] static extern bool GetLogicalProcessorInformationEx(int kind, IntPtr data, ref uint size);
        /// The cores of this computer, in the order of Windows. Empty when it does not say.
        public static List<Heart> Here { get { return here ?? (here = Ask()); } }
        static List<Heart> Ask()
        {
            uint size = 0; try { GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref size); if (size == 0 || size > 1 << 20) return new List<Heart>(); IntPtr d = Marshal.AllocHGlobal((int)size); try { if (!GetLogicalProcessorInformationEx(0, d, ref size)) return new List<Heart>(); byte[] b = new byte[size]; Marshal.Copy(d, b, 0, b.Length); return Parse(b); } finally { Marshal.FreeHGlobal(d); } } catch (EntryPointNotFoundException) { return new List<Heart>(); }
        }
        /// SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX, one entry for each core: the class of efficiency at 9, the mask of threads at 32 and the group at 40.
        internal static List<Heart> Parse(byte[] b)
        {
            List<Heart> l = new List<Heart>(); for (int at = 0; at + 48 <= b.Length; ) { int size = BitConverter.ToInt32(b, at + 4); if (size < 48 || at + size > b.Length) break; if (BitConverter.ToInt32(b, at) == 0) { Heart c = new Heart { Rank = b[at + 9], Group = BitConverter.ToUInt16(b, at + 40) }; ulong mask = BitConverter.ToUInt64(b, at + 32); for (int i = 0; i < 64; i++) if ((mask >> i & 1) != 0) c.Threads.Add(i); if (c.Threads.Count > 0) l.Add(c); } at += size; }
            l.Sort(delegate(Heart x, Heart y) { return x.Group != y.Group ? x.Group.CompareTo(y.Group) : x.Threads[0].CompareTo(y.Threads[0]); }); return l;
        }
        public static bool Mixed(List<Heart> l) { return l.Exists(delegate(Heart c) { return c.Rank != l[0].Rank; }); }
        /// The highest of the fast ones and of the smallest ones in one reading of the counters, percent of the speed without boost; -1 for a kind that said nothing.
        internal static double[] Peaks(List<Heart> l, IDictionary<string, double> speed)
        {
            double fast = -1, small = -1; int top = 0, low = int.MaxValue; foreach (Heart c in l) { top = Math.Max(top, c.Rank); low = Math.Min(low, c.Rank); } foreach (Heart c in l) foreach (int t in c.Threads) { double v; if (!speed.TryGetValue(c.Group + "," + t, out v)) continue; if (c.Rank == top) fast = Math.Max(fast, v); if (c.Rank == low) small = Math.Max(small, v); } return new double[] { fast, small };
        }
        /// The mean of the fast cores, one thread of each. -1 when none of them answered.
        internal static double Fast(List<Heart> l, IDictionary<string, double> speed) { double sum = 0; int n = 0, top = 0; foreach (Heart c in l) top = Math.Max(top, c.Rank); foreach (Heart c in l) { double v; if (c.Rank == top && speed.TryGetValue(c.Group + "," + c.Threads[0], out v) && v > 0) { sum += v; n++; } } return n == 0 ? -1 : sum / n; }
    }

    /// How far the small cores of this very processor go when the fast ones are at their top. Holding the fast ones at a clock without holding the small ones in the same
    /// proportion would only move the heat; holding them more than that would weaken the processor. So nothing is assumed: Windows is asked, it is measured here, and of the two answers the one that holds less is used.
    public sealed class Ratio
    {
        public sealed class State { public string Chip { get; set; } public double Fast { get; set; } public double Fast2 { get; set; } public double Small { get; set; } public double Small2 { get; set; } public double Seconds { get; set; } public double Calm { get; set; } public string When { get; set; } } // the two highest of each kind, percent; seconds seen, and since the second one last grew
        public const double Need = 600, Rest = 300; readonly string file; readonly bool mixed; State s; double told, kept;
        public Ratio(string path, string chip, bool mixed) { file = path; this.mixed = mixed; s = Load(path); if (s.Chip != chip) { s = new State(); s.Chip = chip; } }
        static State Load(string path) { try { if (path != null && File.Exists(path)) return Store.Js().Deserialize<State>(Store.Text(path)) ?? new State(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new State(); }
        /// True when what had been measured before came back.
        internal bool Late() { if (file == null || !Store.Shut(file)) return false; State had = Load(file); if (Store.Shut(file) || had.Chip != s.Chip || had.Seconds < s.Seconds) return false; s = had; return true; }
        /// What the firmware told Windows, from 0 to 1; 0 when it said nothing.
        public void Told(double share) { told = share > .2 && share <= 1 ? share : 0; }
        bool Sure { get { return s.Fast2 > 0 && s.Small2 > 0 && s.Seconds >= Need && s.Calm >= Rest; } } double Seen { get { return Sure ? Math.Min(1, s.Small2 / s.Fast2) : 0; } }
        /// 1 while nothing is known: then the small ones are free up to the same number.
        public double Share { get { double v = mixed ? Math.Max(told, Seen) : 1; return v <= .2 ? 1 : v; } }
        /// "same": all cores alike; "seen": measured here; "told": said by the firmware; "" for not known yet.
        public string By { get { return !mixed ? "same" : Seen > 0 && Seen >= told ? "seen" : told > 0 ? "told" : ""; } }
        /// One reading with nothing holding the processor. The second highest is the one that counts: a single strange number changes nothing. true when the answer changed.
        public bool Add(double fast, double small, double seconds)
        {
            if (!mixed || fast < 5 || small < 5 || fast > 500 || small > 500 || seconds <= 0 || seconds > 10) return false; double was = Share, a = s.Fast2, b = s.Small2; if (fast > s.Fast) { s.Fast2 = s.Fast; s.Fast = fast; } else if (fast > s.Fast2) s.Fast2 = fast; if (small > s.Small) { s.Small2 = s.Small; s.Small = small; } else if (small > s.Small2) s.Small2 = small;
            s.Seconds += seconds; s.Calm = s.Fast2 > a * 1.01 || s.Small2 > b * 1.01 ? 0 : s.Calm + seconds; kept += seconds; bool turned = Math.Abs(Share - was) > .002; if (turned || kept >= 120) { kept = 0; s.When = Store.Stamp(DateTime.Now); if (file != null) Store.Write(file, Store.Js().Serialize(s)); } return turned;
        }

        /// Each start, Windows writes down what the firmware said of each thread: event 55 of Kernel-Processor-Power, with the speed without boost and the most it reaches, in percent of it. Slow to read, so never on the thread that watches the heat.
        internal static double Ask(List<Heart> cores, int top) { return From(cores, Log(cores), top); }
        static Dictionary<string, double> Log(List<Heart> cores)
        {
            Dictionary<string, double> l = new Dictionary<string, double>(); int all = 0; foreach (Heart c in cores) all += c.Threads.Count; try
            {
                EventLogQuery q = new EventLogQuery("System", PathType.LogName, "*[System[Provider[@Name='Microsoft-Windows-Kernel-Processor-Power'] and (EventID=55)]]"); q.ReverseDirection = true; using (EventLogReader r = new EventLogReader(q)) for (int i = 0; i < all * 2 && l.Count < all; i++) using (EventRecord e = r.ReadEvent()) { if (e == null) break; string name; double mhz = Read(e.ToXml(), out name); if (mhz > 0 && !l.ContainsKey(name)) l[name] = mhz; } // the newest start comes first
            }
            catch (EventLogException) { } catch (UnauthorizedAccessException) { } catch (XmlException) { } return l;
        }
        /// The most this thread reaches, in MHz, and its name as in the counters.
        internal static double Read(string xml, out string name)
        {
            name = null; XmlDocument d = new XmlDocument(); d.XmlResolver = null; d.LoadXml(xml); Dictionary<string, double> v = new Dictionary<string, double>(); foreach (XmlNode n in d.GetElementsByTagName("Data")) { XmlAttribute a = n.Attributes == null ? null : n.Attributes["Name"]; double x; if (a != null && double.TryParse(n.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out x)) v[a.Value] = x; }
            double group, number, mhz, most; if (!v.TryGetValue("Group", out group) || !v.TryGetValue("Number", out number) || !v.TryGetValue("NominalFrequency", out mhz) || !v.TryGetValue("MaximumPerformancePercent", out most)) return 0; name = (int)group + "," + (int)number; return mhz * most / 100;
        }
        /// top: the maximum in the board's own table, 0 when it does not say. Some firmwares round the fast cores up, so the table is preferred when both agree within a tenth.
        internal static double From(List<Heart> cores, IDictionary<string, double> mhz, int top) { if (cores.Count == 0 || !Heart.Mixed(cores)) return 0; double[] p = Heart.Peaks(cores, mhz); if (p[0] <= 0 || p[1] <= 0) return 0; double fast = top > 0 && Math.Abs(top / p[0] - 1) <= .1 ? top : p[0], share = p[1] / fast; return share > .2 && share <= 1 ? share : 0; }
    }

    /// The window: each core by itself, on the page of performance.
    sealed partial class Ui
    {
        sealed class CoreRow { public Heart Core; public Meter Bar; public TextBlock Use, Clock; } Tucked coreTuck; StackPanel coreBody; TextBlock coreSay; List<CoreRow> coreRows; string coreState; DateTime coreSince; static List<Heart> sampleCores;
        List<Heart> CoresHere { get { if (!example) return Heart.Here; if (sampleCores == null) { sampleCores = new List<Heart>(); for (int i = 0; i < 12; i++) { Heart c = new Heart { Rank = i < 4 ? 1 : 0 }; if (i < 4) { c.Threads.Add(2 * i); c.Threads.Add(2 * i + 1); } else c.Threads.Add(i + 4); sampleCores.Add(c); } } return sampleCores; } }
        internal static string CoresNow(List<Heart> l) { if (l.Count == 0) return Lang.T("Sem leitura"); int top = 0, fast = 0; foreach (Heart c in l) top = Math.Max(top, c.Rank); foreach (Heart c in l) if (c.Rank == top) fast++; return fast == l.Count ? l.Count + Lang.T(" núcleos iguais") : fast + (fast == 1 ? Lang.T(" rápido e ") : Lang.T(" rápidos e ")) + (l.Count - fast) + (l.Count - fast == 1 ? Lang.T(" pequeno") : Lang.T(" pequenos")); }
        internal static string BlendSays(string by, double share)
        {
            string p = (share * 100).ToString("0", Lang.Culture) + "%"; return by == "same" ? Lang.T("Os núcleos são todos iguais, então um limite de clock vale igual para todos.") : by == "seen" ? Lang.T("Medido neste computador: os núcleos pequenos chegam a ") + p + Lang.T(" do clock dos rápidos. Quando o termostato segura os rápidos, os pequenos baixam na mesma proporção, e nunca mais que isso.") : by == "told" ? Lang.T("O fabricante informou ao Windows que os núcleos pequenos chegam a ") + p + Lang.T(" do clock dos rápidos. Uso isso até terminar de medir aqui.") : Lang.T("Ainda não sei quanto os núcleos pequenos rendem perto dos rápidos. Até medir, não limito os pequenos além do teto dos rápidos.");
        }
        void Cores_(Stats s)
        {
            if (coreTuck == null) { coreBody = new StackPanel(); coreTuck = Tuck_(FineRack, "cores", "\uE950", Lang.T("Clock e uso de cada um, ao vivo, e quem são os rápidos e os pequenos."), delegate { return CoresNow(CoresHere); }, coreBody); coreSince = DateTime.Now; } if (!coreTuck.Open) { coreSince = DateTime.Now; return; }
            if (example && !Fails_ && !Waits_ && s.Cores != null && s.Clocks == null) { s.Clocks = new int[16]; for (int i = 0; i < 16; i++) s.Clocks[i] = i < 8 ? 3900 + i / 2 * 110 : 2700 + i * 25; s.Away = new int[16]; s.Away[15] = 1; s.Share = .73; s.ShareBy = "seen"; }
            List<Heart> l = CoresHere; bool none = l.Count == 0 || s.Clocks == null || s.Clocks.Length == 0; if (!none) coreSince = DateTime.Now; string state = Fails_ || none && !Waits_ && (l.Count == 0 || (DateTime.Now - coreSince).TotalSeconds > 12) ? "bad" : none ? "read" : "on"; if (state != coreState) { coreState = state; coreRows = null; Glide.Clear(coreBody); if (state == "bad") coreBody.Children.Add(Failed_(Lang.T("Não consegui ler os núcleos"), Lang.T("O Windows não informou os contadores do processador. O resto da página continua valendo."), Retry_(delegate { coreSince = DateTime.Now; coreState = null; Cores_(last); }))); else if (state == "read") coreBody.Children.Add(Reading_(Lang.T("Lendo os núcleos"), Lang.T("Leva alguns segundos."))); }
            if (state != "on") return; if (coreRows == null) CoreTable_(l); string say = Tied(BlendSays(s.ShareBy, s.Share)); if (coreSay.Text != say) coreSay.Text = say;
            foreach (CoreRow r in coreRows) { int use = -1, mhz = 0; bool away = true; foreach (int t in r.Core.Threads) { if (r.Core.Group != 0) continue; if (s.Cores != null && t < s.Cores.Length) use = Math.Max(use, s.Cores[t]); if (t < s.Clocks.Length) mhz = Math.Max(mhz, s.Clocks[t]); away &= s.Away != null && t < s.Away.Length && s.Away[t] > 0; } r.Bar.Set(Math.Max(0, use) / 100.0, "Cpu"); r.Use.Text = use < 0 ? "–" : use + "%"; r.Clock.Text = away && use <= 0 ? Lang.T("Guardado") : mhz <= 0 ? "–" : Num(mhz / 1000.0, "0.00") + " GHz"; }
        }
        void CoreTable_(List<Heart> l)
        {
            coreRows = new List<CoreRow>(); coreSay = Small(""); coreSay.LineHeight = 19; coreSay.Margin = new Thickness(0, 4, 0, 10); coreBody.Children.Add(coreSay); Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); g.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel[] side = { new StackPanel(), new StackPanel() }; Grid.SetColumn(side[1], 2); g.Children.Add(side[0]); g.Children.Add(side[1]); coreBody.Children.Add(g);
            int top = 0, half = (l.Count + 1) / 2; bool mixed = Heart.Mixed(l); foreach (Heart c in l) top = Math.Max(top, c.Rank); Dictionary<int, int> count = new Dictionary<int, int>(); List<Heart> order = new List<Heart>(l); order.Sort(delegate(Heart a, Heart b) { return a.Rank != b.Rank ? b.Rank.CompareTo(a.Rank) : a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.Threads[0].CompareTo(b.Threads[0]); });
            for (int i = 0; i < order.Count; i++)
            {
                Heart c = order[i]; int kind = mixed && c.Rank == top ? 1 : 0, n; count.TryGetValue(kind, out n); count[kind] = ++n; Grid r = new Grid(); r.Margin = new Thickness(0, 4, 0, 4); foreach (GridLength w in new GridLength[] { new GridLength(92), new GridLength(1, GridUnitType.Star), new GridLength(48), new GridLength(78) }) r.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); string name = (!mixed ? Lang.T("Núcleo ") : kind == 1 ? Lang.T("Rápido ") : Lang.T("Pequeno ")) + n; TextBlock t = Small(name); t.TextWrapping = TextWrapping.NoWrap; r.Children.Add(t);
                CoreRow x = new CoreRow { Core = c, Bar = new Meter(), Use = new TextBlock(), Clock = new TextBlock() }; x.Bar.Height = 6; x.Bar.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(x.Bar, 1); r.Children.Add(x.Bar); foreach (TextBlock v in new TextBlock[] { x.Use, x.Clock }) { v.FontSize = 13; v.TextAlignment = TextAlignment.Right; v.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(v); } x.Clock.FontWeight = FontWeights.SemiBold; Grid.SetColumn(x.Use, 2); Grid.SetColumn(x.Clock, 3); coreRows.Add(x); side[i < half ? 0 : 1].Children.Add(r);
            }
        }
    }
}
