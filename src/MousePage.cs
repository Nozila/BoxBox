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
        readonly List<Action> deskShow = new List<Action>(); readonly DispatcherTimer deskTimer = new DispatcherTimer(); readonly object deskGate = new object(); readonly Dictionary<string, Action> deskWish = new Dictionary<string, Action>(); MiceBoard deskBoard; MouseState mouseNow = new MouseState(); string mouseSeen, buttonsFor, deskNote, micNote, micReport; bool allButtons, peakBusy, micLooked; string micLost; volatile bool deepBusy; int deskTick; DateTime micHeld;
        YetiMic yeti; YetiState yetiNow; SoundEnd micEnd, phoneEnd; string micName; int micLevel = -1, phoneLevel = -1; bool micMuted; double micPeak;

        void Desk_()
        {
            screensNow = example ? new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("AAA0001", Lang.T("Tela ") + 1 + Lang.T(", a principal") + ", 2560 × 1440"), new KeyValuePair<string, string>("BBB0002", Lang.T("Tela ") + 2 + ", 1920 × 1080") } : Nearby.All(); if (example) { SampleDesk(); DeskFill(); return; } if (config.Has("pc") && !deskTimer.IsEnabled) { deskTick = 0; deskTimer.Start(); } DeskFill();
        }
        List<KeyValuePair<string, string>> screensNow = new List<KeyValuePair<string, string>>();
        void DeskFill() { Leaf(); bool was = loading; loading = true; try { foreach (Action a in deskShow) a(); } finally { loading = was; } }
        /// Every 120 ms for the meter, and much less often for what costs a question to a device.
        void DeskTick()
        {
            if (page != "desk") { deskTimer.Stop(); if (taper != null) EndTape(false); mouseSeen = null; Behind_(delegate { lock (deskGate) { YetiMic y = yeti; yeti = null; micEnd = phoneEnd = null; if (y != null) y.Close(); } }, delegate { }); return; } if (Window.WindowState == WindowState.Minimized) return; int n = deskTick++;
            if (n % (device == "mouse" ? 2 : 6) == 0) // quick enough to light the row of the button that is pressed
            {
                MouseState s; try { if (deskBoard == null) deskBoard = new MiceBoard("BoxBox", false); deskBoard.Look(); s = deskBoard.Read(); } catch (FileNotFoundException) { s = new MouseState { Where = "off" }; } catch (WaitHandleCannotBeOpenedException) { s = new MouseState { Where = "off" }; } catch (UnauthorizedAccessException) { s = new MouseState { Where = "off" }; } catch (Exception) { deskBoard = null; s = new MouseState { Where = "bad" }; }
                string now = Store.Steady(s); if (now != mouseSeen || !mouseOpen || ordered != DateTime.MinValue && (DateTime.UtcNow - ordered).TotalSeconds > 2) { mouseOpen = true; if ((DateTime.UtcNow - ordered).TotalSeconds > 2) ordered = DateTime.MinValue; mouseSeen = now; mouseNow = s; DeskFill(); }
            }
            if (n % 20 == 0 && !deepBusy) { deepBusy = true; bool seek = n % 60 == 0; ThreadPool.QueueUserWorkItem(delegate { try { Deep(seek); } catch (Exception x) { string why = Broke_(x); Window.Dispatcher.BeginInvoke(new Action(delegate { micLooked = true; micLost = why; micName = null; yetiNow = null; micLevel = phoneLevel = -1; if (page == "desk") DeskFill(); })); lock (deskGate) { yeti = null; micEnd = phoneEnd = null; } } finally { deepBusy = false; } }); }
            SoundEnd e = micEnd; if (!peakBusy && e != null) { peakBusy = true; ThreadPool.QueueUserWorkItem(delegate { double v; try { v = e.Peak; } catch (Exception) { v = 0; } Window.Dispatcher.BeginInvoke(new Action(delegate { peakBusy = false; micPeak = Math.Max(v, micPeak * .72); Meter_(); })); }); }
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
            Window.Dispatcher.BeginInvoke(new Action(delegate { micLooked = true; micLost = null; if (began < micHeld) return; /* read before the last change arrived */ micName = name; micLevel = level; micMuted = muted; phoneLevel = phones; yetiNow = y; if (page == "desk") DeskFill(); }));
        }
        /// A change asked by the person. While a slider is being dragged only its last value goes; what fails is said.
        void MicDo(string what, Func<bool> change)
        {
            micHeld = DateTime.UtcNow.AddSeconds(1.2); if (example) return; Action go = delegate { bool ok; try { ok = change(); } catch (Exception) { ok = false; } Window.Dispatcher.BeginInvoke(new Action(delegate { micHeld = DateTime.UtcNow.AddSeconds(.2); micNote = ok ? null : Lang.T("O microfone não confirmou a mudança. O valor volta ao que ele disser."); DeskFill(); })); };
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
        static string Hz_(int ms) { return ms <= 0 ? "–" : MouseWire.Hertz(ms) + " Hz"; }

        void WireDesk()
        {
            deskTimer.Interval = TimeSpan.FromMilliseconds(120); deskTimer.Tick += delegate { DeskTick(); }; Pair_(null); rows = deskShow; first = true; after = delegate(bool all) { deskNote = null; Changed(false); DeskFill(); }; board = Get<StackPanel>("MouseLeft"); MouseHead(); MotionBox(); LightBox(); PowerBox(); board = Get<StackPanel>("MouseRight"); first = true; ButtonBox(); MacroBox(); MemoryBox(); HubBox(); OthersBox(); ScopeBar(Get<StackPanel>("MouseTop")); MicHead(); board = Get<StackPanel>("MicLeft"); first = true; YetiBox(); WireScene(); StackPanel l_ = Get<StackPanel>("MouseLeft"), r_ = Get<StackPanel>("MouseRight"); Get<Grid>("DeskMouse").SizeChanged += delegate { Flush_(l_, r_, 60); };
        }

        // ---- the mouse
        /// What there is to say when there is no reading: a title and what to do about it.
        internal static string[] MouseBlank(MouseState s)
        {
            switch (s.Where)
            {
                case "hub": return new string[] { Lang.T("O Logitech G HUB está aberto"), Lang.T("É ele que manda no mouse agora. Feche o G HUB, também perto do relógio, e o Box Box assume.") };
                case "none": return new string[] { Lang.T("Nenhum mouse da Logitech encontrado"), Lang.T("Ligue o receptor ou o cabo na USB. Por Bluetooth, só aparecem os que falam a língua da marca por ele.") };
                case "asleep": return new string[] { Lang.T("O mouse está dormindo ou desligado"), Lang.T("O receptor respondeu, o mouse não. Mexa nele ou confira a chave embaixo.") };
                case "off": return new string[] { Lang.T("O Box Box perto do relógio não respondeu"), Lang.T("É ele que conversa com o mouse. Feche o Box Box por lá e abra de novo.") };
                case "shut": return new string[] { Lang.T("O Windows não deixou falar com o receptor"), Lang.T("Ele está ligado, mas não abriu para mim. Tento de novo sozinho. Se continuar, tire e ponha o receptor na USB.") };
                case "bad": return new string[] { Lang.T("Não consegui ler o mouse"), Lang.T("A leitura parou com um erro. Tento de novo sozinho em alguns segundos.") };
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
            string blankFor = null; StackPanel all = new StackPanel(), blank = new StackPanel(), here = new StackPanel(); TextBlock title = Big_("", 20, FontWeights.SemiBold), text = Small(""); title.TextWrapping = TextWrapping.Wrap; text.Margin = new Thickness(0, 4, 0, 0); text.LineHeight = 19; blank.Children.Add(title); blank.Children.Add(text); all.Children.Add(blank); all.Children.Add(here);
            DockPanel top = new DockPanel(); StackPanel power = new StackPanel(), names = new StackPanel(); power.Margin = new Thickness(20, 0, 0, 0); TextBlock big = Big_("", 34, FontWeights.SemiBold), small = Small(""), name = Big_("", 18, FontWeights.SemiBold), state = Small(""); big.HorizontalAlignment = small.HorizontalAlignment = HorizontalAlignment.Right; big.LineHeight = 40; name.TextWrapping = TextWrapping.Wrap; name.Margin = new Thickness(0, 8, 0, 0); state.Margin = new Thickness(0, 3, 0, 0); state.LineHeight = 19; power.Children.Add(big); power.Children.Add(small); names.Children.Add(name); names.Children.Add(state); DockPanel.SetDock(power, Dock.Right); top.Children.Add(power); top.Children.Add(names); here.Children.Add(top);
            Action<double> set; Border bar = Bar_(out set); bar.Margin = new Thickness(0, 12, 0, 10); here.Children.Add(bar); Get<StackPanel>("MouseInfo").Children.Add(all);
            rows.Add(delegate
            {
                MouseState s = mouseNow; bool has = HasMouse; blank.Visibility = If(!has); here.Visibility = If(has); if (!has) { if (blankFor == s.Where) return; blankFor = s.Where; string[] w = MouseBlank(s); title.Text = w[0]; text.Text = Tied(w[1]); Glide.Clear(blank); if (s.Where == "off" || s.Where == "bad" || s.Where == "shut") blank.Children.Add(Failed_(w[0], w[1])); else if (s.Where == "none") blank.Children.Add(BareDesk_()); else { blank.Children.Add(title); blank.Children.Add(text); } return; } string[] c = MouseCharge(s); big.Text = c[0]; big.FontSize = c[0].Length > 6 ? 22 : 34; small.Text = c[1] + (s.Hours >= 0 ? Lang.T(". Dura mais ") + (s.Hours >= 1 ? "≈ " + Math.Round(s.Hours) + Lang.T(" h de uso") : Lang.T("menos de 1 h de uso")) : ""); name.Text = s.Name; bool sleeps = s.Where == "asleep"; state.Text = Tied(sleeps ? Lang.T("Dormindo ou desligado. Estes são os últimos valores lidos.") : s.Held ? Lang.T("Seguindo as suas escolhas.") : s.Mode == 2 ? Lang.T("Outro programa manda nele agora.") : Lang.T("Só acompanhando, sem mudar nada.")); here.Opacity = 1; bar.Visibility = If(s.Percent >= 0 || s.Power == 2); set(s.Power == 2 ? 1 : s.Percent / 100.0);
            });
        }
        static readonly string[] duty = { Lang.T("De fábrica"), Lang.T("Clique esquerdo"), Lang.T("Clique direito"), Lang.T("Clique do meio"), Lang.T("Voltar"), Lang.T("Avançar"), Lang.T("Nada") };
        /// The choices with one button changed; null when that would leave the mouse without one of the two clicks.
        internal static List<int> Rewired(List<int> now, int count, int button, int to) { List<int> l = new List<int>(); for (int i = 0; i < count; i++) l.Add(now != null && i < now.Count ? now[i] : i + 1); l[button] = to < 0 ? button + 1 : to; return MouseWire.Safe(l) ? l : null; }

        // ---- the microphone
        void MicHead()
        {
            StackPanel all = new StackPanel(), broke = new StackPanel(); all.Children.Add(broke); string brokeFor = null; TextBlock name = Big_("", 20, FontWeights.SemiBold), state = Small(""); name.TextWrapping = TextWrapping.Wrap; state.Margin = new Thickness(0, 3, 0, 0); state.LineHeight = 19; all.Children.Add(name); all.Children.Add(state); Voice_ voice = new Voice_(); voice.Height = 54; voice.Margin = new Thickness(0, 10, 0, 6); AutomationProperties.SetName(voice, Lang.T("Som que chegou nos últimos segundos")); if (example) voice.Sample(); all.Children.Add(voice);
            Action<bool> was = after; after = delegate { }; FrameworkElement level = Line(Lang.T("Volume de entrada"), Lang.T("O mesmo do Windows, para qualquer programa."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, micLevel); }, delegate(int v) { micLevel = v; MicDo("level", delegate { SoundEnd e = micEnd; return e != null && e.SetLevel(v); }); })); CheckBox mute = Switch(Lang.T("Mudo"), Lang.T("Nenhum programa recebe som enquanto estiver ligado."), delegate { return micMuted || yetiNow != null && yetiNow.Muted == 1; }, delegate(bool v) { HushMic_(); }), follow = Follow_(delegate { return Blue.Called; }, true); after = was; Border line = Rule(); all.Children.Add(level); all.Children.Add(line); all.Children.Add(mute); TextBlock note = DeskWord(delegate { return micNote; }); all.Children.Add(note); all.Children.Add(follow); Get<StackPanel>("MicInfo").Children.Add(all);
            Action say = delegate { bool has = micName != null; state.Text = Tied(has ? micMuted || yetiNow != null && yetiNow.Muted == 1 ? Lang.T("Mudo. Ninguém ouve você.") : micPeak > .004 ? Lang.T("Chegando som agora.") : Lang.T("Sem som agora. O medidor só anda quando outro programa usa o microfone: o Box Box não liga ele para medir.") : micLooked ? Lang.T("Ligue um microfone na USB ou na entrada de áudio. Ele aparece aqui sozinho.") : Lang.T("Leva alguns segundos.")); voice.Visibility = If(has); if (!example) voice.Add(has && !(micMuted || yetiNow != null && yetiNow.Muted == 1) ? Math.Sqrt(micPeak) : 0); }; Meter_ = say;
            rows.Add(delegate { bool has = micName != null; name.Text = has ? micName : micLooked ? Lang.T("Nenhum microfone ligado") : Lang.T("Procurando o microfone"); string lost = has ? null : micLost; if (lost != brokeFor) { brokeFor = lost; Glide.Clear(broke); if (lost != null) broke.Children.Add(Failed_(Lang.T("Não consegui ler o microfone"), lost + Lang.T(" Tento de novo sozinho em alguns segundos."))); } name.Visibility = state.Visibility = If(lost == null); foreach (UIElement u in new UIElement[] { level, line, mute }) u.Visibility = If(has); follow.Visibility = If(has && config.Has("keys") && yetiNow != null && yetiNow.Lights); if (!has) micPeak = 0; Meter_(); });
        }
        void YetiBox()
        {
            Action<bool> was = after; after = delegate { }; Func<YetiState> y = delegate { return yetiNow ?? new YetiState(); }; int[] ids = { 2, 4, 3, 1 }; string[] about = { Lang.T("Pega a frente e corta o resto. Bom para uma pessoa só."), Lang.T("Pega a sala inteira."), Lang.T("Pega a frente e as costas. Bom para entrevista."), Lang.T("Separa esquerda e direita. Bom para instrumento.") };
            FrameworkElement pattern = Hearing_(about, delegate { return Array.IndexOf(ids, y().Pattern); }, delegate(int v) { int p = ids[v]; if (yetiNow != null) yetiNow.Pattern = p; MicDo("yeti-pattern", delegate { return yeti != null && yeti.Pattern(p); }); DeskFill(); });
            FrameworkElement gain = Line(Lang.T("Ganho"), Lang.T("Quanto o microfone aumenta a voz antes de mandar ao computador."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Gain); }, delegate(int v) { if (yetiNow != null) yetiNow.Gain = v; MicDo("yeti-gain", delegate { return yeti != null && yeti.Gain(v); }); })), phones = Line(Lang.T("Volume do fone"), Lang.T("Do fone ligado no próprio microfone."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Phones); }, delegate(int v) { if (yetiNow != null) yetiNow.Phones = v; MicDo("yeti-phones", delegate { return yeti != null && yeti.Phones(v); }); })), blend = Line(Lang.T("Ouvir a própria voz"), Lang.T("No fone do microfone: 0% é só a sua voz, 100% é só o computador."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Blend); }, delegate(int v) { if (yetiNow != null) yetiNow.Blend = v; MicDo("yeti-blend", delegate { return yeti != null && yeti.Blend(v); }); }));
            FrameworkElement plug = Line(Lang.T("Volume do fone"), Lang.T("Do fone ligado no próprio microfone."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, phoneLevel); }, delegate(int v) { phoneLevel = v; MicDo("phones", delegate { SoundEnd e = phoneEnd; return e != null && e.SetLevel(v); }); }));
            Button read = Act(Lang.T("Ler"), delegate { micReport = Lang.T("Lendo…"); DeskFill(); if (example) return; ThreadPool.QueueUserWorkItem(delegate { string s; try { lock (deskGate) s = yeti == null ? null : yeti.Report(); } catch (Exception) { s = null; } Window.Dispatcher.BeginInvoke(new Action(delegate { micReport = s ?? Lang.T("O microfone não respondeu."); if (s != null) Copy_(s); DeskFill(); })); }); });
            FrameworkElement check = Line(Lang.T("Conferir o microfone"), Lang.T("Só lê: mostra o que ele respondeu e copia o texto. Não liga o microfone nem muda nada."), read); TextBlock said = DeskWord(delegate { return micReport; }); said.FontFamily = new System.Windows.Media.FontFamily("Consolas"); said.FontSize = 13; TextBlock valid = Small(""); valid.TextWrapping = TextWrapping.Wrap; valid.LineHeight = 19; valid.Margin = new Thickness(0, 12, 0, 11); Fold_(valid, Lang.T("Valem na hora, como girar o botão do aparelho. Os efeitos de voz ficam de fora: para outro programa ouvir a voz mudada, o Windows precisa de um microfone virtual, que é um driver, e o Box Box não instala nenhum.")); TextBlock missing = DeskWord(delegate { return yetiNow != null ? null : Lang.T("Padrão de captação, ganho, fone e mudo do aparelho aparecem aqui quando um Blue Yeti X estiver ligado na USB."); });
            string painted = null; FrameworkElement lamp = Line(Lang.T("Cor das luzes"), Lang.T("Em teste, com um só projeto aberto como fonte. Só muda se você escolher, e volta ao que era ao tirar o cabo da USB. Para seguir os outros aparelhos, use Mesma cor em tudo."), Paints_(Lang.T("Cor das luzes"), delegate { return painted; }, delegate(string c) { painted = c; Rgb v; if (Rgb.TryHex(c, out v)) MicDo("yeti-light", delegate { return yeti != null && yeti.Light(v); }); DeskFill(); }));
            StackPanel hears = new StackPanel(); TextBlock whence = Label_(Lang.T("De onde vem o som"), 14); whence.Margin = new Thickness(0, 12, 0, 4); hears.Children.Add(Rule()); hears.Children.Add(whence); hears.Children.Add(pattern); Get<StackPanel>("MicInfo").Children.Add(hears); Box(Lang.T("A sua voz"), gain, blend, valid); Border heard = boxed; board = Get<StackPanel>("MicRight"); first = true; Box(Lang.T("Fone e aparelho"), phones, plug, lamp, check, said, missing); Border side = boxed; foreach (Border c in new Border[] { heard, side }) { FrameworkElement in_ = (FrameworkElement)c.Child; in_.VerticalAlignment = VerticalAlignment.Top; in_.SizeChanged += delegate { Flush_(Get<StackPanel>("MicLeft"), Get<StackPanel>("MicRight"), 120); }; } after = was; rows.Add(delegate { YetiState s = y(); hears.Visibility = If(s.Pattern > 0 && micName != null); heard.Visibility = If(s.Blend >= 0 || s.Gain >= 0); Grid.SetColumn(Get<StackPanel>("MicRight"), heard.Visibility == Visibility.Visible ? 2 : 0); Grid.SetColumnSpan(Get<StackPanel>("MicRight"), heard.Visibility == Visibility.Visible ? 1 : 3); pattern.Visibility = If(s.Pattern > 0); gain.Visibility = If(s.Gain >= 0); phones.Visibility = If(s.Phones >= 0); blend.Visibility = If(s.Blend >= 0); plug.Visibility = If(s.Phones < 0 && phoneLevel >= 0); check.Visibility = If(yetiNow != null); lamp.Visibility = If(s.Lights && !(config.Match && config.On && config.Has("keys") && Taste_(Blue.Called, true).On)); });
        }

        internal string deskShot; // which moment of the page of the mouse a picture shows
        /// Invented devices, only for the pictures and the tests. With nothing recorded, the page is shown with nothing plugged in.
        void SampleDesk()
        {
            Only(); if (deskShot != null || device == "mic") config.Match = true; if (device == "mic") config.Lamps[Blue.Called] = new LampTaste { On = true }; micLooked = true; if (staged_ == "lendo" || staged_ == "falha") { micName = null; micLooked = Fails_; micLost = Fails_ ? Ui.Broke_(new System.Runtime.InteropServices.COMException()) : null; mouseNow = new MouseState { Where = Fails_ ? "bad" : "" }; return; } if (deskShot == "off") config.On = false; if (book.Games.Count == 0 || deskShot == "none") { micName = null; mouseNow = new MouseState { Where = "none" }; return; } MouseState s = new MouseState(); s.Where = "here"; s.Name = Lang.T("Mouse de exemplo sem fio"); s.Millivolts = 3824; s.Percent = MouseWire.Percent(3824); s.Power = 0; s.Dpi = 1600; s.Low = 100; s.High = 25600; s.Step = 50; s.Rate = 1; s.Rates = new int[] { 1, 2, 4, 8 }; s.Mode = 2; s.Held = true; s.Buttons = new int[] { 1, 2, 3, 0, 0, 0, 7, 8 }; s.Ids = new int[] { 1, 2, 3, 4, 5, 6, 7, 8 }; s.Down = new int[] { 5 }; s.Lights = new string[] { "fixed", "breath", "cycle" }; s.Memory = true; s.Others = new Gear[] { new Gear { Name = Lang.T("Teclado de exemplo sem fio"), Kind = 0, Percent = 64, Power = 0, Lights = new string[] { "fixed" } } }; if (deskShot == "asleep") { s.Where = "asleep"; s.Down = new int[0]; } mouseNow = s;
            if (config.Mouse != null && !config.Mouse.On)
            {
                MouseSetup m = config.Mouse; m.On = true; m.Dpi = 1600; m.Levels = new List<int> { 400, 800, 1600, 3200 }; m.Aim = 400; string jump = Lang.T("Pulo com giro"); m.Duties["4"] = new Duty { Kind = "key", Key = 0x243 }; m.Duties["5"] = new Duty { Kind = "macro", Text = jump, Mode = 1 }; m.Duties["6"] = new Duty { Kind = "next" }; m.Duties["7"] = new Duty { Kind = "aim" }; m.Light.Mode = "breath"; m.Repair();
                desk = new DeskBook(); desk.Sheets.Add(m.For("Lua Torta", "lua.exe")); desk.Macros.Add(new Tape { Name = jump, Key = "mesa", Beats = new List<Beat> { new Beat(0, Beat.Down, 0x39, 0), new Beat(60, Beat.Up, 0x39, 0), new Beat(180, Beat.Down, 0x12, 0), new Beat(240, Beat.Up, 0x12, 0), new Beat(400, Beat.Press, 0, 0), new Beat(450, Beat.Loose, 0, 0) } });
                if (deskShot == "edit") { wiring = 5; dutyKind = "macro"; draft = m.Duties["5"]; } if (deskShot == "macro") { sketch = desk.Macros[0]; sketchOld = jump; } if (deskShot == "lua") scope = "lua.exe";
            }
            micName = Lang.T("Microfone de exemplo"); micLevel = 82; micPeak = .22; yetiNow = new YetiState { Lights = true, Muted = 0, Gain = 46, Phones = 60, Blend = 35, Pattern = 2 };
        }
    }
}
