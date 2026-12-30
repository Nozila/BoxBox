using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Uia;

namespace BoxBox
{
    /// What the phone asked the mouse and the keyboard to do, already checked. Kind: m move, d and u button, w wheel, t text, k key, h key that stays down until it is let go, r mouse moved by so much, p the fingers are still there.
    sealed class Act_
    {
        public char Kind; public int X, Y, Key, With, Wall = -1; /* the monitor it was aimed at, by its place in the list; -1: the one being shown */ public string Text; internal const int Most = 64, Longest = 500;
        static readonly Dictionary<string, int> keys = new Dictionary<string, int> { { "esc", 27 }, { "tab", 9 }, { "enter", 13 }, { "back", 8 }, { "del", 46 }, { "ins", 45 }, { "home", 36 }, { "end", 35 }, { "pgup", 33 }, { "pgdn", 34 }, { "left", 37 }, { "up", 38 }, { "right", 39 }, { "down", 40 }, { "space", 32 }, { "win", 91 }, { "print", 44 }, { "plus", 0xBB }, { "minus", 0xBD }, { "shift", 16 }, { "ctrl", 17 }, { "alt", 18 }, { "volup", 0xAF }, { "voldn", 0xAE }, { "mute", 0xAD }, { "play", 0xB3 }, { "next", 0xB0 }, { "prev", 0xB1 } };
        /// Only the keys of this list exist for the phone. 0: no such key.
        internal static int Code(string s) { int k; if (string.IsNullOrEmpty(s)) return 0; if (keys.TryGetValue(s, out k)) return k; if (s.Length == 1 && (s[0] >= 'a' && s[0] <= 'z' || s[0] >= '0' && s[0] <= '9')) return char.ToUpperInvariant(s[0]); return s.Length < 4 && s[0] == 'f' && int.TryParse(s.Substring(1), out k) && k >= 1 && k <= 12 ? 111 + k : 0; }
        /// null when a single one is out of form: a page that sends that is not ours, so nothing of it is done.
        internal static List<Act_> Read(object list)
        {
            object[] all = list as object[]; if (all == null || all.Length > Most) return null; List<Act_> r = new List<Act_>(); foreach (object o in all)
            {
                object[] a = o as object[]; string kind = a == null || a.Length < 2 ? null : a[0] as string; if (kind == null || kind.Length != 1) return null; Act_ x = new Act_(); x.Kind = kind[0]; switch (x.Kind)
                {
                    case 'm': if (a.Length != 3 && a.Length != 4 || !(a[1] is int) || !(a[2] is int) || a.Length == 4 && (!(a[3] is int) || (int)a[3] < 0 || (int)a[3] > 254)) return null; x.X = (int)a[1]; x.Y = (int)a[2]; if (a.Length == 4) x.Wall = (int)a[3]; break;
                    case 'r': if (a.Length != 3 || !(a[1] is int) || !(a[2] is int)) return null; x.X = Math.Max(-600, Math.Min(600, (int)a[1])); x.Y = Math.Max(-600, Math.Min(600, (int)a[2])); break;
                    case 'h': x.Key = Code(a[1] as string); if (a.Length != 3 || x.Key == 0 || x.Key == 91 || !(a[2] is int) || (int)a[2] < 0 || (int)a[2] > 1) return null; x.With = (int)a[2]; break;
                    case 'p': if (a.Length != 2) return null; break;
                    case 'w': if (a.Length != 3 || !(a[1] is int) || !(a[2] is int)) return null; x.X = Math.Max(-2400, Math.Min(2400, (int)a[1])); x.Y = Math.Max(-2400, Math.Min(2400, (int)a[2])); break;
                    case 'd': case 'u': if (a.Length != 2 || !(a[1] is int) || (int)a[1] < 0 || (int)a[1] > 2) return null; x.Key = (int)a[1]; break;
                    case 't': x.Text = a[1] as string; if (a.Length != 2 || x.Text == null || x.Text.Length > Longest) return null; break;
                    case 'k': x.Key = Code(a[1] as string); if (a.Length != 3 || x.Key == 0 || !(a[2] is int) || (int)a[2] < 0 || (int)a[2] > 15) return null; x.With = (int)a[2]; break;
                    default: return null;
                }
                r.Add(x);
            }
            return r;
        }
        /// A pixel of the monitor the phone is looking at, on the whole desktop. Never leaves that monitor.
        internal static Point Place(Rectangle monitor, int x, int y) { return new Point(monitor.X + Math.Max(0, Math.Min(monitor.Width - 1, x)), monitor.Y + Math.Max(0, Math.Min(monitor.Height - 1, y))); }
    }

    /// One monitor, in real pixels. Id says which one it is for Windows; it stays here, the phone only gets a number.
    sealed class Wall { internal string Id; internal Rectangle Area, Work; /* without the taskbar */ internal bool Main; internal static Wall Of(string id, int x, int y, int w, int h) { return new Wall { Id = id, Area = new Rectangle(x, y, w, h), Work = new Rectangle(x, y, w, h), Main = x == 0 && y == 0 }; } }

    /// The monitors as they are now, the main one first and then from left to right. Nothing here asks Windows, so every arrangement can be invented in a test. Set changes whenever they do, from 1 to 255: a touch aimed at another arrangement is recognized by it.
    sealed class Walls
    {
        internal readonly Wall[] All; internal readonly int Set; readonly List<string> known; Walls(Wall[] all, int set, List<string> known) { All = all; Set = set; this.known = known; } internal static readonly Walls None = new Walls(new Wall[0], 0, new List<string>());
        /// The same object when nothing changed. A monitor keeps its number after others leave, and gets it back when it returns.
        internal Walls Next(Wall[] found)
        {
            List<Wall> l = new List<Wall>(); foreach (Wall w in found) if (w.Area.Width > 0 && w.Area.Height > 0) l.Add(w); l.Sort(delegate(Wall a, Wall b) { return a.Main != b.Main ? a.Main ? -1 : 1 : a.Area.X != b.Area.X ? a.Area.X.CompareTo(b.Area.X) : a.Area.Y.CompareTo(b.Area.Y); }); if (l.Count > 255) l.RemoveRange(255, l.Count - 255);
            bool same = Set != 0 && l.Count == All.Length; for (int i = 0; same && i < l.Count; i++) same = l[i].Id == All[i].Id && l[i].Area == All[i].Area && l[i].Main == All[i].Main; if (same) return this; List<string> k = new List<string>(known); foreach (Wall w in l) if (!k.Contains(w.Id)) k.Add(w.Id); return new Walls(l.ToArray(), Set % 255 + 1, k);
        }
        internal int Number(int i) { return known.IndexOf(All[i].Id) + 1; } internal int Find(int number) { for (int i = 0; i < All.Length; i++) if (Number(i) == number) return i; return -1; }
        /// Which monitor to show. asked: the place in the list that the page knows, of the arrangement set (0: a page that knows none). When the monitors changed since then, it stays on the one it was showing, and goes to the main one if that is gone. -1: there is no monitor.
        internal int Pick(int asked, int set, string watched) { if (All.Length == 0) return -1; if (set == 0 || set == Set) return asked >= 0 && asked < All.Length ? asked : 0; int i = Array.FindIndex(All, delegate(Wall w) { return w.Id == watched; }); return i < 0 ? 0 : i; }
        /// For the page: number, place, size and whether it is the main one.
        internal object[] Tell() { object[] r = new object[All.Length]; for (int i = 0; i < r.Length; i++) { Rectangle a = All[i].Area; r[i] = new object[] { Number(i), a.X, a.Y, a.Width, a.Height, All[i].Main ? 1 : 0 }; } return r; }

        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public int Size; public Box Whole, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Device { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key; }
        delegate bool Each(IntPtr monitor, IntPtr dc, IntPtr box, IntPtr mine); [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, Each each, IntPtr mine); [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref Info i); [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string name, uint n, ref Device d, uint how);
        static readonly object asking = new object(); static Wall[] last = new Wall[0]; static string lastOf;
        /// What Windows says now, in real pixels whatever the scale of each one. The list of the framework is not used: it is kept from the first time, with the invented positions of a program that believes in one scale.
        internal static Wall[] Ask()
        {
            lock (asking) using (Pixels.Real())
            {
                List<Info> l = new List<Info>(); StringBuilder all = new StringBuilder(); Each each = delegate(IntPtr m, IntPtr dc, IntPtr box, IntPtr mine) { Info i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); if (GetMonitorInfo(m, ref i)) { l.Add(i); all.Append(i.Name).Append(' ').Append(i.Whole.L).Append(' ').Append(i.Whole.T).Append(' ').Append(i.Whole.R).Append(' ').Append(i.Whole.B).Append(' ').Append(i.Flags & 1).Append(' ').Append(i.Work.L).Append(' ').Append(i.Work.T).Append(' ').Append(i.Work.R).Append(' ').Append(i.Work.B).Append('|'); } return true; };
                if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, each, IntPtr.Zero)) return last; GC.KeepAlive(each); string now = all.ToString(); if (now == lastOf) return last; List<Wall> r = new List<Wall>(); foreach (Info i in l) { string id = Which(i.Name); if (r.Exists(delegate(Wall w) { return w.Id == id; })) id += i.Name; r.Add(new Wall { Id = id, Area = Rectangle.FromLTRB(i.Whole.L, i.Whole.T, i.Whole.R, i.Whole.B), Work = Rectangle.FromLTRB(i.Work.L, i.Work.T, i.Work.R, i.Work.B), Main = (i.Flags & 1) != 0 }); } lastOf = now; return last = r.ToArray();
            }
        }
        /// The monitor behind a place of the desktop. The name of the place, DISPLAY1, passes to another monitor when one leaves, so it is only used when there is nothing better.
        static string Which(string place) { Device d = new Device(); for (uint n = 0; n < 16; n++) { d.Size = Marshal.SizeOf(typeof(Device)); if (!EnumDisplayDevices(place, n, ref d, 1)) break; if ((d.Flags & 1) != 0 && !string.IsNullOrEmpty(d.Id)) return d.Id; } return place; }
    }

    /// The mouse and the keyboard of this computer.
    interface IWrist { void Move(Point p); /* from where it is, as games read it */ void Slide(int x, int y); void Hold(int key, bool down); void Button(int which, bool down); void Wheel(int down, int right); void Key(int key, int with); void Text(string s); /* a password is being asked for */ bool Secret(); /* the desktop of the user is on the screen, not the one of Windows */ bool Here(); /* why nothing can be done in the program in front, or null */ string Barred(); void Lock(); }

    sealed class Wrist : IWrist
    {
        [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public int Kind; [FieldOffset(8)] public int X; [FieldOffset(12)] public int Y; [FieldOffset(16)] public int Data; [FieldOffset(20)] public uint MouseFlags; [FieldOffset(8)] public ushort Key; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint KeyFlags; [FieldOffset(24)] public long KeyMark; [FieldOffset(32)] public long MouseMark; }
        [DllImport("user32", SetLastError = true)] static extern uint SendInput(uint n, Input[] i, int size); [DllImport("user32")] static extern bool SetCursorPos(int x, int y); [DllImport("user32")] static extern int GetSystemMetrics(int what); [DllImport("user32")] static extern uint MapVirtualKey(uint key, uint how); [DllImport("user32")] static extern bool LockWorkStation();
        [DllImport("user32", SetLastError = true)] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access); [DllImport("user32")] static extern bool CloseDesktop(IntPtr d); [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr o, int what, StringBuilder b, int size, out int need);
        [DllImport("user32")] static extern IntPtr GetForegroundWindow(); [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
        int last; /* when it last did something, on the clock of Windows */ internal int Last { get { return Thread.VolatileRead(ref last); } }
        /// Everything carries the mark that the other parts of the program already know as not being the user.
        void Send(params Input[] l) { for (int i = 0; i < l.Length; i++) if (l[i].Kind == 1) l[i].KeyMark = Takeover.Stamp; else l[i].MouseMark = Takeover.Stamp; Thread.VolatileWrite(ref last, Environment.TickCount); SendInput((uint)l.Length, l, 40); Thread.VolatileWrite(ref last, Environment.TickCount); }
        static Input Mouse(uint how, int data) { Input i = new Input(); i.MouseFlags = how; i.Data = data; return i; }
        /// The whole desktop is measured in real pixels too, or the click falls beside the place on a computer with two scales.
        public void Move(Point p) { using (Pixels.Real()) { Input i = Mouse(0xC001, 0); i.X = Hands.Scale(p.X, GetSystemMetrics(76), GetSystemMetrics(78)); i.Y = Hands.Scale(p.Y, GetSystemMetrics(77), GetSystemMetrics(79)); Send(i); } }
        public void Slide(int x, int y) { Input i = Mouse(1, 0); i.X = x; i.Y = y; Send(i); } public void Hold(int key, bool down) { Send(Press(key, down)); }
        public void Button(int which, bool down) { Send(Mouse(which < 2 ? Fingers.Flag(which == 1, !down, GetSystemMetrics(23) != 0) : down ? 32u : 64u, 0)); }
        public void Wheel(int down, int right) { if (down != 0) Send(Mouse(0x800, -down)); if (right != 0) Send(Mouse(0x1000, right)); }
        static bool Far(int k) { return k >= 33 && k <= 40 || k == 45 || k == 46 || k == 91 || k == 44 || k >= 0xAD && k <= 0xB3; }
        static Input Press(int k, bool down) { Input i = new Input(); i.Kind = 1; i.Key = (ushort)k; i.Scan = (ushort)MapVirtualKey((uint)k, 0); i.KeyFlags = (Far(k) ? 1u : 0) | (down ? 0u : 2u); return i; }
        /// Goes down and up in one go, with what is held along: a connection that dies in the middle never leaves Ctrl pressed.
        public void Key(int key, int with) { List<Input> l = new List<Input>(); int[] mods = { 17, 18, 16, 91 }; for (int i = 0; i < 4; i++) if ((with & 1 << i) != 0) l.Add(Press(mods[i], true)); l.Add(Press(key, true)); l.Add(Press(key, false)); for (int i = 3; i >= 0; i--) if ((with & 1 << i) != 0) l.Add(Press(mods[i], false)); Send(l.ToArray()); }
        /// Letters go as letters, whatever the keyboard of this computer is, so accents and other alphabets arrive as they were written.
        public void Text(string s) { List<Input> l = new List<Input>(); foreach (char c in s) { if (c == '\r') continue; if (c == '\n' || c == '\t') { l.Add(Press(c == '\n' ? 13 : 9, true)); l.Add(Press(c == '\n' ? 13 : 9, false)); continue; } if (char.IsControl(c)) continue; for (int up = 0; up < 2; up++) { Input i = new Input(); i.Kind = 1; i.Scan = c; i.KeyFlags = 4u | (up == 1 ? 2u : 0); l.Add(i); } } if (l.Count > 0) Send(l.ToArray()); }
        public bool Here() { IntPtr d = OpenInputDesktop(0, false, 1); if (d == IntPtr.Zero) return false; try { StringBuilder b = new StringBuilder(64); int need; return GetUserObjectInformation(d, 2, b, 128, out need) && b.ToString() == "Default"; } finally { CloseDesktop(d); } }
        /// Asks what screen readers ask. A program that does not answer in time cannot be told, and then it is not held.
        public bool Secret()
        {
            bool r = false; Thread t = new Thread(delegate() { try { IUIAutomation u = (IUIAutomation)Activator.CreateInstance(System.Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"))); IUIAutomationElement e = u.GetFocusedElement(); r = e != null && e.CurrentIsPassword != 0; } catch (COMException) { } catch (InvalidCastException) { } catch (InvalidOperationException) { } catch (ArgumentException) { } catch (UnauthorizedAccessException) { } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start(); return t.Join(350) && r;
        }
        int judged; string verdict;
        /// Input made by a program can get somebody banned, so a game with anti-cheat is only watched.
        public string Barred() { int game = Reach.One.Game, front; if (game == 0) return null; GetWindowThreadProcessId(GetForegroundWindow(), out front); if (front != game) return null; if (judged == game) return verdict; string exe = null, name = null; try { using (Process p = Process.GetProcessById(game)) { name = p.ProcessName; exe = p.MainModule.FileName; } } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } catch (System.ComponentModel.Win32Exception) { } verdict = Shield.Why(exe, name); judged = game; return verdict; }
        public void Lock() { LockWorkStation(); }
    }

    /// The window at the computer: the question, and then the notice that stays while somebody watches.
    interface ISill : IDisposable { bool Ask(string title, string who, string text, int seconds, Action<bool> answer); /* a notice without a mouse to listen to */ bool Tell(string text, Action stop); bool Show(string who, Action stop, Action taken); void Hide(); string Read(); bool Write(string text); }

    /// A phone that watches and uses this computer. One at a time, only while it is allowed, and nothing of it is written anywhere.
    sealed class Live : IDisposable
    {
        internal const int Prompt = 30000, Gone = 20000, Idle = 600000, Quiet = 60000, Back = 120000 /* how long a phone that fell may still come back */, Salted = 15000, Yields = 1500, Loose = 3000, Ahead = 3, Wait = 4000;
        readonly Func<Door> door; readonly Action<Action<Phones>> edit; readonly Func<bool> locked; readonly Func<long> now; readonly ISill sill; readonly Func<Wall[]> monitors; readonly Func<Rectangle, IEye> open; readonly IWrist wrist; readonly IPacker packer; readonly Stopwatch watch = Stopwatch.StartNew(); readonly object gate = new object();
        string state = "off", print, key, who, why, mark, salt; bool rejoins; readonly object plates = new object(); int turn, held; long left, salted, since, touched, used, pressed, yield = -1; List<string> trusted; readonly Dictionary<string, long> refused = new Dictionary<string, long>(); Timer beat;
        public Live(Func<Door> door, Action<Action<Phones>> edit, Func<bool> locked, Func<long> now, ISill sill, Func<Wall[]> monitors, Func<Rectangle, IEye> open, IWrist wrist, IPacker packer) { this.door = door; this.edit = edit; this.locked = locked; this.now = now; this.sill = sill; this.monitors = monitors; this.open = open; this.wrist = wrist; this.packer = packer; }
        /// The real one.
        internal static Live Make(Config config, Func<bool> locked) { Stopwatch w = Stopwatch.StartNew(); Wrist h = new Wrist(); return new Live(delegate { return Phones.Box.Now.Door; }, delegate(Action<Phones> a) { Phones.Box.Edit(a); }, locked, delegate { return w.ElapsedMilliseconds; }, new Sill(config, h), Walls.Ask, delegate(Rectangle r) { return new Eye(r); }, h, new Jpeg()) { Moves = delegate(int x, int y, int bits) { return Media_.Mover.Make(x, y, bits); }, Plays = delegate { return new Loop(); } }; }
        internal string State { get { lock (gate) return state; } } internal bool Watched { get { lock (gate) return state == "on"; } }

        /// Everything the page can ask. code: the answer of the panel; raw: a frame, when that is what was asked.
        public object Do(string what, object body, Guest g, out int code, out byte[] raw)
        {
            raw = null; code = 200; if (body == null) { code = 400; return Ai.Map(); } Door d = door(); if (!d.On || !d.Live) { End("off"); code = 403; return Ai.Map("state", "off", "why", "off"); }
            if (what == "ask") return Ask(g, Ai.Yes(body, "back"), out code); if (what == "how") return How(g); if (what == "back") return Rejoin(g, body, out code); if (what == "end") { bool asks; lock (gate) asks = (state == "asking" || state == "away") && print == g.Print; if (asks) { End("phone"); return How(g); } } string k = Ai.Get(body, "key") as string; if (!Mine(g, k)) { code = 409; return How(g); }
            switch (what)
            {
                case "look": raw = Look(body, k); if (raw == null) code = Mine(g, k) ? 429 : 409; return How(g);
                case "touch": { Dictionary<string, object> r = Touch(body, k, out code); r["at"] = (long)Tenths(); return r; } // the clock of this computer, so that the page can tell how long a touch takes to show
                case "sound": { if (!d.Sound || Plays == null) { code = 403; return Ai.Map(); } Echo e; lock (gate) e = echo ?? (echo = new Echo(Plays, Tenths)); raw = e.Next(delegate { return Now(k) && !locked(); }); if (raw == null) code = Now(k) ? 429 : 409; return How(g); }
                case "walls": { Walls w = Survey(0); return Ai.Map("state", "on", "set", w.Set, "walls", w.Tell()); }
                case "end": End("phone"); return Ai.Map("state", "off", "why", "phone");
                case "clip": { if (locked() || !wrist.Here()) { code = 423; return Ai.Map(); } lock (gate) used = now(); string t = Ai.Get(body, "text") as string; if (t == null) { t = sill.Read(); if (t == null) code = 404; return Ai.Map("text", t); } if (t.Length > 20000 || !sill.Write(t)) code = 400; return Ai.Map(); }
                case "lock": End("shut"); wrist.Lock(); return Ai.Map("state", "off", "why", "shut");
                default: code = 404; return Ai.Map();
            }
        }
        internal Func<IPlaying> Plays; Echo echo; void Hush() { Echo e; lock (gate) { e = echo; echo = null; } if (e != null) e.End(); }
        bool Now(string k) { lock (gate) return state == "on" && key == k; }
        bool Mine(Guest g, string k) { lock (gate) { if (state != "on" || g == null || g.Print != print || k == null || k != key) return false; touched = now(); return true; } }
        Dictionary<string, object> How(Guest g) { lock (gate) { bool me = g != null && g.Print == print; return Ai.Map("state", me ? state : "off", "key", me && state == "on" ? key : null, "back", me && rejoins && state == "on" ? Back / 1000 : 0, "why", me && state == "off" ? why : null); } }

        /// A phone that was not trusted here waits for a yes at the computer. After a no, it cannot insist for a minute.
        object Ask(Guest g, bool back, out int code)
        {
            code = 200; int mine; bool again = false; string name = g.Who; if (locked() || !wrist.Here()) { code = 423; return Ai.Map("state", "off", "why", "shut"); } lock (gate)
            {
                long t = now(), at; if (state == "away" && print == g.Print) Off_("gone"); /* it lost its key, so it is a new request like any other */ if (state != "off" && print != g.Print) { code = 409; return Ai.Map("state", "off", "why", "busy"); } if (state == "asking") return How(g);
                if (state == "on") { key = Phone.Secret(32); mark = null; rejoins = back; touched = t; Fresh(); again = true; } /* the page was opened again by the same phone */
                else if (refused.TryGetValue(g.Print, out at) && t - at < Quiet) { code = 429; return Ai.Map("state", "off", "why", "no", "wait", (Quiet - (t - at) + 999) / 1000); }
                mine = again ? turn : ++turn; if (!again) { state = "asking"; rejoins = back; why = null; print = g.Print; who = name; since = t; if (beat == null) beat = new Timer(delegate { Tick(); }, null, 1000, 1000); }
            }
            if (again) { Release(); nudge.Set(); return How(g); } /* what the page of before had down is let go */
            if (g.Trust) { Begin(mine); return How(g); } bool asked; lock (plates) asked = sill.Ask(Lang.T("Deixar ver e usar esta tela?"), name, door().Sound ? Lang.T("Esse aparelho verá esta tela, ouvirá o som do computador e poderá usar o mouse e o teclado, até você parar.") : Lang.T("Esse aparelho verá tudo que aparecer aqui e poderá usar o mouse e o teclado, até você parar."), Prompt / 1000, delegate(bool yes) { Answer(mine, yes); }); if (!asked) Answer(mine, false); return How(g);
        }
        void Answer(int mine, bool yes) { lock (gate) { if (state != "asking" || turn != mine) return; if (!yes) { refused[print] = now(); Off_("no"); } } if (yes) Begin(mine); else sill.Hide(); }
        /// Nobody watches before the notice is on the screen: without it, there is no session.
        void Begin(int mine)
        {
            bool shown; lock (plates) shown = sill.Show(who, delegate { End("stop"); }, Taken); if (!shown) { lock (gate) if (turn == mine) Off_("no"); return; }
            List<string> l = new List<string>(); foreach (Guest g in door().Guests) if (g.Trust) l.Add(g.Print); bool late = false; lock (gate) { if (state != "asking" || turn != mine) late = state == "off"; else { state = "on"; key = Phone.Secret(32); touched = used = now(); trusted = l; held = 0; yield = -1; Fresh(); } } if (late) { sill.Hide(); return; } int a, b; ThreadPool.GetMinThreads(out a, out b); if (a < 16) ThreadPool.SetMinThreads(16, b); // requests that wait for the screen to change must not hold back a touch
        }
        /// The phone stopped talking. What it held is let go, nothing of the screen is looked at any more, and the notice stays, now saying that it is being waited for. The yes of the person is for this session: it lasts two more minutes, and only for who proves to have its key.
        void Pause()
        {
            int mine; lock (gate) { if (state != "on" || now() - touched <= Gone) return; state = "away"; left = now(); mark = null; mine = ++turn; } Hush(); Release(); nudge.Set(); ThreadPool.QueueUserWorkItem(delegate { lock (eyes) if (State != "on") Blind(); });
            bool shown; lock (plates) { lock (gate) if (turn != mine) return; shown = sill.Tell(who + Lang.T(" perdeu a conexão. Espero 2 minutos"), delegate { End("stop"); }); } bool late; lock (gate) late = state == "off"; if (late) sill.Hide(); else if (!shown) { lock (gate) if (turn != mine) return; End("gone"); }
        }
        /// A clean start after the line fell: each side proves that it has the key of the session without showing it, and both calculate the next one, which never travels. What was sent with the old key and arrives late is worth nothing.
        /// First the page sends a number of its own; the computer answers with another one and with its proof. Then the page sends its proof.
        object Rejoin(Guest g, object body, out int code)
        {
            code = 200; string n = Ai.Get(body, "n") as string, proof = Ai.Get(body, "proof") as string; if (n == null || n.Length < 22 || n.Length > 64 || !Array.TrueForAll(n.ToCharArray(), delegate(char c) { return c < 128 && (char.IsLetterOrDigit(c) || c == '-' || c == '_'); })) { code = 400; return Ai.Map(); } if (locked()) { End("shut"); code = 409; return How(g); }
            bool wrong = false, was; int mine = 0; string next = null; lock (gate)
            {
                was = state == "on"; if (!was && state != "away" || print != g.Print || !rejoins) { code = 409; return How(g); }
                if (proof == null) { mark = n; salt = Phone.Secret(32); salted = now(); if (was) touched = salted; return Ai.Map("state", "back", "salt", salt, "proof", Vow(key, "computador", mark, salt)); }
                if (mark == null || mark != n || now() - salted > Salted) { code = 409; return Ai.Map("state", "back", "why", "again"); }
                wrong = !Same(Vow(key, "celular", mark, salt), proof); if (!wrong) { next = Vow(key, "chave", mark, salt); if (was) { key = next; touched = now(); Fresh(); } else mine = ++turn; } mark = null;
            }
            if (wrong) { End("gone"); code = 409; return How(g); } if (was) { Release(); nudge.Set(); return Ai.Map("state", "on"); }
            bool shown; lock (plates) { lock (gate) if (turn != mine) { code = 409; return How(g); } shown = sill.Show(who, delegate { End("stop"); }, Taken); } if (!shown) { lock (gate) if (turn != mine) { code = 409; return How(g); } End("gone"); code = 409; return How(g); }
            bool late; lock (gate) { late = turn != mine || state != "away"; if (!late) { state = "on"; key = next; mark = null; touched = now(); held = 0; yield = -1; Fresh(); } } if (late) { bool off; lock (gate) off = state == "off"; if (off) sill.Hide(); code = 409; return How(g); } return Ai.Map("state", "on");
        }
        /// What only who has the key can calculate. The same thing is in src/painel/tela.js.
        internal static string Vow(string key, string what, string mark, string salt) { using (System.Security.Cryptography.HMACSHA256 h = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes(key))) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes("box-box tela 1|" + what + "|" + mark + "|" + salt))).Replace("-", "").ToLowerInvariant(); }
        /// Takes the same time whatever the difference is.
        internal static bool Same(string a, string b) { if (a == null || b == null || a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }
        void Off_(string because) { state = "off"; why = because; key = mark = null; turn++; if (beat != null) beat.Dispose(); beat = null; }
        /// Ends it for whoever is watching, and lets go of what was being held.
        internal void End(string because)
        {
            lock (gate) { if (state == "off") return; if (because == "stop") refused[print] = now(); Off_(because); } Hush(); Release(); nudge.Set(); sill.Hide(); ThreadPool.QueueUserWorkItem(delegate { lock (eyes) if (State != "on") Blind(); });
        }
        /// Once a second: whoever left, whoever fell asleep, and what changed in the settings.
        internal void Tick()
        {
            string end = null; long t = now(); bool loose, fell = false; lock (gate) { if (state == "off") return; if (state == "asking") { if (t - since > Prompt) end = "late"; } else if (state == "away") { if (t - left > Back) end = "gone"; } else if (t - touched > Gone) { fell = rejoins; if (!fell) end = "gone"; } else if (t - used > Idle) end = "idle"; loose = (held != 0 || down.Count > 0) && t - pressed > Loose; }
            Door d = door(); if (!d.On || !d.Live) end = "off"; else if (!d.Guests.Exists(delegate(Guest g) { return g.Print == print; })) end = "gone"; else if (locked()) end = "shut"; if (loose) Release(); if (end == "late") { lock (gate) if (print != null) refused[print] = t; } if (end != null) { End(end); return; } if (fell) Pause(); Echo e; lock (gate) e = echo; if (e != null) { if (d.Sound) e.Look(); else Hush(); }
            // Who is being allowed for a while cannot use the mouse it was lent to make that last forever.
            List<string> was; lock (gate) was = state == "on" || state == "away" ? trusted : null; if (was != null && d.Guests.Exists(delegate(Guest g) { return g.Trust && !was.Contains(g.Print); })) edit(delegate(Phones x) { foreach (Guest g in x.Door.Guests) if (g.Trust && !was.Contains(g.Print)) g.Trust = false; });
        }
        public void Dispose() { End("off"); lock (eyes) Blind(); sill.Dispose(); }

        // ---- the hand of the phone
        /// The person at the computer moved the real mouse or typed: the phone stops at once, and only comes back when they have stopped for a moment.
        internal void Taken() { lock (gate) { if (state != "on") return; yield = now() + Yields; } Release(); nudge.Set(); }
        internal bool Yielding { get { lock (gate) return yield >= 0 && now() < yield; } }
        readonly List<int> down = new List<int>(); const int Fingers = 10;
        void Release() { int h; int[] k; lock (gate) { h = held; held = 0; k = down.ToArray(); down.Clear(); } foreach (int x in k) wrist.Hold(x, false); for (int i = 0; i < 3; i++) if ((h & 1 << i) != 0) wrist.Button(i, false); }
        readonly object line = new object(); string lineOf; int next; bool secret; long lookedAt = -9999;
        /// Requests can overtake each other on the way, so each one has its place. One that does not come in a third of a second is given up, and if it comes later it is thrown away.
        Dictionary<string, object> Touch(object body, string k, out int code)
        {
            code = 200; List<Act_> l = Act_.Read(Ai.Get(body, "do")); object n_ = Ai.Get(body, "n"); if (l == null || !(n_ is int)) { code = 400; return Ai.Map(); } int n = (int)n_; string no = null; lock (line)
            {
                if (lineOf != k) { if (!Now(k)) { code = 409; return Ai.Map(); } lineOf = k; next = 0; } // each session counts from zero
                long late = watch.ElapsedMilliseconds + 300; while (n > next) { long left = late - watch.ElapsedMilliseconds; if (left <= 0 || !System.Threading.Monitor.Wait(line, (int)left)) break; } if (lineOf != k) { code = 409; return Ai.Map(); } /* the key changed while it waited: its place is in the count of before, and would make everything of the new one look old */ if (n < next) return Ai.Map("old", true); next = n + 1; try
                {
                    lock (gate) { if (state != "on" || key != k) { code = 409; return Ai.Map(); } if (l.Count > 0) used = now(); } if (l.Count == 0) return Ai.Map(); if (locked() || !wrist.Here()) return Ai.Map("no", "dark"); no = wrist.Barred(); if (no != null) { Release(); return Ai.Map("no", "game", "say", no); }
                    // The monitors changed since the phone saw them: a click aimed at the old arrangement would land on something else.
                    if (l.Exists(delegate(Act_ a) { return "mdwr".IndexOf(a.Kind) >= 0; })) { Walls w = Survey(100); int set = Int(body, "s"); if (w.All.Length == 0 || set != 0 && set != w.Set || l.Exists(delegate(Act_ a) { return a.Wall >= w.All.Length; })) { Release(); return Ai.Map("no", w.All.Length == 0 ? "none" : "moved"); } }
                    foreach (Act_ a in l) { if (Yielding) { no = "yield"; break; } if (!Now(k)) break; if ((a.Kind == 't' || a.Kind == 'k' || a.Kind == 'h' && a.With == 1) && Hidden()) { no = "secret"; continue; } if (Yielding) { no = "yield"; break; } if (!Now(k)) break; /* asking about the password takes a moment, and the person may have stopped it meanwhile */ One(a); if ((a.Kind == 'd' || a.Kind == 'h' && a.With == 1) && (Yielding || !Now(k))) { Drop(a); break; } }
                }
                finally { System.Threading.Monitor.PulseAll(line); }
            }
            nudge.Set(); return no == null ? Ai.Map() : Ai.Map("no", no);
        }
        /// Whether a password is being typed. Remembered for a moment, and forgotten when something can have changed the field.
        bool Hidden() { long t = watch.ElapsedMilliseconds; if (t - lookedAt > 250) { secret = wrist.Secret(); lookedAt = watch.ElapsedMilliseconds; } return secret; }
        /// It ended, or the person took the mouse, in the very moment of a press: what let go of everything may have come before it, and nothing else would come after.
        void Drop(Act_ a) { lock (gate) { if (a.Kind == 'd') held &= ~(1 << a.Key); else down.Remove(a.Key); } if (a.Kind == 'd') wrist.Button(a.Key, false); else wrist.Hold(a.Key, false); }
        void One(Act_ a)
        {
            switch (a.Kind)
            {
                case 'm': { Walls w = land; Rectangle r = a.Wall < 0 ? seen : a.Wall < w.All.Length ? w.All[a.Wall].Area : new Rectangle(); if (r.Width > 0) wrist.Move(Act_.Place(r, a.X, a.Y)); lock (gate) pressed = now(); break; }
                case 'd': lock (gate) { held |= 1 << a.Key; pressed = now(); } wrist.Button(a.Key, true); lookedAt = -9999; break;
                case 'u': { bool was; lock (gate) { was = (held & 1 << a.Key) != 0; held &= ~(1 << a.Key); } if (was) wrist.Button(a.Key, false); lookedAt = -9999; break; }
                case 'r': wrist.Slide(a.X, a.Y); lock (gate) pressed = now(); break; case 'p': lock (gate) pressed = now(); break;
                case 'h': { bool go; lock (gate) { pressed = now(); if (a.With == 0) go = down.Remove(a.Key); else { go = !down.Contains(a.Key) && down.Count < Fingers; if (go) down.Add(a.Key); } } if (go) wrist.Hold(a.Key, a.With == 1); lookedAt = -9999; break; }
                case 'w': wrist.Wheel(a.X, a.Y); break; case 't': wrist.Text(a.Text); if (a.Text.IndexOfAny(new char[] { '\t', '\n' }) >= 0) lookedAt = -9999; break; case 'k': wrist.Key(a.Key, a.With); lookedAt = -9999; break;
            }
        }

        // ---- the eye of the phone
        readonly object eyes = new object(), marks = new object(); readonly AutoResetEvent nudge = new AutoResetEvent(false); int looking; IEye eye; Quilt quilt; Rhythm pace = new Rhythm(); readonly long[] took = new long[32]; readonly int[] weight = new int[32]; readonly bool[] mends = new bool[32]; int number, acked, epoch = -1; int asked = -1; /* the newest round that somebody asked for */ long last = -9999, changed; Rectangle seen; int[] shown; string watched; int showing;
        readonly object surveying = new object(); volatile Walls land = Walls.None; long walled = -9999;
        /// The monitors, asked again when the answer is older than so many milliseconds. When they changed, nothing stays pressed.
        internal Walls Survey(int age) { bool other = false; Walls r; lock (surveying) { long at = watch.ElapsedMilliseconds; if (at - walled > age || age == 0) { r = land.Next(monitors()); walled = at; other = r != land && land.Set != 0; land = r; } r = land; } if (other) Release(); return r; }
        void Fresh() { lock (marks) { pace = new Rhythm(); number = acked = 0; } epoch = -1; Thread.VolatileWrite(ref asked, -1); shown = null; }
        internal Func<int, int, int, IMover> Moves; IMover mover; long filmed = -9999; readonly ParallelOptions hands = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2)) }; uint Tenths() { return unchecked((uint)(watch.ElapsedTicks * 10000 / Stopwatch.Frequency)); }
        /// A game, a film or a page that rolls is worth a video. Letters being written are not: as pictures they stay sharp and weigh less.
        bool Much(List<Rectangle> l, long at) { if (Moves == null) return false; long n = 0; foreach (Rectangle r in l) n += (long)r.Width * r.Height; double part = (double)n / Math.Max(1, (long)seen.Width * seen.Height); if (part < (at - filmed < 600 ? .03 : .12)) return false; filmed = at; return true; }
        /// The whole screen as the next picture of the video. null when this Windows cannot: then it never asks again and everything goes as pictures.
        byte[] Film(out bool first, out Rectangle all)
        {
            first = false; int cut = pace.Scale < 100 || seen.Width > 2560 ? 2 : 1, w = seen.Width / cut & ~1, h = seen.Height / cut & ~1; all = new Rectangle(0, 0, w * cut, h * cut); try { if (mover == null || mover.Wide != w || mover.High != h) { if (mover != null) mover.Dispose(); mover = Moves(w, h, pace.Bits); if (mover == null) { Moves = null; return null; } } mover.Rate(pace.Bits); return mover.Next(eye.Bits, eye.Stride, seen.Width, seen.Height, out first); } catch (COMException) { Moves = null; if (mover != null) mover.Dispose(); mover = null; return null; }
        }
        void Blind() { if (mover != null) mover.Dispose(); mover = null; if (eye != null) eye.Dispose(); if (quilt != null) quilt.Dispose(); eye = null; quilt = null; seen = new Rectangle(); }
        /// The page says what it painted. The time since that picture was taken is the real delay, there and back.
        void Heard(int round, int painted) { lock (marks) { if (round != epoch || painted < 1 || painted > number || number - painted >= took.Length) return; long now_ = watch.ElapsedMilliseconds; if (painted > acked) { acked = painted; int i = painted % took.Length; long d = now_ - took[i]; pace.Heard(d, weight[i]); if (mends[i]) pace.Mended(d); } if (number > acked) pace.Late(acked + 1, now_ - took[(acked + 1) % took.Length]); } }
        /// How long the next picture still has to wait: the pace of the network and of this computer and, when as many as the network takes are on the way, the time they usually need to arrive. Nothing is taken meanwhile, so what goes later is newer, and never a queue.
        long Rest(long at) { lock (marks) { long gone = at - last, rest = pace.Every - gone; return number - acked >= pace.Ahead ? Math.Max(rest, Math.Min(Wait / 2, pace.Delay) - gone) : rest; } }
        static int Int(object body, string name) { object o = Ai.Get(body, name); return o is int ? (int)o : 0; }
        /// The picture is taken when there is somebody to take it to: there is no queue, and what leaves is always the newest. null: the session is over, or too many requests at once.
        internal byte[] Look(object body, string k)
        {
            if (!Now(k)) return null; /* one of the page of before says nothing about the count of the new one, not even that it asked */ Times time = Int(body, "v") < 2 ? null : new Times { Came = Tenths(), Now = Tenths }; bool film = time != null && Int(body, "h") == 1; int round = Int(body, "k"), which = Int(body, "m"); for (int was; round > (was = Thread.VolatileRead(ref asked)); ) if (Interlocked.CompareExchange(ref asked, round, was) == was) { nudge.Set(); break; } Heard(round, Int(body, "a")); if (Interlocked.Increment(ref looking) > Ahead) { Interlocked.Decrement(ref looking); return null; } try
            {
                using (Pixels.Real()) lock (eyes)
                {
                    long until = watch.ElapsedMilliseconds + Wait; if (!Now(k)) return null; /* one of the page of before, still in line, must not say where the count of the new one is */ if (round < epoch) return null; if (round != epoch) { lock (marks) { epoch = round; number = acked = 0; } shown = null; if (quilt != null) quilt.Forget(); if (mover != null) mover.Fresh(); } pace.Taste = Math.Max(0, Math.Min(2, Int(body, "q"))); while (true)
                    {
                        lock (gate) if (state != "on" || key != k) return null; if (round < Thread.VolatileRead(ref asked)) return null; /* another monitor, or a phone that came back: a still screen must not keep the new request waiting behind the old ones */ long rest = Rest(watch.ElapsedMilliseconds); if (rest > 0) { Thread.Sleep((int)Math.Min(25, rest)); if (rest > 25) continue; } byte flags = Yielding ? Frame_.Yields : (byte)0; long at = watch.ElapsedMilliseconds; bool dark = locked() || !wrist.Here(); Walls here = Survey(250);
                        if (!dark) { int i = here.Pick(which, Int(body, "s"), watched); Rectangle want = i < 0 ? new Rectangle() : here.All[i].Area; if (i >= 0) { watched = here.All[i].Id; showing = i; } if (i < 0) dark = true; else if (eye == null || eye.Where != want) { Blind(); try { eye = open(want); quilt = new Quilt(want.Width, want.Height); seen = want; } catch (InvalidOperationException) { dark = true; } } }
                        double t0 = watch.Elapsed.TotalMilliseconds, t1 = t0, t2 = t0; uint shot = Tenths(); if (!dark) dark = !eye.Take(); t1 = watch.Elapsed.TotalMilliseconds; if (dark) flags |= Frame_.Dark; int x = -1, y = -1; List<Rectangle> l = new List<Rectangle>(); byte[] moved = null; bool first = false; Rectangle all = new Rectangle(); bool mend = false; int quality = pace.Quality, scale = pace.Scale; if (!dark) { eye.Cursor(out x, out y); l = quilt.Changed(eye.Bits); t2 = watch.Elapsed.TotalMilliseconds; if (l.Count > 0) { changed = at; if (film && Much(l, at)) moved = Film(out first, out all); } else if (at - changed > (pace.Level > 3 ? 1500 : 400)) { quality = 85; scale = 100; l = quilt.Blurred(pace.Mend); mend = l.Count > 0; } }
                        int[] now_ = { x, y, flags, here.Set, showing }; bool other = shown == null; for (int i = 0; !other && i < now_.Length; i++) other = shown[i] != now_[i]; if (l.Count > 0 || other || at > until)
                        {
                            byte[][] parts; int size = 0; if (moved != null) { l = new List<Rectangle> { all }; parts = new byte[][] { moved }; quilt.Sent(eye.Bits, new Rectangle(0, 0, seen.Width, seen.Height), 40); if (first) flags |= Frame_.Whole; }
                            else { l = Quilt.Cells(l); parts = new byte[l.Count][]; if (l.Count == 1) parts[0] = packer.Pack(eye.Bits, eye.Stride, l[0], quality, scale); else if (l.Count > 1) Parallel.For(0, l.Count, hands, delegate(int i) { parts[i] = packer.Pack(eye.Bits, eye.Stride, l[i], quality, scale); }); foreach (Rectangle r in l) quilt.Sent(eye.Bits, r, scale < 100 ? Math.Min(quality, 50) : quality); }
                            foreach (byte[] p in parts) size += p.Length; double t3 = watch.Elapsed.TotalMilliseconds; if (size > 0) pace.Worked(t3 - t0); if (time != null) { time.Shot = shot; time.Copy = (int)((t1 - t0) * 10); time.Compare = (int)((t2 - t1) * 10); time.Pack = (int)((t3 - t2) * 10); }
                            shown = now_; last = at; int mine; lock (marks) { mine = ++number; took[mine % took.Length] = at; weight[mine % took.Length] = size; mends[mine % took.Length] = mend; } if (!Now(k)) return null; /* stopped while it was being made */ byte[] done = Frame_.Build(flags, round, mine, seen.Width, seen.Height, x, y, pace, moved != null ? (byte)2 : packer.Kind, here.All.Length, l, parts, time); done[26] = (byte)showing; done[27] = (byte)here.Set; return done; // the two last bytes of the head: which monitor this is, and of which arrangement
                        }
                        long still = at - changed; nudge.WaitOne(dark ? 300 : still < 1000 ? pace.Every : still < 5000 ? 80 : 160); // a still screen is looked at less often, and a touch wakes it at once
                    }
                }
            }
            finally { Interlocked.Decrement(ref looking); }
        }
    }
}
