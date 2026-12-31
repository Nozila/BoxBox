using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// Something that was asked to the site of Steam and did not come. Kind: "in" nobody signed in, "wait" she asked to wait, "lost" no answer arrived, "closed" what was asked is not shown, "no" she refused.
    public sealed class SteamNo : Exception { public readonly string Kind; public SteamNo(string kind, string say) : base(say) { Kind = kind; } }

    /// The person's own session on the site of Steam. The person signs in at the page of Steam, in a window of its own: the password and the codes never pass through here.
    /// What Steam gives back after that is kept in one file that only this Windows account opens, goes only to Steam, and is erased when the person leaves.
    public static class Fare
    {
        public sealed class Bit { public string Name { get; set; } public string Value { get; set; } public string Host { get; set; } }
        public sealed class Kept { public List<Bit> Bits { get; set; } public string Account { get; set; } public string Since { get; set; } /* until when Steam asked to wait, and how many times in a row */ public string Rest { get; set; } public int Rests { get; set; } public bool Over { get; set; } /* she no longer takes the session */ public Kept() { Bits = new List<Bit>(); } }
        public const string Name = "steam-entrada.dat"; internal static readonly Vault<Kept> Box = new Vault<Kept>(Name, "BoxBox.Steam.Entrada");
        internal static string Site = "https://steamcommunity.com/", Door = "https://login.steampowered.com/"; internal static int Gap = 3000, Wait_ = 20000; /* the tests put an imitation in the place of Steam */
        internal static bool Hers(string host) { host = (host ?? "").TrimStart('.').ToLowerInvariant(); return host == "steamcommunity.com" || host == "login.steampowered.com"; }
        public static void Look(string folder) { Box.Look(folder); }
        /// The long number of the account that signed in. null when nobody did, or when the session ended.
        public static string Account { get { Kept k = Box.Now; return k.Over || k.Bits.Count == 0 ? null : k.Account; } }
        public static bool Ended { get { Kept k = Box.Now; return k.Over && k.Bits.Count > 0; } }
        /// Until when Steam asked to be left alone.
        public static DateTime Rest { get { DateTime t = Store.Time(Box.Now.Rest); return t > DateTime.Now.AddHours(25) ? DateTime.MinValue : t; } } /* Steam never asks for more than a day: further than that, the clock of the computer was wrong when it was written */
        /// How far the clock of this computer is from the one of Steam, by her last answer. Zero while nobody knows, or when it is less than two minutes.
        internal static TimeSpan Skew { get { return new TimeSpan(System.Threading.Interlocked.Read(ref skew)); } } static long skew;
        internal static TimeSpan Drift(string date, DateTime utc) { DateTime t; if (!DateTime.TryParseExact(date ?? "", "r", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out t)) return TimeSpan.Zero; TimeSpan d = t - utc; return Math.Abs(d.TotalMinutes) < 2 ? TimeSpan.Zero : d; }
        /// The number of the account is the start of what Steam gives to who signed in.
        internal static string Whose(IEnumerable<Bit> bits) { foreach (Bit b in bits) if (b.Name == "steamLoginSecure" && b.Host.TrimStart('.') == new Uri(Site).Host) { Match m = Regex.Match(Uri.UnescapeDataString(b.Value ?? ""), @"^(7656\d{13})\|\|"); if (m.Success) return m.Groups[1].Value; } return null; }
        /// What tells one sign in from another, also of the same account.
        static string Login(List<Bit> bits) { Bit b = bits.Find(delegate(Bit x) { return x.Name == "steamLoginSecure" && x.Host.TrimStart('.') == new Uri(Site).Host; }); return b == null ? null : b.Value; }
        /// False when what came is not a session of Steam. Only what belongs to the two sites of Steam that are used is kept.
        internal static bool Enter(List<Bit> bits, DateTime now)
        {
            List<Bit> l = bits.FindAll(delegate(Bit b) { return b != null && !string.IsNullOrEmpty(b.Name) && b.Value != null && b.Host != null && (Hers(b.Host) || b.Host == new Uri(Site).Host); }); string who = Whose(l); if (who == null) return false; if (!l.Exists(delegate(Bit b) { return b.Name == "sessionid" && b.Host.TrimStart('.') == new Uri(Site).Host; })) l.Add(new Bit { Name = "sessionid", Value = Token(), Host = new Uri(Site).Host }); return Box.Edit(delegate(Kept k) { k.Bits = l; k.Account = who; k.Since = Store.Stamp(now); k.Over = false; });
        }
        static string Token() { byte[] b = new byte[12]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
        /// Tells Steam that the session is over and erases it here. It is erased even when Steam does not answer.
        public static bool Leave() { try { if (Account != null) Send("login/logout/", new Dictionary<string, string>()); } catch (SteamNo) { } return Box.Edit(delegate(Kept k) { k.Bits.Clear(); k.Account = null; k.Since = null; k.Over = false; }); }

        static readonly object turn = new object(); static DateTime last = DateTime.MinValue;
        /// The time between two questions is always the same, one question at a time, also between the window and the program near the clock.
        static T Turn<T>(Func<T> work)
        {
            lock (turn) using (Mutex m = new Mutex(false, "BoxBox.Steam.Vez")) { bool mine = false; try { try { mine = m.WaitOne(60000); } catch (AbandonedMutexException) { mine = true; } if (!mine) throw new SteamNo("wait", Lang.T("Outra parte do Box Box ainda está falando com a Steam. Tente de novo em um minuto.")); double since = (DateTime.UtcNow - last).TotalMilliseconds; if (since >= 0 && since < Gap) Thread.Sleep((int)(Gap - since)); try { return work(); } finally { last = DateTime.UtcNow; } } finally { if (mine) m.ReleaseMutex(); } }
        }
        static void Halted() { DateTime t = Rest; if (t > DateTime.Now) throw new SteamNo("wait", Lang.T("A Steam pediu para esperar. Volto a perguntar às ") + t.ToString("HH:mm") + "."); }
        internal static string Shut { get { return Lang.T("A entrada na Steam venceu. Entre de novo para continuar."); } } internal static string Never { get { return Lang.T("Entre na Steam por aqui primeiro."); } } internal static string Mute { get { return Lang.T("A Steam não respondeu. Veja a internet e tente de novo."); } }
        /// A question that changes nothing. When the session ended, Steam is asked once to renew it, the way her own page does.
        public static string Read(string path) { return Read(path, false); }
        internal static string Read(string path, bool action) { Halted(); return Turn(delegate { if (Account == null) throw new SteamNo("in", Ended ? Shut : Never); string s = One("GET", path, null, action, true); string key = Login(Box.Now.Bits); if (s == null && Renew()) { key = Login(Box.Now.Bits); s = One("GET", path, null, action, true); } if (s == null) { Box.Edit(delegate(Kept k) { if (Login(k.Bits) == key) k.Over = true; }); /* who signed in meanwhile is not out */ throw new SteamNo("in", Shut); } return s; }); }
        /// An order. It goes only once, whatever happens: when no answer comes, who asked has to look at what was done before asking again.
        public static string Send(string path, Dictionary<string, string> with) { Halted(); return Turn(delegate { return Order(path, with, null); }); }
        /// An order of the new market of Steam, in the shape her page uses.
        internal static string Do(string name, params object[] with) { Halted(); return Turn(delegate { return Order("market/actions", null, Ai.Js().Serialize(Ai.Map("m", name, "mp", with))); }); }
        static string Order(string path, Dictionary<string, string> with, string json)
        {
            if (Account == null) throw new SteamNo("in", Ended ? Shut : Never); string body = json; if (with != null) { StringBuilder b = new StringBuilder("sessionid=").Append(Uri.EscapeDataString(Id())); foreach (KeyValuePair<string, string> x in with) b.Append('&').Append(Uri.EscapeDataString(x.Key)).Append('=').Append(Uri.EscapeDataString(x.Value ?? "")); body = b.ToString(); }
            string s = One("POST", path, body, json != null, false); if (s == null) throw new SteamNo("in", Shut); return s;
        }
        static string Id() { Bit b = Box.Now.Bits.Find(delegate(Bit x) { return x.Name == "sessionid" && x.Host.TrimStart('.') == new Uri(Site).Host; }); return b == null ? "" : b.Value; }
        static CookieContainer Jar(Kept k) { CookieContainer j = new CookieContainer(100, 60, 16384); foreach (Bit b in k.Bits) foreach (string at in Site == Door ? new string[] { Site } : new string[] { Site, Door }) if (new Uri(at).Host == b.Host.TrimStart('.')) try { j.Add(new Uri(at), new Cookie(b.Name, b.Value, "/")); } catch (CookieException) { } return j; } /* with no domain written, the one Steam renews takes the place of the old one */
        /// What Steam changed in the session is kept, unless the person left or somebody else signed in while she answered. from: the session that asked. Gives the one that goes on.
        static string Keep(CookieContainer j, string from) { List<Bit> l = new List<Bit>(); foreach (string at in new string[] { Site, Door }) foreach (Cookie c in j.GetCookies(new Uri(at))) if (!c.Expired && !l.Exists(delegate(Bit b) { return b.Name == c.Name && b.Host == c.Domain.TrimStart('.'); })) l.Add(new Bit { Name = c.Name, Value = c.Value, Host = c.Domain.TrimStart('.') }); string who = Whose(l); Kept now = Box.Now; if (who == null || who != now.Account) return from; if (l.Count == now.Bits.Count && l.TrueForAll(delegate(Bit b) { return now.Bits.Exists(delegate(Bit x) { return x.Name == b.Name && x.Value == b.Value && x.Host.TrimStart('.') == b.Host; }); })) return from; bool kept = false; Box.Edit(delegate(Kept k) { if (k.Account != who || Login(k.Bits) != from) return; k.Bits = l; kept = true; }); return kept ? Login(l) : from; }
        static bool Renew() { try { Raw("GET", Door + "jwt/refresh?redir=" + Uri.EscapeDataString(Site), null, false); return true; } catch (SteamNo) { return false; } }
        /// null: she no longer knows who is asking.
        static string One(string how, string path, string body, bool action, bool look) { return Raw(how, Site + path, body, action); }
        static string Raw(string how, string url, string body, bool action)
        {
            Kept own = Box.Now; CookieContainer jar = Jar(own); string at = url, key = Login(own.Bits); try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; for (int hop = 0; hop < 6; hop++)
                {
                    HttpWebRequest q = (HttpWebRequest)WebRequest.Create(at); q.Method = how; q.CookieContainer = jar; q.Timeout = q.ReadWriteTimeout = Wait_; q.AllowAutoRedirect = false; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; q.UserAgent = "BoxBox"; q.Accept = "*/*"; q.ServicePoint.Expect100Continue = false; if (how == "POST") { q.KeepAlive = false; q.ConnectionGroupName = Guid.NewGuid().ToString(); } /* on a line that was already open and died, .NET would send the order again by itself */ q.Referer = Site + "profiles/" + Box.Now.Account + "/inventory"; if (action) q.Headers["x-valve-request-type"] = how == "GET" ? "queryAction" : "mutationAction";
                    if (how == "POST") { byte[] b = Encoding.UTF8.GetBytes(body ?? ""); q.ContentType = action ? "application/json; charset=utf-8" : "application/x-www-form-urlencoded; charset=UTF-8"; q.Headers["Origin"] = Site.TrimEnd('/'); q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); }
                    HttpWebResponse r; try { r = (HttpWebResponse)q.GetResponse(); } catch (WebException e) { r = e.Response as HttpWebResponse; if (r == null) { Fault("line", (int)e.Status, at); throw new SteamNo("lost", Silent_(e.Status)); } }
                    using (r)
                    {
                        int code = (int)r.StatusCode; System.Threading.Interlocked.Exchange(ref skew, Drift(r.Headers["Date"], DateTime.UtcNow).Ticks); if (code >= 400) Fault("page", code, at); if (code == 429) { Later(r.Headers["Retry-After"]); Halted(); } if (code >= 300 && code < 400 && r.Headers["Location"] != null) { Uri to = new Uri(new Uri(at), r.Headers["Location"]); if (Regex.IsMatch(to.AbsolutePath, "^/login/(?:home)?/?$")) return null; if (how == "POST" || !(Hers(to.Host) && to.Scheme == "https" || to.GetLeftPart(UriPartial.Authority) + "/" == Site)) { if (how == "POST") throw new SteamNo("lost", Mute); return null; } key = Keep(jar, key); at = to.AbsoluteUri; continue; }
                        string text; using (StreamReader s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { char[] c = new char[8192]; StringBuilder b = new StringBuilder(); int n; while ((n = s.Read(c, 0, c.Length)) > 0) { b.Append(c, 0, n); if (b.Length > 24 << 20) throw new SteamNo("lost", Mute); } text = b.ToString(); }
                        if (code == 401) return null; if (code == 403) throw new SteamNo("closed", Lang.T("A Steam não mostra isso para esta conta.") + Code_(code)); if (code >= 500) throw new SteamNo("lost", Lang.T("A Steam está com problema agora. Tente de novo daqui a pouco.") + Code_(code)); Keep(jar, key); if (code >= 400) throw new SteamNo("no", Told(text, code)); if (how == "GET" && Regex.IsMatch(text, @"\bg_steamID\s*=\s*false\b")) return null; Rested(); return text;
                    }
                }
            }
            catch (WebException) { throw new SteamNo("lost", Mute); } catch (IOException) { throw new SteamNo("lost", Mute); } catch (UriFormatException) { throw new SteamNo("lost", Mute); } throw new SteamNo("lost", Mute);
        }
        static string Code_(int code) { return " (" + Lang.T("código ") + code + ")"; }
        /// Why no answer came at all, in what the person can do about it.
        internal static string Silent_(WebExceptionStatus s) { return s == WebExceptionStatus.Timeout ? Lang.T("A Steam demorou demais para responder. Tente de novo.") : s == WebExceptionStatus.TrustFailure || s == WebExceptionStatus.SecureChannelFailure ? Lang.T("A conexão segura com a Steam falhou. Confira a data e a hora do computador e o antivírus.") : Mute; }
        /// The last failures of this part, to know what happened: when, the number of the answer and the page, with no name, no number of an account and nothing of the session.
        internal const string Faults = "steam-falhas.txt";
        internal static void Fault(string kind, int code, string where) { string dir = Box.Home; if (dir == null) return; try { Uri u; string at = Uri.TryCreate(where ?? "", UriKind.Absolute, out u) ? u.AbsolutePath : where ?? ""; at = Regex.Replace(Regex.Replace(at, @"/(?:id|profiles)/[^/]+", "/conta"), @"\d{6,}", "#"); string f = Path.Combine(dir, Faults); lock (turnFault) { List<string> l = File.Exists(f) ? new List<string>(File.ReadAllLines(f)) : new List<string>(); l.Add(Store.Stamp(DateTime.Now) + "\t" + kind + "\t" + code + "\t" + (at.Length > 120 ? at.Substring(0, 120) : at)); if (l.Count > 60) l.RemoveRange(0, l.Count - 60); File.WriteAllLines(f, l.ToArray()); } } catch (IOException) { } catch (UnauthorizedAccessException) { } } static readonly object turnFault = new object();
        /// The words Steam sends when she refuses something.
        static string Told(string text, int code) { try { string s = Ai.Str(Ai.Js().DeserializeObject(text), "message"); if (s != "") return Folio.Words(s, 200); } catch (ArgumentException) { } catch (InvalidOperationException) { } return Lang.T("A Steam recusou o pedido.") + Code_(code); }
        /// Steam asked to wait: nothing else goes to her until then. Each time in a row the wait doubles, up to six hours.
        static void Later(string how) { int s; Box.Edit(delegate(Kept k) { int own = int.TryParse(how, out s) && s > 0 ? Math.Min(s, 86400) : 0; k.Rests = Math.Min(k.Rests + 1, 10); k.Rest = Store.Stamp(DateTime.Now.AddSeconds(Math.Max(own, Math.Min(21600, 600 << Math.Min(6, k.Rests - 1))))); }); }
        static void Rested() { if (Box.Now.Rests > 0) Box.Edit(delegate(Kept k) { k.Rests = 0; k.Rest = null; }); }
        /// The place of one function in the table of an object of Windows.
        internal static T At<T>(IntPtr o, int n) where T : class { return System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer(System.Runtime.InteropServices.Marshal.ReadIntPtr(System.Runtime.InteropServices.Marshal.ReadIntPtr(o), n * IntPtr.Size), typeof(T)) as T; }
        internal static object Tree(string s) { try { return Ai.Js().DeserializeObject(s ?? ""); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }
    }
}
