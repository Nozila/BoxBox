using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace BoxBox
{
    sealed class HomeTrouble : Exception { public HomeTrouble(string say) : base(say) { } }

    /// What each device gave after the person said yes on it. Encrypted like every other key, one file for each kind.
    static class Pockets
    {
        static readonly object gate = new object(); static Dictionary<string, object> All(string slot) { try { return Ai.Js().DeserializeObject(Thinker.Key(slot) ?? "{}") as Dictionary<string, object> ?? Ai.Map(); } catch (ArgumentException) { return Ai.Map(); } catch (InvalidOperationException) { return Ai.Map(); } }
        internal static string Get(string slot, string id) { lock (gate) return Ai.Get(All(slot), id) as string; } internal static bool Put(string slot, string id, string value) { lock (gate) { Dictionary<string, object> d = All(slot); if (value == null) d.Remove(id); else d[id] = value; return Thinker.Keep(slot, d.Count == 0 ? "" : Ai.Js().Serialize(d)); } }
    }

    /// A small web socket, only for the televisions: they sign their own certificate, and accepting that for the whole program would open a hole in everything else.
    sealed class Line_ : IDisposable
    {
        readonly TcpClient c = new TcpClient(); readonly Stream s; static readonly RandomNumberGenerator dice = RandomNumberGenerator.Create(); static readonly ManualResetEvent never = new ManualResetEvent(false);
        internal static Stream Dial(TcpClient c, string ip, int port, bool safe, int ms) { if (!Yard.Home(ip)) throw new HomeTrouble(Lang.T("Esse endereço não é da sua rede.")); try { IAsyncResult r = c.BeginConnect(ip, port, null, null); if (!r.AsyncWaitHandle.WaitOne(4000)) { c.Close(); throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); } c.EndConnect(r); } catch (SocketException) { throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); } c.ReceiveTimeout = c.SendTimeout = ms; ThreadPool.RegisterWaitForSingleObject(never, delegate { c.Close(); }, null, Math.Max(10000, ms) * 3, true); /* one that answers a letter at a time does not hold the program */ if (!safe) return c.GetStream(); SslStream t = new SslStream(c.GetStream(), false, delegate { return true; }); t.AuthenticateAsClient(ip, null, (System.Security.Authentication.SslProtocols)3072, false); return t; }
        public Line_(string ip, int port, bool safe, string path, int ms)
        {
            try
            {
                s = Dial(c, ip, port, safe, ms); byte[] k = new byte[16]; dice.GetBytes(k); string key = Convert.ToBase64String(k); byte[] b = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.1\r\nHost: " + ip + ":" + port + "\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: " + key + "\r\nSec-WebSocket-Version: 13\r\n\r\n"); s.Write(b, 0, b.Length); s.Flush(); StringBuilder h = new StringBuilder(); while (!h.ToString().EndsWith("\r\n\r\n")) { int x = s.ReadByte(); if (x < 0 || h.Length > 8192) throw new IOException(); h.Append((char)x); }
                string want; using (SHA1 a = SHA1.Create()) want = Convert.ToBase64String(a.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"))); if (!h.ToString().StartsWith("HTTP/1.1 101") || !Regex.IsMatch(h.ToString(), @"\r\nSec-WebSocket-Accept:\s*" + Regex.Escape(want) + @"\s*\r\n", RegexOptions.IgnoreCase)) throw new HomeTrouble(Lang.T("O aparelho recusou a conversa."));
            }
            catch { c.Close(); throw; }
        }
        void Frame(int kind, byte[] t) { MemoryStream m = new MemoryStream(); m.WriteByte((byte)(0x80 | kind)); if (t.Length < 126) m.WriteByte((byte)(0x80 | t.Length)); else { if (t.Length > 65535) throw new ArgumentException("text"); m.WriteByte(0xFE); m.WriteByte((byte)(t.Length >> 8)); m.WriteByte((byte)t.Length); } byte[] k = new byte[4]; dice.GetBytes(k); m.Write(k, 0, 4); for (int i = 0; i < t.Length; i++) m.WriteByte((byte)(t[i] ^ k[i & 3])); byte[] b = m.ToArray(); s.Write(b, 0, b.Length); s.Flush(); }
        public void Say(object o) { Frame(1, Encoding.UTF8.GetBytes(Ai.Js().Serialize(o))); }
        byte[] Take(int n) { byte[] b = new byte[n]; int have = 0; while (have < n) { int k = s.Read(b, have, n - have); if (k <= 0) throw new IOException(); have += k; } return b; }
        /// The next thing it says, or null when it hangs up.
        public object Hear() { MemoryStream m = new MemoryStream(); while (true) { byte[] h = Take(2); int kind = h[0] & 15, n = h[1] & 127; if ((h[1] & 128) != 0 || n == 127) throw new IOException(); if (n == 126) { byte[] l = Take(2); n = l[0] << 8 | l[1]; } byte[] t = Take(n); if (kind == 8) return null; if (kind == 9) { Frame(10, t); continue; } if (kind == 10) continue; if (m.Length + n > 262144) throw new IOException(); m.Write(t, 0, n); if ((h[0] & 128) == 0) continue; try { return Ai.Js().DeserializeObject(Encoding.UTF8.GetString(m.ToArray())); } catch (ArgumentException) { m.SetLength(0); } catch (InvalidOperationException) { m.SetLength(0); } } }
        public void Dispose() { c.Close(); }
    }

    /// What a Google Cast device is playing right now. Position and Duration are in seconds, -1 when unavailable.
    sealed class CastNow
    {
        internal string App, Title, Artist, State;
        internal double Position = -1, Duration = -1;
        internal int Volume = -1, Commands;
        internal bool Muted;
        internal long MediaSessionId = -1;
        internal bool Playing { get { return State == "PLAYING" || State == "BUFFERING"; } }
        internal bool HasMedia { get { return State != null && MediaSessionId >= 0; } }
    }

    /// Televisions, TV boxes and speakers, each one in its own language. The first time a Samsung or an LG asks on its own screen if this computer may, and that is the only way in.
    static class Telly
    {
        internal const string Slot = "tvs"; internal static bool Plain; /* only in the tests, whose invented televisions have no certificate */ const int CastPort_ = 8009;
        static string Way(Thing t) { foreach (string k in new string[] { "roku", "samsung", "lg", "cast", "av" }) if (t.Door(k) != null) return k; return null; }
        /// What can be asked of it, in the order of the buttons.
        internal static string[] Can(Thing t) { string w = Way(t); List<string> l = new List<string>(); if (w == "roku" || w == "samsung") l.AddRange(new string[] { "down", "up", "mute", "play", "home", "off" }); else if (w == "lg") l.AddRange(new string[] { "volume", "mute", "play", "pause", "stop", "off" }); else if (w == "cast" || w == "av") l.AddRange(new string[] { "volume", "mute", "play", "pause", "stop" }); if (t.Mac != null && !Lan.Invented(t.Mac) && (w != null || t.Kind == "tv" || t.Kind == "computer")) l.Add("wake"); return l.ToArray(); }
        internal static string Name(string what) { return what == "down" ? Lang.T("Volume −") : what == "up" ? Lang.T("Volume +") : what == "mute" ? Lang.T("Mudo") : what == "play" ? Lang.T("Tocar") : what == "pause" ? Lang.T("Pausar") : what == "stop" ? Lang.T("Parar") : what == "home" ? Lang.T("Início") : what == "off" ? Lang.T("Desligar") : what == "wake" ? Lang.T("Ligar pela rede") : what == "seek" ? Lang.T("Posição") : what == "forward" ? Lang.T("Avançar") : what == "rewind" ? Lang.T("Voltar") : what == "next" ? Lang.T("Próximo") : what == "prev" ? Lang.T("Anterior") : Lang.T("Volume"); }
        static bool CastExtra(string what) { return what == "seek" || what == "forward" || what == "rewind" || what == "next" || what == "prev"; }
        /// Does it and gives back what to say, null when there is nothing to say. value: only for the volume, 0 to 100, or -1 to ask how it is; for Cast seek/forward/rewind, seconds.
        internal static string Do(Thing t, string what, int value, out int volume)
        {
            volume = -1; string w = Way(t); if (Array.IndexOf(Can(t), what) < 0 && !(w == "cast" && CastExtra(what))) throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede.")); if (what == "wake") { Wake(t.Mac); return Lang.T("Chamei. Ela só liga se “ligar pela rede” estiver ativado nos ajustes dela."); } Lan.Settle(t); try { if (w == "roku") Roku(t, what); else if (w == "samsung") return Samsung(t, what); else if (w == "lg") return Lg(t, what, value, out volume); else if (w == "cast") Cast(t, what, value, out volume); else Av(t, what, value, out volume); return null; }
            catch (IOException) { throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); } catch (SocketException) { throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); } catch (ObjectDisposedException) { throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); } catch (FormatException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); } catch (OverflowException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); } catch (System.Security.Authentication.AuthenticationException) { throw new HomeTrouble(Lang.T("O aparelho recusou a conversa.")); }
        }
        // ---- waking up
        internal static byte[] Magic(string mac) { byte[] m = Array.ConvertAll<string, byte>(mac.Split(':'), delegate(string x) { return byte.Parse(x, NumberStyles.HexNumber); }), b = new byte[102]; if (m.Length != 6) throw new FormatException(); for (int i = 0; i < 6; i++) b[i] = 255; for (int i = 0; i < 16; i++) Array.Copy(m, 0, b, 6 + i * 6, 6); return b; }
        internal static Action<byte[]> Send = delegate(byte[] b) { using (UdpClient u = new UdpClient(AddressFamily.InterNetwork)) { u.EnableBroadcast = true; for (int i = 0; i < 3; i++) u.Send(b, b.Length, new IPEndPoint(IPAddress.Broadcast, 9)); } };
        static void Wake(string mac) { try { Send(Magic(mac)); } catch (SocketException) { throw new HomeTrouble(Lang.T("Não consegui chamar o aparelho pela rede.")); } catch (FormatException) { throw new HomeTrouble(Lang.T("Não consegui chamar o aparelho pela rede.")); } }

        // ---- Roku. https://developer.roku.com/docs/developer-program/dev-tools/external-control-api.md
        static void Roku(Thing t, string what) { string key = what == "down" ? "VolumeDown" : what == "up" ? "VolumeUp" : what == "mute" ? "VolumeMute" : what == "play" ? "Play" : what == "home" ? "Home" : "PowerOff"; Uri at = Yard.Own(t.Door("roku"), t.Ip); Back b = at == null ? null : Yard.Ask(new Uri(at, "/keypress/" + key), "POST", null, null, null, null, 4096, 4000); if (b == null) throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?")); if (b.Code == 403) throw new HomeTrouble(Lang.T("O Roku está com o controle pela rede desligado. Ligue em Configurações, Sistema, Configurações avançadas.")); if (b.Code >= 300) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); }

        // ---- DLNA
        static XmlDocument Soap(Thing t, string service, string what, string inside)
        {
            Uri at = Yard.Own(t.Door("av"), t.Ip); Back d = at == null ? null : Yard.Ask(at, "GET", null, null, null, null, 262144, 4000); if (d == null || d.Code != 200) throw new HomeTrouble(Lang.T("O aparelho não respondeu. Ele está ligado?"));
            foreach (XmlElement s in Yard.All(Yard.Xml(d.Body), "service")) { string k = Yard.One(s, "serviceType") ?? ""; Uri to; if (!Regex.IsMatch(k, "^urn:schemas-upnp-org:service:" + service + @":\d$") || !Uri.TryCreate(at, Yard.One(s, "controlURL") ?? "", out to) || (to = Yard.Own(to.AbsoluteUri, t.Ip)) == null) continue; Back b = Yard.Ask(to, "POST", Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:" + what + " xmlns:u=\"" + k + "\"><InstanceID>0</InstanceID>" + inside + "</u:" + what + "></s:Body></s:Envelope>"), "text/xml; charset=\"utf-8\"", null, null, 65536, 5000, "SOAPAction: \"" + k + "#" + what + "\""); if (b == null) throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); if (b.Code != 200) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); return Yard.Xml(b.Body); } throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede."));
        }
        static void Av(Thing t, string what, int value, out int volume)
        {
            volume = -1; const string master = "<Channel>Master</Channel>"; if (what == "play") Soap(t, "AVTransport", "Play", "<Speed>1</Speed>"); else if (what == "pause" || what == "stop") Soap(t, "AVTransport", what == "stop" ? "Stop" : "Pause", ""); else if (what == "mute") { string on = Yard.One(Soap(t, "RenderingControl", "GetMute", master), "CurrentMute"); Soap(t, "RenderingControl", "SetMute", master + "<DesiredMute>" + (on == "1" || on == "true" ? 0 : 1) + "</DesiredMute>"); } else { if (value >= 0) { Soap(t, "RenderingControl", "SetVolume", master + "<DesiredVolume>" + Math.Min(100, value) + "</DesiredVolume>"); volume = value; return; } int v; if (int.TryParse(Yard.One(Soap(t, "RenderingControl", "GetVolume", master), "CurrentVolume"), out v)) volume = Math.Max(0, Math.Min(100, v)); }
        }

        // ---- Google Cast: a length and then one message with six fields
        internal static byte[] CastPack(string to, string space, string text) { MemoryStream m = new MemoryStream(); m.Write(new byte[] { 0x08, 0 }, 0, 2); Action<int, string> put = delegate(int field, string v) { byte[] b = Encoding.UTF8.GetBytes(v); m.WriteByte((byte)(field << 3 | 2)); int n = b.Length; while (n > 127) { m.WriteByte((byte)(n & 127 | 128)); n >>= 7; } m.WriteByte((byte)n); m.Write(b, 0, b.Length); }; put(2, "sender-0"); put(3, to); put(4, space); m.Write(new byte[] { 0x28, 0 }, 0, 2); put(6, text); byte[] all = m.ToArray(), r = new byte[all.Length + 4]; r[0] = (byte)(all.Length >> 24); r[1] = (byte)(all.Length >> 16); r[2] = (byte)(all.Length >> 8); r[3] = (byte)all.Length; Array.Copy(all, 0, r, 4, all.Length); return r; }
        internal static string CastText(byte[] b) { int i = 0; Func<int> number = delegate { int v = 0, shift = 0; while (i < b.Length && shift < 35) { int x = b[i++]; v |= (x & 127) << shift; if (x < 128) return v; shift += 7; } return -1; }; while (i < b.Length) { int tag = number(); if (tag < 0) return null; if ((tag & 7) == 0) { if (number() < 0) return null; continue; } if ((tag & 7) != 2) return null; int n = number(); if (n < 0 || n > b.Length - i) return null; if (tag >> 3 == 6) return Encoding.UTF8.GetString(b, i, n); i += n; } return null; }
        const string own = "urn:x-cast:com.google.cast.receiver", media = "urn:x-cast:com.google.cast.media", hello = "urn:x-cast:com.google.cast.tp.connection";
        sealed class Cast_ : IDisposable
        {
            readonly TcpClient c = new TcpClient(); readonly Stream s; public Cast_(Thing t, int ms) { int port; if (!int.TryParse(t.Door("cast"), out port)) port = CastPort_; try { s = Line_.Dial(c, t.Ip, port, !Plain, ms); } catch { c.Close(); throw; } }
            public void Say(string to, string space, object o) { byte[] b = CastPack(to, space, Ai.Js().Serialize(o)); s.Write(b, 0, b.Length); s.Flush(); }
            /// Waits for one kind of answer. A refusal is thrown.
            public object Hear(string kind) { for (int n = 0; n < 30; n++) { byte[] h = Full(s, 4); int size = h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3]; if (size < 1 || size > 131072) throw new IOException(); object o = null; try { o = Ai.Js().DeserializeObject(CastText(Full(s, size)) ?? "{}"); } catch (ArgumentException) { } catch (InvalidOperationException) { } string k = Ai.Get(o, "type") as string; if (k == "PING") { Say("receiver-0", "urn:x-cast:com.google.cast.tp.heartbeat", Ai.Map("type", "PONG")); continue; } if (k == kind) return o; if (k != null && (k.StartsWith("INVALID") || k == "LAUNCH_ERROR" || k.StartsWith("LOAD_"))) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); } throw new IOException(); }
            public void Dispose() { c.Close(); }
        }
        /// Opens the player every Cast device has and gives it the address of the file. It goes on playing after this line closes.
        internal static void CastFile(Thing t, string address, string kind, string title)
        {
            const string player = "CC1AD845"; using (Cast_ c = new Cast_(t, 20000))
            {
                c.Say("receiver-0", hello, Ai.Map("type", "CONNECT")); c.Say("receiver-0", own, Ai.Map("type", "LAUNCH", "requestId", 1, "appId", player)); string id = null, run = null; for (int i = 0; i < 10 && id == null; i++) foreach (object a in Ai.List(Ai.Get(Ai.Get(c.Hear("RECEIVER_STATUS"), "status"), "applications"))) if (Ai.Get(a, "appId") as string == player) { id = Ai.Get(a, "transportId") as string; run = Ai.Get(a, "sessionId") as string; } if (id == null) throw new HomeTrouble(Lang.T("O aparelho recusou o pedido."));
                c.Say(id, hello, Ai.Map("type", "CONNECT")); c.Say(id, media, Ai.Map("type", "LOAD", "requestId", 2, "sessionId", run, "autoplay", true, "currentTime", 0, "media", Ai.Map("contentId", address, "contentType", kind, "streamType", "BUFFERED", "metadata", Ai.Map("metadataType", 0, "title", title)))); c.Hear("MEDIA_STATUS");
            }
        }
        internal static void AvFile(Thing t, string address, string kind, string title, string sheet)
        {
            try { Soap(t, "AVTransport", "Stop", ""); } catch (HomeTrouble) { } /* some only take a new one when nothing is playing */ Soap(t, "AVTransport", "SetAVTransportURI", "<CurrentURI>" + Yard.Safe(address) + "</CurrentURI><CurrentURIMetaData>" + Yard.Safe(sheet) + "</CurrentURIMetaData>"); for (int i = 0; ; i++) try { Soap(t, "AVTransport", "Play", "<Speed>1</Speed>"); return; } catch (HomeTrouble) { if (i == 3) throw; Thread.Sleep(700); } // it takes a moment to be ready
        }
        static double CastNum(object o, double fallback) { if (o == null) return fallback; try { double v = Convert.ToDouble(o, CultureInfo.InvariantCulture); return double.IsNaN(v) || double.IsInfinity(v) ? fallback : v; } catch (InvalidCastException) { return fallback; } catch (FormatException) { return fallback; } catch (OverflowException) { return fallback; } }
        static long CastLong(object o, long fallback) { if (o == null) return fallback; try { return Convert.ToInt64(o, CultureInfo.InvariantCulture); } catch (InvalidCastException) { return fallback; } catch (FormatException) { return fallback; } catch (OverflowException) { return fallback; } }
        static void CastFill(CastNow n, object item)
        {
            if (item == null) return;
            n.MediaSessionId = CastLong(Ai.Get(item, "mediaSessionId"), -1);
            n.State = Yard.Clean(Ai.Get(item, "playerState") as string);
            double pos = CastNum(Ai.Get(item, "currentTime"), -1); n.Position = pos < 0 ? -1 : pos;
            n.Commands = (int)CastLong(Ai.Get(item, "supportedMediaCommands"), 0);
            object m = Ai.Get(item, "media");
            if (m != null)
            {
                double dur = CastNum(Ai.Get(m, "duration"), -1); n.Duration = dur <= 0 ? -1 : dur;
                object meta = Ai.Get(m, "metadata");
                if (meta != null)
                {
                    n.Title = Yard.Clean(Ai.Get(meta, "title") as string ?? Ai.Get(meta, "seriesTitle") as string);
                    n.Artist = Yard.Clean(Ai.Get(meta, "artist") as string ?? Ai.Get(meta, "subtitle") as string ?? Ai.Get(meta, "albumArtist") as string ?? Ai.Get(meta, "albumName") as string);
                }
            }
        }
        static CastNow CastRead(Cast_ c, out string transportId, out object mediaItem)
        {
            transportId = null; mediaItem = null; CastNow n = new CastNow();
            c.Say("receiver-0", hello, Ai.Map("type", "CONNECT"));
            c.Say("receiver-0", own, Ai.Map("type", "GET_STATUS", "requestId", 1));
            object now = Ai.Get(c.Hear("RECEIVER_STATUS"), "status"), loud = Ai.Get(now, "volume");
            object[] apps = Ai.List(Ai.Get(now, "applications"));
            double level = CastNum(Ai.Get(loud, "level"), -1);
            if (level >= 0) n.Volume = (int)Math.Round(Math.Max(0, Math.Min(1, level)) * 100);
            n.Muted = Ai.Yes(loud, "muted");
            if (apps.Length == 0) return n;
            n.App = Yard.Clean(Ai.Get(apps[0], "displayName") as string ?? Ai.Get(apps[0], "statusText") as string);
            transportId = Ai.Get(apps[0], "transportId") as string;
            if (string.IsNullOrEmpty(transportId)) return n;
            c.Say(transportId, hello, Ai.Map("type", "CONNECT"));
            c.Say(transportId, media, Ai.Map("type", "GET_STATUS", "requestId", 3));
            object[] all = Ai.List(Ai.Get(c.Hear("MEDIA_STATUS"), "status"));
            if (all.Length > 0) { mediaItem = all[0]; CastFill(n, all[0]); }
            return n;
        }
        static CastNow CastCall(Thing t, Func<CastNow> body)
        {
            if (Way(t) != "cast") throw new HomeTrouble(Lang.T("Esse aparelho não aceita isso pela rede."));
            Lan.Settle(t);
            try { return body(); }
            catch (IOException) { throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); }
            catch (SocketException) { throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); }
            catch (ObjectDisposedException) { throw new HomeTrouble(Lang.T("O aparelho parou de responder.")); }
            catch (FormatException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); }
            catch (OverflowException) { throw new HomeTrouble(Lang.T("O aparelho respondeu algo que eu não entendo.")); }
            catch (System.Security.Authentication.AuthenticationException) { throw new HomeTrouble(Lang.T("O aparelho recusou a conversa.")); }
        }
        /// Reads what is playing, playback state, position, duration, volume and mute from a Google Cast device.
        internal static CastNow CastStatus(Thing t)
        {
            return CastCall(t, delegate
            {
                using (Cast_ c = new Cast_(t, 5000)) { string id; object item; return CastRead(c, out id, out item); }
            });
        }
        static CastNow CastSeekOn(Cast_ c, CastNow n, string id, double seconds)
        {
            if (id == null || !n.HasMedia) throw new HomeTrouble(Lang.T("Nada está tocando nele agora."));
            double target = Math.Max(0, seconds);
            if (n.Duration > 0 && target > n.Duration) target = n.Duration;
            c.Say(id, media, Ai.Map("type", "SEEK", "requestId", 4, "mediaSessionId", n.MediaSessionId, "currentTime", target));
            object[] after = Ai.List(Ai.Get(c.Hear("MEDIA_STATUS"), "status"));
            if (after.Length > 0) CastFill(n, after[0]); else n.Position = target;
            return n;
        }
        static CastNow CastQueueOn(Cast_ c, CastNow n, string id, bool next)
        {
            if (id == null || !n.HasMedia) throw new HomeTrouble(Lang.T("Nada está tocando nele agora."));
            c.Say(id, media, Ai.Map("type", next ? "QUEUE_NEXT" : "QUEUE_PREV", "requestId", 4, "mediaSessionId", n.MediaSessionId));
            object[] after = Ai.List(Ai.Get(c.Hear("MEDIA_STATUS"), "status"));
            if (after.Length > 0) CastFill(n, after[0]);
            return n;
        }
        /// Jumps to an absolute position in seconds (clamped between 0 and duration when known).
        internal static CastNow CastSeek(Thing t, double seconds)
        {
            return CastCall(t, delegate
            {
                using (Cast_ c = new Cast_(t, 5000)) { string id; object item; CastNow n = CastRead(c, out id, out item); return CastSeekOn(c, n, id, seconds); }
            });
        }
        /// Steps forward or backward by deltaSeconds relative to the current position.
        internal static CastNow CastStep(Thing t, double deltaSeconds)
        {
            return CastCall(t, delegate
            {
                using (Cast_ c = new Cast_(t, 5000)) { string id; object item; CastNow n = CastRead(c, out id, out item); if (id == null || !n.HasMedia) throw new HomeTrouble(Lang.T("Nada está tocando nele agora.")); return CastSeekOn(c, n, id, Math.Max(0, n.Position) + deltaSeconds); }
            });
        }
        internal static CastNow CastNext(Thing t)
        {
            return CastCall(t, delegate
            {
                using (Cast_ c = new Cast_(t, 5000)) { string id; object item; CastNow n = CastRead(c, out id, out item); return CastQueueOn(c, n, id, true); }
            });
        }
        internal static CastNow CastPrev(Thing t)
        {
            return CastCall(t, delegate
            {
                using (Cast_ c = new Cast_(t, 5000)) { string id; object item; CastNow n = CastRead(c, out id, out item); return CastQueueOn(c, n, id, false); }
            });
        }
        static void Cast(Thing t, string what, int value, out int volume)
        {
            volume = -1; using (Cast_ c = new Cast_(t, 5000))
            {
                Action<string, string, object> say = c.Say; Func<string, object> hear = c.Hear;
                say("receiver-0", hello, Ai.Map("type", "CONNECT")); say("receiver-0", own, Ai.Map("type", "GET_STATUS", "requestId", 1)); object now = Ai.Get(hear("RECEIVER_STATUS"), "status"), loud = Ai.Get(now, "volume"); object[] apps = Ai.List(Ai.Get(now, "applications")); double level; try { level = Convert.ToDouble(Ai.Get(loud, "level") ?? 0, CultureInfo.InvariantCulture); } catch (InvalidCastException) { level = 0; } volume = (int)Math.Round(Math.Max(0, Math.Min(1, level)) * 100);
                if (what == "volume") { if (value < 0) return; volume = Math.Min(100, value); say("receiver-0", own, Ai.Map("type", "SET_VOLUME", "requestId", 2, "volume", Ai.Map("level", volume / 100.0))); hear("RECEIVER_STATUS"); return; } if (what == "mute") { say("receiver-0", own, Ai.Map("type", "SET_VOLUME", "requestId", 2, "volume", Ai.Map("muted", !Ai.Yes(loud, "muted")))); hear("RECEIVER_STATUS"); return; }
                string id = apps.Length == 0 ? null : Ai.Get(apps[0], "transportId") as string, run = apps.Length == 0 ? null : Ai.Get(apps[0], "sessionId") as string; if (id == null || run == null) throw new HomeTrouble(Lang.T("Nada está tocando nele agora.")); if (what == "stop") { say("receiver-0", own, Ai.Map("type", "STOP", "requestId", 2, "sessionId", run)); hear("RECEIVER_STATUS"); return; }
                say(id, hello, Ai.Map("type", "CONNECT")); say(id, media, Ai.Map("type", "GET_STATUS", "requestId", 3)); object[] all = Ai.List(Ai.Get(hear("MEDIA_STATUS"), "status")); if (all.Length == 0) throw new HomeTrouble(Lang.T("Nada está tocando nele agora."));
                CastNow cur = new CastNow(); CastFill(cur, all[0]);
                if (what == "seek") { CastSeekOn(c, cur, id, value < 0 ? 0 : value); return; }
                if (what == "forward") { CastSeekOn(c, cur, id, Math.Max(0, cur.Position) + (value > 0 ? value : 15)); return; }
                if (what == "rewind") { CastSeekOn(c, cur, id, Math.Max(0, cur.Position) - (value > 0 ? value : 15)); return; }
                if (what == "next") { CastQueueOn(c, cur, id, true); return; }
                if (what == "prev") { CastQueueOn(c, cur, id, false); return; }
                say(id, media, Ai.Map("type", what == "play" ? "PLAY" : "PAUSE", "requestId", 4, "mediaSessionId", Ai.Get(all[0], "mediaSessionId"))); hear("MEDIA_STATUS");
            }
        }
        static byte[] Full(Stream s, int n) { byte[] b = new byte[n]; int have = 0; while (have < n) { int k = s.Read(b, have, n - have); if (k <= 0) throw new IOException(); have += k; } return b; }

        // ---- Samsung, from 2016 on
        static string Samsung(Thing t, string what)
        {
            string key = what == "down" ? "KEY_VOLDOWN" : what == "up" ? "KEY_VOLUP" : what == "mute" ? "KEY_MUTE" : what == "play" ? "KEY_PLAY" : what == "home" ? "KEY_HOME" : "KEY_POWER", token = Pockets.Get(Slot, t.Id); int port; int.TryParse(t.Door("samsung"), out port);
            using (Line_ l = new Line_(t.Ip, port, port != 8001 && !Plain, "/api/v2/channels/samsung.remote.control?name=" + Uri.EscapeDataString(Convert.ToBase64String(Encoding.UTF8.GetBytes("Box Box"))) + (token == null ? "" : "&token=" + Uri.EscapeDataString(token)), 35000)) { object o = null; for (int i = 0; i < 6; i++) { o = l.Hear(); string e = Ai.Get(o, "event") as string; if (o == null || e == "ms.channel.unauthorized" || e == "ms.channel.timeOut") throw new HomeTrouble(Lang.T("A TV não deixou. Aceite o pedido que aparece na tela dela e tente de novo.")); if (e == "ms.channel.connect") break; } object mine = Ai.Get(Ai.Get(o, "data"), "token"); if (mine != null && mine.ToString() != token && mine.ToString().Length < 200) Pockets.Put(Slot, t.Id, mine.ToString()); l.Say(Ai.Map("method", "ms.remote.control", "params", Ai.Map("Cmd", "Click", "DataOfCmd", key, "Option", "false", "TypeOfRemote", "SendRemoteKey"))); Thread.Sleep(250); /* it drops the key when the line closes too soon */ return null; }
        }

        // ---- LG with webOS
        static string Lg(Thing t, string what, int value, out int volume)
        {
            volume = -1; string token = Pockets.Get(Slot, t.Id); int port; int.TryParse(t.Door("lg"), out port); using (Line_ l = new Line_(t.Ip, port, port != 3000 && !Plain, "/", 60000))
            {
                Dictionary<string, object> p = Ai.Map("forcePairing", false, "pairingType", "PROMPT", "manifest", Ai.Map("manifestVersion", 1, "permissions", new object[] { "CONTROL_AUDIO", "CONTROL_POWER", "CONTROL_INPUT_MEDIA_PLAYBACK", "READ_CURRENT_CHANNEL" })); if (token != null) p["client-key"] = token; l.Say(Ai.Map("type", "register", "id", "r0", "payload", p)); bool inside = false; for (int i = 0; i < 6 && !inside; i++) { object o = l.Hear(); string k = Ai.Get(o, "type") as string; if (o == null || k == "error") throw new HomeTrouble(Lang.T("A TV não deixou. Aceite o pedido que aparece na tela dela e tente de novo.")); if (k == "registered") { string mine = Ai.Get(Ai.Get(o, "payload"), "client-key") as string; if (mine != null && mine != token && mine.Length < 200) Pockets.Put(Slot, t.Id, mine); inside = true; } } if (!inside) throw new HomeTrouble(Lang.T("A TV não deixou. Aceite o pedido que aparece na tela dela e tente de novo."));
                int count = 0; Func<string, object, object> ask = delegate(string to, object with) { string id = "q" + ++count; l.Say(Ai.Map("type", "request", "id", id, "uri", "ssap://" + to, "payload", with)); for (int i = 0; i < 8; i++) { object o = l.Hear(); if (o == null) throw new IOException(); if (Ai.Get(o, "id") as string != id) continue; if (Ai.Get(o, "type") as string == "error") throw new HomeTrouble(Lang.T("O aparelho recusou o pedido.")); return Ai.Get(o, "payload"); } throw new IOException(); };
                if (what == "volume" && value >= 0) { ask("audio/setVolume", Ai.Map("volume", Math.Min(100, value))); volume = Math.Min(100, value); } else if (what == "volume" || what == "mute") { object now = ask("audio/getVolume", Ai.Map()), deep = Ai.Get(now, "volumeStatus") ?? now; object v = Ai.Get(deep, "volume"); if (v is int) volume = Math.Max(0, Math.Min(100, (int)v)); if (what == "mute") ask("audio/setMute", Ai.Map("mute", !(Ai.Yes(deep, "muteStatus") || Ai.Yes(deep, "mute")))); } else if (what == "off") ask("system/turnOff", Ai.Map()); else ask("media.controls/" + what, Ai.Map()); return null;
            }
        }
    }
}
