using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What a game that is not on Steam is: a text, who made it, the kind and the first date. First from what GOG Galaxy already left on this disk; then from
    /// Wikidata (data given to the public domain, CC0) and Wikipedia (text under CC BY-SA 4.0), which answer without an account and without a key. Only the name
    /// of the game goes out. The pictures of these pages are mostly not free, so the picture is the one of the game itself, from this disk.
    public sealed class Leaflet
    {
        public string Name { get; set; } public string Time { get; set; } public string Text { get; set; } public string Maker { get; set; } public string Seller { get; set; } public string Kinds { get; set; } public string Out { get; set; }
        /// From: where it was read, null when nobody had it. Pick: the item the person chose, "none" when it is none of them. Among: the ones with the same name, for the person to choose.
        public string From { get; set; } public string Link { get; set; } public string Pick { get; set; } public string Speech { get; set; } public List<string[]> Among { get; set; } public Leaflet() { Among = new List<string[]>(); }
        static readonly string[] Public = { "Epic", "GOG", "EA", "Ubisoft", "Battle.net", "Xbox", "Riot", "Rockstar", "Amazon Games" };
        /// The name of a game of a store is known to everybody. The one of a loose folder may not be, so it only goes out when the person asks.
        internal static bool Known(string source) { return Array.IndexOf(Public, source) >= 0; }
        internal bool Old(DateTime now) { DateTime t = Store.Time(Time); return t == DateTime.MinValue || t > now || (now - t).TotalDays >= (From == null ? 7 : 30) || Speech != Folio.Speech; }
        /// Letters and numbers only, of any alphabet: what two spellings of one name have in common.
        internal static string Bare(string s) { StringBuilder b = new StringBuilder(); foreach (char c in Library.Clean(s ?? "").Normalize(NormalizationForm.FormD)) if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c)); return b.ToString(); }
        static object Json(string s) { try { return Ai.Js().DeserializeObject(s ?? ""); } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        static string Day(DateTime t) { return t.ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture); }

        // ---- GOG Galaxy
        /// What Galaxy calls the game. id: the number of GOG, when it is one of its own.
        internal static string Key(IntPtr db, string source, string name, string id)
        {
            string found = null, want = Bare(name); if (source == "GOG" && Regex.IsMatch(id ?? "", @"^\d{1,20}$")) { Galaxy.Ask(db, "SELECT releaseKey FROM GamePieces WHERE releaseKey = 'gog_" + id + "' LIMIT 1", delegate(string[] r) { found = r[0]; }); if (found != null) return found; } if (want == "") return null;
            Galaxy.Ask(db, "SELECT p.releaseKey, p.value FROM GamePieces p JOIN GamePieceTypes t ON t.id = p.gamePieceTypeId WHERE t.type IN ('title', 'originalTitle')", delegate(string[] r) { if (found == null && r[0] != null && Regex.IsMatch(r[0], @"^[\w.\-]{3,120}$") && Galaxy.Store_(r[0]) == source && Bare(Ai.Str(Json(r[1]), "title")) == want) found = r[0]; }); return found;
        }
        /// null when Galaxy is not here or does not know the game.
        internal static Leaflet Near(string file, string source, string name, string id)
        {
            Leaflet s = null; if (file == null || !File.Exists(file)) return null; Galaxy.Open(file, false, delegate(IntPtr db)
            {
                string key = Key(db, source, name, id); if (key == null) return; Dictionary<string, object> p = new Dictionary<string, object>(); Galaxy.Ask(db, "SELECT t.type, p.value FROM GamePieces p JOIN GamePieceTypes t ON t.id = p.gamePieceTypeId WHERE p.releaseKey = '" + key + "' AND t.type IN ('summary', 'meta', 'originalMeta')", delegate(string[] r) { object o = Json(r[1]); if (r[0] != null && o is Dictionary<string, object>) p[r[0]] = o; });
                object text, meta; p.TryGetValue("summary", out text); if (!p.TryGetValue("meta", out meta)) p.TryGetValue("originalMeta", out meta); Leaflet x = new Leaflet { Name = name, From = "GOG Galaxy", Text = Folio.Words(Ai.Str(text, "summary"), 420), Maker = Folio.Names(Ai.Get(meta, "developers"), null), Seller = Folio.Names(Ai.Get(meta, "publishers"), null), Kinds = Folio.Names(Ai.Get(meta, "genres"), null) };
                double when; if (double.TryParse(Convert.ToString(Ai.Get(meta, "releaseDate"), CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out when) && when > 0 && when < 4102444800.0) x.Out = Day(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(when)); if (x.Text != "" || x.Kinds != null || x.Maker != null || x.Out != null) s = x;
            }); return s;
        }

        // ---- Wikidata and Wikipedia
        internal const string Data = "https://www.wikidata.org/w/api.php?format=json&action="; internal static string E(string s) { return Uri.EscapeDataString(s); }
        /// Wikimedia asks each program to say its own name.
        internal static Func<string, string> Ask = delegate(string url)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 12000; q.UserAgent = "BoxBox/" + Renew.Mine; q.AllowAutoRedirect = false; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            try { using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) { if (r.StatusCode != HttpStatusCode.OK) throw new InvalidOperationException("Wikimedia"); using (StreamReader s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { char[] c = new char[4 << 20]; int n = s.ReadBlock(c, 0, c.Length); return new string(c, 0, n); } } } catch (WebException e) { throw new InvalidOperationException("Wikimedia", e); } catch (IOException e) { throw new InvalidOperationException("Wikimedia", e); }
        };
        internal static object Told(string url, Func<string, string> ask) { object o = Json(ask(url)); if (!(o is Dictionary<string, object>) || Ai.Get(o, "error") != null) throw new InvalidOperationException("Wikimedia"); return o; }
        /// The values of one property, the ones that were withdrawn left out. When some are marked as the best, only those.
        static List<object> Claims(object item, string p)
        {
            List<object> l = new List<object>(), best = new List<object>(); foreach (object c in Ai.List(Ai.Get(Ai.Get(item, "claims"), p))) { string rank = Ai.Str(c, "rank"); object v = Ai.Get(Ai.Get(Ai.Get(c, "mainsnak"), "datavalue"), "value"); if (v == null || rank == "deprecated") continue; l.Add(v); if (rank == "preferred") best.Add(v); } return best.Count > 0 ? best : l;
        }
        static string[] Tongues { get { return Lang.En ? new string[] { "en", "mul" } : new string[] { "pt-br", "pt", "mul", "en" }; } }
        internal static string Label(object item, string part) { foreach (string t in Tongues) { string s = Ai.Str(Ai.Get(Ai.Get(item, part), t), "value"); if (s != "") return Folio.Words(s, 80); } return ""; }
        internal static bool Called(object item, string want) { foreach (string t in new string[] { "pt-br", "pt", "en", "mul" }) { if (Bare(Ai.Str(Ai.Get(Ai.Get(item, "labels"), t), "value")) == want) return true; foreach (object a in Ai.List(Ai.Get(Ai.Get(item, "aliases"), t))) if (Bare(Ai.Str(a, "value")) == want) return true; } return false; }
        /// The number GOG gives to a game is written beside its address there.
        static bool Numbered(object item, string id) { foreach (object c in Ai.List(Ai.Get(Ai.Get(item, "claims"), "P2725"))) foreach (object q in Ai.List(Ai.Get(Ai.Get(c, "qualifiers"), "P12727"))) if (Ai.Get(Ai.Get(q, "datavalue"), "value") as string == id) return true; return false; }
        /// The first day it came out, with only what is known of it: a day, a month or a year.
        internal static string First(object item)
        {
            string best = null; int fine = 0; foreach (object v in Claims(item, "P577")) { string t = Ai.Str(v, "time"); int p; if (!Regex.IsMatch(t, @"^\+(?:19|20)\d\d-\d\d-\d\dT") || !int.TryParse(Convert.ToString(Ai.Get(v, "precision"), CultureInfo.InvariantCulture), out p) || p < 9) continue; t = t.Substring(1, 10); if (best == null || string.CompareOrdinal(t.Substring(0, 4), best.Substring(0, 4)) < 0 || t.Substring(0, 4) == best.Substring(0, 4) && (fine == 9 && p > 9 || p > 9 && string.CompareOrdinal(t, best) < 0)) { best = t; fine = p; } }
            if (best == null) return null; int y = int.Parse(best.Substring(0, 4)), m = int.Parse(best.Substring(5, 2)), d = int.Parse(best.Substring(8, 2)); if (fine == 9 || m < 1 || m > 12) return y.ToString(); if (fine == 10 || d < 1 || d > DateTime.DaysInMonth(y, m)) return new DateTime(y, m, 1).ToString(Lang.En ? "MMMM yyyy" : "MMMM 'de' yyyy", Lang.Culture); return Day(new DateTime(y, m, d));
        }
        static List<string> Items(object item, string p) { List<string> l = new List<string>(); foreach (object v in Claims(item, p)) { string id = Ai.Str(v, "id"); if (Regex.IsMatch(id, @"^Q\d+$") && !l.Contains(id) && l.Count < 4) l.Add(id); } return l; }
        /// Asks for the game by its name. pick: the item the person already chose. What is not certain is not guessed: two games with one name are both given back.
        /// Throws InvalidOperationException when they do not answer.
        internal static Leaflet Far(string name, string id, string pick, Func<string, string> ask)
        {
            Leaflet s = new Leaflet { Name = name, Pick = pick }; string want = Bare(name), ids; if (pick == "none" || want == "") return s; if (pick != null) { if (!Regex.IsMatch(pick, @"^Q\d+$")) return s; ids = pick; } else
            {
                List<string> l = new List<string>(); string plain = Regex.Replace(Library.Clean(name), "[\"\\\\]", " ").Trim(); if (plain.Length > 120) return s; foreach (object x in Ai.List(Ai.Get(Ai.Get(Told(Data + "query&list=search&srlimit=20&srsearch=" + E("haswbstatement:P31=Q7889 inlabel:\"" + plain + "\""), ask), "query"), "search"))) { string q = Ai.Str(x, "title"); if (Regex.IsMatch(q, @"^Q\d+$")) l.Add(q); } if (l.Count == 0) return s; ids = string.Join("|", l.ToArray());
            }
            object all = Ai.Get(Told(Data + "wbgetentities&props=" + E("labels|aliases|descriptions|claims|sitelinks") + "&languages=" + E("pt-br|pt|en|mul") + "&sitefilter=" + E("ptwiki|enwiki") + "&ids=" + E(ids), ask), "entities"), item = null; List<string> same = new List<string>(); foreach (string q in ids.Split('|')) { object x = Ai.Get(all, q); if (x == null || Ai.Get(x, "missing") != null) continue; if (pick != null || id != null && Numbered(x, id)) { same.Clear(); same.Add(q); break; } if (Called(x, want)) same.Add(q); }
            if (same.Count == 0) return s; if (same.Count > 1) { foreach (string q in same) { object x = Ai.Get(all, q); string what = Label(x, "descriptions"), day = First(x); if (s.Among.Count < 8) s.Among.Add(new string[] { q, Label(x, "labels"), what != "" ? what : day ?? "" }); } return s; }
            item = Ai.Get(all, same[0]); List<string> kinds = Items(item, "P136"), makers = Items(item, "P178"), sellers = Items(item, "P123"), names = new List<string>(); foreach (List<string> l in new List<string>[] { kinds, makers, sellers }) foreach (string q in l) if (!names.Contains(q)) names.Add(q);
            object called = names.Count == 0 ? null : Ai.Get(Told(Data + "wbgetentities&props=labels&languages=" + E("pt-br|pt|en|mul") + "&ids=" + E(string.Join("|", names.ToArray())), ask), "entities"); Converter<List<string>, string> say = delegate(List<string> l) { List<string> w = new List<string>(); foreach (string q in l) { string t = Label(Ai.Get(called, q), "labels"); if (t != "") w.Add(t); } return w.Count == 0 ? null : string.Join(", ", w.ToArray()); };
            s.Kinds = say(kinds); s.Maker = say(makers); s.Seller = say(sellers); s.Out = First(item); s.Pick = pick; s.From = "Wikidata"; s.Link = "https://www.wikidata.org/wiki/" + same[0];
            object sites = Ai.Get(item, "sitelinks"); string here = Lang.En ? "" : Ai.Str(Ai.Get(sites, "ptwiki"), "title"), there = Ai.Str(Ai.Get(sites, "enwiki"), "title"), land = here != "" ? "pt" : "en", page = here != "" ? here : there; if (page == "") return s;
            foreach (KeyValuePair<string, object> x in Ai.Get(Ai.Get(Told("https://" + land + ".wikipedia.org/w/api.php?format=json&action=query&prop=extracts&exintro=1&explaintext=1&exchars=500&redirects=1&titles=" + E(page), ask), "query"), "pages") as Dictionary<string, object> ?? new Dictionary<string, object>()) { string t = Folio.Words(Ai.Str(x.Value, "extract"), 420); if (t == "") continue; s.Text = t; s.From = here == "" && !Lang.En ? Lang.T("Wikipédia em inglês e Wikidata") : Lang.T("Wikipédia e Wikidata"); s.Link = "https://" + land + ".wikipedia.org/wiki/" + E(page.Replace(' ', '_')); }
            return s;
        }
        internal static bool Safe(string link) { Uri u; return Uri.TryCreate(link, UriKind.Absolute, out u) && u.Scheme == "https" && u.IsDefaultPort && u.UserInfo == "" && (u.Host == "www.wikidata.org" || u.Host == "pt.wikipedia.org" || u.Host == "en.wikipedia.org"); }

        // ---- kept
        static string Place(string folder, string game) { return folder == null || !Regex.IsMatch(game ?? "", @"^[a-z0-9\-]{1,120}$") ? null : Path.Combine(folder, @"fichas\fora-" + game + ".json"); }
        internal static Leaflet Read(string folder, string game, string name) { string f = Place(folder, game); if (f == null) return null; try { if (!File.Exists(f)) return null; Leaflet s = Ai.Js().Deserialize<Leaflet>(File.ReadAllText(f)); if (s == null || s.Name != name) return null; s.Among = s.Among ?? new List<string[]>(); s.Among.RemoveAll(delegate(string[] a) { return a == null || a.Length < 3 || a[0] == null || !Regex.IsMatch(a[0], @"^Q\d+$"); }); return s; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null; }
        internal static void Keep(string folder, string game, Leaflet s, DateTime now) { string f = Place(folder, game); s.Time = Store.Stamp(now); s.Speech = Folio.Speech; if (f == null) return; try { Directory.CreateDirectory(Path.GetDirectoryName(f)); Store.Write(f, Ai.Js().Serialize(s)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// Achievements outside Steam, only from open files on this disk.
    static class Laurels
    {
        static string Q(string s) { return "'" + s.Replace("'", "''") + "'"; }
        /// What GOG Galaxy keeps of one game, for each person that signed in to it here: its own games and the ones of the stores connected there. The tables are the ones
        /// Vesper (achievements.rs) and Achievement Labs (GogCatalogReader.cs) read; the count alone is what Game Deck (Achievements.cs) reads.
        internal static List<Feats> Galaxy_(string file, string source, string name, string id)
        {
            List<Feats> all = new List<Feats>(); if (file == null || !File.Exists(file)) return all; Galaxy.Open(file, false, delegate(IntPtr db)
            {
                string key = Leaflet.Key(db, source, name, id); if (key == null) return; List<string> people = new List<string>(); foreach (string t in new string[] { "ProductPurchaseDates", "LibraryReleases" }) Galaxy.Ask(db, "SELECT DISTINCT userId FROM " + t, delegate(string[] r) { if (!string.IsNullOrEmpty(r[0]) && !people.Contains(r[0])) people.Add(r[0]); }); people.Sort(StringComparer.Ordinal); Func<string, string> who = delegate(string p) { int at = people.IndexOf(p ?? ""); return people.Count > 1 && at >= 0 ? source + ", " + Lang.T("conta") + " " + (at + 1) : source; };
                Dictionary<string, int> speech = new Dictionary<string, int>(); Galaxy.Ask(db, "SELECT id, code FROM Languages", delegate(string[] r) { string c = (r[1] ?? "").ToLowerInvariant(); if (r[0] != null) speech[r[0]] = c.StartsWith(Lang.En ? "en" : "pt-br") ? 0 : c.StartsWith(Lang.En ? "en" : "pt") ? 1 : c.StartsWith("en") ? 2 : 3; });
                Dictionary<string, string[]> words = new Dictionary<string, string[]>(); Dictionary<string, int> rank = new Dictionary<string, int>(); Galaxy.Ask(db, "SELECT apikey, name, description, languageId FROM LocalizedAchievements WHERE gameReleaseKey = " + Q(key), delegate(string[] r) { int n, had; if (string.IsNullOrEmpty(r[0]) || string.IsNullOrEmpty(r[1])) return; if (!speech.TryGetValue(r[3] ?? "", out n)) n = 3; if (rank.TryGetValue(r[0], out had) && had <= n) return; rank[r[0]] = n; words[r[0]] = new string[] { r[1], r[2] ?? "" }; });
                Dictionary<string, string[]> list = new Dictionary<string, string[]>(); Action<string[]> one = delegate(string[] r) { if (!string.IsNullOrEmpty(r[0])) list[r[0]] = r; }; if (!Galaxy.Ask(db, "SELECT apikey, rarity, isVisible FROM Achievements WHERE gameReleaseKey = " + Q(key), one)) Galaxy.Ask(db, "SELECT apikey, NULL, NULL FROM Achievements WHERE gameReleaseKey = " + Q(key), one);
                Dictionary<string, Dictionary<string, DateTime>> won = new Dictionary<string, Dictionary<string, DateTime>>(); Galaxy.Ask(db, "SELECT userId, apikey, isUnlocked, unlockTime FROM UserAchievements WHERE gameReleaseKey = " + Q(key), delegate(string[] r) { Dictionary<string, DateTime> w; if (r[0] == null || r[1] == null) return; if (!won.TryGetValue(r[0], out w)) won[r[0]] = w = new Dictionary<string, DateTime>(); if (r[2] == "1" && list.ContainsKey(r[1])) w[r[1]] = Galaxy.Day(r[3]); });
                foreach (KeyValuePair<string, Dictionary<string, DateTime>> p in won)
                {
                    if (list.Count == 0) break; Feats f = new Feats { Who = who(p.Key), Got = p.Value.Count, Total = list.Count }; foreach (string[] a in list.Values) { string[] w; DateTime t; double rare; if (!words.TryGetValue(a[0], out w)) continue; double.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out rare); Feats.One o = new Feats.One { Name = w[0], Text = w[1], Rare = rare > 0 && rare <= 100 ? rare : 0 }; if (p.Value.TryGetValue(a[0], out t)) { o.When = t; if (t > DateTime.MinValue) f.Last.Add(o); } else if (a[2] != "0") f.Next.Add(o); } f.Last.Sort(delegate(Feats.One a, Feats.One b) { return b.When.CompareTo(a.When); }); f.Next.Sort(delegate(Feats.One a, Feats.One b) { return b.Rare.CompareTo(a.Rare); }); all.Add(f);
                }
                if (all.Count > 0) return; const string count = " FROM GamePieces p JOIN GamePieceTypes t ON t.id = p.gamePieceTypeId WHERE t.type = 'myAchievementsCount' AND p.releaseKey = "; Action<string[]> sum = delegate(string[] r) { object o; try { o = Ai.Js().DeserializeObject(r[0] ?? ""); } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; } object n = Ai.Get(o, "all"), k = Ai.Get(o, "unlocked"); if (!(n is int) || !(k is int) || (int)n <= 0 || (int)k < 0 || (int)k > (int)n) return; string p = who(r.Length > 1 ? r[1] : null); if (!all.Exists(delegate(Feats f) { return f.Who == p; })) all.Add(new Feats { Who = p, Got = (int)k, Total = (int)n }); }; if (!Galaxy.Ask(db, "SELECT p.value, p.userId" + count + Q(key), sum)) Galaxy.Ask(db, "SELECT p.value" + count + Q(key), sum);
            }); all.Sort(delegate(Feats a, Feats b) { return b.Got.CompareTo(a.Got); }); return all;
        }
        /// The achievements a game of Ubisoft has, with name and what to do, from the file its program keeps of each game (as in Achievement Watcher, uplay.js). Which ones
        /// the person already has is in no open file. null: none is kept here.
        internal static List<string[]> Ubisoft(string home, string id)
        {
            if (home == null || !Regex.IsMatch(id ?? "", @"^\d{1,10}$")) return null; try
            {
                string dir = Path.Combine(home, @"cache\achievements"); if (!Directory.Exists(dir)) return null; string[] files = Directory.GetFiles(dir, id + "_*"); Array.Sort(files, StringComparer.OrdinalIgnoreCase); foreach (string f in files) try
                {
                    using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (ZipArchive z = new ZipArchive(s, ZipArchiveMode.Read))
                    {
                        ZipArchiveEntry best = null; int rank = 9; foreach (ZipArchiveEntry e in z.Entries) { Match m = Regex.Match(e.FullName, @"^([a-z]+)-([A-Z]+)_loc\.txt$"); if (!m.Success || e.Length > 1 << 20) continue; string l = m.Groups[1].Value; int n = l == (Lang.En ? "en" : "pt") ? m.Groups[2].Value == (Lang.En ? "US" : "BR") ? 0 : 1 : l == "en" ? 2 : 3; if (n < rank) { rank = n; best = e; } } if (best == null) continue;
                        List<string[]> all = new List<string[]>(); using (StreamReader r = new StreamReader(best.Open(), Encoding.UTF8)) { string line; while ((line = r.ReadLine()) != null && all.Count < 1000) { string[] c = line.Split('\t'); if (c.Length > 1 && c[1].Trim() != "") all.Add(new string[] { Folio.Words(c[1], 110), c.Length > 2 ? Folio.Words(c[2], 260) : "" }); } } if (all.Count > 0) return all;
                    }
                } catch (InvalidDataException) { }
            } catch (IOException) { } catch (UnauthorizedAccessException) { } return null;
        }
        /// For the conversation: how many of how many, of a game that is not of Steam. null when no open file says.
        internal static string Answer(Loads.Load x)
        {
            List<Feats> f = Galaxy_(Galaxy.Where, x.Source, x.Name, x.App); if (f.Count > 0) return x.Name + ": " + string.Join("; ", f.ConvertAll<string>(delegate(Feats y) { return y.Got + Lang.T(" de ") + y.Total + (f.Count > 1 ? " (" + y.Who + ")" : ""); }).ToArray()) + "."; List<string[]> l = x.Source == "Ubisoft" ? Ubisoft(UbiHall.Home, x.App) : null; return l != null ? x.Name + Lang.T(" tem ") + l.Count + Lang.T(" conquistas. Quais você já fez a Ubisoft não deixa no disco.") : null;
        }
    }

    /// The part "Sobre" of a game that is not of Steam.
    sealed partial class Ui
    {
        string leafletOf; Leaflet leaflet; List<Feats> won; List<string[]> goals; bool leafletBusy, leafletLost, goalsOpen; internal bool sampleOutside; string sampleSteam; readonly Dictionary<string, int> sought_ = new Dictionary<string, int>(); /* how many times each game was looked for: only the last one counts */
        bool Past__(string at, int turn) { lock (sought_) { int n; return sought_.TryGetValue(at, out n) && n != turn; } }
        /// pick: what the person chose, "" to look again from the start. near: only what is on this disk. The name of the game only goes out with near off.
        void Learn(GameInfo g, string pick, bool near)
        {
            if (example) return; string at = game, folder = Folder, name = g.Name, source = g.Source, home = Haul.Home(g.Path); int turn; lock (sought_) { sought_.TryGetValue(at, out turn); sought_[at] = ++turn; } leafletBusy = true; leafletLost = false; ThreadPool.QueueUserWorkItem(delegate
            {
                Leaflet s = null; List<Feats> f = new List<Feats>(); List<string[]> l = null; bool lost = false, blind = false; string id = null; try
                {
                    Loads.Load x = home == null ? null : Rivals.All(false).Find(delegate(Loads.Load y) { return home.StartsWith(y.Folder + "\\", StringComparison.OrdinalIgnoreCase); }); if (x != null) { id = x.App; source = x.Source; } f = Laurels.Galaxy_(Galaxy.Where, source, name, id); if (source == "Ubisoft" && f.Count == 0) l = Laurels.Ubisoft(UbiHall.Home, id); s = pick == null ? Leaflet.Near(Galaxy.Where, source, name, id) : null;
                } catch (Exception) { blind = true; } if (s == null && pick != "") try { s = Leaflet.Read(folder, at, name); } catch (Exception) { } /* also when Galaxy broke: what the person chose before is there */
                bool ask = !near && (pick != null || s == null || s.From != "GOG Galaxy" && s.Old(DateTime.Now)); Seen_(at, turn, s, f, l, blind, ask, false); if (!ask) return; try { Leaflet n = Leaflet.Far(name, source == "GOG" ? id : null, pick == "" ? null : pick ?? (s == null ? null : s.Pick), Leaflet.Ask); if (n.Pick == "none" && s != null) n.Among = s.Among; lock (sought_) { if (Past__(at, turn)) return; Leaflet.Keep(folder, at, n, DateTime.Now); } s = n; } catch (InvalidOperationException) { lost = true; } catch (Exception) { lost = true; } Seen_(at, turn, s, f, l, blind, false, lost);
            });
        }
        void Seen_(string at, int turn, Leaflet s, List<Feats> f, List<string[]> l, bool blind, bool busy, bool lost) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (leafletOf != at || Past__(at, turn)) return; leaflet = s; won = blind ? null : f; goals = l; leafletBusy = busy; leafletLost = lost; if (page == "games" && game == at && Get<StackPanel>("GameAbout").Visibility == Visibility.Visible) About_(); })); }
        static void Facts_(StackPanel p, List<string[]> facts) { foreach (string[] f in facts) { DockPanel r = new DockPanel(); r.Margin = new Thickness(0, 3, 0, 3); TextBlock a = Bare_(f[0]); a.Width = 170; r.Children.Add(a); TextBlock v = new TextBlock(); v.Text = f[1]; v.TextWrapping = TextWrapping.Wrap; r.Children.Add(v); p.Children.Add(r); } }
        static TextBlock Bare_(string s) { TextBlock t = new TextBlock(); t.Text = s; t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); return t; }
        /// The achievements did not open: the card stays in its place and says so, with the way to try again.
        void NoFeats_(StackPanel to, Action again) { Part_(to, Lang.T("Conquistas"), null, delegate(StackPanel s) { s.Children.Add(Failed_(Lang.T("Não consegui ler as conquistas"), Lang.T("O arquivo que as guarda neste disco não abriu agora. Nada foi mexido."), Retry_(again))); }); }
        void Foreign_(StackPanel to, GameInfo g)
        {
            if (leafletOf != game) { leafletOf = game; leaflet = null; won = null; goals = null; leafletBusy = leafletLost = goalsOpen = false; if (example) SampleSheet(); else Learn(g, null, !Leaflet.Known(g.Source)); } bool has = leaflet != null && leaflet.From != null, choose = !has && leaflet != null && leaflet.Pick == null && leaflet.Among.Count > 0, asked = leaflet != null; Action<string> look = delegate(string pick) { Learn(g, pick, false); About_(); };
            Part_(to, Lang.T("Sobre"), leafletBusy ? has ? Lang.T("Atualizando") : null : has && leaflet.Time != null ? Lang.T("Visto ") + Clock.When(Store.Time(leaflet.Time), Moment_) : null, delegate(StackPanel s)
            {
                if (!has)
                {
                    if (leafletBusy) { s.Children.Add(Reading_(Lang.T("Lendo a ficha do jogo"), Lang.T("Olho o que já está neste disco e depois a Wikidata e a Wikipédia."))); return; } if (leafletLost) { s.Children.Add(Failed_(Lang.T("A Wikipédia não respondeu"), Lang.T("Não havia cópia guardada da ficha deste jogo. Confira a internet e tente de novo."), Retry_(delegate { look(null); }))); return; }
                    if (choose) { StackPanel q = new StackPanel(); q.Margin = new Thickness(0, 10, 0, 4); TextBlock t = new TextBlock(); t.Text = Lang.T("Há mais de um jogo com este nome. Qual é o seu?"); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, 0, 0, 10); q.Children.Add(t); foreach (string[] a in leaflet.Among) { string id = a[0]; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 1, -10, 1); StackPanel w = new StackPanel(); TextBlock n = new TextBlock(); n.Text = a[1]; n.FontWeight = FontWeights.SemiBold; w.Children.Add(n); if (a[2] != "") w.Children.Add(Small(Talk.Upper(a[2]))); b.Content = w; AutomationProperties.SetName(b, a[1] + ", " + a[2]); b.Click += delegate { look(id); }; q.Children.Add(b); } Button no = Chip(Lang.T("Nenhum destes"), delegate { look("none"); }); no.HorizontalAlignment = HorizontalAlignment.Left; no.Margin = new Thickness(0, 10, 0, 0); q.Children.Add(no); s.Children.Add(q); return; }
                    s.Children.Add(Nothing("\uE946", Lang.T("Sem ficha deste jogo"), asked ? Lang.T("Não achei este jogo na Wikidata nem na Wikipédia, que são abertas e não pedem conta. As lojas só mostram a ficha delas a quem entra.") : Lang.T("Este jogo não veio de uma loja que eu conheça. Posso procurar a ficha na Wikidata e na Wikipédia: só o nome dele sai deste computador."))); WrapPanel way = new WrapPanel(); way.Margin = new Thickness(0, 0, 0, 8); way.Children.Add(Chip(asked ? leaflet.Among.Count > 0 ? Lang.T("Escolher de novo") : Lang.T("Procurar de novo") : Lang.T("Procurar a ficha"), delegate { if (example) return; if (asked && leaflet.Among.Count > 0) { leaflet.Pick = null; About_(); } else { leaflet = null; look(""); } })); s.Children.Add(way); return;
                }
                DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 10, 0, 6); FrameworkElement face = Badge(game, g, 96); face.VerticalAlignment = VerticalAlignment.Top; face.Margin = new Thickness(0, 0, 22, 0); DockPanel.SetDock(face, Dock.Left); d.Children.Add(face); StackPanel p = new StackPanel(); if (!string.IsNullOrEmpty(leaflet.Text)) { TextBlock t = new TextBlock(); t.Text = leaflet.Text; t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 21; t.Margin = new Thickness(0, 0, 0, 12); p.Children.Add(t); }
                List<string[]> facts = new List<string[]>(); foreach (string[] f in new string[][] { new string[] { Lang.T("Primeiro lançamento"), leaflet.Out }, new string[] { Lang.T("Estúdio"), leaflet.Maker }, new string[] { Lang.T("Editora"), leaflet.Seller == leaflet.Maker ? null : leaflet.Seller }, new string[] { Lang.T("Gênero"), leaflet.Kinds == null ? null : Talk.Upper(leaflet.Kinds) }, new string[] { Lang.T("De onde veio"), leaflet.From + (string.IsNullOrEmpty(leaflet.Text) || leaflet.From == "GOG Galaxy" || leaflet.From == "Wikidata" ? "" : Lang.T(", texto sob CC BY-SA 4.0")) } }) if (!string.IsNullOrEmpty(f[1])) facts.Add(f); Facts_(p, facts);
                if (leafletLost) p.Children.Add(Small(Lang.T("A Wikipédia não respondeu agora. Isto é da última vez."))); if (leaflet.From != "GOG Galaxy") { WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, 10, 0, 0); if (Leaflet.Safe(leaflet.Link)) row.Children.Add(Chip(Lang.T("Abrir a página"), delegate { if (Leaflet.Safe(leaflet.Link)) Open(leaflet.Link); })); row.Children.Add(Chip(Lang.T("Não é este jogo"), delegate { look("none"); })); p.Children.Add(row); } d.Children.Add(p); s.Children.Add(d);
            });
            if (won != null) foreach (Feats f in won) Feats_(to, f); if (goals != null && goals.Count > 0) Goals_(to); if (leafletBusy && won == null) return; if (won == null) NoFeats_(to, delegate { Learn(g, null, !Leaflet.Known(g.Source)); About_(); }); else if (won.Count == 0 && goals == null && Leaflet.Known(g.Source)) { TextBlock t = Small(g.Source == "GOG" ? Lang.T("Conquistas: a GOG só as guarda neste disco pelo GOG Galaxy, com a sua conta nele.") : Lang.T("Conquistas: esta loja não as deixa abertas no disco. Com a conta dela ligada no GOG Galaxy, elas aparecem aqui.")); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(4, 14, 0, 0); to.Children.Add(t); }
        }
        /// The achievements a game has, without saying which ones are done: nobody says.
        void Goals_(StackPanel to)
        {
            Part_(to, Lang.T("Conquistas"), Count(goals.Count, Lang.T("no jogo"), Lang.T("no jogo")), delegate(StackPanel s)
            {
                TextBlock t = Small(Lang.T("Quais você já fez a Ubisoft não deixa no disco. Com a conta dela ligada no GOG Galaxy, os números aparecem aqui.")); t.LineHeight = 19; t.Margin = new Thickness(0, 6, 0, 8); s.Children.Add(t); for (int i = 0; i < goals.Count && (goalsOpen || i < 5); i++) { StackPanel q = new StackPanel(); q.Margin = new Thickness(0, 6, 0, 6); TextBlock a = new TextBlock(); a.Text = goals[i][0]; a.FontWeight = FontWeights.SemiBold; a.TextWrapping = TextWrapping.Wrap; q.Children.Add(a); if (goals[i][1] != "") q.Children.Add(Small(goals[i][1])); s.Children.Add(q); } if (goals.Count > 5) { Button b = Chip(goalsOpen ? Lang.T("Mostrar menos") : Lang.T("Mostrar todas"), delegate { goalsOpen = !goalsOpen; About_(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 8, 0, 4); s.Children.Add(b); }
            });
        }
        void SampleSheet()
        {
            Only(); won = new List<Feats>(); if (staged_ == "lendo") { leafletBusy = true; won = null; return; } if (staged_ == "falha") { leafletLost = true; won = null; return; } leaflet = new Leaflet { Name = "Lua Torta", Time = Store.Stamp(Moment_.AddDays(-3)) }; if (staged_ == "vazio") return; if (staged_ == "lista") { leaflet.Among.Add(new string[] { "Q1", "Lua Torta", Lang.T("jogo eletrônico de 2006") }); leaflet.Among.Add(new string[] { "Q2", "Lua Torta", Lang.T("jogo eletrônico de 2023") }); return; }
            leaflet.From = Lang.T("Wikipédia e Wikidata"); leaflet.Link = "https://www.wikidata.org/wiki/Q1"; leaflet.Text = Lang.T("Uma lua que não para no lugar, uma cidade que gira com ela e alguém que precisa consertar as duas antes do amanhecer."); leaflet.Maker = "Estúdio Torto"; leaflet.Kinds = Lang.T("Aventura"); leaflet.Out = new DateTime(2023, 8, 11).ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture); goals = new List<string[]>(); foreach (string n in new string[] { Lang.T("Primeira volta"), Lang.T("Maré alta"), Lang.T("Sem perder o chão"), Lang.T("Relojoeiro") }) goals.Add(new string[] { n, "" });
        }
    }
}
