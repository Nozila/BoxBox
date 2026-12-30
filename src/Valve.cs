using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BoxBox
{
    /// The small separate process that talks to the Steam that is already open, by the library that Steam itself installs. Steam sees one game open, of the account that is signed in, and nothing is hidden from it.
    /// It takes no password and no key. It ends when the program that called it ends, when Steam closes, or when another game opens.
    static class Valve
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string f, IntPtr z, uint how); [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr m, string n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] delegate IntPtr Create(string version, out int bad); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Next(int pipe, out Told t); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Free(int pipe);
        [StructLayout(LayoutKind.Sequential)] struct Told { public int User, Id; public IntPtr Data; public int Size; }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int PipeOf(IntPtr me); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int UserOf(IntPtr me, int pipe); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void LeaveOf(IntPtr me, int pipe, int user); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool ShutOf(IntPtr me, int pipe); [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] delegate IntPtr PartOf(IntPtr me, int user, int pipe, string version);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Is(IntPtr me); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool IsOf(IntPtr me, uint app); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint WhenOf(IntPtr me, uint app); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr IdOf(IntPtr me, out ulong id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Named(IntPtr me, IntPtr name); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool State(IntPtr me, IntPtr name, [MarshalAs(UnmanagedType.I1)] out bool got, out uint when); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate ulong For(IntPtr me, ulong who);
        const string Root = @"Software\Valve\Steam"; static object Value(string at, string name) { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(at)) return k == null ? null : k.GetValue(name); }
        /// The game Steam says is open now. 0: none.
        internal static int Playing() { try { object v = Value(Root, "RunningAppID"); return v is int ? (int)v : 0; } catch (IOException) { return 0; } catch (System.Security.SecurityException) { return 0; } catch (UnauthorizedAccessException) { return 0; } }

        // ---- inside the small process
        static IntPtr client; static int pipe, user; static Next next; static Free free;
        static string Join()
        {
            if (IntPtr.Size != 8) return "old"; string f = Value(Root + @"\ActiveProcess", "SteamClientDll64") as string; object pid = Value(Root + @"\ActiveProcess", "pid"); if (f == null || !File.Exists(f) || !(pid is int) || (int)pid == 0) return "closed"; if (!Seal.By(f, Depot.Maker)) return "maker"; /* only a library signed by Valve is opened */ IntPtr m = LoadLibraryEx(f, IntPtr.Zero, 8); if (m == IntPtr.Zero) return "library";
            Create make = Of<Create>(m, "CreateInterface"); next = Of<Next>(m, "Steam_BGetCallback"); free = Of<Free>(m, "Steam_FreeLastCallback"); if (make == null || next == null || free == null) return "library"; int bad; foreach (string v in new string[] { "SteamClient020", "SteamClient021" }) { client = make(v, out bad); if (client != IntPtr.Zero) break; } if (client == IntPtr.Zero) return "library";
            pipe = Fare.At<PipeOf>(client, 0)(client); if (pipe == 0) return "closed"; user = Fare.At<UserOf>(client, 2)(client, pipe); return user == 0 ? "account" : null;
        }
        static T Of<T>(IntPtr m, string name) where T : class { IntPtr p = GetProcAddress(m, name); return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T; }
        static void Part() { try { if (user != 0) Fare.At<LeaveOf>(client, 4)(client, pipe, user); if (pipe != 0) Fare.At<ShutOf>(client, 1)(client, pipe); } catch (Exception) { } }
        static IntPtr Piece(int slot, params string[] versions) { foreach (string v in versions) { IntPtr p = Fare.At<PartOf>(client, slot)(client, user, pipe, v); if (p != IntPtr.Zero) return p; } return IntPtr.Zero; }
        static ulong Id(IntPtr o, int slot) { ulong id; Fare.At<IdOf>(o, slot)(o, out id); return id; }
        /// The account that is open is not the one whose games were on the screen.
        internal static bool Other(string seat, ulong who) { return !string.IsNullOrEmpty(seat) && seat != who.ToString(); }
        internal static int Run(string[] args)
        {
            string what = args.Length > 1 ? args[1] : "", app = args.Length > 2 ? args[2] : ""; uint n; if (!uint.TryParse(app, out n) || n == 0) return 2; TextWriter say = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)); TextReader hear = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); Action<string> tell = delegate(string s) { say.WriteLine(s); say.Flush(); }; bool gone = false;
            string bad = Join(); if (bad != null) { tell("no|" + bad); Part(); return 1; } try
            {
                IntPtr me = Piece(5, "SteamUser021", "SteamUser020", "SteamUser023"), apps = Piece(15, "STEAMAPPS_INTERFACE_VERSION008", "STEAMAPPS_INTERFACE_VERSION009"); if (me == IntPtr.Zero || apps == IntPtr.Zero) { tell("no|library"); return 1; } Is on = Fare.At<Is>(me, 1); if (!on(me)) { tell("no|account"); return 1; } ulong who = Id(me, 2); if (args.Length > 3 && Other(args[3], who)) { tell("no|other"); return 1; } if (!Fare.At<IsOf>(apps, 6)(apps, n)) { tell("no|owner"); return 1; }
                if (what == "own") { tell("ok|" + who + "|" + Fare.At<WhenOf>(apps, 8)(apps, n)); return 0; } if (Id(apps, 20) != who || Fare.At<Is>(apps, 27)(apps)) { tell("no|owner"); return 1; } int other = Playing(); if (other != 0 && other != (int)n) { tell("no|game"); return 1; }
                if (what == "play") { tell("ok|" + who); Thread t = new Thread(delegate() { try { while (hear.ReadLine() != null) { } } catch (IOException) { } gone = true; }); t.IsBackground = true; t.Start(); while (!Volatile.Read(ref gone)) { Thread.Sleep(1000); Told c; for (int i = 0; i < 50 && next(pipe, out c); i++) free(pipe); if (!on(me)) { tell("no|account"); return 0; } other = Playing(); if (other != 0 && other != (int)n) { tell("no|game"); return 0; } } return 0; }
                if (what == "set") return Mark(who, hear.ReadToEnd(), tell); tell("no|library"); return 2;
            }
            finally { Part(); }
        }
        static bool Wait(int id, int ms) { Stopwatch w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Told c; while (next(pipe, out c)) { bool hit = c.Id == id && c.Data != IntPtr.Zero && c.Size >= 12; int how = hit ? Marshal.ReadInt32(c.Data, 8) : 0; free(pipe); if (hit) return how == 1; } Thread.Sleep(50); } return false; }
        static T With<T>(string s, Func<IntPtr, T> work) { byte[] b = Encoding.UTF8.GetBytes(s + "\0"); IntPtr p = Marshal.AllocHGlobal(b.Length); try { Marshal.Copy(b, 0, p, b.Length); return work(p); } finally { Marshal.FreeHGlobal(p); } }
        /// Marks and unmarks what was asked, all or nothing. The state from before goes back first, so that whoever asked can undo.
        static int Mark(ulong who, string order, Action<string> tell)
        {
            Dictionary<string, object> want = Fare.Tree(order) as Dictionary<string, object>; int up = 0; IntPtr s = Piece(13, "STEAMUSERSTATS_INTERFACE_VERSION012"); if (s != IntPtr.Zero) { up = 1; Fare.At<Is>(s, 0)(s); } else { s = Piece(13, "STEAMUSERSTATS_INTERFACE_VERSION013"); if (s != IntPtr.Zero) Fare.At<For>(s, 15)(s, who); } if (s == IntPtr.Zero || want == null || want.Count == 0) { tell("no|library"); return 1; } if (!Wait(1101, 15000)) { tell("no|stats"); return 1; }
            State look = Fare.At<State>(s, 8 + up); Dictionary<string, object> was = new Dictionary<string, object>(); foreach (KeyValuePair<string, object> x in want) { bool got = false; uint when; if (!With(x.Key, delegate(IntPtr p) { return look(s, p, out got, out when); })) { tell("no|name"); return 1; } was[x.Key] = got; } tell("was|" + Ai.Js().Serialize(was)); foreach (KeyValuePair<string, object> x in want) { bool on = x.Value is bool && (bool)x.Value; Named go = Fare.At<Named>(s, (on ? 6 : 7) + up); if (!With(x.Key, delegate(IntPtr p) { return go(s, p); })) { tell("no|shut"); return 1; } /* nothing was stored yet, so nothing changed */ }
            if (!Fare.At<Is>(s, 9 + up)(s) || !Wait(1102, 15000)) { tell("no|store"); return 1; } foreach (KeyValuePair<string, object> x in want) { bool got = false; uint when; With(x.Key, delegate(IntPtr p) { return look(s, p, out got, out when); }); if (got != (x.Value is bool && (bool)x.Value)) { tell("no|store"); return 1; } } tell("ok|" + who); return 0;
        }

        // ---- on the side of the program
        internal static string Why(string code)
        {
            switch (code) { case "closed": return Lang.T("A Steam está fechada."); case "account": return Lang.T("Nenhuma conta está aberta na Steam."); case "owner": return Lang.T("Esta conta não é a dona do jogo."); case "other": return Lang.T("A conta aberta na Steam não é mais a mesma. Não mudei nada."); case "game": return Lang.T("Outro jogo está aberto."); case "maker": return Lang.T("O arquivo da Steam não tem a assinatura da Valve."); case "stats": return Lang.T("A Steam não mandou as conquistas deste jogo."); case "shut": return Lang.T("Uma delas só o servidor do jogo pode mudar. Nada foi gravado."); case "name": return Lang.T("O jogo não tem mais uma dessas conquistas. Nada foi gravado."); case "store": return Lang.T("A Steam não confirmou a gravação. Confira na página do jogo."); default: return Lang.T("Não consegui falar com a Steam."); }
        }
        internal static Process Call(string what, string app, string seat = null) { ProcessStartInfo i = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--steam " + what + " " + app + (string.IsNullOrEmpty(seat) ? "" : " " + seat)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 }; if (what != "own") i.EnvironmentVariables["SteamAppId"] = i.EnvironmentVariables["SteamGameId"] = app; try { return Process.Start(i); } catch (System.ComponentModel.Win32Exception) { return null; } }
        internal static string Line(Process p, int ms) { Task<string> t = p.StandardOutput.ReadLineAsync(); try { return t.Wait(ms) ? t.Result : null; } catch (AggregateException) { return null; } }
        internal static void End(Process p) { if (p == null) return; try { p.StandardInput.Close(); } catch (IOException) { } catch (InvalidOperationException) { } try { if (!p.WaitForExit(2500)) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } p.Dispose(); }
        /// When the account got the game, in the time of Steam. 0: she does not say. -1: no answer; why says it.
        internal static long Bought(string app, out string why) { why = null; Process p = Call("own", app); if (p == null) { why = Why(""); return -1; } try { string[] l = (Line(p, 15000) ?? "no|").Split('|'); long n; if (l[0] == "ok" && l.Length > 2 && long.TryParse(l[2], out n)) return n; why = Why(l.Length > 1 ? l[1] : ""); return -1; } finally { End(p); } }
        /// The way to change achievements of this account and of no other, even when another one signs in to Steam meanwhile.
        internal static Trophies.Setter Only(string seat) { return delegate(string app, Dictionary<string, bool> want, out Dictionary<string, bool> was) { return Set(seat, app, want, out was); }; }
        /// Changes achievements. was: how they were before. null when it was stored.
        static string Set(string seat, string app, Dictionary<string, bool> want, out Dictionary<string, bool> was)
        {
            was = null; Process p = Call("set", app, seat); if (p == null) return Why(""); try { byte[] b = new UTF8Encoding(false).GetBytes(Ai.Js().Serialize(want)); p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.Close(); for (int i = 0; i < 3; i++) { string s = Line(p, 40000); if (s == null) break; string[] l = s.Split(new char[] { '|' }, 2); if (l[0] == "was") { Dictionary<string, object> d = Fare.Tree(l[1]) as Dictionary<string, object>; was = new Dictionary<string, bool>(); if (d != null) foreach (KeyValuePair<string, object> x in d) was[x.Key] = x.Value is bool && (bool)x.Value; } else return l[0] == "ok" ? null : Why(l[1]); } return Why(""); } catch (IOException) { return Why(""); } finally { End(p); }
        }
    }
}
