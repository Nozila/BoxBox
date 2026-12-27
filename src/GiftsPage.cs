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
        Gifts gifts; bool wanting, allGifts; string shownGifts; readonly Dictionary<string, ImageSource> covers = new Dictionary<string, ImageSource>(); readonly HashSet<string> asked = new HashSet<string>();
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
            if (gifts == null) gifts = example ? SampleGifts() : Gifts.Read(Folder); Seek(false); DateTime now = Moment_; List<Freebie> l = gifts.Now(now), next = gifts.Next(now), big = l.FindAll(delegate(Freebie g) { return g.Official; }), small = l.FindAll(delegate(Freebie g) { return !g.Official; });
            string key = wanting + "|" + allGifts + "|" + gifts.Time + now.ToString("ddHH") + gifts.Took.Count + "|" + string.Join(",", gifts.Silent.ToArray()) + covers.Count; foreach (Freebie g in l) key += g.Id; if (key == shownGifts) return; shownGifts = key; Comparison<Freebie> order = delegate(Freebie a, Freebie b) { int t = gifts.Took.Contains(a.Id).CompareTo(gifts.Took.Contains(b.Id)); return t != 0 ? t : string.CompareOrdinal(a.Until ?? "9", b.Until ?? "9"); }; big.Sort(order); small.Sort(order);
            DateTime when = Store.Time(gifts.Time); int left = l.FindAll(delegate(Freebie g) { return !gifts.Took.Contains(g.Id); }).Count; Say("FreeText", when == DateTime.MinValue ? wanting ? "Perguntando às lojas o que está grátis agora." : "As lojas não responderam." : (left == 0 ? "Nada novo para resgatar." : Count(left, "jogo para resgatar", "jogos para resgatar") + ". O que você resgata na loja fica seu.") + (wanting ? " Atualizando." : " Visto " + Clock.When(when, now) + "."));
            Button again = Get<Button>("FreeAgain"); again.IsEnabled = !wanting; again.Content = wanting ? "Procurando" : "Procurar de novo"; StackPanel to = Get<StackPanel>("FreePart"); to.Children.Clear();
            if (gifts.Silent.Count > 0 && !wanting) { List<string> who = gifts.Silent.ConvertAll<string>(delegate(string s) { return s == "GamerPower" ? "a lista das outras lojas" : "a " + s; }); string names = who.Count == 1 ? who[0] : string.Join(", ", who.GetRange(0, who.Count - 1).ToArray()) + " e " + who[who.Count - 1]; Part_(to, "Resposta incompleta", null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE783", Talk.Upper(names) + (who.Count == 1 ? " não respondeu" : " não responderam"), (gifts.List.Count == 0 ? "Confira a internet e toque em Procurar de novo." : "O que aparece aqui delas é da última vez que responderam. Toque em Procurar de novo daqui a pouco."))); }); }
            if (when == DateTime.MinValue && l.Count == 0) { if (wanting) Part_(to, "Epic Games e Steam", null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE721", "Procurando", "A resposta costuma chegar em poucos segundos.")); }); return; }
            UniformGrid cards = new UniformGrid(); cards.Columns = 3; cards.Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, -14, 0); foreach (Freebie g in big) cards.Children.Add(Offer(g, now)); foreach (Freebie g in next) cards.Children.Add(Offer(g, now)); if (cards.Children.Count > 0) to.Children.Add(cards);
            List<string> none = new List<string>(); foreach (string shop in new string[] { "Epic Games", "Steam" }) if (!gifts.Silent.Contains(shop) && !big.Exists(delegate(Freebie g) { return g.Store == shop; })) none.Add(shop); if (none.Count == 0) cards.Margin = new Thickness(0, cards.Margin.Top, -14, -14); else { TextBlock t = Small((none.Count == 2 ? "Epic Games e Steam não têm" : "A " + none[0] + " não tem") + " nenhum jogo pago saindo de graça neste momento."); t.Margin = new Thickness(4, cards.Children.Count == 0 ? 14 : 0, 0, 14); to.Children.Add(t); }
            if (small.Count == 0) return; int show = allGifts ? small.Count : Math.Min(8, small.Count); Part_(to, "Outras promoções", Count(small.Count, "jogo", "jogos"), delegate(StackPanel s)
            {
                Grid two = new Grid(); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions.Add(new ColumnDefinition()); two.ColumnDefinitions[1].Width = new GridLength(28); two.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel a = new StackPanel(), b = new StackPanel(); Grid.SetColumn(b, 2); two.Children.Add(a); two.Children.Add(b); for (int i = 0; i < show; i++) { StackPanel side = i % 2 == 0 ? a : b; if (side.Children.Count > 0) side.Children.Add(Rule()); side.Children.Add(Minor(small[i], now)); } s.Children.Add(two);
                DockPanel foot = new DockPanel(); foot.Margin = new Thickness(0, 12, 0, 0); if (small.Count > 8) { Button more = Chip(allGifts ? "Mostrar menos" : "Ver os " + small.Count, delegate { allGifts = !allGifts; shownGifts = null; Gifts_(); }); more.Margin = new Thickness(0, 0, 14, 0); foot.Children.Add(more); } Button from = new Button(); from.Style = (Style)Window.Resources["Row"]; from.Content = Small("Lista pública do GamerPower. O botão abre a página da promoção, que leva à loja."); from.HorizontalAlignment = HorizontalAlignment.Left; from.VerticalAlignment = VerticalAlignment.Center; from.ToolTip = "Abrir gamerpower.com"; AutomationProperties.SetName(from, "Abrir gamerpower.com"); from.Click += delegate { Open(Gifts.Credit); }; foot.Children.Add(from); s.Children.Add(foot);
            });
        }
        void Take(Freebie g) { string id = g.Id; if (example) return; gifts = Gifts.Edit(Folder, delegate(Gifts x) { if (!x.Took.Remove(id)) x.Took.Add(id); }); shownGifts = null; Gifts_(); }
        Button Mine_(Freebie g) { bool have = gifts.Took.Contains(g.Id); Button b = Tiny(have ? "\uE7A7" : "\uE73E", (have ? "Ainda não peguei: " : "Já peguei: ") + g.Title, true, delegate { Take(g); }); b.ToolTip = have ? "Ainda não peguei" : "Já peguei"; b.VerticalAlignment = VerticalAlignment.Center; return b; }
        FrameworkElement Offer(Freebie g, DateTime now)
        {
            bool have = gifts.Took.Contains(g.Id), soon = g.Soon(now); Border card = new Border(); card.Style = Get<Border>("OptionBox").Style; card.Margin = new Thickness(0, 0, 14, 14); card.Padding = new Thickness(0); StackPanel all = new StackPanel(); Border art = new Border(); art.Height = 168; art.CornerRadius = new CornerRadius(17, 17, 0, 0); art.SetResourceReference(Border.BackgroundProperty, "Fill"); ImageSource had; if (g.Picture == null || !covers.TryGetValue(g.Picture, out had) || had == null) { TextBlock mark = new TextBlock(); mark.Text = soon ? "\uE81C" : "\uE7FC"; mark.Style = (Style)Window.Resources["Glyph"]; mark.FontSize = 34; mark.HorizontalAlignment = HorizontalAlignment.Center; mark.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); art.Child = mark; } Cover(g.Picture, art); all.Children.Add(art);
            StackPanel s = new StackPanel(); s.Margin = new Thickness(20, 14, 20, 18); s.Children.Add(Small(g.Store)); TextBlock t = new TextBlock(); t.Text = g.Title; t.FontSize = 17; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = g.Title; t.Margin = new Thickness(0, 1, 0, 1); s.Children.Add(t); DateTime from = Store.Time(g.From); s.Children.Add(Small(soon ? "Grátis a partir de " + (from.Date == now.Date ? "hoje" : from.Date == now.Date.AddDays(1) ? "amanhã" : from.ToString("d 'de' MMMM", Talk.Br)) + " às " + from.ToString("H'h'mm").Replace("h00", "h") : have ? "Já é seu" : Gifts.Left(g, now)));
            DockPanel act = new DockPanel(); act.Margin = new Thickness(0, 12, 0, 0); if (!soon) { Button mine = Mine_(g); DockPanel.SetDock(mine, Dock.Right); act.Children.Add(mine); } Button go = new Button(); go.Content = soon ? "Ver na loja" : "Resgatar na loja"; go.HorizontalAlignment = HorizontalAlignment.Left; go.Click += delegate { Open(g.Link); }; if (!soon && !have) go.Style = (Style)Window.Resources["Primary"]; AutomationProperties.SetName(go, go.Content + ": " + g.Title); act.Children.Add(go); s.Children.Add(act); all.Children.Add(s); if (have) all.Opacity = .6; card.Child = all; return card;
        }
        FrameworkElement Minor(Freebie g, DateTime now)
        {
            bool have = gifts.Took.Contains(g.Id); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); Border art = new Border(); art.Width = 80; art.Height = 45; art.CornerRadius = new CornerRadius(8); art.Margin = new Thickness(0, 0, 14, 0); art.SetResourceReference(Border.BackgroundProperty, "Fill"); Cover(g.Picture, art); d.Children.Add(art); Button mine = Mine_(g); DockPanel.SetDock(mine, Dock.Right); d.Children.Add(mine); Button go = Tiny("\uE8A7", "Abrir a promoção: " + g.Title, true, delegate { Open(g.Link); }); go.ToolTip = "Abrir a promoção"; go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = g.Title; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = g.Title; s.Children.Add(t); TextBlock m = Small(g.Store + ". " + (have ? "Já é seu" : g.Key ? "Entrega uma chave" + (g.Until == null ? "" : ", " + Lower(Gifts.Left(g, now))) : Gifts.Left(g, now))); m.TextWrapping = TextWrapping.NoWrap; m.TextTrimming = TextTrimming.CharacterEllipsis; m.FontSize = 12.5; s.Children.Add(m); d.Children.Add(s); if (have) d.Opacity = .6; return d;
        }
        static string Lower(string s) { return s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1); }
        static Gifts SampleGifts()
        {
            Only(); Gifts g = new Gifts(); g.Time = "2026-12-25 17:40:00"; Func<string, string, string, string, string, bool, Freebie> one = delegate(string id, string title, string shop, string from, string until, bool official) { Freebie x = new Freebie(); x.Id = id; x.Title = title; x.Store = shop; x.From = from; x.Until = until; x.Official = official; x.Link = Gifts.Front; return x; };
            g.List.Add(one("epic:a", "Exemplo da Epic", "Epic Games", "2026-12-25 13:00:00", "2026-12-26 13:00:00", true)); g.List.Add(one("steam:1", "Exemplo da Steam", "Steam", null, null, true)); g.List.Add(one("epic:b", "Jogo surpresa", "Epic Games", "2026-12-26 13:00:00", "2026-12-27 13:00:00", true)); string[] shops = { "GOG", "itch.io", "IndieGala", "Epic Games", "Stove", "itch.io", "GOG", "itch.io", "IndieGala", "itch.io" }; for (int i = 0; i < shops.Length; i++) { Freebie x = one("gp:" + i, "Exemplo " + (i + 1), shops[i], null, i % 3 == 2 ? null : "2026-12-" + (27 + i % 4) + " 23:59:59", false); x.Key = i == 4; g.List.Add(x); } g.Took.Add("gp:1"); return g;
        }
    }
}
