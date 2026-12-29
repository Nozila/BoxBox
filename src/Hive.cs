using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace BoxBox
{
    /// The registry of Windows as this program needs it: the branch of the person, by the path under it. The tests put one of their own here.
    interface IHive
    {
        bool Has(string key); string[] Under(string key); /* name, kind and the bytes exactly as they are */ List<Hive.Cell> Cells(string key); long Ticks(string key); void Set(string key, Hive.Cell c); void Erase(string key, string name); void Drop(string key);
    }
    /// The part of the progress that some games keep in the registry. Only the key the public list gives to that very game, only in the branch of the person, and only what fits in a save.
    static class Hive
    {
        /// K: the key under the one of the game, empty for itself. N: the name. V: the kind of Windows. D: the bytes.
        public sealed class Cell { public string K { get; set; } public string N { get; set; } public int V { get; set; } public string D { get; set; } }
        public sealed class Twig { public string Path { get; set; } public List<Cell> All { get; set; } internal long Ticks; internal long Size; }
        public const string File_ = "registro.json"; internal static IHive At = new Real(); const int Many = 4000, Deep = 10; const long Top = 8L << 20;

        /// The path under the branch of the person, or null when the line of the list points at something that is not of one game.
        internal static string Safe(string path)
        {
            Match m = Regex.Match(path ?? "", "^HKEY_CURRENT_USER[/\\\\]Software[/\\\\](.+)$", RegexOptions.IgnoreCase); if (!m.Success) return null; string[] p = m.Groups[1].Value.Replace('\\', '/').TrimEnd('/').Split('/'); if (p.Length > 12) return null; foreach (string x in p) if (x.Trim() == "" || x.Length > 200 || x.Trim('.') == "" || x.IndexOfAny(new char[] { '*', '?', '<', '>', '\0' }) >= 0) return null;
            if (Regex.IsMatch(p[0], "^(?:Classes|Policies|Clients|RegisteredApplications|Wow6432Node|Valve|Google|Mozilla|BoxBox)$", RegexOptions.IgnoreCase)) return null; if (p[0].Equals("Microsoft", StringComparison.OrdinalIgnoreCase) && (p.Length < 3 || !p[1].Equals("Microsoft Games", StringComparison.OrdinalIgnoreCase))) return null; return "Software\\" + string.Join("\\", p);
        }
        static IHive Here { get { if (Saves.Fake != null && At is Real) throw new IOException("registro"); return At; } }
        /// Everything under the key, always in the same order. null when it does not exist. Too much to be only a save is thrown.
        internal static Twig Read(string path)
        {
            IHive h = Here; if (!h.Has(path)) return null; Twig t = new Twig { Path = path, All = new List<Cell>() }; Walk(h, path, "", 0, t); t.All.Sort(delegate(Cell a, Cell b) { int c = string.CompareOrdinal(a.K, b.K); return c != 0 ? c : string.CompareOrdinal(a.N, b.N); }); return t;
        }
        static void Walk(IHive h, string path, string at, int deep, Twig t)
        {
            string key = at == "" ? path : path + "\\" + at; if (deep > Deep) throw new InvalidDataException(); t.Ticks = Math.Max(t.Ticks, h.Ticks(key)); foreach (Cell c in h.Cells(key)) { c.K = at; t.All.Add(c); t.Size += c.D.Length * 3L / 4; if (t.All.Count > Many || t.Size > Top) throw new InvalidDataException(); } foreach (string s in h.Under(key)) Walk(h, path, at == "" ? s : at + "\\" + s, deep + 1, t);
        }
        internal static byte[] Pack(List<Twig> l) { l.Sort(delegate(Twig a, Twig b) { return string.CompareOrdinal(a.Path, b.Path); }); System.Web.Script.Serialization.JavaScriptSerializer j = Ai.Js(); return new UTF8Encoding(false).GetBytes(j.Serialize(l)); }
        /// What a copy brings, believed only when it is of the keys this game has in the list. may: those keys.
        internal static List<Twig> Open(byte[] b, List<string> may)
        {
            List<Twig> l; try { l = Ai.Js().Deserialize<List<Twig>>(Encoding.UTF8.GetString(b)); } catch (ArgumentException) { throw new InvalidDataException(); } catch (InvalidOperationException) { throw new InvalidDataException(); } if (l == null || l.Count == 0 || l.Count > 40) throw new InvalidDataException(); int n = 0;
            foreach (Twig t in l) { if (t == null || t.All == null || !may.Exists(delegate(string x) { return string.Equals(x, t.Path, StringComparison.OrdinalIgnoreCase); })) throw new InvalidDataException(); foreach (Cell c in t.All) { if (c == null || c.D == null || c.K == null || ++n > Many || c.K.Split('\\').Length > Deep + 1 || c.K != "" && Array.Exists(c.K.Split('\\'), delegate(string x) { return x.Trim() == "" || x.Length > 250; }) || (c.N ?? "").Length > 16000 || c.V < 0 || c.V > 11 || c.V == 6) throw new InvalidDataException(); try { Convert.FromBase64String(c.D); } catch (FormatException) { throw new InvalidDataException(); } } } return l;
        }
        static string Join_(Twig t, string k) { return k == "" ? t.Path : t.Path + "\\" + k; }
        /// Writes what the copy has over what is there. Either everything is written or everything goes back to how it was, and the reason is thrown.
        internal static void Write(List<Twig> l)
        {
            IHive h = Here; List<Action> back = new List<Action>(); Action undo = delegate { for (int i = back.Count - 1; i >= 0; i--) try { back[i](); } catch (IOException) { } catch (UnauthorizedAccessException) { } back.Clear(); }; try
            {
                foreach (Twig t in l) foreach (Cell c in t.All)
                {
                    string key = Join_(t, c.K), name = c.N ?? "", top = null; for (string k = key; k.IndexOf('\\') > 0 && !h.Has(k); k = k.Substring(0, k.LastIndexOf('\\'))) top = k; if (top != null) { string made = top; back.Add(delegate { h.Drop(made); }); } else { Cell was = h.Cells(key).Find(delegate(Cell x) { return string.Equals(x.N ?? "", name, StringComparison.OrdinalIgnoreCase); }); if (was != null && was.V == c.V && was.D == c.D) continue; if (was == null) back.Add(delegate { h.Erase(key, name); }); else back.Add(delegate { h.Set(key, was); }); }
                    h.Set(key, c);
                }
                foreach (Twig t in l) foreach (Cell c in t.All) { Cell now = h.Cells(Join_(t, c.K)).Find(delegate(Cell x) { return string.Equals(x.N ?? "", c.N ?? "", StringComparison.OrdinalIgnoreCase); }); if (now == null || now.D != c.D || now.V != c.V) throw new IOException(Lang.T("o Registro não ficou igual à cópia.")); }
            }
            catch (Exception) { undo(); throw; }
        }

        /// The one of this computer, in raw bytes: some games write a number bigger than the kind they say, and going through .NET would change it.
        sealed class Real : IHive
        {
            [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int RegQueryValueEx(SafeRegistryHandle h, string name, IntPtr none, out int kind, byte[] data, ref int size); [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int RegSetValueEx(SafeRegistryHandle h, string name, int none, int kind, byte[] data, int size); [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int RegQueryInfoKey(SafeRegistryHandle h, IntPtr a, IntPtr b, IntPtr c, IntPtr d, IntPtr e, IntPtr f, IntPtr g, IntPtr i, IntPtr j, IntPtr k, out long when);
            static T With<T>(string key, bool write, T none, Func<RegistryKey, T> go) { try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key, write)) return k == null ? none : go(k); } catch (System.Security.SecurityException e) { throw new UnauthorizedAccessException(e.Message); } catch (ArgumentException e) { throw new IOException(e.Message); } }
            public bool Has(string key) { return With(key, false, false, delegate { return true; }); }
            public string[] Under(string key) { return With(key, false, new string[0], delegate(RegistryKey k) { return k.GetSubKeyNames(); }); }
            public long Ticks(string key) { return With(key, false, 0L, delegate(RegistryKey k) { long t; IntPtr z = IntPtr.Zero; return RegQueryInfoKey(k.Handle, z, z, z, z, z, z, z, z, z, z, out t) == 0 && t > 0 ? DateTime.FromFileTimeUtc(t).Ticks : 0; }); }
            public List<Cell> Cells(string key) { return With(key, false, new List<Cell>(), delegate(RegistryKey k) { List<Cell> l = new List<Cell>(); foreach (string n in k.GetValueNames()) { int kind, size = 0, r = RegQueryValueEx(k.Handle, n, IntPtr.Zero, out kind, null, ref size); if (r == 2) continue; if (r != 0 || size > Top) throw new InvalidDataException(); byte[] b = new byte[size]; if (size > 0 && RegQueryValueEx(k.Handle, n, IntPtr.Zero, out kind, b, ref size) != 0) throw new IOException(n); if (size != b.Length) Array.Resize(ref b, size); l.Add(new Cell { N = n, V = kind, D = Convert.ToBase64String(b) }); } return l; }); }
            public void Set(string key, Cell c) { try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key)) { byte[] b = Convert.FromBase64String(c.D); int r = k == null ? 5 : RegSetValueEx(k.Handle, c.N, 0, c.V, b, b.Length); if (r == 5) throw new UnauthorizedAccessException(); if (r != 0) throw new IOException("RegSetValueEx " + r); } } catch (System.Security.SecurityException e) { throw new UnauthorizedAccessException(e.Message); } }
            public void Erase(string key, string name) { With(key, true, 0, delegate(RegistryKey k) { k.DeleteValue(name, false); return 0; }); }
            /// Only used to take back a key that this same operation had just made.
            public void Drop(string key) { if (Safe("HKEY_CURRENT_USER/" + key.Replace('\\', '/')) == null) return; try { Registry.CurrentUser.DeleteSubKeyTree(key, false); } catch (System.Security.SecurityException e) { throw new UnauthorizedAccessException(e.Message); } catch (ArgumentException) { } }
        }
    }
}
