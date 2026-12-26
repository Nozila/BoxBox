using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Cerne
{
    /// Talking to it from the phone.
    sealed partial class Ui
    {
        Phones samplePhones; string phoneOpen, phoneBusy, phoneNote, phoneGone, phoneSaid; DateTime phoneSeen;
        static readonly string[][] Ways_ = { new string[] { "telegram", "Telegram", "Converse, peça coisas e receba avisos. Leva uns 2 minutos." }, new string[] { "discord", "Discord", "O mesmo, por mensagem direta de um bot só seu." }, new string[] { "ntfy", "ntfy", "Só avisos, sem criar conta. Precisa do app ntfy no celular." } };
        Phones Phones_ { get { return example ? samplePhones ?? (samplePhones = new Phones()) : Phones.Box.Now; } }

        void PhoneBox()
        {
            StackPanel list = new StackPanel(); assistShow.Add(delegate { PhoneRows(list); }); Func<bool> any = delegate { return Phones_.All.Exists(delegate(Phone p) { return p.Paired; }); }, talks = delegate { return Phones_.All.Exists(delegate(Phone p) { return p.Paired && p.Id != "ntfy"; }); };
            FrameworkElement push = Live_("Avisar no celular", delegate { return Phones_.Push == "always" ? "Lembretes, tarefas e metas vão sempre para o celular também." : Phones_.Push == "never" ? "Os avisos aparecem só no computador." : "Lembretes, tarefas e metas vão para o celular quando a tela está bloqueada ou você está há 5 minutos sem mexer. Jogando, não."; }, Segments(new string[] { "Quando eu sair", "Sempre", "Nunca" }, delegate { return Phones_.Push == "always" ? 1 : Phones_.Push == "never" ? 2 : 0; }, delegate(int v) { PhoneSet(delegate(Phones x) { x.Push = v == 1 ? "always" : v == 2 ? "never" : "away"; }); }));
            FrameworkElement act = Line("Mexer na tela a pedido do celular", "Abre programas e clica por você quando pedir de longe. As perguntas dele chegam no celular. Quem estiver com o seu celular desbloqueado também poderá pedir.", PhoneSwitch("Mexer na tela a pedido do celular", delegate { return Phones_.Act; }, delegate(Phones x, bool v) { x.Act = v; })), hear = Live_("Entender mensagens de voz", delegate { return "O áudio que você mandar vai para o Google virar texto." + (example || Ai.Google ? "" : " Falta a chave do Google Gemini, em Voz e IA."); }, PhoneSwitch("Entender mensagens de voz", delegate { return Phones_.Hear; }, delegate(Phones x, bool v) { x.Hear = v; }));
            assistShow.Add(delegate { push.Visibility = If(any()); act.Visibility = hear.Visibility = If(talks()); }); TextBlock bad = Word(delegate { return phoneNote; }, "Bad"); bad.Visibility = Visibility.Collapsed; Box("No celular", list, bad, push, act, hear);
        }
        CheckBox PhoneSwitch(string name, Func<bool> now, Action<Phones, bool> set) { CheckBox c = new CheckBox(); AutomationProperties.SetName(c, name); assistShow.Add(delegate { c.IsChecked = now(); }); c.Click += delegate { bool v = c.IsChecked == true; PhoneSet(delegate(Phones x) { set(x, v); }); }; return c; }
        void PhoneSet(Action<Phones> change) { phoneNote = null; if (example) change(Phones_); else { if (!Phones.Box.Edit(change)) phoneNote = "Não consegui gravar. Tente de novo."; link.Command = 6; } ShowAssist(); }
        /// Called a few times a second: draws again only when the program near the clock changed something, like the arrival of the first message.
        void PhoneBeat() { if (page != "settings" || part != "links") return; DateTime t = Phones.Box.Stamp; bool old = phoneOpen != null && Phones_.All.Exists(delegate(Phone p) { return p.Code != null && !p.Paired && !p.Waits(DateTime.Now); }); if (t == phoneSeen && !old) return; phoneSeen = t; ShowAssist(); }

        void PhoneRows(StackPanel to)
        {
            Phones all = Phones_; DateTime n = Moment_; string now = phoneOpen + "/" + phoneBusy + "/" + phoneGone + "/" + phoneSaid; foreach (Phone p in all.All) now += "|" + p.Mark + p.Trouble + p.Who + p.Waits(n); if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); int i = 0; foreach (string[] w in Ways_) { if (i++ > 0) to.Children.Add(Rule()); PhoneRow(to, w, all.Get(w[0]), n); }
        }
        void PhoneRow(StackPanel to, string[] w, Phone p, DateTime now)
        {
            string id = w[0]; bool busy = phoneBusy == id, open = phoneOpen == id, warn = p != null && p.Trouble != null && !busy; string about = busy ? "Conferindo…" : warn ? p.Trouble : phoneSaid != null && phoneSaid.StartsWith(id + "|") ? phoneSaid.Substring(id.Length + 1) : p == null ? w[2] : !p.Paired ? "Falta a primeira mensagem, para eu saber que é você." : !p.On ? "Desligado." : id == "ntfy" ? "Recebe avisos no tópico que só você conhece." : "Conversando com " + p.Who + (p.Bot == null ? "." : ", pelo @" + p.Bot + ".");
            StackPanel side; Button gone = Tiny("\uE74D", "Desligar e esquecer " + w[1], true, delegate { phoneGone = id; ShowAssist(); }); if (phoneGone == id) side = Side(Act("Não", delegate { phoneGone = null; ShowAssist(); }), Act("Desligar e esquecer", delegate { phoneGone = phoneOpen = phoneSaid = null; PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == id; }); }); }));
            else if (p == null) { Button b = Act(open ? "Cancelar" : "Ligar", delegate { phoneSaid = null; if (id == "ntfy") { phoneOpen = id; PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == id; }); x.All.Add(new Phone { Id = id, To = "box-box-" + Phone.Secret(24), On = true }); }); } else { phoneOpen = open ? null : id; ShowAssist(); } }); AutomationProperties.SetName(b, (open ? "Cancelar " : "Ligar ") + w[1]); side = Side(b); }
            else if (!p.Paired) side = Side(gone); else { CheckBox on = new CheckBox(); on.IsChecked = p.On; AutomationProperties.SetName(on, w[1] + " ligado"); on.Click += delegate { bool v = on.IsChecked == true; phoneSaid = null; PhoneSet(delegate(Phones x) { Phone y = x.Get(id); if (y != null) { y.On = v; y.Trouble = null; } }); }; Button test = Act("Testar", delegate { PhoneTry(id); }); test.IsEnabled = p.On && !busy; side = id == "ntfy" ? Side(Act(open ? "Fechar" : "Ver o código", delegate { phoneOpen = open ? null : id; ShowAssist(); }), test, gone, on) : Side(test, gone, on); }
            to.Children.Add(Item(w[1], "", about, warn ? "Hot" : null, side)); if (p == null ? open : !p.Paired || open && id == "ntfy") to.Children.Add(PhoneSteps(id, p, now, busy));
        }
        /// What to do now, step by step, with everything needed at hand.
        FrameworkElement PhoneSteps(string id, Phone p, DateTime now, bool busy)
        {
            Border b = new Border(); b.CornerRadius = new CornerRadius(14); b.Padding = new Thickness(18, 14, 18, 16); b.Margin = new Thickness(0, 0, 0, 14); b.SetResourceReference(Border.BackgroundProperty, "Fill"); DockPanel d = new DockPanel(); b.Child = d; StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; int n = 0; Action<string, FrameworkElement> step = delegate(string text, FrameworkElement what) { DockPanel r = new DockPanel(); r.Margin = new Thickness(0, n == 0 ? 0 : 12, 0, 0); TextBlock no = new TextBlock(); no.Text = (++n).ToString(); no.Width = 24; no.FontWeight = FontWeights.SemiBold; no.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); r.Children.Add(no); StackPanel c = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied(text); t.TextWrapping = TextWrapping.Wrap; c.Children.Add(t); if (what != null) { what.Margin = new Thickness(0, 8, 0, 0); what.HorizontalAlignment = HorizontalAlignment.Left; c.Children.Add(what); } r.Children.Add(c); s.Children.Add(r); };
            if (p == null)
            {
                PasswordBox key = new PasswordBox(); key.Width = 330; key.MaxLength = 200; AutomationProperties.SetName(key, "Chave do bot"); Button keep = Act("Guardar", delegate { string k = key.Password.Trim(); key.Clear(); if (k != "") PhoneKey(id, k); }); keep.IsEnabled = !busy; if (id == "telegram") { step("No Telegram, abra o BotFather e mande /newbot. Ele pergunta um nome e um usuário para o seu bot.", Act("Abrir o BotFather", delegate { Open("https://t.me/BotFather"); })); step("Ele responde com uma chave. Cole aqui.", Side(Hint(key, "123456789:AAH…"), keep)); }
                else { step("No portal do Discord, crie um aplicativo. Em Bot, toque em Reset Token e copie a chave.", Act("Abrir o portal", delegate { Open("https://discord.com/developers/applications"); })); step("Cole a chave aqui.", Side(Hint(key, "MTIz…"), keep)); }
            }
            else if (!p.Paired && !p.Waits(now)) step("O código venceu. Por segurança, ele vale por 15 minutos.", Act("Criar outro código", delegate { PhoneSet(delegate(Phones x) { Phone y = x.Get(id); if (y != null) { y.Fresh(DateTime.Now); y.Trouble = null; } }); }));
            else
            {
                string url = p.Link; if (id == "telegram") { step("Aponte a câmera do celular para o código, ou abra por aqui.", Act("Abrir no Telegram", delegate { Open(url); })); step("Toque em Iniciar. Só quem chega com este código, nos próximos 15 minutos, consegue falar comigo.", null); }
                else if (id == "discord") { step("Coloque o bot em um servidor seu. Pode ser um vazio, criado só para isso.", Act("Escolher o servidor", delegate { Open(url); })); TextBlock code = new TextBlock(); code.Text = p.Code; code.FontFamily = new FontFamily("Cascadia Mono, Consolas"); code.FontSize = 17; code.FontWeight = FontWeights.SemiBold; string c = p.Code; step("Clique no bot, na lista de membros, e mande este código em mensagem direta. Ele vale por 15 minutos.", Side(code, Act("Copiar", delegate { Copy_(c); }))); }
                else { string topic = p.To; step("Instale o app ntfy no celular e aponte a câmera para o código.", null); step("Se preferir, assine este tópico à mão. Quem souber o nome dele lê os avisos, então não mostre a ninguém.", Side(Small(topic), Act("Copiar", delegate { Copy_(topic); }))); }
                if (id != "discord") { FrameworkElement q = QrView(url, 148); DockPanel.SetDock(q, Dock.Right); q.Margin = new Thickness(24, 0, 0, 0); d.Children.Add(q); }
            }
            d.Children.Add(s); return b;
        }
        static void Copy_(string s) { try { Clipboard.SetText(s); } catch (System.Runtime.InteropServices.COMException) { } }
        /// Always dark on white, whatever the theme: that is what cameras expect.
        static FrameworkElement QrView(string text, double size)
        {
            Border b = new Border(); b.Background = Brushes.White; b.CornerRadius = new CornerRadius(12); b.Padding = new Thickness(12); b.Width = b.Height = size; b.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(b, "Código QR para o celular"); bool[,] m = Qr.Make(text); if (m == null) return b; int n = m.GetLength(0); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { if (!m[x, y]) continue; int w = 1; while (x + w < n && m[x + w, y]) w++; c.BeginFigure(new Point(x, y), true, true); c.LineTo(new Point(x + w, y), false, false); c.LineTo(new Point(x + w, y + 1.02), false, false); c.LineTo(new Point(x, y + 1.02), false, false); x += w; } g.Freeze();
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path(); p.Data = g; p.Fill = Brushes.Black; p.Stretch = Stretch.Uniform; b.Child = p; return b;
        }
        void PhoneKey(string id, string key)
        {
            if (example) return; phoneBusy = id; phoneNote = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { Phone p = new Phone { Id = id, Token = key, On = true }; string bad = null; try { using (Courier c = Courier.For(p, null)) c.Check(); if (string.IsNullOrEmpty(p.BotId)) bad = "Não reconheci a resposta. Tente de novo."; } catch (PhoneError e) { bad = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { phoneBusy = null; if (bad != null) { phoneNote = bad; ShowAssist(); return; } p.Fresh(DateTime.Now); PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == id; }); x.All.Add(p); }); })); });
        }
        void PhoneTry(string id)
        {
            if (example) return; Phone p = Phones_.Get(id); if (p == null) return; phoneBusy = id; phoneSaid = null; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { string say = "Chegou. Veja no celular."; try { using (Courier c = Courier.For(p, null)) c.Now(new Slip { Text = "Teste do Box Box. Se você está lendo isto, está tudo certo." }); } catch (PhoneError e) { say = e.Message; } Window.Dispatcher.BeginInvoke(new Action(delegate { phoneBusy = null; phoneSaid = id + "|" + say; ShowAssist(); })); });
        }
        /// For the pictures.
        void SamplePhones(string how) { Phones x = new Phones(); if (how == "pair") { x.All.Add(new Phone { Id = "telegram", Token = "x", Bot = "box_da_ana_bot", BotId = "1", On = true, Code = "Hk7mPq2WxT", CodeTime = Store.Stamp(Moment_) }); phoneOpen = "discord"; } else { x.All.Add(new Phone { Id = "telegram", Token = "x", Bot = "box_da_ana_bot", BotId = "1", On = true, To = "1", User = "1", Who = "Ana" }); x.Act = true; } samplePhones = x; }
    }
}
