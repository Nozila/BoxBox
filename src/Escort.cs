using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace BoxBox
{
    /// Between the task and the one that looks after the card. A task that runs as the person receives the variables the person can write (HKCU\Environment), and .NET obeys some of them before the first line of ours:
    /// any ordinary program could have its own library loaded with permission. So the task runs as Windows itself, and this opens the helper in the session of who asked, still as Windows and with a list of variables made here.
    static class Escort
    {
        public const string Mode = "--gpu-start"; const string Lock = "gpu.trava";
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Startup { public int Size; public string A, Desktop, Title; public int X, Y, W, H, Cw, Ch, Fill, Flags; public short Show, B; public IntPtr C, In, Out, Err; }
        [StructLayout(LayoutKind.Sequential)] struct Born { public IntPtr Process, Thread; public int Id, ThreadId; } [StructLayout(LayoutKind.Sequential)] struct Right { public int Count; public long Id; public int State; } [StructLayout(LayoutKind.Sequential)] struct Seat { public int Id; public IntPtr Name; public int State; }
        [DllImport("kernel32")] static extern IntPtr GetCurrentProcess(); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr h, out int code); [DllImport("kernel32")] static extern int WTSGetActiveConsoleSessionId();
        [DllImport("advapi32", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint access, out IntPtr token); [DllImport("advapi32", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr t, uint access, IntPtr a, int level, int kind, out IntPtr to); [DllImport("advapi32", SetLastError = true)] static extern bool SetTokenInformation(IntPtr t, int what, ref int value, int size);
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool LookupPrivilegeValue(string s, string name, out long id); [DllImport("advapi32", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr t, bool none, ref Right r, int size, IntPtr was, IntPtr n);
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessAsUser(IntPtr token, string exe, StringBuilder line, IntPtr a, IntPtr b, bool inherit, uint flags, byte[] block, string folder, ref Startup s, out Born p);
        [DllImport("wtsapi32", EntryPoint = "WTSEnumerateSessionsW")] static extern bool Seats(IntPtr server, int zero, int version, out IntPtr list, out int count); [DllImport("wtsapi32")] static extern void WTSFreeMemory(IntPtr p); [DllImport("kernel32")] static extern bool SetDefaultDllDirectories(uint flags);

        /// Started by the task. It stays while the helper is there, so that Windows does not start a second one.
        internal static int Run()
        {
            if (!Alone()) return 1; string home = Setup.New, exe = Path.Combine(home, "BoxBox.exe"); if (!Steward.Firm(home)) return 2;
            return Serve(Sessions(), delegate(int id) { return Open(id, exe, "\"" + exe + "\" --gpu", home, Block(Clean(home))); });
        }
        /// Opened by the task, and with libraries only from Windows and from its own folder. false: opened by somebody else.
        internal static bool Alone() { using (WindowsIdentity me = WindowsIdentity.GetCurrent()) if (!me.IsSystem) return false; try { SetDefaultDllDirectories(0xA00); } catch (EntryPointNotFoundException) { } return true; }
        /// The session that has the screen and somebody in it, -1 when there is none.
        internal static int Front() { List<int> l = Order(Seats_().FindAll(delegate(int[] s) { return s[1] == 0; }), WTSGetActiveConsoleSessionId()); return l.Count == 0 ? -1 : l[0]; }
        /// Whoever asked is found by trying: the helper leaves with 1 where nobody is asking. Any other answer ends the search.
        internal static int Serve(IEnumerable<int> sessions, Func<int, int> open) { int r = 1; foreach (int id in sessions) if ((r = open(id)) != 1) return r; return r; }
        /// Who has the screen first, then the others in use, then the ones left open. state: 0 in use, 4 left open.
        internal static List<int> Order(IList<int[]> all, int front) { List<int> l = new List<int>(); foreach (int want in new int[] { 0, 4 }) { foreach (int[] s in all) if (s[1] == want && s[0] == front) l.Add(s[0]); foreach (int[] s in all) if (s[1] == want && s[0] != front) l.Add(s[0]); } return l; }
        static List<int> Sessions() { return Order(Seats_(), WTSGetActiveConsoleSessionId()); }
        static List<int[]> Seats_() { List<int[]> l = new List<int[]>(); IntPtr p; int n; if (Seats(IntPtr.Zero, 0, 1, out p, out n)) try { for (int i = 0; i < n; i++) { Seat s = (Seat)Marshal.PtrToStructure(new IntPtr(p.ToInt64() + (long)i * Marshal.SizeOf(typeof(Seat))), typeof(Seat)); l.Add(new int[] { s.Id, s.State }); } } finally { WTSFreeMemory(p); } return l; }

        /// Made from what Windows itself answers, and not from what this process received. Only what a program needs to open.
        internal static SortedDictionary<string, string> Clean(string home)
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows), sys = Environment.SystemDirectory; SortedDictionary<string, string> d = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            d["SystemRoot"] = d["windir"] = win; d["SystemDrive"] = Path.GetPathRoot(win).TrimEnd('\\'); d["Path"] = sys + ";" + win; d["PATHEXT"] = ".COM;.EXE"; d["ComSpec"] = Path.Combine(sys, "cmd.exe"); d["OS"] = "Windows_NT"; d["NUMBER_OF_PROCESSORS"] = Environment.ProcessorCount.ToString(System.Globalization.CultureInfo.InvariantCulture); d["PROCESSOR_ARCHITECTURE"] = "AMD64";
            d["ProgramData"] = d["ALLUSERSPROFILE"] = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); d["ProgramFiles"] = d["ProgramW6432"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); d["ProgramFiles(x86)"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86); d["CommonProgramFiles"] = d["CommonProgramW6432"] = Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles); d["TEMP"] = d["TMP"] = home; return d; // the temporary folder too is one that ordinary programs cannot write in
        }
        internal static byte[] Block(IDictionary<string, string> d) { StringBuilder b = new StringBuilder(); foreach (KeyValuePair<string, string> x in d) b.Append(x.Key).Append('=').Append(x.Value).Append('\0'); return Encoding.Unicode.GetBytes(b.Append('\0').ToString()); }

        /// The number Windows gave, below zero: the list of tasks shows it as the last result.
        static int Failed() { return -Math.Max(1, Marshal.GetLastWin32Error()); }
        /// Opens it with the identity of this process in that session (-1: this one) and waits. Below zero: Windows did not let it.
        internal static int Open(int session, string exe, string line, string folder, byte[] block)
        {
            IntPtr mine, token = IntPtr.Zero; if (!OpenProcessToken(GetCurrentProcess(), 0x2A, out mine)) return Failed(); try
            {
                if (!DuplicateTokenEx(mine, 0x2000000, IntPtr.Zero, 2, 1, out token)) return Failed(); if (session >= 0) { Raise(); if (!SetTokenInformation(token, 12, ref session, 4)) return Failed(); } return Start(token, session >= 0, exe, line, folder, block, true);
            }
            finally { if (token != IntPtr.Zero) CloseHandle(token); CloseHandle(mine); }
        }
        /// Windows itself has this right, and it is only put to use here.
        internal static void Raise() { IntPtr mine; if (!OpenProcessToken(GetCurrentProcess(), 0x28, out mine)) return; try { Right r = new Right { Count = 1, State = 2 }; if (LookupPrivilegeValue(null, "SeTcbPrivilege", out r.Id)) AdjustTokenPrivileges(mine, false, ref r, 0, IntPtr.Zero, IntPtr.Zero); } finally { CloseHandle(mine); } }
        /// screen: on the desktop of the person. wait: until it closes, and its answer comes back.
        internal static int Start(IntPtr token, bool screen, string exe, string line, string folder, byte[] block, bool wait)
        {
            Startup s = new Startup { Desktop = screen ? @"winsta0\default" : null }; s.Size = Marshal.SizeOf(s); Born p = new Born(); bool ok = false; foreach (uint away in new uint[] { 0x1000000, 0 }) if (ok = CreateProcessAsUser(token, exe, new StringBuilder(line), IntPtr.Zero, IntPtr.Zero, false, 0x8000400 | away, block, folder, ref s, out p)) break; if (!ok) return Failed(); // first out of the group of the task: a group of processes is of one session only
            CloseHandle(p.Thread); try { if (!wait) return 0; int code; WaitForSingleObject(p.Process, uint.MaxValue); return GetExitCodeProcess(p.Process, out code) ? code : -1; } finally { CloseHandle(p.Process); }
        }

        // ---- before the Windows question
        /// What would let another program in together with ours, before our first line: .NET obeys these variables and a file of settings beside the program, and Windows looks for libraries in that same folder first.
        /// machine: what an administrator put there for everybody is theirs to decide. null: nothing found. The first word says which kind it is.
        internal static string[] Planted(IDictionary<string, string> given, IDictionary<string, string> machine, IEnumerable<string> beside, Func<string, bool> windows)
        {
            foreach (KeyValuePair<string, string> v in given) { string n = v.Key.ToUpperInvariant(), all; if ((n == "COR_ENABLE_PROFILING" || n.StartsWith("COR_PROFILER") || n.StartsWith("COMPLUS_") || n.StartsWith("APPDOMAIN_MANAGER_") || n == "DEVPATH") && !(machine.TryGetValue(v.Key, out all) && all == v.Value)) return new string[] { "variavel", v.Key }; }
            foreach (string f in beside) { string n = Path.GetFileName(f), l = n.ToLowerInvariant(); if (l == "boxbox.exe.config" || l == "boxbox.exe.local" || l.EndsWith(".dll") && windows(n)) return new string[] { "arquivo", n }; } return null;
        }
        /// asked: this process already has the permission, and looks at what it received; otherwise, at what the one with permission would receive.
        internal static string[] Planted(bool asked)
        {
            Dictionary<string, string> given = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), machine = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); if (asked) Pour(Environment.GetEnvironmentVariables(), given); else { Pour(Microsoft.Win32.Registry.CurrentUser, "Environment", given); Pour(Microsoft.Win32.Registry.CurrentUser, "Volatile Environment", given); } Pour(Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Machine), machine);
            string sys = Environment.SystemDirectory, net = RuntimeEnvironment.GetRuntimeDirectory(); try { return Planted(given, machine, Directory.GetFileSystemEntries(Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location)), delegate(string n) { return File.Exists(Path.Combine(sys, n)) || File.Exists(Path.Combine(net, n)); }); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }
        static void Pour(System.Collections.IDictionary from, Dictionary<string, string> to) { foreach (System.Collections.DictionaryEntry x in from) to[(string)x.Key] = x.Value as string; }
        static void Pour(Microsoft.Win32.RegistryKey root, string name, Dictionary<string, string> to) { try { using (Microsoft.Win32.RegistryKey k = root.OpenSubKey(name)) if (k != null) { foreach (string n in k.GetValueNames()) to[n] = Convert.ToString(k.GetValue(n)); foreach (string n in k.GetSubKeyNames()) Pour(k, n, to); } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } }
        internal static string Warn(string[] found) { return found[0] == "variavel" ? Lang.T("Não pedi a permissão. A variável ") + found[1] + Lang.T(", na sua conta do Windows, pode fazer outro programa entrar junto com o Box Box. Se você não a usa, apague em Editar as variáveis de ambiente para sua conta e tente de novo.") : Lang.T("Não pedi a permissão. O arquivo ") + found[1] + Lang.T(", na pasta do Box Box, não é meu e pode fazer outro programa entrar junto. Tire esse arquivo de lá e tente de novo."); }

        /// One hand on the card at a time, also if the task was ended and started again. null: there is one already.
        internal static FileStream Only(string home) { try { return new FileStream(Path.Combine(home, Lock), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        /// Somebody in this session is asking now.
        internal static bool Asking(GpuLink l) { int age = l.Age(GpuLink.HostBeat); return l[GpuLink.Leave] == 0 && age > -5000 && age < 12000; }
        /// Only for the uninstaller: ending the task does not end who it opened in another session.
        internal static void End(string helper)
        {
            try { Process.EnterDebugMode(); } catch (System.ComponentModel.Win32Exception) { } int me; using (Process p = Process.GetCurrentProcess()) me = p.Id;
            foreach (Process p in Process.GetProcesses()) using (p) try { if (p.Id != me && string.Equals(ThrottleStop.PathOf(p.Id), helper, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(3000); } } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }

        // ---- the first yes
        /// Who made the folder may be written as its owner, and the owner can always change the rules. false: it stays open to somebody who is not an administrator.
        internal static bool Shut(string folder) { return Shut(folder, Path.Combine(folder, "BoxBox.exe")); }
        internal static bool Shut(string folder, params string[] files)
        {
            if (Steward.Firm(folder, files)) return true; SecurityIdentifier boss = new SecurityIdentifier("S-1-5-32-544"), sys = new SecurityIdentifier("S-1-5-18"), all = new SecurityIdentifier("S-1-5-32-545"); InheritanceFlags down = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit; try
            {
                DirectorySecurity d = new DirectorySecurity(); d.SetAccessRuleProtection(true, false); d.SetOwner(boss); FileSecurity f = new FileSecurity(); f.SetAccessRuleProtection(true, false); f.SetOwner(boss); foreach (SecurityIdentifier who in new SecurityIdentifier[] { boss, sys, all }) { FileSystemRights may = who == all ? FileSystemRights.ReadAndExecute : FileSystemRights.FullControl; d.AddAccessRule(new FileSystemAccessRule(who, may, down, PropagationFlags.None, AccessControlType.Allow)); f.AddAccessRule(new FileSystemAccessRule(who, may, AccessControlType.Allow)); }
                Directory.SetAccessControl(folder, d); foreach (string x in files) if (File.Exists(x)) File.SetAccessControl(x, f);
            }
            catch (InvalidOperationException) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } return Steward.Firm(folder, files);
        }
        /// The file this very process was opened from, read in one go with nobody able to change it meanwhile, and compared with what Windows put in the memory. null: another one is in its place.
        internal static byte[] Self(string file, IntPtr at)
        {
            byte[] b; using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) { if (f.Length > 400L << 20) return null; b = new byte[f.Length]; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; if (n < b.Length) return null; } return Same(b, at) ? b : null;
        }
        /// Section by section: Windows maps each one as it is in the file, and only the header receives the address where it landed.
        internal static bool Same(byte[] b, IntPtr at)
        {
            if (at == IntPtr.Zero || at == new IntPtr(-1) || b.Length < 0x200) return false; int pe = BitConverter.ToInt32(b, 0x3C); if (pe < 0 || pe > b.Length - 264 || pe > 3000 || Marshal.ReadInt32(at, 0x3C) != pe || BitConverter.ToInt32(b, pe) != 0x4550) return false; int count = BitConverter.ToUInt16(b, pe + 6), head = pe + 24 + BitConverter.ToUInt16(b, pe + 20); if (count == 0 || count > 40 || head + count * 40 > b.Length) return false;
            for (int i = pe; i < head + count * 40; i++) if ((i < pe + 48 || i >= pe + 56) && Marshal.ReadByte(at, i) != b[i]) return false; // 48 to 55: the address
            byte[] now = new byte[65536]; for (int i = 0; i < count; i++) { int s = head + i * 40; long size = Math.Min(BitConverter.ToUInt32(b, s + 8), BitConverter.ToUInt32(b, s + 16)), where = BitConverter.ToUInt32(b, s + 12), from = BitConverter.ToUInt32(b, s + 20); if (from + size > b.Length) return false; for (long k = 0; k < size; k += now.Length) { int n = (int)Math.Min(now.Length, size - k); Marshal.Copy(new IntPtr(at.ToInt64() + where + k), now, 0, n); for (int j = 0; j < n; j++) if (now[j] != b[from + k + j]) return false; } } return true;
        }
    }
}
