using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoxBox
{
    /// The picture of each game, from whatever already has it on this computer: Steam, the program itself, its folder, the store that
    /// installed it, a shortcut. Nothing is downloaded. What was found is kept, so a game on a disk that is away does not lose its picture.
    static class Art
    {
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int PrivateExtractIconsW(string file, int index, int w, int h, IntPtr[] icons, int[] ids, int n, uint flags); [DllImport("user32")] static extern bool DestroyIcon(IntPtr i);
        static readonly Dictionary<string, string> heroes = new Dictionary<string, string>(); static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        static string Folder(string app) { string s = Library.SteamFolder(); return s == null || string.IsNullOrEmpty(app) ? null : Path.Combine(s, @"appcache\librarycache\" + app); }
        public static string Hero(string app)
        {
            string f = null; if (string.IsNullOrEmpty(app)) return null; if (heroes.TryGetValue(app, out f)) return f; try { string d = Folder(app); if (d != null && Directory.Exists(d)) foreach (string x in Directory.GetFiles(d, "library_hero.jpg", SearchOption.AllDirectories)) f = x; } catch (IOException) { } catch (UnauthorizedAccessException) { } heroes[app] = f; return f;
        }
        static string Kept(string folder, string key, bool mine) { return folder == null ? null : Path.Combine(folder, "icones\\" + Library.Slug(key) + (mine ? ".escolhido.png" : ".png")); }
        public static void Forget(string key) { icons.Remove(key); }
        /// folder: where copies are kept, null to keep none.
        public static ImageSource Icon(string key, GameInfo g, string folder)
        {
            ImageSource s; if (icons.TryGetValue(key, out s)) return s; BitmapSource b = null; string own = Kept(folder, key, true), copy = Kept(folder, key, false); try
            {
                b = Load(own); if (b == null && g != null) { b = Look(key, g, copy); if (b != null && copy != null && !File.Exists(copy)) Save(copy, b); }
            }
            catch (Exception) { } // a broken picture file only costs the picture
            icons[key] = b; return b;
        }
        /// The user's own picture. False when the file has none.
        public static bool Choose(string key, string folder, string file) { try { BitmapSource b = file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Program(file, 0) : Load(file); if (b == null) return false; Save(Kept(folder, key, true), b); Forget(key); return true; } catch (Exception) { return false; } }
        static BitmapSource Look(string key, GameInfo g, string copy)
        {
            string app = g.App ?? Library.SteamApp(g.Name), small = null, steam = Library.SteamFolder(), d = Folder(app); if (d != null && Directory.Exists(d)) foreach (string x in Directory.GetFiles(d, "*.jpg")) if (Path.GetFileNameWithoutExtension(x).Length == 40) small = x;
            BitmapSource b = small == null ? null : Load(Path.Combine(steam, @"steam\games\" + Path.GetFileNameWithoutExtension(small) + ".ico")), tiny = small == null ? null : Load(small); if (b != null) return b; bool here = g.Path != null && File.Exists(g.Path);
            if (here) { b = Program(g.Path, 0); if (b != null && (tiny == null || Alike(b, tiny))) return b; BitmapSource f = Beside(g.Path); if (f != null) return f; if (tiny == null) { f = Installed(key, g); if (f != null) return f; } }
            return tiny ?? Load(copy) ?? (here ? b : null) ?? Installed(key, g) ?? Shortcut(key, g);
        }
        /// The biggest picture inside a file.
        static BitmapSource Load(string f)
        {
            if (string.IsNullOrEmpty(f) || !File.Exists(f)) return null; using (FileStream s = File.OpenRead(f)) { BitmapFrame best = null; foreach (BitmapFrame x in BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames) if (best == null || x.PixelWidth > best.PixelWidth || x.PixelWidth == best.PixelWidth && x.Format.BitsPerPixel >= best.Format.BitsPerPixel) best = x; if (best == null || best.PixelWidth < 16) return null; return Fit(best); }
        }
        static BitmapSource Fit(BitmapSource b) { double k = Math.Min(1, 128.0 / Math.Max(b.PixelWidth, b.PixelHeight)); BitmapSource r = new WriteableBitmap(new FormatConvertedBitmap(k < 1 ? (BitmapSource)new TransformedBitmap(b, new ScaleTransform(k, k)) : b, PixelFormats.Bgra32, null, 0)); r.Freeze(); return r; }
        static BitmapSource Program(string exe, int index)
        {
            IntPtr[] i = new IntPtr[1]; if (PrivateExtractIconsW(exe, index, 128, 128, i, new int[1], 1, 0) < 1 || i[0] == IntPtr.Zero) return null; try { return Fit(Imaging.CreateBitmapSourceFromHIcon(i[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions())); } finally { DestroyIcon(i[0]); }
        }
        static void Save(string f, BitmapSource b) { try { Directory.CreateDirectory(Path.GetDirectoryName(f)); PngBitmapEncoder e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (FileStream o = File.Create(f)) e.Save(o); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// The program's icon may be the one every game of its engine comes with. Steam's small picture tells whether it is the right one.
        static bool Alike(BitmapSource a, BitmapSource b) { byte[] x = Tiny(a), y = Tiny(b); double sum = 0; for (int i = 0; i < x.Length; i++) if (i % 4 != 3) sum += Math.Abs(x[i] * x[i | 3] / 255 - y[i] * y[i | 3] / 255); return sum / (x.Length * .75) < 46; }
        static byte[] Tiny(BitmapSource b) { byte[] p = new byte[12 * 12 * 4]; new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(12.0 / b.PixelWidth, 12.0 / b.PixelHeight)), PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(0, 0, 12, 12), p, 48, 0); return p; }
        /// The logo named by the game's own description file.
        static BitmapSource Manifest(string d)
        {
            foreach (string m in new string[] { "MicrosoftGame.config", "appxmanifest.xml" }) { string f = Path.Combine(d, m); if (!File.Exists(f)) continue; foreach (string kind in new string[] { "Square480x480Logo", "Square150x150Logo", "StoreLogo", "Square44x44Logo", "Logo" }) { Match l = Regex.Match(File.ReadAllText(f), "\\b" + kind + "=\"([^\"]+)\"", RegexOptions.IgnoreCase); if (!l.Success) l = Regex.Match(File.ReadAllText(f), "<" + kind + ">([^<]+)</"); if (!l.Success) continue; string at = Path.Combine(d, l.Groups[1].Value), dir = Path.GetDirectoryName(at); BitmapSource b = Load(at); if (b == null && Directory.Exists(dir)) foreach (string x in Directory.GetFiles(dir, Path.GetFileNameWithoutExtension(at) + "*.png")) b = Load(x) ?? b; if (b != null) return b; } }
            return null;
        }
        /// In the game's own folder: what the stores leave there (GOG, Xbox) or a picture named as an icon.
        static BitmapSource Beside(string exe)
        {
            string d = Path.GetDirectoryName(exe); for (int up = 0; up < 5 && d != null && d.Length > 3 && !Regex.IsMatch(Path.GetFileName(d), "^(common|games|jogos|xboxgames|epic games|program files.*)$", RegexOptions.IgnoreCase); up++, d = Path.GetDirectoryName(d))
            {
                BitmapSource b0 = Manifest(d); if (b0 != null) return b0;
                List<string> found = new List<string>(Directory.GetFiles(d, "*.ico")); found.RemoveAll(delegate(string x) { return Regex.IsMatch(Path.GetFileName(x), "unins|setup|support|redist|launcher", RegexOptions.IgnoreCase); }); foreach (string n in new string[] { "icon0.png", "icon.png", "logo.png", @"sce_sys\icon0.png" }) if (File.Exists(Path.Combine(d, n))) found.Add(Path.Combine(d, n)); foreach (string x in found) { BitmapSource b = Load(x); if (b != null) return b; }
                if (up > 0) foreach (string side in Directory.GetDirectories(d)) { b0 = Manifest(side); if (b0 != null) return b0; } // a game started by another program keeps its own files in the folder next to it
            }
            return null;
        }
        static bool Named(string key, GameInfo g, string name) { string a = Library.Slug(name).Replace("-", ""); return a == key.Replace("-", "") || a == Library.Slug(g.Name).Replace("-", ""); }
        static BitmapSource From(string where) { if (string.IsNullOrEmpty(where)) return null; string f = Environment.ExpandEnvironmentVariables(where.Trim().Trim('"')); int index = 0, cut = f.LastIndexOf(','); if (cut > 2) { int.TryParse(f.Substring(cut + 1), out index); f = f.Substring(0, cut).Trim('"', ' '); } return !File.Exists(f) ? null : f.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ? Load(f) : Program(f, index); }
        /// The list of installed programs, where every store writes the picture it uses.
        static BitmapSource Installed(string key, GameInfo g)
        {
            foreach (Microsoft.Win32.RegistryKey root in new Microsoft.Win32.RegistryKey[] { Microsoft.Win32.Registry.LocalMachine, Microsoft.Win32.Registry.CurrentUser }) foreach (string at in new string[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" }) using (Microsoft.Win32.RegistryKey k = root.OpenSubKey(at)) if (k != null) foreach (string n in k.GetSubKeyNames()) using (Microsoft.Win32.RegistryKey p = k.OpenSubKey(n)) { if (p == null) continue; string dir = p.GetValue("InstallLocation") as string, name = p.GetValue("DisplayName") as string; if (!(dir != null && dir.Length > 4 && g.Path != null && g.Path.StartsWith(dir.Trim('"').Replace('/', '\\').TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) && (name == null || !Named(key, g, name))) continue; BitmapSource b = From(p.GetValue("DisplayIcon") as string); if (b != null) return b; }
            string riot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata"); if (Directory.Exists(riot)) foreach (string d in Directory.GetDirectories(riot)) if (Library.Slug(Path.GetFileName(d)).Replace("-", "").StartsWith(key.Replace("-", ""))) foreach (string f in Directory.GetFiles(d, "*.ico")) return Load(f); return null;
        }
        /// A shortcut with the name of the game, on the desktop or in the Start menu.
        static BitmapSource Shortcut(string key, GameInfo g)
        {
            object shell = null; foreach (Environment.SpecialFolder where in new Environment.SpecialFolder[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }) { string root = Environment.GetFolderPath(where); if (!Directory.Exists(root)) continue; string[] all; try { all = Directory.GetFiles(root, "*.*", where == Environment.SpecialFolder.DesktopDirectory || where == Environment.SpecialFolder.CommonDesktopDirectory ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories); } catch (UnauthorizedAccessException) { continue; }
                foreach (string f in all)
                {
                    string kind = Path.GetExtension(f).ToLowerInvariant(); if (kind != ".lnk" && kind != ".url" || !Named(key, g, Path.GetFileNameWithoutExtension(f))) continue; string icon = null, target = null; if (kind == ".url") { Match m = Regex.Match(File.ReadAllText(f), @"IconFile=([^\r\n]+)"); if (m.Success) icon = m.Groups[1].Value; }
                    else { if (shell == null) shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); object l = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { f }); icon = l.GetType().InvokeMember("IconLocation", BindingFlags.GetProperty, null, l, null) as string; target = l.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, l, null) as string; }
                    BitmapSource b = From(icon) ?? From(target); if (b != null) return b;
                } } return null;
        }
    }
}
