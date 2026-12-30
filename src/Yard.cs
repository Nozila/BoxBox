using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace BoxBox
{
    /// What a device of the house answered.
    sealed class Back { public int Code; public byte[] Body = new byte[0]; public string Type = "", Auth; public string Text { get { return Encoding.UTF8.GetString(Body); } } }

    /// Talking to the devices of the house. Whatever they answer comes from a stranger: it has a limit of size and of time, never leads to another address and never brings a definition of its own.
    static class Yard
    {
        /// Only this computer and the private ranges. An address on the internet is never one of the house.
        internal static bool Home(IPAddress i) { if (i == null || i.AddressFamily != AddressFamily.InterNetwork) return false; byte[] b = i.GetAddressBytes(); return b[0] == 127 || b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32; }
        internal static bool Home(string host) { IPAddress i; return IPAddress.TryParse(host ?? "", out i) && Home(i); }
        /// An address given by the device, always read as being in the device itself: the name in it does not count, only the port and the path. null when it is not one of the kinds that are used.
        internal static Uri Own(string address, string ip, params string[] schemes)
        {
            Uri u; if (!Home(ip) || string.IsNullOrEmpty(address) || address.Length > 2048 || !Uri.TryCreate(address.Trim(), UriKind.Absolute, out u)) return null; if (Array.IndexOf(schemes.Length == 0 ? new string[] { "http", "https" } : schemes, u.Scheme) < 0) return null;
            int port = u.Port > 0 ? u.Port : u.Scheme == "rtsp" ? 554 : 80; return Uri.TryCreate(u.Scheme + "://" + ip + ":" + port + u.PathAndQuery, UriKind.Absolute, out u) ? u : null;
        }
        /// Null when the device did not answer. A refusal is an answer, with its number.
        internal static Back Ask(Uri u, string method, byte[] body, string type, string user, string pass, int most, int ms, params string[] heads)
        {
            Back r = Once(u, method, body, type, null, most, ms, heads); if (r == null || r.Code != 401 || string.IsNullOrEmpty(user)) return r; string proof = Prove(u, r.Auth, user, pass, method, u.PathAndQuery); return proof == null ? r : Once(u, method, body, type, proof, most, ms, heads);
        }
        /// The doors that already showed that they know the hidden way. From then on the open password never goes to them: what asks for it there may be another device that took the same address.
        static readonly HashSet<string> shy = new HashSet<string>();
        static int Door_(Uri u) { return u.Port > 0 ? u.Port : u.Scheme == "rtsp" ? 554 : 80; }
        internal static string Prove(Uri u, string ask, string user, string pass, string method, string path)
        {
            string proof = Proof(ask, user, pass, method, path), door = u.DnsSafeHost + ":" + Door_(u); if (proof == null) return null; lock (shy) { if (proof.StartsWith("Digest ")) { shy.Add(door); return proof; } return shy.Contains(door) ? null : proof; }
        }
        /// The ports of one device that know the hidden way, to be kept with it.
        internal static string Shies(string ip) { List<string> l = new List<string>(); lock (shy) foreach (string s in shy) if (s.StartsWith(ip + ":")) l.Add(s.Substring(ip.Length + 1)); l.Sort(string.CompareOrdinal); return l.Count == 0 ? null : string.Join(",", l.ToArray()); }
        internal static void Shy_(string ip, string ports) { if (ports != null && Home(ip)) lock (shy) foreach (string p in ports.Split(',')) if (Regex.IsMatch(p, @"^\d{1,5}$")) shy.Add(ip + ":" + p); }
        /// The person is typing a password for this address now: what was known of it starts again.
        internal static void Fresh(string ip) { lock (shy) shy.RemoveWhere(delegate(string s) { return s.StartsWith(ip + ":"); }); }
        /// The same, but the password only goes hidden: a device that wants it open over the network does not get it.
        internal static Back Shy(Uri u, byte[] body, string type, string user, string pass, int most, int ms, params string[] heads) { Back r = Once(u, "POST", body, type, null, most, ms, heads); if (r == null || r.Code != 401) return r; string proof = Proof(r.Auth, user, pass, "POST", u.PathAndQuery); return proof == null || !proof.StartsWith("Digest ") ? r : Once(u, "POST", body, type, proof, most, ms, heads); }
        internal static HttpWebRequest Open(Uri u, string method, string proof, int ms)
        {
            if (!Home(u.DnsSafeHost) || u.Scheme != "http" && u.Scheme != "https") throw new InvalidOperationException(Lang.T("Esse endereço não é da sua rede.")); HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u); q.Method = method; q.Proxy = null; q.AllowAutoRedirect = false; q.KeepAlive = false; q.Timeout = q.ReadWriteTimeout = ms; q.MaximumResponseHeadersLength = 16; q.UserAgent = "BoxBox"; q.ServicePoint.Expect100Continue = false; q.ServicePoint.ConnectionLimit = 8;
            if (u.Scheme == "https") { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; q.ServerCertificateValidationCallback = delegate { return true; }; } // a device of the house signs its own certificate; the address was already proved to be private
            if (proof != null) q.Headers["Authorization"] = proof; return q;
        }
        static Back Once(Uri u, string method, byte[] body, string type, string proof, int most, int ms, string[] heads)
        {
            HttpWebResponse a = null; try
            {
                HttpWebRequest q = Open(u, method, proof, ms); if (type != null) q.ContentType = type; foreach (string h in heads) { int c = h.IndexOf(':'); q.Headers[h.Substring(0, c)] = h.Substring(c + 1).Trim(); }
                if (body != null) { q.ContentLength = body.Length; using (Stream s = q.GetRequestStream()) s.Write(body, 0, body.Length); } else if (method != "GET") q.ContentLength = 0;
                try { a = (HttpWebResponse)q.GetResponse(); } catch (WebException e) { a = e.Response as HttpWebResponse; if (a == null) return null; }
                Back r = new Back { Code = (int)a.StatusCode, Type = a.ContentType ?? "", Auth = a.Headers["WWW-Authenticate"] }; Stopwatch w = Stopwatch.StartNew(); MemoryStream m = new MemoryStream(); byte[] b = new byte[16384]; using (Stream s = a.GetResponseStream()) { int n; while ((n = s.Read(b, 0, b.Length)) > 0) { if (m.Length + n > most || w.ElapsedMilliseconds > ms) return null; m.Write(b, 0, n); } } r.Body = m.ToArray(); return r;
            }
            catch (WebException) { return null; } catch (IOException) { return null; } catch (ProtocolViolationException) { return null; } catch (ObjectDisposedException) { return null; } finally { if (a != null) a.Close(); }
        }

        // ---- who is asking
        static string Hex(HashAlgorithm h, string s) { StringBuilder b = new StringBuilder(); foreach (byte x in h.ComputeHash(Encoding.UTF8.GetBytes(s))) b.Append(x.ToString("x2")); return b.ToString(); }
        /// The answer to "who are you?" of a camera, the same for the web and for the video. The password itself only goes when the device knows nothing better. null when it asks for something else.
        internal static string Proof(string ask, string user, string pass, string method, string path) { byte[] n = new byte[8]; using (RandomNumberGenerator g = RandomNumberGenerator.Create()) g.GetBytes(n); return Proof(ask, user, pass, method, path, BitConverter.ToString(n).Replace("-", "").ToLowerInvariant()); }
        internal static string Proof(string ask, string user, string pass, string method, string path, string mine)
        {
            ask = ask ?? ""; user = user ?? ""; pass = pass ?? ""; if (Regex.IsMatch(user + path, @"[\r\n""]")) return null;
            foreach (Match d in Regex.Matches(ask, @"\bDigest\s+((?:[\w-]+\s*=\s*(?:""[^""]*""|[^\s,]+)\s*,?\s*)+)", RegexOptions.IgnoreCase))
            {
                Dictionary<string, string> v = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (Match p in Regex.Matches(d.Groups[1].Value, @"([\w-]+)\s*=\s*(?:""([^""]*)""|([^\s,]+))")) v[p.Groups[1].Value] = p.Groups[2].Success ? p.Groups[2].Value : p.Groups[3].Value;
                string realm, nonce, kind, qop, opaque; if (!v.TryGetValue("realm", out realm) || !v.TryGetValue("nonce", out nonce)) continue; v.TryGetValue("algorithm", out kind); v.TryGetValue("qop", out qop); v.TryGetValue("opaque", out opaque); string k = (kind ?? "MD5").ToUpperInvariant(); if (k != "MD5" && k != "SHA-256") continue; bool auth = qop != null && Array.Exists(qop.Split(','), delegate(string x) { return x.Trim() == "auth"; }); if (qop != null && !auth) continue;
                using (HashAlgorithm h = k == "MD5" ? (HashAlgorithm)MD5.Create() : SHA256.Create())
                {
                    string one = Hex(h, user + ":" + realm + ":" + pass), two = Hex(h, method + ":" + path), said = Hex(h, auth ? one + ":" + nonce + ":00000001:" + mine + ":auth:" + two : one + ":" + nonce + ":" + two);
                    return "Digest username=\"" + user + "\", realm=\"" + realm + "\", nonce=\"" + nonce + "\", uri=\"" + path + "\", response=\"" + said + "\"" + (kind == null ? "" : ", algorithm=" + kind) + (opaque == null ? "" : ", opaque=\"" + opaque + "\"") + (auth ? ", qop=auth, nc=00000001, cnonce=\"" + mine + "\"" : "");
                }
            }
            return Regex.IsMatch(ask, @"\bBasic\b", RegexOptions.IgnoreCase) ? "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(user + ":" + pass)) : null;
        }

        // ---- what they write
        /// Never null: an empty document when it is not one, when it brings definitions or when it is too deep.
        internal static XmlDocument Xml(byte[] b)
        {
            XmlDocument d = new XmlDocument(); d.XmlResolver = null; if (b == null || b.Length == 0 || b.Length > 1 << 20) return d; try
            {
                XmlReaderSettings s = new XmlReaderSettings(); s.DtdProcessing = DtdProcessing.Prohibit; s.XmlResolver = null; s.MaxCharactersInDocument = 1 << 20; s.MaxCharactersFromEntities = 1024; using (XmlReader r = XmlReader.Create(new MemoryStream(b), s)) while (r.Read()) if (r.Depth > 48) return d; using (XmlReader r = XmlReader.Create(new MemoryStream(b), s)) d.Load(r); return d;
            }
            catch (XmlException) { d = new XmlDocument(); d.XmlResolver = null; return d; } catch (ArgumentException) { return new XmlDocument(); }
        }
        /// Every element with this name, whatever the prefix. Each brand uses its own.
        internal static List<XmlElement> All(XmlNode from, string name) { List<XmlElement> l = new List<XmlElement>(); if (from != null) foreach (XmlNode n in from.SelectNodes(".//*[local-name()='" + name + "']")) l.Add((XmlElement)n); return l; }
        internal static string One(XmlNode from, string name) { List<XmlElement> l = All(from, name); return l.Count == 0 ? null : Clean(l[0].InnerText); }
        /// A name that somebody else wrote, ready for one line of the screen.
        internal static string Clean(string s) { if (s == null) return null; s = Regex.Replace(Regex.Replace(s, @"[\p{C}<>]", " "), @"\s+", " ").Trim(); return s == "" ? null : s.Length > 80 ? s.Substring(0, 80).Trim() + "…" : s; }
        internal static string Safe(string s) { return System.Security.SecurityElement.Escape(s ?? ""); }
    }
}
