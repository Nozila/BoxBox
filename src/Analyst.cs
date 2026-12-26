using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Cerne
{
    /// One graphics option as the game itself wrote it down.
    public sealed class Option
    {
        public string Id, Name, Now, Role; public double Value; // Role: hz, limit, sync, scale, texture, raw (never shown), or who pays for it: cpu, gpu, both; empty = only shown
        public Option(string id, string name, string now, string role, double value) { Id = id; Name = name; Now = now; Role = role; Value = value; }
    }

    /// Reads the options of a game from its own file. Never writes. Three formats: every game made with Unreal, Battlefield
    /// and Overwatch. Any other game simply has no list, and the program says so.
    public sealed class GameFile
    {
        public const string Others = "Outros ajustes"; public string Path; public List<Option> Options = new List<Option>(); static readonly CultureInfo In = CultureInfo.InvariantCulture;
        public Option Find(string role) { return Options.Find(delegate(Option o) { return o.Role == role; }); }
        public Dictionary<string, string> Snapshot() { Dictionary<string, string> d = new Dictionary<string, string>(); foreach (Option o in Options) d[o.Name] = o.Now; return d; }
        static string Level(double v) { string[] n = { "Baixo", "Médio", "Alto", "Épico", "Cinematográfico" }; return v >= 0 && v < n.Length && v == Math.Floor(v) ? n[(int)v] : v.ToString(In); }
        static readonly string[][] Unreal = { new string[] { "sg.ShadowQuality", "Sombras", "both" }, new string[] { "sg.ViewDistanceQuality", "Distância de visão", "cpu" }, new string[] { "sg.FoliageQuality", "Vegetação", "both" }, new string[] { "sg.EffectsQuality", "Efeitos", "both" }, new string[] { "sg.GlobalIlluminationQuality", "Iluminação global", "gpu" }, new string[] { "sg.ReflectionQuality", "Reflexos", "gpu" }, new string[] { "sg.PostProcessQuality", "Pós-processamento", "gpu" }, new string[] { "sg.ShadingQuality", "Materiais", "gpu" }, new string[] { "sg.AntiAliasingQuality", "Suavização de bordas", "gpu" }, new string[] { "sg.TextureQuality", "Texturas", "texture" } };
        static readonly string[][] Frostbite = { new string[] { "MeshQuality", "Detalhe dos objetos", "cpu" }, new string[] { "LocalLightShadowQuality", "Sombras de luzes", "both" }, new string[] { "ShadowQuality", "Sombras", "both" }, new string[] { "TerrainQuality", "Terreno", "both" }, new string[] { "UndergrowthQuality", "Vegetação", "both" }, new string[] { "EffectsQuality", "Efeitos", "both" }, new string[] { "LightingQuality", "Iluminação", "gpu" }, new string[] { "ReflectionQuality", "Reflexos", "gpu" }, new string[] { "PostProcessQuality", "Pós-processamento", "gpu" }, new string[] { "VolumetricQuality", "Névoa e fumaça", "gpu" }, new string[] { "TextureQuality", "Texturas", "texture" } };
        static readonly string[][] Blizzard = { new string[] { "DirectionalShadowDetail", "Sombras", "both" }, new string[] { "ModelQuality", "Detalhe dos modelos", "cpu" }, new string[] { "EffectsQuality", "Efeitos", "both" }, new string[] { "LightQuality", "Iluminação", "gpu" }, new string[] { "LocalFogDetail", "Névoa", "gpu" }, new string[] { "SSAODetail", "Oclusão de ambiente", "gpu" }, new string[] { "RefractionDetail", "Refração", "gpu" }, new string[] { "TextureDetail", "Texturas", "texture" } };

        /// part: "Campanha" or "Online" for games that keep one file for each.
        public static GameFile Read(string exe, string part_)
        {
            if (string.IsNullOrEmpty(exe)) return null; string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), name = System.IO.Path.GetFileName(exe).ToLowerInvariant(); try
            {
                if (name == "bf6.exe") { string dir = System.IO.Path.Combine(docs, @"Battlefield 6\settings"); if (!Directory.Exists(dir)) return null; string part = (part_ ?? Library.PartOf(exe)) == "Campanha" ? "bf6sp_profile" : "bf6mp_profile", best = null; foreach (string f in Directory.GetFiles(dir, "PROFSAVE*", SearchOption.AllDirectories)) if (f.EndsWith(part, StringComparison.OrdinalIgnoreCase) && (best == null || File.GetLastWriteTime(f) > File.GetLastWriteTime(best))) best = f; return best == null ? null : Parse(best, "frostbite", File.ReadAllLines(best)); }
                if (name == "overwatch.exe") { string f = System.IO.Path.Combine(docs, @"Overwatch\Settings\Settings_v0.ini"); return File.Exists(f) ? Parse(f, "blizzard", File.ReadAllLines(f)) : null; }
                Match m = Regex.Match(exe, @"\\([^\\]+)\\Binaries\\Win(?:64|GDK)\\", RegexOptions.IgnoreCase); if (!m.Success) return null; string newest = null; foreach (string root in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), exe.Substring(0, m.Index) }) foreach (string kind in new string[] { "Windows", "WindowsClient", "WindowsNoEditor" }) { string f = System.IO.Path.Combine(root, m.Groups[1].Value, @"Saved\Config", kind, "GameUserSettings.ini"); if (File.Exists(f) && (newest == null || File.GetLastWriteTime(f) > File.GetLastWriteTime(newest))) newest = f; } return newest == null ? null : Parse(newest, "unreal", File.ReadAllLines(newest));
            }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; }
        }
        internal static GameFile Parse(string path, string kind, string[] lines)
        {
            GameFile g = new GameFile(); g.Path = path; Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); bool inside = true;
            foreach (string raw in lines) { string l = raw.Trim(); if (l.StartsWith("[")) { inside = kind != "blizzard" || l.StartsWith("[Render."); continue; } if (!inside) continue; int cut = kind == "frostbite" ? l.IndexOf(' ') : l.IndexOf('='); if (cut <= 0) continue; string k = l.Substring(0, cut).Trim(), v = l.Substring(cut + 1).Trim().Trim('"'); if (kind == "frostbite") { if (!k.StartsWith("GstRender.")) continue; k = k.Substring(10); } else if (kind == "unreal" && k.StartsWith("sg.") && k.IndexOf('_') > 0) k = k.Substring(0, k.IndexOf('_')); d[k] = v; }
            Func<string, double> num = delegate(string k) { string v; double n; return d.TryGetValue(k, out v) ? v.Equals("true", StringComparison.OrdinalIgnoreCase) ? 1 : v.Equals("false", StringComparison.OrdinalIgnoreCase) ? 0 : double.TryParse(v, NumberStyles.Float, In, out n) ? n : -1 : -1; }; Action<string, string, string, string, double> add = delegate(string id, string name, string now, string role, double v) { g.Options.Add(new Option(id, name, now, role, v)); };
            double wide = num(kind == "unreal" ? "ResolutionSizeX" : kind == "frostbite" ? "ResolutionWidth" : "FullScreenWidth"), high = num(kind == "unreal" ? "ResolutionSizeY" : kind == "frostbite" ? "ResolutionHeight" : "FullScreenHeight"); if (wide > 0 && high > 0) add("res", "Resolução", wide + " x " + high, "", high);
            double hz = kind == "frostbite" ? num("ResolutionHertz") : kind == "blizzard" ? num("FullScreenRefresh") : -1; if (hz > 20) add("hz", "Taxa de atualização", Math.Round(hz) + " Hz", "hz", Math.Round(hz));
            double limit = kind == "frostbite" ? num("FrameRateLimiterEnable") == 1 ? num("FrameRateLimit") : 0 : kind == "blizzard" ? num("UseCustomFrameRates") == 1 ? num("FrameRateCap") : 0 : num("FrameRateLimit"); if (limit >= 0) add("limit", "Limite de FPS", limit > 0 ? Math.Round(limit) + "" : "Sem limite", "limit", Math.Round(limit));
            double sync = kind == "frostbite" ? num("VSyncMode") : num(kind == "unreal" ? "bUseVSync" : "VerticalSyncEnabled"); if (sync >= 0) add("sync", "V-Sync", sync > 0 ? "Ligado" : "Desligado", "sync", sync);
            double scale = kind == "unreal" ? num("sg.ResolutionQuality") : kind == "frostbite" ? num("NvidiaUpscalingTechnique") == 0 ? num("FixedResolutionScale") : -1 : num("UseCustomWorldScale") == 1 ? num("MaxWorldScale") : -1; if (scale > 0 && scale <= 200) add("scale", "Escala da imagem", Math.Round(scale) + "%", "scale", Math.Round(scale));
            int rest = 17; List<string> names = new List<string>(d.Keys); names.Sort(StringComparer.Ordinal); foreach (string k in names) if (kind == "unreal" ? k.StartsWith("sg.") || Regex.IsMatch(k, "DLSS|FSR|XeSS|FrameGen|RayTrac|Upscal|Quality", RegexOptions.IgnoreCase) : !k.StartsWith("ShaderBundle") && !k.StartsWith("HUD")) { bool shown = false; foreach (string[] q in kind == "unreal" ? Unreal : kind == "frostbite" ? Frostbite : Blizzard) if (q[0] == k) shown = true; if (!shown && !(k.StartsWith("Resolution") || k.Contains("FrameRate") || k.Contains("Sync") || k.Contains("Width") || k.Contains("Height") || k.Contains("ResolutionScale") || k.Contains("WorldScale") || k == "sg.ResolutionQuality")) foreach (char x in k + "=" + d[k]) rest = unchecked(rest * 31 + x); }
            foreach (string[] q in kind == "unreal" ? Unreal : kind == "frostbite" ? Frostbite : Blizzard) { double v = num(q[0]); if (v >= 0) add(q[0], q[1], kind == "unreal" ? Level(v) : "Nível " + v.ToString(In), q[2], v); } if (g.Options.Count < 3) return null; add("rest", Others, rest.ToString(In), "raw", 0); return g; // only a fingerprint: tells that something else changed, not what
        }
        /// What is different between two snapshots, in words.
        public static List<string> Diff(Dictionary<string, string> old, Dictionary<string, string> now) { List<string> l = new List<string>(); if (old == null || now == null) return l; foreach (KeyValuePair<string, string> n in now) { string o; if (old.TryGetValue(n.Key, out o) && o != n.Value) l.Add(n.Key + ": " + o + " → " + n.Value); } return l; }
    }

    /// One conclusion, with the numbers behind it, how sure it is and what can be done about it.
    public sealed class Finding { public string Id, Kind, Title, Text, Proof, Sure, Label, Act, Game; public double Weight; } // Sure: Medido or Estimativa; Kind: bad, warn, good, info
    /// Something that cannot be said yet, and how much is missing.
    public sealed class Need { public string Name; public double Have, Want; public string Unit; }
    /// What changing one option was worth on this very computer.
    public sealed class Effect { public string Name, From, To; public double Gain; public bool Real; }
    /// One option of the game that is worth touching.
    public sealed class Lever { public string Name, Now, To, Why, Sure; }

    /// What is known about the machine, measured and not looked up.
    public sealed class Facts
    {
        public int Hz; public double Best, VideoTotal = -1, RamTotal = -1; public bool Laptop = true; // Best: highest clock the graphics chip has kept here, MHz
        /// Work really done by the graphics chip, 0 to 1. The use percentage alone says how busy it is at whatever clock it chose.
        public static double Load(double use, double mhz, double best) { return use < 0 || mhz <= 0 || best < 300 ? -1 : Math.Min(1, use / 100 * mhz / best); }
        public static double BestOf(IEnumerable<List<Moment>> matches, Usage u) { double b = 0; foreach (List<Moment> l in matches) foreach (Moment m in l) if (m.GpuUse >= 60) b = Math.Max(b, m.GpuMhz); if (u != null) foreach (Day d in u.Days.Values) if (d != null && d.Seconds >= 600) b = Math.Max(b, d.Clock / d.Seconds); return b; }
    }

    /// Everything that can be concluded about one game from its recorded matches.
    public sealed class Report
    {
        public string Key; public int Matches, Cap, Goal; public double Minutes, Held, Cpu, Core, Gpu, Free, Fps, Low, Jerks, Reach, Load = -1, VideoPeak = -1, LeastRam = -1, CpuTemp = -1, GpuTemp = -1, CpuMhz = -1, GpuWatts = -1, CpuWatts = -1;
        public int[] Bars = new int[0]; public double From, Step; public List<Finding> Findings = new List<Finding>(); public List<Need> Needs = new List<Need>(); public List<Lever> Levers = new List<Lever>(); public List<Effect> Effects = new List<Effect>(); public GameFile File;
        /// lock, cpu, gpu or "" when nothing dominates.
        public string Main { get { double c = Cpu + Core; return Held >= .4 && Held >= c && Held >= Gpu ? "lock" : c >= .4 && c >= Gpu ? "cpu" : Gpu >= .4 ? "gpu" : ""; } }
        public string Headline { get { return Minutes < 3 ? "Ainda sei pouco sobre este jogo" : Main == "lock" ? "Preso em " + Cap + " FPS por um limite" : Main == "cpu" ? "O processador segura este jogo" : Main == "gpu" ? "A placa de vídeo segura este jogo" : "Nada segura este jogo o tempo todo"; } }
    }

    public static class Analyst
    {
        static readonly CultureInfo Br = new CultureInfo("pt-BR"); const int Window = 2600; // about four hours of readings
        static string P(double share) { return (share * 100).ToString("0", Br) + "%"; }
        static string N(double v, string f) { return v.ToString(f, Br); }
        static double Mid(List<double> l) { if (l.Count == 0) return -1; List<double> c = new List<double>(l); c.Sort(); return c[c.Count / 2]; }
        static List<double> Take(List<Moment> m, Func<Moment, double> f) { List<double> l = new List<double>(); foreach (Moment x in m) { double v = f(x); if (v >= 0) l.Add(v); } return l; }
        static double Mean(List<double> l) { double s = 0; foreach (double v in l) s += v / l.Count; return l.Count == 0 ? -1 : s; }

        /// The rate the game was held at: it sat on it a good part of the time and never went past it. 0 when it ran free.
        public static int CapOf(List<Moment> m)
        {
            if (m.Count < 24) return 0; foreach (int f in new int[] { 30, 40, 45, 48, 50, 60, 72, 75, 90, 100, 120, 138, 141, 144, 158, 162, 165, 225, 237, 240 }) { int on = 0, past = 0; foreach (Moment x in m) { if (Math.Abs(x.Fps - f) <= f * .016) on++; if (x.Fps > f * 1.03) past++; } if (on >= m.Count * .35 && past <= m.Count * .02) return f; } return 0;
        }
        /// lock, cpu, core, gpu or "" for five seconds of play.
        public static string Who(Moment x, int cap)
        {
            if (cap > 0 && x.Fps >= cap * .975) return "lock"; if (x.GpuLimit >= .5) return "gpu"; if (x.CpuLimit >= .5) return "cpu"; if (x.Core >= 95 && x.GpuUse >= 0 && x.GpuUse < 90) return "core"; return "";
        }
        /// A match recorded before the lock was recognized gets its shares counted again from its own file.
        public static void Recount(Session s, List<Moment> all) { List<Moment> m = all.FindAll(delegate(Moment x) { return x.Fps > 10; }); int cap = CapOf(m); if (cap == 0 || s.Lock > 0) return; double on = 0, c = 0, g = 0; foreach (Moment x in m) { string w = Who(x, cap); if (w == "lock") on++; else if (w == "gpu") g++; else if (w != "") c++; } s.Lock = on / m.Count; s.CpuLimit = c / m.Count; s.GpuLimit = g / m.Count; s.LockedAt = cap; }
        /// Whether two shares differ by more than chance. a out of n against b out of m.
        public static bool Apart(int a, int n, int b, int m) { if (n < 40 || m < 40) return false; double x = a / (double)n, y = b / (double)m, p = (a + b) / (double)(n + m), e = Math.Sqrt(p * (1 - p) * (1.0 / n + 1.0 / m)); return e > 0 && Math.Abs(x - y) > 3.3 * e; }
        /// Slope of log y over log x, and how many times bigger it is than its own error.
        public static double Slope(List<double> x, List<double> y, out double sure)
        {
            sure = 0; int n = x.Count; if (n < 30) return 0; double mx = 0, my = 0, xx = 0, xy = 0, r = 0; for (int i = 0; i < n; i++) { mx += Math.Log(x[i]) / n; my += Math.Log(y[i]) / n; } for (int i = 0; i < n; i++) { double a = Math.Log(x[i]) - mx; xx += a * a; xy += a * (Math.Log(y[i]) - my); } if (xx < 1e-6) return 0; double b = xy / xx;
            for (int i = 0; i < n; i++) { double e = Math.Log(y[i]) - my - b * (Math.Log(x[i]) - mx); r += e * e; } double error = Math.Sqrt(r / (n - 2) / xx); sure = error <= 0 ? 0 : b / error / 2.2; return b; // neighbouring readings resemble each other, so the error counts more than double
        }

        /// matches: newest first. asked: goal chosen by the user, 0 = automatic. driver: limit set in NVIDIA's driver, 0 = none.
        public static Report Make(string key, string name, List<List<Moment>> matches, Facts facts, GameFile file, List<Test> tests, int asked, int driver)
        {
            Report r = new Report(); r.Key = key; r.File = file; List<Moment> m = new List<Moment>(); List<List<Moment>> kept = new List<List<Moment>>(); foreach (List<Moment> l in matches) { if (m.Count > Window) break; List<Moment> p = l.FindAll(delegate(Moment x) { return x.Fps > 10 && x.At > 30; }); if (p.Count < 6) continue; m.AddRange(p); kept.Add(p); } r.Matches = kept.Count;
            for (int i = 0; i < kept.Count; i++) for (int j = 0; j < kept[i].Count; j++) r.Minutes += j == 0 ? .1 : Math.Min(.2, Math.Max(0, kept[i][j].At - kept[i][j - 1].At) / 60); r.Goal = asked > 0 ? asked : Goal(key, facts.Hz); r.Effects = Measure(tests); if (m.Count == 0) { Wants(r, 0, 0); return r; }
            r.Cap = kept.Count > 0 ? CapOf(kept[0].Count >= 60 ? kept[0] : m) : 0; double fps = 0, share = 1.0 / m.Count; int jerks = 0; foreach (List<Moment> l in kept) { int cap = CapOf(l); foreach (Moment x in l) { string w = Who(x, cap); if (w == "lock") r.Held += share; else if (w == "cpu") r.Cpu += share; else if (w == "core") r.Core += share; else if (w == "gpu") r.Gpu += share; else r.Free += share; } }
            List<double> loads = new List<double>(); foreach (Moment x in m) { fps += x.Fps * share; if (x.Fps >= r.Goal * .97) r.Reach += share; r.Jerks += x.Stutters; if (x.Stutters > 0) jerks++; double load = Facts.Load(x.GpuUse, x.GpuMhz, facts.Best); if (load >= 0) loads.Add(load); r.VideoPeak = Math.Max(r.VideoPeak, x.Video); if (x.FreeGb > 0) r.LeastRam = r.LeastRam < 0 ? x.FreeGb : Math.Min(r.LeastRam, x.FreeGb); }
            r.Fps = fps; r.Jerks /= Math.Max(1, r.Minutes); r.Low = Mean(Take(m, delegate(Moment x) { return x.Low > 0 ? x.Low : -1; })); r.Load = Mean(loads); r.CpuTemp = Mean(Take(m, delegate(Moment x) { return x.CpuTemp; })); r.GpuTemp = Mean(Take(m, delegate(Moment x) { return x.GpuTemp; })); r.CpuMhz = Mean(Take(m, delegate(Moment x) { return x.CpuMhz; })); r.CpuWatts = Mean(Take(m, delegate(Moment x) { return x.CpuWatts; })); r.GpuWatts = Mean(Take(m, delegate(Moment x) { return x.GpuWatts; })); Bars(r, m);
            string proof = N(Math.Max(1, r.Minutes), "0") + " min em " + r.Matches + (r.Matches == 1 ? " partida" : " partidas"); Action<double, string, string, string, string, string, string, string> say = delegate(double weight, string id, string kind, string sure, string title, string text, string label, string act) { Finding f = new Finding(); f.Weight = weight; f.Id = id; f.Kind = kind; f.Sure = sure; f.Title = title; f.Text = text; f.Label = label; f.Act = act; f.Proof = proof; f.Game = key; r.Findings.Add(f); };
            bool enough = r.Minutes >= 5; string main = r.Main; if (enough && main == "lock") Lock(r, facts, driver, say); if (enough && main != "lock" && r.Goal > 0) Aim(r, facts, say);
            if (enough && r.Load >= 0 && r.Load < .72 && main != "gpu" && (main == "cpu" || r.Goal <= r.Cap * 1.05)) say(48, "room", "info", "Medido", "Sobra placa para melhorar a imagem", "Ela usou em média " + P(r.Load) + " da força que já mostrou neste computador. Ajustes que só pesam na placa, como resolução e reflexos, podem subir quase sem mexer no FPS.", null, null);
            Shortage(r, m, facts, say); Heat(r, m, kept, facts, say); r.Findings.Sort(delegate(Finding a, Finding b) { return b.Weight.CompareTo(a.Weight); }); Pull(r, facts); List<Moment> loose = Loose(kept); Wants(r, loose.Count, m.Count); return r;
        }
        /// 60 for stories, the rate of the screen for games where reaction decides.
        public static int Goal(string key, int hz) { foreach (string k in Fast) if ((key ?? "").Contains(k)) return Math.Max(60, hz); return 60; }
        static readonly string[] Fast = { "battlefield", "overwatch", "counter", "valorant", "league", "fortnite", "apex", "rainbow", "call-of-duty", "warzone", "rocket", "dota", "the-finals", "marvel-rivals", "deadlock", "pubg" }; // only the starting point: the goal can be changed on each game
        static void Bars(Report r, List<Moment> m)
        {
            List<double> f = Take(m, delegate(Moment x) { return x.Fps; }); f.Sort(); double low = f[(int)(f.Count * .005)], high = f[(int)((f.Count - 1) * .998)]; if (high - low < 12) { double c = (high + low) / 2; low = Math.Max(0, c - 8); high = c + 8; } r.Step = Math.Max(1, Math.Ceiling((high - low) / 30)); r.From = Math.Floor(low / r.Step) * r.Step; r.Bars = new int[(int)Math.Min(40, Math.Ceiling((high - r.From) / r.Step) + 1)]; foreach (double v in f) { int i = (int)((v - r.From) / r.Step); if (i >= 0 && i < r.Bars.Length) r.Bars[i]++; }
        }
        static void Lock(Report r, Facts facts, int driver, Action<double, string, string, string, string, string, string, string> say)
        {
            string where = "O FPS encostou em " + r.Cap + " em " + P(r.Held) + " do tempo e não passou disso."; bool more = r.Goal > r.Cap * 1.08; Option hz = r.File == null ? null : r.File.Find("hz"), limit = r.File == null ? null : r.File.Find("limit"), sync = r.File == null ? null : r.File.Find("sync"); if (!more) { say(40, "lock", "good", "Medido", "Estável em " + r.Cap + " FPS, na sua meta", where, null, null); return; }
            string why = driver > 0 && Math.Abs(driver - r.Cap) <= 1 ? "O limite está no driver da NVIDIA, mais abaixo nesta página." : limit != null && limit.Value > 0 && Math.Abs(limit.Value - r.Cap) <= 1 ? "O limite de FPS do próprio jogo está em " + limit.Now + "." : hz != null && Math.Abs(hz.Value - r.Cap) <= 1 && facts.Hz > hz.Value * 1.1 ? "O arquivo do jogo está em " + hz.Now + ", e a sua tela vai a " + facts.Hz + ". Mude a taxa de atualização nas opções de vídeo." : sync != null && sync.Value > 0 ? "O V-Sync do jogo está ligado. Desligue para testar." : "A causa pode ser o limite de FPS do jogo, o V-Sync ou o driver.";
            string room = r.Load > 0 && r.Load < .92 ? " A placa usou " + P(r.Load) + " da força dela, então teria espaço para uns " + N(Math.Min(r.Fps / r.Load, Math.Max(facts.Hz, r.Cap)), "0") + " FPS. O processador só dá para saber soltando o limite." : ""; say(90, "lock", "warn", "Medido", "O jogo está preso em " + r.Cap + " FPS", where + " " + why + room, "Medir antes e depois", "bench");
        }
        static void Aim(Report r, Facts facts, Action<double, string, string, string, string, string, string, string> say)
        {
            if (r.Reach >= .85) { say(38, "goal", "good", "Medido", "Você chega na meta de " + r.Goal + " FPS", "Ficou nela ou acima em " + P(r.Reach) + " do tempo, com média de " + N(r.Fps, "0") + ".", null, null); return; } double miss = 1 - r.Fps / r.Goal; string start = "A média foi " + N(r.Fps, "0") + " FPS, e a meta de " + r.Goal + " foi alcançada em " + P(r.Reach) + " do tempo. ";
            if (r.Main == "gpu") say(70, "goal", "warn", miss > .02 ? "Estimativa" : "Medido", "A placa é o que separa você dos " + r.Goal + " FPS", start + (miss > .02 ? "Ela precisa de " + P(miss) + " menos trabalho por quadro. Uma escala de imagem perto de " + N(Math.Round(Math.Sqrt(r.Fps / r.Goal) * 20) * 5, "0") + "% faria isso, se o custo cair junto com o número de pontos." : "Falta pouco: um ajuste abaixo deve bastar."), "Testar um ajuste", "bench");
            else if (r.Main == "cpu") say(70, "goal", "warn", "Medido", "O processador é o que separa você dos " + r.Goal + " FPS", start + "Ele segurou o jogo em " + P(r.Cpu + r.Core) + " do tempo" + (r.Cpu >= r.Core ? ", no teto de temperatura" : ", com um núcleo cheio e a placa sobrando") + ". Baixar a resolução não muda isso.", "Testar um ajuste", "bench");
            else say(52, "goal", "info", "Medido", "A meta de " + r.Goal + " FPS fica fora de alcance em alguns trechos", start + "Nenhuma peça segurou o jogo a maior parte do tempo.", null, null);
        }
        /// Stutters set side by side with what was short at that moment.
        static void Shortage(Report r, List<Moment> m, Facts facts, Action<double, string, string, string, string, string, string, string> say)
        {
            foreach (string what in new string[] { "video", "ram" })
            {
                bool video = what == "video"; List<Moment> known = m.FindAll(delegate(Moment x) { return video ? x.Video > 0 && facts.VideoTotal > 0 : x.FreeGb > 0; }); if (known.Count < 80) continue; double edge = video ? facts.VideoTotal * .94 : Mid(Take(known, delegate(Moment x) { return x.FreeGb; })); if (!video && edge > 4) continue;
                List<Moment> tight = known.FindAll(delegate(Moment x) { return video ? x.Video >= edge : x.FreeGb < edge; }), roomy = known.FindAll(delegate(Moment x) { return video ? x.Video < edge : x.FreeGb >= edge; }); int a = tight.FindAll(delegate(Moment x) { return x.Stutters > 0; }).Count, b = roomy.FindAll(delegate(Moment x) { return x.Stutters > 0; }).Count; double pa = tight.Count == 0 ? 0 : a / (double)tight.Count, pb = roomy.Count == 0 ? 0 : b / (double)roomy.Count;
                if (Apart(a, tight.Count, b, roomy.Count) && pa > pb * 1.5) say(80, what, "warn", "Medido", video ? "Os engasgos vêm junto com a memória de vídeo cheia" : "Os engasgos vêm junto com pouca RAM", "Houve engasgo em " + P(pa) + " dos trechos com " + (video ? "a memória de vídeo quase cheia" : "menos de " + N(edge, "0.0") + " GB livres") + ", contra " + P(pb) + " nos outros. " + (video ? "Texturas um nível abaixo aliviam." : "Fechar programas antes de jogar deve ajudar."), video ? null : "Ver o que ocupa", video ? null : "health");
                else if (video && tight.Count > known.Count * .5) say(54, what, "warn", "Medido", "A memória de vídeo fica quase cheia", "Passou de " + N(edge, "0.0") + " dos " + N(facts.VideoTotal, "0.0") + " GB em " + P(tight.Count / (double)known.Count) + " do tempo. Ainda não vi mais engasgos por causa disso, então não suba as texturas.", null, null);
            }
            if (r.Minutes >= 10 && r.Jerks >= 3) say(60, "jerks", "warn", "Medido", N(r.Jerks, "0") + " engasgos por minuto", "Conto como engasgo o quadro que passa de 25 ms e leva 2,5 vezes mais que o normal da hora.", "Gravar para ver onde", "bench");
        }
        static List<Moment> Loose(List<List<Moment>> kept) { List<Moment> l = new List<Moment>(); foreach (List<Moment> k in kept) { int cap = CapOf(k); foreach (Moment x in k) { string w = Who(x, cap); if ((w == "cpu" || w == "core") && x.CpuMhz > 500) l.Add(x); } } return l; }
        static void Heat(Report r, List<Moment> m, List<List<Moment>> kept, Facts facts, Action<double, string, string, string, string, string, string, string> say)
        {
            List<Moment> loose = Loose(kept); double sure, b = Slope(Take(loose, delegate(Moment x) { return x.CpuMhz; }), Take(loose, delegate(Moment x) { return x.Fps; }), out sure); if (loose.Count >= 80 && sure > 3 && b > .15) { double mhz = Mean(Take(loose, delegate(Moment x) { return x.CpuMhz; })), fps = Mean(Take(loose, delegate(Moment x) { return x.Fps; })); say(58, "clock", "info", "Medido", "Aqui, cada 100 MHz do processador vale " + N(fps * b * 100 / mhz, "0.0") + " FPS", "Quando ele é o limite, FPS e clock sobem e descem juntos. Ganhar clock significa tirar calor: ventoinhas no máximo ou menos carga na placa.", facts.Laptop ? "Ajustar ventoinhas" : null, facts.Laptop ? "machine" : null); }
            // The same match, before and after everything warmed up.
            double drop = 0, slower = 0; int n = 0; foreach (List<Moment> k in kept) { if (CapOf(k) > 0) continue; List<Moment> early = k.FindAll(delegate(Moment x) { return x.At > 60 && x.At <= 480; }), late = k.FindAll(delegate(Moment x) { return x.At >= 1200; }); if (early.Count < 40 || late.Count < 60) continue; double e = Mid(Take(early, delegate(Moment x) { return x.Fps; })), l = Mid(Take(late, delegate(Moment x) { return x.Fps; })), c = Mid(Take(early, delegate(Moment x) { return x.CpuMhz; })), d = Mid(Take(late, delegate(Moment x) { return x.CpuMhz; })); drop += 1 - l / e; slower += c > 0 && d > 0 ? 1 - d / c : 0; n++; }
            if (n >= 3 && drop / n > .06 && slower / n > .04) say(64, "warm", "warn", "Medido", "O FPS cai " + P(drop / n) + " depois de aquecer", "Em " + n + " partidas, o clock do processador também caiu " + P(slower / n) + " entre os primeiros 8 minutos e depois dos 20.", facts.Laptop ? "Ajustar ventoinhas" : null, facts.Laptop ? "machine" : null);
        }

        /// Pairs of benchmarks in which only one option changed.
        public static List<Effect> Measure(List<Test> tests)
        {
            List<Effect> l = new List<Effect>(); if (tests == null) return l; for (int i = 0; i < tests.Count; i++) for (int j = i + 1; j < tests.Count; j++) { Test now = tests[i], old = tests[j]; if (now.Key != old.Key || now.Part != old.Part || now.Settings == null || old.Settings == null || now.Setup != old.Setup) continue; string name = null; int many = 0; foreach (KeyValuePair<string, string> s in now.Settings) { string o; if (!old.Settings.TryGetValue(s.Key, out o) || o != s.Value) { many++; name = s.Key; } } if (many != 1 || name == GameFile.Others || !old.Settings.ContainsKey(name) || l.Exists(delegate(Effect x) { return x.Name == name; })) continue; Effect e = new Effect(); e.Name = name; e.From = old.Settings[name]; e.To = now.Settings[name]; e.Gain = now.Sum.Fps / old.Sum.Fps - 1; bool real; Figures.Compare(now, old, out real); e.Real = real; l.Add(e); }
            return l;
        }
        /// Which options are worth touching, given who holds this game back. Nothing is listed that the numbers do not ask for.
        static void Pull(Report r, Facts facts)
        {
            if (r.Minutes < 5) return; string main = r.Main; Action<Option, string, string> put = delegate(Option o, string to, string why) { Lever l = new Lever(); l.Name = o.Name; l.Now = o.Now; l.To = to; l.Why = why; l.Sure = "Regra geral"; Effect e = r.Effects.Find(delegate(Effect x) { return x.Name == o.Name; }); if (e != null) { l.Sure = "Medido aqui"; l.Why = "De " + e.From + " para " + e.To + ": " + (e.Real ? (e.Gain > 0 ? "+" : "−") + N(Math.Abs(e.Gain) * 100, "0") + "% de FPS." : "sem diferença que dê para separar do acaso."); } r.Levers.Add(l); };
            bool full = r.VideoPeak > 0 && facts.VideoTotal > 0 && r.VideoPeak >= facts.VideoTotal * .95, below = r.Goal > r.Fps * 1.04; if (r.File == null) return;
            foreach (Option o in r.File.Options)
            {
                if (main == "lock" && below && o.Role == "hz" && facts.Hz > o.Value * 1.1) put(o, facts.Hz + " Hz", "Com V-Sync ou tela cheia exclusiva, o FPS para nesse número."); else if (main == "lock" && below && o.Role == "limit" && o.Value > 0 && o.Value < r.Goal) put(o, r.Goal + " ou sem limite", "É o que está segurando o jogo."); else if (main == "lock" && below && o.Role == "sync" && o.Value > 0) put(o, "Desligado", "Prende o FPS à taxa da tela.");
                else if (o.Role == "texture" && full && o.Value > 0) put(o, "Um nível abaixo", "A memória de vídeo chegou a " + N(r.VideoPeak, "0.0") + " de " + N(facts.VideoTotal, "0.0") + " GB."); else if (main == "gpu" && below && o.Role == "scale" && o.Value > 60) put(o, Math.Max(50, Math.Round(o.Value * Math.Sqrt(r.Fps / r.Goal) / 5) * 5) + "%", "Menos pontos para a placa, que segurou " + P(r.Gpu) + " do tempo.");
                else if (main == "gpu" && below && (o.Role == "gpu" || o.Role == "both") && o.Value >= 2) put(o, "Um nível abaixo", "Pesa na placa, que segurou " + P(r.Gpu) + " do tempo."); else if (main == "cpu" && below && (o.Role == "cpu" || o.Role == "both") && o.Value >= 1) put(o, "Um nível abaixo", "Pesa no processador, que segurou " + P(r.Cpu + r.Core) + " do tempo.");
            }
            if (r.Levers.Count > 6) r.Levers.RemoveRange(6, r.Levers.Count - 6);
        }
        static void Wants(Report r, int loose, int all)
        {
            Action<string, double, double, string> want = delegate(string name, double have, double need, string unit) { if (have >= need) return; Need n = new Need(); n.Name = name; n.Have = have; n.Want = need; n.Unit = unit; r.Needs.Add(n); }; want("Dizer quem segura o jogo", r.Minutes, 5, "min de jogo"); want("Ligar engasgos à falta de memória", all * .1, 30, "min de jogo"); if (r.Main != "lock") want("Calcular quanto vale o clock do processador", loose * .1, 8, "min com ele no limite"); else want("Ver o limite do processador", 0, 5, "min sem limite de FPS"); want("Medir o efeito de um ajuste", r.Effects.Count, 1, "par de benchmarks com um ajuste diferente");
        }
    }
}
