using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Cerne
{
    /// One line of a match: the averages of about five seconds.
    public sealed class Moment
    {
        public double At, Fps, Low, Worst, Stutters, CpuTemp, CpuMhz, CpuUse, CpuWatts, GpuTemp, GpuMhz, GpuUse, GpuWatts, FreeGb, Cap, Offset, CpuLimit, GpuLimit, ClockLimit, Margin = Stats.NoMargin;
        internal static readonly string[] Names = { "s", "fps", "fps1", "pior_ms", "engasgos", "cpu_c", "cpu_mhz", "cpu_uso", "cpu_w", "gpu_c", "gpu_mhz", "gpu_uso", "gpu_w", "ram_livre", "placa_ate", "undervolt", "limite_cpu", "limite_gpu", "cpu_ate", "margem" };
        double[] All() { return new double[] { At, Fps, Low, Worst, Stutters, CpuTemp, CpuMhz, CpuUse, CpuWatts, GpuTemp, GpuMhz, GpuUse, GpuWatts, FreeGb, Cap, Offset, CpuLimit, GpuLimit, ClockLimit, Margin }; }
        public string Line() { StringBuilder b = new StringBuilder(); foreach (double v in All()) { if (b.Length > 0) b.Append(';'); b.Append(Math.Round(v, 2).ToString(CultureInfo.InvariantCulture)); } return b.ToString(); }
        public Stats ToStats() { Stats s = new Stats(); s.Game = "?"; s.Fps = Fps > 0 ? Fps : -1; s.Low = Low > 0 ? Low : -1; s.CpuTemp = CpuTemp; s.CpuMhz = CpuMhz; s.CpuWatts = CpuWatts; s.GpuTemp = GpuTemp; s.GpuMhz = GpuMhz; s.GpuWatts = GpuWatts; s.GpuUse = GpuUse; s.FreeGb = FreeGb; s.Cap = (int)Cap; s.Margin = (int)Margin; if (CpuLimit < .5) s.Held = s.Cap; s.Offset = (int)Offset; s.CpuHot = CpuLimit >= .5; s.GpuSpare = CpuLimit >= .5; return s; }
        public static Moment Parse(string line)
        {
            string[] p = line.Split(';'); if (p.Length != Names.Length && p.Length != Names.Length - 1) return null; double[] v = new double[Names.Length]; v[Names.Length - 1] = Stats.NoMargin; for (int i = 0; i < p.Length; i++) if (!double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) return null;
            Moment m = new Moment(); m.At = v[0]; m.Fps = v[1]; m.Low = v[2]; m.Worst = v[3]; m.Stutters = v[4]; m.CpuTemp = v[5]; m.CpuMhz = v[6]; m.CpuUse = v[7]; m.CpuWatts = v[8]; m.GpuTemp = v[9]; m.GpuMhz = v[10]; m.GpuUse = v[11]; m.GpuWatts = v[12]; m.FreeGb = v[13]; m.Cap = v[14]; m.Offset = v[15]; m.CpuLimit = v[16]; m.GpuLimit = v[17]; m.ClockLimit = v[18]; m.Margin = v[19]; return m;
        }
    }

    /// Writes the match down while it happens. Every line reaches the disk at once, so when the notebook goes down the
    /// last seconds are still there.
    public sealed class Recorder : IDisposable
    {
        public const string Unfinished = "aberta.txt"; const int Keep = 300;
        readonly string folder; FileStream file; Moment sum; int n; double from, clock, lastStutters; readonly int[] seen = new int[13];
        public string Name { get; private set; }
        public Recorder(string dir) { folder = dir; }
        public void Begin(string key, DateTime when)
        {
            End(); try
            {
                Directory.CreateDirectory(folder); Name = when.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "_" + key + ".csv"; file = new FileStream(Path.Combine(folder, Name), FileMode.Create, FileAccess.Write, FileShare.Read); Put(string.Join(";", Moment.Names)); File.WriteAllText(Path.Combine(folder, Unfinished), Name);
            }
            catch (IOException) { file = null; } catch (UnauthorizedAccessException) { file = null; } sum = null; clock = from = lastStutters = 0;
        }
        void Put(string s) { byte[] b = Encoding.UTF8.GetBytes(s + "\r\n"); file.Write(b, 0, b.Length); file.Flush(true); }
        static void Mean(ref double to, double v, ref int k) { if (v < 0) return; k++; to += (v - to) / k; }
        public void Add(Stats s, double seconds)
        {
            clock += seconds; if (file == null) return; if (sum == null) { sum = new Moment(); from = clock; n = 0; Array.Clear(seen, 0, seen.Length); } n++;
            Mean(ref sum.Fps, s.Fps, ref seen[0]); Mean(ref sum.Low, s.Low, ref seen[1]); sum.Worst = Math.Max(sum.Worst, s.Worst); if (s.Stutters >= 0) { double d = s.Stutters - lastStutters; if (d > 0) sum.Stutters += d; lastStutters = s.Stutters; }
            Mean(ref sum.CpuTemp, s.CpuTemp, ref seen[2]); Mean(ref sum.CpuMhz, s.CpuMhz, ref seen[3]); Mean(ref sum.CpuUse, s.CpuUse, ref seen[4]); Mean(ref sum.CpuWatts, s.CpuWatts, ref seen[5]); Mean(ref sum.GpuTemp, s.GpuTemp, ref seen[6]); Mean(ref sum.GpuMhz, s.GpuMhz, ref seen[7]); Mean(ref sum.GpuUse, s.GpuUse, ref seen[8]); Mean(ref sum.GpuWatts, s.GpuWatts, ref seen[9]); Mean(ref sum.FreeGb, s.FreeGb, ref seen[10]);
            string l = s.Limit(); int a = n - 1, b = n - 1; Mean(ref sum.CpuLimit, l == "cpu" ? 1 : 0, ref a); Mean(ref sum.GpuLimit, l == "gpu" ? 1 : 0, ref b); sum.Cap = s.Cap; sum.Offset = s.Offset; sum.ClockLimit = s.ClockLimit; sum.Margin = Math.Min(sum.Margin, s.Margin);
            if (clock - from >= 4.5) { sum.At = clock; try { Put(sum.Line()); } catch (IOException) { file = null; } sum = null; }
        }
        /// The game is open but not in front: time goes by without readings.
        public void Skip(double seconds) { clock += seconds; sum = null; }
        public void End()
        {
            if (file != null) file.Dispose(); file = null; Name = null; try { File.Delete(Path.Combine(folder, Unfinished)); if (Directory.Exists(folder)) { string[] all = Directory.GetFiles(folder, "*.csv"); Array.Sort(all, StringComparer.OrdinalIgnoreCase); for (int i = 0; i < all.Length - Keep; i++) File.Delete(all[i]); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        public void Dispose() { End(); }
        /// The match that was being written when everything stopped, or null.
        public static string Lost(string dir) { try { string f = Path.Combine(dir, Unfinished); return File.Exists(f) ? File.ReadAllText(f).Trim() : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        public static List<Moment> Read(string file)
        {
            List<Moment> l = new List<Moment>(); try { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (StreamReader r = new StreamReader(f)) for (string s; (s = r.ReadLine()) != null; ) { Moment m = Moment.Parse(s); if (m != null) l.Add(m); } } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
        /// Start time and game, from the file name.
        public static bool Split(string name, out DateTime start, out string key) { key = null; start = DateTime.MinValue; string n = Path.GetFileNameWithoutExtension(name); if (n.Length < 17 || !DateTime.TryParseExact(n.Substring(0, 15), "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out start)) return false; key = n.Substring(16); return true; }
    }

    /// Something that went wrong, in words.
    public sealed class Failure
    {
        public string Time { get; set; } public string Kind { get; set; } // blue, black, driver, game, disk, hardware
        public string Title { get; set; } public string Text { get; set; } public string Code { get; set; } public string Game { get; set; } public string Name { get; set; }
        public string Before { get; set; }       // the readings right before it, when a match was being written
        public int Offset { get; set; }          // undervolt in force at that moment
        public bool Steady { get; set; }         // it fell even with the clock held low
        public int GpuTemp { get; set; }         // just before it, 0 when nobody was looking
        public string Id { get { return Kind + "|" + Time; } }
        public DateTime When { get { return Store.Time(Time); } }
        public bool Graphics { get { return Kind == "driver" || Kind == "blue" && Failures.Video(Code); } }
    }

    /// Reads what Windows wrote about crashes and turns many technical lines into one event each.
    public static class Failures
    {
        public sealed class Raw { public DateTime Time; public string From; public int Id; public string[] P; public string At(int i) { return P != null && i < P.Length && P[i] != null ? P[i] : ""; } }
        public static bool Video(string code) { return code == "0x113" || code == "0x116" || code == "0x117" || code == "0x119" || code == "0x10E" || code == "0x141"; }
        static readonly Dictionary<string, string> Blue = new Dictionary<string, string> { { "0x113", "Falha no caminho entre o Windows e o driver da placa de vídeo." }, { "0x116", "A placa de vídeo parou de responder e não voltou." }, { "0x117", "A placa de vídeo demorou demais para responder." }, { "0x119", "O agendador de vídeo do Windows encontrou um erro." }, { "0x10E", "Erro de memória no sistema de vídeo." }, { "0x124", "O próprio hardware relatou um erro." }, { "0x1E", "Um driver ou o Windows acessou memória inválida." }, { "0xA", "Um driver acessou memória inválida." }, { "0xD1", "Um driver acessou memória inválida." }, { "0x50", "Leitura de memória inexistente." }, { "0x1A", "Erro na gestão da memória. Pode ser RAM." }, { "0x133", "Um driver ficou tempo demais sem devolver o controle." }, { "0x9F", "Um driver travou ao mudar de estado de energia." }, { "0xEF", "Um processo essencial do Windows fechou." }, { "0x7A", "O Windows não conseguiu ler do disco." }, { "0x101", "Um núcleo do processador parou de responder." } };
        static readonly Dictionary<string, string> App = new Dictionary<string, string> { { "c0000005", "O jogo acessou memória inválida." }, { "c0000006", "O jogo não conseguiu ler um arquivo: o disco parou de responder." }, { "c0000409", "O próprio jogo detectou um erro grave e fechou." }, { "c0000374", "A memória do jogo foi corrompida." }, { "c000001d", "O jogo executou uma instrução inválida." }, { "e06d7363", "O jogo fechou por um erro interno." }, { "80000003", "O jogo parou em um ponto de verificação interno." }, { "c00000fd", "O jogo esgotou uma área de memória interna." }, { "e0434352", "O programa fechou por um erro interno." }, { "887a0005", "O jogo perdeu contato com a placa de vídeo." }, { "887a0006", "A placa de vídeo parou de responder ao jogo." }, { "887a0007", "O Windows reiniciou a placa de vídeo com o jogo aberto." }, { "887a0020", "O driver de vídeo teve um erro interno." } };

        static string Hex(string number) { ulong v; if (number.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { int e = number.IndexOf(' '); if (!ulong.TryParse(e < 0 ? number.Substring(2) : number.Substring(2, e - 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return ""; } else if (!ulong.TryParse(number, out v)) return ""; return v == 0 ? "" : "0x" + v.ToString("X"); }
        static Failure Make(DateTime t, string kind, string title, string text, string code) { Failure f = new Failure(); f.Time = Store.Stamp(t); f.Kind = kind; f.Title = title; f.Text = text; f.Code = code; return f; }

        /// name turns the file of a program into a game, or null when it is not one.
        public static List<Failure> Group(List<Raw> all, Func<string, Found> name)
        {
            List<Failure> found = new List<Failure>(); all.Sort(delegate(Raw a, Raw b) { return a.Time.CompareTo(b.Time); }); List<Raw> blue = all.FindAll(delegate(Raw r) { return r.From == "Microsoft-Windows-WER-SystemErrorReporting"; });
            Failure driver = null, disk = null, app = null; DateTime driverLast = DateTime.MinValue, diskLast = DateTime.MinValue, appLast = DateTime.MinValue;
            foreach (Raw r in all)
            {
                if (r.From == "Microsoft-Windows-WER-SystemErrorReporting") { string c = Hex(r.At(0)), why; if (!Blue.TryGetValue(c, out why)) why = "O Windows parou para não estragar dados."; found.Add(Make(r.Time, "blue", "Tela azul", why, c)); }
                else if (r.From == "Microsoft-Windows-Kernel-Power")
                {
                    if (blue.Exists(delegate(Raw b) { return Math.Abs((b.Time - r.Time).TotalMinutes) < 10; })) continue; string c = Hex(r.At(0));
                    if (c != "") { string why; if (!Blue.TryGetValue(c, out why)) why = "O Windows parou para não estragar dados."; found.Add(Make(r.Time, "blue", "Tela azul", why, c)); }
                    else found.Add(Make(r.Time, "black", "Desligou ou travou sem aviso", "O Windows não teve tempo de registrar o motivo. Pode ser tela preta, falta de energia ou o botão de ligar segurado.", ""));
                }
                else if (r.From == "nvlddmkm" || r.From == "Display")
                {
                    if (driver != null && (r.Time - driverLast).TotalSeconds < 90) { driverLast = r.Time; continue; } driverLast = r.Time; driver = Make(r.Time, "driver", "O driver da placa de vídeo caiu", "A placa parou de responder e o Windows reiniciou o driver. Por isso a tela pisca ou apaga, e o jogo costuma fechar.", ""); found.Add(driver);
                }
                else if (r.From == "Microsoft-Windows-WHEA-Logger") { if (found.Count > 0 && found[found.Count - 1].Kind == "hardware" && (r.Time - found[found.Count - 1].When).TotalMinutes < 5) continue; found.Add(Make(r.Time, "hardware", "Erro de hardware", "O processador, a memória ou o barramento relatou um erro.", "")); }
                else if (r.From == "disk" || r.From == "Ntfs" || r.From == "Microsoft-Windows-Ntfs" || r.From == "UASPStor")
                {
                    string drive = null; foreach (string p in r.P ?? new string[0]) { Match m = Regex.Match(p ?? "", @"(?:^|\s)([D-Zd-z]:)(?:\\|$)"); if (m.Success) drive = m.Groups[1].Value.ToUpperInvariant(); }
                    if (disk == null || (r.Time - diskLast).TotalMinutes > 3) { disk = Make(r.Time, "disk", "Um disco parou de responder", "O Windows perdeu contato com o disco, por falha ou porque o cabo saiu.", ""); found.Add(disk); } diskLast = r.Time; if (drive != null && disk.Code == "") { disk.Code = drive; disk.Title = "O disco " + drive + " parou de responder"; }
                }
                else if (r.From == "Application Error" || r.From == "Application Hang" || r.From == "dump")
                {
                    bool hang = r.From == "Application Hang"; string path = r.At(hang ? 5 : r.From == "dump" ? 0 : 10), exe = r.From == "dump" ? Path.GetFileName(path) : r.At(0); if (path.IndexOf('\\') < 0) path = exe; Found g = name(path) ?? name(exe) ?? Launcher(path, exe, name); if (g == null) continue; string c = hang ? "" : r.At(r.From == "dump" ? 1 : 6).ToLowerInvariant(), why;
                    if (app != null && app.Game == g.Key && (r.Time - appLast).TotalMinutes < 2) { appLast = r.Time; if (c == "c0000006") { app.Code = c; app.Text = App[c]; } continue; }
                    if (hang) why = "O jogo parou de responder e foi fechado."; else if (!App.TryGetValue(c, out why)) why = "O jogo fechou por um erro."; appLast = r.Time; app = Make(r.Time, "game", g.Name + (hang ? " travou" : " fechou sozinho"), why, c); app.Game = g.Key; app.Name = g.Name; found.Add(app);
                }
            }
            // The game that died together with the driver or the disk is part of the same event.
            for (int i = found.Count - 1; i >= 0; i--)
            {
                Failure f = found[i]; if (f.Kind == "driver") { if (found.Exists(delegate(Failure b) { double m = (b.When - f.When).TotalMinutes; return b.Kind == "blue" && m >= -1 && m < 6; })) found.RemoveAt(i); continue; } if (f.Kind != "game") continue;
                Failure cause = found.Find(delegate(Failure b) { return (b.Kind == "driver" || b.Kind == "disk") && (f.When - b.When).TotalSeconds > -120 && (f.When - b.When).TotalSeconds < (b.Kind == "driver" && (f.Code ?? "").StartsWith("887a") ? 600 : 120); }); if (cause == null || cause.Game != null && cause.Game != f.Game) continue;
                cause.Game = f.Game; cause.Name = f.Name; cause.Text += " " + f.Name + " fechou junto."; found.RemoveAt(i);
            }
            return found;
        }
        /// "vodka-launcher.exe" failing says something about "vodka.exe".
        static Found Launcher(string path, string exe, Func<string, Found> name) { string n = Regex.Replace(path.IndexOf('\\') >= 0 ? path : exe, @"[-_ ]?launcher(?=\.exe$)", "", RegexOptions.IgnoreCase); return n == path || n == exe || n.EndsWith("\\.exe") || n == ".exe" ? null : name(n); }

        public static List<Raw> Read(DateTime since)
        {
            List<Raw> l = new List<Raw>(); long ms = (long)Math.Max(1000, (DateTime.Now - since).TotalMilliseconds); string recent = "TimeCreated[timediff(@SystemTime) <= " + ms + "]";
            Take(l, "System", "*[System[" + recent + " and ((Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or (Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and EventID=1001) or Provider[@Name='nvlddmkm'] or (Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2)))]]", 600);
            Take(l, "System", "*[System[" + recent + " and ((Provider[@Name='disk'] and (EventID=51 or EventID=153 or EventID=157)) or (Provider[@Name='Ntfs'] and EventID=50) or (Provider[@Name='Microsoft-Windows-Ntfs'] and EventID=140))]]", 1500);
            Take(l, "Application", "*[System[" + recent + " and ((Provider[@Name='Application Error'] and EventID=1000) or (Provider[@Name='Application Hang'] and EventID=1002))]]", 600);
            foreach (string f in Dump.Files(since)) { string exe, code; if (!Dump.Read(f, out exe, out code)) continue; Raw x = new Raw(); x.From = "dump"; x.Time = File.GetLastWriteTime(f); x.P = new string[] { exe, code }; l.Add(x); } return l;
        }
        static void Take(List<Raw> to, string log, string query, int max)
        {
            try { EventLogQuery q = new EventLogQuery(log, PathType.LogName, query); q.ReverseDirection = true; using (EventLogReader r = new EventLogReader(q)) for (EventRecord e; max-- > 0 && (e = r.ReadEvent()) != null; e.Dispose()) { Raw x = new Raw(); x.From = e.ProviderName; x.Id = e.Id; x.Time = e.TimeCreated ?? DateTime.MinValue; List<string> p = new List<string>(); foreach (EventProperty v in e.Properties) p.Add(v.Value is byte[] ? "" : Convert.ToString(v.Value, CultureInfo.InvariantCulture)); x.P = p.ToArray(); to.Add(x); } }
            catch (EventLogException) { } catch (UnauthorizedAccessException) { }
        }

        public static List<Failure> Load(string file) { try { if (File.Exists(file)) return new JavaScriptSerializer().Deserialize<List<Failure>>(File.ReadAllText(file)) ?? new List<Failure>(); } catch (Exception) { try { File.Copy(file, file + ".invalido", true); } catch (IOException) { } } return new List<Failure>(); }
        /// Adds what is new. Kept in our own file because Windows throws its old records away. Returns the new ones.
        public static List<Failure> Update(string file, string history, Func<string, Found> name, List<string> logs = null)
        {
            List<Failure> old = Load(file), fresh = new List<Failure>(); DateTime since = DateTime.Now.AddDays(-60); foreach (Failure f in old) if (f.When.AddDays(-1) > since) since = f.When.AddDays(-1);
            foreach (Failure f in Group(Read(since), name)) if (!old.Exists(delegate(Failure o) { return o.Kind == f.Kind && Math.Abs((o.When - f.When).TotalSeconds) < 5; })) { Context(f, history); if (f.Before == null && logs != null && f.Kind != "disk") Older(f, logs); old.Add(f); fresh.Add(f); }
            if (fresh.Count > 0 || !File.Exists(file)) { old.Sort(delegate(Failure a, Failure b) { return b.When.CompareTo(a.When); }); if (old.Count > 400) old.RemoveRange(400, old.Count - 400); JavaScriptSerializer j = new JavaScriptSerializer(); Store.Write(file, j.Serialize(old)); } return fresh;
        }
        static void Older(Failure f, List<string> logs)
        {
            Usage.Reading r; if (!Usage.Near(logs, f.When, out r)) return; f.GpuTemp = r.Temp; f.Before = "Logo antes, pelo registro do ThrottleStop: CPU a " + r.Cpu + " °C, placa a " + r.Temp + " °C e " + r.Mhz + " MHz.";
        }
        /// Finds the match that was running and what the machine looked like in its last seconds.
        static void Context(Failure f, string history)
        {
            if (!Directory.Exists(history)) return; string best = null; DateTime start = DateTime.MinValue, s; string key, game = null;
            foreach (string x in Directory.GetFiles(history, "*.csv")) if (Recorder.Split(x, out s, out key) && s <= f.When && s > start) { start = s; best = x; game = key; }
            if (best == null) return; List<Moment> m = Recorder.Read(best); if (m.Count == 0) return; double at = (f.When - start).TotalSeconds; bool whole = f.Kind == "blue" || f.Kind == "black"; // those are only recorded after the restart
            if (at - m[m.Count - 1].At > (whole ? 900 : 60)) return; Moment last = null; foreach (Moment x in m) if (whole || x.At <= at + 5) last = x; if (last == null) return;
            if (f.Game == null) f.Game = game; f.Offset = (int)last.Offset; f.GpuTemp = (int)last.GpuTemp; f.Steady = last.Cap == GpuLimits.Steady && last.CpuLimit < .5; f.Before = "Logo antes: CPU a " + last.CpuTemp.ToString("0") + " °C, placa a " + last.GpuTemp.ToString("0") + " °C e " + last.GpuMhz.ToString("0") + " MHz, " + last.FreeGb.ToString("0.0", new CultureInfo("pt-BR")) + " GB de RAM livre" + (last.Offset > 0 ? ", undervolt de +" + last.Offset.ToString("0") + " MHz" : ", placa sem ajuste") + ".";
        }
        /// Times the graphics chip failed without any adjustment of ours, in the last days.
        public static int Stock(List<Failure> all, int days, DateTime now) { int n = 0; foreach (Failure f in all) if (f.Graphics && f.Offset == 0 && (now - f.When).TotalDays <= days && f.When <= now) n++; return n; }
    }

    /// Compares two ways of running the same game by switching between them every minute and a half. Neighbouring
    /// blocks are compared with each other, so a change of map or of scene weighs on both sides.
    public sealed class Learner
    {
        public sealed class Notes { public List<double> Pairs { get; set; } public string Verdict { get; set; } public double Gain { get; set; } public Notes() { Pairs = new List<double>(); } }
        public const double Block = 90, Settle = 25; public const int Least = 10, Most = 40; const double Sure = 3.6; // strict, because the question is asked again after every pair
        readonly string file; Dictionary<string, Notes> all = new Dictionary<string, Notes>(); string game; double clock, miss; bool on; double earlier; readonly List<double> fps = new List<double>(); bool earlierOn;
        public Learner(string path) { file = path; all = Load(path); }
        public static Dictionary<string, Notes> Load(string path) { try { if (path != null && File.Exists(path)) return new JavaScriptSerializer().Deserialize<Dictionary<string, Notes>>(File.ReadAllText(path)) ?? new Dictionary<string, Notes>(); } catch (Exception) { } return new Dictionary<string, Notes>(); }
        public Notes Of(string key) { Notes n; if (key == null) return new Notes(); if (!all.TryGetValue(key, out n) || n == null) all[key] = n = new Notes(); if (n.Pairs == null) n.Pairs = new List<double>(); return n; }
        public void Begin(string key) { game = key; clock = earlier = miss = 0; on = Of(key).Pairs.Count % 2 == 0; fps.Clear(); }
        /// Whether the graphics chip may be held back right now. "fits" is false when there is nothing to compare: the
        /// menu, a scene where the graphics chip is the limit, or no frame counter.
        public bool Allow(double frames, bool fits, double seconds)
        {
            Notes n = Of(game); if (n.Verdict == "yes") return true; if (n.Verdict == "no" || n.Verdict == "same") return false; if (!fits || frames <= 0) { miss += seconds; if (miss > 8) { clock = 0; fps.Clear(); earlier = 0; } return on; } miss = 0; // a short dip does not spoil the block
            clock += seconds; if (clock > Settle) fps.Add(frames); if (clock < Block) return on;
            fps.Sort(); double middle = fps.Count == 0 ? 0 : fps[fps.Count / 2]; if (earlier > 0 && middle > 0 && earlierOn != on) { n.Pairs.Add(on ? Math.Log(middle / earlier) : Math.Log(earlier / middle)); Judge(n); if (file != null) Store.Write(file, new JavaScriptSerializer().Serialize(all)); earlier = 0; } else { earlier = middle; earlierOn = on; on = !on; } // the next pair starts with the side this one ended on: A B, B A, A B
            clock = 0; fps.Clear(); return on;
        }
        /// The balancer gave up on its own because the game lost frames. That counts as an answer too.
        public void Note(string key, double change) { Notes n = Of(key); if (n.Verdict != null) return; n.Pairs.Add(change); Judge(n); clock = earlier = 0; fps.Clear(); if (file != null) Store.Write(file, new JavaScriptSerializer().Serialize(all)); }
        public static void Judge(Notes n)
        {
            int k = n.Pairs.Count; if (k == 0) return; double mean = 0, var = 0; foreach (double p in n.Pairs) mean += p / k; foreach (double p in n.Pairs) var += (p - mean) * (p - mean); double error = k > 1 ? Math.Sqrt(var / (k - 1) / k) : 1; n.Gain = Math.Exp(mean) - 1;
            if (k < Least) return; if (mean > .01 && mean > Sure * error) n.Verdict = "yes"; else if (mean < -.01 && -mean > Sure * error) n.Verdict = "no"; else if (k >= Most) n.Verdict = "same";
        }
        public void Again(string key) { all.Remove(key ?? ""); if (file != null) Store.Write(file, new JavaScriptSerializer().Serialize(all)); if (key == game) Begin(key); }
    }

    /// One conclusion, with the numbers it came from.
    public sealed class Insight { public int Weight; public string Kind, Title, Text; }

    /// Reads the memory and says what stands out. It only speaks when there is enough data, and says "costuma" or
    /// "junto com", not "por causa de", when two things merely happen together.
    public static class Insights
    {
        static readonly CultureInfo Br = new CultureInfo("pt-BR");
        static Insight Say(int weight, string kind, string title, string text) { Insight i = new Insight(); i.Weight = weight; i.Kind = kind; i.Title = title; i.Text = text; return i; }
        static string Times(int n) { return n == 1 ? "1 vez" : n + " vezes"; }
        public static List<Insight> Find(List<Failure> failures, List<Session> sessions, Dictionary<string, List<Moment>> moments, Dictionary<string, Learner.Notes> learned, Dictionary<string, GameInfo> games, DateTime now)
        {
            List<Insight> l = new List<Insight>(); List<Failure> month = failures.FindAll(delegate(Failure f) { return (now - f.When).TotalDays <= 30 && f.When <= now; });
            int stock = Failures.Stock(failures, 30, now), week = Failures.Stock(failures, 7, now), shifted = month.FindAll(delegate(Failure f) { return f.Graphics && f.Offset > 0; }).Count, blue = month.FindAll(delegate(Failure f) { return f.Graphics && f.Kind == "blue"; }).Count;
            if (stock >= 2) l.Add(Say(100, "bad", "A placa de vídeo caiu " + Times(stock) + " em 30 dias", (blue > 0 ? "Em " + blue + " delas o notebook inteiro parou com tela azul. " : "") + "Ela estava sem nenhum ajuste, então a causa vem de antes do Cerne: driver, energia ou a própria placa. " + (week > 0 ? "Comece reinstalando o driver da NVIDIA com a opção de instalação limpa. Se continuar, teste outra versão e procure a assistência." : "Não aconteceu nos últimos 7 dias.")));
            if (shifted > 0) l.Add(Say(98, "bad", "A placa caiu " + Times(shifted) + " com undervolt", "O Cerne baixa o valor a cada queda. Se repetir, deixe a placa no original."));
            Dictionary<string, int> disks = new Dictionary<string, int>(), took = new Dictionary<string, int>(); foreach (Failure f in month) if (f.Kind == "disk" || f.Kind == "game" && f.Code == "c0000006") { string d = f.Kind == "disk" && f.Code != "" ? f.Code : ""; if (d == "" && f.Game != null && games.ContainsKey(f.Game) && games[f.Game].Path != null) d = games[f.Game].Path.Substring(0, 2); int n; disks.TryGetValue(d, out n); disks[d] = n + 1; if (f.Name != null) { took.TryGetValue(d, out n); took[d] = n + 1; } }
            foreach (KeyValuePair<string, int> d in disks) if (d.Key != "" && d.Value >= 2) l.Add(Say(95, "bad", "O disco " + d.Key + " parou de responder " + Times(d.Value) + " em 30 dias", (took.ContainsKey(d.Key) ? "Em " + took[d.Key] + " delas um jogo fechou junto. " : "") + "Se não foi você tirando o cabo, troque o cabo, use outra porta USB direto no notebook e faça uma cópia do que for importante."));
            int black = month.FindAll(delegate(Failure f) { return f.Kind == "black"; }).Count; if (black >= 2) l.Add(Say(70, "warn", "O notebook apagou sem aviso " + Times(black), "O Windows não registrou o motivo. Vale lembrar se foi tela preta, bateria ou o botão segurado."));
            foreach (string key in Keys(sessions))
            {
                List<Session> of = sessions.FindAll(delegate(Session s) { return s.Id == key; }); string name = of[0].Title(); List<Moment> m; if (moments == null || !moments.TryGetValue(key, out m)) m = new List<Moment>();
                List<Moment> played = m.FindAll(delegate(Moment x) { return x.Fps > 10; }); Compare(l, name, played); Trend(l, name, of);
                double minutes = played.Count * 5 / 60.0, stutters = 0; foreach (Moment x in played) stutters += x.Stutters; if (minutes >= 15 && stutters / minutes >= 4) l.Add(Say(62, "warn", name + " engasga umas " + (stutters / minutes).ToString("0") + " vezes por minuto", "São quadros que demoram bem mais que os vizinhos. É isso que a mão sente, mesmo com o FPS médio alto."));
                double cpu = 0, gpu = 0, all = 0; foreach (Session s in of) { cpu += s.CpuLimit * s.Seconds; gpu += s.GpuLimit * s.Seconds; all += s.Seconds; }
                if (all >= 1200 && cpu / all >= .6) l.Add(Say(50, "info", name + " é limitado pela CPU", "Foi assim em " + (cpu / all).ToString("0%", Br) + " do tempo. Baixar densidade de pedestres, trânsito, distância de visão e sombras ajuda. Baixar a resolução quase não muda nada.")); else if (all >= 1200 && gpu / all >= .6) l.Add(Say(48, "info", name + " é limitado pela placa de vídeo", "Foi assim em " + (gpu / all).ToString("0%", Br) + " do tempo. DLSS, resolução e qualidade gráfica são o que mais muda o FPS."));
                Learner.Notes n; if (learned != null && learned.TryGetValue(key, out n) && n != null && n.Verdict != null) l.Add(Say(80, n.Verdict == "yes" ? "good" : "info", n.Verdict == "yes" ? "Dar calor à CPU rende " + n.Gain.ToString("+0.0%", Br) + " de FPS em " + name : "Segurar a placa não ajuda em " + name, n.Verdict == "yes" ? "Medido em " + n.Pairs.Count + " comparações seguidas. O Cerne passou a usar sempre." : "Medido em " + (n.Pairs == null ? 0 : n.Pairs.Count) + " comparações. O Cerne deixou a placa livre."));
            }
            l.Sort(delegate(Insight a, Insight b) { return b.Weight.CompareTo(a.Weight); }); return l;
        }
        static List<string> Keys(List<Session> s) { List<string> k = new List<string>(); foreach (Session x in s) if (x.Id != null && !k.Contains(x.Id)) k.Add(x.Id); return k; }
        static double Middle(List<Moment> m, Func<Moment, double> f) { List<double> v = new List<double>(); foreach (Moment x in m) v.Add(f(x)); v.Sort(); return v.Count == 0 ? 0 : v[v.Count / 2]; }
        static double Average(List<Moment> m, Func<Moment, double> f) { double t = 0; foreach (Moment x in m) t += f(x); return m.Count == 0 ? 0 : t / m.Count; }
        static void Compare(List<Insight> l, string name, List<Moment> m)
        {
            List<Moment> tight = m.FindAll(delegate(Moment x) { return x.FreeGb > 0 && x.FreeGb < Stats.LowMemory; }), roomy = m.FindAll(delegate(Moment x) { return x.FreeGb >= Stats.LowMemory + .5; });
            if (tight.Count >= 120 && roomy.Count >= 120)
            {
                double a = Average(tight, delegate(Moment x) { return x.Stutters * 12; }), b = Average(roomy, delegate(Moment x) { return x.Stutters * 12; }); // per minute
                if (a >= 2 && a > b * 1.6) l.Add(Say(75, "warn", name + " engasga mais com pouca RAM", "São " + a.ToString("0.0", Br) + " engasgos por minuto com menos de 1,5 GB livre, contra " + b.ToString("0.0", Br) + " com folga. Fechar navegador e lançadores antes de jogar deve ajudar."));
            }
            else if (tight.Count >= 240 && tight.Count > m.Count * .6) l.Add(Say(58, "warn", "Falta RAM em " + name, "Sobrou menos de 1,5 GB em " + (tight.Count / (double)m.Count).ToString("0%", Br) + " do tempo. Fechar programas ajuda, e mais 16 GB resolveriam."));
            List<Moment> hot = m.FindAll(delegate(Moment x) { return x.GpuTemp >= 80 && x.CpuTemp >= 92 && x.CpuMhz > 0; }), cool = m.FindAll(delegate(Moment x) { return x.GpuTemp > 40 && x.GpuTemp <= 74 && x.CpuTemp >= 92 && x.CpuMhz > 0; });
            if (hot.Count >= 120 && cool.Count >= 120) { double a = Middle(hot, delegate(Moment x) { return x.CpuMhz; }), b = Middle(cool, delegate(Moment x) { return x.CpuMhz; }); if (b > a * 1.05) l.Add(Say(55, "info", "Placa fria costuma vir com CPU mais rápida em " + name, "Com a placa até 74 °C, a CPU fica em " + (b / 1000).ToString("0.0", Br) + " GHz. A partir de 80 °C, em " + (a / 1000).ToString("0.0", Br) + " GHz.")); }
        }
        static void Trend(List<Insight> l, string name, List<Session> of)
        {
            List<Session> s = of.FindAll(delegate(Session x) { return x.Seconds >= 600; }); if (s.Count < 6) return; double newFps = 0, oldFps = 0, newHeat = 0, oldHeat = 0; int a = 0, b = 0; // newest first
            for (int i = 0; i < s.Count && i < 9; i++) if (i < 3) { newFps += s[i].Fps; newHeat += s[i].GpuTemp; a++; } else { oldFps += s[i].Fps; oldHeat += s[i].GpuTemp; b++; } newFps /= a; oldFps /= b; newHeat /= a; oldHeat /= b;
            if (newHeat - oldHeat >= 5) l.Add(Say(66, "warn", name + " está esquentando mais que antes", "A placa subiu de " + oldHeat.ToString("0") + " para " + newHeat.ToString("0") + " °C nas últimas 3 partidas. Pode ser o ambiente, a mesa ou poeira nas ventoinhas."));
            if (oldFps > 20 && newFps < oldFps * .88) l.Add(Say(64, "warn", name + " perdeu FPS", "Foi de " + oldFps.ToString("0") + " para " + newFps.ToString("0") + " nas últimas 3 partidas. Vale conferir atualização do jogo, do driver ou mudança de gráficos."));
        }
    }
}
