using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace BoxBox
{
    /// The connections: programs and services made by others that lend their tools to the assistant.
    sealed partial class Ui
    {
        List<Plug> offer, sampleLinks; string linkNote, linkBusy, linkOpen, linkGone; bool linkAll;
        // Only services that answer without a key and whose address is on the site of who made them.
        internal static readonly string[][] Services_ = { new string[] { "Microsoft Learn", "https://learn.microsoft.com/api/mcp", Lang.T("a documentação oficial do Windows e da Microsoft") }, new string[] { "DeepWiki", "https://mcp.deepwiki.com/mcp", Lang.T("explicações sobre projetos do GitHub") }, new string[] { "Hugging Face", "https://huggingface.co/mcp", Lang.T("modelos de IA, dados e artigos") } };
        List<Plug> Links_ { get { return example ? sampleLinks ?? new List<Plug>() : Plugs.All; } }

        void WireLinks()
        {
            StackPanel page = Get<StackPanel>("LinksPart"); board = page; rows = assistShow; after = delegate { }; first = true; Pair_(page); PhoneBox(); MailBox_(); HouseBox(); MusicBox(); Pair_(null); AgentsBox(); StackPanel list = new StackPanel(), ask = new StackPanel(), known = new StackPanel(); assistShow.Add(delegate { LinkRows(list); OfferRows(ask); KnownRows(known); });
            TextBox box = new TextBox(); box.Width = 420; box.MaxLength = 20000; box.AcceptsReturn = false; AutomationProperties.SetName(box, Lang.T("Endereço, comando ou configuração da conexão")); Action look = delegate { string bad; List<Plug> l = Plugs.Parse(box.Text, out bad); linkNote = bad; offer = bad == null ? l : null; if (offer != null) box.Text = ""; ShowAssist(); };
            DataObject.AddPastingHandler(box, delegate(object o, DataObjectPastingEventArgs e) { string t = e.DataObject.GetData(typeof(string)) as string; if (t == null || t.IndexOf('\n') < 0) return; e.CancelCommand(); box.Text = System.Text.RegularExpressions.Regex.Replace(t, @"\s*[\r\n]+\s*", " ").Trim(); box.CaretIndex = box.Text.Length; }); box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; look(); } };
            Button go = Act(Lang.T("Ver"), look); box.TextChanged += delegate { go.IsEnabled = box.Text.Trim() != ""; }; go.IsEnabled = false;
            TextBlock bad_ = Word(delegate { return linkNote; }, "Bad"); bad_.Visibility = Visibility.Collapsed; Box(Lang.T("Ferramentas externas"), Live_(Lang.T("Ligar uma ferramenta"), delegate { return Lang.T("Cole o endereço, o comando ou a configuração que o site dela mostra. Funciona com o que segue o padrão MCP."); }, Side(Hinted(box, "https://…/mcp, npx -y … ou { \"mcpServers\": … }"), go)), bad_, ask, list, known,
                Word(delegate { return Lang.T("Antes de usar uma ferramenta, ele mostra os dados exatos e espera o seu sim. Você escolhe quais pode usar sem perguntar. As chaves ficam neste computador, protegidas pela sua conta do Windows, e um programa ligado aqui fecha sozinho depois de 3 minutos sem uso."); }, null), LentPart());
        }

        string mailNote; bool mailBusy;
        /// The e-mail of the user, typed by the user. The password goes straight to a file only this account of Windows can read.
        void MailBox_()
        {
            TextBox at = new TextBox(); at.Width = 230; at.MaxLength = 120; AutomationProperties.SetName(at, Lang.T("Seu e-mail")); PasswordBox key = new PasswordBox(); key.Width = 190; key.MaxLength = 200; AutomationProperties.SetName(key, Lang.T("Senha de app")); Func<bool> on = delegate { return !example && Letters.On; };
            Button go = Act(Lang.T("Ligar"), delegate
            {
                string a = at.Text.Trim(), k = key.Password.Trim(), host = Letters.Host(a); if (example || mailBusy) return; if (host == null) { mailNote = Lang.T("Outlook e Hotmail não aceitam mais senha em programas. Ainda não funciona com eles."); ShowAssist(); return; } if (host == "" || k == "") { mailNote = Lang.T("Preencha o e-mail e a senha de app."); ShowAssist(); return; } if (host == "imap.gmail.com") k = k.Replace(" ", ""); key.Clear(); mailBusy = true; mailNote = Lang.T("Conferindo…"); ShowAssist();
                ThreadPool.QueueUserWorkItem(delegate { string say; Letters.Keep(new Postbox { Address = a, Server = host }); Thinker.Keep(Letters.Slot, k); try { int n = Letters.Read(null, true, 3, 30, 0, DateTime.Now).Count; say = null; mailCount = n; } catch (InvalidOperationException e) { say = e.Message; } catch (System.IO.IOException) { say = Lang.T("Não consegui falar com o servidor do seu e-mail."); } if (say != null) Thinker.Keep(Letters.Slot, ""); Window.Dispatcher.BeginInvoke(new Action(delegate { mailBusy = false; mailNote = say; ShowAssist(); })); });
            }); Button off = Act(Lang.T("Desligar"), delegate { if (example) return; Thinker.Keep(Letters.Slot, ""); Letters.Keep(new Postbox()); mailNote = null; ShowAssist(); }); StackPanel ask = Side(Hinted(at, Lang.T("voce@gmail.com")), Hint(key, Lang.T("Senha de app")), go), done = Side(off); assistShow.Add(delegate { bool v = on(); ask.Visibility = If(!v); done.Visibility = If(v); go.IsEnabled = !mailBusy; }); Grid both = new Grid(); both.Children.Add(ask); both.Children.Add(done);
            Button how = Act(Lang.T("Criar uma no Google"), delegate { Open("https://myaccount.google.com/apppasswords"); }); FrameworkElement help = Line(Lang.T("O que é a senha de app"), Lang.T("Uma senha só para programas, que você cria e cancela quando quiser. A sua senha normal não serve."), how); assistShow.Add(delegate { help.Visibility = If(!on()); }); CheckBox brief = Switch(Lang.T("Contar no resumo do dia"), Lang.T("Quantos não lidos e de quem."), delegate { return Letters.Box.Brief; }, delegate(bool v) { if (!example) { Postbox b = Letters.Box; b.Brief = v; Letters.Keep(b); } }); assistShow.Add(delegate { brief.Visibility = If(on()); });
            Box("E-mail", Live_(Lang.T("Sua caixa de entrada"), delegate { return mailNote ?? (on() ? Letters.Box.Address + (mailCount < 0 ? "" : mailCount == 0 ? Lang.T(". Nenhum não lido.") : Lang.T(". Não lidos: ") + mailCount + ".") : Lang.T("Ele só lê: não marca, não apaga e não envia. Pergunte “tem e-mail novo?” ou peça “me avisa quando chegar e-mail da Ana”.")); }, both), help, brief);
        }
        int mailCount = -1;
        /// Exactly what is going to be connected, before anything runs.
        void OfferRows(StackPanel to)
        {
            to.Visibility = If(offer != null); string now = offer == null ? "" : string.Join("|", offer.ConvertAll<string>(delegate(Plug p) { return p.Says; }).ToArray()); if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); if (offer == null) return; bool runs = offer.Exists(delegate(Plug p) { return p.Command != null; }); TextBlock t = new TextBlock(); t.Text = offer.Count > 1 ? Lang.T("Ligar estas ") + offer.Count + Lang.T(" ferramentas?") : Lang.T("Ligar ") + offer[0].Name + "?"; t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, 12, 0, 0); to.Children.Add(t);
            TextBlock why = Small(runs ? Lang.T("Vai rodar um programa neste computador, com as suas permissões. Ligue só se conhecer quem fez.") : Lang.T("O que você pedir a ela vai para esse endereço.")); why.TextWrapping = TextWrapping.Wrap; if (runs) why.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); to.Children.Add(why);
            foreach (Plug p in offer) { Border b = new Border(); b.CornerRadius = new CornerRadius(10); b.Padding = new Thickness(12, 8, 12, 9); b.Margin = new Thickness(0, 8, 0, 0); b.SetResourceReference(Border.BackgroundProperty, "Fill"); string line = p.Says + (p.Env.Count + p.Headers.Count == 0 ? "" : Lang.T("\nLeva junto: ") + string.Join(", ", new List<string>(p.Env.Count > 0 ? p.Env.Keys : (ICollection<string>)p.Headers.Keys).ToArray())); TextBlock code = new TextBlock(new Run(line)); code.FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"); code.FontSize = 12.5; code.TextWrapping = TextWrapping.Wrap; b.Child = code; to.Children.Add(b); }
            Button yes = Act(Lang.T("Ligar"), delegate { List<Plug> l = offer; offer = null; if (example) return; foreach (Plug p in l) { Plug x = p; Plugs.Add(x); Connect(x.Id); } ShowAssist(); }); yes.Style = (Style)Window.Resources["Primary"]; StackPanel end = Side(Act(Lang.T("Cancelar"), delegate { offer = null; ShowAssist(); }), yes); end.HorizontalAlignment = HorizontalAlignment.Right; end.Margin = new Thickness(0, 10, 0, 12); to.Children.Add(end);
        }
        void KnownRows(StackPanel to)
        {
            List<string[]> l = new List<string[]>(); foreach (string[] k in Services_) if (!Links_.Exists(delegate(Plug p) { return p.Url == k[1]; })) l.Add(k); to.Visibility = If(l.Count > 0 && offer == null); if (to.Tag as string == l.Count.ToString()) return; to.Tag = l.Count.ToString(); to.Children.Clear(); TextBlock t = Small(Lang.T("Para começar, sem chave e sem instalar nada:")); t.Margin = new Thickness(0, 11, 0, 0); to.Children.Add(t); WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 8, 0, 6); foreach (string[] k in l) { string[] x = k; Button b = Chip(x[0], delegate { string bad; offer = Plugs.Parse(x[1], out bad); offer[0].Name = x[0]; linkNote = null; ShowAssist(); }); b.ToolTip = Talk.Upper(x[2]); w.Children.Add(b); } to.Children.Add(w);
        }
        void LinkRows(StackPanel to)
        {
            List<Plug> l = Links_; string now = linkBusy + "/" + linkOpen + "/" + linkGone + "/" + linkAll; foreach (Plug p in l) { now += "|" + p.Id + p.On + p.Trouble + p.Locked; foreach (Gift g in p.Gifts) now += g.Name + g.Free; } to.Visibility = If(l.Count > 0); if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); int n = 0; foreach (Plug p in l) { if (n++ > 0) to.Children.Add(Rule()); to.Children.Add(LinkRow(p)); if (linkOpen == p.Id && p.Gifts.Count > 0) to.Children.Add(GiftRows(p)); }
        }
        FrameworkElement LinkRow(Plug p)
        {
            string id = p.Id; bool busy = linkBusy == id; int free = p.Gifts.FindAll(delegate(Gift g) { return g.Free; }).Count; string about = busy ? Lang.T("Conectando… Na primeira vez pode demorar, se ela precisar ser baixada.") : p.Trouble ?? (!p.On ? Lang.T("Desligada.") : (p.Gifts.Count == 1 ? Lang.T("1 ferramenta") : p.Gifts.Count + Lang.T(" ferramentas")) + (free == 0 ? Lang.T(", sempre perguntando antes.") : free == p.Gifts.Count ? Lang.T(", todas sem perguntar.") : ", " + free + Lang.T(" sem perguntar.")));
            StackPanel side; Button gone = Tiny("\uE74D", Lang.T("Remover ") + p.Name, true, delegate { linkGone = id; ShowAssist(); }); CheckBox on = new CheckBox(); on.IsChecked = p.On; AutomationProperties.SetName(on, p.Name + Lang.T(" ligada")); on.Click += delegate { if (loading) return; bool v = on.IsChecked == true; Change(id, delegate(Plug x) { x.On = v; }); if (!v && !example) ThreadPool.QueueUserWorkItem(delegate { Plugs.Close(id); }); };
            if (linkGone == id) side = Side(Act(Lang.T("Não"), delegate { linkGone = null; ShowAssist(); }), Act(Lang.T("Remover"), delegate { linkGone = null; if (example) return; ThreadPool.QueueUserWorkItem(delegate { Plugs.Close(id); }); if (!Plugs.Edit(delegate(List<Plug> l) { l.RemoveAll(delegate(Plug x) { return x.Id == id; }); })) linkNote = Lang.T("Não consegui gravar. Tente de novo."); ShowAssist(); }));
            else if (busy) side = Side(gone); else if (p.Locked) { PasswordBox key = new PasswordBox(); key.Width = 230; key.MaxLength = 4000; AutomationProperties.SetName(key, Lang.T("Chave de ") + p.Name); side = Side(Hint(key, Lang.T("Cole a chave aqui")), Act(Lang.T("Guardar"), delegate { string k = key.Password.Trim(); key.Clear(); if (k == "" || example) return; Change(id, delegate(Plug x) { x.Headers["Authorization"] = k.IndexOf(' ') > 0 ? k : "Bearer " + k; }); Connect(id); }), gone); }
            else if (p.Trouble != null) side = Side(Act(Lang.T("Tentar de novo"), delegate { if (!example) Connect(id); }), gone); else side = Side(Act(linkOpen == id ? Lang.T("Fechar") : Lang.T("Ferramentas"), delegate { linkOpen = linkOpen == id ? null : id; linkAll = false; ShowAssist(); }), gone, on);
            return Item(p.Name, p.Says, about, !busy && p.Trouble != null ? "Hot" : null, side);
        }
        /// A thing with a name, how it is going and what can be done with it.
        FrameworkElement Item(string title, string more, string about, string color, FrameworkElement side)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 11); DockPanel.SetDock(side, Dock.Right); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); d.Children.Add(side); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock name = new TextBlock(); name.TextTrimming = TextTrimming.CharacterEllipsis; name.Inlines.Add(new Run(title) { FontWeight = FontWeights.SemiBold }); if (more != "") { Run by = new Run("  " + more); by.SetResourceReference(TextElement.ForegroundProperty, "SoftText"); name.Inlines.Add(by); name.ToolTip = more; } s.Children.Add(name); TextBlock t = Small(about); t.TextWrapping = TextWrapping.Wrap; if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); s.Children.Add(t); string glyph = Sign(title); if (glyph != null) d.Children.Add(Mark_(glyph)); d.Children.Add(s); return d;
        }
        Grid Hint(PasswordBox key, string text) { TextBlock ghost = Small(text); ghost.IsHitTestVisible = false; ghost.VerticalAlignment = VerticalAlignment.Center; ghost.Margin = new Thickness(12, 0, 10, 1); ghost.Opacity = .7; key.PasswordChanged += delegate { ghost.Visibility = If(key.Password == ""); }; Grid g = new Grid(); g.Children.Add(key); g.Children.Add(ghost); return g; }
        FrameworkElement GiftRows(Plug p)
        {
            string id = p.Id; Border b = new Border(); b.CornerRadius = new CornerRadius(14); b.Padding = new Thickness(16, 4, 16, 4); b.Margin = new Thickness(0, 0, 0, 14); b.SetResourceReference(Border.BackgroundProperty, "Fill"); StackPanel s = new StackPanel(); b.Child = s; DockPanel top = new DockPanel(); top.Margin = new Thickness(0, 9, 0, 9); List<Gift> read = p.Gifts.FindAll(delegate(Gift g) { return g.Reads; }); bool all = read.Count > 0 && read.TrueForAll(delegate(Gift g) { return g.Free; }); if (read.Count > 0) { Button q = Chip(all ? Lang.T("Voltar a perguntar em todas") : Lang.T("Não perguntar nas que só consultam"), delegate { Change(id, delegate(Plug x) { foreach (Gift g in x.Gifts) if (all || g.Reads) g.Free = !all; }); }); q.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(q, Dock.Right); top.Children.Add(q); } TextBlock head = Small(Lang.T("Usar sem perguntar")); head.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(head); s.Children.Add(top); int n = 0;
            foreach (Gift g in p.Gifts)
            {
                if (n++ == 10 && !linkAll && p.Gifts.Count > 12) { s.Children.Add(Rule()); Button more = Chip(Lang.T("Mostrar as outras ") + (p.Gifts.Count - 10), delegate { linkAll = true; ShowAssist(); }); more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 9, 0, 9); s.Children.Add(more); break; } s.Children.Add(Rule()); string tool = g.Name, about = System.Text.RegularExpressions.Regex.Replace(g.About, @"\s+", " "); if (about.Length > 150) about = about.Substring(0, 150).TrimEnd() + "…"; CheckBox c = new CheckBox(); c.Margin = new Thickness(0, 9, 0, 9); StackPanel t = new StackPanel(); TextBlock name = new TextBlock(); name.Inlines.Add(new Run(g.Name) { FontWeight = FontWeights.SemiBold }); Run kind = new Run(g.Reads ? Lang.T("  diz que só consulta") : Lang.T("  pode mudar algo")); kind.FontSize = 12; kind.SetResourceReference(TextElement.ForegroundProperty, g.Reads ? "SoftText" : "Hot"); name.Inlines.Add(kind); t.Children.Add(name); if (about != "") { TextBlock a = Small(about); a.TextWrapping = TextWrapping.Wrap; t.Children.Add(a); } c.Content = t; c.IsChecked = g.Free; AutomationProperties.SetName(c, Lang.T("Usar ") + g.Name + Lang.T(" sem perguntar")); c.Click += delegate { bool v = c.IsChecked == true; Change(id, delegate(Plug x) { foreach (Gift y in x.Gifts) if (y.Name == tool) y.Free = v; }); }; s.Children.Add(c);
            }
            return b;
        }
        void Change(string id, Action<Plug> change) { linkNote = null; if (example) { Plug p = Links_.Find(delegate(Plug x) { return x.Id == id; }); if (p != null) change(p); } else if (!Plugs.Set(id, change)) linkNote = Lang.T("Não consegui gravar. Tente de novo."); ShowAssist(); }
        void Connect(string id)
        {
            linkBusy = id; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { Plug p = Plugs.All.Find(delegate(Plug x) { return x.Id == id; }); if (p != null) { p = Ai.Js().Deserialize<Plug>(Ai.Js().Serialize(p)); Plugs.Try(p); Plugs.Set(id, delegate(Plug x) { x.Gifts = p.Gifts; x.Trouble = p.Trouble; x.Locked = p.Locked; }); } Window.Dispatcher.BeginInvoke(new Action(delegate { if (linkBusy == id) linkBusy = null; ShowAssist(); })); });
        }
        /// For the pictures: two that work and one that asks for a key. The tools are the ones these services really have.
        static List<Plug> SampleLinks()
        {
            string bad; List<Plug> l = new List<Plug>(); foreach (string[] k in new string[][] { Services_[0], new string[] { "GitHub", "https://api.githubcopilot.com/mcp/" } }) { Plug p = Plugs.Parse(k[1], out bad)[0]; p.Name = k[0]; p.Id = "x" + l.Count; l.Add(p); } foreach (string[] g in new string[][] { new string[] { "microsoft_docs_search", Lang.T("Procura na documentação oficial da Microsoft e devolve os trechos mais próximos.") }, new string[] { "microsoft_docs_fetch", Lang.T("Lê uma página inteira da documentação.") }, new string[] { "microsoft_code_sample_search", Lang.T("Procura exemplos de código oficiais.") } }) l[0].Gifts.Add(new Gift { Name = g[0], About = g[1], Shape = "{\"type\":\"object\"}", Reads = true, Free = l[0].Gifts.Count == 0 }); l[1].Trouble = Lang.T("O serviço pede uma chave."); l[1].Locked = true; return l;
        }
    }
}
