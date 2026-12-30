using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxBox
{
    /// Where a conversation starts, the list of the ones there are, and the page of what the agent remembers.
    sealed partial class Ui
    {
        // ---- the start
        /// Entering the conversation always begins here: nobody goes on talking inside an old subject without wanting to. What is still being answered, or was just answered from somewhere else, stays on the screen.
        void TalkHome(bool asked)
        {
            if (pending != null) return; Line end = diary.Talk.Count == 0 ? null : diary.Talk[diary.Talk.Count - 1]; bool now = asked && end != null && (Moment_ - Store.Time(end.Time)).TotalMinutes < 2 || !example && Reach.Busy || Heed != null; if (now && Heed != null) heeded = heed.Id; open_ = now ? null : Topic.Home; shownTalk = null;
        }
        /// Nothing said yet. The field is what matters, so it comes up under the greeting, bigger, and below it stand what can be asked and what is going on now. Everything there is real: what was not measured does not show.
        void Welcome(StackPanel to)
        {
            int h = Moment_.Hour; string name = !string.IsNullOrEmpty(diary.Setup.Nick) ? diary.Setup.Nick : (diary.Setup.Name ?? "").Split(' ')[0], hi = h < 5 || h > 17 ? Lang.T("Boa noite") : h < 12 ? Lang.T("Bom dia") : Lang.T("Boa tarde"); Say("HelloText", hi + (name == "" ? "" : ", " + name)); Say("HelloSub", last.Game != null ? last.Game + Lang.T(" está aberto. O que você precisa?") : Lang.T("O que a gente faz agora?"));
            Grid g = new Grid(); foreach (double w in new double[] { 1, 0, 1 }) { ColumnDefinition c = new ColumnDefinition(); c.Width = w == 0 ? new GridLength(36) : new GridLength(1, GridUnitType.Star); g.ColumnDefinitions.Add(c); } StackPanel left = new StackPanel(), right = new StackPanel(); Grid.SetColumn(right, 2); g.Children.Add(left); g.Children.Add(right); to.Children.Add(g);
            List<string[]> ask = new List<string[]>(); if (config.Has("agent")) { if (HasKey) { ask.Add(new string[] { "\uE70F", Lang.T("Desenha uma gota de água no Paint") }); ask.Add(new string[] { "\uE719", Lang.T("Compara os preços da RTX 5070") }); } else ask.Add(new string[] { "\uE714", Lang.T("Abre o YouTube e pesquisa lofi") }); ask.Add(new string[] { "\uE8B7", Lang.T("Organiza minha pasta Downloads por tipo") }); } if (config.Has("day")) ask.Add(new string[] { "\uE787", Lang.T("Me lembra de beber água em 40 minutos") }); if (ask.Count < 4) ask.Add(new string[] { "\uE767", Lang.T("Coloca o volume em 30") });
            Head_(left, Lang.T("Peça assim")); foreach (string[] x in ask) { string say = x[1]; Offer(left, x[0], say, null, null, delegate { TextBox box = Get<TextBox>("Ask"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; }); }
            Head_(right, Lang.T("Agora")); int n = 0; foreach (Topic x in Digs.Halves(diary, Moment_)) { if (n == 2) break; string id = x.Id; Offer(right, "\uE72C", x.Name, x.Deed.Half, "Hot", delegate { GoTalk(id); }); n++; }
            Alarm next = null; foreach (Alarm x in diary.Marks) if (Store.Time(x.At) > Moment_ && (next == null || string.CompareOrdinal(x.At, next.At) < 0)) next = x; if (next != null) Offer(right, "\uE823", next.Text == "" ? next.Kind == "timer" ? "Timer" : Lang.T("Alarme") : Talk.Upper(next.Text), Talk.Upper(Clock.When(Store.Time(next.At), Moment_)), null, delegate { AskFor(Lang.T("O que tenho hoje?")); });
            if (last.CpuTemp > 0 || last.TotalGb > 0) Offer(right, "\uE7F8", last.CpuTemp > 0 ? Lang.T("Processador a ") + last.CpuTemp.ToString("0") + " °C" + (last.GpuTemp > 0 ? Lang.T(", placa a ") + last.GpuTemp.ToString("0") + " °C" : "") : Lang.T("Este computador"), last.TotalGb > 0 ? last.FreeGb.ToString("0.0", Lang.Culture) + Lang.T(" de ") + last.TotalGb.ToString("0.0", Lang.Culture) + Lang.T(" GB de memória livres") : null, null, delegate { AskFor(Lang.T("Como está o PC?")); });
            Offer(right, "\uE946", Lang.T("Tudo o que eu sei fazer"), Lang.T("Exemplos por assunto"), null, delegate { AskFor(Lang.T("Ajuda")); });
        }
        void Head_(StackPanel to, string text) { TextBlock t = Small(text); t.FontSize = 13.5; t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(2, 0, 0, 6); to.Children.Add(t); }
        void Offer(StackPanel to, string glyph, string text, string sub, string tone, Action click)
        {
            to.Children.Add(Rule()); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, sub == null ? 13 : 9, 10, sub == null ? 13 : 10); b.Margin = new Thickness(-8, 2, -8, 2); DockPanel p = new DockPanel(); TextBlock g = new TextBlock(); g.Text = glyph; g.Style = (Style)Window.Resources["Glyph"]; g.FontSize = 17; g.Margin = new Thickness(0, 0, 14, 0); g.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); DockPanel.SetDock(g, Dock.Left); p.Children.Add(g);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = text; t.FontSize = 14.5; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); if (sub != null) { TextBlock v = Small(sub); v.FontSize = 12.5; v.Margin = new Thickness(0, 1, 0, 0); if (tone != null) v.SetResourceReference(TextBlock.ForegroundProperty, tone); s.Children.Add(v); } p.Children.Add(s); b.Content = p; b.ToolTip = text; AutomationProperties.SetName(b, text + (sub == null ? "" : ", " + sub)); b.Click += delegate { click(); }; to.Children.Add(b);
        }
        bool? homely; // the start screen is up: the same field serves both, and only changes place and size
        void Homely(bool on)
        {
            if (homely == on) return; homely = on; Get<Border>("TalkPlate").Visibility = Get<DockPanel>("TalkHead").Visibility = If(!on); Get<DockPanel>("Hello").Visibility = If(on); StackPanel box = Get<StackPanel>("TalkBox"); DockPanel.SetDock(box, on ? Dock.Top : Dock.Bottom); box.Margin = on ? new Thickness(24, 0, 24, 0) : new Thickness(18, 8, 18, 18); Get<TextBox>("Ask").MinHeight = on ? 84 : 40; Get<TextBox>("Ask").FontSize = Get<TextBlock>("AskHint").FontSize = on ? 17 : 15.5; box.MaxWidth = on ? double.PositiveInfinity : 1000; Get<StackPanel>("TalkLines").MaxWidth = on ? double.PositiveInfinity : 988; /* long lines are hard to read, and what was said would end far from the answer */ Get<StackPanel>("TalkLines").Margin = on ? new Thickness(32, 30, 32, 8) : new Thickness(24, 8, 24, 8);
        }
        // ---- what is being heard, while it is being said
        readonly Overheard over_ = new Overheard(); string hintWas;
        /// The words show up in the field itself as they are recognized, and the bars move with the voice: that is how somebody knows they are being heard.
        void Heard_(bool on, string heard, bool meant, bool open, double level)
        {
            StackPanel bars = Get<StackPanel>("MicBars"); if (bars.Children.Count == 0) for (int i = 0; i < 5; i++) { Border b = new Border(); b.Width = 3; b.Height = 4; b.CornerRadius = new CornerRadius(1.5); b.Margin = new Thickness(1.5, 0, 1.5, 0); b.VerticalAlignment = VerticalAlignment.Center; b.SetResourceReference(Border.BackgroundProperty, "Accent"); bars.Children.Add(b); }
            bars.Visibility = If(on); double[] shape = { .55, .8, 1, .75, .5 }; for (int i = 0; i < 5; i++) ((Border)bars.Children[i]).Height = 4 + 16 * Math.Min(1, Math.Sqrt(Math.Max(0, level)) * 1.6) * shape[i];
            TextBlock hint = Get<TextBlock>("AskHint"); if (hintWas == null) hintWas = hint.Text; heard = over_.Show(Get<TextBox>("Ask").Text, heard, meant, open, DateTime.Now); bool live = on && heard != null; string say = live ? heard : hintWas; if (hint.Text != say && (live || hint.Text != Lang.T("Solte para anexar"))) { hint.Text = say; hint.SetResourceReference(TextBlock.ForegroundProperty, live ? "Text" : "SoftText"); }
        }

        // ---- the conversations there are
        string seek = "", pastLost; Digs.Shelf shelf; bool shelving; Line sought; // shelf: the lines that already left the diary, read when somebody searches; sought: the one that was found and clicked, for the conversation to open on it
        void WirePast()
        {
            TextBox box = Get<TextBox>("PastFind"); TextBlock hint = Get<TextBlock>("PastHint"); Button no = Get<Button>("PastClear"); box.TextChanged += delegate { hint.Visibility = If(box.Text == ""); no.Visibility = If(box.Text != ""); seek = box.Text.Trim(); PastList(); }; no.Click += delegate { box.Text = ""; box.Focus(); };
            box.GotKeyboardFocus += delegate { string at = Folder; if (example || shelving || shelf != null && shelf.Size == Past.Size(at)) return; shelving = true; ThreadPool.QueueUserWorkItem(delegate { string shut = Unread.Among(at, Past.Name); Digs.Shelf s = shut == null ? Digs.Read(at) : null; Window.Dispatcher.BeginInvoke(new Action(delegate { shelving = false; pastLost = shut; shelf = s; /* one that did not open is asked again at the next search */ if (seek != "") PastList(); })); }); }; box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Escape && box.Text != "") { e.Handled = true; box.Text = ""; } };
        }
        /// The last thing said in it.
        string Glimpse(string id) { Line end = diary.Talk.FindLast(delegate(Line l) { return (l.Topic ?? Topic.Day) == id && !string.IsNullOrEmpty(l.Text); }); List<Digs.Said> old; if (end == null && shelf != null && shelf.All.TryGetValue(id, out old)) end = old[old.Count - 1].Line; return end == null ? "" : Told_(end, null); }
        static string Told_(Line l, string what) { return (l.Mine ? Lang.T("Você: ") : "") + (what == null ? Spot.Short((l.Text ?? "").Replace('\n', ' '), 120) : Digs.Piece(l.Text, what)); }
        static string Age(DateTime at, DateTime now) { double d = (now.Date - at.Date).TotalDays; return d < 1 ? Lang.T("Hoje") : d < 2 ? Lang.T("Ontem") : d < 7 ? Lang.T("Últimos 7 dias") : d < 30 ? Lang.T("Últimos 30 dias") : Lang.T("Mais antigas"); }
        void PastList()
        {
            StackPanel to = Get<StackPanel>("PastList"); Glide.Clear(to); if (Blind_) { FrameworkElement f = Failed_(Lang.T("As conversas não abriram"), Lang.T("Nada foi apagado. Eu tento de novo sozinho.")); f.Margin = new Thickness(10, 10, 10, 0); to.Children.Add(f); return; } if (Waits_) { TextBlock t = Small(Lang.T("Lendo as conversas…")); t.Margin = new Thickness(10, 10, 10, 0); to.Children.Add(t); return; }
            string here = Here, group = null; int n = 0; Action<string> head = delegate(string s) { if (s != group) to.Children.Add(Group_(s, group == null)); group = s; }; if (seek != "") { Found_(to, here, head); return; }
            List<Topic> half = Digs.Halves(diary, Moment_); foreach (Topic x in half) { if (n == 4) break; string id = x.Id; head(Lang.T("Ficou pela metade")); to.Children.Add(TopicRow(x, Glimpse(id), id == here, delegate { GoTalk(id); })); n++; } if (half.Count > n) half.RemoveRange(n, half.Count - n);
            foreach (Topic x in Recent(500)) { if (half.Contains(x)) continue; string id = x.Id; head(Age(Store.Time(x.Time), Moment_)); to.Children.Add(TopicRow(x, Glimpse(id), id == here, delegate { GoTalk(id); })); n++; }
            Line quick = diary.Talk.FindLast(delegate(Line x) { return (x.Topic ?? Topic.Day) == Topic.Day; }); if (quick != null) { head(Lang.T("Sem assunto")); Topic y = new Topic(); y.Id = Topic.Day; y.Name = Topic.Title(diary, null); y.Time = quick.Time; to.Children.Add(TopicRow(y, Glimpse(Topic.Day), here == Topic.Day, delegate { GoTalk(Topic.Day); })); n++; }
            if (n > 0) return; TextBlock none = Small(Lang.T("Cada assunto vira uma conversa aqui. Quando você volta a ele, mesmo dias depois, continua na mesma.")); none.LineHeight = 19; none.Margin = new Thickness(10, 10, 10, 0); to.Children.Add(none);
        }
        /// What was found: one click opens the conversation on the sentence that has the words, also when it had already left the list.
        void Found_(StackPanel to, string here, Action<string> head)
        {
            List<Digs.Hit> hits = Digs.Find(diary, shelf, seek); foreach (Digs.Hit x in hits)
            {
                Digs.Hit h = x; string id = h.Topic.Id; head(id == Topic.Day ? Lang.T("Sem assunto") : Age(Store.Time(h.Topic.Time), Moment_)); to.Children.Add(TopicRow(h.Topic, Told_(h.Line, seek), id == here, delegate { if (h.Old != null && !Keep(delegate(Diary d) { Digs.Revive(d, h); })) return; GoTalk(id); sought = h.Line; shownTalk = null; TalkPage_(); }));
            }
            string more = shelving ? Lang.T("Procurando também nas conversas antigas…") : pastLost != null ? Lang.T("Só procurei nas conversas recentes. ") + pastLost : hits.Count == 0 ? Lang.T("Nada com “") + seek + "”." : null; if (more == null) return; TextBlock t = Note_(more, pastLost != null && !shelving ? "Hot" : null); t.Margin = new Thickness(10, 10, 10, 0); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); to.Children.Add(t);
        }
        TextBlock Group_(string name, bool top) { TextBlock t = Small(name); t.FontSize = 12; t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(10, top ? 4 : 18, 10, 4); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); return t; }
        /// The subject, the last thing said in it, when, and whether something was left halfway.
        Button TopicRow(Topic x, string see, bool on, Action click)
        {
            Topic y = x; DateTime at = Store.Time(x.Time); Musing m = Heed; bool busy = m != null && m.Live && m.Kept && x.Id == (pending != null && pendingOf != null ? Topic.Of(diary, pendingOf) : Topic.Now(diary)); string half = busy ? m.State == Musing.Answering ? Lang.T("Respondendo") : Lang.T("Pensando…") : x.Deed == null ? null : x.Deed.Half; bool today = (Moment_.Date - at.Date).TotalDays < 2; string when = at == DateTime.MinValue ? "" : today && half != null && !busy && at.Date != Moment_.Date ? Lang.T("Ontem") /* the group of the unfinished ones does not say the day: an hour alone would be of today */ : today ? Clock.Hour(at) : (Moment_ - at).TotalDays < 7 ? Up_(at.ToString("ddd", Lang.Culture).TrimEnd('.')) : at.ToString(Lang.F("dd/MM"), Lang.Culture);
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, 8, 10, 9); b.Margin = new Thickness(0, 1, 0, 1); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; StackPanel s = new StackPanel(); DockPanel p = new DockPanel(); TextBlock w = Small(when); w.FontSize = 12; w.VerticalAlignment = VerticalAlignment.Center; w.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(w, Dock.Right); p.Children.Add(w);
            TextBlock t = new TextBlock(); t.Text = x.Name; t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; t.FontSize = 14; t.FontWeight = FontWeights.SemiBold; p.Children.Add(t); s.Children.Add(p); if (!string.IsNullOrEmpty(see)) { TextBlock v = Small(see); v.FontSize = 12.5; v.TextTrimming = TextTrimming.CharacterEllipsis; v.TextWrapping = TextWrapping.NoWrap; v.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(v); } if (half != null) { TextBlock v = Small(half); v.FontSize = 12.5; v.FontWeight = FontWeights.SemiBold; v.SetResourceReference(TextBlock.ForegroundProperty, busy ? "Text" : "Hot"); v.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(v); }
            b.Content = s; if (on) b.SetResourceReference(Control.BackgroundProperty, "Fill"); AutomationProperties.SetName(b, x.Name + (half == null ? "" : ", " + half) + (on ? Lang.T(", aberta") : "")); b.Click += delegate { click(); }; b.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; TopicMenu(y.Id, b, true); }; b.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Delete || e.Key == System.Windows.Input.Key.Apps) { e.Handled = true; TopicMenu(y.Id, b, false); } }; return b;
        }

        // ---- what it remembers
        string mindSeek = "", mindNote; Jot mindEdit; bool mindAll;
        void WireMind()
        {
            TextBox box = Get<TextBox>("MindAsk"); TextBlock hint = Get<TextBlock>("MindHint"); Button add = Get<Button>("MindSend"); Action look = delegate { hint.Visibility = If(box.Text == ""); add.IsEnabled = box.Text.Trim() != ""; }; box.TextChanged += delegate { look(); }; look(); box.MaxLength = 300;
            Action send = delegate { string t = box.Text.Trim(); if (t == "") return; if (Keep(delegate(Diary d) { Brain.Learn(d, t, Moment_); })) { box.Text = ""; mindNote = null; } else mindNote = talkTrouble; shownTalk = null; TalkPage_(); }; box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; send(); } }; add.Click += delegate { send(); };
            TextBox find = Get<TextBox>("MindFind"); TextBlock fh = Get<TextBlock>("MindFindHint"); find.TextChanged += delegate { fh.Visibility = If(find.Text == ""); mindSeek = find.Text.Trim(); mindAll = false; Mind_(); };
        }
        /// Made after the rest of the window, because the folded ones need its styles.
        void WireMindFine_()
        {
            StackPanel fine = Rack_(Get<StackPanel>("MindFine"), Lang.T("De vez em quando"), null); mindSkills = new StackPanel(); mindCall = new StackPanel();
            Tuck_(fine, "learned", "\uE7BE", Lang.T("Os caminhos que ele guardou e repete em segundos, sem gastar IA."), delegate { return routines.Count == 0 ? Lang.T("Nada ainda") : Count(routines.Count, Lang.T("tarefa"), Lang.T("tarefas")); }, mindSkills);
            Tuck_(fine, "call", "\uE99A", Lang.T("O atalho, o que ele faz por você e quem pensa por ele."), delegate { return config.Agent.Key == 0 ? null : Hud.Say(config.Agent.Key); }, mindCall);
        }
        StackPanel mindSkills, mindCall;
        void Mind_()
        {
            StackPanel left = Get<StackPanel>("MindLeft"), right = Get<StackPanel>("MindRight"); Glide.Clear(left); Glide.Clear(right); right.Visibility = If(!Blind_); if (Blind_) { Say("MindTitle", Lang.T("Não consegui abrir a memória")); Say("MindText", Lang.T("O que eu já sabia continua no disco.")); Get<TextBlock>("MindReply").Visibility = Get<Grid>("MindSeek").Visibility = Get<WrapPanel>("MindIdeas").Visibility = Visibility.Collapsed; Blinded_(left, Lang.T("O que eu sei de você")); return; } int n = diary.Memories.Count, know = n + (string.IsNullOrEmpty(S_.Name) ? 0 : 1) + (string.IsNullOrEmpty(diary.City) ? 0 : 1); /* the name and the city are below in this page: it does know them */ Say("MindTitle", know == 0 ? Lang.T("Ainda não sei nada de você") : know == 1 ? Lang.T("Sei 1 coisa de você") : Lang.T("Sei ") + know + Lang.T(" coisas de você")); Say("MindText", Lang.T("É isto que o agente leva em conta antes de responder. Fica neste computador, e você corrige ou apaga o que quiser.")); Say("MindReply", mindNote ?? talkTrouble ?? ""); Get<TextBlock>("MindReply").Visibility = If(mindNote != null || talkTrouble != null); Get<Grid>("MindSeek").Visibility = If(n > 8 || mindSeek != "");
            string[] ideas = { Lang.T("Prefiro respostas curtas"), Lang.T("Minha conta principal da Steam é a primeira"), Lang.T("Trabalho das 9h às 18h") }; Action<string> put = delegate(string say) { TextBox box = Get<TextBox>("MindAsk"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; };
            WrapPanel chips = Get<WrapPanel>("MindIdeas"); Glide.Clear(chips); if (n > 0) foreach (string x in ideas) { string say = x; if (!diary.Memories.Exists(delegate(Jot j) { return Talk.Plain(j.Text ?? "").Contains(Talk.Plain(say)); })) { Button b = Chip(say, delegate { put(say); }); b.ToolTip = Lang.T("Colocar no campo de texto"); chips.Children.Add(b); } } chips.Visibility = If(chips.Children.Count > 0);
            string p = Talk.Plain(mindSeek); List<Jot> l = diary.Memories.FindAll(delegate(Jot j) { return p == "" || Talk.Plain(j.Text ?? "").Contains(p); }); l.Sort(delegate(Jot a, Jot b) { return string.CompareOrdinal(b.Time, a.Time); }); int most = mindAll ? l.Count : Math.Min(20, l.Count);
            if (l.Count > 0) Part_(left, Lang.T("O que eu sei de você"), most < l.Count ? most + Lang.T(" de ") + l.Count : null, delegate(StackPanel s) { for (int i = 0; i < most; i++) { if (i > 0) s.Children.Add(Rule()); Memory_(s, l[i]); } if (most < l.Count) { Button b = Chip(Lang.T("Mostrar todas"), delegate { mindAll = true; Mind_(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 12, 0, 2); s.Children.Add(b); } });
            else Part_(left, n > 0 ? Lang.T("Nada com “") + mindSeek + "”" : Lang.T("Comece por uma destas"), null, delegate(StackPanel s) { if (n > 0) { s.Children.Add(Small(Lang.T("Tente outra palavra, ou apague a busca para ver tudo."))); return; } WrapPanel first = new WrapPanel(); first.Margin = new Thickness(0, 10, 0, 6); foreach (string x in ideas) { string say = x; Button b = Chip(say, delegate { put(say); }); b.ToolTip = Lang.T("Colocar no campo de texto"); first.Children.Add(b); } s.Children.Add(first); });
            CheckBox learn = new CheckBox(), old = new CheckBox(); learn.IsChecked = S_.Remember; old.IsChecked = S_.Past; AutomationProperties.SetName(learn, Lang.T("Aprender sozinho nas conversas")); AutomationProperties.SetName(old, Lang.T("Guardar as conversas antigas")); learn.Click += delegate { bool v = learn.IsChecked == true; Set(delegate(Habits h) { h.Remember = v; }); }; old.Click += delegate { bool v = old.IsChecked == true; Set(delegate(Habits h) { h.Past = v; }); };
            Part_(n < 5 ? left : right, Lang.T("O que ele pode guardar"), null, delegate(StackPanel s) { s.Children.Add(Line(Lang.T("Aprender sozinho"), Lang.T("Depois de uma conversa, guarda o que vale para as próximas. Precisa de uma IA."), learn)); s.Children.Add(Rule()); s.Children.Add(Line(Lang.T("Guardar conversas antigas"), Lang.T("Para achar o que foi dito meses atrás."), old)); });
            Hearing_(right); if (!config.Has("day")) DayCards(right, Moment_, new List<string[]>()); right.Visibility = If(right.Children.Count > 0); mindSkills.Children.Clear(); Skills_(mindSkills); Call_(mindCall); Tucks_();
        }
        /// One thing it knows, that can be put right where it stands.
        void Memory_(StackPanel to, Jot x)
        {
            Jot j = x; Action<Action<Diary, int>> at = delegate(Action<Diary, int> f) { mindEdit = null; Keep(delegate(Diary d) { int i = d.Memories.FindIndex(delegate(Jot y) { return y.Text == j.Text && y.Time == j.Time; }); if (i >= 0) { f(d, i); d.Dirty = true; } }); shownTalk = null; TalkPage_(); };
            if (mindEdit != null && mindEdit.Text == j.Text && mindEdit.Time == j.Time)
            {
                DockPanel e_ = new DockPanel(); e_.Margin = new Thickness(0, 8, 0, 8); TextBox box = new TextBox(); box.Text = j.Text; box.MaxLength = 300; box.TextWrapping = TextWrapping.Wrap; box.FontSize = 14; box.Padding = new Thickness(12, 8, 12, 9); AutomationProperties.SetName(box, Lang.T("Corrigir a memória")); Action save = delegate { string t = box.Text.Trim(); if (t == "" || t == j.Text) { mindEdit = null; Mind_(); return; } at(delegate(Diary d, int i) { Brain.Correct(d, i, t, Moment_); }); };
                Button ok = Act(Lang.T("Guardar"), save), no = Act(Lang.T("Cancelar"), delegate { mindEdit = null; Mind_(); }); ok.Margin = no.Margin = new Thickness(8, 0, 0, 0); ok.VerticalAlignment = no.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(no, Dock.Right); DockPanel.SetDock(ok, Dock.Right); e_.Children.Add(no); e_.Children.Add(ok); e_.Children.Add(box); box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; save(); } else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; mindEdit = null; Mind_(); } }; box.Loaded += delegate { box.Focus(); box.CaretIndex = box.Text.Length; }; to.Children.Add(e_); return;
            }
            DockPanel p = new DockPanel(); p.Margin = new Thickness(0, 9, 0, 9); Button gone = Tiny("\uE74D", Lang.T("Apagar: ") + j.Text, true, delegate { at(delegate(Diary d, int i) { Brain.Forget(d, i); }); }), fix = Tiny("\uE70F", Lang.T("Corrigir: ") + j.Text, true, delegate { mindEdit = j; Mind_(); }); foreach (Button b in new Button[] { gone, fix }) { b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); p.Children.Add(b); }
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock v = new TextBlock(); v.Text = Tied(j.Text); v.TextWrapping = TextWrapping.Wrap; v.FontSize = 15.5; s.Children.Add(v); DateTime when = Store.Time(j.Time); if (when != DateTime.MinValue) { TextBlock m = Small(Lang.T("Guardado ") + Talk.Lower(Clock.Day(when, Moment_))); m.FontSize = 12.5; s.Children.Add(m); } p.Children.Add(s); to.Children.Add(p);
        }
    }
}
