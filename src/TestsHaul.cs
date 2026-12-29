using System;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// A game that changes disk: it arrives whole, and anything that goes wrong leaves it where it was.
        static void Haul_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); try
            {
                string a = Path.Combine(dir, "a"), b = Path.Combine(dir, "b"), game = Path.Combine(a, @"steamapps\common\Lua"), other = Path.Combine(b, @"steamapps\common\Lua"), own = Path.Combine(a, @"steamapps\appmanifest_7.acf"), next = Path.Combine(b, @"steamapps\appmanifest_7.acf"), note = Path.Combine(dir, "mudanca.json"); Haul.Fake = dir;
                Action fresh = delegate { foreach (string d in new string[] { a, b }) if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(Path.Combine(game, "dados")); Directory.CreateDirectory(Path.Combine(game, "vazia")); Directory.CreateDirectory(Path.Combine(a, @"steamapps\workshop\content\7")); Directory.CreateDirectory(Path.Combine(b, "steamapps")); File.WriteAllText(own, "\"appid\" \"7\""); File.WriteAllText(Path.Combine(game, "lua.exe"), "programa"); File.WriteAllText(Path.Combine(game, @"dados\a.pak"), new string('x', 300000)); File.SetLastWriteTimeUtc(Path.Combine(game, "lua.exe"), new DateTime(2020, 1, 2)); File.WriteAllText(Path.Combine(a, @"steamapps\workshop\content\7\mod.txt"), "mod"); File.WriteAllText(Path.Combine(a, @"steamapps\workshop\appworkshop_7.acf"), "w"); };
                Func<Haul.Trip> trip = delegate { return new Haul.Trip { App = "7", Title = "Lua Torta", Dir = "Lua", From = a, To = b }; }; Func<string, long> room = delegate { return 1L << 40; }; Func<string, string> kind = delegate { return "NTFS"; }; Func<bool> still = delegate { return File.Exists(own) && File.Exists(Path.Combine(game, @"dados\a.pak")) && !File.Exists(next) && !Directory.Exists(other) && !File.Exists(note); };
                fresh(); Check("com a Steam aberta não muda nada", Haul.Go(trip(), true, room, kind) != null && still()); Check("sem espaço não começa", Haul.Go(trip(), false, delegate { return 1000; }, kind) != null && still()); using (new FileStream(Path.Combine(game, "lua.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) Check("com o jogo aberto não começa", Haul.Go(trip(), false, room, kind) != null && still());
                Directory.CreateDirectory(other); Check("não escreve por cima de uma pasta que já existe", Haul.Go(trip(), false, room, kind) != null && File.Exists(own) && Directory.Exists(other)); Directory.Delete(other); string bad = Haul.Go(trip(), false, room, kind);
                Check("mudou inteiro, com a oficina, as datas e as pastas vazias, e o antigo saiu" + bad, bad == null && File.Exists(next) && !File.Exists(own) && !Directory.Exists(game) && File.ReadAllText(Path.Combine(other, @"dados\a.pak")).Length == 300000 && Directory.Exists(Path.Combine(other, "vazia")) && File.GetLastWriteTimeUtc(Path.Combine(other, "lua.exe")).Year == 2020 && File.Exists(Path.Combine(b, @"steamapps\workshop\content\7\mod.txt")) && File.Exists(Path.Combine(b, @"steamapps\workshop\appworkshop_7.acf")) && !File.Exists(note));
                fresh(); using (new FileStream(Path.Combine(game, @"dados\a.pak"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Haul.Go(trip(), false, room, kind); Check("falhou na cópia: fica onde estava, sem sobras", still() && !Directory.Exists(other + ".boxbox-mudando"));
                fresh(); Directory.CreateDirectory(other + ".boxbox-mudando"); File.WriteAllText(note, "{\"App\":\"7\",\"Title\":\"x\",\"Dir\":\"Lua\",\"From\":" + Ai.Js().Serialize(a) + ",\"To\":" + Ai.Js().Serialize(b) + ",\"Step\":\"copy\"}"); Check("desligou no meio da cópia: a sobra sai e o jogo fica", Haul.Mend(false) == null && still() && !Directory.Exists(other + ".boxbox-mudando"));
                fresh(); Directory.CreateDirectory(other); File.WriteAllText(next, "x"); File.Move(own, own + ".boxbox-velho"); File.WriteAllText(note, "{\"App\":\"7\",\"Title\":\"x\",\"Dir\":\"Lua\",\"From\":" + Ai.Js().Serialize(a) + ",\"To\":" + Ai.Js().Serialize(b) + ",\"Step\":\"swap\"}"); Check("desligou na troca: desfaz e a ficha antiga volta", Haul.Mend(true) != null && Haul.Mend(false) == null && still());
                fresh(); File.WriteAllText(note, "{\"App\":\"7\",\"Title\":\"x\",\"Dir\":\"Lua\",\"From\":" + Ai.Js().Serialize(a) + ",\"To\":" + Ai.Js().Serialize(b) + ",\"Step\":\"clean\"}"); Check("sem o jogo no lugar novo, o antigo nunca é apagado", Haul.Mend(false) != null && Directory.Exists(game)); File.Delete(note); Haul.Trip odd = trip(); odd.Dir = ".."; Check("nome de pasta estranho é recusado", Haul.Go(odd, false, room, kind) != null && Directory.Exists(game)); odd = trip(); odd.To = a; Check("o mesmo lugar é recusado", Haul.Go(odd, false, room, kind) != null && File.Exists(own)); Check("FAT32 com arquivo de 4 GB é recusado", Haul.Why(trip(), false, 5L << 30, 5L << 30, 1L << 40, "FAT32") != null && Haul.Why(trip(), false, 5L << 30, 5L << 30, 1L << 40, "exFAT") == null);
            }
            finally { Haul.Fake = null; Wipe(dir); }
        }
    }
}
