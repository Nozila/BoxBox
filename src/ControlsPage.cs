using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace BoxBox
{
    /// The window: the page of controls, with the profiles, the screen, the sound, the shortcuts and the disks.
    sealed partial class Ui
    {
        readonly List<Action> controlShow = new List<Action>(); int lightNow = -2, volumeNow = -2, hzNow; bool? wifiNow, blueNow; List<int> hzAll = new List<int>(); List<string[]> disks; bool readingAll; Strain strain; Nvidia.Span span; bool spanned; string presetNote;
        /// Reads what Windows has to be asked about, away from the window.
        void Sense()
        {
            if (example) { lightNow = 80; volumeNow = 35; hzNow = 144; hzAll = new List<int> { 60, 144 }; wifiNow = true; blueNow = false; if (disks == null) disks = new List<string[]> { new string[] { "NVMe 512", "0", "SSD", "512 GB" }, new string[] { "NVMe 1000", "0", "SSD", "1000 GB" } }; return; } if (readingAll) return; readingAll = true; ThreadPool.QueueUserWorkItem(delegate { int l = Switches.Light, v = Switches.Volume, h = Switches.Hz; List<int> r = Switches.Rates(); bool? w = Switches.Air("WiFi"), b = Switches.Air("Bluetooth"); List<string[]> d = disks ?? Switches.Disks(); Window.Dispatcher.BeginInvoke(new Action(delegate { readingAll = false; lightNow = l; volumeNow = v; hzNow = h; hzAll = r; wifiNow = w; blueNow = b; disks = d; if (page == "controls") Fill_(); })); });
        }
        void Controls_() { Sense(); Fill_(); }
        void Fill_() { bool was = loading; loading = true; try { foreach (Action a in controlShow) a(); } finally { loading = was; } }
        static void Later(Action a) { ThreadPool.QueueUserWorkItem(delegate { a(); }); }
        FrameworkElement Shown(FrameworkElement f, Func<bool> when) { rows.Add(delegate { f.Visibility = If(when()); }); return f; }
        void WireControls()
        {
            board = Get<StackPanel>("ControlLeft"); rows = controlShow; first = true; after = delegate(bool all) { Changed(false); Fill_(); };
            StackPanel saved = new StackPanel(); controlShow.Add(delegate { Presets_(saved); }); TextBox name = new TextBox(); name.Width = 190; name.MaxLength = 24; AutomationProperties.SetName(name, Lang.T("Nome do perfil")); Action keep = delegate { string n = name.Text.Trim(); if (n == "") { name.Focus(); return; } Preset old = Preset.Find(config, n); if (old == null && config.Presets.Count >= Preset.Most) { presetNote = Lang.T("Já são 8. Apague um para guardar outro."); Fill_(); return; } Preset p = Preset.Of(config, n); if (old != null) { p.Key = old.Key; config.Presets[config.Presets.IndexOf(old)] = p; } else config.Presets.Add(p); presetNote = null; name.Text = ""; Changed(false); Fill_(); }; name.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; keep(); } }; StackPanel add = new StackPanel(); add.Orientation = Orientation.Horizontal; add.Children.Add(Hinted(name, Lang.T("Silêncio, Ranqueada…"))); Button go = Act(Lang.T("Guardar"), keep); go.Margin = new Thickness(8, 0, 0, 0); add.Children.Add(go);
            ComboBox plug = new ComboBox(); plug.Width = 190; controlShow.Add(delegate { plug.Items.Clear(); plug.Items.Add(Lang.T("Não mudar nada")); foreach (Preset p in config.Presets) plug.Items.Add(p.Name); Preset at = Preset.Find(config, config.OnBattery); plug.SelectedIndex = at == null ? 0 : 1 + config.Presets.IndexOf(at); }); plug.SelectionChanged += delegate { if (loading || plug.SelectedIndex < 0) return; config.OnBattery = plug.SelectedIndex == 0 ? null : config.Presets[plug.SelectedIndex - 1].Name; Changed(false); };
            Box(Lang.T("Perfis"), Line(Lang.T("Guardar o jeito de agora"), Lang.T("Energia, ventoinhas, placa de vídeo, overlay e luz do teclado, tudo junto."), add), saved, Line(Lang.T("Ao sair da tomada"), Lang.T("Na volta, tudo fica como estava."), plug));

            FrameworkElement light = Slide(5, 100, 5, "%", delegate { return Math.Max(5, lightNow); }, delegate(int v) { lightNow = v; Later(delegate { Switches.Lit(v); }); }); ListBox rate = new ListBox(); rate.Style = (Style)Window.Resources["Segments"]; controlShow.Add(delegate { rate.Items.Clear(); List<int> l = new List<int>(hzAll); while (l.Count > 5) l.RemoveAt(1); foreach (int h in l) { ListBoxItem i = new ListBoxItem(); i.Content = h + " Hz"; i.Tag = h; i.IsSelected = h == hzNow; rate.Items.Add(i); } }); rate.SelectionChanged += delegate { ListBoxItem i = rate.SelectedItem as ListBoxItem; if (loading || i == null) return; int h = (int)i.Tag; hzNow = h; Later(delegate { Switches.Rate(h); Window.Dispatcher.BeginInvoke(new Action(Sense)); }); };
            Box(Lang.T("Tela"), Shown(Line(Lang.T("Brilho"), null, light), delegate { return lightNow >= 0; }), Shown(Line(Lang.T("Taxa de atualização"), hzAll.Count < 2 ? Lang.T("Mais alta deixa tudo mais fluido. Mais baixa poupa bateria.") : null, rate), delegate { return hzAll.Count > 1; }), Line(Lang.T("Tom da tela"), Lang.T("Mais quente cansa menos à noite. Neutro volta ao normal."), Segments(new string[] { Lang.T("Neutro"), Lang.T("Quente"), Lang.T("Bem quente") }, delegate { return config.Warmth; }, delegate(int v) { config.Warmth = v; })), Switch(Lang.T("Só à noite"), Lang.T("Aplica o tom das 19h às 6h."), delegate { return config.WarmNight; }, delegate(bool v) { config.WarmNight = v; }));
            CheckBox wifi = Switch("Wi-Fi", null, delegate { return wifiNow == true; }, delegate(bool v) { wifiNow = v; Later(delegate { Switches.Air("WiFi", v); }); }), blue = Switch("Bluetooth", null, delegate { return blueNow == true; }, delegate(bool v) { blueNow = v; Later(delegate { Switches.Air("Bluetooth", v); }); });
            Box(Lang.T("Som e sem fio"), Shown(Line("Volume", null, Slide(0, 100, 5, "%", delegate { return Math.Max(0, volumeNow); }, delegate(int v) { volumeNow = v; Later(delegate { Switches.Loud(v); }); })), delegate { return volumeNow >= 0; }), Shown(wifi, delegate { return wifiNow != null; }), Shown(blue, delegate { return blueNow != null; }));

            board = Get<StackPanel>("ControlRight"); first = true; StackPanel combos = new StackPanel(); controlShow.Add(delegate { Combos_(combos); }); TextBox what = new TextBox(); what.MaxLength = 200; what.Width = 210; AutomationProperties.SetName(what, Lang.T("O que a tecla pede")); Action put = delegate { string t = what.Text.Trim(); if (t == "" || config.Combos.Count >= 12) { what.Focus(); return; } config.Combos.Add(new Combo { Text = t }); what.Text = ""; Changed(false); Fill_(); }; what.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; put(); } }; DockPanel fresh = new DockPanel(); fresh.Margin = new Thickness(0, 11, 0, 11); Button plus = Act(Lang.T("Criar"), put); plus.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(plus, Dock.Right); fresh.Children.Add(plus); what.Width = double.NaN; fresh.Children.Add(Hinted(what, Lang.T("abre o Discord, volume em 20…"))); TextBlock how = Small(Lang.T("Escreva um pedido e escolha a tecla. Ele roda como se você tivesse falado.")); how.Margin = new Thickness(0, 11, 0, 11);
            Box(Lang.T("Suas teclas"), how, combos, fresh); Box(Lang.T("Dentro do jogo"), Switch(Lang.T("Travar a tecla Windows"), Lang.T("Só com o jogo na frente. Nenhuma outra tecla é lida."), delegate { return config.WinLock; }, delegate(bool v) { config.WinLock = v; }));
            strain = new Strain(delegate { return last; }); Button run = Act("", delegate { if (strain.Going) strain.Stop(); else strain.Start(); }); TextBlock said = Small(""); strain.Changed = delegate { Window.Dispatcher.BeginInvoke(new Action(delegate { if (page == "controls") Fill_(); })); }; controlShow.Add(delegate { run.Content = strain.Going ? Lang.T("Parar") : Lang.T("Testar"); run.IsEnabled = strain.Going || last.Game == null; }); FrameworkElement test = Line(Lang.T("Teste do processador"), " ", run); TextBlock note = (TextBlock)((StackPanel)((DockPanel)test).Children[1]).Children[1]; controlShow.Add(delegate { note.Text = strain.Going ? Lang.T("Carga máxima em todos os núcleos. Faltam ") + strain.Left + " s." : strain.Text ?? (last.Game != null ? Lang.T("Feche o jogo para testar.") : Lang.T("Um minuto de carga máxima, para ver quanto clock a refrigeração aguenta.")); });
            StackPanel list = new StackPanel(); controlShow.Add(delegate { list.Children.Clear(); if (disks == null || disks.Count == 0) { TextBlock t = Small(disks == null ? Lang.T("Perguntando ao Windows…") : Lang.T("O Windows não informou os discos.")); t.Margin = new Thickness(0, 11, 0, 11); list.Children.Add(t); } else foreach (string[] d in disks) { if (list.Children.Count > 0) list.Children.Add(Rule()); list.Children.Add(Line(d[0] == "" ? d[2] : d[0], d[2] + ", " + d[3], Tag(d[1] == "0" ? Lang.T("Saudável") : d[1] == "1" ? Lang.T("Atenção") : d[1] == "2" ? Lang.T("Com defeito") : Lang.T("Sem informação")))); } });
            Box(Lang.T("Saúde"), test, list, Line(Lang.T("Planilhas das partidas"), Lang.T("Uma leitura a cada 5 segundos, guardada só aqui."), Act(Lang.T("Abrir pasta"), delegate { string f = Path.Combine(Folder, "historico"); if (!example && Directory.Exists(f)) Open(f); })));
            WireGpuMore();
        }
        void Presets_(StackPanel to)
        {
            to.Children.Clear(); if (config.Presets.Count == 0 || presetNote != null) { TextBlock t = Small(presetNote ?? Lang.T("Nenhum perfil ainda. Deixe tudo do seu jeito e dê um nome.")); t.Margin = new Thickness(0, 11, 0, 11); to.Children.Add(t); }
            foreach (Preset x in config.Presets.ToArray()) { Preset p = x; if (to.Children.Count > 0) to.Children.Add(Rule()); StackPanel act = new StackPanel(); act.Orientation = Orientation.Horizontal; act.Children.Add(Once(Keys_(p.Name, delegate { return p.Key; }, delegate(int v) { p.Key = v; }))); Button use = Act(p.Same(config) ? Lang.T("Em uso") : Lang.T("Usar"), delegate { p.Use(config); Changed(true); Fill_(); }); use.IsEnabled = !p.Same(config); use.Margin = new Thickness(8, 0, 0, 0); act.Children.Add(use); act.Children.Add(Drop_(Lang.T("Apagar o perfil ") + p.Name, delegate { config.Presets.Remove(p); if (config.OnBattery != null && Preset.Find(config, config.OnBattery) == null) config.OnBattery = null; Changed(false); Fill_(); })); to.Children.Add(Line(p.Name, null, act)); }
        }
        void Combos_(StackPanel to)
        {
            to.Children.Clear(); foreach (Combo x in config.Combos.ToArray()) { Combo c = x; if (to.Children.Count > 0) to.Children.Add(Rule()); StackPanel act = new StackPanel(); act.Orientation = Orientation.Horizontal; act.Children.Add(Once(Keys_(c.Text, delegate { return c.Key; }, delegate(int v) { c.Key = v; }))); act.Children.Add(Drop_(Lang.T("Apagar a tecla de ") + c.Text, delegate { config.Combos.Remove(c); Changed(false); Fill_(); })); to.Children.Add(Line(c.Text, null, act)); }
        }
        /// A row made again at each drawing shows its value at once and leaves nothing in the list of what is refreshed.
        FrameworkElement Once(FrameworkElement f) { if (rows.Count > 0) { Action a = rows[rows.Count - 1]; rows.RemoveAt(rows.Count - 1); a(); } f.MinWidth = 120; return f; }
        Button Drop_(string name, Action a) { Button b = new Button(); b.Content = "\uE74D"; b.FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); b.FontSize = 13; b.Width = 34; b.Padding = new Thickness(0); b.Margin = new Thickness(8, 0, 0, 0); b.ToolTip = Lang.T("Apagar"); AutomationProperties.SetName(b, name); b.Click += delegate { a(); }; return b; }

        // ---- graphics chip: memory and energy
        void WireGpuMore()
        {
            board = Get<StackPanel>("GpuMore"); rows = new List<Action>(); List<Action> mine = rows; first = true; after = delegate(bool all) { Changed(false); }; FrameworkElement memory = Line(Lang.T("Memória da placa"), Lang.T("Sobe o clock da memória. Riscos ou cores erradas no jogo querem dizer que passou do ponto."), Slide(0, GpuLimits.MaxMemory, 50, " MHz", delegate { return config.GpuMemory; }, delegate(int v) { config.GpuMemory = v; }, Lang.T("Original"))), watts = Line(Lang.T("Limite de energia"), Lang.T("Menos watts, menos calor e um pouco menos de FPS."), Slide(40, 100, 5, "%", delegate { return config.GpuWatts == 0 ? 100 : config.GpuWatts; }, delegate(int v) { config.GpuWatts = v >= 100 ? 0 : v; }));
            FrameworkElement body = null; Box(Lang.T("Ajuste fino, só nos jogos"), memory, watts, Switch(Lang.T("Avisar quando sair driver novo"), Lang.T("Pergunta para a NVIDIA uma vez por semana. Não baixa nem instala nada."), delegate { return config.DriverWatch; }, delegate(bool v) { config.DriverWatch = v; })); body = board; controlShow.Add(delegate { }); gpuMore = delegate
            {
                bool can = example || span.Watts > 0 || span.Memory > 0; body.Visibility = If(can && !noNvidia); memory.Visibility = If(example || span.Memory > 0); watts.Visibility = If(example || span.Watts > 0); bool open = example || Setup.Extras && !config.Steady; memory.IsEnabled = watts.IsEnabled = open; memory.Opacity = watts.Opacity = open ? 1 : .5; bool was = loading; loading = true; try { foreach (Action a in mine) a(); } finally { loading = was; }
            };
        }
        Action gpuMore = delegate { };
        /// What the chip accepts is read once; reading needs no permission.
        void GpuMore_() { if (!spanned && !example) { spanned = true; ThreadPool.QueueUserWorkItem(delegate { Nvidia n = new Nvidia(); Nvidia.Span s = n.Reach(); n.Close(); Window.Dispatcher.BeginInvoke(new Action(delegate { span = s; gpuMore(); })); }); } gpuMore(); }
    }
}
