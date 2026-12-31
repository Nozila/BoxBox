using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// The parts of the program as living things, in two drawings that are still being chosen. "a": a card for each part with what it gives at this moment. "b": one scene with the screen and the keyboard of the person, where each thing leaves when its part is turned off. With no draft, the page is the one of always.
    sealed partial class Ui
    {
        internal static string AreaDraft_ = "a"; /// Only the pictures set it.
        bool Drafted_()
        {
            if (AreaDraft_ != "a" && AreaDraft_ != "b") return false; StackPanel page_ = board = Get<StackPanel>("AreasPart"); rows = areaShow; after = delegate { }; first = true; page_.Children.Add(AreaDraft_ == "a" ? Showcase_() : Room__());
            StackPanel aside = new StackPanel(); board = aside; pair = null; DataBox(); Button bye = Act(Lang.T("Desinstalar"), delegate { if (example) return; try { using (Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--uninstall") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a janela de desinstalar. Tente de novo.")); } }); Box(Lang.T("Remover"), Line(Lang.T("Tirar o Box Box deste computador"), "!" + Lang.T("Uma janela mostra o que sai e pergunta se você quer guardar seus dados."), bye));
            List<FrameworkElement> l = new List<FrameworkElement>(); foreach (Border b in aside.Children) { FrameworkElement e = (FrameworkElement)b.Child; b.Child = null; l.Add(e); } board = page_; spots_["share"] = l[1]; spots_["leave"] = l[2]; Border data = Slab_(Map_(new FrameworkElement[][] { new FrameworkElement[] { l[0] }, new FrameworkElement[] { l[1] }, new FrameworkElement[] { l[2] } })); if (AreaDraft_ == "a") page_.Children.Add(Title__(Lang.T("Dados e remoção"), Lang.T("O que é seu fica neste computador até você levar ou apagar."))); else data.Margin = new Thickness(0, 14, 0, 0); page_.Children.Add(data); return true;
        }

        // ---- what both of them ask
        /// The order of the menu; the light of the keyboard, which has no tab, closes it.
        static readonly string[] AreaOrder_ = { "agent", "games", "pc", "day", "keys" };
        CheckBox Gate_(Area a)
        {
            CheckBox c = new CheckBox(); c.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(c, a.Name); ToolTipService.SetShowOnDisabled(c, true); c.Click += delegate { Turn(a.Id, c.IsChecked == true); };
            areaShow.Add(delegate { bool on = config.Has(a.Id), only = on && config.Areas != null && config.Areas.Count <= 1; c.IsChecked = on; c.IsEnabled = !only; c.ToolTip = only ? Lang.T("Pelo menos um setor fica ligado.") : on ? Lang.T("Ao desligar") + ": " + Talk.Lower(Stops_(a.Id)) : null; }); return c;
        }
        /// What really stops with a part, as Config.Working and the program near the clock do it.
        string Stops_(string id)
        {
            switch (id)
            {
                case "agent": return Lang.T("O atalho e a voz param de atender, e eu não uso mais programas por você.");
                case "games": return Lang.T("Sem números sobre o jogo, sem gravação e sem modo de jogo.");
                case "pc": return Lang.T("Eu paro de mexer em energia, ventoinhas, temperatura e carga. A faixa da barra de tarefas some.");
                case "keys": return Lang.T("As cores do teclado e dos aparelhos com luz deixam de seguir o Box Box.");
                default: return config.Has("agent") ? Lang.T("As páginas saem do menu. Os lembretes ainda tocam pelo Agente.") : Lang.T("As páginas saem do menu e os lembretes param de tocar.");
            }
        }
        bool AreaBlind_ { get { return Waits_ || Fails_; } }
        bool AreaNone_ { get { return example && staged_ == "vazio"; } }
        /// What of the person is kept in a part and does not go away with it, counted now. "" when there is nothing or it could not be counted.
        string Held_(string id)
        {
            if (id == "keys" || AreaBlind_ || AreaNone_ || !example && (id == "games" || id == "pc") && bookStamp < 0) return ""; List<string> l = new List<string>(); Action<System.Collections.ICollection, string, string> put = delegate(System.Collections.ICollection of, string one, string many) { int n = of == null ? 0 : of.Count; if (n > 0) l.Add(n.ToString("#,0", Lang.Culture) + " " + (n == 1 ? one : many)); };
            if (id == "agent") { put(diary.Memories, Lang.T("memória"), Lang.T("memórias")); put(routines, Lang.T("tarefa ensinada"), Lang.T("tarefas ensinadas")); } else if (id == "games") { put(book.Sessions, Lang.T("partida"), Lang.T("partidas")); put(book.Tests, Lang.T("teste"), Lang.T("testes")); } else if (id == "pc") { put(book.Failures, Lang.T("queda"), Lang.T("quedas")); put(book.Changes, Lang.T("mudança"), Lang.T("mudanças")); } else { put(diary.Notes, Lang.T("nota"), Lang.T("notas")); put(diary.Shopping, Lang.T("item de compra"), Lang.T("itens de compra")); put(diary.Recipes, Lang.T("receita"), Lang.T("receitas")); }
            return l.Count == 0 ? "" : Lang.T("Guardado: ") + Talk.List(l);
        }
        int MenuPages_ { get { List<string> l = new List<string>(); foreach (Area.Tab t in Area.Tabs) foreach (string[] p in Area.Open(t, config, !plainBoard)) if (!l.Contains(p[0])) l.Add(p[0]); return l.Count; } }
        int AwayPages_ { get { List<string> l = new List<string>(); foreach (Area a in Area.All) if (!config.Has(a.Id)) foreach (string[] p in Area.Away(a.Id, config, !plainBoard)) if (!l.Contains(p[0])) l.Add(p[0]); return l.Count; } } /* some pages belong to two parts */
        DateTime selfAt_ = DateTime.MinValue; string selfSaid_ = "–";
        /// The memory of now, asked to Windows at most every four seconds.
        string SelfMemory_() { if (example) return AreaBlind_ ? "–" : Tied(Drawer.Size(148L << 20)); if ((DateTime.UtcNow - selfAt_).TotalSeconds < 4) return selfSaid_; selfAt_ = DateTime.UtcNow; long m; double c; selfSaid_ = Hoard.Self(out m, out c) ? Tied(Drawer.Size(m)) : "–"; return selfSaid_; }
        StackPanel Tell__(double size, string under, Func<string> says, Func<string> more) { StackPanel s = new StackPanel(); TextBlock n = Figure_("", size), u = Small(under); u.TextWrapping = TextWrapping.Wrap; u.Margin = new Thickness(1, 1, 0, 0); s.Children.Add(n); s.Children.Add(u); areaShow.Add(delegate { n.Text = says(); string x = more == null ? null : more(); u.Text = under + (string.IsNullOrEmpty(x) ? "" : x); }); return s; }
        /// A place with nothing to show yet, or that could not be read: its drawing and one line.
        FrameworkElement Bare__(string glyph, string text) { StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock g = Symbol(glyph, "SoftText"); g.FontSize = 30; g.Width = double.NaN; g.HorizontalAlignment = HorizontalAlignment.Center; g.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(g); TextBlock t = Small(text); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.MaxWidth = 250; s.Children.Add(t); return s; }
        FrameworkElement Unread__(Area a) { return Bare__(a.Glyph, Waits_ ? Lang.T("Lendo") : Lang.T("Não consegui ler agora")); }
        /// The last thing asked and what I answered.
        bool Said__(out string asked, out string said) { asked = said = null; if (AreaNone_) return false; foreach (Line x in diary.Talk) if (string.IsNullOrEmpty(x.Text)) continue; else if (x.Mine) { asked = x.Text; said = null; } else if (asked != null) said = Craft.Bare(x.Text).Replace('\n', ' '); return asked != null; }
        static Border Bubble__(string text, string ground, int lines, bool mine) { TextBlock t = new TextBlock(); t.Text = text; t.FontSize = 13.5; t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.LineHeight = 19; t.MaxHeight = 19 * lines; if (ground == "Accent") t.SetResourceReference(TextBlock.ForegroundProperty, "OnAccent"); Border b = new Border(); b.Padding = new Thickness(13, 8, 13, 9); b.CornerRadius = mine ? new CornerRadius(14, 14, 4, 14) : new CornerRadius(14, 14, 14, 4); b.SetResourceReference(Border.BackgroundProperty, ground); b.Child = t; b.HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left; return b; }

        // ---- "a": what each part gives, alive
        const double Stage__ = 150;
        FrameworkElement Showcase_()
        {
            StackPanel all = new StackPanel(); DockPanel sum = new DockPanel(); TextBlock how = Small(Lang.T("Desligado, um setor sai do menu e para de rodar. O que ele guardou fica aqui e volta ao ligar.")); how.TextWrapping = TextWrapping.Wrap; how.VerticalAlignment = VerticalAlignment.Center; how.Margin = new Thickness(26, 0, 0, 0); foreach (FrameworkElement e in Sums_()) { e.Margin = new Thickness(0, 0, 34, 0); sum.Children.Add(e); } sum.Children.Add(how); Border head = Slab_(sum); head.Padding = new Thickness(22, 12, 22, 14); all.Children.Add(head);
            all.Children.Add(Group__(Lang.T("Jogo e computador"), Lang.T("Partidas, temperaturas e a luz do teclado."), new string[] { "games", "pc", "keys" }, new int[][] { new int[] { 0, 0, 10 }, new int[] { 0, 10, 7 }, new int[] { 0, 17, 7 } }, new int[][] { new int[] { 0, 0, 24 }, new int[] { 1, 0, 12 }, new int[] { 1, 12, 12 } }));
            all.Children.Add(Group__(Lang.T("Agente e rotina"), Lang.T("Quem faz por você e o que lembra do seu dia."), new string[] { "agent", "day" }, new int[][] { new int[] { 0, 0, 14 }, new int[] { 0, 14, 10 } }, new int[][] { new int[] { 0, 0, 14 }, new int[] { 0, 14, 10 } })); return all;
        }
        /// The name of a group, away from the one before it and close to what is its own.
        StackPanel Title__(string name, string what) { StackPanel s = new StackPanel(); s.Margin = new Thickness(4, 34, 4, 12); TextBlock t = Label_(name, 20); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); s.Children.Add(t); TextBlock u = Small(what); u.TextWrapping = TextWrapping.Wrap; u.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(u); return s; }
        /// The parts that go together, under their name. Each place is a row, a column of 24 and how many of them.
        FrameworkElement Group__(string name, string what, string[] ids, int[][] wide, int[][] medium)
        {
            StackPanel all = new StackPanel(); all.Children.Add(Title__(name, what)); Grid g = new Grid(); all.Children.Add(g); List<Border> cards = new List<Border>(); foreach (string id in ids) { Border b = Alive_(Area.Get(id)); cards.Add(b); g.Children.Add(b); } for (int i = 0; i < 24; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); int had = -1; Action<int> lay = delegate(int k)
            {
                if (k == had) return; had = k; g.RowDefinitions.Clear(); for (int i = 0; i < cards.Count; i++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); for (int i = 0; i < cards.Count; i++) { int[] at = k == 0 ? wide[i] : k == 1 ? medium[i] : new int[] { i, 0, 24 }; Grid.SetRow(cards[i], at[0]); Grid.SetColumn(cards[i], at[1]); Grid.SetColumnSpan(cards[i], at[2]); cards[i].Margin = new Thickness(at[1] == 0 ? 0 : 7, at[0] == 0 ? 0 : 14, at[1] + at[2] == 24 ? 0 : 7, 0); }
            }; lay(0); g.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) lay(e.NewSize.Width >= 1060 ? 0 : e.NewSize.Width >= 600 ? 1 : 2); }; return all;
        }
        FrameworkElement[] Sums_() { return new FrameworkElement[] { Tell__(34, Lang.T("Páginas no menu"), delegate { return MenuPages_.ToString(); }, delegate { int n = AwayPages_; return n == 0 ? null : ", " + n + Lang.T(" fora"); }), Tell__(34, Lang.T("RAM que eu uso agora"), SelfMemory_, null) }; }
        Border Alive_(Area x)
        {
            Area a = x; DockPanel all = new DockPanel(); DockPanel top = new DockPanel(); CheckBox gate = Gate_(a); DockPanel.SetDock(gate, Dock.Right); top.Children.Add(gate); TextBlock sign = Symbol(a.Glyph, "Text"), name = Label_(a.Name, 17); sign.Width = double.NaN; sign.Margin = new Thickness(0, 0, 10, 0); sign.VerticalAlignment = name.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(sign); top.Children.Add(name); DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); TextBlock is_ = Brief_(a.About + "."); is_.ToolTip = is_.Text; is_.Margin = new Thickness(0, 5, 0, 0); DockPanel.SetDock(is_, Dock.Top); all.Children.Add(is_); TextBlock foot = Small(""); foot.TextWrapping = TextWrapping.Wrap; foot.TextTrimming = TextTrimming.CharacterEllipsis; foot.LineHeight = 18; foot.MaxHeight = 54; foot.Margin = new Thickness(0, 12, 0, 0); DockPanel.SetDock(foot, Dock.Bottom); all.Children.Add(foot);
            Grid seen = new Grid(); seen.Height = a.Id == "agent" || a.Id == "day" ? 128 : Stage__; /* these two have less to show */ seen.Margin = new Thickness(0, 12, 0, 0); seen.IsHitTestVisible = false; all.Children.Add(seen); string shown = null; areaShow.Add(delegate
            {
                bool on = config.Has(a.Id); List<string> names = (on ? Area.Shown(a.Id, config, !plainBoard) : Area.Away(a.Id, config, !plainBoard)).ConvertAll<string>(delegate(string[] p) { return p[1]; }); string held = Held_(a.Id); foot.Text = Tied(on ? a.Id == "keys" ? Lang.T("Segue o efeito escolhido em Sua mesa.") : Lang.T("No menu: ") + Talk.List(names) + "." : (names.Count == 0 ? Lang.T("Desligado") : Lang.T("Fora do menu: ") + Talk.List(names)) + "." + (held == "" ? "" : " " + held + ".")); foot.ToolTip = foot.Text;
                name.SetResourceReference(TextBlock.ForegroundProperty, on ? "Text" : "SoftText"); sign.SetResourceReference(TextBlock.ForegroundProperty, on ? "Text" : "SoftText"); double to = on ? 1 : .34; if (seen.Opacity != to) { seen.Opacity = to; } string now = Sign__(a.Id); if (now == shown) return; shown = now; seen.Children.Clear(); seen.Children.Add(Give_(a));
            }); Border b = Slab_(all); b.Padding = new Thickness(20, 13, 20, 15); return b;
        }
        /// What changes the picture of a part: only then it is drawn again.
        string Sign__(string id)
        {
            string s = dark + "|" + staged_ + "|"; if (AreaBlind_) return s; string a, b; if (id == "games") return s + bookStamp + "|" + jacketArt.Count; if (id == "pc") return s + Math.Round(last.CpuTemp) + "|" + Math.Round(last.GpuTemp); if (id == "agent") { Said__(out a, out b); return s + a + "|" + b; } if (id == "day") { List<Post> l = AreaNone_ ? new List<Post>() : Next__(Moment_); return s + (l.Count == 0 ? "" : l[0].Title + Left_(l[0], Moment_) + l.Count); } return s + plainBoard;
        }
        FrameworkElement Give_(Area a)
        {
            if (a.Id == "keys") { if (plainBoard) return Bare__(a.Glyph, Lang.T("Não encontrei esse teclado neste computador.")); Keybed k = example ? new Keybed(Board_.Sample, true) : new Keybed(); k.HorizontalAlignment = HorizontalAlignment.Center; k.VerticalAlignment = VerticalAlignment.Center; k.Loaded += delegate { k.Tint(); }; k.Tint(); return k; } if (AreaBlind_) return Unread__(a);
            if (a.Id == "pc")
            {
                if (AreaNone_ || last.CpuTemp <= 0 && last.GpuTemp <= 0) return Bare__(a.Glyph, Lang.T("Sem leitura de temperatura agora.")); System.Windows.Controls.Primitives.UniformGrid two = new System.Windows.Controls.Primitives.UniformGrid(); two.Columns = 2; HeatDial c = new HeatDial(), g = new HeatDial(); c.Set("CPU", last.CpuTemp, 0, "", "Cpu", false); g.Set("GPU", last.GpuTemp, 0, "", "Gpu", false); two.Children.Add(c); two.Children.Add(g); return two;
            }
            if (a.Id == "day")
            {
                DateTime now = Moment_; List<Post> l = AreaNone_ ? new List<Post>() : Next__(now); if (l.Count == 0) return Bare__(a.Glyph, Lang.T("Nada marcado para as próximas horas.")); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Figure_(l[0].At <= now ? Lang.T("Agora") : BoxBox.Clock.Hour(l[0].At), 46)); TextBlock t = Label_(Up_(l[0].Title), 15); t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 42; s.Children.Add(t); s.Children.Add(Brief_(Left_(l[0], now))); if (l.Count > 1) { TextBlock n = Brief_(Lang.T("Depois: ") + BoxBox.Clock.Hour(l[1].At) + ", " + Up_(l[1].Title)); n.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(n); } return s;
            }
            if (a.Id == "agent")
            {
                string asked, said; bool any = Said__(out asked, out said); DockPanel d = new DockPanel(); Face f = Face_(74, Mood.Calm, 2, null); f.VerticalAlignment = VerticalAlignment.Center; f.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(f); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; if (any) { Border m = Bubble__(Up_(asked), "Chosen", 2, true); m.Margin = new Thickness(34, 0, 0, 8); s.Children.Add(m); } s.Children.Add(Bubble__(any ? said ?? Lang.T("Ainda sem resposta") : Lang.T("Peça qualquer coisa por texto ou voz."), "Fill", 3, false)); d.Children.Add(s); return d;
            }
            List<Moment> run; Session q = AreaNone_ ? null : LastRace_(out run); if (q == null) return Bare__(a.Glyph, Lang.T("A primeira partida medida aparece aqui.")); LastRace_(out run); DockPanel w = new DockPanel(); Border art = Jacket_(q.Id, Of(q.Id), 106, Stage__, false); art.Margin = new Thickness(0, 0, 20, 0); w.Children.Add(art); StackPanel h = new StackPanel(); h.Children.Add(Label_(q.Title(), 15)); h.Children.Add(Brief_(Up_(Ago_(Store.Time(q.When))) + ", " + Long(q.Seconds))); DockPanel.SetDock(h, Dock.Top); w.Children.Add(h); StackPanel n_ = new StackPanel(); n_.VerticalAlignment = VerticalAlignment.Bottom; n_.Margin = new Thickness(0, 0, 18, 0); n_.Children.Add(Figure_(q.Fps.ToString("0"), 52)); n_.Children.Add(Small(Lang.T("FPS em média"))); w.Children.Add(n_); Trail_ line = Rates_(run, 92); line.VerticalAlignment = VerticalAlignment.Bottom; w.Children.Add(line); return w;
        }

        // ---- "b": the screen and the keyboard of the person, with what is on in them
        /// The name of a thing and its switch, beside the thing.
        Border Tag__(string id)
        {
            Area a = Area.Get(id); StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; TextBlock g = Symbol(a.Glyph, "Text"), n = Label_(a.Name, 13.5); g.FontSize = 15; g.Width = double.NaN; g.Margin = new Thickness(0, 0, 9, 0); g.VerticalAlignment = n.VerticalAlignment = VerticalAlignment.Center; CheckBox c = Gate_(a); c.Margin = new Thickness(12, 0, 0, 0); s.Children.Add(g); s.Children.Add(n); s.Children.Add(c); Border b = new Border(); b.CornerRadius = new CornerRadius(19); b.Padding = new Thickness(13, 5, 8, 5); b.BorderThickness = new Thickness(1); b.SetResourceReference(Border.BorderBrushProperty, "CardEdge"); b.Child = s; b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Top; areaShow.Add(delegate { b.Background = new SolidColorBrush(dark ? Color.FromRgb(30, 31, 35) : Colors.White); }); return b;
        }
        /// A thing in the scene, gone while its part is off.
        FrameworkElement Prop__(string id, FrameworkElement tag, bool under, bool right, Func<FrameworkElement> draw)
        {
            StackPanel s = new StackPanel(); Grid thing = new Grid(); thing.IsHitTestVisible = false; thing.HorizontalAlignment = tag.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left; thing.Margin = under ? new Thickness(0, 9, 0, 0) : new Thickness(0, 0, 0, 9); if (!under) s.Children.Add(thing); s.Children.Add(tag); if (under) s.Children.Add(thing); string shown = null; areaShow.Add(delegate { bool on = config.Has(id); string now = on + Sign__(id); if (now == shown) return; bool leaves = shown != null; shown = now; thing.Children.Clear(); if (!on) return; FrameworkElement e = draw(); if (e == null) return; thing.Children.Add(e); if (leaves && Moves) Glide.Come(e, 0, Glide.Near, 0, Glide.Calm); }); return s;
        }
        Border Float__(double wide, UIElement inside) { Border b = new Border(); b.MaxWidth = wide; b.CornerRadius = new CornerRadius(14); b.Padding = new Thickness(14, 11, 14, 12); b.BorderThickness = new Thickness(1); b.SetResourceReference(Border.BorderBrushProperty, "CardEdge"); b.Background = new SolidColorBrush(dark ? Color.FromRgb(30, 31, 35) : Colors.White); b.Child = inside; return b; }
        FrameworkElement Room__()
        {
            Grid screen = new Grid(); screen.ClipToBounds = true; Border wall = new Border(); wall.CornerRadius = new CornerRadius(12); screen.Children.Add(wall); Border shade = new Border(); shade.CornerRadius = new CornerRadius(12); shade.Background = new SolidColorBrush(Color.FromArgb(84, 0, 0, 0)); screen.Children.Add(shade);
            FrameworkElement game = Prop__("games", Tag__("games"), true, false, delegate
            {
                if (AreaBlind_ || AreaNone_) { TextBlock t = Small(AreaNone_ ? Lang.T("Os números do jogo aparecem aqui.") : Waits_ ? Lang.T("Lendo") : Lang.T("Não consegui ler agora")); return Float__(300, t); } int had = config.Overlay; config.Overlay = 2; try { using (System.Drawing.Bitmap b = Overlay.Draw(config, last, 2)) { Image i = new Image(); i.Source = Clear__(b); i.Width = b.Width / 2.0; i.Height = b.Height / 2.0; return i; } } finally { config.Overlay = had; }
            }); game.VerticalAlignment = VerticalAlignment.Top; game.HorizontalAlignment = HorizontalAlignment.Left; game.Margin = new Thickness(18, 18, 0, 0); screen.Children.Add(game);
            FrameworkElement talk = Prop__("agent", Tag__("agent"), true, true, delegate { string asked, said; bool any = !AreaBlind_ && Said__(out asked, out said); DockPanel d = new DockPanel(); d.Children.Add(Pad__(Face_(46, Mood.Calm, 2, null))); TextBlock t = new TextBlock(); t.Text = AreaBlind_ ? Waits_ ? Lang.T("Lendo") : Lang.T("Não consegui ler agora") : any ? LastSaid_() : Lang.T("Peça qualquer coisa por texto ou voz."); t.FontSize = 13.5; t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.LineHeight = 19; t.MaxHeight = 57; t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); return Float__(300, d); }); talk.VerticalAlignment = VerticalAlignment.Top; talk.HorizontalAlignment = HorizontalAlignment.Right; talk.Margin = new Thickness(0, 18, 18, 0); screen.Children.Add(talk);
            Border bar = new Border(); bar.Height = 54; bar.CornerRadius = new CornerRadius(0, 0, 12, 12); bar.VerticalAlignment = VerticalAlignment.Bottom; Grid line = new Grid(); bar.Child = line; Image strip = new Image(); strip.Height = 48; strip.Stretch = Stretch.Fill; strip.HorizontalAlignment = HorizontalAlignment.Left; strip.Margin = new Thickness(8, 0, 0, 0); line.Children.Add(strip); StackPanel apps = new StackPanel(); apps.Orientation = Orientation.Horizontal; apps.HorizontalAlignment = HorizontalAlignment.Center; apps.VerticalAlignment = VerticalAlignment.Center; foreach (string x in new string[] { null, "\uE721", "\uE8B7", "\uE774" }) { FrameworkElement b; if (x == null) b = Brand_("windows", 17, "SoftText"); else { b = Symbol(x, "SoftText"); b.Width = double.NaN; b.VerticalAlignment = VerticalAlignment.Center; } b.Margin = new Thickness(9, 0, 9, 0); apps.Children.Add(b); } line.Children.Add(apps); TextBlock hour = new TextBlock(); hour.FontSize = 12.5; hour.HorizontalAlignment = HorizontalAlignment.Right; hour.VerticalAlignment = VerticalAlignment.Center; hour.Margin = new Thickness(0, 0, 18, 0); line.Children.Add(hour); screen.Children.Add(bar);
            Border pc = Tag__("pc"); pc.VerticalAlignment = VerticalAlignment.Bottom; pc.Margin = new Thickness(18, 0, 0, 66); screen.Children.Add(pc);
            FrameworkElement day = Prop__("day", Tag__("day"), false, true, delegate { DateTime now = Moment_; List<Post> l = AreaBlind_ || AreaNone_ ? new List<Post>() : Next__(now); StackPanel s = new StackPanel(); if (l.Count > 0) { DockPanel d = new DockPanel(); TextBlock h = Figure_(l[0].At <= now ? Lang.T("Agora") : BoxBox.Clock.Hour(l[0].At), 30); h.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(h); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(Label_(Up_(l[0].Title), 13.5)); w.Children.Add(Brief_(Left_(l[0], now))); d.Children.Add(w); s.Children.Add(d); } else s.Children.Add(Small(Waits_ ? Lang.T("Lendo") : Fails_ ? Lang.T("Não consegui ler agora") : Lang.T("Nada marcado para as próximas horas."))); return Float__(320, s); }); day.VerticalAlignment = VerticalAlignment.Bottom; day.HorizontalAlignment = HorizontalAlignment.Right; day.Margin = new Thickness(0, 0, 18, 66); screen.Children.Add(day);
            Border monitor = new Border(); monitor.Height = 400; monitor.CornerRadius = new CornerRadius(18); monitor.Padding = new Thickness(7); monitor.Background = new SolidColorBrush(Color.FromRgb(14, 14, 16)); monitor.Child = screen;
            Grid desk = new Grid(); desk.Height = 150; desk.Margin = new Thickness(0, 16, 0, 0); Border keys = Tag__("keys"); keys.VerticalAlignment = VerticalAlignment.Center; desk.Children.Add(keys); Grid board_ = new Grid(); board_.HorizontalAlignment = HorizontalAlignment.Center; desk.Children.Add(board_); Border side = new Border(); side.SetResourceReference(Border.BorderBrushProperty, "Line");
            string drawn = null; Action paint = delegate
            {
                bool g = config.Has("games"), p = config.Has("pc"); double room = screen.ActualWidth; int wide = (int)Math.Min(420, Math.Max(284, room / 2 - 100)); string now = g + "|" + p + config.Has("keys") + "|" + wide + Sign__("games") + Sign__("pc"); hour.Text = BoxBox.Clock.Hour(Moment_); if (now == drawn || room < 200) return; drawn = now; List<Moment> m; Session q = g && !AreaBlind_ && !AreaNone_ ? LastRace_(out m) : null; ImageSource art = null; if (q != null) { Jacket_(q.Id, Of(q.Id), 10, 10, false); jacketArt.TryGetValue(q.Id, out art); }
                wall.Effect = art == null ? null : new System.Windows.Media.Effects.BlurEffect { Radius = 14, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance }; /* a cover is small: out of focus it is a background, not a bad picture */ if (art != null) { ImageBrush b = new ImageBrush(art); b.Stretch = Stretch.UniformToFill; b.AlignmentY = AlignmentY.Center; wall.Background = b; } else wall.Background = new LinearGradientBrush(dark ? Color.FromRgb(46, 48, 54) : Color.FromRgb(214, 216, 222), dark ? Color.FromRgb(24, 25, 29) : Color.FromRgb(172, 175, 184), 90); shade.Visibility = If(art != null); bar.Background = new SolidColorBrush(dark ? Color.FromArgb(225, 18, 18, 21) : Color.FromArgb(235, 246, 246, 248));
                strip.Visibility = If(p); strip.Width = wide; if (p) using (System.Drawing.Bitmap b = Strip.Draw(Active.List(config, last), Mind.Glance(last), Form.Get(config.Shape), Palette.Get(config.Palette), wide * 2, 96, !dark, false)) strip.Source = Clear__(b); apps.HorizontalAlignment = p ? HorizontalAlignment.Left : HorizontalAlignment.Center; apps.Margin = new Thickness(p ? wide + 22 : 0, 0, 0, 0);
                board_.Children.Clear(); if (plainBoard) { TextBlock t = Small(Lang.T("Não encontrei esse teclado neste computador.")); t.VerticalAlignment = VerticalAlignment.Center; board_.Children.Add(t); return; } Keybed k = example ? new Keybed(Board_.Sample, true) : new Keybed(); k.Tint(); if (!config.Has("keys")) k.Opacity = .25; board_.Children.Add(k);
            }; areaShow.Add(paint); screen.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) paint(); };
            StackPanel scene = new StackPanel(); scene.Children.Add(monitor); scene.Children.Add(desk); StackPanel gain = Gains_(); side.Child = gain; DockPanel both = new DockPanel(); both.Children.Add(side); both.Children.Add(scene); bool? beside = null; Action<double> lay = delegate(double w) { bool b = w >= 980; if (beside == b) return; beside = b; DockPanel.SetDock(side, b ? Dock.Right : Dock.Bottom); side.Width = b ? 268 : double.NaN; side.Margin = b ? new Thickness(24, 0, 0, 0) : new Thickness(0, 16, 0, 0); side.Padding = b ? new Thickness(24, 0, 0, 0) : new Thickness(0, 16, 0, 0); side.BorderThickness = b ? new Thickness(1, 0, 0, 0) : new Thickness(0, 1, 0, 0); }; lay(1100); both.SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) lay(e.NewSize.Width); }; Border slab = Slab_(both); slab.Padding = new Thickness(20); return slab;
        }
        static FrameworkElement Pad__(FrameworkElement e) { e.Margin = new Thickness(0, 0, 12, 0); e.VerticalAlignment = VerticalAlignment.Center; return e; }
        string LastSaid_() { string a, b; Said__(out a, out b); return b ?? Up_(a); }
        StackPanel Gains_()
        {
            StackPanel all = new StackPanel(); WrapPanel top = new WrapPanel(); foreach (FrameworkElement e in Sums_()) { e.Margin = new Thickness(0, 0, 30, 14); top.Children.Add(e); } all.Children.Add(top); StackPanel away = new StackPanel(); all.Children.Add(away); string shown = null; areaShow.Add(delegate
            {
                string now = staged_ + "|"; foreach (string id in AreaOrder_) now += config.Has(id) + Held_(id); if (now == shown) return; shown = now; away.Children.Clear(); away.Children.Add(Label_(Lang.T("O seu menu"), 15));
                foreach (string id in AreaOrder_)
                {
                    bool on = config.Has(id); int n = on ? Area.Shown(id, config, !plainBoard).Count : Area.Away(id, config, !plainBoard).Count; if (id == "keys") continue; string held = on ? "" : Held_(id); DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 8, 0, 0); TextBlock many = Small(on ? Count(n, Lang.T("página"), Lang.T("páginas")) : n + Lang.T(" fora")), name = new TextBlock(); many.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(many, Dock.Right); d.Children.Add(many); name.Text = Area.Get(id).Name; name.FontSize = 14; name.SetResourceReference(TextBlock.ForegroundProperty, on ? "Text" : "SoftText"); d.Children.Add(name); away.Children.Add(d); if (held != "") { TextBlock k = Small(held + "."); k.TextWrapping = TextWrapping.Wrap; away.Children.Add(k); }
                }
                TextBlock t = Small(Lang.T("Desligue na cena o que você não usa. Sai daqui, sai do menu e para de rodar. O que já foi guardado fica e volta ao ligar.")); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 19; t.Margin = new Thickness(0, 16, 0, 0); away.Children.Add(t);
            }); return all;
        }
    }
}
