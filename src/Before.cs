using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;

namespace BoxBox
{
    /// Brings along an installation made when the program had another name: folder, settings, start with Windows, shortcuts and the part with permission.
    static class Before
    {
        public const string Name = "Cer" + "ne", File_ = Name + ".exe"; static readonly string settings = Name.ToLowerInvariant() + ".json";
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Listed = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Name;
        public static bool Has(string folder) { return File.Exists(Path.Combine(folder, settings)); }
        public static Config Read(string folder) { return Config.Load(Path.Combine(folder, settings)); }
        /// The folders where it may have been.
        static List<string> Homes(string root) { List<string> l = new List<string>(); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(root + Listed)) { string f = k == null ? null : k.GetValue("InstallLocation") as string; if (!string.IsNullOrEmpty(f)) l.Add(f); } if (root == "") l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Name)); return l; }
        public static string Found(string root) { return Homes(root).Find(delegate(string f) { return File.Exists(Path.Combine(f, File_)) && (root != "" || Has(f) || f != Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Name)); }); }
        public static bool Startup(string root) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(root + Run)) return k != null && k.GetValue(Name) != null; }
        /// Something of it is still registered in Windows.
        public static bool Left(string root) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(root + Listed)) return k != null || Startup(root); }

        /// Where that folder goes: beside it, with the name of today. A folder that the user named stays where it is.
        public static string Place(string folder) { string to = Path.Combine(Path.GetDirectoryName(folder) ?? folder, "BoxBox"); return string.Equals(Path.GetFileName(folder), Name, StringComparison.OrdinalIgnoreCase) && !(Directory.Exists(to) && Directory.GetFileSystemEntries(to).Length > 0) ? to : folder; }
        /// Moves the folder in one piece, so nothing is copied halfway, and gives the files the names of today. Returns where it ended up.
        public static string Move(string folder)
        {
            string to = Place(folder); if (to != folder) try { if (Directory.Exists(to)) Directory.Delete(to); Directory.Move(folder, to); } catch (IOException) { to = folder; } catch (UnauthorizedAccessException) { to = folder; } Adopt(to); return to;
        }
        /// The files of a folder. What already exists with the name of today is never replaced.
        public static void Adopt(string folder)
        {
            try
            {
                foreach (string end in new string[] { "", ".invalido" }) Rename(Path.Combine(folder, settings + end), Path.Combine(folder, "boxbox.json" + end)); string exe = Path.Combine(folder, File_), now = Path.Combine(folder, "BoxBox.exe");
                if (File.Exists(exe) && File.Exists(now)) { string old = Path.Combine(folder, "versao-" + Install.Number(exe)); Directory.CreateDirectory(old); Rename(exe, Path.Combine(old, "BoxBox.exe")); if (File.Exists(exe)) File.Delete(exe); } else Rename(exe, now);
                foreach (string f in Directory.GetFiles(folder, Name + "-*.ico")) File.Delete(f); foreach (string d in Directory.GetDirectories(folder, "versao-*")) Adopt(d);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        static void Rename(string from, string to) { if (File.Exists(from) && !File.Exists(to)) File.Move(from, to); }

        /// Out of the start, of the list of programs and of the shortcuts, which now open this program.
        public static void Unregister(string root, string exe)
        {
            if (root == "") try { string menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs); foreach (string h in Homes(root)) foreach (string l in Icons.Links(Path.Combine(h, File_))) if (string.Equals(l, Path.Combine(menu, Name + ".lnk"), StringComparison.OrdinalIgnoreCase)) File.Delete(l); else Icons.Point(l, exe, null, exe); } catch (Exception) { }
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(root + Run, true)) if (k != null) k.DeleteValue(Name, false); Registry.CurrentUser.DeleteSubKeyTree(root + Listed, false);
        }
        /// Two of them would fight for the keyboard, so the one that is open is asked to leave.
        public static void Quit() { EventWaitHandle leave; if (!EventWaitHandle.TryOpenExisting(Name + ".Quit", out leave)) return; using (leave) leave.Set(); for (int i = 0; i < 50; i++) { Mutex m; if (!Mutex.TryOpenExisting(Name + ".Host", out m)) return; m.Dispose(); Thread.Sleep(200); } }

        // ---- the part with permission
        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name); } }
        public static string Helper { get { return Path.Combine(Folder, File_); } }
        public const string GpuTask = Name + @"\GPU", TsTask = Name + @"\ThrottleStop", Gpu = Name + ".Gpu", Frames = Name + ".Frames";
        /// Runs elevated, after the new part is in place: the old tasks and the old folder.
        public static void Retire(Func<string, int> tasks)
        {
            foreach (string t in new string[] { GpuTask, TsTask }) { tasks("/End /TN \"" + t + "\""); tasks("/Delete /F /TN \"" + t + "\""); }
            try { object s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); Type y = s.GetType(); y.InvokeMember("Connect", BindingFlags.InvokeMethod, null, s, new object[0]); object top = y.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, s, new object[] { "\\" }); top.GetType().InvokeMember("DeleteFolder", BindingFlags.InvokeMethod, null, top, new object[] { Name, 0 }); } catch (Exception) { } // an empty folder in the list of tasks does no harm
            for (int i = 0; Directory.Exists(Folder) && i < 20; i++) try { Directory.Delete(Folder, true); } catch (IOException) { Thread.Sleep(300); } catch (UnauthorizedAccessException) { Thread.Sleep(300); }
        }
    }
}
