using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace BoxBox
{
    /// The window: the chosen device of the desk, big. The mouse has the name and the work of each button tied to the button by a line, and each one is
    /// pressed right there; the microphone shows how it hears; the keyboard is pressed to turn its light on and off.
    sealed partial class Ui
    {
        // The parts of the drawing from the top: the left side has the wheel, the left click and the two of the thumb, which are seen from there; the right one has the right click and the buttons with no place in the drawing.
        static readonly int[] partSlot = { 1, 5, 0, 2, 3 }; const double TagHigh = 48;
        static readonly Brush tieInk = new SolidColorBrush(Color.FromRgb(140, 142, 154)); /* seen over the dark mouse and over a white page */ string mapFor; readonly Dictionary<int, Button> tags = new Dictionary<int, Button>(); readonly Dictionary<int, Polyline> ties = new Dictionary<int, Polyline>(); readonly List<Ellipse> dots = new List<Ellipse>(); readonly List<Point> dotAt = new List<Point>(), tieAt = new List<Point>(); readonly List<Polyline> tieList = new List<Polyline>();
        /// Which place each button gets; the ones with no place in the drawing come back in the list, in the order of the mouse.
        internal static List<int> Placed(int[] ids, Dictionary<int, int> slots)
        {
            List<int> left = new List<int>(ids ?? new int[0]); for (int p = 0; p < partSlot.Length; p++) { int id = PartId(p, ids); if (id == 0) continue; slots[id] = partSlot[p]; left.Remove(id); } return left;
        }
        /// The three parts of the keyboard as an effect has them at one moment, for a picture that does not move: the colours that pass, each in its place.
        static Rgb[] Still_(EffectInfo e, EffectSettings s)
        {
            Only(); if (e.Id == "wave" || e.Id == "keys") return new Rgb[] { Rgb.Hsv(.96, .82, 1), Rgb.Hsv(.12, .9, 1), Rgb.Hsv(.52, .8, 1) }; List<Rgb> l = new List<Rgb>(); Rgb c; foreach (string x in s.Colors) if (Rgb.TryHex(x, out c)) l.Add(c); if (l.Count == 0) l.Add(Rgb.Hsv(.12, .9, 1)); return new Rgb[] { l[0], l[1 % l.Count], l[2 % l.Count] };
        }
        void WireStage()
        {
            deskShow.Add(StageKeys_); deskShow.Add(Map_); ((FrameworkElement)((FrameworkElement)Get<Grid>("StageMouse").Parent).Parent).SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) Map_(); }; Get<Grid>("StageMic").SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) MicWide_(e.NewSize.Width); }; Sway_(); Get<ScrollViewer>("DeskPage").SizeChanged += delegate(object o, SizeChangedEventArgs e) { if (e.WidthChanged) Show_(); };
        }
        /// The devices in a row over the chosen one: beside it they left the lower half of their column with nothing in it.
        void Rail_(int many)
        {
            UniformGrid rail = Get<UniformGrid>("DeskRail"); rail.Visibility = If(many > 1); rail.Columns = 0; rail.Rows = 1;
        }
        void StageKeys_()
        {
            bool off = !config.On; boardBig.ToolTip = off ? Lang.T("Toque no teclado para acender.") : Lang.T("Toque no teclado para apagar."); Get<TextBlock>("EffectName").Text = off ? Lang.T("Luz apagada") : Info.Name; Get<TextBlock>("EffectText").Text = off ? Lang.T("Toque no teclado para acender.") : Info.Description; Get<StackPanel>("LightMore").Visibility = If(!off);
            /* the effects with colours of their own fill the left side, and what is the same for all of them goes to the other one */ StackPanel card = Get<StackPanel>("LightCard"), to = Get<StackPanel>(!off && Get<StackPanel>("ColorBox").Visibility == Visibility.Visible ? "LightRight" : "LightLeft"), at = card.Parent as StackPanel; if (at != to) { at.Children.Remove(card); to.Children.Add(card); } /* with few settings of its own, how smooth it runs goes under the ones that follow, so that both sides end near each other */ StackPanel pace = Get<StackPanel>("PaceBox"), side = to.Name == "LightLeft" ? Get<StackPanel>("LightRight") : Get<StackPanel>("SpeedBox").Visibility == Visibility.Visible ? card : Get<StackPanel>("LightLeft"), was = pace.Parent as StackPanel; if (was != side) { was.Children.Remove(pace); side.Children.Add(pace); }
        }
        /// The mouse with its buttons around it, as big as the card lets it be. Built again only when what is written in it changed; the light on what is held down follows every reading.
        void Map_()
        {
            Canvas map = Get<Canvas>("MouseMap"); bool has = HasMouse; int[] ids = has ? Ids_ : new int[0]; MouseSheet sheet = Commanding ? Choices : new MouseSheet(); Func<int, string> does = delegate(int v) { return tier == 0 ? DutyOf(sheet, v) : sheet.Second.ContainsKey(v.ToString()) ? sheet.For(v, true).Say() : Lang.T("O mesmo da primeira"); };
            double all = StageRoom_(); if (all < 100) all = 1150; string key = has + "|" + Math.Round(all / 8) + "|" + string.Join(",", Array.ConvertAll<int, string>(ids, delegate(int v) { return v + does(v); }));
            if (key != mapFor)
            {
                mapFor = key; map.Children.Clear(); tags.Clear(); ties.Clear(); dots.Clear(); dotAt.Clear(); tieAt.Clear(); tieList.Clear(); double tag = all < 900 ? 150 : 186, wide = has ? Math.Max(330, Math.Min(620, all - 2 * tag - 8)) : Math.Min(520, all * .5), high = wide * 560 / 760, room = has ? Math.Min(1080, all) : wide, from = Math.Round((room - wide) / 2), top = Math.Round(-high * .13);
                map.Width = room; map.Height = Math.Round(high * .84); mouseBig.Width = wide; mouseBig.Height = high; Canvas.SetTop(mouseBig, top); Canvas.SetLeft(mouseBig, from); map.Children.Add(mouseBig); StageDials_(all);
                Dictionary<int, int> slots = new Dictionary<int, int>(); List<int> over = Placed(ids, slots); double step = Math.Max(TagHigh + 2, (map.Height - 20) / 4.6), leftAt = 0, rightAt = room - tag; Func<int, Point> at = delegate(int slot) { return slot < 5 ? new Point(leftAt, slot * step) : new Point(rightAt, 0); };
                for (int p = 0; p < partIds.Length && has; p++)
                {
                    int id = PartId(p, ids); if (id == 0) continue; Point to = Mouse3.At(p, wide, high), o = at(slots[id]); to.Offset(from, top); bool left = slots[id] < 5; double edge = left ? leftAt + tag : rightAt, y = o.Y + TagHigh / 2;
                    Polyline l = new Polyline(); l.Points.Add(new Point(edge, y)); l.Points.Add(new Point(edge + (left ? 14 : -14), y)); l.Points.Add(to); l.StrokeThickness = 1.5; l.IsHitTestVisible = false; ties[id] = l; tieList.Add(l); tieAt.Add(to); map.Children.Add(l); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 7; dot.IsHitTestVisible = false; dot.Fill = tieInk; Canvas.SetLeft(dot, to.X - 3.5); Canvas.SetTop(dot, to.Y - 3.5); dots.Add(dot); dotAt.Add(to); map.Children.Add(dot);
                }
                foreach (int x in ids) { int id = x; if (!slots.ContainsKey(id)) continue; Button b = Tag_(id, does(id), slots[id] < 5, tag); Point o = at(slots[id]); Canvas.SetLeft(b, o.X); Canvas.SetTop(b, o.Y); map.Children.Add(b); }
                /* where the others are changes from one mouse to another: they are said to be out of the drawing instead of pointing at a guess */ int side = Math.Min(over.Count, (int)((map.Height - step - 26) / (TagHigh + 2))); if (over.Count > 0 && side > 0) { TextBlock h = Small(slots.Count > 0 ? Lang.T("Fora do desenho") : Lang.T("Botões deste mouse")); h.Width = tag - 10; h.TextTrimming = TextTrimming.CharacterEllipsis; Canvas.SetLeft(h, rightAt + 10); double y = map.Height - side * (TagHigh + 2); Canvas.SetTop(h, y - 24); map.Children.Add(h); for (int i = 0; i < side; i++) { Button b = Tag_(over[i], does(over[i]), false, tag); Canvas.SetLeft(b, rightAt); Canvas.SetTop(b, y + i * (TagHigh + 2)); map.Children.Add(b); } }
                WrapPanel more = Get<WrapPanel>("MouseMore"); more.Children.Clear(); for (int i = Math.Max(0, side); i < over.Count; i++) { Button b = Tag_(over[i], does(over[i]), false, tag); b.Margin = new Thickness(0, 0, 8, 6); more.Children.Add(b); } more.Visibility = If(more.Children.Count > 0);
            }
            foreach (KeyValuePair<int, Button> t in tags) { bool down = mouseNow.Down != null && Array.IndexOf(mouseNow.Down, t.Key) >= 0, open = t.Key == wiring; if (down || open) t.Value.SetResourceReference(Control.BackgroundProperty, "Chosen"); else t.Value.ClearValue(Control.BackgroundProperty); AutomationProperties.SetItemStatus(t.Value, open ? Lang.T("Escolhido") : ""); }
            foreach (KeyValuePair<int, Polyline> t in ties) { bool open = t.Key == wiring; t.Value.Stroke = open ? new SolidColorBrush(Face.Of(Palette.Get(config.Palette).For(true).Accent)) : tieInk; }
            List<int> levels = new List<int>(Choices.Levels); levels.Sort(); mouseBig.Step(!has ? 0 : Math.Min(5, levels.IndexOf(mouseNow.Dpi) + 1));
        }
        // ---- the mouse in the drawing goes a little where the hand goes
        readonly DispatcherTimer sway = new DispatcherTimer(DispatcherPriority.Render); double swayX, swayY, swayVx, swayVy, pullX, pullY; Point swayWas; bool swayHas;
        /// How far one more moment takes it: pulled by the hand, brought back by a spring. Never farther than what leaves the lines on their buttons.
        internal static double Sway(double at, ref double speed, double pull) { speed = (speed + (pull - at) * .16) * .74; at += speed; return Math.Max(-9, Math.Min(9, at)); }
        void Sway_()
        {
            TranslateTransform go = new TranslateTransform(); mouseBig.RenderTransform = go; sway.Interval = TimeSpan.FromMilliseconds(16); Action place = delegate { go.X = swayX; go.Y = swayY; for (int i = 0; i < tieList.Count; i++) { Point p = new Point(tieAt[i].X + swayX, tieAt[i].Y + swayY); tieList[i].Points[2] = p; Canvas.SetLeft(dots[i], p.X - 3.5); Canvas.SetTop(dots[i], p.Y - 3.5); } };
            sway.Tick += delegate { pullX *= .82; pullY *= .82; swayX = Sway(swayX, ref swayVx, pullX); swayY = Sway(swayY, ref swayVy, pullY); if (Math.Abs(swayX) + Math.Abs(swayY) + Math.Abs(swayVx) + Math.Abs(swayVy) < .05 || page != "desk" || device != "mouse") { swayX = swayY = swayVx = swayVy = pullX = pullY = 0; sway.Stop(); } place(); };
            Window.PreviewMouseMove += delegate(object o, System.Windows.Input.MouseEventArgs e) { if (page != "desk" || device != "mouse" || !Glide.On) { swayHas = false; return; } Point p = e.GetPosition(Window); if (swayHas && (p.X != swayWas.X || p.Y != swayWas.Y)) { pullX = Math.Max(-14, Math.Min(14, pullX + (p.X - swayWas.X) * .5)); pullY = Math.Max(-14, Math.Min(14, pullY + (p.Y - swayWas.Y) * .5)); if (!sway.IsEnabled) sway.Start(); } swayWas = p; swayHas = true; };
        }
        /// The three things a mouse is measured by, side by side; with less room the battery goes under the other two.
        void StageDials_(double all)
        {
            Grid g = Get<Grid>("MouseDials"); g.Visibility = If(HasMouse); bool thin = all < 980; if (g.Tag is bool && (bool)g.Tag == thin) return; g.Tag = thin; g.ColumnDefinitions.Clear(); foreach (double w in thin ? new double[] { 1, 1.08 } : new double[] { 1.12, 1.06, .82 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); for (int i = 0; i < g.Children.Count; i++) { FrameworkElement f = (FrameworkElement)g.Children[i]; bool under = thin && i == 2; Grid.SetColumn(f, under ? 0 : i); Grid.SetRow(f, under ? 1 : 0); Grid.SetColumnSpan(f, under ? 2 : 1); f.Margin = new Thickness(i == 0 || under ? 10 : 24, under ? 14 : 0, i == 2 || thin && i == 1 ? 10 : 24, 0); }
        }
        /// The room inside the card. The stage itself does not say it: once the drawing was laid wide, it never gets narrower than the drawing.
        double StageRoom_() { Border card = (Border)((FrameworkElement)Get<Grid>("StageMouse").Parent).Parent; return card.ActualWidth - card.Padding.Left - card.Padding.Right - card.BorderThickness.Left - card.BorderThickness.Right; }
        readonly List<FrameworkElement> micSlides = new List<FrameworkElement>(); /* the two of the stage: beside their names, or with less room both under them */
        void MicWide_(double all) { foreach (FrameworkElement f in micSlides) f.Width = all < 980 ? 240 : 184; Grid g = Get<Grid>("StageMic"); bool has = micName != null; double mid = !has ? 1 : all < 980 ? .78 : .86; g.ColumnDefinitions[0].Width = new GridLength(has ? 1 : .12, GridUnitType.Star); g.ColumnDefinitions[1].Width = new GridLength(mid, GridUnitType.Star); Border big = Get<Border>("MicBig"); big.Height = has ? 440 : 330; big.Margin = new Thickness(0, has ? -34 : 6, 0, has ? 0 : 6); }
        /// The name of a button and what it does; pressing it opens the works right under the drawing.
        Button Tag_(int id, string does, bool right, double wide)
        {
            Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(10, 4, 10, 5); b.Width = wide; b.Height = TagHigh; StackPanel s = new StackPanel(); TextBlock n = Brief_(ButtonName(id)), d = Label_(does, 14); foreach (TextBlock t in new TextBlock[] { n, d }) { t.TextAlignment = right ? TextAlignment.Right : TextAlignment.Left; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Width = wide - 20; s.Children.Add(t); } b.Content = s; b.ToolTip = ButtonName(id) + ": " + does; AutomationProperties.SetName(b, Lang.T("Trocar") + ": " + ButtonName(id) + ", " + does); b.Click += delegate { Wire_(id); };
            int part = -1; for (int p = 0; p < partIds.Length; p++) if (PartId(p, Ids_) == id) part = p; b.MouseEnter += delegate { overPart = part; PaintParts(); }; b.MouseLeave += delegate { overPart = -1; PaintParts(); }; tags[id] = b; return b;
        }
        /// A mouse of another maker, or none that can be talked to: the drawing still answers to the hand, the rate is measured, and here is where the rest is.
        FrameworkElement BareDesk_()
        {
            StackPanel s = new StackPanel(); string[] w = MouseBlank(new MouseState { Where = "none" }); TextBlock t = Large_(w[0], 20), real = Small(""); t.TextWrapping = real.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); Action<FrameworkElement> row = delegate(FrameworkElement f) { if (s.Children.Count > 1) s.Children.Add(Rule()); s.Children.Add(f); };
            FrameworkElement rate = Line__(Glyph__("\uE9D9"), Lang.T("Taxa do mouse que está na sua mão"), " ", null); foreach (TextBlock x in Under__(rate)) if (x.Text == " ") bareRate = x; rate.Margin = new Thickness(0, 14, 0, 9); row(rate); row(Line__(Glyph__("\uE962"), Lang.T("No cabo ou no receptor"), Lang.T("Ligue na USB, e ele aparece aqui sozinho."), null)); row(Line__(Glyph__("\uE702"), Lang.T("Por Bluetooth"), Lang.T("Só os que falam a língua da marca por ele."), Act(Lang.T("Ver no Windows"), delegate { Settings_("ms-settings:bluetooth"); }))); row(Line__(Glyph__("\uE713"), Lang.T("Mouse de outra marca"), Lang.T("Velocidade e botões ficam no Windows."), Act(Lang.T("Abrir"), delegate { Settings_("ms-settings:mousetouchpad"); }))); RateSay_(); return s;
        }
        TextBlock bareRate, dialRate;
        static List<TextBlock> Under__(DependencyObject o) { List<TextBlock> l = new List<TextBlock>(); foreach (object c in LogicalTreeHelper.GetChildren(o)) { TextBlock t = c as TextBlock; if (t != null) l.Add(t); else if (c is DependencyObject) l.AddRange(Under__((DependencyObject)c)); } return l; }
        /// What was counted, in the place that is being seen.
        void RateSay_()
        {
            bool moving = false; int got = example ? 996 : polls.Read(out moving); string say = Tied(mouseNow.Where == "asleep" ? "" : got > 0 ? (moving ? Lang.T("Medindo agora: ") : Lang.T("Medida na sua mão: ")) + got.ToString("#,0", Lang.Culture) + " Hz." : moving ? Lang.T("Continue mexendo para medir.") : Lang.T("Mexa o mouse rápido para medir de verdade.")); foreach (TextBlock t in new TextBlock[] { dialRate, bareRate }) if (t != null && t.Text != say) t.Text = say;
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
            UniformGrid g = new UniformGrid(); g.Rows = 1; g.Margin = new Thickness(0, 2, 0, 0); List<Button> all = new List<Button>(); List<Border> frames = new List<Border>(); List<Path> drawn = new List<Path>();
            for (int i = 0; i < 4; i++)
            {
                int n = i; Button b = new Button(); b.Style = (Style)Window.Resources["Row"]; b.Padding = new Thickness(12, 10, 10, 11); Border frame = new Border(); frame.CornerRadius = new CornerRadius(14); frame.BorderThickness = new Thickness(1.5); frame.Margin = new Thickness(3, 0, 3, 0); frame.Child = b; frames.Add(frame); StackPanel s = new StackPanel(); Canvas c = new Canvas(); c.Width = 60; c.Height = 72; c.HorizontalAlignment = HorizontalAlignment.Left; Path p = Drawn(shapes[i], null, null, 2); drawn.Add(p); c.Children.Add(p); Ellipse dot = new Ellipse(); dot.Width = dot.Height = 8; dot.SetResourceReference(Shape.FillProperty, "Text"); Canvas.SetLeft(dot, mic[i].X - 4); Canvas.SetTop(dot, mic[i].Y - 4); c.Children.Add(dot); s.Children.Add(c);
                TextBlock t = Label_(names[i], 14.5), m = Small(about[i]); t.Margin = new Thickness(0, 8, 0, 2); m.TextWrapping = TextWrapping.Wrap; s.Children.Add(t); s.Children.Add(m); b.Content = s; b.VerticalContentAlignment = VerticalAlignment.Top; AutomationProperties.SetName(b, names[i] + ". " + about[i]); b.Click += delegate { set(n); }; all.Add(b); g.Children.Add(frame);
            }
            rows.Add(delegate { int at = now(); for (int i = 0; i < 4; i++) { bool on = i == at; if (on) { all[i].SetResourceReference(Control.BackgroundProperty, "Chosen"); frames[i].SetResourceReference(Border.BorderBrushProperty, "Accent"); } else { all[i].ClearValue(Control.BackgroundProperty); frames[i].BorderBrush = Brushes.Transparent; } drawn[i].SetResourceReference(Shape.StrokeProperty, on ? "Text" : "SoftText"); if (on) drawn[i].SetResourceReference(Shape.FillProperty, "Track"); else drawn[i].Fill = Brushes.Transparent; AutomationProperties.SetItemStatus(all[i], on ? Lang.T("Escolhido") : ""); } }); return g;
        }
    }
}
