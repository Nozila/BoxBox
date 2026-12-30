using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Whether a program is really signed by who it says, asked of Windows itself.
    static class Seal
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileInfo_ { public int Size; public string Path; public IntPtr Handle, Subject; }
        [StructLayout(LayoutKind.Sequential)] struct Data { public int Size; public IntPtr Policy, Sip; public int Ui, Revoke, Choice; public IntPtr File; public int State; public IntPtr StateData, Url; public int Flags, Context; public IntPtr Settings; }
        [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)] static extern int WinVerifyTrust(IntPtr window, [MarshalAs(UnmanagedType.LPStruct)] Guid action, ref Data data);
        /// Whether the name in the certificate is one of the makers, separated by "|". A maker is the whole name of the company, like "Valve Corp.", or several parts that must all be there, like "CN=Valve; O=Valve; S=Washington; C=US".
        internal static bool Whose(string subject, string makers)
        {
            List<string> has = new List<string>(); foreach (Match m in Regex.Matches(subject ?? "", "(?:^|, )([A-Z]+=(?:\"(?:[^\"]|\"\")*\"|[^,]*))")) has.Add(m.Groups[1].Value.Replace("\"", "").Trim());
            foreach (string maker in makers.Split('|')) { bool all = true; foreach (string p in maker.Split(';')) { string t = p.Trim(); if (!has.Contains(Regex.IsMatch(t, "^[A-Z]+=") ? t : "CN=" + t)) all = false; } if (all) return true; } return false;
        }
        internal static bool By(string file, string maker)
        {
            IntPtr p = IntPtr.Zero; try
            {
                FileInfo_ f = new FileInfo_(); f.Size = Marshal.SizeOf(typeof(FileInfo_)); f.Path = file; p = Marshal.AllocHGlobal(f.Size); Marshal.StructureToPtr(f, p, false); Data d = new Data(); d.Size = Marshal.SizeOf(typeof(Data)); d.Ui = 2; d.Choice = 1; d.File = p; d.Flags = 0x1000; /* do not go to the internet for this */
                if (WinVerifyTrust(new IntPtr(-1), new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"), ref d) != 0) return false; using (X509Certificate2 c = new X509Certificate2(X509Certificate.CreateFromSignedFile(file))) return Whose(c.Subject, maker);
            }
            catch (System.Security.Cryptography.CryptographicException) { return false; } catch (IOException) { return false; } catch (ArgumentException) { return false; } finally { if (p != IntPtr.Zero) { Marshal.DestroyStructure(p, typeof(FileInfo_)); Marshal.FreeHGlobal(p); } }
        }
    }

    /// What Steam says about one game: the number of the version of each branch, how much it takes on the disk and how much is downloaded.
    public sealed class Build { public string App, Name, Folder; public readonly Dictionary<string, long> Of = new Dictionary<string, long>(); public DateTime When, Released; public long Size, Get; public int Liked, Critics; public readonly Dictionary<string, long[]> Parts = new Dictionary<string, long[]>(); internal readonly HashSet<string> Not = new HashSet<string>();
        static long N(string s) { long v; return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v > 0 ? v : 0; } static DateTime T(string s) { long n = N(s); return n == 0 || n > 4102444800L ? DateTime.MinValue : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(n).ToLocalTime(); }
        /// One pair of the sheet. path starts at the root of the game.
        internal void Take(List<string> path, string k, string v)
        {
            int n = path.Count; if (n == 2 && path[1] == "common") { if (k == "name") Name = Library.Clean(v); else if (k == "review_percentage") Liked = (int)Math.Min(100, N(v)); else if (k == "metacritic_score") Critics = (int)Math.Min(100, N(v)); else if (k == "original_release_date" && N(v) > 0) Released = T(v); else if (k == "steam_release_date" && Released == DateTime.MinValue) Released = T(v); return; } if (n == 2 && path[1] == "config" && k == "installdir") { Folder = v; return; }
            if (n < 3 || path[1] != "depots") return; string id = path[2]; if (n == 4 && id == "branches") { if (k == "buildid") Of[path[3]] = N(v); else if (k == "timeupdated" && path[3] == "public") When = T(v); return; }
            if (!Regex.IsMatch(id, @"^\d+$")) return; if (n == 3 && (k == "depotfromapp" || k == "dlcappid" || k == "optional" && v == "1") || n == 4 && path[3] == "config" && (k == "optionaldlc" || k == "oslist" && v != "" && !v.Contains("windows") || k == "language" && v != "" && v != "english" || k == "lowviolence" && v == "1")) Not.Add(id); // what another game brings, extras, other systems and other languages
            if (n == 5 && path[3] == "manifests" && path[4] == "public") { long[] p; if (!Parts.TryGetValue(id, out p)) Parts[id] = p = new long[2]; if (k == "size") p[0] = N(v); else if (k == "download") p[1] = N(v); }
        }
        internal Build Done() { Size = Get = 0; foreach (KeyValuePair<string, long[]> p in Parts) if (!Not.Contains(p.Key)) { Size += p.Value[0]; Get += p.Value[1]; } return this; }
        internal long Now(string branch) { long v; return Of.TryGetValue(string.IsNullOrEmpty(branch) ? "public" : branch, out v) ? v : 0; }
    }

    /// Updates and installs games of Steam without its window, with SteamCMD, the program Valve itself makes for that. It comes from Valve
    /// when the person asks, runs only when it is signed by Valve, and the password is typed in its own window: this program never sees it.
    public static class Depot
    {
        internal const string Url = "https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip", Name = "steam-direto.json", Maker = "Valve Corp.|CN=Valve; O=Valve; S=Washington; C=US"; /* the package still brings the program signed in 2013, when the certificate of the company said only Valve */ const int Most = 20 << 20; internal static string Fake;
        /// The one job, kept on the disk so that it goes on after the computer is turned off. State: "down", "pause", "close" waiting for Steam to be closed, "broken", "" nothing.
        public sealed class Work { public string Account { get; set; } public string Proven { get; set; } public string App { get; set; } public string Title { get; set; } public string Lib { get; set; } public string Dir { get; set; } public string State { get; set; } public string Why { get; set; } public bool Fresh { get; set; } public bool Made { get; set; } /* the folder did not exist before */ public string Seen { get; set; } public Dictionary<string, long> Known { get; set; } public Work() { State = ""; Known = new Dictionary<string, long>(); } }
        static readonly object gate = new object(); static Process running; static bool stopping;
        static string Base { get { return Fake ?? Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location); } }
        /// SteamCMD does not open from a folder with accents in its name, so then it lives in the common folder of the computer.
        internal static string Home { get { string s = Path.Combine(Base, "steamcmd"); return Regex.IsMatch(s, @"^[\x20-\x7e]+$") ? s : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"BoxBox\steamcmd"); } }
        static string Exe { get { return Path.Combine(Home, "steamcmd.exe"); } } public static bool Here { get { return File.Exists(Exe); } }
        public static Work Read() { lock (gate) { try { string f = Path.Combine(Base, Name); if (File.Exists(f)) { Work w = Ai.Js().Deserialize<Work>(File.ReadAllText(f)); if (w != null) { w.State = w.State ?? ""; w.Known = w.Known ?? new Dictionary<string, long>(); return w; } } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new Work(); } }
        internal static Work Edit(Action<Work> change) { lock (gate) { Work w = Read(); change(w); Store.Write(Path.Combine(Base, Name), Ai.Js().Serialize(w)); return w; } }
        public static bool Busy { get { lock (gate) if (running != null) return true; Process p = Loose(); if (p == null) return false; p.Dispose(); return true; } }
        /// A SteamCMD of ours that another window of this program started and left working.
        static Process Loose() { if (!Here) return null; Process mine = null; foreach (Process p in Process.GetProcessesByName("steamcmd")) { bool ours = false; try { ours = mine == null && string.Equals(p.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase); } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { } if (ours) mine = p; else p.Dispose(); } return mine; }

        /// null when it worked; otherwise what went wrong.
        public static string Fetch(Func<bool> stop)
        {
            string zip = Path.Combine(Home, "steamcmd.baixando"), fresh = Path.Combine(Home, "novo.exe"); try
            {
                Directory.CreateDirectory(Home); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(Url); q.UserAgent = "Mozilla/5.0"; q.Timeout = 20000; q.ReadWriteTimeout = 30000; q.AllowAutoRedirect = false; using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) { if (r.StatusCode != HttpStatusCode.OK) return Lang.T("Não consegui baixar. Veja a internet e tente de novo."); using (Stream s = r.GetResponseStream()) using (FileStream f = File.Create(zip)) { byte[] b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { if (stop != null && stop()) return Lang.T("Cancelado."); f.Write(b, 0, n); if (f.Length > Most) return Lang.T("O arquivo do site mudou. Não vou usar um que não conferi."); } } }
                return Open(zip, fresh, delegate(string f) { return Seal.By(f, Maker); });
            }
            catch (WebException) { return Lang.T("Não consegui baixar. Veja a internet e tente de novo."); } catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar na pasta do Box Box."); } catch (InvalidDataException) { return Lang.T("O arquivo veio com defeito. Tente de novo."); }
            finally { foreach (string f in new string[] { zip, fresh }) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        /// Only the program itself leaves the package, and only when it is of Valve.
        internal static string Open(string zip, string fresh, Func<string, bool> real)
        {
            using (ZipArchive z = ZipFile.OpenRead(zip)) { ZipArchiveEntry e = z.GetEntry("steamcmd.exe"); if (e == null || e.Length > Most) return Lang.T("O arquivo do site mudou. Não vou usar um que não conferi."); e.ExtractToFile(fresh, true); } if (!real(fresh)) { File.Delete(fresh); return Lang.T("O programa baixado não tem a assinatura da Valve. Apaguei sem abrir."); } if (File.Exists(Exe)) File.Delete(Exe); File.Move(fresh, Exe); return null;
        }
        public static bool Erase() { Give(); if (Busy) return false; try { if (Directory.Exists(Home)) Directory.Delete(Home, true); Edit(delegate(Work w) { w.Proven = null; }); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        /// The accounts that signed in to Steam here: the name of the person and the one used to sign in.
        /// Old Steam accounts have an e-mail as their name. It never goes to the screen, where a picture sent to a friend would show it: the end of the number says which one it is, as in the library.
        internal static string Veiled(string sign, string id) { return sign.IndexOf('@') < 0 ? sign : id.Substring(Math.Max(0, id.Length - 4)); }
        internal static List<string[]> Accounts(string text) { List<string[]> l = new List<string[]>(); string sign = null, id = null; Owned.Walk(text, delegate(List<string> open, string k, string v) { if (open.Count != 2) return; if (open[1] != id) { id = open[1]; sign = null; } if (k == "AccountName") sign = Regex.Unescape(v); else if (k == "PersonaName" && sign != null && Fit(sign)) l.Add(new string[] { Regex.Unescape(v), sign, id, "" }); else if (k == "RememberPassword" && (v == "0" || v == "1")) { string[] a = l.Find(delegate(string[] x) { return x[2] == id; }); if (a != null) a[3] = v; } }); /* the last one: whether Steam still knows the password; empty when it does not say */ List<string[]> twins = l.FindAll(delegate(string[] a) { return l.FindAll(delegate(string[] b) { return b[0] == a[0]; }).Count > 1; }); foreach (string[] a in twins) a[0] += " (" + Veiled(a[1], a[2]) + ")"; /* two accounts of one person often have the same name: the one used to sign in tells them apart */ return l; }
        public static List<string[]> Accounts() { string s = Library.SteamFolder(); try { string f = s == null ? null : Path.Combine(s, @"config\loginusers.vdf"); if (f != null && File.Exists(f)) return Accounts(File.ReadAllText(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return new List<string[]>(); }
        /// It goes in a command line, so nothing there may be read as another command.
        internal static bool Fit(string account) { return Regex.IsMatch(account ?? "", @"^[A-Za-z0-9_][A-Za-z0-9_.@-]{1,63}$"); }
        internal static string Asking(IEnumerable<string> apps) { StringBuilder s = new StringBuilder("+login anonymous"), print = new StringBuilder(); foreach (string a in apps) if (Regex.IsMatch(a, @"^\d{1,10}$")) { s.Append(" +app_info_request ").Append(a); print.Append(" +app_info_print ").Append(a); } return s + " +app_info_update 1" + print + " +quit"; }
        internal static string Bringing(string app, string account, string dir, bool check)
        {
            if (!Regex.IsMatch(app ?? "", @"^\d{1,10}$") || !Fit(account) || string.IsNullOrEmpty(dir) || dir.IndexOf('"') >= 0 || dir.EndsWith("\\")) return null; return "+@ShutdownOnFailedCommand 1 +@NoPromptForPassword 1 +force_install_dir \"" + dir + "\" +login " + account + " +app_update " + app + (check ? " validate" : "") + " +quit";
        }
        /// The sheets SteamCMD prints, one after the other, among its own messages.
        internal static List<Build> Sheets(string said)
        {
            List<Build> l = new List<Build>(); MatchCollection m = Regex.Matches(said ?? "", "^\"(\\d{1,10})\"\\s*\\r?\\n\\{", RegexOptions.Multiline); for (int i = 0; i < m.Count; i++) { int from = m[i].Index, to = i + 1 < m.Count ? m[i + 1].Index : said.Length; Build b = new Build { App = m[i].Groups[1].Value }; Owned.Walk(said.Substring(from, to - from), delegate(List<string> open, string k, string v) { if (open.Count > 0 && open[0] == b.App) b.Take(open, k, v); }); if (b.Of.Count > 0 || b.Name != null) l.Add(b.Done()); } return l;
        }
        /// How it ended. null: it is in place.
        internal static string Ended(string said, string app)
        {
            if (Regex.IsMatch(said, @"Success! App '" + app + @"' (?:fully installed|already up to date)", RegexOptions.IgnoreCase)) return null;
            if (Regex.IsMatch(said, @"Rate Limit Exceeded", RegexOptions.IgnoreCase)) return Lang.T("A Steam pediu para esperar, porque houve muitas entradas seguidas. Tente daqui a meia hora."); if (Regex.IsMatch(said, @"No subscription", RegexOptions.IgnoreCase)) return Lang.T("A conta escolhida não tem este jogo."); if (Regex.IsMatch(said, @"Not enough (?:free )?disk space|disk (?:space|full)|0x[0-9a-f]*202\b", RegexOptions.IgnoreCase)) return Lang.T("Falta espaço no disco.");
            if (Regex.IsMatch(said, @"Login Failure|Invalid Password|Cached credentials not found|password:|Account Logon Denied|Two-factor|not logged (?:on|in)|Expired|FAILED \((?:Access Denied|Invalid Login|No match)", RegexOptions.IgnoreCase)) return Login; if (Regex.IsMatch(said, @"No Connection|Timed? ?out|Timeout|Service Unavailable", RegexOptions.IgnoreCase)) return Lang.T("A Steam não respondeu. Veja a internet e tente de novo.");
            Match e = Regex.Match(said, @"ERROR! ([^\r\n]{4,160})"); return e.Success ? Lang.T("A Steam disse: ") + e.Groups[1].Value : Lang.T("Parou antes do fim. Dá para continuar de onde estava.");
        }
        internal static readonly string Login = Lang.T("A entrada na Steam venceu ou ainda não foi feita. Toque em Entrar.");
        internal static readonly TimeSpan Quiet = TimeSpan.FromMinutes(6);

        static string Run(string how, TimeSpan most)
        {
            if (!Seal.By(Exe, Maker)) throw new InvalidOperationException(Lang.T("O SteamCMD deste computador não tem mais a assinatura da Valve. Não vou abrir. Apague e baixe de novo.")); StringBuilder said = new StringBuilder(); ProcessStartInfo i = new ProcessStartInfo(Exe, how); i.WorkingDirectory = Home; i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = i.RedirectStandardInput = true; i.StandardOutputEncoding = Encoding.UTF8;
            using (Process p = new Process()) { p.StartInfo = i; p.OutputDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (said) if (said.Length < 40 << 20) said.Append(e.Data).Append('\n'); }; if (Busy) throw new InvalidOperationException(Lang.T("O SteamCMD já está trabalhando. Espere terminar.")); lock (gate) { if (running != null) throw new InvalidOperationException(Lang.T("O SteamCMD já está trabalhando. Espere terminar.")); p.Start(); running = p; stopping = false; if (alone && gaveUp) Kill(p); } try { p.StandardInput.Close(); /* a question gets no answer, instead of waiting for ever */ p.BeginOutputReadLine(); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } if (most == TimeSpan.Zero) p.WaitForExit(); else if (!p.WaitForExit((int)most.TotalMilliseconds)) { Kill(p); p.WaitForExit(5000); throw new InvalidOperationException(Lang.T("A Steam não respondeu. Veja a internet e tente de novo.")); } p.WaitForExit(); } finally { lock (gate) running = null; } } lock (said) return said.ToString();
        }
        static void Kill(Process p) { try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }
        /// What is out of date, asked without an account and without opening the store. The answer is of now, and not of the last time Steam was open.
        public static List<Build> Ask(List<string> apps)
        {
            List<Build> all = new List<Build>(); for (int at = 0; at < apps.Count && !(alone && gaveUp); at += 40) { List<string> some = apps.GetRange(at, Math.Min(40, apps.Count - at)); for (int again = 0; again < 2 && some.Count > 0 && !(alone && gaveUp); again++) { List<Build> got = Sheets(Run(Asking(some), Quiet)); all.AddRange(got); some.RemoveAll(delegate(string a) { return got.Exists(delegate(Build b) { return b.App == a; }); }); } } /* the first time it may only fetch the sheet, and show it the second */ return all;
        }
        /// The look nobody clicked for. It gives its place to anything that was asked, and to a game. -1: it gave up in the middle.
        static volatile bool alone, gaveUp;
        public static int CheckAlone(List<Loads.Load> games) { lock (gate) { if (alone || running != null) return -1; gaveUp = false; alone = true; } try { int n = Check(games); return gaveUp ? -1 : n; } catch (InvalidOperationException) { if (gaveUp) return -1; throw; } finally { alone = false; } }
        public static void Give() { if (!alone) return; gaveUp = true; Process p; lock (gate) p = running; if (p != null) Kill(p); for (int i = 0; i < 50 && alone; i++) System.Threading.Thread.Sleep(100); }
        /// It comes together with the first thing that needs it. One that is no longer as Valve signed it is changed. null: it is here.
        public static string Need() { return Here && Seal.By(Exe, Maker) ? null : Fetch(null); }
        public static int Check(List<Loads.Load> games) { List<string> l = new List<string>(); foreach (Loads.Load g in games) if (g.Source == "Steam" && g.App != null) l.Add(g.App); if (l.Count == 0) return 0; List<Build> got = Ask(l); if (alone && gaveUp || got.Count == 0) throw new InvalidOperationException(Lang.T("A Steam não respondeu. Veja a internet e tente de novo.")); Edit(delegate(Work w) { foreach (Build b in got) foreach (Loads.Load g in games) if (g.App == b.App && b.Now(g.Branch) > 0) w.Known[b.App] = b.Now(g.Branch); w.Seen = Store.Stamp(DateTime.Now); }); return got.Count; }
        /// A game that Steam still calls ready, but whose version is not the one it is giving now.
        internal static void Mark(List<Loads.Load> l, Work w) { foreach (Loads.Load x in l) { long v; if (x.Source != "Steam") continue; if (x.Ready && x.Build > 0 && w.Known.TryGetValue(x.App, out v) && v > x.Build) x.State = "old"; if (x.App == w.App && w.State != "") { x.Direct = true; x.State = w.State == "down" ? x.State == "build" || x.State == "check" ? x.State : "down" : w.State == "close" ? "close" : w.State; } } }

        /// The sheet of one game that Steam left on this disk the last time it was open: when it came out, what people thought and how big it is.
        public static Build OnDisk(string app) { Build b = new Build { App = app }; string s = Library.SteamFolder(); return s != null && Owned.Find(s, app, b.Take) ? b.Done() : null; }

        /// Opens the window of SteamCMD for the person to sign in. The password goes from the keyboard to Valve; nothing here reads that window.
        public static bool SignIn(string account)
        {
            Give(); if (!Fit(account) || Busy || !Seal.By(Exe, Maker)) return false; ProcessStartInfo i = new ProcessStartInfo(Exe, "+login " + account + " +quit"); i.WorkingDirectory = Home; i.UseShellExecute = true; Process p = Process.Start(i); if (p == null) return false; using (p) p.WaitForExit(); return Prove(account);
        }
        /// Signs in again with what SteamCMD kept, to know that it works.
        static bool Prove(string account) { string s = Run("+@ShutdownOnFailedCommand 1 +@NoPromptForPassword 1 +login " + account + " +quit", Quiet); bool ok = Ended(s, "0") != Login && Regex.IsMatch(s, @"Waiting for user info\.\.\.\s*OK|Logged in OK", RegexOptions.IgnoreCase); Edit(delegate(Work w) { w.Account = account; w.Proven = ok ? account : null; }); return ok; }

        static string Card(string folder, string app) { return Path.Combine(folder, "steamapps", "appmanifest_" + app + ".acf"); }
        /// Starts or goes on. lib: the folder of Steam where the game lives. It comes back at the end, so it is called away from the window. null: done.
        public static string Bring(string app, string title, string lib, string dir, bool fresh, bool check)
        {
            Give(); Work was = Read(); if (was.Proven == null) return Login; if (Haul.Busy) return Lang.T("Já estou mudando um jogo de disco. Espere terminar."); if (Loads.Open) return Lang.T("Feche a Steam primeiro. Com as duas abertas, uma apaga o trabalho da outra."); if (!Regex.IsMatch(dir ?? "", "^[^\\\\/:*?\"<>|]{1,120}$") || dir.Trim('.', ' ') == "" || !Directory.Exists(Path.Combine(lib, "steamapps"))) return Lang.T("Não achei a pasta da Steam nesse disco."); if (was.State != "" && was.App != app) return Lang.T("Termine antes o que já começou: ") + was.Title + ".";
            string to = Path.Combine(lib, @"steamapps\common", dir); bool made = was.App == app && was.Lib == lib ? was.Made : !Directory.Exists(to); string how = Bringing(app, was.Proven, to, check || Behind(lib, to, app)); if (how == null) return Lang.T("Não achei a pasta da Steam nesse disco."); Edit(delegate(Work w) { w.App = app; w.Title = title; w.Lib = lib; w.Dir = dir; w.Fresh = fresh; w.Made = made; w.State = "down"; w.Why = null; }); string bad; try { Seed(lib, to, app); string said = Run(how, TimeSpan.Zero); bool halt; lock (gate) halt = stopping; bad = Ended(said, app); if (bad != null && halt) { Edit(delegate(Work w) { w.State = "pause"; w.Why = null; }); return null; } }
            catch (InvalidOperationException e) { bad = e.Message; } catch (IOException e) { bad = Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { bad = Lang.T("O Windows não deixou gravar na pasta da Steam."); } catch (System.ComponentModel.Win32Exception) { bad = Lang.T("O Windows não deixou abrir o SteamCMD."); }
            if (bad != null) { Edit(delegate(Work w) { w.State = "pause"; w.Why = bad; }); return bad; } return Finish();
        }
        /// SteamCMD needs to know what is already there, or it would look at every byte again.
        internal static void Seed(string lib, string to, string app) { string own = Card(lib, app), copy = Card(to, app); if (Behind(lib, to, app)) File.Delete(copy); Directory.CreateDirectory(Path.GetDirectoryName(copy)); if (File.Exists(own) && !File.Exists(copy)) File.Copy(own, copy); }
        /// Steam touched the game after SteamCMD stopped, so what SteamCMD remembers is no longer true: it starts from the note of Steam, looking at every file.
        internal static bool Behind(string lib, string to, string app) { string own = Card(lib, app), copy = Card(to, app); return File.Exists(own) && File.Exists(copy) && File.GetLastWriteTimeUtc(own) > File.GetLastWriteTimeUtc(copy).AddSeconds(2); }
        /// Gives up what was started. A folder that only this download made goes away; a game that was already there stays, and Steam puts it right by checking the files.
        public static string Drop()
        {
            Give(); if (Busy) return Lang.T("O SteamCMD já está trabalhando. Espere terminar."); Work w = Read(); if (w.App == null) return null; string to = Path.Combine(w.Lib ?? "", @"steamapps\common", w.Dir ?? ""); try { if (!string.IsNullOrEmpty(w.Lib) && Regex.IsMatch(w.Dir ?? "", "^[^\\\\/:*?\"<>|]{1,120}$") && w.Dir.Trim('.', ' ') != "") { if (w.Made && !File.Exists(Card(w.Lib, w.App))) { if (Directory.Exists(to)) Directory.Delete(to, true); } else if (File.Exists(Card(to, w.App))) { foreach (string d in new string[] { "downloading", "temp" }) { string x = Path.Combine(to, "steamapps", d); if (Directory.Exists(x)) Directory.Delete(x, true); } File.Delete(Card(to, w.App)); Empty(Path.Combine(to, "steamapps")); } } }
            catch (IOException e) { return Lang.T("Não consegui apagar tudo: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar na pasta da Steam."); } Edit(delegate(Work x) { x.State = ""; x.Why = null; x.App = x.Title = x.Lib = x.Dir = null; }); return w.Made ? Lang.T("Cancelado, e o que tinha vindo saiu do disco.") : Lang.T("Cancelado. Toque em Conferir arquivos em ") + w.Title + Lang.T(", para a Steam deixar o jogo inteiro.");
        }
        /// Hands the game to Steam: the note SteamCMD wrote goes to where Steam looks for it. Only with Steam closed, because it writes over these notes when it closes.
        public static string Finish()
        {
            using (Mutex one = new Mutex(false, "BoxBox.SteamDireto.Terminar")) { bool mine = false; try { try { mine = one.WaitOne(15000); } catch (AbandonedMutexException) { mine = true; } return mine ? Finish_() : null; } finally { if (mine) one.ReleaseMutex(); } }
        }
        /// Steam was closed after everything came: it is handed over without a click. The window looks while it shows the downloads, and the program near the clock now and then.
        public static bool Waiting { get { return Read().State == "close" && !Busy && !Loads.Open; } }
        static string Finish_()
        {
            Work w = Read(); if (w.App == null) return null; if (Loads.Open) { Edit(delegate(Work x) { x.State = "close"; }); return Lang.T("Está tudo no disco. Quando você fechar a Steam, eu termino sozinho, para ela reconhecer."); }
            try { string bad = Hand(w.Lib, w.Dir, w.App, Library.SteamFolder()); Edit(delegate(Work x) { x.State = bad == null ? "" : "pause"; x.Why = bad; if (bad == null) { x.Known.Remove(w.App); x.App = x.Title = x.Lib = x.Dir = null; } }); return bad; } catch (IOException e) { Edit(delegate(Work x) { x.State = "close"; }); return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { Edit(delegate(Work x) { x.State = "close"; }); return Lang.T("O Windows não deixou gravar na pasta da Steam."); }
        }
        internal static string Hand(string lib, string dir, string app, string steam)
        {
            string to = Path.Combine(lib, @"steamapps\common", dir), from = Card(to, app), own = Card(lib, app); if (!File.Exists(from)) return Lang.T("Parou antes do fim. Dá para continuar de onde estava."); string t = File.ReadAllText(from); Loads.Load l = Loads.Card(t); if (l == null || l.App != app || !l.Ready) return Lang.T("Parou antes do fim. Dá para continuar de onde estava.");
            t = Regex.Replace(t, "(\"installdir\"\\s+\")[^\"]*(\")", delegate(Match m) { return m.Groups[1].Value + dir + m.Groups[2].Value; }); if (steam != null) t = Regex.Replace(t, "(\"LauncherPath\"\\s+\")[^\"]*(\")", delegate(Match m) { return m.Groups[1].Value + Path.Combine(steam, "steam.exe").Replace("\\", "\\\\") + m.Groups[2].Value; });
            Store.Put(own, Encoding.UTF8.GetBytes(t), false); /* on the disk before the other one goes */ File.Delete(from); Empty(Path.GetDirectoryName(from)); return null;
        }
        /// Only folders with nothing inside go away: a game may have one with the same name.
        static void Empty(string d) { if (!Directory.Exists(d)) return; foreach (string s in Directory.GetDirectories(d)) Empty(s); if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d); }
        /// Real pause: it closes SteamCMD, and what came stays where it is.
        public static void Pause() { Process p; lock (gate) { p = running; stopping = true; } if (p != null) Kill(p); else { p = Loose(); if (p != null) { Kill(p); p.Dispose(); } } }
        /// Something that was going when the computer was turned off is only stopped, and never said to be coming.
        internal static Work Settle() { Work w = Read(); return w.State == "down" && !Busy ? Edit(delegate(Work x) { x.State = "pause"; }) : w; }
        /// How far the job is, from what SteamCMD writes: the same notes and the same diary as Steam.
        internal static Loads.Load Look(Work w)
        {
            if (w.App == null || w.State == "") return null; string to = Path.Combine(w.Lib, @"steamapps\common", w.Dir), t = Loads.Tail(Card(to, w.App), 1 << 20); Loads.Load l = t == "" ? null : Loads.Card(t); if (l == null) l = new Loads.Load { App = w.App, Source = "Steam", Name = w.Title }; l.Name = w.Title ?? l.Name; l.Folder = to; List<Loads.Load> one = new List<Loads.Load> { l }; if (w.State == "down") Loads.Merge(one, Loads.Tail(Path.Combine(Home, @"logs\content_log.txt"), 1 << 18), true); Mark(one, w); return l;
        }
        internal static double Rate() { return Loads.Rate(Loads.Tail(Path.Combine(Home, @"logs\content_log.txt"), 1 << 18), DateTime.Now); }
    }
}
