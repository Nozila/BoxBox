using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BoxBox
{
    /// What a person does to play well: recordings that repeat, files of other programs, the driver a game asks for, the overlay.
    static partial class Tests
    {
        static Test Lap_(int minute, double ms) { Test t = Ui.Imagined("lua-torta", "Lua Torta", null, "2026-12-20 20:" + minute.ToString("00") + ":00", ms, false, 7); return t; }
        static void Laps_()
        {
            bool real; List<Test> l = new List<Test> { Lap_(1, 10) }; Laps a = Laps.Of(l[0], l); Check("repetições: uma só pede mais duas", a.All.Count == 1 && a.Missing == 2 && a.Title == Lang.T("Gravado uma vez só"));
            l.Add(Lap_(5, 10.05)); l.Add(Lap_(9, 10.1)); a = Laps.Of(l[0], l); Check("repetições: três parecidas bastam (" + a.Fps.ToString("0.0") + ")", a.Good == 3 && a.Missing == 0 && a.Odd.Count == 0 && Math.Abs(a.Fps - l[1].Sum.Fps) < .01 && !a.Loose);
            l.Add(Lap_(13, 12)); a = Laps.Of(l[0], l); Check("repetições: a que fugiu fica fora da conta e é dita", a.Odd.Count == 1 && a.Odd[0] == l[3] && a.Good == 3 && a.Text.Contains("3%"));
            Test cut = Lap_(15, 14), other = Lap_(17, 10); cut.Cut = true; other.Settings = new Dictionary<string, string> { { "Sombra", "Alta" } }; l.Add(cut); l.Add(other); Check("repetições: interrompida e com outro ajuste não entram", Laps.Of(l[0], l).All.Count == 4 && Laps.Of(other, l).All.Count == 1);
            List<Test> wild = new List<Test> { Lap_(1, 8), Lap_(2, 10), Lap_(3, 12) }; a = Laps.Of(wild[0], wild); Check("repetições: quando todas discordam, ninguém é o errado", a.Odd.Count == 0 && a.Loose);
            List<Test> mix = new List<Test>(); for (int i = 0; i < 4; i++) { mix.Add(Lap_(i, 10 + i * .02)); Test q = Lap_(20 + i, 9 + i * .02); q.Offset = 90; mix.Add(q); } Laps slow = Laps.Of(mix[0], mix), fast = Laps.Of(mix[1], mix); string say = Laps.Compare(fast, slow, out real); Check("grupos: quatro contra quatro sem mistura é ganho de verdade", real && say.StartsWith("+")); mix.RemoveRange(6, 2); say = Laps.Compare(Laps.Of(mix[1], mix), Laps.Of(mix[0], mix), out real); Check("grupos: três contra três ainda não é prova", !real && say != null); Check("grupos: o mesmo grupo não se compara com ele", Laps.Compare(slow, slow, out real) == null);
            Figures f = l[0].Sum; Check("tempo abaixo de uma taxa", f.Under(10) == 0 && f.Under(1000) > .999 && f.Under(60) < f.Under(110));

            string folder = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(folder); string bad; try
            {
                string file = Path.Combine(folder, "a.csv"); File.WriteAllText(file, LapFile.Csv(l[0])); List<Test> back = LapFile.Read(file, delegate(string n) { return n == "Lua Torta" ? "lua-torta" : null; }, out bad); Check("exporta e abre de volta com os mesmos quadros", bad == null && back.Count == 1 && back[0].Frames.Length == l[0].Frames.Length && Math.Abs(back[0].Sum.Fps - f.Fps) < .01 && back[0].Key == "lua-torta");
                StringBuilder two = new StringBuilder("//Comentário\r\nApplication,ProcessID,SwapChainAddress,FrameTime,CPUBusy\r\n"); for (int i = 0; i < 900; i++) { two.Append("luatorta.exe,10,0xA,16.6667,9\r\n"); if (i % 3 == 0) two.Append("area.exe,11,0xB,50,NA\r\n"); if (i == 5) two.Append("luatorta.exe,10,0xA,NA,NA\r\n"); } File.WriteAllText(file, two.ToString().Substring(two.ToString().IndexOf("Application"))); back = LapFile.Read(file, null, out bad); Check("PresentMon novo: fica o programa que mais desenhou", back.Count == 1 && back[0].Name == "luatorta" && back[0].Frames.Length == 900 && Math.Abs(back[0].Sum.Fps - 60) < .1 && back[0].From == "PresentMon");
                StringBuilder ms = new StringBuilder(); for (int i = 0; i < 1500; i++) ms.Append(i == 0 ? "" : ",").Append(i % 2 == 0 ? "10.0" : "10"); string run = "{\"CaptureData\":{\"MsBetweenPresents\":[" + ms + "]},\"SensorData\":null}"; file = Path.Combine(folder, "b.json"); File.WriteAllText(file, "{\"Hash\":\"x\",\"Info\":{\"GameName\":\"Lua Torta\",\"ProcessName\":\"luatorta\",\"CreationDate\":\"2026-12-20T21:10:00\",\"GPUDriverVersion\":\"600.10\"},\"Runs\":[" + run + "," + run + "]}"); back = LapFile.Read(file, null, out bad); Check("CapFrameX: cada repetição do arquivo vira uma gravação", back.Count == 2 && back[0].When == "2026-12-20 21:10:00" && back[0].Driver == "600.10" && back[1].Frames.Length == 1500 && Laps.Of(back[0], back).All.Count == 2);
                string keep = Path.Combine(folder, "testes"); Check("a medição de fora é guardada e lida como as daqui", back[0].Save(keep) && back[1].Save(keep) && l[0].Save(keep) && Test.Load(keep).Count == 3 && Test.Load(keep).FindAll(delegate(Test t) { return t.From == "CapFrameX"; }).Count == 2);
                foreach (string junk in new string[] { "", "oi", "{", "{\"Runs\":3}", "a,b\n1,2", "Application,MsBetweenPresents\nx,abc" }) { File.WriteAllText(file, junk); back = LapFile.Read(file, null, out bad); if (back.Count != 0 || bad == null) Check("arquivo estranho é recusado com motivo: " + junk, false); } Check("arquivo que não é medição é recusado com motivo", true); LapFile.Read(Path.Combine(folder, "nada.csv"), null, out bad); Check("arquivo que sumiu também", bad != null);
            }
            finally { Wipe(folder); }
        }
        static void Stuck_()
        {
            DriverNews n = new DriverNews { Version = "622.10", Date = "2026 dezembro 20", Page = "https://www.nvidia.com/x" }; DriverRelease r = new DriverRelease { Version = "622.10" }; r.Games.Add("Lua Torta"); n.All.Add(r); Func<string, string, DriverNews, bool, bool, Stuck> see = delegate(string game, string here, DriverNews news, bool fell, bool swapped) { return Stuck.Of(game, "NVIDIA", here, "2026-05-05", news, fell, swapped, false); };
            Stuck k = see("Lua Torta", "596.49", n, true, false); Check("jogo que não abre: instalada, mais nova e a página: " + k.Text, k.State == "newer" && k.Here == "596.49" && k.There == "622.10" && k.Page == n.Page && k.Cited && k.Text.Contains("622.10")); Check("outro jogo que não abre não é dito nas notas", !see("Rio Torto", "596.49", n, true, false).Cited && see("Rio Torto", "596.49", n, true, false).State == "newer");
            Check("jogo que abre bem não ganha cartão", see("Rio Torto", "596.49", n, false, false) == null && see("Lua Torta", "622.10", n, false, false) == null); k = see("Lua Torta", "596.49", n, false, false); Check("driver preparado para o jogo é avisado antes da queda", k != null && !k.Fell && k.Title.Contains("Lua Torta")); Check("com o mais novo, a causa é outra", see("Lua Torta", "622.10", n, true, false).State == "same" && see("Lua Torta", "630.00", n, true, false).State == "same");
            k = see("Lua Torta", "622.10", n, true, true); Check("driver trocado depois: abrir de novo", k.Text.StartsWith(Lang.T("O driver foi trocado depois da queda. Abra o jogo de novo antes de mexer em mais nada."))); Check("sem resposta e com erro", see("Lua Torta", "596.49", null, true, false).State == "none" && see("Lua Torta", "596.49", new DriverNews { Problem = "x" }, true, false).Text == "x" && Stuck.Of("Lua Torta", "NVIDIA", "596.49", null, null, true, false, true).State == "asking"); Check("sem placa conhecida não há cartão", Stuck.Of("Lua Torta", null, "1.0", null, n, true, false, false) == null);
            DriverNews a = Stuck.Radeon("<a href=\"https://drivers.amd.com/x/amd-software-adrenalin-edition-26.9.2-minimalsetup-1_web.exe\"> <a href=\"https://drivers.amd.com/x/amd-software-adrenalin-edition-26.12.1-minimalsetup-2_web.exe\">"); Check("AMD: a mais nova pela página oficial", a.Version == "26.12.1" && a.Problem == null && Stuck.Radeon("nada").Problem != null && Stuck.Radeon(null).Problem != null);
            Check("AMD: só compara quando a numeração é a mesma", Stuck.Of("Lua Torta", "AMD", "26.9.2", null, a, true, false, false).State == "newer" && Stuck.Of("Lua Torta", "AMD", "26.12.1", null, a, true, false, false).State == "same"); k = Stuck.Of("Lua Torta", "AMD", "32.0.21025.1024", null, a, true, false, false); Check("AMD: a numeração do Windows não vira conclusão", k.State == "unsure"); Check("Intel: só a página oficial", Stuck.Of("Lua Torta", "Intel", "32.0.101.7095", null, null, true, false, false).Page.StartsWith("https://www.intel.com/"));
        }
    }
}
