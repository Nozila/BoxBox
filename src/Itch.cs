using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The games of itch.io, from the open file its program keeps (butler.db; the tables are the ones of itchio/butler, database/models): what is here, what each person
    /// that signed in has, the hours and what did not finish coming. The key of each account is in the same file and is never asked for.
    static class ItchHall
    {
        /// Tool: something of itch that is not played, like a pack of drawings or an editor. Cave: what it calls one installation; null while it did not finish. Part: it did not finish coming.
        internal sealed class One { public string Id, Cave, Name, Folder; public bool Tool, Part; public long Size; }
        internal const string Store = "itch.io";
        internal static string Where { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"itch\db\butler.db"); } }
        static bool Num(string s) { return Regex.IsMatch(s ?? "", @"^\d{1,18}$"); }
        static bool Game(string kind) { return string.IsNullOrEmpty(kind) || kind == "game"; }
        static long Whole(string s) { long n; return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n > 0 ? n : 0; }
        static string Way(string s) { s = (s ?? "").Replace('/', '\\').TrimEnd('\\'); return s.Length > 3 && s[1] == ':' && s.IndexOfAny(Path.GetInvalidPathChars()) < 0 ? s : null; }
        /// broken: the file is here and did not open the way it should.
        internal static List<One> Read(string file, out bool broken)
        {
            broken = false; List<One> l = new List<One>(); if (file == null || !File.Exists(file)) return l; bool well = false; bool opened = Galaxy.Open(file, false, delegate(IntPtr db)
            {
                well = Galaxy.Ask(db, "SELECT c.game_id, c.id, g.title, g.classification, c.custom_install_folder, p.path, c.install_folder_name, c.installed_size FROM caves c JOIN games g ON g.id = c.game_id LEFT JOIN install_locations p ON p.id = c.install_location_id", delegate(string[] r)
                {
                    string own = Way(r[4]), root = Way(r[5]), dir = own ?? (root == null || string.IsNullOrEmpty(r[6]) || r[6].IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? null : Path.Combine(root, r[6])); if (!Num(r[0]) || string.IsNullOrEmpty(r[2]) || dir == null || !Regex.IsMatch(r[1] ?? "", @"^[\w\-]{1,80}$")) return; l.Add(new One { Id = r[0], Cave = r[1], Name = Library.Clean(r[2]), Folder = dir, Tool = !Game(r[3]), Size = Whole(r[7]) });
                });
                Galaxy.Ask(db, "SELECT d.game_id, d.cave_id, g.title, g.classification, d.install_folder FROM downloads d JOIN games g ON g.id = d.game_id WHERE d.finished_at IS NULL AND NOT COALESCE(d.discarded, 0)", delegate(string[] r)
                {
                    One had = l.Find(delegate(One x) { return x.Cave == r[1] && r[1] != null; }); if (had != null) { had.Part = true; return; } string dir = Way(r[4]); if (Num(r[0]) && !string.IsNullOrEmpty(r[2]) && dir != null) l.Add(new One { Id = r[0], Name = Library.Clean(r[2]), Folder = dir, Tool = !Game(r[3]), Part = true });
                });
            }); broken = !opened || !well; return l;
        }
        static List<One> kept = new List<One>(); static DateTime at; static readonly object gate = new object();
        /// Asked once for each program that is open, so the file is read at most every twenty seconds.
        internal static List<One> All() { lock (gate) { if (Math.Abs((DateTime.UtcNow - at).TotalSeconds) > 20) { bool broken; List<One> l = Read(Where, out broken); if (!broken) kept = l; at = DateTime.UtcNow; } return kept; } }
        internal static One Of(string path, List<One> all) { foreach (One x in all) if (path.StartsWith(x.Folder + "\\", StringComparison.OrdinalIgnoreCase)) return x; return null; }

        /// What each person has: what was bought or taken, alone or in a bundle, and what is installed. as_: who they are for the order that opens a game.
        internal static List<Owned.Title> Titles(string file, out bool broken)
        {
            List<One> here = Read(file, out broken); List<Owned.Title> l = new List<Owned.Title>(); if (broken || file == null || !File.Exists(file)) return l; bool lost = false; Dictionary<string, string> people = new Dictionary<string, string>(); List<string[]> own = new List<string[]>(), time = new List<string[]>(); Dictionary<string, string[]> cave = new Dictionary<string, string[]>(); lost = !Galaxy.Open(file, false, delegate(IntPtr db)
            {
                bool cut; Galaxy.Ask(db, "SELECT p.id, COALESCE(NULLIF(u.display_name, ''), u.username) FROM profiles p LEFT JOIN users u ON u.id = p.user_id", delegate(string[] r) { if (Num(r[0])) people[r[0]] = r[1]; }); foreach (string from in new string[] { "download_keys k JOIN games g ON g.id = k.game_id", "bundle_keys k JOIN bundle_games b ON b.bundle_id = k.bundle_id JOIN games g ON g.id = b.game_id" }) { Galaxy.Ask(db, "SELECT DISTINCT k.owner_id, g.id, g.title, g.classification FROM " + from, own.Add, out cut); lost |= cut; }
                Galaxy.Ask(db, "SELECT user_id, game_id, seconds_run, last_run_at FROM user_game_interactions", time.Add); Action<string[]> run = delegate(string[] r) { string[] had; if (r[0] != null && (!cave.TryGetValue(r[0], out had) || Whole(r[1]) > Whole(had[1]))) cave[r[0]] = r; }; if (!Galaxy.Ask(db, "SELECT game_id, MAX(COALESCE(seconds_run, 0), COALESCE(local_seconds_run, 0)), COALESCE(local_last_run_at, last_touched_at) FROM caves", run)) Galaxy.Ask(db, "SELECT game_id, seconds_run, last_touched_at FROM caves", run);
            }) || lost; if (lost) { broken = true; return l; }
            string only = null; if (people.Count == 1) foreach (string k in people.Keys) only = k; Dictionary<string, Owned.Title> by = new Dictionary<string, Owned.Title>(); Func<string, string, Owned.Title> title = delegate(string id, string name) { Owned.Title t; if (!by.TryGetValue(id, out t)) { by[id] = t = new Owned.Title { Name = Library.Clean(name), Source = Store, Install = "itch://install?game_id=" + id }; l.Add(t); } return t; };
            Func<string, string> call = delegate(string who) { string n; if (who == null || !people.TryGetValue(who, out n)) return Store; return string.IsNullOrEmpty(n) ? Lang.T("Conta ") + who : people.Count == 1 ? Store : n; }; Func<Owned.Title, string, Owned.Share> share = delegate(Owned.Title t, string who) { string n = call(who); Owned.Share s = t.By.Find(delegate(Owned.Share x) { return x.Account == n; }); if (s == null) t.By.Add(s = new Owned.Share { Account = n }); return s; };
            foreach (string[] r in own) if (Num(r[1]) && !string.IsNullOrEmpty(r[2]) && Game(r[3])) share(title(r[1], r[2]), r[0]); foreach (One x in here) if (!x.Tool && x.Cave != null && !by.ContainsKey(x.Id)) share(title(x.Id, x.Name), only);
            HashSet<string> told = new HashSet<string>(); foreach (string[] r in time) { Owned.Title t; if (r[1] == null || !by.TryGetValue(r[1], out t) || Whole(r[2]) == 0) continue; Owned.Share s = share(t, r[0]); s.Minutes = (int)Math.Min(60000000, Whole(r[2]) / 60); s.Last = Galaxy.Day(r[3]); told.Add(r[1]); }
            foreach (KeyValuePair<string, string[]> c in cave) { Owned.Title t; if (told.Contains(c.Key) || Whole(c.Value[1]) == 0 || !by.TryGetValue(c.Key, out t)) continue; Owned.Share s = t.By.Count == 1 ? t.By[0] : share(t, only); s.Minutes = (int)Math.Min(60000000, Whole(c.Value[1]) / 60); s.Last = Galaxy.Day(c.Value[2]); } return l;
        }

        // ---- opening
        const string Mark = "itch-run:"; static string runner; static long seen;
        /// The small program of itch that opens a game without a window of the store, with the hours and the sandbox (itchio/itch-setup). The ones of before do not know that order and would answer with the installer, so the word is looked for inside it.
        internal static bool Knows(string exe) { byte[] b = Midway.Bytes(exe, 80 << 20); if (b == null) return false; byte[] w = Encoding.ASCII.GetBytes("run-game"); for (int i = 0; i + w.Length <= b.Length; i++) { int k = 0; while (k < w.Length && b[i + k] == w[k]) k++; if (k == w.Length) return true; } return false; }
        static string Runner { get { string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"itch\itch-setup.exe"); long now; try { if (!File.Exists(f)) return null; now = File.GetLastWriteTimeUtc(f).Ticks; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } lock (gate) { if (seen != now) { runner = Knows(f) ? f : null; seen = now; } return runner; } } }
        /// speaks: whether Windows knows the address of itch. That way it asks for one more yes, in its own window.
        internal static string Play(string id, string runner, Predicate<string> speaks) { return !Num(id) ? null : runner != null ? Mark + id : speaks("itch") ? "itch://install?game_id=" + id + "&launch" : null; }
        internal static string Play(string id) { return Play(id, Runner, Doors.Speaks); }
        internal static string[] Order(string door, string runner) { if (door == null || !door.StartsWith(Mark, StringComparison.Ordinal)) return null; string id = door.Substring(Mark.Length); return runner == null ? new string[] { "itch://install?game_id=" + id + "&launch", "" } : new string[] { runner, "--appname itch --run-game " + id }; }
        internal static string[] Order(string door) { return door != null && door.StartsWith(Mark, StringComparison.Ordinal) ? Order(door, Runner) : null; }
        /// The page of one installation, in its own program: that is where it is removed. null when it did not finish coming.
        internal static string Page(One x) { return x.Cave == null ? null : "itch://caves/" + x.Cave; }
        /// What did not finish, on the line of each game. It does not write how much came.
        internal static void Look(List<Loads.Load> l, List<One> all, bool open)
        {
            foreach (One x in all) { if (!x.Part || x.Tool) continue; Loads.Load had = l.Find(delegate(Loads.Load y) { return y.Source == Store && y.App == x.Id; }); if (had == null) l.Add(had = new Loads.Load { Name = x.Name, Source = Store, App = x.Id, Folder = x.Folder }); had.State = open ? "part" : "pause"; }
        }
    }
}
