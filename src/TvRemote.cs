using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace BoxBox
{
    /// Google TV and Android TV remote control protocol v2 (pairing on 6467, commands on 6466).
    /// Messages are varint length-prefixed protobuf frames over mutual TLS with a self-signed client certificate.
    static class TvRemote
    {
        internal const string Slot = "atv";
        internal const int RemotePort = 6466, PairPort = 6467;
        const int MaxFrame = 131072, ProtocolVersion = 2, StatusOk = 200, StatusBadSecret = 402;
        const int ActiveCode = 622, RoleInput = 1, EncodingHex = 3, CodeLength = 6;
        const int DirStartLong = 1, DirEndLong = 2, DirShort = 3;
        static readonly object certGate = new object();

        /// Android KeyEvent integer codes used by RemoteKeyInject.
        internal static class Key
        {
            internal const int Home = 3, Back = 4, Up = 19, Down = 20, Left = 21, Right = 22, Ok = 23;
            internal const int VolumeUp = 24, VolumeDown = 25, Power = 26, Enter = 66, Del = 67;
            internal const int PlayPause = 85, Stop = 86, Mute = 164, Sleep = 223, Wakeup = 224;
        }

        // ---- small protobuf encoder/decoder with no external library
        internal sealed class Field
        {
            internal int Id, Wire; internal ulong Num; internal byte[] Raw;
            internal string Text { get { return Raw == null ? "" : Encoding.UTF8.GetString(Raw); } }
        }

        internal sealed class Proto
        {
            readonly MemoryStream m = new MemoryStream();
            void Var(ulong v) { while (v > 127) { m.WriteByte((byte)((v & 127) | 128)); v >>= 7; } m.WriteByte((byte)v); }
            void Tag(int field, int wire) { Var((ulong)(field << 3 | wire)); }
            internal Proto Varint(int field, ulong v) { Tag(field, 0); Var(v); return this; }
            internal Proto Int(int field, int v) { return Varint(field, unchecked((ulong)(long)v)); }
            internal Proto Bool(int field, bool v) { return Varint(field, v ? 1UL : 0UL); }
            internal Proto Bytes(int field, byte[] b) { b = b ?? new byte[0]; Tag(field, 2); Var((ulong)b.Length); m.Write(b, 0, b.Length); return this; }
            internal Proto Str(int field, string s) { return Bytes(field, Encoding.UTF8.GetBytes(s ?? "")); }
            internal Proto Sub(int field, Proto sub) { return Bytes(field, sub == null ? new byte[0] : sub.Done()); }
            internal byte[] Done() { return m.ToArray(); }

            static bool ReadVar(byte[] b, ref int i, out ulong v)
            {
                v = 0; int shift = 0;
                for (int n = 0; n < 10; n++)
                {
                    if (i >= b.Length) return false;
                    byte x = b[i++];
                    v |= ((ulong)(x & 127)) << shift;
                    if (x < 128) return true;
                    shift += 7;
                }
                return false;
            }
            /// Decodes every field it can read safely. Never throws on truncated or hostile input.
            internal static List<Field> Read(byte[] b)
            {
                List<Field> l = new List<Field>(); if (b == null || b.Length == 0) return l;
                int i = 0;
                while (i < b.Length && l.Count < 256)
                {
                    ulong tag; if (!ReadVar(b, ref i, out tag)) break;
                    int id = (int)(tag >> 3), wire = (int)(tag & 7); if (id <= 0) break;
                    if (wire == 0) { ulong v; if (!ReadVar(b, ref i, out v)) break; l.Add(new Field { Id = id, Wire = 0, Num = v }); }
                    else if (wire == 1) { if (b.Length - i < 8) break; byte[] r = new byte[8]; Buffer.BlockCopy(b, i, r, 0, 8); i += 8; l.Add(new Field { Id = id, Wire = 1, Raw = r }); }
                    else if (wire == 2) { ulong n; if (!ReadVar(b, ref i, out n) || n > (ulong)(b.Length - i)) break; int len = (int)n; byte[] r = new byte[len]; Buffer.BlockCopy(b, i, r, 0, len); i += len; l.Add(new Field { Id = id, Wire = 2, Raw = r }); }
                    else if (wire == 5) { if (b.Length - i < 4) break; byte[] r = new byte[4]; Buffer.BlockCopy(b, i, r, 0, 4); i += 4; l.Add(new Field { Id = id, Wire = 5, Raw = r }); }
                    else break;
                }
                return l;
            }
            internal static Field Find(List<Field> l, int id) { if (l == null) return null; return l.Find(delegate(Field f) { return f.Id == id; }); }
            internal static bool Has(List<Field> l, int id) { return Find(l, id) != null; }
            internal static ulong Num(List<Field> l, int id, ulong fallback) { Field f = Find(l, id); return f != null && f.Wire == 0 ? f.Num : fallback; }
            internal static int IntOf(List<Field> l, int id, int fallback) { Field f = Find(l, id); return f != null && f.Wire == 0 ? unchecked((int)f.Num) : fallback; }
            internal static byte[] Raw(List<Field> l, int id) { Field f = Find(l, id); return f != null && f.Wire == 2 ? f.Raw : null; }
            internal static string Text(List<Field> l, int id) { Field f = Find(l, id); return f != null && f.Wire == 2 ? f.Text : null; }
            internal static List<Field> SubOf(List<Field> l, int id) { byte[] r = Raw(l, id); return r == null ? null : Read(r); }
        }

        // ---- varint length-prefixed framing over stream
        internal static void WriteFrame(Stream s, byte[] payload)
        {
            if (payload == null) payload = new byte[0];
            if (payload.Length > MaxFrame) throw new ArgumentException("frame");
            MemoryStream m = new MemoryStream(payload.Length + 5);
            int n = payload.Length;
            while (n > 127) { m.WriteByte((byte)((n & 127) | 128)); n >>= 7; }
            m.WriteByte((byte)n);
            m.Write(payload, 0, payload.Length);
            byte[] all = m.ToArray();
            s.Write(all, 0, all.Length);
            s.Flush();
        }
        internal static byte[] ReadFrame(Stream s)
        {
            int size = 0, shift = 0;
            for (int n = 0; ; n++)
            {
                if (n >= 5) throw new IOException("varint");
                int x = s.ReadByte(); if (x < 0) throw new IOException("eof");
                size |= (x & 127) << shift;
                if (x < 128) break;
                shift += 7;
            }
            if (size < 1 || size > MaxFrame) throw new IOException("size");
            byte[] b = new byte[size]; int have = 0;
            while (have < size) { int k = s.Read(b, have, size - have); if (k <= 0) throw new IOException("eof"); have += k; }
            return b;
        }

        // ---- self-signed certificate kept encrypted in the program's secret store
        internal static X509Certificate2 MakeCert(string commonName)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                CertificateRequest req = new CertificateRequest(new X500DistinguishedName("CN=" + commonName), rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
                req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
                using (X509Certificate2 temp = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10)))
                {
                    byte[] pfx = temp.Export(X509ContentType.Pfx, "");
                    // Re-import into a Schannel-readable key set so SslStream can use the private key on Windows.
                    return new X509Certificate2(pfx, "", X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.Exportable);
                }
            }
        }
        internal static X509Certificate2 Cert()
        {
            lock (certGate)
            {
                string saved = Pockets.Get(Slot, "cert");
                if (!string.IsNullOrEmpty(saved))
                {
                    try { byte[] pfx = Convert.FromBase64String(saved); return new X509Certificate2(pfx, "", X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.Exportable); }
                    catch (FormatException) { } catch (CryptographicException) { }
                }
                X509Certificate2 made = MakeCert("BoxBox");
                byte[] bytes = made.Export(X509ContentType.Pfx, "");
                if (!Pockets.Put(Slot, "cert", Convert.ToBase64String(bytes))) { made.Dispose(); throw new HomeTrouble(Lang.T("Não consegui guardar a chave.")); }
                return made;
            }
        }
        internal static bool Paired(Thing t) { return t != null && t.Id != null && Pockets.Get(Slot, "paired:" + t.Id) != null; }
        /// The television that was paired is known by its own certificate. Another one in the same address is refused before anything is said to it.
        internal static string Mark(X509Certificate2 c) { using (SHA256 h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(c.RawData)); }
        internal static void Forget(string id) { if (id != null) Pockets.Put(Slot, "paired:" + id, null); }

        // ---- pairing secret: SHA-256(clientMod || clientExp || serverMod || serverExp || code[1..2])
        static byte[] TrimZero(byte[] b)
        {
            if (b == null || b.Length == 0) return new byte[0];
            int i = 0; while (i < b.Length - 1 && b[i] == 0) i++;
            if (i == 0) return b;
            byte[] r = new byte[b.Length - i]; Buffer.BlockCopy(b, i, r, 0, r.Length); return r;
        }
        internal static byte[] ParseCode(string code)
        {
            string s = (code ?? "").Replace(" ", "").Replace("-", "").Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9A-Fa-f]{6}$")) return null;
            byte[] b = new byte[3];
            for (int i = 0; i < 3; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }
        internal static byte[] Secret(X509Certificate2 clientCert, X509Certificate2 serverCert, byte[] codeBytes)
        {
            if (clientCert == null || serverCert == null || codeBytes == null || codeBytes.Length != 3) throw new ArgumentException("secret");
            using (RSA c = clientCert.GetRSAPublicKey()) using (RSA s = serverCert.GetRSAPublicKey())
            {
                if (c == null || s == null) throw new CryptographicException("rsa");
                RSAParameters cp = c.ExportParameters(false), sp = s.ExportParameters(false);
                byte[] cm = TrimZero(cp.Modulus), ce = TrimZero(cp.Exponent), sm = TrimZero(sp.Modulus), se = TrimZero(sp.Exponent);
                using (SHA256 h = SHA256.Create())
                {
                    h.TransformBlock(cm, 0, cm.Length, null, 0);
                    h.TransformBlock(ce, 0, ce.Length, null, 0);
                    h.TransformBlock(sm, 0, sm.Length, null, 0);
                    h.TransformBlock(se, 0, se.Length, null, 0);
                    h.TransformFinalBlock(codeBytes, 1, 2);
                    return h.Hash;
                }
            }
        }

        // ---- mutual TLS connection helper
        static SslStream Dial(TcpClient c, string ip, int port, X509Certificate2 clientCert, int ms, out X509Certificate2 serverCert)
        {
            if (!Yard.Home(ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede."));
            try
            {
                IAsyncResult r = c.BeginConnect(ip, port, null, null);
                if (!r.AsyncWaitHandle.WaitOne(4000)) { c.Close(); throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); }
                c.EndConnect(r);
            }
            catch (SocketException) { c.Close(); throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); }
            c.ReceiveTimeout = c.SendTimeout = ms;
            SslStream ssl = new SslStream(c.GetStream(), false, delegate { return true; }, delegate { return clientCert; });
            ssl.AuthenticateAsClient(ip, new X509CertificateCollection(new X509Certificate[] { clientCert }), (SslProtocols)3072, false);
            if (ssl.RemoteCertificate == null) throw new AuthenticationException("cert");
            serverCert = new X509Certificate2(ssl.RemoteCertificate);
            return ssl;
        }
        static HomeTrouble Map(Exception e)
        {
            if (e is HomeTrouble) return (HomeTrouble)e;
            if (e is AuthenticationException) return new HomeTrouble(Lang.T("O aparelho recusou a conversa."));
            if (e is IOException || e is SocketException || e is ObjectDisposedException) return new HomeTrouble(Lang.T("O aparelho parou de responder."));
            return new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo."));
        }
        static int PortOf(Thing t, int fallback)
        {
            int p; return t != null && int.TryParse(t.Door("androidtv"), out p) && p > 0 && p <= 65535 ? p : fallback;
        }

        // ---- pairing session (port 6467, pairingmessage.proto)
        internal sealed class PairSession : IDisposable
        {
            readonly TcpClient tcp; readonly SslStream ssl; readonly X509Certificate2 clientCert; readonly bool ownsCert; readonly string deviceId;
            internal readonly X509Certificate2 ServerCert;
            internal string ServerName { get; private set; }
            internal PairSession(TcpClient tcp, SslStream ssl, X509Certificate2 clientCert, bool ownsCert, X509Certificate2 serverCert, string serverName, string deviceId)
            {
                this.tcp = tcp; this.ssl = ssl; this.clientCert = clientCert; this.ownsCert = ownsCert; this.ServerCert = serverCert; this.ServerName = serverName; this.deviceId = deviceId;
            }
            /// Sends the 6-digit hex code shown on the TV screen and completes pairing.
            internal void Finish(string code)
            {
                byte[] cb = ParseCode(code);
                if (cb == null) throw new HomeTrouble(Lang.T("O código não confere. Confira na tela da TV e tente de novo."));
                byte[] hash = Secret(clientCert, ServerCert, cb);
                if (hash[0] != cb[0]) throw new HomeTrouble(Lang.T("O código não confere. Confira na tela da TV e tente de novo."));
                try
                {
                    Proto msg = new Proto().Int(1, ProtocolVersion).Int(2, StatusOk).Sub(40, new Proto().Bytes(1, hash));
                    WriteFrame(ssl, msg.Done());
                    List<Field> ack = Proto.Read(ReadFrame(ssl));
                    int st = Proto.IntOf(ack, 2, 0);
                    if (st == StatusBadSecret) throw new HomeTrouble(Lang.T("O código não confere. Confira na tela da TV e tente de novo."));
                    if (st != StatusOk || !Proto.Has(ack, 41)) throw new HomeTrouble(Lang.T("A TV recusou o pareamento."));
                    if (deviceId != null && !Pockets.Put(Slot, "paired:" + deviceId, Mark(ServerCert))) throw new HomeTrouble(Lang.T("Não consegui guardar a chave."));
                }
                catch (Exception e) { throw Map(e); }
            }
            public void Dispose()
            {
                try { ssl.Dispose(); } catch (IOException) { } catch (ObjectDisposedException) { }
                tcp.Close();
                ServerCert.Dispose();
                if (ownsCert) clientCert.Dispose();
            }
        }

        internal static PairSession BeginPair(Thing t, string clientName = "Box Box", int ms = 15000)
        {
            if (t == null) throw new ArgumentNullException("t");
            Lan.Settle(t);
            return BeginPair(t.Ip, PairPort, clientName, ms, t.Id, null, false);
        }
        internal static PairSession BeginPair(string ip, int port, string clientName, int ms)
        {
            return BeginPair(ip, port, clientName, ms, null, null, false);
        }
        internal static PairSession BeginPair(string ip, int port, string clientName, int ms, string deviceId, X509Certificate2 customCert, bool keepCert)
        {
            TcpClient tcp = new TcpClient();
            X509Certificate2 client = customCert ?? Cert(); bool owns = customCert == null || !keepCert;
            X509Certificate2 server = null; SslStream ssl = null;
            try
            {
                ssl = Dial(tcp, ip, port, client, ms, out server);
                Proto req = new Proto().Int(1, ProtocolVersion).Int(2, StatusOk).Sub(10, new Proto().Str(1, "BoxBox").Str(2, string.IsNullOrEmpty(clientName) ? "Box Box" : clientName));
                WriteFrame(ssl, req.Done());
                List<Field> ack = Proto.Read(ReadFrame(ssl));
                if (Proto.IntOf(ack, 2, 0) != StatusOk || !Proto.Has(ack, 11)) throw new HomeTrouble(Lang.T("A TV recusou o pareamento."));
                string serverName = Proto.Text(Proto.SubOf(ack, 11), 1);

                Proto enc = new Proto().Int(1, EncodingHex).Int(2, CodeLength);
                Proto opt = new Proto().Int(1, ProtocolVersion).Int(2, StatusOk).Sub(20, new Proto().Sub(1, enc).Int(3, RoleInput));
                WriteFrame(ssl, opt.Done());
                List<Field> optAck = Proto.Read(ReadFrame(ssl));
                if (Proto.IntOf(optAck, 2, 0) != StatusOk || !Proto.Has(optAck, 20)) throw new HomeTrouble(Lang.T("A TV recusou o pareamento."));

                Proto cfg = new Proto().Int(1, ProtocolVersion).Int(2, StatusOk).Sub(30, new Proto().Sub(1, new Proto().Int(1, EncodingHex).Int(2, CodeLength)).Int(2, RoleInput));
                WriteFrame(ssl, cfg.Done());
                List<Field> cfgAck = Proto.Read(ReadFrame(ssl));
                if (Proto.IntOf(cfgAck, 2, 0) != StatusOk || !Proto.Has(cfgAck, 31)) throw new HomeTrouble(Lang.T("A TV recusou o pareamento."));
                return new PairSession(tcp, ssl, client, owns, server, serverName, deviceId);
            }
            catch (Exception e)
            {
                if (ssl != null) try { ssl.Dispose(); } catch (IOException) { }
                tcp.Close();
                if (server != null) server.Dispose();
                if (owns) client.Dispose();
                throw Map(e);
            }
        }
        internal static void Pair(Thing t, Func<string> askCode, int ms = 15000)
        {
            if (askCode == null) throw new ArgumentNullException("askCode");
            using (PairSession s = BeginPair(t, "Box Box", ms)) s.Finish(askCode());
        }

        // ---- remote control session (port 6466, remotemessage.proto)
        internal sealed class RemoteSession : IDisposable
        {
            readonly TcpClient tcp; readonly SslStream ssl; readonly X509Certificate2 clientCert, serverCert; readonly bool ownsCert;
            internal bool IsOn { get; private set; }
            internal int Volume { get; private set; }
            internal int VolumeMax { get; private set; }
            internal bool Muted { get; private set; }
            internal int ImeCounter { get; private set; }
            internal int FieldCounter { get; private set; }
            internal int FieldStart { get; private set; }
            internal int FieldEnd { get; private set; }
            internal string CurrentApp { get; private set; }
            internal string FieldText { get; private set; }

            internal RemoteSession(TcpClient tcp, SslStream ssl, X509Certificate2 clientCert, bool ownsCert, X509Certificate2 serverCert)
            {
                this.tcp = tcp; this.ssl = ssl; this.clientCert = clientCert; this.ownsCert = ownsCert; this.serverCert = serverCert;
                Volume = -1; VolumeMax = -1;
            }
            internal void Handshake()
            {
                bool started = false;
                for (int i = 0; i < 40 && !started; i++)
                {
                    List<Field> f = Proto.Read(ReadFrame(ssl));
                    if (f.Count == 0) throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo."));
                    started |= Handle(f);
                }
                if (!started) throw new HomeTrouble(Lang.T("O aparelho parou de responder."));
            }
            /// Handles incoming state, ping and IME updates. Returns true when RemoteStart arrives.
            bool Handle(List<Field> f)
            {
                if (Proto.Has(f, 3)) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
                if (Proto.Has(f, 1))
                {
                    Proto info = new Proto().Str(1, "Box Box").Str(2, "Box Box").Int(3, 1).Str(4, "1").Str(5, "boxbox").Str(6, "1.0");
                    Proto reply = new Proto().Sub(1, new Proto().Int(1, ActiveCode).Sub(2, info));
                    WriteFrame(ssl, reply.Done());
                }
                if (Proto.Has(f, 2)) WriteFrame(ssl, new Proto().Sub(2, new Proto().Int(1, ActiveCode)).Done());
                if (Proto.Has(f, 8))
                {
                    List<Field> ping = Proto.SubOf(f, 8);
                    int val = Proto.IntOf(ping, 1, 0);
                    WriteFrame(ssl, new Proto().Sub(9, new Proto().Int(1, val)).Done());
                }
                if (Proto.Has(f, 50))
                {
                    List<Field> v = Proto.SubOf(f, 50);
                    VolumeMax = Proto.IntOf(v, 6, VolumeMax);
                    Volume = Proto.IntOf(v, 7, Volume);
                    Muted = Proto.Num(v, 8, Muted ? 1UL : 0UL) != 0;
                }
                if (Proto.Has(f, 20))
                {
                    List<Field> ime = Proto.SubOf(f, 20);
                    List<Field> app = Proto.SubOf(ime, 1);
                    if (app != null)
                    {
                        ImeCounter = Proto.IntOf(app, 1, ImeCounter);
                        string pkg = Proto.Text(app, 12); if (!string.IsNullOrEmpty(pkg)) CurrentApp = pkg;
                    }
                    ReadField(Proto.SubOf(ime, 2));
                }
                if (Proto.Has(f, 22))
                {
                    List<Field> show = Proto.SubOf(f, 22);
                    ReadField(Proto.SubOf(show, 2));
                }
                if (Proto.Has(f, 40))
                {
                    List<Field> s = Proto.SubOf(f, 40);
                    IsOn = Proto.Num(s, 1, 0) != 0;
                    return true;
                }
                return false;
            }
            void ReadField(List<Field> tf)
            {
                if (tf == null) return;
                FieldCounter = Proto.IntOf(tf, 1, FieldCounter);
                string val = Proto.Text(tf, 2); if (val != null) FieldText = val;
                FieldStart = Proto.IntOf(tf, 3, FieldStart);
                FieldEnd = Proto.IntOf(tf, 4, FieldEnd);
            }
            /// Closing with something of the television still unread can throw away the key that was just sent: hears what is left before hanging up.
            internal void Rest() { try { for (int i = 0; i < 6 && Poll(150); i++) { } } catch (HomeTrouble) { } }
            internal bool Poll(int timeoutMs)
            {
                int prev = tcp.ReceiveTimeout;
                try
                {
                    tcp.ReceiveTimeout = Math.Max(50, timeoutMs);
                    Handle(Proto.Read(ReadFrame(ssl)));
                    return true;
                }
                catch (IOException) { return false; }
                finally { try { tcp.ReceiveTimeout = prev; } catch (ObjectDisposedException) { } }
            }
            internal void SendKey(int keyCode, int direction)
            {
                try { WriteFrame(ssl, new Proto().Sub(10, new Proto().Int(1, keyCode).Int(2, direction)).Done()); }
                catch (Exception e) { throw Map(e); }
            }
            internal void SendKey(int keyCode) { SendKey(keyCode, DirShort); }
            internal void SetPower(bool on) { if (on && !IsOn) { SendKey(Key.Power); IsOn = true; } else if (!on && IsOn) { SendKey(Key.Power); IsOn = false; } }
            internal void SendAction(string action)
            {
                switch ((action ?? "").ToLowerInvariant())
                {
                    case "power": SendKey(Key.Power); break;
                    case "on": SetPower(true); break;
                    case "off": SetPower(false); break;
                    case "up": SendKey(Key.Up); break;
                    case "down": SendKey(Key.Down); break;
                    case "left": SendKey(Key.Left); break;
                    case "right": SendKey(Key.Right); break;
                    case "ok": SendKey(Key.Ok); break;
                    case "back": SendKey(Key.Back); break;
                    case "home": SendKey(Key.Home); break;
                    case "vol_up": case "volume_up": SendKey(Key.VolumeUp); break;
                    case "vol_down": case "volume_down": SendKey(Key.VolumeDown); break;
                    case "mute": SendKey(Key.Mute); break;
                    case "play": case "pause": SendKey(Key.PlayPause); break;
                    case "stop": SendKey(Key.Stop); break;
                    case "enter": SendKey(Key.Enter); break;
                    case "del": case "backspace": SendKey(Key.Del); break;
                    default: throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede."));
                }
            }
            internal void LaunchApp(string link)
            {
                if (string.IsNullOrEmpty(link) || link.Length > 2048 || link.IndexOfAny(new char[] { '\r', '\n', '\0' }) >= 0) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
                try { WriteFrame(ssl, new Proto().Sub(90, new Proto().Str(1, link)).Done()); }
                catch (Exception e) { throw Map(e); }
            }
            internal void SendText(string text)
            {
                if (text == null) return;
                if (text.Length > 4096) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
                Proto edit = new Proto().Int(1, 0).Sub(2, new Proto().Int(1, FieldStart).Int(2, FieldEnd).Str(3, text));
                Proto batch = new Proto().Int(1, ImeCounter).Int(2, FieldCounter).Sub(3, edit);
                try
                {
                    WriteFrame(ssl, new Proto().Sub(21, batch).Done());
                    FieldStart = FieldEnd = FieldStart + text.Length;
                    FieldText = text;
                }
                catch (Exception e) { throw Map(e); }
            }
            public void Dispose()
            {
                try { ssl.Dispose(); } catch (IOException) { } catch (ObjectDisposedException) { }
                tcp.Close();
                serverCert.Dispose();
                if (ownsCert) clientCert.Dispose();
            }
        }

        internal static RemoteSession Connect(Thing t, int ms = 10000)
        {
            if (t == null) throw new ArgumentNullException("t");
            string mark = t.Id == null ? null : Pockets.Get(Slot, "paired:" + t.Id); if (mark == null) throw new HomeTrouble(Lang.T("O aparelho recusou a conversa.")); Lan.Settle(t);
            return Connect(t.Ip, PortOf(t, RemotePort), ms, null, false, mark);
        }
        internal static RemoteSession Connect(string ip, int port, int ms)
        {
            return Connect(ip, port, ms, null, false);
        }
        internal static RemoteSession Connect(string ip, int port, int ms, X509Certificate2 customCert, bool keepCert, string mark = null)
        {
            TcpClient tcp = new TcpClient();
            X509Certificate2 client = customCert ?? Cert(); bool owns = customCert == null || !keepCert;
            X509Certificate2 server = null; SslStream ssl = null;
            try
            {
                ssl = Dial(tcp, ip, port, client, ms, out server);
                if (mark != null && Mark(server) != mark) throw new HomeTrouble(Lang.T("O aparelho recusou a conversa."));
                RemoteSession s = new RemoteSession(tcp, ssl, client, owns, server);
                s.Handshake();
                return s;
            }
            catch (Exception e)
            {
                if (ssl != null) try { ssl.Dispose(); } catch (IOException) { }
                tcp.Close();
                if (server != null) server.Dispose();
                if (owns) client.Dispose();
                throw Map(e);
            }
        }
        internal static void SendKey(Thing t, int keyCode) { using (RemoteSession s = Connect(t)) { s.SendKey(keyCode); s.Rest(); } }
        internal static void SendAction(Thing t, string action) { using (RemoteSession s = Connect(t)) { s.SendAction(action); s.Rest(); } }
        internal static void LaunchApp(Thing t, string link) { using (RemoteSession s = Connect(t)) { s.LaunchApp(link); s.Rest(); } }
        internal static void SendText(Thing t, string text) { using (RemoteSession s = Connect(t)) { s.SendText(text); s.Rest(); } }
    }
}
