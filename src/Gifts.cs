using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// A game that costs nothing for a while. Until is empty when the store does not say when it ends.
    public sealed class Freebie
    {
        public string Id { get; set; } public string Title { get; set; } public string Store { get; set; } public string Link { get; set; } public string Picture { get; set; } public string From { get; set; } public string Until { get; set; } public bool Official { get; set; } public bool Key { get; set; }
        internal bool Over(DateTime now) { DateTime t = BoxBox.Store.Time(Until); return t != DateTime.MinValue && t <= now; } internal bool Soon(DateTime now) { return BoxBox.Store.Time(From) > now; }
    }

    /// The games that are free right now, asked from the stores themselves and, for the smaller ones, from a public list. The
    /// questions carry nothing about the user, and nobody signs in here: claiming happens in the store.
    public sealed class Gifts
    {
        public const string Name = "gratis.json", Front = "https://store.epicgames.com/pt-BR/free-games", Credit = "https://www.gamerpower.com/";
        public string Time { get; set; } public List<Freebie> List { get; set; } public List<string> Took { get; set; } public List<string> Silent { get; set; } public List<string> Chosen { get; set; } // Took: what the user said is already theirs; Silent: who did not answer; Chosen: the stores the page shows, empty for all
        public Gifts() { List = new List<Freebie>(); Took = new List<string>(); Silent = new List<string>(); Chosen = new List<string>(); }
        static readonly object gate = new object();
        public static Gifts Read(string folder) { lock (gate) { Gifts g = null; try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) g = Ai.Js().Deserialize<Gifts>(BoxBox.Store.Text(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } g = g ?? new Gifts(); g.List = g.List ?? new List<Freebie>(); g.Took = g.Took ?? new List<string>(); g.Silent = g.Silent ?? new List<string>(); g.Chosen = Shops.Tidy(g.Chosen); g.List.RemoveAll(delegate(Freebie x) { return x == null || string.IsNullOrEmpty(x.Title) || !Good(x.Link); }); return g; } }
        [System.Web.Script.Serialization.ScriptIgnore] public bool Unsaved; // the disk refused the last change
        public static Gifts Edit(string folder, Action<Gifts> change) { lock (gate) using (folder == null ? null : BoxBox.Store.Held(Path.Combine(folder, Name))) { Gifts g = Read(folder); change(g); if (g.Took.Count > 400) g.Took.RemoveRange(0, g.Took.Count - 400); if (folder != null) { string f = Path.Combine(folder, Name); g.Unsaved = Unread.Why(f) != null /* what did not open is never written over */ || !BoxBox.Store.Write(f, Ai.Js().Serialize(g)); } return g; } }
        /// Marks a game as already theirs, or takes the mark away. When the disk refuses, what comes back is what is really written.
        internal static Gifts Mark(string folder, string id) { Gifts g = Edit(folder, delegate(Gifts x) { if (!x.Took.Remove(id)) x.Took.Add(id); }); if (!g.Unsaved) return g; g = Read(folder); g.Unsaved = true; return g; }
        internal bool Old(DateTime now) { DateTime t = BoxBox.Store.Time(Time); return t == DateTime.MinValue || t > now || (now - t).TotalHours >= 2 || List.Exists(delegate(Freebie g) { return BoxBox.Store.Time(g.Until) > t && g.Over(now); }); }
        internal List<Freebie> Now(DateTime now) { return List.FindAll(delegate(Freebie g) { return !g.Over(now) && !g.Soon(now); }); } internal List<Freebie> Next(DateTime now) { return List.FindAll(delegate(Freebie g) { return g.Soon(now) && !g.Over(now); }); }

        /// Only the pages of the stores that are asked, always encrypted. The answers come from outside and are never trusted with more than that.
        static readonly string[] Pages = { "store.epicgames.com", "store.steampowered.com", "www.gamerpower.com" }, Pictures = { ".epicgames.com", ".steamstatic.com", ".gamerpower.com" };
        internal static bool Good(string link) { Uri u; return Uri.TryCreate(link, UriKind.Absolute, out u) && u.Scheme == "https" && u.IsDefaultPort && u.UserInfo == "" && Array.IndexOf(Pages, u.Host) >= 0; }
        internal static bool Fine(string picture) { Uri u; return Uri.TryCreate(picture, UriKind.Absolute, out u) && u.Scheme == "https" && u.IsDefaultPort && u.UserInfo == "" && Array.Exists(Pictures, delegate(string s) { return u.Host.EndsWith(s, StringComparison.Ordinal); }); }
        static object At(object o, params string[] path) { foreach (string p in path) { Dictionary<string, object> d = o as Dictionary<string, object>; if (d == null || !d.TryGetValue(p, out o)) return null; } return o; }
        static object[] Many(object o, params string[] path) { return At(o, path) as object[] ?? new object[0]; }
        static string Word(object o, params string[] path) { return ((At(o, path) as string) ?? "").Trim(); }
        static string Clean(string s) { s = Regex.Replace(WebUtility.HtmlDecode(s ?? ""), @"[\p{C}\s]+", " ").Trim(); return s.Length > 90 ? s.Substring(0, 90).TrimEnd() + "…" : s; }
        static string Plain(string s) { return Regex.Replace(Talk.Plain(s ?? ""), "[^a-z0-9]", ""); }
        static string Stamp(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }
        static bool Moment(string s, out DateTime t) { return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t); }

        /// The list the shop of Epic uses for its own page: what is free now and what comes next.
        internal static List<Freebie> Epic(string json, DateTime utc)
        {
            object all = At(Ai.Js().DeserializeObject(json), "data", "Catalog", "searchStore", "elements"); if (!(all is object[])) throw new InvalidOperationException("Epic"); List<Freebie> l = new List<Freebie>();
            foreach (object e in (object[])all) foreach (string when in new string[] { "promotionalOffers", "upcomingPromotionalOffers" }) foreach (object group in Many(e, "promotions", when)) foreach (object o in Many(group, "promotionalOffers"))
            {
                object cut = At(o, "discountSetting", "discountPercentage"); DateTime from, to; if (cut == null || Convert.ToDouble(cut, CultureInfo.InvariantCulture) != 0 || !Moment(Word(o, "startDate"), out from) || !Moment(Word(o, "endDate"), out to) || to <= utc) continue; Freebie g = new Freebie(); g.Title = Clean(Word(e, "title")); if (g.Title == "") continue; bool hidden = from > utc && Regex.IsMatch(g.Title, "^mystery game", RegexOptions.IgnoreCase); if (hidden) g.Title = Lang.T("Jogo surpresa");
                string slug = Word(e, "productSlug"); foreach (object m in Many(e, "offerMappings")) if (slug == "") slug = Word(m, "pageSlug"); foreach (object m in Many(e, "catalogNs", "mappings")) if (slug == "") slug = Word(m, "pageSlug"); slug = Regex.Replace(slug, "/home$", ""); g.Link = !hidden && Regex.IsMatch(slug, @"^[\w-]{2,120}$") ? "https://store.epicgames.com/pt-BR/p/" + slug : Front;
                foreach (string kind in new string[] { "OfferImageWide", "DieselStoreFrontWide", "Thumbnail" }) foreach (object i in Many(e, "keyImages")) if (g.Picture == null && Word(i, "type") == kind && Fine(Word(i, "url"))) g.Picture = Word(i, "url") + (Word(i, "url").Contains("?") ? "" : "?h=450&w=800&resize=1");
                g.Store = "Epic Games"; g.Official = true; g.From = Stamp(from.ToLocalTime()); g.Until = Stamp(to.ToLocalTime()); g.Id = "epic:" + Plain(g.Title) + ":" + from.ToString("yyyyMMdd", CultureInfo.InvariantCulture); if (!l.Exists(delegate(Freebie x) { return x.Id == g.Id; })) l.Add(g);
            }
            return l;
        }
        /// The search of Steam, games only, keeping what is really at 100% off. Games that are always free are not a gift and stay out.
        internal static List<Freebie> Steam(string json)
        {
            string html = At(Ai.Js().DeserializeObject(json), "results_html") as string; if (html == null) throw new InvalidOperationException("Steam"); List<Freebie> l = new List<Freebie>();
            foreach (Match m in Regex.Matches(html, @"<a\s[^>]*?data-ds-appid=""(\d{1,10})""(.*?)</a>", RegexOptions.Singleline)) { string body = m.Groups[2].Value; Match title = Regex.Match(body, @"class=""title"">([^<]+)<"), picture = Regex.Match(body, @"<img src=""([^""]+)"""); if (!title.Success || !Regex.IsMatch(body, @"data-discount=""100""") || !Regex.IsMatch(body, @"data-price-final=""0""")) continue; Freebie g = new Freebie(); g.Title = Clean(title.Groups[1].Value); g.Store = "Steam"; g.Official = true; string app = m.Groups[1].Value; g.Id = "steam:" + app; g.Link = "https://store.steampowered.com/app/" + app + "/"; string p = WebUtility.HtmlDecode(picture.Groups[1].Value); if (Fine(p)) g.Picture = p; l.Add(g); }
            return l;
        }
        /// A public list kept by people, for the stores that have no list of their own.
        internal static List<Freebie> Others(string json, DateTime now)
        {
            object[] all = Ai.Js().DeserializeObject(json) as object[]; List<Freebie> l = new List<Freebie>(); if (all == null) { if (json.Contains("\"status\"")) return l; /* it says so when there is nothing */ throw new InvalidOperationException("GamerPower"); }
            foreach (object e in all)
            {
                Match m = Regex.Match(Clean(Word(e, "title")), @"^(.+?)\s*\(([^)]{2,30})\)\s*((?:Steam\s+)?Key\s+)?Giveaway$", RegexOptions.IgnoreCase); if (!m.Success || !string.Equals(Word(e, "type"), "Game", StringComparison.OrdinalIgnoreCase) || Word(e, "status") != "" && Word(e, "status") != "Active") continue; Freebie g = new Freebie(); g.Title = m.Groups[1].Value; string s = m.Groups[2].Value; g.Store = Regex.IsMatch(s, @"^itch\.?io$", RegexOptions.IgnoreCase) ? "itch.io" : s; g.Key = m.Groups[3].Success; g.Link = Word(e, "gamerpower_url"); g.Id = "gp:" + At(e, "id"); if (!Good(g.Link)) continue; if (Fine(Word(e, "thumbnail"))) g.Picture = Word(e, "thumbnail");
                DateTime to; if (DateTime.TryParseExact(Word(e, "end_date"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out to)) { g.Until = Stamp(to.Date.AddDays(1).AddSeconds(-1)); if (g.Over(now)) continue; } l.Add(g);
            }
            return l;
        }
        internal static List<Freebie> Join(params List<Freebie>[] all) { List<Freebie> l = new List<Freebie>(); foreach (List<Freebie> some in all) foreach (Freebie g in some) if (!l.Exists(delegate(Freebie x) { return Plain(x.Title) == Plain(g.Title) && (Plain(x.Store) == Plain(g.Store) || Plain(x.Store).StartsWith("epic") && Plain(g.Store).StartsWith("epic")); })) l.Add(g); return l; }

        internal static Func<string, string> Ask = delegate(string url) { string why, t = Web.Get(url, out why); if (t == null) throw new InvalidOperationException(why); return t; };
        /// Asks the three at once. One that does not answer leaves what it had said before, and its name.
        public static Gifts Fresh(string folder, DateTime now)
        {
            string[] who = { "Epic Games", "Steam", "GamerPower" }; List<Freebie>[] got = new List<Freebie>[3]; Converter<int, List<Freebie>>[] how = { delegate(int i) { return Epic(Ask("https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions?locale=pt-BR&country=BR&allowCountries=BR"), now.ToUniversalTime()); }, delegate(int i) { return Steam(Ask("https://store.steampowered.com/search/results/?query&start=0&count=50&maxprice=free&specials=1&category1=998&infinite=1&cc=br&l=brazilian")); }, delegate(int i) { return Others(Ask("https://www.gamerpower.com/api/giveaways?platform=pc&type=game&sort-by=date"), now); } };
            Thread[] t = new Thread[3]; for (int i = 0; i < 3; i++) { int n = i; t[i] = new Thread(delegate() { try { got[n] = how[n](n); } catch (Exception) { got[n] = null; } }); t[i].IsBackground = true; t[i].Start(); } foreach (Thread x in t) x.Join();
            return Edit(folder, delegate(Gifts g) { g.Silent.Clear(); for (int i = 0; i < 3; i++) if (got[i] == null) { g.Silent.Add(who[i]); string mark = new string[] { "epic:", "steam:", "gp:" }[i]; got[i] = g.List.FindAll(delegate(Freebie x) { return x.Id != null && x.Id.StartsWith(mark, StringComparison.Ordinal); }); } g.List = Join(got); if (g.Silent.Count < 3) g.Time = Stamp(now); });
        }

        /// A picture of the store, small, from a known address only. null when it does not come.
        internal static byte[] Image(string url)
        {
            if (!Fine(url)) return null; try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 9000; q.UserAgent = "Mozilla/5.0"; q.AllowAutoRedirect = false; if (q.ServicePoint.ConnectionLimit < 8) q.ServicePoint.ConnectionLimit = 8; /* two at a time is what .NET does by itself, and a row of small pictures waits in line */ using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) { if (r.StatusCode != HttpStatusCode.OK || !(r.ContentType ?? "").StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return null; using (Stream s = r.GetResponseStream()) { MemoryStream m = new MemoryStream(); byte[] b = new byte[16384]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 3 << 20) return null; } return m.ToArray(); } } } catch (WebException) { return null; } catch (IOException) { return null; }
        }
        /// How long is left, in words.
        internal static string Left(Freebie g, DateTime now)
        {
            DateTime t = BoxBox.Store.Time(g.Until); if (t == DateTime.MinValue) return Lang.T("Sem data de término informada"); double h = (t - now).TotalHours; string day = t.Date == now.Date ? Lang.T("hoje") : t.Date == now.Date.AddDays(1) ? Lang.T("amanhã") : t.ToString(Lang.F(g.Key ? "d 'de' MMM" : "d 'de' MMMM"), Lang.Culture).TrimEnd('.'); return (h < 48 ? Lang.T("Só até ") : Lang.En ? "Until " : Lang.T("Até ")) + day + (g.Official ? Lang.T(" às ") + (Lang.En ? Clock.Hour(t) : t.ToString(t.Minute == 0 ? "H'h'" : "H'h'mm", CultureInfo.InvariantCulture)) : "");
        }
        /// The answer of the conversation.
        public static string Answer(DateTime now) { Gifts g = Read(Drawer.Folder); return Say(g.Old(now) ? Fresh(Drawer.Folder, now) : g, now); }
        public static string Say(Gifts g, DateTime now)
        {
            List<Freebie> l = g.Now(now), main = l.FindAll(delegate(Freebie x) { return x.Official; }), rest = l.FindAll(delegate(Freebie x) { return !x.Official; }); if (g.Silent.Count == 3 && l.Count == 0) return Lang.T("As lojas não responderam agora. Tente daqui a pouco."); List<string> s = new List<string>(); foreach (Freebie x in main) s.Add(x.Title + Lang.T(", na ") + x.Store + ". " + Left(x, now) + "."); foreach (string who in new string[] { "Epic Games", "Steam" }) if (g.Silent.Contains(who)) s.Add("A " + who + Lang.T(" não respondeu agora.")); if (main.Count == 0 && s.Count == 0) s.Add(Lang.T("Nenhum jogo grátis para resgatar na Epic nem na Steam agora.")); if (rest.Count > 0) s.Add(Lang.T("Em outras promoções há mais ") + rest.Count + Lang.T(", em Jogos, Grátis.")); return string.Join(" ", s.ToArray());
        }
    }
}
