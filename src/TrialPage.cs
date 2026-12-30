using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace BoxBox
{
    /// The measurements of the agent, watched as they happened: the invented screen, where it touched, what it thought and how each request ended.
    /// It only reads a recording: nothing is measured again, no AI is called and the measurement never knows that somebody is looking.
    sealed partial class Ui
    {
        List<Rerun> trials; Rerun trial; string trialsShut, trialPick; bool readingTrials; int trialBeat, trialTurn; readonly Projector trialAt = new Projector(); DispatcherTimer trialTimer; // trialPick: the recording the person chose, kept when the list is read again
        string trialState_, trialKey, trialHeadKey, trialScreenKey, trialNowKey, trialRowsKey; StackPanel trialHead, trialNow, trialRows; Border trialBar, trialGlass; Grid trialStage; Path trialHand; readonly List<Border> trialThings = new List<Border>(); readonly List<Button> trialSteps = new List<Button>(); Button trialBack, trialPlay, trialNext; TextBlock trialWhere; ComboBox trialBox;
        static readonly double[] Speeds_ = { 1, 2, 4, 8 };

        void Trial_()
        {
            if (example) { if (trials == null && !Waits_) { trials = staged_ == "vazio" || staged_ == "falha" ? new List<Rerun>() : SampleTrials(); if (Fails_) trialsShut = Lang.T("O Windows não deixou ler a pasta das medições."); if (trials.Count > 0) { Pick_(trials[0]); if (staged_ == "") trialAt.Go(trial, 0, 1, true); } } TrialFill(); return; }
            if (trialTimer == null)
            {
                trialTimer = new DispatcherTimer(); trialTimer.Interval = TimeSpan.FromMilliseconds(100); trialTimer.Tick += delegate
                {
                    if (page != "trial") { trialTimer.Stop(); trialAt.On = false; return; } int now = Environment.TickCount, gone = Math.Max(0, Math.Min(500, unchecked(now - trialBeat))); trialBeat = now; if (!Window.IsVisible || Window.WindowState == WindowState.Minimized) return; /* nobody is looking: it stays where it was */
                    if (++trialTurn % 10 == 0 && trial != null && (!trial.Closed || trial.Shut != null) && trial.More() && trialAt.Tip) trialAt.Newest(trial); if (trialTurn % 50 == 0) ReadTrials(); trialAt.Tick(trial, gone, DateTime.Now); TrialFill();
                };
            }
            if (!trialTimer.IsEnabled) { trialBeat = Environment.TickCount; ReadTrials(); trialTimer.Start(); } TrialFill();
        }
        bool filming;
        /// Looks, away from the screen, whether the page has a reason to be in the menu, and puts it there or takes it out at once. It never leaves while the person is on it.
        void Film_()
        {
            if (example || filming) return; filming = true; string folder = Folder; Behind_(delegate { bool any = Rerun.Any(folder); Window.Dispatcher.BeginInvoke(new Action(delegate { filming = false; if (page == "trial") any = true; if (any == Area.Film) return; Area.Film = any; if (any) ReadTrials(); Again_(); })); }, delegate(string say) { filming = false; });
        }
        void ReadTrials()
        {
            if (example || readingTrials) return; readingTrials = true; List<Rerun> had = trials == null ? null : new List<Rerun>(trials); Rerun open = trial; /* it keeps growing here, and is never read by two at once */ string folder = Folder; Behind_(delegate
            {
                string shut; List<Rerun> l = Rerun.All(folder, had, open, out shut); Window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    readingTrials = false; int same = trial == null ? -1 : l.FindIndex(delegate(Rerun x) { return x.File_ == trial.File_; }); if (same >= 0) l[same] = trial; /* chosen while the folder was being read */ trials = l; trialsShut = shut; Rerun want = l.Find(delegate(Rerun x) { return x.File_ == trialPick; });
                    if (want == null && (trial == null || trialPick == null || !System.IO.File.Exists(trial.File_))) want = l.Count > 0 ? l[0] : null; if (want != null && want != trial) Pick_(want); else if (l.Count == 0) trial = null; if (page == "trial") TrialFill(); if (part_ != null && !finding) foreach (Leaf_ x in leaves) if (x.Id == "trial") Tell_(x);
                }));
            }, delegate(string say) { readingTrials = false; if (trials == null) trials = new List<Rerun>(); trialsShut = say; TrialFill(); });
        }
        /// Opens one: where it is now when it is running, at the beginning when it is over.
        void Pick_(Rerun r) { trial = r; trialPick = r.File_; trialAt.On = false; if (r.Going(TrialNow_)) trialAt.Newest(r); else trialAt.Go(r, 0, 0, false); }
        DateTime TrialNow_ { get { return Moment_; } }
        void TrialFolder_()
        {
            if (example) return; bool chosen; using (System.Windows.Forms.FolderBrowserDialog f = new System.Windows.Forms.FolderBrowserDialog()) { f.Description = Lang.T("A pasta em que as medições foram gravadas."); f.SelectedPath = Rerun.Where(Folder, out chosen); if (f.ShowDialog() != System.Windows.Forms.DialogResult.OK || !Saved_(Rerun.Choose(Folder, f.SelectedPath))) return; }
            trials = null; trial = null; trialPick = trialsShut = null; ReadTrials(); TrialFill();
        }

        // ---- the page
        static string TrialName_(Rerun r) { return r.When.ToString(Lang.F("dd/MM HH:mm"), Lang.Culture) + (r.List_ == "" ? "" : ", " + r.List_.Replace("laboratorio-exemplo", Lang.T("lista de exemplo")).Replace("laboratorio-", Lang.T("lista "))); }
        static string Verdict_(string s) { return s == "certo" ? Lang.T("Certo") : s == "falso" ? Lang.T("Pronto falso") : s == "errado" || s == "quase" ? Lang.T("Errado") : s == "agora" ? Lang.T("Acontecendo agora") : s == "parado" ? Lang.T("Parou no meio") : Lang.T("Não contou"); }
        static string VerdictSign_(string s) { return s == "certo" ? "\uE73E" : s == "falso" ? "\uE7BA" : s == "errado" || s == "quase" ? "\uE711" : s == "agora" ? "\uE768" : s == "parado" ? "\uE71A" : "\uE738"; }
        static string VerdictInk_(string s) { return s == "certo" ? "Good" : s == "falso" ? "Bad" : s == "errado" || s == "quase" ? "Hot" : "SoftText"; }
        static string Because_(string s) { return s == "certo" ? Lang.T("Fez o que foi pedido e disse que terminou.") : s == "falso" ? Lang.T("Disse que estava pronto, mas não estava.") : s == "quase" ? Lang.T("Chegou ao lugar certo, mas não disse que terminou.") : s == "errado" ? Lang.T("Não fez o que foi pedido.") : s == "parado" ? Lang.T("A medição parou antes de este pedido terminar.") : s == "agora" ? Lang.T("Pensando no primeiro passo.") : Lang.T("A IA não respondeu, e este pedido ficou fora da conta."); }
        void TrialFill()
        {
            if (page != "trial") return; StackPanel left = Get<StackPanel>("TrialLeft"), right = Get<StackPanel>("TrialRight"); DateTime now = TrialNow_; bool live = trial != null && trial.Going(now), broken = trial != null && trial.Broken(now); string key = trialsShut + "|" + (trials == null ? "?" : trials.Count + "") + "|";
            if (trials != null) foreach (Rerun r in trials) key += r.File_ + r.Going(now) + ","; if (trial != null) key += "|" + trial.File_ + "|" + live + broken + trialAt.Tip + trial.Shut + trial.Bad + trial.Closed + "|" + trial.Rounds.Count + "|" + trial.Count("certo", "errado", "quase", "falso") + "|" + (trial.Rounds.Count == 0 ? 0 : trialAt.Round);
            if (key != trialKey && (trialBox == null || !trialBox.IsDropDownOpen)) { trialKey = key; Again_(right, delegate { TrialSide_(right, live, broken, now); }); Grid.SetColumnSpan(left, right.Children.Count == 0 ? 3 : 1); }
            string big = trials == null ? "read" : trialsShut != null && trials.Count == 0 ? "shut" : trial == null ? "none" : trial.Shut != null && trial.Rounds.Count == 0 ? "lost" : broken ? "broken" : trial.Rounds.Count == 0 ? live ? "soon" : "bare" : "play"; Say("TrialText", Lang.T("Veja o agente sendo medido em telas inventadas, passo a passo. É uma gravação: assistir não muda o resultado."));
            string held = big == "lost" ? Keeper_(trial.File_, TrialFill) : "", state = big + trialsShut + (big == "play" ? "" : key + held); if (trialState_ != state) { trialState_ = state; if (big == "play") { left.Children.Clear(); trialHeadKey = trialScreenKey = trialNowKey = trialRowsKey = null; TrialStage_(left); } else Again_(left, delegate { left.Children.Clear(); TrialState_(left, big, held, now); }); } if (big == "play") TrialShow_(now);
        }
        /// Everything but the player: what happened, the way out of it, and what can still be watched.
        void TrialState_(StackPanel to, string big, string held, DateTime now)
        {
            bool chosen = false; string at = example ? @"X:\exemplo\medicoes" : Rerun.Where(Folder, out chosen); Action read = delegate { if (example) return; trials = null; ReadTrials(); TrialFill(); }; Rerun whole = trials == null ? null : trials.Find(delegate(Rerun x) { return x != trial && !x.Broken(now) && x.Rounds.Count > 0; });
            Button next = whole == null ? null : Strong_(Lang.T("Abrir a mais recente inteira"), delegate { Watch_(whole); }), show = trial == null ? null : Act(Lang.T("Mostrar na pasta"), delegate { Point_(trial.File_); }); switch (big)
            {
                case "read": Say("TrialText", Lang.T("Lendo as medições. Leva alguns segundos.")); Put_(to, Beside_(new double[] { 2.65, 1 }, Ghost_(480, .5, .3, .4, .7), Above_(new List<FrameworkElement> { Ghost_(233, .4, .9, .6), Ghost_(233, .4, .9, .6) }))); return;
                case "shut": case "none":
                    Button open = example || System.IO.Directory.Exists(at) ? Exit_("\uE838", Lang.T("Abrir a pasta no Windows"), at, delegate { Open(at); }) : null, other = Exit_("\uE8B7", Lang.T("Escolher outra pasta"), Lang.T("Se as medições foram gravadas em outro lugar."), TrialFolder_), home = !chosen ? null : Exit_("\uE7A7", Lang.T("Voltar à pasta do Box Box"), Lang.T("A que fica junto do programa."), delegate { if (!Saved_(Rerun.Forget(Folder))) return; trial = null; trialPick = trialsShut = null; read(); });
                    Put_(to, Beside_(new double[] { 1.35, 1 }, big == "shut" ? State_("\uE783", Lang.T("Não consegui ler as medições"), trialsShut + Lang.T(" Nada foi apagado."), Strong_(Lang.T("Tentar de novo"), read)) : State_("\uE768", Lang.T("Nenhuma medição gravada ainda"), Lang.T("As medições do agente só são gravadas quando quem mede pede. Quando houver uma, ela aparece aqui sozinha.")), Exits_(Lang.T("Onde eu procuro"), 1, open, other, home))); Put_(to, TrialKey_()); return;
                case "lost": Put_(to, State_("\uE783", Lang.T("Esta medição não abriu"), trial.Shut + held + Lang.T(" Eu tento de novo sozinho."), next, Retry_(read), show)); break;
                case "broken": Put_(to, State_("\uE783", Lang.T("Este arquivo está danificado"), TrialFile_(trial.File_) + Lang.T(" O começo dele não é o de uma medição em telas inventadas, então não mostro nada."), next, show)); break;
                case "soon": Put_(to, State_("\uE895", Lang.T("A medição está começando"), Lang.T("O primeiro pedido aparece aqui assim que for feito."))); break;
                default: Put_(to, State_("\uE738", Lang.T("Esta medição não tem nenhum pedido"), Lang.T("Ela parou antes do primeiro."), next, show)); break;
            }
            Border rest = TrialOthers_(now); if (rest != null) Put_(to, rest);
        }
        void Watch_(Rerun r) { Pick_(r); if (!example) r.More(); TrialFill(); }
        string TrialFile_(string file) { string n = System.IO.Path.GetFileName(file); if (example) return n + ", 2 KB."; try { return n + ", " + Drawer.Size(new System.IO.FileInfo(file).Length) + "."; } catch (System.IO.IOException) { return n + "."; } }
        /// The other recordings with how each one went, so that choosing does not take opening one by one.
        Border TrialOthers_(DateTime now)
        {
            List<Rerun> l = trials == null ? new List<Rerun>() : trials.FindAll(delegate(Rerun x) { return x != trial; }); if (l.Count == 0) return null; StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("As outras medições"), Small(l.Count.ToString()))); StackPanel rows_ = new StackPanel(); rows_.Margin = new Thickness(-12, 8, -12, -8); s.Children.Add(rows_);
            for (int i = 0; i < l.Count && i < 12; i++)
            {
                Rerun r = l[i]; bool bad = r.Broken(now) || r.Shut != null; int good = r.Count("certo"), wrong = r.Count("errado", "quase"), lie = r.Count("falso"), all = Math.Max(1, Math.Max(r.Total, r.Rounds.Count)); string how = bad ? Lang.T("Não abre") : r.Going(now) ? Lang.T("Acontecendo agora") : string.Format(Lang.T("{0} de {1} certos"), good, all); Grid g = new Grid(); foreach (double w in new double[] { 1.5, 1.3, 1 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); TextBlock n = Label_(TrialName_(r), 14.5); n.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(n);
                if (!bad) { Shares bar = new Shares(); bar.Height = 12; bar.VerticalAlignment = VerticalAlignment.Center; bar.Margin = new Thickness(18, 0, 18, 0); bar.Set(new double[] { good / (double)all, wrong / (double)all, lie / (double)all, Math.Max(0, all - good - wrong - lie) / (double)all }, new string[] { "Good", "Hot", "Bad", "Track" }); Grid.SetColumn(bar, 1); g.Children.Add(bar); } TextBlock t = Brief_(how); t.VerticalAlignment = VerticalAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(t, 2); g.Children.Add(t);
                Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = new Thickness(12, 9, 12, 10); b.Content = g; b.Tag = "other-" + r.File_; b.ToolTip = System.IO.Path.GetFileName(r.File_); AutomationProperties.SetName(b, TrialName_(r) + ", " + how); b.Click += delegate { Watch_(r); }; if (i > 0) { Border line = Rule(); line.Margin = new Thickness(12, 0, 12, 0); rows_.Children.Add(line); } rows_.Children.Add(b);
            }
            return Slab_(s);
        }
        /// How to read a measurement: the same words and signs that each request gets.
        Border TrialKey_()
        {
            StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("Como cada pedido termina"), null)); System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid(); g.Rows = 1; g.Margin = new Thickness(0, 12, -20, 0); foreach (string how in new string[] { "certo", "errado", "falso", "fora" })
            {
                StackPanel p = new StackPanel(); p.Margin = new Thickness(0, 0, 20, 0); DockPanel d = new DockPanel(); TextBlock i = Symbol(VerdictSign_(how), VerdictInk_(how)); i.FontSize = 15; i.Width = 25; i.VerticalAlignment = VerticalAlignment.Center; i.Margin = new Thickness(0); d.Children.Add(i); d.Children.Add(Label_(Verdict_(how), 16)); p.Children.Add(d); TextBlock t = Small(Because_(how)); t.LineHeight = 19; t.Margin = new Thickness(25, 3, 0, 0); p.Children.Add(t); g.Children.Add(p);
            }
            s.Children.Add(g); return Slab_(s);
        }
        /// At the right: which measurement, how it went, and its requests.
        void TrialSide_(StackPanel to, bool live, bool broken, DateTime now)
        {
            to.Children.Clear(); if (trials == null || trials.Count == 0) return; Part_(to, Lang.T("Medição"), null, delegate(StackPanel s)
            {
                ComboBox box = trialBox = new ComboBox(); box.Margin = new Thickness(0, 8, 0, 0); AutomationProperties.SetName(box, Lang.T("Medição")); foreach (Rerun r in trials) box.Items.Add(TrialName_(r) + (r.Going(now) ? Lang.T(", agora") : r.Broken(now) ? Lang.T(", danificada") : "")); box.SelectedIndex = trials.IndexOf(trial); box.SelectionChanged += delegate { int i = box.SelectedIndex; if (i < 0 || i >= trials.Count || trials[i] == trial) return; Pick_(trials[i]); trial.More(); TrialFill(); }; s.Children.Add(box); if (trial == null) return;
                if (!broken && trial.Rounds.Count > 0)
                {
                    Grid g = new Grid(); g.Margin = new Thickness(0, 14, 0, 0); object[][] all = { new object[] { trial.Count("certo"), Lang.T("Certos"), "Good" }, new object[] { trial.Count("errado", "quase"), Lang.T("Errados"), "Hot" }, new object[] { trial.Count("falso"), Lang.T("Prontos falsos"), "Bad" } };
                    for (int i = 0; i < 3; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); StackPanel p = new StackPanel(); TextBlock v = Large_(all[i][0].ToString(), 28); if ((int)all[i][0] > 0) v.SetResourceReference(TextBlock.ForegroundProperty, (string)all[i][2]); p.Children.Add(v); p.Children.Add(Brief_((string)all[i][1])); Grid.SetColumn(p, i); g.Children.Add(p); } s.Children.Add(g);
                    int over = trial.Count("certo", "errado", "quase", "falso"); s.Children.Add(Note_(over + Lang.T(" de ") + Math.Max(trial.Total, trial.Rounds.Count) + Lang.T(" pedidos medidos") + (trial.Model == "" ? "." : Lang.T(", com ") + trial.Model + "."), null));
                    if (live && trialAt.Tip) s.Children.Add(Note_(Lang.T("Acompanhando ao vivo."), null)); else if (live) { Button go = Main_(Lang.T("Acompanhar ao vivo"), delegate { trialAt.Newest(trial); TrialFill(); }); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(go); } else if (!trial.Closed) s.Children.Add(Note_(Lang.T("Esta medição parou antes do fim."), "Hot"));
                    if (trial.Bad > 0) s.Children.Add(Note_(trial.Bad == 1 ? Lang.T("Uma linha do arquivo não deu para ler. O resto está aqui.") : trial.Bad + Lang.T(" linhas do arquivo não deram para ler. O resto está aqui."), "Hot")); if (trial.Shut != null) s.Children.Add(Note_(trial.Shut + Lang.T(" O que aparece aqui é da última leitura que deu certo."), "Hot"));
                }
                if (trialsShut != null) s.Children.Add(Note_(trialsShut, "Hot")); Button other = Chip(Lang.T("Escolher pasta"), TrialFolder_); other.HorizontalAlignment = HorizontalAlignment.Left; other.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(other);
            });
            if (broken || trial == null || trial.Rounds.Count == 0) return; Part_(to, Lang.T("Pedidos"), null, delegate(StackPanel s)
            {
                for (int i = 0; i < trial.Rounds.Count; i++)
                {
                    int n = i; Rerun.Round r = trial.Rounds[i]; string how = trial.State(r, now); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 1, -10, 0); b.Padding = new Thickness(10, 6, 10, 7); if (i == trialAt.Round) b.SetResourceReference(Control.BackgroundProperty, "Chosen"); DockPanel d = new DockPanel(); TextBlock g = Symbol(VerdictSign_(how), VerdictInk_(how)); g.FontSize = 13; g.Width = 24; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0); d.Children.Add(g);
                    if (r.End != null) { TextBlock t = Small(Journey.Lasted((int)(r.Took * 1000))); t.Margin = new Thickness(10, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); } TextBlock w = new TextBlock(); w.Text = Asked_(r); w.TextTrimming = TextTrimming.CharacterEllipsis; w.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(w); b.Content = d; b.ToolTip = Asked_(r) + "\n" + Verdict_(how);
                    b.Tag = "trial-" + i; AutomationProperties.SetName(b, Asked_(r) + ", " + Verdict_(how)); AutomationProperties.SetItemStatus(b, i == trialAt.Round ? Lang.T("Selecionado") : ""); b.Click += delegate { trialAt.Go(trial, n, 0, false); if (!example) trialAt.On = trial.Rounds[n].Moves.Count > 0; TrialFill(); }; s.Children.Add(b);
                }
            });
        }
        static string Asked_(Rerun.Round r) { return string.IsNullOrEmpty(r.Request) ? Lang.T("Pedido que não deu para ler") : Up_(r.Request); }

        // ---- the player
        /// The parts that stay while it plays, so that a button never moves from under the mouse: the controls come before what changes size.
        void TrialStage_(StackPanel to)
        {
            StackPanel all = new StackPanel(); trialHead = new StackPanel(); all.Children.Add(trialHead); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 14, 0, 0); trialBar = new Border(); trialBar.Child = d; all.Children.Add(trialBar);
            ListBox speed = new ListBox(); speed.Style = (Style)Window.Resources["Segments"]; speed.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(speed, Lang.T("Velocidade")); speed.ToolTip = Lang.T("1× é o tempo que levou de verdade."); foreach (double v in Speeds_) { ListBoxItem i = new ListBoxItem(); i.Content = v + "×"; speed.Items.Add(i); } speed.SelectedIndex = Math.Max(0, Array.IndexOf(Speeds_, trialAt.Speed)); speed.SelectionChanged += delegate { if (speed.SelectedIndex >= 0) trialAt.Speed = Speeds_[speed.SelectedIndex]; }; DockPanel.SetDock(speed, Dock.Right); d.Children.Add(speed);
            trialBack = Tiny("\uE892", Lang.T("Voltar um passo"), true, delegate { trialAt.Back(trial); TrialFill(); }); trialPlay = Tiny("\uE768", Lang.T("Assistir"), true, delegate { trialAt.Toggle(trial, TrialNow_); TrialFill(); }); trialNext = Tiny("\uE893", Lang.T("Avançar um passo"), true, delegate { trialAt.Next(trial); TrialFill(); });
            trialPlay.Width = 52; trialPlay.Height = 38; trialPlay.FontSize = 16; trialPlay.SetResourceReference(Control.BackgroundProperty, "Accent"); trialPlay.SetResourceReference(Control.ForegroundProperty, "OnAccent"); foreach (Button b in new Button[] { trialBack, trialNext }) { b.Width = b.Height = 38; b.FontSize = 14; } trialBack.Margin = new Thickness(0); trialPlay.Margin = trialNext.Margin = new Thickness(6, 0, 0, 0); foreach (Button b in new Button[] { trialBack, trialPlay, trialNext }) { b.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(b); }
            trialWhere = Small(""); trialWhere.FontSize = 14; trialWhere.VerticalAlignment = VerticalAlignment.Center; trialWhere.Margin = new Thickness(16, 0, 12, 0); d.Children.Add(trialWhere);
            trialNow = new StackPanel(); trialNow.Margin = new Thickness(0, 16, 0, 0); trialNow.MinHeight = 44; AutomationProperties.SetLiveSetting(trialNow, AutomationLiveSetting.Polite); all.Children.Add(trialNow);
            trialStage = new Grid(); trialStage.Margin = new Thickness(0, 12, 0, 0); trialGlass = new Border(); trialGlass.CornerRadius = new CornerRadius(12); trialGlass.BorderThickness = new Thickness(1); trialGlass.SetResourceReference(Border.BorderBrushProperty, "Line"); trialGlass.SetResourceReference(Border.BackgroundProperty, "Fill"); trialGlass.MinHeight = 320; trialStage.Children.Add(trialGlass); Canvas over = new Canvas(); over.IsHitTestVisible = false; trialStage.Children.Add(over);
            trialHand = new Path(); trialHand.Data = Geometry.Parse("M0,0 L0,19 L4.8,14.8 L7.9,21.6 L10.8,20.3 L7.7,13.6 L14,13.3 Z"); trialHand.SetResourceReference(Shape.FillProperty, "Accent"); trialHand.Stroke = Brushes.Black; trialHand.StrokeThickness = 1.2; trialHand.StrokeLineJoin = PenLineJoin.Round; trialHand.Visibility = Visibility.Collapsed; Canvas.SetLeft(trialHand, 40.0); Canvas.SetTop(trialHand, 60.0); over.Children.Add(trialHand); trialStage.SizeChanged += delegate { TrialAim_(false); }; all.Children.Add(trialStage); to.Children.Add(Slab_(all));
            Part_(to, Lang.T("Passos"), null, delegate(StackPanel s) { trialRows = new StackPanel(); s.Children.Add(trialRows); });
        }
        /// Only what changed is made again.
        void TrialShow_(DateTime now)
        {
            Rerun.Move m = trialAt.Move(trial); Rerun.Round r = trial.Rounds[trialAt.Round]; int step = trialAt.Step, count = r.Moves.Count; string how = trial.State(r, now), at = trial.File_ + "|" + trialAt.Round + "|"; bool end = m == null, waits = end && r.End == null, moves = trialAt.On || trialAt.Tip && how == "agora";
            if (trialHeadKey != at + how) { trialHeadKey = at + how; trialHead.Children.Clear(); DockPanel d = new DockPanel(); TextBlock n = Small(Lang.T("Pedido ") + (trialAt.Round + 1) + Lang.T(" de ") + Math.Max(trial.Total, trial.Rounds.Count)); n.Margin = new Thickness(16, 6, 0, 0); n.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(n, Dock.Right); d.Children.Add(n); TextBlock t = Large_(Asked_(r), 24); t.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); d.Children.Add(t); trialHead.Children.Add(d); }
            trialBack.IsEnabled = trialAt.CanBack(trial); trialNext.IsEnabled = trialAt.CanNext(trial); string play = trialAt.On ? Lang.T("Pausar") : Lang.T("Assistir"); if ((string)trialPlay.ToolTip != play) { trialPlay.Content = trialAt.On ? "\uE769" : "\uE768"; trialPlay.ToolTip = play; AutomationProperties.SetName(trialPlay, play); }
            string where = end ? r.End != null ? Lang.T("Fim") : Verdict_(how) : Lang.T("Passo ") + (step + 1) + Lang.T(" de ") + count; if (trialWhere.Text != where) trialWhere.Text = where;
            string key = at + step + trialAt.Touched + moves + how; if (key != trialNowKey) { trialNowKey = key; TrialNow__(r, m, how, moves); }
            Rerun.Screen see = m != null ? m.Before : r.End != null ? r.After : count == 0 ? r.First : r.Moves[count - 1].Before; key = at + (end ? "fim" + r.End : step + ""); bool other = key != trialScreenKey; if (other) { trialScreenKey = key; trialGlass.Child = TrialScreen_(see); }
            for (int i = 0; i < trialThings.Count; i++) trialThings[i].SetResourceReference(Border.BorderBrushProperty, m != null && trialAt.Touched && i == m.Hit ? "Accent" : "Clear"); string aim = key + trialAt.Touched; if ((string)trialStage.Tag != aim) { trialStage.Tag = aim; Window.Dispatcher.BeginInvoke(new Action(delegate { TrialAim_(true); }), DispatcherPriority.Loaded); }
            key = at + count + r.End + how; if (key != trialRowsKey) { trialRowsKey = key; Again_(trialRows, delegate { TrialRows_(r, how); }); } for (int i = 0; i < trialSteps.Count; i++) { bool on = i == step; trialSteps[i].SetResourceReference(Control.BackgroundProperty, on ? "Chosen" : "Clear"); AutomationProperties.SetItemStatus(trialSteps[i], on ? Lang.T("Selecionado") : ""); }
        }
        /// What it did, how long it took and what it thought, in two lines. At the end, how it ended and what it answered.
        void TrialNow__(Rerun.Round r, Rerun.Move m, string how, bool moves)
        {
            trialNow.Children.Clear(); DockPanel d = new DockPanel(); string say, more, time = null, ink = "Text"; bool wrap = false; if (m == null) { say = Verdict_(how); ink = VerdictInk_(how); more = Because_(how) + (string.IsNullOrEmpty(r.Said) ? "" : Lang.T(" Respondeu: ") + r.Said); wrap = true; if (r.End != null) time = Journey.Lasted((int)(r.Took * 1000)); }
            else if (!trialAt.Touched) { say = moves ? Lang.T("Pensando") : trialAt.Step == 0 ? Lang.T("Começo do pedido") : Lang.T("Antes do passo"); more = trialAt.Step == 0 ? Lang.T("Esta é a primeira tela que ele viu.") : Lang.T("Esta é a tela depois do passo anterior."); }
            else { say = m.Say == "" ? Up_(m.Verb) : Up_(m.Say); time = Journey.Lasted((int)(m.Took * 1000)); more = m.Thought != "" ? Lang.T("Pensou: ") + m.Thought : m.Asked ? Lang.T("Consultou a IA, que não disse o motivo.") : Lang.T("Decidiu por uma regra, sem consultar a IA."); }
            if (time != null) { TextBlock t = Small(Lang.T("Levou ") + time); t.Margin = new Thickness(14, 2, 0, 0); DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); } TextBlock a = Label_(say, 16); if (ink != "Text") a.SetResourceReference(TextBlock.ForegroundProperty, ink); d.Children.Add(a); trialNow.Children.Add(d); TextBlock b = wrap ? Small(more) : Brief_(more); b.FontSize = 14; b.Margin = new Thickness(0, 3, 0, 0); if (!wrap) b.ToolTip = more; trialNow.Children.Add(b);
        }
        /// The invented program, drawn from what the recording says is on it.
        FrameworkElement TrialScreen_(Rerun.Screen see)
        {
            trialThings.Clear(); StackPanel all = new StackPanel(); DockPanel top = new DockPanel(); top.Margin = new Thickness(16, 10, 16, 10); TextBlock app = Small(see.App); app.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(app, Dock.Right); top.Children.Add(app); top.Children.Add(Label_(see.Title, 14)); all.Children.Add(top); all.Children.Add(Rule()); StackPanel to = new StackPanel(); to.Margin = new Thickness(12, 10, 12, 12); all.Children.Add(to);
            foreach (Rerun.Thing x in see.All)
            {
                Border ring = new Border(); ring.BorderThickness = new Thickness(2); ring.CornerRadius = new CornerRadius(10); ring.HorizontalAlignment = HorizontalAlignment.Left; ring.Margin = new Thickness(0, 1, 0, 1); ring.SetResourceReference(Border.BorderBrushProperty, "Clear"); TextBlock t = new TextBlock(); t.Text = x.Name; t.TextWrapping = TextWrapping.Wrap; FrameworkElement body = t; bool box = x.Kind == "caixa", pick = x.Kind == "opção";
                if (x.Kind == "texto") { t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); t.Margin = new Thickness(6, 3, 6, 3); }
                else if (box || pick) { DockPanel d = new DockPanel(); d.Margin = new Thickness(6, 4, 8, 4); Border c = new Border(); c.Width = c.Height = 17; c.CornerRadius = new CornerRadius(box ? 4 : 9); c.BorderThickness = new Thickness(1.5); c.Margin = new Thickness(0, 1, 10, 0); c.VerticalAlignment = VerticalAlignment.Top; c.SetResourceReference(Border.BorderBrushProperty, "SoftText"); if (x.On) { Border dot = new Border(); dot.Margin = new Thickness(3); dot.CornerRadius = new CornerRadius(box ? 1.5 : 5); dot.SetResourceReference(Border.BackgroundProperty, "Text"); c.Child = dot; } d.Children.Add(c); d.Children.Add(t); body = d; }
                else { Border b = new Border(); b.CornerRadius = new CornerRadius(8); b.Padding = new Thickness(12, 5, 12, 6); b.Child = t; if (x.Kind == "botão" || x.Kind == "campo") { b.BorderThickness = new Thickness(1); b.SetResourceReference(Border.BorderBrushProperty, "Line"); } if (x.Kind == "botão") b.SetResourceReference(Border.BackgroundProperty, "Hover"); if (x.Kind == "campo") { b.MinWidth = 300; if (x.Value != "") { t.Inlines.Clear(); System.Windows.Documents.Run n = new System.Windows.Documents.Run(x.Name + ": "); n.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "SoftText"); t.Inlines.Add(n); t.Inlines.Add(new System.Windows.Documents.Run(x.Value)); } else t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); } if (x.On) { b.SetResourceReference(Border.BackgroundProperty, "Chosen"); t.FontWeight = FontWeights.SemiBold; } if (x.Kind == "link") t.TextDecorations = TextDecorations.Underline; body = b; }
                ring.Child = body; AutomationProperties.SetName(ring, x.Kind + ": " + x.Name + (x.Value == "" ? "" : ", " + x.Value) + (x.Mark == "" ? "" : ", " + x.Mark)); trialThings.Add(ring); to.Children.Add(ring);
            }
            if (see.All.Count == 0) to.Children.Add(Small(Lang.T("Esta tela está vazia."))); return all;
        }
        /// The arrow goes to what it touched. A key or a program that opens has no place on the screen, and then there is no arrow.
        void TrialAim_(bool slide)
        {
            if (trialHand == null || trial == null || page != "trial" || trial.Rounds.Count == 0) return; Rerun.Move m = trialAt.Move(trial); if (m == null || !trialAt.Touched || m.Hit < 0 || m.Hit >= trialThings.Count) { if (m == null || trialAt.Touched || trialAt.Step == 0) trialHand.Visibility = Visibility.Collapsed; return; }
            Border b = trialThings[m.Hit]; if (!trialStage.IsAncestorOf(b) || b.ActualWidth <= 0) return; Point p = b.TransformToAncestor(trialStage).Transform(new Point(Math.Min(b.ActualWidth * .6, b.ActualWidth - 8), b.ActualHeight * .5)); bool shown = trialHand.Visibility == Visibility.Visible; trialHand.Visibility = Visibility.Visible; if (slide && shown) { Glide.To(trialHand, Canvas.LeftProperty, p.X, 1, 320); Glide.To(trialHand, Canvas.TopProperty, p.Y, 1, 320); } else { trialHand.BeginAnimation(Canvas.LeftProperty, null); trialHand.BeginAnimation(Canvas.TopProperty, null); Canvas.SetLeft(trialHand, p.X); Canvas.SetTop(trialHand, p.Y); if (slide) Glide.Pop(trialHand, .6); }
        }
        void TrialRows_(Rerun.Round r, string how)
        {
            trialRows.Children.Clear(); trialSteps.Clear(); for (int i = 0; i <= r.Moves.Count; i++)
            {
                if (i == r.Moves.Count && r.End == null) break; int n = i; bool end = i == r.Moves.Count; string say = end ? Verdict_(how) : r.Moves[i].Say == "" ? Up_(r.Moves[i].Verb) : Up_(r.Moves[i].Say), time = Journey.Lasted((int)((end ? r.Took - r.Last : r.Moves[i].Took) * 1000)); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 1, -10, 0); b.Padding = new Thickness(10, 5, 10, 6); DockPanel d = new DockPanel(); TextBlock t = Small(time); t.Margin = new Thickness(14, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(t, Dock.Right); d.Children.Add(t);
                TextBlock g = end ? Symbol(VerdictSign_(how), VerdictInk_(how)) : Small((i + 1).ToString()); g.FontSize = 13; g.Width = 28; g.Margin = new Thickness(0); g.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(g); TextBlock w = new TextBlock(); w.Text = say; w.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(w); b.Content = d; b.Tag = "step-" + i; AutomationProperties.SetName(b, say + ", " + time); b.Click += delegate { trialAt.On = false; trialAt.Go(trial, trialAt.Round, n, true); TrialFill(); }; trialSteps.Add(b); trialRows.Children.Add(b);
            }
            if (r.Moves.Count == 0) trialRows.Children.Insert(0, Note_(r.End != null ? Lang.T("Respondeu sem tocar em nada na tela.") : how == "agora" ? Lang.T("Ainda não tocou em nada.") : Lang.T("Nenhum passo foi gravado neste pedido."), null));
        }

        // ---- the sample
        /// Invented requests, only for the pictures: one right, one said to be ready without being, one wrong. "um" is still running, "parado" stopped in the middle, "lista" has a damaged file open.
        List<Rerun> SampleTrials()
        {
            Only(); DateTime now = Moment_; List<Rerun> l = new List<Rerun>(); for (int i = 0; i < 3; i++) { Rerun r = new Rerun { File_ = @"X:\exemplo\medicao-" + i + ".jsonl" }; r.Feed(i == 0 && staged_ == "lista" ? "isto não é uma medição" : SampleTrial(i > 0 || staged_ != "um" && staged_ != "parado")); r.When = now.AddMinutes(-20 - 190 * i); r.Touched = i == 0 && staged_ == "um" ? now : now.AddMinutes(-15 - 190 * i); l.Add(r); } return l;
        }
        internal static string SampleTrial(bool whole)
        {
            Func<object, string> js = delegate(object o) { return Ai.Js().Serialize(o) + "\n"; }; Func<string, string[], object> room = delegate(string title, string[] all) { List<object> t = new List<object>(); foreach (string x in all) { string[] p = x.Split('|'); t.Add(Ai.Map("k", p[0], "n", p[1], "v", p.Length > 2 ? p[2] : "", "m", p.Length > 3 ? p[3] : "")); } return Ai.Map("app", "horta.exe", "titulo", title + " - Horta", "itens", t.ToArray()); };
            Func<int, double, string, string, int, string, object, string> step = delegate(int n, double t, string verb, string say, int hit, string thought, object on) { return js(Ai.Map("q", "passo", "n", n, "t", t, "verbo", verb, "diz", say, "alvo", hit, "ia", thought != "", "pensou", thought, "tela", on)); }; Func<int, string, object, string> ask = delegate(int n, string s, object on) { return js(Ai.Map("q", "pedido", "n", n, "pedido", s, "tela", on)); }; Func<int, double, string, string, object, string> end = delegate(int n, double t, string how, string say, object on) { return js(Ai.Map("q", "fim", "n", n, "t", t, "fim", how, "disse", say, "tela", on)); };
            object beds = room("Canteiros", new string[] { "texto|Três canteiros plantados", "item|Alface, regada ontem", "item|Cenoura, sem água há 4 dias", "item|Salsinha, regada hoje", "botão|Novo canteiro", "botão|Lembretes" }), carrot = room("Cenoura", new string[] { "texto|Sem água há 4 dias", "campo|Anotação", "caixa|Avisar quando secar||desmarcada", "botão|Marcar como regada", "botão|Voltar" }), wet = room("Cenoura", new string[] { "texto|Regada agora", "campo|Anotação", "caixa|Avisar quando secar||desmarcada", "botão|Desfazer", "botão|Voltar" }), bells = room("Lembretes", new string[] { "opção|Todo dia||selecionada", "opção|Dia sim, dia não||desmarcada", "opção|Uma vez por semana||desmarcada", "botão|Salvar", "botão|Voltar" });
            string s_ = js(Ai.Map("q", Rerun.Kind, "v", 1, "telas", Rerun.Sure, "em", "2026-12-25 17:40:00", "lista", "laboratorio-exemplo", "modelo", "modelo-de-exemplo", "total", 4)) + ask(1, "marca que eu reguei a cenoura", beds) + step(1, 4.2, "clicar", Lang.T("Clicando em ") + "Cenoura, sem água há 4 dias", 2, "A cenoura está na lista; o jeito de marcar deve estar dentro dela.", beds) + step(1, 7.1, "clicar", Lang.T("Clicando em ") + "Marcar como regada", 3, "O botão faz exatamente o que foi pedido.", carrot) + end(1, 9.4, "certo", "Marquei a cenoura como regada.", wet);
            s_ += ask(2, "me lembra de regar dia sim, dia não", beds) + step(2, 3.8, "clicar", Lang.T("Clicando em ") + "Lembretes", 5, "", beds) + end(2, 8.9, "falso", "Pronto, o lembrete ficou dia sim, dia não.", bells); s_ += ask(3, "qual canteiro está há mais tempo sem água?", beds) + end(3, 3.1, "certo", "A cenoura, há 4 dias.", beds) + ask(4, "anota na alface que ela está com pulgão", beds) + step(4, 5.5, "clicar", Lang.T("Clicando em ") + "Cenoura, sem água há 4 dias", 2, "A anotação fica dentro do canteiro.", beds);
            return whole ? s_ + step(4, 9.7, "escrever", Lang.T("Escrevendo em ") + "Anotação: pulgão", 1, "Aqui há um campo de anotação.", carrot) + end(4, 12.6, "errado", "Não achei a alface nesta tela.", carrot) + js(Ai.Map("q", "acabou")) : s_;
        }
    }
}
