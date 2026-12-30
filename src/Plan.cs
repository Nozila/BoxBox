using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BoxBox
{
    /// The window, third part: what was concluded from the recordings and from the check-up. Every line here is computed.
    sealed partial class Ui
    {
        static readonly string[] Holders = { "SoftText", "Cpu", "Gpu", "Track" };
        static double[] Parts(Report r) { return new double[] { r.Held, r.Cpu + r.Core, r.Gpu, r.Free }; }
        static string Percent(double v) { return v > 0 && v < .01 ? Lang.T("Menos de 1%") : Num(v * 100, "0") + "%"; }
        /// The legend of the bar, with the numbers.
        void Key(Panel to, Report r)
        {
            Glide.Clear(to); double[] p = Parts(r); string[] names = { Lang.T("Limite de ") + r.Cap + " FPS", Lang.T("Processador"), Lang.T("Placa de vídeo"), Lang.T("Nada segurou") }; for (int i = 0; i < 4; i++) { if (p[i] <= .004) continue; StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.Margin = new Thickness(0, 0, 22, 4); Rectangle b = new Rectangle(); b.Width = b.Height = 9; b.RadiusX = b.RadiusY = 2.5; b.Margin = new Thickness(0, 1, 8, 0); b.SetResourceReference(Shape.FillProperty, Holders[i]); s.Children.Add(b); TextBlock t = Small(names[i] + " "); s.Children.Add(t); TextBlock n = new TextBlock(); n.Text = Percent(p[i]); n.FontSize = 13; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); to.Children.Add(s); }
        }
        void Do(string act, string about)
        {
            if (act == null) return; if (act == "starts") { startsOpen = !startsOpen; starts = null; startNote = null; Starts_(); return; } if (act.StartsWith("set:")) { if (example) return; if (!Checkup.Set(act.Substring(4))) Settings_(act == "set:mode" ? "ms-settings:gaming-gamemode" : "ms-settings:gaming-gamedvr"); LookAround(); return; } if (act == "bench") Page("bench"); else if (act == "machine") Page("machine"); else if (act == "health") { MemoryPart("falls"); Page("memory"); } else if (act == "tune") { GamePart("tune"); game = about; shownGames = null; Page("games"); } else if (act == "game") { GamePart("now"); game = about; shownGames = null; Page("games"); } else if (act.StartsWith("ms-settings:")) Settings_(act);
        }
        /// One conclusion: what it is, the numbers, how sure, and what to do.
        void Say(StackPanel to, Finding f, bool named) { Say(to, f, named, false); }
        void Say(StackPanel to, Finding f, bool named, bool main)
        {
            string glyph = f.Kind == "good" ? "\uE73E" : f.Kind == "info" ? "\uE946" : "\uE7BA", color = f.Kind == "bad" ? "Bad" : f.Kind == "warn" ? "Hot" : f.Kind == "good" ? "Good" : "SoftText"; if (to.Children.Count > 0) to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 14, 0, 14); d.Children.Add(Symbol(glyph, color));
            string label = named && f.Game != null ? Lang.T("Ver no jogo") : f.Label, act = named && f.Game != null ? "game" : f.Act; if (label != null) { Button b = new Button(); b.Content = label; b.FontSize = 13; b.Padding = new Thickness(14, 6, 14, 7); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(24, 0, 0, 0); if (main) b.Style = (Style)Window.Resources["Primary"]; string about = f.Game; b.Click += delegate { Do(act, about); }; AutomationProperties.SetName(b, label + ": " + f.Title); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
            StackPanel s = new StackPanel(); TextBlock t = new TextBlock(); t.Text = Tied((named && f.Game != null ? Of(f.Game).Name + ": " + char.ToLower(f.Title[0]) + f.Title.Substring(1) : f.Title)); t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); TextBlock more = Small(""); Fold_(more, f.Text); more.Margin = new Thickness(0, 3, 0, 0); more.LineHeight = 19; more.MaxWidth = 760; more.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(more);
            if (f.Proof != null) { TextBlock p = Small(f.Sure + Lang.T(" em ", "over") + f.Proof); p.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(p); } d.Children.Add(s); to.Children.Add(d);
        }
        static Finding From(Check c) { Finding f = new Finding(); f.Kind = c.Kind; f.Title = c.Name + ": " + char.ToLower(c.Value[0]) + c.Value.Substring(1); f.Text = c.Text; f.Label = c.Label; f.Act = c.Act; f.Weight = c.Kind == "bad" ? 96 : 66; return f; }

        // ---- the first page
        /// The few things that matter most, from every game, the failures and the check-up together.
        bool known_ = true; // there is something to conclude from; before the first match the card about it would only repeat that there is nothing
        void Best()
        {
            Compare_(); List<Finding> l = Pending(null); l.RemoveAll(delegate(Finding f) { return ledger.Quiet.Contains(Quoted(f)); }); StackPanel to = Get<StackPanel>("Noticed"); Glide.Clear(to); known_ = l.Count > 0 || book.Sessions.Count > 0; for (int i = 0; i < l.Count && i < 5; i++) Say(to, l[i], true); if (l.Count > 5) { to.Children.Add(Rule()); Button b = Chip(Lang.T("Ver os ") + l.Count + Lang.T(" avisos"), delegate { Page("alerts"); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 12, 0, 12); to.Children.Add(b); } if (l.Count > 0) Older_(to); else to.Children.Add(book.Sessions.Count == 0 || bookLost != null ? Past_("\uE9D9", Lang.T("Ainda estou conhecendo este computador"), Lang.T("Jogue alguns minutos com o Box Box aberto. As conclusões aparecem aqui, tiradas do que eu medir.")) : Nothing("\uE73E", Lang.T("Nada pedindo atenção"), Lang.T("Nada do que medi até agora precisa de ajuste.")));
        }
        // ---- one game
        void ShowReport(string key, GameProfile p)
        {
            Report r; if (!book.Reports.TryGetValue(key, out r)) { r = new Report(); r.Key = key; r.Goal = p != null && p.Goal > 0 ? p.Goal : Analyst.Goal(key, book.Facts.Hz); GameFile f; book.Options.TryGetValue(key, out f); r.File = f; Need n = new Need(); n.Name = Lang.T("Dizer quem segura o jogo"); n.Want = 5; n.Unit = Lang.T("min de jogo"); r.Needs.Add(n); }
            UniformGrid figures = Get<UniformGrid>("GameFigures"); Glide.Clear(figures); bool known = r.Minutes >= 1; Get<Border>("GameSum").Visibility = If(known); Get<TextBlock>("FindHead").Margin = new Thickness(4, known ? 34 : 6, 0, 12); foreach (string[] c in new string[][] { new string[] { known ? Num(r.Fps, "0") : "–", Lang.T("FPS em média") }, new string[] { known && r.Low > 0 ? Num(r.Low, "0") : "–", Lang.T("1% mais lentos") }, new string[] { known ? Num(r.Jerks, "0.0") : "–", Lang.T("Engasgos por minuto") }, new string[] { known ? Num(r.Reach * 100, "0") + "%" : "–", Lang.T("Do tempo na meta") }, new string[] { r.Load >= 0 ? Num(r.Load * 100, "0") + "%" : "–", Lang.T("Da força da placa") } }) { StackPanel s = new StackPanel(); TextBlock v = new TextBlock(); v.Text = c[0]; v.Style = (Style)Window.Resources["Number"]; v.FontSize = 38; s.Children.Add(v); TextBlock t = Small(c[1]); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 14, 0); s.Children.Add(t); figures.Children.Add(s); }
            Get<StackPanel>("ShareArea").Visibility = If(known); if (known) { Say("ReportTitle", r.Headline); Get<Shares>("ShareBar").Set(Parts(r), Holders); Key(Get<WrapPanel>("ShareKey"), r); Get<Bars>("FpsBars").Set(r); Say("BarsNote", Num(r.Minutes, "0") + Lang.T(" min em ") + Count(r.Matches, "partida", "partidas") + (book.Part.ContainsKey(key) && book.Part[key] != null ? ", " + book.Part[key].ToLowerInvariant() : "")); }
            StackPanel to = Get<StackPanel>("FindingList"); Glide.Clear(to); foreach (Finding f in r.Findings) Say(to, f, false); Learner.Notes n2; if (book.Learned.TryGetValue(key, out n2) && n2 != null && n2.Verdict != null) foreach (Insight i in book.Insights) if (i.Weight == 80 && i.Title.Contains(Of(key).Name)) Say(to, i); if (to.Children.Count == 0) to.Children.Add(Past_("\uE9D9", Lang.T("Ainda sem conclusão para este jogo"), Lang.T("Preciso de mais tempo de jogo. Mais abaixo está o que falta para cada resposta.")));
            ListBox goal = Get<ListBox>("Goal"); goal.Items.Clear(); List<int> rates = new List<int> { 0, 60, 90, 120 }; if (book.Facts.Hz > 60 && !rates.Contains(book.Facts.Hz)) rates.Add(book.Facts.Hz); int mine = p == null ? 0 : p.Goal; if (mine > 0 && !rates.Contains(mine)) rates.Add(mine); foreach (int v in rates) { ListBoxItem i = new ListBoxItem(); i.Tag = v; i.Content = v == 0 ? Lang.T("Automática (") + Analyst.Goal(key, book.Facts.Hz) + ")" : v.ToString(); i.IsSelected = v == mine; goal.Items.Add(i); }
            to = Get<StackPanel>("LeverList"); Glide.Clear(to); foreach (Lever l in r.Levers) Pair(to, l.Name, l.Now + "  →  " + l.To, l.Why, l.Sure); foreach (Effect e in r.Effects) if (!r.Levers.Exists(delegate(Lever l) { return l.Name == e.Name; })) Pair(to, e.Name, e.From + "  →  " + e.To, e.Real ? Lang.T("Mudou o FPS em ") + (e.Gain > 0 ? "+" : "−") + Num(Math.Abs(e.Gain) * 100, "0.0") + "%." : Lang.T("Sem diferença que dê para separar do acaso."), Lang.T("Medido aqui")); Get<StackPanel>("LeverArea").Visibility = If(to.Children.Count > 0);
            Levels(key, r.File);
            to = Get<StackPanel>("NeedList"); Glide.Clear(to); foreach (Need n in r.Needs) { if (to.Children.Count > 0) to.Children.Add(Rule()); Grid g = new Grid(); g.Margin = new Thickness(0, 12, 0, 12); foreach (double w in new double[] { 1.5, 1, 1.3 }) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(w, GridUnitType.Star); g.ColumnDefinitions.Add(c); } TextBlock a = new TextBlock(); a.Text = n.Name; a.FontWeight = FontWeights.SemiBold; a.TextWrapping = TextWrapping.Wrap; g.Children.Add(a); Meter m = new Meter(); m.Height = 6; m.Set(n.Have / n.Want, "Accent"); m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(16, 0, 20, 0); Grid.SetColumn(m, 1); g.Children.Add(m); TextBlock t = Small(Num(Math.Floor(n.Have), "0") + Lang.T(" de ") + Num(n.Want, "0") + " " + n.Unit); Grid.SetColumn(t, 2); g.Children.Add(t); to.Children.Add(g); } Get<StackPanel>("NeedArea").Visibility = If(r.Needs.Count > 0);
        }
        void Pair(StackPanel to, string name, string change, string why, string sure)
        {
            if (to.Children.Count > 0) to.Children.Add(Rule()); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 12); FrameworkElement tag = Tag(sure); tag.VerticalAlignment = VerticalAlignment.Center; tag.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(tag, Dock.Right); d.Children.Add(tag); TextBlock c = new TextBlock(); c.Text = change; c.FontWeight = FontWeights.SemiBold; c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.Text = name; n.FontWeight = FontWeights.SemiBold; s.Children.Add(n); TextBlock t = Small(why); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); d.Children.Add(s); to.Children.Add(d);
        }
        int Wish(string key) { GameProfile p = config.Game(key); return p == null ? 0 : p.Goal; }

        // ---- the check-up and the programs that weigh
        List<Check> checks; List<Eater> eaters; bool looking, weighing, checksLost, eatersLost; string closing; // the lost ones: the reading failed, which is not the same as finding nothing
        DateTime checksAt, eatersAt, searchedAt;
        /// How old a reading may be before it is made again when the person opens its page or comes back to the window. With a game open, the one that asks Windows for many things waits longer.
        internal static bool Stale_(DateTime read, DateTime now, int seconds, bool game) { return read > now || (now - read).TotalSeconds >= (game ? seconds * 10 : seconds); }
        /// The page was opened, or the window came to the front again: what may have changed outside is read again, so that no button has to ask for it.
        void Refresh_()
        {
            if (example || Window.WindowState == WindowState.Minimized) return; if (page == "now" && Window.IsVisible && Get<Border>("TroubleBox").Visibility == Visibility.Visible) troubleRead = true; DateTime n = DateTime.Now; if ((page == "memory" || page == "alerts" || page == "advice") && checks != null && Stale_(checksAt, n, 60, link.Stats.Game != null)) LookAround(); if (page == "memory" && eaters != null && closing == null && Stale_(eatersAt, n, 30, false)) Weigh();
            if (page == "games" && searched && onDisk.Count == 0 && Stale_(searchedAt, n, 20, false)) Search(); if (page == "friends" && palWho != null && palWho.Count == 0) { palWho = null; shownPals = null; Pals_(); }
            if (page == "settings" && part == "links" && House.On && !houseBusy && Stale_(houseAt, n, 600, link.Stats.Game != null)) HouseLearn_(House.Now.Address, true); if (page == "settings" && part == "assist") ModelsAlone_();
        }
        void LookAround()
        {
            if (looking) return; looking = true; if (example) { looking = false; return; } List<string> paths = new List<string>(); foreach (GameInfo g in book.Games.Values) if (g != null && g.Path != null) paths.Add(g.Path); Checks();
            ThreadPool.QueueUserWorkItem(delegate { List<Check> l = null; try { l = Checkup.Run(paths); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { looking = false; checksAt = DateTime.Now; checksLost = l == null || l.Count == 0; checks = checksLost ? checks ?? new List<Check>() : l; Checks(); if (page == "now") Best(); else if (page == "alerts") { Compare_(); shownAlerts = null; Alerts_(); } else if (page == "advice") Advice_(); })); });
        }
        void Checks()
        {
            if (Fails_) { checks = new List<Check>(); checksLost = true; } StackPanel bad = Get<StackPanel>("CheckBad"); UniformGrid list = Get<UniformGrid>("CheckList"); /* a failure brings its own button; otherwise it is read again by itself, when the person comes back */ Glide.Clear(bad); Glide.Clear(list); int fine = 0, low = 0; bool led = false, /* the first thing to fix has the main button */ blind = checksLost && !looking && checks.Count == 0; Blind__(blind); if (checksLost && !looking && !blind) bad.Children.Add(Failed_(Lang.T("A última verificação falhou"), Lang.T("O que aparece aqui é da verificação anterior."), Retry_(LookAround))); if (checks != null) foreach (Check c in checks) { if (c.Kind == "warn" || c.Kind == "bad") { low++; Say(bad, From(c), false, c.Label != null && !led); led |= c.Label != null; continue; } fine++; }
            if (checks != null) foreach (Check c in checks) { if (c.Kind == "warn" || c.Kind == "bad") continue; DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 26, 8); d.Children.Add(Symbol(c.Kind == "good" ? "\uE73E" : "\uE946", c.Kind == "good" ? "Good" : "SoftText")); if (c.Label != null) { Button b = new Button(); b.Content = c.Label; b.FontSize = 13; b.Padding = new Thickness(12, 4, 12, 5); b.VerticalAlignment = VerticalAlignment.Top; b.Margin = new Thickness(12, 0, 0, 0); string act = c.Act; b.Click += delegate { Do(act, null); }; AutomationProperties.SetName(b, c.Label + ": " + c.Name); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); } StackPanel s = new StackPanel(); TextBlock n = new TextBlock(); n.TextWrapping = TextWrapping.Wrap; n.Inlines.Add(new System.Windows.Documents.Run(c.Name + "  ")); System.Windows.Documents.Run v = new System.Windows.Documents.Run(c.Value); v.FontWeight = FontWeights.SemiBold; n.Inlines.Add(v); s.Children.Add(n); TextBlock t = Small(c.Text); t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); d.Children.Add(s); list.Children.Add(d); }
            bool reading = checks == null || looking && checks.Count == 0; if (reading) bad.Children.Add(Nothing("\uE9D9", Lang.T("Lendo o computador"), Lang.T("Leva alguns segundos."))); else if (bad.Children.Count == 0) Row(bad, "\uE73E", "Good", Lang.T("Nada pede atenção"), Lang.T("Conferi ") + Count(fine, "item", Lang.T("itens")) + Lang.T(". A lista está logo abaixo."), (FrameworkElement)null); checksFine = fine; parts_[0].Row.Visibility = If(fine > 0); Starts_(); Tucks_(); if (memoryPart == "pc") MemoryTop();
        }
        /// Nothing answered at all: one card says it and asks everything again, and beside it are the places where Windows shows the same things by itself.
        void Blind__(bool blind)
        {
            StackPanel to = Get<StackPanel>("XrayLost"); to.Visibility = If(blind); Get<Border>("XrayBad").Visibility = If(!blind); if (!blind) { to.Children.Clear(); return; } if (to.Children.Count > 0) return;
            Put_(to, Beside_(new double[] { 1.35, 1 }, State_("\uE783", Lang.T("Nenhuma leitura do Windows respondeu"), Lang.T("Perguntei pela tela, memória, placa, discos e bateria, e não veio resposta. Isso não quer dizer que haja um defeito."), Strong_(Lang.T("Ler tudo de novo"), delegate { if (example) return; starts = null; LookAround(); if (eatersLost) Weigh(); if (drives == null || drives.Count == 0) ReadDrivers(); })), Exits_(Lang.T("O Windows mostra o mesmo aqui"), 1, Exit_("\uE7F4", Lang.T("Tela"), Lang.T("Resolução e taxa de atualização."), delegate { Settings_("ms-settings:display-advanced"); }), Exit_("\uEDA2", Lang.T("Discos"), Lang.T("Espaço usado e saúde de cada um."), delegate { Settings_("ms-settings:disksandvolumes"); }), Exit_("\uE7E8", Lang.T("O que abre com o Windows"), Lang.T("Ligar e desligar cada programa."), delegate { Settings_("ms-settings:startupapps"); }), Exit_("\uE9D9", Lang.T("Gerenciador de Tarefas"), Lang.T("O que mais pesa neste momento."), Tasks__))));
        }
        void Tasks__() { if (example) return; try { using (System.Diagnostics.Process.Start("taskmgr.exe")) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu essa janela.")); } }
        void Weigh()
        {
            if (weighing || example) { Eaters(); return; } weighing = true; Eaters(); string g = last.Game; ThreadPool.QueueUserWorkItem(delegate { List<Eater> l = null; try { l = Checkup.Heavy(g); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { weighing = false; eatersAt = DateTime.Now; closing = null; eatersLost = l == null; eaters = l ?? new List<Eater>(); Eaters(); })); });
        }
        void Eaters()
        {
            if (Fails_) { eaters = null; eatersLost = true; } StackPanel to = Get<StackPanel>("EaterList"); Glide.Clear(to); if (eatersLost && !weighing) { to.Children.Add(Failed_(Lang.T("Não consegui medir os programas"), Lang.T("A medição parou no meio. O Gerenciador de Tarefas mostra o mesmo por enquanto."), Retry_(Weigh), Act(Lang.T("Abrir o Gerenciador de Tarefas"), Tasks__))); return; } if (eaters == null || eaters.Count == 0) { TextBlock none = Small(weighing ? Lang.T("Medindo por um segundo.") : Lang.T("Nenhum programa pesado aberto.")); none.Margin = new Thickness(0, 14, 0, 14); to.Children.Add(none); return; } double most = .5; foreach (Eater e in eaters) most = Math.Max(most, e.Gb);
            foreach (Eater e in eaters)
            {
                Eater one = e; if (to.Children.Count > 0) to.Children.Add(Rule()); Grid g = new Grid(); g.Margin = new Thickness(0, 9, 0, 9); g.MinHeight = 28; foreach (double w in new double[] { 1.3, 1.6, .7, .8, .9 }) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(w, GridUnitType.Star); g.ColumnDefinitions.Add(c); } TextBlock n = new TextBlock(); n.Text = e.Label ?? e.Name; n.FontWeight = FontWeights.SemiBold; n.VerticalAlignment = VerticalAlignment.Center; n.TextTrimming = TextTrimming.CharacterEllipsis; g.Children.Add(n); Meter m = new Meter(); m.Height = 6; m.Set(e.Gb / most, "SoftText"); /* a size, not the thing to do: the yellow stays with the button */ m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(12, 0, 20, 0); Grid.SetColumn(m, 1); g.Children.Add(m);
                string[] words = { Num(e.Gb, "0.0") + Lang.T(" GB de RAM"), Num(e.Cpu, "0.0") + Lang.T("% de CPU") }; for (int i = 0; i < 2; i++) { TextBlock t = Small(words[i]); t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 2 + i); g.Children.Add(t); } bool own = e.Name.Equals("llama-server", StringComparison.OrdinalIgnoreCase); /* the AI of this computer: it was opened by Box Box, and it closes it */ if (own) n.Text = Lang.T("Modelo de IA deste computador"); if (e.Window || own) { Button b = new Button(); b.Content = closing == e.Name ? Lang.T("Fechar mesmo?") : Lang.T("Fechar"); b.FontSize = 13; b.Padding = new Thickness(12, 4, 12, 5); b.HorizontalAlignment = HorizontalAlignment.Right; AutomationProperties.SetName(b, Lang.T("Fechar ") + n.Text); b.Click += delegate { if (closing != one.Name) { closing = one.Name; Eaters(); return; } closing = null; if (own) ThreadPool.QueueUserWorkItem(delegate { Motor.Stop(); Window.Dispatcher.BeginInvoke(new Action(Weigh)); }); else { Checkup.Close(one); Weigh(); } }; Grid.SetColumn(b, 4); g.Children.Add(b); } to.Children.Add(g);
            }
        }
        // ---- the drivers: read from Windows, compared with what Windows Update has. Installing is done there, by the person.
        List<Drive_> drives; bool consulting, readingDrives; string askNote, askedAt;
        /// Once a day, when the part of the drivers is open and Windows already said which ones are here.
        void DriversAlone_() { if (example || page != "memory" || memoryPart != "pc" || consulting || readingDrives || drives == null || drives.Count == 0) return; if (Alone_("windows-update", 24)) AskDrivers(); }
        void ReadDrivers()
        {
            if (readingDrives) return; drives = new List<Drive_>(); if (Fails_) { Drives(); return; } if (example) { drives.Add(Drivers.From("Display", "NVIDIA GeForce RTX 4060 Laptop GPU", "32.0.15.9649", "5-5-2026", "NVIDIA", @"pci\ven_10de")); drives.Add(Drivers.From("Display", "Intel(R) Iris(R) Xe Graphics", "32.0.101.7095", "11-24-2026", "Intel", @"pci\ven_8086")); drives.Add(Drivers.From("Net", "Realtek PCIe GbE Family Controller", "10.72.524.2024", "5-24-2024", "Realtek", @"pci\ven_10ec")); drives.Add(Drivers.From("MEDIA", "Realtek High Definition Audio", "6.0.9556.1", "8-1-2023", "Realtek", @"hdaudio\func_01")); Drivers.Match_(drives, new List<string[]> { new string[] { "Intel Corporation Driver Update (32.0.101.7082)", "Intel(R) Iris(R) Xe Graphics", "2025-12-01" }, new string[] { "Realtek Net Driver Update (10.77.110.2026)", "Realtek PCIe GbE Family Controller", "2026-01-10" } }); Drives(); return; } readingDrives = true; Drives(); ThreadPool.QueueUserWorkItem(delegate { List<Drive_> l = null; try { l = Drivers.Read(); } catch (Exception) { } Window.Dispatcher.BeginInvoke(new Action(delegate { readingDrives = false; drives = l ?? new List<Drive_>(); Unasked.Turn t = Unasked.Get(Folder, "windows-update"); if (drives.Count > 0 && Drivers.Back(drives, Unasked.Last(t, DateTime.Now))) askedAt = t.Had; Drives(); DriversAlone_(); })); });
        }
        void AskDrivers()
        {
            if (consulting || example || drives == null) return; consulting = true; askNote = null; Drives(); List<Drive_> l = drives; string at = Folder; ThreadPool.QueueUserWorkItem(delegate { string no; try { no = Drivers.Search(l); } catch (Exception) { no = Lang.T("A pergunta ao Windows Update falhou. Tente de novo daqui a pouco."); } if (no == null) Unasked.Got(at, "windows-update", Ai.Js().Serialize(Drivers.Offers), DateTime.Now); Window.Dispatcher.BeginInvoke(new Action(delegate { consulting = false; askNote = no; if (no == null) askedAt = Store.Stamp(DateTime.Now); Drives(); })); });
        }
        void Drives()
        {
            StackPanel to = Get<StackPanel>("DriveList"); Glide.Clear(to); DateTime had = Store.Time(askedAt); Get<Button>("DriversAsk").Visibility = If(!consulting && drives.Count > 0 && (askNote != null || had == DateTime.MinValue || (DateTime.Now - had).TotalHours >= 24)); if (Fails_) drives.Clear(); int newer = 0; foreach (Drive_ d in drives) if (d.Newer > 0) newer++; Maker_(); if (!example && !consulting && askNote == null) foreach (string f in Drivers.Firmware) { TextBlock t = Small(Lang.T("O fabricante mandou firmware pelo Windows Update: ") + f + "."); t.Margin = new Thickness(0, 12, 0, 0); to.Children.Add(t); } bool looked = drives.Exists(delegate(Drive_ d) { return d.Looked; }); if (drives.Count == 0 && !readingDrives) { to.Children.Add(Failed_(Lang.T("Não consegui ler os drivers"), Lang.T("O Windows não informou nenhum driver."), Retry_(ReadDrivers))); return; }
            TextBlock top = Small(consulting ? Lang.T("Perguntando ao Windows Update. Costuma levar meio minuto.") : askNote != null ? askNote : drives.Count == 0 ? Lang.T("Lendo os drivers.") : !looked ? Lang.T("Versão e data de cada driver instalado.") : newer == 0 ? Lang.T("O Windows Update não tem nada mais novo para estas peças. O site do fabricante pode ter.") : Lang.T("O Windows Update tem versão mais nova. Se nada está dando problema, não há pressa.")); if (looked && !consulting && askNote == null && !example) top.Text += Checked_(askedAt, DateTime.Now); top.Margin = new Thickness(0, 12, 0, 10); if (newer > 0) { DockPanel p = new DockPanel(); Button go = new Button(); go.Content = Lang.T("Abrir no Windows"); go.FontSize = 13; go.Padding = new Thickness(12, 4, 12, 5); go.VerticalAlignment = VerticalAlignment.Center; go.Click += delegate { Settings_("ms-settings:windowsupdate-optionalupdates"); }; DockPanel.SetDock(go, Dock.Right); p.Children.Add(go); p.Children.Add(top); to.Children.Add(p); } else to.Children.Add(top);
            foreach (Drive_ d in drives)
            {
                to.Children.Add(Rule()); Grid g = new Grid(); g.Margin = new Thickness(0, 9, 0, 9); g.MinHeight = 26; foreach (double w in new double[] { 1.1, 2.4, 1.2, 1.9 }) { ColumnDefinition c = new ColumnDefinition(); c.Width = new GridLength(w, GridUnitType.Star); g.ColumnDefinitions.Add(c); } string state = d.Newer > 0 ? Lang.T("Há a ") + d.Offer : d.Newer < 0 ? Lang.T("O seu é mais novo que o do Windows") : d.Date != null ? Up_(d.Date.Value.ToString("MMM yyyy", Lang.Culture)) : ""; string[] words = { Lang.T(d.Kind), d.Name, Drivers.Said(d), state };
                for (int i = 0; i < 4; i++) { TextBlock t; if (i == 1) { t = new TextBlock(); t.Text = words[i]; t.FontWeight = FontWeights.SemiBold; } else t = Small(words[i]); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = words[i]; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 14, 0); if (i == 3 && d.Newer > 0) { t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); t.FontWeight = FontWeights.SemiBold; } Grid.SetColumn(t, i); g.Children.Add(t); } to.Children.Add(g);
            }
            Tucks_();
        }
        Tucked[] causes, parts_; int checksFine; bool askedOnce; static readonly string[] OfParts = { "checks", "drivers", "maker" };
        FrameworkElement Loose_(string name) { FrameworkElement e = Get<StackPanel>(name); ((Panel)e.Parent).Children.Remove(e); return e; }
        /// The diagnosis answers first. The proofs, the whole history and the lists of what is fine are folded, each with what it has to say in one line.
        void WireMemory_()
        {
            StackPanel to = Rack_(Get<StackPanel>("CauseFine"), Lang.T("Detalhes e histórico"), null); causes = new Tucked[] {
                Tuck_(to, "weighed", "\uE9D9", Lang.T("O que aparece nas quedas mais do que o acaso explica."), delegate { int n = 0; foreach (List<Weighed> l in book.Weighed.Values) foreach (Weighed w in l) if (w.Likely) n++; return n == 0 ? Lang.T("Nada se destaca") : Count(n, "suspeita", Lang.T("suspeitas")); }, Loose_("WeighedArea")),
                Tuck_(to, "periods", "\uE787", Lang.T("O ritmo das quedas antes e depois de cada mudança no computador."), delegate { return Count(book.Diagnosis.Periods.Count, Lang.T("período"), Lang.T("períodos")); }, Loose_("PeriodList")),
                Tuck_(to, "history", "\uE81C", Lang.T("Uma por uma, com o dia, a hora e o que o Windows registrou."), delegate { int ask = book.Failures.FindAll(delegate(Failure f) { return f.How == "ask"; }).Count; return ask > 0 ? Lang.T("Preciso da sua resposta") : book.Failures.Count == 0 ? (Fails_ || !example && (bookLost != null || !bookSeen) ? Lang.T("Sem leitura") : Waits_ ? Lang.T("Lendo") : book.Pulled > 0 ? Lang.T("Só disco tirado") : Lang.T("Nenhuma")) : Count(book.Failures.Count, Lang.T("queda"), Lang.T("quedas")); }, Loose_("FallsBody")) };
            to = Rack_(Get<StackPanel>("PartsFine"), Lang.T("O resto do computador"), null); parts_ = new Tucked[] {
                Tuck_(to, "checks", "\uE73E", Lang.T("Tela, memória, discos, bateria e Windows, como estão agora."), delegate { return Count(checksFine, "item", Lang.T("itens")); }, Loose_("ChecksBody")),
                Tuck_(to, "drivers", "\uE950", Lang.T("Versão e data de cada um, e se o Windows tem mais novo."), delegate { if (drives == null || drives.Count == 0) return readingDrives ? Lang.T("Lendo") : Lang.T("Sem leitura"); int n = drives.FindAll(delegate(Drive_ d) { return d.Newer > 0; }).Count; return n > 0 ? Count(n, Lang.T("mais novo"), Lang.T("mais novos")) : Count(drives.Count, Lang.T("instalado"), Lang.T("instalados")); }, Loose_("DrivesBody")),
                Tuck_(to, "maker", "\uE7F8", Lang.T("A página oficial do modelo, para comparar a BIOS e os drivers."), delegate { return paper == null ? null : (paper.Maker + " " + paper.Model).Trim(); }, Loose_("MakerArea")) };
        }
        void WirePlan()
        {
            WireMemory_();
            Get<Button>("DriversAsk").Click += delegate { AskDrivers(); };
            ListBox goal = Get<ListBox>("Goal"); goal.SelectionChanged += delegate { ListBoxItem i = goal.SelectedItem as ListBoxItem; if (loading || i == null || game == null) return; config.Remember(game, Of(game).Name); config.Game(game).Goal = (int)i.Tag; Changed(false); book.Report(Wish); Window.Dispatcher.BeginInvoke(new Action(Detail)); };
        }
    }
}
