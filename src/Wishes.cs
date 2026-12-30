using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The wish list of Steam and what each game costs now. Only looking: nothing is bought, added or taken from here, and nobody signs in. Steam
    /// answers for lists that are public, so the number of the account goes, and only after the person asks for that list.
    public sealed class Wishes
    {
        public sealed class One { public string App { get; set; } public string Name { get; set; } public string Price { get; set; } public string Before { get; set; } public int Cut { get; set; } public string Ends { get; set; } public string Out { get; set; } public bool Free { get; set; } public string Link { get; set; } /* only for GOG: where its page is */ public int Rank { get; set; } }
        public const string Name = "desejos.json"; public string Account { get; set; } public string Time { get; set; } public List<One> List { get; set; } public Wishes() { List = new List<One>(); }
        static readonly object gate = new object(); const int Most = 400;
        public static Wishes Read(string folder) { lock (gate) { try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) { Wishes w = Ai.Js().Deserialize<Wishes>(Store.Text(f)); if (w != null) { w.List = w.List ?? new List<One>(); w.List.RemoveAll(delegate(One x) { return x == null || !Good(x.App) || string.IsNullOrEmpty(x.Name); }); return w; } } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new Wishes(); } }
        static void Save(string folder, Wishes w) { lock (gate) if (folder != null) Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(w)); }
        public static void Forget(string folder) { lock (gate) try { File.Delete(Path.Combine(folder, Name)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        static bool Good(string app) { return Regex.IsMatch(app ?? "", @"^\d{1,10}$"); } internal bool Old(DateTime now) { DateTime t = Store.Time(Time); return Account != null && (t == DateTime.MinValue || t > now || (now - t).TotalHours >= 1); }
        static object Tree(string json) { try { return Ai.Get(Ai.Js().DeserializeObject(json), "response"); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        static long N(object o) { long n; return long.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0; }
        static DateTime T(object o) { long n = N(o); return n <= 0 || n > 4102444800L ? DateTime.MinValue : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(n).ToLocalTime(); }
        internal static List<One> Wanted(string json) { List<One> l = new List<One>(); foreach (object x in Ai.List(Ai.Get(Tree(json), "items"))) { string app = Convert.ToString(Ai.Get(x, "appid"), CultureInfo.InvariantCulture); if (Good(app) && l.Count < Most && !l.Exists(delegate(One y) { return y.App == app; })) l.Add(new One { App = app, Rank = (int)Math.Min(100000, N(Ai.Get(x, "priority"))) }); } return l; }
        /// Fills the name and the price of the ones that came in the answer. The others keep what they had.
        internal static int Priced(string json, List<One> l)
        {
            int n = 0; foreach (object x in Ai.List(Ai.Get(Tree(json), "store_items")))
            {
                string app = Convert.ToString(Ai.Get(x, "appid"), CultureInfo.InvariantCulture), name = Library.Clean(Ai.Str(x, "name")); One o = l.Find(delegate(One y) { return y.App == app; }); if (o == null || name == "") continue; object p = Ai.Get(x, "best_purchase_option"), r = Ai.Get(x, "release"); o.Name = name.Length > 90 ? name.Substring(0, 90) : name; o.Free = Ai.Get(x, "is_free") is bool && (bool)Ai.Get(x, "is_free"); o.Price = p == null ? null : Ai.Str(p, "formatted_final_price"); o.Before = p == null ? null : Ai.Str(p, "formatted_original_price"); o.Cut = (int)Math.Max(0, Math.Min(100, N(Ai.Get(p, "discount_pct")))); o.Ends = null; foreach (object d in Ai.List(Ai.Get(p, "active_discounts"))) { DateTime t = T(Ai.Get(d, "discount_end_date")); if (t > DateTime.MinValue) o.Ends = Store.Stamp(t); }
                DateTime from = T(Ai.Get(r, "steam_release_date")); o.Out = from > DateTime.Now ? Store.Stamp(from) : null; n++;
            } return n;
        }
        internal static string Prices(List<string> apps) { StringBuilder s = new StringBuilder(); foreach (string a in apps) if (Good(a)) s.Append(s.Length == 0 ? "" : ",").Append("{\"appid\":").Append(a).Append('}'); return "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString("{\"ids\":[" + s + "],\"context\":{\"language\":\"" + Folio.Speech + "\",\"country_code\":\"" + Folio.Land.ToUpperInvariant() + "\"},\"data_request\":{\"include_release\":true}}"); }
        /// null, and why, when it did not work. account: the long number Steam gives to each person.
        public static Wishes Fresh(string folder, string account, Func<string, string> ask, DateTime now, out string why)
        {
            why = null; if (!Regex.IsMatch(account ?? "", @"^7656\d{13}$")) { why = Lang.T("Não achei essa conta."); return null; } try
            {
                List<One> l = Wanted(ask("https://api.steampowered.com/IWishlistService/GetWishlist/v1/?steamid=" + account)); if (l.Count == 0) { why = Lang.T("A Steam não mostrou nenhum jogo. A lista está vazia ou o perfil é privado. Em Privacidade, na Steam, os detalhes dos jogos precisam estar públicos."); return null; } int got = 0; for (int i = 0; i < l.Count; i += 50) got += Priced(ask(Prices(l.GetRange(i, Math.Min(50, l.Count - i)).ConvertAll<string>(delegate(One o) { return o.App; }))), l); if (got == 0) { why = Lang.T("A Steam não respondeu. Veja a internet e tente de novo."); return null; }
                l.RemoveAll(delegate(One o) { return o.Name == null; }); Sort(l); Wishes w = new Wishes { Account = account, Time = Store.Stamp(now), List = l }; Save(folder, w); return w;
            }
            catch (InvalidOperationException) { why = Lang.T("A Steam não respondeu. Veja a internet e tente de novo."); return null; }
        }
        /// The bigger discount first, then the order the person gave them.
        internal static void Sort(List<One> l) { l.Sort(delegate(One a, One b) { int c = b.Cut.CompareTo(a.Cut); return c != 0 ? c : (a.Rank == 0 ? int.MaxValue : a.Rank).CompareTo(b.Rank == 0 ? int.MaxValue : b.Rank); }); }
        /// "R$ 18,49, 75% a menos que R$ 73,99, até 2 de janeiro".
        internal static string Say(One o, DateTime now) { DateTime t = Store.Time(o.Ends), from = Store.Time(o.Out); return from > now ? Lang.T("Sai em ") + from.ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture) : o.Free ? Lang.T("Gratuito") : string.IsNullOrEmpty(o.Price) ? Lang.T("Sem preço na loja") : o.Price + (o.Cut > 0 ? ", " + o.Cut + Lang.T("% a menos que ") + o.Before + (t > now ? Lang.T(", até ", "until") + t.ToString(Lang.F("d 'de' MMMM"), Lang.Culture) : "") : ""); }

        /// The price of one game by its name. The search of the store is only believed when the name is really the one that was said.
        internal static One Find(string json, string name)
        {
            object d; try { d = Ai.Js().DeserializeObject(json); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } string want = Bare(name); One best = null; int score = 0; foreach (object x in Ai.List(Ai.Get(d, "items"))) { string n = Library.Clean(Ai.Str(x, "name")), app = Convert.ToString(Ai.Get(x, "id"), CultureInfo.InvariantCulture), b = Bare(n); if (n == "" || !Good(app)) continue; int s = b == want ? 3 : b.StartsWith(want + " ") ? 2 : (" " + b + " ").Contains(" " + want + " ") ? 1 : 0; if (s <= score) continue; best = new One { App = app, Name = n }; score = s; } return best;
        }
        static string Bare(string s) { return Regex.Replace(Regex.Replace(Talk.Plain(s ?? ""), "[^a-z0-9]+", " "), " +", " ").Trim(); }
        public static string Cost(string name, Func<string, string> ask, DateTime now)
        {
            try { One o = Find(ask("https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(name) + "&cc=" + Folio.Land + "&l=" + Speech_), name); if (o == null) return Lang.T("Não achei esse jogo na Steam: ") + name + "."; List<One> l = new List<One> { o }; return Priced(ask(Prices(new List<string> { o.App })), l) == 0 ? Lang.T("A Steam não respondeu. Veja a internet e tente de novo.") : o.Name + Lang.T(", na Steam: ") + Say(o, now) + "."; } catch (InvalidOperationException) { return Lang.T("A Steam não respondeu. Veja a internet e tente de novo."); }
        }
        static string Speech_ { get { return Folio.Speech; } }
    }

    /// The wish list, in the page of the free games.
    sealed partial class Ui
    {
        Wishes wishes; List<string[]> wishWho; bool wishing, everyWish; string wishNote;
        string WishKey { get { return "|" + wishing + everyWish + wishNote + (wishes == null ? "" : wishes.Time + wishes.List.Count); } }
        void Wish_(string account) { if (example || wishing) return; wishing = true; wishNote = null; string at = Folder; ThreadPool.QueueUserWorkItem(delegate { string why = null; Wishes w = null; try { w = Wishes.Fresh(at, account, Gifts.Ask, DateTime.Now, out why); } catch (Exception e) { why = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { wishing = false; if (w != null) wishes = w; wishNote = why; shownGifts = null; if (page == "free") Gifts_(); })); }); }
        void Wishes_(StackPanel to)
        {
            DateTime now = Moment_; if (wishes == null) wishes = example ? new Wishes { Account = "76561197960265729", Time = Store.Stamp(now.AddHours(-1)), List = new List<Wishes.One> { new Wishes.One { App = "9999991", Name = "Lua Torta", Price = "R$ 18,49", Before = "R$ 73,99", Cut = 75, Ends = Store.Stamp(now.AddDays(4)) }, new Wishes.One { App = "9999992", Name = "Mar de Vidro", Price = "R$ 59,90", Before = "R$ 59,90" }, new Wishes.One { App = "9999993", Name = "Trem das Onze Luas", Out = Store.Stamp(now.AddDays(60)) } } } : Wishes.Read(Folder); if (wishWho == null) wishWho = example ? new List<string[]> { new string[] { "Ana (ana.a.jardineira@example.com)", "ana", "76561197960265729" }, new string[] { "Ana (ana.b@example.com)", "ana2", "76561197960265730" } } : Depot.Accounts(); if (wishWho.Count == 0 && wishes.Account == null) return;
            if (!example && !wishing && wishNote == null) { if (wishes.Old(now)) Wish_(wishes.Account); else if (wishes.Account == null && wishWho.Count == 1 && Unasked.Get(Folder, "desejos").Data != "nao" && Alone_("desejos", 24)) Wish_(wishWho[0][2]); /* one account only: there is nothing to choose */ } string[] me = wishWho.Find(delegate(string[] w) { return w[2] == wishes.Account; }); int cut = wishes.List.FindAll(delegate(Wishes.One o) { return o.Cut > 0; }).Count; Part_(to, Lang.T("Lista de desejos da Steam"), wishes.Account == null ? null : wishes.List.Count == 0 ? (me == null ? null : me[0]) : (me == null ? "" : me[0] + ", ") + (cut == 0 ? me == null ? Up_(Lang.T("nada com desconto")) : Lang.T("nada com desconto") : cut + Lang.T(" com desconto")), delegate(StackPanel s)
            {
                if (wishes.Account == null) { TextBlock t = Small(Lang.T("Mostro o preço e o desconto de cada jogo dela. Vai para a Steam só o número da conta, sem senha, e funciona se os detalhes dos jogos do seu perfil forem públicos.")); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(t); }
                if (wishes.Account != null && wishes.List.Count == 0 && !wishing && wishNote == null) s.Children.Add(Nothing("\uE734", Lang.T("A lista desta conta está vazia"), Lang.T("Coloque um jogo na lista de desejos da Steam e ele aparece aqui com o preço."))); int show = everyWish ? wishes.List.Count : Math.Min(8, wishes.List.Count); for (int i = 0; i < show; i++) { if (i > 0) s.Children.Add(Rule()); s.Children.Add(Wished(wishes.List[i], now)); }
                if (wishNote != null) { TextBlock n = Small(wishNote); n.LineHeight = 19; n.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetLiveSetting(n, AutomationLiveSetting.Polite); s.Children.Add(n); }
                WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, wishes.List.Count > 0 || wishNote != null ? 12 : 0, 0, 0); if (wishing) row.Children.Add(Small(Lang.T("Perguntando à Steam."))); else { if (wishes.List.Count > 8) row.Children.Add(Chip(everyWish ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + wishes.List.Count, delegate { everyWish = !everyWish; shownGifts = null; Gifts_(); })); foreach (string[] w in wishWho) { string id = w[2]; if (id != wishes.Account) row.Children.Add(Chip(Lang.T("Ver a de ") + w[0], delegate { Wish_(id); })); } if (wishes.Account != null) { if (wishNote != null) row.Children.Add(Chip(Lang.T("Tentar de novo"), delegate { Wish_(wishes.Account); })); row.Children.Add(Chip(Lang.T("Parar de mostrar"), delegate { if (example) return; Wishes.Forget(Folder); Unasked.Got(Folder, "desejos", "nao", DateTime.Now); wishes = null; wishNote = null; shownGifts = null; Gifts_(); })); } } s.Children.Add(row);
            });
        }
        FrameworkElement Wished(Wishes.One o, DateTime now)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 1, -10, 1); DockPanel d = new DockPanel(); if (o.Cut > 0) { TextBlock cut = Large_("\u2212" + o.Cut + "%", 20); cut.VerticalAlignment = VerticalAlignment.Center; cut.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(cut, Dock.Right); d.Children.Add(cut); } StackPanel s = new StackPanel(); TextBlock n = Label_(o.Name, 14); s.Children.Add(n); s.Children.Add(Small(Wishes.Say(o, now))); d.Children.Add(s); b.Content = d; b.ToolTip = Lang.T("Abrir a página na loja"); AutomationProperties.SetName(b, o.Name + ", " + Wishes.Say(o, now)); b.Click += delegate { string link = o.Link == null ? "https://store.steampowered.com/app/" + o.App + "/" : GogList.Page(o); if (!example && link != null && (o.Link != null || Gifts.Good(link))) try { System.Diagnostics.Process.Start(link); } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu o navegador.")); } }; return b;
        }
    }
}
