using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;

namespace BoxBox
{
    /// The line of AIs in the settings: who comes first, how each one is now, what it used today and when the next takes over.
    sealed partial class Ui
    {
        internal Thinker sampleLine; string seatOpen, lineNote, addMaker, seatSwap; /* seatSwap: the one that gives its place to the next choice */ List<string> addOffers; bool addAsking; StackPanel seats_;
        Thinker Line_ { get { return example ? sampleLine ?? (sampleLine = new Thinker()) : Thinker.Now; } }
        static string Auto_ { get { return Lang.T("Automático"); } }
        void Turn_(Action<Thinker> change) { lineNote = null; if (example) change(Line_); else if (!Thinker.Edit(change)) lineNote = Lang.T("Não consegui gravar a escolha."); shownTalk = null; ShowAssist(); }
        /// What the program does with Gemini when no model is chosen, in the order it tries.
        static string Order_() { return Lang.T("Conversa: ") + string.Join(Lang.T(", depois "), Ai.Smart) + Lang.T(". Agente e pedidos rápidos: ") + string.Join(Lang.T(", depois "), Ai.Quick) + "."; }

        /// The card, with the situations folded in it. Gives back what the page puts in the columns.
        FrameworkElement LineBox(StackPanel to)
        {
            StackPanel rack = Rack_(to, Lang.T("Fila de modelos"), Lang.T("Se a primeira parar, a próxima assume e a resposta diz por quê.")); StackPanel all = new StackPanel(); all.Tag = -1; rack.Children.Add(all); seats_ = new StackPanel(); all.Children.Add(seats_); assistShow.Add(delegate { SeatRows(false); });
            TextBlock note = Word(delegate { return lineNote; }, "Hot"); all.Children.Add(note); FrameworkElement add = AddRow_(); all.Children.Add(add); assistShow.Add(delegate { add.Visibility = If(!Lost_()); });
            DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromSeconds(5); t.Tick += delegate { if (!example && Window.IsVisible && page == "settings" && part == "assist") SeatRows(true); }; t.Start(); // who was resting comes back by itself, and what was used goes up
            SwapBox(); Tuck_(rack, "swap", "\uE895", Lang.T("Em que situações a próxima assume, e quando a primeira volta."), delegate { Swap s = Line_.Rules; int n = 0; foreach (string w in new string[] { "minute", "day", "down", "slow", "cap", "game", "full" }) if (s.On(w)) n++; if (s.Kind) n++; return n == 8 ? Lang.T("Todas ligadas") : n == 0 ? Lang.T("Nunca troca") : n + Lang.T(" de 8 ligadas"); }); return (Border)rack.Tag;
        }
        bool Lost_() { if (example) return Fails_ || Waits_; Thinker read = Thinker.Now; return Thinker.Lost != null; }

        /// How it is right now, and whether that asks for attention.
        string State_(Thinker c, Place x, out bool bad)
        {
            Maker m = Maker.Get(x.Maker); bad = true; if (!(example ? x.Maker != "groq" && (x.Maker != "gemini" || HasKey || c.Seats().Count > 1) : c.Able(x))) return x.Maker == "gemini" || x.Model != null && !m.Local && m.Id != "other" ? Lang.T("Sem chave. Fica de fora até você guardar uma.") : x.Model == null ? Lang.T("Falta escolher o modelo.") : x.Maker == Motor.Id ? Lang.T("Não está neste computador. Baixe de novo mais abaixo.") : Lang.T("Falta o endereço do serviço.");
            AiError e = example ? null : Relief.Barred(c, x); if (e != null) return e.Code == -7 ? Lang.T("Espera o jogo fechar.") : Lang.T("Chegou ao teto que você pôs. Volta amanhã."); Rest r = example ? Bill_.Rests.Find(delegate(Rest y) { return y.Key == x.Key; }) : Relief.Of(x.Key); if (r != null && r.Why == "key") return Lang.T("O serviço recusou a chave. Escolha ele em Quem pensa e guarde outra."); if (r != null && r.Why == "gone") return Lang.T("Este modelo saiu do serviço. Troque por outro no botão ao lado."); if (r != null && r.Why == "plan") return Lang.T("A sua conta não tem acesso a este modelo. Troque por outro no botão ao lado, ou veja o plano no site dele."); if (r != null) return Lang.T("Descansa até ") + Relief.Hour(r.Until) + ": " + Relief.Word(r.Why) + "."; bad = false; return m.Local && x.Maker != Motor.Id ? Lang.T("Pronta, com o programa dela aberto.") : Lang.T("Pronta.");
        }
        /// What was counted, and nothing that was not.
        static string Spent_(Bill b, Place x)
        {
            Used u = b.Day(x.Maker, x.Model); if (u.Calls == 0) return Lang.T("Ainda não respondeu hoje.") + (u.Fails > 0 ? " " + u.Fails + (u.Fails == 1 ? Lang.T(" falha") : Lang.T(" falhas")) + "." : ""); string s = Lang.T("Hoje: ") + Bill.Times(u.Calls) + ", " + (u.In + u.Out == 0 ? Lang.T("tokens não informados") : Bill.Big(u.In) + Lang.T(" tokens lidos e ") + Bill.Big(u.Out) + Lang.T(" escritos") + (u.Blind > 0 ? Lang.T(", fora ") + u.Blind + Lang.T(" sem informar") : "")) + (u.Cost > 0 ? ", US$ " + u.Cost.ToString(u.Cost < 1 ? "0.000" : "0.00", Br_) : "") + ".";
            long now = b.Minute(x.Maker, x.Model); return s + (u.Peak > 0 ? Lang.T(" No último minuto: ") + Bill.Big(now) + Lang.T(", pico de ") + Bill.Big(u.Peak) + "." : "");
        }
        static string Limit_(Bill b, Place x)
        {
            if (Maker.Get(x.Maker).Local) return Lang.T("Sem limite: roda neste computador."); List<Quota> l = b.Limits(x.Maker, x.Model); if (l.Count == 0) return Lang.T("Limite: não informado pelo serviço."); List<string> o = new List<string>(); foreach (Quota q in l) { string what = q.Kind == "tokens" ? " tokens" : Lang.T(" consultas"), per = q.Per == "day" ? Lang.T(" por dia") : q.Per == "minute" ? Lang.T(" por minuto") : ""; o.Add((q.Left < 0 ? Bill.Big(q.Most) + what + per : Lang.T("faltam ", "amount") + Bill.Big(q.Left) + (q.Most < 0 ? "" : Lang.T(" de ") + Bill.Big(q.Most)) + what + per) + (q.Until == null ? "" : Lang.T(", renova às ") + Relief.Hour(q.Until)) + (x.Model == null && q.Model != null ? " (" + q.Model + ")" : "")); if (o.Count == 3) break; } return Lang.T("Limite: ") + string.Join("; ", o.ToArray()) + ".";
        }
        /// quiet: the clock asked, so nothing moves under the hands of the person.
        void SeatRows(bool quiet)
        {
            StackPanel to = seats_; if (quiet && to.IsKeyboardFocusWithin) return; if (Lost_())
            {
                string why = example ? Fails_ ? Lang.T("Outro programa está usando o arquivo ") + "ia.json." : null : Thinker.Lost; if (to.Tag as string == "x" + why) return; to.Tag = "x" + why; to.Children.Clear(); to.Children.Add(why == null ? Reading_(Lang.T("Lendo a fila"), Lang.T("Leva alguns segundos.")) : Failed_(Lang.T("Não consegui ler a fila"), why + Lang.T(" Até lá, vale o Gemini, se houver chave."), Retry_(ShowAssist))); return;
            }
            Thinker c = Line_; Bill b = Bill_; List<Place> l = c.Seats(); string now = seatOpen + "|" + rating + "|"; bool[] bad = new bool[l.Count]; string[] state = new string[l.Count], spent = new string[l.Count], limit = new string[l.Count]; for (int i = 0; i < l.Count; i++) { state[i] = State_(c, l[i], out bad[i]); spent[i] = Spent_(b, l[i]); limit[i] = Limit_(b, l[i]); Bound k = c.Bound(l[i].Key); now += l[i].Key + state[i] + spent[i] + limit[i] + k.Tokens + "/" + k.Cost + k.Eyes + "|"; }
            if (to.Tag as string == now) return; to.Tag = now; to.Children.Clear(); for (int i = 0; i < l.Count; i++) { if (i > 0) to.Children.Add(Rule()); to.Children.Add(SeatRow(c, b, l, i, state[i], bad[i], spent[i], limit[i])); }
        }
        FrameworkElement SeatRow(Thinker c, Bill b, List<Place> l, int i, string state, bool bad, string spent, string limit)
        {
            Place x = l[i]; string key = x.Key; Bound had = c.Bound(key); Action<int, int> move = delegate(int from, int at) { Turn_(delegate(Thinker t) { List<Place> n = t.Seats(); Place s = n.Find(delegate(Place y) { return y.Key == key; }); if (s == null || at < 0 || at >= n.Count) return; n.Remove(s); n.Insert(at, s); t.Line(n); offered = null; }); };
            List<FrameworkElement> side = new List<FrameworkElement>(); bool rests = example ? b.Rests.Exists(delegate(Rest r) { return r.Key == key; }) : Relief.Of(key) != null; if (rests) side.Add(Tiny("\uE72C", Lang.T("Chamar de volta agora: ") + x.Name, true, delegate { if (!example) Relief.Free(key); ShowAssist(); }));
            if (x.Maker != Motor.Id) side.Add(Tiny("\uE8AB", Lang.T("Trocar o modelo: ") + x.Name, true, delegate { bool off = seatSwap == key; seatSwap = off ? null : key; addMaker = off ? null : x.Maker; addOffers = null; lineNote = null; if (off) ShowAssist(); else if (example) { addOffers = new List<string> { "qwen3:8b" }; ShowAssist(); } else Offers_(x.Maker); }));
            if (l.Count > 1) { side.Add(Tiny("\uE70E", Lang.T("Subir na fila: ") + x.Name, i > 0, delegate { move(i, i - 1); })); side.Add(Tiny("\uE70D", Lang.T("Descer na fila: ") + x.Name, i < l.Count - 1, delegate { move(i, i + 1); })); } bool open = seatOpen == key; side.Add(Tiny("\uE713", Lang.T("Para que serve, teto e permissões: ") + x.Name, true, delegate { seatOpen = open ? null : key; ShowAssist(); })); if (l.Count > 1) side.Add(Tiny("\uE74D", Lang.T("Tirar da fila: ") + x.Name, true, delegate { Turn_(delegate(Thinker t) { List<Place> n = t.Seats(); n.RemoveAll(delegate(Place y) { return y.Key == key; }); t.Line(n); }); }));
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 11); StackPanel tools = new StackPanel(); tools.Orientation = Orientation.Horizontal; foreach (FrameworkElement e in side) tools.Children.Add(e); tools.VerticalAlignment = VerticalAlignment.Top; tools.Margin = new Thickness(12, -4, 0, 0); DockPanel.SetDock(tools, Dock.Right); d.Children.Add(tools);
            TextBlock n_ = new TextBlock(); n_.Text = (i + 1).ToString(); n_.FontSize = 17; n_.FontWeight = FontWeights.SemiBold; n_.MinWidth = 18; n_.Margin = new Thickness(0, -2, 8, 0); if (i > 0) n_.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); DockPanel.SetDock(n_, Dock.Left); d.Children.Add(n_); StackPanel w = new StackPanel(); TextBlock name = new TextBlock(); name.TextWrapping = TextWrapping.Wrap; name.Inlines.Add(new Run(x.Name) { FontWeight = FontWeights.SemiBold }); Run by = new Run("  " + Maker.Get(x.Maker).Name.Split(',')[0]); by.SetResourceReference(TextElement.ForegroundProperty, "SoftText"); name.Inlines.Add(by); w.Children.Add(name);
            TextBlock s_ = Small(state); s_.TextWrapping = TextWrapping.Wrap; s_.Margin = new Thickness(0, 2, 0, 0); s_.SetResourceReference(TextBlock.ForegroundProperty, bad ? "Hot" : "Text"); AutomationProperties.SetLiveSetting(s_, AutomationLiveSetting.Polite); w.Children.Add(s_); Used told = b.Day(x.Maker, x.Model); /* what nobody knows yet is not a line */ foreach (string line in new string[] { told.Calls + told.Fails > 0 ? spent : null, b.Limits(x.Maker, x.Model).Count > 0 || Maker.Get(x.Maker).Local ? limit : null }) { if (line == null) continue; TextBlock t = Small(line); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 1, 0, 0); w.Children.Add(t); }
            Used used = b.Day(x.Maker, x.Model); double part = Math.Max(had.Tokens > 0 ? (double)(used.In + used.Out) / had.Tokens : 0, had.Cost > 0 ? used.Cost / had.Cost : 0); if (had.Tokens > 0 || had.Cost > 0)
            {
                TextBlock t = Small(Lang.T("Seu teto: ") + (had.Tokens > 0 ? Bill.Big(had.Tokens) + " tokens" : "") + (had.Tokens > 0 && had.Cost > 0 ? Lang.T(" ou ") : "") + (had.Cost > 0 ? "US$ " + had.Cost.ToString("0.00", Br_) : "") + Lang.T(" por dia, ") + (int)Math.Min(100, part * 100) + Lang.T("% usado.")); t.Margin = new Thickness(0, 1, 0, 0); w.Children.Add(t); Border track = new Border(); track.Height = 4; track.CornerRadius = new CornerRadius(2); track.Margin = new Thickness(0, 6, 0, 1); track.SetResourceReference(Border.BackgroundProperty, "Track"); Border fill = new Border(); fill.CornerRadius = new CornerRadius(2); fill.HorizontalAlignment = HorizontalAlignment.Left; fill.SetResourceReference(Border.BackgroundProperty, part >= 1 ? "Hot" : "Accent"); track.Child = fill; track.SizeChanged += delegate { fill.Width = track.ActualWidth * Math.Min(1, part); }; w.Children.Add(track);
            }
            if (open) w.Children.Add(Bounds_(c, l, i, had)); d.Children.Add(w); return d;
        }
        /// A choice that is made again with the row, so it is not in the list of what the page refreshes.
        ComboBox Pick_(string name, string[] names, int now, Action<int> set) { ComboBox c = new ComboBox(); c.Width = Broad_(names, 190, 320); foreach (string n in names) c.Items.Add(n); c.SelectedIndex = now; AutomationProperties.SetName(c, name); c.SelectionChanged += delegate { if (!loading && c.SelectedIndex >= 0) set(c.SelectedIndex); }; return c; }
        FrameworkElement Bounds_(Thinker c, List<Place> l, int i, Bound had)
        {
            Place x = l[i]; string key = x.Key; StackPanel s = new StackPanel(); s.Margin = new Thickness(0, 6, 0, 0); foreach (string say in new string[] { Maker.Get(x.Maker).Suits, Maker.Tested(x) }) { TextBlock y = Small(Tied(say)); y.TextWrapping = TextWrapping.Wrap; y.Margin = new Thickness(0, 2, 0, 3); s.Children.Add(y); } if (x.Maker != Motor.Id && (x.Model != null || x.Maker == "gemini")) s.Children.Add(RateRow(Votes.Id(x), x.Name)); /* the ones of this computer are rated in their own list */ Action<Action<Bound>> set = delegate(Action<Bound> f) { Turn_(delegate(Thinker t) { Bound b = t.Bound(key); f(b); t.Bounds[key] = b; }); };
            List<long> tokens = new List<long> { 0, 50000, 100000, 250000, 500000, 1000000, 2000000, 5000000 }; if (!tokens.Contains(had.Tokens)) tokens.Add(had.Tokens); s.Children.Add(Rule()); s.Children.Add(Line(Lang.T("Teto de tokens por dia"), Lang.T("Ao chegar nele, ela só volta amanhã."), Pick_(Lang.T("Teto de tokens por dia"), tokens.ConvertAll<string>(delegate(long n) { return n == 0 ? Lang.T("Sem teto") : Bill.Big(n); }).ToArray(), tokens.IndexOf(had.Tokens), delegate(int v) { set(delegate(Bound b) { b.Tokens = tokens[v]; }); })));
            if (x.Maker == "openrouter") { List<double> cost = new List<double> { 0, .1, .5, 1, 2, 5, 10 }; if (!cost.Contains(had.Cost)) cost.Add(had.Cost); s.Children.Add(Rule()); s.Children.Add(Line(Lang.T("Teto de gasto por dia"), Lang.T("Pelo preço que o serviço informa em cada resposta."), Pick_(Lang.T("Teto de gasto por dia"), cost.ConvertAll<string>(delegate(double n) { return n == 0 ? Lang.T("Sem teto") : "US$ " + n.ToString("0.00", Br_); }).ToArray(), cost.IndexOf(had.Cost), delegate(int v) { set(delegate(Bound b) { b.Cost = cost[v]; }); }))); } else if (!Maker.Get(x.Maker).Local) { TextBlock t = Small(Lang.T("Este serviço não informa o preço de cada resposta, então o teto é só de tokens.")); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(t); }
            if (i > 0 && c.Here(c.Use) && !c.Here(x.Maker)) { CheckBox eyes = new CheckBox(); eyes.IsChecked = had.Eyes; AutomationProperties.SetName(eyes, Lang.T("Pode receber imagens")); eyes.Click += delegate { bool v = eyes.IsChecked == true; set(delegate(Bound b) { b.Eyes = v; }); }; s.Children.Add(Rule()); s.Children.Add(Line(Lang.T("Pode receber imagens"), Lang.T("Fotos da tela e imagens que você manda saem do computador quando ela assumir. Desligado, vai só o texto, e pedido de olhar imagem não vai."), eyes)); } return s;
        }
        FrameworkElement AddRow_()
        {
            ComboBox who = new ComboBox(), what = new ComboBox(); who.Width = 190; what.Width = 230; who.ToolTip = Lang.T("Escolha o serviço"); what.ToolTip = Lang.T("Escolha o modelo"); what.IsTextSearchEnabled = true; AutomationProperties.SetName(who, Lang.T("Serviço para pôr na fila")); AutomationProperties.SetName(what, Lang.T("Modelo para pôr na fila")); List<string> ids = new List<string>(); Button go = Act(Lang.T("Pôr na fila"), null_); go.Click += delegate { string v = what.SelectedItem as string; if (addMaker == null || v == null) return; string id = addMaker; Place x = new Place(id, id == "gemini" && v == Auto_ ? null : v); bool twice = Line_.Seats().Exists(delegate(Place y) { return y.Key == x.Key; }); if (twice) { lineNote = Lang.T("Esse modelo já está na fila."); ShowAssist(); return; } string out_ = seatSwap; addMaker = seatSwap = null; addOffers = null; Turn_(delegate(Thinker t) { t.Trade(out_, x); }); offered = null; };
            who.SelectionChanged += delegate { if (loading || who.SelectedIndex < 0) return; lineNote = null; seatSwap = null; addMaker = ids[who.SelectedIndex]; addOffers = null; if (example) { addOffers = new List<string> { "qwen3:8b" }; ShowAssist(); } else Offers_(addMaker); }; what.SelectionChanged += delegate { go.IsEnabled = what.SelectedItem != null; };
            FrameworkElement row = Live_(Lang.T("Pôr mais uma"), delegate { if (seatSwap != null && Line_.Seats().Find(delegate(Place y) { return y.Key == seatSwap; }) == null) seatSwap = null; return addAsking ? Lang.T("Procurando os modelos…") : seatSwap != null && addOffers != null && addOffers.Count > 0 ? Lang.T("Escolha o modelo que entra no lugar de ") + Line_.Seats().Find(delegate(Place y) { return y.Key == seatSwap; }).Name + Lang.T(". O teto e as permissões ficam.") : addMaker != null && addOffers != null && addOffers.Count == 0 ? Lang.T("Esse serviço não listou nenhum modelo de conversa.") : Line_.Here(Line_.Use) ? Lang.T("Uma da internet na fila recebe o texto do pedido quando a deste computador não puder. Imagens, só se você permitir nela.") : Lang.T("Aparecem os serviços com chave guardada e os deste computador. Pode repetir o serviço com outro modelo."); }, Side(who, what, go));
            assistShow.Add(delegate
            {
                List<string> able = new List<string>(); foreach (Maker m in Maker.All) if (example ? m.Id == "gemini" || m.Local : m.Local ? m.Id != Motor.Id || Motor.Here : m.Id == "other" ? Thinker.Allowed(Thinker.Now.Address) : Thinker.Has(m.Id)) able.Add(m.Id); string mark = string.Join("|", able.ToArray()); if (who.Tag as string != mark) { who.Tag = mark; ids.Clear(); ids.AddRange(able); who.Items.Clear(); foreach (string id in able) who.Items.Add(Maker.Get(id).Name.Split(',')[0]); } who.SelectedIndex = addMaker == null ? -1 : ids.IndexOf(addMaker);
                List<string> l = addOffers ?? new List<string>(); string now = addMaker + ":" + string.Join("|", l.ToArray()); if (what.Tag as string != now) { what.Tag = now; what.Items.Clear(); if (addMaker == "gemini" && addOffers != null) what.Items.Add(Auto_); foreach (string s in l) what.Items.Add(s); if (what.Items.Count == 1) what.SelectedIndex = 0; } what.Visibility = go.Visibility = If(what.Items.Count > 0); go.IsEnabled = what.SelectedItem != null; go.Content = seatSwap != null ? Lang.T("Trocar") : Lang.T("Pôr na fila"); who.IsEnabled = !addAsking && ids.Count > 0;
            }); return row;
        }
        void Offers_(string id)
        {
            if (addAsking) return; addAsking = true; ShowAssist(); ThreadPool.QueueUserWorkItem(delegate { List<string> l = null; string bad = null; try { l = Other.Offered(id, Maker.Get(id).Local ? 4000 : 15000); } catch (AiError e) { e.Who = id; bad = e.Say; } Window.Dispatcher.BeginInvoke(new Action(delegate { addAsking = false; if (addMaker == id) { addOffers = l; if (bad != null) { lineNote = bad; addMaker = null; } } ShowAssist(); })); });
        }

        // ---- the situations
        void SwapBox()
        {
            Func<string, string, Func<Swap, bool>, Action<Swap, bool>, CheckBox> one = delegate(string name, string sub, Func<Swap, bool> get, Action<Swap, bool> put) { return Switch(name, sub, delegate { return get(Line_.Rules); }, delegate(bool v) { Turn_(delegate(Thinker t) { put(t.Rules, v); }); }); };
            int[] waits = { 0, 10, 20, 30, 60, 120 }; ComboBox wait = Options(Array.ConvertAll(waits, delegate(int n) { return n == 0 ? Lang.T("O tempo do pedido") : n + Lang.T(" segundos"); }), delegate { return Math.Max(0, Array.IndexOf(waits, Line_.Rules.Wait)); }, delegate(int v) { Turn_(delegate(Thinker t) { t.Rules.Wait = waits[v]; }); }); FrameworkElement slow = Line(Lang.T("Quanto esperar"), Lang.T("Depois disso, a próxima assume. Trabalhos longos, como desenhar, têm o próprio tempo."), wait); assistShow.Add(delegate { slow.Visibility = If(Line_.Rules.Slow); });
            string[] back = { Lang.T("Assim que ela puder"), Lang.T("Depois de uma hora"), Lang.T("No dia seguinte"), Lang.T("Só quando eu chamar") }; FrameworkElement talk = Kind_(Lang.T("Conversa e pedidos curtos"), null, delegate(Swap s) { return s.Talk; }, delegate(Thinker t, string k) { t.Rules.Talk = k; }), agent = Kind_(Lang.T("Agente na tela"), null, delegate(Swap s) { return s.Agent; }, delegate(Thinker t, string k) { t.Rules.Agent = k; }), image = Kind_(Lang.T("Pedidos com imagem"), Lang.T("Escolher uma da internet permite que ela receba imagens."), delegate(Swap s) { return s.Image; }, delegate(Thinker t, string k) { t.Looks(k); });
            Box(Lang.T("Quando trocar"), Word(delegate { return Lang.T("Com a situação desligada, o pedido para e diz o motivo, sem passar para a próxima."); }, null),
                one(Lang.T("Limite por minuto"), Lang.T("Volta quando o serviço diz que pode, ou em 1 minuto se ele não disser."), delegate(Swap s) { return s.Minute; }, delegate(Swap s, bool v) { s.Minute = v; }),
                one(Lang.T("Limite do dia ou crédito"), Lang.T("Sem hora informada, tento de novo a cada hora."), delegate(Swap s) { return s.Day; }, delegate(Swap s, bool v) { s.Day = v; }),
                one(Lang.T("Erro ou serviço cheio"), Lang.T("Também sem internet, com a chave recusada ou com o modelo fora do catálogo."), delegate(Swap s) { return s.Down; }, delegate(Swap s, bool v) { s.Down = v; }),
                one(Lang.T("Demora"), null, delegate(Swap s) { return s.Slow; }, delegate(Swap s, bool v) { s.Slow = v; }), slow,
                one(Lang.T("Teto que eu pus"), Lang.T("O de cada uma, no botão de ajustes dela, e o limite de consultas do dia."), delegate(Swap s) { return s.Cap; }, delegate(Swap s, bool v) { s.Cap = v; }),
                one(Lang.T("Jogo aberto"), Lang.T("O modelo deste computador deixa a placa para o jogo, e a próxima responde."), delegate(Swap s) { return s.Game; }, delegate(Swap s, bool v) { s.Game = v; }),
                one(Lang.T("Conversa grande demais"), Lang.T("Quando o texto não cabe no modelo."), delegate(Swap s) { return s.Full; }, delegate(Swap s, bool v) { s.Full = v; }),
                one(Lang.T("Tipo de pedido"), Lang.T("Uma para cada tipo. Sem escolha, vale a ordem da fila."), delegate(Swap s) { return s.Kind; }, delegate(Swap s, bool v) { s.Kind = v; }), talk, agent, image,
                Line(Lang.T("Quando a que parou volta"), Lang.T("Dá para chamar antes, na linha dela."), Options(back, delegate { return Line_.Rules.Back; }, delegate(int v) { Turn_(delegate(Thinker t) { t.Rules.Back = v; }); })));
        }
        /// Who goes first in one kind of request, among the ones of the line.
        FrameworkElement Kind_(string name, string sub, Func<Swap, string> get, Action<Thinker, string> put)
        {
            ComboBox c = new ComboBox(); c.Width = 230; List<string> keys = new List<string>(); FrameworkElement row = Line(name, sub, c); c.SelectionChanged += delegate { if (loading || c.SelectedIndex < 0) return; string k = keys[c.SelectedIndex]; Turn_(delegate(Thinker t) { put(t, k); }); };
            assistShow.Add(delegate { List<Place> l = Line_.Seats(); string mark = ""; foreach (Place x in l) mark += x.Key + "|"; if (c.Tag as string != mark) { c.Tag = mark; keys.Clear(); c.Items.Clear(); keys.Add(null); c.Items.Add(Lang.T("A ordem da fila")); foreach (Place x in l) { keys.Add(x.Key); c.Items.Add(x.Name); } } c.SelectedIndex = Math.Max(0, keys.IndexOf(get(Line_.Rules))); row.Visibility = If(Line_.Rules.Kind && l.Count > 1); }); return row;
        }
        /// For the pictures: three in the line, one of them resting, and one without a key.
        internal static Thinker SampleLine(bool alone, Bill b)
        {
            Only(); Thinker t = new Thinker(); t.Use = "gemini"; if (alone) return t; t.Models["gemini"] = "gemini-helium"; t.Next = new List<Place> { new Place("openrouter", "qwen/qwen3-32b"), new Place("gemini", null), new Place(Motor.Id, "qwen3.5-4b"), new Place("groq", "openai/gpt-oss-20b") }; t.Bounds["openrouter/qwen/qwen3-32b"] = new Bound { Tokens = 250000, Cost = 1 };
            DateTime n = Bill.Clock(); string day = n.ToString("yyyy-MM-dd"); b.List.RemoveAll(delegate(Used u) { return u.Day == day; }); b.List.Add(new Used { Day = day, Maker = "gemini", Model = "gemini-helium", Calls = 20, Fails = 1, In = 71200, Out = 6400, Ms = 34000, Peak = 9800 }); b.List.Add(new Used { Day = day, Maker = "openrouter", Model = "qwen/qwen3-32b", Calls = 34, In = 148000, Out = 11300, Ms = 61000, Cost = .042, Peak = 12100 }); b.List.Add(new Used { Day = day, Maker = Motor.Id, Model = "qwen3.5-4b", Calls = 6, In = 15800, Out = 1200, Ms = 15000, Peak = 5200 });
            b.Rests.Add(new Rest { Key = "gemini/gemini-helium", Until = Store.Stamp(n.AddMinutes(38)), Why = "day", Times = 1 }); b.Told.Add(new Quota { Maker = "gemini", Model = "gemini-helium", Kind = "requests", Per = "day", Most = 20, Left = 0, Until = Store.Stamp(n.AddMinutes(38)), At = Store.Stamp(n) }); b.Told.Add(new Quota { Maker = "openrouter", Model = "qwen/qwen3-32b", Kind = "requests", Most = 1000, Left = 966, At = Store.Stamp(n) }); b.Ticks.Add(new Tick { At = Store.Stamp(n), Maker = "openrouter", Model = "qwen/qwen3-32b", Tokens = 4300 }); return t;
        }
    }
}
