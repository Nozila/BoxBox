using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// The parts of the program, drawn as what they are: the menu. Each one shows its pages, what stops when it is turned off and what stays kept.
    sealed partial class Ui
    {
        /// What the search of the menu looks for and is always in sight: it only has to be brought to the eyes.
        readonly Dictionary<string, FrameworkElement> spots_ = new Dictionary<string, FrameworkElement>();
        void AreasPage()
        {
            StackPanel page_ = board = Get<StackPanel>("AreasPart"); rows = areaShow; after = delegate { }; first = true; FrameworkElement[] parts = new FrameworkElement[Area.All.Length]; for (int i = 0; i < parts.Length; i++) parts[i] = AreaPart_(Area.All[i]);
            Border map = Slab_(Map_(new FrameworkElement[][] { new FrameworkElement[] { parts[0], parts[4] }, new FrameworkElement[] { parts[1] }, new FrameworkElement[] { parts[2], parts[3] } })); map.Padding = new Thickness(22, 16, 22, 16); page_.Children.Add(map);
            first = false; DataBox(); StackPanel taught = Emptied_(); Border data = (Border)page_.Children[page_.Children.Count - 1]; data.Margin = new Thickness(0, 14, 0, 0); StackPanel rows_ = (StackPanel)data.Child; rows_.Children.Add(Rule()); rows_.Children.Add(taught); rows_.Children.Add(Rule()); spots_["share"] = taught;
            Button bye = Act(Lang.T("Desinstalar"), delegate { if (example) return; try { using (Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--uninstall") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { Fail_(Lang.T("O Windows não abriu a janela de desinstalar. Tente de novo.")); } });
            FrameworkElement leave = Line(Lang.T("Tirar o Box Box deste computador"), "!" + Lang.T("Uma janela mostra o que sai e pergunta se você quer guardar seus dados."), bye); rows_.Children.Add(leave); spots_["leave"] = leave; areaShow.Add(delegate { foreach (FrameworkElement e in new FrameworkElement[] { taught, leave }) e.Margin = new Thickness(0); });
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
        FrameworkElement AreaPart_(Area x)
        {
            Area a = x; StackPanel all = new StackPanel(); DockPanel head = new DockPanel(); CheckBox c = new CheckBox(); c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(12, 0, 0, 0); AutomationProperties.SetName(c, a.Name); ToolTipService.SetShowOnDisabled(c, true); DockPanel.SetDock(c, Dock.Right); head.Children.Add(c); c.Click += delegate { Turn(a.Id, c.IsChecked == true); };
            TextBlock mark = Symbol(a.Glyph, "Text"); mark.FontSize = 20; mark.VerticalAlignment = VerticalAlignment.Center; mark.Margin = new Thickness(0); head.Children.Add(mark); TextBlock n = Label_(a.Name, 17); n.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(n); head.ToolTip = a.More; all.Children.Add(head);
            TextBlock about = Small(a.About + "."); about.TextWrapping = TextWrapping.Wrap; about.Margin = new Thickness(0, 5, 0, 7); all.Children.Add(about); StackPanel pages = new StackPanel(); all.Children.Add(pages); TextBlock when = Small(""), what = Small(""), kept = Small(""); when.FontWeight = FontWeights.SemiBold; when.SetResourceReference(TextBlock.ForegroundProperty, "Text"); when.Margin = new Thickness(0, 9, 0, 1); foreach (TextBlock t in new TextBlock[] { when, what, kept }) { t.TextWrapping = TextWrapping.Wrap; all.Children.Add(t); } string shown = null;
            areaShow.Add(delegate
            {
                bool on = config.Has(a.Id), only = on && config.Areas != null && config.Areas.Count <= 1, none = a.Id == "keys" && plainBoard; c.IsChecked = on; c.IsEnabled = !only; c.ToolTip = only ? Lang.T("Pelo menos um setor fica ligado.") : null; List<string[]> l = on ? Area.Shown(a.Id, config, !plainBoard) : Area.Away(a.Id, config, !plainBoard); if (a.Id == "keys" && config.Has("pc")) l.Clear(); /* the desk is already in the list of the computer, right above */
                string stops = Stops_(a.Id), stays = Stays_(a.Id), now = on + "/" + none + "/" + dark + stops + stays; foreach (string[] p in l) now += "|" + p[0]; if (now == shown) return; shown = now;
                foreach (TextBlock t in new TextBlock[] { n, mark }) t.SetResourceReference(TextBlock.ForegroundProperty, on ? "Text" : "SoftText"); about.Text = none ? Lang.T("Não encontrei esse teclado neste computador.") : a.About + "."; pages.Children.Clear(); foreach (string[] p in l) pages.Children.Add(PageRow_(p[0], p[1], on));
                when.Text = on ? Lang.T("Ao desligar") : Lang.T("Desligado"); what.Text = on ? stops : l.Count == 0 ? Lang.T("Ligue para voltar a comandar.") : Lang.T("Estas páginas estão fora do menu. Voltam ao ligar."); kept.Text = Tied(stays ?? ""); kept.Visibility = If(stays != null);
            }); return all;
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
                case "agent": return Lang.T("O atalho e a voz param de atender, e as tarefas marcadas não rodam.");
                case "games": return Lang.T("Sem números sobre o jogo, sem gravação e sem modo de jogo.");
                case "pc": return Lang.T("Eu paro de mexer em energia, ventoinhas, temperatura e carga. A faixa da barra de tarefas some.");
                case "keys": return Lang.T("As cores do teclado e dos aparelhos com luz deixam de seguir o Box Box.");
                default: return config.Has("agent") ? Lang.T("As páginas saem do menu. Os lembretes ainda tocam pelo Agente.") : Lang.T("As páginas saem do menu e os lembretes param de tocar.");
            }
        }
        /// What of the person is kept in a part, counted now. null: it keeps nothing that can be counted.
        string Stays_(string id)
        {
            if (id == "keys") return null; if (example && staged_ == "lendo" || !example && (id == "games" || id == "pc") && bookStamp < 0) return Lang.T("Contando o que está guardado…"); if (example && staged_ == "falha") return Lang.T("Não consegui contar o que está guardado."); List<string> l = new List<string>(); Action<int, string, string> put = delegate(int n, string one, string many) { if (n > 0) l.Add(Count(n, one, many)); };
            if (!(example && staged_ == "vazio")) switch (id)
            {
                case "agent": put(Many_(diary.Memories), Lang.T("memória"), Lang.T("memórias")); put(routines.Count, Lang.T("tarefa ensinada"), Lang.T("tarefas ensinadas")); break;
                case "games": put(book.Sessions.Count, Lang.T("partida"), Lang.T("partidas")); put(book.Tests.Count, Lang.T("teste"), Lang.T("testes")); break;
                case "pc": put(book.Failures.Count, Lang.T("queda"), Lang.T("quedas")); put(book.Changes.Count, Lang.T("mudança"), Lang.T("mudanças")); break;
                default: put(Many_(diary.Notes), Lang.T("nota"), Lang.T("notas")); put(Many_(diary.Shopping), Lang.T("item de compra"), Lang.T("itens de compra")); put(Many_(diary.Recipes), Lang.T("receita"), Lang.T("receitas")); break;
            } return l.Count == 0 ? Lang.T("Nada guardado ainda.") : Lang.T("Continua guardado: ") + Talk.List(l) + ".";
        }
        static int Many_(System.Collections.ICollection l) { return l == null ? 0 : l.Count; }
    }
}
