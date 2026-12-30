using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The video of a camera, asked by RTSP and received inside the same connection, so that nothing has to be opened in the firewall. H.264 and H.265.
    /// https://www.rfc-editor.org/rfc/rfc2326, https://www.rfc-editor.org/rfc/rfc6184 and https://www.rfc-editor.org/rfc/rfc7798
    sealed class Rtsp : IDisposable
    {
        sealed class Said { public int Code; public Dictionary<string, string> Head = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); public string Body = ""; public string this[string k] { get { string v; return Head.TryGetValue(k, out v) ? v : null; } } }
        /// Where the video is and what the decoder needs to know before the first picture.
        internal sealed class Track { public string Control; public int Type = -1; public List<byte[]> Sets = new List<byte[]>(); public string Codec; public bool Mixed; /* pieces out of order, which nobody here puts back */ public bool Hevc { get { return Codec == "H265"; } } }
        readonly TcpClient line = new TcpClient(); readonly Stream wire; readonly string user, pass, ip; int count, ends; string ask, session; readonly Uri place; // ends: when what is being asked has to be over, 0 without an end
        Rtsp(Uri u, string user, string pass)
        {
            if (!Yard.Home(u.DnsSafeHost) || u.Scheme != "rtsp") throw new CamTrouble(Lang.T("Esse endereço não é da sua rede.")); ip = u.DnsSafeHost; place = u; this.user = user; this.pass = pass; IAsyncResult r = line.BeginConnect(ip, u.Port > 0 ? u.Port : 554, null, null); if (!r.AsyncWaitHandle.WaitOne(5000)) { line.Close(); throw new CamTrouble(Lang.T("A câmera não respondeu.")); } line.EndConnect(r); line.ReceiveTimeout = line.SendTimeout = 10000; line.ReceiveBufferSize = 1 << 18; wire = new BufferedStream(line.GetStream(), 65536);
        }
        void Send(string method, string url, string more) { string proof = ask == null || string.IsNullOrEmpty(user) ? null : Yard.Prove(place, ask, user, pass, method, url); byte[] b = Encoding.UTF8.GetBytes(method + " " + url + " RTSP/1.0\r\nCSeq: " + ++count + "\r\nUser-Agent: BoxBox\r\n" + (session == null ? "" : "Session: " + session + "\r\n") + (proof == null ? "" : "Authorization: " + proof + "\r\n") + more + "\r\n"); NetworkStream s = line.GetStream(); s.Write(b, 0, b.Length); }
        int Byte() { if (ends != 0 && unchecked(Environment.TickCount - ends) > 0) throw new IOException(); /* one letter at a time, for ever, is not an answer */ int x = wire.ReadByte(); if (x < 0) throw new IOException(); return x; }
        byte[] Take(int n) { byte[] b = new byte[n]; int have = 0; while (have < n) { int k = wire.Read(b, have, n - have); if (k <= 0) throw new IOException(); have += k; } return b; }
        /// first: the letter already read.
        Said Hear(int first)
        {
            StringBuilder s = new StringBuilder(); s.Append((char)first); while (true) { s.Append((char)Byte()); int n = s.Length; if (n > 16384) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); if (n >= 4 && s[n - 1] == '\n' && s[n - 2] == '\r' && s[n - 3] == '\n') break; }
            string[] l = s.ToString().Split(new string[] { "\r\n" }, StringSplitOptions.None); Said r = new Said(); Match m = Regex.Match(l[0], @"^RTSP/1\.\d (\d{3})"); if (m.Success) r.Code = int.Parse(m.Groups[1].Value); for (int i = 1; i < l.Length; i++) { int c = l[i].IndexOf(':'); if (c < 1) continue; string k = l[i].Substring(0, c).Trim(), v = l[i].Substring(c + 1).Trim(); r.Head[k] = r.Head.ContainsKey(k) ? r.Head[k] + ", " + v : v; } int size; if (int.TryParse(r["Content-Length"], out size) && size > 0) { if (size > 65536) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); r.Body = Encoding.UTF8.GetString(Take(size)); } return r;
        }
        Said Ask(string method, string url, string more) { ends = Environment.TickCount + 20000; if (ends == 0) ends = 1; try { return Ask_(method, url, more); } finally { ends = 0; } }
        Said Ask_(string method, string url, string more)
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
            Track t = null; foreach (string raw in (sdp ?? "").Split('\n')) { string l = raw.Trim(); if (l.StartsWith("m=")) { if (t != null) break; Match m = Regex.Match(l, @"^m=video \d+ RTP/AVP(?:/TCP)? (\d{1,3})"); if (m.Success) t = new Track { Type = int.Parse(m.Groups[1].Value) }; continue; } if (t == null) continue; if (l.StartsWith("a=control:")) t.Control = l.Substring(10).Trim(); Match k = Regex.Match(l, @"^a=rtpmap:(\d+) ([\w.-]+)/"); if (k.Success && int.Parse(k.Groups[1].Value) == t.Type) { t.Codec = k.Groups[2].Value.ToUpperInvariant(); if (t.Codec == "HEVC") t.Codec = "H265"; } if (Regex.IsMatch(l, @"^a=fmtp:.*sprop-max-don-diff=0*[1-9]")) t.Mixed = true; foreach (Match p in Regex.Matches(l, @"sprop-(?:parameter-sets|vps|sps|pps)=([A-Za-z0-9+/=,]{4,4000})")) foreach (string x in p.Groups[1].Value.Split(',')) try { byte[] b = Convert.FromBase64String(x); if (b.Length > 1) t.Sets.Add(b); } catch (FormatException) { } } return t;
        }
        /// The sound of the camera: the first one described, whatever it is. Type is the number it travels with.
        internal sealed class Ear { public string Control, Codec; public int Type, Hertz = 8000; public bool Loud; /* Loud: the American way of the telephone, and not the European */ public bool Known { get { return (Codec == "PCMU" || Codec == "PCMA") && Hertz >= 8000 && Hertz <= 48000; } } }
        internal static Ear Listen(string sdp)
        {
            Ear t = null; foreach (string raw in (sdp ?? "").Split('\n')) { string l = raw.Trim(); if (l.StartsWith("m=")) { if (t != null) break; Match m = Regex.Match(l, @"^m=audio \d+ RTP/AVP(?:/TCP)? (\d{1,3})"); if (m.Success) { t = new Ear { Type = int.Parse(m.Groups[1].Value) }; t.Codec = t.Type == 0 ? "PCMU" : t.Type == 8 ? "PCMA" : null; } continue; } if (t == null) continue; if (l.StartsWith("a=control:")) t.Control = l.Substring(10).Trim(); Match k = Regex.Match(l, @"^a=rtpmap:(\d{1,3}) ([\w.-]+)/(\d{4,6})(?:/(\d+))?"); if (k.Success && int.Parse(k.Groups[1].Value) == t.Type) { t.Codec = k.Groups[2].Value.ToUpperInvariant(); t.Hertz = int.Parse(k.Groups[3].Value); if (k.Groups[4].Success && k.Groups[4].Value != "1") t.Codec += " x" + k.Groups[4].Value; } } if (t != null) t.Loud = t.Codec == "PCMU"; return t;
        }
        /// One packet of telephone sound, https://www.itu.int/rec/T-REC-G.711, opened into the numbers a speaker takes. null when it is not of this track.
        internal static byte[] Sound(byte[] b, Ear t)
        {
            if (b.Length < 13 || b[0] >> 6 != 2 || (b[1] & 127) != t.Type) return null; int at = 12 + (b[0] & 15) * 4, end = b.Length; if ((b[0] & 16) != 0) { if (at + 4 > end) return null; at += 4 + (b[at + 2] << 8 | b[at + 3]) * 4; } if ((b[0] & 32) != 0) end -= b[end - 1]; if (at >= end) return null; byte[] o = new byte[(end - at) * 2];
            for (int i = at, k = 0; i < end; i++, k += 2) { int v; if (t.Loud) { int x = ~b[i] & 255; v = ((x & 15) << 3) + 132 << (x >> 4 & 7); v = (x & 128) != 0 ? 132 - v : v - 132; } else { int x = b[i] ^ 0x55, e = x >> 4 & 7; v = (x & 15) << 4; v = e == 0 ? v + 8 : v + 264 << e - 1; if ((x & 128) == 0) v = -v; } o[k] = (byte)v; o[k + 1] = (byte)(v >> 8); } return o;
        }
        /// The address of the track, always in the camera itself.
        internal static string Place(string base_, string control, string ip) { if (string.IsNullOrEmpty(control) || control == "*") return base_; Uri u; if (control.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase)) { u = Yard.Own(control, ip, "rtsp"); if (u == null) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); return u.AbsoluteUri; } if (Regex.IsMatch(control, @"[\s\x00-\x1f]")) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); return base_.EndsWith("/") ? base_ + control : base_ + "/" + control; }
        Ear ear; Track Describe(Uri u, out string at)
        {
            at = u.AbsoluteUri; Said r = Ask("DESCRIBE", at, "Accept: application/sdp\r\n"); Uri b = Yard.Own(r["Content-Base"] ?? r["Content-Location"], ip, "rtsp"); if (b != null) at = b.AbsoluteUri; Track t = Read(r.Body); ear = Listen(r.Body); if (t == null) throw new CamTrouble(Lang.T("A câmera não ofereceu vídeo.")); if (t.Codec != "H264" && t.Codec != "H265" || t.Mixed) throw new CamTrouble(Lang.T("Esta câmera manda um tipo de vídeo que ainda não abro: ") + Yard.Clean(t.Codec ?? "?") + "."); return t;
        }
        /// Only asks if there is a video there, with this user and password, and gives back its kind.
        internal static string Check(Uri u, string user, string pass) { using (Rtsp r = new Rtsp(u, user, pass)) { string at; return r.Describe(u, out at).Codec; } }
        /// kind: told once, before anything is sent, which decoder will be needed. give: one whole picture, compressed, with its time in units of 100 nanoseconds. Only comes back when told to stop; anything wrong is thrown.
        /// sound: asked for only when it is given. Pieces already opened and how many a second; or null and the reason why there is none, once.
        internal static void Play(Uri u, string user, string pass, Func<bool> halt, Action<byte[], long> give, Action<string> kind = null, Action<byte[], int, string> sound = null)
        {
            using (Rtsp r = new Rtsp(u, user, pass)) using (System.Threading.Timer end = new System.Threading.Timer(delegate { if (halt()) r.line.Close(); }, null, 1000, 1000)) /* a camera that went silent does not hold the line of who already left */ try
            {
                string at; Track t = r.Describe(u, out at); if (kind != null) kind(t.Codec); Said s = r.Ask("SETUP", Place(at, t.Control, r.ip), "Transport: RTP/AVP/TCP;unicast;interleaved=0-1\r\n"); string[] id = (s["Session"] ?? "").Split(';'); r.session = Regex.IsMatch(id[0], @"^[\x21-\x7e]{1,200}$") ? id[0] : null; int rest = 60; if (id.Length > 1) { Match m = Regex.Match(id[1], @"timeout=(\d{1,4})"); if (m.Success) rest = int.Parse(m.Groups[1].Value); } rest = Math.Max(10, Math.Min(60, rest)) * 450; int lane = 0; Match i = Regex.Match(s["Transport"] ?? "", @"interleaved=(\d{1,3})"); if (i.Success) lane = int.Parse(i.Groups[1].Value);
                int second = -1; Ear e = r.ear; if (sound != null) { if (e == null) sound(null, 0, Lang.T("Esta câmera não manda som.")); else if (!e.Known) sound(null, 0, Lang.T("O som desta câmera é de um tipo que ainda não abro: ") + Yard.Clean(e.Codec ?? "?") + ". " + Lang.T("No aplicativo dela, troque para G.711.")); else try { Said q = r.Ask("SETUP", Place(at, e.Control, r.ip), "Transport: RTP/AVP/TCP;unicast;interleaved=" + (lane + 2) + "-" + (lane + 3) + "\r\n"); second = lane + 2; i = Regex.Match(q["Transport"] ?? "", @"interleaved=(\d{1,3})"); if (i.Success) second = int.Parse(i.Groups[1].Value); } catch (CamTrouble x) { if (x.Refused) throw; sound(null, 0, Lang.T("A câmera não deixou ouvir.")); } }
                r.Ask("PLAY", at, "Range: npt=0.000-\r\n"); Pieces_ p = new Pieces_(t, give); int beat = Environment.TickCount; try
                {
                    while (!halt())
                    {
                        int x = r.Byte(); if (x == '$') { int which = r.Byte(); byte[] n = r.Take(2), b = r.Take(n[0] << 8 | n[1]); if (which == lane) p.Add(b); else if (which == second && which >= 0) { byte[] pcm = Sound(b, e); if (pcm != null) sound(pcm, e.Hertz, null); } } else if (x == 'R') { Said a = r.Hear(x); if (a.Code == 401 && a["WWW-Authenticate"] != null) r.ask = a["WWW-Authenticate"]; } else if (x != '\r' && x != '\n') r.Hear(x);
                        if (unchecked(Environment.TickCount - beat) > rest) { beat = Environment.TickCount; r.Send("OPTIONS", at, ""); }
                    }
                }
                finally { try { r.Send("TEARDOWN", at, ""); } catch (IOException) { } catch (InvalidOperationException) { } catch (SocketException) { } }
            }
            catch (IOException) { if (!halt()) throw; } catch (ObjectDisposedException) { if (!halt()) throw; }
        }
        public void Dispose() { line.Close(); }

        /// Puts together the pieces a picture was cut into to travel. After a loss, waits for a picture that needs no other.
        internal sealed class Pieces_
        {
            const int Most = 4 << 20; static readonly byte[] mark = { 0, 0, 0, 1 }; readonly Track t; readonly Action<byte[], long> give; MemoryStream now = new MemoryStream(), part; int next = -1; uint clock; bool any, lost = true, key, sets; long time; uint begun; bool timed; /* begun: the clock of the picture before, because it turns back to zero after thirteen hours */ public int Lost;
            public Pieces_(Track t, Action<byte[], long> give) { this.t = t; this.give = give; }
            void Drop() { now.SetLength(0); part = null; any = key = sets = false; lost = true; }
            void Nal(byte[] b, int at, int n) { if (n < 1 || now.Length + n > Most) { Drop(); return; } if (t.Hevc) { int h = b[at] >> 1 & 63; if (h >= 16 && h <= 23) key = true; if (h == 33) sets = true; } else { int k = b[at] & 31; if (k == 5) key = true; if (k == 7) sets = true; } now.Write(mark, 0, 4); now.Write(b, at, n); any = true; }
            void End() { if (any && (!lost || key)) { byte[] b = now.ToArray(); if (key && !sets && t.Sets.Count > 0) { MemoryStream m = new MemoryStream(); foreach (byte[] s in t.Sets) { m.Write(mark, 0, 4); m.Write(s, 0, s.Length); } m.Write(b, 0, b.Length); b = m.ToArray(); } lost = false; if (!timed) { timed = true; begun = clock; } time += unchecked((int)(clock - begun)); begun = clock; give(b, time * 1000 / 9); } now.SetLength(0); any = key = sets = false; }
            public void Add(byte[] b)
            {
                if (b.Length < 13 || b[0] >> 6 != 2 || (b[1] & 127) != t.Type) return; int at = 12 + (b[0] & 15) * 4, end = b.Length; if ((b[0] & 16) != 0) { if (at + 4 > end) return; at += 4 + (b[at + 2] << 8 | b[at + 3]) * 4; } if ((b[0] & 32) != 0) end -= b[end - 1]; if (at >= end) return;
                int seq = b[2] << 8 | b[3]; uint when = (uint)(b[4] << 24 | b[5] << 16 | b[6] << 8 | b[7]); if (next >= 0 && seq != next) { Lost++; Drop(); } next = seq + 1 & 0xFFFF; if (any && when != clock) End(); clock = when; if (t.Hevc) { Hevc_(b, at, end); if ((b[1] & 128) != 0) End(); return; } int k = b[at] & 31;
                if (k > 0 && k < 24) Nal(b, at, end - at); else if (k == 24) { int i = at + 1; while (i + 2 < end) { int n = b[i] << 8 | b[i + 1]; i += 2; if (n == 0 || i + n > end) break; Nal(b, i, n); i += n; } }
                else if (k == 28 && at + 2 < end) { int h = b[at + 1]; if ((h & 128) != 0) { part = new MemoryStream(); part.WriteByte((byte)(b[at] & 0xE0 | h & 31)); } if (part != null) { if (part.Length + end - at > Most) { Drop(); return; } part.Write(b, at + 2, end - at - 2); if ((h & 64) != 0) { byte[] whole = part.ToArray(); part = null; Nal(whole, 0, whole.Length); } } } if ((b[1] & 128) != 0) End();
            }
            /// The same three ways of travelling, whole, several together and cut, with the two letters H.265 puts in front of each piece.
            void Hevc_(byte[] b, int at, int end)
            {
                if (at + 2 >= end) return; int k = b[at] >> 1 & 63; if (k < 48) { Nal(b, at, end - at); return; }
                if (k == 48) { int i = at + 2; while (i + 2 < end) { int n = b[i] << 8 | b[i + 1]; i += 2; if (n < 2 || i + n > end) break; Nal(b, i, n); i += n; } return; }
                if (k != 49 || at + 3 >= end) return; int h = b[at + 2]; if ((h & 128) != 0) { part = new MemoryStream(); part.WriteByte((byte)(b[at] & 0x81 | (h & 63) << 1)); part.WriteByte(b[at + 1]); } if (part == null) return; if (part.Length + end - at > Most) { Drop(); return; } part.Write(b, at + 3, end - at - 3); if ((h & 64) != 0) { byte[] whole = part.ToArray(); part = null; Nal(whole, 0, whole.Length); }
            }
        }
    }

    /// The decoder of H.265 is not in every Windows: it comes with some computers and, in the others, from the Microsoft Store. Here it is only looked for, never brought.
    static class Hevc
    {
        internal const string Store = "ms-windows-store://pdp/?ProductId=9NMZLZ57R3T7"; static readonly Guid Transform_ = new Guid("bf94c121-5b05-4e6f-8000-ba598961414d"); static bool seen;
        internal static string Lack { get { return Lang.T("Esta câmera manda vídeo H.265, e este Windows está sem o decodificador dele."); } }
        /// Replaced by the tests. Only a yes is remembered, because the person may bring it at any moment.
        internal static Func<bool> Any = delegate { if (seen) return true; try { Mf.Start(); return seen = Each(delegate(Mf.IActivate a) { return true; }); } catch (TapeTrouble) { return false; } catch (COMException) { return false; } catch (DllNotFoundException) { return false; } catch (EntryPointNotFoundException) { return false; } };
        /// Goes through the ones Windows has, best first, until one serves.
        static bool Each(Func<Mf.IActivate, bool> serves)
        {
            Mf.Kind k = new Mf.Kind(); k.Major = Mf.Video; k.Sub = Mf.Four("HEVC"); IntPtr list; int n; if (Mf.MFTEnumEx(Mf.Decoders, 0x41, ref k, IntPtr.Zero, out list, out n) != 0 || list == IntPtr.Zero) return false; bool ok = false; try { for (int i = 0; i < n; i++) { IntPtr p = Marshal.ReadIntPtr(list, i * IntPtr.Size); Mf.IActivate a = (Mf.IActivate)Marshal.GetObjectForIUnknown(p); Marshal.Release(p); if (ok || !serves(a)) Mf.Free(a); else ok = true; } } finally { Marshal.FreeCoTaskMem(list); } return ok;
        }
        internal static Pass Open() { Pass p = null; Each(delegate(Mf.IActivate a) { object o; Guid g = Transform_; if (a.ActivateObject(ref g, out o) != 0 || o == null) return false; p = new Pass(o, a); return true; }); if (p == null) throw new CamTrouble(Lack); return p; }
    }

    /// Opens H.264, or H.265 where there is a decoder for it, with what Windows has. Everything in the processor, and from one thread only.
    sealed class H264 : IDisposable
    {
        static readonly Guid Shown = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4"); readonly Pass p; int full, lines, wide, high;
        public H264(bool hevc = false)
        {
            Mf.Start(); p = hevc ? Hevc.Open() : Pass.Of("62ce7e72-4c71-4d20-b15d-452831a87d9d"); p.Want = Mf.Four("NV12"); try { Ready(hevc); } catch (Exception) { p.Dispose(); throw; }
        }
        void Ready(bool hevc)
        {
            Mf.IAttr a; if (p.T.GetAttributes(out a) == 0 && a != null) { Mf.Put(a, Mf.Quick, 1); /* gives each picture back at once */ Mf.Free(a); } Mf.IType i; Mf.MFCreateMediaType(out i); Mf.Put(i, Mf.Major, Mf.Video); Mf.Put(i, Mf.Sub, Mf.Four(hevc ? "HEVC" : "H264")); if (hevc) { Mf.Put(i, Mf.Size, 1920, 1080); Mf.Put(i, Mf.Interlace, 7); } /* a first guess, that the video itself corrects */ Mf.Need(p.T.SetInputType(0, i, 0), hevc ? "H265" : "H264"); Mf.Free(i); if (!p.Shape()) Mf.Need(-1, "NV12"); p.Begin();
        }
        void Size() { Mf.IType t; if (p.T.GetOutputCurrentType(0, out t) != 0) return; try { long v; Guid k = Mf.Size; if (((Mf.IAttr)t).GetUINT64(ref k, out v) != 0) return; full = wide = (int)(v >> 32); lines = high = (int)v; byte[] b = new byte[16]; int n; k = Shown; if (((Mf.IAttr)t).GetBlob(ref k, b, 16, out n) == 0 && n == 16) { int w = BitConverter.ToInt32(b, 8), h = BitConverter.ToInt32(b, 12); if (w > 0 && w <= full && h > 0 && h <= lines) { wide = w; high = h; } } } finally { Mf.Free(t); } }
        /// due: whether the picture is going to be shown; the ones in between only keep the decoder going.
        public void Feed(byte[] b, long at, Func<bool> due, Action<Shot_> give) { Mf.ISample s = Mf.Wrap(b, at, 333333); try { p.Feed(s, delegate(Mf.ISample o) { if (!due()) return; Size(); if (full < 2 || full > 8192 || lines > 8192 || (long)full * lines > 16000000) return; Shot_ x = Shot_.Nv12(Mf.Unwrap(o), full, lines, wide, high); if (x != null) give(x); }, 500); } catch (TapeTrouble) { if (!p.Unfit) throw; throw new CamTrouble(Lang.T("Esta câmera manda vídeo de 10 bits, que ainda não abro. No aplicativo dela, troque para 8 bits.")); } finally { Mf.Free(s); } }
        public void Dispose() { p.Dispose(); }
    }
}
