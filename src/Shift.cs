using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// Moves, copies, renames and sends to the Recycle Bin the files the user names, without clicking around in Explorer. It only works in the user's own folders, writes over nothing, and what was moved, copied or renamed goes back with one word, so it is done at once. The Recycle Bin waits for the yes.
    static class Shift
    {
        internal const string Id = "arquivos-mexer"; internal const int Most = 200;
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Op { public IntPtr Owner; public uint What; public string From, To; public ushort How; [MarshalAs(UnmanagedType.Bool)] public bool Stopped; public IntPtr Names; public string Title; }
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref Op o);
        /// To the Recycle Bin. If a file does not fit there, Windows itself asks before erasing it for good. Replaced by the tests.
        internal static Func<string, bool> Bin = delegate(string f) { Op o = new Op { What = 3, From = f + "\0\0", How = 0x40 | 0x10 | 0x400 | 0x4000 }; return SHFileOperation(ref o) == 0 && !o.Stopped && !File.Exists(f); };
        static readonly string[] Roots = { "downloads", "desktop", "documents", "pictures", "videos", "music" };
        /// Is it inside one of the user's folders, with nothing on the way that leads somewhere else?
        internal static bool Inside(string path)
        {
            try { path = Path.GetFullPath(path); foreach (string r in Roots) { string d = Drawer.Where(r); if (string.IsNullOrEmpty(d)) continue; d = Path.GetFullPath(d).TrimEnd('\\'); if (!path.Equals(d, StringComparison.OrdinalIgnoreCase) && !path.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase)) continue; for (string p = path; p != null && p.Length > d.Length; p = Path.GetDirectoryName(p)) if ((File.Exists(p) || Directory.Exists(p)) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return false; return true; } return false; }
            catch (ArgumentException) { return false; } catch (NotSupportedException) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        /// One name that is free: "nota.txt", "nota (2).txt".
        internal static string Free(string path) { if (!File.Exists(path) && !Directory.Exists(path)) return path; for (int i = 2; ; i++) { string p = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + " (" + i + ")" + Path.GetExtension(path)); if (!File.Exists(p) && !Directory.Exists(p)) return p; } }
        static string Bad(string file) { return !Inside(file) ? Lang.T("Só mexo em arquivos de Downloads, Área de trabalho, Documentos, Imagens, Vídeos e Músicas.") : !File.Exists(file) ? Lang.T("Não achei o arquivo ") + Path.GetFileName(file) + "." : (File.GetAttributes(file) & (FileAttributes.Hidden | FileAttributes.System)) != 0 ? Lang.T("Esse arquivo é do Windows ou está escondido. Eu não mexo.") : null; }
        /// "Downloads", "Documentos\Notas", or a whole path.
        internal static string Place(string to)
        {
            to = (to ?? "").Trim().Trim('"').Replace('/', '\\').TrimEnd('\\'); if (to == "") return null; try { if (Path.IsPathRooted(to)) return Inside(to) ? Path.GetFullPath(to) : null; int cut = to.IndexOf('\\'); string id = Drawer.Which(" " + string.Join(" ", Talk.Words(cut < 0 ? to : to.Substring(0, cut)).ToArray()) + " "); if (id == null) return null; string p = cut < 0 ? Drawer.Where(id) : Path.Combine(Drawer.Where(id), to.Substring(cut + 1)); return Inside(p) ? Path.GetFullPath(p) : null; } catch (ArgumentException) { return null; } catch (NotSupportedException) { return null; } catch (PathTooLongException) { return null; }
        }
        /// The person asked for files to be put somewhere or called something else. What only the AI thought of is asked first.
        internal static bool Meant(string said) { return Regex.IsMatch(Talk.Plain(said ?? ""), @"\b(?:mov(?:e|a|er|imenta\w*)|mud(?:a|e|ar)|renome\w*|copi(?:a|e|ar)|duplic\w*|organiz\w*|arrum\w*|separ(?:a|e|ar)|guard(?:a|e|ar)|coloc(?:a|ar)|coloque|bot(?:a|e|ar)|poe|ponha|pass(?:a|e|ar)|jog(?:a|ue|ar)|lev(?:a|e|ar)|junt(?:a|e|ar)|troc(?:a|ar)|troque|cham(?:e|ar)|tir(?:a|e|ar)|move|rename|copy|put|sort|tidy|organi[sz]e)\b"); }
        /// The one file that is meant, by its name or its path. null when it was found, otherwise the reason.
        internal static string One(string name, out string f)
        {
            f = null; string n = (name ?? "").Trim().Trim('"').Replace('/', '\\'); if (n == "") return "Falta dizer o arquivo."; if (n.IndexOf('\\') >= 0) { try { bool home_ = n.StartsWith("~\\"); string told = Path.IsPathRooted(n) ? null : Path.GetFullPath(Path.Combine(Drawer.Home, home_ ? n.Substring(2) : n)); f = told == null ? Path.GetFullPath(n) : home_ || Inside(told) && File.Exists(told) ? told : null; /* as it is told when files are looked for, or by what people call the folder */ } catch (ArgumentException) { } catch (NotSupportedException) { } catch (PathTooLongException) { } if (f == null) { int cut = n.LastIndexOf('\\'); string home = Place(n.Substring(0, cut)); f = home == null ? null : Path.Combine(home, n.Substring(cut + 1)); } if (f == null) return Lang.T("Só mexo em arquivos de Downloads, Área de trabalho, Documentos, Imagens, Vídeos e Músicas."); return Bad(f); }
            bool whole; List<FileInfo> l = Drawer.Find(n, 5000, out whole), same = l.FindAll(delegate(FileInfo x) { return string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase); }); if (same.Count > 0) l = same; if (l.Count == 0) return Lang.T("Não achei o arquivo ") + n + "."; if (l.Count > 1) { List<string> all = new List<string>(); foreach (FileInfo x in l) if (all.Count < 6) all.Add(x.FullName); return "Há " + l.Count + " arquivos com esse nome. Pergunte à pessoa qual deles, ou mande o caminho inteiro: " + string.Join(" | ", all.ToArray()); } f = l[0].FullName; return Bad(f);
        }
        /// Reads the request of the AI. The order that waits for the yes, with the question; or only the reason why not.
        internal static Wish Order(string what, string names, string to, DateTime now, out string say)
        {
            string op = Talk.Plain(what ?? "").Trim(); op = op.StartsWith("mov") ? "mover" : op.StartsWith("cop") ? "copiar" : op.StartsWith("ren") ? "renomear" : op.StartsWith("lix") || op.StartsWith("apag") ? "lixeira" : null; if (op == null) { say = "Use mover, copiar, renomear ou lixeira."; return null; }
            List<string> files = new List<string>(); foreach (string one in (names ?? "").Split('|', '\n'))
            {
                string n = one.Trim().Trim('"'); if (n == "") continue; string f, bad = One(n, out f); if (bad != null) { say = bad; return null; } if (!files.Contains(f)) files.Add(f);
            }
            if (files.Count == 0) { say = "Falta dizer quais arquivos."; return null; } if (files.Count > Most) { say = "São arquivos demais de uma vez. Até " + Most + "."; return null; } string goal = "";
            if (op == "renomear") { goal = (to ?? "").Trim().Trim('"'); if (files.Count > 1) { say = "Renomeie um de cada vez."; return null; } if (goal == "" || goal.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || goal.EndsWith(".")) { say = Lang.T("Esse nome não serve para um arquivo."); return null; } string end = Path.GetExtension(files[0]); if (!goal.EndsWith(end, StringComparison.OrdinalIgnoreCase)) goal += end; /* the kind of the file stays the same */ string at = Path.Combine(Path.GetDirectoryName(files[0]), goal); if (File.Exists(at) && (at == files[0] || !string.Equals(at, files[0], StringComparison.OrdinalIgnoreCase)) /* from "nota" to "Nota" is a name of its own */) { say = Lang.T("Já existe um arquivo com esse nome."); return null; } }
            else if (op != "lixeira") { goal = Place(to); if (goal == null) { say = "Falta o destino: Downloads, Área de trabalho, Documentos, Imagens, Vídeos ou Músicas, com subpasta se quiser."; return null; } }
            Wish w = new Wish { Plug = Id, Tool = op, Data = Ai.Js().Serialize(Ai.Map("arquivos", files.ToArray(), "destino", goal)), Time = Store.Stamp(now) }; say = w.Ask = Tell(op, files, goal); return w;
        }
        static string Tell(string op, List<string> files, string goal)
        {
            string l = ""; for (int i = 0; i < files.Count && i < 12; i++) l += "\n• " + files[i]; if (files.Count > 12) l += Lang.T("\n… e mais ") + (files.Count - 12); return (op == "mover" ? Lang.T("Posso mover para ") + goal + "?" : op == "copiar" ? Lang.T("Posso copiar para ") + goal + "?" : op == "renomear" ? Lang.T("Posso mudar o nome para ") + goal + "?" : Lang.T("Posso mandar para a Lixeira?")) + l + Lang.T("\nPara fazer, diga “pode fazer”.");
        }
        /// After the yes. Everything is checked again, since minutes may have gone by.
        internal static Reply Go(Wish w, Diary d) { Reply r = new Reply(Lang.T("Mexendo nos arquivos…")); r.Later = delegate { return Do(w, DateTime.Now); }; return r; }
        internal static string Do(Wish w, DateTime now) { return Drawer.Alone(delegate { return Do_(w, now); }); }
        static string Do_(Wish w, DateTime now)
        {
            if (w.Tool == Cells.Op) return Cells.Do(w, now); object o = null; try { o = Ai.Js().DeserializeObject(w.Data); } catch (ArgumentException) { } string goal = Ai.Get(o, "destino") as string ?? "", op = w.Tool; List<string> files = new List<string>(); foreach (object x in Ai.List(Ai.Get(o, "arquivos"))) if (x is string) files.Add((string)x); if (files.Count == 0) return Lang.T("Não deu certo."); if ((op == "mover" || op == "copiar") && !Inside(goal)) return Lang.T("Só mexo em arquivos de Downloads, Área de trabalho, Documentos, Imagens, Vídeos e Músicas.");
            bool back = op == "mover" || op == "renomear" || op == "copiar"; Moved m = new Moved { Time = Store.Stamp(now), What = op, Folder = "" }; List<string[]> plan = new List<string[]>(); HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (string f in files) { if (Bad(f) != null) continue; string to = op == "lixeira" ? "" : op == "renomear" ? Path.Combine(Path.GetDirectoryName(f), goal) : Path.Combine(goal, Path.GetFileName(f)); if (op == "mover" && string.Equals(to, f, StringComparison.OrdinalIgnoreCase)) continue; if (op == "mover" || op == "copiar") { to = Free(to); for (int i = 2; !taken.Add(to); i++) to = Free(Path.Combine(goal, Path.GetFileNameWithoutExtension(f) + " (" + i + ")" + Path.GetExtension(f))); } plan.Add(new string[] { f, to }); }
            List<Moved> all = null; if (back) { m.Files = plan; if (!Directory.Exists(goal) && op != "renomear") m.Made.Add(goal); all = Drawer.Load(); all.Add(m); if (!Drawer.Save(all)) return Lang.T("Não consegui gravar a lista do desfazer, então não mexi em nada."); } List<string[]> went = new List<string[]>();
            foreach (string[] f in plan) try { if (op == "lixeira") { if (Bin(f[0])) went.Add(f); continue; } Directory.CreateDirectory(Path.GetDirectoryName(f[1])); if (op == "copiar") File.Copy(f[0], f[1], false); else File.Move(f[0], f[1]); went.Add(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (back) { m.Files = went; if (went.Count == 0) all.Remove(m); Drawer.Save(all); } int not = files.Count - went.Count; if (went.Count == 0) return Lang.T("Não mexi em nenhum: estão em uso, mudaram de lugar ou o Windows não deixou."); string n = Drawer.Files(went.Count);
            return (op == "mover" ? Lang.T("Movi ") + n + Lang.T(" para ") + goal : op == "copiar" ? Lang.T("Copiei ") + n + Lang.T(" para ") + goal : op == "renomear" ? Lang.T("O arquivo agora se chama ") + Path.GetFileName(went[0][1]) : Lang.T("Mandei ") + n + Lang.T(" para a Lixeira")) + "." + (not > 0 ? " " + Drawer.Files(not) + Lang.T(" ficaram de fora: em uso ou já não estavam lá.") : "") + (back ? Lang.T(" Para voltar, diga “desfaz os arquivos”.") : op == "lixeira" ? Lang.T(" Dá para restaurar por lá.") : "");
        }
    }
}
