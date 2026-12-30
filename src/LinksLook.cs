using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace BoxBox
{
    /// Folded rows, two by two. The one that is open takes the whole width, and so does a closed one that is left without a pair, so there is never a hole beside a row.
    sealed class Pairs : StackPanel
    {
        const double Gap = 44, Least = 330; readonly List<Rect> at = new List<Rect>();
        static bool Open(UIElement e) { Panel p = e as Panel; return p == null || p.Children.Count > 2 && p.Children[2].Visibility == Visibility.Visible; }
        double Lay(double wide, bool measure)
        {
            at.Clear(); bool two = wide >= 2 * Least + Gap; double half = (wide - Gap) / 2, y = 0; List<UIElement> l = new List<UIElement>(); foreach (UIElement e in InternalChildren) if (e.Visibility == Visibility.Visible) l.Add(e); for (int i = 0; i < l.Count; i++)
            {
                bool pair = two && i + 1 < l.Count && !Open(l[i]) && !Open(l[i + 1]); if (!pair) { if (measure) l[i].Measure(new Size(wide, double.PositiveInfinity)); at.Add(new Rect(0, y, wide, l[i].DesiredSize.Height)); y += l[i].DesiredSize.Height; continue; }
                if (measure) { l[i].Measure(new Size(half, double.PositiveInfinity)); l[i + 1].Measure(new Size(half, double.PositiveInfinity)); } double high = Math.Max(l[i].DesiredSize.Height, l[i + 1].DesiredSize.Height); at.Add(new Rect(0, y, half, high)); at.Add(new Rect(half + Gap, y, half, high)); y += high; i++;
            } return y;
        }
        protected override Size MeasureOverride(Size s) { double wide = double.IsInfinity(s.Width) ? 1200 : s.Width; return new Size(wide, Lay(wide, true)); }
        protected override Size ArrangeOverride(Size s) { Lay(s.Width, false); int n = 0; foreach (UIElement e in InternalChildren) if (e.Visibility == Visibility.Visible) e.Arrange(at[n++]); else e.Arrange(new Rect()); return s; }
    }

    /// How the connections look: what is on now, what waits for the person, and every way to connect in sight, one touch away.
    sealed partial class Ui
    {
        StackPanel Twin_(StackPanel to, string title, string about) { StackPanel all = Rack_(to, title, about), s = (StackPanel)all.Parent; Pairs p = new Pairs(); p.Margin = all.Margin; p.Tag = all.Tag; s.Children.Remove(all); s.Children.Add(p); return p; }
        Border othersCard_;

        /// Each thing that is connected: its name, its brand and, for the ones without a brand, its drawing.
        void Linked_(List<string[]> near, List<string[]> far)
        {
            Phones all = Phones_; if (all.Door.On && all.Door.Guests.Count > 0) near.Add(new string[] { Lang.T("Painel"), null, "\uE8EA" }); foreach (Phone p in all.All) if (p.Paired && p.On) near.Add(new string[] { WayName_(p.Id), Brands.Of(p.Id), "\uE715" }); if (!string.IsNullOrEmpty(all.Cell)) near.Add(new string[] { "SMS", null, "\uE8BD" });
            if (!example && Letters.On) far.Add(new string[] { "E-mail", null, "\uE715" }); if (!example && House.On) far.Add(new string[] { "Home Assistant", "homeassistant", null }); if (!example && Songs.Linked) far.Add(new string[] { "Spotify", "spotify", null }); foreach (Seance s in Afloat_.Live) { string who = s.Name ?? Lang.T("Agente"); if (!far.Exists(delegate(string[] x) { return x[0] == who; })) far.Add(new string[] { who, Brands.Of(who), "\uE943" }); } foreach (Plug p in Links_) if (p.On) far.Add(new string[] { p.Name, Brands.Of(p.Name) ?? "mcp", null });
        }
        /// The file of what is connected could not be read now, which is not the same as nothing connected.
        bool Unlinked_ { get { if (example) return staged_ == "falha"; Phones p; return !Phones.Box.Read(out p); } }
        static string WayName_(string id) { string[] w = Array.Find(Ways_, delegate(string[] x) { return x[0] == id; }); Way o = w == null ? Way.Get(id) : null; return w != null ? w[1] : o != null ? o.Title : id; }
        Button Side_(string title, List<string[]> l, string glyph, Action go)
        {
            DockPanel d = new DockPanel(); StackPanel marks = new StackPanel(); marks.Orientation = Orientation.Horizontal; marks.Margin = new Thickness(0, 0, 14, 0); marks.VerticalAlignment = VerticalAlignment.Center; int most = l.Count > 3 ? 2 : l.Count; for (int i = 0; i < most; i++) { Border b = BrandPlate_(l[i][1], l[i][2], 52, "Text"); b.Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0); marks.Children.Add(b); } if (l.Count > most) { Border b = Plate_("", 52, "Text"); TextBlock n = Label_("+" + (l.Count - most), 15); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center; b.Child = n; b.Margin = new Thickness(6, 0, 0, 0); marks.Children.Add(b); } if (l.Count == 0) marks.Children.Add(Plate_(glyph, 52, "SoftText")); d.Children.Add(marks);
            string about = l.Count == 0 ? Unlinked_ ? Lang.T("Sem leitura") : Lang.T("Nada ligado") : Talk.List(l.ConvertAll<string>(delegate(string[] x) { return x[0]; })); StackPanel s = new StackPanel(); s.MaxWidth = 210; s.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Label_(title, 16)); s.Children.Add(Brief_(about)); d.Children.Add(s); Button all = new Button(); all.Style = (Style)Window.Resources["Row"]; all.Padding = new Thickness(8, 8, 14, 8); all.Content = d; all.ToolTip = about; AutomationProperties.SetName(all, title + ", " + about); all.Click += delegate { go(); }; return all;
        }
        void Sight_(FrameworkElement card) { if (card != null) card.BringIntoView(new Rect(0, -110, 10, Math.Min(card.ActualHeight, 400) + 130)); }
        /// What is connected to this computer now: the phone at one side, the house and the programs at the other, each with its brand, and the way between them lit where it is open.
        void Reached_(Grid g)
        {
            List<string[]> near = new List<string[]>(), far = new List<string[]>(); Linked_(near, far); Converter<string[], string> say = delegate(string[] x) { return x[0]; }; string now = string.Join(",", near.ConvertAll<string>(say).ToArray()) + "|" + string.Join(",", far.ConvertAll<string>(say).ToArray()) + dark + Unlinked_; if (g.Tag as string == now) return; g.Tag = now; g.Children.Clear(); g.ColumnDefinitions.Clear(); for (int i = 0; i < 5; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = i % 2 == 0 ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
            Face f = Face_(60, near.Count + far.Count > 0 ? Mood.Happy : Mood.Calm, 3, null); f.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(f, Lang.T("Este computador")); FrameworkElement[] row = { Side_(Lang.T("Celular"), near, "\uE8EA", delegate { Sight_(pocket_); }), Lane__(near.Count > 0 ? 1 : 0), f, Lane__(far.Count > 0 ? 1 : 0), Side_(Lang.T("Casa e programas"), far, "\uE80F", delegate { Sight_(othersCard_); }) }; for (int i = 0; i < 5; i++) { Grid.SetColumn(row[i], i); g.Children.Add(row[i]); }
        }

        // ---- what waits for the person
        /// Whether all that an agent asks fits in the first card: then it is answered there, with the same data and the same answers of the conversation. Anything with a warning, or long, is read in its place.
        internal static bool Plain_(Query q) { return !q.Write && q.Options.Count > 0 && q.Options.Count <= 3 && q.Lines.Count <= 3 && q.Lines.TrueForAll(delegate(string[] x) { return x[0] != Lang.T("Atenção") && x[1].Length <= 160 && x[1].IndexOf('\n') < 0; }); }
        FrameworkElement Await_(FrameworkElement mark, string title, string about, FrameworkElement more, string color, params Button[] ways)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 12, 0, 0); WrapPanel side = new WrapPanel(); side.VerticalAlignment = VerticalAlignment.Center; side.Margin = new Thickness(20, 0, 0, 0); foreach (Button b in ways) { b.Margin = new Thickness(side.Children.Count == 0 ? 0 : 8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; side.Children.Add(b); } DockPanel.SetDock(side, Dock.Right); d.Children.Add(side); mark.Margin = new Thickness(0, 0, 14, 0); mark.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(mark);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock t = Label_(title, 15); t.TextWrapping = TextWrapping.Wrap; AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); s.Children.Add(t); TextBlock m = Small(about); m.TextWrapping = TextWrapping.Wrap; if (color != null) m.SetResourceReference(TextBlock.ForegroundProperty, color); s.Children.Add(m); if (more != null) s.Children.Add(more); d.Children.Add(s); return d;
        }
        /// Everything that stopped to wait for the person, at the top of the page, with the answer or the way to it right there. With nothing waiting there is nothing here.
        void Asks_(StackPanel to)
        {
            bool lost = Unlinked_; string now = agentWait + "/" + phoneBusy + dark + lost; List<Seance> asks = Afloat_.Live.FindAll(delegate(Seance x) { return x.Query != null; }); foreach (Seance s in asks) now += "|" + s.Id + s.Query.N; Phones all = Phones_; DateTime n = Moment_; List<Phone> stuck = all.All.FindAll(delegate(Phone p) { return !p.Paired || p.Trouble != null && p.On; }); foreach (Phone p in stuck) now += "|" + p.Id + p.Paired + p.Trouble; bool door = all.Door.On && all.Door.Guests.Count == 0; now += door; List<Plug> shut = Links_.FindAll(delegate(Plug p) { return p.On && p.Trouble != null && linkBusy != p.Id; }); foreach (Plug p in shut) now += "|" + p.Id + p.Trouble; if (to.Tag as string == now) return; to.Tag = now; Glide.Clear(to); int count = asks.Count + stuck.Count + (door ? 1 : 0) + (lost ? 1 : 0) + shut.Count; if (count == 0) return;
            Border line = Rule(); line.Margin = new Thickness(0, 14, 0, 0); to.Children.Add(line); if (lost) to.Children.Add(Await_(Plate_("\uE7BA", 40, "Text"), Lang.T("Não consegui ler o que está ligado"), Lang.T("O arquivo está ocupado. O que já estava ligado continua funcionando."), null, null, Retry_(delegate { to.Tag = null; ShowAssist(); }))); foreach (Seance a in asks)
            {
                Seance s = a; Query q = s.Query; string who = s.Name ?? Lang.T("Agente"), mark = s.Id + "/" + q.N; List<Button> ways = new List<Button>(); StackPanel facts = null; Button see = Act(Lang.T("Ver a conversa"), delegate { agentTalk = s.Id; Reveal_("agents"); ShowAssist(); }); if (!Plain_(q)) see.Content = Lang.T("Ver a pergunta"); ways.Add(see); if (Plain_(q))
                {
                    facts = new StackPanel(); facts.Margin = new Thickness(0, 6, 0, 0); foreach (string[] x in q.Lines) { DockPanel r = new DockPanel(); r.Margin = new Thickness(0, 2, 0, 0); TextBlock h = Small(x[0]); h.MinWidth = 118; h.Margin = new Thickness(0, 0, 12, 0); r.Children.Add(h); bool code = x[0] != Lang.T("Nas palavras dele"); TextBlock v = new TextBlock(new Run(x[1])); v.FontSize = 13; v.TextWrapping = TextWrapping.Wrap; v.VerticalAlignment = VerticalAlignment.Center; if (code) v.FontFamily = new FontFamily("Cascadia Mono, Consolas"); r.Children.Add(v); facts.Children.Add(r); }
                    bool sent = agentWait == mark; List<Option_> l = new List<Option_>(q.Options); l.Sort(delegate(Option_ x, Option_ y) { return x.Yes.CompareTo(y.Yes); }); Option_ first = q.Options.Find(delegate(Option_ o) { return o.Yes && o.Name.StartsWith(Lang.T("Permitir uma vez"), StringComparison.Ordinal); }); foreach (Option_ o in l) { Option_ y = o; Button b = Act(y.Name, delegate { Bid_(new Bid { Kind = "pick", To = s.Id, N = q.N, Option = y.Id }, mark); }); if (y == first) b.Style = (Style)Window.Resources["Primary"]; b.IsEnabled = !sent; ways.Add(b); }
                }
                to.Children.Add(Await_(BrandPlate_(Brands.Of(who), "\uE943", 40, "Text"), who + Lang.T(" espera você") + ": " + Talk.Lower(q.Title ?? ""), string.IsNullOrEmpty(s.Title) ? Lang.T("Conversa sem nome") : s.Title, facts, null, ways.ToArray()));
            }
            if (door) to.Children.Add(Await_(Plate_("\uE8EA", 40, "Text"), Lang.T("Falta conectar o celular ao Painel"), Lang.T("Os passos estão logo abaixo."), null, null, Act(Lang.T("Ver os passos"), delegate { Sight_(pocket_); })));
            foreach (Phone x in stuck) { Phone p = x; bool code = !p.Paired; to.Children.Add(Await_(BrandPlate_(Brands.Of(p.Id), "\uE715", 40, "Text"), code ? Lang.T("Falta terminar de ligar: ") + WayName_(p.Id) : WayName_(p.Id) + Lang.T(" parou"), code ? p.Waits(n) ? p.Id == "whatsapp" || p.Id == "signal" ? Lang.T("Falta ligar pelo celular.") : Lang.T("Falta a primeira mensagem, para eu saber que é você.") : Lang.T("O código venceu. Crie outro para continuar.") : p.Trouble, null, code ? null : "Hot", code ? Act(Lang.T("Ver os passos"), delegate { Sight_(pocket_); }) : Act(phoneBusy == p.Id ? Lang.T("Conferindo…") : Lang.T("Tentar de novo"), delegate { PhoneTry(p.Id); }))); }
            foreach (Plug x in shut) { Plug p = x; to.Children.Add(Await_(BrandPlate_(Brands.Of(p.Name) ?? "mcp", null, 40, "Text"), p.Name + Lang.T(" parou"), p.Trouble, null, "Hot", Act(p.Locked ? Lang.T("Pôr a chave") : Lang.T("Ver"), delegate { Reveal_("tools"); }))); }
        }

        // ---- the ways to talk from the phone
        /// What is different in each one, in few words. The rest is said when it opens.
        static readonly Dictionary<string, string> Brief__ = new Dictionary<string, string> { { "whatsapp", Lang.T("Sua própria conversa. Não oficial.") }, { "telegram", Lang.T("Conversa e avisos. Leva uns 2 minutos.") }, { "discord", Lang.T("Mensagem direta de um bot só seu.") }, { "ntfy", Lang.T("Só avisos, sem criar conta.") }, { "sms", Lang.T("Por Bluetooth, sem app e sem internet.") }, { "slack", Lang.T("Em um espaço onde você instala apps.") }, { "teams", Lang.T("Conta do trabalho ou da escola.") }, { "matrix", Lang.T("Pelo Element, com conta só para mim.") }, { "mattermost", Lang.T("Um bot no servidor da sua equipe.") }, { "zulip", Lang.T("Um bot só seu na sua organização.") }, { "signal", Lang.T("Em Recado para mim. Não oficial.") }, { "mail", Lang.T("Só avisos, para o seu próprio e-mail.") } };
        void Begin_(string id)
        {
            phoneSaid = null; if (id == "sms") { cellSaid = null; phoneOpen = "sms"; cells = example ? null : Texts.Paired(); if (!OnlyCell_()) ShowAssist(); return; } phoneOpen = id; if (id == "ntfy") PhoneSet(delegate(Phones x) { x.All.RemoveAll(delegate(Phone y) { return y.Id == id; }); x.All.Add(new Phone { Id = id, To = "box-box-" + Phone.Secret(24), On = true }); }); else ShowAssist();
        }
        Button WayTile_(string id, string title, string full)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = new Thickness(12, 9, 12, 10); DockPanel d = new DockPanel(); string brand = Brands.Of(id); FrameworkElement mark; if (brand != null) mark = Brand_(brand, 24, "Text"); else { TextBlock g = Symbol(id == "sms" ? "\uE8BD" : "\uE715", "Text"); g.FontSize = 22; g.Width = 24; mark = g; } mark.Margin = new Thickness(0, 0, 14, 0); mark.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(mark); TextBlock plus = Symbol("\uE710", "SoftText"); plus.FontSize = 13; plus.Width = double.NaN; plus.Margin = new Thickness(12, 0, 0, 0); plus.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(plus, Dock.Right); d.Children.Add(plus);
            StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Label_(title, 14)); s.Children.Add(Brief_(Brief__[id])); d.Children.Add(s); b.Content = d; b.ToolTip = full; AutomationProperties.SetName(b, Lang.T("Ligar ") + title); AutomationProperties.SetHelpText(b, full); b.Click += delegate { Begin_(id); }; return b;
        }
        /// First what is connected, with what can be done with it; then the one being connected, with its steps; then every other way, each one a touch away.
        void PhoneRows(StackPanel to)
        {
            Phones all = Phones_; DateTime n = Moment_; string now = phoneOpen + "/" + phoneBusy + "/" + phoneGone + "/" + phoneSaid + "/" + all.Cell + cellBusy + cellSaid + cellMark; foreach (Phone p in all.All) now += "|" + p.Mark + p.To + p.Show + p.Step + p.Trouble + p.Who + p.Waits(n); if (to.Tag as string == now) return; to.Tag = now; Glide.Clear(to); List<string[]> ways = new List<string[]>(Ways_); ways.Add(new string[] { "sms", "SMS", Lang.T("Lê e manda pelo seu celular, por Bluetooth. Sem app, sem conta e sem internet.") }); foreach (Way w in Way.More) ways.Add(new string[] { w.Id, w.Title, w.About });
            List<StackPanel> on = new List<StackPanel>(); List<string[]> rest = new List<string[]>(); foreach (string[] x in ways) { string[] w = x; bool sms = w[0] == "sms"; if (!(sms ? !string.IsNullOrEmpty(all.Cell) : all.Get(w[0]) != null) && phoneOpen != w[0]) { rest.Add(w); continue; } StackPanel c = new StackPanel(); if (sms) SmsRow(c, all); else PhoneRow(c, w, all.Get(w[0]), n); on.Add(c); } Twos_(to, on); if (rest.Count == 0) return; if (on.Count > 0) to.Children.Add(Rule());
            TextBlock head = Label_(on.Count == 0 && !all.Door.On ? Lang.T("Ou converse por um app que você já usa") : Lang.T("Ligar mais um"), 14); head.Margin = new Thickness(0, 14, 0, 4); to.Children.Add(head); System.Windows.Controls.Primitives.UniformGrid g = Fitted_(290, 3); g.Margin = new Thickness(-12, 0, -12, 8); foreach (string[] w in rest) g.Children.Add(WayTile_(w[0], w[1], w[2])); to.Children.Add(g);
        }

        // ---- what the phone may do
        /// The switch of a permission and, before it, by which of the connected ways it is worth. kind: "all", "talk", "voice" or "door".
        FrameworkElement Worth_(string kind, CheckBox c)
        {
            StackPanel s = new StackPanel(), marks = new StackPanel(); s.Orientation = marks.Orientation = Orientation.Horizontal; marks.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(marks); if (c != null) { c.Margin = new Thickness(16, 0, 0, 0); s.Children.Add(c); } string shown = null;
            assistShow.Add(delegate
            {
                List<string[]> l = new List<string[]>(); if (kind != "door") foreach (Phone p in Phones_.All) if (p.Paired && p.On && (kind == "all" || p.Id != "ntfy" && p.Id != "mail")) l.Add(new string[] { WayName_(p.Id), Brands.Of(p.Id), "\uE715" }); if (kind != "all" && kind != "voice" && Phones_.Door.On && Phones_.Door.Guests.Count > 0) l.Add(new string[] { Lang.T("Painel"), null, "\uE8EA" }); bool on = c == null || c.IsChecked == true; string now = on + string.Join(",", l.ConvertAll<string>(delegate(string[] x) { return x[0]; }).ToArray()); if (now == shown) return; shown = now; marks.Children.Clear();
                foreach (string[] x in l) { FrameworkElement m; if (x[1] != null) m = Brand_(x[1], 16, on ? "Text" : "SoftText"); else { TextBlock g = Symbol(x[2], on ? "Text" : "SoftText"); g.Width = double.NaN; g.FontSize = 16; g.VerticalAlignment = VerticalAlignment.Center; m = g; } m.Margin = new Thickness(9, 0, 0, 0); marks.Children.Add(m); } marks.ToolTip = l.Count == 0 ? null : Lang.T("Vale por ") + Talk.List(l.ConvertAll<string>(delegate(string[] x) { return x[0]; }));
            }); return s;
        }
        /// What only the panel gives, while it is off.
        FrameworkElement Invite_()
        {
            Button b = Act(Lang.T("Ligar o Painel"), delegate { doorOpen = 1; PhoneSet(delegate(Phones x) { x.Door.On = true; Ready_(x.Door); }); LookTail(false); Sight_(pocket_); }); FrameworkElement f = Line(Lang.T("Mais pelo Painel"), "!" + Lang.T("Ver a tela, trocar arquivos e acompanhar as sessões de IA só funcionam por ele."), b); assistShow.Add(delegate { f.Visibility = If(!Phones_.Door.On); }); return f;
        }
    }
}
