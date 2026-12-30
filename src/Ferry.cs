using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BoxBox
{
    /// Takes a game of the other stores to another disk. None of them lets another program tell it the new folder, so the files change disk and
    /// the old folder becomes a junction of Windows: the store and the game keep using the address they know. Nothing of the store is written.
    public static partial class Haul
    {
        /// Link: the folder the store knows. From and To: where the files are and where they go. One of the two is the link itself when the game leaves home or comes back.
        /// Step: "copy" the old place is whole, "swap" the folders are changing hands, "clean" the game already works from the new place.
        public sealed class Cargo { public string Name { get; set; } public string Source { get; set; } public string Link { get; set; } public string From { get; set; } public string To { get; set; } public string Step { get; set; } }
        /// One game that lives somewhere else.
        public sealed class Away { public string Name { get; set; } public string Link { get; set; } public string Real { get; set; } }
        const string Sheet = "mudanca-loja.json", Book = "mudados.json"; internal const string Shelf = "BoxBoxJogos"; static List<Away> known; static DateTime knownAt;
        static string File_(string name) { return Path.Combine(Path.GetDirectoryName(Note), name); }
        static T Load_<T>(string name) where T : class { try { return File.Exists(File_(name)) ? Ai.Js().Deserialize<T>(File.ReadAllText(File_(name))) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
        static void Write(Cargo t, string step) { t.Step = step; if (!Store.Write(File_(Sheet), Ai.Js().Serialize(t))) throw new IOException(Sheet); }

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr like);
        [DllImport("kernel32", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] send, int size, byte[] to, int max, out int got, IntPtr later);
        const uint Mount = 0xA0000003;
        static SafeFileHandle Door_(string folder, bool write) { return CreateFile(folder, write ? 0x40000000u : 0u, 7, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero); }
        /// Where a junction goes. null when the folder is an ordinary one, or another kind of link.
        internal static string Target(string folder)
        {
            try { if (string.IsNullOrEmpty(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0) return null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (NotSupportedException) { return null; }
            using (SafeFileHandle h = Door_(folder, false)) { byte[] b = new byte[16384]; int got; if (h.IsInvalid || !DeviceIoControl(h, 0x900A8, null, 0, b, b.Length, out got, IntPtr.Zero) || got < 16 || BitConverter.ToUInt32(b, 0) != Mount) return null; int at = BitConverter.ToUInt16(b, 8), size = BitConverter.ToUInt16(b, 10); if (16 + at + size > got) return null; string s = Encoding.Unicode.GetString(b, 16 + at, size); return s.StartsWith(@"\??\") && s.Length > 6 && s[5] == ':' ? s.Substring(4).TrimEnd('\\') : null; }
        }
        static void Join(string link, string real)
        {
            Directory.CreateDirectory(link); byte[] sub = Encoding.Unicode.GetBytes(@"\??\" + real), show = Encoding.Unicode.GetBytes(real); MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m); w.Write(Mount); w.Write((ushort)(12 + sub.Length + show.Length)); w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)sub.Length); w.Write((ushort)(sub.Length + 2)); w.Write((ushort)show.Length); w.Write(sub); w.Write((ushort)0); w.Write(show); w.Write((ushort)0); byte[] b = m.ToArray(); bool ok; int got, error; using (SafeFileHandle h = Door_(link, true)) { ok = !h.IsInvalid && DeviceIoControl(h, 0x900A4, b, b.Length, null, 0, out got, IntPtr.Zero); error = Marshal.GetLastWin32Error(); }
            if (!ok || !Eq(Target(link), real)) { Unlink(link); throw new IOException(new Win32Exception(error).Message); }
        }
        /// Takes the link away and never what is behind it: a folder with anything inside is refused by Windows.
        static void Unlink(string link) { if (Directory.Exists(link) || Target(link) != null) Directory.Delete(link, false); }
        static bool Eq(string a, string b) { return a != null && b != null && string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        static bool Under(string inside, string folder) { return inside.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
        static bool Clean_(string p) { try { return p != null && Regex.IsMatch(p, @"^[A-Za-z]:\\[^/:*?""<>|]+$") && Path.GetFullPath(p) == p && p.TrimEnd('\\') == p; } catch (ArgumentException) { return false; } catch (IOException) { return false; } catch (NotSupportedException) { return false; } }
        /// The folders may be erased later, so a strange one stops everything: nothing that holds Windows, the programs or the person's things.
        static bool Sound(Cargo t)
        {
            if (t == null || !Clean_(t.Link) || !Clean_(t.From) || !Clean_(t.To) || Eq(t.From, t.To) || !Eq(t.From, t.Link) && !Ours(t.From) || !Eq(t.To, t.Link) && !Ours(t.To)) return false; foreach (string a in new string[] { t.Link, t.From, t.To }) foreach (string b in new string[] { t.Link, t.From, t.To }) if (Under(a, b)) return false;
            foreach (Environment.SpecialFolder f in new Environment.SpecialFolder[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.Desktop, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData }) { string s = Environment.GetFolderPath(f); if (s != "" && (Eq(s, t.Link) || Under(s, t.Link))) return false; } return !Under(t.Link, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        }
        static bool Ours(string p) { return string.Equals(Path.GetFileName(Path.GetDirectoryName(p) ?? ""), Shelf, StringComparison.OrdinalIgnoreCase); }
        /// The place of a game on another disk. Coming back to its first disk, it is the folder the store knows.
        internal static string Goal(string link, string disk) { return Eq(link.Substring(0, 2), disk) ? link : disk + "\\" + Shelf + "\\" + Path.GetFileName(link); }
        /// The files of a folder that may be a link.
        internal static string Where(string folder) { return Target(folder) ?? folder; }
        static List<Away> Known() { lock (gate) { if (known == null || (DateTime.UtcNow - knownAt).TotalSeconds > 30) { known = Load_<List<Away>>(Book) ?? new List<Away>(); knownAt = DateTime.UtcNow; } return known; } }
        /// Windows says the real address of a program that is open; everything here knows the one of the store.
        internal static string Home(string path) { if (string.IsNullOrEmpty(path) || path.IndexOf("\\" + Shelf + "\\", StringComparison.OrdinalIgnoreCase) < 0) return path; foreach (Away a in Known()) if (a != null && a.Real != null && a.Link != null && Under(path, a.Real)) return a.Link + path.Substring(a.Real.Length); return path; }
        static void Remember(Cargo t, string real) { List<Away> l = new List<Away>(Load_<List<Away>>(Book) ?? new List<Away>()); l.RemoveAll(delegate(Away a) { return a == null || Eq(a.Link, t.Link); }); if (!Eq(real, t.Link)) l.Add(new Away { Name = t.Name, Link = t.Link, Real = real }); if (l.Count == 0) Gone(File_(Book)); else if (!Store.Write(File_(Book), Ai.Js().Serialize(l))) throw new IOException(Book); lock (gate) known = null; }

        static readonly Dictionary<string, string[]> Windows_ = new Dictionary<string, string[]> { { "Epic", new string[] { "EpicGamesLauncher" } }, { "Ubisoft", new string[] { "upc", "UbisoftConnect" } }, { "EA", new string[] { "EADesktop", "Origin" } }, { "Rockstar", new string[] { "SocialClubHelper", "RockstarErrorHandler" } }, { "Battle.net", new string[] { "Battle.net", "Agent" } }, { "GOG", new string[] { "GalaxyClient" } }, { "Riot", new string[] { "RiotClientServices" } }, { ItchHall.Store, new string[] { "itch" } }, { "Amazon Games", new string[] { "Amazon Games", "Amazon Games UI" } } };
        /// The store could be writing on the game at the same time.
        public static bool Working(string source) { string[] l; if (!Windows_.TryGetValue(source ?? "", out l)) return false; foreach (string n in l) { Process[] p = Process.GetProcessesByName(n); foreach (Process x in p) x.Dispose(); if (p.Length > 0) return true; } return false; }
        internal static string Shut(string source) { return Lang.T("Feche a loja primeiro, também no ícone perto do relógio: ") + source + "."; }
        static void Settled(Dictionary<string, long[]> had, List<string> files) { if (had.Count != files.Count) throw new IOException(Lang.T("o jogo mudou durante a cópia")); foreach (string f in files) { long[] v; FileInfo i = new FileInfo(f); if (!had.TryGetValue(f, out v) || v[0] != i.Length || v[1] != i.LastWriteTimeUtc.Ticks) throw new IOException(Lang.T("o jogo mudou durante a cópia")); } }

        /// null when the game works from the new place; otherwise what went wrong, with the old place as it was.
        public static string Ship(Cargo t, Predicate<string> open, Func<string, long> free, Func<string, string> kind)
        {
            lock (gate) { if (Title != null) return Lang.T("Já estou mudando um jogo de disco. Espere terminar."); Title = string.IsNullOrEmpty(t.Name) ? "?" : t.Name; } halt = false; Done = All = 0; Phase = "look"; bool began = false; FileStream hold = null; try
            {
                hold = Hold(); if (hold == null) return Lang.T("Já estou mudando um jogo de disco. Espere terminar."); string bad = Land(open); if (bad != null) return bad; if (t.Source == "Xbox" || t.Source == "Steam" || !Sound(t)) return Lang.T("Não achei a pasta deste jogo."); if (open(t.Source)) return Shut(t.Source);
                bool away = !Eq(t.From, t.Link), home = Eq(t.To, t.Link); if (!Directory.Exists(t.From) || !Eq(Where(t.Link), t.From)) return Lang.T("Não achei a pasta deste jogo."); if (!home && Directory.Exists(t.To) || Directory.Exists(t.To + Half) || Directory.Exists(t.Link + Aside)) return Lang.T("Já existe uma pasta deste jogo no outro disco. Não vou escrever por cima.");
                List<string> files = new List<string>(), folders = new List<string>(); Walk(t.From, files, folders); long size = 0, biggest = 0; Dictionary<string, long[]> had = new Dictionary<string, long[]>(); foreach (string f in files) { FileInfo i = new FileInfo(f); size += i.Length; biggest = Math.Max(biggest, i.Length); had[f] = new long[] { i.Length, i.LastWriteTimeUtc.Ticks }; if (f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Used(f)) return Lang.T("O jogo está aberto. Feche e tente de novo."); }
                string why = Fits(size, biggest, free(t.To), kind(t.To)); if (why == null && kind(t.Link) != "NTFS" && kind(t.Link) != "ReFS") why = Lang.T("O disco onde a loja guarda este jogo não está em NTFS, e só ele aceita a ligação para outro disco."); if (why != null) return why; All = size * 2; Write(t, "copy"); began = true;
                // the folder has to accept the change before hours of copy, and this also fails while anything inside is open
                if (away) { Directory.CreateDirectory(t.Link + Aside); Directory.Delete(t.Link + Aside); } else { Directory.Move(t.Link, t.Link + Aside); Directory.Move(t.Link + Aside, t.Link); }
                Phase = "copy"; Directory.CreateDirectory(Path.GetDirectoryName(t.To)); List<KeyValuePair<string, byte[]>> sums = new List<KeyValuePair<string, byte[]>>(); foreach (string d in folders) Directory.CreateDirectory(t.To + Half + d.Substring(t.From.Length)); foreach (string f in files) { string x = t.To + Half + f.Substring(t.From.Length); sums.Add(new KeyValuePair<string, byte[]>(x, Copy(f, x))); File.SetLastWriteTimeUtc(x, File.GetLastWriteTimeUtc(f)); File.SetAttributes(x, File.GetAttributes(f) & (FileAttributes.Hidden | FileAttributes.ReadOnly | FileAttributes.System | FileAttributes.Archive)); }
                Phase = "check"; foreach (KeyValuePair<string, byte[]> s in sums) if (!Same(Look(s.Key), s.Value)) throw new IOException(Lang.T("um arquivo chegou diferente no outro disco")); Rest(); if (open(t.Source)) throw new IOException(Lang.T("a loja foi aberta no meio")); List<string> last = new List<string>(); Walk(t.From, last, new List<string>()); Settled(had, last);
                Phase = "swap"; Write(t, "swap"); if (away) Unlink(t.Link); else Directory.Move(t.Link, t.Link + Aside); Directory.Move(t.To + Half, t.To); if (!home) Join(t.Link, t.To); Remember(t, t.To); Write(t, "clean"); began = false; Phase = "clean"; return Tidy(t);
            }
            catch (OperationCanceledException) { return Returned(t, began, Lang.T("Parei. O jogo continua onde estava.")); } catch (InvalidOperationException e) { return Returned(t, began, e.Message); } catch (PathTooLongException) { return Returned(t, began, Lang.T("Há um arquivo com o caminho comprido demais. Mude este pela própria loja.")); } catch (UnauthorizedAccessException) { return Returned(t, began, Lang.T("O Windows não deixou: ou algo do jogo está aberto, ou a pasta só muda com o Box Box aberto como administrador. O jogo continua onde estava.")); } catch (IOException e) { return Returned(t, began, Lang.T("Não mudei, e o jogo continua onde estava: ") + e.Message.TrimEnd('.') + "."); }
            finally { if (hold != null) hold.Dispose(); lock (gate) { Title = null; Phase = ""; } }
        }
        static string Returned(Cargo t, bool began, string say) { if (!began) return say; try { Return(t); return say; } catch (IOException) { } catch (UnauthorizedAccessException) { } return Lang.T("A mudança parou no meio e o Windows não deixou desfazer agora. Os arquivos antigos estão inteiros, e eu termino na próxima vez."); }
        /// The old place becomes the only one again. What is erased is only the copy, and only after the old files were seen in their place.
        static void Return(Cargo t)
        {
            if (Eq(t.From, t.Link))
            {
                if (Directory.Exists(t.Link + Aside)) { if (Target(t.Link) != null || Directory.Exists(t.Link) && Directory.GetFileSystemEntries(t.Link).Length == 0) Unlink(t.Link); if (Directory.Exists(t.Link)) throw new IOException(t.Link); Directory.Move(t.Link + Aside, t.Link); } if (!Directory.Exists(t.Link) || Target(t.Link) != null) throw new IOException(t.Link); Erase(t.To + Half); if (t.Step == "swap") Erase(t.To);
            }
            else { if (!Directory.Exists(t.From)) throw new IOException(t.From); if (Directory.Exists(t.Link + Aside)) Unlink(t.Link + Aside); if (t.Step == "swap") { if (Target(t.Link) != null) { if (!Eq(Target(t.Link), t.From)) Unlink(t.Link); } else if (Eq(t.To, t.Link)) Erase(t.Link); if (!Eq(t.To, t.Link)) Erase(t.To); if (!Directory.Exists(t.Link)) Join(t.Link, t.From); } Erase(t.To + Half); }
            if (t.Step == "swap") Remember(t, t.From); Gone(File_(Sheet));
        }
        static string Tidy(Cargo t)
        {
            bool home = Eq(t.To, t.Link); if (!Directory.Exists(t.To) || Target(t.To) != null || !home && !Eq(Target(t.Link), t.To)) return Lang.T("Não achei o jogo no lugar novo, então não apaguei nada do antigo."); try { Erase(Eq(t.From, t.Link) ? t.Link + Aside : t.From); Gone(File_(Sheet)); return null; } catch (IOException) { } catch (UnauthorizedAccessException) { } return Lang.T("O jogo já está no outro disco. Uma parte da pasta antiga está em uso, e eu apago na próxima vez.");
        }
        /// Finishes or undoes what was left in the middle.
        static string Land(Predicate<string> open) { Cargo t = Load_<Cargo>(Sheet); if (t == null) return null; if (!Sound(t)) { Gone(File_(Sheet)); return null; } if (open(t.Source)) return Lang.T("Uma mudança de disco ficou no meio. ") + Shut(t.Source); if (t.Step == "clean") return Tidy(t); Return(t); return null; }
        public static string MendOthers(Predicate<string> open) { lock (gate) { if (Title != null) return null; Title = ""; } FileStream hold = null; try { hold = Hold(); return hold == null ? null : Land(open); } finally { if (hold != null) hold.Dispose(); lock (gate) Title = null; } }
        internal static List<string> Disks() { List<string> l = new List<string>(); foreach (DriveInfo d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Fixed && d.IsReady) l.Add(d.Name.Substring(0, 2).ToUpperInvariant()); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l; }
        internal static bool Half_ { get { return File.Exists(File_(Sheet)); } }
    }
}
