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
        readonly Config config; readonly Wrist wrist; readonly object gate = new object(), one = new object(); Plate now;
        public Sill(Config c, Wrist w) { config = c; wrist = w; }
        /// False when Windows did not let the window appear: then nobody gets in.
        bool Open(Func<Plate> make) { lock (one) return Open_(make); } /* two at once would leave one of them forgotten on the screen */
        bool Open_(Func<Plate> make)
        {
            Hide(); Plate p = null; using (ManualResetEvent up = new ManualResetEvent(false)) { bool gone = false; object turn = new object(); Thread t = new Thread(delegate() { try { Plate mine = make(); mine.Shown += delegate { p = mine; lock (turn) if (!gone) up.Set(); }; Application.Run(mine); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } catch (ExternalException) { } catch (ArgumentException) { } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); bool ok = up.WaitOne(5000); lock (turn) gone = true; if (!ok) { if (p != null) p.Done(); return false; } } lock (gate) now = p; return true;
        }
        public bool Ask(string title, string who, string text, int seconds, Action<bool> answer) { return Open(delegate { return new Question(config, title, who, text, seconds, answer); }); }
        public bool Tell(string text, Action stop) { return Open(delegate { return new Notice(config, text, stop, null, null); }); }
        public bool Show(string who, Action stop, Action taken) { return Open(delegate { return new Notice(config, who + Lang.T(" está vendo e usando esta tela"), stop, taken, delegate { return wrist.Last; }); }); }
        public void Hide() { Plate p; lock (gate) { p = now; now = null; } if (p != null) p.Done(); }
        T On<T>(Func<T> f, T no) { Plate p; lock (gate) p = now; if (p == null) return no; try { return (T)p.Invoke(f); } catch (InvalidOperationException) { return no; } catch (ExternalException) { return no; } }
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

        /// A small window over everything that never takes the keyboard, so that a key pressed in another program answers nothing here.
        abstract class Plate : System.Windows.Forms.Form
        {
            [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint how);
            protected readonly Skin K; protected readonly float Z; bool leaving; protected readonly System.Windows.Forms.Timer Clock_ = new System.Windows.Forms.Timer(); protected int Beats;
            protected Plate(Config c) { K = Palette.Get(c.Palette).Dark; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Z = g.DpiX / 96f; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; AutoScaleMode = AutoScaleMode.None; BackColor = Ink(K.Card); ForeColor = Color.White; Font = new Font("Segoe UI", 15 * Z, FontStyle.Regular, GraphicsUnit.Pixel); Text = "Box Box"; DoubleBuffered = true; Clock_.Interval = 100; Clock_.Tick += delegate { Beats++; if (Beats % 10 == 0) Over(); Beat(); }; }
            protected static Color Ink(uint c) { return Color.FromArgb(unchecked((int)(0xFF000000 | c))); } protected int S(int n) { return (int)Math.Round(n * Z); }
            protected override bool ShowWithoutActivation { get { return true; } } protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8000000 | 0x80 | 8; return p; } }
            void Over() { SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); } protected virtual void Beat() { } protected abstract void Closed_();
            protected override void OnShown(EventArgs e) { base.OnShown(e); Over(); Clock_.Start(); }
            /// From any thread.
            public void Done() { try { BeginInvoke(new Action(delegate { leaving = true; Close(); })); } catch (InvalidOperationException) { } }
            protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); Clock_.Dispose(); if (!leaving) Closed_(); }
            /// A click made by a program, ours or another one, does not open the door: only a real mouse, keyboard or finger.
            protected static bool Real() { return Origin() == 1; }
            protected void Round(int r) { using (GraphicsPath p = new GraphicsPath()) { int d = 2 * r; p.AddArc(0, 0, d, d, 180, 90); p.AddArc(Width - d, 0, d, d, 270, 90); p.AddArc(Width - d, Height - d, d, d, 0, 90); p.AddArc(0, Height - d, d, d, 90, 90); p.CloseFigure(); Region = new Region(p); } }
            protected Button Push(string text, bool main, Rectangle where, Action does) { Button b = new Button(); b.Text = text; b.UseMnemonic = false; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = main ? Ink(K.Accent) : Color.FromArgb(58, 61, 69); b.ForeColor = main ? Color.FromArgb(23, 24, 27) : Color.White; b.Font = new Font(Font, FontStyle.Bold); b.Bounds = where; b.Click += delegate { does(); }; Controls.Add(b); return b; }
            protected Label Say(string text, float size, bool bold, Rectangle where) { Label l = new Label(); l.Text = text; l.UseMnemonic = false; l.Font = new Font("Segoe UI", size * Z, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); l.Bounds = where; l.AutoEllipsis = true; l.BackColor = Color.Transparent; l.TextAlign = ContentAlignment.MiddleLeft; Controls.Add(l); return l; }
        }

        sealed class Question : Plate
        {
            readonly Action<bool> answer; readonly Button yes; readonly Label left; readonly int seconds; bool said;
            public Question(Config c, string title, string who, string text, int seconds, Action<bool> answer) : base(c)
            {
                this.answer = answer; this.seconds = seconds; ClientSize = new Size(S(420), S(196)); Rectangle w = Screen.PrimaryScreen.WorkingArea; Location = new Point(w.Right - Width - S(20), w.Bottom - Height - S(20)); Say(title, 20, true, new Rectangle(S(22), S(18), S(376), S(30))); Say(who, 16, true, new Rectangle(S(22), S(52), S(376), S(24))); Say(text, 14, false, new Rectangle(S(22), S(78), S(376), S(44)));
                yes = Push(Lang.T("Permitir"), true, new Rectangle(S(22), S(136), S(130), S(42)), delegate { if (Real()) Said(true); }); yes.Enabled = false; Push(Lang.T("Recusar"), false, new Rectangle(S(162), S(136), S(130), S(42)), delegate { Said(false); }); left = Say("", 14, false, new Rectangle(S(306), S(136), S(92), S(42))); Round(S(18));
            }
            /// The yes only wakes after a second, so that a click already on its way to another window does not fall on it.
            protected override void Beat() { if (Beats == 10) yes.Enabled = true; if (Beats % 10 == 1) left.Text = Math.Max(0, seconds - Beats / 10) + " s"; if (Beats > seconds * 10) Said(false); }
            void Said(bool v) { if (said) return; said = true; answer(v); } protected override void Closed_() { Said(false); }
        }

        sealed class Notice : Plate
        {
            [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; } [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header); [StructLayout(LayoutKind.Sequential)] struct Last { public int Size, Time; } [DllImport("user32")] static extern bool GetLastInputInfo(ref Last l);
            readonly Action stop, taken; readonly Func<int> ours; readonly byte[] raw = new byte[256]; int moved, mouse, since; readonly System.Diagnostics.Stopwatch first = new System.Diagnostics.Stopwatch(), life = System.Diagnostics.Stopwatch.StartNew();
            public Notice(Config c, string text, Action stop, Action taken, Func<int> ours) : base(c)
            {
                this.stop = stop; this.taken = taken; this.ours = ours; since = mouse = Environment.TickCount; int wide; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) using (Font f = new Font("Segoe UI", 15 * Z, FontStyle.Bold, GraphicsUnit.Pixel)) wide = Math.Min(S(520), (int)g.MeasureString(text, f).Width + S(12)); ClientSize = new Size(S(44) + wide + S(104), S(48)); Rectangle w = Screen.PrimaryScreen.WorkingArea; Location = new Point(w.X + (w.Width - Width) / 2, w.Y + S(taken == null ? 64 : 8)); Say(text, 15, true, new Rectangle(S(44), 0, wide, S(48))); Push(Lang.T("Parar"), true, new Rectangle(Width - S(96), S(7), S(84), S(34)), stop); Round(S(16));
            }
            protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (Brush b = new SolidBrush(Ink(K.Accent))) e.Graphics.FillEllipse(b, S(18), S(18), S(12), S(12)); }
            /// The real mouse is heard in the background. For the keyboard only the time of the last input is asked, never which key: other parts of the program already listen to it, and Windows accepts one listener for each kind.
            void Listen(bool on) { Device d = new Device(); d.Page = 1; d.Usage = 2; d.Flags = on ? 0x100u : 1u; d.Target = on ? Handle : IntPtr.Zero; RegisterRawInputDevices(new Device[] { d }, 1, (uint)Marshal.SizeOf(typeof(Device))); }
            protected override void OnShown(EventArgs e) { base.OnShown(e); if (taken != null) Listen(true); } protected override void OnFormClosed(FormClosedEventArgs e) { if (taken != null) Listen(false); base.OnFormClosed(e); } protected override void Closed_() { stop(); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0xFF) { uint size = (uint)raw.Length; if (GetRawInputData(m.LParam, 0x10000003, raw, ref size, 24) != uint.MaxValue && size >= 48 && !Takeover.Ours(raw)) { mouse = Environment.TickCount; if (Takeover.Real(raw, ref moved, first, life.ElapsedMilliseconds)) taken(); } Array.Clear(raw, 0, raw.Length); } base.WndProc(ref m);
            }
            protected override void Beat() { if (taken == null) return; Last l = new Last(); l.Size = 8; if (!GetLastInputInfo(ref l) || unchecked(Environment.TickCount - l.Time) < 40) return; if (Typed(l.Time, ours(), mouse, since)) taken(); since = l.Time; }
        }
        /// Something real happened that was neither the phone nor the mouse, which has its own way of being heard: a key, a finger or a pen.
        internal static bool Typed(int last, int ours, int mouse, int since) { return unchecked(last - since) > 0 && Math.Abs(unchecked(last - ours)) > 60 && Math.Abs(unchecked(last - mouse)) > 60; }
    }
}
