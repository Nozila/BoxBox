using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// The example computer of the pictures that go to the page of the project: a high-end one. Like every example, it
    /// exists only for pictures; Only() refuses it in the program that people open.
    sealed partial class Ui
    {
        internal static bool Grand; const string RigKey = "cyberpunk-2077", RigGame = "Cyberpunk 2077";
        static Stats Rig(bool playing)
        {
            Only(); Stats s = new Stats(); s.Ceiling = 95; s.Thermo = "ready"; s.Ready = true; s.Mode = 2; s.Charge = -1; s.TotalGb = 63.2; s.VideoTotal = 32; s.Hz = 240; s.Margin = 26;
            if (!playing) { s.Margin = 53; s.CpuTemp = 41; s.CpuMhz = 4720; s.CpuWatts = 28; s.CpuUse = 3; s.GpuTemp = 34; s.GpuMhz = 412; s.GpuWatts = 27; s.GpuUse = 1; s.FreeGb = 49.8; s.FanCpu = 720; s.FanGpu = 0; s.VideoUsed = 1.9; s.Core = 11; s.Cores = new int[] { 11, 4, 9, 3, 7, 2, 6, 1, 3, 2, 4, 1, 2, 1, 3, 1 }; return s; }
            s.Game = "Cyberpunk2077.exe"; s.Key = RigKey; s.Name = RigGame; s.Played = 4320; s.CpuTemp = 63; s.CpuMhz = 5225; s.CpuWatts = 82; s.CpuUse = 38; s.GpuTemp = 61; s.GpuMhz = 2805; s.GpuWatts = 448; s.GpuUse = 98; s.FanCpu = 1180; s.FanGpu = 1460; s.FreeGb = 38.6; s.VideoUsed = 17.4; s.Fps = 187; s.Low = 152; s.Stutters = 0; s.Worst = 7.4; s.Core = 74; s.Cores = new int[] { 74, 31, 68, 28, 63, 26, 59, 24, 52, 22, 48, 20, 44, 19, 41, 17 };
            Random r = new Random(5); List<int> u = new List<int>(), p = new List<int>(); double v = 10000 / s.Fps; for (int i = 0; i < 120; i++) { v += (10000 / s.Fps - v) * .1 + (r.NextDouble() - .5) * 4; u.Add((int)v); p.Add((int)(v * (r.NextDouble() < .04 ? 1.32 : 1.12))); } s.Usual = u.ToArray(); s.Peaks = p.ToArray(); Watcher w = new Watcher(); for (int i = 0; i < 90; i++) { Stats t = Parse(s); t.Core += r.Next(-6, 3); t.GpuUse = Math.Min(100, t.GpuUse + r.Next(-3, 3)); w.Add(t); } w.Add(s); return s;
        }
        static string[][] RigChecks()
        {
            Only(); return new string[][] { new string[] { "warn", Lang.T("Memória RAM"), "64 GB" + Lang.T(" a ") + "4800 MT/s", Lang.T("O pente é vendido como 6000 MT/s e está mais lento. Costuma ser o perfil XMP ou EXPO desligado na BIOS."), null, null }, new string[] { "good", Lang.T("Taxa da tela"), "240 Hz", Lang.T("É a mais alta que a tela aceita nesta resolução."), null, null }, new string[] { "good", "Resizable BAR", Lang.T("Ligado"), Lang.T("O processador enxerga a memória de vídeo inteira de uma vez."), null, null }, new string[] { "good", Lang.T("Ligação da placa"), "PCIe 5.0 x16", Lang.T("Todas as pistas que ela aceita estão em uso."), null, null }, new string[] { "info", Lang.T("Agendamento de GPU por hardware"), Lang.T("Ligado"), Lang.T("A geração de quadros da NVIDIA precisa dele."), null, null } };
        }
        static object[][] RigAlerts()
        {
            Only(); return new object[][] { new object[] { "video", RigKey, RigGame, Lang.T("Memória de vídeo quase cheia"), "2026-12-25 16:20:00", "2026-12-25 16:32:00", 2, 720, Lang.T("30,9 GB em uso"), Lang.T("17,4 GB em uso"), false }, new object[] { "cap", RigKey, RigGame, Lang.T("Tela presa em 60 Hz"), "2026-12-24 20:02:00", "2026-12-24 20:06:00", 1, 240, "60 Hz", "240 Hz", false }, new object[] { "ram", "alan-wake-2", "Alan Wake 2", Lang.T("RAM quase no fim"), "2026-12-23 21:05:00", "2026-12-23 21:14:00", 1, 540, Lang.T("2,1 GB livres"), Lang.T("38,6 GB livres"), false } };
        }
        static Book RigBook()
        {
            Only(); Book b = new Book(); b.Facts.Hz = 240; b.Facts.VideoTotal = 32; foreach (object[] v in new object[][] { new object[] { RigKey, RigGame, "Cyberpunk2077.exe", 5230.0, "2026-12-25 16:40:00" }, new object[] { "alan-wake-2", "Alan Wake 2", "AlanWake2.exe", 1310.0, "2026-12-23 21:05:00" }, new object[] { "counter-strike-2", "Counter-Strike 2", "cs2.exe", 20460.0, "2026-12-24 22:10:00" } }) { GameInfo g = new GameInfo(); g.Name = (string)v[1]; g.Path = @"D:\Jogos\" + v[1] + @"\" + v[2]; g.Before = (int)(double)v[3]; g.BeforeFrom = "Steam"; g.Last = (string)v[4]; b.Games[(string)v[0]] = g; }
            for (int k = 0; k < 4; k++) { Stats s = Rig(true); Session x = new Session(); x.Id = s.Key; x.Game = s.Game; x.Name = s.Name; x.Start = (25 - k) + "/12 " + (17 - k) + ":10"; x.When = "2026-12-" + (25 - k) + " " + (17 - k) + ":10:00"; s.Fps -= k * 3; for (int i = 0; i < 2400 + k * 900; i++) { s.Stutters = i / 900; x.Add(s, 1); } b.Sessions.Add(x); }
            List<Moment> m = new List<Moment>(); Random r = new Random(9); for (int i = 0; i < 400; i++) { Moment t = new Moment(); t.At = i * 5; t.Fps = 184 + 14 * Math.Sin(i / 30.0) + r.NextDouble() * 8; t.Low = t.Fps * .82; t.Worst = 1000 / t.Fps * 1.25; t.CpuTemp = 62; t.CpuMhz = 5225; t.GpuTemp = 61; t.GpuUse = 98; t.GpuMhz = 2805; t.FreeGb = 38; t.Video = 17; t.Core = 70; t.GpuLimit = 1; m.Add(t); } b.Moments[RigKey] = m; b.Played[RigKey] = new List<List<Moment>> { m };
            b.Tests.Add(Imagined(RigKey, RigGame, null, "2026-12-25 16:40:00", 5.3, false, 4)); b.Tests.Add(Imagined(RigKey, RigGame, null, "2026-12-25 16:22:00", 6.1, false, 8)); b.Tests.Add(Imagined("counter-strike-2", "Counter-Strike 2", null, "2026-12-24 22:05:00", 2.6, false, 3)); b.Think(new DateTime(2026, 12, 25, 18, 0, 0)); return b;
        }
    }
}
