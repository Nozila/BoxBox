using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace BoxBox
{
    /// The window: the page of the mouse and the microphone. The mouse belongs to the program near the clock, which gives it back when it closes;
    /// this page only shows what it read and writes the choices down. The microphone is spoken to from here, and only while the page is in front.
    sealed partial class Ui
    {
        readonly List<Action> deskShow = new List<Action>(); readonly DispatcherTimer deskTimer = new DispatcherTimer(); readonly object deskGate = new object(); readonly Dictionary<string, Action> deskWish = new Dictionary<string, Action>(); MiceBoard deskBoard; MouseState mouseNow = new MouseState(); string mouseSeen, buttonsFor, deskNote, micNote, micReport; bool allButtons, peakBusy, micLooked; volatile bool deepBusy; int deskTick; DateTime micHeld;
        YetiMic yeti; YetiState yetiNow; SoundEnd micEnd, phoneEnd; string micName; int micLevel = -1, phoneLevel = -1; bool micMuted; double micPeak;

        void Desk_()
        {
            if (example) { SampleDesk(); DeskFill(); return; } if (config.Has("pc") && !deskTimer.IsEnabled) { deskTick = 0; deskTimer.Start(); } DeskFill();
        }
        void DeskFill() { bool was = loading; loading = true; try { foreach (Action a in deskShow) a(); } finally { loading = was; } }
        /// Every 120 ms for the meter, and much less often for what costs a question to a device.
        void DeskTick()
        {
            if (page != "desk") { deskTimer.Stop(); ThreadPool.QueueUserWorkItem(delegate { lock (deskGate) { if (yeti != null) yeti.Close(); yeti = null; micEnd = phoneEnd = null; } }); return; } if (Window.WindowState == WindowState.Minimized) return; int n = deskTick++;
            if (n % 6 == 0)
            {
                MouseState s; try { if (deskBoard == null) deskBoard = new MiceBoard("BoxBox", false); deskBoard.Look(); s = deskBoard.Read(); } catch (FileNotFoundException) { s = new MouseState { Where = "off" }; } catch (WaitHandleCannotBeOpenedException) { s = new MouseState { Where = "off" }; } catch (UnauthorizedAccessException) { s = new MouseState { Where = "off" }; }
                string now = Ai.Js().Serialize(s); if (now != mouseSeen) { mouseSeen = now; mouseNow = s; DeskFill(); }
            }
            if (n % 20 == 0 && !deepBusy) { deepBusy = true; bool seek = n % 60 == 0; ThreadPool.QueueUserWorkItem(delegate { try { Deep(seek); } finally { deepBusy = false; } }); }
            SoundEnd e = micEnd; if (!peakBusy && e != null) { peakBusy = true; ThreadPool.QueueUserWorkItem(delegate { double v = e.Peak; Window.Dispatcher.BeginInvoke(new Action(delegate { peakBusy = false; micPeak = Math.Max(v, micPeak * .72); Meter_(); })); }); }
        }
        /// Asks Windows and the microphone where everything is. Away from the window: each answer can take a while.
        void Deep(bool seek)
        {
            YetiState y; int level = -1, phones = -1; bool muted = false; string name = null; DateTime began = DateTime.UtcNow; lock (deskGate)
            {
                if (page != "desk") return; // left while this waited for its turn: nothing is opened again
                if (seek || micEnd == null || micEnd.Level < 0) { micEnd = SoundEnd.Find(true); phoneEnd = SoundEnd.Find(false); } if (yeti == null && seek) yeti = YetiMic.Find(); y = yeti == null ? null : yeti.Read(); if (y != null && y.Muted < 0 && y.Gain < 0 && y.Phones < 0 && y.Pattern < 0) { yeti.Close(); yeti = null; y = null; }
                if (micEnd != null) { level = micEnd.Level; muted = micEnd.Muted; name = micEnd.Name; } if (phoneEnd != null) phones = phoneEnd.Level;
            }
            Window.Dispatcher.BeginInvoke(new Action(delegate { micLooked = true; if (began < micHeld) return; /* read before the last change arrived */ micName = name; micLevel = level; micMuted = muted; phoneLevel = phones; yetiNow = y; if (page == "desk") DeskFill(); }));
        }
        /// A change asked by the person. While a slider is being dragged only its last value goes; what fails is said.
        void MicDo(string what, Func<bool> change)
        {
            micHeld = DateTime.UtcNow.AddSeconds(1.2); if (example) return; Action go = delegate { bool ok = change(); Window.Dispatcher.BeginInvoke(new Action(delegate { micHeld = DateTime.UtcNow.AddSeconds(.2); micNote = ok ? null : Lang.T("O microfone não confirmou a mudança. O valor volta ao que ele disser."); DeskFill(); })); };
            lock (deskWish) { bool had = deskWish.ContainsKey(what); deskWish[what] = go; if (had) return; } ThreadPool.QueueUserWorkItem(delegate { lock (deskGate) { Action a; lock (deskWish) { a = deskWish[what]; deskWish.Remove(what); } a(); } });
        }
        bool HasMouse { get { return mouseNow.Name != null && (mouseNow.Where == "here" || mouseNow.Where == "asleep"); } }

        // ---- pieces of this page
        FrameworkElement DeskLive(string name, Func<string> what, FrameworkElement control) { FrameworkElement f = Line(name, " ", control); TextBlock t = (TextBlock)((StackPanel)((Fit)f).Children[1]).Children[1]; AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); rows.Add(delegate { string v = what(); t.Text = Tied(v ?? ""); t.Visibility = If(!string.IsNullOrEmpty(v)); }); return f; }
        TextBlock DeskWord(Func<string> what) { TextBlock t = Small(""); t.LineHeight = 19; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 11, 0, 11); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); rows.Add(delegate { string v = what(); t.Text = Tied(v ?? ""); t.Visibility = If(!string.IsNullOrEmpty(v)); }); return t; }
        TextBlock Big_(string text, double size, FontWeight weight) { TextBlock t = new TextBlock(); t.Text = text; t.FontSize = size; t.FontWeight = weight; t.FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Display, Segoe UI"); return t; }
        Border Card_(UIElement inside) { Border b = new Border(); b.Style = Get<Border>("OptionBox").Style; b.Padding = new Thickness(22, 18, 22, 18); b.Child = inside; return b; }
        /// A bar from 0 to 1 that follows the width it is given.
        static Border Bar_(out Action<double> set) { Border track = new Border(), fill = new Border(); track.Height = 6; track.CornerRadius = fill.CornerRadius = new CornerRadius(3); track.SetResourceReference(Border.BackgroundProperty, "Track"); fill.SetResourceReference(Border.BackgroundProperty, "Text"); fill.HorizontalAlignment = HorizontalAlignment.Left; track.Child = fill; double part = 0; Action lay = delegate { fill.Width = Math.Max(0, track.ActualWidth * part); }; track.SizeChanged += delegate { lay(); }; set = delegate(double v) { part = Math.Max(0, Math.Min(1, v)); lay(); }; return track; }
        Action Meter_ = delegate { };
        static string Hz_(int ms) { return ms <= 0 ? "–" : (1000 / ms) + " Hz"; }

        void WireDesk()
        {
            deskTimer.Interval = TimeSpan.FromMilliseconds(120); deskTimer.Tick += delegate { DeskTick(); }; Pair_(null); rows = deskShow; first = true; after = delegate(bool all) { deskNote = null; Changed(false); DeskFill(); }; board = Get<StackPanel>("MouseLeft"); MouseHead(); MouseBox(); board = Get<StackPanel>("MouseRight"); first = true; ButtonBox(); board = Get<StackPanel>("MicLeft"); MicHead(); board = Get<StackPanel>("MicRight"); first = true; YetiBox(); WireScene();
        }

        // ---- the mouse
        /// What there is to say when there is no reading: a title and what to do about it.
        internal static string[] MouseBlank(MouseState s)
        {
            switch (s.Where)
            {
                case "hub": return new string[] { Lang.T("O Logitech G HUB está aberto"), Lang.T("É ele que manda no mouse agora. Feche o G HUB, também perto do relógio, e o Box Box assume.") };
                case "none": return new string[] { Lang.T("Nenhum mouse da Logitech encontrado"), Lang.T("Ligue o receptor ou o cabo na USB. Por Bluetooth o mouse ainda não aparece aqui.") };
                case "asleep": return new string[] { Lang.T("O mouse está dormindo ou desligado"), Lang.T("O receptor respondeu, o mouse não. Mexa nele ou confira a chave embaixo.") };
                case "off": return new string[] { Lang.T("O Box Box perto do relógio não respondeu"), Lang.T("É ele que conversa com o mouse. Feche o Box Box por lá e abra de novo.") };
                default: return new string[] { Lang.T("Procurando o mouse"), Lang.T("Leva alguns segundos.") };
            }
        }
        /// The battery in big letters, and what the number is worth.
        internal static string[] MouseCharge(MouseState s)
        {
            string volts = s.Millivolts > 0 ? (s.Millivolts / 1000.0).ToString("0.00", Lang.Culture) + " V" : null; string big = s.Power == 2 ? "100%" : s.Percent >= 0 ? (s.Exact ? "" : "≈ ") + s.Percent + "%" : s.Power == 1 ? Lang.T("Carregando") : s.Power == 3 ? Lang.T("No cabo") : "–";
            string small = s.Power == 2 ? Lang.T("Carga completa") : s.Percent < 0 ? volts == null ? Lang.T("O mouse não informa a bateria") : volts + Lang.T(". A porcentagem volta fora do cabo") : s.Power == 1 ? Lang.T("Carregando") : s.Exact ? Lang.T("Informado pelo mouse") : Lang.T("Estimado pela tensão, ") + volts; return new string[] { big, small };
        }
        void MouseHead()
        {
            StackPanel all = new StackPanel(), blank = new StackPanel(), here = new StackPanel(); TextBlock title = Big_("", 20, FontWeights.SemiBold), text = Small(""); title.TextWrapping = TextWrapping.Wrap; text.Margin = new Thickness(0, 4, 0, 0); text.LineHeight = 19; blank.Children.Add(title); blank.Children.Add(text); all.Children.Add(blank); all.Children.Add(here);
            DockPanel top = new DockPanel(); StackPanel power = new StackPanel(), names = new StackPanel(); power.Margin = new Thickness(20, 0, 0, 0); TextBlock big = Big_("", 34, FontWeights.SemiBold), small = Small(""), name = Big_("", 20, FontWeights.SemiBold), state = Small(""); big.HorizontalAlignment = small.HorizontalAlignment = HorizontalAlignment.Right; big.LineHeight = 40; small.FontSize = 12.5; name.TextWrapping = TextWrapping.Wrap; name.Margin = new Thickness(0, 8, 0, 0); state.Margin = new Thickness(0, 3, 0, 0); state.LineHeight = 19; power.Children.Add(big); power.Children.Add(small); names.Children.Add(name); names.Children.Add(state); DockPanel.SetDock(power, Dock.Right); top.Children.Add(power); top.Children.Add(names); here.Children.Add(top);
            Action<double> set; Border bar = Bar_(out set); bar.Margin = new Thickness(0, 14, 0, 16); here.Children.Add(bar); System.Windows.Controls.Primitives.UniformGrid three = new System.Windows.Controls.Primitives.UniformGrid(); three.Rows = 1; TextBlock[] value = new TextBlock[3]; string[] label = { Lang.T("Sensibilidade"), Lang.T("Taxa de resposta"), Lang.T("Quem manda") }; for (int i = 0; i < 3; i++) { StackPanel s = new StackPanel(); value[i] = Big_("", 17, FontWeights.SemiBold); TextBlock l = Small(label[i]); l.FontSize = 12.5; s.Children.Add(value[i]); s.Children.Add(l); three.Children.Add(s); } here.Children.Add(three); board.Children.Add(Card_(all));
            rows.Add(delegate
            {
                MouseState s = mouseNow; bool has = HasMouse; blank.Visibility = If(!has); here.Visibility = If(has); if (!has) { string[] w = MouseBlank(s); title.Text = w[0]; text.Text = Tied(w[1]); return; } string[] c = MouseCharge(s); big.Text = c[0]; big.FontSize = c[0].Length > 6 ? 22 : 34; small.Text = c[1]; name.Text = s.Name; bool sleeps = s.Where == "asleep"; state.Text = Tied(sleeps ? Lang.T("Dormindo ou desligado. Estes são os últimos valores lidos.") : s.Held ? Lang.T("Seguindo as suas escolhas.") : Lang.T("Só acompanhando, sem mudar nada.")); here.Opacity = 1; bar.Visibility = If(s.Percent >= 0 || s.Power == 2); set(s.Power == 2 ? 1 : s.Percent / 100.0);
                value[0].Text = s.Dpi < 0 ? "–" : s.Dpi.ToString("#,0", Lang.Culture) + " DPI"; value[1].Text = Hz_(s.Rate); value[2].Text = s.Held ? "Box Box" : s.Mode == 1 ? Lang.T("Memória do mouse") : s.Mode == 2 ? Lang.T("Outro programa") : Lang.T("O próprio mouse");
            });
        }
        void MouseBox()
        {
            MouseSetup none = new MouseSetup(); Func<MouseSetup> m = delegate { return config.Mouse ?? none; }; CheckBox on = Switch(Lang.T("Box Box no comando do mouse"), "!" + Lang.T("Vale enquanto o Box Box estiver aberto; ao fechar, o mouse volta ao que era. Enquanto isso, os botões de DPI do mouse deixam de trocar a sensibilidade."), delegate { return m().On; }, delegate(bool v) { m().On = v; });
            TextBox dpi = new TextBox(); dpi.Width = 84; dpi.MaxLength = 6; AutomationProperties.SetName(dpi, Lang.T("Sensibilidade em DPI")); Action<int> use = delegate(int v) { MouseState s = mouseNow; m().Dpi = MouseWire.Near(v, s.Low, s.High, s.Step, s.Fixed); after(true); }; Action typed = delegate { int v; if (int.TryParse(dpi.Text.Replace(".", "").Replace(",", "").Trim(), out v) && v > 0) { Keyboard.ClearFocus(); use(v); } else dpi.Focus(); }; dpi.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; typed(); } }; Button go = Act(Lang.T("Usar"), typed); rows.Add(delegate { int v = m().On && m().Dpi > 0 ? m().Dpi : mouseNow.Dpi; if (!dpi.IsKeyboardFocused) dpi.Text = v > 0 ? v.ToString(System.Globalization.CultureInfo.InvariantCulture) : ""; });
            FrameworkElement dpiRow = DeskLive(Lang.T("Sensibilidade"), delegate { MouseState s = mouseNow; return s.Fixed != null && s.Fixed.Length > 0 ? Lang.T("Este mouse tem ") + s.Fixed.Length + Lang.T(" valores. Uso o mais perto do que você escrever.") : s.High > 0 ? s.Low.ToString("#,0", Lang.Culture) + " – " + s.High.ToString("#,0", Lang.Culture) + (s.Step > 0 ? Lang.T(" DPI, em passos de ") + s.Step : " DPI") + "." : null; }, Side(dpi, go)); WrapPanel chips = new WrapPanel(); chips.Margin = new Thickness(0, 11, 0, 4); foreach (int x in new int[] { 400, 800, 1200, 1600, 2400, 3200 }) { int v = x; chips.Children.Add(Chip(v.ToString("#,0", Lang.Culture), delegate { use(v); })); }
            ListBox rate = new ListBox(); rate.Style = (Style)Window.Resources["Segments"]; string ratesFor = null; rows.Add(delegate { int[] l = mouseNow.Rates ?? new int[0]; int now = m().On && m().Rate > 0 ? m().Rate : mouseNow.Rate; string key = string.Join(",", Array.ConvertAll<int, string>(l, delegate(int v) { return v.ToString(); })); if (key != ratesFor) { ratesFor = key; rate.Items.Clear(); for (int i = l.Length - 1; i >= 0; i--) rate.Items.Add(new ListBoxItem { Content = Hz_(l[i]), Tag = l[i] }); } foreach (ListBoxItem i in rate.Items) i.IsSelected = (int)i.Tag == now; }); rate.SelectionChanged += delegate { ListBoxItem i = rate.SelectedItem as ListBoxItem; if (loading || i == null) return; m().Rate = (int)i.Tag; after(true); };
            FrameworkElement rateRow = Line(Lang.T("Taxa de resposta"), Lang.T("Quantas vezes por segundo o mouse avisa onde está. Mais alta responde melhor e gasta mais bateria."), rate); FrameworkElement back = Line(Lang.T("Desfazer as escolhas"), Lang.T("Sensibilidade, taxa e botões voltam ao que o mouse tinha."), Act(Lang.T("Desfazer"), delegate { m().Dpi = m().Rate = 0; m().Buttons = null; after(true); })); TextBlock trouble = DeskWord(delegate { return mouseNow.Trouble; });
            CheckBox low = Switch(Lang.T("Avisar com pouca bateria"), Lang.T("Abaixo de 15%, uma vez por carga. No jogo, aparece junto dos outros avisos."), delegate { return m().Low; }, delegate(bool v) { m().Low = v; }); Box(Lang.T("Ajustes do mouse"), on, trouble, dpiRow, chips, rateRow, back, low);
            FrameworkElement box = (FrameworkElement)board.Children[board.Children.Count - 1]; rows.Add(delegate { box.Visibility = If(HasMouse); bool open = m().On; foreach (FrameworkElement f in new FrameworkElement[] { dpiRow, chips, rateRow }) { f.IsEnabled = open; f.Opacity = open ? 1 : .5; } rateRow.Visibility = If(mouseNow.Rates != null && mouseNow.Rates.Length > 1); back.Visibility = If(open && (m().Dpi > 0 || m().Rate > 0 || m().Buttons != null)); });
        }
        static readonly int[] duties = { -1, 1, 2, 3, 4, 5, 0 }; static readonly string[] duty = { Lang.T("De fábrica"), Lang.T("Clique esquerdo"), Lang.T("Clique direito"), Lang.T("Clique do meio"), Lang.T("Voltar"), Lang.T("Avançar"), Lang.T("Nada") };
        /// The choices with one button changed; null when that would leave the mouse without one of the two clicks.
        internal static List<int> Rewired(List<int> now, int count, int button, int to) { List<int> l = new List<int>(); for (int i = 0; i < count; i++) l.Add(now != null && i < now.Count ? now[i] : i + 1); l[button] = to < 0 ? button + 1 : to; return MouseWire.Safe(l) ? l : null; }
        void ButtonBox()
        {
            StackPanel list = new StackPanel(); TextBlock note = DeskWord(delegate { return deskNote; }), about = Small(Lang.T("Nada é gravado no mouse. Macros, teclas do teclado em botões e a edição dos perfis só existem na memória dele, por isso ficam de fora.")); about.LineHeight = 19; about.Margin = new Thickness(0, 11, 0, 11); Box(Lang.T("Botões do mouse"), note, list, about); FrameworkElement box = (FrameworkElement)board.Children[board.Children.Count - 1];
            rows.Add(delegate
            {
                int n = mouseNow.Buttons == null ? 0 : mouseNow.Buttons.Length; box.Visibility = If(HasMouse && n >= 2); if (n < 2) return; bool open = config.Mouse != null && config.Mouse.On; list.IsEnabled = open; list.Opacity = open ? 1 : .5; List<int> chosen = open ? config.Mouse.Buttons : null; string key = n + "|" + allButtons + "|" + (chosen == null ? "" : string.Join(",", chosen.ConvertAll<string>(delegate(int v) { return v.ToString(); }).ToArray())) + deskNote; if (key == buttonsFor) return; buttonsFor = key; list.Children.Clear();
                for (int i = 0; i < n && (allButtons || i < 5); i++)
                {
                    int b = i, now = chosen != null && b < chosen.Count ? chosen[b] : b + 1; ComboBox c = new ComboBox(); c.Width = 170; foreach (string d in duty) c.Items.Add(d); c.SelectedIndex = now == b + 1 ? 0 : Math.Max(0, Array.IndexOf(duties, now)); c.SelectionChanged += delegate { if (loading || c.SelectedIndex < 0) return; List<int> l = Rewired(config.Mouse.Buttons, n, b, duties[c.SelectedIndex]); if (l == null) { deskNote = Lang.T("Algum botão precisa continuar sendo o clique esquerdo, e outro o direito. Passe o clique para outro botão antes."); buttonsFor = null; Window.Dispatcher.BeginInvoke(new Action(DeskFill)); return; } bool plain = true; for (int k = 0; k < l.Count; k++) plain &= l[k] == k + 1; config.Mouse.Buttons = plain ? null : l; Window.Dispatcher.BeginInvoke(new Action(delegate { after(true); })); };
                    if (b > 0) list.Children.Add(Rule()); list.Children.Add(Line(Lang.T("Botão ") + (b + 1), b < 5 ? "!" + Lang.T("De fábrica: ") + Talk.Lower(duty[b + 1]) : null, c));
                }
                if (n > 5) { Button more = Chip(allButtons ? Lang.T("Mostrar menos") : Lang.T("Mostrar os outros ") + (n - 5), delegate { allButtons = !allButtons; DeskFill(); }); more.Margin = new Thickness(0, 6, 0, 10); more.HorizontalAlignment = HorizontalAlignment.Left; list.Children.Add(more); }
            });
        }

        // ---- the microphone
        void MicHead()
        {
            StackPanel all = new StackPanel(); TextBlock name = Big_("", 20, FontWeights.SemiBold), state = Small(""); name.TextWrapping = TextWrapping.Wrap; state.Margin = new Thickness(0, 3, 0, 0); state.LineHeight = 19; all.Children.Add(name); all.Children.Add(state); Action<double> set; Border bar = Bar_(out set); bar.Margin = new Thickness(0, 16, 0, 4); AutomationProperties.SetName(bar, Lang.T("Nível do microfone")); all.Children.Add(bar);
            Action<bool> was = after; after = delegate { }; FrameworkElement level = Line(Lang.T("Volume de entrada"), Lang.T("O mesmo do Windows, para qualquer programa."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, micLevel); }, delegate(int v) { micLevel = v; MicDo("level", delegate { SoundEnd e = micEnd; return e != null && e.SetLevel(v); }); })); CheckBox mute = Switch(Lang.T("Mudo no Windows"), Lang.T("Nenhum programa recebe som enquanto estiver ligado."), delegate { return micMuted; }, delegate(bool v) { micMuted = v; MicDo("mute", delegate { SoundEnd e = micEnd; return e != null && e.SetMuted(v); }); }); after = was; Border line = Rule(); all.Children.Add(level); all.Children.Add(line); all.Children.Add(mute); TextBlock note = DeskWord(delegate { return micNote; }); all.Children.Add(note); board.Children.Add(Card_(all));
            Action say = delegate { bool has = micName != null; state.Text = Tied(has ? micMuted ? Lang.T("Mudo no Windows.") : micPeak > .004 ? Lang.T("Chegando som agora.") : Lang.T("Sem som agora. O medidor só anda quando outro programa usa o microfone: o Box Box não liga ele para medir.") : micLooked ? Lang.T("Ligue um microfone na USB ou na entrada de áudio. Ele aparece aqui sozinho.") : Lang.T("Leva alguns segundos.")); }; Meter_ = delegate { set(Math.Sqrt(micPeak)); say(); }; // the square root spreads a normal voice over the bar
            rows.Add(delegate { bool has = micName != null; name.Text = has ? micName : micLooked ? Lang.T("Nenhum microfone ligado") : Lang.T("Procurando o microfone"); foreach (UIElement u in new UIElement[] { bar, level, line, mute }) u.Visibility = If(has); if (!has) micPeak = 0; Meter_(); });
        }
        void YetiBox()
        {
            Action<bool> was = after; after = delegate { }; Func<YetiState> y = delegate { return yetiNow ?? new YetiState(); }; int[] ids = { 2, 4, 3, 1 }; string[] about = { Lang.T("Pega a frente e corta o resto. Bom para uma pessoa só."), Lang.T("Pega a sala inteira."), Lang.T("Pega a frente e as costas. Bom para entrevista."), Lang.T("Separa esquerda e direita. Bom para instrumento.") };
            CheckBox mute = Switch(Lang.T("Mudo no aparelho"), Lang.T("O mesmo que apertar o botão da frente: a luz dele fica vermelha."), delegate { return y().Muted == 1; }, delegate(bool v) { if (yetiNow != null) yetiNow.Muted = v ? 1 : 0; MicDo("yeti-mute", delegate { return yeti != null && yeti.Mute(v); }); });
            FrameworkElement pattern = DeskLive(Lang.T("Padrão de captação"), delegate { int i = Array.IndexOf(ids, y().Pattern); return i < 0 ? null : about[i]; }, Segments(new string[] { Lang.T("Cardioide"), "Omni", Lang.T("Dois lados"), Lang.T("Estéreo") }, delegate { return Array.IndexOf(ids, y().Pattern); }, delegate(int v) { int p = ids[v]; if (yetiNow != null) yetiNow.Pattern = p; MicDo("yeti-pattern", delegate { return yeti != null && yeti.Pattern(p); }); DeskFill(); }));
            FrameworkElement gain = Line(Lang.T("Ganho"), Lang.T("Quanto o microfone aumenta a voz antes de mandar ao computador."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Gain); }, delegate(int v) { if (yetiNow != null) yetiNow.Gain = v; MicDo("yeti-gain", delegate { return yeti != null && yeti.Gain(v); }); })), phones = Line(Lang.T("Volume do fone"), Lang.T("Do fone ligado no próprio microfone."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Phones); }, delegate(int v) { if (yetiNow != null) yetiNow.Phones = v; MicDo("yeti-phones", delegate { return yeti != null && yeti.Phones(v); }); })), blend = Line(Lang.T("Ouvir a própria voz"), Lang.T("No fone do microfone: 0% é só a sua voz, 100% é só o computador."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Blend); }, delegate(int v) { if (yetiNow != null) yetiNow.Blend = v; MicDo("yeti-blend", delegate { return yeti != null && yeti.Blend(v); }); }));
            FrameworkElement plug = Line(Lang.T("Volume do fone"), Lang.T("Do fone ligado no próprio microfone."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, phoneLevel); }, delegate(int v) { phoneLevel = v; MicDo("phones", delegate { SoundEnd e = phoneEnd; return e != null && e.SetLevel(v); }); }));
            Button read = Act(Lang.T("Ler"), delegate { micReport = Lang.T("Lendo…"); DeskFill(); if (example) return; ThreadPool.QueueUserWorkItem(delegate { string s; lock (deskGate) s = yeti == null ? null : yeti.Report(); Window.Dispatcher.BeginInvoke(new Action(delegate { micReport = s ?? Lang.T("O microfone não respondeu."); if (s != null) try { Clipboard.SetText(s); } catch (COMException) { } DeskFill(); })); }); });
            FrameworkElement check = Line(Lang.T("Conferir o microfone"), Lang.T("Só lê: mostra o que ele respondeu e copia o texto. Não liga o microfone nem muda nada."), read); TextBlock said = DeskWord(delegate { return micReport; }); said.FontFamily = new System.Windows.Media.FontFamily("Consolas"); said.FontSize = 12.5; TextBlock missing = DeskWord(delegate { return yetiNow != null ? Lang.T("Valem na hora, como girar o botão do aparelho. A cor das luzes e os efeitos de voz do G HUB ficam de fora: os efeitos rodam dentro do G HUB, e a cor de uma das luzes é a que avisa que está mudo.") : Lang.T("Padrão de captação, ganho, fone e mudo do aparelho aparecem aqui quando um Blue Yeti X estiver ligado na USB."); });
            Box(Lang.T("Controles do Blue Yeti X"), mute, pattern, gain, phones, blend, plug, check, said, missing); after = was; rows.Add(delegate { YetiState s = y(); mute.Visibility = If(s.Muted >= 0); pattern.Visibility = If(s.Pattern > 0); gain.Visibility = If(s.Gain >= 0); phones.Visibility = If(s.Phones >= 0); blend.Visibility = If(s.Blend >= 0); plug.Visibility = If(s.Phones < 0 && phoneLevel >= 0); check.Visibility = If(yetiNow != null); });
        }

        /// Invented devices, only for the pictures and the tests. With nothing recorded, the page is shown with nothing plugged in.
        void SampleDesk()
        {
            Only(); micLooked = true; if (book.Games.Count == 0) { mouseNow = new MouseState { Where = "none" }; return; } MouseState s = new MouseState(); s.Where = "here"; s.Name = Lang.T("Mouse de exemplo sem fio"); s.Millivolts = 3824; s.Percent = MouseWire.Percent(3824); s.Power = 0; s.Dpi = 1600; s.Low = 100; s.High = 25600; s.Step = 50; s.Rate = 1; s.Rates = new int[] { 1, 2, 4, 8 }; s.Mode = 2; s.Held = true; s.Buttons = new int[] { 1, 2, 3, 4, 5, 6, 7, 8 }; mouseNow = s; if (config.Mouse != null && !config.Mouse.On) { config.Mouse.On = true; config.Mouse.Dpi = 1600; }
            micName = Lang.T("Microfone de exemplo"); micLevel = 82; micPeak = .22; yetiNow = new YetiState { Muted = 0, Gain = 46, Phones = 60, Blend = 35, Pattern = 2 };
        }
    }
}
