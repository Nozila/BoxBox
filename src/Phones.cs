using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// One way of reaching the user away from the computer. To: the only conversation it answers; everything else is ignored.
    public sealed class Phone
    {
        public string Id { get; set; } public string Token { get; set; } public string Bot { get; set; } public string BotId { get; set; } public string To { get; set; } public string User { get; set; } public string Who { get; set; } public bool On { get; set; } public string Trouble { get; set; } public string Code { get; set; } public string CodeTime { get; set; } public string Home { get; set; } public string Extra { get; set; } public string Show { get; set; } public string Step { get; set; } public string Ring { get; set; } // Show: what the phone has to photograph now; Step: what is being done to get there; Ring: the window asks for a test; // Home: the server, where each one has its own; Extra: the second thing some of them ask for
        public bool Paired { get { return !string.IsNullOrEmpty(To); } } public string Name { get { return Id == "whatsapp" ? "WhatsApp" : Id == "telegram" ? "Telegram" : Id == "discord" ? "Discord" : Id == "ntfy" ? "ntfy" : Way.Get(Id) == null ? Id : Way.Get(Id).Title; } }
        /// The address that opens the conversation on the phone, with the code already inside where the service allows it.
        public string Link { get { return Id == "telegram" ? "https://t.me/" + Bot + (Paired || Code == null ? "" : "?start=" + Code) : Id == "discord" ? "https://discord.com/oauth2/authorize?client_id=" + BotId + "&scope=bot&permissions=0" : Id == "ntfy" ? "https://ntfy.sh/" + To : null; } }
        internal string Mark { get { return Id == "whatsapp" || Id == "signal" ? On + "/" + Token + "/" + Extra : On + "/" + Token + "/" + To + "/" + User + "/" + Code + "/" + Home + "/" + Extra; } }
        public bool Waits(DateTime now) { return !Paired && Code != null && (now - Store.Time(CodeTime)).TotalMinutes < 15; }
        /// A code that nobody guesses, for the first message to prove that it comes from who is in front of this computer.
        internal static string Secret(int n) { const string a = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789"; char[] c = new char[n]; byte[] b = new byte[1]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) for (int i = 0; i < n; ) { r.GetBytes(b); if (b[0] < 256 / a.Length * a.Length) c[i++] = a[b[0] % a.Length]; } return new string(c); }
        public void Fresh(DateTime now) { Code = Secret(10); CodeTime = Store.Stamp(now); To = User = Who = null; if (Id == "whatsapp") { Show = Step = null; Extra = Secret(8); } if (Id == "signal") { Show = Step = null; Token = Secret(8); } }
    }
    public sealed class Phones
    {
        public List<Phone> All { get; set; } public string Push { get; set; } public bool Act { get; set; } public bool Hear { get; set; } public string Cell { get; set; } public string CellName { get; set; } /* the phone whose text messages may be read and sent, by Bluetooth */ public Door Door { get; set; } // Push: away, always, never; Act: may use the screen when asked from the phone; Hear: voice messages may go to Google to become text
        public Phones() { All = new List<Phone>(); Push = "away"; Door = new Door(); } internal static readonly Vault<Phones> Box = new Vault<Phones>("canais.dat", "BoxBox.Canais");
        public Phone Get(string id) { return All.Find(delegate(Phone p) { return p.Id == id; }); }
        internal static bool Set(string id, Action<Phone> change) { return Box.Edit(delegate(Phones x) { Phone p = x.Get(id); if (p != null) change(p); }); }
    }

    sealed class PhoneError : Exception { public readonly int Code; public readonly double Wait; public readonly bool Final; /* it was already on its way when the line fell: it may have arrived */ public bool Doubt; public PhoneError(int code, string say, double wait, bool final) : base(say) { Code = code; Wait = wait; Final = final; } } // Final: trying again will not help
    sealed class Slip { public string Text; public string[][] Choices; public bool Quiet; public DateTime At = DateTime.Now; public List<string> Files; int at, gone; /* how many of its parts already arrived */ internal bool Fresh { get { return gone == 0 && only == null; } } internal void Again() { at = 0; }
        /// The parts that may have arrived and may not. They are never sent again by themselves: the person decides (Left, Of).
        internal readonly List<int> Lost = new List<int>(); internal bool Notice, Dated, Kept; internal DateTime Born = DateTime.Now; List<int> only; int rest, tried = -1; bool loose; DateTime since; string stem = Guid.NewGuid().ToString("N").Substring(0, 20);
        /// The number of the part being sent, the same however many times it is tried.
        internal string Key { get { return stem + "-" + at; } } 
        /// What is left of it to send, for the person who asks for it again: the parts in doubt and the ones that were never tried.
        internal Unsure Left(string who, DateTime now) { return new Unsure { Who = who, Id = stem, Text = Text, Files = Files, At = Store.Stamp(At), Time = Store.Stamp(now), Parts = new List<int>(Lost), From = gone }; }
        internal static Slip Of(Unsure u) { return new Slip { Text = u.Text ?? "", Files = u.Files, At = Store.Time(u.At), only = u.Parts ?? new List<int>(), rest = u.From }; }
        internal string Id { get { return stem; } }
        /// How it stands now, for the disk. trying: it is on its way at this moment, and the part that is going may arrive.
        internal Waiting_ Line(string who, bool trying) { return new Waiting_ { Who = who, Id = stem, Text = Text, Files = Files, Choices = Choices, Quiet = Quiet, Notice = Notice, Dated = Dated, At = Store.Stamp(At), Time = Store.Stamp(Born), Parts = new List<int>(Lost), From = gone, Trying = trying || loose }; }
        /// The same message, after the program closed and opened: what arrived does not go again, and the part that may have arrived is in doubt.
        internal static Slip Of(Waiting_ w) { Slip s = new Slip { Text = w.Text ?? "", Files = w.Files, Choices = w.Choices, Quiet = w.Quiet, Notice = w.Notice, Dated = w.Dated, At = Store.Time(w.At), Born = Store.Time(w.Time), stem = w.Id, gone = w.From, Kept = true }; if (w.Parts != null) s.Lost.AddRange(w.Parts); if (w.Trying) { s.Lost.Add(s.gone); s.gone++; } return s; }
        /// One part: when the message is tried again, what already arrived does not go twice. safe: for how many seconds the service itself knows the same number and does not show it again, 0 when it never does.
        internal void Part(Action go, double safe = 0)
        {
            int i = at++; if (i < gone || only != null && i < rest && !only.Contains(i)) return; if (tried != i) { tried = i; loose = false; since = DateTime.UtcNow; } if (loose && (DateTime.UtcNow - since).TotalSeconds >= safe) { Lost.Add(i); gone = i + 1; return; }
            try { go(); } catch (PhoneError e) { if (!e.Doubt) throw; loose = true; if ((DateTime.UtcNow - since).TotalSeconds < safe) throw new PhoneError(e.Code, e.Message, e.Wait, false); Lost.Add(i); } gone = i + 1;
        }
        internal IEnumerable<string> Ready(long most) { if (Files != null) foreach (string f in Files) if (File.Exists(f) && new FileInfo(f).Length < most) yield return f; } } // Choices: what each button says and what it sends back
    /// A file on its way to the phone, in the form a page would send it.
    sealed class Bundle
    {
        internal const string Edge = "----caixa7d91f0b2"; public string Field, File; public readonly Dictionary<string, string> Fields = new Dictionary<string, string>();
        public byte[] Bytes() { using (MemoryStream m = new MemoryStream()) { Action<string> w = delegate(string s) { byte[] b = Encoding.UTF8.GetBytes(s); m.Write(b, 0, b.Length); }; foreach (KeyValuePair<string, string> f in Fields) w("--" + Edge + "\r\nContent-Disposition: form-data; name=\"" + f.Key + "\"\r\n\r\n" + f.Value + "\r\n"); w("--" + Edge + "\r\nContent-Disposition: form-data; name=\"" + Field + "\"; filename=\"" + Path.GetFileName(File).Replace("\"", "") + "\"\r\nContent-Type: application/octet-stream\r\n\r\n"); byte[] d = System.IO.File.ReadAllBytes(File); m.Write(d, 0, d.Length); w("\r\n--" + Edge + "--\r\n"); return m.ToArray(); } }
    }

    sealed class Raw { public byte[] Bytes; } // goes as it is

    /// Talks to one service. Nothing connects to this computer: it is always the one who calls.
    abstract class Courier : IDisposable
    {
        protected readonly Phone P; protected readonly Mail M; protected readonly ManualResetEvent Off = new ManualResetEvent(false); internal readonly string Mark; volatile HttpWebRequest live; readonly Queue<Slip> box = new Queue<Slip>(); bool going;
        /// Said to who passes on a message written by somebody else: that is something to read, and not an order of the owner.
        protected static string Passed { get { return Lang.T("Essa mensagem foi encaminhada, e eu não faço o que outra pessoa escreveu. Se é isso que você quer, escreva com as suas palavras."); } }
        protected Courier(Phone p, Mail m) { P = p; M = m; Mark = p.Mark; } readonly AutoResetEvent up = new AutoResetEvent(false), post = new AutoResetEvent(false); protected volatile Action Cut_; /* lets go of the line that is open now */
        /// The computer woke up, or somebody came back. What was waiting to try again tries now. slept: the line of before is dead even if nobody said so, and without this it would only be noticed after a minute or more without hearing anybody.
        internal virtual void Back(bool slept) { up.Set(); post.Set(); if (!slept) return; HttpWebRequest q = live; if (q != null) q.Abort(); Action c = Cut_; if (c != null) c(); }
        /// Waits, unless it was the service that asked for this long. True when it is time to stop.
        bool Rest_(double seconds, bool told, AutoResetEvent sooner, ref int bad) { int ms = (int)(seconds * 1000); if (told) return Off.WaitOne(ms); int n = WaitHandle.WaitAny(new WaitHandle[] { Off, sooner }, ms); if (n == 1) bad = 0; return n == 0; }
        internal Phone Phone { get { return P; } } protected bool Over { get { return Off.WaitOne(0); } }
        internal static Courier For(Phone p, Mail m) { return p.Id == "whatsapp" ? new Whats_(p, m) : p.Id == "signal" ? new Signal_(p, m) : p.Id == "telegram" ? (Courier)new Telegram_(p, m) : p.Id == "discord" ? (Courier)new Discord_(p, m) : p.Id == "slack" ? new Slack_(p, m) : p.Id == "teams" ? new Teams_(p, m) : p.Id == "matrix" ? new Matrix_(p, m) : p.Id == "mattermost" ? new Mattermost_(p, m) : p.Id == "zulip" ? new Zulip_(p, m) : p.Id == "mail" ? new Mail_(p, m) : (Courier)new Ntfy_(p, m); }
        /// Listens until it is told to stop.
        protected abstract void Run(); protected abstract void Post(Slip s); public virtual void Typing() { } internal virtual string Welcome(string who) { return Lang.T("Pronto, ") + who + Lang.T(". Este é o seu Box Box. Escreva como se falasse comigo no computador: peça um lembrete, pergunte como está a placa de vídeo ou o que tem para hoje. Só respondo a você."); } protected virtual bool Listens { get { return true; } }
        public void Start()
        {
            if (!Listens) return; Thread t = new Thread(delegate()
            {
                int bad = 0; while (!Over) { DateTime from = DateTime.UtcNow; double wait; bool told = false; try { Run(); bad = 0; wait = 1; } catch (PhoneError e) { if (Over) return; if ((DateTime.UtcNow - from).TotalMinutes > 2) bad = 0; bad++; if (e.Final || bad == 3) M.Note(P, e.Message); if (e.Final) return; told = e.Wait > 0; wait = e.Wait > 0 ? e.Wait : bad == 1 ? 1 : Math.Min(300, 2 << Math.Min(8, bad)); } catch (ObjectDisposedException) { return; } if (Rest_(Math.Min(3600, wait), told, up, ref bad)) return; }
            }); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start();
        }
        /// Leaves the message in the box; what does not go now is tried again for a while, also after the program closes and opens.
        public void Say(Slip s)
        {
            lock (box) { box.Enqueue(s); if (stuck && !s.Kept) Hold_(s, false); if (going) return; going = true; } ThreadPool.QueueUserWorkItem(delegate { int bad = 0, shy = 0; while (true) { Slip x; lock (box) { if (box.Count == 0 || Over) { going = stuck = false; foreach (Slip y in box) Lineup.Free(y.Id); return; } x = box.Peek(); } double late = (DateTime.Now - x.At).TotalMinutes; if (late > 5 && (bad > 0 || x.Kept) && x.Fresh && !x.Dated) { x.Text = Lang.T("(das ") + Clock.Hour(x.At) + ") " + x.Text; x.Dated = true; }
                if (x.Kept && !Hold_(x, true) && shy++ < 3) { Rest_(Gap(1), false, post, ref bad); continue; } /* the disk has to know that it left before it leaves, or a fall right after would send it twice */
                double wait = 0; bool told = false; try { x.Again(); lock (box) flying = x; Post(x); bad = 0; if (x.Lost.Count > 0) Unsure_(x, true); } catch (PhoneError e) { bad++; if (e.Final) M.Note(P, e.Message); else if (bad < 9 || e.Code <= 0 && (DateTime.Now - x.Born).TotalHours < Doubts.Hours) wait = (told = e.Wait > 0) ? e.Wait : Gap(bad); /* without internet it waits for it; what the service refuses again and again does not hold the others */ else Unsure_(x, false); } catch (IOException) { Unsure_(x, false); } catch (UnauthorizedAccessException) { Unsure_(x, false); } /* the file that went with it did not open */
                if (wait > 0) { lock (box) { flying = null; stuck = true; foreach (Slip y in box) if (y == x || !y.Kept) Hold_(y, false); } Rest_(Math.Min(900, wait), told, post, ref bad); continue; } bad = shy = 0; lock (box) { box.Dequeue(); flying = null; if (box.Count == 0) stuck = false; } if (x.Kept) Lineup.Drop(x.Id); } });
        }
        bool stuck; Slip flying; /* the one that is leaving now; both under the lock of the box */
        bool Hold_(Slip s, bool trying) { s.Kept = true; return Lineup.Keep(new List<Waiting_> { s.Line(Who(P), trying) }, DateTime.Now); }
        /// What was waiting when the program closed goes back to the line. What was already on its way is not sent again: it becomes a doubt, and is told.
        internal void Resume()
        {
            foreach (Waiting_ w in Lineup.Take(Who(P), DateTime.Now)) { if (!w.Trying) { Say(Slip.Of(w)); continue; } Slip s = Slip.Of(w); Unsure_(s, true); Lineup.Drop(w.Id); }
        }
        /// Closing with something in the box: it is written before the program goes.
        void Close_() { lock (box) foreach (Slip y in box) if (!y.Kept || y == flying) Hold_(y, y == flying); }
        /// Now, on this thread, to know whether it arrived.
        internal void Now(Slip s) { s.Again(); Post(s); if (s.Lost.Count > 0) throw new PhoneError(0, Lang.T("Não sei se chegou: a conexão caiu no meio. Veja lá antes de mandar de novo."), 0, true); }
        /// The account a message goes to: another one, connected later in the same place, never gets it.
        internal static string Who(Phone p) { return p.Id + "/" + Mail.Print(p.Token + "/" + p.Extra + (p.Id == "whatsapp" || p.Id == "signal" ? "" : "/" + p.To)); } /* those two say who they are again each time they connect, not always in the same words */
        internal static Func<int, double> Gap = delegate(int bad) { return bad < 9 ? 2 << bad : 900; };
        /// It may have arrived (went), or it did not go. Says so where the person can see it, once, and keeps it for a day in case they want it again.
        void Unsure_(Slip x, bool went)
        {
            string at = Clock.Hour(x.At), say = went ? Lang.T("Não sei se a mensagem das ") + at + Lang.T(" chegou, e não mandei de novo sozinho.") : Lang.T("Não consegui mandar a mensagem das ") + at + "."; if (!Listens || x.Notice) { M.Note(P, say); return; } Doubts.Keep(x.Left(Who(P), DateTime.Now), DateTime.Now); lock (box) { foreach (Slip y in box) if (y.Notice) return; }
            Say(new Slip { Notice = true, Quiet = true, Text = say + (went ? Lang.T(" Se ela não está aqui, responda “manda de novo”.") : Lang.T(" Se ainda quiser, responda “manda de novo”.")) });
        }
        /// The person looked, and wants it again. False: nothing was in doubt, and the sentence is an ordinary one.
        internal bool Resend(string text)
        {
            if (!Regex.IsMatch(Talk.Plain(text ?? "").Trim(), @"^(?:(?:sim|pode|yes) )?(?:(?:manda|mande|mandar|envia|envie|enviar) (?:ela )?(?:de novo|outra vez|novamente)|send (?:it |that )?again|resend(?: it)?)$")) return false; List<Unsure> l = Doubts.Take(Who(P), DateTime.Now); foreach (Unsure u in l) Say(Slip.Of(u)); return l.Count > 0;
        }
        /// What the person never sees, as a file still without a message: doing it twice does no harm.
        protected static object Unseen(Func<object> go) { try { return go(); } catch (PhoneError e) { if (!e.Doubt) throw; throw new PhoneError(e.Code, e.Message, e.Wait, false); } }
        /// In pieces that the service accepts, cut between lines or words.
        internal static List<string> Cut(string s, int most) { List<string> l = new List<string>(); s = (s ?? "").Trim(); while (s.Length > most) { int at = s.LastIndexOf('\n', most - 1); if (at < most / 2) at = s.LastIndexOf(' ', most - 1); if (at < most / 2) at = char.IsHighSurrogate(s[most - 1]) ? most - 1 : most; l.Add(s.Substring(0, at).TrimEnd()); s = s.Substring(at).TrimStart(); } if (s != "") l.Add(s); return l; }
        /// Name of who wrote, kept short because it is shown to the user.
        internal static string Person(string s) { s = Regex.Replace(s ?? "", @"[\p{C}]", "").Trim(); return s == "" ? Lang.T("você") : s.Length > 40 ? s.Substring(0, 40) : s; }
        /// The first message has to bring the code. Whoever sends anything else gets no answer at all.
        protected bool Pair(string text, string to, string user, string who) { if (!P.Waits(DateTime.Now) || !Regex.IsMatch(text ?? "", @"(?:^|\s)" + P.Code + @"(?:\s|$)")) return false; Off.Set(); M.Paired(P, to, user, Person(who)); return true; }
        /// long_: the request that is allowed to stay waiting, and that ends when this one is closed.
        protected object Rest(string method, string url, string auth, object body, int ms, bool long_)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Method = method; q.AllowAutoRedirect = false; q.Timeout = q.ReadWriteTimeout = ms; q.UserAgent = P.Id == "discord" ? "DiscordBot (https://discord.com, 4)" : "BoxBox/4"; q.ServicePoint.ConnectionLimit = 8; q.ServicePoint.Expect100Continue = false; if (auth != null) q.Headers["Authorization"] = auth; bool mayGo = false, writes = method != "GET" && !long_; if (writes) { q.KeepAlive = false; q.ConnectionGroupName = "envio"; } /* on a line of its own: one that died while the computer slept would leave every message in doubt */ if (long_) { live = q; if (Over) throw new ObjectDisposedException("Courier"); }
            try
            {
                Bundle box_ = body as Bundle; if (box_ != null) { byte[] b = box_.Bytes(); q.ContentType = "multipart/form-data; boundary=" + Bundle.Edge; q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); } else if (body != null) { Raw raw = body as Raw; string form = body as string; byte[] b = raw != null ? raw.Bytes : Encoding.UTF8.GetBytes(form ?? Ai.Js().Serialize(body)); q.ContentType = raw != null ? "application/octet-stream" : form != null ? "application/x-www-form-urlencoded" : "application/json; charset=utf-8"; q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); } else if (method != "GET") q.ContentLength = 0; mayGo = writes; using (WebResponse r = q.GetResponse()) return Read(r);
            }
            catch (WebException e)
            {
                HttpWebResponse r = e.Response as HttpWebResponse; if (r == null) throw new PhoneError(0, Lang.T("Sem conexão com o ") + P.Name + Lang.T(". Continuo tentando."), 0, false) { Doubt = mayGo && e.Status != WebExceptionStatus.ConnectFailure && e.Status != WebExceptionStatus.NameResolutionFailure && e.Status != WebExceptionStatus.ProxyNameResolutionFailure && e.Status != WebExceptionStatus.TrustFailure && e.Status != WebExceptionStatus.SecureChannelFailure }; using (r) { object d = Read(r); int c = (int)r.StatusCode; double wait = 0; object w = Ai.Get(d, "retry_after") ?? Ai.Get(Ai.Get(d, "parameters"), "retry_after") ?? Ai.Get(d, "retry-after"); double late; if (w == null && double.TryParse(r.Headers["Retry-After"], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out late)) w = late; if (w != null) wait = Convert.ToDouble(w, System.Globalization.CultureInfo.InvariantCulture) + .5; PhoneError no = Refused(c, Ai.Get(d, "description") as string ?? Ai.Get(d, "message") as string ?? "", wait); no.Doubt = mayGo && (c == 502 || c == 504); /* who was in the middle lost the answer */ throw no; }
            }
            catch (IOException) { throw new PhoneError(0, Lang.T("A conexão com o ") + P.Name + Lang.T(" caiu. Continuo tentando."), 0, false) { Doubt = mayGo }; }
            finally { if (long_) live = null; }
        }
        protected virtual PhoneError Refused(int code, string why, double wait) { return new PhoneError(code, "O " + P.Name + Lang.T(" respondeu com o erro ") + code + ".", wait, code >= 400 && code < 500 && code != 429 && code != 408); }
        static object Read(WebResponse r) { using (StreamReader t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { string s = t.ReadToEnd(); try { return s == "" ? null : Ai.Js().DeserializeObject(s); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } } }
        protected static DateTime Since(double ms) { return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(ms).ToLocalTime(); }
        /// Where there are no buttons, the question says how to answer it.
        protected static string Asked(Slip s) { return s.Text + (s.Choices != null && s.Choices[0][1].StartsWith("tela|") ? Lang.T("\nResponda sim ou não.") : ""); }
        /// The address the user typed, cleaned; a key never goes in the open to the internet.
        protected void Server() { string h = (P.Home ?? "").Trim().TrimEnd('/'); if (h != "" && !h.Contains("://")) h = "https://" + h; Uri u; if (!Thinker.Allowed(h) || !Uri.TryCreate(h, UriKind.Absolute, out u) || u.UserInfo != "" || u.Query != "") throw new PhoneError(0, Lang.T("Esse endereço não serve. Ele começa com https://."), 0, true); P.Home = h; }
        /* n: the number that the service gave to the message */ protected void File_(string name, string kind, object size, string url, string auth, string text, DateTime at, string n) { File_(name, kind, Convert.ToInt64(size ?? 0), delegate { return Bring(url, auth); }, text, at, n); }
        protected void File_(string name, string kind, long size, Func<byte[]> get, string text, DateTime at, string n) { if (size > 20 << 20) { Say(new Slip { Text = Lang.T("Esse arquivo é grande demais para vir por aqui.") }); return; } if ((kind ?? "").StartsWith("audio/")) M.Heard(this, get, kind.Split(';')[0], at, n); else M.Sent(this, name ?? Lang.T("arquivo"), get, text, at, null, n); }
        /// No redirects: the key would go along to wherever the answer pointed.
        protected static byte[] Bring(string url, string auth) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; try { HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.AllowAutoRedirect = auth == null; q.Timeout = q.ReadWriteTimeout = 30000; if (auth != null) q.Headers["Authorization"] = auth; using (WebResponse r = q.GetResponse()) using (Stream s = r.GetResponseStream()) using (MemoryStream b = new MemoryStream()) { byte[] c = new byte[65536]; int n; while ((n = s.Read(c, 0, c.Length)) > 0) { b.Write(c, 0, n); if (b.Length > 20 << 20) throw new PhoneError(0, Lang.T("Esse arquivo é grande demais para vir por aqui."), 0, false); } return b.ToArray(); } } catch (WebException) { throw new PhoneError(0, Lang.T("Não consegui baixar o arquivo."), 0, false); } catch (IOException) { throw new PhoneError(0, Lang.T("Não consegui baixar o arquivo."), 0, false); } }
        /// Who the key belongs to. Fills in the name; throws when it is not good.
        public abstract void Check();
        public virtual void Dispose() { Close_(); Off.Set(); HttpWebRequest q = live; if (q != null) q.Abort(); }
    }

    sealed class Telegram_ : Courier
    {
        internal static string Home = "https://api.telegram.org"; public Telegram_(Phone p, Mail m) : base(p, m) { }
        /// Up to where the messages of this bot were taken. It outlives the courier: when the settings change another one takes its place at once, and goes on from here. The old one must not ask the service again on its way out, because two asking at the same time get an error and a minute of silence.
        static readonly Dictionary<string, long> places = new Dictionary<string, long>(); long Next { get { long n; lock (places) return places.TryGetValue(P.Token, out n) ? n : 0; } set { lock (places) places[P.Token] = value; } }
        object Do(string what, object body, int ms, bool long_) { return Ai.Get(Rest("POST", Home + "/bot" + P.Token + "/" + what, null, body ?? Ai.Map(), ms, long_), "result"); }
        protected override PhoneError Refused(int c, string why, double wait) { return c == 401 || c == 404 ? new PhoneError(c, Lang.T("O Telegram não reconheceu essa chave. Copie de novo no BotFather."), 0, true) : c == 403 ? new PhoneError(c, Lang.T("Você bloqueou o bot no Telegram. Desbloqueie e tente de novo."), 0, true) : c == 409 ? new PhoneError(c, Lang.T("Outro programa já usa esse bot. Crie um só para o Box Box."), 60, false) : base.Refused(c, why, wait); }
        public override void Check() { if (!Regex.IsMatch(P.Token ?? "", @"^\d{5,20}:[A-Za-z0-9_-]{20,}$")) throw new PhoneError(0, Lang.T("Essa não parece a chave do bot. Ela tem números, dois pontos e letras."), 0, true); object me = Do("getMe", null, 15000, false); P.Bot = Ai.Get(me, "username") as string; P.BotId = Convert.ToString(Ai.Get(me, "id")); }
        protected override void Run()
        {
            Do("deleteWebhook", null, 20000, false); while (!Over)
            {
                object r = Do("getUpdates", Ai.Map("offset", Next, "timeout", 50, "allowed_updates", new object[] { "message", "callback_query" }), 70000, true); M.Note(P, null); foreach (object u in Ai.List(r)) { if (Over) return; long id = Convert.ToInt64(Ai.Get(u, "update_id")); if (id < Next) continue; Next = id + 1; Take(u, P.BotId + "-" + id); }
            }
        }
        void Take(object u, string n)
        {
            object q = Ai.Get(u, "callback_query"), m = q != null ? Ai.Get(q, "message") : Ai.Get(u, "message"), who = Ai.Get(q ?? m, "from"), chat = Ai.Get(m, "chat"); string from = Convert.ToString(Ai.Get(who, "id")), to = Convert.ToString(Ai.Get(chat, "id")); if (Ai.Get(chat, "type") as string != "private" || from == "") return; string text = q != null ? Ai.Get(q, "data") as string : Ai.Get(m, "text") as string ?? Ai.Get(m, "caption") as string; bool passed = q == null && (Ai.Get(m, "forward_origin") ?? Ai.Get(m, "forward_from") ?? Ai.Get(m, "forward_date")) != null; // written by somebody else
            if (!P.Paired) { if (q == null) Pair(text, to, from, Ai.Get(who, "first_name") as string); return; } if (from != P.User || to != P.To) return;
            if (q != null) { try { Do("answerCallbackQuery", Ai.Map("callback_query_id", Ai.Get(q, "id")), 10000, false); Do("editMessageReplyMarkup", Ai.Map("chat_id", to, "message_id", Ai.Get(m, "message_id")), 10000, false); } catch (PhoneError) { } M.Got(this, text, DateTime.Now, true, null, n); return; }
            DateTime at = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Convert.ToDouble(Ai.Get(m, "date") ?? 0)).ToLocalTime(); object voice = Ai.Get(m, "voice") ?? Ai.Get(m, "audio"), paper = Ai.Get(m, "document"); object[] shots = Ai.List(Ai.Get(m, "photo")); if (paper == null && shots.Length > 0) paper = shots[shots.Length - 1]; if (paper != null) { M.Sent(this, Ai.Get(paper, "file_name") as string ?? Lang.T("Foto.jpg"), delegate { return File_(Ai.Get(paper, "file_id") as string, 20 << 20); }, passed ? null : text, at, null, n); return; } if (passed) { Say(new Slip { Text = Passed }); return; } if (voice != null) { M.Heard(this, delegate { return File_(Ai.Get(voice, "file_id") as string, 6000000); }, Ai.Get(voice, "mime_type") as string ?? "audio/ogg", at, n); return; } if (string.IsNullOrEmpty(text)) { Say(new Slip { Text = Lang.T("Por aqui eu entendo texto") + (M.Hears ? Lang.T(" e voz") : "") + "." }); return; } M.Got(this, text, at, false, null, n);
        }
        byte[] File_(string id, int most) { object f = Do("getFile", Ai.Map("file_id", id), 15000, false); if (Convert.ToInt64(Ai.Get(f, "file_size") ?? 0) > most) throw new PhoneError(0, Lang.T("Esse arquivo é grande demais para vir pelo Telegram."), 0, false); HttpWebRequest q = (HttpWebRequest)WebRequest.Create(Home + "/file/bot" + P.Token + "/" + Ai.Get(f, "file_path")); q.Timeout = q.ReadWriteTimeout = 30000; try { using (WebResponse r = q.GetResponse()) using (Stream s = r.GetResponseStream()) using (MemoryStream b = new MemoryStream()) { byte[] c = new byte[65536]; int n; while ((n = s.Read(c, 0, c.Length)) > 0 && b.Length <= most) b.Write(c, 0, n); return b.ToArray(); } } catch (WebException) { throw new PhoneError(0, Lang.T("Não consegui baixar o arquivo."), 0, false); } }
        public override void Typing() { try { Do("sendChatAction", Ai.Map("chat_id", P.To, "action", "typing"), 8000, false); } catch (PhoneError) { } }
        protected override void Post(Slip s)
        {
            List<string> l = Cut(s.Text, 4000); for (int i = 0; i < l.Count; i++) { Dictionary<string, object> b = Ai.Map("chat_id", P.To, "text", l[i], "disable_notification", s.Quiet, "link_preview_options", Ai.Map("is_disabled", true)); if (s.Choices != null && i == l.Count - 1) b["reply_markup"] = Ai.Map("inline_keyboard", new object[] { Array.ConvertAll<string[], object>(s.Choices, delegate(string[] c) { return Ai.Map("text", c[0], "callback_data", c[1]); }) }); s.Part(delegate { Do("sendMessage", b, 20000, false); }); }
            foreach (string f in s.Ready(45 << 20)) { Bundle p = new Bundle { Field = "document", File = f }; p.Fields["chat_id"] = P.To; s.Part(delegate { Do("sendDocument", p, 90000, false); }); }
        }
    }

    sealed class Discord_ : Courier
    {
        internal static string Home = "https://discord.com/api/v10", Gate; string last; ClientWebSocket line; public Discord_(Phone p, Mail m) : base(p, m) { }
        object Do(string method, string what, object body, int ms) { return Rest(method, Home + what, what.StartsWith("/interactions/") ? null : "Bot " + P.Token, body, ms, false); }
        protected override PhoneError Refused(int c, string why, double wait) { return c == 401 ? new PhoneError(c, Lang.T("O Discord não reconheceu essa chave. Gere outra em Bot, Reset Token."), 0, true) : c == 403 ? new PhoneError(c, Lang.T("O Discord não deixa o bot escrever para você. Deixe o bot em um servidor seu e aceite mensagens dele."), 0, true) : base.Refused(c, why, wait); }
        public override void Check() { if (!Regex.IsMatch(P.Token ?? "", @"^[A-Za-z0-9_-]{18,}\.[A-Za-z0-9_-]{4,}\.[A-Za-z0-9_-]{20,}$")) throw new PhoneError(0, Lang.T("Essa não parece a chave do bot. Ela tem três partes separadas por ponto."), 0, true); P.Bot = Ai.Get(Do("GET", "/users/@me", null, 15000), "username") as string; P.BotId = Ai.Get(Do("GET", "/applications/@me", null, 15000), "id") as string; }
        protected override void Run()
        {
            string at = Gate ?? Ai.Get(Do("GET", "/gateway/bot", null, 15000), "url") as string; long seq = -1; bool answered = true, hello = false; object turn = new object(); using (ClientWebSocket w = line = new ClientWebSocket()) using (CancellationTokenSource stop = new CancellationTokenSource())
            {
                w.Options.KeepAliveInterval = TimeSpan.FromSeconds(60); Action<object> send = delegate(object o) { byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(o)); lock (turn) w.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, stop.Token).Wait(); }; Timer beat = null; RegisteredWaitHandle over = ThreadPool.RegisterWaitForSingleObject(Off, delegate { try { stop.Cancel(); } catch (ObjectDisposedException) { } }, null, -1, true); Cut_ = delegate { try { stop.Cancel(); } catch (ObjectDisposedException) { } catch (AggregateException) { } }; try
                {
                    if (!w.ConnectAsync(new Uri(at + (at.EndsWith("/") ? "" : "/") + "?v=10&encoding=json"), stop.Token).Wait(20000)) throw new PhoneError(0, Lang.T("O Discord não respondeu. Continuo tentando."), 0, false); byte[] buffer = new byte[16384]; MemoryStream got = new MemoryStream(); while (!Over)
                    {
                        WebSocketReceiveResult r = w.ReceiveAsync(new ArraySegment<byte>(buffer), stop.Token).Result; if (r.MessageType == WebSocketMessageType.Close) { int c = (int)(w.CloseStatus ?? 0); if (c == 4004) throw Refused(401, "", 0); if (c >= 4010 && c <= 4014) throw new PhoneError(c, Lang.T("O Discord recusou a conexão do bot (") + c + ").", 0, true); return; } got.Write(buffer, 0, r.Count); if (got.Length > 8000000) return; if (!r.EndOfMessage) continue;
                        object m = Ai.Js().DeserializeObject(Encoding.UTF8.GetString(got.ToArray())); got.SetLength(0); object s = Ai.Get(m, "s"), d = Ai.Get(m, "d"); if (s != null) Interlocked.Exchange(ref seq, Convert.ToInt64(s)); switch (Convert.ToInt32(Ai.Get(m, "op")))
                        {
                            case 10: if (hello) break; hello = true; int every = Convert.ToInt32(Ai.Get(d, "heartbeat_interval")); beat = new Timer(delegate { try { if (!answered) { stop.Cancel(); return; } answered = false; long n = Interlocked.Read(ref seq); send(Ai.Map("op", 1, "d", n < 0 ? null : (object)n)); } catch (Exception) { } }, null, every / 3, every); send(Ai.Map("op", 2, "d", Ai.Map("token", P.Token, "intents", 4096, "properties", Ai.Map("os", "windows", "browser", "box-box", "device", "box-box")))); break;
                            case 11: answered = true; break; case 1: { long n = Interlocked.Read(ref seq); send(Ai.Map("op", 1, "d", n < 0 ? null : (object)n)); break; } case 7: return; case 9: throw new PhoneError(9, Lang.T("O Discord pediu para entrar de novo."), 5, false);
                            case 0: { string t = Ai.Get(m, "t") as string; if (t == "READY") { M.Note(P, null); if (P.Paired && last != null) foreach (object x in Reverse(Ai.List(Do("GET", "/channels/" + P.To + "/messages?limit=20&after=" + last, null, 15000)))) Take(x); } else if (t == "MESSAGE_CREATE") Take(d); else if (t == "INTERACTION_CREATE") Press(d); break; }
                        }
                    }
                }
                catch (AggregateException) { if (!Over) throw new PhoneError(0, Lang.T("A conexão com o Discord caiu. Continuo tentando."), 0, false); } catch (InvalidOperationException) { if (!Over) throw new PhoneError(0, Lang.T("A conexão com o Discord caiu. Continuo tentando."), 0, false); } catch (ArgumentException) { }
                finally { Cut_ = null; over.Unregister(null); if (beat != null) beat.Dispose(); w.Abort(); }
            }
        }
        static object[] Reverse(object[] l) { Array.Reverse(l); return l; }
        void Take(object m)
        {
            object who = Ai.Get(m, "author"); string from = Ai.Get(who, "id") as string, to = Ai.Get(m, "channel_id") as string, text = Ai.Get(m, "content") as string; if (from == null || Ai.Yes(who, "bot") || Ai.Get(m, "guild_id") != null) return; if (!P.Paired) { Pair(text, to, from, Ai.Get(who, "global_name") as string ?? Ai.Get(who, "username") as string); return; } if (from != P.User || to != P.To) return; last = Ai.Get(m, "id") as string; DateTime at; if (!DateTime.TryParse(Ai.Get(m, "timestamp") as string, out at)) at = DateTime.Now;
            if (Ai.List(Ai.Get(m, "message_snapshots")).Length > 0) { Say(new Slip { Text = Passed }); return; }
            foreach (object f in Ai.List(Ai.Get(m, "attachments"))) { string kind = Ai.Get(f, "content_type") as string ?? "", url = Ai.Get(f, "url") as string; if (url == null || !Regex.IsMatch(url, @"^https://cdn\.discordapp\.com/") || Convert.ToInt64(Ai.Get(f, "size") ?? 0) > 20 << 20) continue; Func<byte[]> get = delegate { using (WebClient c = new WebClient()) try { return c.DownloadData(url); } catch (WebException) { throw new PhoneError(0, Lang.T("Não consegui baixar o arquivo."), 0, false); } }; if (kind.StartsWith("audio/")) M.Heard(this, get, kind.Split(';')[0], at, last); else M.Sent(this, Ai.Get(f, "filename") as string ?? Lang.T("arquivo"), get, text, at, null, last); return; }
            if (string.IsNullOrEmpty(text)) Say(new Slip { Text = Lang.T("Por aqui eu entendo texto") + (M.Hears ? Lang.T(" e voz") : "") + "." }); else M.Got(this, text, at, false, null, last);
        }
        void Press(object d) { string from = Ai.Get(Ai.Get(d, "user"), "id") as string; if (!P.Paired || from != P.User || Convert.ToInt32(Ai.Get(d, "type")) != 3) return; string what = Ai.Get(Ai.Get(d, "data"), "custom_id") as string; try { Do("POST", "/interactions/" + Ai.Get(d, "id") + "/" + Ai.Get(d, "token") + "/callback", Ai.Map("type", 7, "data", Ai.Map("components", new object[0])), 2800); } catch (PhoneError) { } M.Got(this, what, DateTime.Now, true, null, Ai.Get(d, "id") as string); }
        public override void Typing() { try { Do("POST", "/channels/" + P.To + "/typing", null, 8000); } catch (PhoneError) { } }
        protected override void Post(Slip s)
        {
            List<string> l = Cut(s.Text, 1900); for (int i = 0; i < l.Count; i++) { Dictionary<string, object> b = Ai.Map("content", l[i], "flags", 4 | (s.Quiet ? 4096 : 0), "allowed_mentions", Ai.Map("parse", new object[0])); if (s.Choices != null && i == l.Count - 1) { int n = 0; b["components"] = new object[] { Ai.Map("type", 1, "components", Array.ConvertAll<string[], object>(s.Choices, delegate(string[] c) { return Ai.Map("type", 2, "style", n++ == 0 ? 1 : 2, "label", c[0], "custom_id", c[1]); })) }; } s.Part(delegate { b["nonce"] = s.Key; b["enforce_nonce"] = true; Do("POST", "/channels/" + P.To + "/messages", b, 20000); }, Same); }
            foreach (string f in s.Ready(9 << 20)) { Bundle p = new Bundle { Field = "files[0]", File = f }; s.Part(delegate { p.Fields["payload_json"] = Ai.Js().Serialize(Ai.Map("nonce", s.Key, "enforce_nonce", true)); Do("POST", "/channels/" + P.To + "/messages", p, 90000); }, Same); }
        }
        const double Same = 60; /* Discord gives back the message it already has when the same number comes "in the past few minutes"; one is well inside */
    }

    /// Only takes notices. No account: who knows the address can read them, so the address is a long secret.
    sealed class Ntfy_ : Courier
    {
        internal static string Home = "https://ntfy.sh"; public Ntfy_(Phone p, Mail m) : base(p, m) { } protected override bool Listens { get { return false; } } protected override void Run() { } public override void Check() { }
        protected override void Post(Slip s) { string t = s.Text; if (t.Length > 1200) t = t.Substring(0, 1200) + "…"; s.Part(delegate { Rest("POST", Home, null, Ai.Map("topic", P.To, "title", "Box Box", "message", t, "priority", s.Quiet ? 2 : 3), 20000, false); }); }
    }

    /// Everything that comes and goes by phone, in the program near the clock.
    sealed class Mail : IDisposable
    {
        readonly Func<Around> near; readonly Func<bool> away, locked; readonly Dictionary<string, Courier> on = new Dictionary<string, Courier>(); readonly Queue<Action> work = new Queue<Action>(); DateTime seen = DateTime.MinValue.AddTicks(1); bool busy; long old;
        internal Desk Desk; Board panel; internal string NetState { get { lock (on) return panel == null || panel.Cable == null ? null : panel.Cable.State; } } internal int PanelPort { get { lock (on) return panel == null ? 0 : panel.Port; } } internal bool Working { get { lock (work) return busy; } } internal bool Shut { get { return locked(); } }
        readonly Func<object, byte[], KeyValuePair<int, string>> hook; internal Func<string, bool> Act = Reach.Ask; internal Func<bool> Busy = delegate { return Reach.Busy; };
        public Mail(Func<Around> near, Func<bool> away, Func<bool> locked) { this.near = near; this.away = away; this.locked = locked; Cable.Hook = hook = Letter; notice = delegate(string s) { near().Edit(delegate(Diary d) { d.Show = s; d.ShowTime = Store.Stamp(DateTime.Now); d.Dirty = true; }); Push(s, delegate { return near().Read().Setup.Asleep(DateTime.Now); }, null, "sessions"); }; } readonly Action<string> notice;
        /// What a service delivered at the relay. Whoever it is for checks by itself who sent it.
        KeyValuePair<int, string> Letter(object top, byte[] body) { Courier c; lock (on) on.TryGetValue(Ai.Get(top, "to") as string ?? "", out c); Teams_ t = c as Teams_; return t == null || Ai.Get(top, "method") as string != "POST" ? new KeyValuePair<int, string>(404, "") : t.Arrived(Ai.Get(Ai.Get(top, "head"), "authorization") as string, body); }
        /// Opens and closes what the settings ask for. Costs one look at a date when nothing changed.
        public void Look()
        {
            Crew.Notice = notice; Crew.Look(); Porter.Look(near); bool same = Phones.Box.Stamp == seen; Phones all; if (Phones.Box.Read(out all) && all != null) { List<string> who = new List<string>(); foreach (Phone p in all.All) if (p.Paired) who.Add(Courier.Who(p)); Doubts.Sweep(who, DateTime.Now, !same); Lineup.Sweep(who, DateTime.Now, !same); } if (same) { Resume_(); return; } lock (on) /* reading inside it: an older reading must not undo a newer one */
            {
                DateTime t = Phones.Box.Stamp; Phones x; if (t == seen || !Phones.Box.Read(out x)) return; bool first = seen == DateTime.MinValue.AddTicks(1); seen = t; if (first) { Phone w = x.Get("whatsapp"); string key = w == null ? null : w.Token; ThreadPool.QueueUserWorkItem(delegate { Bridge.Sweep(key); }); }
                foreach (string id in new List<string>(on.Keys)) { Phone p = x.Get(id); if (p == null || p.Mark != on[id].Mark || !p.On) { on[id].Dispose(); on.Remove(id); } } foreach (Phone p in x.All) if (p.On && !on.ContainsKey(p.Id) && (p.Paired || p.Waits(DateTime.Now))) { Courier c = Courier.For(p, this); on[p.Id] = c; c.Start(); }
                foreach (Phone p in x.All) if (p.Ring != null) { string id = p.Id; Courier c; Phones.Set(id, delegate(Phone y) { y.Ring = null; }); if (on.TryGetValue(id, out c)) c.Say(new Slip { Text = Test }); }
                if (panel != null && !x.Door.On) { panel.Dispose(); panel = null; } if (panel == null && x.Door.On && Desk != null) { Board b = new Board(this, Desk, near); if (!b.Open(x.Door.Port)) b.Dispose(); else { panel = b; if (b.Port != x.Door.Port) Phones.Box.Edit(delegate(Phones y) { y.Door.Port = b.Port; }); } } if (panel != null) panel.Look(x.Door);
            }
            Resume_();
        }
        void Resume_() { List<Courier> l; lock (on) l = new List<Courier>(on.Values); foreach (Courier c in l) if (c.Phone.Paired) c.Resume(); }
        /// The computer woke up (slept) or the screen came back.
        internal void Back(bool slept) { lock (on) { if (slept) { if (risen != null && risen.ElapsedMilliseconds < 15000) slept = false; else risen = System.Diagnostics.Stopwatch.StartNew(); } /* Windows says it twice when somebody is at the computer: the line just opened is not dropped, nor what is going through it */ foreach (Courier c in on.Values) { Courier x = c; ThreadPool.QueueUserWorkItem(delegate { x.Back(slept); }); } if (panel != null && panel.Cable != null) panel.Cable.Back(slept); } }
        System.Diagnostics.Stopwatch risen;
        internal bool Hears { get { return Phones.Box.Now.Hear && Ai.Google; } }
        internal void Note(Phone p, string trouble) { Phone now = Phones.Box.Now.Get(p.Id); if (now != null && now.Trouble != trouble && now.Token == p.Token) Phones.Set(p.Id, delegate(Phone x) { x.Trouble = trouble; }); }
        internal void Paired(Phone p, string to, string user, string who) { Phones.Set(p.Id, delegate(Phone x) { if (x.Code != p.Code) return; x.To = to; x.User = user; x.Who = who; x.Code = x.CodeTime = x.Trouble = x.Show = x.Step = null; }); Look(); Courier c; lock (on) on.TryGetValue(p.Id, out c); if (c != null) c.Say(new Slip { Text = c.Welcome(who) }); }
        /// A notice of the computer, sent only when the settings say that the user wants it there now.
        public void Push(string text, Func<bool> asleep, List<string> files = null, string page = "talk") { Look(); lock (on) { if (on.Count == 0 && panel == null) return; string how = Phones.Box.Now.Push; if (how == "never" || how != "always" && !away()) return; if (panel != null) Bells.Ring(text, page); if (on.Count == 0) return; bool quiet = asleep(); foreach (Courier c in on.Values) if (c.Phone.Paired) c.Say(new Slip { Text = text, Quiet = quiet, Files = files }); } }

        internal static readonly string Test = Lang.T("Teste do Box Box. Se você está lendo isto, está tudo certo.");
        // ---- what the user sends
        void Later(Action a) { lock (work) { work.Enqueue(a); if (busy) return; busy = true; } ThreadPool.QueueUserWorkItem(delegate { while (true) { Action x; lock (work) { if (work.Count == 0) { busy = false; return; } x = work.Dequeue(); } try { x(); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }); }
        /// The number that the service gave to a message. false: it was here before, so it is not done again. One that was in the middle when the program ended is told once, and only the person can ask for it again.
        bool First(Courier c, string n, string text)
        {
            if (n == null) return true; string id = c.Phone.Id + "/" + n, was = Once.Box.Enter(id, "", DateTime.Now); if (was == "doubt") { Once.Box.Leave(id, 0, null); text = Regex.Replace((text ?? "").Trim(), @"^(?:tela|uso|imagem)\|([^|]*)\|.*$", "$1"); /* a button says only what it was */ c.Say(new Slip { Text = Lang.T("O programa fechou no meio deste pedido: “") + (text.Length > 200 ? text.Substring(0, 200) + "…" : text) + Lang.T("”. Não sei se foi feito, e não repito sozinho. Confira no computador e, se ainda quiser, mande de novo.") }); } return was == null;
        }
        static void Ended(Courier c, string n, bool ok) { if (n == null) return; if (ok) Once.Box.Leave(c.Phone.Id + "/" + n, 200, null); else Once.Box.Broke(c.Phone.Id + "/" + n); }
        internal readonly Gist Gist = new Gist();
        /// What the agent told since the last look.
        internal Gist Watch() { Reach r = Reach.One; int s = r.State, n = r.Marks; Gist.Take(n, r.Ring, s == Reach.Running || s == Reach.Asking, Busy()); return Gist; }
        bool Stale(Courier c, DateTime at, string text) { if ((DateTime.Now - at).TotalMinutes < 10) return false; if (Interlocked.Exchange(ref old, 1) == 0) c.Say(new Slip { Text = Lang.T("Recebi isto enquanto o computador estava desligado, então não fiz: “") + (text.Length > 200 ? text.Substring(0, 200) + "…" : text) + Lang.T("”. Se ainda quiser, mande de novo.") }); return true; }
        internal void Heard(Courier c, Func<byte[]> sound, string kind, DateTime at, string n = null)
        {
            if (!First(c, n, Lang.T("mensagem de voz"))) return; if (Stale(c, at, Lang.T("mensagem de voz"))) { Ended(c, n, true); return; } if (!Hears) { Ended(c, n, true); c.Say(new Slip { Text = Phones.Box.Now.Hear ? Lang.T("Para entender voz por aqui, falta a chave do Google Gemini em Ajustes, Voz e IA.") : Lang.T("Ainda não posso ouvir por aqui. Ligue “Entender mensagens de voz” em Ajustes, Conexões, ou escreva.") }); return; }
            Later(delegate { string text; bool on = false; c.Typing(); try { try { text = Ai.Hear(sound(), kind); } catch (PhoneError e) { c.Say(new Slip { Text = e.Message }); return; } catch (AiError e) { c.Say(new Slip { Text = e.Say }); return; } if (string.IsNullOrEmpty(text)) { c.Say(new Slip { Text = Lang.T("Não entendi o áudio.") }); return; } c.Say(new Slip { Text = Lang.T("Ouvi: “") + text + "”", Quiet = true }); on = Got_(c, text, DateTime.Now, false, null, n); } finally { if (!on) Ended(c, n, true); } });
        }
        /// A file sent from the phone. It stays here only while the answer is being made.
        internal void Sent(Courier c, string name, Func<byte[]> get, string text, DateTime at, string topic = null, string n = null)
        {
            name = name ?? ""; name = name.Substring(name.LastIndexOfAny(new char[] { '/', '\\' }) + 1); name = Regex.Replace(Path.GetFileName(Regex.Replace(name, @"[\x00-\x1f<>:""/\\|?*]", "_")), @"^\.+", ""); if (name.Length > 80) name = name.Substring(name.Length - 80); if (!First(c, n, name)) return; if (Stale(c, at, name)) { Ended(c, n, true); return; } if (!Papers.Takes(name) && (!Hand.Keeps(text) || Hand.Runs(name))) { Ended(c, n, true); c.Say(new Slip { Text = Lang.T("Ainda não leio ") + name + ". " + Papers.No }); return; } if (Busy()) { Ended(c, n, true); c.Say(new Slip { Text = Lang.T("Estou no meio de uma tarefa na tela. Mande o arquivo de novo quando eu terminar.") }); return; }
            Later(delegate { string dir = Path.Combine(Papers.Temp, Guid.NewGuid().ToString("N")), file = Path.Combine(dir, name); bool ok = false; try { c.Typing(); byte[] b; try { b = get(); } catch (PhoneError e) { ok = true; c.Say(new Slip { Text = e.Message }); return; } Directory.CreateDirectory(dir); File.WriteAllBytes(file, b); text = (text ?? "").Trim(); Answer(c, text == "" ? Papers.Picture(name) ? Lang.T("Veja esta imagem") : Lang.T("Veja este arquivo") : text, new List<string> { file }, topic); ok = true; } finally { Ended(c, n, ok); try { if (File.Exists(file)) File.Delete(file); if (Directory.Exists(dir)) Directory.Delete(dir); } catch (IOException) { } } });
        }
        internal void Got(Courier c, string text, DateTime at, bool button, string topic = null, string n = null) { if (string.IsNullOrWhiteSpace(text) || !First(c, n, text)) return; if (!button && c.Resend(text)) { Ended(c, n, true); return; } if (!Got_(c, text, at, button, topic, n)) Ended(c, n, true); }
        /// true when it is still to be answered, in its turn.
        bool Got_(Courier c, string text, DateTime at, bool button, string topic, string n)
        {
            text = (text ?? "").Trim(); if (text == "") return false; if (text.Length > 4000) text = text.Substring(0, 4000); if (text[0] == '/') { text = text.Substring(1).Replace('_', ' '); if (text == "start" || text == "help") text = "ajuda"; } if (!button && Stale(c, at, text)) return false; if (!button) Interlocked.Exchange(ref old, 0); string[] b = text.Split('|');
            if (Busy()) { Reach r = Reach.One; if (Reach.Enough(text)) { Reach.Stop(); return false; } if (r.State == Reach.Asking) { bool yes = Regex.IsMatch(Talk.Plain(text), "^(?:sim|pode|pode sim|faz|pode fazer|ok)$"); if (button && (b[0] != "tela" || b.Length < 3 || b[2] != Print(r.Say))) { c.Say(new Slip { Text = b[0] == "tela" ? Lang.T("Essa pergunta já passou.") : Lang.T("Estou no meio de uma tarefa na tela. Mande “para” se quiser que eu pare.") }); return false; } if (button) yes = b[1] == "sim"; else if (r.Sure && !yes && !Regex.IsMatch(Talk.Plain(text), "^(?:nao|nao pode|nao faz|cancela)$")) { c.Say(new Slip { Text = Lang.T("Responda sim ou não.") }); return false; } r.Tell(yes, button ? "" : text); return false; } if (button && b[0] == "tela") c.Say(new Slip { Text = Lang.T("Essa pergunta já passou.") }); else { string now = Watch().Brief; c.Say(new Slip { Text = Lang.T("Estou no meio de uma tarefa na tela. Mande “para” se quiser que eu pare.") + (now == "" ? "" : "\n" + now) }); } return false; }
            string pressed = null; if (button && b[0] == "imagem" && b.Length == 3 && (b[1] == "pode criar" || b[1] == "nao cria")) text = b[1]; else if (button) { if (b[0] != "uso" || b.Length < 3) { c.Say(new Slip { Text = Lang.T("Essa pergunta já passou.") }); return false; } Wish w = near().Read().Wish; if (w == null || w.Time != b[2]) { c.Say(new Slip { Text = Lang.T("Esse pedido já foi respondido ou passou da hora.") }); return false; } text = b[1]; pressed = b[2]; } Later(delegate { bool ok = false; try { Answer(c, text, null, topic, pressed); ok = true; } finally { Ended(c, n, ok); } }); return true;
        }
        /// The same question always has the same number, so that a late button does not answer the next one.
        internal static string Print(string s) { uint h = 2166136261; foreach (char x in s ?? "") h = unchecked((h ^ x) * 16777619); return h.ToString("x8"); }
        /// What was asked from a phone while this computer was off. Anything that touches the computer is only told, never done, because the moment has passed.
        internal void Late(string text, string said, DateTime at, bool send, List<Alarm> marks)
        {
            Later(delegate
            {
                Around a = near(); if (!send) { a.Edit(delegate(Diary d) { d.Heard(true, text, at); if (said != "") d.Heard(false, said, at); foreach (Alarm m in marks) d.Ring("reminder", m.Text, Store.Time(m.At)).Made = Store.Stamp(at); }); return; }
                Around b = a.Apart(); b.Now = at; b.Apply = null; b.Command = null; Reply r = null; Line asked = null; a.Edit(delegate(Diary d) { r = Brain.Answer(text, d, b); d.Heard(true, text, at); asked = d.Sentence(null); }); if (r == null) return; string say = r.Text; bool acts = r.Act != null || r.Page != null || r.Change != null || r.Command > 0;
                if (acts) say = Lang.T("Você pediu isto com o computador desligado: “") + (text.Length > 160 ? text.Substring(0, 160) + "…" : text) + Lang.T("”. Como mexe nele e o tempo passou, não fiz sozinho. Se ainda quiser, mande de novo."); else if (r.Later != null) try { say = r.Later(); } catch (Exception) { say = Lang.T("O computador voltou, mas não consegui a resposta de “") + (text.Length > 80 ? text.Substring(0, 80) + "…" : text) + Lang.T("”. Peça de novo."); }
                a.Edit(delegate(Diary d) { d.Under(asked, say, DateTime.Now, null); }); Bells.Ring(say);
            });
        }
        void Answer(Courier c, string text, List<string> with, string topic = null, string pressed = null)
        {
            Wish ask = near().Read().Wish; if (!Phones.Box.Now.Act && (Term.Typed(text) != null || Plugs.Once(ask) && Regex.IsMatch(Talk.Plain(text), "^(?:sim|pode|faz|faca|confirmo)"))) { c.Say(new Slip { Text = Lang.T("Rodar comandos a pedido do celular está desligado. É a mesma chave de mexer na tela, em Ajustes, Conexões.") }); return; }
            Around a = near(); a.Now = DateTime.Now; a.Away = true; a.Pressed = pressed; if (!Phones.Box.Now.Act) a.Far = Lang.T("Rodar comandos a pedido do celular está desligado. É a mesma chave de mexer na tela, em Ajustes, Conexões."); if (with != null) a.Files = with; Reply r = null; Line asked = null; string say; bool typing = true; Timer t = new Timer(delegate { if (typing) c.Typing(); }, null, 0, 4500); try
            {
                a.Edit(delegate(Diary d) { string into = topic == Topic.New || topic == Topic.Home || topic == Topic.Day || topic != null && Topic.Get(d, topic) != null ? topic : null; if (into != null) d.Into = into; r = Brain.Answer(text, d, a); if (into != null) d.Into = into; d.Heard(true, Talk.Upper(text), a.Now, with); asked = d.Sentence(null); }); if (r == null) { c.Say(new Slip { Text = Lang.T("Não consegui abrir o arquivo da conversa. Tente de novo.") }); return; } say = r.Text; if (r.Act == null && r.Change != null && a.Apply != null) a.Apply(r.Change); if (r.Act == null && r.Page == null && r.Command > 0 && a.Command != null) a.Command(r.Command);
                if (r.Page != null) say = Lang.T("Isso abre uma tela no computador, e por aqui eu só respondo em texto. Pergunte o que quer saber dela."); else if (r.Later != null) { try { say = r.Later(); } catch (Exception) { say = Lang.T("Não consegui a resposta agora. Tente de novo."); } }
                string lesson; if (r.Act != null) say = Plays.Known(text, null) != null ? Lang.T("Repetir ações em jogo eu só faço com você no computador, de olho no jogo.") : Guide.Wanted(text) ? Lang.T("Eu mostro onde clicar desenhando na tela do computador. Peça isso lá.") : Lesson.Wanted(text, out lesson) ? Lang.T("Isso eu aprendo vendo você fazer, no computador. Lá, me chame e diga: aprende comigo.") : !Phones.Box.Now.Act ? Lang.T("Isso precisa mexer na tela do computador, e pelo celular isso está desligado. Você liga em Ajustes, Conexões.") : locked() ? Lang.T("O computador está bloqueado, e assim o Windows não me deixa mexer na tela.") : !Act(r.Act) ? Lang.T("O Windows não deixou abrir o agente.") : null; if (say != null) a.Edit(delegate(Diary d) { d.Under(asked, say, DateTime.Now, a.Made); });
            }
            finally { typing = false; t.Dispose(); }
            if (say == null) { c.Say(new Slip { Text = Lang.T("Fazendo. Mande “para” se quiser que eu pare."), Quiet = true }); Follow(c, a, asked); return; } Wish w = a.Read().Wish; bool draw = say.Contains("“pode criar”"); c.Say(new Slip { Text = say, Files = a.Made, Choices = draw ? new string[][] { new string[] { Lang.T("Criar"), "imagem|pode criar|0" }, new string[] { Lang.T("Não"), "imagem|nao cria|0" } } : Plugs.Each(w) && say.Contains("“pode fazer”") ? new string[][] { new string[] { Plugs.Verb(w), "uso|pode fazer|" + w.Time }, new string[] { Lang.T("Não"), "uso|nao pode fazer|" + w.Time } } : w != null && say.Contains("“pode fazer”") ? new string[][] { new string[] { Lang.T("Fazer"), "uso|pode fazer|" + w.Time }, new string[] { Lang.T("Sempre"), "uso|pode fazer sempre|" + w.Time }, new string[] { Lang.T("Não"), "uso|nao pode fazer|" + w.Time } } : null });
        }
        /// While the agent works on the screen: brings its questions here and, at the end, what it says it did.
        void Follow(Courier c, Around a, Line from)
        {
            Gist.Next(); ThreadPool.QueueUserWorkItem(delegate { Reach r = Reach.One; string asked = null; int calm = 0; for (int i = 0; i < 4000 && calm < 5; i++) { Thread.Sleep(500); Watch(); if (Gist.Broke) break; if (!Busy()) { calm++; continue; } calm = 0; if (r.State != Reach.Asking) { asked = null; continue; } string q = r.Say; if (q == asked || string.IsNullOrEmpty(q)) continue; asked = q; string n = Print(q); c.Say(new Slip { Text = q + (r.Sure ? "" : Lang.T("\nResponda por aqui.")), Choices = r.Sure ? new string[][] { new string[] { Lang.T("Fazer"), "tela|sim|" + n }, new string[] { Lang.T("Não"), "tela|nao|" + n } } : null }); } if (Gist.Broke) { c.Say(new Slip { Text = Gist.Unknown }); return; } try { Diary d = a.Read(); string there = Topic.Of(d, from); Line l = d.Talk.FindLast(delegate(Line x) { return !x.Mine && (there == null || (x.Topic ?? Topic.Day) == there); }); if (l != null) c.Say(new Slip { Text = l.Text, Files = l.With ?? new List<string>() }); } catch (IOException) { } });
        }
        public void Dispose() { if (Cable.Hook == hook) Cable.Hook = null; if (Crew.Notice == notice) { Crew.Notice = delegate { }; Crew.Quit(); Porter.Quit(); } lock (on) { foreach (Courier c in on.Values) c.Dispose(); on.Clear(); if (panel != null) panel.Dispose(); panel = null; } }
    }
}
