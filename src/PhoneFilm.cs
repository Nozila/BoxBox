using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BoxBox
{
    /// The panel of the phone being used, as it is in the hand: the real page, filmed by carteiro/filme-celular.mjs. One picture at a time comes out of the file, only what changed in it is painted,
    /// and nothing runs while it cannot be seen.
    public sealed class PhoneFilm : Grid
    {
        const double Rest = 13; /* the second that is shown when nothing may move: the answer is on the screen */ internal static double At = -1; /// Only the pictures set it.
        readonly string name; readonly Func<bool> free; readonly Border screen = new Border(), before = new Border(); readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background); WriteableBitmap map; int[] ink; byte[] head = new byte[10], cut; int[] row; DeflateStream film; int left; ScrollViewer around; Window over;
        /// name: language and theme. free: whether something may move now.
        internal PhoneFilm(string name, double wide, Func<bool> free)
        {
            this.name = name; this.free = free; Width = wide; Height = wide * 2; foreach (Border b in new Border[] { screen, before }) { b.CornerRadius = new CornerRadius(wide * .115); b.IsHitTestVisible = false; Children.Add(b); } before.Opacity = 0; if (!Begin()) return; Still(At >= 0 ? At : Rest);
            timer.Tick += delegate { Step(); }; Loaded += delegate { Leave(); over = Window.GetWindow(this); if (over != null) { over.Activated += Again; over.Deactivated += Again; over.StateChanged += Again; } around = null; for (DependencyObject o = this; o != null && around == null; o = VisualTreeHelper.GetParent(o)) around = o as ScrollViewer; if (around != null) around.ScrollChanged += Moved; Follow(); }; Unloaded += delegate { timer.Stop(); Leave(); Close(); }; IsVisibleChanged += delegate { Follow(); };
        }
        void Leave() { if (over != null) { over.Activated -= Again; over.Deactivated -= Again; over.StateChanged -= Again; } if (around != null) around.ScrollChanged -= Moved; over = null; around = null; }
        void Again(object o, EventArgs e) { Follow(); } void Moved(object o, ScrollChangedEventArgs e) { Follow(); }
        internal bool Runs { get { return timer.IsEnabled; } }
        /// In front of the person, inside the part of the page that shows, and with nothing asking for quiet.
        bool Seen()
        {
            if (map == null || !IsVisible || over == null || !over.IsActive || over.WindowState == WindowState.Minimized || !free()) return false; if (around == null) return true; Rect r = TransformToAncestor(around).TransformBounds(new Rect(RenderSize)); return r.Bottom > 40 && r.Top < around.ViewportHeight - 40;
        }
        void Follow() { bool on = Seen(); if (on == timer.IsEnabled) return; if (on) { timer.Interval = TimeSpan.FromMilliseconds(120); timer.Start(); } else timer.Stop(); }
        void Close() { if (film != null) film.Dispose(); film = null; }
        /// From the first picture. false: this film is not in the program.
        bool Begin()
        {
            Close(); Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("filme-painel-" + name + ".filme"); if (s == null) return false; byte[] h = new byte[12]; if (!Fill(s, h, 12) || h[0] != 'B' || h[1] != 'B' || h[2] != 'F' || h[3] != '1') { s.Dispose(); return false; } int w = Two(h, 4), t = Two(h, 6), n = Two(h, 10); left = Two(h, 8); byte[] c = new byte[n * 3]; if (!Fill(s, c, c.Length)) { s.Dispose(); return false; }
            if (map == null) { ink = new int[256]; for (int i = 0; i < n && i < 256; i++) ink[i] = c[i * 3] << 16 | c[i * 3 + 1] << 8 | c[i * 3 + 2]; map = new WriteableBitmap(w, t, 96, 96, PixelFormats.Bgr32, null); cut = new byte[w * t]; row = new int[w * t]; ImageBrush b = new ImageBrush(map); b.Stretch = Stretch.Fill; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); screen.Background = b; } film = new DeflateStream(s, CompressionMode.Decompress); return true;
        }
        static int Two(byte[] b, int at) { return b[at] | b[at + 1] << 8; }
        static bool Fill(Stream s, byte[] b, int n) { int at = 0; while (at < n) { int k = s.Read(b, at, n - at); if (k <= 0) return false; at += k; } return true; }
        /// Paints the next picture and says how long it stays. -1: it was the last one.
        int Next()
        {
            if (film == null || left <= 0 || !Fill(film, head, 10)) return -1; left--; int x = Two(head, 2), y = Two(head, 4), w = Two(head, 6), h = Two(head, 8), n = w * h; if (n == 0 || x + w > map.PixelWidth || y + h > map.PixelHeight || !Fill(film, cut, n)) return -1; for (int i = 0; i < n; i++) row[i] = ink[cut[i]]; map.WritePixels(new Int32Rect(x, y, w, h), row, w * 4, 0); return Two(head, 0);
        }
        void Still(double seconds) { double all = 0; while (all <= seconds * 1000) { int ms = Next(); if (ms < 0) break; all += ms; } }
        void Step()
        {
            if (!Seen()) { timer.Stop(); return; } int ms = Next(); if (ms >= 0) { timer.Interval = TimeSpan.FromMilliseconds(Math.Max(15, ms)); return; }
            /* the end melts into the beginning */ BitmapSource last = new WriteableBitmap(map); last.Freeze(); ImageBrush b = new ImageBrush(last); b.Stretch = Stretch.Fill; before.Background = b; if (!Begin() || (ms = Next()) < 0) { timer.Stop(); return; } DoubleAnimation a = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(420)); a.FillBehavior = FillBehavior.Stop; a.Completed += delegate { before.Background = null; }; before.BeginAnimation(OpacityProperty, a); timer.Interval = TimeSpan.FromMilliseconds(Math.Max(420, ms));
        }
    }
}
