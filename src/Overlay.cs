using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Cerne
{
    /// The monitors over the game. It is a window of its own that clicks go through: nothing is put inside the game, so
    /// there is nothing for an anti-cheat to find. A game that owns the screen exclusively, as some old ones do, hides it.
    public sealed class Overlay : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
        [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr w, out int id); [DllImport("user32")] static extern bool GetWindowRect(IntPtr w, out Box b);
        [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
        [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint with, uint key); [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id);
        public const int Styles = 0x80000 | 0x80 | 0x8000000 | 0x8 | 0x20; // layered, no taskbar button, never takes the focus, on top, clicks go through
        readonly SynchronizationContext ui; readonly Action next, test; readonly object gate = new object(); Config config; Stats stats; int game; bool visible, keys, disposed;
        public bool Visible { get { return visible; } }
        public Overlay(Action onNext, Action onTest) { ui = SynchronizationContext.Current; next = onNext; test = onTest; CreateParams p = new CreateParams(); p.Caption = "Cerne sobre o jogo"; p.Style = unchecked((int)0x80000000); p.ExStyle = Styles; CreateHandle(p); }
        /// From the monitor's thread, after each reading.
        public void Tick(Config c, Stats s, int process) { lock (gate) { config = c; stats = s; game = process; } if (visible || Wanted(c, s)) ui.Post(delegate { Check(true); }, null); }
        static bool Wanted(Config c, Stats s) { return s != null && s.Game != null && (c.Overlay > 0 || s.Test > 0); }
        /// The shortcuts exist only while a game is open, so that other programs keep theirs. False when one is already taken.
        public bool Listen(bool on) { if (on == keys || disposed) return true; keys = on; if (!on) { UnregisterHotKey(Handle, 1); UnregisterHotKey(Handle, 2); return true; } bool a = RegisterHotKey(Handle, 1, 0x4006, 0x78), b = RegisterHotKey(Handle, 2, 0x4006, 0x79); return a && b; } // Ctrl+Shift+F9 and F10
        public void Check(bool fresh)
        {
            if (disposed) return; Config c; Stats s; int g, id; lock (gate) { c = config; s = stats; g = game; } IntPtr w = GetForegroundWindow(); Box b = new Box(); GetWindowThreadProcessId(w, out id); bool on = c != null && Wanted(c, s) && g != 0 && id == g && GetWindowRect(w, out b);
            if (!on) { if (visible) { visible = false; ShowWindow(Handle, 0); } return; } if (visible && !fresh) return;
            Rectangle screen = Screen.FromHandle(w).Bounds, area = Rectangle.Intersect(screen, Rectangle.FromLTRB(b.L, b.T, b.R, b.B)); if (area.Width < 300 || area.Height < 200) return; float k = Math.Max(.8f, screen.Height / 1080f);
            using (Bitmap p = Draw(c, s, k)) { int gap = (int)(18 * k); Strip.Put(Handle, p, new Rectangle(c.Corner % 2 == 0 ? area.X + gap : area.Right - gap - p.Width, c.Corner < 2 ? area.Y + gap : area.Bottom - gap - p.Height, p.Width, p.Height)); }
            if (!visible) { visible = true; ShowWindow(Handle, 8); } SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) { if (m.WParam.ToInt32() == 1) next(); else test(); return; } if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } base.WndProc(ref m); }
        public void Dispose() { if (disposed) return; Listen(false); disposed = true; DestroyHandle(); }

        static readonly CultureInfo Br = new CultureInfo("pt-BR"); static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); }
        static string N(double v, string f) { return v.ToString(f, Br); }
        /// Between the processor (-1) and the graphics chip (1): which of the two is closer to its own limit. NaN when a frame limit is what holds the game.
        internal static double Balance(Stats s) { if (s.Locked > 0 || s.Core < 0 || s.GpuUse < 0) return double.NaN; double cpu = s.CpuHot ? Math.Max(s.Core, 98) : s.Core, gpu = s.GpuSpare ? Math.Min(s.GpuUse, 80) : s.GpuUse; return Math.Max(-1, Math.Min(1, (gpu - cpu) / 30)); }

        /// Everything one picture needs, made once and thrown away together.
        sealed class Pens : IDisposable
        {
            public readonly Graphics G; public readonly Skin Skin; readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>(); readonly StringFormat left = new StringFormat(StringFormat.GenericTypographic), right = new StringFormat(StringFormat.GenericTypographic), middle = new StringFormat(StringFormat.GenericTypographic);
            public Pens(Graphics g, Skin s) { G = g; Skin = s; foreach (StringFormat f in new StringFormat[] { left, right, middle }) { f.FormatFlags |= StringFormatFlags.NoWrap; f.Trimming = StringTrimming.EllipsisCharacter; } right.Alignment = StringAlignment.Far; middle.Alignment = StringAlignment.Center; }
            Font Get(float size, bool strong) { string k = size + (strong ? "s" : ""); Font f; if (!fonts.TryGetValue(k, out f)) fonts[k] = f = new Font(strong ? Strip.Strong : Strip.Face, size, GraphicsUnit.Pixel); return f; }
            public static readonly Color White = Color.White, Soft = Color.FromArgb(176, 180, 172), Dim = Color.FromArgb(40, 255, 255, 255);
            /// how: -1 left, 0 middle, 1 right.
            public void Text(string t, float size, bool strong, Color c, float x, float y, float w, int how) { using (SolidBrush b = new SolidBrush(c)) G.DrawString(t, Get(size, strong), b, new RectangleF(x, y, w, size * 1.6f), how < 0 ? left : how > 0 ? right : middle); }
            public float Wide(string t, float size, bool strong) { return G.MeasureString(t, Get(size, strong), 900, left).Width; }
            public void Bar(float x, float y, float w, float h, double level, Color c) { using (GraphicsPath p = Strip.Round(new RectangleF(x, y, w, h), h / 2)) using (SolidBrush b = new SolidBrush(Dim)) G.FillPath(b, p); if (level <= 0) return; using (GraphicsPath p = Strip.Round(new RectangleF(x, y, Math.Max(h, w * (float)Math.Min(1, level)), h), h / 2)) using (SolidBrush b = new SolidBrush(c)) G.FillPath(b, p); }
            public void Ring(float x, float y, float size, double level, Color c) { const float thick = 4.5f; RectangleF r = new RectangleF(x + thick / 2, y + thick / 2, size - thick, size - thick); using (Pen p = new Pen(Dim, thick)) { p.StartCap = p.EndCap = LineCap.Round; G.DrawArc(p, r, 135, 270); } if (level <= .01) return; using (Pen p = new Pen(c, thick)) { p.StartCap = p.EndCap = LineCap.Round; G.DrawArc(p, r, 135, (float)(270 * Math.Min(1, level))); } }
            public void Dispose() { foreach (Font f in fonts.Values) f.Dispose(); left.Dispose(); right.Dispose(); middle.Dispose(); }
        }
        static readonly Dictionary<string, Bitmap> faces = new Dictionary<string, Bitmap>();
        /// The assistant, drawn once for each expression.
        static void Face(Graphics g, Config c, Stats s, float x, float y, float size, float k)
        {
            Mood m = s.SayKind == 2 ? s.Near ? Mood.Hot : Mood.Startled : Mind.Glance(s); string key = c.Shape + c.Palette + m + size + "x" + k; Bitmap b; lock (faces) { if (!faces.TryGetValue(key, out b)) { if (faces.Count > 12) { foreach (Bitmap old in faces.Values) old.Dispose(); faces.Clear(); } int n = (int)Math.Ceiling(size * k); b = new Bitmap(n, n, PixelFormat.Format32bppPArgb); using (Graphics q = Graphics.FromImage(b)) Mark.Paint(q, 0, 0, n, m, Form.Get(c.Shape), Palette.Get(c.Palette).Dark); faces[key] = b; } g.DrawImage(b, x, y, size, size); }
        }
        static string Note(Stats s) { return s.Test == 1 ? "Teste começa em 2 segundos" : s.Test == 2 ? "Gravando, faltam " + s.TestLeft + " s" : s.Test == 3 ? s.TestText : null; }

        /// Level 1 is the frame rate alone, 2 is a slim bar that opens when something matters, 3 shows every monitor.
        public static Bitmap Draw(Config c, Stats s, float k)
        {
            Skin skin = Palette.Get(c.Palette).Dark; int level = Math.Max(1, c.Overlay); string note = Note(s); bool tell = !string.IsNullOrEmpty(s.Say) && (level == 3 || level == 2 && s.SayKind > 0), more = tell && !string.IsNullOrEmpty(s.SayMore); float wide = level == 1 ? note == null ? 168 : 330 : level == 2 ? 418 : 356, bottom = (tell ? more ? 45 : 26 : 0) + (note != null ? 26 : 0), high = level == 3 ? 306 + bottom + (tell || note != null ? 12 : 0) : 46 + (bottom > 0 ? bottom + 9 : 0);
            Bitmap b = new Bitmap((int)Math.Ceiling(wide * k), (int)Math.Ceiling(high * k), PixelFormat.Format32bppPArgb);
            using (Graphics q = Graphics.FromImage(b)) using (Pens p = new Pens(q, skin))
            {
                q.ScaleTransform(k, k); q.SmoothingMode = SmoothingMode.AntiAlias; q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                RectangleF all = new RectangleF(.5f, .5f, wide - 1, high - 1); using (GraphicsPath f = Strip.Round(all, level == 3 ? 20 : 16)) { using (LinearGradientBrush back = new LinearGradientBrush(new RectangleF(0, 0, wide, high), Color.FromArgb(232, Of(skin.Card)), Color.FromArgb(240, Of(skin.Body)), 90f)) q.FillPath(back, f); using (LinearGradientBrush edge = new LinearGradientBrush(new RectangleF(0, -1, wide, high + 2), Color.FromArgb(64, 255, 255, 255), Color.FromArgb(14, 255, 255, 255), 90f)) using (Pen line = new Pen(edge)) q.DrawPath(line, f); }
                float y = level == 3 ? Full(p, c, s, wide, k) : level == 2 ? Slim(p, c, s, wide, k) : Small(p, c, s, k);
                if (tell) { using (SolidBrush bar = new SolidBrush(Of(s.SayKind == 0 ? skin.Accent : skin.Hot))) using (GraphicsPath f = Strip.Round(new RectangleF(18, y + 2, 3, more ? 34 : 15), 1.5f)) q.FillPath(bar, f); p.Text(s.Say, 13.5f, true, Pens.White, 30, y, wide - 46, -1); if (more) p.Text(s.SayMore, 12.5f, false, Pens.Soft, 30, y + 19, wide - 44, -1); y += more ? 45 : 26; }
                if (note != null) { using (SolidBrush dot = new SolidBrush(s.Test == 2 ? Of(skin.Bad) : Of(skin.Accent))) q.FillEllipse(dot, 18, y + 5, 8, 8); p.Text(note, 12.5f, true, Pens.White, 34, y, wide - 46, -1); }
            }
            return b;
        }
        static float Rate(Pens p, Stats s, float x, float y, float size) { string t = s.Fps > 0 ? s.Fps.ToString("0") : "–"; p.Text(t, size, true, Pens.White, x, y, 200, -1); float w = p.Wide(t, size, true); p.Text("FPS", 12, true, Of(p.Skin.Accent), x + w + 5, y + size * .72f, 40, -1); return x + w + 34; }
        static float Small(Pens p, Config c, Stats s, float k) { Face(p.G, c, s, 11, 9, 28, k); Rate(p, s, 48, 4, 27); if (s.Low > 0) { p.Text("1%", 11, false, Pens.Soft, 100, 8, 55, 1); p.Text(s.Low.ToString("0"), 14, true, Pens.White, 100, 21, 55, 1); } return 48; }
        static float Slim(Pens p, Config c, Stats s, float wide, float k)
        {
            Face(p.G, c, s, 11, 9, 28, k); Rate(p, s, 48, 4, 27); Line(p, s, new RectangleF(136, 9, 96, 28), false); Action<float, string, double, double, Color, bool> chip = delegate(float x, string name, double temp, double use, Color ink, bool hot) { p.Ring(x, 6, 34, use / 100, ink); p.Text(temp < 0 ? "–" : temp.ToString("0"), 12.5f, true, hot ? Of(p.Skin.Hot) : Pens.White, x, 14, 34, 0); p.Text(name, 11, false, Pens.Soft, x + 40, 8, 48, -1); p.Text(use < 0 ? "–" : use.ToString("0") + "%", 13, true, Pens.White, x + 40, 21, 48, -1); }; chip(244, "CPU", s.CpuTemp, s.Core >= 0 ? s.Core : s.CpuUse, Of(p.Skin.Cpu), s.CpuHot); chip(330, "Placa", s.GpuTemp, s.GpuUse, Of(p.Skin.Gpu), s.Near || s.GpuHot); return 49;
        }
        static float Full(Pens p, Config c, Stats s, float wide, float k)
        {
            const float pad = 18; float room = wide - 2 * pad, half = (room - 16) / 2; Skin skin = p.Skin; Face(p.G, c, s, pad, 15, 42, k); Rate(p, s, pad + 54, 8, 44);
            string[][] side = { new string[] { "1% lentos", s.Low > 0 ? s.Low.ToString("0") : "–" }, new string[] { "Quadro", s.Fps > 0 ? N(1000 / s.Fps, "0.0") + " ms" : "–" }, new string[] { "Engasgos", s.Stutters >= 0 ? s.Stutters.ToString("0") : "–" } }; for (int i = 0; i < 3; i++) { p.Text(side[i][0], 11.5f, false, Pens.Soft, 190, 12 + i * 17, 80, -1); p.Text(side[i][1], 12.5f, true, Pens.White, 250, 11 + i * 17, wide - pad - 250, 1); }
            Line(p, s, new RectangleF(pad, 72, room, 46), true);
            Action<float, string, double, double, double, double, int, Color, bool> chip = delegate(float x, string name, double temp, double use, double mhz, double watts, int fan, Color ink, bool hot) { p.Ring(x, 131, 58, use / 100, ink); p.Text(temp < 0 ? "–" : temp.ToString("0") + "°", 17, true, hot ? Of(skin.Hot) : Pens.White, x + 2, 145, 58, 0); p.Text(use < 0 ? "" : use.ToString("0") + "%", 11, false, Pens.Soft, x, 172, 58, 0); p.Text(name, 11.5f, false, Pens.Soft, x + 68, 131, half - 68, -1); p.Text(mhz > 0 ? N(mhz / 1000, "0.00") + " GHz" : "–", 13.5f, true, Pens.White, x + 68, 146, half - 66, -1); p.Text((watts > 0 ? N(watts, "0") + " W" : "") + (fan > 0 ? "  " + N(fan / 1000.0, "0.0") + "k rpm" : ""), 11.5f, false, Pens.Soft, x + 68, 166, half - 62, -1); };
            chip(pad, "Processador", s.CpuTemp, s.CpuUse, s.CpuMhz, s.CpuWatts, s.FanCpu, Of(skin.Cpu), s.CpuHot); chip(pad + half + 16, "Placa", s.GpuTemp, s.GpuUse, s.GpuMhz, s.GpuWatts, s.FanGpu, Of(skin.Gpu), s.Near || s.GpuHot);
            int n = s.Cores == null ? 0 : s.Cores.Length; if (n > 0) { float step = half / n, w = Math.Max(1.5f, Math.Min(8, step - 2)); for (int i = 0; i < n; i++) { float x = pad + i * step, h = Math.Max(1.5f, s.Cores[i] / 100f * 22); using (SolidBrush back = new SolidBrush(Pens.Dim)) p.G.FillRectangle(back, x, 203, w, 22); using (SolidBrush ink = new SolidBrush(Of(s.Cores[i] >= 95 ? skin.Hot : skin.Cpu))) p.G.FillRectangle(ink, x, 225 - h, w, h); } p.Text("Núcleos, o mais cheio em " + s.Core.ToString("0") + "%", 11, false, Pens.Soft, pad, 229, half + 8, -1); }
            float at = pad + half + 16; bool vram = s.VideoTotal > 0, full = vram && s.VideoUsed >= s.VideoTotal * .95, low = s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory; p.Text("VRAM", 11, false, Pens.Soft, at, 200, 60, -1); p.Text(vram ? N(s.VideoUsed, "0.0") + " / " + N(s.VideoTotal, "0.0") : "–", 11.5f, true, Pens.White, at, 200, half, 1); p.Bar(at, 216, half, 4, vram ? s.VideoUsed / s.VideoTotal : 0, Of(full ? skin.Hot : skin.Gpu)); p.Text("RAM", 11, false, Pens.Soft, at, 224, 60, -1); p.Text(s.FreeGb >= 0 ? N(s.TotalGb - s.FreeGb, "0.0") + " / " + N(s.TotalGb, "0.0") : "–", 11.5f, true, Pens.White, at, 224, half, 1); p.Bar(at, 240, half, 4, s.TotalGb > 0 && s.FreeGb >= 0 ? 1 - s.FreeGb / s.TotalGb : 0, Of(low ? skin.Hot : skin.Accent));
            double lean = Balance(s); bool held = double.IsNaN(lean); p.Text("CPU", 11, true, held || lean > -.25 ? Pens.Soft : Of(skin.Cpu), pad, 262, 30, -1); p.Text("Placa", 11, true, held || lean < .25 ? Pens.Soft : Of(skin.Gpu), wide - pad - 40, 262, 40, 1); float from = pad + 32, span = wide - 2 * pad - 74; p.Bar(from, 268, span, 4, 0, Color.White); if (!held) { float x = from + span / 2 + (float)lean * (span / 2 - 5); using (SolidBrush dot = new SolidBrush(Of(skin.Accent))) p.G.FillEllipse(dot, x - 5, 265, 10, 10); }
            p.Text(held ? s.Locked > 0 ? "Quem segura é o limite de " + s.Locked + " FPS" : "Sem leitura" : lean < -.25 ? "O processador está mais perto do limite" : lean > .25 ? "A placa está mais perto do limite" : "Os dois estão equilibrados", 11.5f, false, Pens.Soft, pad, 280, room, 0); if (!string.IsNullOrEmpty(s.Say) || s.Test > 0) using (Pen rule = new Pen(Color.FromArgb(26, 255, 255, 255))) p.G.DrawLine(rule, pad, 304, wide - pad, 304); return 313;
        }
        /// The last minute of frame times, with light under the line; the slowest frame of each second stands out.
        static void Line(Pens q, Stats s, RectangleF r, bool rich)
        {
            Graphics g = q.G; Skin skin = q.Skin; int n = s.Usual == null ? 0 : Math.Min(60, s.Usual.Length); if (n < 3) { if (rich) q.Text("Esperando os quadros", 11.5f, false, Pens.Soft, r.X, r.Y + 14, r.Width, 0); return; } int from = s.Usual.Length - n; List<int> l = new List<int>(); for (int i = 0; i < n; i++) l.Add(s.Usual[from + i]); l.Sort(); double usual = l[n / 2], most = Math.Max(300, usual * 2.6); PointF[] p = new PointF[n]; Func<double, float> y = delegate(double v) { return (float)(r.Bottom - 1 - Math.Min(1, v / most) * (r.Height - 2)); };
            for (int i = 0; i < n; i++) p[i] = new PointF(r.Right - (n - 1 - i) * r.Width / 59, y(s.Usual[from + i]));
            if (rich) { using (Pen mark = new Pen(Color.FromArgb(46, 255, 255, 255))) { mark.DashPattern = new float[] { 2, 4 }; float last = -99; foreach (int f in new int[] { 30, 60, 120 }) if (10000.0 / f < most * .96) { float at = y(10000.0 / f); if (Math.Abs(at - last) < 13) continue; last = at; g.DrawLine(mark, r.X, at, r.Right - 20, at); if (Math.Abs(at - p[n - 1].Y) > 9) q.Text(f.ToString(), 10, false, Pens.Soft, r.Right - 18, at - 7, 18, 1); } } }
            using (GraphicsPath area = new GraphicsPath()) { area.AddLines(p); area.AddLine(p[n - 1].X, r.Bottom, p[0].X, r.Bottom); area.CloseFigure(); using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y, r.Width, r.Height + 1), Color.FromArgb(rich ? 110 : 80, Of(skin.Accent)), Color.FromArgb(0, Of(skin.Accent)), 90f)) g.FillPath(b, area); }
            using (Pen spike = new Pen(Of(skin.Hot), 2)) for (int i = 0; i < n; i++) { int top = s.Peaks != null && s.Peaks.Length == s.Usual.Length ? s.Peaks[from + i] : 0; if (top > 250 && top > s.Usual[from + i] * 1.9) g.DrawLine(spike, p[i].X, p[i].Y, p[i].X, y(top)); }
            using (Pen line = new Pen(Of(skin.Accent), 1.8f)) { line.LineJoin = LineJoin.Round; g.DrawLines(line, p); }
        }
    }
}
