using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BoxBox
{
    /// The window: the desk seen from above. The keyboard, the mouse and the microphone are drawn with what they are doing now, and the one that is
    /// pressed shows its settings under the drawing.
    sealed partial class Ui
    {
        string device; int overPart = -1, tier; /* 1: the second layer of the buttons is being changed */ string openLamp, lampsFor; Border wired; Color plainText; Keybed boardBig, boardSmall; Mouse3 mouseBig, mouseSmall; Mic3 micBig, micSmall; readonly bool[] pressed_ = new bool[5]; /* what this window sees being pressed, for a mouse that does not tell */
        bool HasBoard { get { return config.Has("keys") && !plainBoard; } }
        /// The mouse takes the colour of the others now, instead of its own.
        bool Shared { get { return config.Has("keys") && config.Match && config.On && Taste_(mouseNow.Name ?? "", false).On; } }
        LampTaste Taste_(string name, bool shy) { LampTaste t; return config.Lamps != null && config.Lamps.TryGetValue(name, out t) && t != null ? t : new LampTaste { On = !shy }; }
        RadioButton[] Spots { get { return new RadioButton[] { Get<RadioButton>("SpotKeys"), Get<RadioButton>("SpotMouse"), Get<RadioButton>("SpotMic") }; } }

        static Path Drawn(string line, Brush fill, Brush stroke, double thick) { Path p = new Path(); p.Data = Geometry.Parse(line); p.Fill = fill; p.Stroke = stroke; p.StrokeThickness = thick; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; return p; }
        // The parts that can be pressed, in this order: left, right, wheel, forward and back.
        static readonly int[] partIds = { 1, 2, 3, 5, 4 }, partNames = { 0, 0, 0x52, 0x56, 0x53 };
        /// Which button of this mouse a part of the drawing is; 0 when it has none that can change.
        internal static int PartId(int part, int[] ids) { int n = ids != null && ids.Length > 0 && ids[0] >= 0x50 ? partNames[part] : partIds[part]; return n != 0 && ids != null && Array.IndexOf(ids, n) >= 0 ? n : 0; }
        int[] Ids_ { get { int[] l = mouseNow.Ids; if (l != null && l.Length > 0) return l; l = new int[mouseNow.Buttons == null ? 0 : mouseNow.Buttons.Length]; for (int i = 0; i < l.Length; i++) l[i] = i + 1; return l; } }
        /// The drawing answers to the hand: the part under the pointer lights a little, the one that is pressed sinks, on this mouse or on the page, and the one being changed is yellow.
        void PaintParts()
        {
            int[] ids = Ids_; Color yellow = Face.Of(Palette.Get(config.Palette).For(true).Accent); mouseBig.Accent(yellow); int open = -1; for (int i = 0; i < partIds.Length; i++) { int id = HasMouse ? PartId(i, ids) : 0; mouseBig.Down(i, (pressed_[i] || id != 0 && mouseNow.Down != null && Array.IndexOf(mouseNow.Down, id) >= 0)); if (id != 0 && id == wiring) open = i; } mouseBig.Open(open); int at = overPart < 0 || !HasMouse ? 0 : PartId(overPart, ids); mouseBig.Over(at == 0 ? -1 : overPart); mouseBig.ToolTip = at == 0 ? null : ButtonName(at) + ": " + DutyOf(Choices, at); mouseBig.Cursor = at == 0 ? null : System.Windows.Input.Cursors.Hand;
        }
        void WireSolids_()
        {
            Keybed.Lights = delegate { Rgb[] l = example && config.On ? Still_(Info, Current) : link.ReadColors(); return Array.ConvertAll<Rgb, Color>(l, ToColor); }; Keybed.On = delegate { return config.On; }; Func<Keybed> board_ = delegate { return example ? new Keybed(Board_.Sample, true) : new Keybed(); }; boardBig = board_(); boardSmall = board_(); boardBig.HorizontalAlignment = HorizontalAlignment.Center; boardBig.Cursor = System.Windows.Input.Cursors.Hand; AutomationProperties.SetName(boardBig, Lang.T("Prévia das cores do teclado")); boardBig.MouseLeftButtonDown += delegate { config.On = !config.On; Changed(true); boardBig.Tint(); boardSmall.Tint(); DeskFill(); };
            mouseBig = new Mouse3(); mouseSmall = new Mouse3(); micBig = new Mic3(); micSmall = new Mic3(); micBig.HorizontalAlignment = HorizontalAlignment.Center; Get<Border>("KeysBig").Child = boardBig; Get<Border>("KeysSmall").Child = boardSmall; Get<Border>("MouseSmall").Child = mouseSmall; Get<Border>("MicSmall").Child = micSmall; Get<Border>("MicBig").Child = micBig;
            mouseBig.MouseMove += delegate(object o, System.Windows.Input.MouseEventArgs e) { int n = mouseBig.Find(e.GetPosition(mouseBig)); if (n != overPart) { overPart = n; PaintParts(); } }; mouseBig.MouseLeave += delegate { overPart = -1; PaintParts(); }; mouseBig.MouseLeftButtonDown += delegate(object o, System.Windows.Input.MouseButtonEventArgs e) { int n = mouseBig.Find(e.GetPosition(mouseBig)), id = HasMouse && n >= 0 ? PartId(n, Ids_) : 0; if (id == 0) return; e.Handled = true; device = "mouse"; Wire_(id); Show_(); };
            micBig.MouseMove += delegate(object o, System.Windows.Input.MouseEventArgs e) { bool on = micName != null && micBig.Knob(e.GetPosition(micBig)); micBig.Cursor = on ? System.Windows.Input.Cursors.Hand : null; micBig.ToolTip = on ? Lang.T("Ligar ou desligar o mudo") : null; }; micBig.MouseLeftButtonDown += delegate(object o, System.Windows.Input.MouseButtonEventArgs e) { if (micName == null || !micBig.Knob(e.GetPosition(micBig))) return; e.Handled = true; HushMic_(); };
            /* what this window already receives from the mouse, whatever its brand */ Func<bool> looks = delegate { return page == "desk" && device == "mouse"; }; Action hands = delegate { bool[] now = { System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed, System.Windows.Input.Mouse.RightButton == System.Windows.Input.MouseButtonState.Pressed, System.Windows.Input.Mouse.MiddleButton == System.Windows.Input.MouseButtonState.Pressed, System.Windows.Input.Mouse.XButton2 == System.Windows.Input.MouseButtonState.Pressed, System.Windows.Input.Mouse.XButton1 == System.Windows.Input.MouseButtonState.Pressed }; bool same = true; for (int i = 0; i < 5; i++) { same &= pressed_[i] == now[i]; pressed_[i] = now[i]; } if (!same && looks()) PaintParts(); };
            Window.PreviewMouseDown += delegate { hands(); }; Window.PreviewMouseUp += delegate { hands(); }; Window.Deactivated += delegate { Array.Clear(pressed_, 0, 5); if (looks()) PaintParts(); }; Window.PreviewMouseWheel += delegate(object o, System.Windows.Input.MouseWheelEventArgs e) { if (looks()) mouseBig.Turn(e.Delta > 0); };
        }
        /// The knob in the drawing does what the one of the microphone does: mutes the thing itself when it can, or else in Windows.
        void HushMic_()
        {
            bool own = yetiNow != null && yetiNow.Muted >= 0, mute = !(micMuted || own && yetiNow.Muted == 1); if (own) { yetiNow.Muted = mute ? 1 : 0; MicDo("yeti-mute", delegate { return yeti != null && yeti.Mute(mute); }); } if (!own || !mute && micMuted) { micMuted = mute; MicDo("mute", delegate { SoundEnd e = micEnd; return e != null && e.SetMuted(mute); }); } DeskFill();
        }
        /// The slots fill with the sound that really arrives, and the ring says when Windows or the microphone itself is mute.
        void Slats_()
        {
            bool has = micName != null, mute = has && (micMuted || yetiNow != null && yetiNow.Muted == 1); double v = !has || mute ? 0 : Decibel.Part(micPeak); Color yellow = Face.Of(Palette.Get(config.Palette).For(true).Accent), ring = mute ? ((SolidColorBrush)Window.Resources["Bad"]).Color : has && micLit.A > 0 ? micLit : Unlit_.Out; foreach (Mic3 m in new Mic3[] { micBig, micSmall }) { m.Accent(yellow); m.Lit(ring); m.Mute(mute); } micBig.Level(v); micBig.Hears(has && yetiNow != null ? Array.IndexOf(new int[] { 2, 4, 3, 1 }, yetiNow.Pattern) : -1, dark);
        }
        Color micLit;
        /// Each one is lit only when it is really following, with its own correction. They sit to the right, so they take the color of the last zone. A mouse with a light of its own shows that one.
        void Glow_(Rgb right)
        {
            bool all = example || last.Lamps != null; Rgb own; string m = config.Mouse != null && config.Mouse.On ? Choices.Light.Mode : ""; Color of = !HasMouse ? Unlit_.Out : Shared && all ? ToColor(Taste_(mouseNow.Name, false).Fit(right)) : !Shared && (m == "fixed" || m == "breath") && Rgb.TryHex(Choices.Light.Color, out own) ? ToColor(own) : Unlit_.Out; mouseBig.Lit(of); mouseSmall.Lit(of);
            LampTaste t = Taste_(Blue.Called, true); Color lit = config.Has("keys") && config.Match && config.On && all && t.On && yetiNow != null && yetiNow.Lights ? ToColor(t.Fit(right)) : new Color(); if (lit != micLit) { micLit = lit; Slats_(); }
        }
        /// Text that explains is read here, not skipped: bigger and closer to the main color than in the rest of the program.
        void Clear_()
        {
            SolidColorBrush a = Window.Resources["Text"] as SolidColorBrush, b = Window.Resources["SoftText"] as SolidColorBrush; if (a == null || b == null) return; Color c = ToColor(Rgb.Mix(new Rgb(b.Color.R / 255.0, b.Color.G / 255.0, b.Color.B / 255.0), new Rgb(a.Color.R / 255.0, a.Color.G / 255.0, a.Color.B / 255.0), .55)); if (c == plainText) return; plainText = c; SolidColorBrush n = new SolidColorBrush(c); n.Freeze(); ResourceDictionary r = Get<ScrollViewer>("DeskPage").Resources; r["SoftText"] = n; r["SoftSize"] = 14.0;
        }
        /// Who follows the light: one line for each thing that was found, to leave it out or to bring its color closer to the others.
        void Followers_()
        {
            StackPanel to = Get<StackPanel>("Followers"); LampSeen[] all = !config.Match || last == null ? new LampSeen[0] : last.Followers ?? new LampSeen[0]; if (example && config.Match && HasMouse) all = new LampSeen[] { new LampSeen { Name = mouseNow.Name, Kind = "mouse" }, new LampSeen { Name = micName ?? Lang.T("Microfone de exemplo"), Kind = "mic" } }; string key = config.Match + "|" + openLamp; foreach (LampSeen s in all) key += "|" + s.Name + Taste_(s.Name, s.Kind == "mic").On; if (key == lampsFor) return; lampsFor = key; Glide.Clear(to);
            foreach (LampSeen x in all)
            {
                LampSeen s = x; LampTaste t = Taste_(s.Name, s.Kind == "mic"); Action<Action<LampTaste>> set = delegate(Action<LampTaste> a) { LampTaste n = Taste_(s.Name, s.Kind == "mic").Copy(); a(n); n.Repair(); config.Lamps[s.Name] = n; Changed(false); };
                CheckBox on = new CheckBox(); on.IsChecked = t.On; on.Click += delegate { bool v = on.IsChecked == true; set(delegate(LampTaste n) { n.On = v; }); DeskFill(); }; Button fit = Act(openLamp == s.Name ? Lang.T("Fechar") : Lang.T("Acertar a cor"), delegate { openLamp = openLamp == s.Name ? null : s.Name; DeskFill(); }); fit.Visibility = If(t.On && !s.Keeps);
                string about = s.Kind == "mic" ? Lang.T("No mudo, o vermelho dele continua. A cor de antes volta ao tirar o cabo da USB.") : s.Keeps ? Lang.T("Guarda a cor na memória dele, então só muda quando ela para. No arco-íris, usa o efeito dele mesmo.") : null; to.Children.Add(Rule()); to.Children.Add(Line(s.Name, about == null ? null : "!" + about, Side(fit, on))); AutomationProperties.SetName(on, s.Name + ": " + Lang.T("Mesma cor em tudo")); AutomationProperties.SetName(fit, fit.Content + ": " + s.Name);
                if (openLamp == s.Name && t.On && !s.Keeps) { to.Children.Add(Line(Lang.T("Força da luz"), Lang.T("Abaixe se este aparelho brilha mais que os outros."), Ruler(20, 100, "%", t.Light, delegate(int v) { set(delegate(LampTaste n) { n.Light = v; }); }))); to.Children.Add(Line(Lang.T("Tom"), Lang.T("Para a esquerda fica mais frio, para a direita mais quente."), Ruler(-40, 40, "", t.Warm, delegate(int v) { set(delegate(LampTaste n) { n.Warm = v; }); }))); }
            }
        }
        FrameworkElement Ruler(int from, int to, string unit, int now, Action<int> set) { DockPanel d = new DockPanel(); d.Width = 220; TextBlock v = new TextBlock(); v.Width = 56; v.TextAlignment = TextAlignment.Right; v.VerticalAlignment = VerticalAlignment.Center; v.Text = now + unit; DockPanel.SetDock(v, Dock.Right); Slider s = new Slider(); s.Minimum = from; s.Maximum = to; s.TickFrequency = 2; s.IsSnapToTickEnabled = true; s.SmallChange = 2; s.Value = now; s.ValueChanged += delegate { int n = (int)Math.Round(s.Value); v.Text = n + unit; set(n); }; d.Children.Add(v); d.Children.Add(s); d.Tag = s; return d; }
        void WireScene()
        {
            WireSolids_(); WireStage(); Action was = Meter_; Meter_ = delegate { was(); Slats_(); };
            string[] ids = { "keys", "mouse", "mic" }; RadioButton[] spots = Spots; for (int i = 0; i < 3; i++) { string id = ids[i]; spots[i].Checked += delegate { if (loading || device == id) return; device = id; if (id != "mic") MicTest_(false); Show_(); Glide.Enter(Get<FrameworkElement>(id == "keys" ? "StageKeys" : id == "mouse" ? "StageMouse" : "StageMic"), 1); }; }
            deskShow.Add(Show_); deskShow.Add(Followers_); deskShow.Add(PaintParts); deskShow.Add(Clear_); if (Boards_On) PairOn_();
        }
        /// Which device is chosen, what each one says under its drawing, and the settings of the chosen one.
        void Show_()
        {
            bool keys = config.Has("keys"), pc = config.Has("pc"); if (device == null || device == "keys" && !keys || device != "keys" && !pc) device = keys && (HasBoard || !pc) ? "keys" : "mouse"; bool was = loading; loading = true; RadioButton[] spots = Spots; string[] ids = { "keys", "mouse", "mic" }; for (int i = 0; i < 3; i++) { spots[i].IsChecked = device == ids[i]; spots[i].Visibility = If(i == 0 ? keys : pc); } loading = was;
            int many = (keys ? 1 : 0) + (pc ? 2 : 0); Rail_(many);
            Get<StackPanel>("StageKeys").Visibility = If(device == "keys"); Get<Grid>("StageMouse").Visibility = If(device == "mouse"); Get<Grid>("StageMic").Visibility = If(device == "mic"); Get<Border>("DeskLight").Visibility = If(device == "keys"); Get<Grid>("DeskMouse").Visibility = If(device == "mouse" && HasMouse); Get<Grid>("DeskMic").Visibility = If(device == "mic" && micName != null); Get<StackPanel>("MouseEdit").Visibility = If(device == "mouse");
            Get<TextBlock>("DeskHow").Text = device == "mouse" ? HasMouse ? Lang.T("Toque num botão do mouse, ou no nome dele, para trocar o que ele faz.") : Lang.T("O teclado, o mouse e o microfone num lugar só.") : device == "mic" && micName != null ? Lang.T("Toque no botão do microfone para ligar e desligar o mudo.") : device == "mic" ? Lang.T("O teclado, o mouse e o microfone num lugar só.") : HasBoard ? Lang.T("A luz escolhida aqui vale para tudo que segue a mesa.") : Lang.T("Este teclado não aceita luz pelo Box Box. A cor escolhida aqui vai para os outros aparelhos.");
            bool mouse = HasMouse, mic = micName != null; bool sleeps = mouse && mouseNow.Where == "asleep"; mouseBig.Opacity = !mouse ? mouseNow.Where == "none" ? 1 : .4 : sleeps ? .55 : 1; micBig.Opacity = mic ? 1 : .4; Get<Border>("MouseSmall").Opacity = mouse && !sleeps ? 1 : .4; Get<Border>("MicSmall").Opacity = mic ? 1 : .4; Get<Border>("KeysSmall").Opacity = HasBoard ? 1 : .5;
            string light = config.On ? Info.Name : Lang.T("Apagado"); MouseState s = mouseNow; string[] c = MouseCharge(s); string moved = !mouse ? s.Where == "none" ? Lang.T("Não encontrado") : s.Where == "hub" ? Lang.T("Com o G HUB") : s.Where == "" || s.Where == null ? Lang.T("Procurando") : Lang.T("Sem resposta") : sleeps ? Lang.T("Dormindo") : c[0] == "–" ? s.Dpi > 0 ? s.Dpi.ToString("#,0", Lang.Culture) + " DPI" : "" : (c[0].EndsWith("%") ? Lang.T("Bateria ") : "") + c[0];
            string heard = !mic ? micLost != null ? Lang.T("Sem resposta") : micLooked ? Lang.T("Não encontrado") : Lang.T("Procurando") : micMuted || yetiNow != null && yetiNow.Muted == 1 ? Lang.T("Mudo", "state") : micLevel >= 0 ? Lang.T("Entrada em ") + micLevel + "%" : "";
            Spot_(spots[0], "Keys", HasBoard ? Lang.T("Teclado") : Lang.T("Luz da mesa"), light); Spot_(spots[1], "Mouse", mouse ? s.Name : "Mouse", moved); Spot_(spots[2], "Mic", mic ? micName : Lang.T("Microfone"), heard); Slats_();
        }
        void Spot_(RadioButton b, string id, string name, string value) { TextBlock n = Get<TextBlock>("Name" + id); n.Text = name; n.ToolTip = name; Get<TextBlock>("Says" + id).Text = value; b.ToolTip = name; AutomationProperties.SetName(b, name + (string.IsNullOrEmpty(value) ? "" : ", " + value)); }
    }
}
