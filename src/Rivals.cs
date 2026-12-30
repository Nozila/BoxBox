using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace BoxBox
{
    /// What the stores besides Steam and Epic leave on this computer that anybody may read: the games, their version, their folder and how to
    /// remove each one. What they lock away, like hours and the progress of a download, is said to be locked and never guessed.
    public static class Rivals
    {
        /// One line of the list of programs of Windows.
        public sealed class Entry { public string Key, Name, Maker, Version, Folder, Remove; public long Size; }
        /// Where a line comes from. null when it is not a game of one of these stores. id: what the store calls the game.
        internal static string Source(Entry e, out string id)
        {
            id = null; string how = e.Remove ?? "", who = e.Maker ?? ""; Match m; if (string.IsNullOrEmpty(e.Name) || Regex.IsMatch(e.Name.Trim(), @"^(?:EA app|EA Desktop|Origin|Ubisoft Connect|Uplay|Battle\.net|GOG GALAXY|Riot Client|Amazon Games)$|\b(?:launcher|Social Club|Games SDK|redistributable)$", RegexOptions.IgnoreCase)) return null;
            if ((m = Regex.Match(e.Key ?? "", @"^Uplay Install (\d+)$")).Success) { id = m.Groups[1].Value; return "Ubisoft"; } if ((m = Regex.Match(how, @"Battle\.net.*--uid=([\w.]+)", RegexOptions.IgnoreCase)).Success) { id = m.Groups[1].Value; return id.StartsWith("battle.net", StringComparison.OrdinalIgnoreCase) ? null : "Battle.net"; }
            if ((m = Regex.Match(how, @"[-/]uninstall=(\w+)", RegexOptions.IgnoreCase)).Success && who.IndexOf("Rockstar", StringComparison.OrdinalIgnoreCase) >= 0) { id = m.Groups[1].Value; return id == "launcher" ? null : "Rockstar"; } if ((m = Regex.Match(e.Key ?? "", @"^(\d+)_is1$")).Success && who == "GOG.com") { id = m.Groups[1].Value; return "GOG"; }
            if ((m = Regex.Match(how, @"--uninstall-product=(\w+)", RegexOptions.IgnoreCase)).Success) { id = m.Groups[1].Value; return id == "Riot_Client" ? null : "Riot"; } if ((e.Key ?? "").StartsWith("AmazonGames/", StringComparison.OrdinalIgnoreCase)) { id = e.Key.Substring(12); return "Amazon Games"; }
            return Regex.IsMatch(how, @"EAInstaller|__Installer", RegexOptions.IgnoreCase) || who.StartsWith("Electronic Arts", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(e.Folder) ? "EA" : null;
        }
        /// The program and what goes after it, from the line Windows keeps. null when the program is not there.
        internal static string[] Split(string how, Func<string, bool> there)
        {
            how = Environment.ExpandEnvironmentVariables(how ?? "").Trim(); if (how == "") return null; Match m = Regex.Match(how, "^\"([^\"]+)\"\\s*(.*)$"); if (m.Success) return there(m.Groups[1].Value) ? new string[] { m.Groups[1].Value, m.Groups[2].Value } : null; m = Regex.Match(how, @"^msiexec(?:\.exe)?\s+(/[xi]\s*\{[0-9a-f-]+\}.*)$", RegexOptions.IgnoreCase); if (m.Success) return new string[] { Path.Combine(Environment.SystemDirectory, "msiexec.exe"), m.Groups[1].Value };
            for (int at = how.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); at > 0; at = how.IndexOf(".exe", at + 4, StringComparison.OrdinalIgnoreCase)) if ((at + 4 == how.Length || how[at + 4] == ' ') && there(how.Substring(0, at + 4))) return new string[] { how.Substring(0, at + 4), how.Substring(at + 4).Trim() }; return null; // a path with spaces and no quotes
        }
        static string S(RegistryKey k, string n) { return Convert.ToString(k.GetValue(n) ?? ""); }
        internal static IEnumerable<Entry> Listed()
        {
            List<Entry> l = new List<Entry>(); foreach (RegistryKey root in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser }) foreach (string at in new string[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" }) try { using (RegistryKey k = root.OpenSubKey(at)) if (k != null) foreach (string n in k.GetSubKeyNames()) using (RegistryKey g = k.OpenSubKey(n)) if (g != null) { long kb; long.TryParse(S(g, "EstimatedSize"), out kb); l.Add(new Entry { Key = n, Name = S(g, "DisplayName"), Maker = S(g, "Publisher"), Version = S(g, "DisplayVersion"), Folder = S(g, "InstallLocation").Trim('"').Replace('/', '\\').TrimEnd('\\'), Remove = S(g, "UninstallString"), Size = kb << 10 }); } } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
        /// The table Battle.net leaves in the folder of each game: the version of the line that is in use.
        internal static string Blizzard(string text)
        {
            string[] rows = (text ?? "").Replace("\r", "").Split('\n'); string[] head = rows[0].Split('|'); int v = Array.FindIndex(head, delegate(string h) { return h.StartsWith("Version!"); }), a = Array.FindIndex(head, delegate(string h) { return h.StartsWith("Active!"); }); if (v < 0) return null; for (int i = 1; i < rows.Length; i++) { string[] c = rows[i].Split('|'); if (c.Length > v && (a < 0 || c.Length > a && c[a] == "1")) return Regex.IsMatch(c[v], @"^[\w.\- ]{1,40}$") ? c[v] : null; } return null;
        }
        static string Attribute(string file, string pattern) { try { if (new FileInfo(file).Length > 4 << 20) return null; Match m = Regex.Match(File.ReadAllText(file), pattern, RegexOptions.IgnoreCase); return m.Success && Regex.IsMatch(m.Groups[1].Value, @"^[\w.\- ]{1,40}$") ? m.Groups[1].Value : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        /// The version, from the file each store leaves next to the game.
        internal static string Version(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null; string f = Path.Combine(folder, ".build.info"); try { if (File.Exists(f)) return Blizzard(File.ReadAllText(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { } f = Path.Combine(folder, @"__Installer\installerdata.xml"); if (File.Exists(f)) return Attribute(f, "<gameVersion[^>]*\\bversion=\"([^\"]+)\""); f = Path.Combine(folder, "MicrosoftGame.config"); return File.Exists(f) ? Attribute(f, "<Identity[^>]*\\bVersion=\"([^\"]+)\"") : null;
        }
        static readonly Dictionary<string, long> sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        /// Counted from the files, because these stores do not write it down or write it wrong. Once for each time the program opens.
        internal static long Weight(string folder)
        {
            long n; lock (sizes) if (sizes.TryGetValue(folder, out n)) return n; n = 0; Queue<string> q = new Queue<string>(); q.Enqueue(folder); while (q.Count > 0) { DirectoryInfo d = new DirectoryInfo(q.Dequeue()); try { foreach (FileInfo f in d.GetFiles()) n += f.Length; foreach (DirectoryInfo s in d.GetDirectories()) if ((s.Attributes & FileAttributes.ReparsePoint) == 0) q.Enqueue(s.FullName); } catch (IOException) { } catch (UnauthorizedAccessException) { } } lock (sizes) sizes[folder] = n; return n;
        }
        internal static void Forget() { lock (sizes) sizes.Clear(); }
        static bool Real(string folder) { return !string.IsNullOrEmpty(folder) && folder.Length > 4 && folder[1] == ':' && Directory.Exists(folder); }
        static bool weighed; static DateTime read; static List<Loads.Load> kept = new List<Loads.Load>(); static readonly object gate = new object();
        /// The page asks every two seconds; this is only read again after a minute.
        public static List<Loads.Load> All(bool weigh) { lock (gate) { if ((DateTime.UtcNow - read).TotalSeconds > 60 || weigh && !weighed) { kept = Look(weigh); weighed = weigh; read = DateTime.UtcNow; } return kept.ConvertAll<Loads.Load>(delegate(Loads.Load x) { return x.Twin(); }); } }
        /// One of these stores says that this program is inside a game it installed.
        internal static bool Holds(string path) { return All(false).Exists(delegate(Loads.Load x) { return path.StartsWith(x.Folder + "\\", StringComparison.OrdinalIgnoreCase); }); }
        /// How the store opens one of its games when it has a door for that. null: the program of the game is opened.
        internal static string Play(Loads.Load x) { return x.Source == "EA" ? Doors.Ea(Doors.Contents(x.Folder), Doors.Speaks) : x.Source == "Battle.net" ? Doors.Blizzard(x.App) : x.Source == ItchHall.Store ? ItchHall.Play(x.App) : !Regex.IsMatch(x.App ?? "", @"^[\w.\-]+$") ? null : x.Source == "Ubisoft" ? "uplay://launch/" + x.App : x.Source == "Amazon Games" ? "amazon-games://play/" + x.App : null; }
        internal static void Again() { lock (gate) read = DateTime.MinValue; Forget(); }
        static string AmazonFile(string name) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Amazon Games\Data\Games\Sql\" + name); }
        static readonly Regex Product = new Regex(@"^[\w.\-]{3,120}$");
        /// The games Amazon Games has here, with the number it opens each one by.
        internal static void Amazon(string file, Action<string, string, string, string, string, string> put) { if (File.Exists(file)) Galaxy.Open(file, false, delegate(IntPtr db) { Galaxy.Ask(db, "SELECT Id, ProductTitle, InstallDirectory FROM DbSet WHERE Installed = 1", delegate(string[] r) { if (r[0] != null && Product.IsMatch(r[0]) && r[1] != null && r[2] != null) put(r[1], "Amazon Games", r[0], r[2].Replace('/', '\\').TrimEnd('\\'), null, null); }); }); }
        /// All the games of the account, from the open list of it. The program of today locks its new list, and what is locked is not opened: then there are only the ones that are here. broken: the list is here and did not open.
        internal static List<Owned.Title> AmazonTitles(string file, out bool broken)
        {
            List<Owned.Title> l = new List<Owned.Title>(); broken = false; if (!File.Exists(file)) return l; bool well = false; broken = !Galaxy.Open(file, false, delegate(IntPtr db) { well = Galaxy.Ask(db, "SELECT DISTINCT ProductIdStr, ProductTitle FROM DbSet", delegate(string[] r) { if (r[0] == null || string.IsNullOrEmpty(r[1]) || !Product.IsMatch(r[0])) return; Owned.Title t = new Owned.Title { Name = Library.Clean(r[1]), Source = "Amazon Games", Install = "amazon-games://install/" + r[0] }; t.By.Add(new Owned.Share { Account = "Amazon Games" }); l.Add(t); }); }) || !well; return l;
        }
        internal static List<Owned.Title> AmazonTitles(out bool broken) { broken = false; return AmazonOpen ? AmazonTitles(AmazonFile("GameProductInfo.sqlite"), out broken) : new List<Owned.Title>(); }
        /// With the locked list here, the open one is left from before and no longer changes.
        static bool AmazonOpen { get { return File.Exists(AmazonFile("GameProductInfo.sqlite")) && !File.Exists(AmazonFile("Entitlements.sqlite")); } }
        static List<Loads.Load> Look(bool weigh)
        {
            List<Loads.Load> l = new List<Loads.Load>(); Action<string, string, string, string, string, string> put = delegate(string name, string source, string id, string folder, string version, string remove) { if (!Real(folder) || folder.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) >= 0 || l.Exists(delegate(Loads.Load y) { return string.Equals(y.Folder, folder, StringComparison.OrdinalIgnoreCase); })) return; string own = Version(folder); l.Add(new Loads.Load { Name = Library.Clean(name), Source = source, App = id, Folder = folder, Size = weigh ? Weight(folder) : 0, Version = own ?? (string.IsNullOrEmpty(version) ? null : version), Remove = remove }); };
            Dictionary<string, string> ubi = new Dictionary<string, string>(); try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs")) if (k != null) foreach (string n in k.GetSubKeyNames()) using (RegistryKey g = k.OpenSubKey(n)) if (g != null) ubi[n] = S(g, "InstallDir").Replace('/', '\\').TrimEnd('\\'); } catch (System.Security.SecurityException) { } catch (IOException) { }
            Amazon(AmazonFile("GameInstallInfo.sqlite"), put); foreach (Entry e in Listed()) { string id, from = Source(e, out id), f = e.Folder; if (from == null) continue; if (from == "Amazon Games") { id = null; /* Windows only has its name here */ Loads.Load had = l.Find(delegate(Loads.Load y) { return y.Source == from && string.Equals(y.Folder, f, StringComparison.OrdinalIgnoreCase); }); if (had != null) { had.Remove = e.Remove; continue; } } if (from == "Ubisoft" && ubi.ContainsKey(id)) f = ubi[id]; put(e.Name, from, id, f, e.Version, e.Remove); } foreach (KeyValuePair<string, string> u in ubi) put(Path.GetFileName(u.Value), "Ubisoft", u.Key, u.Value, null, null);
            try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games")) if (k != null) foreach (string n in k.GetSubKeyNames()) using (RegistryKey g = k.OpenSubKey(n)) if (g != null && S(g, "dependsOn") == "") put(S(g, "gameName"), "GOG", n, S(g, "path").TrimEnd('\\'), S(g, "ver"), S(g, "uninstallCommand")); } catch (System.Security.SecurityException) { } catch (IOException) { }
            foreach (ItchHall.One x in ItchHall.All()) if (!x.Tool && x.Cave != null) put(x.Name, ItchHall.Store, x.Id, x.Folder, null, ItchHall.Page(x));
            foreach (DriveInfo d in DriveInfo.GetDrives()) try { if (d.DriveType != DriveType.Fixed || !d.IsReady) continue; string box = Path.Combine(d.Name, "XboxGames"); if (Directory.Exists(box)) foreach (string g in Directory.GetDirectories(box)) if (File.Exists(Path.Combine(g, @"Content\MicrosoftGame.config"))) put(Path.GetFileName(g), "Xbox", null, Path.Combine(g, "Content"), null, null); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return l;
        }
        /// It leaves without the window of another program: Windows removes it, and that takes a while.
        internal static bool Straight(Loads.Load x) { return x.Source == "Xbox" && Doors.Leaves(x.Folder) != null; }
        /// A program of Xbox may show the folder where it was installed or the one Windows made for the package.
        internal static bool Within(string at, string folder, string whole) { return at != null && (!string.IsNullOrEmpty(folder) && at.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(whole) && at.IndexOf("\\WindowsApps\\" + whole + "\\", StringComparison.OrdinalIgnoreCase) >= 0); }
        internal static Func<Loads.Load, bool> Runs = delegate(Loads.Load x) { string whole = x.Source == "Xbox" ? Doors.Leaves(x.Folder) : null; foreach (Process p in Process.GetProcesses()) using (p) try { string at = p.SessionId > 0 && x.Folder != null ? ThrottleStop.PathOf(p.Id) : null; /* only the name is asked: a game with protection against cheats does not let anyone look inside it */ if (Within(at, x.Folder, whole)) return true; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { } return false; };
        /// Removes one with the program of its own store, or with Windows for the ones of Xbox. Nothing is erased from here. null: it opened, or it left.
        public static string Leave(Loads.Load x)
        {
            if (x.Source == "Xbox") { string whole = Doors.Leaves(x.Folder); if (whole != null) { if (Runs(x)) return Lang.T("Feche o jogo primeiro: ") + x.Name + "."; string bad = Doors.Remove(whole); Again(); return bad; } } string[] how = null; if (x.Source == "Ubisoft" && Regex.IsMatch(x.App ?? "", @"^\d+$")) how = new string[] { "uplay://uninstall/" + x.App, "" }; else if (x.Source == "Xbox") how = new string[] { "ms-settings:appsfeatures", "" }; else if (x.Source == ItchHall.Store) how = x.Remove == null ? null : new string[] { x.Remove, "" }; else how = Split(x.Remove, File.Exists); if (how == null) return x.Source + Lang.T(" não deixou o desinstalador deste jogo. Remova por ela mesma.");
            try { ProcessStartInfo i = new ProcessStartInfo(how[0], how[1]); i.UseShellExecute = true; if (how[0].Length > 2 && how[0][1] == ':') i.WorkingDirectory = Path.GetDirectoryName(how[0]); Process p = Process.Start(i); if (p != null) p.Dispose(); Again(); return null; } catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir a loja: ") + x.Source + "."; }
        }
        static string Epic_ { get { return Lang.T("Leio os jogos de cada conta que eu vi em uso aqui, os instalados e o que ficou pela metade. Ela não escreve as horas no disco."); } } static string Ubisoft_ { get { return Lang.T("Leio os jogos de cada conta que entrou aqui, os instalados e o que ficou pela metade. As horas não estão no disco."); } }
        /// The new launcher asks Epic for the library with the account of the person, and leaves on the disk only what is installed. What can be done instead is said.
        internal static string Fresh_(bool gog) { return Lang.T("Leio os instalados e o que ficou pela metade. O programa novo dela só entrega a lista da conta a quem entra com a sua senha, e isso eu não peço. Ele também não escreve as horas no disco.") + (gog ? Lang.T(" Para ver todos aqui, com as horas, ligue a Epic no GOG Galaxy.") : Lang.T(" Para ver todos aqui, com as horas, instale o GOG Galaxy e ligue a Epic nele.")); }
        internal static List<string[]> Told { get { return new List<string[]> { new string[] { "Epic", Epic_ }, new string[] { "Ubisoft", Ubisoft_ }, new string[] { "GOG", Lang.T("Leio os jogos, as horas e as lojas ligadas no GOG Galaxy. O andamento de um download dela eu não leio.") } }; } }
        /// What can and cannot be read from each store, said on the page. Only the ones that are here.
        internal static List<string[]> Limits()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), p6 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); bool gog = File.Exists(Galaxy.Where); List<string[]> l = new List<string[]>(); Action<bool, string, string> put = delegate(bool here, string who, string say) { if (here) l.Add(new string[] { who, say }); }; string tie = gog ? Lang.T(" Horas e jogos da conta aparecem se você ligar esta loja no GOG Galaxy.") : "";
            bool epic = Directory.Exists(EpicHall.Data); put(epic, "Epic", Epic_ + tie); put(!epic && Directory.Exists(EpicHall.Fresh), "Epic", Fresh_(gog)); put(File.Exists(Path.Combine(pf, @"Ubisoft\Ubisoft Game Launcher\UbisoftConnect.exe")), "Ubisoft", Ubisoft_ + tie); put(Directory.Exists(Path.Combine(p6, @"Electronic Arts\EA Desktop")), "EA", Lang.T("Leio os instalados e a versão. A lista da conta e os downloads ficam cifrados, e as horas não estão no disco.") + tie);
            put(File.Exists(Path.Combine(p6, @"Rockstar Games\Launcher\Launcher.exe")), "Rockstar", Lang.T("Leio os instalados. A conta, as horas e os downloads ficam em arquivos que só ela lê.") + tie); put(Directory.Exists(Path.Combine(data, @"Battle.net\Agent")), "Battle.net", Lang.T("Leio os instalados, a versão, quanto falta de cada download e o último dia de cada jogo. A lista da conta e as horas não estão no disco.") + tie); put(gog, "GOG", Lang.T("Leio os jogos, as horas e as lojas ligadas no GOG Galaxy. O andamento de um download dela eu não leio.")); put(Directory.Exists(Path.Combine(data, @"Riot Games\Metadata")), "Riot", Lang.T("Leio os instalados. As horas não estão no disco."));
            put(File.Exists(AmazonFile("GameInstallInfo.sqlite")), "Amazon Games", (AmazonOpen ? Lang.T("Leio os jogos da conta e os instalados. As horas não estão no disco.") : Lang.T("Leio os instalados. A lista da conta fica cifrada, e as horas não estão no disco.")) + tie); put(File.Exists(ItchHall.Where), ItchHall.Store, Lang.T("Leio os jogos de cada conta, as horas, os instalados e o que ficou pela metade.")); try { foreach (DriveInfo d in DriveInfo.GetDrives()) if (d.DriveType == DriveType.Fixed && d.IsReady && Directory.Exists(Path.Combine(d.Name, "XboxGames"))) { put(true, "Xbox", Lang.T("Leio os instalados e a versão. O Windows guarda a conta e os downloads para a própria loja.") + tie); break; } } catch (IOException) { } return l;
        }
    }

    /// The other stores in the page Downloads, and what they say about one game.
    sealed partial class Ui
    {
        List<string[]> limits; Loads.Load leaving;
        /// Some of these uninstallers do not ask anything, so the question is made here.
        void Leaving_(StackPanel to)
        {
            if (leaving == null) return; Loads.Load x = leaving; Part_(to, Lang.T("Desinstalar ") + x.Name + "?", x.Source, delegate(StackPanel s) { TextBlock t = Small((x.Size > 0 ? Lang.T("Libera ") + Drawer.Size(x.Size) + (x.Disk == null ? "" : Lang.T(" no disco ") + x.Disk.TrimEnd(':')) + ". " : "") + (x.Source == "Xbox" ? example || Rivals.Straight(x) ? Lang.T("O Windows remove o jogo só da sua conta neste computador, sem abrir a loja. Os salvos que ficam junto do jogo saem com ele: antes, guardo uma cópia dos que eu achar, e o resto só volta se estiver na nuvem do Xbox.") : Lang.T("Abro a lista do Windows, e você escolhe o jogo nela.") : x.Source == ItchHall.Store ? Lang.T("Abro a página do jogo no programa do itch.io, e você desinstala nela. Antes, guardo uma cópia dos salvos que eu achar.") : Lang.T("Quem remove é o desinstalador da própria loja. Antes, guardo uma cópia dos salvos que eu achar. Confira também se o seu progresso está na nuvem."))); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); WrapPanel row = new WrapPanel(); row.Children.Add(Chip(Lang.T("Desinstalar"), delegate { leaving = null; if (!example) Depart(x, delegate { return Rivals.Leave(x); }); shownLoads = null; Loads_(); })); row.Children.Add(Chip(Lang.T("Deixar como está"), delegate { leaving = null; shownLoads = null; Loads_(); })); s.Children.Add(row); });
        }
        /// The page of a game that did not come from Steam: what its store wrote about it.
        void Others_(StackPanel to, GameInfo g)
        {
            if (example || g.Path == null) return; if (loads == null) { ReadLoads(); return; } Loads.Load x = loads.Find(delegate(Loads.Load l) { return l.Source != "Steam" && l.Folder != null && Haul.Home(g.Path).StartsWith(l.Folder + "\\", StringComparison.OrdinalIgnoreCase); }); if (x == null) return; Part_(to, Lang.T("Neste computador"), x.Source, delegate(StackPanel s) { foreach (string[] f in new string[][] { new string[] { Lang.T("Espaço"), x.Size > 0 ? Drawer.Size(x.Size) : null }, new string[] { Lang.T("Versão"), x.Version }, new string[] { Lang.T("Disco"), x.Disk } }) if (f[1] != null) { DockPanel r = new DockPanel(); r.Margin = new Thickness(0, 5, 0, 5); TextBlock a = Small(f[0]); a.Width = 170; r.Children.Add(a); TextBlock v = new TextBlock(); v.Text = f[1]; r.Children.Add(v); s.Children.Add(r); } });
        }
        /// A copy of the progress first, and only then the store that removes the game.
        void Depart(Loads.Load x, Func<string> go)
        {
            loadNote = Lang.T("Guardando os salvos de ") + x.Name + "."; string folder = Folder; ThreadPool.QueueUserWorkItem(delegate { string bad = Saves.Ask(folder, x, DateTime.Now); if (bad == null && Rivals.Straight(x)) { Window.Dispatcher.BeginInvoke(new Action(delegate { loadNote = Lang.T("O Windows está removendo ") + x.Name + Lang.T(". Pode levar alguns minutos."); shownLoads = null; if (page == "loads") Loads_(); })); string end; try { end = go() ?? x.Name + Lang.T(" saiu deste computador."); } catch (Exception e) { end = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { loadNote = end; shownLoads = null; ReadLoads(); if (page == "loads") Loads_(); })); return; } Window.Dispatcher.BeginInvoke(new Action(delegate { loadNote = bad ?? go(); shownLoads = null; if (page == "loads") Loads_(); })); });
        }
        Button Remove_(Loads.Load x) { Button b = Act(Lang.T("Desinstalar"), delegate { leaving = x; loadMoved = "ask"; shownLoads = null; Loads_(); Get<ScrollViewer>("LoadsPage").ScrollToTop(); }); b.Margin = new Thickness(8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, Lang.T("Desinstalar ") + x.Name); return b; }
    }
}
