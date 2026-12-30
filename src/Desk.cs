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
        string device; int overPart = -1, tier; /* 1: the second layer of the buttons is being changed */ readonly Brush[] keysOf = new Brush[5]; readonly Path[] mouseParts = new Path[5]; string openLamp, lampsFor; Border wired; Color plainText; readonly SolidColorBrush mouseGlow = new SolidColorBrush(), micRing = new SolidColorBrush(); readonly Rectangle[] slats = new Rectangle[8]; Canvas mouseDraw, micDraw;
        static readonly Color Shell = Color.FromRgb(27, 28, 33), Seam = Color.FromRgb(78, 80, 90), Unlit = Color.FromRgb(62, 64, 72);
        bool HasBoard { get { return config.Has("keys") && !plainBoard; } }
        /// The mouse takes the colour of the others now, instead of its own.
        bool Shared { get { return config.Has("keys") && config.Match && config.On && Taste_(mouseNow.Name ?? "", false).On; } }
        LampTaste Taste_(string name, bool shy) { LampTaste t; return config.Lamps != null && config.Lamps.TryGetValue(name, out t) && t != null ? t : new LampTaste { On = !shy }; }
        RadioButton[] Spots { get { return new RadioButton[] { Get<RadioButton>("SpotKeys"), Get<RadioButton>("SpotMouse"), Get<RadioButton>("SpotMic") }; } }

        static Path Drawn(string line, Brush fill, Brush stroke, double thick) { Path p = new Path(); p.Data = Geometry.Parse(line); p.Fill = fill; p.Stroke = stroke; p.StrokeThickness = thick; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; return p; }
        static Rectangle Box_(Canvas on, double x, double y, double w, double h, double round, Brush fill) { Rectangle r = new Rectangle(); r.Width = w; r.Height = h; r.RadiusX = r.RadiusY = round; r.Fill = fill; Canvas.SetLeft(r, x); Canvas.SetTop(r, y); on.Children.Add(r); return r; }
        Canvas DrawMouse(bool big)
        {
            Brush shell = new SolidColorBrush(Shell), seam = new SolidColorBrush(Seam); Canvas c = new Canvas(); c.Width = 124; c.Height = 204;
            c.Children.Add(Drawn("M62,3 C92,3 107,24 110,62 C112,92 118,116 113,150 C108,184 88,201 62,201 C36,201 16,184 11,150 C6,116 12,92 14,62 C17,24 32,3 62,3 Z", shell, seam, 2.5)); c.Children.Add(Drawn("M62,4 L62,26 M62,70 L62,92 M12,90 C34,100 90,100 112,90", null, seam, 2)); c.Children.Add(Drawn("M9,104 C7,112 7,118 8,126 M9,134 C10,144 11,150 14,158", null, seam, 5));
            Box_(c, 54, 28, 16, 40, 8, mouseGlow); c.Children.Add(Drawn("M40,176 C52,184 72,184 84,176", null, mouseGlow, 5)); if (big) Parts_(c); return c;
        }
        // The parts that can be pressed, in this order: left, right, wheel, forward and back.
        static readonly string[] partLines = { "M60,5 L60,26 C54,28 52,32 52,38 L52,60 C52,66 54,70 60,71 L60,97 C42,97 26,94 14,88 C15,78 16,70 16,62 C19,28 34,6 60,5 Z", "M64,5 L64,26 C70,28 72,32 72,38 L72,60 C72,66 70,70 64,71 L64,97 C82,97 98,94 110,88 C109,78 108,70 108,62 C105,28 90,6 64,5 Z", "M52,30 C52,24 72,24 72,30 L72,66 C72,72 52,72 52,66 Z", "M2,102 C2,98 16,98 16,102 L17,124 C17,129 4,129 4,124 Z", "M4,134 C4,130 17,130 17,134 L22,156 C22,162 8,162 7,157 Z" };
        static readonly int[] partIds = { 1, 2, 3, 5, 4 }, partNames = { 0, 0, 0x52, 0x56, 0x53 };
        /// Which button of this mouse a part of the drawing is; 0 when it has none that can change.
        internal static int PartId(int part, int[] ids) { int n = ids != null && ids.Length > 0 && ids[0] >= 0x50 ? partNames[part] : partIds[part]; return n != 0 && ids != null && Array.IndexOf(ids, n) >= 0 ? n : 0; }
        int[] Ids_ { get { int[] l = mouseNow.Ids; if (l != null && l.Length > 0) return l; l = new int[mouseNow.Buttons == null ? 0 : mouseNow.Buttons.Length]; for (int i = 0; i < l.Length; i++) l[i] = i + 1; return l; } }
        void Parts_(Canvas c)
        {
            for (int i = 0; i < partLines.Length; i++)
            {
                int n = i; Path p = Drawn(partLines[i], Brushes.Transparent, null, 0); mouseParts[i] = p; c.Children.Add(p); p.MouseEnter += delegate { overPart = n; PaintParts(); }; p.MouseLeave += delegate { overPart = -1; PaintParts(); }; p.MouseLeftButtonDown += delegate(object o, System.Windows.Input.MouseButtonEventArgs e) { int id = HasMouse ? PartId(n, Ids_) : 0; if (id == 0) return; e.Handled = true; device = "mouse"; Wire_(id); Show_(); };
            }
        }
        /// White over the part under the pointer, more over the one that is held down on the desk, and the yellow only around the one being changed.
        void PaintParts()
        {
            int[] ids = Ids_; for (int i = 0; i < mouseParts.Length; i++) { int id = HasMouse ? PartId(i, ids) : 0; bool down = id != 0 && mouseNow.Down != null && Array.IndexOf(mouseNow.Down, id) >= 0; Path p = mouseParts[i]; p.Fill = new SolidColorBrush(Color.FromArgb((byte)(id == 0 ? 0 : down ? 120 : overPart == i ? 60 : 1), 255, 255, 255)); if (id != 0 && id == wiring) { p.SetResourceReference(Shape.StrokeProperty, "Accent"); p.StrokeThickness = 2.5; } else p.Stroke = null; p.ToolTip = id == 0 ? null : ButtonName(id) + ": " + DutyOf(Choices, id); p.Cursor = id == 0 ? null : System.Windows.Input.Cursors.Hand; }
        }
        Canvas DrawMic(bool big)
        {
            Brush shell = new SolidColorBrush(Shell), seam = new SolidColorBrush(Seam); Canvas c = new Canvas(); c.Width = 124; c.Height = 204;
            c.Children.Add(Drawn("M20,84 L20,120 C20,146 36,160 62,160 C88,160 104,146 104,120 L104,84", null, seam, 6)); Box_(c, 57, 160, 10, 30, 0, seam); Box_(c, 22, 188, 80, 12, 6, seam); Rectangle body = Box_(c, 32, 4, 60, 142, 30, shell); body.Stroke = seam; body.StrokeThickness = 2.5;
            for (int i = 0; i < slats.Length; i++) { double wide = i == slats.Length - 1 ? 28 : i == slats.Length - 2 ? 38 : 42; Rectangle r = Box_(c, 62 - wide / 2, 88 - i * 10, wide, 5, 2.5, new SolidColorBrush(Unlit)); if (big) slats[i] = r; }
            Ellipse knob = new Ellipse(); knob.Width = knob.Height = 24; knob.Stroke = micRing; knob.StrokeThickness = 4; Canvas.SetLeft(knob, 50); Canvas.SetTop(knob, 108); knob.Fill = Brushes.Transparent; if (!big) { c.Children.Add(knob); return c; } knob.Cursor = System.Windows.Input.Cursors.Hand; knob.ToolTip = Lang.T("Ligar ou desligar o mudo"); knob.MouseLeftButtonDown += delegate(object o, System.Windows.Input.MouseButtonEventArgs e) { if (micName == null) return; e.Handled = true; HushMic_(); }; c.Children.Add(knob); return c;
        }
        /// The knob in the drawing does what the one of the microphone does: mutes the thing itself when it can, or else in Windows.
        void HushMic_()
        {
            bool own = yetiNow != null && yetiNow.Muted >= 0, mute = !(micMuted || own && yetiNow.Muted == 1); if (own) { yetiNow.Muted = mute ? 1 : 0; MicDo("yeti-mute", delegate { return yeti != null && yeti.Mute(mute); }); } if (!own || !mute && micMuted) { micMuted = mute; MicDo("mute", delegate { SoundEnd e = micEnd; return e != null && e.SetMuted(mute); }); } DeskFill();
        }
        /// The grille fills with the sound that really arrives, and the ring says when Windows or the microphone itself is mute.
        void Slats_()
        {
            bool mute = micMuted || yetiNow != null && yetiNow.Muted == 1; double v = micName == null || mute ? 0 : Math.Sqrt(micPeak); Color lit = Face.Of(Palette.Get(config.Palette).For(true).Accent); /* the device is dark in both themes */ for (int i = 0; i < slats.Length; i++) ((SolidColorBrush)slats[i].Fill).Color = v > (i + .5) / slats.Length ? lit : Unlit;
            micRing.Color = !mute && micLit.A > 0 && micName != null ? micLit : mute && micName != null ? ((SolidColorBrush)Window.Resources["Bad"]).Color : Seam;
        }
        Color micLit;
        /// Each one is lit only when it is really following, with its own correction. They sit to the right, so they take the color of the last zone. A mouse with a light of its own shows that one.
        void Glow_(Rgb right)
        {
            bool all = example || last.Lamps != null; Rgb own; string m = config.Mouse != null && config.Mouse.On ? Choices.Light.Mode : ""; mouseGlow.Color = !HasMouse ? Unlit : Shared && all ? ToColor(Taste_(mouseNow.Name, false).Fit(right)) : !Shared && (m == "fixed" || m == "breath") && Rgb.TryHex(Choices.Light.Color, out own) ? ToColor(own) : Unlit;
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
            StackPanel to = Get<StackPanel>("Followers"); LampSeen[] all = !config.Match || last == null ? new LampSeen[0] : last.Followers ?? new LampSeen[0]; if (example && config.Match && HasMouse) all = new LampSeen[] { new LampSeen { Name = mouseNow.Name, Kind = "mouse" }, new LampSeen { Name = Blue.Called, Kind = "mic" } }; string key = config.Match + "|" + openLamp; foreach (LampSeen s in all) key += "|" + s.Name + Taste_(s.Name, s.Kind == "mic").On; if (key == lampsFor) return; lampsFor = key; Glide.Clear(to);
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
            mouseDraw = DrawMouse(true); micDraw = DrawMic(true); WireStage(); Action was = Meter_; Meter_ = delegate { was(); Slats_(); };
            string[] ids = { "keys", "mouse", "mic" }; RadioButton[] spots = Spots; for (int i = 0; i < 3; i++) { string id = ids[i]; spots[i].Checked += delegate { if (loading || device == id) return; device = id; Show_(); Glide.Enter(Get<FrameworkElement>(id == "keys" ? "StageKeys" : id == "mouse" ? "StageMouse" : "StageMic"), 1); }; }
            deskShow.Add(Show_); deskShow.Add(Followers_); deskShow.Add(PaintParts); deskShow.Add(Clear_);
        }
        /// Which device is chosen, what each one says under its drawing, and the settings of the chosen one.
        void Show_()
        {
            bool keys = config.Has("keys"), pc = config.Has("pc"); if (device == null || device == "keys" && !keys || device != "keys" && !pc) device = keys && (HasBoard || !pc) ? "keys" : "mouse"; bool was = loading; loading = true; RadioButton[] spots = Spots; string[] ids = { "keys", "mouse", "mic" }; for (int i = 0; i < 3; i++) { spots[i].IsChecked = device == ids[i]; spots[i].Visibility = If(i == 0 ? keys : pc); } loading = was;
            int many = (keys ? 1 : 0) + (pc ? 2 : 0); Get<StackPanel>("DeskRail").Visibility = If(many > 1); Get<ColumnDefinition>("DeskRailRoom").Width = new GridLength(many > 1 ? 180 : 0);
            Get<DockPanel>("StageKeys").Visibility = If(device == "keys"); Get<Grid>("StageMouse").Visibility = If(device == "mouse"); Get<Grid>("StageMic").Visibility = If(device == "mic"); Get<Border>("DeskLight").Visibility = If(device == "keys"); Get<Grid>("DeskMouse").Visibility = If(device == "mouse" && HasMouse); Get<Grid>("DeskMic").Visibility = If(device == "mic" && micName != null); Get<StackPanel>("MouseEdit").Visibility = If(device == "mouse");
            Get<TextBlock>("DeskHow").Text = device == "mouse" ? HasMouse ? Lang.T("Toque num botão do mouse, ou no nome dele, para trocar o que ele faz.") : Lang.T("O teclado, o mouse e o microfone num lugar só.") : device == "mic" && micName != null ? Lang.T("Toque no botão do microfone para ligar e desligar o mudo.") : HasBoard ? Lang.T("A luz escolhida aqui vale para tudo que segue a mesa.") : Lang.T("Este teclado não aceita luz pelo Box Box. A cor escolhida aqui vai para os outros aparelhos.");
            bool mouse = HasMouse, mic = micName != null; bool sleeps = mouse && mouseNow.Where == "asleep"; mouseDraw.Opacity = !mouse ? .4 : sleeps ? .55 : 1; micDraw.Opacity = mic ? 1 : .4; Get<Viewbox>("MouseSmall").Opacity = mouse && !sleeps ? 1 : .4; Get<Viewbox>("MicSmall").Opacity = mic ? 1 : .4; Get<Viewbox>("KeysSmall").Opacity = config.On ? 1 : .5;
            string light = config.On ? Info.Name : Lang.T("Apagado"); MouseState s = mouseNow; string[] c = MouseCharge(s); string moved = !mouse ? s.Where == "none" ? Lang.T("Não encontrado") : s.Where == "hub" ? Lang.T("Com o G HUB") : s.Where == "" || s.Where == null ? Lang.T("Procurando") : Lang.T("Sem resposta") : sleeps ? Lang.T("Dormindo") : (s.Dpi > 0 ? s.Dpi.ToString("#,0", Lang.Culture) + " DPI" : "") + (c[0] == "–" ? "" : (s.Dpi > 0 ? ", " : "") + (c[0].EndsWith("%") ? s.Dpi > 0 ? Lang.T("bateria ") : Lang.T("Bateria ") : "") + c[0]);
            string heard = !mic ? micLost != null ? Lang.T("Sem resposta") : micLooked ? Lang.T("Não encontrado") : Lang.T("Procurando") : micMuted || yetiNow != null && yetiNow.Muted == 1 ? Lang.T("Mudo", "state") : micLevel >= 0 ? Lang.T("Entrada em ") + micLevel + "%" : "";
            Spot_(spots[0], "Keys", HasBoard ? Lang.T("Teclado") : Lang.T("Luz da mesa"), light); Spot_(spots[1], "Mouse", mouse ? s.Name : "Mouse", moved); Spot_(spots[2], "Mic", mic ? micName : Lang.T("Microfone"), heard); Slats_();
        }
        void Spot_(RadioButton b, string id, string name, string value) { TextBlock n = Get<TextBlock>("Name" + id); n.Text = name; n.ToolTip = name; Get<TextBlock>("Says" + id).Text = value; b.ToolTip = name; AutomationProperties.SetName(b, name + (string.IsNullOrEmpty(value) ? "" : ", " + value)); }
    }
}
