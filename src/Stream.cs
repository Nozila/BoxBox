using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// Where the picture of the screen comes from. Behind an interface so that DXGI can take its place, and so that the tests need no screen.
    interface IEye : IDisposable { Rectangle Where { get; } IntPtr Bits { get; } int Stride { get; } bool Take(); bool Cursor(out int x, out int y); }

    /// Turns a piece of the screen into bytes. Kind goes with every frame, so that the page knows what it got: 1 is JPEG, 2 is H.264 and comes from Moving.cs.
    interface IPacker { byte Kind { get; } byte[] Pack(IntPtr bits, int stride, Rectangle r, int quality, int scale); }

    /// One monitor, copied by GDI, the same way of every screenshot. It creates no Direct3D device, so it never wakes a graphics card for this. 32 bits a pixel, first line on top.
    sealed class Eye : IEye
    {
        [StructLayout(LayoutKind.Sequential)] struct Head { public int Size, Width, Height; public short Planes, Bits; public int Compression, Image, X, Y, Used, Important; }
        [StructLayout(LayoutKind.Sequential)] struct Mouse { public int Size, Flags; public IntPtr Shape; public int X, Y; }
        [DllImport("user32")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("user32")] static extern bool GetCursorInfo(ref Mouse m);
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc); [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32")] static extern bool GdiFlush();
        [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Head h, uint use, out IntPtr bits, IntPtr section, uint at); [DllImport("gdi32", SetLastError = true)] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint how);
        readonly Rectangle where; IntPtr dc, sheet, old, bits;
        public Eye(Rectangle r)
        {
            where = r; Head h = new Head(); h.Size = 40; h.Width = r.Width; h.Height = -r.Height; h.Planes = 1; h.Bits = 32; dc = CreateCompatibleDC(IntPtr.Zero); sheet = CreateDIBSection(dc, ref h, 0, out bits, IntPtr.Zero, 0); if (sheet == IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; throw new InvalidOperationException("DIB"); } old = SelectObject(dc, sheet);
        }
        /// The monitors, the main one first.
        internal static Rectangle[] All() { List<System.Windows.Forms.Screen> l = new List<System.Windows.Forms.Screen>(System.Windows.Forms.Screen.AllScreens); l.Sort(delegate(System.Windows.Forms.Screen a, System.Windows.Forms.Screen b) { return a.Primary != b.Primary ? a.Primary ? -1 : 1 : a.Bounds.X != b.Bounds.X ? a.Bounds.X.CompareTo(b.Bounds.X) : a.Bounds.Y.CompareTo(b.Bounds.Y); }); return l.ConvertAll<Rectangle>(delegate(System.Windows.Forms.Screen s) { return s.Bounds; }).ToArray(); }
        public Rectangle Where { get { return where; } } public IntPtr Bits { get { return bits; } } public int Stride { get { return where.Width * 4; } }
        public bool Take() { if (dc == IntPtr.Zero) return false; IntPtr screen = GetDC(IntPtr.Zero); if (screen == IntPtr.Zero) return false; try { return BitBlt(dc, 0, 0, where.Width, where.Height, screen, where.X, where.Y, 0x00CC0020) && GdiFlush(); } finally { ReleaseDC(IntPtr.Zero, screen); } }
        /// Where the mouse is on this monitor. False when it is hidden or on another one: the page draws it, because the copy comes without it.
        public bool Cursor(out int x, out int y) { Mouse m = new Mouse(); m.Size = Marshal.SizeOf(typeof(Mouse)); x = y = -1; if (!GetCursorInfo(ref m) || (m.Flags & 1) == 0 || !where.Contains(m.X, m.Y)) return false; x = m.X - where.X; y = m.Y - where.Y; return true; }
        public void Dispose() { if (dc == IntPtr.Zero) return; SelectObject(dc, old); DeleteObject(sheet); DeleteDC(dc); dc = IntPtr.Zero; bits = IntPtr.Zero; }
    }

    /// Each changed piece as a JPEG of its own, made by the processor. Every piece stands alone, so a frame that is never made costs nothing to the next one.
    sealed class Jpeg : IPacker
    {
        static readonly ImageCodecInfo codec = Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo c) { return c.MimeType == "image/jpeg"; });
        public byte Kind { get { return 1; } }
        public byte[] Pack(IntPtr bits, int stride, Rectangle r, int quality, int scale)
        {
            IntPtr from = new IntPtr(bits.ToInt64() + (long)r.Y * stride + r.X * 4); if (scale >= 100) using (Bitmap whole = new Bitmap(r.Width, r.Height, stride, PixelFormat.Format32bppRgb, from)) return Save(whole, quality);
            int w = (r.Width + 1) / 2, h = (r.Height + 1) / 2; int[] a = new int[r.Width], b = new int[r.Width], o = new int[w * h]; for (int y = 0; y < h; y++) { Marshal.Copy(new IntPtr(from.ToInt64() + (long)(2 * y) * stride), a, 0, a.Length); int[] under = a; if (2 * y + 1 < r.Height) { Marshal.Copy(new IntPtr(from.ToInt64() + (long)(2 * y + 1) * stride), b, 0, b.Length); under = b; } for (int x = 0, at = y * w; x < w; x++, at++) { int l = 2 * x, n = l + 1 < a.Length ? l + 1 : l; o[at] = Mix(Mix(a[l], a[n]), Mix(under[l], under[n])); } }
            GCHandle pin = GCHandle.Alloc(o, GCHandleType.Pinned); try { using (Bitmap small = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, pin.AddrOfPinnedObject())) return Save(small, quality); } finally { pin.Free(); }
        }
        /// The middle of two colors, the three parts at once. Four pixels into one by hand is four times faster than asking GDI+ to resize.
        static int Mix(int a, int b) { return ((a & 0xFEFEFE) >> 1) + ((b & 0xFEFEFE) >> 1); }
        static byte[] Save(Bitmap b, int quality) { using (MemoryStream m = new MemoryStream()) using (EncoderParameters p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality); b.Save(m, codec, p); return m.ToArray(); } }
    }

    /// What the phone already has, in squares of 64 pixels, to know what is worth sending.
    sealed class Quilt : IDisposable
    {
        internal const int Side = 64, Most = 24; const int Best = 85;
        [DllImport("msvcrt", CallingConvention = CallingConvention.Cdecl)] static extern int memcmp(IntPtr a, IntPtr b, UIntPtr n); [DllImport("kernel32", EntryPoint = "RtlMoveMemory")] static extern void Copy(IntPtr to, IntPtr from, UIntPtr n);
        readonly int wide, high, cols, rows, stride; IntPtr kept; readonly byte[] fine; /* the quality each square went with; 0: the phone does not have it */
        public Quilt(int w, int h) { wide = w; high = h; stride = w * 4; cols = (w + Side - 1) / Side; rows = (h + Side - 1) / Side; fine = new byte[cols * rows]; kept = Marshal.AllocHGlobal(new IntPtr((long)stride * h)); }
        /// The phone lost its place: everything goes again.
        public void Forget() { Array.Clear(fine, 0, fine.Length); }
        static IntPtr At(IntPtr p, long n) { return new IntPtr(p.ToInt64() + n); }
        /// The pieces that are not like what was sent. Whole lines are compared first, so a still screen costs almost nothing.
        public List<Rectangle> Changed(IntPtr now)
        {
            bool[] dirty = new bool[fine.Length]; bool any = false; for (int i = 0; i < dirty.Length; i++) if (fine[i] == 0) dirty[i] = any = true;
            for (int y = 0; y < high; y++)
            {
                long line = (long)y * stride; if (memcmp(At(now, line), At(kept, line), new UIntPtr((uint)stride)) == 0) continue; int row = y / Side * cols; for (int c = 0; c < cols; c++) { if (dirty[row + c]) continue; int x = c * Side * 4, n = Math.Min(Side * 4, stride - x); if (memcmp(At(now, line + x), At(kept, line + x), new UIntPtr((uint)n)) != 0) dirty[row + c] = any = true; }
            }
            return any ? Join(dirty, cols, rows, wide, high, Most) : new List<Rectangle>();
        }
        /// With the screen still, what went blurred goes again sharp, a part at a time so that a change never waits long behind it.
        public List<Rectangle> Blurred(int most) { bool[] dirty = new bool[fine.Length]; int n = 0; for (int i = 0; i < fine.Length && n < most; i++) if (fine[i] < Best) { dirty[i] = true; n++; } return n == 0 ? new List<Rectangle>() : Join(dirty, cols, rows, wide, high, Most); }
        /// Big pieces are cut, so that a few hands can close them at the same time here and the phone can open them at the same time there.
        internal static List<Rectangle> Cells(List<Rectangle> l) { List<Rectangle> r = new List<Rectangle>(); foreach (Rectangle o in l) { int nx = (o.Width + 511) / 512, ny = (o.Height + 255) / 256; for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) r.Add(new Rectangle(o.X + x * 512, o.Y + y * 256, Math.Min(512, o.Width - x * 512), Math.Min(256, o.Height - y * 256))); } return r; }
        /// Writes down that this piece went, exactly as it was when it was looked at.
        public void Sent(IntPtr now, Rectangle r, int quality) { for (int y = r.Top; y < r.Bottom; y++) { long at = (long)y * stride + r.X * 4; Copy(At(kept, at), At(now, at), new UIntPtr((uint)(r.Width * 4))); } for (int y = r.Top / Side; y * Side < r.Bottom; y++) for (int x = r.Left / Side; x * Side < r.Right; x++) fine[y * cols + x] = (byte)quality; }
        /// Squares side by side become one piece, because each JPEG carries 600 bytes of its own. Too many pieces: gaps are swallowed, and in the last case one piece covers them all.
        internal static List<Rectangle> Join(bool[] dirty, int cols, int rows, int wide, int high, int most)
        {
            List<Rectangle> done = null; for (int gap = 0; gap <= cols; gap = gap == 0 ? 1 : gap * 2)
            {
                done = new List<Rectangle>(); List<Rectangle> open = new List<Rectangle>(); for (int y = 0; y < rows; y++)
                {
                    List<Rectangle> next = new List<Rectangle>(); int from = -1, last = -1; for (int x = 0; x <= cols; x++) { bool on = x < cols && dirty[y * cols + x]; if (on) { if (from < 0) from = x; last = x; } else if (from >= 0 && (x == cols || x - last > gap)) { next.Add(new Rectangle(from, y, last - from + 1, 1)); from = -1; } }
                    for (int i = 0; i < next.Count; i++) { Rectangle n = next[i]; int k = open.FindIndex(delegate(Rectangle o) { return o.X == n.X && o.Width == n.Width; }); if (k >= 0) { next[i] = new Rectangle(n.X, open[k].Y, n.Width, open[k].Height + 1); open.RemoveAt(k); } } done.AddRange(open); open = next;
                }
                done.AddRange(open); if (done.Count <= most) break;
            }
            if (done.Count > most) { Rectangle all = done[0]; foreach (Rectangle r in done) all = Rectangle.Union(all, r); done = new List<Rectangle> { all }; }
            return done.ConvertAll<Rectangle>(delegate(Rectangle r) { int x = r.X * Side, y = r.Y * Side; return new Rectangle(x, y, Math.Min(wide, x + r.Width * Side) - x, Math.Min(high, y + r.Height * Side) - y); });
        }
        public void Dispose() { if (kept != IntPtr.Zero) Marshal.FreeHGlobal(kept); kept = IntPtr.Zero; }
    }

    /// How good and how often, from what was measured: the time between looking at the screen and the phone answering that it is painted.
    sealed class Rhythm
    {
        /// Quality of the JPEG, size of the picture (whole, or half each way), and milliseconds between two of them.
        static readonly int[][] steps = { new int[] { 85, 100, 16 }, new int[] { 72, 100, 20 }, new int[] { 58, 100, 33 }, new int[] { 42, 100, 50 }, new int[] { 50, 50, 66 }, new int[] { 32, 50, 100 } };
        static readonly int[] film = { 12000000, 8000000, 5000000, 3000000, 1500000, 700000 }; double ms = -1, floor = -1, cost; int calm, rough, stuck = -1; public int Level { get; private set; } public Rhythm() { Level = 2; }
        /// What the person prefers. 0: it decides by itself; 1: sharper, and when the way is full there are fewer pictures instead of worse ones; 2: quicker, lighter than the way would take.
        internal int Taste; int Drawn { get { return Taste == 1 ? Math.Min(Level, 1) : Taste == 2 ? Math.Min(steps.Length - 1, Level + 2) : Level; } }
        public int Quality { get { return steps[Drawn][0]; } } public int Scale { get { return steps[Drawn][1]; } } /* a picture takes at most two fifths of the time of one core until 30 a second, so a slow computer is asked less and a fast one gives more */ public int Every { get { int n = steps[Level][2] * (Taste == 1 && Level > 1 ? 2 : 1); return n >= 33 ? n : Math.Max(n, (int)Math.Min(33, cost * 2.5)); } } public int Bits { get { return film[Taste == 1 ? Math.Max(0, Level - 1) : Drawn]; } } public void Worked(double d) { cost = cost <= 0 ? d : cost * .85 + d * .15; } public int Delay { get { return ms < 0 ? 0 : (int)Math.Min(65000, ms); } }
        /// How many requests the phone keeps open. Each one is answered with the newest picture, so this is also the most that can ever be on the way. A way that became much slower than its own best is full, and then only what the best time asks for goes: more pictures in it would be a queue.
        public int Ahead { get { return ms < 0 ? 2 : Level > 3 ? 1 : Math.Max(1, Math.Min(Live.Ahead, (int)Math.Ceiling((ms > Good ? floor : ms) / Every))); } }
        double Good { get { return Math.Max(90, floor * 1.6 + 50); } }
        /// A picture that is late already tells that the way is full, before it arrives. Each one counts once. turn: its number; d: how long it had been on the way when the phone said that it was not there yet.
        public void Late(int turn, double d) { if (floor < 0 || turn == stuck || d < Good * 1.8) return; stuck = turn; calm = rough = 0; if (Level < steps.Length - 1) Level++; }
        /// How many squares go again sharp in one picture. Half when the last ones made it late, a little more when they did not.
        public int Mend { get { return mend; } } int mend = 80; public void Mended(double d) { if (floor < 0 || d < 0) return; mend = d > Good ? Math.Max(4, mend / 2) : Math.Min(80, mend + 1 + mend / 4); }
        /// A far phone is slow by nature and does not lose quality for it: what counts is how much worse it is than the best this connection has shown.
        public void Heard(double d, int bytes)
        {
            if (d < 0 || d > 60000) return; ms = ms < 0 ? d : d > ms ? ms * .5 + d * .5 : ms * .8 + d * .2; floor = floor < 0 || d < floor ? d : floor + Math.Min(.5, floor * .002); double good = Good;
            if (d > good * 1.8 || ms > good * 1.3) { calm = 0; if (++rough < 2 && d < good * 6) return; rough = 0; if (Level < steps.Length - 1) { Level++; ms = Math.Min(ms, good * 1.2); } } else if (bytes > 4000 && ms < good) { rough = 0; if (++calm < 10) return; calm = 0; if (Level > 0) Level--; }
        }
    }

    /// Where the time of one picture went, in tenths of a millisecond of the clock of this computer: when the request came, when the screen was copied, and how long copying, comparing and packing took. With it the page knows what each part of the way cost.
    sealed class Times { public uint Came, Shot; public int Copy, Compare, Pack; public Func<uint> Now; internal static ushort Small(int n) { return (ushort)Math.Max(0, Math.Min(65535, n)); } }

    /// One answer to the page: 28 bytes that say what it is, 20 more about the time for a page that asks for them, and then the pieces, each with its place.
    static class Frame_
    {
        internal const int Head = 28, Long = 48; internal const byte Yields = 1, Dark = 2, Whole = 4; // Yields: who is at the computer is using the mouse; Dark: the screen cannot be shown now; Whole: a video begins here
        internal static byte[] Build(byte flags, int epoch, int turn, int wide, int high, int x, int y, Rhythm pace, byte kind, int monitors, List<Rectangle> where, IList<byte[]> what, Times t)
        {
            using (MemoryStream m = new MemoryStream()) using (BinaryWriter w = new BinaryWriter(m)) { w.Write((byte)(t == null ? 1 : 2)); w.Write(flags); w.Write((ushort)where.Count); w.Write(epoch); w.Write(turn); w.Write((ushort)wide); w.Write((ushort)high); w.Write((short)x); w.Write((short)y); w.Write((ushort)pace.Delay); w.Write((byte)pace.Level); w.Write((byte)pace.Ahead); w.Write(kind); w.Write((byte)Math.Min(255, monitors)); w.Write((ushort)0); if (t != null) { w.Write(t.Came); w.Write(t.Shot); w.Write(Times.Small(t.Copy)); w.Write(Times.Small(t.Compare)); w.Write(Times.Small(t.Pack)); w.Write((ushort)0); w.Write(t.Now()); } for (int i = 0; i < where.Count; i++) { w.Write((ushort)where[i].X); w.Write((ushort)where[i].Y); w.Write((ushort)where[i].Width); w.Write((ushort)where[i].Height); w.Write(what[i].Length); w.Write(what[i]); } w.Flush(); return m.ToArray(); }
        }
    }
}
