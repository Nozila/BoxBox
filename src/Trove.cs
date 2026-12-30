using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BoxBox
{
    /// What the program keeps of the person, group by group, looked at in its own folder: where it is, how big, since when and whether it is closed. What is inside is never shown, and only opened to know if it still opens.
    static class Trove
    {
        internal sealed class Group { public string Id; public bool Plain; /* in plain words on purpose */ public readonly List<string> Files = new List<string>(); public readonly List<string> Bad = new List<string>(); /* closed by another account */ public int Bare; /* should be closed and still is not */ public long Bytes; public DateTime Last; }
        static readonly string[][] map =
        {
            new string[] { "keys", "chave", "canais", "minha-voz", "steam-entrada", "cofre", "portas" }, new string[] { "talk", "conversa", "conversas-antigas", "avaliacoes" }, new string[] { "steps", "passos", "saiu-no-meio", "rotinas", "avisos", "buscas", "desenho", "arquivos", "jogadas", "mesa" },
            new string[] { "home", "email", "casa", "rede", "cenas", "cameras", "ocorrencias", "tvs", "amigos", "desejos", "epic-contas", "steam-" }, new string[] { "films" }, new string[] { "measures", "" }
        };
        internal static readonly string[] Ids = Array.ConvertAll(map, delegate(string[] x) { return x[0]; });
        /// Whose a file is, by the beginning of its name. What nobody claims is a measurement or a setting.
        internal static string Of(string name)
        {
            string s = Path.GetFileName(name).ToLowerInvariant(); if (s.EndsWith(".dat", StringComparison.Ordinal)) return "keys"; foreach (string[] g in map) for (int i = 1; i < g.Length; i++) if (g[i] != "" && s.StartsWith(g[i], StringComparison.Ordinal)) return g[0]; return "measures";
        }
        static bool Has(byte[] b, int n, string mark) { if (n < mark.Length) return false; for (int i = 0; i < mark.Length; i++) if (b[i] != mark[i]) return false; return true; }
        /// 0 plain words, 1 closed by Windows for this account, 2 a video closed piece by piece.
        static int Shut(byte[] b, int n) { if (Has(b, n, "BOXBOX-FILME-1\n")) return 2; if (Has(b, n, "BOXBOX-COFRE-1")) return 1; byte[] own = { 1, 0, 0, 0, 0xD0, 0x8C, 0x9D, 0xDF }; if (n < own.Length) return 0; for (int i = 0; i < own.Length; i++) if (b[i] != own[i]) return 0; return 1; }
        static bool Opens(string file, byte[] head)
        {
            if (new FileInfo(file).Length > 8 << 20) return true; /* too big to try only for this */ byte[] b = File.ReadAllBytes(file); if (Has(b, b.Length, "BOXBOX-COFRE-1 ")) { int end = Array.IndexOf(b, (byte)10); string line = Encoding.ASCII.GetString(b, 15, (end < 0 ? b.Length : end) - 15).Trim(); try { b = Convert.FromBase64String(line); } catch (FormatException) { return true; } } else if (Has(b, b.Length, "BOXBOX-COFRE-1\n")) { byte[] c = new byte[b.Length - 15]; Buffer.BlockCopy(b, 15, c, 0, c.Length); b = c; }
            try { b = ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser); Array.Clear(b, 0, b.Length); return true; } catch (CryptographicException) { return false; }
        }
        internal static List<Group> Read(string folder)
        {
            List<Group> all = new List<Group>(); foreach (string id in Ids) all.Add(new Group { Id = id, Plain = id == "measures" }); Action<string, string> put = delegate(string id, string file)
            {
                Group g = all.Find(delegate(Group x) { return x.Id == id; }); FileInfo f = new FileInfo(file); byte[] head = new byte[16]; int n; using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = s.Read(head, 0, 16); int how = Shut(head, n); g.Files.Add(file.Substring(folder.TrimEnd('\\').Length + 1)); g.Bytes += f.Length; if (f.LastWriteTime > g.Last) g.Last = f.LastWriteTime; if (how == 0 && !g.Plain && f.Length > 0) g.Bare++; if (how == 1 && !Opens(file, head)) g.Bad.Add(Path.GetFileName(file));
            };
            foreach (string f in Directory.GetFiles(folder)) { string e = Path.GetExtension(f).ToLowerInvariant(); if (e == ".json" || e == ".dat" || e == ".txt" || e == ".invalido") try { put(Of(f), f); } catch (IOException) { } catch (UnauthorizedAccessException) { } } string films = Path.Combine(folder, "ocorrencias"); if (Directory.Exists(films)) foreach (string f in Directory.GetFiles(films)) try { put("films", f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return all;
        }
        /// Made by the part that closes files, when it is there: folder, where to, password. null when it went well.
        internal static Func<string, string, string, string> Pack;
    }
}
