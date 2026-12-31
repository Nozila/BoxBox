using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace BoxBox
{
    /// What lies behind the pages: the solid body of the window and, at the top, the art of the game that is the subject.
    /// Kept twice, in focus for the window and out of focus for what is made of glass.
    public static class Scene
    {
        public static BitmapSource Far, Frost, Plate; public static ImageBrush Frosted; public static event Action Changed;
        /// Part of the picture the window covers, 0..1.
        public static Rect Window = new Rect(0, 0, 1, 1); public static Size Pixels = new Size(1140, 780);
        const int W = 1200, H = 821, Tall = 474; static string shown; static bool night = true;
        public static Palette Wear = Palette.All[0]; static double Part(uint c, int shift) { return (c >> shift & 255) / 255.0; }
        /// picture: art of a game, or null when there is none.
        /// far: how much of the width has words over the art, 0..1.
        public static void Load(string picture, bool dark, double far = .47)
        {
            string key = Wear.Id + "|" + picture + "|" + dark + "|" + (picture == null ? 0 : far); if (key == shown) return; shown = key; night = dark; Skin skin = Wear.For(dark); double br = Part(skin.Body, 16), bg = Part(skin.Body, 8), bb = Part(skin.Body, 0); byte[] p = new byte[W * H * 4], a = null; int w = 0, h = 0;
            if (picture != null) try
            {
                BitmapSource b = Decode(picture, 0, Tall); if (b.PixelWidth < W) b = Decode(picture, W, 0); FormatConvertedBitmap c = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0); w = c.PixelWidth; h = c.PixelHeight; a = new byte[w * h * 4]; c.CopyPixels(a, w * 4, 0);
            }
            catch (Exception) { a = null; } // a picture that Windows cannot open is left out, never a reason to stop
            Random grain = new Random(7); int left = Math.Max(0, (w - W) / 2); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                double r = br, g = bg, b = bb, u = (double)x / W, v = (double)y / H;
                if (a != null) { if (y < Math.Min(h, Tall)) { int i = (y * w + Math.Min(w - 1, x + left)) * 4; double ar = a[i + 2] / 255.0, ag = a[i + 1] / 255.0, ab = a[i] / 255.0; Tone(ref ar, ref ag, ref ab, Math.Max(1 - Soft((u - far) / .25), .85 * (1 - Soft((y - 52) / 64.0))), dark); double k = 1 - Soft((y - Tall * .36) / (Tall * .64)); r += (ar - r) * k; g += (ag - g) * k; b += (ab - b) * k; } }
                else { double top = Math.Exp(-((u - .5) * (u - .5) * 3.2 + (v + .12) * (v + .12) * 7)) * (dark ? .075 : .75); r += (1 - r) * top; g += (1 - g) * top; b += (1 - b) * top; } /* one white light from above and nothing else: colour is kept for what means something, and for the art of a game */
                double n = (grain.NextDouble() - .5) / 255; int o = (y * W + x) * 4; p[o] = Byte(b + n); p[o + 1] = Byte(g + n); p[o + 2] = Byte(r + n); // the grain hides the steps of a dark gradient
            }
            Far = Make(p, W, H); Blur(p, W, H, 12); Frost = Make(p, W, H); Frosted = new ImageBrush(Frost); Frosted.Freeze(); Plate = Clear ? Make(Sheet(p, W, H, dark), W, H) : null; if (Changed != null) Changed();
        }
        /// Whoever turned the transparency of Windows off gets solid cards. Replaced by the tests.
        internal static Func<bool> Seen = delegate { try { object v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1); return !(v is int) || (int)v != 0; } catch (System.Security.SecurityException) { return true; } catch (IOException) { return true; } };
        static bool Clear { get { return Seen(); } }
        /// The glass of the cards, made once for the whole window: what is behind, well out of focus, lit from inside, with the grain of frosted glass. Its light has a ceiling, so that the soft words over it always read.
        internal static byte[] Sheet(byte[] from, int w, int h, bool dark)
        {
            byte[] p = (byte[])from.Clone(); Blur(p, w, h, 22); Random grain = new Random(11); for (int i = 0; i < p.Length; i += 4)
            {
                double b = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0; if (dark) { r = r * .92 + .042; g = g * .92 + .042; b = b * .92 + .044; } else { r = r * .42 + .57; g = g * .42 + .57; b = b * .42 + .575; }
                double l = .3 * r + .59 * g + .11 * b, to = dark ? l <= Knee ? l : Knee + (Most - Knee) * (1 - Math.Exp(-(l - Knee) / (Most - Knee))) : Math.Max(.93, l), k = to / Math.Max(.01, l), n = (grain.NextDouble() - .5) * 1.0 / 255; p[i] = Byte(b * k + n); p[i + 1] = Byte(g * k + n); p[i + 2] = Byte(r * k + n);
            }
            return p;
        }
        internal const double Knee = .135, Most = .205;
        static BitmapSource Decode(string file, int w, int h) { BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (w > 0) b.DecodePixelWidth = w; if (h > 0) b.DecodePixelHeight = h; b.UriSource = new Uri(file); b.EndInit(); return b; }
        static BitmapSource Make(byte[] p, int w, int h) { BitmapSource b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p, w * 4); b.Freeze(); return b; }
        static double Soft(double v) { v = v < 0 ? 0 : v > 1 ? 1 : v; return v * v * (3 - 2 * v); }
        /// Where there are words the brightness is squeezed so that they stay readable over any picture; elsewhere the art keeps its own light.
        static void Tone(ref double r, ref double g, ref double b, double words, bool dark)
        {
            double l = .3 * r + .59 * g + .11 * b, calm = dark ? .03 + .20 * Math.Pow(l, .85) : .84 + .13 * l, own = dark ? .015 + .80 * l : .10 + .90 * l, to = own + (calm - own) * words, k = to / Math.Max(l, .02), pull = dark ? 1.12 : 1 - .62 * words; if (k > 1.6) k = 1.6;
            // A dark yellow looks like mud. Painters move it towards amber, and so does this.
            if (dark && r > .7 * g && g > b) { double warm = Math.Min(1, (r / g - .7) / .3) * words; g -= (g - b) * .26 * warm; l = .3 * r + .59 * g + .11 * b; }
            if (dark) { r = l * k + (r - l) * k * pull; g = l * k + (g - l) * k * pull; b = l * k + (b - l) * k * pull; } else { r = to + (r - l) * pull; g = to + (g - l) * pull; b = to + (b - l) * pull; }
        }
        static byte Byte(double v) { return (byte)(v <= 0 ? 0 : v >= 1 ? 255 : v * 255 + .5); }
        static void Blur(byte[] p, int w, int h, int r) { byte[] t = new byte[p.Length]; for (int n = 0; n < 3; n++) { Pass(p, t, w, h, r, 4, w * 4); Pass(t, p, h, w, r, w * 4, 4); } }
        static void Pass(byte[] from, byte[] to, int n, int lines, int r, int step, int line)
        {
            int full = 2 * r + 1; for (int y = 0; y < lines; y++) for (int c = 0; c < 3; c++)
            {
                int at = y * line + c, sum = 0; for (int i = -r; i <= r; i++) sum += from[at + Math.Max(0, Math.Min(n - 1, i)) * step];
                for (int x = 0; x < n; x++) { to[at + x * step] = (byte)((sum + r) / full); sum += from[at + Math.Min(n - 1, x + r + 1) * step] - from[at + Math.Max(0, x - r) * step]; }
            }
        }
        /// The picture always starts at the top of the window and covers its width.
        public static void Place(Size window)
        {
            double box = window.Width / window.Height, shape = (double)W / H; Rect to = box > shape ? new Rect(0, 0, 1, shape / box) : new Rect((1 - box / shape) / 2, 0, box / shape, 1);
            if (to == Window && Pixels == window) return; Window = to; Pixels = window; if (Changed != null) Changed();
        }
        public static bool Dark { get { return night; } }
    }

    /// Makes a card out of frosted glass. The sheet is ready, painted once with the scenery; each card only shows the piece of it that is behind, and moves that piece when the page scrolls. No shader and nothing running.
    public static class Frosted
    {
        public static readonly DependencyProperty OnProperty = DependencyProperty.RegisterAttached("On", typeof(bool), typeof(Frosted), new PropertyMetadata(false, Turned));
        public static bool GetOn(DependencyObject o) { return (bool)o.GetValue(OnProperty); } public static void SetOn(DependencyObject o, bool v) { o.SetValue(OnProperty, v); }
        sealed class Pane { public Border Card; public ImageBrush Brush; public BitmapSource From; public Rect At; public FrameworkElement Root; }
        [ThreadStatic] static List<Pane> panes; [ThreadStatic] static bool wired;
        static void Turned(DependencyObject o, DependencyPropertyChangedEventArgs e)
        {
            Border b = o as Border; if (b == null || !(bool)e.NewValue || b.ReadLocalValue(Border.BackgroundProperty) != DependencyProperty.UnsetValue) return; Pane p = new Pane(); p.Card = b; b.SetValue(PaneProperty, p);
            b.Loaded += delegate { Join(p); }; b.Unloaded += delegate { if (panes != null) panes.Remove(p); }; b.LayoutUpdated += delegate { if (panes != null && panes.Contains(p)) Lay(p, false); };
        }
        static readonly DependencyProperty PaneProperty = DependencyProperty.RegisterAttached("Pane", typeof(object), typeof(Frosted));
        static void Join(Pane p) { if (panes == null) panes = new List<Pane>(); if (panes.Contains(p)) return; p.Root = Top(p.Card); panes.Add(p); if (!wired) { wired = true; Scene.Changed += delegate { Follow(true); }; } Lay(p, true); }
        /// For a picture taken without opening a window: nothing is ever "loaded" there. Tells how many cards are glass.
        internal static int All(DependencyObject o) { int n = 0; Pane p = o.GetValue(PaneProperty) as Pane; if (p != null) { Join(p); Lay(p, true); if (p.Brush != null) n++; } for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) n += All(VisualTreeHelper.GetChild(o, i)); return n; }
        internal static void Follow(bool force) { if (panes != null) foreach (Pane p in panes.ToArray()) Lay(p, force); }
        static void Lay(Pane p, bool force)
        {
            Border c = p.Card; if (!c.IsVisible && !force || c.ActualWidth < 1 || p.Root == null) return; if (Scene.Plate == null) { if (p.Brush != null) { p.Brush = null; c.ClearValue(Border.BackgroundProperty); } return; }
            Rect now; try { now = c.TransformToAncestor(p.Root).TransformBounds(new Rect(0, 0, c.ActualWidth, c.ActualHeight)); } catch (InvalidOperationException) { return; } if (!force && now == p.At && p.From == Scene.Plate) return; p.At = now;
            Rect w = Scene.Window; double x = w.Width / Scene.Pixels.Width, y = w.Height / Scene.Pixels.Height; Rect piece = new Rect(w.X + now.X * x, w.Y + now.Y * y, now.Width * x, now.Height * y); if (p.Brush == null || p.From != Scene.Plate) { p.From = Scene.Plate; ImageBrush b = new ImageBrush(p.From); b.Stretch = Stretch.Fill; b.TileMode = TileMode.FlipXY; b.Viewport = Spread(piece); p.Brush = b; c.Background = b; } else p.Brush.Viewport = Spread(piece);
        }
        /// Where the whole sheet falls, measured in cards. Asking for a piece that goes past the edge of the sheet leaves a hole in the glass, darker than the rest; laid whole, it goes on mirrored and there is glass everywhere.
        internal static Rect Spread(Rect piece) { return new Rect(-piece.X / piece.Width, -piece.Y / piece.Height, 1 / piece.Width, 1 / piece.Height); }
        static FrameworkElement Top(DependencyObject o) { DependencyObject top = null; while (o != null) { FrameworkElement f = o as FrameworkElement; if (f != null && f.Name == "Root") return f; top = o; o = VisualTreeHelper.GetParent(o); } return top as FrameworkElement; }
    }

    sealed class Lens : ShaderEffect
    {
        static readonly PixelShader Code = Open(); public static readonly DependencyProperty Back = RegisterPixelShaderSamplerProperty("Back", typeof(Lens), 0);
        static DependencyProperty Four(string name, int i) { return DependencyProperty.Register(name, typeof(Point4D), typeof(Lens), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i))); }
        public static readonly DependencyProperty Shape = Four("Shape", 0), Place = Four("Place", 1), Tint = Four("Tint", 2), Bend = Four("Bend", 3), Light = Four("Light", 4);
        static PixelShader Open() { PixelShader p = new PixelShader(); p.SetStreamSource(Assembly.GetExecutingAssembly().GetManifestResourceStream("Glass.ps")); p.Freeze(); return p; }
        public Lens() { PixelShader = Code; foreach (DependencyProperty d in new DependencyProperty[] { Back, Shape, Place, Tint, Bend, Light }) UpdateShaderValue(d); }
    }

    /// A sheet of glass that holds one element. There are two in the window: the bar, over whatever scrolls under it, and
    /// the plate with the frame rate, over the art of the game.
    public sealed class Glass : Decorator
    {
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register("Radius", typeof(double), typeof(Glass), new FrameworkPropertyMetadata(24.0, FrameworkPropertyMetadataOptions.AffectsArrange));
        public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register("Padding", typeof(Thickness), typeof(Glass), new FrameworkPropertyMetadata(new Thickness(20, 16, 20, 16), FrameworkPropertyMetadataOptions.AffectsMeasure));
        /// 0 = clearer, for the floating bar; 1 = calmer, for text.
        public static readonly DependencyProperty DenseProperty = DependencyProperty.Register("Dense", typeof(double), typeof(Glass), new FrameworkPropertyMetadata(1.0));
        public double Radius { get { return (double)GetValue(RadiusProperty); } set { SetValue(RadiusProperty, value); } } public Thickness Padding { get { return (Thickness)GetValue(PaddingProperty); } set { SetValue(PaddingProperty, value); } } public double Dense { get { return (double)GetValue(DenseProperty); } set { SetValue(DenseProperty, value); } }
        /// When set, the glass shows this element, live, instead of only the picture behind everything.
        /* the size the pages are being shown at */ internal static double Zoom = 1; public FrameworkElement Beneath; /* Near: open over a page, with words on it */ public bool Near; const double Around = 48; Grid under; System.Windows.Shapes.Rectangle scenery, live; VisualBrush pages, blurred;
        Brush Look(Rect now)
        {
            Rect r = new Rect(now.X - Margin0, now.Y - Margin0, now.Width + 2 * Margin0, now.Height + 2 * Margin0), wide = new Rect(r.X - Around, r.Y - Around, r.Width + 2 * Around, r.Height + 2 * Around);
            if (under == null)
            {
                scenery = new System.Windows.Shapes.Rectangle(); live = new System.Windows.Shapes.Rectangle(); pages = new VisualBrush(Beneath); pages.ViewboxUnits = BrushMappingMode.Absolute; pages.Stretch = Stretch.Fill; live.Fill = pages; under = new Grid(); under.Children.Add(scenery); under.Children.Add(live);
                BlurEffect soft = new BlurEffect(); soft.Radius = 11; soft.KernelType = KernelType.Gaussian; soft.RenderingBias = RenderingBias.Performance; under.Effect = soft; blurred = new VisualBrush(under); blurred.ViewboxUnits = BrushMappingMode.Absolute; blurred.Stretch = Stretch.Fill;
            }
            ImageBrush back = new ImageBrush(Scene.Far); Rect w = Scene.Window; double x = w.Width / Scene.Pixels.Width, y = w.Height / Scene.Pixels.Height; back.Viewbox = new Rect(w.X + wide.X * x, w.Y + wide.Y * y, wide.Width * x, wide.Height * y); back.Stretch = Stretch.Fill; scenery.Fill = back;
            pages.Viewbox = new Rect(wide.X / Zoom, wide.Y / Zoom, wide.Width / Zoom, wide.Height / Zoom); under.Width = wide.Width; under.Height = wide.Height; under.Measure(wide.Size); under.Arrange(new Rect(wide.Size)); under.UpdateLayout(); blurred.Viewbox = new Rect(Around, Around, r.Width, r.Height); return blurred;
        }
        const double Margin0 = 16; readonly System.Windows.Shapes.Rectangle sheet = new System.Windows.Shapes.Rectangle(); readonly Lens lens = new Lens(); Rect last; bool alive;
        public Glass()
        {
            sheet.Fill = Brushes.White; sheet.IsHitTestVisible = false; sheet.Effect = lens; AddVisualChild(sheet); EventHandler moved = delegate { Follow(false); }; Action changed = delegate { Follow(true); };
            Loaded += delegate { if (alive) return; alive = true; LayoutUpdated += moved; Scene.Changed += changed; Follow(true); }; Unloaded += delegate { if (!alive) return; alive = false; LayoutUpdated -= moved; Scene.Changed -= changed; };
        }
        protected override int VisualChildrenCount { get { return Child == null ? 1 : 2; } }
        protected override Visual GetVisualChild(int i) { return i == 0 ? (Visual)sheet : Child; }
        protected override Size MeasureOverride(Size s) { Thickness p = Padding; sheet.Measure(s); if (Child == null) return new Size(); Child.Measure(new Size(Math.Max(0, s.Width - p.Left - p.Right), Math.Max(0, s.Height - p.Top - p.Bottom))); return new Size(Child.DesiredSize.Width + p.Left + p.Right, Child.DesiredSize.Height + p.Top + p.Bottom); }
        protected override Size ArrangeOverride(Size s) { Thickness p = Padding; sheet.Arrange(new Rect(-Margin0, -Margin0, s.Width + 2 * Margin0, s.Height + 2 * Margin0)); if (Child != null) Child.Arrange(new Rect(p.Left, p.Top, Math.Max(0, s.Width - p.Left - p.Right), Math.Max(0, s.Height - p.Top - p.Bottom))); return s; }
        bool calm; Brush veil;
        /// With no page scrolled there is nothing under the bar: the picture behind is enough. Looking at the pages live makes the whole window be drawn and blurred again at each frame of anything that moves in it.
        internal static bool Still(Panel pages) { if (pages == null) return false; foreach (UIElement x in pages.Children) { ScrollViewer s = x as ScrollViewer; if (s != null && s.Visibility == Visibility.Visible && s.VerticalOffset > 0) return false; Panel p = x as Panel; if (p == null || p.Visibility != Visibility.Visible) continue; foreach (UIElement y in p.Children) { s = y as ScrollViewer; if (s != null && s.Margin.Top < 0 && s.VerticalOffset > 0) return false; } /* a page with a column of its own, that also goes up under the bar */ } return true; }
        /// The fade of what goes under the bar also costs a drawing of the whole window.
        void Fade_(bool off) { UIElement p = VisualTreeHelper.GetParent(Beneath) as UIElement; if (p == null) return; if (p.OpacityMask != null) veil = p.OpacityMask; p.OpacityMask = off ? null : veil; }
        /// Called after every layout, so it only touches the shader when the sheet really moved over the picture.
        internal void Follow(bool force)
        {
            if (!IsVisible && !force || ActualWidth < 1 || Scene.Frosted == null) return; FrameworkElement root = Root; if (root == null) return; Rect now; try { now = TransformToAncestor(root).TransformBounds(new Rect(0, 0, ActualWidth, ActualHeight)); } catch (InvalidOperationException) { return; }
            double k = now.Width / ActualWidth, edge = Margin0 * k; bool still = Beneath != null && (Near || Still(Beneath as Panel)); /* open, it is frosted over the scene alone: a strong colour of the page would come through as a stain under the words, and the page would be drawn and blurred again at each frame */ if (!force && now == last && still == calm) return; last = now; if (Beneath != null && !Near && (still != calm || force)) Fade_(still); calm = still; bool seen = Beneath != null && !still; Rect w = Scene.Window; double x = w.Width / Scene.Pixels.Width, y = w.Height / Scene.Pixels.Height, r = Math.Min(Radius, Math.Min(ActualWidth, ActualHeight) / 2); bool night = Scene.Dark; double d = Dense;
            lens.SetValue(Lens.Back, seen ? Look(now) : (Brush)Scene.Frosted); lens.SetValue(Lens.Shape, new Point4D(ActualWidth, ActualHeight, r, Math.Min(r, 22))); lens.SetValue(Lens.Place, new Point4D(w.X + (now.X - edge) * x, w.Y + (now.Y - edge) * y, (now.Width + 2 * edge) * x, (now.Height + 2 * edge) * y)); x *= k; y *= k; if (seen) { lens.SetValue(Lens.Place, new Point4D(0, 0, 1, 1)); x = 1 / (now.Width + 2 * Margin0); y = 1 / (now.Height + 2 * Margin0); }
            lens.SetValue(Lens.Tint, night ? Beneath != null ? Near ? new Point4D(.095, .098, .112, .92) : new Point4D(.13, .135, .155, .58) : new Point4D(.80, .82, .88, .09) : new Point4D(1, 1, 1, Beneath != null ? Near ? .94 : .66 : .62)); lens.SetValue(Lens.Bend, new Point4D(x, y, Beneath != null ? 26 : 58, night ? 1.25 : 1.2)); lens.SetValue(Lens.Light, night ? new Point4D(.30, .04, .30, Margin0) : new Point4D(.22, .03, .13, Margin0));
        }
        FrameworkElement Root { get { DependencyObject o = this, top = null; while (o != null) { FrameworkElement f = o as FrameworkElement; if (f != null && f.Name == "Root") return f; top = o; o = VisualTreeHelper.GetParent(o); } return top as FrameworkElement; } }
    }
}
