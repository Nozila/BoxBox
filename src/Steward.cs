using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What the part with permission wrote down about its own updates, in its own folder: ordinary programs read it and cannot change it. Times are UTC.
    public sealed class StewardNote { public string Tried { get; set; } public string Since { get; set; } /* the first of the tries that did not get an answer, in a row */ public int Fails { get; set; } /* in a row, of what is not the internet */ public string Why { get; set; } public string Refused { get; set; } /* was put in place and did not answer: never again */ public string From { get; set; } public string To { get; set; } public string When { get; set; } }

    /// The part with permission renews itself after the first yes. Ordinary programs can only knock: they start a task that takes no argument, reads nothing of theirs and runs as the system,
    /// so neither the variables, the proxy, the certificates nor the temporary folder of the person reach it. Everything it puts in place comes from the address written here,
    /// is checked against the fingerprints of the same release, and has a higher number than what is there.
    sealed class Steward
    {
        public const string Task = @"BoxBox\Parte", Mode = "--renew-part", Alive = "--part-alive", Name = "parte.json"; /* the answer is part of the agreement between versions and never changes */ internal const int Answer = 41;
        const string List = "https://api.github.com/repos/Nozila/BoxBox/releases?per_page=10", Files = "https://github.com/Nozila/BoxBox/releases/download/", Exe = "BoxBox.exe", Sums = "SHA256SUMS.txt", Signed = Exe + ".assinatura";
        /// The public half of a key of the owner, in the XML of .NET. Empty: no signature is asked for. With one, a release without a good signature is refused, whoever published it.
        const string Owner = "";
        internal const long MostText = 4 << 20, MostExe = 200L << 20; const int Hops = 4, Tries = 3; static readonly string[] Hosts = { "github.com", "api.github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com" };

        /// Why it stopped. The word is kept in the note, and Said turns it into a sentence.
        internal sealed class Stop : Exception { public readonly string Why; public Stop(string why) : base(why) { Why = why; } }
        internal sealed class Web { public int Code; public string Place; public byte[] Body; }
        internal sealed class Offer { public string Tag, Print; public Version Number; public bool Sign; }

        // ---- what the tests put a pretend one in the place of
        readonly string home; internal Func<string, long, Web> Get = Ask; internal Func<bool> Busy; internal Func<string, bool> Answers = Replies, Safe = Firm; internal Func<string, string[]> Who = Card; internal Action Between = delegate { }; internal Func<DateTime> Clock = delegate { return DateTime.UtcNow; }; internal string Key = Owner;
        public Steward(string folder) { home = folder; Busy = delegate { return Taken(To); }; }
        string To { get { return Path.Combine(home, Exe); } } string Was { get { return Path.Combine(home, "BoxBox-antes.exe"); } } string Room { get { return Path.Combine(home, "nova"); } } string Next { get { return Path.Combine(Room, Exe); } }

        // ---- the elevated side
        /// Runs as the system, started by the task. Whatever was written after the mode is not looked at.
        internal static int Run()
        {
            using (WindowsIdentity me = WindowsIdentity.GetCurrent()) if (!me.IsSystem) return 1; // opened by hand it does nothing
            try { SetDefaultDllDirectories(0xA00); } catch (EntryPointNotFoundException) { } // libraries only from Windows and from its own folder, never from the path or the current one
            string why = new Steward(Setup.New).Turn(); return why == null ? 0 : 2;
        }
        [DllImport("kernel32")] static extern bool SetDefaultDllDirectories(uint flags);
        /// One knock. null: a new one is in place. Otherwise why not; "cedo", "jogo" and "nada" are not failures.
        internal string Turn()
        {
            if (!Safe(home) || !Plain()) return "pasta"; FileStream one; try { one = new FileStream(Path.Combine(home, "parte.trava"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { return "outra"; } catch (UnauthorizedAccessException) { return "pasta"; }
            using (one)
            {
                StewardNote n = Read(home); if (!Due(n, Clock())) return "cedo"; if (Busy()) return "jogo"; n.Tried = Store.Stamp(Clock()); if (!Keep(home, n)) return "disco"; // without the note there would be no limit
                string why; try { why = Work(n); } catch (Stop e) { why = e.Why; } catch (WebException) { why = "rede"; } catch (IOException) { why = "disco"; } catch (UnauthorizedAccessException) { why = "disco"; } catch (CryptographicException) { why = "assinatura"; }
                if (why == null || why == "nada") { n.Fails = 0; n.Since = null; if (why == null || n.Why != "resposta") n.Why = null; /* the one that did not answer is still the newest */ } else if (why != "jogo") { n.Why = why; if (why == "rede") n.Since = n.Since ?? Store.Stamp(Clock()); else { n.Fails++; n.Since = null; } } Keep(home, n); return why;
            }
        }
        /// However many times they knock, it looks once an hour.
        internal static bool Due(StewardNote n, DateTime now) { DateTime t = Store.Time(n.Tried); return t == DateTime.MinValue || t > now || (now - t).TotalHours >= 1; }
        string Work(StewardNote n)
        {
            Version have = Flat(Who(To)[1]); if (have == null) throw new Stop("versao"); Offer o = Choose(Encoding.UTF8.GetString(Bring(List, MostText)), have, Flat(n.Refused)); if (o == null) return "nada";
            string at = Files + o.Tag + "/", print = Line(Encoding.ASCII.GetString(Bring(at + Sums, 65536))); if (print == null || o.Print != null && o.Print != print) throw new Stop("soma"); // the page and the list have to say the same
            if (Key != "" && (!o.Sign || !Vouched(Key, o.Tag, print, Encoding.ASCII.GetString(Bring(at + Signed, 65536))))) throw new Stop("assinatura");
            if (!Plain()) throw new Stop("pasta"); if (!File.Exists(Next) || Print(Next) != print) /* it may be there already, from a try that a game interrupted */
            {
                byte[] b = Bring(at + Exe, MostExe); if (Hash(b) != print) throw new Stop("soma"); Directory.CreateDirectory(Room); if (File.Exists(Next)) File.Delete(Next); if (!Plain()) throw new Stop("pasta"); using (FileStream f = new FileStream(Next, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { f.Write(b, 0, b.Length); f.Flush(true); }
            }
            Between(); if (!Plain() || Print(Next) != print) { Gone(Next); throw new Stop("trocado"); } string[] who = Who(Next); Version now = Flat(who[1]); if (who[0] != "Box Box" || now == null || now != o.Number || now <= have) { Gone(Next); throw new Stop("versao"); }
            if (Busy()) return "jogo"; Gone(Was); Swap(); bool good = false; try { good = Print(To) == print && Answers(To); } catch (IOException) { } catch (UnauthorizedAccessException) { } // the antivirus may have taken it
            if (!good) { n.Refused = now.ToString(); if (!Back()) throw new Stop("preso"); throw new Stop("resposta"); } n.From = have.ToString(); n.To = now.ToString(); n.When = Store.Stamp(Clock()); return null;
        }
        /// One step for Windows, also with this very program running from there: the old file only changes its name.
        void Swap() { try { File.Replace(Next, To, Was, true); } catch (IOException) { if (!File.Exists(To) && File.Exists(Was)) File.Move(Was, To); throw; } }
        bool Back() { for (int i = 0; i < 20; i++) try { if (File.Exists(Was)) { if (File.Exists(To)) { if (File.Exists(Next)) File.Delete(Next); File.Move(To, Next); } File.Move(Was, To); } Gone(Next); return true; } catch (IOException) { Thread.Sleep(300); } catch (UnauthorizedAccessException) { Thread.Sleep(300); } return false; }
        static void Gone(string f) { try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        // ---- the internet
        internal static bool Allowed(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.Port == 443 && u.UserInfo == "" && Array.IndexOf(Hosts, u.Host) >= 0; }
        /// Each step of the way is looked at, and not only the first.
        byte[] Bring(string url, long most)
        {
            for (int i = 0; i <= Hops; i++) { if (!Allowed(url)) throw new Stop("host"); Web r = Get(url, most); if (r.Code >= 301 && r.Code <= 308 && r.Code != 304) { Uri to; if (r.Place == null || !Uri.TryCreate(new Uri(url), r.Place, out to)) throw new Stop("rede"); url = to.AbsoluteUri; continue; } if (r.Code != 200 || r.Body == null) throw new Stop("rede"); if (r.Body.LongLength > most) throw new Stop("tamanho"); return r.Body; } throw new Stop("host");
        }
        /// Straight to the address, with no proxy, no password and the certificates of the computer.
        static Web Ask(string url, long most)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; ServicePointManager.ServerCertificateValidationCallback = null; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Proxy = null; q.AllowAutoRedirect = false; q.UserAgent = "BoxBox"; q.Timeout = q.ReadWriteTimeout = 30000; HttpWebResponse r; try { r = (HttpWebResponse)q.GetResponse(); } catch (WebException e) { r = e.Response as HttpWebResponse; if (r == null) throw; }
            using (r) { Web w = new Web { Code = (int)r.StatusCode, Place = r.Headers["Location"] }; if (w.Code != 200) return w; if (r.ContentLength > most) throw new Stop("tamanho"); using (Stream s = r.GetResponseStream()) w.Body = Take(s, most, 900); return w; }
        }
        internal static byte[] Take(Stream s, long most, int seconds) { Stopwatch t = Stopwatch.StartNew(); using (MemoryStream m = new MemoryStream()) { byte[] b = new byte[81920]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { if (m.Length + n > most) throw new Stop("tamanho"); if (t.Elapsed.TotalSeconds > seconds) throw new Stop("rede"); m.Write(b, 0, n); } return m.ToArray(); } }

        // ---- what is published
        internal static Version Flat(string s) { Version v; return System.Version.TryParse(s ?? "", out v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null; }
        static object Of(object o, string k) { Dictionary<string, object> d = o as Dictionary<string, object>; object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
        /// The highest one that is out and above what is here. The addresses are made from the number, and never read from the answer.
        internal static Offer Choose(string json, Version have, Version refused)
        {
            Offer best = null; object[] all; try { all = new JavaScriptSerializer { MaxJsonLength = (int)MostText }.DeserializeObject(json) as object[]; } catch (ArgumentException) { all = null; } catch (InvalidOperationException) { all = null; } if (all == null) throw new Stop("rede");
            foreach (object o in all)
            {
                string tag = Of(o, "tag_name") as string; if (tag == null || !Regex.IsMatch(tag, @"\Av\d{1,5}(\.\d{1,5}){1,2}\z") || !(Of(o, "draft") is bool) || (bool)Of(o, "draft") || !(Of(o, "published_at") is string)) continue; Version v = Flat(tag.Substring(1)); if (v <= have || v == refused || best != null && v <= best.Number) continue;
                bool exe = false, sums = false; Offer x = new Offer { Tag = tag, Number = v }; foreach (object a in Of(o, "assets") as object[] ?? new object[0]) { string n = Of(a, "name") as string, p = Of(a, "digest") as string; if (n == Sums) sums = true; else if (n == Signed) x.Sign = true; else if (n == Exe) { exe = true; if (p != null && p.StartsWith("sha256:", StringComparison.Ordinal)) x.Print = p.Substring(7).ToLowerInvariant(); } } if (exe && sums) best = x;
            }
            return best;
        }
        /// The fingerprint of the program in the list of the release. Two lines about it are as bad as none.
        internal static string Line(string sums) { string r = null; foreach (string l in sums.Split('\n')) { Match m = Regex.Match(l.TrimEnd('\r', ' '), @"\A([0-9a-fA-F]{64})[ \t]+\*?BoxBox\.exe\z"); if (!m.Success) continue; if (r != null) return null; r = m.Groups[1].Value.ToLowerInvariant(); } return r; }
        static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); } static string Hash(byte[] b) { using (SHA256 h = SHA256.Create()) return Hex(h.ComputeHash(b)); }
        static string Print(string file) { using (SHA256 h = SHA256.Create()) using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) return Hex(h.ComputeHash(f)); }
        /// What is signed: three lines, with the number too, so that an old program with a good signature cannot come back under a new number. RSA with SHA-256 (PKCS 1), in base64: what "openssl dgst -sha256 -sign" writes.
        internal static string Sworn(string tag, string print) { return "BoxBox\n" + tag + "\n" + print + "\n"; }
        internal static bool Vouched(string key, string tag, string print, string signature) { byte[] s; try { s = Convert.FromBase64String(signature.Trim()); } catch (FormatException) { return false; } using (RSACryptoServiceProvider r = new RSACryptoServiceProvider()) { r.PersistKeyInCsp = false; r.FromXmlString(key); return r.VerifyData(Encoding.ASCII.GetBytes(Sworn(tag, print)), "SHA256", s); } }
        static string[] Card(string file) { FileVersionInfo v = FileVersionInfo.GetVersionInfo(file); return new string[] { v.ProductName, v.FileVersion }; }

        // ---- the folder
        static bool Link(string p) { try { return (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0; } catch (FileNotFoundException) { return false; } catch (DirectoryNotFoundException) { return false; } }
        /// Nothing it reads or writes is a detour to another place.
        bool Plain() { foreach (string p in new string[] { home, To, Was, Room, Next, Path.Combine(home, Name), Path.Combine(home, Name + ".nova"), Path.Combine(home, "parte.trava") }) if (Link(p)) return false; return true; }
        /// Only administrators and Windows can write there, and no folder above it is a detour.
        internal static bool Firm(string folder) { return Firm(folder, Path.Combine(folder, Exe)); }
        internal static bool Firm(string folder, params string[] files)
        {
            try { for (DirectoryInfo d = new DirectoryInfo(folder); d.Parent != null; d = d.Parent) if (Link(d.FullName)) return false; if (!Closed(new DirectoryInfo(folder).GetAccessControl())) return false; foreach (string f in files) if (Link(f) || File.Exists(f) && !Closed(new FileInfo(f).GetAccessControl())) return false; return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        static bool Trusted(IdentityReference who) { return Array.IndexOf(new string[] { "S-1-5-18", "S-1-5-32-544", "S-1-3-0", "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464" }, who.Value) >= 0; } // Windows, administrators, whoever creates (who has to be one of the others) and the installer of Windows
        internal static bool Closed(FileSystemSecurity s)
        {
            const long write = 0x500D0156; /* any way of writing, erasing, changing the rules or taking it over, also in the short form */ if (!Trusted(s.GetOwner(typeof(SecurityIdentifier)))) return false; foreach (FileSystemAccessRule r in s.GetAccessRules(true, true, typeof(SecurityIdentifier))) if (r.AccessControlType == AccessControlType.Allow && ((long)(uint)(int)r.FileSystemRights & write) != 0 && !Trusted(r.IdentityReference)) return false; return true;
        }

        // ---- the computer
        /// A game in any session, or the part with permission looking after the card: it is never stopped for this.
        static bool Taken(string helper) { int me; using (Process p = Process.GetCurrentProcess()) me = p.Id; foreach (Process p in Process.GetProcesses()) using (p) { if (p.Id == me) continue; string f = ThrottleStop.PathOf(p.Id); if (f != null && (string.Equals(f, helper, StringComparison.OrdinalIgnoreCase) || Library.Looks(f))) return true; } return false; }
        static bool Replies(string exe)
        {
            ProcessStartInfo i = new ProcessStartInfo(exe, Alive) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) }; try { using (Process p = Process.Start(i)) { if (p.WaitForExit(180000)) return p.ExitCode == Answer; try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { } return false; } } catch (System.ComponentModel.Win32Exception) { return false; }
        }
        /// The new one shows that it opens here and that its turn goes round, with no card behind it: nothing is ordered or even read from the card for this.
        internal static int Live() { GpuHand hand = new GpuHand(new Nobody(), null, null); using (GpuLink l = new GpuLink("BoxBox.Parte." + Guid.NewGuid().ToString("N"), true)) { l[GpuLink.Leave] = 1; GpuServe.Run(l, hand, new Nobody(), delegate { return false; }, delegate { return false; }, delegate { }, delegate { return 0; }, delegate { }); } return hand.Any || Xml(@"C:\x.exe", Mode, "PT1H", 7).Length == 0 ? 1 : Answer; }
        sealed class Nobody : IChip { public int Shift(int v) { return 0; } public int Limit(int v) { return 0; } public int Memory(int v) { return 0; } public int Watts(int v) { return 0; } public int Warm(int v) { return 0; } public int Blow(FanLine l) { return 0; } public void Calm() { } public bool Holds(string p) { return true; } public int Draw(string p) { return 0; } public int Undraw() { return 0; } public int Use() { return 0; } public void Close() { } }

        // ---- the note
        public static StewardNote Read(string folder) { try { string f = Path.Combine(folder, Name); if (File.Exists(f)) using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return new JavaScriptSerializer().Deserialize<StewardNote>(r.ReadToEnd()) ?? new StewardNote(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new StewardNote(); }
        internal static bool Keep(string folder, StewardNote n) { string f = Path.Combine(folder, Name), t = f + ".nova"; try { File.WriteAllText(t, new JavaScriptSerializer().Serialize(n), new UTF8Encoding(false)); if (File.Exists(f)) File.Replace(t, f, null, true); else File.Move(t, f); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        // ---- made once, at the first yes
        /// As the system, and not as the person: what a person can change of their own Windows (variables, proxy, certificates) does not reach it.
        internal static string Xml(string exe, string mode, string limit, int priority)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Triggers/><Principals><Principal id=\"Author\"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><ExecutionTimeLimit>" + limit + "</ExecutionTimeLimit><Priority>" + priority + "</Priority></Settings><Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(exe) + "</Command><Arguments>" + mode + "</Arguments><WorkingDirectory>" + System.Security.SecurityElement.Escape(Path.GetDirectoryName(exe)) + "</WorkingDirectory></Exec></Actions></Task>";
        }
        /// Windows and administrators do anything with the task; who is using the computer reads and starts it, and nothing else.
        internal const string Rules = "D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;0x1200a9;;;IU)";
        /// Throws when Windows does not take it.
        internal static void Register(string task, string xml) { object s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); Type y = s.GetType(); y.InvokeMember("Connect", BindingFlags.InvokeMethod, null, s, new object[0]); object top = y.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, s, new object[] { "\\" }); top.GetType().InvokeMember("RegisterTask", BindingFlags.InvokeMethod, null, top, new object[] { task, xml, 6, null, null, 5, Rules }); }
        /// Runs elevated, inside Prepare. Without it everything else still works, and the next version asks again.
        internal static void Settle(string folder)
        {
            try
            {
                if (!Firm(folder)) { Gone(Path.Combine(folder, Name)); return; } Register(Task, Xml(Path.Combine(folder, Exe), Mode, "PT1H", 7)); StewardNote n = Read(folder); Keep(folder, new StewardNote { From = n.From, To = n.To, When = n.When });
            }
            catch (Exception) { Gone(Path.Combine(folder, Name)); }
        }

        // ---- the ordinary side: it decides when to knock and what to tell, and nothing more
        const string Off = "parte-sozinha.nao", Told = "parte-ultimo-pedido.txt";
        /// The note is made with the task, so a part of before, which cannot renew itself, does not have it.
        public static bool Knows(string part) { return File.Exists(Path.Combine(part, Name)); }
        public static bool On(string folder) { return !File.Exists(Path.Combine(folder, Off)); }
        public static bool On(string folder, bool on) { string f = Path.Combine(folder, Off); try { if (on) File.Delete(f); else File.WriteAllText(f, ""); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        public static bool Asked(string folder) { return File.Exists(Path.Combine(folder, Told)); }
        public static void Ask(string folder) { try { File.WriteAllText(Path.Combine(folder, Told), ""); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// Three failures in a row, a version that did not answer here, or a week without an answer from the internet: only then the person is called.
        internal static bool Stuck(StewardNote n, DateTime utc) { DateTime t = Store.Time(n.Since); return n.Fails >= Tries || n.Why == "resposta" || t != DateTime.MinValue && (utc - t).TotalDays >= 7; }
        /// Why the button shows, "" when it does not. works: the installed part serves; there: some part is installed; lacks: something of this version is missing in it; asked: the last request was already made.
        internal static string Need(bool works, bool there, bool knows, bool lacks, bool alone, bool stuck, bool asked)
        {
            if (!works) return there ? "last" : "first"; if (!alone) return lacks ? "off" : ""; if (!knows) return asked ? "" : "last"; return lacks && stuck ? "stuck" : "";
        }
        /// Whether it is worth knocking: the part is older than the program, and nothing is going on.
        internal static bool Worth(bool knows, bool alone, string mine, string part, bool game, bool others) { Version a = Flat(mine), b = Flat(part); return knows && alone && a != null && b != null && b < a && !game && !others; }
        internal static string Said(string why)
        {
            switch (why) { case "rede": return Lang.T("há dias não consigo falar com o GitHub."); case "host": return Lang.T("o GitHub mandou para um endereço que não é dele."); case "tamanho": return Lang.T("o arquivo veio maior do que devia."); case "soma": return Lang.T("o arquivo baixado não é igual ao publicado."); case "trocado": return Lang.T("o arquivo mudou depois de conferido."); case "assinatura": return Lang.T("a assinatura da versão nova não confere."); case "versao": return Lang.T("o arquivo publicado não é a versão que ele diz ser."); case "resposta": return Lang.T("a versão nova não respondeu neste computador, e voltei para a anterior."); case "preso": return Lang.T("outro programa segurou o arquivo, talvez o antivírus."); default: return Lang.T("o Windows não deixou gravar."); }
        }
        /// The quiet line of the settings.
        internal static string Story(StewardNote n, bool knows, bool alone, string part, DateTime utc)
        {
            string s = Lang.T("Versão instalada: ") + part + "."; if (!knows) return s + " " + Lang.T("Ela ainda não sabe se atualizar. Um último Liberar resolve."); DateTime t = Store.Time(n.When); if (t != DateTime.MinValue && n.From != null) s = Lang.T("Última troca sozinha: da ") + Short(n.From) + Lang.T(" para a ") + Short(n.To) + ", " + BoxBox.Clock.When(t.ToLocalTime(), utc.ToLocalTime()) + "."; if (alone && Stuck(n, utc)) s += " " + Lang.T("A mais nova não entrou: ") + Said(n.Why); return s;
        }
        static string Short(string v) { return v != null && v.EndsWith(".0") && v.Split('.').Length > 2 ? v.Substring(0, v.Length - 2) : v; }
    }
}
