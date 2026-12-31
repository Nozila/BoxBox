using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// The first lines of a crash dump: which program and which error. Some games catch their own crashes and Windows
    /// never hears of them, so this file is the only trace. Nothing else in it is read.
    static class Dump
    {
        public static bool Read(string file, out string exe, out string code)
        {
            exe = code = null; try
            {
                using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (BinaryReader r = new BinaryReader(f))
                {
                    if (r.ReadUInt32() != 0x504D444D) return false; r.ReadUInt32(); uint n = r.ReadUInt32(), at = r.ReadUInt32(); if (n > 200) return false;
                    for (int i = 0; i < n; i++)
                    {
                        f.Position = at + i * 12; uint kind = r.ReadUInt32(); r.ReadUInt32(); uint where = r.ReadUInt32();
                        if (kind == 6) { f.Position = where + 8; code = r.ReadUInt32().ToString("x8"); }
                        else if (kind == 4) { f.Position = where; if (r.ReadUInt32() == 0) continue; f.Position = where + 4 + 20; f.Position = r.ReadUInt32(); int size = r.ReadInt32(); if (size > 0 && size < 2000) exe = Encoding.Unicode.GetString(r.ReadBytes(size)); }
                    }
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return exe != null && code != null;
        }
        public static List<string> Files(DateTime since)
        {
            List<string> dirs = new List<string>(), l = new List<string>(); dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps"));
            try { foreach (string d in Directory.GetDirectories(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))) dirs.Add(Path.Combine(d, "CrashDumps")); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (string d in dirs) try { if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.*dmp")) if (File.GetLastWriteTime(f) >= since) l.Add(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
    }

    /// One day with the graphics chip working hard.
    public sealed class Day { public double Seconds { get; set; } public double Warm { get; set; } public double Hot { get; set; } public int Top { get; set; } public double Heat { get; set; } public double Clock { get; set; } } // Heat and Clock: °C and MHz times seconds

    /// Hours of play per day. What came before Box Box is taken from the logs ThrottleStop wrote every second.
    public sealed class Usage
    {
        /// °C where the maker's own margin reaches 0 and where the chip foresees shutting down. Each chip says its own; these two only stand in until it does.
        public static int Limit { get { return limit; } } public static int Danger { get { return danger; } } static int limit = 82, danger = 87; static bool told; public int LimitAt { get; set; } public int DangerAt { get; set; } public int ClockAt { get; set; } // the highest clock of the graphics chip
        internal static bool Fits(int a, int b) { return a >= 60 && a <= 105 && b > a && b <= 120; }
        /// Said by the chip itself, now (live) or the last time it was asked.
        internal static void Learn(int a, int b, bool live) { if (!Fits(a, b) || told && !live) return; limit = a; danger = b; told |= live; }
        public Dictionary<string, Day> Days { get; set; } public Dictionary<string, long> Seen { get; set; } public int Format { get; set; } const int Current = 2;
        public Usage() { Days = new Dictionary<string, Day>(); Seen = new Dictionary<string, long>(); }
        public static Usage Load(string file) { try { if (File.Exists(file)) { Usage u = Store.Js().Deserialize<Usage>(Store.Text(file)); if (u != null && u.Days != null && u.Seen != null) { if (u.Format < Current) { u.Seen.Clear(); u.Format = Current; } Learn(u.LimitAt, u.DangerAt, false); GpuLimits.Learn(u.ClockAt, false); return u; } } } catch (Exception) { } Usage n = new Usage(); n.Format = Current; return n; }
        public static List<string> Folders()
        {
            List<string> l = new List<string>(); string running = ThrottleStop.Running(); if (!string.IsNullOrEmpty(running)) l.Add(Path.GetDirectoryName(running)); l.Add(Path.GetDirectoryName(ThrottleStop.Prepared));
            try { l.AddRange(Directory.GetDirectories(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ThrottleStop*")); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            List<string> logs = new List<string>(); foreach (string d in l) { string p = Path.Combine(d, "Logs"); if (Directory.Exists(p) && !logs.Exists(delegate(string x) { return string.Equals(x, p, StringComparison.OrdinalIgnoreCase); })) logs.Add(p); } return logs;
        }
        public struct Reading { public DateTime Time; public double Load; public int Cpu, Mhz, Temp; }
        static bool Row(string line, out Reading r)
        {
            r = new Reading(); if (line.Length < 60 || line[0] != '2') return false; string[] p = line.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return p.Length > 9 && DateTime.TryParseExact(p[0] + " " + p[1], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out r.Time)
                && double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out r.Load) && int.TryParse(p[6], out r.Cpu) && int.TryParse(p[7], out r.Mhz) && int.TryParse(p[8], out r.Temp);
        }
        static IEnumerable<string> Lines(string file) { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (StreamReader r = new StreamReader(f)) for (string s; (s = r.ReadLine()) != null; ) yield return s; }
        /// Reads only the logs that grew since the last time.
        public static Usage Update(string file, List<string> logs)
        {
            Usage u = Load(file); bool changed = !File.Exists(file); if (GpuLimits.Told && u.ClockAt != GpuLimits.MaxCap) { u.ClockAt = GpuLimits.MaxCap; changed = true; } if (told && (u.LimitAt != limit || u.DangerAt != danger)) { u.LimitAt = limit; u.DangerAt = danger; changed = true; } foreach (string dir in logs) foreach (string f in Directory.GetFiles(dir, "????-??-??.txt")) try
            {
                long size = new FileInfo(f).Length, old; if (u.Seen.TryGetValue(f, out old) && old == size) continue; Day d = new Day(); DateTime last = DateTime.MinValue; Reading r;
                foreach (string line in Lines(f)) { if (!Row(line, out r)) continue; double step = last == DateTime.MinValue ? 1 : Math.Min(3, Math.Max(0, (r.Time - last).TotalSeconds)); last = r.Time; if (r.Mhz < 1000 || r.Temp < 60 || r.Load < 12) continue; d.Seconds += step; d.Heat += r.Temp * step; d.Clock += r.Mhz * step; if (r.Temp >= Limit) d.Warm += step; if (r.Temp >= Danger) d.Hot += step; d.Top = Math.Max(d.Top, r.Temp); }
                string key = Path.GetFileNameWithoutExtension(f); Day was; if (!u.Days.TryGetValue(key, out was) || was == null || d.Seconds >= was.Seconds) u.Days[key] = d; u.Seen[f] = size; changed = true;
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (changed) Store.Write(file, Store.Js().Serialize(u)); return u;
        }
        /// The last reading before a moment, at most three minutes old: ThrottleStop writes to the disk once a minute.
        public static bool Near(List<string> logs, DateTime when, out Reading found)
        {
            found = new Reading(); foreach (string dir in logs) try { string f = Path.Combine(dir, when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".txt"); if (!File.Exists(f)) continue; Reading r; foreach (string line in Lines(f)) if (Row(line, out r)) { if (r.Time > when) break; if (r.Mhz > 0) found = r; } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return found.Time != DateTime.MinValue && (when - found.Time).TotalMinutes <= 3;
        }
        /// Adds the matches BoxBox recorded. The same hour may be in both places, so the larger number counts.
        public Dictionary<string, Day> With(List<Session> sessions)
        {
            Dictionary<string, Day> own = new Dictionary<string, Day>(), all = new Dictionary<string, Day>(Days); foreach (Session s in sessions) { DateTime t = Store.Time(s.When); if (t == DateTime.MinValue) continue; string k = t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); Day d; if (!own.TryGetValue(k, out d)) own[k] = d = new Day(); d.Seconds += s.Seconds; d.Warm += s.Warm; d.Hot += s.Hot; if (s.GpuTemp > 0 && s.GpuMhz > 0) { d.Heat += s.GpuTemp * s.Seconds; d.Clock += s.GpuMhz * s.Seconds; } }
            foreach (KeyValuePair<string, Day> o in own) { Day d; if (!all.TryGetValue(o.Key, out d) || d == null || o.Value.Seconds > d.Seconds) all[o.Key] = o.Value; } return all;
        }
    }

    /// Something that may make the falls start or stop.
    public sealed class Change { public string Time { get; set; } public string Kind { get; set; } public string Value { get; set; } public string Text { get; set; } public bool First { get; set; } /* it was already like this when the program arrived: not a change */ public DateTime When { get { return Store.Time(Time); } } }

    public static class Changes
    {
        public static List<Change> Load(string file) { try { if (File.Exists(file)) return Store.Js().Deserialize<List<Change>>(Store.Text(file)) ?? new List<Change>(); } catch (Exception) { } return new List<Change>(); }
        /// Records a value only when it differs from the last one. usual is what needs no line the first time.
        public static bool Note(List<Change> l, string kind, string value, string usual, DateTime when, string text, bool seen = false)
        {
            if (string.IsNullOrEmpty(value)) return false; Change last = null; foreach (Change c in l) if (c.Kind == kind && (last == null || c.When >= last.When)) last = c; if (value == (last == null ? usual : last.Value)) return false;
            Change n = new Change(); n.Time = Store.Stamp(when); n.Kind = kind; n.Value = value; n.Text = text; n.First = seen && last == null; l.Add(n); return true;
        }
        static Microsoft.Win32.RegistryKey Open(string path) { using (Microsoft.Win32.RegistryKey b = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)) return b.OpenSubKey(path); }
        /// "32.0.16.2147" is what people know as 621.47.
        public static string Short(string v) { string d = (v ?? "").Replace(".", ""); return d.Length < 6 ? v : d.Substring(d.Length - 5, 3) + "." + d.Substring(d.Length - 2); }
        public static string Driver(out DateTime since)
        {
            since = DateTime.MinValue; for (int i = 0; i < 10; i++) try { using (Microsoft.Win32.RegistryKey k = Open(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\" + i.ToString("0000"))) { if (k == null) continue; if (!((k.GetValue("DriverDesc") as string) ?? "").StartsWith("NVIDIA")) continue; string inf = k.GetValue("InfPath") as string; if (inf != null) { inf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", inf); if (File.Exists(inf)) since = File.GetCreationTime(inf); } return Short(k.GetValue("DriverVersion") as string); } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } catch (IOException) { } return null;
        }
        public static string Windows(out DateTime since)
        {
            since = DateTime.MinValue; using (Microsoft.Win32.RegistryKey k = Open(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) { if (k == null) return null; object t = k.GetValue("InstallDate"); if (t is int) since = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds((uint)(int)t).ToLocalTime(); return k.GetValue("CurrentBuild") + "." + k.GetValue("UBR"); }
        }
        /// Every other graphics chip of the computer: the integrated one of a laptop, or an AMD card.
        static void Others(List<Change> l, DateTime now, ref bool any)
        {
            for (int i = 0; i < 10; i++) try { using (Microsoft.Win32.RegistryKey k = Open(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\" + i.ToString("0000"))) { if (k == null) continue; string d = k.GetValue("DriverDesc") as string ?? "", v = k.GetValue("DriverVersion") as string; if (v == null || !d.StartsWith("Intel") && !d.StartsWith("AMD") && !d.StartsWith("Radeon")) continue; string inf = k.GetValue("InfPath") as string; DateTime at = now; bool known = false; if (inf != null) { inf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", inf); if (File.Exists(inf) && File.GetCreationTime(inf) <= now) { at = File.GetCreationTime(inf); known = true; } } string maker = d.StartsWith("Intel") ? "Intel" : "AMD"; any |= Note(l, "video-" + maker, v, null, at, Lang.T("Driver de vídeo da ") + maker + " " + v, !known); } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } catch (IOException) { }
        }
        /// The BIOS, the memory and the version of each game. The first time is only a photograph.
        internal static bool Pieces(List<Change> l, string bios, double ram, Dictionary<string, GameInfo> games, DateTime now)
        {
            bool any = Note(l, "bios", bios, null, now, "BIOS " + bios, true); if (ram > 0) { string gb = Math.Round(ram).ToString("0"); any |= Note(l, "ram", gb, null, now, gb + Lang.T(" GB de memória"), true); }
            foreach (KeyValuePair<string, GameInfo> g in games ?? new Dictionary<string, GameInfo>()) if (g.Value != null && !string.IsNullOrEmpty(g.Value.Path)) try { FileInfo f = new FileInfo(g.Value.Path); if (!f.Exists) continue; DateTime at = f.LastWriteTime <= now && (now - f.LastWriteTime).TotalDays < 3 ? f.LastWriteTime : now; any |= Note(l, "versao:" + g.Key, f.Length + "|" + f.LastWriteTimeUtc.ToString("yyyyMMddHHmm"), null, at, Lang.T("atualização de ") + (g.Value.Name ?? g.Key), true); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (NotSupportedException) { } return any;
        }
        /// What a person changes at will and has no part in a fall by itself. It only counts for the comparison of the processor.
        internal static bool Light(string kind) { return kind == "ventoinha" || kind == "modo"; }
        /// The choices that may give the processor more or less room.
        internal static bool Room(List<Change> l, Config c, DateTime now)
        {
            string[] fans = { Lang.T("Ventoinhas no automático"), Lang.T("Ventoinhas no máximo durante o jogo"), Lang.T("Ventoinhas sempre no máximo"), Lang.T("Ventoinhas pelo calor") }, modes = { Lang.T("Modo Silencioso"), Lang.T("Modo Economia"), Lang.T("Modo Desempenho"), Lang.T("Modo Entretenimento") };
            bool any = Note(l, "teto", c.Thermostat ? c.Ceiling.ToString() : "0", null, now, c.Thermostat ? Lang.T("Teto do processador em ") + c.Ceiling + " °C" : Lang.T("Teto do processador desligado"), true); if (c.FanMode >= 0 && c.FanMode < fans.Length) any |= Note(l, "ventoinha", c.FanMode.ToString(), null, now, fans[c.FanMode], true); if (c.PowerMode >= 0 && c.PowerMode < modes.Length) any |= Note(l, "modo", c.PowerMode.ToString(), null, now, modes[c.PowerMode], true); return any;
        }
        static string Bios() { using (Microsoft.Win32.RegistryKey k = Open(@"HARDWARE\DESCRIPTION\System\BIOS")) return k == null ? null : k.GetValue("BIOSVersion") as string; }
        public static void Update(string file, Config c, DateTime now)
        {
            List<Change> l = Load(file); bool first = l.Count == 0; DateTime d, w; string driver = Driver(out d), windows = Windows(out w); bool any = Note(l, "driver", driver, null, d > DateTime.MinValue && d <= now ? d : now, Lang.T("Driver da NVIDIA ") + driver);
            any |= Note(l, "motor", Motor.Nvidia ? "nvidia" : "comum", "comum", now, Motor.Nvidia ? Lang.T("Motor da NVIDIA na IA local") : Lang.T("Motor comum na IA local")); any |= Note(l, "windows", windows, null, first && w > DateTime.MinValue ? w : now, "Windows " + windows); int offset = c.GpuTune ? c.GpuOffset : 0;
            any |= Note(l, "undervolt", offset.ToString(), "0", now, offset == 0 ? Lang.T("Undervolt desligado") : Lang.T("Undervolt em +") + offset + " MHz"); any |= Note(l, "steady", c.Steady ? "1" : "0", "0", now, c.Steady ? Lang.T("Modo estabilidade ligado") : Lang.T("Modo estabilidade desligado")); Others(l, now, ref any); any |= Room(l, c, now); any |= Pieces(l, Bios(), Monitor.Ram(), Shelf.Read(Path.Combine(Path.GetDirectoryName(file), "jogos.json")), now); if (any) Store.Write(file, Store.Js().Serialize(l));
        }
    }

    public sealed class Clue { internal string Exe; /* the game that did not open, for its own page */ public string Sure, Kind, Title, Text, Go, Label; /* Go: an official page the person may open */ } // Sure: Fato, Suspeita, Sem prova, Descartado, Em aberto
    /// Play between two changes.
    public sealed class Period { public DateTime From; public string Title, Text; public double Hours; public int Falls; }

    /// Puts falls, hours, heat and changes side by side. Separates what is known from what is only likely, and says how
    /// much play would be needed to know.
    public sealed class Diagnosis
    {
        static readonly CultureInfo Br = Lang.Culture;
        public List<Clue> Clues = new List<Clue>(); public List<Period> Periods = new List<Period>(); public double Hours, Need; public int Falls, Episodes;
        internal void Say(string sure, string kind, string title, string text) { Clue c = new Clue(); c.Sure = sure; c.Kind = kind; c.Title = title; c.Text = text; Clues.Add(c); }
        static string Times(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
        static string H(double h) { return h < 1 ? Math.Round(h * 60) + " min" : h.ToString(h < 10 ? "0.#" : "0", Br) + " h"; }
        /// " em 12 de dezembro", " entre 12 e 25 de dezembro" or with both months.
        static string Span(DateTime a, DateTime b) { return a.Date == b.Date ? Lang.T(" em ", "on") + On(a) : Lang.T(" entre ") + (!Lang.En && a.Month == b.Month && a.Year == b.Year ? a.Day.ToString() : On(a)) + Lang.T(" e ") + On(b); }
        static string On(DateTime t) { return t.ToString(Lang.F("d 'de' MMMM"), Lang.Culture); }

        /// Chance of k or fewer (or k or more) out of n when each one has chance p.
        public static double AtMost(int k, int n, double p) { double sum = 0, c = 1; for (int i = 0; i <= n && i <= k; i++) { sum += c * Math.Pow(p, i) * Math.Pow(1 - p, n - i); c = c * (n - i) / (i + 1); } return Math.Min(1, sum); }
        public static double AtLeast(int k, int n, double p) { return k <= 0 ? 1 : Math.Max(0, 1 - AtMost(k - 1, n, p)); }
        /// "better", "worse" or null. Falls that come in a row count once, otherwise one bad night would prove anything.
        public static string Compare(double before, int fellBefore, double after, int fellAfter) { int n = fellBefore + fellAfter; if (n == 0 || before <= 0 || after <= 0) return null; double p = after / (before + after); return AtMost(fellAfter, n, p) <= .05 ? "better" : AtLeast(fellAfter, n, p) <= .05 ? "worse" : null; }
        /// Hours without any fall that would make "it stopped" believable.
        public static double Enough(double hours, int episodes) { return episodes <= 0 || hours <= 0 ? 0 : hours * (Math.Pow(20, 1.0 / episodes) - 1); }
        internal static List<DateTime> Starts(List<Failure> l) { List<DateTime> s = new List<DateTime>(); DateTime last = DateTime.MinValue; foreach (Failure f in l) { if (last == DateTime.MinValue || (f.When - last).TotalHours >= 2) s.Add(f.When); last = f.When; } return s; }
        /// Days are whole: the day of a change is shared by its two sides in proportion to the time of the change.
        static double Played(Dictionary<string, Day> days, DateTime from, DateTime to, Func<Day, double> what)
        {
            double t = 0; foreach (KeyValuePair<string, Day> d in days) { DateTime day; if (d.Value == null || !DateTime.TryParseExact(d.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) continue; DateTime a = day > from ? day : from, b = day.AddDays(1) < to ? day.AddDays(1) : to; if (b > a) t += what(d.Value) * (b - a).TotalDays; } return t / 3600;
        }

        /// How many failures there were with each version of the driver, in the order they were installed. Failures from before the first known version do not count.
        internal static List<KeyValuePair<string, int>> Under(List<Failure> g, List<Change> changes)
        {
            List<Change> drivers = changes.FindAll(delegate(Change c) { return c.Kind == "driver" && !string.IsNullOrEmpty(c.Value); }); drivers.Sort(delegate(Change a, Change b) { return a.When.CompareTo(b.When); }); List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>();
            foreach (Failure f in g) { DateTime at = f.When; Change on = drivers.FindLast(delegate(Change c) { return c.When <= at; }); if (on == null) continue; int i = l.FindIndex(delegate(KeyValuePair<string, int> x) { return x.Key == on.Value; }); if (i < 0) l.Add(new KeyValuePair<string, int>(on.Value, 1)); else l[i] = new KeyValuePair<string, int>(on.Value, l[i].Value + 1); } return l;
        }
        public static Diagnosis Make(List<Failure> failures, Dictionary<string, Day> days, List<Change> changes, DateTime now) { return Make(failures, days, changes, now, null); }
        public static Diagnosis Make(List<Failure> failures, Dictionary<string, Day> days, List<Change> changes, DateTime now, List<Suspect> suspects)
        {
            Diagnosis r = new Diagnosis(); Func<Day, double> all = delegate(Day d) { return d.Seconds; }, warm = delegate(Day d) { return d.Warm; }, hot = delegate(Day d) { return d.Hot; }; DateTime begin = now.AddDays(-60);
            List<Failure> g = failures.FindAll(delegate(Failure f) { return f.Graphics && f.When <= now && f.When >= begin; }); g.Sort(delegate(Failure a, Failure b) { return a.When.CompareTo(b.When); }); List<DateTime> starts = Starts(g); r.Hours = Played(days, begin, now, all); r.Falls = g.Count; r.Episodes = starts.Count; r.Need = Enough(r.Hours, r.Episodes); r.Split(changes, days, starts, now, begin);
            if (g.Count > 0)
            {
                int blue = g.FindAll(delegate(Failure f) { return f.Kind == "blue"; }).Count, shifted = g.FindAll(delegate(Failure f) { return f.Offset > 0; }).Count, steady = g.FindAll(delegate(Failure f) { return f.Steady; }).Count;
                r.Say(Lang.T("Fato"), "bad", Lang.T("Quem caiu foi a placa de vídeo"), Times(g.Count, Lang.T("falha"), Lang.T("falhas")) + Span(g[0].When, g[g.Count - 1].When) + (blue > 0 ? ", " + Times(blue, Lang.T("com tela azul"), Lang.T("com tela azul")) : "") + Lang.T(". Todas vieram do caminho entre o Windows, o driver e a placa.") + (r.Episodes < g.Count ? Lang.T(" Várias foram em sequência: contando assim, são ") + Times(r.Episodes, Lang.T("momento separado"), Lang.T("momentos separados")) + "." : ""));
                if (shifted == 0) r.Say(Lang.T("Descartado"), "good", Lang.T("O undervolt do Box Box"), Lang.T("A placa estava sem nenhum ajuste em todas elas.")); else r.Say(Lang.T("Suspeita"), "bad", Lang.T("O undervolt"), Times(shifted, Lang.T("falha foi"), Lang.T("falhas foram")) + Lang.T(" com undervolt ligado, e ") + (g.Count - shifted) + Lang.T(" sem ele. Deixe desligado até entender o resto."));
                if (steady > 0) r.Say(Lang.T("Suspeita"), "bad", Lang.T("A própria placa ou a energia"), Times(steady, Lang.T("falha aconteceu"), Lang.T("falhas aconteceram")) + Lang.T(" até com o modo estabilidade. Com o clock baixo e sem ajuste, sobra menos culpa para calor e potência. Se já trocou o driver, é hora da assistência."));

                foreach (Suspect x in suspects ?? new List<Suspect>()) if (x.Likely) r.Say(x.Strong ? Lang.T("Suspeita") : Lang.T("Sem prova"), x.Strong ? "bad" : "info", x.Title, x.Text);
                List<KeyValuePair<string, int>> under = Under(g, changes); bool moved = under.Count > 1; /* a version cannot be the culprit of what happens with another one too */
                int gone = g.FindAll(delegate(Failure f) { return f.Gone; }).Count; if (gone > 0) r.Say(Lang.T("Fato"), "bad", Lang.T("A placa de vídeo some do computador"), Lang.T("Em ") + gone + Lang.T(" de ") + Times(g.Count, Lang.T("falha"), Lang.T("falhas")) + (moved ? Lang.T(" o Windows anotou que a placa deixou de existir de repente. Já aconteceu com mais de um driver, então trocar de novo não deve resolver. Falta desligar por completo, fora da tomada, e conferir a BIOS. Se já fez isso, é caso de assistência.") : Lang.T(" o Windows anotou que a placa deixou de existir de repente. Pode ser o driver, a BIOS, a energia ou a própria placa. Teste uma coisa por vez: um driver mais antigo em instalação limpa, e desligar por completo, fora da tomada. Se continuar, é caso de assistência.")));
                if (moved) r.Say(Lang.T("Fato"), "bad", Lang.T("Trocar o driver da NVIDIA não resolveu"), Lang.T("A placa caiu com versões diferentes: ") + string.Join(", ", under.ConvertAll(delegate(KeyValuePair<string, int> x) { return x.Key + " (" + Times(x.Value, Lang.T("falha"), Lang.T("falhas")) + ")"; }).ToArray()) + (WindowsPower.Portable ? Lang.T(". O que ainda pode ser: o driver da placa integrada, a BIOS, a energia ou a própria placa. Se já atualizou os dois primeiros, é hora da assistência.") : Lang.T(". O que ainda pode ser: a BIOS, a fonte de energia, os cabos dela na placa ou a própria placa. Se já conferiu os três primeiros, é hora da assistência.")));
                Change recent = null; List<string> together = new List<string>(); foreach (Change c in changes) if ((c.Kind == "driver" && !moved || c.Kind == "windows") && c.When <= g[0].When && (recent == null || c.When > recent.When)) recent = c;
                if (recent != null) { foreach (Change c in changes) if ((c.Kind == "driver" && !moved || c.Kind == "windows") && Math.Abs((c.When - recent.When).TotalHours) < 24) together.Add(c.Kind == "driver" ? Lang.T("o driver ") + c.Value : Lang.T("o Windows ") + c.Value); int wait = (int)(g[0].When.Date - recent.When.Date).TotalDays; double earlier = Played(days, begin, recent.When.AddHours(-24), all), gap = 0; for (int i = 1; i < starts.Count; i++) gap = Math.Max(gap, Played(days, starts[i - 1], starts[i], all)); gap = Math.Max(gap, Played(days, starts[starts.Count - 1], now, all));
                    if (wait <= 21) r.Say(Lang.T("Suspeita"), "warn", together.Count > 1 ? Lang.T("O driver ou o Windows") : recent.Kind == "driver" ? Lang.T("O driver da NVIDIA") : Lang.T("O Windows"), (together.Count > 1 ? char.ToUpper(together[0][0]) + together[0].Substring(1) + Lang.T(" e ") + together[1] + Lang.T(" chegaram juntos, por volta de ") + On(recent.When) + Lang.T(", então não dá para culpar um só. ") : recent.Text + Lang.T(" chegou em ") + On(recent.When) + ". ") + Lang.T("A primeira falha registrada veio ") + (wait <= 1 ? Lang.T("logo depois") : wait + Lang.T(" dias depois")) + "." + (earlier < 5 ? Lang.T(" Não há registro de antes para comparar.") : "") + (gap >= 10 ? Lang.T(" Contra essa ideia: já foram ") + H(gap) + Lang.T(" de jogo seguidas sem cair, com tudo igual.") : "")); }

                List<Failure> read = g.FindAll(delegate(Failure f) { return f.GpuTemp > 0; }); double share = r.Hours > 0 ? Played(days, begin, now, warm) / r.Hours : 0; int high = read.FindAll(delegate(Failure f) { return f.GpuTemp >= Usage.Limit; }).Count;
                if (read.Count >= 3 && share > 0) { bool points = AtLeast(high, read.Count, share) <= .05; r.Say(points ? Lang.T("Suspeita") : Lang.T("Sem prova"), points ? "bad" : "info", Lang.T("O calor"), Lang.T("Em ") + high + Lang.T(" de ") + read.Count + Lang.T(" falhas a placa estava a ") + Usage.Limit + Lang.T(" °C ou mais. No jogo em geral ela passa ") + share.ToString("0%", Br) + Lang.T(" do tempo assim. ") + (points ? Lang.T("É bem mais do que seria coincidência.") : Lang.T("A diferença ainda pode ser coincidência, então o calor não explica sozinho."))); }
            }
            DateTime cut = now.Date.AddDays(-1); double lately = Played(days, cut, now.AddDays(1), all), before = Played(days, begin, cut, all); if (lately >= 1 && before >= 5)
            {
                string work = Harder(days, begin, cut, now.AddDays(1)); double a = Played(days, cut, now.AddDays(1), warm) / lately, b = Played(days, begin, cut, warm) / before, danger = Played(days, cut, now.AddDays(1), hot); if (a >= .5 && a > b + .25) r.Say(Lang.T("Fato"), "warn", Lang.T("A placa está mais quente que o normal"), Lang.T("De ontem para cá ela passou ") + a.ToString("0%", Br) + Lang.T(" do jogo a ") + Usage.Limit + Lang.T(" °C ou mais. Antes eram ") + b.ToString("0%", Br) + "." + (danger >= .1 ? Lang.T(" Foram ") + H(danger) + Lang.T(" a ") + Usage.Danger + Lang.T(" °C ou mais, a faixa em que a NVIDIA prevê desligar.") : "") + work + Lang.T(" Pode ser o jogo, o calor do quarto, a mesa ou poeira. Levantar a traseira e limpar as saídas de ar é o primeiro teste."));
            }
            if (r.Episodes >= 2) r.Say(Lang.T("Em aberto"), "info", Lang.T("Energia, cabo ou defeito da placa"), Lang.T("Nenhum registro do Windows separa isso do driver. Se continuar caindo com outro driver e no modo estabilidade, sobra o hardware.")); return r;
        }
        /// Hotter while running slower is a cooling problem more often than a heavier game. Empty when that is not the case.
        static string Harder(Dictionary<string, Day> days, DateTime begin, DateTime cut, DateTime end)
        {
            Func<Day, bool> known = delegate(Day d) { return d.Heat > 0 && d.Clock > 0; }; Func<Day, double> time = delegate(Day d) { return known(d) ? d.Seconds : 0; }, heat = delegate(Day d) { return known(d) ? d.Heat : 0; }, clock = delegate(Day d) { return known(d) ? d.Clock : 0; };
            double h0 = Played(days, begin, cut, time), h1 = Played(days, cut, end, time); if (h0 < 5 || h1 < 1) return ""; double t0 = Played(days, begin, cut, heat) / h0, t1 = Played(days, cut, end, heat) / h1, m0 = Played(days, begin, cut, clock) / h0, m1 = Played(days, cut, end, clock) / h1;
            return t1 < t0 + 2 || m1 > m0 * .93 ? "" : Lang.T(" E ela não está trabalhando mais: a média foi de ") + t0.ToString("0", Br) + Lang.T(" para ") + t1.ToString("0", Br) + Lang.T(" °C enquanto o clock caiu de ") + (m0 / 1000).ToString("0.0", Br) + Lang.T(" para ") + (m1 / 1000).ToString("0.0", Br) + " GHz.";
        }
        void Split(List<Change> changes, Dictionary<string, Day> days, List<DateTime> starts, DateTime now, DateTime begin)
        {
            List<Change> l = changes.FindAll(delegate(Change c) { return c.When <= now && c.When >= begin && !c.First && !c.Kind.StartsWith("versao:") && !Changes.Light(c.Kind); }); l.Sort(delegate(Change a, Change b) { return a.When.CompareTo(b.When); }); for (int i = 0; i < l.Count; )
            {
                Period p = new Period(); p.From = l[i].When; List<string> t = new List<string>(); DateTime last = p.From; for (; i < l.Count && (l[i].When - p.From).TotalHours < 12; i++) { t.Add(l[i].Text); last = l[i].When; } p.From = last; p.Title = string.Join(Lang.T(" e "), t.ToArray()); Periods.Add(p);
            }
            for (int i = 0; i < Periods.Count; i++)
            {
                Period p = Periods[i]; DateTime end = i + 1 < Periods.Count ? Periods[i + 1].From : now, start = i > 0 ? Periods[i - 1].From : begin; Func<Day, double> all = delegate(Day d) { return d.Seconds; }; p.Hours = Played(days, p.From, end, all); p.Falls = starts.FindAll(delegate(DateTime s) { return s >= p.From && s < end; }).Count;
                double h = Played(days, start, p.From, all); int fell = starts.FindAll(delegate(DateTime s) { return s >= start && s < p.From; }).Count; p.Text = (i + 1 < Periods.Count ? Lang.T("Até a mudança seguinte: ") : Lang.T("Desde então: ")) + H(p.Hours) + Lang.T(" de jogo e ") + (p.Falls == 0 ? Lang.T("nenhuma queda da placa") : Times(p.Falls, Lang.T("momento de queda da placa"), Lang.T("momentos de queda da placa"))) + ".";
                if (h < 1) { p.Text += Lang.T(" Não há jogo registrado antes para comparar."); continue; } if (p.Hours < 1 && p.Falls == 0) { p.Text = Lang.T("Ainda sem jogo suficiente para comparar.") + (fell > 0 ? Lang.T(" Antes foram ") + H(h) + Lang.T(" e ") + Times(fell, Lang.T("momento de queda"), Lang.T("momentos de queda")) + "." : ""); continue; } string v = Compare(h, fell, p.Hours, p.Falls); double need = Enough(h, fell);
                p.Text += Lang.T(" Antes: ") + H(h) + Lang.T(" e ") + (fell == 0 ? Lang.T("nenhuma") : fell.ToString()) + ". " + (v == "better" ? Lang.T("Melhorou, e já não parece sorte.") : v == "worse" ? Lang.T("Piorou, e não parece azar.") : p.Falls == 0 && fell > 0 ? Lang.T("Ainda pode ser sorte: preciso de ") + H(need) + Lang.T(" sem queda para dizer que resolveu.") : Lang.T("Ainda não dá para dizer se mudou algo."));
            }
            Periods.Reverse();
        }
    }
}
