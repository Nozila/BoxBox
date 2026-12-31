using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox
{
    /// What the Box Box itself takes from the computer: measured in its own folder and in its own processes, and nowhere else.
    static class Hoard
    {
        internal sealed class Found { public long[] Size = new long[4]; public bool Cut; /* stopped before the end: there is more than this */ public string Bad; internal long All { get { long n = 0; foreach (long s in Size) n += s; return n; } } }
        /// 0 models and voices, 1 games and what was measured, 2 what the person said and chose, 3 the program and the rest.
        internal static int Kind(string top)
        {
            string s = top.ToLowerInvariant(); foreach (string k in new string[] { "modelos", "motor", "voz", "fala", "ouvido" }) if (s.StartsWith(k, StringComparison.Ordinal)) return 0; foreach (string k in new string[] { "historico", "partidas", "medicoes", "testes", "icones", "fichas", "jogos", "falhas", "uso", "fotos" }) if (s.StartsWith(k, StringComparison.Ordinal)) return 1; return s == "copias" || s.EndsWith(".json", StringComparison.Ordinal) || s.EndsWith(".dat", StringComparison.Ordinal) || s.EndsWith(".txt", StringComparison.Ordinal) ? 2 : 3;
        }
        internal static Found Weigh(string folder, int most)
        {
            Found f = new Found(); Stopwatch w = Stopwatch.StartNew(); DirectoryInfo home = new DirectoryInfo(folder); foreach (FileInfo x in home.GetFiles()) f.Size[Kind(x.Name)] += x.Length;
            foreach (DirectoryInfo top in home.GetDirectories())
            {
                int kind = Kind(top.Name); Stack<DirectoryInfo> left = new Stack<DirectoryInfo>(); left.Push(top); while (left.Count > 0)
                {
                    if (w.ElapsedMilliseconds > most) { f.Cut = true; return f; } DirectoryInfo d = left.Pop(); try { if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue; /* a way to somewhere else is not in here */ foreach (FileInfo x in d.GetFiles()) f.Size[kind] += x.Length; foreach (DirectoryInfo x in d.GetDirectories()) left.Push(x); } catch (IOException) { f.Cut = true; } catch (UnauthorizedAccessException) { f.Cut = true; }
                }
            } return f;
        }
        /// Memory of now, in bytes, and the share of the processor since each one opened. False when Windows did not say.
        internal static bool Self(out long memory, out double cpu)
        {
            memory = 0; cpu = 0; bool any = false; int mine = Process.GetCurrentProcess().SessionId; foreach (Process p in Process.GetProcessesByName("BoxBox")) using (p) try { if (p.SessionId != mine) continue; double lived = (DateTime.Now - p.StartTime).TotalMilliseconds; memory += p.WorkingSet64; if (lived > 1000) cpu += p.TotalProcessorTime.TotalMilliseconds / lived / Environment.ProcessorCount; any = true; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } return any;
        }
    }

    /// The first page of the settings. Each thing is shown where it happens: the taskbar, the way from one version to the next, what it does alone and what it takes from the computer.
    sealed partial class Ui
    {
        readonly Dictionary<string, FrameworkElement> spots_ = new Dictionary<string, FrameworkElement>();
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
        void WireRenew()
        {
            StackPanel page_ = Get<StackPanel>("GeneralPart"); rows = renewShow; after = delegate { Changed(false); RenewFill(); }; Panel loose = Get<StackPanel>("GeneralLoose"); List<UIElement> named = new List<UIElement>(); foreach (UIElement e in loose.Children) named.Add(e); loose.Children.Clear(); page_.Children.Remove(loose); foreach (UIElement e in named) ((FrameworkElement)e).VerticalAlignment = VerticalAlignment.Center;
            StackPanel to = new StackPanel(); page_.Children.Insert(0, to); if (example) Get<CheckBox>("Startup").IsChecked = true; Shown_(to);
        }

        // ---- the pieces
        /// How the version is, and the button that looks for another or puts it in.
        Button Fresh_(TextBlock said)
        {
            AutomationProperties.SetLiveSetting(said, AutomationLiveSetting.Polite); Button go = Act(Lang.T("Procurar", "update"), RenewGo); renewShow.Add(delegate
            {
                bool reads = example && staged_ == "lendo", bad = example && staged_ == "falha"; Renewal r = example ? new Renewal { Looked = staged_ == "vazio" ? null : Store.Stamp(Moment_.Date.AddHours(9).AddMinutes(12)) } : Renew.Read(Folder); bool some = r.Version != null && Renew.Newer(r.Version, Renew.Mine), busy = renewing || reads; go.IsEnabled = !busy; go.Content = some ? Lang.T("Atualizar agora") : bad ? Lang.T("Tentar de novo") : Lang.T("Procurar", "update");
                said.Text = Tied(busy ? renewAt >= 0 ? Lang.T("Baixando: ") + (int)(renewAt * 100) + "%" : Lang.T("Procurando no GitHub…") : bad ? Lang.T("O GitHub não respondeu. Confira a internet.") : renewNote ?? Renew.Stand(r, Renew.Mine, example ? Moment_ : DateTime.Now)); said.SetResourceReference(TextBlock.ForegroundProperty, bad || renewNote != null ? "Hot" : "SoftText");
            }); return go;
        }
        string Before__ { get { return !example ? Renew.Kept(Folder, Renew.Mine) : staged_ == "vazio" ? null : "4.9.4"; } }
        /// Goes back to the version that was here, after a second touch.
        Button Return_(TextBlock name, TextBlock tell)
        {
            bool sure = false; Button undo = null; undo = Act("", delegate { if (example || renewing) return; if (link.Stats.Game != null) { renewNote = Lang.T("Há um jogo aberto. Tente de novo quando ele fechar."); RenewFill(); return; } if (!sure) { sure = true; RenewFill(); return; } sure = false; renewNote = Renew.Back(Folder); RenewFill(); }); undo.ToolTip = Lang.T("Fecha e abre de novo na versão de antes. Partidas, conversas e ajustes continuam, e a versão que você deixou não volta sozinha.");
            renewShow.Add(delegate { string n = Before__; undo.Visibility = If(n != null); if (name != null) name.Text = n == null ? Lang.T("Nenhuma guardada") : n; if (tell != null) tell.Text = n == null ? Lang.T("A de antes fica aqui depois de cada troca") : Lang.T("A de antes, guardada aqui"); if (n == null) return; undo.IsEnabled = !renewing; undo.Content = sure ? Lang.T("Confirmar a volta") : Lang.T("Voltar para a ") + n; }); return undo;
        }
        ListBox Renews_()
        {
            ListBox l = Steps_(new string[] { Lang.T("Sozinho"), Lang.T("Só avisar"), Lang.T("Nunca") }, new string[] { Lang.T("Troca com ele parado"), Lang.T("Você escolhe a hora"), Lang.T("Fica nesta versão") }, delegate { return config.Updates; }, delegate(int v) { config.Updates = v; }); AutomationProperties.SetName(l, Lang.T("Atualizar")); return l;
        }
        CheckBox Flip_(string name, Func<bool> now, Action<bool> set) { CheckBox c = new CheckBox(); c.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(c, name); renewShow.Add(delegate { c.IsChecked = now(); }); c.Click += delegate { set(c.IsChecked == true); RenewFill(); }; return c; }
        static string Last_(DateTime t, DateTime now) { return t == DateTime.MinValue || t > now ? Lang.T("Ainda não") : Talk.Upper(BoxBox.Clock.When(t, now)); }
        /// Something it does without being asked: what it is, when it last happened, and the switch. beside: when has a column of its own.
        FrameworkElement Habit_(string glyph, string title, string about, Func<string> when, FrameworkElement end, FrameworkElement under, bool beside)
        {
            Grid g = new Grid(); g.Margin = new Thickness(0, 11, 0, 12); foreach (GridLength w in new GridLength[] { new GridLength(34), new GridLength(1, GridUnitType.Star), new GridLength(beside ? 132 : 0), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.Children.Add(Mark_(glyph)); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = new TextBlock(), m = Small(about); n.Text = title; n.TextWrapping = TextWrapping.Wrap; m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(n); s.Children.Add(m); Grid.SetColumn(s, 1); g.Children.Add(s);
            if (when != null) { TextBlock t = Small(""); t.TextWrapping = TextWrapping.Wrap; t.SetResourceReference(TextBlock.ForegroundProperty, "Text"); if (beside) { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(18, 0, 0, 0); Grid.SetColumn(t, 2); g.Children.Add(t); } else { t.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(t); } renewShow.Add(delegate { string say = when(); t.Text = Tied(beside || say == "" ? say : Lang.T("Última vez: ") + (Lang.En ? say : Talk.Lower(say))); }); }
            if (end != null) { end.Margin = new Thickness(20, 0, 0, 0); Grid.SetColumn(end, 3); g.Children.Add(end); } if (under != null) { under.Margin = new Thickness(0, 9, 0, 1); Grid.SetRow(under, 1); Grid.SetColumn(under, 1); Grid.SetColumnSpan(under, 3); g.Children.Add(under); } return g;
        }
        /// The part with permission: whether it renews itself, when it last did, and the button for the one that cannot yet.
        FrameworkElement[] PartRow_(bool beside)
        {
            CheckBox alone = Flip_(Lang.T("Parte com permissão sozinha"), delegate { return example || Steward.On(Folder); }, delegate(bool v) { if (!example) Saved_(Steward.On(Folder, v)); owedAt = DateTime.MinValue; }); Button give = Act(Lang.T("Liberar"), delegate { if (!example) Unlock(); }); give.VerticalAlignment = VerticalAlignment.Center; give.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(give, Dock.Right); TextBlock said = Small(""); said.TextWrapping = TextWrapping.Wrap; said.VerticalAlignment = VerticalAlignment.Center; DockPanel d = new DockPanel(); d.Children.Add(give); d.Children.Add(said);
            FrameworkElement row = Habit_("\uE72E", Lang.T("Atualizar a parte com permissão"), Lang.T("Lê o FPS e ajusta a placa. Desligada, o Windows pergunta a cada versão."), delegate { if (example) return staged_ == "vazio" ? Lang.T("Ainda não") : Last_(Moment_.Date.AddDays(-6).AddHours(20).AddMinutes(41), Moment_); if (!Setup.Current) return ""; DateTime t = Store.Time(Steward.Read(Setup.New).When); return Last_(t == DateTime.MinValue ? t : t.ToLocalTime(), DateTime.Now); }, alone, d, beside); Border under = Rule();
            renewShow.Add(delegate { bool here = example || Setup.Current; row.Visibility = under.Visibility = If(here); d.Visibility = Visibility.Collapsed; if (!here || example) return; bool knows = Steward.Knows(Setup.New), on = Steward.On(Folder), stuck = Steward.Stuck(Steward.Read(Setup.New), DateTime.UtcNow); give.Visibility = If(!knows || (!Setup.Fresh || !Setup.Gentle) && (!on || stuck)); d.Visibility = If(give.Visibility == Visibility.Visible || unlockSaid != null || stuck); /* with nothing to do, the date already says all */ said.Text = Tied(unlockSaid ?? Steward.Story(Steward.Read(Setup.New), knows, on, Install.Number(Setup.Helper), DateTime.UtcNow)); }); return new FrameworkElement[] { row, under };
        }
        FrameworkElement SavesRow_(bool beside)
        {
            return Habit_("\uE74E", Lang.T("Lista de onde ficam os salvos"), Lang.T("Do projeto Ludusavi, a cada duas semanas. Nada seu é enviado."), delegate { if (example) return staged_ == "vazio" ? Lang.T("Ainda não") : Last_(Moment_.Date.AddDays(-4).AddHours(13).AddMinutes(5), Moment_); try { string f = Path.Combine(Folder, Saves.Name); return Last_(File.Exists(f) ? File.GetLastWriteTime(f) : DateTime.MinValue, DateTime.Now); } catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; } }, Flip_(Lang.T("Lista de onde ficam os salvos"), delegate { return example || Saves.Alone(Folder); }, delegate(bool v) { if (!example) Saves.Alone(Folder, v); }), null, beside);
        }
        FrameworkElement NewsRow_(bool beside)
        {
            return Habit_("\uEA8F", Lang.T("Procurar novidades sozinho"), Lang.T("Driver, jogos da Steam e modelos de IA, ao abrir a página deles."), delegate { if (example) return staged_ == "vazio" ? Lang.T("Ainda não") : Last_(Moment_.Date.AddHours(16).AddMinutes(30), Moment_); DateTime t = DateTime.MinValue; foreach (string k in new string[] { "nvidia", "radeon", "windows-update", "steam", "desejos", "amigos", "ghub" }) { DateTime x = Store.Time(Unasked.Get(Folder, k).Had); if (x > t) t = x; } return Last_(t, DateTime.Now); }, Flip_(Lang.T("Procurar novidades sozinho"), delegate { return example || Unasked.On(Folder); }, delegate(bool v) { if (!example) Saved_(Unasked.On(Folder, v)); }), null, beside);
        }
        static string Kept__ { get { return Lang.T("Partidas, quedas, conversa e o que o Box Box aprendeu ficam só neste computador. O Box Box só usa a internet quando você pede, liga ou abre algo que precisa dela: tempo, cotação, agenda, amigos, preços e fichas de jogos e a inteligência artificial com a sua chave. A versão nova, a lista de onde ficam os salvos e as novidades de drivers, jogos e modelos vêm sozinhas, e dá para desligar nesta página."); } }
        /// The name of a thing with what it is in sight, and what is at its end.
        FrameworkElement Thing_(string glyph, string title, string about, FrameworkElement end)
        {
            DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 11, 0, 12); if (end != null) { end.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(end, Dock.Right); d.Children.Add(end); } if (glyph != null) d.Children.Add(Mark_(glyph)); StackPanel s = new StackPanel(); s.VerticalAlignment = VerticalAlignment.Center; TextBlock n = new TextBlock(), m = Small(about); n.Text = title; n.TextWrapping = m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(n); s.Children.Add(m); d.Children.Add(s); return d;
        }

        Hoard.Found hoard; bool hoarding;
        void Weigh_() { if (hoarding || example) return; hoarding = true; string home = Folder; Behind_(delegate { Hoard.Found f = Hoard.Weigh(home, 20000); Window.Dispatcher.BeginInvoke(new Action(delegate { hoard = f; hoarding = false; RenewFill(); })); }, delegate(string bad) { hoard = new Hoard.Found { Bad = bad }; hoarding = false; RenewFill(); }); }
        /// What it takes from this computer: the memory and the processor of now, and the disk by what is in it.
        FrameworkElement Takes_()
        {
            Grid takes = new Grid(); foreach (double x in new double[] { 1, 1, 3.4 }) takes.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(x, GridUnitType.Star) }); TextBlock[] big = new TextBlock[3]; string[] what = { Lang.T("Memória agora"), Lang.T("Processador, em média"), Lang.T("No disco") }; Shares bar = new Shares(); bar.Height = 10; bar.Margin = new Thickness(0, 14, 0, 10); WrapPanel legend = new WrapPanel(); StackPanel way = new StackPanel(); way.VerticalAlignment = VerticalAlignment.Center; way.Children.Add(bar); way.Children.Add(legend);
            for (int i = 0; i < 3; i++) { StackPanel s = new StackPanel(); big[i] = Figure_("–", 32); s.Children.Add(big[i]); TextBlock m = Small(what[i]); m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(1, 1, 0, 0); s.Children.Add(m); s.Margin = new Thickness(0, 0, 24, 0); if (i < 2) { Grid.SetColumn(s, i); takes.Children.Add(s); continue; } DockPanel h = new DockPanel(); h.Children.Add(s); h.Children.Add(way); Grid.SetColumn(h, 2); takes.Children.Add(h); }
            renewShow.Add(delegate
            {
                long memory; double cpu; bool ok = true; if (example) { memory = 148L << 20; cpu = .004; ok = staged_ != "falha" && staged_ != "lendo"; } else ok = Hoard.Self(out memory, out cpu); big[0].Text = ok ? Tied(Drawer.Size(memory)) : "–"; big[1].Text = ok ? cpu.ToString(cpu < .1 ? "0.0%" : "0%", Lang.Culture) : "–"; if (!example && hoard == null) Weigh_(); Hoard.Found f = !example ? hoard : staged_ == "lendo" ? null : staged_ == "falha" ? new Hoard.Found { Bad = "x" } : new Hoard.Found { Size = staged_ == "vazio" ? new long[] { 0, 0, 40L << 10, 22L << 20 } : new long[] { 3420L << 20, 412L << 20, 96L << 20, 64L << 20 } };
                legend.Children.Clear(); if (f == null || f.Bad != null) { big[2].Text = "–"; bar.Visibility = Visibility.Collapsed; TextBlock t = Small(f == null ? Lang.T("Medindo a pasta…") : Lang.T("Não consegui ler a pasta.")); t.Margin = new Thickness(0, 0, 12, 0); t.VerticalAlignment = VerticalAlignment.Center; legend.Children.Add(t); if (f != null) legend.Children.Add(Retry_(delegate { hoard = null; RenewFill(); })); return; }
                big[2].Text = Tied((f.Cut ? Lang.T("Mais de ") : "") + Drawer.Size(f.All)); long[] size = { f.Size[0], f.Size[1], f.Size[2] + f.Size[3] }; string[] ink = { "Accent", "SoftText", "Track" }, name = { Lang.T("Modelos e vozes"), Lang.T("Jogos e medições"), Lang.T("Conversas e o programa") }; bar.Set(Array.ConvertAll<long, double>(size, delegate(long x) { return x; }), ink);
                for (int i = 0; i < 3; i++) { if (size[i] == 0) continue; StackPanel k = new StackPanel(); k.Orientation = Orientation.Horizontal; k.Margin = new Thickness(0, 0, 18, 3); Border b = new Border(); b.Width = b.Height = 9; b.CornerRadius = new CornerRadius(3); b.Margin = new Thickness(0, 1, 7, 0); b.VerticalAlignment = VerticalAlignment.Center; b.SetResourceReference(Border.BackgroundProperty, ink[i]); k.Children.Add(b); k.Children.Add(Small(name[i] + ", " + Drawer.Size(size[i]))); legend.Children.Add(k); }
            }); return takes;
        }
        /// The colors by name, in one look. The words of each one open under them.
        FrameworkElement Dyes_()
        {
            StackPanel all = new StackPanel(); Skin k = Palette.All[0].For(dark); WrapPanel app = new WrapPanel(), band = new WrapPanel(); Action<WrapPanel, FrameworkElement, string, string> put = delegate(WrapPanel to, FrameworkElement dye, string name, string text) { StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal; s.Margin = new Thickness(0, 0, 22, 8); s.Background = System.Windows.Media.Brushes.Transparent; s.ToolTip = text; dye.VerticalAlignment = VerticalAlignment.Center; dye.Margin = new Thickness(0, 1, 8, 0); s.Children.Add(dye); TextBlock t = new TextBlock(); t.Text = name; t.FontSize = 13; t.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(t); to.Children.Add(s); };
            foreach (string[] m in Meanings) put(app, Dye(null, m[0], false), m[1], m[2]); foreach (KeyValuePair<Mood, string[]> b in Bands) put(band, Dye(new SolidColorBrush(Face.Of(k.Band(b.Key))), null, true), b.Value[0], b.Value[1]); string[] heads = { Lang.T("No app e no overlay"), Lang.T("Na faixa do pneu") }; WrapPanel[] rows_ = { app, band };
            for (int i = 0; i < 2; i++) { DockPanel d = new DockPanel(); d.Margin = new Thickness(34, i == 0 ? 4 : 2, 0, 0); TextBlock h = Small(heads[i]); h.Width = 152; h.Margin = new Thickness(0, 1, 0, 0); d.Children.Add(h); d.Children.Add(rows_[i]); all.Children.Add(d); } return all;
        }

        // ---- the page
        void Shown_(StackPanel to)
        {
            CheckBox strip = Get<CheckBox>("Strip"), start = Get<CheckBox>("Startup"); StackPanel screen = new StackPanel(); TextBlock title = Label_(Lang.T("No Windows"), 15);  screen.Children.Add(title); TextBlock at = Small(""); at.Margin = new Thickness(0, 1, 0, 12); screen.Children.Add(at);
            // the taskbar of the person, with what the program puts in it
            Border desk = new Border(); desk.Height = 54; desk.CornerRadius = new CornerRadius(12); desk.BorderThickness = new Thickness(1); desk.SetResourceReference(Border.BorderBrushProperty, "Line"); Grid bar = new Grid(); desk.Child = bar; Image live = new Image(); live.Height = 48; live.Stretch = Stretch.Fill; live.HorizontalAlignment = HorizontalAlignment.Left; live.Margin = new Thickness(6, 0, 0, 0); bar.Children.Add(live); StackPanel apps = new StackPanel(); apps.Orientation = Orientation.Horizontal; apps.VerticalAlignment = VerticalAlignment.Center; bar.Children.Add(apps); foreach (string x in new string[] { null, "\uE721", "\uE8B7", "\uE774" }) { FrameworkElement b; if (x == null) b = Brand_("windows", 17, "SoftText"); else { b = Symbol(x, "SoftText"); b.Width = double.NaN; b.VerticalAlignment = VerticalAlignment.Center; } b.Margin = new Thickness(9, 0, 9, 0); apps.Children.Add(b); }
            StackPanel tray = new StackPanel(); tray.Orientation = Orientation.Horizontal; tray.HorizontalAlignment = HorizontalAlignment.Right; tray.VerticalAlignment = VerticalAlignment.Center; tray.Margin = new Thickness(0, 0, 16, 0); Image tyre = new Image(); tyre.Width = tyre.Height = 18; tyre.Margin = new Thickness(0, 0, 14, 0); tray.Children.Add(tyre); foreach (string x in new string[] { "\uE701", "\uE767" }) { TextBlock b = Symbol(x, "SoftText"); b.FontSize = 14; b.Width = double.NaN; b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(0, 0, 12, 0); tray.Children.Add(b); } TextBlock hour = new TextBlock(); hour.VerticalAlignment = VerticalAlignment.Center; hour.FontSize = 12; tray.Children.Add(hour); bar.Children.Add(tray); AutomationProperties.SetName(desk, Lang.T("Como fica a sua barra de tarefas")); screen.Children.Add(desk);
            Action paint = delegate { double room = desk.ActualWidth; if (room < 200) return; bool on = strip.IsChecked == true && config.Has("pc"); int wide = (int)Math.Min(506, Math.Max(284, room - 330)); live.Opacity = tyre.Opacity = start.IsChecked == true ? 1 : .35; desk.Background = new SolidColorBrush(dark ? Color.FromArgb(150, 12, 12, 14) : Color.FromArgb(170, 255, 255, 255)); live.Visibility = If(on); live.Width = wide; if (on) using (System.Drawing.Bitmap b = Strip.Draw(Active.List(config, last), Mind.Glance(last), Form.Get(config.Shape), Palette.Get(config.Palette), wide * 2, 96, !dark, false)) live.Source = Picture(b); apps.HorizontalAlignment = HorizontalAlignment.Left; apps.Margin = new Thickness(on ? wide + 14 : Math.Max(20, room / 2 - 70), 0, 0, 0); using (System.Drawing.Bitmap b = Icons.Draw(36, config.Shape, config.Palette)) tyre.Source = Clear__(b); at.Text = start.IsChecked == true ? Lang.T("Assim fica a barra de tarefas ao ligar o computador.") : Lang.T("Ao ligar o computador, só aparece depois que você abrir o Box Box."); hour.Text = BoxBox.Clock.Hour(example ? Moment_ : DateTime.Now); };
            desk.SizeChanged += delegate { paint(); }; renewShow.Add(paint); strip.Click += delegate { paint(); }; start.Click += delegate { paint(); };
            ComboBox tongue = Get<ComboBox>("Tongue"); Button reopen = Get<Button>("Reopen"); StackPanel words = new StackPanel(); tongue.Width = 136; tongue.VerticalAlignment = VerticalAlignment.Center; words.Children.Add(Thing_("\uE774", Lang.T("Idioma"), Lang.T("Vale ao reabrir."), tongue)); reopen.Margin = new Thickness(34, 0, 0, 10); reopen.HorizontalAlignment = HorizontalAlignment.Left; words.Children.Add(reopen); Grid under = Map_(new FrameworkElement[][] { new FrameworkElement[] { Thing_("\uE90E", Lang.T("Mostrar na barra de tarefas"), Lang.T("Ao vivo. Some em tela cheia."), strip) }, new FrameworkElement[] { words }, new FrameworkElement[] { Thing_("\uE7E8", Lang.T("Abrir com o Windows"), Lang.T("Fica pronto, perto do relógio."), start) } }); under.Margin = new Thickness(0, 14, 0, 0); screen.Children.Add(under); Border one = Slab_(screen); one.Margin = new Thickness(0, 0, 0, 14); to.Children.Add(one);
            // the versions, from the one before to the next
            StackPanel path = new StackPanel(); Grid g = new Grid(); for (int i = 0; i < 3; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); TextBlock was = Label_("", 16), said = Small(""), held = Small(""); Button go = Fresh_(said), undo = Return_(was, held); FrameworkElement[] marks = { Plate_("\uE81C", 44, "SoftText"), new Grid(), Plate_("\uE896", 44, "SoftText") }; bool? drawn = null; renewShow.Add(delegate { if (drawn == dark) return; drawn = dark; Grid seat = (Grid)marks[1]; seat.Children.Clear(); seat.Children.Add(Face_(44, Mood.Calm, 3, null)); }); TextBlock[] tells = { held, Small(Lang.T("Em uso")), said }; renewShow.Add(delegate { string a = Lang.T("A mais nova"); if (said.Text.StartsWith(a + ".", StringComparison.Ordinal)) said.Text = Lang.T("Ainda não saiu") + said.Text.Substring(a.Length); }); FrameworkElement[] names = { was, Label_("Box Box " + Renew.Mine, 16), Label_(Lang.T("A próxima"), 16) }; Button[] acts = { undo, null, go };
            for (int i = 0; i < 3; i++) { StackPanel s = new StackPanel(); DockPanel m = new DockPanel(); marks[i].Width = marks[i].Height = 44; if (i == 2) marks[i].HorizontalAlignment = HorizontalAlignment.Left; m.Children.Add(marks[i]); if (i < 2) { Border way = new Border(); way.Height = 3; way.CornerRadius = new CornerRadius(1.5); way.Margin = new Thickness(12, 0, 12, 0); way.VerticalAlignment = VerticalAlignment.Center; way.SetResourceReference(Border.BackgroundProperty, i == 0 ? "Accent" : "Track"); m.Children.Add(way); } s.Children.Add(m); names[i].Margin = new Thickness(0, 10, 0, 0); s.Children.Add(names[i]); TextBlock t = tells[i]; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 1, 16, 0); s.Children.Add(t); if (acts[i] != null) { acts[i].HorizontalAlignment = HorizontalAlignment.Left; acts[i].Margin = new Thickness(0, 9, 0, 0); s.Children.Add(acts[i]); } Grid.SetColumn(s, i); g.Children.Add(s); }
            path.Children.Add(g); Border cut = Rule(); cut.Margin = new Thickness(0, 16, 0, 0); path.Children.Add(cut); ListBox pace = Renews_(); pace.Width = 440; path.Children.Add(Thing_("\uE895", Lang.T("Quando sair uma nova"), Lang.T("Procuro uma vez por dia no GitHub, e volto atrás se ela não abrir."), pace)); Border two = Slab_(path); two.Padding = new Thickness(22, 17, 22, 6); two.Margin = new Thickness(0, 0, 0, 14); to.Children.Add(two);
            // what it takes from the computer, with the folder where it is
            StackPanel own = new StackPanel(); DockPanel top = new DockPanel(); top.Margin = new Thickness(0, 0, 0, 12); TextBlock net = Small(Kept__); net.TextWrapping = TextWrapping.Wrap; net.Visibility = Visibility.Collapsed; net.Margin = new Thickness(0, 12, 0, 0); Button folder = Get<Button>("OpenFolder"); folder.FontSize = 13; folder.Padding = new Thickness(14, 6, 14, 7); folder.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(folder, Dock.Right); top.Children.Add(folder); StackPanel ask = new StackPanel(); ask.Orientation = Orientation.Horizontal; ask.VerticalAlignment = VerticalAlignment.Center; ask.Margin = new Thickness(0, 0, 16, 0); TextBlock q = Small(Lang.T("Quando uso a internet")); q.VerticalAlignment = VerticalAlignment.Center; ask.Children.Add(q); ask.Children.Add(Info_(Lang.T("Quando uso a internet"), net)); DockPanel.SetDock(ask, Dock.Right); top.Children.Add(ask); StackPanel word = new StackPanel(); word.Children.Add(Label_(Lang.T("O que eu ocupo"), 15)); word.Children.Add(Small(Lang.T("Seus dados ficam só neste computador."))); top.Children.Add(word); own.Children.Add(top); own.Children.Add(Takes_()); own.Children.Add(net); Border kept = Slab_(own); kept.Margin = new Thickness(0, 0, 0, 14); to.Children.Add(kept); spots_["kept"] = kept;
            // what it does without being asked
            StackPanel alone = new StackPanel(); TextBlock h = Label_(Lang.T("O que eu faço sozinho"), 15); h.Margin = new Thickness(0, 0, 0, 2); alone.Children.Add(h); alone.Children.Add(Map_(new FrameworkElement[][] { new FrameworkElement[] { NewsRow_(false) }, new FrameworkElement[] { SavesRow_(false) }, new FrameworkElement[] { PartRow_(false)[0] } })); Border three = Slab_(alone); three.Padding = new Thickness(22, 17, 22, 9); three.Margin = new Thickness(0, 0, 0, 14); to.Children.Add(three);
            // what is looked for now and then
            StackPanel last_ = new StackPanel(), rack = new StackPanel(); Border four = Slab_(last_); four.Padding = new Thickness(22, 8, 22, 6); rack.Tag = four; last_.Children.Add(rack); FrameworkElement names_ = Dyes_(); Tucked dyes = Tuck_(rack, "dyes", "\uE790", Lang.T("As mesmas em toda página, sobre o jogo e no rosto."), null, Meanings_()); dyes.Row.Children[0].Visibility = Visibility.Collapsed; last_.Children.Add(names_); dyes.Body.IsVisibleChanged += delegate { names_.Visibility = If(!dyes.Open); }; Border line = Rule(); line.Margin = new Thickness(0, 6, 0, 0); last_.Children.Add(line); FrameworkElement lap_ = Thing_("\uE7BE", Lang.T("Volta de apresentação"), Lang.T("Um minuto, na tela de verdade."), Get<Button>("TourAgain")); spots_["about"] = lap_;
            last_.Children.Add(Map_(new FrameworkElement[][] { new FrameworkElement[] { lap_ }, new FrameworkElement[] { Thing_("\uEC32", Lang.T("Apoiar o projeto"), Lang.T("Grátis com ou sem café. Nada muda para quem apoia."), Get<Button>("Coffee")) } })); to.Children.Add(four);
        }
        /// A small picture with transparency, as Windows keeps it.
        static System.Windows.Media.Imaging.BitmapSource Clear__(System.Drawing.Bitmap b)
        {
            using (System.Drawing.Bitmap p = b.Clone(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) return Picture(p);
        }
    }
}
