using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Cerne
{
    /// Puts the program in a folder of the user and takes it out again. The program is one file and installs itself: nothing is
    /// downloaded and no permission is asked. Only what is listed here is ever deleted.
    public static class Install
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Listed = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Cerne"; internal static string Root = ""; // Root: another place of the registry, for the tests
        public static string Self { get { return Assembly.GetExecutingAssembly().Location; } } public static string Number(string file) { try { Version v; return System.Version.TryParse(FileVersionInfo.GetVersionInfo(file).FileVersion ?? "", out v) ? v.ToString(v.Build > 0 ? 3 : 2) : ""; } catch (IOException) { return ""; } }
        static readonly string[] Data = { "cerne.json", "cerne.json.invalido", "conversa.json", "conversas-antigas.txt", "arquivos.json", "ia.json", "rotinas.json", "partidas.json", "jogos.json", "falhas.json", "mudancas.json", "uso.json", "aprendido.json", "previsao.json", "processador-original.json", "ajustes-originais.json", "ajuste-em-uso", "erro-da-janela.txt", "erro-da-janela-visto.txt", "erro-do-agente.txt" }, DataFolders = { "historico", "testes", "copias" }, OwnFolders = { "icones", "voz" };

        /// Where it is, or null. What the list of installed programs says, and then the folder used before there was an installer.
        public static string Found()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + Listed)) { string f = k == null ? null : k.GetValue("InstallLocation") as string; if (!string.IsNullOrEmpty(f) && File.Exists(Path.Combine(f, "Cerne.exe"))) return f; }
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Cerne"); return Root == "" && File.Exists(Path.Combine(old, "Cerne.exe")) && File.Exists(Path.Combine(old, "cerne.json")) ? old : null;
        }
        public static string Usual { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Cerne"); } }
        /// A copy that never saved anything and is not the installed one was just downloaded.
        public static bool Loose(string exe, string found) { string f = Path.GetDirectoryName(exe); return !File.Exists(Path.Combine(f, "cerne.json")) && !string.Equals(f, found, StringComparison.OrdinalIgnoreCase); }
        /// Why this folder will not do, or null.
        public static string Refuse(string folder)
        {
            string f; try { f = Path.GetFullPath(folder); } catch (Exception) { return "Esse caminho não existe."; } if (f.Length < 4 || Path.GetPathRoot(f) == f) return "Escolha uma pasta, não o disco inteiro.";
            foreach (Environment.SpecialFolder s in new Environment.SpecialFolder[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }) { string p = Environment.GetFolderPath(s); if (p != "" && (f + "\\").StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase)) return "Essa pasta é protegida pelo Windows. Escolha uma pasta sua."; }
            return Directory.Exists(f) && Directory.GetFileSystemEntries(f).Length > 0 && !File.Exists(Path.Combine(f, "Cerne.exe")) && !File.Exists(Path.Combine(f, "cerne.json")) ? "Essa pasta já tem outras coisas. Escolha uma vazia." : null;
        }
        /// Asks the running copy to leave and waits. False when it is still there.
        public static bool Quit(string folder)
        {
            EventWaitHandle leave; if (Others(folder) > 0 && EventWaitHandle.TryOpenExisting("Cerne.Quit", out leave)) using (leave) leave.Set(); for (int i = 0; i < 75; i++) { if (Others(folder) == 0) return true; Thread.Sleep(200); } return false;
        }
        static int Others(string folder) { int n = 0, me = Process.GetCurrentProcess().Id; foreach (Process p in Process.GetProcessesByName("Cerne")) using (p) if (p.Id != me) { string f = ThrottleStop.PathOf(p.Id); if (f != null && string.Equals(Path.GetDirectoryName(f), folder, StringComparison.OrdinalIgnoreCase)) n++; } return n; }
        static string Print(string file) { using (SHA256 h = SHA256.Create()) using (FileStream f = File.OpenRead(file)) return BitConverter.ToString(h.ComputeHash(f)); }

        /// Copies the program and its choices. The version that was there is kept beside it with its data. Returns what went wrong, or null.
        public static string Put(string from, string folder, Action<Config> choose)
        {
            string exe = Path.Combine(folder, "Cerne.exe"); try
            {
                Directory.CreateDirectory(folder); if (File.Exists(exe) && Print(exe) != Print(from))
                {
                    string old = Path.Combine(folder, "versao-" + Number(exe)); Directory.CreateDirectory(old); File.Copy(exe, Path.Combine(old, "Cerne.exe"), true); foreach (string f in Directory.GetFiles(folder, "*.json")) File.Copy(f, Path.Combine(old, Path.GetFileName(f)), true);
                }
                if (!string.Equals(from, exe, StringComparison.OrdinalIgnoreCase)) { File.Copy(from, exe, true); if (Print(exe) != Print(from)) return "A cópia não ficou igual ao original. Tente de novo."; }
                string file = Path.Combine(folder, "cerne.json"); Config c = Config.Load(file); choose(c); c.Repair(); File.WriteAllText(file, c.Json()); return null;
            }
            catch (UnauthorizedAccessException) { return "O Windows ou o antivírus não deixou gravar em " + folder + "."; } catch (IOException e) { return "Não consegui gravar: " + e.Message; }
        }
        /// Start menu, list of programs and, when asked, the start with Windows.
        public static void Register(string folder, bool startup, bool shortcut)
        {
            string exe = Path.Combine(folder, "Cerne.exe"); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + Run)) if (startup) k.SetValue("Cerne", "\"" + exe + "\" --tray"); else k.DeleteValue("Cerne", false);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + Listed)) { k.SetValue("DisplayName", "Cerne"); k.SetValue("DisplayVersion", Number(exe)); k.SetValue("Publisher", "Nozila"); k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", folder); k.SetValue("UninstallString", "\"" + exe + "\" --uninstall"); k.SetValue("URLInfoAbout", "https://github.com/Nozila/cerne"); k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord); }
            if (shortcut) try { Icons.Point(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Cerne.lnk"), exe, "Agente, jogos e controle do computador", exe); } catch (Exception) { } // without it the program still opens from its folder
        }
        /// A copy updated by hand, or from before there was an installer, still has to be in the list of programs with the right version.
        internal static void Keep(string exe)
        {
            string folder = Path.GetDirectoryName(exe); if (!string.Equals(folder, Found(), StringComparison.OrdinalIgnoreCase)) return;
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + Listed)) if (k != null && k.GetValue("DisplayVersion") as string == Number(exe)) return; Register(folder, Startup, false); } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { } catch (IOException) { }
        }
        public static bool Startup { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + Run)) return k != null && k.GetValue("Cerne") != null; } }

        /// Takes out the files. keep: matches, conversation and settings stay for another time. The key of the AI never stays. Returns what could not be deleted.
        public static List<string> Take(string folder, bool keep)
        {
            List<string> left = new List<string>(), files = new List<string> { "Cerne.exe", "chave.dat", "chave-openrouter.dat", "chave-openai.dat", "chave-groq.dat", "chave-other.dat" }, folders = new List<string>(OwnFolders); if (!keep) { files.AddRange(Data); folders.AddRange(DataFolders); }
            foreach (string f in Directory.GetFiles(folder, "cerne-*.ico")) files.Add(Path.GetFileName(f)); if (!keep) foreach (string d in Directory.GetDirectories(folder, "versao-*")) folders.Add(Path.GetFileName(d));
            foreach (string f in files) { string p = Path.Combine(folder, f); if (File.Exists(p) && !Try(delegate { File.Delete(p); })) left.Add(f); } foreach (string d in folders) { string p = Path.Combine(folder, d); if (Directory.Exists(p) && !Try(delegate { Directory.Delete(p, true); })) left.Add(d); }
            if (Directory.GetFileSystemEntries(folder).Length == 0) Try(delegate { Directory.Delete(folder); }); return left;
        }
        static bool Try(Action a) { for (int i = 0; ; i++) try { a(); return true; } catch (IOException) { if (i == 12) return false; } catch (UnauthorizedAccessException) { if (i == 12) return false; } finally { if (i > 0) Thread.Sleep(150); } }
        public static void Unregister(string folder)
        {
            string exe = Path.Combine(folder, "Cerne.exe"); if (Root == "") try { foreach (string l in Icons.Links(exe)) File.Delete(l); } catch (Exception) { }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + Run)) { string v = k.GetValue("Cerne") as string; if (v != null && v.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0) k.DeleteValue("Cerne", false); } Registry.CurrentUser.DeleteSubKeyTree(Root + Listed, false);
        }
        /// The part with permission: its tasks and its folder in Program Files. Windows asks once. False when the user said no.
        public static bool Clean() { if (!Directory.Exists(Setup.Folder)) return true; try { using (Process p = Process.Start(new ProcessStartInfo(Self, "--clean") { Verb = "runas", UseShellExecute = true })) return p.WaitForExit(60000) && p.ExitCode == 0; } catch (System.ComponentModel.Win32Exception) { return false; } }
        /// A program cannot delete itself while it runs, so a copy in the temporary folder does it.
        public static int Remove(string[] args)
        {
            string temp = Path.Combine(Path.GetTempPath(), "cerne-remover"); if (args.Length > 1 && string.Equals(Path.GetDirectoryName(Self), temp, StringComparison.OrdinalIgnoreCase)) return File.Exists(Path.Combine(args[1], "Cerne.exe")) ? Welcome.Run(args[1], true) : 1;
            string folder = Path.GetDirectoryName(Self); try { Directory.CreateDirectory(temp); string copy = Path.Combine(temp, "Cerne.exe"); File.Copy(Self, copy, true); using (Process.Start(new ProcessStartInfo(copy, "--uninstall \"" + folder + "\"") { UseShellExecute = false })) { } return 0; } catch (IOException) { return 1; } catch (UnauthorizedAccessException) { return 1; } catch (System.ComponentModel.Win32Exception) { return 1; }
        }
    }

    /// The window that installs, updates or removes. One screen, with everything already chosen.
    sealed class Welcome
    {
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int v, int size);
        readonly Window window = new Window(); readonly ResourceDictionary look; readonly bool dark, removing, sample; readonly string found; string folder, palette = "lima", shape = "arco"; readonly Face face = new Face(); readonly HashSet<string> chosen = new HashSet<string>(); bool startup = true, keep = true, busy;
        readonly TextBlock title = new TextBlock(), text = new TextBlock(), state = new TextBlock(), place = new TextBlock(); Button go, other, change; readonly StackPanel right = new StackPanel();

        Welcome(string at, bool remove, bool light, bool shot)
        {
            removing = remove; sample = shot; found = at; dark = shot ? !light : Ui.Night; look = Ui.Styles(); Config c = found != null && !shot ? Config.Load(Path.Combine(found, "cerne.json")) : new Config(); c.Repair(); palette = c.Palette; shape = c.Shape; folder = found ?? Install.Usual; if (found != null && !shot) startup = Install.Startup; foreach (Area a in Area.All) if (c.Has(a.Id) && (a.Id != "keys" || Machine.Known || shot)) chosen.Add(a.Id);
            window.Resources = look; window.Title = removing ? "Remover o Cerne" : "Instalar o Cerne"; window.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); window.FontSize = 14; window.UseLayoutRounding = true; window.WindowStyle = WindowStyle.None; window.ResizeMode = ResizeMode.CanMinimize; window.SizeToContent = SizeToContent.Height; window.Width = 880; window.WindowStartupLocation = WindowStartupLocation.CenterScreen; window.SetResourceReference(Control.BackgroundProperty, "Body"); window.SetResourceReference(Control.ForegroundProperty, "Text");
            window.SourceInitialized += delegate { int round = 2, night = dark ? 1 : 0; IntPtr h = new WindowInteropHelper(window).Handle; DwmSetWindowAttribute(h, 33, ref round, 4); DwmSetWindowAttribute(h, 20, ref night, 4); }; window.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) window.DragMove(); }; window.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape && !busy) window.Close(); }; window.Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { if (busy) e.Cancel = true; };
            Build(); Wear(); if (shot) face.Awake = false; else window.Loaded += delegate { face.Awake = true; face.Unfold(); };
        }
        void Wear() { Skin k = Palette.Get(palette).For(dark); Ui.Wear(look, k, dark); face.Dress(Form.Get(shape), k); }
        Style S(string n) { return (Style)look[n]; }
        TextBlock Soft(string t) { TextBlock b = new TextBlock(); b.Style = S("Soft"); b.Text = t; b.TextWrapping = TextWrapping.Wrap; b.LineHeight = 18; return b; }
        Border Card(UIElement inside) { Border b = new Border(); b.Style = S("Card"); b.Padding = new Thickness(18, 6, 18, 6); b.Margin = new Thickness(0, 0, 0, 12); b.Child = inside; return b; }
        Border Rule() { Border b = new Border(); b.Style = S("Rule"); return b; }
        CheckBox Switch(string name, string about, string glyph, bool on, bool can, Action<bool> set)
        {
            CheckBox c = new CheckBox(); c.IsChecked = on; c.IsEnabled = can; c.Margin = new Thickness(0, 9, 0, 9); StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = name; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); TextBlock m = Soft(about); m.FontSize = 12.5; m.Margin = new Thickness(0, 0, 14, 0); s.Children.Add(m); DockPanel d = new DockPanel(); if (glyph != null) { TextBlock g = new TextBlock(); g.Style = S("Glyph"); g.Text = glyph; g.FontSize = 18; g.Width = 32; g.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(g, Dock.Left); d.Children.Add(g); } d.Children.Add(s); c.Content = d; AutomationProperties.SetName(c, name); c.Click += delegate { set(c.IsChecked == true); Check(); }; return c;
        }
        void Build()
        {
            Grid all = new Grid(); all.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(288) }); all.ColumnDefinitions.Add(new ColumnDefinition()); all.Margin = new Thickness(34, 34, 26, 26); DockPanel left = new DockPanel(); left.Margin = new Thickness(0, 0, 30, 0); all.Children.Add(left); StackPanel top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); left.Children.Add(top);
            face.Width = face.Height = 112; face.HorizontalAlignment = HorizontalAlignment.Left; face.Margin = new Thickness(-4, 0, 0, 20); face.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; face.Poke(); }; top.Children.Add(face); title.Style = S("Title"); title.FontSize = 28; title.TextWrapping = TextWrapping.Wrap; top.Children.Add(title); text.Style = S("Soft"); text.TextWrapping = TextWrapping.Wrap; text.LineHeight = 20; text.Margin = new Thickness(0, 8, 0, 0); top.Children.Add(text);
            string now = found == null ? "" : sample ? "3.4" : Install.Number(Path.Combine(found, "Cerne.exe")), next = Install.Number(Install.Self); double mb = new FileInfo(Install.Self).Length / 1048576.0;
            if (removing) { title.Text = "Remover o Cerne"; text.Text = "Sai de " + found + ", do menu Iniciar e da inicialização do Windows. Os ajustes que você aplicou em jogos e no driver continuam como estão."; Removing(); }
            else { bool same = now == next; title.Text = found == null ? "Instalar o Cerne" : same ? "Reinstalar o Cerne " + next : "Atualizar para o Cerne " + next; text.Text = found == null ? "Escolha do que ele vai cuidar. O que ficar desligado não aparece nem roda, e dá para mudar depois em Ajustes, Setores." : "Partidas, conversa e ajustes continuam. " + (same || now == "" ? "" : "A versão " + now + " fica guardada na mesma pasta."); Choosing(left, mb); }
            Grid.SetColumn(right, 1); all.Children.Add(right); state.Style = S("Soft"); state.TextWrapping = TextWrapping.Wrap; state.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetLiveSetting(state, AutomationLiveSetting.Polite); DockPanel foot = new DockPanel(); foot.Margin = new Thickness(0, 4, 0, 0); StackPanel push = new StackPanel(); push.Orientation = Orientation.Horizontal; DockPanel.SetDock(push, Dock.Right); foot.Children.Add(push); foot.Children.Add(state); right.Children.Add(foot);
            other = new Button(); other.Content = "Cancelar"; other.Margin = new Thickness(12, 0, 0, 0); other.Click += delegate { window.Close(); }; go = new Button(); go.Style = S("Primary"); go.Margin = new Thickness(8, 0, 0, 0); go.IsDefault = true; go.Content = removing ? "Remover" : found == null ? "Instalar" : now == next ? "Reinstalar" : "Atualizar"; go.Click += delegate { Start(); }; push.Children.Add(other); push.Children.Add(go); window.Content = all; Check();
        }
        void Choosing(DockPanel left, double mb)
        {
            StackPanel tones = new StackPanel(); tones.VerticalAlignment = VerticalAlignment.Bottom; TextBlock what = new TextBlock(); what.Text = "Cor"; what.FontWeight = FontWeights.SemiBold; what.Margin = new Thickness(0, 0, 0, 8); tones.Children.Add(what); WrapPanel dots = new WrapPanel(); tones.Children.Add(dots); List<Border> rings = new List<Border>(); Action mark = delegate { foreach (Border r in rings) if ((string)r.Tag == palette) r.SetResourceReference(Border.BorderBrushProperty, "Text"); else r.BorderBrush = Brushes.Transparent; };
            foreach (Palette p in Palette.All) { string id = p.Id; Skin k = p.For(dark); Border dot = new Border(); dot.Width = dot.Height = 24; dot.CornerRadius = new CornerRadius(12); dot.Background = new LinearGradientBrush(Face.Of(k.A1), Face.Of(k.A2), 90); Border ring = new Border(); ring.Tag = id; ring.Padding = new Thickness(3); ring.BorderThickness = new Thickness(2); ring.CornerRadius = new CornerRadius(17); ring.Child = dot; rings.Add(ring); Button b = new Button(); b.Style = S("Light"); b.Width = b.Height = 34; b.Margin = new Thickness(0, 0, 6, 0); b.Padding = new Thickness(0); ControlTemplate bare = new ControlTemplate(typeof(Button)); bare.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)); b.Template = bare; b.Cursor = Cursors.Hand; b.Content = ring; b.ToolTip = p.Name; AutomationProperties.SetName(b, "Cor " + p.Name); b.Click += delegate { palette = id; Wear(); mark(); }; dots.Children.Add(b); } mark(); left.Children.Add(tones);
            StackPanel parts = new StackPanel(); foreach (Area x in Area.All) { Area a = x; bool can = a.Id != "keys" || Machine.Known || sample; if (parts.Children.Count > 0) parts.Children.Add(Rule()); parts.Children.Add(Switch(a.Name, can ? a.About + "." : "Não encontrei um teclado compatível neste computador.", a.Glyph, chosen.Contains(a.Id), can, delegate(bool on) { if (on) chosen.Add(a.Id); else chosen.Remove(a.Id); })); } right.Children.Add(Card(parts));
            StackPanel more = new StackPanel(); more.Children.Add(Switch("Abrir com o Windows", "Fica perto do relógio, sem abrir janela.", null, startup, true, delegate(bool on) { startup = on; })); more.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); change = new Button(); change.Content = "Mudar"; change.IsEnabled = found == null; change.Click += delegate { using (System.Windows.Forms.FolderBrowserDialog f = new System.Windows.Forms.FolderBrowserDialog()) { f.Description = "Onde instalar o Cerne"; if (f.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; folder = File.Exists(Path.Combine(f.SelectedPath, "Cerne.exe")) || Path.GetFileName(f.SelectedPath).Equals("Cerne", StringComparison.OrdinalIgnoreCase) ? f.SelectedPath : Path.Combine(f.SelectedPath, "Cerne"); Check(); } }; if (found == null) { DockPanel.SetDock(change, Dock.Right); d.Children.Add(change); }
            StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = "Pasta"; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); place.Style = S("Soft"); place.FontSize = 12.5; place.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(place); d.Children.Add(s); more.Children.Add(d); right.Children.Add(Card(more)); state.Text = "Um arquivo só, de " + mb.ToString("0.0", Talk.Br) + " MB. Não baixa nada.";
        }
        void Removing()
        {
            StackPanel s = new StackPanel(); s.Children.Add(Switch("Guardar meus dados", "Partidas, conversa, ajustes e versões anteriores ficam na pasta, para o caso de você voltar.", null, keep, true, delegate(bool on) { keep = on; })); right.Children.Add(Card(s)); StackPanel l = new StackPanel(); l.Margin = new Thickness(0, 8, 0, 8); TextBlock h = new TextBlock(); h.Text = "O que sai"; h.FontWeight = FontWeights.SemiBold; l.Children.Add(h);
            foreach (string x in new string[] { "O programa, os ícones e a voz baixada.", "A chave da inteligência artificial, mesmo guardando os dados.", Directory.Exists(Setup.Folder) || sample ? "A parte com permissão, em Arquivos de Programas. O Windows pergunta uma vez." : null }) if (x != null) { TextBlock t = Soft(x); t.Margin = new Thickness(0, 6, 0, 0); l.Children.Add(t); } right.Children.Add(Card(l)); right.VerticalAlignment = VerticalAlignment.Center;
        }
        void Check() { if (go == null) return; if (removing) { go.IsEnabled = !busy; return; } place.Text = folder; place.ToolTip = folder; string no = chosen.Count == 0 ? "Escolha pelo menos um setor." : found == null ? Install.Refuse(folder) : null; go.IsEnabled = no == null && !busy; if (no != null) state.Text = no; else if (state.Text.StartsWith("Escolha") || state.Text.StartsWith("Ess")) state.Text = ""; }
        void Start()
        {
            if (sample || busy) return; busy = true; right.IsEnabled = false; face.Mood = Mood.Thinking; state.Text = removing ? "Fechando o Cerne" : "Copiando"; Thread t = new Thread(delegate() { string wrong; try { wrong = removing ? Out() : In(); } catch (Exception e) { wrong = "Algo deu errado: " + e.Message; } window.Dispatcher.BeginInvoke(new Action(delegate { Finish(wrong); })); }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        string In()
        {
            if (!Install.Quit(folder)) return "O Cerne ainda está aberto. Feche pelo ícone perto do relógio e tente de novo."; string wrong = Install.Put(Install.Self, folder, delegate(Config c) { c.Areas = chosen.Count == Area.All.Length ? null : new List<string>(chosen); c.Palette = palette; c.Shape = shape; }); if (wrong != null) return wrong; Install.Register(folder, startup, true); using (Process.Start(new ProcessStartInfo(Path.Combine(folder, "Cerne.exe")) { UseShellExecute = false, WorkingDirectory = folder })) { } return null;
        }
        string Out() { if (!Install.Quit(folder)) return "O Cerne ainda está aberto. Feche pelo ícone perto do relógio e tente de novo."; bool clean = Install.Clean(); Install.Unregister(folder); List<string> left = Install.Take(folder, keep); return left.Count > 0 ? "Não consegui apagar: " + string.Join(", ", left.ToArray()) + "." : clean ? null : "Saiu, menos a parte em Arquivos de Programas, porque o Windows não teve permissão. Apague a pasta " + Setup.Folder + " quando quiser."; }
        void Finish(string wrong)
        {
            busy = false; right.IsEnabled = true; if (wrong != null) { face.Mood = Mood.Hurt; state.Text = wrong; go.Content = "Tentar de novo"; if (removing && !File.Exists(Path.Combine(folder, "Cerne.exe"))) { go.Visibility = Visibility.Collapsed; other.Content = "Fechar"; } Check(); return; }
            face.Mood = Mood.Happy; if (!removing) { window.Close(); return; } title.Text = "Cerne removido"; text.Text = keep ? "Seus dados continuam em " + folder + "." : "Não ficou nada dele nesta conta."; right.Children.RemoveRange(0, right.Children.Count - 1); state.Text = ""; go.Visibility = Visibility.Collapsed; other.Content = "Fechar";
        }
        public static int Run(string at, bool remove) { Application a = new Application(); Welcome w = new Welcome(at, remove, false, false); a.Run(w.window); return 0; }
        /// A picture of the window, for checking. what: "update" or "remove", and "light".
        internal static FrameworkElement Shot(List<string> what) { Welcome w = new Welcome(what.Contains("update") || what.Contains("remove") ? @"C:\Users\Ana\Cerne" : null, what.Contains("remove"), what.Contains("light"), true); if (what.Contains("remove") == false && !what.Contains("update")) { w.folder = @"C:\Users\Ana\AppData\Local\Programs\Cerne"; w.place.Text = w.folder; } FrameworkElement e = (FrameworkElement)w.window.Content; w.window.Content = null; Border b = new Border(); b.Resources = w.look; b.Width = 880; b.Child = e; b.SetResourceReference(Border.BackgroundProperty, "Body"); System.Windows.Documents.TextElement.SetFontFamily(b, w.window.FontFamily); System.Windows.Documents.TextElement.SetFontSize(b, 14); b.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Text"); return b; }
    }
}
