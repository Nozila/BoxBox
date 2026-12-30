using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace BoxBox
{
    /// What an agent answered about the conversations that it keeps itself. State: "read" while it is being asked, "done" or "bad". More: it has others that were not brought. Id: which asking this was. Bad, in each one: why it cannot be opened from here.
    public sealed class Roll { public string Id { get; set; } public string Agent { get; set; } public string State { get; set; } public string Note { get; set; } public bool More { get; set; } public List<Bygone> All { get; set; } public Roll() { All = new List<Bygone>(); State = "read"; } }

    /// Asks an agent which conversations it keeps, and nothing else: it greets, reads the list page by page and closes. https://agentclientprotocol.com/protocol/v1/session-list.
    /// The question is only made to an agent that said in the greeting that it answers it, and no conversation is opened or changed.
    sealed class Muster : IDisposable
    {
        internal const int Most = 200, Pages = 10;
        readonly Peer peer; readonly Action end; readonly Func<string> last; readonly Action changed; readonly object gate = new object(); readonly Roll roll; readonly Seance met; readonly Func<string, string> judge; readonly HashSet<string> seen = new HashSet<string>(), marks = new HashSet<string>(); readonly int slow; Timer late; bool over; int pages;
        /// judge: why a folder does not serve, or null. met: where what the agent said of itself is written.
        internal Muster(Roll r, Seance met, Peer p, Action end, Func<string> last, Func<string, string> judge, Action changed, int slow)
        {
            roll = r; this.met = met; peer = p; this.end = end; this.last = last; this.judge = judge; this.changed = changed; this.slow = slow; peer.Asked = delegate(object id, string method, object x) { peer.Refuse(id, -32601, "Method not found"); };
            peer.Ended = delegate(string why) { string said = last == null ? null : last(); Stop("bad", (why == "big" ? Lang.T("Ele mandou uma mensagem grande demais, então parei de ler.") : why == "odd" ? Lang.T("O que ele escreve não segue o protocolo ACP. Confira o comando.") : Lang.T("O programa fechou sozinho.")) + (string.IsNullOrEmpty(said) ? "" : Lang.T(" Ele disse: ") + Peer.Row(Sessions.Mask(said), 220))); };
            late = new Timer(delegate { Stop("bad", Lang.T("O agente não respondeu a tempo.")); }, null, slow, Timeout.Infinite);
        }
        public void Go()
        {
            peer.Start(); peer.Ask("initialize", Helm.Hello, delegate(object r, object bad)
            {
                if (bad != null) { Failed(bad); return; } string odd; bool can; lock (gate) { if (over) return; odd = Helm.Learn(met, r); can = met.Lists; } if (odd != null) { Stop("bad", odd); return; } if (!can) { Stop("bad", Lang.T("Este agente não oferece a lista das conversas dele. Dá para ver no programa dele.")); return; } Page(null);
            });
        }
        /// The mark of the next page goes back exactly as it came, and is never kept.
        void Page(string mark)
        {
            lock (gate) { if (over) return; late.Change(slow, Timeout.Infinite); } peer.Ask("session/list", mark == null ? Ai.Map() : Ai.Map("cursor", mark), delegate(object r, object bad)
            {
                string next = null; bool stop; lock (gate)
                {
                    if (over) return; if (bad != null) { if (pages == 0 || bad == Peer.Gone) stop = false; else { roll.More = true; stop = true; } } /* what already came is worth showing */
                    else { Dictionary<string, object> d = r as Dictionary<string, object>; object all; if (d == null || !d.TryGetValue("sessions", out all) || !(all is object[])) { bad = Ai.Map("code", 0, "message", Lang.T("a lista veio fora do que o protocolo pede")); stop = false; } else { pages++; bool cut = Take((object[])all); next = Ai.Get(d, "nextCursor") as string; if (string.IsNullOrEmpty(next)) next = null; stop = next == null; if (cut || next != null && (pages >= Pages || roll.All.Count >= Most || !marks.Add(next))) { roll.More = stop = true; } } }
                }
                if (stop) Stop("done", null); else if (bad != null) Failed(bad); else Page(next);
            });
        }
        /// true when there were more than what fits.
        bool Take(object[] all) { foreach (object o in all) { Bygone y = Read(o, DateTime.Now); if (y == null || seen.Contains(y.Key)) continue; if (roll.All.Count >= Most) return true; seen.Add(y.Key); y.Agent = roll.Agent; y.Bad = judge(y.Cwd); roll.All.Add(y); } return false; }
        /// One line of the list. null when it has no number or no folder, without which it cannot be opened. A time that makes no sense is left empty.
        internal static Bygone Read(object o, DateTime now)
        {
            string key = Ai.Get(o, "sessionId") as string, cwd = Ai.Get(o, "cwd") as string, at = Ai.Get(o, "updatedAt") as string; if (string.IsNullOrEmpty(key) || key.Length > 500 || string.IsNullOrEmpty(cwd) || cwd.Length > 1000) return null; Bygone y = new Bygone { Key = key, Cwd = cwd, Title = Peer.Row(Ai.Get(o, "title") as string, 90), At = "" };
            DateTimeOffset t; if (at != null && DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out t) && t.Year >= 2000 && t.LocalDateTime < now.AddDays(1)) y.At = Store.Stamp(t.LocalDateTime); return y;
        }
        void Failed(object bad) { if (bad == Peer.Gone) return; /* the end of the program says it */ object code = Ai.Get(bad, "code"); string why = Peer.Row(Sessions.Mask(Ai.Get(bad, "message") as string ?? ""), 300); Stop("bad", code is int && (int)code == -32000 ? Helm.Login : Lang.T("Ele não mandou a lista: ") + (why == "" ? Lang.T("sem explicação") : why)); }
        void Stop(string state, string note) { lock (gate) { if (over) return; over = true; roll.State = state; roll.Note = note; roll.All.Sort(delegate(Bygone a, Bygone b) { return string.CompareOrdinal(b.At, a.At); }); late.Dispose(); } peer.Dispose(); end(); changed(); }
        internal Roll Copy() { lock (gate) return Ai.Js().Deserialize<Roll>(Ai.Js().Serialize(roll)); } internal Seance Met { get { lock (gate) return Ai.Js().Deserialize<Seance>(Ai.Js().Serialize(met)); } }
        internal bool Over { get { lock (gate) return over; } } internal string Agent { get { return roll.Agent; } }
        public void Dispose() { Stop("bad", null); }
    }
}
