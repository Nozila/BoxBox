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
        readonly Polls polls = new Polls(); YetiMic yeti; YetiState yetiNow; SoundEnd micEnd, phoneEnd; string micName; int micLevel = -1, phoneLevel = -1; bool micMuted; double micPeak;

        void Desk_()
        {
            screensNow = example ? new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("AAA0001", Lang.T("Tela ") + 1 + Lang.T(", a principal") + ", 2560 × 1440"), new KeyValuePair<string, string>("BBB0002", Lang.T("Tela ") + 2 + ", 1920 × 1080") } : Nearby.All(); if (example) { SampleDesk(); DeskFill(); return; } if (config.Has("pc") && !deskTimer.IsEnabled) { deskTick = 0; deskTimer.Start(); } DeskFill();
        }
        List<KeyValuePair<string, string>> screensNow = new List<KeyValuePair<string, string>>();
        void DeskFill() { Leaf(); bool was = loading; loading = true; try { foreach (Action a in deskShow) a(); } finally { loading = was; } }
        /// Every 120 ms for the meter, and much less often for what costs a question to a device.
        void DeskTick()
        {
            polls.Look(page == "desk" && device == "mouse" && Window.IsActive && Window.WindowState != WindowState.Minimized); if (page != "desk") { deskTimer.Stop(); micTesting = false; if (taper != null) EndTape(false); mouseSeen = null; Behind_(delegate { lock (deskGate) { YetiMic y = yeti; yeti = null; if (micOpen != null) { micOpen.Rest(); micOpen = null; } micEnd = phoneEnd = null; if (y != null) y.Close(); } }, delegate { }); return; } if (micTesting) MicWatch_(); if (Window.WindowState == WindowState.Minimized) return; int n = deskTick++;
            if (n % (device == "mouse" ? 2 : 6) == 0) // quick enough to light the row of the button that is pressed
            {
                MouseState s; try { if (deskBoard == null) deskBoard = new MiceBoard("BoxBox", false); deskBoard.Look(); s = deskBoard.Read(); } catch (FileNotFoundException) { s = new MouseState { Where = "off" }; } catch (WaitHandleCannotBeOpenedException) { s = new MouseState { Where = "off" }; } catch (UnauthorizedAccessException) { s = new MouseState { Where = "off" }; } catch (Exception) { deskBoard = null; s = new MouseState { Where = "bad" }; }
                string now = Store.Steady(s); if (now != mouseSeen || !mouseOpen || ordered != DateTime.MinValue && (DateTime.UtcNow - ordered).TotalSeconds > 2) { mouseOpen = true; if ((DateTime.UtcNow - ordered).TotalSeconds > 2) ordered = DateTime.MinValue; mouseSeen = now; mouseNow = s; DeskFill(); }
            }
            if (n % 20 == 0 && !deepBusy) { deepBusy = true; bool seek = n % 60 == 0; ThreadPool.QueueUserWorkItem(delegate { try { Deep(seek); } catch (Exception x) { string why = Broke_(x); Window.Dispatcher.BeginInvoke(new Action(delegate { micLooked = true; micLost = why; micName = null; yetiNow = null; micLevel = phoneLevel = -1; if (page == "desk") DeskFill(); })); lock (deskGate) { yeti = null; if (micOpen != null) { micOpen.Rest(); micOpen = null; } micEnd = phoneEnd = null; } } finally { deepBusy = false; } }); }
            SoundEnd e = micEnd; if (!peakBusy && e != null) { peakBusy = true; ThreadPool.QueueUserWorkItem(delegate { double v; try { v = e.Peak; } catch (Exception) { v = 0; } Window.Dispatcher.BeginInvoke(new Action(delegate { peakBusy = false; micPeak = Math.Max(v, micPeak * .72); Meter_(); })); }); }
        }
        /// Asks Windows and the microphone where everything is. Away from the window: each answer can take a while.
        void Deep(bool seek)
        {
            YetiState y; int level = -1, phones = -1; bool muted = false; string name = null; DateTime began = DateTime.UtcNow; lock (deskGate)
            {
                if (page != "desk") return; // left while this waited for its turn: nothing is opened again
                if (micOpen == null && seek || micEnd == null || micEnd.Level < 0) { if (micOpen != null) { micOpen.Rest(); micOpen = null; } micEnd = SoundEnd.Find(true); phoneEnd = SoundEnd.Find(false); } if (yeti == null && seek) yeti = YetiMic.Find(); y = yeti == null ? null : yeti.Read(); if (y != null && y.Muted < 0 && y.Gain < 0 && y.Phones < 0 && y.Pattern < 0) { yeti.Close(); yeti = null; y = null; }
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
            string blankFor = null; StackPanel blank = new StackPanel(); blank.MinWidth = 330; TextBlock title = Big_("", 20, FontWeights.SemiBold), text = Small(""); title.TextWrapping = TextWrapping.Wrap; text.Margin = new Thickness(0, 4, 0, 0); text.LineHeight = 19; blank.Children.Add(title); blank.Children.Add(text);
            Get<StackPanel>("MouseInfo").Children.Add(blank);
            DockPanel top = Get<DockPanel>("MouseNamed"); StackPanel names = new StackPanel(); TextBlock name = Big_("", 22, FontWeights.SemiBold), state = Small(""); name.TextTrimming = TextTrimming.CharacterEllipsis; state.Margin = new Thickness(0, 2, 0, 0); state.TextWrapping = TextWrapping.Wrap; names.Children.Add(name); names.Children.Add(state); top.Children.Add(names);
            TextBlock big = Big_("", 30, FontWeights.SemiBold), small = Small(""); small.TextWrapping = TextWrapping.Wrap; small.LineHeight = 19; Action<double> set; Border bar = Bar_(out set); bar.Margin = new Thickness(0, 10, 0, 9); StackPanel power = Get<StackPanel>("DialPower"); power.Children.Add(Brief_(Lang.T("Bateria"))); power.Children.Add(big); power.Children.Add(bar); power.Children.Add(small);
            rows.Add(delegate
            {
                MouseState s = mouseNow; bool has = HasMouse; blank.Visibility = Get<StackPanel>("MouseInfo").Visibility = If(!has); top.Visibility = If(has); if (!has) { if (blankFor == s.Where) return; blankFor = s.Where; string[] w = MouseBlank(s); title.Text = w[0]; text.Text = Tied(w[1]); Glide.Clear(blank); if (s.Where == "off" || s.Where == "bad" || s.Where == "shut") blank.Children.Add(Failed_(w[0], w[1])); else if (s.Where == "none") blank.Children.Add(BareDesk_()); else { blank.Children.Add(title); blank.Children.Add(text); } return; }
                string[] c = MouseCharge(s); big.Text = c[0]; big.FontSize = c[0].Length > 8 ? 22 : 30; small.Text = c[1] + (s.Hours >= 0 ? Lang.T(". Dura mais ") + (s.Hours >= 1 ? "≈ " + Math.Round(s.Hours) + Lang.T(" h de uso") : Lang.T("menos de 1 h de uso")) : ""); name.Text = s.Name; bool sleeps = s.Where == "asleep"; state.Text = Tied(sleeps ? Lang.T("Dormindo ou desligado. Estes são os últimos valores lidos.") : s.Held ? Lang.T("Seguindo as suas escolhas.") : s.Mode == 2 ? Lang.T("Outro programa manda nele agora.") : Lang.T("Só acompanhando, sem mudar nada.")); bar.Visibility = If(s.Percent >= 0 || s.Power == 2); set(s.Power == 2 ? 1 : s.Percent / 100.0); bool faint = Mice.Faint(s); if (faint) big.SetResourceReference(TextBlock.ForegroundProperty, "Bad"); else big.ClearValue(TextBlock.ForegroundProperty);
            });
        }
        static readonly string[] duty = { Lang.T("De fábrica"), Lang.T("Clique esquerdo"), Lang.T("Clique direito"), Lang.T("Clique do meio"), Lang.T("Voltar"), Lang.T("Avançar"), Lang.T("Nada") };
        /// The choices with one button changed; null when that would leave the mouse without one of the two clicks.
        internal static List<int> Rewired(List<int> now, int count, int button, int to) { List<int> l = new List<int>(); for (int i = 0; i < count; i++) l.Add(now != null && i < now.Count ? now[i] : i + 1); l[button] = to < 0 ? button + 1 : to; return MouseWire.Safe(l) ? l : null; }

        // ---- the microphone
        /// The microphone is turned on only by the button of the test, and goes off by itself: when the time is over, when the page or the window is left, when it is muted. Nothing that is said is kept or even read: only how loud it is.
        const int TestFor = 30; bool micTesting, micWaking; DateTime micUntil; double micTop; DateTime micTopAt; string micRefused;
        bool MicMute_ { get { return micMuted || yetiNow != null && yetiNow.Muted == 1; } }
        void MicTest_(bool on)
        {
            if (on == micTesting || micWaking) return; micRefused = null; micTop = 0; if (!on) { micTesting = false; if (!example) ThreadPool.QueueUserWorkItem(delegate { lock (deskGate) if (micOpen != null) { micOpen.Rest(); micOpen = null; } }); DeskFill(); return; }
            if (example) { micTesting = true; micUntil = DateTime.UtcNow.AddSeconds(TestFor); DeskFill(); return; } if (Mic.Denied) { micRefused = "denied"; DeskFill(); return; } micWaking = true; DeskFill();
            ThreadPool.QueueUserWorkItem(delegate { bool ok = false; lock (deskGate) { SoundEnd e = micEnd; if (e != null && page == "desk") { ok = e.Wake(); if (ok) micOpen = e; } } Window.Dispatcher.BeginInvoke(new Action(delegate { micWaking = false; micTesting = ok; micUntil = DateTime.UtcNow.AddSeconds(TestFor); if (!ok) micRefused = "busy"; if (ok && (page != "desk" || device != "mic")) MicTest_(false); DeskFill(); })); });
        }
        SoundEnd micOpen;
        /// Called at every step of the meter: whether the test still has a reason to go on.
        void MicWatch_() { if (micTesting && !example && (DateTime.UtcNow >= micUntil || device != "mic" || !Window.IsActive || MicMute_ || micName == null)) MicTest_(false); DateTime now = DateTime.UtcNow; if (micPeak >= micTop || (now - micTopAt).TotalSeconds > 3) { micTop = micPeak; micTopAt = now; } }
        void MicHead()
        {
            DockPanel top = Get<DockPanel>("MicNamed"); StackPanel names = new StackPanel(), broke = new StackPanel(), test = Get<StackPanel>("MicTest"), info = Get<StackPanel>("MicInfo"); string brokeFor = null; TextBlock name = Big_("", 22, FontWeights.SemiBold), state = Small(""); name.TextTrimming = TextTrimming.CharacterEllipsis; state.Margin = new Thickness(0, 2, 0, 0); state.TextWrapping = TextWrapping.Wrap; names.Children.Add(name); names.Children.Add(state);
            Action<bool> was = after; after = delegate { }; CheckBox mute = Switch(Lang.T("Mudo"), null, delegate { return MicMute_; }, delegate(bool v) { HushMic_(); }); mute.VerticalAlignment = VerticalAlignment.Center; mute.Margin = new Thickness(24, 0, 0, 0); mute.ToolTip = Lang.T("Nenhum programa recebe som enquanto estiver ligado."); DockPanel.SetDock(mute, Dock.Right); top.Children.Add(mute); top.Children.Add(names);
            /* the test */ TextBlock head = Brief_(Lang.T("Como a sua voz chega")), big = Big_("", 30, FontWeights.SemiBold), verdict = Small(""), quiet = Small(""); verdict.TextWrapping = quiet.TextWrapping = TextWrapping.Wrap; verdict.LineHeight = quiet.LineHeight = 19; Scale_ scale = new Scale_(); scale.Height = 40; scale.Margin = new Thickness(0, 10, 0, 2); Voice_ voice = new Voice_(); voice.Height = 44; voice.Margin = new Thickness(0, 6, 0, 8); AutomationProperties.SetName(voice, Lang.T("Som que chegou nos últimos segundos")); bool drawn = false; Button go = Strong_(Lang.T("Testar o microfone"), delegate { if (micRefused == "denied") Mic.Settings(); else MicTest_(!micTesting); }); go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 4, 0, 10); foreach (UIElement u in new UIElement[] { head, big, verdict, scale, voice, go, quiet }) test.Children.Add(u); AutomationProperties.SetLiveSetting(verdict, AutomationLiveSetting.Polite);
            FrameworkElement level = Line(Lang.T("Volume de entrada"), Lang.T("O mesmo do Windows, para qualquer programa."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, micLevel); }, delegate(int v) { micLevel = v; MicDo("level", delegate { SoundEnd e = micEnd; return e != null && e.SetLevel(v); }); })), gain = Line(Lang.T("Ganho"), Lang.T("Quanto o microfone aumenta a voz antes de mandar ao computador."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, (yetiNow ?? new YetiState()).Gain); }, delegate(int v) { if (yetiNow != null) yetiNow.Gain = v; MicDo("yeti-gain", delegate { return yeti != null && yeti.Gain(v); }); })); foreach (FrameworkElement f in new FrameworkElement[] { level, gain }) foreach (object o in LogicalTreeHelper.GetChildren(f)) { DockPanel p = o as DockPanel; if (p != null && p.Tag is Slider) micSlides.Add(p); } CheckBox follow = Follow_(delegate { return Blue.Called; }, true); after = was; Border line = Rule(), line2 = Rule(); TextBlock note = DeskWord(delegate { return micNote; }); foreach (UIElement u in new UIElement[] { broke, level, line, gain, note, line2, follow }) info.Children.Add(u);
            Action say = delegate
            {
                MicWatch_(); bool has = micName != null, hush = has && MicMute_, hears = has && !hush && (micTesting || micPeak > .004); double db = Decibel.Of(micTop); int how = Decibel.Judge(db);
                state.Text = Tied(!has ? micLooked ? Lang.T("Ligue um microfone na USB ou na entrada de áudio. Ele aparece aqui sozinho.") : Lang.T("Leva alguns segundos.") : hush ? Lang.T("Mudo. Ninguém ouve você.") : micTesting ? Lang.T("Ligado só para este teste.") : micPeak > .004 ? Lang.T("Outro programa está usando ele agora.") : Lang.T("Desligado. O Box Box só liga ele quando você toca em testar."));
                big.Text = hears && how > 0 ? Math.Round(db).ToString("0").Replace("-", "−") + " dB" : hush ? Lang.T("Mudo", "state") : hears ? Lang.T("Silêncio") : "–"; if (how == 3 && hears) big.SetResourceReference(TextBlock.ForegroundProperty, "Bad"); else big.ClearValue(TextBlock.ForegroundProperty);
                verdict.Text = Tied(micRefused == "denied" ? Lang.T("O Windows está com o microfone bloqueado para programas. É nas configurações dele que se libera.") : micRefused == "busy" ? Lang.T("O Windows não deixou ligar o microfone. Feche o programa que está usando ele e tente de novo.") : hush ? Lang.T("Tire do mudo para medir.") : !hears ? Lang.T("Toque em testar e fale como você fala no jogo.") : how == 0 ? Lang.T("Fale alguma coisa. Se nada mexer, suba o volume de entrada.") : how == 1 ? Lang.T("Baixo. Chegue mais perto ou suba o volume.") : how == 2 ? Lang.T("Bom. Dá para ouvir bem e sobra folga para falar mais alto.") : Lang.T("Alto demais. Abaixe o volume, senão a voz estoura.")); scale.Put(hears ? Decibel.Part(micPeak) : 0, hears && how > 0 ? Decibel.Part(micTop) : -1);
                int left = Math.Max(0, (int)Math.Ceiling((micUntil - DateTime.UtcNow).TotalSeconds)); go.Content = micRefused == "denied" ? Lang.T("Abrir no Windows") : micWaking ? Lang.T("Ligando…") : micTesting ? Lang.T("Parar o teste") + " · " + (example ? 24 : left) + " s" : Lang.T("Testar o microfone"); go.IsEnabled = has && !hush && !micWaking; string look = micTesting ? null : "Primary"; go.Style = look == null ? (Style)Window.Resources[typeof(Button)] : (Style)Window.Resources[look]; quiet.Text = Tied(Lang.T("Só mede a altura. Nada é gravado, e o teste para sozinho.")); if (example && hears && !drawn) { drawn = true; voice.Sample(); } if (!example) voice.Add(has && !hush ? Decibel.Part(micPeak) : 0);
            }; Meter_ = say;
            rows.Add(delegate { bool has = micName != null; name.Text = has ? micName : micLooked ? Lang.T("Nenhum microfone ligado") : Lang.T("Procurando o microfone"); string lost = has ? null : micLost ?? (micLooked ? "none" : "wait"); if (lost != brokeFor) { brokeFor = lost; Glide.Clear(broke); if (lost == "none") broke.Children.Add(BareMic_()); else if (lost == "wait") { broke.Children.Add(Large_(Lang.T("Procurando o microfone"), 20)); broke.Children.Add(Small(Lang.T("Leva alguns segundos."))); } else if (lost != null) broke.Children.Add(Failed_(Lang.T("Não consegui ler o microfone"), lost + Lang.T(" Tento de novo sozinho em alguns segundos."))); } MicWide_(StageRoom_()); top.Visibility = If(has); test.Visibility = mute.Visibility = level.Visibility = If(has); gain.Visibility = line.Visibility = If(has && yetiNow != null && yetiNow.Gain >= 0); follow.Visibility = line2.Visibility = If(has && config.Has("keys") && yetiNow != null && yetiNow.Lights); if (!has) micPeak = 0; Meter_(); });
        }
        /// No microphone at all: the two reasons it happens, and where each is put right.
        FrameworkElement BareMic_()
        {
            StackPanel s = new StackPanel(); TextBlock t = Large_(Lang.T("Nenhum microfone ligado"), 20); t.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); FrameworkElement plug = Line__(Glyph__("\uE720"), Lang.T("Na USB ou na entrada de áudio"), Lang.T("Ligue, e ele aparece aqui sozinho."), null), hidden = Line__(Glyph__("\uE713"), Lang.T("Ligado, mas não aparece"), Lang.T("Ele pode estar desativado no Windows."), Act(Lang.T("Ver no Windows"), delegate { Settings_("ms-settings:sound"); })); plug.Margin = new Thickness(0, 14, 0, 9); s.Children.Add(plug); s.Children.Add(Rule()); s.Children.Add(hidden); return s;
        }
        void YetiBox()
        {
            Action<bool> was = after; after = delegate { }; Func<YetiState> y = delegate { return yetiNow ?? new YetiState(); }; int[] ids = { 2, 4, 3, 1 }; string[] about = { Lang.T("Pega a frente e corta o resto. Bom para uma pessoa só."), Lang.T("Pega a sala inteira."), Lang.T("Pega a frente e as costas. Bom para entrevista."), Lang.T("Separa esquerda e direita. Bom para instrumento.") };
            FrameworkElement pattern = Hearing_(about, delegate { return Array.IndexOf(ids, y().Pattern); }, delegate(int v) { int p = ids[v]; if (yetiNow != null) yetiNow.Pattern = p; MicDo("yeti-pattern", delegate { return yeti != null && yeti.Pattern(p); }); DeskFill(); });
            FrameworkElement phones = Line(Lang.T("Volume do fone"), Lang.T("Do fone ligado no próprio microfone."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Phones); }, delegate(int v) { if (yetiNow != null) yetiNow.Phones = v; MicDo("yeti-phones", delegate { return yeti != null && yeti.Phones(v); }); })), blend = Line(Lang.T("Ouvir a própria voz"), Lang.T("No fone do microfone: 0% é só a sua voz, 100% é só o computador."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, y().Blend); }, delegate(int v) { if (yetiNow != null) yetiNow.Blend = v; MicDo("yeti-blend", delegate { return yeti != null && yeti.Blend(v); }); }));
            FrameworkElement plug = Line(Lang.T("Volume do fone"), Lang.T("Do fone ligado no próprio microfone."), Slide(0, 100, 1, "%", delegate { return Math.Max(0, phoneLevel); }, delegate(int v) { phoneLevel = v; MicDo("phones", delegate { SoundEnd e = phoneEnd; return e != null && e.SetLevel(v); }); }));
            Button read = Act(Lang.T("Ler"), delegate { micReport = Lang.T("Lendo…"); DeskFill(); if (example) return; ThreadPool.QueueUserWorkItem(delegate { string s; try { lock (deskGate) s = yeti == null ? null : yeti.Report(); } catch (Exception) { s = null; } Window.Dispatcher.BeginInvoke(new Action(delegate { micReport = s ?? Lang.T("O microfone não respondeu."); if (s != null) Copy_(s); DeskFill(); })); }); });
            FrameworkElement check = Line(Lang.T("Conferir o microfone"), Lang.T("Só lê: mostra o que ele respondeu e copia o texto. Não liga o microfone nem muda nada."), read); TextBlock said = DeskWord(delegate { return micReport; }); said.FontFamily = new System.Windows.Media.FontFamily("Consolas"); said.FontSize = 13; TextBlock valid = Small(""); valid.TextWrapping = TextWrapping.Wrap; valid.LineHeight = 19; valid.Margin = new Thickness(0, 12, 0, 11); Fold_(valid, Lang.T("Valem na hora, como girar o botão do aparelho. Os efeitos de voz ficam de fora: para outro programa ouvir a voz mudada, o Windows precisa de um microfone virtual, que é um driver, e o Box Box não instala nenhum.")); TextBlock missing = DeskWord(delegate { return yetiNow != null ? null : Lang.T("Padrão de captação, ganho, fone e mudo do aparelho aparecem aqui quando um Blue Yeti X estiver ligado na USB."); });
            string painted = null; FrameworkElement lamp = Line(Lang.T("Cor das luzes"), Lang.T("Em teste, com um só projeto aberto como fonte. Só muda se você escolher, e volta ao que era ao tirar o cabo da USB. Para seguir os outros aparelhos, use Mesma cor em tudo."), Paints_(Lang.T("Cor das luzes"), delegate { return painted; }, delegate(string c) { painted = c; Rgb v; if (Rgb.TryHex(c, out v)) MicDo("yeti-light", delegate { return yeti != null && yeti.Light(v); }); DeskFill(); }));
            StackPanel hears = new StackPanel(); TextBlock whence = Label_(Lang.T("De onde vem o som"), 14); whence.Margin = new Thickness(6, 0, 0, 6); hears.Children.Add(whence); hears.Children.Add(pattern); Get<StackPanel>("MicWays").Children.Add(hears); Box(Lang.T("A sua voz"), blend, valid); Border heard = boxed; board = Get<StackPanel>("MicRight"); first = true; Box(Lang.T("Fone e aparelho"), phones, plug, lamp, check, said, missing); Border side = boxed; foreach (Border c in new Border[] { heard, side }) { FrameworkElement in_ = (FrameworkElement)c.Child; in_.VerticalAlignment = VerticalAlignment.Top; in_.SizeChanged += delegate { Flush_(Get<StackPanel>("MicLeft"), Get<StackPanel>("MicRight"), 120); }; } after = was; rows.Add(delegate { YetiState s = y(); hears.Visibility = If(s.Pattern > 0 && micName != null); heard.Visibility = If(s.Blend >= 0); Grid.SetColumn(Get<StackPanel>("MicRight"), heard.Visibility == Visibility.Visible ? 2 : 0); Grid.SetColumnSpan(Get<StackPanel>("MicRight"), heard.Visibility == Visibility.Visible ? 1 : 3); pattern.Visibility = If(s.Pattern > 0); phones.Visibility = If(s.Phones >= 0); blend.Visibility = If(s.Blend >= 0); plug.Visibility = If(s.Phones < 0 && phoneLevel >= 0); check.Visibility = If(yetiNow != null); lamp.Visibility = If(s.Lights && !(config.Match && config.On && config.Has("keys") && Taste_(Blue.Called, true).On)); });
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
            micName = Lang.T("Microfone de exemplo"); micLevel = 82; micPeak = .22; yetiNow = new YetiState { Lights = true, Muted = 0, Gain = 46, Phones = 60, Blend = 35, Pattern = 2 }; if (deskShot != "teste") { micPeak = 0; } else { micTesting = true; micUntil = DateTime.UtcNow.AddSeconds(TestFor); }
        }
    }
}
