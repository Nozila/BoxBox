using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// One minute of an invented match, the same for everybody, that begins again without a seam. It shows what each panel of the overlay is for: a calm stretch, a drop with stutters, the processor at its limit, the graphics chip warming up, the memory filling, and back.
    /// The numbers hold together: a frame rate that falls is a frame time that rises, the watts follow the use, and the heat takes its time to come and to go.
    internal static class Rehearsal
    {
        internal const int Long = 60; const int Fps = 0, Gpu = 1, Core = 2, Cpu = 3, Free = 4, Video = 5, GpuTemp = 6, CpuTemp = 7, Low = 8, Worst = 9, Bumps = 10, FanGpu = 11, FanCpu = 12;
        // second, frame rate, use of the graphics chip, busiest core, use of the processor, free memory, memory of the graphics chip
        static readonly double[][] Keys = {
            new double[] { 0, 112, 84, 68, 44, 5.6, 5.4 }, new double[] { 9, 114, 85, 66, 43, 5.5, 5.5 }, new double[] { 10, 74, 60, 90, 70, 5.4, 5.6 }, new double[] { 12, 66, 56, 93, 74, 5.3, 5.7 }, new double[] { 15, 108, 82, 72, 48, 5.2, 5.7 }, new double[] { 19, 111, 83, 74, 48, 5.2, 5.7 },
            new double[] { 22, 86, 71, 99, 67, 5.1, 5.8 }, new double[] { 31, 82, 69, 99, 68, 5.0, 5.8 }, new double[] { 34, 104, 95, 72, 49, 4.9, 6.0 }, new double[] { 36, 96, 98, 65, 45, 4.8, 6.3 }, new double[] { 43, 88, 99, 63, 43, 3.6, 6.7 }, new double[] { 46, 90, 96, 67, 46, 1.2, 6.8 },
            new double[] { 52, 92, 92, 69, 47, 1.1, 6.8 }, new double[] { 55, 106, 85, 72, 48, 4.4, 6.0 }, new double[] { 60, 112, 84, 68, 44, 5.6, 5.4 } };
        // the second and the worst frame in it, in milliseconds
        static readonly int[][] Hard = { new int[] { 10, 96 }, new int[] { 11, 71 }, new int[] { 12, 52 }, new int[] { 24, 38 }, new int[] { 29, 41 }, new int[] { 48, 57 }, new int[] { 51, 44 } };
        internal static readonly object[][] Parts = { new object[] { 0, Lang.T("Trecho calmo") }, new object[] { 10, Lang.T("Queda de FPS com engasgos") }, new object[] { 15, Lang.T("Trecho calmo") }, new object[] { 21, Lang.T("Processador no limite") }, new object[] { 34, Lang.T("Placa esquentando") }, new object[] { 45, Lang.T("Memória enchendo") }, new object[] { 53, Lang.T("Voltando ao normal") } };
        /// What is happening at that second, in few words.
        internal static string Part(int t) { t = Turn(t); string s = ""; foreach (object[] p in Parts) if ((int)p[0] <= t) s = (string)p[1]; return s; }
        static int Turn(int t) { return (t % Long + Long) % Long; }
        static double[][] road; static Stats[] told;
        static double Wave(int t, int a, int b) { return Math.Sin(2 * Math.PI * a * t / Long) * .5 + Math.Sin(2 * Math.PI * b * t / Long + 1) * .5; } // whole turns in a minute, or the end would not meet the beginning
        static double[][] Road()
        {
            if (road != null) return road; double[][] r = new double[13][]; for (int i = 0; i < r.Length; i++) r[i] = new double[Long]; for (int t = 0; t < Long; t++)
            {
                int k = 0; while (Keys[k + 1][0] <= t) k++; double x = (t - Keys[k][0]) / (Keys[k + 1][0] - Keys[k][0]); x = x * x * (3 - 2 * x); for (int i = 0; i < 6; i++) r[i][t] = Keys[k][i + 1] + (Keys[k + 1][i + 1] - Keys[k][i + 1]) * x;
                r[Fps][t] += Wave(t, 7, 19) * 5; r[Gpu][t] = Math.Min(99, r[Gpu][t] + Wave(t, 11, 17) * 1.4); r[Core][t] = r[Core][t] > 96 ? 98 + Math.Round(1.5 + 1.5 * Wave(t, 9, 13)) * .66 : r[Core][t] + Wave(t, 9, 13) * 4; r[Cpu][t] += Wave(t, 8, 21) * 2.5; r[Worst][t] = 1000 / r[Fps][t] * (1.18 + .1 * Wave(t, 6, 23)); r[Bumps][t] = t == 0 ? 0 : r[Bumps][t - 1];
                foreach (int[] h in Hard) if (h[0] == t) { r[Worst][t] = h[1]; r[Bumps][t] += h[1] > 90 ? 2 : 1; }
            }
            // what is slow: three turns, so that the first second already knows the last one
            double hot = 70, warm = 72, low = 85, wind = 70, breeze = 72; for (int i = 0; i < Long * 3; i++) { int t = i % Long; double g = r[Gpu][t] >= 84 ? 71 + (r[Gpu][t] - 84) * 1.05 : 71 - (84 - r[Gpu][t]) * .4, want = Math.Min(r[Fps][t] * .8, 1300 / r[Worst][t]); hot += (g - hot) / 5; warm += (52 + r[Cpu][t] * .44 - warm) / 4; low += (want - low) / (want < low ? 1.6 : 6); wind += (hot - wind) / 5; breeze += (warm - breeze) / 5; r[GpuTemp][t] = hot; r[CpuTemp][t] = warm; r[Low][t] = Math.Min(low, r[Fps][t] * .86); r[FanGpu][t] = 2700 + (wind - 60) * 72; r[FanCpu][t] = 2900 + (breeze - 60) * 66; } return road = r;
        }
        /// The readings at that second. After the minute it goes on counting: only what adds up tells one turn from the next.
        internal static Stats At(int second)
        {
            double[][] r = Road(); int t = Turn(second), turns = (second - t) / Long; Stats s = new Stats(); s.Game = "demo.exe"; s.Key = "demo"; s.Name = Lang.T("Partida de exemplo"); s.Played = 1800 + second; s.Fps = r[Fps][t]; s.Low = r[Low][t]; s.Mean = 98; s.Lowest = s.Low * .74; s.Worst = r[Worst][t]; s.Stutters = 4 + turns * r[Bumps][Long - 1] + r[Bumps][t]; s.Lag = 1600 / s.Fps + 7;
            s.GpuUse = r[Gpu][t]; s.GpuTemp = r[GpuTemp][t]; s.GpuHot = s.GpuTemp >= 83; s.GpuMhz = 2460 - Math.Max(0, s.GpuTemp - 62) * 9; s.VideoMhz = 7001; s.GpuWatts = 16 + s.GpuUse * .78; s.FanGpu = (int)r[FanGpu][t] / 10 * 10; s.CpuUse = r[Cpu][t]; s.CpuTemp = r[CpuTemp][t]; s.CpuMhz = 4650 - s.CpuUse * 9; s.CpuWatts = 14 + s.CpuUse * .52; s.FanCpu = (int)r[FanCpu][t] / 10 * 10; s.Core = Math.Min(100, r[Core][t]); s.TotalGb = 16; s.FreeGb = r[Free][t]; s.VideoTotal = 8; s.VideoUsed = r[Video][t]; s.Hz = 144; s.Ceiling = 95; if (s.FreeGb < 3) s.Heavy.Add(Lang.T("navegador, 2,8 GB"));
            s.Cores = new int[16]; for (int i = 0; i < 16; i++) s.Cores[i] = (int)Math.Max(6, Math.Min(94, s.CpuUse * (.72 + .5 * Wave(t + i * 7, 5 + i % 4, 12 + i % 5)))); s.Cores[2] = (int)s.Core; s.Usual = new int[120]; s.Peaks = new int[120]; for (int i = 0; i < 120; i++) { int at = Turn(t - 119 + i); s.Usual[i] = (int)(10000 / r[Fps][at]); s.Peaks[i] = (int)(r[Worst][at] * 10); } return s;
        }
        /// The same, with what the assistant says of it. It is the watcher of the real matches that judges, over the minute before and this one, so the panel opens and closes by the rules it has in a game.
        internal static Stats Told(int second)
        {
            if (told == null) { Stats[] all = new Stats[Long]; DateTime clock = new DateTime(2026, 1, 1); Watcher eyes = new Watcher(); eyes.Clock = delegate { return clock; }; for (int i = 0; i < Long * 3; i++) { Stats x = At(i); eyes.Add(x); clock = clock.AddSeconds(1); if (i >= Long * 2) all[i - Long * 2] = x; } told = all; }
            Stats s = At(second), w = told[Turn(second)]; s.Say = w.Say; s.SayMore = w.SayMore; s.SayKind = w.SayKind; s.Warns = w.Warns; s.Turn = w.Turn; s.Past = w.Past; s.Lately = w.Lately; return s;
        }
    }
}
