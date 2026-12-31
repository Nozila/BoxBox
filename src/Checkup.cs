using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

namespace BoxBox
{
    /// One thing about the computer that was looked at just now, with what was found.
    public sealed class Check { public string Id, Group, Name, Value, Text, Kind, Label, Act, Shape; public double Fill = -1, Size; public int Many; } // Kind: good, warn, bad, info or none (could not be read); Act: a page of the Windows settings

    /// One program and what it takes from the game.
    public sealed class Eater { public string Name, Label; public double Gb, Cpu; public List<int> Ids = new List<int>(); public bool Window; }

    /// Looks at the settings of Windows and at the parts, on any computer and without permission. Looking changes nothing: a
    /// switch is only changed by the button the person pressed, or in the page of Windows where they decide.
    public static class Checkup
    {
        static readonly CultureInfo Br = Lang.Culture;
        [DllImport("powrprof")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme); [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr p);
        [StructLayout(LayoutKind.Sequential)] struct Space { public ulong Total, Free, Used; }
        [DllImport("nvml")] static extern int nvmlInit_v2(); [DllImport("nvml")] static extern int nvmlShutdown(); [DllImport("nvml")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d); [DllImport("nvml")] static extern int nvmlDeviceGetBAR1MemoryInfo(IntPtr d, out Space s); [DllImport("nvml")] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out Space s); [DllImport("nvml")] static extern int nvmlDeviceGetMaxPcieLinkWidth(IntPtr d, out uint n); [DllImport("nvml")] static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr d, out uint n); [DllImport("nvml")] static extern int nvmlDeviceGetMaxPcieLinkGeneration(IntPtr d, out uint n);
        const string Cards = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        /// Memory of the biggest graphics chip in GB, from the registry, so that the chip can stay asleep. -1 when unknown.
        public static double VideoMemory()
        {
            double best = -1; try { using (RegistryKey c = Registry.LocalMachine.OpenSubKey(Cards)) if (c != null) foreach (string n in c.GetSubKeyNames()) try { using (RegistryKey k = c.OpenSubKey(n)) if (k != null && k.GetValue("HardwareInformation.qwMemorySize") is long) best = Math.Max(best, (long)k.GetValue("HardwareInformation.qwMemorySize") / 1073741824.0); } catch (System.Security.SecurityException) { } } catch (System.Security.SecurityException) { } return best;
        }
        /// The switches of Windows that belong to the person and are changed right here, when they press the button. True when it stayed.
        internal static bool Set(string what)
        {
            string path = what == "mode" ? @"Software\Microsoft\GameBar" : what == "dvr" ? @"Software\Microsoft\Windows\CurrentVersion\GameDVR" : null, name = what == "mode" ? "AutoGameModeEnabled" : "HistoricalCaptureEnabled"; int v = what == "mode" ? 1 : 0; if (path == null) return false; try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(path)) { k.SetValue(name, v, RegistryValueKind.DWord); return k.GetValue(name) is int && (int)k.GetValue(name) == v; } } catch (UnauthorizedAccessException) { return false; } catch (System.Security.SecurityException) { return false; } catch (IOException) { return false; }
        }
        static object Value(RegistryKey root, string path, string name) { try { using (RegistryKey k = root.OpenSubKey(path)) return k == null ? null : k.GetValue(name); } catch (System.Security.SecurityException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        static List<ManagementBaseObject> Ask(string space, string query)
        {
            List<ManagementBaseObject> l = new List<ManagementBaseObject>(); try { ManagementObjectSearcher s = new ManagementObjectSearcher(new ManagementScope(space), new ObjectQuery(query)); s.Options.Timeout = TimeSpan.FromSeconds(8); using (s) foreach (ManagementBaseObject o in s.Get()) l.Add(o); } catch (ManagementException) { } catch (COMException) { } catch (UnauthorizedAccessException) { } return l;
        }
        static double Num(object o) { try { return o == null ? -1 : Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch (FormatException) { return -1; } catch (InvalidCastException) { return -1; } }

        /// games: full paths of the games that are known, so that their disks can be looked at. Takes about a second, so never on the window's thread.
        public static List<Check> Run(IEnumerable<string> games) { return Run(games, null); }
        /// each: what was read so far, after every part.
        public static List<Check> Run(IEnumerable<string> games, Action<List<Check>> each)
        {
            List<Check> l = new List<Check>(); Action<string, string, string, string, string, string, string, string> put = delegate(string id, string group, string kind, string name, string value, string text, string label, string act) { Check c = new Check(); c.Id = id; c.Group = group; c.Kind = kind; c.Name = name; c.Value = value; c.Text = text; c.Label = label; c.Act = act; l.Add(c); made = c; };
            foreach (Action<Action<string, string, string, string, string, string, string, string>> part in new Action<Action<string, string, string, string, string, string, string, string>>[] { Screen, Memory, Card, delegate(Action<string, string, string, string, string, string, string, string> p) { Disks(games, p); }, System_, Battery }) try { part(put); if (each != null && l.Count > 0) each(new List<Check>(l)); } catch (Exception) { } // one part that cannot be read never hides the others
            return l;
        }
        [ThreadStatic] static Check made; // the last one that was said, to put its numbers beside the words
        static void Screen(Action<string, string, string, string, string, string, string, string> put)
        {
            int now = Watcher.Current(), best = Watcher.Fastest(); if (now <= 0) return; bool slow = best > now * 1.05; put("hz", Lang.T("Imagem"), slow ? "warn" : "good", Lang.T("Taxa da tela"), now + " Hz", slow ? Lang.T("A tela aceita ") + best + Lang.T(" Hz nesta resolução. Hoje os quadros acima de ") + now + Lang.T(" não aparecem.") : Lang.T("É a mais alta que a tela aceita nesta resolução."), slow ? Lang.T("Mudar no Windows") : null, "ms-settings:display-advanced"); made.Fill = best > 0 ? Math.Min(1, now / (double)best) : -1; made.Size = best;
        }
        static void Memory(Action<string, string, string, string, string, string, string, string> put)
        {
            List<ManagementBaseObject> all = Ask(@"root\cimv2", "SELECT DeviceLocator, BankLabel, Capacity, Speed, ConfiguredClockSpeed FROM Win32_PhysicalMemory"); if (all.Count == 0) { put("ram", Lang.T("Peças"), "none", Lang.T("Memória RAM"), Lang.T("Sem leitura"), Lang.T("O Windows não informou os pentes."), null, null); return; }
            List<string> places = new List<string>(); double gb = 0, rated = 0, real = 0; foreach (ManagementBaseObject m in all) { gb += Num(m["Capacity"]) / 1073741824; rated = Math.Max(rated, Num(m["Speed"])); real = Math.Max(real, Num(m["ConfiguredClockSpeed"])); places.Add((m["BankLabel"] as string) + " " + (m["DeviceLocator"] as string)); }
            string size = gb.ToString("0", Br) + " GB" + (real > 0 ? Lang.T(" a ") + real.ToString("0") + " MT/s" : ""); if (rated > 0 && real > 0 && real < rated * .97) put("ram", Lang.T("Peças"), "warn", Lang.T("Memória RAM"), size, Lang.T("O pente é vendido como ") + rated.ToString("0") + Lang.T(" MT/s e está mais lento. Costuma ser o perfil XMP ou EXPO desligado na BIOS."), null, null);
            else if (all.Count == 1) put("ram", Lang.T("Peças"), "warn", Lang.T("Memória RAM"), size + Lang.T(", um pente"), Lang.T("Com um pente só, o processador tem metade do caminho até a memória. Isso pesa quando ele é o limite do jogo."), null, null); else put("ram", Lang.T("Peças"), "good", Lang.T("Memória RAM"), size + ", " + all.Count + Lang.T(" pentes"), Lang.T("Na velocidade nominal") + (Channels(places) >= 2 ? Lang.T(" e em dois canais ou mais.") : "."), null, null); made.Many = all.Count;
        }
        /// Channels in use, from the names the board gives to the slots: "Controller0-ChannelA", "ChannelB-DIMM0", "DIMM_A2", "P0 CHANNEL A".
        internal static int Channels(List<string> places) { List<string> seen = new List<string>(); foreach (string p in places) { string u = p.ToUpperInvariant(); System.Text.RegularExpressions.Match c = System.Text.RegularExpressions.Regex.Match(u, @"CONTROLLER\s*(\d)"), h = System.Text.RegularExpressions.Regex.Match(u, @"CHANNEL\s*([A-H0-9])|DIMM[_\s]?([A-H])\d"); if (!h.Success) return 0; string k = c.Groups[1].Value + h.Groups[1].Value + h.Groups[2].Value; if (!seen.Contains(k)) seen.Add(k); } return seen.Count; }
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions] static void Card(Action<string, string, string, string, string, string, string, string> put)
        {
            try
            {
                IntPtr d; if (CardLib.Same() && nvmlInit_v2() == 0) try
                {
                    Space bar, all; uint most, now, gen; if (nvmlDeviceGetHandleByIndex_v2(0, out d) == 0)
                    {
                        if (nvmlDeviceGetBAR1MemoryInfo(d, out bar) == 0 && nvmlDeviceGetMemoryInfo(d, out all) == 0) { bool on = bar.Total >= all.Total * .9; put("bar", Lang.T("Peças"), on ? "good" : "info", "Resizable BAR", on ? Lang.T("Ligado") : Lang.T("Desligado"), on ? Lang.T("O processador enxerga a memória de vídeo inteira de uma vez.") : Lang.T("Se a BIOS tiver a opção, alguns jogos ganham FPS com ela. Meça antes e depois."), null, null); }
                        if (nvmlDeviceGetMaxPcieLinkWidth(d, out most) == 0 && nvmlDeviceGetCurrPcieLinkWidth(d, out now) == 0 && nvmlDeviceGetMaxPcieLinkGeneration(d, out gen) == 0) put("pcie", Lang.T("Peças"), now < most ? "warn" : "good", Lang.T("Ligação da placa"), "PCIe " + gen + ".0 x" + now, now < most ? Lang.T("Ela aceita x") + most + Lang.T(". Pode ser economia de energia: confira de novo com um jogo aberto.") : Lang.T("Todas as pistas que ela aceita estão em uso."), null, null);
                    }
                }
                finally { if (!CardLib.Gone) nvmlShutdown(); }
            }
            catch (AccessViolationException) { CardLib.Fell(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
            if (!DriverProfile.Present) Lane.Tell(Lane.All(), VideoMemory(), put); /* the cards of the other makers */ int plan = Scheduling(); if (plan < 0) return; bool h = plan == 1; put("hags", "Windows", "info", Lang.T("Agendamento de GPU por hardware"), h ? Lang.T("Ligado") : Lang.T("Desligado"), h ? Lang.T("A geração de quadros da NVIDIA precisa dele.") : Lang.T("A geração de quadros da NVIDIA só funciona com ele ligado. Fora isso, meça antes de decidir."), Lang.T("Abrir no Windows"), "ms-settings:display-advancedgraphics");
        }
        [StructLayout(LayoutKind.Sequential)] struct Adapters { public uint Count; public IntPtr List; } [StructLayout(LayoutKind.Sequential)] struct Question { public uint Adapter; public int Kind; public IntPtr Data; public uint Size; } [StructLayout(LayoutKind.Sequential)] struct Handle { public uint Adapter; }
        [DllImport("gdi32")] static extern int D3DKMTEnumAdapters2(ref Adapters a); [DllImport("gdi32")] static extern int D3DKMTQueryAdapterInfo(ref Question q); [DllImport("gdi32")] static extern int D3DKMTCloseAdapter(ref Handle h);
        /// 1 on, 0 off, -1 not supported or unknown. Asked to Windows itself: the registry only has a value after someone touches the switch.
        static int Scheduling()
        {
            IntPtr list = Marshal.AllocHGlobal(16 * 20), data = Marshal.AllocHGlobal(4); try { Adapters a = new Adapters(); a.Count = 16; a.List = list; if (D3DKMTEnumAdapters2(ref a) != 0) return -1; int best = -1; for (int i = 0; i < a.Count; i++) { Handle h = new Handle(); h.Adapter = (uint)Marshal.ReadInt32(list, i * 20); Question q = new Question(); q.Adapter = h.Adapter; q.Kind = 70; q.Data = data; q.Size = 4; Marshal.WriteInt32(data, 0); if (D3DKMTQueryAdapterInfo(ref q) == 0) { int v = Marshal.ReadInt32(data); if ((v & 1) != 0) best = Math.Max(best, (v & 2) != 0 ? 1 : 0); } D3DKMTCloseAdapter(ref h); } return best; } catch (EntryPointNotFoundException) { return -1; } finally { Marshal.FreeHGlobal(list); Marshal.FreeHGlobal(data); }
        }
        static void Disks(IEnumerable<string> games, Action<string, string, string, string, string, string, string, string> put)
        {
            Dictionary<string, int> of = new Dictionary<string, int>(); string system = Path.GetPathRoot(Environment.SystemDirectory); of[system] = 0; foreach (string g in games) if (g != null && g.Length > 2 && g[1] == ':') { string r = g.Substring(0, 3).ToUpperInvariant(); int n; of.TryGetValue(r, out n); of[r] = n + 1; }
            Dictionary<string, double> number = new Dictionary<string, double>(); const string space = @"root\Microsoft\Windows\Storage"; foreach (ManagementBaseObject p in Ask(space, "SELECT DriveLetter, DiskNumber FROM MSFT_Partition")) { char c = p["DriveLetter"] is char ? (char)p["DriveLetter"] : '\0'; if (c != '\0') number[c + @":\"] = Num(p["DiskNumber"]); } List<ManagementBaseObject> parts = Ask(space, "SELECT DeviceId, MediaType, BusType, HealthStatus FROM MSFT_PhysicalDisk");
            foreach (KeyValuePair<string, int> x in of)
            {
                DriveInfo d = new DriveInfo(x.Key); if (!d.IsReady) continue; double free = d.AvailableFreeSpace / 1073741824.0, size = d.TotalSize / 1073741824.0, disk; ManagementBaseObject hard = number.TryGetValue(x.Key, out disk) ? parts.Find(delegate(ManagementBaseObject p) { return (p["DeviceId"] as string) == disk.ToString("0"); }) : null; double kind = hard == null ? -1 : Num(hard["MediaType"]), bus = hard == null ? -1 : Num(hard["BusType"]), health = hard == null ? -1 : Num(hard["HealthStatus"]);
                string type = kind == 3 ? Lang.T("HD") : bus == 17 ? "SSD NVMe" : kind == 4 ? "SSD" : Lang.T("Disco"), name = Lang.T("Disco ") + x.Key[0] + (x.Value == 0 ? "" : x.Value == 1 ? Lang.T(" com 1 jogo") : Lang.T(" com ") + x.Value + Lang.T(" jogos")); bool tight = free < size * .08 || x.Key == system && free < 20;
                put("disk" + x.Key[0], Lang.T("Peças"), health > 0 ? "bad" : tight || kind == 3 && x.Value > 0 ? "warn" : "good", name, free.ToString("0", Br) + Lang.T(" GB livres"), health > 0 ? Lang.T("O próprio disco avisa que está com problema. Copie o que for importante.") : tight ? type + Lang.T(" de ") + size.ToString("0", Br) + Lang.T(" GB, quase cheio. ") + (x.Key == system ? Lang.T("O Windows usa esse espaço quando a RAM acaba.") : Lang.T("SSD cheio grava mais devagar.")) : kind == 3 && x.Value > 0 ? Lang.T("É um HD. Jogos em mundo aberto carregam mais devagar nele do que em um SSD.") : type + Lang.T(" de ") + size.ToString("0", Br) + " GB" + (health == 0 ? Lang.T(", sem defeito informado.") : "."), health > 0 ? null : tight ? Lang.T("Liberar espaço") : null, "ms-settings:storagesense"); made.Fill = size > 0 ? 1 - free / size : -1; made.Size = size; made.Shape = kind == 3 ? "plate" : null;
            }
        }
        static void System_(Action<string, string, string, string, string, string, string, string> put)
        {
            object mode = Value(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled"); bool off = mode is int && (int)mode == 0; put("mode", "Windows", off ? "warn" : "good", Lang.T("Modo de Jogo do Windows"), off ? Lang.T("Desligado") : Lang.T("Ligado"), off ? Lang.T("Com ele o Windows segura atualizações enquanto você joga.") : Lang.T("O Windows segura atualizações enquanto você joga."), off ? Lang.T("Ligar") : null, "set:mode");
            object past = Value(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled"); bool rec = past is int && (int)past == 1; put("dvr", "Windows", rec ? "warn" : "good", Lang.T("Gravação em segundo plano"), rec ? Lang.T("Ligada") : Lang.T("Desligada"), rec ? Lang.T("O Windows grava o jogo o tempo todo, e isso ocupa a placa.") : Lang.T("O Windows não está gravando seus jogos sem você pedir."), rec ? Lang.T("Desligar") : null, "set:dvr");
            List<ManagementBaseObject> guard = Ask(@"root\Microsoft\Windows\DeviceGuard", "SELECT VirtualizationBasedSecurityStatus, SecurityServicesRunning FROM Win32_DeviceGuard"); if (guard.Count > 0) { bool vbs = Num(guard[0]["VirtualizationBasedSecurityStatus"]) == 2; uint[] on = guard[0]["SecurityServicesRunning"] as uint[]; bool core = on != null && Array.IndexOf(on, 2u) >= 0; put("vbs", "Windows", "info", Lang.T("Integridade da memória"), core ? Lang.T("Ligada") : vbs ? Lang.T("Só a base ligada") : Lang.T("Desligada"), core ? Lang.T("Protege contra drivers maliciosos e custa um pouco de processador. Eu deixaria ligada.") : Lang.T("É uma proteção do Windows contra drivers maliciosos. Não está custando desempenho agora."), null, null); }
            IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) == 0) { Guid g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); bool save = g == new Guid("a1841308-3541-4fab-bc81-f71556f20b4a"); string name = save ? Lang.T("Economia de energia") : g == new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c") ? Lang.T("Alto desempenho") : g == new Guid("381b4222-f694-41f0-9685-ff5bb260df2e") ? Lang.T("Equilibrado") : Lang.T("Personalizado"); put("plan", "Windows", save ? "warn" : "good", Lang.T("Plano de energia"), name, save ? Lang.T("Ele segura o clock do processador.") : Lang.T("Não segura o processador na tomada."), save ? Lang.T("Mudar no Windows") : null, "ms-settings:powersleep"); }
            string lost; int many = Starts.All(out lost).FindAll(delegate(Start s) { return s.On; }).Count; put("start", "Windows", "info", Lang.T("Programas que abrem com o Windows"), lost == null ? many.ToString() : many == 0 ? Lang.T("Sem leitura") : Lang.T("Pelo menos ") + many, (lost == null ? "" : lost + " ") + Lang.T("Cada um ocupa um pouco de RAM desde que você liga o computador."), Lang.T("Escolher quais"), "starts");
        }
        static void Battery(Action<string, string, string, string, string, string, string, string> put)
        {
            if (System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus == System.Windows.Forms.BatteryChargeStatus.NoSystemBattery || Chassis.Now.Backup) return; /* the health of a no-break is not the one of the computer */ string f = Path.Combine(Path.GetTempPath(), "boxbox-bateria-" + Process.GetCurrentProcess().Id + ".xml"); try
            {
                ProcessStartInfo i = new ProcessStartInfo("powercfg.exe", "/batteryreport /duration 1 /xml /output \"" + f + "\""); i.CreateNoWindow = true; i.UseShellExecute = false; using (Process p = Process.Start(i)) if (!p.WaitForExit(15000)) return; if (!File.Exists(f)) return; XmlDocument x = new XmlDocument(); x.XmlResolver = null; x.Load(f); double made = 0, full = 0; int cycles = 0;
                foreach (XmlNode b in x.GetElementsByTagName("Battery")) foreach (XmlNode n in b.ChildNodes) { double v; if (!double.TryParse(n.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue; if (n.Name == "DesignCapacity") made += v; if (n.Name == "FullChargeCapacity") full += v; if (n.Name == "CycleCount") cycles = Math.Max(cycles, (int)v); } if (made <= 0 || full <= 0) return;
                double left = Math.Min(1, full / made); put("battery", Lang.T("Peças"), left < .6 ? "warn" : "good", Lang.T("Saúde da bateria"), left.ToString("0%", Br), Lang.T("Hoje cabem ") + (full / 1000).ToString("0", Br) + Lang.T(" dos ") + (made / 1000).ToString("0", Br) + Lang.T(" Wh de fábrica") + (cycles > 0 ? Lang.T(", depois de ") + cycles + Lang.T(" ciclos.") : "."), null, null); Checkup.made.Fill = left;
            }
            catch (System.ComponentModel.Win32Exception) { } finally { try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        // ---- who is taking memory and processor right now
        internal static readonly List<string> Never = new List<string> { "idle", "system", "registry", "memory compression", "secure system", "dwm", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "smss", "explorer", "boxbox", "fontdrvhost", "audiodg", "sihost", "ctfmon", "searchhost", "startmenuexperiencehost", "shellexperiencehost", "runtimebroker", "textinputhost", "taskmgr", "msmpeng", "avp", "avpui" };
        /// The programs that weigh the most, the game left out. Waits one second between two readings.
        public static List<Eater> Heavy(string game)
        {
            Dictionary<int, double> before = new Dictionary<int, double>(); Stopwatch t = Stopwatch.StartNew(); foreach (Process p in Process.GetProcesses()) using (p) try { before[p.Id] = p.TotalProcessorTime.TotalMilliseconds; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { } Thread.Sleep(1000);
            Dictionary<string, Eater> l = new Dictionary<string, Eater>(StringComparer.OrdinalIgnoreCase); string skip = Path.GetFileNameWithoutExtension(game ?? ""); double passed = t.Elapsed.TotalMilliseconds * Environment.ProcessorCount;
            foreach (Process p in Process.GetProcesses()) using (p) try { string n = p.ProcessName; if (Never.Contains(n.ToLowerInvariant()) || n.Equals(skip, StringComparison.OrdinalIgnoreCase) || p.SessionId == 0) continue; Eater e; if (!l.TryGetValue(n, out e)) { l[n] = e = new Eater(); e.Name = n; } e.Gb += p.PrivateMemorySize64 / 1073741824.0; double old; if (before.TryGetValue(p.Id, out old)) e.Cpu += Math.Max(0, p.TotalProcessorTime.TotalMilliseconds - old) / passed * 100; e.Ids.Add(p.Id); if (p.MainWindowHandle != IntPtr.Zero) e.Window = true; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
            List<Eater> all = new List<Eater>(l.Values); all.Sort(delegate(Eater a, Eater b) { return (b.Gb + b.Cpu / 4).CompareTo(a.Gb + a.Cpu / 4); }); all.RemoveAll(delegate(Eater e) { return e.Gb < .15 && e.Cpu < 1; }); if (all.Count > 6) all.RemoveRange(6, all.Count - 6); foreach (Eater e in all) e.Label = Called(e); return all;
        }
        /// The name its maker gave it, instead of the name of the file.
        internal static string Called(Eater e)
        {
            string s = null; try { using (Process p = Process.GetProcessById(e.Ids[0])) s = p.MainModule.FileVersionInfo.FileDescription; } catch (System.ComponentModel.Win32Exception) { } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FileNotFoundException) { }
            s = (s ?? "").Trim(); return s.Length > 1 && s.Length <= 34 && !s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s : char.ToUpperInvariant(e.Name[0]) + e.Name.Substring(1);
        }
        /// Asks the program to close, the same as its own X. It can still ask to save something, and it is never forced.
        public static bool Close(Eater e) { bool any = false; foreach (int id in e.Ids) try { using (Process p = Process.GetProcessById(id)) if (p.ProcessName.Equals(e.Name, StringComparison.OrdinalIgnoreCase)) any |= p.CloseMainWindow(); } catch (ArgumentException) { } catch (InvalidOperationException) { } return any; }
    }
}
