using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// GOG Galaxy keeps, in one database on the disk, the games and the hours of GOG and of every other store the person connected there
    /// (EA, Ubisoft, Xbox and so on). It is only read, with the database reader that comes with Windows.
    public static class Galaxy
    {
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_close_v2(IntPtr db);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int size, out IntPtr ask, IntPtr rest);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_step(IntPtr ask);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_finalize(IntPtr ask);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_column_count(IntPtr ask);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern IntPtr sqlite3_column_text(IntPtr ask, int i);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_column_bytes(IntPtr ask, int i);
        const int ReadOnly = 1, Create = 6, Row = 100, Done = 101; static byte[] Z(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }

        /// One question to an open database. false when it does not have that table: each version of Galaxy keeps a little more or less.
        internal static bool Ask(IntPtr db, string sql, Action<string[]> row) { bool cut; return Ask(db, sql, row, out cut); }
        /// cut: it has the table but the answer stopped before the end, because the store was writing or the file is damaged. What came is not all there is, so it is never taken for a shorter list.
        internal static bool Ask(IntPtr db, string sql, Action<string[]> row, out bool cut)
        {
            IntPtr q; int end = sqlite3_prepare_v2(db, Z(sql), -1, out q, IntPtr.Zero); cut = end != 0 && end != 1 /* 1: no such table */; if (end != 0) return false; try { int n = sqlite3_column_count(q); while ((end = sqlite3_step(q)) == Row) { string[] r = new string[n]; for (int i = 0; i < n; i++) { IntPtr p = sqlite3_column_text(q, i); int size = sqlite3_column_bytes(q, i); if (p == IntPtr.Zero) continue; byte[] b = new byte[size]; Marshal.Copy(p, b, 0, size); r[i] = Encoding.UTF8.GetString(b); } if (row != null) row(r); } cut = end != Done; return !cut; } finally { sqlite3_finalize(q); }
        }
        /// write: only the tests make a database.
        internal static bool Open(string file, bool write, Action<IntPtr> use)
        {
            IntPtr db = IntPtr.Zero; try { if (sqlite3_open_v2(Z(file), out db, write ? Create : ReadOnly, IntPtr.Zero) != 0) return false; sqlite3_busy_timeout(db, 800); use(db); return true; } catch (DllNotFoundException) { return false; } catch (EntryPointNotFoundException) { return false; } finally { if (db != IntPtr.Zero) sqlite3_close_v2(db); }
        }
        static readonly string[] Stores = { "gog|GOG", "epic|Epic", "uplay|Ubisoft", "origin|EA", "xboxone|Xbox", "winstore|Xbox", "battlenet|Battle.net", "rockstar|Rockstar", "amazon|Amazon Games", "itch|itch.io", "humble|Humble Bundle", "riot|Riot", "psn|PlayStation", "nswitch|Nintendo Switch", "bethesda|Bethesda", "steam|Steam" };
        internal static string Store_(string key) { int at = (key ?? "").IndexOf('_'); if (at < 1) return null; string p = key.Substring(0, at); foreach (string s in Stores) if (s.StartsWith(p + "|", StringComparison.Ordinal)) return s.Substring(p.Length + 1); return null; }
        /// The program does not say how it writes the date, so a number of seconds and a written date are both understood, and anything else is no date.
        internal static DateTime Day(string s)
        {
            long n; DateTime t = DateTime.MinValue; if (long.TryParse(s, out n)) { if (n > 100000000000L) n /= 1000; if (n > 0 && n < 4102444800L) t = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(n).ToLocalTime(); } else if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out t)) t = DateTime.MinValue; return t.Year < 1995 || t > DateTime.Now.AddDays(2) ? DateTime.MinValue : t;
        }
        /// skip: stores that were already read from their own files, so that nothing counts twice.
        internal static List<Owned.Title> Read(string file, ICollection<string> skip)
        {
            List<Owned.Title> l = new List<Owned.Title>(); if (file == null || !File.Exists(file)) return l; HashSet<string> off = new HashSet<string>(); Dictionary<string, string> names = new Dictionary<string, string>(); Dictionary<string, int> minutes = new Dictionary<string, int>(); Dictionary<string, DateTime> last = new Dictionary<string, DateTime>(); Dictionary<string, List<string>> own = new Dictionary<string, List<string>>(); List<string> people = new List<string>(); // minutes and last: by person and game, with a line between
            Open(file, false, delegate(IntPtr db)
            {
                Action<string[]> mine = delegate(string[] r) { if (r[0] == null) return; string who = r.Length > 1 ? r[1] ?? "" : ""; List<string> of; if (!own.TryGetValue(r[0], out of)) own[r[0]] = of = new List<string>(); if (!of.Contains(who)) of.Add(who); if (!people.Contains(who)) people.Add(who); }; /* userId is in these tables since 2021 at least (GOG-Galaxy-Suggester, createTestDb.ts): each person that signed in to Galaxy here has a number; a version without that column gives one list for all */
                if (!Ask(db, "SELECT DISTINCT gameReleaseKey, userId FROM ProductPurchaseDates", mine)) Ask(db, "SELECT DISTINCT gameReleaseKey FROM ProductPurchaseDates", mine); if (!Ask(db, "SELECT DISTINCT releaseKey, userId FROM LibraryReleases", mine)) Ask(db, "SELECT DISTINCT releaseKey FROM LibraryReleases", mine);
                Ask(db, "SELECT p.releaseKey, t.type, p.value FROM GamePieces p JOIN GamePieceTypes t ON t.id = p.gamePieceTypeId WHERE t.type IN ('title', 'originalTitle', 'dlcs')", delegate(string[] r)
                {
                    if (r[0] == null || r[2] == null) return; object v; try { v = Ai.Js().DeserializeObject(r[2]); } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; } if (r[1] == "dlcs") { foreach (object x in Ai.List(Ai.Get(v, "dlcs"))) if (x is string) off.Add((string)x); return; } string name = Ai.Get(v, "title") as string; if (!string.IsNullOrEmpty(name) && (r[1] == "title" || !names.ContainsKey(r[0]))) names[r[0]] = name;
                });
                Action<string[]> time = delegate(string[] r) { double n; if (r[0] != null && double.TryParse(r[1], NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n > 0) minutes[(r.Length > 2 ? r[2] : "") + "|" + r[0]] = (int)Math.Min(n, 60000000); }; if (!Ask(db, "SELECT releaseKey, SUM(minutesInGame), userId FROM GameTimes GROUP BY releaseKey, userId", time)) Ask(db, "SELECT releaseKey, SUM(minutesInGame) FROM GameTimes GROUP BY releaseKey", time);
                Action<string[]> seen = delegate(string[] r) { DateTime t = Day(r[1]); if (r[0] != null && t > DateTime.MinValue) last[(r.Length > 2 ? r[2] : "") + "|" + r[0]] = t; }; if (!Ask(db, "SELECT gameReleaseKey, MAX(lastPlayedDate), userId FROM LastPlayedDates GROUP BY gameReleaseKey, userId", seen)) Ask(db, "SELECT gameReleaseKey, MAX(lastPlayedDate) FROM LastPlayedDates GROUP BY gameReleaseKey", seen);
                Ask(db, "SELECT releaseKey FROM UserReleaseProperties WHERE isHidden = 1", delegate(string[] r) { if (r[0] != null) off.Add(r[0]); });
            });
            people.Remove(""); people.Sort(StringComparer.Ordinal); bool many = people.Count > 1; foreach (string k in own.Keys) { string name, store = Store_(k); if (off.Contains(k) || store == null || skip.Contains(store) || !names.TryGetValue(k, out name) || !Regex.IsMatch(k, @"^[\w.-]{3,120}$")) continue; Owned.Title t = new Owned.Title { Name = Library.Clean(name), Source = store, Install = "goggalaxy://openGameView/" + k }; /* the hours nobody signed stay with the first */ List<string> of = own[k]; foreach (string who in people) if ((minutes.ContainsKey(who + "|" + k) || last.ContainsKey(who + "|" + k)) && !of.Contains(who)) of.Add(who); if (of.Count > 1) of.Remove(""); of.Sort(StringComparer.Ordinal);
                for (int i = 0; i < of.Count; i++) { string who = of[i]; Owned.Share s = new Owned.Share { Account = many && who != "" ? store + ", " + Lang.T("conta") + " " + (people.IndexOf(who) + 1) : store }; int n; DateTime d; if (minutes.TryGetValue(who + "|" + k, out n)) s.Minutes = n; if (i == 0 && who != "" && minutes.TryGetValue("|" + k, out n)) s.Minutes += n; if (last.TryGetValue(who + "|" + k, out d) || i == 0 && last.TryGetValue("|" + k, out d)) s.Last = d; t.By.Add(s); } l.Add(t); }
            return l;
        }
        internal static string Where { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"GOG.com\Galaxy\storage\galaxy-2.0.db"); } }
    }
}
