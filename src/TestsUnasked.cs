using System;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// What is looked up without a click: the switch, the limit of times and the game that comes first.
        static void Unasked_()
        {
            DateTime n = new DateTime(2026, 12, 29, 20, 0, 0); Func<double, double, Unasked.Turn> of = delegate(double had, double tried) { return new Unasked.Turn { Had = had < 0 ? null : Store.Stamp(n.AddHours(-had)), Tried = tried < 0 ? null : Store.Stamp(n.AddHours(-tried)) }; };
            Check("procura sozinha: na primeira vez, depois do prazo, e uma falha espera uma hora", Unasked.Due(of(-1, -1), 24, n) && !Unasked.Due(of(-1, .5), 24, n) && Unasked.Due(of(-1, 1.5), 24, n) && !Unasked.Due(of(3, 3), 24, n) && Unasked.Due(of(25, 25), 24, n) && !Unasked.Due(of(25, .2), 24, n));
            Unasked.Turn late = new Unasked.Turn { Had = Store.Stamp(n.AddDays(3)), Tried = Store.Stamp(n.AddDays(3)) }; Check("relógio que voltou no tempo não cala a procura", Unasked.Due(late, 24, n) && Unasked.Last(late, n) == null);
            string home = Path.Combine(Path.GetTempPath(), "BoxBoxTeste-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(home); try
            {
                Check("com jogo aberto não procura nem gasta a vez", !Unasked.May(home, "a", 24, n, true) && Unasked.May(home, "a", 24, n, false)); Check("a vez vale para a próxima janela também", !Unasked.May(home, "a", 24, n.AddMinutes(5), false) && Unasked.May(home, "b", 24, n, false));
                Unasked.Got(home, "a", "x", n); Check("a resposta fica guardada, e velha não é mostrada", Unasked.Last(Unasked.Get(home, "a"), n.AddHours(30)) == "x" && Unasked.Last(Unasked.Get(home, "a"), n.AddDays(8)) == null && Unasked.May(home, "a", 24, n.AddHours(30), false));
                Unasked.On(home, false); Check("desligada nos Ajustes não procura nada", !Unasked.On(home) && !Unasked.May(home, "c", 24, n, false)); Unasked.On(home, true); Check("ligada de volta procura", Unasked.May(home, "c", 24, n, false));
                File.WriteAllText(Path.Combine(home, "procurado.json"), "{quebrado"); Check("anotação estragada recomeça", Unasked.May(home, "a", 24, n.AddDays(2), false)); Check("sem onde anotar, não procura: não haveria limite", !Unasked.May(Path.Combine(home, "nao", "existe"), "a", 24, n, false));
            }
            finally { Wipe(home); }
            Check("leitura velha é refeita ao voltar, e com jogo aberto espera dez vezes mais", Ui.Stale_(n.AddSeconds(-61), n, 60, false) && !Ui.Stale_(n.AddSeconds(-20), n, 60, false) && !Ui.Stale_(n.AddSeconds(-61), n, 60, true) && Ui.Stale_(n.AddMinutes(-11), n, 60, true) && Ui.Stale_(n.AddHours(2), n, 60, false));
            DriverNews news = new DriverNews { Version = "622.10", Date = "x", Page = "https://www.nvidia.com/a" }; news.All.Add(new DriverRelease { Version = "622.10", Page = "https://exemplo.com/" }); news.All[0].Games.Add("Lua Torta"); DriverNews back = DriverNews.Back(news.Kept); Check("a resposta da NVIDIA volta inteira na próxima janela, e só com página dela", back != null && back.Version == "622.10" && back.Page == news.Page && back.All.Count == 1 && back.All[0].Games[0] == "Lua Torta" && back.All[0].Page == null);
            Check("resposta guardada que não serve é esquecida", DriverNews.Back(null) == null && DriverNews.Back("{quebrado") == null && DriverNews.Back("{\"Version\":\"x\"}") == null && DriverNews.Back(new DriverNews { Problem = "x", Version = "622.10" }.Kept) == null);
            System.Collections.Generic.List<Drive_> mine = new System.Collections.Generic.List<Drive_> { Drivers.From("Net", "Realtek PCIe GbE Family Controller", "10.72.524.2024", "5-24-2024", "Realtek", @"pci\ven_10ec") }; System.Collections.Generic.List<string> firm = Drivers.Firmware; try { bool read = Drivers.Back(mine, "[[\"Realtek Net Driver Update (10.77.110.2026)\",\"Realtek PCIe GbE Family Controller\",\"2026-01-10\",\"Net\"]]"); Check("a resposta do Windows Update volta ao lado dos drivers de agora", read && mine[0].Looked && mine[0].Newer > 0 && !Drivers.Back(mine, "[[]]") && !Drivers.Back(mine, "x") && !Drivers.Back(mine, null)); } finally { Drivers.Firmware = firm; }
        }
    }
}
