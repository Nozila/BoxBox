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
            bool play = config.Has("games"), pc = config.Has("pc"); foreach (string n in new string[] { "PlayRow", "ToMachine_", "NoticedHead", "NoticedBox" }) Get<FrameworkElement>(n).Visibility = If(n == "ToMachine_" ? pc : play); Get<Button>("ToMemory").Visibility = If(pc); foreach (string n in new string[] { "LightHead", "LightCard" }) Get<FrameworkElement>(n).Visibility = If(config.Has("keys") && !plainBoard); Get<CheckBox>("Strip").IsEnabled = pc;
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
            again.Click += delegate { again.IsEnabled = false; try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--reopen") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { again.IsEnabled = true; Fail_(Lang.T("O Windows não deixou reabrir o Box Box.")); } };
        }
        void Go(string tab) { if (tab == "settings") { Page("settings"); return; } List<string[]> l = Area.Open(Array.Find(Area.Tabs, delegate(Area.Tab t) { return t.Id == tab; }), config, !plainBoard); string to; if (!stayed.TryGetValue(tab, out to) || !l.Exists(delegate(string[] p) { return p[0] == to; })) to = l[0][0]; Page(to); }
        List<string[]> Under(string tab)
        {
            if (tab != "settings") return Area.Open(Array.Find(Area.Tabs, delegate(Area.Tab t) { return t.Id == tab; }), config, !plainBoard); List<string[]> l = new List<string[]> { new string[] { "#general", Lang.T("Geral") } }; if (config.Has("agent")) l.Add(new string[] { "#agent", Lang.T("Agente") }); if (config.Has("agent") || config.Has("day")) { l.Add(new string[] { "#assist", Lang.T("Voz e IA") }); l.Add(new string[] { "#links", Lang.T("Conexões") }); } l.Add(new string[] { "#areas", Lang.T("Setores") }); return l;
        }
        static readonly Dictionary<string, string> WayGlyphs = new Dictionary<string, string> { { "talk", "\uE8BD" }, { "tasks", "\uE9D5" }, { "mind", "\uE8F1" }, { "now", "\uEC4A" }, { "alerts", "\uEA8F" }, { "games", "\uE8F1" }, { "loads", "\uE896" }, { "friends", "\uE716" }, { "free", "\uE8EC" }, { "bench", "\uE9D2" }, { "reels", "\uE8B9" }, { "hud", "\uE7F4" }, { "machine", "\uE945" }, { "controls", "\uE9E9" }, { "desk", "\uE765" }, { "advice", "\uEA80" }, { "memory", "\uE9D9" }, { "day", "\uE787" }, { "net", "\uE701" }, { "cams", "\uE714" }, { "#general", "\uE713" }, { "#agent", "\uE99A" }, { "#assist", "\uE720" }, { "#links", "\uE71B" }, { "#areas", "\uECA5" } };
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
            Say("SettingAbout", p == "agent" ? Lang.T("Como chamar o agente, o que ele faz com o seu sim e onde nunca toca.") : p == "assist" ? Lang.T("Quem pensa, como responde e como ouve você.") : p == "links" ? Lang.T("O celular, a casa e os programas que falam com o Box Box.") : p == "areas" ? Lang.T("As partes que você usa. O que fica desligado some do menu.") : Lang.T("Como o Box Box abre, aparece e o que ele guarda.")); foreach (string[] x in new string[][] { new string[] { "GeneralPart", "general" }, new string[] { "AgentPart", "agent" }, new string[] { "AssistPart", "assist" }, new string[] { "LinksPart", "links" }, new string[] { "AreasPart", "areas" } }) Get<StackPanel>(x[0]).Visibility = If(x[1] == p); if (p == "assist" || p == "links") ShowAssist(); else ShowParts(); if (page != "settings") return; if (part != was_) { List<string[]> l = Under("settings"); Glide.Enter(Get<ScrollViewer>("SettingsPage"), Math.Sign(l.FindIndex(delegate(string[] x) { return x[0] == "#" + part; }) - l.FindIndex(delegate(string[] x) { return x[0] == "#" + was_; }))); }
        }
        void ShowParts() { if (page == "settings" && part == "general") { RenewFill(); Tucks_(); } if (page != "settings" || part != "agent" && part != "areas") return; bool was = loading; loading = true; try { foreach (Action a in part == "agent" ? agentShow : areaShow) a(); } finally { loading = was; } }
        void WireTabs()
        {
            WireCapsule();
            TextBox box = Get<TextBox>("DayAsk"); TextBlock hint = Get<TextBlock>("DayHint"); Button add = Get<Button>("DaySend"); Action look = delegate { hint.Visibility = If(box.Text == ""); add.IsEnabled = box.Text.Trim() != ""; }, send = delegate { string t = box.Text.Trim(); if (t == "" || pending != null) return; box.Text = ""; dayAsked = t; dayReply = null; AskFor(t); }; box.TextChanged += delegate { look(); }; look(); box.MaxLength = 2000; box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; send(); } }; add.Click += delegate { send(); }; foreach (string x in new string[] { Lang.T("Gastei 40 no mercado"), Lang.T("Põe café na lista"), Lang.T("Dentista segunda às 15h"), Lang.T("Me lembra de pausar em 40 minutos") }) { string t = x; Button b = Chip(t, delegate { box.Text = t; box.Focus(); box.CaretIndex = t.Length; }); b.ToolTip = Lang.T("Colocar no campo de texto"); Get<WrapPanel>("DayIdeas").Children.Add(b); } Get<Grid>("DayColumns").SizeChanged += delegate { shownTalk = null; };
            Folds.Teach(Calls); Get<Grid>("MachineEven").SizeChanged += delegate { MachineEven_(); }; Finish_(Get<ScrollViewer>("MachinePage")); Finish_(Get<StackPanel>("MemFalls")); Finish_(Get<StackPanel>("GeneralPart")); WireGeneral_(); AgentPage(); AreasPage(); WireTasks(); WireMindFine_(); Get<Button>("TourAgain").Click += delegate { Tour(0); }; Tongue_(); WireCoffee();
        }

        void WireGeneral_()
        {
            StackPanel to = Rack_(Get<StackPanel>("GeneralFine"), Lang.T("De vez em quando"), null); Tuck_(to, "looks", "\uE790", Lang.T("As cores e a forma do assistente, aqui e na barra de tarefas."), delegate { return config.Palette == Palette.All[0].Id && config.Shape == Form.All[0].Id ? Lang.T("Padrão") : Lang.T("Do seu jeito"); }, Loose_("LooksMore")); Tuck_(to, "kept", "\uE8B7", Lang.T("Onde ficam os seus dados, e quando o Box Box usa a internet."), delegate { return Lang.T("Só neste computador"); }, Loose_("KeptBody")); Tuck_(to, "about", "\uE946", Lang.T("A volta de um minuto pelo programa, e como apoiar."), null, Loose_("AboutBody"));
        }

        // ---- the day
        /// What is still to come, the nearest first: appointments, what was asked to be reminded of and promises with a day. The same thing said twice counts once.
        internal static List<Event> Ahead_(DateTime now, int days, List<Event> events, List<Alarm> marks, List<Pact> open)
        {
            List<Event> l = new List<Event>(); DateTime end = now.Date.AddDays(days); Action<DateTime, string, int> put = delegate(DateTime t, string title, int minutes) { if (t < end && t.AddMinutes(Math.Max(1, minutes)) > now && !l.Exists(delegate(Event x) { return Store.Time(x.At).Date == t.Date && title.IndexOf(x.Title, StringComparison.OrdinalIgnoreCase) >= 0; })) l.Add(new Event { Title = title, At = Store.Stamp(t), Minutes = minutes }); };
            foreach (Event e in events) if (!string.IsNullOrEmpty(e.Title)) put(Store.Time(e.At), e.Title, e.Minutes); foreach (Alarm a in marks) put(Store.Time(a.At), !string.IsNullOrEmpty(a.Text) ? a.Text : a.Kind == "timer" ? "Timer" : Lang.T("Alarme"), 0); foreach (Pact p in open) { DateTime t = Store.Time(p.Due); if (t != DateTime.MinValue) put(t, p.What, t.TimeOfDay == TimeSpan.Zero ? 1440 : 0); }
            Predicate<Event> whole = delegate(Event e) { return e.Minutes >= 1440; }; l.Sort(delegate(Event a, Event b) { DateTime p = Store.Time(a.At), q = Store.Time(b.At); int c = p.Date.CompareTo(q.Date); if (c == 0) c = whole(a).CompareTo(whole(b)); /* something with an hour comes before what is for the whole day */ return c != 0 ? c : p.CompareTo(q); }); return l;
        }
        void Next_(DateTime now)
        {
            StackPanel to = Get<StackPanel>("DayNext"); to.Children.Clear(); TextBlock head = new TextBlock(); head.Text = Lang.T("A seguir"); head.Style = (Style)Window.Resources["CardHead"]; to.Children.Add(head); if (Blind_) { to.Children.Add(Small(Lang.T("Sem leitura"))); return; }
            List<Event> l = Ahead_(now, 7, example ? Agenda.Between(diary, now.Date, now.Date.AddDays(7)) : events ?? new List<Event>(), diary.Marks, diary.Open.FindAll(delegate(Pact p) { return !p.Unsure; })); if (l.Count == 0) { to.Children.Add(!example && eventsLost ? Nothing("\uE787", Lang.T("Nada marcado aqui nos próximos 7 dias"), Lang.T("A sua agenda de fora não abriu, então pode faltar algo.")) : Waits_ || !example && events == null ? Reading_(Lang.T("Lendo a sua agenda"), Lang.T("Leva alguns segundos.")) : Nothing("\uE787", Lang.T("Nada marcado nos próximos 7 dias"), Lang.T("Escreva ao lado, do seu jeito: dentista segunda às 15h."))); return; }
            Event e = l[0]; DateTime t = Store.Time(e.At); bool all = e.Minutes >= 1440, on = !all && t <= now, today = t.Date <= now.Date; TextBlock big = new TextBlock(); big.Style = (Style)Window.Resources["Number"]; big.TextTrimming = TextTrimming.CharacterEllipsis; big.Text = on ? Lang.T("Agora") : today && !all ? Clock.Hour(t) : Up_(Clock.Day(t, now)); to.Children.Add(big); TextBlock name = new TextBlock(); name.Text = Tied(Up_(e.Title)); name.FontSize = 17; name.FontWeight = FontWeights.SemiBold; name.TextWrapping = TextWrapping.Wrap; to.Children.Add(name);
            double left = (t - now).TotalMinutes; string say = all ? Lang.T("O dia todo") : on ? Lang.T("Vai até ") + Clock.Hour(t.AddMinutes(e.Minutes)) : left < 60 ? Lang.T("Faltam ") + Math.Max(1, (int)Math.Ceiling(left)) + " min" : today ? Lang.T("Faltam ") + (int)(left / 60) + " h" + ((int)left % 60 == 0 ? "" : " " + (int)left % 60 + " min") : Lang.T("Às ") + Clock.Hour(t); TextBlock sub = Small(say); sub.Margin = new Thickness(0, 2, 0, 0); to.Children.Add(sub);
            for (int i = 1; i < l.Count && i < 3; i++) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, i == 1 ? 12 : 5, 0, 0); DateTime at = Store.Time(l[i].At); TextBlock when = Small(l[i].Minutes >= 1440 ? Up_(Clock.Day(at, now)) : Near_(at)); when.TextWrapping = TextWrapping.NoWrap; when.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(when, Dock.Right); d.Children.Add(when); TextBlock n = new TextBlock(); n.Text = Up_(l[i].Title); n.FontSize = 13.5; n.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(n); to.Children.Add(d); }
        }
        /// Cards of different heights, each new one under the shortest column.
        void Day_()
        {
            DateTime now = Moment_; TextBlock title = Get<TextBlock>("DayTitle"); title.Text = Talk.Upper(now.ToString(Lang.F("dddd, d 'de' MMMM"), Lang.Culture)); List<string> l = new List<string>(); int marks = diary.Marks.Count, buy = diary.Missing.Count, open = diary.Open.Count; if (marks > 0) l.Add(marks == 1 ? Lang.T("1 lembrete marcado") : marks + Lang.T(" lembretes marcados")); if (buy > 0) l.Add(buy == 1 ? Lang.T("1 item para comprar") : buy + Lang.T(" itens para comprar")); if (open > 0) l.Add(open == 1 ? Lang.T("1 combinado em aberto") : open + Lang.T(" combinados em aberto")); Say("DayText", l.Count == 0 ? Lang.T("Nada pendente.") : string.Join(", ", l.ToArray()) + ".");
            Get<Border>("WeekCard").Visibility = If(!Blind_); Next_(now); if (Blind_) { Say("DayText", Lang.T("Não consegui abrir o que está guardado.")); Get<TextBlock>("DayReply").Visibility = Visibility.Collapsed; Get<System.Windows.Controls.Primitives.UniformGrid>("Week").Children.Clear(); for (int i = 0; i < 3; i++) Get<StackPanel>("Day" + i).Children.Clear(); Blinded_(Get<StackPanel>("Day0"), Lang.T("O seu dia")); return; }
            Week_(now); string said = pending != null && dayAsked != null ? pending : dayReply; Say("DayReply", said ?? talkTrouble ?? ""); Get<TextBlock>("DayReply").Visibility = If(said != null || talkTrouble != null); StackPanel all = new StackPanel(); List<string[]> untried = new List<string[]>(); DayCards(all, now, untried); if (untried.Count == 6) for (int i = 0; i < 6; i += 2) Try_(all, new string[] { Lang.T("Tempo e compras"), Lang.T("Dinheiro e combinados"), Lang.T("Notas e receitas") }[i / 2], untried.GetRange(i, 2)); else if (untried.Count > 0) Try_(all, Lang.T("Você ainda pode"), untried);
            double wide = Math.Max(240, (Get<Grid>("DayColumns").ActualWidth - 28) / 3); foreach (FrameworkElement e in all.Children) e.Margin = new Thickness(0, 0, 0, 14); all.Measure(new Size(wide, double.PositiveInfinity)); List<UIElement> cards = new List<UIElement>(); List<double> tall = new List<double>(); foreach (UIElement e in all.Children) { cards.Add(e); tall.Add(e.DesiredSize.Height); } all.Children.Clear(); // measured before leaving their panel: a loose element measures nothing
            double[] high = new double[3]; for (int i = 0; i < 3; i++) Get<StackPanel>("Day" + i).Children.Clear(); for (int n = 0; n < cards.Count; n++) { int at = 0; for (int i = 1; i < 3; i++) if (high[i] < high[at] - 1) at = i; high[at] += tall[n]; Get<StackPanel>("Day" + at).Children.Add(cards[n]); }
        }

        /// The next seven days with what falls on each. A click starts a sentence for that day.
        void Week_(DateTime now)
        {
            System.Windows.Controls.Primitives.UniformGrid w = Get<System.Windows.Controls.Primitives.UniformGrid>("Week"); w.Children.Clear(); List<Event> all = example ? Agenda.Between(diary, now.Date, now.Date.AddDays(7)) : events ?? new List<Event>(); List<Pact> open = diary.Open.FindAll(delegate(Pact p) { return !p.Unsure; });
            for (int i = 0; i < 7; i++)
            {
                DateTime day = now.Date.AddDays(i); string word = i == 0 ? Lang.T("hoje") : i == 1 ? Lang.T("amanhã") : day.ToString(Lang.F("dddd"), Lang.Culture).Replace("-feira", ""); List<string[]> l = new List<string[]>(); foreach (Event e in all) { DateTime t = Store.Time(e.At); if (t.Date == day) l.Add(new string[] { e.Minutes >= 1440 && t.TimeOfDay == TimeSpan.Zero ? "00" : t.ToString("HH:mm"), e.Title }); } foreach (Pact p in open) if (Store.Time(p.Due).Date == day) l.Add(new string[] { "00", p.What });
                foreach (Alarm a in diary.Marks) { DateTime t = Store.Time(a.At); if (t.Date == day && a.Kind != "timer" && !l.Exists(delegate(string[] x) { return a.Text.IndexOf(x[1], StringComparison.OrdinalIgnoreCase) >= 0; })) l.Add(new string[] { t.ToString("HH:mm"), a.Text == "" ? Lang.T("Alarme") : a.Text }); } l.Sort(delegate(string[] x, string[] y) { return string.CompareOrdinal(x[0], y[0]); });
                Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(12, 9, 8, 10); b.Margin = new Thickness(i == 0 ? 0 : 2, 0, i == 6 ? 0 : 2, 0); b.MinHeight = 104; if (i == 0) b.SetResourceReference(Control.BackgroundProperty, "Fill"); StackPanel s = new StackPanel(); TextBlock n = Small(Talk.Upper(word)); n.FontSize = 12.5; s.Children.Add(n); TextBlock d = new TextBlock(); d.Text = day.Day.ToString(); d.FontSize = 20; d.FontWeight = FontWeights.SemiBold; d.Margin = new Thickness(0, 0, 0, 4); s.Children.Add(d);
                for (int k = 0; k < l.Count && k < (l.Count > 3 ? 2 : 3); k++) { TextBlock t = new TextBlock(); t.Text = Told_(l[k][0]) + l[k][1]; t.FontSize = 12; t.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(t); } if (l.Count > 3) { TextBlock more = Small(Up_(Lang.T("mais ")) + (l.Count - 2)); more.FontSize = 12; s.Children.Add(more); }
                b.Content = s; string start = Up_(word) + Lang.T(" às "); b.ToolTip = l.Count == 0 ? Lang.T("Marcar algo") : string.Join("\n", l.ConvertAll(delegate(string[] x) { return Told_(x[0]) + x[1]; }).ToArray()); AutomationProperties.SetName(b, Up_(word) + Lang.T(", dia ") + day.Day + ": " + (l.Count == 0 ? Lang.T("livre") : string.Join(", ", l.ConvertAll(delegate(string[] x) { return x[1]; }).ToArray()))); b.Click += delegate { TextBox box = Get<TextBox>("DayAsk"); box.Text = start; box.Focus(); box.CaretIndex = start.Length; }; w.Children.Add(b);
            }
        }

        // ---- beside the conversation
        /// How to call him, and what he can and cannot do without an AI.
        void Call_(StackPanel s)
        {
            s.Children.Clear(); TextBlock t = Small((HasKey ? Lang.T("Peça uma tarefa e ele abre, clica e escreve por você.") : Lang.T("Sem uma IA, ele faz pedidos diretos: abrir, pesquisar e clicar. Com ela, entende tarefas inteiras.")) + Lang.T(" O seu mouse continua livre: mexa nele e aparece o botão Parar.")); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.Margin = new Thickness(0, 2, 0, 10); s.Children.Add(t); WrapPanel w = new WrapPanel(); w.Children.Add(Chip(Lang.T("Chamar agora"), delegate { if (!example) Reach.Call(Reach.Show, null, false); })); if (!HasKey) w.Children.Add(Chip(Lang.T("Escolher a IA"), delegate { Part("assist"); Page("settings"); })); s.Children.Add(w);
        }
        void Known_(StackPanel to, Routine x)
        {
            Routine r = x; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 3); foreach (Button b in new Button[] { Tiny("\uE74D", Lang.T("Esquecer: ") + r.Request, true, delegate { Forget(r.Request); }), Tiny("\uE768", Lang.T("Fazer: ") + r.Request, true, delegate { if (page == "mind") Page("talk"); AskFor(r.Request); }) }) { b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
            StackPanel n = new StackPanel(); n.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = Talk.Upper(r.Request); t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = r.Request; n.Children.Add(t); TextBlock m = Small((r.Steps.Count == 1 ? Lang.T("1 passo") : r.Steps.Count + Lang.T(" passos")) + (r.Taught ? Lang.T(", você ensinou") : "") + (r.Used > 0 ? r.Used == 1 ? Lang.T(", usada 1 vez") : Lang.T(", usada ") + r.Used + Lang.T(" vezes") : "")); m.FontSize = 12.5; n.Children.Add(m); d.Children.Add(n); to.Children.Add(d);
        }
        /// It watches the user do it once, in any program, and repeats afterwards.
        void Teach() { if (example) return; Reach.Call(Reach.Do, "aprende comigo", true); Window.WindowState = WindowState.Minimized; }
        string RoutineFile { get { return Path.Combine(Folder, Routine.Name); } }
        void Forget(string request) { if (example) routines.RemoveAll(delegate(Routine r) { return r.Request == request; }); else { if (Unread.Why(RoutineFile) != null) { Saved_(false); return; } /* never written over without being read */ List<Routine> l = Routine.Load(RoutineFile); l.RemoveAll(delegate(Routine r) { return r.Request == request; }); Saved_(Routine.Save(RoutineFile, l)); } Learned_(); shownTalk = null; TalkPage_(); ShowParts(); }
        /// Reads the routines again only when the file changed. True when they are different.
        bool Learned_()
        {
            if (!example) { DateTime at; try { at = File.Exists(RoutineFile) ? File.GetLastWriteTimeUtc(RoutineFile) : DateTime.MinValue; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } if (at == routinesAt) return false; routinesAt = at; routines = Routine.Load(RoutineFile); } routines.Sort(delegate(Routine a, Routine b) { return b.Used.CompareTo(a.Used); }); routinesFor = routines.Count + ":" + routinesAt.Ticks; return true;
        }

        static string Told_(string hour) { return hour == "00" ? "" : Clock.Hour(DateTime.ParseExact(hour, "HH:mm", System.Globalization.CultureInfo.InvariantCulture)) + " "; }
        // ---- settings: the agent
        void AgentPage()
        {
            board = Get<StackPanel>("AgentPart"); Pair_(board); rows = agentShow; after = delegate(bool all) { Changed(true); }; first = true; TextBox never = new TextBox(); never.Width = 340; never.MaxLength = 600; AutomationProperties.SetName(never, Lang.T("Outros programas e sites")); Action keep = delegate { List<string> l = new List<string>(); foreach (string s in never.Text.Split(',')) if (s.Trim().Length > 1) l.Add(s.Trim()); if (string.Join(", ", l.ToArray()) == string.Join(", ", config.Agent.Never.ToArray())) return; config.Agent.Never = l; Changed(true); }; never.LostKeyboardFocus += delegate { keep(); }; never.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) keep(); }; agentShow.Add(delegate { if (!never.IsKeyboardFocused) never.Text = string.Join(", ", config.Agent.Never.ToArray()); });
            Box(Lang.T("Chamar"), Line(Lang.T("Atalho"), Lang.T("Funciona em qualquer programa. Durante uma tarefa, o mesmo atalho para tudo."), Keys_(Lang.T("Atalho do agente"), delegate { return config.Agent.Key; }, delegate(int v) { config.Agent.Key = v; })), Switch(Lang.T("Deixar sempre aberto"), Lang.T("A barra aparece no mesmo instante, e ele fica na memória mesmo parado."), delegate { return config.Agent.Ready; }, delegate(bool v) { config.Agent.Ready = v; }));
            Box(Lang.T("Durante a tarefa"), Switch(Lang.T("Mostrar o cursor dele"), Lang.T("Ele tem um cursor só dele, que vai até cada botão ou campo, com um contorno em volta. O seu mouse continua livre."), delegate { return config.Agent.Halo; }, delegate(bool v) { config.Agent.Halo = v; }), Line(Lang.T("Velocidade"), Lang.T("Devagar dá tempo de acompanhar cada clique."), Segments(new string[] { Lang.T("Devagar"), Lang.T("Normal"), Lang.T("Rápida") }, delegate { return config.Agent.Pace == 1 ? 0 : config.Agent.Pace == 2 ? 2 : 1; }, delegate(int v) { config.Agent.Pace = v == 0 ? 1 : v == 2 ? 2 : 0; })), Switch(Lang.T("Olhar uma imagem da janela"), "!" + Lang.T("Quando o programa não descreve o que tem na tela, e a cada passo enquanto ele guia você. A imagem dessa janela vai para a IA que você escolheu. Com a IA deste computador ele olha sempre, porque a imagem não sai daqui."), delegate { return config.Agent.Eyes; }, delegate(bool v) { config.Agent.Eyes = v; }));
            TextBlock fixed_ = Small(Lang.T("Senhas, cartões e documentos. Bancos, pix, apostas e investimentos. Telas de login, janelas de terminal, gerenciadores de senha e antivírus. Em jogo, só o que você ensinar nele. Isso não tem como desligar.")); fixed_.LineHeight = 19; fixed_.Margin = new Thickness(0, 12, 0, 12); Box(Lang.T("Onde ele nunca mexe"), fixed_, Line(Lang.T("Outros programas e sites"), Lang.T("Separe por vírgula."), Hinted(never, "WhatsApp, gmail.com")));
            StackPanel known = new StackPanel(); known.Margin = new Thickness(0, 6, 0, 6); agentShow.Add(delegate { Learned_(); known.Children.Clear(); if (routines.Count == 0) { TextBlock none = Small(Lang.T("Quando um pedido dá certo com a inteligência artificial, ele guarda o caminho. Na próxima vez, repete sem ela, em segundos.")); none.Margin = new Thickness(0, 6, 0, 8); known.Children.Add(none); } foreach (Routine r in routines) { if (r != routines[0]) { Border line = Rule(); line.Margin = new Thickness(0, 6, 0, 6); known.Children.Add(line); } Known_(known, r); } }); Box(Lang.T("O que ele já aprendeu"), Line(Lang.T("Ensinar uma tarefa"), Lang.T("Faça uma vez, em qualquer programa, e ele repete quando você pedir. Ele anota onde você clica e o que ficou escrito em cada campo. Não grava teclas, imagens nem senhas."), Act(Lang.T("Ensinar"), Teach)), known);
            CheckBox buy = new CheckBox(), shell = new CheckBox(); AutomationProperties.SetName(buy, Lang.T("Comprar com a sua aprovação")); AutomationProperties.SetName(shell, Lang.T("Usar o terminal com a sua aprovação")); buy.Click += delegate { bool v = buy.IsChecked == true; Set(delegate(Habits h) { h.Buy = v; }); }; shell.Click += delegate { bool v = shell.IsChecked == true; Set(delegate(Habits h) { h.Shell = v; }); }; Button ran = Act(Lang.T("Ver"), delegate { if (!example && Term.Log != null && File.Exists(Term.Log)) Open(Term.Log); }); FrameworkElement log = Line(Lang.T("Comandos que já rodaram"), Lang.T("Cada um com a data e se deu certo."), ran); agentShow.Add(delegate { buy.IsChecked = S_.Buy; shell.IsChecked = S_.Shell; log.Visibility = If(example ? S_.Shell : Term.Log != null && File.Exists(Term.Log)); });
            Box(Lang.T("Só com o seu sim"), Line(Lang.T("Comprar"), "!" + Lang.T("Ele leva a compra até o fim e, antes do último botão, mostra o total e pergunta. Usa só o que já está salvo na loja. Desligado, ele para antes e deixa o resto com você."), buy), Line(Lang.T("Usar o terminal"), "!" + Lang.T("Quando nada mais resolve, ele mostra o comando inteiro e roda uma vez se você aceitar. Nunca como administrador."), shell), log);
            StackPanel inside = new StackPanel(); inside.Margin = new Thickness(0, 6, 0, 6); agentShow.Add(delegate { Plays_(inside); }); TextBlock rules = Small(Lang.T("Ele grava as teclas e o mouse só com o jogo na frente e só enquanto você ensina, e repete quando você pedir, por exemplo 10 vezes. Vale para jogo offline, com o seu acordo em cada jogo. Onde existe anti-cheat ele não repete nada, e qualquer tecla sua para tudo.")); rules.LineHeight = 19; rules.Margin = new Thickness(0, 12, 0, 12); Box(Lang.T("Dentro dos jogos"), rules, inside);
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
            to.Children.Clear(); Plays m = plays = example ? plays ?? SamplePlays() : Plays.Read(Folder); if (m.List.Count == 0) { TextBlock none = Small(Lang.T("Nada ensinado ainda. No jogo, chame com ") + Hud.Say(config.Agent.Key) + Lang.T(" e escreva: aprende a farmar madeira. Faça uma vez e use o mesmo atalho para terminar.")); none.LineHeight = 19; none.Margin = new Thickness(0, 6, 0, 8); to.Children.Add(none); }
            foreach (Tape x in m.List) { Tape t = x; if (to.Children.Count > 0) { Border line = Rule(); line.Margin = new Thickness(0, 6, 0, 6); to.Children.Add(line); } DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 3); Button b = Tiny("\uE74D", Lang.T("Esquecer: ") + t.Name, true, delegate { if (example) m.List.Remove(t); else Plays.Edit(Folder, delegate(Plays y) { y.List.RemoveAll(delegate(Tape z) { return z.Name == t.Name && z.Key == t.Key; }); }); Plays_(to); }); b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); StackPanel n = new StackPanel(); TextBlock a = new TextBlock(); a.Text = Talk.Upper(t.Name); a.TextTrimming = TextTrimming.CharacterEllipsis; n.Children.Add(a); TextBlock s = Small(t.Game + ", " + Plays.Long(t.Ms) + (t.Used > 0 ? t.Used == 1 ? Lang.T(", usada 1 vez") : Lang.T(", usada ") + t.Used + Lang.T(" vezes") : "")); s.FontSize = 12.5; n.Children.Add(s); d.Children.Add(n); to.Children.Add(d); }
            if (m.Agreed.Count == 0) return; List<string> who = new List<string>(); foreach (string k in m.Agreed.Keys) who.Add(example ? "GTA VI" : Of(k).Name); Border rule = Rule(); rule.Margin = new Thickness(0, 8, 0, 6); to.Children.Add(rule); DockPanel p = new DockPanel(); p.Margin = new Thickness(0, 5, 0, 3); Button undo = Chip(Lang.T("Desfazer"), delegate { if (example) m.Agreed.Clear(); else Plays.Edit(Folder, delegate(Plays y) { y.Agreed.Clear(); }); Plays_(to); }); undo.VerticalAlignment = VerticalAlignment.Center; undo.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(undo, Dock.Right); p.Children.Add(undo); TextBlock deal = Small(Lang.T("Você concordou em usar só offline em ") + Talk.List(who) + "."); deal.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(deal); to.Children.Add(p);
        }
        static Plays SamplePlays() { Only(); Plays m = new Plays(); m.Agreed["gta-vi"] = "2026-12-24 20:00:00"; Tape t = new Tape(); t.Name = Lang.T("treinar no saco de pancada"); t.Key = "gta-vi"; t.Game = "GTA VI"; t.Used = 3; t.Beats = new List<Beat> { new Beat(0, Beat.Down, 0x12, 0), new Beat(42000, Beat.Up, 0x12, 0) }; m.List.Add(t); return m; }

        // ---- settings: the parts
        void AreasPage()
        {
            board = Get<StackPanel>("AreasPart"); Pair_(null); rows = areaShow; after = delegate { }; first = true; List<UIElement> l = new List<UIElement>(); foreach (Area x in Area.All)
            {
                Area a = x; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 12); d.Children.Add(Symbol(a.Glyph, "Text")); CheckBox c = new CheckBox(); StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = a.Name; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); s.Children.Add(Small(a.About + ". " + a.More)); c.Content = s; AutomationProperties.SetName(c, a.Name); d.Children.Add(c);
                areaShow.Add(delegate { bool on = config.Has(a.Id); c.IsChecked = on; c.IsEnabled = !on || config.Areas == null || config.Areas.Count > 1; }); c.Click += delegate { Turn(a.Id, c.IsChecked == true); }; l.Add(d);
            }
            Box(Lang.T("O que o Box Box faz neste computador"), l.ToArray()); TextBlock t = Small(Lang.T("Um setor desligado some da janela e para de rodar. O que ele já guardou continua aqui e volta quando você ligar.")); t.Margin = new Thickness(4, 12, 0, 0); board.Children.Add(t); DataBox(); Button bye = Act(Lang.T("Desinstalar"), delegate { if (example) return; try { using (Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--uninstall") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a janela de desinstalar. Tente de novo.")); } }); Box(Lang.T("Remover"), Line(Lang.T("Tirar o Box Box deste computador"), Lang.T("Uma janela mostra o que sai e pergunta se você quer guardar seus dados."), bye));
        }
        void Turn(string id, bool on)
        {
            List<string> l = new List<string>(); foreach (Area a in Area.All) if (a.Id == id ? on : config.Has(a.Id)) l.Add(a.Id); if (l.Count == 0) { ShowParts(); return; } config.Areas = l.Count == Area.All.Length ? null : l; Changed(true); Tabs_(); Page("settings"); ShowParts();
        }
        static List<Routine> SampleRoutines() { Only(); List<Routine> l = new List<Routine>(); foreach (string s in new string[] { Lang.T("abre o Gmail e procura nota fiscal"), Lang.T("coloca minha playlist de treino"), Lang.T("organiza os downloads por data") }) { Routine r = new Routine(); r.Request = s; r.Used = 9 - 3 * l.Count; r.Taught = l.Count == 1; for (int i = 0; i < 4 + l.Count; i++) r.Steps.Add(Lang.T("esperar 1")); l.Add(r); } return l; }
    }
}
