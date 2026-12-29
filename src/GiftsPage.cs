using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// Games to claim: what is free now in the big stores, what comes next, and the smaller ones.
    sealed partial class Ui
    {
        Gifts gifts; bool wanting, allGifts; string shownGifts; WrapPanel shopRow; readonly Dictionary<string, ImageSource> covers = new Dictionary<string, ImageSource>(); readonly HashSet<string> asked = new HashSet<string>();
        void Seek(bool now)
        {
            if (example || wanting || !now && !gifts.Old(DateTime.Now)) return; wanting = true; string at = Folder; ThreadPool.QueueUserWorkItem(delegate { Gifts g = null; try { g = Gifts.Fresh(at, DateTime.Now); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { wanting = false; if (g != null) gifts = g; shownGifts = null; if (page == "free") Gifts_(); })); });
        }
        /// The picture arrives later and fades in. Asked once each time the window is open.
        void Cover(string url, Border to)
        {
            ImageSource s; if (url == null) return; if (covers.TryGetValue(url, out s)) { if (s != null) to.Background = Filled(s); return; } if (example || !asked.Add(url)) return; ThreadPool.QueueUserWorkItem(delegate { ImageSource got = null; byte[] b = Gifts.Image(url); if (b != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 480; i.StreamSource = new MemoryStream(b); i.EndInit(); i.Freeze(); got = i; } catch (Exception) { } /* a picture that does not open only costs the picture */ Window.Dispatcher.BeginInvoke(new Action(delegate { covers[url] = got; if (got == null || page != "free") return; shownGifts = null; Gifts_(); })); });
        }
        static ImageBrush Filled(ImageSource s) { ImageBrush b = new ImageBrush(s); b.Stretch = Stretch.UniformToFill; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); b.Freeze(); return b; }
        void Gifts_()
        {
            if (gifts == null) gifts = example ? SampleGifts() : Gifts.Read(Folder); Seek(false); DateTime now = Moment_; List<Freebie> all = gifts.Now(now); List<string> only = all.Count == 0 ? new List<string>() : gifts.Chosen; /* with nothing anywhere there is nothing to filter */ List<Freebie> l = Shops.Only(all, only), next = Shops.Only(gifts.Next(now), only), big = l.FindAll(delegate(Freebie g) { return g.Official; }), small = l.FindAll(delegate(Freebie g) { return !g.Official; });
            string key = wanting + "|" + allGifts + "|" + gifts.Time + now.ToString("ddHH") + gifts.Took.Count + "|" + string.Join(",", gifts.Silent.ToArray()) + covers.Count + WishKey + "|" + string.Join(",", only.ToArray()); foreach (Freebie g in all) key += g.Id; if (key == shownGifts) return; shownGifts = key; Comparison<Freebie> order = delegate(Freebie a, Freebie b) { int t = gifts.Took.Contains(a.Id).CompareTo(gifts.Took.Contains(b.Id)); return t != 0 ? t : string.CompareOrdinal(a.Until ?? "9", b.Until ?? "9"); }; big.Sort(order); small.Sort(order);
            DateTime when = Store.Time(gifts.Time); int left = all.FindAll(delegate(Freebie g) { return !gifts.Took.Contains(g.Id); }).Count; Say("FreeText", when == DateTime.MinValue ? wanting ? Lang.T("Perguntando às lojas o que está grátis agora.") : Lang.T("As lojas não responderam.") : (left == 0 ? Lang.T("Nada novo para resgatar.") : Count(left, Lang.T("jogo para resgatar"), Lang.T("jogos para resgatar")) + Lang.T(". O que você resgata na loja fica seu.")) + (wanting ? Lang.T(" Atualizando.") : Lang.T(" Visto ") + Clock.When(when, now) + "."));
            Button again = Get<Button>("FreeAgain"); again.IsEnabled = !wanting; again.Content = wanting ? Lang.T("Procurando") : Lang.T("Procurar de novo"); StackPanel to = Get<StackPanel>("FreePart"); to.Children.Clear();
            if (gifts.Silent.Count > 0 && !wanting) { List<string> who = gifts.Silent.ConvertAll<string>(delegate(string s) { return s == "GamerPower" ? Lang.T("a lista das outras lojas") : "a " + s; }); string names = who.Count == 1 ? who[0] : string.Join(", ", who.GetRange(0, who.Count - 1).ToArray()) + Lang.T(" e ") + who[who.Count - 1]; Part_(to, Lang.T("Resposta incompleta"), null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE783", Talk.Upper(names) + (who.Count == 1 ? Lang.T(" não respondeu") : Lang.T(" não responderam")), (gifts.List.Count == 0 ? Lang.T("Confira a internet e toque em Procurar de novo.") : Lang.T("O que aparece aqui delas é da última vez que responderam. Toque em Procurar de novo daqui a pouco.")))); }); }
            shopRow = null; if (all.Count > 0) ShopRow(to, all, only); List<string> gone = Shops.Gone(all, only); if (gone.Count > 0) Gone_(to, gone, l.Count == 0);
            if (when == DateTime.MinValue && all.Count == 0) { if (wanting) Part_(to, Lang.T("Epic Games e Steam"), null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE721", Lang.T("Procurando"), Lang.T("A resposta costuma chegar em poucos segundos."))); }); return; }
            UniformGrid cards = new UniformGrid(); cards.Columns = 3; cards.Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, -14, 0); foreach (Freebie g in big) cards.Children.Add(Offer(g, now)); foreach (Freebie g in next) cards.Children.Add(Offer(g, now)); if (cards.Children.Count > 0) to.Children.Add(cards);
            List<string> none = new List<string>(); foreach (string shop in new string[] { "Epic Games", "Steam" }) if (only.Count == 0 && !gifts.Silent.Contains(shop) && !big.Exists(delegate(Freebie g) { return g.Store == shop; })) none.Add(shop); if (none.Count == 0) cards.Margin = new Thickness(0, cards.Margin.Top, -14, -14); else { TextBlock t = Small((none.Count == 2 ? Lang.T("Epic Games e Steam não têm") : "A " + none[0] + Lang.T(" não tem")) + Lang.T(" nenhum jogo pago saindo de graça neste momento.")); t.Margin = new Thickness(4, cards.Children.Count == 0 ? 14 : 0, 0, 14); to.Children.Add(t); }
            Wishes_(to); if (small.Count == 0) return; int show = allGifts ? small.Count : Math.Min(8, small.Count); Part_(to, Lang.T("Outras promoções"), Count(small.Count, Lang.T("jogo"), Lang.T("jogos")), delegate(StackPanel s)
            {
                Grid two = new Grid(); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions[1].Width = new GridLength(28); two.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel a = new StackPanel(), b = new StackPanel(); Grid.SetColumn(b, 2); two.Children.Add(a); two.Children.Add(b); for (int i = 0; i < show; i++) { StackPanel side = i % 2 == 0 ? a : b; if (side.Children.Count > 0) side.Children.Add(Rule()); side.Children.Add(Minor(small[i], now)); } s.Children.Add(two);
                DockPanel foot = new DockPanel(); foot.Margin = new Thickness(0, 12, 0, 0); if (small.Count > 8) { Button more = Chip(allGifts ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + small.Count, delegate { allGifts = !allGifts; shownGifts = null; Gifts_(); }); more.Margin = new Thickness(0, 0, 14, 0); foot.Children.Add(more); } Button from = new Button(); from.Style = (Style)Window.Resources["Row"]; from.Content = Small(Lang.T("Lista pública do GamerPower. O botão abre a página da promoção, que leva à loja.")); from.HorizontalAlignment = HorizontalAlignment.Left; from.VerticalAlignment = VerticalAlignment.Center; from.ToolTip = Lang.T("Abrir gamerpower.com"); AutomationProperties.SetName(from, Lang.T("Abrir gamerpower.com")); from.Click += delegate { Open(Gifts.Credit); }; foot.Children.Add(from); s.Children.Add(foot);
            });
        }
        /// The stores that have something now, each with its drawing and how many games. More than one can be on.
        void ShopRow(StackPanel to, List<Freebie> all, List<string> only)
        {
            shopRow = new WrapPanel(); shopRow.Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, -7, -7); AutomationProperties.SetName(shopRow, Lang.T("Filtrar por loja")); shopRow.Children.Add(ShopChip(null, Lang.T("Todas"), all.Count, only.Count == 0, delegate { Choose(new List<string>(), ""); }));
            foreach (KeyValuePair<Shop, int> x in Shops.Count(all)) { string name = x.Key.Name; shopRow.Children.Add(ShopChip(x.Key, name, x.Value, Shops.Has(only, name), delegate { Choose(Shops.Toggle(gifts.Chosen, name, all), name); })); } to.Children.Add(shopRow);
        }
        Button ShopChip(Shop shop, string name, int n, bool on, Action click)
        {
            Button b = Chip("", click); b.Tag = shop == null ? "" : name; if (on) b.Style = (Style)Window.Resources["Primary"]; string ink = on ? "OnAccent" : "Text"; StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; if (shop != null) { FrameworkElement logo = Logo(shop, 16, ink); logo.Margin = new Thickness(0, 0, 8, 0); s.Children.Add(logo); }
            TextBlock t = new TextBlock(); t.Text = name; t.FontWeight = FontWeights.SemiBold; t.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(t); TextBlock c = new TextBlock(); c.Text = n.ToString(); c.Margin = new Thickness(7, 0, 0, 0); c.FontWeight = FontWeights.Normal; c.VerticalAlignment = VerticalAlignment.Center; c.SetResourceReference(TextBlock.ForegroundProperty, on ? "OnAccent" : "SoftText"); s.Children.Add(c);
            b.Content = s; AutomationProperties.SetName(b, name + ", " + Count(n, "jogo", "jogos") + (on ? Lang.T(", escolhida") : "")); return b;
        }
        /// The drawing of a store in the colour of the text around it. The name is always beside it, so a screen reader skips the drawing.
        FrameworkElement Logo(Shop shop, double size, string ink) { System.Windows.Shapes.Path p = new System.Windows.Shapes.Path(); p.Data = shop.Shape; p.Stretch = Stretch.Uniform; p.Width = p.Height = size; p.VerticalAlignment = VerticalAlignment.Center; p.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, ink); return p; }
        FrameworkElement Logo(string store, TextBlock name) { DockPanel d = new DockPanel(); FrameworkElement p = Logo(Shops.Of(store), 14, "Text"); p.Margin = new Thickness(0, 0, 7, 0); d.Children.Add(p); name.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(name); return d; }
        /// Kept in the same file as the list. The row is built again, so the chip that had the keyboard gets it back.
        void Choose(List<string> chosen, string from)
        {
            if (example) gifts.Chosen = chosen; else gifts = Gifts.Edit(Folder, delegate(Gifts x) { x.Chosen = chosen; }); allGifts = false; shownGifts = null; Gifts_(); if (shopRow != null) foreach (UIElement e in shopRow.Children) if ((string)((Button)e).Tag == from) e.Focus();
        }
        /// A chosen store that has nothing now: the page says so instead of looking broken.
        void Gone_(StackPanel to, List<string> gone, bool empty)
        {
            string say = Lang.T("Nada grátis na ") + string.Join(Lang.T(" nem na "), gone.ToArray()) + Lang.T(" agora"); if (!empty) { TextBlock t = Small(say + "."); t.Margin = new Thickness(4, 14, 0, 0); to.Children.Add(t); return; }
            Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(24, 22, 24, 22); b.Margin = new Thickness(0, 14, 0, 0); DockPanel d = new DockPanel(); FrameworkElement logo = Logo(Shops.Of(gone[0]), 40, "SoftText"); logo.Margin = new Thickness(0, 0, 22, 0); d.Children.Add(logo); Button back = new Button(); back.Content = Lang.T("Ver todas as lojas"); back.Style = (Style)Window.Resources["Primary"]; back.VerticalAlignment = VerticalAlignment.Center; back.Margin = new Thickness(24, 0, 0, 0); back.Click += delegate { Choose(new List<string>(), ""); }; DockPanel.SetDock(back, Dock.Right); d.Children.Add(back);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock h = new TextBlock(); h.Text = say; h.Style = (Style)Window.Resources["CardHead"]; h.TextWrapping = TextWrapping.Wrap; s.Children.Add(h); TextBlock m = Small(Lang.T("A escolha fica guardada. Quando aparecer algo lá, você vê aqui.")); m.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(m); d.Children.Add(s); b.Child = d; to.Children.Add(b);
        }
        void Take(Freebie g) { string id = g.Id; if (example) return; gifts = Gifts.Edit(Folder, delegate(Gifts x) { if (!x.Took.Remove(id)) x.Took.Add(id); }); shownGifts = null; Gifts_(); }
        Button Mine_(Freebie g) { bool have = gifts.Took.Contains(g.Id); Button b = Tiny(have ? "\uE7A7" : "\uE73E", (have ? Lang.T("Ainda não peguei: ") : Lang.T("Já peguei: ")) + g.Title, true, delegate { Take(g); }); b.ToolTip = have ? Lang.T("Ainda não peguei") : Lang.T("Já peguei"); b.VerticalAlignment = VerticalAlignment.Center; return b; }
        FrameworkElement Offer(Freebie g, DateTime now)
        {
            bool have = gifts.Took.Contains(g.Id), soon = g.Soon(now); Border card = new Border(); card.Style = Get<Border>("OptionBox").Style; card.Margin = new Thickness(0, 0, 14, 14); card.Padding = new Thickness(0); StackPanel all = new StackPanel(); Border art = new Border(); art.Height = 168; art.CornerRadius = new CornerRadius(17, 17, 0, 0); art.SetResourceReference(Border.BackgroundProperty, "Fill"); ImageSource had; if (g.Picture == null || !covers.TryGetValue(g.Picture, out had) || had == null) { art.Child = Logo(Shops.Of(g.Store), 46, "SoftText"); } Cover(g.Picture, art); all.Children.Add(art);
            StackPanel s = new StackPanel(); s.Margin = new Thickness(20, 14, 20, 18); s.Children.Add(Logo(g.Store, Small(Shops.Of(g.Store).Name))); TextBlock t = new TextBlock(); t.Text = g.Title; t.FontSize = 17; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = g.Title; t.Margin = new Thickness(0, 1, 0, 1); s.Children.Add(t); DateTime from = Store.Time(g.From); s.Children.Add(Small(soon ? Lang.T("Grátis a partir de ") + (from.Date == now.Date ? Lang.T("hoje") : from.Date == now.Date.AddDays(1) ? Lang.T("amanhã") : from.ToString(Lang.F("d 'de' MMMM"), Lang.Culture)) + Lang.T(" às ") + (Lang.En ? Clock.Hour(from) : from.ToString("H'h'mm").Replace("h00", "h")) : have ? Lang.T("Já é seu") : Gifts.Left(g, now)));
            DockPanel act = new DockPanel(); act.Margin = new Thickness(0, 12, 0, 0); if (!soon) { Button mine = Mine_(g); DockPanel.SetDock(mine, Dock.Right); act.Children.Add(mine); } Button go = new Button(); go.Content = soon ? Lang.T("Ver na loja") : Lang.T("Resgatar na loja"); go.HorizontalAlignment = HorizontalAlignment.Left; go.Click += delegate { Open(g.Link); }; if (!soon && !have) go.Style = (Style)Window.Resources["Primary"]; AutomationProperties.SetName(go, go.Content + ": " + g.Title); act.Children.Add(go); s.Children.Add(act); all.Children.Add(s); if (have) all.Opacity = .6; card.Child = all; return card;
        }
        FrameworkElement Minor(Freebie g, DateTime now)
        {
            bool have = gifts.Took.Contains(g.Id); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); Border art = new Border(); art.Width = 80; art.Height = 45; art.CornerRadius = new CornerRadius(8); art.Margin = new Thickness(0, 0, 14, 0); art.SetResourceReference(Border.BackgroundProperty, "Fill"); ImageSource had; if (g.Picture == null || !covers.TryGetValue(g.Picture, out had) || had == null) art.Child = Logo(Shops.Of(g.Store), 20, "SoftText"); Cover(g.Picture, art); d.Children.Add(art); Button mine = Mine_(g); DockPanel.SetDock(mine, Dock.Right); d.Children.Add(mine); Button go = Tiny("\uE8A7", Lang.T("Abrir a promoção: ") + g.Title, true, delegate { Open(g.Link); }); go.ToolTip = Lang.T("Abrir a promoção"); go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = g.Title; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = g.Title; s.Children.Add(t); TextBlock m = Small(Shops.Of(g.Store).Name + ". " + (have ? Lang.T("Já é seu") : g.Key ? Lang.T("Entrega uma chave") + (g.Until == null ? "" : ", " + Lower(Gifts.Left(g, now))) : Gifts.Left(g, now))); m.TextWrapping = TextWrapping.NoWrap; m.TextTrimming = TextTrimming.CharacterEllipsis; m.FontSize = 12.5; s.Children.Add(Logo(g.Store, m)); d.Children.Add(s); if (have) d.Opacity = .6; return d;
        }
        static string Lower(string s) { return s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1); }
        static Gifts SampleGifts()
        {
            Only(); Gifts g = new Gifts(); g.Time = "2026-12-25 17:40:00"; Func<string, string, string, string, string, bool, Freebie> one = delegate(string id, string title, string shop, string from, string until, bool official) { Freebie x = new Freebie(); x.Id = id; x.Title = title; x.Store = shop; x.From = from; x.Until = until; x.Official = official; x.Link = Gifts.Front; return x; };
            g.List.Add(one("epic:a", Lang.T("Exemplo da Epic"), "Epic Games", "2026-12-25 13:00:00", "2026-12-26 13:00:00", true)); g.List.Add(one("steam:1", Lang.T("Exemplo da Steam"), "Steam", null, null, true)); g.List.Add(one("epic:b", Lang.T("Jogo surpresa"), "Epic Games", "2026-12-26 13:00:00", "2026-12-27 13:00:00", true)); string[] shops = { "GOG", "itch.io", "IndieGala", "Epic Games", "Stove", "itch.io", "GOG", "itch.io", "IndieGala", "itch.io" }; for (int i = 0; i < shops.Length; i++) { Freebie x = one("gp:" + i, Lang.T("Exemplo ") + (i + 1), shops[i], null, i % 3 == 2 ? null : "2026-12-" + (27 + i % 4) + " 23:59:59", false); x.Key = i == 4; g.List.Add(x); } g.Took.Add("gp:1"); return g;
        }
    }
}
