using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// AES-256-GCM, made by Windows itself. Nothing of the calculation is ours.
    sealed class Lock : IDisposable
    {
        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptOpenAlgorithmProvider(out IntPtr a, string id, string impl, int flags);
        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptSetProperty(IntPtr o, string name, byte[] v, int n, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptGenerateSymmetricKey(IntPtr a, out IntPtr k, IntPtr obj, int size, byte[] secret, int n, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptDestroyKey(IntPtr k);
        [DllImport("bcrypt.dll")] static extern int BCryptEncrypt(IntPtr k, byte[] from, int n, ref Tag t, byte[] iv, int ivn, byte[] to, int m, out int done, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptDecrypt(IntPtr k, byte[] from, int n, ref Tag t, byte[] iv, int ivn, byte[] to, int m, out int done, int flags);
        [StructLayout(LayoutKind.Sequential)] struct Tag { public int Size, Version; public IntPtr Nonce; public int NonceSize; public IntPtr Data; public int DataSize; public IntPtr Mark; public int MarkSize; public IntPtr Mac; public int MacSize, Aad; public long Length; public int Flags; }
        static readonly IntPtr aes = Provider(); static IntPtr Provider() { IntPtr a; if (BCryptOpenAlgorithmProvider(out a, "AES", null, 0) != 0) throw new CryptographicException("AES"); byte[] mode = Encoding.Unicode.GetBytes("ChainingModeGCM\0"); if (BCryptSetProperty(a, "ChainingMode", mode, mode.Length, 0) != 0) throw new CryptographicException("GCM"); return a; }
        internal const int Mark = 16; IntPtr key; readonly object gate = new object();
        public Lock(byte[] secret) { if (BCryptGenerateSymmetricKey(aes, out key, IntPtr.Zero, 0, secret, secret.Length, 0) != 0) throw new CryptographicException("chave"); }
        /// The text locked, with its mark at the end.
        public byte[] Shut(byte[] nonce, byte[] text, byte[] data) { byte[] r = new byte[text.Length + Mark], mark = new byte[Mark], body = new byte[text.Length]; if (Do(true, nonce, text, text.Length, data, mark, body) != 0) throw new CryptographicException("cifra"); Buffer.BlockCopy(body, 0, r, 0, body.Length); Buffer.BlockCopy(mark, 0, r, body.Length, Mark); return r; }
        /// null when a single bit is not what was sent.
        public byte[] Open(byte[] nonce, byte[] shut, byte[] data) { if (shut.Length < Mark) return null; byte[] mark = new byte[Mark], r = new byte[shut.Length - Mark]; Buffer.BlockCopy(shut, r.Length, mark, 0, Mark); return Do(false, nonce, shut, r.Length, data, mark, r) == 0 ? r : null; }
        int Do(bool shut, byte[] nonce, byte[] from, int n, byte[] data, byte[] mark, byte[] to)
        {
            GCHandle a = GCHandle.Alloc(nonce, GCHandleType.Pinned), b = GCHandle.Alloc(data ?? new byte[0], GCHandleType.Pinned), c = GCHandle.Alloc(mark, GCHandleType.Pinned); try
            {
                Tag t = new Tag(); t.Size = Marshal.SizeOf(typeof(Tag)); t.Version = 1; t.Nonce = a.AddrOfPinnedObject(); t.NonceSize = nonce.Length; t.DataSize = data == null ? 0 : data.Length; t.Data = t.DataSize == 0 ? IntPtr.Zero : b.AddrOfPinnedObject(); t.Mark = c.AddrOfPinnedObject(); t.MarkSize = mark.Length; int done; lock (gate) { if (key == IntPtr.Zero) return -1; return shut ? BCryptEncrypt(key, from, n, ref t, null, 0, to, to.Length, out done, 0) : BCryptDecrypt(key, from, n, ref t, null, 0, to, to.Length, out done, 0); }
            }
            finally { a.Free(); b.Free(); c.Free(); }
        }
        public void Dispose() { lock (gate) { if (key != IntPtr.Zero) BCryptDestroyKey(key); key = IntPtr.Zero; } }
    }

    /// Keys of the P-256 curve, also made by Windows. A public key travels as 65 bytes: 4, x and y.
    static class Curve
    {
        static readonly byte[] agree = { 0x45, 0x43, 0x4B, 0x31, 32, 0, 0, 0 }, sign = { 0x45, 0x43, 0x53, 0x31, 32, 0, 0, 0 };
        public static CngKey Fresh(bool signs) { return CngKey.Create(signs ? CngAlgorithm.ECDsaP256 : CngAlgorithm.ECDiffieHellmanP256, null, new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.AllowPlaintextExport }); }
        public static string Keep(CngKey k) { return Convert.ToBase64String(k.Export(CngKeyBlobFormat.EccPrivateBlob)); }
        public static CngKey Take(string kept) { return CngKey.Import(Convert.FromBase64String(kept), CngKeyBlobFormat.EccPrivateBlob); }
        public static byte[] Public(CngKey k) { byte[] b = k.Export(CngKeyBlobFormat.EccPublicBlob), r = new byte[65]; r[0] = 4; Buffer.BlockCopy(b, 8, r, 1, 64); return r; }
        /// Refuses what is not a point of the curve, which Windows checks when it brings the key in.
        public static CngKey Other(byte[] p, bool signs) { if (p == null || p.Length != 65 || p[0] != 4) throw new CryptographicException("chave"); byte[] b = new byte[72]; Buffer.BlockCopy(signs ? sign : agree, 0, b, 0, 8); Buffer.BlockCopy(p, 1, b, 8, 64); return CngKey.Import(b, CngKeyBlobFormat.EccPublicBlob); }
        /// HMAC of what only the two sides can calculate. The secret itself never leaves Windows.
        public static byte[] Agree(CngKey mine, byte[] other, byte[] salt) { using (CngKey o = Other(other, false)) using (ECDiffieHellmanCng e = new ECDiffieHellmanCng(mine)) { e.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hmac; e.HashAlgorithm = CngAlgorithm.Sha256; e.HmacKey = salt; return e.DeriveKeyMaterial(o); } }
        public static byte[] Sign(CngKey k, byte[] what) { using (ECDsaCng e = new ECDsaCng(k)) { e.HashAlgorithm = CngAlgorithm.Sha256; return e.SignData(what); } }
        public static bool Signed(byte[] by, byte[] what, byte[] mark) { try { using (CngKey k = Other(by, true)) using (ECDsaCng e = new ECDsaCng(k)) { e.HashAlgorithm = CngAlgorithm.Sha256; return e.VerifyData(what, mark); } } catch (CryptographicException) { return false; } }
    }

    /// The introduction between two devices, exactly as the Noise framework describes it: IK for who is already known, IKpsk1 for the first time, when a secret from the QR code goes along.
    /// https://noiseprotocol.org/noise.html
    sealed class Greeting : IDisposable
    {
        readonly bool first, starts; readonly CngKey mine, passing; readonly byte[] secret; byte[] chain, all, key, other, otherPassing; ulong count;
        /// other: the public key of the computer, which the phone knows from the QR code. The computer passes null and learns who is calling. secret: null for who is already known.
        public Greeting(bool starts, CngKey mine, byte[] other, byte[] secret, byte[] about)
        {
            this.starts = starts; this.mine = mine; this.secret = secret; first = secret != null; this.other = other; passing = Curve.Fresh(false); byte[] name = Encoding.ASCII.GetBytes(first ? "Noise_IKpsk1_P256_AESGCM_SHA256" : "Noise_IK_P256_AESGCM_SHA256"); all = new byte[32]; Buffer.BlockCopy(name, 0, all, 0, name.Length); chain = all; Hash(about); Hash(starts ? other : Curve.Public(mine));
        }
        /// The public key of who called, already proved. Only the computer needs it.
        public byte[] Caller { get { return other; } }
        void Hash(byte[] d) { using (SHA256 h = SHA256.Create()) { h.TransformBlock(all, 0, 32, null, 0); h.TransformFinalBlock(d, 0, d.Length); all = h.Hash; } }
        internal static byte[] Hmac(byte[] key, params byte[][] parts) { using (HMACSHA256 h = new HMACSHA256(key)) { foreach (byte[] p in parts) h.TransformBlock(p, 0, p.Length, null, 0); h.TransformFinalBlock(new byte[0], 0, 0); return h.Hash; } }
        static readonly byte[] one = { 1 }, two = { 2 }, three = { 3 };
        void Mixed(byte[] t) { chain = Hmac(t, one); key = Hmac(t, chain, two); count = 0; }
        void Mix(CngKey mine, byte[] other) { Mixed(Curve.Agree(mine, other, chain)); }
        void Secret() { byte[] t = Hmac(chain, secret); chain = Hmac(t, one); byte[] h = Hmac(t, chain, two); key = Hmac(t, h, three); count = 0; Hash(h); }
        internal static byte[] Number(ulong n) { byte[] b = new byte[12]; for (int i = 11; i > 3; i--) { b[i] = (byte)n; n >>= 8; } return b; }
        byte[] Put(byte[] text) { byte[] r; using (Lock l = new Lock(key)) r = l.Shut(Number(count++), text, all); Hash(r); return r; }
        byte[] Get(byte[] shut) { byte[] r; using (Lock l = new Lock(key)) r = l.Open(Number(count++), shut, all); if (r == null) throw new CryptographicException(Lang.T("não confere")); Hash(shut); return r; }
        void Pass(byte[] p) { Hash(p); if (first) Mixed(Hmac(chain, p)); }
        static byte[] Cut(byte[] b, int at, int n) { if (at + n > b.Length) throw new CryptographicException("curta"); byte[] r = new byte[n]; Buffer.BlockCopy(b, at, r, 0, n); return r; }
        internal static byte[] Join(params byte[][] parts) { int n = 0; foreach (byte[] p in parts) n += p.Length; byte[] r = new byte[n]; n = 0; foreach (byte[] p in parts) { Buffer.BlockCopy(p, 0, r, n, p.Length); n += p.Length; } return r; }
        /// The phone calls.
        public byte[] Call(byte[] text) { byte[] e = Curve.Public(passing); Pass(e); Mix(passing, other); byte[] s = Put(Curve.Public(mine)); Mix(mine, other); if (first) Secret(); return Join(e, s, Put(text)); }
        /// The computer hears the call. What comes with it can be a copy of an old one: nothing may be done because of it before the first message of the talk itself.
        public byte[] Hear(byte[] m) { otherPassing = Cut(m, 0, 65); Pass(otherPassing); Mix(mine, otherPassing); other = Get(Cut(m, 65, 65 + Lock.Mark)); Mix(mine, other); if (first) Secret(); return Get(Cut(m, 130 + Lock.Mark, m.Length - 130 - Lock.Mark)); }
        public byte[] Reply(byte[] text) { byte[] e = Curve.Public(passing); Pass(e); Mix(passing, otherPassing); Mix(passing, other); return Join(e, Put(text)); }
        public byte[] Heard(byte[] m) { otherPassing = Cut(m, 0, 65); Pass(otherPassing); Mix(passing, otherPassing); Mix(mine, otherPassing); return Get(Cut(m, 65, m.Length - 65)); }
        /// From here on, one key for each direction. The ones of the introduction are thrown away.
        public Tunnel Done() { byte[] t = Hmac(chain), a = Hmac(t, one), b = Hmac(t, a, two); key = null; return starts ? new Tunnel(a, b) : new Tunnel(b, a); }
        public void Dispose() { passing.Dispose(); }
    }

    /// The talk after the introduction. Every message has a number that both sides count and never send: one repeated, lost, swapped or changed does not open, and the connection ends.
    sealed class Tunnel : IDisposable
    {
        readonly Lock mine, other; ulong sent, got; const ulong Most = 1UL << 40; const int Step = 128; static readonly byte[] none = new byte[0];
        public Tunnel(byte[] a, byte[] b) { mine = new Lock(a); other = new Lock(b); }
        /// Filled up to a multiple of 128 bytes, so that the size says less about what was written.
        public byte[] Shut(byte[] text) { if (sent >= Most) throw new CryptographicException("fim"); byte[] t = new byte[(text.Length / Step + 1) * Step]; Buffer.BlockCopy(text, 0, t, 0, text.Length); t[text.Length] = 0x80; return mine.Shut(Greeting.Number(sent++), t, none); }
        public byte[] Open(byte[] m) { byte[] t = got >= Most ? null : other.Open(Greeting.Number(got++), m, none); if (t == null) throw new CryptographicException(Lang.T("não confere")); int n = t.Length - 1; while (n >= 0 && t[n] == 0) n--; if (n < 0 || t[n] != 0x80) throw new CryptographicException("torta"); byte[] r = new byte[n]; Buffer.BlockCopy(t, 0, r, 0, n); return r; }
        public void Dispose() { mine.Dispose(); other.Dispose(); }
    }

    /// What this computer is on the network: two keys that never leave it, and the address made from their public halves.
    sealed class Self : IDisposable
    {
        public readonly CngKey Key, Pen; public readonly byte[] Public, Seal; public readonly string Print, Box; // Print: goes in the QR code, and the phone checks the keys against it; Box: the beginning of it, the address at the relay
        public Self(string key, string pen) { Key = Curve.Take(key); Pen = Curve.Take(pen); Public = Curve.Public(Key); Seal = Curve.Public(Pen); byte[] h; using (SHA256 s = SHA256.Create()) h = s.ComputeHash(Greeting.Join(Public, Seal)); Print = Short(h); byte[] b = new byte[16]; Buffer.BlockCopy(h, 0, b, 0, 16); Box = Short(b); }
        internal static string Short(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        internal static byte[] Long(string s) { try { return Convert.FromBase64String(s.Replace('-', '+').Replace('_', '/') + new string('=', (4 - s.Length % 4) % 4)); } catch (FormatException) { return new byte[0]; } }
        internal static byte[] About(string box) { return Encoding.ASCII.GetBytes("box-box 1 " + box); }
        public byte[] Answer(string ask) { return Curve.Sign(Pen, Encoding.ASCII.GetBytes("box-box carteiro 1 " + Box + " " + ask)); }
        public void Dispose() { Key.Dispose(); Pen.Dispose(); }
    }

    /// The connection of this computer with the relay. Always goes out, so no port is opened at home. It carries what it cannot read, and here is where it is opened.
    sealed class Cable : IDisposable
    {
        internal const int Piece = 32768, Ahead = 32; const int Most = 8, Biggest = 24 << 20;
        /// A message that another service delivered at the relay: who it is for, the headers and the text. Whoever takes it checks the signature.
        internal static Func<object, byte[], KeyValuePair<int, string>> Hook; readonly Self self; readonly string address; readonly Action<Stream, Stream, Guest> serve; readonly ManualResetEvent off = new ManualResetEvent(false); readonly AutoResetEvent again = new AutoResetEvent(false); readonly Dictionary<uint, Caller> on = new Dictionary<uint, Caller>(); readonly object pen = new object(); ClientWebSocket line; Timer beat; int letters, heard, calls, minute; internal volatile string State = "calling"; internal string Trouble, told; internal Action<string> Told; internal Action Ready; internal Func<byte[], bool> Left; // State: calling, on, away
        /// serve: gets a request and writes the answer, both as the panel already talks.
        public Cable(string address, Self self, Action<Stream, Stream, Guest> serve) { this.address = address; this.self = self; this.serve = serve; }
        public void Start() { Thread t = new Thread(Run); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += Moved; beat = new Timer(delegate { Beat(); }, null, 30000, 30000); }
        /// The window asks the settings file how the line is, so it is written there, only when it changes.
        void Tell_(string s) { if (s == told) return; told = s; if (Told != null) Told(s); }
        void Moved(object o, EventArgs e) { again.Set(); }
        /// After sleeping, the line that looks open is dead at the other end.
        internal void Back(bool slept) { again.Set(); if (slept) ThreadPool.QueueUserWorkItem(delegate { ClientWebSocket l = line; if (l != null) l.Abort(); again.Set(); }); }
        /// Plain ws only inside this computer, for tests and for who runs the relay here.
        internal static Uri Where(string address, string box) { string a = (address ?? "").Trim().TrimEnd('/'); if (a == "") return null; if (!a.Contains("://")) a = "wss://" + a; if (a.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) a = "wss://" + a.Substring(8); Uri u; if (!Uri.TryCreate(a + "/pc/" + box, UriKind.Absolute, out u) || u.UserInfo != "" || u.Query != "" || u.Fragment != "") return null; return u.Scheme == "wss" || u.Scheme == "ws" && u.IsLoopback ? u : null; }
        void Run()
        {
            Random r = new Random(); int wait = 1; Uri u = Where(address, self.Box); if (u == null) { State = "away"; Tell_(Trouble = Lang.T("Esse endereço não serve.")); return; } while (!off.WaitOne(0))
            {
                State = "calling"; DateTime began = DateTime.UtcNow; try { Talk(u); } catch (AggregateException e) { Exception x = e.GetBaseException(); Trouble = x is WebSocketException || x is System.Net.WebException || x is IOException || x is System.Net.Sockets.SocketException ? Lang.T("O carteiro não respondeu.") : x.Message; } catch (WebSocketException) { Trouble = Lang.T("O carteiro não respondeu."); } catch (IOException) { Trouble = Lang.T("O carteiro não respondeu."); } catch (InvalidOperationException) { } catch (CryptographicException) { Trouble = Lang.T("O carteiro não aceitou este computador."); }
                Hang(); if (off.WaitOne(0)) return; State = "away"; Tell_(Trouble ?? Lang.T("A conexão com o carteiro caiu.")); if ((DateTime.UtcNow - began).TotalMinutes > 2) wait = 1; again.Reset(); WaitHandle.WaitAny(new WaitHandle[] { off, again }, (int)(wait * 1000 * (.75 + r.NextDouble() / 2))); wait = Math.Min(60, wait * 2); // a little random, so that many computers do not come back at the same second
            }
        }
        void Hang() { ClientWebSocket l; lock (pen) { l = line; line = null; } if (l != null) { l.Abort(); l.Dispose(); } lock (on) { foreach (Caller c in on.Values) c.Dispose(); on.Clear(); } }
        void Talk(Uri u)
        {
            System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; ClientWebSocket w = new ClientWebSocket(); w.Options.KeepAliveInterval = TimeSpan.Zero; lock (pen) { if (off.WaitOne(0)) { w.Dispose(); return; } line = w; } using (CancellationTokenSource stop = new CancellationTokenSource(15000)) w.ConnectAsync(u, stop.Token).Wait(); byte[] b = new byte[Piece * 2 + 4096]; bool text, known = false; Thread.VolatileWrite(ref heard, Environment.TickCount);
            while (true)
            {
                int n = 0; while (true) { WebSocketReceiveResult r = w.ReceiveAsync(new ArraySegment<byte>(b, n, b.Length - n), CancellationToken.None).Result; Thread.VolatileWrite(ref heard, Environment.TickCount); if (r.MessageType == WebSocketMessageType.Close) return; n += r.Count; text = r.MessageType == WebSocketMessageType.Text; if (r.EndOfMessage) break; if (n == b.Length) return; }
                if (text) { string s = Encoding.UTF8.GetString(b, 0, n); if (s == "pong") continue; object o; try { o = Ai.Js().DeserializeObject(s); } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; } string ask = Ai.Get(o, "ask") as string; if (ask != null && !known && ask.Length < 100) { Send(Encoding.UTF8.GetBytes(Ai.Js().Serialize(Ai.Map("key", Self.Short(self.Public), "seal", Self.Short(self.Seal), "sign", Self.Short(self.Answer(ask))))), true); continue; } if (Ai.Get(o, "ok") != null) { known = true; State = "on"; Trouble = null; Tell_("on"); Action go = Ready; if (go != null) ThreadPool.QueueUserWorkItem(delegate { go(); }); } continue; }
                if (!known || n < 5) return; uint id = BitConverter.ToUInt32(b, 0); byte what = b[4]; Caller c; lock (on) on.TryGetValue(id, out c); if (what == 1) { lock (on) { if (c == null && on.Count < 32) on[id] = new Caller(this, id); } } else if (what == 3) { lock (on) on.Remove(id); if (c != null) c.Dispose(); } else if (what == 4) { byte[] m = new byte[n - 5]; Buffer.BlockCopy(b, 5, m, 0, m.Length); if (Interlocked.Increment(ref letters) > 8) Interlocked.Decrement(ref letters); else ThreadPool.QueueUserWorkItem(delegate { try { Letter(id, m); } finally { Interlocked.Decrement(ref letters); } }); } else if (what == 5) { byte[] m = new byte[n - 5]; Buffer.BlockCopy(b, 5, m, 0, m.Length); ThreadPool.QueueUserWorkItem(delegate { bool ok = Left == null || Left(m); if (ok) try { Pack(id, 5, new byte[0]); } catch (AggregateException) { } catch (InvalidOperationException) { } catch (WebSocketException) { } }); } else if (what == 6) Pack(id, 6, new byte[0]); else if (what == 2 && c != null) { byte[] m = new byte[n - 5]; Buffer.BlockCopy(b, 5, m, 0, m.Length); c.Got(m); }
            }
        }
        void Beat() { if (State != "on") return; if (unchecked(Environment.TickCount - Thread.VolatileRead(ref heard)) > 75000) { ClientWebSocket l = line; if (l != null) l.Abort(); return; } try { Send(Encoding.ASCII.GetBytes("ping"), true); } catch (AggregateException) { } catch (InvalidOperationException) { } catch (WebSocketException) { } }
        void Send(byte[] m, bool text) { lock (pen) { if (line == null) throw new InvalidOperationException(); line.SendAsync(new ArraySegment<byte>(m), text ? WebSocketMessageType.Text : WebSocketMessageType.Binary, true, CancellationToken.None).Wait(); } }
        void Pack(uint id, byte what, byte[] m) { byte[] r = new byte[5 + m.Length]; Buffer.BlockCopy(BitConverter.GetBytes(id), 0, r, 0, 4); r[4] = what; Buffer.BlockCopy(m, 0, r, 5, m.Length); Send(r, false); }
        /// Something for the relay itself: 7 who may leave letters, 8 what to ring if this computer does not answer.
        internal void Say(byte what, byte[] m) { Pack(0, what, m); }
        void Letter(uint id, byte[] m)
        {
            KeyValuePair<int, string> r = new KeyValuePair<int, string>(404, ""); try { int cut = Array.IndexOf(m, (byte)10); if (cut > 0 && Hook != null) { byte[] body = new byte[m.Length - cut - 1]; Buffer.BlockCopy(m, cut + 1, body, 0, body.Length); r = Hook(Ai.Js().DeserializeObject(Encoding.UTF8.GetString(m, 0, cut)), body); } } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { } catch (CryptographicException) { r = new KeyValuePair<int, string>(403, ""); }
            try { Pack(id, 4, Greeting.Join(new byte[] { (byte)r.Key, (byte)(r.Key >> 8) }, Encoding.UTF8.GetBytes(r.Value ?? ""))); } catch (AggregateException) { } catch (InvalidOperationException) { } catch (WebSocketException) { }
        }
        /// Introductions cost work, so strangers get a few a minute between them all.
        bool Room() { int m = Environment.TickCount / 60000; if (m != minute) { minute = m; calls = 0; } return ++calls <= 60; }
        /// Whoever was taken out in Ajustes leaves at once.
        internal void Look() { List<Caller> gone = new List<Caller>(); lock (on) foreach (Caller c in on.Values) if (c.Who != null && Known(c.Who.Print) == null) gone.Add(c); foreach (Caller c in gone) c.Leave(1); Part_(false); }
        static Guest Known(string print) { return Phones.Box.Now.Door.Guests.Find(delegate(Guest g) { return g.Net && g.Print == print; }); }
        internal int Callers { get { lock (on) return on.Count; } }
        // ---- without the relay in the middle
        const int Lines = 4; readonly List<Caller> close = new List<Caller>();
        /// A phone that is already inside asks for a straight line. What it opens is a second conversation, with its own introduction, and only that same phone may speak in it. null: not allowed here, or the request is not one.
        internal Dictionary<string, object> Near(Guest g, object body)
        {
            if (!Phones.Box.Now.Door.Straight || off.WaitOne(0)) return null; Dictionary<string, object> answer; Straight s = Straight.Make(body, out answer); if (s == null) return null; Caller c = new Caller(this, s, g.Print); s.Heard = c.Got; s.Ended = delegate { lock (close) close.Remove(c); c.Dispose(); };
            List<Caller> old = new List<Caller>(); lock (close) { foreach (Caller x in close) if (x.For == g.Print) old.Add(x); foreach (Caller x in old) close.Remove(x); while (close.Count >= Lines) { old.Add(close[0]); close.RemoveAt(0); } close.Add(c); } foreach (Caller x in old) x.Dispose(); if (off.WaitOne(0)) { c.Dispose(); return null; } return answer;
        }
        /// all: the line with the relay itself is ending. Otherwise only who is no longer invited, or everybody when the switch went off.
        void Part_(bool all) { List<Caller> gone = new List<Caller>(); bool may = Phones.Box.Now.Door.Straight; lock (close) { foreach (Caller c in close) if (all || !may || Known(c.For) == null) gone.Add(c); foreach (Caller c in gone) close.Remove(c); } foreach (Caller c in gone) c.Dispose(); }
        public void Dispose() { off.Set(); Part_(true); System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= Moved; if (beat != null) beat.Dispose(); Hang(); }

        /// One phone on the line.
        sealed class Caller : IDisposable
        {
            readonly Cable cable; readonly uint id; Tunnel tunnel; bool first, sure; string print; internal volatile Guest Who; volatile bool over; readonly object pen = new object(); int busy; readonly Dictionary<uint, MemoryStream> coming = new Dictionary<uint, MemoryStream>(); readonly Dictionary<uint, Semaphore> room = new Dictionary<uint, Semaphore>(); long held;
            public Caller(Cable w, uint i) { cable = w; id = i; }
            readonly Straight near; internal readonly string For; public Caller(Cable w, Straight s, string print_) { cable = w; near = s; For = print_; }
            /// By the straight line, or by the relay.
            void Put(byte[] m) { if (near == null) cable.Pack(id, 2, m); else if (!near.Say(m)) throw new InvalidOperationException(); }
            public void Dispose() { over = true; if (near != null) near.Dispose(); lock (pen) if (tunnel != null) tunnel.Dispose(); lock (room) foreach (Semaphore s in room.Values) try { s.Release(); } catch (SemaphoreFullException) { } catch (ObjectDisposedException) { } }
            /// why: 1 not known here, 2 the invitation is over, 3 something did not match.
            internal void Leave(byte why) { if (near != null) { lock (cable.close) cable.close.Remove(this); Dispose(); return; } lock (cable.on) cable.on.Remove(id); Dispose(); try { cable.Pack(id, 3, new byte[] { why }); } catch (AggregateException) { } catch (InvalidOperationException) { } catch (WebSocketException) { } }
            internal void Got(byte[] m)
            {
                try { if (over) return; if (tunnel == null) { Greet(m); return; } byte[] t; t = tunnel.Open(m); if (!sure) { Sure(t); return; } Part(t); }
                catch (CryptographicException) { Leave(3); } catch (InvalidOperationException) { Leave(3); }
            }
            void Greet(byte[] m)
            {
                if (m.Length < 1 || m.Length > 2048 || !cable.Room()) { Leave(3); return; } first = m[0] == 1; if (near != null && first) { Leave(3); return; } Door d = Phones.Box.Now.Door; if (!first && m[0] != 2) { Leave(3); return; } if (first && !d.Invites(DateTime.Now)) { Leave(2); return; }
                using (Greeting g = new Greeting(false, cable.self.Key, null, first ? Self.Long(d.Secret) : null, Self.About(cable.self.Box))) { byte[] b = new byte[m.Length - 1]; Buffer.BlockCopy(m, 1, b, 0, b.Length); g.Hear(b); print = Self.Short(g.Caller); if (!first && Known(print) == null || near != null && print != For) { Leave(1); return; } byte[] r = g.Reply(new byte[0]); tunnel = g.Done(); Put(r); }
            }
            /// The first message proves that this is not a copy of an old call. Only now a new device is written down.
            void Sure(byte[] t)
            {
                sure = true; if (first) { object o; try { o = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(t)); } catch (ArgumentException) { o = null; } string who = Board.Person(Ai.Get(o, "who") as string), p = print; bool ok = false; Phones.Box.Edit(delegate(Phones x) { Door d = x.Door; if (!d.Invites(DateTime.Now)) return; ok = true; if (++d.Used >= 3) d.Secret = null; d.Guests.RemoveAll(delegate(Guest g) { return g.Print == p; }); if (d.Guests.Count >= 12) d.Guests.RemoveAt(0); d.Guests.Add(new Guest { Print = p, Net = true, Who = who, Since = Store.Stamp(DateTime.Now), Last = Store.Stamp(DateTime.Now) }); }); if (!ok) { Leave(2); return; } }
                Who = Known(print); if (Who == null) { Leave(1); return; } Tell(0, 1, new byte[0], 0, 0);
            }
            /// A request comes in pieces: four bytes with its number, one that says if it is the last (1), more (0) or that pieces of an answer arrived (2), and the text.
            void Part(byte[] t)
            {
                if (t.Length < 5) { Leave(3); return; } uint n = BitConverter.ToUInt32(t, 0); byte kind = t[4]; if (kind == 2) { Semaphore s; lock (room) room.TryGetValue(n, out s); if (s != null) try { s.Release(Ahead / 2); } catch (SemaphoreFullException) { } catch (ObjectDisposedException) { } return; }
                MemoryStream m; if (!coming.TryGetValue(n, out m)) { if (coming.Count >= Most) { Leave(3); return; } coming[n] = m = new MemoryStream(); } held += t.Length - 5; if (held > Biggest) { Leave(3); return; } m.Write(t, 5, t.Length - 5); if (kind != 1) return; coming.Remove(n); held -= m.Length; if (Interlocked.Increment(ref busy) > Most) { Leave(3); return; }
                m.Position = 0; ThreadPool.QueueUserWorkItem(delegate { try { Guest g = Known(print); if (g == null) { Leave(1); return; } using (MemoryStream o = new MemoryStream()) { cable.serve(m, o, g); Give(n, o.GetBuffer(), (int)o.Length); } } catch (IOException) { } catch (AggregateException) { } catch (InvalidOperationException) { } catch (WebSocketException) { } catch (CryptographicException) { } finally { Interlocked.Decrement(ref busy); m.Dispose(); } });
            }
            /// The answer goes in pieces, never more than 32 ahead of what the phone said that arrived: a slow phone does not fill the memory of the relay.
            void Give(uint n, byte[] b, int size)
            {
                using (Semaphore s = new Semaphore(Ahead, Ahead)) { lock (room) room[n] = s; try { int at = 0; do { if (!s.WaitOne(45000) || over) return; int k = Math.Min(Piece, size - at); Tell(n, (byte)(at + k >= size ? 1 : 0), b, at, k); at += k; } while (at < size); } finally { lock (room) room.Remove(n); } }
            }
            /// The number of the message and its place in the line have to agree, so both happen under the same lock.
            void Tell(uint n, byte last, byte[] b, int at, int size) { byte[] t = new byte[5 + size]; Buffer.BlockCopy(BitConverter.GetBytes(n), 0, t, 0, 4); t[4] = last; Buffer.BlockCopy(b, at, t, 5, size); lock (pen) { if (over) return; Put(tunnel.Shut(t)); } }
        }
    }
}
