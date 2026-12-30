using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Interop;

namespace BoxBox
{
    /// One thing done in a game: a key or a button that went down or up, a movement, the wheel, or where the pointer was.
    public struct Beat
    {
        public int At, Kind, A, B; public const int Down = 0, Up = 1, Move = 2, Press = 3, Loose = 4, Wheel = 5, Place = 6; // Down, Up: A scan code with 0x100 for the extended ones; Press, Loose: A the button; Place: thousandths of the window
        public Beat(int at, int kind, int a, int b) { At = at; Kind = kind; A = a; B = b; }
    }
    /// A sequence the user showed once in a game.
    public sealed class Tape
    {
        public string Name { get; set; } public string Key { get; set; } public string Game { get; set; } public string Time { get; set; } public int Used { get; set; } public List<int> Raw { get; set; } // Raw: the beats in a row, four numbers each, which keeps the file small
        public Tape() { Raw = new List<int>(); }
        [ScriptIgnore] public List<Beat> Beats { get { List<Beat> l = new List<Beat>(); for (int i = 0; i + 3 < Raw.Count; i += 4) l.Add(new Beat(Raw[i], Raw[i + 1], Raw[i + 2], Raw[i + 3])); return l; } set { Raw = new List<int>(value.Count * 4); foreach (Beat b in value) { Raw.Add(b.At); Raw.Add(b.Kind); Raw.Add(b.A); Raw.Add(b.B); } } }
        [ScriptIgnore] public int Ms { get { return Raw.Count < 4 ? 0 : Raw[Raw.Count - 4]; } }
        internal bool Fine { get { if (string.IsNullOrEmpty(Name) || string.IsNullOrEmpty(Key) || Raw == null || Raw.Count < 4 || Raw.Count % 4 != 0 || Raw.Count > Plays.Most * 4 + 400) return false; int was = 0; foreach (Beat b in Beats) { if (b.At < was || b.At > Plays.Longest + 1000 || b.Kind < 0 || b.Kind > 6) return false; was = b.At; } return true; } }
    }

    /// What was taught inside games, and the games where the user promised to use it only offline.
    public sealed class Plays
    {
        public const string Name = "jogadas.json"; public const int Longest = 180000, Most = 30000, Times = 500; // three minutes a sequence
        public static readonly string Terms = Lang.T("Repetir ações só vale em jogo offline. Em partida online isso é trapaça: estraga o jogo dos outros e pode banir a sua conta. Você concorda em não usar em jogos online?");
        public Dictionary<string, string> Agreed { get; set; } public List<Tape> List { get; set; } // Agreed: the game and when it was accepted
        public Plays() { Agreed = new Dictionary<string, string>(); List = new List<Tape>(); }
        static readonly object gate = new object();
        public static Plays Read(string folder) { lock (gate) { Plays m = null; try { string f = folder == null ? null : Path.Combine(folder, Name); if (f != null && File.Exists(f)) m = Ai.Js().Deserialize<Plays>(Store.Text(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } m = m ?? new Plays(); m.Agreed = m.Agreed ?? new Dictionary<string, string>(); m.List = m.List ?? new List<Tape>(); m.List.RemoveAll(delegate(Tape t) { return t == null || !t.Fine; }); return m; } }
        public static bool Edit(string folder, Action<Plays> change) { if (folder == null) return false; lock (gate) using (Store.Held(Path.Combine(folder, Name))) { Plays m = Read(folder); change(m); if (m.List.Count > 60) m.List.RemoveRange(0, m.List.Count - 60); return folder != null && Store.Write(Path.Combine(folder, Name), Ai.Js().Serialize(m)); } }

        /// "farmar madeira 20 vezes", "repete farmar madeira sem parar". times: 0 for until it is told to stop.
        internal static string Asked(string text, out int times)
        {
            times = 1; string t = Regex.Replace((text ?? "").Trim().TrimEnd('.', '!'), @"^(?:(?:box ?box)[, ]+)?(?:(?:repete|repita|repetir|faz|faça|fazer|roda|joga)\s+(?:de novo\s+)?)?", "", RegexOptions.IgnoreCase); Match m = Regex.Match(t, @"[, ]+(?:por )?(\d{1,4}|uma|duas|tr[eê]s|quatro|cinco|dez|vinte|cem) ?(?:x|vez(?:es)?)$", RegexOptions.IgnoreCase); if (m.Success) { string n = Talk.Plain(m.Groups[1].Value); int v; times = int.TryParse(n, out v) ? v : n == "uma" ? 1 : n == "duas" ? 2 : n == "tres" ? 3 : n == "quatro" ? 4 : n == "cinco" ? 5 : n == "dez" ? 10 : n == "vinte" ? 20 : 100; times = Math.Max(1, Math.Min(Times, times)); t = t.Substring(0, m.Index); } else { m = Regex.Match(t, @"[, ]+(?:sem parar|para sempre|at[eé] eu (?:mandar )?parar|at[eé] parar)$", RegexOptions.IgnoreCase); if (m.Success) { times = 0; t = t.Substring(0, m.Index); } } return t.Trim();
        }
        /// The sequence with that name; the one of the game that is open first.
        public static Tape Find(Plays m, string text, string game) { int n; string k = Routine.Key(Asked(text, out n)), whole = Routine.Key(text ?? ""); if (k == "") return null; Tape other = null; foreach (Tape t in m.List) if (Routine.Key(t.Name) == k || Routine.Key(t.Name) == whole) { if (t.Key == game) return t; other = other ?? t; } return other; }
        static DateTime stamp; static string from; static Plays kept = new Plays();
        /// The same, read from the disk only when the file changed.
        public static Tape Known(string text, string game) { string folder = Past.Folder; if (folder == null) return null; string f = Path.Combine(folder, Name); lock (gate) { try { DateTime t = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; if (t != stamp || f != from) { stamp = t; from = f; kept = Read(folder); } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } return kept.List.Count == 0 ? null : Find(kept, text, game); } }
        public static string Long(int ms) { int s = Math.Max(1, (ms + 500) / 1000); return s < 60 ? s + " s" : s / 60 + " min" + (s % 60 == 0 ? "" : " " + s % 60 + " s"); }

        /// Takes away the keys that were only pressed to leave: from the moment the last of them went down. What was still held goes up at the end.
        internal static List<Beat> Trim(List<Beat> all, ICollection<int> leaving)
        {
            int cut = all.Count, end = all.Count == 0 ? 0 : all[all.Count - 1].At; HashSet<int> took = new HashSet<int>(); for (int i = all.Count - 1; i >= 0 && end - all[i].At < 2500 && leaving.Count > 0; i--) { Beat b = all[i]; if (b.Kind != Beat.Down || !leaving.Contains(b.A) || !took.Add(b.A)) continue; cut = i; if (took.Count == leaving.Count) break; }
            List<Beat> l = all.GetRange(0, cut); HashSet<int> keys = new HashSet<int>(), buttons = new HashSet<int>(); foreach (Beat b in l) { if (b.Kind == Beat.Down) keys.Add(b.A); else if (b.Kind == Beat.Up) keys.Remove(b.A); else if (b.Kind == Beat.Press) buttons.Add(b.A); else if (b.Kind == Beat.Loose) buttons.Remove(b.A); } int at = l.Count == 0 ? 0 : l[l.Count - 1].At; foreach (int k in keys) l.Add(new Beat(at, Beat.Up, k, 0)); foreach (int k in buttons) l.Add(new Beat(at, Beat.Loose, k, 0)); return l;
        }
    }

    /// Listens to the keyboard and the mouse only while the game that is being taught is in front, and only until it is told to stop.
    sealed class Taper : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; } [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size); [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint command, byte[] data, ref uint size, uint header);
        readonly HwndSource window; readonly byte[] raw = new byte[256]; readonly Stopwatch clock = new Stopwatch(); readonly Func<bool> front; readonly Func<int[]> place; readonly List<Beat> beats = new List<Beat>(); readonly HashSet<int> held = new HashSet<int>(); bool over; public Action<string> Ended = delegate { };
        /// front: is the game in front now? place: where the pointer is in its window, null while the game hides it.
        public Taper(Func<bool> front, Func<int[]> place) { this.front = front; this.place = place; }
        public Taper(Func<bool> front, Func<int[]> place, bool listen) : this(front, place) { HwndSourceParameters p = new HwndSourceParameters("BoxBox.Moves"); p.ParentWindow = new IntPtr(-3); p.WindowStyle = 0; window = new HwndSource(p); window.AddHook(Hook); Listen(true); }
        void Listen(bool on) { Device[] d = new Device[2]; for (int i = 0; i < 2; i++) { d[i].Page = 1; d[i].Usage = (ushort)(i == 0 ? 2 : 6); d[i].Flags = on ? 0x100u : 1u; d[i].Target = on ? window.Handle : IntPtr.Zero; } RegisterRawInputDevices(d, 2, (uint)Marshal.SizeOf(typeof(Device))); }
        IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            if (m != 0xFF || over) return IntPtr.Zero; uint size = (uint)raw.Length; if (GetRawInputData(l, 0x10000003, raw, ref size, 24) == uint.MaxValue || size < 32) return IntPtr.Zero; if (!front()) { Array.Clear(raw, 0, raw.Length); if (beats.Count > 0) Finish("left"); return IntPtr.Zero; } if (!clock.IsRunning) clock.Start(); Take(raw, (int)clock.ElapsedMilliseconds); Array.Clear(raw, 0, raw.Length); return IntPtr.Zero;
        }
        void Finish(string why) { if (over) return; over = true; Ended(why); }
        /// One message of the mouse or the keyboard, as Windows gives it.
        internal void Take(byte[] r, int at)
        {
            if (Takeover.Ours(r)) return; if (at > Plays.Longest || beats.Count >= Plays.Most) { Finish("long"); return; } int kind = BitConverter.ToInt32(r, 0); if (kind == 1)
            {
                int scan = BitConverter.ToUInt16(r, 24), flags = BitConverter.ToUInt16(r, 26); if (scan == 0 || scan > 0x7F || (flags & 4) != 0 || (flags & 2) != 0 && (scan == 0x5B || scan == 0x5C)) return; /* the Windows key is never of the game */ if ((flags & 2) != 0) scan |= 0x100; bool up = (flags & 1) != 0; if (up ? !held.Remove(scan) : !held.Add(scan)) return; /* the repetition of a held key */ beats.Add(new Beat(at, up ? Beat.Up : Beat.Down, scan, 0)); return;
            }
            if (kind != 0) return; int b = BitConverter.ToUInt16(r, 28), x = BitConverter.ToInt32(r, 36), y = BitConverter.ToInt32(r, 40); if ((BitConverter.ToUInt16(r, 24) & 1) == 0 && (x != 0 || y != 0)) { int n = beats.Count - 1; if (n >= 0 && beats[n].Kind == Beat.Move && at - beats[n].At < 6) beats[n] = new Beat(beats[n].At, Beat.Move, beats[n].A + x, beats[n].B + y); else beats.Add(new Beat(at, Beat.Move, x, y)); }
            for (int i = 0; i < 5; i++) { if ((b & 1 << i * 2) != 0) { int[] p = i < 3 ? place() : null; if (p != null) beats.Add(new Beat(at, Beat.Place, p[0], p[1])); beats.Add(new Beat(at, Beat.Press, i, 0)); } if ((b & 2 << i * 2) != 0 && beats.Exists(delegate(Beat q) { return q.Kind == Beat.Press && q.A == i; })) beats.Add(new Beat(at, Beat.Loose, i, 0)); } if ((b & 0x400) != 0) beats.Add(new Beat(at, Beat.Wheel, BitConverter.ToInt16(r, 30), 0));
        }
        public int Ms { get { return (int)clock.ElapsedMilliseconds; } }
        /// leaving: the scan codes of the shortcut that ended it.
        public List<Beat> Result(ICollection<int> leaving) { return Plays.Trim(beats, leaving); }
        public void Dispose() { over = true; if (window == null || window.IsDisposed) return; Listen(false); window.Dispose(); }
    }

    /// Does the sequence again, in the same time, while the game stays in front. What it sends goes in the ordinary way and carries
    /// our mark; Windows itself tells programs that it did not come from a hand, and nothing here hides that.
    sealed class Player
    {
        [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public int Kind; [FieldOffset(8)] public int X; [FieldOffset(12)] public int Y; [FieldOffset(16)] public int Data; [FieldOffset(20)] public uint MouseFlags; [FieldOffset(8)] public ushort Key; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint KeyFlags; [FieldOffset(24)] public long KeyMark; [FieldOffset(32)] public long MouseMark; }
        [DllImport("user32", SetLastError = true)] static extern uint SendInput(uint n, Input[] i, int size); [DllImport("winmm")] static extern uint timeBeginPeriod(uint ms); [DllImport("winmm")] static extern uint timeEndPeriod(uint ms);
        readonly List<Beat> beats; readonly int times; readonly Func<bool> front, touched; volatile bool stopped; internal volatile bool Over; internal int Rest = Gap; /* ms between two times */ public Action<int> Round = delegate { }; internal Action<Beat> Send = Real; internal Action<int, int> Put = delegate { }; public const int Gap = 350, Hour = 3600000;
        /// front: is the game in front? touched: did the user press a key?
        public Player(Tape t, int times, Func<bool> front, Func<bool> touched) { beats = t.Beats; this.times = times; this.front = front; this.touched = touched; }
        public void Stop() { stopped = true; }
        internal static void Real(Beat b)
        {
            Input i = new Input(); if (b.Kind == Beat.Down || b.Kind == Beat.Up) { i.Kind = 1; if ((b.A & 0x1000) != 0) { i.Key = (ushort)(b.A & 0xFF); i.KeyFlags = 1u | (b.Kind == Beat.Up ? 2u : 0); } /* volume, music: keys without a place on every keyboard */ else { i.Scan = (ushort)(b.A & 0xFF); i.KeyFlags = 8u | ((b.A & 0x100) != 0 ? 1u : 0) | (b.Kind == Beat.Up ? 2u : 0); } i.KeyMark = Takeover.Stamp; } else { i.MouseMark = Takeover.Stamp; if (b.Kind == Beat.Move) { i.X = b.A; i.Y = b.B; i.MouseFlags = 1; } else if (b.Kind == Beat.Wheel) { i.Data = b.A; i.MouseFlags = 0x800; } else { bool up = b.Kind == Beat.Loose; i.MouseFlags = b.A == 0 ? up ? 4u : 2u : b.A == 1 ? up ? 0x10u : 8u : b.A == 2 ? up ? 0x40u : 0x20u : up ? 0x100u : 0x80u; if (b.A > 2) i.Data = b.A - 2; } } SendInput(1, new Input[] { i }, 40);
        }
        /// Why it ended: "done", "stop", "touch", "left" or "time". done: how many whole times.
        public string Run(out int done)
        {
            done = 0; HashSet<int> keys = new HashSet<int>(), buttons = new HashSet<int>(); Stopwatch whole = Stopwatch.StartNew(); timeBeginPeriod(1); try
            {
                while (times == 0 || done < times)
                {
                    Round(done + 1); Stopwatch w = Stopwatch.StartNew(); foreach (Beat b in beats)
                    {
                        while (true) { string why = Why(whole); if (why != null) return why; long left = b.At - w.ElapsedMilliseconds; if (left <= 0) break; Thread.Sleep((int)Math.Min(left, 20)); }
                        if (b.Kind == Beat.Place) { Put(b.A, b.B); continue; } if (b.Kind == Beat.Down) keys.Add(b.A); else if (b.Kind == Beat.Up) keys.Remove(b.A); else if (b.Kind == Beat.Press) buttons.Add(b.A); else if (b.Kind == Beat.Loose) buttons.Remove(b.A); Send(b);
                    }
                    done++; if (times != 0 && done >= times) break; w.Restart(); while (w.ElapsedMilliseconds < Rest) { string why = Why(whole); if (why != null) return why; Thread.Sleep(20); }
                }
                return "done";
            }
            finally { foreach (int k in keys) Send(new Beat(0, Beat.Up, k, 0)); foreach (int k in buttons) Send(new Beat(0, Beat.Loose, k, 0)); timeEndPeriod(1); Over = true; }
        }
        string Why(Stopwatch whole) { return stopped ? "stop" : touched() ? "touch" : !front() ? "left" : whole.ElapsedMilliseconds > Hour ? "time" : null; }
    }
}
