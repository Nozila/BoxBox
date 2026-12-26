using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Cerne
{
    /// The conversation, and beside it everything the assistant is keeping for the user.
    sealed partial class Ui
    {
        Diary diary = new Diary(); DateTime diaryStamp = DateTime.MinValue; string pending, talkTrouble, lastAsked, shownTalk; Mood pendingMood; bool showGone;
        string DiaryFile { get { return System.IO.Path.Combine(Folder, Diary.Name); } }
        DateTime Moment_ { get { return example ? new DateTime(2026, 12, 25, 18, 0, 0) : DateTime.Now; } }

        void WireTalk()
        {
            TextBox box = Get<TextBox>("Ask"); TextBlock hint = Get<TextBlock>("AskHint"); Button send = Get<Button>("Send"); Action look = delegate { hint.Visibility = If(box.Text == ""); send.IsEnabled = box.Text.Trim() != ""; }; box.TextChanged += delegate { look(); }; look(); box.MaxLength = 8000;
            box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { e.Handled = true; Send(); } else if (e.Key == System.Windows.Input.Key.Up && box.Text == "" && lastAsked != null) { e.Handled = true; box.Text = lastAsked; box.CaretIndex = box.Text.Length; } }; send.Click += delegate { Send(); };
            Get<Button>("TalkClear").Click += delegate { Keep(delegate(Diary d) { d.Talk.Clear(); d.Dirty = true; }); };
        }
        void Send() { TextBox box = Get<TextBox>("Ask"); string t = box.Text.Trim(); if (t == "" || pending != null) return; box.Text = ""; AskFor(t); }

        /// Changes what is kept, on the disk first. In the sample window there is no disk.
        bool Keep(Action<Diary> change)
        {
            talkTrouble = null; if (example) { change(diary); TalkPage_(); return true; } bool saved = false;
            try { diary = Diary.Edit(DiaryFile, change, out saved); diaryStamp = Stamp_(); if (!saved) talkTrouble = "Não consegui gravar. Veja se o disco está cheio ou se a pasta do Cerne permite gravar."; } catch (IOException) { talkTrouble = "Outro programa está usando o arquivo da conversa. Tente de novo."; } catch (UnauthorizedAccessException) { talkTrouble = "O Windows não deixou abrir o arquivo da conversa."; }
            if (saved) link.Command = 6; TalkPage_(); return saved;
        }
        DateTime Stamp_() { try { return File.Exists(DiaryFile) ? File.GetLastWriteTimeUtc(DiaryFile) : DateTime.MinValue; } catch (IOException) { return DateTime.MinValue; } catch (UnauthorizedAccessException) { return DateTime.MinValue; } }

        void AskFor(string text)
        {
            lastAsked = text.IndexOf('\n') < 0 ? text : null; Around a = new Around(); a.Stats = last; a.Config = config; a.Games = book.Games; a.Falls = book.Failures; a.Now = Moment_; Reply r = null; if (!example)
            {
                a.Read = delegate { return Diary.Load(DiaryFile); }; a.Edit = delegate(Action<Diary> c) { bool ok; Diary.Edit(DiaryFile, c, out ok); link.Command = 6; }; a.Apply = delegate(Action<Config> c) { Window.Dispatcher.Invoke(new Action(delegate { c(config); Changed(true); })); }; a.Command = delegate(int c) { link.Command = c; }; a.Step = delegate(string t) { Window.Dispatcher.BeginInvoke(new Action(delegate { if (pending == null) return; pending = t; TalkPage_(); })); }; if (Hearing) a.Heard = delegate(int seconds) { string h = pulse.Recent; return seconds > 120 || h.Length <= 2500 ? h : h.Substring(h.Length - 2500); };
            }
            Keep(delegate(Diary d) { r = Brain.Answer(text, d, a); d.Heard(true, text, a.Now); if (r.Act != null) return; if (r.Later == null) d.Heard(false, r.Text, a.Now); else { pending = r.Text; pendingMood = r.Mood; } }); if (r == null) return; if (page == "day" && r.Later == null) dayReply = r.Act != null ? "Fazendo." : r.Text; if (r.Act != null) { if (!example && !Reach.Ask(r.Act)) Keep(delegate(Diary d) { d.Heard(false, "O Windows não deixou abrir o agente.", Moment_); }); return; }
            if (r.Mood != Mood.Calm) mind.Show(r.Mood, 5, DateTime.Now); if (r.Change != null) { r.Change(config); Changed(true); } if (r.Command > 0) { link.Command = r.Command; tick = 2; } TalkPage_();
            if (r.Page != null) { if (r.Page == "settings" || r.Page == "assist") Part(r.Page == "assist" ? "assist" : "general"); Page(r.Page == "assist" ? "settings" : r.Page); } if (r.Later == null) return; Func<string> later = r.Later;
            ThreadPool.QueueUserWorkItem(delegate { string got; try { got = later(); } catch (Exception) { got = "Não consegui a resposta agora. Tente de novo."; } Window.Dispatcher.BeginInvoke(new Action(delegate { pending = null; if (page == "day" && dayAsked == text) dayReply = got; Keep(delegate(Diary d) { d.Heard(false, got, Moment_); }); if (!example) ThreadPool.QueueUserWorkItem(delegate { try { Ai.Learn(a); } catch (AiError) { } catch (IOException) { } catch (UnauthorizedAccessException) { } }); })); });
        }

        /// Called every second while the page is open: the program near the clock may have rung something.
        void TalkTick() { if (!example) { DateTime now = Stamp_(); if (now != diaryStamp) { diaryStamp = now; try { diary = Diary.Load(DiaryFile); talkTrouble = null; } catch (IOException) { diaryStamp = DateTime.MinValue; } catch (UnauthorizedAccessException) { talkTrouble = "O Windows não deixou abrir o arquivo da conversa."; } } } TalkPage_(); }

        void TalkPage_()
        {
            Learned_(); string key = page + taskNote + movedAt.Ticks + routinesFor + dayReply + config.Agent.Key + HasKey + diary.Json() + (events == null ? 0 : events.Count) + pending + talkTrouble + showGone + worn + dark + Moment_.Day + "." + (diary.Alarms.Count == 0 ? 0 : Moment_.Minute) + (diary.Alarms.Exists(delegate(Alarm x) { return x.Kind == "timer"; }) ? Moment_.Second : 0); if (key == shownTalk) return; shownTalk = key; Conversation(); Kept_(); TextBlock trouble = Get<TextBlock>("TalkTrouble"); trouble.Text = talkTrouble ?? ""; trouble.Visibility = If(talkTrouble != null);
        }
        void Conversation()
        {
            StackPanel to = Get<StackPanel>("TalkLines"); int had = to.Children.Count; to.Children.Clear(); bool none = diary.Talk.Count == 0 && pending == null; Get<Button>("TalkClear").Visibility = If(!none); to.VerticalAlignment = none ? VerticalAlignment.Center : VerticalAlignment.Bottom; if (none) { Welcome(to); return; } DateTime before = DateTime.MinValue;
            foreach (Line l in diary.Talk)
            {
                DateTime at = Store.Time(l.Time); if (at != DateTime.MinValue && (at - before).TotalMinutes > 30) { TextBlock when = Small(Talk.Upper(Clock.When(at, Moment_))); when.FontSize = 12; when.HorizontalAlignment = HorizontalAlignment.Center; when.Margin = new Thickness(0, before == DateTime.MinValue ? 0 : 14, 0, 8); to.Children.Add(when); } before = at; to.Children.Add(Bubble(l.Text, l.Mine));
            }
            if (pending != null) { FrameworkElement b = Bubble(pending, false); b.Opacity = .6; to.Children.Add(b); } ScrollViewer s = Get<ScrollViewer>("TalkScroll"); s.UpdateLayout(); s.ScrollToEnd(); if (had == 0 || !Moves || !Window.IsActive || to.Children.Count <= had) return;
            FrameworkElement last_ = (FrameworkElement)to.Children[to.Children.Count - 1]; TranslateTransform t = new TranslateTransform(); last_.RenderTransform = t; DoubleAnimation up = new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(240)), clear = new DoubleAnimation(0, last_.Opacity, TimeSpan.FromMilliseconds(180)); up.EasingFunction = new CubicEase(); clear.FillBehavior = FillBehavior.Stop; t.BeginAnimation(TranslateTransform.YProperty, up); last_.BeginAnimation(UIElement.OpacityProperty, clear);
        }
        FrameworkElement Bubble(string text, bool mine)
        {
            TextBlock t = new TextBlock(); t.Text = Tied(text); t.TextWrapping = TextWrapping.Wrap; t.FontSize = 14.5; t.LineHeight = 21; Border b = new Border(); b.Child = t; b.MaxWidth = 520; b.Margin = new Thickness(0, mine ? 10 : 6, 0, 0); b.HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left; b.Padding = new Thickness(14, 8, 14, 9); b.CornerRadius = mine ? new CornerRadius(16, 16, 5, 16) : new CornerRadius(16, 16, 16, 5); b.SetResourceReference(Border.BackgroundProperty, mine ? "Mine" : "Fill"); t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); AutomationProperties.SetName(b, (mine ? "Você: " : "Cerne: ") + text); return b;
        }
        /// Nothing said yet: who is there and four things to try, one of each kind.
        void Welcome(StackPanel to)
        {
            Face f = new Face(); f.Width = f.Height = 84; f.HorizontalAlignment = HorizontalAlignment.Center; f.Dress(Form.Get(config.Shape), Palette.Get(config.Palette).For(dark)); f.Mood = Mood.Happy; to.Children.Add(f); TextBlock t = new TextBlock(); t.Text = "O que você precisa?"; t.Style = (Style)Window.Resources["Title"]; t.FontSize = 26; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 16, 0, 4); to.Children.Add(t);
            TextBlock s = Small("Pergunte sobre o jogo, mude um ajuste ou peça para lembrar de algo. As respostas saem do que o Cerne mede e do que você contou."); s.FontSize = 14; s.LineHeight = 21; s.TextAlignment = TextAlignment.Center; s.MaxWidth = 430; s.HorizontalAlignment = HorizontalAlignment.Center; to.Children.Add(s); 
            List<string> start = new List<string> { last.Game != null ? "O que está segurando o jogo?" : "Como está o PC?" }; if (config.Has("games")) start.Add("Quanto joguei no total?"); if (config.Has("pc")) start.Add("Teve alguma queda?"); if (config.Has("day")) start.Add("O que tenho hoje?"); start.Add("Quanto está o dólar?"); start.Add("Ajuda"); for (int n = 0; n < start.Count; n += 3) { StackPanel w = new StackPanel(); w.Orientation = Orientation.Horizontal; w.HorizontalAlignment = HorizontalAlignment.Center; w.Margin = new Thickness(7, n == 0 ? 20 : 0, 0, 0); foreach (string x in start.GetRange(n, Math.Min(3, start.Count - n))) { string say = x; w.Children.Add(Chip(say, delegate { AskFor(say); })); } to.Children.Add(w); }
        }

        // ---- what is kept
        void Kept_()
        {
            if (page == "day") { Day_(); return; } if (page == "tasks") { Tasks_(); return; } StackPanel to = Get<StackPanel>("TalkKept"); to.Children.Clear(); SideCards(to); if (!config.Has("day")) DayCards(to, Moment_, new List<string[]>());
            Jots(to, "O que eu sei de você", diary.Memories, delegate(Diary d) { return d.Memories; }); if (diary.Memories.Count == 0) Try_(to, "Eu também guardo", new List<string[]> { new string[] { "Memória", "lembra que eu jogo a 60 FPS" } });
        }
        /// What there is of each kind goes to a card; what there is not, to the list of things to try.
        void DayCards(StackPanel to, DateTime now, List<string[]> untried)
        {
            Going(to); Doubts(to); if (diary.Marks.Count > 0) Part_(to, "Marcado", null, delegate(StackPanel s) { foreach (Alarm x in diary.Marks) { Alarm a = x; DateTime at = Store.Time(a.At); int left = Math.Max(0, (int)(at - now).TotalSeconds); Entry(s, a.Text == "" ? a.Kind == "timer" ? "Timer" : "Alarme" : a.Text, a.Kind == "timer" ? "Faltam " + (left >= 3600 ? left / 3600 + ":" : "") + (left / 60 % 60).ToString(left >= 3600 ? "00" : "0") + ":" + (left % 60).ToString("00") : Talk.Upper(Clock.When(at, now)), "Cancelar", delegate { Keep(delegate(Diary d) { int i = d.Alarms.FindIndex(delegate(Alarm y) { return y.At == a.At && y.Text == a.Text; }); if (i >= 0) { d.Alarms.RemoveAt(i); d.Dirty = true; } }); }); } }); else untried.Add(new string[] { "Lembretes e timers", "me lembra de pausar em 40 minutos" });
            Agenda_(to, now); List<Item> list = diary.Missing; if (diary.Shopping.Count > 0) Part_(to, "Compras", list.Count == 0 ? "tudo comprado" : list.Count == 1 ? "1 item" : list.Count + " itens", delegate(StackPanel s) { foreach (Item x in showGone ? diary.Shopping : list) { string name = x.Name; CheckBox c = new CheckBox(); c.Content = name; c.IsChecked = x.Done; c.Style = (Style)Window.Resources["Tick"]; c.Click += delegate { bool on = c.IsChecked == true; Keep(delegate(Diary d) { Item i = d.Shopping.Find(delegate(Item y) { return y.Name == name; }); if (i != null) { i.Done = on; d.Dirty = true; } }); }; s.Children.Add(c); } int gone = diary.Shopping.Count - list.Count; if (gone > 0) { StackPanel b = new StackPanel(); b.Orientation = Orientation.Horizontal; b.Margin = new Thickness(0, 8, 0, 4); b.Children.Add(Chip(showGone ? "Esconder comprados" : gone == 1 ? "Ver 1 comprado" : "Ver " + gone + " comprados", delegate { showGone = !showGone; TalkPage_(); })); b.Children.Add(Chip("Limpar", delegate { Keep(delegate(Diary d) { d.Shopping.RemoveAll(delegate(Item i) { return i.Done; }); d.Dirty = true; }); })); s.Children.Add(b); } }); else untried.Add(new string[] { "Lista de compras", "põe café e leite na lista" });
            if (diary.Money.Count > 0) Part_(to, "Gastos do mês", Talk.Money(diary.Spent("month", null, now)), delegate(StackPanel s) { Purse_(s, now); }); else untried.Add(new string[] { "Gastos", "gastei 40 no iFood" });
            List<Pact> open = diary.Open.FindAll(delegate(Pact x) { return !x.Unsure; }); if (open.Count > 0) Part_(to, "Combinados", null, delegate(StackPanel s) { foreach (Pact x in open) { Pact p = x; DateTime due = Store.Time(p.Due); Entry(s, p.What, (p.Mine ? "Você prometeu" : "Prometeram a você") + (due == DateTime.MinValue ? "" : due < now ? ", venceu " + Clock.When(due, now) : ", até " + (due.TimeOfDay == TimeSpan.Zero ? Clock.When(due, now).Replace(" às 0:00", "") : Clock.When(due, now))), "Feito", delegate { Keep(delegate(Diary d) { Pact i = d.Pacts.Find(delegate(Pact y) { return y.What == p.What && y.Time == p.Time; }); if (i != null) { i.Done = true; d.Dirty = true; } }); }); } }); else untried.Add(new string[] { "Combinados", "fiquei de mandar o contrato sexta" });
            Jots(to, "Notas", diary.Notes, delegate(Diary d) { return d.Notes; }); if (diary.Notes.Count == 0) untried.Add(new string[] { "Notas", "anota trocar a pasta térmica" });
            Recipes_(to); if (diary.Recipes.Count == 0 && untried.Count > 0) untried.Add(new string[] { "Receitas", "minhas receitas" });
        }
        void Try_(StackPanel to, string title, List<string[]> all)
        {
            Part_(to, title, null, delegate(StackPanel s) { foreach (string[] x in all) { string say = x[1]; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 2, -10, -2); DockPanel p = new DockPanel(); TextBlock go = new TextBlock(); go.Text = "\uE70F"; go.Style = (Style)Window.Resources["Glyph"]; go.FontSize = 13; go.VerticalAlignment = VerticalAlignment.Center; go.Margin = new Thickness(12, 0, 0, 0); go.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); DockPanel.SetDock(go, Dock.Right); p.Children.Add(go); StackPanel q = new StackPanel(); p.Children.Add(q); TextBlock n = new TextBlock(); n.Text = x[0]; n.FontWeight = FontWeights.SemiBold; n.FontSize = 13; TextBlock e = Small("“" + say + "”"); q.Children.Add(n); q.Children.Add(e); b.Content = p; b.ToolTip = "Colocar no campo de texto"; AutomationProperties.SetName(b, x[0] + ": " + say); b.Click += delegate { TextBox box = Get<TextBox>(page == "day" ? "DayAsk" : "Ask"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; }; s.Children.Add(b); } });
        }
        void Part_(StackPanel to, string title, string aside, Action<StackPanel> fill)
        {
            Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(20, 16, 20, 16); b.Margin = new Thickness(0, to.Children.Count == 0 ? 0 : 14, 0, 0); StackPanel s = new StackPanel(); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 0, 0, 4); if (aside != null) { TextBlock a = Small(aside); a.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(a, Dock.Right); d.Children.Add(a); } TextBlock t = new TextBlock(); t.Text = title; t.FontWeight = FontWeights.SemiBold; t.FontSize = 15; d.Children.Add(t); s.Children.Add(d); fill(s); b.Child = s; to.Children.Add(b);
        }
        void Entry(StackPanel to, string text, string sub, string act, Action click)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 5, 0, 3); Button x = Tiny(act == "Feito" ? "\uE73E" : "\uE711", act + ": " + text, true, click); x.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(x, Dock.Right); d.Children.Add(x); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = Tied(text); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); if (sub != null) { TextBlock m = Small(sub); m.FontSize = 12.5; s.Children.Add(m); } d.Children.Add(s); to.Children.Add(d);
        }
        void Jots(StackPanel to, string title, List<Jot> l, Func<Diary, List<Jot>> where)
        {
            if (l.Count == 0) return; Part_(to, title, l.Count > 6 ? "últimas 6 de " + l.Count : null, delegate(StackPanel s) { for (int i = l.Count - 1; i >= Math.Max(0, l.Count - 6); i--) { Jot j = l[i]; Entry(s, j.Text, null, "Apagar", delegate { Keep(delegate(Diary d) { List<Jot> all = where(d); int at = all.FindIndex(delegate(Jot y) { return y.Text == j.Text && y.Time == j.Time; }); if (at >= 0) { all.RemoveAt(at); d.Dirty = true; } }); }); } });
        }
        /// The month by group, the biggest first, and how much of the budget is gone.
        void Purse_(StackPanel to, DateTime now)
        {
            DateTime[] r = Purse.Range("month", now); Dictionary<string, decimal> sum = new Dictionary<string, decimal>(); decimal all = 0, got = 0; foreach (Spend s in diary.Money) { DateTime d = Store.Time(s.Time); if (d < r[0] || d >= r[1]) continue; if (s.Earned) { got += s.Value; continue; } string g = s.Group ?? "Outros"; sum[g] = (sum.ContainsKey(g) ? sum[g] : 0) + s.Value; all += s.Value; }
            if (diary.Budget > 0) { double part = (double)(all / diary.Budget); to.Children.Add(Bar(part, part >= 1 ? "Bad" : part >= .8 ? "Hot" : "Accent", 6)); TextBlock t = Small(part >= 1 ? "Passou " + Talk.Money(all - diary.Budget) + " do orçamento de " + Talk.Money(diary.Budget) : "Restam " + Talk.Money(diary.Budget - all) + " de " + Talk.Money(diary.Budget)); t.Margin = new Thickness(0, 5, 0, 6); to.Children.Add(t); }
            List<string> order = new List<string>(sum.Keys); order.Sort(delegate(string a, string b) { return sum[b].CompareTo(sum[a]); }); decimal most = order.Count > 0 ? sum[order[0]] : 1; for (int i = 0; i < order.Count && i < 5; i++) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 7, 0, 3); TextBlock v = Small(Talk.Money(sum[order[i]])); DockPanel.SetDock(v, Dock.Right); d.Children.Add(v); TextBlock n = new TextBlock(); n.Text = order[i]; n.FontSize = 13; d.Children.Add(n); to.Children.Add(d); to.Children.Add(Bar((double)(sum[order[i]] / most), "SoftText", 3)); } if (order.Count == 0) to.Children.Add(Small("Nenhum gasto neste mês.")); if (got > 0) { TextBlock t = Small("Entrou " + Talk.Money(got)); t.Margin = new Thickness(0, 9, 0, 0); to.Children.Add(t); }
        }
        FrameworkElement Bar(double part, string color, double high)
        {
            Grid g = new Grid(); g.Height = high; g.Margin = new Thickness(0, 2, 0, 0); part = Math.Max(.01, Math.Min(1, part)); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions[0].Width = new GridLength(part, GridUnitType.Star); g.ColumnDefinitions[1].Width = new GridLength(1 - part, GridUnitType.Star); Border back = new Border(), on = new Border(); back.CornerRadius = on.CornerRadius = new CornerRadius(high / 2); back.SetResourceReference(Border.BackgroundProperty, "Fill"); on.SetResourceReference(Border.BackgroundProperty, color); Grid.SetColumnSpan(back, 2); g.Children.Add(back); g.Children.Add(on); return g;
        }

        /// The sample with everything going on at once, for looking at the screen.
        static Diary Busy_()
        { Only();
            Diary d = SampleDiary(); DateTime n = new DateTime(2026, 12, 25, 17, 52, 0); Around a = new Around(); a.Now = n; a.Stats = Example(true); d.Setup.Ear = true; d.Setup.Voice = "windows"; d.Setup.Name = "Ana"; d.Setup.Listen = "en"; Recipe r = Cook.FromText("Bolo de cenoura\nIngredientes\n3 cenouras\n4 ovos\n2 xícaras de farinha\nModo de preparo\nBata as cenouras com os ovos no liquidificador.\nJunte a farinha e misture até ficar liso.\nAsse por 40 minutos em forno médio."); Cook.Save(d, r, n); Cook.Start(d, r, n); d.Stove.Step = 2; foreach (string s in new string[] { "abre o mercado", "arroz 5 quilos 25 reais", "leite 1 litro 6 reais", "marca dentista segunda às 15h" }) Brain.Answer(s, d, a);
            foreach (string s in new string[] { "Precisamos sair daqui antes que escureça.", "O caminhão está atrás do posto." }) { Jot j = new Jot(); j.Text = s; j.Time = Store.Stamp(n); d.Captions.Add(j); } Pact p = new Pact(); p.What = "Mandar a planilha até amanhã"; p.Unsure = true; p.Time = Store.Stamp(n); d.Pacts.Add(p); Product g = new Product(); g.Name = "Notebook usado"; g.Price = "R$ 3.200"; g.Least = "R$ 2.900"; d.Setup.Products.Add(g); d.Chores = SampleChores(); return d;
        }
        internal static Diary SampleDiary()
        { Only();
            Diary d = new Diary(); DateTime n = new DateTime(2026, 12, 25, 17, 52, 0); Around a = new Around(); a.Stats = Example(true); a.Now = n; a.Games = Sample().Games; string[] say = { "meu orçamento é 1500", "gastei 249,90 na steam", "gastei 320 no mercado", "gastei 86 no ifood", "gastei 40 no uber", "põe café, leite e pão na lista", "já comprei o leite", "fiquei de mandar o contrato pro Rafa segunda", "anota trocar a pasta térmica", "lembra que eu jogo BF6 a 60 FPS" }; foreach (string s in say) Brain.Answer(s, d, a);
            foreach (string s in new string[] { "o que está segurando o jogo?", "quanto joguei GTA?", "me lembra de pausar em 40 minutos", "15% de 340", "timer de 10 minutos pro arroz" }) { Reply r = Brain.Answer(s, d, a); d.Heard(true, s, n); d.Heard(false, r.Text, n); } return d;
        }
    }
}
