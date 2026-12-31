using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace BoxBox
{
    /// The window: the desk with every keyboard that is connected. The one in use is the big one, and typing on another one brings it to the front.
    /// It is only turned on by the pictures until the person says yes to them.
    sealed partial class Ui
    {
        internal static bool Boards_On = true; Attached attached = new Attached(); Sockets sockets; string pickedBoard; bool pairMade; Grid pairRow; Border pairCard, pairHold; readonly List<Action> pairShow = new List<Action>(); readonly Dictionary<string, Keybed> outerBig = new Dictionary<string, Keybed>(), outerSmall = new Dictionary<string, Keybed>(); UIElement insideSmall;
        Keypad Board_Now { get { List<Keypad> l = attached.Boards; return l.Find(delegate(Keypad k) { return k.Id == pickedBoard; }) ?? attached.Front; } }
        static readonly string[] Sizes_ = { "", "tkl", "small" };
        string SizeOf_(Keypad k) { string s; return config.Boards != null && config.Boards.TryGetValue(k.Id, out s) && Array.IndexOf(Sizes_, s) >= 0 ? s : Keypad.Guess(k.Name); }
        /// The light of a keyboard from outside, when it is one that the program knows how to talk to.
        LampSeen LampOf_(Keypad k) { if (k == null || k.Inside) return null; if (example) return new LampSeen { Name = k.Title, Kind = "keys", On = true }; LampSeen[] all = last == null || last.Followers == null ? new LampSeen[0] : last.Followers; List<LampSeen> keys = new List<LampSeen>(all).FindAll(delegate(LampSeen x) { return x.Kind == "keys"; }); return keys.Find(delegate(LampSeen x) { return x.Name == k.Name; }) ?? (keys.Count == 1 && attached.Boards.FindAll(delegate(Keypad o) { return !o.Inside; }).Count == 1 ? keys[0] : null); }
        Color[] OuterLight_(Keypad k)
        {
            Color[] dark_ = { Color.FromRgb(58, 60, 68), Color.FromRgb(58, 60, 68), Color.FromRgb(58, 60, 68) }; LampSeen s = LampOf_(k); if (s == null) return dark_; LampTaste t = Taste_(s.Name, false); if (!t.On || !config.Match && !example) return dark_; Rgb[] f = example && config.On ? Still_(Info, Current) : link.ReadColors(); return Array.ConvertAll<Rgb, Color>(t.Dress(f), ToColor);
        }
        Keybed Outer_(Keypad k, bool big) { Dictionary<string, Keybed> all = big ? outerBig : outerSmall; string id = k.Id + "|" + SizeOf_(k); Keybed b; if (all.TryGetValue(id, out b)) return b; Keypad mine = k; b = new Keybed(Board_.Outer(example ? "abnt" : Board_.Here.Shape, SizeOf_(k), !example), example); b.Own = delegate { return OuterLight_(mine); }; b.HorizontalAlignment = HorizontalAlignment.Center; AutomationProperties.SetName(b, k.Title); all[id] = b; return b; }
        Keybed OuterTile_(Keypad k) { Keypad mine = k; Keybed b = new Keybed(Board_.Outer(example ? "abnt" : Board_.Here.Shape, SizeOf_(k), !example), example); b.Own = delegate { return OuterLight_(mine); }; return b; }
        void PairOn_()
        {
            if (pairMade) return; pairMade = true; pairRow = new Grid(); pairRow.Margin = new Thickness(10, 8, 12, 0); StackPanel stage = Get<StackPanel>("StageKeys"); stage.Children.Insert(1, pairRow); insideSmall = Get<Border>("KeysSmall").Child; pairHold = new Border(); pairCard = new Border(); pairCard.Style = Get<Border>("DeskLight").Style; pairCard.Padding = new Thickness(24, 14, 24, 12); pairCard.Margin = new Thickness(0, 14, 0, 0); Border light = Get<Border>("DeskLight"); Panel page_ = (Panel)light.Parent; page_.Children.Insert(page_.Children.IndexOf(light), pairCard);
            deskShow.Add(PairFill_); if (!example) { sockets = new Sockets(); sockets.Changed += delegate { attached = sockets.Now; if (attached.Front != null && attached.Used != null) pickedBoard = null; /* the hands say more than the last click */ DeskFill(); }; sockets.Follow(Window); }
        }
        void PairFill_()
        {
            Keypad front = Board_Now; List<Keypad> all = attached.Boards; if (front == null) { pairRow.Visibility = pairCard.Visibility = Visibility.Collapsed; return; } bool outer = !front.Inside, here = device == "keys", alone = outer && !all.Exists(delegate(Keypad k) { return k.Inside; }); /* with no keyboard of the computer, the effect of the desk is chosen here too */ Border big = Get<Border>("KeysBig"); UIElement want = outer ? Outer_(front, true) : (UIElement)boardBig; if (big.Child != want) big.Child = want; foreach (KeyValuePair<string, Keybed> b in outerBig) { b.Value.Deaf = b.Value != want; b.Value.Tint(); } boardBig.Deaf = outer;
            Border chip = Get<Border>("KeysSmall"); UIElement small = outer ? OuterRail_(front) : insideSmall; if (chip.Child != small) chip.Child = small; chip.Opacity = 1; LampSeen lamp = LampOf_(front); LampTaste taste = lamp == null ? null : Taste_(lamp.Name, false); string light = !outer ? config.On ? Info.Name : Lang.T("Apagado") : lamp == null ? Lang.T("Sem luz pelo Box Box") : !taste.On ? Lang.T("Luz do próprio teclado") : taste.Color != null ? Lang.T("Cor própria") : Lang.T("Igual à mesa"); Spot_(Spots[0], "Keys", front.Title, light);
            if (outer) { Get<TextBlock>("EffectName").Text = front.Title; Get<TextBlock>("EffectText").Text = (front.Air ? Lang.T("Sem fio") : Lang.T("No cabo")) + ". " + light + "."; } else if (all.Count > 1) Get<TextBlock>("EffectText").Text = front.Title + ". " + Info.Description; bool effect = !outer || alone; Get<CheckBox>("Power").Visibility = If(effect); Get<ListBox>("Effects").Visibility = If(effect); if (here) Get<Border>("DeskLight").Visibility = If(effect); Get<TextBlock>("DeskHow").Text = lamp == null && outer ? Lang.T("Este teclado não aceita luz pelo Box Box. A cor escolhida aqui vai para os outros aparelhos.") : alone ? Lang.T("A luz escolhida aqui vale para tudo que segue a mesa.") : all.Count > 1 ? Lang.T("Cada teclado com a sua luz e os seus ajustes.") : Get<TextBlock>("DeskHow").Text; big.Margin = new Thickness(0, 2, 0, outer && !effect ? 16 : 4); pairRow.Margin = new Thickness(10, outer && !effect ? -46 : 8, 12, 0);
            pairRow.Visibility = If(all.Count > 1); pairRow.Children.Clear(); if (all.Count > 1) { pairRow.ColumnDefinitions.Clear(); pairRow.ColumnDefinitions.Add(new ColumnDefinition()); for (int i = 1; i < all.Count; i++) pairRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); bool used = attached.Front == front; TextBlock now = Small(used ? Lang.T("Em uso agora") : Lang.T("Ligado, sem uso agora")); StackPanel tell = new StackPanel(); tell.Orientation = Orientation.Horizontal; tell.VerticalAlignment = VerticalAlignment.Top; tell.Margin = new Thickness(0, effect ? 0 : 54, 0, 0); /* beside the title, the one that is behind goes up to its line */ Border dot = new Border(); dot.Width = dot.Height = 8; dot.CornerRadius = new CornerRadius(4); dot.Margin = new Thickness(0, 1, 8, 0); dot.VerticalAlignment = VerticalAlignment.Center; dot.SetResourceReference(Border.BackgroundProperty, used ? "Good" : "Track"); tell.Children.Add(dot); tell.Children.Add(now); pairRow.Children.Add(tell); int at = 1; foreach (Keypad k in all) if (k != front) { FrameworkElement b = Behind_Button(k); Grid.SetColumn(b, at++); pairRow.Children.Add(b); } }
            pairCard.Visibility = If(here && outer); if (here && outer) PairCard_(front, lamp);
        }
        UIElement OuterRail_(Keypad k) { string id = k.Id + "|" + SizeOf_(k); if (!outerSmall.ContainsKey("rail" + id)) { Keypad mine = k; Keybed b = new Keybed(Board_.Outer(example ? "abnt" : Board_.Here.Shape, SizeOf_(k), !example), true); b.Own = delegate { return OuterLight_(mine); }; outerSmall["rail" + id] = b; } outerSmall["rail" + id].Tint(); return outerSmall["rail" + id]; }
        /// The keyboard that is behind: small, with its name, and one touch brings it to the front.
        FrameworkElement Behind_Button(Keypad k)
        {
            Keypad mine = k; RadioButton b = new RadioButton(); b.GroupName = "Behind"; b.Style = Spots[0].Style; b.Padding = new Thickness(10, 6, 12, 6); b.Margin = new Thickness(10, 0, 0, 0); DockPanel d = new DockPanel(); Border hold = new Border(); hold.Width = 128; hold.Margin = new Thickness(0, 0, 12, 0); Keybed see = k.Inside ? new Keybed(example ? Board_.Sample : Board_.Here, true) : new Keybed(Board_.Outer(example ? "abnt" : Board_.Here.Shape, SizeOf_(k), !example), true); if (!k.Inside) see.Own = delegate { return OuterLight_(mine); }; hold.Child = see; d.Children.Add(hold); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = Label_(k.Title, 13.5); n.MaxWidth = 190; s.Children.Add(n); s.Children.Add(Small(Lang.T("Digite nele ou toque aqui"))); d.Children.Add(s); b.Content = d; AutomationProperties.SetName(b, k.Title + ", " + Lang.T("Digite nele ou toque aqui")); b.Click += delegate { pickedBoard = mine.Id; DeskFill(); }; return b;
        }
        string pairKey;
        void PairCard_(Keypad k, LampSeen lamp)
        {
            string key = k.Id + (lamp == null ? "" : lamp.Name) + SizeOf_(k) + (config.Match || example); LampTaste t = lamp == null ? null : Taste_(lamp.Name, false); if (t != null) key += t.On + "|" + (t.Color != null); if (pairKey == key) return; pairKey = key; Keypad mine = k; Action<Action<LampTaste>> set = delegate(Action<LampTaste> a) { LampTaste n = Taste_(lamp.Name, false).Copy(); a(n); n.Repair(); config.Lamps[lamp.Name] = n; Changed(false); foreach (Keybed b in outerBig.Values) b.Tint(); foreach (Keybed b in outerSmall.Values) b.Tint(); };
            List<Action> was = rows; Action<bool> done_ = after; rows = pairShow; pairShow.Clear(); after = delegate { DeskFill(); }; try
            {
                Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) }); g.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel a_ = new StackPanel(), b_ = new StackPanel(); Grid.SetColumn(b_, 2); g.Children.Add(a_); g.Children.Add(b_); TextBlock h = Label_(Lang.T("Luz deste teclado"), 15); h.Margin = new Thickness(0, 4, 0, 10); a_.Children.Add(h);
                if (lamp == null) a_.Children.Add(Nothing("\uE765", Lang.T("Este teclado não aceita luz pelo Box Box"), Lang.T("Ele continua com a luz que tem. O formato do desenho você ajusta ao lado."))); else if (!config.Match && !example) a_.Children.Add(Nothing("\uE765", Lang.T("Ligue Mesma cor em tudo"), Lang.T("Só assim o Box Box manda na luz de aparelhos de fora."))); else
                {
                    a_.Children.Add(Steps_(new string[] { Lang.T("Igual à mesa"), Lang.T("Cor própria"), Lang.T("Do teclado") }, new string[] { Lang.T("Segue o efeito"), Lang.T("Uma cor só dele"), Lang.T("Não mexo nela") }, delegate { LampTaste n = Taste_(lamp.Name, false); return !n.On ? 2 : n.Color != null ? 1 : 0; }, delegate(int v) { set(delegate(LampTaste n) { n.On = v < 2; n.Color = v == 1 ? n.Color ?? "#4FD8FF" : null; }); }));
                    if (t.On && t.Color != null) { WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 12, 0, 0); foreach (string ink in Inks) { if (ink == "") continue; string c = ink; Button b = new Button(); b.Template = Swatch; b.Width = b.Height = 34; b.Margin = new Thickness(0, 0, 6, 6); b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); AutomationProperties.SetName(b, Lang.T("Cor própria") + ", " + c); pairShow.Add(delegate { b.SetResourceReference(Control.BorderBrushProperty, Taste_(lamp.Name, false).Color == c ? "Accent" : c == "#FFFFFF" && !dark ? "Track" : "Clear"); }); b.Click += delegate { set(delegate(LampTaste n) { n.Color = c; }); foreach (Action x in pairShow) x(); }; w.Children.Add(b); } a_.Children.Add(w); }
                    if (t.On) { b_.Children.Add(Line(Lang.T("Força da luz"), Lang.T("Abaixe se este aparelho brilha mais que os outros."), Ruler(20, 100, "%", t.Light, delegate(int v) { set(delegate(LampTaste n) { n.Light = v; }); }))); b_.Children.Add(Rule()); b_.Children.Add(Line(Lang.T("Tom"), Lang.T("Para a esquerda fica mais frio, para a direita mais quente."), Ruler(-40, 40, "", t.Warm, delegate(int v) { set(delegate(LampTaste n) { n.Warm = v; }); }))); b_.Children.Add(Rule()); }
                }
                b_.Children.Add(Line(Lang.T("Formato"), Lang.T("Só muda o desenho."), Segments(new string[] { Lang.T("Completo"), Lang.T("Sem números"), Lang.T("Compacto") }, delegate { return Math.Max(0, Array.IndexOf(Sizes_, SizeOf_(mine))); }, delegate(int v) { if (config.Boards == null) config.Boards = new Dictionary<string, string>(); config.Boards[mine.Id] = Sizes_[v]; Changed(false); }))); pairCard.Child = g;
            }
            finally { rows = was; after = done_; } bool busy = loading; loading = true; foreach (Action x in pairShow) x(); loading = busy;
        }

        /// For the pictures: a keyboard from outside that does not exist, alone on a desktop or beside the one of a notebook.
        void SamplePair_(List<string> w)
        {
            Only(); attached = new Attached(); if (!Grand) attached.Keyboards.Add(new Keypad { Id = "inside", Inside = true }); if (Grand || w.Contains("dois") || w.Contains("tkl") || w.Contains("dentro")) attached.Keyboards.Add(new Keypad { Id = "vid_1111&pid_2222", Name = w.Contains("tkl") ? "Lua Torta K87" : "Lua Torta K104" }); if (w.Contains("tkl")) { config.Boards = new Dictionary<string, string>(); config.Boards["vid_1111&pid_2222"] = "tkl"; } if (w.Contains("dentro")) attached.Used = "inside"; if (w.Contains("propria")) config.Lamps[attached.Keyboards[attached.Keyboards.Count - 1].Title] = new LampTaste { Color = "#4FD8FF" }; Boards_On = true; PairOn_(); DeskFill();
        }
        /// For the pictures: the computers, each one alone on a card.
        void SampleBodies_()
        {
            Only(); Grid g = new Grid(); g.Margin = new Thickness(30, 96, 34, 26); string[] all = { "notebook", "desktop", "aio", "mini" }; for (int i = 0; i < 2; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
            for (int i = 0; i < all.Length; i++) { StackPanel s = new StackPanel(); TextBlock t = Label_(Chassis.Name(all[i]), 16); t.Margin = new Thickness(4, 0, 0, 6); s.Children.Add(t); Body3 b = new Body3(all[i]); b.Height = 300; s.Children.Add(b); Border c = new Border(); c.Style = Get<Border>("DeskLight").Style; c.Padding = new Thickness(18, 14, 18, 14); c.Margin = new Thickness(i % 2 == 0 ? 0 : 7, i < 2 ? 0 : 14, i % 2 == 0 ? 7 : 0, 0); c.Child = s; Grid.SetColumn(c, i % 2); Grid.SetRow(c, i / 2); g.Children.Add(c); } Get<ScrollViewer>("DeskPage").Content = g;
        }
    }
}
