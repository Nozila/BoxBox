using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The video of a camera, asked by RTSP and received inside the same connection, so that nothing has to be opened in the firewall. Only H.264.
    /// https://www.rfc-editor.org/rfc/rfc2326 and https://www.rfc-editor.org/rfc/rfc6184
    sealed class Rtsp : IDisposable
    {
        sealed class Said { public int Code; public Dictionary<string, string> Head = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); public string Body = ""; public string this[string k] { get { string v; return Head.TryGetValue(k, out v) ? v : null; } } }
        /// Where the video is and what the decoder needs to know before the first picture.
        internal sealed class Track { public string Control; public int Type = -1; public List<byte[]> Sets = new List<byte[]>(); public string Codec; }
        readonly TcpClient line = new TcpClient(); readonly Stream wire; readonly string user, pass, ip; int count; string ask, session;
        Rtsp(Uri u, string user, string pass)
        {
            if (!Yard.Home(u.DnsSafeHost) || u.Scheme != "rtsp") throw new CamTrouble(Lang.T("Esse endereço não é da sua rede.")); ip = u.DnsSafeHost; this.user = user; this.pass = pass; IAsyncResult r = line.BeginConnect(ip, u.Port > 0 ? u.Port : 554, null, null); if (!r.AsyncWaitHandle.WaitOne(5000)) { line.Close(); throw new CamTrouble(Lang.T("A câmera não respondeu.")); } line.EndConnect(r); line.ReceiveTimeout = line.SendTimeout = 10000; line.ReceiveBufferSize = 1 << 18; wire = new BufferedStream(line.GetStream(), 65536);
        }
        void Send(string method, string url, string more) { string proof = ask == null || string.IsNullOrEmpty(user) ? null : Yard.Proof(ask, user, pass, method, url); byte[] b = Encoding.UTF8.GetBytes(method + " " + url + " RTSP/1.0\r\nCSeq: " + ++count + "\r\nUser-Agent: BoxBox\r\n" + (session == null ? "" : "Session: " + session + "\r\n") + (proof == null ? "" : "Authorization: " + proof + "\r\n") + more + "\r\n"); NetworkStream s = line.GetStream(); s.Write(b, 0, b.Length); }
        int Byte() { int x = wire.ReadByte(); if (x < 0) throw new IOException(); return x; }
        byte[] Take(int n) { byte[] b = new byte[n]; int have = 0; while (have < n) { int k = wire.Read(b, have, n - have); if (k <= 0) throw new IOException(); have += k; } return b; }
        /// first: the letter already read.
        Said Hear(int first)
        {
            StringBuilder s = new StringBuilder(); s.Append((char)first); while (true) { s.Append((char)Byte()); int n = s.Length; if (n > 16384) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); if (n >= 4 && s[n - 1] == '\n' && s[n - 2] == '\r' && s[n - 3] == '\n') break; }
            string[] l = s.ToString().Split(new string[] { "\r\n" }, StringSplitOptions.None); Said r = new Said(); Match m = Regex.Match(l[0], @"^RTSP/1\.\d (\d{3})"); if (m.Success) r.Code = int.Parse(m.Groups[1].Value); for (int i = 1; i < l.Length; i++) { int c = l[i].IndexOf(':'); if (c < 1) continue; string k = l[i].Substring(0, c).Trim(), v = l[i].Substring(c + 1).Trim(); r.Head[k] = r.Head.ContainsKey(k) ? r.Head[k] + ", " + v : v; } int size; if (int.TryParse(r["Content-Length"], out size) && size > 0) { if (size > 65536) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); r.Body = Encoding.UTF8.GetString(Take(size)); } return r;
        }
        Said Ask(string method, string url, string more)
        {
            for (int turn = 0; ; turn++)
            {
                Send(method, url, more); Said r; int x; while (true) { x = Byte(); if (x == '$') { Take(1); byte[] n = Take(2); Take(n[0] << 8 | n[1]); continue; } if (x == '\r' || x == '\n') continue; r = Hear(x); if (r.Code > 0) break; }
                if (r.Code == 401) { if (turn > 0 || string.IsNullOrEmpty(user) || r["WWW-Authenticate"] == null) throw new CamTrouble(Lang.T("A câmera não aceitou o usuário ou a senha."), true); ask = r["WWW-Authenticate"]; continue; } if (r.Code == 403) throw new CamTrouble(Lang.T("A câmera não aceitou o usuário ou a senha."), true); if (r.Code != 200) throw new CamTrouble(Lang.T("A câmera não tem vídeo nesse endereço.")); return r;
            }
        }
        /// Reads the description of the video. null when there is none.
        internal static Track Read(string sdp)
        {
            Track t = null; foreach (string raw in (sdp ?? "").Split('\n')) { string l = raw.Trim(); if (l.StartsWith("m=")) { if (t != null) break; Match m = Regex.Match(l, @"^m=video \d+ RTP/AVP(?:/TCP)? (\d{1,3})"); if (m.Success) t = new Track { Type = int.Parse(m.Groups[1].Value) }; continue; } if (t == null) continue; if (l.StartsWith("a=control:")) t.Control = l.Substring(10).Trim(); Match k = Regex.Match(l, @"^a=rtpmap:(\d+) ([\w.-]+)/"); if (k.Success && int.Parse(k.Groups[1].Value) == t.Type) t.Codec = k.Groups[2].Value.ToUpperInvariant(); Match p = Regex.Match(l, @"sprop-parameter-sets=([A-Za-z0-9+/=,]{4,4000})"); if (p.Success) foreach (string x in p.Groups[1].Value.Split(',')) try { byte[] b = Convert.FromBase64String(x); if (b.Length > 1) t.Sets.Add(b); } catch (FormatException) { } } return t;
        }
        /// The address of the track, always in the camera itself.
        internal static string Place(string base_, string control, string ip) { if (string.IsNullOrEmpty(control) || control == "*") return base_; Uri u; if (control.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase)) { u = Yard.Own(control, ip, "rtsp"); if (u == null) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); return u.AbsoluteUri; } if (Regex.IsMatch(control, @"[\s\x00-\x1f]")) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); return base_.EndsWith("/") ? base_ + control : base_ + "/" + control; }
        Track Describe(Uri u, out string at)
        {
            at = u.AbsoluteUri; Said r = Ask("DESCRIBE", at, "Accept: application/sdp\r\n"); Uri b = Yard.Own(r["Content-Base"] ?? r["Content-Location"], ip, "rtsp"); if (b != null) at = b.AbsoluteUri; Track t = Read(r.Body); if (t == null) throw new CamTrouble(Lang.T("A câmera não ofereceu vídeo.")); if (t.Codec != "H264") throw new CamTrouble(t.Codec == "H265" || t.Codec == "HEVC" ? Lang.T("A câmera só manda vídeo H.265, que ainda não abro. No aplicativo dela, troque o segundo vídeo para H.264.") : Lang.T("Esta câmera manda um tipo de vídeo que ainda não abro: ") + Yard.Clean(t.Codec ?? "?") + "."); return t;
        }
        /// Only asks if there is a video there, with this user and password.
        internal static void Check(Uri u, string user, string pass) { using (Rtsp r = new Rtsp(u, user, pass)) { string at; r.Describe(u, out at); } }
        /// give: one whole picture, compressed, with its time in units of 100 nanoseconds. Only comes back when told to stop; anything wrong is thrown.
        internal static void Play(Uri u, string user, string pass, Func<bool> halt, Action<byte[], long> give)
        {
            using (Rtsp r = new Rtsp(u, user, pass))
            {
                string at; Track t = r.Describe(u, out at); Said s = r.Ask("SETUP", Place(at, t.Control, r.ip), "Transport: RTP/AVP/TCP;unicast;interleaved=0-1\r\n"); string[] id = (s["Session"] ?? "").Split(';'); r.session = Regex.IsMatch(id[0], @"^[\x21-\x7e]{1,200}$") ? id[0] : null; int rest = 60; if (id.Length > 1) { Match m = Regex.Match(id[1], @"timeout=(\d{1,4})"); if (m.Success) rest = int.Parse(m.Groups[1].Value); } rest = Math.Max(10, Math.Min(60, rest)) * 450; int lane = 0; Match i = Regex.Match(s["Transport"] ?? "", @"interleaved=(\d{1,3})"); if (i.Success) lane = int.Parse(i.Groups[1].Value);
                r.Ask("PLAY", at, "Range: npt=0.000-\r\n"); Pieces_ p = new Pieces_(t, give); int beat = Environment.TickCount; try
                {
                    while (!halt())
                    {
                        int x = r.Byte(); if (x == '$') { int which = r.Byte(); byte[] n = r.Take(2), b = r.Take(n[0] << 8 | n[1]); if (which == lane) p.Add(b); } else if (x == 'R') { Said a = r.Hear(x); if (a.Code == 401 && a["WWW-Authenticate"] != null) r.ask = a["WWW-Authenticate"]; } else if (x != '\r' && x != '\n') r.Hear(x);
                        if (unchecked(Environment.TickCount - beat) > rest) { beat = Environment.TickCount; r.Send("OPTIONS", at, ""); }
                    }
                }
                finally { try { r.Send("TEARDOWN", at, ""); } catch (IOException) { } catch (InvalidOperationException) { } catch (SocketException) { } }
            }
        }
        public void Dispose() { line.Close(); }

        /// Puts together the pieces a picture was cut into to travel. After a loss, waits for a picture that needs no other.
        internal sealed class Pieces_
        {
            const int Most = 4 << 20; static readonly byte[] mark = { 0, 0, 0, 1 }; readonly Track t; readonly Action<byte[], long> give; MemoryStream now = new MemoryStream(), part; int next = -1; uint clock; bool any, lost = true, key, sets; long time; uint begun; bool timed; public int Lost;
            public Pieces_(Track t, Action<byte[], long> give) { this.t = t; this.give = give; }
            void Drop() { now.SetLength(0); part = null; any = key = sets = false; lost = true; }
            void Nal(byte[] b, int at, int n) { if (n < 1 || now.Length + n > Most) { Drop(); return; } int k = b[at] & 31; if (k == 5) key = true; if (k == 7) sets = true; now.Write(mark, 0, 4); now.Write(b, at, n); any = true; }
            void End() { if (any && (!lost || key)) { byte[] b = now.ToArray(); if (key && !sets && t.Sets.Count > 0) { MemoryStream m = new MemoryStream(); foreach (byte[] s in t.Sets) { m.Write(mark, 0, 4); m.Write(s, 0, s.Length); } m.Write(b, 0, b.Length); b = m.ToArray(); } lost = false; if (!timed) { timed = true; begun = clock; } time = (long)unchecked(clock - begun) * 1000 / 9; give(b, time); } now.SetLength(0); any = key = sets = false; }
            public void Add(byte[] b)
            {
                if (b.Length < 13 || b[0] >> 6 != 2 || (b[1] & 127) != t.Type) return; int at = 12 + (b[0] & 15) * 4, end = b.Length; if ((b[0] & 16) != 0) { if (at + 4 > end) return; at += 4 + (b[at + 2] << 8 | b[at + 3]) * 4; } if ((b[0] & 32) != 0) end -= b[end - 1]; if (at >= end) return;
                int seq = b[2] << 8 | b[3]; uint when = (uint)(b[4] << 24 | b[5] << 16 | b[6] << 8 | b[7]); if (next >= 0 && seq != next) { Lost++; Drop(); } next = seq + 1 & 0xFFFF; if (any && when != clock) End(); clock = when; int k = b[at] & 31;
                if (k > 0 && k < 24) Nal(b, at, end - at); else if (k == 24) { int i = at + 1; while (i + 2 < end) { int n = b[i] << 8 | b[i + 1]; i += 2; if (n == 0 || i + n > end) break; Nal(b, i, n); i += n; } }
                else if (k == 28 && at + 2 < end) { int h = b[at + 1]; if ((h & 128) != 0) { part = new MemoryStream(); part.WriteByte((byte)(b[at] & 0xE0 | h & 31)); } if (part != null) { if (part.Length + end - at > Most) { Drop(); return; } part.Write(b, at + 2, end - at - 2); if ((h & 64) != 0) { byte[] whole = part.ToArray(); part = null; Nal(whole, 0, whole.Length); } } } if ((b[1] & 128) != 0) End();
            }
        }
    }

    /// Opens H.264 with the decoder that comes with Windows. Everything in the processor, and from one thread only.
    sealed class H264 : IDisposable
    {
        static readonly Guid Shown = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4"); readonly Pass p; int full, lines, wide, high;
        public H264()
        {
            Mf.Start(); p = Pass.Of("62ce7e72-4c71-4d20-b15d-452831a87d9d"); Mf.IAttr a; if (p.T.GetAttributes(out a) == 0 && a != null) { Mf.Put(a, Mf.Quick, 1); /* gives each picture back at once */ Mf.Free(a); } Mf.IType i; Mf.MFCreateMediaType(out i); Mf.Put(i, Mf.Major, Mf.Video); Mf.Put(i, Mf.Sub, Mf.Four("H264")); Mf.Need(p.T.SetInputType(0, i, 0), "H264"); Mf.Free(i); Mf.IType o; Mf.Need(p.T.GetOutputAvailableType(0, 0, out o), "NV12"); Mf.Need(p.T.SetOutputType(0, o, 0), "NV12"); Mf.Free(o); p.Begin();
        }
        void Size() { Mf.IType t; if (p.T.GetOutputCurrentType(0, out t) != 0) return; try { long v; Guid k = Mf.Size; if (((Mf.IAttr)t).GetUINT64(ref k, out v) != 0) return; full = wide = (int)(v >> 32); lines = high = (int)v; byte[] b = new byte[16]; int n; k = Shown; if (((Mf.IAttr)t).GetBlob(ref k, b, 16, out n) == 0 && n == 16) { int w = BitConverter.ToInt32(b, 8), h = BitConverter.ToInt32(b, 12); if (w > 0 && w <= full && h > 0 && h <= lines) { wide = w; high = h; } } } finally { Mf.Free(t); } }
        /// due: whether the picture is going to be shown; the ones in between only keep the decoder going.
        public void Feed(byte[] b, long at, Func<bool> due, Action<Shot_> give) { Mf.ISample s = Mf.Wrap(b, at, 333333); try { p.Feed(s, delegate(Mf.ISample o) { if (!due()) return; Size(); if (full < 2 || full > 8192 || lines > 8192) return; Shot_ x = Shot_.Nv12(Mf.Unwrap(o), full, lines, wide, high); if (x != null) give(x); }, 500); } finally { Mf.Free(s); } }
        public void Dispose() { p.Dispose(); }
    }
}
