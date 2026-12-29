using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// The way in for a program that opens a command instead of calling an address: BoxBox.exe --mcp. It reads one message per line, takes it to the server of Porter and writes back what came, as https://modelcontextprotocol.io/specification/2026-07-28/basic/transports/stdio says.
    /// It decides nothing. The key comes from who opened it, never from the settings of the person, so opening the command without the key gives nothing; what is allowed is what Porter allows.
    static class Usher
    {
        internal const string Mode = "--mcp", Env = "BOXBOX_CHAVE";
        internal static int Run(string folder)
        {
            Porter.Box.Look(folder); string key = Environment.GetEnvironmentVariable(Env); Timer watch = null; int gone = 0;
            // Without Box Box there is nothing to relay, and a copy left open would hold the file of the program when it is time to update.
            watch = new Timer(delegate { if (Alive()) gone = 0; else if (++gone > 1) Environment.Exit(0); }, null, 2000, 2000);
            using (Stream from = Console.OpenStandardInput(), to = Console.OpenStandardOutput()) Go(from, to, delegate(string body, Dictionary<string, string> head) { return Post(key, body, head); }); GC.KeepAlive(watch); return 0;
        }
        static bool Alive() { try { Mutex m; if (!Mutex.TryOpenExisting("BoxBox.Host", out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return true; } catch (IOException) { return true; } }
        /// What the other program needs, in the form most of them accept.
        internal static string Setup(Porch p, string exe) { return "{\r\n  \"mcpServers\": {\r\n    \"box-box\": {\r\n      \"command\": " + Ai.Js().Serialize(exe) + ",\r\n      \"args\": [\"" + Mode + "\"],\r\n      \"env\": { \"" + Env + "\": \"" + p.Token + "\" }\r\n    }\r\n  }\r\n}"; }

        /// Until the other side closes. A line longer than the server takes is thrown away as it comes, so it never fills the memory.
        internal static void Go(Stream from, Stream to, Func<string, Dictionary<string, string>, KeyValuePair<int, string>> post)
        {
            byte[] b = new byte[65536]; MemoryStream line = new MemoryStream(); bool big = false; int n; try
            {
                while ((n = from.Read(b, 0, b.Length)) > 0) for (int at = 0; at < n; )
                {
                    int end = Array.IndexOf(b, (byte)10, at, n - at), stop = end < 0 ? n : end; if (!big && line.Length + stop - at > Porter.Body) { big = true; line.SetLength(0); } if (!big) line.Write(b, at, stop - at); at = stop + 1; if (end < 0) continue;
                    string back = big ? Wrong(null, -32600, Lang.T("Mensagem grande demais.")) : Take(Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length), post); big = false; line.SetLength(0); if (back == null) continue; byte[] r = Encoding.UTF8.GetBytes(back + "\n"); to.Write(r, 0, r.Length); to.Flush();
                }
            }
            catch (IOException) { } catch (ObjectDisposedException) { }
        }
        static string Wrong(object id, int code, string why) { return Ai.Js().Serialize(Ai.Map("jsonrpc", "2.0", "id", id, "error", Ai.Map("code", code, "message", why))); }
        /// The answer to one line, or null when it takes none.
        internal static string Take(string text, Func<string, Dictionary<string, string>, KeyValuePair<int, string>> post)
        {
            if (text.Trim() == "") return null; Dictionary<string, object> m = Peer.Parse(text); if (m == null) return Wrong(null, -32700, "Parse error"); object id = Ai.Get(m, "id"), q = Ai.Get(m, "params"); string what = Ai.Get(m, "method") as string; if (what == null && (m.ContainsKey("result") || m.ContainsKey("error"))) return null; bool waits = what == null || id != null;
            Dictionary<string, string> head = new Dictionary<string, string>(); string version = Ai.Get(Ai.Get(q, "_meta"), "io.modelcontextprotocol/protocolVersion") as string, name = Ai.Get(q, "name") as string; if (version != null) { head["MCP-Protocol-Version"] = Safe(version); if (what != null) head["Mcp-Method"] = Safe(what); if (name != null) head["Mcp-Name"] = Safe(name); }
            KeyValuePair<int, string> r = post(text, head); if (!waits) return null; if (Peer.Parse(r.Value ?? "") != null) return r.Value.Replace('\r', ' ').Replace('\n', ' '); return Wrong(id, -32000, Why(r.Key));
        }
        /// A header takes only plain letters; the rest goes in the form the protocol gives for it.
        static string Safe(string s) { return Regex.IsMatch(s, @"^[\x21-\x7e]+\z") && !s.StartsWith("=?") ? s : "=?base64?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(s)) + "?="; }
        static string Why(int code)
        {
            return code == 0 ? Lang.T("O Box Box não respondeu. Abra o Box Box neste computador e tente de novo.") : code == 403 ? Lang.T("A entrada para outros programas está desligada no Box Box. A pessoa liga em Ajustes, Conexões.") : code == 401 ? Lang.T("A chave deste programa não serve. Copie a configuração de novo no Box Box, em Ajustes, Conexões.") : code == 429 ? Lang.T("Muitas tentativas com a chave errada. Espere um minuto.") : Lang.T("O Box Box não aceitou este pedido.");
        }
        /// Turned off or with another key, nothing goes out: whoever took that port while Box Box is closed must not hear the key.
        static KeyValuePair<int, string> Post(string key, string body, Dictionary<string, string> head)
        {
            Porch p; if (!Porter.Box.Read(out p) && p == null) return new KeyValuePair<int, string>(0, null); if (!p.On || string.IsNullOrEmpty(p.Token)) return new KeyValuePair<int, string>(403, null); if (!Porter.Same(key, p.Token)) return new KeyValuePair<int, string>(401, null); if (!Alive()) return new KeyValuePair<int, string>(0, null); return Carry(Porter.Address(p), key, body, head);
        }
        internal static KeyValuePair<int, string> Carry(string address, string key, string body, Dictionary<string, string> head)
        {
            try
            {
                HttpWebRequest q = (HttpWebRequest)WebRequest.Create(address); q.Proxy = null; q.Method = "POST"; q.KeepAlive = false; q.AllowAutoRedirect = false; q.ContentType = "application/json"; q.Accept = "application/json, text/event-stream"; q.Timeout = q.ReadWriteTimeout = 15000; q.ServicePoint.Expect100Continue = false; q.Headers["Authorization"] = "Bearer " + key; foreach (KeyValuePair<string, string> h in head) q.Headers[h.Key] = h.Value;
                byte[] b = Encoding.UTF8.GetBytes(body); q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); using (HttpWebResponse r = (HttpWebResponse)q.GetResponse()) return Read(r);
            }
            catch (WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; if (r == null) return new KeyValuePair<int, string>(0, null); try { using (r) return Read(r); } catch (IOException) { return new KeyValuePair<int, string>(0, null); } catch (WebException) { return new KeyValuePair<int, string>(0, null); } }
            catch (IOException) { return new KeyValuePair<int, string>(0, null); } catch (ArgumentException) { return new KeyValuePair<int, string>(400, null); }
        }
        static KeyValuePair<int, string> Read(HttpWebResponse r) { using (Stream s = r.GetResponseStream()) using (StreamReader t = new StreamReader(s, Encoding.UTF8)) return new KeyValuePair<int, string>((int)r.StatusCode, t.ReadToEnd()); }
    }
}
