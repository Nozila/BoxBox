using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BoxBox
{
    /// The window: the chosen device of the desk, big. The mouse has the name and the work of each button tied to the button by a line, and each one is
    /// pressed right there; the microphone shows how it hears; the keyboard is pressed to turn its light on and off.
    sealed partial class Ui
    {
        // Where the drawing sits in the map of the mouse, and how much bigger than it was drawn.
        const double MapScale = 1.55, MapLeft = 184, MapTop = 20, TagWide = 166, TagHigh = 48;
        // The middle of each part of the drawing, in its own measures: left, right, wheel, forward and back.
        static readonly Point[] partAt = { new Point(34, 58), new Point(90, 58), new Point(62, 48), new Point(10, 113), new Point(13, 146) };
        // The places of the names, from the top: five on each side. The first five belong to the parts, the others to the buttons with no place in the drawing.
        static readonly int[] partSlot = { 0, 5, 6, 2, 3 }, freeSlot = { 7, 8, 9, 4, 1 };
        static readonly Brush tieInk = new SolidColorBrush(Color.FromRgb(140, 142, 154)); /* seen over the dark mouse and over a white page */ Viewbox mouseView; string mapFor; readonly Dictionary<int, Button> tags = new Dictionary<int, Button>(); readonly Dictionary<int, Polyline> ties = new Dictionary<int, Polyline>();

        static Point SlotAt(int slot) { return new Point(slot < 5 ? 0 : 560 - TagWide, 14 + slot % 5 * 68); }
        /// Which place each button gets; the ones that did not fit come back in the list.
        internal static List<int> Placed(int[] ids, Dictionary<int, int> slots)
        {
            List<int> left = new List<int>(ids ?? new int[0]); for (int p = 0; p < partSlot.Length; p++) { int id = PartId(p, ids); if (id == 0) continue; slots[id] = partSlot[p]; left.Remove(id); }
            foreach (int s in freeSlot) { if (left.Count == 0) break; slots[left[0]] = s; left.RemoveAt(0); } return left;
        }
        /// A keyboard small enough for the column of the devices, with the three parts of the real light.
        Canvas SmallKeys_()
        {
            Canvas c = new Canvas(); c.Width = 190; c.Height = 78; Rectangle body = Box_(c, 1, 1, 188, 76, 9, new SolidColorBrush(Shell)); body.Stroke = new SolidColorBrush(Seam); body.StrokeThickness = 2; double[][] lines = { new double[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new double[] { 1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5 }, new double[] { 2, 1, 1, 1, 1, 1, 1, 1, 1, 2 }, new double[] { 1.5, 1, 1, 5, 1, 1, 1.5 } };
            for (int r = 0; r < lines.Length; r++) { double x = 9; foreach (double w in lines[r]) { double wide = w * 172 / 12; Box_(c, x, 9 + r * 15.5, wide - 3, 12.5, 3, glow[Math.Min(2, (int)((x + wide / 2 - 9) / (172 / 3.0)))]); x += wide; } } return c;
        }
        /// The three parts of the keyboard as an effect has them at one moment, for a picture that does not move: the colours that pass, each in its place.
        static Rgb[] Still_(EffectInfo e, EffectSettings s)
        {
            Only(); if (e.Id == "wave" || e.Id == "keys") return new Rgb[] { Rgb.Hsv(.96, .82, 1), Rgb.Hsv(.12, .9, 1), Rgb.Hsv(.52, .8, 1) }; List<Rgb> l = new List<Rgb>(); Rgb c; foreach (string x in s.Colors) if (Rgb.TryHex(x, out c)) l.Add(c); if (l.Count == 0) l.Add(Rgb.Hsv(.12, .9, 1)); return new Rgb[] { l[0], l[1 % l.Count], l[2 % l.Count] };
        }
        void WireStage()
        {
            mouseView = new Viewbox(); mouseView.Width = 124 * MapScale; mouseView.Height = 204 * MapScale; mouseView.Child = mouseDraw; Canvas.SetTop(mouseView, MapTop); Get<Viewbox>("MicBig").Child = micDraw; Get<Viewbox>("KeysSmall").Child = SmallKeys_(); Get<Viewbox>("MouseSmall").Child = DrawMouse(false); Get<Viewbox>("MicSmall").Child = DrawMic(false);
            Viewbox keys = Get<Viewbox>("KeysBig"); keys.Cursor = System.Windows.Input.Cursors.Hand; Get<Canvas>("Keys").Background = Brushes.Transparent; keys.MouseLeftButtonDown += delegate { config.On = !config.On; Changed(true); DeskFill(); }; deskShow.Add(StageKeys_); deskShow.Add(Map_); Get<ScrollViewer>("DeskPage").SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) Show_(); };
        }
        /// The devices in a row over the chosen one: beside it they left the lower half of their column with nothing in it.
        void Rail_(int many)
        {
            UniformGrid rail = Get<UniformGrid>("DeskRail"); rail.Visibility = If(many > 1); Get<Border>("DeskSplit").Visibility = If(many > 1); rail.Columns = 0; rail.Rows = 1;
        }
        void StageKeys_()
        {
            bool off = !config.On; Get<TextBlock>("KeysTitle").Text = off ? Lang.T("Luz apagada") : Info.Name; Get<TextBlock>("KeysSays").Text = off ? Lang.T("Toque no teclado para acender.") : Lang.T("Toque no teclado para apagar."); Get<Viewbox>("KeysBig").ToolTip = off ? Lang.T("Acender a luz") : Lang.T("Apagar a luz"); Get<StackPanel>("LightMore").Visibility = If(!off); if (off) Get<TextBlock>("EffectText").Text = Lang.T("Escolha um efeito para acender."); else Get<TextBlock>("EffectText").Text = Info.Description;
        }
        /// The mouse with its buttons around it. Built again only when what is written in it changed; the light on what is held down follows every reading.
        void Map_()
        {
            Canvas map = Get<Canvas>("MouseMap"); bool has = HasMouse; int[] ids = has ? Ids_ : new int[0]; MouseSheet sheet = Commanding ? Choices : new MouseSheet(); Func<int, string> does = delegate(int v) { return tier == 0 ? DutyOf(sheet, v) : sheet.Second.ContainsKey(v.ToString()) ? sheet.For(v, true).Say() : Lang.T("O mesmo da primeira"); };
            string key = has + "|" + string.Join(",", Array.ConvertAll<int, string>(ids, delegate(int v) { return v + does(v); }));
            if (key != mapFor)
            {
                mapFor = key; map.Children.Clear(); tags.Clear(); ties.Clear(); map.Width = has ? 560 : 124 * MapScale + 60; Canvas.SetLeft(mouseView, has ? MapLeft : 30); Dictionary<int, int> slots = new Dictionary<int, int>(); List<int> over = Placed(ids, slots); /* where the others are changes from one mouse to another: without a place in the drawing they go under it, and none is left with no line */ foreach (int v in ids) { bool drawn = false; for (int p = 0; p < partAt.Length; p++) drawn |= PartId(p, ids) == v; if (!drawn && slots.Remove(v)) over.Add(v); } over.Sort(delegate(int a, int b) { return Array.IndexOf(ids, a).CompareTo(Array.IndexOf(ids, b)); }); map.Children.Add(mouseView);
                for (int p = 0; p < partAt.Length && has; p++)
                {
                    int id = PartId(p, ids); if (id == 0) continue; Point to = new Point(MapLeft + partAt[p].X * MapScale, MapTop + partAt[p].Y * MapScale), at = SlotAt(slots[id]); bool left = slots[id] < 5; double edge = left ? TagWide : 560 - TagWide, y = at.Y + TagHigh / 2;
                    Polyline l = new Polyline(); l.Points.Add(new Point(edge, y)); l.Points.Add(new Point(edge + (left ? 14 : -14), y)); l.Points.Add(to); l.StrokeThickness = 1.5; l.IsHitTestVisible = false; ties[id] = l; map.Children.Add(l); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 7; dot.IsHitTestVisible = false; dot.Fill = tieInk; Canvas.SetLeft(dot, to.X - 3.5); Canvas.SetTop(dot, to.Y - 3.5); map.Children.Add(dot);
                }
                foreach (int x in ids) { int id = x; if (!slots.ContainsKey(id)) continue; Button b = Tag_(id, does(id), slots[id] < 5 && ties.ContainsKey(id)); Point at = SlotAt(slots[id]); Canvas.SetLeft(b, at.X); Canvas.SetTop(b, at.Y); map.Children.Add(b); }
                WrapPanel more = Get<WrapPanel>("MouseMore"); more.Children.Clear(); if (over.Count > 0) { TextBlock h = Small(slots.Count > 0 ? Lang.T("Outros botões, fora do desenho") : Lang.T("Botões deste mouse")); h.Width = 560; h.Margin = new Thickness(10, 0, 0, 4); more.Children.Add(h); } foreach (int x in over) { Button b = Tag_(x, does(x), false); b.Margin = new Thickness(0, 0, 8, 8); more.Children.Add(b); } more.Visibility = If(over.Count > 0);
            }
            foreach (KeyValuePair<int, Button> t in tags) { bool down = mouseNow.Down != null && Array.IndexOf(mouseNow.Down, t.Key) >= 0, open = t.Key == wiring; if (down || open) t.Value.SetResourceReference(Control.BackgroundProperty, "Chosen"); else t.Value.ClearValue(Control.BackgroundProperty); AutomationProperties.SetItemStatus(t.Value, open ? Lang.T("Escolhido") : ""); }
            foreach (KeyValuePair<int, Polyline> t in ties) { bool open = t.Key == wiring; t.Value.Stroke = open ? new SolidColorBrush(Face.Of(Palette.Get(config.Palette).For(true).Accent)) : tieInk; }
        }
        /// The name of a button and what it does; pressing it opens the works right under the drawing.
        Button Tag_(int id, string does, bool right)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, 4, 10, 5); b.Width = TagWide; b.Height = TagHigh; StackPanel s = new StackPanel(); TextBlock n = Brief_(ButtonName(id)), d = Label_(does, 14); foreach (TextBlock t in new TextBlock[] { n, d }) { t.TextAlignment = right ? TextAlignment.Right : TextAlignment.Left; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Width = TagWide - 20; s.Children.Add(t); } b.Content = s; b.ToolTip = ButtonName(id) + ": " + does; AutomationProperties.SetName(b, Lang.T("Trocar") + ": " + ButtonName(id) + ", " + does); b.Click += delegate { Wire_(id); };
            int part = -1; for (int p = 0; p < partAt.Length; p++) if (PartId(p, Ids_) == id) part = p; b.MouseEnter += delegate { overPart = part; PaintParts(); }; b.MouseLeave += delegate { overPart = -1; PaintParts(); }; tags[id] = b; return b;
        }
        /// The works of the button being changed, right under the drawing where it was pressed.
        void ButtonBox()
        {
            StackPanel to = Get<StackPanel>("MouseEdit"), all = new StackPanel(), body = new StackPanel(); TextBlock note = DeskWord(delegate { return deskNote; }), title = Big_("", 18, FontWeights.SemiBold), about = Small(""); Border card = Card_(all); card.Margin = new Thickness(0, 14, 0, 0); DockPanel head = new DockPanel(); Button shut = Act(Lang.T("Fechar"), delegate { Fold(); DeskFill(); }); shut.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(shut, Dock.Right); StackPanel words = new StackPanel(); words.Children.Add(title); words.Children.Add(about); about.TextWrapping = TextWrapping.Wrap; about.Margin = new Thickness(0, 2, 20, 12); head.Children.Add(shut); head.Children.Add(words); all.Children.Add(head); all.Children.Add(note); all.Children.Add(body); to.Children.Add(card);
            WrapPanel two = Get<WrapPanel>("MouseLayers"); string layersFor = null; rows.Add(delegate
            {
                int[] ids = Ids_; MouseSheet sheet = Commanding ? Choices : new MouseSheet(); bool layered = HasMouse && sheet.Second.Count > 0; foreach (Duty d in sheet.Duties.Values) layered |= HasMouse && d.Kind == "shift"; if (!layered && tier == 1) { tier = 0; Fold(); } string layers = layered + "|" + tier;
                if (layers != layersFor) { layersFor = layers; two.Children.Clear(); string[] of = { Lang.T("Normal"), Lang.T("Segunda camada") }; for (int i = 0; i < 2 && layered; i++) { int n = i; Button b = Chip(of[i], delegate { tier = n; Fold(); DeskFill(); }); Pill(b, tier == i); two.Children.Add(b); } }
                bool open = HasMouse && device == "mouse" && wiring != 0 && Array.IndexOf(ids, wiring) >= 0; card.Visibility = If(open || HasMouse && device == "mouse" && !string.IsNullOrEmpty(deskNote)); head.Visibility = body.Visibility = If(open); wired = open ? card : null; string key = !open ? "" : string.Join(",", Array.ConvertAll<int, string>(ids, delegate(int v) { return v.ToString(); })) + "|" + scope + "|" + wiring + "|" + dutyKind + "|" + tier + "|" + DutyOf(sheet, wiring) + "|" + string.Join(",", desk.Macros.ConvertAll<string>(delegate(Tape t) { return t.Name; }).ToArray());
                if (key == buttonsFor) return; buttonsFor = key; Glide.Clear(body); if (!open) return; title.Text = ButtonName(wiring) + Lang.T(": o que ele faz"); about.Text = Tied(tier == 1 ? Lang.T("Enquanto o botão da segunda camada está preso.") : Lang.T("Um toque já vale. O que não é clique funciona com o Box Box aberto.")); Working_(body, wiring, ids[0] < 0x50 ? ids.Length : 0);
            });
        }

        // ---- one light for everything
        /// Whether this device follows the light of the desk: one switch, beside its own drawing.
        CheckBox Follow_(Func<string> name, bool shy)
        {
            Action<bool> was = after; after = delegate { }; CheckBox c = Switch(Lang.T("Mesma luz da mesa"), Lang.T("Segue o efeito do teclado, na mesma cor e ao mesmo tempo."), delegate { return config.Match && config.On && Taste_(name(), shy).On; }, delegate(bool v)
            {
                string to = name(); if (v && !config.Match) { string other = shy ? mouseNow.Name : Blue.Called; if (!string.IsNullOrEmpty(other)) { LampTaste o = Taste_(other, !shy).Copy(); o.On = false; config.Lamps[other] = o; } /* only the one that was asked for starts to follow */ config.Match = true; } if (v) config.On = true; LampTaste n = Taste_(to, shy).Copy(); n.On = v; n.Repair(); config.Lamps[to] = n; Changed(false); Show(); DeskFill();
            }); after = was; return c;
        }

        // ---- how the microphone hears
        /// The four ways of hearing, each drawn as it is: the point is the microphone and the shape is where the sound comes from.
        FrameworkElement Hearing_(string[] about, Func<int> now, Action<int> set)
        {
            string[] names = { Lang.T("Cardioide"), "Omni", Lang.T("Dois lados"), Lang.T("Estéreo") }, shapes = { "M30,40 C26,28 8,24 8,42 C8,60 22,66 30,66 C38,66 52,60 52,42 C52,24 34,28 30,40 Z", "M30,8 A28,28 0 1 1 29.9,8 Z", "M30,36 C14,30 12,4 30,4 C48,4 46,30 30,36 C14,42 12,68 30,68 C48,68 46,42 30,36 Z", "M27,36 C24,22 2,18 2,36 C2,54 24,50 27,36 Z M33,36 C36,22 58,18 58,36 C58,54 36,50 33,36 Z" }; Point[] mic = { new Point(30, 40), new Point(30, 36), new Point(30, 36), new Point(30, 36) };
            UniformGrid g = new UniformGrid(); g.Rows = 1; g.Margin = new Thickness(-14, 2, -6, 0); List<Button> all = new List<Button>(); List<Path> drawn = new List<Path>();
            for (int i = 0; i < 4; i++)
            {
                int n = i; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(12, 10, 10, 11); b.Margin = new Thickness(2, 0, 2, 0); StackPanel s = new StackPanel(); Canvas c = new Canvas(); c.Width = 60; c.Height = 72; c.HorizontalAlignment = HorizontalAlignment.Left; Path p = Drawn(shapes[i], null, null, 2); drawn.Add(p); c.Children.Add(p); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 8; dot.SetResourceReference(Shape.FillProperty, "Text"); Canvas.SetLeft(dot, mic[i].X - 4); Canvas.SetTop(dot, mic[i].Y - 4); c.Children.Add(dot); s.Children.Add(c);
                TextBlock t = Label_(names[i], 14.5), m = Small(about[i]); t.Margin = new Thickness(0, 8, 0, 2); m.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); s.Children.Add(m); b.Content = s; b.VerticalContentAlignment = VerticalAlignment.Top; AutomationProperties.SetName(b, names[i] + ". " + about[i]); b.Click += delegate { set(n); }; all.Add(b); g.Children.Add(b);
            }
            rows.Add(delegate { int at = now(); for (int i = 0; i < 4; i++) { bool on = i == at; if (on) all[i].SetResourceReference(Control.BackgroundProperty, "Chosen"); else all[i].ClearValue(Control.BackgroundProperty); drawn[i].SetResourceReference(Shape.StrokeProperty, on ? "Text" : "SoftText"); if (on) drawn[i].SetResourceReference(Shape.FillProperty, "Track"); else drawn[i].Fill = Brushes.Transparent; AutomationProperties.SetItemStatus(all[i], on ? Lang.T("Escolhido") : ""); } }); return g;
        }
    }
}
