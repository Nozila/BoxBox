using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace BoxBox
{
    /// One program that opens together with Windows. Admin: it is for all the people of this computer, and only an administrator changes it.
    public sealed class Start { public string Name, Where, Path, Title /* the name inside the program, which is the one Windows shows; null when it has none */; public bool On, Admin, App; }

    /// The same list the Task Manager shows, from the places Windows itself reads: the two registries, the two folders and the apps
    /// of the store. Turning one off writes the same mark Windows writes; nothing is deleted, and turning it on again brings it back.
    public static class Starts
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Run32 = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", Said = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\", Apps_ = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";
        /// Without a mark it is on. The first byte even is on, odd is off.
        internal static bool Marked(object v) { byte[] b = v as byte[]; return b == null || b.Length == 0 || (b[0] & 1) == 0; }
        internal static byte[] Mark(bool on, DateTime now) { byte[] b = new byte[12]; b[0] = (byte)(on ? 2 : 3); if (!on) BitConverter.GetBytes(now.ToFileTimeUtc()).CopyTo(b, 4); return b; }
        static object Value(RegistryKey root, string path, string name) { using (RegistryKey k = root.OpenSubKey(path)) return k == null ? null : k.GetValue(name); }
        static bool Try(Action a) { try { a(); return true; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { } return false; }
        /// lost: which of the places Windows did not let me read, in words; null when all of them were read. An empty list with it is not "none".
        public static List<Start> All(out string lost) { return All(Registry.CurrentUser, Registry.LocalMachine, Environment.GetFolderPath(Environment.SpecialFolder.Startup), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), out lost); }
        internal static List<Start> All(RegistryKey mine, RegistryKey all, string folder, string shared) { string lost; return All(mine, all, folder, shared, out lost); }
        internal static List<Start> All(RegistryKey mine, RegistryKey all, string folder, string shared, out string lost)
        {
            List<string> shut = new List<string>(); Action<string> miss = delegate(string part) { if (!shut.Contains(part)) shut.Add(part); }; List<Start> l = new List<Start>(); foreach (string[] w in new string[][] { new string[] { Run, "Run" }, new string[] { Run32, "Run32" } }) foreach (RegistryKey root in new RegistryKey[] { mine, all }) { RegistryKey r = root; string[] at = w; if (!Try(delegate { using (RegistryKey k = r.OpenSubKey(at[0])) { if (k == null) return; foreach (string v in k.GetValueNames()) { string cmd = k.GetValue(v) as string; if (string.IsNullOrEmpty(v) || string.IsNullOrEmpty(cmd)) continue; l.Add(new Start { Name = v, Where = at[1], Path = cmd, Admin = r == all, On = Marked(Value(r, Said + at[1], v)), Title = Named(cmd) }); } } })) miss(Lang.T("o Registro")); }
            foreach (string f in new string[] { folder, shared }) { string at = f; if (!Try(delegate { if (string.IsNullOrEmpty(at) || !Directory.Exists(at)) return; foreach (string p in Directory.GetFiles(at)) { string n = System.IO.Path.GetFileName(p); if (n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue; l.Add(new Start { Name = n, Where = "StartupFolder", Path = p, Admin = at == shared, On = Marked(Value(at == shared ? all : mine, Said + "StartupFolder", n)) }); } })) miss(Lang.T("a pasta Inicializar")); }
            if (!Try(delegate { using (RegistryKey k = mine.OpenSubKey(Apps_)) { if (k == null) return; foreach (string p in k.GetSubKeyNames()) { string pack = p; if (!Try(delegate { using (RegistryKey a = k.OpenSubKey(pack)) if (a != null) foreach (string t in a.GetSubKeyNames()) using (RegistryKey s = a.OpenSubKey(t)) { object v = s == null ? null : s.GetValue("State"); if (!(v is int) || s.GetValue("UserEnabledStartupOnce") == null && (int)v == 0) continue; /* 1 is the person having turned it off, and only what is in the list of Windows can be turned off */ string n = pack.Split('_')[0]; n = n.Substring(n.LastIndexOf('.') + 1); l.Add(new Start { Name = n, Where = Apps_ + "\\" + pack + "\\" + t, App = true, On = (int)v == 2 || (int)v == 4, Admin = (int)v > 2 }); } })) miss(Lang.T("os aplicativos da loja")); } } })) miss(Lang.T("os aplicativos da loja"));
            l.Sort(delegate(Start a, Start b) { return a.On != b.On ? b.On.CompareTo(a.On) : string.Compare(Shown(a), Shown(b), StringComparison.CurrentCultureIgnoreCase); }); lost = shut.Count == 0 ? null : Lang.T("O Windows não me deixou ler ") + Talk.List(shut) + "."; return l;
        }
        /// The file a command opens, without what is said to it.
        internal static string File_(string command) { string s = Environment.ExpandEnvironmentVariables(command ?? "").Trim(); if (s.StartsWith("\"")) { int end = s.IndexOf('"', 1); return end > 1 ? s.Substring(1, end - 1) : null; } System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s, @"^(.+?\.exe)(?=\s|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null; }
        /// "RtkAudUService" is what the registry says. Windows shows the name that is written inside the program, and so does this list.
        /// "Universal Updater Agent" says what it does and not whose it is. When every word of the name is one of those, the folder of the program comes along.
        const string Bare = " universal updater update updates agent service services helper launcher tray background client module application app host assistant startup start notification icon software program setup manager auto automatic the for and of windows system user session process component runtime task monitor loader ", Rooms = " x64 x86 bin app apps application current resources win64 win32 release program files (x86) system32 syswow64 windows programs local roaming appdata common ";
        internal static string Whose(string say, string file)
        {
            foreach (string w in System.Text.RegularExpressions.Regex.Split(say.ToLowerInvariant(), @"[^\p{L}\p{N}]+")) if (w != "" && Bare.IndexOf(" " + w + " ", StringComparison.Ordinal) < 0) return say; string[] at = file.Split('\\');
            for (int i = at.Length - 2; i > 0; i--) { string d = at[i].Trim(); if (d == "" || System.Text.RegularExpressions.Regex.IsMatch(d, @"^(app-)?v?\d[\d._-]*$")) continue; if (d.StartsWith("Program Files", StringComparison.OrdinalIgnoreCase) || d.Equals("Users", StringComparison.OrdinalIgnoreCase) || d.Equals("Windows", StringComparison.OrdinalIgnoreCase) || d.Equals("AppData", StringComparison.OrdinalIgnoreCase)) return say; if (Rooms.IndexOf(" " + d.ToLowerInvariant() + " ", StringComparison.Ordinal) >= 0) continue; return say + " (" + d + ")"; } return say;
        }
        static string Named(string command) { string name = null; Try(delegate { string f = File_(command); if (f == null || f.IndexOf('\\') < 0 || !File.Exists(f)) return; string n = System.IO.Path.GetFileName(f); if (n.Equals("rundll32.exe", StringComparison.OrdinalIgnoreCase) || n.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase) || n.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase)) return; /* these only open another one */ string d = (System.Diagnostics.FileVersionInfo.GetVersionInfo(f).FileDescription ?? "").Trim(); if (d.Length > 1 && d.Length < 90) name = Whose(d, f); }); return name; }
        internal static string Shown(Start s) { return s.Title != null ? s.Title : s.Where == "StartupFolder" && s.Name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? System.IO.Path.GetFileNameWithoutExtension(s.Name) : s.Name; }
        // ---- the ones that are for everybody
        /// One that an administrator may change from here. The ones a company locked, and the ones of the store, stay with Windows.
        internal static bool Shared(Start s) { return s.Admin && !s.App; }
        /// Asks Windows for permission, for this one change. True when it stayed; null when the person said no.
        public static bool? Everybody(Start s, bool on)
        {
            if (!Shared(s)) return false; try { using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--startup " + s.Where + " " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(s.Name)) + " " + (on ? "1" : "0")) { UseShellExecute = true, Verb = "runas" })) return p.WaitForExit(60000) && p.ExitCode == 0; } catch (System.ComponentModel.Win32Exception e) { return e.NativeErrorCode == 1223 ? (bool?)null : false; }
        }
        /// The side with permission. It writes one mark, for something that is really in the list, and nothing else. 0: it stayed.
        internal static int Permitted(RegistryKey all, string shared, string[] args)
        {
            if (args.Length != 4 || args[3] != "0" && args[3] != "1" || Array.IndexOf(new string[] { "Run", "Run32", "StartupFolder" }, args[1]) < 0) return 2; string name; try { name = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(args[2])); } catch (FormatException) { return 2; } string lost; Start s; using (RegistryKey none = Registry.CurrentUser.OpenSubKey("Environment")) s = All(none, all, null, shared, out lost).Find(delegate(Start x) { return x.Admin && x.Where == args[1] && x.Name == name; }); if (s == null) return 3;
            bool on = args[3] == "1", ok = false; Try(delegate { using (RegistryKey k = all.CreateSubKey(Said + s.Where)) { k.SetValue(s.Name, Mark(on, DateTime.Now), RegistryValueKind.Binary); ok = Marked(k.GetValue(s.Name)) == on; } }); return ok ? 0 : 4;
        }
        internal static int Permitted(string[] args) { return Permitted(Registry.LocalMachine, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), args); }
        /// True when Windows really has it the new way: it is read again after being written.
        public static bool Set(Start s, bool on) { return Set(Registry.CurrentUser, s, on); }
        internal static bool Set(RegistryKey mine, Start s, bool on)
        {
            if (s.Admin) return false; bool ok = false; Try(delegate { if (s.App) { using (RegistryKey k = mine.OpenSubKey(s.Where, true)) { if (k == null) return; k.SetValue("State", on ? 2 : 1, RegistryValueKind.DWord); ok = (int)k.GetValue("State") == (on ? 2 : 1); } } else using (RegistryKey k = mine.CreateSubKey(Said + s.Where)) { k.SetValue(s.Name, Mark(on, DateTime.Now), RegistryValueKind.Binary); ok = Marked(k.GetValue(s.Name)) == on; } }); if (ok) s.On = on; return ok;
        }
    }

    sealed partial class Ui
    {
        bool startsOpen; List<Start> starts; string startNote, startLost;
        /// Opens under the line of the checkup: every program that opens with Windows, on or off, changed right there.
        void Starts_()
        {
            StackPanel fine = Get<StackPanel>("ChecksBody"), bad = (StackPanel)Get<StackPanel>("CheckBad").Parent; foreach (StackPanel x in new StackPanel[] { fine, bad }) for (int i = x.Children.Count - 1; i >= 0; i--) if ((x.Children[i] as FrameworkElement).Tag as string == "starts") x.Children.RemoveAt(i); if (!startsOpen || Get<StackPanel>("XrayLost").Visibility == Visibility.Visible) return; bool below = checks != null && checks.Exists(delegate(Check c) { return c.Act == "starts" && c.Kind != "warn" && c.Kind != "bad"; }); StackPanel at = below ? fine : bad; if (below) Open_(parts_[0], true, false); /* it opens under the line that asked for it */ if (starts == null) starts = example && staged_ == "vazio" ? new List<Start>() : example ? new List<Start> { new Start { Name = "Box Box", On = true }, new Start { Name = "Editor de fotos", On = true }, new Start { Name = "Central de som", On = true, Admin = true }, new Start { Name = "Mensagens", On = false } } : Starts.All(out startLost); if (Fails_) { starts = new List<Start>(); startLost = Lang.T("O Windows não me deixou ler ") + Lang.T("o Registro") + "."; }
            StackPanel to = new StackPanel(); to.Tag = "starts"; to.Margin = new Thickness(0, 6, 0, 12); to.Children.Add(Rule()); int on = starts.FindAll(delegate(Start s) { return s.On; }).Count; TextBlock head = new TextBlock(); head.FontWeight = FontWeights.SemiBold; head.Margin = new Thickness(0, 14, 0, 2); head.Text = string.Format(Lang.T("Abrem com o Windows: {0} de {1}"), on, starts.Count); to.Children.Add(head); TextBlock about = Small(startNote ?? Lang.T("Desligar aqui só impede de abrir sozinho. O programa continua instalado e abre quando você quiser.")); about.Margin = new Thickness(0, 0, 0, 6); to.Children.Add(about);
            if (starts.Count == 0) { head.Visibility = about.Visibility = Visibility.Collapsed; to.Children.Add(startLost != null ? Failed_(Lang.T("Não consegui ler o que abre com o Windows"), startLost + Lang.T(" Isso não quer dizer que não haja nenhum."), Retry_(delegate { starts = null; Starts_(); }), Act(Lang.T("Abrir no Windows"), delegate { Settings_("ms-settings:startupapps"); })) : Nothing("\uE7E8", Lang.T("Nenhum programa abre com o Windows"), Lang.T("Quando algum se colocar na lista, ele aparece aqui para você desligar."))); }
            else if (startLost != null) to.Children.Add(Note_(startLost + Lang.T(" Pode faltar algum nesta lista."), "Hot"));
            foreach (Start s in starts)
            {
                Start one = s; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 8, 0, 8); if (s.Admin && !Starts.Shared(s)) { Button b = new Button(); b.Content = Lang.T("Abrir no Windows"); b.FontSize = 13; b.Padding = new Thickness(12, 4, 12, 5); AutomationProperties.SetName(b, Lang.T("Abrir no Windows") + ": " + Starts.Shown(s)); b.Click += delegate { Do("ms-settings:startupapps", null); }; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
                else { CheckBox c = new CheckBox(); c.IsChecked = s.On; c.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(c, Starts.Shown(s)); c.Click += delegate { bool v = c.IsChecked == true; if (one.Admin) { if (!example) Shared_(one, v); return; } if (!example) { startNote = Starts.Set(one, v) ? null : Lang.T("O Windows não deixou mudar esse. Tente nas configurações do Windows."); starts = null; LookAround(); } Starts_(); }; DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); }
                StackPanel w = new StackPanel(); TextBlock n = new TextBlock(); n.Text = Starts.Shown(s); n.TextTrimming = TextTrimming.CharacterEllipsis; w.Children.Add(n); TextBlock t = Small(s.Admin ? (s.On ? Lang.T("Ligado") : Lang.T("Desligado")) + (s.App ? Lang.T(". Quem decide é a organização que cuida deste computador.") : Lang.T(". Vale para todos os usuários: ao mudar, o Windows pede permissão.")) : s.On ? Lang.T("Abre com o Windows") : Lang.T("Não abre sozinho")); w.Children.Add(t); d.Children.Add(w); to.Children.Add(d);
            }
            at.Children.Add(to);
        }
        bool sharing;
        /// The question of Windows waits for an answer, so it is asked away from the window.
        void Shared_(Start s, bool on)
        {
            if (sharing) { Starts_(); return; } sharing = true; startNote = Lang.T("O Windows está pedindo a sua permissão."); Starts_(); bool? done = false; Action end = delegate { sharing = false; startNote = done == true ? null : done == null ? Lang.T("Você não deu a permissão, então nada mudou.") : Lang.T("O Windows não deixou mudar esse. Tente nas configurações do Windows."); starts = null; LookAround(); Starts_(); }; Behind_(delegate { done = Starts.Everybody(s, on); Window.Dispatcher.BeginInvoke(end); }, delegate { end(); });
        }
    }
}
