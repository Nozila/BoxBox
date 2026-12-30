using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BoxBox
{
    /// The memory inside a mouse of Logitech (HID++ 2.0, feature 0x8100), which goes on working with the program closed and in another
    /// computer. The layout is a fact taken from libratbag and Solaar, written again from zero. Nothing is written here by itself: only when
    /// the person asks. What was in each part is copied to a file before the first change, only the bytes that were chosen are touched, the
    /// sum at the end is checked before and after, and each part is read back.
    internal sealed class Onboard
    {
        readonly Func<int, byte[], byte[]> ask; internal int Format, Profiles, Buttons, Sectors, Size; Onboard(Func<int, byte[], byte[]> a) { ask = a; }
        internal const int Keys = 32, Others = 96, Lights = 208, Zones = 2, Zone = 11, End = 0xFFFF; internal string Trouble;
        /// null when this mouse has no memory of the kind that is known. ask: a function of the feature and its bytes.
        internal static Onboard Open(Func<int, byte[], byte[]> ask)
        {
            byte[] d = ask(0, new byte[0]); if (d == null) return null; Onboard o = new Onboard(ask); o.Format = d[1]; o.Profiles = d[3]; o.Buttons = Math.Min(16, (int)d[5]); o.Sectors = d[6]; o.Size = d[7] << 8 | d[8]; return d[0] == 1 && d[1] >= 1 && d[1] <= 5 && d[2] == 1 && o.Profiles >= 1 && o.Profiles <= 16 && o.Size >= 255 && o.Size <= 1024 && o.Sectors > o.Profiles ? o : null;
        }
        /// The sum of the maker: CCITT, from FFFF, over everything but the last two bytes.
        internal static int Sum(byte[] b) { int c = 0xFFFF; for (int i = 0; i < b.Length - 2; i++) { c ^= b[i] << 8; for (int k = 0; k < 8; k++) c = (c & 0x8000) != 0 ? c << 1 ^ 0x1021 : c << 1; c &= 0xFFFF; } return c; }
        internal static bool Whole(byte[] b) { return b != null && b.Length > 2 && Sum(b) == (b[b.Length - 2] << 8 | b[b.Length - 1]); }
        static void Seal(byte[] b) { int s = Sum(b); b[b.Length - 2] = (byte)(s >> 8); b[b.Length - 1] = (byte)s; }
        /// Sixteen bytes at a time; the last piece is asked from sixteen before the end, because the mouse refuses to go past it.
        internal byte[] Read(int sector)
        {
            byte[] all = new byte[Size]; for (int at = 0; at < Size; at += 16) { int from = Size - at < 16 ? Size - 16 : at; byte[] p = ask(5, new byte[] { (byte)(sector >> 8), (byte)sector, (byte)(from >> 8), (byte)from }); if (p == null) return null; Array.Copy(p, 0, all, from, 16); } return all;
        }
        /// Writes one part and reads it back. False when what came back is not what went.
        internal bool Put(int sector, byte[] b)
        {
            if (b.Length != Size || sector < 0 || sector >= Sectors || ask(6, new byte[] { (byte)(sector >> 8), (byte)sector, 0, 0, (byte)(Size >> 8), (byte)Size }) == null) return false; bool ok = true; for (int at = 0; at < Size && ok; at += 16) { byte[] p = new byte[16]; Array.Copy(b, at, p, 0, Math.Min(16, Size - at)); ok = ask(7, p) != null; } if (ask(8, new byte[0]) == null || !ok) return false; byte[] now = Read(sector); if (now == null) return false; for (int i = 0; i < Size; i++) if (now[i] != b[i]) return false; return true;
        }
        /// The profiles that the person has: number of the part and whether it is on. Empty when the list was never written.
        internal static List<KeyValuePair<int, bool>> List(byte[] d, int most) { List<KeyValuePair<int, bool>> l = new List<KeyValuePair<int, bool>>(); if (Whole(d)) for (int i = 0; i < most && i * 4 + 3 < d.Length - 2; i++) { int at = d[i * 4] << 8 | d[i * 4 + 1]; if (at == End) break; l.Add(new KeyValuePair<int, bool>(at, d[i * 4 + 2] != 0)); } return l; }
        /// The part in use now. A number from 0x100 up is the one that came from the factory, which cannot be written.
        internal int Current { get { byte[] p = ask(4, new byte[0]); return p == null ? -1 : p[0] << 8 | p[1]; } }

        // ---- a shortcut in the language of USB keyboards
        static readonly byte[] near = { 0, 0x29, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x2D, 0x2E, 0x2A, 0x2B, 0x14, 0x1A, 0x08, 0x15, 0x17, 0x1C, 0x18, 0x0C, 0x12, 0x13, 0x2F, 0x30, 0x28, 0xE0, 0x04, 0x16, 0x07, 0x09, 0x0A, 0x0B, 0x0D, 0x0E, 0x0F, 0x33, 0x34, 0x35, 0xE1, 0x31, 0x1D, 0x1B, 0x06, 0x19, 0x05, 0x11, 0x10, 0x36, 0x37, 0x38, 0xE5, 0x55, 0xE2, 0x2C, 0x39, 0x3A, 0x3B, 0x3C, 0x3D, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43, 0x53, 0x47, 0x5F, 0x60, 0x61, 0x56, 0x5C, 0x5D, 0x5E, 0x57, 0x59, 0x5A, 0x5B, 0x62, 0x63, 0, 0, 0x64, 0x44, 0x45 };
        static readonly int[] far = { 0x1C, 0x58, 0x1D, 0xE4, 0x35, 0x54, 0x37, 0x46, 0x38, 0xE6, 0x47, 0x4A, 0x48, 0x52, 0x49, 0x4B, 0x4B, 0x50, 0x4D, 0x4F, 0x4F, 0x4D, 0x50, 0x51, 0x51, 0x4E, 0x52, 0x49, 0x53, 0x4C, 0x5B, 0xE3, 0x5C, 0xE7, 0x5D, 0x65 };
        /// The number that a USB keyboard sends for a scan code of Windows; 0 when it is not known.
        internal static int Usage(int scan) { if ((scan & 0x1000) != 0) return 0; int s = scan & 0xFF; if ((scan & 0x100) == 0) return s < near.Length ? near[s] : s == 0x73 ? 0x87 : s == 0x7E ? 0x85 : 0; for (int i = 0; i < far.Length; i += 2) if (far[i] == s) return far[i + 1]; return 0; }
        internal static int Scan(int usage) { if (usage <= 0) return 0; for (int i = 1; i < near.Length; i++) if (near[i] == usage) return i; for (int i = 0; i < far.Length; i += 2) if (far[i + 1] == usage) return far[i] | 0x100; return usage == 0x87 ? 0x73 : usage == 0x85 ? 0x7E : 0; }

        // ---- the choices of the person inside a profile
        /// The four bytes of a button, or null when the memory of the mouse cannot do that.
        internal static byte[] Bind(Duty d)
        {
            switch (d.Kind)
            {
                case "key": { int u = d.Mode == 0 ? Usage(Doer.Place(d.Key & 255)) : 0, w = d.Key >> 8; /* Ctrl, Shift, Alt and Windows, in the order of USB */ return u == 0 ? null : new byte[] { 0x80, 2, (byte)(((w & 2) != 0 ? 1 : 0) | ((w & 4) != 0 ? 2 : 0) | ((w & 1) != 0 ? 4 : 0) | ((w & 8) != 0 ? 8 : 0)), (byte)u }; }
                case "click": return d.Mode == 0 ? Click(d.Key) : null; case "more": return new byte[] { 0x90, 3, 0, 0 }; case "less": return new byte[] { 0x90, 4, 0, 0 }; case "next": return new byte[] { 0x90, 5, 0, 0 }; case "aim": return new byte[] { 0x90, 7, 0, 0 }; case "shift": return new byte[] { 0x90, 0x0B, 0, 0 }; default: return null;
            }
        }
        static byte[] Click(int button) { int bit = 1 << button - 1; return new byte[] { 0x80, 1, (byte)(bit >> 8), (byte)bit }; }
        /// A macro as the mouse reads it: keys and buttons that go down and up, with the waits between them, in a part of its own. null when it does not fit or has something the mouse does not do.
        internal static byte[] Reel(List<Beat> l, int mode, int size)
        {
            List<byte> b = new List<byte>(); int was = 0; foreach (Beat x in l)
            {
                int wait = x.At - was; was = x.At; while (wait > 0) { int w = Math.Min(wait, 0xFFFF); b.Add(0x40); b.Add((byte)(w >> 8)); b.Add((byte)w); wait -= w; } if (x.Kind == Beat.Down || x.Kind == Beat.Up) { int u = Usage(x.A); if (u == 0) return null; bool with = u >= 0xE0; b.Add((byte)(x.Kind == Beat.Down ? 0x43 : 0x44)); b.Add(with ? (byte)(1 << u - 0xE0) : (byte)0); b.Add(with ? (byte)0 : (byte)u); }
                else if (x.Kind == Beat.Press || x.Kind == Beat.Loose) { int bit = 1 << x.A; b.Add((byte)(x.Kind == Beat.Press ? 0x41 : 0x42)); b.Add((byte)(bit >> 8)); b.Add((byte)bit); } else return null;
            }
            if (b.Count == 0) return null; if (mode == 1) b.Add(2); else if (mode == 2) b.Add(3); b.Add(0xFF); if (b.Count > size - 2) return null; byte[] all = new byte[size]; for (int i = 0; i < size; i++) all[i] = i < b.Count ? b[i] : (byte)0xFF; Seal(all); return all;
        }
        /// Puts the choices over a profile of the mouse. left: what stays with the program. page: gives a free part for a macro, or -1.
        internal static byte[] Over(byte[] profile, MouseSheet s, int buttons, Func<string, Tape> macro, Func<byte[], int> page, List<string> left)
        {
            byte[] p = (byte[])profile.Clone(); if (s.Rate >= 1 && s.Rate <= 8) p[0] = (byte)s.Rate; else if (s.Rate == 1000) p[0] = 1; else if (s.Rate > 1000) left.Add(Lang.T("a taxa de resposta")); List<int> l = new List<int>(s.Levels); if (l.Count == 0 && s.Dpi > 0) l.Add(s.Dpi);
            if (l.Count > 0) { int first = s.Levels.Count == 0 ? 0 : s.Start, aim = s.Aim > 0 ? l.IndexOf(s.Aim) : -1; if (s.Aim > 0 && aim < 0) { if (l.Count < 5) { l.Add(s.Aim); aim = l.Count - 1; } else left.Add(Lang.T("a sensibilidade de mira")); } p[1] = (byte)first; if (aim >= 0) p[2] = (byte)aim; else if (p[2] >= l.Count) p[2] = (byte)first; for (int i = 0; i < 5; i++) { int v = i < l.Count ? l[i] : 0; p[3 + i * 2] = (byte)v; p[4 + i * 2] = (byte)(v >> 8); } }
            int rest = s.Light.Rest * 60, slow = p[28] | p[29] << 8, off = p[30] | p[31] << 8; if (rest > 0) { if (slow > 0 && slow < 3600 && off > 0 && off <= 3600) { if (slow > rest) slow = rest; p[28] = (byte)slow; p[29] = (byte)(slow >> 8); p[30] = (byte)rest; p[31] = (byte)(rest >> 8); } else left.Add(Lang.T("o tempo até apagar")); }
            for (int i = 0; i < buttons; i++)
            {
                Duty d = s.For(i + 1); byte[] four = null; if (d != null) { if (d.Kind == "macro") { Tape t = macro(d.Text); byte[] reel = t == null ? null : Reel(t.Beats, d.Mode, profile.Length); int at = reel == null ? -1 : page(reel); if (at >= 0) four = new byte[] { 0, (byte)at, 0, 0 }; } else four = Bind(d); if (four == null) { left.Add(Lang.T("o botão ") + (i + 1)); continue; } }
                else if (s.Buttons != null && i < s.Buttons.Count && s.Buttons[i] != i + 1) four = s.Buttons[i] == 0 ? new byte[] { 0xFF, 0xFF, 0xFF, 0xFF } : Click(s.Buttons[i]); if (four != null) Array.Copy(four, 0, p, Keys + i * 4, 4);
            }
            // The second work of each button has a place of its own. One without it does the same as always, instead of nothing.
            if (s.Layered) for (int i = 0; i < buttons; i++)
            {
                Duty d; byte[] four = new byte[4]; Array.Copy(p, Keys + i * 4, four, 0, 4); if (s.Second.TryGetValue((i + 1).ToString(), out d)) { byte[] own = null; if (d.Kind == "macro") { Tape t = macro(d.Text); byte[] reel = t == null ? null : Reel(t.Beats, d.Mode, profile.Length); int at = reel == null ? -1 : page(reel); if (at >= 0) own = new byte[] { 0, (byte)at, 0, 0 }; } else own = Bind(d); if (own == null) left.Add(Lang.T("a segunda camada do botão ") + (i + 1)); else four = own; } Array.Copy(four, 0, p, Others + i * 4, 4);
            }
            if (s.Light.Mode != "") { bool known = true; for (int z = 0; z < Zones; z++) known &= Array.IndexOf(new byte[] { 0, 1, 2, 3, 4, 5, 0x0A, 0x0B, 0x0C }, p[Lights + z * Zone]) >= 0; if (!known) left.Add(Lang.T("a luz")); else for (int z = 0; z < Zones * 2; z++) Array.Copy(Glow(s.Light), 0, p, Lights + z * Zone, Zone); }
            Seal(p); return p;
        }
        static byte[] Glow(MouseLight l)
        {
            byte[] b = new byte[Zone]; Rgb c; if (!Rgb.TryHex(l.Color, out c)) c = new Rgb(); int per = l.Period; if (l.Mode == "fixed") { c = new Rgb(c.R * l.Strength / 100, c.G * l.Strength / 100, c.B * l.Strength / 100); b[0] = 1; } else if (l.Mode == "breath") { b[0] = 0x0A; b[4] = (byte)(per >> 8); b[5] = (byte)per; b[6] = (byte)l.Curve; b[7] = (byte)l.Strength; } else if (l.Mode == "cycle") { b[0] = 3; b[6] = (byte)(per >> 8); b[7] = (byte)per; b[8] = (byte)l.Strength; }
            if (l.Mode == "fixed" || l.Mode == "breath") { b[1] = (byte)c.Byte(0); b[2] = (byte)c.Byte(1); b[3] = (byte)c.Byte(2); } return b;
        }

        // ---- the copy of what was there
        static Dictionary<int, byte[]> Kept(string file) { Dictionary<int, byte[]> d = new Dictionary<int, byte[]>(); if (!File.Exists(file)) return d; foreach (string x in File.ReadAllLines(file)) { string[] p = x.Split('|'); int n; if (p.Length == 2 && int.TryParse(p[0], out n)) d[n] = Convert.FromBase64String(p[1]); } return d; }
        /// Keeps what a part had before anything was written there; the first copy is the one that stays. False when it could not be kept, and then nothing is written.
        bool Keep(string file, int sector, byte[] was) { try { if (Kept(file).ContainsKey(sector)) return true; Store.Put(file, Encoding.ASCII.GetBytes((File.Exists(file) ? File.ReadAllText(file) : "") + sector + "|" + Convert.ToBase64String(was) + "\r\n"), false); byte[] back; return Kept(file).TryGetValue(sector, out back) && back.Length == was.Length; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (FormatException) { return false; } }

        /// Writes the choices into the profile in use. left: what the mouse cannot do by itself. Null when it went well, or why not.
        internal string Save(MouseSheet s, Func<string, Tape> macro, string file, List<string> left)
        {
            string mute = Lang.T("O mouse parou de responder. Mexa nele e tente de novo."), hold = Lang.T("O Windows não me deixou guardar a cópia do que estava no mouse, então nada foi gravado."); byte[] list = Read(0); if (list == null) return mute; List<KeyValuePair<int, bool>> all = List(list, Profiles); int at = Current; if (at < 0) return mute; bool blank = all.Count == 0; if (blank) at = 1; else if (at >= 0x100 || !all.Exists(delegate(KeyValuePair<int, bool> x) { return x.Key == at; })) { KeyValuePair<int, bool> on = all.Find(delegate(KeyValuePair<int, bool> x) { return x.Value; }); at = on.Key > 0 ? on.Key : all[0].Key; }
            if (at < 1 || at >= Sectors) return Lang.T("Não reconheci a memória deste mouse, então nada foi gravado."); byte[] had = Read(at), from = had; if (had == null) return mute; try { byte[] first; if (Kept(file).TryGetValue(at, out first) && first.Length == Size && Whole(first)) from = first; } catch (IOException) { return hold; } catch (UnauthorizedAccessException) { return hold; } catch (FormatException) { return hold; } /* always over what the mouse had at first: a button that lost its work gets the old one back */ if (!Whole(from)) { from = Read(0x101); if (!Whole(from)) return Lang.T("Não reconheci a memória deste mouse, então nada foi gravado."); }
            // The parts that some profile already uses for its macros are not free. A part that cannot be read counts as taken.
            HashSet<int> taken = new HashSet<int> { 0 }; for (int i = 1; i <= Profiles; i++) taken.Add(i); foreach (KeyValuePair<int, bool> x in all) { taken.Add(x.Key); byte[] q = x.Key == at ? from : Read(x.Key); if (q == null) return mute; for (int i = 0; i < 32; i++) if (q[Keys + i * 4] == 0 && !(x.Key == at && i < 16 && s.For(i + 1) != null)) taken.Add(q[Keys + i * 4 + 1]); }
            List<KeyValuePair<int, byte[]>> reels = new List<KeyValuePair<int, byte[]>>(); byte[] want = Over(from, s, Buttons, macro, delegate(byte[] reel) { for (int n = Sectors - 1; n > Profiles; n--) if (taken.Add(n)) { reels.Add(new KeyValuePair<int, byte[]>(n, reel)); return n; } return -1; }, left);
            foreach (KeyValuePair<int, byte[]> r in reels) { byte[] was = Read(r.Key); if (was == null) return mute; if (!Keep(file, r.Key, was)) return hold; if (!Put(r.Key, r.Value)) { Give(file); return Lang.T("O mouse não guardou a macro. Devolvi o que ele tinha."); } }
            if (!Keep(file, at, had)) return hold; if (!Same(had, want) && !Put(at, want)) { Give(file); return Lang.T("O mouse não guardou as escolhas. Devolvi o que ele tinha."); }
            if (blank) { byte[] d = new byte[Size]; for (int i = 0; i < Size; i++) d[i] = 0xFF; d[0] = 0; d[1] = 1; d[2] = 1; d[3] = 0; Seal(d); if (!Keep(file, 0, list)) return hold; if (!Put(0, d)) { Give(file); return Lang.T("O mouse não guardou as escolhas. Devolvi o que ele tinha."); } } ask(3, new byte[] { 0, (byte)at }); return null;
        }
        static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        /// Gives back every part that was changed, the profile before the macros. The copy only goes away when all of it is back.
        internal bool Give(string file)
        {
            Dictionary<int, byte[]> d; try { d = Kept(file); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (FormatException) { return false; } List<int> order = new List<int>(d.Keys); order.Sort(); bool ok = true; foreach (int n in order) { byte[] now = d[n].Length == Size ? Read(n) : null; ok &= now != null && (Same(now, d[n]) || Put(n, d[n])); } if (ok) try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } return ok;
        }
    }
}
