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
        public string Id, Value, Note; public bool Warm;
        static readonly CultureInfo Br = new CultureInfo("pt-BR"); public static readonly string[] Modes = { "Silencioso", "Economia", "Desempenho", "Entretenimento" };
        static Active Make(string id, string value, string note, bool warm) { Active a = new Active(); a.Id = id; a.Value = value; a.Note = note; a.Warm = warm; return a; }
        /// Only what was really applied: limits come from the helper that set them, never from what was asked.
        public static List<Active> List(Config c, Stats s)
        {
            List<Active> l = new List<Active>(); bool game = s.Game != null; l.Add(Make("power", s.Mode >= 0 && s.Mode < 4 ? Modes[s.Mode] : "Energia", game ? s.Name : c.Steady ? "Modo estabilidade" : "Sem jogo", false));
            string cpu = s.Thermo == "holding" && s.ClockLimit > 0 ? "até " + (s.ClockLimit / 1000.0).ToString("0.00", Br) + " GHz" : s.Thermo == "ready" || s.Thermo == "holding" ? "teto " + c.Ceiling + "°" : s.Thermo == "ts" ? "ThrottleStop" : s.Thermo == "battery" ? "na bateria" : "sem teto"; l.Add(Make("cpu", s.CpuTemp > 0 ? s.CpuTemp.ToString("0") + "°" : "–", "CPU " + cpu, s.CpuTemp >= c.Ceiling - 2));
            string gpu = s.Cap > 0 ? "até " + s.Cap + " MHz" : s.Offset > 0 ? "+" + s.Offset + " MHz" : "original"; l.Add(Make("gpu", s.GpuTemp > 0 ? s.GpuTemp.ToString("0") + "°" : "Repouso", "Placa " + gpu, s.Near || s.GpuHot));
            l.Add(Make("fans", s.Fans == 1 ? "Máximo" : "Automático", "Ventoinhas", false)); l.Add(Make("battery", s.Charge < 0 ? "–" : s.Charge == 0 ? "100%" : s.Charge + "%", "Carga máxima", false)); return l;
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
        public bool Visible { get { return visible; } }

        public Strip(Action onOpen, ContextMenuStrip onRight, Action<bool> onShowing)
        {
            ui = SynchronizationContext.Current; open = onOpen; menu = onRight; showing = onShowing;
            CreateParams p = new CreateParams(); p.Caption = "Cerne na barra de tarefas"; p.Style = unchecked((int)0x80000000); p.ExStyle = 0x80000 | 0x80 | 0x8000000 | 0x8; CreateHandle(p); // layered, no taskbar button, never takes the focus, on top
            watch = delegate { Check(); }; hook = SetWinEventHook(3, 3, IntPtr.Zero, watch, 0, 0, 0); // another window came to the front
        }
        /// Called by the monitor after each reading, on its own thread. Costs a few microseconds when nothing changed.
        public void Tick(Config c, Stats s) { lock (gate) { config = c; stats = s; } wanted = c.Strip; string key; Rectangle at; bool on = Find(out at); key = on ? Key(at) : null; if (key != shown || on && Below()) ui.Post(delegate { Check(); }, null); }
        string Key(Rectangle at) { StringBuilder b = new StringBuilder(); b.Append(at).Append(over).Append(light); lock (gate) if (stats != null) foreach (Active a in Active.List(config, stats)) b.Append('|').Append(a.Value).Append('/').Append(a.Note).Append(a.Warm); return b.ToString(); }

        /// The free part of the taskbar: left of the centered icons or, when the icons are on the left, before the clock.
        bool Find(out Rectangle at)
        {
            at = Rectangle.Empty; if (!wanted) return false; IntPtr bar = FindWindow("Shell_TrayWnd", null); Box b, n; if (bar == IntPtr.Zero || !IsWindowVisible(bar) || !GetWindowRect(bar, out b)) return false; Rectangle screen = Screen.PrimaryScreen.Bounds;
            if (b.R - b.L < b.B - b.T || b.T > screen.Bottom - 20 || Covered(screen)) return false; // vertical, hidden by auto-hide, or behind a full screen program
            double k = GetDpiForWindow(bar) / 96.0; int left = (int)(12 * k), end = b.R, first = b.R, last = b.L; IntPtr start = FindWindowEx(bar, IntPtr.Zero, "Start", null), tray = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null), tasks = FindWindowEx(bar, IntPtr.Zero, "ReBarWindow32", null);
            if (start != IntPtr.Zero && GetWindowRect(start, out n) && n.R > n.L) first = n.L; if (tasks != IntPtr.Zero && GetWindowRect(tasks, out n) && n.R > n.L) last = n.R; if (tray != IntPtr.Zero && GetWindowRect(tray, out n) && n.R > n.L) end = n.L;
            int need = (int)(Wide * k), room = first - left - (int)(12 * k); if (Widgets) room = 0; if (room >= Least * k) at = Rectangle.FromLTRB(b.L + left, b.T, b.L + left + Math.Min(need, room), b.B); else { room = end - last - (int)(16 * k); if (room < Least * k) return false; int w = Math.Min(need, room); at = Rectangle.FromLTRB(end - w - (int)(8 * k), b.T, end - (int)(8 * k), b.B); } return true;
        }
        const int Wide = 436, Least = 212; bool widgets; bool Widgets { get { Theme(); return widgets; } }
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
            string key = Key(at); if (key != shown) { shown = key; List<Active> l; lock (gate) l = Active.List(config, stats); using (Bitmap b = Draw(l, at.Width, at.Height, light, over)) Put(b, at); Draws++; ShowWindow(Handle, 8); SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); } else if (Below()) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }
        void Put(Bitmap b, Rectangle at)
        {
            IntPtr d = CreateCompatibleDC(IntPtr.Zero), h = b.GetHbitmap(Color.FromArgb(0)), was = SelectObject(d, h); Pair p = new Pair(at.X, at.Y), s = new Pair(at.Width, at.Height), z = new Pair(0, 0); int blend = 0x01FF0000; // use the transparency of the picture itself
            UpdateLayeredWindow(Handle, IntPtr.Zero, ref p, ref s, d, ref z, 0, ref blend, 2); SelectObject(d, was); DeleteObject(h); DeleteDC(d);
        }

        static readonly int[] Widths = { 112, 104, 118, 92 };
        public static Bitmap Draw(List<Active> l, int w, int h, bool light, bool over)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); float k = h / 48f; Color text = light ? Color.FromArgb(26, 26, 28) : Color.White, soft = light ? Color.FromArgb(88, 89, 96) : Color.FromArgb(190, 191, 198), warm = light ? Color.FromArgb(168, 74, 0) : Color.FromArgb(255, 186, 84);
            using (Graphics g = Graphics.FromImage(b)) using (Font big = new Font("Segoe UI Semibold", 13.5f * k, GraphicsUnit.Pixel)) using (Font small = new Font("Segoe UI", 11f * k, GraphicsUnit.Pixel)) using (StringFormat f = new StringFormat(StringFormat.GenericTypographic))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; f.Trimming = StringTrimming.EllipsisCharacter; f.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush hit = new SolidBrush(Color.FromArgb(over ? 24 : 1, light ? Color.Black : Color.White))) using (GraphicsPath p = Round(new RectangleF(0, 4 * k, w, h - 8 * k), 5 * k)) g.FillPath(hit, p); // alpha 1 keeps the whole area clickable
                float x = 10 * k; for (int i = 0; i < l.Count && i < Widths.Length; i++)
                {
                    float room = Widths[i] * k; if (x + room > w + 1) break; Active a = l[i]; bool bar = a.Id == "cpu" || a.Id == "gpu"; float at = x + (bar ? 9 * k : 0);
                    if (bar) using (SolidBrush c = new SolidBrush(a.Id == "cpu" ? Color.FromArgb(255, 138, 43) : light ? Color.FromArgb(0, 120, 212) : Color.FromArgb(84, 184, 255))) using (GraphicsPath p = Round(new RectangleF(x, 11 * k, 3 * k, 26 * k), 1.5f * k)) g.FillPath(c, p);
                    using (SolidBrush t = new SolidBrush(a.Warm ? warm : text)) g.DrawString(a.Value, big, t, new RectangleF(at, 6.5f * k, room - 12 * k, 18 * k), f); using (SolidBrush t = new SolidBrush(soft)) g.DrawString(a.Note, small, t, new RectangleF(at, 24 * k, room - 12 * k, 16 * k), f); x += room;
                }
            }
            return b;
        }
        static GraphicsPath Round(RectangleF r, float c) { GraphicsPath p = new GraphicsPath(); c *= 2; p.AddArc(r.X, r.Y, c, c, 180, 90); p.AddArc(r.Right - c, r.Y, c, c, 270, 90); p.AddArc(r.Right - c, r.Bottom - c, c, c, 0, 90); p.AddArc(r.X, r.Bottom - c, c, c, 90, 90); p.CloseFigure(); return p; }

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
