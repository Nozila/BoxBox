using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// What is in one line of a video: how it was compressed and what a player has to know before the first piece. Setup is what the encoder says about itself: the parameter sets of H.264 and HEVC with their start codes, the sequence header of AV1, the two bytes of AAC.
    public sealed class Mp4Kind
    {
        public string Codec, Name = ""; public int Wide, High, Fps; public byte[] Setup; public bool Hdr; public bool Sound { get { return Codec == "mp4a"; } }
        public double[] Screen; // of the screen it was seen on, only for HDR: red, green, blue and white, each x and y, then the brightest and the darkest, in nits
        public static Mp4Kind Aac(string name) { Mp4Kind k = new Mp4Kind(); k.Codec = "mp4a"; k.Name = name; k.Setup = new byte[] { 0x11, 0x90 }; return k; } // AAC-LC, 48000 a second, two channels
    }

    /// One compressed picture or piece of sound inside a file. Times are in the scale of its line.
    public struct Mp4Bit { public long At, Where; public int For, Shift, Size; public short From; public bool Key; public long Seen { get { return At + Shift; } } }

    /// One line of a file. Entry is its description exactly as it is in the file, so that a copy never has to understand it.
    public sealed class Mp4Line
    {
        public int Id, Wide, High, Scale; public bool Sound, On = true; public string Codec = "", Name = ""; public byte[] Entry; public readonly List<Mp4Bit> Bits = new List<Mp4Bit>(); internal int UsualFor, UsualSize; internal uint UsualFlags;
        public double Sec(long t) { return t / (double)Scale; } public long Units(double s) { return (long)Math.Round(s * Scale); } public double Ends { get { return Bits.Count == 0 ? 0 : Sec(Bits[Bits.Count - 1].Seen + Bits[Bits.Count - 1].For); } }
        internal Mp4Line Like() { Mp4Line l = new Mp4Line(); l.Wide = Wide; l.High = High; l.Scale = Scale; l.Sound = Sound; l.On = On; l.Codec = Codec; l.Name = Name; l.Entry = Entry; return l; }
    }

    /// Writes numbers and boxes the way the format wants them: the biggest part first, and each box with its size in front.
    sealed class Mp4Pen
    {
        readonly MemoryStream m = new MemoryStream(); readonly Stack<long> open = new Stack<long>(); public long Length { get { return m.Length; } } public byte[] Done() { return m.ToArray(); }
        public Mp4Pen B(int v) { m.WriteByte((byte)v); return this; } public Mp4Pen S(int v) { return B(v >> 8).B(v); } public Mp4Pen I(long v) { return S((int)(v >> 16) & 0xFFFF).S((int)v & 0xFFFF); } public Mp4Pen L(long v) { return I(v >> 32 & 0xFFFFFFFF).I(v & 0xFFFFFFFF); }
        public Mp4Pen Raw(byte[] b) { m.Write(b, 0, b.Length); return this; } public Mp4Pen Text(string s) { return Raw(Encoding.UTF8.GetBytes(s)); } public Mp4Pen Zero(int n) { return Raw(new byte[n]); }
        public Mp4Pen Box(string type) { open.Push(m.Length); return I(0).Text(type); } public Mp4Pen Full(string type, int version, int flags) { return Box(type).I((long)version << 24 | (uint)flags); }
        public Mp4Pen End() { long at = open.Pop(), n = m.Length - at; At(at, n); return this; } public void At(long place, long v) { long was = m.Position; m.Position = place; I(v); m.Position = was; }
    }

    /// Reads them back. A file cut in the middle or made to deceive ends in InvalidDataException, never in memory that does not exist.
    sealed class Mp4Eye
    {
        readonly byte[] b; public int At; public readonly int End; public Mp4Eye(byte[] all, int from, int to) { b = all; At = from; End = to; if (from < 0 || to < from || to > all.Length) throw Bad(); }
        internal static InvalidDataException Bad() { return new InvalidDataException("mp4"); } void Need(long n) { if (n < 0 || At + n > End) throw Bad(); }
        public int B() { Need(1); return b[At++]; } public int S() { return B() << 8 | B(); } public uint U() { return (uint)S() << 16 | (uint)S(); } public int I() { return (int)U(); } public long L() { return (long)U() << 32 | U(); } public void Skip(long n) { Need(n); At += (int)n; } public byte[] Raw(int n) { Need(n); byte[] r = new byte[n]; Buffer.BlockCopy(b, At, r, 0, n); At += n; return r; } public string Text(int n) { return Encoding.UTF8.GetString(Raw(n)); }
        /// The number of things in a table that says it itself: never more than what is really there.
        public int Many(int each) { uint n = U(); if ((long)n * each > End - At) throw Bad(); return (int)n; }
        public bool Next(out string type, out Mp4Eye inside) { type = null; inside = null; if (End - At < 8) return false; int from = At; long n = U(); type = Encoding.ASCII.GetString(b, At, 4); At += 4; if (n == 1) n = L(); else if (n == 0) n = End - from; if (n < At - from || from + n > End) throw Bad(); inside = new Mp4Eye(b, At, (int)(from + n)); At = (int)(from + n); return true; }
        public Mp4Eye Find(string type) { int was = At; string t; Mp4Eye e; try { while (Next(out t, out e)) if (t == type) return e; return null; } finally { At = was; } }
    }

    /// Reads bit by bit what the encoders say about themselves.
    sealed class Mp4Bits
    {
        readonly byte[] b; int at; public Mp4Bits(byte[] b, int from) { this.b = b; at = from * 8; } public int Place { get { return at / 8; } }
        public uint N(int n) { uint v = 0; while (n-- > 0) { if (at / 8 >= b.Length) throw Mp4Eye.Bad(); v = v << 1 | (uint)(b[at / 8] >> (7 - at % 8) & 1); at++; } return v; } public void Skip(int n) { at += n; }
        public uint Ue() { int zeros = 0; while (N(1) == 0) if (++zeros > 31) throw Mp4Eye.Bad(); return zeros == 0 ? 0 : (1u << zeros) - 1 + N(zeros); }
    }

    /// Turns what an encoder gives into what the file keeps, and what it says about itself into the box each kind of video wants.
    static class Mp4Speech
    {
        /// Each unit between the marks 0 0 1. The numbers are made so that the mark never appears inside one.
        static IEnumerable<int[]> Units(byte[] b) { int from = -1; for (int i = 0; i + 2 < b.Length; i++) { if (b[i + 2] > 1) { i += 2; continue; } if (b[i] != 0 || b[i + 1] != 0 || b[i + 2] != 1) continue; if (from >= 0) yield return new int[] { from, Trim(b, from, i) }; from = i + 3; i += 2; } if (from >= 0) yield return new int[] { from, Trim(b, from, b.Length) }; }
        static int Trim(byte[] b, int from, int to) { while (to > from && b[to - 1] == 0) to--; return to; }
        static int Of(byte[] b, int at, bool hevc) { return hevc ? b[at] >> 1 & 63 : b[at] & 31; } static bool Header(int type, bool hevc) { return hevc ? type >= 32 && type <= 34 : type == 7 || type == 8; }
        /// The headers that are inside the pictures themselves, which some chips only tell with the first one.
        static List<byte[]> Headers(byte[] b, bool hevc) { List<byte[]> l = new List<byte[]>(); if (b == null) return l; foreach (int[] u in Units(b)) { if (u[1] <= u[0] || !Header(Of(b, u[0], hevc), hevc)) continue; byte[] h = new byte[u[1] - u[0]]; Buffer.BlockCopy(b, u[0], h, 0, h.Length); if (!l.Exists(delegate(byte[] o) { return Convert.ToBase64String(o) == Convert.ToBase64String(h); })) l.Add(h); } return l; }
        /// The size comes before each unit instead of the mark, and what is already in the description of the line leaves the picture.
        public static byte[] Pack(byte[] b, string codec)
        {
            if (codec == "mp4a") return b; if (codec == "av01") { using (MemoryStream m = new MemoryStream(b.Length)) { foreach (int[] o in Obus(b)) if (o[0] != 2 && o[0] != 15) m.Write(b, o[1], o[3] - o[1]); return m.ToArray(); } }
            bool hevc = codec == "hvc1"; using (MemoryStream m = new MemoryStream(b.Length + 16)) { foreach (int[] u in Units(b)) { int n = u[1] - u[0]; if (n == 0) continue; int type = Of(b, u[0], hevc); if (Header(type, hevc) || type == (hevc ? 35 : 9)) continue; m.WriteByte((byte)(n >> 24)); m.WriteByte((byte)(n >> 16)); m.WriteByte((byte)(n >> 8)); m.WriteByte((byte)n); m.Write(b, u[0], n); } return m.ToArray(); }
        }
        /// The units of AV1: kind, where it begins, where what is inside begins, where it ends.
        internal static IEnumerable<int[]> Obus(byte[] b) { int i = 0; while (i < b.Length) { int from = i, h = b[i++]; if ((h & 4) != 0) i++; long n = 0; if ((h & 2) != 0) { int k = 0; while (true) { if (i >= b.Length || k > 7) throw Mp4Eye.Bad(); int v = b[i++]; n |= (long)(v & 127) << 7 * k++; if (v < 128) break; } } else n = b.Length - i; if (n < 0 || i + n > b.Length) throw Mp4Eye.Bad(); yield return new int[] { h >> 3 & 15, from, i, (int)(i + n) }; i += (int)n; } }
        static byte[] Sequence(byte[] b) { if (b == null) return null; foreach (int[] o in Obus(b)) if (o[0] == 1) { int n = o[3] - o[2]; Mp4Pen p = new Mp4Pen(); p.B(b[o[1]] & 0x78 | 2); int left = n; do { p.B(left & 127 | (left > 127 ? 128 : 0)); left >>= 7; } while (left > 0); byte[] c = new byte[n]; Buffer.BlockCopy(b, o[2], c, 0, n); return p.Raw(c).Done(); } return null; }
        /// Without the extra byte that keeps the mark from appearing.
        static byte[] Plain(byte[] b) { MemoryStream m = new MemoryStream(); int zeros = 0; foreach (byte v in b) { if (zeros >= 2 && v == 3) { zeros = 0; continue; } zeros = v == 0 ? zeros + 1 : 0; m.WriteByte(v); } return m.ToArray(); }

        /// The description of a line. first: its first whole picture, as the encoder gave it. null when the encoder has not said enough yet.
        public static byte[] Entry(Mp4Kind k, byte[] first)
        {
            Mp4Pen p = new Mp4Pen(); if (k.Sound)
            {
                p.Box("mp4a").Zero(6).S(1).Zero(8).S(2).S(16).I(0).I(48000L << 16).Full("esds", 0, 0); int n = k.Setup.Length; p.B(3).B(23 + n).S(0).B(0).B(4).B(15 + n).B(0x40).B(0x15).B(0).S(0).I(192000).I(192000).B(5).B(n).Raw(k.Setup).B(6).B(1).B(2).End().End(); return p.Done(); // AAC, sound, how much a second
            }
            Mp4Pen own = new Mp4Pen(); if (k.Codec == "av01") { byte[] s = Sequence(first) ?? Sequence(k.Setup); if (s == null) return null; own.Box("av1C").Raw(Av1(s)).Raw(s).End(); } else { bool hevc = k.Codec == "hvc1"; List<byte[]> h = Headers(first, hevc); if (!Enough(h, hevc)) h = Headers(k.Setup, hevc); if (!Enough(h, hevc)) return null; own.Box(hevc ? "hvcC" : "avcC").Raw(hevc ? Hevc(h) : Avc(h)).End(); }
            p.Box(k.Codec).Zero(6).S(1).Zero(16).S(k.Wide).S(k.High).I(0x480000).I(0x480000).I(0).S(1).Zero(32).S(0x18).S(0xFFFF).Raw(own.Done()).Box("colr").Text("nclx").S(k.Hdr ? 9 : 1).S(k.Hdr ? 16 : 1).S(k.Hdr ? 9 : 1).B(0).End(); // BT.709, or BT.2020 with the curve PQ; 16 to 235 in both
            if (k.Hdr && k.Screen != null && k.Screen.Length == 10) { double[] c = k.Screen; p.Box("mdcv"); foreach (int i in new int[] { 2, 3, 4, 5, 0, 1, 6, 7 }) p.S((int)Math.Round(c[i] * 50000)); p.I((long)Math.Round(c[8] * 10000)).I((long)Math.Round(c[9] * 10000)).End(); } // green, blue, red
            return p.End().Done();
        }
        static bool Enough(List<byte[]> h, bool hevc) { bool s = false, p = false, v = !hevc; foreach (byte[] b in h) { int t = Of(b, 0, hevc); s |= t == (hevc ? 33 : 7); p |= t == (hevc ? 34 : 8); v |= t == 32; } return s && p && v; }
        static byte[] Avc(List<byte[]> h)
        {
            List<byte[]> s = h.FindAll(delegate(byte[] b) { return Of(b, 0, false) == 7; }), p = h.FindAll(delegate(byte[] b) { return Of(b, 0, false) == 8; }); if (s[0].Length < 4) throw Mp4Eye.Bad(); Mp4Pen o = new Mp4Pen(); o.B(1).B(s[0][1]).B(s[0][2]).B(s[0][3]).B(0xFF).B(0xE0 | s.Count); foreach (byte[] b in s) o.S(b.Length).Raw(b); o.B(p.Count); foreach (byte[] b in p) o.S(b.Length).Raw(b);
            int f = s[0][1]; if (f == 100 || f == 110 || f == 122 || f == 144) { Mp4Bits r = new Mp4Bits(Plain(s[0]), 4); r.Ue(); uint chroma = r.Ue(); if (chroma == 3) r.N(1); o.B(0xFC | (int)chroma).B(0xF8 | (int)r.Ue()).B(0xF8 | (int)r.Ue()).B(0); } return o.Done();
        }
        static byte[] Hevc(List<byte[]> h)
        {
            byte[] s = Plain(h.Find(delegate(byte[] b) { return Of(b, 0, true) == 33; })); Mp4Bits r = new Mp4Bits(s, 2); r.N(4); int subs = (int)r.N(3), nest = (int)r.N(1), at = r.Place; if (at + 12 > s.Length) throw Mp4Eye.Bad(); r.Skip(96); bool[] profile = new bool[8], level = new bool[8]; for (int i = 0; i < subs; i++) { profile[i] = r.N(1) == 1; level[i] = r.N(1) == 1; } if (subs > 0) r.Skip(2 * (8 - subs)); for (int i = 0; i < subs; i++) { if (profile[i]) r.Skip(88); if (level[i]) r.Skip(8); }
            r.Ue(); int chroma = (int)r.Ue(); if (chroma == 3) r.N(1); r.Ue(); r.Ue(); if (r.N(1) == 1) { r.Ue(); r.Ue(); r.Ue(); r.Ue(); } int light = (int)r.Ue(), color = (int)r.Ue(); Mp4Pen o = new Mp4Pen(); o.B(1); for (int i = 0; i < 12; i++) o.B(s[at + i]); o.S(0xF000).B(0xFC).B(0xFC | chroma).B(0xF8 | light).B(0xF8 | color).S(0).B(subs + 1 << 3 | nest << 2 | 3).B(3);
            foreach (int kind in new int[] { 32, 33, 34 }) { List<byte[]> l = h.FindAll(delegate(byte[] b) { return Of(b, 0, true) == kind; }); o.B(0x80 | kind).S(l.Count); foreach (byte[] b in l) o.S(b.Length).Raw(b); } return o.Done();
        }
        static byte[] Av1(byte[] obu)
        {
            int start = 0; foreach (int[] o in Obus(obu)) start = o[2]; Mp4Bits r = new Mp4Bits(obu, start); int profile = (int)r.N(3), level = 0, tier = 0; r.N(1); bool small = r.N(1) == 1; if (small) level = (int)r.N(5);
            else
            {
                bool model = false; int delay = 0; if (r.N(1) == 1) { r.Skip(64); if (r.N(1) == 1) r.Ue(); /* the same way of writing a number, one less */ model = r.N(1) == 1; if (model) { delay = (int)r.N(5) + 1; r.Skip(42); } } bool show = r.N(1) == 1; int many = (int)r.N(5) + 1; for (int i = 0; i < many; i++) { r.Skip(12); int l = (int)r.N(5), t = l > 7 ? (int)r.N(1) : 0; if (i == 0) { level = l; tier = t; } if (model && r.N(1) == 1) r.Skip(2 * delay + 1); if (show && r.N(1) == 1) r.Skip(4); }
            }
            int w = (int)r.N(4) + 1, h = (int)r.N(4) + 1; r.Skip(w + h); if (!small && r.N(1) == 1) r.Skip(7); r.Skip(3); if (!small) { r.Skip(4); bool order = r.N(1) == 1; if (order) r.Skip(2); bool tools = r.N(1) == 1 || r.N(1) == 1; if (tools && r.N(1) == 0) r.Skip(1); if (order) r.Skip(3); } r.Skip(3);
            int deep = (int)r.N(1), twelve = profile == 2 && deep == 1 ? (int)r.N(1) : 0, gray = profile == 1 ? 0 : (int)r.N(1), a = 2, b = 2, c = 2, x = 1, y = 1, place = 0; if (r.N(1) == 1) { a = (int)r.N(8); b = (int)r.N(8); c = (int)r.N(8); } if (gray == 0) { if (a == 1 && b == 13 && c == 0) x = y = 0; else { r.N(1); if (profile == 1) x = y = 0; else if (profile == 2) { if (twelve == 1) { x = (int)r.N(1); y = x == 1 ? (int)r.N(1) : 0; } else y = 0; } if (x == 1 && y == 1) place = (int)r.N(2); } }
            return new byte[] { 0x81, (byte)(profile << 5 | level), (byte)(tier << 7 | deep << 6 | twelve << 5 | gray << 4 | x << 3 | y << 2 | place), 0 };
        }
    }

    /// A film as it is in a file: what lines it has and where each piece is. Reads the ones made here, the ones of Windows and the ones that were being written when the power went.
    public sealed class Mp4Movie
    {
        public readonly List<Mp4Line> Lines = new List<Mp4Line>(); public bool Ready, Parts; internal long Reserve = -1, Good; // Ready: it has its index; Reserve: the room this program leaves for closing the file without writing it again; Good: until where what is there is whole
        public Mp4Line Picture { get { return Lines.Find(delegate(Mp4Line l) { return !l.Sound; }); } } public double Seconds { get { double s = 0; foreach (Mp4Line l in Lines) s = Math.Max(s, l.Ends); return s; } }
        public static Mp4Movie Read(string file) { using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16)) return Read(s); }
        public static Mp4Movie Read(Stream s)
        {
            Mp4Movie m = new Mp4Movie(); long at = 0, all = s.Length; byte[] h = new byte[16]; bool first = true; while (at + 8 <= all)
            {
                Fill(s, at, h, 8); long n = Num(h, 0, 4); string type = Encoding.ASCII.GetString(h, 4, 4); int head = 8; if (n == 1) { if (at + 16 > all) break; Fill(s, at, h, 16); n = Num(h, 8, 8); head = 16; } else if (n == 0) n = all - at; if (n < head) break; if (first && type != "ftyp") throw Mp4Eye.Bad(); first = false; if (type == "free" && n == 16 && m.Lines.Count == 0) m.Reserve = at; else if (type == "moof" || type == "moov") { if (at + n > all || type == "moov" && m.Lines.Count > 0) break; if (n > 1 << 28) throw Mp4Eye.Bad(); byte[] b = new byte[n - head]; Fill(s, at + head, b, b.Length); if (type == "moov") m.Index(new Mp4Eye(b, 0, b.Length)); else { m.Parts = true; m.Part(new Mp4Eye(b, 0, b.Length), at, all); } }
                m.Good = Math.Min(all, at + n); at += n;
            }
            if (m.Lines.Count == 0) throw Mp4Eye.Bad(); if (!m.Ready) m.Even(); return m;
        }
        static void Fill(Stream s, long at, byte[] b, int n) { s.Position = at; int k = 0, r; while (k < n && (r = s.Read(b, k, n - k)) > 0) k += r; if (k < n) throw Mp4Eye.Bad(); } static long Num(byte[] b, int at, int n) { long v = 0; for (int i = 0; i < n; i++) v = v << 8 | b[at + i]; return v; }
        /// The first pieces of each line begin at zero of the film, whatever the encoder counted from.
        void Even() { double zero = double.MaxValue; foreach (Mp4Line l in Lines) if (l.Bits.Count > 0) zero = Math.Min(zero, l.Sec(l.Bits[0].Seen)); if (zero == double.MaxValue || zero == 0) return; foreach (Mp4Line l in Lines) Move(l, -l.Units(zero)); }
        internal static void Move(Mp4Line l, long by) { if (by != 0) for (int i = 0; i < l.Bits.Count; i++) { Mp4Bit b = l.Bits[i]; b.At += by; l.Bits[i] = b; } }
        void Index(Mp4Eye moov)
        {
            string t; Mp4Eye e; uint scale = 1000; Mp4Eye mvhd = moov.Find("mvhd"); if (mvhd != null) { int v = mvhd.B(); mvhd.Skip(3 + (v == 1 ? 16 : 8)); scale = Math.Max(1, mvhd.U()); } while (moov.Next(out t, out e)) if (t == "trak") Track(e, scale); else if (t == "mvex") { string k; Mp4Eye x; while (e.Next(out k, out x)) if (k == "trex") { x.Skip(4); int id = x.I(); x.Skip(4); Mp4Line l = Lines.Find(delegate(Mp4Line o) { return o.Id == id; }); int d = x.I(), z = x.I(); uint f = x.U(); if (l != null) { l.UsualFor = d; l.UsualSize = z; l.UsualFlags = f; } } }
            foreach (Mp4Line l in Lines) if (l.Bits.Count > 0) Ready = true;
        }
        void Track(Mp4Eye trak, uint movie)
        {
            Mp4Line l = new Mp4Line(); Mp4Eye e = trak.Find("tkhd"), mdia = trak.Find("mdia"); if (e == null || mdia == null) return; int v = e.B(), flags = e.B() << 16 | e.S(); l.On = (flags & 1) != 0; e.Skip(v == 1 ? 16 : 8); l.Id = e.I(); Mp4Eye mdhd = mdia.Find("mdhd"), hdlr = mdia.Find("hdlr"), minf = mdia.Find("minf"); if (mdhd == null || hdlr == null || minf == null) return; v = mdhd.B(); mdhd.Skip(3 + (v == 1 ? 16 : 8)); l.Scale = mdhd.I(); if (l.Scale <= 0) return; hdlr.Skip(8); string kind = hdlr.Text(4); if (kind != "vide" && kind != "soun") return; l.Sound = kind == "soun"; hdlr.Skip(12); l.Name = hdlr.Text(hdlr.End - hdlr.At).TrimEnd('\0');
            Mp4Eye stbl = minf.Find("stbl"), stsd = stbl == null ? null : stbl.Find("stsd"); if (stsd == null) return; stsd.Skip(8); int from = stsd.At; string codec; Mp4Eye inside; if (!stsd.Next(out codec, out inside)) return; int to = stsd.At; stsd.At = from; l.Entry = stsd.Raw(to - from); l.Codec = codec; if (!l.Sound) { inside.Skip(24); l.Wide = inside.S(); l.High = inside.S(); }
            Table(stbl, l); long lead = 0; Mp4Eye edts = trak.Find("edts"), elst = edts == null ? null : edts.Find("elst"); if (elst != null) { v = elst.B(); elst.Skip(3); int n = elst.Many(v == 1 ? 20 : 12); for (int i = 0; i < n; i++) { long lasts = v == 1 ? elst.L() : elst.U(), begins = v == 1 ? elst.L() : elst.I(); elst.Skip(4); if (begins < 0) lead += (long)((double)lasts * l.Scale / movie); else { lead -= begins; break; } } } Move(l, lead); Lines.Add(l);
        }
        static void Table(Mp4Eye stbl, Mp4Line l)
        {
            Mp4Eye stsz = stbl.Find("stsz"), stsc = stbl.Find("stsc"), stts = stbl.Find("stts"), where = stbl.Find("stco") ?? stbl.Find("co64"), stss = stbl.Find("stss"), ctts = stbl.Find("ctts"); if (stsz == null || stsc == null || stts == null || where == null) return; bool wide = stbl.Find("stco") == null; stsz.Skip(4); int same = stsz.I(), n; if (same == 0) n = stsz.Many(4); else { uint u = stsz.U(); if (u > 50000000) throw Mp4Eye.Bad(); n = (int)u; } if (n == 0) return;
            Mp4Bit[] b = new Mp4Bit[n]; for (int i = 0; i < n; i++) { b[i].Size = same == 0 ? stsz.I() : same; if (b[i].Size < 0) throw Mp4Eye.Bad(); b[i].Key = stss == null; } if (stss != null) { stss.Skip(4); int k = stss.Many(4); while (k-- > 0) { int i = stss.I() - 1; if (i >= 0 && i < n) b[i].Key = true; } }
            stts.Skip(4); long at = 0; int p = 0, runs = stts.Many(8); while (runs-- > 0) { uint many = stts.U(); int each = stts.I(); while (many-- > 0 && p < n) { b[p].At = at; b[p++].For = each; at += each; } } if (p < n) throw Mp4Eye.Bad(); if (ctts != null) { ctts.Skip(4); p = 0; runs = ctts.Many(8); while (runs-- > 0) { uint many = ctts.U(); int by = ctts.I(); while (many-- > 0 && p < n) b[p++].Shift = by; } }
            where.Skip(4); int chunks = where.Many(wide ? 8 : 4); stsc.Skip(4); int rules = stsc.Many(12), next = rules > 0 ? stsc.I() : int.MaxValue, per = 0, seen = 0; p = 0; for (int c = 1; c <= chunks && p < n; c++) { if (c >= next) { per = stsc.I(); stsc.Skip(4); next = ++seen < rules ? stsc.I() : int.MaxValue; } long place = wide ? where.L() : where.U(); for (int i = 0; i < per && p < n; i++) { b[p].Where = place; place += b[p++].Size; } } if (p < n) throw Mp4Eye.Bad(); l.Bits.AddRange(b);
        }
        /// One of the parts that stand alone.
        internal void Part(Mp4Eye moof, long start, long all)
        {
            string t; Mp4Eye f; while (moof.Next(out t, out f))
            {
                if (t != "traf") continue; Mp4Eye h = f.Find("tfhd"), d = f.Find("tfdt"); if (h == null) continue; int flags = h.I() & 0xFFFFFF, id = h.I(); Mp4Line l = Lines.Find(delegate(Mp4Line o) { return o.Id == id; }); if (l == null) continue; long from = (flags & 1) != 0 ? h.L() : start; if ((flags & 2) != 0) h.Skip(4); int each = (flags & 8) != 0 ? h.I() : l.UsualFor, size = (flags & 16) != 0 ? h.I() : l.UsualSize; uint mark = (flags & 32) != 0 ? h.U() : l.UsualFlags; long at = l.Bits.Count == 0 ? 0 : l.Bits[l.Bits.Count - 1].At + l.Bits[l.Bits.Count - 1].For, place = from; if (d != null) { int v = d.B(); d.Skip(3); at = v == 1 ? d.L() : d.U(); }
                string k; Mp4Eye r; while (f.Next(out k, out r))
                {
                    if (k != "trun") continue; int v = r.B(), w = r.B() << 16 | r.S(); int one = ((w & 0x100) != 0 ? 4 : 0) + ((w & 0x200) != 0 ? 4 : 0) + ((w & 0x400) != 0 ? 4 : 0) + ((w & 0x800) != 0 ? 4 : 0); uint many = r.U(); if ((w & 1) != 0) place = from + r.I(); uint begin = (w & 4) != 0 ? r.U() : mark; if (many > 1000000 || (long)many * one > r.End - r.At) throw Mp4Eye.Bad();
                    for (int i = 0; i < many; i++) { Mp4Bit b = new Mp4Bit(); b.At = at; b.For = (w & 0x100) != 0 ? r.I() : each; b.Size = (w & 0x200) != 0 ? r.I() : size; uint s = (w & 0x400) != 0 ? r.U() : i == 0 ? begin : mark; if ((w & 0x800) != 0) b.Shift = r.I(); b.Key = l.Sound || (s & 0x10000) == 0; b.Where = place; if (b.Size < 0) throw Mp4Eye.Bad(); place += b.Size; at += b.For; if (place <= all) l.Bits.Add(b); } // what was not written yet when the power went stays out
                }
            }
        }
    }

    /// The parts of the format that every file made here has.
    static class Mp4
    {
        internal const int Movie = 10000;
        internal static byte[] Top(string codec) { return new Mp4Pen().Box("ftyp").Text("isom").I(0x200).Text("isom").Text("iso6").Text("mp42").Text(codec == "mp4a" ? "mp41" : codec).End().Done(); }
        /// The index. Without pieces it is the beginning of a file made of parts.
        internal static byte[] Moov(List<Mp4Line> lines, long shift, bool parts)
        {
            Mp4Pen p = new Mp4Pen(); double all = 0, zero = double.MaxValue; foreach (Mp4Line l in lines) if (l.Bits.Count > 0) { zero = Math.Min(zero, l.Sec(Early(l))); all = Math.Max(all, l.Ends); } if (zero == double.MaxValue) zero = 0; long lasts = (long)Math.Round((all - zero) * Movie); p.Box("moov").Full("mvhd", 0, 0).I(0).I(0).I(Movie).I(lasts).I(0x10000).S(0x100).Zero(10); Square(p).Zero(24).I(lines.Count + 1).End(); bool loud = false; int id = 0;
            foreach (Mp4Line l in lines)
            {
                id++; bool on = !l.Sound || !loud; if (l.Sound) loud = true; /* players play every line that is on at the same time, so only the mixed one is; the others are there to be chosen */ long begins = l.Bits.Count == 0 ? 0 : l.Bits[0].At, early = Early(l), body = l.Bits.Count == 0 ? 0 : l.Bits[l.Bits.Count - 1].At + l.Bits[l.Bits.Count - 1].For - begins, empty = l.Bits.Count == 0 ? 0 : (long)Math.Round((l.Sec(early) - zero) * Movie), mine = (long)Math.Round(l.Sec(body - (early - begins)) * Movie);
                p.Box("trak").Full("tkhd", 0, on ? 3 : 2).I(0).I(0).I(id).I(0).I(empty + mine).Zero(8).S(0).S(l.Sound ? 1 : 0).S(l.Sound ? 0x100 : 0).S(0); Square(p).I((long)l.Wide << 16).I((long)l.High << 16).End(); if (empty > 0 || early != begins) { p.Box("edts").Full("elst", 0, 0).I(empty > 0 ? 2 : 1); if (empty > 0) p.I(empty).I(-1).I(0x10000); p.I(mine).I(early - begins).I(0x10000).End().End(); }
                p.Box("mdia").Full("mdhd", body > uint.MaxValue ? 1 : 0, 0); if (body > uint.MaxValue) p.L(0).L(0).I(l.Scale).L(body); else p.I(0).I(0).I(l.Scale).I(body); p.S(0x55C4).S(0).End().Full("hdlr", 0, 0).I(0).Text(l.Sound ? "soun" : "vide").Zero(12).Text(l.Name).B(0).End().Box("minf"); if (l.Sound) p.Full("smhd", 0, 0).I(0).End(); else p.Full("vmhd", 0, 1).Zero(8).End(); p.Box("dinf").Full("dref", 0, 0).I(1).Full("url ", 0, 1).End().End().End().Box("stbl").Full("stsd", 0, 0).I(1).Raw(l.Entry).End(); Tables(p, l, shift); p.End().End().End(); // the language is not said
                if (l.Name != "") p.Box("udta").Box("name").Text(l.Name).End().End(); p.End();
            }
            if (parts) { p.Box("mvex"); for (int i = 1; i <= lines.Count; i++) p.Full("trex", 0, 0).I(i).I(1).I(0).I(0).I(0).End(); p.End(); } return p.End().Done();
        }
        static long Early(Mp4Line l) { long e = long.MaxValue; for (int i = 0; i < l.Bits.Count && i < 32; i++) e = Math.Min(e, l.Bits[i].Seen); return e == long.MaxValue ? 0 : e; }
        static Mp4Pen Square(Mp4Pen p) { return p.I(0x10000).Zero(12).I(0x10000).Zero(12).I(0x40000000); }
        static void Tables(Mp4Pen p, Mp4Line l, long shift)
        {
            List<Mp4Bit> b = l.Bits; List<long[]> runs = new List<long[]>(); for (int i = 0; i < b.Count; i++) { long d = i + 1 < b.Count ? b[i + 1].At - b[i].At : b[i].For; if (runs.Count > 0 && runs[runs.Count - 1][1] == d) runs[runs.Count - 1][0]++; else runs.Add(new long[] { 1, d }); } p.Full("stts", 0, 0).I(runs.Count); foreach (long[] r in runs) p.I(r[0]).I(r[1]); p.End();
            if (b.Exists(delegate(Mp4Bit x) { return x.Shift != 0; })) { runs.Clear(); bool below = false; foreach (Mp4Bit x in b) { below |= x.Shift < 0; if (runs.Count > 0 && runs[runs.Count - 1][1] == x.Shift) runs[runs.Count - 1][0]++; else runs.Add(new long[] { 1, x.Shift }); } p.Full("ctts", below ? 1 : 0, 0).I(runs.Count); foreach (long[] r in runs) p.I(r[0]).I(r[1]); p.End(); }
            if (!l.Sound && b.Exists(delegate(Mp4Bit x) { return !x.Key; })) { List<int> keys = new List<int>(); for (int i = 0; i < b.Count; i++) if (b[i].Key) keys.Add(i + 1); p.Full("stss", 0, 0).I(keys.Count); foreach (int k in keys) p.I(k); p.End(); }
            List<long> at = new List<long>(); runs.Clear(); long per = 0, until = -1; for (int i = 0; i < b.Count; i++) { if (b[i].Where != until) { if (at.Count > 0) Chunk(runs, at.Count, per); at.Add(b[i].Where + shift); per = 0; } per++; until = b[i].Where + b[i].Size; } if (at.Count > 0) Chunk(runs, at.Count, per); p.Full("stsc", 0, 0).I(runs.Count); foreach (long[] r in runs) p.I(r[0]).I(r[1]).I(1); p.End(); p.Full("stsz", 0, 0).I(0).I(b.Count); foreach (Mp4Bit x in b) p.I(x.Size); p.End(); bool far = at.Exists(delegate(long x) { return x > uint.MaxValue; }); p.Full(far ? "co64" : "stco", 0, 0).I(at.Count); foreach (long x in at) if (far) p.L(x); else p.I(x); p.End();
        }
        static void Chunk(List<long[]> runs, long number, long per) { if (runs.Count == 0 || runs[runs.Count - 1][1] != per) runs.Add(new long[] { number, per }); }

        /// Writes the index at the end and turns the room left at the beginning into the start of one big piece of data that covers the parts. Until the last sixteen bytes the file is still the one made of parts, and so it plays whenever the power goes.
        internal static void Close(FileStream s, Mp4Movie m, long good) { byte[] index = Moov(m.Lines, 0, false); s.SetLength(good); s.Position = good; s.Write(index, 0, index.Length); s.Flush(true); byte[] head = new Mp4Pen().I(1).Text("mdat").L(good - m.Reserve).Done(); s.Position = m.Reserve; s.Write(head, 0, 16); s.Flush(true); }
        /// A file that was being written when the computer or the program went off gets its index. False when it is not one of this kind, or has nothing in it.
        public static bool Mend(string file) { using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None, 1 << 16)) { Mp4Movie m; try { m = Mp4Movie.Read(s); } catch (InvalidDataException) { return false; } if (m.Ready || m.Reserve < 0 || m.Picture == null || m.Picture.Bits.Count == 0) return false; Close(s, m, m.Good); return true; } }

        // ---- cutting and joining, without compressing again
        /// The whole pictures where a cut can begin, in seconds.
        public static List<double> Doors(Mp4Movie m) { List<double> l = new List<double>(); Mp4Line p = m.Picture; if (p != null) foreach (Mp4Bit b in p.Bits) if (b.Key) l.Add(Math.Max(0, p.Sec(b.Seen))); return l; }
        /// From the last whole picture until that moment, to exactly the end asked. What was before does not go in the new file, not even hidden.
        public static List<Mp4Line> Cut(Mp4Movie m, double from, double to)
        {
            Mp4Line p = m.Picture; if (p == null || p.Bits.Count == 0) throw Mp4Eye.Bad(); long a = p.Units(from) + 1, b = p.Units(to); int k = 0; for (int i = 0; i < p.Bits.Count; i++) if (p.Bits[i].Key && p.Bits[i].Seen <= a) k = i; double begin = p.Sec(p.Bits[k].Seen), end = begin; List<Mp4Line> l = new List<Mp4Line>(); Mp4Line n = p.Like(); for (int i = k; i < p.Bits.Count; i++) { Mp4Bit x = p.Bits[i]; if (x.Seen >= b && (x.Shift <= 0 || x.At >= b) && n.Bits.Count > 0) break; n.Bits.Add(x); end = Math.Max(end, p.Sec(x.Seen + x.For)); } Mp4Movie.Move(n, -p.Bits[k].Seen); l.Add(n);
            foreach (Mp4Line o in m.Lines) { if (o == p || !o.Sound) continue; n = o.Like(); foreach (Mp4Bit x in o.Bits) if (o.Sec(x.At) >= begin && o.Sec(x.At + x.For) <= end + .001) n.Bits.Add(x); Mp4Movie.Move(n, -o.Units(begin)); if (n.Bits.Count > 0) l.Add(n); } return l;
        }
        static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        /// Can these go one after the other without compressing again? They need the same way of compressing, the same size and the same headers.
        public static bool Alike(IList<Mp4Movie> all) { Mp4Line a = all[0].Picture; byte[] sound = null; foreach (Mp4Movie m in all) { Mp4Line b = m.Picture; if (a == null || b == null || b.Bits.Count == 0 || a.Codec != b.Codec || !Same(a.Entry, b.Entry)) return false; foreach (Mp4Line l in m.Lines) if (l.Sound) { if (l.Scale != 48000 || sound != null && !Same(sound, l.Entry)) return false; sound = l.Entry; } } return true; }
        /// One after the other. The lines of sound are matched by name; where a film does not have one, or it ends before the picture, quiet is put in its place, already compressed.
        public static List<Mp4Line> Join(IList<Mp4Movie> all, byte[] quiet, out int filled)
        {
            filled = 0; List<Mp4Line> l = new List<Mp4Line>(); Mp4Line first = all[0].Picture, eyes = first.Like(); l.Add(eyes); Dictionary<string, Mp4Line> sounds = new Dictionary<string, Mp4Line>(); foreach (Mp4Movie m in all) { int n = 0; foreach (Mp4Line o in m.Lines) if (o.Sound) { string k = Name(o, n++); if (!sounds.ContainsKey(k)) { Mp4Line s = o.Like(); sounds[k] = s; l.Add(s); } } } double at = 0;
            for (int f = 0; f < all.Count; f++)
            {
                Mp4Line p = all[f].Picture; long zero = p.Bits[0].Seen; double ends = at; foreach (Mp4Bit b in p.Bits) { Mp4Bit x = b; x.At = eyes.Units(at + p.Sec(b.At - zero)); x.For = (int)(eyes.Units(at + p.Sec(b.At + b.For - zero)) - x.At); x.Shift = (int)eyes.Units(p.Sec(b.Shift)); x.From = (short)f; eyes.Bits.Add(x); ends = Math.Max(ends, eyes.Sec(x.Seen + x.For)); } double start = p.Sec(zero); int n = 0; List<string> had = new List<string>();
                foreach (Mp4Line o in all[f].Lines) if (o.Sound) { string k = Name(o, n++); if (had.Contains(k)) continue; had.Add(k); Mp4Line s = sounds[k]; Hush(s, at, quiet, ref filled); foreach (Mp4Bit b in o.Bits) { Mp4Bit x = b; x.From = (short)f; x.At = s.Units(at + o.Sec(b.At) - start); long last = s.Bits.Count == 0 ? 0 : s.Bits[s.Bits.Count - 1].At + s.Bits[s.Bits.Count - 1].For; if (x.At < last - s.Scale / 200 || x.At < 0 || s.Sec(x.At + x.For) > ends + .03) continue; x.At = Math.Max(x.At, last); s.Bits.Add(x); } } at = ends;
            }
            foreach (Mp4Line s in sounds.Values) Hush(s, at, quiet, ref filled); return l;
        }
        static string Name(Mp4Line l, int n) { return n == 0 ? "1" : l.Name == "" ? "#" + n : l.Name; } // the first is always the one everybody hears
        static void Hush(Mp4Line s, double until, byte[] quiet, ref int filled) { if (quiet == null) return; long at = s.Bits.Count == 0 ? 0 : s.Bits[s.Bits.Count - 1].At + s.Bits[s.Bits.Count - 1].For, to = s.Units(until); if (to - at > s.Scale / 2) filled++; while (at + 1024 <= to) { Mp4Bit q = new Mp4Bit(); q.At = at; q.For = 1024; q.Size = quiet.Length; q.From = -1; q.Key = true; s.Bits.Add(q); at += 1024; } }

        /// Writes a film from pieces of others, with the index in front, so that it begins to play while it is still being sent. step: how much is done, from 0 to 1; answering false gives up. Nothing is left behind when it does not end.
        public static bool Save(string to, List<Mp4Line> lines, IList<string> from, byte[] quiet, Func<double, bool> step)
        {
            List<Mp4Line> l = new List<Mp4Line>(); List<Mp4Bit> order = new List<Mp4Bit>(); int[] next = new int[lines.Count]; long at = 0; foreach (Mp4Line x in lines) l.Add(x.Like()); while (true) { int who = -1; double when = double.MaxValue; for (int i = 0; i < lines.Count; i++) if (next[i] < lines[i].Bits.Count) { double t = lines[i].Sec(lines[i].Bits[next[i]].At); if (t < when) { when = t; who = i; } } if (who < 0) break; Mp4Line a = lines[who]; while (next[who] < a.Bits.Count && a.Sec(a.Bits[next[who]].At) < when + .5) { Mp4Bit b = a.Bits[next[who]++]; order.Add(b); b.Where = at; at += b.Size; l[who].Bits.Add(b); } }
            byte[] top = Top(l[0].Codec), index; long all = at, shift = 0; int head = all + 8 > uint.MaxValue ? 16 : 8; while (true) { index = Moov(l, shift, false); long real = top.Length + index.Length + head; if (real == shift) break; shift = real; } /* the size of the index only grows once, when the places stop fitting in four bytes */ string half = to + ".fazendo"; bool ok = false; FileStream[] open = new FileStream[from.Count]; try
            {
                using (FileStream o = new FileStream(half, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)) { o.Write(top, 0, top.Length); o.Write(index, 0, index.Length); byte[] h = head == 8 ? new Mp4Pen().I(all + 8).Text("mdat").Done() : new Mp4Pen().I(1).Text("mdat").L(all + 16).Done(); o.Write(h, 0, h.Length); byte[] buffer = new byte[1 << 20]; long done = 0, told = 0; foreach (Mp4Bit b in order) { if (b.From < 0) { o.Write(quiet, 0, quiet.Length); done += quiet.Length; continue; } FileStream s = open[b.From] ?? (open[b.From] = new FileStream(from[b.From], FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20)); if (s.Position != b.Where) s.Position = b.Where; int left = b.Size, r; while (left > 0) { r = s.Read(buffer, 0, Math.Min(left, buffer.Length)); if (r <= 0) throw Mp4Eye.Bad(); o.Write(buffer, 0, r); left -= r; } done += b.Size; if (step != null && done - told > 1 << 24) { told = done; if (!step(done / (double)Math.Max(1, all))) return false; } } o.Flush(true); }
                File.Move(half, to); ok = true; return true;
            }
            finally { foreach (FileStream s in open) if (s != null) s.Dispose(); if (!ok) try { File.Delete(half); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
    }

    /// The file being recorded. Each second leaves as a part that stands alone, so a power cut takes only the last one. The disk works on a thread of its own: when it is slow, the game and the pictures do not wait for it.
    public sealed class Mp4Film : IFilm
    {
        sealed class Piece { public Packet P; public byte[] Data; public long At, Seen; }
        readonly FileStream s; readonly Mp4Kind[] kinds; readonly List<Mp4Line> lines = new List<Mp4Line>(); List<Piece>[] now; readonly Queue<byte[][]> wait = new Queue<byte[][]>(); readonly Thread hand; readonly bool growing; readonly List<KeyValuePair<long, byte[]>> parts = new List<KeyValuePair<long, byte[]>>(); /* only the little index of each part: what the closing needs, a few MB for hours */ long from = -1, shift, reserve, place, given, waiting; int number; bool over, begun, closed; volatile Exception bad; readonly long[] last; const long Most = 256L << 20;
        public Mp4Film(string file, Mp4Kind picture, Mp4Kind[] sounds, bool growing) { this.growing = growing; kinds = new Mp4Kind[1 + sounds.Length]; kinds[0] = picture; sounds.CopyTo(kinds, 1); last = new long[kinds.Length]; Empty(); s = new FileStream(file, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 1 << 16); hand = new Thread(Work); hand.IsBackground = true; hand.Name = "disco da fita"; hand.Start(); }
        void Empty() { now = new List<Piece>[kinds.Length]; for (int i = 0; i < now.Length; i++) now[i] = new List<Piece>(); }
        public long Bytes { get { return Interlocked.Read(ref given); } }
        long Unit(int line, long t) { int scale = lines[line].Scale; return (long)Math.Round(t * (double)scale / 10000000); }
        public void Write(Packet p)
        {
            if (bad != null) throw new IOException(bad.Message, bad); int i = p.Line; if (i < 0 || i >= kinds.Length) return; byte[] b = p.Bytes(); if (!begun) { if (i != 0 || !p.Key) return; Begin(p, b); } Piece x = new Piece(); x.P = p; x.Seen = Unit(i, p.At + shift); long at = i == 0 && kinds[0].Codec != "av01" && p.Decode != long.MinValue ? Unit(0, p.Decode + shift) : x.Seen; x.At = Math.Max(at, last[i]); last[i] = x.At + 1; x.Data = Mp4Speech.Pack(b, kinds[i].Codec); if (x.Data.Length == 0) return; if (i == 0) { if (from < 0) from = p.At; else if (p.At - from >= 10000000) { Seal(); from = p.At; } } now[i].Add(x); Interlocked.Add(ref given, x.Data.Length);
        }
        void Begin(Packet p, byte[] b)
        {
            shift = p.Decode != long.MinValue && p.Decode < 0 ? -p.Decode : 0; foreach (Mp4Kind k in kinds) { Mp4Line l = new Mp4Line(); l.Id = lines.Count + 1; l.Sound = k.Sound; l.Codec = k.Codec; l.Name = k.Name; l.Wide = k.Wide; l.High = k.High; l.Scale = k.Sound ? 48000 : Math.Max(1, k.Fps) * 1000; l.Entry = Mp4Speech.Entry(k, k.Sound ? null : b); if (l.Entry == null) throw new IOException(Lang.T("A placa não disse como abrir o vídeo dela.")); lines.Add(l); } begun = true; byte[] top = Mp4.Top(kinds[0].Codec), room = new Mp4Pen().Box("free").Zero(8).End().Done(), moov = Mp4.Moov(lines, 0, true); reserve = top.Length; place = top.Length + room.Length + moov.Length; Hand(new byte[][] { top, room, moov });
        }
        /// Everything that came in this second becomes one part.
        void Seal()
        {
            List<Piece>[] was = now; Empty(); Mp4Pen p = new Mp4Pen(); List<long> spots = new List<long>(); List<byte[]> all = new List<byte[]> { null }; long size = 8; List<long> begins = new List<long>(); p.Box("moof").Full("mfhd", 0, 0).I(++number).End(); for (int i = 0; i < was.Length; i++)
            {
                List<Piece> l = was[i]; if (l.Count == 0) continue; bool moved = false; foreach (Piece x in l) moved |= x.Seen != x.At; bool even = i > 0; for (int k = 0; k + 1 < l.Count; k++) if (l[k + 1].At - l[k].At != 1024) even = false; p.Box("traf").Full("tfhd", 0, 0x20000 | (even ? 8 : 0)).I(i + 1); if (even) p.I(1024); p.End().Full("tfdt", 1, 0).L(l[0].At).End().Full("trun", 1, 0x201 | (even ? 0 : 0x100) | (i == 0 ? 0x400 : 0) | (moved ? 0x800 : 0)).I(l.Count); spots.Add(p.Length); begins.Add(size); p.I(0);
                for (int k = 0; k < l.Count; k++) { if (!even) p.I(k + 1 < l.Count ? l[k + 1].At - l[k].At : Math.Max(1, Unit(i, l[k].P.For))); p.I(l[k].Data.Length); if (i == 0) p.I(l[k].P.Key ? 0x02000000 : 0x01010000); if (moved) p.I(l[k].Seen - l[k].At); all.Add(l[k].Data); size += l[k].Data.Length; } p.End().End();
            }
            if (all.Count == 1) return; p.End(); for (int i = 0; i < spots.Count; i++) p.At(spots[i], p.Length + begins[i]); byte[] moof = p.Done(); all[0] = moof; all.Insert(1, new Mp4Pen().I(size).Text("mdat").Done()); parts.Add(new KeyValuePair<long, byte[]>(place, moof)); place += moof.Length + size; Hand(all.ToArray());
        }
        void Hand(byte[][] b) { long n = 0; foreach (byte[] x in b) n += x.Length; lock (wait) { if (waiting + n > Most) bad = new IOException(Lang.T("O disco não acompanhou a gravação.")); else { waiting += n; wait.Enqueue(b); } Monitor_(); } if (bad != null) throw new IOException(bad.Message, bad); }
        void Monitor_() { System.Threading.Monitor.PulseAll(wait); }
        void Work()
        {
            int settled = Environment.TickCount; while (true)
            {
                byte[][] b; lock (wait) { while (wait.Count == 0 && !over) System.Threading.Monitor.Wait(wait); if (wait.Count == 0) return; b = wait.Dequeue(); }
                try { if (bad == null) { long n = 0; foreach (byte[] x in b) { s.Write(x, 0, x.Length); n += x.Length; } bool settle = growing && unchecked(Environment.TickCount - settled) > 5000; if (settle) settled = Environment.TickCount; s.Flush(settle); lock (wait) waiting -= n; } } catch (IOException e) { bad = e; } catch (UnauthorizedAccessException e) { bad = e; } // from time to time the disk itself is asked to keep it, which is what a power cut does not forgive
            }
        }
        void Stop() { lock (wait) { over = true; Monitor_(); } hand.Join(); }
        /// Puts the index. The parts already in the disk are not written again, however long the video is.
        public void Close() { if (closed) return; closed = true; try { if (begun) Seal(); } finally { Stop(); } if (bad != null) throw new IOException(bad.Message, bad); if (!begun) return; Mp4Movie m = new Mp4Movie(); m.Lines.AddRange(lines); m.Reserve = reserve; foreach (KeyValuePair<long, byte[]> k in parts) m.Part(new Mp4Eye(k.Value, 8, k.Value.Length), k.Key, long.MaxValue); Mp4.Close(s, m, place); }
        public void Dispose() { if (!over) Stop(); s.Dispose(); }
    }
}
