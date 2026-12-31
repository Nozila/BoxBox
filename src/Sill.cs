using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// The two windows of the live screen, on a thread of their own that only exists while one of them does.
    sealed class Sill : ISill
    {
        readonly Config config; readonly Wrist wrist; readonly object one = new object(); readonly Held<Plate> held = new Held<Plate>();
        public Sill(Config c, Wrist w) { config = c; wrist = w; }
        /// False when Windows did not let the window appear: then nobody gets in.
        bool Open(Func<Plate> make) { lock (one) return Open_(make); } /* two at once would leave one of them forgotten on the screen */
        bool Open_(Func<Plate> make)
        {
            Plate old; int mine_ = held.Begin(out old); if (old != null) old.Done(); Plate p = null; using (ManualResetEvent up = new ManualResetEvent(false)) { bool gone = false; object turn = new object(); Thread t = new Thread(delegate() { try { using (Pixels.Real()) /* real pixels, so that it has the right place and size on a monitor of any scale */ { Plate mine = make(); mine.Shown += delegate { p = mine; bool late; lock (turn) { late = gone; if (!gone) up.Set(); } if (late) mine.Done(); /* nobody waits for it any more, and nobody else knows of it: it would stay on the screen */ }; Application.Run(mine); } } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } catch (ExternalException) { } catch (ArgumentException) { } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); bool ok = up.WaitOne(5000); lock (turn) gone = true; if (!ok) { if (p != null) p.Done(); return false; } } if (held.Keep(mine_, p)) return true; p.Done(); return false; /* it was sent away while it was coming in: a refusal in its first moment, or the phone giving up */
        }
        public bool Ask(string title, string who, string text, int seconds, Action<bool> answer) { return Open(delegate { return new Question(config, title, who, text, seconds, answer); }); }
        public bool Tell(string text, Action stop) { return Open(delegate { return new Notice(config, text, stop, null, null); }); }
        public bool Show(string who, Action stop, Action taken) { return Open(delegate { return new Notice(config, who + Lang.T(" está vendo e usando esta tela"), stop, taken, delegate { return wrist.Last; }); }); }
        public void Hide() { Plate p = held.Drop(); if (p != null) p.Done(); }
        T On<T>(Func<T> f, T no) { Plate p = held.Now; if (p == null) return no; try { return (T)p.Invoke(f); } catch (InvalidOperationException) { return no; } catch (ExternalException) { return no; } }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
        /// Only text. What a password manager marked as not to be read stays there.
        public string Read() { return On<string>(delegate { IDataObject d = Clipboard.GetDataObject(); if (d == null || d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return null; string s = d.GetData(DataFormats.UnicodeText) as string; return s == null ? null : s.Length > 20000 ? s.Substring(0, 20000) : s; }, null); }
        public bool Write(string text) { return On<bool>(delegate { if (text == "") return false; Clipboard.SetText(text, TextDataFormat.UnicodeText); return true; }, false); }
        public void Dispose() { Hide(); }
        [StructLayout(LayoutKind.Sequential)] struct Source { public int Device, Origin; } [DllImport("user32")] static extern bool GetCurrentInputMessageSource(out Source s);
        /// Who made the click or the key being handled now: 1 a real device, 2 a program, 0 Windows does not say.
        static int Origin() { Source s; try { return GetCurrentInputMessageSource(out s) ? s.Origin : 0; } catch (EntryPointNotFoundException) { return 0; } }
        /// For the switches of the settings: the agent, which can be asked from the phone, must not open this door for the phone.
        internal static bool Hand() { return Hand(Origin(), Reach.Busy); } internal static bool Hand(int origin, bool agent) { return origin == 1 || origin == 0 && !agent; }

        /// The one window that is on the screen. Whoever sends it away may come before it is there: that counts too, and the window that arrives after it does not stay.
        internal sealed class Held<T> where T : class
        {
            readonly object gate = new object(); T now; int turn;
            internal int Begin(out T old) { lock (gate) { old = now; now = null; return ++turn; } } internal bool Keep(int mine, T p) { lock (gate) { if (turn != mine) return false; now = p; return true; } }
            internal T Drop() { lock (gate) { T p = now; now = null; turn++; return p; } } internal T Now { get { lock (gate) return now; } }
        }
        /// For the tests, on a borrowed computer: a window told to leave before it exists. True when it leaves by itself.
        internal static bool Early(Config c, int ms) { Thread t = new Thread(delegate() { using (Plate p = new Notice(c, "Box Box", delegate { }, null, null)) { p.Done(); Application.Run(p); } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); return t.Join(ms); }

        /// A small window over everything that never takes the keyboard, so that a key pressed in another program answers nothing here.
        abstract class Plate : System.Windows.Forms.Form
        {
            [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint how);
            [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct At { public int X, Y; } [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Box b); [DllImport("user32")] static extern bool IsIconic(IntPtr h); [DllImport("user32")] static extern bool GetCursorPos(out At p); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder b, int n);
            protected readonly Skin K; protected float Z; protected string Home; /* the monitor it is on */ bool laid; volatile bool leaving; protected readonly System.Windows.Forms.Timer Clock_ = new System.Windows.Forms.Timer(); protected int Beats;
            protected Plate(Config c) { K = Palette.Get(c.Palette).Dark; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; AutoScaleMode = AutoScaleMode.None; BackColor = Ink(K.Card); ForeColor = Color.White; Text = "Box Box"; DoubleBuffered = true; Clock_.Interval = 100; Clock_.Tick += delegate { Beats++; if (Beats % 10 == 0) Over(); Beat(); }; }
            /// The window in front, in real pixels. Empty when it is the desktop, the taskbar or nothing.
            static Rectangle Front_() { IntPtr h = GetForegroundWindow(); Box b; if (h == IntPtr.Zero || IsIconic(h) || !GetWindowRect(h, out b)) return Rectangle.Empty; System.Text.StringBuilder name = new System.Text.StringBuilder(64); GetClassName(h, name, 64); string n = name.ToString(); return n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "Shell_SecondaryTrayWnd" ? Rectangle.Empty : Rectangle.FromLTRB(b.L, b.T, Math.Max(b.L, b.R), Math.Max(b.T, b.B)); }
            protected static Point? Mouse_() { At p; return GetCursorPos(out p) ? new Point(p.X, p.Y) : (Point?)null; }
            /// Goes to a monitor, in its scale. null: to where the person is. The one it asks for may be gone, and then it is the same as null.
            protected void Settle(string id)
            {
                Wall[] all = Walls.Ask(); int i = id == null ? -1 : Array.FindIndex(all, delegate(Wall w) { return w.Id == id; }); if (i < 0) i = Span.Person(all, Front_(), Mouse_()); Rectangle work = i < 0 ? Screen.PrimaryScreen.WorkingArea : all[i].Work; Home = i < 0 ? null : all[i].Id; Z = (float)Pixels.Scale(work.X + work.Width / 2, work.Y + work.Height / 2);
                SuspendLayout(); foreach (Control c in new System.Collections.ArrayList(Controls)) c.Dispose(); Font was = laid ? Font : null; Font = new Font("Segoe UI", 15 * Z, FontStyle.Regular, GraphicsUnit.Pixel); if (was != null) was.Dispose(); laid = true; Lay(work); ResumeLayout(); Invalidate();
            }
            /// What is in it, made for the scale of now, and its size and place.
            protected abstract void Lay(Rectangle work);
            protected override void WndProc(ref Message m) { base.WndProc(ref m); if (m.Msg == 0x7E && laid && !leaving) Settle(Home); /* a monitor came, left or changed */ }
            protected static Color Ink(uint c) { return Color.FromArgb(unchecked((int)(0xFF000000 | c))); } protected int S(int n) { return (int)Math.Round(n * Z); }
            protected override bool ShowWithoutActivation { get { return true; } } protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8000000 | 0x80 | 8; return p; } }
            void Over() { SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); } protected virtual void Beat() { } protected abstract void Closed_();
            protected override void OnShown(EventArgs e) { base.OnShown(e); if (leaving) { Close(); return; } Over(); Clock_.Start(); }
            /// From any thread.
            public void Done() { leaving = true; try { BeginInvoke(new Action(Close)); } catch (InvalidOperationException) { /* it is not there yet, and leaves as soon as it is, or it has already gone */ } }
            protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); Clock_.Dispose(); if (!leaving) Closed_(); }
            /// A click made by a program, ours or another one, does not open the door: only a real mouse, keyboard or finger.
            protected static bool Real() { return Origin() == 1; }
            protected void Round(int r) { using (GraphicsPath p = new GraphicsPath()) { int d = 2 * r; p.AddArc(0, 0, d, d, 180, 90); p.AddArc(Width - d, 0, d, d, 270, 90); p.AddArc(Width - d, Height - d, d, d, 0, 90); p.AddArc(0, Height - d, d, d, 90, 90); p.CloseFigure(); Region = new Region(p); } }
            protected Button Push(string text, bool main, Rectangle where, Action does) { Button b = new Button(); b.Text = text; b.UseMnemonic = false; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = main ? Ink(K.Accent) : Color.FromArgb(58, 61, 69); b.ForeColor = main ? Color.FromArgb(23, 24, 27) : Color.White; b.Font = new Font(Font, FontStyle.Bold); b.Bounds = where; b.Click += delegate { does(); }; Controls.Add(b); return b; }
            protected Label Say(string text, float size, bool bold, Rectangle where) { Label l = new Label(); l.Text = text; l.UseMnemonic = false; l.Font = new Font("Segoe UI", size * Z, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); l.Bounds = where; l.AutoEllipsis = true; l.BackColor = Color.Transparent; l.TextAlign = ContentAlignment.MiddleLeft; Controls.Add(l); return l; }
        }

        sealed class Question : Plate
        {
            readonly Action<bool> answer; Button yes; Label left; readonly int seconds; readonly string title, who, text; bool said;
            public Question(Config c, string title, string who, string text, int seconds, Action<bool> answer) : base(c)
            {
                this.answer = answer; this.seconds = seconds; this.title = title; this.who = who; this.text = text; Settle(null);
            }
            protected override void Lay(Rectangle work)
            {
                ClientSize = new Size(S(420), S(196)); Location = Span.Corner(work, Size, S(20)); Say(title, 20, true, new Rectangle(S(22), S(18), S(376), S(30))); Say(who, 16, true, new Rectangle(S(22), S(52), S(376), S(24))); Say(text, 14, false, new Rectangle(S(22), S(78), S(376), S(44)));
                yes = Push(Lang.T("Permitir"), true, new Rectangle(S(22), S(136), S(130), S(42)), delegate { if (Real()) Said(true); }); yes.Enabled = Beats >= 10; Push(Lang.T("Recusar"), false, new Rectangle(S(162), S(136), S(130), S(42)), delegate { Said(false); }); left = Say("", 14, false, new Rectangle(S(306), S(136), S(92), S(42))); Round(S(18));
            }
            /// The yes only wakes after a second, so that a click already on its way to another window does not fall on it.
            protected override void Beat() { if (Beats == 10) yes.Enabled = true; if (Beats % 10 == 1) left.Text = Math.Max(0, seconds - Beats / 10) + " s"; if (Beats > seconds * 10) Said(false); }
            void Said(bool v) { if (said) return; said = true; answer(v); } protected override void Closed_() { Said(false); }
        }

        sealed class Notice : Plate
        {
            [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; } [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header); [StructLayout(LayoutKind.Sequential)] struct Last { public int Size, Time; } [DllImport("user32")] static extern bool GetLastInputInfo(ref Last l);
            readonly Action stop, taken; readonly string text; readonly Heel heel = new Heel(); long looked = -9999; readonly Func<int> ours; readonly byte[] raw = new byte[256]; int moved, mouse, since; readonly System.Diagnostics.Stopwatch first = new System.Diagnostics.Stopwatch(), life = System.Diagnostics.Stopwatch.StartNew();
            public Notice(Config c, string text, Action stop, Action taken, Func<int> ours) : base(c)
            {
                this.stop = stop; this.taken = taken; this.ours = ours; since = mouse = Environment.TickCount; this.text = text; Settle(null);
            }
            protected override void Lay(Rectangle work)
            {
                int wide; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) using (Font f = new Font("Segoe UI", 15 * Z, FontStyle.Bold, GraphicsUnit.Pixel)) wide = Math.Max(S(60), Math.Min(Math.Min(S(520), work.Width - S(168)), (int)g.MeasureString(text, f).Width + S(12))); ClientSize = new Size(S(44) + wide + S(104), S(48)); Location = Span.Top(work, Size, S(taken == null ? 64 : 8)); Say(text, 15, true, new Rectangle(S(44), 0, wide, S(48))); Push(Lang.T("Parar"), true, new Rectangle(Width - S(96), S(7), S(84), S(34)), stop); Round(S(16));
            }
            /// The real mouse moved, so where it is, is where the person is. What the phone moves never brings it here: a notice that the phone could send to a monitor nobody looks at would be no notice.
            void Follow() { long now = life.ElapsedMilliseconds; if (now - looked < 200) return; looked = now; Point? p = Mouse_(); Wall[] all = Walls.Ask(); int i = p.HasValue ? Span.On(Span.Areas(all), p.Value) : -1; string there = i < 0 ? null : all[i].Id; if (heel.Step(Home, there, now)) Settle(there); }
            protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (Brush b = new SolidBrush(Ink(K.Accent))) e.Graphics.FillEllipse(b, S(18), S(18), S(12), S(12)); }
            /// The real mouse is heard in the background. For the keyboard only the time of the last input is asked, never which key: other parts of the program already listen to it, and Windows accepts one listener for each kind.
            void Listen(bool on) { Device d = new Device(); d.Page = 1; d.Usage = 2; d.Flags = on ? 0x100u : 1u; d.Target = on ? Handle : IntPtr.Zero; RegisterRawInputDevices(new Device[] { d }, 1, (uint)Marshal.SizeOf(typeof(Device))); }
            protected override void OnShown(EventArgs e) { base.OnShown(e); if (taken != null) Listen(true); } protected override void OnFormClosed(FormClosedEventArgs e) { if (taken != null) Listen(false); base.OnFormClosed(e); } protected override void Closed_() { stop(); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0xFF) { uint size = (uint)raw.Length; if (GetRawInputData(m.LParam, 0x10000003, raw, ref size, 24) != uint.MaxValue && size >= 48 && !Takeover.Ours(raw)) { mouse = Environment.TickCount; if (Takeover.Real(raw, ref moved, first, life.ElapsedMilliseconds)) { taken(); Follow(); } } Array.Clear(raw, 0, raw.Length); } base.WndProc(ref m);
            }
            protected override void Beat() { if (taken == null) return; Last l = new Last(); l.Size = 8; if (!GetLastInputInfo(ref l) || unchecked(Environment.TickCount - l.Time) < 40) return; if (Typed(l.Time, ours(), mouse, since)) taken(); since = l.Time; }
        }
        /// Something real happened that was neither the phone nor the mouse, which has its own way of being heard: a key, a finger or a pen.
        internal static bool Typed(int last, int ours, int mouse, int since) { return unchecked(last - since) > 0 && Math.Abs(unchecked(last - ours)) > 60 && Math.Abs(unchecked(last - mouse)) > 60; }
    }
}
