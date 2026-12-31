using System;
using System.Collections.Generic;
using System.Globalization;

namespace BoxBox
{
    /// One conclusion, with the numbers behind it, how sure it is and what can be done about it.
    public sealed class Finding { public string Id, Kind, Title, Text, Proof, Sure, Label, Act, Game, About; public double Weight; } // Sure: Medido or Estimativa; Kind: bad, warn, good, info
    /// Something that cannot be said yet, and how much is missing.
    public sealed class Need { public string Name; public double Have, Want; public string Unit; public bool Play = true; } // Play: it fills up by itself, just by playing
    /// What was read in a game that did not tell its frames. -1 = not read. Cpu and Gpu: share of the time the processor was at its heat ceiling with the card to spare, and the card was full.
    public sealed class Watched { public double Minutes, Cpu, Gpu, CpuTemp = -1, CpuTop = -1, GpuTemp = -1, GpuTop = -1, CpuMhz = -1, GpuMhz = -1, GpuUse = -1, Video = -1; }
    /// What changing one option was worth on this very computer.
    public sealed class Effect { public string Name, From, To; public double Gain; public bool Real; }
    /// One option of the game that is worth touching.
    public sealed class Lever { public string Name, Now, To, Why, Sure; }

    /// What is known about the machine, measured and not looked up.
    public sealed class Facts
    {
        public int Hz; public double Best, VideoTotal = -1, RamTotal = -1; public bool Laptop = true, Fans = true; /* the fans can be moved from here */ // Best: highest clock the graphics chip has kept here, MHz
        /// Work really done by the graphics chip, 0 to 1. The use percentage alone says how busy it is at whatever clock it chose.
        public static double Load(double use, double mhz, double best) { return use < 0 || mhz <= 0 || best < 300 ? -1 : Math.Min(1, use / 100 * mhz / best); }
        public static double BestOf(IEnumerable<List<Moment>> matches, Usage u) { double b = 0; foreach (List<Moment> l in matches) foreach (Moment m in l) if (m.GpuUse >= 60) b = Math.Max(b, m.GpuMhz); if (u != null) foreach (Day d in u.Days.Values) if (d != null && d.Seconds >= 600) b = Math.Max(b, d.Clock / d.Seconds); return b; }
    }

    /// Everything that can be concluded about one game from its recorded matches.
    public sealed class Report
    {
        public Watched Seen;         public string Key; public int Matches, Cap, Goal; public double Minutes, Held, Cpu, Core, Gpu, Free, Fps, Low, Jerks, Reach, Load = -1, VideoPeak = -1, LeastRam = -1, CpuTemp = -1, GpuTemp = -1, CpuMhz = -1, GpuWatts = -1, CpuWatts = -1;
        public int[] Bars = new int[0]; public double From, Step; public string Fix, Cure; /* Cure: what to change, in words; where the lock was found: driver, limit, hz or sync */ public List<Finding> Findings = new List<Finding>(); public List<Need> Needs = new List<Need>(); public List<Lever> Levers = new List<Lever>(); public List<Effect> Effects = new List<Effect>(); public GameFile File;
        /// lock, cpu, gpu or "" when nothing dominates.
        public string Main { get { double c = Cpu + Core; return Held >= .4 && Held >= c && Held >= Gpu ? "lock" : c >= .4 && c >= Gpu ? "cpu" : Gpu >= .4 ? "gpu" : ""; } }
        public string Headline { get { return Minutes < 3 ? Lang.T("Ainda sei pouco sobre este jogo") : Main == "lock" ? Lang.T("Preso em ") + Cap + Lang.T(" FPS por um limite") : Main == "cpu" ? Lang.T("O processador segura este jogo") : Main == "gpu" ? Lang.T("A placa de vídeo segura este jogo") : Lang.T("Nada segura este jogo o tempo todo"); } }
    }

    public static class Analyst
    {
        static readonly CultureInfo Br = Lang.Culture; const int Window = 2600; // about four hours of readings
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
            for (int i = 0; i < kept.Count; i++) for (int j = 0; j < kept[i].Count; j++) r.Minutes += j == 0 ? .1 : Math.Min(.2, Math.Max(0, kept[i][j].At - kept[i][j - 1].At) / 60); r.Goal = asked > 0 ? asked : Goal(key, facts.Hz); r.Effects = Measure(tests); if (r.Minutes < 1) r.Seen = See(matches); if (m.Count == 0) { Wants(r, 0, 0); return r; }
            r.Cap = kept.Count > 0 ? CapOf(kept[0].Count >= 60 ? kept[0] : m) : 0; double fps = 0, share = 1.0 / m.Count; int jerks = 0; foreach (List<Moment> l in kept) { int cap = CapOf(l); foreach (Moment x in l) { string w = Who(x, cap); if (w == "lock") r.Held += share; else if (w == "cpu") r.Cpu += share; else if (w == "core") r.Core += share; else if (w == "gpu") r.Gpu += share; else r.Free += share; } }
            List<double> loads = new List<double>(); foreach (Moment x in m) { fps += x.Fps * share; if (x.Fps >= r.Goal * .97) r.Reach += share; r.Jerks += x.Stutters; if (x.Stutters > 0) jerks++; double load = Facts.Load(x.GpuUse, x.GpuMhz, facts.Best); if (load >= 0) loads.Add(load); r.VideoPeak = Math.Max(r.VideoPeak, x.Video); if (x.FreeGb > 0) r.LeastRam = r.LeastRam < 0 ? x.FreeGb : Math.Min(r.LeastRam, x.FreeGb); }
            r.Fps = fps; r.Jerks /= Math.Max(1, r.Minutes); r.Low = Mean(Take(m, delegate(Moment x) { return x.Low > 0 ? x.Low : -1; })); r.Load = Mean(loads); r.CpuTemp = Mean(Take(m, delegate(Moment x) { return x.CpuTemp; })); r.GpuTemp = Mean(Take(m, delegate(Moment x) { return x.GpuTemp; })); r.CpuMhz = Mean(Take(m, delegate(Moment x) { return x.CpuMhz; })); r.CpuWatts = Mean(Take(m, delegate(Moment x) { return x.CpuWatts; })); r.GpuWatts = Mean(Take(m, delegate(Moment x) { return x.GpuWatts; })); Bars(r, m);
            string proof = N(Math.Max(1, r.Minutes), "0") + Lang.T(" min em ") + r.Matches + (r.Matches == 1 ? Lang.T(" partida") : Lang.T(" partidas")); Action<double, string, string, string, string, string, string, string> say = delegate(double weight, string id, string kind, string sure, string title, string text, string label, string act) { Finding f = new Finding(); f.Weight = weight; f.Id = id; f.Kind = kind; f.Sure = sure; f.Title = title; f.Text = text; f.Label = label; f.Act = act; f.Proof = proof; f.Game = key; r.Findings.Add(f); };
            bool enough = r.Minutes >= 5; string main = r.Main; if (enough && main == "lock") Lock(r, facts, driver, say); if (enough && main != "lock" && r.Goal > 0) Aim(r, facts, say);
            if (enough && r.Load >= 0 && r.Load < .72 && main != "gpu" && (main == "cpu" || r.Goal <= r.Cap * 1.05)) say(48, "room", "info", Lang.T("Medido"), Lang.T("Sobra placa para melhorar a imagem"), Lang.T("Ela usou em média ") + P(r.Load) + Lang.T(" da força que já mostrou neste computador. Ajustes que só pesam na placa, como resolução e reflexos, podem subir quase sem mexer no FPS."), null, null);
            Shortage(r, m, facts, say); Heat(r, m, kept, facts, say); r.Findings.Sort(delegate(Finding a, Finding b) { return b.Weight.CompareTo(a.Weight); }); Pull(r, facts); List<Moment> loose = Loose(kept); Wants(r, loose.Count, m.Count); return r;
        }
        /// 60 for stories, the rate of the screen for games where reaction decides.
        public static int Goal(string key, int hz) { return Quick(key) ? Math.Max(60, hz) : 60; }
        /// Known by name as a game where reaction decides.
        public static bool Quick(string key) { foreach (string k in Fast) if ((key ?? "").Contains(k)) return true; return false; }
        static readonly string[] Fast = { "battlefield", "overwatch", "counter", "valorant", "league", "fortnite", "apex", "rainbow", "call-of-duty", "warzone", "rocket", "dota", "the-finals", "marvel-rivals", "deadlock", "pubg" }; // only the starting point: the goal can be changed on each game
        static void Bars(Report r, List<Moment> m)
        {
            List<double> f = Take(m, delegate(Moment x) { return x.Fps; }); f.Sort(); double low = f[(int)(f.Count * .005)], high = f[(int)((f.Count - 1) * .998)]; if (high - low < 12) { double c = (high + low) / 2; low = Math.Max(0, c - 8); high = c + 8; } r.Step = Math.Max(1, Math.Ceiling((high - low) / 30)); r.From = Math.Floor(low / r.Step) * r.Step; r.Bars = new int[(int)Math.Min(40, Math.Ceiling((high - r.From) / r.Step) + 1)]; foreach (double v in f) { int i = (int)((v - r.From) / r.Step); if (i >= 0 && i < r.Bars.Length) r.Bars[i]++; }
        }
        static void Lock(Report r, Facts facts, int driver, Action<double, string, string, string, string, string, string, string> say)
        {
            string where = Lang.T("O FPS encostou em ") + r.Cap + Lang.T(" em ", "for") + P(r.Held) + Lang.T(" do tempo e não passou disso."); bool more = r.Goal > r.Cap * 1.08; Option hz = r.File == null ? null : r.File.Find("hz"), limit = r.File == null ? null : r.File.Find("limit"), sync = r.File == null ? null : r.File.Find("sync"); if (!more) { say(40, "lock", "good", Lang.T("Medido"), Lang.T("Estável em ") + r.Cap + Lang.T(" FPS, na sua meta"), where, null, null); return; }
            string why = driver > 0 && Math.Abs(driver - r.Cap) <= 1 ? Lang.T("O limite está no driver da NVIDIA, mais abaixo nesta página.") : limit != null && limit.Value > 0 && Math.Abs(limit.Value - r.Cap) <= 1 ? Lang.T("O limite de FPS do próprio jogo está em ") + limit.Now + "." : hz != null && Math.Abs(hz.Value - r.Cap) <= 1 && facts.Hz > hz.Value * 1.1 ? Lang.T("O arquivo do jogo está em ") + hz.Now + Lang.T(", e a sua tela vai a ") + facts.Hz + Lang.T(". Mude a taxa de atualização nas opções de vídeo.") : sync != null && sync.Value > 0 ? Lang.T("O V-Sync do jogo está ligado. Desligue para testar.") : Lang.T("A causa pode ser o limite de FPS do jogo, o V-Sync ou o driver.");
            r.Fix = driver > 0 && Math.Abs(driver - r.Cap) <= 1 ? "driver" : r.File == null ? null : limit != null && limit.Value > 0 && Math.Abs(limit.Value - r.Cap) <= 1 ? "limit" : hz != null && Math.Abs(hz.Value - r.Cap) <= 1 && facts.Hz > hz.Value * 1.1 ? "hz" : sync != null && sync.Value > 0 ? "sync" : "?"; r.Cure = why; string room = r.Load > 0 && r.Load < .92 ? Lang.T(" A placa usou ") + P(r.Load) + Lang.T(" da força dela, então teria espaço para uns ") + N(Math.Min(r.Fps / r.Load, Math.Max(facts.Hz, r.Cap)), "0") + Lang.T(" FPS. O processador só dá para saber soltando o limite.") : ""; say(90, "lock", "warn", Lang.T("Medido"), Lang.T("O jogo está preso em ") + r.Cap + " FPS", where + " " + why + room, Lang.T("Medir antes e depois"), "bench");
        }
        static void Aim(Report r, Facts facts, Action<double, string, string, string, string, string, string, string> say)
        {
            if (r.Reach >= .85) { say(38, "goal", "good", Lang.T("Medido"), Lang.T("Você chega na meta de ") + r.Goal + " FPS", Lang.T("Ficou nela ou acima em ") + P(r.Reach) + Lang.T(" do tempo, com média de ") + N(r.Fps, "0") + ".", null, null); return; } double miss = 1 - r.Fps / r.Goal; string start = Lang.T("A média foi ") + N(r.Fps, "0") + Lang.T(" FPS, e a meta de ") + r.Goal + Lang.T(" foi alcançada em ") + P(r.Reach) + Lang.T(" do tempo. ");
            if (r.Main == "gpu") say(70, "goal", "warn", miss > .02 ? Lang.T("Estimativa") : Lang.T("Medido"), Lang.T("A placa é o que separa você dos ") + r.Goal + " FPS", start + (miss > .02 ? Lang.T("Ela precisa de ") + P(miss) + Lang.T(" menos trabalho por quadro. Uma escala de imagem perto de ") + N(Math.Round(Math.Sqrt(r.Fps / r.Goal) * 20) * 5, "0") + Lang.T("% faria isso, se o custo cair junto com o número de pontos.") : Lang.T("Falta pouco: um ajuste abaixo deve bastar.")), Lang.T("Testar um ajuste"), "bench");
            else if (r.Main == "cpu") say(70, "goal", "warn", Lang.T("Medido"), Lang.T("O processador é o que separa você dos ") + r.Goal + " FPS", start + Lang.T("Ele segurou o jogo em ") + P(r.Cpu + r.Core) + Lang.T(" do tempo") + (r.Cpu >= r.Core ? Lang.T(", no teto de temperatura") : Lang.T(", com um núcleo cheio e a placa sobrando")) + Lang.T(". Baixar a resolução não muda isso."), Lang.T("Testar um ajuste"), "bench");
            else say(52, "goal", "info", Lang.T("Medido"), Lang.T("A meta de ") + r.Goal + Lang.T(" FPS fica fora de alcance em alguns trechos"), start + Lang.T("Nenhuma peça segurou o jogo a maior parte do tempo."), null, null);
        }
        /// Stutters set side by side with what was short at that moment.
        static void Shortage(Report r, List<Moment> m, Facts facts, Action<double, string, string, string, string, string, string, string> say)
        {
            foreach (string what in new string[] { "video", "ram" })
            {
                bool video = what == "video"; List<Moment> known = m.FindAll(delegate(Moment x) { return video ? x.Video > 0 && facts.VideoTotal > 0 : x.FreeGb > 0; }); if (known.Count < 80) continue; double edge = video ? facts.VideoTotal * .94 : Mid(Take(known, delegate(Moment x) { return x.FreeGb; })); if (!video && edge > 4) continue;
                List<Moment> tight = known.FindAll(delegate(Moment x) { return video ? x.Video >= edge : x.FreeGb < edge; }), roomy = known.FindAll(delegate(Moment x) { return video ? x.Video < edge : x.FreeGb >= edge; }); int a = tight.FindAll(delegate(Moment x) { return x.Stutters > 0; }).Count, b = roomy.FindAll(delegate(Moment x) { return x.Stutters > 0; }).Count; double pa = tight.Count == 0 ? 0 : a / (double)tight.Count, pb = roomy.Count == 0 ? 0 : b / (double)roomy.Count;
                if (Apart(a, tight.Count, b, roomy.Count) && pa > pb * 1.5) say(80, what, "warn", Lang.T("Medido"), video ? Lang.T("Os engasgos vêm junto com a memória de vídeo cheia") : Lang.T("Os engasgos vêm junto com pouca RAM"), Lang.T("Houve engasgo em ") + P(pa) + Lang.T(" dos trechos com ") + (video ? Lang.T("a memória de vídeo quase cheia") : Lang.T("menos de ") + N(edge, "0.0") + Lang.T(" GB livres")) + Lang.T(", contra ") + P(pb) + Lang.T(" nos outros. ") + (video ? Lang.T("Texturas um nível abaixo aliviam.") : Lang.T("Fechar programas antes de jogar deve ajudar.")), video ? null : Lang.T("Ver o que ocupa"), video ? null : "health");
                else if (video && tight.Count > known.Count * .5) say(54, what, "warn", Lang.T("Medido"), Lang.T("A memória de vídeo fica quase cheia"), Lang.T("Passou de ") + N(edge, "0.0") + Lang.T(" dos ", "of the") + N(facts.VideoTotal, "0.0") + Lang.T(" GB em ") + P(tight.Count / (double)known.Count) + Lang.T(" do tempo. Ainda não vi mais engasgos por causa disso, então não suba as texturas."), null, null);
            }
            if (r.Minutes >= 10 && r.Jerks >= 3) say(60, "jerks", "warn", Lang.T("Medido"), N(r.Jerks, "0") + Lang.T(" engasgos por minuto"), Lang.T("Conto como engasgo o quadro que passa de 25 ms e leva 2,5 vezes mais que o normal da hora."), Lang.T("Gravar para ver onde"), "bench");
        }
        static List<Moment> Loose(List<List<Moment>> kept) { List<Moment> l = new List<Moment>(); foreach (List<Moment> k in kept) { int cap = CapOf(k); foreach (Moment x in k) { string w = Who(x, cap); if ((w == "cpu" || w == "core") && x.CpuMhz > 500) l.Add(x); } } return l; }
        static void Heat(Report r, List<Moment> m, List<List<Moment>> kept, Facts facts, Action<double, string, string, string, string, string, string, string> say)
        {
            List<Moment> loose = Loose(kept); double sure, b = Slope(Take(loose, delegate(Moment x) { return x.CpuMhz; }), Take(loose, delegate(Moment x) { return x.Fps; }), out sure); if (loose.Count >= 80 && sure > 3 && b > .15) { double mhz = Mean(Take(loose, delegate(Moment x) { return x.CpuMhz; })), fps = Mean(Take(loose, delegate(Moment x) { return x.Fps; })); say(58, "clock", "info", Lang.T("Medido"), Lang.T("Aqui, cada 100 MHz do processador vale ") + N(fps * b * 100 / mhz, "0.0") + " FPS", Lang.T("Quando ele é o limite, FPS e clock sobem e descem juntos. Ganhar clock significa tirar calor: ventoinhas no máximo ou menos carga na placa."), facts.Laptop && facts.Fans ? Lang.T("Ajustar ventoinhas") : null, facts.Laptop && facts.Fans ? "machine" : null); }
            // The same match, before and after everything warmed up.
            double drop = 0, slower = 0; int n = 0; foreach (List<Moment> k in kept) { if (CapOf(k) > 0) continue; List<Moment> early = k.FindAll(delegate(Moment x) { return x.At > 60 && x.At <= 480; }), late = k.FindAll(delegate(Moment x) { return x.At >= 1200; }); if (early.Count < 40 || late.Count < 60) continue; double e = Mid(Take(early, delegate(Moment x) { return x.Fps; })), l = Mid(Take(late, delegate(Moment x) { return x.Fps; })), c = Mid(Take(early, delegate(Moment x) { return x.CpuMhz; })), d = Mid(Take(late, delegate(Moment x) { return x.CpuMhz; })); drop += 1 - l / e; slower += c > 0 && d > 0 ? 1 - d / c : 0; n++; }
            if (n >= 3 && drop / n > .06 && slower / n > .04) say(64, "warm", "warn", Lang.T("Medido"), Lang.T("O FPS cai ") + P(drop / n) + Lang.T(" depois de aquecer"), Lang.T("Em ") + n + Lang.T(" partidas, o clock do processador também caiu ") + P(slower / n) + Lang.T(" entre os primeiros 8 minutos e depois dos 20."), facts.Laptop && facts.Fans ? Lang.T("Ajustar ventoinhas") : null, facts.Laptop && facts.Fans ? "machine" : null);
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
            if (r.Minutes < 5) return; string main = r.Main; Action<Option, string, string> put = delegate(Option o, string to, string why) { Lever l = new Lever(); l.Name = o.Name; l.Now = o.Now; l.To = to; l.Why = why; l.Sure = Lang.T("Regra geral"); Effect e = r.Effects.Find(delegate(Effect x) { return x.Name == o.Name; }); if (e != null) { l.Sure = Lang.T("Medido aqui"); l.Why = Lang.T("De ") + e.From + Lang.T(" para ") + e.To + ": " + (e.Real ? (e.Gain > 0 ? "+" : "−") + N(Math.Abs(e.Gain) * 100, "0") + "% de FPS." : Lang.T("sem diferença que dê para separar do acaso.")); } r.Levers.Add(l); };
            bool full = r.VideoPeak > 0 && facts.VideoTotal > 0 && r.VideoPeak >= facts.VideoTotal * .95, below = r.Goal > r.Fps * 1.04; if (r.File == null) return;
            foreach (Option o in r.File.Options)
            {
                if (main == "lock" && below && o.Role == "hz" && facts.Hz > o.Value * 1.1) put(o, facts.Hz + " Hz", Lang.T("Com V-Sync ou tela cheia exclusiva, o FPS para nesse número.")); else if (main == "lock" && below && o.Role == "limit" && o.Value > 0 && o.Value < r.Goal) put(o, r.Goal + Lang.T(" ou sem limite"), Lang.T("É o que está segurando o jogo.")); else if (main == "lock" && below && o.Role == "sync" && o.Value > 0) put(o, Lang.T("Desligado"), Lang.T("Prende o FPS à taxa da tela."));
                else if (o.Role == "texture" && full && o.Value > 0) put(o, o.Lighter ?? Lang.T("Um nível abaixo"), Lang.T("A memória de vídeo chegou a ") + N(r.VideoPeak, "0.0") + Lang.T(" de ") + N(facts.VideoTotal, "0.0") + " GB."); else if (main == "gpu" && below && o.Role == "scale" && o.Value > 60) put(o, Math.Max(50, Math.Round(o.Value * Math.Sqrt(r.Fps / r.Goal) / 5) * 5) + "%", Lang.T("Menos pontos para a placa, que segurou ") + P(r.Gpu) + Lang.T(" do tempo."));
                else if (main == "gpu" && below && (o.Role == "gpu" || o.Role == "both") && o.At > 0) put(o, o.Lighter, Lang.T("Pesa na placa, que segurou ") + P(r.Gpu) + Lang.T(" do tempo.")); else if (main == "cpu" && below && (o.Role == "cpu" || o.Role == "both") && o.At > 0) put(o, o.Lighter, Lang.T("Pesa no processador, que segurou ") + P(r.Cpu + r.Core) + Lang.T(" do tempo."));
            }
            if (r.Levers.Count > 6) r.Levers.RemoveRange(6, r.Levers.Count - 6);
        }
        static Watched See(List<List<Moment>> matches)
        {
            List<Moment> m = new List<Moment>(); Watched s = new Watched(); foreach (List<Moment> l in matches) { if (m.Count > Window) break; double last = -1; foreach (Moment x in l) { if (x.At <= 30 || x.CpuTemp <= 0 && x.GpuTemp <= 0) continue; s.Minutes += last < 0 ? .1 : Math.Min(.2, Math.Max(0, x.At - last) / 60); last = x.At; m.Add(x); } } if (m.Count < 6) return null;
            foreach (Moment x in m) { if (x.CpuLimit >= .5) s.Cpu += 1.0 / m.Count; if (x.GpuLimit >= .5) s.Gpu += 1.0 / m.Count; s.CpuTop = Math.Max(s.CpuTop, x.CpuTemp); s.GpuTop = Math.Max(s.GpuTop, x.GpuTemp); s.Video = Math.Max(s.Video, x.Video); } Func<Func<Moment, double>, double> mean = delegate(Func<Moment, double> f) { return Mean(Take(m, delegate(Moment x) { double v = f(x); return v > 0 ? v : -1; })); };
            s.CpuTemp = mean(delegate(Moment x) { return x.CpuTemp; }); s.GpuTemp = mean(delegate(Moment x) { return x.GpuTemp; }); s.CpuMhz = mean(delegate(Moment x) { return x.CpuMhz; }); s.GpuMhz = mean(delegate(Moment x) { return x.GpuMhz; }); s.GpuUse = mean(delegate(Moment x) { return x.GpuUse; }); return s;
        }
        /// How much is known of a game, the same answer for every part of its page: "none" it was never followed, "mute" it was and did not tell its frames, "few" there is something, "ok" there is enough to conclude. played: seconds followed here.
        internal static string Stand(Report r, int played) { return r.Minutes >= Tailor.Enough ? "ok" : r.Minutes >= 1 ? "few" : played >= 300 ? "mute" : "none"; }
        /// What is worth showing as a bar: only what playing still fills. In a game that does not tell its frames no bar ever would, and before the first match one is enough.
        internal static List<Need> Left(Report r, int played) { string s = Stand(r, played); List<Need> l = s == "mute" ? new List<Need>() : r.Needs.FindAll(delegate(Need n) { return n.Play; }); if (s == "none" && l.Count > 1) l.RemoveRange(1, l.Count - 1); return l; }
        static void Wants(Report r, int loose, int all)
        {
            Action<string, double, double, string> want = delegate(string name, double have, double need, string unit) { if (have >= need) return; Need n = new Need(); n.Name = name; n.Have = have; n.Want = need; n.Unit = unit; r.Needs.Add(n); }; want(Lang.T("Dizer quem segura o jogo"), r.Minutes, 5, Lang.T("min de jogo")); want(Lang.T("Ligar engasgos à falta de memória"), all * .1, 30, Lang.T("min de jogo")); if (r.Main != "lock") want(Lang.T("Calcular quanto vale o clock do processador"), loose * .1, 8, Lang.T("min com ele no limite")); else want(Lang.T("Ver o limite do processador"), 0, 5, Lang.T("min sem limite de FPS")); want(Lang.T("Medir o efeito de um ajuste"), r.Effects.Count, 1, Lang.T("par de benchmarks com um ajuste diferente")); if (r.Effects.Count < 1) r.Needs[r.Needs.Count - 1].Play = false;
        }
    }
}
