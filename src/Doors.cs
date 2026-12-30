using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Xml;
using Microsoft.Win32;

namespace BoxBox
{
    /// A game opened by the door of its own store, and not by its program: the account, the cloud and the protection against cheats come with it.
    static class Doors
    {
        static XmlDocument Xml(Stream s) { XmlDocument x = new XmlDocument(); x.XmlResolver = null; using (XmlReader r = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) x.Load(r); return x; }
        static XmlDocument Xml(string file) { byte[] b = Midway.Bytes(file, 4 << 20); if (b == null) return null; try { using (MemoryStream m = new MemoryStream(b)) return Xml(m); } catch (XmlException) { return null; } }

        // ---- EA
        /// The numbers EA gave to a game, from the sheet its installer leaves inside the folder. All of them: the account may own it by any.
        internal static List<string> Contents(string folder)
        {
            List<string> l = new List<string>(); XmlDocument x = string.IsNullOrEmpty(folder) ? null : Xml(Path.Combine(folder, @"__Installer\installerdata.xml")); if (x == null) return l; foreach (XmlNode n in x.GetElementsByTagName("contentID")) { string id = n.InnerText.Trim(); if (Regex.IsMatch(id, @"^[A-Za-z0-9][\w.\-:]{0,95}$") && !l.Contains(id) && l.Count < 12) l.Add(id); } return l;
        }
        /// Two doors that EA answers to. The first is the one of Origin, which the program of today still opens (as in Lutris, services/ea_app.py, and Steam ROM Manager);
        /// the second is the new one (as in Sunshine, docs/api/apps-scan.md). Only one that Windows knows here is used. speaks: whether Windows knows it.
        internal static string Ea(List<string> ids, Predicate<string> speaks) { return ids.Count == 0 ? null : speaks("origin2") ? "origin2://game/launch?offerIds=" + string.Join(",", ids.ToArray()) : speaks("link2ea") ? "link2ea://launchgame/" + ids[0] : null; }
        internal static bool Speaks(string way) { try { using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(way)) return k != null && k.GetValue("URL Protocol") != null; } catch (System.Security.SecurityException) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        // ---- a store that is asked by its own program, with an order, and not by an address
        const string GogMark = "gog-run:"; // only between the parts of this program: Windows does not know it
        /// The games GOG Galaxy itself takes care of here. One that came from an installer without it is not there, and opens as it always did.
        internal static HashSet<string> Kept(string file) { HashSet<string> l = new HashSet<string>(); if (file != null && File.Exists(file)) Galaxy.Open(file, false, delegate(IntPtr db) { Galaxy.Ask(db, "SELECT DISTINCT productId FROM InstalledBaseProducts", delegate(string[] r) { if (Regex.IsMatch(r[0] ?? "", @"^\d{1,20}$")) l.Add(r[0]); }); }); return l; }
        /// Through Galaxy the hours count, the achievements arrive and the saves go to the cloud, which the program of the game alone does not do. null: it opens by its own program.
        internal static string Gog(string id, string folder, HashSet<string> kept) { return id == null || !kept.Contains(id) || string.IsNullOrEmpty(folder) || folder.IndexOfAny(new char[] { '"', '|' }) >= 0 ? null : GogMark + id + "|" + folder.TrimEnd('\\'); }
        static string GalaxyExe { get { try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\GalaxyClient\paths")) { string d = k == null ? null : k.GetValue("client") as string, f = string.IsNullOrEmpty(d) ? null : Path.Combine(d.Trim('"'), "GalaxyClient.exe"); return f != null && File.Exists(f) ? f : null; } } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return null; } }
        internal static HashSet<string> Kept() { return GalaxyExe == null ? new HashSet<string>() : Kept(Galaxy.Where); }
        /// The program and what is said to it, for a door that is an order. null: it is an address or a program, and Windows opens it as it is. The words are the ones of the shortcuts GOG makes (Playnite, GogLibrary.cs).
        internal static string[] Order(string door, string galaxy)
        {
            if (door == null || !door.StartsWith(GogMark, StringComparison.Ordinal)) return null; string[] p = door.Substring(GogMark.Length).Split('|'); return galaxy == null ? new string[] { "goggalaxy://openGameView/gog_" + p[0], "" } : new string[] { galaxy, "/launchViaAutostart /gameId=" + p[0] + " /command=runGame /path=\"" + p[1] + "\"" };
        }
        internal static string[] Order(string door) { return Order(door, GalaxyExe); }

        // ---- Battle.net
        /// What Windows calls each game, and the word Battle.net opens it by. Only what Playnite (BattleNetGames.cs) and LBK Launcher (battlenet-exec-codes.ts) both say. One that is not here is opened by its own program, as before.
        static readonly string[] Codes = { "wow|WoW", "diablo3|D3", "s1|S1", "s2|S2", "hs_beta|WTCG", "heroes|Hero", "prometheus|Pro", "viper|VIPR", "odin|ODIN", "w3|W3", "lazarus|LAZR", "zeus|ZEUS", "wlby|WLBY", "osi|OSI", "rtro|RTRO", "fore|FORE", "anbs|ANBS", "auks|AUKS", "fenris|Fen", "w1r|W1R", "w2r|W2R", "gryphon|GRY" };
        const string Mark = "battlenet-launch:"; // only between the parts of this program: Windows does not know it
        internal static string Blizzard(string uid)
        {
            string u = Regex.Replace((uid ?? "").ToLowerInvariant(), "_(?:enus|engb|dede|eses|esmx|frfr|itit|jajp|kokr|plpl|ptbr|ptpt|ruru|thth|zhcn|zhtw)$", ""); foreach (string c in Codes) if (c.StartsWith(u + "|", StringComparison.Ordinal)) return Mark + c.Substring(u.Length + 1); return null;
        }
        internal static string Word(string door) { return door != null && door.StartsWith(Mark, StringComparison.Ordinal) ? door.Substring(Mark.Length) : null; }
        /// The program of Battle.net, by its own line in the list of programs of Windows.
        internal static string Client(IEnumerable<Rivals.Entry> all, Predicate<string> there) { foreach (Rivals.Entry e in all) { if (!Regex.IsMatch(e.Remove ?? "", @"--uid=battle\.net(?:\s|""|$)", RegexOptions.IgnoreCase) || string.IsNullOrEmpty(e.Folder)) continue; string f = Path.Combine(e.Folder, "Battle.net.exe"); if (there(f)) return f; } return null; }
        static int Alive() { Process[] l = Process.GetProcessesByName("Battle.net"); foreach (Process p in l) p.Dispose(); return l.Length; }
        static void Begin(string exe, string how) { using (Process.Start(new ProcessStartInfo(exe, how) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })) { } }
        /// It only listens when it is whole: closed, it is opened first and given time, the way Playnite does; asking for the account, it is waited for, and the person signs in once instead of coming back here to click again.
        /// Even open, it may take the first order only to show the page of the game (told of --exec in the reports of OriginSteamOverlayLauncher), so while no program of the game appears the order is given again, twice at most.
        /// runs: is a program of the game open? tell: what the person reads meanwhile. null: it opened. Never on the thread of the window.
        internal static string Play(string exe, string word, Func<int> alive, Action<string, string> begin, Action<int> wait, Func<bool> runs, Action<string> tell)
        {
            try
            {
                if (runs()) return null; if (alive() == 0) { begin(exe, ""); int n = 0; while (alive() < 5 && n++ < 240) { if (n == 30) tell(Lang.T("Se a Battle.net pedir a conta, entre nela. Depois eu abro o jogo, sem você tocar em Jogar de novo.")); wait(1000); } if (alive() < 5) return Lang.T("A Battle.net não terminou de abrir. Entre na sua conta nela e toque em Jogar de novo."); wait(5000); }
                foreach (int rest in new int[] { 16, 30, 30 }) { begin(exe, "--exec=\"launch " + word + "\""); for (int i = 0; i < rest; i += 2) { wait(2000); if (runs()) return null; } if (alive() == 0) break; } return Lang.T("Pedi à Battle.net e o jogo não apareceu. Veja a janela dela: pode haver uma atualização ou um aviso esperando.");
            }
            catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir a loja: ") + "Battle.net."; }
        }
        static int asking;
        internal static string Play(string word, Action<string> tell)
        {
            if (Interlocked.CompareExchange(ref asking, 1, 0) != 0) return Lang.T("Já pedi à Battle.net. Espere o jogo aparecer."); try { string exe = Client(Rivals.Listed(), File.Exists); if (exe == null) return Lang.T("Não achei o programa da Battle.net neste computador."); Loads.Load x = Rivals.All(false).Find(delegate(Loads.Load y) { return y.Source == "Battle.net" && Word(Blizzard(y.App)) == word; }); bool asked = false; /* a game whose folder is not known cannot be seen opening: one order, as before */ return Play(exe, word, Alive, delegate(string e, string how) { asked |= how != ""; Begin(e, how); }, Thread.Sleep, delegate { return x == null ? asked : Rivals.Runs(x); }, tell); } finally { Interlocked.Exchange(ref asking, 0); }
        }

        // ---- Xbox
        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)] struct Identity { public uint Reserved, Kind; public ulong Version; public string Name, Publisher, Resource, PublisherId; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int PackageFamilyNameFromId(ref Identity id, ref uint size, StringBuilder name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackagesByPackageFamily(string family, ref uint count, [Out] IntPtr[] names, ref uint size, IntPtr buffer);
        /// The name Windows gives to every version of one program of the store: made of its name and of who publishes it.
        internal static string Family(string name, string publisher) { if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(publisher)) return null; Identity i = new Identity { Name = name, Publisher = publisher }; uint n = 200; StringBuilder b = new StringBuilder(200); return PackageFamilyNameFromId(ref i, ref n, b) == 0 ? b.ToString() : null; }
        /// The same, from the sheet inside the folder of the game.
        internal static string Family(string folder) { XmlDocument x = string.IsNullOrEmpty(folder) ? null : Xml(Path.Combine(folder, "MicrosoftGame.config")); if (x == null) return null; XmlNodeList l = x.GetElementsByTagName("Identity"); XmlElement e = l.Count == 0 ? null : l[0] as XmlElement; return e == null ? null : Family(e.GetAttribute("Name"), e.GetAttribute("Publisher")); }
        /// What the person who is using Windows has of it. Empty: nothing, or Windows did not say.
        internal static List<string> Whole(string family)
        {
            List<string> l = new List<string>(); if (family == null) return l; uint n = 0, size = 0; if (GetPackagesByPackageFamily(family, ref n, null, ref size, IntPtr.Zero) != 122 || n == 0 || n > 50 || size > 60000) return l; IntPtr b = Marshal.AllocHGlobal((int)size * 2); try { IntPtr[] p = new IntPtr[n]; if (GetPackagesByPackageFamily(family, ref n, p, ref size, b) == 0) for (int i = 0; i < n; i++) l.Add(Marshal.PtrToStringUni(p[i])); } finally { Marshal.FreeHGlobal(b); } return l;
        }
        /// The one that would leave. null when Windows does not have exactly one, and then the person chooses in the list of Windows.
        internal static string Leaves(string folder) { List<string> l = Whole(Family(folder)); return l.Count == 1 ? l[0] : null; }
        /// The way of Windows for the programs of the store: only for this person, without the rights of an administrator (PackageManager.RemovePackageAsync). null: it left. It takes a while, so never on the thread of the window.
        internal static string Remove(string whole)
        {
            string family = Regex.Replace(whole, @"^([^_]+)_.*_([a-z0-9]{13})$", "$1_$2"); try
            {
                Type t = Papers.Win("Windows.Management.Deployment.PackageManager"), info = Papers.Win("Windows.Foundation.IAsyncInfo"); object doing = t.GetMethod("RemovePackageAsync", new Type[] { typeof(string) }).Invoke(Activator.CreateInstance(t), new object[] { whole }); PropertyInfo at = info.GetProperty("Status"); DateTime end = DateTime.UtcNow.AddMinutes(20); int s; while ((s = Convert.ToInt32(at.GetValue(doing, null))) == 0 && DateTime.UtcNow < end) Thread.Sleep(300);
                if (s == 0) return Lang.T("O Windows ainda está removendo. Olhe de novo daqui a pouco."); if (s == 1 || !Whole(family).Contains(whole)) return null; Exception e = info.GetProperty("ErrorCode").GetValue(doing, null) as Exception; return Lang.T("O Windows não removeu o jogo") + (e == null ? "." : ": " + e.Message.Trim().TrimEnd('.') + ".");
            }
            catch (TargetInvocationException e) { return Lang.T("O Windows não removeu o jogo") + ": " + (e.InnerException ?? e).Message.Trim().TrimEnd('.') + "."; } catch (TypeLoadException) { return Lang.T("O Windows não removeu o jogo") + "."; } catch (COMException e) { return Lang.T("O Windows não removeu o jogo") + ": " + e.Message.Trim().TrimEnd('.') + "."; }
        }
    }

    sealed partial class Ui
    {
        /// Battle.net is asked away from the window: when it is closed, it takes up to a minute to listen.
        void Blizz_(string word)
        {
            string at = game; Say("PickNote", Lang.T("Pedindo à Battle.net. Se ela estiver fechada, abro primeiro.")); ThreadPool.QueueUserWorkItem(delegate { string bad; try { bad = Doors.Play(word, delegate(string s) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (game == at) Say("PickNote", s); })); }); } catch (Exception e) { bad = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { if (game == at) Say("PickNote", bad ?? ""); })); });
        }
    }
}
