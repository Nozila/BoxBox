using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace BoxBox
{
    /// The window: the network of the house. Who is on it, what each one said of itself, and what can be done with each one.
    sealed partial class Ui
    {
        Lan lan; long lanStamp = -1; string shownNet, netNote, openThing; bool netAsk, netGone, netBlank; DispatcherTimer netTimer; int netSeen; readonly HashSet<string> netFresh = new HashSet<string>(); // netAsk: Windows says the network is public, and the person has to say that it is theirs
        void Net_()
        {
            if (example) { if (lan == null) lan = netBlank ? new Lan() : SampleLan(); NetFill(); return; }
            if (netTimer == null) { netTimer = new DispatcherTimer(); netTimer.Interval = TimeSpan.FromMilliseconds(700); netTimer.Tick += delegate { if (page != "net") { netTimer.Stop(); shownNet = null; if (netFresh.Count > 0) { List<string> seen = new List<string>(netFresh); netFresh.Clear(); ThreadPool.QueueUserWorkItem(delegate { Lan.Edit(delegate(Lan w) { foreach (Thing t in w.All) if (seen.Contains(t.Id)) t.New = false; }); }); } return; } if (Window.IsVisible && Window.WindowState != WindowState.Minimized) NetFill(); }; }
            if (!netTimer.IsEnabled) { netTimer.Start(); GateLook(); } NetFill();
        }
        void LookAt_(bool open) { if (example || Lan.Busy) return; netAsk = false; netNote = null; ThreadPool.QueueUserWorkItem(delegate { List<Thing> news; string bad = Lan.Run(delegate { return link.Stats.Game != null; }, open, out news); Window.Dispatcher.BeginInvoke(new Action(delegate { netAsk = bad == Lan.Public; netNote = netAsk ? null : bad; NetFill(); })); }); NetFill(); }
        void NetFill()
        {
            if (page != "net") return; if (!example) { long now = Lan.Stamp; if (lan == null || now != lanStamp) { lanStamp = now; lan = Lan.Now; foreach (Thing t in lan.All) if (t.New) netFresh.Add(t.Id); } }
            StringBuilder key = new StringBuilder(); key.Append(lanStamp).Append(netNote).Append(netAsk).Append(netGone).Append(openThing).Append(Lan.Busy ? Lan.Done : -1).Append(GateKey()).Append(MoreKey()); if (key.ToString() == shownNet) return; StackPanel left = Get<StackPanel>("NetLeft"), right = Get<StackPanel>("NetRight"); if (left.IsKeyboardFocusWithin && System.Windows.Input.Keyboard.FocusedElement is TextBox || right.IsKeyboardFocusWithin && System.Windows.Input.Keyboard.FocusedElement is TextBox) return; /* somebody is writing in it */ shownNet = key.ToString(); left.Children.Clear(); right.Children.Clear();
            List<Thing> here = lan.All.FindAll(delegate(Thing t) { return t.Here; }), gone = lan.All.FindAll(delegate(Thing t) { return !t.Here; }); Comparison<Thing> by = delegate(Thing a, Thing b) { int c = b.New.CompareTo(a.New); if (c == 0) c = Lan.Order(a.Kind).CompareTo(Lan.Order(b.Kind)); return c != 0 ? c : Last_(a.Ip).CompareTo(Last_(b.Ip)); }; here.Sort(by); gone.Sort(by); bool first = lan.When == null;
            Say("NetText", first ? Lang.T("Veja quem está no seu Wi-Fi e no cabo. Nada foi olhado ainda.") : here.Count + Lang.T(" aparelhos na última olhada, ") + Clock.When(Store.Time(lan.When), example ? Store.Time(lan.When).AddMinutes(3) : DateTime.Now) + ".");
            if (first) Part_(left, Lang.T("Aparelhos"), null, delegate(StackPanel s) { s.Children.Add(Nothing("\uE968", Lang.T("Ninguém foi procurado"), Lang.T("O Box Box chama cada endereço da sua rede e escuta quem responde. Só a sua rede, sem senha nenhuma, e nada sai do computador."))); Button go = Main_(Lan.Busy ? Lang.T("Olhando…") : Lang.T("Olhar a minha rede"), delegate { LookAt_(false); }); go.IsEnabled = !Lan.Busy; go.Margin = new Thickness(34, 0, 0, 14); go.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(go); });
            else { Part_(left, Lang.T("Na rede"), here.Count.ToString(), delegate(StackPanel s) { foreach (Thing t in here) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Thing_(t)); } }); if (gone.Count > 0) Part_(left, Lang.T("Já estiveram aqui"), gone.Count.ToString(), delegate(StackPanel s) { if (netGone) foreach (Thing t in gone) { if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Thing_(t)); } Button b = Chip(netGone ? Lang.T("Esconder") : Lang.T("Mostrar"), delegate { netGone = !netGone; NetFill(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 10, 0, 4); s.Children.Add(b); }); }
            Glance_(right, first); Gate_(right); Known_(right);
        }
        static int Last_(string ip) { int n = 0; foreach (string p in (ip ?? "").Split('.')) { int v; int.TryParse(p, out v); n = n * 256 + v; } return n & 0xFFFFFF; }
        Button Main_(string text, Action go) { Button b = Act(text, go); b.Style = (Style)Window.Resources["Primary"]; return b; }
        TextBlock Note_(string text, string color) { TextBlock t = Small(text); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.Margin = new Thickness(0, 6, 0, 4); if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color); return t; }
        /// One of a few, the chosen one lit.
        FrameworkElement OneOf(string name, string[] words, int now, Action<int> set) { WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 8, 0, 0); AutomationProperties.SetName(w, name); for (int i = 0; i < words.Length; i++) { int n = i; Button b = Chip(words[i], delegate { if (!example) set(n); }); if (i == now) { b.SetResourceReference(Control.BackgroundProperty, "Raised"); b.FontWeight = FontWeights.SemiBold; } AutomationProperties.SetName(b, words[i] + (i == now ? Lang.T(", em uso") : "")); w.Children.Add(b); } return w; }
        static readonly int[] netPace = { 0, 30, 60, 360 };
        void Glance_(StackPanel to, bool first)
        {
            Part_(to, Lang.T("Olhar a rede"), Lan.Busy ? Lan.Done + "%" : null, delegate(StackPanel s)
            {
                if (Lan.Busy) { Meter m = new Meter(); m.Height = 6; m.Margin = new Thickness(0, 8, 0, 10); m.Set(Lan.Done / 100.0, "Accent"); s.Children.Add(m); Button stop = Act(Lang.T("Parar"), delegate { Lan.Stop = true; }); stop.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(stop); }
                else if (netAsk) { s.Children.Add(Note_(Lan.Public, "Hot")); s.Children.Add(Act(Lang.T("É a minha rede, pode olhar"), delegate { LookAt_(true); })); }
                else if (!first) { Button go = Main_(Lang.T("Olhar agora"), delegate { LookAt_(false); }); go.Margin = new Thickness(0, 8, 0, 4); go.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(go); }
                if (netNote != null || lan.Cut != null) s.Children.Add(Note_(netNote ?? lan.Cut, "Hot")); if (first) { s.Children.Add(Note_(Lang.T("Demora de um a dois minutos. Para se um jogo abrir."), null)); return; }
                TextBlock t = Small(Lang.T("Repetir sozinho e avisar aparelho novo")); t.Margin = new Thickness(0, 12, 0, 0); s.Children.Add(t); s.Children.Add(OneOf(Lang.T("Repetir sozinho"), new string[] { Lang.T("Nunca"), "30 min", "1 h", "6 h" }, Math.Max(0, Array.IndexOf(netPace, lan.Every)), delegate(int i) { Lan.Edit(delegate(Lan w) { w.Every = netPace[i]; }); NetFill(); })); s.Children.Add(Note_(Lang.T("Só nesta rede, e nunca com jogo aberto."), null));
            });
        }
        FrameworkElement Thing_(Thing t)
        {
            StackPanel all = new StackPanel(); Button row = new Button(); row.Style = (Style)Window.Resources["Row"]; row.Padding = new Thickness(0, 9, 0, 9); row.HorizontalContentAlignment = HorizontalAlignment.Stretch; Grid g = new Grid(); foreach (double w in new double[] { 34, -1, 128, 112 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            TextBlock mark = Symbol(Lan.Glyph(t.Kind), t.Here ? "Text" : "SoftText"); g.Children.Add(mark); StackPanel p = new StackPanel(); p.Margin = new Thickness(0, 0, 14, 0); TextBlock n = new TextBlock(); n.Text = t.Title; n.FontWeight = FontWeights.SemiBold; n.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel top = new DockPanel(); if (t.New) { FrameworkElement tag = Tag(Lang.T("Novo")); tag.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(tag, Dock.Right); top.Children.Add(tag); } top.LastChildFill = true; top.Children.Add(n); p.Children.Add(top); TextBlock why = Small(t.Proof ?? ""); why.FontSize = 12.5; why.TextTrimming = TextTrimming.CharacterEllipsis; why.TextWrapping = TextWrapping.NoWrap; p.Children.Add(why); Grid.SetColumn(p, 1); g.Children.Add(p);
            string[] side = { Lan.Kind(t.Kind), t.Ip }; for (int i = 0; i < 2; i++) { TextBlock x = Small(side[i]); x.VerticalAlignment = VerticalAlignment.Center; x.TextWrapping = TextWrapping.NoWrap; x.TextTrimming = TextTrimming.CharacterEllipsis; if (i == 1) x.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(x, 2 + i); g.Children.Add(x); }
            row.Content = g; AutomationProperties.SetName(row, t.Title + ", " + side[0] + ", " + t.Ip + (t.New ? ", " + Lang.T("Novo") : "")); row.Click += delegate { openThing = openThing == t.Id ? null : t.Id; NetFill(); }; all.Children.Add(row); if (openThing != t.Id) return all;
            StackPanel m = new StackPanel(); m.Margin = new Thickness(34, 2, 0, 14); m.Children.Add(Note_(t.Proof ?? "", null)); TextBox nick = new TextBox(); nick.Width = 220; nick.MaxLength = 40; nick.Text = t.Nick ?? ""; AutomationProperties.SetName(nick, Lang.T("Apelido")); Action keep = delegate { string v = nick.Text.Trim(); if (example) return; Lan.Edit(delegate(Lan w) { Thing x = w.Find(t.Id); if (x != null) { x.Nick = v == "" ? null : v; x.New = false; } }); Focus_(); NetFill(); }; nick.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; keep(); } }; StackPanel line = Side(Hinted(nick, Lang.T("Apelido, como “TV da sala”")), Act(Lang.T("Guardar"), keep)); line.Margin = new Thickness(0, 8, 0, 6); m.Children.Add(line);
            List<string> facts = new List<string>(); if (t.Brand != null) facts.Add(Lang.T("Marca: ") + t.Brand); if (t.Model != null) facts.Add(Lang.T("Modelo: ") + t.Model); if (t.Mac != null) facts.Add(Lang.T("Endereço físico: ") + t.Mac); if (t.Open.Count > 0) facts.Add(Lang.T("Portas que atendem: ") + string.Join(", ", t.Open.ConvertAll<string>(delegate(int i) { return i.ToString(); }).ToArray())); facts.Add(Lang.T("Visto pela primeira vez: ") + Day_(t.First)); if (!t.Here) facts.Add(Lang.T("Visto por último: ") + Day_(t.Last)); m.Children.Add(Note_(string.Join("\n", facts.ToArray()), null));
            Doors_(m, t); if (!t.Here) { Button forget = Act(Lang.T("Tirar da lista"), delegate { if (example) return; Lan.Edit(delegate(Lan w) { w.All.RemoveAll(delegate(Thing x) { return x.Id == t.Id; }); }); openThing = null; NetFill(); }); forget.HorizontalAlignment = HorizontalAlignment.Left; forget.Margin = new Thickness(0, 8, 0, 0); m.Children.Add(forget); } all.Children.Add(m); return all;
        }
        void Focus_() { System.Windows.Input.Keyboard.ClearFocus(); }
        static string Day_(string at) { DateTime t = Store.Time(at); return t == DateTime.MinValue ? "–" : t.ToString(Lang.F("dd/MM/yyyy HH:mm"), Lang.Culture); }
        void Known_(StackPanel to) { Part_(to, Lang.T("Como cada um é reconhecido"), null, delegate(StackPanel s) { s.Children.Add(Note_(Lang.T("Só pelo que o próprio aparelho responde: anúncios de rede, nome, portas abertas e o começo do endereço físico. Sem prova, fica como não identificado. Aparelho com Wi-Fi dormindo pode não aparecer."), null)); }); }

        string MoreKey() { return ""; } void Doors_(StackPanel to, Thing t) { } void Cams_() { }
        /// Invented house, only for the pictures and the tests.
        static Lan SampleLan()
        {
            Only(); Lan w = new Lan(); w.When = "2026-12-25 22:57:00"; w.Every = 60; w.Gate = "02:00:00:00:00:01"; Action<string, string, string, string, string[]> put = delegate(string ip, string name, string kind, string brand, string[] doors) { Thing t = new Thing { Id = "02:00:00:00:00:" + ip.Substring(ip.LastIndexOf('.') + 1).PadLeft(2, '0'), Ip = ip, Name = name, Kind = kind, Brand = brand, Here = true, First = "2026-12-02 19:20:00", Last = w.When }; t.Mac = t.Id; for (int i = 0; i + 1 < doors.Length; i += 2) t.Doors[doors[i]] = doors[i + 1]; w.All.Add(t); };
            put("192.168.0.1", Lang.T("Roteador da casa"), "router", null, new string[] { "igd", "http://192.168.0.1:49152/rootDesc.xml" }); put("192.168.0.10", "PC-DA-ANA", "computer", null, new string[0]); put("192.168.0.21", Lang.T("Câmera do portão"), "camera", null, new string[] { "onvif", "http://192.168.0.21/onvif/device_service" }); put("192.168.0.22", null, "maybe", null, new string[] { "rtsp", "554" }); put("192.168.0.30", Lang.T("TV da sala"), "tv", null, new string[] { "av", "http://192.168.0.30:9197/dmr" }); put("192.168.0.31", Lang.T("Cozinha"), "echo", "Amazon", new string[0]); put("192.168.0.40", Lang.T("Fita de LED da mesa"), "light", null, new string[] { "wled", "1" }); put("192.168.0.55", null, null, null, new string[0]);
            foreach (Thing t in w.All) t.Proof = t.Kind == "router" ? Lang.T("É por ele que esta casa sai para a internet.") : t.Kind == "computer" ? Lang.T("É este computador.") : t.Kind == "camera" ? Lang.T("Respondeu como câmera pelo ONVIF.") : t.Kind == "maybe" ? Lang.T("Tem aberta a porta ") + "554" + Lang.T(", usada por câmeras. Pode ser uma.") : t.Kind == "tv" ? Lang.T("Respondeu pelo SSDP como aparelho que toca vídeo ou som.") : t.Kind == "echo" ? Lang.T("Anunciou o serviço ") + "Alexa." : t.Kind == "light" ? Lang.T("Anunciou o serviço ") + "WLED." : Lang.T("Usa um endereço inventado, como fazem celulares e notebooks novos. Não disse mais nada."); w.All[3].Open.Add(554); w.All[7].New = true; w.All[6].Here = false; return w;
        }
    }
}
