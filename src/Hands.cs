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
    public sealed class Hands : IHands
    {
        delegate bool Each(IntPtr h, IntPtr l); [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct At { public int X, Y; }
        [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public int Kind; [FieldOffset(8)] public int X; [FieldOffset(12)] public int Y; [FieldOffset(16)] public int Data; [FieldOffset(20)] public uint MouseFlags; [FieldOffset(8)] public ushort Key; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint KeyFlags; [FieldOffset(24)] public long KeyMark; [FieldOffset(32)] public long MouseMark; }
        [DllImport("user32")] static extern bool EnumWindows(Each e, IntPtr l); [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder b, int n); [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p); [DllImport("user32")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Box b); [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int v, int size);
        [DllImport("user32", SetLastError = true)] static extern uint SendInput(uint n, Input[] i, int size); [DllImport("user32")] static extern bool SetCursorPos(int x, int y); [DllImport("user32")] static extern bool GetCursorPos(out At p); [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint how); [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint how); [DllImport("user32")] static extern IntPtr WindowFromPoint(At p); [DllImport("user32", CharSet = CharSet.Unicode)] static extern short VkKeyScan(char c); [DllImport("user32")] static extern IntPtr GetLastActivePopup(IntPtr h);

        readonly ICollection<string> never; readonly Func<int> game; IntPtr target; string app = ""; int mine = Process.GetCurrentProcess().Id;
        /// game: the process of the game that is open, 0 for none. target: the window to work on, zero for the one in front.
        public Hands(ICollection<string> never, Func<int> game, IntPtr target) { this.never = never; this.game = game; this.target = target; }

        /// Yield: waits until the user is not using the mouse or the keyboard, right before they are borrowed. Aside: takes our own bar out of the way of a click.
        internal Action Yield = delegate { }; internal Action<bool> Aside = delegate { };
        /// Everything that is sent carries our mark, which is how the hand of the user is told apart.
        static bool Send(Input[] l) { for (int i = 0; i < l.Length; i++) if (l[i].Kind == 1) l[i].KeyMark = Takeover.Stamp; else l[i].MouseMark = Takeover.Stamp; return SendInput((uint)l.Length, l, 40) == l.Length; }
        /// Where on the screen a step happens. False for the ones that happen nowhere.
        internal static bool Point(Step s, Spot at, Sight w, out int x, out int y)
        {
            x = y = 0; if (s.Verb == "ponto" && w != null) { Match m = Regex.Match(s.Target, @"(\d+)[ ,]+(\d+)$"); if (!m.Success) return false; x = w.Left + int.Parse(m.Groups[1].Value) * w.Width / 1000; y = w.Top + int.Parse(m.Groups[2].Value) * w.Height / 1000; return true; } if (s.Verb == "rolar" && w != null && w.Width > 0) { x = w.Left + w.Width / 2; y = w.Top + w.Height / 2; return true; }
            if (at == null || at.W < 2 || at.H < 2 || at.X < -30000 || s.Verb == "esperar") return false; x = at.X + (at.Kind == "campo" && at.W > 160 ? Math.Min(60, at.W / 4) : at.W / 2); y = at.Y + Math.Min(at.H / 2, at.Kind == "campo" ? 24 : 4000); return true;
        }
        /// Is that point of the window really on the screen, and not under another window?
        internal static bool Shows(int x, int y, Sight w) { if (w == null || w.Window == IntPtr.Zero) return false; At p = new At(); p.X = x; p.Y = y; int id, own; GetWindowThreadProcessId(Root(WindowFromPoint(p)), out id); GetWindowThreadProcessId(w.Window, out own); return id == own || id != 0 && Name(id) == "BoxBox"; }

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
        static readonly Dictionary<int, string> kinds = new Dictionary<int, string> { { 50000, "botão" }, { 50031, "botão" }, { 50004, "campo" }, { 50030, "página" }, { 50005, "link" }, { 50002, "caixa" }, { 50013, "opção" }, { 50003, "lista" }, { 50007, "item" }, { 50029, "item" }, { 50024, "item" }, { 50011, "menu" }, { 50019, "aba" }, { 50015, "controle" }, { 50020, "texto" } };
        // Windows' own numbers for what is asked about each thing, and for the ways of using it.
        const int Named = 30005, Kind = 30003, Place = 30001, Password = 30019, Enabled = 30010, Offscreen = 30022, Help = 30013, Content = 30045, Fixed = 30046, Toggled = 30086, Selected = 30079, Expanded = 30070, Invoke_ = 10000, Value_ = 10002, Expand_ = 10005, Select_ = 10010, Toggle_ = 10015, Scroll_ = 10017;
        int looks; IUIAutomation ui; IUIAutomationCondition wanted; IUIAutomationCacheRequest ask;
        /// The interface Windows offers to screen readers, used without the .NET layer over it, which is three times slower.
        void Begin()
        {
            if (ui != null) return; IUIAutomation u = (IUIAutomation)Activator.CreateInstance(System.Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"))); List<IUIAutomationCondition> l = new List<IUIAutomationCondition>(); foreach (int k in kinds.Keys) l.Add(u.CreatePropertyCondition(Kind, k)); wanted = u.CreateAndCondition(u.ControlViewCondition, u.CreateOrConditionFromArray(l.ToArray())); IUIAutomationCacheRequest q = u.CreateCacheRequest();
            foreach (int p in new int[] { Named, Kind, Place, Password, Enabled, Offscreen, Help, Content, Fixed, Toggled, Selected, Expanded }) q.AddProperty(p); foreach (int p in new int[] { Invoke_, Value_, Expand_, Select_, Toggle_, Scroll_ }) q.AddPattern(p); ask = q; ui = u;
        }
        /// The way of using a thing, or null when it does not have it.
        static T Way<T>(IUIAutomationElement e, int id) where T : class { try { return e.GetCachedPattern(id) as T; } catch (COMException) { return null; } catch (ArgumentException) { return null; } }
        /// Runs away from this thread, because another program can take forever to answer. default(T) when it did.
        static T Try<T>(Func<T> f, int ms) where T : class { T r = null; Thread t = new Thread(delegate() { try { r = f(); } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (COMException) { } catch (ArgumentException) { } catch (TimeoutException) { } catch (UnauthorizedAccessException) { } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start(); return t.Join(ms) ? r : null; }
        public Sight Look()
        {
            Sight s = new Sight(); if (looks++ > 0 && back) { back = false; SetCursorPos(hover.X, hover.Y); } List<Win> all = Windows(); IntPtr front = Root(GetForegroundWindow()); Win w = all.Find(delegate(Win x) { return x.H == front; }); if (w == null || target != IntPtr.Zero && w.H != target) { Win t = target == IntPtr.Zero ? null : all.Find(delegate(Win x) { return x.H == target; }); w = w != null && t != null && w.Id == t.Id ? w : t ?? w; if (w != null && w == t) { IntPtr pop = GetLastActivePopup(t.H); w = all.Find(delegate(Win x) { return x.H == pop; }) ?? t; } } if (w == null) w = all.Find(delegate(Win x) { return !IsIconic(x.H); }); if (w == null) { s.App = "Windows"; s.Title = "Área de trabalho"; return s; }
            target = w.H; app = s.App = w.App; s.Title = w.Title; s.Window = w.H; Box b; if (GetWindowRect(w.H, out b)) { s.Left = b.L; s.Top = b.T; s.Width = b.R - b.L; s.Height = b.B - b.T; } int g = game == null ? 0 : game(); if (g != 0 && w.Id == g) { s.Shut = "Tem um jogo na frente. Em jogo eu só repito o que você me ensinar nele."; s.Title = ""; return s; }
            s.Shut = Guard.Shut(w.App, w.Title, null, never); if (s.Shut != null) { s.Title = ""; return s; } foreach (Win x in all) if (x.H != w.H && s.Others.Count < 8 && Guard.Shut(x.App, x.Title, null, never) == null && x.Id != g) s.Others.Add(Spot.Short(x.Title, 60));
            List<IntPtr> roots = new List<IntPtr> { w.H }; EnumWindows(delegate(IntPtr h, IntPtr l) { int id; if (h == w.H || !IsWindowVisible(h) || roots.Count > 3) return true; GetWindowThreadProcessId(h, out id); Box q; if (id == w.Id && GetWindowRect(h, out q) && q.R - q.L > 30 && q.B - q.T > 20 && Title(h) == "") roots.Insert(1, h); return true; }, IntPtr.Zero); // open menus are windows of their own
            List<Spot> found = Try<List<Spot>>(delegate { Begin(); List<Spot> l = new List<Spot>(); foreach (IntPtr h in roots) { IUIAutomationElementArray a; try { a = ui.ElementFromHandle(h).FindAllBuildCache(TreeScope.TreeScope_Descendants, wanted, ask); } catch (COMException) { continue; } int many = Math.Min(4000, a.Length); for (int i = 0; i < many; i++) { Spot q = Read(a.GetElement(i)); if (q != null) l.Add(q); } } return l; }, 5000); if (found == null) return s;
            int n = 0; string last = null; foreach (Spot p in found)
            {
                if (p.Kind == "texto" && p.Name == last) continue; last = p.Name; if (p.Kind == "campo" && s.Address == "" && Guard.Browser(app) && !string.IsNullOrEmpty(p.Value) && Regex.IsMatch(Talk.Plain(p.Name), @"\b(?:enderec\w*|address|url|location)\b")) s.Address = p.Value;
                if (!p.Away && p.W > 1 && p.H > 1) { p.Id = ++n; s.Spots.Add(p); if (n >= 1200) break; } else if (s.Rest.Count < 1500 && p.Kind != "texto") s.Rest.Add(p);
            }
            s.Shut = Guard.Shut(w.App, w.Title, s.Address, never); if (s.Shut != null) { s.Spots.Clear(); s.Rest.Clear(); s.Title = s.Address = ""; } else if (s.Spots.Count < 6 && !IsIconic(w.H)) Letters(s, w.H, ref n); return s;
        }
        // ---- programs that describe nothing: Windows reads the letters of their window, on this computer
        string seen; List<Spot> letters;
        void Letters(Sight s, IntPtr h, ref int n)
        {
            using (Bitmap b = Shot(h, s.Width, s.Height)) { if (b == null) return; string now = h + ":" + s.Left + ":" + s.Top + ":" + Print(b); if (now != seen) { List<Spot> l; try { l = Printed(b, s.Left, s.Top); } catch (IOException) { return; } letters = l; seen = now; } } foreach (Spot p in letters) { Spot was = s.Spots.Find(delegate(Spot x) { return x.Name != "" && Talk.Plain(x.Name) == Talk.Plain(p.Name); }); if (was != null) continue; p.Id = ++n; s.Spots.Add(p); s.Read = true; if (n > 400) break; }
        }
        /// A few points of the picture, enough to know that it changed.
        static string Print(Bitmap b) { long v = 17; BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); try { byte[] row = new byte[b.Width * 3]; for (int y = 2; y < b.Height; y += 5) { Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length); for (int i = 0; i < row.Length; i += 13) v = v * 31 + row[i]; } } finally { b.UnlockBits(d); } return v.ToString("x"); }
        /// Small letters are read twice as large.
        internal static List<Spot> Printed(Bitmap b, int left, int top)
        {
            double k = Math.Max(b.Width, b.Height) <= 1300 ? 2 : 1; byte[] bytes; using (Bitmap big = new Bitmap((int)(b.Width * k), (int)(b.Height * k), PixelFormat.Format24bppRgb)) using (Graphics g = Graphics.FromImage(big)) using (MemoryStream m = new MemoryStream()) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, big.Width, big.Height); big.Save(m, ImageFormat.Bmp); bytes = m.ToArray(); }
            List<Spot> l = new List<Spot>(); foreach (List<KeyValuePair<string, RectangleF>> line in Papers.Printed(bytes)) { Spot p = null; float end = 0; foreach (KeyValuePair<string, RectangleF> w in line) { RectangleF r = w.Value; if (p != null && r.X - end > r.Height * 1.1) p = null; int x = left + (int)(r.X / k), y = top + (int)(r.Y / k), x2 = left + (int)Math.Ceiling(r.Right / k), y2 = top + (int)Math.Ceiling(r.Bottom / k); if (p == null) { p = new Spot(); p.Kind = "escrito"; p.Name = w.Key; p.X = x; p.Y = y; p.W = x2 - x; p.H = y2 - y; l.Add(p); } else { p.Name += " " + w.Key; int right = Math.Max(p.X + p.W, x2), low = Math.Max(p.Y + p.H, y2); p.Y = Math.Min(p.Y, y); p.W = right - p.X; p.H = low - p.Y; } end = r.Right; } } return l;
        }
        static Bitmap Shot(IntPtr h, int wide, int high) { if (h == IntPtr.Zero || wide < 50 || high < 50) return null; Bitmap b = new Bitmap(wide, high, PixelFormat.Format24bppRgb); using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); bool ok; try { ok = PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); } if (ok) return b; } b.Dispose(); return null; }
        // ---- looking while the user teaches
        /// The window in front in few words. Shell: the taskbar or the Start menu; Mine: the bar of the agent; Name: how the Start menu calls the program.
        internal sealed class Glance { public IntPtr Window; public string App, Title, Shut, Name; public bool Shell, Mine, Browser; public int Left, Top, Width, Height; }
        readonly Dictionary<string, string> called = new Dictionary<string, string>();
        internal Glance Peek()
        {
            IntPtr h = Root(GetForegroundWindow()); if (h == IntPtr.Zero) return null; int id; GetWindowThreadProcessId(h, out id); Glance g = new Glance(); g.Window = h; if (id == mine) { g.Mine = true; return g; } g.App = Name(id); g.Title = Title(h); if (g.App == "BoxBox") { g.Mine = true; return g; } if (Regex.IsMatch(g.App, "^(?:StartMenuExperienceHost|SearchHost|SearchApp|ShellExperienceHost|ShellHost|TextInputHost|LockApp)$") || g.App == "explorer" && (g.Title == "" || g.Title == "Program Manager")) { g.Shell = true; return g; }
            int play = game == null ? 0 : game(); g.Shut = play != 0 && play == id ? "o jogo" : Guard.Shut(g.App, g.Title, null, never) != null ? "uma janela de banco, senha ou segurança" : null; if (g.Shut != null) return g; g.Browser = Guard.Browser(g.App); Box b; if (GetWindowRect(h, out b)) { g.Left = b.L; g.Top = b.T; g.Width = b.R - b.L; g.Height = b.B - b.T; }
            string key = g.App + "|" + (g.App == "ApplicationFrameHost" ? g.Title : ""); string n; if (!called.TryGetValue(key, out n)) { string end = g.Title.Contains(" - ") ? g.Title.Substring(g.Title.LastIndexOf(" - ") + 3) : g.Title.Contains(" – ") ? g.Title.Substring(g.Title.LastIndexOf(" – ") + 3) : g.Title; string[] a = g.App == "explorer" ? null : Exact(end) ?? Exact(g.App); n = a == null ? null : a[0]; called[key] = n; } g.Name = n; return g;
        }
        static string[] Exact(string name) { string[] a = Apps.Find(name); return a != null && Talk.Plain(a[0]).Contains(Talk.Plain(name).Trim()) ? a : null; }
        internal bool Closed(Glance g, string address) { return Guard.Shut(g.App, g.Title, address, never) != null; }
        /// What is under the mouse, or the button that holds it: a page answers with the text inside of it.
        internal Spot Under(int x, int y)
        {
            At p = new At(); p.X = x; p.Y = y; int id; IntPtr h = Root(WindowFromPoint(p)); GetWindowThreadProcessId(h, out id); string owner = Name(id); if (id == mine || owner == "BoxBox" || owner == "explorer" && Title(h) == "" || owner == "StartMenuExperienceHost" || owner == "SearchHost") { Spot s = new Spot(); s.Shell = true; return s; }
            return Try<Spot>(delegate { Begin(); tagPOINT q = new tagPOINT(); q.x = x; q.y = y; IUIAutomationElement e = ui.ElementFromPointBuildCache(q, ask); Spot text = null; for (int i = 0; i < 6 && e != null; i++) { Spot s = Read(e); if (s != null && s.Kind != "texto" && (s.Name != "" || s.Secret)) return s; if (s != null && text == null && s.Name != "" && s.Name.Length < 90) text = s; e = ui.ControlViewWalker.GetParentElementBuildCache(e, ask); } return text; }, 700);
        }
        internal Spot Focus() { return Try<Spot>(delegate { Begin(); IUIAutomationElement e = ui.GetFocusedElementBuildCache(ask); return e == null || e.CachedControlType != 50004 && e.CachedControlType != 50030 && e.CachedControlType != 50003 ? null : Read(e); }, 500); }
        internal bool Same(object a, object b) { IUIAutomationElement x = a as IUIAutomationElement, y = b as IUIAutomationElement; if (x == null || y == null) return false; object r = Try<object>(delegate { return ui.CompareElements(x, y) != 0 ? "sim" : null; }, 400); return r != null; }
        internal string Value(object of) { IUIAutomationElement e = of as IUIAutomationElement; return e == null ? null : Try<string>(delegate { IUIAutomationValuePattern v = e.GetCurrentPattern(Value_) as IUIAutomationValuePattern; return v == null ? null : v.CurrentValue ?? ""; }, 500); }
        internal bool Focused(object of) { IUIAutomationElement e = of as IUIAutomationElement; return e != null && Try<object>(delegate { return e.CurrentHasKeyboardFocus != 0 ? "sim" : null; }, 400) != null; }
        internal object AddressBar(IntPtr h) { return Try<object>(delegate { Begin(); IUIAutomationElementArray a = ui.ElementFromHandle(h).FindAllBuildCache(TreeScope.TreeScope_Descendants, ui.CreatePropertyCondition(Kind, 50004), ask); for (int i = 0; i < Math.Min(60, a.Length); i++) { IUIAutomationElement e = a.GetElement(i); if (Regex.IsMatch(Talk.Plain(e.CachedName ?? ""), @"\b(?:enderec\w*|address|url|location)\b")) return e; } return null; }, 2500); }
        static Spot Read(IUIAutomationElement e)
        {
            try
            {
                Spot p = new Spot(); string kind; if (!kinds.TryGetValue(e.CachedControlType, out kind)) return null; p.Kind = kind; p.Thing = e; p.Name = e.CachedName ?? ""; if (p.Name == "") p.Name = e.CachedHelpText ?? ""; if (kind == "texto") { if (p.Name.Trim() == "") return null; } else p.Secret = e.CachedIsPassword != 0;
                p.Off = e.CachedIsEnabled == 0; p.Away = e.CachedIsOffscreen != 0; tagRECT r = e.CachedBoundingRectangle; p.X = r.left; p.Y = r.top; p.W = r.right - r.left; p.H = r.bottom - r.top; if (kind == "texto") return p; IUIAutomationValuePattern v = p.Secret || kind == "botão" || kind == "link" ? null : Way<IUIAutomationValuePattern>(e, Value_); if (v != null) { if (kind == "página" && v.CachedIsReadOnly == 0) p.Kind = "campo"; if (p.Kind == "campo" || kind == "lista" || kind == "controle") p.Value = v.CachedValue; } if (p.Kind == "página") return null;
                if (kind == "caixa" || kind == "botão") { IUIAutomationTogglePattern t = Way<IUIAutomationTogglePattern>(e, Toggle_); if (t != null) { p.Mark = t.CachedToggleState == ToggleState.ToggleState_On ? "marcada" : "desmarcada"; return p; } } IUIAutomationSelectionItemPattern s = Way<IUIAutomationSelectionItemPattern>(e, Select_); if (s != null && s.CachedIsSelected != 0) { p.Mark = "selecionado"; return p; } IUIAutomationExpandCollapsePattern x = Way<IUIAutomationExpandCollapsePattern>(e, Expand_); if (x != null && x.CachedExpandCollapseState == ExpandCollapseState.ExpandCollapseState_Expanded) p.Mark = "aberto"; return p;
            }
            catch (COMException) { return null; } catch (InvalidOperationException) { return null; } catch (ArgumentException) { return null; }
        }
        /// The window as an image, only asked for when it describes nothing and the user allowed it.
        public byte[] Picture(Sight w)
        {
            if (w.Shut != null) return null; using (Bitmap b = Shot(w.Window, w.Width, w.Height)) { if (b == null) return null; double k = Math.Min(1, 1280.0 / Math.Max(w.Width, w.Height)); using (Bitmap s = new Bitmap((int)(w.Width * k), (int)(w.Height * k), PixelFormat.Format24bppRgb)) using (Graphics g = Graphics.FromImage(s)) using (MemoryStream m = new MemoryStream()) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(b, 0, 0, s.Width, s.Height); s.Save(m, ImageFormat.Jpeg); return m.ToArray(); } }
        }

        // ---- doing
        const string Refused = "O Windows não deixou: essa janela foi aberta como administrador.";
        /// Does one step. When the user is working in another window, it gets their attention back right after.
        public string Act(Step s, Spot at, Sight w)
        {
            IntPtr front = Root(GetForegroundWindow()); int id, own; GetWindowThreadProcessId(front, out id); GetWindowThreadProcessId(target, out own); bool theirs = w != null && target != IntPtr.Zero && front != IntPtr.Zero && id != own && id != mine && s.Verb != "abrir" && s.Verb != "janela"; string r = Do(s, at, w); if (theirs && Root(GetForegroundWindow()) == Root(target)) { Thread.Sleep(60); Front(front); } return r;
        }
        string Do(Step s, Spot at, Sight w)
        {
            switch (s.Verb)
            {
                case "abrir": return Open(s.Target); case "janela": return Go(s.Target); case "clicar": return Click(at, 1, false); case "duplo": return Click(at, 2, false); case "direito": return Click(at, 1, true); case "escrever": return Write(at, s.Text);
                case "tecla": { List<int[]> k = Strokes.Parse(s.Target); if (k == null) return "Não conheço a tecla " + s.Target + "."; Yield(); if (!Front(w.Window)) return "Não consegui trazer a janela para a frente."; foreach (int[] c in k) { if (!Down(c)) return Refused; Thread.Sleep(30); } return null; }
                case "rolar": { Match m = Regex.Match(s.Target, @"^(baixo|cima)(?:\s+(\d+))?"); if (!m.Success) return "Rolar para onde?"; Yield(); if (!Front(w.Window)) return "Não consegui trazer a janela para a frente."; int n = m.Groups[2].Success ? Math.Max(1, Math.Min(10, int.Parse(m.Groups[2].Value))) : 3; At was; GetCursorPos(out was); At c = new At(); c.X = w.Left + w.Width / 2; c.Y = w.Top + w.Height / 2; if (Root(WindowFromPoint(c)) != Root(w.Window)) return "A janela está coberta por outra."; SetCursorPos(c.X, c.Y); Input i = new Input(); i.MouseFlags = 0x800; i.Data = (m.Groups[1].Value == "baixo" ? -120 : 120) * n; bool ok = Send(new Input[] { i }); Thread.Sleep(20); SetCursorPos(was.X, was.Y); return ok ? null : Refused; }
                case "ponto": { int x, y; if (!Point(s, null, w, out x, out y)) return "Esse ponto não existe."; return Tap(w.Window, x, y, s.Target.StartsWith("duplo") ? 2 : 1, s.Target.StartsWith("direito")); }
                case "passar": { int x, y; if (at == null || !Point(s, at, w, out x, out y)) return Gone; Yield(); if (!Front(w.Window)) return "Não consegui trazer a janela para a frente."; if (!Shows(x, y, w)) return "Tem outra janela na frente desse ponto."; At was; GetCursorPos(out was); SetCursorPos(x - 1, y); Send(new Input[] { Moved() }); SetCursorPos(x, y); Send(new Input[] { Moved() }); Thread.Sleep(900); hover = was; back = true; return null; }
                case "arrastar": return Drag(s, at, w);
            }
            return "Isso eu não sei fazer.";
        }
        static Input Moved() { Input i = new Input(); i.MouseFlags = 1; return i; }
        At hover; bool back; // where the mouse of the user was before something was hovered: it goes back after the next look
        string Drag(Step s, Spot at, Sight w)
        {
            int x, y, a, b; if (at == null || s.To == null || !Point(s, at, w, out x, out y) || !Point(s, s.To, w, out a, out b)) return Gone; Yield(); if (!Front(w.Window)) return "Não consegui trazer a janela para a frente."; if (!Shows(x, y, w) || !Shows(a, b, w)) return "Tem outra janela na frente."; At was; GetCursorPos(out was); Input down = new Input(), up = new Input(); down.MouseFlags = 2; up.MouseFlags = 4; SetCursorPos(x, y); Thread.Sleep(30); if (!Send(new Input[] { down })) return Refused; try { Thread.Sleep(90); for (int i = 1; i <= 16; i++) { SetCursorPos(x + (a - x) * i / 16, y + (b - y) * i / 16); Send(new Input[] { Moved() }); Thread.Sleep(14); } Thread.Sleep(160); } finally { Send(new Input[] { up }); } Thread.Sleep(60); SetCursorPos(was.X, was.Y); return null;
        }
        string Open(string what)
        {
            try
            {
                if (Regex.IsMatch(what, "^https?://", RegexOptions.IgnoreCase)) { Wait(delegate { using (Process.Start(what)) { } }, null); return null; } if (what.StartsWith("ms-settings:") || Apps.Own(what)) { Wait(delegate { using (Process.Start(what)) { } }, null); return null; } if (Regex.IsMatch(what, @"^(?:www\.)?[\w-]+(?:\.[\w-]+)+(?:/\S*)?$") && Apps.Find(what) == null) { Wait(delegate { using (Process.Start("https://" + what)) { } }, null); return null; }
                string folder = Apps.Folder(what), panel = Apps.Panel(what); if (folder != null || panel != null) { Wait(delegate { using (panel != null ? Process.Start(panel) : Process.Start("explorer.exe", folder)) { } }, null); return null; }
                string[] a = Apps.Find(what); if (a == null) { string site = Apps.Site(what, null); if (site == null) return "Não achei “" + what + "” instalado."; Wait(delegate { using (Process.Start(site)) { } }, null); return null; } bool desk = a[1].StartsWith("atalho:"); if (Guard.Shut(desk ? Path.GetFileNameWithoutExtension(a[2]) : "", a[0], "", never) != null || desk && Regex.IsMatch(a[2], @"\.(?:bat|cmd|ps1|vbs|js|wsf|hta|reg|msc)$", RegexOptions.IgnoreCase)) return "Isso eu não abro. Terminal, senhas, banco e segurança ficam só com você.";
                string plain = Talk.Plain(a[0]); Win open = Windows().Find(delegate(Win x) { string t = Talk.Plain(x.Title); return t == plain || t.EndsWith(" - " + plain) || t.EndsWith(" – " + plain) || Talk.Plain(x.App) == plain.Replace(" ", ""); }); if (open != null && Front(open.H)) { target = open.H; return null; }
                Wait(delegate { using (desk ? Process.Start("explorer.exe", "\"" + a[1].Substring(7) + "\"") : Process.Start("explorer.exe", "shell:AppsFolder\\" + a[1])) { } }, plain); return null;
            }
            catch (System.ComponentModel.Win32Exception) { return "O Windows não conseguiu abrir " + what + "."; } catch (FileNotFoundException) { return "Não achei " + what + "."; }
        }
        /// Opens something and stays until its window is in front: a new one, or one that changed its title. Eight seconds at most.
        void Wait(Action open, string name)
        {
            Dictionary<IntPtr, string> was = new Dictionary<IntPtr, string>(); foreach (Win w in Windows()) was[w.H] = w.Title; IntPtr front = Root(GetForegroundWindow()); open(); target = IntPtr.Zero; Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 8000)
            {
                Thread.Sleep(40); IntPtr f = Root(GetForegroundWindow()); foreach (Win w in Windows()) { string old; bool had = was.TryGetValue(w.H, out old); if (had && old == w.Title && (w.H != f || f == front)) continue; if (had && w.H != f && name == null && !Guard.Browser(w.App)) continue; if (name != null && !had && w.H != f && !Talk.Plain(w.Title + " " + w.App).Contains(name.Split(' ')[0])) continue; Front(w.H); target = w.H; return; } if (name == null && f != front && f != IntPtr.Zero) { target = f; return; }
            }
        }
        string Go(string title)
        {
            string want = Talk.Plain(title).Trim(); List<Win> l = Windows(); Win w = l.Find(delegate(Win x) { return Talk.Plain(x.Title) == want; }) ?? l.Find(delegate(Win x) { return Talk.Plain(x.Title).Contains(want.TrimEnd('…')); }) ?? l.Find(delegate(Win x) { return Talk.Plain(x.App) == want; }); if (w == null) return "Não achei a janela “" + title + "”."; string shut = Guard.Shut(w.App, w.Title, null, never); if (shut != null) return shut; if (!Front(w.H)) return "Não consegui trazer a janela para a frente."; target = w.H; return null;
        }
        /// Brings a window to the front. An empty mouse event first, because Windows only obeys the program that last had the user's attention.
        static bool Front(IntPtr h)
        {
            if (h == IntPtr.Zero) return false; if (Root(GetForegroundWindow()) == Root(h)) return true; if (IsIconic(h)) ShowWindow(h, 9); Send(new Input[] { new Input() }); SetForegroundWindow(h); for (int i = 0; i < 25; i++) { if (Root(GetForegroundWindow()) == Root(h)) return true; Thread.Sleep(20); } return false;
        }
        static bool Down(int[] keys)
        {
            Input[] l = new Input[keys.Length * 2]; for (int i = 0; i < keys.Length; i++) { bool far = keys[i] >= 33 && keys[i] <= 46 || keys[i] == 91 || keys[i] >= 173 && keys[i] <= 179; l[i].Kind = l[l.Length - 1 - i].Kind = 1; l[i].Key = l[l.Length - 1 - i].Key = (ushort)keys[i]; l[i].KeyFlags = far ? 1u : 0; l[l.Length - 1 - i].KeyFlags = (far ? 1u : 0) | 2; } return Send(l);
        }
        /// The letters in pieces: when the user starts typing or another window comes, it waits instead of mixing the two. A new line is Shift+Enter, which does not send a message.
        bool Type(string text)
        {
            foreach (string part in Regex.Split(text.Replace("\r", ""), "(\n)")) { if (part == "") continue; if (part == "\n") { if (!Down(new int[] { 16, 13 })) return false; continue; } for (int from = 0; from < part.Length; from += 40) { Yield(); if (!Front(target)) return false; string p = part.Substring(from, Math.Min(40, part.Length - from)); Input[] l = new Input[p.Length * 2]; for (int i = 0; i < p.Length; i++) { l[2 * i].Kind = l[2 * i + 1].Kind = 1; l[2 * i].Scan = l[2 * i + 1].Scan = p[i]; l[2 * i].KeyFlags = 4; l[2 * i + 1].KeyFlags = 6; } if (!Send(l)) return false; Thread.Sleep(4); } } return true;
        }
        string Tap(IntPtr window, int x, int y, int times, bool right)
        {
            Yield(); if (!Front(window)) return "Não consegui trazer a janela para a frente."; At p = new At(); p.X = x; p.Y = y; int id, own; GetWindowThreadProcessId(Root(WindowFromPoint(p)), out id); GetWindowThreadProcessId(window, out own); bool ours = id != own && (id == mine || Name(id) == "BoxBox"); if (ours) { Aside(true); GetWindowThreadProcessId(Root(WindowFromPoint(p)), out id); } try { if (id != own) return "Tem outra janela na frente desse ponto."; At was; GetCursorPos(out was); SetCursorPos(x, y); Thread.Sleep(12); Input[] l = new Input[times * 2]; for (int i = 0; i < times; i++) { l[2 * i].MouseFlags = right ? 8u : 2u; l[2 * i + 1].MouseFlags = right ? 16u : 4u; } bool ok = Send(l); Thread.Sleep(right ? 120 : 25); SetCursorPos(was.X, was.Y); return ok ? null : Refused; } finally { if (ours) Aside(false); }
        }
        const string Gone = "Isso mudou na tela antes de eu usar.";
        /// Uses the thing through what it offers; the mouse only when it offers nothing.
        string Click(Spot at, int times, bool right)
        {
            if (at.Kind == "escrito") return Tap(target, at.X + at.W / 2, at.Y + at.H / 2, times, right); IUIAutomationElement e = at.Thing as IUIAutomationElement; if (e == null) return Gone; if (at.Off) return "“" + Spot.Short(at.Name, 60) + "” está desligado agora."; if (!right && times == 1)
            {
                Action use = null; IUIAutomationInvokePattern i = Way<IUIAutomationInvokePattern>(e, Invoke_); IUIAutomationTogglePattern t = i != null ? null : Way<IUIAutomationTogglePattern>(e, Toggle_); IUIAutomationSelectionItemPattern s = i != null || t != null || at.Kind == "item" ? null : Way<IUIAutomationSelectionItemPattern>(e, Select_); IUIAutomationExpandCollapsePattern x = i != null || t != null || s != null ? null : Way<IUIAutomationExpandCollapsePattern>(e, Expand_); if (i != null) use = i.Invoke; else if (t != null) use = t.Toggle; else if (s != null) use = s.Select; else if (x != null) use = at.Mark == "aberto" ? (Action)x.Collapse : x.Expand;
                if (use != null) { bool bad = false; Thread go = new Thread(delegate() { try { use(); } catch (Exception) { bad = true; } }); go.IsBackground = true; go.Start(); go.Join(900); if (!bad) return null; } // a button that opens a dialog only comes back when the dialog closes
            }
            int[] o = Try<int[]>(delegate { IUIAutomationScrollItemPattern q = Way<IUIAutomationScrollItemPattern>(e, Scroll_); if (q != null) try { q.ScrollIntoView(); } catch (COMException) { } tagPOINT c; if (e.GetClickablePoint(out c) != 0) return new int[] { c.x, c.y }; tagRECT r = e.CurrentBoundingRectangle; return r.right - r.left < 1 ? null : new int[] { (r.left + r.right) / 2, (r.top + r.bottom) / 2 }; }, 1500); return o == null ? Gone : Tap(target, o[0], o[1], times, right);
        }
        string Write(Spot at, string text)
        {
            if (at != null && at.Kind == "escrito") { string no = Click(at, 1, false); if (no != null) return no; Thread.Sleep(60); at = null; }
            if (at != null)
            {
                IUIAutomationElement e = at.Thing as IUIAutomationElement; if (e == null) return Gone; if (at.Secret) return "Senha é você quem digita."; IUIAutomationValuePattern p = Guard.Browser(app) || text.IndexOf('\n') >= 0 ? null : Way<IUIAutomationValuePattern>(e, Value_); if (p != null && p.CachedIsReadOnly == 0) { string now = Try<string>(delegate { p.SetValue(text); return p.CurrentValue ?? ""; }, 1500); if (now == text) { Try<object>(delegate { e.SetFocus(); return null; }, 500); return null; } }
                Yield(); if (!Front(target)) return "Não consegui trazer a janela para a frente."; object done = Try<object>(delegate { e.SetFocus(); return e.CurrentHasKeyboardFocus != 0 ? e : null; }, 900); if (done == null) { string bad = Click(at, 1, false); if (bad != null) return bad; Thread.Sleep(40); } if (Hidden()) return "Senha é você quem digita."; if (!Down(new int[] { 17, 65 })) return Refused; Thread.Sleep(10); if (text == "") { Down(new int[] { 46 }); return null; } return Type(text) ? null : Lost(); 
            }
            Yield(); if (!Front(target)) return "Não consegui trazer a janela para a frente."; if (Hidden()) return "Senha é você quem digita."; return Type(text) ? null : Lost();
        }
        string Lost() { return Root(GetForegroundWindow()) == Root(target) ? Refused : "Outra janela entrou na frente enquanto eu escrevia."; }
        /// Is the cursor inside a password field? When that cannot be known, the answer is yes.
        bool Hidden() { object r = Try<object>(delegate { Begin(); IUIAutomationElement f = ui.GetFocusedElement(); return f == null ? (object)true : f.CurrentIsPassword != 0; }, 1200); return r == null || (bool)r; }
    }
}
