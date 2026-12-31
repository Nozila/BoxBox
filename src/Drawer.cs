using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace BoxBox
{
    /// What was moved in one go, so that it can be put back.
    public sealed class Moved { public string Time { get; set; } public string What { get; set; } public string Folder { get; set; } public List<string[]> Files { get; set; } public List<string> Made { get; set; } public bool Undone { get; set; } public Moved() { Files = new List<string[]>(); Made = new List<string>(); } }

    /// Puts the folders of the user in order and finds things in them. Nothing is ever erased or written over, it only works
    /// in the user's own folders, and everything goes back with one word, even after the program closed: that is why it does not ask first.
    public static class Drawer
    {
        public const string Name = "arquivos.json"; public static string Folder; static readonly object gate = new object(); internal static readonly object Turn = new object(); // Turn: one move at a time, or the list of one would be written over the list of the other
        /// Replaced by the tests: the folder of the user.
        internal static string Fake;
        internal static string Home { get { return Fake ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        static string Known(Environment.SpecialFolder f, string name) { return Fake != null ? Path.Combine(Fake, name) : Environment.GetFolderPath(f); }
        internal static string Downloads { get { if (Fake == null) try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders")) { string s = k == null ? null : k.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string; if (!string.IsNullOrEmpty(s)) return Environment.ExpandEnvironmentVariables(s); } } catch (System.Security.SecurityException) { } return Path.Combine(Home, "Downloads"); } }
        /// The folders it may work in, by the names people call them.
        static readonly string[][] Names = { new string[] { "downloads", "Downloads", "download downloads transferencias baixados" }, new string[] { "desktop", Lang.T("Área de trabalho"), "desktop area" }, new string[] { "documents", Lang.T("Documentos"), "documentos documento" }, new string[] { "pictures", Lang.T("Imagens"), "imagens fotos" }, new string[] { "videos", Lang.T("Vídeos"), "videos" }, new string[] { "music", Lang.T("Músicas"), "musicas musica" } };
        public static string Where(string id) { switch (id) { case "downloads": return Downloads; case "desktop": return Known(Environment.SpecialFolder.DesktopDirectory, "Desktop"); case "documents": return Known(Environment.SpecialFolder.MyDocuments, "Documents"); case "pictures": return Known(Environment.SpecialFolder.MyPictures, "Pictures"); case "videos": return Known(Environment.SpecialFolder.MyVideos, "Videos"); case "music": return Known(Environment.SpecialFolder.MyMusic, "Music"); } return null; }
        static string Label(string id) { return Array.Find(Names, delegate(string[] n) { return n[0] == id; })[1]; }
        internal static string Which(string all) { foreach (string[] n in Names) foreach (string w in n[2].Split(' ')) if (all.Contains(" " + w + " ")) return n[0]; return null; }

        static readonly string[][] Kinds = { new string[] { Lang.T("Imagens"), "jpg jpeg png gif webp bmp heic svg tif tiff ico raw psd" }, new string[] { Lang.T("Vídeos"), "mp4 mkv mov avi webm wmv m4v" }, new string[] { Lang.T("Músicas"), "mp3 wav flac ogg m4a aac wma opus" }, new string[] { Lang.T("Documentos"), "pdf doc docx odt txt md rtf ppt pptx odp epub" }, new string[] { Lang.T("Planilhas"), "xls xlsx ods csv" }, new string[] { Lang.T("Compactados"), "zip rar 7z tar gz iso" }, new string[] { Lang.T("Instaladores"), "exe msi msix appx" } };
        internal static string Kind(string file) { string e = Path.GetExtension(file).TrimStart('.').ToLowerInvariant(); foreach (string[] k in Kinds) if (Talk.In(e, k[1])) return k[0]; return Lang.T("Outros"); }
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
        static string Sum(Moved m) { Dictionary<string, int> n = new Dictionary<string, int>(); foreach (string[] f in m.Files) { string g = Path.GetFileName(Path.GetDirectoryName(f[1])); int c; n.TryGetValue(g, out c); n[g] = c + 1; } List<string> k = new List<string>(n.Keys); k.Sort(delegate(string a, string b) { return n[b].CompareTo(n[a]); }); List<string> l = new List<string>(); foreach (string s in k) if (l.Count < 6) l.Add(s + " " + n[s]); return string.Join(", ", l.ToArray()) + (k.Count > 6 ? Lang.T(" e mais ") + (k.Count - 6) + Lang.T(" pastas") : ""); }
        internal static string Files(int n) { return n == 1 ? Lang.T("1 arquivo") : n + Lang.T(" arquivos"); }

        public static List<Moved> Load() { lock (gate) { try { string f = Folder == null ? null : Path.Combine(Folder, Name); List<Moved> l = f == null || !File.Exists(f) ? null : new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Moved>>(Store.Text(f)); if (l != null) { l.RemoveAll(delegate(Moved m) { return m == null || m.Files == null || m.Made == null; }); return l; } } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new List<Moved>(); } }
        internal static bool Save(List<Moved> l) { lock (gate) { while (l.Count > 20) l.RemoveAt(0); return Folder != null && Store.Write(Path.Combine(Folder, Name), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(l)); } }

        /// Moves. The list of where everything was goes to the disk before the first file does, so that even a power cut can be undone.
        public static string Do(string id, bool month, DateTime now) { return Alone(delegate { return Do_(id, month, now); }); }
        internal static int Patience = 60000;
        /// One move at a time in the whole house, from the first look at the list to the last writing of it: the window, the agent and the phone are different programs. It may take long, with big files going to another disk, so it is not the short turn of the other lists; and who does not get it does nothing, instead of writing over the way back of the other one.
        internal static string Alone(Func<string> what)
        {
            lock (Turn) using (System.Threading.Mutex m = new System.Threading.Mutex(false, "BoxBox.Arquivos")) { bool mine = false; try { try { mine = m.WaitOne(Patience); } catch (System.Threading.AbandonedMutexException) { mine = true; } return mine ? what() : Lang.T("Outra parte do Box Box está mexendo em arquivos agora. Não mexi em nada; tente de novo quando ela terminar."); } finally { if (mine) m.ReleaseMutex(); } }
        }
        static string Do_(string id, bool month, DateTime now)
        {
            Moved m = Plan(id, month, now); if (m.Files.Count == 0) return Lang.T("Não há nada solto para organizar em ") + Label(id) + "."; foreach (string[] f in m.Files) { string to = Path.GetDirectoryName(f[1]); if (!Directory.Exists(to) && !m.Made.Contains(to)) m.Made.Add(to); } List<Moved> all = Load(); all.Add(m); if (!Save(all)) return Lang.T("Não consegui gravar a lista do desfazer, então não movi nada."); int done = 0; List<string[]> went = new List<string[]>(); foreach (string[] f in m.Files) try { Directory.CreateDirectory(Path.GetDirectoryName(f[1])); File.Move(f[0], f[1]); went.Add(f); done++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            int stayed = m.Files.Count - done; m.Files = went; Save(all); return Lang.T("Organizei ") + Files(done) + Lang.T(" em ") + Label(id) + ": " + Sum(m) + "." + (stayed > 0 ? " " + (stayed == 1 ? Lang.T("1 ficou onde estava, porque está em uso.") : stayed + Lang.T(" ficaram onde estavam, porque estão em uso.")) : "") + Lang.T(" Para voltar, diga “desfaz os arquivos”.");
        }
        /// The same file, not touched since it was copied. While the first one is there, the copy may go.
        static bool Twin(string one, string copy) { FileInfo a = new FileInfo(one), b = new FileInfo(copy); return a.Exists && b.Exists && a.Length == b.Length && Math.Abs((a.LastWriteTimeUtc - b.LastWriteTimeUtc).TotalSeconds) < 3; }
        /// What was done, for the list: "3 arquivos para Contas", "nota.pdf virou conta.pdf".
        internal static string Told(Moved m)
        {
            if (m.What == Cells.Op) return Lang.T("Escrevi na planilha ") + Path.GetFileName(m.Files[0][0]); if (m.What == "renomear") return Path.GetFileName(m.Files[0][0]) + Lang.T(" virou ") + Path.GetFileName(m.Files[0][1]); if (m.What == "mover" || m.What == "copiar") return Files(m.Files.Count) + (m.What == "copiar" ? m.Files.Count == 1 ? Lang.T(" copiado para ") : Lang.T(" copiados para ") : Lang.T(" para ")) + Path.GetFileName(Path.GetDirectoryName(m.Files[0][1])); return (m.Files.Count == 1 ? Lang.T("1 arquivo de ") : m.Files.Count + Lang.T(" arquivos de ")) + Path.GetFileName((m.Folder ?? "").TrimEnd('\\'));
        }
        /// Puts back what is still where it was left. A file changed of place since then, or whose old place is taken, is not touched. One in use can be asked for again.
        public static string Undo(string time) { return Alone(delegate { return Undo_(time); }); }
        static string Undo_(string time)
        {
            List<Moved> all = Load(); Moved m = all.FindLast(delegate(Moved x) { return !x.Undone && (time == null || x.Time == time); }); if (m == null) return Lang.T("Não há nada para desfazer."); if (m.What == Cells.Op) { bool done; string said = Cells.Undo(m, out done); m.Undone = done; Save(all); return said; } int back = 0; List<string[]> busy = new List<string[]>(); bool copy = m.What == "copiar"; for (int i = m.Files.Count - 1; i >= 0; i--) { string[] f = m.Files[i]; try { if (copy) { if (Twin(f[0], f[1])) if (Shift.Bin(f[1])) back++; else busy.Insert(0, f); continue; } if (!File.Exists(f[1]) || File.Exists(f[0]) && !string.Equals(f[0], f[1], StringComparison.OrdinalIgnoreCase)) continue; /* "nota" and "Nota" are the same file */ Directory.CreateDirectory(Path.GetDirectoryName(f[0])); File.Move(f[1], f[0]); back++; } catch (IOException) { busy.Insert(0, f); } catch (UnauthorizedAccessException) { busy.Insert(0, f); } }
            foreach (string d in m.Made) for (int i = 0; i < 6 && Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0; i++) try { if (i > 0) System.Threading.Thread.Sleep(50); Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } /* the antivirus or the search of Windows may still be looking at it */ int not = m.Files.Count - back; m.Undone = busy.Count == 0; if (!m.Undone) m.Files = busy; if (!Save(all) && back > 0) return Lang.T("Voltei os arquivos, mas não consegui gravar isso no disco."); if (busy.Count > 0) return (back > 0 ? (back == 1 ? Lang.T("Voltei 1 arquivo") : Lang.T("Voltei ") + back + Lang.T(" arquivos")) + ". " : "") + Files(busy.Count) + (busy.Count == 1 ? Lang.T(" está em uso ou o Windows não deixou mexer. Feche e diga de novo “desfaz os arquivos”.") : Lang.T(" estão em uso ou o Windows não deixou mexer. Feche e diga de novo “desfaz os arquivos”.")); if (copy) return (back == 0 ? Lang.T("Não tirei nenhuma cópia") : (back == 1 ? Lang.T("Mandei 1 cópia") : Lang.T("Mandei ") + back + Lang.T(" cópias")) + Lang.T(" para a Lixeira")) + (not > 0 ? Lang.T(". Deixei as que já mudaram ou ficaram sem o original.") : "."); return (back == 1 ? Lang.T("Voltei 1 arquivo") : Lang.T("Voltei ") + back + Lang.T(" arquivos")) + Lang.T(" para onde estavam.") + (not > 0 ? " " + (not == 1 ? Lang.T("1 ficou, porque já tinha mudado ou o lugar antigo está ocupado.") : not + Lang.T(" ficaram, porque já tinham mudado ou o lugar antigo está ocupado.")) : "");
        }

        /// Files whose names have the words, the newest first. It gives up after a while instead of making anybody wait.
        internal static bool Secret(string name) { return Regex.IsMatch(Talk.Plain(name), @"senha|password|recovery|seed|carteira|wallet|\bchave|secret|credencia"); }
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
        internal static string Size(long b) { return b >= 1L << 30 ? (b / (double)(1L << 30)).ToString(b >= 100L << 30 ? "0" : "0.0", Talk.Br) + " GB" : b >= 1 << 20 ? (b / (double)(1 << 20)).ToString("0", Talk.Br) + " MB" : Math.Max(1, b >> 10) + " KB"; }
        public static string Found(string words)
        {
            bool whole; List<FileInfo> l = Find(words, 6000, out whole); if (l.Count == 0) return Lang.T("Não achei nenhum arquivo com “") + words + Lang.T("” no nome nas suas pastas") + (whole ? "." : Lang.T(", mas são muitas e parei no meio. Diga mais uma palavra do nome.")); string s = l.Count == 1 ? Lang.T("Achei:") : Lang.T("Achei ") + l.Count + Lang.T(", os mais novos primeiro:"); for (int i = 0; i < l.Count && i < 5; i++) s += "\n• " + Short(l[i].FullName) + ", " + Size(l[i].Length) + ", " + l[i].LastWriteTime.ToString(Lang.F("dd/MM/yyyy"), Lang.Culture); return s;
        }
        /// What takes up the room in a folder.
        public static string Heavy(string id)
        {
            string at = Where(id); if (string.IsNullOrEmpty(at) || !Directory.Exists(at)) return Lang.T("Não achei a pasta ") + Label(id) + "."; List<KeyValuePair<string, long>> l = new List<KeyValuePair<string, long>>(); long all = 0; bool whole = true; System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew(); try { foreach (FileSystemInfo f in new DirectoryInfo(at).EnumerateFileSystemInfos()) { if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue; long n = f is FileInfo ? ((FileInfo)f).Length : Weigh(f.FullName, t, ref whole); all += n; l.Add(new KeyValuePair<string, long>(f.Name, n)); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (l.Count == 0) return Label(id) + Lang.T(" está vazia."); l.Sort(delegate(KeyValuePair<string, long> a, KeyValuePair<string, long> b) { return b.Value.CompareTo(a.Value); }); string s = Label(id) + Lang.T(" ocupa ") + (whole ? "" : Lang.T("mais de ")) + Size(all) + Lang.T(". O que mais pesa:"); for (int i = 0; i < l.Count && i < 5; i++) s += "\n• " + l[i].Key + ", " + Size(l[i].Value); return s;
        }
        static long Weigh(string at, System.Diagnostics.Stopwatch t, ref bool whole) { long n = 0; Stack<string> go = new Stack<string>(); go.Push(at); while (go.Count > 0) { if (t.ElapsedMilliseconds > 8000) { whole = false; break; } try { foreach (FileSystemInfo f in new DirectoryInfo(go.Pop()).EnumerateFileSystemInfos()) { if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue; if (f is FileInfo) n += ((FileInfo)f).Length; else go.Push(f.FullName); } } catch (IOException) { } catch (UnauthorizedAccessException) { } } return n; }

        /// The text of a document of the user, for the AI to read. Only from the user's folders, and never of a kind that keeps secrets.
        public static string Read(string name, int most)
        {
            { string at; if (name.IndexOfAny(new char[] { '/', '\\' }) >= 0 && Shift.One(name, out at) == null) name = at; } /* "Downloads/nota.txt", as it is told when files are looked for */ bool whole; FileInfo f = null; if (name.IndexOf('\\') >= 0 || name.IndexOf(':') >= 0) { try { string p = Path.GetFullPath(name.IndexOf(':') >= 0 ? name : Path.Combine(Home, name)); foreach (string[] n in Names) { string d = Where(n[0]); if (!string.IsNullOrEmpty(d) && p.StartsWith(d.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(p)) f = new FileInfo(p); } } catch (ArgumentException) { } catch (NotSupportedException) { } catch (PathTooLongException) { } if (f == null) return Lang.T("Só leio arquivos de Downloads, Área de trabalho, Documentos, Imagens, Vídeos e Músicas."); }
            else { List<FileInfo> l = Find(name, 5000, out whole); l.RemoveAll(delegate(FileInfo x) { return !Talk.In(x.Extension.TrimStart('.').ToLowerInvariant(), Texts); }); if (l.Count == 0) return Lang.T("Não achei um documento de texto com esse nome."); f = l[0]; }
            string e = f.Extension.TrimStart('.').ToLowerInvariant(); if (!Talk.In(e, Texts)) return Lang.T("Ainda não leio arquivos .") + e + ". " + Papers.No; if (Secret(f.Name)) return Lang.T("Esse arquivo parece guardar senhas ou chaves, então não leio."); try { string s = Papers.Read(f.FullName, most); return f.Name + "\n" + (s == "" ? Lang.T("(sem texto)") : s); } catch (IOException) { return Lang.T("O arquivo está em uso por outro programa."); } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou abrir esse arquivo."); } catch (InvalidDataException) { return Lang.T("O arquivo está danificado."); } catch (System.Xml.XmlException) { return Lang.T("O arquivo está danificado."); }
        }
        const string Texts = Papers.Texts + " " + Papers.Pictures + " " + Film.Kinds;

        /// The requests about files. What puts a folder in order is done at once, because it can be undone.
        public static Reply Answer(string text, string all, Diary d, Around a)
        {
            if (Regex.IsMatch(all, "^ (?:desfaz|desfaca|desfazer|volta|volte) (?:a organizacao|os arquivos|a arrumacao|a bagunca)(?: .*)?$|^ (?:undo|put back|restore) (?:the |those |my )?(?:files|organization|tidying)(?: .*)?$")) return Slowly(Lang.T("Voltando os arquivos…"), delegate { return Undo(null); }); if (Regex.IsMatch(all, "^ (?:desfaz|desfaca|desfazer|volta|volte|(?:coloca|coloque|poe|bota) de volta)(?: isso| isto| tudo)? $|^ (?:undo|put it back)(?: it| that| this| everything)? $")) { Line last = Plugs.Latest(d); if (last != null && last.Text != null && last.Text.Contains(Lang.T("“desfaz os arquivos”")) && Math.Abs((a.Now - Store.Time(last.Time)).TotalMinutes) < 60) return Slowly(Lang.T("Voltando os arquivos…"), delegate { return Undo(null); }); } /* only right after files were moved: the word belongs to other things too */
            if (Regex.IsMatch(all, "^ (?:pode organizar|pode arrumar|organiza sim|sim organiza|sim pode organizar|you can organi[sz]e(?: it| them)?|yes organi[sz]e(?: it| them)?|go ahead and organi[sz]e(?: it| them)?) $")) { string p = d.Plan; d.Plan = null; d.Dirty = true; string[] x = (p ?? "").Split('|'); if (x.Length != 3 || Math.Abs((a.Now - Store.Time(x[2])).TotalMinutes) > 15) return new Reply(Lang.T("Organizar qual pasta? Diga, por exemplo: organiza os downloads.")); return Slowly(Lang.T("Organizando…"), delegate { return Do(x[0], x[1] == "mes", a.Now); }); }
            string id = Which(all); bool look = id != null && Regex.IsMatch(all, "^ (?:como (?:voce |vc |ce )?(?:organizaria|arrumaria|separaria)|(?:me )?mostra como (?:voce )?(?:ficaria|organizaria|arrumaria)|como ficaria) "); if (look || id != null && Regex.IsMatch(all, "^ (?:por favor )?(?:organiza|organize|organizar|arruma|arrume|arrumar|separa|separe) ") && !Regex.IsMatch(all, " (?:e depois|e abre|e manda) "))
            {
                bool month = Regex.IsMatch(all, " por (?:mes|data|datas|meses) "); Moved m; try { m = Plan(id, month, a.Now); } catch (IOException) { return new Reply(Lang.T("Não consegui abrir a pasta ") + Label(id) + "."); } catch (UnauthorizedAccessException) { return new Reply(Lang.T("O Windows não deixou abrir a pasta ") + Label(id) + "."); } if (m.Files.Count == 0) return new Reply(Lang.T("Não há nada solto para organizar em ") + Label(id) + "."); if (!look) { d.Plan = null; return Slowly(Lang.T("Organizando…"), delegate { return Do(id, month, a.Now); }); } d.Plan = id + "|" + (month ? "mes" : "tipo") + "|" + Store.Stamp(a.Now); d.Dirty = true;
                return new Reply(Lang.T("Em ") + Label(id) + Lang.T(" há ") + Files(m.Files.Count) + (m.Files.Count == 1 ? Lang.T(" solto") : Lang.T(" soltos")) + Lang.T(". Eu separaria assim: ") + Sum(m) + Lang.T(". Nada é apagado e dá para voltar atrás. Para fazer, diga “pode organizar”."));
            }
            if (id != null && Regex.IsMatch(all, "^ (?:o que (?:ta|esta|mais)? ?(?:ocupa|ocupando|pesa|pesando)|quanto (?:ocupa|pesa)|qual o tamanho) ")) return Slowly(Lang.T("Somando os tamanhos…"), delegate { return Heavy(id); });
            string s = Brain.After(text, "(?:acha|ache|procura|procure|busca|busque|encontra|encontre|onde (?:ta|esta|fica|foi parar)|cade)(?: pra mim| para mim)? (?:o |a |os |as |um |uma |meu |minha )?(?:arquivo|arquivos|documento|planilha|pdf)(?: chamado| de nome| com nome| do| da| de)?"); return string.IsNullOrEmpty(s) ? null : Slowly(Lang.T("Procurando nas suas pastas…"), delegate { return Found(s); });
        }
        static Reply Slowly(string wait, Func<string> work) { Reply r = new Reply(wait); r.Mood = Mood.Thinking; r.Later = work; return r; }
    }
}
