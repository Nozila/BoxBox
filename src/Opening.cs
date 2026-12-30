using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// What is on the screen while the window is being built: two boxes fall and make the letter B, the tyre rolls in, hits them and they become its eyes.
    /// It has its own window and its own thread, is drawn without WPF so that it never waits for the window being built, and leaves the moment that one is ready,
    /// at whatever point it is. Nothing waits for it. It never takes the focus or a click, and it does not show up over a game or on a computer that opens too fast to see it.
    public sealed class Opening
    {
        internal const int Long = 1150, Wide = 480, High = 300, Out = 120, In = 60; const int Hit = 620, Landed = 960, Limit = 20000; const double Small = .62, Tyre = 60 / 250.0; // Small: of the B; Tyre: of the 512 square of the Form
        /// When the B stands complete. A computer that is ready before that would only see a flash.
        internal const int Least = 330; const int Memory = 7, Enough = 3;

        // ---- how long this computer takes, measured here at each opening
        const string Seen_ = "abertura.txt"; static string Kept(string folder, string name) { return Path.Combine(folder, name); }
        internal static List<int> Past(string folder, string name = Seen_) { List<int> l = new List<int>(); try { if (File.Exists(Kept(folder, name))) foreach (string s in File.ReadAllText(Kept(folder, name)).Split(' ')) { int n; if (int.TryParse(s.Trim(), out n) && n > 0 && n < 600000) l.Add(n); } } catch (IOException) { } catch (UnauthorizedAccessException) { } return l; }
        internal static void Learn(string folder, int ms, string name = Seen_) { List<int> l = Past(folder, name); l.Add(Math.Max(1, ms)); while (l.Count > Memory) l.RemoveAt(0); try { File.WriteAllText(Kept(folder, name), string.Join(" ", l.ConvertAll<string>(delegate(int n) { return n.ToString(); }).ToArray())); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// game: one is open. filled: something fills the screen.
        internal static bool Wanted(bool game, bool filled, List<int> past) { if (game || filled) return false; if (past.Count < Enough) return true; List<int> l = new List<int>(past); l.Sort(); return l[l.Count / 2] > Least; }

        // ---- the window
        [StructLayout(LayoutKind.Sequential)] struct Pair { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct Head { public int Size, W, H; public short Planes, Bits; public int Pack, Bytes, X, Y, Used, Main; }
        [DllImport("user32")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref Pair at, ref Pair size, IntPtr from, ref Pair zero, uint key, ref int blend, uint f); [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how); [DllImport("dwmapi")] static extern int DwmFlush();
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr d, ref Head h, uint use, out IntPtr bits, IntPtr s, uint at); [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32")] static extern bool DeleteDC(IntPtr d);
        readonly bool dark, still; volatile bool done; Thread at; /* for whoever measures: how many times it drew and how long that took */ internal volatile int Frames; internal double Spent; Opening(bool dark, bool still) { this.dark = dark; this.still = still; }
        /// still: Windows is without animations, and then it is one picture.
        public static Opening Start(bool dark, bool still) { Opening o = new Opening(dark, still); Thread t = o.at = new Thread(o.Play, 512 * 1024); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.SetApartmentState(ApartmentState.STA); t.Start(); return o; }
        /// The window is there. Can be called from any thread, any number of times.
        public void Done() { done = true; }
        internal bool Over(int ms) { return at.Join(ms); }
        void Play() { try { Show(); } catch (Exception) { } } // it is only the curtain: whatever goes wrong with it, the program opens
        void Show()
        {
            if (done) return; Rectangle room = Screen.FromPoint(Cursor.Position).WorkingArea; double k; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96.0; int w = (int)Math.Round(Wide * k), h = (int)Math.Round(High * k); Head head = new Head(); head.Size = Marshal.SizeOf(typeof(Head)); head.W = w; head.H = -h; head.Planes = 1; head.Bits = 32; IntPtr bits, dc = CreateCompatibleDC(IntPtr.Zero), map = CreateDIBSection(dc, ref head, 0, out bits, IntPtr.Zero, 0), had = SelectObject(dc, map); NativeWindow window = new NativeWindow();
            try
            {
                CreateParams p = new CreateParams(); p.Caption = "Box Box"; p.Style = unchecked((int)0x80000000); p.ExStyle = 0x80000 | 0x80 | 0x8000000 | 0x20 | 0x8; p.X = room.X + (room.Width - w) / 2; p.Y = room.Y + (room.Height - h) / 2; p.Width = w; p.Height = h; window.CreateHandle(p); // layered, no button on the taskbar, never takes the focus, clicks go through, on top
                using (Bitmap b = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits)) using (Graphics g = Graphics.FromImage(b))
                {
                    Plate(g, w, h, k, dark); Stopwatch clock = Stopwatch.StartNew(); double left = -1, last = -100, asked = 0; bool shown = false; while (true)
                    {
                        Application.DoEvents(); double ms = clock.Elapsed.TotalMilliseconds; if (done && left < 0) { left = ms; if (still || !shown) break; } if (ms > Limit) break; if (ms - asked > 400) { asked = ms; if (Senses.Filled) break; } /* a game that opened meanwhile is not covered */
                        double seen = still ? 1 : Math.Min(1, ms / In) * (left < 0 ? 1 : 1 - (ms - left) / Out); if (left >= 0 && seen <= 0) break; if (!still || !shown) { if (still) Picture(g, k, dark); else Scene(g, ms, k, dark); g.Flush(); Pair at = new Pair { X = p.X, Y = p.Y }, size = new Pair { X = w, Y = h }, zero = new Pair(); int blend = 0x01000000 | (int)(255 * Math.Max(0, seen)) << 16; UpdateLayeredWindow(window.Handle, IntPtr.Zero, ref at, ref size, dc, ref zero, 0, ref blend, 2); Frames++; Spent += clock.Elapsed.TotalMilliseconds - ms; }
                        if (!shown) { shown = true; ShowWindow(window.Handle, 8); } last = ms; if (still) { Thread.Sleep(15); continue; } do { double before = clock.Elapsed.TotalMilliseconds; if (DwmFlush() != 0 || clock.Elapsed.TotalMilliseconds - before < 1) Thread.Sleep(5); } while (clock.Elapsed.TotalMilliseconds - last < 15); // with the screen, and never more than some 60 times a second
                    }
                }
            }
            finally { if (window.Handle != IntPtr.Zero) window.DestroyHandle(); SelectObject(dc, had); DeleteObject(map); DeleteDC(dc); }
        }

        // ---- the drawing: a scene of 480 by 300 with zero in the middle
        static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); } static Skin Skin_(bool dark) { return Palette.All[0].For(dark); }
        static double Part(double m, double a, double b) { return Math.Max(0, Math.Min(1, (m - a) / (b - a))); } static double Mix(double a, double b, double t) { return a + (b - a) * t; }
        /// The surface behind it, which is the color the window will have.
        internal static void Plate(Graphics g, int w, int h, double k, bool dark) { g.Clear(Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath p = Strip.Round(new RectangleF(.5f, .5f, w - 1, h - 1), (float)(Round * k))) using (SolidBrush b = new SolidBrush(Of(Skin_(dark).Body))) using (Pen edge = new Pen(dark ? Color.FromArgb(52, 255, 255, 255) : Color.FromArgb(40, 0, 0, 0), Math.Max(1, (float)k))) { g.FillPath(b, p); g.DrawPath(edge, p); } }
        const int Round = 20;
        /// Everything inside the edge, back to the empty surface, and nothing drawn after can leave it.
        static void Stage(Graphics g, double k, bool dark)
        {
            g.ResetTransform(); g.ResetClip(); int edge = (int)Math.Ceiling(k) + 1, c = (int)Math.Ceiling(Round * k) + 1, w = (int)Math.Round(Wide * k), h = (int)Math.Round(High * k); Rectangle a = new Rectangle(c, edge, w - 2 * c, h - 2 * edge), b = new Rectangle(edge, c, w - 2 * edge, h - 2 * c); using (SolidBrush s = new SolidBrush(Of(Skin_(dark).Body))) { g.FillRectangle(s, a); g.FillRectangle(s, b); } using (Region r = new Region(a)) { r.Union(b); g.SetClip(r, CombineMode.Replace); }
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TranslateTransform(w / 2f, h / 2f); g.ScaleTransform((float)k, (float)k);
        }
        /// The boxes of the B, the upper one first: middle, size, corners at the left and at the right, and the hole.
        sealed class Crate { public double X, Y, W, H, Left, Right, Off, HoleW, HoleH, HoleR; public Crate To(Crate o, double t) { return new Crate { W = Mix(W, o.W, t), H = Mix(H, o.H, t), Left = Mix(Left, o.Left, t), Right = Mix(Right, o.Right, t), Off = Mix(Off, o.Off, t), HoleW = Mix(HoleW, o.HoleW, t), HoleH = Mix(HoleH, o.HoleH, t), HoleR = Mix(HoleR, o.HoleR, t) }; } }
        static readonly Crate[] B = { new Crate { X = -11, Y = -49, W = 126, H = 82, Left = 3, Right = 28, Off = 1, HoleW = 52, HoleH = 22, HoleR = 4 }, new Crate { X = -2, Y = 46, W = 144, H = 88, Left = 3, Right = 30, Off = 1, HoleW = 68, HoleH = 24, HoleR = 4 } };
        /// The same box, already as one of the eyes, in the scale of the B.
        static readonly Crate Eye = Eye_(); static Crate Eye_() { Form f = Form.All[0]; Stare s = Stare.Of(Mood.Calm); double z = Tyre / Small, w = f.EyeWide * z, hole = w * s.Pupil; return new Crate { W = w, H = f.EyeHigh * z, Left = w * s.Round, Right = w * s.Round, HoleW = hole, HoleH = hole, HoleR = hole * .12 }; }
        static void Put(Graphics g, Brush b, Crate c, double x, double y, double z, double wide, double high, double turn)
        {
            double a = turn * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a); double[] box = Stare.Box(c.W, c.H, c.Left, c.Right), hole = Stare.Box(c.HoleW, c.HoleH, c.HoleR, c.HoleR); for (int i = 0; i < hole.Length; i += 2) hole[i] += c.Off;
            foreach (double[] p in new double[][] { box, hole }) for (int i = 0; i < p.Length; i += 2) { double px = p[i] * wide, py = c.H / 2 + (p[i + 1] - c.H / 2) * high, sx = (px + py * Stare.Lean) * z, sy = py * z; p[i] = x + sx * cos - sy * sin; p[i + 1] = y + sx * sin + sy * cos; } Mark.Fill(g, b, box, hole);
        }
        static void Wheel(Graphics g, Skin s, double x, double turn, double lookX, double lookY, double shut, bool eyes)
        {
            GraphicsState was = g.Save(); g.TranslateTransform((float)x, 0); g.ScaleTransform((float)Tyre, (float)Tyre); Mark.Tyre(g, Form.All[0], s, s.A1, turn, 0); if (eyes) using (SolidBrush lit = new SolidBrush(Of(s.Eye1))) for (int i = -1; i <= 1; i += 2) Mark.Fill(g, lit, Stare.Of(Mood.Calm).Eye(Form.All[0], i, lookX, lookY, shut, 0)); g.Restore(was);
        }
        static uint Ink(bool dark) { return dark ? Skin_(true).A1 : 0x17181B; } // the B: yellow on dark, and black on light, where yellow would not be read
        static uint Blend(uint a, uint b, double t) { uint r = 0; for (int s = 0; s < 24; s += 8) r |= (uint)Math.Round(Mix(a >> s & 255, b >> s & 255, t)) << s; return r; }
        /// The scene at a moment, in milliseconds. After the end the tyre goes on rolling in place, for as long as it takes.
        internal static void Scene(Graphics g, double m, double k, bool dark)
        {
            Stage(g, k, dark); Skin s = Skin_(dark); const double ray = 60; double after = Math.Max(0, m - Long), x = m < 400 ? -330 : m < Hit ? Mix(-330, -112, (m - 400) / (Hit - 400)) : Mix(-112, 0, 1 - Math.Pow(1 - Part(m, Hit, 900), 3)), shut = Math.Sin(Part(m, 1010, Long - 10) * Math.PI);
            if (m >= 400) Wheel(g, s, x, x / ray * 180 / Math.PI + after * .42 % 360, after > 0 ? Math.Sin(after * .003) * .75 : 0, after > 0 ? -.35 * Math.Min(1, after / 200) : 0, shut, m >= Landed); if (m >= Landed) return;
            for (int i = 0; i < 2; i++)
            {
                Crate c = B[i]; int from = i == 0 ? 120 : 0, to = i == 0 ? 330 : 190; if (m < from) continue; double fall = Part(m, from, to), low = .1 * Math.Sin(Part(m, to, to + 90) * Math.PI) + (i == 0 ? 0 : .06 * Math.Sin(Part(m, 330, 420) * Math.PI)), ox = c.X * Small, oy = c.Y * Small - (1 - fall * fall) * 300, z = Small, turn = 0; uint ink = Ink(dark);
                if (m > Hit) { double t = Part(m, Hit, Landed), u = t < .5 ? 2 * t * t : 1 - 2 * (1 - t) * (1 - t), high = Math.Sin(t * Math.PI); int side = i == 0 ? -1 : 1; c = c.To(Eye, u); ox = Mix(ox, x + side * Form.All[0].Apart * Tyre, u); oy = Mix(oy, 0, u) - high * (i == 0 ? 62 : 26); turn = high * 30 * side; ink = Blend(ink, s.Eye1, u); }
                using (SolidBrush b = new SolidBrush(Of(ink))) Put(g, b, c, ox, oy, z, 1 + low * .5, 1 - low, turn);
            }
        }
        /// The one picture of a Windows without animations: the B and the tyre, side by side.
        internal static void Picture(Graphics g, double k, bool dark) { Stage(g, k, dark); using (SolidBrush b = new SolidBrush(Of(Ink(dark)))) for (int i = 0; i < 2; i++) Put(g, b, B[i], -61 + B[i].X * Small, B[i].Y * Small, Small, 1, 1, 0); Wheel(g, Skin_(dark), 59, 0, -.5, 0, 0, true); }
        internal static Bitmap Still(double ms, double k, bool dark) { int w = (int)Math.Round(Wide * k), h = (int)Math.Round(High * k); Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(b)) { Plate(g, w, h, k, dark); if (ms < 0) Picture(g, k, dark); else Scene(g, ms, k, dark); } return b; }
    }
}
