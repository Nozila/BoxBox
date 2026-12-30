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

namespace BoxBox
{
    /// What is in force right now, in words short enough for the taskbar. The window shows the same list.
    public sealed class Active
    {
        public string Id, Value, Note, Top, Below; public bool Warm; public double Degrees; public int Trend; // Top, Below: the two lines on the taskbar; Trend: 1 rising, -1 falling
        static readonly CultureInfo Br = Lang.Culture; public static readonly string[] Modes = { Lang.T("Silencioso"), Lang.T("Economia"), Lang.T("Desempenho"), Lang.T("Entretenimento") }, Notes = { Lang.T("Menos ruído, menos força"), Lang.T("Poupa a bateria"), Lang.T("Toda a força, mais ruído"), Lang.T("Para vídeo e uso leve") };
        static Active Make(string id, string value, string note, bool warm, double degrees) { Active a = Make(id, value, note, warm); a.Degrees = degrees; return a; }
        static Active Make(string id, string value, string note, bool warm) { Active a = new Active(); a.Id = id; a.Value = value; a.Note = note; a.Warm = warm; return a; }
        /// Only what was really applied: limits come from the helper that set them, never from what was asked.
        public static List<Active> List(Config c, Stats s)
        {
            List<Active> l = new List<Active>(); bool game = s.Game != null; l.Add(Make("power", s.Mode >= 0 && s.Mode < 4 ? Modes[s.Mode] : Lang.T("Energia"), game ? s.Name : c.Steady ? Lang.T("Modo estabilidade") : Lang.T("Sem jogo"), false));
            string cpu = s.Thermo == "holding" && s.ClockLimit > 0 ? Lang.T("até ") + (s.ClockLimit / 1000.0).ToString("0.00", Br) + " GHz" : s.Thermo == "ready" || s.Thermo == "holding" ? Lang.T("teto ") + c.Ceiling + "°" : s.Thermo == "ts" ? "ThrottleStop" : s.Thermo == "battery" ? Lang.T("na bateria") : Lang.T("sem teto"); l.Add(Make("cpu", s.CpuTemp > 0 ? s.CpuTemp.ToString("0") + "°" : "–", "CPU " + cpu, s.CpuTemp >= c.Ceiling - 2, s.CpuTemp));
            string gpu = s.Cap > 0 ? Lang.T("até ") + s.Cap + " MHz" : s.Offset > 0 ? "+" + s.Offset + " MHz" : Lang.T("original"); l.Add(Make("gpu", s.GpuTemp > 0 ? s.GpuTemp.ToString("0") + "°" : Lang.T("Repouso"), Lang.T("Placa ") + gpu, s.Near || s.GpuHot, s.GpuTemp));
            l.Add(Make("fans", s.Fans == 1 ? Lang.T("Máximo") : Lang.T("Automático"), Lang.T("Ventoinhas"), false)); l.Add(Make("battery", s.Charge < 0 ? "–" : s.Charge == 0 ? "100%" : s.Charge + "%", Lang.T("Limite da carga"), false)); foreach (Active a in l) a.Split(); return l;
        }
        void Split() { Top = Value; Below = Note; if (Id != "cpu" && Id != "gpu") return; int cut = Note.IndexOf(' '); Below = cut < 0 ? Note : Note.Substring(0, cut); Top = Degrees > 0 ? Note.Substring(cut + 1) : Value == "–" ? Lang.T("Sem leitura") : Value; if (Top.Length > 0) Top = char.ToUpper(Top[0]) + Top.Substring(1); }
        /// The same columns with what is being measured this second, for when the pointer is over the taskbar. A column without a reading keeps what it had.
        public static List<Active> Live(Config c, Stats s, int battery, bool plugged)
        {
            List<Active> l = List(c, s); foreach (Active a in l)
            {
                double watts = Math.Max(0, s.CpuWatts) + Math.Max(0, s.GpuWatts); int rpm = Math.Max(s.FanCpu, s.FanGpu);
                if (a.Id == "power" && s.Fps > 0) { a.Top = s.Fps.ToString("0") + " FPS"; a.Below = s.Low > 0 ? Lang.T("1% lentos: ") + s.Low.ToString("0") : s.Name; } else if (a.Id == "power" && watts > 0) { a.Top = watts.ToString("0") + " W"; a.Below = Lang.T("De calor agora"); }
                else if (a.Id == "cpu" && s.CpuMhz > 0) { a.Top = (s.CpuMhz / 1000).ToString("0.00", Br) + " GHz"; if (s.CpuUse >= 0) a.Below = s.CpuUse.ToString("0") + Lang.T("% de uso"); } else if (a.Id == "gpu" && s.GpuTemp > 0 && s.GpuMhz > 0) { a.Top = (s.GpuMhz / 1000).ToString("0.00", Br) + " GHz"; if (s.GpuUse >= 0) a.Below = s.GpuUse.ToString("0") + Lang.T("% de uso"); }
                else if (a.Id == "fans" && rpm > 0) a.Top = rpm.ToString("#,0", Br) + " rpm"; else if (a.Id == "battery" && battery >= 0) { a.Top = battery + "%"; a.Below = plugged ? Lang.T("Na tomada") : Lang.T("Na bateria"); }
            }
            return l;
        }
    }

    /// Where the taskbar is between two pictures. With nothing moving there is none.
    public sealed class Motion
    {
        public List<Active> Was; public double Go = 1, Lid = 1, Look, Press; // Go: 0 at the old text, 1 at the new one; Lid: how open the eyes are; Look: how far they turned to the numbers
        /// Fast at first, slow at the end.
        public static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return 1 - Math.Pow(1 - t, 3); }
        /// The eyelids of one blink, from 0 to 1.
        public static double Blink(double t) { return t <= 0 || t >= 1 ? 1 : t < .35 ? 1 - .94 * t / .35 : t < .5 ? .06 : .06 + .94 * Ease((t - .5) / .5); }
        /// Worth moving: other words, or a temperature that jumped. One degree up or down only changes the number.
        public static bool Worth(List<Active> a, List<Active> b) { if (a == null || a.Count != b.Count) return true; for (int i = 0; i < a.Count; i++) if (a[i].Top != b[i].Top || a[i].Below != b[i].Below || a[i].Warm != b[i].Warm || Math.Abs(a[i].Degrees - b[i].Degrees) >= 4) return true; return false; }
    }

    /// The mark at the size of an icon, for the taskbar. Same polygons as the window, with bolder eyes.
    public static class Mark
    {
        static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); }
        public static void Paint(Graphics g, float x, float y, float size, Mood mood, Form form, Skin skin, double lid = 1, double look = 0)
        {
            if (size <= 40) form = form.Tiny;
            int side = (int)Math.Ceiling(size) * (size > 64 ? 2 : 4); using (Bitmap b = new Bitmap(side, side, PixelFormat.Format32bppPArgb))
            {
                using (Graphics q = Graphics.FromImage(b))
                {
                    q.SmoothingMode = SmoothingMode.AntiAlias; q.TranslateTransform(side / 2f, side / 2f); q.ScaleTransform(side / 512f, side / 512f); RectangleF box = new RectangleF(-258, -258, 516, 516);
                    bool wheel = form.Turn == "wheel", flat = wheel && mood == Mood.Hurt; uint band = skin.Band(mood); using (LinearGradientBrush main = new LinearGradientBrush(box, Of(wheel ? band : skin.A1), Of(wheel ? band : skin.A2), 90f)) using (SolidBrush second = new SolidBrush(Of(skin.B))) using (LinearGradientBrush head = new LinearGradientBrush(box, Of(skin.Head1), Of(skin.Head2), 90f))
                    {
                        foreach (List<Piece> l in new List<Piece>[] { form.Back, form.Core, form.Front }) foreach (Piece p in l) using (GraphicsPath path = new GraphicsPath(FillMode.Alternate)) { double[] at = flat && p.Role == 'h' ? Form.Tread(1) : p.P; PointF[] v = new PointF[at.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = flat && p.Role == 'a' ? new PointF((float)(at[2 * i] * .98), (float)(at[2 * i + 1] * (1 - Form.Squash) - Form.Lift)) : new PointF((float)at[2 * i], (float)at[2 * i + 1]); path.AddPolygon(v); q.FillPath(p.Role == 'a' ? (Brush)main : p.Role == 'b' ? (Brush)second : head, path); }
                        if (form.Turn == "orbit") { double[] m = Form.OnOrbit(.6, 1.015); q.FillEllipse(main, (float)m[0] - 34, (float)m[1] - 34, 68, 68); }
                    }
                    bool small = size <= 40; float wide = (float)form.EyeWide * (small ? 1.24f : 1), high = Math.Max(12, (float)(form.EyeHigh * lid) * (small ? 1.12f : 1) * (mood == Mood.Focus ? .72f : 1)), top = (float)form.EyeTop - 4 - (flat ? (float)Form.Lift : 0), apart = (float)form.Apart * (small ? 1.06f : 1); RectangleF eyes = new RectangleF(-256, top - high / 2 - 1, 512, high + 2);
                    if (flat || wheel && (mood == Mood.Happy || mood == Mood.Better || mood == Mood.Record)) using (Pen line = new Pen(Of(skin.Eye1), wide * (flat ? .4f : small ? .36f : .34f))) { line.StartCap = line.EndCap = LineCap.Round; for (int i = -1; i <= 1; i += 2) { float ex = i * apart, r = wide * .55f, up = flat ? 0 : 20, low = flat ? 26 : -58; GraphicsState was = q.Save(); q.TranslateTransform(ex, top); if (flat) q.RotateTransform(i * 20); q.DrawBezier(line, -r, up, -r / 3, up + low, r / 3, up + low, r, up); q.Restore(was); } }
                    else using (LinearGradientBrush lit = new LinearGradientBrush(eyes, Of(form.DarkEyes ? skin.EyeOnBody(true) : mood == Mood.Hot ? skin.EyeHot : skin.Eye1), Of(form.DarkEyes ? skin.EyeOnBody(false) : mood == Mood.Hot ? skin.EyeHot : skin.Eye2), 90f)) for (int i = -1; i <= 1; i += 2) using (GraphicsPath eye = new GraphicsPath()) { float ex = i * apart - wide / 2 + (float)(look * 34 * form.Roam), ey = top - high / 2; if (high >= wide) { eye.AddArc(ex, ey, wide, wide, 180, 180); eye.AddArc(ex, ey + high - wide, wide, wide, 0, 180); } else { eye.AddArc(ex, ey, high, high, 90, 180); eye.AddArc(ex + wide - high, ey, high, high, 270, 180); } eye.CloseFigure(); q.FillPath(lit, eye); }
                }
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new RectangleF(x, y, size, size));
            }
        }
    }

    /// The readout that lives on the taskbar. It is a picture handed to Windows only when a character changes or something
    /// moves for a quarter of a second, and it leaves the screen while something is in full screen, so games never have to
    /// share the screen with it. It blinks now and then, except on battery, with a game open or with animations off in Windows.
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

        readonly SynchronizationContext ui; readonly Action open; readonly Action<bool> showing; readonly Action<Point> menu; readonly Hook watch; readonly IntPtr hook; readonly object gate = new object();
        Config config; Stats stats; string shown; bool visible, over, light, disposed; volatile bool wanted; int themeAge; public int Draws;
        public bool Visible { get { return visible; } } public Action Switched; // another program came to the front

        public Strip(Action onOpen, Action<Point> onRight, Action<bool> onShowing)
        {
            ui = SynchronizationContext.Current; open = onOpen; menu = onRight; showing = onShowing;
            CreateParams p = new CreateParams(); p.Caption = Lang.T("Box Box na barra de tarefas"); p.Style = unchecked((int)0x80000000); p.ExStyle = 0x80000 | 0x80 | 0x8000000 | 0x8; CreateHandle(p); // layered, no taskbar button, never takes the focus, on top
            watch = delegate { Check(); if (Switched != null) Switched(); }; move.Tick += delegate { Frame(); }; Power(); hook = SetWinEventHook(3, 3, IntPtr.Zero, watch, 0, 0, 0); // another window came to the front
        }
        /// Called by the monitor after each reading, on its own thread. Costs a few microseconds when nothing changed.
        public void Tick(Config c, Stats s) { lock (gate) { config = c; stats = s; Trend(s); } wanted = c.Strip; if (Eyes.Dark) return; /* nobody can see it; it is drawn again when the screen comes back */ string key; Rectangle at; bool on = Find(out at); key = on ? Key(at) : null; if (key != shown || on && Below()) ui.Post(delegate { Check(); }, null); }
        /// Compares with half a minute ago, so that a second of noise is not a direction.
        void Trend(Stats s) { int now = Environment.TickCount; past.Enqueue(new double[] { now, s.CpuTemp, s.GpuTemp }); while (past.Count > 1 && unchecked(now - (int)past.Peek()[0]) > 32000) past.Dequeue(); double[] p = past.Peek(); bool old = unchecked(now - (int)p[0]) > 20000; rise[0] = old ? Way(p[1], s.CpuTemp) : 0; rise[1] = old ? Way(p[2], s.GpuTemp) : 0; }
        internal static int Way(double was, double now) { return was <= 0 || now <= 0 || Math.Abs(now - was) < 4 ? 0 : now > was ? 1 : -1; }
        readonly Queue<double[]> past = new Queue<double[]>(); readonly int[] rise = new int[2]; int battery = -1; bool plugged = true;
        List<Active> Now_() { List<Active> l = over ? Active.Live(config, stats, battery, plugged) : Active.List(config, stats); foreach (Active a in l) if (a.Id == "cpu") a.Trend = rise[0]; else if (a.Id == "gpu") a.Trend = rise[1]; return l; }
        string Key(Rectangle at) { StringBuilder b = new StringBuilder(); b.Append(at).Append(over).Append(light); lock (gate) if (stats != null) { b.Append(Mind.Glance(stats)).Append(config.Shape).Append(config.Palette); foreach (Active a in Now_()) b.Append('|').Append(a.Value).Append('/').Append(a.Top).Append('/').Append(a.Below).Append(a.Warm).Append(a.Trend); } return b.ToString(); }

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
            if (disposed) return; Rectangle at; bool on = Find(out at) && stats != null, entering = on && !visible; if (on != visible) { visible = on; if (!on) { ShowWindow(Handle, 0); shown = null; move.Stop(); still = Free(still); } if (showing != null) showing(on); } if (!on) return;
            string key = Key(at); if (key == shown) { if (Below()) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); return; } bool first = shown == null; shown = key; place = at; List<Active> l; string look; lock (gate) { mood = Mind.Glance(stats); idle = stats.Game == null; l = Now_(); look = config.Shape + config.Palette + mood; form = Form.Get(config.Shape); tone = Palette.Get(config.Palette); }
            bool moves = Moves, dressed = look != dress && dress != null; dress = look; if (moves && (first || Motion.Worth(list, l))) { was = first ? new List<Active>() : list; since.Restart(); go = 0; } else if (go >= 1) was = null; if (dressed && moves) blink.Restart(); list = l; still = Free(still);
            Paint(); ShowWindow(Handle, 8); SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); Next();
        }
        // ---- movement: a timer runs only while something moves, and once every few seconds to start a blink
        readonly System.Windows.Forms.Timer move = new System.Windows.Forms.Timer(); readonly System.Diagnostics.Stopwatch since = new System.Diagnostics.Stopwatch(), blink = new System.Diagnostics.Stopwatch(), pressed = new System.Diagnostics.Stopwatch(); readonly Random luck = new Random(); List<Active> list, was; double go = 1, look; Bitmap still; Mood mood; Form form; Palette tone; Rectangle place; string dress; bool idle;
        const int Slide = 260, Lids = 210, Down = 180; static Bitmap Free(Bitmap b) { if (b != null) b.Dispose(); return null; }
        [DllImport("user32")] static extern bool SystemParametersInfo(uint what, uint a, out bool on, uint f);
        static bool Moves { get { bool on; return !SystemParametersInfo(0x1042, 0, out on, 0) || on; } } // "animation effects" in the settings of Windows
        void Next() { bool busy = go < 1 || blink.IsRunning || pressed.IsRunning || Math.Abs(look - (over ? 1 : 0)) > .02; if (busy) { move.Interval = 33; move.Start(); return; } move.Stop(); if (!idle || !plugged || !Moves) return; move.Interval = 4500 + luck.Next(5500); move.Start(); }
        void Frame()
        {
            if (disposed || !visible || list == null) { move.Stop(); return; } if (move.Interval > 100) { if (!Repose.Blinks(Sensors.IdleSeconds(), Eyes.Dark)) { move.Interval = 5000; return; } Power(); if (!plugged) { move.Stop(); return; } blink.Restart(); } bool text = go < 1; if (text) { go = Math.Min(1, since.ElapsedMilliseconds / (double)Slide); if (go >= 1) was = null; still = Free(still); }
            if (blink.ElapsedMilliseconds > Lids) blink.Reset(); if (pressed.ElapsedMilliseconds > Down) pressed.Reset(); double to = over ? 1 : 0; look = Math.Abs(to - look) < .03 || !Moves ? to : look + (to - look) * .4; Paint(); Next();
        }
        void Power() { PowerStatus p = SystemInformation.PowerStatus; battery = (p.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 || p.BatteryLifePercent > 1 ? -1 : (int)Math.Round(p.BatteryLifePercent * 100); plugged = p.PowerLineStatus != PowerLineStatus.Offline; }
        /// The words are drawn once and kept; a blink only draws the mark again.
        void Paint()
        {
            Motion m = new Motion(); m.Was = was; m.Go = go; m.Lid = blink.IsRunning ? Motion.Blink(blink.ElapsedMilliseconds / (double)Lids) : 1; m.Look = look; m.Press = pressed.IsRunning ? Math.Sin(Math.PI * Math.Min(1, pressed.ElapsedMilliseconds / (double)Down)) : 0;
            if (still == null) still = Words(list, tone, place.Width, place.Height, light, over, m); using (Bitmap b = (Bitmap)still.Clone()) { Assistant(b, mood, form, tone, light, m); Put(Handle, b, place); } Draws++;
        }
        internal static bool Bright { get { try { using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return r != null && r.GetValue("SystemUsesLightTheme") is int && (int)r.GetValue("SystemUsesLightTheme") == 1; } catch (System.Security.SecurityException) { return false; } catch (System.IO.IOException) { return false; } } }
        internal static void Put(IntPtr window, Bitmap b, Rectangle at)
        {
            IntPtr d = CreateCompatibleDC(IntPtr.Zero), h = b.GetHbitmap(Color.FromArgb(0)), was = SelectObject(d, h); Pair p = new Pair(at.X, at.Y), s = new Pair(at.Width, at.Height), z = new Pair(0, 0); int blend = 0x01FF0000; // use the transparency of the picture itself
            UpdateLayeredWindow(window, IntPtr.Zero, ref p, ref s, d, ref z, 0, ref blend, 2); SelectObject(d, was); DeleteObject(h); DeleteDC(d);
        }

        static readonly int[] Widths = { 106, 128, 134, 92 }; const int Badge = 36;
        internal static readonly string Face = Has("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI", Strong = Has("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
        static Color Of(uint c) { return Color.FromArgb((int)(0xFF000000 | c)); }
        static bool Has(string name) { using (Font f = new Font(name, 12, GraphicsUnit.Pixel)) return f.Name == name; }
        /// The mark, then one column per thing in force. The chips get a dial: the number is the temperature, the arc is how far it is from
        /// 30 to 100 °C, and the little arrow in the gap says that it went up or down in the last half minute.
        public static Bitmap Draw(List<Active> l, Mood mood, Form form, Palette palette, int w, int h, bool light, bool over, Motion m = null) { m = m ?? new Motion(); Bitmap b = Words(l, palette, w, h, light, over, m); Assistant(b, mood, form, palette, light, m); return b; }
        static void Assistant(Bitmap b, Mood mood, Form form, Palette palette, bool light, Motion m) { float k = b.Height / 48f, size = (float)(28 * k * (1 - .14 * m.Press)), off = (28 * k - size) / 2; using (Graphics g = Graphics.FromImage(b)) { g.PixelOffsetMode = PixelOffsetMode.HighQuality; Mark.Paint(g, 8 * k + off, 10 * k + off, size, mood, form, palette.For(!light), m.Lid, m.Look); } }
        static Bitmap Words(List<Active> l, Palette palette, int w, int h, bool light, bool over, Motion m)
        {
            Skin skin = palette.For(!light); Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); float k = h / 48f; Color text = light ? Color.FromArgb(26, 26, 28) : Color.White, soft = light ? Color.FromArgb(84, 85, 92) : Color.FromArgb(196, 197, 204), warm = Of(skin.Hot), rail = light ? Color.FromArgb(34, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255); double all = Motion.Ease(m.Go);
            using (Graphics g = Graphics.FromImage(b)) using (Font big = new Font(Strong, 12.5f * k, GraphicsUnit.Pixel)) using (Font small = new Font(Face, 11f * k, GraphicsUnit.Pixel)) using (Font dial = new Font(Strong, 11.5f * k, GraphicsUnit.Pixel)) using (StringFormat f = new StringFormat(StringFormat.GenericTypographic)) using (StringFormat mid = new StringFormat(StringFormat.GenericTypographic))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; f.Trimming = StringTrimming.EllipsisCharacter; f.FormatFlags |= StringFormatFlags.NoWrap; mid.Alignment = mid.LineAlignment = StringAlignment.Center; mid.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush hit = new SolidBrush(Color.FromArgb(over ? 26 : 1, light ? Color.Black : Color.White))) using (GraphicsPath p = Round(new RectangleF(0, 4 * k, w, h - 8 * k), 6 * k)) g.FillPath(hit, p); // alpha 1 keeps the whole area clickable
                float x = (10 + Badge) * k; bool enter = m.Was != null && m.Was.Count == 0;
                Action<string, Font, Color, RectangleF, double> say = delegate(string t, Font font, Color c, RectangleF r, double seen) { if (seen <= .02 || string.IsNullOrEmpty(t)) return; using (SolidBrush q = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1, seen)), c))) g.DrawString(t, font, q, r, f); };
                for (int i = 0; i < l.Count && i < Widths.Length; i++)
                {
                    float room = Widths[i] * k; if (x + room > w + 1) break; Active a = l[i], o = m.Was != null && i < m.Was.Count ? m.Was[i] : null; bool chip = a.Id == "cpu" || a.Id == "gpu"; float at = x + (chip ? 39 * k : 0), wide = room - (at - x) - 8 * k; double here = enter ? Motion.Ease(m.Go * 1.6 - i * .15) : all; // on arrival the columns come one after the other
                    if (chip)
                    {
                        double now = a.Degrees, from = enter ? 30 : o != null && o.Degrees > 0 ? o.Degrees : now; if (now > 0) now = from + (now - from) * here; RectangleF r = new RectangleF(x + 1.5f * k, 9.5f * k, 29 * k, 29 * k); Color own = a.Warm ? warm : Of(a.Id == "cpu" ? skin.Cpu : skin.Gpu);
                        using (Pen p = new Pen(rail, 3 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, r, 135, 270); } if (now > 0) using (Pen p = new Pen(own, 3 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, r, 135, (float)Math.Max(1, 270 * Math.Max(0, Math.Min(1, (now - 30) / 70)))); }
                        using (SolidBrush t = new SolidBrush(text)) g.DrawString(now > 0 ? now.ToString("0") : "–", dial, t, new RectangleF(r.X, r.Y + .5f * k, r.Width, r.Height), mid);
                        if (a.Trend != 0 && now > 0) { float cx = r.X + r.Width / 2, cy = r.Bottom - 1.2f * k, u = 2.6f * k * a.Trend; using (SolidBrush t = new SolidBrush(own)) g.FillPolygon(t, new PointF[] { new PointF(cx - 3.4f * k, cy + u / 2), new PointF(cx + 3.4f * k, cy + u / 2), new PointF(cx, cy - u) }); }
                    }
                    foreach (bool first in new bool[] { true, false })
                    {
                        string t = first ? a.Top : a.Below, old = o == null ? null : first ? o.Top : o.Below; Font font = first ? big : small; Color c = first ? text : soft; RectangleF r = new RectangleF(at, (first ? 7 : 24.5f) * k, wide, (first ? 18 : 16) * k); if (t == old || here >= 1) { say(t, font, c, r, 1); continue; }
                        float slip = 5 * k; if (old != null) say(old, font, c, new RectangleF(r.X, r.Y - slip * (float)here, r.Width, r.Height), 1 - here * 2.2); say(t, font, c, new RectangleF(r.X, r.Y + slip * (float)(1 - here), r.Width, r.Height), old == null ? here : (here - .45) / .55);
                    }
                    x += room;
                }
            }
            return b;
        }
        internal static GraphicsPath Round(RectangleF r, float c) { GraphicsPath p = new GraphicsPath(); c *= 2; p.AddArc(r.X, r.Y, c, c, 180, 90); p.AddArc(r.Right - c, r.Y, c, c, 270, 90); p.AddArc(r.Right - c, r.Bottom - c, c, c, 0, 90); p.AddArc(r.X, r.Bottom - c, c, c, 90, 90); p.CloseFigure(); return p; }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // a click must not take the focus from anyone
            if (m.Msg == 0x201 && Moves) { pressed.Restart(); Next(); } else if (m.Msg == 0x202) open(); else if (m.Msg == 0x205 && menu != null) menu(Cursor.Position);
            else if (m.Msg == 0x200 && !over) { over = true; Power(); Track t = new Track(); t.Size = Marshal.SizeOf(typeof(Track)); t.Flags = 2; t.Window = Handle; TrackMouseEvent(ref t); Check(); } else if (m.Msg == 0x2A3) { over = false; Check(); }
            base.WndProc(ref m);
        }
        public void Dispose() { if (disposed) return; disposed = true; move.Dispose(); still = Free(still); UnhookWinEvent(hook); DestroyHandle(); }
    }
}
