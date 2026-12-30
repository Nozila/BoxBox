using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// Why a file of the program did not open. Many readers answer with an empty list when that happens, and an empty list alone would be told as "nothing here yet".
    static class Unread
    {
        /// null when it opens the way the readers open it, or when it does not exist. Only what Windows answered is said, never a guess.
        internal static string Why(string file)
        {
            if (file == null) return null; string name = Path.GetFileName(file); for (int i = 0; ; i++) try { using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) { } return null; }
            catch (FileNotFoundException) { return null; } catch (DirectoryNotFoundException) { return null; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou abrir o arquivo ") + name + "."; }
            catch (IOException e) { if (i < 4) { System.Threading.Thread.Sleep(20); continue; } int code = Marshal.GetHRForException(e) & 0xFFFF; return (code == 32 || code == 33 ? Lang.T("Outro programa está usando o arquivo ") : Lang.T("Não consegui ler o arquivo ")) + name + "."; }
        }
        /// The first of them that does not open.
        internal static string Among(string folder, params string[] names) { foreach (string n in names) { string why = folder == null ? null : Why(Path.Combine(folder, n)); if (why != null) return why; } return null; }
    }

    /// Which programs have a file open, asked to the part of Windows that installers use to know what has to be closed. It only asks: nothing is closed.
    static class Holding
    {
        [StructLayout(LayoutKind.Sequential)] struct One { public int Id; public System.Runtime.InteropServices.ComTypes.FILETIME From; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public One Who; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Service; public int Kind; public uint State, Session; [MarshalAs(UnmanagedType.Bool)] public bool Again; }
        [DllImport("rstrtmgr", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint session, int flags, StringBuilder key); [DllImport("rstrtmgr")] static extern int RmEndSession(uint session);
        [DllImport("rstrtmgr", CharSet = CharSet.Unicode)] static extern int RmRegisterResources(uint session, uint files, string[] names, uint programs, IntPtr p, uint services, IntPtr s); [DllImport("rstrtmgr", CharSet = CharSet.Unicode)] static extern int RmGetList(uint session, out uint need, ref uint count, [In, Out] Info[] all, out uint why);
        /// Their names, without repeating. Empty when nobody has it, or when Windows does not say.
        internal static List<string> Of(string file)
        {
            List<string> l = new List<string>(); uint s; try
            {
                if (RmStartSession(out s, 0, new StringBuilder(64)) != 0) return l; try { if (RmRegisterResources(s, 1, new string[] { file }, 0, IntPtr.Zero, 0, IntPtr.Zero) != 0) return l; uint need, count = 16, why; Info[] all = new Info[count]; if (RmGetList(s, out need, ref count, all, out why) != 0) return l; for (int i = 0; i < count; i++) { string n = (all[i].Name ?? "").Trim(); if (n != "" && !l.Contains(n)) l.Add(n); } }
                finally { RmEndSession(s); }
            }
            catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } return l;
        }
    }

    /// The three things a card says when it has nothing to show: it is empty, it is still reading, or it failed. Each card that reads something uses these.
    sealed partial class Ui
    {
        /// Inside a card: what happened and the way out.
        FrameworkElement Failed_(string title, string text, params Button[] ways)
        {
            DockPanel d = new DockPanel(); d.Tag = "failed"; d.Margin = new Thickness(0, 16, 0, 16); d.Children.Add(Symbol("\uE783", "Hot")); StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied(title); t.TextWrapping = TextWrapping.Wrap; t.FontWeight = FontWeights.SemiBold; AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); s.Children.Add(t);
            if (!string.IsNullOrEmpty(text)) { TextBlock m = Small(text); m.Margin = new Thickness(0, 3, 0, 0); m.LineHeight = 19; m.MaxWidth = 760; m.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(m); } WrapPanel row = new WrapPanel(); foreach (Button b in ways) if (b != null) { b.Margin = new Thickness(0, 10, 8, 0); row.Children.Add(b); } if (row.Children.Count > 0) s.Children.Add(row); d.Children.Add(s); return d;
        }
        /// A way that still works from here. The whole line is the button, and it says what it gives before the click.
        Button Exit_(FrameworkElement mark, string title, string about, Action go)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = new Thickness(12, 10, 12, 11); DockPanel d = new DockPanel(); mark.Width = 24; mark.VerticalAlignment = VerticalAlignment.Center; mark.Margin = new Thickness(0, 0, 15, 0); d.Children.Add(mark); TextBlock at = Symbol("\uE76C", "SoftText"); at.FontSize = 12; at.Width = double.NaN; at.VerticalAlignment = VerticalAlignment.Center; at.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(at, Dock.Right); d.Children.Add(at);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(title, 14.5); s.Children.Add(t); if (about != null) { TextBlock m = Small(about); m.LineHeight = 19; m.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(m); AutomationProperties.SetHelpText(b, about); } d.Children.Add(s); b.Content = d; AutomationProperties.SetName(b, title); b.Click += delegate { if (!example) go(); }; return b;
        }
        Button Exit_(string glyph, string title, string about, Action go) { return Exit_(Symbol(glyph, "Text"), title, about, go); }
        /// The card with those ways, in one column or two. null when there is none, so that whoever stands beside it takes the room.
        Border Exits_(string title, int across, params Button[] all)
        {
            List<Button> l = new List<Button>(); foreach (Button b in all) if (b != null) l.Add(b); if (l.Count == 0) return null; StackPanel s = new StackPanel(); s.Children.Add(Top_(title, null)); System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid(); g.Columns = Math.Min(across, l.Count); g.Margin = new Thickness(-12, 6, -12, -8); foreach (Button b in l) g.Children.Add(b); s.Children.Add(g); return Slab_(s);
        }
        /// Two columns where the right one has nothing to say: the left one takes the whole width, and no hole stays beside it.
        static void Whole_(FrameworkElement left, bool whole) { Grid g = left.Parent as Grid; if (g != null) Grid.SetColumnSpan(left, whole ? Math.Max(1, g.ColumnDefinitions.Count) : 1); }
        /// The card of what comes next leaves when nothing could be read, and the one to write in takes its place.
        static void Alone_(FrameworkElement next, bool alone)
        {
            Border b = next.Parent as Border; Grid g = b == null ? null : b.Parent as Grid; if (g == null) return; b.Visibility = If(!alone); foreach (UIElement e in g.Children) if (e != b) { Grid.SetColumn(e, alone ? 0 : 2); Grid.SetColumnSpan(e, alone ? 3 : 1); }
        }
        string keptFile, keptBy = ""; int keptAt; bool keeping;
        /// Who has the file that did not open, said when Windows knows. It is asked away from the window, again every ten seconds, and told is called when the answer is another one.
        string Keeper_(string file, Action told)
        {
            if (example) return Fails_ ? string.Format(Lang.T(" Quem está com ele: {0}."), "Cópia na Nuvem") : ""; if (file == null) return ""; if (keptFile != file) { keptFile = file; keptBy = ""; keptAt = 0; } int now = Environment.TickCount; if (keeping || keptAt != 0 && unchecked(now - keptAt) < 10000) return keptBy; keeping = true; keptAt = now == 0 ? 1 : now;
            Behind_(delegate { List<string> l = Holding.Of(file); string say = l.Count == 0 ? "" : string.Format(Lang.T(" Quem está com ele: {0}."), string.Join(", ", l.GetRange(0, Math.Min(3, l.Count)).ToArray())); Window.Dispatcher.BeginInvoke(new Action(delegate { keeping = false; if (keptFile != file || keptBy == say) return; keptBy = say; told(); })); }, delegate(string say) { keeping = false; }); return keptBy;
        }
        /// The file with the conversation, the tasks and the memories did not open: who has it, and what can be done from here. again draws the page.
        void Shut_(StackPanel to, string title, Action again)
        {
            string file = example ? @"X:\exemplo\" + Diary.Name : DiaryFile, why = (talkTrouble ?? Lang.T("Outro programa está usando o arquivo da conversa. Eu tento de novo sozinho.")) + Keeper_(file, again) + Lang.T(" Nada foi apagado.");
            Put_(to, Beside_(new double[] { 1.35, 1 }, State_("\uE783", title, why, Strong_(Lang.T("Tentar de novo"), delegate { if (example) return; diaryStamp = DateTime.MaxValue; shownTalk = null; TalkTick(); })), Exits_(Lang.T("O que dá para fazer"), 1, Exit_("\uE9D9", Lang.T("Gerenciador de Tarefas"), Lang.T("Para fechar o programa que está com o arquivo."), Tasks__), Exit_("\uE838", Lang.T("Mostrar o arquivo"), Diary.Name + Lang.T(", na pasta do Box Box."), delegate { Point_(file); }), Exit_("\uE777", Lang.T("Usar uma cópia sua"), Lang.T("Exportar e importar ficam em Ajustes."), delegate { Page("settings"); Part("areas"); }))));
        }
        /// Shows a file inside its folder.
        void Point_(string file) { if (example) return; try { using (System.Diagnostics.Process.Start("explorer.exe", File.Exists(file) ? "/select,\"" + file + "\"" : "\"" + Path.GetDirectoryName(file) + "\"")) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a pasta.")); } }
        FrameworkElement Reading_(string title, string text) { FrameworkElement f = Nothing("\uE9D9", title, text); f.Tag = "reading"; return f; }
        Button Retry_(Action again) { return Act(Lang.T("Tentar de novo"), delegate { if (!example) again(); }); }
        bool Fails_ { get { return example && staged_ == "falha"; } } bool Waits_ { get { return example && staged_ == "lendo"; } }

        // ---- the history: matches, falls, games and tests, all read together
        string bookLost; bool bookSeen;
        /// null when the history was read. Otherwise the card says that, instead of saying that there is nothing.
        FrameworkElement Gap_()
        {
            string why = Fails_ ? Lang.T("Outro programa está usando o arquivo ") + "partidas.json." : example ? null : bookLost; if (why != null) return Failed_(Lang.T("Não consegui ler o histórico"), why + Lang.T(" Nada foi apagado, e eu tento de novo sozinho."), Retry_(delegate { bookStamp = -1; Read(); }));
            return Waits_ || !example && !bookSeen ? Reading_(Lang.T("Lendo o histórico"), Lang.T("Leva alguns segundos.")) : null;
        }
        FrameworkElement Past_(string glyph, string title, string text) { return Gap_() ?? Nothing(glyph, title, text); }
        /// There is something to show, but it is from before the failure.
        void Older_(StackPanel to) { if (!example && bookLost != null) to.Children.Add(Note_(bookLost + Lang.T(" O que aparece aqui é da última leitura que deu certo."), "Hot")); }

        DateTime lostTry; /// A file that did not open is tried again every five seconds, not at every tick of the page.
        bool Turn_() { if ((DateTime.Now - lostTry).TotalSeconds < 5) return false; lostTry = DateTime.Now; return true; }

        // ---- something that was asked for and did not happen
        string failNote; DateTime failUntil;
        /// Says it at the foot of the window for a while, wherever the person is.
        void Fail_(string say) { failNote = say; failUntil = DateTime.Now.AddSeconds(12); Notice_(say); }
        string Failing { get { return failNote != null && DateTime.Now < failUntil ? failNote : null; } }
        void Notice_(string problem) { if (problem != null) Say("NoticeText", problem); /* the words stay while it leaves */ Glide.Show(Get<Border>("Notice"), problem != null, Glide.Far, null); noticed = problem; }
        /// For what is written to the disk: false means that it was not kept.
        bool Saved_(bool saved) { if (!saved) Fail_(Lang.T("Não consegui gravar. Veja se o disco está cheio ou se a pasta do Box Box permite gravar.")); return saved; }
        /// Opens a page of Windows, or says that it did not open.
        void Settings_(string page) { if (!example) Open(page); }
        /// Opens a page, a folder or a file with what Windows uses for it. When it does not open, that is said by what it was.
        void Open(string where)
        {
            if (example || string.IsNullOrEmpty(where)) return; bool gone = false; try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(where) { UseShellExecute = true })) { } return; } catch (System.ComponentModel.Win32Exception) { } catch (FileNotFoundException) { gone = true; } catch (InvalidOperationException) { } Fail_(Shut_(where, gone));
        }
        internal static string Shut_(string where, bool gone)
        {
            if (where.StartsWith("ms-settings:")) return Lang.T("O Windows não abriu essa página. Procure por ela nas configurações do Windows."); if (where.StartsWith("http:") || where.StartsWith("https:")) return Lang.T("O Windows não abriu o navegador."); if (where.StartsWith("steam:")) return Lang.T("O Windows não abriu a Steam."); if (where.StartsWith("ms-windows-store:")) return Lang.T("O Windows não abriu a loja.");
            string name = where.TrimEnd('\\'); int cut = name.LastIndexOf('\\'); if (cut >= 0) name = name.Substring(cut + 1); return gone || !File.Exists(where) && !Directory.Exists(where) ? Lang.T("Não encontrei mais ") + name + "." : Directory.Exists(where) ? Lang.T("O Windows não abriu a pasta.") : Lang.T("O Windows não conseguiu abrir ") + name + ".";
        }
        /// Puts a text where Ctrl+V finds it. False when Windows refused, and then the person knows.
        /// A key or a code goes to the clipboard asking Windows not to keep it in the history (Win+V) nor to send it to the other computers of the account.
        static void Hushed(string text) { DataObject o = new DataObject(); o.SetText(text); foreach (string k in new string[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" }) o.SetData(k, new System.IO.MemoryStream(new byte[4])); Clipboard.SetDataObject(o, true); }
        bool Copy_(string text, bool secret = false) { if (example) return true; try { if (secret || Secrets.Cover(text) != text) Hushed(text); else Clipboard.SetText(text); return true; } catch (ExternalException) { Fail_(Lang.T("O Windows não deixou copiar agora. Tente de novo.")); return false; } }

        // ---- work done away from the window
        /// What breaks there would take the whole window down. Here it comes back as words, with the kind of error and no cause made up.
        void Behind_(Action work, Action<string> lost) { System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { work(); } catch (Exception e) { string say = Broke_(e); Window.Dispatcher.BeginInvoke(new Action(delegate { lost(say); })); } }); }
        internal static string Broke_(Exception e) { if (e is UnauthorizedAccessException) return Lang.T("O Windows não deu permissão para isto."); if (e is System.IO.IOException) return Lang.T("Não consegui ler ou gravar um arquivo de que preciso."); if (e is ExternalException) return Lang.T("O Windows recusou este pedido. O código dele é ") + "0x" + ((ExternalException)e).ErrorCode.ToString("X8") + "."; return Lang.T("Um erro que eu não esperava parou o trabalho") + " (" + e.GetType().Name + ")."; }
    }
}
