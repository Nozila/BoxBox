using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The wish list of GOG, which answers for whoever left it public: the name of the person there goes, nothing else, and nobody signs in. The one of Epic only opens with the account signed in, so it is not here.
    static class GogList
    {
        internal const string Name = "desejos-gog.json"; const int Pages = 4; static readonly object gate = new object();
        public static Wishes Read(string folder) { lock (gate) { try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) { Wishes w = Ai.Js().Deserialize<Wishes>(Store.Text(f)); if (w != null && Who(w.Account) != null) { w.List = w.List ?? new List<Wishes.One>(); w.List.RemoveAll(delegate(Wishes.One x) { return x == null || string.IsNullOrEmpty(x.Name) || !Safe(x.Link); }); return w; } } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new Wishes(); } }
        public static void Forget(string folder) { lock (gate) try { File.Delete(Path.Combine(folder, Name)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// The name, out of what was typed or of the address of the profile. null when it cannot be one.
        internal static string Who(string typed) { string s = (typed ?? "").Trim(); Match m = Regex.Match(s, @"^(?:https?://)?(?:www\.)?gog\.com/(?:[a-z]{2}/)?u/([^/?#\s]+)", RegexOptions.IgnoreCase); if (m.Success) try { s = Uri.UnescapeDataString(m.Groups[1].Value); } catch (UriFormatException) { return null; } return Regex.IsMatch(s, @"^[\p{L}\p{Nd}._\-]{2,60}$") ? s : null; }
        static bool Safe(string link) { return Regex.IsMatch(link ?? "", @"^/[a-z]{2}/game/[a-z0-9_]{1,120}$"); }
        /// The page of a game, or null.
        internal static string Page(Wishes.One o) { return Safe(o.Link) ? "https://www.gog.com" + o.Link : null; }
        static string Money(object price, string amount) { decimal v; string s = Ai.Str(price, "symbol"); return decimal.TryParse(Ai.Str(price, amount), NumberStyles.Number, CultureInfo.InvariantCulture, out v) ? (s == "" ? Ai.Str(price, "currency") : s) + " " + v.ToString("0.00", Lang.Culture) : null; }
        static bool Yes(object o, string k) { object v = Ai.Get(o, k); return v is bool && (bool)v; }
        /// One page of the list. pages: how many there are.
        internal static List<Wishes.One> Parse(string json, DateTime now, out int pages)
        {
            pages = 0; List<Wishes.One> l = new List<Wishes.One>(); object d; try { d = Ai.Js().DeserializeObject(json); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } if (Ai.Get(d, "products") == null) return null; int.TryParse(Convert.ToString(Ai.Get(d, "totalPages"), CultureInfo.InvariantCulture), out pages);
            foreach (object x in Ai.List(Ai.Get(d, "products")))
            {
                string name = Library.Clean(Ai.Str(x, "title")), link = Ai.Str(x, "url"); if (name == "" || !Safe(link)) continue; object p = Ai.Get(x, "price"); Wishes.One o = new Wishes.One { App = Convert.ToString(Ai.Get(x, "id"), CultureInfo.InvariantCulture), Name = name.Length > 90 ? name.Substring(0, 90) : name, Link = link, Rank = l.Count + 1 }; o.Free = Yes(p, "isFree");
                if (p != null && !o.Free && Yes(x, "isPriceVisible")) { o.Price = Money(p, "finalAmount"); o.Before = Money(p, "baseAmount"); int cut; if (Yes(p, "isDiscounted") && int.TryParse(Convert.ToString(Ai.Get(p, "discountPercentage"), CultureInfo.InvariantCulture), out cut)) o.Cut = Math.Max(0, Math.Min(100, cut)); }
                long at; if (Yes(x, "isComingSoon") && long.TryParse(Convert.ToString(Ai.Get(x, "releaseDate"), CultureInfo.InvariantCulture), out at) && at > 0 && at < 4102444800L) { DateTime t = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(at).ToLocalTime(); if (t > now) o.Out = Store.Stamp(t); } l.Add(o);
            }
            return l;
        }
        /// null, and why, when it did not work.
        public static Wishes Fresh(string folder, string typed, Func<string, string> ask, DateTime now, out string why)
        {
            why = null; string who = Who(typed); if (who == null) { why = Lang.T("Escreva o seu nome na GOG, como aparece no endereço do perfil."); return null; } string html; try { html = ask("https://www.gog.com/u/" + Uri.EscapeDataString(who) + "/wishlist"); } catch (InvalidOperationException) { why = Lang.T("A GOG não mostrou essa lista. Confira o nome e veja se a lista está aberta para todos na Privacidade da GOG."); return null; }
            Match m = Regex.Match(html ?? "", @"gog-user=""(\d{5,25})"""); if (!m.Success) { why = Lang.T("A GOG não mostrou essa lista. Confira o nome e veja se a lista está aberta para todos na Privacidade da GOG."); return null; } List<Wishes.One> all = new List<Wishes.One>(); int pages = 1; try
            {
                for (int i = 1; i <= Math.Min(pages, Pages); i++) { int n; List<Wishes.One> l = Parse(ask("https://embed.gog.com/public_wishlist/" + m.Groups[1].Value + "/search?hiddenFlag=0&mediaType=0&page=" + i + "&sortBy=date_added"), now, out n); if (l == null) { why = Lang.T("A GOG respondeu de um jeito que não entendi."); return null; } if (i == 1) pages = n; all.AddRange(l); }
            }
            catch (InvalidOperationException) { why = Lang.T("A GOG não respondeu. A lista pode estar fechada para quem não é seu amigo."); return null; }
            for (int i = 0; i < all.Count; i++) all[i].Rank = i + 1; Wishes.Sort(all); Wishes w = new Wishes { Account = who, Time = Store.Stamp(now), List = all }; lock (gate) if (folder != null) Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(w)); return w;
        }
    }

    /// The window: that list, in the page of the free games, under the one of Steam.
    sealed partial class Ui
    {
        Wishes gogWish; bool gogAsking, gogAll; string gogNote, gogTyped = "";
        string GogKey { get { return "|" + gogAsking + gogAll + gogNote + (gogWish == null ? "" : gogWish.Time + gogWish.List.Count); } }
        void GogAsk_(string who) { if (example || gogAsking) return; gogAsking = true; gogNote = null; string at = Folder; ThreadPool.QueueUserWorkItem(delegate { string why = null; Wishes w = null; try { w = GogList.Fresh(at, who, Gifts.Ask, DateTime.Now, out why); } catch (Exception e) { why = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { gogAsking = false; if (w != null) gogWish = w; gogNote = why; shownGifts = null; if (page == "free") Gifts_(); })); }); }
        /// Nobody outside the account can ask for this list: what is known of the store without a password has no wish list in it. So the page of Epic itself is opened, where the person is already signed in.
        internal const string EpicList = "https://store.epicgames.com/wishlist";
        void GogWishes_(StackPanel to)
        {
            DateTime now = Moment_; if (gogWish == null) gogWish = example ? new Wishes { Account = "ana", Time = Store.Stamp(now.AddHours(-1)), List = new List<Wishes.One> { new Wishes.One { App = "1", Name = "Rio Torto", Link = "/en/game/rio_torto", Price = "R$ 12,49", Before = "R$ 49,99", Cut = 75 }, new Wishes.One { App = "2", Name = "Farol de Papel", Link = "/en/game/farol_de_papel", Price = "R$ 37,90", Before = "R$ 37,90" } } } : GogList.Read(Folder);
            if (!example && !gogAsking && gogNote == null && gogWish.Old(now) && Alone_("desejos-gog", 1)) GogAsk_(gogWish.Account); int cut = gogWish.List.FindAll(delegate(Wishes.One o) { return o.Cut > 0; }).Count; Part_(to, Lang.T("Lista de desejos da GOG"), gogWish.Account == null ? null : gogWish.List.Count == 0 ? gogWish.Account : gogWish.Account + ", " + (cut == 0 ? Lang.T("nada com desconto") : cut + Lang.T(" com desconto")), delegate(StackPanel s)
            {
                if (gogWish.Account == null)
                {
                    TextBlock t = Small(Lang.T("Escreva o seu nome na GOG. Vai só ele, sem senha, e funciona se a lista estiver aberta para todos.")); t.LineHeight = 19; t.Margin = new Thickness(0, 4, 0, 10); s.Children.Add(t); DockPanel d = new DockPanel(); d.MaxWidth = 420; d.HorizontalAlignment = HorizontalAlignment.Left; TextBox who = new TextBox(); who.Width = 240; who.MaxLength = 120; who.Text = gogTyped; AutomationProperties.SetName(who, Lang.T("Seu nome na GOG")); who.TextChanged += delegate { gogTyped = who.Text; }; who.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; GogAsk_(gogTyped); shownGifts = null; Gifts_(); } };
                    Button go = Act(Lang.T("Ver a lista"), delegate { GogAsk_(gogTyped); shownGifts = null; Gifts_(); }); go.IsEnabled = !gogAsking; go.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go); d.Children.Add(who); s.Children.Add(d);
                }
                else if (gogWish.List.Count == 0 && !gogAsking && gogNote == null) s.Children.Add(Nothing("\uE734", Lang.T("A lista desta conta está vazia"), Lang.T("Coloque um jogo na lista de desejos da GOG e ele aparece aqui com o preço.")));
                int show = gogAll ? gogWish.List.Count : Math.Min(6, gogWish.List.Count); for (int i = 0; i < show; i++) { if (i > 0) s.Children.Add(Rule()); s.Children.Add(Wished(gogWish.List[i], now)); }
                if (gogNote != null) { TextBlock n = Small(gogNote); n.LineHeight = 19; n.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetLiveSetting(n, AutomationLiveSetting.Polite); s.Children.Add(n); }
                WrapPanel row = new WrapPanel(); row.Margin = new Thickness(0, 12, 0, 0); if (gogAsking) row.Children.Add(Small(Lang.T("Perguntando à GOG."))); else { if (gogWish.List.Count > 6) row.Children.Add(Chip(gogAll ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + gogWish.List.Count, delegate { gogAll = !gogAll; shownGifts = null; Gifts_(); })); if (gogWish.Account != null) { if (gogNote != null) row.Children.Add(Chip(Lang.T("Tentar de novo"), delegate { GogAsk_(gogWish.Account); shownGifts = null; Gifts_(); })); row.Children.Add(Chip(Lang.T("Parar de mostrar"), delegate { if (example) return; GogList.Forget(Folder); gogWish = null; gogNote = null; shownGifts = null; Gifts_(); })); } } if (row.Children.Count > 0) s.Children.Add(row);
                TextBlock epic = Small(Lang.T("A da Epic fica de fora: ela só abre com a sua conta conectada, e o Box Box não pede a sua senha.") + " " + Lang.T("No navegador, onde você já entrou, ela mostra os preços e os descontos.")); epic.LineHeight = 19; epic.Margin = new Thickness(0, 10, 0, 6); s.Children.Add(epic); Button see = Chip(Lang.T("Abrir a da Epic no navegador"), delegate { if (example) return; try { using (System.Diagnostics.Process.Start(EpicList)) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu o navegador.")); } }); see.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(see);
            });
        }
    }
}
