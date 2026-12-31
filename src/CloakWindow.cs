using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BoxBox
{
    /// One screen, covered. It never takes the keyboard, no picture of the screen has it, and while the agent works the clicks of the agent go through it.
    sealed class CloakPane : System.Windows.Forms.Form
    {
        [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int how); [DllImport("user32", SetLastError = true)] static extern bool SetWindowDisplayAffinity(IntPtr h, uint how); [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("user32")] static extern int SetWindowLong(IntPtr h, int i, int v); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
        readonly Rectangle at; internal readonly bool Main; internal Action<Graphics, Size, bool> Draws; internal Action Handed; Bitmap paper; internal bool Hidden_;
        internal CloakPane(Rectangle r, bool main) { at = r; Main = main; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; BackColor = Color.Black; Text = "Box Box"; Bounds = r; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x80 | 0x80000 | 0x8000000; return p; } } // above, out of the lists, a layer, never active
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetLayeredWindowAttributes(Handle, 0, 255, 2); Hidden_ = Environment.GetEnvironmentVariable("BOXBOX_CAPA_VISIVEL") != "1" && SetWindowDisplayAffinity(Handle, 0x11); /* the variable is only for the proofs, to photograph the cover itself */ }
        internal void Place() { SetWindowPos(Handle, new IntPtr(-1), at.X, at.Y, at.Width, at.Height, 0x10 | 0x40); }
        internal void Top_() { SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
        internal bool Through { get { return (GetWindowLong(Handle, -20) & 0x20) != 0; } set { int v = GetWindowLong(Handle, -20), to = value ? v | 0x20 : v & ~0x20; if (to != v) SetWindowLong(Handle, -20, to); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle c = Rectangle.Intersect(e.ClipRectangle, ClientRectangle); if (c.Width < 1 || c.Height < 1) return; if (paper == null || paper.Width < c.Width || paper.Height < c.Height || (long)paper.Width * paper.Height > 3L * c.Width * c.Height) { if (paper != null) paper.Dispose(); paper = new Bitmap(c.Width, c.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); }
            using (Graphics g = Graphics.FromImage(paper)) { g.SetClip(new Rectangle(0, 0, c.Width, c.Height)); g.TranslateTransform(-c.X, -c.Y); if (Draws != null) Draws(g, ClientSize, c.Width < ClientSize.Width); else g.Clear(Color.Black); } e.Graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy; e.Graphics.DrawImage(paper, c, new Rectangle(0, 0, c.Width, c.Height), GraphicsUnit.Pixel);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } if (m.Msg == 0x10 && !Going) return; /* nobody closes it from outside */ if ((m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0x246 || m.Msg == 0x240) && Handed != null) Handed(); base.WndProc(ref m);
        }
        internal bool Going; protected override void Dispose(bool all) { if (all && paper != null) paper.Dispose(); base.Dispose(all); }
    }

    /// The process of the cover: one light window for each screen, and the rules of Warden. The program near the clock watches it, and it watches the program near the clock.
    sealed class CloakRun : IDisposable
    {
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n); [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32")] static extern bool SystemParametersInfo(int what, int a, out int v, int b); [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string name);
        delegate bool Each(IntPtr m, IntPtr dc, IntPtr r, IntPtr d); [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, Each f, IntPtr d); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(int vk, int scan, byte[] state, [Out] char[] to, int n, int flags, IntPtr layout); [DllImport("user32")] static extern IntPtr GetKeyboardLayout(int thread); [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr w, out int id);
        delegate void Event_(IntPtr hook, int what, IntPtr w, int obj, int child, int thread, int time); [DllImport("user32")] static extern IntPtr SetWinEventHook(int from, int to, IntPtr module, Event_ e, int process, int thread, int flags); [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("Magnification")] static extern bool MagInitialize(); [DllImport("Magnification")] static extern bool MagShowSystemCursor(bool on); [DllImport("Magnification")] static extern bool MagUninitialize();
        readonly CloakBoard board = new CloakBoard(); readonly Config config; readonly CloakSetup setup; readonly Warden warden; readonly CloakScene scene = new CloakScene(); readonly List<CloakPane> panes = new List<CloakPane>(); readonly ILevers levers; readonly IDoors doors; readonly ICam cam; readonly CloakFacts facts = new CloakFacts(); readonly CloakHold hold; readonly SynchronizationContext ui; readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer(); readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); readonly List<char> typed = new List<char>(); readonly Listener raw;
        double touched = -1, wrongAt = -1, openedAt = -1, looked = -9, moved = -9, through = -99, aboveSince = -1, lastTick, openTo; string layout = "", camera; PointF hand; bool still, pointer, trying, ended, magic; readonly List<IntPtr> hooks = new List<IntPtr>(); Event_ shown_; long minute = -1; Rectangle whole; double travel, travelAt;
        internal static int Run(string folder)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException); /* before any window: no box of errors over the cover; it falls, and who watches it locks Windows */
            using (Mutex one = new Mutex(false, CloakBoard.Channel + ".Uma")) { bool mine; try { mine = one.WaitOne(0); } catch (AbandonedMutexException) { mine = true; } if (!mine) return 0; using (Pixels.Real()) { SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); Config c = null; try { using (Link l = new Link("BoxBox", false)) c = l.Read(); } catch (Exception) { } /* without the choices it still covers, and the login of Windows opens it */ if (c == null) c = new Config(); c.Repair(); CloakPin.Use(folder); AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e) { try { File.WriteAllText(Path.Combine(folder, "erro-da-capa.txt"), Store.Stamp(DateTime.Now) + "\r\n" + e.ExceptionObject); } catch (IOException) { } catch (UnauthorizedAccessException) { } }; using (CloakRun r = new CloakRun(c, new Levers(), new Doors_W(), new Cam_W())) Application.Run(); } one.ReleaseMutex(); } return 0;
        }
        CloakRun(Config c, ILevers l, IDoors d, ICam k)
        {
            config = c; setup = c.Cloak; levers = l; doors = d; cam = k; ui = SynchronizationContext.Current; CloakSafe safe = CloakPin.Now; warden = new Warden(setup, safe.Wrong, Store.Time(safe.WrongAt)); int on; still = SystemParametersInfo(0x1042, 0, out on, 0) && on == 0; facts.Pin = !string.IsNullOrEmpty(safe.Hash); facts.PasskeySet = !string.IsNullOrEmpty(safe.KeyId); facts.Phone = setup.Phone; board.Cover = System.Diagnostics.Process.GetCurrentProcess().Id; scene.Black = setup.Look == "black"; scene.Note = setup.Note; scene.Told = setup.Cam && setup.CamTold ? Lang.T("Quem mexer pode ser fotografado") : null; hold = new CloakHold(delegate { ui.Post(delegate { Hands_(); }, null); }); Words();
            Screens_(); if (!board.Game) hold.Start(); shown_ = Shown; hooks.Add(SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, shown_, 0, 0, 2)); hooks.Add(SetWinEventHook(3, 3, IntPtr.Zero, shown_, 0, 0, 2)); hooks.Add(SetWinEventHook(0x8018, 0x8018, IntPtr.Zero, shown_, 0, 0, 2)); try { magic = MagInitialize() && MagShowSystemCursor(false); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
            Microsoft.Win32.SystemEvents.SessionSwitch += Session; raw = new Listener(delegate { if (hold.Ready && !hold.Asking && !warden.Locked && Math.Abs(unchecked(Environment.TickCount - hold.Heard)) > 700) leaks++; }); board.State = CloakBoard.Up; board.Beat = board.HookBeat = Environment.TickCount; beat.Tick += delegate { Tick(); }; beat.Interval = 20; beat.Start();
            ThreadPool.QueueUserWorkItem(delegate { string h = doors.Hello(), p = facts.PasskeySet ? doors.Passkey() : "unknown", n = setup.Cam ? cam.Name() : null; ui.Post(delegate { facts.Hello = h; facts.Passkey = p; camera = n; scene.Ways = Cloak.Ways(setup, facts); if (scene.Open > 0) All(); Shoot("on"); }, null); }); scene.Ways = Cloak.Ways(setup, facts); if (!hold.Failed && panes.Count > 0) Host.Rest();
        }
        int leaks;
        /// What says that the hold is gone: an event of a real hand that it did not hear.
        sealed class Listener : NativeWindow, IDisposable
        {
            [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; } [DllImport("user32")] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header); readonly byte[] b = new byte[256]; readonly Action real;
            internal Listener(Action a) { real = a; CreateParams p = new CreateParams(); p.Parent = new IntPtr(-3); CreateHandle(p); Watch(true); } void Watch(bool on) { Device[] d = new Device[2]; for (int i = 0; i < 2; i++) { d[i].Page = 1; d[i].Usage = (ushort)(i == 0 ? 2 : 6); d[i].Flags = on ? 0x100u : 1u; d[i].Target = on ? Handle : IntPtr.Zero; } RegisterRawInputDevices(d, 2, (uint)Marshal.SizeOf(typeof(Device))); }
            protected override void WndProc(ref Message m) { if (m.Msg == 0xFF) { uint n = (uint)b.Length; if (GetRawInputData(m.LParam, 0x10000003, b, ref n, 24) != uint.MaxValue && n >= 40 && !Takeover.Ours(b)) real(); Array.Clear(b, 0, b.Length); } base.WndProc(ref m); } public void Dispose() { Watch(false); DestroyHandle(); }
        }

        // ---- the screens
        static List<Rectangle> Monitors() { List<Rectangle> l = new List<Rectangle>(); EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr d) { l.Add(Rectangle.FromLTRB(Marshal.ReadInt32(r), Marshal.ReadInt32(r, 4), Marshal.ReadInt32(r, 8), Marshal.ReadInt32(r, 12))); return true; }, IntPtr.Zero); return l; }
        internal static string Named(List<Rectangle> l) { return string.Join(";", l.ConvertAll<string>(delegate(Rectangle r) { return r.ToString(); }).ToArray()); }
        /// One window for each screen there is now. The new ones come before the old ones go, so that nothing shows in between.
        void Screens_()
        {
            List<Rectangle> all = Monitors(); string now = Named(all); if (now == layout || all.Count == 0) return; layout = now; List<CloakPane> old = new List<CloakPane>(panes); panes.Clear(); whole = all[0]; foreach (Rectangle r in all) { whole = Rectangle.Union(whole, r); CloakPane p = new CloakPane(r, r.Location == Point.Empty); p.Draws = delegate(Graphics g, Size z, bool part) { Paint_(p, g, z, part); }; p.Handed = delegate { if (!hold.Asking) Hand_(); }; /* what came without passing the hold: a finger, for one */ p.Show(); p.Place(); p.Through = Lets; panes.Add(p); }
            foreach (CloakPane p in old) { p.Going = true; p.Close(); p.Dispose(); } CloakPane main = Main_; if (main != null) { scene.Scale = Pixels.Scale(main.Left + 1, main.Top + 1); if (!pointer) hand = new PointF(main.Left + main.Width * .62f, main.Top + main.Height * .75f); } if (hold.Ready || board.Game) foreach (CloakPane p in panes) p.Update();
        }
        CloakPane Main_ { get { return panes.Find(delegate(CloakPane p) { return p.Main; }) ?? (panes.Count > 0 ? panes[0] : null); } } double Now { get { return clock.Elapsed.TotalSeconds; } }
        bool Lets { get { return Now - through < 6; } }
        void Paint_(CloakPane p, Graphics g, Size z, bool part) { bool main = p == Main_; scene.Main = main; scene.Hand = pointer && p.Bounds.Contains(Point.Round(hand)) ? new PointF(hand.X - p.Left, hand.Y - p.Top) : (PointF?)null; CloakScene s = scene; if (!main) { CloakScene o = new CloakScene(); o.Main = false; o.Open = scene.Open; o.Hand = scene.Hand; o.Scale = scene.Scale; s = o; } CloakArt.Paint(g, z, s, Palette.Get(config.Palette).Dark, BoxBox.Form.Get(config.Shape), part && live); scene.Main = true; }
        void All() { foreach (CloakPane p in panes) p.Invalidate(); }
        void Words() { DateTime n = DateTime.Now; scene.Clock = setup.Clock ? n.ToString("t", Lang.Culture) : null; scene.Date = setup.Clock ? Up(n.ToString(Lang.En ? "dddd, MMMM d" : "dddd, d 'de' MMMM", Lang.Culture)) : null; scene.Doing = setup.Doing ? board.Text : null; } static string Up(string s) { return s == "" ? s : char.ToUpper(s[0], Lang.Culture) + s.Substring(1); }

        // ---- each moment
        void Tick()
        {
            if (ended) return; double now = Now, passed = now - lastTick; lastTick = now; board.Beat = Environment.TickCount; if (now - looked >= .24) { looked = now; Look(); if (ended) return; } bool changed = false; if (openTo > 0 && now - touched > 15 && now - moved > 15 && !trying && !hold.Asking && scene.Wait == 0) { openTo = 0; typed.Clear(); scene.Dots = 0; scene.Message = null; scene.Bad = false; pointer = false; }
            if (scene.Open != openTo) { scene.Open = still ? openTo : scene.Open < openTo ? Math.Min(openTo, scene.Open + passed / .16) : Math.Max(openTo, scene.Open - passed / .24); changed = true; } if (openedAt >= 0) { double v = now - openedAt; scene.Out = Math.Max(0, Math.Min(1, (v - .72) / .26)); changed = true; if (v >= (still ? .25 : 1)) { Leave(); return; } }
            CloakPose p = CloakMind.Pose(now, CloakMind.Since(touched < 0 ? -1 : now - touched, now - moved), wrongAt < 0 ? -1 : now - wrongAt, openedAt < 0 ? -1 : now - openedAt, scene.Count >= 0, still); bool eyes = Eyes_(passed), was = scene.Pose.Moves; string mark = p.Mood + "|" + p.Stare.Top.ToString("0.00") + p.Stare.Half + p.Stare.Slant; scene.Pose = p; if (changed) All(); else if (!scene.Black && (p.Moves || was || eyes || mark != posed)) { CloakPane m = Main_; if (m != null) { m.Invalidate(CloakArt.Live(m.ClientSize, scene)); live = true; m.Update(); live = false; } } posed = mark; beat.Interval = changed || openTo != scene.Open || openedAt >= 0 ? 16 : Math.Min(500, scene.Black ? 500 : CloakMind.Pace(p, eyes, still, now));
        }
        string posed = ""; bool live; // only the tyre is being drawn
        /// The eyes go after the hand, a little late.
        bool Eyes_(double passed) { CloakPane m = Main_; if (m == null || scene.Black) return false; RectangleF t = CloakArt.Tyre(m.ClientSize, scene); double x = 0, y = 0; if (pointer || Now - moved < 20) { x = (hand.X - m.Left - t.X - t.Width / 2) / (m.Width * .3); y = (hand.Y - m.Top - t.Y - t.Height / 2) / (m.Height * .3); } x = Math.Max(-1, Math.Min(1, x)); bool narrow = scene.Pose.Stare.Low > .1; y = Math.Max(narrow ? -.3 : -1, Math.Min(narrow ? .25 : 1, y)); /* with the eyes half shut the pupil stays whole */ double k = still ? 1 : 1 - Math.Exp(-passed * 11); double dx = x - scene.X, dy = y - scene.Y; if (Math.Abs(dx) + Math.Abs(dy) < .012) { scene.X = x; scene.Y = y; return false; } scene.X += dx * k; scene.Y += dy * k; return true; }
        /// Four times in a second: who else is alive, what was asked, what is in front.
        void Look()
        {
            DateTime at = DateTime.Now; board.HookBeat = hold.Ready ? hold.Beat : Environment.TickCount; if (Math.Abs(Now - truthAt) >= 1) { truthAt = Now; bool? shut = Bolted.Shut; if (shut == true) confirmed = true; else if (shut == false) confirmed = false; Do(warden.Truth(shut, at)); } if (Reach.Busy || Math.Abs(unchecked(Environment.TickCount - hold.Ours)) < 6000) through = Now; foreach (CloakPane p in panes) p.Through = Lets && !hold.Asking; int order = board.Order; if (order != 0) { board.Order = 0; if (order == CloakBoard.OpenNow && setup.Phone) { Do(warden.Proved("phone", true, at)); } else if (order == CloakBoard.LockNow || order == CloakBoard.Leave) Do(warden.Lock("asked", at)); } if (board.Session) { board.Session = false; Do(warden.Session(true, at)); } if (openedAt >= 0) return;
            IntPtr front = GetForegroundWindow(); bool above = !hold.Asking && CloakSeen.Above(front); if (above) { if (aboveSince < 0) { aboveSince = Now; CloakPane m = Main_; if (m != null) SetForegroundWindow(m.Handle); above = false; } else above = Now - aboveSince > 1.5; } else aboveSince = -1; bool game = board.Game; if (game && !loose) { loose = true; hold.Dispose(); } Do(warden.Look(CloakBoard.Since(board.HostBeat), !game && (hold.Failed || leaks > 2), hold.Touched && Lets, above, game, at)); if (hold.Touched) hold.Touched = false;
            Screens_(); if (!hold.Asking && Now - topped > 1) { topped = Now; foreach (CloakPane p in panes) p.Top_(); Notices_(); } int left = (int)Math.Ceiling(warden.Left(at)); bool again = left != scene.Wait; scene.Wait = left; if (left == 0 && again && scene.Bad && !warden.Locked) { scene.Bad = false; scene.Message = null; } if (warden.Stuck(at)) { string say = Lang.T("O Windows ainda não bloqueou. Continuo cobrindo e tentando de novo. Ctrl+Alt+Del também funciona."); if (scene.Message != say) { scene.Message = say; scene.Bad = true; openTo = 1; touched = Now; again = true; } }
            int count = board.Count; if (count != scene.Count) { scene.Count = count; scene.Coming = board.Coming; again = true; } string was = scene.Clock + scene.Doing; Words(); if (was != scene.Clock + scene.Doing) again = true; long m_ = (long)(DateTime.Now.TimeOfDay.TotalMinutes); if (m_ != minute) { minute = m_; if (scene.Open == 0) { double x, y; Cloak.Drift(m_, out x, out y); scene.DriftX = x; scene.DriftY = y; again = true; } } board.Touches = warden.Touches; board.Wrong = Math.Max(board.Wrong, warden.Wrong); if (again) All(); if (CloakBoard.Since(board.HostBeat) > 10 && confirmed) { board.State = CloakBoard.Gone; ended = true; Application.ExitThread(); }
        }
        double truthAt = -9; bool loose, confirmed; double topped = -9;
        /// A window that has just come: a notice of Windows shows what a friend wrote, so it is put away; it stays in the list of notices. Anything else goes under the cover again.
        void Shown(IntPtr hook, int what, IntPtr w, int obj, int child, int thread, int time) { if (ended || obj != 0 || w == IntPtr.Zero || hold.Asking) return; foreach (CloakPane p in panes) if (p.Handle == w) return; string path = CloakSeen.Path_(w); if (CloakSeen.Notices(path)) Hide_(w); else if (!CloakSeen.Ask(path)) { foreach (CloakPane p in panes) p.Top_(); } }
        void Notices_() { for (IntPtr w = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null); w != IntPtr.Zero; w = FindWindowEx(IntPtr.Zero, w, "Windows.UI.Core.CoreWindow", null)) if (IsWindowVisible(w) && CloakSeen.Notices(CloakSeen.Path_(w))) Hide_(w); }
        internal static int Hidden; static void Hide_(IntPtr w) { Hidden++; ShowWindow(w, 0); }

        // ---- the hands
        void Hands_()
        {
            if (ended || openedAt >= 0) return; foreach (CloakInput i in hold.Take())
            {
                if (i.Kind == 3) { Do(warden.Lock("asked", DateTime.Now)); continue; } if (i.Kind == 0) { if (Now - travelAt > 1) travel = 0; travelAt = Now; travel += Math.Abs(i.X) + Math.Abs(i.Y); if (travel < 14 && openTo == 0) continue; /* the desk shook */ hand = new PointF(Math.Max(whole.Left, Math.Min(whole.Right - 1, hand.X + i.X)), Math.Max(whole.Top, Math.Min(whole.Bottom - 1, hand.Y + i.Y))); pointer = true; Hand_(); Over_(); continue; }
                Hand_(); if (i.Kind == 1) { if (i.Abs) { hand = new PointF(i.X, i.Y); Over_(); } if (i.Key == 1) Click(); continue; } Key(i);
            }
        }
        void Hand_()
        {
            DateTime at = DateTime.Now; bool fresh = warden.Touch(at); moved = Now; if (fresh || touched < 0) touched = Now; board.Handed = Environment.TickCount; board.Touches = warden.Touches; if (scene.Count >= 0) { All(); } if (openTo == 0) { openTo = 1; scene.Ways = Cloak.Ways(setup, facts); } if (fresh) Shoot("touch"); if (beat.Interval > 40) { beat.Interval = 16; }
        }
        PointF lastHand; void Over_() { CloakPane m = Main_; if (m == null) return; string hot = Hit(); bool other = hot != scene.Hot; scene.Hot = hot; foreach (CloakPane p in panes) { foreach (PointF f in new PointF[] { lastHand, hand }) p.Invalidate(new Rectangle((int)f.X - p.Left - 6, (int)f.Y - p.Top - 6, (int)(40 * scene.Scale + 20), (int)(50 * scene.Scale + 24))); } if (other) m.Invalidate(); lastHand = hand; }
        string Hit() { CloakPane m = Main_; if (m == null) return null; PointF p = new PointF(hand.X - m.Left, hand.Y - m.Top); foreach (KeyValuePair<string, RectangleF> h in scene.Hits) if (h.Value.Contains(p)) return h.Key; return null; }
        void Click() { string id = scene.Open > .5 || scene.Count >= 0 ? Hit() : null; if (id == "stay") board.Refused = true; else if (id == "enter") Enter(); else if (id != null) Way(id); }
        bool Pin_ { get { return scene.Ways.Exists(delegate(CloakWay w) { return w.Id == "pin" && w.On; }); } }
        void Key(CloakInput i)
        {
            if (scene.Count >= 0 && (i.Key == 0x1B || i.Key == 0x0D)) { board.Refused = true; return; } if (scene.Wait > 0 || trying || warden.Locked) return; scene.Caps = i.Caps; if (i.Key == 0x1B) { Wipe(); if (scene.Dots == 0) scene.Message = null; All(); return; } if (i.Key == 0x0D) { Enter(); return; } if (!Pin_) return; if (i.Key == 8) { if (typed.Count > 0) typed.RemoveAt(typed.Count - 1); } else { char c = Letter(i); if (c == 0 || typed.Count >= CloakPin.Most) return; typed.Add(c); } scene.Dots = typed.Count; scene.Bad = false; scene.Message = null; All();
        }
        /// The letter of a key in the keyboard of who is in front, without disturbing what they were writing.
        static char Letter(CloakInput i) { if (i.Key == 0xE7) return char.IsControl((char)i.Scan) || char.IsSurrogate((char)i.Scan) ? '\0' : (char)i.Scan; /* the keyboard on the screen sends the letter itself */ byte[] s = new byte[256]; if (i.Shift) s[0x10] = 0x80; if (i.Caps) s[0x14] = 1; int id; char[] to = new char[8]; int n = ToUnicodeEx(i.Key, i.Scan, s, to, 8, 4, GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out id))); return n == 1 && !char.IsControl(to[0]) ? to[0] : '\0'; }
        void Wipe() { for (int i = 0; i < typed.Count; i++) typed[i] = '\0'; typed.Clear(); scene.Dots = 0; }
        void Enter()
        {
            if (!Pin_) { CloakWay w = scene.Ways.Find(delegate(CloakWay x) { return x.On && x.Id != "pin" && x.Id != "phone"; }); if (w != null) Way(w.Id); return; } if (typed.Count == 0 || trying || scene.Wait > 0 || warden.Locked) return; string pin = new string(typed.ToArray()); Wipe(); trying = true; scene.Message = Lang.T("Conferindo…"); All(); ThreadPool.QueueUserWorkItem(delegate { bool ok = CloakPin.Right(pin); ui.Post(delegate { trying = false; Told(ok); }, null); });
        }
        void Told(bool ok)
        {
            DateTime at = DateTime.Now; Warden.Do d = warden.Try(ok, at); CloakPin.Count(warden.Wrong, at); scene.Message = null; if (!ok) { wrongAt = Now; scene.Bad = true; scene.Wait = (int)Math.Ceiling(warden.Left(at)); scene.Message = warden.Wrong < Cloak.Mercy ? Lang.T("Senha errada. Mais um erro e o Windows bloqueia.") : Lang.T("Senha errada de novo. Bloqueando o Windows."); board.Wrong = Math.Max(board.Wrong, warden.Wrong); Shoot("wrong"); } All(); Do(d); beat.Interval = 16;
        }
        void Way(string id)
        {
            if (hold.Asking || warden.Locked) return; if (id == "windows") { Do(warden.Lock("asked", DateTime.Now)); return; } CloakWay w = scene.Ways.Find(delegate(CloakWay x) { return x.Id == id; }); if (w == null || !w.On || Main_ == null) return; IntPtr h = Main_.Handle, was = GetForegroundWindow(); hold.Asking = true; CloakSeen.Forget(); if (magic) MagShowSystemCursor(true); foreach (CloakPane p in panes) p.Through = false; pointer = false; SetForegroundWindow(h); scene.Message = Lang.T("Responda na janela do Windows."); scene.Bad = false; All();
            Thread t = new Thread(delegate() { bool ok = false; try { ok = id == "hello" ? doors.AskHello(h, Lang.T("Para abrir a capa do Box Box")) : doors.AskPasskey(h); } catch (Exception) { } ui.Post(delegate { hold.Asking = false; if (ended) return; if (magic) MagShowSystemCursor(false); if (was != IntPtr.Zero) SetForegroundWindow(was); touched = moved = Now; scene.Message = ok ? null : Lang.T("Não abriu. Tente de novo ou escolha outra forma."); All(); Do(warden.Proved(id, ok, DateTime.Now)); }, null); }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start();
        }
        void Shoot(string moment) { if (!warden.Shoots(moment, camera != null)) return; string album = setup.Album; ThreadPool.QueueUserWorkItem(delegate { string f; using (Bitmap b = cam.Take()) f = CloakAlbum.Keep(album, b, DateTime.Now); if (f != null) ui.Post(delegate { board.Photos = board.Photos + 1; }, null); }); }

        // ---- the end
        void Do(Warden.Do d) { if (d == Warden.Do.Lock) { levers.Lock(); openTo = 1; if (scene.Message == null) scene.Message = Lang.T("Abrindo o login do Windows…"); All(); } else if (d == Warden.Do.Open && openedAt < 0) { openedAt = Now; openTo = 0; scene.Count = -1; Wipe(); pointer = false; if (warden.Why != "pin") CloakPin.Count(0, DateTime.Now); board.How = Array.IndexOf(Cloak.Ids, warden.Why); hold.Dispose(); beat.Interval = 16; } }
        void Session(object o, Microsoft.Win32.SessionSwitchEventArgs e) { ui.Post(delegate { if (ended) return; if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) { confirmed = true; warden.Session(false, DateTime.Now); } else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) Do(warden.Session(true, DateTime.Now)); }, null); }
        void Leave() { ended = true; beat.Stop(); board.Touches = warden.Touches; board.State = CloakBoard.Gone; foreach (CloakPane p in panes) { p.Going = true; p.Close(); } Application.ExitThread(); }
        public void Dispose() { ended = true; beat.Dispose(); hold.Dispose(); raw.Dispose(); Microsoft.Win32.SystemEvents.SessionSwitch -= Session; foreach (IntPtr h in hooks) if (h != IntPtr.Zero) UnhookWinEvent(h); if (magic) { MagShowSystemCursor(true); MagUninitialize(); } foreach (CloakPane p in panes) { p.Going = true; p.Dispose(); } board.Dispose(); }
    }
}
