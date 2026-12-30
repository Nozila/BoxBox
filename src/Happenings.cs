using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// One thing Windows wrote down that may have to do with a fall. Never a serial number, an account or a name given by a person.
    /// ligou, desligou, dormiu, acordou, fim (the last sign of life before a fall); tomada, bateria; driver, windows; disco+, disco-, saiu (a device that left), falhou (a device Windows gave up on); whea (an error the computer fixed by itself); memoria (the memory test of Windows).
    public sealed class Happening { public string Time { get; set; } public string Kind { get; set; } public string Value { get; set; } public string Text { get; set; } public bool First { get; set; } /* already like this when the records begin */ public DateTime When { get { return Store.Time(Time); } } }

    /// What any account can read in the records of Windows, kept in our own file because Windows throws the old ones away.
    public static class Happenings
    {
        public const string Name = "registros.json"; const int Most = 6000;
        public sealed class Shelf_ { public string Read { get; set; } public List<Happening> All { get; set; } public Shelf_() { All = new List<Happening>(); } }
        public static Shelf_ Load(string folder) { string f = Path.Combine(folder, Name); foreach (string x in new string[] { f, f + Store.Copy }) try { if (File.Exists(x)) { Shelf_ s = new JavaScriptSerializer { MaxJsonLength = 1 << 25 }.Deserialize<Shelf_>(Store.Text(x)); if (s != null && s.All != null) { s.All.RemoveAll(delegate(Happening h) { return h == null || h.Kind == null || h.When == DateTime.MinValue; }); return s; } } } catch (Exception) { } /* months that Windows has already thrown away: when the file is broken, the one before it is still good */ return new Shelf_(); }
        static readonly string[] Classes = { "4d36e968|Vídeo", "4d36e972|Rede", "e0cbf06c|Bluetooth", "4d36e96c|Som", "4d36e97b|Armazenamento", "4d36e96a|Armazenamento", "4d36e967|Disco", "36fc9e60|USB", "88bae032|USB", "4d36e97d|Processador e placa-mãe", "62f9c741|Processador e placa-mãe", "50127dc3|Processador", "745a17a0|Teclado e mouse", "4d36e96b|Teclado e mouse", "4d36e96f|Teclado e mouse", "ca3e7ab9|Câmera", "4d36e96e|Monitor", "4d36e979|Impressora", "5c4c3332|Serviço do sistema" };
        internal static string Class(string guid) { foreach (string c in Classes) if ((guid ?? "").StartsWith(c.Substring(0, 8), StringComparison.OrdinalIgnoreCase)) return c.Substring(9); return "Outro"; }
        static string Part(string value, int i) { string[] p = (value ?? "").Split('|'); return i < p.Length ? p[i] : ""; }
        /// The kind of a driver ("Rede") and its file, which stays the same from one version to the next.
        internal static string Group(Happening h) { return Part(h.Value, 0); } internal static string Same(Happening h) { return Part(h.Value, 0) + "|" + Part(h.Value, 1); }
        internal static string Label(Happening h) { return h.Kind == "driver" ? (Group(h) == "Outro" ? Lang.T("Driver") : Lang.T("Driver de ") + Low(Group(h))) + " (" + (h.Text + " " + Part(h.Value, 2)).Trim() + ")" : h.Kind == "windows" ? Lang.T("Atualização do Windows ") + h.Value : h.Text ?? h.Value; }
        /// The name of a kind of driver in the middle of a sentence.
        internal static string Low(string group) { string s = Lang.T(group); return s == s.ToUpperInvariant() ? s : group == "Outro" ? Lang.T("outro aparelho") : s.ToLower(Lang.Culture); }
        /// "USB\VID_054C&PID_0CE6\serial" is 054C:0CE6. What comes after is the serial number, and it is left behind here.
        internal static string Code(string id) { Match m = Regex.Match(id ?? "", @"^USB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})(?=\\|$)", RegexOptions.IgnoreCase); return m.Success && m.Groups[1].Value != "0000" ? (m.Groups[1].Value + ":" + m.Groups[2].Value).ToUpperInvariant() : null; }
        static readonly int[] Fixed = { 2, 17, 19, 21, 23, 25, 27, 28, 41, 43, 45, 47, 49 };
        const string Routine = @"KB(?:2267602|4052623|890830|5007651)\b"; // the antivirus renews its list many times a day

        /// Turns raw records into happenings. known: what was already kept; begin: how far back these records go.
        internal static List<Happening> Parse(List<Failures.Raw> raw, List<Happening> known, DateTime begin)
        {
            List<Happening> l = new List<Happening>(); raw.Sort(delegate(Failures.Raw a, Failures.Raw b) { return a.Time.CompareTo(b.Time); }); Dictionary<string, string> version = new Dictionary<string, string>(); foreach (Happening h in known) if (h.Kind == "driver") version[Same(h)] = h.Value; bool any = known.Count > 0; Dictionary<string, bool> disks = new Dictionary<string, bool>(); foreach (Happening h in known) if (h.Kind == "disco+" || h.Kind == "disco-") disks[h.Value] = h.Kind == "disco+";
            Action<Failures.Raw, string, string, string> put = delegate(Failures.Raw r, string kind, string value, string text) { l.Add(new Happening { Time = Store.Stamp(r.Time), Kind = kind, Value = value, Text = text }); };
            foreach (Failures.Raw r in raw) switch (r.From)
            {
                case "Microsoft-Windows-Kernel-General": if (r.Id == 12) { disks.Clear(); put(r, "ligou", "", null); } else if (r.Id == 13) put(r, "desligou", "", null); break;
                case "Microsoft-Windows-Kernel-Boot": if (r.Id == 27 && r.At(0) == "1") put(r, "ligou", "rapido", null); else if (r.Id == 27 && r.At(0) == "2") put(r, "acordou", "", null); break;
                case "Microsoft-Windows-Kernel-Power": if (r.Id == 42 || r.Id == 506) put(r, "dormiu", "", null); else if (r.Id == 107 || r.Id == 507) put(r, "acordou", "", null); else if (r.Id == 105) put(r, r.At(0) == "True" ? "tomada" : "bateria", "", null); break;
                case "Microsoft-Windows-Power-Troubleshooter": if (r.Id == 1) put(r, "acordou", "", null); break;
                case "vida": put(r, "fim", "", null); break;
                case "Microsoft-Windows-WindowsUpdateClient": { Match m = Regex.Match(r.At(0), @"KB\d{6,8}"); if (r.Id == 19 && m.Success && !Regex.IsMatch(r.At(0), Routine)) put(r, "windows", m.Value, r.At(0)); break; }
                case "Microsoft-Windows-WHEA-Logger": if (Array.IndexOf(Fixed, r.Id) >= 0) put(r, "whea", r.Id.ToString(), null); break;
                case "Microsoft-Windows-MemoryDiagnostics-Results": if (r.Id == 1101 || r.Id == 1201) put(r, "memoria", "ok", null); else if (r.Id == 1102 || r.Id == 1202) put(r, "memoria", "erro", null); break;
                case "Microsoft-Windows-Partition":
                {
                    string code = r.At(13) == "7" ? Code(r.At(19)) : null; bool here; if (code == null) break; disks.TryGetValue(code, out here); bool now = r.At(12) != "0" && r.At(12) != ""; if (now == here) break; /* a card reader with nothing inside says zero all the time */ disks[code] = now; put(r, now ? "disco+" : "disco-", code, r.At(15).Trim()); break;
                }
                case "Microsoft-Windows-Kernel-PnP":
                    if (r.Id == 1010 || r.Id == 1011) { string code = Code(r.At(0)); if (code != null) put(r, r.Id == 1010 ? "saiu" : "falhou", code, null); else if (r.Id == 1010 && r.At(0).StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) put(r, "saiu", "PCI", Regex.Match(r.At(0), @"VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}", RegexOptions.IgnoreCase).Value); }
                    else if (r.Id == 400 && r.At(5) != "" && r.At(5) != "Microsoft" && r.At(4) != "")
                    {
                        string inf = Regex.Replace(r.At(14) == "" ? r.At(1) : r.At(14), @"\.inf.*$", "", RegexOptions.IgnoreCase).ToLowerInvariant(), key = Class(r.At(2)) + "|" + inf, value = key + "|" + r.At(4), was; if (version.TryGetValue(key, out was) && was == value) break; bool first = was == null && !any && (r.Time - begin).TotalDays < 2; version[key] = value; l.Add(new Happening { Time = Store.Stamp(r.Time), Kind = "driver", Value = value, Text = r.At(5), First = first });
                    }
                    break;
            }
            return l;
        }
        /// Every record since then. Only reads, and never asks for permission.
        static List<Failures.Raw> Ask(DateTime since)
        {
            List<Failures.Raw> l = new List<Failures.Raw>(); string recent = "TimeCreated[timediff(@SystemTime) <= " + (long)Math.Max(1000, (DateTime.Now - since).TotalMilliseconds) + "]"; Func<string, string, string> of = delegate(string who, string ids) { return "(Provider[@Name='Microsoft-Windows-" + who + "'] and (EventID=" + ids.Replace(",", " or EventID=") + "))"; };
            Failures.Take(l, "System", "*[System[" + recent + " and (" + of("Kernel-General", "12,13") + " or " + of("Kernel-Boot", "27") + " or " + of("Power-Troubleshooter", "1") + " or " + of("Kernel-Power", "42,107,105") + ")]]", 4000);
            Failures.Take(l, "System", "*[System[" + recent + " and " + of("Kernel-Power", "506,507") + "]]", 6000); Failures.Take(l, "System", "*[System[" + recent + " and (" + of("WindowsUpdateClient", "19") + " or " + of("MemoryDiagnostics-Results", "1101,1102,1201,1202") + ")]]", 1500);
            Failures.Take(l, "System", "*[System[" + recent + " and Provider[@Name='Microsoft-Windows-WHEA-Logger'] and Level=3]]", 1000); Failures.Take(l, "Microsoft-Windows-Partition/Diagnostic", "*[System[" + recent + " and EventID=1006]]", 1500);
            Failures.Take(l, "Microsoft-Windows-Kernel-PnP/Configuration", "*[System[" + recent + " and EventID=400]]", 3000); Failures.Take(l, "Microsoft-Windows-Kernel-PnP/Device Management", "*[System[" + recent + " and (EventID=1010 or EventID=1011)]]", 4000);
            foreach (Failures.Raw r in Cut(l)) { List<Failures.Raw> before = new List<Failures.Raw>(); Failures.Take(before, "System", "*[System[TimeCreated[@SystemTime<'" + r.Time.AddSeconds(-5).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture) + "']]]", 1); if (before.Count == 1) l.Add(new Failures.Raw { From = "vida", Time = before[0].Time }); } return l;
        }
        /// The times it was turned on without having been turned off or put to sleep before: something stopped it.
        internal static List<Failures.Raw> Cut(List<Failures.Raw> all)
        {
            List<Failures.Raw> l = new List<Failures.Raw>(all), cut = new List<Failures.Raw>(); l.Sort(delegate(Failures.Raw a, Failures.Raw b) { return a.Time.CompareTo(b.Time); }); bool on = false; foreach (Failures.Raw r in l) { if (r.From == "Microsoft-Windows-Kernel-General" && r.Id == 12) { if (on) cut.Add(r); on = true; } else if (r.From == "Microsoft-Windows-Kernel-General" && r.Id == 13) on = false; } return cut;
        }
        static readonly object writing = new object();
        public static void Update(string folder, DateTime now)
        {
            Crash.Update(folder, now); lock (writing)
            {
                Shelf_ s = Load(folder); DateTime since = now.AddDays(-60), read = Store.Time(s.Read); /* starts again at the last time it was turned on, because a fall is only seen from the next start */ if (read > since && read <= now) { since = read; for (int i = s.All.Count - 1; i >= 0; i--) if (s.All[i].Kind == "ligou" && s.All[i].Value == "") { since = s.All[i].When < read ? s.All[i].When.AddSeconds(-30) : read; break; } if (since < now.AddDays(-60)) since = now.AddDays(-60); }
                List<Failures.Raw> raw = Ask(since); DateTime begin = now; foreach (Failures.Raw r in raw) if (r.Time < begin) begin = r.Time; s.All = Join(s.All, Parse(raw, s.All.FindAll(delegate(Happening h) { return h.When < since; }), begin), now); s.Read = Store.Stamp(now); Store.Write(Path.Combine(folder, Name), new JavaScriptSerializer { MaxJsonLength = 1 << 25 }.Serialize(s), true);
            }
        }
        /// Without repeating what was already there. The file keeps four months.
        internal static List<Happening> Join(List<Happening> old, List<Happening> fresh, DateTime now)
        {
            HashSet<string> seen = new HashSet<string>(); List<Happening> l = new List<Happening>(); foreach (List<Happening> part in new List<Happening>[] { old, fresh }) foreach (Happening h in part) if ((now - h.When).TotalDays < 120 && seen.Add(h.Time + h.Kind + h.Value)) l.Add(h); List<int> order = new List<int>(); for (int i = 0; i < l.Count; i++) order.Add(i); order.Sort(delegate(int a, int b) { int c = l[a].When.CompareTo(l[b].When); return c != 0 ? c : a.CompareTo(b); }); List<Happening> r = order.ConvertAll(delegate(int i) { return l[i]; }); if (r.Count > Most) r.RemoveRange(0, r.Count - Most); return r;
        }
    }

    /// The USB devices connected right now, by maker and model. Windows keeps no record of the ones that were just sitting there, so the trail does.
    static class Ports
    {
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int size, string filter, int flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, int size, int flags);
        const int Usb = 1, Here = 0x100;
        /// Code and generic name.
        public static Dictionary<string, string> Now()
        {
            Dictionary<string, string> l = new Dictionary<string, string>(); int n; if (CM_Get_Device_ID_List_SizeW(out n, "USB", Usb | Here) != 0 || n < 2 || n > 1 << 20) return l; char[] b = new char[n]; if (CM_Get_Device_ID_ListW("USB", b, n, Usb | Here) != 0) return l; return Of(new string(b), Called);
        }
        static string raw; static Dictionary<string, string> last;
        /// The names are in the registry, one place for each device. While the list is the same, they are too.
        internal static Dictionary<string, string> Of(string list, Func<string, string> called)
        {
            lock (told) if (list == raw) return last; Dictionary<string, string> l = new Dictionary<string, string>(); foreach (string id in list.Split('\0')) { string c = Happenings.Code(id); if (c == null || l.ContainsKey(c)) continue; string name = called(id); if (name != null) name = name.Substring(name.LastIndexOf(';') + 1); l[c] = name ?? "USB"; } lock (told) { raw = list; last = l; } return l;
        }
        static string Called(string id) { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + id)) return k == null ? null : k.GetValue("DeviceDesc") as string; } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } catch (IOException) { } return null; }
        static readonly HashSet<string> told = new HashSet<string>();
        /// Writes what came and what went. The first look after the trail begins writes everything.
        internal static void Tell(Dictionary<string, string> now, Action<string, string> set) { lock (told) { foreach (KeyValuePair<string, string> x in now) { told.Add(x.Key); set("usb:" + x.Key, x.Value); } foreach (string x in new List<string>(told)) if (!now.ContainsKey(x)) { told.Remove(x); set("usb:" + x, ""); } } }
    }

    /// A stretch of time.
    public struct Slot { public DateTime From, To; public Slot(DateTime a, DateTime b) { From = a; To = b; } public double Hours { get { return To > From ? (To - From).TotalHours : 0; } } }
    /// Sums with stretches of time. Every list that comes out is in order and without overlaps.
    static class Slots
    {
        public static List<Slot> Join(List<Slot> l) { List<Slot> s = l.FindAll(delegate(Slot x) { return x.To > x.From; }), r = new List<Slot>(); s.Sort(delegate(Slot a, Slot b) { return a.From.CompareTo(b.From); }); foreach (Slot x in s) if (r.Count > 0 && x.From <= r[r.Count - 1].To) { if (x.To > r[r.Count - 1].To) r[r.Count - 1] = new Slot(r[r.Count - 1].From, x.To); } else r.Add(x); return r; }
        /// What is in both.
        public static List<Slot> Meet(List<Slot> a, List<Slot> b) { a = Join(a); b = Join(b); List<Slot> r = new List<Slot>(); for (int i = 0, j = 0; i < a.Count && j < b.Count; ) { DateTime from = a[i].From > b[j].From ? a[i].From : b[j].From, to = a[i].To < b[j].To ? a[i].To : b[j].To; if (to > from) r.Add(new Slot(from, to)); if (a[i].To < b[j].To) i++; else j++; } return r; }
        /// What is in the first and not in the second.
        public static List<Slot> Less(List<Slot> a, List<Slot> b) { List<Slot> r = new List<Slot>(), cut = Join(b); foreach (Slot x in Join(a)) { DateTime at = x.From; foreach (Slot c in cut) { if (c.To <= at) continue; if (c.From >= x.To) break; if (c.From > at) r.Add(new Slot(at, c.From)); at = c.To; } if (at < x.To) r.Add(new Slot(at, x.To)); } return r; }
        public static double Hours(List<Slot> l) { double t = 0; foreach (Slot s in Join(l)) t += s.Hours; return t; }
        /// Whether it was on at that moment, or had just been switched off.
        public static bool Has(List<Slot> l, DateTime t, double seconds) { foreach (Slot s in l) if (s.From <= t && s.To.AddSeconds(seconds) >= t) return true; return false; }
        public static List<Slot> Since(List<Slot> l, DateTime from, DateTime to) { return Meet(l, new List<Slot> { new Slot(from, to) }); }
        /// Hours inside a list between two moments.
        public static double Between(List<Slot> l, DateTime from, DateTime to) { return Hours(Since(l, from, to)); }
        /// A while after each moment.
        public static List<Slot> After(List<DateTime> l, double minutes) { return Join(l.ConvertAll(delegate(DateTime t) { return new Slot(t, t.AddMinutes(minutes)); })); }
    }

    /// When this computer was on and awake, taken from Windows itself: it also covers the days before Box Box and the hours it was closed.
    sealed class Awake
    {
        public sealed class Stretch { public DateTime From, To, Boot; public bool Cut, Woke; }
        public readonly List<Stretch> All = new List<Stretch>(); public List<Slot> On = new List<Slot>();
        public static Awake Of(List<Happening> l, DateTime read)
        {
            Awake a = new Awake(); Stretch now = null; DateTime end = DateTime.MinValue, boot = DateTime.MinValue; Action<DateTime, bool> close = delegate(DateTime t, bool cut) { now.To = t > now.From ? t : now.From; now.Cut = cut; a.All.Add(now); now = null; };
            foreach (Happening h in l)
            {
                DateTime t = h.When; if (t > read) break; if (h.Kind == "fim") { if (now != null && t >= now.From) end = t; continue; }
                if (h.Kind == "ligou") { if (now != null) { if (t - now.From < TimeSpan.FromMinutes(1) && end == DateTime.MinValue) continue; /* the same start, told twice */ if (end != DateTime.MinValue) close(end, true); else now = null; /* nobody knows when it ended, so those hours do not count */ } boot = t; now = new Stretch { From = t, Boot = t }; end = DateTime.MinValue; }
                else if (h.Kind == "desligou" || h.Kind == "dormiu") { if (now != null) close(t, false); end = DateTime.MinValue; } else if (h.Kind == "acordou" && now == null) { now = new Stretch { From = t, Boot = boot == DateTime.MinValue ? t : boot, Woke = true }; end = DateTime.MinValue; }
            }
            if (now != null) close(read, false); a.On = Slots.Join(a.All.ConvertAll(delegate(Stretch s) { return new Slot(s.From, s.To); })); return a;
        }
        public DateTime First { get { return On.Count == 0 ? DateTime.MaxValue : On[0].From; } } public DateTime Last { get { return On.Count == 0 ? DateTime.MinValue : On[On.Count - 1].To; } }
        /// Windows only writes a blue screen down after it starts again. The moment that counts is the end of the time before. MinValue: not covered.
        public DateTime Fell(Failure f)
        {
            DateTime t = f.When; if (f.Kind != "blue" && f.Kind != "black") return t >= First && t <= Last ? t : DateTime.MinValue; int i = All.FindLastIndex(delegate(Stretch s) { return s.To <= t; }); if (i < 0) return DateTime.MinValue; if (!All[i].Cut && i > 0 && (t - All[i].To).TotalMinutes < 10) i--; return All[i].Cut && (i + 1 >= All.Count || Math.Abs((All[i + 1].From - t).TotalMinutes) < 15 || All[i + 1].From > t) ? All[i].To : DateTime.MinValue;
        }
    }
}
