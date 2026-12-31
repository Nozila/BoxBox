using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// A game that is running: the same Key for every program and every drive letter it may run from.
    public sealed class Found
    {
        public string Key, Name, Part, Source, App; // Part: "Campanha", "Online" or null
        public Found(string name, string source) { Name = name; Source = source; Key = Library.Slug(name); }
    }

    /// NVIDIA's own list of programs, the one its driver uses to pick a profile. It also knows browsers and chat
    /// programs, so it is good for a name and never enough to call something a game.
    static class NvCatalog
    {
        [DllImport("nvapi64", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Make(out IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int One(IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Find(IntPtr session, IntPtr name, out IntPtr profile, IntPtr app);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Info(IntPtr session, IntPtr profile, IntPtr info);
        static T Get<T>(uint id) where T : class { IntPtr p = Query(id); return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T; }
        static readonly Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); static bool broken;
        public static string Name(string path)
        {
            lock (known) return Ask(path);
        }
        [HandleProcessCorruptedStateExceptions] static string Ask(string path)
        {
            string exe = Path.GetFileName(path), name; if (known.TryGetValue(exe, out name) || broken || !CardLib.Same()) return name; const int text = 4096, app = 8 + 4 * text + 4 + text, profile = 4 + text + 16;
            IntPtr s = IntPtr.Zero, who = Marshal.AllocHGlobal(text), a = Marshal.AllocHGlobal(app), i = Marshal.AllocHGlobal(profile); One close = null;
            try
            {
                Plain start = Get<Plain>(0x0150E828); Make make = Get<Make>(0x0694D52E); One load = Get<One>(0x375DBD6B); close = Get<One>(0xDAD9CFF8); Find find = Get<Find>(0xEEE566B2); Info info = Get<Info>(0x61CD6FD6);
                if (start == null || make == null || load == null || find == null || info == null || start() != 0 || make(out s) != 0 || load(s) != 0) { broken = true; return null; }
                for (int n = 0; n < text; n += 4) Marshal.WriteInt32(who, n, 0); for (int n = 0; n < app; n += 4) Marshal.WriteInt32(a, n, 0); for (int n = 0; n < profile; n += 4) Marshal.WriteInt32(i, n, 0);
                string ask = path.Replace('\\', '/').ToLowerInvariant(); if (ask.Length > 2000) ask = exe; Marshal.Copy(ask.ToCharArray(), 0, who, ask.Length); Marshal.WriteInt32(a, 0, app | 4 << 16); Marshal.WriteInt32(i, 0, profile | 1 << 16); IntPtr p;
                if (find(s, who, out p, a) == 0 && info(s, p, i) == 0) { name = Marshal.PtrToStringUni(new IntPtr(i.ToInt64() + 4)); if (string.IsNullOrEmpty(name) || name.Length > 60) name = null; }
                known[exe] = name; return name;
            }
            catch (AccessViolationException) { CardLib.Fell(); return null; } catch (DllNotFoundException) { broken = true; return null; } catch (EntryPointNotFoundException) { broken = true; return null; }
            finally { if (s != IntPtr.Zero && close != null && !CardLib.Gone) close(s); Marshal.FreeHGlobal(who); Marshal.FreeHGlobal(a); Marshal.FreeHGlobal(i); }
        }
    }

    /// Recognizes games by where they were installed and by what Windows and the stores already know about them.
    public static class Library
    {
        // Games that run through a program with another name, from any folder of any disk.
        static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "vodka.exe", "GTA VI" } };
        static readonly string[] Helpers = { "launcher", "helper", "overlay", "crash", "anticheat", "easyanticheat", "beservice", "setup", "install", "riotclient", "wallpaper", "eadesktop", "webhelper", "vc_redist", "clientux", "clientservices", "leagueclient", "dxwebsetup", "benchmarktool" };
        static readonly string[] Folders = { @"\steamapps\common\", @"\xboxgames\", @"\epic games\", @"\riot games\", @"\ea games\", @"\origin games\", @"\gog games\", @"\gog galaxy\games\", @"\ubisoft game launcher\games\", @"\battle.net\games\", @"\games\", @"\jogos\" };
        // Full screen and busy on the graphics chip, and still not games.
        static readonly HashSet<string> Never = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "explorer", "chrome", "msedge", "firefox", "brave", "opera", "vlc", "mpc-hc64", "mpv", "obs64", "discord", "blender", "photoshop", "afterfx", "adobe premiere pro", "resolve", "davinci resolve", "powerpnt", "code", "devenv", "unity", "unrealeditor", "steam", "steamwebhelper", "applicationframehost", "netflix", "spotify", "lockapp", "shellexperiencehost", "searchhost", "taskmgr", "boxbox", "throttlestop", "msiafterburner", "teams", "ms-teams", "zoom", "whatsapp", "mstsc", "vmconnect", "docker desktop", "figma", "wallpaper32", "wallpaper64", "photos", "microsoft.media.player", "video.ui", "nvidia app", "geforcenow", "lghub", "snippingtool", "screenclippinghost", "screensketch", "screenrec", "sharex", "lightshot", "greenshot", "mspaint", "notepad", "winword", "excel", "outlook", "acrobat", "acrord32", "soffice.bin", "claude", "chatgpt", "cursor", "windowsterminal", "moonlight", "parsecd", "anydesk", "teamviewer", "llama-server", "sd-server" };

        public static string Slug(string name)
        {
            StringBuilder b = new StringBuilder(); foreach (char c in name.Normalize(NormalizationForm.FormD)) if (c < 128 && char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c)); else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && b.Length > 0 && b[b.Length - 1] != '-' && c != '\'' && c != '’' && c != '™' && c != '®') b.Append('-');
            string s = b.ToString().Trim('-'); return s.Length == 0 ? "jogo" : s;
        }
        internal static string Clean(string name) { return Regex.Replace(name.Replace("™", "").Replace("®", "").Replace("©", ""), @"\s+", " ").Trim().TrimEnd('.'); }
        static bool Helper(string exe) { string n = exe.ToLowerInvariant(); foreach (string h in Helpers) if (n.Contains(h)) return true; return false; }
        public static bool Suspect(string path) { return !string.IsNullOrEmpty(path) && !Helper(Path.GetFileName(path)) && !Never.Contains(Path.GetFileNameWithoutExtension(path)) && path.IndexOf(@"\windows\", StringComparison.OrdinalIgnoreCase) < 0 && !Program(path); }

        /// The same first look, only at the address: for the part with permission, which must not read what the stores wrote.
        internal static bool Looks(string path) { string exe = Path.GetFileName(path); if (Known.ContainsKey(exe)) return true; if (Helper(exe) || Tool(path) || Never.Contains(Path.GetFileNameWithoutExtension(path))) return false; foreach (string f in Folders) if (path.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }

        static readonly Dictionary<string, Found> cache = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
        /// null when it is not a game, as far as anyone knows.
        public static Found Identify(string path, IList<string> added, IList<string> refused)
        {
            if (string.IsNullOrEmpty(path)) return null; path = Haul.Home(path); string exe = Path.GetFileName(path); if (Has(refused, exe)) return null; Found f; lock (cache) if (cache.TryGetValue(path, out f)) return f;
            string name; if (Known.TryGetValue(exe, out name)) f = new Found(name, "Vodka");
            else if (Helper(exe) || Tool(path) || !Has(added, exe) && (Program(path) || Never.Contains(Path.GetFileNameWithoutExtension(path)) && path.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) < 0)) return null;
            else
            {
                f = FromSteam(path) ?? FromEpic(path) ?? FromItch(path) ?? FromFolder(path);
                if (f == null && (Has(added, exe) || Windows(path))) f = Guess(path); string own; if (f == null && path.IndexOf(@"\windows\", StringComparison.OrdinalIgnoreCase) < 0 && Arbiter.Gog(path, out own) > 0 && own != null) f = new Found(Clean(own), "GOG"); // these come last: a game that already has a history keeps its name
            }
            if (f != null) { f.Part = PartOf(path); if (File.Exists(path)) lock (cache) cache[path] = f; /* a disk that is away may come back with something else to say */ } return f;
        }
        static readonly Dictionary<string, bool> beside = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        /// A program that came from a store and that the store itself does not call a game, like one that sets up a controller: taken for a game, it kept the AI of this computer waiting for it to close.
        internal static bool Program(string path)
        {
            if (string.IsNullOrEmpty(path)) return false; path = Haul.Home(path); bool other; lock (cache) if (beside.TryGetValue(path, out other)) return other; if (path.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0) { Found f = FromSteam(path); other = f != null && Other_(Kind(f.App)); } else { EpicHall.One x = EpicHall.Of(path, EpicHall.All()); string own; other = x != null ? x.Kind < 0 : Regex.IsMatch(path, @"\\Epic Games\\(?:UE_[\d.]+|Launcher|DirectXRedist)\\", RegexOptions.IgnoreCase) || Arbiter.Gog(path, out own) < 0; ItchHall.One i = ItchHall.Of(path, ItchHall.All()); if (i != null) other = i.Tool; } lock (cache) beside[path] = other; return other;
        }
        static readonly Dictionary<string, string> kinds = new Dictionary<string, string>();
        /// What Steam says that a number is. Its files are big, so each answer is kept.
        internal static string Kind(string app) { if (app == null) return null; string k; lock (cache) if (kinds.TryGetValue(app, out k)) return k; k = Owned.Kind(SteamFolder(), app); lock (cache) kinds[app] = k; return k; }
        internal static bool Other_(string kind) { return kind == "tool" || kind == "application" || kind == "config" || kind == "video" || kind == "music" || kind == "driver" || kind == "hardware" || kind == "series" || kind == "episode" || kind == "guide"; }
        /// Things Steam installs beside games.
        static bool Tool(string path) { string p = path.ToLowerInvariant(); return p.Contains(@"\common\wallpaper_engine\") || p.Contains(@"\common\steamworks shared\") || p.Contains(@"\common\steamvr\") || p.Contains(@"\common\proton"); }
        static bool Has(IList<string> l, string exe) { if (l != null) foreach (string e in l) if (string.Equals(e, exe, StringComparison.OrdinalIgnoreCase)) return true; return false; }

        /// Used for a program that behaves like a game but came from no known place.
        public static Found Guess(string path)
        {
            string n = NvCatalog.Name(path); if (n != null) return new Found(Clean(n), "NVIDIA");
            try { FileVersionInfo v = FileVersionInfo.GetVersionInfo(path); foreach (string s in new string[] { v.ProductName, v.FileDescription }) if (!string.IsNullOrEmpty(s) && s.Trim().Length > 2 && s.Length < 48 && s.IndexOf("Unreal", StringComparison.OrdinalIgnoreCase) < 0 && s.IndexOf("BootstrapPackagedGame", StringComparison.OrdinalIgnoreCase) < 0) return new Found(Clean(s), "programa"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            string d = Path.GetDirectoryName(path); while (d != null && Regex.IsMatch(Path.GetFileName(d), @"^(bin|binaries|win64|x64|win32|game|build|retail|windowsnoeditor)?$", RegexOptions.IgnoreCase)) d = Path.GetDirectoryName(d);
            string folder = d == null ? "" : Path.GetFileName(d); return new Found(folder.Length > 1 ? folder : Path.GetFileNameWithoutExtension(path), "pasta");
        }
        /// Some games keep the campaign and the online mode in two programs, often with the very same file name.
        public static string PartOf(string path)
        {
            string p = path.ToLowerInvariant(), d = Path.GetDirectoryName(p) ?? ""; if (Regex.IsMatch(p, @"\\(sp|singleplayer|single-player|campaign|campanha)\\|[_\-](sp|singleplayer|campaign)\.exe$")) return "Campanha"; if (Regex.IsMatch(p, @"\\(mp|multiplayer)\\|[_\-](mp|multiplayer)\.exe$")) return "Online";
            try { foreach (string s in new string[] { "sp", "singleplayer", "campaign" }) if (Directory.Exists(Path.Combine(d, s)) && Directory.GetFiles(Path.Combine(d, s), "*.exe").Length > 0) return "Online"; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return null;
        }
        static Found FromSteam(string path)
        {
            const string mark = @"\steamapps\common\"; int at = path.IndexOf(mark, StringComparison.OrdinalIgnoreCase); if (at < 0) return null; string apps = path.Substring(0, at) + @"\steamapps", rest = path.Substring(at + mark.Length); int cut = rest.IndexOf('\\'); if (cut <= 0) return null; string folder = rest.Substring(0, cut);
            Found f = new Found(Clean(folder), "Steam");
            try { foreach (string m in Directory.GetFiles(apps, "appmanifest_*.acf")) { string t = File.ReadAllText(m); if (string.Equals(Field(t, "installdir"), folder, StringComparison.OrdinalIgnoreCase)) { f = new Found(Clean(Field(t, "name") ?? folder), "Steam"); f.App = Field(t, "appid"); break; } } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (f.App == null) f.App = SteamApp(f.Name); return f;
        }
        static Dictionary<string, string> owned;
        /// Steam's number for a game that may no longer be installed, by the names Steam keeps for this account.
        public static string SteamApp(string name)
        {
            if (string.IsNullOrEmpty(name)) return null; Dictionary<string, string> all = owned; if (all == null) { all = new Dictionary<string, string>(); using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps")) if (k != null) foreach (string n in k.GetSubKeyNames()) using (Microsoft.Win32.RegistryKey a = k.OpenSubKey(n)) { string s = a == null ? null : a.GetValue("Name") as string; if (!string.IsNullOrEmpty(s)) all[Slug(s).Replace("-", "")] = n; } owned = all; } string id; return all.TryGetValue(Slug(name).Replace("-", ""), out id) ? id : null;
        }
        public static string SteamFolder() { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) { string s = k == null ? null : k.GetValue("SteamPath") as string; return s == null ? null : s.Replace('/', '\\'); } }
        internal static string Field(string text, string name) { Match m = Regex.Match(text, "\"" + name + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null; }
        static Found FromEpic(string path)
        {
            EpicHall.One x = EpicHall.Of(path, EpicHall.All()); return x == null || x.Kind < 0 ? null : new Found(x.Name, "Epic");
        }
        static Found FromItch(string path) { ItchHall.One x = ItchHall.Of(path, ItchHall.All()); return x == null || x.Tool ? null : new Found(x.Name, ItchHall.Store); }
        static Found FromFolder(string path)
        {
            string p = path.ToLowerInvariant(); foreach (string f in Folders) { int at = p.IndexOf(f); if (at < 0) continue; if (f == @"\games\" || f == @"\jogos\") { int end = path.IndexOf('\\', at + f.Length); if (!Arbiter.Plays(path, end < 0 ? null : path.Substring(0, end))) return null; } /* anybody makes a folder with this name, and puts anything there */ else if (f == @"\xboxgames\") { int end = p.IndexOf(@"\content\", at); if (end > 0 && Directory.Exists(path.Substring(0, end)) && !File.Exists(path.Substring(0, end) + @"\Content\MicrosoftGame.config")) return null; } string n = NvCatalog.Name(path); if (n != null) return new Found(Clean(n), "NVIDIA"); string rest = path.Substring(at + f.Length); int cut = rest.IndexOf('\\'); return cut > 0 ? new Found(Clean(rest.Substring(0, cut)), "pasta") : Guess(path); } return null;
        }
        /// The list Windows keeps for its own game mode. The drive letter is left out: an external disk may come back with another one.
        static bool Windows(string path)
        {
            string tail = path.Length > 3 ? path.Substring(2) : path;
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children")) if (k != null) foreach (string c in k.GetSubKeyNames()) using (Microsoft.Win32.RegistryKey g = k.OpenSubKey(c)) { string w = g == null ? null : g.GetValue("MatchedExeFullPath") as string; if (w != null && w.Length > 3 && w.Substring(2).Equals(tail, StringComparison.OrdinalIgnoreCase)) return true; }
            return false;
        }
        internal static void Forget() { lock (cache) { cache.Clear(); beside.Clear(); kinds.Clear(); } Arbiter.Forget(); }

        // ---- time already played, before this program existed
        /// Minutes by Steam's own count, by application number. Several accounts on the same machine add up.
        public static Dictionary<string, int> SteamMinutes()
        {
            Dictionary<string, int> all = new Dictionary<string, int>(); string steam = null; using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) if (k != null) steam = k.GetValue("SteamPath") as string; if (steam == null) return all;
            try { string users = Path.Combine(steam.Replace('/', '\\'), "userdata"); if (Directory.Exists(users)) foreach (string u in Directory.GetDirectories(users)) { string f = Path.Combine(u, @"config\localconfig.vdf"); if (File.Exists(f)) SteamParse(File.ReadAllText(f), all); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return all;
        }
        internal static void SteamParse(string text, Dictionary<string, int> all)
        {
            // "730" { ... "Playtime" "123" ... } : the number is the closest numeric block that is still open.
            List<string> open = new List<string>(); string last = null; Match m = Regex.Match(text, "\"((?:[^\"\\\\]|\\\\.)*)\"|[{}]");
            string before = null; for (; m.Success; m = m.NextMatch())
            {
                if (m.Value == "{") { open.Add(last ?? ""); last = before = null; continue; } if (m.Value == "}") { if (open.Count > 0) open.RemoveAt(open.Count - 1); last = before = null; continue; }
                string v = m.Groups[1].Value; int n; if (before == "Playtime" && open.Count > 0 && int.TryParse(v, out n) && Regex.IsMatch(open[open.Count - 1], @"^\d+$")) { int old; all.TryGetValue(open[open.Count - 1], out old); all[open[open.Count - 1]] = old + n; before = null; last = v; continue; } before = last = v;
            }
        }
        /// Minutes each program spent in front, as Windows itself counts them.
        public static Dictionary<string, int> WindowsMinutes()
        {
            Dictionary<string, int> all = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}\Count")) if (k != null) foreach (string n in k.GetValueNames())
            {
                byte[] b = k.GetValue(n) as byte[]; if (b == null || b.Length < 68) continue; int minutes = (int)(BitConverter.ToUInt32(b, 12) / 60000); if (minutes < 1) continue; string path = Rot13(n); path = path.Replace("{6D809377-6AF0-444B-8957-A3773F02200E}", @"C:\Program Files").Replace("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", @"C:\Program Files (x86)"); if (path.Length > 3 && path[1] == ':') all[path] = minutes;
            }
            return all;
        }
        static string Rot13(string s) { StringBuilder b = new StringBuilder(s.Length); foreach (char c in s) b.Append(c >= 'a' && c <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c >= 'A' && c <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c); return b.ToString(); }

        // ---- where a game lives
        [StructLayout(LayoutKind.Sequential)] struct Ask { public int Property, Query; public byte Extra; }
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string f, uint access, uint share, IntPtr s, uint how, uint flags, IntPtr t);
        [DllImport("kernel32")] static extern bool DeviceIoControl(IntPtr h, uint code, ref Ask q, int size, byte[] to, int max, out int got, IntPtr o);
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        /// True for a disk connected by USB, also when Windows calls it a fixed disk.
        public static bool External(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 2 || path[1] != ':') return false; IntPtr h = CreateFile(@"\\.\" + path.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1)) return false;
            try { Ask q = new Ask(); byte[] b = new byte[1024]; int got; return DeviceIoControl(h, 0x2D1400, ref q, 12, b, b.Length, out got, IntPtr.Zero) && got > 32 && BitConverter.ToInt32(b, 28) == 7; } finally { CloseHandle(h); }
        }
    }

    /// What is remembered about each game.
    public sealed class GameInfo
    {
        public string Name { get; set; } public string Source { get; set; } public string App { get; set; } public string Path { get; set; }
        public int Before { get; set; }          // minutes counted by Steam or Windows before this program started to count
        public string BeforeFrom { get; set; }
        public int Seconds { get; set; }         // counted here
        public int Matches { get; set; } public string Last { get; set; } public bool External { get; set; }
        /// Steam keeps counting while the game runs, so its number already includes ours.
        /// Puts the person's number in the place of what was counted until then.
        public void Correct(GameProfile p) { if (p == null || p.Hours <= 0 || BeforeFrom == "Steam") return; Before = p.Hours - p.HoursAt / 60; BeforeFrom = "Você"; if (Minutes < p.Hours) Before = p.Hours - Seconds / 60; }
        /// "38", "37,8", "37:50" or "37 h 50 min" in minutes, -1 when it is none of these.
        public static int Clock(string text)
        {
            Match m = Regex.Match((text ?? "").Trim().ToLowerInvariant(), @"^(\d{1,5})(?:[.,](\d{1,2})\s*(?:h|horas?)?|\s*(?::|h|horas?)\s*(?:e\s*)?(?:([0-5]?\d)\s*(?:m|min|minutos?)?)?)?$"); if (!m.Success) return -1;
            int h = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), r = m.Groups[2].Success ? (int)Math.Round(double.Parse("0." + m.Groups[2].Value, CultureInfo.InvariantCulture) * 60) : m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0; return h * 60 + r;
        }
        public int Minutes { get { return BeforeFrom == "Steam" ? Math.Max(Before, Seconds / 60) : Before + Seconds / 60; } }
    }

    public sealed class Shelf
    {
        readonly string file; readonly object gate = new object(); Dictionary<string, GameInfo> games = new Dictionary<string, GameInfo>();
        public Shelf(string path) { file = path; games = Read(path); }
        /// The games of this folder. The voice asked for them by the name of the file and gave the one of the matches: it never knew a game, and said that the matches were damaged.
        internal static Dictionary<string, GameInfo> In(string folder) { return Read(Path.Combine(folder, "jogos.json")); }
        public static Dictionary<string, GameInfo> Read(string path)
        {
            try { if (File.Exists(path)) return Store.Parsed<Dictionary<string, GameInfo>>(path, null) ?? new Dictionary<string, GameInfo>(); } catch (IOException) { } catch (UnauthorizedAccessException) { } /* it did not open now, which is not being broken */ catch (Exception e) { Store.Bad(path, e); }
            return new Dictionary<string, GameInfo>();
        }
        /// The file that did not open at the start is asked for again, without waiting for the next match.
        internal void Late() { lock (gate) if (Store.Shut(file)) { Join_(); if (!Store.Shut(file)) Save(); } }
        void Join_() { if (Store.Shut(file)) { Dictionary<string, GameInfo> had = Read(file); foreach (KeyValuePair<string, GameInfo> x in had) { GameInfo g; if (x.Value == null) continue; if (!games.TryGetValue(x.Key, out g) || g == null) games[x.Key] = x.Value; else { g.Seconds += x.Value.Seconds; g.Matches += x.Value.Matches; if (g.Before == 0) { g.Before = x.Value.Before; g.BeforeFrom = x.Value.BeforeFrom; } } } } /* it did not open at the start: now what was there and what came since are one */ }
        void Save() { Join_(); Store.Write(file, Store.Js().Serialize(games)); }
        GameInfo Get(Found f) { GameInfo g; if (!games.TryGetValue(f.Key, out g) || g == null) games[f.Key] = g = new GameInfo(); g.Name = f.Name; g.Source = f.Source; if (f.App != null) g.App = f.App; return g; }
        public void Opened(Found f, string path) { lock (gate) { GameInfo g = Get(f); g.Path = path; g.External = Library.External(path); g.Last = Store.Stamp(DateTime.Now); Save(); } }
        public void Closed(Found f, int seconds) { lock (gate) { GameInfo g = Get(f); g.Seconds += seconds; g.Matches++; g.Last = Store.Stamp(DateTime.Now); Save(); } }
        /// Adds the time of a match that a crash cut. Returns the name of the game, or null.
        public string Recovered(string key, int seconds) { lock (gate) { GameInfo g; if (!games.TryGetValue(key, out g) || g == null) return null; g.Seconds += seconds; g.Matches++; Save(); return g.Name; } }
        /// A game that is known by its program although its disk is not here right now.
        public Found Named(string path) { string exe = Path.GetFileName(path); lock (gate) foreach (KeyValuePair<string, GameInfo> k in games) { GameInfo g = k.Value; if (g != null && g.Path != null && string.Equals(Path.GetFileName(g.Path), exe, StringComparison.OrdinalIgnoreCase)) { Found f = new Found(g.Name, g.Source); f.Key = k.Key; f.App = g.App; return f; } } return null; }
        /// Fills the shelf with what Steam and Windows already know. Runs once per start, on a background thread.
        public void Learn(IList<string> added, IList<string> refused)
        {
            Dictionary<string, int> steam = Library.SteamMinutes(), windows = Library.WindowsMinutes(); lock (gate)
            {
                Dictionary<string, int> sum = new Dictionary<string, int>(); foreach (KeyValuePair<string, int> w in windows)
                {
                    Found f = Library.Identify(w.Key, added, refused); if (f == null) continue; GameInfo g = Get(f); if (g.Path == null || w.Value > 30) g.Path = w.Key; if (File.Exists(w.Key)) g.External = Library.External(w.Key); int m; sum.TryGetValue(f.Key, out m); sum[f.Key] = m + w.Value;
                }
                foreach (KeyValuePair<string, int> s in sum) { GameInfo g = games[s.Key]; if (g.App == null && g.BeforeFrom == null) { g.Before = s.Value; g.BeforeFrom = "Windows"; } }
                foreach (GameInfo g in games.Values) if (g != null && g.App == null && g.Path != null && g.Path.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) >= 0) g.App = Library.SteamApp(g.Name); // removed from the disk, but Steam remembers it
                foreach (GameInfo g in games.Values) { int m; if (g != null && g.App != null && steam.TryGetValue(g.App, out m) && m > 0) { g.Before = m; g.BeforeFrom = "Steam"; } }
                Save();
            }
        }
    }

    static class Store
    {
        public static string Stamp(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }
        public static DateTime Time(string s) { DateTime t; return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : DateTime.MinValue; }
        /// The whole file. Somebody writing or checking it at that very moment is waited for: a file in use is not a broken one.
        /// A whole file was once taken for a broken one, in the second the program opened, and nobody knows what got in the way. So nothing is called broken before it was read three times. Why the first time failed stays written beside it, only when a later one went well.
        internal const string Slip = "leitura-repetida.txt"; internal static T Parsed<T>(string file, Func<string, T> parse)
        {
            Exception why = null; for (int i = 0; ; i++) try { string s = Text(file); T x = parse != null ? parse(s) : Js().Deserialize<T>(s); if (why != null) try { File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), Slip), DateTime.Now + " " + Path.GetFileName(file) + "\r\n" + Secrets.Fault(why)); } catch (IOException) { } catch (UnauthorizedAccessException) { } return x; } catch (IOException) { throw; } catch (UnauthorizedAccessException) { throw; } catch (Exception e) { if (i == 2) { Aside(file); throw; } why = e; System.Threading.Thread.Sleep(60); }
        }
        public static string Text(string file) { string s = Raw(file); return Dear(file) && !Sound(s) ? Mend(file, s) : s; }
        static string Raw(string file) { int most = Shut(file) ? 2 : 20; /* who did not open a moment ago is not waited for so long again */ for (int i = 0; ; i++) try { string s = Crypt.Text(file); Shut_(file, false); return s; } catch (Foreign) { Shut_(file, false); throw; /* it was read; it is of another account, and is kept apart like a broken one */ } catch (IOException) { if (!Again_(file, i, most)) throw; } catch (UnauthorizedAccessException) { if (!Again_(file, i, most)) throw; } }
        static bool Again_(string file, int i, int most) { bool there = File.Exists(file); if (!there) using (Held(file)) there = File.Exists(file); /* away only for the instant of a swap is not gone */ if (there && i < most) { System.Threading.Thread.Sleep(50); return true; } if (there) Shut_(file, true); return false; }
        /// The ones that were there and did not open. Who asked for it went on with nothing, and that nothing is never written over what the person has: until it opens again, nothing is written there.
        static readonly HashSet<string> shut = new HashSet<string>(StringComparer.OrdinalIgnoreCase); static void Shut_(string file, bool on) { string f = Path.GetFullPath(file); lock (shut) if (on) shut.Add(f); else if (shut.Count > 0) shut.Remove(f); } public static bool Shut(string file) { lock (shut) return shut.Count > 0 && shut.Contains(Path.GetFullPath(file)); }
        /// Is it there? In the middle of a swap by another program it is not, for an instant; and when the computer fell in that instant, what was ready beside it takes the place.
        public static bool There(string file) { for (int i = 0; i < 25; i++) { if (File.Exists(file)) return true; if (!File.Exists(file + ".novo") && !File.Exists(file + Copy) && !File.Exists(file + Crypt.Old)) using (Held(file)) { /* the swap may have ended between the two questions: only with the turn, when nobody is writing, not there means not there */ if (File.Exists(file)) return true; if (!File.Exists(file + ".novo") && !File.Exists(file + Copy) && !File.Exists(file + Crypt.Old)) return false; } System.Threading.Thread.Sleep(10); } return Rescue_(file) || File.Exists(file); }
        static bool Rescue_(string file) { using (Held(file)) try { string next = file + ".novo", old = file + Crypt.Old; if (!File.Exists(file) && File.Exists(old)) { File.Move(old, file); return true; } /* it fell while the words of before were being closed */ if (File.Exists(file) || !File.Exists(next) || !(file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? Whole(next) : new FileInfo(next).Length > 0)) return false; File.Move(next, file); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// At the start: every file that a fall left ready and without its name.
        public static void Rescue(string folder) { try { if (Directory.Exists(folder)) foreach (string n in Directory.GetFiles(folder, "*.novo")) { string f = n.Substring(0, n.Length - 5); if (!File.Exists(f) && (Dear(f) || Array.IndexOf(main, Path.GetFileName(f)) >= 0)) There(f); /* only what is never erased on purpose: an original that was already given back must not come back */ } } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// Reading, changing and writing as one step, also for the other programs of the house: without it the change of one of them is lost.
        public static IDisposable Held(string file) { return new Hold_(Turn(file)); }
        sealed class Hold_ : IDisposable { readonly System.Threading.Mutex m; readonly bool mine; public Hold_(System.Threading.Mutex turn) { m = turn; if (m != null) try { mine = m.WaitOne(5000); } catch (System.Threading.AbandonedMutexException) { mine = true; } } public void Dispose() { if (m == null) return; if (mine) m.ReleaseMutex(); m.Dispose(); } }
        /// Years of use do not fit in the two million letters that .NET accepts when nobody says otherwise, and a file past that looked broken.
        public static JavaScriptSerializer Js() { JavaScriptSerializer j = new JavaScriptSerializer(); j.MaxJsonLength = int.MaxValue; return j; }
        /// The text to compare two things by. .NET does not promise the order it writes the properties in, and it does change while the program runs, when the memory is tidied up: the same choices came out as two different texts. Here the names are always in order.
        internal static string Steady(object o) { JavaScriptSerializer j = Js(); return j.Serialize(Sorted_(j.DeserializeObject(j.Serialize(o)))); }
        static object Sorted_(object o)
        {
            Dictionary<string, object> d = o as Dictionary<string, object>; if (d != null) { SortedDictionary<string, object> r = new SortedDictionary<string, object>(StringComparer.Ordinal); foreach (KeyValuePair<string, object> x in d) r[x.Key] = Sorted_(x.Value); return r; }
            object[] l = o as object[]; return l == null ? o : Array.ConvertAll<object, object>(l, Sorted_);
        }
        /// What only the person or the time can make again: of these the version before the last one always stays beside the file. The originals that are erased when they are given back are not here: an old copy of them would be a wrong original.
        static readonly HashSet<string> dear = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "partidas.json", "jogos.json", "falhas.json", "mudancas.json", "provas.json", "desejos.json", "jogadas.json", "casa.json", "rede.json", "cameras.json", "mesa.json", "ia.json", "avaliacoes.json", "aprendido.json", "uso.json", "consumo.json", "avisos.json", "arquivos.json", "ajustes-originais.json", "driver-antes.json", "mudados.json", "rotinas.json", "steam-conquistas.json" };
        static readonly string[] main = { "boxbox.json", "conversa.json", "steam-vendas.json", "steam-horas.json" }; /* these keep a copy by themselves */
        internal static bool Dear(string file) { return dear.Contains(Path.GetFileName(file)); }
        internal static bool Sound(string s) { s = (s ?? "").Trim('\uFEFF', ' ', '\t', '\r', '\n'); return s.Length > 1 && Pair(s[0], s[s.Length - 1]); } static bool Pair(char a, char b) { return a == '{' && b == '}' || a == '[' && b == ']'; } /* cut in the middle, it begins well and does not end */
        /// The file came back from a crash with nothing inside: the one of a moment before takes its place, and the broken one is kept for the notice.
        static string Mend(string file, string broken)
        {
            string from = file + Copy; if (!Whole(from)) return broken; try { string s = Crypt.Text(from); try { Aside(file); if (!Whole(file)) Put(file, Encoding.UTF8.GetBytes(s), false); } catch (IOException) { } catch (UnauthorizedAccessException) { } return s; } catch (IOException) { return broken; } catch (UnauthorizedAccessException) { return broken; }
        }
        /// Written beside, made to reach the disk and then swapped, so that a crash in the middle never leaves half a file.
        public static bool Write(string file, string text) { return Write(file, text, Dear(file)); }
        /// For what was there before this program changed something: the copy is of this very version, and never of the one before. An older one would bring back an original that was already given back, or lack the newest, and then our own change would be taken for the original.
        public static bool Original(string file, string text) { if (!Write(file, text)) return false; try { File.Copy(file, file + Copy, true); } catch (IOException) { try { File.Delete(file + Copy); } catch (IOException) { } catch (UnauthorizedAccessException) { } } catch (UnauthorizedAccessException) { } return true; }
        /// The version before the last one, for what cannot be made again. Only what is still whole gets there: after a crash Windows can give back a file of the right size with nothing but zeros inside.
        public const string Copy = ".copia"; public static bool Whole(string file)
        {
            try { if (Crypt.Covers(file) && Crypt.Closed(file)) return Sound(Crypt.Peek(file)); using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { byte[] b = new byte[4096]; int n = f.Read(b, 0, b.Length); char first = '\0', last = '\0'; for (int i = 0; i < n; i++) if (!Blank(b[i])) { first = (char)b[i]; break; } f.Seek(-Math.Min(f.Length, b.Length), SeekOrigin.End); n = f.Read(b, 0, b.Length); for (int i = n - 1; i >= 0; i--) if (!Blank(b[i])) { last = (char)b[i]; break; } return Pair(first, last) && f.Length > 1; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (Foreign) { } return false;
        }
        /// It opened, and what is inside is not whole. In use by another program at that instant is something else: a match history that was fine was announced as damaged because of it.
        internal static bool Spoilt(string file) { try { if (Crypt.Covers(file)) return !Sound(Crypt.Peek(file)); using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(f, Encoding.UTF8)) return !Sound(r.ReadToEnd()); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (Foreign) { return true; } return false; }
        /// It could not be used, after every try: it is kept for the notice, and the reason stays written beside it.
        internal static void Bad(string file, Exception why) { try { Aside(file); File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), Slip), DateTime.Now + " " + Path.GetFileName(file) + "\r\n" + Secrets.Fault(why)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// What did not open is kept before anything else is written in its place. A copy that has something is never given up for an empty one, and two different ones stay both.
        internal static bool Aside(string file)
        {
            string to = file + ".invalido"; try { byte[] now = Kept_(file); if (File.Exists(to)) { if (Array.TrueForAll(now, Blank_)) return true; byte[] was = Kept_(to); if (Alike(was, now)) return true; if (!Array.TrueForAll(was, Blank_)) File.Copy(to, to + "-antes", true); } File.WriteAllBytes(to, Crypt.Covers(file) && !Crypt.Is(now) ? Crypt.Shut(now) : now); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        /// What is inside, or the file as it is when this account does not open it.
        static byte[] Kept_(string file) { try { return Crypt.Bytes(file); } catch (Foreign) { return File.ReadAllBytes(file); } }
        static bool Blank_(byte b) { return b == 0 || Blank(b); } static bool Alike(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        /// Whole at both ends and still not readable in the middle: only asked once for each file, before this program writes it for the first time, because from then on what is there is ours.
        static readonly HashSet<string> ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool Torn(string file) { string f = Path.GetFullPath(file); lock (ours) if (ours.Contains(f)) return Spoilt(file); bool bad = Torn(file, true); lock (ours) ours.Add(f); return bad; }
        /// Is there something inside that cannot be read? Empty or absent is not that.
        internal static bool Torn(string file, bool deep) { try { if (!File.Exists(file) || new FileInfo(file).Length == 0) return false; if (Spoilt(file)) return true; if (deep) Js().DeserializeObject(Crypt.Text(file).Trim('\uFEFF')); return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (ArgumentException) { return true; } catch (InvalidOperationException) { return true; } }
        static bool Blank(byte b) { return b == 32 || b == 9 || b == 10 || b == 13 || b == 0xEF || b == 0xBB || b == 0xBF; /* the last three only mark the kind of text */ }
        public static bool Write(string file, string text, bool keep)
        {
            if (Shut(file)) return false; try { byte[] b = Encoding.UTF8.GetBytes(text); if (!Same(file, b)) { if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && Torn(file) && !Aside(file)) return false; /* what was broken may still be worth something */ Put(file, b, keep); } return true; }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        /// What is already on the disk is not written again: the disk is not woken for nothing.
        static bool Same(string file, byte[] b) { FileInfo f = new FileInfo(file); bool shut = Crypt.Covers(file); if (!f.Exists || !shut && f.Length != b.Length || b.Length > 4 << 20) return false; try { if (shut && !Crypt.Closed(file)) return false; /* the same, but still in plain words */ byte[] was = Kept_(file); if (was.Length != b.Length) return false; for (int i = 0; i < b.Length; i++) if (was[i] != b[i]) return false; return true; } catch (IOException) { return false; } }
        /// The same for any content, for who wants to know what went wrong. Until the swap, which is one step for Windows, the file of before is untouched: also with the disk full.
        internal const int Tries = 11; // each one a little later than the one before, so that two that collide do not go on colliding
        internal static void Put(string file, byte[] b, bool keep)
        {
            using (System.Threading.Mutex turn = Turn(file)) { bool mine = false; try { if (turn != null) try { mine = turn.WaitOne(5000); } catch (System.Threading.AbandonedMutexException) { mine = true; } if (Crypt.Covers(file)) Crypt.Settle(file); /* what goes to the copy is closed too */ for (int i = 0; ; i++) { if (Put_(file, b, keep, i == Tries)) return; System.Threading.Thread.Sleep(2 + 3 * i); } } finally { if (mine) turn.ReleaseMutex(); } }
        }
        /// The window, the program near the clock and the agent are separate programs that write the same files: each one waits for its turn. null: one with more permission made it, and this one goes without.
        static System.Threading.Mutex Turn(string file)
        {
            try { ulong h = 14695981039346656037; foreach (char c in Path.GetFullPath(file).ToUpperInvariant()) h = unchecked((h ^ c) * 1099511628211); return new System.Threading.Mutex(false, "BoxBox.Guarda." + h.ToString("x16")); } catch (UnauthorizedAccessException) { return null; } catch (IOException) { return null; } catch (System.Threading.WaitHandleCannotBeOpenedException) { return null; }
        }
        /// False when somebody without a turn took the one that was ready: it has to be written again, unless what is there is already this.
        internal static bool Put_(string file, byte[] b, bool keep, bool last)
        {
            string next = file + ".novo"; bool mine = false; byte[] w = Crypt.Covers(file) ? Crypt.Shut(b) : b; try
            {
                for (int i = 0; !mine; i++) try { using (FileStream f = new FileStream(next, FileMode.Create)) { mine = true; f.Write(w, 0, w.Length); f.Flush(true); } } catch (IOException) { if (mine || i == 100) throw; System.Threading.Thread.Sleep(15); } // another part is writing the same file
                for (int i = 0; ; i++) try { if (File.Exists(file)) File.Replace(next, file, keep && Whole(file) ? file + Copy : null); else File.Move(next, file); mine = false; return true; } catch (IOException) { if (!File.Exists(next)) { mine = false; if (Same(file, b)) return true; if (last) throw; return false; } if (i == 20) throw; System.Threading.Thread.Sleep(15); } catch (UnauthorizedAccessException) { if (i == 20 || !File.Exists(next)) throw; System.Threading.Thread.Sleep(15); } /* somebody is reading it at this very moment: what was going to be kept is not thrown away for that */
            }
            finally { if (mine) try { File.Delete(next); } catch (IOException) { } catch (UnauthorizedAccessException) { } } // half a file does not stay taking room
        }
    }
}
