using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// The day: what is said to him at the top, and under it one road with everything that has a time, each thing once and with what can be done about it beside it.
    sealed partial class Ui
    {
        /// A thing with a time, whatever it was born as: an appointment, something to be reminded of, a promise, a task he does alone, a game that stops being free. Late: its time passed and it was not done.
        internal sealed class Post { public DateTime At = DateTime.MaxValue; public bool Whole, Late, Timer; public int Minutes; public string Title, Note = ""; public Event Event; public Alarm Alarm; public Pact Pact; public Chore Chore; public Freebie Gift; public bool Own { get { return Chore == null && Gift == null; } } }
        /// Everything on the road, in order, and nothing twice: the reminder of an appointment or of a promise is a note on it, and not another line.
        internal static List<Post> Road_(DateTime now, List<Event> events, List<Alarm> marks, List<Pact> open)
        {
            List<Post> l = new List<Post>(); Action<Post, string> note = delegate(Post p, string s) { if (string.IsNullOrEmpty(s)) return; p.Note = p.Note == "" ? s : p.Note + ", " + Talk.Lower(s); };
            foreach (Event e in events) { DateTime t = Store.Time(e.At); if (string.IsNullOrEmpty(e.Title) || t == DateTime.MinValue || t.AddMinutes(Math.Max(1, e.Minutes)) <= now) continue; Post p = new Post { At = t, Title = e.Title, Minutes = e.Minutes, Whole = e.Minutes >= 1440, Event = e }; note(p, e.Place); l.Add(p); }
            foreach (Pact x in open) { DateTime t = Store.Time(x.Due); bool day = t.TimeOfDay == TimeSpan.Zero; Post p = new Post { Title = x.What, Pact = x }; if (t != DateTime.MinValue) { p.At = t; p.Whole = day; p.Late = day ? t.Date < now.Date : t < now; } note(p, x.Mine ? Lang.T("Você prometeu") : Lang.T("Prometeram a você")); l.Add(p); }
            foreach (Alarm a in marks)
            {
                DateTime t = Store.Time(a.At); if (t == DateTime.MinValue) continue; string said = a.Text ?? "", plain = Talk.Plain(said); Post same = said == "" ? null : l.Find(delegate(Post p) { return p.Alarm == null && (p.Pact != null || p.At.Date == t.Date) && plain.Contains(Talk.Plain(p.Title)); }); if (same != null) { note(same, string.Format(Lang.T("Lembro {0}"), Clock.When(t, now))); continue; }
                l.Add(new Post { At = t, Title = said != "" ? said : a.Kind == "timer" ? "Timer" : Lang.T("Alarme"), Alarm = a, Timer = a.Kind == "timer" });
            }
            Order_(l); return l;
        }
        static void Order_(List<Post> l) { l.Sort(delegate(Post a, Post b) { int c = b.Late.CompareTo(a.Late); if (c != 0) return c; c = a.At.Date.CompareTo(b.At.Date); if (c == 0) c = a.Whole.CompareTo(b.Whole); return c != 0 ? c : a.At.CompareTo(b.At); }); }
        /// With what the program itself knows that falls on a day: the next turn of each task it does alone, and the free games about to end.
        List<Post> Road_(DateTime now)
        {
            List<Post> l = Road_(now, example ? Agenda.Between(diary, now.Date, now.Date.AddDays(7)) : events ?? new List<Event>(), diary.Marks, diary.Open.FindAll(delegate(Pact p) { return !p.Unsure; })); DateTime end = now.Date.AddDays(7);
            foreach (Chore c in diary.Chores) { DateTime t = Store.Time(c.Next); if (!c.On || c.Waits || c.Eye != null || c.Every > 0 && c.Every < 60 || t <= now || t >= end || string.IsNullOrEmpty(c.Text)) continue; l.Add(new Post { At = t, Title = c.Text, Note = Lang.T("Eu faço sozinho"), Chore = c }); }
            if (config.Has("games") && staged_ == "") { Gifts g = gifts ?? (example ? SampleGifts() : gifts = Gifts.Read(Folder)); if (Store.Time(g.Time) != DateTime.MinValue) { int n = 0; foreach (Freebie f in g.Now(now)) { DateTime t = Store.Time(f.Until); if (!f.Official || g.Took.Contains(f.Id) || t <= now || t >= end || n == 3) continue; n++; l.Add(new Post { At = t, Title = string.Format(Lang.T("{0} deixa de ser grátis"), f.Title), Note = Shops.Of(f.Store).Name, Gift = f }); } } }
            Order_(l); return l;
        }
        static string Left_(Post p, DateTime now)
        {
            double left = (p.At - now).TotalMinutes; if (p.Whole) return Lang.T("O dia todo"); if (left <= 0) return p.Minutes > 0 ? Lang.T("Vai até ") + Clock.Hour(p.At.AddMinutes(p.Minutes)) : Lang.T("Agora"); if (p.Timer) { int s = (int)Math.Ceiling(left * 60); return Lang.T("Faltam ") + (s >= 3600 ? s / 3600 + ":" : "") + (s / 60 % 60).ToString(s >= 3600 ? "00" : "0") + ":" + (s % 60).ToString("00"); }
            return left < 60 ? Lang.T("Faltam ") + Math.Max(1, (int)Math.Ceiling(left)) + " min" : p.At.Date == now.Date ? Lang.T("Faltam ") + (int)(left / 60) + " h" + ((int)left % 60 == 0 ? "" : " " + (int)left % 60 + " min") : "";
        }
        string DayWord_(DateTime d, DateTime now) { int n = (d.Date - now.Date).Days; return Up_(n == 0 ? Lang.T("hoje") : n == 1 ? Lang.T("amanhã") : n > 1 && n < 7 ? d.ToString(Lang.F("dddd"), Lang.Culture).Replace("-feira", "") : d.ToString(Lang.F("d 'de' MMM"), Lang.Culture).TrimEnd('.')); }
        /// What can be done about it. null for what lives in an agenda of somewhere else.
        Action Done_(Post p, out string name)
        {
            if (p.Gift != null) { Freebie f = p.Gift; name = Lang.T("Resgatar"); return delegate { if (!example) Open(f.Link); }; } if (p.Chore != null) { name = Lang.T("Ver a tarefa"); return delegate { Page("tasks"); }; }
            if (p.Pact != null) { Pact x = p.Pact; name = Lang.T("Feito"); return delegate { Keep(delegate(Diary d) { Pact i = d.Pacts.Find(delegate(Pact y) { return y.What == x.What && y.Time == x.Time; }); if (i != null) d.Settle(i); }); }; } if (p.Alarm != null) { Alarm a = p.Alarm; name = Lang.T("Cancelar"); return delegate { Keep(delegate(Diary d) { int i = d.Alarms.FindIndex(delegate(Alarm y) { return y.At == a.At && y.Text == a.Text; }); if (i >= 0) { d.Alarms.RemoveAt(i); d.Dirty = true; } }); }; }
            Event e = p.Event; name = Lang.T("Apagar"); if (!diary.Events.Exists(delegate(Event y) { return y.At == e.At && y.Title == e.Title; })) return null; return delegate { Keep(delegate(Diary d) { d.Events.RemoveAll(delegate(Event y) { return y.At == e.At && y.Title == e.Title; }); d.Dirty = true; }); };
        }
        void StartDay_(string say) { TextBox box = Get<TextBox>("DayAsk"); box.Text = say; box.Focus(); box.CaretIndex = say.Length; }

        /// The road itself. The next thing is what one came to see, so it is as big as the page allows; the days without anything are a line, and not empty boxes.
        FrameworkElement RoadCard_(DateTime now)
        {
            StackPanel s = new StackPanel(); List<Post> l = Road_(now); bool lost = !example && (eventsLost || Agenda.Trouble != null), reads = Waits_ || !example && events == null && !lost; if (l.Count == 0 && reads) { s.Children.Add(Reading_(Lang.T("Lendo a sua agenda"), Lang.T("Leva alguns segundos."))); return Slab_(s); }
            Predicate<Post> timed = delegate(Post p) { return !p.Late && p.At != DateTime.MaxValue; }; Post first = l.Find(delegate(Post p) { return p.Own && timed(p); }) ?? l.Find(timed); if (first != null) s.Children.Add(NextUp_(first, now)); else { s.Children.Add(Large_(l.Count == 0 ? Lang.T("Nada marcado") : Lang.T("Nada com hora marcada"), 26)); TextBlock m = Small(l.Count == 0 ? Lang.T("Conte acima o que não pode esquecer, do seu jeito.") : Lang.T("Os combinados sem dia ficam aqui até você riscar.")); m.FontSize = 14; m.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(m); }
            string group = null; StackPanel rows = null; TextBlock lead = null; foreach (Post p in l)
            {
                if (p == first) continue; string at = p.Late ? Lang.T("Atrasado") : p.At == DateTime.MaxValue ? Lang.T("Sem data") : DayWord_(p.At, now); if (at != group)
                {
                    Border cut = Rule(); cut.Margin = new Thickness(0, group == null ? 18 : 10, 0, 10); s.Children.Add(cut); group = at; Grid day = Row_(); StackPanel name = new StackPanel(); TextBlock n = Label_(at, 14); lead = n; if (p.Late) n.SetResourceReference(TextBlock.ForegroundProperty, "Hot"); name.Children.Add(n); int far = p.At == DateTime.MaxValue || p.Late ? 0 : (p.At.Date - now.Date).Days; if (far > 0 && far < 7) name.Children.Add(Brief_(p.At.ToString(Lang.F("d 'de' MMM"), Lang.Culture).TrimEnd('.'))); day.Children.Add(name); rows = new StackPanel(); Grid.SetColumn(rows, 1); day.Children.Add(rows); s.Children.Add(day);
                }
                rows.Children.Add(PostRow_(p, now)); if (lead != null) { lead.Margin = new Thickness(0, Told_(p, now) == "" ? 8 : 3.5, 8, 0); lead = null; } /* on the line of the first one, whatever its height */
            }
            if (lost) { Border cut = Rule(); cut.Margin = new Thickness(0, 14, 0, 0); s.Children.Add(cut); s.Children.Add(Failed_(Lang.T("Não consegui ler a sua agenda"), Agenda.Trouble ?? Lang.T("A leitura parou no meio. O que você marcou aqui continua guardado."), Retry_(delegate { eventsAt = DateTime.MinValue; Soon(); }))); }
            Border card = Slab_(s); card.Padding = new Thickness(24, 20, 24, 20); AutomationProperties.SetName(card, Lang.T("A seguir")); return card;
        }
        static Grid Row_() { Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) }); g.ColumnDefinitions.Add(new ColumnDefinition()); return g; }
        FrameworkElement NextUp_(Post p, DateTime now)
        {
            DockPanel d = new DockPanel(); string name; Action go = Done_(p, out name); if (go != null) { Button b = Act(name, go); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(16, 0, 0, 0); AutomationProperties.SetName(b, name + ": " + p.Title); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); } bool on = !p.Whole && p.At <= now, today = p.At.Date == now.Date;
            TextBlock big = new TextBlock(); big.Style = (Style)Window.Resources["Number"]; big.FontSize = 54; big.LineHeight = 58; big.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; big.Text = on ? Lang.T("Agora") : p.Whole ? p.At.Day.ToString() : Clock.Hour(p.At); big.Margin = new Thickness(0, 0, 22, 0); big.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(big);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; string left = Left_(p, now), when = today ? left : DayWord_(p.At, now) + (left == "" ? "" : ", " + Talk.Lower(left)); s.Children.Add(Label_(when, 13.5)); TextBlock t = Large_(Up_(p.Title), 22); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; t.LineHeight = 27; s.Children.Add(t); if (p.Note != "") { TextBlock n = Small(p.Note); n.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(n); } d.Children.Add(s); return d;
        }
        static string Told_(Post p, DateTime now) { return p.Late ? Lang.T("Venceu ") + Clock.Day(p.At, now) + (p.Note == "" ? "" : ", " + Talk.Lower(p.Note)) : p.Timer ? Left_(p, now) : p.Note; }
        FrameworkElement PostRow_(Post p, DateTime now)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 3, 0, 5); string name; Action go = Done_(p, out name); if (go != null) { Button b = Tiny(p.Pact != null ? "\uE73E" : p.Own ? "\uE711" : "\uE76C", name + ": " + p.Title, true, go); b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
            string note = Told_(p, now); if (!p.Late && p.At != DateTime.MaxValue) { TextBlock h = new TextBlock(); h.Text = !p.Whole ? Clock.Hour(p.At) : p.Pact != null ? Lang.T("No dia") : Lang.T("Dia todo"); h.FontSize = p.Whole ? 13 : 14.5; if (p.Whole) h.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); else h.FontWeight = FontWeights.SemiBold; h.MinWidth = Lang.En ? 82 : 66; h.VerticalAlignment = note == "" ? VerticalAlignment.Center : VerticalAlignment.Top; if (p.Whole && note != "") h.Margin = new Thickness(0, 2, 0, 0); System.Windows.Documents.Typography.SetNumeralAlignment(h, FontNumeralAlignment.Tabular); d.Children.Add(h); }
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = new TextBlock(); t.Text = Tied(Up_(p.Title)); t.FontSize = 14.5; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); if (note != "") s.Children.Add(Small(note)); d.Children.Add(s); return d;
        }
        /// The last seven days of play, measured by the program itself: the one thing this page knows before anybody tells it anything.
        void Played_(StackPanel to, DateTime now)
        {
            if (!config.Has("games")) return; double[] v = new double[7]; double all = 0, most = 0; Dictionary<string, double> of = new Dictionary<string, double>(); string top = null; foreach (Session s in book.Sessions) { int back = (now.Date - Store.Time(s.When).Date).Days; if (back < 0 || back > 6 || s.Seconds <= 0) continue; v[6 - back] += s.Seconds; all += s.Seconds; string n = s.Title(); of[n] = (of.ContainsKey(n) ? of[n] : 0) + s.Seconds; if (top == null || of[n] > of[top]) top = n; } if (all < 60) return; foreach (double x in v) most = Math.Max(most, x);
            Part_(to, Lang.T("Jogo em 7 dias"), null, delegate(StackPanel s)
            {
                DockPanel d = new DockPanel(); StackPanel n = new StackPanel(); n.Margin = new Thickness(0, 0, 22, 0); n.MaxWidth = 170; n.Children.Add(Large_(Long((int)all), 26)); TextBlock m = Brief_(string.Format(Lang.T("Mais em {0}"), top)); m.ToolTip = m.Text; n.Children.Add(m); d.Children.Add(n); System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid(); g.Rows = 1; g.HorizontalAlignment = HorizontalAlignment.Right; g.Margin = new Thickness(0, -14, 0, 0); g.MinWidth = 7 * 30;
                for (int i = 0; i < 7; i++) { DateTime day = now.Date.AddDays(i - 6); StackPanel c = new StackPanel(); c.VerticalAlignment = VerticalAlignment.Bottom; c.ToolTip = DayWord_(day, now) + ": " + (v[i] <= 0 ? Lang.T("Sem jogo") : Long((int)v[i])); Border b = new Border(); b.Width = 18; b.Height = Math.Max(4, 58 * v[i] / most); b.CornerRadius = new CornerRadius(4); b.SetResourceReference(Border.BackgroundProperty, v[i] <= 0 ? "Track" : i == 6 ? "Accent" : "SoftText"); c.Children.Add(b); TextBlock t = Small(Up_(day.ToString("ddd", Lang.Culture).TrimEnd('.')).Substring(0, 1)); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 4, 0, 0); c.Children.Add(t); g.Children.Add(c); }
                d.Children.Add(g); s.Children.Add(d);
            });
        }

        Face dayFace; bool dayFaceDark, dayFaceBig;
        /// He is the one who keeps it, so he is beside the field and what he says about it comes out there. big: nothing was ever kept, and he is the one who invites.
        void DayKeeper_(bool big)
        {
            if (dayFace == null || dayFaceDark != dark || dayFaceBig != big) { dayFaceDark = dark; dayFaceBig = big; foreach (string n in new string[] { "DayFace", "DayBigFace" }) Get<Grid>(n).Children.Clear(); dayFace = Face_(big ? 112 : 56, Mood.Calm, 7, null); Get<Grid>(big ? "DayBigFace" : "DayFace").Children.Add(dayFace); } Get<Grid>("DayFace").Visibility = If(!big); Get<DockPanel>("DayHero").Visibility = If(big); Get<TextBlock>("DayTitle").Visibility = If(!big);
            bool thinks = pending != null && dayAsked != null; string said = thinks ? pending : dayReply; dayFace.Mood = thinks ? Temper.Working(pending, false) : talkTrouble != null ? Mood.Sheepish : said != null ? saidMood : Mood.Calm; Say("DayReply", said ?? talkTrouble ?? ""); Get<TextBlock>("DayReply").Visibility = If(said != null || talkTrouble != null);
        }
        /// The week at a glance, right under the field: what each day already has, and one touch to begin a sentence with that day.
        void DaysOff_(List<Post> l, DateTime now)
        {
            WrapPanel to = Get<WrapPanel>("DayIdeas"); to.Children.Clear(); System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid(); g.Rows = 1; g.Margin = new Thickness(0, 0, 1, 7); g.SetBinding(FrameworkElement.WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = to }); AutomationProperties.SetName(g, Lang.T("A semana")); for (int i = 0; i < 7; i++)
            {
                DateTime d = now.Date.AddDays(i); string word = DayWord_(d, now), start = word + Lang.T(" às "); List<Post> of = l.FindAll(delegate(Post p) { return !p.Late && p.At.Date == d && (p.Own || p.Chore != null); }); Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(11, 7, 9, 8); b.Margin = new Thickness(0, 0, 7, 0); b.SetResourceReference(Control.BackgroundProperty, "Fill"); StackPanel s = new StackPanel(); DockPanel top = new DockPanel(); TextBlock n = Small(d.Day.ToString()); n.Margin = new Thickness(4, 0, 2, 0); DockPanel.SetDock(n, Dock.Right); top.Children.Add(n); top.Children.Add(Label_(word, 13.5)); s.Children.Add(top);
                Post first = of.Find(delegate(Post p) { return p.Own; }) ?? (of.Count > 0 ? of[0] : null); DockPanel under = new DockPanel(); if (of.Count > 1) { TextBlock more = Small("+" + (of.Count - 1)); more.Margin = new Thickness(4, 0, 2, 0); DockPanel.SetDock(more, Dock.Right); under.Children.Add(more); } TextBlock t = Brief_(first == null ? Lang.T("Dia livre") : Up_(first.Title)); if (first != null) t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); under.Children.Add(t); s.Children.Add(under); b.Content = s; System.Text.StringBuilder tip = new System.Text.StringBuilder(); foreach (Post p in of) tip.Append(p.Whole ? Lang.T("Dia todo") : Clock.Hour(p.At)).Append("  ").Append(Up_(p.Title)).Append("\n"); tip.AppendFormat(Lang.T("Começa a frase com “{0}”"), start.Trim()); b.ToolTip = tip.ToString(); AutomationProperties.SetName(b, Lang.T("Marcar em") + ": " + word); AutomationProperties.SetHelpText(b, tip.ToString()); b.Click += delegate { StartDay_(start); }; g.Children.Add(b);
            }
            to.Children.Add(g); to.Visibility = Visibility.Visible;
        }
        /// Before anything is kept: what can be told, by what it is good for. One click puts the sentence in the field, right above.
        void First_()
        {
            Border card = Get<Border>("DayFirst"); if (card.Child != null) return; Func<string, string[], FrameworkElement> of = delegate(string what, string[] how) { StackPanel s = new StackPanel(); s.Children.Add(Label_(what, 17)); foreach (string x in how) { string say = x; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(12, 9, 12, 10); b.Margin = new Thickness(-12, s.Children.Count == 1 ? 8 : 0, -12, 0); TextBlock t = new TextBlock(); t.Text = say; t.FontSize = 14.5; t.TextWrapping = TextWrapping.Wrap; b.Content = t; b.ToolTip = Lang.T("Colocar no campo de texto"); AutomationProperties.SetName(b, say); b.Click += delegate { StartDay_(say); }; s.Children.Add(b); } return s; };
            Grid g = Beside_(new double[] { 1, 1, 1 }, of(Lang.T("Para não esquecer"), new string[] { Lang.T("Dentista segunda às 15h"), Up_(Lang.T("me lembra de pausar em 40 minutos")), Up_(Lang.T("fiquei de mandar o contrato sexta")) }), of(Lang.T("Para a casa"), new string[] { Up_(Lang.T("põe café e leite na lista")), Up_(Lang.T("anota trocar a pasta térmica")), Lang.T("Minhas receitas") }), of(Lang.T("Para o bolso"), new string[] { Up_(Lang.T("gastei 40 no iFood")), Lang.T("Paguei 120 de internet"), Lang.T("Quanto gastei este mês?") })); foreach (ColumnDefinition c in g.ColumnDefinitions) if (c.Width.IsAbsolute) c.Width = new GridLength(34); card.Child = g;
        }
        void Day_()
        {
            DateTime now = Moment_; string date = Talk.Upper(now.ToString(Lang.F("dddd, d 'de' MMMM"), Lang.Culture)); Say("DayTitle", date); Say("DayToday", date); StackPanel[] to = { Get<StackPanel>("Day0"), Get<StackPanel>("Day1"), Get<StackPanel>("Day2") }; foreach (StackPanel p in to) p.Children.Clear(); Get<Border>("DayTell").Visibility = If(!Blind_); Whole_(to[0], Blind_); if (Blind_) { Get<Border>("DayFirst").Visibility = Get<DockPanel>("DayHero").Visibility = Visibility.Collapsed; Get<TextBlock>("DayTitle").Visibility = Visibility.Visible; Shut_(to[0], Lang.T("O que está guardado não abriu"), Day_); return; }
            StackPanel all = new StackPanel(); List<string[]> untried = new List<string[]>(); DayCards(all, now, untried, true); List<Post> posts = Road_(now); bool lost = !example && (eventsLost || Agenda.Trouble != null), bare = all.Children.Count == 0 && !Waits_ && !lost && (example || events != null) && !posts.Exists(delegate(Post p) { return p.Own; }) && dayReply == null; DayKeeper_(bare); if (bare) { First_(); Get<WrapPanel>("DayIdeas").Visibility = Visibility.Collapsed; } else DaysOff_(posts, now); Get<Border>("DayFirst").Visibility = If(bare); Say("DayHint", bare ? Lang.T("Conte do seu jeito") : Lang.T("Gastei 40 no iFood, põe café na lista, dentista às 15h"));
            Played_(all, now); FrameworkElement road = bare && posts.Count == 0 ? null : RoadCard_(now); int others = all.Children.Count; Whole_(to[0], others == 0);
            // two columns, or three in a wide window; the road is the first card of the first one, and each of the others goes under the shortest
            Grid g = Get<Grid>("DayColumns"); double wide = g.ActualWidth; if (wide < 1) wide = Window.Width - 64; int across = others == 0 ? 1 : wide >= 1500 && others > 1 ? 3 : 2; double[] part = { 1.35, 1, 1 }; double sum = across == 3 ? 3.35 : across == 2 ? 2.35 : 1.35, room = wide - 14 * (across - 1); g.ColumnDefinitions[3].Width = new GridLength(across == 3 ? 14 : 0); g.ColumnDefinitions[4].Width = across == 3 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            List<FrameworkElement> cards = new List<FrameworkElement>(); foreach (FrameworkElement e in all.Children) { Border b = e as Border; if (b != null) { b.CornerRadius = new CornerRadius(20); b.Padding = new Thickness(24, 18, 24, 18); } cards.Add(e); } all.Children.Clear(); double[] high = new double[3]; for (int n = road == null ? 0 : -1; n < cards.Count; n++) { FrameworkElement e = n < 0 ? road : cards[n]; int at = 0; if (n >= 0) for (int i = 1; i < across; i++) if (high[i] < high[at] - 1) at = i; e.Margin = new Thickness(0, 0, 0, 14); to[at].Children.Add(e); e.Measure(new Size(room * part[at] / sum, double.PositiveInfinity)); high[at] += e.DesiredSize.Height; } if (road == null) Whole_(to[0], true);
            if (bare && road != null && cards.Count == 1 && across == 2) { double most = Math.Max(high[0], high[1]) - 14; road.Height = cards[0].Height = most; Border held = road as Border; if (held != null && held.Child != null) ((FrameworkElement)held.Child).VerticalAlignment = VerticalAlignment.Center; } /* side by side, with one thing each */
            double tall = Get<ScrollViewer>("DayPage").ActualHeight; if (tall < 1) tall = Window.Height; double used = 96 + 134 + 86 + 206 + Math.Max(high[0], high[1]) + 26; Get<DockPanel>("DayHero").Margin = new Thickness(4, Math.Max(4, (tall - used) * .38), 0, 22); // a little above the middle, as in the conversation
        }

        /// For the pictures: what a real list looks like, with more than one thing left halfway and nothing with a time.
        void SampleHalves_(Diary d)
        {
            Only(); d.Alarms.Clear(); sampleWalk = new Journey { Id = "x", End = "fail" }; for (int i = 1; i < 10; i++) sampleWalk.Steps.Add(new Stride { N = i, Say = Lang.T("Desenhando"), State = i == 6 || i == 9 ? "fail" : "ok", Ms = 900 }); string[][] all = { new string[] { Lang.T("Desenho de casa no Paint"), Lang.T("Desenha uma casa no Paint"), Lang.T("Fiz as paredes e o telhado. A janela saiu fora do lugar."), null, "2026-12-25 16:45:00" }, new string[] { Lang.T("Fotos da viagem por mês"), Lang.T("Separa as fotos da viagem por mês"), null, Lang.T("Três fotos não têm data. Deixo na pasta de dezembro?"), "2026-12-25 14:20:00" } };
            foreach (string[] v in all) { Topic t = new Topic { Id = "meio" + v[4], Name = v[0], Named = true, Count = 4, Time = v[4] }; t.Deed = new Deed { Request = v[1], Said = v[2], Question = v[3], Time = v[4], Steps = v[2] == null ? null : "x" }; d.Topics.Add(t); }
        }
        /// For the pictures: a week with things of every kind in it.
        static void SampleWeek_(Diary d)
        {
            Only(); Action<string, string, int, string> add = delegate(string title, string at, int minutes, string place) { d.Events.Add(new Event { Title = title, At = at, Minutes = minutes, Place = place }); }; add(Lang.T("Dentista"), "2026-12-26 15:00:00", 60, Lang.T("Rua das Palmeiras, 12")); add(Lang.T("Aniversário da Lia"), "2026-12-26 00:00:00", 1440, null); add(Lang.T("Entrega do projeto"), "2026-12-29 10:30:00", 45, null); add(Lang.T("Academia"), "2026-12-26 07:30:00", 60, null);
            d.Pacts.Add(new Pact { What = Lang.T("Devolver a furadeira"), Mine = true, Due = "2026-12-23 00:00:00", Time = "2026-12-20 10:00:00" }); d.Pacts.Add(new Pact { What = Lang.T("Mandar as fotos da viagem"), Mine = false, Time = "2026-12-21 10:00:00" }); d.Alarms.Add(new Alarm { Kind = "reminder", Text = Lang.T("Lembrar do dentista"), At = "2026-12-26 14:00:00" });
        }
    }
}
