using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace BoxBox
{
    /// Who is talking with the person while the game runs: the programs of conversation that Windows says are playing sound now, and any other one that plays and listens to the microphone at the same time. Only names and numbers are read here; the sound itself is only opened when the person asked for conversations in the video.
    static class Callers
    {
        /// One program that has sound open.
        public sealed class One { public int Id; public string Name; public bool On; }
        static readonly string[] Known = { "discord", "discordptb", "discordcanary", "vesktop", "teamspeak", "ts3client_win64", "ts3client_win32", "mumble", "ventrilo", "guilded", "skype", "teams", "ms-teams", "msteams", "zoom", "whatsapp", "whatsapp.root", "telegram", "ayugram", "signal", "element", "slack", "webex", "viber" }, Never = { "audiodg", "svchost", "explorer", "boxbox", "system", "idle" };
        /// The programs whose sound is a conversation, the ones known first. playing and listening: what has the speakers and what has the microphone. game: its voice chat already comes with its own sound.
        internal static List<string> Pick(IList<One> playing, IList<One> listening, string game, int most)
        {
            List<string> l = new List<string>(); foreach (bool known in new bool[] { true, false }) foreach (One p in playing)
            {
                string n = (p.Name ?? "").ToLowerInvariant(); if (n == "" || l.Contains(n) || l.Count >= most || string.Equals(n, game ?? "", StringComparison.OrdinalIgnoreCase) || Array.IndexOf(Never, n) >= 0 || known != Array.IndexOf(Known, n) >= 0) continue; if (known) { l.Add(n); continue; } if (!p.On) continue; foreach (One m in listening) if (m.On && string.Equals(m.Name, n, StringComparison.OrdinalIgnoreCase)) { l.Add(n); break; }
            }
            return l;
        }
        /// The first of the family: a program like this opens many, and Windows gives the sound of one and of all it opened. each: number, the one that opened it, name.
        internal static int Root(int id, IList<KeyValuePair<int[], string>> all) { string name = null; for (int turn = 0; turn < 32; turn++) { int up = 0; foreach (KeyValuePair<int[], string> p in all) if (p.Key[0] == id) { if (name == null) name = p.Value; up = p.Key[1]; break; } bool same = false; foreach (KeyValuePair<int[], string> p in all) if (up != 0 && up != id && p.Key[0] == up && string.Equals(p.Value, name, StringComparison.OrdinalIgnoreCase)) same = true; if (!same) return id; id = up; } return id; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Entry { public int Size, Usage, Id; public UIntPtr Heap; public int Module, Threads, Parent, Priority, Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File; }
        [DllImport("kernel32")] static extern IntPtr CreateToolhelp32Snapshot(uint what, int id); [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snap, ref Entry e); [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snap, ref Entry e); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        static List<KeyValuePair<int[], string>> Everyone() { List<KeyValuePair<int[], string>> l = new List<KeyValuePair<int[], string>>(); IntPtr snap = CreateToolhelp32Snapshot(2, 0); if (snap == new IntPtr(-1)) return l; try { Entry e = new Entry(); e.Size = Marshal.SizeOf(typeof(Entry)); for (bool on = Process32FirstW(snap, ref e); on; on = Process32NextW(snap, ref e)) { string n = e.File ?? ""; if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4); l.Add(new KeyValuePair<int[], string>(new int[] { e.Id, e.Parent }, n)); } } finally { CloseHandle(snap); } return l; }
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Finder { } [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFinder { [PreserveSig] int All(int flow, int state, out IMany l); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMany { [PreserveSig] int Count(out int n); [PreserveSig] int At(int i, out IDevice d); } [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid id, int how, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("77aa99a0-1bd6-484f-8bc7-2c654c9a9b6f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IManager { void a0(); void a1(); [PreserveSig] int List(out IList_ l); } [ComImport, Guid("e2f5bb11-0570-40ca-acdd-3aa01277dee8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IList_ { [PreserveSig] int Count(out int n); [PreserveSig] int At(int i, out ISession s); }
        [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISession { [PreserveSig] int State(out int s); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); [PreserveSig] int Process(out int id); }
        /// flow: 0 who plays, 1 who listens.
        static List<One> Open(int flow, List<KeyValuePair<int[], string>> all)
        {
            List<One> l = new List<One>(); IMany many = null; IFinder f = null; try { f = (IFinder)new Finder(); int n; if (f.All(flow, 1, out many) != 0 || many.Count(out n) != 0) return l; for (int i = 0; i < n; i++) { IDevice d = null; object o = null; IList_ s = null; try { Guid id = typeof(IManager).GUID; int k; if (many.At(i, out d) != 0 || d.Activate(ref id, 23, IntPtr.Zero, out o) != 0 || ((IManager)o).List(out s) != 0 || s.Count(out k) != 0) continue; for (int j = 0; j < k; j++) { ISession one = null; try { int state, who; if (s.At(j, out one) != 0 || one.State(out state) != 0 || state == 2 || one.Process(out who) < 0 || who == 0) continue; foreach (KeyValuePair<int[], string> p in all) if (p.Key[0] == who) { l.Add(new One { Id = who, Name = p.Value, On = state == 1 }); break; } } catch (InvalidCastException) { } finally { Mf.Free(one); } } } finally { Mf.Free(s); Mf.Free(o); Mf.Free(d); } } } catch (COMException) { } catch (InvalidCastException) { } finally { Mf.Free(many); Mf.Free(f); } return l;
        }
        /// The numbers of the ones talking now.
        public static List<int> Now(int game, int most) { List<KeyValuePair<int[], string>> all = Everyone(); string name = null; foreach (KeyValuePair<int[], string> p in all) if (p.Key[0] == game) name = p.Value; List<One> playing = Open(0, all); List<int> l = new List<int>(); foreach (string n in Pick(playing, Open(1, all), name, most)) foreach (One o in playing) if (string.Equals(o.Name, n, StringComparison.OrdinalIgnoreCase)) { l.Add(Root(o.Id, all)); break; } return l; }
        public static bool Alive(int id) { try { using (Process p = Process.GetProcessById(id)) return !p.HasExited; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } catch (System.ComponentModel.Win32Exception) { return true; } }
    }

    /// The sound of the conversations. A call can begin in the middle of the game, so every few seconds it looks again; the looking happens away from the thread of the sound, which cannot be late.
    sealed class CallEar : IEar
    {
        public const int Most = 3; readonly int game; readonly IEar[] seat = new IEar[Most]; readonly int[] who = new int[Most]; readonly Func<int, IEar> open; readonly Func<int, int, List<int>> now; readonly Func<int, bool> alive; readonly object gate = new object(); int looked; volatile bool looking, over; string failed;
        public CallEar(int game) : this(game, delegate(int id) { return new SoundEar(1, id); }, Callers.Now, Callers.Alive) { }
        internal CallEar(int game, Func<int, IEar> open, Func<int, int, List<int>> now, Func<int, bool> alive) { this.game = game; this.open = open; this.now = now; this.alive = alive; looked = Environment.TickCount; Look(); }
        public int Parts { get { return Most; } } public string Problem { get { lock (gate) { for (int i = 0; i < Most; i++) if (seat[i] != null) return null; return failed; } } }
        internal void Look()
        {
            List<int> l = now(game, Most); for (int i = 0; i < Most; i++) { IEar gone = null; lock (gate) if (seat[i] != null && !l.Contains(who[i]) && !alive(who[i])) { gone = seat[i]; seat[i] = null; who[i] = 0; } if (gone != null) gone.Dispose(); }
            foreach (int id in l) { int free = -1; lock (gate) { if (Array.IndexOf(who, id) >= 0) continue; free = Array.IndexOf(seat, null); } if (free < 0) break; IEar e = open(id); if (e.Problem != null) { failed = e.Problem; e.Dispose(); continue; } lock (gate) { if (over) { e.Dispose(); return; } seat[free] = e; who[free] = id; } }
        }
        public void Drain(Action<int, short[], int> give)
        {
            for (int i = 0; i < Most; i++) { int part = i; lock (gate) if (seat[i] != null) seat[i].Drain(delegate(int none, short[] pcm, int count) { give(part, pcm, count); }); }
            if (looking || unchecked(Environment.TickCount - looked) < 3000) return; looking = true; looked = Environment.TickCount; ThreadPool.QueueUserWorkItem(delegate { try { if (!over) Look(); } catch (COMException) { } catch (InvalidCastException) { } finally { looking = false; } });
        }
        public void Dispose() { lock (gate) { over = true; for (int i = 0; i < Most; i++) if (seat[i] != null) { seat[i].Dispose(); seat[i] = null; } } }
    }
}
