using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BoxBox
{
    /// What the person can do about a notice with one click. Go: "page:x" of the window, "open:x" of Windows, "folder:downloads", "chore:on|now:id", "pact:time:what", "ring:when:what", "say:a request the person had already made".
    public sealed class Help { public string Name, Go; public Help(string name, string go) { Name = name; Go = go; } }

    /// The small card by the clock with the face of the reason, one sentence and one useful button. It never takes the keyboard, goes away by itself, and is not used over a game, a film or a meeting.
    sealed class Knock : NativeWindow, IDisposable
    {
        [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f); [DllImport("user32")] static extern bool TrackMouseEvent(ref Track t); [StructLayout(LayoutKind.Sequential)] struct Track { public int Size, Flags; public IntPtr Window; public int Hover; }
        const int Wide = 372, Pad = 18, Row = 34; readonly Timer life = new Timer(); string text; Mood mood; Help help; Action<bool?> done; Rectangle yes, no; int hot; bool light, inside; float k = 1; Point at; public bool Shown { get; private set; }
        public Knock() { life.Tick += delegate { if (inside) return; End(null); }; }

        /// The useful button of each kind of reason. null: there is nothing to do but know.
        internal static Help Of(Nudge n)
        {
            if (n.Help != null) return n.Help; switch (Senses.Kind(n.Key))
            {
                case "queda": return new Help(Lang.T("Ver o motivo"), "page:memory"); case "partida": return new Help(Lang.T("Ver a partida"), "page:games"); case "bateria": return new Help(Lang.T("Economizar bateria"), "open:ms-settings:batterysaver"); case "parado": case "aberta": return new Help(Lang.T("Responder"), "page:talk"); case "download": return new Help(Lang.T("Abrir a pasta"), "folder:downloads"); case "disco": return new Help(Lang.T("Ver o que ocupa"), "open:ms-settings:storagesense");
                case "defeito": case "prova": return new Help(Lang.T("Ver o diagnóstico"), "page:memory"); case "memoria": case "fundo": return new Help(Lang.T("Ver os programas"), "open:taskmgr.exe"); case "reinicio": return new Help(Lang.T("Ver no Windows"), "open:ms-settings:windowsupdate"); case "tarefa": case "perdida": return new Help(Lang.T("Ver a tarefa"), "page:tasks"); default: return null;
            }
        }
        /// Does the part that is only about what is written down. What is said after, or null when there is nothing to say; open: what is left for whoever has the window.
        internal static string Do(string go, Diary d, DateTime now, out string open)
        {
            open = null; string[] p = (go ?? "").Split(new char[] { ':' }, 2); if (p.Length < 2) return null; if (p[0] == "chore")
            {
                string[] w = p[1].Split(':'); Chore c = d.Chores.Find(delegate(Chore x) { return x.Id == w[w.Length - 1]; }); if (c == null) return Lang.T("Não tenho mais essa tarefa."); d.Dirty = true; if (w[0] == "now") { c.Soon(now); return Lang.T("Certo, faço agora: ") + Talk.Lower(c.Text) + "."; } c.Turn(true, now); return Lang.T("Liguei de novo, ") + c.When + ".";
            }
            if (p[0] == "pact") { Pact x = d.Pacts.Find(delegate(Pact y) { return (y.Time + ":" + y.What) == p[1]; }); if (x == null || x.Done) return Lang.T("Já estava feito."); x.Done = true; d.Dirty = true; return Lang.T("Anotei: feito."); }
            if (p[0] == "ring") { DateTime t = p[1].Length < 20 ? DateTime.MinValue : Store.Time(p[1].Substring(0, 19)); if (t <= now) return Lang.T("Já começou."); string what = p[1].Substring(20); if (!d.Alarms.Exists(delegate(Alarm y) { return y.At == Store.Stamp(t) && y.Text == what; })) { Alarm a = d.Ring("reminder", what, t); a.Made = Store.Stamp(now); } return Lang.T("Lembro você às ") + Clock.Hour(t) + "."; }
            open = go; return null;
        }

        /// then: true when they took the help, false when they said not now, null when they let it pass.
        public void Show(string sentence, Help what, bool bright, Action<bool?> then, Mood why = Mood.Calm)
        {
            if (Shown) End(null); if (Handle == IntPtr.Zero) { CreateParams p = new CreateParams(); p.Caption = Lang.T("Aviso do Box Box"); p.Style = unchecked((int)0x80000000); p.ExStyle = 0x80000 | 0x8000000 | 0x80 | 8; CreateHandle(p); } // a layer, never in front of the keyboard, out of the list of windows, above the others
            text = sentence; mood = why; help = what; light = bright; done = then; hot = 0; inside = false; Screen s = Screen.PrimaryScreen; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f; Paint(s.WorkingArea); Shown = true; ShowWindow(Handle, 8); SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); life.Interval = Math.Min(30000, 9000 + sentence.Length * 70); life.Stop(); life.Start(); // long enough to be read twice
        }
        void Paint(Rectangle area) { using (Bitmap b = Draw(text, help == null ? null : help.Name, light, k, hot, out yes, out no, mood)) { int gap = (int)(14 * k); at = new Point(area.Right - gap - b.Width, area.Bottom - gap - b.Height); Strip.Put(Handle, b, new Rectangle(at.X, at.Y, b.Width, b.Height)); } }
        public void Hide() { End(null); }
        void End(bool? how) { if (!Shown) return; Shown = false; life.Stop(); ShowWindow(Handle, 0); Action<bool?> f = done; done = null; if (f != null) f(how); }

        /// yes and no: where each button is, in the picture. hot: 1 the mouse is on the first, 2 on the second.
        internal static Bitmap Draw(string text, string button, bool light, float k, int hot, out Rectangle yes, out Rectangle no, Mood mood = Mood.Calm)
        {
            Color back = light ? Color.FromArgb(250, 250, 250) : Color.FromArgb(32, 33, 35), ink = light ? Color.FromArgb(24, 24, 26) : Color.FromArgb(244, 244, 245), soft = light ? Color.FromArgb(88, 89, 94) : Color.FromArgb(176, 178, 184), edge = light ? Color.FromArgb(38, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255);
            using (Font head = new Font(Strip.Strong, 12.5f, GraphicsUnit.Pixel)) using (Font body = new Font(Strip.Face, 14.5f, GraphicsUnit.Pixel)) using (Font press = new Font(Strip.Strong, 13.5f, GraphicsUnit.Pixel)) using (StringFormat f = new StringFormat()) using (StringFormat mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                f.Trimming = StringTrimming.EllipsisWord; float room = Wide - 2 * Pad, tall, a, b_; string later = button == null ? Lang.T("Entendi") : Lang.T("Agora não"); using (Bitmap one = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(one)) { tall = Math.Min(118, (float)Math.Ceiling(g.MeasureString(text, body, new SizeF(room, 400), f).Height)); a = button == null ? 0 : (float)Math.Ceiling(g.MeasureString(button, press).Width) + 28; b_ = (float)Math.Ceiling(g.MeasureString(later, press).Width) + 28; }
                float high = Pad + 18 + 6 + tall + 14 + Row + Pad - 2; Bitmap map = new Bitmap((int)Math.Ceiling(Wide * k), (int)Math.Ceiling(high * k), PixelFormat.Format32bppPArgb); RectangleF y = new RectangleF(Pad, high - Pad - Row + 2, a, Row), n = new RectangleF(Pad + (a > 0 ? a + 8 : 0), y.Y, b_, Row); using (Graphics g = Graphics.FromImage(map))
                {
                    g.ScaleTransform(k, k); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; using (GraphicsPath p = Strip.Round(new RectangleF(.5f, .5f, Wide - 1, high - 1), 16)) { using (SolidBrush w = new SolidBrush(back)) g.FillPath(w, p); using (Pen w = new Pen(edge)) g.DrawPath(w, p); }
                    using (SolidBrush w = new SolidBrush(soft)) g.DrawString("Box Box", head, w, Pad + 28, Pad); g.ResetTransform(); /* the small eyes are made of whole pixels of the screen */ Mark.Paint(g, (float)Math.Round((Pad - 1) * k), (float)Math.Round((Pad - 5) * k), (float)Math.Round(24 * k), mood, Form.All[0], Palette.All[0].For(!light)); g.ScaleTransform(k, k); using (SolidBrush w = new SolidBrush(ink)) g.DrawString(text, body, w, new RectangleF(Pad - 2, Pad + 24, room + 4, tall + 2), f);
                    if (a > 0) { Color full = light ? Color.FromArgb(24, 24, 26) : Color.FromArgb(244, 244, 245); if (hot == 1) full = light ? Color.FromArgb(58, 58, 62) : Color.FromArgb(214, 214, 218); using (GraphicsPath p = Strip.Round(y, 10)) using (SolidBrush w = new SolidBrush(full)) g.FillPath(w, p); using (SolidBrush w = new SolidBrush(back)) g.DrawString(button, press, w, y, mid); }
                    using (GraphicsPath p = Strip.Round(n, 10)) using (SolidBrush w = new SolidBrush(light ? Color.FromArgb(hot == 2 ? 34 : 16, 0, 0, 0) : Color.FromArgb(hot == 2 ? 46 : 24, 255, 255, 255))) g.FillPath(w, p); using (SolidBrush w = new SolidBrush(ink)) g.DrawString(later, press, w, n, mid);
                }
                yes = Rectangle.Round(new RectangleF(y.X * k, y.Y * k, y.Width * k, y.Height * k)); no = Rectangle.Round(new RectangleF(n.X * k, n.Y * k, n.Width * k, n.Height * k)); return map;
            }
        }
        int Hit(IntPtr l) { int v = unchecked((int)l.ToInt64()); Point p = new Point((short)(v & 0xFFFF), (short)(v >> 16)); return yes.Width > 0 && yes.Contains(p) ? 1 : no.Contains(p) ? 2 : 0; }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } if (m.Msg == 0x84) { m.Result = new IntPtr(1); return; }
            if (m.Msg == 0x200) { if (!inside) { inside = true; Track t = new Track(); t.Size = Marshal.SizeOf(typeof(Track)); t.Flags = 2; t.Window = Handle; TrackMouseEvent(ref t); } int h = Hit(m.LParam); if (h != hot && Shown) { hot = h; Paint(Screen.PrimaryScreen.WorkingArea); } }
            if (m.Msg == 0x2A3) { inside = false; if (hot != 0 && Shown) { hot = 0; Paint(Screen.PrimaryScreen.WorkingArea); } }
            if (m.Msg == 0x202 && Shown) { int h = Hit(m.LParam); if (h == 1) End(true); else if (h == 2) End(false); return; }
            base.WndProc(ref m);
        }
        public void Dispose() { life.Dispose(); if (Handle != IntPtr.Zero) DestroyHandle(); }
    }
}
