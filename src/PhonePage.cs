using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace BoxBox
{
    /// Talking to it from the phone.
    sealed partial class Ui
    {
        Phones samplePhones; Tail.Look tail; bool tailing; int doorOpen, doorWay = -1; string doorNote; bool phoneMore; string phoneOpen, phoneBusy, phoneNote, phoneGone, phoneSaid; DateTime phoneSeen;
        static readonly string[][] Ways_ = { new string[] { "whatsapp", "WhatsApp", "Na sua conversa com você mesmo, pelo seu número. Experimental e não oficial." }, new string[] { "telegram", "Telegram", "Converse, peça coisas e receba avisos. Leva uns 2 minutos." }, new string[] { "discord", "Discord", "O mesmo, por mensagem direta de um bot só seu." }, new string[] { "ntfy", "ntfy", "Só avisos, sem criar conta. Precisa do app ntfy no celular." } };
        Phones Phones_ { get { return example ? samplePhones ?? (samplePhones = new Phones()) : Phones.Box.Now; } }

        void PhoneBox()
        {
            StackPanel list = new StackPanel(), door = new StackPanel(); assistShow.Add(delegate { DoorRows(door); PhoneRows(list); }); Func<bool> any = delegate { return Phones_.All.Exists(delegate(Phone p) { return p.Paired; }); }, talks = delegate { return Phones_.All.Exists(delegate(Phone p) { return p.Paired && p.Id != "ntfy" && p.Id != "mail"; }); };
            FrameworkElement push = Live_("Avisar no celular", delegate { return Phones_.Push == "always" ? "Lembretes, tarefas e metas vão sempre para o celular também." : Phones_.Push == "never" ? "Os avisos aparecem só no computador." : "Lembretes, tarefas e metas vão para o celular quando a tela está bloqueada ou você está há 5 minutos sem mexer. Jogando, não."; }, Segments(new string[] { "Quando eu sair", "Sempre", "Nunca" }, delegate { return Phones_.Push == "always" ? 1 : Phones_.Push == "never" ? 2 : 0; }, delegate(int v) { PhoneSet(delegate(Phones x) { x.Push = v == 1 ? "always" : v == 2 ? "never" : "away"; }); }));
            FrameworkElement act = Line("Mexer na tela a pedido do celular", "Abre programas e clica por você quando pedir de longe. As perguntas dele chegam no celular. Quem estiver com o seu celular desbloqueado também poderá pedir.", PhoneSwitch("Mexer na tela a pedido do celular", delegate { return Phones_.Act; }, delegate(Phones x, bool v) { x.Act = v; })), hear = Live_("Entender mensagens de voz", delegate { return "O áudio que você mandar vai para o Google virar texto." + (example || Ai.Google ? "" : " Falta a chave do Google Gemini, em Voz e IA."); }, PhoneSwitch("Entender mensagens de voz", delegate { return Phones_.Hear; }, delegate(Phones x, bool v) { x.Hear = v; }));
            FrameworkElement see = null; assistShow.Add(delegate { bool guests = Phones_.Door.On && Phones_.Door.Guests.Count > 0; push.Visibility = If(any()); act.Visibility = If(talks() || guests); hear.Visibility = If(talks()); see.Visibility = If(guests); }); TextBlock bad = Word(delegate { return phoneNote; }, "Bad"); bad.Visibility = Visibility.Collapsed; see = Line("Ver a tela pelo painel", "Uma foto da tela de agora, só quando você pede no celular. Ela passa direto entre os seus aparelhos.", PhoneSwitch("Ver a tela pelo painel", delegate { return Phones_.Door.See; }, delegate(Phones x, bool v) { x.Door.See = v; })); Box("No celular", door, list, bad, push, act, hear, see);
        }
        CheckBox PhoneSwitch(string name, Func<bool> now, Action<Phones, bool> set) { CheckBox c = new CheckBox(); AutomationProperties.SetName(c, name); assistShow.Add(delegate { c.IsChecked = now(); }); c.Click += delegate { bool v = c.IsChecked == true; PhoneSet(delegate(Phones x) { set(x, v); }); }; return c; }
        void PhoneSet(Action<Phones> change) { phoneNote = null; if (example) change(Phones_); else { if (!Phones.Box.Edit(change)) phoneNote = "Não consegui gravar. Tente de novo."; link.Command = 6; } ShowAssist(); }
        /// Called a few times a second: draws again only when the program near the clock changed something, like the arrival of the first message.
        void PhoneBeat() { if (page != "settings" || part != "links") return; DateTime t = Phones.Box.Stamp; bool old = phoneOpen != null && Phones_.All.Exists(delegate(Phone p) { return p.Code != null && !p.Paired && !p.Waits(DateTime.Now); }); if (t == phoneSeen && !old) return; phoneSeen = t; ShowAssist(); }

        void PhoneRows(StackPanel to)
        {
            Phones all = Phones_; DateTime n = Moment_; string now = phoneMore + phoneOpen + "/" + phoneBusy + "/" + phoneGone + "/" + phoneSaid; foreach (Phone p in all.All) now += "|" + p.Mark + p.To + p.Show + p.Step + p.Trouble + p.Who + p.Waits(n); if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); int i = 0; foreach (string[] w in Ways_) { if (i++ > 0) to.Children.Add(Rule()); PhoneRow(to, w, all.Get(w[0]), n); }
            List<Way> rest = new List<Way>(); foreach (Way w in Way.More) if (all.Get(w.Id) == null && phoneOpen != w.Id) rest.Add(w); else { to.Children.Add(Rule()); PhoneRow(to, new string[] { w.Id, w.Title, w.About }, all.Get(w.Id), n); } if (rest.Count == 0) return; List<string> names = rest.ConvertAll<string>(delegate(Way w) { return w.Title; }); to.Children.Add(Rule()); to.Children.Add(Item("Outros canais", "", Talk.List(names) + ".", null, Side(Act(phoneMore ? "Fechar" : "Ver", delegate { phoneMore = !phoneMore; ShowAssist(); })))); if (phoneMore) foreach (Way w in rest) { to.Children.Add(Rule()); PhoneRow(to, new string[] { w.Id, w.Title, w.About }, null, n); }
        }
        void PhoneRow(StackPanel to, string[] w, Phone p, DateTime now)
        {
            string id = w[0]; bool busy = phoneBusy == id, open = phoneOpen == id, warn = p != null && p.Trouble != null && !busy; string about = busy ? "Conferindo…" : warn ? p.Trouble : phoneSaid != null && phoneSaid.StartsWith(id + "|") ? phoneSaid.Substring(id.Length + 1) : p == null ? w[2] : !p.Paired ? id == "whatsapp" ? "Falta ligar pelo celular." : "Falta a primeira mensagem, para eu saber que é você." : !p.On ? "Desligado." : id == "whatsapp" ? "Ligado. Escreva na sua conversa com você mesmo." : id == "ntfy" ? "Recebe avisos no tópico que só você conhece." : id == "mail" ? "Os avisos vão para " + p.To + "." : "Conversando com " + p.Who + (p.Bot == null ? "." : ", pelo " + (Way.Get(id) == null ? "@" : "") + p.Bot + ".");
            StackPanel side; Button gone = Tiny("\uE74D", "Desligar e esquecer " + w[1], true, delegate { phoneGone = id; ShowAssist(); }); if (phoneGone == id) side = Side(Act("Não", delegate { phoneGone = null; ShowAssist(); }), Act("Desligar e esquecer", delegate { phoneGone = phoneOpen = phoneSaid = null; PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == id; }); }); }));
            else if (p == null) { Button b = Act(open ? "Cancelar" : "Ligar", delegate { phoneSaid = null; if (id == "ntfy") { phoneOpen = id; PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == id; }); x.All.Add(new Phone { Id = id, To = "box-box-" + Phone.Secret(24), On = true }); }); } else { phoneOpen = open ? null : id; ShowAssist(); } }); AutomationProperties.SetName(b, (open ? "Cancelar " : "Ligar ") + w[1]); side = Side(b); }
            else if (!p.Paired) side = Side(gone); else { CheckBox on = new CheckBox(); on.IsChecked = p.On; AutomationProperties.SetName(on, w[1] + " ligado"); on.Click += delegate { bool v = on.IsChecked == true; phoneSaid = null; PhoneSet(delegate(Phones x) { Phone y = x.Get(id); if (y != null) { y.On = v; y.Trouble = null; } }); }; Button test = Act("Testar", delegate { PhoneTry(id); }); test.IsEnabled = p.On && !busy; side = id == "ntfy" ? Side(Act(open ? "Fechar" : "Ver o código", delegate { phoneOpen = open ? null : id; ShowAssist(); }), test, gone, on) : Side(test, gone, on); }
            to.Children.Add(Item(w[1], "", about, warn ? "Hot" : null, side)); if (p == null ? open : !p.Paired || open && id == "ntfy") to.Children.Add(PhoneSteps(id, p, now, busy));
        }
        /// What to do now, step by step, with everything needed at hand.
        FrameworkElement PhoneSteps(string id, Phone p, DateTime now, bool busy)
        {
            Border b = Plate(); DockPanel d = (DockPanel)b.Child; StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; Action<string, FrameworkElement> step = Steps(s);
            if (id == "whatsapp") { ZapSteps(d, s, p, now, step); return b; } Way way = Way.Get(id); if (way != null) { WaySteps(way, p, now, busy, step); d.Children.Add(s); return b; }
            if (p == null)
            {
                PasswordBox key = new PasswordBox(); key.Width = 330; key.MaxLength = 200; AutomationProperties.SetName(key, "Chave do bot"); Button keep = Act("Guardar", delegate { string k = key.Password.Trim(); key.Clear(); if (k != "") PhoneKey(id, k); }); keep.IsEnabled = !busy; if (id == "telegram") { step("No Telegram, abra o BotFather e mande /newbot. Ele pergunta um nome e um usuário para o seu bot.", Act("Abrir o BotFather", delegate { Open("https://t.me/BotFather"); })); step("Ele responde com uma chave. Cole aqui.", Side(Hint(key, "123456789:AAH…"), keep)); }
                else { step("No portal do Discord, crie um aplicativo. Em Bot, toque em Reset Token e copie a chave.", Act("Abrir o portal", delegate { Open("https://discord.com/developers/applications"); })); step("Cole a chave aqui.", Side(Hint(key, "MTIz…"), keep)); }
            }
            else if (!p.Paired && !p.Waits(now)) step("O código venceu. Por segurança, ele vale por 15 minutos.", Act("Criar outro código", delegate { PhoneSet(delegate(Phones x) { Phone y = x.Get(id); if (y != null) { y.Fresh(DateTime.Now); y.Trouble = null; } }); }));
            else
            {
                string url = p.Link; if (id == "telegram") { step("Aponte a câmera do celular para o código, ou abra por aqui.", Act("Abrir no Telegram", delegate { Open(url); })); step("Toque em Iniciar. Só quem chega com este código, nos próximos 15 minutos, consegue falar comigo.", null); }
                else if (id == "discord") { step("Coloque o bot em um servidor seu. Pode ser um vazio, criado só para isso.", Act("Escolher o servidor", delegate { Open(url); })); TextBlock code = Mono(p.Code); string c = p.Code; step("Clique no bot, na lista de membros, e mande este código em mensagem direta. Ele vale por 15 minutos.", Side(code, Act("Copiar", delegate { Copy_(c); }))); }
                else { string topic = p.To; step("Instale o app ntfy no celular e aponte a câmera para o código.", null); step("Se preferir, assine este tópico à mão. Quem souber o nome dele lê os avisos, então não mostre a ninguém.", Side(Small(topic), Act("Copiar", delegate { Copy_(topic); }))); }
                if (id != "discord") { FrameworkElement q = QrView(url, 148); DockPanel.SetDock(q, Dock.Right); q.Margin = new Thickness(24, 0, 0, 0); d.Children.Add(q); }
            }
            d.Children.Add(s); return b;
        }
        /// WhatsApp: first what can go wrong, and only then the code.
        void ZapSteps(DockPanel d, StackPanel s, Phone p, DateTime now, Action<string, FrameworkElement> step)
        {
            if (p == null)
            {
                TextBlock risk = new TextBlock(); risk.Text = Tied("Antes, o risco: o WhatsApp não oferece isso oficialmente. O Box Box entra como um aparelho conectado, igual ao WhatsApp Web, e o WhatsApp pode desconectar ou até bloquear o seu número. Se você não pode ficar sem ele, use o Telegram."); risk.TextWrapping = TextWrapping.Wrap; risk.FontWeight = FontWeights.SemiBold; risk.Margin = new Thickness(0, 0, 0, 14); s.Children.Add(risk);
                step("Só leio e respondo na sua conversa com você mesmo. As outras são ignoradas sem abrir, e nada passa por servidor meu.", null); step(Bridge.Ready ? "Enquanto estiver ligado, usa perto de 100 MB de memória." : "Baixo dois programas livres, de nodejs.org e npmjs.org: uns 50 MB agora e 140 MB no disco. Enquanto estiver ligado, usa perto de 100 MB de memória.", Act("Entendi o risco, continuar", delegate { phoneOpen = null; PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == "whatsapp"; }); Phone n = new Phone { Id = "whatsapp", Token = Bridge.Key(), On = true }; n.Fresh(DateTime.Now); x.All.Add(n); }); }));
            }
            else if (!p.Waits(now)) step(p.Trouble != null ? "Quando quiser, peça outro código." : "O tempo acabou. Por segurança, o código só aparece por 15 minutos.", Act("Mostrar outro código", delegate { PhoneSet(delegate(Phones x) { Phone y = x.Get("whatsapp"); if (y != null) { y.Fresh(DateTime.Now); y.Trouble = null; } }); }));
            else if (p.Show == null) step(p.Step ?? "Abrindo a ligação…", null);
            else { step("No celular, abra o WhatsApp e entre em Aparelhos conectados. No iPhone fica em Você ou Configurações; no Android, nos três pontinhos.", null); step("Toque em Conectar aparelho e aponte a câmera para o código. Ele se renova sozinho.", null); step("Pronto. Procure a conversa com o seu próprio nome: eu escrevo lá.", null); FrameworkElement q = QrView(p.Show, 236); DockPanel.SetDock(q, Dock.Right); q.Margin = new Thickness(24, 0, 0, 0); d.Children.Add(q); }
            d.Children.Add(s);
        }
        static void Copy_(string s) { try { Clipboard.SetText(s); } catch (System.Runtime.InteropServices.COMException) { } }
        /// Always dark on white, whatever the theme: that is what cameras expect.
        static FrameworkElement QrView(string text, double size)
        {
            Border b = new Border(); b.Background = Brushes.White; b.CornerRadius = new CornerRadius(12); b.Padding = new Thickness(12); b.Width = b.Height = size; b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, "Código QR para o celular"); bool[,] m = Qr.Make(text); if (m == null) return b; int n = m.GetLength(0); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { if (!m[x, y]) continue; int w = 1; while (x + w < n && m[x + w, y]) w++; c.BeginFigure(new Point(x, y), true, true); c.LineTo(new Point(x + w, y), false, false); c.LineTo(new Point(x + w, y + 1.02), false, false); c.LineTo(new Point(x, y + 1.02), false, false); x += w; } g.Freeze();
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path(); p.Data = g; p.Fill = Brushes.Black; p.Stretch = Stretch.Uniform; b.Child = p; return b;
        }
        /// The other services: what to bring from there, and then the first message.
        readonly Dictionary<string, string> typed = new Dictionary<string, string>();
        void WaySteps(Way w, Phone p, DateTime now, bool busy, Action<string, FrameworkElement> step)
        {
            string id = w.Id; if (p == null)
            {
                step(w.First, Act(w.Open, delegate { Open(id == "slack" ? Way.SlackApp : w.Site); })); List<Func<string>> read = new List<Func<string>>(); foreach (string[] x in w.Need)
                {
                    string[] n = x; bool hidden = n[0].EndsWith("*"); string at = id + "/" + n[0]; if (hidden) { PasswordBox key = new PasswordBox(); key.Width = 330; key.MaxLength = 400; AutomationProperties.SetName(key, n[1]); read.Add(delegate { string v = key.Password.Trim(); key.Clear(); return v; }); step(n[1], Hint(key, n[2])); } else { TextBox t = new TextBox(); t.Width = 330; t.MaxLength = 200; string was; typed.TryGetValue(at, out was); t.Text = was ?? ""; t.TextChanged += delegate { typed[at] = t.Text; }; AutomationProperties.SetName(t, n[1]); read.Add(delegate { return t.Text.Trim(); }); step(n[1], Hinted(t, n[2])); }
                }
                Button keep = Act("Conferir e guardar", delegate { Phone y = new Phone { Id = id, On = true }; bool all = true; for (int i = 0; i < w.Need.Length; i++) { string v = read[i](); if (v == "") all = false; switch (w.Need[i][0].TrimEnd('*')) { case "token": y.Token = v; break; case "extra": y.Extra = v; break; case "home": y.Home = v; break; default: y.BotId = v; break; } } if (!all) { phoneNote = "Falta preencher um dos campos do " + w.Title + "."; ShowAssist(); return; } PhoneKeep(y); }); keep.IsEnabled = !busy; step("Eu confiro com o serviço e guardo a chave cifrada, só neste computador.", keep); return;
            }
            if (!p.Waits(now)) { step("O código venceu. Por segurança, ele vale por 15 minutos.", Act("Criar outro código", delegate { PhoneSet(delegate(Phones x) { Phone y = x.Get(id); if (y != null) { y.Fresh(DateTime.Now); y.Trouble = null; } }); })); return; } string c = p.Code; if (id == "teams")
            {
                string at = Phones_.Door.Hook("teams"); if (at == null) step("O Teams só entrega em um endereço da internet. Ligue o Painel, aqui em cima, pela Rede do Box Box, e volte.", null); else step("No Azure, em Configuration, cole este endereço em Messaging endpoint.", Side(Small(at), Act("Copiar", delegate { Copy_(at); }))); step("Guarde o pacote do app e, no Teams, em Apps, Gerenciar seus apps, envie esse arquivo.", Act("Guardar o pacote", delegate { TeamsPack(p.BotId); }));
            }
            step((w.Hello ?? "No Teams, abra o Box Box e mande este código.") + " Ele vale por 15 minutos.", Side(Mono(c), Act("Copiar", delegate { Copy_(c); })));
        }
        void TeamsPack(string app)
        {
            if (example) return; string say; try { string f = System.IO.Path.Combine(Drawer.Where("downloads"), "Box Box para Teams.zip"); System.IO.File.WriteAllBytes(f, Teams_.Package(app, Board.Icon(192, false), Board.Icon(32, true))); say = "Guardei em Downloads: Box Box para Teams.zip."; } catch (System.IO.IOException) { say = "Não consegui gravar em Downloads."; } catch (UnauthorizedAccessException) { say = "O Windows não me deixou gravar em Downloads."; } phoneSaid = "teams|" + say; ShowAssist();
        }
        void PhoneKey(string id, string key) { PhoneKeep(new Phone { Id = id, Token = key, On = true }); }
        void PhoneKeep(Phone p)
        {
            string id = p.Id; if (example) return; phoneBusy = id; phoneNote = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { string bad = null; try { using (Courier c = Courier.For(p, null)) c.Check(); if (string.IsNullOrEmpty(p.BotId)) bad = "Não reconheci a resposta. Tente de novo."; } catch (PhoneError e) { bad = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { phoneBusy = null; if (bad != null) { phoneNote = bad; ShowAssist(); return; } if (!p.Paired) p.Fresh(DateTime.Now); foreach (string k in new List<string>(typed.Keys)) if (k.StartsWith(id + "/")) typed.Remove(k); PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == id; }); x.All.Add(p); }); })); });
        }
        void PhoneTry(string id)
        {
            if (example) return; Phone p = Phones_.Get(id); if (p == null) return; if (id == "whatsapp") { phoneSaid = id + "|Mandei. Veja no WhatsApp."; PhoneSet(delegate(Phones x) { Phone y = x.Get(id); if (y != null) y.Ring = Store.Stamp(DateTime.Now); }); return; } phoneBusy = id; phoneSaid = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { string say = "Chegou. Veja lá."; try { using (Courier c = Courier.For(p, null)) c.Now(new Slip { Text = Mail.Test }); } catch (PhoneError e) { say = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { phoneBusy = null; phoneSaid = id + "|" + say; ShowAssist(); })); });
        }
        // ---- the panel
        void DoorRows(StackPanel to)
        {
            Door d = Phones_.Door; DateTime n = Moment_; bool far = tail != null && tail.State == "ready" && tail.Text == null; string now = d.Away + "/" + d.Think + Ai.Google + d.On + "/" + d.Port + d.Code + d.Waits(n) + d.Name + doorOpen + doorWay + doorNote + d.Relay + d.Line + d.Secret + d.Invites(n) + tailing + (tail == null ? "" : tail.State + tail.Text + tail.Name); foreach (Guest g in d.Guests) now += g.Print; if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); bool open = d.On && (d.Guests.Count == 0 || doorOpen == 1);
            StackPanel side = !d.On ? Side(Act("Ligar", delegate { doorOpen = 1; PhoneSet(delegate(Phones x) { x.Door.On = true; Ready_(x.Door); }); LookTail(false); })) : Side(Act(open && d.Guests.Count > 0 ? "Fechar" : "Conectar aparelho", delegate { if (open && d.Guests.Count > 0) { doorOpen = 0; ShowAssist(); return; } doorOpen = 1; PhoneSet(delegate(Phones x) { Ready_(x.Door); }); LookTail(false); }), Switch_("Painel ligado", true, delegate { doorOpen = 0; PhoneSet(delegate(Phones x) { x.Door.On = false; x.Door.Code = x.Door.Secret = null; }); if (!example) ThreadPool.QueueUserWorkItem(delegate { Tail.Hide(); }); })); if (d.On && d.Guests.Count == 0) side.Children.RemoveAt(0);
            to.Children.Add(Item("Painel", "", d.On ? d.Guests.Count == 0 ? "Falta conectar o celular." : d.Guests.Count == 1 ? "1 aparelho conectado." : d.Guests.Count + " aparelhos conectados." : "Um app com tudo: conversa, desempenho, controles e o seu dia. Funciona no iPhone e no Android.", null, side));
            if (open) to.Children.Add(DoorSteps(d, n, far)); if (d.On && d.Guests.Count > 0 && open) foreach (Guest g in d.Guests) { string print = g.Print; DockPanel r = new DockPanel(); r.Margin = new Thickness(18, 0, 0, 10); Button off = Tiny("\uE74D", "Desconectar " + g.Who, true, delegate { PhoneSet(delegate(Phones x) { x.Door.Guests.RemoveAll(delegate(Guest y) { return y.Print == print; }); if (x.Door.Pass != null) x.Door.Renew(); }); }); DockPanel.SetDock(off, Dock.Right); r.Children.Add(off); TextBlock t = Small(g.Who + (g.Net ? ", pela rede do Box Box, conectado em " : ", conectado em ") + Store.Time(g.Since).ToString("d 'de' MMMM", Talk.Br) + ", visto " + Clock.When(Store.Time(g.Last), n)); t.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(t); to.Children.Add(r); }
            if (!d.On || string.IsNullOrEmpty(d.Relay)) return; to.Children.Add(Item("Com o computador desligado", "", d.Away ? "O celular mostra o que viu por último, guarda os pedidos e avisa na hora dos lembretes." : "O celular continua servindo: mostra o que viu por último, guarda pedidos e avisa dos lembretes.", null, Switch_("Com o computador desligado", d.Away, delegate { PhoneSet(delegate(Phones x) { x.Door.Away = !x.Door.Away; if (x.Door.Away) x.Door.Renew(); else { x.Door.Pass = null; x.Door.Think = false; } }); })));
            if (!d.Away) return; bool key = Ai.Google || example; CheckBox think = Switch_("Responder com IA pelo celular", d.Think && key, delegate { PhoneSet(delegate(Phones x) { x.Door.Think = !x.Door.Think; }); }); think.IsEnabled = key; to.Children.Add(Item("Responder com IA pelo celular", "", key ? "Copia a sua chave do Google Gemini para os aparelhos conectados, que perguntam direto ao Google." : "Precisa de uma chave do Google Gemini em Ajustes, Voz e IA.", null, think));
        }
        CheckBox Switch_(string name, bool on, Action click) { CheckBox c = new CheckBox(); c.IsChecked = on; AutomationProperties.SetName(c, name); c.Click += delegate { click(); }; return c; }
        static void Ready_(Door d) { d.Fresh(DateTime.Now); if (!string.IsNullOrEmpty(d.Relay)) d.Invite(DateTime.Now); }
        /// Two ways to arrive: the network of Box Box, that asks nothing from the phone, and Tailscale.
        FrameworkElement DoorSteps(Door d, DateTime now, bool far)
        {
            bool own = doorWay < 0 ? !string.IsNullOrEmpty(d.Relay) || string.IsNullOrEmpty(d.Name) : doorWay == 0; ListBox way = new ListBox(); way.Style = (Style)Window.Resources["Segments"]; AutomationProperties.SetName(way, "Caminho até o celular"); foreach (string n in new string[] { "Rede do Box Box", "Tailscale" }) { ListBoxItem i = new ListBoxItem(); i.Content = n; way.Items.Add(i); } way.SelectedIndex = own ? 0 : 1; way.SelectionChanged += delegate { if (way.SelectedIndex < 0) return; doorWay = way.SelectedIndex; ShowAssist(); }; way.HorizontalAlignment = HorizontalAlignment.Left; way.Margin = new Thickness(0, 0, 0, 14); FrameworkElement steps = own ? OwnSteps(d, now) : TailSteps(d, now, far); Border b = Plate(); DockPanel box = (DockPanel)b.Child; DockPanel.SetDock(way, Dock.Top); box.Children.Add(way); box.Children.Add(steps); return b;
        }
        FrameworkElement OwnSteps(Door d, DateTime now)
        {
            DockPanel box = new DockPanel(); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; Action<string, FrameworkElement> step = Steps(s); Button other = Act("Trocar o endereço", delegate { PhoneSet(delegate(Phones x) { x.Door.Relay = x.Door.Line = x.Door.Secret = null; }); }), fresh = Act("Criar outro convite", delegate { PhoneSet(delegate(Phones x) { x.Door.Invite(DateTime.Now); }); });
            if (string.IsNullOrEmpty(d.Relay))
            {
                TextBox t = new TextBox(); t.Width = 300; t.MaxLength = 200; AutomationProperties.SetName(t, "Endereço do carteiro"); Action keep = delegate { string v = t.Text.Trim(); if (v == "") return; if (Cable.Where(v, "x") == null) { doorNote = "Esse endereço não serve. Ele é como o de um site, por exemplo carteiro.seunome.workers.dev."; ShowAssist(); return; } doorNote = null; PhoneSet(delegate(Phones x) { x.Door.Relay = v; x.Door.Line = null; x.Door.Invite(DateTime.Now); }); }; t.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; keep(); } };
                step("Crie o seu carteiro. Ele leva as mensagens entre o celular e o computador, sem conseguir ler nenhuma. É de graça e leva uns 5 minutos.", Act("Ver como", delegate { Open("https://github.com/Nozila/BoxBox/tree/main/carteiro"); })); step("Cole aqui o endereço dele.", Side(Hinted(t, "carteiro.seunome.workers.dev"), Act("Guardar", keep))); if (doorNote != null) { TextBlock bad = Small(doorNote); bad.Margin = new Thickness(24, 8, 0, 0); bad.SetResourceReference(TextBlock.ForegroundProperty, "Bad"); s.Children.Add(bad); }
            }
            else if (d.Line != "on") step(d.Line == null ? "Chamando o carteiro…" : d.Line + " Continuo tentando sozinho.", other);
            else if (!d.Invites(now)) step("O convite venceu. Por segurança, ele vale por 15 minutos e três aparelhos.", Side(fresh, other));
            else { string far = d.Far; step("Aponte a câmera do celular para o código. Não precisa instalar nada nem criar conta.", null); step("Toque em Entrar. Para virar um app, no iPhone: Compartilhar, Adicionar à Tela de Início. No Android: Instalar app, no menu do navegador.", null); step("Sem câmera? Mande o convite para você mesmo e abra no celular. Ele vale por 15 minutos.", Side(Act("Copiar o convite", delegate { Copy_(far); }), other)); FrameworkElement q = QrView(far, 190); DockPanel.SetDock(q, Dock.Right); q.Margin = new Thickness(24, 0, 0, 0); box.Children.Add(q); }
            box.Children.Add(s); return box;
        }
        FrameworkElement TailSteps(Door d, DateTime now, bool far)
        {
            string how = tail == null ? "look" : tail.State; DockPanel box = new DockPanel(); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; Action<string, FrameworkElement> step = Steps(s); Button here = Act("Abrir neste computador", delegate { Open(Phones_.Door.Link(false)); }), again = Act(tailing ? "Procurando…" : "Já fiz isso", delegate { LookTail(false); }); again.IsEnabled = !tailing;
            if (!d.Waits(now)) step("O código venceu. Por segurança, ele vale por 15 minutos.", Act("Criar outro código", delegate { PhoneSet(delegate(Phones x) { x.Door.Fresh(DateTime.Now); }); }));
            else if (how == "look") step("Procurando o Tailscale neste computador…", null);
            else if (how == "missing") { step("Instale o Tailscale neste computador e no celular. É de graça para uso pessoal e cria um caminho protegido só entre os seus aparelhos: nada fica aberto na internet.", Act("Abrir o site do Tailscale", delegate { Open("https://tailscale.com/download"); })); step("Entre nos dois com a mesma conta.", Side(again, here)); }
            else if (how != "ready") step(how == "login" ? "Abra o Tailscale neste computador e entre na sua conta." : "O Tailscale está desligado neste computador. Abra e conecte.", Side(again, here));
            else if (tail.Ask != null) { string ask = tail.Ask; step(tail.Text, Side(Act("Permitir no site", delegate { Open(ask); }), Act(tailing ? "Conferindo…" : "Já permiti", delegate { LookTail(true); }))); }
            else if (tail.Text != null) step(tail.Text, Side(Act("Tentar de novo", delegate { LookTail(true); }), here));
            else if (d.Name != tail.Name) step("Tudo pronto. Falta liberar o painel para os seus aparelhos no Tailscale.", Side(Act(tailing ? "Liberando…" : "Liberar", delegate { LookTail(true); }), here));
            else { step("Com o Tailscale ligado no celular, aponte a câmera para o código.", null); step("Se pedir um código, digite este. Ele vale por 15 minutos.", Mono(d.Shown)); step("Para virar um app, no iPhone: Compartilhar, Adicionar à Tela de Início. No Android: Instalar app, no menu do navegador.", here); FrameworkElement q = QrView(d.Link(true), 164); DockPanel.SetDock(q, Dock.Right); q.Margin = new Thickness(24, 0, 0, 0); box.Children.Add(q); }
            box.Children.Add(s); return box;
        }
        /// share: puts the panel on the private network, which only happens when the user presses the button.
        void LookTail(bool share)
        {
            if (example || tailing) return; tailing = true; ShowAssist(); int port = Phones_.Door.Port; ThreadPool.QueueUserWorkItem(delegate { Tail.Look l = share ? Tail.Share(port) : Tail.See(); Window.Dispatcher.BeginInvoke(new Action(delegate { tailing = false; tail = l; if (share && l.State == "ready" && l.Text == null) PhoneSet(delegate(Phones x) { x.Door.Name = l.Name; }); ShowAssist(); })); });
        }
        Border Plate() { Border b = new Border(); b.CornerRadius = new CornerRadius(14); b.Padding = new Thickness(18, 14, 18, 16); b.Margin = new Thickness(0, 0, 0, 14); b.SetResourceReference(Border.BackgroundProperty, "Fill"); b.Child = new DockPanel(); return b; }
        TextBlock Mono(string s) { TextBlock t = new TextBlock(); t.Text = s; t.FontFamily = new FontFamily("Cascadia Mono, Consolas"); t.FontSize = 17; t.FontWeight = FontWeights.SemiBold; return t; }
        Action<string, FrameworkElement> Steps(StackPanel s)
        {
            int n = 0; return delegate(string text, FrameworkElement what) { DockPanel r = new DockPanel(); r.Margin = new Thickness(0, n == 0 ? 0 : 12, 0, 0); TextBlock no = new TextBlock(); no.Text = (++n).ToString(); no.Width = 24; no.FontWeight = FontWeights.SemiBold; no.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); r.Children.Add(no); StackPanel c = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied(text); t.TextWrapping = TextWrapping.Wrap; c.Children.Add(t); if (what != null) { what.Margin = new Thickness(0, 8, 0, 0); what.HorizontalAlignment = HorizontalAlignment.Left; c.Children.Add(what); } r.Children.Add(c); s.Children.Add(r); };
        }
        /// For the pictures.
        void SamplePhones(string how) { Phones x = new Phones(); if (how == "pair") { x.All.Add(new Phone { Id = "telegram", Token = "x", Bot = "box_da_ana_bot", BotId = "1", On = true, Code = "Hk7mPq2WxT", CodeTime = Store.Stamp(Moment_) }); phoneOpen = "discord"; } else if (how == "zap") phoneOpen = "whatsapp"; else if (how == "zapqr") x.All.Add(new Phone { Id = "whatsapp", Token = "x", On = true, Code = "Hk7mPq2WxT", CodeTime = Store.Stamp(Moment_), Show = "https://wa.me/settings/linked_devices#" + new string('x', 239) }); else if (how == "ways") { phoneMore = true; phoneOpen = "slack"; } else if (how == "teams") { x.Door.On = true; x.Door.Relay = "carteiro.exemplo.com"; x.Door.Invite(Moment_); x.Door.Guests.Add(new Guest { Who = "iPhone, Safari", Print = "x", Since = Store.Stamp(Moment_), Last = Store.Stamp(Moment_) }); x.All.Add(new Phone { Id = "teams", Token = "x", Extra = "x", Bot = "Box Box", BotId = "1", On = true, Code = "Hk7mPq2WxT", CodeTime = Store.Stamp(Moment_) }); x.All.Add(new Phone { Id = "matrix", Token = "x", Home = "https://matrix.org", Bot = "@caixa:matrix.org", BotId = "1", On = true, To = "1", User = "1", Who = "Ana" }); } else if (how == "door") { x.Door.On = true; x.Door.Code = "K7MPQ2WX"; x.Door.CodeTime = Store.Stamp(Moment_); x.Door.Name = "notebook.tail1a2b.ts.net:8443"; doorWay = 1; tail = new Tail.Look { State = "ready", Name = x.Door.Name }; } else if (how.StartsWith("net")) { x.Door.On = true; doorWay = 0; if (how != "net0") { x.Door.Relay = "carteiro.exemplo.com"; x.Door.Invite(Moment_); x.Door.Line = how == "net" || how == "netaway" ? "on" : "O carteiro não respondeu."; if (how == "netaway") { x.Door.Away = x.Door.Think = true; x.Door.Pass = "x"; doorOpen = 0; foreach (string n in new string[] { "iPhone, Safari", "Android, Chrome" }) x.Door.Guests.Add(new Guest { Net = true, Who = n, Print = n, Since = Store.Stamp(Moment_), Last = Store.Stamp(Moment_) }); } } } else { x.All.Add(new Phone { Id = "telegram", Token = "x", Bot = "box_da_ana_bot", BotId = "1", On = true, To = "1", User = "1", Who = "Ana" }); x.Act = true; } samplePhones = x; }
    }
}
