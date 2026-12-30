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

namespace BoxBox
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
        readonly SynchronizationContext ui; readonly Action next, test, hide; readonly object gate = new object(); Config config; Stats stats; int game; bool visible, disposed; readonly Grip grip = new Grip(); int heldX = -1, heldY, wasX, wasY; Rectangle last, room; public Action<int, int> Placed;
        public bool Visible { get { return visible; } }
        public Overlay(Action onNext, Action onTest, Action onHide) { ui = SynchronizationContext.Current; next = onNext; test = onTest; hide = onHide; CreateParams p = new CreateParams(); p.Caption = Lang.T("Box Box sobre o jogo"); p.Style = unchecked((int)0x80000000); p.ExStyle = Styles; CreateHandle(p); grip.Moved = Carry; slide.Interval = 30; slide.Tick += delegate { Slide_(); }; pulse.Interval = 2000; pulse.Tick += delegate { Pulse_(); }; } // it only beats while the plate is on the screen
        /// Follows the hand at once, without drawing the panel again. The new place is kept when it is let go.
        void Carry(int x, int y, bool done) { Config c; lock (gate) c = config; if (c == null) return; if (heldX < 0) { wasX = c.Hud.X; wasY = c.Hud.Y; } heldX = x; heldY = y; int gap = (int)(c.Hud.Edge * scale); last.Location = new Point(room.X + gap + (room.Width - 2 * gap - last.Width) * x / 100, room.Y + gap + (room.Height - 2 * gap - last.Height) * y / 100); SetWindowPos(Handle, new IntPtr(-1), last.X, last.Y, 0, 0, 0x11); grip.Carried(last.Location); if (done && Placed != null) Placed(x, y); }
        float scale = 1;
        /// From the monitor's thread, after each reading.
        public void Tick(Config c, Stats s, int process) { lock (gate) { config = c; stats = s; game = process; came = Environment.TickCount; old = null; } if (s == null || c == null || Needed(c, s)) { needed = Environment.TickCount; calm = false; } else calm = unchecked(Environment.TickCount - needed) > Linger; if (visible || !calm && Wanted(c, s)) ui.Post(delegate { Check(true); }, null); }
        static bool Wanted(Config c, Stats s) { return s != null && s.Game != null && (c.Overlay > 0 || s.Test > 0); }
        /// Whether there is something to look at, for whoever wants the panel away while the game runs well: the start of the game, a test, a sentence, a warning or a number that already calls attention by its color.
        internal static bool Needed(Config c, Stats s) { if (!c.Hud.Shy || s.Test > 0 || s.Played < Hello || !string.IsNullOrEmpty(s.Spoken) || !string.IsNullOrEmpty(s.Say) && s.SayKind > 0) return true; foreach (string id in c.Overlay == Hud.Own ? (IEnumerable<string>)c.Hud.Pieces : Hud.Starts[c.Overlay == 1 ? 0 : 1]) if (Metric.Alarm(id, c.Hud, s)) return true; return false; }
        internal const int Hello = 20, Linger = 8000; int needed; volatile bool calm; // it says hello when the game opens, and stays a little after the reason is gone, so that it does not blink
        int[] held = new int[0]; int came; string old; readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer(); const int Quiet = 10000; // a reading comes every second: after ten without one, the numbers are said to be old
        void Pulse_() { if (disposed || !visible || old != null || unchecked(Environment.TickCount - came) < Quiet) return; Config c; Stats s; lock (gate) { c = config; s = stats; } if (c == null || s == null || grip.Holding) return; old = DateTime.Now.AddMilliseconds(-unchecked(Environment.TickCount - came)).ToString(Lang.F("HH:mm"), Lang.Culture); s = Stats.Parse(s.Json()); s.Stopped = old; fold.Take(c, s, true); Paint(c); }
        /// The shortcuts exist only while a game is open, so that other programs keep theirs. Answers with the ones another program already has, or null.
        public string Listen(bool on, Hud h)
        {
            if (disposed) return null; int[] want = on ? new int[] { h.KeyNext, h.KeyTest, h.KeyHide } : new int[0]; if (want.Length == held.Length && (want.Length == 0 || want[0] == held[0] && want[1] == held[1] && want[2] == held[2])) return null; for (int i = 0; i < held.Length; i++) UnregisterHotKey(Handle, i + 1); held = want; string taken = null;
            for (int i = 0; i < want.Length; i++) if (want[i] != 0 && !RegisterHotKey(Handle, i + 1, (uint)(want[i] >> 8) | 0x4000, (uint)(want[i] & 255))) taken = (taken == null ? "" : taken + Lang.T(" e ")) + Hud.Say(want[i]); return taken;
        }
        int drawn; string dress;
        /// As big in every screen as in one of 1080 lines, and never smaller than that: the smallest letter has 11 points of the screen. A screen standing up counts by its short side.
        internal static float Zoom(int width, int height) { return Math.Max(1, Math.Min(width, height) / 1080f); }
        public void Check(bool fresh)
        {
            if (disposed) return; Config c; Stats s; int g, id; lock (gate) { c = config; s = stats; g = game; } IntPtr w = GetForegroundWindow(); Box b = new Box(); GetWindowThreadProcessId(w, out id); bool on = c != null && !calm && Wanted(c, s) && g != 0 && id == g && GetWindowRect(w, out b);
            if (!on) { if (visible) { visible = false; pulse.Stop(); ShowWindow(Handle, 0); } grip.Stop(); heldX = -1; return; } if (grip.Holding) return; if (visible && !fresh) return; string now = c.Overlay + "," + s.Test + s.Say + s.Spoken; if (visible && s.Test == 0 && now == dress && c.Hud.Every > 1 && unchecked(Environment.TickCount - drawn) < c.Hud.Every * 1000 - 300) return; dress = now; drawn = Environment.TickCount;
            Rectangle screen = Screen.FromHandle(w).Bounds, area = Rectangle.Intersect(screen, Rectangle.FromLTRB(b.L, b.T, b.R, b.B)); if (area.Width < 300 || area.Height < 200) return; float k = Zoom(screen.Width, screen.Height);
            if (heldX >= 0 && (c.Hud.X != wasX || c.Hud.Y != wasY)) heldX = -1; // the settings already have the place it was dropped at
            room = area; scale = k; fold.Take(c, s, !visible || !Moves); Paint(c); if (fold.Moving && !slide.Enabled) slide.Start();
            if (!visible) { visible = true; pulse.Start(); ShowWindow(Handle, 8); } SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
            if (c.Hud.Grip) grip.Follow(last, area, (int)(c.Hud.Edge * k), k, Palette.Get(c.Palette).Dark.Accent); else grip.Stop();
        }
        readonly Unfold fold = new Unfold(); readonly System.Windows.Forms.Timer slide = new System.Windows.Forms.Timer(); [DllImport("user32")] static extern bool SystemParametersInfo(int what, int a, out int yes, int b);
        /// Did the user leave the animations of Windows on?
        static bool Moves { get { int on; return !SystemParametersInfo(0x1042, 0, out on, 0) || on != 0; } }
        void Slide_() { Config c; lock (gate) c = config; if (!visible || disposed || c == null || grip.Holding) { slide.Stop(); return; } fold.Step(); if (!fold.Moving) slide.Stop(); Paint(c); }
        void Paint(Config c)
        {
            Rectangle area = room; float k = scale; try { using (Bitmap p = Draw(c, fold.Shown, k, fold.Open)) { last = heldX < 0 ? Place(c.Hud, area, p.Size, k) : Place(heldX, heldY, c.Hud.Edge, area, p.Size, k); Strip.Put(Handle, p, last); } } catch (ExternalException) { } catch (ArgumentException) { } /* Windows had no memory for this picture: the next reading draws again */
        }
        internal static Rectangle Place(Hud h, Rectangle area, Size p, float k) { return Place(h.X, h.Y, h.Edge, area, p, k); }
        static Rectangle Place(int x, int y, int edge, Rectangle area, Size p, float k) { int gap = (int)(edge * k); return new Rectangle(area.X + gap + (area.Width - 2 * gap - p.Width) * x / 100, area.Y + gap + (area.Height - 2 * gap - p.Height) * y / 100, p.Width, p.Height); }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) { int k = m.WParam.ToInt32(); if (k == 1) next(); else if (k == 2) test(); else hide(); return; } if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } base.WndProc(ref m); }
        public void Dispose() { if (disposed) return; Listen(false, null); disposed = true; slide.Dispose(); pulse.Dispose(); grip.Dispose(); DestroyHandle(); }

        static readonly CultureInfo Br = Lang.Culture; static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); }
        static string N(double v, string f) { return v.ToString(f, Br); }
        /// Between the processor (-1) and the graphics chip (1): which of the two is closer to its own limit. NaN when a frame limit is what holds the game.
        internal static double Balance(Stats s) { if (s.Locked > 0 || s.Core < 0 || s.GpuUse < 0) return double.NaN; double cpu = s.CpuHot ? Math.Max(s.Core, 98) : s.Core, gpu = s.GpuSpare ? Math.Min(s.GpuUse, 80) : s.GpuUse; return Math.Max(-1, Math.Min(1, (gpu - cpu) / 30)); }

        /// Everything one picture needs, made once and thrown away together.
        sealed class Pens : IDisposable
        {
            public readonly Graphics G; public readonly Skin Skin; readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>(); readonly StringFormat left = new StringFormat(StringFormat.GenericTypographic), right = new StringFormat(StringFormat.GenericTypographic), middle = new StringFormat(StringFormat.GenericTypographic);
            public Pens(Graphics g, Skin s, Hud h) { G = g; Skin = s; Shade = h.Back < Solid;  Rgb t; if (Rgb.TryHex(h.Text, out t)) { White = Color.FromArgb(t.Byte(0), t.Byte(1), t.Byte(2)); Soft = Color.FromArgb(Shade ? 235 : 186, White); } else if (Shade) Soft = Color.FromArgb(226, 228, 222); if (Shade) Dim = Color.FromArgb(120, 20, 20, 20); foreach (StringFormat f in new StringFormat[] { left, right, middle }) { f.FormatFlags |= StringFormatFlags.NoWrap; f.Trimming = StringTrimming.EllipsisCharacter; } right.Alignment = StringAlignment.Far; middle.Alignment = StringAlignment.Center; }
            public const int Solid = 82; // with less background than this, a white scene behind takes the small grey letters under 4.5 to 1
            Font Get(float size, bool strong) { string k = size + (strong ? "s" : ""); Font f; if (!fonts.TryGetValue(k, out f)) fonts[k] = f = new Font(strong ? Strip.Strong : Strip.Face, size, GraphicsUnit.Pixel); return f; }
            public Color White = Color.White, Soft = Color.FromArgb(176, 180, 172), Dim = Color.FromArgb(40, 255, 255, 255); public bool Shade; // Shade: a dark edge under the letters, for when there is little or no background
            /// how: -1 left, 0 middle, 1 right.
            public void Text(string t, float size, bool strong, Color c, float x, float y, float w, int how) { if (Shade) using (SolidBrush b = new SolidBrush(Color.FromArgb(105, 0, 0, 0))) foreach (PointF d in Around) G.DrawString(t, Get(size, strong), b, new RectangleF(x + d.X, y + d.Y, w, size * 1.6f), how < 0 ? left : how > 0 ? right : middle); using (SolidBrush b = new SolidBrush(c)) G.DrawString(t, Get(size, strong), b, new RectangleF(x, y, w, size * 1.6f), how < 0 ? left : how > 0 ? right : middle); }
            static readonly PointF[] Around = { new PointF(-1, 0), new PointF(1, 0), new PointF(0, -1), new PointF(0, 1.2f), new PointF(.8f, .8f) };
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
        /// One short line under the numbers: the test, readings that stopped, or why the place of the FPS has a dash. The full panel says the last one on its graph.
        internal static string Note(Config c, Stats s)
        {
            string test = Testing(s); if (test != null) return test; if (!string.IsNullOrEmpty(s.Stopped)) return Lang.T("Sem leitura desde ") + s.Stopped; int level = Math.Max(1, c.Overlay); if (s.Game == null || s.Fps > 0 || level == 3 || level == Hud.Own && (!c.Hud.Pieces.Contains("fps") || c.Hud.Shape != 2 && c.Hud.Pieces.Contains("graph"))) return null;
            return !s.Ready ? Lang.T("Falta a permissão para contar os quadros") : !s.Dark ? Lang.T("Esperando os primeiros quadros") : level == 1 || s.Played < 600 ? Lang.T("Sem contagem de quadros neste jogo") : null; // on a panel that has other numbers it is said for ten minutes, not all night
        }
        static string Testing(Stats s) { return s.Test == 1 ? Lang.T("Teste começa em 2 segundos") : s.Test == 2 ? Lang.T("Gravando, faltam ") + s.TestLeft + " s" : s.Test == 3 ? s.TestText : null; }

        /// What the assistant is saying, broken to fit. A long answer is cut: the whole of it is in the conversation.
        static List<string> Lines(string text, float wide, Skin skin, Hud h)
        {
            List<string> l = new List<string>(); if (string.IsNullOrEmpty(text)) return l; using (Bitmap one = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(one)) using (Pens p = new Pens(g, skin, h)) foreach (string part in text.Split('\n')) { string now = ""; foreach (string w in part.Trim().Split(' ')) { string next = now == "" ? w : now + " " + w; if (now != "" && p.Wide(next, 13.5f, false) > wide) { l.Add(now); now = w; } else now = next; } if (now != "") l.Add(now); if (l.Count > 6) break; } if (l.Count > 6) { l.RemoveRange(6, l.Count - 6); l[5] = l[5].TrimEnd('.', ',') + "…"; } return l;
        }

        static uint Pick(string own, uint usual) { Rgb c; return Rgb.TryHex(own, out c) ? Convert.ToUInt32(c.Hex().Substring(1), 16) : usual; }
        /// Level 1 is the frame rate alone, 2 is a slim bar that opens when something matters, 3 shows every monitor, 4 is what the user put together.
        /// Is there something under the monitors, a warning or a sentence, that makes the panel taller?
        internal static bool Tall(Config c, Stats s) { int level = Math.Max(1, c.Overlay); return Note(c, s) != null || !string.IsNullOrEmpty(s.Spoken) || !string.IsNullOrEmpty(s.Say) && (level == Hud.Own ? c.Hud.Pieces.Contains("tip") : c.Hud.Tips && (level == 3 || level == 2 && s.SayKind > 0)); }
        /// open: how much of what is under the monitors shows, while it opens or closes.
        public static Bitmap Draw(Config c, Stats s, float k, double open = 1)
        {
            Hud h = c.Hud; k *= h.Scale / 100f; Skin skin = Palette.Get(c.Palette).Dark.With(Pick(h.Cpu, 0), Pick(h.Gpu, 0)); int level = Math.Max(1, c.Overlay); string note = Note(c, s); bool own = level == Hud.Own, tell = !string.IsNullOrEmpty(s.Say) && (own ? h.Pieces.Contains("tip") : h.Tips && (level == 3 || level == 2 && s.SayKind > 0)), more = tell && !string.IsNullOrEmpty(s.SayMore); List<string> lines = Lines(s.Spoken, level == 3 ? 312 : level == 2 ? 374 : 250, skin, h); if (lines.Count > 0) { tell = more = false; } float spoken = lines.Count * 19 + (lines.Count > 0 ? 8 : 0), bottom = spoken + (tell ? more ? 45 : 26 : 0) + (note != null ? 26 : 0), wide, high;
            if (own) { using (Bitmap one = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(one)) using (Pens p = new Pens(g, skin, h)) { SizeF z = Mine(p, c, s, k, false, bottom > 0 ? h.Short && h.Shape == 0 ? 250 : 300 : 0); wide = z.Width; high = z.Height + (bottom > 0 ? bottom + 4 : 0) * (float)open; } }
            else { wide = level == 1 ? note == null ? 168 : 330 : level == 2 ? 418 : 356; high = level == 3 ? 306 - Less(s) + (bottom + (bottom > 0 ? 12 : 0)) * (float)open : 46 + (bottom > 0 ? bottom + 9 : 0) * (float)open; }
            Bitmap b = new Bitmap((int)Math.Ceiling(wide * k), (int)Math.Ceiling(high * k), PixelFormat.Format32bppPArgb);
            using (Graphics q = Graphics.FromImage(b)) using (Pens p = new Pens(q, skin, h))
            {
                q.ScaleTransform(k, k); q.SmoothingMode = SmoothingMode.AntiAlias; q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; int solid = h.Back * 255 / 100;
                RectangleF all = new RectangleF(.5f, .5f, wide - 1, high - 1); if (solid > 0) using (GraphicsPath f = Strip.Round(all, Math.Max(.5f, Math.Min(h.Round, high / 2 - 1)))) { using (LinearGradientBrush back = new LinearGradientBrush(new RectangleF(0, 0, wide, high), Color.FromArgb(solid, Of(skin.Card)), Color.FromArgb(solid, Of(skin.Body)), 90f)) q.FillPath(back, f); using (LinearGradientBrush edge = new LinearGradientBrush(new RectangleF(0, -1, wide, high + 2), Color.FromArgb(64 * solid / 255, 255, 255, 255), Color.FromArgb(14 * solid / 255, 255, 255, 255), 90f)) using (Pen line = new Pen(edge)) q.DrawPath(line, f); }
                if (open < 1) using (GraphicsPath f = Strip.Round(all, Math.Max(.5f, Math.Min(h.Round, high / 2 - 1)))) q.SetClip(f);
                float y = own ? Mine(p, c, s, k, true, wide).Height - 5 : level == 3 ? Full(p, c, s, wide, k) : level == 2 ? Slim(p, c, s, wide, k) : Small(p, c, s, k);
                if (lines.Count > 0) { using (SolidBrush bar = new SolidBrush(Of(skin.Accent))) q.FillEllipse(bar, 17, y + 6, 6, 6); for (int i = 0; i < lines.Count; i++) p.Text(lines[i], 13.5f, false, p.White, 30, y + i * 19, wide - 40, -1); y += spoken; }
                if (tell) { using (SolidBrush bar = new SolidBrush(Of(s.SayKind == 0 ? skin.Accent : skin.Hot))) q.FillEllipse(bar, 17, y + 6, 6, 6); /* a mark beside the first line, and not a colored edge along the text */ int n = s.Warns == null || s.SayKind == 0 ? 0 : Math.Min(6, s.Warns.Count); if (n > 1) for (int i = 0; i < n; i++) using (SolidBrush b2 = new SolidBrush(i == s.Turn ? Of(skin.Hot) : p.Dim)) q.FillEllipse(b2, wide - 18 - (n - i) * 9, y + 7, 5, 5); p.Text(s.Say, 13.5f, true, p.White, 30, y, wide - 46 - (n > 1 ? n * 9 : 0), -1); if (more) p.Text(s.SayMore, 12.5f, false, p.Soft, 30, y + 19, wide - 44, -1); y += more ? 45 : 26; }
                if (note != null) { using (SolidBrush dot = new SolidBrush(s.Test == 2 ? Of(skin.Bad) : s.Test == 0 && !string.IsNullOrEmpty(s.Stopped) ? Of(skin.Hot) : Of(skin.Accent))) q.FillEllipse(dot, 18, y + 5, 8, 8); p.Text(note, 12.5f, true, p.White, 34, y, wide - 46, -1); }
            }
            return b;
        }
        static Color Tone(Pens p, Metric e) { return Of(e.Ink == 'c' ? p.Skin.Cpu : e.Ink == 'g' ? p.Skin.Gpu : p.Skin.Accent); }
        static void Cores(Pens p, Stats s, float x, float y, float w, float h) { int n = s.Cores == null ? 0 : s.Cores.Length; if (n == 0) { p.Text(Lang.T("Sem leitura dos núcleos"), 11.5f, false, p.Soft, x, y + h / 2 - 8, w, -1); return; } float step = (w + 2) / n, thick = Math.Max(1.5f, step - 2); for (int i = 0; i < n; i++) { float tall = Math.Max(1.5f, s.Cores[i] / 100f * h); using (SolidBrush back = new SolidBrush(p.Dim)) p.G.FillRectangle(back, x + i * step, y, thick, h); using (SolidBrush ink = new SolidBrush(Of(s.Cores[i] >= 95 ? p.Skin.Hot : p.Skin.Cpu))) p.G.FillRectangle(ink, x + i * step, y + h - tall, thick, tall); } }
        /// The user's own panel. Without ink it only answers how big it will be.
        static SizeF Mine(Pens p, Config c, Stats s, float k, bool ink, float least)
        {
            Hud h = c.Hud; const float pad = 16; List<Metric> l = new List<Metric>(); foreach (string id in h.Pieces) if (id != "tip") l.Add(Metric.Get(id)); bool face = h.Face && l.Exists(delegate(Metric e) { return e.Id == "fps"; }); string fps = s.Fps > 0 ? s.Fps.ToString("0") : "–"; Color rate = Metric.Alarm("fps", h, s) ? Of(p.Skin.Hot) : p.White;
            if (h.Shape == 2)
            {
                float x = pad - 3; foreach (Metric e in l)
                {
                    if (e.Id == "fps") { if (face) { if (ink) Face(p.G, c, s, x - 2, 9, 28, k); x += 34; } float w = p.Wide(fps, 27, true); if (ink) { p.Text(fps, 27, true, rate, x, 4, 120, -1); p.Text("FPS", 12, true, Of(p.Skin.Accent), x + w + 5, 23, 40, -1); } x += w + 48; continue; }
                    if (e.Id == "graph") { if (ink) Line(p, s, new RectangleF(x, 9, 96, 28), false); x += 112; continue; } if (e.Id == "cores") { if (ink) Cores(p, s, x, 11, 92, 24); x += 108; continue; }
                    string v = e.Value(s), n = h.Short ? e.Short : e.Name; float room = Math.Max(p.Wide(v, 14, true), p.Wide(n, 11, false)) + 3; if (ink) { p.Text(n, 11, false, p.Soft, x, 7, room + 4, -1); p.Text(v, 14, true, Metric.Alarm(e.Id, h, s) ? Of(p.Skin.Hot) : p.White, x, 20, room + 4, -1); } x += room + 15;
                }
                return new SizeF(Math.Max(least, x + 1), 46);
            }
            bool two = h.Shape == 1; float wide = Math.Max(least, two ? h.Short ? 330 : 470 : h.Short ? 190 : 268), half = (wide - 2 * pad - 22) / 2, y = 10; int column = 0;
            Func<string, bool> whole = delegate(string id) { return id == "fps" || id == "graph" || id == "cores"; }; for (int i = 0; i < l.Count; i++)
            {
                Metric e = l[i]; bool big = whole(e.Id), alone = two && column == 0 && (i == l.Count - 1 || whole(l[i + 1].Id)); /* nobody beside it: it takes the line */ float high = h.Bars ? 28 : 21; if (big && column == 1) { y += high; column = 0; }
                if (e.Id == "fps") { float x = pad; if (face) { if (ink) Face(p.G, c, s, x - 3, y, 38, k); x += 44; } if (ink) { p.Text(fps, 38, true, rate, x, y - 8, 150, -1); p.Text("FPS", 12.5f, true, Of(p.Skin.Accent), x + p.Wide(fps, 38, true) + 5, y + 20, 40, -1); } y += 46; continue; }
                if (e.Id == "graph") { if (ink) Line(p, s, new RectangleF(pad, y + 3, wide - 2 * pad, 42), true); y += 53; continue; }
                if (e.Id == "cores") { if (ink) Cores(p, s, pad, y + 3, wide - 2 * pad, 24); y += 35; continue; }
                float at = pad + column * (half + 22), room = two && !alone ? half : wide - 2 * pad; if (ink) { string v = e.Value(s); float w = p.Wide(v, 13.5f, true) + 2; p.Text(h.Short ? e.Short : e.Name, 12, false, p.Soft, at, y + 2, room - w - 4, -1); p.Text(v, 13.5f, true, Metric.Alarm(e.Id, h, s) ? Of(p.Skin.Hot) : p.White, at + room - w - 6, y, w + 6, 1); if (h.Bars && e.Level != null) p.Bar(at, y + 21, room, 3, Math.Max(0, e.Level(s)), Metric.Alarm(e.Id, h, s) ? Of(p.Skin.Hot) : Tone(p, e)); }
                if (two && column == 0 && !alone) column = 1; else { column = 0; y += high; }
            }
            return new SizeF(wide, y + (column == 1 ? h.Bars ? 28 : 21 : 0) + 9);
        }
        static float Rate(Pens p, Stats s, float x, float y, float size, bool hot) { string t = s.Fps > 0 ? s.Fps.ToString("0") : "–"; p.Text(t, size, true, hot ? Of(p.Skin.Hot) : p.White, x, y, 200, -1); float w = p.Wide(t, size, true); p.Text("FPS", 12, true, Of(p.Skin.Accent), x + w + 5, y + size * .72f, 40, -1); return x + w + 34; }
        static float Small(Pens p, Config c, Stats s, float k) { Face(p.G, c, s, 11, 9, 28, k); Rate(p, s, 48, 4, 27, Metric.Alarm("fps", c.Hud, s)); if (s.Low > 0) { p.Text("1%", 11, false, p.Soft, 100, 8, 55, 1); p.Text(s.Low.ToString("0"), 14, true, p.White, 100, 21, 55, 1); } return 48; }
        static float Slim(Pens p, Config c, Stats s, float wide, float k)
        {
            Face(p.G, c, s, 11, 9, 28, k); Rate(p, s, 48, 4, 27, Metric.Alarm("fps", c.Hud, s)); Line(p, s, new RectangleF(136, 9, 96, 28), false); Action<float, string, double, double, Color, bool> chip = delegate(float x, string name, double temp, double use, Color ink, bool hot) { p.Ring(x, 6, 34, use / 100, ink); p.Text(temp < 0 ? "–" : temp.ToString("0"), 12.5f, true, hot ? Of(p.Skin.Hot) : p.White, x, 14, 34, 0); p.Text(name, 11, false, p.Soft, x + 40, 8, 48, -1); p.Text(use < 0 ? "–" : use.ToString("0") + "%", 13, true, p.White, x + 40, 21, 48, -1); }; chip(244, "CPU", s.CpuTemp, s.Core >= 0 ? s.Core : s.CpuUse, Of(p.Skin.Cpu), Metric.Alarm("cput", c.Hud, s)); chip(330, Lang.T("Placa"), s.GpuTemp, s.GpuUse, Of(p.Skin.Gpu), Metric.Alarm("gput", c.Hud, s)); return 49;
        }
        /// Without the cores there is nothing under the processor: the two memories stand side by side, and the panel is shorter by one line.
        static float Less(Stats s) { return s.Cores == null || s.Cores.Length == 0 ? 24 : 0; }
        static float Full(Pens p, Config c, Stats s, float wide, float k)
        {
            const float pad = 18; float room = wide - 2 * pad, half = (room - 16) / 2; Skin skin = p.Skin; Face(p.G, c, s, pad, 15, 42, k); Rate(p, s, pad + 54, 8, 44, Metric.Alarm("fps", c.Hud, s));
            string[][] side = { new string[] { Lang.T("1% lentos"), s.Low > 0 ? s.Low.ToString("0") : "–" }, new string[] { Lang.T("Quadro"), s.Fps > 0 ? N(1000 / s.Fps, "0.0") + " ms" : "–" }, new string[] { Lang.T("Engasgos"), s.Stutters >= 0 ? s.Stutters.ToString("0") : "–" } }; for (int i = 0; i < 3; i++) { p.Text(side[i][0], 11.5f, false, p.Soft, 190, 12 + i * 17, 80, -1); p.Text(side[i][1], 12.5f, true, p.White, 250, 11 + i * 17, wide - pad - 250, 1); }
            Line(p, s, new RectangleF(pad, 72, room, 46), true);
            Action<float, string, double, double, double, double, int, Color, bool> chip = delegate(float x, string name, double temp, double use, double mhz, double watts, int fan, Color ink, bool hot) { p.Ring(x, 131, 58, use / 100, ink); p.Text(temp < 0 ? "–" : temp.ToString("0") + "°", 17, true, hot ? Of(skin.Hot) : p.White, x + 2, 145, 58, 0); p.Text(use < 0 ? "" : use.ToString("0") + "%", 11, false, p.Soft, x, 172, 58, 0); p.Text(name, 11.5f, false, p.Soft, x + 68, 131, half - 68, -1); p.Text(mhz > 0 ? N(mhz / 1000, "0.00") + " GHz" : "–", 13.5f, true, p.White, x + 68, 146, half - 66, -1); p.Text((watts > 0 ? N(watts, "0") + " W" : "") + (fan > 0 ? "  " + N(fan / 1000.0, "0.0") + "k rpm" : ""), 11.5f, false, p.Soft, x + 68, 166, half - 62, -1); };
            chip(pad, Lang.T("Processador"), s.CpuTemp, s.CpuUse, s.CpuMhz, s.CpuWatts, s.FanCpu, Of(skin.Cpu), Metric.Alarm("cput", c.Hud, s)); chip(pad + half + 16, Lang.T("Placa"), s.GpuTemp, s.GpuUse, s.GpuMhz, s.GpuWatts, s.FanGpu, Of(skin.Gpu), Metric.Alarm("gput", c.Hud, s));
            int n = s.Cores == null ? 0 : s.Cores.Length; if (n > 0) { float step = half / n, w = Math.Max(1.5f, Math.Min(8, step - 2)); for (int i = 0; i < n; i++) { float x = pad + i * step, h = Math.Max(1.5f, s.Cores[i] / 100f * 22); using (SolidBrush back = new SolidBrush(p.Dim)) p.G.FillRectangle(back, x, 203, w, 22); using (SolidBrush ink = new SolidBrush(Of(s.Cores[i] >= 95 ? skin.Hot : skin.Cpu))) p.G.FillRectangle(ink, x, 225 - h, w, h); } p.Text(Lang.T("Núcleos, o mais cheio em ") + s.Core.ToString("0") + "%", 11, false, p.Soft, pad, 229, half + 8, -1); }
            float at = pad + half + 16; bool vram = s.VideoTotal > 0, full = vram && s.VideoUsed >= s.VideoTotal * .95, low = s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory; p.Text("VRAM", 11, false, p.Soft, at, 200, 60, -1); p.Text(vram ? N(s.VideoUsed, "0.0") + " / " + N(s.VideoTotal, "0.0") : "–", 11.5f, true, p.White, at, 200, half, 1); p.Bar(at, 216, half, 4, vram ? s.VideoUsed / s.VideoTotal : 0, Of(full ? skin.Hot : skin.Gpu)); float less = Less(s), side_ = less > 0 ? pad : at, down = 224 - less; p.Text("RAM", 11, false, p.Soft, side_, down, 60, -1); p.Text(s.FreeGb >= 0 ? N(s.TotalGb - s.FreeGb, "0.0") + " / " + N(s.TotalGb, "0.0") : "–", 11.5f, true, p.White, side_, down, half, 1); p.Bar(side_, down + 16, half, 4, s.TotalGb > 0 && s.FreeGb >= 0 ? 1 - s.FreeGb / s.TotalGb : 0, Of(low ? skin.Hot : skin.Accent));
            double lean = Balance(s); bool held = double.IsNaN(lean); p.Text("CPU", 11, true, held || lean > -.25 ? p.Soft : Of(skin.Cpu), pad, 262 - less, 30, -1); p.Text(Lang.T("Placa"), 11, true, held || lean < .25 ? p.Soft : Of(skin.Gpu), wide - pad - 40, 262 - less, 40, 1); float from = pad + 32, span = wide - 2 * pad - 74; p.Bar(from, 268 - less, span, 4, 0, Color.White); if (!held) { float x = from + span / 2 + (float)lean * (span / 2 - 5); using (SolidBrush dot = new SolidBrush(Of(skin.Accent))) p.G.FillEllipse(dot, x - 5, 265 - less, 10, 10); }
            p.Text(held ? s.Locked > 0 ? Lang.T("Quem segura é o limite de ") + s.Locked + " FPS" : Lang.T("Sem leitura") : lean < -.25 ? Lang.T("O processador está mais perto do limite") : lean > .25 ? Lang.T("A placa está mais perto do limite") : Lang.T("Os dois estão equilibrados"), 11.5f, false, p.Soft, pad, 280 - less, room, 0); if (!string.IsNullOrEmpty(s.Say) && c.Hud.Tips || s.Test > 0) using (Pen rule = new Pen(Color.FromArgb(26, 255, 255, 255))) p.G.DrawLine(rule, pad, 304 - less, wide - pad, 304 - less); return 313 - less;
        }
        /// The last minute of frame times, with light under the line; the slowest frame of each second stands out.
        static void Line(Pens q, Stats s, RectangleF r, bool rich)
        {
            Graphics g = q.G; Skin skin = q.Skin; int n = s.Usual == null ? 0 : Math.Min(60, s.Usual.Length); if (n < 3) { if (rich) q.Text(!s.Ready && s.Game != null && s.Fps <= 0 ? Lang.T("Falta a permissão para contar") : s.Dark ? Lang.T("Sem contagem neste jogo") : Lang.T("Esperando os quadros"), 11.5f, false, q.Soft, r.X, r.Y + 14, r.Width, 0); return; } int from = s.Usual.Length - n; List<int> l = new List<int>(); for (int i = 0; i < n; i++) l.Add(s.Usual[from + i]); l.Sort(); double usual = l[n / 2], most = Math.Max(300, usual * 2.6); PointF[] p = new PointF[n]; Func<double, float> y = delegate(double v) { return (float)(r.Bottom - 1 - Math.Min(1, v / most) * (r.Height - 2)); };
            for (int i = 0; i < n; i++) p[i] = new PointF(r.Right - (n - 1 - i) * r.Width / 59, y(s.Usual[from + i]));
            if (rich) { using (Pen mark = new Pen(Color.FromArgb(46, 255, 255, 255))) { mark.DashPattern = new float[] { 2, 4 }; float last = -99; foreach (int f in new int[] { 30, 60, 120 }) if (10000.0 / f < most * .96) { float at = y(10000.0 / f); if (Math.Abs(at - last) < 13) continue; last = at; g.DrawLine(mark, r.X, at, r.Right - 20, at); if (Math.Abs(at - p[n - 1].Y) > 9) q.Text(f.ToString(), 10, false, q.Soft, r.Right - 18, at - 7, 18, 1); } } }
            using (GraphicsPath area = new GraphicsPath()) { area.AddLines(p); area.AddLine(p[n - 1].X, r.Bottom, p[0].X, r.Bottom); area.CloseFigure(); using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y, r.Width, r.Height + 1), Color.FromArgb(rich ? 110 : 80, Of(skin.Accent)), Color.FromArgb(0, Of(skin.Accent)), 90f)) g.FillPath(b, area); }
            using (Pen spike = new Pen(Of(skin.Hot), 2)) for (int i = 0; i < n; i++) { int top = s.Peaks != null && s.Peaks.Length == s.Usual.Length ? s.Peaks[from + i] : 0; if (top > 250 && top > s.Usual[from + i] * 1.9) g.DrawLine(spike, p[i].X, p[i].Y, p[i].X, y(top)); }
            using (Pen line = new Pen(Of(skin.Accent), 1.8f)) { line.LineJoin = LineJoin.Round; g.DrawLines(line, p); }
        }
    }
}
