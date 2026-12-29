using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// One side of a conversation in JSON-RPC 2.0, one message per line, over any two streams. Both sides may ask.
    /// What arrives is content: nothing here acts by itself, and a line that is too long ends the conversation before it fills the memory.
    sealed class Peer : IDisposable
    {
        internal const int Most = 8 << 20, Odd = 200, Waiting = 2000;
        readonly Stream from, to; readonly int most; readonly object gate = new object(); readonly Dictionary<string, Action<object, object>> asked = new Dictionary<string, Action<object, object>>(); readonly Queue<byte[]> box = new Queue<byte[]>(); int next, odd; bool over, began;
        /// Asked: the other side wants an answer (its number, the method, the data); Told: it only tells; Ended: the conversation is over, once, and why: "gone", "big", "odd" or "slow".
        internal Action<object, string, object> Asked = delegate { }; internal Action<string, object> Told = delegate { }; internal Action<string> Ended = delegate { };
        public Peer(Stream from, Stream to) : this(from, to, Most) { } internal Peer(Stream from, Stream to, int most) { this.from = from; this.to = to; this.most = most; }
        public void Start() { lock (gate) { if (began || over) return; began = true; } foreach (ThreadStart go in new ThreadStart[] { Listen, Write }) { Thread t = new Thread(go); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); } }
        internal bool Over { get { lock (gate) return over; } }

        /// done: what came back, or the error: an object with code and message. When the other side dies, whoever waited hears it too.
        public void Ask(string method, Dictionary<string, object> p, Action<object, object> done) { int n; bool late; lock (gate) { late = over; n = ++next; if (!late) asked[n.ToString()] = done; } if (late) { done(null, Gone); return; } Send(Ai.Map("jsonrpc", "2.0", "id", n, "method", method, "params", p)); }
        public void Tell(string method, Dictionary<string, object> p) { Send(Ai.Map("jsonrpc", "2.0", "method", method, "params", p)); }
        public void Answer(object id, object result) { Send(Ai.Map("jsonrpc", "2.0", "id", id, "result", result)); }
        public void Refuse(object id, int code, string why) { Send(Ai.Map("jsonrpc", "2.0", "id", id, "error", Ai.Map("code", code, "message", why))); }
        internal static readonly Dictionary<string, object> Gone = Ai.Map("code", 0, "message", "gone");
        /// Goes to a line of its own, so that a program that stopped reading never holds who is speaking.
        void Send(Dictionary<string, object> m) { byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(m) + "\n"); bool full; lock (gate) { if (over) return; box.Enqueue(b); full = box.Count > Waiting; System.Threading.Monitor.PulseAll(gate); } if (full) End("slow"); }
        void Write() { try { while (true) { byte[] b; lock (gate) { while (box.Count == 0 && !over) System.Threading.Monitor.Wait(gate); if (box.Count == 0) return; b = box.Dequeue(); } to.Write(b, 0, b.Length); to.Flush(); } } catch (IOException) { } catch (ObjectDisposedException) { } catch (InvalidOperationException) { } catch (NotSupportedException) { } End("gone"); }
        void Listen()
        {
            string why = "gone"; byte[] b = new byte[65536]; MemoryStream line = new MemoryStream(); int n; try
            {
                while (why == "gone" && !Over && (n = from.Read(b, 0, b.Length)) > 0) for (int at = 0; at < n; )
                {
                    int end = Array.IndexOf(b, (byte)10, at, n - at), stop = end < 0 ? n : end; if (line.Length + stop - at > most) { why = "big"; break; } line.Write(b, at, stop - at); at = stop + 1; if (end < 0) continue; if (line.Length > 0) Take(Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length)); line.SetLength(0); if (line.Capacity > 1 << 20) line = new MemoryStream(); if (odd > Odd) { why = "odd"; break; }
                }
            }
            catch (IOException) { } catch (ObjectDisposedException) { } catch (InvalidOperationException) { } catch (NotSupportedException) { } End(why);
        }
        /// One message, or null when it is not one.
        internal static Dictionary<string, object> Parse(string s) { try { return Ai.Js().DeserializeObject(s) as Dictionary<string, object>; } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (FormatException) { } catch (OverflowException) { } return null; }
        void Take(string s)
        {
            if (s.Trim() == "") return; Dictionary<string, object> m = Parse(s); if (m == null) { odd++; return; } /* some programs write notices where only messages should go */ string what = Ai.Get(m, "method") as string; object id = Ai.Get(m, "id"); if (id != null && !(id is string) && !(id is int) && !(id is long)) { odd++; return; }
            if (what != null) { try { if (id != null) Asked(id, what, Ai.Get(m, "params")); else Told(what, Ai.Get(m, "params")); } catch (Exception) { odd++; if (id != null) Refuse(id, -32602, "Invalid params"); } return; } // data in a shape nobody expected is refused, and never brings the program down
            Action<object, object> done = null; if (id != null) lock (gate) if (asked.TryGetValue(Convert.ToString(id), out done)) asked.Remove(Convert.ToString(id)); if (done == null) { odd++; return; } try { done(Ai.Get(m, "result"), Ai.Get(m, "error")); } catch (Exception) { odd++; }
        }
        void End(string why) { List<Action<object, object>> left; lock (gate) { if (over) return; over = true; left = new List<Action<object, object>>(asked.Values); asked.Clear(); System.Threading.Monitor.PulseAll(gate); } foreach (Action<object, object> a in left) a(null, Gone); Ended(why); }
        public void Dispose() { End("closed"); }

        // ---- text written by somebody else, before a person reads it
        /// Signs that change the order of the letters or that are not seen are shown for what they are, so that a command is read as it is.
        internal static string Plain(string s, int most)
        {
            s = Regex.Replace(s ?? "", @"[\u0000-\u0008\u000b-\u001f\u007f-\u009f\u00ad\u061c\u180e\u200b-\u200f\u2028-\u202e\u2060-\u206f\ufeff\ufff9-\ufffb]|\udb40[\udc00-\udfff]", delegate(Match m) { return m.Value == "\r" ? "" : "[" + (m.Value.Length == 2 ? char.ConvertToUtf32(m.Value, 0) : m.Value[0]).ToString("X4") + "]"; }); if (s.Length <= most) return s; if (char.IsHighSurrogate(s[most - 1])) most--; return s.Substring(0, most) + "…";
        }
        internal static string Row(string s, int most) { return Plain(Regex.Replace(s ?? "", @"[\r\n\t ]+", " ").Trim(), most); }
    }
}
