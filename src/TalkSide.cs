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
        /// What stopped halfway and is told on the start page, so that the list beside it does not tell it again.
        List<Topic> Waiting_() { List<Topic> l = Digs.Halves(diary, Moment_); if (l.Count > 3) l.RemoveRange(3, l.Count - 3); return l; }
        /// Nothing said yet. The field comes right under the greeting; below it, first what was left halfway, with the button that goes on with it, and then what happens in the next hours. Whoever has never talked to him finds what he does instead.
        void Welcome(StackPanel to)
        {
            DateTime now = Moment_; int h = now.Hour; string name = !string.IsNullOrEmpty(diary.Setup.Nick) ? diary.Setup.Nick : (diary.Setup.Name ?? "").Split(' ')[0], hi = h < 5 || h > 17 ? Lang.T("Boa noite") : h < 12 ? Lang.T("Bom dia") : Lang.T("Boa tarde"); Say("HelloText", hi + (name == "" ? "" : ", " + name)); Say("HelloSub", last.Game != null ? last.Game + Lang.T(" está aberto. O que você precisa?") : Lang.T("O que a gente faz agora?"));
            bool agent = config.Has("agent"), day = config.Has("day"); List<string> ask = new List<string>(); if (agent) { if (HasKey) { ask.Add(Lang.T("Desenha uma gota de água no Paint")); ask.Add(Lang.T("Compara os preços da RTX 5070")); } else ask.Add(Lang.T("Abre o YouTube e pesquisa lofi")); ask.Add(Lang.T("Organiza meus Downloads")); } if (day) ask.Add(Lang.T("Me lembra de beber água às 15h")); if (ask.Count < 4) ask.Add(Lang.T("Coloca o volume em 30")); bool first = Nobody_;
            List<string> few = ask.FindAll(delegate(string x) { return x != Lang.T("Desenha uma gota de água no Paint") && (!agent || !day || x != Lang.T("Coloca o volume em 30")); }); /* one line of them */ if (WayWelcome_(to, few)) return; if (!first) { WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 0, -8, 0); foreach (string x in few) { string say = x; w.Children.Add(Idea_(say, delegate { Put_(say); })); } Button all = Idea_(Lang.T("Tudo o que eu sei fazer"), delegate { AskFor(Lang.T("Ajuda")); }); all.ToolTip = Lang.T("Exemplos por assunto"); w.Children.Add(all); to.Children.Add(w); }
            List<Topic> half = Waiting_(); Border left = half.Count == 0 ? null : Halves_(half), right = Soon_(now); if (left != null || right != null) { Grid g = Beside_(new double[] { 1.7, 1 }, left, right); g.Margin = new Thickness(0, first ? 0 : 16, 0, 0); to.Children.Add(g); } if (!first) return;
            List<FrameworkElement> can = new List<FrameworkElement>(); if (agent) { List<string> does = ask.GetRange(0, HasKey ? 3 : 2); if (!HasKey) does.Add(Lang.T("Coloca o volume em 30")); can.Add(Can_(Lang.T("Faz no computador"), does)); } if (day) can.Add(Can_(Lang.T("Guarda para você"), new List<string> { Lang.T("Me lembra de beber água às 15h"), Lang.T("Põe café na lista"), Lang.T("Gastei 40 no mercado") })); can.Add(Can_(Lang.T("Responde na hora"), config.Has("games") ? new List<string> { Lang.T("Como está o PC?"), Lang.T("Quanto joguei esta semana?"), Lang.T("Quanto é 15% de 340?") } : new List<string> { Lang.T("Como está o PC?"), Lang.T("Quanto é 15% de 340?"), Lang.T("Que horas são em Tóquio?") }));
            if (apart_) { Put_(to, BareTalk_(ask)); return; } Grid three = Beside_(new double[] { 1, 1, 1 }, can.ToArray()); foreach (ColumnDefinition c in three.ColumnDefinitions) if (c.Width.IsAbsolute) c.Width = new GridLength(34); Border card = Slab_(three); card.Padding = new Thickness(26, 20, 26, 18); if (to.Children.Count > 0) card.Margin = new Thickness(0, 14, 0, 0); to.Children.Add(card);
        }
        /// Nobody ever talked to him here: there is no list to show, and what he can do takes its place.
        bool Nobody_ { get { return diary.Topics.Count == 0 && diary.Talk.Count == 0; } }
        void Put_(string say) { TextBox box = Get<TextBox>("Ask"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; }
        Button Idea_(string say, Action go) { Button b = Chip(say, go); b.FontSize = 13.5; b.Padding = new Thickness(14, 7, 14, 8); b.Margin = new Thickness(0, 0, 8, 8); b.ToolTip = Lang.T("Colocar no campo de texto"); return b; }
        FrameworkElement Can_(string what, List<string> how) { StackPanel s = new StackPanel(); s.Children.Add(Label_(what, 17)); foreach (string x in how) { string say = x; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(12, 9, 12, 10); b.Margin = new Thickness(-12, s.Children.Count == 1 ? 8 : 0, -12, 0); TextBlock t = new TextBlock(); t.Text = say; t.FontSize = 14.5; t.TextWrapping = TextWrapping.Wrap; b.Content = t; b.ToolTip = Lang.T("Colocar no campo de texto"); AutomationProperties.SetName(b, say); b.Click += delegate { Put_(say); }; s.Children.Add(b); } return s; }
        /// One click goes on with it: the conversation opens and the work starts again from where it was. What is old, or waits for an answer, only opens with the words ready.
        Border Halves_(List<Topic> l)
        {
            StackPanel s = new StackPanel(); for (int i = 0; i < l.Count; i++)
            {
                Topic x = l[i]; Deed d = x.Deed; string id = x.Id, again = Deed.First(d.Request ?? ""); bool asks = !string.IsNullOrEmpty(d.Question), goes = !asks && Fresh_(d, Moment_), big = i == 0; string word = asks ? Lang.T("Responder") : goes ? Lang.T("Continuar") : Lang.T("Pedir de novo"); if (i > 0) { Border cut = Rule(); cut.Margin = new Thickness(0, 13, 0, 13); s.Children.Add(cut); } DockPanel p = new DockPanel(); Action go = delegate { GoTalk(id); if (goes) AskFor(Lang.T("Continua")); else if (!asks) Put_(again); };
                Button b = big ? Strong_(word, go) : Act(word, go); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(18, 0, 0, 0); AutomationProperties.SetName(b, b.Content + ": " + x.Name); DockPanel.SetDock(b, Dock.Right); p.Children.Add(b);
                Button open = new Button(); open.Style = (Style)Window.Resources["Row"]; open.Padding = new Thickness(12, 7, 12, 8); open.Margin = new Thickness(-12, -7, 0, -8); open.Click += delegate { GoTalk(id); }; AutomationProperties.SetName(open, x.Name + ", " + d.Half); StackPanel q = new StackPanel(); q.VerticalAlignment = VerticalAlignment.Center; Header_ top = new Header_(big ? Large_(x.Name, 20) : Label_(x.Name, 14.5), null); q.Children.Add(top);
                TextBlock why = Small(asks ? d.Question : d.Said ?? d.Half); why.MaxHeight = big ? 38 : 19; why.LineHeight = 19; why.TextTrimming = TextTrimming.CharacterEllipsis; why.ToolTip = why.Text; why.Margin = new Thickness(0, 3, 0, 0); q.Children.Add(why); Journey j = string.IsNullOrEmpty(d.Steps) ? null : Walked(d.Steps); if (big && j != null && j.Steps.Count > 1) { FrameworkElement track = Beads_(j); track.Margin = new Thickness(0, 10, 0, 2); q.Children.Add(track); } open.Content = q; p.Children.Add(open); s.Children.Add(p);
            }
            StackPanel all = new StackPanel(); all.Children.Add(Top_(Lang.T("Ficou pela metade"), null)); s.Margin = new Thickness(0, 13, 0, 0); all.Children.Add(s); return Slab_(all);
        }
        /// The next thing with a time, when it is close enough to matter in a conversation. null when there is none.
        Border Soon_(DateTime now)
        {
            if (Blind_) return null; List<Post> l = Road_(now, new List<Event>(), diary.Marks, new List<Pact>()); if (config.Has("day")) l = Road_(now); l = l.FindAll(delegate(Post x) { return x.Own && !x.Late && !x.Whole && (x.At - now).TotalHours < 12; }); if (l.Count == 0) return null; Post p = l[0]; StackPanel s = new StackPanel(); s.Children.Add(Top_(Lang.T("Daqui a pouco"), null)); TextBlock n = new TextBlock(); n.Style = (Style)Window.Resources["Number"]; n.FontSize = 36; n.LineHeight = 40; n.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; n.Text = p.At <= now ? Lang.T("Agora") : Clock.Hour(p.At); n.Margin = new Thickness(0, 0, 16, 0); n.VerticalAlignment = VerticalAlignment.Center; Grid g = new Grid(); g.Margin = new Thickness(0, 9, 0, 0); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(n); StackPanel said = new StackPanel(); said.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(Up_(p.Title), 15); t.ToolTip = t.Text; said.Children.Add(t); said.Children.Add(Small(Left_(p, now))); Grid.SetColumn(said, 1); g.Children.Add(said); g.RowDefinitions.Add(new RowDefinition());
            for (int i = 1; i < l.Count && i < 3; i++) { g.RowDefinitions.Add(new RowDefinition()); TextBlock h = Small(Clock.Hour(l[i].At)), w = new TextBlock(); h.Margin = new Thickness(0, i == 1 ? 9 : 4, 16, 0); w.Text = Up_(l[i].Title); w.FontSize = 13.5; w.TextTrimming = TextTrimming.CharacterEllipsis; w.ToolTip = w.Text; w.Margin = new Thickness(0, i == 1 ? 9 : 4, 0, 0); Grid.SetRow(h, i); Grid.SetRow(w, i); Grid.SetColumn(w, 1); g.Children.Add(h); g.Children.Add(w); } s.Children.Add(g); return Slab_(s);
        }
        const double Home_ = 1240; bool? homely; // the start screen is up: the same field serves both, and only changes place and size
        void Homely(bool on)
        {
            bool alone = on && Draft__ == "" && (Nobody_ || Blind_ || Waits_); double tall = Get<Grid>("TalkPage").ActualHeight; if (tall < 1) tall = Window.Height - 128; Get<DockPanel>("Hello").Margin = new Thickness(12, alone ? Math.Max(14, (tall - 470) * .38) : 14, 0, 22); /* with nothing beside it, it stands a little above the middle */ Get<Border>("PastSide").Visibility = If(!alone); ColumnDefinition list = Get<Grid>("TalkPage").ColumnDefinitions[0], gap = Get<Grid>("TalkPage").ColumnDefinitions[1]; if (list.Width.Value > 1 == alone) { list.Width = new GridLength(alone ? 0 : 320); gap.Width = new GridLength(alone ? 0 : 14); } if (homely == on) { if (Draft__ != "") WayHome_(on); return; } homely = on; Get<Border>("TalkPlate").Visibility = Get<DockPanel>("TalkHead").Visibility = If(!on); Get<DockPanel>("Hello").Visibility = If(on); StackPanel box = Get<StackPanel>("TalkBox"); DockPanel.SetDock(box, on ? Dock.Top : Dock.Bottom); box.Margin = on ? new Thickness(12, 0, 0, 0) : new Thickness(18, 8, 18, 18); Get<TextBox>("Ask").MinHeight = on ? 58 : 40; Get<TextBox>("Ask").FontSize = Get<TextBlock>("AskHint").FontSize = on ? 17 : 15.5; box.MaxWidth = on ? Home_ : 1000; Get<DockPanel>("Hello").MaxWidth = Home_; Get<StackPanel>("TalkLines").MaxWidth = on ? Home_ : 988; /* long lines are hard to read, and what was said would end far from the answer */ Get<StackPanel>("TalkLines").Margin = on ? new Thickness(12, 14, 0, 8) : new Thickness(24, 8, 24, 8); if (Draft__ != "") WayHome_(on);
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
            List<Topic> half = Digs.Halves(diary, Moment_), told = here == Topic.Home ? Waiting_() : new List<Topic>(); half.RemoveAll(told.Contains); foreach (Topic x in half) { if (n == 4) break; string id = x.Id; head(Lang.T("Ficou pela metade")); to.Children.Add(TopicRow(x, Glimpse(id), id == here, delegate { GoTalk(id); })); n++; } if (half.Count > n) half.RemoveRange(n, half.Count - n);
            foreach (Topic x in Recent(500)) { if (half.Contains(x) || told.Contains(x)) continue; string id = x.Id; head(Age(Store.Time(x.Time), Moment_)); to.Children.Add(TopicRow(x, Glimpse(id), id == here, delegate { GoTalk(id); })); n++; }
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
            TextBlock t = new TextBlock(); t.Text = x.Name; t.ToolTip = x.Name; t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; t.FontSize = 14; t.FontWeight = FontWeights.SemiBold; p.Children.Add(t); s.Children.Add(p); if (!string.IsNullOrEmpty(see)) { TextBlock v = Small(see); v.FontSize = 12.5; v.TextTrimming = TextTrimming.CharacterEllipsis; v.TextWrapping = TextWrapping.NoWrap; v.Margin = new Thickness(0, 2, 0, 0); v.ToolTip = see; s.Children.Add(v); } if (half != null) { TextBlock v = Small(half); v.FontSize = 12.5; v.FontWeight = FontWeights.SemiBold; v.SetResourceReference(TextBlock.ForegroundProperty, busy ? "Text" : "Hot"); v.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(v); }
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
            mindLearned = Tuck_(fine, "learned", "\uE7BE", Lang.T("O que repito em segundos, sem gastar IA."), delegate { return routines.Count == 0 ? Lang.T("Nada ainda") : Count(routines.Count, Lang.T("tarefa"), Lang.T("tarefas")); }, mindSkills);
            Tuck_(fine, "call", "\uE99A", Lang.T("O atalho, o que faço e quem pensa por mim."), delegate { return config.Agent.Key == 0 ? null : Hud.Say(config.Agent.Key); }, mindCall);
        }
        StackPanel mindSkills, mindCall; Tucked mindLearned; bool mindUnfolded;
        Face mindFace; bool mindFaceDark;
        void Mind_()
        {
            if (!mindUnfolded && mindLearned != null && routines.Count > 0 && routines.Count < 5) { mindUnfolded = true; Open_(mindLearned, true, false); } /* a few fit in sight; many would push the rest away */ StackPanel left = Get<StackPanel>("MindLeft"), right = Get<StackPanel>("MindRight"); Glide.Clear(left); Glide.Clear(right); mindSkills.Children.Clear(); SkillsWide_(mindSkills); Call_(mindCall); if (Blind_) { Say("MindTitle", Lang.T("Não consegui abrir a memória")); return; } Grid at = Get<Grid>("MindFace"); if (mindFace == null || mindFaceDark != dark) { mindFaceDark = dark; mindFace = Face_(56, Mood.Calm, 7, null); at.Children.Clear(); at.Children.Add(mindFace); } mindFace.Mood = mindNote != null || talkTrouble != null ? Mood.Sheepish : Mood.Calm;
            List<string[]> own = Yours_(), lacks = own.FindAll(delegate(string[] x) { return x[1] == null; }); int m_ = diary.Memories.Count, n = m_ + own.FindAll(delegate(string[] x) { return x[1] != null && x[2] == ""; }).Count; Say("MindTitle", n == 0 ? Lang.T("Ainda não sei nada de você") : n == 1 ? Lang.T("Sei 1 coisa de você") : Lang.T("Sei ") + n + Lang.T(" coisas de você")); Say("MindReply", mindNote ?? talkTrouble ?? ""); Get<TextBlock>("MindReply").Visibility = If(mindNote != null || talkTrouble != null); Get<Grid>("MindSeek").Visibility = If(m_ > 8 || mindSeek != "");
            string[] ideas = { Lang.T("Prefiro respostas curtas"), Lang.T("Minha conta principal da Steam é a primeira"), Lang.T("Trabalho das 9h às 18h") }; Action<string> put = delegate(string say) { TextBox box = Get<TextBox>("MindAsk"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; };
            string p = Talk.Plain(mindSeek); List<Jot> l = diary.Memories.FindAll(delegate(Jot j) { return p == "" || Talk.Plain(j.Text ?? "").Contains(p); }); l.Sort(delegate(Jot a, Jot b) { return string.CompareOrdinal(b.Time, a.Time); }); int most = mindAll ? l.Count : Math.Min(20, l.Count);
            Part_(left, p != "" && l.Count == 0 ? Lang.T("Nada com “") + mindSeek + "”" : Lang.T("O que eu levo em conta"), most < l.Count ? most + Lang.T(" de ") + l.Count : null, delegate(StackPanel s)
            {
                if (p != "" && l.Count == 0) { s.Children.Add(Small(Lang.T("Tente outra palavra, ou apague a busca para ver tudo."))); return; } if (p == "") foreach (string[] x in own) if (x[1] != null) { if (s.Children.Count > 1) s.Children.Add(Rule()); s.Children.Add(Known__(x)); }
                if (p == "" && lacks.Count > 0) { if (s.Children.Count > 1) s.Children.Add(Rule()); WrapPanel w = new WrapPanel(); w.Margin = new Thickness(0, 0, -7, -7); foreach (string[] x in lacks) { Button b = Chip(x[0], OwnSetup_); b.ToolTip = Lang.T("Dizer em Ajustes, Voz e IA"); AutomationProperties.SetName(b, x[0] + ", " + Lang.T("falta dizer")); w.Children.Add(b); } s.Children.Add(Fact_(Lang.T("Falta dizer"), w)); }
                for (int i = 0; i < most; i++) { if (s.Children.Count > 1) s.Children.Add(Rule()); Memory_(s, l[i]); }
                if (most < l.Count) { Button b = Chip(Lang.T("Mostrar todas"), delegate { mindAll = true; Mind_(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 12, 0, 2); s.Children.Add(b); }
            });
            if (p == "" && m_ == 0) ReadHere__(left); CheckBox learn = new CheckBox(), old = new CheckBox(); learn.IsChecked = S_.Remember; old.IsChecked = S_.Past; AutomationProperties.SetName(learn, Lang.T("Aprender sozinho nas conversas")); AutomationProperties.SetName(old, Lang.T("Guardar as conversas antigas")); learn.Click += delegate { bool v = learn.IsChecked == true; Set(delegate(Habits h) { h.Remember = v; }); }; old.Click += delegate { bool v = old.IsChecked == true; Set(delegate(Habits h) { h.Past = v; }); };
            Part_(right, Lang.T("O que eu posso guardar"), null, delegate(StackPanel s) { s.Children.Add(Line(Lang.T("Aprender sozinho", "eu"), Lang.T("Depois de uma conversa, guardo o que vale para as próximas. Preciso de uma IA."), learn)); s.Children.Add(Rule()); s.Children.Add(Line(Lang.T("Guardar conversas antigas"), Lang.T("Para achar o que foi dito meses atrás."), old)); TextBlock here = Small(Lang.T("Fica só neste computador.")); here.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(here); });
            WrapPanel tries = Get<WrapPanel>("MindIdeas"); tries.Children.Clear(); if (p == "" && m_ < 3) foreach (string x in ideas) { string say = x; if (diary.Memories.Exists(delegate(Jot j) { return Talk.Plain(j.Text ?? "").Contains(Talk.Plain(say)); })) continue; Button b = Chip(say, delegate { put(say); }); b.ToolTip = Lang.T("Colocar no campo de texto"); tries.Children.Add(b); } tries.Visibility = If(tries.Children.Count > 0);
            Hearing_(right); if (!config.Has("day")) DayCards(right, Moment_, new List<string[]>()); Tucks_(); Flush_(left, right, 160);
        }
        /// Up to three side by side: each one is short, and the page is wide.
        void SkillsWide_(StackPanel to)
        {
            StackPanel all = new StackPanel(); Skills_(all); if (routines.Count < 2) { to.Children.Add(all); return; } System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid(); g.Columns = routines.Count == 2 || routines.Count == 4 ? 2 : 3; g.Margin = new Thickness(0, 0, -28, 0); for (int i = 0; i < routines.Count; i++) { FrameworkElement one = (FrameworkElement)all.Children[0]; all.Children.RemoveAt(0); one.Margin = new Thickness(0, 5, 28, 5); g.Children.Add(one); } to.Children.Add(g); to.Children.Add(all);
        }
        /// Who the person is, as the settings have it: the name, what is known (null: not told yet) and, when it is only how things come, a mark so that it is not counted.
        List<string[]> Yours_()
        {
            Func<string, string> some = delegate(string v) { return string.IsNullOrEmpty(v) ? null : v; }; string tone = Manner.All[Manner.At(S_.Tone)][1]; return new List<string[]> { new string[] { Lang.T("Seu nome"), some(S_.Name), "" }, new string[] { Lang.T("Cidade"), some(diary.City), "" }, new string[] { Lang.T("Jeito de falar"), tone + (string.IsNullOrEmpty(S_.Style) ? "" : ", " + Lang.T("com as suas palavras")), Manner.At(S_.Tone) == Manner.At(null) && string.IsNullOrEmpty(S_.Style) ? "vem assim" : "" }, new string[] { Lang.T("Sua agenda"), string.IsNullOrEmpty(S_.Calendar) ? null : Lang.T("Ligada, só para ler"), "" } };
        }
        void OwnSetup_() { if (example) return; Page("settings"); Part("assist"); }
        /// One line of what is known: when or what it is about at the left, the thing itself, and what can be done with it.
        FrameworkElement Fact_(string about, FrameworkElement thing, params Button[] ways)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 9, 0, 9); foreach (Button b in ways) { b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); } TextBlock t = Small(about); t.Width = 112; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(t); thing.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(thing); return d;
        }
        FrameworkElement Known__(string[] x) { TextBlock v = new TextBlock(); v.Text = Tied(x[1]); v.TextWrapping = TextWrapping.Wrap; v.FontSize = 15.5; v.FontWeight = FontWeights.SemiBold; return Fact_(x[0], v, Tiny("\uE70F", Lang.T("Corrigir: ") + x[0], true, OwnSetup_)); }
        /// One thing it knows, that can be put right where it stands.
        void Memory_(StackPanel to, Jot x)
        {
            Jot j = x; Action<Action<Diary, int>> at = delegate(Action<Diary, int> f) { mindEdit = null; Keep(delegate(Diary d) { int i = d.Memories.FindIndex(delegate(Jot y) { return y.Text == j.Text && y.Time == j.Time; }); if (i >= 0) { f(d, i); d.Dirty = true; } }); shownTalk = null; TalkPage_(); };
            if (mindEdit != null && mindEdit.Text == j.Text && mindEdit.Time == j.Time)
            {
                DockPanel e_ = new DockPanel(); e_.Margin = new Thickness(0, 8, 0, 8); TextBox box = new TextBox(); box.Text = j.Text; box.MaxLength = 300; box.TextWrapping = TextWrapping.Wrap; box.FontSize = 14; box.Padding = new Thickness(12, 8, 12, 9); AutomationProperties.SetName(box, Lang.T("Corrigir a memória")); Action save = delegate { string t = box.Text.Trim(); if (t == "" || t == j.Text) { mindEdit = null; Mind_(); return; } at(delegate(Diary d, int i) { Brain.Correct(d, i, t, Moment_); }); };
                Button ok = Act(Lang.T("Guardar"), save), no = Act(Lang.T("Cancelar"), delegate { mindEdit = null; Mind_(); }); ok.Margin = no.Margin = new Thickness(8, 0, 0, 0); ok.VerticalAlignment = no.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(no, Dock.Right); DockPanel.SetDock(ok, Dock.Right); e_.Children.Add(no); e_.Children.Add(ok); e_.Children.Add(box); box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; save(); } else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; mindEdit = null; Mind_(); } }; box.Loaded += delegate { box.Focus(); box.CaretIndex = box.Text.Length; }; to.Children.Add(e_); return;
            }
            Button gone = Tiny("\uE74D", Lang.T("Apagar: ") + j.Text, true, delegate { at(delegate(Diary d, int i) { Brain.Forget(d, i); }); }), fix = Tiny("\uE70F", Lang.T("Corrigir: ") + j.Text, true, delegate { mindEdit = j; Mind_(); }); TextBlock v = new TextBlock(); v.Text = Tied(j.Text); v.TextWrapping = TextWrapping.Wrap; v.FontSize = 15.5; DateTime when = Store.Time(j.Time); to.Children.Add(Fact_(when == DateTime.MinValue ? "" : Talk.Upper(Clock.Day(when, Moment_)), v, gone, fix));
        }
    }
}
