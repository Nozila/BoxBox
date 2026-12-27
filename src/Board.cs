using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// A phone or another computer that proved to be the user's. Only the print of its key is kept, so this file does not open the panel.
    /// Net: it comes by the network of Box Box, and Print is then its public key, which it proves to have at every connection.
    public sealed class Guest { public bool Net { get; set; } public string Print { get; set; } public string Who { get; set; } public string Since { get; set; } public string Last { get; set; } public Bell Bell { get; set; } }
    /// The panel for the phone. Name: the address inside the user's own network, given by Tailscale. See: may show the screen.
    public sealed class Door
    {
        public bool On { get; set; } public int Port { get; set; } public string Name { get; set; } public bool See { get; set; } public string Code { get; set; } public string CodeTime { get; set; } public int Uses { get; set; } public List<Guest> Guests { get; set; }
        /// The network of Box Box. Relay: where both sides meet; Line: "on", or why it is not; Site: where the page comes from; Key and Pen: what this computer is, made once; Secret: goes in the QR code and is worth three devices in 15 minutes.
        public string Relay { get; set; } public string Site { get; set; } public string Key { get; set; } public string Pen { get; set; } public string Line { get; set; } public string Secret { get; set; } public string SecretTime { get; set; } public int Used { get; set; }
        /// With the computer off. Away: the phones keep what they last saw and may leave letters at the relay; Think: they also get the key of Google, to answer by themselves; Pass: what proves at the relay that a phone is from here; Letters: the last ones read.
        public bool Away { get; set; } public bool Think { get; set; } public string Pass { get; set; } public List<string> Letters { get; set; }
        internal void Renew() { byte[] b = new byte[16]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); Pass = Self.Short(b); }
        internal bool Invites(DateTime now) { double m = Secret == null ? 99 : (now - Store.Time(SecretTime)).TotalMinutes; return Used < 3 && m > -1 && m < 15; }
        internal void Invite(DateTime now) { if (Key == null || Pen == null) { using (CngKey k = Curve.Fresh(false)) Key = Curve.Keep(k); using (CngKey k = Curve.Fresh(true)) Pen = Curve.Keep(k); } byte[] b = new byte[16]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); Secret = Self.Short(b); SecretTime = Store.Stamp(now); Used = 0; }
        /// The public address where a service leaves messages for this computer, or null without the relay.
        internal string Hook(string to) { if (!On || Key == null || Pen == null || string.IsNullOrEmpty(Relay)) return null; using (Self s = new Self(Key, Pen)) return Page(Regex.Replace(Relay.Trim().TrimEnd('/'), "^(?:wss|https)://", "", RegexOptions.IgnoreCase)) + "/gancho/" + s.Box + "/" + to; }
        /// What the phone needs to find this computer and to be sure that it is this one.
        internal string Invitation { get { if (Secret == null || Key == null || Relay == null) return null; using (Self s = new Self(Key, Pen)) return s.Print + "." + Secret + "." + Regex.Replace(Relay.Trim().TrimEnd('/'), "^(?:wss|https)://", "", RegexOptions.IgnoreCase); } }
        static string Page(string relay) { return relay.StartsWith("ws://") ? "http" + relay.Substring(2) : "https://" + relay; }
        internal string Far { get { string i = Invitation; return i == null ? null : (string.IsNullOrEmpty(Site) ? Page(i.Substring(i.IndexOf('.', 44) + 1)) : Site.TrimEnd('/')) + "/#n=" + i; } }
        public Door() { Port = 8747; Guests = new List<Guest>(); Letters = new List<string>(); } public bool Waits(DateTime now) { return Code != null && Uses < 3 && (now - Store.Time(CodeTime)).TotalMinutes < 15; }
        public void Fresh(DateTime now) { string s = ""; while (s.Length < 8) { string c = Phone.Secret(8).ToUpperInvariant(); foreach (char x in c) if (s.Length < 8 && "IOL01".IndexOf(x) < 0) s += x; } Code = s; CodeTime = Store.Stamp(now); Uses = 0; }
        internal string Shown { get { return Code == null ? "" : Code.Substring(0, 4) + "-" + Code.Substring(4); } }
        internal string Link(bool far) { return (far ? "https://" + Name : "http://127.0.0.1:" + Port) + "/" + (Code == null ? "" : "#c=" + Code); }
    }
    /// What the panel asks from the program near the clock.
    sealed class Desk { public Func<Dictionary<string, object>> State; public Func<string, string, bool> Press; public Action<bool> Watched; public Config Config; }

    /// The panel itself: a small site that only this computer can open. What takes it to the phone is Tailscale, inside the user's own network and with the connection protected.
    sealed class Board : Courier
    {
        TcpListener ear; int open; int wrong; DateTime calm; readonly Desk desk; readonly Func<Around> near; readonly List<string[]> notes = new List<string[]>(); Cable cable; string wired; int count; Timer nobody, plan; string planned; int looked = Environment.TickCount - 60000; internal int Port;
        public Board(Mail m, Desk d, Func<Around> n) : base(new Phone { Id = "painel", On = true, To = "painel" }, m) { desk = d; near = n; }
        protected override bool Listens { get { return false; } } protected override void Run() { } public override void Check() { }
        /// Short warnings that are not in the conversation. The rest the panel already shows.
        protected override void Post(Slip s) { if (!s.Quiet && !string.IsNullOrEmpty(s.Text) && unchecked(Environment.TickCount - Thread.VolatileRead(ref looked)) > 20000) Bells.Ring(s.Text); if (s.Choices != null) return; List<Line> l = near().Read().Talk; for (int i = Math.Max(0, l.Count - 4); i < l.Count; i++) if (l[i].Text == s.Text) return; lock (notes) { notes.Add(new string[] { (++count).ToString(), s.Text }); if (notes.Count > 5) notes.RemoveAt(0); } }
        public bool Open(int port) { for (int i = 0; i < 12; i++) try { ear = new TcpListener(IPAddress.Loopback, port + i); ear.ExclusiveAddressUse = true; ear.Start(16); Port = port + i; Thread t = new Thread(Wait_); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); return true; } catch (SocketException) { } return false; }
        void Wait_() { while (!Over) try { TcpClient c = ear.AcceptTcpClient(); if (Interlocked.Increment(ref open) > 24) { Interlocked.Decrement(ref open); c.Close(); continue; } ThreadPool.QueueUserWorkItem(delegate { try { using (c) Serve(c); } catch (IOException) { } catch (SocketException) { } catch (ObjectDisposedException) { } finally { Interlocked.Decrement(ref open); } }); } catch (SocketException) { if (Over) return; } catch (ObjectDisposedException) { return; } catch (InvalidOperationException) { return; } }
        /// The network of Box Box goes on and off with the settings.
        internal void Look(Door d) { string want = string.IsNullOrEmpty(d.Relay) || d.Key == null || d.Pen == null ? null : d.Relay + "|" + d.Key; if (want != wired) { if (cable != null) cable.Dispose(); cable = null; wired = want; if (want != null) try { cable = new Cable(d.Relay, new Self(d.Key, d.Pen), Far); cable.Told = delegate(string s) { Phones.Box.Edit(delegate(Phones x) { x.Door.Line = s; }); }; cable.Ready = delegate { planned = null; Plan(); }; cable.Left = delegate(byte[] m) { Door now = Phones.Box.Now.Door; object o = now.Away ? Away.Open(now, m) : null; return o == null || Away.Take(o, M); }; if (plan == null) plan = new Timer(delegate { Plan(); }, null, 15000, 15000); cable.Start(); } catch (CryptographicException) { cable = null; } catch (FormatException) { cable = null; } } else if (cable != null) { cable.Look(); Plan(); } }
        readonly object planning = new object();
        /// Tells the relay who may leave letters and what will ring, only when something changed.
        void Plan()
        {
            Cable w = cable; if (w == null || w.State != "on" || Over || !System.Threading.Monitor.TryEnter(planning)) return; try { Door d = Phones.Box.Now.Door; if (!d.Away || d.Pass == null) { if (planned != "") { w.Say(7, new byte[0]); planned = ""; } return; } List<KeyValuePair<DateTime, string>> l = d.Guests.Exists(delegate(Guest g) { return g.Bell != null; }) && Phones.Box.Now.Push != "never" ? Away.Coming(near().Read(), DateTime.Now) : new List<KeyValuePair<DateTime, string>>(); StringBuilder s = new StringBuilder(d.Pass); foreach (Guest g in d.Guests) if (g.Bell != null) s.Append('|').Append(g.Bell.Url); foreach (KeyValuePair<DateTime, string> x in l) s.Append('|').Append(Store.Stamp(x.Key)).Append(x.Value); string now = s.ToString(); if (now == planned) return; w.Say(7, Encoding.UTF8.GetBytes(Away.Sum(d.Pass))); w.Say(8, Encoding.UTF8.GetBytes(Away.List(d, l))); planned = now; }
            catch (AggregateException) { } catch (InvalidOperationException) { } catch (System.Net.WebSockets.WebSocketException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (CryptographicException) { } finally { System.Threading.Monitor.Exit(planning); }
        }
        internal Cable Cable { get { return cable; } }
        public override void Dispose() { base.Dispose(); if (cable != null) cable.Dispose(); cable = null; try { if (ear != null) ear.Stop(); } catch (SocketException) { } if (nobody != null) nobody.Dispose(); if (plan != null) plan.Dispose(); desk.Watched(false); }

        sealed class Ask { public string Method, Path, Query = "", Body = ""; public Dictionary<string, string> Head = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); public string this[string n] { get { string s; return Head.TryGetValue(n, out s) ? s : null; } } }
        /// big: whether this one may bring a file, asked before a single byte of it is read.
        static Ask Listen(Stream s, Func<Ask, bool> big)
        {
            byte[] b = new byte[16384]; int n = 0, end = -1; while (end < 0) { if (n == b.Length) return null; int k = s.Read(b, n, b.Length - n); if (k <= 0) return null; n += k; for (int i = Math.Max(3, n - k); i < n; i++) if (b[i] == 10 && b[i - 1] == 13 && b[i - 2] == 10 && b[i - 3] == 13) { end = i + 1; break; } }
            string[] l = Encoding.ASCII.GetString(b, 0, end - 4).Split(new string[] { "\r\n" }, StringSplitOptions.None); string[] first = l[0].Split(' '); if (first.Length != 3 || !first[2].StartsWith("HTTP/1.")) return null; Ask a = new Ask(); a.Method = first[0]; int q = first[1].IndexOf('?'); a.Path = q < 0 ? first[1] : first[1].Substring(0, q); if (q >= 0) a.Query = first[1].Substring(q + 1); for (int i = 1; i < l.Length; i++) { int c = l[i].IndexOf(':'); if (c < 1) return null; string name = l[i].Substring(0, c); if (a.Head.ContainsKey(name) && name.ToLowerInvariant() == "host") return null; a.Head[name] = l[i].Substring(c + 1).Trim(); }
            if (a["Transfer-Encoding"] != null) return null; int size; if (a["Content-Length"] == null) return a; if (!int.TryParse(a["Content-Length"], out size) || size < 0 || size > 65536 && (size > 24 << 20 || !big(a))) return null; byte[] body = new byte[size]; int have = Math.Min(size, n - end); Array.Copy(b, end, body, 0, have); while (have < size) { int k = s.Read(body, have, size - have); if (k <= 0) return null; have += k; } a.Body = Encoding.UTF8.GetString(body); return a;
        }
        static readonly Dictionary<int, string> Words = new Dictionary<int, string> { { 200, "OK" }, { 400, "Bad Request" }, { 401, "Unauthorized" }, { 403, "Forbidden" }, { 404, "Not Found" }, { 409, "Conflict" }, { 421, "Misdirected Request" }, { 423, "Locked" }, { 429, "Too Many Requests" } };
        static void Tell(Stream s, int code, string kind, byte[] body, string more)
        {
            byte[] h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " " + Words[code] + "\r\nContent-Type: " + kind + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\nCross-Origin-Opener-Policy: same-origin\r\nContent-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; connect-src 'self'; manifest-src 'self'; worker-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n" + (more ?? "Cache-Control: no-store\r\n") + "\r\n"); s.Write(h, 0, h.Length); s.Write(body, 0, body.Length); s.Flush();
        }
        static void Json(Stream s, int code, object o, string more) { Tell(s, code, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Ai.Js().Serialize(o)), more); }
        internal static string Hash(string s) { using (SHA256 h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(s))); }
        static bool Same(string a, string b) { if (a == null || b == null || a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }

        void Serve(TcpClient c)
        {
            c.ReceiveTimeout = c.SendTimeout = 10000; c.NoDelay = true; NetworkStream s = c.GetStream(); Ask a = Listen(s, delegate(Ask x) { return (x.Path == "/api/say" || x.Path == "/api/voice") && Known(x, Phones.Box.Now.Door) != null; }); if (a == null) { Tell(s, 400, "text/plain", new byte[0], null); return; } Door d = Phones.Box.Now.Door; string host = (a["Host"] ?? "").ToLowerInvariant();
            if (host != "127.0.0.1:" + Port && host != "localhost:" + Port && (string.IsNullOrEmpty(d.Name) || host != d.Name.ToLowerInvariant())) { Tell(s, 421, "text/plain", new byte[0], null); return; } // a page on the internet that points its own name here gets nothing
            bool post = a.Method == "POST"; if (a.Method != "GET" && !post) { Tell(s, 400, "text/plain", new byte[0], null); return; } if (!a.Path.StartsWith("/api/")) { File_(s, a.Path); return; }
            string from = a["Origin"]; if (post && (a["X-Box"] != "1" || from != null && !from.EndsWith("://" + host, StringComparison.OrdinalIgnoreCase))) { Json(s, 403, Ai.Map(), null); return; } bool safe = a["X-Forwarded-Proto"] == "https"; object body = null; if (post) try { body = Ai.Js().DeserializeObject(a.Body); } catch (ArgumentException) { } catch (InvalidOperationException) { } if (a.Path == "/api/pair") { Pair_(s, d, body, safe); return; }
            Guest who = Known(a, d); if (who == null) { Json(s, 401, Ai.Map(), null); return; } Do(s, a, d, who, body);
        }
        /// The same requests, by the network of Box Box: who is calling was already proved, and only the panel itself can be reached.
        void Far(Stream from, Stream s, Guest who) { Ask a = Listen(from, delegate { return true; }); if (a == null || !a.Path.StartsWith("/api/") || a.Path == "/api/pair" || a.Method != "GET" && a.Method != "POST") { Json(s, 400, Ai.Map(), null); return; } object body = null; if (a.Method == "POST") try { body = Ai.Js().DeserializeObject(a.Body); } catch (ArgumentException) { } catch (InvalidOperationException) { } Do(s, a, Phones.Box.Now.Door, who, body); }
        void Do(Stream s, Ask a, Door d, Guest who, object body)
        {
            bool post = a.Method == "POST"; if ((DateTime.Now - Store.Time(who.Last)).TotalHours > 1) { string p = who.Print; Phones.Box.Edit(delegate(Phones x) { foreach (Guest g in x.Door.Guests) if (g.Print == p) g.Last = Store.Stamp(DateTime.Now); }); }
            switch (a.Path)
            {
                case "/api/away": if (!d.Away || d.Pass == null || !who.Net) Json(s, 404, Ai.Map(), null); else Json(s, 200, Away.Kit(d, near().Read()), null); return;
                case "/api/late": { bool all = post; if (all) foreach (object o in Ai.List(Ai.Get(body, "list"))) all &= Away.Take(o, M); Json(s, all ? 200 : 409, Ai.Map(), null); return; }
                case "/api/bell": { Bell b = post ? Bells.Take(body) : null; if (b == null && !Ai.Yes(body, "off")) { Json(s, 400, Ai.Map(), null); return; } string p = who.Print; Phones.Box.Edit(delegate(Phones x) { foreach (Guest g in x.Door.Guests) if (g.Print == p) g.Bell = b; }); Plan(); if (b != null) Bells.Ring(Lang.T("Avisos ligados neste aparelho.")); Json(s, 200, Ai.Map(), null); return; }
                case "/api/state": { Thread.VolatileWrite(ref looked, Environment.TickCount); desk.Watched(true); lock (notes) { if (nobody == null) nobody = new Timer(delegate { desk.Watched(false); }, null, 12000, Timeout.Infinite); else nobody.Change(12000, Timeout.Infinite); } Dictionary<string, object> r = State(d, a.Query); r["bell"] = who.Bell != null; r["lang"] = Lang.En ? "en" : "pt"; if (who.Net && d.Away && d.Pass != null) { r["away"] = Away.Mark(d); } Json(s, 200, r, null); return; }
                case "/api/file": Give(s, a.Query); return;
                case "/api/say": { string t = (Ai.Get(body, "text") as string ?? "").Trim(), n = Ai.Get(body, "name") as string, f = Ai.Get(body, "file") as string; if (post && n != null && f != null) { byte[] b; try { b = Convert.FromBase64String(f); } catch (FormatException) { Json(s, 400, Ai.Map(), null); return; } M.Sent(this, n, delegate { return b; }, t, DateTime.Now); Json(s, 200, Ai.Map(), null); return; } if (!post) t = ""; if (t == "") { Json(s, 400, Ai.Map(), null); return; } M.Got(this, t, DateTime.Now, false); Json(s, 200, Ai.Map(), null); return; }
                case "/api/voice": { short[] h = post ? Sound(Ai.Get(body, "sound") as string) : null; if (h == null) { Json(s, 400, Ai.Map(), null); return; } string t = Ears(h, M.Hears); Json(s, t == null ? 409 : 200, Ai.Map("text", t), null); return; }
                case "/api/speak": { string at = Ai.Get(body, "time") as string, t = Ai.Get(body, "text") as string; Line l = !post || at == null || t == null ? null : near().Read().Talk.Find(delegate(Line x) { return !x.Mine && x.Time == at && x.Text == t; }); short[] v = null; if (l != null) lock (speaking) v = Film.Voices(t.Length > 1200 ? t.Substring(0, 1200) : t); if (v == null) Json(s, l == null ? 404 : 409, Ai.Map(), null); else { short[] half = new short[v.Length / 2]; for (int i = 0; i < half.Length; i++) half[i] = (short)((v[2 * i] + v[2 * i + 1]) / 2); Tell(s, 200, "audio/wav", Film.Wav(half, Media_.Writer.Hertz / 2), null); } return; }
                case "/api/answer": { string t = Ai.Get(body, "id") as string ?? ""; if (!Regex.IsMatch(t, @"^(?:tela|uso)\|[a-z ]{3,20}\|[0-9a-f: -]{8,19}$")) { Json(s, 400, Ai.Map(), null); return; } M.Got(this, t, DateTime.Now, true); Json(s, 200, Ai.Map(), null); return; }
                case "/api/stop": if (post) Reach.Stop(); Json(s, 200, Ai.Map(), null); return;
                case "/api/press": { string page = Ai.Get(body, "page") as string, name = Ai.Get(body, "name") as string; Json(s, page != null && name != null && desk.Press(page, name) ? 200 : 409, Ai.Map(), null); return; }
                case "/api/tick": Tick(body); Json(s, 200, Ai.Map(), null); return;
                case "/api/screen": { if (!d.See) { Json(s, 403, Ai.Map(), null); return; } byte[] p = M.Shut ? null : Picture(); if (p == null) Json(s, 423, Ai.Map(), null); else Tell(s, 200, "image/jpeg", p, null); return; }
                default: Json(s, 404, Ai.Map(), null); return;
            }
        }
        // ---- talking by voice from the phone
        readonly object speaking = new object();
        /// What was said, in words. null when this computer has nothing that understands speech. google: the user allowed voice to go to Gemini.
        internal static Func<short[], bool, string> Ears = delegate(short[] s, bool google) { if (!google && !Parcel.Ear) return null; string t = Film.Hear(s, google); return t == null ? Parcel.Ear ? "" : null : t.Trim(' ', '-', '—', '.') == "" ? "" : t.Trim(); };
        /// Only the one format the page makes: 16 thousand samples a second, one channel, up to 40 seconds.
        internal static short[] Sound(string code) { if (code == null || code.Length > 1800000) return null; byte[] b; try { b = Convert.FromBase64String(code); } catch (FormatException) { return null; } if (b.Length < 3244 || b.Length > 44 + 40 * 32000 || BitConverter.ToInt32(b, 0) != 0x46464952 || BitConverter.ToInt32(b, 24) != 16000 || BitConverter.ToInt32(b, 20) != 0x10001 || BitConverter.ToInt16(b, 34) != 16) return null; short[] s = new short[(b.Length - 44) / 2]; Buffer.BlockCopy(b, 44, s, 0, s.Length * 2); return s; }
        static Guest Known(Ask a, Door d) { string key = null; foreach (string x in (a["Cookie"] ?? "").Split(';')) if (x.Trim().StartsWith("box=")) key = x.Trim().Substring(4); if (key == null || key.Length != 43) return null; string p = Hash(key); return d.Guests.Find(delegate(Guest g) { return !g.Net && Same(g.Print, p); }); }
        /// A file of the conversation, asked by the place it has there and never by its name.
        void Give(Stream s, string query)
        {
            Match m = Regex.Match(query, @"^t=(\d{14})&n=(\d)$"); Line l = !m.Success ? null : near().Read().Talk.Find(delegate(Line x) { return x.With != null && Regex.Replace(x.Time, @"\D", "") == m.Groups[1].Value && x.With.Count > int.Parse(m.Groups[2].Value) && File.Exists(x.With[int.Parse(m.Groups[2].Value)]); }); string f = l == null ? null : l.With[int.Parse(m.Groups[2].Value)]; if (f == null || !Papers.Takes(f) || !File.Exists(f) || new FileInfo(f).Length > 60 << 20) { Json(s, 404, Ai.Map(), null); return; } string k = Path.GetExtension(f).ToLowerInvariant(); Tell(s, 200, k == ".png" ? "image/png" : k == ".jpg" || k == ".jpeg" ? "image/jpeg" : "application/octet-stream", File.ReadAllBytes(f), "Cache-Control: private, max-age=3600\r\nContent-Disposition: " + (k == ".png" || k == ".jpg" || k == ".jpeg" ? "inline" : "attachment") + "; filename*=UTF-8''" + Uri.EscapeDataString(Path.GetFileName(f)) + "\r\n");
        }
        void Pair_(Stream s, Door d, object body, bool safe)
        {
            string code = Regex.Replace((Ai.Get(body, "code") as string ?? "").ToUpperInvariant(), "[^A-Z0-9]", ""); if (DateTime.UtcNow < calm) { Json(s, 429, Ai.Map(), null); return; } if (!d.Waits(DateTime.Now) || !Same(code, d.Code)) { if (Interlocked.Increment(ref wrong) >= 6) { wrong = 0; calm = DateTime.UtcNow.AddMinutes(5); } Thread.Sleep(400); Json(s, 403, Ai.Map("old", !d.Waits(DateTime.Now)), null); return; }
            byte[] b = new byte[32]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); string key = Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'), who = Person(Ai.Get(body, "who") as string); Phones.Box.Edit(delegate(Phones x) { if (++x.Door.Uses >= 3) x.Door.Code = null; if (x.Door.Guests.Count >= 12) x.Door.Guests.RemoveAt(0); x.Door.Guests.Add(new Guest { Print = Hash(key), Who = who, Since = Store.Stamp(DateTime.Now), Last = Store.Stamp(DateTime.Now) }); }); wrong = 0; Json(s, 200, Ai.Map(), "Cache-Control: no-store\r\nSet-Cookie: box=" + key + "; Path=/; HttpOnly; SameSite=Strict; Max-Age=34560000" + (safe ? "; Secure" : "") + "\r\n");
        }
        /// What the phone shows. The conversation only goes again when it changed.
        Dictionary<string, object> State(Door d, string query)
        {
            Dictionary<string, object> r = desk.State(); Diary y = near().Read(); DateTime now = DateTime.Now; List<object> l = new List<object>(); Line last = y.Talk.Count == 0 ? null : y.Talk[y.Talk.Count - 1]; string mark = last == null ? "0" : Mail.Print(y.Talk.Count + last.Time + last.Text); r["mark"] = mark; if (query != "t=" + mark) { for (int i = Math.Max(0, y.Talk.Count - 40); i < y.Talk.Count; i++) { Line t = y.Talk[i]; Dictionary<string, object> o = Ai.Map("mine", t.Mine, "text", t.Text, "time", t.Time, "about", Topic.Title(y, t.Topic)); if (t.With != null) o["files"] = t.With.ConvertAll<object>(delegate(string f) { return new object[] { Path.GetFileName(f), File.Exists(f) }; }).ToArray(); l.Add(o); } r["talk"] = l.ToArray(); }
            Reach a = Reach.One; bool busy = M.Busy(); r["think"] = M.Working; if (busy) r["agent"] = Ai.Map("say", a.Say, "ask", a.State == Reach.Asking, "sure", a.Sure, "id", Mail.Print(a.Say)); if (y.Wish != null && Math.Abs((now - Store.Time(y.Wish.Time)).TotalMinutes) < 10) { r["wish"] = y.Wish.Time; r["once"] = y.Wish.Plug == Term.Id; } lock (notes) r["notes"] = notes.ToArray();
            List<object> marks = new List<object>(), events = new List<object>(), shop = new List<object>(), todo = new List<object>(), jobs = new List<object>(); foreach (Alarm x in y.Marks) marks.Add(new object[] { x.Text == "" ? x.Kind == "timer" ? "Timer" : Lang.T("Alarme") : x.Text, Clock.When(Store.Time(x.At), now) }); foreach (Event x in y.Events) if (Store.Time(x.At).AddMinutes(x.Minutes) > now && Store.Time(x.At) < now.AddDays(14) && events.Count < 12) events.Add(new object[] { x.Title, Agenda.When(x, now) }); foreach (Item x in y.Shopping) shop.Add(new object[] { x.Name, x.Done }); foreach (Pact x in y.Open) { DateTime t = Store.Time(x.Due); todo.Add(new object[] { x.What, t == DateTime.MinValue ? "" : Clock.When(t, now).Replace(" às 0:00", "") }); }
            foreach (Chore x in y.Chores) jobs.Add(new object[] { Talk.Upper(x.Text), Clock.When(Store.Time(x.Next), now) }); foreach (Goal x in y.Goals) jobs.Add(new object[] { Talk.Upper(x.Text), x.Going ? x.Met + Lang.T(" de ") + x.Points.Count + Lang.T(" pontos") : x.State == "met" ? Lang.T("Cumprida") : Lang.T("Parada") }); r["day"] = Ai.Map("title", Talk.Upper(now.ToString(Lang.F("dddd, d 'de' MMM"), Lang.Culture).Replace("-feira", "").TrimEnd('.')), "marks", marks.ToArray(), "events", events.ToArray(), "shop", shop.ToArray(), "todo", todo.ToArray(), "jobs", jobs.ToArray()); r["can"] = Ai.Map("act", Phones.Box.Now.Act, "see", d.See); return r;
        }
        void Tick(object o) { string list = Ai.Get(o, "list") as string, name = Ai.Get(o, "name") as string; bool done = Ai.Yes(o, "done"); near().Edit(delegate(Diary d) { if (list == "shop") { foreach (Item i in d.Shopping) if (i.Name == name) { i.Done = done; d.Dirty = true; break; } } else if (list == "todo") foreach (Pact p in d.Pacts) if (p.What == name && p.Done != done) { p.Done = done; d.Dirty = true; break; } }); }
        /// The main screen, small enough for the phone.
        static byte[] Picture()
        {
            try { Rectangle b = System.Windows.Forms.Screen.PrimaryScreen.Bounds; int w = Math.Min(1280, b.Width), h = b.Height * w / b.Width; using (Bitmap all = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb)) using (Bitmap small = new Bitmap(w, h, PixelFormat.Format24bppRgb)) { using (Graphics g = Graphics.FromImage(all)) g.CopyFromScreen(b.Location, Point.Empty, b.Size); using (Graphics g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(all, 0, 0, w, h); } using (MemoryStream m = new MemoryStream()) using (EncoderParameters p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 68L); small.Save(m, Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo x) { return x.MimeType == "image/jpeg"; }), p); return m.ToArray(); } } }
            catch (System.ComponentModel.Win32Exception) { return null; } catch (System.Runtime.InteropServices.ExternalException) { return null; }
        }

        // ---- the files of the site, inside the program
        static string version; static byte[] Bring(string name) { using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("painel-" + name)) { if (s == null) return null; byte[] b = new byte[s.Length]; int n = 0; while (n < b.Length) n += s.Read(b, n, b.Length - n); return b; } }
        static string Version { get { return version ?? (version = Hash(Encoding.UTF8.GetString(Bring("app.js")) + Encoding.UTF8.GetString(Bring("rede.js")) + Encoding.UTF8.GetString(Bring("idioma.js")) + Encoding.UTF8.GetString(Bring("fala.js")) + Encoding.UTF8.GetString(Bring("app.css")) + Encoding.UTF8.GetString(Bring("index.html"))).Substring(0, 8).Replace('+', 'a').Replace('/', 'b')); } }
        void File_(Stream s, string path)
        {
            string cache = "Cache-Control: no-cache\r\n"; if (path == "/") { Tell(s, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Bring("index.html")).Replace("content=\"rede\"", "content=\"direto\"")), cache); return; } if (path == "/app.js" || path == "/rede.js" || path == "/idioma.js" || path == "/fala.js" || path == "/app.css") { Tell(s, 200, path != "/app.css" ? "text/javascript; charset=utf-8" : "text/css; charset=utf-8", Bring(path.Substring(1)), cache); return; } if (path == "/sw.js") { Tell(s, 200, "text/javascript; charset=utf-8", Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Bring("sw.js")).Replace("{V}", Version)), cache); return; }
            Config c = desk.Config; Skin k = Palette.Get(c.Palette).Dark; if (path == "/app.webmanifest") { string back = "#" + k.Body.ToString("X6"); Tell(s, 200, "application/manifest+json; charset=utf-8", Encoding.UTF8.GetBytes(Ai.Js().Serialize(Ai.Map("name", "Box Box", "short_name", "Box Box", "description", Lang.T("O seu computador, no celular"), "lang", Lang.Culture.Name, "id", "/", "start_url", "/", "scope", "/", "display", "standalone", "orientation", "portrait", "background_color", back, "theme_color", back, "icons", new object[] { Ai.Map("src", "/icon-192.png", "sizes", "192x192", "type", "image/png", "purpose", "any"), Ai.Map("src", "/icon-512.png", "sizes", "512x512", "type", "image/png", "purpose", "any"), Ai.Map("src", "/icon-512.png", "sizes", "512x512", "type", "image/png", "purpose", "maskable") }))), cache); return; }
            Match m = Regex.Match(path, @"^/icon-(180|192|512|96)\.png$"); if (!m.Success) { Tell(s, 404, "text/plain", new byte[0], null); return; } Tell(s, 200, "image/png", Icon_(int.Parse(m.Groups[1].Value), c, k), cache);
        }
        /// The same mark for other services. bare: white over nothing, the way Teams asks for the small one.
        internal static byte[] Icon(int n, bool bare)
        {
            if (!bare) { Config c = new Config(); c.Repair(); return Icon_(n, c, Palette.Get(c.Palette).Dark); }
            using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(n, n)) using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) using (System.Drawing.Pen p = new System.Drawing.Pen(System.Drawing.Color.White, n * .09f)) using (MemoryStream m = new MemoryStream()) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; float d = n * .12f, w = n - 2 * d; g.DrawArc(p, d, d, w, w, 120, 120); g.DrawArc(p, d, d, w, w, 300, 120); g.FillRectangle(System.Drawing.Brushes.White, n * .36f, n * .38f, n * .09f, n * .24f); g.FillRectangle(System.Drawing.Brushes.White, n * .55f, n * .38f, n * .09f, n * .24f); b.Save(m, System.Drawing.Imaging.ImageFormat.Png); return m.ToArray(); }
        }
        static byte[] Icon_(int n, Config c, Skin k)
        {
            using (Bitmap b = new Bitmap(n, n, PixelFormat.Format24bppRgb)) using (Graphics g = Graphics.FromImage(b)) using (MemoryStream o = new MemoryStream()) { int inside = n * (n == 96 ? 100 : 72) / 100; g.Clear(Color.FromArgb(unchecked((int)(0xFF000000 | k.Body)))); using (Bitmap face = Icons.Draw(inside, c.Shape, c.Palette)) g.DrawImage(face, (n - inside) / 2, (n - inside) / 2, inside, inside); b.Save(o, ImageFormat.Png); return o.ToArray(); }
        }
        /// The page as a folder, to be put on any site. It talks to the computer only by the network of Box Box. The list of sums lets anybody check that a site serves exactly this.
        internal static int Export(string to)
        {
            Directory.CreateDirectory(to); Config c = new Config(); c.Repair(); Skin k = Palette.Get(c.Palette).Dark; string back = "#" + k.Body.ToString("X6"); Dictionary<string, byte[]> l = new Dictionary<string, byte[]>(); foreach (string f in new string[] { "app.css", "app.js", "rede.js", "idioma.js", "fala.js" }) l[f] = Bring(f);
            l["index.html"] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Bring("index.html")).Replace("<meta name=\"box\"", "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; connect-src 'self' https://generativelanguage.googleapis.com wss: ws://127.0.0.1:* ws://localhost:*; manifest-src 'self'; worker-src 'self'; base-uri 'none'; form-action 'none'\">\n<meta name=\"box\"")); l["sw.js"] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Bring("sw.js")).Replace("{V}", Version)); foreach (int n in new int[] { 96, 180, 192, 512 }) l["icon-" + n + ".png"] = Icon_(n, c, k);
            l["app.webmanifest"] = Encoding.UTF8.GetBytes(Ai.Js().Serialize(Ai.Map("name", "Box Box", "short_name", "Box Box", "description", Lang.T("O seu computador, no celular"), "lang", "pt-BR", "id", "./", "start_url", "./", "scope", "./", "display", "standalone", "orientation", "portrait", "background_color", back, "theme_color", back, "icons", new object[] { Ai.Map("src", "icon-192.png", "sizes", "192x192", "type", "image/png", "purpose", "any"), Ai.Map("src", "icon-512.png", "sizes", "512x512", "type", "image/png", "purpose", "any"), Ai.Map("src", "icon-512.png", "sizes", "512x512", "type", "image/png", "purpose", "maskable") })));
            List<string> names = new List<string>(l.Keys), sums = new List<string>(); names.Sort(StringComparer.Ordinal); foreach (string n in names) { File.WriteAllBytes(Path.Combine(to, n), l[n]); using (SHA256 h = SHA256.Create()) sums.Add(BitConverter.ToString(h.ComputeHash(l[n])).Replace("-", "").ToLowerInvariant() + "  " + n); } File.WriteAllText(Path.Combine(to, "_headers"), "/*\n  X-Frame-Options: DENY\n  X-Content-Type-Options: nosniff\n  Referrer-Policy: no-referrer\n  Cache-Control: no-cache\n"); File.WriteAllText(Path.Combine(to, "SHA256SUMS.txt"), string.Join("\n", sums.ToArray()) + "\n"); return 0;
        }
    }

    /// Tailscale, the free program that joins the user's own devices in a private network. It is the user who installs it and signs in.
    static class Tail
    {
        internal static string Exe = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Tailscale\tailscale.exe"); internal const int Far = 8443; // not 443, so that nothing the user already published there is replaced
        public sealed class Look { public string State, Name, Text, Ask; } // State: missing, login, stopped, ready; Ask: a page where the user has to allow something
        static string Run(string args, int ms, out bool ok)
        {
            StringBuilder b = new StringBuilder(); ok = false; try { using (Process p = new Process()) { p.StartInfo = new ProcessStartInfo(Exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 }; DataReceivedEventHandler add = delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (b) b.Append(e.Data).Append('\n'); }; p.OutputDataReceived += add; p.ErrorDataReceived += add; p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine(); if (p.WaitForExit(ms)) { p.WaitForExit(); ok = p.ExitCode == 0; } else try { p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } } } catch (System.ComponentModel.Win32Exception) { } lock (b) return b.ToString();
        }
        public static Look See()
        {
            Look l = new Look(); if (!File.Exists(Exe)) { l.State = "missing"; return l; } bool ok; string s = Run("status --json", 8000, out ok); object o = null; int at = s.IndexOf('{'); try { if (at >= 0) o = Ai.Js().DeserializeObject(s.Substring(at)); } catch (ArgumentException) { } catch (InvalidOperationException) { } string how = Ai.Get(o, "BackendState") as string; l.State = how == "Running" ? "ready" : how == "NeedsLogin" || how == "NeedsMachineAuth" ? "login" : "stopped"; string n = Ai.Get(Ai.Get(o, "Self"), "DNSName") as string; if (!string.IsNullOrEmpty(n)) l.Name = n.TrimEnd('.').ToLowerInvariant() + ":" + Far; else if (l.State == "ready") l.State = "stopped"; return l;
        }
        /// Puts the panel on the user's private network. Nothing is published on the internet.
        public static Look Share(int port) { Look l = See(); if (l.State != "ready") return l; bool ok; string s = Run("serve --bg --https=" + Far + " http://127.0.0.1:" + port, 20000, out ok); Match m = Regex.Match(s, @"https://login\.tailscale\.com/\S+"); if (m.Success) { l.Ask = m.Value; l.Text = Lang.T("Falta permitir isso uma vez na sua conta do Tailscale."); } else if (!ok) l.Text = Lang.T("O Tailscale não liberou o endereço. Ele disse: ") + (s.Trim() == "" ? Lang.T("nada") : s.Trim().Length > 200 ? s.Trim().Substring(0, 200) + "…" : s.Trim()); return l; }
        public static void Hide() { if (!File.Exists(Exe)) return; bool ok; Run("serve --https=" + Far + " off", 10000, out ok); }
    }
}
