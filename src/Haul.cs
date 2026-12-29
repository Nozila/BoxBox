using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// Takes a game of Steam to another disk. Everything is copied and compared before anything of the old place is touched, and each step is
    /// written down first: if the computer turns off in the middle, the next time it either undoes the change or finishes it.
    public static partial class Haul
    {
        /// Step: "copy" the old place is whole, "swap" Steam's notes are changing hands, "clean" the game already lives in the new place.
        public sealed class Trip { public string App { get; set; } public string Title { get; set; } public string From { get; set; } public string To { get; set; } public string Dir { get; set; } public string Step { get; set; } }
        const string Name = "mudanca.json", Half = ".boxbox-mudando", Aside = ".boxbox-velho"; const long Spare = 1L << 30, Fat = uint.MaxValue; internal static string Fake; static readonly object gate = new object();
        public static long Done, All; public static string Title, Phase = ""; static volatile bool halt; public static bool Busy { get { lock (gate) return !string.IsNullOrEmpty(Title); } } public static void Stop() { halt = true; }
        static string Note { get { return Path.Combine(Fake ?? Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), Name); } }
        static Trip Read() { try { return File.Exists(Note) ? Ai.Js().Deserialize<Trip>(File.ReadAllText(Note)) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        static void Write(Trip t, string step) { t.Step = step; if (!Store.Write(Note, Ai.Js().Serialize(t))) throw new IOException(Name); }
        static string Apps(string lib) { return Path.Combine(lib, "steamapps"); }
        static string Card(string lib, string app) { return Path.Combine(Apps(lib), "appmanifest_" + app + ".acf"); }
        static string Shop(string lib, string app) { return Path.Combine(Apps(lib), @"workshop\appworkshop_" + app + ".acf"); }
        /// The folders of a game: its own, and what came from the workshop.
        static string[] Places(string lib, Trip t) { return new string[] { Path.Combine(Apps(lib), "common", t.Dir), Path.Combine(Apps(lib), @"workshop\content", t.App) }; }
        static bool Sane(Trip t) { return t != null && Regex.IsMatch(t.App ?? "", @"^\d{1,10}$") && Regex.IsMatch(t.Dir ?? "", "^[^\\\\/:*?\"<>|]{1,120}$") && t.Dir.Trim('.', ' ') != "" && !string.IsNullOrEmpty(t.From) && !string.IsNullOrEmpty(t.To) && !string.Equals(Path.GetFullPath(t.From).TrimEnd('\\'), Path.GetFullPath(t.To).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        /// Every file, or an error when a folder is really a door to somewhere else: moving those would lose what is behind.
        static void Walk(string d, List<string> files, List<string> folders)
        {
            if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException(Lang.T("A pasta do jogo tem um atalho para outro lugar. Mude este pela própria loja.")); folders.Add(d); foreach (string f in Directory.GetFiles(d)) { if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException(Lang.T("A pasta do jogo tem um atalho para outro lugar. Mude este pela própria loja.")); files.Add(f); } foreach (string s in Directory.GetDirectories(d)) Walk(s, files, folders);
        }
        internal static bool Used(string f) { try { using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) return false; } catch (IOException) { return true; } }
        static HashAlgorithm Sum() { return new SHA256CryptoServiceProvider(); }
        static void Rest() { if (halt) throw new OperationCanceledException(); }
        static byte[] Copy(string from, string to)
        {
            byte[] b = new byte[1 << 20]; int n; using (HashAlgorithm h = Sum()) using (FileStream i = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan)) using (FileStream o = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { while ((n = i.Read(b, 0, b.Length)) > 0) { Rest(); o.Write(b, 0, n); h.TransformBlock(b, 0, n, null, 0); Interlocked.Add(ref Done, n); } h.TransformFinalBlock(b, 0, 0); o.Flush(true); return h.Hash; }
        }
        static byte[] Look(string f) { byte[] b = new byte[1 << 20]; int n; using (HashAlgorithm h = Sum()) using (FileStream i = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan)) { while ((n = i.Read(b, 0, b.Length)) > 0) { Rest(); h.TransformBlock(b, 0, n, null, 0); Interlocked.Add(ref Done, n); } h.TransformFinalBlock(b, 0, 0); return h.Hash; } }
        static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        /// A folder of the game, and nothing else, ever: the tree is erased only from here.
        static void Erase(string d) { if (!Directory.Exists(d)) return; if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) throw new IOException(d); /* never through a link */ foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) { FileAttributes a = File.GetAttributes(f); if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, a & ~FileAttributes.ReadOnly); } Directory.Delete(d, true); }
        static void Gone(string f) { if (File.Exists(f)) File.Delete(f); }

        /// What stops it from starting. null: it can go. room: the free space and the kind of the disk.
        internal static string Why(Trip t, bool open, long size, long biggest, long free, string kind)
        {
            if (!Sane(t)) return Lang.T("Não achei a pasta da Steam nesse disco."); if (open) return Lang.T("Feche a Steam primeiro. Com ela aberta, ela escreve por cima da mudança."); return Fits(size, biggest, free, kind);
        }
        static string Fits(long size, long biggest, long free, string kind)
        {
            if (size <= 0) return Lang.T("Não achei os arquivos deste jogo."); if (free < size + Spare) return Lang.T("Falta espaço nesse disco: o jogo precisa de ") + Drawer.Size(size + Spare) + Lang.T(" e há ") + Drawer.Size(free) + "."; if (kind == "FAT32" && biggest >= Fat) return Lang.T("Esse disco está em FAT32, que não aceita arquivos de 4 GB ou mais."); return null;
        }
        /// null when the game is in the new place; otherwise what went wrong, with the old place as it was.
        public static string Go(Trip t, bool open, Func<string, long> free, Func<string, string> kind)
        {
            lock (gate) { if (Title != null) return Lang.T("Já estou mudando um jogo de disco. Espere terminar."); Title = string.IsNullOrEmpty(t.Title) ? t.App ?? "?" : t.Title; } halt = false; Done = All = 0; Phase = "look"; bool began = false; FileStream hold = null; try
            {
                hold = Hold(); if (hold == null) return Lang.T("Já estou mudando um jogo de disco. Espere terminar."); string bad = Settle(open); if (bad != null) return bad; if (!Sane(t) || !File.Exists(Card(t.From, t.App)) || !Directory.Exists(Apps(t.To))) return Lang.T("Não achei a pasta da Steam nesse disco."); string[] from = Places(t.From, t), to = Places(t.To, t); if (File.Exists(Card(t.To, t.App)) || Directory.Exists(to[0]) || Directory.Exists(to[1])) return Lang.T("Já existe uma pasta deste jogo no outro disco. Não vou escrever por cima.");
                List<string>[] files = { new List<string>(), new List<string>() }, folders = { new List<string>(), new List<string>() }; long size = 0, biggest = 0; for (int i = 0; i < 2; i++) { if (Directory.Exists(from[i])) Walk(from[i], files[i], folders[i]); foreach (string f in files[i]) { long n = new FileInfo(f).Length; size += n; biggest = Math.Max(biggest, n); if (f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Used(f)) return Lang.T("O jogo está aberto. Feche e tente de novo."); } }
                string why = Why(t, open, files[0].Count == 0 ? 0 : size, biggest, free(t.To), kind(t.To)); if (why != null) return why; All = size * 2; Write(t, "copy"); began = true; Phase = "copy"; List<KeyValuePair<string, byte[]>> sums = new List<KeyValuePair<string, byte[]>>();
                for (int i = 0; i < 2; i++) { foreach (string d in folders[i]) Directory.CreateDirectory(to[i] + Half + d.Substring(from[i].Length)); foreach (string f in files[i]) { string x = to[i] + Half + f.Substring(from[i].Length); sums.Add(new KeyValuePair<string, byte[]>(x, Copy(f, x))); File.SetLastWriteTimeUtc(x, File.GetLastWriteTimeUtc(f)); File.SetAttributes(x, File.GetAttributes(f) & (FileAttributes.Hidden | FileAttributes.ReadOnly | FileAttributes.System | FileAttributes.Archive)); } }
                Phase = "check"; foreach (KeyValuePair<string, byte[]> s in sums) if (!Same(Look(s.Key), s.Value)) throw new IOException(Lang.T("um arquivo chegou diferente no outro disco")); Rest(); if (Loads.Open && Fake == null) throw new IOException(Lang.T("a Steam foi aberta no meio"));
                Phase = "swap"; Write(t, "swap"); for (int i = 0; i < 2; i++) if (Directory.Exists(to[i] + Half)) Directory.Move(to[i] + Half, to[i]); if (File.Exists(Shop(t.From, t.App))) { Directory.CreateDirectory(Path.GetDirectoryName(Shop(t.To, t.App))); File.Copy(Shop(t.From, t.App), Shop(t.To, t.App), true); } File.Copy(Card(t.From, t.App), Card(t.To, t.App) + Half, true); File.Move(Card(t.To, t.App) + Half, Card(t.To, t.App)); File.Move(Card(t.From, t.App), Card(t.From, t.App) + Aside);
                Write(t, "clean"); began = false; Phase = "clean"; return Clean(t);
            }
            catch (OperationCanceledException) { return Undone(t, began, Lang.T("Parei. O jogo continua onde estava.")); } catch (InvalidOperationException e) { return Undone(t, began, e.Message); } catch (PathTooLongException) { return Undone(t, began, Lang.T("Há um arquivo com o caminho comprido demais. Mude este pela própria loja.")); } catch (IOException e) { return Undone(t, began, Lang.T("Não mudei, e o jogo continua onde estava: ") + e.Message.TrimEnd('.') + "."); } catch (UnauthorizedAccessException) { return Undone(t, began, Lang.T("O Windows não deixou. O jogo continua onde estava.")); }
            finally { if (hold != null) hold.Dispose(); lock (gate) { Title = null; Phase = ""; } }
        }
        /// Another window of this program may be in the middle of a copy: whoever holds this file is the one that works.
        static FileStream Hold() { try { return new FileStream(Note + ".trava", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 8, FileOptions.DeleteOnClose); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        static string Undone(Trip t, bool began, string say) { if (!began) return say; try { Undo(t); return say; } catch (IOException) { } catch (UnauthorizedAccessException) { } return say + Lang.T(" Sobrou uma cópia pela metade no outro disco, que eu apago na próxima vez."); }
        /// The old place becomes the only one again. The new folder can go because it did not exist before.
        static void Undo(Trip t) { string own = Card(t.From, t.App); if (!File.Exists(own) && File.Exists(own + Aside)) File.Move(own + Aside, own); if (!File.Exists(own)) return; Gone(Card(t.To, t.App)); Gone(Card(t.To, t.App) + Half); if (t.Step == "swap") Gone(Shop(t.To, t.App)); foreach (string d in Places(t.To, t)) { Erase(d + Half); if (t.Step == "swap") Erase(d); } Gone(Note); }
        static string Clean(Trip t)
        {
            if (!File.Exists(Card(t.To, t.App)) || !Directory.Exists(Places(t.To, t)[0])) return Lang.T("Não achei o jogo no lugar novo, então não apaguei nada do antigo."); try { foreach (string d in Places(t.From, t)) Erase(d); Gone(Shop(t.From, t.App)); Gone(Card(t.From, t.App) + Aside); Gone(Note); return null; } catch (IOException) { } catch (UnauthorizedAccessException) { } return Lang.T("O jogo já está no outro disco. Uma parte da pasta antiga está em uso, e eu apago na próxima vez.");
        }
        /// Finishes or undoes what was left in the middle. null when there is nothing in the way.
        public static string Mend(bool open) { lock (gate) { if (Title != null) return null; Title = ""; } FileStream hold = null; try { hold = Hold(); return hold == null ? null : Settle(open); } finally { if (hold != null) hold.Dispose(); lock (gate) Title = null; } }
        static string Settle(bool open) { Trip t = Read(); if (t == null) return null; if (!Sane(t)) { Gone(Note); return null; } if (open) return Lang.T("Uma mudança de disco ficou no meio. Feche a Steam para eu terminar."); if (t.Step == "clean") return Clean(t); Undo(t); return null; }
        internal static bool Left { get { return File.Exists(Note); } }
    }

    /// Downloads: the card that moves one game.
    sealed partial class Ui
    {
        Loads.Load moving; List<string> movePlaces; string moveNote;
        void Move_(StackPanel to)
        {
            if (!example && Haul.Half_ && !Haul.Busy) ThreadPool.QueueUserWorkItem(delegate { string left = null; try { left = Haul.MendOthers(Haul.Working); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (left != null) Window.Dispatcher.BeginInvoke(new Action(delegate { if (moveNote == null) moveNote = left; })); }); if (!example && Haul.Left && !Haul.Busy) { bool open = Loads.Open; if (!open) ThreadPool.QueueUserWorkItem(delegate { try { Haul.Mend(false); } catch (IOException) { } catch (UnauthorizedAccessException) { } }); else if (moveNote == null) moveNote = Lang.T("Uma mudança de disco ficou no meio. Feche a Steam para eu terminar."); }
            if (Haul.Busy)
            {
                Part_(to, Lang.T("Mudando de disco"), null, delegate(StackPanel s) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 12); if (Haul.Phase == "copy" || Haul.Phase == "check") { Button b = Act(Lang.T("Cancelar"), delegate { Haul.Stop(); }); b.Margin = new Thickness(16, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); } StackPanel p = new StackPanel(); TextBlock n = new TextBlock(); n.Text = Haul.Title; n.FontWeight = FontWeights.SemiBold; p.Children.Add(n); Meter m = new Meter(); m.Height = 6; m.Set(Haul.All <= 0 ? 0 : Math.Min(1, Haul.Done / (double)Haul.All), "Accent"); m.Margin = new Thickness(0, 9, 0, 6); p.Children.Add(m); p.Children.Add(Small(Haul.Phase == "copy" ? Lang.T("Copiando. O jogo antigo só sai depois que a cópia for conferida.") : Haul.Phase == "check" ? Lang.T("Conferindo cada arquivo da cópia.") : Haul.Phase == "look" ? Lang.T("Medindo o jogo e o espaço.") : Lang.T("Trocando de lugar."))); d.Children.Add(p); s.Children.Add(d); }); return;
            }
            if (moving == null) { if (moveNote != null) { TextBlock t = Small(moveNote); t.Margin = new Thickness(4, to.Children.Count == 0 ? 0 : 14, 0, 14); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); to.Children.Add(t); } return; }
            Loads.Load x = moving; if (x.Source != "Steam") { Ship_(to, x); return; } bool steam = !example && Loads.Open; Part_(to, Lang.T("Mudar de disco: ") + x.Name, Drawer.Size(x.Size), delegate(StackPanel s)
            {
                List<string> places = (movePlaces ?? new List<string>()).FindAll(delegate(string l) { return x.Disk == null || !l.StartsWith(x.Disk, StringComparison.OrdinalIgnoreCase); }); TextBlock t = Small(places.Count == 0 ? Lang.T("A Steam só tem pasta neste disco. Crie uma no outro, em Armazenamento da Steam, e volte aqui.") : steam ? Lang.T("Feche a Steam primeiro, ou mude pela tela de armazenamento dela.") : Lang.T("Copio, confiro arquivo por arquivo e só então apago o antigo. Se algo falhar, ele fica onde está.")); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); WrapPanel row = new WrapPanel();
                if (!steam) foreach (string l in places) { string lib = l; long[] room = example ? new long[] { 96L << 30, 476L << 30 } : Loads.Disk(l.Substring(0, 2)); if (room == null) continue; Button b = Chip(Lang.T("Para ") + l.Substring(0, 2).ToUpperInvariant() + ", " + Drawer.Size(room[0]) + Lang.T(" livres"), delegate { Carry(x, lib); }); b.IsEnabled = room[0] > x.Size + (1L << 30); if (!b.IsEnabled) b.ToolTip = Lang.T("O jogo não cabe."); row.Children.Add(b); }
                if (steam || places.Count == 0) row.Children.Add(Chip(Lang.T("Abrir o armazenamento da Steam"), delegate { if (!example) try { System.Diagnostics.Process.Start("steam://open/settings/storage"); } catch (System.ComponentModel.Win32Exception) { } })); row.Children.Add(Chip(Lang.T("Deixar onde está"), delegate { moving = null; shownLoads = null; Loads_(); })); s.Children.Add(row);
            });
        }
        Button Moves_(Loads.Load x) { Button b = Act(Lang.T("Mudar de disco"), delegate { Shift_(x); }); b.Margin = new Thickness(8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, Lang.T("Mudar de disco: ") + x.Name); return b; }
        void Shift_(Loads.Load x) { moving = x; moveNote = null; if (example || x.Source != "Steam") movePlaces = new List<string> { @"C:\Steam", @"D:\Steam" }; else { string s = Library.SteamFolder(); try { movePlaces = s == null ? new List<string>() : Installed.Libraries(s); } catch (IOException) { movePlaces = new List<string>(); } catch (UnauthorizedAccessException) { movePlaces = new List<string>(); } } shownLoads = null; Loads_(); ScrollViewer v = Get<ScrollViewer>("LoadsPage"); v.ScrollToTop(); }
        /// The games of the other stores: their folder stays as a link, so the store finds them.
        void Ship_(StackPanel to, Loads.Load x)
        {
            bool xbox = x.Source == "Xbox", busy = !example && Haul.Working(x.Source), far = !example && Haul.Target(x.Folder) != null; Part_(to, Lang.T("Mudar de disco: ") + x.Name, Drawer.Size(x.Size), delegate(StackPanel s)
            {
                TextBlock t = Small(xbox ? Lang.T("O Windows protege a pasta dos jogos do Xbox, e só ele muda estes de disco. Na lista, abra os três pontos do jogo e escolha Mover.") : busy ? Haul.Shut(x.Source) : Lang.T("Copio, confiro arquivo por arquivo e só então apago o antigo. No lugar fica uma ligação do Windows, e a loja continua achando o jogo no endereço de sempre. Se ele não abrir, traga de volta por aqui.")); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); WrapPanel row = new WrapPanel(); int fit = 0; bool usb = false;
                if (!xbox && !busy) foreach (string d in example ? new List<string> { "C:", "D:" } : Haul.Disks()) { string disk = d; if (d == x.Disk) continue; long[] room = example ? new long[] { 96L << 30, 476L << 30 } : Loads.Disk(d); if (room == null) continue; fit++; bool out_ = !example && Library.External(d); usb |= out_; Button b = Chip((far && x.Folder.StartsWith(d, StringComparison.OrdinalIgnoreCase) ? Lang.T("De volta para ") : Lang.T("Para ")) + d + ", " + Drawer.Size(room[0]) + Lang.T(" livres") + (out_ ? Lang.T(", por USB") : ""), delegate { Ship_(x, disk); }); b.IsEnabled = room[0] > x.Size + (1L << 30); if (!b.IsEnabled) b.ToolTip = Lang.T("O jogo não cabe."); row.Children.Add(b); }
                if (!xbox && !busy && fit == 0) t.Text = Lang.T("Não há outro disco neste computador."); if (usb) t.Text += Lang.T(" No disco por USB, o jogo só abre com ele ligado."); if (xbox) row.Children.Add(Chip(Lang.T("Abrir a lista do Windows"), delegate { if (!example) try { System.Diagnostics.Process.Start("ms-settings:appsfeatures"); } catch (System.ComponentModel.Win32Exception) { } })); row.Children.Add(Chip(Lang.T("Deixar onde está"), delegate { moving = null; shownLoads = null; Loads_(); })); s.Children.Add(row);
            });
        }
        void Ship_(Loads.Load x, string disk)
        {
            if (example || x.Folder == null) return; string link = x.Folder.TrimEnd('\\'); Haul.Cargo t = new Haul.Cargo { Name = x.Name, Source = x.Source, Link = link, From = Haul.Where(link), To = Haul.Goal(link, disk) }; moving = null; shownLoads = null; string mine = Folder; Thread w = new Thread(delegate() { string say; try { say = Saves.Ask(mine, x, DateTime.Now) ?? Haul.Ship(t, Haul.Working, delegate(string l) { long[] r = Loads.Disk(l.Substring(0, 2)); return r == null ? 0 : r[0]; }, delegate(string l) { try { return new DriveInfo(l.Substring(0, 2)).DriveFormat; } catch (IOException) { return ""; } }); } catch (Exception e) { say = e.Message; } Rivals.Again(); Window.Dispatcher.BeginInvoke(new Action(delegate { moveNote = say ?? t.Name + Lang.T(" agora está em ") + disk + "."; shownLoads = null; shownGames = null; searched = false; if (page == "loads") ReadLoads(); })); }); w.IsBackground = false; w.Priority = ThreadPriority.BelowNormal; w.Start(); ReadLoads();
        }
        void Carry(Loads.Load x, string lib)
        {
            if (example || x.Folder == null || x.Direct) return; Haul.Trip t = new Haul.Trip { App = x.App, Title = x.Name, Dir = Path.GetFileName(x.Folder), From = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(x.Folder))), To = lib }; moving = null; shownLoads = null; string mine = Folder; Thread w = new Thread(delegate() { string say; try { say = Saves.Ask(mine, x, DateTime.Now) ?? Haul.Go(t, Loads.Open, delegate(string l) { long[] r = Loads.Disk(l.Substring(0, 2)); return r == null ? 0 : r[0]; }, delegate(string l) { try { return new DriveInfo(l.Substring(0, 2)).DriveFormat; } catch (IOException) { return ""; } }); } catch (Exception e) { say = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { moveNote = say ?? t.Title + Lang.T(" agora está em ") + lib.Substring(0, 2).ToUpperInvariant() + "."; shownLoads = null; shownGames = null; searched = false; if (page == "loads") ReadLoads(); })); }); w.IsBackground = false; /* closing the window does not cut a copy in half */ w.Priority = ThreadPriority.BelowNormal; w.Start(); ReadLoads();
        }
    }
}
