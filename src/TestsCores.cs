using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// What Windows answers about a made-up processor: each core with its class, its mask of threads and its group.
        static byte[] CoreBytes_(params int[][] cores) { byte[] b = new byte[cores.Length * 48]; for (int i = 0; i < cores.Length; i++) { Put_(b, i * 48 + 4, 48); b[i * 48 + 9] = (byte)cores[i][0]; Put_(b, i * 48 + 32, cores[i][1]); b[i * 48 + 40] = (byte)cores[i][2]; } return b; }
        static Dictionary<string, double> Speeds_(params double[] v) { Dictionary<string, double> d = new Dictionary<string, double>(); for (int i = 0; i < v.Length; i++) d["0," + i] = v[i]; d["_Total"] = 999; d["0,_Total"] = 999; return d; }
        static void Cores_()
        {
            List<Heart> l = Heart.Parse(CoreBytes_(new int[] { 1, 3, 0 }, new int[] { 1, 12, 0 }, new int[] { 0, 16, 0 }, new int[] { 0, 32, 0 })), same = Heart.Parse(CoreBytes_(new int[] { 0, 3, 0 }, new int[] { 0, 12, 0 }));
            Check("núcleos: quem é rápido, quem é pequeno e as linhas de cada um", l.Count == 4 && Heart.Mixed(l) && l[1].Threads.Count == 2 && l[1].Threads[0] == 2 && l[3].Threads[0] == 5 && l[3].Rank == 0 && !Heart.Mixed(same)); Check("núcleos: resposta cortada não quebra", Heart.Parse(new byte[20]).Count == 0 && Heart.Parse(new byte[96]).Count == 0 && !Heart.Mixed(new List<Heart>()));
            Dictionary<string, double> now = Speeds_(180, 150, 170, 140, 110, 130); double[] top = Heart.Peaks(l, now); Check("núcleos: o maior de cada tipo, sem a soma", top[0] == 180 && top[1] == 130 && Heart.Fast(l, now) == 175); Check("núcleos: sem contador, sem número", Heart.Fast(l, Speeds_()) == -1 && Heart.Peaks(l, Speeds_())[0] == -1); Check("núcleos: no resumo, " + Ui.CoresNow(l), Ui.CoresNow(l).StartsWith("2") && Ui.CoresNow(same).StartsWith("2") && Ui.CoresNow(l) != Ui.CoresNow(same));
            Check("número da linha pelo nome do contador", Rein.First("0,7") == 7 && Rein.First("0,_Total") == -1 && Rein.First("_Total") == -1 && Rein.First("1,3") == -1 && Rein.First(null) == -1);

            string xml = "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><EventData><Data Name='Group'>0</Data><Data Name='Number'>9</Data><Data Name='NominalFrequency'>2000</Data><Data Name='MaximumPerformancePercent'>150</Data></EventData></Event>", who; Check("o que o fabricante disse ao Windows na partida", Ratio.Read(xml, out who) == 3000 && who == "0,9" && Ratio.Read("<Event/>", out who) == 0);
            Func<double, double, Dictionary<string, double>> said = delegate(double fast, double small) { return Speeds_(fast, fast, fast, fast, small, small); }; Check("proporção informada: a tabela da placa-mãe vence quando as duas concordam", Math.Abs(Ratio.From(l, said(4700, 3000), 4500) - 3000 / 4500.0) < .001 && Math.Abs(Ratio.From(l, said(4700, 3000), 0) - 3000 / 4700.0) < .001 && Math.Abs(Ratio.From(l, said(4700, 3000), 9000) - 3000 / 4700.0) < .001); Check("proporção informada: núcleos iguais ou sem resposta não dizem nada", Ratio.From(same, said(4000, 4000), 0) == 0 && Ratio.From(l, Speeds_(), 0) == 0);

            Ratio b = new Ratio(null, "x", true); Check("sem saber, os pequenos não são segurados a mais", b.Share == 1 && b.By == ""); b.Told(.7); Check("antes de medir vale o que o fabricante informou", b.Share == .7 && b.By == "told"); for (int i = 0; i < 500; i++) b.Add(180, 135, 1); Check("medição curta ainda não decide", b.By == "told"); for (int i = 0; i < 200; i++) b.Add(120, 90, 1); Check("medido: " + b.Share, b.By == "seen" && Math.Abs(b.Share - .75) < .001);
            b.Add(180, 180, 1); Check("um número estranho sozinho não muda nada", Math.Abs(b.Share - .75) < .001); b = new Ratio(null, "x", true); b.Told(.7); for (int i = 0; i < 700; i++) b.Add(180, 100, 1); Check("se os pequenos nunca trabalharam a fundo, a conta não os enfraquece", b.Share == .7 && b.By == "told"); b = new Ratio(null, "x", true); for (int i = 0; i < 300; i++) b.Add(-1, -1, 1); Check("sem leitura não aprende", b.By == ""); b = new Ratio(null, "x", false); for (int i = 0; i < 700; i++) b.Add(180, 100, 1); Check("núcleos iguais: o mesmo limite para todos", b.Share == 1 && b.By == "same");
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-nucleos-" + Guid.NewGuid()), file = Path.Combine(dir, "nucleos.json"); Directory.CreateDirectory(dir); try { b = new Ratio(file, "x", true); for (int i = 0; i < 800; i++) b.Add(200, 160, 1); Check("a medida volta do disco, e outro processador começa do zero", new Ratio(file, "x", true).By == "seen" && new Ratio(file, "x", true).Share == .8 && new Ratio(file, "y", true).By == ""); File.WriteAllText(file, "{quebrado"); Check("arquivo quebrado começa de novo", new Ratio(file, "x", true).Share == 1); } finally { Wipe(dir); }
            foreach (string by in new string[] { "same", "seen", "told", "" }) if (by == "seen" || by == "told") Check("a página diz de onde veio: " + by, Ui.BlendSays(by, .73).Contains("73%")); else Check("a página não inventa número: " + by, !Ui.BlendSays(by, 1).Contains("%"));
            double kept = Chip.Share; try { Chip.Share = .5; Check("o limite dos pequenos segue o que foi medido", Chip.Small(3000) == (Chip.Mixed ? 1500 : 3000)); } finally { Chip.Share = kept; } Check("neste computador: " + Heart.Here.Count + " núcleos, " + Ui.CoresNow(Heart.Here), Heart.Here.Count <= Environment.ProcessorCount);
            using (Counters c = new Counters()) { Stats s = new Stats(); c.Read(s); System.Threading.Thread.Sleep(700); s = new Stats(); c.Read(s); if (s.Clocks == null) log.Add("PULADO clock por núcleo: este Windows não respondeu"); else { int most = 0; foreach (int m in s.Clocks) most = Math.Max(most, m); Check("clock por núcleo: até " + most + " MHz, média dos rápidos " + s.CpuMhz.ToString("0"), most > 0 && s.CpuMhz > 0 && s.CpuMhz <= most * 1.05); } }
        }
    }
}
