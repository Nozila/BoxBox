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
            if (pending != null) return; Line end = diary.Talk.Count == 0 ? null : diary.Talk[diary.Talk.Count - 1]; bool now = asked && end != null && (Moment_ - Store.Time(end.Time)).TotalMinutes < 2 || !example && Reach.Busy; open_ = now ? null : Topic.Home; shownTalk = null;
        }
        /// Nothing said yet: who is there, what was left halfway, the last subjects and some things to try.
        void Welcome(StackPanel to)
        {
            int h = Moment_.Hour; string name = (diary.Setup.Name ?? "").Split(' ')[0], hi = h < 5 || h > 17 ? Lang.T("Boa noite") : h < 12 ? Lang.T("Bom dia") : Lang.T("Boa tarde"); Face f = new Face(); f.Width = f.Height = 64; f.HorizontalAlignment = HorizontalAlignment.Center; f.Dress(Form.Get(config.Shape), Palette.Get(config.Palette).For(dark)); f.Mood = Mood.Happy; to.Children.Add(f);
            TextBlock t = new TextBlock(); t.Text = hi + (name == "" ? "" : ", " + name) + "."; t.Style = (Style)Window.Resources["Title"]; t.FontSize = 26; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 14, 0, 2); to.Children.Add(t); TextBlock s = Small(Lang.T("O que você quer fazer?")); s.FontSize = 15; s.HorizontalAlignment = HorizontalAlignment.Center; to.Children.Add(s);
            StackPanel list = new StackPanel(); list.MaxWidth = 520; list.Margin = new Thickness(0, 22, 0, 0); List<Topic> l = Recent(500).FindAll(delegate(Topic x) { return x.Deed != null && !x.Deed.Good && (Moment_ - Store.Time(x.Deed.Time)).TotalDays < 60; }); if (l.Count > 3) l.RemoveRange(3, l.Count - 3); foreach (Topic x in l) { string id = x.Id; list.Children.Add(TopicRow(x, null, false, delegate { GoTalk(id); })); } if (l.Count > 0) { TextBlock head = Small(Lang.T("Ficou pela metade")); head.FontWeight = FontWeights.SemiBold; head.Margin = new Thickness(10, 0, 0, 4); list.Children.Insert(0, head); to.Children.Add(list); }
            List<string> start = new List<string> { last.Game != null ? Lang.T("O que está segurando o jogo?") : Lang.T("Como está o PC?") }; if (config.Has("games")) start.Add(Lang.T("Quanto joguei no total?")); if (config.Has("pc")) start.Add(Lang.T("Teve alguma queda?")); if (config.Has("day")) start.Add(Lang.T("O que tenho hoje?")); start.Add(Lang.T("Quanto está o dólar?")); start.Add(Lang.T("Ajuda"));
            WrapPanel w = new WrapPanel(); w.HorizontalAlignment = HorizontalAlignment.Center; w.MaxWidth = 540; w.Margin = new Thickness(7, 20, 0, 0); foreach (string x in start) { string say = x; w.Children.Add(Chip(say, delegate { AskFor(say); })); } to.Children.Add(w);
        }

        // ---- the conversations there are
        string seek = ""; List<Line> seekOld; // seekOld: the lines that already left the diary, read once when somebody searches
        void WirePast()
        {
            TextBox box = Get<TextBox>("PastFind"); TextBlock hint = Get<TextBlock>("PastHint"); Button no = Get<Button>("PastClear"); box.TextChanged += delegate { hint.Visibility = If(box.Text == ""); no.Visibility = If(box.Text != ""); seek = box.Text.Trim(); PastList(); }; no.Click += delegate { box.Text = ""; box.Focus(); };
            box.GotKeyboardFocus += delegate { if (example || seekOld != null) return; seekOld = new List<Line>(); string at = Folder; ThreadPool.QueueUserWorkItem(delegate { List<Line> l; try { l = Past.Load(at); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; } Window.Dispatcher.BeginInvoke(new Action(delegate { seekOld = l; if (seek != "") PastList(); })); }); }; box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Escape && box.Text != "") { e.Handled = true; box.Text = ""; } };
        }
        /// What was said that matches, or the last thing said. null when it does not match what is being looked for.
        string Glimpse(Topic x, string id)
        {
            string p = Talk.Plain(seek).Trim(); Line end = null, hit = null; Action<List<Line>> read = delegate(List<Line> all) { foreach (Line l in all) if ((l.Topic ?? Topic.Day) == id && !string.IsNullOrEmpty(l.Text)) { end = l; if (p != "" && Talk.Plain(l.Text).Contains(p)) hit = l; } }; if (seekOld != null) read(seekOld); read(diary.Talk); if (p != "" && hit == null && (x == null || !Talk.Plain(x.Name ?? "").Contains(p))) return null;
            Line say = hit ?? end; if (say == null) return ""; string s = Spot.Short(say.Text.Replace('\n', ' '), 400); if (hit != null) { int at = Talk.Plain(s).IndexOf(p, StringComparison.Ordinal); if (at > 24 && at < s.Length) s = "…" + s.Substring(at - 16).TrimStart(); } return (say.Mine ? Lang.T("Você: ") : "") + Spot.Short(s, 120);
        }
        static string Age(DateTime at, DateTime now) { double d = (now.Date - at.Date).TotalDays; return d < 1 ? Lang.T("Hoje") : d < 2 ? Lang.T("Ontem") : d < 7 ? Lang.T("Últimos 7 dias") : d < 30 ? Lang.T("Últimos 30 dias") : Lang.T("Mais antigas"); }
        void PastList()
        {
            StackPanel to = Get<StackPanel>("PastList"); to.Children.Clear(); string here = Here, group = null; int n = 0; foreach (Topic x in Recent(500)) { string id = x.Id, see = Glimpse(x, id); if (see == null) continue; string age = Age(Store.Time(x.Time), Moment_); if (age != group) { to.Children.Add(Group_(age, group == null)); group = age; } to.Children.Add(TopicRow(x, see, id == here, delegate { GoTalk(id); })); n++; }
            Line quick = diary.Talk.FindLast(delegate(Line x) { return (x.Topic ?? Topic.Day) == Topic.Day; }); string loose = quick == null ? null : Glimpse(null, Topic.Day); if (loose != null) { to.Children.Add(Group_(Lang.T("Sem assunto"), n == 0)); Topic y = new Topic(); y.Id = Topic.Day; y.Name = Topic.Title(diary, null); y.Time = quick.Time; to.Children.Add(TopicRow(y, loose, here == Topic.Day, delegate { GoTalk(Topic.Day); })); n++; }
            if (n > 0) return; TextBlock none = Small(seek != "" ? Lang.T("Nada com “") + seek + "”." : Lang.T("Cada assunto vira uma conversa aqui. Quando você volta a ele, mesmo dias depois, continua na mesma.")); none.LineHeight = 19; none.Margin = new Thickness(10, 10, 10, 0); to.Children.Add(none);
        }
        TextBlock Group_(string name, bool top) { TextBlock t = Small(name); t.FontSize = 12; t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(10, top ? 4 : 18, 10, 4); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); return t; }
        /// The subject, the last thing said in it, when, and whether something was left halfway.
        Button TopicRow(Topic x, string see, bool on, Action click)
        {
            Topic y = x; DateTime at = Store.Time(x.Time); if (see == null) { string was = seek; seek = ""; see = Glimpse(x, x.Id); seek = was; } string half = x.Deed == null || x.Deed.Good ? null : !string.IsNullOrEmpty(x.Deed.Question) ? Lang.T("Espera a sua resposta") : Lang.T("Parou no meio"); bool today = (Moment_.Date - at.Date).TotalDays < 2; string when = at == DateTime.MinValue ? "" : today ? Clock.Hour(at) : (Moment_ - at).TotalDays < 7 ? at.ToString("ddd", Lang.Culture).TrimEnd('.') : at.ToString(Lang.F("d/M"), Lang.Culture);
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, 8, 10, 9); b.Margin = new Thickness(0, 1, 0, 1); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; StackPanel s = new StackPanel(); DockPanel p = new DockPanel(); TextBlock w = Small(when); w.FontSize = 12; w.VerticalAlignment = VerticalAlignment.Center; w.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(w, Dock.Right); p.Children.Add(w);
            TextBlock t = new TextBlock(); t.Text = x.Name; t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; t.FontSize = 14; t.FontWeight = FontWeights.SemiBold; p.Children.Add(t); s.Children.Add(p); if (!string.IsNullOrEmpty(see)) { TextBlock v = Small(see); v.FontSize = 12.5; v.TextTrimming = TextTrimming.CharacterEllipsis; v.TextWrapping = TextWrapping.NoWrap; v.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(v); } if (half != null) { TextBlock v = Small(half); v.FontSize = 12.5; v.FontWeight = FontWeights.SemiBold; v.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); v.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(v); }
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
        void Mind_()
        {
            StackPanel left = Get<StackPanel>("MindLeft"), right = Get<StackPanel>("MindRight"); left.Children.Clear(); right.Children.Clear(); int n = diary.Memories.Count; Say("MindTitle", n == 0 ? Lang.T("Ainda não sei nada de você") : n == 1 ? Lang.T("Sei 1 coisa de você") : Lang.T("Sei ") + n + Lang.T(" coisas de você")); Say("MindText", Lang.T("É isto que o agente leva em conta antes de responder. Fica neste computador, e você corrige ou apaga o que quiser.")); Say("MindReply", mindNote ?? ""); Get<TextBlock>("MindReply").Visibility = If(mindNote != null); Get<Grid>("MindSeek").Visibility = If(n > 8 || mindSeek != "");
            string p = Talk.Plain(mindSeek); List<Jot> l = diary.Memories.FindAll(delegate(Jot j) { return p == "" || Talk.Plain(j.Text ?? "").Contains(p); }); l.Sort(delegate(Jot a, Jot b) { return string.CompareOrdinal(b.Time, a.Time); }); int most = mindAll ? l.Count : Math.Min(20, l.Count);
            if (l.Count > 0) Part_(left, Lang.T("O que eu sei de você"), most < l.Count ? most + Lang.T(" de ") + l.Count : null, delegate(StackPanel s) { for (int i = 0; i < most; i++) { if (i > 0) s.Children.Add(Rule()); Memory_(s, l[i]); } if (most < l.Count) { Button b = Chip(Lang.T("Mostrar todas"), delegate { mindAll = true; Mind_(); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 12, 0, 2); s.Children.Add(b); } });
            else Part_(left, n > 0 ? Lang.T("Nada com “") + mindSeek + "”" : Lang.T("Comece por uma destas"), null, delegate(StackPanel s) { if (n > 0) return; foreach (string x in new string[] { Lang.T("Prefiro respostas curtas"), Lang.T("Minha conta principal da Steam é a primeira"), Lang.T("Trabalho das 9h às 18h") }) { string say = x; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Margin = new Thickness(-10, 2, -10, 0); b.Content = say; b.ToolTip = Lang.T("Colocar no campo de texto"); b.Click += delegate { TextBox box = Get<TextBox>("MindAsk"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; }; s.Children.Add(b); } });
            CheckBox learn = new CheckBox(), old = new CheckBox(); learn.IsChecked = S_.Remember; old.IsChecked = S_.Past; AutomationProperties.SetName(learn, Lang.T("Aprender sozinho nas conversas")); AutomationProperties.SetName(old, Lang.T("Guardar as conversas antigas")); learn.Click += delegate { bool v = learn.IsChecked == true; Set(delegate(Habits h) { h.Remember = v; }); }; old.Click += delegate { bool v = old.IsChecked == true; Set(delegate(Habits h) { h.Past = v; }); };
            Part_(right, Lang.T("Controle"), null, delegate(StackPanel s) { s.Children.Add(Line(Lang.T("Aprender sozinho"), Lang.T("Depois de uma conversa, guarda o que vale para as próximas. Precisa de uma IA."), learn)); s.Children.Add(Rule()); s.Children.Add(Line(Lang.T("Guardar conversas antigas"), Lang.T("Para achar o que foi dito meses atrás."), old)); });
            SideCards(right, left); if (!config.Has("day")) DayCards(right, Moment_, new List<string[]>());
        }
        /// One thing it knows, that can be put right where it stands.
        void Memory_(StackPanel to, Jot x)
        {
            Jot j = x; Action<Action<Diary, int>> at = delegate(Action<Diary, int> f) { mindEdit = null; Keep(delegate(Diary d) { int i = d.Memories.FindIndex(delegate(Jot y) { return y.Text == j.Text && y.Time == j.Time; }); if (i >= 0) { f(d, i); d.Dirty = true; } }); shownTalk = null; TalkPage_(); };
            if (mindEdit != null && mindEdit.Text == j.Text && mindEdit.Time == j.Time)
            {
                DockPanel e_ = new DockPanel(); e_.Margin = new Thickness(0, 8, 0, 8); TextBox box = new TextBox(); box.Text = j.Text; box.MaxLength = 300; box.TextWrapping = TextWrapping.Wrap; box.FontSize = 14; box.Padding = new Thickness(12, 8, 12, 9); AutomationProperties.SetName(box, Lang.T("Corrigir a memória")); Action save = delegate { string t = box.Text.Trim(); if (t == "" || t == j.Text) { mindEdit = null; Mind_(); return; } at(delegate(Diary d, int i) { d.Memories[i].Text = t; d.Memories[i].Time = Store.Stamp(Moment_); }); };
                Button ok = Act(Lang.T("Guardar"), save), no = Act(Lang.T("Cancelar"), delegate { mindEdit = null; Mind_(); }); ok.Margin = no.Margin = new Thickness(8, 0, 0, 0); ok.VerticalAlignment = no.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(no, Dock.Right); DockPanel.SetDock(ok, Dock.Right); e_.Children.Add(no); e_.Children.Add(ok); e_.Children.Add(box); box.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; save(); } else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; mindEdit = null; Mind_(); } }; box.Loaded += delegate { box.Focus(); box.CaretIndex = box.Text.Length; }; to.Children.Add(e_); return;
            }
            DockPanel p = new DockPanel(); p.Margin = new Thickness(0, 9, 0, 9); Button gone = Tiny("\uE74D", Lang.T("Apagar: ") + j.Text, true, delegate { at(delegate(Diary d, int i) { d.Memories.RemoveAt(i); }); }), fix = Tiny("\uE70F", Lang.T("Corrigir: ") + j.Text, true, delegate { mindEdit = j; Mind_(); }); foreach (Button b in new Button[] { gone, fix }) { b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); p.Children.Add(b); }
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock v = new TextBlock(); v.Text = Tied(j.Text); v.TextWrapping = TextWrapping.Wrap; s.Children.Add(v); DateTime when = Store.Time(j.Time); if (when != DateTime.MinValue) { TextBlock m = Small(Lang.T("Guardado ") + Talk.Lower(Clock.Day(when, Moment_))); m.FontSize = 12.5; s.Children.Add(m); } p.Children.Add(s); to.Children.Add(p);
        }
    }
}
