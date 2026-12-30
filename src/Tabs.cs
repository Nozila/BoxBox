using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace BoxBox
{
    /// The window, the way around it: a tab for each part in use, the pages of the chosen one under it, and the pages that only
    /// exist because of them: the day, the agent and the parts themselves.
    sealed partial class Ui
    {
        readonly Dictionary<string, string> stayed = new Dictionary<string, string>(); string tabsFor, dayReply, dayAsked, routinesFor; List<Routine> routines = new List<Routine>(); DateTime routinesAt = DateTime.MinValue; readonly List<Action> agentShow = new List<Action>(), areaShow = new List<Action>();
        /// Put together again only when a part is turned on or off, or when the keyboard turns out not to be there.
        void Tabs_()
        {
            string now = (config.Areas == null ? "*" : string.Join(",", config.Areas.ToArray())) + plainBoard; if (now == tabsFor) return; tabsFor = now; Words_();
            bool play = config.Has("games"), pc = config.Has("pc"); Get<FrameworkElement>("TraceBox").Visibility = If(play); Get<Button>("ToMemory").Visibility = If(pc); foreach (string n in new string[] { "LightHead", "LightCard", "DeskLight" }) Get<FrameworkElement>(n).Visibility = If(config.Has("keys")); Get<StackPanel>("LevelRow").Visibility = If(!plainBoard); Get<CheckBox>("Strip").IsEnabled = pc;
        }
        string TabOf(string p) { Area.Tab t = p == "settings" ? null : Area.Of(p, config, !plainBoard); return t == null ? "settings" : t.Id; }
        /// A page that belongs to a part left out leads to the first one that exists.
        string Known(string p) { if (p == "keys") { device = "keys"; p = "desk"; } return p == "settings" || Area.Of(p, config, !plainBoard) != null ? p : Area.First(config, !plainBoard); }
        /// Clicking a tab goes back to the page of it that was being used.
        /// The language, always written in itself, so that whoever got the wrong one can find the way back.
        void Tongue_()
        {
            ComboBox box = Get<ComboBox>("Tongue"); string[] ids = { "auto", "pt", "en" }; foreach (string x in new string[] { Lang.T("Automático, pelo Windows"), "Português", "English" }) box.Items.Add(new ComboBoxItem { Content = x }); box.SelectedIndex = Math.Max(0, Array.IndexOf(ids, config.Language ?? "pt")); string was = Lang.Now; Button again = Get<Button>("Reopen");
            box.SelectionChanged += delegate { if (loading || box.SelectedIndex < 0) return; config.Language = ids[box.SelectedIndex]; Changed(false); again.Visibility = If((config.Language == "auto" ? Lang.Windows : config.Language) != was); };
            again.Click += delegate { if (Handover.Game(Folder)) { Fail_(Handover.Busy); return; } again.IsEnabled = false; try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--reopen") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { again.IsEnabled = true; Fail_(Lang.T("O Windows não deixou reabrir o Box Box.")); } };
        }
        void Go(string tab) { if (tab == "settings") { Page("settings"); return; } List<string[]> l = Area.Open(Array.Find(Area.Tabs, delegate(Area.Tab t) { return t.Id == tab; }), config, !plainBoard); string to; if (!stayed.TryGetValue(tab, out to) || !l.Exists(delegate(string[] p) { return p[0] == to; })) to = l[0][0]; Page(to); }
        List<string[]> Under(string tab)
        {
            if (tab != "settings") return Area.Open(Array.Find(Area.Tabs, delegate(Area.Tab t) { return t.Id == tab; }), config, !plainBoard); List<string[]> l = new List<string[]> { new string[] { "#general", Lang.T("Geral") } }; if (config.Has("agent")) l.Add(new string[] { "#agent", Lang.T("Agente") }); if (config.Has("agent") || config.Has("day")) { l.Add(new string[] { "#assist", Lang.T("Voz e IA") }); l.Add(new string[] { "#links", Lang.T("Conexões") }); } l.Add(new string[] { "#areas", Lang.T("Setores") }); return l;
        }
        static readonly Dictionary<string, string> WayGlyphs = new Dictionary<string, string> { { "talk", "\uE8BD" }, { "tasks", "\uE9D5" }, { "mind", "\uE8F1" }, { "trial", "\uE768" }, { "now", "\uEC4A" }, { "alerts", "\uEA8F" }, { "games", "\uE8F1" }, { "loads", "\uE896" }, { "friends", "\uE716" }, { "free", "\uE8EC" }, { "bench", "\uE9D2" }, { "reels", "\uE8B9" }, { "hud", "\uE7F4" }, { "machine", "\uE945" }, { "controls", "\uE9E9" }, { "desk", "\uE765" }, { "advice", "\uEA80" }, { "memory", "\uE9D9" }, { "day", "\uE787" }, { "net", "\uE701" }, { "cams", "\uE714" }, { "#general", "\uE713" }, { "#agent", "\uE99A" }, { "#assist", "\uE720" }, { "#links", "\uE71B" }, { "#areas", "\uECA5" } };
        /// What each page has going on now, in a word: how many alerts are open, how far the download is.
        string Going_(string id)
        {
            if (id == "alerts") { int n = last.Game == null || last.Warns == null ? 0 : last.Warns.Count; foreach (Finding f in Pending(null)) if (!ledger.Quiet.Contains(Quoted(f))) n++; return n == 0 ? null : n.ToString(); } if (id == "loads" && loads != null) { Loads.Load x = loads.Find(delegate(Loads.Load o) { return o.State == "down"; }); return x == null || x.Total <= 0 ? null : Math.Floor(x.Part * 100) + "%"; } if (id == "bench" && last.Test == 2) return last.TestLeft + " s"; return null;
        }
        /// A dot on the word of a part where something is waiting for the person.
        void Marks_()
        {
            List<string[]> all = All_(); foreach (Button b in ways_) { string tab = (string)b.Tag; if (tab == "mine") continue; List<string> l = new List<string>(); foreach (string[] p in all) if (p[2] == tab) { string say = Going_(p[0]); if (say != null) l.Add(p[1] + ": " + say); } ((StackPanel)b.Content).Children[1].Visibility = If(l.Count > 0); string told_ = l.Count == 0 ? null : string.Join("\n", l.ToArray()); if ((b.ToolTip as string) != told_) b.ToolTip = told_; }
        }
        void Part(string p)
        {
            string was_ = part; if (!Under("settings").Exists(delegate(string[] x) { return x[0] == "#" + p; })) p = "general"; part = p; Say("SettingTitle", Under("settings").Find(delegate(string[] x) { return x[0] == "#" + p; })[1]);
            Say("SettingAbout", p == "agent" ? Lang.T("Como me chamar, o que eu faço com o seu sim e onde eu nunca toco.") : p == "assist" ? Lang.T("Quem pensa, como responde e como ouve você.") : p == "links" ? Lang.T("O celular, a casa e os programas que falam com o Box Box.") : p == "areas" ? Lang.T("As partes que você usa. O que fica desligado some do menu.") : Lang.T("Como eu abro e o que eu guardo.")); foreach (string[] x in new string[][] { new string[] { "GeneralPart", "general" }, new string[] { "AgentPart", "agent" }, new string[] { "AssistPart", "assist" }, new string[] { "LinksPart", "links" }, new string[] { "AreasPart", "areas" } }) Get<StackPanel>(x[0]).Visibility = If(x[1] == p); if (p == "assist" || p == "links") ShowAssist(); else ShowParts(); if (page != "settings") return; Refresh_(); if (part != was_) { List<string[]> l = Under("settings"); Glide.Enter(Get<ScrollViewer>("SettingsPage"), Math.Sign(l.FindIndex(delegate(string[] x) { return x[0] == "#" + part; }) - l.FindIndex(delegate(string[] x) { return x[0] == "#" + was_; }))); }
        }
        void ShowParts() { if (page == "settings" && part == "general") { RenewFill(); Tucks_(); } if (page != "settings" || part != "agent" && part != "areas") return; bool was = loading; loading = true; try { foreach (Action a in part == "agent" ? agentShow : areaShow) a(); } finally { loading = was; } Tucks_(); if (part == "agent") Window.Dispatcher.BeginInvoke(agentEven, System.Windows.Threading.DispatcherPriority.Loaded); }
        Action agentEven = delegate { };
        void WireTabs()
        {
            WireCapsule();
            TextBox box = Get<TextBox>("DayAsk"); TextBlock hint = Get<TextBlock>("DayHint"); Button add = Get<Button>("DaySend"); Action look = delegate { hint.Visibility = If(box.Text == ""); add.IsEnabled = box.Text.Trim() != ""; }, send = delegate { string t = box.Text.Trim(); if (t == "" || pending != null) return; box.Text = ""; dayAsked = t; dayReply = null; AskFor(t); }; box.TextChanged += delegate { look(); }; look(); box.MaxLength = 2000; box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; send(); } }; add.Click += delegate { send(); }; Get<Grid>("DayColumns").SizeChanged += delegate { shownTalk = null; }; Get<Grid>("TalkPage").SizeChanged += delegate { if (homely == true) shownTalk = null; };
            Folds.Teach(Calls); Get<Grid>("MachineEven").SizeChanged += delegate { MachineEven_(); }; Finish_(Get<ScrollViewer>("MachinePage")); Finish_(Get<StackPanel>("MemFalls")); Finish_(Get<StackPanel>("GeneralPart")); WireGeneral_(); AgentPage(); AreasPage(); WireTasks(); WireMindFine_(); Get<Button>("TourAgain").Click += delegate { Tour(0); }; Tongue_(); WireCoffee();
        }

        void WireGeneral_()
        {
            StackPanel to = Rack_(Get<StackPanel>("GeneralFine"), Lang.T("De vez em quando"), null); Tuck_(to, "kept", "\uE8B7", Lang.T("Onde ficam os seus dados, e quando o Box Box usa a internet."), delegate { return Lang.T("Só neste computador"); }, Loose_("KeptBody")); Tuck_(to, "about", "\uE946", Lang.T("A volta de um minuto pelo programa, e como apoiar."), null, Loose_("AboutBody")); Tuck_(to, "dyes", "\uE790", Lang.T("Nas telas, sobre o jogo e na faixa do pneu."), null, Meanings_());
        }

        // ---- the day
        /// What is still to come, the nearest first: appointments, what was asked to be reminded of and promises with a day. The same thing said twice counts once.
        internal static List<Event> Ahead_(DateTime now, int days, List<Event> events, List<Alarm> marks, List<Pact> open)
        {
            List<Event> l = new List<Event>(); DateTime end = now.Date.AddDays(days); Action<DateTime, string, int> put = delegate(DateTime t, string title, int minutes) { if (t < end && t.AddMinutes(Math.Max(1, minutes)) > now && !l.Exists(delegate(Event x) { return Store.Time(x.At).Date == t.Date && title.IndexOf(x.Title, StringComparison.OrdinalIgnoreCase) >= 0; })) l.Add(new Event { Title = title, At = Store.Stamp(t), Minutes = minutes }); };
            foreach (Event e in events) if (!string.IsNullOrEmpty(e.Title)) put(Store.Time(e.At), e.Title, e.Minutes); foreach (Alarm a in marks) put(Store.Time(a.At), !string.IsNullOrEmpty(a.Text) ? a.Text : a.Kind == "timer" ? "Timer" : Lang.T("Alarme"), 0); foreach (Pact p in open) { DateTime t = Store.Time(p.Due); if (t != DateTime.MinValue) put(t, p.What, t.TimeOfDay == TimeSpan.Zero ? 1440 : 0); }
            Predicate<Event> whole = delegate(Event e) { return e.Minutes >= 1440; }; l.Sort(delegate(Event a, Event b) { DateTime p = Store.Time(a.At), q = Store.Time(b.At); int c = p.Date.CompareTo(q.Date); if (c == 0) c = whole(a).CompareTo(whole(b)); /* something with an hour comes before what is for the whole day */ return c != 0 ? c : p.CompareTo(q); }); return l;
        }

        // ---- beside the conversation
        /// How to call him, and what he can and cannot do without an AI.
        void Call_(StackPanel s)
        {
            s.Children.Clear(); TextBlock t = Small((HasKey ? Lang.T("Peça uma tarefa e eu abro, clico e escrevo por você.") : Lang.T("Sem uma IA, eu faço pedidos diretos: abrir, pesquisar e clicar. Com ela, entendo tarefas inteiras.")) + Lang.T(" O seu mouse continua livre: mexa nele e aparece o botão Parar.")); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.Margin = new Thickness(0, 2, 0, 10); s.Children.Add(t); WrapPanel w = new WrapPanel(); w.Children.Add(Chip(Lang.T("Chamar agora"), delegate { if (!example) Reach.Call(Reach.Show, null, false); })); if (!HasKey) w.Children.Add(Chip(Lang.T("Escolher a IA"), delegate { Part("assist"); Page("settings"); })); s.Children.Add(w);
        }
        void Known_(StackPanel to, Routine x)
        {
            Routine r = x; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 3); foreach (Button b in new Button[] { Tiny("\uE74D", Lang.T("Esquecer: ") + r.Request, true, delegate { Forget(r.Request); }), Tiny("\uE768", Lang.T("Fazer: ") + r.Request, true, delegate { if (page == "mind") Page("talk"); AskFor(r.Request); }) }) { b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
            StackPanel n = new StackPanel(); n.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = Talk.Upper(r.Request); t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = r.Request; n.Children.Add(t); TextBlock m = Small((r.Steps.Count == 1 ? Lang.T("1 passo") : r.Steps.Count + Lang.T(" passos")) + (r.Taught ? Lang.T(", você ensinou") : "") + (r.Used > 0 ? r.Used == 1 ? Lang.T(", usada 1 vez") : Lang.T(", usada ") + r.Used + Lang.T(" vezes") : "")); n.Children.Add(m); d.Children.Add(n); to.Children.Add(d);
        }
        /// It watches the user do it once, in any program, and repeats afterwards.
        void Teach() { if (example) return; Reach.Call(Reach.Do, "aprende comigo", true); Window.WindowState = WindowState.Minimized; }
        string RoutineFile { get { return Path.Combine(Folder, Routine.Name); } }
        void Forget(string request) { if (example) routines.RemoveAll(delegate(Routine r) { return r.Request == request; }); else { if (Unread.Why(RoutineFile) != null) { Saved_(false); return; } /* never written over without being read */ using (Store.Held(RoutineFile)) { List<Routine> l = Routine.Load(RoutineFile); l.RemoveAll(delegate(Routine r) { return r.Request == request; }); Saved_(Routine.Save(RoutineFile, l)); } } Learned_(); shownTalk = null; TalkPage_(); ShowParts(); }
        /// Reads the routines again only when the file changed. True when they are different.
        bool Learned_()
        {
            if (!example) { DateTime at; try { at = File.Exists(RoutineFile) ? File.GetLastWriteTimeUtc(RoutineFile) : DateTime.MinValue; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } if (at == routinesAt) return false; routinesAt = at; routines = Routine.Load(RoutineFile); } routines.Sort(delegate(Routine a, Routine b) { return b.Used.CompareTo(a.Used); }); routinesFor = routines.Count + ":" + routinesAt.Ticks; return true;
        }

        static string Told_(string hour) { return hour == "00" ? "" : Clock.Hour(DateTime.ParseExact(hour, "HH:mm", System.Globalization.CultureInfo.InvariantCulture)) + " "; }
        // ---- settings: the agent
        void AgentPage()
        {
            StackPanel page_ = board = Get<StackPanel>("AgentPart"); rows = agentShow; after = delegate(bool all) { Changed(true); }; first = true; page_.Children.Add(CallCard_()); Pair_(page_); Grid even = (Grid)pair[0].Parent; StackPanel first_ = pair[0];
            Box(Lang.T("Durante a tarefa"), Switch(Lang.T("Mostrar o meu cursor"), Lang.T("Eu tenho um cursor só meu, que vai até cada botão ou campo, com um contorno em volta. O seu mouse continua livre."), delegate { return config.Agent.Halo; }, delegate(bool v) { config.Agent.Halo = v; }), Below_(Lang.T("Velocidade"), Line(Lang.T("Velocidade"), Lang.T("O tempo entre um clique e outro."), null), Steps_(new string[] { Lang.T("Devagar"), Lang.T("Normal"), Lang.T("Rápida") }, new string[] { Lang.T("Dá para acompanhar"), Lang.T("Meio-termo"), Lang.T("Menos espera") }, delegate { return config.Agent.Pace == 1 ? 0 : config.Agent.Pace == 2 ? 2 : 1; }, delegate(int v) { config.Agent.Pace = v == 0 ? 1 : v == 2 ? 2 : 0; })), Switch(Lang.T("Olhar uma imagem da janela"), "!" + Lang.T("Quando o programa não descreve o que tem na tela, e a cada passo enquanto eu guio você. A imagem dessa janela vai para a IA que você escolheu. Com a IA deste computador eu olho sempre, porque a imagem não sai daqui."), delegate { return config.Agent.Eyes; }, delegate(bool v) { config.Agent.Eyes = v; })); FrameworkElement two = boxed;
            Box(Lang.T("Onde eu nunca mexo"), Fence_()); FrameworkElement three = boxed; StackPanel fine = Rack_(first_, Lang.T("De vez em quando"), null);
            StackPanel known = new StackPanel(); known.Margin = new Thickness(0, 6, 0, 6); agentShow.Add(delegate { Learned_(); Glide.Clear(known); if (routines.Count == 0) { TextBlock none = Small(Lang.T("Quando um pedido dá certo com a inteligência artificial, eu guardo o caminho. Na próxima vez, repito sem ela, em segundos.")); none.Margin = new Thickness(0, 6, 0, 8); known.Children.Add(none); } foreach (Routine r in routines) { if (r != routines[0]) { Border line = Rule(); line.Margin = new Thickness(0, 6, 0, 6); known.Children.Add(line); } Known_(known, r); } }); Box(Lang.T("O que eu aprendi a fazer"), Line(Lang.T("Ensinar uma tarefa"), Lang.T("Faça uma vez, em qualquer programa, e eu repito quando você pedir. Eu anoto onde você clica e o que ficou escrito em cada campo. Não gravo teclas, imagens nem senhas."), Act(Lang.T("Ensinar"), Teach)), known); Tuck_(fine, "taught", "\uE7BE", Lang.T("Os caminhos que eu guardei, e como me mostrar um novo."), delegate { return routines.Count == 0 ? Lang.T("Nada ainda") : Count(routines.Count, Lang.T("tarefa"), Lang.T("tarefas")); });
            CheckBox buy = new CheckBox(), shell = new CheckBox(); AutomationProperties.SetName(buy, Lang.T("Comprar com a sua aprovação")); AutomationProperties.SetName(shell, Lang.T("Usar o terminal com a sua aprovação")); buy.Click += delegate { bool v = buy.IsChecked == true; Set(delegate(Habits h) { h.Buy = v; }); }; shell.Click += delegate { bool v = shell.IsChecked == true; Set(delegate(Habits h) { h.Shell = v; }); }; Button ran = Act(Lang.T("Ver"), delegate { if (!example && Term.Log != null && File.Exists(Term.Log)) Open(Term.Log); }); FrameworkElement log = Line(Lang.T("Comandos que já rodaram"), Lang.T("Cada um com a data e se deu certo."), ran); agentShow.Add(delegate { buy.IsChecked = S_.Buy; shell.IsChecked = S_.Shell; log.Visibility = If(example ? S_.Shell : Term.Log != null && File.Exists(Term.Log)); });
            Box(Lang.T("Só com o seu sim"), Line(Lang.T("Comprar"), "!" + Lang.T("Eu levo a compra até o fim e, antes do último botão, mostro o total e pergunto. Uso só o que já está salvo na loja. Desligado, eu paro antes e deixo o resto com você."), buy), Line(Lang.T("Usar o terminal"), "!" + Lang.T("Quando nada mais resolve, eu mostro o comando inteiro e rodo uma vez se você aceitar. Nunca como administrador."), shell), log); FrameworkElement four = boxed;
            StackPanel inside = new StackPanel(); inside.Margin = new Thickness(0, 6, 0, 6); agentShow.Add(delegate { Plays_(inside); }); TextBlock rules = Small(Lang.T("Eu gravo as teclas e o mouse só com o jogo na frente e só enquanto você ensina, e repito quando você pedir, por exemplo 10 vezes. Vale para jogo offline, com o seu acordo em cada jogo. Onde existe anti-cheat eu não repito nada, e qualquer tecla sua para tudo.")); rules.LineHeight = 19; rules.Margin = new Thickness(0, 12, 0, 12); Box(Lang.T("Dentro dos jogos"), rules, inside); Tuck_(fine, "plays", "\uE7FC", Lang.T("O que você ensinou em jogo offline, para eu repetir."), delegate { int n = plays == null ? 0 : plays.List.Count; return n == 0 ? Lang.T("Nada ainda") : Count(n, Lang.T("tarefa"), Lang.T("tarefas")); });
            // What he may do alone comes before the adjustments: it is what one comes here to be sure of.
            FrameworkElement[] main = { four, three, two, (Border)fine.Tag }; foreach (FrameworkElement e in main) e.Margin = new Thickness(0, 0, 0, 14); agentEven = delegate { Even_(even, main); }; even.SizeChanged += delegate { agentEven(); }; Pair_(null);
        }

        /// The keys that call him, drawn as they are on the keyboard: it is the only thing of this page one has to remember.
        Border CallCard_()
        {
            StackPanel all = new StackPanel(); DockPanel d = new DockPanel(); FrameworkElement change = Keys_(Lang.T("Atalho do agente"), delegate { return config.Agent.Key; }, delegate(int v) { config.Agent.Key = v; }, Lang.T("Trocar")); Button call = Act(Lang.T("Chamar agora"), delegate { if (!example) Reach.Call(Reach.Show, null, false); }); StackPanel side = Side(change, call); side.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(side, Dock.Right); d.Children.Add(side); Grid seat = new Grid(); seat.Width = 72; d.Children.Add(seat); StackPanel keys = new StackPanel(); keys.Orientation = Orientation.Horizontal; StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(keys); TextBlock t = Small(""); t.Margin = new Thickness(0, 8, 0, 0); w.Children.Add(t); d.Children.Add(w); d.Margin = new Thickness(0, 0, 0, 14); all.Children.Add(d); string drawn = null;
            agentShow.Add(delegate { string now = Hud.Say(config.Agent.Key); if (drawn == now + dark) return; drawn = now + dark; seat.Children.Clear(); Face f = Face_(54, Mood.Calm, 3, null); f.HorizontalAlignment = HorizontalAlignment.Left; seat.Children.Add(f); keys.Children.Clear(); if (config.Agent.Key == 0) keys.Children.Add(Label_(Lang.T("Sem atalho"), 20)); else foreach (string k in now.Split(new string[] { " + " }, StringSplitOptions.RemoveEmptyEntries)) keys.Children.Add(Cap_(k)); t.Text = config.Agent.Key == 0 ? Lang.T("Escolha as teclas para me chamar de qualquer programa.") : Lang.T("Me chama de qualquer programa. Durante uma tarefa, para tudo."); AutomationProperties.SetName(keys, now); });
            all.Children.Add(Rule()); all.Children.Add(Switch(Lang.T("Deixar sempre aberto"), Lang.T("A barra aparece no mesmo instante, e eu fico na memória mesmo parado."), delegate { return config.Agent.Ready; }, delegate(bool v) { config.Agent.Ready = v; })); Border b = Slab_(all); b.Padding = new Thickness(20, 17, 22, 5); return b;
        }
        /// One key, as it is on the keyboard.
        FrameworkElement Cap_(string name)
        {
            Border b = new Border(); b.Height = 38; b.MinWidth = 38; b.Padding = new Thickness(13, 0, 13, 3); b.CornerRadius = new CornerRadius(9); b.BorderThickness = new Thickness(1, 1, 1, 3); b.Margin = new Thickness(0, 0, 7, 0); b.SetResourceReference(Border.BackgroundProperty, "Chosen"); b.SetResourceReference(Border.BorderBrushProperty, "Track"); TextBlock t = new TextBlock(); t.Text = name; t.FontSize = 15; t.FontWeight = FontWeights.SemiBold; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; b.Child = t; return b;
        }
        /// What stays out of his reach: what comes closed and cannot be opened, and after it what the person closed.
        FrameworkElement Fence_()
        {
            StackPanel s = new StackPanel(); s.Margin = new Thickness(0, 9, 0, 11); Func<string, FrameworkElement> shut = delegate(string n) { Border b = (Border)Tag(n); b.Margin = new Thickness(0, 0, 6, 6); b.Padding = new Thickness(10, 3, 10, 4); return b; }; WrapPanel fixed_ = new WrapPanel(), own = new WrapPanel(); foreach (string n in new string[] { Lang.T("Senhas"), Lang.T("Cartões"), Lang.T("Documentos"), Lang.T("Bancos"), "Pix", Lang.T("Apostas"), Lang.T("Investimentos"), Lang.T("Telas de login"), Lang.T("Terminal"), Lang.T("Gerenciadores de senha"), Lang.T("Antivírus") }) fixed_.Children.Add(shut(n)); s.Children.Add(fixed_); TextBlock t = Small(Lang.T("Isso não tem como desligar. Em jogo, só faço o que você ensinar nele.")); t.Margin = new Thickness(0, 3, 0, 12); s.Children.Add(t); s.Children.Add(Rule());
            TextBlock mine = new TextBlock(); mine.Text = Lang.T("Outros programas e sites"); mine.Margin = new Thickness(0, 11, 0, 8); s.Children.Add(mine); s.Children.Add(own); TextBox box = new TextBox(); box.MaxLength = 60; AutomationProperties.SetName(box, Lang.T("Outros programas e sites")); Action add = delegate { bool any = false; foreach (string x in box.Text.Split(',')) { string n = x.Trim(); if (n.Length < 2 || config.Agent.Never.Count >= 60 || config.Agent.Never.Exists(delegate(string y) { return string.Equals(y, n, StringComparison.OrdinalIgnoreCase); })) continue; config.Agent.Never.Add(n); any = true; } box.Text = ""; if (any) Changed(true); ShowParts(); };
            box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; add(); } }; box.LostKeyboardFocus += delegate { if (box.Text.Trim() != "") add(); }; Button go = Act(Lang.T("Proibir"), add); go.Margin = new Thickness(8, 0, 0, 0); DockPanel d = new DockPanel(); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go); d.Children.Add(Hinted(box, "WhatsApp, gmail.com")); s.Children.Add(d); string shown = null;
            agentShow.Add(delegate { string now = string.Join("|", config.Agent.Never.ToArray()); if (now == shown) return; shown = now; own.Children.Clear(); own.Visibility = If(config.Agent.Never.Count > 0); foreach (string x in config.Agent.Never) { string n = x; Button b = Chip(n + "  \u00D7", delegate { config.Agent.Never.RemoveAll(delegate(string y) { return y == n; }); Changed(true); ShowParts(); }); b.ToolTip = Lang.T("Tirar da lista"); AutomationProperties.SetName(b, Lang.T("Tirar da lista: ") + n); own.Children.Add(b); } }); return s;
        }

        // ---- the anti-cheat of a game, said in its page. The folder is read away from the window: it can be on a slow disk.
        readonly Dictionary<string, string> guards = new Dictionary<string, string>();
        void Guarded(string key, GameInfo g)
        {
            string say; TextBlock t = Get<TextBlock>("GameGuard"); if (example) { say = key == "battlefield-6" ? Lang.T("Anti-cheat: EA Javelin. O Box Box só mede por fora.") : null; } else if (!guards.TryGetValue(key, out say)) { guards[key] = null; string exe = g.Path, name = g.Name; Behind_(delegate { Shield.Found f = Shield.Of(exe, name); if (f.Name == null) return; Window.Dispatcher.BeginInvoke(new Action(delegate { guards[key] = "Anti-cheat: " + f.Name + Lang.T(". O Box Box só mede por fora."); if (game == key) { t.Text = guards[key]; t.Visibility = Visibility.Visible; } })); }, delegate(string bad) { guards[key] = Lang.T("Não consegui ver se este jogo tem anti-cheat."); if (game == key) { t.Text = guards[key]; t.Visibility = Visibility.Visible; } }); }
            t.Text = say ?? ""; t.Visibility = If(say != null);
        }
        // ---- settings: what was taught inside games
        Plays plays; string PlayFile { get { return Path.Combine(Folder, Plays.Name); } }
        void Plays_(StackPanel to)
        {
            Glide.Clear(to); Plays m = plays = example ? plays ?? SamplePlays() : Plays.Read(Folder); if (m.List.Count == 0) { TextBlock none = Small(Lang.T("Nada ensinado ainda. No jogo, chame com ") + Hud.Say(config.Agent.Key) + Lang.T(" e escreva: aprende a farmar madeira. Faça uma vez e use o mesmo atalho para terminar.")); none.LineHeight = 19; none.Margin = new Thickness(0, 6, 0, 8); to.Children.Add(none); }
            foreach (Tape x in m.List) { Tape t = x; if (to.Children.Count > 0) { Border line = Rule(); line.Margin = new Thickness(0, 6, 0, 6); to.Children.Add(line); } DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 3); Button b = Tiny("\uE74D", Lang.T("Esquecer: ") + t.Name, true, delegate { if (example) m.List.Remove(t); else Plays.Edit(Folder, delegate(Plays y) { y.List.RemoveAll(delegate(Tape z) { return z.Name == t.Name && z.Key == t.Key; }); }); Plays_(to); }); b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); StackPanel n = new StackPanel(); TextBlock a = new TextBlock(); a.Text = Talk.Upper(t.Name); a.TextTrimming = TextTrimming.CharacterEllipsis; n.Children.Add(a); TextBlock s = Small(t.Game + ", " + Plays.Long(t.Ms) + (t.Used > 0 ? t.Used == 1 ? Lang.T(", usada 1 vez") : Lang.T(", usada ") + t.Used + Lang.T(" vezes") : "")); n.Children.Add(s); d.Children.Add(n); to.Children.Add(d); }
            if (m.Agreed.Count == 0) return; List<string> who = new List<string>(); foreach (string k in m.Agreed.Keys) who.Add(example ? "GTA VI" : Of(k).Name); Border rule = Rule(); rule.Margin = new Thickness(0, 8, 0, 6); to.Children.Add(rule); DockPanel p = new DockPanel(); p.Margin = new Thickness(0, 5, 0, 3); Button undo = Chip(Lang.T("Desfazer"), delegate { if (example) m.Agreed.Clear(); else Plays.Edit(Folder, delegate(Plays y) { y.Agreed.Clear(); }); Plays_(to); }); undo.VerticalAlignment = VerticalAlignment.Center; undo.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(undo, Dock.Right); p.Children.Add(undo); TextBlock deal = Small(Lang.T("Você concordou em usar só offline em ") + Talk.List(who) + "."); deal.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(deal); to.Children.Add(p);
        }
        static Plays SamplePlays() { Only(); Plays m = new Plays(); m.Agreed["gta-vi"] = "2026-12-24 20:00:00"; Tape t = new Tape(); t.Name = Lang.T("treinar no saco de pancada"); t.Key = "gta-vi"; t.Game = "GTA VI"; t.Used = 3; t.Beats = new List<Beat> { new Beat(0, Beat.Down, 0x12, 0), new Beat(42000, Beat.Up, 0x12, 0) }; m.List.Add(t); return m; }

        // ---- settings: the parts
        void AreasPage()
        {
            StackPanel page_ = board = Get<StackPanel>("AreasPart"), list = new StackPanel(); rows = areaShow; after = delegate { }; first = true; foreach (Area x in Area.All) { if (list.Children.Count > 0) list.Children.Add(Rule()); list.Children.Add(AreaRow_(x)); } TextBlock t = Small(Lang.T("Um setor desligado some da janela e para de rodar. O que já estava guardado continua aqui e volta quando você ligar.")); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 10, 0, 0); list.Children.Add(Rule()); list.Children.Add(t); Border all_ = Slab_(list); all_.Padding = new Thickness(20, 8, 22, 15); page_.Children.Add(all_); Pair_(page_); StackPanel right = pair[1];
            DataBox(); StackPanel fine = Rack_(right, Lang.T("De vez em quando"), null); Tuck_(fine, "share", "\uE72D", Lang.T("Passar para outra pessoa o que você ensinou, ou usar o que ela ensinou."), delegate { return routines.Count == 0 ? Lang.T("Nenhuma") : Count(routines.Count, Lang.T("tarefa"), Lang.T("tarefas")); });
            Button bye = Act(Lang.T("Desinstalar"), delegate { if (example) return; try { using (Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--uninstall") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a janela de desinstalar. Tente de novo.")); } }); Box(Lang.T("Remover"), Line(Lang.T("Remover"), "!" + Lang.T("Uma janela mostra o que sai e pergunta se você quer guardar seus dados."), bye)); Tuck_(fine, "leave", "\uE74D", Lang.T("Nada sai antes de você confirmar."), null); ((Border)fine.Tag).Margin = new Thickness(0); Pair_(null);
        }
        /// A part and the pages that come with it: a touch goes to each one, and turned off they are what leaves.
        FrameworkElement AreaRow_(Area x)
        {
            Area a = x; Grid g = new Grid(); g.Margin = new Thickness(0, 9, 0, 9); foreach (GridLength w in new GridLength[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), new GridLength(1.35, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); Grid mark = new Grid(); mark.Width = 58; g.Children.Add(mark); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.ToolTip = a.More; TextBlock n = Label_(a.Name, 16), say = Small(""); say.TextWrapping = TextWrapping.Wrap; say.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(n); s.Children.Add(say); Grid.SetColumn(s, 1); g.Children.Add(s); WrapPanel pages = new WrapPanel(); pages.Margin = new Thickness(18, 0, 0, -6); pages.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(pages, 2); g.Children.Add(pages); CheckBox c = new CheckBox(); c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(16, 0, 0, 0); AutomationProperties.SetName(c, a.Name); ToolTipService.SetShowOnDisabled(c, true); Grid.SetColumn(c, 3); g.Children.Add(c); c.Click += delegate { Turn(a.Id, c.IsChecked == true); }; string shown = null;
            areaShow.Add(delegate
            {
                bool on = config.Has(a.Id), only = on && config.Areas != null && config.Areas.Count <= 1, none = a.Id == "keys" && plainBoard; c.IsChecked = on; c.IsEnabled = !only; c.ToolTip = only ? Lang.T("Pelo menos um setor fica ligado.") : null; List<string[]> l = Area.Shown(a.Id, config, !plainBoard); string away = string.Join(", ", Area.Pages(a.Id, config, !plainBoard).ToArray()), now = on + "/" + none + "/" + dark + "/" + away + l.Count; if (now == shown) return; shown = now;
                n.SetResourceReference(TextBlock.ForegroundProperty, on ? "Text" : "SoftText"); say.Text = Tied(!on ? Lang.T("Desligado. Fora do menu: ") + (away == "" ? a.Name : away) + "." : none ? Lang.T("Não encontrei esse teclado neste computador.") : a.About + "."); Grid.SetColumnSpan(s, on && l.Count > 0 ? 1 : 2); mark.Children.Clear(); Border plate = Plate_(a.Glyph, on ? 42 : 30, on ? "Text" : "SoftText"); plate.HorizontalAlignment = HorizontalAlignment.Left; plate.VerticalAlignment = VerticalAlignment.Center; plate.Margin = new Thickness(on ? 0 : 6, 0, 0, 0); mark.Children.Add(plate); pages.Children.Clear(); pages.Visibility = If(on && l.Count > 0); foreach (string[] p in l) { string to = p[0]; Button b = Chip(p[1], delegate { Page(to); }); b.Margin = new Thickness(0, 0, 6, 6); b.Padding = new Thickness(11, 4, 11, 5); AutomationProperties.SetName(b, Lang.T("Abrir ") + p[1]); pages.Children.Add(b); }
            }); return g;
        }
        void Turn(string id, bool on)
        {
            List<string> l = new List<string>(); foreach (Area a in Area.All) if (a.Id == id ? on : config.Has(a.Id)) l.Add(a.Id); if (l.Count == 0) { ShowParts(); return; } config.Areas = l.Count == Area.All.Length ? null : l; Changed(true); Tabs_(); Page("settings"); ShowParts();
        }
        static List<Routine> SampleRoutines() { Only(); List<Routine> l = new List<Routine>(); foreach (string s in new string[] { Lang.T("abre o Gmail e procura nota fiscal"), Lang.T("coloca minha playlist de treino"), Lang.T("organiza os downloads por data") }) { Routine r = new Routine(); r.Request = s; r.Used = 9 - 3 * l.Count; r.Taught = l.Count == 1; for (int i = 0; i < 4 + l.Count; i++) r.Steps.Add(Lang.T("esperar 1")); l.Add(r); } return l; }
    }
}
