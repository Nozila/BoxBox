using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Game or program. A store sells both, and a folder called Games holds whatever the person put there: a program taken for a game gets hours,
    /// a history and a place in the library, and keeps the AI of this computer waiting for it to close. Each store is asked in its own files.
    static class Arbiter
    {
        /// The categories of Epic. 1 a game, -1 a program, an engine or an extra, 0 it does not say, Open it only says that it is something that opens, which it says of games and of programs.
        internal const int Open = -2; internal static int Epic(IEnumerable<string> paths) { bool other = false, opens = false; foreach (string s in paths) { if (s == null) continue; string p = s.Trim().ToLowerInvariant(), top = p.Split('/')[0]; if (top == "games") return 1; if (top == "applications") opens = true; if (top == "software" || top == "engines" || top == "addons" || top == "digitalextras" || top == "plugins" || top == "assets" || top == "projects") other = true; } return other ? -1 : opens ? Open : 0; }
        /// One that Epic only calls something that opens: its own folder answers. A disk that is away does not, and then nobody knows.
        internal static int Settle(string folder, string exe) { if (!Directory.Exists(folder)) return 0; string at = exe == null ? Installed.Biggest(folder) : Path.Combine(folder, exe); return Plays(at ?? folder, folder) ? 1 : -1; }

        // ---- GOG
        /// The sheet GOG leaves beside each game. inside: the program, from the folder of the sheet. 1 it plays, -1 it is there for something else, like settings or a manual, 0 it is not in the sheet. An extra of a game says nothing.
        internal static int Gog(string json, string inside, out string name)
        {
            name = null; object o; try { o = Ai.Js().DeserializeObject(json); } catch (ArgumentException) { return 0; } catch (InvalidOperationException) { return 0; } string id = Ai.Str(o, "gameId"), root = Ai.Str(o, "rootGameId"); if (!string.IsNullOrEmpty(root) && root != id) return 0; name = Ai.Str(o, "name"); if (name == "") name = null; int say = 0;
            foreach (object t in Ai.List(Ai.Get(o, "playTasks"))) { string kind = Ai.Str(t, "category"), at = Ai.Str(t, "path").Replace('/', '\\').TrimStart('\\'); if (kind == "" || !string.Equals(at, inside, StringComparison.OrdinalIgnoreCase)) continue; if (kind == "game" || kind == "launcher") return 1; say = -1; } return say;
        }
        /// The same, going up from the program until a sheet is found.
        internal static int Gog(string path, out string name)
        {
            name = null; try { string d = Path.GetDirectoryName(path); for (int i = 0; i < 6 && d != null && d.Length > 3; i++, d = Path.GetDirectoryName(d)) { if (!Directory.Exists(d)) continue; string[] l = Directory.GetFiles(d, "goggame-*.info"); if (l.Length == 0) continue; int say = 0; foreach (string f in l) { string n, t = Loads.Tail(f, 1 << 20); int one = Gog(t, path.Substring(d.TrimEnd('\\').Length + 1), out n); if (n != null) name = n; if (one != 0) say = one; } return say; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return 0;
        }

        // ---- a folder called Games, or Jogos
        static readonly Regex Files = new Regex(@"^(?:UnityPlayer\.dll|GameAssembly\.dll|globalgamemanagers|mainData|bink2?w(?:32|64)\.dll|fmod(?:ex|studio)?L?(?:64)?\.dll|data\.win|nvngx_dlssg?\.dll|sl\.interposer\.dll|libxess\.dll|oo2core_\d+_win64\.dll|PhysX\w*\.dll|(?:MonoGame\.Framework|FNA|Microsoft\.Xna\.Framework(?:\.Game)?|love)\.dll|.+-Win(?:64|32|GDK)-Shipping\.exe|EOSSDK-Win(?:64|32)-Shipping\.dll|Galaxy(?:64)?\.dll|RGSS\w+\.dll|audiogroup\d+\.dat|acsetup\.cfg|rpg_core\.js|rmmz_core\.js|c3runtime\.js|goggame-\d+\.info|MicrosoftGame\.config|.+\.(?:rgss3a|rgss2a|rgssad|pck|rpa|bsa|ba2|vpk|wad|forge|love))$", RegexOptions.IgnoreCase), Dirs = new Regex(@"^(?:EasyAntiCheat|BattlEye|MonoBleedingEdge|Paks|renpy)$", RegexOptions.IgnoreCase);
        /// What only an engine of games, or a protection against cheats, leaves in a folder. Not deep: what matters is near the top.
        internal static bool Signs(string root)
        {
            Queue<KeyValuePair<string, int>> q = new Queue<KeyValuePair<string, int>>(); q.Enqueue(new KeyValuePair<string, int>(root, 0)); int seen = 0; while (q.Count > 0 && seen++ < 300) { KeyValuePair<string, int> d = q.Dequeue(); try { foreach (string f in Directory.GetFiles(d.Key)) if (Files.IsMatch(Path.GetFileName(f))) return true; if (d.Value < 3) foreach (string s in Directory.GetDirectories(d.Key)) { if (Dirs.IsMatch(Path.GetFileName(s))) return true; q.Enqueue(new KeyValuePair<string, int>(s, d.Value + 1)); } } catch (IOException) { } catch (UnauthorizedAccessException) { } } return false;
        }
        /// The libraries a program asks Windows for when it opens, by the table at its start. Empty when it is not a program of Windows.
        internal static List<string> Needs(Stream s)
        {
            List<string> l = new List<string>(); try
            {
                BinaryReader r = new BinaryReader(s); if (s.Length < 256 || r.ReadUInt16() != 0x5A4D) return l; s.Position = 0x3C; long pe = r.ReadUInt32(); if (pe > s.Length - 256) return l; s.Position = pe; if (r.ReadUInt32() != 0x4550) return l; r.ReadUInt16(); int n = r.ReadUInt16(); s.Position = pe + 20; int size = r.ReadUInt16(); s.Position = pe + 24; s.Position = pe + 24 + (r.ReadUInt16() == 0x20B ? 120 : 104); uint at = r.ReadUInt32(); if (at == 0 || n > 96) return l;
                List<uint[]> parts = new List<uint[]>(); for (int i = 0; i < n; i++) { s.Position = pe + 24 + size + i * 40 + 8; uint wide = r.ReadUInt32(), from = r.ReadUInt32(), raw = r.ReadUInt32(), place = r.ReadUInt32(); parts.Add(new uint[] { from, Math.Max(wide, raw), place }); } Func<uint, long> where = delegate(uint v) { foreach (uint[] p in parts) if (v >= p[0] && v - p[0] < p[1] && (long)p[2] + v - p[0] < s.Length) return (long)p[2] + v - p[0]; return -1; };
                long table = where(at); for (int i = 0; table > 0 && i < 400; i++) { s.Position = table + i * 20 + 12; uint name = r.ReadUInt32(); long to = name == 0 ? -1 : where(name); if (to < 0) break; s.Position = to; string w = ""; for (int c = s.ReadByte(); c > 0 && w.Length < 80; c = s.ReadByte()) w += (char)c; l.Add(w.ToLowerInvariant()); }
            }
            catch (IOException) { } return l;
        }
        /// It draws in three dimensions and listens to a controller: a player of videos does the first, a tool for controllers the second. A small game may do neither by itself:
        /// (the library of Steam is no sign: tools sold there bring it too) it asks for one of the libraries made for small games, which a player of videos also uses, together with the ones that open a film.
        internal static bool Draws(List<string> needs) { return needs.Exists(delegate(string n) { return Regex.IsMatch(n, @"^(?:sdl[23]?|sfml-(?:graphics|window)[\w\-]*|(?:lib)?raylib|allegro[\w.\-]*|glfw3|d3d8|d3drm|dplayx?|galaxy(?:64)?|eossdk-win(?:64|32)-shipping)\.dll$"); }) && !needs.Exists(delegate(string n) { return Regex.IsMatch(n, @"^(?:avcodec|avformat|avutil|swscale|libvlc|mfplat)[\w\-]*\.dll$"); }) || needs.Exists(delegate(string n) { return Regex.IsMatch(n, @"^(?:d3d\d+|dxgi|ddraw|opengl32|vulkan-1)\.dll$"); }) && needs.Exists(delegate(string n) { return Regex.IsMatch(n, @"^(?:xinput\w*|dinput8?|gameinput)\.dll$"); }); }
        static readonly Dictionary<string, DateTime> dull = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        /// root: the folder of this one inside Games, null when it is loose there. A disk that is away cannot be looked at, and what was known about it stays.
        internal static bool Plays(string path, string root)
        {
            if (root == null ? !File.Exists(path) : !Directory.Exists(root)) return true; DateTime t; lock (dull) if (dull.TryGetValue(path, out t) && (DateTime.UtcNow - t).TotalMinutes < 10) return false; bool yes = root != null && Signs(root) || Rivals.Holds(path); if (!yes) try { using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) yes = Draws(Needs(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (!yes) lock (dull) dull[path] = DateTime.UtcNow; return yes;
        }
        internal static void Forget() { lock (dull) dull.Clear(); }

        // ---- what was already written down
        /// What the person sees of the games: a program that got in before it was known is left out, and nothing is erased from the disk. added: what the person said that is a game wins.
        internal static HashSet<string> Sift(Dictionary<string, GameInfo> games, IList<string> added, Predicate<GameInfo> program)
        {
            HashSet<string> off = new HashSet<string>(); foreach (KeyValuePair<string, GameInfo> g in games) { GameInfo x = g.Value; if (x == null) continue; string exe = null; try { exe = x.Path == null ? null : Path.GetFileName(x.Path); } catch (ArgumentException) { } bool mine = false; if (added != null && exe != null) foreach (string a in added) mine |= string.Equals(a, exe, StringComparison.OrdinalIgnoreCase); if (!mine && program(x)) off.Add(g.Key); } foreach (string k in off) games.Remove(k); return off;
        }
        /// What its store calls a program, and what only got in because of the name of its folder. With time counted here it was really played in full screen, and stays, unless it is a program everybody knows.
        internal static bool Program(GameInfo g) { if (Library.Program(g.Path) || g.App != null && Library.Other_(Library.Kind(g.App))) return true; return g.App == null && g.Path != null && File.Exists(g.Path) && Library.Identify(g.Path, null, null) == null && (g.Seconds == 0 || !Library.Suspect(g.Path)); }
        /// The matches, without the ones of a program.
        public static List<Session> Played(string folder, IList<string> added) { List<Session> l = Session.Load(Path.Combine(folder, "partidas.json")); if (l.Count == 0) return l; HashSet<string> off = Sift(Shelf.Read(Path.Combine(folder, "jogos.json")), added, Program); l.RemoveAll(delegate(Session x) { return x.Id != null && off.Contains(x.Id); }); return l; }
        public static Dictionary<string, GameInfo> Games(string file, IList<string> added) { Dictionary<string, GameInfo> l = Shelf.Read(file); Sift(l, added, Program); return l; }
    }
}
