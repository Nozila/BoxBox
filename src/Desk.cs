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
        string device; readonly SolidColorBrush mouseGlow = new SolidColorBrush(), micRing = new SolidColorBrush(); readonly Rectangle[] slats = new Rectangle[8]; Canvas mouseDraw, micDraw;
        static readonly Color Shell = Color.FromRgb(27, 28, 33), Seam = Color.FromRgb(78, 80, 90), Unlit = Color.FromRgb(62, 64, 72);
        bool HasBoard { get { return config.Has("keys") && !plainBoard; } }
        RadioButton[] Spots { get { return new RadioButton[] { Get<RadioButton>("SpotKeys"), Get<RadioButton>("SpotMouse"), Get<RadioButton>("SpotMic") }; } }

        static Path Drawn(string line, Brush fill, Brush stroke, double thick) { Path p = new Path(); p.Data = Geometry.Parse(line); p.Fill = fill; p.Stroke = stroke; p.StrokeThickness = thick; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; return p; }
        static Rectangle Box_(Canvas on, double x, double y, double w, double h, double round, Brush fill) { Rectangle r = new Rectangle(); r.Width = w; r.Height = h; r.RadiusX = r.RadiusY = round; r.Fill = fill; Canvas.SetLeft(r, x); Canvas.SetTop(r, y); on.Children.Add(r); return r; }
        Canvas DrawMouse()
        {
            Brush shell = new SolidColorBrush(Shell), seam = new SolidColorBrush(Seam); Canvas c = new Canvas(); c.Width = 124; c.Height = 204;
            c.Children.Add(Drawn("M62,3 C92,3 107,24 110,62 C112,92 118,116 113,150 C108,184 88,201 62,201 C36,201 16,184 11,150 C6,116 12,92 14,62 C17,24 32,3 62,3 Z", shell, seam, 2.5)); c.Children.Add(Drawn("M62,4 L62,26 M62,70 L62,92 M12,90 C34,100 90,100 112,90", null, seam, 2)); c.Children.Add(Drawn("M9,104 C7,112 7,118 8,126 M9,134 C10,144 11,150 14,158", null, seam, 5));
            Box_(c, 54, 28, 16, 40, 8, mouseGlow); c.Children.Add(Drawn("M40,176 C52,184 72,184 84,176", null, mouseGlow, 5)); return c;
        }
        Canvas DrawMic()
        {
            Brush shell = new SolidColorBrush(Shell), seam = new SolidColorBrush(Seam); Canvas c = new Canvas(); c.Width = 124; c.Height = 204;
            c.Children.Add(Drawn("M20,84 L20,120 C20,146 36,160 62,160 C88,160 104,146 104,120 L104,84", null, seam, 6)); Box_(c, 57, 160, 10, 30, 0, seam); Box_(c, 22, 188, 80, 12, 6, seam); Rectangle body = Box_(c, 32, 4, 60, 142, 30, shell); body.Stroke = seam; body.StrokeThickness = 2.5;
            for (int i = 0; i < slats.Length; i++) { double wide = i == slats.Length - 1 ? 28 : i == slats.Length - 2 ? 38 : 42; slats[i] = Box_(c, 62 - wide / 2, 88 - i * 10, wide, 5, 2.5, new SolidColorBrush(Unlit)); }
            Ellipse knob = new Ellipse(); knob.Width = knob.Height = 24; knob.Stroke = micRing; knob.StrokeThickness = 4; Canvas.SetLeft(knob, 50); Canvas.SetTop(knob, 108); c.Children.Add(knob); return c;
        }
        /// The grille fills with the sound that really arrives, and the ring says when Windows or the microphone itself is mute.
        void Slats_()
        {
            bool mute = micMuted || yetiNow != null && yetiNow.Muted == 1; double v = micName == null || mute ? 0 : Math.Sqrt(micPeak); Color lit = Face.Of(Palette.Get(config.Palette).For(true).Accent); /* the device is dark in both themes */ for (int i = 0; i < slats.Length; i++) ((SolidColorBrush)slats[i].Fill).Color = v > (i + .5) / slats.Length ? lit : Unlit;
            micRing.Color = mute && micName != null ? ((SolidColorBrush)Window.Resources["Bad"]).Color : Seam;
        }
        /// The mouse is lit only when it is really following the keyboard. It sits to the right, so it takes the color of the last zone.
        void Glow_(Rgb right) { mouseGlow.Color = HasBoard && config.Match && config.On && HasMouse && (example || last.Lamps != null) ? ToColor(right) : Unlit; }
        void WireScene()
        {
            mouseDraw = DrawMouse(); micDraw = DrawMic(); Get<Viewbox>("MouseBoxed").Child = mouseDraw; Get<Viewbox>("MicBoxed").Child = micDraw; Action was = Meter_; Meter_ = delegate { was(); Slats_(); };
            string[] ids = { "keys", "mouse", "mic" }; RadioButton[] spots = Spots; for (int i = 0; i < 3; i++) { string id = ids[i]; spots[i].Checked += delegate { if (loading || device == id) return; device = id; Show_(); Glide.Enter(Get<Grid>(id == "keys" ? "DeskKeys" : id == "mouse" ? "DeskMouse" : "DeskMic"), 1); }; }
            deskShow.Add(Show_);
        }
        /// Which device is chosen, what each one says under its drawing, and the settings of the chosen one.
        void Show_()
        {
            bool keys = HasBoard, pc = config.Has("pc"); if (device == null || device == "keys" && !keys || device != "keys" && !pc) device = keys ? "keys" : "mouse"; bool was = loading; loading = true; RadioButton[] spots = Spots; string[] ids = { "keys", "mouse", "mic" }; for (int i = 0; i < 3; i++) { spots[i].IsChecked = device == ids[i]; spots[i].Visibility = If(i == 0 ? keys : pc); } loading = was;
            Grid scene = (Grid)spots[0].Parent; scene.ColumnDefinitions[0].Width = keys ? new GridLength(2.9, GridUnitType.Star) : new GridLength(0); for (int i = 1; i < 3; i++) scene.ColumnDefinitions[i].Width = pc ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            Get<Grid>("DeskKeys").Visibility = If(device == "keys"); Get<Grid>("DeskMouse").Visibility = If(device == "mouse"); Get<Grid>("DeskMic").Visibility = If(device == "mic"); bool mouse = HasMouse, mic = micName != null; mouseDraw.Opacity = mouse ? 1 : .4; micDraw.Opacity = mic ? 1 : .4;
            foreach (object[] v in new object[][] { new object[] { "DeskMouse", mouse }, new object[] { "DeskMic", mic } }) { Grid g = Get<Grid>((string)v[0]); bool there = (bool)v[1]; Grid.SetColumnSpan(g.Children[0], there ? 1 : 3); g.Children[1].Visibility = If(there); }
            string light = config.On ? Info.Name : Lang.T("Apagado"); MouseState s = mouseNow; string[] c = MouseCharge(s); string moved = !mouse ? MouseBlank(s)[0] : (s.Dpi > 0 ? s.Dpi.ToString("#,0", Lang.Culture) + " DPI" : "") + (c[0] == "–" ? "" : (s.Dpi > 0 ? ", " : "") + (c[0].EndsWith("%") ? s.Dpi > 0 ? Lang.T("bateria ") : Lang.T("Bateria ") : "") + c[0]);
            string heard = !mic ? micLost != null ? Lang.T("Não consegui ler o microfone") : micLooked ? Lang.T("Nenhum microfone ligado") : Lang.T("Procurando o microfone") : micMuted || yetiNow != null && yetiNow.Muted == 1 ? Lang.T("Mudo") : micLevel >= 0 ? Lang.T("Entrada em ") + micLevel + "%" : "";
            Spot_(spots[0], "Keys", Lang.T("Teclado"), light); Spot_(spots[1], "Mouse", mouse ? s.Name : "Mouse", moved); Spot_(spots[2], "Mic", mic ? micName : Lang.T("Microfone"), heard); Slats_();
        }
        void Spot_(RadioButton b, string id, string name, string value) { Get<TextBlock>("Name" + id).Text = name; Get<TextBlock>("Says" + id).Text = value; b.ToolTip = name; AutomationProperties.SetName(b, name + (string.IsNullOrEmpty(value) ? "" : ", " + value)); }
    }
}
