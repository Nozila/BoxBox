using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace BoxBox
{
    /// Games that are on the disks but were never opened with this program running. Each store is asked in its own way, and only by reading.
    public static class Installed
    {
        public sealed class Entry { public GameInfo Game; public string Open; }
        static readonly Regex Makers = new Regex(@"Blizzard|Riot Games|Electronic Arts|Ubisoft|Rockstar|Activision|HoYoverse|miHoYo|COGNOSPHERE|Bethesda|CD PROJEKT|2K Games|SEGA|CAPCOM|Bandai|Square Enix|Wargaming|Gaijin|NetEase|Krafton|Garena", RegexOptions.IgnoreCase), Stores = new Regex(@"launcher|battle\.net|riot client|\bEA app\b|ubisoft connect|social club|\bservices?\b|redistributable|dedicated server|\bSDK\b|steamworks|proton|steamvr|wallpaper engine", RegexOptions.IgnoreCase);
        static void Try(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (System.Security.SecurityException) { } catch (System.Xml.XmlException) { } }
        /// The biggest program in a folder that is not a tool: engines leave a small starter outside and the real game inside.
        internal static string Biggest(string folder)
        {
            string best = null, small = null; long most = 200 * 1024, less = 0; int seen = 0; if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null; Queue<KeyValuePair<string, int>> q = new Queue<KeyValuePair<string, int>>(); q.Enqueue(new KeyValuePair<string, int>(folder, 0));
            while (q.Count > 0 && seen++ < 500) { KeyValuePair<string, int> d = q.Dequeue(); Try(delegate { foreach (string f in Directory.GetFiles(d.Key, "*.exe")) { long n = new FileInfo(f).Length; if (n > most && Library.Suspect(f)) { most = n; best = f; } else if (best == null && n > less && n <= 200 * 1024 && Library.Suspect(f)) { less = n; small = f; } } if (d.Value < 5) foreach (string s in Directory.GetDirectories(d.Key)) if (!Regex.IsMatch(Path.GetFileName(s), @"redist|support|directx|^\.|easyanticheat|battleye|^data$|content$|localiz", RegexOptions.IgnoreCase) || Path.GetFileName(s) == "Content" && d.Value == 0) q.Enqueue(new KeyValuePair<string, int>(s, d.Value + 1)); }); } return best ?? small; /* a whole game may be smaller than a starter */
        }
        /// What is in a folder called Games and shows no sign of being one, like a small game made without an engine: name and program. Only the person knows, so they are asked and nothing is hidden in silence.
        internal static List<string[]> Doubts = new List<string[]>();
        public static Dictionary<string, Entry> All(IList<string> added, IList<string> refused) { return All(added, refused, null); }
        /// each: which of the places was just read, and what is known so far.
        public static Dictionary<string, Entry> All(IList<string> added, IList<string> refused, Action<int, Dictionary<string, Entry>> each)
        {
            Dictionary<string, Entry> all = new Dictionary<string, Entry>(); HashSet<string> places = new HashSet<string>(StringComparer.OrdinalIgnoreCase); List<string[]> doubts = new List<string[]>();
            Action<string, string, string, string, string, string> put = delegate(string name, string source, string folder, string exe, string app, string open)
            {
                if (string.IsNullOrEmpty(folder) || folder.Length < 4 || !Directory.Exists(folder) || name != null && Stores.IsMatch(name) || !places.Add(folder.TrimEnd('\\'))) return; if (exe == null || !File.Exists(exe)) exe = Biggest(folder); if (exe == null || Library.Program(exe) && !Mine(added, exe)) return; foreach (string r in refused) if (string.Equals(r, Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase)) return;
                Found f = Library.Identify(exe, added, refused) ?? (name == null || source == "pasta" ? null : new Found(name, source)); if (f == null && source == "pasta" && Library.Suspect(exe) && doubts.Count < 20) doubts.Add(new string[] { Library.Clean(name), exe }); if (f == null) return; /* a folder called Games does not make a game of what is inside */ Entry e = new Entry(); e.Game = new GameInfo(); e.Game.Name = f.Name; e.Game.Source = source == "pasta" || source == "Windows" ? f.Source : source; e.Game.App = app ?? f.App; e.Game.Path = exe; e.Open = open; if (!all.ContainsKey(f.Key)) all[f.Key] = e;
            };
            Action<int> tell = delegate(int n) { if (each != null) each(n, new Dictionary<string, Entry>(all)); };
            string steam = Library.SteamFolder(); if (steam != null) Try(delegate { foreach (string lib in Libraries(steam)) Try(delegate { string apps = Path.Combine(lib, "steamapps"); if (Directory.Exists(apps)) foreach (string m in Directory.GetFiles(apps, "appmanifest_*.acf")) { string t = File.ReadAllText(m), id = Library.Field(t, "appid"), dir = Library.Field(t, "installdir"); if (id != null && dir != null) put(Library.Field(t, "name") ?? dir, "Steam", Path.Combine(apps, "common", dir), null, id, "steam://rungameid/" + id); } }); });
            tell(0);
            Try(delegate { foreach (EpicHall.One x in EpicHall.All()) if (!x.Extra && x.Kind >= 0) put(x.Name, "Epic", x.Folder, x.Exe == null ? null : Path.Combine(x.Folder, x.Exe), null, EpicHall.Door(x, "launch&silent=true")); });
            tell(1);
            Try(delegate { HashSet<string> kept = Doors.Kept(); using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games")) if (k != null) foreach (string n in k.GetSubKeyNames()) using (RegistryKey g = k.OpenSubKey(n)) if (g != null && string.IsNullOrEmpty(g.GetValue("dependsOn") as string)) put(g.GetValue("gameName") as string, "GOG", g.GetValue("path") as string, g.GetValue("exe") as string, null, Doors.Gog(n, g.GetValue("path") as string, kept)); });
            tell(2);
            foreach (DriveInfo d in DriveInfo.GetDrives()) Try(delegate
            {
                if (!d.IsReady || d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) return; string xbox = Path.Combine(d.Name, "XboxGames"); if (Directory.Exists(xbox)) foreach (string g in Directory.GetDirectories(xbox)) Try(delegate { string inside = Path.Combine(g, "Content"), about = Path.Combine(inside, "MicrosoftGame.config"), start = Path.Combine(inside, "gamelaunchhelper.exe"); if (!File.Exists(about)) return; System.Xml.XmlDocument x = new System.Xml.XmlDocument(); x.XmlResolver = null; x.Load(about); string e = Xbox(x); put(Path.GetFileName(g), "Xbox", inside, e == null ? null : Path.Combine(inside, e), null, File.Exists(start) ? start : null); });
            });
            tell(3);
            Try(delegate { foreach (Loads.Load x in Rivals.All(false)) if (x.Source != "Xbox") put(x.Name, x.Source, x.Folder, null, null, Rivals.Play(x)); });
            tell(4);
            foreach (DriveInfo d in DriveInfo.GetDrives()) Try(delegate
            {
                if (!d.IsReady || d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) return; foreach (string s in new string[] { "Epic Games", "Riot Games", "EA Games", "GOG Games", "Games", Lang.T("Jogos"), @"Program Files\EA Games", @"Program Files\Epic Games", @"Program Files (x86)\Origin Games" }) { string p = Path.Combine(d.Name, s); if (Directory.Exists(p)) foreach (string g in Directory.GetDirectories(p)) if (!Stores.IsMatch(Path.GetFileName(g))) put(Path.GetFileName(g), "pasta", g, null, null, null); }
            });
            foreach (RegistryKey root in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser }) foreach (string at in new string[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" }) Try(delegate { using (RegistryKey k = root.OpenSubKey(at)) if (k != null) foreach (string n in k.GetSubKeyNames()) using (RegistryKey g = k.OpenSubKey(n)) { string who = g == null ? null : g.GetValue("Publisher") as string, name = who == null || !Makers.IsMatch(who) ? null : g.GetValue("DisplayName") as string; if (name != null) put(name, "Windows", (g.GetValue("InstallLocation") as string ?? "").Trim('"'), null, null, null); } });
            tell(5);
            Doubts = doubts; return all;
        }
        static bool Mine(IList<string> added, string exe) { if (added != null) foreach (string a in added) if (string.Equals(a, Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase)) return true; return false; }
        static string Text(Dictionary<string, object> j, string name) { object v; return j != null && j.TryGetValue(name, out v) ? v as string : null; }
        /// The program of the game in the sheet of Xbox: the one of the computer, and not one that only the studio uses.
        internal static string Xbox(System.Xml.XmlDocument x)
        {
            string any = null; foreach (System.Xml.XmlNode n in x.SelectNodes("//*[local-name()='Executable']")) { System.Xml.XmlElement e = n as System.Xml.XmlElement; if (e == null || e.GetAttribute("Name") == "" || e.GetAttribute("IsDevOnly").ToLowerInvariant() == "true") continue; string on = e.GetAttribute("TargetDeviceFamily"); if (on.StartsWith("PC", StringComparison.OrdinalIgnoreCase)) return e.GetAttribute("Name"); if (any == null && on == "") any = e.GetAttribute("Name"); } return any;
        }
        /// Every folder Steam uses, on any disk.
        internal static List<string> Libraries(string steam)
        {
            List<string> l = new List<string> { steam }; string f = Path.Combine(steam, @"steamapps\libraryfolders.vdf"); if (File.Exists(f)) foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"path\"\\s+\"([^\"]+)\"")) { string p = m.Groups[1].Value.Replace(@"\\", @"\"); if (!l.Exists(delegate(string x) { return string.Equals(x.TrimEnd('\\'), p.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); })) l.Add(p); } return l;
        }
    }

    /// The window, part six: what is shown when there is nothing yet, and when something went wrong.
    sealed partial class Ui
    {
        Dictionary<string, Installed.Entry> onDisk = new Dictionary<string, Installed.Entry>(); bool searching, searched;
        bool searchLost, ownedLost; // the search broke in the middle: not the same as having no games
        void Search()
        {
            if (example || searching) return; searching = searched = true; seekStep = 0; seekSaw = new List<string[]>(); bool fresh = onDisk.Count == 0; List<string> added = new List<string>(config.Games), refused = new List<string>(config.Refused);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { Dictionary<string, Installed.Entry> l; bool lost = false, bare = false; try { l = Installed.All(added, refused, delegate(int n, Dictionary<string, Installed.Entry> some) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (!searching) return; int had = 0; foreach (string[] x in seekSaw) had += int.Parse(x[1]); seekSaw.Add(new string[] { SeekPlaces[n], (some.Count - had).ToString() }); seekStep = n + 1; if (fresh && some.Count > onDisk.Count) { onDisk = some; ShowGamesAgain_(); } else if (page == "games") { Seeking_(); if (Get<ScrollViewer>("GamesBlank").Visibility == Visibility.Visible) BareShelf_(); } })); }); } catch (Exception) { lost = true; l = new Dictionary<string, Installed.Entry>(); } List<Owned.Title> own; int no = 0; try { own = Owned.All(out no); } catch (Exception) { bare = true; own = new List<Owned.Title>(); } Window.Dispatcher.BeginInvoke(new Action(delegate { searching = false; searchedAt = DateTime.Now; searchLost = lost; ownedLost = bare; if (!lost || onDisk.Count == 0) onDisk = l; if (!bare) Owned.Carry(own, titles, Owned.Shut); if (!bare || titles.Count == 0) Shelve(own, no); shownGames = null; if (page == "games") ShowGames(); else if (page == "loads") { shownLoads = null; Loads_(); } else if (page == "friends") Calls_(); else if (page == "player") PlayerNews_(); else if (page == "bench" && chosen == null) TestBlank_(); })); });
        }
        /// How to start a game: by its store when it has one, otherwise by its own program. null when its disk is away.
        string Starter(string key, GameInfo g)
        {
            Installed.Entry e; if (onDisk.TryGetValue(key, out e) && e.Open != null) return e.Open; if (example) return g.Path ?? "x"; Owned.Title own; if (!OnDisk_(key) && mine_.TryGetValue(key, out own)) return own.Install; return g.Path != null && File.Exists(g.Path) ? g.Source == "Steam" && g.App != null ? "steam://rungameid/" + g.App : g.Path : null;
        }
        string openedKey; DateTime openedAt;
        /// A double click is one request: a game that opens by its own program would open twice.
        internal static bool Twice(string key, string last, DateTime at, DateTime now) { double s = (now - at).TotalSeconds; return key == last && s >= 0 && s < 3; }
        /// false when Windows refused it, or when there is nothing to open.
        bool Start(string key)
        {
            string s = example ? null : Starter(key, Of(key)); if (s == null) return false; if (Twice(key, openedKey, openedAt, DateTime.UtcNow)) return true; string word = Doors.Word(s); if (word != null) { Blizz_(word); return true; } string[] order = Doors.Order(s) ?? ItchHall.Order(s); if (order != null) s = order[0]; try { System.Diagnostics.ProcessStartInfo i = new System.Diagnostics.ProcessStartInfo(s, order == null ? "" : order[1]); if (s.Length > 2 && s[1] == ':') i.WorkingDirectory = Path.GetDirectoryName(s); System.Diagnostics.Process.Start(i); openedKey = key; openedAt = DateTime.UtcNow; Owned.Title own; Say("PickNote", s.StartsWith("steam://rungameid/", StringComparison.Ordinal) && mine_.TryGetValue(key, out own) ? Turnstile.Other(Turnstile.Now(), own, Depot.Accounts()) ?? "" : ""); return true; }
            catch (System.ComponentModel.Win32Exception) { Say("PickNote", Lang.T("O Windows não conseguiu abrir este jogo. Abra pela loja dele.")); return false; }
        }
        void ByHand()
        {
            if (example) return; OpenFileDialog o = new OpenFileDialog(); o.Title = Lang.T("Escolher o programa do jogo"); o.Filter = Lang.T("Programas|*.exe"); if (o.ShowDialog(Window) == true) Adopt_(o.FileName);
        }
        /// This program is a game: the person said so, by its file or by its window.
        void Adopt_(string file)
        {
            string exe = Path.GetFileName(file); config.Refused.Remove(exe); if (!config.Games.Contains(exe)) config.Games.Add(exe); Changed(false); Library.Forget(); Found f = Library.Identify(file, config.Games, config.Refused) ?? Library.Guess(file);
            Installed.Entry e = new Installed.Entry(); e.Game = new GameInfo(); e.Game.Name = f.Name; e.Game.Source = f.Source; e.Game.App = f.App; e.Game.Path = file; onDisk[f.Key] = e; game = f.Key; shownGames = null; ShowGames();
        }
        /// The hours the person told, over what Windows had counted.
        void Corrected() { foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null) g.Value.Correct(config.Game(g.Key)); }
        void HoursBox(bool open)
        {
            GameInfo g = game == null ? null : Of(game); bool may = g != null && g.BeforeFrom != "Steam" && book.Games.ContainsKey(game); if (shotHours) open = true; if (!open && Get<TextBox>("HoursText").IsKeyboardFocused && hoursOf == game) return; hoursOf = game; Get<MenuItem>("FixHours").Visibility = If(may && !open); Get<StackPanel>("HoursArea").Visibility = If(may && open); if (!may || !open) return;
            Get<TextBox>("HoursText").Text = g.Minutes / 60 + " h" + (g.Minutes % 60 > 0 ? " " + g.Minutes % 60 + " min" : ""); Get<Button>("HoursAuto").Visibility = If(g.BeforeFrom == "Você"); Say("HoursNote", Lang.T("O Windows só conta o tempo com o jogo na frente. Copie o número que o jogo mostra e eu continuo a contar dele."));
        }
        string hoursOf; internal bool shotHours;
        void SetHours(int minutes)
        {
            GameInfo g = Of(game); config.Remember(game, g.Name); GameProfile p = config.Game(game); p.Hours = minutes; p.HoursAt = minutes == 0 ? 0 : g.Seconds + (game == last.Key ? last.Played : 0); Changed(false); Window.Focus(); hoursOf = null; shownNow = shownGames = null;
            if (minutes > 0) g.Correct(p); else if (!example) book.Games = Arbiter.Games(Path.Combine(Folder, "jogos.json"), config.Games); Corrected(); ShowGames();
        }
        void WireHours()
        {
            Get<MenuItem>("FixHours").Click += delegate { HoursBox(true); TextBox t = Get<TextBox>("HoursText"); t.Focus(); t.SelectAll(); }; Get<Button>("HoursCancel").Click += delegate { Window.Focus(); hoursOf = null; HoursBox(false); }; Get<Button>("HoursAuto").Click += delegate { SetHours(0); };
            Get<Button>("HoursSave").Click += delegate { int m = GameInfo.Clock(Get<TextBox>("HoursText").Text); if (m <= 0) Say("HoursNote", Lang.T("Não entendi esse número. Escreva como 38, 37,5 ou 37 h 50 min.")); else SetHours(m); };
            Get<TextBox>("HoursText").KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; int m = GameInfo.Clock(Get<TextBox>("HoursText").Text); if (m > 0) SetHours(m); else Say("HoursNote", Lang.T("Não entendi esse número. Escreva como 38, 37,5 ou 37 h 50 min.")); } };
        }
        /// Cards side by side, each with what it is and one sentence. Used to explain a page that has nothing to show yet.
        void Tiles(Panel to, bool card, params string[] parts)
        {
            to.Children.Clear(); Grid all = new Grid(); int n = parts.Length / 3; for (int i = 0; i < n; i++)
            {
                all.ColumnDefinitions.Add(new ColumnDefinition()); if (card && i > 0) { Border line = new Border(); line.Width = 1; line.HorizontalAlignment = HorizontalAlignment.Left; line.SetResourceReference(Border.BackgroundProperty, "CardEdge"); Grid.SetColumn(line, i); all.Children.Add(line); }
                DockPanel d = new DockPanel(); d.Margin = card ? new Thickness(i == 0 ? 0 : 22, 2, 18, 2) : new Thickness(0, 0, 22, 0); TextBlock g = new TextBlock(); g.Text = parts[3 * i]; g.Style = (Style)Window.Resources["Glyph"]; g.FontSize = card ? 22 : 17; g.HorizontalAlignment = HorizontalAlignment.Left; g.VerticalAlignment = VerticalAlignment.Top; g.SetResourceReference(TextBlock.ForegroundProperty, card ? "Accent" : "SoftText"); g.Margin = card ? new Thickness(0, 0, 0, 12) : new Thickness(0, 1, 12, 0); DockPanel.SetDock(g, card ? Dock.Top : Dock.Left); d.Children.Add(g);
                StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied(parts[3 * i + 1]); t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); TextBlock m = Small(parts[3 * i + 2]); m.LineHeight = 19; m.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(m); d.Children.Add(s); Grid.SetColumn(d, i); all.Children.Add(d);
            }
            if (!card) { to.Children.Add(all); return; } Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(24, 20, 6, 22); b.Child = all; to.Children.Add(b);
        }
        /// Inside a card: a symbol, what is missing and how it gets here. Better than a lonely line of text.
        FrameworkElement Nothing(string glyph, string title, string text)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 16, 0, 16); FrameworkElement g = Symbol(glyph, "SoftText"); d.Children.Add(g); StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = title; t.FontWeight = FontWeights.SemiBold; s.Children.Add(t); TextBlock m = Small(text); m.Margin = new Thickness(0, 3, 0, 0); m.LineHeight = 19; m.MaxWidth = 760; m.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(m); d.Children.Add(s); return d;
        }
        void Blanks()
        {
            TestBlank_();
        }
        /// Something that failed before and the person should know about. One at a time, the most important first.
        void Trouble()
        {
            string crash = Path.Combine(Folder, "erro-da-janela.txt"); string[] bad = new string[0]; if (!example) try { bad = Directory.GetFiles(Folder, "*.invalido"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            bool fell = !example && File.Exists(crash); Get<Border>("TroubleBox").Visibility = If(fell || bad.Length > 0 || faked); if (faked) { fell = true; }
            if (fell) { Say("TroubleTitle", Lang.T("A janela do Box Box fechou por um erro")); Say("TroubleText", (faked ? Lang.T("Hoje") + ", " + Clock.Hour(new DateTime(2026, 1, 1, 14, 20, 0)) : File.GetLastWriteTime(crash).ToString(Lang.F("d 'de' MMMM, HH:mm"), Lang.Culture)) + Lang.T(". O controle do computador continuou funcionando. O relatório está só neste computador.")); troubleFile = crash; }
            else if (bad.Length > 0) { Say("TroubleTitle", bad.Length == 1 ? Lang.T("Um arquivo do Box Box estava danificado") : bad.Length + Lang.T(" arquivos do Box Box estavam danificados")); Say("TroubleText", Lang.T("Segui com a cópia de antes, ou com um novo onde não havia cópia, e guardei o danificado: ") + string.Join(", ", Array.ConvertAll<string, string>(bad, delegate(string b) { return Path.GetFileNameWithoutExtension(b); })) + "."); troubleFile = Folder; }
            troubles = bad;
        }
        internal bool faked; string troubleFile; string[] troubles = new string[0];
        /// It was on the screen and the person moved on: that is having seen it. A window hidden by a new error does not count, or its report would go away unseen.
        bool troubleRead;
        void TroubleLeft_() { if (troubleRead && Window.IsVisible) { troubleRead = false; Seen(); } }
        void Seen()
        {
            if (example) return; try { string crash = Path.Combine(Folder, "erro-da-janela.txt"); if (File.Exists(crash)) { string old = Path.Combine(Folder, "erro-da-janela-visto.txt"); File.Copy(crash, old, true); File.Delete(crash); } else foreach (string b in troubles) { File.Copy(b, b + "-visto", true); File.Delete(b); } } catch (IOException) { } catch (UnauthorizedAccessException) { } Trouble();
        }
        void WireBlanks()
        {
            WireHours();            Get<Button>("ByHand2").Click += delegate { ByHand(); }; Get<Button>("PlayGame").Click += delegate { if (game != null) Start(game); };
            Get<Button>("TroubleOpen").Click += delegate { if (troubleFile != null) Open(troubleFile); }; Window.Closing += delegate { if (page == "now") TroubleLeft_(); }; Blanks(); Trouble();
        }
        /// The last thing the person sees when the window cannot go on. Built by hand, without the page that may be what broke.
        public static Window Oops(string error, Action again)
        {
            Window w = new Window(); w.Title = "Box Box"; w.Width = 520; w.SizeToContent = SizeToContent.Height; w.ResizeMode = ResizeMode.NoResize; w.WindowStartupLocation = WindowStartupLocation.CenterScreen; w.Background = new SolidColorBrush(Color.FromRgb(15, 16, 18)); w.Foreground = Brushes.White; w.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); w.FontSize = 14;
            StackPanel s = new StackPanel(); s.Margin = new Thickness(32, 28, 32, 28); Face f = new Face(); f.Width = f.Height = 76; f.HorizontalAlignment = HorizontalAlignment.Left; f.Dress(Form.All[0], Palette.All[0].For(true)); f.Mood = Mood.Hurt; s.Children.Add(f);
            TextBlock t = new TextBlock(); t.Text = Lang.T("A janela teve um erro"); t.FontSize = 26; t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, 18, 0, 6); s.Children.Add(t); TextBlock m = new TextBlock(); m.Text = Lang.T("O controle do computador continua funcionando perto do relógio. Só esta janela precisa abrir de novo."); m.TextWrapping = TextWrapping.Wrap; m.LineHeight = 21; m.Opacity = .72; s.Children.Add(m);
            Border b = new Border(); b.Background = new SolidColorBrush(Color.FromRgb(27, 28, 32)); b.CornerRadius = new CornerRadius(12); b.Padding = new Thickness(14, 10, 14, 12); b.Margin = new Thickness(0, 18, 0, 20); TextBlock e = new TextBlock(); e.Text = error; e.FontFamily = new FontFamily("Cascadia Mono, Consolas"); e.FontSize = 13; e.TextWrapping = TextWrapping.Wrap; e.Opacity = .8; e.MaxHeight = 90; b.Child = e; s.Children.Add(b);
            StackPanel r = new StackPanel(); r.Orientation = Orientation.Horizontal; Button go = Plain(Lang.T("Abrir de novo"), true); go.IsDefault = true; go.Click += delegate { w.Close(); again(); }; r.Children.Add(go); Button no = Plain(Lang.T("Fechar"), false); no.IsCancel = true; no.Click += delegate { w.Close(); }; r.Children.Add(no); s.Children.Add(r); w.Content = s; return w;
        }
        static Button Plain(string text, bool main)
        {
            Button b = new Button(); b.Content = text; b.Margin = new Thickness(0, 0, 10, 0); FrameworkElementFactory box = new FrameworkElementFactory(typeof(Border)), inside = new FrameworkElementFactory(typeof(ContentPresenter)); box.SetValue(Border.CornerRadiusProperty, new CornerRadius(16)); box.SetValue(Border.PaddingProperty, new Thickness(18, 8, 18, 9)); box.SetValue(Border.BackgroundProperty, new SolidColorBrush(main ? Color.FromRgb(255, 214, 0) : Color.FromRgb(44, 46, 52))); box.AppendChild(inside);
            ControlTemplate t = new ControlTemplate(typeof(Button)); t.VisualTree = box; b.Template = t; b.FontWeight = FontWeights.SemiBold; b.Foreground = main ? Brushes.Black : Brushes.White; return b;
        }
    }
}
