using System;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// When each part may rest, and that what may not rest does not.
        static void Repose_()
        {
            Check("repouso: luz normal que cabe na conta continua em 15", Repose.Light(15, false, 0, "wave", 60, 0, 1) == 15 && Repose.Light(15, false, 0, "wave", 60, 0, 0) == 15);
            double heavy = Repose.Light(15, false, 0, "wave", 60, 0, 4.4); Check("repouso: luz cara desce, sem passar de 8 nem de um passo que se vê (" + heavy.ToString("0.0") + ")", heavy >= 8 && heavy < 15 && Renderer.Rate(60) * 72 / heavy <= Repose.Turn + .01);
            Check("repouso: arco-íris rápido não perde quadros", Repose.Light(15, false, 0, "wave", 100, 0, 9) == 15); Check("repouso: econômica e máxima são o que a pessoa pediu", Repose.Light(8, false, 0, "wave", 20, 0, 9) == 8 && Repose.Light(30, false, 0, "wave", 20, 0, 9) == 30);
            foreach (string e in new string[] { "audio", "typing", "keys", "heart", "storm", "breath", "fire", "aurora", "screen", "cpu", "heat", "static" }) Check("repouso: " + e + " não perde quadros por custo", Repose.Light(15, false, 0, e, 20, 2, 9) == 15);
            Check("repouso: com jogo 6, sem ninguém 6 e depois 3", Repose.Light(15, true, 0, "wave", 60, 0, 1) == 6 && Repose.Light(30, false, 121, "wave", 60, 0, 1) == 6 && Repose.Light(15, false, 601, "wave", 60, 0, 4.4) == 3 && Repose.Light(30, false, 120, "wave", 60, 0, 1) == 30);

            Check("repouso: tela apagada para o enfeite, e só com a luz já acesa", Repose.Holds("wave", true, true) && Repose.Holds("breath", true, true) && !Repose.Holds("wave", false, true) && !Repose.Holds("wave", true, false));
            foreach (string e in new string[] { "audio", "typing", "keys", "cpu", "heat" }) Check("repouso: " + e + " segue com a tela apagada", !Repose.Holds(e, true, true));
            Check("repouso: o assistente só pisca para alguém", Repose.Blinks(5, false) && !Repose.Blinks(120, false) && !Repose.Blinks(5, true));
            Check("repouso: modo e ventoinhas na hora com jogo ou janela", Repose.Panel(true, false, 900, true) == 0 && Repose.Panel(false, true, 5, false) == 2000 && Repose.Panel(false, true, 300, false) == 5000 && Repose.Panel(false, true, 5, true) == 5000 && Repose.Panel(false, false, 5, false) == 5000);
            { Stats told = null; Config c = new Config(); c.GameMode = false; c.Thermostat = false; Func<bool> card = Motor.OnCard; bool busy = false; try { Motor.OnCard = delegate { return busy; }; using (Monitor m = new Monitor(new Board(), new FakeGpu(), null, c, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "boxbox-repouso-" + Guid.NewGuid().ToString("N") + ".json"))) { m.Report = delegate(Stats s) { told = s; }; m.Watching = true; m.Start(); Func<Predicate<Stats>, bool> soon = delegate(Predicate<Stats> p) { for (int i = 0; i < 160; i++) { Stats s = told; if (s != null && p(s)) return true; System.Threading.Thread.Sleep(50); } return false; }; bool read = soon(delegate(Stats s) { return s.TotalGb > 0; }); m.Watching = false; bool gone = soon(delegate(Stats s) { return s.TotalGb <= 0 && s.GpuTemp < 0; }); busy = true; bool back = soon(delegate(Stats s) { return s.TotalGb > 0; }); Check("sem ninguém olhando, o último número não fica como se fosse de agora, e a IA na placa volta a ler (" + read + ", " + gone + ", " + back + ")", read && gone && back); } } finally { Motor.OnCard = card; } }
            Check("repouso: leitura completa só para página de números que dá para ver", Repose.Reads(true, false, false) && !Repose.Reads(true, true, false) && !Repose.Reads(true, false, true) && !Repose.Reads(false, false, false));
            Guid screen = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47"); Check("repouso: tela escurecida não é tela apagada", Eyes.Off(screen, 4, 0) && !Eyes.Off(screen, 4, 1) && !Eyes.Off(screen, 4, 2) && !Eyes.Off(Guid.Empty, 4, 0));

            { int names = 0; Func<string, string> called = delegate(string id) { names++; return "@x.inf,%a%;Mouse"; }; const string one = "USB\\VID_1532&PID_0084\\1\0", two = one + "USB\\VID_046D&PID_C52B\\2\0"; Dictionary<string, string> d = null; for (int i = 0; i < 60; i++) d = Ports.Of(one, called); int still = names; bool read = d.Count == 1 && new List<string>(d.Values)[0] == "Mouse"; d = Ports.Of(two, called); Check("repouso: uma hora com os mesmos aparelhos USB, " + still + " leitura do registro em vez de 60, e o que chega é visto igual", still == 1 && read && names == 3 && d.Count == 2 && Ports.Of(one, called).Count == 1); }
            { Plain_ p = new Plain_(); int asks = 0; bool game = false; List<string> added = new List<string>(), refused = new List<string>(); DateTime t = new DateTime(2026, 5, 4, 12, 0, 0); Func<string, Found> see = delegate(string path) { return p.Ask(path, added, refused, t, delegate { asks++; return game ? new Found("X", "teste") : null; }); }; for (int i = 0; i < 1200; i++) { see(@"C:\navegador.exe"); t = t.AddSeconds(3); } int hour = asks; game = true; bool other = see(@"Z:\jogo.exe") != null && see(@"Z:\jogo.exe") != null; game = false; see(@"C:\navegador.exe"); int before_ = asks; see(@"C:\navegador.exe"); bool same = asks == before_; added.Add("navegador.exe"); game = true; bool told_ = see(@"C:\navegador.exe") != null;
                Check("repouso: uma hora com o mesmo programa na frente, " + hour + " perguntas às lojas em vez de 1200, e um jogo é visto na mesma hora", hour == 60 && other && same && told_); }
            Fake fake = new Fake(); Config k = new Config(); k.Effect = "wave"; k.Fps = 30; k.Repair(); bool dark = false; Engine n = new Engine(fake, new Sensors(), k); n.Idle = delegate { return 0; }; n.Dark = delegate { return dark; }; n.Start(); Thread.Sleep(1200);
            dark = true; n.Wake(); Thread.Sleep(300); int before = fake.Calls; Thread.Sleep(1200); int off = fake.Calls - before; Check("repouso: tela apagada não manda cor (" + off + ")", off == 0);
            k.Effect = "static"; k.For("static").Colors[0] = "#FF0000"; n.Apply(k); Thread.Sleep(400); Check("repouso: ajuste novo vale mesmo com a tela apagada", fake.Calls > before); k.Effect = "wave"; n.Apply(k); Thread.Sleep(300);
            dark = false; n.Wake(); Thread.Sleep(200); before = fake.Calls; Thread.Sleep(600); int on = fake.Calls - before; Check("repouso: a tela volta e a luz anda na hora (" + on + ")", on > 5); n.Dispose();
        }
    }
}
