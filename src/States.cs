using System;
using System.Collections.Generic;
using System.IO;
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

    /// The three things a card says when it has nothing to show: it is empty, it is still reading, or it failed. Each card that reads something uses these.
    sealed partial class Ui
    {
        /// Inside a card: what happened and the way out.
        FrameworkElement Failed_(string title, string text, params Button[] ways)
        {
            DockPanel d = new DockPanel(); d.Tag = "failed"; d.Margin = new Thickness(0, 16, 0, 16); d.Children.Add(Symbol("\uE783", "Hot")); StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied(title); t.TextWrapping = TextWrapping.Wrap; t.FontWeight = FontWeights.SemiBold; AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); s.Children.Add(t);
            if (!string.IsNullOrEmpty(text)) { TextBlock m = Small(text); m.Margin = new Thickness(0, 3, 0, 0); m.LineHeight = 19; m.MaxWidth = 760; m.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(m); } WrapPanel row = new WrapPanel(); foreach (Button b in ways) if (b != null) { b.Margin = new Thickness(0, 10, 8, 0); row.Children.Add(b); } if (row.Children.Count > 0) s.Children.Add(row); d.Children.Add(s); return d;
        }
        /// Two columns where the right one has nothing to say: the left one takes the whole width, and no hole stays beside it.
        static void Whole_(FrameworkElement left, bool whole) { Grid g = left.Parent as Grid; if (g != null) Grid.SetColumnSpan(left, whole ? Math.Max(1, g.ColumnDefinitions.Count) : 1); }
        /// The card of what comes next leaves when nothing could be read, and the one to write in takes its place.
        static void Alone_(FrameworkElement next, bool alone)
        {
            Border b = next.Parent as Border; Grid g = b == null ? null : b.Parent as Grid; if (g == null) return; b.Visibility = If(!alone); foreach (UIElement e in g.Children) if (e != b) { Grid.SetColumn(e, alone ? 0 : 2); Grid.SetColumnSpan(e, alone ? 3 : 1); }
        }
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
        void Notice_(string problem) { Say("NoticeText", problem ?? ""); Get<Border>("Notice").Visibility = If(problem != null); if (problem != null && problem != noticed) Glide.Come(Get<Border>("Notice"), 0, 26, 0, 320); noticed = problem; }
        /// For what is written to the disk: false means that it was not kept.
        bool Saved_(bool saved) { if (!saved) Fail_(Lang.T("Não consegui gravar. Veja se o disco está cheio ou se a pasta do Box Box permite gravar.")); return saved; }
        /// Opens a page of Windows, or says that it did not open.
        void Settings_(string page) { Open(page); }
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
        bool Copy_(string text) { if (example) return true; try { Clipboard.SetText(text); return true; } catch (ExternalException) { Fail_(Lang.T("O Windows não deixou copiar agora. Tente de novo.")); return false; } }

        // ---- work done away from the window
        /// What breaks there would take the whole window down. Here it comes back as words, with the kind of error and no cause made up.
        void Behind_(Action work, Action<string> lost) { System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { work(); } catch (Exception e) { string say = Broke_(e); Window.Dispatcher.BeginInvoke(new Action(delegate { lost(say); })); } }); }
        internal static string Broke_(Exception e) { return Lang.T("Um erro que eu não esperava parou o trabalho") + " (" + e.GetType().Name + ")."; }
    }
}
