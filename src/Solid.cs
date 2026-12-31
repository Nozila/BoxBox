using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BoxBox
{
    /// A thing of the desk drawn as a solid: what it looks like with no light of its own comes ready, and over it go its lights and the parts that move, each one a layer that only changes how much
    /// of it is seen. Where the layers go is in a list that comes with them: tools/mesa makes all of it from the shape.
    public abstract class Solid : FrameworkElement
    {
        /// One layer: its picture, and where it goes, in parts of the whole.
        internal sealed class Layer { public BitmapSource Picture; public Rect At; public byte[] Pixels; }
        static readonly Dictionary<string, Layer> loaded = new Dictionary<string, Layer>(); static Dictionary<string, double[]> places;
        internal static Stream Open(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream("mesa-" + name); }
        /// Lines of "name x y wide high", and of "point x y".
        internal static double[] Place(string name)
        {
            if (places == null) { places = new Dictionary<string, double[]>(); using (Stream s = Open("lugares.txt")) if (s != null) using (StreamReader r = new StreamReader(s)) for (string l = r.ReadLine(); l != null; l = r.ReadLine()) { string[] p = l.Split(' '); if (p.Length > 2) places[p[0]] = Array.ConvertAll<string, double>(new List<string>(p).GetRange(1, p.Length - 1).ToArray(), delegate(string v) { return double.Parse(v, CultureInfo.InvariantCulture); }); } }
            double[] at; return places.TryGetValue(name, out at) ? at : null;
        }
        internal static Layer Get(string name)
        {
            Layer l; if (loaded.TryGetValue(name, out l)) return l; double[] at = Place(name); using (Stream s = Open(name + ".png")) { if (s == null || at == null) return loaded[name] = null; BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze(); return loaded[name] = new Layer { Picture = b, At = new Rect(at[0], at[1], at[2], at[3]) }; }
        }
        /// Whether the picture has something at this point, in parts of the whole.
        internal static bool Hits(string name, Point p)
        {
            Layer l = Get(name); if (l == null || !l.At.Contains(p)) return false; if (l.Pixels == null) { FormatConvertedBitmap f = new FormatConvertedBitmap(l.Picture, PixelFormats.Bgra32, null, 0); l.Pixels = new byte[f.PixelWidth * f.PixelHeight * 4]; f.CopyPixels(l.Pixels, f.PixelWidth * 4, 0); }
            int w = l.Picture.PixelWidth, h = l.Picture.PixelHeight, x = Math.Min(w - 1, (int)((p.X - l.At.X) / l.At.Width * w)), y = Math.Min(h - 1, (int)((p.Y - l.At.Y) / l.At.Height * h)); return l.Pixels[(y * w + x) * 4 + 3] > 90;
        }

        readonly VisualCollection all; readonly Dictionary<string, DrawingVisual> of = new Dictionary<string, DrawingVisual>(); readonly Dictionary<string, double> now = new Dictionary<string, double>(), to = new Dictionary<string, double>(); readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); protected Size Seen; protected readonly double Shape; /* how wide for each measure of height */ bool built;
        protected Solid(double shape) { Shape = shape; all = new VisualCollection(this); timer.Interval = TimeSpan.FromMilliseconds(16); timer.Tick += delegate { Step(); }; IsVisibleChanged += delegate { if (!IsVisible) { timer.Stop(); foreach (string k in new List<string>(to.Keys)) { now[k] = to[k]; of[k].Opacity = to[k]; } } }; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }
        /// A layer over the ones that are already there. ink: a light, drawn in this colour through the picture.
        protected void Put(string name, string picture, Brush ink, double seen) { DrawingVisual v = new DrawingVisual(); v.Opacity = seen; of[name] = v; now[name] = to[name] = seen; all.Add(v); pictures.Add(new object[] { name, picture, ink }); }
        readonly List<object[]> pictures = new List<object[]>();
        protected void Paint(string name, Action<DrawingContext, Size> draw) { DrawingVisual v; if (!of.TryGetValue(name, out v)) { v = new DrawingVisual(); of[name] = v; now[name] = to[name] = 1; all.Add(v); } if (Seen.Width > 0) using (DrawingContext d = v.RenderOpen()) draw(d, Seen); }
        /// How much of a layer is seen: goes there in a moment, or at once when nobody would see it going.
        protected void Show(string name, double seen) { double was; if (!to.TryGetValue(name, out was) || Math.Abs(was - seen) < .004) return; to[name] = seen; if (!IsVisible || !SystemParameters.ClientAreaAnimation || !Glide.On) { now[name] = seen; of[name].Opacity = seen; return; } if (!timer.IsEnabled) timer.Start(); }
        /// Lights up and sinks at once, and goes back slower.
        void Step() { bool more = false; foreach (string k in new List<string>(to.Keys)) { double a = now[k], b = to[k]; if (a == b) continue; a += (b - a) * (b > a ? .55 : .26); if (Math.Abs(a - b) < .01) a = b; else more = true; now[k] = a; of[k].Opacity = a; } if (!more) timer.Stop(); }
        protected override Size MeasureOverride(Size room) { double w = double.IsInfinity(room.Width) ? 300 : room.Width, h = w / Shape; if (!double.IsInfinity(room.Height) && h > room.Height) { h = room.Height; w = h * Shape; } return new Size(w, h); }
        protected override Size ArrangeOverride(Size size) { if (built && Math.Abs(size.Width - Seen.Width) < .5 && Math.Abs(size.Height - Seen.Height) < .5) return size; built = true; Seen = size; foreach (object[] p in pictures) { Layer l = Get((string)p[1]); using (DrawingContext d = of[(string)p[0]].RenderOpen()) { if (l == null) continue; Rect r = new Rect(l.At.X * size.Width, l.At.Y * size.Height, l.At.Width * size.Width, l.At.Height * size.Height); Brush ink = p[2] as Brush; if (ink == null) { d.DrawImage(l.Picture, r); continue; } ImageBrush mask = new ImageBrush(l.Picture); mask.Stretch = Stretch.Fill; mask.Freeze(); d.PushOpacityMask(mask); d.DrawRectangle(ink, null, r); d.Pop(); } } Drawn(); return size; }
        protected virtual void Drawn() { }
        protected override int VisualChildrenCount { get { return all == null ? 0 : all.Count; } } protected override Visual GetVisualChild(int i) { return all[i]; }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }
        protected Point Part(Point p) { return Seen.Width < 1 ? new Point(-1, -1) : new Point(p.X / Seen.Width, p.Y / Seen.Height); }
    }

    /// The mouse. Its parts, in this order: left, right, wheel, forward and back.
    public sealed class Mouse3 : Solid
    {
        internal static readonly string[] Points = { "ponto-esquerdo", "ponto-direito", "ponto-roda", "ponto-avancar", "ponto-voltar" }; readonly SolidColorBrush light = new SolidColorBrush(), chosen = new SolidColorBrush(), step = new SolidColorBrush(Colors.White); int turn, steps, over = -1, open = -1; readonly bool[] down = new bool[5];
        public Mouse3() : base(760.0 / 560)
        {
            Put("base", "mouse", null, 1); for (int i = 1; i < 3; i++) Put("roda" + i, "mouse-roda" + i, null, 0); for (int i = 0; i < 5; i++) Put("baixo" + i, "mouse-baixo" + i, null, 0); Put("luz", "mouse-luz", light, 1); for (int i = 0; i < 5; i++) { Put("passo" + i, "mouse-passo" + i, step, 0); Put("sobre" + i, "mouse-parte" + i, Brushes.White, 0); Put("aberto" + i, "mouse-parte" + i, chosen, 0); }
        }
        /// Where a part is in the drawing, in its own measures.
        internal static Point At(int part, double wide, double high) { double[] p = Place(Points[part]); return p == null ? new Point(wide / 2, high / 2) : new Point(p[0] * wide, p[1] * high); }
        internal int Find(Point p) { p = Part(p); foreach (int i in new int[] { 2, 3, 4, 0, 1 }) if (Hits("mouse-parte" + i, p)) return i; return -1; }
        internal void Lit(Color c) { bool on = c != Unlit_.Out; if (on) light.Color = c; step.Color = on ? c : Colors.White; Show("luz", on ? .92 : 0); }
        internal void Accent(Color c) { chosen.Color = c; }
        /// The little marks behind the wheel: how far up the list of sensitivities the mouse is now. 0 = it did not say.
        internal void Step(int many) { if (many == steps) return; steps = many; for (int i = 0; i < 5; i++) Show("passo" + i, i < many ? .95 : 0); }
        internal void Down(int part, bool on) { if (down[part] == on) return; down[part] = on; Show("baixo" + part, on ? 1 : 0); Look(part); }
        internal void Over(int part) { if (over == part) return; int was = over; over = part; if (was >= 0) Look(was); if (part >= 0) Look(part); }
        internal void Open(int part) { if (open == part) return; int was = open; open = part; if (was >= 0) Show("aberto" + was, 0); if (part >= 0) Show("aberto" + part, .42); }
        void Look(int i) { Show("sobre" + i, down[i] ? .16 : over == i ? .13 : 0); }
        /// One notch of the wheel: the ridges go on to their next place.
        internal void Turn(bool ahead) { turn = (turn + (ahead ? 1 : 2)) % 3; for (int i = 1; i < 3; i++) Show("roda" + i, turn == i ? 1 : 0); }
    }

    /// The microphone: the level climbs in the slots of the body, the ring around the button says whether it hears, and on the table is the shape of where the sound comes from.
    public sealed class Mic3 : Solid
    {
        internal const int Slots = 10; const double Far = 8.2; readonly SolidColorBrush level = new SolidColorBrush(), ring = new SolidColorBrush(); int shape = -2; double loud; bool dark = true;
        public Mic3() : base(560.0 / 760) { Paint("mesa", delegate { }); Put("base", "mic", null, 1); Put("baixo", "mic-botao", null, 0); Put("anel", "mic-luz", ring, 1); for (int i = 0; i < Slots; i++) Put("nivel" + i, "mic-nivel" + i, level, 0); }
        internal void Accent(Color c) { level.Color = c; }
        /// From 0 to 1. The slot where it ends is lit in part, so that it moves and does not jump.
        internal void Level(double v) { if (Math.Abs(v - loud) > .01) { loud = v; if (shape >= 0) Drawn(); } for (int i = 0; i < Slots; i++) Show("nivel" + i, Math.Max(0, Math.Min(1, v * Slots - i))); }
        internal void Lit(Color c) { bool on = c != Unlit_.Out; if (on) ring.Color = c; Show("anel", on ? .92 : 0); }
        internal void Mute(bool on) { Show("baixo", on ? 1 : 0); }
        internal bool Knob(Point p) { return Hits("mic-botao", Part(p)); }
        /// 0 the front, 1 all around, 2 front and back, 3 left and right; -1 for the ones that do not say. on: whether what is under is dark.
        internal void Hears(int which, bool on) { if (which == shape && dark == on) return; shape = which; dark = on; Drawn(); }
        /// How far it hears in each direction, 1 being the farthest. Zero is the front.
        internal static double Reach(int which, double a) { double c = Math.Cos(a), s = Math.Sin(a); return which == 0 ? .08 + .92 * (1 + c) / 2 : which == 1 ? .86 : which == 2 ? .06 + .94 * c * c : .06 + .94 * s * s; }
        protected override void Drawn()
        {
            Paint("mesa", delegate(DrawingContext d, Size size)
            {
                double[] eye = Place("olho"), f = Place("frente"), r = Place("direita"), u = Place("cima"); if (shape < 0 || eye == null || f == null || r == null || u == null) return; Func<double, double, Point> see = delegate(double x, double y) { double a = x - eye[0], b = y - eye[1], c = -eye[2], z = a * f[0] + b * f[1] + c * f[2], half = size.Height / 2 / eye[3]; return new Point((a * r[0] + b * r[1] + c * r[2]) / z * half + size.Width / 2, size.Height / 2 - (a * u[0] + b * u[1] + c * u[2]) / z * half); };
                Color ink = dark ? Colors.White : Colors.Black; Func<double, StreamGeometry> way = delegate(double far) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) for (int i = 0; i <= 120; i++) { double a = i * Math.PI / 60, q = Reach(shape, a) * far; Point p = see(q * Math.Sin(a), -q * Math.Cos(a)); if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, true); } g.Freeze(); return g; };
                Pen edge = new Pen(new SolidColorBrush(Color.FromArgb(110, ink.R, ink.G, ink.B)), 1.5); edge.Freeze(); d.DrawGeometry(new SolidColorBrush(Color.FromArgb(18, ink.R, ink.G, ink.B)), edge, way(Far)); /* the voice opens inside the shape, as far as it is loud */ if (loud > .02) d.DrawGeometry(new SolidColorBrush(Color.FromArgb(70, level.Color.R, level.Color.G, level.Color.B)), null, way(Far * Math.Min(1, loud)));
            });
        }
    }
    /// The sound that came in the last seconds, as one shape that goes by from right to left. Only what already reached this computer: nothing is recorded, only how loud it was.
    public sealed class Voice_ : FrameworkElement
    {
        const int Kept = 64; readonly double[] all = new double[Kept]; internal void Add(double v) { bool still = v == 0; for (int i = 0; i < Kept - 1; i++) { all[i] = all[i + 1]; still &= all[i] == 0; } all[Kept - 1] = v; if (!still || seen) InvalidateVisual(); seen = !still; } bool seen;
        /// For the pictures.
        internal void Sample() { for (int i = 0; i < Kept; i++) all[i] = Math.Max(0, .16 + .34 * Math.Sin(i * .42) * Math.Sin(i * .13) + .16 * Math.Sin(i * 1.3)); all[Kept - 1] = Decibel.Part(.22); InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, mid = h / 2; if (w < 20 || h < 8) return; Func<int, double> tall = delegate(int i) { return Math.Max(.9, Math.Min(1, all[i]) * (mid - 1)); }; double step = w / (Kept - 1); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(0, mid - tall(0)), true, true); for (int side = -1; side < 2; side += 2) for (int n = 1; n < Kept; n++) { int i = side < 0 ? n : Kept - 1 - n, was = side < 0 ? i - 1 : i + 1; if (side > 0 && n == 1) c.LineTo(new Point(w, mid + tall(Kept - 1)), false, false); double a = was * step, b = i * step, half = (a + b) / 2; c.BezierTo(new Point(half, mid + side * tall(was)), new Point(half, mid + side * tall(i)), new Point(b, mid + side * tall(i)), false, false); } } g.Freeze();
            LinearGradientBrush fade = new LinearGradientBrush(Color.FromArgb(70, 0, 0, 0), Colors.Black, 0); fade.Freeze(); d.PushOpacityMask(fade); d.DrawGeometry(TryFindResource("Accent") as Brush, null, g); d.Pop();
        }
    }
    /// How loud a sound is, in the measure of who works with it.
    static class Decibel
    {
        /// Decibels under the most the microphone can say; -90 for silence.
        internal static double Of(double peak) { return peak < .00003 ? -90 : Math.Max(-90, 20 * Math.Log10(peak)); }
        /// The same from 0 to 1, with the quiet half of a voice taking half of the room.
        internal static double Part(double peak) { return Math.Max(0, Math.Min(1, (Of(peak) + 60) / 60)); }
        internal const double Low = -30, High = -3; /* a voice up to here is lost in the noise of the room; from here on the tops are cut */
        internal static int Judge(double top) { return top <= -60 ? 0 : top < Low ? 1 : top < High ? 2 : 3; }
    }
    /// The ruler of the voice: what is too low, what is good and what bursts, with where it is now and the loudest of the last seconds.
    public sealed class Scale_ : FrameworkElement
    {
        double now, top = -1; internal void Put(double v, double most) { if (Math.Abs(v - now) < .004 && Math.Abs(most - top) < .004) return; now = v; top = most; InvalidateVisual(); }
        static readonly string[] names = { Lang.T("Baixo"), Lang.T("Bom"), Lang.T("Alto demais") };
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth; if (w < 60) return; double[] cut = { 0, (Decibel.Low + 60) / 60, (Decibel.High + 60) / 60, 1 }; cut[2] = Math.Min(cut[2], .86); Brush track = TryFindResource("Track") as Brush, soft = TryFindResource("SoftText") as Brush, ink = TryFindResource("Text") as Brush; Func<double, double> at = delegate(double v) { double real = (Decibel.High + 60) / 60; return (v <= real ? v / real * cut[2] : cut[2] + (v - real) / (1 - real) * (1 - cut[2])) * w; }; int zone = top < 0 ? -1 : top < cut[1] ? 0 : top < (Decibel.High + 60) / 60 ? 1 : 2; double end = at(now);
            for (int i = 0; i < 3; i++) { double a = (i == 0 ? 0 : at(i == 1 ? cut[1] : (Decibel.High + 60) / 60)) + (i > 0 ? 2 : 0), b = i == 2 ? w : at(i == 0 ? cut[1] : (Decibel.High + 60) / 60) - 2; d.DrawRoundedRectangle(track, null, new Rect(a, 0, Math.Max(1, b - a), 10), 3, 3); if (end > a) d.DrawRoundedRectangle(TryFindResource(i == 0 ? "Text" : i == 1 ? "Accent" : "Bad") as Brush, null, new Rect(a, 0, Math.Max(3, Math.Min(end, b) - a), 10), 3, 3); FormattedText t = new FormattedText(names[i], Lang.Culture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, zone == i ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), 12, zone == i ? ink : soft, VisualTreeHelper.GetDpi(this).PixelsPerDip); d.DrawText(t, new Point(i == 2 ? Math.Min(a, w - t.Width) : a, 17)); }
            if (top >= 0) { double x = Math.Max(1, Math.Min(w - 2, at(top))); d.DrawRoundedRectangle(ink, null, new Rect(x - 1.5, -3, 3, 16), 1.5, 1.5); }
        }
    }
    static class Unlit_ { internal static readonly Color Out = Color.FromArgb(0, 0, 0, 0); /* no light at all */ }
}
