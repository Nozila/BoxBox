using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// Every game of every account that already used a store on this computer, installed or not. It only reads what the stores left on the
    /// disk: no password, nothing from the internet, and the name of an account never leaves the window.
    public static class Owned
    {
        /// Seat: the number of the account, when the store can be told to open with it.
        public sealed class Share { public string Account, Seat; public int Minutes; public DateTime Last; }
        public sealed class Title { public string Name, Source, App, Install; public readonly List<Share> By = new List<Share>(); public int Minutes { get { int n = 0; foreach (Share s in By) n += s.Minutes; return n; } } public DateTime Last { get { DateTime d = DateTime.MinValue; foreach (Share s in By) if (s.Last > d) d = s.Last; return d; } } }
        static void Try(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { } catch (System.Security.SecurityException) { } }

        /// Walks a text of Steam: the block, the name and the value of each pair.
        internal static void Walk(string text, Action<List<string>, string, string> tell)
        {
            List<string> open = new List<string>(); string key = null; for (Match m = Regex.Match(text ?? "", "\"((?:[^\"\\\\]|\\\\.)*)\"|[{}]"); m.Success; m = m.NextMatch())
            {
                if (m.Value == "{") { open.Add(key ?? ""); key = null; } else if (m.Value == "}") { if (open.Count > 0) open.RemoveAt(open.Count - 1); key = null; } else if (key == null) key = m.Groups[1].Value; else { tell(open, key, m.Groups[1].Value); key = null; }
            }
        }
        /// The name each person chose, by the number of the account.
        internal static Dictionary<string, string> People(string text)
        {
            Dictionary<string, string> l = new Dictionary<string, string>(); Walk(text, delegate(List<string> open, string k, string v) { ulong id; if (open.Count == 2 && k == "PersonaName" && ulong.TryParse(open[1], out id) && id > 76561197960265728UL) l[(id - 76561197960265728UL).ToString()] = Regex.Unescape(v); }); return l;
        }
        internal static Dictionary<string, Share> Hours(string text, string who)
        {
            Dictionary<string, Share> l = new Dictionary<string, Share>(); Walk(text, delegate(List<string> open, string k, string v)
            {
                long n; if (open.Count == 0 || k != "Playtime" && k != "LastPlayed" || !Regex.IsMatch(open[open.Count - 1], @"^\d{1,10}$") || !long.TryParse(v, out n) || n <= 0) return; Share s; string app = open[open.Count - 1]; if (!l.TryGetValue(app, out s)) l[app] = s = new Share { Account = who };
                if (k == "Playtime") s.Minutes = (int)Math.Min(n, 60000000); else if (n < 4102444800L) s.Last = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(n).ToLocalTime();
            }); return l;
        }

        // ---- the sheet of each game that Steam keeps: name and kind
        static uint U(byte[] b, int at) { return BitConverter.ToUInt32(b, at); }
        /// One sheet: pairs with a kind byte, a name (a number in the table, or written out in the older files) and a value.
        internal static string[] Sheet(byte[] b, int at, int end, string[] table)
        {
            string name = null, kind = null; List<string> path = new List<string>(); while (at < end)
            {
                byte t = b[at++]; if (t == 8 || t == 11) { if (path.Count == 0) break; path.RemoveAt(path.Count - 1); continue; } string k; if (table == null) k = Word(b, ref at, end); else { if (at + 4 > end) break; uint n = U(b, at); at += 4; if (n >= table.Length) break; k = table[n]; }
                if (t == 0) { path.Add(k); if (path.Count > 60) break; } else if (t == 1) { string v = Word(b, ref at, end); if (path.Count == 2 && path[1] == "common") { if (k == "name") name = v; else if (k == "type") kind = v.ToLowerInvariant(); } } else if (t == 7 || t == 10) at += 8; else if (t == 2 || t == 3 || t == 4 || t == 6) at += 4; else break; if (name != null && kind != null) break;
            }
            return name == null ? null : new string[] { name, kind ?? "" };
        }
        /// Every pair of one sheet, for who wants more than the name.
        internal static void Every(byte[] b, int at, int end, string[] table, Action<List<string>, string, string> tell)
        {
            List<string> path = new List<string>(); while (at < end) { byte t = b[at++]; if (t == 8 || t == 11) { if (path.Count == 0) break; path.RemoveAt(path.Count - 1); continue; } string k; if (table == null) k = Word(b, ref at, end); else { if (at + 4 > end) break; uint n = U(b, at); at += 4; if (n >= table.Length) break; k = table[n]; } if (t == 0) { path.Add(k); if (path.Count > 60) break; } else if (t == 1) tell(path, k, Word(b, ref at, end)); else if (t == 7 || t == 10) { if (at + 8 > end) break; tell(path, k, BitConverter.ToUInt64(b, at).ToString()); at += 8; } else if (t == 2 || t == 3 || t == 4 || t == 6) { if (at + 4 > end) break; if (t == 2) tell(path, k, BitConverter.ToInt32(b, at).ToString()); at += 4; } else break; }
        }
        /// Looks for one game in the files of sheets of Steam. The list at the top of each file says which games it has, so the rest is only read when it is there.
        internal static bool Find(string steam, string app, Action<List<string>, string, string> tell)
        {
            uint want; if (!uint.TryParse(app, out want)) return false; string many = Path.Combine(steam, @"appcache\appinfo"); bool found = false; Try(delegate { if (Directory.Exists(many)) foreach (string f in Directory.GetFiles(many, "appinfo_*.vdf")) { byte[] b; using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { byte[] top = new byte[44]; if (s.Read(top, 0, 44) < 44 || U(top, 0) != 0x0756442A) continue; int n = (int)U(top, 16); if (n < 0 || n > 100000 || U(top, 20) != n * 80) continue; byte[] list = new byte[n * 80]; if (s.Read(list, 0, list.Length) < list.Length) continue; bool has = false; for (int i = 0; i < n && !has; i++) has = U(list, i * 80) == want; if (!has) continue; } b = File.ReadAllBytes(f); if (One(b, want, tell)) { found = true; return; } } }); return found;
        }
        /// What Steam says that something is: "game", "demo", "tool", "application"... null when its files do not have it.
        internal static string Kind(string steam, string app) { string k = null; if (steam == null || app == null) return null; Find(steam, app, delegate(List<string> at, string name, string v) { if (k == null && name == "type" && at.Count > 0 && at[at.Count - 1] == "common") k = v.ToLowerInvariant(); }); return k; }
        internal static bool One(byte[] b, uint want, Action<List<string>, string, string> tell)
        {
            if (b.Length < 44 || U(b, 0) != 0x0756442A) return false; int n = (int)U(b, 16), side = (int)U(b, 20), words = (int)U(b, 28), start = 44 + side; if (n < 0 || n > 100000 || side != n * 80 || words < 0 || (long)start + words > b.Length) return false; for (int i = 0; i < n; i++) { int e = 44 + i * 80; if (U(b, e) != want) continue; long from = (long)start + words + U(b, e + 4), size = U(b, e + 8); if (size < 24 || from + size > b.Length) return false; Every(b, (int)from + 20, (int)(from + size), Table(b, start, words), tell); return true; } return false;
        }
        /// Every pair of the sheets of some games, in the files of today and in the older ones.
        internal static void Each(byte[] b, HashSet<string> want, Action<string, List<string>, string, string> tell)
        {
            if (b.Length < 44) return; uint mark = U(b, 0); if (mark == 0x0756442A)
            {
                int n = (int)U(b, 16), side = (int)U(b, 20), words = (int)U(b, 28), start = 44 + side; if (n < 0 || n > 100000 || side != n * 80 || words < 0 || (long)start + words > b.Length) return; string[] table = null; start += words;
                for (int i = 0; i < n; i++) { int e = 44 + i * 80; string app = U(b, e).ToString(); long from = (long)start + U(b, e + 4), size = U(b, e + 8); if (!want.Contains(app) || size < 24 || from + size > b.Length) continue; if (table == null) table = Table(b, start - words, words); Every(b, (int)from + 20, (int)(from + size), table, delegate(List<string> at, string k, string v) { tell(app, at, k, v); }); } return;
            }
            if (mark != 0x07564427 && mark != 0x07564428 && mark != 0x07564429) return; string[] words_ = null; int here = 8; long stop = b.Length; if (mark == 0x07564429) { long t = BitConverter.ToInt64(b, 8); here = 16; if (t < 16 || t + 4 > b.Length) return; stop = t; words_ = Table(b, (int)t + 4, b.Length - (int)t - 4); } int head = mark == 0x07564427 ? 40 : 60;
            while (here + 8 <= stop) { string app = U(b, here).ToString(); if (app == "0") break; long size = U(b, here + 4), end = here + 8 + size; if (size < head || end > stop) break; if (want.Contains(app)) Every(b, here + 8 + head, (int)end, words_, delegate(List<string> at, string k, string v) { tell(app, at, k, v); }); here = (int)end; }
        }
        static string Word(byte[] b, ref int at, int end) { int from = at; while (at < end && b[at] != 0) at++; string s = Encoding.UTF8.GetString(b, from, at - from); at++; return s; }
        static string[] Table(byte[] b, int at, int size) { return Encoding.UTF8.GetString(b, at, size).Split('\0'); }
        /// The files of today are 256 small ones; before, it was one big one, with the names inside or in a table at its end.
        internal static void Sheets(byte[] b, Dictionary<string, string[]> to)
        {
            if (b.Length < 44) return; uint mark = U(b, 0); if (mark == 0x0756442A)
            {
                int n = (int)U(b, 16), side = (int)U(b, 20), words = (int)U(b, 28), start = 44 + side; if (n < 0 || n > 100000 || side != n * 80 || words < 0 || (long)start + words > b.Length) return; string[] table = Table(b, start, words); start += words;
                for (int i = 0; i < n; i++) { int e = 44 + i * 80; long from = (long)start + U(b, e + 4), long_ = U(b, e + 8); if (long_ < 24 || from + long_ > b.Length) continue; string[] s = Sheet(b, (int)from + 20, (int)(from + long_), table); if (s != null) to[U(b, e).ToString()] = s; } return;
            }
            if (mark != 0x07564427 && mark != 0x07564428 && mark != 0x07564429) return; string[] words_ = null; int at = 8; long stop = b.Length; if (mark == 0x07564429) { long t = BitConverter.ToInt64(b, 8); at = 16; if (t < 16 || t + 4 > b.Length) return; stop = t; words_ = Table(b, (int)t + 4, b.Length - (int)t - 4); } int head = mark == 0x07564427 ? 40 : 60;
            while (at + 8 <= stop) { uint app = U(b, at); if (app == 0) break; long size = U(b, at + 4), end = at + 8 + size; if (size < head || end > stop) break; string[] s = Sheet(b, at + 8 + head, (int)end, words_); if (s != null) to[app.ToString()] = s; at = (int)end; }
        }
        /// The games of every license of the accounts that signed in here, played or not. The file does not say which account each one is of.
        internal static HashSet<string> Licensed(byte[] b)
        {
            HashSet<string> l = new HashSet<string>(); if (b.Length < 12) return l; uint mark = U(b, 0); if (mark != 0x06565527 && mark != 0x06565528) return l; int at = 8, head = mark == 0x06565528 ? 32 : 24; while (at + head + 4 <= b.Length)
            {
                uint pack = U(b, at); if (pack == 0xFFFFFFFF) break; at += head + 4; List<string> path = new List<string>(); while (at < b.Length)
                {
                    byte t = b[at++]; if (t == 8 || t == 11) { if (path.Count == 0) break; path.RemoveAt(path.Count - 1); continue; } string k = Word(b, ref at, b.Length); if (t == 0) { path.Add(k); if (path.Count > 60) return l; } else if (t == 1) Word(b, ref at, b.Length); else if (t == 7 || t == 10) at += 8; else if (t == 2 || t == 3 || t == 4 || t == 6) { if (at + 4 > b.Length) return l; if (t == 2 && pack != 0 && path.Count == 2 && path[1] == "appids") l.Add(U(b, at).ToString()); at += 4; } else return l;
                }
            } return l; /* package 0 is what every account has */
        }
        internal static Dictionary<string, string[]> Names(string steam)
        {
            Dictionary<string, string[]> l = new Dictionary<string, string[]>(); string many = Path.Combine(steam, @"appcache\appinfo"), one = Path.Combine(steam, @"appcache\appinfo.vdf"); if (Directory.Exists(many)) foreach (string f in Directory.GetFiles(many, "appinfo_*.vdf")) { string x = f; Try(delegate { Sheets(File.ReadAllBytes(x), l); }); } if (l.Count == 0 && File.Exists(one)) Try(delegate { Sheets(File.ReadAllBytes(one), l); }); return l;
        }
        internal static List<Title> Steam(string steam, out int unnamed)
        {
            int no = 0; Dictionary<string, Title> l = new Dictionary<string, Title>(); if (steam != null) Try(delegate
            {
                string users = Path.Combine(steam, "userdata"), logins = Path.Combine(steam, @"config\loginusers.vdf"); if (!Directory.Exists(users)) return; Dictionary<string, string> people = new Dictionary<string, string>(); Try(delegate { if (File.Exists(logins)) people = People(File.ReadAllText(logins)); }); Dictionary<string, int> same = new Dictionary<string, int>(); foreach (string n in people.Values) { int c; same.TryGetValue(n, out c); same[n] = c + 1; } foreach (string k in new List<string>(people.Keys)) if (same[people[k]] > 1) people[k] += " (" + k.Substring(Math.Max(0, k.Length - 4)) + ")"; /* two accounts with one name are still two */ Dictionary<string, string[]> names = Names(steam); HashSet<string> lost = new HashSet<string>();
                foreach (string u in Directory.GetDirectories(users)) { string id = Path.GetFileName(u), f = Path.Combine(u, @"config\localconfig.vdf"), who; if (id == "0" || !File.Exists(f)) continue; if (!people.TryGetValue(id, out who)) who = Lang.T("Conta ") + id; Dictionary<string, Share> h = null; Try(delegate { h = Hours(File.ReadAllText(f), who); }); if (h == null) continue; ulong short_; string seat = ulong.TryParse(id, out short_) ? (short_ + 76561197960265728UL).ToString() : null; foreach (KeyValuePair<string, Share> s in h) { s.Value.Seat = seat; string[] n; if (!names.TryGetValue(s.Key, out n)) { lost.Add(s.Key); continue; } if (n[1] != "game") continue; Title t; if (!l.TryGetValue(s.Key, out t)) l[s.Key] = t = new Title { Name = Library.Clean(n[0]), Source = "Steam", App = s.Key, Install = "steam://install/" + s.Key }; t.By.Add(s.Value); } } no = lost.Count; string packs = Path.Combine(steam, @"appcache\packageinfo.vdf"); if (File.Exists(packs)) Try(delegate { foreach (string app in Licensed(File.ReadAllBytes(packs))) { string[] n; if (l.ContainsKey(app) || !names.TryGetValue(app, out n) || n[1] != "game") continue; l[app] = new Title { Name = Library.Clean(n[0]), Source = "Steam", App = app, Install = "steam://install/" + app }; } });
            }); unnamed = no; return new List<Title>(l.Values);
        }
        /// The launcher of Epic keeps the games of the account in one file, written in base 64.
        internal static List<Title> Epic(string text) { return Epic(text, null, null); }
        /// played: a game by what is in its folder here. unsure: the ones Epic only says that open, with nothing that says whether they are games.
        internal static List<Title> Epic(string text, Predicate<string> played, List<string> unsure)
        {
            List<Title> l = new List<Title>(); Try(delegate
            {
                foreach (object o in Ai.List(Ai.Js().DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String((text ?? "").Trim())))))
                {
                    bool game = false, opens = false; foreach (object c in Ai.List(Ai.Get(o, "categories"))) { string p = Ai.Get(c, "path") as string; if (p == "games") game = true; if (p == "applications") opens = true; if (p == "addons" || p == "digitalextras" || p == "engines" || p == "software") { game = opens = false; break; } } string name = Ai.Get(o, "title") as string, space = Ai.Get(o, "namespace") as string, id = Ai.Get(o, "id") as string, app = null; foreach (object r in Ai.List(Ai.Get(o, "releaseInfo"))) if (app == null) app = Ai.Get(r, "appId") as string; if (!game && opens && app != null && !string.IsNullOrEmpty(name)) { game = Tagged(o, "CloudSaveFolder") || Tagged(o, "ThirdPartyManagedApp") || played != null && id != null && played(id); if (!game && unsure != null) unsure.Add(Library.Clean(name)); } if (!game || string.IsNullOrEmpty(name) || app == null || !Regex.IsMatch(space + id + app, @"^[\w-]+$")) continue;
                    Title t = new Title { Name = Library.Clean(name), Source = "Epic", Install = "com.epicgames.launcher://apps/" + space + "%3A" + id + "%3A" + app + "?action=install" }; t.By.Add(new Share { Account = "Epic" }); l.Add(t);
                }
            }); return l;
        }
        /// What only games have among the notes of Epic: a folder of saves in its cloud, or another store of games that takes care of it. The notes came in two shapes.
        static bool Tagged(object o, string tag) { object all = Ai.Get(o, "customAttributes"); if (Ai.Get(all, tag) != null) return true; foreach (object x in Ai.List(all)) if (tag.Equals(Ai.Get(x, "key"))) return true; return false; }
        /// Names from Epic that nobody could call game or program. They are told, not hidden in silence.
        internal static List<string> Unsure = new List<string>();
        /// The stores whose list is here and did not open the way it should: not the same as having no games there.
        internal static List<string> Shut = new List<string>();
        /// The same game may come from its own store, which does not write the hours, and from GOG Galaxy, which counts them. It stays once, with the hours.
        internal static void Fold(List<Title> l, List<Title> tied)
        {
            Dictionary<string, Title> own = new Dictionary<string, Title>(); foreach (Title t in l) own[t.Source + "|" + Library.Slug(t.Name)] = t; foreach (Title g in tied)
            {
                Title had; if (!own.TryGetValue(g.Source + "|" + Library.Slug(g.Name), out had)) { l.Add(g); own[g.Source + "|" + Library.Slug(g.Name)] = g; continue; } if (had.Minutes > 0 || g.Minutes == 0 && (g.Last == DateTime.MinValue || had.Last > DateTime.MinValue)) continue;
                if (had.By.Count <= g.By.Count) had.By.Clear(); had.By.AddRange(g.By);
            }
        }
        /// The games of a store whose file did not open this time stay as they were seen before: the notice says which one did not open, and nobody loses a game of the shelf for it.
        internal static void Carry(List<Title> l, List<Title> before, List<string> shut) { foreach (string s in shut) { string store = s; if (!l.Exists(delegate(Title t) { return t.Source == store; })) l.AddRange(before.FindAll(delegate(Title t) { return t.Source == store; })); } }
        public static List<Title> All(out int unnamed)
        {
            List<Title> l = Steam(Library.SteamFolder(), out unnamed), epic = new List<Title>(); List<string> shut = new List<string>(); string f = Path.Combine(EpicHall.Data, @"Catalog\catcache.bin"), kept = Drawer.Folder == null ? null : Path.Combine(Drawer.Folder, "epic-contas.json"); long stamp = 0; bool read = false; List<string> unsure = new List<string>(); Try(delegate { if (!File.Exists(f)) return; stamp = File.GetLastWriteTimeUtc(f).Ticks; string text = File.ReadAllText(f); epic = Epic(text, delegate(string id) { return EpicHall.All().Exists(delegate(EpicHall.One x) { return x.Item == id && x.Kind > 0; }); }, unsure); read = epic.Count > 0 || Ai.Js().DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(text.Trim()))) is object[]; }); if (stamp != 0 && !read) shut.Add("Epic"); l.AddRange(EpicHall.Keep(kept, EpicHall.Current, stamp, epic));
            bool broken = false; Try(delegate { l.AddRange(UbiHall.Read(UbiHall.Home, out broken)); }); if (broken) shut.Add("Ubisoft"); Try(delegate { l.AddRange(ItchHall.Titles(ItchHall.Where, out broken)); if (broken) shut.Add(ItchHall.Store); }); Try(delegate { l.AddRange(Rivals.AmazonTitles(out broken)); if (broken) shut.Add("Amazon Games"); }); Try(delegate { if (File.Exists(BlizHall.Where)) l.AddRange(BlizHall.Read(Loads.Tail(BlizHall.Where, 4 << 20))); }); List<Title> tied = new List<Title>(); Try(delegate { tied = Galaxy.Read(Galaxy.Where, new string[] { "Steam" }); }); Fold(l, tied); Shut = shut; Unsure = unsure; return l;
        }
    }

    sealed partial class Ui
    {
        const int PerPage = 60; readonly Dictionary<string, Owned.Title> mine_ = new Dictionary<string, Owned.Title>(); bool wholeShelf, shelfPicked; string shelfFind = ""; int shelfMost = PerPage, unnamed_; List<Owned.Title> titles = new List<Owned.Title>();
        /// The same game may already be here with another key, so the number of the store comes first.
        void Shelve(List<Owned.Title> l, int no)
        {
            if (example && staged_ == "vazio") l = new List<Owned.Title>(); titles = l; unnamed_ = no; mine_.Clear(); Dictionary<string, string> apps = new Dictionary<string, string>(); foreach (KeyValuePair<string, GameInfo> g in book.Games) if (g.Value != null && g.Value.App != null) apps[g.Value.App] = g.Key; foreach (KeyValuePair<string, Installed.Entry> g in onDisk) if (g.Value.Game.App != null && !apps.ContainsKey(g.Value.Game.App)) apps[g.Value.Game.App] = g.Key;
            foreach (Owned.Title t in l) { string k; if (t.App == null || !apps.TryGetValue(t.App, out k)) k = Library.Slug(t.Name); Owned.Title had; if (string.IsNullOrEmpty(k)) continue; if (mine_.TryGetValue(k, out had)) { if (had != t) had.By.AddRange(t.By); } else { Owned.Title copy = new Owned.Title { Name = t.Name, Source = t.Source, App = t.App, Install = t.Install }; copy.By.AddRange(t.By); mine_[k] = copy; } }
        }
        bool OnDisk_(string k) { if (example) return book.Games.ContainsKey(k) || onDisk.ContainsKey(k); if (k == last.Key || onDisk.ContainsKey(k)) return true; GameInfo g; if (!book.Games.TryGetValue(k, out g) || g == null || string.IsNullOrEmpty(g.Path)) return false; return File.Exists(g.Path) || g.External && g.Path.Length > 3 && !Directory.Exists(g.Path.Substring(0, 3)); }
        /// With nothing installed and games in the accounts, the list starts by showing those instead of an empty page. What the person chose or is looking for is never changed.
        internal static bool Widen_(bool hold, int mine, bool installed) { return !hold && mine > 0 && !installed; }
        /// What the list shows, after the two filters.
        List<string> Shelved(List<string> keys)
        {
            List<string> l = new List<string>(keys); if (!wholeShelf && Widen_(shelfPicked || shelfFind != "" || searching || Waits_, mine_.Count, keys.Exists(OnDisk_))) { wholeShelf = true; bool was = loading; loading = true; Get<ListBox>("ShelfKind").SelectedIndex = 1; loading = was; } if (wholeShelf) { foreach (string k in mine_.Keys) if (!l.Contains(k)) l.Add(k); } else l.RemoveAll(delegate(string k) { return !OnDisk_(k); }); if (shelfOld) l.RemoveAll(delegate(string k) { Loads.Load x = LoadOf_(k); return x == null || !Stale(x); }); string want = Talk.Plain(shelfFind).Trim(); if (want != "") l.RemoveAll(delegate(string k) { return !Talk.Plain(Of(k).Name ?? k).Contains(want); }); return l;
        }
        /// Every game the program knows: the ones on the disks, the ones already played and the ones of the accounts, each counted once. It is the number for every place that says how many there are.
        internal int Games_() { HashSet<string> all = new HashSet<string>(book.Games.Keys); all.UnionWith(onDisk.Keys); all.UnionWith(mine_.Keys); return all.Count; }
        /// How many are installed, and of how many: the same words in the menu and over the shelf.
        string Shelf__() { int n = 0, own = Games_(); HashSet<string> all = new HashSet<string>(book.Games.Keys); all.UnionWith(onDisk.Keys); foreach (string k in all) if (OnDisk_(k)) n++; return n > 0 && own > n ? string.Format(n == 1 ? Lang.T("{0} instalado de {1}") : Lang.T("{0} instalados de {1}"), n, own.ToString("#,##0", Lang.Culture)) : Count(own, Lang.T("jogo"), Lang.T("jogos")); }
        /// How many are here, how long they were played and what they take of the disks.
        string Whole_() { if (shelfFind != "" || shelfOld) return null; int n = 0, minutes_ = 0; long size = 0; HashSet<string> all = new HashSet<string>(book.Games.Keys); all.UnionWith(onDisk.Keys); foreach (string k in all) if (OnDisk_(k)) { n++; minutes_ += Of(k).Minutes; Loads.Load x = LoadOf_(k); if (x != null) size += x.Size; } return n < 2 ? null : Shelf__() + ", " + (minutes_ / 60).ToString("#,##0", Lang.Culture) + " h" + (size > 0 ? ", " + Drawer.Size(size) : ""); }
        void ShelfTop(int all, int shown)
        {
            Get<Button>("ShelfMore").Visibility = If(all > shown); Get<Button>("ShelfMore").Content = Lang.T("Mostrar mais ") + Math.Min(PerPage, all - shown); int minutes = 0; HashSet<string> who = new HashSet<string>(); foreach (Owned.Title t in mine_.Values) { minutes += t.Minutes; foreach (Owned.Share s in t.By) who.Add(s.Account); }
            bool lostAll = ownedLost || Fails_, looking = searching || Waits_; List<string> shut = Fails_ ? new List<string>() : Owned.Shut; int maybe = looking || example && !sampleDoubts ? 0 : Installed.Doubts.Count; Button ask = Get<Button>("ShelfDoubt"); ask.Visibility = If(maybe > 0); ask.Content = maybe == 1 ? Lang.T("Um programa pode ser jogo") : maybe + Lang.T(" programas podem ser jogos"); Get<Button>("ShelfAgain").Visibility = If(!looking && (wholeShelf && (lostAll || shut.Count > 0) || !wholeShelf && (searchLost || Fails_))); string note = looking ? null : wholeShelf && lostAll ? Lang.T("Não consegui ler os jogos das suas contas. Aqui estão só os deste computador.") : wholeShelf && shut.Count > 0 ? Lang.T("A lista desta loja não abriu, então podem faltar jogos: ") + Talk.List(shut) + "." : !wholeShelf && (searchLost || Fails_) ? Lang.T("A última procura nos discos parou no meio, então pode faltar algum jogo.") : all == 0 && shelfFind != "" ? Lang.T("Nenhum jogo com esse nome.") : all == 0 ? Lang.T("Nenhum jogo instalado encontrado. Em Todos aparecem os das suas contas.") : !wholeShelf ? Whole_() : who.Count == 0 ? null : (Games_() > mine_.Count ? Games_() + Lang.T(" jogos, ") + mine_.Count + Lang.T(" nas contas: ") : mine_.Count + Lang.T(" jogos, ")) + (minutes / 60).ToString("#,##0", Lang.Culture) + Lang.T(" h em ") + Count(who.Count, Lang.T("conta"), Lang.T("contas")) + "." + (Owned.Unsure.Count > 0 && !example ? " " + Lang.T("Fora da lista, porque a Epic não diz se são jogos: ") + Owned.Unsure.Count + "." : ""); Say("ShelfNote", note ?? ""); Get<TextBlock>("ShelfNote").Visibility = If(note != null); Get<TextBlock>("ShelfNote").ToolTip = wholeShelf && Owned.Unsure.Count > 0 && !example ? string.Join(", ", Owned.Unsure.ToArray()) : wholeShelf && unnamed_ > 0 ? unnamed_ + Lang.T(" jogos ficaram de fora porque a Steam não guarda o nome deles neste computador.") : null;
        }
        /// The programs in folders of games that show no sign of being one. One click on a name takes it in; the last line sends all of them away for good.
        void Doubt_(Button at)
        {
            ContextMenu m = new ContextMenu(); m.Resources = Window.Resources; Action<string, string, Action> row = delegate(string glyph, string text, Action go) { MenuItem i = new MenuItem(); i.Tag = glyph; i.Header = text; i.Click += delegate { go(); }; m.Items.Add(i); }; Action<List<string[]>, bool> say = delegate(List<string[]> l, bool yes) { foreach (string[] x in l) { string exe = Path.GetFileName(x[1]); config.Games.Remove(exe); config.Refused.Remove(exe); (yes ? config.Games : config.Refused).Add(exe); } Installed.Doubts = Installed.Doubts.FindAll(delegate(string[] x) { return !l.Contains(x); }); Changed(false); Library.Forget(); shownGames = null; if (yes) Search(); ShowGames(); };
            foreach (string[] x in Installed.Doubts) { string[] one = x; row("\uE7FC", one[0] + Lang.T(" é um jogo"), delegate { say(new List<string[]> { one }, true); }); ((MenuItem)m.Items[m.Items.Count - 1]).ToolTip = one[1]; } m.Items.Add(new Separator()); row("\uE711", Lang.T("Nenhum destes é jogo"), delegate { say(new List<string[]>(Installed.Doubts), false); }); m.PlacementTarget = at; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true;
        }
        /// Who played it and how much, and what to do with one that is not installed.
        void Owners()
        {
            Owned.Title t; bool some = mine_.TryGetValue(game, out t), here = OnDisk_(game), bare = !here && !book.Games.ContainsKey(game); Get<ListBox>("GamePart").Visibility = If(!bare); if (bare) foreach (string n in new string[] { "GameNow", "GameTune", "GameLog" }) Get<FrameworkElement>(n).Visibility = Visibility.Collapsed; else GamePart(gamePart); if (bare) { Get<StackPanel>("GameAbout").Visibility = Visibility.Visible; About_(); }
            Get<Button>("PlayGame").Content = here ? Lang.T("Jogar") : Lang.T("Instalar"); bool steam = some && t.App != null; Get<MenuItem>("StoreOpen").Visibility = If(steam); GameInfo it = Of(game); Get<MenuItem>("StoreRemove").Visibility = If(here && (steam || it.Source == "Steam" && it.App != null || it.Path != null && Array.IndexOf(Leaving, it.Source) >= 0)); Get<MenuItem>("NotGame").Visibility = If(!bare); if (some && !here) { DateTime when = t.Last; Say("GameLine", (t.Minutes > 0 ? Long(t.Minutes * 60) + Lang.T(" de jogo, pela ") + t.Source + "." : t.By.Count == 0 ? Lang.T("Na sua biblioteca da ") + t.Source + Lang.T(", nunca aberto.") : Lang.T("Na sua conta da ") + t.Source + ".") + (when > DateTime.MinValue ? Lang.T(" Última vez em ") + when.ToString(Lang.En ? "MMMM d, yyyy" : "d 'de' MMMM 'de' yyyy", Lang.Culture) + "." : "") + Lang.T(" Não está instalado.")); }
            Border box = Get<Border>("GameOwners"); StackPanel to = Get<StackPanel>("OwnerList"); to.Children.Clear(); bool many = some && t.By.Count > 1; box.Visibility = If(some && (t.Minutes > 0 || many)); if (!some || t.Minutes == 0 && !many) return; string now_ = !here || !steam ? null : example ? "ana" : Turnstile.Now(); List<string[]> seats = !here || !steam ? new List<string[]>() : example ? new List<string[]> { new string[] { "Ana", "ana", "ana" }, new string[] { "Leo", "leo", "leo" } } : Depot.Accounts(); List<Owned.Share> by = new List<Owned.Share>(t.By); by.Sort(delegate(Owned.Share a, Owned.Share b) { return b.Minutes.CompareTo(a.Minutes); }); foreach (Owned.Share s in by)
            {
                DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); TextBlock n = new TextBlock(); n.Text = s.Minutes > 0 ? Long(s.Minutes * 60) : Lang.T("Sem horas"); n.FontWeight = FontWeights.SemiBold; DockPanel.SetDock(n, Dock.Right); n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); string own = s.Seat; if (own != null && own == now_) { TextBlock on = Small(Lang.T("Em uso na Steam")); on.VerticalAlignment = VerticalAlignment.Center; on.Margin = new Thickness(16, 0, 18, 0); DockPanel.SetDock(on, Dock.Right); d.Children.Add(on); } else if (own != null && seats.Exists(delegate(string[] x) { return x[2] == own; })) { Button go = Act(Lang.T("Jogar com esta"), delegate { Seated_(t.App, own); }); go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(16, 0, 18, 0); go.ToolTip = now_ == null ? Lang.T("Abre a Steam nesta conta e depois o jogo. Ela passa a abrir nesta conta.") : Lang.T("Fecha a Steam e abre nesta conta, e depois o jogo. Ela passa a abrir nesta conta, e o que estava baixando continua depois."); AutomationProperties.SetName(go, Lang.T("Jogar com esta") + ": " + s.Account); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go); } TextBlock w = new TextBlock(); w.Text = s.Account; w.TextTrimming = TextTrimming.CharacterEllipsis; TextBlock m = Small(s.Last > DateTime.MinValue ? Lang.T("Última vez em ") + s.Last.ToString(Lang.F("dd/MM/yyyy"), Lang.Culture) : ""); StackPanel p = new StackPanel(); p.Children.Add(w); if (m.Text != "") p.Children.Add(m); d.Children.Add(p); if (to.Children.Count > 0) to.Children.Add(Rule()); to.Children.Add(d);
            }
            if (by.Count > 1 && t.Minutes > 0) { to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); TextBlock n = new TextBlock(); n.Text = Long(t.Minutes * 60); n.FontWeight = FontWeights.SemiBold; n.SetResourceReference(TextBlock.ForegroundProperty, dark ? "Accent" : "Text"); DockPanel.SetDock(n, Dock.Right); d.Children.Add(n); TextBlock w = new TextBlock(); w.Text = Lang.T("Somando as contas"); d.Children.Add(w); to.Children.Add(d); }
        }
        void Visit(string how) { Owned.Title t; if (example || game == null || !mine_.TryGetValue(game, out t) || t.App == null) return; try { System.Diagnostics.Process.Start("steam://" + how + "/" + t.App); } catch (System.ComponentModel.Win32Exception) { Say("PickNote", Lang.T("O Windows não conseguiu abrir a Steam.")); } }
        /// The stores whose games leave from the menu of the game too, always by the question and the copy of the saves of the page Downloads.
        static readonly string[] Leaving = { "Epic", "GOG", "EA", "Ubisoft", "Battle.net", "Xbox", "Riot", "Rockstar", "Amazon Games", ItchHall.Store };
        /// The line of the page Downloads that is about this game. path: its program.
        internal static Loads.Load Its_(List<Loads.Load> l, string app, string path)
        {
            /* the folder says which copy it is, because the same game can be here by two stores; the closest folder wins over one that holds several games. The number of Steam only decides when the game is hers */
            Loads.Load best = null; if (path != null) foreach (Loads.Load x in l) if (!string.IsNullOrEmpty(x.Folder) && path.StartsWith(x.Folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && (best == null || x.Folder.TrimEnd('\\').Length > best.Folder.TrimEnd('\\').Length)) best = x; if (best != null) return best;
            return app == null || path != null && path.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) < 0 ? null : l.Find(delegate(Loads.Load x) { return x.Source == "Steam" && x.App == app; });
        }
        void Quit_()
        {
            if (example || game == null) return; string at = game, path = Haul.Home(Of(game).Path); Owned.Title t; string app = Of(game).App ?? (mine_.TryGetValue(game, out t) ? t.App : null); Say("PickNote", Lang.T("Procurando este jogo na loja dele.")); System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Loads.Load x = null; List<Loads.Load> l = null; try { double rate; l = Loads.All(out rate, false); x = Its_(l, app, path); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (game != at || page != "games") return; Say("PickNote", x != null ? "" : Lang.T("Não achei o registro deste jogo na loja dele. Remova por ela mesma.")); if (x == null) return; if (loads == null) loads = l; string door = x.Source == "Steam" || x.Source == "Epic" ? Loads.Door(x, "leave") : null; if (door == null) { leaving = x; loadMoved = "ask"; }
                    else Depart(x, delegate { try { System.Diagnostics.Process.Start(door); return x.Source == "Epic" ? Lang.T("Abri a biblioteca da Epic. Desinstale ") + x.Name + Lang.T(" por lá: ela não aceita esse pedido de fora.") : null; } catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir a loja: ") + x.Source + "."; } }); shownLoads = null; Page("loads"); Get<ScrollViewer>("LoadsPage").ScrollToTop();
                }));
            });
        }
        void WireShelf()
        {
            ListBox kind = Get<ListBox>("ShelfKind"); kind.SelectionChanged += delegate { ListBoxItem i = kind.SelectedItem as ListBoxItem; if (loading || i == null) return; shelfPicked = true; wholeShelf = (string)i.Tag == "all"; shelfOld = (string)i.Tag == "old"; shelfMost = PerPage; shownGames = null; ShowGames(); }; TextBox box = Get<TextBox>("ShelfFind"); TextBlock hint = Get<TextBlock>("ShelfHint"); box.TextChanged += delegate { hint.Visibility = If(box.Text == ""); shelfFind = box.Text; shelfMost = PerPage; shownGames = null; ShowGames(); };
            Get<Button>("ShelfDoubt").Click += delegate { Doubt_(Get<Button>("ShelfDoubt")); }; Get<Button>("ShelfAgain").Click += delegate { if (example) return; Library.Forget(); Search(); shownGames = null; ShowGames(); }; Get<Button>("ShelfMore").Click += delegate { shelfMost += PerPage; shownGames = null; ShowGames(); }; Get<MenuItem>("StoreOpen").Click += delegate { Visit("nav/games/details"); }; Get<MenuItem>("StoreRemove").Click += delegate { Quit_(); };
        }
        static List<Owned.Title> SampleOwned()
        {
            Only(); List<Owned.Title> l = new List<Owned.Title>(); foreach (object[] v in new object[][] { new object[] { "Arena Solar", "9999982", 2140, 1520 }, new object[] { "Estrada de Sal", "9999983", 250, 0 }, new object[] { "Porta Dupla", "9999984", 640, 380 }, new object[] { "Torre de Cinza", "9999985", 3120, 0 }, new object[] { "Horta Miúda", "9999986", 0, 5460 }, new object[] { "Lua Torta", "9999991", 90, 35 } }) { Owned.Title t = new Owned.Title { Name = (string)v[0], App = (string)v[1], Source = "Steam", Install = "steam://install/" + v[1] }; int n = l.Count; if ((int)v[2] > 0) t.By.Add(new Owned.Share { Account = "Ana", Seat = "ana", Minutes = (int)v[2], Last = new DateTime(2026, 11, 20 - n) }); if ((int)v[3] > 0) t.By.Add(new Owned.Share { Account = "Leo", Seat = "leo", Minutes = (int)v[3], Last = new DateTime(2026, 8, 3 + n) }); l.Add(t); } return l;
        }
    }
}
