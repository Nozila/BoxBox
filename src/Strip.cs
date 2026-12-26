using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Cerne
{
    /// What is in force right now, in words short enough for the taskbar. The window shows the same list.
    public sealed class Active
    {
        public string Id, Value, Note; public bool Warm; public double Degrees;
        static readonly CultureInfo Br = new CultureInfo("pt-BR"); public static readonly string[] Modes = { "Silencioso", "Economia", "Desempenho", "Entretenimento" };
        static Active Make(string id, string value, string note, bool warm, double degrees) { Active a = Make(id, value, note, warm); a.Degrees = degrees; return a; }
        static Active Make(string id, string value, string note, bool warm) { Active a = new Active(); a.Id = id; a.Value = value; a.Note = note; a.Warm = warm; return a; }
        /// Only what was really applied: limits come from the helper that set them, never from what was asked.
        public static List<Active> List(Config c, Stats s)
        {
            List<Active> l = new List<Active>(); bool game = s.Game != null; l.Add(Make("power", s.Mode >= 0 && s.Mode < 4 ? Modes[s.Mode] : "Energia", game ? s.Name : c.Steady ? "Modo estabilidade" : "Sem jogo", false));
            string cpu = s.Thermo == "holding" && s.ClockLimit > 0 ? "até " + (s.ClockLimit / 1000.0).ToString("0.00", Br) + " GHz" : s.Thermo == "ready" || s.Thermo == "holding" ? "teto " + c.Ceiling + "°" : s.Thermo == "ts" ? "ThrottleStop" : s.Thermo == "battery" ? "na bateria" : "sem teto"; l.Add(Make("cpu", s.CpuTemp > 0 ? s.CpuTemp.ToString("0") + "°" : "–", "CPU " + cpu, s.CpuTemp >= c.Ceiling - 2, s.CpuTemp));
            string gpu = s.Cap > 0 ? "até " + s.Cap + " MHz" : s.Offset > 0 ? "+" + s.Offset + " MHz" : "original"; l.Add(Make("gpu", s.GpuTemp > 0 ? s.GpuTemp.ToString("0") + "°" : "Repouso", "Placa " + gpu, s.Near || s.GpuHot, s.GpuTemp));
            l.Add(Make("fans", s.Fans == 1 ? "Máximo" : "Automático", "Ventoinhas", false)); l.Add(Make("battery", s.Charge < 0 ? "–" : s.Charge == 0 ? "100%" : s.Charge + "%", "Carga máxima", false)); return l;
        }
    }

    /// The mark at the size of an icon, for the taskbar. Same polygons as the window, with bolder eyes.
    public static class Mark
    {
        static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); }
        public static void Paint(Graphics g, float x, float y, float size, Mood mood, Form form, Skin skin)
        {
            int side = (int)Math.Ceiling(size) * (size > 64 ? 2 : 4); using (Bitmap b = new Bitmap(side, side, PixelFormat.Format32bppPArgb))
            {
                using (Graphics q = Graphics.FromImage(b))
                {
                    q.SmoothingMode = SmoothingMode.AntiAlias; q.TranslateTransform(side / 2f, side / 2f); q.ScaleTransform(side / 512f, side / 512f); RectangleF box = new RectangleF(-258, -258, 516, 516);
                    using (LinearGradientBrush main = new LinearGradientBrush(box, Of(skin.A1), Of(skin.A2), 90f)) using (SolidBrush second = new SolidBrush(Of(skin.B))) using (LinearGradientBrush head = new LinearGradientBrush(box, Of(skin.Head1), Of(skin.Head2), 90f))
                    {
                        foreach (List<Piece> l in new List<Piece>[] { form.Back, form.Core, form.Front }) foreach (Piece p in l) using (GraphicsPath path = new GraphicsPath(FillMode.Alternate)) { PointF[] v = new PointF[p.P.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = new PointF((float)p.P[2 * i], (float)p.P[2 * i + 1]); path.AddPolygon(v); q.FillPath(p.Role == 'a' ? (Brush)main : p.Role == 'b' ? (Brush)second : head, path); }
                        if (form.Turn == "orbit") { double[] m = Form.OnOrbit(.6, 1.015); q.FillEllipse(main, (float)m[0] - 34, (float)m[1] - 34, 68, 68); }
                    }
                    bool small = size <= 40; float wide = (float)form.EyeWide * (small ? 1.24f : 1), high = (float)form.EyeHigh * (small ? 1.12f : 1) * (mood == Mood.Focus ? .72f : 1), top = (float)form.EyeTop - 4, apart = (float)form.Apart * (small ? 1.06f : 1); RectangleF eyes = new RectangleF(-256, top - high / 2 - 1, 512, high + 2);
                    using (LinearGradientBrush lit = new LinearGradientBrush(eyes, Of(form.DarkEyes ? skin.EyeOnBody(true) : mood == Mood.Hot ? skin.EyeHot : skin.Eye1), Of(form.DarkEyes ? skin.EyeOnBody(false) : mood == Mood.Hot ? skin.EyeHot : skin.Eye2), 90f)) for (int i = -1; i <= 1; i += 2) using (GraphicsPath eye = new GraphicsPath()) { float ex = i * apart - wide / 2, ey = top - high / 2; eye.AddArc(ex, ey, wide, wide, 180, 180); eye.AddArc(ex, ey + high - wide, wide, wide, 0, 180); eye.CloseFigure(); q.FillPath(lit, eye); }
                }
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new RectangleF(x, y, size, size));
            }
        }
    }

    /// The readout that lives on the taskbar. It is a picture handed to Windows only when a character changes, and it
    /// leaves the screen while something is in full screen, so games never have to share the screen with it.
    public sealed class Strip : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct Pair { public int X, Y; public Pair(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct Track { public int Size, Flags; public IntPtr Window; public int Time; }
        delegate void Hook(IntPtr h, uint e, IntPtr w, int o, int c, uint thread, uint time);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string n);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Box b);
        [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h, uint how);
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
        [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how);
        [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref Pair at, ref Pair size, IntPtr from, ref Pair zero, uint key, ref int blend, uint f);
        [DllImport("user32")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, Hook h, uint p, uint t, uint f);
        [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32")] static extern bool TrackMouseEvent(ref Track t);
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32")] static extern bool DeleteDC(IntPtr d);

        readonly SynchronizationContext ui; readonly Action open; readonly Action<bool> showing; readonly ContextMenuStrip menu; readonly Hook watch; readonly IntPtr hook; readonly object gate = new object();
        Config config; Stats stats; string shown; bool visible, over, light, disposed; volatile bool wanted; int themeAge; public int Draws;
        public bool Visible { get { return visible; } } public Action Switched; // another program came to the front

        public Strip(Action onOpen, ContextMenuStrip onRight, Action<bool> onShowing)
        {
            ui = SynchronizationContext.Current; open = onOpen; menu = onRight; showing = onShowing;
            CreateParams p = new CreateParams(); p.Caption = "Cerne na barra de tarefas"; p.Style = unchecked((int)0x80000000); p.ExStyle = 0x80000 | 0x80 | 0x8000000 | 0x8; CreateHandle(p); // layered, no taskbar button, never takes the focus, on top
            watch = delegate { Check(); if (Switched != null) Switched(); }; hook = SetWinEventHook(3, 3, IntPtr.Zero, watch, 0, 0, 0); // another window came to the front
        }
        /// Called by the monitor after each reading, on its own thread. Costs a few microseconds when nothing changed.
        public void Tick(Config c, Stats s) { lock (gate) { config = c; stats = s; } wanted = c.Strip; string key; Rectangle at; bool on = Find(out at); key = on ? Key(at) : null; if (key != shown || on && Below()) ui.Post(delegate { Check(); }, null); }
        string Key(Rectangle at) { StringBuilder b = new StringBuilder(); b.Append(at).Append(over).Append(light); lock (gate) if (stats != null) b.Append(Mind.Glance(stats)).Append(config.Shape).Append(config.Palette); lock (gate) if (stats != null) foreach (Active a in Active.List(config, stats)) b.Append('|').Append(a.Value).Append('/').Append(a.Note).Append(a.Warm); return b.ToString(); }

        /// The free part of the taskbar: left of the centered icons or, when the icons are on the left, before the clock.
        bool Find(out Rectangle at)
        {
            at = Rectangle.Empty; if (!wanted) return false; IntPtr bar = FindWindow("Shell_TrayWnd", null); Box b, n; if (bar == IntPtr.Zero || !IsWindowVisible(bar) || !GetWindowRect(bar, out b)) return false; Rectangle screen = Screen.PrimaryScreen.Bounds;
            if (b.R - b.L < b.B - b.T || b.T > screen.Bottom - 20 || Covered(screen)) return false; // vertical, hidden by auto-hide, or behind a full screen program
            double k = GetDpiForWindow(bar) / 96.0; int left = (int)(12 * k), end = b.R, first = b.R, last = b.L; IntPtr start = FindWindowEx(bar, IntPtr.Zero, "Start", null), tray = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null), tasks = FindWindowEx(bar, IntPtr.Zero, "ReBarWindow32", null);
            if (start != IntPtr.Zero && GetWindowRect(start, out n) && n.R > n.L) first = n.L; if (tasks != IntPtr.Zero && GetWindowRect(tasks, out n) && n.R > n.L) last = n.R; if (tray != IntPtr.Zero && GetWindowRect(tray, out n) && n.R > n.L) end = n.L;
            int need = (int)(Wide * k), room = first - left - (int)(12 * k); if (Widgets) room = 0; if (room >= Least * k) at = Rectangle.FromLTRB(b.L + left, b.T, b.L + left + Math.Min(need, room), b.B); else { room = end - last - (int)(16 * k); if (room < Least * k) return false; int w = Math.Min(need, room); at = Rectangle.FromLTRB(end - w - (int)(8 * k), b.T, end - (int)(8 * k), b.B); } return true;
        }
        const int Wide = 506, Least = 284; bool widgets; bool Widgets { get { Theme(); return widgets; } }
        void Theme()
        {
            if (themeAge != 0 && unchecked(Environment.TickCount - themeAge) < 5000) return; themeAge = Environment.TickCount | 1;
            using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) light = r != null && r.GetValue("SystemUsesLightTheme") is int && (int)r.GetValue("SystemUsesLightTheme") == 1;
            using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced")) { object v = r == null ? null : r.GetValue("TaskbarDa"), a = r == null ? null : r.GetValue("TaskbarAl"); widgets = !(v is int && (int)v == 0) && !(a is int && (int)a == 0); }
        }
        static bool Covered(Rectangle screen)
        {
            IntPtr f = GetForegroundWindow(); Box b; if (f == IntPtr.Zero || !GetWindowRect(f, out b) || b.L > screen.Left || b.T > screen.Top || b.R < screen.Right || b.B < screen.Bottom) return false;
            StringBuilder s = new StringBuilder(64); GetClassName(f, s, 64); string c = s.ToString(); return c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd" && c != "XamlExplorerHostIslandWindow" && c != "Windows.UI.Core.CoreWindow" && c != "ForegroundStaging";
        }
        /// Clicking on the taskbar brings it above everything, this readout included.
        bool Below() { if (!visible) return false; IntPtr bar = FindWindow("Shell_TrayWnd", null), h = Handle; for (int i = 0; i < 200 && (h = GetWindow(h, 3)) != IntPtr.Zero; i++) if (h == bar) return true; return false; }

        public void Check()
        {
            if (disposed) return; Rectangle at; bool on = Find(out at) && stats != null; if (on != visible) { visible = on; if (!on) { ShowWindow(Handle, 0); shown = null; } if (showing != null) showing(on); } if (!on) return;
            string key = Key(at); if (key != shown) { shown = key; List<Active> l; Mood mood; Form form; Palette tone; lock (gate) { form = Form.Get(config.Shape); tone = Palette.Get(config.Palette); l = Active.List(config, stats); mood = Mind.Glance(stats); } using (Bitmap b = Draw(l, mood, form, tone, at.Width, at.Height, light, over)) Put(Handle, b, at); Draws++; ShowWindow(Handle, 8); SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); } else if (Below()) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }
        internal static void Put(IntPtr window, Bitmap b, Rectangle at)
        {
            IntPtr d = CreateCompatibleDC(IntPtr.Zero), h = b.GetHbitmap(Color.FromArgb(0)), was = SelectObject(d, h); Pair p = new Pair(at.X, at.Y), s = new Pair(at.Width, at.Height), z = new Pair(0, 0); int blend = 0x01FF0000; // use the transparency of the picture itself
            UpdateLayeredWindow(window, IntPtr.Zero, ref p, ref s, d, ref z, 0, ref blend, 2); SelectObject(d, was); DeleteObject(h); DeleteDC(d);
        }

        static readonly int[] Widths = { 106, 128, 134, 92 }; const int Badge = 36;
        internal static readonly string Face = Has("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI", Strong = Has("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
        static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); }
        static bool Has(string name) { using (Font f = new Font(name, 12, GraphicsUnit.Pixel)) return f.Name == name; }
        /// The mark, then one column per thing in force. The chips get a dial: the number is the temperature, the arc is how far it is from 30 to 100 °C.
        public static Bitmap Draw(List<Active> l, Mood mood, Form form, Palette palette, int w, int h, bool light, bool over)
        {
            Skin skin = palette.For(!light); Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); float k = h / 48f; Color text = light ? Color.FromArgb(26, 26, 28) : Color.White, soft = light ? Color.FromArgb(84, 85, 92) : Color.FromArgb(196, 197, 204), warm = Of(skin.Hot), rail = light ? Color.FromArgb(34, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255);
            using (Graphics g = Graphics.FromImage(b)) using (Font big = new Font(Strong, 12.5f * k, GraphicsUnit.Pixel)) using (Font small = new Font(Face, 11f * k, GraphicsUnit.Pixel)) using (Font dial = new Font(Strong, 11.5f * k, GraphicsUnit.Pixel)) using (StringFormat f = new StringFormat(StringFormat.GenericTypographic)) using (StringFormat mid = new StringFormat(StringFormat.GenericTypographic))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; f.Trimming = StringTrimming.EllipsisCharacter; f.FormatFlags |= StringFormatFlags.NoWrap; mid.Alignment = mid.LineAlignment = StringAlignment.Center; mid.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush hit = new SolidBrush(Color.FromArgb(over ? 26 : 1, light ? Color.Black : Color.White))) using (GraphicsPath p = Round(new RectangleF(0, 4 * k, w, h - 8 * k), 6 * k)) g.FillPath(hit, p); // alpha 1 keeps the whole area clickable
                Mark.Paint(g, 8 * k, 10 * k, 28 * k, mood, form, skin); float x = (10 + Badge) * k;
                for (int i = 0; i < l.Count && i < Widths.Length; i++)
                {
                    float room = Widths[i] * k; if (x + room > w + 1) break; Active a = l[i]; bool chip = a.Id == "cpu" || a.Id == "gpu"; float at = x + (chip ? 39 * k : 0), wide = room - (at - x) - 8 * k; string top = a.Value, below = a.Note;
                    if (chip)
                    {
                        int cut = a.Note.IndexOf(' '); below = cut < 0 ? a.Note : a.Note.Substring(0, cut); top = a.Degrees > 0 ? a.Note.Substring(cut + 1) : a.Value == "–" ? "Sem leitura" : a.Value; if (top.Length > 0) top = char.ToUpper(top[0]) + top.Substring(1);
                        RectangleF r = new RectangleF(x + 1.5f * k, 9.5f * k, 29 * k, 29 * k); Color own = a.Warm ? warm : Of(a.Id == "cpu" ? skin.Cpu : skin.Gpu);
                        using (Pen p = new Pen(rail, 3 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, r, 135, 270); } if (a.Degrees > 0) using (Pen p = new Pen(own, 3 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, r, 135, (float)Math.Max(1, 270 * Math.Min(1, (a.Degrees - 30) / 70))); }
                        using (SolidBrush t = new SolidBrush(text)) g.DrawString(a.Degrees > 0 ? a.Degrees.ToString("0") : "–", dial, t, new RectangleF(r.X, r.Y + .5f * k, r.Width, r.Height), mid);
                    }
                    using (SolidBrush t = new SolidBrush(text)) g.DrawString(top, big, t, new RectangleF(at, 7 * k, wide, 18 * k), f); using (SolidBrush t = new SolidBrush(soft)) g.DrawString(below, small, t, new RectangleF(at, 24.5f * k, wide, 16 * k), f); x += room;
                }
            }
            return b;
        }
        internal static GraphicsPath Round(RectangleF r, float c) { GraphicsPath p = new GraphicsPath(); c *= 2; p.AddArc(r.X, r.Y, c, c, 180, 90); p.AddArc(r.Right - c, r.Y, c, c, 270, 90); p.AddArc(r.Right - c, r.Bottom - c, c, c, 0, 90); p.AddArc(r.X, r.Bottom - c, c, c, 90, 90); p.CloseFigure(); return p; }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // a click must not take the focus from anyone
            if (m.Msg == 0x202) open(); else if (m.Msg == 0x205 && menu != null) menu.Show(Cursor.Position);
            else if (m.Msg == 0x200 && !over) { over = true; Track t = new Track(); t.Size = Marshal.SizeOf(typeof(Track)); t.Flags = 2; t.Window = Handle; TrackMouseEvent(ref t); Check(); } else if (m.Msg == 0x2A3) { over = false; Check(); }
            base.WndProc(ref m);
        }
        public void Dispose() { if (disposed) return; disposed = true; UnhookWinEvent(hook); DestroyHandle(); }
    }
}
