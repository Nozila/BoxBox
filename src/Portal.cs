using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Xml;

namespace BoxBox
{
    /// A door of the router, open from the internet to a device of the house.
    public sealed class Gap { public int Outside { get; set; } public int Inside { get; set; } public string Kind { get; set; } public string To { get; set; } public string Why { get; set; } public bool On { get; set; } public int Left { get; set; } /* seconds until it closes by itself; 0 is never */ public string From { get; set; } /* the only one that may enter; empty is anybody */ }
    sealed class PortalTrouble : Exception { public readonly int Code; public PortalTrouble(string say, int code) : base(say) { Code = code; } }

    /// The router, by the language it uses with the programs of the house: UPnP. Reading changes nothing; opening and gapShut only happen after the person reads what it does and says yes.
    /// https://openconnectivity.org/developer/specifications/upnp-resources/upnp/internet-gateway-device-igd-v-2-0/
    sealed class Portal
    {
        public string Maker, Model, Outside, State, Page; public int Up = -1; public List<Gap> Gaps = new List<Gap>(); public bool Whole = true; Uri control; string kind; readonly string ip; Portal(string ip) { this.ip = ip; } // Whole: false when it has more doors than were read
        internal static Portal Find(string description, string ip)
        {
            Uri u = Yard.Own(description, ip); Back b = u == null ? null : Yard.Ask(u, "GET", null, null, null, null, 262144, 5000); if (b == null || b.Code != 200) throw new PortalTrouble(Lang.T("O roteador não respondeu."), 0); XmlDocument d = Yard.Xml(b.Body); Portal p = new Portal(ip); p.Maker = Yard.One(d, "manufacturer"); p.Model = Yard.One(d, "modelName"); Uri page = Yard.Own(Yard.One(d, "presentationURL"), ip); p.Page = page == null ? "http://" + ip + "/" : page.AbsoluteUri;
            foreach (string want in new string[] { "WANIPConnection", "WANPPPConnection" }) foreach (XmlElement s in Yard.All(d, "service")) { string k = Yard.One(s, "serviceType") ?? "", at = Yard.One(s, "controlURL"); Match m = Regex.Match(k, @"^urn:schemas-upnp-org:service:" + want + @":[12]$"); Uri to; if (!m.Success || at == null || p.control != null || !Uri.TryCreate(u, at, out to)) continue; to = Yard.Own(to.AbsoluteUri, ip); if (to == null) continue; p.control = to; p.kind = k; } if (p.control == null) throw new PortalTrouble(Lang.T("O roteador não deixa os programas da casa verem as portas dele. O UPnP está desligado, ou ele não tem."), 0); return p;
        }
        XmlDocument Say(string what, params string[] pairs)
        {
            StringBuilder s = new StringBuilder("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:" + what + " xmlns:u=\"" + kind + "\">"); for (int i = 0; i + 1 < pairs.Length; i += 2) s.Append('<').Append(pairs[i]).Append('>').Append(Yard.Safe(pairs[i + 1])).Append("</").Append(pairs[i]).Append('>'); s.Append("</u:" + what + "></s:Body></s:Envelope>");
            Back b = Yard.Ask(control, "POST", Encoding.UTF8.GetBytes(s.ToString()), "text/xml; charset=\"utf-8\"", null, null, 65536, 6000, "SOAPAction: \"" + kind + "#" + what + "\""); if (b == null) throw new PortalTrouble(Lang.T("O roteador não respondeu."), 0); XmlDocument d = Yard.Xml(b.Body); if (b.Code == 200 && Yard.All(d, "Fault").Count == 0) return d; int code; int.TryParse(Yard.One(d, "errorCode"), out code);
            throw new PortalTrouble(code == 718 ? Lang.T("Essa porta já está aberta para outro aparelho.") : code == 725 ? Lang.T("Este roteador só abre portas sem hora para fechar. Escolha “até eu fechar”.") : code == 606 || b.Code == 401 || b.Code == 403 ? Lang.T("O roteador não deixa programas mudarem isso. Só pelo painel dele.") : Lang.T("O roteador recusou o pedido") + (code > 0 ? " (" + code + ")." : "."), code);
        }
        /// Everything there is to see. Changes nothing.
        internal void Read()
        {
            try { IPAddress i; string s = Yard.One(Say("GetExternalIPAddress"), "NewExternalIPAddress"); Outside = IPAddress.TryParse(s ?? "", out i) ? i.ToString() : null; } catch (PortalTrouble) { } try { XmlDocument d = Say("GetStatusInfo"); State = Yard.One(d, "NewConnectionStatus"); int v; Up = int.TryParse(Yard.One(d, "NewUptime"), out v) && v > 0 ? v : -1; } catch (PortalTrouble) { }
            Gaps.Clear(); Whole = false; for (int n = 0; n < 128; n++) { XmlDocument d; try { d = Say("GetGenericPortMappingEntry", "NewPortMappingIndex", n.ToString()); } catch (PortalTrouble e) { Whole = e.Code == 713 || e.Code == 714 || e.Code == 402 && n > 0; if (n == 0 && e.Code == 0) throw; break; } Func<string, int> i = delegate(string k) { int v; return int.TryParse(Yard.One(d, k), out v) ? v : 0; }; Gap g = new Gap { Outside = i("NewExternalPort"), Inside = i("NewInternalPort"), Kind = Yard.One(d, "NewProtocol") == "UDP" ? "UDP" : "TCP", To = Yard.One(d, "NewInternalClient"), Why = Yard.One(d, "NewPortMappingDescription"), On = i("NewEnabled") != 0, Left = i("NewLeaseDuration"), From = Yard.One(d, "NewRemoteHost") }; if (g.Outside > 0) Gaps.Add(g); }
        }
        /// Only to this computer: what the other devices need is asked in the panel of the router.
        internal void Open(int port, string protocol, string mine, int seconds) { if (port < 1 || port > 65535 || protocol != "TCP" && protocol != "UDP" || !Yard.Home(mine)) throw new PortalTrouble(Lang.T("Essa porta não existe."), 0); Say("AddPortMapping", "NewRemoteHost", "", "NewExternalPort", port.ToString(), "NewProtocol", protocol, "NewInternalPort", port.ToString(), "NewInternalClient", mine, "NewEnabled", "1", "NewPortMappingDescription", "Box Box", "NewLeaseDuration", seconds.ToString()); }
        internal void Close(Gap g) { Say("DeletePortMapping", "NewRemoteHost", g.From ?? "", "NewExternalPort", g.Outside.ToString(), "NewProtocol", g.Kind); }

        internal static Portal Sample(string ip) { Portal p = new Portal(ip); p.Maker = "Exemplo"; p.Model = "R-100"; p.Page = "http://" + ip + "/"; p.Outside = "203.0.113.7"; p.Up = 432000; p.Gaps.Add(new Gap { Outside = 25565, Inside = 25565, Kind = "TCP", To = "192.168.0.10", Why = "Lua Torta", On = true, Left = 12600 }); p.Gaps.Add(new Gap { Outside = 8554, Inside = 554, Kind = "TCP", To = "192.168.0.21", Why = "RTSP", On = true }); return p; }

        // ---- what it means
        /// The provider put many houses behind the same address: a door opened here leads nowhere.
        internal static bool Shared(string outside) { IPAddress i; return IPAddress.TryParse(outside ?? "", out i) && !Web.Public(i); }
        static readonly Dictionary<int, string> Risky = new Dictionary<int, string> { { 21, Lang.T("arquivos") }, { 22, Lang.T("comandos a distância") }, { 23, Lang.T("comandos a distância, sem proteção") }, { 80, Lang.T("a página de um aparelho") }, { 445, Lang.T("arquivos do Windows") }, { 3389, Lang.T("a tela do Windows") }, { 5900, Lang.T("a tela do computador") }, { 554, Lang.T("vídeo de câmera") }, { 8000, Lang.T("câmera ou gravador") }, { 8080, Lang.T("a página de um aparelho") }, { 34567, Lang.T("câmera ou gravador") }, { 37777, Lang.T("câmera ou gravador") } };
        /// What deserves attention, the worst first. Kind as in the advices: bad, warn, info or good.
        internal static List<Insight> Judge(Portal p, Lan w)
        {
            List<Insight> l = new List<Insight>(); foreach (Gap g in p.Gaps)
            {
                if (!g.On) continue; Thing t = w.All.Find(delegate(Thing x) { return x.Ip == g.To; }); string who = t == null ? g.To : t.Title, much; Risky.TryGetValue(g.Inside, out much); bool cam = t != null && (t.Kind == "camera" || t.Kind == "maybe"); if (!cam && much == null) continue;
                l.Add(new Insight { Kind = "bad", Title = cam ? Lang.T("Câmera aberta para a internet: ") + who : Lang.T("Porta de risco aberta: ") + g.Outside, Text = (cam ? Lang.T("Qualquer pessoa na internet alcança essa câmera pela porta ") + g.Outside + Lang.T(". Se a senha for fraca, ela vê a sua casa.") : Lang.T("Ela dá em ") + who + Lang.T(" e serve para ") + much + ".") + Lang.T(" Feche se você não abriu de propósito.") });
            }
            int open = p.Gaps.FindAll(delegate(Gap g) { return g.On; }).Count; if (Shared(p.Outside)) l.Add(new Insight { Kind = "info", Title = Lang.T("O provedor divide o seu endereço"), Text = Lang.T("O endereço de fora do roteador (") + p.Outside + Lang.T(") não é da internet. Abrir porta aqui não basta para alguém de fora entrar: peça um IP público ao provedor.") });
            l.Add(new Insight { Kind = open > 0 ? "warn" : "info", Title = Lang.T("O UPnP está ligado"), Text = Lang.T("Com ele, qualquer programa da sua rede abre portas sem perguntar. Jogos usam isso. Se você não precisa, desligue no painel do roteador.") }); if (l.Count == 1 && open == 0 && p.Whole) l.Insert(0, new Insight { Kind = "good", Title = Lang.T("Nenhuma porta aberta por UPnP"), Text = Lang.T("As que foram abertas à mão no painel do roteador podem não aparecer aqui.") }); return l;
        }
        internal static string Span(int seconds) { return seconds >= 86400 ? seconds / 86400 + (seconds / 86400 == 1 ? Lang.T(" dia") : Lang.T(" dias")) : seconds >= 3600 ? seconds / 3600 + " h" : Math.Max(1, seconds / 60) + " min"; }
        /// The words of the question, always the same ones, wherever it is asked.
        internal static string Warn(int port, string kind, string mine, int seconds) { return Lang.T("Abrir a porta ") + port + " " + kind + Lang.T(" da internet para este computador (") + mine + Lang.T("). Qualquer pessoa na internet vai poder tentar entrar por ela, ") + (seconds == 0 ? Lang.T("até você fechar.") : Lang.T("por ") + Span(seconds) + "."); }
    }

    sealed partial class Ui
    {
        Portal portal; string gateNote; bool gateBusy, gateNew; int gateMark, askPort, askTime = 3600; string askKind = "TCP"; Gap gapShut;
        static readonly int[] gateTimes = { 3600, 21600, 0 };
        string GateKey() { return gateMark + "|" + gateNote + gateBusy + gateNew + askPort + askKind + askTime + (gapShut == null ? "" : gapShut.Outside + gapShut.Kind); }
        Thing Router { get { return lan == null ? null : lan.All.Find(delegate(Thing t) { return t.Kind == "router" && t.Door("igd") != null; }) ?? lan.All.Find(delegate(Thing t) { return t.Kind == "router"; }); } }
        void GateLook() { if (lan == null) lan = Lan.Now; Thing r = Router; if (r == null || r.Door("igd") == null || portal != null) return; GateDo(null); }
        /// Reads again after doing something, so that what is shown is what the router says and not what was asked.
        void GateDo(Action<Portal> what)
        {
            Thing r = Router; if (example || gateBusy || r == null || r.Door("igd") == null) return; string at = r.Door("igd"), ip = r.Ip; gateBusy = true; gateNote = null; ThreadPool.QueueUserWorkItem(delegate { string bad = null; Portal p = null; try { p = Portal.Find(at, ip); if (what != null) try { what(p); } catch (PortalTrouble e) { bad = e.Message; } p.Read(); } catch (PortalTrouble e) { bad = bad ?? e.Message; } catch (UriFormatException) { bad = Lang.T("O roteador não respondeu."); } Window.Dispatcher.BeginInvoke(new Action(delegate { gateBusy = false; if (p != null) portal = p; gateNote = bad; gateMark++; NetFill(); })); }); NetFill();
        }
        internal static string Mine_() { Subnet n = Subnet.Now(); return n == null ? null : n.Mine.ToString(); }
        void Gate_(StackPanel to)
        {
            Thing r = Router; if (r == null) return; if (example && portal == null) portal = SamplePortal(r); Part_(to, Lang.T("Roteador"), gateBusy ? Lang.T("Lendo…") : null, delegate(StackPanel s)
            {
                TextBlock n = new TextBlock(); n.Text = portal != null && portal.Model != null ? (portal.Maker == null || portal.Model.StartsWith(portal.Maker) ? "" : portal.Maker + " ") + portal.Model : r.Title; n.FontWeight = FontWeights.SemiBold; n.TextWrapping = TextWrapping.Wrap; n.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(n);
                if (portal != null) { List<string> l = new List<string>(); if (portal.Outside != null) l.Add(Lang.T("Endereço na internet: ") + portal.Outside); if (portal.Up > 0) l.Add(Lang.T("Conectado há ") + Portal.Span(portal.Up)); if (l.Count > 0) s.Children.Add(Note_(string.Join("\n", l.ToArray()), null)); } else if (r.Door("igd") == null) s.Children.Add(Note_(Lang.T("Ele não respondeu por UPnP, então as portas só aparecem no painel dele."), null));
                if (gateNote != null) s.Children.Add(Note_(gateNote, "Hot")); string page = portal == null ? "http://" + r.Ip + "/" : portal.Page; Button panel = Act(Lang.T("Abrir o painel"), delegate { if (example) return; try { using (System.Diagnostics.Process.Start(page)) { } } catch (System.ComponentModel.Win32Exception) { gateNote = Lang.T("O Windows não abriu o navegador."); NetFill(); } }); panel.Margin = new Thickness(0, 6, 0, 4); panel.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(panel); s.Children.Add(Note_(Lang.T("A senha do painel é digitada por você, na página dele. O resto dos ajustes depende do modelo: entre e peça ao agente o que quer mudar."), null));
            }); if (portal == null) return;
            Part_(to, Lang.T("Portas abertas"), portal.Gaps.Count.ToString() + (portal.Whole ? "" : "+"), delegate(StackPanel s)
            {
                if (portal.Gaps.Count == 0) s.Children.Add(Note_(Lang.T("Nenhuma aberta por programas da casa."), null)); foreach (Gap x in portal.Gaps) { Gap g = x; if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Gap_(g)); }
                if (!gateNew) { Button more = Act(Lang.T("Abrir uma porta"), delegate { gateNew = true; askPort = 0; NetFill(); }); more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 10, 0, 4); s.Children.Add(more); } else NewGap_(s);
            });
            Part_(to, Lang.T("Segurança"), null, delegate(StackPanel s) { foreach (Insight i in Portal.Judge(portal, lan)) Say(s, i); });
        }
        FrameworkElement Gap_(Gap g)
        {
            StackPanel all = new StackPanel(); all.Margin = new Thickness(0, 9, 0, 9); DockPanel d = new DockPanel(); Thing t = lan.All.Find(delegate(Thing x) { return x.Ip == g.To; }); if (gapShut != g) { Button b = Chip(Lang.T("Fechar"), delegate { gapShut = g; NetFill(); }); b.Margin = new Thickness(8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, Lang.T("Fechar a porta ") + g.Outside); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); } StackPanel p = new StackPanel(); TextBlock n = new TextBlock(); n.Text = g.Outside + (g.Inside == g.Outside ? "" : " → " + g.Inside) + " " + g.Kind; n.FontWeight = FontWeights.SemiBold; p.Children.Add(n); TextBlock w = Small((t == null ? g.To : t.Title) + (g.Why == null ? "" : ", " + g.Why) + (g.On ? "" : Lang.T(", desligada")) + (g.Left > 0 ? Lang.T(", fecha em ") + Portal.Span(g.Left) : "")); w.TextWrapping = TextWrapping.Wrap; p.Children.Add(w); d.Children.Add(p); all.Children.Add(d);
            if (gapShut == g) { all.Children.Add(Note_(Lang.T("Fechar esta porta? O programa que a abriu pode parar de receber conexões de fora."), null)); all.Children.Add(Side(Act(Lang.T("Fechar a porta"), delegate { gapShut = null; GateDo(delegate(Portal x) { x.Close(g); }); }), Act(Lang.T("Cancelar"), delegate { gapShut = null; NetFill(); }))); } return all;
        }
        void NewGap_(StackPanel s)
        {
            if (askPort > 0) { string mine = example ? "192.168.0.10" : Mine_(); if (mine == null) { gateNew = false; return; } s.Children.Add(Note_(Portal.Warn(askPort, askKind, mine, askTime), "Hot")); int port = askPort, time = askTime; string kind = askKind; s.Children.Add(Side(Act(Lang.T("Abrir a porta"), delegate { gateNew = false; askPort = 0; GateDo(delegate(Portal p) { p.Open(port, kind, mine, time); }); }), Act(Lang.T("Cancelar"), delegate { gateNew = false; askPort = 0; NetFill(); }))); return; }
            TextBox box = new TextBox(); box.Width = 110; box.MaxLength = 5; AutomationProperties.SetName(box, Lang.T("Número da porta")); Action next = delegate { int v; if (int.TryParse(box.Text.Trim(), out v) && v > 0 && v < 65536) { askPort = v; Focus_(); } else gateNote = Lang.T("A porta é um número de 1 a 65535."); NetFill(); }; FrameworkElement field = Hinted(box, "25565"); field.HorizontalAlignment = HorizontalAlignment.Left; field.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(field); s.Children.Add(OneOf(Lang.T("Tipo"), new string[] { "TCP", "UDP" }, askKind == "UDP" ? 1 : 0, delegate(int i) { askKind = i == 1 ? "UDP" : "TCP"; Focus_(); NetFill(); })); s.Children.Add(OneOf(Lang.T("Por quanto tempo"), new string[] { "1 h", "6 h", Lang.T("até eu fechar") }, Math.Max(0, Array.IndexOf(gateTimes, askTime)), delegate(int i) { askTime = gateTimes[i]; Focus_(); NetFill(); })); StackPanel both = Side(Act(Lang.T("Continuar"), next), Act(Lang.T("Cancelar"), delegate { gateNew = false; NetFill(); })); both.Margin = new Thickness(0, 6, 0, 4); s.Children.Add(both);
        }
        static Portal SamplePortal(Thing r) { Only(); Portal p = Portal.Sample(r.Ip); return p; }
    }
}
