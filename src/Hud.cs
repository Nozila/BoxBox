using System;
using System.Collections.Generic;
using System.Globalization;

namespace BoxBox
{
    /// How the monitors over the game look and behave. Everything here is the user's choice.
    public sealed class Hud
    {
        public int X { get; set; } public int Y { get; set; }          // where in the screen, percent: 0 left or top, 100 right or bottom
        public int Edge { get; set; } public int Scale { get; set; }   // distance from the border in points, size in percent
        public int Back { get; set; } public int Round { get; set; }   // how solid the background is, percent; corners in points
        public string Text { get; set; } public string Accent { get; set; } public string Cpu { get; set; } public string Gpu { get; set; } // colors, "" = the ones of the program
        public int Shape { get; set; } public bool Short { get; set; } public bool Bars { get; set; } public bool Face { get; set; } // own panel: 0 column, 1 two columns, 2 line
        public List<string> Pieces { get; set; }                       // own panel: what it shows, in order
        public int Every { get; set; }                                 // seconds between two pictures
        public int CpuWarn { get; set; } public int GpuWarn { get; set; } public int FpsWarn { get; set; } // from where the number changes color, 0 = automatic (no color for the frame rate)
        public bool Tips { get; set; } public bool Grip { get; set; }  // the assistant may speak; a corner to drag the panel shows up over the game with the mouse
        public int KeyNext { get; set; } public int KeyHide { get; set; } public int KeyTest { get; set; } public int KeyFilm { get; set; } public int KeyLast { get; set; } public int KeyPhoto { get; set; } // shortcut: modifiers * 256 + key, 0 = none
        public const int Own = 4; public static readonly string[] Levels = { Lang.T("Desligado"), "FPS", Lang.T("Inteligente"), Lang.T("Completo"), Lang.T("Meu painel") }, Notes = { Lang.T("Nada sobre o jogo"), Lang.T("Só os quadros por segundo"), Lang.T("Abre quando algo importa"), Lang.T("Todos os monitores"), Lang.T("Você escolhe o que entra") }; // what each one does, in one line
        public static readonly string[][] Starts = { new string[] { "fps", "low" }, new string[] { "fps", "low", "graph", "cput", "cpuu", "gput", "gpuu", "vram", "ram", "tip" }, new string[] { "fps", "low", "frame", "worst", "stutter", "graph", "cput", "cpuu", "cpum", "cpuw", "cpuf", "cores", "gput", "gpuu", "gpum", "gpuw", "gpuf", "vram", "ram", "side", "played", "clock", "tip" } };
        public Hud() { Edge = 18; Scale = 100; Back = 92; Round = 18; Text = Accent = Cpu = Gpu = ""; Bars = Face = Tips = Grip = true; Every = 1; KeyNext = 0x678; KeyTest = 0x679; Pieces = new List<string>(Starts[1]); }
        static int Within(int v, int a, int b) { return Math.Max(a, Math.Min(b, v)); }
        static string Color(string s) { Rgb c; return Rgb.TryHex(s, out c) ? c.Hex() : ""; }
        static int Key(int k) { int key = k & 255, with = k >> 8; return key < 8 || with < 1 || with > 15 || with == 4 ? 0 : k; } // a key on its own, or with Shift only, would be taken from every other program
        public void Repair()
        {
            X = Within(X, 0, 100); Y = Within(Y, 0, 100); Edge = Within(Edge, 0, 80); Scale = Within(Scale, 60, 200); Back = Within(Back, 0, 100); Round = Within(Round, 0, 28); Text = Color(Text); Accent = Color(Accent); Cpu = Color(Cpu); Gpu = Color(Gpu); Shape = Within(Shape, 0, 2); Every = Every == 2 || Every == 5 ? Every : 1;
            CpuWarn = CpuWarn < 60 || CpuWarn > 105 ? 0 : CpuWarn; GpuWarn = GpuWarn < 50 || GpuWarn > 100 ? 0 : GpuWarn; FpsWarn = FpsWarn < 20 || FpsWarn > 360 ? 0 : FpsWarn; KeyNext = Key(KeyNext); KeyHide = Key(KeyHide); KeyTest = Key(KeyTest); KeyFilm = Key(KeyFilm); KeyLast = Key(KeyLast); KeyPhoto = Key(KeyPhoto);
            List<string> l = new List<string>(); if (Pieces != null) foreach (string p in Pieces) if (Metric.Get(p) != null && !l.Contains(p)) l.Add(p); if (l.Count == 0) l.AddRange(Starts[0]); Pieces = l;
        }
        public static string Say(int key)
        {
            if (key == 0) return Lang.T("Sem atalho"); string s = ""; int with = key >> 8, k = key & 255; if ((with & 2) != 0) s += "Ctrl + "; if ((with & 1) != 0) s += "Alt + "; if ((with & 4) != 0) s += "Shift + "; if ((with & 8) != 0) s += "Win + "; string n = ((System.Windows.Forms.Keys)k).ToString(); return s + (n.Length == 2 && n[0] == 'D' && char.IsDigit(n[1]) ? n.Substring(1) : n == "Space" ? Lang.T("Espaço") : n.StartsWith("NumPad") ? "Num " + n.Substring(6) : n);
        }
    }

    /// One thing the own panel can show.
    public sealed class Metric
    {
        public string Id, Group, Name, Short; public Func<Stats, string> Value; public Func<Stats, double> Level; public char Ink; // Level: 0 to 1 for a small bar, null = none; Ink: c processor, g graphics chip, a accent
        static readonly CultureInfo Br = Lang.Culture; static string N(double v, string f) { return v.ToString(f, Br); }
        static Metric Make(string id, string group, string name, string brief, char ink, Func<Stats, string> value, Func<Stats, double> level) { Metric p = new Metric(); p.Id = id; p.Group = group; p.Name = name; p.Short = brief; p.Ink = ink; p.Value = value; p.Level = level; return p; }
        static string Of(double v, string f, string unit) { return v > 0 ? N(v, f) + unit : "–"; }
        public static readonly List<Metric> All = new List<Metric> {
            Make("fps", Lang.T("Quadros"), "FPS", "FPS", 'a', null, null), Make("low", Lang.T("Quadros"), Lang.T("1% mais lentos"), "1%", 'a', delegate(Stats s) { return Of(s.Low, "0", ""); }, null), Make("frame", Lang.T("Quadros"), Lang.T("Tempo de quadro"), Lang.T("Quadro"), 'a', delegate(Stats s) { return s.Fps > 0 ? N(1000 / s.Fps, "0.0") + " ms" : "–"; }, null), Make("worst", Lang.T("Quadros"), Lang.T("Pior quadro"), Lang.T("Pior"), 'a', delegate(Stats s) { return Of(s.Worst, "0", " ms"); }, null), Make("stutter", Lang.T("Quadros"), Lang.T("Engasgos"), Lang.T("Engasgos"), 'a', delegate(Stats s) { return s.Stutters >= 0 ? N(s.Stutters, "0") : "–"; }, null), Make("lock", Lang.T("Quadros"), Lang.T("Limite de FPS"), Lang.T("Limite"), 'a', delegate(Stats s) { return s.Locked > 0 ? s.Locked + "" : Lang.T("Livre"); }, null), Make("graph", Lang.T("Quadros"), Lang.T("Gráfico dos quadros"), Lang.T("Gráfico"), 'a', null, null),
            Make("cput", Lang.T("Processador"), Lang.T("Temperatura do processador"), "CPU", 'c', delegate(Stats s) { return Of(s.CpuTemp, "0", "°"); }, delegate(Stats s) { return (s.CpuTemp - 30) / 70; }), Make("cpuu", Lang.T("Processador"), Lang.T("Uso do processador"), "CPU", 'c', delegate(Stats s) { return s.CpuUse >= 0 ? N(s.CpuUse, "0") + "%" : "–"; }, delegate(Stats s) { return s.CpuUse / 100; }), Make("core", Lang.T("Processador"), Lang.T("Núcleo mais cheio"), Lang.T("Núcleo"), 'c', delegate(Stats s) { return s.Core >= 0 ? N(s.Core, "0") + "%" : "–"; }, delegate(Stats s) { return s.Core / 100; }), Make("cpum", Lang.T("Processador"), Lang.T("Clock do processador"), "CPU", 'c', delegate(Stats s) { return Of(s.CpuMhz / 1000, "0.00", " GHz"); }, null), Make("cpuw", Lang.T("Processador"), Lang.T("Consumo do processador"), "CPU", 'c', delegate(Stats s) { return Of(s.CpuWatts, "0", " W"); }, null), Make("cpuf", Lang.T("Processador"), Lang.T("Ventoinha do processador"), Lang.T("Vent. CPU"), 'c', delegate(Stats s) { return s.FanCpu >= 0 ? s.FanCpu + " rpm" : "–"; }, null), Make("cores", Lang.T("Processador"), Lang.T("Todos os núcleos"), Lang.T("Núcleos"), 'c', null, null),
            Make("gput", Lang.T("Placa de vídeo"), Lang.T("Temperatura da placa"), Lang.T("Placa"), 'g', delegate(Stats s) { return Of(s.GpuTemp, "0", "°"); }, delegate(Stats s) { return (s.GpuTemp - 30) / 70; }), Make("gpuu", Lang.T("Placa de vídeo"), Lang.T("Uso da placa"), Lang.T("Placa"), 'g', delegate(Stats s) { return s.GpuUse >= 0 ? N(s.GpuUse, "0") + "%" : "–"; }, delegate(Stats s) { return s.GpuUse / 100; }), Make("gpum", Lang.T("Placa de vídeo"), Lang.T("Clock da placa"), Lang.T("Placa"), 'g', delegate(Stats s) { return Of(s.GpuMhz, "0", " MHz"); }, null), Make("gpuw", Lang.T("Placa de vídeo"), Lang.T("Consumo da placa"), Lang.T("Placa"), 'g', delegate(Stats s) { return Of(s.GpuWatts, "0", " W"); }, null), Make("gpuf", Lang.T("Placa de vídeo"), Lang.T("Ventoinha da placa"), Lang.T("Vent. placa"), 'g', delegate(Stats s) { return s.FanGpu >= 0 ? s.FanGpu + " rpm" : "–"; }, null), Make("vram", Lang.T("Placa de vídeo"), Lang.T("Memória de vídeo"), "VRAM", 'g', delegate(Stats s) { return s.VideoUsed >= 0 && s.VideoTotal > 0 ? N(s.VideoUsed, "0.0") + " / " + N(s.VideoTotal, "0.0") + " GB" : "–"; }, delegate(Stats s) { return s.VideoTotal > 0 ? s.VideoUsed / s.VideoTotal : 0; }),
            Make("ram", Lang.T("Computador"), Lang.T("Memória RAM"), "RAM", 'a', delegate(Stats s) { return s.FreeGb >= 0 && s.TotalGb > 0 ? N(s.TotalGb - s.FreeGb, "0.0") + " / " + N(s.TotalGb, "0.0") + " GB" : "–"; }, delegate(Stats s) { return s.TotalGb > 0 && s.FreeGb >= 0 ? 1 - s.FreeGb / s.TotalGb : 0; }), Make("side", Lang.T("Computador"), Lang.T("Quem segura o FPS"), Lang.T("Limita"), 'a', delegate(Stats s) { double b = Overlay.Balance(s); return s.Locked > 0 ? Lang.T("Limite") : double.IsNaN(b) ? "–" : b < -.25 ? Lang.T("Processador") : b > .25 ? Lang.T("Placa") : Lang.T("Equilibrado"); }, null), Make("plug", Lang.T("Computador"), Lang.T("Energia"), Lang.T("Energia"), 'a', delegate(Stats s) { return s.Unplugged ? Lang.T("Bateria") : Lang.T("Tomada"); }, null), Make("played", Lang.T("Computador"), Lang.T("Tempo de jogo"), Lang.T("Jogando"), 'a', delegate(Stats s) { return s.Played >= 3600 ? s.Played / 3600 + " h " + s.Played % 3600 / 60 + " min" : Math.Max(0, s.Played) / 60 + " min"; }, null), Make("clock", Lang.T("Computador"), Lang.T("Relógio"), Lang.T("Hora"), 'a', delegate(Stats s) { return Clock.Hour(DateTime.Now); }, null), Make("tip", Lang.T("Computador"), Lang.T("Avisos do assistente"), Lang.T("Avisos"), 'a', null, null) };
        public static Metric Get(string id) { return All.Find(delegate(Metric p) { return p.Id == id; }); }
        /// Whether the number should call attention, by the user's own limits or by the monitor's when there are none.
        public static bool Alarm(string id, Hud h, Stats s) { return id == "cput" ? h.CpuWarn > 0 ? s.CpuTemp >= h.CpuWarn : s.CpuHot : id == "gput" ? h.GpuWarn > 0 ? s.GpuTemp >= h.GpuWarn : s.Near || s.GpuHot : id == "fps" ? h.FpsWarn > 0 && s.Fps > 0 && s.Fps < h.FpsWarn : id == "vram" ? s.VideoTotal > 0 && s.VideoUsed >= s.VideoTotal * .95 : id == "ram" && s.FreeGb >= 0 && s.FreeGb < Stats.LowMemory; }
    }
}
