using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace BoxBox
{
    /// What the stores are bringing to this computer, as they write it on the disk themselves: how much came, how much is missing, what stopped and what is out of date.
    public static class Loads
    {
        /// State: "down" coming now, "close" on the disk but Steam has to be closed to see it, "build" being put in place, "check" being checked, "pause" stopped by somebody, "wait" in line, "old" out of date, "broken" with files missing, "leave" being removed, "" ready.
        public sealed class Load { public string Name, Source, App, State = "", Disk, Folder, Version, Remove; /* Remove: the line Windows keeps to uninstall it */ internal Load Twin() { return (Load)MemberwiseClone(); } public long Got, Total, Size, Build; public string Branch; public bool Direct; /* brought by SteamCMD, and not by the store */ public DateTime When; public double Part { get { return Total <= 0 ? 0 : Math.Max(0, Math.Min(1, Got / (double)Total)); } } public long Left { get { return Math.Max(0, Total - Got); } } public bool Ready { get { return State == ""; } } }
        public sealed class Room { public string Disk; public long Free, All, Games; public int Count; }
        const int Old = 2, Whole = 4, Missing = 32, Corrupt = 128, Running = 256, Paused = 512, Started = 1024, Leaving = 2048, Checking = 131072, Down = 1048576, Staging = 2097152, Committing = 4194304;
        static readonly HashSet<string> Tools = new HashSet<string> { "228980", "250820", "1070560", "1391110", "1628350" }; // what games share, and the runtimes of Linux: nobody plays them
        static long Number(string s) { long v; return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v > 0 ? v : 0; }
        internal static string StateOf(long flags, long got, long total)
        {
            if ((flags & Leaving) != 0) return "leave"; if ((flags & Checking) != 0) return "check"; if ((flags & Committing) != 0) return "build"; if ((flags & Down) != 0) return "down"; if ((flags & Staging) != 0) return "build"; if ((flags & Paused) != 0) return "pause"; if ((flags & (Missing | Corrupt)) != 0) return "broken"; if ((flags & Running) != 0) return total > got ? "down" : "build"; if ((flags & Started) != 0) return "wait"; if ((flags & Old) != 0) return (flags & Whole) != 0 || got == 0 ? "old" : "wait"; return "";
        }
        /// One file that Steam keeps for each game. null when it is not about a game.
        internal static Load Card(string text)
        {
            string id = Library.Field(text, "appid"); if (id == null || Tools.Contains(id) || !Regex.IsMatch(id, @"^\d{1,10}$")) return null; Load l = new Load { App = id, Source = "Steam", Name = Library.Clean(Library.Field(text, "name") ?? id), Got = Number(Library.Field(text, "BytesDownloaded")), Total = Number(Library.Field(text, "BytesToDownload")), Size = Number(Library.Field(text, "SizeOnDisk")), Build = Number(Library.Field(text, "buildid")), Branch = Library.Field(text, "BetaKey") };
            l.State = StateOf(Number(Library.Field(text, "StateFlags")), l.Got, l.Total); if (l.State == "build") { long a = Number(Library.Field(text, "BytesStaged")), b = Number(Library.Field(text, "BytesToStage")); if (b > 0) { l.Got = a; l.Total = b; } } long t = Number(Library.Field(text, "LastUpdated")); if (t > 0) l.When = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t).ToLocalTime(); return l;
        }
        internal static Load EpicCard(string json)
        {
            Dictionary<string, object> j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); Func<string, string> of = delegate(string k) { object v; return j != null && j.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null; }; string name = of("DisplayName"), where = of("InstallLocation"), app = of("AppName"), main = of("MainGameAppName"); if (name == null || where == null || !string.IsNullOrEmpty(main) && main != app) return null; // an extra of a game is not a game
            return new Load { Name = Library.Clean(name), Source = "Epic", App = app != null && Regex.IsMatch(app, @"^[\w\-]+$") ? app : null, Folder = where.Replace('/', '\\'), Size = Number(of("InstallSize")), State = of("bIsIncompleteInstall") == "True" ? "wait" : of("bNeedsValidation") == "True" ? "broken" : "" };
        }
        /// The diary of Steam says what it is doing at this second. The file of the game only changes from time to time.
        internal static double Rate(string log, DateTime now) { MatchCollection l = Regex.Matches(log ?? "", @"^\[(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\] Current download rate: ([\d.]+) Mbps", RegexOptions.Multiline); if (l.Count == 0) return -1; Match m = l[l.Count - 1]; DateTime t; double v; if (!DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) || Math.Abs((now - t).TotalSeconds) > 90 || !double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return -1; return v * 1000000 / 8; }
        /// The last thing said about each game: "Running Update,Downloading,Staging,".
        internal static Dictionary<string, string> Said(string log) { Dictionary<string, string> d = new Dictionary<string, string>(); foreach (Match m in Regex.Matches(log ?? "", @"AppID (\d+) App update changed : ([^\r\n]*)")) { string s = m.Groups[2].Value; d[m.Groups[1].Value] = s.Contains("Validating") || s.Contains("Verifying") ? "check" : s.Contains("Committing") ? "build" : s.Contains("Downloading") ? "down" : s.Contains("Staging") ? "build" : s.StartsWith("None") ? "none" : ""; } return d; }
        internal static void Merge(List<Load> l, string log, bool open)
        {
            Dictionary<string, string> said = Said(log); foreach (Load x in l) { if (x.Source != "Steam") continue; string s; if (!open) { if (x.State == "down" || x.State == "build" || x.State == "check") x.State = "pause"; continue; } /* with the store closed nothing is coming */ if (!said.TryGetValue(x.App, out s) || s == "") continue; if (s == "none") { if (x.State == "down" || x.State == "build" || x.State == "check") x.State = x.Left > 0 ? "pause" : ""; } else x.State = s; }
        }
        internal static string Tail(string file, int most) { try { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { long from = Math.Max(0, f.Length - most); f.Seek(from, SeekOrigin.Begin); byte[] b = new byte[(int)(f.Length - from)]; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; return Encoding.UTF8.GetString(b, 0, n); } } catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; } }
        internal static bool Open { get { System.Diagnostics.Process[] l = System.Diagnostics.Process.GetProcessesByName("steam"); foreach (System.Diagnostics.Process p in l) p.Dispose(); return l.Length > 0; } }
        /// Everything installed or arriving, and how fast it comes, in bytes a second. -1: nobody said.
        public static List<Load> All(out double rate) { return All(out rate, true); }
        /// weigh: count the files of the games whose store does not say the size, which takes a while the first time.
        public static List<Load> All(out double rate, bool weigh)
        {
            List<Load> l = new List<Load>(); rate = -1; string steam = Library.SteamFolder(); if (steam != null)
            {
                List<string> places; try { places = Installed.Libraries(steam); } catch (IOException) { places = new List<string>(); } catch (UnauthorizedAccessException) { places = new List<string>(); }
                foreach (string lib in places) { string apps = Path.Combine(lib, "steamapps"); string[] files; try { if (!Directory.Exists(apps)) continue; files = Directory.GetFiles(apps, "appmanifest_*.acf"); } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; } foreach (string f in files) { string t = Tail(f, 1 << 20); Load x = t == "" ? null : Card(t); if (x == null || l.Exists(delegate(Load y) { return y.App == x.App; })) continue; x.Folder = Path.Combine(apps, "common", Library.Field(t, "installdir") ?? ""); l.Add(x); } }
                string log = Tail(Path.Combine(steam, @"logs\content_log.txt"), 1 << 18); bool open = Open; Merge(l, log, open); if (open) rate = Rate(log, DateTime.Now); Depot.Work w = Depot.Settle(); Loads.Load d = Depot.Look(w); if (d != null) { Loads.Load had = l.Find(delegate(Load y) { return y.Source == "Steam" && y.App == d.App; }); if (had == null) l.Add(d); else { had.State = d.State; had.Direct = true; had.Got = d.Got; had.Total = d.Total; } if (Depot.Busy) rate = Depot.Rate(); } Depot.Mark(l, w);
            }
            try { string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (Directory.Exists(dir)) foreach (string f in Directory.GetFiles(dir, "*.item")) try { Load x = EpicCard(File.ReadAllText(f)); if (x != null) l.Add(x); } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (Load x in Rivals.All(weigh)) if (!l.Exists(delegate(Load y) { return string.Equals(y.Folder, x.Folder, StringComparison.OrdinalIgnoreCase); })) l.Add(x);
            foreach (Load x in l) { string at = x.Source == "Steam" ? x.Folder : Haul.Where(x.Folder); x.Disk = at != null && at.Length > 2 && at[1] == ':' ? at.Substring(0, 2).ToUpperInvariant() : null; } return l;
        }
        internal static List<Room> Rooms(List<Load> l, Func<string, long[]> disk)
        {
            List<Room> r = new List<Room>(); foreach (Load x in l) { if (x.Disk == null) continue; Room a = r.Find(delegate(Room y) { return y.Disk == x.Disk; }); if (a == null) { long[] v = disk(x.Disk); if (v == null) continue; r.Add(a = new Room { Disk = x.Disk, Free = v[0], All = v[1] }); } a.Games += x.Size; a.Count++; } r.Sort(delegate(Room a, Room b) { return b.Games.CompareTo(a.Games); }); return r;
        }
        internal static long[] Disk(string d) { try { DriveInfo i = new DriveInfo(d); return i.IsReady ? new long[] { i.AvailableFreeSpace, i.TotalSize } : null; } catch (IOException) { return null; } catch (ArgumentException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        /// The door of the store for one thing about one game. null when that store has none: then only its own window does it.
        internal static string Door(Load l, string what)
        {
            if (l.App == null) return null; if (l.Source == "Steam") return !Regex.IsMatch(l.App, @"^\d{1,10}$") ? null : what == "go" ? "steam://install/" + l.App : what == "check" ? "steam://validate/" + l.App : what == "leave" ? "steam://uninstall/" + l.App : what == "all" ? "steam://open/downloads" : null;
            return l.Source == "Epic" && Regex.IsMatch(l.App, @"^[\w\-]+$") ? what == "go" ? "com.epicgames.launcher://apps/" + l.App + "?action=install" : what == "check" || what == "leave" ? "com.epicgames.launcher://store/library" : null : null; // Epic only says how to open and install one game from outside; the rest is done in its library
        }
        /// "12 min", "2 h 05".
        internal static string Eta(long left, double rate) { if (rate < 20000 || left <= 0) return null; double m = left / rate / 60; return m < 1 ? Lang.T("menos de 1 min") : m < 90 ? Math.Round(m).ToString("0") + " min" : m > 6000 ? null : (int)(m / 60) + " h " + ((int)m % 60).ToString("00"); }
    }

    /// Downloads: what is coming, what is out of date and how much room each game takes.
    sealed partial class Ui
    {
        List<Loads.Load> loads; double loadRate = -1; bool readingLoads, everyLoad; string shownLoads, loadNote; DispatcherTimer loadTimer;
        void ReadLoads()
        {
            if (example || readingLoads) return; readingLoads = true; ThreadPool.QueueUserWorkItem(delegate { List<Loads.Load> l = null; double r = -1; try { l = Loads.All(out r); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { readingLoads = false; if (l != null) { loads = l; loadRate = r; } else if (loads == null) loads = new List<Loads.Load>(); if (page == "loads") Loads_(); else if (page == "games" && l != null && aboutOf == game && Get<StackPanel>("GameAbout").Visibility == Visibility.Visible) About_(); })); });
        }
        void Loads_()
        {
            bool opened = loadTimer == null || !loadTimer.IsEnabled;
            if (loads == null && example) { loads = SampleLoads(); loadRate = 11800000; } if (opened && !example) { ReadLoads(); if (loadTimer == null) { loadTimer = new DispatcherTimer(); loadTimer.Interval = TimeSpan.FromSeconds(2); loadTimer.Tick += delegate { if (page != "loads") { loadTimer.Stop(); return; } if (Window.IsVisible && Window.WindowState != WindowState.Minimized) ReadLoads(); }; } loadTimer.Start(); }
            StackPanel to = Get<StackPanel>("LoadsPart"); if (loads == null) { Say("LoadsText", Lang.T("Lendo as lojas deste computador.")); return; }
            StringBuilder key = new StringBuilder(everyLoad + "|" + loadNote + "|" + depotAt + depotNote + (depotOf == null ? "" : depotOf.Proven + depotOf.Seen + depotOf.Why) + picking + "|" + (leaving == null ? "" : leaving.Name) + moveNote + (moving == null ? "" : moving.Name + (example ? false : moving.Source == "Steam" ? Loads.Open : Haul.Working(moving.Source))) + Haul.Phase + (Haul.Busy ? (Haul.Done >> 26).ToString() : "") + "|" + (long)(loadRate / 100000)); foreach (Loads.Load x in loads) key.Append('|').Append(x.App).Append(x.State).Append(x.Got >> 20).Append('/').Append(x.Total >> 20).Append('/').Append(x.Size >> 20); if (key.ToString() == shownLoads) return; shownLoads = key.ToString();
            List<Loads.Load> now = loads.FindAll(delegate(Loads.Load x) { return x.State == "down" || x.State == "build" || x.State == "check" || x.State == "leave"; }), held = loads.FindAll(delegate(Loads.Load x) { return x.State == "pause" || x.State == "wait" || x.State == "close"; }), old = loads.FindAll(delegate(Loads.Load x) { return x.State == "old" || x.State == "broken"; });
            Say("LoadsText", loads.Count == 0 ? Lang.T("Nenhum jogo instalado neste computador.") : now.Count + held.Count + old.Count == 0 ? Lang.T("Tudo em dia. A loja só sabe de uma atualização nova quando está aberta.") : string.Join(", ", Told(now.Count, held.Count, old.Count)) + "."); to.Children.Clear();
            if (loadNote != null) { TextBlock t = Small(loadNote); t.Margin = new Thickness(4, 0, 0, 14); to.Children.Add(t); }
            Leaving_(to); Move_(to); Direct_(to); if (now.Count > 0) Part_(to, Lang.T("Agora"), loadRate > 20000 ? Drawer.Size((long)loadRate) + "/s" : null, delegate(StackPanel s) { foreach (Loads.Load x in now) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Coming(x)); } });
            if (held.Count > 0) Part_(to, Lang.T("Na espera"), null, delegate(StackPanel s) { foreach (Loads.Load x in held) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Coming(x)); } });
            if (old.Count > 0) Part_(to, Lang.T("Para atualizar"), null, delegate(StackPanel s) { foreach (Loads.Load x in old) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Coming(x)); } });
            if (loads.Count == 0) { Part_(to, Lang.T("Jogos"), null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE896", Lang.T("Nada instalado ainda"), Lang.T("Em Biblioteca, escolha Todos, toque em um jogo das suas contas e depois em Instalar. O andamento aparece aqui."))); }); return; }
            List<Loads.Room> rooms = Loads.Rooms(loads, example ? new Func<string, long[]>(delegate(string d) { return d == "C:" ? new long[] { 96L << 30, 476L << 30 } : new long[] { 412L << 30, 931L << 30 }; }) : Loads.Disk); if (rooms.Count > 0) Part_(to, Lang.T("Espaço nos discos"), null, delegate(StackPanel s) { foreach (Loads.Room r in rooms) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Room_(r)); } });
            List<Loads.Load> big = new List<Loads.Load>(loads); big.Sort(delegate(Loads.Load a, Loads.Load b) { return b.Size.CompareTo(a.Size); }); long most = Math.Max(1, big[0].Size); int show = everyLoad ? big.Count : Math.Min(8, big.Count); Part_(to, Lang.T("Quem ocupa mais"), Count(big.Count, Lang.T("jogo"), Lang.T("jogos")), delegate(StackPanel s) { Grid.SetIsSharedSizeScope(s, true); for (int i = 0; i < show; i++) { if (i > 0) s.Children.Add(Rule()); s.Children.Add(Weight_(big[i], most)); } if (big.Count > 8) { Button more = Chip(everyLoad ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + big.Count, delegate { everyLoad = !everyLoad; Loads_(); }); more.Margin = new Thickness(0, 10, 0, 4); more.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(more); } }); Limits_(to);
        }
        static string[] Told(int now, int held, int old) { List<string> l = new List<string>(); if (now > 0) l.Add(now + Lang.T(" em andamento")); if (held > 0) l.Add(held + Lang.T(" na espera")); if (old > 0) l.Add(old + Lang.T(" para atualizar")); return l.ToArray(); }
        Button Do_(Loads.Load x, string text, Action go) { Button b = Act(text, delegate { if (!example) go(); }); b.Margin = new Thickness(8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, text + " " + x.Name); return b; }
        Button Do_(Loads.Load x, string what, string text) { string door = Loads.Door(x, what); if (door == null) return null; Button b = Act(text, delegate { if (example) return; try { System.Diagnostics.Process.Start(door); loadNote = null; } catch (System.ComponentModel.Win32Exception) { loadNote = Lang.T("O Windows não conseguiu abrir a loja: ") + x.Source + "."; Loads_(); } }); b.Margin = new Thickness(8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, text + " " + x.Name); return b; }
        FrameworkElement Coming(Loads.Load x)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 12); StackPanel side = new StackPanel(); side.Orientation = Orientation.Horizontal; DockPanel.SetDock(side, Dock.Right); Action<string, string> put = delegate(string what, string text) { Button b = Do_(x, what, text); if (b != null) side.Children.Add(b); };
            if (x.Direct && x.State != "check") { Button own = x.State == "close" ? Do_(x, Lang.T("Terminar"), delegate { Work_(delegate { return Depot.Finish(); }); }) : x.State == "pause" || x.State == "broken" ? Do_(x, Lang.T("Continuar"), delegate { Bring_(x, false); }) : Do_(x, Lang.T("Pausar"), delegate { ThreadPool.QueueUserWorkItem(delegate { Depot.Pause(); }); }); side.Children.Add(own); if (x.State == "pause" || x.State == "broken") side.Children.Add(Do_(x, Lang.T("Cancelar"), delegate { Work_(Depot.Drop); })); } else if ((x.State == "old" || x.State == "broken") && Direct_(x)) side.Children.Add(Do_(x, x.State == "old" ? Lang.T("Atualizar") : Lang.T("Consertar"), delegate { Bring_(x, x.State == "broken"); })); else if (x.State == "old" || x.State == "broken") put("check", x.State == "old" ? Lang.T("Atualizar") : Lang.T("Consertar")); else if (x.State == "wait" && x.Source == "Epic") put("go", Lang.T("Continuar")); else if (x.State != "leave") put("all", x.State == "pause" || x.State == "wait" ? Lang.T("Continuar na loja") : Lang.T("Pausar na loja")); d.Children.Add(side);
            StackPanel p = new StackPanel(); TextBlock n = new TextBlock(); n.Text = x.Name; n.FontWeight = FontWeights.SemiBold; n.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel top = new DockPanel(); bool bar = x.Total > 0 && x.State != "old" && x.State != "leave"; if (bar) { TextBlock pc = new TextBlock(); pc.Text = Math.Floor(x.Part * 100) + "%"; pc.FontWeight = FontWeights.SemiBold; if (x.State == "down") { pc.FontSize = 24; pc.FontWeight = FontWeights.Light; pc.VerticalAlignment = VerticalAlignment.Bottom; } DockPanel.SetDock(pc, Dock.Right); top.Children.Add(pc); } top.Children.Add(Logo(x.Source, n)); p.Children.Add(top);
            if (bar) { Meter m = new Meter(); m.Height = x.State == "down" ? 16 : 6; m.Set(x.Part, "Accent"); m.Margin = new Thickness(0, 9, 0, 0); p.Children.Add(m); }
            string eta = x.State == "down" ? Loads.Eta(x.Left, loadRate) : null, much = x.Total > 0 && x.State != "old" ? Drawer.Size(x.Got) + Lang.T(" de ") + Drawer.Size(x.Total) : null, say = x.State == "down" ? much ?? Lang.T("Baixando") : x.State == "build" ? Lang.T("Montando os arquivos") + (much == null ? "" : ", " + much) : x.State == "check" ? Lang.T("Conferindo os arquivos") : x.State == "leave" ? Lang.T("Desinstalando") : x.State == "close" ? Lang.T("Está tudo no disco. Feche a Steam e toque em Terminar, para ela reconhecer.") : x.State == "pause" ? Lang.T("Parado") + (much == null ? "" : Lang.T(" em ") + much) : x.State == "wait" ? Lang.T("Esperando a vez") + (much == null ? "" : ", " + much) : x.State == "broken" ? Lang.T("Faltam arquivos. Consertar baixa só o que está faltando.") : x.Total > 0 ? Lang.T("Atualização de ") + Drawer.Size(x.Total) + "." : Lang.T("Há uma versão mais nova. A loja confere os arquivos e baixa só a diferença.");
            TextBlock t = Small(say + (eta == null ? "" : Lang.T(", faltam ") + eta)); t.Margin = new Thickness(0, 6, 0, 0); p.Children.Add(t); p.Margin = new Thickness(0, 0, 16, 0); d.Children.Add(p); return d;
        }
        FrameworkElement Room_(Loads.Room r)
        {
            StackPanel p = new StackPanel(); p.Margin = new Thickness(0, 12, 0, 12); DockPanel top = new DockPanel(); TextBlock free = Small(Drawer.Size(r.Free) + Lang.T(" livres de ") + Drawer.Size(r.All)); DockPanel.SetDock(free, Dock.Right); top.Children.Add(free); TextBlock n = new TextBlock(); n.Text = Lang.T("Disco ") + r.Disk; n.FontWeight = FontWeights.SemiBold; top.Children.Add(n); p.Children.Add(top);
            Meter m = new Meter(); m.Height = 6; m.Set(r.All <= 0 ? 0 : Math.Min(1, r.Games / (double)r.All), "Accent"); m.Margin = new Thickness(0, 9, 0, 6); p.Children.Add(m); p.Children.Add(Small(Count(r.Count, Lang.T("jogo ocupa"), Lang.T("jogos ocupam")) + " " + Drawer.Size(r.Games) + (r.All > 0 && r.Free < r.All / 10 ? Lang.T(". Este disco está quase cheio.") : "."))); return p;
        }
        FrameworkElement Weight_(Loads.Load x, long most)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 9, 0, 9); g.MinHeight = 30; foreach (double w in new double[] { 1.5, 1.2, .6, .4 }) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(w, GridUnitType.Star); g.ColumnDefinitions.Add(c); } ColumnDefinition last_ = new ColumnDefinition(); last_.Width = GridLength.Auto; last_.SharedSizeGroup = "Deeds"; g.ColumnDefinitions.Add(last_); /* the bars only compare when all of them start and end at the same place */
            TextBlock n = new TextBlock(); n.Text = x.Name; n.FontWeight = FontWeights.SemiBold; n.TextTrimming = TextTrimming.CharacterEllipsis; FrameworkElement who = Logo(x.Source, n); who.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(who); Meter m = new Meter(); m.Height = 6; m.Set(x.Size / (double)most, "Accent"); m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(12, 0, 20, 0); Grid.SetColumn(m, 1); g.Children.Add(m);
            string[] words = { x.Size > 0 ? Drawer.Size(x.Size) : Lang.T("sem dado"), x.Disk ?? "" }; for (int i = 0; i < 2; i++) { TextBlock t = Small(words[i]); t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 2 + i); g.Children.Add(t); }
            StackPanel side = new StackPanel(); side.Orientation = Orientation.Horizontal; foreach (Button b in new Button[] { x.Ready && x.Disk != null && x.Size > 0 && !Haul.Busy ? Moves_(x) : null, Do_(x, "check", x.Source == "Epic" ? Lang.T("Abrir na Epic") : Lang.T("Conferir arquivos")), x.Source == "Epic" ? null : x.Source == "Steam" ? Do_(x, Lang.T("Desinstalar"), delegate { string door = Loads.Door(x, "leave"); if (door != null) Depart(x, delegate { try { System.Diagnostics.Process.Start(door); return null; } catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir a loja: ") + x.Source + "."; } }); shownLoads = null; Loads_(); }) : Remove_(x) }) if (b != null) side.Children.Add(b); side.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(side, 4); g.Children.Add(side); return g;
        }
        static List<Loads.Load> SampleLoads()
        {
            Only(); long gb = 1L << 30; return new List<Loads.Load> { new Loads.Load { Name = "Lua Torta", Source = "Steam", App = "9999991", State = "down", Got = 18 * gb, Total = 42 * gb, Size = 61 * gb, Disk = "D:" }, new Loads.Load { Name = "Hades", Source = "Steam", App = "1145360", State = "pause", Got = 3 * gb, Total = 11 * gb, Size = 15 * gb, Disk = "D:" }, new Loads.Load { Name = "Days Gone", Source = "Steam", App = "1259420", State = "old", Total = 2 * gb, Size = 63 * gb, Disk = "D:" }, new Loads.Load { Name = "Portal 2", Source = "Steam", App = "620", Size = 12 * gb, Disk = "C:" }, new Loads.Load { Name = "Stardew Valley", Source = "Epic", App = "exemplo", Size = gb, Disk = "C:" }, new Loads.Load { Name = "Overwatch", Source = "Steam", App = "2357570", Size = 48 * gb, Disk = "D:" } };
        }
    }
}
