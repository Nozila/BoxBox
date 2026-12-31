using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace BoxBox
{
    /// How the keyboard of this computer is laid out: the shape Windows was told it has, and whether it has the block of numbers. What is on each key comes from Windows too.
    sealed class Board_
    {
        internal sealed class Key { public int Scan; public string Say; public Point[] Foot; public double Mid; /* where its middle is, across */ public bool Word; }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetKeyboardLayoutName(StringBuilder name);
        [DllImport("user32")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint MapVirtualKeyEx(uint code, uint kind, IntPtr layout);
        [StructLayout(LayoutKind.Sequential)] struct Near { public IntPtr Device; public uint Kind; }
        [DllImport("user32")] static extern uint GetRawInputDeviceList([Out] Near[] all, ref uint count, uint size);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr device, uint what, byte[] data, ref uint size);

        internal readonly List<Key> Keys = new List<Key>(); internal double Wide, Deep; internal string Shape; /* abnt, iso or ansi */ internal bool Numbers, Apart; /* a keyboard of its own, that is not in the body of a computer */
        const double Aisle = .2; /* between the letters and the numbers */
        static readonly Dictionary<int, string> named = new Dictionary<int, string> { { 0x01, "Esc" }, { 0x0E, "←" }, { 0x0F, "Tab" }, { 0x3A, "Caps" }, { 0x1C, "Enter" }, { 0x2A, "Shift" }, { 0x36, "Shift" }, { 0x1D, "Ctrl" }, { 0x11D, "Ctrl" }, { -1, "Fn" }, { 0x15B, "Win" }, { 0x38, "Alt" }, { 0x138, "Alt" }, { 0x39, "" }, { 0x14B, "←" }, { 0x148, "↑" }, { 0x150, "↓" }, { 0x14D, "→" }, { 0x137, "Prt" }, { 0x46, "Scr" }, { -2, "Pau" }, { 0x15D, "Menu" }, { 0x152, "Ins" }, { 0x153, "Del" }, { 0x147, "Home" }, { 0x14F, "End" }, { 0x149, "PgUp" }, { 0x151, "PgDn" }, { 0x45, "Num" }, { 0x135, "/" }, { 0x37, "*" }, { 0x4A, "-" }, { 0x4E, "+" }, { 0x11C, "Enter" }, { 0x47, "7" }, { 0x48, "8" }, { 0x49, "9" }, { 0x4B, "4" }, { 0x4C, "5" }, { 0x4D, "6" }, { 0x4F, "1" }, { 0x50, "2" }, { 0x51, "3" }, { 0x52, "0" }, { 0x53, "," } };
        /// For the pictures: the keyboard sold in Brazil, whatever the computer that takes them has.
        static readonly Dictionary<int, string> abnt = new Dictionary<int, string> { { 0x29, "'" }, { 0x0C, "-" }, { 0x0D, "=" }, { 0x1A, "´" }, { 0x1B, "[" }, { 0x27, "Ç" }, { 0x28, "~" }, { 0x2B, "]" }, { 0x33, "," }, { 0x34, "." }, { 0x35, ";" }, { 0x73, "/" }, { 0x56, "\\" } };
        const string Letters = "1234567890"; static readonly string[] plain = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };

        static Board_ here, sample; internal static Board_ Sample { get { return sample ?? (sample = new Board_("abnt", true, false)); } }
        /// Read once: a keyboard does not change its shape while the window is open.
        internal static Board_ Here { get { if (here == null) { bool numbers = true; string shape = "ansi"; try { shape = Shape_(); numbers = Numbers_(); } catch (Exception) { } here = new Board_(shape, numbers, true); } return here; } }
        static string Shape_() { StringBuilder s = new StringBuilder(9); return GetKeyboardLayoutName(s) ? Kind(s.ToString()) : "ansi"; }
        /// The shape that goes with a layout of Windows: 00010416 is the Brazilian one with the key of the slash; the American ones have the straight Enter.
        internal static string Kind(string layout)
        {
            layout = (layout ?? "").ToLowerInvariant().PadLeft(8, '0'); if (layout == "00010416") return "abnt"; string tongue = layout.Substring(4); return tongue == "0409" || layout == "00000416" || tongue == "0404" || tongue == "0804" || tongue == "0412" || tongue == "041e" ? "ansi" : "iso";
        }
        /// Keyboards tell how many keys they have. One with fewer than ninety has no block of numbers; when none tells, it is drawn with it.
        static bool Numbers_()
        {
            uint n = 0, each = (uint)Marshal.SizeOf(typeof(Near)); GetRawInputDeviceList(null, ref n, each); if (n == 0) return true; Near[] all = new Near[n]; if (GetRawInputDeviceList(all, ref n, each) == uint.MaxValue) return true; int most = 0; foreach (Near d in all) { if (d.Kind != 1) continue; uint size = 32; byte[] b = new byte[32]; BitConverter.GetBytes(32).CopyTo(b, 0); if (GetRawInputDeviceInfo(d.Device, 0x2000000b, b, ref size) == uint.MaxValue) continue; most = Math.Max(most, BitConverter.ToInt32(b, 28)); } return most == 0 || most > 90;
        }

        internal Board_(string shape, bool numbers, bool real)
        {
            Shape = shape; Numbers = numbers; Wide = numbers ? 19 + Aisle : 15; IntPtr at = real ? GetKeyboardLayout(0) : IntPtr.Zero; const double top = .76, step = .92; Deep = step + 5;
            Action<int, double, double, double, double> put = delegate(int scan, double x, double y, double w, double d) { Add(scan, at, new Point[] { new Point(x, y), new Point(x + w, y), new Point(x + w, y + d), new Point(x, y + d) }, x + w / 2); };
            Action<int, double, string> row = delegate(int line, double x, string keys) { double y = line == 0 ? 0 : step + line - 1; foreach (string k in keys.Split(' ')) { string[] p = k.Split(':'); double w = p.Length > 1 ? double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) : 1; int scan = p[0] == "fn" ? -1 : Convert.ToInt32(p[0], 16); if (p[0] != "0") put(scan, x, y, w, line == 0 ? top : 1); x += w; } };
            row(0, 0, "01 3B 3C 3D 3E 3F 40 41 42 43 44 57 58" + (numbers ? " 137 153" : " 137 153")); if (numbers) row(0, 15 + Aisle, "147 14F 149 151");
            row(1, 0, "29 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E:2"); bool bent = shape != "ansi"; row(2, 0, "0F:1.5 10 11 12 13 14 15 16 17 18 19 1A 1B" + (bent ? "" : " 2B:1.5")); row(3, 0, "3A:1.75 1E 1F 20 21 22 23 24 25 26 27 28" + (bent ? " 2B" : " 1C:2.25"));
            if (bent) { double y = step + 1; Add(0x1C, at, new Point[] { new Point(13.5, y), new Point(15, y), new Point(15, y + 2), new Point(13.75, y + 2), new Point(13.75, y + 1), new Point(13.5, y + 1) }, 14.3); }
            row(4, 0, shape == "abnt" ? "2A:1.25 56 2C 2D 2E 2F 30 31 32 33 34 35 73 36:1.75" : shape == "iso" ? "2A:1.25 56 2C 2D 2E 2F 30 31 32 33 34 35 36:2.75" : "2A:2.25 2C 2D 2E 2F 30 31 32 33 34 35 36:2.75");
            row(5, 0, "1D:1.25 fn 15B 38:1.25 39:5.5 138 11D 14B 0 14D"); { double y = step + 4; put(0x148, 13, y, 1, .5); put(0x150, 13, y + .5, 1, .5); }
            if (numbers) { double x = 15 + Aisle; row(1, x, "45 135 37 4A"); row(2, x, "47 48 49"); row(3, x, "4B 4C 4D"); row(4, x, "4F 50 51"); row(5, x, "52:2 53"); put(0x4E, x + 3, step + 1, 1, 2); put(0x11C, x + 3, step + 3, 1, 2); }
        }
        /// A keyboard from outside. size: "" with everything, "tkl" without the numbers, "small" only the letters and the row of functions.
        internal static Board_ Outer(string shape, string size, bool real) { return new Board_(shape, size ?? "", real, 0); }
        Board_(string shape, string size, bool real, int none)
        {
            const double gap = .3, top = .92, step = 1.2; Apart = true; Shape = shape; Numbers = size == ""; double side = 15 + gap, block = side + 3 + gap; Wide = size == "small" ? 15 : size == "tkl" ? 18 + gap : block + 4; Deep = step + 5; IntPtr at = real ? GetKeyboardLayout(0) : IntPtr.Zero;
            Action<int, double, double, double, double> put = delegate(int scan, double x, double y, double w, double d) { Add(scan, at, new Point[] { new Point(x, y), new Point(x + w, y), new Point(x + w, y + d), new Point(x, y + d) }, x + w / 2); };
            Action<int, double, string> row = delegate(int line, double x, string keys) { double y = line == 0 ? 0 : step + line - 1; foreach (string k in keys.Split(' ')) { string[] p = k.Split(':'); double w = p.Length > 1 ? double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) : 1; int scan = p[0] == "pau" ? -2 : p[0] == "fn" ? -1 : Convert.ToInt32(p[0], 16); if (p[0] != "0") put(scan, x, y, w, line == 0 ? top : 1); x += w; } };
            row(0, 0, "01 0 3B 3C 3D 3E 0:.5 3F 40 41 42 0:.5 43 44 57 58"); row(1, 0, "29 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E:2"); bool bent = shape != "ansi"; row(2, 0, "0F:1.5 10 11 12 13 14 15 16 17 18 19 1A 1B" + (bent ? "" : " 2B:1.5")); row(3, 0, "3A:1.75 1E 1F 20 21 22 23 24 25 26 27 28" + (bent ? " 2B" : " 1C:2.25"));
            if (bent) { double y = step + 1; Add(0x1C, at, new Point[] { new Point(13.5, y), new Point(15, y), new Point(15, y + 2), new Point(13.75, y + 2), new Point(13.75, y + 1), new Point(13.5, y + 1) }, 14.3); }
            row(4, 0, shape == "abnt" ? "2A:1.25 56 2C 2D 2E 2F 30 31 32 33 34 35 73 36:1.75" : shape == "iso" ? "2A:1.25 56 2C 2D 2E 2F 30 31 32 33 34 35 36:2.75" : "2A:2.25 2C 2D 2E 2F 30 31 32 33 34 35 36:2.75"); row(5, 0, "1D:1.25 15B:1.25 38:1.25 39:6.25 138:1.25 fn:1.25 15D:1.25 11D:1.25"); if (size == "small") return;
            row(0, side, "137 46 pau"); row(1, side, "152 147 149"); row(2, side, "153 14F 151"); row(4, side, "0 148"); row(5, side, "14B 150 14D"); if (size == "tkl") return;
            row(1, block, "45 135 37 4A"); row(2, block, "47 48 49"); row(3, block, "4B 4C 4D"); row(4, block, "4F 50 51"); row(5, block, "52:2 53"); put(0x4E, block + 3, step + 1, 1, 2); put(0x11C, block + 3, step + 3, 1, 2);
        }
        void Add(int scan, IntPtr at, Point[] foot, double mid) { string s; bool word = named.TryGetValue(scan, out s); if (!word && scan >= 0x3B && scan <= 0x44) { s = "F" + (scan - 0x3A); word = true; } if (scan == 0x57 || scan == 0x58) { s = "F" + (scan - 0x57 + 11); word = true; } if (!word) s = At(scan, at); Keys.Add(new Key { Scan = scan, Say = s ?? "", Foot = foot, Mid = mid, Word = word && s.Length > 1 }); }
        static string At(int scan, IntPtr layout)
        {
            string s; if (layout == IntPtr.Zero) { if (abnt.TryGetValue(scan, out s)) return s; if (scan >= 2 && scan <= 11) return Letters[scan - 2].ToString(); int i = scan >= 0x2C ? 2 : scan >= 0x1E ? 1 : 0, n = scan - new int[] { 0x10, 0x1E, 0x2C }[i]; return n >= 0 && n < plain[i].Length ? plain[i][n].ToString() : ""; }
            uint key = MapVirtualKeyEx((uint)scan, 3, layout), c = key == 0 ? 0 : MapVirtualKeyEx(key, 2, layout) & 0xFFFF; return c < 33 ? "" : char.ToUpper((char)c).ToString();
        }
    }

    /// The keys that are down in this window, only to sink the same ones in the drawing. It sees what Windows already delivers to this window and nothing else: no hook, no other program,
    /// nothing while a password is being typed, and nothing is kept, not even in what order. It listens only while a drawing is on the screen.
    static class Pressed
    {
        internal static readonly HashSet<int> Down = new HashSet<int>(); static readonly List<Keybed> seen = new List<Keybed>();
        internal static void Join(Keybed k) { if (seen.Contains(k)) return; seen.Add(k); if (seen.Count == 1) ComponentDispatcher.ThreadPreprocessMessage += Heard; }
        internal static void Leave(Keybed k) { if (!seen.Remove(k) || seen.Count > 0) return; ComponentDispatcher.ThreadPreprocessMessage -= Heard; Down.Clear(); }
        static void Heard(ref MSG m, ref bool done)
        {
            if (m.message != 0x100 && m.message != 0x101 && m.message != 0x104 && m.message != 0x105) return; bool down = (m.message & 1) == 0; if (down && Keyboard.FocusedElement is System.Windows.Controls.PasswordBox) { Down.Clear(); return; } int scan = Scan(m.lParam.ToInt64()); if (down ? Down.Add(scan) : Down.Remove(scan)) foreach (Keybed k in seen) k.Wake();
        }
        /// The place of the key in the keyboard, out of what comes with the message. The right Shift and Num come marked as if they were of the other block.
        internal static int Scan(long l) { int s = (int)(l >> 16) & 0xFF; return (l >> 24 & 1) != 0 && s != 0x36 && s != 0x45 ? s | 0x100 : s; }
    }

    /// The keyboard as the thing it is: a body with an edge, keys with a top and sides, and the light that gets out from under them, in the colours it has at this moment. The same drawing is
    /// used small in the menu and big in the page of the desk. It only moves while it is on the screen and its window is the one in use.
    public sealed class Keybed : FrameworkElement
    {
        /// Under a key: its light. The brushes are the same objects all the time, so that a new colour is only a new number in them, and nothing is drawn again.
        sealed class Zone
        {
            readonly SolidColorBrush bleed = new SolidColorBrush(), legend = new SolidColorBrush(), wash = new SolidColorBrush(); readonly GradientStop[] low = new GradientStop[2], halo = new GradientStop[3]; public readonly LinearGradientBrush Front, Side; public readonly RadialGradientBrush Halo; public Brush Bleed { get { return bleed; } } public Brush Legend { get { return legend; } } public Brush Wash { get { return wash; } } Color was; bool lit, told;
            public Zone()
            {
                Front = Fade(0, Color.FromRgb(28, 29, 34)); Side = Fade(1, Color.FromRgb(19, 20, 23)); Halo = new RadialGradientBrush(); for (int i = 0; i < 3; i++) { halo[i] = new GradientStop(Colors.Transparent, i * .5); Halo.GradientStops.Add(halo[i]); }
            }
            LinearGradientBrush Fade(int i, Color top) { LinearGradientBrush b = new LinearGradientBrush(); b.StartPoint = new Point(0, 0); b.EndPoint = new Point(0, 1); b.GradientStops.Add(new GradientStop(top, 0)); b.GradientStops.Add(new GradientStop(top, .18)); b.GradientStops.Add(low[i] = new GradientStop(top, 1)); return b; }
            static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
            static Color Thin(Color c, double a) { return Color.FromArgb((byte)(a * 255), c.R, c.G, c.B); }
            public void Lit(Color c, bool on)
            {
                if (told && on == lit && c == was) return; told = true; was = c; lit = on; double much = on ? Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0 : 0; Color dark = Color.FromRgb(15, 16, 19); bleed.Color = on ? c : dark; low[0].Color = Mix(dark, c, on ? .50 : 0); low[1].Color = Mix(dark, c, on ? .42 : 0); legend.Color = on ? Mix(Color.FromRgb(120, 122, 132), Mix(c, Colors.White, .22), Math.Min(1, much * 1.6)) : Color.FromRgb(126, 128, 140); wash.Color = on ? Thin(c, .34) : Color.FromArgb(40, 255, 255, 255); halo[0].Color = Thin(c, .40 * much); halo[1].Color = Thin(c, .15 * much); halo[2].Color = Thin(c, 0);
            }
        }
        sealed class Cap { public Board_.Key Of; public DrawingVisual See = new DrawingVisual(); public int In; public double Sunk, To; }

        const double Tilt = 41 * Math.PI / 180, Far = 30, Rim = .38; double High { get { return board.Apart ? .62 : .46; } } double Thick { get { return board.Apart ? 1.15 : .75; } } double Lip { get { return board.Apart ? .38 : .5; } } /* in keys: how high a key stands, how thick the body is, and how much of it is seen around */
        internal static Func<Color[]> Lights; internal static Func<bool> On; /// Where the colours of this moment come from, and whether the light is on.
        internal static readonly HashSet<int> SampleDown = new HashSet<int>(); /// Only for the pictures: keys that are held down.
        readonly VisualCollection all; readonly DrawingVisual under = new DrawingVisual(); readonly Zone[] zones = { new Zone(), new Zone(), new Zone() }; readonly List<Cap> caps = new List<Cap>(); readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render); Window over; Board_ board; double k, left, top, built; Typeface face; readonly bool sample; bool moving;

        internal Func<Color[]> Own; internal bool Deaf; /* its own colours, and not the ones of the desk; and another keyboard is the one being used */ internal static bool Sampled; public Keybed() : this(Sampled ? Board_.Sample : Board_.Here, Sampled) { }
        internal Keybed(Board_ b, bool still)
        {
            board = b; sample = still; all = new VisualCollection(this); all.Add(under); List<Board_.Key> l = new List<Board_.Key>(b.Keys); double mid = b.Wide / 2; /* what is behind first, and in each row from the ends to the middle: the tops lean out over what is beside them */ l.Sort(delegate(Board_.Key x, Board_.Key y) { int c = Math.Round(x.Foot[0].Y, 2).CompareTo(Math.Round(y.Foot[0].Y, 2)); return c != 0 ? c : Math.Abs(y.Mid - mid).CompareTo(Math.Abs(x.Mid - mid)); });
            foreach (Board_.Key x in l) { Cap c = new Cap { Of = x, In = Math.Max(0, Math.Min(2, (int)(x.Mid / (b.Wide / 3)))) }; if (still && SampleDown != null && SampleDown.Contains(x.Scan)) c.Sunk = c.To = 1; caps.Add(c); all.Add(c.See); }
            timer.Interval = TimeSpan.FromMilliseconds(33); timer.Tick += delegate { Beat(); }; IsVisibleChanged += delegate { Follow(); }; Loaded += delegate { Window w = Window.GetWindow(this); if (w == over) { Follow(); return; } Part(); over = w; if (w != null) { w.Activated += Follow_; w.Deactivated += Follow_; } Follow(); }; Unloaded += delegate { Part(); Follow(); };
        }
        void Part() { if (over == null) return; over.Activated -= Follow_; over.Deactivated -= Follow_; over = null; }
        void Follow_(object o, EventArgs e) { Follow(); }
        /// Nothing runs with the drawing out of the screen or with another program in front.
        void Follow() { bool on = !sample && IsVisible && over != null && over.IsActive && over.WindowState != WindowState.Minimized; if (on) { Pressed.Join(this); if (!timer.IsEnabled) timer.Start(); } else { timer.Stop(); Pressed.Leave(this); if (!sample) foreach (Cap c in caps) if (c.Sunk > 0 || c.To > 0) { c.Sunk = c.To = 0; Draw(c); } moving = false; } if (IsVisible) Tint(); }
        /// How far down a key is, from 0 to 1; only the tests ask.
        internal double SunkAt(int scan) { foreach (Cap c in caps) if (c.Of.Scan == scan) return c.Sunk; return -1; }
        internal bool Runs { get { return timer.IsEnabled; } }
        internal void Wake() { if (Deaf) return; foreach (Cap c in caps) { double to = Pressed.Down.Contains(c.Of.Scan) ? 1 : 0; if (to != c.To) { c.To = to; moving = true; } } if (moving) Beat(); }
        /// Goes down at once and comes back a little slower, as a key does.
        void Beat() { Tint(); if (!moving) return; moving = false; bool jump = !SystemParameters.ClientAreaAnimation; foreach (Cap c in caps) { if (c.Sunk == c.To) continue; c.Sunk = jump ? c.To : c.To > c.Sunk ? Math.Min(1, c.Sunk + .5) : Math.Max(0, c.Sunk - .28); moving |= c.Sunk != c.To; Draw(c); } }
        internal void Tint() { Color[] now = Own != null ? Own() : Lights == null ? null : Lights(); bool on = On == null || On(); for (int i = 0; i < 3; i++) zones[i].Lit(now == null || now.Length == 0 ? Colors.Gray : now[Math.Min(i, now.Length - 1)], on && now != null); }

        // ---- the point of view
        Point See(double x, double y, double z) { double u = y - board.Deep / 2, down = u * Math.Cos(Tilt) - z * Math.Sin(Tilt), near = u * Math.Sin(Tilt) + z * Math.Cos(Tilt), s = Far / (Far - near); return new Point(left + (x - board.Wide / 2) * s * k, top + down * s * k); }
        Rect Edge() { k = 1; left = top = 0; Rect r = Rect.Empty; foreach (double x in new double[] { -Rim, board.Wide + Rim }) foreach (double y in new double[] { -Rim, board.Deep + Lip }) foreach (double z in new double[] { -Thick, High }) r.Union(See(x, y, z)); return r; }
        const double Beside = .7, Below = .95; double Above { get { return board.Apart ? .85 : .12; } } /* room for the light around it, in keys */
        /// As tall as the width asks for.
        internal double Tall(double wide) { double was = k, l = left, t = top; Rect r = Edge(); k = was; left = l; top = t; return wide / (r.Width + 2 * Beside) * (r.Height + Above + Below); }
        /// And as wide as the height lets it be.
        internal double Wide(double high) { return 1000 * high / Tall(1000); }
        protected override Size MeasureOverride(Size room) { double w = double.IsInfinity(room.Width) ? 760 : room.Width, h = Tall(w); if (!double.IsInfinity(room.Height) && h > room.Height) { w *= room.Height / h; h = room.Height; } return new Size(w, h); }
        protected override Size ArrangeOverride(Size size) { if (Math.Abs(size.Width - built) > .5 && size.Width > 20) { built = size.Width; Rect r = Edge(); double wide = size.Width, scale = Math.Min(wide / (r.Width + 2 * Beside), size.Height / (r.Height + Above + Below)); k = scale; left = wide / 2 - (r.Left + r.Width / 2) * scale; top = (Above - r.Top) * scale; Draw(); } return size; }
        protected override int VisualChildrenCount { get { return all == null ? 0 : all.Count; } } protected override Visual GetVisualChild(int i) { return all[i]; }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }

        // ---- the drawing
        static Point[] Flat(double x, double y, double w, double d) { return new Point[] { new Point(x, y), new Point(x + w, y), new Point(x + w, y + d), new Point(x, y + d) }; }
        /// Every side moved in by so much; the corner in the middle of a bent key moves with the two that make it.
        internal static Point[] Inset(Point[] f, double x, double back, double front)
        {
            Point[] to = new Point[f.Length]; for (int i = 0; i < f.Length; i++) { Point a = f[(i + f.Length - 1) % f.Length], b = f[i], c = f[(i + 1) % f.Length]; double dx = 0, dy = 0; foreach (Point[] e in new Point[][] { new Point[] { a, b }, new Point[] { b, c } }) { if (Math.Abs(e[0].Y - e[1].Y) < 1e-9) dy = e[1].X > e[0].X ? back : -front; else dx = e[1].Y > e[0].Y ? -x : x; } to[i] = new Point(b.X + dx, b.Y + dy); } return to;
        }
        Point[] Seen(Point[] foot, double z, double round) { Point[] r = Rounded(foot, round); for (int i = 0; i < r.Length; i++) r[i] = See(r[i].X, r[i].Y, z); return r; }
        const int Bend = 4; static Point[] Rounded(Point[] f, double r)
        {
            Point[] to = new Point[f.Length * (Bend + 1)]; int n = 0; for (int i = 0; i < f.Length; i++) { Point b = f[i]; Vector u = f[(i + f.Length - 1) % f.Length] - b, v = f[(i + 1) % f.Length] - b; double q = Math.Min(r, Math.Min(u.Length, v.Length) / 2); u.Normalize(); v.Normalize(); for (int j = 0; j <= Bend; j++) { double t = j / (double)Bend; to[n++] = b + u * q * (1 - t) * (1 - t) + v * q * t * t; } } return to;
        }
        static Geometry Whole(Point[] p) { StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(p[0], true, true); for (int i = 1; i < p.Length; i++) c.LineTo(p[i], true, true); } g.Freeze(); return g; }
        /// The sides that are turned to who looks, between a foot and a top: the ones in front, and the ones at the left and at the right.
        static Geometry[] Sides(Point[] foot, Point[] top)
        {
            StreamGeometry front = new StreamGeometry(), side = new StreamGeometry(); front.FillRule = side.FillRule = FillRule.Nonzero; using (StreamGeometryContext a = front.Open()) using (StreamGeometryContext b = side.Open()) for (int i = 0; i < foot.Length; i++)
            {
                int j = (i + 1) % foot.Length; Point[] q = { foot[i], foot[j], top[j], top[i] }; double turn = 0; for (int n = 0; n < 4; n++) turn += q[n].X * q[(n + 1) % 4].Y - q[(n + 1) % 4].X * q[n].Y; if (turn <= 0) continue; StreamGeometryContext c = Math.Abs(foot[j].X - foot[i].X) > Math.Abs(foot[j].Y - foot[i].Y) * 1.2 ? a : b; c.BeginFigure(q[0], true, true); for (int n = 1; n < 4; n++) c.LineTo(q[n], false, false);
            } front.Freeze(); side.Freeze(); return new Geometry[] { front, side };
        }
        static Brush Fall(uint a, uint b) { LinearGradientBrush g = new LinearGradientBrush(Face.Of(a), Face.Of(b), 90); g.Freeze(); return g; }
        static Pen Line(byte alpha, double thick) { Pen p = new Pen(new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255)), thick); p.LineJoin = PenLineJoin.Round; p.Freeze(); return p; }
        static readonly Brush shellTop = Fall(0x1B1C20, 0x131418), shellFront = Fall(0x24262B, 0x0B0C0F), shellSide = Fall(0x191A1E, 0x0A0B0D), capTop = Fall(0x3A3C44, 0x24262B), capDish = Fall(0x292B31, 0x1E1F24); static readonly Pen shellLine = Line(34, 1), capLine = Line(26, .8);
        void Draw()
        {
            using (DrawingContext d = under.RenderOpen())
            {
                double wide = board.Wide, at = board.Deep + .75; for (int i = 0; i < 3; i++) { Point c = See(wide * (i + .5) / 3, at, -.8); d.DrawEllipse(zones[i].Halo, null, c, 5.4 * k, 1.75 * k); }
                Point[] body = Flat(-Rim, -Rim, wide + 2 * Rim, board.Deep + Rim + Lip), foot = Seen(body, -Thick, .4), top_ = Seen(body, 0, .4); Geometry[] s = Sides(foot, top_); if (board.Apart) Cable(d); d.DrawGeometry(shellSide, null, s[1]); d.DrawGeometry(shellFront, null, s[0]); d.DrawGeometry(shellTop, shellLine, Whole(top_));
                /* the light that gets out from under each key, weaker as it goes away from it */ foreach (Cap c in caps) for (int i = 0; i < 3; i++) { d.PushOpacity(i == 0 ? .28 : i == 1 ? .5 : .75); d.DrawGeometry(zones[c.In].Bleed, null, Whole(Seen(Inset(c.Of.Foot, i * .038 - .045, i * .038 - .045, i * .038 - .045), .01, .13))); d.Pop(); }
            }
            foreach (Cap c in caps) { if (sample) c.Sunk = c.To = SampleDown.Contains(c.Of.Scan) ? 1 : 0; /* the scene says it after the board was made */ Draw(c); } Tint();
        }
        /// The cable that goes behind the desk: it is what says at once that this one is not part of a computer.
        void Cable(DrawingContext d) { double x = board.Wide * .42; Point a = See(x, -Rim, -.5), b = See(x + .3, -Rim - 1.1, -.9); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(a, false, false); c.QuadraticBezierTo(new Point(a.X, (a.Y + b.Y) / 2), b, true, false); } g.Freeze(); Pen p = new Pen(shellFront, .3 * k); p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.Freeze(); d.DrawGeometry(null, p, g); }
        void Draw(Cap c)
        {
            if (k <= 0) return; using (DrawingContext d = c.See.RenderOpen())
            {
                Zone z = zones[c.In]; double high = High - .30 * c.Sunk; Point[] low = Inset(c.Of.Foot, .055, .055, .055), up = Inset(c.Of.Foot, .13, .09, .15); Geometry[] s = Sides(Seen(low, .02, .12), Seen(up, high, .13)); d.DrawGeometry(z.Side, null, s[1]); d.DrawGeometry(z.Front, null, s[0]); Geometry top_ = Whole(Seen(up, high, .13)); bool fine = k > 11; d.DrawGeometry(capTop, fine ? capLine : null, top_); if (fine) d.DrawGeometry(capDish, null, Whole(Seen(Inset(up, .05, .05, .06), high, .10))); if (c.Sunk > 0) { d.PushOpacity(c.Sunk); d.DrawGeometry(z.Wash, null, top_); d.Pop(); }
                if (c.Of.Scan == 0x39 || c.Of.Say == "") return; Rect b = new Rect(c.Of.Foot[0], c.Of.Foot[2]); double my = b.Top + b.Height * .47, size = (c.Of.Word ? .27 : .37) * (b.Height < .7 ? .74 : 1); Point at = See(c.Of.Mid, my, high), right = See(c.Of.Mid + 1, my, high), down = See(c.Of.Mid, my + 1, high); double real = size * (right.X - at.X);
                if (real < 8.5) { double w = (c.Of.Word ? .19 : .11) * k, h = Math.Max(.8, .065 * k); d.DrawRoundedRectangle(z.Legend, null, new Rect(at.X - w, at.Y - h / 2, 2 * w, h), h / 2, h / 2); return; } /* too small to be read: only that it is lit */
                if (face == null) face = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); FormattedText t = new FormattedText(c.Of.Say, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 20, z.Legend); double u = size / 20; Matrix m = new Matrix((right.X - at.X) * u, (right.Y - at.Y) * u, (down.X - at.X) * u, (down.Y - at.Y) * u * 1.16, at.X, at.Y); MatrixTransform lie = new MatrixTransform(m); lie.Freeze(); d.PushTransform(lie); d.DrawText(t, new Point(-t.Width / 2, -t.Height / 2)); d.Pop();
            }
        }
    }
}
