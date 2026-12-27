using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Which anti-cheat a game comes with, by the files that are in its own folder or by the name of games that carry one of
    /// their own. Nothing is touched, asked or avoided: where there is one, the Box Box only measures from outside and repeats
    /// no action at all.
    public static class Shield
    {
        /// The file or folder that gives it away, and how the maker calls it.
        static readonly string[][] Marks =
        {
            new string[] { @"^(?:EasyAntiCheat.*|start_protected_game\.exe)$", "Easy Anti-Cheat" }, new string[] { @"^(?:BattlEye|BEService.*|.*_BE\.exe)$", "BattlEye" }, new string[] { @"^(?:EAAntiCheat.*|__Installer_EAAC)$", "EA Javelin" }, new string[] { @"^(?:randgrid\.sys|Ricochet.*)$", "Ricochet" },
            new string[] { @"^(?:AntiCheatExpert|ACE-.*|anticheatexpert.*)$", "Anti-Cheat Expert" }, new string[] { @"^(?:mhypbase\.dll|mhyprot.*\.sys|HoYoKProtect\.sys)$", "HoYoverse" }, new string[] { @"^(?:GameGuard|GameGuard\.des)$", "nProtect GameGuard" }, new string[] { @"^(?:XIGNCODE|x3\.xem)$", "XIGNCODE3" },
            new string[] { @"^(?:PunkBuster|pbsvc.*\.exe|pbcl\.dll)$", "PunkBuster" }, new string[] { @"^(?:EQU8.*)$", "EQU8" }, new string[] { @"^(?:FredaikisAntiCheat|nep2\.dll|NeacSafe.*|NetEase.*Protect.*)$", "NetEase" }, new string[] { @"^(?:Denuvo Anti-?Cheat.*|denuvo-anti-cheat.*)$", "Denuvo Anti-Cheat" }, new string[] { @"^(?:vgk\.sys|vgc\.exe|Vanguard)$", "Riot Vanguard" }
        };
        /// Games that only exist online, or whose guard is not in the folder.
        static readonly string[][] Names =
        {
            new string[] { @"\b(?:valorant|league of legends|teamfight tactics)\b", "Riot Vanguard" }, new string[] { @"\b(?:counter.?strike|cs2|csgo|dota 2|team fortress 2|deadlock|left 4 dead 2|rust)\b", "VAC" }, new string[] { @"\b(?:overwatch|world of warcraft|diablo iv|diablo 4|hearthstone|starcraft|heroes of the storm)\b", "Blizzard" }, new string[] { @"\broblox\b", "Hyperion" }, new string[] { @"\b(?:call of duty|warzone|black ops 6|black ops 7|modern warfare iii)\b", "Ricochet" },
            new string[] { @"\b(?:fortnite|apex legends|fall guys|rocket league|dead by daylight)\b", "Easy Anti-Cheat" }, new string[] { @"\b(?:pubg|rainbow six|escape from tarkov|destiny 2|arma reforger|gta online)\b", "BattlEye" }, new string[] { @"\b(?:genshin impact|honkai|zenless zone zero)\b", "HoYoverse" }, new string[] { @"\b(?:final fantasy xiv|lost ark|new world|black desert|ragnarok|tibia|perfect world|lineage|throne and liberty|path of exile)\b", Lang.T("do próprio jogo online") }
        };
        public sealed class Found { public string Name; /* null: none was found */ public bool Sure; /* the folder could be read */ }
        static readonly Dictionary<string, Found> known = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
        /// exe: the program of the game. Sure is false when its folder could not be read, and then nobody should trust the silence.
        public static Found Of(string exe, string name)
        {
            string key = exe + "|" + name; lock (known) { Found f; if (known.TryGetValue(key, out f)) return f; f = new Found(); string n = Talk.Plain((name ?? "") + " " + (exe == null ? "" : Path.GetFileNameWithoutExtension(exe))); foreach (string[] x in Names) if (f.Name == null && Regex.IsMatch(n, x[0])) f.Name = x[1]; string root = Root(exe); if (root != null) { string here = Look(root, ref f.Sure); if (here != null) f.Name = here; } if (f.Name != null) f.Sure = true; if (f.Sure) known[key] = f; return f; }
        }
        internal static void Forget() { lock (known) known.Clear(); }
        /// The folder of the whole game: the program often lives a few levels inside it.
        internal static string Root(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return null; string d; try { d = Path.GetDirectoryName(exe); } catch (ArgumentException) { return null; } if (d == null) return null; string best = d; for (int up = 0; up < 6; up++) { string over = Path.GetDirectoryName(d); if (over == null || Regex.IsMatch(Path.GetFileName(over), "^(?:common|games|jogos|xboxgames|epic games|ea games|ubisoft game launcher|riot games|program files.*|windowsapps|users|desktop|downloads|documents)$", RegexOptions.IgnoreCase) || Path.GetDirectoryName(over) == null) return d; d = over; } return best;
        }
        /// At most three levels and two thousand folders: these files always live near the top.
        static string Look(string root, ref bool sure)
        {
            Queue<KeyValuePair<string, int>> q = new Queue<KeyValuePair<string, int>>(); q.Enqueue(new KeyValuePair<string, int>(root, 0)); int seen = 0; while (q.Count > 0 && seen++ < 2000)
            {
                KeyValuePair<string, int> d = q.Dequeue(); try { foreach (string f in Directory.EnumerateFileSystemEntries(d.Key)) { string n = Path.GetFileName(f); foreach (string[] m in Marks) if (Regex.IsMatch(n, m[0], RegexOptions.IgnoreCase)) { sure = true; return m[1]; } } if (d.Value == 0) sure = true; if (d.Value < 3) foreach (string s in Directory.EnumerateDirectories(d.Key)) q.Enqueue(new KeyValuePair<string, int>(s, d.Value + 1)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return null;
        }
        /// Why nothing is repeated in this game, or null when it can be.
        public static string Why(string exe, string name)
        {
            Found f = Of(exe, name); string game = string.IsNullOrEmpty(name) ? Lang.T("Este jogo") : name; return f.Name != null ? game + Lang.T(" tem anti-cheat (") + f.Name + Lang.T("). Nele eu só meço por fora e não repito nada, porque isso pode banir a sua conta.") : !f.Sure ? Lang.T("Não consegui abrir a pasta de ") + (string.IsNullOrEmpty(name) ? Lang.T("deste jogo") : name) + Lang.T(" para conferir se ele tem anti-cheat. Sem essa certeza, não repito nada nele.") : null;
        }
    }
}
