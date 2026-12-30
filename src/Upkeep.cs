using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BoxBox
{
    /// One process at one moment: the processor it used since it was opened, in milliseconds, and the memory it takes.
    public sealed class Toil { public int Id; public string Name; public double Cpu, Gb; }

    /// What goes wrong in a computer without anybody seeing it: a program with no window that keeps the processor busy, memory at its end, a disk that says it is failing, an update waiting for a restart. Looked at every two minutes, never with a game open, and only told after it lasted.
    public sealed class Upkeep
    {
        sealed class Mark { public double Cpu, First; public DateTime Seen, Since; }
        const double Core = .8, Tight = .07; /* Core: of one part of the processor; Tight: of the memory still free */ const int Long = 12, Lasting = 8; // minutes
        readonly Dictionary<int, Mark> marks = new Dictionary<int, Mark>(); readonly List<Toil> busy = new List<Toil>(); readonly Dictionary<string, List<int>> kin = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase); /* the processes of each program: a browser works in several, and only one of them has the window */ DateTime last, tight, disks; double free = -1; Toil most; readonly List<KeyValuePair<string, int>> sick = new List<KeyValuePair<string, int>>(); bool waits; double days;
        /// Replaced by the tests: does this process have a window, and the name its maker gave it.
        internal Func<int, bool> Window = delegate(int id) { try { using (Process p = Process.GetProcessById(id)) return p.MainWindowHandle != IntPtr.Zero; } catch (ArgumentException) { return true; } catch (InvalidOperationException) { return true; } }; internal Func<Toil, string> Label = delegate(Toil t) { Eater e = new Eater(); e.Name = t.Name; e.Ids.Add(t.Id); return Checkup.Called(e); };
        /// A game began, or it slept: what was being counted does not count any more.
        public void Forget() { marks.Clear(); busy.Clear(); tight = DateTime.MinValue; most = null; }

        /// open: the fraction of the memory that is free; gb: how much that is.
        public void Add(DateTime now, List<Toil> all, double open, double gb)
        {
            if (last != DateTime.MinValue && ((now - last).TotalMinutes > 6 || now < last)) Forget(); double passed = last == DateTime.MinValue ? 0 : (now - last).TotalMilliseconds; busy.Clear(); kin.Clear(); HashSet<int> here = new HashSet<int>(); Dictionary<string, Toil> sum = new Dictionary<string, Toil>(StringComparer.OrdinalIgnoreCase); foreach (Toil t in all)
            {
                Toil s; if (!sum.TryGetValue(t.Name, out s)) sum[t.Name] = s = new Toil { Id = t.Id, Name = t.Name }; s.Gb += t.Gb; here.Add(t.Id); List<int> same; if (!kin.TryGetValue(t.Name, out same)) kin[t.Name] = same = new List<int>(); same.Add(t.Id); Mark m; if (!marks.TryGetValue(t.Id, out m)) { marks[t.Id] = new Mark { Cpu = t.Cpu, First = t.Cpu, Seen = now, Since = now }; continue; }
                if (m.Seen != last || t.Cpu < m.Cpu || (t.Cpu - m.Cpu) < Core * passed) { m.Since = now; m.First = t.Cpu; } m.Cpu = t.Cpu; m.Seen = now; if ((now - m.Since).TotalMinutes >= Long) busy.Add(new Toil { Id = t.Id, Name = t.Name, Cpu = (t.Cpu - m.First) / (now - m.Since).TotalMilliseconds, Gb = (now - m.Since).TotalMinutes });
            }
            foreach (int id in new List<int>(marks.Keys)) if (!here.Contains(id)) marks.Remove(id); busy.Sort(delegate(Toil a, Toil b) { return b.Cpu.CompareTo(a.Cpu); }); most = null; foreach (Toil s in sum.Values) if (most == null || s.Gb > most.Gb) most = s; free = gb; if (open < 0 || open >= Tight) tight = DateTime.MinValue; else if (tight == DateTime.MinValue) tight = now; last = now;
        }
        static readonly List<string> Works = new List<string> { "tiworker", "trustedinstaller", "mousocoreworker", "msiexec", "wuauclt", "llama-server", "compattelrunner", "mscorsvw", "ngen" }; // these work hard for a while and then end by themselves
        /// What lasted long enough to be worth a word. cores: the parts of the processor of this computer.
        public List<Nudge> Tell(DateTime now, int cores)
        {
            List<Nudge> l = new List<Nudge>(); foreach (KeyValuePair<string, int> d in sick) l.Add(new Nudge { Key = "defeito " + d.Key + " " + now.Year + "-" + now.DayOfYear / 7, Rank = 2, Grave = true, Text = Lang.T("O disco ") + d.Key + (d.Value == 2 ? Lang.T(" diz que está com defeito.") : Lang.T(" diz que pode falhar.")) + Lang.T(" Copie o que for importante para outro lugar antes de qualquer outra coisa.") });
            if (tight != DateTime.MinValue && (now - tight).TotalMinutes >= Lasting) l.Add(new Nudge { Key = "memoria " + now.ToString("yyyy-MM-dd"), Grave = true, Text = Lang.T("A memória está quase cheia há ") + (now - tight).TotalMinutes.ToString("0") + Lang.T(" minutos: ") + free.ToString("0.0", Lang.Culture) + Lang.T(" GB livres.") + (most == null || most.Gb < 1 ? "" : Lang.T(" Quem mais usa é ") + Label(most) + ", " + most.Gb.ToString("0.0", Lang.Culture) + " GB.") });
            foreach (Toil t in busy) { if (Checkup.Never.Contains(t.Name.ToLowerInvariant()) || Works.Contains(t.Name.ToLowerInvariant()) || Window(t.Id) || kin.ContainsKey(t.Name) && kin[t.Name].Exists(delegate(int id) { return Window(id); })) continue; l.Add(new Nudge { Key = "fundo " + t.Name + " " + now.ToString("yyyy-MM-dd"), Grave = true, Text = Label(t) + Lang.T(" está sem janela aberta e ocupa ") + Math.Max(1, Math.Round(t.Cpu / Math.Max(1, cores) * 100)).ToString("0") + Lang.T("% do processador há ") + t.Gb.ToString("0") + Lang.T(" minutos. Isso esquenta e gasta energia. Se você não sabe por quê, reiniciar esse programa costuma resolver.") }); break; }
            if (waits && days >= 3) l.Add(new Nudge { Key = "reinicio " + now.Year + "-" + now.DayOfYear / 7, Grave = true, Text = Lang.T("O Windows espera reiniciar para terminar uma atualização, e está ligado há ") + Math.Floor(days).ToString("0") + Lang.T(" dias. Se você reiniciar quando for bom, ele não escolhe a hora por você.") }); return l;
        }
        /// For the tests: what the slow readings said.
        internal void Slow(List<KeyValuePair<string, int>> l, bool restart, double on) { sick.Clear(); sick.AddRange(l); waits = restart; days = on; }

        // ---- the real readings
        [DllImport("kernel32")] static extern ulong GetTickCount64();
        /// Everything, from this computer. The disks and the updates only twice a day.
        public void Read(DateTime now)
        {
            List<Toil> all = new List<Toil>(); foreach (Process p in Process.GetProcesses()) using (p) try { if (p.Id > 4) all.Add(new Toil { Id = p.Id, Name = p.ProcessName, Cpu = p.TotalProcessorTime.TotalMilliseconds, Gb = p.PrivateMemorySize64 / 1073741824.0 }); } catch (Win32Exception) { } catch (InvalidOperationException) { } double whole, gb = Monitor.Free(out whole); Add(now, all, whole <= 0 ? -1 : gb / whole, gb); if (disks != DateTime.MinValue && Math.Abs((now - disks).TotalHours) < 12) return; disks = now; List<KeyValuePair<string, int>> bad = new List<KeyValuePair<string, int>>();
            try { using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, HealthStatus FROM MSFT_PhysicalDisk")) using (ManagementObjectCollection c = s.Get()) foreach (ManagementBaseObject o in c) using (o) { int h = o["HealthStatus"] == null ? 0 : Convert.ToInt32(o["HealthStatus"]); if (h == 1 || h == 2) bad.Add(new KeyValuePair<string, int>(((o["FriendlyName"] as string) ?? "").Trim(), h)); } } catch (ManagementException) { } catch (COMException) { } catch (UnauthorizedAccessException) { }
            bool restart = false; try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")) restart = k != null; } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } Slow(bad, restart, GetTickCount64() / 86400000.0);
        }
    }
}
