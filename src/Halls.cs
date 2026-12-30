using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What Epic installed, by the launcher of always and by the new one, which keeps its notes in another place and in another shape. And the
    /// games of each account that was in use here: the launcher only keeps the list of the last one.
    static class EpicHall
    {
        /// Kind: 1 a game, -1 a program, 0 nobody says. Extra: something of another game.
        internal sealed class One { public string Id, Name, Folder, Exe, App, Space, Item; public int Kind; public long Size; public bool Whole = true, Check, Extra; }
        static string Str(Dictionary<string, object> j, string k) { object v; return j != null && j.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null; }
        static string Id(string s) { return s != null && Regex.IsMatch(s, @"^[\w\-]+$") ? s : null; }
        static string Way(string s) { return s == null ? null : s.Replace('/', '\\').TrimEnd('\\'); }
        /// Something else may be written where a folder should be, and Windows refuses even to look at it: without this, one bad line took the whole store away.
        static bool Fit(string way) { return way.IndexOfAny(Path.GetInvalidPathChars()) < 0 && way.IndexOfAny(new char[] { '*', '?' }) < 0 && way.IndexOf(':', Math.Min(2, way.Length)) < 0; }
        static List<string> Paths(object list) { List<string> l = new List<string>(); foreach (object c in Ai.List(list)) l.Add(c as string ?? Ai.Get(c, "path") as string); return l; }
        /// One note of the launcher of always. null when it is not one.
        internal static One Old(string json)
        {
            Dictionary<string, object> j = Ai.Js().DeserializeObject(json) as Dictionary<string, object>; string name = Str(j, "DisplayName"), where = Way(Str(j, "InstallLocation")), app = Str(j, "AppName"), main = Str(j, "MainGameAppName"); if (name == null || string.IsNullOrEmpty(where) || !Fit(where)) return null; string starts = Way(Str(j, "LaunchExecutable")); object kinds; j.TryGetValue("AppCategories", out kinds); long size; long.TryParse(Str(j, "InstallSize"), NumberStyles.Integer, CultureInfo.InvariantCulture, out size);
            return new One { Id = app, Name = Library.Clean(name), Folder = where, Exe = string.IsNullOrEmpty(starts) || !Fit(starts) ? null : starts, App = Id(app), Space = Id(Str(j, "CatalogNamespace")), Item = Id(Str(j, "CatalogItemId")), Kind = Arbiter.Epic(Paths(kinds)), Size = Math.Max(0, size), Whole = Str(j, "bIsIncompleteInstall") != "True", Check = Str(j, "bNeedsValidation") == "True", Extra = !string.IsNullOrEmpty(main) && main != app };
        }
        /// The diary of the new one: a line for each thing that happened, and the last line of each installation is how it is now. The names are in another file.
        internal static List<One> New(string diary, string catalog)
        {
            Dictionary<string, One> last = new Dictionary<string, One>(); List<string> order = new List<string>(); object items = null; if (!string.IsNullOrEmpty(catalog)) try { items = Ai.Get(Ai.Js().DeserializeObject(catalog), "items"); } catch (ArgumentException) { } catch (InvalidOperationException) { }
            foreach (string line in (diary ?? "").Split('\n'))
            {
                if (line.Trim() == "") continue; object o; try { o = Ai.Js().DeserializeObject(line); } catch (ArgumentException) { continue; } catch (InvalidOperationException) { continue; } /* the one being written now */ string id = Ai.Str(o, "installationId"), dir = Way(Ai.Str(o, "dir")); if (id == "") continue; if (!Fit(dir)) continue; if (!last.ContainsKey(id)) order.Add(id); if (Ai.Get(o, "deleted") is bool && (bool)Ai.Get(o, "deleted") || dir == "") { last[id] = null; continue; }
                string item = Id(Ai.Str(o, "itemId")), exe = Way(Ai.Str(o, "launchExecutable")); object about = item == null ? null : Ai.Get(Ai.Get(items, item), "item"); string name = Ai.Str(about, "title"); last[id] = new One { Id = id, Name = Library.Clean(name == "" ? Path.GetFileName(dir) : name), Folder = dir, Exe = exe == "" || !Fit(exe) ? null : exe, App = Id(Ai.Str(o, "artifactId")), Space = Id(Ai.Str(o, "namespace")), Item = item, Kind = Arbiter.Epic(Paths(Ai.Get(about, "categories"))), Whole = !(Ai.Get(o, "complete") is bool) || (bool)Ai.Get(o, "complete"), Extra = Ai.Str(o, "parentInstallationId") != "" };
            }
            List<One> l = new List<One>(); foreach (string id in order) if (last[id] != null) l.Add(last[id]); return l;
        }
        internal static string Data { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data"); } }
        internal static string Fresh { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "com.epicgames.eglv2"); } }
        internal static List<One> Read(string old, string fresh)
        {
            List<One> l = new List<One>(); try { string dir = Path.Combine(old, "Manifests"); if (Directory.Exists(dir)) foreach (string f in Directory.GetFiles(dir, "*.item")) try { One x = Old(File.ReadAllText(f)); if (x != null) l.Add(x); } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            string diary = Path.Combine(fresh, "installations.jsonl"), names = Path.Combine(fresh, @"cache\prod\catalog-cache.json"); byte[] d = File.Exists(diary) ? Midway.Bytes(diary, 64 << 20) : null, c = d == null || !File.Exists(names) ? null : Midway.Bytes(names, 64 << 20); if (d != null) foreach (One x in New(Encoding.UTF8.GetString(d), c == null ? null : Encoding.UTF8.GetString(c))) if (!l.Exists(delegate(One y) { return string.Equals(y.Folder, x.Folder, StringComparison.OrdinalIgnoreCase); })) l.Add(x); foreach (One x in l) if (x.Kind == Arbiter.Open) x.Kind = Arbiter.Settle(x.Folder, x.Exe); return l;
        }
        static List<One> kept; static DateTime at; static readonly object gate = new object();
        /// Asked once for each program that is open, so the disk is read at most every twenty seconds.
        internal static List<One> All() { lock (gate) { if (kept == null || Math.Abs((DateTime.UtcNow - at).TotalSeconds) > 20) { kept = Read(Data, Fresh); at = DateTime.UtcNow; } return kept; } }
        internal static One Of(string path, List<One> all) { One best = null; foreach (One x in all) if (!x.Extra && x.Folder.Length > 3 && path.StartsWith(x.Folder + "\\", StringComparison.OrdinalIgnoreCase) && (best == null || x.Folder.Length > best.Folder.Length)) best = x; return best; }
        /// The door Epic opens to other programs. null when the note has no number to ask by.
        internal static string Door(One x, string what) { return x.App == null ? null : "com.epicgames.launcher://apps/" + (x.Space != null && x.Item != null ? x.Space + "%3A" + x.Item + "%3A" : "") + x.App + "?action=" + what; }

        // ---- the accounts
        public sealed class Account { public string Id { get; set; } public long Stamp { get; set; } public List<string[]> Titles { get; set; } }
        /// Unreal Engine has a function that gives the account that used the launcher last (FGenericPlatformMisc::GetEpicAccountId), and Windows keeps what the engine writes under this key. The name of the value is not in any page that is open to all, so when it is missing nobody is taken for signed in.
        /// A mark of the account in use, that says nothing about who it is. null when nobody is in, or when the launcher does not say.
        internal static string Mark(string account) { if (string.IsNullOrEmpty(account)) return null; using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes("boxbox|" + account)), 0, 8).Replace("-", "").ToLowerInvariant(); }
        internal static string Current { get { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Epic Games\Unreal Engine\Identifiers")) return k == null ? null : Mark(k.GetValue("AccountId") as string); } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return null; } }
        /// Keeps the list of the account in use and gives back the ones of all. stamp: when the launcher wrote the list. The one of before stays there for a while after somebody else comes in, and is not theirs.
        internal static List<Owned.Title> Keep(string file, string who, long stamp, List<Owned.Title> now)
        {
            List<Account> l = null; bool shut = false; if (file != null) try { if (File.Exists(file)) l = Ai.Js().Deserialize<List<Account>>(Store.Text(file)); } catch (IOException) { shut = true; } catch (UnauthorizedAccessException) { shut = true; } catch (ArgumentException) { } catch (InvalidOperationException) { } l = l ?? new List<Account>(); l.RemoveAll(delegate(Account a) { return a == null || a.Id == null || a.Titles == null; });
            if (who != null && now.Count > 0 && !l.Exists(delegate(Account a) { return a.Id != who && a.Stamp == stamp; })) { Account me = l.Find(delegate(Account a) { return a.Id == who; }); if (me == null) l.Add(me = new Account { Id = who }); if (me.Stamp != stamp) { me.Stamp = stamp; me.Titles = now.ConvertAll<string[]>(delegate(Owned.Title t) { return new string[] { t.Name, t.Install }; }); while (l.Count > 8) l.RemoveAt(0); if (!shut && file != null) Store.Write(file, Ai.Js().Serialize(l)); } }
            if (l.Count == 0) return now; List<Owned.Title> all = new List<Owned.Title>(); for (int i = 0; i < l.Count; i++) { string name = l.Count == 1 ? "Epic" : "Epic, " + Lang.T("conta") + " " + (i + 1); foreach (string[] t in l[i].Titles) { if (t == null || t.Length < 2 || string.IsNullOrEmpty(t[0]) || t[1] == null || !t[1].StartsWith("com.epicgames.launcher://", StringComparison.Ordinal)) continue; Owned.Title had = all.Find(delegate(Owned.Title x) { return x.Install == t[1]; }); if (had == null) all.Add(had = new Owned.Title { Name = t[0], Source = "Epic", Install = t[1] }); if (!had.By.Exists(delegate(Owned.Share s) { return s.Account == name; })) had.By.Add(new Owned.Share { Account = name }); } }
            foreach (Owned.Title t in now) if (!all.Exists(delegate(Owned.Title x) { return x.Install == t.Install; })) all.Add(t); return all;
        }
    }

    /// The games of each account that signed in to Ubisoft Connect here. Beside the launcher there is one list of numbers for each account, and one
    /// file that says what each number is. Neither is locked. There are no hours in them.
    static class UbiHall
    {
        /// The pairs of a text with steps, by the whole way to each one: "root.name". Lists are left out.
        internal static Dictionary<string, string> Flat(string text)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(); List<KeyValuePair<int, string>> open = new List<KeyValuePair<int, string>>(); foreach (string line in (text ?? "").Replace("\t", " ").Split('\n'))
            {
                Match m = Regex.Match(line, @"^( *)([\w.\-]+) *:(?: +(.*?))?\s*$"); if (!m.Success) continue; int deep = m.Groups[1].Length; while (open.Count > 0 && open[open.Count - 1].Key >= deep) open.RemoveAt(open.Count - 1); if (open.Count > 30) break; open.Add(new KeyValuePair<int, string>(deep, m.Groups[2].Value)); string way = string.Join(".", open.ConvertAll<string>(delegate(KeyValuePair<int, string> k) { return k.Value; }).ToArray()), v = m.Groups[3].Value; if (v.Length > 1 && (v[0] == '"' || v[0] == '\'') && v[v.Length - 1] == v[0]) v = v.Substring(1, v.Length - 2); if (!d.ContainsKey(way)) d[way] = v;
            } return d;
        }
        static string V(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : ""; }
        static bool Blank(string s) { s = s.Trim().ToLowerInvariant(); return s == "" || s == "gamename" || s == "l1" || s == "name" || s == "ubisoft game"; }
        /// The name in one of the sheets. null when it is not a game that opens by itself: an extra, or one that is another store's.
        internal static string Named(string text)
        {
            Dictionary<string, string> d = Flat(text); bool opens = false; foreach (string k in d.Keys) opens |= k == "root.start_game" || k.StartsWith("root.start_game.", StringComparison.Ordinal); if (!opens || Regex.IsMatch(V(d, "root.is_ulc"), "^(?:yes|true)$", RegexOptions.IgnoreCase) || Regex.IsMatch(V(d, "root.third_party_platform.name"), "^(?:steam|origin|ea)", RegexOptions.IgnoreCase)) return null;
            string n = V(d, "root.name"), other = V(d, "localizations.default." + n); if (other != "") n = other; if (Blank(n)) n = V(d, "root.installer.game_identifier"); if (Blank(n)) n = V(d, "localizations.default.GAMENAME"); n = Library.Clean(n); return Blank(n) || n.Length > 120 ? null : n;
        }
        /// Number of each game, and its name. null: another shape.
        internal static Dictionary<string, string> Names(byte[] b)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(); try { foreach (Midway.Wire w in Midway.Parts(b, 1)) { if (w.Data == null) return null; List<Midway.Wire> p = Midway.Parts(w.Data, 1, 3); string n = Named(Midway.Words(p, 3)); long id = Midway.Count(p, 1); if (n != null && id > 0) d[id.ToString()] = n; } } catch (InvalidDataException) { return null; } return d;
        }
        /// The numbers of one account. The file starts with a signature of 264 bytes. null: another shape.
        internal static HashSet<string> Mine(byte[] b)
        {
            HashSet<string> l = new HashSet<string>(); int at = 264; if (b == null || b.Length < at) return null; try { while (at < b.Length && b[at] == 0x0A) { at++; ulong size = Midway.Var(b, ref at); if (size > (ulong)(b.Length - at)) return null; byte[] one = new byte[(int)size]; Buffer.BlockCopy(b, at, one, 0, one.Length); at += one.Length; List<Midway.Wire> p = Midway.Parts(one, 1, 2); foreach (int tag in new int[] { 1, 2 }) { long id = Midway.Count(p, tag); if (id > 0) l.Add(id.ToString()); } } } catch (InvalidDataException) { return null; } return l.Count == 0 && b.Length > 264 ? null : l;
        }
        /// broken: the files are here and did not open the way they should.
        internal static List<Owned.Title> Read(string home, out bool broken)
        {
            broken = false; List<Owned.Title> l = new List<Owned.Title>(); string names = home == null ? null : Path.Combine(home, @"cache\configuration\configurations"), lists = home == null ? null : Path.Combine(home, @"cache\ownership"); if (home == null || !File.Exists(names) || !Directory.Exists(lists)) return l; string[] who; try { who = Directory.GetFiles(lists); } catch (IOException) { broken = true; return l; } catch (UnauthorizedAccessException) { broken = true; return l; } if (who.Length == 0) return l;
            byte[] b = Midway.Bytes(names, 64 << 20); Dictionary<string, string> called = b == null ? null : Names(b); if (called == null) { broken = true; return l; } Array.Sort(who, StringComparer.OrdinalIgnoreCase); Dictionary<string, Owned.Title> by = new Dictionary<string, Owned.Title>(); for (int i = 0; i < who.Length; i++)
            {
                HashSet<string> own = Mine(Midway.Bytes(who[i], 16 << 20)); if (own == null) { broken = true; continue; } string account = who.Length == 1 ? "Ubisoft" : "Ubisoft, " + Lang.T("conta") + " " + (i + 1); foreach (string id in own) { string n; if (!called.TryGetValue(id, out n)) continue; Owned.Title t; string k = Library.Slug(n); if (!by.TryGetValue(k, out t)) by[k] = t = new Owned.Title { Name = n, Source = "Ubisoft", Install = "uplay://install/" + id }; if (!t.By.Exists(delegate(Owned.Share s) { return s.Account == account; })) t.By.Add(new Owned.Share { Account = account }); }
            } l.AddRange(by.Values); return l;
        }
        internal static string Home { get { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher")) { string s = k == null ? "" : Convert.ToString(k.GetValue("InstallDir") ?? "").Replace('/', '\\').TrimEnd('\\'); return s == "" ? null : s; } } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return null; } }
    }

    /// The games opened by Battle.net on this computer, also the ones that left it: its settings keep the last day of each. Only that part is looked at.
    static class BlizHall
    {
        /// Its own word for each game, the same that is in the line that removes it. From Playnite (BattleNetGames.cs), LBK Launcher (battlenet-exec-codes.ts) and Irori (battlenet/src/compat.rs): Diablo IV is fenris and Diablo II: Resurrected is osi.
        static readonly string[] Known = { "s1|StarCraft", "s2|StarCraft II", "wow|World of Warcraft", "wow_classic|World of Warcraft Classic", "prometheus|Overwatch", "w3|Warcraft III", "hs_beta|Hearthstone", "heroes|Heroes of the Storm", "diablo3|Diablo III", "fenris|Diablo IV", "osi|Diablo II: Resurrected", "viper|Call of Duty: Black Ops 4", "odin|Call of Duty: Modern Warfare", "destiny2|Destiny 2" };
        internal static List<Owned.Title> Read(string json)
        {
            List<Owned.Title> l = new List<Owned.Title>(); object games; try { games = Ai.Get(Ai.Js().DeserializeObject(json ?? ""), "Games"); } catch (ArgumentException) { return l; } catch (InvalidOperationException) { return l; } foreach (string k in Known) { int cut = k.IndexOf('|'); DateTime t = Galaxy.Day(Convert.ToString(Ai.Get(Ai.Get(games, k.Substring(0, cut)), "LastPlayed"), CultureInfo.InvariantCulture)); if (t == DateTime.MinValue) continue; Owned.Title x = new Owned.Title { Name = k.Substring(cut + 1), Source = "Battle.net", Install = "battlenet://" }; x.By.Add(new Owned.Share { Account = "Battle.net", Last = t }); l.Add(x); } return l;
        }
        internal static string Where { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Battle.net\Battle.net.config"); } }
    }
}
