using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace BoxBox
{
    sealed class CamTrouble : Exception { public readonly bool Refused; public CamTrouble(string say) : base(say) { } public CamTrouble(string say, bool refused) : base(say) { Refused = refused; } } // Refused: the user or the password; trying again could lock the camera

    /// What the person wants to be told about a camera, and how sensitive it is.
    public sealed class Guarding { public bool On { get; set; } public string Rule { get; set; } /* in the words of the person; empty is any movement */ public int Sense { get; set; } /* 1 to 3 */ public bool Phone { get; set; } public bool Picture { get; set; } /* the photo goes to the phone too: off until the person asks */ public int From { get; set; } public int To { get; set; } /* hours of the day; equal is always */ public int Film { get; set; } /* -1 never chosen, 0 only the photo, 1 the small video, 2 the whole one */ public Guarding() { Sense = 2; Phone = true; Film = -1; }
        /// Starts to watch. The first time, the video of what happens is kept too: it stays in this computer, inside the space the person chose.
        internal void Begin() { On = true; if (Film < 0) Film = 1; } }

    /// A camera of the house. User and password are never here: they are encrypted, in a file of their own.
    public sealed class Cam
    {
        public string Id { get; set; } public string Name { get; set; } public string Ip { get; set; } public string Onvif { get; set; } public string Media { get; set; } public string Moves { get; set; } public string Profile { get; set; } public string Stream { get; set; } public string Big { get; set; } public string Shot { get; set; } public string Mjpeg { get; set; } public string Size { get; set; } public string Codec { get; set; } public string Shy { get; set; } public Guarding Guard { get; set; } // Stream: the small video; Big: the whole one; Shot: one photo; Moves: where to ask it to turn; Shy: the ports where the password only goes hidden
        public Cam() { Guard = new Guarding(); }
        internal string Way { get { return Stream != null ? "RTSP" : Mjpeg != null ? "MJPEG" : Shot != null ? Lang.T("fotos") : "–"; } }
    }
    /// Where a camera stands in the plan of the house, from 0 to 1, and to where it looks, in degrees: 0 is right and 90 is down. Kept apart from the camera, so that moving it does not stop who is watching by it.
    public sealed class Post_ { public string Cam { get; set; } public double X { get; set; } public double Y { get; set; } public int Face { get; set; } }
    public sealed class Cams
    {
        public const string File_ = "cameras.json", Slot = "cameras"; public List<Cam> All { get; set; } public List<Post_> Plan { get; set; } public int Days { get; set; } public double Room { get; set; } public bool Outside { get; set; } public bool Afar { get; set; } // Afar: the phone may see them; Days and Room, in GB: how long the events are kept; Outside: the person let the pictures go to an AI on the internet
        public Cams() { All = new List<Cam>(); Plan = new List<Post_>(); Days = 14; Room = 2; }
        static readonly object gate = new object(); static string At { get { return Lan.Folder == null ? null : Path.Combine(Lan.Folder, File_); } }
        /// Why the list did not open; null when it did or when there is none yet.
        internal static string Lost { get { return Unread.Why(At); } }
        public static long Stamp { get { string f = At; return f == null || !File.Exists(f) ? 0 : File.GetLastWriteTimeUtc(f).Ticks; } }
        public static Cams Now { get { string f = At; for (int i = 0; f != null && i < 4; i++) try { if (!Store.There(f)) break; /* in the middle of a swap it is away for an instant, and that is not an empty list */ Cams c = Ai.Js().Deserialize<Cams>(Store.Text(f)); if (c == null || c.All == null) break; c.Repair(); return c; } catch (IOException) { Thread.Sleep(30); } catch (UnauthorizedAccessException) { Thread.Sleep(30); } catch (ArgumentException) { break; } catch (InvalidOperationException) { break; } return new Cams(); } }
        internal void Repair() { All.RemoveAll(delegate(Cam c) { return c == null || c.Id == null || !Regex.IsMatch(c.Id, "^[0-9a-f]{8}$") || !Yard.Home(c.Ip); }); foreach (Cam c in All) { Yard.Shy_(c.Ip, c.Shy); if (c.Guard == null) c.Guard = new Guarding(); c.Guard.Sense = Math.Max(1, Math.Min(3, c.Guard.Sense)); c.Guard.Film = Math.Max(-1, Math.Min(2, c.Guard.Film)); c.Guard.From = Math.Max(0, Math.Min(23, c.Guard.From)); c.Guard.To = Math.Max(0, Math.Min(23, c.Guard.To)); } if (Plan == null) Plan = new List<Post_>(); Plan.RemoveAll(delegate(Post_ p) { return p == null || Find(p.Cam) == null || double.IsNaN(p.X) || double.IsNaN(p.Y); }); foreach (Post_ p in Plan) { p.X = Math.Max(0, Math.Min(1, p.X)); p.Y = Math.Max(0, Math.Min(1, p.Y)); p.Face = (p.Face % 360 + 360) % 360; } Days = Math.Max(1, Math.Min(365, Days)); Room = double.IsNaN(Room) ? 2 : Math.Max(.1, Math.Min(500, Room)); }
        public static bool Edit(Action<Cams> change) { if (At == null) return false; using (Mutex m = new Mutex(false, "BoxBox.Cameras")) { bool mine = false; try { try { mine = m.WaitOne(3000); } catch (AbandonedMutexException) { mine = true; } if (!mine || Unread.Why(At) != null) return false; /* what did not open is never written over */ lock (gate) { Cams c = Now; change(c); c.Repair(); return Store.Write(At, Ai.Js().Serialize(c)); } } finally { if (mine) m.ReleaseMutex(); } } }
        public Cam Find(string id) { return All.Find(delegate(Cam c) { return c.Id == id; }); }

        // ---- user and password, encrypted like every other key
        static Dictionary<string, object> Keys_() { try { return Ai.Js().DeserializeObject(Thinker.Key(Slot) ?? "{}") as Dictionary<string, object> ?? Ai.Map(); } catch (ArgumentException) { return Ai.Map(); } catch (InvalidOperationException) { return Ai.Map(); } }
        internal static bool Secret(string id, string user, string pass, Dictionary<string, object> places = null) { lock (gate) { Dictionary<string, object> k = Keys_(); if (places != null && places.Count > 0) k[id] = new object[] { user, pass ?? "", places }; else if (user == null) k.Remove(id); else k[id] = new object[] { user, pass ?? "" }; return Thinker.Keep(Slot, k.Count == 0 ? "" : Ai.Js().Serialize(k)); } }
        internal static string[] Secret(string id) { object[] o = Ai.List(Ai.Get(Keys_(), id)); return o.Length >= 2 ? new string[] { o[0] as string, o[1] as string } : new string[] { null, null }; }
        // ---- some cameras put the password inside the address of the video. Such an address is a secret like the others
        internal const string Veiled = "cifrado"; internal static bool Tells(string address) { return address != null && Regex.IsMatch(address, @"(?:pass|pwd|psw|senha|secret|token|auth)\w*=", RegexOptions.IgnoreCase); }
        /// Takes the addresses that tell something out of the camera, to go to the encrypted file.
        internal static Dictionary<string, object> Veil(Cam c)
        {
            Dictionary<string, object> d = Ai.Map(); if (Tells(c.Stream)) { d["Stream"] = c.Stream; c.Stream = Veiled; } if (Tells(c.Big)) { d["Big"] = c.Big; c.Big = Veiled; } if (Tells(c.Shot)) { d["Shot"] = c.Shot; c.Shot = Veiled; } if (Tells(c.Mjpeg)) { d["Mjpeg"] = c.Mjpeg; c.Mjpeg = Veiled; } return d;
        }
        /// The camera with its real addresses, only in the memory and only while it is being called.
        internal static Cam Whole(Cam c)
        {
            if (c.Stream != Veiled && c.Big != Veiled && c.Shot != Veiled && c.Mjpeg != Veiled) return c; object[] o = Ai.List(Ai.Get(Keys_(), c.Id)); object d = o.Length > 2 ? o[2] : null; Func<string, string, string> real = delegate(string k, string v) { return v == Veiled ? Ai.Get(d, k) as string : v; }; return new Cam { Id = c.Id, Name = c.Name, Ip = c.Ip, Onvif = c.Onvif, Media = c.Media, Moves = c.Moves, Profile = c.Profile, Size = c.Size, Codec = c.Codec, Shy = c.Shy, Guard = c.Guard, Stream = real("Stream", c.Stream), Big = real("Big", c.Big), Shot = real("Shot", c.Shot), Mjpeg = real("Mjpeg", c.Mjpeg) };
        }
        /// Puts a new camera in the list, with everything that is secret where it belongs.
        internal static bool Put(Cam c, string user, string pass) { c.Shy = Yard.Shies(c.Ip); Dictionary<string, object> d = Veil(c); return Secret(c.Id, string.IsNullOrEmpty(user) ? null : user, pass, d) && Edit(delegate(Cams x) { x.All.Add(c); }); }
        /// A camera kept before these cares existed gets them the first time it answers.
        internal static void Tidy(Cam c)
        {
            string shy = Yard.Shies(c.Ip); bool tells = Tells(c.Stream) || Tells(c.Big) || Tells(c.Shot) || Tells(c.Mjpeg); if (shy == null && !tells) return; Cam kept = Now.Find(c.Id); if (kept == null) return; tells = Tells(kept.Stream) || Tells(kept.Big) || Tells(kept.Shot) || Tells(kept.Mjpeg); if (kept.Shy == shy && !tells) return;
            if (tells) { string[] k = Secret(c.Id); Cam real = Whole(kept); if (!Secret(c.Id, k[0], k[1], Veil(real))) return; } Edit(delegate(Cams x) { Cam y = x.Find(c.Id); if (y == null) return; y.Shy = shy ?? y.Shy; Veil(y); }); if (tells) try { File.Delete(At + Store.Copy); } catch (IOException) { } catch (UnauthorizedAccessException) { } /* the version of before had the password in plain sight */
        }
        internal static bool Drop(string id) { Secret(id, null, null); return Edit(delegate(Cams c) { c.All.RemoveAll(delegate(Cam x) { return x.Id == id; }); }); }
    }

    /// One picture, four bytes a dot, from top to bottom.
    sealed class Shot_
    {
        public int Wide, High; public byte[] Dots; public byte[] Jpeg; public DateTime At = DateTime.Now; // Jpeg: as it came, when it came as a photo
        /// The size written in a JPEG, read before anything opens it: a small file can promise a picture that would fill the memory.
        internal static bool Fits(byte[] b) { if (b == null || b.Length < 12 || b[0] != 0xFF || b[1] != 0xD8) return false; int i = 2; while (i + 9 < b.Length) { if (b[i] != 0xFF) return false; int k = b[i + 1]; if (k == 0xFF) { i++; continue; } if (k >= 0xC0 && k <= 0xCF && k != 0xC4 && k != 0xC8 && k != 0xCC) { int h = b[i + 5] << 8 | b[i + 6], w = b[i + 7] << 8 | b[i + 8]; return w > 0 && h > 0 && w <= 8192 && h <= 8192 && (long)w * h <= 16000000; } if (k == 0xD9 || k == 0xDA) return false; int n = b[i + 2] << 8 | b[i + 3]; if (n < 2) return false; i += 2 + n; } return false; }
        internal static Shot_ Open(byte[] jpeg)
        {
            if (!Fits(jpeg)) return null; try { using (MemoryStream m = new MemoryStream(jpeg)) using (Bitmap b = new Bitmap(m)) { Shot_ s = Of(b); s.Jpeg = jpeg; return s; } }
            catch (ArgumentException) { return null; } catch (ExternalException) { return null; } catch (OutOfMemoryException) { return null; }
        }
        internal static Shot_ Of(Bitmap b) { BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); try { Shot_ s = new Shot_ { Wide = b.Width, High = b.Height, Dots = new byte[b.Width * b.Height * 4] }; for (int y = 0; y < s.High; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), s.Dots, y * s.Wide * 4, s.Wide * 4); return s; } finally { b.UnlockBits(d); } }
        /// As a photo, no wider than that.
        internal byte[] Photo(int most)
        {
            if (Jpeg != null && Wide <= most) return Jpeg; GCHandle h = GCHandle.Alloc(Dots, GCHandleType.Pinned); try { using (Bitmap all = new Bitmap(Wide, High, Wide * 4, PixelFormat.Format32bppRgb, h.AddrOfPinnedObject())) { int w = Math.Min(most, Wide), t = Math.Max(1, High * w / Wide); using (Bitmap b = new Bitmap(w, t, PixelFormat.Format24bppRgb)) { using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; g.DrawImage(all, 0, 0, w, t); } using (MemoryStream m = new MemoryStream()) using (EncoderParameters p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 80L); b.Save(m, Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo x) { return x.MimeType == "image/jpeg"; }), p); return m.ToArray(); } } } } finally { h.Free(); }
        }
        /// The colors videos use, turned into the ones of the screen. full: how wide each line is in the memory; the rest of it is not picture.
        internal static Shot_ Nv12(byte[] b, int full, int lines, int w, int h)
        {
            if (w < 2 || h < 2 || w > full || h > lines || (long)full * lines * 3 / 2 > b.Length) return null; Shot_ s = new Shot_ { Wide = w, High = h, Dots = new byte[w * h * 4] }; byte[] o = s.Dots; int colors = full * lines;
            for (int y = 0; y < h; y++) { int line = y * full, tint = colors + (y >> 1) * full, at = y * w * 4; for (int x = 0; x < w; x++, at += 4) { int l = 298 * (b[line + x] - 16), u = b[tint + (x & ~1)] - 128, v = b[tint + (x | 1)] - 128, blue = l + 516 * u + 128 >> 8, green = l - 100 * u - 208 * v + 128 >> 8, red = l + 409 * v + 128 >> 8; o[at] = (byte)(blue < 0 ? 0 : blue > 255 ? 255 : blue); o[at + 1] = (byte)(green < 0 ? 0 : green > 255 ? 255 : green); o[at + 2] = (byte)(red < 0 ? 0 : red > 255 ? 255 : red); o[at + 3] = 255; } } return s;
        }
    }

    /// The conversation every camera of this century understands: ONVIF, over the web.
    /// https://www.onvif.org/profiles/specifications/
    sealed class Onvif
    {
        readonly string ip, user, pass; readonly Uri at, home; TimeSpan off; static readonly Dictionary<string, TimeSpan> clocks = new Dictionary<string, TimeSpan>(); /* how wrong the clock of each camera is */
        /// home: where its main door is, when the address is of another one, like the one that turns it.
        public Onvif(string address, string ip, string user, string pass, string home = null) { this.home = Yard.Own(home ?? address, ip); this.ip = ip; this.user = user; this.pass = pass; at = Yard.Own(address, ip); if (at == null) throw new CamTrouble(Lang.T("Esse endereço não é da sua rede.")); }
        const string Device = "http://www.onvif.org/ver10/device/wsdl", Media = "http://www.onvif.org/ver10/media/wsdl", Turn = "http://www.onvif.org/ver20/ptz/wsdl", Kinds = "http://www.onvif.org/ver10/schema";
        /// Proves the password without sending it. The hour is the one of the camera, which is often wrong.
        internal static string Token(string user, string pass, byte[] nonce, string created) { using (SHA1 h = SHA1.Create()) { List<byte> b = new List<byte>(nonce); b.AddRange(Encoding.UTF8.GetBytes(created + pass)); return "<s:Header><o:Security s:mustUnderstand=\"1\" xmlns:o=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd\"><o:UsernameToken><o:Username>" + Yard.Safe(user) + "</o:Username><o:Password Type=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest\">" + Convert.ToBase64String(h.ComputeHash(b.ToArray())) + "</o:Password><o:Nonce EncodingType=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary\">" + Convert.ToBase64String(nonce) + "</o:Nonce><u:Created xmlns:u=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd\">" + created + "</u:Created></o:UsernameToken></o:Security></s:Header>"; } }
        XmlDocument Say(Uri to, string space, string body, bool open)
        {
            string head = ""; if (!open && !string.IsNullOrEmpty(user)) { byte[] n = new byte[16]; using (RandomNumberGenerator g = RandomNumberGenerator.Create()) g.GetBytes(n); head = Token(user, pass, n, (DateTime.UtcNow + off).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)); }
            byte[] x = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:n=\"" + space + "\" xmlns:t=\"" + Kinds + "\">" + head + "<s:Body>" + body + "</s:Body></s:Envelope>"); Back b = Yard.Ask(to, "POST", x, "application/soap+xml; charset=utf-8", open ? null : user, pass, 1 << 20, 6000); if (b == null) throw new CamTrouble(Lang.T("A câmera não respondeu.")); XmlDocument d = Yard.Xml(b.Body); bool fault = Yard.All(d, "Fault").Count > 0;
            if (b.Code == 401 || b.Code == 403 || fault && Regex.IsMatch(b.Text, "NotAuthorized|FailedAuthentication|not authorized", RegexOptions.IgnoreCase)) throw new CamTrouble(Lang.T("A câmera não aceitou o usuário ou a senha."), true); if (fault || b.Code >= 400) throw new CamTrouble(Lang.T("A câmera recusou o pedido.")); return d;
        }
        string Uri_(string what, string profile) { try { List<XmlElement> l = Yard.All(Say(media, Media, what == "GetSnapshotUri" ? "<n:GetSnapshotUri><n:ProfileToken>" + Yard.Safe(profile) + "</n:ProfileToken></n:GetSnapshotUri>" : "<n:GetStreamUri><n:StreamSetup><t:Stream>RTP-Unicast</t:Stream><t:Transport><t:Protocol>RTSP</t:Protocol></t:Transport></n:StreamSetup><n:ProfileToken>" + Yard.Safe(profile) + "</n:ProfileToken></n:GetStreamUri>", false), "Uri"); Uri u = l.Count == 0 ? null : what == "GetSnapshotUri" ? Yard.Own(l[0].InnerText, ip) : Yard.Own(l[0].InnerText, ip, "rtsp"); return u == null ? null : u.AbsoluteUri; } catch (CamTrouble e) { if (e.Refused) throw; return null; } }
        Uri media; sealed class Kind_ { public string Token, Codec; public int Wide, High; }
        /// The camera says what time it thinks it is, without asking who is there. A password proved at another hour is refused.
        void Hour(Uri door)
        {
            try { XmlDocument h = Say(door, Device, "<n:GetSystemDateAndTime/>", true); List<XmlElement> u = Yard.All(h, "UTCDateTime"); if (u.Count > 0) { Func<string, int> n = delegate(string k) { int v; return int.TryParse(Yard.One(u[0], k), out v) ? v : 0; }; off = new DateTime(n("Year"), n("Month"), n("Day"), n("Hour"), n("Minute"), Math.Min(59, n("Second")), DateTimeKind.Utc) - DateTime.UtcNow; } } catch (CamTrouble) { } catch (ArgumentOutOfRangeException) { }
            lock (clocks) clocks[ip] = off;
        }
        void Tune() { bool known; lock (clocks) known = clocks.TryGetValue(ip, out off); if (!known && home != null) Hour(home); }
        /// Everything that can be done with this camera. Throws with what to tell the person.
        public Cam Learn()
        {
            Hour(at);
            XmlDocument d = Say(at, Device, "<n:GetCapabilities><n:Category>All</n:Category></n:GetCapabilities>", false); Func<string, Uri> door = delegate(string k) { List<XmlElement> l = Yard.All(d, k); return l.Count == 0 ? null : Yard.Own(Yard.All(l[0], "XAddr").Count == 0 ? null : Yard.All(l[0], "XAddr")[0].InnerText, ip); }; media = door("Media"); Uri turn = door("PTZ"); if (media == null) throw new CamTrouble(Lang.T("A câmera não ofereceu vídeo."));
            XmlDocument p = Say(media, Media, "<n:GetProfiles/>", false); List<Kind_> kinds = new List<Kind_>(); string moves = null; foreach (XmlElement e in Yard.All(p, "Profiles")) { if (kinds.Count >= 32) break; Kind_ k = new Kind_ { Token = e.GetAttribute("token") }; List<XmlElement> v = Yard.All(e, "VideoEncoderConfiguration"); if (k.Token == "" || k.Token.Length > 100 || v.Count == 0) continue; k.Codec = (Yard.One(v[0], "Encoding") ?? "").ToUpperInvariant(); int.TryParse(Yard.One(v[0], "Width"), out k.Wide); int.TryParse(Yard.One(v[0], "Height"), out k.High); kinds.Add(k); if (moves == null && Yard.All(e, "PTZConfiguration").Count > 0) moves = k.Token; } if (kinds.Count == 0) throw new CamTrouble(Lang.T("A câmera não ofereceu vídeo."));
            List<Kind_> h264 = kinds.FindAll(delegate(Kind_ k) { return k.Codec == "H264"; }); bool heavy = h264.Count == 0; if (heavy) h264 = kinds.FindAll(delegate(Kind_ k) { return k.Codec == "H265" || k.Codec == "HEVC"; }); /* H.265 only when there is nothing else: not every Windows opens it */ h264.Sort(delegate(Kind_ a, Kind_ b) { return a.Wide.CompareTo(b.Wide); }); Kind_ small = h264.Find(delegate(Kind_ k) { return k.Wide >= 480; }) ?? (h264.Count > 0 ? h264[h264.Count - 1] : null), big = h264.Count > 0 ? h264[h264.Count - 1] : null, shot = big ?? kinds[0]; Cam c = new Cam { Ip = ip, Onvif = at.AbsoluteUri, Media = media.AbsoluteUri, Codec = heavy && big != null ? "H265" : shot.Codec, Size = shot.Wide > 0 ? shot.Wide + "x" + shot.High : null };
            if (small != null) c.Stream = Uri_("GetStreamUri", small.Token); if (big != null) c.Big = big == small ? c.Stream : Uri_("GetStreamUri", big.Token); c.Shot = Uri_("GetSnapshotUri", shot.Token); if (turn != null && moves != null) { c.Moves = turn.AbsoluteUri; c.Profile = moves; }
            if (c.Stream == null && c.Shot == null) throw new CamTrouble(Lang.T("A câmera não ofereceu vídeo.")); return c;
        }
        /// x, y and zoom from -1 to 1. It stops by itself when the finger leaves the button.
        public void Go(string profile, double x, double y, double zoom) { Tune(); CultureInfo i = CultureInfo.InvariantCulture; /* only what is asked: one without zoom refuses the whole request because of it */ Say(at, Turn, "<n:ContinuousMove><n:ProfileToken>" + Yard.Safe(profile) + "</n:ProfileToken><n:Velocity>" + (x != 0 || y != 0 ? "<t:PanTilt x=\"" + x.ToString("0.##", i) + "\" y=\"" + y.ToString("0.##", i) + "\"/>" : "") + (zoom != 0 ? "<t:Zoom x=\"" + zoom.ToString("0.##", i) + "\"/>" : "") + "</n:Velocity><n:Timeout>PT5S</n:Timeout></n:ContinuousMove>", false); }
        /// The places somebody left marked in it: the token and the name of each.
        public List<string[]> Spots(string profile) { Tune(); List<string[]> l = new List<string[]>(); foreach (XmlElement e in Yard.All(Say(at, Turn, "<n:GetPresets><n:ProfileToken>" + Yard.Safe(profile) + "</n:ProfileToken></n:GetPresets>", false), "Preset")) { string k = e.GetAttribute("token"); if (k == "" || k.Length > 100 || l.Count >= 24) continue; l.Add(new string[] { k, Yard.One(e, "Name") ?? Yard.Clean(k) ?? "?" }); } return l; }
        public void Visit(string profile, string spot) { Tune(); Say(at, Turn, "<n:GotoPreset><n:ProfileToken>" + Yard.Safe(profile) + "</n:ProfileToken><n:PresetToken>" + Yard.Safe(spot) + "</n:PresetToken></n:GotoPreset>", false); }
        public void Halt(string profile) { Tune(); Say(at, Turn, "<n:Stop><n:ProfileToken>" + Yard.Safe(profile) + "</n:ProfileToken><n:PanTilt>true</n:PanTilt><n:Zoom>true</n:Zoom></n:Stop>", false); }
    }

    /// Finding out how to see a camera, and seeing it.
    static class Peek
    {
        /// The paths the makers publish for who has no ONVIF. Asked one by one with what the person typed, and never again after a refusal.
        static readonly string[] Paths = { "/cam/realmonitor?channel=1&subtype=1", "/Streaming/Channels/102", "/stream2", "/" };
        /// where: an IP, or a whole address starting with rtsp or http. Throws what to tell the person; the password is never part of it.
        internal static Cam Find(string where, string onvif, string user, string pass)
        {
            where = (where ?? "").Trim(); if (Yard.Home(where)) { Yard.Fresh(where); if (onvif == null) onvif = "http://" + where + "/onvif/device_service"; CamTrouble why = null; try { return new Onvif(onvif, where, user, pass).Learn(); } catch (CamTrouble e) { if (e.Refused) throw; why = e; } foreach (string p in Paths) { string u = "rtsp://" + where + ":554" + p; try { string codec_ = Rtsp.Check(new Uri(u), user, pass); return new Cam { Ip = where, Stream = u, Big = u, Codec = codec_ }; } catch (CamTrouble e) { if (e.Refused) throw; } catch (IOException) { break; } catch (System.Net.Sockets.SocketException) { break; } } throw why; }
            Uri a; if (!Uri.TryCreate(where, UriKind.Absolute, out a) || !Yard.Home(a.DnsSafeHost)) throw new CamTrouble(Lang.T("Use o número da câmera na sua rede, como 192.168.0.21, ou o endereço inteiro que começa com rtsp ou http.")); Yard.Fresh(a.DnsSafeHost); string clean = a.Scheme + "://" + a.DnsSafeHost + (a.Port > 0 ? ":" + a.Port : "") + a.PathAndQuery;
            if (a.Scheme == "rtsp") { string codec; try { codec = Rtsp.Check(new Uri(clean), user, pass); } catch (IOException) { throw new CamTrouble(Lang.T("A câmera não respondeu.")); } catch (System.Net.Sockets.SocketException) { throw new CamTrouble(Lang.T("A câmera não respondeu.")); } return new Cam { Ip = a.DnsSafeHost, Stream = clean, Big = clean, Codec = codec }; }
            if (a.Scheme != "http" && a.Scheme != "https") throw new CamTrouble(Lang.T("Use o número da câmera na sua rede, como 192.168.0.21, ou o endereço inteiro que começa com rtsp ou http.")); int got = 0; string kind = Watch(new Uri(clean), user, pass, delegate { return got > 0; }, delegate(byte[] b) { if (Shot_.Fits(b)) got++; }); if (got == 0) throw new CamTrouble(Lang.T("Esse endereço respondeu, mas não com imagem.")); Cam c = new Cam { Ip = a.DnsSafeHost, Codec = "JPEG" }; if (kind == "mjpeg") c.Mjpeg = clean; else c.Shot = clean; return c;
        }
        /// User and password written inside the address, taken out of it: they go to the encrypted file and never to the list.
        internal static string Strip(string where, ref string user, ref string pass) { Match m = Regex.Match(where ?? "", @"^(\w+://)([^/@:]*)(?::([^/]*))?@(.+)$"); if (!m.Success) return where; if (string.IsNullOrEmpty(user)) { user = Uri.UnescapeDataString(m.Groups[2].Value); pass = Uri.UnescapeDataString(m.Groups[3].Value); } return m.Groups[1].Value + m.Groups[4].Value; }
        internal static byte[] Photo(Cam c, string user, string pass) { Uri u = c.Shot == null ? null : Yard.Own(c.Shot, c.Ip); if (u == null) return null; Back b = Yard.Ask(u, "GET", null, null, user, pass, 8 << 20, 6000); if (b == null) throw new CamTrouble(Lang.T("A câmera não respondeu.")); if (b.Code == 401 || b.Code == 403) throw new CamTrouble(Lang.T("A câmera não aceitou o usuário ou a senha."), true); return b.Code == 200 && Shot_.Fits(b.Body) ? b.Body : null; }
        /// Photos one after the other in the same answer, or a single one. Gives back which of the two it was.
        internal static string Watch(Uri u, string user, string pass, Func<bool> halt, Action<byte[]> give)
        {
            HttpWebResponse a = null; HttpWebRequest q = Yard.Open(u, "GET", null, 8000); try
            {
                try { a = (HttpWebResponse)q.GetResponse(); } catch (WebException e) { a = e.Response as HttpWebResponse; if (a == null) throw new CamTrouble(Lang.T("A câmera não respondeu.")); }
                if ((int)a.StatusCode == 401 && !string.IsNullOrEmpty(user)) { string proof = Yard.Prove(u, a.Headers["WWW-Authenticate"], user, pass, "GET", u.PathAndQuery); a.Close(); a = null; q = Yard.Open(u, "GET", proof, 8000); try { a = (HttpWebResponse)q.GetResponse(); } catch (WebException e) { a = e.Response as HttpWebResponse; if (a == null) throw new CamTrouble(Lang.T("A câmera não respondeu.")); } }
                int code = (int)a.StatusCode; if (code == 401 || code == 403) throw new CamTrouble(Lang.T("A câmera não aceitou o usuário ou a senha."), true); if (code != 200) throw new CamTrouble(Lang.T("A câmera recusou o pedido.")); bool many = (a.ContentType ?? "").StartsWith("multipart/", StringComparison.OrdinalIgnoreCase); using (Stream s = new BufferedStream(a.GetResponseStream(), 65536)) if (many) Parts(s, halt, give); else { byte[] one = Whole(s, -1); if (one != null) give(one); } return many ? "mjpeg" : "jpeg";
            }
            catch (IOException) { throw new CamTrouble(Lang.T("O vídeo parou de chegar.")); } catch (WebException) { throw new CamTrouble(Lang.T("O vídeo parou de chegar.")); } finally { q.Abort(); if (a != null) a.Close(); }
        }
        const int Biggest = 8 << 20, Patience = 20000; // Patience: milliseconds for one photo to arrive
        /// size: -1 when it was not said; then the photo goes until its own end mark.
        static byte[] Whole(Stream s, int size)
        {
            Stopwatch w = Stopwatch.StartNew(); MemoryStream m = new MemoryStream(); if (size >= 0) { byte[] b = new byte[size]; int have = 0; while (have < size) { if (w.ElapsedMilliseconds > Patience) return null; int k = s.Read(b, have, size - have); if (k <= 0) return null; have += k; } return b; } int was = 0, x, all = 0; bool begun = false; while (++all < Biggest && (x = s.ReadByte()) >= 0) { if ((all & 1023) == 0 && w.ElapsedMilliseconds > Patience) return null; if (!begun) { if (was == 0xFF && x == 0xD8) { begun = true; m.WriteByte(0xFF); m.WriteByte(0xD8); x = 0; } was = x; continue; } m.WriteByte((byte)x); if (was == 0xFF && x == 0xD9) return m.ToArray(); was = x; } return null;
        }
        internal static void Parts(Stream s, Func<bool> halt, Action<byte[]> give)
        {
            while (!halt()) { int size = -1, lines = 0, blank = 0; while (true) { StringBuilder l = new StringBuilder(); int x; while ((x = s.ReadByte()) >= 0 && x != 10) { if (x != 13) l.Append((char)x); if (l.Length > 1024) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); } if (x < 0) return; if (l.Length == 0) { if (lines > 0) break; if (++blank > 40) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); continue; } if (++lines > 40) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); Match m = Regex.Match(l.ToString(), @"^Content-Length:\s*(\d{1,8})\s*$", RegexOptions.IgnoreCase); if (m.Success) size = int.Parse(m.Groups[1].Value); } if (size > Biggest || size == 0) throw new CamTrouble(Lang.T("A câmera mandou algo que não é vídeo.")); byte[] b = Whole(s, size); if (b == null) return; give(b); }
        }
    }

    /// One camera being watched: tries the video, and falls back to photos. Works in a thread of its own and starts again by itself when the camera comes back.
    sealed class Peeper : IDisposable
    {
        public readonly Cam Cam; readonly bool big; readonly int pace; readonly Action<Shot_> give; readonly ManualResetEvent off = new ManualResetEvent(false); public volatile string Trouble; public volatile bool Lacks; public volatile string How; public volatile Shot_ Last; DateTime begun; readonly string user, pass; readonly bool light, hear; public volatile string Mute; /* why there is no sound, when it was asked for */ readonly Action<byte[], long, bool> raw; bool every; long keyed = -1; const long Patient = 40000000; // light: only opens the pictures that need no other; Patient: how far apart they may be for that to serve
        /// pace: the shortest time between two pictures, in milliseconds. What comes faster is only decoded, never turned into colors.
        /// give null: nobody looks, the video is only received. raw: each picture as it came, with its time and whether it is H.265.
        public Peeper(Cam c, bool big, int pace, Action<Shot_> give, bool light = false, Action<byte[], long, bool> raw = null, bool hear = false) { this.light = light; this.raw = raw; this.hear = hear; Cam = c = Cams.Whole(c); this.big = big; this.pace = pace; this.give = give; string[] k = Cams.Secret(c.Id); user = k[0]; pass = k[1]; Thread t = new Thread(Run); t.IsBackground = true; t.Priority = light ? ThreadPriority.Lowest : ThreadPriority.BelowNormal; t.Start(); }
        /// What the camera hears, in the speaker of this computer. What is late is dropped: a camera is only worth hearing now.
        void Loud(ref Speaker_ s, byte[] pcm, int hz, string why) { if (pcm == null) { Mute = why; return; } if (Mute != null) return; try { if (s == null) s = new Speaker_(hz, 100); if (s.Waiting < 900) s.Write(pcm, pcm.Length); } catch (IOException) { Mute = Lang.T("Sem saída de som."); } }
        /// With a game open, only the whole pictures are opened, one every few seconds: twenty times less work. A camera that sends them too far apart is opened entirely, because movement would be missed.
        void Open(H264 d, byte[] b, long at, bool hevc)
        {
            if (raw != null) raw(b, at, hevc); if (give == null) return; if (light && !every) { bool key = Sps.Key(b, hevc); if (key) keyed = at; if (keyed >= 0 && at - keyed > Patient) { every = true; return; } if (!key || !Due) return; } else if (light && keyed >= 0) { if (!Sps.Key(b, hevc)) return; keyed = -1; } d.Feed(b, at, delegate { return Due; }, Got);
        }
        bool Off { get { return off.WaitOne(0); } } Stopwatch last = Stopwatch.StartNew(); bool Due { get { return Last == null || last.ElapsedMilliseconds >= pace; } }
        void Got(Shot_ s) { if (s == null || Off) return; last.Restart(); if (Last == null) { Cam mine = Cam; ThreadPool.QueueUserWorkItem(delegate { try { Cams.Tidy(mine); } catch (Exception) { } }); } Last = s; Trouble = null; give(s); }
        void Run()
        {
            int wait = 2, bad = 0; bool lack = false; /* H.265 in a Windows without it */ while (!Off)
            {
                begun = DateTime.UtcNow; bool refused = false; try
                {
                    string video = big ? Cam.Big ?? Cam.Stream : Cam.Stream; if (video != null && bad < 2 && !lack) { How = "RTSP"; H264 d = null; Speaker_ horn = null; Action<byte[], int, string> sound = null; if (hear) { Mute = null; sound = delegate(byte[] pcm, int hz, string why) { Loud(ref horn, pcm, hz, why); }; } bool hevc = false; keyed = -1; try { Rtsp.Play(new Uri(video), user, pass, delegate { return Off; }, delegate(byte[] b, long at) { Open(d, b, at, hevc); }, delegate(string kind) { hevc = kind == "H265"; if (give == null) return; if (kind == "H265" && !Hevc.Any()) { lack = Lacks = true; throw new CamTrouble(Hevc.Lack); } d = new H264(kind == "H265"); }, sound); } finally { if (d != null) d.Dispose(); if (horn != null) { horn.Hush(); horn.Dispose(); } } }
                    else if (give == null) { off.WaitOne(60000); bad = 0; continue; } else if (Cam.Mjpeg != null) { How = "MJPEG"; Peek.Watch(new Uri(Cam.Mjpeg), user, pass, delegate { return Off; }, delegate(byte[] b) { if (Due) Got(Shot_.Open(b)); }); }
                    else if (Cam.Shot != null) { How = lack ? Lang.T("fotos, falta o H.265 no Windows") : Lang.T("fotos"); int turn = 0; while (!Off) { if (lack && ++turn % 30 == 0 && Hevc.Any()) { lack = Lacks = false; bad = 0; break; } Got(Shot_.Open(Peek.Photo(Cam, user, pass))); if (off.WaitOne(Math.Max(900, pace))) break; } } else { Trouble = Lang.T("Esta câmera ficou sem endereço de vídeo. Tire e coloque de novo."); return; }
                }
                catch (CamTrouble e) { Trouble = e.Message; refused = e.Refused; } catch (TapeTrouble) { Trouble = Lang.T("O Windows não conseguiu abrir o vídeo desta câmera."); bad = 2; } catch (IOException) { Trouble = Lang.T("O vídeo parou de chegar."); } catch (System.Net.Sockets.SocketException) { Trouble = Lang.T("A câmera não respondeu."); } catch (ObjectDisposedException) { Trouble = Lang.T("O vídeo parou de chegar."); } catch (COMException) { Trouble = Lang.T("O Windows não conseguiu abrir o vídeo desta câmera."); bad = 2; } catch (InvalidOperationException) { Trouble = Lang.T("O vídeo parou de chegar."); } catch (UriFormatException) { Trouble = Lang.T("Esta câmera ficou sem endereço de vídeo. Tire e coloque de novo."); return; } catch (Exception) { Trouble = Lang.T("O vídeo parou de chegar."); } /* what a stranger sends never takes the program down */
                if (Off || refused) return; if (lack) { if (Cam.Shot != null || Cam.Mjpeg != null) continue; if (off.WaitOne(15000)) return; if (Hevc.Any()) { lack = Lacks = false; bad = 0; } continue; } /* a wrong password is never tried twice: some cameras lock themselves */ if ((DateTime.UtcNow - begun).TotalSeconds > 60) { wait = 2; bad = 0; } else { bad++; if (Cam.Shot == null && Cam.Mjpeg == null) bad = Math.Min(bad, 1); } off.WaitOne(wait * 1000); wait = Math.Min(60, wait * 2);
            }
        }
        public void Dispose() { off.Set(); }
    }
}
