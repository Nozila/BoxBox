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
        Lan lan; string lanLost; long lanStamp = -1; string shownNet, netNote, openThing; bool netAsk, netGone, netBlank; DispatcherTimer netTimer; int netSeen; readonly HashSet<string> netFresh = new HashSet<string>(); // netAsk: Windows says the network is public, and the person has to say that it is theirs
        void Net_()
        {
            if (example) { if (lan == null) { lan = netBlank ? new Lan() : SampleLan(); if (staged_ == "muitos") for (int i = 0; i < 24; i++) lan.All.Add(new Thing { Id = "m" + i, Ip = "192.168.0." + (100 + i), Name = i % 5 == 3 ? null : i % 7 == 2 ? "Notebook do quarto de hóspedes com nome bem comprido" : new string[] { "Celular", "Tablet", "Console", "Impressora" }[i % 4] + " " + (i + 1), Kind = i % 4 == 3 ? "printer" : i % 3 == 0 ? "gadget" : null, Here = true, First = "2026-12-0" + (1 + i % 9) + " 10:00:00", Last = lan.When }); } NetFill(); return; }
            if (netTimer == null) { netTimer = new DispatcherTimer(); netTimer.Interval = TimeSpan.FromMilliseconds(700); netTimer.Tick += delegate { if (page != "net") { netTimer.Stop(); Unnerve_(); shownNet = null; netWired = false; if (netFresh.Count > 0) { List<string> seen = new List<string>(netFresh); netFresh.Clear(); Behind_(delegate { Lan.Edit(delegate(Lan w) { foreach (Thing t in w.All) if (seen.Contains(t.Id)) t.New = false; }); }, delegate(string say) { foreach (string x in seen) netFresh.Add(x); }); } return; } if (Window.IsVisible && Window.WindowState != WindowState.Minimized) { Nerve_(); NetFill(); } else Unnerve_(); }; }
            if (!netTimer.IsEnabled) { netTimer.Start(); GateLook(); } Nerve_(); NetFill();
        }
        void LookAt_(bool open) { if (example || Lan.Busy) return; netAsk = false; netNote = null; Behind_(delegate { List<Thing> news; string bad = Lan.Run(delegate { return link.Stats.Game != null; }, open, out news); Window.Dispatcher.BeginInvoke(new Action(delegate { netAsk = bad == Lan.Public; netNote = netAsk ? null : bad; NetFill(); })); }, delegate(string say) { netAsk = false; netNote = say; NetFill(); }); NetFill(); }
        internal static string Wire_(string[] w) { return w == null ? "" : string.Join("|", w) + "|"; }
        string[] netWire; bool netWired; // this computer, the router and what Windows says of the network; asked once for each visit
        void WireLook_()
        {
            if (example) { netWire = new string[] { "192.168.0.10", "192.168.0.1", Lang.T("Particular"), "1" }; return; } if (netWired) return; netWired = true; Behind_(delegate { Subnet n = Subnet.Now(); string[] w = n == null ? null : new string[] { n.Mine.ToString(), n.Gate.ToString(), n.Category == 0 ? Lang.T("Pública") : n.Category == 1 ? Lang.T("Particular") : n.Category == 2 ? Lang.T("De trabalho") : null, n.Online < 0 ? "" : n.Online.ToString() }; Window.Dispatcher.BeginInvoke(new Action(delegate { netWire = w; NetFill(); })); }, delegate(string say) { });
        }
        TextBlock Hidden_(string text) { TextBlock t = Small(text); t.Visibility = Visibility.Collapsed; return t; }
        /// Looking again, beside the title: it belongs to the whole page.
        void NetTools_(bool busy, int done) { WrapPanel row = Get<WrapPanel>("NetTools"); if (!busy) { row.Children.Add(Act(Lang.T("Olhar agora"), delegate { LookAt_(false); })); return; } TextBlock t = Large_(done + "%", 24); t.Margin = new Thickness(0, 0, 14, 0); t.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(t); row.Children.Add(Act(Lang.T("Parar"), delegate { if (!example) Lan.Stop = true; })); }
        static int Last_(string ip) { int n = 0; foreach (string p in (ip ?? "").Split('.')) { int v; int.TryParse(p, out v); n = n * 256 + v; } return n & 0xFFFFFF; }
        Button Main_(string text, Action go) { Button b = Act(text, go); b.Style = (Style)Window.Resources["Primary"]; return b; }
        TextBlock Note_(string text, string color) { TextBlock t = Small(text); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.Margin = new Thickness(0, 6, 0, 4); if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color); return t; }
        /// One of a few, the chosen one lit.
        FrameworkElement OneOf(string name, string[] words, int now, Action<int> set) { WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 8, 0, 0); AutomationProperties.SetName(w, name); for (int i = 0; i < words.Length; i++) { int n = i; Button b = Chip(words[i], delegate { if (!example) set(n); }); if (i == now) { b.SetResourceReference(Control.BackgroundProperty, "Picked"); b.FontWeight = FontWeights.SemiBold; } AutomationProperties.SetName(b, words[i] + (i == now ? Lang.T(", em uso") : "")); w.Children.Add(b); } return w; }
        static readonly int[] netPace = { 0, 30, 60, 360 };
        void Cadence_(StackPanel to) { Part_(to, Lang.T("Avisar quando alguém novo entrar"), null, delegate(StackPanel s) { FrameworkElement f = OneOf(Lang.T("Repetir sozinho"), new string[] { Lang.T("Nunca"), "30 min", "1 h", "6 h" }, Math.Max(0, Array.IndexOf(netPace, lan.Every)), delegate(int i) { Saved_(Lan.Edit(delegate(Lan w) { w.Every = netPace[i]; })); NetFill(); }); s.Children.Add(f); TextBlock t = Small(lan.Every > 0 ? Lang.T("Olho sozinho nesse intervalo, só nesta rede e nunca com jogo aberto.") : Lang.T("Só olho quando você pedir.")); t.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(t); Border cut = Rule(); cut.Margin = new Thickness(0, 12, 0, 10); s.Children.Add(cut); CheckBox c = new CheckBox(); c.IsChecked = !lan.Blind; c.Content = Words_(Lang.T("Medir também com a página fechada"), "!" + Lang.T("Seis perguntas curtas a cada 2 minutos, para contar o dia. Param com jogo aberto.")); AutomationProperties.SetName(c, Lang.T("Medir também com a página fechada")); c.Click += delegate { bool on = c.IsChecked == true; if (example) return; Saved_(Lan.Edit(delegate(Lan w) { w.Blind = !on; })); NetFill(); }; s.Children.Add(c); }); }
        /// What is known of one device and what it does from here.
        FrameworkElement Detail_(Thing t)
        {
            StackPanel m = new StackPanel(); if (!string.IsNullOrEmpty(t.Proof)) { TextBlock why = new TextBlock(); why.Text = Tied(t.Proof); why.TextWrapping = TextWrapping.Wrap; why.Margin = new Thickness(0, 0, 0, 10); m.Children.Add(why); } Doors_(m, t); FrameworkElement line = Nickname_(t, false, null); line.Margin = new Thickness(0, 10, 0, 12); m.Children.Add(line);
            List<string[]> facts = new List<string[]>(); Action<string, string> fact = delegate(string name, string v) { if (!string.IsNullOrEmpty(v)) facts.Add(new string[] { name, v }); }; fact(Lang.T("Endereço"), t.Ip); fact(Lang.T("Marca"), t.Brand); fact(Lang.T("Modelo"), t.Model); fact(Lang.T("Endereço físico"), t.Mac); if (t.Open.Count > 0) fact(Lang.T("Portas que atendem"), string.Join(", ", t.Open.ConvertAll<string>(delegate(int i) { return i.ToString(); }).ToArray())); fact(Lang.T("O que oferece"), string.Join(", ", t.Offers.ToArray())); fact(Lang.T("Primeira vez"), Day_(t.First)); fact(Lang.T("Última vez"), Day_(t.Last));
            System.Windows.Controls.Primitives.UniformGrid g = Fitted_(170); foreach (string[] f in facts) { StackPanel p = new StackPanel(); p.Margin = new Thickness(0, 0, 14, 8); p.Children.Add(Small(f[0])); TextBlock v = new TextBlock(); v.Text = f[1]; v.TextWrapping = TextWrapping.Wrap; p.Children.Add(v); g.Children.Add(p); } m.Children.Add(g);
            if (!t.Here) { Button forget = Act(Lang.T("Tirar da lista"), delegate { if (example) return; Saved_(Lan.Edit(delegate(Lan w) { w.All.RemoveAll(delegate(Thing x) { return x.Id == t.Id; }); })); openThing = null; NetFill(); }); forget.HorizontalAlignment = HorizontalAlignment.Left; m.Children.Add(forget); } return m;
        }
        void Focus_() { System.Windows.Input.Keyboard.ClearFocus(); }
        static string Day_(string at) { DateTime t = Store.Time(at); return t == DateTime.MinValue ? "–" : t.ToString(Lang.F("dd/MM/yyyy HH:mm"), Lang.Culture); }
        /// Invented house, only for the pictures and the tests.
        static Lan SampleLan()
        {
            Only(); Lan w = new Lan(); w.When = "2026-12-25 22:57:00"; w.Every = 60; w.Gate = "02:00:00:00:00:01"; Action<string, string, string, string, string[]> put = delegate(string ip, string name, string kind, string brand, string[] doors) { Thing t = new Thing { Id = "02:00:00:00:00:" + ip.Substring(ip.LastIndexOf('.') + 1).PadLeft(2, '0'), Ip = ip, Name = name, Kind = kind, Brand = brand, Here = true, First = "2026-12-02 19:20:00", Last = w.When }; t.Mac = t.Id; for (int i = 0; i + 1 < doors.Length; i += 2) t.Doors[doors[i]] = doors[i + 1]; w.All.Add(t); };
            put("192.168.0.1", Lang.T("Roteador da casa"), "router", null, new string[] { "igd", "http://192.168.0.1:49152/rootDesc.xml" }); put("192.168.0.10", "PC-DA-ANA", "computer", null, new string[0]); put("192.168.0.21", Lang.T("Câmera do portão"), "camera", null, new string[] { "onvif", "http://192.168.0.21/onvif/device_service" }); put("192.168.0.22", null, "maybe", null, new string[] { "rtsp", "554" }); put("192.168.0.30", Lang.T("TV da sala"), "tv", null, new string[] { "av", "http://192.168.0.30:9197/dmr" }); put("192.168.0.31", Lang.T("Cozinha"), "echo", "Amazon", new string[0]); put("192.168.0.40", Lang.T("Fita de LED da mesa"), "light", null, new string[] { "wled", "1" }); put("192.168.0.55", null, null, null, new string[0]);
            foreach (Thing t in w.All) t.Proof = t.Kind == "router" ? Lang.T("É por ele que esta casa sai para a internet.") : t.Kind == "computer" ? Lang.T("É este computador.") : t.Kind == "camera" ? Lang.T("Respondeu como câmera pelo ONVIF.") : t.Kind == "maybe" ? Lang.T("Tem aberta a porta ") + "554" + Lang.T(", usada por câmeras. Pode ser uma.") : t.Kind == "tv" ? Lang.T("Respondeu pelo SSDP como aparelho que toca vídeo ou som.") : t.Kind == "echo" ? Lang.T("Anunciou o serviço ") + "Alexa." : t.Kind == "light" ? Lang.T("Anunciou o serviço ") + "WLED." : Lang.T("Deve ser um celular ou notebook: os novos escondem a marca."); w.All[3].Open.Add(554); w.All[7].New = true; w.All[6].Here = false; string[][] offers = { new string[] { "UPnP", Lang.T("Página própria") }, new string[] { Lang.T("Arquivos") }, new string[] { "ONVIF", "RTSP" }, new string[] { "RTSP" }, new string[] { "DLNA", "Google Cast" }, new string[] { "Alexa" }, new string[] { "WLED" }, new string[0] }; for (int i = 0; i < 8; i++) { w.All[i].Offers.AddRange(offers[i]); w.All[i].First = i == 7 ? "2026-12-25 22:41:00" : i == 4 ? "2026-12-19 20:10:00" : w.All[i].First; } return w;
        }
    }
}
