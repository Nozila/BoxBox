using System;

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
        }
    }
}
