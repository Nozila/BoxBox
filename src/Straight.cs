using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BoxBox
{
    // The straight way between a browser and this computer, without the relay in the middle: what a browser calls WebRTC, only the part that carries data.
    // Four layers, each from its public text: finding a way (ICE, RFC 8445, with STUN, RFC 8489), the lock the browser asks for (DTLS 1.2, RFC 6347), messages that arrive whole and in order (SCTP, RFC 9260 over RFC 8261) and the channel (RFC 8831).
    // None of them is what protects the user. Inside goes the same Noise conversation of Net.cs, with the same keys, so a mistake here can cut the line but cannot open it.

    /// The small questions that find the way and keep it open.
    static class Stun
    {
        internal const int Ask = 1, Yes = 0x101; static readonly byte[] magic = { 0x21, 0x12, 0xA4, 0x42 };
        internal static readonly uint[] Table = Fill(0xEDB88320), Castagnoli = Fill(0x82F63B78); static uint[] Fill(uint poly) { uint[] t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ poly : c >> 1; t[i] = c; } return t; } internal static uint Crc(uint[] t, byte[] b, int n) { uint c = 0xFFFFFFFF; for (int i = 0; i < n; i++) c = t[(c ^ b[i]) & 255] ^ c >> 8; return ~c; }
        internal static bool Is(byte[] b, int n) { return n >= 20 && b[0] < 4 && b[4] == magic[0] && b[5] == magic[1] && b[6] == magic[2] && b[7] == magic[3] && (b[2] << 8 | b[3]) == n - 20; }
        static void Put(List<byte> l, int kind, byte[] v) { l.Add((byte)(kind >> 8)); l.Add((byte)kind); l.Add((byte)(v.Length >> 8)); l.Add((byte)v.Length); l.AddRange(v); while (l.Count % 4 != 0) l.Add(0); }
        static byte[] Sized(List<byte> l, int more) { byte[] b = l.ToArray(); int n = b.Length - 20 + more; b[2] = (byte)(n >> 8); b[3] = (byte)n; return b; }
        /// pass: null for a question to a public server, which needs no proof.
        internal static byte[] Make(int kind, byte[] id, string user, string pass, IPEndPoint seen, bool asks, ulong tie) { List<byte> l = new List<byte> { (byte)(kind >> 8), (byte)kind, 0, 0 }; l.AddRange(magic); l.AddRange(id); if (user != null) Put(l, 6, Encoding.UTF8.GetBytes(user)); if (asks) { Put(l, 0x24, new byte[] { 0x6E, 0xFF, 0xFF, 0xFF }); byte[] t = BitConverter.GetBytes(tie); Array.Reverse(t); Put(l, 0x8029, t); } if (seen != null) Put(l, 0x20, Hide(seen, id)); if (pass != null) { byte[] b = Sized(l, 24); using (HMACSHA1 h = new HMACSHA1(Encoding.UTF8.GetBytes(pass))) Put(l, 8, h.ComputeHash(b)); uint c = Crc(Table, Sized(l, 8), l.Count) ^ 0x5354554E; Put(l, 0x8028, new byte[] { (byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c }); } return Sized(l, 0); }
        static byte[] Hide(IPEndPoint e, byte[] id) { byte[] a = e.Address.GetAddressBytes(), r = new byte[4 + a.Length]; r[1] = (byte)(a.Length == 4 ? 1 : 2); r[2] = (byte)(e.Port >> 8 ^ magic[0]); r[3] = (byte)(e.Port & 255 ^ magic[1]); for (int i = 0; i < a.Length; i++) r[4 + i] = (byte)(a[i] ^ (i < 4 ? magic[i] : id[i - 4])); return r; }
        /// Where an attribute begins and how long it is, or -1.
        internal static int Find(byte[] b, int n, int kind, out int size) { for (int at = 20; at + 4 <= n;) { int k = b[at] << 8 | b[at + 1]; size = b[at + 2] << 8 | b[at + 3]; if (at + 4 + size > n) break; if (k == kind) return at + 4; at += 4 + size + 3 & ~3; } size = 0; return -1; }
        internal static byte[] Id(byte[] b) { byte[] r = new byte[12]; Buffer.BlockCopy(b, 8, r, 0, 12); return r; }
        /// True when who wrote it knows the password of this conversation.
        internal static bool Proved(byte[] b, int n, string pass) { int size, at = Find(b, n, 8, out size); if (at < 0 || size != 20) return false; byte[] c = new byte[at - 4]; Buffer.BlockCopy(b, 0, c, 0, c.Length); int len = at - 4 - 20 + 24; c[2] = (byte)(len >> 8); c[3] = (byte)len; byte[] m; using (HMACSHA1 h = new HMACSHA1(Encoding.UTF8.GetBytes(pass))) m = h.ComputeHash(c); int d = 0; for (int i = 0; i < 20; i++) d |= m[i] ^ b[at + i]; return d == 0; }
        /// The address that the other side saw.
        internal static IPEndPoint Seen(byte[] b, int n) { int size, at = Find(b, n, 0x20, out size); if (at < 0 || size != 8 && size != 20) return null; byte[] a = new byte[size - 4], id = Id(b); for (int i = 0; i < a.Length; i++) a[i] = (byte)(b[at + 4 + i] ^ (i < 4 ? magic[i] : id[i - 4])); return new IPEndPoint(new IPAddress(a), (b[at + 2] ^ magic[0]) << 8 | b[at + 3] ^ magic[1]); }
    }

    /// The lock that a browser asks for before anything else: DTLS 1.2 as a server, with the one combination that every browser has to have (ECDHE on P-256, ECDSA and AES-128-GCM). The calculations are done by Windows.
    sealed class Dtls : IDisposable
    {
        const int Suite = 0xC02B; readonly CngKey pen; readonly byte[] card; readonly Action<byte[]> wire; readonly List<byte[]> flight = new List<byte[]>(); readonly MemoryStream all = new MemoryStream(); readonly SortedDictionary<int, Part> parts = new SortedDictionary<int, Part>(); int expects, says; long sent; ulong mine, window; long top = -1; CngKey pass; byte[] theirs, ours, master, saltIn, saltOut; Lock into, outof; bool longer; internal bool Open; internal long Moved;
        sealed class Part { public int Kind, Size, Have; public byte[] Body; public bool[] Got; }
        public Dtls(CngKey pen, byte[] card, Action<byte[]> wire) { this.pen = pen; this.card = card; this.wire = wire; }
        static byte[] Rand(int n) { byte[] b = new byte[n]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }
        static byte[] Hmac(byte[] key, params byte[][] p) { using (HMACSHA256 h = new HMACSHA256(key)) { foreach (byte[] x in p) h.TransformBlock(x, 0, x.Length, null, 0); h.TransformFinalBlock(new byte[0], 0, 0); return h.Hash; } }
        internal static byte[] Stretch(byte[] secret, string label, byte[] seed, int n) { byte[] s = Join(Encoding.ASCII.GetBytes(label), seed), a = s, r = new byte[n]; for (int at = 0; at < n; at += 32) { a = Hmac(secret, a); byte[] b = Hmac(secret, a, s); Buffer.BlockCopy(b, 0, r, at, Math.Min(32, n - at)); } return r; }
        internal static byte[] Join(params byte[][] p) { int n = 0; foreach (byte[] x in p) n += x.Length; byte[] r = new byte[n]; n = 0; foreach (byte[] x in p) { Buffer.BlockCopy(x, 0, r, n, x.Length); n += x.Length; } return r; }
        static byte[] Cut(byte[] b, int at, int n) { if (at < 0 || n < 0 || at + n > b.Length) throw new CryptographicException("curta"); byte[] r = new byte[n]; Buffer.BlockCopy(b, at, r, 0, n); return r; }
        [DllImport("ncrypt.dll", CharSet = CharSet.Unicode)] static extern int NCryptDeriveKey(SafeNCryptSecretHandle s, string how, IntPtr list, byte[] to, int size, out int done, int flags);
        /// The number that the two sides have in common. Windows gives it backwards.
        internal static byte[] Common(CngKey mine, byte[] other) { using (CngKey o = Curve.Other(other, false)) using (ECDiffieHellmanCng e = new ECDiffieHellmanCng(mine)) using (SafeNCryptSecretHandle s = e.DeriveSecretAgreementHandle(o)) { byte[] b = new byte[32]; int n; if (NCryptDeriveKey(s, "TRUNCATE", IntPtr.Zero, b, 32, out n, 0) != 0 || n != 32) throw new CryptographicException("acordo"); Array.Reverse(b); return b; } }
        static byte[] Der(int kind, params byte[][] p) { byte[] b = Join(p); byte[] n = b.Length < 128 ? new byte[] { (byte)b.Length } : b.Length < 256 ? new byte[] { 0x81, (byte)b.Length } : new byte[] { 0x82, (byte)(b.Length >> 8), (byte)b.Length }; return Join(new byte[] { (byte)kind }, n, b); }
        static byte[] Number(byte[] b, int at, int n) { while (n > 1 && b[at] == 0) { at++; n--; } byte[] r = Cut(b, at, n); return Der(2, (r[0] & 128) != 0 ? Join(new byte[1], r) : r); }
        internal static byte[] Signed(CngKey k, byte[] what) { byte[] s = Curve.Sign(k, what); return Der(0x30, Number(s, 0, 32), Number(s, 32, 32)); }
        /// A card that this computer makes for itself, for this session only. The browser knows its print from the conversation that is already protected.
        internal static byte[] Card(CngKey pen, DateTime now) { byte[] ecdsa = Der(0x30, Der(6, new byte[] { 0x2A, 0x86, 0x48, 0xCE, 0x3D, 4, 3, 2 })), name = Der(0x30, Der(0x31, Der(0x30, Der(6, new byte[] { 0x55, 4, 3 }), Der(12, Encoding.ASCII.GetBytes("box"))))), when = Der(0x30, Der(0x17, Encoding.ASCII.GetBytes(now.AddDays(-2).ToString("yyMMddHHmmss") + "Z")), Der(0x17, Encoding.ASCII.GetBytes(now.AddDays(30).ToString("yyMMddHHmmss") + "Z"))), key = Der(0x30, Der(0x30, Der(6, new byte[] { 0x2A, 0x86, 0x48, 0xCE, 0x3D, 2, 1 }), Der(6, new byte[] { 0x2A, 0x86, 0x48, 0xCE, 0x3D, 3, 1, 7 })), Der(3, new byte[1], Curve.Public(pen))); byte[] no = Rand(8); no[0] = (byte)(no[0] & 127 | 1); byte[] body = Der(0x30, Der(0xA0, Der(2, new byte[] { 2 })), Der(2, no), ecdsa, name, when, name, key); return Der(0x30, body, ecdsa, Der(3, new byte[1], Signed(pen, body))); }

        internal static byte[] Two(int n) { return new byte[] { (byte)(n >> 8), (byte)n }; } static byte[] Three(int n) { return new byte[] { (byte)(n >> 16), (byte)(n >> 8), (byte)n }; }
        internal static byte[] Message(int kind, int turn, byte[] body) { return Join(new byte[] { (byte)kind }, Three(body.Length), Two(turn), Three(0), Three(body.Length), body); }
        byte[] Record(int kind, byte[] body, bool shut) { ulong n = (shut ? 1UL << 48 : 0) | (shut ? mine++ : (ulong)sent++); byte[] number = BitConverter.GetBytes(n); Array.Reverse(number); if (shut) { byte[] nonce = Join(saltOut, number), text = outof.Shut(nonce, body, Join(number, new byte[] { (byte)kind, 0xFE, 0xFD }, Two(body.Length))); body = Join(number, text); } return Join(new byte[] { (byte)kind, 0xFE, 0xFD }, number, Two(body.Length), body); }
        void Add(int kind, byte[] body) { byte[] m = Message(kind, says++, body); all.Write(m, 0, m.Length); flight.Add(m); }
        void Fly() { Moved = Environment.TickCount; foreach (byte[] m in flight) wire(m[0] == 20 ? Record(22, m, true) : m.Length == 1 ? Record(20, m, false) : Record(22, m, false)); }
        /// Nothing came back: the last words are said again.
        internal void Tick() { if (!Open && flight.Count > 0 && unchecked(Environment.TickCount - Moved) > 700) Fly(); }

        /// What came from the browser. Answers the messages that were inside, already open. Throws when it is not what it says it is.
        internal List<byte[]> Hear(byte[] b, int n)
        {
            List<byte[]> r = new List<byte[]>(); for (int at = 0; at + 13 <= n;)
            {
                int kind = b[at], version = b[at + 1] << 8 | b[at + 2], size = b[at + 11] << 8 | b[at + 12], epoch = b[at + 3] << 8 | b[at + 4]; long number = 0; for (int i = 5; i < 11; i++) number = number << 8 | b[at + i]; if (at + 13 + size > n) break; byte[] body = Cut(b, at + 13, size), head = Cut(b, at + 3, 8); at += 13 + size; if (epoch > 1 || epoch == 1 && (into == null || version != 0xFEFD) || version >> 8 != 0xFE) continue;
                if (epoch == 1) { if (size < 24 || !Fresh(number, false)) continue; byte[] nonce = Join(saltIn, Cut(body, 0, 8)); body = into.Open(nonce, Cut(body, 8, size - 8), Join(head, new byte[] { (byte)kind, 0xFE, 0xFD }, Two(size - 24))); if (body == null) continue; Fresh(number, true); }
                if (kind == 23 && epoch == 1 && Open) r.Add(body); else if (kind == 21 && epoch == 1 && body.Length == 2 && (body[0] == 2 || body[1] == 0)) throw new CryptographicException("fim"); else if (kind == 22) Shake(body, epoch == 1);
            }
            return r;
        }
        /// A record that came before does not count twice.
        bool Fresh(long n, bool keep) { if (n > top) { if (keep) { long d = n - top; window = d > 63 ? 1 : window << (int)d | 1; top = n; } return true; } long back = top - n; if (back > 63 || (window >> (int)back & 1) != 0) return false; if (keep) window |= 1UL << (int)back; return true; }
        void Shake(byte[] b, bool shut)
        {
            for (int at = 0; at + 12 <= b.Length;)
            {
                int kind = b[at], size = b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3], turn = b[at + 4] << 8 | b[at + 5], from = b[at + 6] << 16 | b[at + 7] << 8 | b[at + 8], n = b[at + 9] << 16 | b[at + 10] << 8 | b[at + 11]; if (size > 16384 || from + n > size || at + 12 + n > b.Length || turn > 20) return; if (turn < expects) { if (turn == expects - 1 && unchecked(Environment.TickCount - Moved) > 150) Fly(); at += 12 + n; continue; } if (Open || kind == 20 && !shut) return; /* once open nothing here starts again, so a loose packet from a stranger does not cut the line */
                Part p; if (!parts.TryGetValue(turn, out p)) parts[turn] = p = new Part { Kind = kind, Size = size, Body = new byte[size], Got = new bool[size] }; if (p.Kind != kind || p.Size != size) return; for (int i = 0; i < n; i++) if (!p.Got[from + i]) { p.Got[from + i] = true; p.Have++; p.Body[from + i] = b[at + 12 + i]; } at += 12 + n; while (parts.TryGetValue(expects, out p) && p.Have == p.Size) { parts.Remove(expects); Whole(p.Kind, expects++, p.Body); }
            }
        }
        byte[] So() { using (SHA256 h = SHA256.Create()) return h.ComputeHash(all.ToArray()); }
        void Whole(int kind, int turn, byte[] b)
        {
            byte[] m = Message(kind, turn, b); if (kind == 1 && theirs == null) { all.Write(m, 0, m.Length); Hello(b); }
            else if (kind == 16 && theirs != null && master == null) { all.Write(m, 0, m.Length); if (b.Length != 66 || b[0] != 65) throw new CryptographicException("chave"); byte[] secret = Common(pass, Cut(b, 1, 65)); master = longer ? Stretch(secret, "extended master secret", So(), 48) : Stretch(secret, "master secret", Join(theirs, ours), 48); byte[] k = Stretch(master, "key expansion", Join(ours, theirs), 40); into = new Lock(Cut(k, 0, 16)); outof = new Lock(Cut(k, 16, 16)); saltIn = Cut(k, 32, 4); saltOut = Cut(k, 36, 4); Array.Clear(secret, 0, 32); }
            else if (kind == 20 && master != null && !Open) { byte[] want = Stretch(master, "client finished", So(), 12); int d = b.Length ^ 12; for (int i = 0; i < 12 && i < b.Length; i++) d |= want[i] ^ b[i]; if (d != 0) throw new CryptographicException("fim"); all.Write(m, 0, m.Length); flight.Clear(); flight.Add(new byte[] { 1 }); byte[] done = Message(20, says++, Stretch(master, "server finished", So(), 12)); flight.Add(done); Open = true; Fly(); }
            else throw new CryptographicException("ordem");
        }
        void Hello(byte[] b)
        {
            theirs = Cut(b, 2, 32); int at = 34; at += 1 + b[at]; at += 1 + b[at]; int n = b[at] << 8 | b[at + 1]; at += 2; bool able = false, curve = false; for (int i = 0; i + 1 < n; i += 2) able |= (b[at + i] << 8 | b[at + i + 1]) == Suite; at += n; at += 1 + b[at]; bool again = false; if (at + 2 <= b.Length) { int end = Math.Min(b.Length, at + 2 + (b[at] << 8 | b[at + 1])); at += 2; while (at + 4 <= end) { int k = b[at] << 8 | b[at + 1], size = b[at + 2] << 8 | b[at + 3]; at += 4; if (at + size > end) break; if (k == 23) longer = true; else if (k == 0xFF01) again = true; else if (k == 10) for (int i = 2; i + 1 < size; i += 2) curve |= (b[at + i] << 8 | b[at + i + 1]) == 23; at += size; } } if (!able || !curve) throw new CryptographicException("cifra");
            pass = Curve.Fresh(false); ours = Rand(32); byte[] more = Join(again ? new byte[] { 0xFF, 1, 0, 1, 0 } : new byte[0], longer ? new byte[] { 0, 23, 0, 0 } : new byte[0], new byte[] { 0, 11, 0, 2, 1, 0 }); Add(2, Join(new byte[] { 0xFE, 0xFD }, ours, new byte[] { 0, Suite >> 8, Suite & 255, 0 }, Two(more.Length), more)); Add(11, Join(Three(card.Length + 3), Three(card.Length), card)); byte[] what = Join(new byte[] { 3, 0, 23, 65 }, Curve.Public(pass)), sign = Signed(pen, Join(theirs, ours, what)); Add(12, Join(what, new byte[] { 4, 3 }, Two(sign.Length), sign)); Add(14, new byte[0]); Fly();
        }
        /// One packet, locked.
        internal void Say(byte[] text) { wire(Record(23, text, true)); }
        internal void Bye() { if (Open) wire(Record(21, new byte[] { 1, 0 }, true)); }
        public void Dispose() { if (pass != null) pass.Dispose(); if (into != null) into.Dispose(); if (outof != null) outof.Dispose(); all.Dispose(); }
    }

    /// Whole messages, in order and without loss, over packets that may get lost. Only what one channel needs, and always the browser who calls.
    sealed class Sctp
    {
        internal const int Size = 1120, Room = 1 << 20; const int Biggest = 1 << 18; readonly Action<byte[]> wire; readonly Action<byte[]> heard; readonly Func<long> now; uint mine, other, turn, got, acked; byte[] cookie; internal bool Open, Over;
        sealed class Piece { public uint Turn; public byte[] Body; public long At; public int Flags, Tries, Missed; public bool Got, Again; }
        readonly List<Piece> fly = new List<Piece>(); readonly Queue<Piece> wait = new Queue<Piece>(); readonly SortedDictionary<uint, byte[]> early = new SortedDictionary<uint, byte[]>(); MemoryStream coming = new MemoryStream(); int inside; long window = 10 * Size, edge = Room * 4, theirs = 65536; uint recover; double trip = -1, shake; long patience = 400; bool owes; ushort line; internal long Waiting { get { return wait.Count; } } internal double Trip { get { return trip; } }
        public Sctp(Action<byte[]> wire, Action<byte[]> heard, Func<long> now) { this.wire = wire; this.heard = heard; this.now = now; byte[] b = new byte[40]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); mine = BitConverter.ToUInt32(b, 0) | 1; turn = BitConverter.ToUInt32(b, 4); recover = turn - 1; cookie = new byte[32]; Buffer.BlockCopy(b, 8, cookie, 0, 32); }
        static void Put(byte[] b, int at, uint v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; } static uint Get(byte[] b, int at) { return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]); } static bool After(uint a, uint b) { return unchecked((int)(a - b)) > 0; }
        void Pack(uint tag, int kind, int flags, byte[] body) { int n = 4 + body.Length; byte[] b = new byte[12 + (n + 3 & ~3)]; b[0] = b[2] = 5000 >> 8; b[1] = b[3] = 5000 & 255; Put(b, 4, tag); b[12] = (byte)kind; b[13] = (byte)flags; b[14] = (byte)(n >> 8); b[15] = (byte)n; Buffer.BlockCopy(body, 0, b, 16, body.Length); uint c = Stun.Crc(Stun.Castagnoli, b, b.Length); b[8] = (byte)c; b[9] = (byte)(c >> 8); b[10] = (byte)(c >> 16); b[11] = (byte)(c >> 24); wire(b); }

        internal void Hear(byte[] b)
        {
            if (b.Length < 16 || Over) return; uint sum = (uint)(b[8] | b[9] << 8 | b[10] << 16 | b[11] << 24); b[8] = b[9] = b[10] = b[11] = 0; if (Stun.Crc(Stun.Castagnoli, b, b.Length) != sum) return; uint tag = Get(b, 4); for (int at = 12; at + 4 <= b.Length;)
            {
                int kind = b[at], flags = b[at + 1], n = b[at + 2] << 8 | b[at + 3]; if (n < 4 || at + n > b.Length) return; if (kind != 1 && tag != mine) return; int body = at + 4, size = n - 4; at += n + 3 & ~3; switch (kind)
                {
                    case 1: { if (size < 16 || Open) break; other = Get(b, body); theirs = Get(b, body + 4); got = Get(b, body + 12) - 1; acked = turn - 1; byte[] r = new byte[16 + 36]; Put(r, 0, mine); Put(r, 4, Room); r[9] = r[11] = 16; Put(r, 12, turn); r[17] = 7; r[19] = 36; Buffer.BlockCopy(cookie, 0, r, 20, 32); Pack(other, 2, 0, r); break; }
                    case 10: { if (size != 32) return; int d = 0; for (int i = 0; i < 32; i++) d |= b[body + i] ^ cookie[i]; if (d != 0) return; Open = true; Pack(other, 11, 0, new byte[0]); break; }
                    case 0: if (Open && size > 12) Data(Get(b, body), flags, b, body, size); break;
                    case 3: if (Open && size >= 12) Acked(b, body, size); break;
                    case 4: { byte[] r = new byte[size]; Buffer.BlockCopy(b, body, r, 0, size); Pack(other, 5, 0, r); break; }
                    case 6: case 7: case 130: Over = true; return; // the browser closed the channel
                }
            }
        }
        void Data(uint n, int flags, byte[] b, int at, int size)
        {
            owes = true; if (!After(n, got) || early.ContainsKey(n)) return; if (unchecked((int)(n - got)) > 4000) return; byte[] p = new byte[size - 11]; p[0] = (byte)flags; Buffer.BlockCopy(b, at + 12, p, 1, size - 12); if (n != got + 1) { early[n] = p; return; } Take(p, Get(b, at + 8)); got++; while (early.TryGetValue(got + 1, out p)) { early.Remove(got + 1); got++; Take(p, 53); }
        }
        void Take(byte[] p, uint kind) { if ((p[0] & 2) != 0) { coming.SetLength(0); inside = 1; } if (inside == 0) return; coming.Write(p, 1, p.Length - 1); if (coming.Length > Biggest) { Over = true; return; } if ((p[0] & 1) == 0) return; inside = 0; byte[] m = coming.ToArray(); coming.SetLength(0); heard(m); }
        /// Says what arrived, once for each group of packets.
        internal void Flush() { if (!owes || Over) return; owes = false; List<uint[]> holes = new List<uint[]>(); foreach (uint n in Sorted()) { uint d = n - got; if (holes.Count > 0 && holes[holes.Count - 1][1] + 1 == d) holes[holes.Count - 1][1] = d; else if (holes.Count < 60) holes.Add(new uint[] { d, d }); } byte[] r = new byte[12 + holes.Count * 4]; Put(r, 0, got); Put(r, 4, Room); r[9] = (byte)holes.Count; for (int i = 0; i < holes.Count; i++) { r[12 + i * 4] = (byte)(holes[i][0] >> 8); r[13 + i * 4] = (byte)holes[i][0]; r[14 + i * 4] = (byte)(holes[i][1] >> 8); r[15 + i * 4] = (byte)holes[i][1]; } Pack(other, 3, 0, r); }
        List<uint> Sorted() { List<uint> l = new List<uint>(early.Keys); l.Sort(delegate(uint a, uint b) { return unchecked((int)(a - b)); }); return l; }

        internal void Queue(byte[] m) { int at = 0; do { int n = Math.Min(Size, m.Length - at); byte[] b = new byte[12 + n]; Put(b, 0, turn); b[6] = (byte)(line >> 8); b[7] = (byte)line; Put(b, 8, 53); Buffer.BlockCopy(m, at, b, 12, n); wait.Enqueue(new Piece { Turn = turn++, Body = b, Flags = (at == 0 ? 2 : 0) | (at + n >= m.Length ? 1 : 0) }); at += n; } while (at < m.Length); line++; Pump(); }
        long Flying { get { long n = 0; foreach (Piece p in fly) if (!p.Got && !p.Again) n += p.Body.Length; return n; } }
        void Send(Piece p) { p.At = now(); p.Tries++; Pack(other, 0, p.Flags, p.Body); }
        /// As much as the way holds: first what was lost, then what is new.
        internal void Pump()
        {
            if (!Open || Over) return; long out_ = Flying; foreach (Piece p in fly) { if (!p.Again || p.Got) continue; if (out_ >= window) return; p.Again = false; p.Missed = 0; Send(p); out_ += p.Body.Length; }
            while (wait.Count > 0 && out_ < window && (out_ < theirs || out_ == 0)) { Piece p = wait.Dequeue(); fly.Add(p); Send(p); out_ += p.Body.Length; }
        }
        void Acked(byte[] b, int at, int size)
        {
            uint to = Get(b, at); if (After(to, turn - 1) || After(acked, to)) return; theirs = Get(b, at + 4); long won = 0; int holes = b[at + 8] << 8 | b[at + 9]; long t = now(); while (fly.Count > 0 && !After(fly[0].Turn, to)) { Piece p = fly[0]; if (!p.Got) won += p.Body.Length; if (p.Tries == 1 && fly.Count > 0 && p.Turn == to) Timed(t - p.At); fly.RemoveAt(0); } if (to != acked) patience = Math.Max(250, Math.Min(4000, trip < 0 ? 400 : (long)(trip + 4 * shake))); acked = to; uint high = to;
            for (int i = 0; i < holes && at + 12 + i * 4 + 4 <= at + size; i++) { int o = at + 12 + i * 4; uint a = to + (uint)(b[o] << 8 | b[o + 1]), z = to + (uint)(b[o + 2] << 8 | b[o + 3]); foreach (Piece p in fly) if (!p.Got && !After(a, p.Turn) && !After(p.Turn, z)) { p.Got = true; won += p.Body.Length; } if (After(z, high)) high = z; }
            bool lost = false; if (holes > 0) foreach (Piece p in fly) { if (!After(high, p.Turn)) break; if (p.Got || p.Again) continue; if (++p.Missed == 3) { p.Again = true; if (After(p.Turn, recover)) lost = true; } } if (lost) { edge = Math.Max(window / 2, 4 * Size); window = edge; recover = turn - 1; } else if (won > 0) window = Math.Min(Room * 4, window + (window < edge ? Math.Min(won, 4 * Size) : Math.Max(1, (long)Size * won / window))); Pump();
        }
        void Timed(long ms) { if (ms < 0) return; if (trip < 0) { trip = ms; shake = ms / 2.0; } else { shake = shake * .75 + Math.Abs(trip - ms) * .25; trip = trip * .875 + ms * .125; } }
        /// Silence for too long: everything on the way is taken as lost, and it goes slowly again.
        internal void Tick() { if (!Open || Over || fly.Count == 0) return; Piece first = null; foreach (Piece p in fly) if (!p.Got && !p.Again) { first = p; break; } if (first == null) { Pump(); return; } if (now() - first.At < patience) return; if (first.Tries > 9) { Over = true; return; } foreach (Piece p in fly) if (!p.Got) p.Again = true; edge = Math.Max(window / 2, 4 * Size); window = 2 * Size; patience = Math.Min(4000, patience * 2); recover = turn - 1; Pump(); }
        internal void Bye() { if (Open && !Over) Pack(other, 6, 0, new byte[0]); Over = true; }
    }

    /// One straight line with one browser: the socket, and the three layers on it. The browser sent what it needs by the protected conversation, and the answer goes back the same way.
    sealed class Straight : IDisposable
    {
        const int Chances = 10000, Silent = 20000, Most = 14; internal static string Helper = "stun.cloudflare.com"; /* tells this computer how it is seen from outside, and nothing else goes there */ internal static bool Home; internal static Func<bool> Lose; /* only for the tests: the way inside this computer, and packets that get lost */ static readonly CngKey pen = Curve.Fresh(true); static readonly byte[] card = Dtls.Card(pen, DateTime.UtcNow);
        readonly Socket ear; readonly string name, word, his, key; readonly object gate = new object(); readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); readonly List<IPEndPoint> goals = new List<IPEndPoint>(); readonly HashSet<string> proved = new HashSet<string>(); readonly byte[] helper = new byte[12]; readonly ulong tie; readonly ManualResetEvent told = new ManualResetEvent(false); IPEndPoint chosen, outside; Dtls dtls; Sctp sctp; long tried = -9999, alive; volatile bool over; bool was; readonly Queue<byte[]> news = new Queue<byte[]>();
        /// What arrived, one whole message at a time and always from the same thread; and the end, once.
        internal Action<byte[]> Heard; internal Action Ended, Ready; internal IPEndPoint Peer { get { return chosen; } } internal bool Open { get { return was && !over; } } internal double Trip { get { lock (gate) return sctp == null ? -1 : sctp.Trip; } }
        static string Word(int n) { return Phone.Secret(n); }
        Straight(string his, string key)
        {
            this.his = his; this.key = key; name = Word(8); word = Word(28); byte[] b = new byte[20]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); Buffer.BlockCopy(b, 0, helper, 0, 12); tie = BitConverter.ToUInt64(b, 12);
            try { ear = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp); ear.DualMode = true; ear.Bind(new IPEndPoint(Home ? IPAddress.Parse("::ffff:127.0.0.1") : IPAddress.IPv6Any, 0)); } catch (SocketException) { if (ear != null) ear.Dispose(); ear = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); ear.Bind(new IPEndPoint(Home ? IPAddress.Loopback : IPAddress.Any, 0)); } ear.IOControl(unchecked((int)0x9800000C), new byte[4], null); ear.ReceiveBufferSize = ear.SendBufferSize = 1 << 20;
        }
        /// null when what came is not an invitation of a browser. The answer has everything that the page needs to write the other half.
        internal static Straight Make(object body, out Dictionary<string, object> answer)
        {
            answer = null; string his = Ai.Get(body, "name") as string, key = Ai.Get(body, "word") as string; object[] l = Ai.Get(body, "ways") as object[]; if (his == null || key == null || l == null || l.Length > 60 || !Letters(his, 4) || !Letters(key, 22)) return null; Straight s; try { s = new Straight(his, key); } catch (SocketException) { return null; } List<string> names = new List<string>(); foreach (object o in l) { object[] a = o as object[]; string at = a == null || a.Length != 2 ? null : a[0] as string; if (at == null || !(a[1] is int) || at.Length > 80) continue; int port = (int)a[1]; if (port < 1024 || port > 65535) continue; IPAddress ip; if (IPAddress.TryParse(at, out ip)) s.Goal(ip, port); else if (System.Text.RegularExpressions.Regex.IsMatch(at, @"^[0-9a-f-]{36}\.local$")) names.Add(at + "|" + port); }
            foreach (string n in names) { string who = n.Split('|')[0]; int port = int.Parse(n.Split('|')[1]); ThreadPool.QueueUserWorkItem(delegate { try { foreach (IPAddress i in Dns.GetHostAddresses(who)) s.Goal(i, port); } catch (SocketException) { } catch (ArgumentException) { } }); } // a browser hides its address at home behind a name that only the home answers
            Thread t = new Thread(s.Run); t.IsBackground = true; t.Name = "direto"; t.Start(); if (!Home) { ThreadPool.QueueUserWorkItem(delegate { s.Outside(); }); s.told.WaitOne(1200); } List<object> ways = new List<object>(); int mine = ((IPEndPoint)s.ear.LocalEndPoint).Port; foreach (IPAddress i in Home ? new List<IPAddress> { IPAddress.Loopback } : Own()) ways.Add(new object[] { i.ToString(), mine, "host" }); IPEndPoint o_ = s.outside; if (o_ != null) ways.Add(new object[] { o_.Address.ToString(), o_.Port, "srflx" });
            string print; using (SHA256 h = SHA256.Create()) print = BitConverter.ToString(h.ComputeHash(card)).Replace('-', ':'); answer = Ai.Map("name", s.name, "word", s.word, "print", print, "ways", ways); return s;
        }
        static bool Letters(string s, int least) { if (s.Length < least || s.Length > 256) return false; foreach (char c in s) if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '+' || c == '/')) return false; return true; }
        /// The addresses of this computer that somebody outside of it could use.
        static List<IPAddress> Own() { List<IPAddress> r = new List<IPAddress>(); try { foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; foreach (UnicastIPAddressInformation u in n.GetIPProperties().UnicastAddresses) { IPAddress a = u.Address; if (Fair(a) && r.Count < 10 && (a.AddressFamily == AddressFamily.InterNetwork || Socket.OSSupportsIPv6 && u.SuffixOrigin != SuffixOrigin.LinkLayerAddress)) r.Add(new IPAddress(a.GetAddressBytes())); } } } catch (NetworkInformationException) { } return r; }
        /// Not this computer itself, not everybody at once and not an address that only works on one cable.
        internal static bool Fair(IPAddress a) { if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); if (IPAddress.IsLoopback(a)) return Home; byte[] b = a.GetAddressBytes(); return b.Length == 4 ? b[0] != 0 && b[0] != 127 && b[0] < 224 && !(b[0] == 169 && b[1] == 254) : !a.IsIPv6LinkLocal && !a.IsIPv6Multicast && !a.IsIPv6SiteLocal && !a.Equals(IPAddress.IPv6Any); }
        void Goal(IPAddress a, int port) { if (!Fair(a)) return; if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); IPEndPoint e = new IPEndPoint(a, port); lock (gate) if (goals.Count < Most && !goals.Contains(e)) goals.Add(e); }
        void Outside() { try { foreach (IPAddress a in Dns.GetHostAddresses(Helper)) if (a.AddressFamily == AddressFamily.InterNetwork) { byte[] q = Stun.Make(Stun.Ask, helper, null, null, null, false, 0); for (int i = 0; i < 4 && outside == null && !over; i++) { Send(q, new IPEndPoint(a, 3478)); told.WaitOne(250); } break; } } catch (SocketException) { } catch (ArgumentException) { } if (outside == null) told.Set(); }
        void Send(byte[] b, IPEndPoint to) { if (over || Lose != null && Lose()) return; try { if (ear.AddressFamily == AddressFamily.InterNetworkV6 && to.AddressFamily == AddressFamily.InterNetwork) to = new IPEndPoint(to.Address.MapToIPv6(), to.Port); else if (ear.AddressFamily == AddressFamily.InterNetwork && to.AddressFamily != AddressFamily.InterNetwork) return; ear.SendTo(b, to); } catch (SocketException) { } catch (ObjectDisposedException) { } }
        /// The whole life of the line. Nobody else touches the layers without the gate.
        void Run()
        {
            byte[] b = new byte[4096]; EndPoint any = new IPEndPoint(ear.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0); alive = clock.ElapsedMilliseconds; try
            {
                while (!over)
                {
                    bool more = ear.Poll(5000, SelectMode.SelectRead); lock (gate) { for (int i = 0; more && i < 256; i++) { EndPoint from = any; int n; try { n = ear.ReceiveFrom(b, ref from); } catch (SocketException) { n = 0; } if (n > 0 && (Lose == null || !Lose())) One(b, n, Flat((IPEndPoint)from)); more = ear.Available > 0; } if (sctp != null) { sctp.Flush(); sctp.Tick(); if (sctp.Over) break; } if (dtls != null) dtls.Tick(); }
                    while (true) { byte[] m; lock (gate) { if (news.Count == 0) break; m = news.Dequeue(); } Action<byte[]> h = Heard; if (h != null) h(m); } if (!was && sctp != null && sctp.Open) { was = true; Action r = Ready; if (r != null) r(); } long t = clock.ElapsedMilliseconds; if (t - alive > Silent || !was && t > Chances + 5000) break; if (chosen == null && t < Chances && t - tried > 120) { tried = t; IPEndPoint[] l; lock (gate) l = goals.ToArray(); foreach (IPEndPoint g in l) { byte[] id = new byte[12]; Buffer.BlockCopy(BitConverter.GetBytes(t), 0, id, 0, 8); Send(Stun.Make(Stun.Ask, id, his + ":" + name, key, null, true, tie), g); } }
                }
            }
            catch (CryptographicException) { } catch (IndexOutOfRangeException) { } catch (SocketException) { } catch (ObjectDisposedException) { } Dispose(); Action end = Ended; Ended = null; if (end != null) end();
        }
        static IPEndPoint Flat(IPEndPoint e) { return e.Address.IsIPv4MappedToIPv6 ? new IPEndPoint(e.Address.MapToIPv4(), e.Port) : e; }
        void One(byte[] b, int n, IPEndPoint from)
        {
            if (Stun.Is(b, n))
            {
                int kind = b[0] << 8 | b[1], size; byte[] id = Stun.Id(b); if (kind == Stun.Yes) { bool same = true; for (int i = 0; i < 12; i++) same &= id[i] == helper[i]; if (same && outside == null) { outside = Stun.Seen(b, n); told.Set(); } return; }
                if (kind != Stun.Ask || !Stun.Proved(b, n, word)) return; int at = Stun.Find(b, n, 6, out size); if (at < 0 || Encoding.UTF8.GetString(b, at, size) != name + ":" + his) return; alive = clock.ElapsedMilliseconds; if (proved.Count < 32) proved.Add(from.ToString()); Send(Stun.Make(Stun.Yes, id, null, word, from, false, 0), from); Goal(from.Address, from.Port); if (Stun.Find(b, n, 0x25, out size) >= 0) chosen = from; return;
            }
            if (b[0] < 20 || b[0] > 63 || !proved.Contains(from.ToString())) return; if (chosen == null) chosen = from; if (dtls == null) { dtls = new Dtls(pen, card, delegate(byte[] m) { Send(m, chosen); }); sctp = new Sctp(delegate(byte[] m) { dtls.Say(m); }, delegate(byte[] m) { news.Enqueue(m); }, delegate { return clock.ElapsedMilliseconds; }); } foreach (byte[] m in dtls.Hear(b, n)) sctp.Hear(m);
        }
        internal bool Say(byte[] m) { lock (gate) { if (over || sctp == null || !sctp.Open || sctp.Over || sctp.Waiting > 16384) return false; try { sctp.Queue(m); return true; } catch (CryptographicException) { return false; } } }
        public void Dispose() { lock (gate) { if (over) return; try { if (sctp != null) sctp.Bye(); if (dtls != null) dtls.Bye(); } catch (CryptographicException) { } over = true; if (dtls != null) dtls.Dispose(); } ear.Close(); }
    }
}
