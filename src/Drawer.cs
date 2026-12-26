using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Cerne
{
    /// What was moved in one go, so that it can be put back.
    public sealed class Moved { public string Time { get; set; } public string What { get; set; } public string Folder { get; set; } public List<string[]> Files { get; set; } public List<string> Made { get; set; } public bool Undone { get; set; } public Moved() { Files = new List<string[]>(); Made = new List<string>(); } }

    /// Puts the folders of the user in order and finds things in them. Nothing is ever erased or written over, it only works
    /// in the user's own folders, it shows what it will do before doing it, and everything goes back with one word.
    public static class Drawer
    {
        public const string Name = "arquivos.json"; public static string Folder; static readonly object gate = new object();
        /// Replaced by the tests: the folder of the user.
        internal static string Fake;
        static string Home { get { return Fake ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        static string Known(Environment.SpecialFolder f, string name) { return Fake != null ? Path.Combine(Fake, name) : Environment.GetFolderPath(f); }
        static string Downloads { get { if (Fake == null) try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders")) { string s = k == null ? null : k.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string; if (!string.IsNullOrEmpty(s)) return Environment.ExpandEnvironmentVariables(s); } } catch (System.Security.SecurityException) { } return Path.Combine(Home, "Downloads"); } }
        /// The folders it may work in, by the names people call them.
        static readonly string[][] Names = { new string[] { "downloads", "Downloads", "download downloads transferencias baixados" }, new string[] { "desktop", "Área de trabalho", "desktop area" }, new string[] { "documents", "Documentos", "documentos documento" }, new string[] { "pictures", "Imagens", "imagens fotos" }, new string[] { "videos", "Vídeos", "videos" }, new string[] { "music", "Músicas", "musicas musica" } };
        public static string Where(string id) { switch (id) { case "downloads": return Downloads; case "desktop": return Known(Environment.SpecialFolder.DesktopDirectory, "Desktop"); case "documents": return Known(Environment.SpecialFolder.MyDocuments, "Documents"); case "pictures": return Known(Environment.SpecialFolder.MyPictures, "Pictures"); case "videos": return Known(Environment.SpecialFolder.MyVideos, "Videos"); case "music": return Known(Environment.SpecialFolder.MyMusic, "Music"); } return null; }
        static string Label(string id) { return Array.Find(Names, delegate(string[] n) { return n[0] == id; })[1]; }
        static string Which(string all) { foreach (string[] n in Names) foreach (string w in n[2].Split(' ')) if (all.Contains(" " + w + " ")) return n[0]; return null; }

        static readonly string[][] Kinds = { new string[] { "Imagens", "jpg jpeg png gif webp bmp heic svg tif tiff ico raw psd" }, new string[] { "Vídeos", "mp4 mkv mov avi webm wmv m4v" }, new string[] { "Músicas", "mp3 wav flac ogg m4a aac wma opus" }, new string[] { "Documentos", "pdf doc docx odt txt md rtf ppt pptx odp epub" }, new string[] { "Planilhas", "xls xlsx ods csv" }, new string[] { "Compactados", "zip rar 7z tar gz iso" }, new string[] { "Instaladores", "exe msi msix appx" } };
        internal static string Kind(string file) { string e = Path.GetExtension(file).TrimStart('.').ToLowerInvariant(); foreach (string[] k in Kinds) if (Talk.In(e, k[1])) return k[0]; return "Outros"; }
        /// Shortcuts, hidden files and downloads still going stay where they are.
        static bool Leave(FileInfo f, DateTime now) { return (f.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0 || Talk.In(f.Extension.TrimStart('.').ToLowerInvariant(), "lnk url ini crdownload part partial tmp download opdownload") || Math.Abs((now - f.LastWriteTime).TotalMinutes) < 2; }

        /// Where each file would go. Only the loose ones: a folder somebody made stays as it is.
        public static Moved Plan(string id, bool month, DateTime now)
        {
            Moved m = new Moved(); m.What = id + (month ? "|mes" : "|tipo"); m.Folder = Where(id); m.Time = Store.Stamp(now); if (string.IsNullOrEmpty(m.Folder) || !Directory.Exists(m.Folder)) return m; HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (FileInfo f in new DirectoryInfo(m.Folder).GetFiles())
            {
                if (Leave(f, now)) continue; string to = Path.Combine(m.Folder, month ? f.LastWriteTime.ToString("yyyy-MM", CultureInfo.InvariantCulture) : Kind(f.Name)), at = Path.Combine(to, f.Name); for (int n = 2; File.Exists(at) || Directory.Exists(at) || taken.Contains(at); n++) at = Path.Combine(to, Path.GetFileNameWithoutExtension(f.Name) + " (" + n + ")" + f.Extension); taken.Add(at); m.Files.Add(new string[] { f.FullName, at });
            }
            return m;
        }
        static string Sum(Moved m) { Dictionary<string, int> n = new Dictionary<string, int>(); foreach (string[] f in m.Files) { string g = Path.GetFileName(Path.GetDirectoryName(f[1])); int c; n.TryGetValue(g, out c); n[g] = c + 1; } List<string> k = new List<string>(n.Keys); k.Sort(delegate(string a, string b) { return n[b].CompareTo(n[a]); }); List<string> l = new List<string>(); foreach (string s in k) if (l.Count < 6) l.Add(s + " " + n[s]); return string.Join(", ", l.ToArray()) + (k.Count > 6 ? " e mais " + (k.Count - 6) + " pastas" : ""); }
        static string Files(int n) { return n == 1 ? "1 arquivo" : n + " arquivos"; }

        public static List<Moved> Load() { lock (gate) { try { string f = Folder == null ? null : Path.Combine(Folder, Name); List<Moved> l = f == null || !File.Exists(f) ? null : new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Moved>>(File.ReadAllText(f)); if (l != null) { l.RemoveAll(delegate(Moved m) { return m == null || m.Files == null || m.Made == null; }); return l; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new List<Moved>(); } }
        static bool Save(List<Moved> l) { lock (gate) { while (l.Count > 20) l.RemoveAt(0); return Folder != null && Store.Write(Path.Combine(Folder, Name), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(l)); } }

        /// Moves. The list of where everything was goes to the disk before the first file does, so that even a power cut can be undone.
        public static string Do(string id, bool month, DateTime now)
        {
            Moved m = Plan(id, month, now); if (m.Files.Count == 0) return "Não há nada solto para organizar em " + Label(id) + "."; foreach (string[] f in m.Files) { string to = Path.GetDirectoryName(f[1]); if (!Directory.Exists(to) && !m.Made.Contains(to)) m.Made.Add(to); } List<Moved> all = Load(); all.Add(m); if (!Save(all)) return "Não consegui gravar a lista do desfazer, então não movi nada."; int done = 0; List<string[]> went = new List<string[]>(); foreach (string[] f in m.Files) try { Directory.CreateDirectory(Path.GetDirectoryName(f[1])); File.Move(f[0], f[1]); went.Add(f); done++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            int stayed = m.Files.Count - done; m.Files = went; Save(all); return "Organizei " + Files(done) + " em " + Label(id) + ": " + Sum(m) + "." + (stayed > 0 ? " " + (stayed == 1 ? "1 ficou onde estava, porque está em uso." : stayed + " ficaram onde estavam, porque estão em uso.") : "") + " Para voltar, diga “desfaz os arquivos”.";
        }
        /// Puts back what is still where it was left. A file changed of place since then, or whose old place is taken, is not touched.
        public static string Undo(string time)
        {
            List<Moved> all = Load(); Moved m = all.FindLast(delegate(Moved x) { return !x.Undone && (time == null || x.Time == time); }); if (m == null) return "Não há nada para desfazer."; int back = 0; foreach (string[] f in m.Files) try { if (!File.Exists(f[1]) || File.Exists(f[0])) continue; Directory.CreateDirectory(Path.GetDirectoryName(f[0])); File.Move(f[1], f[0]); back++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (string d in m.Made) try { if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } m.Undone = true; Save(all); int not = m.Files.Count - back; return (back == 1 ? "Voltei 1 arquivo" : "Voltei " + back + " arquivos") + " para onde estavam." + (not > 0 ? " " + (not == 1 ? "1 ficou, porque já tinha mudado ou o lugar antigo está ocupado." : not + " ficaram, porque já tinham mudado ou o lugar antigo está ocupado.") : "");
        }

        /// Files whose names have the words, the newest first. It gives up after a while instead of making anybody wait.
        public static List<FileInfo> Find(string words, int ms, out bool whole)
        {
            List<string> w = Talk.Words(words); w.RemoveAll(delegate(string x) { return Talk.In(x, "o a os as de do da dos das um uma meu minha arquivo arquivos pasta com que no na em"); }); List<FileInfo> l = new List<FileInfo>(); whole = true; if (w.Count == 0) return l; System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); Queue<string> go = new Queue<string>(); HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (string[] n in Names) { string d = Where(n[0]); if (!string.IsNullOrEmpty(d) && Directory.Exists(d) && seen.Add(d)) go.Enqueue(d); }
            while (go.Count > 0)
            {
                if (t.ElapsedMilliseconds > ms) { whole = false; break; } string d = go.Dequeue(); try { foreach (FileSystemInfo f in new DirectoryInfo(d).EnumerateFileSystemInfos()) { if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue; if ((f.Attributes & FileAttributes.Directory) != 0) { if (f.Name != "node_modules" && seen.Add(f.FullName)) go.Enqueue(f.FullName); continue; } string name = " " + string.Join(" ", Talk.Words(Regex.Replace(f.Name, @"[_\-.]+", " ")).ToArray()) + " "; if (w.TrueForAll(delegate(string x) { return name.Contains(x); })) l.Add((FileInfo)f); } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { }
            }
            l.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); }); return l;
        }
        static string Short(string path) { return path.StartsWith(Home + "\\", StringComparison.OrdinalIgnoreCase) ? path.Substring(Home.Length + 1) : path; }
        internal static string Size(long b) { return b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0", Talk.Br) + " GB" : b >= 1 << 20 ? (b / (double)(1 << 20)).ToString("0", Talk.Br) + " MB" : Math.Max(1, b >> 10) + " KB"; }
        public static string Found(string words)
        {
            bool whole; List<FileInfo> l = Find(words, 6000, out whole); if (l.Count == 0) return "Não achei nenhum arquivo com “" + words + "” no nome nas suas pastas" + (whole ? "." : ", mas são muitas e parei no meio. Diga mais uma palavra do nome."); string s = l.Count == 1 ? "Achei:" : "Achei " + l.Count + ", os mais novos primeiro:"; for (int i = 0; i < l.Count && i < 5; i++) s += "\n• " + Short(l[i].FullName) + ", " + Size(l[i].Length) + ", " + l[i].LastWriteTime.ToString("dd/MM/yyyy", Talk.Br); return s;
        }
        /// What takes up the room in a folder.
        public static string Heavy(string id)
        {
            string at = Where(id); if (string.IsNullOrEmpty(at) || !Directory.Exists(at)) return "Não achei a pasta " + Label(id) + "."; List<KeyValuePair<string, long>> l = new List<KeyValuePair<string, long>>(); long all = 0; bool whole = true; System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); try { foreach (FileSystemInfo f in new DirectoryInfo(at).EnumerateFileSystemInfos()) { if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue; long n = f is FileInfo ? ((FileInfo)f).Length : Weigh(f.FullName, t, ref whole); all += n; l.Add(new KeyValuePair<string, long>(f.Name, n)); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (l.Count == 0) return Label(id) + " está vazia."; l.Sort(delegate(KeyValuePair<string, long> a, KeyValuePair<string, long> b) { return b.Value.CompareTo(a.Value); }); string s = Label(id) + " ocupa " + (whole ? "" : "mais de ") + Size(all) + ". O que mais pesa:"; for (int i = 0; i < l.Count && i < 5; i++) s += "\n• " + l[i].Key + ", " + Size(l[i].Value); return s;
        }
        static long Weigh(string at, System.Diagnostics.Stopwatch t, ref bool whole) { long n = 0; Stack<string> go = new Stack<string>(); go.Push(at); while (go.Count > 0) { if (t.ElapsedMilliseconds > 8000) { whole = false; break; } try { foreach (FileSystemInfo f in new DirectoryInfo(go.Pop()).EnumerateFileSystemInfos()) { if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue; if (f is FileInfo) n += ((FileInfo)f).Length; else go.Push(f.FullName); } } catch (IOException) { } catch (UnauthorizedAccessException) { } } return n; }

        /// The text of a document of the user, for the AI to read. Only from the user's folders, and never of a kind that keeps secrets.
        public static string Read(string name, int most)
        {
            bool whole; FileInfo f = null; if (name.IndexOf('\\') >= 0 || name.IndexOf(':') >= 0) { try { string p = Path.GetFullPath(name.IndexOf(':') >= 0 ? name : Path.Combine(Home, name)); foreach (string[] n in Names) { string d = Where(n[0]); if (!string.IsNullOrEmpty(d) && p.StartsWith(d.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(p)) f = new FileInfo(p); } } catch (ArgumentException) { } catch (NotSupportedException) { } catch (PathTooLongException) { } if (f == null) return "Só leio arquivos de Downloads, Área de trabalho, Documentos, Imagens, Vídeos e Músicas."; }
            else { List<FileInfo> l = Find(name, 5000, out whole); l.RemoveAll(delegate(FileInfo x) { return !Talk.In(x.Extension.TrimStart('.').ToLowerInvariant(), Texts); }); if (l.Count == 0) return "Não achei um documento de texto com esse nome."; f = l[0]; }
            string e = f.Extension.TrimStart('.').ToLowerInvariant(); if (!Talk.In(e, Texts)) return "Ainda não leio arquivos ." + e + ". Leio txt, md, csv, docx, xlsx e srt."; if (Regex.IsMatch(Talk.Plain(f.Name), @"senha|password|recovery|seed|carteira|wallet|\bchave|secret|credencia")) return "Esse arquivo parece guardar senhas ou chaves, então não leio."; try { string s = e == "docx" ? Zip(f.FullName, "word/document.xml", "</w:p>") : e == "xlsx" ? Zip(f.FullName, "xl/sharedStrings.xml", "</si>") : Plain(f.FullName, most * 4); s = Regex.Replace(s, @"[ \t]+", " ").Trim(); return f.Name + "\n" + (s.Length > most ? s.Substring(0, most) + "\n(continua: o arquivo é maior do que eu leio de uma vez)" : s == "" ? "(sem texto)" : s); } catch (IOException) { return "O arquivo está em uso por outro programa."; } catch (UnauthorizedAccessException) { return "O Windows não deixou abrir esse arquivo."; } catch (InvalidDataException) { return "O arquivo está danificado."; }
        }
        const string Texts = "txt md csv docx xlsx srt log";
        static string Plain(string file, int most) { using (StreamReader r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), Encoding.UTF8, true)) { char[] c = new char[most]; int n = r.ReadBlock(c, 0, most); return new string(c, 0, n); } }
        static string Zip(string file, string inside, string end) { using (ZipArchive z = ZipFile.OpenRead(file)) { ZipArchiveEntry x = z.GetEntry(inside); if (x == null) return ""; using (StreamReader r = new StreamReader(x.Open(), Encoding.UTF8)) { char[] c = new char[2 << 20]; int n = r.ReadBlock(c, 0, c.Length); return System.Net.WebUtility.HtmlDecode(Regex.Replace(new string(c, 0, n).Replace(end, "\n"), "<[^>]+>", "")); } } }

        /// The requests about files. What moves something is only told; it waits for the user to say yes.
        public static Reply Answer(string text, string all, Diary d, Around a)
        {
            if (Regex.IsMatch(all, "^ (?:desfaz|desfaca|desfazer|volta|volte) (?:a organizacao|os arquivos|a arrumacao|a bagunca)(?: .*)?$")) return Slowly("Voltando os arquivos…", delegate { return Undo(null); });
            if (Regex.IsMatch(all, "^ (?:pode organizar|pode arrumar|organiza sim|sim organiza|sim pode organizar) $")) { string p = d.Plan; d.Plan = null; d.Dirty = true; string[] x = (p ?? "").Split('|'); if (x.Length != 3 || Math.Abs((a.Now - Store.Time(x[2])).TotalMinutes) > 15) return new Reply("Organizar qual pasta? Diga, por exemplo: organiza os downloads."); return Slowly("Organizando…", delegate { return Do(x[0], x[1] == "mes", a.Now); }); }
            string id = Which(all); if (id != null && Regex.IsMatch(all, "^ (?:por favor )?(?:organiza|organize|organizar|arruma|arrume|arrumar|separa|separe) ") && !Regex.IsMatch(all, " (?:e depois|e abre|e manda) "))
            {
                bool month = Regex.IsMatch(all, " por (?:mes|data|datas|meses) "); Moved m; try { m = Plan(id, month, a.Now); } catch (IOException) { return new Reply("Não consegui abrir a pasta " + Label(id) + "."); } catch (UnauthorizedAccessException) { return new Reply("O Windows não deixou abrir a pasta " + Label(id) + "."); } if (m.Files.Count == 0) return new Reply("Não há nada solto para organizar em " + Label(id) + "."); d.Plan = id + "|" + (month ? "mes" : "tipo") + "|" + Store.Stamp(a.Now); d.Dirty = true;
                return new Reply("Em " + Label(id) + " há " + Files(m.Files.Count) + (m.Files.Count == 1 ? " solto" : " soltos") + ". Eu separaria assim: " + Sum(m) + ". Nada é apagado e dá para voltar atrás. Para fazer, diga “pode organizar”.");
            }
            if (id != null && Regex.IsMatch(all, "^ (?:o que (?:ta|esta|mais)? ?(?:ocupa|ocupando|pesa|pesando)|quanto (?:ocupa|pesa)|qual o tamanho) ")) return Slowly("Somando os tamanhos…", delegate { return Heavy(id); });
            string s = Brain.After(text, "(?:acha|ache|procura|procure|busca|busque|encontra|encontre|onde (?:ta|esta|fica|foi parar)|cade)(?: pra mim| para mim)? (?:o |a |os |as |um |uma |meu |minha )?(?:arquivo|arquivos|documento|planilha|pdf)(?: chamado| de nome| com nome| do| da| de)?"); return string.IsNullOrEmpty(s) ? null : Slowly("Procurando nas suas pastas…", delegate { return Found(s); });
        }
        static Reply Slowly(string wait, Func<string> work) { Reply r = new Reply(wait); r.Mood = Mood.Thinking; r.Later = work; return r; }
    }
}
