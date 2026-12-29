using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BoxBox
{
    /// Files between a phone, or another computer, and this one. Only one folder exists for who is on the other side, only while it was allowed here, and nothing that arrives is ever opened.
    sealed class Satchel : IDisposable
    {
        internal const int Prompt = 30000, Quiet = 60000, Idle = 600000, Piece = 1 << 20, Listed = 300, Each = 200; internal const long Spare = 512L << 20; const string Half = ".boxbox-parte";
        readonly Func<Door> door; readonly Func<bool> locked; readonly Func<long> now; readonly ISill sill; readonly Func<string, long> free; readonly object gate = new object(); string state = "off", print, key, who, why; int turn, came; long since, used; readonly Dictionary<string, long> refused = new Dictionary<string, long>(); Timer beat; Bag bag, last; internal Action<string> Told;
        sealed class Bag { public string Id, Name, Path; public long Size, Have; public FileStream File; }
        public Satchel(Func<Door> door, Func<bool> locked, Func<long> now, ISill sill, Func<string, long> free) { this.door = door; this.locked = locked; this.now = now; this.sill = sill; this.free = free; }
        internal static Satchel Make(Config c, Func<bool> locked, Action<string> told) { System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); return new Satchel(delegate { return Phones.Box.Now.Door; }, locked, delegate { return w.ElapsedMilliseconds; }, new Sill(c, new Wrist()), Free) { Told = told }; }
        static long Free(string folder) { ulong a, b, c; return GetDiskFreeSpaceEx(folder, out a, out b, out c) ? (long)Math.Min(a, long.MaxValue) : 0; } [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool GetDiskFreeSpaceEx(string d, out ulong a, out ulong b, out ulong c);
        /// The only folder: the one picked in Ajustes, or one of its own inside Downloads.
        internal static string Folder(Door d) { return string.IsNullOrEmpty(d.Folder) ? Path.Combine(Drawer.Where("downloads"), "Box Box") : d.Folder; }
        internal string State { get { lock (gate) return state; } }

        public object Do(string what, object body, Guest g, out int code, out byte[] raw)
        {
            raw = null; code = 200; if (body == null) { code = 400; return Ai.Map(); } Door d = door(); if (!d.On || !d.Files) { End("off"); code = 403; return Ai.Map("state", "off", "why", "off"); } if (what == "ask") return Ask(d, g, out code); if (what == "how") return How(g); if (what == "end") { lock (gate) if (print != g.Print) return How(g); End("phone"); return How(g); }
            string k = Ai.Get(body, "key") as string; lock (gate) { if (state != "on" || g.Print != print || k == null || k != key) { code = 409; return How(g); } used = now(); } if (locked()) { End("shut"); code = 409; return How(g); } string folder = Folder(d); try
            {
                switch (what)
                {
                    case "list": return Ai.Map("folder", Path.GetFileName(folder.TrimEnd('\\')), "most", (long)Math.Max(1, d.FileMost) << 20, "files", List(folder));
                    case "get": { FileInfo f = Find(folder, Ai.Get(body, "name") as string); long at = Long(Ai.Get(body, "at")), size = Long(Ai.Get(body, "size")); int want = (int)Math.Max(1, Math.Min(Piece, Long(Ai.Get(body, "want")))); if (f == null) { code = 404; return Ai.Map(); } if (at < 0 || size != f.Length || at > size) { code = 409; return Ai.Map("why", "changed"); } using (FileStream s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.Read)) { if (s.Length != size) { code = 409; return Ai.Map("why", "changed"); } s.Position = at; byte[] b = new byte[Math.Min(want, size - at)]; int n = 0; while (n < b.Length) { int r = s.Read(b, n, b.Length - n); if (r <= 0) { code = 409; return Ai.Map("why", "changed"); } n += r; } raw = b; } return Ai.Map(); }
                    case "new": return New(d, folder, Ai.Get(body, "name") as string, Long(Ai.Get(body, "size")), out code);
                    case "put": return Put(Ai.Get(body, "id") as string, Long(Ai.Get(body, "at")), Ai.Get(body, "data") as string, out code);
                    case "drop": Drop(); return Ai.Map();
                    default: code = 404; return Ai.Map();
                }
            }
            catch (IOException) { Drop(); code = 409; return Ai.Map("why", "disk"); } catch (UnauthorizedAccessException) { Drop(); code = 409; return Ai.Map("why", "disk"); }
        }
        static long Long(object o) { return o is int ? (int)o : o is long ? (long)o : -1; }
        Dictionary<string, object> How(Guest g) { lock (gate) { bool me = g.Print == print; return Ai.Map("state", me ? state : "off", "key", me && state == "on" ? key : null, "why", me && state == "off" ? why : null); } }
        object Ask(Door d, Guest g, out int code)
        {
            code = 200; int mine; if (locked()) { code = 423; return Ai.Map("state", "off", "why", "shut"); } lock (gate)
            {
                long t = now(), at; if (state != "off" && print != g.Print) { code = 409; return Ai.Map("state", "off", "why", "busy"); } if (state == "asking") return How(g); if (state == "on") { key = Phone.Secret(32); used = t; return How(g); } if (refused.TryGetValue(g.Print, out at) && t - at < Quiet) { code = 429; return Ai.Map("state", "off", "why", "no", "wait", (Quiet - (t - at) + 999) / 1000); }
                state = "asking"; why = null; print = g.Print; who = g.Who; since = t; came = 0; mine = ++turn; if (beat == null) beat = new Timer(delegate { Tick(); }, null, 1000, 1000);
            }
            if (g.Trust) Begin(mine); else if (!sill.Ask(Lang.T("Trocar arquivos com este aparelho?"), g.Who, Lang.T("Ele poderá pegar o que está na pasta ") + Path.GetFileName(Folder(d).TrimEnd('\\')) + Lang.T(" e mandar arquivos para ela. Nada do que chega é aberto sozinho."), Prompt / 1000, delegate(bool yes) { if (yes) Begin(mine); else Refuse(mine); })) Refuse(mine); return How(g);
        }
        void Refuse(int mine) { lock (gate) { if (state != "asking" || turn != mine) return; refused[print] = now(); Off("no"); } sill.Hide(); }
        void Begin(int mine)
        {
            lock (gate) if (state != "asking" || turn != mine) return; if (!sill.Tell(who + Lang.T(" está trocando arquivos com este computador"), delegate { End("stop"); })) { Refuse(mine); return; } bool late; lock (gate) { late = state != "asking" || turn != mine; if (!late) { state = "on"; key = Phone.Secret(32); used = now(); } } if (late && State == "off") sill.Hide();
        }
        void Off(string because) { state = "off"; why = because; key = null; turn++; if (beat != null) beat.Dispose(); beat = null; }
        internal void End(string because) { lock (gate) { if (state == "off") return; if (because == "stop") refused[print] = now(); Off(because); } sill.Hide(); Drop(); }
        internal void Tick() { string end = null; long t = now(); lock (gate) { if (state == "off") return; if (state == "asking" && t - since > Prompt + 1000) end = "late"; else if (state == "on" && t - used > Idle) end = "idle"; } Door d = door(); if (!d.On || !d.Files) end = "off"; else if (!d.Guests.Exists(delegate(Guest g) { return g.Print == print; })) end = "gone"; else if (locked()) end = "shut"; if (end == "late") lock (gate) refused[print] = t; if (end != null) End(end); }
        public void Dispose() { End("off"); sill.Dispose(); }

        // ---- what goes
        static bool Plain(FileInfo f) { return (f.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0 && !f.Name.EndsWith(Half, StringComparison.OrdinalIgnoreCase); }
        static List<object> List(string folder) { List<object> r = new List<object>(); DirectoryInfo d = new DirectoryInfo(folder); if (!d.Exists) return r; List<FileInfo> l = new List<FileInfo>(d.GetFiles()); l.RemoveAll(delegate(FileInfo f) { return !Plain(f); }); l.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); }); for (int i = 0; i < Math.Min(Listed, l.Count); i++) r.Add(new object[] { l[i].Name, l[i].Length, Store.Stamp(l[i].LastWriteTime) }); return r; }
        /// Only a name that the folder itself has, compared whole: a path, a point or a link leads nowhere.
        internal static FileInfo Find(string folder, string name) { if (string.IsNullOrEmpty(name) || name.Length > 255) return null; DirectoryInfo d = new DirectoryInfo(folder); if (!d.Exists) return null; foreach (FileInfo f in d.GetFiles()) if (f.Name == name && Plain(f)) return f; return null; }

        // ---- what comes
        /// A name that Windows takes, that stays in the folder and that does not hide what the file is.
        internal static string Safe(string s)
        {
            s = (s ?? "").Normalize(NormalizationForm.FormC); s = s.Substring(s.LastIndexOfAny(new char[] { '/', '\\' }) + 1); StringBuilder b = new StringBuilder(); foreach (char c in s) { System.Globalization.UnicodeCategory u = char.GetUnicodeCategory(c); if (c < 32 || "<>:\"|?*".IndexOf(c) >= 0) b.Append('_'); else if (u == System.Globalization.UnicodeCategory.Format || u == System.Globalization.UnicodeCategory.Control || u == System.Globalization.UnicodeCategory.LineSeparator || u == System.Globalization.UnicodeCategory.ParagraphSeparator) continue; else b.Append(u == System.Globalization.UnicodeCategory.SpaceSeparator ? ' ' : c); }
            s = Regex.Replace(b.ToString(), " {2,}", " ").Trim().TrimEnd('.', ' ').TrimStart('.', ' '); if (s == "") s = Lang.T("arquivo"); string end = Path.GetExtension(s); if (end.Length > 16) end = ""; string head = s.Substring(0, s.Length - end.Length); if (head.Length > 100) { head = head.Substring(0, 100).TrimEnd(); if (char.IsHighSurrogate(head[head.Length - 1])) head = head.Substring(0, head.Length - 1); } if (Regex.IsMatch(head.Split('.')[0].Trim(), "^(con|prn|aux|nul|conin\\$|conout\\$|com[0-9\u00B9\u00B2\u00B3]|lpt[0-9\u00B9\u00B2\u00B3])$", RegexOptions.IgnoreCase)) head = "_" + head; return head + end;
        }
        static string Room(string folder, string name) { string p = Path.Combine(folder, name), end = Path.GetExtension(name), head = name.Substring(0, name.Length - end.Length); for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(folder, head + " (" + i + ")" + end); return p; }
        object New(Door d, string folder, string name, long size, out int code)
        {
            code = 200; Drop(); long most = (long)Math.Max(1, d.FileMost) << 20; if (name == null || size < 0) { code = 400; return Ai.Map(); } if (size > most) { code = 409; return Ai.Map("why", "big"); } lock (gate) if (++came > Each) { code = 409; return Ai.Map("why", "many"); } Directory.CreateDirectory(folder); if (free(folder) - size < Spare) { code = 409; return Ai.Map("why", "full"); }
            foreach (string old in Directory.GetFiles(folder, "*" + Half)) if (DateTime.UtcNow - File.GetLastWriteTimeUtc(old) > TimeSpan.FromHours(1)) try { File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Bag b = new Bag(); b.Id = Phone.Secret(16); b.Name = Safe(name); b.Size = size; b.Path = Path.Combine(folder, b.Id + Half); b.File = new FileStream(b.Path, FileMode.CreateNew, FileAccess.Write, FileShare.None); lock (gate) bag = b; return size == 0 ? Close(b) : Ai.Map("id", b.Id, "name", b.Name, "have", 0);
        }
        /// Pieces come in order. One that is repeated, because the answer was lost on the way, is not written twice; one that jumps ahead is told where to go on from.
        object Put(string id, long at, string data, out int code)
        {
            code = 200; Bag b; lock (gate) { b = bag; if (last != null && id == last.Id) return Ai.Map("have", last.Size, "done", true, "name", last.Name); } /* the end arrived and only the answer was lost */ if (b == null || id != b.Id || data == null) { code = 409; return Ai.Map("why", "lost"); } byte[] d; try { d = Convert.FromBase64String(data); } catch (FormatException) { code = 400; return Ai.Map(); } lock (b)
            {
                if (b.File == null) { code = 409; return Ai.Map("why", "lost"); } if (at != b.Have) return Ai.Map("have", b.Have); if (d.Length == 0 || d.Length > Piece || b.Have + d.Length > b.Size) { code = 400; return Ai.Map(); } b.File.Write(d, 0, d.Length); b.Have += d.Length; return b.Have == b.Size ? Close(b) : Ai.Map("have", b.Have);
            }
        }
        object Close(Bag b) { b.File.Dispose(); b.File = null; Mark(b.Path); string to = Room(Path.GetDirectoryName(b.Path), b.Name); File.Move(b.Path, to); b.Name = Path.GetFileName(to); lock (gate) { if (bag == b) bag = null; last = b; } Action<string> t = Told; if (t != null) t(who + Lang.T(" mandou ") + Path.GetFileName(to)); return Ai.Map("have", b.Size, "done", true, "name", Path.GetFileName(to)); }
        void Drop() { Bag b; lock (gate) { b = bag; bag = null; } if (b == null) return; lock (b) { if (b.File != null) b.File.Dispose(); b.File = null; try { File.Delete(b.Path); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr s, uint how, uint flags, IntPtr t);
        /// Says that it came from outside, like a browser does, so that Windows warns before a program that arrived this way is opened. A disk that does not keep this note only loses the note.
        internal static void Mark(string file) { using (SafeFileHandle h = CreateFile(file + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 128, IntPtr.Zero)) { if (h.IsInvalid) return; using (FileStream s = new FileStream(h, FileAccess.Write)) { byte[] b = Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n"); s.Write(b, 0, b.Length); } } }
    }
}
