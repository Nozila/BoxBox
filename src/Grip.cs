using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BoxBox
{
    /// The little corner that moves the monitors over the game. It is only there while the game shows the mouse, in a menu or
    /// in pause, and it is the only piece of the overlay that a click can touch: the rest keeps letting clicks through.
    sealed class Grip : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Seen { public int Size, Flags; public IntPtr Shape; public int X, Y; }
        [DllImport("user32")] static extern bool GetCursorInfo(ref Seen c); [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f); [DllImport("user32")] static extern IntPtr SetCapture(IntPtr h); [DllImport("user32")] static extern bool ReleaseCapture(); [DllImport("user32")] static extern IntPtr SetCursor(IntPtr c); [DllImport("user32")] static extern IntPtr LoadCursor(IntPtr from, int which);
        public const int Styles = Overlay.Styles & ~0x20; // the same window, except that a click stops here
        const int Side = 30; readonly Timer look = new Timer(); bool visible, holding, disposed; Point from, at; Size panel; Rectangle area; int gap; float k = 1; int spotX, spotY; string drawn;
        /// Called while it is dragged, with the place in percent, and once more when it is let go.
        public Action<int, int, bool> Moved; public bool Holding { get { return holding; } }
        public Grip() { CreateParams p = new CreateParams(); p.Caption = Lang.T("Box Box, mover o painel"); p.Style = unchecked((int)0x80000000); p.ExStyle = Styles; CreateHandle(p); look.Interval = 250; look.Tick += delegate { Look(); }; }
        /// Where the panel is now. Empty size: there is no panel, so there is nothing to move.
        public void Follow(Rectangle where, Rectangle inside, int edge, float scale, uint accent)
        {
            if (disposed || holding) return; at = where.Location; panel = where.Size; area = inside; gap = edge; k = scale; string now = accent + "," + scale; if (now != drawn) { drawn = now; Paint(accent); } if (!look.Enabled) look.Start(); Look();
        }
        public void Stop() { if (disposed) return; look.Stop(); if (holding) { holding = false; ReleaseCapture(); } Show(false); }
        static bool Mouse(out Point p) { Seen c = new Seen(); c.Size = Marshal.SizeOf(typeof(Seen)); bool on = GetCursorInfo(ref c) && c.Flags == 1; p = new Point(c.X, c.Y); return on; }
        void Look() { if (holding) return; Point p; bool near = Mouse(out p) && Rectangle.Inflate(new Rectangle(at, panel), (int)(70 * k), (int)(70 * k)).Contains(p); if (near) { Rectangle r = Spot(new Rectangle(at, panel), area, (int)(Side * k)); SetWindowPos(Handle, new IntPtr(-1), r.X, r.Y, 0, 0, 0x11); } Show(near); }
        void Show(bool on) { if (on == visible) return; visible = on; ShowWindow(Handle, on ? 8 : 0); }
        /// On the corner of the panel that faces the middle of the screen, so that it never falls outside.
        internal static Rectangle Spot(Rectangle panel, Rectangle area, int side) { int x = panel.X + panel.Width / 2 < area.X + area.Width / 2 ? panel.Right : panel.X, y = panel.Y + panel.Height / 2 < area.Y + area.Height / 2 ? panel.Bottom : panel.Y; return new Rectangle(x - side / 2, y - side / 2, side, side); }
        /// The opposite of Overlay.Place: the place in percent of a panel that was dropped here. Close to an edge or to the middle, it holds on to it.
        internal static Point Share(Point at, Size panel, Rectangle area, int gap) { return new Point(Part(at.X - area.X - gap, area.Width - 2 * gap - panel.Width), Part(at.Y - area.Y - gap, area.Height - 2 * gap - panel.Height)); }
        static int Part(double v, double of) { if (of <= 0) return 0; double p = Math.Max(0, Math.Min(100, v / of * 100)); foreach (int s in new int[] { 0, 50, 100 }) if (Math.Abs(p - s) < 2.5) return s; return (int)Math.Round(p); }
        void Paint(uint accent)
        {
            int n = (int)(Side * k); using (Bitmap b = new Bitmap(n, n, PixelFormat.Format32bppPArgb)) { using (Graphics g = Graphics.FromImage(b)) Draw(g, k, accent); Strip.Put(Handle, b, new Rectangle(at.X, at.Y, n, n)); }
        }
        internal static void Draw(Graphics g, float k, uint accent)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(k, k); RectangleF r = new RectangleF(3, 3, Side - 6, Side - 6); using (SolidBrush b = new SolidBrush(Color.FromArgb(242, 22, 23, 27))) g.FillEllipse(b, r); using (Pen p = new Pen(Color.FromArgb((int)(0xFF000000 | accent)), 2)) g.DrawEllipse(p, r);
            using (Pen p = new Pen(Color.White, 1.8f)) { p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; const float c = Side / 2f, a = 6.6f, t = 2.3f; g.DrawLine(p, c - a, c, c + a, c); g.DrawLine(p, c, c - a, c, c + a); foreach (float s in new float[] { -1, 1 }) { g.DrawLines(p, new PointF[] { new PointF(c + s * (a - t), c - t), new PointF(c + s * a, c), new PointF(c + s * (a - t), c + t) }); g.DrawLines(p, new PointF[] { new PointF(c - t, c + s * (a - t)), new PointF(c, c + s * a), new PointF(c + t, c + s * (a - t)) }); } }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } /* the game keeps the focus */ if (m.Msg == 0x20) { SetCursor(LoadCursor(IntPtr.Zero, 32646)); m.Result = new IntPtr(1); return; }
            if (m.Msg == 0x201) { Point p; Mouse(out p); from = new Point(p.X - at.X, p.Y - at.Y); holding = true; Point s = Share(at, panel, area, gap); spotX = s.X; spotY = s.Y; SetCapture(Handle); return; }
            if (m.Msg == 0x200 && holding) { Point p; Mouse(out p); Point s = Share(new Point(p.X - from.X, p.Y - from.Y), panel, area, gap); if (s.X != spotX || s.Y != spotY) { spotX = s.X; spotY = s.Y; if (Moved != null) Moved(spotX, spotY, false); } return; }
            if (m.Msg == 0x202 && holding) { holding = false; ReleaseCapture(); if (Moved != null) Moved(spotX, spotY, true); return; } if (m.Msg == 0x215 && holding) { holding = false; if (Moved != null) Moved(spotX, spotY, true); return; } base.WndProc(ref m);
        }
        /// The panel followed the mouse: the corner goes with it.
        public void Carried(Point to) { at = to; Rectangle r = Spot(new Rectangle(at, panel), area, (int)(Side * k)); SetWindowPos(Handle, new IntPtr(-1), r.X, r.Y, 0, 0, 0x11); }
        public void Dispose() { if (disposed) return; Stop(); disposed = true; look.Dispose(); DestroyHandle(); }
    }
}
