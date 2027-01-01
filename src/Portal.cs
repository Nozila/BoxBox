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
    public sealed class Gap { public int Outside { get; set; } public int Inside { get; set; } public string Kind { get; set; } public string To { get; set; } public string Why { get; set; } public bool On { get; set; } public int Left { get; set; } /* seconds until it closes by itself; 0 is never */ public string From { get; set; } /* the only one that may enter; empty is anybody */ internal bool Deep; /* only seen with the password of the router */ }
    sealed class PortalTrouble : Exception { public readonly int Code; public PortalTrouble(string say, int code) : base(say) { Code = code; } }

    /// The router, by the language it uses with the programs of the house: UPnP. Reading changes nothing; opening and gapShut only happen after the person reads what it does and says yes.
    /// https://openconnectivity.org/developer/specifications/upnp-resources/upnp/internet-gateway-device-igd-v-2-0/
    sealed class Portal
    {
        public string Maker, Model, Outside, State, Page; public int Up = -1; public List<Gap> Gaps = new List<Gap>(); public bool Whole = true; Uri control; string kind; readonly string ip; Portal(string ip) { this.ip = ip; } string user, pass; internal Portal Inner; internal string Version, Note; internal List<string[]> Radios = new List<string[]>(); readonly List<KeyValuePair<string, Uri>> rooms = new List<KeyValuePair<string, Uri>>(); // Whole: false when it has more doors than were read
        internal static Portal Find(string description, string ip, string user = null, string pass = null)
        {
            Uri u = Yard.Own(description, ip); Back b = u == null ? null : Yard.Ask(u, "GET", null, null, null, null, 262144, 5000); if (b == null || b.Code != 200) throw new PortalTrouble(Lang.T("O roteador não respondeu."), 0); XmlDocument d = Yard.Xml(b.Body); Portal p = new Portal(ip); p.user = user; p.pass = pass; p.Maker = Yard.One(d, "manufacturer"); p.Model = Yard.One(d, "modelName"); Uri page = Yard.Own(Yard.One(d, "presentationURL"), ip); p.Page = page == null || p.Deep ? "http://" + ip + "/" : page.AbsoluteUri;
            string family = p.Deep ? "dslforum-org" : "schemas-upnp-org"; foreach (XmlElement s in Yard.All(d, "service")) { string k = Yard.One(s, "serviceType") ?? "", at = Yard.One(s, "controlURL"); Uri to; if (p.rooms.Count > 80 || at == null || !Regex.IsMatch(k, "^urn:" + family + @":service:[\w-]{1,60}:\d$") || !Uri.TryCreate(u, at, out to)) continue; to = Yard.Own(to.AbsoluteUri, ip); if (to != null) p.rooms.Add(new KeyValuePair<string, Uri>(k, to)); }
            if (p.Deep) p.Enter(); List<KeyValuePair<string, Uri>> ways = new List<KeyValuePair<string, Uri>>(); foreach (string want in new string[] { "WANIPConnection", "WANPPPConnection" }) ways.AddRange(p.rooms.FindAll(delegate(KeyValuePair<string, Uri> x) { return Regex.IsMatch(x.Key, ":" + want + ":[12]$"); })); if (ways.Count == 0) { if (p.Deep) return p; throw new PortalTrouble(Lang.T("O roteador não deixa os programas da casa verem as portas dele. O UPnP está desligado, ou ele não tem."), 0); }
            KeyValuePair<string, Uri> way = ways[0]; if (ways.Count > 1) foreach (KeyValuePair<string, Uri> x in ways) try { if (Yard.One(p.Tell(x, "GetStatusInfo"), "NewConnectionStatus") == "Connected") { way = x; break; } } catch (PortalTrouble) { } /* many offer the two kinds of connection and only use one */ p.control = way.Value; p.kind = way.Key; return p;
        }
        // ---- the other language, TR-064, that asks for the password of the router and also shows the doors opened by hand
        internal const string Slot = "roteador"; bool Deep { get { return pass != null; } }
        internal static string[] Secret(string id) { try { object[] o = Ai.List(Ai.Js().DeserializeObject(Pockets.Get(Slot, id) ?? "[]")); return o.Length == 2 ? new string[] { o[0] as string, o[1] as string } : null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        /// Empty user is the one the makers left for this language.
        internal static bool Secret(string id, string user, string pass) { return Pockets.Put(Slot, id, pass == null ? null : Ai.Js().Serialize(new object[] { string.IsNullOrEmpty(user) ? "dslf-config" : user, pass })); }
        /// Is there any way of reading this one?
        internal static bool Can(Thing r) { return r != null && (r.Door("igd") != null || r.Door("tr64") != null && Secret(r.Id) != null); }
        /// The router by every way that is open. A password it refused is erased at once and never tried again: some of them lock themselves.
        internal static Portal Of(Thing r)
        {
            Portal p = null; PortalTrouble why = null; if (r.Door("igd") != null) try { p = Find(r.Door("igd"), r.Ip); } catch (PortalTrouble e) { why = e; }
            string[] k = r.Door("tr64") == null ? null : Secret(r.Id); if (k != null) try { Portal deep = Find(r.Door("tr64"), r.Ip, k[0], k[1]); if (p == null) p = deep; else p.Inner = deep; } catch (PortalTrouble e) { if (e.Code == 401) Secret(r.Id, null, null); if (p == null) throw; p.Note = e.Message; } if (p == null) throw why ?? new PortalTrouble(Lang.T("O roteador não respondeu."), 0); return p;
        }
        /// The first question, which proves the password before any other is asked.
        void Enter()
        {
            KeyValuePair<string, Uri> x = rooms.Find(delegate(KeyValuePair<string, Uri> y) { return y.Key.Contains(":DeviceInfo:"); }); if (x.Value == null) throw new PortalTrouble(Lang.T("O roteador recusou o pedido") + ".", 0); XmlDocument d = Tell(x, "GetInfo"); Model = Yard.One(d, "NewModelName") ?? Model; Version = Yard.One(d, "NewSoftwareVersion"); int v; if (int.TryParse(Yard.One(d, "NewUpTime"), out v) && v > 0) Up = v;
        }
        void Radio() { Radios.Clear(); foreach (KeyValuePair<string, Uri> x in rooms) if (x.Key.Contains(":WLANConfiguration:") && Radios.Count < 4) try { XmlDocument d = Tell(x, "GetInfo"); Radios.Add(new string[] { Yard.One(d, "NewSSID") ?? "Wi-Fi", Yard.One(d, "NewChannel") ?? "", Yard.One(d, "NewEnable") == "1" ? "1" : "", Yard.One(d, "NewBeaconType") ?? "" }); } catch (PortalTrouble) { } }
        XmlDocument Say(string what, params string[] pairs) { if (control == null) throw new PortalTrouble(Lang.T("O roteador recusou o pedido") + ".", 401); return Tell(new KeyValuePair<string, Uri>(kind, control), what, pairs); }
        XmlDocument Tell(KeyValuePair<string, Uri> to, string what, params string[] pairs)
        {
            StringBuilder s = new StringBuilder("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:" + what + " xmlns:u=\"" + to.Key + "\">"); for (int i = 0; i + 1 < pairs.Length; i += 2) s.Append('<').Append(pairs[i]).Append('>').Append(Yard.Safe(pairs[i + 1])).Append("</").Append(pairs[i]).Append('>'); s.Append("</u:" + what + "></s:Body></s:Envelope>");
            byte[] body = Encoding.UTF8.GetBytes(s.ToString()); const string type = "text/xml; charset=\"utf-8\""; string head = "SOAPAction: \"" + to.Key + "#" + what + "\""; Back b = Deep ? Yard.Shy(to.Value, body, type, user, pass, 65536, 6000, head) : Yard.Ask(to.Value, "POST", body, type, null, null, 65536, 6000, head); if (b == null) throw new PortalTrouble(Lang.T("O roteador não respondeu."), 0); XmlDocument d = Yard.Xml(b.Body); if (b.Code == 200 && Yard.All(d, "Fault").Count == 0) return d; int code; int.TryParse(Yard.One(d, "errorCode"), out code);
            if (Deep && (b.Code == 401 || b.Code == 403)) throw Regex.IsMatch(b.Auth ?? "Digest", @"\bDigest\b", RegexOptions.IgnoreCase) ? new PortalTrouble(Lang.T("O roteador não aceitou o usuário ou a senha. Apaguei o que você tinha digitado; confira e digite de novo."), 401) : new PortalTrouble(Lang.T("Este roteador pede a senha aberta pela rede. Não mandei."), 401);
            throw new PortalTrouble(code == 718 ? Lang.T("Essa porta já está aberta para outro aparelho.") : code == 725 ? Lang.T("Este roteador só abre portas sem hora para fechar. Escolha “até eu fechar”.") : code == 606 || b.Code == 401 || b.Code == 403 ? Lang.T("O roteador não deixa programas mudarem isso. Só pelo painel dele.") : Lang.T("O roteador recusou o pedido") + (code > 0 ? " (" + code + ")." : "."), code);
        }
        /// Everything there is to see. Changes nothing.
        internal void Read()
        {
            try { IPAddress i; string s = Yard.One(Say("GetExternalIPAddress"), "NewExternalIPAddress"); Outside = IPAddress.TryParse(s ?? "", out i) ? i.ToString() : null; } catch (PortalTrouble) { } try { XmlDocument d = Say("GetStatusInfo"); State = Yard.One(d, "NewConnectionStatus"); int v; Up = int.TryParse(Yard.One(d, "NewUptime"), out v) && v > 0 ? v : -1; } catch (PortalTrouble) { }
            Gaps.Clear(); Whole = false; for (int n = 0; n < 128; n++) { XmlDocument d; try { d = Say("GetGenericPortMappingEntry", "NewPortMappingIndex", n.ToString()); } catch (PortalTrouble e) { Whole = e.Code == 713 || e.Code == 714 || e.Code == 402 && n > 0; if (n == 0 && e.Code == 0) throw; break; } Func<string, int> i = delegate(string k) { int v; return int.TryParse(Yard.One(d, k), out v) ? v : 0; }; Gap g = new Gap { Outside = i("NewExternalPort"), Inside = i("NewInternalPort"), Kind = Yard.One(d, "NewProtocol") == "UDP" ? "UDP" : "TCP", To = Yard.One(d, "NewInternalClient"), Why = Yard.One(d, "NewPortMappingDescription"), On = i("NewEnabled") != 0, Left = i("NewLeaseDuration"), From = Yard.One(d, "NewRemoteHost") }; if (g.Outside > 0) Gaps.Add(g); }
            if (Deep) Radio(); if (Inner == null) return; try { Inner.Read(); } catch (PortalTrouble e) { Note = e.Message; } Version = Inner.Version; Radios = Inner.Radios; foreach (Gap g in Inner.Gaps) if (!Gaps.Exists(delegate(Gap x) { return x.Outside == g.Outside && x.Kind == g.Kind; })) { g.Deep = true; Gaps.Add(g); }
        }
        /// to: another device of the house; without it, this computer. For another one there is always an hour to close: nobody would remember a door that is not theirs.
        internal void Open(int port, string protocol, string mine, int seconds, string to = null)
        {
            if (port < 1 || port > 65535 || protocol != "TCP" && protocol != "UDP" || !Yard.Home(mine) || to != null && (!Yard.Home(to) || IPAddress.IsLoopback(IPAddress.Parse(to)) && !IPAddress.IsLoopback(IPAddress.Parse(ip)))) throw new PortalTrouble(Lang.T("Essa porta não existe."), 0); if (Deep) throw new PortalTrouble(Lang.T("Por este caminho eu só leio e fecho. Para abrir, ligue o UPnP no painel dele ou abra por lá."), 0); if (to == mine) to = null; if (to == ip) throw new PortalTrouble(Lang.T("Não abro porta para o próprio roteador."), 0); if (to != null && (seconds <= 0 || seconds > 86400)) throw new PortalTrouble(Lang.T("Para outro aparelho, só com hora para fechar, de no máximo um dia."), 0);
            string who = to ?? mine; if (seconds > 0 && !Doorman.Note(port, protocol, who, DateTime.Now.AddSeconds(seconds))) throw new PortalTrouble(Lang.T("Não consegui anotar a hora de fechar, então não abri a porta. Tente de novo; se repetir, veja se o disco está cheio."), 0); /* written before it opens: if the program dies in the next second, somebody still knows */
            try { Map(port, protocol, who, seconds); } catch (PortalTrouble e) { if (e.Code != 0) Doorman.Forget(port, protocol); /* without an answer, it may have opened */ if (to == null || e.Code != 725 && e.Code != 606) throw; throw new PortalTrouble(e.Code == 725 ? Lang.T("Este roteador só abre portas sem hora para fechar, e isso eu não faço para outro aparelho. Abra pelo painel dele.") : Lang.T("Este roteador só deixa cada aparelho abrir porta para si mesmo. Abra pelo painel dele."), e.Code); }
            if (seconds <= 0) { Doorman.Forget(port, protocol); /* the hour of before is not of this one, which stays until the person closes it */ return; } Read(); Gap g = Gaps.Find(delegate(Gap x) { return x.Outside == port && x.Kind == protocol; }); if (g != null && g.To == who && g.Left <= 0) { try { Close(g); } catch (PortalTrouble) { Doorman.Note(port, protocol, who, DateTime.Now); throw new PortalTrouble(Lang.T("O roteador abriu sem hora para fechar e não me deixou fechar. Feche agora pelo painel dele."), 725); } Read(); throw new PortalTrouble(Lang.T("O roteador abriu sem hora para fechar, então fechei de novo. Abra pelo painel dele."), 725); }
            if (g != null && g.To == who && !Doorman.Ours(g.Why)) Doorman.Called(port, protocol, g.Why); // some routers write their own words over the name that was sent
        }
        void Map(int port, string protocol, string mine, int seconds) { Say("AddPortMapping", "NewRemoteHost", "", "NewExternalPort", port.ToString(), "NewProtocol", protocol, "NewInternalPort", port.ToString(), "NewInternalClient", mine, "NewEnabled", "1", "NewPortMappingDescription", "Box Box", "NewLeaseDuration", seconds.ToString()); }
        internal void Close(Gap g) { if (g.Deep && Inner != null) { Inner.Close(g); return; } Say("DeletePortMapping", "NewRemoteHost", g.From ?? "", "NewExternalPort", g.Outside.ToString(), "NewProtocol", g.Kind); Doorman.Forget(g.Outside, g.Kind); }

        internal static Portal Sample(string ip) { Portal p = new Portal(ip); p.Maker = "Exemplo"; p.Model = "R-100"; p.Page = "http://" + ip + "/"; p.Outside = "203.0.113.7"; p.Up = 432000; p.Gaps.Add(new Gap { Outside = 25565, Inside = 25565, Kind = "TCP", To = "192.168.0.10", Why = "Lua Torta", On = true, Left = 12600 }); p.Gaps.Add(new Gap { Outside = 8554, Inside = 554, Kind = "TCP", To = "192.168.0.21", Why = "RTSP", On = true }); return p; }

        // ---- what it means
        /// The provider put many houses behind the same address: a door opened here leads nowhere.
        internal static bool Shared(string outside) { IPAddress i; return IPAddress.TryParse(outside ?? "", out i) && !Web.Public(i); }
        static readonly Dictionary<int, string> Risky = new Dictionary<int, string> { { 21, Lang.T("arquivos") }, { 22, Lang.T("comandos a distância") }, { 23, Lang.T("comandos a distância, sem proteção") }, { 80, Lang.T("a página de um aparelho") }, { 445, Lang.T("arquivos do Windows") }, { 3389, Lang.T("a tela do Windows") }, { 5900, Lang.T("a tela do computador") }, { 554, Lang.T("vídeo de câmera") }, { 8000, Lang.T("câmera ou gravador") }, { 8080, Lang.T("a página de um aparelho") }, { 34567, Lang.T("câmera ou gravador") }, { 37777, Lang.T("câmera ou gravador") } };
        /// Whether an open door is dangerous: it leads to a camera or to something that is not made to be on the internet.
        internal static bool Grave(Gap g, Thing t) { return g.On && (t != null && (t.Kind == "camera" || t.Kind == "maybe") || Risky.ContainsKey(g.Inside)); }
        internal static string Use(int port) { string s; Risky.TryGetValue(port, out s); return s; }
        /// What deserves attention, the worst first. Kind as in the advices: bad, warn, info or good.
        internal static List<Insight> Judge(Portal p, Lan w)
        {
            List<Insight> l = new List<Insight>(); foreach (Gap g in p.Gaps)
            {
                if (!g.On) continue; Thing t = w.All.Find(delegate(Thing x) { return x.Ip == g.To; }); string who = t == null ? g.To : t.Title, much; Risky.TryGetValue(g.Inside, out much); bool cam = t != null && (t.Kind == "camera" || t.Kind == "maybe"); if (!cam && much == null) continue;
                l.Add(new Insight { Kind = "bad", Title = cam ? Lang.T("Câmera aberta para a internet: ") + who : Lang.T("Porta de risco aberta: ") + g.Outside, Text = (cam ? Lang.T("Qualquer pessoa na internet alcança essa câmera pela porta ") + g.Outside + Lang.T(". Se a senha for fraca, ela vê a sua casa.") : Lang.T("Ela dá em ") + who + Lang.T(" e serve para ") + much + ".") + Lang.T(" Feche se você não abriu de propósito.") });
            }
            int open = p.Gaps.FindAll(delegate(Gap g) { return g.On; }).Count; if (Shared(p.Outside)) l.Add(new Insight { Kind = "info", Title = Lang.T("O provedor divide o seu endereço"), Text = Lang.T("O endereço de fora do roteador (") + p.Outside + Lang.T(") não é da internet. Abrir porta aqui não basta para alguém de fora entrar: peça um IP público ao provedor.") });
            l.Add(new Insight { Kind = l.Exists(delegate(Insight x) { return x.Kind == "bad"; }) ? "warn" : "info", Title = Lang.T("O UPnP está ligado"), Text = Lang.T("Com ele, qualquer programa da sua rede abre portas sem perguntar. Jogos usam isso. Se você não precisa, desligue no painel do roteador.") }); if (p.Deep) l.RemoveAt(l.Count - 1); foreach (string[] r in p.Radios) if (r[2] == "1" && r[3] == "None") l.Insert(0, new Insight { Kind = "bad", Title = Lang.T("Wi-Fi sem senha: ") + r[0], Text = Lang.T("Quem estiver perto entra na sua rede. Coloque uma senha no painel do roteador.") }); bool all = p.Deep || p.Inner != null; if (l.TrueForAll(delegate(Insight x) { return x.Kind == "info"; }) && open == 0 && p.Whole) l.Insert(0, new Insight { Kind = "good", Title = all ? Lang.T("Nenhuma porta aberta") : Lang.T("Nenhuma porta aberta por UPnP"), Text = all ? Lang.T("Contei também as que alguém abre à mão no painel.") : Lang.T("As que foram abertas à mão no painel do roteador podem não aparecer aqui.") }); return l;
        }
        internal static string Span(int seconds) { return seconds >= 86400 ? seconds / 86400 + (seconds / 86400 == 1 ? Lang.T(" dia") : Lang.T(" dias")) : seconds >= 3600 ? seconds / 3600 + " h" : Math.Max(1, seconds / 60) + " min"; }
        /// The words of the question, always the same ones, wherever it is asked.
        internal static string Warn(int port, string kind, string mine, int seconds, Thing to = null)
        {
            string much; Risky.TryGetValue(port, out much); string risk = much == null ? "" : Lang.T(" Essa porta costuma servir para ") + much + "."; if (to != null) return Lang.T("Abrir a porta ") + port + " " + kind + Lang.T(" da internet para outro aparelho da casa: ") + to.Title + " (" + to.Ip + Lang.T("). Qualquer pessoa na internet vai poder tentar entrar nele por ela, ") + Lang.T("por ") + Span(seconds) + Lang.T(". Se ele tiver senha fraca, entra.") + (to.Kind == "camera" || to.Kind == "maybe" ? Lang.T(" Ele é, ou parece, uma câmera: quem entrar vê a sua casa.") : "") + risk;
            return Warn_(port, kind, mine, seconds) + risk;
        }
        static string Warn_(int port, string kind, string mine, int seconds) { return Lang.T("Abrir a porta ") + port + " " + kind + Lang.T(" da internet para este computador (") + mine + Lang.T("). Qualquer pessoa na internet vai poder tentar entrar por ela, ") + (seconds == 0 ? Lang.T("até você fechar.") : Lang.T("por ") + Span(seconds) + "."); }
    }

    sealed partial class Ui
    {
        Portal portal; string gateNote; bool gateBusy, gateNew; int gateMark, askPort, askTime = 3600; string askKind = "TCP"; Gap gapShut;
        static readonly int[] gateTimes = { 3600, 21600, 0 }; string askFor, askTyped; bool gateKey; string gateUser;
        string GateKey() { return gateMark + "|" + gateNote + gateBusy + gateNew + askPort + askKind + askTime + askFor + gateKey + (gapShut == null ? "" : gapShut.Outside + gapShut.Kind); }
        Thing Router { get { return lan == null ? null : lan.All.Find(delegate(Thing t) { return t.Kind == "router" && (t.Door("igd") != null || t.Door("tr64") != null); }) ?? lan.All.Find(delegate(Thing t) { return t.Kind == "router"; }); } }
        void GateLook() { if (lan == null) lan = Lan.Now; Thing r = Router; if (!Portal.Can(r) || portal != null) return; GateDo(null); }
        /// Reads again after doing something, so that what is shown is what the router says and not what was asked.
        void GateDo(Action<Portal> what)
        {
            Thing r = Router; if (example || gateBusy || !Portal.Can(r)) return; gateBusy = true; gateNote = null; ThreadPool.QueueUserWorkItem(delegate { string bad = null; Portal p = null; try { p = Portal.Of(r); if (what != null) try { what(p); } catch (PortalTrouble e) { bad = e.Message; } p.Read(); bad = bad ?? p.Note; } catch (PortalTrouble e) { bad = bad ?? e.Message; } catch (UriFormatException) { bad = Lang.T("O roteador não respondeu."); } catch (Exception e) { bad = Broke_(e); } Window.Dispatcher.BeginInvoke(new Action(delegate { gateBusy = false; if (p != null) portal = p; gateNote = bad; gateMark++; NetFill(); })); }); NetFill();
        }
        internal static string Mine_() { Subnet n = Subnet.Now(); return n == null ? null : n.Mine.ToString(); }
        void Gate_(StackPanel to)
        {
            Thing r = Router; if (r == null) return; if (example && portal == null) portal = SamplePortal(r); Part_(to, Lang.T("Roteador"), gateBusy ? Lang.T("Lendo…") : null, delegate(StackPanel s)
            {
                TextBlock n = new TextBlock(); n.Text = portal != null && portal.Model != null ? (portal.Maker == null || portal.Model.StartsWith(portal.Maker) ? "" : portal.Maker + " ") + portal.Model : r.Title; n.FontWeight = FontWeights.SemiBold; n.TextWrapping = TextWrapping.Wrap; n.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(n);
                if (portal != null) { List<string> l = new List<string>(); if (portal.Outside != null) l.Add(Lang.T("Endereço na internet: ") + portal.Outside); if (portal.Version != null) l.Add(Lang.T("Versão do sistema dele: ") + portal.Version); foreach (string[] w in portal.Radios) l.Add("Wi-Fi " + w[0] + (w[2] == "" ? Lang.T(", desligado") : w[1] == "" ? "" : Lang.T(", canal ") + w[1])); if (l.Count > 0) s.Children.Add(Note_(string.Join("\n", l.ToArray()), null)); } else if (r.Door("igd") == null) s.Children.Add(Note_(Lang.T("Ele não respondeu por UPnP, então as portas só aparecem no painel dele."), null));
                if (gateNote != null) s.Children.Add(Note_(gateNote, "Hot")); string page = portal == null ? "http://" + r.Ip + "/" : portal.Page; Button panel = Act(Lang.T("Abrir o painel"), delegate { if (example) return; try { using (System.Diagnostics.Process.Start(page)) { } } catch (System.ComponentModel.Win32Exception) { gateNote = Lang.T("O Windows não abriu o navegador."); NetFill(); } }); panel.ToolTip = Lang.T("A senha do painel é digitada por você, na página dele. O resto dos ajustes depende do modelo: entre e peça ao agente o que quer mudar."); panel.Margin = new Thickness(0, 6, 0, 4); panel.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(panel); if (r.Door("tr64") != null) Key_(s, r);
            }); if (portal == null) return;
            Part_(to, Lang.T("Portas abertas no roteador"), portal.Gaps.Count.ToString() + (portal.Whole ? "" : "+"), delegate(StackPanel s)
            {
                if (portal.Gaps.Count == 0) s.Children.Add(Note_(Lang.T("Nenhuma aberta por programas da casa."), null)); foreach (Gap x in portal.Gaps) { Gap g = x; if (s.Children.Count > 0) s.Children.Add(Rule()); s.Children.Add(Gap_(g)); }
                if (!gateNew) { Button more = Act(Lang.T("Abrir uma porta"), delegate { gateNew = true; askPort = 0; askFor = askTyped = null; NetFill(); }); more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 10, 0, 4); s.Children.Add(more); } else NewGap_(s);
            });
            Part_(to, Lang.T("Segurança"), null, delegate(StackPanel s) { foreach (Insight i in Portal.Judge(portal, lan)) Say(s, i); });
        }
        /// The routers that speak TR-064 tell much more to who has their password. It is typed by the person, once.
        void Key_(StackPanel s, Thing r)
        {
            if (!example && Portal.Secret(r.Id) != null) { s.Children.Add(Rule()); s.Children.Add(Note_(Lang.T("Lendo também com a senha do roteador, que está guardada cifrada neste computador."), null)); Button off = Act(Lang.T("Esquecer a senha"), delegate { Portal.Secret(r.Id, null, null); portal = null; gateNote = null; gateMark++; NetFill(); }); off.HorizontalAlignment = HorizontalAlignment.Left; off.Margin = new Thickness(0, 4, 0, 4); s.Children.Add(off); return; }
            s.Children.Add(Rule()); if (!gateKey) { s.Children.Add(Note_(Lang.T("Com o usuário e a senha dele, eu também leio a versão, o Wi-Fi e as portas abertas à mão. Só leio; fechar uma porta continua pedindo o seu sim."), null)); Button more = Act(Lang.T("Ler com a senha do roteador"), delegate { gateKey = true; NetFill(); }); more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 4, 0, 4); s.Children.Add(more); return; }
            TextBox user = new TextBox(); PasswordBox pass = new PasswordBox(); user.MaxLength = 100; pass.MaxLength = 200; user.Text = gateUser ?? ""; AutomationProperties.SetName(user, Lang.T("Usuário do roteador")); AutomationProperties.SetName(pass, Lang.T("Senha do roteador")); foreach (FrameworkElement f in new FrameworkElement[] { Hinted(user, Lang.T("Usuário do roteador, se ele tiver um")), Hint(pass, Lang.T("Senha do roteador")) }) { f.Margin = new Thickness(0, 8, 0, 0); s.Children.Add(f); }
            Action go = delegate { if (example || gateBusy || pass.Password == "") return; string p = pass.Password; gateUser = user.Text.Trim(); pass.Clear(); Focus_(); if (!Portal.Secret(r.Id, gateUser, p)) { gateNote = Lang.T("Não consegui gravar. Tente de novo."); NetFill(); return; } gateKey = false; portal = null; GateDo(null); }; pass.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; go(); } };
            StackPanel two = Side(Act(Lang.T("Conferir e ler"), go), Act(Lang.T("Cancelar"), delegate { gateKey = false; Focus_(); NetFill(); })); two.Margin = new Thickness(0, 10, 0, 4); s.Children.Add(two); s.Children.Add(Note_(Lang.T("É a senha do painel do roteador, não a do Wi-Fi. Fica cifrada neste computador, nunca vai aberta pela rede e é tentada uma vez só: se ele recusar, eu apago."), null));
        }
        FrameworkElement Gap_(Gap g)
        {
            StackPanel all = new StackPanel(); all.Margin = new Thickness(0, 9, 0, 9); DockPanel d = new DockPanel(); Thing t = lan.All.Find(delegate(Thing x) { return x.Ip == g.To; }); if (gapShut != g) { Button b = Chip(Lang.T("Fechar"), delegate { gapShut = g; NetFill(); }); b.Margin = new Thickness(8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, Lang.T("Fechar a porta ") + g.Outside); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); } StackPanel p = new StackPanel(); TextBlock n = new TextBlock(); n.Text = g.Outside + (g.Inside == g.Outside ? "" : " → " + g.Inside) + " " + g.Kind; n.FontWeight = FontWeights.SemiBold; p.Children.Add(n); TextBlock w = Small((t == null ? g.To : t.Title) + (g.Why == null ? "" : ", " + g.Why) + (g.On ? "" : Lang.T(", desligada")) + (g.Left > 0 ? Lang.T(", fecha em ") + Portal.Span(g.Left) : "") + (!example && Doorman.Overdue(g, DateTime.Now) ? Lang.T(", passou da hora de fechar") : "")); w.TextWrapping = TextWrapping.Wrap; p.Children.Add(w); d.Children.Add(p); all.Children.Add(d);
            if (gapShut == g) { all.Children.Add(Note_(Lang.T("Fechar esta porta? O programa que a abriu pode parar de receber conexões de fora."), null)); all.Children.Add(Side(Act(Lang.T("Fechar a porta"), delegate { gapShut = null; GateDo(delegate(Portal x) { x.Close(g); }); }), Act(Lang.T("Cancelar"), delegate { gapShut = null; NetFill(); }))); } return all;
        }
        void NewGap_(StackPanel s)
        {
            if (askPort > 0) { string mine = example ? "192.168.0.10" : Mine_(); if (mine == null) { gateNew = false; return; } Thing other = askFor == null ? null : lan.Find(askFor); s.Children.Add(Note_(Portal.Warn(askPort, askKind, mine, askTime, other), "Hot")); int port = askPort, time = askTime; string kind = askKind, to = other == null ? null : other.Ip; s.Children.Add(Side(Act(Lang.T("Abrir a porta"), delegate { gateNew = false; askPort = 0; GateDo(delegate(Portal p) { p.Open(port, kind, mine, time, to); }); }), Act(Lang.T("Cancelar"), delegate { gateNew = false; askPort = 0; NetFill(); }))); return; }
            TextBox box = new TextBox(); box.Width = 110; box.MaxLength = 5; box.Text = askTyped ?? ""; box.TextChanged += delegate { askTyped = box.Text; }; AutomationProperties.SetName(box, Lang.T("Número da porta")); Action next = delegate { int v; if (int.TryParse(box.Text.Trim(), out v) && v > 0 && v < 65536) { askPort = v; Focus_(); } else gateNote = Lang.T("A porta é um número de 1 a 65535."); NetFill(); }; FrameworkElement field = Hinted(box, "25565"); field.HorizontalAlignment = HorizontalAlignment.Left; field.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(field); s.Children.Add(OneOf(Lang.T("Tipo"), new string[] { "TCP", "UDP" }, askKind == "UDP" ? 1 : 0, delegate(int i) { askKind = i == 1 ? "UDP" : "TCP"; Focus_(); NetFill(); })); s.Children.Add(Small(Lang.T("Para qual aparelho"))); ComboBox who = new ComboBox(); who.HorizontalAlignment = HorizontalAlignment.Stretch; who.Margin = new Thickness(0, 4, 0, 0); AutomationProperties.SetName(who, Lang.T("Para qual aparelho")); string self = example ? "192.168.0.10" : Mine_(); List<Thing> may = lan.All.FindAll(delegate(Thing t) { return t.Here && t.Kind != "router" && t.Ip != self; }); who.Items.Add(Lang.T("Este computador")); foreach (Thing t in may) who.Items.Add(t.Title + ", " + t.Ip); who.SelectedIndex = 1 + may.FindIndex(delegate(Thing t) { return t.Id == askFor; }); who.SelectionChanged += delegate { int v = who.SelectedIndex; askFor = v < 1 ? null : may[v - 1].Id; if (askFor != null && askTime == 0) askTime = 3600; Focus_(); NetFill(); }; s.Children.Add(who);
            s.Children.Add(OneOf(Lang.T("Por quanto tempo"), askFor == null ? new string[] { "1 h", "6 h", Lang.T("Até eu fechar") } : new string[] { "1 h", "6 h" }, Math.Max(0, Array.IndexOf(gateTimes, askTime)), delegate(int i) { askTime = gateTimes[i]; Focus_(); NetFill(); })); StackPanel both = Side(Act(Lang.T("Continuar"), next), Act(Lang.T("Cancelar"), delegate { gateNew = false; NetFill(); })); both.Margin = new Thickness(0, 6, 0, 4); s.Children.Add(both);
        }
        Portal SamplePortal(Thing r) { Only(); Portal p = Portal.Sample(r.Ip); if (focus_ == "normal") p.Gaps.RemoveAt(1); return p; }
    }
}
