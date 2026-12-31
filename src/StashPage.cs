using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace BoxBox
{
    public static partial class Brain
    {
        const string Ask_ = "^ (?:(?:pode|por favor|agora|me diz|me fala|sabe) )*";
        /// "que jogos ainda dão carta?", "quais jogos ganharam conquista nova?". null when it is about something else.
        internal static Reply Stash_(string text, string all, Around a)
        {
            if (Regex.IsMatch(all, Ask_ + "(?:(?:que|quais|qual|quantos|tem) (?:dos )?(?:meus )?jogos? (?:que )?(?:ainda |inda )?(?:dao|da|tem|tem para cair|soltam|dropam|falta|faltam) (?:mais )?cart(?:as?|inhas?)(?: (?:da steam|na steam|para cair|pra cair|para dropar|ainda|colecionave(?:l|is)))*|quantas cart(?:as|inhas) (?:da steam )?(?:ainda )?(?:faltam|falta)(?: cair| dropar)?(?: da steam| na steam)?) $"))
                return Slow(Lang.T("Perguntando à Steam…"), delegate { return Cards_(Drawer.Folder, a.Now, Fare.Read); });
            if (Regex.IsMatch(all, Ask_ + "(?:(?:que|quais|qual|tem|algum) (?:dos meus )?jogos? (?:que )?(?:ja )?(?:completos? )?(?:que )?(?:ganhou|ganharam|tem|recebeu|receberam) conquistas? novas?(?: na steam)?|(?:tem )?conquistas? novas? (?:nos|em) (?:meus )?jogos(?: completos)?) $"))
                return Slow(Lang.T("Lendo as contas deste computador."), delegate { return News_(Stash.All(Drawer.Folder, Library.SteamFolder(), Depot.Accounts(), Named_(), a.Now)); });
            return null;
        }
        static Dictionary<string, string> Named_() { Dictionary<string, string> l = new Dictionary<string, string>(); string s = Library.SteamFolder(); if (s != null) foreach (KeyValuePair<string, string[]> n in Owned.Names(s)) l[n.Key] = Library.Clean(n.Value[0]); return l; }
        internal static string Cards_(string folder, DateTime now, Func<string, string> ask)
        {
            string me = Fare.Account; if (me == null) return (Fare.Ended ? Fare.Shut : Lang.T("Para contar as cartas, a Steam precisa saber quem é você.")) + Lang.T(" Em Downloads, abra Cartas, horas e mercado e entre na Steam."); Stash.Pile p = Stash.Kept(folder, me); try { if (p == null || p.Old(now)) p = Stash.Fresh(folder, me, ask, null, now) ?? p; } catch (SteamNo e) { if (p == null) return e.Message; } if (p == null) return Fare.Mute;
            List<Crest> l = p.Giving; if (l.Count == 0) return Lang.T("Nenhum jogo seu tem carta para cair agora."); int n = 0; foreach (Crest b in l) n += b.Left; List<string> say = new List<string>(); foreach (Crest b in l) if (say.Count < 6) say.Add(b.Name + ", " + b.Left); return (n == 1 ? Lang.T("Falta cair 1 carta: ") : Lang.T("Faltam cair ") + n + Lang.T(" cartas: ")) + string.Join("; ", say.ToArray()) + (l.Count > say.Count ? Lang.T(" e mais ") + Of_(l.Count - say.Count) : "") + ".";
        }
        static string Of_(int n) { return n + " " + (n == 1 ? Lang.T("jogo") : Lang.T("jogos")); }
        internal static string News_(List<Stash.Seat> l) { if (l == null) return Lang.T("Não consegui ler as contas da Steam deste computador."); List<string> say = new List<string>(); foreach (Stash.Seat s in l) foreach (Stash.News n in s.Fresh) say.Add(n.Name + ", " + n.Got + Lang.T(" de ") + n.All + (l.Count > 1 ? " (" + s.Name + ")" : "")); return say.Count == 0 ? Lang.T("Nenhum jogo que você já completou ganhou conquista nova, desde que comecei a acompanhar.") : Lang.T("Ganharam conquista nova: ") + string.Join("; ", say.ToArray()) + "."; }
    }

    /// Downloads, the other side of Steam: cards, market and every account in one place. It takes the place of the downloads and gives it back.
    sealed partial class Ui
    {
        bool steamOpen; string steamPart = "cards", shownSteam, steamNote, steamBusy, pileNote; System.Windows.Threading.DispatcherTimer steamLater; Stash.Pile pile; List<Stash.Seat> steamSeats; bool seatsLost, seatsAsked; Vestry gate; bool everyCard;
        string SteamMe_ { get { return example ? staged_ == "semconta" || staged_ == "conta" ? null : "76561197960265729" : Fare.Account; } }
        string SteamName_ { get { string me = SteamMe_; if (me == null) return null; if (example) return "Ana"; string[] w = Depot.Accounts().Find(delegate(string[] x) { return x[2] == me; }); string said; return w != null ? w[0] : seatSaid.TryGetValue(me, out said) ? said : SteamWho.Some_; } }
        /// The line of the page Downloads that opens it.
        Border SteamDoor_()
        {
            if (!example && Library.SteamFolder() == null) return null; Border b = Exits_(Lang.T("Mais da Steam"), 1, Exit_("\uE8EC", Lang.T("Cartas, horas e mercado"), Lang.T("Quais jogos ainda dão carta, conquistas novas, inventário e todas as contas deste computador."), delegate { OpenSteam_(null); })); return b;
        }
        internal void OpenSteam_(string part) { steamOpen = true; if (!example) Vestry.Sweep(); if (part != null) steamPart = part; shownSteam = null; steamNote = null; if (page != "loads") Page("loads"); else { Loads_(); Get<ScrollViewer>("LoadsPage").ScrollToTop(); } }
        void ShutSteam_() { steamOpen = false; shownLoads = null; Loads_(); }
        /// Work about Steam, away from the window and one at a time. What went wrong is said on the page.
        void SteamDo_(string what, Func<string> work)
        {
            if (example || steamBusy != null) return; steamBusy = what; steamNote = null; Behind_(delegate { string say; try { say = work(); } catch (SteamNo e) { say = e.Message; SteamWait_(e); } Window.Dispatcher.BeginInvoke(new Action(delegate { steamBusy = null; steamNote = say; if (page == "loads" && steamOpen) Steam_(); })); }, delegate(string say) { steamBusy = null; steamNote = say; if (page == "loads" && steamOpen) Steam_(); }); Steam_();
        }
        /// She asked to wait: when the time comes the page asks again by itself, and nobody has to keep trying.
        void SteamWait_(SteamNo e)
        {
            if (e.Kind != "wait") return; DateTime until = Fare.Rest; if (until <= DateTime.Now) return; Window.Dispatcher.BeginInvoke(new Action(delegate { if (steamLater == null) { steamLater = new System.Windows.Threading.DispatcherTimer(); steamLater.Tick += delegate { steamLater.Stop(); if (steamBusy != null) return; steamNote = pileNote = lootNote = null; shownSteam = null; if (page == "loads" && steamOpen) Steam_(); }; } steamLater.Stop(); TimeSpan left = until - DateTime.Now + TimeSpan.FromSeconds(5); if (left.TotalDays < 2) { steamLater.Interval = left > TimeSpan.Zero ? left : TimeSpan.FromSeconds(1); steamLater.Start(); } }));
        }
        /// One reading, and why it did not come. Whatever goes wrong is said: an error that nobody writes down would make the page ask again for ever.
        internal static T Tried_<T>(Func<T> work, out string why, out SteamNo no) where T : class { why = null; no = null; try { return work(); } catch (SteamNo e) { no = e; why = e.Message; } catch (Exception e) { Fare.Fault(e.GetType().Name, 0, ""); why = Broke_(e); } return null; }
        void SteamIn_()
        {
            if (example || gate != null) return; gate = new Vestry(Window, delegate(string say) { gate = null; steamNote = say; pile = null; pileNote = null; shownSteam = null; SteamAgain_(); Steam_(); }); string bad; try { bad = gate.Begin(); } catch (Exception e) { bad = Broke_(e); try { gate.Close(); } catch (InvalidOperationException) { } } if (bad != null) { gate = null; steamNote = bad; Steam_(); }
        }
        /// What each cause of this page forgets when another account comes in.
        void SteamAgain_() { MarketAgain_(); }
        partial void MarketAgain_(); partial void MarketPart_(StackPanel to, ref bool drawn); partial void IdlePart_(StackPanel to, Crest b, ref FrameworkElement side); partial void IdleTop_(StackPanel to); partial void SteamKey_(StringBuilder key);
        void Steam_()
        {
            StackPanel to = Get<StackPanel>("LoadsPart"); if (example && pile == null && steamSeats == null && staged_ != "lendo" && staged_ != "falha") SampleSteam_(); StringBuilder key = new StringBuilder(steamPart + "|" + steamNote + "|" + pileNote + "|" + SteamName_ + "|" + steamBusy + "|" + SteamMe_ + "|" + everyCard + (pile == null ? "" : pile.Time) + (steamSeats == null) + seatsLost + staged_); SteamKey_(key); if (key.ToString() == shownSteam) return; shownSteam = key.ToString();
            Say("LoadsTitle", steamPart == "market" ? Lang.T("Mercado da Steam") : steamPart == "people" ? PlayerDraft_ ? Lang.T("Conquistas") : Lang.T("Contas da Steam") : Lang.T("Cartas da Steam")); Say("LoadsText", SteamName_ != null ? Lang.T("Na conta ") + SteamName_ + "." : steamPart == "market" ? Lang.T("Quanto dá para receber vendendo o que repete.") : Lang.T("Cartas, horas e mercado da Steam.")); Again_(to, delegate
            {
                to.Children.Clear(); shownLoads = null; WrapPanel row = new WrapPanel(); Button back = Chip(Lang.T("Voltar aos downloads"), delegate { ShutSteam_(); }); back.Tag = "steam-back"; if (!PlayerDraft_) row.Children.Add(back); foreach (string[] p in new string[][] { new string[] { "cards", Lang.T("Cartas e horas") }, new string[] { "market", Lang.T("Mercado da Steam") }, new string[] { "people", Lang.T("Contas") } }) { string id = p[0]; if (PlayerDraft_ && (id == "people" || steamPart == "people")) continue; /* in the drawing of the profile the achievements are a part of their own */ Button b = Chip(p[1], delegate { steamPart = id; steamNote = null; Steam_(); }); b.Tag = "steam-" + id; if (id == steamPart) { b.FontWeight = FontWeights.SemiBold; b.SetResourceReference(Control.BackgroundProperty, "Picked"); AutomationProperties.SetItemStatus(b, Lang.T("Selecionada")); } row.Children.Add(b); } if (SteamMe_ != null && !(PlayerDraft_ && steamPart == "people")) row.Children.Add(Chip(Lang.T("Sair da Steam"), delegate { pileNote = null; SteamDo_("out", delegate { pile = null; return Fare.Leave() ? Lang.T("Saí da Steam e apaguei a entrada deste computador.") : Lang.T("Não consegui apagar a entrada. Tente de novo."); }); })); to.Children.Add(row);
                if (steamNote != null) { TextBlock t = Small(steamNote); t.FontSize = 14; AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); Border b = Slab_(t); b.Padding = new Thickness(22, 13, 22, 14); Put_(to, b); } if (steamPart == "people") People_(to); else if (steamPart == "market") { bool drawn = false; MarketPart_(to, ref drawn); if (!drawn) SteamDoorIn_(to); } else Cards_(to);
            });
        }
        /// Before anybody signs in: what it is for, and what stays where.
        bool SteamDoorIn_(StackPanel to)
        {
            if (SteamMe_ != null) return false; bool over = !example && Fare.Ended; StackPanel what = new StackPanel(); what.Children.Add(Top_(Lang.T("O que fica onde"), null)); foreach (string[] f in new string[][] { new string[] { Lang.T("Senha e código"), Lang.T("Só na página da Steam. O Box Box não vê nem pede.") }, new string[] { Lang.T("A sua entrada"), Lang.T("Fica neste computador, em um arquivo que só o seu Windows abre.") }, new string[] { Lang.T("O seu navegador"), Lang.T("Não é aberto nem lido.") } }) { TextBlock t = Label_(f[0], 14.5); t.Margin = new Thickness(0, 14, 0, 1); what.Children.Add(t); what.Children.Add(Small(f[1])); }
            Put_(to, Beside_(new double[] { 1.6, 1 }, State_("\uE72E", over ? Lang.T("A entrada na Steam venceu") : Lang.T("Entre na Steam"), over ? Lang.T("Isso acontece depois de um tempo parado ou quando você sai de todos os aparelhos. Entre de novo na página dela.") : Lang.T("A Steam só mostra as cartas que faltam e o seu inventário para quem entrou. Abro a página dela, e você entra com a senha ou com o código QR."), Strong_(Lang.T("Abrir a página da Steam"), SteamIn_)), Slab_(what))); return true;
        }
        void Cards_(StackPanel to)
        {
            IdleTop_(to); if (SteamDoorIn_(to)) return; string me = SteamMe_; if (!example && pile != null && pile.Account != me) pile = null; /* counted for another account */ if (pile == null && !example) pile = Stash.Kept(Folder, me); bool asking = steamBusy == "cards"; Action ask = delegate { string folder = Folder; pileNote = null; SteamDo_("cards", delegate { string why; SteamNo no; Stash.Pile p = Tried_(delegate { return Stash.Fresh(folder, me, Fare.Read, null, DateTime.Now); }, out why, out no); if (p != null) pile = p; pileNote = why; if (no != null) SteamWait_(no); return p == null || why == null ? null : why; }); };
            if (pile == null) { if (asking || example && staged_ == "lendo" || !example && steamBusy == null && pileNote == null) { Border g = Ghost_(214, .16, .22, .9, .9); Put_(to, g); TextBlock t = Small(Lang.T("Lendo as suas insígnias na Steam. Quem tem muitas espera mais: pergunto uma página por vez.")); t.Margin = new Thickness(4, 12, 0, 0); to.Children.Add(t); if (!asking && !example && steamBusy == null) Window.Dispatcher.BeginInvoke(ask); } else Put_(to, State_("\uE783", Lang.T("Não consegui contar as cartas"), example ? Fare.Mute : pileNote ?? Lang.T("Ainda não perguntei à Steam."), Strong_(Lang.T("Tentar de novo"), ask))); return; }
            List<Crest> l = pile.Giving; int left = 0; foreach (Crest b in l) left += b.Left; StackPanel s = new StackPanel(); Button again = asking ? null : Act(Lang.T("Contar de novo"), ask); s.Children.Add(Top_(Lang.T("Cartas para cair"), again == null ? (FrameworkElement)Small(Lang.T("Contando")) : again)); DockPanel head = new DockPanel(); head.Margin = new Thickness(0, 6, 0, 6); TextBlock big = Figure_(left.ToString(), 52); big.Margin = new Thickness(-2, 0, 16, 0); head.Children.Add(big); TextBlock told = Small((l.Count == 0 ? Lang.T("Nenhum jogo seu tem carta para cair agora.") : left == 1 ? Lang.T("carta, em 1 jogo.") : Lang.T("cartas, em ") + Count(l.Count, "jogo", "jogos") + ".") + " " + Lang.T("Contado ") + Clock.When(Store.Time(pile.Time), Moment_) + "."); told.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(told); s.Children.Add(head); if (pileNote != null && !asking) { TextBlock no_ = Small(Lang.T("Não consegui contar de novo: ") + pileNote); no_.TextWrapping = TextWrapping.Wrap; no_.Margin = new Thickness(0, 0, 0, 8); AutomationProperties.SetLiveSetting(no_, AutomationLiveSetting.Polite); s.Children.Add(no_); }
            if (l.Count == 0) s.Children.Add(Nothing("\uE8EC", Lang.T("Todas já caíram"), Lang.T("Um jogo novo com cartas aparece aqui na próxima contagem."))); int show = everyCard || l.Count <= 10 ? l.Count : 10; for (int i = 0; i < show; i++)
            {
                Crest b = l[i]; if (i > 0) s.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); FrameworkElement side = null; IdlePart_(to, b, ref side); if (side != null) { side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(side, Dock.Right); d.Children.Add(side); } TextBlock n = Large_(b.Left.ToString(), 20); n.MinWidth = 30; n.TextAlignment = TextAlignment.Right; n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(n, Dock.Right); d.Children.Add(n); FrameworkElement cube = Cube_(b.Name, b.App, 40); cube.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(cube); StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; TextBlock name = Label_(b.Name, 14); name.ToolTip = b.Name; p.Children.Add(name); p.Children.Add(Brief_((b.Hours > 0 ? b.Hours.ToString("0.#", Lang.Culture) + Lang.T(" h de jogo") : Lang.T("Nunca aberto")) + (b.Of > 0 ? ", " + b.Have + Lang.T(" de ") + b.Of + Lang.T(" cartas do conjunto") : ""))); d.Children.Add(p); s.Children.Add(d);
            } if (l.Count > 10) { Button more = Chip(everyCard ? Lang.T("Mostrar menos") : Lang.T("Ver os ") + l.Count, delegate { everyCard = !everyCard; Steam_(); }); more.Tag = "every-card"; more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 12, 0, 0); s.Children.Add(more); } Put_(to, Slab_(s));
            List<Crest> ready = pile.List.FindAll(delegate(Crest b) { return b.Ready; }); StackPanel r = new StackPanel(); r.Children.Add(Top_(Lang.T("Conjuntos prontos"), ready.Count == 0 ? null : Small(ready.Count.ToString()))); if (ready.Count == 0) r.Children.Add(Nothing("\uE734", Lang.T("Nenhum conjunto completo"), Lang.T("Quando você tiver todas as cartas de um jogo, a insígnia dele aparece aqui."))); foreach (Crest x in ready) { Crest b = x; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 0); FrameworkElement side = ReadySide_(b); side.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(side, Dock.Right); d.Children.Add(side); TextBlock n = Label_(b.Name + (b.Foil ? Lang.T(", brilhantes") : ""), 14); n.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(n); r.Children.Add(d); } Put_(to, Slab_(r));
        }
        void ReadSeats_()
        {
            if (example || seatsAsked) return; seatsAsked = true; string folder = Folder; Dictionary<string, string> names = new Dictionary<string, string>(); foreach (Owned.Title t in titles) if (t.App != null) names[t.App] = t.Name; Behind_(delegate { List<Stash.Seat> l = Stash.All(folder, Library.SteamFolder(), Depot.Accounts(), names, DateTime.Now); Window.Dispatcher.BeginInvoke(new Action(delegate { steamSeats = l; seatsLost = l == null; if (page == "loads" && steamOpen) Steam_(); })); }, delegate(string say) { seatsLost = true; steamNote = say; if (page == "loads" && steamOpen) Steam_(); });
        }
        void People_(StackPanel to)
        {
            ReadSeats_(); if (steamSeats == null) { if (seatsLost || example && staged_ == "falha") Put_(to, State_("\uE783", Lang.T("Não consegui ler as contas"), Lang.T("Os arquivos da Steam neste computador não abriram agora."), Strong_(Lang.T("Tentar de novo"), delegate { seatsAsked = seatsLost = false; ReadSeats_(); Steam_(); }))); else { Put_(to, Ghost_(200, .2, .3, .8)); Put_(to, Ghost_(200, .2, .3, .8)); } return; }
            if (steamSeats.Count == 0) { Put_(to, State_("\uE716", Lang.T("Nenhuma conta da Steam aqui"), Lang.T("Entre uma vez na Steam neste computador, e a conta aparece aqui."), Enter_())); return; } foreach (Stash.Seat s in steamSeats) Put_(to, Person_(s));
        }
        Border Person_(Stash.Seat x)
        {
            StackPanel s = new StackPanel(); DockPanel top = new DockPanel(); FrameworkElement f = SeatFace_(x.Name, x.Id, 44); f.Margin = new Thickness(0, 0, 14, 0); top.Children.Add(f); StackPanel who = new StackPanel(); who.VerticalAlignment = VerticalAlignment.Center; who.Children.Add(Large_(x.Name, 20)); who.Children.Add(Small(Count(x.Games, "jogo", "jogos") + ", " + (x.Minutes / 60).ToString("#,##0", Lang.Culture) + Lang.T(" h, ") + Count(x.Won, "conquista", "conquistas") + ", " + Count(x.Done, "jogo completo", "jogos completos"))); top.Children.Add(who); s.Children.Add(top); if (x.Bare != null) { ((TextBlock)who.Children[1]).Text = x.Bare; return Slab_(s); }
            UniformGrid g = new UniformGrid(); g.Rows = 1; g.Margin = new Thickness(0, 16, 0, 0); int most = 1; foreach (Stash.Month m in x.Months) most = Math.Max(most, m.Won); foreach (Stash.Month m in x.Months) { StackPanel c = new StackPanel(); c.Margin = new Thickness(0, 0, 14, 0); c.Children.Add(Small(Talk.Upper(m.Name))); c.Children.Add(Large_(m.Won.ToString(), 24)); Meter bar = new Meter(); bar.Height = 6; bar.Margin = new Thickness(0, 5, 0, 6); bar.Set(m.Won / (double)most, "Text"); AutomationProperties.SetName(bar, m.Name + ", " + Count(m.Won, "conquista", "conquistas")); c.Children.Add(bar); c.Children.Add(Brief_(m.Minutes < 0 ? Lang.T("Horas sem registro") : m.Minutes == 0 ? Lang.T("Sem jogar") : Long(m.Minutes * 60))); g.Children.Add(c); } s.Children.Add(g);
            DateTime since = Store.Time(x.Since); TextBlock note = Small(Lang.T("O número é o de conquistas do mês. A Steam só guarda a soma das horas, então conto as de cada mês desde ") + since.ToString(Lang.F("d 'de' MMMM"), Lang.Culture) + "."); note.Margin = new Thickness(0, 12, 0, 0); s.Children.Add(note);
            foreach (Stash.News n in x.Fresh) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 0); d.Children.Add(Symbol("\uE734", "Text")); TextBlock t = new TextBlock(); t.TextWrapping = TextWrapping.Wrap; t.Text = n.Name + Lang.T(" ganhou conquista nova: você tem ") + n.Got + Lang.T(" de ") + n.All + "."; d.Children.Add(t); s.Children.Add(d); } return Slab_(s);
        }
        partial void SampleMarket_();
        void SampleSteam_()
        {
            Only(); pile = new Stash.Pile { Account = "1", Time = Store.Stamp(Moment_.AddMinutes(-25)) }; if (staged_ != "vazio") foreach (object[] v in new object[][] { new object[] { "9999991", "Lua Torta", 4, 2, 8, 6.5, false }, new object[] { "9999992", "Mar de Vidro", 3, 0, 6, 0.0, false }, new object[] { "9999993", "Trem das Onze", 1, 5, 7, 2.1, false }, new object[] { "9999994", "Relojoeiro", 0, 9, 9, 31.0, true } }) pile.List.Add(new Crest { App = (string)v[0], Name = (string)v[1], Left = (int)v[2], Have = (int)v[3], Of = (int)v[4], Hours = (double)v[5], Ready = (bool)v[6] });
            steamSeats = new List<Stash.Seat>(); if (staged_ != "vazio") foreach (string n in new string[] { "Ana", "Leo" }) { bool a = n == "Ana"; Stash.Seat s = new Stash.Seat { Id = n, Name = n, Games = a ? 148 : 36, Minutes = a ? 128400 : 21600, Won = a ? 1204 : 310, Done = a ? 9 : 2, Since = "2026-11-02 10:00:00" }; int[] won = a ? new int[] { 12, 31, 8, 22, 40, 17 } : new int[] { 3, 0, 9, 4, 11, 2 }, min = a ? new int[] { -1, -1, -1, -1, 2520, 1810 } : new int[] { -1, -1, -1, -1, 640, 0 }; for (int i = 0; i < 6; i++) s.Months.Add(new Stash.Month { Name = new DateTime(2026, 7 + i, 1).ToString("MMM", Lang.Culture).TrimEnd('.'), Won = won[i], Minutes = min[i] }); if (a) s.Fresh.Add(new Stash.News { App = "9999994", Name = "Relojoeiro", Got = 30, All = 34 }); steamSeats.Add(s); } SampleMarket_();
        }
        /// The pictures: "steam" opens this side of the page, and another word says which part.
        internal void SteamShot_(List<string> w) { if (!w.Contains("steam")) return; steamOpen = true; steamPart = w.Contains("mercado") ? "market" : w.Contains("contas") ? "people" : "cards"; }
    }
}
