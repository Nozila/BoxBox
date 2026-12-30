using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What one button of the mouse does instead of its own work.
    public sealed class Duty
    {
        public string Kind { get; set; } // "key", "click", "text", "open", "macro", "more", "less", "next" (resolutions), "aim" (another resolution while it is held) or "shift" (the second work of the other buttons while it is held)
        public int Key { get; set; }     // key: as every shortcut of the program, Alt 1, Ctrl 2, Shift 4 and Windows 8 in the upper byte; click: 1 to 5
        public string Text { get; set; } // what is written, the path of the program or the name of the macro
        public int Mode { get; set; }    // key and click: 0 follows the button, 2 stays down until the next press; macro: 0 once, 1 while it is held, 2 until the next press
        public static readonly string[] Kinds = { "key", "click", "text", "open", "macro", "more", "less", "next", "aim", "shift" };
        [ScriptIgnore] public bool Fine
        {
            get
            {
                if (Array.IndexOf(Kinds, Kind) < 0 || Mode < 0 || Mode > 2) return false; if (Kind == "key") return (Key & 255) >= 8 && Key >> 8 < 16; if (Kind == "click") return Key >= 1 && Key <= 5;
                return Kind != "text" && Kind != "open" && Kind != "macro" || !string.IsNullOrEmpty(Text) && Text.Length <= (Kind == "text" ? 500 : 260);
            }
        }
        /// Does more than a hand does with one press, so it follows the rules of what is repeated inside games.
        [ScriptIgnore] public bool Plays { get { return Kind == "macro" || Kind == "text"; } }
        internal string Say()
        {
            string[] click = { "", Lang.T("Clique esquerdo"), Lang.T("Clique direito"), Lang.T("Clique do meio"), Lang.T("Voltar"), Lang.T("Avançar") }; string stays = Mode == 2 ? Lang.T(", preso até o próximo toque") : "";
            switch (Kind)
            {
                case "key": return Hud.Say(Key) + stays; case "click": return click[Math.Max(0, Math.Min(5, Key))] + stays; case "text": return Lang.T("Escreve: ") + Short(Text); case "open": return Lang.T("Abre ") + Short(Named(Text)); case "macro": return Lang.T("Macro: ") + Short(Text);
                case "more": return Lang.T("Sobe a sensibilidade"); case "less": return Lang.T("Desce a sensibilidade"); case "next": return Lang.T("Próxima sensibilidade"); case "aim": return Lang.T("Mira enquanto segura"); case "shift": return Lang.T("Segunda camada enquanto segura"); default: return "";
            }
        }
        static string Named(string path) { try { return Path.GetFileNameWithoutExtension(path); } catch (ArgumentException) { return path; } }
        static string Short(string s) { s = (s ?? "").Replace("\r", "").Replace("\n", " "); return s.Length > 28 ? s.Substring(0, 27) + "…" : s; }
    }

    /// The light that the mouse shows by itself, when it is not following the keyboard.
    public sealed class MouseLight
    {
        public string Mode { get; set; } /* "" as the mouse has it, "fixed", "breath", "cycle" or "off" */ public string Color { get; set; } public int Period { get; set; } /* ms of one turn */ public int Strength { get; set; } /* 1 to 100 */ public int Curve { get; set; } /* how the breathing goes up and down, 0 = as the maker made it, then: round, on and off, straight, sudden drop, fin, slow start */ public int Rest { get; set; } // minutes without anybody until it goes dark, 0 = the mouse decides
        public MouseLight() { Mode = ""; Color = "#FFC800"; Period = 5000; Strength = 100; }
        public void Repair() { Rgb c; if (Array.IndexOf(new string[] { "fixed", "breath", "cycle", "off" }, Mode) < 0) Mode = ""; Color = Rgb.TryHex(Color, out c) ? c.Hex() : "#FFC800"; Period = Math.Max(1000, Math.Min(20000, Period)); Strength = Math.Max(1, Math.Min(100, Strength)); Rest = Math.Max(0, Math.Min(60, Rest)); if (Curve < 0 || Curve > 6) Curve = 0; }
        [ScriptIgnore] public string Key { get { return Mode + "|" + (Mode == "fixed" || Mode == "breath" ? Color : "") + "|" + (Mode == "breath" || Mode == "cycle" ? Period : 0) + "|" + Strength + "|" + Rest + (Mode == "breath" && Curve > 0 ? "|" + Curve : ""); } }
        public MouseLight Copy() { return (MouseLight)MemberwiseClone(); }
    }

    /// Everything that can change from one game to another. App: the program it is for; empty for the one that is always there.
    public class MouseSheet
    {
        public string Name { get; set; } public string App { get; set; } /* file name of the program, in small letters */ public int Dpi { get; set; } /* 0 = as the mouse had it */ public int Rate { get; set; } /* 1 to 8 = ms between two reports; from 1000 up = times a second */
        public List<int> Levels { get; set; } /* up to five resolutions to go through */ public int Aim { get; set; } public List<int> Buttons { get; set; } /* what each button does, by its number; null = as it came */ public Dictionary<string, Duty> Duties { get; set; } /* by the number of the button */ public Dictionary<string, Duty> Second { get; set; } /* the same, for while the button of the second layer is held */ public Dictionary<string, int> Screens { get; set; } /* another resolution while the pointer is on one screen, by its model */ public MouseLight Light { get; set; }
        public MouseSheet() { Name = App = ""; Levels = new List<int>(); Duties = new Dictionary<string, Duty>(); Second = new Dictionary<string, Duty>(); Screens = new Dictionary<string, int>(); Light = new MouseLight(); }
        internal static bool Rated(int v) { return v >= 0 && v <= 8 || v == 1000 || v == 2000 || v == 4000 || v == 8000; }
        public virtual void Repair()
        {
            Name = (Name ?? "").Trim(); if (Name.Length > 60) Name = Name.Substring(0, 60); App = (App ?? "").Trim().ToLowerInvariant(); if (Dpi < 0 || Dpi > 60000) Dpi = 0; if (Aim < 0 || Aim > 60000) Aim = 0; if (!Rated(Rate)) Rate = 0; if (Levels == null) Levels = new List<int>(); Levels.RemoveAll(delegate(int v) { return v < 50 || v > 60000; }); Levels = new List<int>(new HashSet<int>(Levels)); Levels.Sort(); if (Levels.Count > 5) Levels.RemoveRange(5, Levels.Count - 5);
            if (Light == null) Light = new MouseLight(); Light.Repair(); if (Duties == null) Duties = new Dictionary<string, Duty>(); if (Second == null) Second = new Dictionary<string, Duty>(); if (Screens == null) Screens = new Dictionary<string, int>(); foreach (Dictionary<string, Duty> l in new Dictionary<string, Duty>[] { Duties, Second }) foreach (string k in new List<string>(l.Keys)) { int n; if (l[k] == null || !l[k].Fine || !int.TryParse(k, out n) || n < 1 || l.Count > 40) l.Remove(k); } foreach (string k in new List<string>(Screens.Keys)) if (Screens[k] < 50 || Screens[k] > 60000 || k.Length > 120 || Screens.Count > 12) Screens.Remove(k);
            if (!MouseWire.Safe(Buttons)) Buttons = null; if (!MouseWire.Safe(Plain(16))) { Buttons = null; Duties.Remove("1"); Duties.Remove("2"); }
            foreach (string k in new List<string>(Second.Keys)) if (Second[k].Kind == "shift" || Clicks(int.Parse(k)) || For(int.Parse(k)) != null && For(int.Parse(k)).Kind == "shift") Second.Remove(k);
        }
        /// One of the two clicks, which stay the same in both layers, or nobody could press anything while the other button is held.
        internal bool Clicks(int button) { if (button > 16 || For(button) != null) return false; int now = Plain(16)[button - 1]; return now == 1 || now == 2; }
        internal bool Layered { get { if (Second.Count > 0) foreach (Duty d in Duties.Values) if (d.Kind == "shift") return true; return false; } }
        internal Duty For(int button, bool second) { Duty d; return second && Second.TryGetValue(button.ToString(), out d) ? d : For(button); }
        /// What each of the numbered buttons sends by itself: 0 for the ones whose work is done by the program.
        internal List<int> Plain(int count) { List<int> l = new List<int>(); for (int i = 0; i < count; i++) l.Add(Duties.ContainsKey((i + 1).ToString()) ? 0 : Buttons != null && i < Buttons.Count ? Buttons[i] : i + 1); return l; }
        internal Duty For(int button) { Duty d; return Duties.TryGetValue(button.ToString(), out d) ? d : null; }
        internal string Written { get { return Store.Js().Serialize(this); } }
        /// The same choices for another program, free to change from there on.
        internal MouseSheet For(string name, string app) { MouseSheet s = Store.Js().Deserialize<MouseSheet>(Written); s.Name = name; s.App = app; s.Repair(); return s; }
        /// Where the resolutions start: the chosen one, or the nearest of the list.
        internal int Start { get { int best = 0; for (int i = 1; i < Levels.Count; i++) if (Math.Abs(Levels[i] - Dpi) < Math.Abs(Levels[best] - Dpi)) best = i; return best; } }
    }

    /// The choices for each program and the macros. They live in a file of their own because a macro can be long.
    public sealed class DeskBook
    {
        public const string Name = "mesa.json"; public const int Most = 40, Longest = 60000, Beats_ = 600; // a macro has at most a minute and six hundred steps
        public List<MouseSheet> Sheets { get; set; } public List<Tape> Macros { get; set; } public string Agreed { get; set; } // when the terms of what is kept inside the mouse were accepted
        public DeskBook() { Sheets = new List<MouseSheet>(); Macros = new List<Tape>(); }
        internal void Repair()
        {
            if (Sheets == null) Sheets = new List<MouseSheet>(); if (Macros == null) Macros = new List<Tape>(); HashSet<string> seen = new HashSet<string>(); Sheets.RemoveAll(delegate(MouseSheet s) { if (s == null) return true; s.Repair(); if (s.Name == "") s.Name = s.App; return s.App == "" || !seen.Add(s.App); }); if (Sheets.Count > Most) Sheets.RemoveRange(Most, Sheets.Count - Most);
            Macros.RemoveAll(delegate(Tape t) { if (t == null) return true; t.Key = "mesa"; return !t.Fine || t.Raw.Count > Beats_ * 4 || t.Ms > Longest; }); if (Macros.Count > Most) Macros.RemoveRange(Most, Macros.Count - Most);
        }
        static readonly object gate = new object();
        public static DeskBook Read(string folder) { lock (gate) { DeskBook b = null; try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) b = Ai.Js().Deserialize<DeskBook>(Store.Text(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } b = b ?? new DeskBook(); b.Repair(); return b; } }
        public static bool Edit(string folder, Action<DeskBook> change) { if (folder == null) return false; lock (gate) using (Store.Held(Path.Combine(folder, Name))) { DeskBook b = Read(folder); change(b); b.Repair(); return folder != null && Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(b)); } }
        internal static long Stamp(string folder) { try { return folder == null ? 0 : File.GetLastWriteTimeUtc(Path.Combine(folder, Name)).Ticks; } catch (IOException) { return 0; } catch (UnauthorizedAccessException) { return 0; } }
        internal Tape Macro(string name) { return Macros.Find(delegate(Tape t) { return string.Equals(t.Name, name, StringComparison.CurrentCultureIgnoreCase); }); }
        internal MouseSheet Of(string app) { return string.IsNullOrEmpty(app) ? null : Sheets.Find(delegate(MouseSheet s) { return s.App == app; }); }

        /// A recording without what is not a key, a button or the wheel, and without the click that ended it. pace: ms between two steps, 0 = as it was done.
        internal static List<Beat> Neat(List<Beat> all, int pace, bool cut)
        {
            List<Beat> l = all.FindAll(delegate(Beat b) { return b.Kind != Beat.Move && b.Kind != Beat.Place; }); if (cut) { int last = l.FindLastIndex(delegate(Beat b) { return b.Kind == Beat.Press && b.A == 0; }); if (last >= 0) l.RemoveRange(last, l.Count - last); } l = BoxBox.Plays.Trim(l, new int[0]); int first = l.Count == 0 ? 0 : l[0].At; for (int i = 0; i < l.Count; i++) l[i] = new Beat(pace > 0 ? i * pace : l[i].At - first, l[i].Kind, l[i].A, l[i].B); return l;
        }
        /// The wait before one step changed; everything after it moves along.
        internal static List<Beat> Wait(List<Beat> all, int step, int ms) { List<Beat> l = new List<Beat>(all); if (step < 1 || step >= l.Count) return l; int more = Math.Max(0, Math.Min(Longest, ms)) - (l[step].At - l[step - 1].At); for (int i = step; i < l.Count; i++) l[i] = new Beat(l[i].At + more, l[i].Kind, l[i].A, l[i].B); return l; }
        /// Without one step; the time it took stays with the next one, and a key never stays without its other half.
        internal static List<Beat> Without(List<Beat> all, int step)
        {
            List<Beat> l = new List<Beat>(all); if (step < 0 || step >= l.Count) return l; Beat b = l[step]; int half = b.Kind == Beat.Down ? Beat.Up : b.Kind == Beat.Up ? Beat.Down : b.Kind == Beat.Press ? Beat.Loose : b.Kind == Beat.Loose ? Beat.Press : -1; bool on = b.Kind == Beat.Down || b.Kind == Beat.Press; int other = half < 0 ? -1 : on ? l.FindIndex(step, delegate(Beat x) { return x.Kind == half && x.A == b.A; }) : l.FindLastIndex(step, delegate(Beat x) { return x.Kind == half && x.A == b.A; });
            foreach (int i in other < 0 ? new int[] { step } : new int[] { Math.Max(step, other), Math.Min(step, other) }) l.RemoveAt(i); int first = l.Count == 0 ? 0 : l[0].At; for (int i = 0; i < l.Count; i++) l[i] = new Beat(l[i].At - first, l[i].Kind, l[i].A, l[i].B); return l;
        }
    }

    /// Does the work of the buttons that were taken over by the program. What it sends goes in the ordinary way of Windows and carries our
    /// mark: Windows itself tells the programs that it did not come from a hand, and nothing here hides that.
    internal sealed class Doer : IDisposable
    {
        [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public int Kind; [FieldOffset(8)] public ushort Key; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint Flags; [FieldOffset(24)] public long Mark; }
        [DllImport("user32", SetLastError = true)] static extern uint SendInput(uint n, Input[] i, int size); [DllImport("user32")] static extern uint MapVirtualKey(uint code, uint kind);
        readonly Queue<KeyValuePair<int, bool>> queue = new Queue<KeyValuePair<int, bool>>(); readonly AutoResetEvent bell = new AutoResetEvent(false); readonly Thread thread; volatile bool over, loose; readonly Dictionary<int, List<Beat>> held = new Dictionary<int, List<Beat>>(); readonly Dictionary<int, Player> running = new Dictionary<int, Player>(); readonly HashSet<int> aiming = new HashSet<int>(), shifting = new HashSet<int>(); readonly Dictionary<int, Duty> begun = new Dictionary<int, Duty>(); /* what each pressed button started, which may not be what it does by the time it goes up */
        public Func<int, Duty> For = delegate { return null; }; public Func<string, Tape> Macro = delegate { return null; }; public Func<Duty, string> Refuse = delegate { return null; }; /* why this may not be done now, or null */ public Action<string> Tell = delegate { }; public Action<int> Step = delegate { }; /* 1 up, -1 down, 0 the next one around */ public Action<bool> Aim = delegate { }, Layer = delegate { };
        internal Action<Beat> Send = Player.Real; internal Action<string> Write = Type_, Open = Start_;
        public Doer() { thread = new Thread(Run, 256 * 1024); thread.IsBackground = true; thread.Priority = ThreadPriority.AboveNormal; thread.Start(); }
        /// A button went down or up. Comes from the thread that reads the mouse, so it only writes it down.
        public void Press(int button, bool down) { lock (queue) if (queue.Count < 200) queue.Enqueue(new KeyValuePair<int, bool>(button, down)); bell.Set(); }
        /// Lets go of everything: another program came to the front, or the mouse went away.
        public void Loose() { loose = true; bell.Set(); }
        void Run() { while (!over) { bell.WaitOne(); if (loose) { loose = false; Drop(); } while (!over) { KeyValuePair<int, bool> e; lock (queue) { if (queue.Count == 0) break; e = queue.Dequeue(); } Do(e.Key, e.Value); } } Drop(); }
        void Drop() { foreach (List<Beat> l in held.Values) foreach (Beat b in l) Send(b); held.Clear(); foreach (Player p in running.Values) p.Stop(); running.Clear(); if (aiming.Count > 0) { aiming.Clear(); Aim(false); } begun.Clear(); if (shifting.Count > 0) { shifting.Clear(); Layer(false); } }
        void Do(int button, bool down)
        {
            if (!down) // whatever this button holds is let go, even when its work changed in the meantime
            {
                if (aiming.Remove(button) && aiming.Count == 0) Aim(false); if (shifting.Remove(button) && shifting.Count == 0) Layer(false); Duty was; if (begun.TryGetValue(button, out was)) begun.Remove(button); else was = For(button); if (was != null && was.Mode == 2) return; List<Beat> up; if (held.TryGetValue(button, out up)) { held.Remove(button); foreach (Beat b in up) Send(b); } Player p; if (was != null && was.Mode == 1 && running.TryGetValue(button, out p)) { running.Remove(button); p.Stop(); } return;
            }
            Duty d = For(button); if (d == null) return; begun[button] = d; string no = d.Plays ? Refuse(d) : null; if (no != null) { Tell(no); return; }
            switch (d.Kind)
            {
                case "key": case "click": { List<Beat> up; if (held.TryGetValue(button, out up)) { held.Remove(button); foreach (Beat b in up) Send(b); return; } List<Beat> all = d.Kind == "key" ? Chord(d.Key) : new List<Beat> { new Beat(0, Beat.Press, d.Key - 1, 0), new Beat(0, Beat.Loose, d.Key - 1, 0) }; int half = all.Count / 2; for (int i = 0; i < half; i++) Send(all[i]); held[button] = all.GetRange(half, all.Count - half); return; }
                case "text": { string t = d.Text; ThreadPool.QueueUserWorkItem(delegate { Write(t); }); return; } case "open": { string t = d.Text; ThreadPool.QueueUserWorkItem(delegate { try { Open(t); } catch (Win32Exception) { Tell(Lang.T("O Windows não conseguiu abrir ") + Path.GetFileName(t) + "."); } catch (IOException) { Tell(Lang.T("O Windows não conseguiu abrir ") + Path.GetFileName(t) + "."); } }); return; }
                case "more": Step(1); return; case "less": Step(-1); return; case "next": Step(0); return; case "aim": if (aiming.Add(button)) Aim(true); return; case "shift": if (shifting.Add(button)) Layer(true); return;
                case "macro":
                {
                    Player p; if (running.TryGetValue(button, out p)) { running.Remove(button); bool on = !p.Over; p.Stop(); if (on && d.Mode == 2) return; } Tape tape = Macro(d.Text); if (tape == null) { Tell(Lang.T("A macro ") + d.Text + Lang.T(" não existe mais.")); return; }
                    p = new Player(tape, d.Mode == 0 ? 1 : 0, delegate { return Refuse(d) == null; }, delegate { return false; }); p.Rest = Math.Max(10, 40 - tape.Ms); /* a loop of nothing would drown the computer */ p.Send = Send; running[button] = p; Player now = p; Thread t = new Thread((ThreadStart)delegate { int n; now.Run(out n); }, 256 * 1024); t.IsBackground = true; t.Start(); return;
                }
            }
        }
        /// A shortcut as beats: everything down in order, and the other half back up in the opposite order. A key without a place on the keyboard goes by its number, with 0x1000 on top.
        internal static List<Beat> Chord(int key)
        {
            List<int> l = new List<int>(); int with = key >> 8; if ((with & 2) != 0) l.Add(0x1D); if ((with & 1) != 0) l.Add(0x38); if ((with & 4) != 0) l.Add(0x2A); if ((with & 8) != 0) l.Add(0x15B); l.Add(Place(key & 255)); List<Beat> b = new List<Beat>(); foreach (int k in l) b.Add(new Beat(0, Beat.Down, k, 0)); for (int i = l.Count - 1; i >= 0; i--) b.Add(new Beat(0, Beat.Up, l[i], 0)); return b;
        }
        /// The scan code of a key of Windows, with 0x100 for the extended ones.
        internal static int Place(int vk)
        {
            uint s = MapVirtualKey((uint)vk, 4); int code = (int)(s & 0xFF); bool far = s >> 8 == 0xE0 || vk >= 0x21 && vk <= 0x28 || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5C || vk == 0x5D || vk == 0xA3 || vk == 0xA5 || vk == 0x6F; return code == 0 || code > 0x7F || vk >= 0xA6 && vk <= 0xB7 ? 0x1000 | vk : code | (far ? 0x100 : 0);
        }
        /// The key of Windows that a scan code is, on the keyboard in use; 0 when it is none.
        internal static int Key(int scan) { uint v = MapVirtualKey((uint)((scan & 0xFF) | ((scan & 0x100) != 0 ? 0xE000 : 0)), 3); return v == 0xA0 || v == 0xA1 ? 16 : v == 0xA2 || v == 0xA3 ? 17 : v == 0xA4 || v == 0xA5 ? 18 : (int)v; }
        static void Type_(string text)
        {
            foreach (string piece in Fingers.Pieces(text.Replace("\r\n", "\n"), 1)) { Input[] i = new Input[2 * piece.Length]; for (int k = 0; k < i.Length; k++) { char c = piece[k / 2]; i[k].Kind = 1; i[k].Mark = Takeover.Stamp; if (c == '\n') { i[k].Key = 13; i[k].Flags = k % 2 == 0 ? 0u : 2u; } else { i[k].Scan = c; i[k].Flags = k % 2 == 0 ? 4u : 6u; } } SendInput((uint)i.Length, i, 40); Thread.Sleep(4); }
        }
        static void Start_(string path) { ProcessStartInfo s = new ProcessStartInfo(path); s.UseShellExecute = true; if (!path.Contains("://")) try { s.WorkingDirectory = Path.GetDirectoryName(path) ?? ""; } catch (ArgumentException) { } using (Process.Start(s)) { } }
        internal void Quiet(int ms) { Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { lock (queue) if (queue.Count == 0 && !loose) break; Thread.Sleep(2); } Thread.Sleep(20); }
        public void Dispose() { over = true; bell.Set(); thread.Join(1000); }
    }

    /// Says whether a macro may play now. The same rule of what is repeated inside games: never where there is an anti-cheat, and in the
    /// others only after the person accepted the terms for that game.
    internal sealed class Referee
    {
        readonly Func<int> game; readonly Func<string[]> named; readonly string folder; readonly object gate = new object(); int was; long asked = long.MinValue; string why; readonly Stopwatch clock = Stopwatch.StartNew(); internal Func<int> Before = delegate { bool full; return Front.Program(out full); }; internal Func<int, string> Place = ThrottleStop.PathOf;
        /// game: the one that is open, 0 for none. named: its key and its name, as the rest of the program calls it.
        public Referee(Func<int> game, Func<string[]> named, string folder) { this.game = game; this.named = named; this.folder = folder; }
        /// Null when it may go.
        public string Why(Duty d)
        {
            int id = game(); if (id == 0 || Before() != id) return null; if (d.Kind == "text") return Lang.T("Escrever por um botão não funciona dentro do jogo."); lock (gate)
            {
                if (id == was && clock.ElapsedMilliseconds - asked < 2000) return why; string exe = Place(id); string[] n = named(); string name = n[1] ?? (exe == null ? Lang.T("este jogo") : Path.GetFileNameWithoutExtension(exe)), key = n[0] ?? (exe == null ? null : Library.Slug(Path.GetFileNameWithoutExtension(exe))); why = Shield.Why(exe, name); if (why == null && (key == null || !Plays.Read(folder).Agreed.ContainsKey(key))) why = Lang.T("Para usar macro em ") + name + Lang.T(", aceite antes o termo em Sua mesa, Macros."); was = id; asked = clock.ElapsedMilliseconds; return why;
            }
        }
        /// File name of the program in front, in small letters. Asked twice a second, so the path is only looked up when the program changes.
        int seen; string app = ""; internal string App { get { int id = Before(); if (id != seen) { seen = id; string f = id == 0 ? null : Place(id); app = f == null ? "" : Path.GetFileName(f).ToLowerInvariant(); } return app; } }
    }
}
