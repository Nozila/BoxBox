using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// What the agent has down now: keys and buttons of the mouse. It is written before the press and only erased after the release was
    /// taken, so an error, a stop or a crash in the middle always leaves behind what still has to be let go.
    internal sealed class Fingers
    {
        /// A key is its number in Windows. A button is this plus the flag of its press; the flag of its release is always the next bit.
        internal const int Mouse = 0x1000;
        readonly object gate = new object(); readonly List<int> held = new List<int>(); bool over;
        /// Every change, for who watches from another process.
        internal Action<int[]> Told = delegate { };
        internal int[] Held { get { lock (gate) return held.ToArray(); } }
        /// codes: one for each event, positive down, negative up, zero for what holds nothing. post: sends them all and says how many Windows took. up: lets go of one.
        internal bool Send(int[] codes, Func<int> post, Func<int, bool> up)
        {
            if (Array.TrueForAll(codes, delegate(int c) { return c == 0; })) return post() == codes.Length; lock (gate)
            {
                if (over && Array.Exists(codes, delegate(int c) { return c > 0; })) return false; List<int> was = new List<int>(held); foreach (int c in codes) if (c > 0 && !held.Contains(c)) held.Add(c); if (held.Count > was.Count) Told(held.ToArray());
                int n = post(); held.Clear(); held.AddRange(was); for (int i = 0; i < n && i < codes.Length; i++) if (codes[i] < 0) held.Remove(-codes[i]); else if (codes[i] > 0 && !held.Contains(codes[i])) held.Add(codes[i]);
                if (n < codes.Length) for (int i = held.Count - 1; i >= 0; i--) if (!was.Contains(held[i]) && up(held[i])) held.RemoveAt(i); /* only half of it went: what this very call left down goes up now */ Told(held.ToArray()); return n >= codes.Length;
            }
        }
        /// Lets go of everything, the last one first, and tries again what Windows refused. last: from here on nothing goes down any more.
        internal void Release(bool last, Func<int, bool> up, Action rest)
        {
            lock (gate) { if (last) over = true; if (held.Count == 0) return; for (int t = 0; t < 4 && held.Count > 0; t++) { if (t > 0) rest(); for (int i = held.Count - 1; i >= 0; i--) if (up(held[i])) held.RemoveAt(i); } Told(held.ToArray()); }
        }
        /// What is sent is the button of the mouse as it was made. With the buttons swapped in Windows, for the left hand, the main one is the right one.
        internal static uint Flag(bool right, bool up, bool swapped) { return right != swapped ? up ? 16u : 8u : up ? 4u : 2u; }
        /// The text in pieces of so many letters. An emoji takes two places and never goes half in each piece.
        internal static List<string> Pieces(string text, int many)
        {
            List<string> l = new List<string>(); for (int from = 0; from < text.Length; ) { int n = Math.Min(Math.Max(1, many), text.Length - from); if (from + n < text.Length && char.IsHighSurrogate(text[from + n - 1]) && char.IsLowSurrogate(text[from + n])) n += n > 1 ? -1 : 1; l.Add(text.Substring(from, n)); from += n; } return l;
        }
        /// How many times Backspace erases what was written: once for an emoji, even if it takes two places.
        internal static int Letters(string text) { return Pieces(text, 1).Count; }
    }

    /// Taking something from one place to another with the button down. It only lets go at the end when the end is still there; otherwise the
    /// thing goes back to where it came from.
    internal static class Carry
    {
        internal enum End { Dropped, Halted, Covered, Missed }
        /// clear: is the destination still what it was? home: is the place it came from still free? cancel: gives up what is being dragged. drop: the button goes up, always and once.
        internal static End Go(Point from, Point to, Action<Point> walk, Func<bool> halt, Func<bool> clear, Func<bool> home, Action<int> rest, Action cancel, Action drop) { List<Point> way = new List<Point>(); for (int i = 1; i <= 16; i++) way.Add(new Point(from.X + (to.X - from.X) * i / 16, from.Y + (to.Y - from.Y) * i / 16)); return Go(from, way, walk, halt, clear, home, delegate { return true; }, rest, cancel, drop); }
        /// way: every place it passes, the last one being the end. landed: is the mouse really there? On another monitor Windows may leave it beside the place.
        internal static End Go(Point from, IList<Point> way, Action<Point> walk, Func<bool> halt, Func<bool> clear, Func<bool> home, Func<bool> landed, Action<int> rest, Action cancel, Action drop)
        {
            End end = End.Dropped; try
            {
                rest(90); for (int i = 1; i <= way.Count && end == End.Dropped; i++) { if (halt()) end = End.Halted; else if (i % 4 == 0 && !clear()) end = End.Covered; else { walk(way[i - 1]); rest(14); } }
                for (int i = 0; i < 8 && end == End.Dropped; i++) { rest(20); if (halt()) end = End.Halted; } /* a slow program takes a moment to see where it is */ if (end == End.Dropped && !landed()) { walk(way[way.Count - 1]); rest(40); if (!landed()) end = End.Missed; } if (end == End.Dropped && !clear()) end = End.Covered;
                if (end != End.Dropped) { walk(from); rest(60); if (!home()) { cancel(); rest(60); } }
            }
            finally { drop(); } return end;
        }
    }

    /// Windows does not let an ordinary program click or type in a window opened as administrator, and does not say so either: the click just
    /// goes nowhere. So the two ranks are compared before.
    internal static class Rank
    {
        [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access, bool inherit, int id); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h); [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
        [DllImport("advapi32")] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token); [DllImport("advapi32")] static extern bool GetTokenInformation(IntPtr token, int what, IntPtr to, int size, out int need); [DllImport("advapi32")] static extern IntPtr GetSidSubAuthorityCount(IntPtr sid); [DllImport("advapi32")] static extern IntPtr GetSidSubAuthority(IntPtr sid, uint i);
        internal static readonly string High = Lang.T("Essa janela foi aberta como administrador, e o Windows não deixa o Box Box mexer nela. Não cliquei nem escrevi nada ali. Abra o programa do jeito comum, ou faça essa parte você.");
        /// The level of a process: 0x2000 for the ordinary ones, 0x3000 for administrator. -1 when Windows does not tell.
        internal static int Level(int id)
        {
            IntPtr p = OpenProcess(0x1000, false, id), t; if (p == IntPtr.Zero) return -1; try
            {
                if (!OpenProcessToken(p, 8, out t)) return -1; try { int n; GetTokenInformation(t, 25, IntPtr.Zero, 0, out n); if (n <= 0) return -1; IntPtr b = Marshal.AllocHGlobal(n); try { if (!GetTokenInformation(t, 25, b, n, out n)) return -1; IntPtr sid = Marshal.ReadIntPtr(b); int parts = Marshal.ReadByte(GetSidSubAuthorityCount(sid)); return parts == 0 ? -1 : Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)parts - 1)); } finally { Marshal.FreeHGlobal(b); } } finally { CloseHandle(t); }
            }
            finally { CloseHandle(p); }
        }
        /// Not knowing is not a reason to stop: then it goes on as before.
        internal static bool Taller(int mine, int theirs) { return mine > 0 && theirs > mine; }
        /// Is this window out of reach? Replaced by the tests.
        internal static Func<IntPtr, bool> Above = delegate(IntPtr h) { int id; if (h == IntPtr.Zero || GetWindowThreadProcessId(h, out id) == 0) return false; int me; using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess()) me = p.Id; return id != me && Taller(Level(me), Level(id)); };
    }
}
