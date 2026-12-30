using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// One line of a match: the averages of about five seconds.
    public sealed class Moment
    {
        public double At, Fps, Low, Worst, Stutters, CpuTemp, CpuMhz, CpuUse, CpuWatts, GpuTemp, GpuMhz, GpuUse, GpuWatts, FreeGb, Cap, Offset, CpuLimit, GpuLimit, ClockLimit, Margin = Stats.NoMargin, Video = -1, Core = -1, Promise = -1, Mark = -1, Hold, Deep = -1; // Promise, Mark, Hold and Deep: see Rein; Video: GB in use on the graphics chip; Core: busiest logical processor
        internal static readonly string[] Names = { "s", "fps", "fps1", "pior_ms", "engasgos", "cpu_c", "cpu_mhz", "cpu_uso", "cpu_w", "gpu_c", "gpu_mhz", "gpu_uso", "gpu_w", "ram_livre", "placa_ate", "undervolt", "limite_cpu", "limite_gpu", "cpu_ate", "margem", "video_gb", "nucleo", "cpu_garantido", "cpu_marca", "cpu_motivo", "cpu_descanso" }; const int First = 19; // the oldest files had 19 columns
        double[] All() { return new double[] { At, Fps, Low, Worst, Stutters, CpuTemp, CpuMhz, CpuUse, CpuWatts, GpuTemp, GpuMhz, GpuUse, GpuWatts, FreeGb, Cap, Offset, CpuLimit, GpuLimit, ClockLimit, Margin, Video, Core, Promise, Mark, Hold, Deep }; }
        public string Line() { StringBuilder b = new StringBuilder(); foreach (double v in All()) { if (b.Length > 0) b.Append(';'); b.Append(Math.Round(v, 2).ToString(CultureInfo.InvariantCulture)); } return b.ToString(); }
        public Stats ToStats() { Stats s = new Stats(); s.Game = "?"; s.Fps = Fps > 0 ? Fps : -1; s.Low = Low > 0 ? Low : -1; s.CpuTemp = CpuTemp; s.CpuMhz = CpuMhz; s.CpuWatts = CpuWatts; s.GpuTemp = GpuTemp; s.GpuMhz = GpuMhz; s.GpuWatts = GpuWatts; s.GpuUse = GpuUse; s.FreeGb = FreeGb; s.Cap = (int)Cap; s.Margin = (int)Margin; if (CpuLimit < .5) s.Held = s.Cap; s.Offset = (int)Offset; s.CpuHot = CpuLimit >= .5; s.GpuSpare = CpuLimit >= .5; s.CpuPromise = Promise; s.CpuWhy = Math.Max(0, (int)Mark); int h = (int)Hold; s.CpuHold = h > 0 && h < Rein.Reasons.Length ? Rein.Reasons[h] : ""; s.Rest3 = Deep; return s; }
        public static Moment Parse(string line)
        {
            string[] p = line.Split(';'); if (p.Length != Names.Length && p.Length != First && p.Length != First + 1 && p.Length != First + 3) return null; double[] v = new double[Names.Length]; v[First] = Stats.NoMargin; v[First + 1] = v[First + 2] = v[First + 3] = v[First + 4] = v[First + 6] = -1; for (int i = 0; i < p.Length; i++) if (!double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) return null;
            Moment m = new Moment(); m.At = v[0]; m.Fps = v[1]; m.Low = v[2]; m.Worst = v[3]; m.Stutters = v[4]; m.CpuTemp = v[5]; m.CpuMhz = v[6]; m.CpuUse = v[7]; m.CpuWatts = v[8]; m.GpuTemp = v[9]; m.GpuMhz = v[10]; m.GpuUse = v[11]; m.GpuWatts = v[12]; m.FreeGb = v[13]; m.Cap = v[14]; m.Offset = v[15]; m.CpuLimit = v[16]; m.GpuLimit = v[17]; m.ClockLimit = v[18]; m.Margin = v[19]; m.Video = v[20]; m.Core = v[21]; m.Promise = v[22]; m.Mark = v[23]; m.Hold = v[24]; m.Deep = v[25]; return m;
        }
    }

    /// Writes the match down while it happens. Every line reaches the disk at once, so when the notebook goes down the
    /// last seconds are still there.
    public sealed class Recorder : IDisposable
    {
        public const string Unfinished = "aberta.txt"; const int Keep = 300;
        readonly string folder; FileStream file; Moment sum; int n; double from, clock, lastStutters; readonly int[] seen = new int[15], why = new int[Rein.Reasons.Length];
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
        static int Top(int[] v) { int t = 0; foreach (int x in v) t = Math.Max(t, x); return t; }
        static void Mean(ref double to, double v, ref int k) { if (v < 0) return; k++; to += (v - to) / k; }
        public void Add(Stats s, double seconds)
        {
            clock += seconds; if (file == null) return; if (sum == null) { sum = new Moment(); from = clock; n = 0; Array.Clear(seen, 0, seen.Length); Array.Clear(why, 0, why.Length); } n++;
            Mean(ref sum.Fps, s.Fps, ref seen[0]); Mean(ref sum.Low, s.Low, ref seen[1]); sum.Worst = Math.Max(sum.Worst, s.Worst); if (s.Stutters >= 0) { double d = s.Stutters - lastStutters; if (d > 0) sum.Stutters += d; lastStutters = s.Stutters; }
            Mean(ref sum.CpuTemp, s.CpuTemp, ref seen[2]); Mean(ref sum.CpuMhz, s.CpuMhz, ref seen[3]); Mean(ref sum.CpuUse, s.CpuUse, ref seen[4]); Mean(ref sum.CpuWatts, s.CpuWatts, ref seen[5]); Mean(ref sum.GpuTemp, s.GpuTemp, ref seen[6]); Mean(ref sum.GpuMhz, s.GpuMhz, ref seen[7]); Mean(ref sum.GpuUse, s.GpuUse, ref seen[8]); Mean(ref sum.GpuWatts, s.GpuWatts, ref seen[9]); Mean(ref sum.FreeGb, s.FreeGb, ref seen[10]); Mean(ref sum.Video, s.VideoUsed, ref seen[11]); Mean(ref sum.Core, s.Core, ref seen[12]);
            string l = s.Limit(); int a = n - 1, b = n - 1; Mean(ref sum.CpuLimit, l == "cpu" ? 1 : 0, ref a); Mean(ref sum.GpuLimit, l == "gpu" ? 1 : 0, ref b); sum.Cap = s.Cap; sum.Offset = s.Offset; sum.ClockLimit = s.ClockLimit; sum.Margin = Math.Min(sum.Margin, s.Margin);
            if (s.CpuPromise >= 0) { sum.Promise = sum.Promise < 0 ? s.CpuPromise : Math.Min(sum.Promise, s.CpuPromise); sum.Mark = Math.Max(0, sum.Mark); sum.Mark = (int)sum.Mark | s.CpuWhy; } if (s.Rest3 >= 0) { Mean(ref sum.Deep, s.Rest3, ref seen[13]); } int r = Math.Max(0, Array.IndexOf(Rein.Reasons, s.CpuHold ?? "")); why[r]++; sum.Hold = Array.IndexOf(why, Top(why)); // the reason seen the most in these seconds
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
        public string Did { get; set; } // what this program itself did in the half minute before; "" nothing, null nobody looked yet
        public string Before { get; set; }       // the readings right before it, when a match was being written
        public int Offset { get; set; }          // undervolt in force at that moment
        public bool Steady { get; set; }         // it fell even with the clock held low
        public int GpuTemp { get; set; }         // just before it, 0 when nobody was looking
        /// Only for a disk. hung: it froze before leaving; blink: it was back in seconds; pulled: somebody took it out; ask: it left with a game open, only the person knows; lost: Windows kept no trace of how; mine, fault: what the person answered.
        public string How { get; set; }
        public string Sub { get; set; } // only for a blue screen: its first detail, which says which of the many faults of that code it was
        internal bool Gone { get { return Kind == "blue" && Code == "0x113" && Sub == "0x19"; } } // Windows was told that the graphics chip is no longer in the computer
        /// It left with a game open and nobody said who took it out. Until the answer comes it is not a fault.
        internal bool Unsure { get { return Kind == "disk" && How == "ask"; } }
        internal bool Out { get { return Kind == "disk" && (How == "pulled" || How == "mine"); } }
        public string Id { get { return Kind + "|" + Time; } }
        public DateTime When { get { return Store.Time(Time); } }
        public bool Graphics { get { return Kind == "driver" || Kind == "blue" && Failures.Video(Code); } }
    }

    /// Reads what Windows wrote about crashes and turns many technical lines into one event each.
    public static class Failures
    {
        public sealed class Raw { public DateTime Time; public string From; public int Id; public string[] P; public string At(int i) { return P != null && i < P.Length && P[i] != null ? P[i] : ""; } }
        /// The ones that say exactly the same together, each group where its latest one was.
        internal static List<List<Failure>> Alike(List<Failure> l)
        {
            List<List<Failure>> r = new List<List<Failure>>(); Dictionary<string, List<Failure>> by = new Dictionary<string, List<Failure>>(); foreach (Failure f in l) { string key = string.Join("|", new string[] { f.Kind, f.Code, f.Title, f.Text, f.Before, f.Did, f.How == "fault" ? "fault" : "" }); List<Failure> of; if (!by.TryGetValue(key, out of)) { by[key] = of = new List<Failure>(); r.Add(of); } of.Add(f); } return r;
        }
        public static bool Video(string code) { return code == "0x113" || code == "0x116" || code == "0x117" || code == "0x119" || code == "0x10E" || code == "0x141"; }
        static readonly Dictionary<string, string> Blue = new Dictionary<string, string> { { "0x113", Lang.T("Falha no caminho entre o Windows e o driver da placa de vídeo.") }, { "0x116", Lang.T("A placa de vídeo parou de responder e não voltou.") }, { "0x117", Lang.T("A placa de vídeo demorou demais para responder.") }, { "0x119", Lang.T("O agendador de vídeo do Windows encontrou um erro.") }, { "0x10E", Lang.T("Erro de memória no sistema de vídeo.") }, { "0x124", Lang.T("O próprio hardware relatou um erro.") }, { "0x1E", Lang.T("Um driver ou o Windows acessou memória inválida.") }, { "0xA", Lang.T("Um driver acessou memória inválida.") }, { "0xD1", Lang.T("Um driver acessou memória inválida.") }, { "0x50", Lang.T("Leitura de memória inexistente.") }, { "0x1A", Lang.T("Erro na gestão da memória. Pode ser RAM.") }, { "0x133", Lang.T("Um driver ficou tempo demais sem devolver o controle.") }, { "0x9F", Lang.T("Um driver travou ao mudar de estado de energia.") }, { "0xEF", Lang.T("Um processo essencial do Windows fechou.") }, { "0x7A", Lang.T("O Windows não conseguiu ler do disco.") }, { "0x101", Lang.T("Um núcleo do processador parou de responder.") } };
        static readonly Dictionary<string, string> App = new Dictionary<string, string> { { "c0000005", Lang.T("O jogo acessou memória inválida.") }, { "c0000006", Lang.T("O jogo não conseguiu ler um arquivo: o disco parou de responder.") }, { "c0000409", Lang.T("O próprio jogo detectou um erro grave e fechou.") }, { "c0000374", Lang.T("A memória do jogo foi corrompida.") }, { "c000001d", Lang.T("O jogo executou uma instrução inválida.") }, { "e06d7363", Lang.T("O jogo fechou por um erro interno.") }, { "80000003", Lang.T("O jogo parou em um ponto de verificação interno.") }, { "c00000fd", Lang.T("O jogo esgotou uma área de memória interna.") }, { "e0434352", Lang.T("O programa fechou por um erro interno.") }, { "887a0005", Lang.T("O jogo perdeu contato com a placa de vídeo.") }, { "887a0006", Lang.T("A placa de vídeo parou de responder ao jogo.") }, { "887a0007", Lang.T("O Windows reiniciou a placa de vídeo com o jogo aberto.") }, { "887a0020", Lang.T("O driver de vídeo teve um erro interno.") } };

        static string Hex(string number) { ulong v; if (number.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { int e = number.IndexOf(' '); if (!ulong.TryParse(e < 0 ? number.Substring(2) : number.Substring(2, e - 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return ""; } else if (!ulong.TryParse(number, out v)) return ""; return v == 0 ? "" : "0x" + v.ToString("X"); }
        /// "0x00000113 (0x19, 0x2, 0x10de, 0x28a1)" has 0x19 as its detail.
        internal static string Detail(string s) { Match m = Regex.Match(s ?? "", @"\(\s*0x0*([0-9a-fA-F]+)"); return m.Success ? "0x" + m.Groups[1].Value.ToUpperInvariant() : ""; }
        static Failure Blue_(DateTime t, string code, string detail) { string why; if (!Blue.TryGetValue(code, out why)) why = Lang.T("O Windows parou para não estragar dados."); Failure f = Make(t, "blue", Lang.T("Tela azul"), why, code); f.Sub = detail; if (f.Gone) f.Text = Lang.T("A placa de vídeo sumiu do computador de repente, como se tivesse sido tirada, e o Windows parou."); return f; }
        /// The driver that Windows was in the middle of installing, from its own record of installations. A part that began and has no end was cut by the fall.
        internal static string Installing(IEnumerable<string> log, DateTime at)
        {
            string what = null, open = null; foreach (string s in log)
            {
                if (s.StartsWith(">>>  [")) { what = s; continue; } DateTime t; if (s.StartsWith("<<<  Section end")) { open = null; continue; }
                if (what == null || !s.StartsWith(">>>  Section start ") || !DateTime.TryParseExact(s.Substring(19).Trim(), "yyyy/MM/dd HH:mm:ss.fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) continue; if (t > at) break; Match m = Regex.Match(what, @"([^\\\s]+\.inf)\]", RegexOptions.IgnoreCase); open = m.Success && (at - t).TotalMinutes < 15 ? m.Groups[1].Value : null; what = null;
            }
            return open;
        }
        /// Said once, beside the fall.
        static void During(Failure f) { if (f.Kind != "blue" && f.Kind != "black") return; string s = Installing(Setup(), f.When); if (s != null && !(f.Text ?? "").Contains(s)) f.Text += Lang.T(" Um driver estava sendo instalado nessa hora: ") + s + "."; }
        static List<string> setup; static DateTime setupAt;
        static List<string> Setup()
        {
            if (setup != null && (DateTime.Now - setupAt).TotalMinutes < 2) return setup; List<string> l = new List<string>(); string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", "setupapi.dev.log"); try { if (File.Exists(p)) using (FileStream s = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { if (s.Length > 6000000) s.Seek(-6000000, SeekOrigin.End); using (StreamReader r = new StreamReader(s)) for (string x; (x = r.ReadLine()) != null; ) if (x.StartsWith(">>>") || x.StartsWith("<<<")) l.Add(x); } } catch (IOException) { } catch (UnauthorizedAccessException) { } setup = l; setupAt = DateTime.Now; return l;
        }
        static Failure Make(DateTime t, string kind, string title, string text, string code) { Failure f = new Failure(); f.Time = Store.Stamp(t); f.Kind = kind; f.Title = title; f.Text = text; f.Code = code; return f; }

        /// name turns the file of a program into a game, or null when it is not one.
        public static List<Failure> Group(List<Raw> all, Func<string, Found> name)
        {
            List<Failure> found = new List<Failure>(); all.Sort(delegate(Raw a, Raw b) { return a.Time.CompareTo(b.Time); }); List<Raw> blue = all.FindAll(delegate(Raw r) { return r.From == "Microsoft-Windows-WER-SystemErrorReporting"; });
            Failure driver = null, disk = null, app = null; DateTime driverLast = DateTime.MinValue, diskLast = DateTime.MinValue, appLast = DateTime.MinValue;
            foreach (Raw r in all)
            {
                if (Crash.Excused(r, all)) continue; // a driver being replaced: the diagnosis tells it apart
                if (r.From == "Microsoft-Windows-WER-SystemErrorReporting") found.Add(Blue_(r.Time, Hex(r.At(0)), Detail(r.At(0))));
                else if (r.From == "Microsoft-Windows-Kernel-Power")
                {
                    if (blue.Exists(delegate(Raw b) { return Math.Abs((b.Time - r.Time).TotalMinutes) < 10; })) continue; string c = Hex(r.At(0));
                    if (c != "") found.Add(Blue_(r.Time, c, Hex(r.At(1))));
                    else found.Add(Make(r.Time, "black", Lang.T("Desligou ou travou sem aviso"), Lang.T("O Windows não teve tempo de registrar o motivo. Pode ser tela preta, falta de energia ou o botão de ligar segurado."), ""));
                }
                else if (r.From == "nvlddmkm" || r.From == "Display")
                {
                    if (driver != null && (r.Time - driverLast).TotalSeconds < 90) { driverLast = r.Time; continue; } driverLast = r.Time; driver = Make(r.Time, "driver", Lang.T("O driver da placa de vídeo caiu"), Lang.T("A placa parou de responder e o Windows reiniciou o driver. Por isso a tela pisca ou apaga, e o jogo costuma fechar."), ""); found.Add(driver);
                }
                else if (r.From == "Microsoft-Windows-WHEA-Logger") { if (found.Count > 0 && found[found.Count - 1].Kind == "hardware" && (r.Time - found[found.Count - 1].When).TotalMinutes < 5) continue; found.Add(Make(r.Time, "hardware", Lang.T("Erro de hardware"), Lang.T("O processador, a memória ou o barramento relatou um erro."), "")); }
                else if (r.From == "disk" || r.From == "Ntfs" || r.From == "Microsoft-Windows-Ntfs")
                {
                    string drive = null; foreach (string p in r.P ?? new string[0]) { Match m = Regex.Match(p ?? "", @"(?:^|\s)([D-Zd-z]:)(?:\\|$)"); if (m.Success) drive = m.Groups[1].Value.ToUpperInvariant(); }
                    if (disk == null || (r.Time - diskLast).TotalMinutes > 3) { disk = Make(r.Time, "disk", Lang.T("Um disco parou de responder"), Lang.T("O Windows perdeu contato com o disco, por falha ou porque o cabo saiu."), ""); found.Add(disk); } diskLast = r.Time; if (drive != null && disk.Code == "") { disk.Code = drive; disk.Title = Lang.T("O disco ") + drive + Lang.T(" parou de responder"); }
                }
                else if (r.From == "Application Error" || r.From == "Application Hang" || r.From == "dump")
                {
                    bool hang = r.From == "Application Hang"; string path = r.At(hang ? 5 : r.From == "dump" ? 0 : 10), exe = r.From == "dump" ? Path.GetFileName(path) : r.At(0); if (path.IndexOf('\\') < 0) path = exe; Found g = name(path) ?? name(exe) ?? Launcher(path, exe, name); if (g == null) continue; string c = hang ? "" : r.At(r.From == "dump" ? 1 : 6).ToLowerInvariant(), why;
                    if (app != null && app.Game == g.Key && (r.Time - appLast).TotalMinutes < 2) { appLast = r.Time; if (c == "c0000006") { app.Code = c; app.Text = App[c]; } continue; }
                    if (hang) why = Lang.T("O jogo parou de responder e foi fechado."); else if (!App.TryGetValue(c, out why)) why = Lang.T("O jogo fechou por um erro."); appLast = r.Time; app = Make(r.Time, "game", g.Name + (hang ? Lang.T(" travou") : Lang.T(" fechou sozinho")), why, c); app.Game = g.Key; app.Name = g.Name; found.Add(app);
                }
            }
            // The game that died together with the driver or the disk is part of the same event.
            for (int i = found.Count - 1; i >= 0; i--)
            {
                Failure f = found[i]; if (f.Kind == "driver") { if (found.Exists(delegate(Failure b) { double m = (b.When - f.When).TotalMinutes; return b.Kind == "blue" && m >= -1 && m < 6; })) found.RemoveAt(i); continue; } if (f.Kind != "game") continue;
                Failure cause = found.Find(delegate(Failure b) { return (b.Kind == "driver" || b.Kind == "disk") && (f.When - b.When).TotalSeconds > -120 && (f.When - b.When).TotalSeconds < (b.Kind == "driver" && (f.Code ?? "").StartsWith("887a") || b.Kind == "disk" && f.Code == "c0000006" /* it went on until it had to read something from the disk */ ? 600 : 120); }); if (cause == null || cause.Kind != "disk" && cause.Game != null && cause.Game != f.Game) continue; if (cause.Game != null && cause.Game != f.Game) { cause.Text += " " + f.Name + Lang.T(" fechou junto."); found.RemoveAt(i); continue; } // two games open from the same disk
                cause.Game = f.Game; cause.Name = f.Name; cause.Text += " " + f.Name + Lang.T(" fechou junto."); found.RemoveAt(i);
            }
            foreach (Failure f in found) if (f.Kind == "disk") Judge(f, all); return found;
        }
        /// How a disk went away. Pulling the cable makes it vanish at once and stay away. One that fails is told to restart by Windows while it is still plugged in, and a loose plug comes back in seconds.
        static void Judge(Failure f, List<Raw> all)
        {
            Func<Raw, bool> usb = delegate(Raw r) { return r.From == "Microsoft-Windows-Partition" && r.At(13) == "7"; }; Raw left = null, back = null; foreach (Raw r in all) if (usb(r) && r.At(12) == "0" && (r.Time - f.When).TotalSeconds > -90 && (r.Time - f.When).TotalSeconds < 180 && (left == null || Math.Abs((r.Time - f.When).TotalSeconds) < Math.Abs((left.Time - f.When).TotalSeconds))) left = r;
            DateTime end = left == null ? f.When.AddSeconds(60) : left.Time; Raw ill = all.Find(delegate(Raw r) { return (r.From == "UASPStor" && r.Id == 129 || r.From == "disk" && r.Id == 153) && r.Time > end.AddSeconds(-150) && r.Time <= end; }); string what = f.Code == "" ? Lang.T("Um disco") : Lang.T("O disco ") + f.Code, with = f.Name == null ? "" : " " + f.Name + Lang.T(" fechou junto.");
            if (ill != null) { f.How = "hung"; f.Title = what + Lang.T(" travou e se desconectou"); f.Text = Lang.T("O Windows mandou ele recomeçar antes de perder contato, e tirar o cabo não costuma deixar esse sinal. Pode ser o cabo, a porta USB ou a caixa do disco.") + with; return; }
            if (left == null) { f.How = "lost"; return; } foreach (Raw r in all) if (usb(r) && r.At(12) != "0" && r.At(12) != "" && r.Time > left.Time && (back == null || r.Time < back.Time)) back = r;
            double away = back == null ? 1e9 : (back.Time - left.Time).TotalSeconds; if (away <= 10) { f.How = "blink"; f.Title = what + Lang.T(" se desconectou e voltou logo"); f.Text = Lang.T("Ficou fora ") + Math.Max(1, Math.Round(away)).ToString("0") + Lang.T(" s. Quem tira o cabo costuma demorar mais, então vale conferir o encaixe.") + with; return; }
            if (f.Name == null) { f.How = "pulled"; return; } f.How = "ask"; f.Title = what + Lang.T(" saiu com ") + f.Name + Lang.T(" aberto"); f.Text = Lang.T("Ele não travou antes. Se foi você que tirou, me diga e eu paro de contar.") + with;
        }
        static readonly object writing = new object();
        /// What the person says about one time a disk left, or about all of them when time is null. The ones that froze first are left as they were, unless that very one was pointed at. Returns how many changed.
        public static int Own(string file, string time, bool mine) { lock (writing) using (Store.Held(file)) { List<Failure> l = All(file); int n = 0; foreach (Failure f in l) if (f.Kind == "disk" && !f.Out && (time == null ? f.How != "hung" && f.How != "fault" : f.Time == time)) { f.How = mine ? "mine" : "fault"; n++; } if (n > 0 && !Store.Write(file, Store.Js().Serialize(l))) return -1; /* found, but not kept */ return n; } }
        /// "Fui eu que tirei o SSD", said in the conversation.
        public static Reply Answer(string all, string file, DateTime now)
        {
            if (file == null || !Regex.IsMatch(all, @"\b(?:fui eu|(?:sou )?eu (?:mesmo |mesma |que |quem )*(?:tiro|tirei|desconecto|desconectei|removo|removi|puxei)|(?:it was|that was) me|i (?:unplug|unplugged|pulled|removed|disconnected))\b") || !Regex.IsMatch(all, @"\b(?:ssds?|hds?|discos?|pen ?drives?|cabo|drives?|cable)\b") || Regex.IsMatch(all, @"\b(?:nao fui|was not me|wasn t me)\b")) return null;
            int n = Own(file, null, true), ill = Load(file).FindAll(delegate(Failure f) { return f.Kind == "disk" && f.How == "hung" && (now - f.When).TotalDays <= 30; }).Count; if (n < 0) return new Reply(Lang.T("Entendi, mas não consegui gravar isso. Tente de novo.")); string s = n == 0 ? Lang.T("Entendi, foi você.") : n == 1 ? Lang.T("Entendi, foi você. Tirei essa vez da conta de falhas.") : Lang.T("Entendi, foi você. Tirei ") + n + Lang.T(" vezes da conta de falhas."); s += Lang.T(" Da próxima vez que o disco externo sair sem travar, eu já entendo que alguém tirou.");
            return new Reply(ill == 0 ? s : s + (ill == 1 ? Lang.T(" Só deixei 1 vez como aviso, porque o disco travou antes de sair.") : Lang.T(" Só deixei ") + ill + Lang.T(" vezes como aviso, porque o disco travou antes de sair.")));
        }
        /// "vodka-launcher.exe" failing says something about "vodka.exe".
        static Found Launcher(string path, string exe, Func<string, Found> name) { string n = Regex.Replace(path.IndexOf('\\') >= 0 ? path : exe, @"[-_ ]?launcher(?=\.exe$)", "", RegexOptions.IgnoreCase); return n == path || n == exe || n.EndsWith("\\.exe") || n == ".exe" ? null : name(n); }

        public static List<Raw> Read(DateTime since)
        {
            List<Raw> l = new List<Raw>(); long ms = (long)Math.Max(1000, (DateTime.Now - since).TotalMilliseconds); string recent = "TimeCreated[timediff(@SystemTime) <= " + ms + "]";
            Take(l, "System", "*[System[" + recent + " and ((Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or (Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and EventID=1001) or Provider[@Name='nvlddmkm'] or (Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2)))]]", 600);
            Take(l, "System", "*[System[" + recent + " and ((Provider[@Name='disk'] and (EventID=51 or EventID=153 or EventID=157)) or (Provider[@Name='UASPStor'] and EventID=129) or (Provider[@Name='Ntfs'] and EventID=50) or (Provider[@Name='Microsoft-Windows-Ntfs'] and EventID=140))]]", 1500);
            Take(l, "Microsoft-Windows-Partition/Diagnostic", "*[System[" + recent + " and EventID=1006]]", 600);
            Take(l, "Application", "*[System[" + recent + " and ((Provider[@Name='Application Error'] and EventID=1000) or (Provider[@Name='Application Hang'] and EventID=1002))]]", 600);
            Take(l, "System", Crash.Query(since) + "Provider[@Name='Microsoft-Windows-UserPnp'] and EventID=20003]]", 400);
            foreach (string f in Dump.Files(since)) { string exe, code; if (!Dump.Read(f, out exe, out code)) continue; Raw x = new Raw(); x.From = "dump"; x.Time = File.GetLastWriteTime(f); x.P = new string[] { exe, code }; l.Add(x); } return l;
        }
        internal static void Take(List<Raw> to, string log, string query, int max)
        {
            try { EventLogQuery q = new EventLogQuery(log, PathType.LogName, query); q.ReverseDirection = true; using (EventLogReader r = new EventLogReader(q)) for (EventRecord e; max-- > 0 && (e = r.ReadEvent()) != null; e.Dispose()) { Raw x = new Raw(); x.From = e.ProviderName; x.Id = e.Id; x.Time = e.TimeCreated ?? DateTime.MinValue; List<string> p = new List<string>(); foreach (EventProperty v in e.Properties) p.Add(v.Value is byte[] ? "" : Convert.ToString(v.Value, CultureInfo.InvariantCulture)); x.P = p.ToArray(); to.Add(x); } }
            catch (EventLogException) { } catch (UnauthorizedAccessException) { }
        }

        /// What counts as a failure. A disk that somebody took out does not.
        public static List<Failure> Load(string file) { return All(file).FindAll(delegate(Failure f) { return !f.Out; }); }
        public static List<Failure> All(string file) { try { if (File.Exists(file)) return Store.Parsed<List<Failure>>(file, null) ?? new List<Failure>(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (Exception e) { Store.Bad(file, e); } return new List<Failure>(); }
        /// Adds what is new. Kept in our own file because Windows throws its old records away. Returns the new ones.
        public static List<Failure> Update(string file, string history, Func<string, Found> name, List<string> logs = null)
        {
            lock (writing) return Renew(file, history, name, logs);
        }
        static List<Failure> Renew(string file, string history, Func<string, Found> name, List<string> logs)
        {
            List<Failure> old = All(file), fresh = new List<Failure>(); DateTime since = DateTime.Now.AddDays(-60); bool wide = old.Exists(delegate(Failure f) { return f.Kind == "disk" && f.How == null || f.Kind == "blue" && f.Sub == null; }), better = wide; if (!wide) foreach (Failure f in old) if (f.When.AddDays(-1) > since) since = f.When.AddDays(-1);
            foreach (Failure f in Group(Read(since), name))
            {
                Failure was = old.Find(delegate(Failure o) { return o.Kind == f.Kind && Math.Abs((o.When - f.When).TotalSeconds) < 5; }); if (f.How == "ask" && old.FindAll(delegate(Failure o) { return o.How == "mine" && o.Code == f.Code; }).Count >= 2 && !old.Exists(delegate(Failure o) { return o.How == "fault" && o.Code == f.Code; })) f.How = "pulled"; // told twice, it is not asked again
                if (was != null) { if (f.Kind == "blue" && was.Sub == null) { was.Sub = f.Sub; was.Text = f.Text; During(was); better = true; } if (f.Kind == "disk" && was.How != "mine" && was.How != "fault" && was.How != f.How && (was.How == null || f.How != "lost")) { was.How = f.How; was.Title = f.Title; was.Text = f.Text; better = true; } continue; }
                During(f); Context(f, history); if (f.Before == null && logs != null && f.Kind != "disk") Older(f, logs); old.Add(f); if (!f.Out) fresh.Add(f); else better = true;
            }
            foreach (Failure f in old) if (f.Kind == "disk" && f.How == null) f.How = "lost"; else if (f.Kind == "blue" && f.Sub == null) f.Sub = "";
            string at = Path.GetDirectoryName(file); foreach (Failure f in old) if (f.Did == null && f.Kind != "disk" && (DateTime.Now - f.When).TotalDays < 7) { f.Did = Deeds.Near(at, f.When, f.Kind == "blue" || f.Kind == "black"); better = true; }
            if (fresh.Count > 0 || better || !File.Exists(file)) { old.Sort(delegate(Failure a, Failure b) { return b.When.CompareTo(a.When); }); if (old.Count > 400) old.RemoveRange(400, old.Count - 400); using (Store.Held(file)) { foreach (Failure n in All(file)) if (n.How == "mine" || n.How == "fault") foreach (Failure o in old) if (o.Kind == n.Kind && o.Time == n.Time) o.How = n.How; /* what the person answered in the window while the records of Windows were being read */ Store.Write(file, Store.Js().Serialize(old)); } } return fresh;
        }
        static void Older(Failure f, List<string> logs)
        {
            Usage.Reading r; if (!Usage.Near(logs, f.When, out r)) return; f.GpuTemp = r.Temp; f.Before = Lang.T("Logo antes, pelo registro do ThrottleStop: CPU a ") + r.Cpu + Lang.T(" °C, placa a ") + r.Temp + Lang.T(" °C e ") + r.Mhz + " MHz.";
        }
        /// Finds the match that was running and what the machine looked like in its last seconds.
        static void Context(Failure f, string history)
        {
            if (!Directory.Exists(history)) return; string best = null; DateTime start = DateTime.MinValue, s; string key, game = null;
            foreach (string x in Directory.GetFiles(history, "*.csv")) if (Recorder.Split(x, out s, out key) && s <= f.When && s > start) { start = s; best = x; game = key; }
            if (best == null) return; List<Moment> m = Recorder.Read(best); if (m.Count == 0) return; double at = (f.When - start).TotalSeconds; bool whole = f.Kind == "blue" || f.Kind == "black"; // those are only recorded after the restart
            if (at - m[m.Count - 1].At > (whole ? 900 : 60)) return; Moment last = null; foreach (Moment x in m) if (whole || x.At <= at + 5) last = x; if (last == null) return;
            if (f.Game == null) f.Game = game; f.Offset = (int)last.Offset; f.GpuTemp = (int)last.GpuTemp; f.Steady = last.Cap == GpuLimits.Steady && last.CpuLimit < .5; f.Before = Lang.T("Logo antes: CPU a ") + last.CpuTemp.ToString("0") + Lang.T(" °C, placa a ") + last.GpuTemp.ToString("0") + Lang.T(" °C e ") + last.GpuMhz.ToString("0") + " MHz, " + last.FreeGb.ToString("0.0", Lang.Culture) + Lang.T(" GB de RAM livre") + (last.Offset > 0 ? Lang.T(", undervolt de +") + last.Offset.ToString("0") + " MHz" : Lang.T(", placa sem ajuste")) + ".";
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
        public static Dictionary<string, Notes> Load(string path) { try { if (path != null && File.Exists(path)) return Store.Js().Deserialize<Dictionary<string, Notes>>(Store.Text(path)) ?? new Dictionary<string, Notes>(); } catch (Exception) { } return new Dictionary<string, Notes>(); }
        internal void Late() { if (file == null || !Store.Shut(file)) return; Dictionary<string, Notes> had = Load(file); if (Store.Shut(file)) return; foreach (KeyValuePair<string, Notes> x in had) { Notes n; if (x.Value == null || x.Value.Pairs == null) continue; if (!all.TryGetValue(x.Key, out n) || n == null || n.Pairs == null || n.Pairs.Count < x.Value.Pairs.Count) all[x.Key] = x.Value; } }
        public Notes Of(string key) { Notes n; if (key == null) return new Notes(); if (!all.TryGetValue(key, out n) || n == null) all[key] = n = new Notes(); if (n.Pairs == null) n.Pairs = new List<double>(); return n; }
        public void Begin(string key) { game = key; clock = earlier = miss = 0; on = Of(key).Pairs.Count % 2 == 0; fps.Clear(); }
        /// Whether the graphics chip may be held back right now. "fits" is false when there is nothing to compare: the
        /// menu, a scene where the graphics chip is the limit, or no frame counter.
        public bool Allow(double frames, bool fits, double seconds)
        {
            Notes n = Of(game); if (n.Verdict == "yes") return true; if (n.Verdict == "no" || n.Verdict == "same") return false; if (!fits || frames <= 0) { miss += seconds; if (miss > 8) { clock = 0; fps.Clear(); earlier = 0; } return on; } miss = 0; // a short dip does not spoil the block
            clock += seconds; if (clock > Settle) fps.Add(frames); if (clock < Block) return on;
            fps.Sort(); double middle = fps.Count == 0 ? 0 : fps[fps.Count / 2]; if (earlier > 0 && middle > 0 && earlierOn != on) { n.Pairs.Add(on ? Math.Log(middle / earlier) : Math.Log(earlier / middle)); Judge(n); if (file != null) Store.Write(file, Store.Js().Serialize(all)); earlier = 0; } else { earlier = middle; earlierOn = on; on = !on; } // the next pair starts with the side this one ended on: A B, B A, A B
            clock = 0; fps.Clear(); return on;
        }
        /// The balancer gave up on its own because the game lost frames. That counts as an answer too.
        public void Note(string key, double change) { Notes n = Of(key); if (n.Verdict != null) return; n.Pairs.Add(change); Judge(n); clock = earlier = 0; fps.Clear(); if (file != null) Store.Write(file, Store.Js().Serialize(all)); }
        public static void Judge(Notes n)
        {
            int k = n.Pairs.Count; if (k == 0) return; double mean = 0, var = 0; foreach (double p in n.Pairs) mean += p / k; foreach (double p in n.Pairs) var += (p - mean) * (p - mean); double error = k > 1 ? Math.Sqrt(var / (k - 1) / k) : 1; n.Gain = Math.Exp(mean) - 1;
            if (k < Least) return; if (mean > .01 && mean > Sure * error) n.Verdict = "yes"; else if (mean < -.01 && -mean > Sure * error) n.Verdict = "no"; else if (k >= Most) n.Verdict = "same";
        }
        public void Again(string key) { all.Remove(key ?? ""); if (file != null) Store.Write(file, Store.Js().Serialize(all)); if (key == game) Begin(key); }
    }

    /// One conclusion, with the numbers it came from.
    public sealed class Insight { public int Weight; public string Kind, Title, Text, About; } // About: what fell, for the drawing of the days: gpu, black or disk:F:

    /// Reads the memory and says what stands out. It only speaks when there is enough data, and says "costuma" or
    /// "junto com", not "por causa de", when two things merely happen together.
    public static class Insights
    {
        static readonly CultureInfo Br = Lang.Culture;
        static Insight Say(int weight, string kind, string title, string text, string about = null) { Insight i = new Insight(); i.About = about; i.Weight = weight; i.Kind = kind; i.Title = title; i.Text = text; return i; }
        static string Times(int n) { return n == 1 ? Lang.T("1 vez") : n + Lang.T(" vezes"); }
        /// The disk that a fall belongs to; "" when nothing says which, null when it is not one of a disk.
        internal static string Disk(Failure f, Dictionary<string, GameInfo> games) { if (!(f.Kind == "disk" && !f.Unsure || f.Kind == "game" && f.Code == "c0000006")) return null; string d = f.Kind == "disk" && f.Code != "" ? f.Code : ""; if (d == "" && f.Game != null && games.ContainsKey(f.Game) && games[f.Game].Path != null) d = games[f.Game].Path.Substring(0, 2); return d; }
        public static List<Insight> Find(List<Failure> failures, List<Session> sessions, Dictionary<string, List<Moment>> moments, Dictionary<string, Learner.Notes> learned, Dictionary<string, GameInfo> games, DateTime now)
        {
            List<Insight> l = new List<Insight>(); List<Failure> month = failures.FindAll(delegate(Failure f) { return (now - f.When).TotalDays <= 30 && f.When <= now; });
            int stock = Failures.Stock(failures, 30, now), week = Failures.Stock(failures, 7, now), shifted = month.FindAll(delegate(Failure f) { return f.Graphics && f.Offset > 0; }).Count, blue = month.FindAll(delegate(Failure f) { return f.Graphics && f.Kind == "blue"; }).Count;
            if (stock >= 2) l.Add(Say(100, "bad", Lang.T("A placa de vídeo caiu ") + Times(stock) + Lang.T(" em 30 dias"), (blue > 0 ? Lang.T("Em ") + blue + Lang.T(" delas o computador inteiro parou com tela azul. ") : "") + Lang.T("Ela estava sem nenhum ajuste, então a causa vem de antes do Box Box: driver, energia ou a própria placa. ") + (week > 0 ? Lang.T("Comece reinstalando o driver da NVIDIA com a opção de instalação limpa. Se continuar, teste outra versão e procure a assistência.") : Lang.T("Não aconteceu nos últimos 7 dias.")), "gpu"));
            if (shifted > 0) l.Add(Say(98, "bad", Lang.T("A placa caiu ") + Times(shifted) + Lang.T(" com undervolt"), Lang.T("O Box Box baixa o valor a cada queda. Se repetir, deixe a placa no original.")));
            Dictionary<string, int> disks = new Dictionary<string, int>(), took = new Dictionary<string, int>(); foreach (Failure f in month) { string d = Disk(f, games); if (d == null) continue; int n; disks.TryGetValue(d, out n); disks[d] = n + 1; if (f.Name != null) { took.TryGetValue(d, out n); took[d] = n + 1; } }
            foreach (KeyValuePair<string, int> d in disks) if (d.Key != "" && d.Value >= 2) l.Add(Say(95, "bad", Lang.T("O disco ") + d.Key + Lang.T(" parou de responder ") + Times(d.Value) + Lang.T(" em 30 dias"), (took.ContainsKey(d.Key) ? Lang.T("Em ") + took[d.Key] + Lang.T(" delas um jogo fechou junto. ") : "") + Lang.T("As vezes em que ele foi tirado não entram nesta conta. Troque o cabo, use outra porta USB direto no computador e faça uma cópia do que for importante."), "disk:" + d.Key));
            int black = month.FindAll(delegate(Failure f) { return f.Kind == "black"; }).Count; if (black >= 2) l.Add(Say(70, "warn", Lang.T("O computador apagou sem aviso ") + Times(black), Lang.T("O Windows não registrou o motivo. Vale lembrar se foi tela preta, bateria ou o botão segurado."), "black"));
            foreach (string key in Keys(sessions))
            {
                List<Session> of = sessions.FindAll(delegate(Session s) { return s.Id == key; }); string name = of[0].Title(); List<Moment> m; if (moments == null || !moments.TryGetValue(key, out m)) m = new List<Moment>();
                List<Moment> played = m.FindAll(delegate(Moment x) { return x.Fps > 10; }); Compare(l, name, played); Trend(l, name, of);
                Learner.Notes n; if (learned != null && learned.TryGetValue(key, out n) && n != null && n.Verdict != null) l.Add(Say(80, n.Verdict == "yes" ? "good" : "info", n.Verdict == "yes" ? Lang.T("Dar calor à CPU rende ") + n.Gain.ToString("+0.0%", Br) + Lang.T(" de FPS em ") + name : Lang.T("Segurar a placa não ajuda em ") + name, n.Verdict == "yes" ? Lang.T("Medido em ") + n.Pairs.Count + Lang.T(" comparações seguidas. O Box Box passou a usar sempre.") : Lang.T("Medido em ") + (n.Pairs == null ? 0 : n.Pairs.Count) + Lang.T(" comparações. O Box Box deixou a placa livre.")));
            }
            foreach (Gain.Found f in Gain.Find(sessions, null)) if (f.State == "more" || f.State == "less") l.Add(Say(76, f.State == "more" ? "good" : "warn", Gain.Title(f), Gain.Text(f)));
            l.Sort(delegate(Insight a, Insight b) { return b.Weight.CompareTo(a.Weight); }); return l;
        }
        static List<string> Keys(List<Session> s) { List<string> k = new List<string>(); foreach (Session x in s) if (x.Id != null && !k.Contains(x.Id)) k.Add(x.Id); return k; }
        static double Middle(List<Moment> m, Func<Moment, double> f) { List<double> v = new List<double>(); foreach (Moment x in m) v.Add(f(x)); v.Sort(); return v.Count == 0 ? 0 : v[v.Count / 2]; }
        static void Compare(List<Insight> l, string name, List<Moment> m)
        {
            List<Moment> hot = m.FindAll(delegate(Moment x) { return x.GpuTemp >= 80 && x.CpuTemp >= 92 && x.CpuMhz > 0; }), cool = m.FindAll(delegate(Moment x) { return x.GpuTemp > 40 && x.GpuTemp <= 74 && x.CpuTemp >= 92 && x.CpuMhz > 0; });
            if (hot.Count >= 120 && cool.Count >= 120) { double a = Middle(hot, delegate(Moment x) { return x.CpuMhz; }), b = Middle(cool, delegate(Moment x) { return x.CpuMhz; }); if (b > a * 1.05) l.Add(Say(55, "info", Lang.T("Placa fria costuma vir com CPU mais rápida em ") + name, Lang.T("Com a placa até 74 °C, a CPU fica em ") + (b / 1000).ToString("0.0", Br) + Lang.T(" GHz. A partir de 80 °C, em ") + (a / 1000).ToString("0.0", Br) + " GHz.")); }
        }
        static void Trend(List<Insight> l, string name, List<Session> of)
        {
            List<Session> s = of.FindAll(delegate(Session x) { return x.Seconds >= 600; }); if (s.Count < 6) return; double newFps = 0, oldFps = 0, newHeat = 0, oldHeat = 0; int a = 0, b = 0; // newest first
            for (int i = 0; i < s.Count && i < 9; i++) if (i < 3) { newFps += s[i].Fps; newHeat += s[i].GpuTemp; a++; } else { oldFps += s[i].Fps; oldHeat += s[i].GpuTemp; b++; } newFps /= a; oldFps /= b; newHeat /= a; oldHeat /= b;
            if (newHeat - oldHeat >= 5) l.Add(Say(66, "warn", name + Lang.T(" está esquentando mais que antes"), Lang.T("A placa subiu de ") + oldHeat.ToString("0") + Lang.T(" para ") + newHeat.ToString("0") + Lang.T(" °C nas últimas 3 partidas. Pode ser o ambiente, a mesa ou poeira nas ventoinhas.")));
            if (oldFps > 20 && newFps < oldFps * .88) l.Add(Say(64, "warn", name + Lang.T(" perdeu FPS"), Lang.T("Foi de ") + oldFps.ToString("0") + Lang.T(" para ") + newFps.ToString("0") + Lang.T(" nas últimas 3 partidas. Vale conferir atualização do jogo, do driver ou mudança de gráficos.")));
        }
    }
}
