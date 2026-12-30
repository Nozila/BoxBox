using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// The other stores, by what they leave on the computer.
        static void Rivals_()
        {
            Func<string, string, string, string, string> of = delegate(string key, string name, string maker, string how) { string id, s = Rivals.Source(new Rivals.Entry { Key = key, Name = name, Maker = maker, Remove = how, Folder = @"D:\Lua" }, out id); return (s ?? "-") + ":" + (id ?? ""); };
            Check("de que loja é cada linha do Windows", of("Uplay Install 5405", "Lua Torta", "Ubisoft", "x") == "Ubisoft:5405" && of("Lua", "Lua Torta", "Blizzard Entertainment", "\"C:\\ProgramData\\Battle.net\\Agent\\Blizzard Uninstaller.exe\" --lang=ptBR --uid=fenris --displayname=\"Lua\"") == "Battle.net:fenris" && of("{A}", "Lua Torta", "Rockstar Games", "\"C:\\x\\uninstall.exe\" -enableFullMode -uninstall=rdr2") == "Rockstar:rdr2" && of("1207658924_is1", "Lua Torta", "GOG.com", "x") == "GOG:1207658924" && of("{B}", "Lua Torta", "Electronic Arts, Inc.", "\"C:\\Program Files\\Common Files\\EAInstaller\\Lua\\Cleanup.exe\" uninstall_game") == "EA:" && of("Riot Game lua.live", "Lua Torta", "Riot Games, Inc", "\"C:\\Riot Games\\RiotClientServices.exe\" --uninstall-product=lua --uninstall-patchline=live") == "Riot:lua");
            Check("a loja em si e os programas comuns não são jogo", of("Rockstar Games Launcher", "Rockstar Games Launcher", "Rockstar Games", "x -uninstall=launcher").StartsWith("-") && of("Uplay", "Ubisoft Connect", "Ubisoft", "x").StartsWith("-") && of("Riot Game Riot_Client.", "Riot Client ", "Riot Games, Inc", "x --uninstall-product=Riot_Client").StartsWith("-") && of("{C}", "Editor", "Ana Ltda", "x.exe").StartsWith("-"));
            Predicate<string> has = delegate(string f) { return f == @"C:\Program Files\Lua\tira.exe"; }; Func<string, bool> there = delegate(string f) { return has(f); }; string[] a = Rivals.Split("\"C:\\Program Files\\Lua\\tira.exe\" /x 1", there), b = Rivals.Split(@"C:\Program Files\Lua\tira.exe -y", there), c = Rivals.Split("MsiExec.exe /X{AAAAAAAA-1111-2222-3333-444444444444}", there); Check("linha do desinstalador, com e sem aspas", a != null && a[1] == "/x 1" && b != null && b[0] == @"C:\Program Files\Lua\tira.exe" && b[1] == "-y" && c != null && c[0].EndsWith("msiexec.exe")); Check("desinstalador que não existe não é aberto", Rivals.Split("\"C:\\nada.exe\" /x", there) == null && Rivals.Split("cmd /c del x", there) == null && Rivals.Split("", there) == null);
            Check("Battle.net: a versão da linha em uso", Rivals.Blizzard("Branch!STRING:0|Active!DEC:1|Build Key!HEX:16|Version!STRING:0\nus|0|aa|1.0.0.1\neu|1|bb|2.3.0.45\n") == "2.3.0.45" && Rivals.Blizzard("") == null && Rivals.Blizzard("Branch!STRING:0\nus") == null);
            string home = Path.Combine(Path.GetTempPath(), "boxbox-amazon-" + Guid.NewGuid()); try
            {
                Directory.CreateDirectory(home); string here = Path.Combine(home, "a.db"), all = Path.Combine(home, "b.db"); Action<string, string[]> make = delegate(string f, string[] l) { Galaxy.Open(f, true, delegate(IntPtr d) { foreach (string q in l) Galaxy.Ask(d, q, null); }); }; make(here, new string[] { "CREATE TABLE DbSet(Id TEXT, ProductTitle TEXT, InstallDirectory TEXT, Installed INTEGER)", "INSERT INTO DbSet VALUES('amzn1.lua-1','Lua Torta','D:/Amazon/Lua Torta',1),('amzn1.mar','Mar de Vidro','D:/Amazon/Mar',0),('a b','Trem','D:/Amazon/Trem',1)" }); make(all, new string[] { "CREATE TABLE DbSet(ProductIdStr TEXT, ProductTitle TEXT)", "INSERT INTO DbSet VALUES('amzn1.lua-1','Lua Torta'),('amzn1.mar','Mar de Vidro'),('x&y','Trem'),('amzn1.nada',NULL)" });
                List<string> got = new List<string>(); Rivals.Amazon(here, delegate(string n, string from, string id, string dir, string v, string gone) { got.Add(n + "|" + id + "|" + dir); }); Check("Amazon: o instalado, com o número que abre o jogo", got.Count == 1 && got[0] == "Lua Torta|amzn1.lua-1|D:\\Amazon\\Lua Torta" && Rivals.Play(new Loads.Load { Source = "Amazon Games", App = "amzn1.lua-1" }) == "amazon-games://play/amzn1.lua-1");
                bool broken; List<Owned.Title> t = Rivals.AmazonTitles(all, out broken); Check("Amazon: os jogos da conta, também os que não estão aqui", !broken && t.Count == 2 && t[1].Install == "amazon-games://install/amzn1.mar" && t[1].App == null); Rivals.AmazonTitles(here, out broken); Check("Amazon: lista em outro formato é dita", broken); Rivals.AmazonTitles(Path.Combine(home, "nada"), out broken); Check("Amazon: sem a lista não há erro", !broken);
            }
            finally { Wipe(home); }
        }
    }
}
