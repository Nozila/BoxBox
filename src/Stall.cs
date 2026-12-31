using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// What Steam and the maker of a game take from a sale, in whole cents of the wallet. Rates are in millionths, because a cent lost in a fraction is a wrong price.
    public sealed class Toll
    {
        public int Floor = 1, Step = 1, Steam = 50000, Maker = 100000, SteamCap, MakerCap; public long Most;
        /// To the nearest step, or up to it: Steam rounds what each one takes to the nearest, and what the seller asks up.
        long Round(long v, bool up) { if (Step > 1) v = (up ? (v + Step - 1) / Step : (v + Step / 2) / Step) * Step; return Math.Max(v, Step); }
        long Take(long v, int rate, int cap) { if (rate <= 10) return 0; long n = v * rate / 1000000; n = n <= Floor ? Floor : Round(n, false); return cap > 0 && n >= cap ? cap : n; }
        /// What the seller asks, the way Steam accepts it.
        public long Fit(long get) { return get <= Floor ? Floor : Round(get, true); }
        /// What the buyer pays for the seller to receive this.
        public long Pay(long get) { if (get <= 0) return 0; get = Fit(get); return get + Take(get, Steam, SteamCap) + Take(get, Maker, MakerCap); }
        /// The most the seller can receive with the buyer paying no more than this. 0 when not even the smallest sale fits.
        public long Get(long pay) { if (pay < Pay(Floor)) return 0; long low = 1, high = pay, best = Floor; while (low <= high) { long mid = (low + high) / 2, fit = Fit(mid); if (fit <= pay && Pay(fit) <= pay) { best = Math.Max(best, fit); low = mid + 1; } else high = mid - 1; } return best; }
        static int Rate(object o) { decimal d; return decimal.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= 0 && d < 1 ? (int)Math.Round(d * 1000000) : -1; }
        static int Whole(object o, int none) { int n; return int.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), out n) && n > 0 ? n : none; }
        /// From what Steam says of the wallet and of the game. null when she does not say what is taken: then nothing is sold.
        internal static Toll Of(object wallet, object fees) { object s = Ai.Get(fees, "steam_fee"), m = Ai.Get(fees, "publisher_fee"); if (s == null || m == null || wallet == null) return null; Toll c = new Toll { Floor = Whole(Ai.Get(wallet, "wallet_market_minimum"), 1), Step = Whole(Ai.Get(wallet, "wallet_currency_increment"), 1), Steam = Rate(Ai.Get(s, "fee_rate")), Maker = Rate(Ai.Get(m, "fee_rate")), SteamCap = Whole(Ai.Get(s, "fee_cap"), 0), MakerCap = Whole(Ai.Get(m, "fee_cap"), 0), Most = Whole(Ai.Get(wallet, "wallet_trade_max_balance"), 0) }; return c.Steam < 0 || c.Maker < 0 ? null : c; }
        /// The number Steam gives to each coin, and how it is written.
        static readonly Dictionary<int, string> Coins = new Dictionary<int, string> { { 1, "$ " }, { 2, "£ " }, { 3, "€ " }, { 4, "CHF " }, { 5, "₽ " }, { 6, "zł " }, { 7, "R$ " }, { 8, "¥ " }, { 9, "kr " }, { 10, "Rp " }, { 11, "RM " }, { 12, "₱ " }, { 13, "S$ " }, { 14, "฿ " }, { 15, "₫ " }, { 16, "₩ " }, { 18, "₴ " }, { 19, "Mex$ " }, { 20, "CDN$ " }, { 21, "A$ " }, { 22, "NZ$ " }, { 23, "¥ " }, { 24, "₹ " }, { 25, "CLP$ " }, { 26, "S/. " }, { 27, "COL$ " }, { 28, "R " }, { 29, "HK$ " }, { 30, "NT$ " }, { 31, "SR " }, { 32, "AED " }, { 34, "ARS$ " }, { 35, "₪ " }, { 37, "₸ " }, { 38, "KD " }, { 39, "QR " }, { 40, "₡ " }, { 41, "$U " } };
        public static string Money(long cents, int coin) { string s; return (Coins.TryGetValue(coin, out s) ? s : "") + (cents / 100m).ToString("#,##0.00", Lang.Culture); }
        internal static bool Known(int coin) { return Coins.ContainsKey(coin); }
        /// "1,50", "1.50" or "1" in cents. -1 when it is not a price.
        public static long Cents(string s) { Match m = Regex.Match((s ?? "").Trim(), @"^(?:[^\d\-−]{1,5}\s*)?(\d{1,7})(?:[.,](\d{1,2}))?$"); if (!m.Success) return -1; return long.Parse(m.Groups[1].Value) * 100 + (m.Groups[2].Success ? int.Parse(m.Groups[2].Value.PadRight(2, '0')) : 0); }
    }

    /// What one thing is worth now, in cents: what the buyer pays.
    public sealed class Quote { public string Key { get; set; } public string Time { get; set; } public int Coin { get; set; } public long Low { get; set; } /* the cheapest offer */ public long High { get; set; } /* the best order to buy */ public long Mean { get; set; } /* the middle price of 30 days */ public long Week { get; set; } public int Sold { get; set; } }

    /// What the person decided. Nothing is sold by itself before the first whole load was seen and approved, and a rule that changed has to be approved again.
    public sealed class Rule_
    {
        public bool On { get; set; } public string Approved { get; set; } public List<string> Kinds { get; set; } public List<string> Games { get; set; } public List<string> Never { get; set; } public bool One { get; set; } public string How { get; set; } /* "low", "buy" or "mean" */ public long Least { get; set; } /* what the person receives, at least */ public long Top { get; set; } /* above this it asks */ public int Day { get; set; } public int Stale { get; set; } /* days before the price of an offer goes down, 0 never */
        public Rule_() { Kinds = new List<string> { "card" }; Games = new List<string>(); Never = new List<string>(); One = true; How = "low"; Least = 5; Top = 500; Day = 20; }
        public string Sign { get { List<string> k = new List<string>(Kinds), g = new List<string>(Games); k.Sort(StringComparer.Ordinal); g.Sort(StringComparer.Ordinal); return string.Join(",", k.ToArray()) + "|" + string.Join(",", g.ToArray()) + "|" + One + "|" + How + "|" + Least + "|" + Top + "|" + Day + "|" + Stale; } } /* what the person adds to "never sell" only makes it sell less, and needs no new yes. Taking something out of it does: from then on the rule would sell what it never sold */
        internal void Free(string key) { if (Never.Remove(key) && Approved != null) Approved = ""; }
        internal bool Fits(Loot t) { return t.Sells && Kinds.Contains(t.Kind) && (Games.Count == 0 || Games.Contains(t.Maker)) && !Never.Contains(t.Key) && t.Kind != "gem"; }
    }

    /// One order to sell. State: "asking" it is going now, "live" for sale, "phone" waits for the yes on the phone, "doubt" no answer came, "no" refused, "off" taken away, "done" no longer for sale.
    public sealed class Sale { public string Asset { get; set; } public string App { get; set; } public string Context { get; set; } public string Key { get; set; } public string Name { get; set; } public string Game { get; set; } public long Pay { get; set; } public long Get { get; set; } public int Coin { get; set; } public string Time { get; set; } public string State { get; set; } public string Listing { get; set; } public string Why { get; set; } public bool Self { get; set; } /* the rule did it */ public string Cheaper { get; set; } /* when its price last went down */ public string Account { get; set; } public bool Refused { get; set; } /* Steam said no to it: the rule does not insist */ }
    /// One offer that Steam says is up.
    public sealed class Offer { public string Listing, App, Asset, Key, Name, Coin, Where; public long Get, Pay; public DateTime Time; }
    /// One thing about to be offered. Why: the reason it stays out, or null.
    public sealed class Pick { public Loot Loot; public Quote Quote; public long Pay, Get; public string Why; public bool Ask; /* it can go, with a yes of its own */ }

    /// Selling in the market of Steam. It only sells: there is no order to buy and no trade anywhere in here.
    public static class Stall
    {
        public sealed class Notes { public Rule_ Rule { get; set; } public List<Sale> Sales { get; set; } public List<Quote> Quotes { get; set; } public string Account { get; set; } public string Turn { get; set; } /* the last time the rule walked */ public string Said { get; set; } public int Phone { get; set; } public int Up { get; set; } public string Seen { get; set; } public bool Told { get; set; } public string Tried { get; set; } /* the rule of the last load that the person sent by hand, and when */ public string TriedAt { get; set; } public List<string> Left { get; set; } /* what was taken out of that load */ public Dictionary<string, string> Held { get; set; } /* what the person took back, and until when the rule leaves it alone */ internal bool Live(string account) { return Rule.On && Rule.Approved == Rule.Sign && account != null && Account == account; } public Notes() { Held = new Dictionary<string, string>(); Rule = new Rule_(); Sales = new List<Sale>(); Quotes = new List<Quote>(); } }
        public const string Name = "steam-vendas.json"; static readonly object gate = new object(); internal static Func<DateTime> Now = delegate { return DateTime.Now + Fare.Skew; }; /* by the clock of Steam when the one of the computer is wrong */
        /// null when the file is there and did not open: whoever sells must then stop, because it no longer knows what was already offered.
        public static Notes Read(string folder)
        {
            string f = folder == null ? null : Path.Combine(folder, Name); try { if (f != null && Store.There(f)) { string text = Store.Text(f); bool hurt = !Store.Sound(text); /* a fall broke it: the version before the last one has what was sold and what never to sell, but it may be older than a "stop", so its yes does not count */ if (hurt && Store.Whole(f + Store.Copy)) text = Crypt.Text(f + Store.Copy); Notes n = Ai.Js().Deserialize<Notes>(text); if (n == null) return null; if (hurt && n.Rule != null) { n.Rule.On = false; n.Rule.Approved = ""; n.Said = Lang.T("O registro das vendas estragou numa queda. Voltei à cópia de antes e desliguei a regra: confira e ligue de novo."); } n.Rule = n.Rule ?? new Rule_(); n.Sales = n.Sales ?? new List<Sale>(); n.Quotes = n.Quotes ?? new List<Quote>(); n.Held = n.Held ?? new Dictionary<string, string>(); n.Rule.Kinds = n.Rule.Kinds ?? new List<string>(); n.Rule.Games = n.Rule.Games ?? new List<string>(); n.Rule.Never = n.Rule.Never ?? new List<string>(); n.Sales.RemoveAll(delegate(Sale s) { return s == null; }); n.Quotes.RemoveAll(delegate(Quote q) { return q == null; }); return n; } }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } return new Notes();
        }
        public static bool Edit(string folder, Action<Notes> change)
        {
            lock (gate) using (Mutex m = new Mutex(false, "BoxBox.Steam.Vendas")) { bool mine = false; try { try { mine = m.WaitOne(8000); } catch (AbandonedMutexException) { mine = true; } Notes n = mine ? Read(folder) : null; if (n == null || folder == null) return false; change(n); DateTime old = Now().AddDays(-400); n.Sales.RemoveAll(delegate(Sale s) { return s.State != "live" && s.State != "phone" && s.State != "doubt" && s.State != "asking" && Store.Time(s.Time) < old; }); return Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(n), true); } finally { if (mine) m.ReleaseMutex(); } }
        }
        static bool Open(Sale s) { return s.State == "live" || s.State == "phone" || s.State == "doubt" || s.State == "asking"; }
        /// How many were offered today by the rule and by hand. What was refused does not count; what got no answer does, and so does what has the date of tomorrow because the clock was ahead.
        internal static int Today(Notes n, DateTime now) { return n.Sales.FindAll(delegate(Sale s) { DateTime t = Store.Time(s.Time); return s.State != "no" && (t.Date == now.Date || t > now && t < now.AddDays(2)); }).Count; }

        // ---- what to sell
        /// What the rule would offer, before knowing any price: one of each stays when the person wants it, and what is already on its way does not go twice. self: nobody is looking, so what the person took back or refused, and what Steam refused these days, stays out too.
        internal static List<Loot> Choose(List<Loot> all, Rule_ r, Notes n, bool self = false)
        {
            DateTime at = Now(); HashSet<string> had = new HashSet<string>(), out_ = new HashSet<string>(); foreach (Sale s in n.Sales) if (Open(s) || self && s.Refused && s.State == "no" && Math.Abs((at - Store.Time(s.Time)).TotalDays) < 3) out_.Add(s.App + "|" + s.Asset); List<Loot> l = new List<Loot>(); foreach (Loot t in all) { if (t.Kind == "game" && t.Many > 1) continue; if (out_.Contains(t.App + "|" + t.Asset)) continue; if (r.One && had.Add(t.Key)) continue; string until; if (self && n.Held.TryGetValue(t.Key, out until) && Store.Time(until) > at) continue; if (r.Fits(t)) l.Add(t); } return l;
        }
        /// How much a load is: what goes and what comes to the person, what asks for a yes and what stays out. Known: how many of them have a price.
        internal sealed class Sum_ { public int Items, Known, Ask, Out; public long Get, Pay; }
        internal static Sum_ Sum(List<Pick> l, ICollection<string> without) { Sum_ s = new Sum_(); foreach (Pick p in l) { s.Known++; if (p.Ask) s.Ask++; else if (p.Why != null) s.Out++; else if (without == null || !without.Contains(p.Loot.Asset)) { s.Items++; s.Get += p.Get; s.Pay += p.Pay; } } return s; }
        /// The same before asking Steam for anything: all that the rule takes, with the prices already seen in these two days. fee: what is taken in each game, null when it is not known yet.
        internal static Sum_ Guess(List<Loot> all, Notes n, Func<string, Toll> fee, int coin, DateTime now)
        {
            Dictionary<string, Quote> seen = new Dictionary<string, Quote>(); foreach (Quote q in n.Quotes) if (q.Key != null && (now - Store.Time(q.Time)).TotalHours <= 48) seen[q.Key] = q; List<Loot> l = Choose(all, n.Rule, n); List<Pick> have = new List<Pick>(); foreach (Loot t in l) { Quote q; Toll c = seen.TryGetValue(t.Key, out q) ? fee(t.App) : null; if (c != null) have.Add(Price(t, q, c, n.Rule, coin)); } Sum_ s = Sum(have, null); s.Items = l.Count - s.Ask - s.Out; return s;
        }
        static string Path_(string name, params object[] with) { return Uri.EscapeDataString(name) + "&qp=" + Uri.EscapeDataString(Ai.Js().Serialize(with)); }
        static long Num(object o) { decimal d; return o != null && decimal.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= 0 && d < 1e12m ? (long)d : 0; }
        internal static object Ask(string path) { object o = Fare.Tree(Fare.Read(path, true)); return o; }
        /// The offers of now and the sales of 30 days, in the coin of the wallet.
        internal static Quote Look(string app, string hash, DateTime now)
        {
            object book = Ai.Get(Ask("market/orderbook?q=" + Path_("Load", int.Parse(app), hash)), "data"); if (Ai.Get(book, "data") != null) book = Ai.Get(book, "data"); object past = Ai.Get(Ask("market/actions?q=" + Path_("QueryPriceHistory", int.Parse(app), hash)), "data"); if (book == null || past == null || Ai.Get(book, "eCurrency") == null) throw new SteamNo("lost", Lang.T("A Steam não mostrou o preço de agora."));
            Quote q = new Quote { Key = app + "|" + hash, Time = Store.Stamp(now), Coin = (int)Num(Ai.Get(book, "eCurrency")), Low = Num(Ai.Get(book, "amtMinSellOrder")), High = Num(Ai.Get(book, "amtMaxBuyOrder")) }; long utc = (long)(now.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; object coin = Ai.Get(past, "ecurrency") ?? Ai.Get(past, "eCurrency"); if (coin != null && Num(coin) != q.Coin) throw new SteamNo("lost", Lang.T("A Steam respondeu em duas moedas. Não uso esse preço."));
            List<KeyValuePair<long, long>> month = new List<KeyValuePair<long, long>>(), week = new List<KeyValuePair<long, long>>(); foreach (object p in Ai.List(Ai.Get(past, "prices"))) { long t = Num(Ai.Get(p, "time")), n = Num(Ai.Get(p, "purchases")); decimal v; if (utc - t > 30 * 86400L || t > utc + 7200 || n <= 0 || !decimal.TryParse(Convert.ToString(Ai.Get(p, "price_median"), CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v <= 0 || v > 1000000) continue; KeyValuePair<long, long> one = new KeyValuePair<long, long>((long)Math.Round(v * 100, MidpointRounding.AwayFromZero), n); month.Add(one); q.Sold = (int)Math.Min(1000000, q.Sold + n); if (utc - t <= 7 * 86400L) week.Add(one); }
            q.Mean = Middle(month); q.Week = Middle(week); return q;
        }
        /// The price at which half of the sales was below and half above.
        internal static long Middle(List<KeyValuePair<long, long>> l) { if (l.Count == 0) return 0; List<KeyValuePair<long, long>> s = new List<KeyValuePair<long, long>>(l); s.Sort(delegate(KeyValuePair<long, long> a, KeyValuePair<long, long> b) { return a.Key.CompareTo(b.Key); }); long all = 0, sum = 0; foreach (KeyValuePair<long, long> x in s) all += x.Value; foreach (KeyValuePair<long, long> x in s) { sum += x.Value; if (sum * 2 >= all) return x.Key; } return s[s.Count - 1].Key; }
        /// The price of one thing by the rule, or why it does not go.
        internal static Pick Price(Loot t, Quote q, Toll c, Rule_ r, int coin)
        {
            Pick p = new Pick { Loot = t, Quote = q }; if (q.Coin != coin) { p.Why = Lang.T("O preço veio em outra moeda."); return p; } long want = r.How == "buy" ? q.High : r.How == "mean" ? (q.Week > 0 ? q.Week : q.Mean) : q.Low; if (want <= 0) { p.Why = r.How == "buy" ? Lang.T("Ninguém está comprando agora.") : r.How == "mean" ? Lang.T("Sem venda em 30 dias.") : Lang.T("Sem oferta para comparar."); return p; } p.Get = c.Get(want); p.Pay = c.Pay(p.Get); if (p.Get <= 0) { p.Why = Lang.T("Vale menos que o mínimo do mercado."); p.Pay = want; return p; }
            if (p.Get < r.Least) { p.Why = Lang.T("Abaixo do seu piso."); return p; } if (c.Most > 0 && p.Pay > c.Most) { p.Why = Lang.T("Acima do limite da carteira."); return p; }
            if (q.Sold < 5) { p.Why = Lang.T("Vende pouco: não há preço para comparar."); p.Ask = true; return p; } long off = Math.Abs(p.Pay - q.Mean); if (off > 2 * c.Step && (p.Pay * 100 < q.Mean * 60 || p.Pay * 100 > q.Mean * 250)) { p.Why = Lang.T("Preço estranho: o normal do mês é ") + Toll.Money(q.Mean, q.Coin) + "."; p.Ask = true; return p; }
            if (t.Rare) { p.Why = Lang.T("É raro."); p.Ask = true; } else if (p.Pay > r.Top) { p.Why = Lang.T("Vale mais que ") + Toll.Money(r.Top, q.Coin) + "."; p.Ask = true; } return p;
        }

        // ---- the wallet, and what is already up
        public sealed class Purse_ { public object Wallet; public int Coin; public bool Phone; readonly Dictionary<string, Toll> cuts = new Dictionary<string, Toll>(); /* only what was already asked */ public Toll Had(string app) { Toll c; lock (cuts) return cuts.TryGetValue(app, out c) ? c : null; } public Toll Of(string app) { Toll c = Had(app); if (c == null) { c = Toll.Of(Wallet, Fare.Tree(Fare.Read("market/ajaxfeestructure/?appid=" + app))); lock (cuts) cuts[app] = c; } if (c == null) throw new SteamNo("lost", Lang.T("A Steam não disse a taxa deste jogo. Sem ela, não vendo.")); return c; } }
        internal static Purse_ Purse() { object d = Ai.Get(Ask("market/actions?q=" + Path_("QueryUserBillingInfo")), "data"), w = Ai.Get(d, "wallet_info"); Purse_ p = new Purse_ { Wallet = w, Coin = (int)Num(Ai.Get(w, "wallet_currency")), Phone = Num(Ai.Get(d, "confirmation_type")) == 2 }; if (w == null || !Toll.Known(p.Coin)) throw new SteamNo("lost", Lang.T("A Steam não disse a moeda da sua carteira. Sem ela, não vendo.")); return p; }
        static readonly string[] Where = { "active", "onhold", "pendingconfirmation" };
        /// Everything of the person that is up or waits for the phone. It throws when any part did not come: half a list would hide an offer.
        internal static List<Offer> Up()
        {
            List<Offer> l = new List<Offer>(); foreach (string where in Where) for (int from = 0; from < 5000; from += 100)
            {
                object d = Ai.Get(Ask("market/actions?q=" + Path_("QueryMyListings", from, 100, Ai.Map("category", where, "bGetAllData", true))), "data"); if (d == null || Ai.Get(d, "cTotal") == null) throw new SteamNo("lost", Lang.T("A Steam não mostrou os seus anúncios.")); object[] all = Ai.List(Ai.Get(d, "rgItems")); foreach (object x in all)
                {
                    object g = Ai.Get(x, "listing"), a = Ai.Get(g, "asset") ?? Ai.Get(x, "asset"), s = Ai.Get(x, "description"); long get = Num(Ai.Get(g, "original_price_per_unit")), t = Num(Ai.Get(g, "time_created")); string id = Convert.ToString(Ai.Get(g, "listingid"), CultureInfo.InvariantCulture), app = Text(a, "appid"); if (!Regex.IsMatch(id, @"^\d+$")) throw new SteamNo("lost", Lang.T("A Steam não mostrou os seus anúncios."));
                    if (app == "") app = Text(s, "appid"); l.Add(new Offer { Listing = id, App = app, Asset = Text(a, "unowned_id") != "" ? Text(a, "unowned_id") : Text(a, "assetid") != "" ? Text(a, "assetid") : Text(a, "id"), Key = app + "|" + Ai.Str(s, "market_hash_name"), Name = Folio.Words(Ai.Str(s, "name"), 90), Coin = Text(g, "currencyid"), Where = where, Get = get, Pay = get + Num(Ai.Get(g, "steam_fee_per_unit")) + Num(Ai.Get(g, "publisher_fee_per_unit")), Time = t <= 0 ? DateTime.MinValue : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t).ToLocalTime() });
                } if (all.Length == 0 || from + all.Length >= Num(Ai.Get(d, "cTotal"))) break;
            } return l;
        }
        static string Text(object o, string k) { return Convert.ToString(Ai.Get(o, k), CultureInfo.InvariantCulture); }
        /// Is this order among the offers? By the number of the thing or, when Steam gave it another one, by the same thing at the same price put up after the order.
        internal static Offer Match_(Sale s, List<Offer> up, HashSet<string> taken) { DateTime from = Store.Time(s.Time).AddMinutes(-2); return up.Find(delegate(Offer o) { return !taken.Contains(o.Listing) && (s.Listing != null ? o.Listing == s.Listing : o.App == s.App && o.Asset == s.Asset); }) ?? (s.Listing != null ? null : up.Find(delegate(Offer o) { return !taken.Contains(o.Listing) && o.Key == s.Key && o.Get == s.Get && o.Time >= from; })); }
        /// Puts the notes in line with what Steam shows. An order without an answer is only free to go again when it is not up and the thing is still in the inventory.
        /// Only the orders of this account: the offers of another one say nothing about them. One that left less than five minutes ago may still be on its way, from another window.
        internal static void Settle(Notes n, List<Offer> up, Func<Sale, bool?> still, string account)
        {
            HashSet<string> taken = new HashSet<string>(); foreach (Sale s in n.Sales) { if (s.Listing != null && up.Exists(delegate(Offer o) { return o.Listing == s.Listing; })) taken.Add(s.Listing); } foreach (Sale s in n.Sales)
            {
                if (!Open(s) || s.Account != null && s.Account != account) continue; Offer o = s.Listing != null ? up.Find(delegate(Offer x) { return x.Listing == s.Listing; }) : Match_(s, up, taken); if (o != null) { taken.Add(o.Listing); s.Listing = o.Listing; s.State = o.Where == "pendingconfirmation" ? "phone" : "live"; s.Why = null; if (o.Pay > 0) { s.Pay = o.Pay; s.Get = o.Get; } continue; }
                if (s.State == "live") { s.State = "done"; continue; } double age = (Now() - Store.Time(s.Time)).TotalMinutes; if (s.State == "asking" && age >= 0 && age < 5) continue; bool? here = still(s); if (here == null) continue; /* not known yet */ if (here == true) { if (s.State == "phone") Hold(n, s.Key); s.Why = s.State == "phone" ? Lang.T("Não foi confirmado no celular.") : Lang.T("Não chegou à Steam. Pode ir de novo."); s.State = "no"; } else s.State = "done";
            } n.Phone = up.FindAll(delegate(Offer o) { return o.Where == "pendingconfirmation"; }).Count; n.Up = up.Count - n.Phone; n.Seen = Store.Stamp(Now());
        }
        static void Hold(Notes n, string key) { if (key != null) n.Held[key] = Store.Stamp(Now().AddDays(30)); }
        internal static string Other_ { get { return Lang.T("A conta da Steam mudou no meio, então parei."); } }
        static void Same_(string account) { string me = Fare.Account; if (me != null && me != account) throw new SteamNo("in", Other_); }
        /// Looks at the offers and answers every doubt. Nothing is sold while there is one.
        internal static List<Offer> Check(string folder, string account)
        {
            Same_(account); List<Offer> up = Up(); Notes n = Read(folder); if (n == null) throw new SteamNo("lost", Unread_); HashSet<string> taken = new HashSet<string>(); foreach (Sale s in n.Sales) if (s.Listing != null) taken.Add(s.Listing); Dictionary<string, HashSet<string>> shelves = new Dictionary<string, HashSet<string>>(); foreach (Sale s in n.Sales) if (Open(s) && s.State != "live" && (s.Account == null || s.Account == account) && (s.Listing != null ? !up.Exists(delegate(Offer o) { return o.Listing == s.Listing; }) : Match_(s, up, taken) == null)) { string k = s.App + "/" + s.Context; if (shelves.ContainsKey(k)) continue; HashSet<string> own = new HashSet<string>(); foreach (Loot t in Stash.Things(account, s.App, s.Context, Fare.Read)) own.Add(t.Asset); shelves[k] = own; } Same_(account); /* half of what was read may be of another person */
            if (!Edit(folder, delegate(Notes x) { Settle(x, up, delegate(Sale s) { HashSet<string> own; return shelves.TryGetValue(s.App + "/" + s.Context, out own) ? own.Contains(s.Asset) : (bool?)null; }, account); })) throw new SteamNo("lost", Unread_); return up;
        }
        internal static string Unread_ { get { return Lang.T("Não consegui ler ou gravar o registro das vendas. Sem ele, não vendo, para nunca anunciar duas vezes."); } }

        // ---- the orders
        /// The words of Steam when the thing is already offered: then it is looked for in the offers.
        static readonly Regex Had_ = new Regex("already have a listing|confirm|já tem um an", RegexOptions.IgnoreCase);
        /// Offers one thing. It is written down before the order leaves, so that not even a fall of the computer makes it go twice.
        /// The limit of the day, and for the rule everything else the person set, are looked at in the same instant it is written: two windows, or an order to stop, count at once. halt: why nothing else goes. null with no halt: only this one stays.
        internal static Sale Sell(string folder, string account, Pick p, int coin, bool self, out string halt)
        {
            Loot t = p.Loot; Sale s = new Sale { Asset = t.Asset, App = t.App, Context = t.Context, Key = t.Key, Name = t.Name, Game = t.Game, Pay = p.Pay, Get = p.Get, Coin = coin, Time = Store.Stamp(Now()), State = "asking", Self = self, Account = account }; bool twice = false; string no = null; if (!Edit(folder, delegate(Notes n) { twice = n.Sales.Exists(delegate(Sale x) { return Open(x) && x.App == s.App && x.Asset == s.Asset; }); if (self && !n.Live(account)) no = Lang.T("A regra foi desligada ou mudou, então parei."); else if (Today(n, Now()) >= n.Rule.Day) no = Lang.T("O limite de hoje já foi."); else if (self && !n.Rule.Fits(t)) twice = true; if (!twice && no == null) n.Sales.Add(s); })) throw new SteamNo("lost", Unread_); halt = no; if (twice || no != null) return null;
            Action<string, string, string> end = delegate(string state, string why, string listing) { s.State = state; s.Why = why; s.Listing = listing; bool refused = s.Refused; Edit(folder, delegate(Notes n) { Sale x = n.Sales.FindLast(delegate(Sale y) { return y.Asset == s.Asset && y.App == s.App && y.Time == s.Time; }); if (x != null) { x.State = state; x.Why = why; x.Listing = listing; x.Refused = refused; } }); }; string got; try
            {
                got = Fare.Send("market/sellitem/", new Dictionary<string, string> { { "appid", t.App }, { "contextid", t.Context }, { "assetid", t.Asset }, { "amount", "1" }, { "price", p.Get.ToString(CultureInfo.InvariantCulture) } });
            }
            catch (SteamNo e) { if (e.Kind == "lost") { end("doubt", Lang.T("A Steam não respondeu. Vou conferir nos anúncios antes de tentar de novo."), null); return s; } if (e.Kind == "no" && Had_.IsMatch(e.Message)) { end("doubt", e.Message, null); return s; } s.Refused = e.Kind == "no"; end("no", e.Message, null); if (e.Kind == "no") return s; throw; }
            object d = Fare.Tree(got); if (Ai.Get(d, "success") == null) { end("doubt", Lang.T("A Steam não respondeu. Vou conferir nos anúncios antes de tentar de novo."), null); return s; } bool fine = Ai.Get(d, "success") is bool ? (bool)Ai.Get(d, "success") : Num(Ai.Get(d, "success")) == 1; string id = Text(d, "listingid"); if (!Regex.IsMatch(id, @"^\d+$")) id = null;
            if (!fine) { string why = Folio.Words(Ai.Str(d, "message"), 200); bool had = Had_.IsMatch(why); s.Refused = !had && why != ""; end(had || why == "" ? "doubt" : "no", why == "" ? Lang.T("A Steam recusou sem dizer o motivo.") : why, null); return s; } object ask = Ai.Get(d, "requires_confirmation"); end(ask is bool && (bool)ask || Num(ask) == 1 || Ai.Yes(d, "needs_mobile_confirmation") || Ai.Yes(d, "needs_email_confirmation") ? "phone" : "live", null, id); return s;
        }
        /// Sells the load, one at a time. It stops at the first answer that does not come, and looks at the offers before anything else.
        internal static string Load(string folder, string account, List<Pick> l, int coin, bool self, Func<bool> stop, Action<int> step)
        {
            int up = 0, phone = 0, no = 0; string last = null; if (!self && l.Count > 0) { Same_(account); if (Purse().Coin != coin) throw new SteamNo("lost", Lang.T("A moeda da sua carteira mudou. Veja a leva de novo.")); } for (int i = 0; i < l.Count; i++) { if (stop != null && stop()) { last = Lang.T("Parei no meio."); break; } if (Fare.Account != null && Fare.Account != account) { last = Other_; break; } if (!self && l[i].Quote != null && Math.Abs((Now() - Store.Time(l[i].Quote.Time)).TotalHours) > 6) { last = Lang.T("Estes preços já têm horas. Veja a leva de novo."); break; } if (step != null) step(i); string halt; Sale s = Sell(folder, account, l[i], coin, self, out halt); if (halt != null) { last = halt; break; } if (s == null) continue; if (s.State == "live") up++; else if (s.State == "phone") phone++; else if (s.State == "no") { no++; last = s.Why; } else { Check(folder, account); Sale now = (Read(folder) ?? new Notes()).Sales.FindLast(delegate(Sale x) { return x.Asset == s.Asset && x.Time == s.Time; }); if (now == null || now.State == "doubt" || now.State == "asking") { last = Lang.T("A Steam parou de responder, então parei. Nada vai duas vezes."); break; } if (now.State == "live") up++; else if (now.State == "phone") phone++; else { no++; last = now.Why; } } }
            if (phone > 0 && folder != null) Edit(folder, delegate(Notes n) { n.Phone += phone; }); List<string> say = new List<string>(); if (up > 0) say.Add(up == 1 ? Lang.T("1 item à venda") : up + Lang.T(" itens à venda")); if (phone > 0) say.Add(phone == 1 ? Lang.T("1 espera o seu sim no aplicativo da Steam") : phone + Lang.T(" esperam o seu sim no aplicativo da Steam")); if (no > 0) say.Add(no == 1 ? Lang.T("1 não foi") : no + Lang.T(" não foram")); return (say.Count == 0 ? Lang.T("Nada foi anunciado") : Talk.Upper(string.Join(", ", say.ToArray()))) + "." + (last == null ? "" : " " + last);
        }
        /// Takes an offer away. True when Steam says that it is gone.
        /// The rule does not put it up again by itself for a month: the thing comes back with another number, and would look new.
        internal static bool Off(string folder, string listing, string key) { object d = Ai.Get(Fare.Tree(Fare.Do("CancelSellListing", listing)), "data"); if (Num(d) != 1) return false; Edit(folder, delegate(Notes n) { foreach (Sale s in n.Sales) if (s.Listing == listing) s.State = "off"; Hold(n, key); }); return true; }
        internal static string OffAll(string folder, string account, List<Offer> l, Func<bool> stop, Action<int> step) { int n = 0; for (int i = 0; i < l.Count; i++) { if (stop != null && stop()) break; if (step != null) step(i); try { if (Off(folder, l[i].Listing, l[i].Key)) n++; } catch (SteamNo e) { if (e.Kind != "lost" && e.Kind != "no") throw; List<Offer> up = Check(folder, account); string id = l[i].Listing; if (!up.Exists(delegate(Offer o) { return o.Listing == id; })) { string key = l[i].Key; Edit(folder, delegate(Notes x) { Hold(x, key); }); n++; } } } Notes now = Read(folder); string rest = n > 0 && now != null && now.Live(account) ? " " + Lang.T("A regra não anuncia de novo por 30 dias.") : ""; return (n == 1 ? Lang.T("Tirei 1 anúncio. O item volta ao inventário.") : Lang.T("Tirei ") + n + Lang.T(" de ") + l.Count + Lang.T(" anúncios. Os itens voltam ao inventário.")) + rest; }
        /// The new price of an offer that stopped: by the same rule, never above what it is, never under the floor. null: it stays as it is.
        internal static Pick Down(Sale s, Quote q, Toll c, Rule_ r, int coin) { if (s.Coin != coin || r.Never.Contains(s.Key)) return null; Pick p = Price(new Loot { App = s.App, Hash = s.Key.Substring(s.Key.IndexOf('|') + 1), Sells = true }, q, c, r, coin); return p.Why != null || p.Get >= s.Get ? null : p; }

        /// One look at a price, kept for some hours.
        internal static Quote Quoted(string folder, Loot t, DateTime now) { Notes n = Read(folder); Quote q = n == null ? null : n.Quotes.Find(delegate(Quote x) { return x.Key == t.Key; }); double old = q == null ? 99 : (now - Store.Time(q.Time)).TotalHours; if (old >= 0 && old < 3) return q; q = Look(t.App, t.Hash, now); Edit(folder, delegate(Notes x) { x.Quotes.RemoveAll(delegate(Quote y) { return y.Key == q.Key || (now - Store.Time(y.Time)).TotalHours > 48; }); x.Quotes.Add(q); }); return q; }
        /// The whole load the rule would offer now, with the price of each one. most: how many may go today.
        internal static List<Pick> Plan(string folder, List<Loot> all, Rule_ r, Purse_ w, int most, Func<bool> stop, Action<int, int> step, bool self = false)
        {
            Notes n = Read(folder); if (n == null) throw new SteamNo("lost", Unread_); List<Loot> l = Choose(all, r, n, self); List<Pick> go = new List<Pick>(); int good = 0, asked = 0; HashSet<string> seen = new HashSet<string>(); foreach (Loot t in l) { if (good >= most || asked >= most * 3 + 10) break; if (stop != null && stop()) return null; if (seen.Add(t.Key)) { asked++; if (step != null) step(good, Math.Min(most, l.Count)); } Pick p = Price(t, Quoted(folder, t, Now()), w.Of(t.App), r, w.Coin); go.Add(p); if (p.Why == null) good++; } return go;
        }
        internal static List<Loot> Shelf(string account, Rule_ r, Func<bool> stop, List<string> shut = null) { List<Loot> l = Stash.Things(account, "753", "6", Fare.Read); if (r == null || r.Kinds.Contains("game")) foreach (string[] s in Stash.Shelves(Fare.Read("profiles/" + account + "/inventory/"))) { if (s[0] == "753" || stop != null && stop()) continue; if (r != null && r.Games.Count > 0 && !r.Games.Contains(s[0])) continue; List<Loot> of; try { of = Stash.Things(account, s[0], s[1], Fare.Read); } catch (SteamNo e) { if (e.Kind != "closed" && e.Kind != "no") throw; if (shut != null && !shut.Contains(s[2])) shut.Add(s[2]); continue; } /* one game that she does not show does not close the market */ foreach (Loot t in of) { t.Game = s[2]; l.Add(t); } } return l; }

        /// The rule walking by itself, with nobody there. It goes only after the first load was approved, once every two hours, inside what the person set. null: there was nothing to do.
        internal static string Walk(string folder, Func<bool> stop)
        {
            DateTime now = Now(); Notes n = Read(folder); string me = Fare.Account; if (n == null || !n.Live(me) || Fare.Rest > DateTime.Now || stop()) return null; Func<bool> ends = stop; stop = delegate { if (ends()) return true; Notes x = Read(folder); return x == null || !x.Live(me); }; /* "stop selling" counts at once, and so does a rule that changed */ bool turn = false; if (!Edit(folder, delegate(Notes x) { DateTime last = Store.Time(x.Turn); turn = last > now.AddMinutes(1) || (now - last).TotalHours >= 2; if (turn) x.Turn = Store.Stamp(now); }) || !turn) return null; /* two programs open: only one walks */ string say; try
            {
                List<Offer> up = Check(folder, me); now = Now(); n = Read(folder); if (n == null || stop()) return null; if (n.Sales.Exists(delegate(Sale s) { return (s.Account == null || s.Account == me) && (s.State == "doubt" || s.State == "asking"); })) say = Lang.T("Há um pedido sem resposta. Confiro de novo na próxima volta."); else
                {
                    Purse_ w = Purse(); int cheaper = 0; if (n.Rule.Stale > 0) foreach (Sale s in n.Sales) { DateTime from = Store.Time(s.Cheaper ?? s.Time); if (!s.Self || s.State != "live" || s.Listing == null || (now - from).TotalDays < n.Rule.Stale || cheaper >= 20 || stop()) continue; Loot t = new Loot { App = s.App, Hash = s.Key.Substring(s.Key.IndexOf('|') + 1) }; Pick p = Down(s, Quoted(folder, t, now), w.Of(s.App), n.Rule, w.Coin); string id = s.Listing; Offer on = up.Find(delegate(Offer o) { return o.Listing == id; }); int coin; Edit(folder, delegate(Notes x) { Sale y = x.Sales.Find(delegate(Sale z) { return z.Listing == id; }); if (y != null) y.Cheaper = Store.Stamp(now); }); if (p == null || on == null || !int.TryParse(on.Coin, out coin)) continue; object d; try { d = Ai.Get(Fare.Tree(Fare.Do("UpdateSellListingPrice", id, p.Get, coin)), "data"); } catch (SteamNo e) { if (e.Kind == "lost" || e.Kind == "no") continue; throw; } if (Num(Ai.Get(d, "eResult")) == 1 && Num(Ai.Get(d, "eUpdateResult")) == 1) { cheaper++; if (!Ai.Yes(d, "bRequiresConfirmation")) Edit(folder, delegate(Notes x) { Sale y = x.Sales.Find(delegate(Sale z) { return z.Listing == id; }); if (y != null) { y.Get = p.Get; y.Pay = p.Pay; } }); } }
                    int most = Math.Max(0, n.Rule.Day - Today(n, now)); List<Pick> l = most == 0 || stop() ? new List<Pick>() : Plan(folder, Shelf(me, n.Rule, stop), n.Rule, w, most, stop, null, true); if (l == null) return null; l.RemoveAll(delegate(Pick p) { return p.Why != null; }); say = l.Count == 0 ? most == 0 ? Lang.T("O limite de hoje já foi.") : Lang.T("Nada novo para vender dentro da regra.") : Load(folder, me, l, w.Coin, true, stop, null); if (cheaper > 0) say += " " + (cheaper == 1 ? Lang.T("Baixei o preço de 1 anúncio parado.") : Lang.T("Baixei o preço de ") + cheaper + Lang.T(" anúncios parados."));
                }
            }
            catch (SteamNo e) { say = e.Message; } Edit(folder, delegate(Notes x) { x.Said = Store.Stamp(now) + "|" + say; }); return say;
        }
        /// What the person approved: this load, and the rule from now on.
        /// never: what they took out of it, which the rule must not sell later by itself.
        /// sign: the rule that was on the screen. When it is another one now, changed from another window, nothing is approved.
        internal static bool First(string folder, string account, string sign, List<string> left) { return Edit(folder, delegate(Notes n) { n.Tried = sign; n.TriedAt = Store.Stamp(Now()); n.Left = left; }); }
        /// The rule may only be left working after a load of that same rule, seen and sent by the person, had a sale that Steam accepted.
        internal static bool Proven(Notes n, string account) { return account != null && n.Tried != null && n.Tried == n.Rule.Sign && n.Sales.Exists(delegate(Sale s) { return !s.Self && s.Account == account && (s.State == "live" || s.State == "done") && Store.Time(s.Time) >= Store.Time(n.TriedAt); }); }
        /// The only way of leaving the rule by itself: a first load that went well, and the person having read what the agreement of Steam says.
        internal static bool Alone(string folder, string account, bool warned) { Notes n = warned ? Read(folder) : null; return n != null && Proven(n, account) && Approve(folder, account, n.Left ?? new List<string>(), n.Tried); }
        internal static string Risk_ { get { return Lang.T("O contrato da Steam é contra programas que vendem sozinhos no mercado. Ela pode limitar ou bloquear a sua conta por isso. A decisão é sua."); } }
        internal static bool Approve(string folder, string account, List<string> never, string sign = null) { bool same = false; return Edit(folder, delegate(Notes n) { same = sign == null || n.Rule.Sign == sign; if (!same) return; n.Held.Clear(); foreach (string k in never) if (!n.Rule.Never.Contains(k)) n.Rule.Never.Add(k); n.Rule.Approved = n.Rule.Sign; n.Rule.On = true; n.Account = account; n.Turn = Store.Stamp(Now()); }) && same; }

        // ---- what has no way back: only the one that was asked for, once
        internal static string Craft(string account, Crest b) { object d = Fare.Tree(Once_("profiles/" + account + "/ajaxcraftbadge/", new Dictionary<string, string> { { "appid", b.App }, { "series", "1" }, { "border_color", b.Foil ? "1" : "0" }, { "levels", "1" } })); return Fine(d) ? Lang.T("Insígnia feita: ") + b.Name + "." : Lang.T("A Steam não fez a insígnia. Veja na página dela."); }
        internal static string Unpack(string account, Loot t) { object d = Fare.Tree(Once_("profiles/" + account + "/ajaxunpackbooster/", new Dictionary<string, string> { { "appid", t.Maker }, { "communityitemid", t.Asset } })); if (!Fine(d)) return Lang.T("A Steam não abriu o pacote. Veja no seu inventário."); List<string> l = new List<string>(); foreach (object x in Ai.List(Ai.Get(d, "rgItems"))) { string n = Folio.Words(Ai.Str(x, "name"), 60); if (n != "") l.Add(n); } return l.Count == 0 ? Lang.T("Pacote aberto.") : Lang.T("Saíram do pacote: ") + Talk.List(l) + "."; }
        /// How many gems Steam gives for it. 0 when it cannot be turned.
        internal static int Worth(string account, Loot t) { return (int)Num(Ai.Get(Fare.Tree(Fare.Read("profiles/" + account + "/ajaxgetgoovalue/?sessionid=" + Session + "&appid=" + t.Maker + "&assetid=" + t.Asset + "&contextid=" + t.Context)), "goo_value")); }
        static string Session { get { Fare.Bit b = Fare.Box.Now.Bits.Find(delegate(Fare.Bit x) { return x.Name == "sessionid"; }); return b == null ? "" : Uri.EscapeDataString(b.Value); } }
        internal static string Grind(string account, Loot t, int worth) { object d = Fare.Tree(Once_("profiles/" + account + "/ajaxgrindintogoo/", new Dictionary<string, string> { { "appid", t.Maker }, { "assetid", t.Asset }, { "contextid", t.Context }, { "goo_value_expected", worth.ToString(CultureInfo.InvariantCulture) } })); return Fine(d) ? t.Name + Lang.T(" virou ") + worth + Lang.T(" gemas.") : Lang.T("A Steam não trocou por gemas. Nada foi feito."); }
        static bool Fine(object d) { object o = Ai.Get(d, "success"); return o is bool ? (bool)o : Num(o) == 1; }
        static string Once_(string path, Dictionary<string, string> with) { try { return Fare.Send(path, with); } catch (SteamNo e) { if (e.Kind == "lost") throw new SteamNo("lost", Lang.T("A Steam não respondeu. Veja no seu inventário se foi feito antes de pedir de novo.")); throw; } }
    }
}
