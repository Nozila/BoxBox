using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// What the stores write about downloads and updates.
        static void Loads_()
        {
            Func<string, string, string, Loads.Load> card = delegate(string flags, string got, string total) { return Loads.Card("\"AppState\"\n{\n\t\"appid\"\t\t\"9999991\"\n\t\"name\"\t\t\"Lua Torta\"\n\t\"StateFlags\"\t\t\"" + flags + "\"\n\t\"SizeOnDisk\"\t\t\"5000\"\n\t\"LastUpdated\"\t\t\"1797980229\"\n\t\"BytesToDownload\"\t\t\"" + total + "\"\n\t\"BytesDownloaded\"\t\t\"" + got + "\"\n\t\"BytesToStage\"\t\t\"800\"\n\t\"BytesStaged\"\t\t\"200\"\n}\n"); };
            Loads.Load a = card("4", "100", "100"); Check("jogo inteiro e em dia não aparece como baixando", a.Ready && a.Name == "Lua Torta" && a.Size == 5000 && a.When.Year == 2026); a = card("1049858", "25", "100"); Check("jogo baixando: estado e parte certos (" + a.State + ")", a.State == "down" && a.Part == .25 && a.Left == 75);
            Check("jogo com versão nova pede atualização", card("6", "0", "0").State == "old"); Check("download pausado", card("1538", "30", "100").State == "pause"); Check("arquivos faltando", card("36", "0", "0").State == "broken"); a = card("2098438", "100", "100"); Check("montando usa os bytes da montagem", a.State == "build" && a.Part == .25); Check("desinstalando", card("2052", "0", "0").State == "leave");
            Check("o que os jogos dividem não é jogo", Loads.Card("\"appid\"\t\"228980\"\n\"name\"\t\"Steamworks Common Redistributables\"") == null && Loads.Card("lixo") == null);
            DateTime now = new DateTime(2026, 5, 20, 12, 1, 0); string log = "[2026-05-20 12:00:10] AppID 9999991 App update changed : Running Update,Downloading,Staging,\r\n[2026-05-20 12:00:30] Current download rate: 80.000 Mbps\r\n"; Check("velocidade em bytes, da linha mais nova", Loads.Rate(log, now) == 10000000); Check("velocidade velha não é mostrada", Loads.Rate(log, now.AddMinutes(5)) == -1 && Loads.Rate("", now) == -1);
            List<Loads.Load> l = new List<Loads.Load> { card("1026", "10", "100") }; Loads.Merge(l, log, true); Check("o registro da loja diz que está baixando agora", l[0].State == "down"); l = new List<Loads.Load> { card("1049858", "25", "100") }; Loads.Merge(l, log, false); Check("com a loja fechada nada está baixando", l[0].State == "pause"); l = new List<Loads.Load> { card("1049858", "100", "100") }; Loads.Merge(l, log + "[2026-05-20 12:00:50] AppID 9999991 App update changed : None\r\n", true); Check("terminou: some da lista", l[0].Ready);
            Check("tempo que falta", Loads.Eta(600000000, 10000000) == "1 min" && Loads.Eta(72000000000, 10000000) == "2 h 00" && Loads.Eta(100, 0) == null); a = card("4", "0", "0"); Check("cada ação vai para a porta da loja", Loads.Door(a, "leave") == "steam://uninstall/9999991" && Loads.Door(a, "check") == "steam://validate/9999991" && Loads.Door(new Loads.Load { Source = "Steam", App = "12&x" }, "leave") == null && Loads.Door(new Loads.Load { Source = "Epic", App = "a b?x" }, "leave") == null);
            Loads.Load e = Loads.EpicCard("{\"DisplayName\":\"Lua Torta\",\"InstallLocation\":\"D:/Jogos/Lua\",\"AppName\":\"Lua1\",\"MainGameAppName\":\"Lua1\",\"InstallSize\":7000,\"bIsIncompleteInstall\":true}"); Check("jogo da Epic pela metade", e != null && e.State == "wait" && e.Size == 7000 && e.Folder == @"D:\Jogos\Lua"); Check("extra da Epic não é jogo", Loads.EpicCard("{\"DisplayName\":\"Trilha\",\"InstallLocation\":\"D:/x\",\"AppName\":\"Extra\",\"MainGameAppName\":\"Lua1\"}") == null); Check("programa da Epic não aparece entre os jogos", Loads.EpicCard("{\"DisplayName\":\"Agenda\",\"InstallLocation\":\"D:/x\",\"AppName\":\"Agenda\",\"AppCategories\":[\"software\",\"applications\"]}") == null);
            List<Loads.Room> r = Loads.Rooms(new List<Loads.Load> { new Loads.Load { Disk = "C:", Size = 10 }, new Loads.Load { Disk = "D:", Size = 30 }, new Loads.Load { Disk = "D:", Size = 5 }, new Loads.Load { Disk = "F:", Size = 9 } }, delegate(string d) { return d == "F:" ? null : new long[] { 50, 100 }; }); Check("espaço somado por disco, sem o disco que saiu", r.Count == 2 && r[0].Disk == "D:" && r[0].Games == 35 && r[0].Count == 2);
        }
    }
}
