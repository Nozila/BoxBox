using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The parts of the program, one reading at a time: which ones are on, and the one the person touched with its pages, what stops without it and what stays kept. Two drawings, still being chosen: "a" is a table whose rows open; "b" is the menu itself, with the chosen part under it.
    sealed partial class Ui
    {
        /// What the search of the menu looks for and is always in sight: it only has to be brought to the eyes.
        readonly Dictionary<string, FrameworkElement> spots_ = new Dictionary<string, FrameworkElement>();
        void AreasPage()
        {
            StackPanel page_ = board = Get<StackPanel>("AreasPart"); rows = areaShow; after = delegate { }; first = true; string[] draft = Way__("areas").Split('-'); /* after the line, the part a picture shows open */ page_.Children.Add(draft[0] == "b" ? AreaMenu_(draft.Length > 1 ? draft[1] : "agent") : Table_(draft.Length > 1 ? draft[1] : null));
            first = false; DataBox(); StackPanel taught = Emptied_(); Border data = (Border)page_.Children[page_.Children.Count - 1]; data.Margin = new Thickness(0, 14, 0, 0); StackPanel rows_ = (StackPanel)data.Child; rows_.Children.Add(Rule()); rows_.Children.Add(taught); rows_.Children.Add(Rule()); spots_["share"] = taught;
            Button bye = Act(Lang.T("Desinstalar"), delegate { if (example) return; try { using (Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--uninstall") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a janela de desinstalar. Tente de novo.")); } });
            FrameworkElement leave = Line(Lang.T("Tirar o Box Box deste computador"), "!" + Lang.T("Uma janela mostra o que sai e pergunta se você quer guardar seus dados."), bye); rows_.Children.Add(leave); spots_["leave"] = leave;
        }
        /// Columns with a thin line between them, and a thin line between the parts of the same column. In a narrow window they go one under the other.
        static Grid Map_(FrameworkElement[][] columns)
        {
            Grid g = new Grid(); List<Border> all = new List<Border>(); foreach (FrameworkElement[] c in columns) { StackPanel s = new StackPanel(); foreach (FrameworkElement e in c) { if (s.Children.Count > 0) { Border line = new Border(); line.Height = 1; line.Margin = new Thickness(0, 16, 0, 16); line.SetResourceReference(Border.BackgroundProperty, "Line"); s.Children.Add(line); } s.Children.Add(e); } Border b = new Border(); b.Child = s; b.SetResourceReference(Border.BorderBrushProperty, "Line"); all.Add(b); g.Children.Add(b); }
            int had = 0; g.SizeChanged += delegate(object o, SizeChangedEventArgs e)
            {
                int n = e.NewSize.Width >= 640 ? all.Count : 1; if (n == had) return; had = n; g.ColumnDefinitions.Clear(); g.RowDefinitions.Clear(); for (int i = 0; i < all.Count; i++) if (n > 1) g.ColumnDefinitions.Add(new ColumnDefinition()); else g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int i = 0; i < all.Count; i++) { Grid.SetColumn(all[i], n > 1 ? i : 0); Grid.SetRow(all[i], n > 1 ? 0 : i); all[i].BorderThickness = n == 1 ? new Thickness(0, i == 0 ? 0 : 1, 0, 0) : new Thickness(i == 0 ? 0 : 1, 0, 0, 0); all[i].Padding = n == 1 ? new Thickness(0, i == 0 ? 0 : 16, 0, i == all.Count - 1 ? 0 : 16) : new Thickness(i == 0 ? 0 : 20, 0, i == all.Count - 1 ? 0 : 20, 0); }
            }; return g;
        }
        /// The order of the menu; the light of the keyboard, which has no tab, closes it.
        static readonly string[] AreaOrder_ = { "agent", "games", "pc", "day", "keys" };
        bool Boardless_(string id) { return id == "keys" && plainBoard; }
        List<string[]> AreaPages_(string id) { return config.Has(id) ? Area.Shown(id, config, !plainBoard) : Area.Away(id, config, !plainBoard); }
        CheckBox Gate_(Area a)
        {
            CheckBox c = new CheckBox(); c.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(c, a.Name); ToolTipService.SetShowOnDisabled(c, true); c.Click += delegate { Turn(a.Id, c.IsChecked == true); };
            areaShow.Add(delegate { bool on = config.Has(a.Id), only = on && config.Areas != null && config.Areas.Count <= 1; c.IsChecked = on; c.IsEnabled = !only; c.ToolTip = only ? Lang.T("Pelo menos um setor fica ligado.") : null; }); return c;
        }
        string Fate__(string id) { bool on = config.Has(id); return Boardless_(id) ? Lang.T("Não encontrei esse teclado neste computador.") : on ? Stops_(id) : id == "keys" ? Lang.T("Ligue para voltar a comandar.") : Lang.T("Estas páginas estão fora do menu. Voltam ao ligar."); }

        // ---- "a": the table
        static readonly double[] AreaCuts_ = { 186, 316, 1 };
        Grid Cells_(params FrameworkElement[] l) { Grid g = new Grid(); for (int i = 0; i < l.Length; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 2 ? new GridLength(1, GridUnitType.Star) : new GridLength(AreaCuts_[i]) }); if (l[i] == null) continue; l[i].VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(l[i], i); g.Children.Add(l[i]); } return g; }
        FrameworkElement Table_(string open)
        {
            StackPanel all = new StackPanel(); Grid heads = Cells_(Small(Lang.T("Setor")), Small(Lang.T("Páginas no menu")), Small(Lang.T("Guardado", "kept"))); heads.Margin = new Thickness(0, 0, 100, 8); all.Children.Add(heads); foreach (string id in AreaOrder_) { all.Children.Add(Rule()); all.Children.Add(AreaRow_(Area.Get(id), id == open)); } Border b = Slab_(all); b.Padding = new Thickness(22, 16, 22, 8); return b;
        }
        FrameworkElement AreaRow_(Area x, bool open)
        {
            Area a = x; StackPanel all = new StackPanel(); DockPanel line = new DockPanel(); CheckBox gate = Gate_(a); gate.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(gate, Dock.Right); line.Children.Add(gate); TextBlock arrow = new TextBlock(); arrow.Text = "\uE70D"; arrow.Style = (Style)Window.Resources["Glyph"]; arrow.FontSize = 12; arrow.Margin = new Thickness(12, 0, 0, 0); arrow.VerticalAlignment = VerticalAlignment.Center; arrow.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); arrow.RenderTransformOrigin = new Point(.5, .5);
            DockPanel name = new DockPanel(); TextBlock mark = Symbol(a.Glyph, "Text"); mark.FontSize = 19; mark.VerticalAlignment = VerticalAlignment.Center; name.Children.Add(mark); TextBlock n = Label_(a.Name, 15); n.VerticalAlignment = VerticalAlignment.Center; name.Children.Add(n); StackPanel marks = new StackPanel(); marks.Orientation = Orientation.Horizontal; TextBlock kept = Small(""); kept.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel d = new DockPanel(); DockPanel.SetDock(arrow, Dock.Right); d.Children.Add(arrow); d.Children.Add(Cells_(name, marks, kept));
            Button head = new Button(); head.Style = (Style)Window.Resources["Row"]; head.Padding = new Thickness(10, 12, 10, 12); head.Margin = new Thickness(-10, 3, 0, 3); head.Content = d; line.Children.Add(head); all.Children.Add(line); StackPanel body = new StackPanel(); body.Margin = new Thickness(34, 0, 0, 16); body.Visibility = If(open); WrapPanel pages = new WrapPanel(); pages.Margin = new Thickness(-10, 0, 0, 4); body.Children.Add(pages); TextBlock told = new TextBlock(); told.FontSize = 13; told.TextWrapping = TextWrapping.Wrap; body.Children.Add(told); all.Children.Add(body); arrow.RenderTransform = new System.Windows.Media.RotateTransform(open ? 180 : 0); marks.Visibility = If(!open); /* open, the same pages are named right under */ string shown = null;
            Action named = delegate { AutomationProperties.SetName(head, a.Name + ". " + (body.Visibility == Visibility.Visible ? Lang.T("Aberto") : Lang.T("Fechado"))); }; head.Click += delegate { bool now = body.Visibility != Visibility.Visible; Glide.Shift(all, delegate { body.Visibility = If(now); }); arrow.RenderTransform = new System.Windows.Media.RotateTransform(now ? 180 : 0); marks.Visibility = If(!now); if (now) Glide.Come(body, 0, -Glide.Near, 0, Glide.Calm); named(); }; named();
            areaShow.Add(delegate
            {
                bool on = config.Has(a.Id); List<string[]> l = AreaPages_(a.Id); string stays = Stays_(a.Id), now = on + "/" + dark + stays + Fate__(a.Id); foreach (string[] p in l) now += "|" + p[0]; if (now == shown) return; shown = now; string ink = on ? "Text" : "SoftText"; foreach (TextBlock t in new TextBlock[] { n, mark }) t.SetResourceReference(TextBlock.ForegroundProperty, ink); kept.Text = Tied(stays); kept.ToolTip = stays; marks.Children.Clear(); pages.Children.Clear(); told.Text = (on && !Boardless_(a.Id) ? Lang.T("Ao desligar") + ": " + (char.ToLower(Fate__(a.Id)[0], Lang.Culture) + Fate__(a.Id).Substring(1)) : Fate__(a.Id)); told.SetResourceReference(TextBlock.ForegroundProperty, on ? "Text" : "SoftText");
                foreach (string[] p in l) { string glyph; if (!WayGlyphs.TryGetValue(p[0], out glyph)) glyph = "\uE8A5"; TextBlock g = Symbol(glyph, ink); g.FontSize = 16; g.Width = 30; g.Margin = new Thickness(0); g.ToolTip = p[1]; g.TextAlignment = TextAlignment.Left; if (!on) g.Opacity = .55; marks.Children.Add(g); FrameworkElement r = PageRow_(p[0], p[1], on); r.Margin = on ? new Thickness(0, 0, 8, 4) : new Thickness(10, 6, 16, 10); pages.Children.Add(r); } pages.Visibility = If(l.Count > 0);
            }); return all;
        }

        // ---- "b": the menu, and the chosen part under it
        FrameworkElement AreaMenu_(string first_)
        {
            string at = first_; StackPanel all = new StackPanel(); ListBox menu = Steps_(Array.ConvertAll<string, string>(AreaOrder_, delegate(string id) { return Area.Get(id).Name; }), new string[] { " ", " ", " ", " ", " " }, delegate { return Array.IndexOf(AreaOrder_, at); }, delegate(int i) { at = AreaOrder_[i]; bool was = loading; loading = true; try { ShowParts(); } finally { loading = was; } }); AutomationProperties.SetName(menu, Lang.T("Setores")); all.Children.Add(menu);
            areaShow.Add(delegate { for (int i = 0; i < AreaOrder_.Length; i++) { int n = AreaPages_(AreaOrder_[i]).Count; BoxBox.Tile.SetNote(menu.Items[i] as ListBoxItem, !config.Has(AreaOrder_[i]) ? Lang.T("Desligado") : AreaOrder_[i] == "keys" ? Lang.T("Ligado") : Count(n, Lang.T("página"), Lang.T("páginas"))); } });
            Grid under = new Grid(); under.Margin = new Thickness(0, 20, 0, 0); all.Children.Add(under); foreach (string id in AreaOrder_)
            {
                string my = id; Area a = Area.Get(id); DockPanel head = new DockPanel(); CheckBox gate = Gate_(a); gate.VerticalAlignment = VerticalAlignment.Top; gate.Margin = new Thickness(16, 6, 0, 0); DockPanel.SetDock(gate, Dock.Right); head.Children.Add(gate); Border plate = Plate_(a.Glyph, 52, "Text"); plate.Margin = new Thickness(0, 0, 16, 0); head.Children.Add(plate); StackPanel w = new StackPanel(); w.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(Large_(a.Name, 24)); TextBlock about = Small(a.About + "."); about.TextWrapping = TextWrapping.Wrap; w.Children.Add(about); head.Children.Add(w);
                System.Windows.Controls.Primitives.UniformGrid pages = Fitted_(150, 5); pages.Margin = new Thickness(-10, 14, 0, 0); Border line = Rule(); line.Margin = new Thickness(0, 14, 0, 14); DockPanel foot = new DockPanel(); StackPanel kept = new StackPanel(), hold = new StackPanel(); kept.Orientation = Orientation.Horizontal; TextBlock stay = Label_(Lang.T("Continua guardado"), 13); stay.Margin = new Thickness(0, 0, 0, 3); hold.Children.Add(stay); hold.Children.Add(kept); DockPanel.SetDock(hold, Dock.Right); foot.Children.Add(hold); StackPanel stop = new StackPanel(); stop.Margin = new Thickness(0, 0, 32, 0); TextBlock when = Label_("", 13), told = Small(""); told.TextWrapping = TextWrapping.Wrap; stop.Children.Add(when); stop.Children.Add(told); foot.Children.Add(stop); StackPanel one = new StackPanel(); one.Children.Add(head); one.Children.Add(pages); one.Children.Add(line); one.Children.Add(foot); under.Children.Add(one); string shown = null;
                areaShow.Add(delegate
                {
                    one.Visibility = If(at == my); bool on = config.Has(my); List<string[]> l = AreaPages_(my); List<KeyValuePair<int, string>> held = Held_(my); string stays = Stays_(my), now = on + "/" + dark + stays + Fate__(my); foreach (string[] p in l) now += "|" + p[0]; if (now == shown) return; shown = now; when.Text = on ? Lang.T("Ao desligar") : Lang.T("Desligado"); told.Text = Fate__(my); pages.Children.Clear(); foreach (string[] p in l) { FrameworkElement r = PageRow_(p[0], p[1], on); r.Margin = on ? new Thickness(0, 0, 8, 4) : new Thickness(10, 6, 8, 10); pages.Children.Add(r); } pages.Visibility = If(l.Count > 0);
                    kept.Children.Clear(); hold.Visibility = If(my != "keys"); if (held == null || held.Count == 0) { TextBlock t = Small(stays); t.VerticalAlignment = VerticalAlignment.Center; kept.Children.Add(t); return; } foreach (KeyValuePair<int, string> k in held) { StackPanel s = new StackPanel(); s.Margin = new Thickness(kept.Children.Count == 0 ? 0 : 28, 0, 0, 0); s.Children.Add(Figure_(k.Key.ToString("#,0", Lang.Culture), 32)); TextBlock t = Small(Talk.Upper(k.Value)); t.Margin = new Thickness(1, 1, 0, 0); s.Children.Add(t); kept.Children.Add(s); }
                });
            } return Slab_(all);
        }
        /// A page of a part, as it is in the menu: with its drawing, and one touch away.
        FrameworkElement PageRow_(string id, string name, bool on)
        {
            string glyph; if (!WayGlyphs.TryGetValue(id, out glyph)) glyph = "\uE8A5"; DockPanel d = new DockPanel(); TextBlock g = Symbol(glyph, "SoftText"); g.FontSize = 16; g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0); d.Children.Add(g); TextBlock t = new TextBlock(); t.Text = name; t.FontSize = 14; t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center; if (!on) t.SetResourceReference(TextBlock.ForegroundProperty, "SoftText"); d.Children.Add(t);
            if (!on) { d.Margin = new Thickness(0, 6, 0, 7); return d; } Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = new Thickness(10, 6, 10, 7); b.Margin = new Thickness(-10, 0, -10, 0); b.Content = d; AutomationProperties.SetName(b, Lang.T("Abrir ") + name); b.Click += delegate { Page(id); }; return b;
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
        /// What of the person is kept in a part and does not go away with it, counted now. null: it could not be counted yet, or at all.
        List<KeyValuePair<int, string>> Held_(string id)
        {
            if (id == "keys" || example && (staged_ == "lendo" || staged_ == "falha") || !example && (id == "games" || id == "pc") && bookStamp < 0) return null; List<KeyValuePair<int, string>> l = new List<KeyValuePair<int, string>>(); Action<int, string, string> put = delegate(int n, string one, string many) { if (n > 0) l.Add(new KeyValuePair<int, string>(n, n == 1 ? one : many)); };
            if (!(example && staged_ == "vazio")) switch (id)
            {
                case "agent": put(Many_(diary.Memories), Lang.T("memória"), Lang.T("memórias")); put(routines.Count, Lang.T("tarefa ensinada"), Lang.T("tarefas ensinadas")); break;
                case "games": put(book.Sessions.Count, Lang.T("partida"), Lang.T("partidas")); put(book.Tests.Count, Lang.T("teste"), Lang.T("testes")); break;
                case "pc": put(book.Failures.Count, Lang.T("queda"), Lang.T("quedas")); put(book.Changes.Count, Lang.T("mudança"), Lang.T("mudanças")); break;
                default: put(Many_(diary.Notes), Lang.T("nota"), Lang.T("notas")); put(Many_(diary.Shopping), Lang.T("item de compra"), Lang.T("itens de compra")); put(Many_(diary.Recipes), Lang.T("receita"), Lang.T("receitas")); break;
            } return l;
        }
        string Stays_(string id)
        {
            if (id == "keys") return ""; List<KeyValuePair<int, string>> l = Held_(id); if (l == null) return example && staged_ == "falha" ? Lang.T("Não consegui contar") : Lang.T("Contando…"); return l.Count == 0 ? Lang.T("Nada ainda") : Talk.Upper(Talk.List(l.ConvertAll<string>(delegate(KeyValuePair<int, string> k) { return k.Key.ToString("#,0", Lang.Culture) + " " + k.Value; })));
        }
        static int Many_(System.Collections.ICollection l) { return l == null ? 0 : l.Count; }
    }
}
