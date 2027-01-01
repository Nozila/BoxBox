using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BoxBox
{
    /// It opened, and what is inside was closed by another account of Windows or on another computer. For who reads it is the same as a broken file: it is kept, and never written over in silence.
    sealed class Foreign : InvalidOperationException { public Foreign(Exception why) : base(Lang.T("Este arquivo foi fechado por outra conta do Windows, ou em outro computador."), why) { } }

    /// The files with something of the person inside are closed by Windows (DPAPI) before they touch the disk. Only this account of this computer opens them, and any program of this same account can ask for it: it stops who takes the disk, a copy of the folder or another account, not a virus running here.
    /// A closed file has one line that says what it is and then what Windows gave. The one that only grows has a closed piece in each line. A file of before, still in plain words, opens as always, and is closed the first time it is found.
    static class Crypt
    {
        internal const string Mark = "BOXBOX-COFRE-1", Old = ".antigo", Next = ".cofre", Between = ".entre-versoes"; static readonly byte[] head = Encoding.ASCII.GetBytes(Mark + "\n");
        /// What was said, what was done, who the person is, what is at home and in which accounts. Measurements, games and what Windows said when something fell stay as they are: docs/SEGURANCA.md says which and why.
        internal static readonly string[] Names = {
            "conversa.json", "assuntos.json", "passos.json", "passos-agora.json", "passos-no-meio.json", "saiu-no-meio.txt", "rotinas.json", "desenhos.json", "desenho-antes.json", "buscas.json", "arquivos.json", "jogadas.json", "mesa.json", "avaliacoes.json", "avisos.json", "email.json",
            "casa.json", "rede.json", "portas.json", "cenas.json", "cameras.json", "ocorrencias.json", "tvs.json", "capa-volta.json",
            "amigos.json", "amigos-horas.json", "desejos.json", "desejos-gog.json", "epic-contas.json", "steam-direto.json", "steam-horas.json", "steam-visto.json", "steam-cartas.json", "steam-vendas.json", "steam-conquistas.json" };
        static readonly HashSet<string> names = new HashSet<string>(Names, StringComparer.OrdinalIgnoreCase);
        /// The same file on its way, after an accident or from before.
        internal static readonly string[] Ends = { "", Store.Copy, ".novo", ".invalido", ".invalido-antes", ".invalido-visto", Between, Old, Next };
        internal static bool Covers(string file) { string n = Path.GetFileName(file); for (bool cut = true; cut; ) { if (names.Contains(n)) return true; cut = false; foreach (string e in Ends) if (e != "" && n.EndsWith(e, StringComparison.OrdinalIgnoreCase)) { n = n.Substring(0, n.Length - e.Length); cut = true; } } return false; }

        // ---- closing and opening
        /// Replaced by the tests: a Windows that refuses.
        internal static Func<byte[], byte[]> Lock_ = delegate(byte[] b) { return ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser); }, Open_ = delegate(byte[] b) { return ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser); };
        internal static bool Is(byte[] b) { if (b == null || b.Length <= head.Length) return false; for (int i = 0; i < head.Length; i++) if (b[i] != head[i]) return false; return true; }
        /// Windows opens what it has just closed. When it does not, the fault is of this moment and not of the file.
        static bool Works() { for (int i = 0; ; i++) try { return Open_(Lock_(new byte[] { 7 }))[0] == 7; } catch (CryptographicException) { if (i == 2) return false; System.Threading.Thread.Sleep(40); } }
        /// A refusal of a moment is asked again before anybody hears of it: opening already did that, and closing did not.
        static byte[] Lock(byte[] b) { for (int i = 0; ; i++) try { return Lock_(b); } catch (CryptographicException e) { if (i < 2) { System.Threading.Thread.Sleep(40); continue; } throw new IOException(Lang.T("O Windows não conseguiu cifrar agora, então nada foi gravado em texto comum."), e); } }
        static byte[] Unlock(byte[] b) { for (int i = 0; ; i++) try { return Open_(b); } catch (CryptographicException e) { if (i < 2) { System.Threading.Thread.Sleep(40); continue; } if (!Works()) throw new IOException(Lang.T("O Windows não abriu agora o que esta conta cifrou."), e); throw new Foreign(e); } }
        internal static byte[] Shut(byte[] b) { byte[] c = Lock(b), r = new byte[head.Length + c.Length]; Buffer.BlockCopy(head, 0, r, 0, head.Length); Buffer.BlockCopy(c, 0, r, head.Length, c.Length); return r; }
        /// What was never closed comes back as it is. IOException: Windows did not open it now, and it is left alone. Foreign: it never will here.
        internal static byte[] Open(byte[] b) { if (!Is(b)) return b; byte[] c = new byte[b.Length - head.Length]; Buffer.BlockCopy(b, head.Length, c, 0, c.Length); return Unlock(c); }
        static byte[] Raw(string file) { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { byte[] b = new byte[f.Length]; int at = 0, n; while (at < b.Length && (n = f.Read(b, at, b.Length - at)) > 0) at += n; if (at < b.Length) Array.Resize(ref b, at); return b; } }
        static string Words(byte[] b) { using (StreamReader r = new StreamReader(new MemoryStream(b), Encoding.UTF8, true)) return r.ReadToEnd(); }
        /// The words of any file of the program, closed or not. It opens the file the way the readers always did, so one in use is still one in use.
        internal static string Text(string file) { return Covers(file) ? Words(Open(File.ReadAllBytes(file))) : File.ReadAllText(file); }
        internal static byte[] Bytes(string file) { return Covers(file) ? Open(File.ReadAllBytes(file)) : File.ReadAllBytes(file); }
        /// Any file that is going out by the hand of the person, closed or not. Foreign when it is of another account.
        internal static byte[] Any(string file) { return Open(Raw(file)); }
        /// The words, without asking anybody to let go of the file.
        internal static string Peek(string file) { return Words(Open(Raw(file))); }
        internal static bool Closed(string file) { try { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { byte[] b = new byte[head.Length + 1]; int at = 0, n; while (at < b.Length && (n = f.Read(b, at, b.Length - at)) > 0) at += n; return at == b.Length && Is(b); } } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        internal static bool Alike(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

        // ---- the file that only grows: one closed piece in each line
        internal static string Row(string text) { return Mark + " " + Convert.ToBase64String(Lock(Encoding.UTF8.GetBytes(text))); }
        internal static bool IsRow(string s) { return s.StartsWith(Mark + " ", StringComparison.Ordinal); }
        /// The lines inside of one piece. null: this one does not open here, and has to stay as it is.
        internal static string[] Unrow(string s) { if (!IsRow(s)) return new string[] { s }; try { return Encoding.UTF8.GetString(Unlock(Convert.FromBase64String(s.Substring(Mark.Length + 1).Trim()))).Split('\n'); } catch (FormatException) { return null; } catch (Foreign) { return null; } }

        // ---- from before
        static void Down(string file, byte[] b) { using (FileStream f = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(b, 0, b.Length); f.Flush(true); } }
        /// Writes over what was there and then erases it. On an SSD the disk itself decides where it writes, so the old words may still be in it for a while: this only stops who looks with an ordinary program that brings erased files back.
        internal static void Wipe(string file)
        {
            try { if (!File.Exists(file)) return; using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.None)) { byte[] z = new byte[65536]; for (long left = f.Length; left > 0; left -= z.Length) f.Write(z, 0, (int)Math.Min(z.Length, left)); f.Flush(true); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            for (int i = 0; ; i++) try { File.Delete(file); return; } catch (IOException) { if (i == 5) return; System.Threading.Thread.Sleep(20); } catch (UnauthorizedAccessException) { if (i == 5) return; System.Threading.Thread.Sleep(20); }
        }
        /// A fall in the middle of the change: the old words are whole beside, and go back to their name or, when the closed one is good, go away.
        static void Mend(string file, Func<string, bool> closed, Func<byte[], byte[]> open)
        {
            string old = file + Old; if (!File.Exists(old)) { if (File.Exists(file + Next) && File.Exists(file)) Drop(file + Next); return; } if (!File.Exists(file)) { File.Move(old, file); return; }
            if (closed(file)) { try { open(Raw(file)); Wipe(old); } catch (Foreign) { } return; } /* both in plain words: an older version wrote after the fall. The one beside is kept too */
            byte[] was = Raw(old); if (!Alike(was, Raw(file)) && was.Length > 0) Down(file + Between, Shut(was)); Wipe(old);
        }
        static void Drop(string file) { try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        /// Closes one file that is still in plain words. The closed one is made beside, read back and compared, and only then takes the place in one step; the words of before only go away after the one that has the name was opened again. True when there is nothing left to do. Whoever calls holds the turn of the file.
        internal static bool Settle(string file) { return Settle(file, Shut, Open, Closed); }
        internal static bool Settle(string file, Func<byte[], byte[]> shut, Func<byte[], byte[]> open, Func<string, bool> closed)
        {
            string next = file + Next, old = file + Old; try
            {
                Mend(file, closed, open); if (!File.Exists(file) || closed(file)) return true; byte[] was = Raw(file); if (was.Length == 0) return true; Down(next, shut(was)); was = open(was); if (!Alike(open(Raw(next)), was)) { Drop(next); return false; }
                DateTime when = File.GetLastWriteTimeUtc(file); for (int i = 0; ; i++) try { File.Replace(next, file, old); break; } catch (IOException) { if (!File.Exists(file) && File.Exists(old)) File.Move(old, file); if (i == 20 || !File.Exists(next)) throw; System.Threading.Thread.Sleep(15); }
                bool good; try { good = Alike(open(Raw(file)), was); } catch (InvalidOperationException) { good = false; } if (!good) { File.Replace(old, file, null); return false; } try { File.SetLastWriteTimeUtc(file, when); } catch (IOException) { } Wipe(old); return true;
            }
            catch (IOException) { Drop(next); return false; } catch (UnauthorizedAccessException) { Drop(next); return false; } catch (InvalidOperationException) { Drop(next); return false; }
        }
        static bool Settled(string file) { using (Store.Held(file)) return Settle(file); }
        /// An older version was put back for a while: it did not know the closed file, kept it whole beside and began another one. Here the two become one again, and nothing of either is lost.
        internal static bool Reunite(string file)
        {
            using (Store.Held(file)) try
            {
                if (!File.Exists(file) || Closed(file)) return false; foreach (string e in new string[] { ".invalido", ".invalido-antes", ".invalido-visto" })
                {
                    string bad = file + e; if (!Closed(bad)) continue; string was, now = Words(Raw(file)), both; try { was = Peek(bad); both = Reunion.Of(Path.GetFileName(file), was, now); } catch (Foreign) { continue; } catch (ArgumentException) { continue; } catch (InvalidOperationException) { continue; }
                    if (both == null) { Down(file + Between, Shut(Encoding.UTF8.GetBytes(now))); if (Words(Open(Raw(file + Between))) != now) return false; both = was; } /* they do not mix: the fuller one of before stays, and the other is kept beside */
                    Down(file + Next, Shut(Encoding.UTF8.GetBytes(both))); if (Words(Open(Raw(file + Next))) != both) return false; File.Replace(file + Next, file, file + Old); Wipe(file + Old); Drop(bad); return true;
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } catch (InvalidOperationException) { } return false;
        }
        /// Everything of the folder, before anybody reads it. Gives back the names that stayed in plain words, with nothing lost: it tries again the next time.
        internal static List<string> All(string folder)
        {
            List<string> left = new List<string>(); foreach (string n in Names) { string f = Path.Combine(folder, n); Reunite(f); foreach (string e in Ends) if (e != Next && e != Old) { string x = f + e; if ((File.Exists(x) || File.Exists(x + Old)) && !Settled(x)) left.Add(n + e); } } if (!Past.Settle(folder)) left.Add(Past.Name); return left;
        }
        /// What older versions left behind: the copies made at each update, and the one from before an import. There may be many, so this is done slowly and apart.
        internal static void Behind(string folder)
        {
            try { foreach (string d in Directory.GetDirectories(folder, "versao-*")) { foreach (string f in Directory.GetFiles(d)) if (Covers(f)) Settled(f); Past.Settle(d); } string zip = Path.Combine(folder, "copias", "antes-de-importar.zip"); if (File.Exists(zip)) Copies.Settle(zip); SafeFilm.Folder(Path.Combine(folder, Incidents.Photos)); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (InvalidDataException) { }
        }
    }

    /// Two of the same file, each with a part of the story. What was in the first stays first; of the second comes what the first did not have.
    static class Reunion
    {
        /// null: this kind of file is not a list of things that can stand side by side.
        internal static string Of(string name, string was, string now)
        {
            object a = Store.Js().DeserializeObject(was), b = Store.Js().DeserializeObject(now); if (name.Equals(Diary.Name, StringComparison.OrdinalIgnoreCase)) { Diary d = Diary.Parse(Store.Js().Serialize(Two(a, b))); d.Alarms.Sort(delegate(Alarm x, Alarm y) { return string.CompareOrdinal(x.At, y.At); }); return d.Json(); }
            return a is object[] && b is object[] ? Store.Js().Serialize(Two(a, b)) : null;
        }
        static object Two(object a, object b)
        {
            Dictionary<string, object> x = a as Dictionary<string, object>, y = b as Dictionary<string, object>; if (x != null && y != null) { foreach (KeyValuePair<string, object> v in y) { object had; x[v.Key] = x.TryGetValue(v.Key, out had) && had != null ? Two(had, v.Value) : v.Value; } return x; }
            object[] l = a as object[], m = b as object[]; if (l == null || m == null) return a; HashSet<string> seen = new HashSet<string>(); List<object> all = new List<object>(l); foreach (object o in l) seen.Add(Key(o)); foreach (object o in m) if (seen.Add(Key(o))) all.Add(o); return all.ToArray();
        }
        static string Key(object o) { string id = Ai.Get(o, "Id") as string; return id != null ? "Id " + id : Store.Steady(o); }
    }
}
