using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Uia;

namespace BoxBox
{
    /// The real screen. It reads the buttons and fields that each program describes to Windows, the same way screen readers
    /// do, and uses them directly whenever they allow it: the mouse only moves when there is no other way.
    public sealed partial class Hands : IHands
    {
        [StructLayout(LayoutKind.Sequential)] struct Typing { public int Size, Flags; public IntPtr Active, Focus, Capture, Menu, Sizing, Caret; public Box Where; } [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread, ref Typing t); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder b, int n);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Tell(IntPtr h, int m, IntPtr w, string l, int how, int ms, out IntPtr back); [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Tell(IntPtr h, int m, IntPtr w, IntPtr l, int how, int ms, out IntPtr back);
        delegate bool Each(IntPtr h, IntPtr l); [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct At { public int X, Y; }
        [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public int Kind; [FieldOffset(8)] public int X; [FieldOffset(12)] public int Y; [FieldOffset(16)] public int Data; [FieldOffset(20)] public uint MouseFlags; [FieldOffset(8)] public ushort Key; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint KeyFlags; [FieldOffset(24)] public long KeyMark; [FieldOffset(32)] public long MouseMark; }
        [DllImport("user32")] static extern bool EnumWindows(Each e, IntPtr l); [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder b, int n); [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p); [DllImport("user32")] static extern bool IsIconic(IntPtr h);
        /// Is this program, by its number, the one in front?
        internal static bool Ahead(int process) { int id; if (process == 0) return false; GetWindowThreadProcessId(GetForegroundWindow(), out id); return id == process; }
        [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32", EntryPoint = "ShowWindowAsync")] static extern bool ShowWindow(IntPtr h, int how); /* the other one waits for a program that may never answer */ [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Box b); [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int v, int size);
        [DllImport("user32", SetLastError = true)] static extern uint SendInput(uint n, Input[] i, int size); [DllImport("user32")] static extern bool SetCursorPos(int x, int y); [DllImport("user32")] static extern bool GetCursorPos(out At p); [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint how); [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint how); [DllImport("user32")] static extern IntPtr WindowFromPoint(At p); [DllImport("user32", CharSet = CharSet.Unicode)] static extern short VkKeyScan(char c); [DllImport("user32")] static extern IntPtr GetLastActivePopup(IntPtr h);

        readonly ICollection<string> never; readonly Func<int> game; IntPtr target; string app = ""; int mine = Process.GetCurrentProcess().Id;
        /// game: the process of the game that is open, 0 for none. target: the window to work on, zero for the one in front.
        public Hands(ICollection<string> never, Func<int> game, IntPtr target) { this.never = never; this.game = game; this.target = target; }

        /// Yield: waits until the user is not using the mouse or the keyboard, right before they are borrowed. Aside: takes our own bar out of the way of a click.
        internal Action Yield = delegate { }; internal Action<bool> Aside = delegate { };
        /// Everything that is sent carries our mark, which is how the hand of the user is told apart.
        static uint Post(params Input[] l) { for (int i = 0; i < l.Length; i++) if (l[i].Kind == 1) l[i].KeyMark = Takeover.Stamp; else l[i].MouseMark = Takeover.Stamp; return SendInput((uint)l.Length, l, 40); }
        /// Nothing goes down without being written down first. Letters sent as letters hold no key.
        internal static readonly Fingers Down_ = new Fingers(); static bool Send(Input[] l) { return Down_.Send(Array.ConvertAll<Input, int>(l, Code), delegate { return (int)Post(l); }, Lift); }
        static int Code(Input i) { if (i.Kind == 1) return (i.KeyFlags & 4) != 0 ? 0 : (i.KeyFlags & 2) != 0 ? -i.Key : i.Key; return (i.MouseFlags & 10) != 0 ? Fingers.Mouse | (int)(i.MouseFlags & 10) : (i.MouseFlags & 20) != 0 ? -(Fingers.Mouse | (int)(i.MouseFlags & 20) >> 1) : 0; }
        static bool Lift(int code) { Input i = new Input(); if (code >= Fingers.Mouse) i.MouseFlags = (uint)(code - Fingers.Mouse) << 1; else { i.Kind = 1; i.Key = (ushort)code; i.KeyFlags = (Far(code) ? 1u : 0) | 2; } return Post(i) == 1; }
        static bool Far(int k) { return k >= 33 && k <= 46 || k == 91 || k >= 173 && k <= 179; }
        /// Lets go of what is still down. last: the work is over for good, and nothing else goes down.
        internal static void Release(bool last) { Down_.Release(last, Lift, delegate { Thread.Sleep(20); }); }
        /// The same, for what another process of ours left down when it died.
        internal static void Lift(int[] codes) { for (int i = codes.Length - 1; i >= 0; i--) Lift(codes[i]); }
        /// The end of something held: what Windows refuses the first time is tried again.
        static bool Free(Input[] up) { if (Send(up)) return true; Release(false); return Down_.Held.Length == 0; }
        /// The mouse of a left-handed person: the button that clicks is the right one.
        static bool Swapped { get { return GetSystemMetrics(23) != 0; } }
        /// Where on the screen a step happens. False for the ones that happen nowhere.
        internal static bool Point(Step s, Spot at, Sight w, out int x, out int y)
        {
            x = y = 0; if (s.Verb == "ponto" && w != null) { Match m = Regex.Match(s.Target, @"(\d+)[ ,]+(\d+)$"); if (!m.Success) return false; int[] f = w.Frame ?? new int[] { w.Left, w.Top, w.Width, w.Height }; x = f[0] + int.Parse(m.Groups[1].Value) * f[2] / 1000; y = f[1] + int.Parse(m.Groups[2].Value) * f[3] / 1000; return true; } if (s.Verb == "rolar" && w != null && w.Width > 0) { x = w.Left + w.Width / 2; y = w.Top + w.Height / 2; return true; }
            if (at == null || at.W < 2 || at.H < 2 || at.X < -30000 || s.Verb == "esperar") return false; x = at.X + (at.Kind == "campo" && at.W > 160 ? Math.Min(60, at.W / 4) : at.W / 2); y = at.Y + Math.Min(at.H / 2, at.Kind == "campo" ? 24 : 4000); return true;
        }
        /// Is that point of the window really on the screen, and not under another window?
        internal static bool Shows(int x, int y, Sight w) { if (w == null || w.Window == IntPtr.Zero) return false; At p = new At(); p.X = x; p.Y = y; int id, own; IntPtr there; using (Pixels.Real()) there = WindowFromPoint(p); GetWindowThreadProcessId(Root(there), out id); GetWindowThreadProcessId(w.Window, out own); return id == own || id != 0 && Name(id) == "BoxBox"; }

        // ---- windows
        static string Title(IntPtr h) { StringBuilder b = new StringBuilder(300); GetWindowText(h, b, 300); return b.ToString(); }
        static string Name(int id) { try { using (Process p = Process.GetProcessById(id)) return p.ProcessName; } catch (ArgumentException) { return ""; } catch (InvalidOperationException) { return ""; } catch (System.ComponentModel.Win32Exception) { return ""; } }
        static bool Real(IntPtr h) { int cloaked; if (!IsWindowVisible(h) || (GetWindowLong(h, -20) & 0x80) != 0 || DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false; Box b; return IsIconic(h) || GetWindowRect(h, out b) && b.R - b.L > 60 && b.B - b.T > 40; }
        sealed class Win { public IntPtr H; public string Title, App; public int Id; }
        /// The open windows from front to back, without ours nor the desktop.
        List<Win> Windows()
        {
            List<Win> l = new List<Win>(); Dictionary<int, string> names = new Dictionary<int, string>(); EnumWindows(delegate(IntPtr h, IntPtr x) { if (!Real(h)) return true; string t = Title(h); if (t == "") return true; int id; GetWindowThreadProcessId(h, out id); if (id == mine) return true; string n; if (!names.TryGetValue(id, out n)) names[id] = n = Name(id); if (n == "BoxBox" || n == "TextInputHost" || n == "explorer" && t == "Program Manager") return true; Win w = new Win(); w.H = h; w.Title = t; w.App = n; w.Id = id; l.Add(w); return true; }, IntPtr.Zero); return l;
        }
        static IntPtr Root(IntPtr h) { IntPtr r = GetAncestor(h, 2); return r == IntPtr.Zero ? h : r; }

        // ---- looking
        static readonly Dictionary<int, string> kinds = new Dictionary<int, string> { { 50000, "botão" }, { 50031, "botão" }, { 50004, "campo" }, { 50030, "página" }, { 50005, "link" }, { 50002, "caixa" }, { 50013, "opção" }, { 50003, "lista" }, { 50007, "item" }, { 50029, "item" }, { 50024, "item" }, { 50011, "menu" }, { 50019, "aba" }, { 50015, "controle" }, { 50020, "texto" }, { 50026, "área" }, { 50025, "área" } };
        /// Also looks for the empty places of a program, where one draws. Only when that is what was asked: in a page it would be hundreds of them. Halt: the user pressed Parar.
        public bool Areas; internal Func<bool> Halt = delegate { return false; }; IUIAutomationCondition wider;
        // Windows' own numbers for what is asked about each thing, and for the ways of using it.
        const int Named = 30005, Kind = 30003, Place = 30001, Password = 30019, Enabled = 30010, Offscreen = 30022, Help = 30013, Content = 30045, Fixed = 30046, Toggled = 30086, Selected = 30079, Expanded = 30070, Handle_ = 30020, Invoke_ = 10000, Value_ = 10002, Expand_ = 10005, Select_ = 10010, Toggle_ = 10015, Scroll_ = 10017;
        int looks; IUIAutomation ui; IUIAutomationCondition wanted; IUIAutomationCacheRequest ask;
        /// The interface Windows offers to screen readers, used without the .NET layer over it, which is three times slower.
        void Begin() { if (ui == null) lock (making) if (ui == null) Begin_(); } readonly object making = new object();
        void Begin_()
        {
            IUIAutomation u = (IUIAutomation)Activator.CreateInstance(System.Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"))); List<IUIAutomationCondition> l = new List<IUIAutomationCondition>(); foreach (int k in kinds.Keys) if (kinds[k] != "área") l.Add(u.CreatePropertyCondition(Kind, k)); List<IUIAutomationCondition> more = new List<IUIAutomationCondition>(l); more.Add(u.CreatePropertyCondition(Kind, 50026)); more.Add(u.CreatePropertyCondition(Kind, 50025)); wider = u.CreateAndCondition(u.ControlViewCondition, u.CreateOrConditionFromArray(more.ToArray())); wanted = u.CreateAndCondition(u.ControlViewCondition, u.CreateOrConditionFromArray(l.ToArray())); IUIAutomationCacheRequest q = u.CreateCacheRequest();
            foreach (int p in new int[] { Named, Kind, Place, Password, Enabled, Offscreen, Help, Content, Fixed, Toggled, Selected, Expanded, Handle_ }) q.AddProperty(p); foreach (int p in new int[] { Invoke_, Value_, Expand_, Select_, Toggle_, Scroll_ }) q.AddPattern(p); ask = q; ui = u;
        }
        /// The way of using a thing, or null when it does not have it.
        static T Way<T>(IUIAutomationElement e, int id) where T : class { try { return e.GetCachedPattern(id) as T; } catch (COMException) { return null; } catch (ArgumentException) { return null; } }
        /// Runs away from this thread, because another program can take forever to answer. default(T) when it did.
        static T Try<T>(Func<T> f, int ms) where T : class { T r = null; Thread t = new Thread(delegate() { try { using (Pixels.Real()) r = f(); } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (COMException) { } catch (ArgumentException) { } catch (TimeoutException) { } catch (UnauthorizedAccessException) { } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start(); return t.Join(ms) ? r : null; }
        readonly Dictionary<IntPtr, Thread> reading = new Dictionary<IntPtr, Thread>(); // windows that did not answer yet: they are not asked again on top of that
        /// What each window describes, all of them at the same time. One that takes too long does not take the others with it: a program with a box open may answer for the box and not for the rest. null when none answered.
        List<Spot> Tree(List<IntPtr> roots, bool wide, int ms)
        {
            List<Spot>[] got = new List<Spot>[roots.Count]; List<Thread> run = new List<Thread>(); for (int i = 0; i < roots.Count; i++)
            {
                int k = i; IntPtr h = roots[i]; Thread was; if (reading.TryGetValue(h, out was) && was.IsAlive && !was.Join(600)) continue; Thread t = new Thread(delegate()
                {
                    try { using (Pixels.Real()) { Begin(); List<Spot> l = new List<Spot>(); IUIAutomationElementArray a = ui.ElementFromHandle(h).FindAllBuildCache(TreeScope.TreeScope_Descendants, wide ? wider : wanted, ask); int many = Math.Min(4000, a.Length); for (int n = 0; n < many; n++) { Spot q = Read(a.GetElement(n)); if (q != null) l.Add(q); } got[k] = l; } }
                    catch (COMException) { } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (ArgumentException) { } catch (TimeoutException) { } catch (UnauthorizedAccessException) { }
                }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); reading[h] = t; t.Start(); run.Add(t);
            }
            Stopwatch c = Stopwatch.StartNew(); foreach (Thread t in run) t.Join((int)Math.Max(1, ms - c.ElapsedMilliseconds)); List<Spot> all = null; foreach (List<Spot> l in got) if (l != null) { if (all == null) all = new List<Spot>(); all.AddRange(l); } return all;
        }
        readonly HashSet<IntPtr> met = new HashSet<IntPtr>(); // the windows it already knows
        HashSet<IntPtr> old; // the ones that were open before the request, other than the one in front: they are the person's
        /// Of the same program, even when it works with more than one process: steam and steamwebhelper.
        /// The apps of the Store all live in one process: the same one does not mean the same program.
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        static bool Frame_(string app) { return app == "ApplicationFrameHost"; }
        static bool Kin(string a, string b) { if (Frame_(a) || Frame_(b)) return false; a = Talk.Plain(a ?? "").Replace(".exe", ""); b = Talk.Plain(b ?? "").Replace(".exe", ""); return a != "" && b != "" && (a == b || Math.Min(a.Length, b.Length) >= 4 && (a.StartsWith(b) || b.StartsWith(a))); }
        /// Which windows can be seen, from front to back. Only asks Windows, so it takes no time.
        public string Stage() { StringBuilder b = new StringBuilder(); foreach (Win w in Windows()) if (!IsIconic(w.H)) b.Append(w.H).Append(' '); return b.ToString(); }
        /// How much of a window is not under another one, from 0 to 1.
        static double Clear(Box b, List<Box> over) { int free = 0; for (int i = 0; i < 64; i++) { int x = b.L + (b.R - b.L) * (2 * (i % 8) + 1) / 16, y = b.T + (b.B - b.T) * (2 * (i / 8) + 1) / 16; if (!over.Exists(delegate(Box o) { return x >= o.L && x < o.R && y >= o.T && y < o.B; })) free++; } return free / 64.0; }
        sealed class Memo { public long At; public string Key; public List<Spot> Spots; public string Address = ""; } readonly Dictionary<IntPtr, Memo> memo = new Dictionary<IntPtr, Memo>();
        /// The other windows that can be seen, read together. One that did not change is only read again after a while, and one that takes long is left for the next look.
        void Around(Sight s, List<Win> all, int g, ref int n)
        {
            List<Box> over = new List<Box>(); List<KeyValuePair<Win, Sight>> l = new List<KeyValuePair<Win, Sight>>(); int deep = 0; foreach (Win w in all)
            {
                Box b; if (IsIconic(w.H) || !GetWindowRect(w.H, out b)) continue; int d = deep++; if (w.H == s.Window) { s.Deep = d; over.Add(b); continue; } double clear = Clear(b, over); over.Add(b); bool kin = Kin(w.App, s.App); if (old != null && old.Contains(w.H) && (!kin || Guard.Browser(w.App)) && !Guard.Names(w.App, w.Title)) continue; /* it was open before and the request does not talk about it: no button of it is offered, only its title */ if (clear < .12 || l.Count > 3 || w.Id == g && g != 0 || Guard.Shut(w.App, w.Title, null, never) != null) continue;
                Sight x = new Sight(); x.App = w.App; x.Title = w.Title; x.Window = w.H; x.Left = b.L; x.Top = b.T; x.Width = b.R - b.L; x.Height = b.B - b.T; x.Deep = d; x.Kin = Kin(w.App, s.App); l.Add(new KeyValuePair<Win, Sight>(w, x));
            }
            List<Thread> run = new List<Thread>(); foreach (KeyValuePair<Win, Sight> p in l)
            {
                Sight x = p.Value; string key = x.Title + x.Left + ":" + x.Top + ":" + x.Width + ":" + x.Height; Memo m; if (memo.TryGetValue(x.Window, out m) && m.Key == key && Environment.TickCount - m.At < (x.Kin ? 400 : 4000)) continue; Memo made = new Memo { Key = key, At = Environment.TickCount }; bool eyes = x.Kin; Thread t = new Thread(delegate()
                {
                    try
                    {
                        using (Pixels.Real()) { Begin(); List<Spot> found = new List<Spot>(); IUIAutomationElementArray a = ui.ElementFromHandle(x.Window).FindAllBuildCache(TreeScope.TreeScope_Descendants, wanted, ask); int many = Math.Min(900, a.Length); for (int i = 0; i < many; i++) { Spot q = Read(a.GetElement(i)); if (q == null) continue; if (q.Kind == "campo" && made.Address == "" && Guard.Browser(x.App) && !string.IsNullOrEmpty(q.Value) && Regex.IsMatch(Talk.Plain(q.Name), @"\b(?:enderec\w*|address|url|location)\b")) made.Address = q.Value; if (!q.Away && q.W > 1 && q.H > 1 && found.Count < 160) found.Add(q); }
                        if (eyes && found.FindAll(delegate(Spot q) { return q.Name != "" && q.W < x.Width * .9; }).Count < 6) using (Bitmap b = Shot(x.Window, x.Width, x.Height)) if (b != null) foreach (Spot q in Printed(b, x.Left, x.Top)) if (found.Count < 260) found.Add(q); made.Spots = found; lock (memo) memo[x.Window] = made; }
                    }
                    catch (COMException) { } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (ArgumentException) { } catch (IOException) { }
                }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start(); run.Add(t);
            }
            Stopwatch c = Stopwatch.StartNew(); foreach (Thread t in run) t.Join((int)Math.Max(1, 700 - c.ElapsedMilliseconds)); foreach (KeyValuePair<Win, Sight> p in l) { Sight x = p.Value; Memo m; lock (memo) if (!memo.TryGetValue(x.Window, out m)) m = null; if (m != null && Guard.Shut(x.App, x.Title, m.Address, never) != null) continue; if (m != null) foreach (Spot q in m.Spots) { q.Id = ++n; q.Of = x.Window; x.Spots.Add(q); } s.Sides.Add(x); }
        }
        /// Everything about places happens in real pixels, also with a different scale on each screen.
        public Sight Look() { using (Pixels.Real()) { Sight s = Look_(); main = s.Window; return s; } } IntPtr main; // the window in front in the last look: what has no window of its own written down is in it
        Sight Look_()
        {
            if (looks == 0) Wake(); Arrive(); Sight s = new Sight(); if (Locked()) { looks++; s.Shut = Lang.T("A tela está bloqueada, e assim eu não vejo nem mexo em nada. Desbloqueie o computador e me peça de novo."); s.Stuck = true; s.Title = ""; return s; } if (looks++ > 0 && back) { back = false; SetCursorPos(hover.X, hover.Y); Close_(hovered); hovered = new List<KeyValuePair<IntPtr, int>>(); } List<Win> all = Windows(); /* Windows hides the window of an app of the Store for a moment while it changes to it */ for (int i = 0; i < 15 && target != IntPtr.Zero && IsWindow(target) && !IsIconic(target) && !all.Exists(delegate(Win x) { return x.H == target; }); i++) { Thread.Sleep(100); all = Windows(); } Win born = target == IntPtr.Zero || met.Count == 0 ? null : all.Find(delegate(Win x) { return !met.Contains(x.H) && x.H != target && !IsIconic(x.H) && Kin(x.App, app); }); foreach (Win x in all) met.Add(x.H); if (born != null) target = born.H; IntPtr front = Root(GetForegroundWindow()); Win w = all.Find(delegate(Win x) { return x.H == front; }); if (w == null || target != IntPtr.Zero && w.H != target) { Win t = target == IntPtr.Zero ? null : all.Find(delegate(Win x) { return x.H == target; }); w = w != null && t != null && w.Id == t.Id && !Frame_(w.App) ? w : t ?? w; if (w != null && w == t && !Frame_(t.App)) { IntPtr pop = GetLastActivePopup(t.H); w = all.Find(delegate(Win x) { return x.H == pop; }) ?? t; } } if (w == null) w = all.Find(delegate(Win x) { return !IsIconic(x.H); }); if (w == null) { s.App = "Windows"; s.Title = Lang.T("Área de trabalho"); return s; }
            if (old == null) { old = new HashSet<IntPtr>(); foreach (Win x in all) if (x.H != w.H) old.Add(x.H); }
            target = w.H; app = s.App = w.App; s.Title = w.Title; s.Window = w.H; Box b; if (GetWindowRect(w.H, out b)) { s.Left = b.L; s.Top = b.T; s.Width = b.R - b.L; s.Height = b.B - b.T; Uncover(s); } int g = game == null ? 0 : game(); if (g != 0 && w.Id == g) { s.Shut = Lang.T("Tem um jogo na frente. Em jogo eu só repito o que você me ensinar nele."); s.Stuck = true; s.Title = ""; return s; }
            foreach (Win x in all) if (x.H != w.H && s.Others.Count < 8 && Guard.Shut(x.App, x.Title, null, never) == null && x.Id != g) s.Others.Add(Spot.Short(x.Title, 60)); s.Shut = Guard.Shut(w.App, w.Title, null, never); if (s.Shut != null) { s.Meant = Yonder.Meant(Guard.Asked, w.App, w.Title); s.Title = ""; return s; } /* of its title only this is kept: whether the request is about it */
            List<IntPtr> roots = new List<IntPtr> { w.H }; EnumWindows(delegate(IntPtr h, IntPtr l) { int id; if (h == w.H || !IsWindowVisible(h) || roots.Count > 3) return true; GetWindowThreadProcessId(h, out id); Box q; if (id == w.Id && GetWindowRect(h, out q) && q.R - q.L > 30 && q.B - q.T > 20 && Title(h) == "") roots.Insert(1, h); return true; }, IntPtr.Zero); // open menus are windows of their own
            List<Spot> found = Tree(roots, Areas && !Guard.Browser(app), 5000); if (found == null) { if (Guard.Browser(app)) return s; /* without the address nobody knows whether the page is private */ found = new List<Spot>(); /* its letters can still be read from the picture */ } Clean(found, s); if (Areas) Sheet_(found, s);
            int n = 0; string last = null; foreach (Spot p in found)
            {
                if (p.Kind == "texto" && s.Texts.Count < 1500 && !string.IsNullOrEmpty(p.Name)) s.Texts.Add(p.Name.Replace('\n', ' '));
                if (p.Kind == "texto" && p.Name == last) continue; last = p.Name; if (p.Kind == "campo" && s.Address == "" && Guard.Browser(app) && !string.IsNullOrEmpty(p.Value) && Regex.IsMatch(Talk.Plain(p.Name), @"\b(?:enderec\w*|address|url|location)\b")) s.Address = p.Value;
                if (!p.Away && p.W > 1 && p.H > 1) { p.Id = ++n; s.Spots.Add(p); if (n >= 1200) break; } else if (s.Rest.Count < 1500 && p.Kind != "texto") s.Rest.Add(p);
            }
            s.Shut = Guard.Shut(w.App, w.Title, s.Address, never); if (s.Shut != null) { s.Meant = Yonder.Meant(Guard.Asked, w.App, w.Title + " " + Guard.Site(Guard.Host(s.Address)).Split('.')[0]); s.Spots.Clear(); s.Rest.Clear(); s.Texts.Clear(); s.Title = s.Address = ""; } else if (s.Spots.FindAll(delegate(Spot x) { return x.Name != "" && !Regex.IsMatch(Talk.Plain(x.Name), "^(?:minimiz\\w*|maximiz\\w*|restaur\\w*|restore|fechar|close|sistema|system)$"); }).Count < 6 && !IsIconic(w.H) || !IsIconic(w.H) && Runner.Accounts(s) && Which.Row(s).Count < 2) Letters(s, w.H, ref n); /* the photos of the accounts are only in the picture */ if (s.Shut == null) { Around(s, all, g, ref n); s.Others.RemoveAll(delegate(string o) { return s.Sides.Exists(delegate(Sight x) { return Spot.Short(x.Title, 60) == o; }); }); } return s;
        }
        // ---- programs that describe nothing: Windows reads the letters of their window, on this computer
        string seen; List<Spot> letters;
        void Letters(Sight s, IntPtr h, ref int n)
        {
            using (Bitmap b = Shot(h, s.Width, s.Height)) { if (b == null) return; string now = h + ":" + s.Left + ":" + s.Top + ":" + Print(b); if (now != seen) { List<Spot> l; try { l = Printed(b, s.Left, s.Top); } catch (IOException) { return; } foreach (Rectangle r in Shapes(b)) { Rectangle at = r; at.Offset(s.Left, s.Top); if (l.Count > 600 || l.Exists(delegate(Spot x) { Rectangle c = Rectangle.Intersect(at, new Rectangle(x.X, x.Y, x.W, x.H)); return x.Kind == "escrito" && c.Width * c.Height > .25 * Math.Min(at.Width * at.Height, x.W * x.H); })) continue; l.Add(new Spot { Kind = "imagem", X = at.X, Y = at.Y, W = at.Width, H = at.Height, Mark = "sem nome" }); } letters = l; seen = now; } } foreach (Spot p in letters) { Spot was = s.Spots.Find(delegate(Spot x) { return x.Name != "" && Talk.Plain(x.Name) == Talk.Plain(p.Name); }); if (was != null) continue; p.Id = ++n; s.Spots.Add(p); s.Read = true; if (n > 400) break; }
        }
        /// A few points of the picture, enough to know that it changed.
        static string Print(Bitmap b) { long v = 17; BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); try { byte[] row = new byte[b.Width * 3]; for (int y = 2; y < b.Height; y += 5) { Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length); for (int i = 0; i < row.Length; i += 13) v = v * 31 + row[i]; } } finally { b.UnlockBits(d); } return v.ToString("x"); }
        /// Small letters are read twice as large.
        internal static List<Spot> Printed(Bitmap b, int left, int top)
        {
            double k = Math.Max(b.Width, b.Height) <= 1300 ? 2 : 1; byte[] bytes; using (Bitmap big = new Bitmap((int)(b.Width * k), (int)(b.Height * k), PixelFormat.Format24bppRgb)) using (Graphics g = Graphics.FromImage(big)) using (MemoryStream m = new MemoryStream()) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, big.Width, big.Height); big.Save(m, ImageFormat.Bmp); bytes = m.ToArray(); }
            List<Spot> l = new List<Spot>(); foreach (List<KeyValuePair<string, RectangleF>> line in Papers.Printed(bytes)) { Spot p = null; float end = 0; foreach (KeyValuePair<string, RectangleF> w in line) { RectangleF r = w.Value; if (p != null && r.X - end > r.Height * 1.1) p = null; int x = left + (int)(r.X / k), y = top + (int)(r.Y / k), x2 = left + (int)Math.Ceiling(r.Right / k), y2 = top + (int)Math.Ceiling(r.Bottom / k); if (p == null) { p = new Spot(); p.Kind = "escrito"; p.Name = w.Key; p.X = x; p.Y = y; p.W = x2 - x; p.H = y2 - y; l.Add(p); } else { p.Name += " " + w.Key; int right = Math.Max(p.X + p.W, x2), low = Math.Max(p.Y + p.H, y2); p.Y = Math.Min(p.Y, y); p.W = right - p.X; p.H = low - p.Y; } end = r.Right; } } return l;
        }
        /// Pictures and icons of a window that describes nothing: groups of sharp points the size of something that can be clicked. What is blurred is background.
        internal static List<Rectangle> Shapes(Bitmap b)
        {
            const int C = 10; int cw = b.Width / C, ch = b.Height / C; List<Rectangle> l = new List<Rectangle>(); if (cw < 4 || ch < 4) return l; bool[] sharp = new bool[cw * ch]; BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); try
            {
                byte[] row = new byte[b.Width * 3], up = new byte[b.Width * 3]; int[] n = new int[cw * ch]; for (int y = 0; y < ch * C; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length); for (int x = 1; x < cw * C; x++) { int i = x * 3, v = row[i] * 29 + row[i + 1] * 150 + row[i + 2] * 77 >> 8, a = row[i - 3] * 29 + row[i - 2] * 150 + row[i - 1] * 77 >> 8, o = y == 0 ? v : up[i] * 29 + up[i + 1] * 150 + up[i + 2] * 77 >> 8; if (Math.Abs(v - a) > 22 || Math.Abs(v - o) > 22) n[y / C * cw + x / C]++; }
                    byte[] t = up; up = row; row = t;
                }
                for (int i = 0; i < n.Length; i++) sharp[i] = n[i] >= 4;
            }
            finally { b.UnlockBits(d); }
            Stack<int> next = new Stack<int>(); for (int i = 0; i < sharp.Length; i++)
            {
                if (!sharp[i]) continue; int x1 = cw, y1 = ch, x2 = 0, y2 = 0; sharp[i] = false; next.Push(i); while (next.Count > 0) { int k = next.Pop(), x = k % cw, y = k / cw; x1 = Math.Min(x1, x); x2 = Math.Max(x2, x); y1 = Math.Min(y1, y); y2 = Math.Max(y2, y); for (int q = -1; q < 2; q++) for (int p = -1; p < 2; p++) { int u = x + p, w = y + q; if (u < 0 || w < 0 || u >= cw || w >= ch || !sharp[w * cw + u]) continue; sharp[w * cw + u] = false; next.Push(w * cw + u); } }
                Rectangle r = new Rectangle(x1 * C, y1 * C, (x2 - x1 + 1) * C, (y2 - y1 + 1) * C); double wide = (double)r.Width / r.Height; if (r.Width >= 20 && r.Height >= 20 && r.Width <= 320 && r.Height <= 320 && wide > .35 && wide < 2.9) l.Add(r);
            }
            return l;
        }
        static readonly Dictionary<IntPtr, int> dumb = new Dictionary<IntPtr, int>(); // windows that did not draw themselves in time, and when
        /// The window draws itself, and one that is stuck never finishes: it gets two seconds and a half, and is left alone for a while after that.
        internal static Bitmap Shot(IntPtr h, int wide, int high)
        {
            if (h == IntPtr.Zero || wide < 50 || high < 50) return null;
            return Shroud.Over(h, System.Drawing.Point.Empty, delegate { return Drawn(h, delegate { Bitmap b = new Bitmap(wide, high, PixelFormat.Format24bppRgb); using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); bool ok; try { ok = PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); } if (ok) return b; } b.Dispose(); return null; }, 2500); });
        }
        static readonly HashSet<IntPtr> stuck = new HashSet<IntPtr>(); // still at it: asking again would leave one more thread, with one more picture, waiting for the same window
        internal static Bitmap Drawn(IntPtr h, Func<Bitmap> draw, int ms)
        {
            int when; lock (dumb) if (stuck.Contains(h) || dumb.TryGetValue(h, out when) && Environment.TickCount - when < 10000) return null; bool over = false, late = false;
            Bitmap got = Try<Bitmap>(delegate { Bitmap b = null; try { b = draw(); } catch (ExternalException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } lock (dumb) { over = true; if (!late) return b; stuck.Remove(h); } if (b != null) b.Dispose(); return null; }, ms); lock (dumb) { if (over) dumb.Remove(h); else { late = true; stuck.Add(h); dumb[h] = Environment.TickCount; } } return got;
        }
        // ---- looking while the user teaches
        /// The window in front in few words. Shell: the taskbar or the Start menu; Mine: the bar of the agent; Name: how the Start menu calls the program.
        internal sealed class Glance { public IntPtr Window; public string App, Title, Shut, Name; public bool Shell, Mine, Browser; public int Left, Top, Width, Height; }
        readonly Dictionary<string, string> called = new Dictionary<string, string>();
        internal Glance Peek() { using (Pixels.Real()) return Peek_(); }
        Glance Peek_()
        {
            IntPtr h = Root(GetForegroundWindow()); if (h == IntPtr.Zero) return null; int id; GetWindowThreadProcessId(h, out id); Glance g = new Glance(); g.Window = h; if (id == mine) { g.Mine = true; return g; } g.App = Name(id); g.Title = Title(h); if (g.App == "BoxBox") { g.Mine = true; return g; } if (Regex.IsMatch(g.App, "^(?:StartMenuExperienceHost|SearchHost|SearchApp|ShellExperienceHost|ShellHost|TextInputHost|LockApp)$") || g.App == "explorer" && (g.Title == "" || g.Title == "Program Manager")) { g.Shell = true; return g; }
            int play = game == null ? 0 : game(); g.Shut = play != 0 && play == id ? Lang.T("o jogo") : Guard.Shut(g.App, g.Title, null, never) != null ? Lang.T("uma janela de banco, senha ou segurança") : null; if (g.Shut != null) return g; g.Browser = Guard.Browser(g.App); Box b; if (GetWindowRect(h, out b)) { g.Left = b.L; g.Top = b.T; g.Width = b.R - b.L; g.Height = b.B - b.T; }
            string key = g.App + "|" + (g.App == "ApplicationFrameHost" ? g.Title : ""); string n; if (!called.TryGetValue(key, out n)) { string end = g.Title.Contains(" - ") ? g.Title.Substring(g.Title.LastIndexOf(" - ") + 3) : g.Title.Contains(" – ") ? g.Title.Substring(g.Title.LastIndexOf(" – ") + 3) : g.Title; string[] a = g.App == "explorer" ? null : Exact(end) ?? Exact(g.App); n = a == null ? null : a[0]; called[key] = n; } g.Name = n; return g;
        }
        static string[] Exact(string name) { string[] a = Apps.Find(name); return a != null && Talk.Plain(a[0]).Contains(Talk.Plain(name).Trim()) ? a : null; }
        internal bool Closed(Glance g, string address) { return Guard.Shut(g.App, g.Title, address, never) != null; }
        /// What is under the mouse, or the button that holds it: a page answers with the text inside of it.
        internal Spot Under(int x, int y) { using (Pixels.Real()) return Under_(x, y); }
        Spot Under_(int x, int y)
        {
            At p = new At(); p.X = x; p.Y = y; int id; IntPtr h = Root(WindowFromPoint(p)); GetWindowThreadProcessId(h, out id); string owner = Name(id); if (id == mine || owner == "BoxBox" || owner == "explorer" && Title(h) == "" || owner == "StartMenuExperienceHost" || owner == "SearchHost") { Spot s = new Spot(); s.Shell = true; return s; }
            return Try<Spot>(delegate { Begin(); tagPOINT q = new tagPOINT(); q.x = x; q.y = y; IUIAutomationElement e = ui.ElementFromPointBuildCache(q, ask); Spot text = null; for (int i = 0; i < 6 && e != null; i++) { Spot s = Read(e); if (s != null && s.Kind != "texto" && (s.Name != "" || s.Secret)) return s; if (s != null && text == null && s.Name != "" && s.Name.Length < 90) text = s; e = ui.ControlViewWalker.GetParentElementBuildCache(e, ask); } return text; }, 700);
        }
        internal Spot Focus() { return Try<Spot>(delegate { Begin(); IUIAutomationElement e = ui.GetFocusedElementBuildCache(ask); return e == null || e.CachedControlType != 50004 && e.CachedControlType != 50030 && e.CachedControlType != 50003 ? null : Read(e); }, 500); }
        internal bool Same(object a, object b) { IUIAutomationElement x = a as IUIAutomationElement, y = b as IUIAutomationElement; if (x == null || y == null) return false; object r = Try<object>(delegate { return ui.CompareElements(x, y) != 0 ? "sim" : null; }, 400); return r != null; }
        internal string Value(object of) { IUIAutomationElement e = of as IUIAutomationElement; return e == null ? null : Try<string>(delegate { if (Shroud.Hides(e)) return null; IUIAutomationValuePattern v = e.GetCurrentPattern(Value_) as IUIAutomationValuePattern; return v == null ? null : v.CurrentValue ?? ""; }, 500); }
        internal bool Focused(object of) { IUIAutomationElement e = of as IUIAutomationElement; return e != null && Try<object>(delegate { return e.CurrentHasKeyboardFocus != 0 ? "sim" : null; }, 400) != null; }
        internal object AddressBar(IntPtr h) { return Try<object>(delegate { Begin(); IUIAutomationElementArray a = ui.ElementFromHandle(h).FindAllBuildCache(TreeScope.TreeScope_Descendants, ui.CreatePropertyCondition(Kind, 50004), ask); for (int i = 0; i < Math.Min(60, a.Length); i++) { IUIAutomationElement e = a.GetElement(i); if (Regex.IsMatch(Talk.Plain(e.CachedName ?? ""), @"\b(?:enderec\w*|address|url|location)\b")) return e; } return null; }, 2500); }
        static Spot Read(IUIAutomationElement e)
        {
            try
            {
                Spot p = new Spot(); string kind; if (!kinds.TryGetValue(e.CachedControlType, out kind)) return null; p.Kind = kind; p.Thing = e; p.Name = e.CachedName ?? ""; if (p.Name == "") p.Name = e.CachedHelpText ?? ""; if (kind == "texto") { if (p.Name.Trim() == "") return null; } else p.Secret = e.CachedIsPassword != 0;
                p.Off = e.CachedIsEnabled == 0; p.Away = e.CachedIsOffscreen != 0; tagRECT r = e.CachedBoundingRectangle; p.X = r.left; p.Y = r.top; p.W = r.right - r.left; p.H = r.bottom - r.top; if (Shroud.Count > 0 && Shroud.Hides(new Rectangle(p.X, p.Y, p.W, p.H), kind == "campo" || kind == "controle" ? (Func<string>)delegate { return Doorstep.Id(e); } : null)) { if (kind == "texto") return null; p.Secret = true; } if (kind == "texto") return p; IUIAutomationValuePattern v = p.Secret || kind == "botão" ? null : Way<IUIAutomationValuePattern>(e, Value_); if (kind == "link") { if (v != null) p.Url = v.CachedValue; v = null; } if (v != null) { if (kind == "página" && v.CachedIsReadOnly == 0) p.Kind = "campo"; if (p.Kind == "campo" || kind == "lista" || kind == "controle") p.Value = v.CachedValue; } if (p.Kind == "página") return null;
                if (kind == "caixa" || kind == "botão") { IUIAutomationTogglePattern t = Way<IUIAutomationTogglePattern>(e, Toggle_); if (t != null) { p.Mark = t.CachedToggleState == ToggleState.ToggleState_On ? "marcada" : "desmarcada"; return p; } } IUIAutomationSelectionItemPattern s = Way<IUIAutomationSelectionItemPattern>(e, Select_); if (s != null && s.CachedIsSelected != 0) { p.Mark = "selecionado"; return p; } IUIAutomationExpandCollapsePattern x = Way<IUIAutomationExpandCollapsePattern>(e, Expand_); if (x != null && x.CachedExpandCollapseState == ExpandCollapseState.ExpandCollapseState_Expanded) p.Mark = "aberto"; return p;
            }
            catch (COMException) { return null; } catch (InvalidOperationException) { return null; } catch (ArgumentException) { return null; }
        }
        /// A program for drawing that says the size of its sheet ("1152 × 648px") but does not describe where it is, like the Paint of Windows 10: the sheet is looked for, by its edges, in the photo of the largest window inside it.
        void Sheet_(List<Spot> l, Sight s)
        {
            if (s.Window == IntPtr.Zero || l.Exists(delegate(Spot p) { return p.Kind == "área"; })) return; Size sheet = Size.Empty; double zoom = 1; foreach (Spot p in l) { if (sheet.IsEmpty) sheet = Told_(p.Name); Match m = Regex.Match(p.Value ?? "", @"^(\d{1,4})\s?%$"); if (m.Success) zoom = int.Parse(m.Groups[1].Value) / 100.0; } if (sheet.IsEmpty || zoom <= 0) return; sheet = new Size((int)Math.Round(sheet.Width * zoom), (int)Math.Round(sheet.Height * zoom));
            Rectangle all = new Rectangle(s.Left, s.Top, s.Width, s.Height), view = Rectangle.Empty; EnumChildWindows(s.Window, delegate(IntPtr h, IntPtr x) { Box b; if (IsWindowVisible(h) && GetWindowRect(h, out b)) { Rectangle r = Rectangle.FromLTRB(b.L, b.T, b.R, b.B); if (all.Contains(r) && r.Width > sheet.Width && r.Height > sheet.Height && (long)r.Width * r.Height > (long)view.Width * view.Height) view = r; } return true; }, IntPtr.Zero);
            if (view.IsEmpty || sheet.Width < 100 || sheet.Height < 60) return; Rectangle at; using (Bitmap b = Grab(view)) at = b == null ? Rectangle.Empty : Laid(b, sheet); if (!at.IsEmpty) l.Add(new Spot { Kind = "área", Name = "espaço livre", X = view.X + at.X, Y = view.Y + at.Y, W = at.Width, H = at.Height });
        }
        [DllImport("user32")] static extern bool EnumChildWindows(IntPtr h, Each e, IntPtr l);
        internal static Size Told_(string name) { Match m = Regex.Match(name ?? "", @"^\D{0,20}?(\d{2,5})\W{1,4}?[x×]\W{0,4}?(\d{2,5})\W{0,4}px\W*$"); return m.Success ? new Size(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : Size.Empty; }
        /// Where a sheet of this size lies in the photo: the two edges, at that distance from each other, where the color changes along most of it. Empty when it is not clear.
        internal static Rectangle Laid(Bitmap b, Size sheet)
        {
            int x = Edge_(b, sheet.Width, true), y = Edge_(b, sheet.Height, false); return x < 0 || y < 0 ? Rectangle.Empty : new Rectangle(x, y, sheet.Width, sheet.Height);
        }
        static int Edge_(Bitmap b, int size, bool across)
        {
            const int N = 48; int wide = across ? b.Width : b.Height, tall = across ? b.Height : b.Width, best = -1, most = N * 4 / 10; Func<int, int, Color> at = delegate(int i, int k) { return across ? b.GetPixel(i, k) : b.GetPixel(k, i); };
            for (int o = 1; o + size < wide; o++) { int n = 0; for (int i = 0; i < N; i++) { int k = (int)((i + .5) * tall / N); if (at(o - 1, k) != at(o, k) && at(o + size - 1, k) != at(o + size, k)) n++; } if (n > most) { most = n; best = o; } } return best;
        }
        /// Of all the groups of a window, only the one that is an empty place: large, and with almost nothing to press inside.
        internal static void Clean(List<Spot> l, Sight s)
        {
            List<Spot> no = l.FindAll(delegate(Spot p) { return p.Kind == "área"; }); if (no.Count == 0) return; Spot best = null; foreach (Spot p in no) { if (p.Away || (long)p.W * p.H * 6 < (long)s.Width * s.Height || p.H * 4 < s.Height) continue; int inside = 0; foreach (Spot x in l) if (x.Kind != "área" && x.Kind != "texto" && !x.Away && x.W > 1 && x.X >= p.X && x.Y >= p.Y && x.X + x.W <= p.X + p.W && x.Y + x.H <= p.Y + p.H) inside++; if (inside < 4 && (best == null || (p.Name != "") != (best.Name != "") ? best == null || p.Name != "" : (long)p.W * p.H > (long)best.W * best.H)) best = p; }
            l.RemoveAll(delegate(Spot p) { return p.Kind == "área" && p != best; }); if (best != null && best.Name == "") best.Name = "espaço livre";
        }
        /// The mouse down, along the line, and up again, once for each stroke. On a sheet a stroke only counts when the sheet changed all along its way: a dot where it began is not a stroke.
        string Ink(Step s, Sight w)
        {
            if (s.Ink == null || s.Ink.Count == 0) return Lang.T("Isso eu não sei fazer."); bool look = s.Verb == "desenhar", sheet = look || Mixer(w) != null || Sketch.Tool(w, new HashSet<string>()) != null; if (sheet && s.Ink.TrueForAll(delegate(List<Point> k) { return Sketch.Still(k); })) return Sketch.Dot;
            Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); foreach (List<Point> k in s.Ink) if (!Shows(k[0].X, k[0].Y, w) || !Shows(k[k.Count - 1].X, k[k.Count - 1].Y, w)) return Lang.T("Tem outra janela na frente."); Rectangle at = Sketch.Around(s.Ink); At was; GetCursorPos(out was);
            timeBeginPeriod(1); try
            {
                using (Bitmap before = look ? Grab(at) : null)
                {
                    int n = 0; foreach (List<Point> k in s.Ink)
                    {
                        List<List<Point>> one = new List<List<Point>> { k }; Rectangle box = Sketch.Around(one); for (int turn = 0; turn < 2; turn++)
                        {
                            if (Halt()) return null; if (n > 0 && (!Shows(k[0].X, k[0].Y, w) || Root(GetForegroundWindow()) != Root(w.Window))) return Lang.T("Tem outra janela na frente."); using (Bitmap had = sheet && !Sketch.Still(k) ? Grab(box) : null)
                            {
                                if (!Stroke(k, look, turn > 0)) return Refused; n++; if (had == null || Halt()) break; double hit = 0, spill = 0; for (int i = 0; i < 12 && hit < .5; i++) { Thread.Sleep(25); using (Bitmap now = Grab(box)) { if (now == null) { hit = 1; break; } Sketch.Judge(had, now, one, box.Location, out hit, out spill); } }
                                Clocked("traço " + n + ", " + k.Count + " pontos, " + (hit * 100).ToString("0") + "% na folha, fora " + (spill * 100).ToString("0") + "%"); if (hit >= .5) break; if (turn > 0) return Sketch.Blank;
                            }
                        }
                    }
                    if (!look || Halt()) return null; Thread.Sleep(150); using (Bitmap after = Grab(at)) { if (before == null || after == null) return null; double all, out_; Sketch.Judge(before, after, s.Ink, at.Location, out all, out out_); return out_ > .6 ? Sketch.Flood : all < .5 ? Sketch.Blank : null; }
                }
            }
            finally { timeEndPeriod(1); SetCursorPos(was.X, was.Y); }
        }
        /// slow: some programs lose what comes too soon after the button goes down.
        bool Stroke(List<Point> k, bool look, bool slow)
        {
            Glide(k[0].X, k[0].Y); Thread.Sleep(slow ? 80 : 25); bool other = Swapped; Input down = new Input(), up = new Input(); down.MouseFlags = Fingers.Flag(false, false, other); up.MouseFlags = Fingers.Flag(false, true, other); if (!Send(new Input[] { down })) return false; try { Thread.Sleep(slow ? 90 : 30); foreach (Point p in k) { if (Halt()) break; Glide(p.X, p.Y); Thread.Sleep(slow ? 6 : 2); } if (!look && Halt()) Glide(k[0].X, k[0].Y); /* what was taken goes back */ Thread.Sleep(look ? 25 : 160); } finally { Free(new Input[] { up }); } Thread.Sleep(20); return true;
        }
        static Bitmap Grab(Rectangle r) { return Shroud.Over(IntPtr.Zero, r.Location, delegate { return Grab_(r); }); }
        static Bitmap Grab_(Rectangle r) { Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb); try { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, System.Drawing.Point.Empty, r.Size); return b; } catch (System.ComponentModel.Win32Exception) { b.Dispose(); return null; } }
        [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint how);
        /// The windows of the agent itself, like its bar and the light around the screen, do not show up in the picture.
        static Bitmap Clean_(Rectangle r)
        {
            List<IntPtr> own = new List<IntPtr>(); int me; using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess()) me = p.Id; EnumWindows(delegate(IntPtr h, IntPtr l) { int id; if (IsWindowVisible(h)) { GetWindowThreadProcessId(h, out id); if (id == me && SetWindowDisplayAffinity(h, 0x11)) own.Add(h); } return true; }, IntPtr.Zero);
            try { if (own.Count > 0) Thread.Sleep(90); return Grab(r); } finally { foreach (IntPtr h in own) SetWindowDisplayAffinity(h, 0); }
        }
        /// The sheet as it is now, for who draws to look at before touching it. null when it cannot be seen.
        internal Bitmap Page(Sight w, Rectangle r) { if (r.Width < 40 || r.Height < 40 || w == null || !Front(w.Window)) return null; Thread.Sleep(150); using (Pixels.Real()) return Clean_(r); }
        public string Snap(Sight w, bool whole) { using (Pixels.Real()) return Snap_(w, whole); }
        string Snap_(Sight w, bool whole)
        {
            try
            {
                IntPtr h = w == null ? IntPtr.Zero : w.Window; using (Bitmap b = (whole ? null : Shot(h, w.Width, w.Height)) ?? Clean_(whole || w == null || w.Width < 50 ? (h == IntPtr.Zero ? Pixels.Screen(0, 0, false) : System.Windows.Forms.Screen.FromHandle(h).Bounds) : new Rectangle(w.Left, w.Top, w.Width, w.Height))) { if (b == null) return null; string f = BoxBox.Snap.Next(DateTime.Now); b.Save(f, ImageFormat.Png); return f; }
            }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ExternalException) { return null; }
        }
        /// The window as an image, only asked for when it describes nothing and the user allowed it.
        public byte[] Picture(Sight w) { using (Pixels.Real()) using (Bitmap b = Whole(w)) return b == null ? null : Jpeg(b, new Rectangle(0, 0, b.Width, b.Height), Native.Now ? Math.Min(2.5, (double)Native.Wide / Math.Max(b.Width, b.Height)) : Math.Min(1, 1280.0 / Math.Max(b.Width, b.Height))); }
        /// A piece of that same picture, as large as it can be seen. tile: in thousandths of it.
        internal byte[] Close(Sight w, Rectangle tile) { using (Pixels.Real()) using (Bitmap b = Whole(w)) { if (b == null) return null; Rectangle part = Near.Part(tile, b.Width, b.Height); return part.Width < 20 || part.Height < 20 ? null : Jpeg(b, part, Math.Min(2, 1280.0 / Math.Max(part.Width, part.Height))); } }
        static Bitmap Whole(Sight w) { w.Frame = null; if (w.Shut != null) return null; return (w.Sides.Count > 0 ? Scene(w) : null) ?? Shot(w.Window, w.Width, w.Height); }
        static byte[] Jpeg(Bitmap b, Rectangle part, double k) { using (Bitmap s = new Bitmap(Math.Max(1, (int)(part.Width * k)), Math.Max(1, (int)(part.Height * k)), PixelFormat.Format24bppRgb)) using (Graphics g = Graphics.FromImage(s)) using (MemoryStream m = new MemoryStream()) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(b, new Rectangle(0, 0, s.Width, s.Height), part, GraphicsUnit.Pixel); s.Save(m, ImageFormat.Jpeg); return m.ToArray(); } }

        /// The screen with only the windows it may see: each one is drawn on its own, so a private one never gets in, and its place stays black.
        static Bitmap Scene(Sight w)
        {
            List<Sight> all = new List<Sight>(w.Sides); all.Add(w); all.Sort(delegate(Sight a, Sight b) { return b.Deep.CompareTo(a.Deep); }); Rectangle r = Rectangle.Empty; foreach (Sight s in all) { Rectangle q = new Rectangle(s.Left, s.Top, s.Width, s.Height); r = r.IsEmpty ? q : Rectangle.Union(r, q); } r.Intersect(System.Windows.Forms.SystemInformation.VirtualScreen); if (r.Width < 60 || r.Height < 60) return null;
            Bitmap whole = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb); bool main = false; using (Graphics g = Graphics.FromImage(whole)) foreach (Sight s in all) using (Bitmap one = Shot(s.Window, s.Width, s.Height)) { if (one == null) { using (SolidBrush no = new SolidBrush(Color.Black)) g.FillRectangle(no, s.Left - r.X, s.Top - r.Y, s.Width, s.Height); continue; } main |= s == w; g.DrawImageUnscaled(one, s.Left - r.X, s.Top - r.Y); } if (!main) { whole.Dispose(); return null; } w.Frame = new int[] { r.X, r.Y, r.Width, r.Height }; return whole;
        }

        // ---- doing
        static readonly string Refused = Lang.T("O Windows não deixou: essa janela foi aberta como administrador.");
        /// Does one step. When the user is working in another window, it gets their attention back right after.
        public string Act(Step s, Spot at, Sight w) { using (Pixels.Real()) return Act_(s, at, w); }
        string Act_(Step s, Spot at, Sight w)
        {
            if (pending != null && s.Verb != "abrir" && s.Verb != "janela" && s.Verb != "passar" && s.Verb != "rolar") return Lang.T("A janela do que eu abri ainda não apareceu, então não mexi em outra no lugar dela."); if (w != null && s.Verb != "abrir" && s.Verb != "janela" && Rank.Above(w.Window)) return Rank.High; if (w != null && w.Window != IntPtr.Zero && w.Window != target && s.Verb != "abrir" && s.Verb != "janela") { target = w.Window; app = w.App; } IntPtr front = Root(GetForegroundWindow()); int id, own; GetWindowThreadProcessId(front, out id); GetWindowThreadProcessId(target, out own); bool theirs = w != null && target != IntPtr.Zero && front != IntPtr.Zero && id != own && id != mine && s.Verb != "abrir" && s.Verb != "janela"; Before(s, at, w); string r = Do(s, at, w); if (theirs && Root(GetForegroundWindow()) == Root(target)) { Thread.Sleep(60); Front(front); } return r;
        }
        // ---- looking from near, before and after
        Bitmap around; Rectangle spot;
        /// The picture around what is about to be clicked, kept until the next one.
        void Before(Step s, Spot at, Sight w)
        {
            if (around != null) { around.Dispose(); around = null; } if (w == null || s.Verb != "clicar" && s.Verb != "duplo" && s.Verb != "ponto") return; int x, y; Rectangle r; if (at != null && at.W > 1 && at.H > 1) r = new Rectangle(at.X, at.Y, at.W, at.H); else if (Point(s, at, w, out x, out y)) r = new Rectangle(x, y, 1, 1); else return;
            r.Inflate(Math.Max(30, (260 - r.Width) / 2), Math.Max(30, (180 - r.Height) / 2)); r.Intersect(new Rectangle(w.Left, w.Top, w.Width, w.Height)); r.Intersect(new Rectangle(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79))); if (r.Width < 20 || r.Height < 20) return; spot = r; around = Grab(r);
        }
        /// Did anything change there, as eyes would see it? null: there is nothing to compare with.
        internal bool? Stirred() { if (around == null) return null; using (Pixels.Real()) using (Bitmap now = Grab(spot)) return now == null ? (bool?)null : Differs(around, now); }
        /// A caret or a thin frame of focus is not a change; a tick, a color or a text is.
        internal static bool Differs(Bitmap a, Bitmap b) { int n = 0, all = 0; for (int y = 0; y < a.Height; y += 2) for (int x = 0; x < a.Width; x += 2) { Color p = a.GetPixel(x, y), q = b.GetPixel(x, y); all++; if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 60) n++; } return n > Math.Max(12, all / 200); }
        string Do(Step s, Spot at, Sight w)
        {
            switch (s.Verb)
            {
                case "abrir": return Open(s.Target == "ms-settings:system" ? "ms-settings:about" : s.Target); case "janela": return Go(s.Target); case "clicar": return Click(at, 1, false); case "duplo": return Click(at, 2, false); case "direito": return Click(at, 1, true); case "somar": return More(at, 17); case "ate": return More(at, 16); case "escrever": coded = s.Code; try { return Write(at, s.Text); } finally { coded = false; }
                case "tecla": { List<int[]> k = Strokes.Parse(Strokes.Bare(s.Target)); int held_ = Strokes.Held(s.Target); if (k == null) return Lang.T("Não conheço a tecla ") + s.Target + "."; Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); if (held_ > 0) return k.Count > 1 ? Lang.T("Só seguro uma tecla ou um atalho por vez.") : Hold(k[0], held_, w.Window); foreach (int[] c in k) { if (!Down(c)) return Refused; Thread.Sleep(30); } return null; }
                case "rolar": { Match m = Regex.Match(s.Target, @"^(baixo|cima)(?:\s+(\d+))?"); if (!m.Success) return Lang.T("Rolar para onde?"); if (Root(GetForegroundWindow()) != Root(w.Window) && Slide(w.Window, m.Groups[1].Value == "baixo", m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 3)) return null; Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); int n = m.Groups[2].Success ? Math.Max(1, Math.Min(10, int.Parse(m.Groups[2].Value))) : 3; At was; GetCursorPos(out was); At c = new At(); c.X = w.Left + w.Width / 2; c.Y = w.Top + w.Height / 2; List<KeyValuePair<IntPtr, int>> apart = Part(w.Window, c.X, c.Y); if (Root(WindowFromPoint(c)) != Root(w.Window)) { Close_(apart); return Lang.T("A janela está coberta por outra."); } SetCursorPos(c.X, c.Y); Input i = new Input(); i.MouseFlags = 0x800; i.Data = (m.Groups[1].Value == "baixo" ? -120 : 120) * n; bool ok = Send(new Input[] { i }); Thread.Sleep(20); SetCursorPos(was.X, was.Y); Close_(apart); return ok ? null : Refused; }
                case "ponto": { int x, y; if (!Point(s, null, w, out x, out y)) return Lang.T("Esse ponto não existe."); return Tap(w.Window, x, y, s.Target.StartsWith("duplo") ? 2 : 1, s.Target.StartsWith("direito")); }
                case "passar": { int x, y; if (at == null || !Point(s, at, w, out x, out y)) return Gone; Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); if (!Shows(x, y, w)) return Lang.T("Tem outra janela na frente desse ponto."); Close_(hovered); hovered = Part(w.Window, x, y); List<KeyValuePair<IntPtr, int>> mine_ = hovered; if (mine_.Count > 0) ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(6000); Close_(mine_); }); /* even when there is no next look */ At was; GetCursorPos(out was); SetCursorPos(x - 1, y); Send(new Input[] { Moved() }); SetCursorPos(x, y); Send(new Input[] { Moved() }); Thread.Sleep(900); hover = was; back = true; return null; }
                case "arrastar": return Drag(s, at, w); case "desenhar": case "tracar": return Ink(s, w); case "pintar": return s.Coat == null || s.Plan == null ? Lang.T("Isso eu não sei fazer.") : Coat_(s, w);
            }
            return Lang.T("Isso eu não sei fazer.");
        }
        /// Scrolls a window that is behind the others, without the mouse and without bringing it to the front: the user goes on with what they were doing. false when the window does not offer it, or when nothing moved.
        internal bool Slide(IntPtr window, bool down, int notches)
        {
            return Try<string>(delegate
            {
                Begin(); IUIAutomationElement top = ui.ElementFromHandle(window); if (top == null) return null; IUIAutomationElementArray all = top.FindAll(TreeScope.TreeScope_Subtree, ui.CreatePropertyCondition(30034, true)); IUIAutomationScrollPattern best = null; double most = 0; for (int i = 0; i < Math.Min(all.Length, 60); i++) try { IUIAutomationElement e = all.GetElement(i); tagRECT r = e.CurrentBoundingRectangle; double area = (double)(r.right - r.left) * (r.bottom - r.top); if (area <= most) continue; IUIAutomationScrollPattern p = e.GetCurrentPattern(10004) as IUIAutomationScrollPattern; if (p == null || p.CurrentVerticallyScrollable == 0) continue; best = p; most = area; } catch (COMException) { }
                if (best == null) return null; double was = best.CurrentVerticalScrollPercent; for (int i = 0; i < Math.Max(1, (notches + 2) / 3); i++) { best.Scroll(ScrollAmount.ScrollAmount_NoAmount, down ? ScrollAmount.ScrollAmount_LargeIncrement : ScrollAmount.ScrollAmount_LargeDecrement); Thread.Sleep(60); } for (int i = 0; i < 8; i++) { if (Math.Abs(best.CurrentVerticalScrollPercent - was) > .01) return "sim"; Thread.Sleep(50); } return null;
            }, 3000) != null;
        }
        [DllImport("user32")] static extern int GetSystemMetrics(int what);
        /// Where a pixel is in the scale of 65536 Windows uses for all the screens together, rounded so that it comes back to the same pixel.
        internal static int Scale(int v, int start, int size) { return (int)Math.Ceiling((v - start) * 65536.0 / Math.Max(1, size)); }
        /// Moves the mouse the way a hand does. With the button held, programs of today only follow this: a cursor merely put in place gave them the start and the end, and a drop came out as one dot (seen in Paint on 2026-12-28).
        static void Glide(int x, int y) { Input i = new Input(); i.MouseFlags = 0xC001; i.X = Scale(x, GetSystemMetrics(76), GetSystemMetrics(78)); i.Y = Scale(y, GetSystemMetrics(77), GetSystemMetrics(79)); if (!Send(new Input[] { i })) SetCursorPos(x, y); }
        /// To an exact place, whatever the scale of the monitor it leaves and of the one it goes to. Windows sometimes leaves it beside the place in the first jump between two scales, and the second one is right.
        static bool Land(int x, int y) { Glide(x, y); for (int i = 0; i < 2; i++) { if (There(x, y)) return true; SetCursorPos(x, y); } bool ok = There(x, y); if (ok) Send(new Input[] { Moved() }); return ok; }
        static bool There(int x, int y) { At p; return GetCursorPos(out p) && Span.Close(new Point(p.X, p.Y), new Point(x, y), 2); }
        static Input Moved() { Input i = new Input(); i.MouseFlags = 1; return i; }
        At hover; bool back; // where the mouse of the user was before something was hovered: it goes back after the next look
        string Drag(Step s, Spot at, Sight w)
        {
            int x, y, a, b; if (at == null || s.To == null || !Point(s, at, w, out x, out y) || !Point(s, s.To, w, out a, out b)) return Gone; Yield(); if (!Front(w.Window)) return Lang.T("Não consegui trazer a janela para a frente."); IntPtr into = s.To.Of != IntPtr.Zero ? s.To.Of : main != IntPtr.Zero ? main : w.Window; Sight there = into == w.Window ? w : new Sight { Window = into }; int one, two; GetWindowThreadProcessId(w.Window, out one); GetWindowThreadProcessId(into, out two);
            if (!Span.May(w.App, one == two)) return Lang.T("De um programa para outro, eu só arrasto o que sai de uma pasta."); if (into != w.Window && Rank.Above(into)) return Rank.High; if (!Shows(x, y, w) || !Shows(a, b, there)) return Lang.T("Tem outra janela na frente."); Rectangle[] walls = Span.Areas(Walls.Ask()); List<Point> way = Span.Route(walls, new Point(x, y), new Point(a, b)); if (way == null) return Lang.T("Esse lugar está fora dos monitores."); bool near = Span.On(walls, new Point(x, y)) == Span.On(walls, new Point(a, b)); /* inside one monitor Windows does not miss */ At was; GetCursorPos(out was); bool other = Swapped; Input down = new Input(), up = new Input(); down.MouseFlags = Fingers.Flag(false, false, other); up.MouseFlags = Fingers.Flag(false, true, other); if (!Land(x, y)) { Land(was.X, was.Y); return Lang.T("O mouse não chegou ao lugar certo, então não arrastei nada."); } Thread.Sleep(30); if (!Send(new Input[] { down })) return Refused;
            Carry.End end = Carry.Go(new Point(x, y), way, delegate(Point p) { Glide(p.X, p.Y); }, Halt, delegate { return Shows(a, b, there); }, delegate { return Shows(x, y, w); }, delegate { return near || There(a, b) || Land(a, b); }, Thread.Sleep, delegate { Down(new int[] { 27 }); }, delegate { Free(new Input[] { up }); }); Thread.Sleep(60); Land(was.X, was.Y); return end == Carry.End.Missed ? Lang.T("O mouse não chegou ao lugar certo no outro monitor, então devolvi o que eu estava arrastando.") : end == Carry.End.Covered ? Lang.T("Outra janela entrou no caminho, então devolvi ao lugar o que eu estava arrastando.") : null;
        }
        string surf; DateTime surfAt; // the browser that was just opened by its name: the address that comes next goes to it
        string Open(string what)
        {
            started = ""; pending = null; string gone = null;
            try
            {
                if (Regex.IsMatch(what, "^https?://", RegexOptions.IgnoreCase)) { string by = surf != null && (DateTime.UtcNow - surfAt).TotalSeconds < 90 && Regex.IsMatch(what, "^[^\"\\s]+$") ? surf : null; if (by != null) surfAt = DateTime.UtcNow; Wait(delegate { using (by != null ? Process.Start(by, "\"" + what + "\"") : Process.Start(what)) { } }, null); return null; } if (what.StartsWith("ms-settings:")) { Wait(delegate { using (Process.Start(what)) { } }, null, Panel_); return null; } if (Apps.Own(what)) { Wait(delegate { using (Process.Start(what)) { } }, null); return null; } if (Regex.IsMatch(what, @"^(?:www\.)?[\w-]+(?:\.[\w-]+)+(?:/\S*)?$") && Apps.Find(what) == null) { Wait(delegate { using (Process.Start("https://" + what)) { } }, null); return null; }
                string folder = Apps.Folder(what), panel = Apps.Panel(what); if (folder != null || panel != null) { Wait(delegate { using (panel != null ? Process.Start(panel) : Process.Start("explorer.exe", folder)) { } }, null, panel != null ? Panel_ : null); return null; }
                string[] a = Apps.Find(what); if (a == null) { string site = Apps.Site(what, null); if (site == null) return Lang.T("Não achei “") + what + Lang.T("” instalado."); Wait(delegate { using (Process.Start(site)) { } }, null); return null; } bool desk = a[1].StartsWith("atalho:"); if (Guard.Shut(desk ? Path.GetFileNameWithoutExtension(a[2]) : "", a[0], "", never) != null || desk && Regex.IsMatch(a[2], @"\.(?:bat|cmd|ps1|vbs|js|wsf|hta|reg|msc)$", RegexOptions.IgnoreCase)) return Lang.T("Isso eu não abro. Terminal, senhas, banco e segurança ficam só com você.");
                string plain = Talk.Plain(a[0]); started = plain; surf = Apps.BrowserPath(plain); surfAt = DateTime.UtcNow; Win open = Windows().Find(delegate(Win x) { string t = Talk.Plain(x.Title); return t == plain || t.EndsWith(" - " + plain) || t.EndsWith(" – " + plain) || Talk.Plain(x.App) == plain.Replace(" ", ""); }); if (open != null && Front(open.H)) { target = open.H; return null; }
                Wait(delegate { using (desk ? Process.Start("explorer.exe", "\"" + a[1].Substring(7) + "\"") : Process.Start("explorer.exe", "shell:AppsFolder\\" + a[1])) { } }, plain, null, !desk && a[1].IndexOf('!') > 0); if (pending != null && !desk && a[1].IndexOf('!') > 0) { pending = null; gone = Lang.T("O Windows não conseguiu abrir ") + a[0] + "."; } return gone;
            }
            catch (System.ComponentModel.Win32Exception) { return Lang.T("O Windows não conseguiu abrir ") + what + "."; } catch (FileNotFoundException) { return Lang.T("Não achei ") + what + "."; }
        }
        static readonly Predicate<Win> Panel_ = delegate(Win x) { return Regex.IsMatch(Talk.Plain(x.Title), "^(?:settings|configuracoes)$"); };
        Predicate<Win> pending; bool waited; // pending: the window of what was opened, while it does not come. Nothing is done in another one in its place.
        void Arrive()
        {
            if (pending == null) return; Stopwatch t = Stopwatch.StartNew(); do { Win w = Windows().Find(pending); if (w != null) { pending = null; Front(w.H); target = w.H; app = w.App; return; } if (waited) return; Thread.Sleep(120); } while (t.ElapsedMilliseconds < 12000); waited = true;
        }
        /// Opens something and stays until its window is in front: a new one, or one that changed its title. Eight seconds at most.
        /// only: the one window that counts. again: Windows sometimes refuses the first time, and asking twice does not open two.
        void Wait(Action open, string name, Predicate<Win> only = null, bool again = false)
        {
            Dictionary<IntPtr, string> was = new Dictionary<IntPtr, string>(); foreach (Win w in Windows()) was[w.H] = w.Title; IntPtr front = Root(GetForegroundWindow()); open(); target = IntPtr.Zero; Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < (name == null ? 3000 : 8000))
            {
                Thread.Sleep(40); if (again && t.ElapsedMilliseconds > 4000) { again = false; open(); } if (name != null && only == null && t.ElapsedMilliseconds > 2500) { Win here = Here(Windows(), was, name, Root(GetForegroundWindow())); if (here != null && Front(here.H)) { target = here.H; return; } } IntPtr f = Root(GetForegroundWindow()); foreach (Win w in Windows()) { string old; bool had = was.TryGetValue(w.H, out old); if (only != null) { if (!only(w)) continue; Front(w.H); target = w.H; return; } if (had && w.H == front && (name == null ? !Guard.Browser(w.App) && w.App.IndexOf("steam", StringComparison.OrdinalIgnoreCase) < 0 : !Named_(w, name))) continue; /* a window that was already there and only changed its title */ if (had && old == w.Title && (w.H != f || f == front || name != null && Other_(Named_(w, name) || Program_(w.App, name), t.ElapsedMilliseconds))) continue; /* something else that was open and came to the front in that instant is not what was opened */ if (had && w.H != f && name == null && !Guard.Browser(w.App)) continue; if (name != null && !had && w.H != f && !Named_(w, name)) continue; Front(w.H); target = w.H; return; } if (name == null && only == null && f != front && f != IntPtr.Zero) { target = f; return; }
            }
            if (name != null || only != null) { waited = false; pending = only ?? delegate(Win x) { return !was.ContainsKey(x.H) && (Named_(x, name) || x.H == Root(GetForegroundWindow())); }; }
        }
        /// Nothing new came because the program was already open, in a window with another name: at its sign in, for instance. The one in front first.
        static Win Here(List<Win> now, Dictionary<IntPtr, string> was, string name, IntPtr front) { List<Win> l = now.FindAll(delegate(Win x) { return was.ContainsKey(x.H) && Program_(x.App, name); }); return l.Find(delegate(Win x) { return x.H == front; }) ?? (l.Count > 0 ? l[0] : null); }
        /// By the program and never by the title: a page about Steam in the browser is not Steam.
        internal static bool Program_(string app, string name) { string first = name.Split(' ')[0], a = Talk.Plain(app ?? ""); return first.Length > 2 && a.StartsWith(first) && !Guard.Browser(app); }
        /// A window that was open before, came to the front after "abrir" and has not the name of what was opened. After four seconds it is taken: a few programs show in it another name.
        internal static bool Other_(bool named, long ms) { return !named && ms < 4000; }
        static bool Named_(Win w, string name) { return Talk.Plain(w.Title + " " + w.App).Contains(name.Split(' ')[0]); }
        string Go(string title)
        {
            pending = null; string want = Talk.Plain(title).Trim(); List<Win> l = Windows(); Win w = l.Find(delegate(Win x) { return Talk.Plain(x.Title) == want; }) ?? l.Find(delegate(Win x) { return Talk.Plain(x.Title).Contains(want.TrimEnd('…')); }) ?? l.Find(delegate(Win x) { return Talk.Plain(x.App) == want; }); if (w == null) return Lang.T("Não achei a janela “") + title + "”."; string shut = Guard.Shut(w.App, w.Title, null, never); if (shut != null) return shut; if (!Front(w.H)) return Lang.T("Não consegui trazer a janela para a frente."); target = w.H; return null;
        }
        /// Brings a window to the front. An empty mouse event first, because Windows only obeys the program that last had the user's attention.
        internal static bool Front(IntPtr h)
        {
            if (h == IntPtr.Zero) return false; if (Root(GetForegroundWindow()) == Root(h)) return true; if (IsIconic(h)) ShowWindow(h, 9); Send(new Input[] { new Input() }); SetForegroundWindow(h); for (int i = 0; i < 25; i++) { if (Root(GetForegroundWindow()) == Root(h)) return true; Thread.Sleep(20); } return false;
        }
        /// Keeps the keys down, repeating the last one like the keyboard does. They go up no matter what: when the time is over, when the user stops it or when another window comes to the front.
        string Hold(int[] keys, int seconds, IntPtr window)
        {
            Func<int, bool, Input> one = delegate(int k, bool up) { Input i = new Input(); i.Kind = 1; i.Key = (ushort)k; i.KeyFlags = (Far(k) ? 1u : 0) | (up ? 2u : 0); return i; }; int last = keys[keys.Length - 1]; bool turn = last >= 16 && last <= 18 || last == 91;
            Input[] down = Array.ConvertAll<int, Input>(keys, delegate(int k) { return one(k, false); }), off = Array.ConvertAll<int, Input>(keys, delegate(int k) { return one(k, true); }); Array.Reverse(off); Stopwatch t = Stopwatch.StartNew();
            try { if (!Send(down)) return Refused; while (t.ElapsedMilliseconds < seconds * 1000L) { Thread.Sleep(33); if (Halt()) return null; if (Root(GetForegroundWindow()) != Root(window)) return Lang.T("Soltei a tecla porque outra janela veio para a frente."); if (!turn && t.ElapsedMilliseconds > 450) Send(new Input[] { down[down.Length - 1] }); } } finally { Free(off); } return null;
        }
        internal static bool Down(int[] keys)
        {
            Input[] l = new Input[keys.Length * 2]; for (int i = 0; i < keys.Length; i++) { bool far = Far(keys[i]); l[i].Kind = l[l.Length - 1 - i].Kind = 1; l[i].Key = l[l.Length - 1 - i].Key = (ushort)keys[i]; l[i].KeyFlags = far ? 1u : 0; l[l.Length - 1 - i].KeyFlags = (far ? 1u : 0) | 2; } return Send(l);
        }
        /// The letters in pieces: when the user starts typing or another window comes, it waits instead of mixing the two. A new line is Shift+Enter, which does not send a message.
        bool Type(string text)
        {
            Yield(); if (!Front(target)) return false; IntPtr field = Classic(target); if (field != IntPtr.Zero && Insert(field, text)) return true; string was = Focused(); if (!Letters(text, 8, 12)) return false; if (was == null) return true; Thread.Sleep(60); string now = Focused(); if (!Garbled(was, now, text)) return true;
            for (int i = 0, all = Fingers.Letters(text); i < all; i++) { if (!Down(new int[] { 8 })) return false; if (i % 20 == 19) Thread.Sleep(20); } Thread.Sleep(150); if (Focused() != was) return false; if (!Letters(text, 1, 25)) return false; Thread.Sleep(150); return !Garbled(was, Focused(), text);
        }
        /// Some programs mix the letters up when they come too fast: the right amount of them arrives, but not the right ones.
        internal static bool Garbled(string was, string now, string text)
        {
            if (was == null || now == null) return false; Func<string, string> flat = delegate(string s) { return Regex.Replace(s, @"\r\n?|\n", "\n"); }; was = flat(was); now = flat(now); text = flat(text); if (text.Length < 4 || now.Length != was.Length + text.Length || now.Contains(text)) return false; int at = 0; while (at < was.Length && was[at] == now[at]) at++; int bad = 0; for (int i = 0; i < text.Length && at + i < now.Length; i++) if (char.ToLowerInvariant(now[at + i]) != char.ToLowerInvariant(text[i])) bad++; return bad * 5 > text.Length;
        }
        string Focused() { return Try<string>(delegate { Begin(); IUIAutomationElement f = ui.GetFocusedElement(); if (f == null || f.CurrentIsPassword != 0 || Shroud.Hides(f)) return null; IUIAutomationValuePattern v = f.GetCurrentPattern(Value_) as IUIAutomationValuePattern; return v == null ? null : v.CurrentValue ?? ""; }, 700); }
        /// The field with the keyboard, when it is one of the old kinds of Windows: they take the whole text at once, exactly as it is.
        static IntPtr Classic(IntPtr window)
        {
            int id; Typing t = new Typing(); t.Size = Marshal.SizeOf(typeof(Typing)); if (!GetGUIThreadInfo(GetWindowThreadProcessId(window, out id), ref t) || t.Focus == IntPtr.Zero || Root(t.Focus) != Root(window)) return IntPtr.Zero; StringBuilder b = new StringBuilder(120); GetClassName(t.Focus, b, 120); return Regex.IsMatch(b.ToString(), @"^(?:WindowsForms10\.)?(?:edit|richedit)", RegexOptions.IgnoreCase) ? t.Focus : IntPtr.Zero;
        }
        /// Where the cursor is, or in place of what is selected. It can be undone in the program, like anything typed.
        internal static bool Insert(IntPtr field, string text)
        {
            int style = GetWindowLong(field, -16); if ((style & 0x800) != 0 || (style & 0x20) != 0 || text.IndexOf('\n') >= 0 && (style & 4) == 0) return false; IntPtr was, now, x; if (Tell(field, 0xE, IntPtr.Zero, IntPtr.Zero, 2, 1500, out was) == IntPtr.Zero) return false; if (Tell(field, 0xC2, new IntPtr(1), Regex.Replace(text, @"\r\n?|\n", "\r\n"), 2, 3000, out x) == IntPtr.Zero) return false; return Tell(field, 0xE, IntPtr.Zero, IntPtr.Zero, 2, 1500, out now) != IntPtr.Zero && now != was;
        }
        /// Types where the cursor is, whatever the window. Nothing else is touched.
        internal static bool Put(string text)
        {
            if (Rank.Above(Root(GetForegroundWindow()))) return false; foreach (string part in Regex.Split((text ?? "").Replace("\r", ""), "(\n)")) { if (part == "") continue; if (part == "\n") { if (!Down(new int[] { 16, 13 })) return false; continue; } foreach (string p in Fingers.Pieces(part, 8)) { Input[] l = new Input[p.Length * 2]; for (int i = 0; i < p.Length; i++) { l[2 * i].Kind = l[2 * i + 1].Kind = 1; l[2 * i].Scan = l[2 * i + 1].Scan = p[i]; l[2 * i].KeyFlags = 4; l[2 * i + 1].KeyFlags = 6; } if (!Send(l)) return false; Thread.Sleep(12); } } return true;
        }
        internal static void Rub(int n) { for (int i = 0; i < n && i < 600; i++) { if (!Down(new int[] { 8 })) return; if (i % 20 == 19) Thread.Sleep(15); } }
        bool Letters(string text, int many, int rest)
        {
            foreach (string part in Regex.Split(text.Replace("\r", ""), "(\n)")) { if (part == "") continue; if (part == "\n") { if (!Down(new int[] { 16, 13 })) return false; continue; } foreach (string p in Fingers.Pieces(part, many)) { if (Halt()) return false; Yield(); if (!Front(target)) return false; Input[] l = new Input[p.Length * 2]; for (int i = 0; i < p.Length; i++) { l[2 * i].Kind = l[2 * i + 1].Kind = 1; l[2 * i].Scan = l[2 * i + 1].Scan = p[i]; l[2 * i].KeyFlags = 4; l[2 * i + 1].KeyFlags = 6; } if (!Send(l)) return false; Thread.Sleep(rest); } } return true;
        }
        /// The button, link or choice that Enter or Space would press now. null when what has the focus is not one.
        internal Spot Pressed() { return Try<Spot>(delegate { Begin(); IUIAutomationElement e = ui.GetFocusedElementBuildCache(ask); if (e == null) return null; int k = e.CachedControlType; return k == 50000 || k == 50005 || k == 50011 || k == 50031 || k == 50007 ? Read(e) : null; }, 600); }
        /// One more in the selection, with the others kept: by the way the program offers, or with Ctrl held; with Shift, everything from the last one to here.
        string More(Spot at, int key)
        {
            if (at == null) return Gone; if (at.Off) return "“" + Spot.Short(at.Name, 60) + Lang.T("” está desligado agora."); IUIAutomationElement e = at.Thing as IUIAutomationElement; IUIAutomationSelectionItemPattern s = e == null || key != 17 ? null : Way<IUIAutomationSelectionItemPattern>(e, Select_); if (s != null) { object ok = Try<object>(delegate { s.AddToSelection(); return s.CurrentIsSelected != 0 ? new object() : null; }, 1500); if (ok != null) return null; }
            holding = key; try { return Tap(target, at.X + Math.Min(at.W / 2, 60), at.Y + at.H / 2, 1, false); } finally { holding = 0; }
        }
        int holding; // a key that stays down during the click
        string Tap(IntPtr window, int x, int y, int times, bool right)
        {
            Yield(); if (!Front(window)) return Lang.T("Não consegui trazer a janela para a frente."); At p = new At(); p.X = x; p.Y = y; int id, own; GetWindowThreadProcessId(Root(WindowFromPoint(p)), out id); GetWindowThreadProcessId(window, out own); bool ours = id != own && (id == mine || Name(id) == "BoxBox"); List<KeyValuePair<IntPtr, int>> parted = null; if (ours) { Aside(true); parted = Part(window, x, y); GetWindowThreadProcessId(Root(WindowFromPoint(p)), out id); } try { if (id != own) return Lang.T("Tem outra janela na frente desse ponto."); At was; GetCursorPos(out was); SetCursorPos(x, y); Thread.Sleep(12); bool other = Swapped; Input[] l = new Input[times * 2]; for (int i = 0; i < times; i++) { l[2 * i].MouseFlags = Fingers.Flag(right, false, other); l[2 * i + 1].MouseFlags = Fingers.Flag(right, true, other); } bool ok; if (holding == 0) ok = Send(l); else { Input[] key = new Input[1], free = new Input[1]; key[0].Kind = free[0].Kind = 1; key[0].Key = free[0].Key = (ushort)holding; free[0].KeyFlags = 2; ok = Send(key); try { Thread.Sleep(20); ok &= Send(l); Thread.Sleep(20); } finally { ok &= Free(free); } } Thread.Sleep(right ? 120 : 25); SetCursorPos(was.X, was.Y); return ok ? null : Refused; } finally { if (parted != null) Close_(parted); if (ours) Aside(false); }
        }
        [DllImport("user32", EntryPoint = "SetWindowPos")] static extern bool Put_(IntPtr h, IntPtr after, int x, int y, int w, int t, uint how); [DllImport("user32", EntryPoint = "SetWindowLong")] static extern int Style_(IntPtr h, int i, int v);
        /// Our own windows never stand between it and the program it is working on: the bar, the overlay and the strip let the mouse through for a moment, and the big window goes behind. Gives back what has to be undone.
        List<KeyValuePair<IntPtr, int>> Part(IntPtr window, int x, int y)
        {
            List<KeyValuePair<IntPtr, int>> l = new List<KeyValuePair<IntPtr, int>>(); At p = new At(); p.X = x; p.Y = y; int own; GetWindowThreadProcessId(window, out own); for (int i = 0; i < 6; i++)
            {
                IntPtr h = Root(WindowFromPoint(p)); int id, ex; if (h == IntPtr.Zero) break; GetWindowThreadProcessId(h, out id); if (id == own || id != mine && Name(id) != "BoxBox") break; ex = GetWindowLong(h, -20); if ((ex & 0x80000) != 0) { if ((ex & 0x20) != 0) break; l.Add(new KeyValuePair<IntPtr, int>(h, ex)); Style_(h, -20, ex | 0x20); } else { if ((ex & 8) != 0) l.Add(new KeyValuePair<IntPtr, int>(h, ex)); Put_(h, (IntPtr)1, 0, 0, 0, 0, 0x13); covered = true; }
            }
            return l;
        }
        static void Close_(List<KeyValuePair<IntPtr, int>> l) { foreach (KeyValuePair<IntPtr, int> w in l) if ((w.Value & 0x80000) != 0) Style_(w.Key, -20, w.Value); else Put_(w.Key, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
        bool covered; List<KeyValuePair<IntPtr, int>> hovered = new List<KeyValuePair<IntPtr, int>>(); // let through until the next look, so that the hint stays
        /// Steam, Discord and the browsers stop drawing when something covers them whole, and what is read is an old screen.
        void Uncover(Sight s) { covered = false; if (s.Window == IntPtr.Zero || s.Width < 50 || IsIconic(s.Window)) return; for (int i = 1; i < 4; i++) Close_(Part(s.Window, s.Left + s.Width * i / 4, s.Top + s.Height * i / 4)); if (covered) Thread.Sleep(250); }
        static readonly string Gone = Lang.T("Isso mudou na tela antes de eu usar.");
        [DllImport("user32", EntryPoint = "PostMessageW")] static extern bool Drop(IntPtr h, int m, IntPtr w, IntPtr l); IntPtr knocked;
        /// Presses one of the old buttons of Windows without waiting for what it does: the order of screen readers only comes back when the box that the button opened is closed, and until then nothing of that program can be read. null when it is not one of them.
        internal static bool? Knock(IntPtr h) { if (h == IntPtr.Zero) return null; StringBuilder b = new StringBuilder(120); GetClassName(h, b, 120); return Old(b.ToString()) ? Drop(h, 0xF5, IntPtr.Zero, IntPtr.Zero) : (bool?)null; }
        /// The ones of .NET are called by the name of what they are made of.
        internal static bool Old(string kind) { return Regex.IsMatch(kind ?? "", @"^(?:WindowsForms10\.)?button(?:\.|$)", RegexOptions.IgnoreCase); }
        static IntPtr Window_(IUIAutomationElement e) { try { return e.CachedNativeWindowHandle; } catch (COMException) { return IntPtr.Zero; } catch (ArgumentException) { return IntPtr.Zero; } catch (InvalidOperationException) { return IntPtr.Zero; } }
        /// Uses the thing through what it offers; the mouse only when it offers nothing.
        string Click(Spot at, int times, bool right)
        {
            if (at.Kind == "escrito" || at.Kind == "imagem") return Tap(target, at.X + at.W / 2, at.Y + at.H / 2, times, right); IUIAutomationElement e = at.Thing as IUIAutomationElement; if (e == null) return Gone; if (at.Off) return "“" + Spot.Short(at.Name, 60) + Lang.T("” está desligado agora."); if (!right && times == 1)
            {
                Action use = null; IUIAutomationInvokePattern i = Way<IUIAutomationInvokePattern>(e, Invoke_); IUIAutomationTogglePattern t = i != null ? null : Way<IUIAutomationTogglePattern>(e, Toggle_); IUIAutomationSelectionItemPattern s = i != null || t != null || at.Kind == "item" ? null : Way<IUIAutomationSelectionItemPattern>(e, Select_); IUIAutomationExpandCollapsePattern x = i != null || t != null || s != null ? null : Way<IUIAutomationExpandCollapsePattern>(e, Expand_); if (i != null) use = i.Invoke; else if (t != null) use = t.Toggle; else if (s != null) use = s.Select; else if (x != null) use = at.Mark == "aberto" ? (Action)x.Collapse : x.Expand;
                if (i != null || t != null || s != null) { IntPtr own = Window_(e); bool again = own != IntPtr.Zero && own == knocked; knocked = IntPtr.Zero; if (!again && Knock(own) == true) { knocked = own; Thread.Sleep(30); return null; } } /* a window that is not in front may ignore the first: the second time in a row goes the other way */
                if (use != null) { bool bad = false; Thread go = new Thread(delegate() { try { use(); } catch (Exception) { bad = true; } }); go.IsBackground = true; go.Start(); go.Join(900); if (!bad) return null; } // a button that opens a dialog only comes back when the dialog closes
            }
            int[] o = Try<int[]>(delegate { IUIAutomationScrollItemPattern q = Way<IUIAutomationScrollItemPattern>(e, Scroll_); if (q != null) try { q.ScrollIntoView(); } catch (COMException) { } tagPOINT c; if (e.GetClickablePoint(out c) != 0) return new int[] { c.x, c.y }; tagRECT r = e.CurrentBoundingRectangle; return r.right - r.left < 1 ? null : new int[] { (r.left + r.right) / 2, (r.top + r.bottom) / 2 }; }, 1500); return o == null ? Gone : Tap(target, o[0], o[1], times, right);
        }
        bool coded; // the text is a code that the user gave in the request
        string Write(Spot at, string text)
        {
            string kept = Paper(at); if (kept != null) { if ((started == "notepad" || started == "bloco de notas") && app.Equals("notepad", StringComparison.OrdinalIgnoreCase)) { if (!Blank()) return Lang.T("Aí já tem um texto seu, e eu não escrevo por cima dele."); at = null; } else if (at != null) { IUIAutomationElement e = at.Thing as IUIAutomationElement; Yield(); if (!Front(target)) return Lang.T("Não consegui trazer a janela para a frente."); Try<object>(delegate { e.SetFocus(); return null; }, 900); if (!Down(new int[] { 17, 35 })) return Refused; Thread.Sleep(20); return Type("\n" + text) ? null : Lost(); } } else if (app != "" && !papers.Contains(target)) papers.Add(target);
            if (at != null && (at.Kind == "escrito" || at.Kind == "imagem")) { string no = Click(at, 1, false); if (no != null) return no; Thread.Sleep(60); at = null; }
            if (at != null)
            {
                IUIAutomationElement e = at.Thing as IUIAutomationElement; if (e == null) return Gone; if (at.Secret && !coded) return Lang.T("Senha é você quem digita."); IUIAutomationValuePattern p = Guard.Browser(app) || text.IndexOf('\n') >= 0 ? null : Way<IUIAutomationValuePattern>(e, Value_); if (p != null && p.CachedIsReadOnly == 0) { string now = Try<string>(delegate { p.SetValue(text); return p.CurrentValue ?? ""; }, 1500); if (now == text) { Try<object>(delegate { e.SetFocus(); return null; }, 500); return null; } }
                Yield(); if (!Front(target)) return Lang.T("Não consegui trazer a janela para a frente."); object done = Try<object>(delegate { e.SetFocus(); return e.CurrentHasKeyboardFocus != 0 ? e : null; }, 900); if (done == null) { string bad = Click(at, 1, false); if (bad != null) return bad; Thread.Sleep(40); } if (!coded && Hidden()) return Lang.T("Senha é você quem digita."); if (!Down(new int[] { 17, 65 })) return Refused; Thread.Sleep(60); if (text == "") { Down(new int[] { 46 }); return null; } return Type(text) ? null : Lost(); 
            }
            Yield(); if (!Front(target)) return Lang.T("Não consegui trazer a janela para a frente."); if (!coded && Hidden()) return Lang.T("Senha é você quem digita."); return Type(text) ? null : Lost();
        }
        readonly HashSet<IntPtr> papers = new HashSet<IntPtr>(); string started = ""; // papers: windows where the text is all ours. started: the program that this task opened
        /// The text of the user that is already in the document, null when there is none. What this task wrote does not count.
        string Paper(Spot at)
        {
            if (Guard.Browser(app) || papers.Contains(target) || at != null && at.Kind != "campo" && at.Kind != "página") return null; return Try<string>(delegate
            {
                Begin(); IUIAutomationElement e = at == null ? ui.GetFocusedElement() : at.Thing as IUIAutomationElement; if (e == null || e.CurrentIsPassword != 0) return null; int kind = e.CurrentControlType; bool note = app.Equals("notepad", StringComparison.OrdinalIgnoreCase) && (kind == 50030 || kind == 50004); if (!note && kind != 50030) return null; IUIAutomationValuePattern v = e.GetCurrentPattern(Value_) as IUIAutomationValuePattern; string s = v == null ? null : v.CurrentValue; return string.IsNullOrEmpty(s) || s.Trim() == "" ? null : s;
            }, 900);
        }
        /// A new window of the same program, with nothing in it.
        bool Blank()
        {
            IntPtr was = target; Yield(); if (!Front(target) || !Down(new int[] { 17, 16, 78 })) return false; for (int i = 0; i < 40; i++) { Thread.Sleep(100); IntPtr f = Root(GetForegroundWindow()); int id; if (f == IntPtr.Zero || f == Root(was)) continue; GetWindowThreadProcessId(f, out id); if (!Name(id).Equals(app, StringComparison.OrdinalIgnoreCase)) continue; target = f; for (int k = 0; k < 15; k++) { if (Focused() != null) break; Thread.Sleep(100); } if (Paper(null) != null) return false; papers.Add(f); return true; } return false;
        }
        string Lost() { return Root(GetForegroundWindow()) == Root(target) ? Refused : Lang.T("Outra janela entrou na frente enquanto eu escrevia."); }
        /// Is the cursor inside a password field? When that cannot be known, the answer is yes.
        bool Hidden() { object r = Try<object>(delegate { Begin(); IUIAutomationElement f = ui.GetFocusedElement(); return f == null ? (object)true : f.CurrentIsPassword != 0; }, 1200); return r == null || (bool)r; }
    }
}
