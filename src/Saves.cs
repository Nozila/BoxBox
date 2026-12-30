using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// Where a game keeps the progress of the person, when it was last written, and copies of it that can come back. The places come from what
    /// Steam keeps on this disk and from the public list of the Ludusavi project, which comes by itself the first time it is needed, unless the person turned that off.
    public sealed class Saves
    {
        /// Shops: the stores this place is about. Empty: any.
        public sealed class Rule { public string Path; public bool Only; /* settings, not progress */ public readonly List<string> Shops = new List<string>(); }
        public sealed class Game_ { public string Title, App, Alias; public bool Registry; public readonly List<string> Clouds = new List<string>(); public readonly List<Rule> Rules = new List<Rule>(), Keys = new List<Rule>(); }
        /// One file: where it is, and its address in words that also work on another account or computer: "winDocuments/Lua/1.sav".
        public sealed class Piece { public string Full, Place; public long Size, Ticks; }
        public sealed class Copy { public string File; public DateTime When; public long Size; }
        /// What is written inside each copy.
        public sealed class Line_ { public string N { get; set; } public long L { get; set; } public long T { get; set; } public string H { get; set; } }

        public readonly List<Piece> Files = new List<Piece>(); public long Size; internal readonly List<Hive.Twig> Twigs = new List<Hive.Twig>(); /* the part in the registry */ internal bool Stuck; /* there is a part in the registry that is not copied */ public string Sent; /* what the store says of its own cloud */ internal bool Noted; /* that came from a note of Windows, and is not a "cannot tell" */ public bool Any { get { return Files.Count > 0 || Twigs.Count > 0; } } public DateTime Last; public bool List, Known, Registry; public string Cloud; public List<Copy> Kept = new List<Copy>(); public List<string> Places = new List<string>();
        public const string Name = "salvos-lista.yaml", Url = "https://raw.githubusercontent.com/mtkennerly/ludusavi-manifest/refs/heads/data/data/manifest.yaml", Note = "salvos.json"; const int Most = 20000; const long Top = 80L << 20; internal static string Fake; // the folder that stands for the person's in the tests
        /// Nothing that runs goes in or comes out of a copy.
        static readonly Regex Never = new Regex(@"\.(?:exe|dll|sys|com|scr|bat|cmd|ps1|vbs|vbe|js|jse|wsf|hta|msi|lnk|url|pif|cpl|reg)$|/Start Menu/|/\.ssh/", RegexOptions.IgnoreCase);

        // ---- the list
        static string Word(string s) { s = s.Trim(); if (s.StartsWith("\"")) { try { return Ai.Js().Deserialize<string>(s); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } } return s.StartsWith("'") && s.EndsWith("'") && s.Length > 1 ? s.Substring(1, s.Length - 2).Replace("''", "'") : s; }
        static string Key(string line) { line = line.TrimEnd(); if (line.EndsWith("{}")) line = line.Substring(0, line.Length - 2).TrimEnd(); return line.EndsWith(":") ? Word(line.Substring(0, line.Length - 1)) : null; }
        static string Flat(string s) { return string.Join("", Talk.Words(Library.Clean(s ?? "")).ToArray()); }
        /// One game of the list, read line by line because it is big. app: the number of Steam, or null to go by the name.
        internal static Game_ Find(TextReader r, string app, string name)
        {
            string want = Flat(name), line; Game_ by = null, g = null; List<string> ids = new List<string>(); Func<Game_, bool> mine = delegate(Game_ x) { if (x == null) return false; if (app != null && ids.Contains(app)) return true; if (by == null && want != "" && Flat(x.Title) == want) by = x; return false; };
            string part = "", inner = "", os = null, shop = null; Rule rule = null; bool when = false, fits = false, one = false; List<string> tags = new List<string>(), shops = new List<string>(); bool any = false;
            Action clause = delegate { if (!one) return; one = false; if (os == null || os == "windows") { fits = true; if (shop == null) any = true; else shops.Add(shop); } os = shop = null; };
            Action end = delegate { clause(); if (rule != null && g != null && (!when || fits)) { rule.Only = tags.Count > 0 && !tags.Contains("save"); if (!any) rule.Shops.AddRange(shops); (part == "registry" ? g.Keys : g.Rules).Add(rule); } rule = null; when = fits = any = one = false; os = shop = null; tags.Clear(); shops.Clear(); inner = ""; };
            while ((line = r.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#' || line == "---") continue; int deep = 0; while (deep < line.Length && line[deep] == ' ') deep++; string s = line.Substring(deep); if (s.Length == 0) continue;
                if (deep == 0) { end(); if (mine(g)) return g; g = new Game_ { Title = Key(line) }; if (g.Title == null) g = null; ids.Clear(); part = ""; continue; } if (g == null) continue;
                if (deep == 2) { end(); part = Key(s) ?? ""; if (s.StartsWith("alias:")) g.Alias = Word(s.Substring(6)); if (part == "registry") g.Registry = true; continue; }
                if (part == "steam" && s.StartsWith("id:")) { g.App = s.Substring(3).Trim(); ids.Add(g.App); } else if (part == "id") { if (deep == 4) inner = Key(s); else if (inner == "steamExtra" && s.StartsWith("- ")) ids.Add(s.Substring(2).Trim()); } else if (part == "cloud" && s.EndsWith(": true")) g.Clouds.Add(s.Substring(0, s.Length - 6));
                else if (part == "files" || part == "registry") { if (deep == 4) { end(); string p = Key(s); if (p != null) rule = new Rule { Path = p }; } else if (deep == 6) { clause(); inner = s.TrimEnd(':', ' '); if (inner == "when") when = true; } else if (inner == "tags" && s.StartsWith("- ")) tags.Add(s.Substring(2).Trim()); else if (inner == "when") { if (s.StartsWith("- ")) { clause(); one = true; s = s.Substring(2); } if (s.StartsWith("os:")) os = s.Substring(3).Trim(); else if (s.StartsWith("store:")) shop = s.Substring(6).Trim(); } }
            }
            end(); return mine(g) ? g : by;
        }
        static Game_ Look_(string folder, string app, string name)
        {
            string f = folder == null ? null : Path.Combine(folder, Name); if (f == null || !File.Exists(f)) return null; Game_ g; using (StreamReader r = new StreamReader(f, Encoding.UTF8)) g = Find(r, app, name); if (g != null && g.Alias != null && g.Rules.Count == 0) using (StreamReader r = new StreamReader(f, Encoding.UTF8)) g = Find(r, null, g.Alias) ?? g; return g;
        }
        // ---- the list comes by itself: it is only text, always from the same address, and nothing about the person goes with the request
        static readonly object one_ = new object(); static DateTime tried_; internal static string Trouble; internal static Func<string, string> Net = Fetch;
        internal static bool Alone(string folder) { return folder != null && !File.Exists(Path.Combine(folder, "salvos-lista.nao")); }
        internal static void Alone(string folder, bool on) { string f = Path.Combine(folder, "salvos-lista.nao"); try { if (on) File.Delete(f); else File.WriteAllText(f, ""); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// have: when the list on this disk came, MinValue without one. Without one it is asked for again after ten minutes; one of two weeks is changed at most once a day.
        internal static bool Due(DateTime have, DateTime tried, DateTime now) { bool none = have == DateTime.MinValue; return (none || (now - have).TotalDays >= 14) && (tried == DateTime.MinValue || tried > now || (now - tried).TotalMinutes >= (none ? 10 : 1440)); }
        /// Called away from the window, before looking for the places of a game. Without a list it waits for it; an old one is changed meanwhile.
        internal static void Fresh(string folder)
        {
            if (!Alone(folder)) return; bool none; lock (one_) { string f = Path.Combine(folder, Name); none = !File.Exists(f); if (!Due(none ? DateTime.MinValue : File.GetLastWriteTime(f), tried_, DateTime.Now)) return; tried_ = DateTime.Now; if (none) { Trouble = Net(folder); return; } } ThreadPool.QueueUserWorkItem(delegate { lock (one_) Trouble = Net(folder); });
        }
        /// null when it worked; otherwise what went wrong.
        public static string Fetch(string folder)
        {
            string at = Path.Combine(folder, Name), temp = at + ".baixando"; try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(Url); q.UserAgent = "Mozilla/5.0"; q.Timeout = 20000; q.ReadWriteTimeout = 30000; q.AllowAutoRedirect = false; q.AutomaticDecompression = DecompressionMethods.GZip; using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) { if (r.StatusCode != HttpStatusCode.OK) return Lang.T("Não consegui baixar. Veja a internet e tente de novo."); using (Stream s = r.GetResponseStream()) using (FileStream f = File.Create(temp)) { byte[] b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { f.Write(b, 0, n); if (f.Length > Top) return Lang.T("O arquivo do site mudou. Não vou usar um que não conferi."); } } }
                using (StreamReader r = new StreamReader(temp, Encoding.UTF8)) if (!Real_(r)) return Lang.T("O arquivo do site mudou. Não vou usar um que não conferi."); File.Copy(temp, at, true); return null;
            }
            catch (WebException) { return Lang.T("Não consegui baixar. Veja a internet e tente de novo."); } catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar na pasta do Box Box."); } finally { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        /// Many games with places, in the shape that is read here.
        internal static bool Real_(TextReader r) { string line; int n = 0; while ((line = r.ReadLine()) != null) if (line == "  files:" && ++n >= 1000) return true; return false; }

        // ---- the places on this computer
        static string Special(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
        /// The folder of each word of the list. null when it does not exist here.
        static string Root(string word, string game)
        {
            if (word == "base") return string.IsNullOrEmpty(game) ? null : game.TrimEnd('\\'); if (Fake != null) return word == "steam" || Regex.IsMatch(word, "^(?:home|win(?:Documents|AppData|LocalAppData|LocalAppDataLow|Public|ProgramData))$") ? Path.Combine(Fake, word) : null;
            switch (word) { case "home": return Special(Environment.SpecialFolder.UserProfile); case "winDocuments": return Special(Environment.SpecialFolder.MyDocuments); case "winAppData": return Special(Environment.SpecialFolder.ApplicationData); case "winLocalAppData": return Special(Environment.SpecialFolder.LocalApplicationData); case "winLocalAppDataLow": return Path.Combine(Special(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow"); case "winPublic": return Environment.GetEnvironmentVariable("PUBLIC"); case "winProgramData": return Special(Environment.SpecialFolder.CommonApplicationData); case "steam": { string s = Library.SteamFolder(); return s == null ? null : Path.Combine(s, "userdata"); } } return null;
        }
        static bool Wild(string s) { return s.IndexOf('*') >= 0 || s.IndexOf('?') >= 0; }
        static bool Plain(string s) { return s != "" && s.Trim('.', ' ') != "" && s.IndexOfAny(new char[] { ':', '"', '<', '>', '|', '\\', '/' }) < 0; }
        /// Folders that hold much more than one game, which a loose line of the list could point at.
        static bool Wide(string word, string rest) { return word != "base" && Regex.IsMatch(rest, @"^(?:AppData(?:/(?:Local|LocalLow|Roaming)(?:/(?:Packages|Programs|Temp|Microsoft))?)?|(?:My )?Documents(?:/My Games)?|My Games|Saved Games|Desktop|Downloads|Pictures|Videos|Music|OneDrive.*|Microsoft|Packages|Temp|Programs)$", RegexOptions.IgnoreCase); }
        /// The files of one line of the list, with the address of each one.
        internal static void Reach(string path, string game, string app, Action<Piece> put)
        {
            Match m = Regex.Match(path ?? "", @"^<(\w+)>[/\\](.+)$"); if (!m.Success) return; string word = m.Groups[1].Value, root = Root(word, game), rest = m.Groups[2].Value.Replace("<osUserName>", Environment.UserName).Replace("<storeUserId>", "*").Replace("<storeGameId>", app ?? "*").Replace('\\', '/').Trim('/'); if (root == null || rest.IndexOf('<') >= 0 || Wide(word, rest) || !Directory.Exists(root)) return;
            string[] parts = rest.Split('/'); foreach (string p in parts) if (!Wild(p) && !Plain(p)) return; if (Wild(parts[0]) && word != "base" && word != "steam") return; if (word == "base" && parts.Length == 1 && parts[0].Trim('*') == "") return; Go(root, word, parts, 0, put, 0);
        }
        static bool Link(string p) { return (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0; }
        static void Go(string at, string place, string[] parts, int i, Action<Piece> put, int deep)
        {
            if (deep > 40) return; try
            {
                if (i >= parts.Length) { if (File.Exists(at)) { FileInfo f = new FileInfo(at); if ((f.Attributes & FileAttributes.ReparsePoint) == 0 && !Never.IsMatch(place)) put(new Piece { Full = at, Place = place, Size = f.Length, Ticks = f.LastWriteTimeUtc.Ticks }); } else if (Directory.Exists(at) && (deep == 0 || !Link(at))) foreach (string x in Directory.GetFileSystemEntries(at)) Go(x, place + "/" + Path.GetFileName(x), parts, i, put, deep + 1); return; }
                if (!Directory.Exists(at)) return; string p = parts[i]; if (!Wild(p)) { string x = Path.Combine(at, p); if (File.Exists(x) || Directory.Exists(x)) Go(x, place + "/" + p, parts, i + 1, put, deep + 1); return; }
                if (p == "**") { Go(at, place, parts, i + 1, put, deep + 1); foreach (string x in Directory.GetDirectories(at)) if (!Link(x)) Go(x, place + "/" + Path.GetFileName(x), parts, i, put, deep + 1); return; }
                Regex r = new Regex("^" + Regex.Escape(p).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase); foreach (string x in Directory.GetFileSystemEntries(at)) if (r.IsMatch(Path.GetFileName(x))) Go(x, place + "/" + Path.GetFileName(x), parts, i + 1, put, deep + 1);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        static string Shop(string source) { switch (source) { case "Steam": return "steam"; case "Epic": return "epic"; case "GOG": return "gog"; case "Xbox": return "microsoft"; case "EA": return "origin"; case "Ubisoft": return "uplay"; } return null; }
        /// Everything that is known about the progress in one game. folder: the one of this program. game: where the game is, or null.
        public static Saves Look(string folder, string name, string source, string app, string game)
        {
            Saves s = new Saves(); string shop = Shop(source), steam = source == "Steam" && Regex.IsMatch(app ?? "", @"^\d{1,10}$") ? app : null; HashSet<string> had = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Action<Piece> put = delegate(Piece p) { if (s.Files.Count < Most && had.Add(p.Full)) { s.Files.Add(p); s.Size += p.Size; DateTime t = new DateTime(p.Ticks, DateTimeKind.Utc).ToLocalTime(); if (t > s.Last) s.Last = t; } };
            if (steam != null) Reach("<steam>/*/" + steam + "/remote", null, null, put); s.List = folder != null && File.Exists(Path.Combine(folder, Name)); Game_ g = null; try { g = Look_(folder, steam, name); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (g != null) { s.Known = g.Rules.Exists(delegate(Rule r) { return !r.Only; }) || g.Keys.Exists(delegate(Rule r) { return !r.Only; }); s.Registry = g.Registry; if (shop != null && g.Clouds.Contains(shop == "microsoft" ? "xbox" : shop)) s.Cloud = source; foreach (Rule r in g.Rules) if (!r.Only) /* a place written down for another store still belongs to this game when there is something in it */ Reach(r.Path, game, steam, put); foreach (Rule r in g.Keys) if (!r.Only) s.Branch(r.Path); }
            string family = source == "Xbox" ? Midway.Family(game) : null; if (family != null) { int had_ = s.Files.Count; Reach("<winLocalAppData>/Packages/" + family + "_*/SystemAppData/wgs", null, null, put); if (s.Files.Count > had_) s.Known = true; if (Skies(s.Files).Count > 0) s.Cloud = source; } // the place Windows gives to every game of Xbox
            foreach (Piece p in s.Files) { string d = Path.GetDirectoryName(p.Full); if (!s.Places.Exists(delegate(string x) { return string.Equals(x, d, StringComparison.OrdinalIgnoreCase) || d.StartsWith(x + "\\", StringComparison.OrdinalIgnoreCase); })) { s.Places.RemoveAll(delegate(string x) { return x.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase); }); s.Places.Add(d); } } s.Kept = Copies(name); return s;
        }

        void Branch(string path)
        {
            string key = Hive.Safe(path); if (key == null) { Stuck = true; return; } if (Twigs.Exists(delegate(Hive.Twig t) { return string.Equals(t.Path, key, StringComparison.OrdinalIgnoreCase); })) return; try { Hive.Twig t = Hive.Read(key); if (t == null || t.All.Count == 0) return; Twigs.Add(t); Size += t.Size; DateTime w = t.Ticks == 0 ? DateTime.MinValue : new DateTime(t.Ticks, DateTimeKind.Utc).ToLocalTime(); if (w > Last) Last = w; } catch (IOException) { Stuck = true; } catch (UnauthorizedAccessException) { Stuck = true; } catch (InvalidDataException) { Stuck = true; }
        }

        // ---- the cloud of the store
        sealed class Sky { public string Name, Sha, State = "1", Life = "0"; public long Size = -1, Far; }
        static List<string> Skies(List<Piece> l) { List<string> r = new List<string>(); foreach (Piece p in l) if (p.Full.EndsWith(@"\containers.index", StringComparison.OrdinalIgnoreCase) && p.Full.IndexOf(@"\SystemAppData\wgs\", StringComparison.OrdinalIgnoreCase) > 0) r.Add(p.Full); return r; }
        /// What Steam wrote on this disk about its own cloud: only when a file here has the very same content as the one it says it has there, it is said to be there.
        internal void Cloudy(string source, string app)
        {
            Sent = null; if (Files.Count == 0) return; Noted = false; if (source == "Xbox") { Sent = Midway.Told(Skies(Files)); Noted = Sent != null; } if (source != "Steam") { if (Sent == null && Cloud != null) Sent = Lang.T("Daqui não dá para conferir se a nuvem da ") + Cloud + Lang.T(" já tem a última versão."); return; } string root = Root("steam", null); if (root == null || !Regex.IsMatch(app ?? "", @"^\d{1,10}$") || Files.Count > 3000 || Size > 300L << 20) return; List<Sky> all = new List<Sky>(); try
            {
                if (!Directory.Exists(root)) return; foreach (string u in Directory.GetDirectories(root)) { string f = Path.Combine(u, app + @"\remotecache.vdf"); if (!File.Exists(f) || new FileInfo(f).Length > 8 << 20) continue; Sky now = null; string at = null; Owned.Walk(File.ReadAllText(f), delegate(List<string> open, string k, string v) { if (open.Count != 2) return; if (now == null || at != open[1]) { at = open[1]; now = new Sky { Name = Regex.Unescape(at) }; all.Add(now); } if (k == "size") long.TryParse(v, out now.Size); else if (k == "remotetime") long.TryParse(v, out now.Far); else if (k == "sha") now.Sha = v; else if (k == "syncstate") now.State = v; else if (k == "persiststate") now.Life = v; }); }
                all.RemoveAll(delegate(Sky x) { return x.Far <= 0 || x.State != "1" || x.Life != "0" || !Regex.IsMatch(x.Sha ?? "", "^[0-9a-fA-F]{40}$") || x.Sha.Trim('0') == ""; }); if (all.Count == 0) return; int there = 0, late = 0; long when = 0; foreach (Piece p in Files) { string n = Path.GetFileName(p.Full); List<Sky> same = all.FindAll(delegate(Sky x) { return x.Name.Replace('\\', '/').EndsWith("/" + n, StringComparison.OrdinalIgnoreCase) || x.Name.Equals(n, StringComparison.OrdinalIgnoreCase); }); if (same.Count == 0) continue; string sha = null; if (same.Exists(delegate(Sky x) { return x.Size == p.Size; })) using (FileStream f = new FileStream(p.Full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (SHA1 h = new SHA1CryptoServiceProvider()) sha = Hex(h.ComputeHash(f)); Sky hit = sha == null ? null : same.Find(delegate(Sky x) { return x.Size == p.Size && x.Sha.Equals(sha, StringComparison.OrdinalIgnoreCase); }); if (hit == null) late++; else { there++; when = Math.Max(when, hit.Far); } }
                if (late > 0) Sent = Lang.T("A nuvem da Steam ainda não tem a última versão: ") + Count_(late, Lang.T("arquivo mudou"), Lang.T("arquivos mudaram")) + Lang.T(" depois do último envio. Deixe a Steam aberta até ela terminar."); else if (there == Files.Count) Sent = Lang.T("A nuvem da Steam já tem estes salvos, iguais aos daqui, pelo que ela anotou neste computador."); else if (there > 0) Sent = Lang.T("A nuvem da Steam já tem ") + there + Lang.T(" de ") + Count_(Files.Count, Lang.T("arquivo"), Lang.T("arquivos")) + Lang.T(". Dos outros ela não anotou nada aqui.");
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
        }

        // ---- the copies
        /// In the person's documents, so that they stay when this program or the game leaves.
        internal static string Shelf(string name) { return Path.Combine(Fake != null ? Path.Combine(Fake, "copias") : Path.Combine(Special(Environment.SpecialFolder.MyDocuments), @"Box Box\Salvos"), Tag(name)); }
        static string Tag(string name) { string s = Library.Slug(name ?? ""); if (!string.IsNullOrEmpty(s)) return s; using (HashAlgorithm h = new SHA256CryptoServiceProvider()) return "jogo-" + Hex(h.ComputeHash(Encoding.UTF8.GetBytes(name ?? ""))).Substring(0, 10); } // a name with no letter of ours
        internal static List<Copy> Copies(string name)
        {
            List<Copy> l = new List<Copy>(); try { string d = Shelf(name); if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.zip")) { DateTime t; if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f), "yyyy-MM-dd HH-mm-ss", null, System.Globalization.DateTimeStyles.None, out t)) l.Add(new Copy { File = f, When = t, Size = new FileInfo(f).Length }); } } catch (IOException) { } catch (UnauthorizedAccessException) { } l.Sort(delegate(Copy a, Copy b) { return b.When.CompareTo(a.When); }); return l;
        }
        static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", ""); }
        static string Pour(Stream from, Stream to) { byte[] b = new byte[81920]; int n; using (HashAlgorithm h = new SHA256CryptoServiceProvider()) { while ((n = from.Read(b, 0, b.Length)) > 0) { if (to != null) to.Write(b, 0, n); h.TransformBlock(b, 0, n, null, 0); } h.TransformFinalBlock(b, 0, 0); return Hex(h.Hash); } }
        static List<Line_> Inside(ZipArchive z) { ZipArchiveEntry e = z.GetEntry(Note); if (e == null || e.Length > 32 << 20) throw new InvalidDataException(); using (StreamReader r = new StreamReader(e.Open(), Encoding.UTF8)) { System.Web.Script.Serialization.JavaScriptSerializer j = Ai.Js(); j.MaxJsonLength = 64 << 20; try { List<Line_> l = j.Deserialize<List<Line_>>(r.ReadToEnd()); if (l == null) throw new InvalidDataException(); return l; } catch (ArgumentException) { throw new InvalidDataException(); } catch (InvalidOperationException) { throw new InvalidDataException(); } } }
        static string Print(byte[] b) { using (MemoryStream m = new MemoryStream(b)) return Pour(m, null); }
        /// The newest copy already has everything as it is now.
        internal bool Same()
        {
            if (Kept.Count == 0) return false; try { using (ZipArchive z = ZipFile.OpenRead(Kept[0].File)) { List<Line_> l = Inside(z); if (l.Count != Files.Count + (Twigs.Count > 0 ? 1 : 0)) return false; Dictionary<string, Line_> d = new Dictionary<string, Line_>(StringComparer.OrdinalIgnoreCase); foreach (Line_ x in l) d[x.N ?? ""] = x; foreach (Piece p in Files) { Line_ x; if (!d.TryGetValue(p.Place, out x) || x.L != p.Size || x.T != p.Ticks) return false; } if (Twigs.Count > 0) { Line_ x; byte[] b = Hive.Pack(Twigs); if (!d.TryGetValue(Hive.File_, out x) || x.L != b.Length || x.H != Print(b)) return false; } return true; } } catch (IOException) { } catch (InvalidDataException) { } catch (UnauthorizedAccessException) { } return false;
        }
        /// Makes a copy and reads it back. null when it is whole; otherwise what went wrong, and nothing is left behind.
        public string Keep(string name, DateTime now)
        {
            if (!Any) return Lang.T("Não achei os salvos deste jogo."); if (Files.Count >= Most) return Lang.T("São arquivos demais para serem só os salvos. Não copiei."); string at = Path.Combine(Shelf(name), now.ToString("yyyy-MM-dd HH-mm-ss") + ".zip"), temp = at + ".guardando"; try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(at)); List<Line_> l = new List<Line_>(); using (FileStream o = new FileStream(temp, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) using (ZipArchive z = new ZipArchive(o, ZipArchiveMode.Create)) { foreach (Piece p in Files) { using (FileStream i = new FileStream(p.Full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (Stream w = z.CreateEntry(p.Place).Open()) l.Add(new Line_ { N = p.Place, L = p.Size, T = p.Ticks, H = Pour(i, w) }); FileInfo f = new FileInfo(p.Full); if (f.Length != p.Size || f.LastWriteTimeUtc.Ticks != p.Ticks) return Lang.T("O jogo está gravando agora. Feche e tente de novo."); } if (Twigs.Count > 0) { byte[] b = Hive.Pack(Twigs); List<Hive.Twig> again = new List<Hive.Twig>(); foreach (Hive.Twig t in Twigs) { Hive.Twig n = Hive.Read(t.Path); if (n != null) again.Add(n); } if (Print(Hive.Pack(again)) != Print(b)) return Lang.T("O jogo está gravando agora. Feche e tente de novo."); long when = 0; foreach (Hive.Twig t in Twigs) when = Math.Max(when, t.Ticks); using (Stream w = z.CreateEntry(Hive.File_).Open()) w.Write(b, 0, b.Length); l.Add(new Line_ { N = Hive.File_, L = b.Length, T = when, H = Print(b) }); } System.Web.Script.Serialization.JavaScriptSerializer j = Ai.Js(); j.MaxJsonLength = 64 << 20; using (StreamWriter w = new StreamWriter(z.CreateEntry(Note).Open(), new UTF8Encoding(false))) w.Write(j.Serialize(l)); }
                using (ZipArchive z = ZipFile.OpenRead(temp)) foreach (Line_ x in l) { ZipArchiveEntry e = z.GetEntry(x.N); if (e == null || e.Length != x.L) return Lang.T("A cópia não ficou igual. Tente de novo."); using (Stream s = e.Open()) if (Pour(s, null) != x.H) return Lang.T("A cópia não ficou igual. Tente de novo."); }
                using (FileStream o = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) o.Flush(true); File.Move(temp, at); Kept = Copies(name); return null;
            }
            catch (IOException e) { return Lang.T("Não consegui guardar os salvos: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou guardar os salvos."); } catch (InvalidDataException) { return Lang.T("A cópia não ficou igual. Tente de novo."); } finally { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        /// Before a game changes disk or leaves. null: there is a copy as new as the game, or nothing was found to copy.
        public static string Guard(string folder, Loads.Load x, DateTime now) { Saves s = Look(folder, x.Name, x.Source, x.App, x.Folder); return !s.Any || s.Same() ? null : s.Keep(x.Name, now); }
        static string skipped;
        /// The same, for a person who may choose to go on without the copy: the second time the answer is theirs.
        public static string Ask(string folder, Loads.Load x, DateTime now) { string bad; try { bad = Guard(folder, x, now); } catch (Exception e) { bad = e.Message; } if (bad == null || skipped == x.Name) { skipped = null; return null; } skipped = x.Name; return bad.TrimEnd('.') + Lang.T(". Parei por aqui. Para seguir sem a cópia dos salvos, peça de novo."); }
        /// The address of a line of the copy on this computer. null when it would leave the folder it belongs to.
        internal static string Address(string place, string game)
        {
            string[] p = (place ?? "").Split('/'); if (p.Length < 2 || Never.IsMatch(place) || Wide(p[0], place.Substring(p[0].Length + 1))) return null; for (int i = 1; i < p.Length; i++) if (!Plain(p[i]) || p[i].EndsWith(".") || p[i].EndsWith(" ")) return null; string root = Root(p[0], game); if (root == null || !Directory.Exists(root)) return null; string at = root; for (int i = 1; i < p.Length; i++) { at = Path.Combine(at, p[i]); if (i < p.Length - 1 && Directory.Exists(at) && Link(at)) return null; } return at;
        }
        /// Puts a copy back. What is there now is copied first, and either every file changes or none does.
        public static string Bring(string folder, Loads.Load x, string zip, DateTime now)
        {
            const string New = ".boxbox-novo", Old = ".boxbox-antes"; List<string> made = new List<string>(); List<string[]> done = new List<string[]>(); bool whole = false; string bad = null; List<Hive.Twig> twigs = null; try
            {
                string exe = x.Folder == null ? null : Installed.Biggest(x.Folder); if (exe != null && Haul.Used(exe)) return bad = Lang.T("O jogo está aberto. Feche e tente de novo."); bad = Guard(folder, x, now); if (bad != null) return bad; using (ZipArchive z = ZipFile.OpenRead(zip))
                {
                    List<Line_> l = Inside(z); if (l.Count == 0 || l.Count > Most) throw new InvalidDataException(); foreach (Line_ e in l)
                    {
                        if (e.N == Hive.File_) { Game_ g = Look_(folder, x.Source == "Steam" ? x.App : null, x.Name); if (g == null) return Lang.T("Uma parte desta cópia é do Registro do Windows, e sem a lista de lugares não sei conferir se é deste jogo. Com internet ela vem sozinha; tente de novo."); List<string> may = new List<string>(); foreach (Rule r in g.Keys) { string k = Hive.Safe(r.Path); if (k != null) may.Add(k); } ZipArchiveEntry q = z.GetEntry(e.N); if (q == null || q.Length != e.L || q.Length > 16 << 20) throw new InvalidDataException(); using (Stream s = q.Open()) using (MemoryStream m = new MemoryStream()) { if (Pour(s, m) != e.H) throw new InvalidDataException(); twigs = Hive.Open(m.ToArray(), may); } continue; }
                        string at = Address(e.N, x.Folder); if (at == null) return e.N != null && e.N.StartsWith("base/") && x.Folder == null ? Lang.T("Estes salvos ficam na pasta do jogo. Instale o jogo e tente de novo.") : Lang.T("A cópia aponta para um lugar que não existe aqui. Não mexi em nada."); ZipArchiveEntry f = z.GetEntry(e.N); if (f == null || f.Length != e.L) throw new InvalidDataException();
                        Directory.CreateDirectory(Path.GetDirectoryName(at)); made.Add(at + New); using (Stream s = f.Open()) using (FileStream o = new FileStream(at + New, FileMode.Create, FileAccess.Write, FileShare.None)) { if (Pour(s, o) != e.H) throw new InvalidDataException(); o.Flush(true); } /* the save of now only leaves its place after this one is on the disk */ File.SetLastWriteTimeUtc(at + New, new DateTime(e.T, DateTimeKind.Utc));
                    }
                }
                foreach (string t in made) { string at = t.Substring(0, t.Length - New.Length); bool was = File.Exists(at); if (was) { if (File.Exists(at + Old)) File.Delete(at + Old); File.Move(at, at + Old); } done.Add(new string[] { at, was ? at + Old : null }); File.Move(t, at); } if (twigs != null) Hive.Write(twigs); whole = true; return null;
            }
            catch (IOException e) { bad = Lang.T("Não voltei os salvos, e os de agora continuam: ") + e.Message; } catch (UnauthorizedAccessException) { bad = Lang.T("O Windows não deixou. Os salvos de agora continuam."); } catch (InvalidDataException) { bad = Lang.T("Esta cópia está com defeito. Os salvos de agora continuam."); } catch (ArgumentException) { bad = Lang.T("Esta cópia está com defeito. Os salvos de agora continuam."); }
            finally { for (int i = done.Count - 1; i >= 0; i--) try { if (!whole) { File.Delete(done[i][0]); if (done[i][1] != null) File.Move(done[i][1], done[i][0]); } else if (done[i][1] != null) File.Delete(done[i][1]); } catch (IOException) { } catch (UnauthorizedAccessException) { } foreach (string t in made) try { File.Delete(t); } catch (IOException) { } catch (UnauthorizedAccessException) { } } return bad;
        }
        /// "último ontem, 21:40; 3 cópias".
        internal string Say(string name, DateTime now)
        {
            if (!Any) return Lang.T("Não achei os salvos de ") + name + "." + (List ? Known ? Lang.T(" A lista diz onde ficariam, mas não há nada lá.") : Lang.T(" Este jogo não está na lista de lugares.") : Lang.T(" A lista de lugares ainda não veio: com internet, ela baixa sozinha.")); return Lang.T("O último salvo de ") + name + Lang.T(" é de ") + Clock.When(Last, now) + Lang.T(", em ") + (Places.Count == 0 ? Lang.T("uma parte do Registro do Windows") : Places[0]) + (Places.Count > 1 ? Lang.T(" e em mais ") + Count_(Places.Count - 1, Lang.T("lugar"), Lang.T("lugares")) : "") + ". " + (Kept.Count == 0 ? Lang.T("Não há cópia guardada.") : Count_(Kept.Count, Lang.T("cópia guardada"), Lang.T("cópias guardadas")) + Lang.T(", a última de ") + Clock.When(Kept[0].When, now) + ".") + (Sent == null ? "" : " " + Sent);
        }
        static string Count_(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
    }

    public static partial class Brain
    {
        /// "quando foi meu último save do Lua Torta?", "faz uma cópia dos salvos do Lua Torta". null when it is not about that.
        internal static Reply Saved(string text, string all, Around a)
        {
            if (!Regex.IsMatch(all, " (?:saves?|salvos?|progresso) ")) return null; string of = "(?:meus? |o |os |do |dos |de )*(?:ultimo )?(?:saves?|jogos? salvos?|salvos?|progresso) (?:do jogo|do|da|de|no|na|em)", s = After(text, Please + "(?:faz|faca|fazer|cria|guarda|guarde|salva|copia) (?:(?:um |uma )?(?:backup|copia(?: de seguranca)?) )?" + of); bool keep = !string.IsNullOrEmpty(s); if (!keep) s = After(text, "(?:quando (?:foi|e) |qual (?:e |foi )?|onde (?:fica|ficam|esta|estao) |cade )" + of); if (string.IsNullOrEmpty(s)) return null;
            List<Loads.Load> l = Which_(s.Trim('?', '.', ' '), Shelf_.Games(false)); if (l.Count == 0) return null; if (l.Count > 1) return new Reply(Lang.T("Qual deles? ") + Many_(l, 5) + "."); Loads.Load x = l[0]; DateTime now = a.Now; string folder = Drawer.Folder; return Slow(Lang.T("Procurando os salvos…"), delegate { Saves.Fresh(folder); Saves v = Saves.Look(folder, x.Name, x.Source, x.App, x.Folder); if (!keep || !v.Any) { v.Cloudy(x.Source, x.App); return v.Say(x.Name, now); } return v.Same() ? Lang.T("A última cópia já está igual ao jogo: ") + Clock.When(v.Kept[0].When, now) + "." : v.Keep(x.Name, now) ?? Lang.T("Guardei os salvos de ") + x.Name + ", " + Drawer.Size(v.Size) + "."; });
        }
    }

    /// The part of the page of a game about its progress.
    sealed partial class Ui
    {
        string savesOf, savesNote; Saves saves; Loads.Load savesLoad; bool savesBusy, savesLost; Saves.Copy savesAsk;
        void SavesRead(string at, GameInfo g)
        {
            string folder = Folder, name = g.Name, app = g.App, path = Haul.Home(g.Path), source = g.Source; savesBusy = true; ThreadPool.QueueUserWorkItem(delegate { Saves s = null; Loads.Load x = null; try { double r; x = Loads.All(out r, false).Find(delegate(Loads.Load l) { return l.Folder != null && path != null && path.StartsWith(l.Folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || l.Source == "Steam" && app != null && l.App == app; }) ?? new Loads.Load { Name = name, Source = source, App = app }; Saves.Fresh(folder); s = Saves.Look(folder, x.Name, x.Source, x.App, x.Folder); s.Cloudy(x.Source, x.App); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { savesBusy = false; if (savesOf != at) { if (game != null && page == "games" && Get<StackPanel>("GameAbout").Visibility == Visibility.Visible) About_(); return; } savesLost = s == null; saves = s ?? new Saves(); savesLoad = x; if (page == "games" && game == at) Known_(); if (page == "games" && game == at && Get<StackPanel>("GameAbout").Visibility == Visibility.Visible) About_(); })); });
        }
        /// Does the work away from the window and reads everything again.
        void SavesDo(Func<string> work, string good) { if (example || savesBusy) return; string at = game; GameInfo g = Of(game); savesAsk = null; savesBusy = true; savesNote = null; About_(); ThreadPool.QueueUserWorkItem(delegate { string say; try { say = work(); } catch (Exception e) { say = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { savesBusy = false; if (savesOf == at) savesNote = say ?? good; SavesRead(at, g); })); }); }
        /// Reads them once for the open game.
        void SavesFor_(GameInfo g)
        {
            if (savesOf != game) { savesOf = game; saves = null; savesLost = false; savesLoad = null; savesNote = null; savesAsk = null; if (example) { Only(); saves = new Saves { List = true, Known = true, Cloud = "Steam", Size = 3L << 20, Last = Moment_.AddHours(-20) }; saves.Files.Add(new Saves.Piece { Full = @"C:\Lua\1.sav" }); saves.Places.Add(@"C:\Users\Ana\Documents\" + g.Name); saves.Kept.Add(new Saves.Copy { When = Moment_.AddDays(-2), Size = 1L << 20, File = "x" }); saves.Kept.Add(new Saves.Copy { When = Moment_.AddDays(-9), Size = 1L << 20, File = "y" }); savesLoad = new Loads.Load { Name = g.Name }; } } if (saves == null && !savesBusy) SavesRead(game, g);
        }
        void Saves_(StackPanel to, GameInfo g)
        {
            SavesFor_(g); if (Fails_) savesLost = true; Saves v = saves; Loads.Load x = savesLoad;
            Part_(to, Lang.T("Salvos"), savesBusy ? Lang.T("Procurando") : v != null && v.Any ? Lang.T("Último ") + Clock.When(v.Last, Moment_) : null, delegate(StackPanel s)
            {
                if (savesLost && !savesBusy) { s.Children.Add(Failed_(Lang.T("Não consegui procurar os salvos"), Lang.T("A leitura das pastas parou no meio. Nenhum arquivo foi mexido."), Retry_(delegate { savesLost = false; saves = null; About_(); }))); return; } if (v == null || x == null) { s.Children.Add(Small(Lang.T("Procurando onde este jogo guarda o progresso."))); return; } if (savesNote != null) { TextBlock n = Small(savesNote); n.Margin = new Thickness(0, 4, 0, 8); AutomationProperties.SetLiveSetting(n, AutomationLiveSetting.Polite); s.Children.Add(n); }
                if (savesAsk != null) { Saves.Copy c = savesAsk; TextBlock t = Small(Lang.T("Voltar para os salvos de ") + Clock.When(c.When, Moment_) + Lang.T("? Feche o jogo antes. Guardo uma cópia dos de agora. Se a loja perguntar qual versão usar, escolha a deste computador.")); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); WrapPanel ask = new WrapPanel(); ask.Children.Add(Chip(Lang.T("Restaurar"), delegate { string folder = Folder; SavesDo(delegate { return Saves.Bring(folder, x, c.File, DateTime.Now); }, Lang.T("Os salvos voltaram.")); })); ask.Children.Add(Chip(Lang.T("Deixar como está"), delegate { savesAsk = null; About_(); })); s.Children.Add(ask); return; }
                WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, 10, 0, 0); if (v.Any)
                {
                    foreach (string p in v.Places.GetRange(0, Math.Min(3, v.Places.Count))) { string dir = p; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 6, 0, 6); Button o = Act(Lang.T("Abrir a pasta"), delegate { Open(dir); }); o.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(o, Dock.Right); d.Children.Add(o); TextBlock t = Small(dir); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = dir; t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); s.Children.Add(d); }
                    s.Children.Add(Small((v.Files.Count == 0 ? Lang.T("No Registro do Windows") : Count(v.Files.Count, Lang.T("arquivo"), Lang.T("arquivos")) + (v.Twigs.Count > 0 ? Lang.T(" e uma parte do Registro do Windows") : "")) + ", " + Drawer.Size(v.Size) + "." + (v.Places.Count > 3 ? Lang.T(" Há mais ") + Count(v.Places.Count - 3, Lang.T("lugar"), Lang.T("lugares")) + "." : "") + (v.Sent != null && (savesLoad.Source == "Steam" || savesLoad.Source == "Xbox" && v.Noted) ? " " + v.Sent : v.Cloud != null ? Lang.T(" Este jogo também usa a nuvem da ") + v.Cloud + "." + (v.Sent == null ? "" : " " + v.Sent) : "") + (v.Stuck ? Lang.T(" Uma parte fica em um lugar do Registro do Windows que não é só deste jogo, e não entra na cópia.") : ""))); row.Children.Add(Told_(Chip(Lang.T("Guardar agora"), delegate { string who = x.Name; SavesDo(delegate { return v.Same() ? Lang.T("A última cópia já está igual ao jogo.") : v.Keep(who, DateTime.Now); }, Lang.T("Cópia guardada e conferida.")); }), Lang.T("Copia o progresso como está neste momento")));
                }
                else { TextBlock t = Small(v.List ? v.Known && !v.Stuck ? Lang.T("Sei onde este jogo guarda o progresso, e não há nada lá ainda.") : v.Stuck ? Lang.T("Este jogo guarda o progresso em um lugar do Registro do Windows que não é só dele. Não copio.") : Lang.T("Este jogo não está na lista de lugares, então não sei onde ele guarda o progresso.") : (Saves.Alone(Folder) ? Saves.Trouble == null ? "" : Saves.Trouble + " " : Lang.T("Baixar sozinho está desligado nos Ajustes. ")) + Lang.T("Para saber onde cada jogo guarda o progresso, uso uma lista pública do projeto Ludusavi, com cerca de 3 MB. Nada sobre os seus jogos é enviado.")); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(t); }
                if (savesBusy) foreach (UIElement e in row.Children) e.IsEnabled = false; string own = Folder; Button get = Chip(v.List ? Lang.T("Atualizar a lista de lugares") : Lang.T("Baixar a lista de lugares"), delegate { SavesDo(delegate { return Saves.Fetch(own); }, Lang.T("Lista de lugares em dia.")); }); get = Told_(get, v.List ? Lang.T("Para achar onde mais jogos guardam o progresso") : Lang.T("Cerca de 3 MB, uma vez")); get.IsEnabled = !savesBusy; if (!v.List || !example && !Saves.Alone(own)) row.Children.Add(get); /* it comes and is renewed by itself: the button is for when that is off, or failed */ if (row.Children.Count > 0) s.Children.Add(row);
                if (v.Kept.Count > 0) { s.Children.Add(Rule()); foreach (Saves.Copy k in v.Kept.GetRange(0, Math.Min(5, v.Kept.Count))) { Saves.Copy c = k; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 7, 0, 7); Button b = Act(Lang.T("Restaurar"), delegate { if (example || savesBusy) return; savesAsk = c; savesNote = null; About_(); }); b.Margin = new Thickness(12, 0, 0, 0); AutomationProperties.SetName(b, Lang.T("Voltar para os salvos de ") + Clock.When(c.When, Moment_)); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); TextBlock z = Small(Drawer.Size(c.Size)); z.Margin = new Thickness(12, 0, 0, 0); z.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(z, Dock.Right); d.Children.Add(z); TextBlock t = new TextBlock(); t.Text = Lang.T("Cópia de ") + Clock.When(c.When, Moment_); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); s.Children.Add(d); } s.Children.Add(Small(Lang.T("As cópias ficam em Documentos, Box Box, Salvos, e nunca são apagadas por mim."))); }
            });
        }
    }
}
