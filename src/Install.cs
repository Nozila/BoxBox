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

namespace BoxBox
{
    /// Puts the program in a folder of the user and takes it out again. The program is one file and installs itself: nothing is
    /// downloaded and no permission is asked. Only what is listed here is ever deleted.
    public static class Install
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Listed = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\BoxBox"; public const string Name = "Box Box"; internal static string Root = ""; // Root: another place of the registry, for the tests
        public static string Self { get { return Assembly.GetExecutingAssembly().Location; } } public static string Number(string file) { try { Version v; return System.Version.TryParse(FileVersionInfo.GetVersionInfo(file).FileVersion ?? "", out v) ? v.ToString(v.Build > 0 ? 3 : 2) : ""; } catch (IOException) { return ""; } }
        static readonly string[] Data = { "boxbox.json", "boxbox.json.invalido", "boxbox.json.copia", "energia-original.json", "placa-original.json", "conversa.json", "conversa.json.copia", "conversa.json.invalido", "registros.json.copia", "conversas-antigas.txt", "arquivos.json", "ia.json", "email.json", "chave-email.dat", "casa.json", "chave-casa.dat", "rede.json", "cameras.json", "chave-cameras.dat", "ocorrencias.json", "tvs.json", "chave-tvs.dat", "chave-roteador.dat", "chave-hue.dat", "driver-visto.txt", "tela-antes.json", "atualizacao.json", "rotinas.json", "partidas.json", "jogos.json", "falhas.json", "mudancas.json", "registros.json", "programas.json", "provas.json", "uso.json", "aprendido.json", "previsao.json", "rastro.txt", "vivo.txt", "termostato.json", "avisos.json", "consumo.json", "conexoes.dat", "canais.dat", "minha-voz.dat", "spotify.dat", "comandos.txt", "gratis.json", "desejos.json", "amigos.json", "salvos-lista.yaml", "steam-direto.json", "mudanca.json", "mudanca-loja.json", "mudados.json", "jogadas.json", "processador-original.json", "ajustes-originais.json", "ajuste-em-uso", "erro-da-janela.txt", "erro-da-janela-visto.txt", "erro-do-agente.txt" }, DataFolders = { "historico", "testes", "copias", "ocorrencias" }, OwnFolders = { "icones", "fichas", "steamcmd", "voz", "whatsapp", "motor-ia", "motor-ia-nvidia", "motor-desenho", "motor-desenho-nvidia", "modelos", "atualizacao" };

        /// Where it is, or null: what the list of installed programs says, and then where it was with the name it had before.
        public static string Found()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + Listed)) { string f = k == null ? null : k.GetValue("InstallLocation") as string; if (!string.IsNullOrEmpty(f) && File.Exists(Path.Combine(f, "BoxBox.exe"))) return f; }
            return Before.Found(Root);
        }
        public static string Usual { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\BoxBox"); } }
        /// A copy that never saved anything and is not the installed one was just downloaded.
        public static bool Loose(string exe, string found) { string f = Path.GetDirectoryName(exe); return !File.Exists(Path.Combine(f, "boxbox.json")) && !Before.Has(f) && !string.Equals(f, found, StringComparison.OrdinalIgnoreCase); }
        /// Why this folder will not do, or null.
        public static string Refuse(string folder)
        {
            string f; try { f = Path.GetFullPath(folder); } catch (Exception) { return Lang.T("Esse caminho não existe."); } if (f.Length < 4 || Path.GetPathRoot(f) == f) return Lang.T("Escolha uma pasta, não o disco inteiro.");
            foreach (Environment.SpecialFolder s in new Environment.SpecialFolder[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }) { string p = Environment.GetFolderPath(s); if (p != "" && (f + "\\").StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase)) return Lang.T("Essa pasta é protegida pelo Windows. Escolha uma pasta sua."); }
            return Directory.Exists(f) && Directory.GetFileSystemEntries(f).Length > 0 && !File.Exists(Path.Combine(f, "BoxBox.exe")) && !File.Exists(Path.Combine(f, "boxbox.json")) && !Before.Has(f) ? Lang.T("Essa pasta já tem outras coisas. Escolha uma vazia.") : null;
        }
        /// Asks the running copy to leave and waits. False when it is still there.
        public static bool Quit(string folder)
        {
            EventWaitHandle leave; if (Others(folder) > 0) Before.Quit(); if (Others(folder) > 0 && EventWaitHandle.TryOpenExisting("BoxBox.Quit", out leave)) using (leave) leave.Set(); for (int i = 0; i < 75; i++) { if (Others(folder) == 0) return true; Thread.Sleep(200); } return false;
        }
        static int Others(string folder) { int n = 0, me = Process.GetCurrentProcess().Id; foreach (string name in new string[] { "BoxBox", Before.Name }) foreach (Process p in Process.GetProcessesByName(name)) using (p) if (p.Id != me) { string f = ThrottleStop.PathOf(p.Id); if (f != null && string.Equals(Path.GetDirectoryName(f), folder, StringComparison.OrdinalIgnoreCase)) n++; } return n; }
        static string Print(string file) { using (SHA256 h = SHA256.Create()) using (FileStream f = File.OpenRead(file)) return BitConverter.ToString(h.ComputeHash(f)); }

        /// Right after the program closes, an antivirus or a part of it that is still ending can hold the file for some seconds. That is not a reason to give up: it tries again for a while.
        internal static void Over(string from, string to, int patience) { for (Stopwatch t = Stopwatch.StartNew(); ; Thread.Sleep(250)) try { File.Copy(from, to, true); return; } catch (IOException) { if (t.ElapsedMilliseconds > patience || !File.Exists(from)) throw; } }
        /// Copies the program and its choices. The version that was there is kept beside it with its data. Returns what went wrong, or null.
        public static string Put(string from, string folder, Action<Config> choose)
        {
            string exe = Path.Combine(folder, "BoxBox.exe"); try
            {
                Directory.CreateDirectory(folder); if (File.Exists(exe) && Print(exe) != Print(from))
                {
                    string old = Path.Combine(folder, "versao-" + Number(exe)); Directory.CreateDirectory(old); File.Copy(exe, Path.Combine(old, "BoxBox.exe"), true); foreach (string f in Directory.GetFiles(folder, "*.json")) File.Copy(f, Path.Combine(old, Path.GetFileName(f)), true);
                }
                if (!string.Equals(from, exe, StringComparison.OrdinalIgnoreCase)) { Over(from, exe, 10000); if (Print(exe) != Print(from)) return Lang.T("A cópia não ficou igual ao original. Tente de novo."); }
                string file = Path.Combine(folder, "boxbox.json"); Config c = Config.Load(file); choose(c); c.Repair(); if (!Store.Write(file, c.Json(), true)) return Lang.T("Não consegui gravar: ") + file; return null;
            }
            catch (UnauthorizedAccessException) { return Lang.T("O Windows ou o antivírus não deixou gravar em ") + folder + "."; } catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; }
        }
        /// Start menu, list of programs and, when asked, the start with Windows.
        public static void Register(string folder, bool startup, bool shortcut)
        {
            string exe = Path.Combine(folder, "BoxBox.exe"); Before.Unregister(Root, exe); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + Run)) if (startup) k.SetValue("BoxBox", "\"" + exe + "\" --tray"); else k.DeleteValue("BoxBox", false);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + Listed)) { k.SetValue("DisplayName", Name); k.SetValue("DisplayVersion", Number(exe)); k.SetValue("Publisher", "Nozila"); k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", folder); k.SetValue("UninstallString", "\"" + exe + "\" --uninstall"); k.SetValue("URLInfoAbout", "https://github.com/Nozila/BoxBox"); k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord); }
            string menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs); if (shortcut) try { Icons.Point(Path.Combine(menu, Name + ".lnk"), exe, Lang.T("Agente, jogos e controle do computador"), exe); } catch (Exception) { } // without it the program still opens from its folder
        }
        /// A copy updated by hand, or from before there was an installer, still has to be in the list of programs with the right version.
        internal static void Keep(string exe)
        {
            string folder = Path.GetDirectoryName(exe); string found = Found(); if (found == null ? !Before.Left(Root) : !string.Equals(folder, found, StringComparison.OrdinalIgnoreCase)) return;
            try { if (Before.Left(Root)) { Register(folder, Startup, true); return; } using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + Listed)) if (k != null && k.GetValue("DisplayVersion") as string == Number(exe) && k.GetValue("DisplayName") as string == Name) return; Register(folder, Startup, false); } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { } catch (IOException) { }
        }
        public static bool Startup { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root + Run)) return k != null && k.GetValue("BoxBox") != null || Before.Startup(Root); } }

        /// Takes out the files. keep: matches, conversation and settings stay for another time. The key of the AI never stays. Returns what could not be deleted.
        public static List<string> Take(string folder, bool keep)
        {
            List<string> left = new List<string>(), files = new List<string> { "BoxBox.exe", "chave.dat", "chave-openrouter.dat", "chave-openai.dat", "chave-groq.dat", "chave-opencode.dat", "chave-opencode-go.dat", "chave-other.dat", "chave-email.dat", "chave-casa.dat", "chave-cameras.dat", "chave-tvs.dat", "chave-roteador.dat", "chave-hue.dat" }, folders = new List<string>(OwnFolders); if (!keep) { files.AddRange(Data); folders.AddRange(DataFolders); }
            foreach (string f in Directory.GetFiles(folder, "boxbox-*.ico")) files.Add(Path.GetFileName(f)); if (!keep) foreach (string d in Directory.GetDirectories(folder, "versao-*")) folders.Add(Path.GetFileName(d));
            foreach (string f in files) { string p = Path.Combine(folder, f); if (File.Exists(p) && !Try(delegate { File.Delete(p); })) left.Add(f); } foreach (string d in folders) { string p = Path.Combine(folder, d); if (Directory.Exists(p) && !Try(delegate { Directory.Delete(p, true); })) left.Add(d); }
            if (Directory.GetFileSystemEntries(folder).Length == 0) Try(delegate { Directory.Delete(folder); }); return left;
        }
        static bool Try(Action a) { for (int i = 0; ; i++) try { a(); return true; } catch (IOException) { if (i == 12) return false; } catch (UnauthorizedAccessException) { if (i == 12) return false; } finally { if (i > 0) Thread.Sleep(150); } }
        public static void Unregister(string folder)
        {
            string exe = Path.Combine(folder, "BoxBox.exe"); Before.Unregister(Root, exe); if (Root == "") try { foreach (string l in Icons.Links(exe)) File.Delete(l); } catch (Exception) { }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + Run)) { string v = k.GetValue("BoxBox") as string; if (v != null && v.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0) k.DeleteValue("BoxBox", false); } Registry.CurrentUser.DeleteSubKeyTree(Root + Listed, false);
        }
        /// The part with permission: its tasks and its folder in Program Files. Windows asks once. False when the user said no.
        public static bool Clean() { if (!Directory.Exists(Setup.New) && !Directory.Exists(Before.Folder)) return true; try { using (Process p = Process.Start(new ProcessStartInfo(Self, "--clean") { Verb = "runas", UseShellExecute = true })) return p.WaitForExit(60000) && p.ExitCode == 0; } catch (System.ComponentModel.Win32Exception) { return false; } }
        /// A program cannot delete itself while it runs, so a copy in the temporary folder does it.
        public static int Remove(string[] args)
        {
            string temp = Path.Combine(Path.GetTempPath(), "boxbox-remover"); if (args.Length > 1 && string.Equals(Path.GetDirectoryName(Self), temp, StringComparison.OrdinalIgnoreCase)) return File.Exists(Path.Combine(args[1], "BoxBox.exe")) ? Welcome.Run(args[1], true) : 1;
            string folder = Path.GetDirectoryName(Self); try { Directory.CreateDirectory(temp); string copy = Path.Combine(temp, "BoxBox.exe"); File.Copy(Self, copy, true); using (Process.Start(new ProcessStartInfo(copy, "--uninstall \"" + folder + "\"") { UseShellExecute = false })) { } return 0; } catch (IOException) { return 1; } catch (UnauthorizedAccessException) { return 1; } catch (System.ComponentModel.Win32Exception) { return 1; }
        }
    }

    /// The window that installs, updates or removes. One screen, with everything already chosen.
    sealed class Welcome
    {
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int v, int size);
        readonly Window window = new Window(); readonly ResourceDictionary look; readonly bool dark, removing, sample; readonly string found; string folder, palette = "", shape = ""; readonly Face face = new Face(); readonly HashSet<string> chosen = new HashSet<string>(); bool startup = true, keep = true, busy, old;
        readonly TextBlock title = new TextBlock(), text = new TextBlock(), state = new TextBlock(), place = new TextBlock(); Button go, other, change; readonly StackPanel right = new StackPanel();

        internal static string Tongue; // chosen here, null when it is the one of Windows
        Welcome(string at, bool remove, bool light, bool shot)
        {
            removing = remove; sample = shot; found = at; dark = shot ? !light : Ui.Night; look = Ui.Styles(); Config c = found != null && !shot ? Config.Load(Path.Combine(found, "boxbox.json")) : new Config(); c.Repair(); palette = c.Palette; shape = c.Shape; if (found != null && Before.Has(found) && !File.Exists(Path.Combine(found, "boxbox.json"))) { c = Before.Read(found); palette = c.Palette; shape = c.Shape; old = true; } folder = found == null ? Install.Usual : old ? Before.Place(found) : found; if (found != null && !shot) startup = Install.Startup; foreach (Area a in Area.All) if (c.Has(a.Id) && (a.Id != "keys" || Machine.Known || shot)) chosen.Add(a.Id);
            window.Resources = look; window.Title = removing ? Lang.T("Remover o Box Box") : Lang.T("Instalar o Box Box"); window.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); window.FontSize = 14; window.UseLayoutRounding = true; window.WindowStyle = WindowStyle.None; window.ResizeMode = ResizeMode.CanMinimize; window.SizeToContent = SizeToContent.Height; window.Width = 880; window.WindowStartupLocation = WindowStartupLocation.CenterScreen; window.SetResourceReference(Control.BackgroundProperty, "Body"); window.SetResourceReference(Control.ForegroundProperty, "Text");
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
            face.Width = face.Height = removing ? 112 : 204; face.HorizontalAlignment = HorizontalAlignment.Left; face.Margin = new Thickness(-4, 0, 0, 20); face.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; face.Poke(); }; top.Children.Add(face); title.Style = S("Title"); title.FontSize = 28; title.TextWrapping = TextWrapping.Wrap; top.Children.Add(title); text.Style = S("Soft"); text.TextWrapping = TextWrapping.Wrap; text.LineHeight = 20; text.Margin = new Thickness(0, 8, 0, 0); top.Children.Add(text);
            string now = found == null ? "" : sample ? "3.4" : Install.Number(Path.Combine(found, old ? Before.File_ : "BoxBox.exe")), next = Install.Number(Install.Self); double mb = new FileInfo(Install.Self).Length / 1048576.0;
            if (removing) { title.Text = Lang.T("Remover o Box Box"); text.Text = Lang.T("Sai de ") + found + Lang.T(", do menu Iniciar e da inicialização do Windows. Os ajustes que você aplicou em jogos e no driver continuam como estão."); Removing(); }
            else { bool same = now == next; title.Text = found == null ? Lang.T("Instalar o Box Box") : same ? Lang.T("Reinstalar o Box Box ") + next : Lang.T("Atualizar para o Box Box ") + next; title.Text = title.Text.Replace("Box Box", "Box\u00A0Box").Replace("Box " + next, "Box\u00A0" + next); /* the name and its number never part */ text.Text = found == null ? Lang.T("Escolha do que ele vai cuidar. O que ficar desligado não aparece nem roda, e dá para mudar depois em Ajustes, Setores.") : Lang.T("Partidas, conversa e ajustes continuam. ") + (same || now == "" ? "" : Lang.T("A versão ") + now + Lang.T(" fica guardada na mesma pasta.")); Choosing(mb); }
            Grid.SetColumn(right, 1); all.Children.Add(right); state.Style = S("Soft"); state.TextWrapping = TextWrapping.Wrap; state.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetLiveSetting(state, AutomationLiveSetting.Polite); DockPanel foot = new DockPanel(); foot.Margin = new Thickness(0, 4, 0, 0); StackPanel push = new StackPanel(); push.Orientation = Orientation.Horizontal; DockPanel.SetDock(push, Dock.Right); foot.Children.Add(push); foot.Children.Add(state); right.Children.Add(foot);
            other = new Button(); other.Content = Lang.T("Cancelar"); other.Margin = new Thickness(12, 0, 0, 0); other.Click += delegate { window.Close(); }; go = new Button(); go.Style = S("Primary"); go.Margin = new Thickness(8, 0, 0, 0); go.IsDefault = true; go.Content = removing ? Lang.T("Remover") : found == null ? Lang.T("Instalar") : now == next ? Lang.T("Reinstalar") : Lang.T("Atualizar"); go.Click += delegate { Start(); }; push.Children.Add(other); push.Children.Add(go); window.Content = all; Check();
        }
        void Choosing(double mb)
        {
            StackPanel parts = new StackPanel(); foreach (Area x in Area.All) { Area a = x; bool can = a.Id != "keys" || Machine.Known || sample; if (parts.Children.Count > 0) parts.Children.Add(Rule()); parts.Children.Add(Switch(a.Name, can ? a.About + "." : Lang.T("Não encontrei um teclado compatível neste computador."), a.Glyph, chosen.Contains(a.Id), can, delegate(bool on) { if (on) chosen.Add(a.Id); else chosen.Remove(a.Id); })); } right.Children.Add(Card(parts));
            StackPanel more = new StackPanel(); more.Children.Add(Switch(Lang.T("Abrir com o Windows"), Lang.T("Fica perto do relógio, sem abrir janela."), null, startup, true, delegate(bool on) { startup = on; })); more.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); change = new Button(); change.Content = Lang.T("Mudar"); change.VerticalAlignment = VerticalAlignment.Center; change.IsEnabled = found == null; change.Click += delegate { using (System.Windows.Forms.FolderBrowserDialog f = new System.Windows.Forms.FolderBrowserDialog()) { f.Description = Lang.T("Onde instalar o Box Box"); if (f.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; folder = File.Exists(Path.Combine(f.SelectedPath, "BoxBox.exe")) || Path.GetFileName(f.SelectedPath).Equals("BoxBox", StringComparison.OrdinalIgnoreCase) ? f.SelectedPath : Path.Combine(f.SelectedPath, "BoxBox"); Check(); } }; if (found == null) { DockPanel.SetDock(change, Dock.Right); d.Children.Add(change); }
            StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = Lang.T("Pasta"); n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); place.Style = S("Soft"); place.FontSize = 12.5; place.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(place); d.Children.Add(s); more.Children.Add(d); more.Children.Add(Rule()); DockPanel t = new DockPanel(); t.Margin = new Thickness(0, 9, 0, 9); Button flip = new Button(); flip.Content = Lang.En ? "Português" : "English"; flip.VerticalAlignment = VerticalAlignment.Center; flip.Click += delegate { if (sample || busy) return; try { using (Process.Start(new ProcessStartInfo(Install.Self, "--install " + (Lang.En ? "pt" : "en")) { UseShellExecute = false })) { } window.Close(); } catch (System.ComponentModel.Win32Exception) { } }; DockPanel.SetDock(flip, Dock.Right); t.Children.Add(flip); StackPanel q = new StackPanel(); TextBlock k = new TextBlock(); k.Text = Lang.T("Idioma"); k.FontWeight = FontWeights.SemiBold; q.Children.Add(k); TextBlock z = Soft(Lang.En ? "English" : "Português"); z.FontSize = 12.5; q.Children.Add(z); t.Children.Add(q); more.Children.Add(t); right.Children.Add(Card(more)); state.Text = Lang.T("Um arquivo só, de ") + mb.ToString("0.0", Talk.Br) + Lang.T(" MB. Não baixa nada.");
        }
        void Removing()
        {
            StackPanel s = new StackPanel(); s.Children.Add(Switch(Lang.T("Guardar meus dados"), Lang.T("Partidas, conversa, ajustes e versões anteriores ficam na pasta, para o caso de você voltar."), null, keep, true, delegate(bool on) { keep = on; })); right.Children.Add(Card(s)); StackPanel l = new StackPanel(); l.Margin = new Thickness(0, 8, 0, 8); TextBlock h = new TextBlock(); h.Text = Lang.T("O que sai"); h.FontWeight = FontWeights.SemiBold; l.Children.Add(h);
            foreach (string x in new string[] { Lang.T("O programa, os ícones e a voz baixada."), Lang.T("A chave da inteligência artificial, mesmo guardando os dados."), Directory.Exists(Setup.Folder) || sample ? Lang.T("A parte com permissão, em Arquivos de Programas. O Windows pergunta uma vez.") : null }) if (x != null) { TextBlock t = Soft(x); t.Margin = new Thickness(0, 6, 0, 0); l.Children.Add(t); } right.Children.Add(Card(l)); right.VerticalAlignment = VerticalAlignment.Center;
        }
        void Check() { if (go == null) return; if (removing) { go.IsEnabled = !busy; return; } place.Text = folder; place.ToolTip = folder; string no = chosen.Count == 0 ? Lang.T("Escolha pelo menos um setor.") : found == null ? Install.Refuse(folder) : null; go.IsEnabled = no == null && !busy; if (no != null) state.Text = no; else if (state.Text.StartsWith(Lang.T("Escolha")) || state.Text.StartsWith(Lang.T("Ess"))) state.Text = ""; }
        void Start()
        {
            if (sample || busy) return; busy = true; right.IsEnabled = false; face.Mood = Mood.Thinking; state.Text = removing ? Lang.T("Fechando o Box Box") : Lang.T("Copiando"); Thread t = new Thread(delegate() { string wrong; try { wrong = removing ? Out() : In(); } catch (Exception e) { wrong = Lang.T("Algo deu errado: ") + e.Message; } window.Dispatcher.BeginInvoke(new Action(delegate { Finish(wrong); })); }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        string In()
        {
            if (!Install.Quit(found ?? folder)) return Lang.T("O Box Box ainda está aberto. Feche pelo ícone perto do relógio e tente de novo."); if (old) { folder = Before.Move(found); old = false; } string wrong = Install.Put(Install.Self, folder, delegate(Config c) { c.Areas = chosen.Count == Area.All.Length ? null : new List<string>(chosen); c.Palette = palette; c.Shape = shape; if (Tongue != null) c.Language = Tongue; else if (found == null) c.Language = "auto"; }); if (wrong != null) return wrong; Install.Register(folder, startup, true); using (Process.Start(new ProcessStartInfo(Path.Combine(folder, "BoxBox.exe")) { UseShellExecute = false, WorkingDirectory = folder })) { } return null;
        }
        string Out() { if (!Install.Quit(folder)) return Lang.T("O Box Box ainda está aberto. Feche pelo ícone perto do relógio e tente de novo."); bool clean = Install.Clean(); Install.Unregister(folder); List<string> left = Install.Take(folder, keep); return left.Count > 0 ? Lang.T("Não consegui apagar: ") + string.Join(", ", left.ToArray()) + "." : clean ? null : Lang.T("Saiu, menos a parte em Arquivos de Programas, porque o Windows não teve permissão. Apague a pasta ") + Setup.Folder + Lang.T(" quando quiser."); }
        void Finish(string wrong)
        {
            busy = false; right.IsEnabled = true; if (wrong != null) { face.Mood = Mood.Hurt; state.Text = wrong; go.Content = Lang.T("Tentar de novo"); if (removing && !File.Exists(Path.Combine(folder, "BoxBox.exe"))) { go.Visibility = Visibility.Collapsed; other.Content = Lang.T("Fechar"); } Check(); return; }
            face.Mood = Mood.Happy; if (!removing) { window.Close(); return; } title.Text = Lang.T("Box Box removido"); text.Text = keep ? Lang.T("Seus dados continuam em ") + folder + "." : Lang.T("Não ficou nada dele nesta conta."); right.Children.RemoveRange(0, right.Children.Count - 1); state.Text = ""; go.Visibility = Visibility.Collapsed; other.Content = Lang.T("Fechar");
        }
        public static int Run(string at, bool remove) { Application a = new Application(); Welcome w = new Welcome(at, remove, false, false); a.Run(w.window); return 0; }
        /// A picture of the window, for checking. what: "update" or "remove", and "light".
        internal static FrameworkElement Shot(List<string> what) { Welcome w = new Welcome(what.Contains("update") || what.Contains("remove") ? @"C:\Users\Ana\BoxBox" : null, what.Contains("remove"), what.Contains("light"), true); if (what.Contains("remove") == false && !what.Contains("update")) { w.folder = @"C:\Users\Ana\AppData\Local\Programs\BoxBox"; w.place.Text = w.folder; } FrameworkElement e = (FrameworkElement)w.window.Content; w.window.Content = null; Border b = new Border(); b.Resources = w.look; b.Width = 880; b.Child = e; b.SetResourceReference(Border.BackgroundProperty, "Body"); System.Windows.Documents.TextElement.SetFontFamily(b, w.window.FontFamily); System.Windows.Documents.TextElement.SetFontSize(b, 14); b.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Text"); return b; }
    }
}
