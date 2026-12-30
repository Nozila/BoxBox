using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BoxBox
{
    /// Games that are half way in the stores besides Steam and Epic, and what Windows wrote about the cloud of Xbox. It only reads the small files that
    /// the stores leave next to the games: nothing that is locked, and no field with a key in it. A file with another shape says nothing.
    public static class Midway
    {
        /// One field of the packed files of Battle.net and Ubisoft: a number or a piece.
        internal sealed class Wire { public int Tag; public ulong Number; public byte[] Data; public string Text { get { return Data == null ? "" : Encoding.UTF8.GetString(Data); } } }
        internal static ulong Var(byte[] b, ref int at) { ulong v = 0; for (int s = 0; s < 70; s += 7) { if (at >= b.Length) throw new InvalidDataException(); byte x = b[at++]; if (s < 64) v |= (ulong)(x & 127) << s; if (x < 128) return v; } throw new InvalidDataException(); }
        /// want: the only fields that are taken out. The others are jumped over without being looked at.
        internal static List<Wire> Parts(byte[] b, params int[] want)
        {
            List<Wire> l = new List<Wire>(); int at = 0; while (at < b.Length)
            {
                ulong k = Var(b, ref at); int kind = (int)(k & 7); ulong tag = k >> 3, n = 0; int size = 0; if (tag == 0 || tag > 536870911) throw new InvalidDataException(); if (kind == 0) n = Var(b, ref at); else if (kind == 1) size = 8; else if (kind == 5) size = 4; else if (kind == 2) { ulong s = Var(b, ref at); if (s > (ulong)(b.Length - at)) throw new InvalidDataException(); size = (int)s; } else throw new InvalidDataException(); if (size > b.Length - at) throw new InvalidDataException();
                if (Array.IndexOf(want, (int)tag) >= 0) { Wire w = new Wire { Tag = (int)tag, Number = n }; if (kind != 0) { w.Data = new byte[size]; Buffer.BlockCopy(b, at, w.Data, 0, size); } l.Add(w); } at += size;
            } return l;
        }
        static Wire One(List<Wire> l, int tag) { return l.FindLast(delegate(Wire w) { return w.Tag == tag; }); }
        static byte[] Piece(List<Wire> l, int tag) { Wire w = One(l, tag); return w == null ? null : w.Data; }
        internal static string Words(List<Wire> l, int tag) { Wire w = One(l, tag); return w == null ? "" : w.Text; }
        internal static long Count(List<Wire> l, int tag) { Wire w = One(l, tag); return w == null || w.Number > long.MaxValue ? 0 : (long)w.Number; }
        static bool Yes(List<Wire> l, int tag) { return Count(l, tag) != 0; }

        // ---- what moved since the last look
        /// The stores do not write the speed: it comes from two looks at the same number. Pace below zero: it is not moving.
        internal sealed class Step { public DateTime At; public long Got; public double Pace = -1; }
        internal static Step Walk(Step was, long got, DateTime now)
        {
            if (was == null || got < was.Got || now < was.At) return new Step { At = now, Got = got }; double s = (now - was.At).TotalSeconds; if (got > was.Got) return s < 1 ? was : new Step { At = now, Got = got, Pace = (got - was.Got) / s }; return s > 45 ? new Step { At = now, Got = got } : was;
        }
        static readonly Dictionary<string, Step> steps = new Dictionary<string, Step>(StringComparer.OrdinalIgnoreCase);
        static double Moves(string id, long got) { lock (steps) { Step s; steps.TryGetValue(id, out s); return (steps[id] = Walk(s, got, DateTime.UtcNow)).Pace; } }

        // ---- Battle.net
        /// The list its helper keeps of every game: the folder, how much is to come and what is being done. moves: the speed of a game, from its name there and the bytes that came. null: not a list of this kind.
        internal static List<Loads.Load> Blizzard(byte[] b, bool open, Func<string, long, double> moves)
        {
            List<Loads.Load> l = new List<Loads.Load>(); try
            {
                foreach (Wire w in Parts(b, 1))
                {
                    if (w.Data == null) return null; List<Wire> p = Parts(w.Data, 1, 2, 3, 4, 5); string uid = Words(p, 1), code = Words(p, 2); byte[] set = Piece(p, 3), all = Piece(p, 4), work = Piece(p, 5); if (code == "agent" || code == "bna" || uid.StartsWith("battle.net", StringComparison.OrdinalIgnoreCase) || set == null || all == null || !Regex.IsMatch(uid, @"^[\w.]{1,60}$")) continue;
                    string folder = Words(Parts(set, 1), 1).Replace('/', '\\').TrimEnd('\\'); if (folder.Length < 4 || folder[1] != ':') continue; List<Wire> now = Parts(all, 1, 2, 3, 4); byte[] own = Piece(now, 1), fill = Piece(now, 2), bring = Piece(now, 4); if (own == null) continue; List<Wire> o = Parts(own, 1, 2, 3); /* one of the others is a key, and stays where it is */ bool playable = Yes(o, 2), whole = Yes(o, 3); long total = 0, left = 0; if (bring != null) { List<Wire> u = Parts(bring, 4, 5); total = Count(u, 4); left = Count(u, 5); }
                    int doing = -1; if (work != null) { Wire a = One(Parts(work, 1), 1); doing = a == null ? 0 : (int)(long)a.Number; } /* 0 bringing, 1 bringing while it can be played, 2 repairing */ if (!Yes(o, 1) && !playable && left == 0 && doing < 0) continue; // it left this computer
                    Loads.Load x = new Loads.Load { Source = "Battle.net", App = uid, Folder = folder, Name = Path.GetFileName(folder) }; bool still = doing == 1 && fill != null && Yes(Parts(fill, 3), 3); if (left > 0 && total >= left) { x.Total = total; x.Got = total - left; x.Pace = moves(uid, x.Got); x.State = open && !still && (doing >= 0 || x.Pace >= 0) ? doing == 2 ? "check" : "down" : "pause"; if (x.State != "down") x.Pace = -1; }
                    else if (doing == 2) x.State = open ? "check" : "pause"; else if (!whole) x.State = playable ? "old" : open ? "part" : "pause"; l.Add(x);
                }
            }
            catch (InvalidDataException) { return null; } return l;
        }

        // ---- Ubisoft
        /// The note Ubisoft Connect leaves inside the folder of each game. null: not a note of this kind.
        internal static Loads.Load Ubisoft(byte[] b, bool open, Func<string, long, double> moves, string folder)
        {
            try
            {
                List<Wire> p = Parts(b, 1, 6, 10, 19, 22, 25); string has = Words(p, 1), next = Words(p, 10), name = Words(p, 22), version = Words(p, 25); if (has == "" && next == "") return null; Loads.Load x = new Loads.Load { Source = "Ubisoft", Folder = folder, Name = name != "" && name.Length < 120 ? name : Path.GetFileName(folder), Version = Regex.IsMatch(version, @"^[\w.\- ]{1,40}$") ? version : null };
                foreach (Wire w in p) if (w.Tag == 6) { if (w.Data == null) return null; List<Wire> c = Parts(w.Data, 2, 3); if (!Yes(c, 2)) continue; x.Pieces++; if (Yes(c, 3)) x.Here++; }
                if (has == "" || next != "" && next != has) x.State = moves(folder, x.Here) >= 0 && open ? "down" : open ? "part" : "pause"; else { if (Yes(p, 19)) x.State = "old"; x.Pieces = x.Here = 0; } return x;
            }
            catch (InvalidDataException) { return null; }
        }
        internal static byte[] Bytes(string file, long most) { try { using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { if (f.Length == 0 || f.Length > most) return null; byte[] b = new byte[(int)f.Length]; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; return n == b.Length ? b : null; } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        /// The games whose folder has a note, the ones Windows already knows and the ones that are only starting.
        internal static List<Loads.Load> Notes(IEnumerable<string> folders, string home, bool open, Func<string, long, double> moves)
        {
            List<string> all = new List<string>(folders); try { string g = home == null ? null : Path.Combine(home, "games"); if (g != null && Directory.Exists(g)) foreach (string d in Directory.GetDirectories(g)) if (!all.Exists(delegate(string x) { return Same(x, d); })) all.Add(d); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            List<Loads.Load> l = new List<Loads.Load>(); foreach (string d in all) { byte[] b = Bytes(Path.Combine(d, "uplay_install.state"), 8 << 20); Loads.Load x = b == null ? null : Ubisoft(b, open, moves, d.TrimEnd('\\')); if (x != null) l.Add(x); } return l;
        }
        static bool Same(string a, string b) { return a != null && b != null && string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        /// Puts what the store wrote on the line of each game, and adds the ones Windows does not list yet.
        internal static void Mark(List<Loads.Load> l, List<Loads.Load> seen, Predicate<string> there)
        {
            foreach (Loads.Load s in seen) { Loads.Load x = l.Find(delegate(Loads.Load y) { return y.Source == s.Source && (Same(y.Folder, s.Folder) || s.App != null && y.App == s.App); }); if (x == null) { if (there(s.Folder)) { s.Name = Library.Clean(s.Name); l.Add(s); } continue; } x.State = s.State; x.Got = s.Got; x.Total = s.Total; x.Pace = s.Pace; x.Pieces = s.Pieces; x.Here = s.Here; if (s.Version != null) x.Version = s.Version; }
        }
        static List<Loads.Load> blizzard; // the last whole list: the store may be writing it at this very moment
        internal static void Look(List<Loads.Load> l)
        {
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Battle.net\Agent\product.db"); if (File.Exists(file)) { byte[] b = Bytes(file, 16 << 20); List<Loads.Load> now = b == null ? null : Blizzard(b, Haul.Working("Battle.net"), Moves); if (now != null) blizzard = now; if (blizzard != null) Mark(l, blizzard.ConvertAll<Loads.Load>(delegate(Loads.Load x) { return x.Twin(); }), Directory.Exists); }
            string home = null; try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher")) if (k != null) home = Convert.ToString(k.GetValue("InstallDir") ?? "").Replace('/', '\\').TrimEnd('\\'); } catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } if (home == "") home = null;
            List<string> own = new List<string>(); foreach (Loads.Load x in l) if (x.Source == "Ubisoft" && x.Folder != null) own.Add(x.Folder); if (home != null || own.Count > 0) Mark(l, Notes(own, home, Haul.Working("Ubisoft"), Moves), Directory.Exists);
        }

        // ---- the cloud of Xbox
        /// The start of the name Windows gives to the folder of a game of Xbox. null when it does not say.
        internal static string Family(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null; byte[] b = Bytes(Path.Combine(folder, "MicrosoftGame.config"), 4 << 20); if (b == null) return null; Match m = Regex.Match(Encoding.UTF8.GetString(b), "<Identity\\b[^>]*\\bName\\s*=\\s*\"([A-Za-z0-9][A-Za-z0-9.\\-]{2,60})\"", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null;
        }
        static int Skip(BinaryReader r) { int n = r.ReadInt32(); if (n < 0 || n > 1024 || n * 2L > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException(); r.BaseStream.Seek(n * 2, SeekOrigin.Current); return n; }
        /// The table Windows keeps with the saves of a game: how many sets are in the cloud, how many changed after that, and how many it does not say. null: another shape.
        internal static int[] Sky(byte[] b)
        {
            try
            {
                using (MemoryStream m = new MemoryStream(b)) using (BinaryReader r = new BinaryReader(m))
                {
                    if (r.ReadInt32() != 14) return null; long n = r.ReadInt64(); if (n < 0 || n > 20000) return null; Skip(r); r.ReadInt64(); int whole = r.ReadInt32(); Skip(r); r.ReadInt64(); if (whole < 0 || whole > 3) return null; int[] c = new int[3];
                    for (long i = 0; i < n; i++) { Skip(r); Skip(r); Skip(r); r.ReadByte(); int s = r.ReadInt32(); if (s < 0 || s > 5 || r.ReadBytes(16).Length != 16) return null; r.ReadInt64(); r.ReadInt64(); if (r.ReadInt64() < 0) return null; if (s == 1) c[0]++; else if (s == 2 || s == 5) c[1]++; else if (s != 3) c[2]++; } if (whole != 3 && c[1] == 0) c[2]++; /* the sets say one thing and the table another */ return c;
                }
            }
            catch (EndOfStreamException) { return null; } catch (InvalidDataException) { return null; }
        }
        /// The answer about all the tables of one game, in words. null: it cannot be said from here.
        internal static string Told(IEnumerable<string> tables)
        {
            int there = 0, late = 0; foreach (string f in tables) { byte[] b = Bytes(f, 16 << 20); int[] c = b == null ? null : Sky(b); if (c == null || c[2] > 0) return null; there += c[0]; late += c[1]; }
            return late > 0 ? Lang.T("A nuvem do Xbox ainda não tem a última versão: ") + late + (late == 1 ? Lang.T(" conjunto de salvos mudou") : Lang.T(" conjuntos de salvos mudaram")) + Lang.T(" depois do último envio. Deixe o computador ligado e com internet até ela enviar.") : there > 0 ? Lang.T("A nuvem do Xbox já tem o que este jogo guarda nela, pelo que o Windows anotou neste computador.") : null;
        }
    }
}
