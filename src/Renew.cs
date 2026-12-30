using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What is known about the next version. It stays in atualizacao.json, so that the window and the program near the clock say the same thing.
    public sealed class Renewal { public string Looked { get; set; } public string Version { get; set; } public string Url { get; set; } public string Hash { get; set; } public long Size { get; set; } public bool Ready { get; set; } public string Refused { get; set; } /* did not open here: never put by itself again */ public string From { get; set; } public string Said { get; set; } public string Why { get; set; } public string Stuck { get; set; } /* Stuck: when it could not be put in place, which says nothing about the version */ public string Slow { get; set; } /* the one that was still opening when the time ended, once */ }

    /// Finds a newer version in the page of releases, checks the file against the fingerprint that page gives, swaps it with everything closed
    /// and goes back to the version before when the new one does not open.
    public static class Renew
    {
        public const string Name = "atualizacao.json", Folder = "atualizacao"; const string List = "https://api.github.com/repos/Nozila/BoxBox/releases?per_page=10", Files = "https://github.com/Nozila/BoxBox/releases/download/";
        static readonly object gate = new object();
        public static string Mine { get { return Install.Number(Install.Self); } }
        static string At(string home) { return Path.Combine(home, Folder, "BoxBox.exe"); }
        public static Renewal Read(string home) { string f = Path.Combine(home, Name); try { if (File.Exists(f)) return Ai.Js().Deserialize<Renewal>(Store.Text(f)) ?? new Renewal(); } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return new Renewal(); }
        internal static void Keep(string home, Renewal r) { Store.Write(Path.Combine(home, Name), Ai.Js().Serialize(r)); }
        internal static Version Of(string tag) { Version v; string t = (tag ?? "").TrimStart('v', 'V'); return System.Version.TryParse(t, out v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null; }
        public static bool Newer(string a, string b) { Version x = Of(a), y = Of(b); return x != null && y != null && x > y; }

        /// The page writes "4.8.0" and the program says "4.8": the same version, however many zeros it has.
        internal static bool Same(string a, string b) { Version x = Of(a), y = Of(b); return x != null && y != null ? x == y : a == b; }

        /// The newest one that is out, or null when nothing there is newer than mine. Only the file of this project counts, and only with a fingerprint.
        internal static Renewal Parse(string json, string mine)
        {
            Renewal best = null; try
            {
                foreach (object o in Ai.List(Ai.Js().DeserializeObject(json)))
                {
                    string tag = Ai.Get(o, "tag_name") as string; if (Ai.Get(o, "draft") is bool && (bool)Ai.Get(o, "draft") || !Newer(tag, best == null ? mine : best.Version)) continue;
                    foreach (object a in Ai.List(Ai.Get(o, "assets"))) { string url = Ai.Get(a, "browser_download_url") as string, print = Ai.Get(a, "digest") as string; if (Ai.Get(a, "name") as string != "BoxBox.exe" || url == null || !url.StartsWith(Files, StringComparison.Ordinal) || print == null || !print.StartsWith("sha256:", StringComparison.Ordinal) || print.Length != 71) continue; best = new Renewal { Version = tag.TrimStart('v', 'V'), Url = url, Hash = print.Substring(7).ToLowerInvariant(), Size = Convert.ToInt64(Ai.Get(a, "size") ?? 0L) }; }
                }
            }
            catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } return best;
        }
        static HttpWebRequest Call(string url) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 20000; q.UserAgent = "Mozilla/5.0"; return q; }

        /// Asks once. Null when it worked; what went wrong otherwise. What was already known stays when the answer did not come.
        public static string Look(string home)
        {
            lock (gate) try
            {
                string text; using (WebResponse r = Call(List).GetResponse()) using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) text = t.ReadToEnd();
                Renewal was = Read(home), now = Parse(text, Mine) ?? new Renewal(); now.Looked = Store.Stamp(DateTime.Now); now.Refused = was.Refused; now.From = was.From; now.Said = was.Said; now.Why = was.Why; now.Stuck = was.Stuck; now.Slow = was.Slow; now.Ready = was.Ready && was.Hash == now.Hash && File.Exists(At(home)); Keep(home, now); if (now.Version == null) Tidy(home); return null;
            }
            catch (WebException) { return Lang.T("Não consegui falar com o GitHub. Confira a internet e tente de novo."); } catch (IOException) { return Lang.T("A resposta do GitHub veio cortada. Tente de novo."); }
        }
        /// With nothing newer to put, what was downloaded for that has no more use.
        static void Tidy(string home) { foreach (string f in new string[] { At(home), At(home) + ".parte" }) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        internal static string Print(string file) { using (SHA256 h = SHA256.Create()) using (FileStream f = File.OpenRead(file)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); }

        /// Brings the file beside the program. It only gets its real name after the fingerprint matches.
        /// went: how far it got, null when nobody is looking. Then a download that failed waits for the next day, instead of coming again every ten minutes.
        public static string Fetch(string home, Action<double> went)
        {
            Renewal was = Read(home); if (went == null && Waits(was, DateTime.Now)) return was.Why ?? ""; string bad = Fetch_(home, went); if (bad != null && went == null) lock (gate) { was = Read(home); was.Stuck = Store.Stamp(DateTime.Now); was.Why = bad; Keep(home, was); } return bad;
        }
        static string Fetch_(string home, Action<double> went)
        {
            lock (gate)
            {
                Renewal r = Read(home); if (r.Version == null || r.Url == null) return Lang.T("Nenhuma versão nova para baixar."); string to = At(home), part = to + ".parte"; if (r.Ready && File.Exists(to) && Print(to) == r.Hash) return null; bool took = false; try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(to)); if (r.Size > 0 && Free(home) is long && (long)Free(home) < r.Size * 4) return Lang.T("Falta espaço no disco: preciso de ") + Drawer.Size(r.Size * 4) + "."; /* the one that comes, the one that goes and the copy of each while they change places */ took = true; if (!r.Url.StartsWith(Files, StringComparison.Ordinal)) return Lang.T("O endereço do arquivo não é o do Box Box."); using (WebResponse a = Call(r.Url).GetResponse()) using (Stream s = a.GetResponseStream()) using (FileStream f = File.Create(part)) { byte[] b = new byte[81920]; long all = 0; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { f.Write(b, 0, n); all += n; if (all > 400L * 1048576) return Lang.T("O arquivo veio maior do que devia."); if (went != null && r.Size > 0) went(Math.Min(1, all / (double)r.Size)); } f.Flush(true); }
                    string bad = Accept(part, to, r.Hash); r = Read(home); r.Ready = bad == null; Keep(home, r); return bad;
                }
                catch (WebException) { return Lang.T("O download da versão nova parou no meio. Tente de novo."); } catch (IOException e) { return e.InnerException is System.Net.Sockets.SocketException ? Lang.T("O download da versão nova parou no meio. Tente de novo.") : Install.Why(e, home); } catch (UnauthorizedAccessException e) { return Install.Why(e, home); }
                finally { if (took) try { File.Delete(part); } catch (IOException) { } catch (UnauthorizedAccessException) { } } // half a download does not stay taking room
            }
        }
        static object Free(string home) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(home))).AvailableFreeSpace; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } } // null: a place that does not say
        internal static string Accept(string part, string to, string hash) { if (Print(part) != hash) { File.Delete(part); return Lang.T("O arquivo baixado não é igual ao publicado. Joguei fora e não instalei nada."); } if (File.Exists(to)) File.Delete(to); File.Move(part, to); return null; }

        /// Opens the new copy, which closes this one and takes its place. window: whether the window comes back by itself.
        public static bool Go(string home, bool window) { if (Handover.Game(home)) return false; Renewal r = Read(home); string f = At(home); if (!window && Waits(r, DateTime.Now)) return false; if (!r.Ready || !File.Exists(f) || Print(f) != r.Hash) return false; try { using (Process.Start(new ProcessStartInfo(f, "--renew " + (window ? "window" : "quiet")) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(f) })) return true; } catch (System.ComponentModel.Win32Exception) { return false; } }

        /// It could not be put in place a while ago (a full disk, a held file): closing the program every ten minutes to try again would only be a nuisance. By itself, once a day.
        internal static bool Waits(Renewal r, DateTime now) { DateTime t = Store.Time(r.Stuck); return t != DateTime.MinValue && t <= now && (now - t).TotalHours < 24; }

        // ---- back to the version before, when the person asks
        /// The program of the newest version older than this one, among the ones that every update keeps, or null.
        static string Before_(string home, string mine) { string best = null, at = null; try { foreach (string d in Directory.GetDirectories(home, "versao-*")) { string f = Path.Combine(d, "BoxBox.exe"), n = File.Exists(f) ? Install.Number(f) : ""; if (n != "" && Newer(mine, n) && (best == null || Newer(n, best))) { best = n; at = f; } } } catch (IOException) { } catch (UnauthorizedAccessException) { } return at; }
        /// The number of the version that is kept for going back, or null.
        internal static string Kept(string home, string mine) { string f = Before_(home, mine); return f == null ? null : Install.Number(f); }
        /// This same version, in the folder of the change, does it: the one that is running cannot take its own place. Null when it opened.
        public static string Back(string home)
        {
            if (Handover.Game(home)) return Handover.Busy; lock (gate) try { if (Kept(home, Mine) == null) return Lang.T("A versão de antes não está mais guardada."); string f = At(home); Install.Over(Install.Self, f, 3000); Renewal r = Read(home); r.Ready = false; Keep(home, r); using (Process.Start(new ProcessStartInfo(f, "--renew back") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(f) })) return null; }
            catch (IOException e) { return Install.Why(e, home); } catch (UnauthorizedAccessException e) { return Install.Why(e, home); } catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows ou o antivírus não deixou abrir."); }
        }

        /// Runs inside the new copy.
        public static int Run(bool window) { string[] a = Environment.GetCommandLineArgs(); return Run(window, a.Length > 2 && a[2] == "back"); }
        internal static int Run(bool window, bool back)
        {
            string me = Path.GetDirectoryName(Install.Self), home = Path.GetDirectoryName(me); if (!string.Equals(Path.GetFileName(me), Folder, StringComparison.OrdinalIgnoreCase) || !File.Exists(Path.Combine(home, "BoxBox.exe"))) return 1; if (Handover.Game(home)) return 4; /* a game opened in the meantime: another time, and nobody is to blame */ if (!Install.Quit(home)) { if (Handover.Game(home)) return 4; Renewal r = Read(home); r.Said = "stuck"; r.Why = Lang.T("O Box Box ainda está aberto. Feche pelo ícone perto do relógio e tente de novo."); r.Stuck = Store.Stamp(DateTime.Now); Keep(home, r); return 2; }
            string from = Install.Self; if (back) { window = true; from = Before_(home, Mine); if (from == null) { using (Open(home, "")) { } return 3; } }
            Process born = null; bool slow = false; int most = Patience(Opening.Past(home, Opened)) * (Read(home).Slow == null ? 1 : 2); try { return Swap(home, from, delegate { born = Open(home, window ? "" : "--tray"); int how = Lives(Beats, delegate { return born == null || Ended(born); }, most, Thread.Sleep); slow = how < 0; return how > 0; }, delegate { Handover.Hold(home, 5000); if (!Install.Quit(home) && born != null) Kill(born); /* it was opened from here, and holds the file the other one needs */ }, delegate { Handover.Hold(home, 5000); using (Open(home, window ? "" : "--tray")) { } }, back, delegate { return slow ? most : 0; }) ? 0 : 3; } finally { if (born != null) born.Dispose(); }
        }
        static Process Open(string home, string how) { try { return Process.Start(new ProcessStartInfo(Path.Combine(home, "BoxBox.exe"), how) { UseShellExecute = false, WorkingDirectory = home }); } catch (System.ComponentModel.Win32Exception) { return null; } }
        static bool Ended(Process p) { try { return p.HasExited; } catch (InvalidOperationException) { return true; } catch (System.ComponentModel.Win32Exception) { return false; } }
        static void Kill(Process p) { try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }
        // ---- how long this computer takes to open it near the clock, measured here at each opening
        internal const string Opened = "abertura-fundo.txt";
        /// Four times the slowest of the last ones, because the first opening of a new file is also read whole by the antivirus. Without any measure yet, three minutes; never less than 45 s nor more than ten minutes.
        internal static int Patience(List<int> past) { int worst = 0; foreach (int n in past) worst = Math.Max(worst, n); return worst == 0 ? 180000 : (int)Math.Max(45000, Math.Min(600000, worst * 4L)); }
        /// Said by the program near the clock, when it is ready to answer.
        internal static void Clocked(string home) { try { int ms; using (Process p = Process.GetCurrentProcess()) ms = (int)Math.Min(599000, (DateTime.Now - p.StartTime).TotalMilliseconds); if (ms > 0) Opening.Learn(home, ms, Opened); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }
        /// It is alive when the program near the clock answers, and still does eight seconds later. 1: alive; 0: it closed by itself, or went away after answering; -1: still opening when the time ended.
        internal static int Lives(Func<bool> beats, Func<bool> ended, int most, Action<int> sleep) { int shut = 0; for (int i = 0; i < most; i += 500) { sleep(500); if (beats()) { sleep(8000); return beats() ? 1 : 0; } if (ended() && ++shut == 4) return 0; /* the one that closed may have left another one opening */ } return -1; }
        static bool Beats() { EventWaitHandle e; try { if (!EventWaitHandle.TryOpenExisting("BoxBox.Quit", out e)) return false; e.Dispose(); return true; } catch (UnauthorizedAccessException) { return false; } }
        /// Puts the new one, sees if it opens and, when it does not, brings back the one that was there. The choices and the matches are never touched.
        /// When it could not even be put in place, that is told as it is, and the version is not blamed for it.
        internal static bool Swap(string home, string from, Func<bool> opens, Action close, Action again, bool back = false, Func<int> late = null)
        {
            string exe = Path.Combine(home, "BoxBox.exe"), old = Install.Number(exe), kept = Path.Combine(home, Folder, "BoxBox-antes.exe"), now = Install.Number(from), wrong = null; try { Install.Over(exe, kept, 3000); } catch (IOException e) { wrong = Install.Why(e, home); } catch (UnauthorizedAccessException e) { wrong = Install.Why(e, home); }
            if (wrong == null) wrong = Install.Put(from, home, delegate { }); bool ok = wrong == null && opens(); if (!ok && wrong == null) { close(); Undo(kept, exe); }
            Renewal r = Read(home); int most = !ok && wrong == null && late != null ? late() : 0; if (most > 0 && !Same(r.Slow, now)) { wrong = Lang.T("A nova ainda não tinha terminado de abrir depois de ") + Math.Max(1, most / 60000) + Lang.T(" min. Pode ser só este computador ocupado, então na próxima vez espero o dobro."); r.Slow = now; } else if (wrong == null) r.Slow = null; if (wrong != null) { r.Said = "stuck"; r.Why = wrong; r.Stuck = Store.Stamp(DateTime.Now); } else { r.Ready = false; r.Stuck = r.Why = null; r.From = old; r.Said = !ok ? "back" : back ? null : "new"; if (!ok) r.Refused = back ? now : r.Version ?? now; else if (back) r.Refused = old; /* whoever left it does not get it again by itself */ } Keep(home, r); if (!ok) again(); return ok;
        }
        /// The one that was there comes back. It changes names instead of being copied, so that it also comes back with the disk full.
        static void Undo(string kept, string exe) { try { Install.Take_(kept, exe, 6000, Stopwatch.StartNew()); return; } catch (IOException) { } catch (UnauthorizedAccessException) { } for (int i = 0; i < 20; i++) try { File.Copy(kept, exe, true); return; } catch (IOException) { Thread.Sleep(300); } catch (UnauthorizedAccessException) { Thread.Sleep(300); } }
        /// Told once, after the change. Null when there is nothing to tell.
        public static string Told(string home) { Renewal r = Read(home); if (r.Said == null) return null; string s = r.Said; r.Said = null; Keep(home, r); return s == "stuck" ? Lang.T("Não consegui trocar de versão, e continuo na ") + Mine + ". " + r.Why : s == "new" ? Lang.T("Atualizado da ") + r.From + Lang.T(" para a ") + Mine + "." : Lang.T("A versão ") + r.Refused + Lang.T(" não abriu neste computador. Voltei para a ") + Mine + Lang.T(" e nada seu mudou."); }
        /// Time to ask again: once a day.
        internal static bool Due(Renewal r, DateTime now) { DateTime t = Store.Time(r.Looked); return t == DateTime.MinValue || t > now || (now - t).TotalHours >= 24; }
        /// It only goes in by itself with nobody at the computer and nothing going on.
        internal static bool Calm(bool game, bool window, bool busy, double idle) { return !game && !window && !busy && idle >= 300; }
        /// The same, beside the name and the number, that already say which one this is.
        internal static string Stand(Renewal r, string mine, DateTime now) { return r.Version != null && Newer(r.Version, mine) ? Lang.T("Saiu a ") + r.Version + "." : Talk.Upper(Story(r, mine, now).Substring((Lang.T("Você usa a ") + mine).Length).TrimStart('.', ',', ' ')); }
        /// One line about where it stands.
        internal static string Story(Renewal r, string mine, DateTime now) { if (r.Version != null && Newer(r.Version, mine)) return Lang.T("Saiu a ") + r.Version + Lang.T(". Você usa a ") + mine + "."; DateTime t = Store.Time(r.Looked); return Lang.T("Você usa a ") + mine + (t == DateTime.MinValue ? Lang.T(". Ainda não procurei versão nova.") : Lang.T(", a mais nova. Conferido ") + (t.Date == now.Date ? Lang.T("hoje às ") : Lang.T("em ", "on") + t.ToString(Lang.F("dd/MM"), Lang.Culture) + Lang.T(" às ")) + Clock.Hour(t) + "."); }
    }

    sealed partial class Ui
    {
        readonly List<Action> renewShow = new List<Action>(); bool renewing; string renewNote; double renewAt = -1;
        void RenewFill() { bool was = loading; loading = true; try { foreach (Action a in renewShow) a(); } finally { loading = was; } }
        /// In the settings: which version this is, whether there is another, and who puts it in.
        void WireRenew()
        {
            StackPanel to = Get<StackPanel>("RenewPart"); rows = renewShow; after = delegate { Changed(false); RenewFill(); }; Button go = Act(Lang.T("Procurar"), RenewGo); go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(24, 0, 0, 0); DockPanel.SetDock(go, Dock.Right); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 0, 0, 13); d.Children.Add(go); Grid seat = new Grid(); seat.Width = 72; d.Children.Add(seat); bool? drawn = null; StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; TextBlock name = Label_("Box Box " + Renew.Mine, 22), said = Small(""); said.Margin = new Thickness(0, 1, 0, 0); AutomationProperties.SetLiveSetting(said, AutomationLiveSetting.Polite); w.Children.Add(name); w.Children.Add(said); d.Children.Add(w); to.Children.Add(d); to.Children.Add(Rule());
            bool sure = false; Button undo = null; undo = Act("", delegate { if (example || renewing) return; if (link.Stats.Game != null) { renewNote = Lang.T("Há um jogo aberto. Tente de novo quando ele fechar."); RenewFill(); return; } if (!sure) { sure = true; RenewFill(); return; } sure = false; renewNote = Renew.Back(Folder); RenewFill(); }); undo.VerticalAlignment = VerticalAlignment.Center; undo.Margin = new Thickness(24, 0, 0, 0); FrameworkElement past = Line(Lang.T("Versão anterior"), Lang.T("Fecha e abre de novo na versão de antes. Partidas, conversas e ajustes continuam, e a versão que você deixou não volta sozinha."), undo); to.Children.Add(past); renewShow.Add(delegate { string n = example ? null : Renew.Kept(Folder, Renew.Mine); past.Visibility = If(n != null); if (n == null) return; undo.IsEnabled = !renewing; undo.Content = sure ? Lang.T("Confirmar a volta") : Lang.T("Voltar para a ") + n; });
            FrameworkElement how = Below_(Lang.T("Atualizar"), Line(Lang.T("Atualizar"), Lang.T("Procura uma vez por dia no GitHub, e volta atrás se a versão nova não abrir."), null), Steps_(new string[] { Lang.T("Sozinho"), Lang.T("Só avisar"), Lang.T("Nunca") }, new string[] { Lang.T("Troca com ele parado"), Lang.T("Você escolhe a hora"), Lang.T("Fica nesta versão") }, delegate { return config.Updates; }, delegate(int v) { config.Updates = v; })); to.Children.Add(how); StackPanel seek_ = Get<StackPanel>("SeekPart"); PartRow_(seek_); seek_.Children.Add(Switch(Lang.T("Lista de onde ficam os salvos"), Lang.T("Baixa sozinha e se renova a cada duas semanas, da página do projeto Ludusavi no GitHub. É só texto, e nada seu é enviado."), delegate { return example || Saves.Alone(Folder); }, delegate(bool v) { if (!example) Saves.Alone(Folder, v); })); seek_.Children.Add(Rule()); seek_.Children.Add(Switch(Lang.T("Procurar novidades sozinho"), Lang.T("Quando você abre a página de cada um: driver novo, na NVIDIA e no Windows Update, atualizações dos jogos da Steam e os modelos da sua IA. Com limite de vezes e nunca com um jogo aberto."), delegate { return example || Unasked.On(Folder); }, delegate(bool v) { if (!example) Saved_(Unasked.On(Folder, v)); }));
            renewShow.Add(delegate { Renewal r = example ? new Renewal() : Renew.Read(Folder); bool some = r.Version != null && Renew.Newer(r.Version, Renew.Mine); if (drawn != dark) { drawn = dark; seat.Children.Clear(); Face f = Face_(54, Mood.Calm, 3, null); f.HorizontalAlignment = HorizontalAlignment.Left; seat.Children.Add(f); } go.IsEnabled = !renewing; go.Visibility = If(some || renewing || config.Updates == 2 || renewNote != null || r.Looked == null); /* it asks by itself once a day */ go.Content = some ? Lang.T("Atualizar agora") : Lang.T("Procurar"); said.Text = Tied(renewing ? renewAt >= 0 ? Lang.T("Baixando: ") + (int)(renewAt * 100) + "%" : Lang.T("Procurando no GitHub…") : renewNote ?? Renew.Stand(r, Renew.Mine, DateTime.Now)); });
        }
        /// The part with permission: whether it renews itself, when it last did, and the button for the one that cannot yet.
        void PartRow_(StackPanel to)
        {
            CheckBox alone = Switch(Lang.T("Parte com permissão sozinha"), Lang.T("O contador de FPS e os ajustes da placa ficam em uma parte à parte. Ela se atualiza pela página oficial no GitHub, sem jogo aberto. Desligada, o Windows volta a perguntar a cada mudança."), delegate { return example || Steward.On(Folder); }, delegate(bool v) { if (!example) Saved_(Steward.On(Folder, v)); owedAt = DateTime.MinValue; }); to.Children.Add(alone); Border under = Rule();
            Button give = Act(Lang.T("Liberar"), delegate { if (!example) Unlock(); }); give.VerticalAlignment = VerticalAlignment.Center; give.Margin = new Thickness(24, 0, 0, 0); DockPanel.SetDock(give, Dock.Right); TextBlock said = Small(""); said.VerticalAlignment = VerticalAlignment.Center; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 0, 0, 11); d.Children.Add(give); d.Children.Add(said); to.Children.Add(d); to.Children.Add(under);
            renewShow.Add(delegate { bool here = example || Setup.Current; alone.Visibility = under.Visibility = If(here); d.Visibility = If(here && !example); if (!here || example) return; bool knows = Steward.Knows(Setup.New), on = Steward.On(Folder); StewardNote n = Steward.Read(Setup.New); give.Visibility = If(!knows || (!Setup.Fresh || !Setup.Gentle) && (!on || Steward.Stuck(n, DateTime.UtcNow))); said.Text = Tied(unlockSaid ?? Steward.Story(n, knows, on, Install.Number(Setup.Helper), DateTime.UtcNow)); });
        }
        void RenewGo()
        {
            if (example || renewing) return; string home = Folder; Renewal r = Renew.Read(home); bool put = r.Version != null && Renew.Newer(r.Version, Renew.Mine); if (put && link.Stats.Game != null) { renewNote = Lang.T("Há um jogo aberto. Tente de novo quando ele fechar."); RenewFill(); return; } renewing = true; renewNote = null; renewAt = put ? 0 : -1; RenewFill(); int shown = -1;
            ThreadPool.QueueUserWorkItem(delegate { string bad; try { bad = put ? Renew.Fetch(home, delegate(double v) { int p = (int)(v * 100); if (p == shown) return; shown = p; Window.Dispatcher.BeginInvoke(new Action(delegate { renewAt = v; RenewFill(); })); }) : Renew.Look(home); if (put && bad == null && !Renew.Go(home, true)) bad = Handover.Game(home) ? Handover.Busy : Lang.T("Baixei a versão nova, mas o Windows ou o antivírus não deixou abrir."); } catch (UnauthorizedAccessException) { bad = Lang.T("O Windows ou o antivírus não deixou gravar em ") + home + "."; } catch (IOException e) { bad = Lang.T("Não consegui gravar: ") + e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { renewing = false; renewAt = -1; renewNote = bad; RenewFill(); })); });
        }
    }
}
