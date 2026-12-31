using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// One achievement of one account, from what Steam left on this disk.
    public sealed class Medal { public string Id, Name, Text; public bool Got, Shut; /* Shut: only the server of the game can give it */ public DateTime When; }

    /// One badge of the account: how many cards can still drop, and how much of the set is here.
    public sealed class Crest { public string App { get; set; } public string Name { get; set; } public int Left { get; set; } /* -1: the page does not say */ public int Have { get; set; } public int Of { get; set; } public bool Ready { get; set; } public bool Foil { get; set; } public double Hours { get; set; } }

    /// One thing of the inventory. Kind: "card", "foil", "back", "emote", "pack", "gem", "other" for what belongs to Steam, "game" for an item of a game.
    public sealed class Loot { public string App, Context, Asset, Class, Hash, Name, Game, Maker, Kind; public int Many = 1; public bool Sells, Rare; /* the day it can be sold again, when Steam says */ public string Later; public string Key { get { return App + "|" + Hash; } } }

    /// What an account of Steam has besides games: achievements, cards, and what changed in them from one month to the other. It only reads.
    public static class Stash
    {
        public const string Seen = "steam-visto.json"; const ulong First = 76561197960265728UL; internal static string Short(string seat) { ulong n; return ulong.TryParse(seat, out n) && n > First ? (n - First).ToString() : null; }
        static void Try(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { } catch (OverflowException) { } }
        /// The binary notes of Steam, as a tree. null when it is not one.
        internal static Dictionary<string, object> Tree(byte[] b)
        {
            Dictionary<string, object> root = new Dictionary<string, object>(); Stack<Dictionary<string, object>> open = new Stack<Dictionary<string, object>>(); open.Push(root); int at = 0; Func<string> word = delegate { int from = at; while (at < b.Length && b[at] != 0) at++; string s = Encoding.UTF8.GetString(b, from, at - from); at++; return s; };
            while (at < b.Length) { byte t = b[at++]; if (t == 8 || t == 11) { open.Pop(); if (open.Count == 0) return root; continue; } string k = word(); if (t == 0) { Dictionary<string, object> d = new Dictionary<string, object>(); open.Peek()[k] = d; open.Push(d); if (open.Count > 40) return null; } else if (t == 1) open.Peek()[k] = word(); else if (t == 7 || t == 10) { if (at + 8 > b.Length) return null; open.Peek()[k] = BitConverter.ToInt64(b, at); at += 8; } else if (t == 2 || t == 3 || t == 4 || t == 6) { if (at + 4 > b.Length) return null; open.Peek()[k] = BitConverter.ToInt32(b, at); at += 4; } else return null; } return root.Count == 0 ? null : root;
        }
        static object Only(Dictionary<string, object> d) { if (d != null) foreach (object o in d.Values) return o; return null; } static string Word(object o, string k) { return Convert.ToString(Ai.Get(o, k), CultureInfo.InvariantCulture); }
        static string Spoken(object o, string k) { object v = Ai.Get(o, k); if (v is string) return (string)v; string s = Word(v, Folio.Speech); return s != "" ? s : Word(v, "english"); }
        /// Every achievement of a game with what the account already has. null when Steam did not leave the list here.
        internal static List<Medal> Medals(byte[] sheet, byte[] own)
        {
            object all = Ai.Get(Only(Tree(sheet)), "stats"), mine = own == null ? null : Only(Tree(own)); Dictionary<string, object> blocks = all as Dictionary<string, object>; if (blocks == null) return null; List<Medal> l = new List<Medal>(); foreach (KeyValuePair<string, object> b in blocks)
            {
                Dictionary<string, object> bits = Ai.Get(b.Value, "bits") as Dictionary<string, object>; if (bits == null) continue; object have = Ai.Get(mine, b.Key), data = Ai.Get(have, "data"), times = Ai.Get(have, "AchievementTimes"); uint set = data is int ? unchecked((uint)(int)data) : 0; foreach (KeyValuePair<string, object> x in bits)
                {
                    int bit; string id = Word(x.Value, "name"); if (id == "" || !int.TryParse(x.Key, out bit) || bit < 0 || bit > 31) continue; object face = Ai.Get(x.Value, "display"), when = Ai.Get(times, x.Key), permit = Ai.Get(x.Value, "permission"); Medal m = new Medal { Id = id, Name = Spoken(face, "name"), Text = Spoken(face, "desc"), Got = (set >> bit & 1) == 1 }; int p; m.Shut = int.TryParse(Convert.ToString(permit, CultureInfo.InvariantCulture), out p) && (p & 3) != 0; if (m.Name == "") m.Name = id; if (m.Got && when is int && (int)when > 0) m.When = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds((int)when).ToLocalTime(); l.Add(m);
                }
            } return l;
        }
        static byte[] Bytes(string f) { using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { if (s.Length > 32 << 20) return null; byte[] b = new byte[s.Length]; int at = 0, n; while (at < b.Length && (n = s.Read(b, at, b.Length - at)) > 0) at += n; return b; } }
        public static List<Medal> Medals(string steam, string seat, string app) { List<Medal> l = null; if (steam != null && Regex.IsMatch(app ?? "", @"^\d{1,10}$")) Try(delegate { string d = Path.Combine(steam, @"appcache\stats"), sheet = Path.Combine(d, "UserGameStatsSchema_" + app + ".bin"), own = Path.Combine(d, "UserGameStats_" + Short(seat) + "_" + app + ".bin"); if (File.Exists(sheet)) l = Medals(Bytes(sheet), File.Exists(own) ? Bytes(own) : null); }); return l; }
        /// The games of an account that have achievements here.
        internal static List<string> Won(string steam, string seat) { List<string> l = new List<string>(); string s = Short(seat); if (steam != null && s != null) Try(delegate { string d = Path.Combine(steam, @"appcache\stats"); if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "UserGameStats_" + s + "_*.bin")) { Match m = Regex.Match(Path.GetFileName(f), @"^UserGameStats_\d+_(\d{1,10})\.bin$"); if (m.Success) l.Add(m.Groups[1].Value); } }); return l; }

        /// What was seen before: how many achievements a game had when it was complete, and how many minutes each game had, to know what each month brought.
        public sealed class Log { public Dictionary<string, int> Full { get; set; } public Dictionary<string, Dictionary<string, int>> Minutes { get; set; } public Dictionary<string, Dictionary<string, int>> Months { get; set; } public Dictionary<string, string> Since { get; set; } public Log() { Full = new Dictionary<string, int>(); Minutes = new Dictionary<string, Dictionary<string, int>>(); Months = new Dictionary<string, Dictionary<string, int>>(); Since = new Dictionary<string, string>(); } }
        internal static Log Read(string folder) { try { string f = folder == null ? null : Path.Combine(folder, Seen); if (f != null && File.Exists(f)) { Log l = Ai.Js().Deserialize<Log>(Store.Text(f)); if (l != null) { l.Full = l.Full ?? new Dictionary<string, int>(); l.Minutes = l.Minutes ?? new Dictionary<string, Dictionary<string, int>>(); l.Months = l.Months ?? new Dictionary<string, Dictionary<string, int>>(); l.Since = l.Since ?? new Dictionary<string, string>(); return l; } } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { } catch (InvalidOperationException) { } return new Log(); }
        /// Notes the minutes of an account. What came since the last look goes to the month in which the game was last played.
        internal static void Count(Log l, string seat, Dictionary<string, Owned.Share> now, DateTime at)
        {
            Dictionary<string, int> had; if (!l.Minutes.TryGetValue(seat, out had)) { had = null; l.Since[seat] = Store.Stamp(at); } Dictionary<string, int> next = new Dictionary<string, int>(), months; if (!l.Months.TryGetValue(seat, out months)) l.Months[seat] = months = new Dictionary<string, int>(); foreach (KeyValuePair<string, Owned.Share> x in now)
            {
                next[x.Key] = x.Value.Minutes; int was = 0; if (had == null || had.TryGetValue(x.Key, out was) && x.Value.Minutes <= was) continue; string m = (x.Value.Last > DateTime.MinValue && x.Value.Last <= at ? x.Value.Last : at).ToString("yyyy-MM", CultureInfo.InvariantCulture); int sum; months.TryGetValue(m, out sum); months[m] = sum + x.Value.Minutes - was;
            } if (had != null) foreach (KeyValuePair<string, int> x in had) if (!next.ContainsKey(x.Key)) next[x.Key] = x.Value; l.Minutes[seat] = next;
        }
        /// True when a game that was complete has more to win than on the day it was seen complete.
        internal static bool Grew(Log l, string seat, string app, List<Medal> all) { int got = all.FindAll(delegate(Medal m) { return m.Got; }).Count, was; string k = seat + "|" + app; if (got == all.Count && got > 0) { l.Full[k] = got; return false; } return l.Full.TryGetValue(k, out was) && all.Count > was && got >= was; }

        // ---- one screen with every account
        public sealed class Month { public string Name; public int Minutes = -1, Won; } public sealed class News { public string App, Name; public int Got, All; }
        public sealed class Seat { public string Id, Name; public int Games, Minutes, Won, Done; public List<Month> Months = new List<Month>(); public List<News> Fresh = new List<News>(), Marks = new List<News>(); /* how far each game went */ public bool Shut; /* it did not open now */ public string Since, Bare; /* why there is only the name and the picture */ }
        /// null when what is on the disk could not be read.
        public static List<Seat> All(string folder, string steam, List<string[]> who, Dictionary<string, string> names, DateTime now)
        {
            Log log = Read(folder); if (log == null || steam == null) return null; List<Seat> l = new List<Seat>(); bool some = false; foreach (string[] w in who)
            {
                Seat s = new Seat { Id = w[2], Name = w[0] }; string f = Path.Combine(steam, @"userdata\" + Short(w[2]) + @"\config\localconfig.vdf"); if (Short(w[2]) == null) continue; if (!File.Exists(f)) { s.Bare = Lang.T("A Steam ainda não guardou jogos desta conta neste computador."); l.Add(s); continue; } Dictionary<string, Owned.Share> h = null; Try(delegate { h = Owned.Hours(Encoding.UTF8.GetString(Bytes(f)), w[0]); }); if (h == null) { s.Bare = Lang.T("Os jogos desta conta não abriram agora. Feche e abra esta página para tentar de novo."); s.Shut = true; l.Add(s); continue; } /* one account that does not open does not hide the others */ foreach (Owned.Share x in h.Values) { s.Games++; s.Minutes += x.Minutes; } Count(log, s.Id, h, now); some = true;
                Dictionary<string, int> won = new Dictionary<string, int>(); foreach (string app in Won(steam, s.Id)) { List<Medal> m = Medals(steam, s.Id, app); if (m == null || m.Count == 0) continue; int got = 0; foreach (Medal x in m) if (x.Got) { got++; if (x.When > DateTime.MinValue) { string k = x.When.ToString("yyyy-MM", CultureInfo.InvariantCulture); int n; won.TryGetValue(k, out n); won[k] = n + 1; } } s.Won += got; { string n; s.Marks.Add(new News { App = app, Name = names != null && names.TryGetValue(app, out n) ? n : null, Got = got, All = m.Count }); } if (got == m.Count) s.Done++; if (Grew(log, s.Id, app, m)) { string n; s.Fresh.Add(new News { App = app, Name = names != null && names.TryGetValue(app, out n) ? n : app, Got = got, All = m.Count }); } }
                log.Since.TryGetValue(s.Id, out s.Since); string first = Store.Time(s.Since).ToString("yyyy-MM", CultureInfo.InvariantCulture); for (int i = 5; i >= 0; i--) { DateTime t = new DateTime(now.Year, now.Month, 1).AddMonths(-i); string k = t.ToString("yyyy-MM", CultureInfo.InvariantCulture); Month m = new Month { Name = t.ToString("MMM", Lang.Culture).TrimEnd('.') }; won.TryGetValue(k, out m.Won); int min; m.Minutes = log.Months[s.Id].TryGetValue(k, out min) ? min : string.CompareOrdinal(k, first) >= 0 ? 0 : -1; s.Months.Add(m); } l.Add(s);
            } if (some && folder != null) Store.Write(Path.Combine(folder, Seen), Ai.Js().Serialize(log)); return l;
        }

        // ---- what only who signed in can see
        static string Clean(string html) { return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html ?? "", "<[^>]*>", " ")), @"[\p{C}\s]+", " ").Trim(); }
        /// One page of badges, in English. pages: how many there are.
        internal static List<Crest> Badges(string html, out int pages)
        {
            pages = 1; foreach (Match m in Regex.Matches(html ?? "", @"class=""pagelink"" href=""\?(?:[^""]*&amp;)?p=(\d{1,4})")) pages = Math.Max(pages, int.Parse(m.Groups[1].Value)); List<Crest> l = new List<Crest>(); MatchCollection all = Regex.Matches(html ?? "", @"<div class=""badge_row\b"); for (int i = 0; i < all.Count; i++)
            {
                string b = html.Substring(all[i].Index, (i + 1 < all.Count ? all[i + 1].Index : html.Length) - all[i].Index); Match app = Regex.Match(b, @"/gamecards/(\d{1,10})/(\?border=1)?"); if (!app.Success) continue; Match left = Regex.Match(b, @"class=""progress_info_bold""[^>]*>\s*(No|[\d,.]+) card drops? remaining"), name = Regex.Match(b, @"<div class=""badge_title"">(.*?)(?:<span|</div>)", RegexOptions.Singleline), set = Regex.Match(b, @"(\d+) of (\d+)\s+cards collected"), hours = Regex.Match(b, @"([\d,.]+) hrs on record"); double h;
                Crest x = new Crest { App = app.Groups[1].Value, Foil = app.Groups[2].Success, Name = Library.Clean(Clean(name.Groups[1].Value)), Left = !left.Success ? -1 : left.Groups[1].Value == "No" ? 0 : int.Parse(Regex.Replace(left.Groups[1].Value, "[,.]", "")), Ready = b.Contains("badge_craft_button") }; if (set.Success) { x.Have = int.Parse(set.Groups[1].Value); x.Of = int.Parse(set.Groups[2].Value); } if (hours.Success && double.TryParse(hours.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out h)) x.Hours = h; l.Add(x);
            } return l;
        }
        internal static List<Crest> Badges(string account, Func<string, string> ask, Func<bool> stop) { List<Crest> l = new List<Crest>(); int pages = 1; for (int p = 1; p <= pages && p <= 60; p++) { if (stop != null && stop()) return null; int n; string html; try { html = ask("profiles/" + account + "/badges/?l=english&p=" + p); } catch (SteamNo e) { if (e.Kind != "lost" || p == 1) throw; html = ask("profiles/" + account + "/badges/?l=english&p=" + p); } /* one page that failed in the middle does not throw away the ones before it */ List<Crest> x = Badges(html, out n); if (p == 1) { pages = n; if (x.Count == 0 && !html.Contains("badges")) throw new SteamNo("lost", Lang.T("A Steam mandou uma página que eu não conheço.")); } l.AddRange(x); } return l; }
        /// How many cards one game still gives. -1: the page does not say.
        internal static int Drops(string account, string app, Func<string, string> ask) { string html = ask("profiles/" + account + "/gamecards/" + app + "/?l=english"); Match m = Regex.Match(html, @"class=""progress_info_bold""[^>]*>\s*(No|[\d,.]+) card drops? remaining"); return !m.Success ? -1 : m.Groups[1].Value == "No" ? 0 : int.Parse(Regex.Replace(m.Groups[1].Value, "[,.]", "")); }

        /// The cards that were counted last, kept for a few hours so that Steam is not asked at every look.
        public sealed class Pile { public string Account { get; set; } public string Time { get; set; } public List<Crest> List { get; set; } public Pile() { List = new List<Crest>(); } internal bool Old(DateTime now) { DateTime t = Store.Time(Time); return t == DateTime.MinValue || t > now || (now - t).TotalHours >= 6; } public List<Crest> Giving { get { List<Crest> l = List.FindAll(delegate(Crest b) { return b.Left > 0; }); l.Sort(delegate(Crest a, Crest b) { int c = b.Left.CompareTo(a.Left); return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); }); return l; } } }
        public const string Cards = "steam-cartas.json";
        internal static Pile Kept(string folder, string account) { Pile p = null; if (folder != null && account != null) Try(delegate { string f = Path.Combine(folder, Cards); if (File.Exists(f)) p = Ai.Js().Deserialize<Pile>(Store.Text(f)); }); if (p == null || p.Account != account || p.List == null) return null; p.List.RemoveAll(delegate(Crest b) { return b == null || !Regex.IsMatch(b.App ?? "", @"^\d{1,10}$"); }); return p; }
        internal static Pile Fresh(string folder, string account, Func<string, string> ask, Func<bool> stop, DateTime now) { List<Crest> l = Badges(account, ask, stop); if (l == null) return null; Pile p = new Pile { Account = account, Time = Store.Stamp(now), List = l }; if (folder != null) Store.Write(Path.Combine(folder, Cards), Ai.Js().Serialize(p)); return p; }

        internal static string Tag(object d, string of, out string shown) { shown = null; foreach (object t in Ai.List(Ai.Get(d, "tags"))) if (Ai.Str(t, "category").Equals(of, StringComparison.OrdinalIgnoreCase)) { shown = Ai.Str(t, "localized_tag_name"); return Ai.Str(t, "internal_name"); } return ""; }
        static bool Yes(object o, string k) { object v = Ai.Get(o, k); return v is bool ? (bool)v : v is int && (int)v != 0; }
        /// One page of an inventory. more: where the next one starts, null at the end. null when it is not an inventory.
        internal static List<Loot> Things(string json, out string more)
        {
            more = null; object d = Fare.Tree(json); if (!Yes(d, "success")) return null; Dictionary<string, object> say = new Dictionary<string, object>(); foreach (object x in Ai.List(Ai.Get(d, "descriptions"))) say[Word(x, "classid") + "_" + Word(x, "instanceid")] = x; List<Loot> l = new List<Loot>(); foreach (object a in Ai.List(Ai.Get(d, "assets")))
            {
                object x; int many; if (!say.TryGetValue(Word(a, "classid") + "_" + Word(a, "instanceid"), out x)) continue; Loot t = new Loot { App = Word(a, "appid"), Context = Word(a, "contextid"), Asset = Word(a, "assetid"), Class = Word(a, "classid"), Hash = Ai.Str(x, "market_hash_name"), Name = Folio.Words(Ai.Str(x, "name"), 90), Sells = Yes(x, "marketable") }; if (int.TryParse(Word(a, "amount"), out many) && many > 0) t.Many = many; if (!Regex.IsMatch(t.App + t.Context + t.Asset, @"^\d+$") || t.Hash == "") continue; string shown, kind = Tag(x, "item_class", out shown), rare; 
                if (t.App == "753") { bool foil = Tag(x, "cardborder", out shown) == "cardborder_1"; t.Kind = kind == "item_class_2" ? foil ? "foil" : "card" : kind == "item_class_3" ? "back" : kind == "item_class_4" ? "emote" : kind == "item_class_5" ? "pack" : kind == "item_class_7" ? "gem" : "other"; t.Rare = foil || Tag(x, "droprate", out shown) == "droprate_2"; string of = Tag(x, "Game", out shown); t.Maker = of.StartsWith("app_") ? of.Substring(4) : Word(x, "market_fee_app"); t.Game = shown ?? ""; }
                else { t.Kind = "game"; t.Maker = t.App; t.Game = ""; rare = Tag(x, "Rarity", out shown); t.Rare = rare != "" && !Regex.IsMatch(rare, "common|default|basic", RegexOptions.IgnoreCase) || Regex.IsMatch(rare, "uncommon", RegexOptions.IgnoreCase) == false && Tag(x, "Quality", out shown) == "unusual"; }
                foreach (object o in Ai.List(Ai.Get(x, "owner_descriptions"))) { Match w = Regex.Match(Ai.Str(o, "value"), @"\[date\](\d{9,10})\[/date\]"); if (w.Success) t.Later = Store.Stamp(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(long.Parse(w.Groups[1].Value)).ToLocalTime()); } l.Add(t);
            } if (Yes(d, "more_items")) { string at = Word(d, "last_assetid"); if (Regex.IsMatch(at, @"^\d+$")) more = at; } return l;
        }
        internal static List<Loot> Things(string account, string app, string context, Func<string, string> ask) { List<Loot> l = new List<Loot>(); string from = null; for (int i = 0; i < 25; i++) { string more; List<Loot> x = Things(ask("inventory/" + account + "/" + app + "/" + context + "?l=" + Folio.Speech + "&count=2000" + (from == null ? "" : "&start_assetid=" + from)), out more); if (x == null) throw new SteamNo("closed", Lang.T("A Steam não mostrou o inventário.")); l.AddRange(x); if (more == null || more == from) break; from = more; } return l; }
        /// Which games have items in the inventory, from its own page: the number of the game, of the shelf inside it, and the name.
        internal static List<string[]> Shelves(string html) { List<string[]> l = new List<string[]>(); Match m = Regex.Match(html ?? "", @"g_rgAppContextData\s*=\s*(\{.*?\});\s*[\r\n]", RegexOptions.Singleline); Dictionary<string, object> d = m.Success ? Fare.Tree(m.Groups[1].Value) as Dictionary<string, object> : null; if (d != null) foreach (KeyValuePair<string, object> a in d) { Dictionary<string, object> c = Ai.Get(a.Value, "rgContexts") as Dictionary<string, object>; if (c != null) foreach (KeyValuePair<string, object> x in c) { int n; if (int.TryParse(Word(x.Value, "asset_count"), out n) && n > 0 && Regex.IsMatch(a.Key + x.Key, @"^\d+$")) l.Add(new string[] { a.Key, x.Key, Library.Clean(Ai.Str(a.Value, "name")) }); } } return l; }
        /// The copies beyond the first one of each thing.
        internal static List<Loot> Spare(List<Loot> l) { HashSet<string> had = new HashSet<string>(); List<Loot> r = new List<Loot>(); foreach (Loot t in l) if (!had.Add(t.Key)) r.Add(t); return r; }
    }
}
