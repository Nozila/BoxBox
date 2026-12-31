using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// One monitor: a number, how full it is and whether it deserves attention right now.
    public sealed class Gauge
    {
        public string Id, Name, Value, Note; public double Level; public bool Warm; public int[] Past; // Level and Past from 0 to 100
        public Gauge(string id, string name, string value, string note, double level, bool warm, int[] past) { Id = id; Name = name; Value = value; Note = note; Level = Math.Max(0, Math.Min(100, level)); Warm = warm; Past = past ?? new int[0]; }
    }

    /// Reads the same numbers as everyone else, but says what they mean together. Everything that is wrong at the same time
    /// is kept, each one only after it has been true for a few seconds, and they take turns.
    public sealed class Watcher
    {
        static readonly CultureInfo Br = Lang.Culture; public const int Kept = 90;
        readonly List<int>[] past = new List<int>[6]; string game; public readonly Turns Turns = new Turns(); public Func<DateTime> Clock = delegate { return DateTime.Now; }; Stats previous;
        public Watcher() { for (int i = 0; i < past.Length; i++) past[i] = new List<int>(); }

        public sealed class Verdict { public string Id = "", Title = "", Text = "", Fix = ""; public int Kind; } // 0 fine, 1 worth knowing, 2 act now
        /// A rate at which screens and limiters hold a game. 0 when the frame rate is moving freely.
        public static int Locked(int[] usual)
        {
            if (usual == null || usual.Length < 20) return 0; List<int> l = new List<int>(); for (int i = usual.Length - 20; i < usual.Length; i++) l.Add(usual[i]); l.Sort(); double mid = 10000.0 / l[10], slow = 10000.0 / l[16], fast = 10000.0 / l[1];
            foreach (int f in new int[] { 30, 40, 48, 60, 72, 75, 90, 100, 120, 141, 144, 165, 240 }) if (Math.Abs(mid - f) <= f * .012 && slow > f * .965 && fast < f * 1.03) return f; return 0;
        }
        /// The one that matters most.
        public static Verdict Judge(Stats s) { List<Verdict> l = Every(s); return l.Count == 0 ? new Verdict() : l[0]; }
        /// Everything that can be said now, from the most to the least important.
        public static List<Verdict> Every(Stats s)
        {
            List<Verdict> all = new List<Verdict>(); Action<string, int, string, string> say = delegate(string id, int kind, string title, string text) { if (all.Exists(delegate(Verdict x) { return x.Id == id; })) return; Verdict v = new Verdict(); v.Id = id; v.Kind = kind; v.Title = title; v.Text = text; v.Fix = Fix(id, s); all.Add(v); }; if (s.Game == null) return all; string l = s.Limit(); int locked = s.Locked > 0 ? s.Locked : Locked(s.Usual); if (locked > 0 && l != "lock") l = "lock"; bool full = s.VideoTotal > 0 && s.VideoUsed >= s.VideoTotal * .95;
            if (s.Near) say("heat", 2, Lang.T("Placa perto do limite"), Lang.T("Está a ") + s.GpuTemp.ToString("0") + Lang.T(" °C, a ") + Math.Max(0, s.Margin - s.ShutAt) + Lang.T(" °C de desligar sozinha."));
            if (s.Unplugged && Chassis.Now.Backup) say("battery", 2, Lang.T("No no-break"), Lang.T("Faltou luz. Salve o jogo antes que ele acabe.")); else if (s.Unplugged) say("battery", 2, Lang.T("Na bateria"), s.GpuWatts > 0 ? Lang.T("A placa está em ") + s.GpuWatts.ToString("0") + Lang.T(" W. Ligue na tomada.") : Lang.T("Ligue na tomada para ter potência cheia."));
            if (s.FreeGb >= 0 && s.FreeGb < 1) say("ram", 2, Lang.T("RAM quase no fim"), s.Heavy.Count > 0 ? Lang.T("Feche: ") + s.Heavy[0] + "." : Lang.T("Feche o navegador e outros programas."));
            if (s.MouseLeft >= 0) say("mouse", 1, Lang.T("Mouse com pouca bateria"), Lang.T("Está com cerca de ") + s.MouseLeft + "%.");
            if (locked > 0 && s.Hz >= locked * 1.15) say("locked", 1, Lang.T("Travado em ") + locked + " FPS", Lang.T("A placa está em ") + s.GpuUse.ToString("0") + Lang.T("%, a tela vai a ") + s.Hz + " Hz.");
            if (full && s.Lately >= 2) say("video", 2, Lang.T("Memória de vídeo cheia"), s.Lately.ToString("0") + Lang.T(" engasgos em 15 s, com ") + s.VideoUsed.ToString("0.0", Br) + Lang.T(" GB em uso."));
            if (s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory) say("ram", 1, Lang.T("Pouca RAM livre"), s.Heavy.Count > 0 ? Lang.T("Quem mais ocupa: ") + s.Heavy[0] + "." : Lang.T("Pode causar travadas."));
            if (locked > 0 && all.Count == 0) say("rate", 0, Lang.T("Estável em ") + locked + " FPS", "");
            if (l == "cpu" && s.CpuHot) say("cpuheat", 1, Lang.T("Processador no teto de calor"), Lang.T("Está em ") + (s.CpuMhz / 1000).ToString("0.0", Br) + Lang.T(" GHz para ficar em ") + s.Ceiling.ToString("0") + " °C.");
            if (locked == 0 && s.Core >= 96 && s.GpuUse >= 0 && s.GpuUse < 90) say("core", 1, Lang.T("Um núcleo está lotado"), Lang.T("Núcleo a ") + s.Core.ToString("0") + Lang.T("%, placa a ") + s.GpuUse.ToString("0") + "%.");
            if (l == "gpu") say("gpu", 0, Lang.T("A placa é o limite"), Lang.T("Placa a ") + s.GpuUse.ToString("0") + "%" + (s.Core > 0 ? Lang.T(", núcleo mais cheio a ") + s.Core.ToString("0") + "%." : "."));
            if (full) say("video", 1, Lang.T("Memória de vídeo quase cheia"), Lang.T("Restam ") + (s.VideoTotal - s.VideoUsed).ToString("0.0", Br) + " GB."); return all;
        }
        static string Fix(string id, Stats s)
        {
            return id == "mouse" ? Lang.T("Ligue o cabo do mouse. Dá para jogar enquanto ele carrega.") : id == "heat" ? Lang.T("Libere as saídas de ar e ligue o modo estabilidade, em Diagnóstico.") : id == "battery" ? Chassis.Now.Backup ? Lang.T("Salve e desligue antes que o no-break acabe.") : Lang.T("Ligue o carregador original direto na tomada.") : id == "ram" ? Lang.T("Feche o que não estiver usando. A lista do que mais ocupa está em Diagnóstico.") : id == "locked" ? Lang.T("Procure no jogo por V-Sync, limite de FPS ou taxa da tela em ") + s.Locked + Lang.T(" Hz. O limite também pode estar no painel da placa de vídeo.") : id == "video" ? Lang.T("Baixe um nível da qualidade de texturas. É o que mais ocupa a memória da placa.") : id == "core" ? Lang.T("Baixe distância de visão, tráfego e quantidade de personagens. Baixar a resolução quase não ajuda aqui.") : id == "cpuheat" ? Lang.T("Dê mais calor ao processador em Desempenho, Divisão de calor, e libere as saídas de ar.") : "";
        }
        /// The number that tells whether it got better.
        public static string Measure(string id, Stats s)
        {
            return id == "mouse" ? s.MouseLeft < 0 ? null : s.MouseLeft + "%" : id == "heat" ? s.GpuTemp < 0 ? null : s.GpuTemp.ToString("0") + " °C" : id == "ram" ? s.FreeGb < 0 ? null : s.FreeGb.ToString("0.0", Br) + Lang.T(" GB livres") : id == "video" ? s.VideoTotal <= 0 ? null : s.VideoUsed.ToString("0.0", Br) + Lang.T(" GB em uso") : id == "core" ? s.Core < 0 ? null : Lang.T("núcleo a ") + s.Core.ToString("0") + "%" : id == "cpuheat" ? s.CpuTemp < 0 ? null : s.CpuTemp.ToString("0") + " °C" : id == "locked" ? s.Fps <= 0 ? null : s.Fps.ToString("0") + " FPS" : id == "battery" ? s.Unplugged ? Chassis.Now.Backup ? "no-break" : Lang.T("bateria") : Lang.T("tomada") : null;
        }
        /// Called once per reading. Fills the history and the conclusion that has earned its place.
        public void Add(Stats s)
        {
            if (s.Game != game) { Turns.Clear(previous, Clock()); game = s.Game; bumps.Clear(); before = -1; } previous = s.Game == null ? null : s;
            if (s.Stutters >= 0) { bumps.Add(before >= 0 && s.Stutters > before ? s.Stutters - before : 0); before = s.Stutters; if (bumps.Count > 15) bumps.RemoveAt(0); double n = 0; foreach (double b in bumps) n += b; s.Lately = n; }
            double[] now = { s.Core, s.GpuUse, s.VideoTotal > 0 ? 100 * s.VideoUsed / s.VideoTotal : -1, s.TotalGb > 0 ? 100 * (1 - s.FreeGb / s.TotalGb) : -1, s.CpuTemp, s.GpuTemp }; s.Past = new int[past.Length][];
            for (int i = 0; i < past.Length; i++) { if (now[i] >= 0) { past[i].Add((int)Math.Round(now[i])); if (past[i].Count > Kept) past[i].RemoveAt(0); } s.Past[i] = past[i].ToArray(); }
            Turns.Add(s, Every(s), Clock());
        }
        readonly List<double> bumps = new List<double>(); double before = -1;

        public static List<Gauge> All(Stats s)
        {
            Func<int, int[]> old = delegate(int i) { return s.Past != null && s.Past.Length > i ? s.Past[i] : null; }; List<Gauge> l = new List<Gauge>(); bool play = s.Game != null; double used = s.TotalGb - s.FreeGb;
            l.Add(new Gauge("core", Lang.T("Núcleo mais ocupado"), s.Core < 0 ? "–" : s.Core.ToString("0") + "%", s.Core < 0 ? Lang.T("Sem leitura") : !play ? Lang.T("Sem jogo") : s.Core >= 96 && s.GpuUse < 90 ? Lang.T("Segura o jogo") : s.Core >= 96 ? Lang.T("Cheio") : Lang.T("Com folga"), s.Core, play && s.Core >= 96 && s.GpuUse < 90, old(0)));
            l.Add(new Gauge("gpu", Lang.T("Uso da placa"), s.GpuUse < 0 ? "–" : s.GpuUse.ToString("0") + "%", s.GpuUse < 0 ? Lang.T("Sem leitura") : !play ? Lang.T("Sem jogo") : s.GpuSpare ? Lang.T("Sobrando") : s.GpuUse >= 95 ? Lang.T("É o limite") : s.GpuUse >= 88 ? Lang.T("Quase cheia") : Lang.T("Sobrando"), s.GpuUse, false, old(1)));
            l.Add(new Gauge("video", Lang.T("Memória de vídeo"), s.VideoTotal <= 0 ? "–" : s.VideoUsed.ToString("0.0", Br) + Lang.T(" de ") + s.VideoTotal.ToString("0.0", Br) + " GB", s.VideoTotal <= 0 ? Lang.T("Sem leitura") : s.VideoUsed >= s.VideoTotal * .95 ? Lang.T("Quase cheia") : s.VideoUsed >= s.VideoTotal * .85 ? Lang.T("Pouca folga") : Lang.T("Com folga"), s.VideoTotal <= 0 ? 0 : 100 * s.VideoUsed / s.VideoTotal, s.VideoTotal > 0 && s.VideoUsed >= s.VideoTotal * .95, old(2)));
            l.Add(new Gauge("ram", "RAM", s.FreeGb < 0 ? "–" : used.ToString("0.0", Br) + Lang.T(" de ") + s.TotalGb.ToString("0.0", Br) + " GB", s.FreeGb < 0 ? Lang.T("Sem leitura") : s.FreeGb < 1 ? Lang.T("No fim") : s.FreeGb < Stats.LowMemory ? Lang.T("Quase no fim") : s.FreeGb.ToString("0.0", Br) + Lang.T(" GB livres"), s.TotalGb <= 0 ? 0 : 100 * used / s.TotalGb, s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory, old(3)));
            return l;
        }

        // ---- the screen the game is on
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Mode { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public ushort Spec, Driver, Size, Extra; public uint Fields; public int X, Y; public uint Turn, Fixed; public short C1, C2, C3, C4, C5; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public ushort Inch; public uint Bits, Wide, High, Flags, Hz; public uint R1, R2, R3, R4, R5, R6, R7, R8; }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int i, ref Mode m);
        /// The rate the main screen is at now.
        public static int Current() { Mode m = new Mode(); m.Size = (ushort)Marshal.SizeOf(typeof(Mode)); return EnumDisplaySettings(null, -1, ref m) ? (int)m.Hz : 0; }
        /// The fastest the main screen can go at its current size.
        public static int Fastest() { Mode m = new Mode(), t = new Mode(); m.Size = t.Size = (ushort)Marshal.SizeOf(typeof(Mode)); if (!EnumDisplaySettings(null, -1, ref m)) return 0; uint best = m.Hz; for (int i = 0; i < 2000 && EnumDisplaySettings(null, i, ref t); i++) if (t.Wide == m.Wide && t.High == m.High) best = Math.Max(best, t.Hz); return (int)best; }
    }
}
